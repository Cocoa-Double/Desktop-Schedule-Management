using System;
using Cocoa.Lib.Desktop;
using Cocoa.Lib.Util;
using Cysharp.Threading.Tasks;
using DesktopSchedule.Core.Secret;
using DesktopSchedule.Data.Secret;
using DesktopSchedule.UI.Secret;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 비밀 모드의 시작 잠금. 잠금 기록이 있으면 앱의 다른 부분이 데이터를 읽기 전에 멈춰 두고 비밀번호를 받습니다. 씬 맨 위의 따로 된 오브젝트에 둡니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 가장 먼저 깨어나(DefaultExecutionOrder -10000) 잠금 기록을 보고, 켜져 있으면 Locked Roots(App, UI, 캐릭터)를 꺼서 그 Awake 가 돌지 않게 합니다.
    /// 비밀번호가 맞으면 SecretVault.Unlock 으로 저장소를 그 키로 바꾼 뒤 다시 켭니다. 그래서 일정·할 일·메모·설정을 처음 읽을 때부터 암호화된 파일을 풀어 읽습니다.
    /// DesktopWindow 는 끄지 않으므로 투명 창과 트레이(종료)는 그대로 동작합니다.
    /// </para>
    /// <para>
    /// 키 유도(PBKDF2 60만 번)는 몇백 ms 걸릴 수 있어 작업 스레드에서 합니다. 세 번 넘게 틀리면 틀릴 때마다 기다리는 시간이 늘어납니다(최대 30초).
    /// '비밀번호를 잊었어요' 를 두 번 누르면 앱 데이터를 지우고 새로 시작합니다(문서 폴더의 백업 파일은 남지만, 같은 비밀번호 없이는 열 수 없음).
    /// 현지화는 아직 준비 전이라 잠금 화면 글은 Windows 언어(한국어 또는 영어)로 고릅니다.
    /// </para>
    /// </remarks>
    [DefaultExecutionOrder(-10000)]
    [DisallowMultipleComponent]
    public sealed class SecretGate : MonoBehaviour
    {
        #region Constants

        private const int FreeAttempts = 3;
        private const float MaxDelaySeconds = 30f;

        #endregion

        #region Fields

        [Tooltip("잠금을 풀기 전까지 꺼 둘 오브젝트(App, UI, 캐릭터). 위에서부터 켭니다. DesktopWindow 는 넣지 않습니다.")]
        [SerializeField]
        private GameObject[] _lockedRoots = Array.Empty<GameObject>();

        [SerializeField]
        private SecretPasswordView _view;

        private SecretRecord _record;
        private SecretRecord _pending;
        private int _failures;
        private float _retryTime;
        private bool _isKorean;

        #endregion

        #region Properties

        /// <summary>잠금 화면을 띄운 채 기다리는 중인지.</summary>
        public static bool IsLocked { get; private set; }

        #endregion

        #region Initialization

        private void Awake()
        {
            _record = SecretVault.LoadRecord();
            _pending = SecretVault.LoadPendingRecord();
            if (_record == null && _pending == null)
            {
                return;
            }

            if (_view == null)
            {
                Log.Error("[Secret] 잠금 화면이 연결되지 않았다. 데이터를 열 수 없어 앱을 끈다.");
                Quit();
                return;
            }

            IsLocked = true;
            SetRootsActive(false);
            _isKorean = Application.systemLanguage == SystemLanguage.Korean;
            ShowLock();
        }

        #endregion

        #region Private Helpers

        private void ShowLock()
        {
            _view.Open(new SecretPasswordRequest
            {
                Title = L("잠겨 있어요", "Locked"),
                Body = L("비밀번호를 넣으면 일정·할 일·메모를 열어요.", "Enter your password to open your schedule, to-dos and memos."),
                FieldLabels = new[] { L("비밀번호", "Password") },
                SubmitLabel = L("열기", "Unlock"),
                DangerLabel = L("비밀번호를 잊었어요", "I forgot my password"),
                DangerConfirmLabel = L("되찾을 수 없어요. 다시 누르면 앱 데이터를 모두 지우고 새로 시작해요", "It can't be recovered. Click again to erase all app data and start over"),
                OnSubmit = OnSubmit,
                OnDanger = OnReset
            });

            DesktopWindow window = DesktopWindow.Current;
            if (window != null)
            {
                window.Focus();
            }
        }

        private void OnSubmit(string[] values)
        {
            string password = values.Length > 0 ? values[0] : string.Empty;
            if (string.IsNullOrEmpty(password))
            {
                return;
            }

            float wait = _retryTime - Time.unscaledTime;
            if (wait > 0f)
            {
                _view.SetError(L($"{Mathf.CeilToInt(wait)}초 뒤에 다시 해 주세요.", $"Try again in {Mathf.CeilToInt(wait)}s."));
                return;
            }

            _view.SetBusy(L("확인하는 중…", "Checking…"));
            UnlockAsync(password).Forget();
        }

        private async UniTaskVoid UnlockAsync(string password)
        {
            SecretRecord record = _record;
            SecretRecord pending = _pending;
            byte[] key = await UniTask.RunOnThreadPool(() =>
            {
                if (SecretLock.TryUnlock(record, password, out byte[] found))
                {
                    return found;
                }

                //== 비밀번호를 바꾸다 끊겼으면 새 비밀번호일 수도 있다
                return SecretLock.TryUnlock(pending, password, out found) ? found : null;
            });
            await UniTask.SwitchToMainThread();

            if (this == null)
            {
                return;
            }

            if (key == null)
            {
                _failures++;
                if (_failures >= FreeAttempts)
                {
                    _retryTime = Time.unscaledTime + Mathf.Min(MaxDelaySeconds, Mathf.Pow(2f, _failures - FreeAttempts + 1));
                }

                _view.SetError(L("비밀번호가 맞지 않아요.", "Wrong password."));
                return;
            }

            SecretVault.Unlock(key);
            Open();
        }

        private void OnReset()
        {
            SecretVault.ResetEverything();
            Open();
        }

        private void Open()
        {
            IsLocked = false;
            _view.Close();
            SetRootsActive(true);
        }

        private void SetRootsActive(bool isActive)
        {
            for (int i = 0; i < _lockedRoots.Length; i++)
            {
                if (_lockedRoots[i] != null)
                {
                    _lockedRoots[i].SetActive(isActive);
                }
            }
        }

        private string L(string korean, string english)
        {
            return _isKorean ? korean : english;
        }

        private static void Quit()
        {
            DesktopWindow window = DesktopWindow.Current;
            if (window != null)
            {
                window.Quit();
                return;
            }

            Application.Quit();
        }

        #endregion
    }
}
