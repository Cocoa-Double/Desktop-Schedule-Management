using System;
using System.Threading;
using Cocoa.Lib.Util;
using Cysharp.Threading.Tasks;
using DesktopSchedule.Core.Common;
using UnityEngine;

namespace DesktopSchedule.Data.Sync
{
    /// <summary>
    /// 드라이브 동기화를 언제 돌릴지 정합니다. 데스크톱은 AppBootstrap, 모바일은 MobileApp 이 만들고 매 프레임 Tick 을 부릅니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 자동 동기화를 켜면 시작 몇 초 뒤 한 번, 그 뒤로 10분마다, 그리고 이 PC 에서 무언가 바꾸면 30초 뒤에 맞춥니다(연달아 고치면 마지막 변경 30초 뒤 한 번).
    /// 자동 동기화는 브라우저를 열지 않습니다. 로그인이 없으면 상태에 '로그인 필요'만 남기고, '지금 맞추기'(SyncNow)를 누르면 로그인합니다.
    /// '지금 맞추기'는 자동 동기화를 꺼 둬도 한 번 맞춥니다.
    /// </para>
    /// <para>
    /// 마지막 결과와 시각은 설정 창 표시용으로 메모리에만 둡니다(저장하지 않음). 서비스는 처음 맞출 때 createService 로 만들고,
    /// null 이면(OAuth 클라이언트 정보가 없음) LoginFailed 로 알린 뒤 다음에 다시 만들어 봅니다.
    /// </para>
    /// </remarks>
    public sealed class DriveSyncRunner : IDisposable
    {
        #region Constants

        private const float StartDelaySeconds = 5f;
        private const float PollSeconds = 600f;
        private const float ChangeDelaySeconds = 30f;

        #endregion

        #region Fields

        private readonly JsonScheduleRepository _schedules;
        private readonly JsonTodoRepository _todos;
        private readonly JsonMemoRepository _memos;
        private readonly IClock _clock;
        private readonly CancellationToken _lifetime;
        private readonly Func<DriveSyncService> _createService;
        private DriveSyncService _service;
        private bool _isEnabled;
        private bool _isRunning;

        //== 맞추는 중에 클라이언트가 바뀌면 끝난 뒤 버린다
        private bool _isResetPending;
        private float _nextAt = float.PositiveInfinity;

        #endregion

        #region Events

        /// <summary>한 번 맞춘 뒤. 두 번째 값은 사용자가 '지금 맞추기'를 눌렀는지.</summary>
        public event Action<DriveSyncResult, bool> Completed;

        #endregion

        #region Properties

        public bool IsEnabled
        {
            get { return _isEnabled; }
        }

        public bool IsRunning
        {
            get { return _isRunning; }
        }

        /// <summary>마지막 결과. 아직 맞춘 적 없으면 null.</summary>
        public DriveSyncResult LastResult { get; private set; }

        /// <summary>마지막으로 끝까지 맞춘 시각. 메모리에만 있습니다.</summary>
        public DateTime? LastCompletedAt { get; private set; }

        #endregion

        #region Initialization

        /// <param name="createService">동기화 서비스를 만듭니다. 클라이언트 정보가 없으면 null.</param>
        public DriveSyncRunner(JsonScheduleRepository schedules, JsonTodoRepository todos, JsonMemoRepository memos, IClock clock, CancellationToken lifetime, Func<DriveSyncService> createService)
        {
            _createService = createService ?? throw new ArgumentNullException(nameof(createService));
            _schedules = schedules;
            _todos = todos;
            _memos = memos;
            _clock = clock;
            _lifetime = lifetime;
            _schedules.Changed += OnLocalChanged;
            _todos.Changed += OnLocalChanged;
            _memos.Changed += OnLocalChanged;
        }

        public void Dispose()
        {
            _schedules.Changed -= OnLocalChanged;
            _todos.Changed -= OnLocalChanged;
            _memos.Changed -= OnLocalChanged;
            _service?.Dispose();
            _service = null;
        }

        #endregion

        #region Public API

        /// <summary>자동 동기화를 켜고 끕니다. syncNow 면 바로 한 번 맞추고, 필요하면 로그인합니다(설정에서 켤 때).</summary>
        public void SetEnabled(bool isEnabled, bool syncNow)
        {
            _isEnabled = isEnabled;
            if (isEnabled == false)
            {
                _nextAt = float.PositiveInfinity;
                return;
            }

            if (syncNow)
            {
                SyncNow();
            }
            else
            {
                _nextAt = Mathf.Min(_nextAt, Time.unscaledTime + StartDelaySeconds);
            }
        }

        /// <summary>자동 동기화가 켜져 있으면 몇 초 뒤 한 번 맞춥니다(모바일에서 앱을 다시 열었을 때).</summary>
        public void SyncSoon()
        {
            if (_isEnabled)
            {
                _nextAt = Mathf.Min(_nextAt, Time.unscaledTime + StartDelaySeconds);
            }
        }

        /// <summary>지금 한 번 맞춥니다. 로그인이 없으면 브라우저로 로그인합니다. 맞추는 중이면 무시합니다.</summary>
        public void SyncNow()
        {
            RunAsync(true).Forget();
        }

        /// <summary>구글 클라이언트가 바뀌었을 때. 지금 서비스를 버리고 다음 동기화 때 새 클라이언트로 다시 만듭니다(맞추는 중이면 끝난 뒤).</summary>
        public void ResetService()
        {
            if (_isRunning)
            {
                _isResetPending = true;
                return;
            }

            _service?.Dispose();
            _service = null;
        }

        /// <summary>동기화 비밀번호를 바꾼 뒤. 받은 파일을 다시 읽고 이 PC 파일을 새 비밀번호로 다시 올립니다(연달아 고치면 마지막 뒤 30초).</summary>
        public void OnSyncPasswordChanged()
        {
            _service?.ResetState();
            if (_isEnabled)
            {
                _nextAt = Time.unscaledTime + ChangeDelaySeconds;
            }
        }

        public void Tick(float now)
        {
            if (_isEnabled && _isRunning == false && now >= _nextAt)
            {
                RunAsync(false).Forget();
            }
        }

        /// <summary>설정 창에 보일 지금 상태 글.</summary>
        public string DescribeStatus()
        {
            if (_isRunning)
            {
                return Texts.Get("sync.status.running");
            }

            if (LastResult == null)
            {
                return Texts.Get(_isEnabled ? "sync.status.waiting" : "sync.status.never");
            }

            return Describe(LastResult, LastCompletedAt);
        }

        /// <summary>결과 하나를 글로. 끝까지 맞췄으면 시각과 기기 수, 아니면 이유.</summary>
        public static string Describe(DriveSyncResult result, DateTime? completedAt)
        {
            switch (result.Status)
            {
                case DriveSyncResult.Kind.Completed:
                    string text = Texts.Format("sync.status.done", completedAt.HasValue ? DateTimeInput.FormatTime(completedAt.Value) : "-", result.Devices);
                    return result.Unreadable > 0 ? text + " · " + Texts.Format("sync.status.unreadable", result.Unreadable) : text;
                case DriveSyncResult.Kind.NeedsLogin:
                    return Texts.Get("sync.status.needs_login");
                case DriveSyncResult.Kind.LoginFailed:
                    return Texts.Get("sync.status.login_failed");
                case DriveSyncResult.Kind.ApiDisabled:
                    return Texts.Get("sync.status.api_disabled");
                case DriveSyncResult.Kind.Locked:
                    return Texts.Get("sync.status.locked");
                case DriveSyncResult.Kind.NeedsSyncPassword:
                    return Texts.Get("sync.status.needs_password");
                case DriveSyncResult.Kind.SyncPasswordTooShort:
                    return Texts.Get("sync.status.password_short");
                case DriveSyncResult.Kind.ReadOnly:
                    return Texts.Get("sync.status.read_only");
                case DriveSyncResult.Kind.NoClient:
                    return Texts.Get("sync.status.no_client");
                default:
                    return Texts.Get("sync.status.error");
            }
        }

        #endregion

        #region Private Helpers

        private void OnLocalChanged()
        {
            //== 동기화가 반영한 변경은 다시 올릴 이유가 아니다
            if (_isEnabled == false || (_service != null && _service.IsApplying))
            {
                return;
            }

            _nextAt = Time.unscaledTime + ChangeDelaySeconds;
        }

        private async UniTaskVoid RunAsync(bool isManual)
        {
            if (_isRunning || _lifetime.IsCancellationRequested)
            {
                return;
            }

            _isRunning = true;
            DriveSyncResult result;
            try
            {
                if (_service == null)
                {
                    _service = _createService();
                    if (_service == null)
                    {
                        result = DriveSyncResult.Of(DriveSyncResult.Kind.NoClient);
                        Finish(result, isManual);
                        return;
                    }
                }

                result = await _service.SyncAsync(isManual, _lifetime);
            }
            catch (Exception e)
            {
                Log.Error($"[Sync] 동기화를 시작하지 못했다: {e}");
                result = DriveSyncResult.Of(DriveSyncResult.Kind.Error);
            }

            if (result.Status == DriveSyncResult.Kind.Canceled || result.Status == DriveSyncResult.Kind.Busy)
            {
                _isRunning = false;
                ApplyPendingReset();
                return;
            }

            Finish(result, isManual);
        }

        private void ApplyPendingReset()
        {
            if (_isResetPending)
            {
                _isResetPending = false;
                ResetService();
            }
        }

        private void Finish(DriveSyncResult result, bool isManual)
        {
            _isRunning = false;
            ApplyPendingReset();
            LastResult = result;
            if (result.Status == DriveSyncResult.Kind.Completed)
            {
                LastCompletedAt = _clock.Now;
            }

            //== 맞추는 동안 이 PC 에서 바꿨으면(OnLocalChanged) 그 시각을 지키고, 아니면 다음 주기로
            float next = Time.unscaledTime + PollSeconds;
            _nextAt = _isEnabled ? Mathf.Min(_nextAt > Time.unscaledTime ? _nextAt : next, next) : float.PositiveInfinity;
            Completed?.Invoke(result, isManual);
        }

        #endregion
    }
}
