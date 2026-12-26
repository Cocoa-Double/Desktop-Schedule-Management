using System;
using System.Collections.Generic;
using Cocoa.Lib.Desktop;
using Cocoa.Lib.Util;
using DesktopSchedule.Character;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Focus;
using DesktopSchedule.Core.Interaction;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.UI;
using DesktopSchedule.UI.Bubble;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 고양이를 누르는 일을 정합니다. 한 번 누르면 '지금·다음' 요약 말풍선, 머리를 두 번 누르거나 우클릭하면 메뉴입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Character 와 UI 는 서로 모르므로 App 이 둘을 잇습니다. 한 번·두 번 클릭은 같은 오브젝트의 CharacterDesktopController 가 알려 줍니다.
    /// 메뉴가 열린 동안 창이 클릭을 받게 하려면 ContextMenuView 와 같은 오브젝트에 ContextMenuHitTester 를 붙입니다.
    /// </para>
    /// <para>
    /// 메뉴는 지금 할 수 있는 것부터 평평하게 늘어놓습니다(하위 메뉴 없음).
    /// 맨 위에 오늘 다음 일정(누르면 일정 창), 그 아래 안 끝낸 할 일 최대 3개(체크 상자를 누르면 바로 끝냄 + [되돌리기] 말풍선),
    /// 빠른 입력·일정 창·찾기(오른쪽 열에 단축키), 알림·집중·휴식, 설정·숨기기·종료 순입니다. 연결한 것만 나옵니다.
    /// 글은 열 때마다 현재 언어(Texts)로 만듭니다.
    /// 애니메이션 목록(개발 확인용)은 에디터에서 Show Animation Items 를 켰을 때만 맨 아래에 나옵니다. 빌드에는 나오지 않습니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class CharacterMenuPresenter : MonoBehaviour
    {
        #region Constants

        //== 메뉴에 보일 할 일 수
        private const int MenuTodoCount = 3;

        //== 일정 제목·할 일 글을 이 글자 수에서 자른다(메뉴가 옆으로 길어지지 않게)
        private const int MenuTextLength = 16;

        //== 메뉴 맨 위 다음 일정을 찾는 범위(지금부터)
        private static readonly TimeSpan NextLookahead = TimeSpan.FromHours(24);

        #endregion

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

        [Tooltip("구글 연동 메뉴, 다음 일정·할 일을 보일 때 연결합니다. 비우면 메뉴에 나오지 않습니다.")]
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

        [Tooltip("한 번 클릭 요약, 할 일 끝냄 알림 말풍선. 비우면 씬에서 찾습니다.")]
        [SerializeField]
        private BubblePresenter _bubbles;

        [Tooltip("잠그기 메뉴(비밀 모드가 켜져 있을 때). 비우면 씬에서 찾습니다.")]
        [SerializeField]
        private SecretModeController _secret;

        [Tooltip("메뉴 오른쪽 열에 보일 단축키. 비우면 씬에서 찾습니다.")]
        [SerializeField]
        private HotkeyController _hotkeys;

        private readonly List<ContextMenuItem> _items = new List<ContextMenuItem>();
        private readonly List<string> _clipNames = new List<string>();
        private readonly List<ScheduleOccurrence> _occurrences = new List<ScheduleOccurrence>();

        //== 한 번·두 번 클릭을 알려 주는 곳(캐릭터 오브젝트)
        private CharacterDesktopController _desktop;

        #endregion

        #region Initialization

        private void Awake()
        {
            if (_character == null || _pointer == null || _menuView == null)
            {
                Log.Warning("[CharacterMenu] 캐릭터, 포인터, 메뉴 뷰 중 연결되지 않은 것이 있어 우클릭 메뉴를 끈다.");
                enabled = false;
                return;
            }

            _desktop = _character.GetComponent<CharacterDesktopController>();
            if (_bubbles == null)
            {
                _bubbles = FindAnyObjectByType<BubblePresenter>();
            }

            if (_hotkeys == null)
            {
                _hotkeys = FindAnyObjectByType<HotkeyController>();
            }

            if (_secret == null)
            {
                _secret = FindAnyObjectByType<SecretModeController>();
            }
        }

        private void OnEnable()
        {
            if (_pointer != null)
            {
                _pointer.RightClicked += OnCharacterRightClicked;
            }

            if (_desktop != null)
            {
                _desktop.SingleClicked += OnSingleClicked;
                _desktop.DoubleClicked += OnDoubleClicked;
            }
        }

        private void OnDisable()
        {
            if (_pointer != null)
            {
                _pointer.RightClicked -= OnCharacterRightClicked;
            }

            if (_desktop != null)
            {
                _desktop.SingleClicked -= OnSingleClicked;
                _desktop.DoubleClicked -= OnDoubleClicked;
            }
        }

        #endregion

        #region Public API

        /// <summary>메뉴를 엽니다. screenPosition 은 화면 좌표(왼쪽 아래 원점).</summary>
        public void OpenMenu(Vector2 screenPosition)
        {
            if (AppLock.BlockIfLocked())
            {
                return;
            }

            //== 끄는 중에는 열지 않는다. 끌기가 끝나면 놓는 자리에서 메뉴가 갑자기 뜨는 것을 막는다
            DesktopWindow window = DesktopWindow.Current;
            if (window != null && window.IsDragging)
            {
                return;
            }

            BuildItems();
            _menuView.Open(_items, screenPosition);
        }

        #endregion

        #region Private Helpers - Clicks

        private void OnCharacterRightClicked(Vector2 screenPosition)
        {
            OpenMenu(screenPosition);
        }

        //== 한 번: 메뉴가 열려 있지 않을 때만 요약 말풍선
        private void OnSingleClicked(CharacterPart part, Vector2 screenPosition)
        {
            if (_menuView.IsOpen || _bubbles == null)
            {
                return;
            }

            _bubbles.SayGlance();
        }

        //== 두 번: 머리일 때만 메뉴. 다른 부위는 한 번 클릭 반응만 하고 아무것도 열지 않는다
        private void OnDoubleClicked(CharacterPart part, Vector2 screenPosition)
        {
            if (part == CharacterPart.Head)
            {
                OpenMenu(screenPosition);
            }
        }

        #endregion

        #region Private Helpers - Items

        //== 메뉴를 열 때마다 새로 만든다. 남은 시간, 할 일, 재생 중 표시가 바로 반영된다
        private void BuildItems()
        {
            _items.Clear();

            bool isNowAdded = AddNextSchedule();
            isNowAdded |= AddTodos();
            if (isNowAdded)
            {
                _items.Add(ContextMenuItem.CreateSeparator());
            }

            if (_quickEntry != null)
            {
                _items.Add(new ContextMenuItem(Texts.Get("menu.quick_entry_plain"), _quickEntry.Open).WithShortcut(_quickEntry.HotkeyLabel));
            }

            if (_dashboard != null && _dashboard.IsReady)
            {
                _items.Add(new ContextMenuItem(Texts.Get("menu.open_window"), _dashboard.OpenToday).WithShortcut(GetHotkey(HotkeyController.Command.Dashboard)));
                _items.Add(new ContextMenuItem(Texts.Get("menu.search"), _dashboard.OpenSearch).WithShortcut(GetHotkey(HotkeyController.Command.Search)));
            }

            if (_items.Count > 0 && _items[_items.Count - 1].IsSeparator == false)
            {
                _items.Add(ContextMenuItem.CreateSeparator());
            }

            int before = _items.Count;
            if (_notifications != null && _notifications.IsEnabled && _dashboard != null && _dashboard.IsReady)
            {
                int unread = _notifications.UnreadCount;
                _items.Add(new ContextMenuItem(Texts.Format("menu.notifications", unread), _dashboard.OpenNotifications));
                if (unread > 0)
                {
                    _items.Add(new ContextMenuItem(Texts.Get("menu.notifications_read_all"), _notifications.MarkAllRead));
                }
            }

            if (_focus != null && _focus.Timer != null)
            {
                AddFocusItems();
            }

            if (_workMode != null)
            {
                _items.Add(new ContextMenuItem(Texts.Get(_workMode.IsResting ? "menu.wake" : "menu.rest"), _workMode.ToggleRest));
            }

            if (_app != null)
            {
                _items.Add(_app.IsGooglePushing
                    ? new ContextMenuItem(Texts.Get("menu.google_pushing"), null)
                    : new ContextMenuItem(Texts.Get("menu.google_push"), _app.PushToGoogle));

                SharedCalendarRunner shared = _app.SharedCalendar;
                if (shared != null)
                {
                    _items.Add(shared.IsPushing
                        ? new ContextMenuItem(Texts.Get("menu.shared_pushing"), null)
                        : new ContextMenuItem(Texts.Get("menu.shared_push"), shared.PushNow));
                    _items.Add(new ContextMenuItem(Texts.Get("menu.shared_invite"), shared.IsPushing ? (Action)null : shared.OpenInvite));
                }
            }

            if (_items.Count > before)
            {
                _items.Add(ContextMenuItem.CreateSeparator());
            }

            //== 개발 확인용이라 빌드에서는 켜 두어도 나오지 않는다
            if (_showAnimationItems && Application.isEditor)
            {
                AddAnimationItems();
                _items.Add(ContextMenuItem.CreateSeparator());
            }

            if (_settings != null)
            {
                _items.Add(new ContextMenuItem(Texts.Get("menu.settings"), _settings.Open));
            }

            if (_secret != null && _secret.IsEnabled)
            {
                _items.Add(new ContextMenuItem(Texts.Get("menu.lock"), _secret.LockNow));
            }

            if (_tray != null)
            {
                _items.Add(new ContextMenuItem(Texts.Get("menu.to_tray"), _tray.HideToTray));
            }

            _items.Add(new ContextMenuItem(Texts.Get("menu.quit"), QuitApplication));
        }

        //== 맨 위: 24시간 안의 다음 시간 일정. 누르면 일정 창
        private bool AddNextSchedule()
        {
            if (_app == null || _app.Schedules == null)
            {
                return false;
            }

            DateTime now = DateTime.Now;
            if (UpcomingSchedule.TryFindNext(_app.Schedules.GetAll(), now, NextLookahead, _occurrences, out ScheduleOccurrence next) == false)
            {
                return false;
            }

            ScheduleEntry entry = next.Entry;
            string title = string.IsNullOrEmpty(entry.Title) ? Texts.Get("schedule.untitled") : entry.Title;
            string when = next.StartAt.Date == now.Date ? DateTimeInput.FormatTime(next.StartAt) : Texts.FormatDate(next.StartAt, "format.month_day") + " " + DateTimeInput.FormatTime(next.StartAt);
            string label = Texts.Format("menu.next_schedule", when + " " + Shorten(title), FormatRemaining(next.StartAt - now));
            Action open = _dashboard != null && _dashboard.IsReady ? new Action(_dashboard.OpenSchedule) : null;
            _items.Add(ContextMenuItem.CreateHeader(label, open));
            return true;
        }

        //== 안 끝낸 할 일(기한 빠른 순) 최대 3개. 누르면 끝냄
        private bool AddTodos()
        {
            if (_app == null || _app.Todos == null)
            {
                return false;
            }

            IReadOnlyList<TodoEntry> todos = _app.Todos.GetAll();
            int added = 0;
            for (int i = 0; i < todos.Count && added < MenuTodoCount; i++)
            {
                TodoEntry todo = todos[i];
                if (todo.IsDone)
                {
                    continue;
                }

                long id = todo.Id;
                _items.Add(ContextMenuItem.CreateCheck(Shorten(todo.OneLineText), false, () => CompleteTodo(id)));
                added++;
            }

            return added > 0;
        }

        private void CompleteTodo(long id)
        {
            if (_app.Todos.TryGet(id, out TodoEntry todo) == false || todo.IsDone)
            {
                return;
            }

            TodoEntry copy = todo.Clone();
            copy.IsDone = true;
            _app.Todos.Upsert(copy);
            if (_bubbles == null)
            {
                return;
            }

            BubbleMessage message = BubbleMessage.Create(null, Texts.Format("bubble.todo_done", copy.OneLineText), 6f);
            message.WithAction(Texts.Get("quick.undo"), () =>
            {
                if (_app.Todos.TryGet(id, out TodoEntry done) && done.IsDone)
                {
                    TodoEntry undo = done.Clone();
                    undo.IsDone = false;
                    _app.Todos.Upsert(undo);
                }
            });
            _bubbles.Say(message);
        }

        private void AddFocusItems()
        {
            FocusTimer timer = _focus.Timer;
            if (timer.IsRunning == false)
            {
                FocusPhase next = timer.NextPhase;
                int minutes = (int)timer.Settings.GetDuration(next).TotalMinutes;
                _items.Add(new ContextMenuItem(Texts.Format("menu.focus_start", FocusText.GetPhaseLabel(next), minutes), timer.StartNext));
                return;
            }

            string state = timer.IsPaused ? Texts.Get("focus.paused") : Texts.Format("menu.focus_remaining", FocusText.FormatRemaining(timer.Remaining));
            Action open = _dashboard != null && _dashboard.IsReady ? new Action(_dashboard.OpenFocus) : null;
            _items.Add(new ContextMenuItem($"{FocusText.GetPhaseLabel(timer.Phase)} · {state}", open));
            _items.Add(new ContextMenuItem(Texts.Get(timer.IsPaused ? "focus.resume" : "focus.pause"), timer.TogglePause));
            _items.Add(new ContextMenuItem(Texts.Get("focus.stop"), _focus.Stop));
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

        //== 길면 잘라 '…' 를 붙인다
        private static string Shorten(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= MenuTextLength)
            {
                return text ?? string.Empty;
            }

            return text.Substring(0, MenuTextLength).TrimEnd() + "…";
        }

        private string GetHotkey(HotkeyController.Command command)
        {
            if (_hotkeys == null)
            {
                return null;
            }

            HotkeyBinding binding = _hotkeys.Get(command);
            return binding.IsEmpty ? null : binding.ToString();
        }

        //== 남은 시간: 1시간 안이면 'n분 뒤', 넘으면 'n시간 m분 뒤'
        private static string FormatRemaining(TimeSpan span)
        {
            int minutes = Mathf.Max(1, (int)Math.Ceiling(span.TotalMinutes));
            if (minutes < 60)
            {
                return Texts.Format("duration.minutes", minutes);
            }

            int hours = minutes / 60;
            int rest = minutes % 60;
            return rest == 0 ? Texts.Format("duration.hours", hours) : Texts.Format("duration.hours_minutes", hours, rest);
        }

        //== 트레이 처리가 있으면 설정에 따라 묻거나 트레이로 보내거나 끄고, 없으면 바로 끈다
        private void QuitApplication()
        {
            Log.Info("[CharacterMenu] 메뉴에서 종료.");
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
