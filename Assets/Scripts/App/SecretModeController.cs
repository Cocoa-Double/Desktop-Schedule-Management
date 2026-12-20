using System;
using System.Collections.Generic;
using Cocoa.Lib.Util;
using Cysharp.Threading.Tasks;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Secret;
using DesktopSchedule.Data.Secret;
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

        #endregion

        #region Properties

        public bool IsEnabled
        {
            get { return SecretVault.IsEnabled; }
        }

        #endregion

        #region Public API

        /// <summary>설정 창의 '보안' 탭.</summary>
        public SettingsPage BuildSettingsPage()
        {
            return new SettingsPage("settings.tab.secret")
                .Header("settings.section.secret")
                .Toggle("secret.enabled", "secret.enabled.desc", () => SecretVault.IsEnabled, OnToggle, () => _view != null)
                .Button("secret.change", "secret.change.desc", "secret.change.button", OpenChange, () => _view != null && SecretVault.IsEnabled);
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
            SecretRecord stored = SecretVault.LoadRecord();
            bool isRight = await UniTask.RunOnThreadPool(() => SecretLock.TryUnlock(stored, current, out _));
            await UniTask.SwitchToMainThread();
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
