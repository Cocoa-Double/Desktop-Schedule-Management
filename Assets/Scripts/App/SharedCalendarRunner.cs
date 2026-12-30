using System;
using System.Threading;
using Cocoa.Lib.Util;
using Cysharp.Threading.Tasks;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Data.Google;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 공유를 켠 일정을 앱 전용 구글 '공유 캘린더'에 올리는 때를 정합니다(PC). 올리기는 GoogleCalendarPusher(Shared) 가 합니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 처음에는 사용자가 '공유 캘린더 올리기' 또는 '공유 캘린더에 초대하기'를 눌러야 합니다(로그인하고 캘린더를 만듦).
    /// 그 뒤로는 일정이 바뀔 때마다(휴대폰에서 바꿔 드라이브 동기화로 들어온 것 포함) 30초 모아 조용히 올립니다. 자동으로는 브라우저를 열지 않습니다.
    /// </para>
    /// <para>
    /// 초대는 앱이 하지 않고 구글 캘린더의 그 캘린더 설정 화면을 브라우저로 엽니다(설정의 '특정 사용자와 공유'). 공유 캘린더가 아직 없으면 먼저 올려서 만듭니다.
    /// </para>
    /// </remarks>
    public sealed class SharedCalendarRunner : IDisposable
    {
        #region Constants

        private const float AutoDelaySeconds = 30f;

        #endregion

        #region Fields

        private readonly IScheduleRepository _repository;
        private readonly CancellationToken _lifetime;
        private GoogleCalendarPusher _pusher;
        private float _now;
        private float _dueAt = -1f;
        private bool _isRunning;

        //== 올리는 중에 구글 클라이언트가 바뀌면 끝난 뒤 버린다
        private bool _isResetPending;

        #endregion

        #region Events

        /// <summary>한 번 올리기를 마쳤습니다. 두 번째 값은 사용자가 눌렀는지(자동이면 false).</summary>
        public event Action<GooglePushResult, bool> Completed;

        #endregion

        #region Properties

        public bool IsPushing
        {
            get { return _isRunning; }
        }

        #endregion

        #region Initialization

        public SharedCalendarRunner(IScheduleRepository repository, CancellationToken lifetime)
        {
            _repository = repository ?? throw new ArgumentNullException(nameof(repository));
            _lifetime = lifetime;
            _repository.Changed += OnChanged;
        }

        #endregion

        #region Public API

        /// <summary>매 프레임 부릅니다. 모아 둔 시각이 되면 조용히 올립니다.</summary>
        public void Tick(float now)
        {
            _now = now;
            if (_dueAt < 0f || now < _dueAt || _isRunning)
            {
                return;
            }

            _dueAt = -1f;
            RunAsync(false, false).Forget();
        }

        /// <summary>지금 올립니다. 로그인이 필요하면 브라우저를 엽니다.</summary>
        public void PushNow()
        {
            RunAsync(true, false).Forget();
        }

        /// <summary>공유 캘린더의 구글 캘린더 설정(초대) 화면을 엽니다. 아직 없으면 먼저 올려서 만듭니다.</summary>
        public void OpenInvite()
        {
            string url = GoogleCalendarPusher.GetSharedSettingsUrl();
            if (url != null)
            {
                Application.OpenURL(url);
                return;
            }

            RunAsync(true, true).Forget();
        }

        public void Dispose()
        {
            _repository.Changed -= OnChanged;
            _pusher?.Dispose();
            _pusher = null;
        }

        /// <summary>구글 클라이언트가 바뀌었을 때. 다음에 올릴 때 새 클라이언트로 다시 만듭니다(올리는 중이면 끝난 뒤).</summary>
        public void ResetClient()
        {
            if (_isRunning)
            {
                _isResetPending = true;
                return;
            }

            _pusher?.Dispose();
            _pusher = null;
        }

        #endregion

        #region Private Helpers

        //== 만든 적 있을 때만 자동으로 올린다. 올리는 중에 기록(MarkSharedPushed)으로 바뀐 것도 오지만, 그때는 할 일이 없어 건너뛴다
        private void OnChanged()
        {
            if (_dueAt < 0f && SharedCalendarStore.Exists())
            {
                _dueAt = _now + AutoDelaySeconds;
            }
        }

        private async UniTaskVoid RunAsync(bool isManual, bool openInviteAfter)
        {
            if (_isRunning)
            {
                return;
            }

            if (_pusher == null)
            {
                if (GoogleClientSecrets.TryLoad(out GoogleClientSecrets secrets) == false)
                {
                    if (isManual)
                    {
                        Completed?.Invoke(GooglePushResult.LoginFailed(), true);
                    }

                    return;
                }

                _pusher = new GoogleCalendarPusher(_repository, secrets, GoogleCalendarTarget.Shared);
            }

            if (isManual == false && _pusher.HasWork() == false)
            {
                return;
            }

            _isRunning = true;
            GooglePushResult result;
            try
            {
                result = await _pusher.PushAsync(_lifetime, isManual);
            }
            finally
            {
                _isRunning = false;
                if (_isResetPending)
                {
                    _isResetPending = false;
                    ResetClient();
                }
            }

            if (result.Status == GooglePushResult.Kind.Canceled || result.Status == GooglePushResult.Kind.Busy)
            {
                return;
            }

            if (result.IsAllSucceeded == false)
            {
                Log.Warning($"[App] 공유 캘린더에 모두 올리지 못했다: {result}");
            }

            if (openInviteAfter && result.Status == GooglePushResult.Kind.Completed)
            {
                string url = GoogleCalendarPusher.GetSharedSettingsUrl();
                if (url != null)
                {
                    Application.OpenURL(url);
                }
            }

            Completed?.Invoke(result, isManual);
        }

        #endregion
    }
}
