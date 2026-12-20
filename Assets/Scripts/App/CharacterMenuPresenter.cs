using System.Collections.Generic;
using Cocoa.Lib.Desktop;
using Cocoa.Lib.Util;
using DesktopSchedule.Character;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Focus;
using DesktopSchedule.Core.Interaction;
using DesktopSchedule.UI;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 캐릭터를 우클릭하면 메뉴를 엽니다. 일정·메모·집중 타이머·구글 연동·설정·종료를 고를 수 있습니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Character 와 UI 는 서로 모르므로 App 이 둘을 잇습니다. 메뉴 항목을 늘릴 때는 BuildItems 에 추가합니다.
    /// 메뉴가 열린 동안 창이 클릭을 받게 하려면 ContextMenuView 와 같은 오브젝트에 ContextMenuHitTester 를 붙입니다.
    /// </para>
    /// <para>
    /// 연결한 것만 메뉴에 나옵니다. QuickEntryController → 빠른 입력, DashboardBinder → 일정·메모, NotificationController → 알림 보기·모두 읽음, FocusController → 집중 타이머, AppBootstrap → 구글 연동, SettingsController → 설정.
    /// 글은 열 때마다 현재 언어(Texts)로 만듭니다.
    /// 집중 타이머가 돌고 있으면 남은 시간과 일시정지·중지가 보입니다.
    /// 애니메이션 목록(개발 확인용)은 에디터에서 Show Animation Items 를 켰을 때만 맨 아래에 나옵니다. 빌드에는 나오지 않습니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class CharacterMenuPresenter : MonoBehaviour
    {
        #region Fields

        [SerializeField]
        private CharacterAnimator _character;

        [SerializeField]
        private CharacterPointer _pointer;

        [SerializeField]
        private ContextMenuView _menuView;

        [Tooltip("빠른 입력 메뉴. 비우면 나오지 않습니다.")]
        [SerializeField]
        private QuickEntryController _quickEntry;

        [Tooltip("일정·메모 창 메뉴. 비우면 나오지 않습니다.")]
        [SerializeField]
        private DashboardBinder _dashboard;

        [Tooltip("집중 타이머 메뉴. 비우면 나오지 않습니다.")]
        [SerializeField]
        private FocusController _focus;

        [Tooltip("구글 연동 메뉴를 보일 때 연결합니다. 비우면 메뉴에 나오지 않습니다.")]
        [SerializeField]
        private AppBootstrap _app;

        [Tooltip("알림 보기 메뉴. 비우면 나오지 않습니다.")]
        [SerializeField]
        private NotificationController _notifications;

        [Tooltip("설정 메뉴. 비우면 나오지 않습니다.")]
        [SerializeField]
        private SettingsController _settings;

        [Tooltip("시트의 모든 애니메이션을 메뉴 아래에 보입니다(개발 확인용, 에디터에서만).")]
        [SerializeField]
        private bool _showAnimationItems = true;

        [Tooltip("트레이로 보내기·종료 확인. 비우면 종료가 바로 끕니다.")]
        [SerializeField]
        private TrayController _tray;

        [Tooltip("휴식하기·깨우기 메뉴. 비우면 나오지 않습니다.")]
        [SerializeField]
        private WorkModeController _workMode;

        private readonly List<ContextMenuItem> _items = new List<ContextMenuItem>();
        private readonly List<string> _clipNames = new List<string>();

        #endregion

        #region Initialization

        private void Awake()
        {
            if (_character == null || _pointer == null || _menuView == null)
            {
                Log.Warning("[CharacterMenu] 캐릭터, 포인터, 메뉴 뷰 중 연결되지 않은 것이 있어 우클릭 메뉴를 끈다.");
                enabled = false;
            }
        }

        private void OnEnable()
        {
            if (_pointer != null)
            {
                _pointer.RightClicked += OnCharacterRightClicked;
            }
        }

        private void OnDisable()
        {
            if (_pointer != null)
            {
                _pointer.RightClicked -= OnCharacterRightClicked;
            }
        }

        #endregion

        #region Private Helpers

        private void OnCharacterRightClicked(Vector2 screenPosition)
        {
            //== 끄는 중에는 열지 않는다. 끌기가 끝나면 놓는 자리에서 메뉴가 갑자기 뜨는 것을 막는다
            DesktopWindow window = DesktopWindow.Current;
            if (window != null && window.IsDragging)
            {
                return;
            }

            BuildItems();
            _menuView.Open(_items, screenPosition);
        }

        //== 메뉴를 열 때마다 새로 만든다. 남은 시간, 재생 중 표시, 시트 변경이 바로 반영된다
        private void BuildItems()
        {
            _items.Clear();

            if (_quickEntry != null)
            {
                _items.Add(new ContextMenuItem((string.IsNullOrEmpty(_quickEntry.HotkeyLabel) ? Texts.Get("menu.quick_entry_plain") : Texts.Format("menu.quick_entry", _quickEntry.HotkeyLabel)), _quickEntry.Open));
                _items.Add(ContextMenuItem.CreateSeparator());
            }

            if (_dashboard != null && _dashboard.IsReady)
            {
                _items.Add(new ContextMenuItem(Texts.Get("menu.schedule_view"), _dashboard.OpenSchedule));
                _items.Add(new ContextMenuItem(Texts.Get("menu.schedule_add"), _dashboard.OpenNewSchedule));
                _items.Add(new ContextMenuItem(Texts.Get("menu.todo_today_add"), _dashboard.OpenTodayTodo));
                _items.Add(new ContextMenuItem(Texts.Get("menu.todo_view"), _dashboard.OpenTodo));
                _items.Add(new ContextMenuItem(Texts.Get("menu.search"), _dashboard.OpenSearch));
                _items.Add(new ContextMenuItem(Texts.Get("menu.memo_view"), _dashboard.OpenMemo));
                _items.Add(new ContextMenuItem(Texts.Get("menu.memo_write"), _dashboard.OpenNewMemo));
                _items.Add(ContextMenuItem.CreateSeparator());
            }

            if (_notifications != null && _notifications.IsEnabled && _dashboard != null && _dashboard.IsReady)
            {
                int unread = _notifications.UnreadCount;
                _items.Add(new ContextMenuItem(Texts.Format("menu.notifications", unread), _dashboard.OpenNotifications));
                if (unread > 0)
                {
                    _items.Add(new ContextMenuItem(Texts.Get("menu.notifications_read_all"), _notifications.MarkAllRead));
                }

                _items.Add(ContextMenuItem.CreateSeparator());
            }

            if (_focus != null && _focus.Timer != null)
            {
                AddFocusItems();
                _items.Add(ContextMenuItem.CreateSeparator());
            }

            if (_workMode != null)
            {
                _items.Add(new ContextMenuItem(Texts.Get(_workMode.IsResting ? "menu.wake" : "menu.rest"), _workMode.ToggleRest));
                _items.Add(ContextMenuItem.CreateSeparator());
            }

            if (_app != null)
            {
                _items.Add(_app.IsGooglePushing
                    ? new ContextMenuItem(Texts.Get("menu.google_pushing"), null)
                    : new ContextMenuItem(Texts.Get("menu.google_push"), _app.PushToGoogle));
                _items.Add(ContextMenuItem.CreateSeparator());
            }

            if (_settings != null)
            {
                _items.Add(new ContextMenuItem(Texts.Get("menu.settings"), _settings.Open));
                _items.Add(ContextMenuItem.CreateSeparator());
            }

            //== 개발 확인용이라 빌드에서는 켜 두어도 나오지 않는다
            if (_showAnimationItems && Application.isEditor)
            {
                AddAnimationItems();
                _items.Add(ContextMenuItem.CreateSeparator());
            }

            if (_tray != null)
            {
                _items.Add(new ContextMenuItem(Texts.Get("menu.to_tray"), _tray.HideToTray));
            }

            _items.Add(new ContextMenuItem(Texts.Get("menu.quit"), QuitApplication));
        }

        private void AddFocusItems()
        {
            FocusTimer timer = _focus.Timer;
            if (timer.IsRunning == false)
            {
                FocusPhase next = timer.NextPhase;
                int minutes = (int)timer.Settings.GetDuration(next).TotalMinutes;
                _items.Add(new ContextMenuItem(Texts.Format("menu.focus_start", FocusText.GetPhaseLabel(next), minutes), timer.StartNext));
            }
            else
            {
                string state = timer.IsPaused ? Texts.Get("focus.paused") : Texts.Format("menu.focus_remaining", FocusText.FormatRemaining(timer.Remaining));
                _items.Add(new ContextMenuItem($"{FocusText.GetPhaseLabel(timer.Phase)} · {state}", null));
                _items.Add(new ContextMenuItem(Texts.Get(timer.IsPaused ? "focus.resume" : "focus.pause"), timer.TogglePause));
                _items.Add(new ContextMenuItem(Texts.Get("focus.skip"), timer.Skip));
                _items.Add(new ContextMenuItem(Texts.Get("focus.stop"), _focus.Stop));
            }

            if (_dashboard != null && _dashboard.IsReady)
            {
                _items.Add(new ContextMenuItem(Texts.Get("menu.focus_open"), _dashboard.OpenFocus));
            }
        }

        private void AddAnimationItems()
        {
            _character.GetClipNames(_clipNames);
            string currentClip = _character.CurrentClipName;
            for (int i = 0; i < _clipNames.Count; i++)
            {
                string clipName = _clipNames[i];
                _items.Add(new ContextMenuItem(clipName, () => _character.PlayClip(clipName), clipName == currentClip));
            }

            if (_clipNames.Count == 0)
            {
                _items.Add(new ContextMenuItem(Texts.Get("menu.no_animation"), null));
            }
        }

        //== 트레이 처리가 있으면 설정에 따라 묻거나 트레이로 보내거나 끄고, 없으면 바로 끈다
        private void QuitApplication()
        {
            Log.Info("[CharacterMenu] 우클릭 메뉴에서 종료.");
            if (_tray != null)
            {
                _tray.RequestQuit();
                return;
            }

            TrayController.QuitNow();
        }

        #endregion
    }
}
