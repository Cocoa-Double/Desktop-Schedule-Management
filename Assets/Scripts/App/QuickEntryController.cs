using System;
using Cocoa.Lib.Desktop;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Memo;
using DesktopSchedule.Core.Quick;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.Platform.Windows;
using DesktopSchedule.UI.Quick;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 빠른 입력을 엽니다(전역 단축키 Ctrl+Alt+Space 또는 메뉴). 입력한 한 줄을 일정이나 메모로 저장하고 말풍선으로 알립니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 해석은 Core 의 QuickEntryParser 가 합니다. 날짜·시각이 있으면 일정(시간 일정은 10분 전 알람), 없으면 메모입니다.
    /// 일정의 #태그는 일정 메모 칸에 적어 둡니다.
    /// </para>
    /// <para>
    /// 단축키는 다른 앱을 쓰는 중에도 감지하고, 손을 뗀 뒤 이 앱 창을 앞으로 가져와 바로 칠 수 있게 합니다.
    /// 에디터에서는 창을 앞으로 가져오지 않으므로 게임 뷰를 한 번 눌러야 입력됩니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class QuickEntryController : MonoBehaviour
    {
        #region Constants

        private const int ScheduleAlarmMinutes = 10;

        #endregion

        #region Fields

        [SerializeField]
        private QuickEntryView _view;

        [SerializeField]
        private AppBootstrap _app;

        [Tooltip("저장했다고 알릴 말풍선. 비우면 알리지 않습니다.")]
        [SerializeField]
        private BubblePresenter _bubbles;

        [Tooltip("확인 말풍선을 누르면 열 창.")]
        [SerializeField]
        private DashboardBinder _dashboard;

        [Tooltip("Ctrl+Alt+Space 전역 단축키를 씁니다.")]
        [SerializeField]
        private bool _isHotkeyEnabled = true;

        private GlobalHotkey _hotkey;

        #endregion

        #region Properties

        public string HotkeyLabel
        {
            get { return "Ctrl+Alt+Space"; }
        }

        #endregion

        #region Initialization

        private void Awake()
        {
            _hotkey = new GlobalHotkey(true, true, false, GlobalHotkey.VkSpace);
        }

        private void OnEnable()
        {
            if (_view != null)
            {
                _view.Preview = Describe;
                _view.Submitted += OnSubmitted;
            }
        }

        private void OnDisable()
        {
            if (_view != null)
            {
                _view.Submitted -= OnSubmitted;
            }
        }

        #endregion

        #region Unity Events

        private void Update()
        {
            if (_isHotkeyEnabled && _hotkey.Poll())
            {
                Toggle();
            }
        }

        #endregion

        #region Public API

        public void Open()
        {
            if (_view == null)
            {
                return;
            }

            _view.Open();
            BringToFront();
        }

        public void Toggle()
        {
            if (_view == null)
            {
                return;
            }

            if (_view.IsOpen)
            {
                _view.Close();
                return;
            }

            Open();
        }

        #endregion

        #region Private Helpers

        private static string Describe(string text)
        {
            return QuickEntryParser.Describe(QuickEntryParser.Parse(text, DateTime.Now));
        }

        private void OnSubmitted(string text)
        {
            if (_app == null)
            {
                return;
            }

            QuickEntry entry = QuickEntryParser.Parse(text, DateTime.Now);
            switch (entry.EntryKind)
            {
                case QuickEntry.Kind.Schedule:
                    SaveSchedule(entry);
                    break;
                case QuickEntry.Kind.Memo:
                    SaveMemo(entry);
                    break;
                case QuickEntry.Kind.Todo:
                    SaveTodo(entry);
                    break;
            }
        }

        private void SaveSchedule(QuickEntry entry)
        {
            ScheduleEntry schedule = new ScheduleEntry();
            schedule.Title = entry.Title;
            schedule.StartAt = entry.StartAt;
            schedule.EndAt = entry.EndAt;
            schedule.IsAllDay = entry.IsAllDay;
            schedule.Repeat = entry.Repeat;
            schedule.AlarmMinutesBefore = entry.IsAllDay ? -1 : ScheduleAlarmMinutes;
            schedule.Memo = entry.Tags.Count > 0 ? MemoTags.Format(entry.Tags) : null;

            if (_app.Schedules == null || _app.Schedules.Upsert(schedule) <= 0)
            {
                Say(Texts.Get("quick.save_failed"), Texts.Get("quick.save_failed_schedule"), null);
                return;
            }

            Say(Texts.Get("quick.saved_schedule"), QuickEntryParser.DescribeWhen(entry), _dashboard != null ? new Action(_dashboard.OpenSchedule) : null);
        }

        private void SaveMemo(QuickEntry entry)
        {
            MemoEntry memo = new MemoEntry();
            memo.Text = entry.MemoText;

            if (_app.Memos == null || _app.Memos.Upsert(memo) <= 0)
            {
                Say(Texts.Get("quick.save_failed"), Texts.Get("quick.save_failed_memo"), null);
                return;
            }

            Say(Texts.Get("quick.saved_memo"), memo.Title, _dashboard != null ? new Action(_dashboard.OpenMemo) : null);
        }

        private void SaveTodo(QuickEntry entry)
        {
            TodoEntry todo = new TodoEntry();
            todo.Text = entry.TodoText;

            if (_app.Todos == null || _app.Todos.Upsert(todo) <= 0)
            {
                Say(Texts.Get("quick.save_failed"), Texts.Get("quick.save_failed_todo"), null);
                return;
            }

            Say(Texts.Get("quick.saved_todo"), todo.Text, _dashboard != null ? new Action(_dashboard.OpenTodo) : null);
        }

        private void Say(string title, string body, Action onClick)
        {
            if (_bubbles != null)
            {
                _bubbles.Say(title, body, onClick, onClick != null ? Texts.Get("bubble.hint.view") : null);
                return;
            }

            Log.Info($"[QuickEntry] {title}: {body}");
        }

        //== 다른 앱을 쓰다 단축키를 눌렀으면 이 창이 키보드를 받도록 앞으로 가져온다
        private static void BringToFront()
        {
            if (WindowActivator.BringToFront() == false)
            {
                DesktopWindow.Current?.Focus();
            }
        }

        #endregion
    }
}
