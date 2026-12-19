using System;
using Cocoa.Lib.Desktop;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.UI.Quit;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 트레이로 보내기(캐릭터와 창을 숨기고 앱은 계속 실행)와 종료 확인. App 오브젝트에 붙입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 트레이로 보내면 캐릭터 오브젝트를 끄고 화면에 그리는 UI(창, 말풍선, 메뉴와 그 히트 테스터)를 끕니다. 그러면 투명 창 전체가 클릭 통과가 되어
    /// 화면에 아무것도 남지 않습니다. 일정 알람·알림 모으기·백업은 그대로 돌아갑니다.
    /// 트레이 아이콘을 왼쪽 클릭하거나 트레이 메뉴의 '캐릭터 보이기' 를 누르면 다시 나타납니다. 숨긴 동안 일정 알람이 울리면 바로 다시 나타납니다.
    /// </para>
    /// <para>
    /// 종료를 누르면 설정(Quit Action)에 따라 묻거나(QuitPromptView), 바로 트레이로 보내거나, 바로 끕니다. 트레이 아이콘이 없으면(등록 실패, 꺼짐)
    /// 숨기면 되돌릴 길이 없으므로 트레이로 보내지 않습니다. 에디터에서는 DesktopWindow 인스펙터의 트레이 모의 메뉴로 되돌릴 수 있어 허용합니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class TrayController : MonoBehaviour
    {
        #region Nested Types

        /// <summary>종료를 눌렀을 때 할 일. AppSettings.QuitAction 에 숫자로 저장됩니다.</summary>
        public enum QuitAction
        {
            Ask = 0,
            Tray = 1,
            Quit = 2
        }

        #endregion

        #region Fields

        [Tooltip("숨길 캐릭터 오브젝트(Neko_parts).")]
        [SerializeField]
        private GameObject _character;

        [Tooltip("숨길 UI 컴포넌트(창, 말풍선, 메뉴, 빠른 입력, 그 히트 테스터). 동작을 맡은 컴포넌트(Presenter, Binder)는 넣지 않습니다.")]
        [SerializeField]
        private Behaviour[] _uiViews = Array.Empty<Behaviour>();

        [Tooltip("종료 확인 창.")]
        [SerializeField]
        private QuitPromptView _prompt;

        [Tooltip("종료 설정(묻기·트레이·종료)을 읽고 저장할 곳.")]
        [SerializeField]
        private SettingsController _settings;

        [Tooltip("일정 알람이 울리면 다시 나타나도록 알람을 받을 곳.")]
        [SerializeField]
        private AppBootstrap _app;

        private bool _isHidden;

        #endregion

        #region Events

        /// <summary>숨김 상태가 바뀌었다(true = 트레이로 감).</summary>
        public event Action<bool> HiddenChanged;

        #endregion

        #region Properties

        public bool IsHidden
        {
            get { return _isHidden; }
        }

        /// <summary>
        /// 지금 트레이로 보낼 수 있는지. 실제 트레이 아이콘이 떠 있어야 합니다(숨긴 뒤 되돌릴 길). 에디터는 인스펙터 모의 메뉴가 있어 허용합니다.
        /// </summary>
        public bool CanHide
        {
            get
            {
                if (Application.isEditor)
                {
                    return true;
                }

                return DesktopTray.IsSupported && DesktopTray.IsVisible && DesktopTray.IsIconFailed == false;
            }
        }

        #endregion

        #region Initialization

        private void Start()
        {
            DesktopTray.LeftClicked += OnTrayLeftClicked;
            if (_app != null)
            {
                _app.AlarmTriggering += OnAlarmTriggering;
            }
        }

        private void OnDestroy()
        {
            DesktopTray.LeftClicked -= OnTrayLeftClicked;
            if (_app != null)
            {
                _app.AlarmTriggering -= OnAlarmTriggering;
            }
        }

        #endregion

        #region Public API

        /// <summary>캐릭터와 UI 를 숨깁니다. 트레이 아이콘이 없으면 하지 않습니다.</summary>
        public void HideToTray()
        {
            if (_isHidden)
            {
                return;
            }

            if (CanHide == false)
            {
                Log.Warning("[Tray] 트레이 아이콘이 없어 트레이로 보내지 않는다.");
                return;
            }

            //== 다음 실행에도 지금 자리로 복원되도록 숨기기 전에 저장
            DesktopWindow window = DesktopWindow.Current;
            if (window != null)
            {
                window.SaveNow();
            }

            SetHidden(true);
            Log.Info("[Tray] 트레이로 보냄.");
        }

        /// <summary>숨긴 캐릭터와 UI 를 다시 보입니다.</summary>
        public void Restore()
        {
            if (_isHidden == false)
            {
                return;
            }

            SetHidden(false);
            Log.Info("[Tray] 트레이에서 꺼냄.");
        }

        public void ToggleHidden()
        {
            if (_isHidden)
            {
                Restore();
            }
            else
            {
                HideToTray();
            }
        }

        /// <summary>종료를 눌렀다. 설정에 따라 묻거나, 트레이로 보내거나, 끕니다.</summary>
        public void RequestQuit()
        {
            QuitAction action = _settings != null ? (QuitAction)_settings.QuitAction : QuitAction.Ask;
            switch (action)
            {
                case QuitAction.Tray when CanHide:
                    HideToTray();
                    return;
                case QuitAction.Quit:
                    QuitNow();
                    return;
            }

            if (_prompt == null)
            {
                QuitNow();
                return;
            }

            _prompt.Open(CanHide, OnPromptChosen);
        }

        /// <summary>확인 없이 끕니다. DesktopWindow 가 있으면 설정·위치를 저장하고 끕니다(에디터에서는 플레이 모드를 끝냄).</summary>
        public static void QuitNow()
        {
            Log.Info("[Tray] 종료.");
            DesktopWindow window = DesktopWindow.Current;
            if (window != null)
            {
                window.Quit();
                return;
            }

            Application.Quit();
        }

        #endregion

        #region Private Helpers

        private void OnPromptChosen(QuitPromptView.Choice choice, bool remember)
        {
            switch (choice)
            {
                case QuitPromptView.Choice.Tray:
                    if (remember && _settings != null)
                    {
                        _settings.QuitAction = (int)QuitAction.Tray;
                    }

                    HideToTray();
                    break;
                case QuitPromptView.Choice.Quit:
                    if (remember && _settings != null)
                    {
                        _settings.QuitAction = (int)QuitAction.Quit;
                    }

                    QuitNow();
                    break;
            }
        }

        private void SetHidden(bool hidden)
        {
            _isHidden = hidden;
            if (_character != null)
            {
                _character.SetActive(hidden == false);
            }

            for (int i = 0; i < _uiViews.Length; i++)
            {
                if (_uiViews[i] != null)
                {
                    _uiViews[i].enabled = hidden == false;
                }
            }

            HiddenChanged?.Invoke(hidden);
        }

        private void OnTrayLeftClicked()
        {
            Restore();
        }

        //== 숨긴 동안 일정 알람이 울리면 놓치지 않게 캐릭터가 반응하기 전에 꺼낸다
        private void OnAlarmTriggering(ScheduleEntry entry)
        {
            Restore();
        }

        #endregion
    }
}
