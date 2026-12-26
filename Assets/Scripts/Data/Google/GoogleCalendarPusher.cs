using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using Cocoa.Lib.Network;
using Cocoa.Lib.Save;
using Cocoa.Lib.Util;
using Cysharp.Threading.Tasks;
using DesktopSchedule.Core.Google;
using DesktopSchedule.Core.Schedule;

namespace DesktopSchedule.Data.Google
{
    /// <summary>
    /// 로컬 일정을 구글 캘린더(기본 캘린더)에 올립니다. 사용자가 연동 메뉴를 눌렀을 때만 PushAsync 를 부릅니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 한쪽 방향입니다. 구글에서 받아 오지 않고, 로컬 일정이 기준입니다. 구글에서 고친 내용은 다음에 그 일정을 로컬에서 고쳐 올리면 덮어씁니다.
    /// </para>
    /// <list type="bullet">
    /// <item>올린 적 없는 일정(NeedsGooglePush 이고 구글 ID 없음) → 추가(POST).</item>
    /// <item>올린 뒤 고친 일정 → 수정(PUT). 구글에서 지워져 404·410 이면 새로 추가합니다.</item>
    /// <item>로컬에서 지운 일정(PendingGoogleDeleteIds) → 삭제(DELETE). 이미 없으면(404·410) 지운 것으로 봅니다.</item>
    /// </list>
    /// <para>
    /// 저장된 로그인이 없거나 만료됐으면 먼저 브라우저로 로그인합니다. 추가는 시간 초과 뒤 재시도하면 중복될 수 있어 재시도하지 않고, 다음 연동 때 다시 올립니다.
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
            public string timeZone;
        }

        #endregion

        #region Constants

        private const string CalendarBaseUrl = "https://www.googleapis.com/calendar/v3";

        #endregion

        #region Fields

        private readonly IScheduleRepository _repository;
        private readonly GoogleAuthProvider _auth;
        private readonly NetworkClient _tokenClient;
        private readonly NetworkClient _calendarClient;
        private readonly string _eventsPath;
        private readonly string _calendarPath;

        //== 반복하는 시간 일정에 넣을 캘린더 시간대(IANA). 한 번 받아 둔다
        private string _timeZone;

        private bool _isPushing;

        //== 반복 중에 저장소 목록이 바뀌어도 흔들리지 않게 Id 만 먼저 모은다
        private readonly List<long> _targetIds = new List<long>();
        private readonly List<string> _deleteIds = new List<string>();

        #endregion

        #region Properties

        /// <summary>올리는 중인지. 메뉴를 다시 눌러도 겹쳐 돌지 않게 합니다.</summary>
        public bool IsPushing
        {
            get { return _isPushing; }
        }

        #endregion

        #region Initialization

        /// <param name="repository">올릴 일정이 있는 저장소.</param>
        /// <param name="secrets">데스크톱 OAuth 클라이언트 정보.</param>
        /// <param name="calendarId">올릴 캘린더. 기본은 로그인한 계정의 기본 캘린더(primary).</param>
        public GoogleCalendarPusher(IScheduleRepository repository, GoogleClientSecrets secrets, string calendarId = "primary")
        {
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
            if (secrets == null)
            {
                throw new ArgumentNullException(nameof(secrets));
            }

            ISaveSerializer serializer = new JsonUtilitySerializer();
            ITransport transport = new UnityWebRequestTransport();

            //== 토큰 엔드포인트는 인증 없이, 주소를 통째로 넘겨 부른다
            _tokenClient = new NetworkClient(new NetworkClientConfig(), transport, serializer);
            _auth = new GoogleAuthProvider(secrets, new GoogleTokenStore(), _tokenClient);

            NetworkClientConfig calendarConfig = new NetworkClientConfig();
            calendarConfig.BaseUrl = CalendarBaseUrl;
            _calendarClient = new NetworkClient(calendarConfig, transport, serializer, _auth);

            _calendarPath = "/calendars/" + Uri.EscapeDataString(calendarId);
            _eventsPath = _calendarPath + "/events";
        }

        #endregion

        #region Public API

        /// <summary>올릴 일정과 지울 일정을 구글에 반영합니다. 예외를 던지지 않고 결과로 알립니다.</summary>
        public async UniTask<GooglePushResult> PushAsync(CancellationToken cancellationToken)
        {
            if (_isPushing)
            {
                return GooglePushResult.Busy();
            }

            _isPushing = true;
            try
            {
                if (await EnsureLoginAsync(cancellationToken) == false)
                {
                    return GooglePushResult.LoginFailed();
                }

                GooglePushResult result = new GooglePushResult();
                await PushEntriesAsync(result, cancellationToken);
                await DeleteRemovedAsync(result, cancellationToken);

                Log.Info($"[Google] 연동 끝: {result}");
                return result;
            }
            catch (OperationCanceledException)
            {
                return GooglePushResult.Canceled();
            }
            catch (Exception e)
            {
                Log.Error($"[Google] 연동 중 예외: {e}");
                return GooglePushResult.Error();
            }
            finally
            {
                _isPushing = false;
            }
        }

        /// <summary>저장된 구글 로그인을 지웁니다. 다음 연동 때 다시 로그인합니다.</summary>
        public void Logout()
        {
            _auth.ClearTokens();
        }

        public void Dispose()
        {
            _calendarClient.Dispose();
            _tokenClient.Dispose();
        }

        #endregion

        #region Private Helpers

        //== 드라이브 동기화로만 로그인했으면 캘린더 범위가 없으므로 캘린더 범위로 다시 로그인한다
        private async UniTask<bool> EnsureLoginAsync(CancellationToken cancellationToken)
        {
            if (_auth.HasScope(GoogleAuthProvider.CalendarEventsScope) && await _auth.EnsureValidAsync(cancellationToken))
            {
                return true;
            }

            return await _auth.LoginAsync(cancellationToken, GoogleAuthProvider.CalendarEventsScope);
        }

        private async UniTask PushEntriesAsync(GooglePushResult result, CancellationToken cancellationToken)
        {
            _targetIds.Clear();
            IReadOnlyList<ScheduleEntry> entries = _repository.GetAll();
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].NeedsGooglePush)
                {
                    _targetIds.Add(entries[i].Id);
                }
            }

            for (int i = 0; i < _targetIds.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                //== 기다리는 사이 지워졌을 수 있으므로 매번 다시 꺼낸다
                if (_repository.TryGet(_targetIds[i], out ScheduleEntry entry) == false)
                {
                    continue;
                }

                long sentTicks = entry.UpdatedTicks;
                string timeZone = entry.IsRepeating && entry.IsAllDay == false ? await GetTimeZoneAsync(cancellationToken) : null;
                byte[] body = Encoding.UTF8.GetBytes(GoogleEventBody.Build(entry, timeZone));

                if (entry.HasGoogleEvent)
                {
                    NetworkResult<EventResponse> updated = await SendAsync(new NetworkRequest(HttpVerb.Put, EventPath(entry.GoogleEventId), body), cancellationToken);
                    if (updated.IsSuccess)
                    {
                        _repository.MarkGooglePushed(entry.Id, entry.GoogleEventId, sentTicks);
                        result.Updated++;
                        continue;
                    }

                    if (IsGone(updated) == false)
                    {
                        Fail(result, entry, updated);
                        continue;
                    }
                }

                //== 새 일정이거나, 구글에서 지워져 수정할 대상이 없으면 새로 추가한다
                NetworkResult<EventResponse> inserted = await SendAsync(NetworkRequest.Post(_eventsPath, body).WithRetry(RetryPolicy.None), cancellationToken);
                if (inserted.IsSuccess && inserted.Value != null && string.IsNullOrEmpty(inserted.Value.id) == false)
                {
                    _repository.MarkGooglePushed(entry.Id, inserted.Value.id, sentTicks);
                    result.Inserted++;
                }
                else
                {
                    Fail(result, entry, inserted);
                }
            }
        }

        private async UniTask DeleteRemovedAsync(GooglePushResult result, CancellationToken cancellationToken)
        {
            _deleteIds.Clear();
            IReadOnlyList<string> pending = _repository.PendingGoogleDeleteIds;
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
                    _repository.MarkGoogleDeleted(eventId);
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
            Log.Error($"[Google] '{entry.Title}' 올리기 실패: {response}\n{response.Error.RawBody}");
        }

        #endregion
    }
}
