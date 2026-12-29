using System;
using System.Collections.Generic;
using Cocoa.Lib.Util;
using Cysharp.Threading.Tasks;
using Cocoa.Lib.Desktop;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Secret;
using DesktopSchedule.Data.Secret;
using DesktopSchedule.Platform.Windows;
using DesktopSchedule.UI;
using DesktopSchedule.UI.Dashboard;
using DesktopSchedule.UI.Quick;
using DesktopSchedule.UI.Secret;
using DesktopSchedule.UI.Settings;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 설정의 비밀 모드 켜기·끄기·비밀번호 바꾸기. App 오브젝트에 붙입니다. 시작할 때의 잠금은 SecretGate 가 맡습니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 켜기: 새 비밀번호를 두 번 받아 SecretLock 으로 기록과 키를 만들고, 앱 데이터(일정·할 일·메모·설정 등 SaveManager.Default 의 모든 키)와 문서 폴더의 백업 파일을
    /// 그 키로 암호화해 다시 씁니다. 다음 실행부터 시작할 때 비밀번호를 묻습니다.
    /// 바꾸기: 지금 비밀번호를 확인한 뒤 새 비밀번호의 키로 모두 다시 씁니다. 끄기: 지금 비밀번호를 확인한 뒤 평문으로 되돌리고 기록을 지웁니다.
    /// </para>
    /// <para>
    /// 비밀번호는 저장하지 않고, 확인값(SecretRecord)만 둡니다. 키 유도는 작업 스레드에서 합니다. 그 사이 창은 '확인하는 중' 으로 막힙니다.
    /// 캘린더 파일·메모 내보내기처럼 사용자가 직접 내보낸 파일과 구글 캘린더에 올린 일정은 암호화 대상이 아닙니다(설명에 적음).
    /// </para>
    /// <para>
    /// 자리 비움 잠금: PC 전체 입력이 Idle Sleep Minutes 동안 없으면 수면(휴식 모드)으로 바꾸고, 비밀 모드가 켜져 있으면 앱을 잠급니다(AppLock).
    /// 잠금을 풀 때, 그 수면이 입력 없음으로 시작된 것이면 함께 깨웁니다. 이미 수면 중이었으면(사용자가 휴식하기를 눌렀거나 업무 시간 밖) 잠금만 풉니다.
    /// 비밀 모드가 꺼져 있으면 잠그지 않고, 다시 입력이 들어오면 입력 없음으로 시작한 수면만 깨웁니다.
    /// 입력이 있었는지는 그때그때 Windows 에 묻기만 하고 저장하지 않습니다(사용 기록을 남기지 않는 원칙).
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class SecretModeController : MonoBehaviour
    {
        #region Fields

        [SerializeField]
        private AppBootstrap _app;

        [Tooltip("비밀번호를 받는 창(UI 오브젝트).")]
        [SerializeField]
        private SecretPasswordView _view;

        [Tooltip("결과를 알릴 말풍선.")]
        [SerializeField]
        private BubblePresenter _bubbles;

        [Tooltip("자리 비움에 들어갈 수면(휴식 모드). 비우면 씬에서 찾습니다.")]
        [SerializeField]
        private WorkModeController _workMode;

        private IUserActivity _activity;
        private float _nextIdleCheckTime;

        //== 이번 자리 비움으로 잠금·수면을 했는지, 수면을 우리가 켰는지
        private bool _isIdleTriggered;
        private bool _isSleepByIdle;

        //== 잠금 화면에서 틀린 횟수와 다시 해도 되는 시각
        private int _lockFailures;
        private float _lockRetryTime;

        #endregion

        #region Constants

        private const float IdleCheckSeconds = 1f;
        private const double ReturnThresholdSeconds = 1.0;
        private const int FreeAttempts = 3;
        private const float MaxDelaySeconds = 30f;

        #endregion

        #region Properties

        public bool IsEnabled
        {
            get { return SecretVault.IsEnabled; }
        }

        /// <summary>입력이 이 시간(분) 동안 없으면 수면 + (비밀 모드면) 잠금. 0 이면 끕니다. 설정 창이 넣습니다.</summary>
        public int IdleSleepMinutes { get; set; }

        #endregion

        #region Initialization

        private void Awake()
        {
            _activity = new WindowsUserActivity();
            if (_workMode == null)
            {
                _workMode = FindAnyObjectByType<WorkModeController>();
            }
        }

        private void OnEnable()
        {
            AppLock.UnlockRequested += ShowLock;
        }

        private void OnDisable()
        {
            AppLock.UnlockRequested -= ShowLock;
        }

        #endregion

        #region Unity Events

        private void Update()
        {
            if (Time.unscaledTime < _nextIdleCheckTime)
            {
                return;
            }

            _nextIdleCheckTime = Time.unscaledTime + IdleCheckSeconds;
            if (IdleSleepMinutes <= 0 && _isIdleTriggered == false)
            {
                return;
            }

            TimeSpan idle = _activity.IdleTime;
            if (_isIdleTriggered == false)
            {
                if (IdleSleepMinutes > 0 && idle.TotalMinutes >= IdleSleepMinutes && AppLock.IsLocked == false)
                {
                    EnterIdle();
                }

                return;
            }

            //== 잠그지 않은 자리 비움(비밀 모드 꺼짐): 돌아오면 우리가 켠 수면만 깨운다
            if (AppLock.IsLocked == false && idle.TotalSeconds < ReturnThresholdSeconds)
            {
                LeaveIdle();
            }
        }

        #endregion

        #region Public API

        /// <summary>지금 잠급니다(메뉴의 '잠그기'). 비밀 모드가 꺼져 있으면 아무것도 하지 않습니다.</summary>
        public void LockNow()
        {
            if (SecretVault.IsEnabled == false || AppLock.IsLocked)
            {
                return;
            }

            Lock();
        }

        /// <summary>설정 창의 '보안' 탭.</summary>
        public SettingsPage BuildSettingsPage()
        {
            return new SettingsPage("settings.tab.secret")
                .Header("settings.section.secret")
                .Toggle("secret.enabled", "secret.enabled.desc", () => SecretVault.IsEnabled, OnToggle, () => _view != null)
                .Button("secret.change", "secret.change.desc", "secret.change.button", OpenChange, () => _view != null && SecretVault.IsEnabled);
        }

        #endregion

        #region Private Helpers - Idle Lock

        private void EnterIdle()
        {
            _isIdleTriggered = true;
            _isSleepByIdle = false;
            if (_workMode != null && _workMode.IsResting == false)
            {
                _workMode.SetResting(true);
                _isSleepByIdle = true;
            }

            if (SecretVault.IsEnabled)
            {
                Lock();
            }
        }

        //== 자리 비움이 끝났을 때: 입력 없음으로 켠 수면만 깨운다. 그사이 사용자가 깨웠으면 그대로 둔다
        private void LeaveIdle()
        {
            if (_isSleepByIdle && _workMode != null && _workMode.IsResting)
            {
                _workMode.SetResting(false);
            }

            _isIdleTriggered = false;
            _isSleepByIdle = false;
        }

        private void Lock()
        {
            AppLock.IsLocked = true;
            _lockFailures = 0;
            _lockRetryTime = 0f;
            CloseOpenWindows();
            ShowLock();
            Log.Info("[Secret] 잠갔다.");
        }

        //== 잠기기 전에 열려 있던 창을 닫는다(일정 창은 닫을 때 쓰던 글을 임시 저장)
        private void CloseOpenWindows()
        {
            DashboardView dashboard = FindAnyObjectByType<DashboardView>();
            if (dashboard != null && dashboard.IsOpen)
            {
                dashboard.Close();
            }

            SettingsView settings = FindAnyObjectByType<SettingsView>();
            if (settings != null)
            {
                settings.Close();
            }

            QuickEntryView quick = FindAnyObjectByType<QuickEntryView>();
            if (quick != null)
            {
                quick.Close();
            }

            ContextMenuView menu = FindAnyObjectByType<ContextMenuView>();
            if (menu != null)
            {
                menu.Close();
            }
        }

        private void ShowLock()
        {
            if (AppLock.IsLocked == false || _view == null)
            {
                return;
            }

            if (_view.IsOpen == false)
            {
                _view.Open(new SecretPasswordRequest
                {
                    Title = Texts.Get("lock.title"),
                    Body = Texts.Get("lock.body"),
                    FieldLabels = new[] { Texts.Get("secret.field.current") },
                    SubmitLabel = Texts.Get("lock.unlock"),
                    OnSubmit = SubmitUnlock
                });
            }

            DesktopWindow.Current?.Focus();
        }

        private void SubmitUnlock(string[] values)
        {
            string password = values.Length > 0 ? values[0] : string.Empty;
            if (string.IsNullOrEmpty(password))
            {
                return;
            }

            float wait = _lockRetryTime - Time.unscaledTime;
            if (wait > 0f)
            {
                _view.SetError(Texts.Format("lock.wait", Mathf.CeilToInt(wait)));
                return;
            }

            _view.SetBusy(Texts.Get("secret.busy"));
            UnlockAsync(password).Forget();
        }

        private async UniTaskVoid UnlockAsync(string password)
        {
            bool isRight = await IsRightPasswordAsync(password);
            if (this == null)
            {
                return;
            }

            if (isRight == false)
            {
                _lockFailures++;
                if (_lockFailures >= FreeAttempts)
                {
                    _lockRetryTime = Time.unscaledTime + Mathf.Min(MaxDelaySeconds, Mathf.Pow(2f, _lockFailures - FreeAttempts + 1));
                }

                _view.SetError(Texts.Get("secret.error.wrong"));
                return;
            }

            AppLock.IsLocked = false;
            _view.Close();

            //== 입력 없음으로 시작한 수면이면 함께 깨우고, 원래 자고 있었으면 잠금만 푼다
            if (_isIdleTriggered)
            {
                LeaveIdle();
            }

            Log.Info("[Secret] 잠금을 풀었다.");
        }

        #endregion

        #region Private Helpers - Flows

        private void OnToggle(bool isOn)
        {
            if (_view == null || _view.IsOpen)
            {
                return;
            }

            if (isOn)
            {
                OpenEnable();
            }
            else
            {
                OpenDisable();
            }
        }

        private void OpenEnable()
        {
            _view.Open(new SecretPasswordRequest
            {
                Title = Texts.Get("secret.enable.title"),
                Body = Texts.Format("secret.enable.body", SecretLock.MinPasswordLength),
                FieldLabels = new[] { Texts.Get("secret.field.new"), Texts.Get("secret.field.confirm") },
                SubmitLabel = Texts.Get("secret.enable.button"),
                CancelLabel = Texts.Get("common.cancel"),
                OnSubmit = values => SubmitNew(null, values[0], values[1], false)
            });
        }

        private void OpenChange()
        {
            _view.Open(new SecretPasswordRequest
            {
                Title = Texts.Get("secret.change.title"),
                FieldLabels = new[] { Texts.Get("secret.field.current"), Texts.Get("secret.field.new"), Texts.Get("secret.field.confirm") },
                SubmitLabel = Texts.Get("secret.change.button"),
                CancelLabel = Texts.Get("common.cancel"),
                OnSubmit = values => SubmitNew(values[0], values[1], values[2], true)
            });
        }

        private void OpenDisable()
        {
            _view.Open(new SecretPasswordRequest
            {
                Title = Texts.Get("secret.disable.title"),
                Body = Texts.Get("secret.disable.body"),
                FieldLabels = new[] { Texts.Get("secret.field.current") },
                SubmitLabel = Texts.Get("secret.disable.button"),
                CancelLabel = Texts.Get("common.cancel"),
                OnSubmit = values => SubmitDisable(values[0])
            });
        }

        //== 켜기(current 없음) 또는 바꾸기
        private void SubmitNew(string current, string password, string confirm, bool isChange)
        {
            if (SecretLock.IsAcceptable(password) == false)
            {
                _view.SetError(Texts.Format("secret.error.short", SecretLock.MinPasswordLength));
                return;
            }

            if (password != confirm)
            {
                _view.SetError(Texts.Get("secret.error.mismatch"));
                return;
            }

            _view.SetBusy(Texts.Get("secret.busy"));
            ApplyNewAsync(current, password, isChange).Forget();
        }

        private async UniTaskVoid ApplyNewAsync(string current, string password, bool isChange)
        {
            SecretRecord stored = SecretVault.LoadRecord();
            Tuple<bool, SecretRecord, byte[]> result = await UniTask.RunOnThreadPool(() =>
            {
                if (isChange && SecretLock.TryUnlock(stored, current, out _) == false)
                {
                    return Tuple.Create(false, (SecretRecord)null, (byte[])null);
                }

                SecretRecord record = SecretLock.Create(password, out byte[] key);
                return Tuple.Create(true, record, key);
            });
            await UniTask.SwitchToMainThread();
            if (this == null)
            {
                return;
            }

            if (result.Item1 == false)
            {
                _view.SetError(Texts.Get("secret.error.wrong"));
                return;
            }

            Dictionary<string, string> backups = _app != null && _app.Backup != null ? _app.Backup.ReadAllPlain() : null;
            bool isDone = isChange ? SecretVault.ChangeKey(result.Item2, result.Item3) : SecretVault.Enable(result.Item2, result.Item3);
            if (backups != null)
            {
                isDone &= _app.Backup.WriteAll(backups);
            }

            Finish(isDone, isChange ? "secret.done.changed" : "secret.done.enabled");
        }

        //== 저장된 기록으로 비밀번호가 맞는지 작업 스레드에서 확인하고(느린 키 유도) 메인 스레드로 돌아온다
        private static async UniTask<bool> IsRightPasswordAsync(string password)
        {
            SecretRecord stored = SecretVault.LoadRecord();
            bool isRight = await UniTask.RunOnThreadPool(() => SecretLock.TryUnlock(stored, password, out _));
            await UniTask.SwitchToMainThread();
            return isRight;
        }

        private void SubmitDisable(string current)
        {
            if (string.IsNullOrEmpty(current))
            {
                return;
            }

            _view.SetBusy(Texts.Get("secret.busy"));
            DisableAsync(current).Forget();
        }

        private async UniTaskVoid DisableAsync(string current)
        {
            bool isRight = await IsRightPasswordAsync(current);
            if (this == null)
            {
                return;
            }

            if (isRight == false)
            {
                _view.SetError(Texts.Get("secret.error.wrong"));
                return;
            }

            //== 키가 있을 때 백업을 먼저 풀어 읽고, 평문으로 되돌린 뒤 다시 쓴다
            Dictionary<string, string> backups = _app != null && _app.Backup != null ? _app.Backup.ReadAllPlain() : null;
            bool isDone = SecretVault.Disable();
            if (backups != null)
            {
                isDone &= _app.Backup.WriteAll(backups);
            }

            Finish(isDone, "secret.done.disabled");
        }

        private void Finish(bool isDone, string doneKey)
        {
            _view.Close();
            if (isDone == false)
            {
                Log.Error("[Secret] 일부 데이터를 옮기지 못했다. 로그를 확인한다.");
            }

            if (_bubbles != null)
            {
                _bubbles.Say(Texts.Get("secret.title"), Texts.Get(isDone ? doneKey : "secret.done.partial"));
            }
        }

        #endregion
    }
}
