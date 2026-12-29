using System;
using System.Collections.Generic;
using Cocoa.Lib.Desktop;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Common;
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
    /// <para>
    /// 숨길 때 캐릭터가 작업 표시줄로 쏙 들어가고(CharacterVanishEffect), 꺼낼 때 쏙 올라옵니다. 처음 숨길 때는 다시 꺼내는 법(트레이 아이콘 한 번 클릭, 단축키)을
    /// 안내 창(TrayHintView)으로 한 번 알리고, [숨기기] 를 눌러야 숨깁니다. 더블 클릭보다 한 번 클릭이 쉬우므로 아이콘은 한 번 누르면 나옵니다.
    /// </para>
    /// <para>
    /// 트레이 아이콘 툴팁: 앱 이름, 24시간 안의 다음 일정(오늘이면 시각만, 아니면 날짜와 시각), 안 읽은 알림 수, 숨긴 동안에는 꺼내는 방법을 보입니다.
    /// 몇 초마다 다시 만들어 바뀐 때만 트레이에 넣습니다. DesktopWindow 가 트레이를 다시 띄우며 툴팁을 기본값으로 돌려도 다음 확인 때 되돌립니다.
    /// </para>
    /// <para>
    /// 설정 '시작할 때 트레이로'(AppSettings.IsStartInTray)가 켜져 있으면 트레이 아이콘이 뜨는 대로 숨깁니다. 아이콘이 끝내 뜨지 않으면(Start In Tray Wait Seconds)
    /// 숨기지 않고 그대로 보입니다(되돌릴 길이 없으므로).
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

        [Tooltip("처음 트레이로 보낼 때 한 번 띄우는 안내 창. 비우면 안내 없이 숨깁니다.")]
        [SerializeField]
        private TrayHintView _hint;

        [Tooltip("숨기기·꺼내기 연출. 비우면 바로 숨기고 꺼냅니다.")]
        [SerializeField]
        private CharacterVanishEffect _effect;

        [Tooltip("종료 설정(묻기·트레이·종료)을 읽고 저장할 곳.")]
        [SerializeField]
        private SettingsController _settings;

        [Tooltip("일정 알람이 울리면 다시 나타나도록 알람을 받을 곳. 툴팁의 다음 일정도 여기서 읽습니다.")]
        [SerializeField]
        private AppBootstrap _app;

        [Tooltip("툴팁에 안 읽은 알림 수를 보일 때 읽을 곳. 비우면 보이지 않습니다.")]
        [SerializeField]
        private NotificationController _notifications;

        [Tooltip("툴팁에 휴식 중임을 보일 때 읽을 곳. 비우면 보이지 않습니다.")]
        [SerializeField]
        private WorkModeController _workMode;

        [Tooltip("툴팁을 다시 만들 간격(초).")]
        [SerializeField]
        private float _tooltipRefreshSeconds = 5f;

        [Tooltip("'시작할 때 트레이로' 일 때 트레이 아이콘이 뜨기를 기다릴 최대 시간(초). 넘으면 숨기지 않습니다.")]
        [SerializeField]
        private float _startInTrayWaitSeconds = 10f;

        //== 시작할 때 트레이로 보낼 차례를 기다리는 중이면 마감 시각(unscaled), 아니면 음수
        private float _startHideDeadline = -1f;

        private bool _isHidden;

        //== 숨기는 연출이 도는 중(다시 눌러도 무시)
        private bool _isHiding;

        //== 툴팁: 다음 확인 시각, 마지막으로 넣은 글, 다음 일정 찾기 버퍼
        private float _nextTooltipTime;
        private string _tooltip;
        private readonly List<ScheduleOccurrence> _occurrenceBuffer = new List<ScheduleOccurrence>();
        private readonly List<string> _tooltipLines = new List<string>(4);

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
            if (_settings != null && _settings.Settings.IsStartInTray)
            {
                _startHideDeadline = Time.unscaledTime + Mathf.Max(0f, _startInTrayWaitSeconds);
            }

            DesktopTray.LeftClicked += OnTrayLeftClicked;
            if (_app != null)
            {
                _app.AlarmTriggering += OnAlarmTriggering;
            }
        }

        private void Update()
        {
            UpdateStartInTray();
            if (Time.unscaledTime < _nextTooltipTime)
            {
                return;
            }

            _nextTooltipTime = Time.unscaledTime + Mathf.Max(1f, _tooltipRefreshSeconds);
            RefreshTooltip();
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

        /// <summary>캐릭터와 UI 를 숨깁니다. 트레이 아이콘이 없으면 하지 않습니다. 처음이면 안내 창을 먼저 띄웁니다.</summary>
        public void HideToTray()
        {
            if (_isHidden || _isHiding)
            {
                return;
            }

            if (CanHide == false)
            {
                Log.Warning("[Tray] 트레이 아이콘이 없어 트레이로 보내지 않는다.");
                return;
            }

            if (_hint != null && _hint.IsOpen)
            {
                return;
            }

            if (_hint != null && _settings != null && _settings.Settings.HasSeenTrayHint == false)
            {
                _hint.Open(_settings.Settings.DashboardHotkey, OnHintChosen);
                return;
            }

            Hide(true);
        }

        /// <summary>숨긴 캐릭터와 UI 를 다시 보입니다.</summary>
        public void Restore()
        {
            //== 쏙 들어가는 중이면 숨기지 않고 바로 다시 올라온다
            if (_isHiding)
            {
                _isHiding = false;
                if (_effect != null)
                {
                    _effect.PlayShow();
                }

                return;
            }

            if (_isHidden == false)
            {
                return;
            }

            _isHiding = false;
            SetHidden(false);
            if (_effect != null)
            {
                _effect.PlayShow();
            }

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

        //== 실제 숨기기. animate 면 쏙 들어간 뒤 숨긴다(시작할 때 트레이로는 연출 없이)
        private void Hide(bool animate)
        {
            //== 다음 실행에도 지금 자리로 복원되도록 숨기기 전에 저장
            DesktopWindow window = DesktopWindow.Current;
            if (window != null)
            {
                window.SaveNow();
            }

            if (animate && _effect != null && _effect.isActiveAndEnabled)
            {
                _isHiding = true;
                _effect.PlayHide(() =>
                {
                    if (_isHiding)
                    {
                        _isHiding = false;
                        SetHidden(true);
                        Log.Info("[Tray] 트레이로 보냄.");
                    }
                });
                return;
            }

            SetHidden(true);
            Log.Info("[Tray] 트레이로 보냄.");
        }

        private void OnHintChosen(bool isHide)
        {
            if (isHide == false)
            {
                return;
            }

            if (_settings != null)
            {
                _settings.MarkTrayHintSeen();
            }

            Hide(true);
        }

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
            _nextTooltipTime = 0f;
        }

        //== 앱 이름 / 다음 일정 / 안 읽은 알림 / 휴식 / 조용히 / (숨김) 꺼내는 방법. 바뀌었거나 다른 곳이 툴팁을 바꿨을 때만 넣는다
        private void RefreshTooltip()
        {
            if (DesktopTray.IsVisible == false)
            {
                return;
            }

            DateTime now = SystemClock.Default.Now;
            _tooltipLines.Clear();
            _tooltipLines.Add(Application.productName);
            _tooltipLines.Add(FormatNextSchedule(now));
            int unread = _notifications != null && _notifications.IsEnabled ? _notifications.UnreadCount : 0;
            if (unread > 0)
            {
                _tooltipLines.Add(Texts.Format("tray.tooltip.unread", unread));
            }

            if (_workMode != null && _workMode.IsResting)
            {
                _tooltipLines.Add(Texts.Get("tray.tooltip.resting"));
            }

            //== 발표·화면 공유·방해 금지라 소리와 메신저 말풍선을 쉬는 중
            if (QuietMode.IsQuiet)
            {
                _tooltipLines.Add(Texts.Get("tray.tooltip.quiet"));
            }

            if (_isHidden)
            {
                _tooltipLines.Add(Texts.Get("tray.tooltip.hidden"));
            }

            string tooltip = TrayTooltip.Compose(_tooltipLines);
            if (tooltip == _tooltip && DesktopTray.Tooltip == tooltip)
            {
                return;
            }

            _tooltip = tooltip;
            DesktopTray.Show(tooltip, DesktopTray.IconPath);
        }

        private string FormatNextSchedule(DateTime now)
        {
            if (_app == null || _app.Schedules == null)
            {
                return null;
            }

            if (UpcomingSchedule.TryFindNext(_app.Schedules.GetAll(), now, TimeSpan.FromHours(24), _occurrenceBuffer, out ScheduleOccurrence next) == false)
            {
                return Texts.Get("tray.tooltip.next_none");
            }

            string time = DateTimeInput.FormatTime(next.StartAt);
            string when = next.StartAt.Date == now.Date ? time : Texts.FormatDate(next.StartAt, "format.month_day") + " " + time;
            return Texts.Format("tray.tooltip.next", when, ScheduleText.TitleOf(next.Entry));
        }

        //== 시작할 때 트레이로: 아이콘이 떠서 되돌릴 길이 생기면 숨긴다. 마감까지 안 뜨면 그만둔다
        private void UpdateStartInTray()
        {
            if (_startHideDeadline < 0f)
            {
                return;
            }

            if (CanHide)
            {
                _startHideDeadline = -1f;
                Hide(false);
                return;
            }

            if (Time.unscaledTime >= _startHideDeadline)
            {
                _startHideDeadline = -1f;
                Log.Warning("[Tray] 트레이 아이콘이 뜨지 않아 시작할 때 트레이로 보내지 않는다.");
            }
        }

        private void OnTrayLeftClicked()
        {
            Restore();
        }

        //== 숨긴 동안 일정 알람이 울리면 놓치지 않게 캐릭터가 반응하기 전에 꺼낸다. 조용히 할 때는 꺼내지 않는다
        private void OnAlarmTriggering(ScheduleEntry entry)
        {
            //== 발표·화면 공유 중에는 꺼내지 않는다(화면에 고양이와 말풍선이 갑자기 나타나지 않게)
            if (QuietMode.IsQuiet)
            {
                return;
            }

            Restore();
        }

        #endregion
    }
}
