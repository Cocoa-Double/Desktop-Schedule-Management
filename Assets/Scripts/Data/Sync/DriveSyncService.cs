using System;
using System.Collections.Generic;
using System.Threading;
using Cocoa.Lib.Network;
using Cocoa.Lib.Save;
using Cocoa.Lib.Util;
using Cysharp.Threading.Tasks;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Secret;
using DesktopSchedule.Core.Sync;
using DesktopSchedule.Data.Google;
using DesktopSchedule.Data.Secret;
using UnityEngine;

namespace DesktopSchedule.Data.Sync
{
    /// <summary>
    /// 사용자 구글 드라이브의 앱 전용 폴더를 거쳐 기기끼리 일정·할 일·메모를 맞춥니다. 개발자 서버는 없습니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 기기마다 자기 파일 device-&lt;기기 ID&gt;.json 하나만 쓰고 다른 기기 파일은 읽기만 합니다. 한 번 맞출 때:
    /// 파일 목록 → 바뀐 다른 기기 파일만 받기 → 이 PC 내용과 합치기(SyncEngine, 나중에 고친 쪽이 이김) → 저장소에 반영(ApplySync) → 이 PC 파일 올리기.
    /// 올릴 내용이 지난번과 같으면 올리지 않습니다. 받은 파일은 수정 시각(modifiedTime)이 같으면 다시 받지 않습니다.
    /// </para>
    /// <para>
    /// 동기화 비밀번호(SyncPasswordStore)를 정해 두면 올리는 파일을 그 비밀번호로 암호화합니다(SyncCipher, SyncEnvelope). 모든 기기에 같은 동기화 비밀번호를 넣어야
    /// 서로 읽히고, 다르면 그 기기 파일은 읽지 못한 것으로 셉니다. 기기마다 따로 정하는 비밀 모드 비밀번호와는 별개입니다.
    /// 비밀 모드면 잠금을 푼 동안만 맞추고, 동기화 비밀번호가 없으면 기기 안 데이터를 평문으로 내보내지 않도록 맞추지 않습니다(NeedsSyncPassword).
    /// </para>
    /// <para>
    /// 로그인은 캘린더 올리기와 같은 구글 로그인을 나눠 쓰고 drive.appdata 범위만 더합니다. 자동 동기화(allowLogin=false)는 브라우저를 열지 않고 NeedsLogin 으로 끝냅니다.
    /// 파일에는 사용자가 쓴 내용과 지운 표시만 담고, 앱 사용 기록이나 기기 이름은 넣지 않습니다(ARCHITECTURE §0). 메인 스레드에서만 씁니다.
    /// </para>
    /// </remarks>
    public sealed class DriveSyncService : IDisposable
    {
        #region Nested Types

        private sealed class CachedFile
        {
            public string ModifiedTime;
            public SyncDocument Document;
        }

        #endregion

        #region Constants

        public const string FilePrefix = "device-";
        public const string FileSuffix = ".json";

        #endregion

        #region Fields

        private readonly JsonScheduleRepository _schedules;
        private readonly JsonTodoRepository _todos;
        private readonly JsonMemoRepository _memos;
        private readonly IClock _clock;
        private readonly NetworkClient _tokenClient;
        private readonly GoogleAuthProvider _auth;
        private readonly DriveAppDataClient _drive;
        private readonly string _deviceId;
        private readonly SyncPasswordStore _passwords = new SyncPasswordStore();

        //== 지금 동기화 비밀번호의 암호기. 비밀번호가 없으면 null(평문)
        private SyncCipher _cipher;

        //== 파일 ID → 받은 내용. 수정 시각이 같으면 다시 받지 않는다
        private readonly Dictionary<string, CachedFile> _cache = new Dictionary<string, CachedFile>();
        private readonly List<SyncDocument> _others = new List<SyncDocument>();
        private readonly HashSet<string> _seen = new HashSet<string>();
        private string _ownFileId;

        //== 지난번에 올린 내용(쓴 시각을 뺀 JSON)과 그때 쓴 키(소금, 평문이면 빈 글). 같으면 다시 올리지 않는다
        private string _lastUploaded;
        private string _lastUploadKey;

        //== UploadIfChangedAsync 가 이번에 올렸는지
        private bool _lastUploadedThisRun;
        private bool _isSyncing;
        private bool _isApplying;

        #endregion

        #region Properties

        public string DeviceId
        {
            get { return _deviceId; }
        }

        public bool IsSyncing
        {
            get { return _isSyncing; }
        }

        /// <summary>합친 결과를 저장소에 반영하는 중인지. 저장소 Changed 를 이 PC 의 변경으로 세지 않을 때 씁니다.</summary>
        public bool IsApplying
        {
            get { return _isApplying; }
        }

        /// <summary>드라이브 범위로 로그인해 두었는지. 없으면 자동 동기화는 NeedsLogin 으로 끝납니다.</summary>
        public bool HasLogin
        {
            get { return _auth.HasScope(GoogleAuthProvider.DriveAppDataScope); }
        }

        #endregion

        #region Initialization

        /// <param name="receiverFactory">로그인 응답을 받을 곳. 비우면 데스크톱 루프백, 모바일은 딥링크 수신기.</param>
        public DriveSyncService(JsonScheduleRepository schedules, JsonTodoRepository todos, JsonMemoRepository memos, GoogleClientSecrets secrets, IClock clock = null, Func<IAuthRedirectReceiver> receiverFactory = null)
        {
            _schedules = schedules ?? throw new ArgumentNullException(nameof(schedules));
            _todos = todos ?? throw new ArgumentNullException(nameof(todos));
            _memos = memos ?? throw new ArgumentNullException(nameof(memos));
            if (secrets == null)
            {
                throw new ArgumentNullException(nameof(secrets));
            }

            _clock = clock ?? SystemClock.Default;
            _deviceId = SyncDeviceStore.GetOrCreate();
            _tokenClient = new NetworkClient(new NetworkClientConfig(), new UnityWebRequestTransport(), new JsonUtilitySerializer());
            _auth = new GoogleAuthProvider(secrets, new GoogleTokenStore(), _tokenClient, receiverFactory);
            _drive = new DriveAppDataClient(_auth);
        }

        #endregion

        #region Public API

        /// <summary>
        /// 한 번 맞춥니다. 예외를 던지지 않고 결과로 알립니다.
        /// </summary>
        /// <param name="allowLogin">드라이브 로그인이 없을 때 브라우저로 로그인할지. 사용자가 누른 동기화만 true.</param>
        public async UniTask<DriveSyncResult> SyncAsync(bool allowLogin, CancellationToken cancellationToken)
        {
            if (_isSyncing)
            {
                return DriveSyncResult.Of(DriveSyncResult.Kind.Busy);
            }

            if (SecretVault.IsEnabled && SecretVault.IsUnlocked == false)
            {
                return DriveSyncResult.Of(DriveSyncResult.Kind.Locked);
            }

            if (_schedules.IsReadOnly || _todos.IsReadOnly || _memos.IsReadOnly)
            {
                Log.Warning("[Sync] 저장 파일을 읽지 못한 상태라 동기화하지 않는다.");
                return DriveSyncResult.Of(DriveSyncResult.Kind.ReadOnly);
            }

            DriveSyncResult.Kind passwordStatus = PrepareCipher();
            if (passwordStatus != DriveSyncResult.Kind.Completed)
            {
                return DriveSyncResult.Of(passwordStatus);
            }

            _isSyncing = true;
            try
            {
                if (await EnsureLoginAsync(allowLogin, cancellationToken) == false)
                {
                    return DriveSyncResult.Of(allowLogin ? DriveSyncResult.Kind.LoginFailed : DriveSyncResult.Kind.NeedsLogin);
                }

                NetworkResult<List<DriveAppDataClient.DriveFile>> list = await _drive.ListAsync(FilePrefix, cancellationToken);
                if (list.IsSuccess == false)
                {
                    return Fail("파일 목록", list.Error);
                }

                int unreadable = await ReadOthersAsync(list.Value, cancellationToken);

                DateTime now = _clock.Now;
                SyncOutcome outcome = SyncEngine.Merge(CreateLocalDocument(now), _others, SyncEngine.PruneBefore(now), out int skipped);
                int changes = Apply(outcome);

                SyncDocument mine = CreateLocalDocument(now);
                DriveSyncResult.Kind uploadStatus = await UploadIfChangedAsync(mine, cancellationToken);
                if (uploadStatus != DriveSyncResult.Kind.Completed)
                {
                    return DriveSyncResult.Of(uploadStatus);
                }

                DriveSyncResult result = DriveSyncResult.Completed(Math.Max(0, _others.Count - skipped), changes, _lastUploadedThisRun, unreadable + skipped);
                Log.Info($"[Sync] 드라이브 동기화 끝: {result}");
                return result;
            }
            catch (OperationCanceledException)
            {
                return DriveSyncResult.Of(DriveSyncResult.Kind.Canceled);
            }
            catch (Exception e)
            {
                Log.Error($"[Sync] 드라이브 동기화 중 예외: {e}");
                return DriveSyncResult.Of(DriveSyncResult.Kind.Error);
            }
            finally
            {
                _isApplying = false;
                _isSyncing = false;
            }
        }

        /// <summary>다음 동기화 때 바뀐 게 없어도 이 PC 파일을 다시 올리고 다른 기기 파일도 다시 받게 합니다(비밀 모드를 켜고 끄거나 비밀번호를 바꾼 뒤).</summary>
        public void ResetState()
        {
            _cache.Clear();
            _lastUploaded = null;
            _cipher = null;
        }

        public void Dispose()
        {
            _drive.Dispose();
            _tokenClient.Dispose();
        }

        #endregion

        #region Private Helpers

        //== 동기화 비밀번호를 읽어 암호기를 맞춘다. 비밀번호가 바뀌었으면 받은 파일을 다시 읽고 이 PC 파일을 다시 올린다
        private DriveSyncResult.Kind PrepareCipher()
        {
            string password = _passwords.GetPassword();
            if (string.IsNullOrEmpty(password))
            {
                if (SecretVault.IsEnabled)
                {
                    return DriveSyncResult.Kind.NeedsSyncPassword;
                }

                if (_cipher != null)
                {
                    ResetState();
                }

                return DriveSyncResult.Kind.Completed;
            }

            if (SecretLock.IsAcceptable(password) == false)
            {
                return DriveSyncResult.Kind.SyncPasswordTooShort;
            }

            if (_cipher == null || _cipher.Password != password)
            {
                _cache.Clear();
                _lastUploaded = null;
                _cipher = new SyncCipher(password);
            }

            return DriveSyncResult.Kind.Completed;
        }

        private async UniTask<bool> EnsureLoginAsync(bool allowLogin, CancellationToken cancellationToken)
        {
            if (_auth.HasScope(GoogleAuthProvider.DriveAppDataScope) && await _auth.EnsureValidAsync(cancellationToken))
            {
                return true;
            }

            if (allowLogin == false)
            {
                return false;
            }

            return await _auth.LoginAsync(cancellationToken, GoogleAuthProvider.DriveAppDataScope) && _auth.HasScope(GoogleAuthProvider.DriveAppDataScope);
        }

        //== 다른 기기 파일을 _others 에 모은다. 읽지 못한 파일 수를 돌려준다
        private async UniTask<int> ReadOthersAsync(List<DriveAppDataClient.DriveFile> files, CancellationToken cancellationToken)
        {
            _others.Clear();
            _seen.Clear();
            _ownFileId = null;
            string ownName = FilePrefix + _deviceId + FileSuffix;
            int unreadable = 0;

            for (int i = 0; i < files.Count; i++)
            {
                DriveAppDataClient.DriveFile file = files[i];
                if (file.name == ownName)
                {
                    _ownFileId = _ownFileId ?? file.id;
                    continue;
                }

                if (file.name.EndsWith(FileSuffix, StringComparison.Ordinal) == false)
                {
                    continue;
                }

                _seen.Add(file.id);
                if (_cache.TryGetValue(file.id, out CachedFile cached) == false || cached.ModifiedTime != file.modifiedTime)
                {
                    NetworkResult<string> downloaded = await _drive.DownloadAsync(file.id, cancellationToken);
                    if (downloaded.IsSuccess == false)
                    {
                        //== 받지 못한 기기는 이번에 빼고 합친다. 다음 번에 다시 받는다(캐시에 넣지 않음)
                        Log.Warning($"[Sync] {file.name} 을 받지 못했다: {downloaded.Error}");
                        unreadable++;
                        continue;
                    }

                    cached = new CachedFile { ModifiedTime = file.modifiedTime, Document = await ParseAsync(file.name, downloaded.Value, cancellationToken) };
                    _cache[file.id] = cached;
                }

                if (cached.Document != null)
                {
                    _others.Add(cached.Document);
                }
                else
                {
                    unreadable++;
                }
            }

            //== 지워진 기기 파일은 캐시에서도 뺀다
            List<string> stale = null;
            foreach (string id in _cache.Keys)
            {
                if (_seen.Contains(id) == false)
                {
                    (stale ?? (stale = new List<string>())).Add(id);
                }
            }

            if (stale != null)
            {
                for (int i = 0; i < stale.Count; i++)
                {
                    _cache.Remove(stale[i]);
                }
            }

            return unreadable;
        }

        private async UniTask<SyncDocument> ParseAsync(string name, string text, CancellationToken cancellationToken)
        {
            string json = text;
            if (SyncEnvelope.IsSealed(text))
            {
                if (_cipher == null)
                {
                    Log.Warning($"[Sync] {name} 은 동기화 비밀번호로 암호화돼 있다. 이 PC 에도 같은 동기화 비밀번호를 넣어야 읽는다.");
                    return null;
                }

                json = await _cipher.OpenAsync(text, cancellationToken);
                if (json == null)
                {
                    Log.Warning($"[Sync] {name} 을 풀지 못했다. 동기화 비밀번호가 다른 기기와 다르다.");
                    return null;
                }
            }
            else if (text == null || text.TrimStart().StartsWith("{", StringComparison.Ordinal) == false)
            {
                Log.Warning($"[Sync] {name} 은 알 수 없는 형식이다.");
                return null;
            }

            try
            {
                SyncDocument document = JsonUtility.FromJson<SyncDocument>(json);
                if (document == null || document.IsSupported == false)
                {
                    Log.Warning($"[Sync] {name} 은 읽을 수 없는 형식이다(버전 {document?.Version}).");
                    return null;
                }

                document.Normalize();
                return document;
            }
            catch (Exception e)
            {
                Log.Warning($"[Sync] {name} 을 읽지 못했다: {e.Message}");
                return null;
            }
        }

        private SyncDocument CreateLocalDocument(DateTime now)
        {
            return SyncDocument.Create(_deviceId, now, _schedules.Export(), _todos.Export(), _memos.Export());
        }

        private int Apply(SyncOutcome outcome)
        {
            _isApplying = true;
            try
            {
                int changes = Math.Max(0, _schedules.ApplySync(outcome.Schedules.Items, outcome.Schedules.Deleted));
                changes += Math.Max(0, _todos.ApplySync(outcome.Todos.Items, outcome.Todos.Deleted));
                changes += Math.Max(0, _memos.ApplySync(outcome.Memos.Items, outcome.Memos.Deleted));
                return changes;
            }
            finally
            {
                _isApplying = false;
            }
        }

        private async UniTask<DriveSyncResult.Kind> UploadIfChangedAsync(SyncDocument mine, CancellationToken cancellationToken)
        {
            _lastUploadedThisRun = false;
            long writtenTicks = mine.WrittenTicks;
            mine.WrittenTicks = 0;
            string comparable = JsonUtility.ToJson(mine);
            byte[] salt = _cipher != null ? _passwords.GetOrCreateSalt() : null;
            string uploadKey = salt != null ? Convert.ToBase64String(salt) : string.Empty;
            if (_ownFileId != null && comparable == _lastUploaded && uploadKey == _lastUploadKey)
            {
                return DriveSyncResult.Kind.Completed;
            }

            mine.WrittenTicks = writtenTicks;
            string json = JsonUtility.ToJson(mine);
            string text = _cipher != null ? await _cipher.SealAsync(json, salt, cancellationToken) : json;
            if (_ownFileId != null)
            {
                NetworkResult<DriveAppDataClient.DriveFile> updated = await _drive.UpdateAsync(_ownFileId, text, cancellationToken);
                if (updated.IsSuccess == false && updated.HttpStatusCode != 404)
                {
                    return Fail("올리기", updated.Error).Status;
                }

                if (updated.IsSuccess == false)
                {
                    _ownFileId = null;
                }
            }

            if (_ownFileId == null)
            {
                NetworkResult<DriveAppDataClient.DriveFile> created = await _drive.CreateAsync(FilePrefix + _deviceId + FileSuffix, text, cancellationToken);
                if (created.IsSuccess == false || created.Value == null || string.IsNullOrEmpty(created.Value.id))
                {
                    return Fail("만들기", created.Error).Status;
                }

                _ownFileId = created.Value.id;
            }

            _lastUploaded = comparable;
            _lastUploadKey = uploadKey;
            _lastUploadedThisRun = true;
            return DriveSyncResult.Kind.Completed;
        }

        //== 범위가 모자라면 다음엔 다시 로그인하게 하고, Drive API 가 꺼져 있으면 따로 알린다
        private DriveSyncResult Fail(string step, NetworkError error)
        {
            string body = error.RawBody ?? string.Empty;
            if (error.HttpStatusCode == 403 && (body.IndexOf("accessNotConfigured", StringComparison.Ordinal) >= 0 || body.IndexOf("SERVICE_DISABLED", StringComparison.Ordinal) >= 0))
            {
                Log.Error("[Sync] 구글 클라우드 프로젝트에서 Google Drive API 가 꺼져 있다. API 라이브러리에서 켜야 한다.");
                return DriveSyncResult.Of(DriveSyncResult.Kind.ApiDisabled);
            }

            if (error.HttpStatusCode == 403 && (body.IndexOf("insufficient", StringComparison.OrdinalIgnoreCase) >= 0 || body.IndexOf("SCOPE_INSUFFICIENT", StringComparison.Ordinal) >= 0))
            {
                Log.Warning("[Sync] 저장된 로그인에 드라이브 권한이 없다. 다음에 다시 로그인한다.");
                _auth.ForgetGrantedScopes();
                return DriveSyncResult.Of(DriveSyncResult.Kind.NeedsLogin);
            }

            if (error.Status == NetworkStatus.Unauthorized)
            {
                return DriveSyncResult.Of(DriveSyncResult.Kind.NeedsLogin);
            }

            Log.Error($"[Sync] 드라이브 {step} 실패: {error}");
            return DriveSyncResult.Of(DriveSyncResult.Kind.Error);
        }

        #endregion
    }
}
