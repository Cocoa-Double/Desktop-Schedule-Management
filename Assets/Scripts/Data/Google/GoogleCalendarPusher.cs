using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using Cocoa.Lib.Network;
using Cocoa.Lib.Save;
using Cocoa.Lib.Util;
using Cysharp.Threading.Tasks;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Google;
using DesktopSchedule.Core.Schedule;
using UnityEngine;

namespace DesktopSchedule.Data.Google
{
    /// <summary>
    /// 로컬 일정을 구글 캘린더에 올립니다. 대상은 둘입니다: 기본 캘린더(사용자가 연동 메뉴를 눌렀을 때 모든 일정)와 앱 전용 공유 캘린더(공유를 켠 일정만).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 한쪽 방향입니다. 구글에서 받아 오지 않고, 로컬 일정이 기준입니다. 구글에서 고친 내용은 다음에 그 일정을 로컬에서 고쳐 올리면 덮어씁니다.
    /// </para>
    /// <list type="bullet">
    /// <item>올린 적 없는 일정 → 추가(POST).</item>
    /// <item>올린 뒤 고친 일정 → 수정(PUT). 구글에서 지워져 404·410 이면 새로 추가합니다.</item>
    /// <item>로컬에서 지운 일정(삭제 대기 목록) → 삭제(DELETE). 이미 없으면(404·410) 지운 것으로 봅니다.</item>
    /// <item>공유 캘린더만: 공유를 끈 일정(NeedsSharedRemove) → 삭제 뒤 공유 캘린더 ID 를 지웁니다.</item>
    /// </list>
    /// <para>
    /// 공유 캘린더는 calendar.app.created 범위로 처음 올릴 때 만들고 ID 를 SharedCalendarStore 에 둡니다. 사용자가 구글에서 지웠으면(404) 새로 만들고, 예전 일정 ID 로의 수정은 404 가 나 새로 추가됩니다.
    /// 사람 초대는 앱이 하지 않고(calendar.acls 같은 민감 권한이 필요) 구글 캘린더 설정 화면을 엽니다(SettingsUrl). 공유 캘린더 일정에는 메모·알람을 넣지 않습니다(GoogleEventBody isShared).
    /// </para>
    /// <para>
    /// 저장된 로그인이 없거나 범위가 모자라면 allowLogin 일 때만 브라우저로 로그인하고, 아니면 NeedsLogin 으로 멈춥니다(자동으로 올릴 때).
    /// 추가는 시간 초과 뒤 재시도하면 중복될 수 있어 재시도하지 않고, 다음에 다시 올립니다.
    /// </para>
    /// </remarks>
    public sealed class GoogleCalendarPusher : IDisposable
    {
        #region Nested Types

        [Serializable]
        private sealed class EventResponse
        {
            public string id;
        }

        [Serializable]
        private sealed class CalendarResponse
        {
            public string id;
            public string timeZone;
        }

        [Serializable]
        private sealed class CalendarBody
        {
            public string summary;
            public string description;
        }

        #endregion

        #region Constants

        private const string CalendarBaseUrl = "https://www.googleapis.com/calendar/v3";
        private const string PrimaryCalendarId = "primary";
        private const string SettingsBaseUrl = "https://calendar.google.com/calendar/r/settings/calendar/";

        #endregion

        #region Fields

        private readonly IScheduleRepository _repository;
        private readonly GoogleCalendarTarget _target;
        private readonly GoogleAuthProvider _auth;
        private readonly NetworkClient _tokenClient;
        private readonly NetworkClient _calendarClient;

        //== 공유 캘린더는 올릴 때 ID 를 정하므로 바뀔 수 있다
        private string _calendarPath;
        private string _eventsPath;

        //== 반복하는 시간 일정에 넣을 캘린더 시간대(IANA). 한 번 받아 둔다
        private string _timeZone;

        private bool _isPushing;

        //== 반복 중에 저장소 목록이 바뀌어도 흔들리지 않게 Id 만 먼저 모은다
        private readonly List<long> _targetIds = new List<long>();
        private readonly List<string> _deleteIds = new List<string>();

        #endregion

        #region Properties

        /// <summary>올리는 중인지. 다시 불러도 겹쳐 돌지 않게 합니다.</summary>
        public bool IsPushing
        {
            get { return _isPushing; }
        }

        public GoogleCalendarTarget Target
        {
            get { return _target; }
        }

        #endregion

        #region Initialization

        /// <param name="repository">올릴 일정이 있는 저장소.</param>
        /// <param name="secrets">OAuth 클라이언트 정보.</param>
        /// <param name="target">기본 캘린더 또는 공유 캘린더.</param>
        /// <param name="receiverFactory">로그인 응답을 받을 방법. 비우면 데스크톱 루프백.</param>
        public GoogleCalendarPusher(IScheduleRepository repository, GoogleClientSecrets secrets, GoogleCalendarTarget target = GoogleCalendarTarget.Primary, Func<IAuthRedirectReceiver> receiverFactory = null)
        {
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
            if (secrets == null)
            {
                throw new ArgumentNullException(nameof(secrets));
            }

            _target = target;
            ISaveSerializer serializer = new JsonUtilitySerializer();
            ITransport transport = new UnityWebRequestTransport();

            //== 토큰 엔드포인트는 인증 없이, 주소를 통째로 넘겨 부른다
            _tokenClient = new NetworkClient(new NetworkClientConfig(), transport, serializer);
            _auth = new GoogleAuthProvider(secrets, new GoogleTokenStore(), _tokenClient, receiverFactory);

            NetworkClientConfig calendarConfig = new NetworkClientConfig();
            calendarConfig.BaseUrl = CalendarBaseUrl;
            _calendarClient = new NetworkClient(calendarConfig, transport, serializer, _auth);

            if (target == GoogleCalendarTarget.Primary)
            {
                SetCalendar(PrimaryCalendarId);
            }
        }

        #endregion

        #region Public API

        /// <summary>올릴 일정과 지울 일정을 구글에 반영합니다. 예외를 던지지 않고 결과로 알립니다.</summary>
        /// <param name="allowLogin">로그인이 필요하면 브라우저를 열지. false 면 NeedsLogin 으로 멈춥니다.</param>
        public async UniTask<GooglePushResult> PushAsync(CancellationToken cancellationToken, bool allowLogin = true)
        {
            if (_isPushing)
            {
                return GooglePushResult.Busy();
            }

            _isPushing = true;
            try
            {
                string scope = _target == GoogleCalendarTarget.Shared ? GoogleAuthProvider.CalendarAppCreatedScope : GoogleAuthProvider.CalendarEventsScope;
                if (_auth.HasScope(scope) == false || await _auth.EnsureValidAsync(cancellationToken) == false)
                {
                    if (allowLogin == false)
                    {
                        return GooglePushResult.NeedsLogin();
                    }

                    if (await _auth.LoginAsync(cancellationToken, scope) == false)
                    {
                        return GooglePushResult.LoginFailed();
                    }
                }

                GooglePushResult result = new GooglePushResult();
                if (_target == GoogleCalendarTarget.Shared && await EnsureSharedCalendarAsync(result, cancellationToken) == false)
                {
                    return GooglePushResult.Error();
                }

                await PushEntriesAsync(result, cancellationToken);
                if (_target == GoogleCalendarTarget.Shared)
                {
                    await RemoveUnsharedAsync(result, cancellationToken);
                }

                await DeleteRemovedAsync(result, cancellationToken);

                Log.Info($"[Google] {_target} 캘린더 올리기 끝: {result}");
                return result;
            }
            catch (OperationCanceledException)
            {
                return GooglePushResult.Canceled();
            }
            catch (Exception e)
            {
                Log.Error($"[Google] {_target} 캘린더 올리는 중 예외: {e}");
                return GooglePushResult.Error();
            }
            finally
            {
                _isPushing = false;
            }
        }

        /// <summary>이 대상에 올릴 것(추가·수정·삭제)이 있는지. 자동으로 올릴지 정할 때 씁니다.</summary>
        public bool HasWork()
        {
            IReadOnlyList<ScheduleEntry> entries = _repository.GetAll();
            for (int i = 0; i < entries.Count; i++)
            {
                if (NeedsPush(entries[i]) || (_target == GoogleCalendarTarget.Shared && entries[i].NeedsSharedRemove))
                {
                    return true;
                }
            }

            return PendingDeletes().Count > 0;
        }

        /// <summary>공유 캘린더의 구글 캘린더 설정 화면(공유·초대) 주소. 공유 캘린더를 아직 만들지 않았으면 null.</summary>
        public static string GetSharedSettingsUrl()
        {
            string calendarId = SharedCalendarStore.Load();
            if (string.IsNullOrEmpty(calendarId))
            {
                return null;
            }

            //== 구글 캘린더 웹은 설정 주소에 캘린더 ID 를 base64 로 넣는다(끝 '=' 없이)
            string encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(calendarId)).TrimEnd('=');
            return SettingsBaseUrl + encoded;
        }

        public void Dispose()
        {
            _calendarClient.Dispose();
            _tokenClient.Dispose();
        }

        #endregion

        #region Private Helpers

        private void SetCalendar(string calendarId)
        {
            _calendarPath = "/calendars/" + Uri.EscapeDataString(calendarId);
            _eventsPath = _calendarPath + "/events";
        }

        //== 저장해 둔 공유 캘린더가 있으면 쓰고, 없거나 구글에서 지워졌으면 새로 만든다
        private async UniTask<bool> EnsureSharedCalendarAsync(GooglePushResult result, CancellationToken cancellationToken)
        {
            string calendarId = SharedCalendarStore.Load();
            if (string.IsNullOrEmpty(calendarId) == false)
            {
                NetworkResult<CalendarResponse> found = await _calendarClient.SendAsync<CalendarResponse>(new NetworkRequest(HttpVerb.Get, "/calendars/" + Uri.EscapeDataString(calendarId), null), cancellationToken);
                if (found.IsSuccess)
                {
                    SetCalendar(calendarId);
                    _timeZone = found.Value != null && string.IsNullOrEmpty(found.Value.timeZone) == false ? found.Value.timeZone : "UTC";
                    return true;
                }

                if (found.HttpStatusCode != 404 && found.HttpStatusCode != 410)
                {
                    Log.Error($"[Google] 공유 캘린더를 확인하지 못했다: {found}");
                    return false;
                }

                Log.Warning("[Google] 공유 캘린더가 구글에서 지워져 새로 만든다.");
            }

            CalendarBody body = new CalendarBody { summary = Texts.Get("share.calendar.name"), description = Texts.Get("share.calendar.desc") };
            byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(body));
            NetworkResult<CalendarResponse> created = await _calendarClient.SendAsync<CalendarResponse>(NetworkRequest.Post("/calendars", bytes).WithRetry(RetryPolicy.None), cancellationToken);
            if (created.IsSuccess == false || created.Value == null || string.IsNullOrEmpty(created.Value.id))
            {
                Log.Error($"[Google] 공유 캘린더를 만들지 못했다: {created}\n{Brief(created.Error.RawBody)}");
                return false;
            }

            SharedCalendarStore.Save(created.Value.id);
            SetCalendar(created.Value.id);
            _timeZone = string.IsNullOrEmpty(created.Value.timeZone) ? "UTC" : created.Value.timeZone;
            result.IsCalendarCreated = true;
            return true;
        }

        private bool NeedsPush(ScheduleEntry entry)
        {
            return _target == GoogleCalendarTarget.Shared ? entry.NeedsSharedPush : entry.NeedsGooglePush;
        }

        private string EventIdOf(ScheduleEntry entry)
        {
            return _target == GoogleCalendarTarget.Shared ? entry.SharedEventId : entry.GoogleEventId;
        }

        private void MarkPushed(ScheduleEntry entry, string eventId, long sentTicks)
        {
            if (_target == GoogleCalendarTarget.Shared)
            {
                _repository.MarkSharedPushed(entry.Id, eventId, sentTicks);
            }
            else
            {
                _repository.MarkGooglePushed(entry.Id, eventId, sentTicks);
            }
        }

        private IReadOnlyList<string> PendingDeletes()
        {
            return _target == GoogleCalendarTarget.Shared ? _repository.PendingSharedDeleteIds : _repository.PendingGoogleDeleteIds;
        }

        private void MarkDeleted(string eventId)
        {
            if (_target == GoogleCalendarTarget.Shared)
            {
                _repository.MarkSharedDeleted(eventId);
            }
            else
            {
                _repository.MarkGoogleDeleted(eventId);
            }
        }

        private async UniTask PushEntriesAsync(GooglePushResult result, CancellationToken cancellationToken)
        {
            _targetIds.Clear();
            IReadOnlyList<ScheduleEntry> entries = _repository.GetAll();
            for (int i = 0; i < entries.Count; i++)
            {
                if (NeedsPush(entries[i]))
                {
                    _targetIds.Add(entries[i].Id);
                }
            }

            bool isShared = _target == GoogleCalendarTarget.Shared;
            for (int i = 0; i < _targetIds.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                //== 기다리는 사이 지워지거나 공유를 껐을 수 있으므로 매번 다시 꺼낸다
                if (_repository.TryGet(_targetIds[i], out ScheduleEntry entry) == false || NeedsPush(entry) == false)
                {
                    continue;
                }

                long sentTicks = entry.UpdatedTicks;
                string timeZone = entry.IsRepeating && entry.IsAllDay == false ? await GetTimeZoneAsync(cancellationToken) : null;
                byte[] body = Encoding.UTF8.GetBytes(GoogleEventBody.Build(entry, timeZone, isShared));

                string eventId = EventIdOf(entry);
                if (string.IsNullOrEmpty(eventId) == false)
                {
                    NetworkResult<EventResponse> updated = await SendAsync(new NetworkRequest(HttpVerb.Put, EventPath(eventId), body), cancellationToken);
                    if (updated.IsSuccess)
                    {
                        MarkPushed(entry, eventId, sentTicks);
                        result.Updated++;
                        continue;
                    }

                    if (IsGone(updated) == false)
                    {
                        Fail(result, entry, updated);
                        continue;
                    }
                }

                //== 새 일정이거나, 구글에서 지워져(또는 공유 캘린더를 새로 만들어) 수정할 대상이 없으면 새로 추가한다
                NetworkResult<EventResponse> inserted = await SendAsync(NetworkRequest.Post(_eventsPath, body).WithRetry(RetryPolicy.None), cancellationToken);
                if (inserted.IsSuccess && inserted.Value != null && string.IsNullOrEmpty(inserted.Value.id) == false)
                {
                    MarkPushed(entry, inserted.Value.id, sentTicks);
                    result.Inserted++;
                }
                else
                {
                    Fail(result, entry, inserted);
                }
            }
        }

        //== 공유를 끈 일정을 공유 캘린더에서 지우고 기록을 지운다
        private async UniTask RemoveUnsharedAsync(GooglePushResult result, CancellationToken cancellationToken)
        {
            _targetIds.Clear();
            IReadOnlyList<ScheduleEntry> entries = _repository.GetAll();
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].NeedsSharedRemove)
                {
                    _targetIds.Add(entries[i].Id);
                }
            }

            for (int i = 0; i < _targetIds.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (_repository.TryGet(_targetIds[i], out ScheduleEntry entry) == false || entry.NeedsSharedRemove == false)
                {
                    continue;
                }

                NetworkResult<EventResponse> deleted = await SendAsync(NetworkRequest.Delete(EventPath(entry.SharedEventId)), cancellationToken);
                if (deleted.IsSuccess || IsGone(deleted))
                {
                    _repository.MarkSharedPushed(entry.Id, null, 0);
                    result.Deleted++;
                }
                else
                {
                    Fail(result, entry, deleted);
                }
            }
        }

        private async UniTask DeleteRemovedAsync(GooglePushResult result, CancellationToken cancellationToken)
        {
            _deleteIds.Clear();
            IReadOnlyList<string> pending = PendingDeletes();
            for (int i = 0; i < pending.Count; i++)
            {
                _deleteIds.Add(pending[i]);
            }

            for (int i = 0; i < _deleteIds.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                string eventId = _deleteIds[i];
                NetworkResult<EventResponse> deleted = await SendAsync(NetworkRequest.Delete(EventPath(eventId)), cancellationToken);
                if (deleted.IsSuccess || IsGone(deleted))
                {
                    MarkDeleted(eventId);
                    result.Deleted++;
                }
                else
                {
                    result.Failed++;
                    Log.Error($"[Google] 일정 삭제 실패({eventId}): {deleted}");
                }
            }
        }

        //== 구글은 반복하는 시간 일정에 시간대 이름을 요구한다. 캘린더 설정을 쓰고, 못 받으면 UTC(시각은 오프셋으로 정확하다)
        private async UniTask<string> GetTimeZoneAsync(CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(_timeZone) == false)
            {
                return _timeZone;
            }

            NetworkResult<CalendarResponse> response = await _calendarClient.SendAsync<CalendarResponse>(new NetworkRequest(HttpVerb.Get, _calendarPath, null), cancellationToken);
            if (response.IsSuccess && response.Value != null && string.IsNullOrEmpty(response.Value.timeZone) == false)
            {
                _timeZone = response.Value.timeZone;
            }
            else
            {
                Log.Warning($"[Google] 캘린더 시간대를 받지 못해 UTC 로 보낸다: {response}");
                _timeZone = "UTC";
            }

            return _timeZone;
        }

        private UniTask<NetworkResult<EventResponse>> SendAsync(NetworkRequest request, CancellationToken cancellationToken)
        {
            return _calendarClient.SendAsync<EventResponse>(request, cancellationToken);
        }

        private string EventPath(string eventId)
        {
            return _eventsPath + "/" + Uri.EscapeDataString(eventId);
        }

        //== 구글에 그 일정이 없다(지워졌거나 처음부터 없음)
        private static bool IsGone(NetworkResult<EventResponse> result)
        {
            return result.HttpStatusCode == 404 || result.HttpStatusCode == 410;
        }

        private static void Fail(GooglePushResult result, ScheduleEntry entry, NetworkResult<EventResponse> response)
        {
            result.Failed++;
            //== 로그는 배포 빌드에도 남으므로 일정 제목은 적지 않고(비밀 모드여도 남음) 번호만, 서버 응답은 앞부분만
            Log.Error($"[Google] 일정 #{entry.Id} 올리기 실패: {response}\n{Brief(response.Error.RawBody)}");
        }

        //== 서버 오류 응답 앞부분(진단용). 길면 자른다
        private static string Brief(string body)
        {
            const int MaxLength = 300;
            if (string.IsNullOrEmpty(body))
            {
                return string.Empty;
            }

            return body.Length > MaxLength ? body.Substring(0, MaxLength) + "…" : body;
        }

        #endregion
    }

    /// <summary>GoogleCalendarPusher 가 올릴 곳.</summary>
    public enum GoogleCalendarTarget
    {
        //== 로그인한 계정의 기본 캘린더. 모든 일정(사용자가 연동 메뉴를 누를 때)
        Primary = 0,

        //== 앱이 만든 공유 캘린더. 공유를 켠 일정만
        Shared
    }
}
