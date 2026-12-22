using System;
using Cocoa.Lib.Desktop;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Memo;
using DesktopSchedule.Core.Quick;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.Platform.Windows;
using DesktopSchedule.UI.Bubble;
using DesktopSchedule.UI.Quick;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 빠른 입력을 엽니다(전역 단축키 — 기본 Ctrl+Alt+Space, HotkeyController 가 받음 — 또는 메뉴). 입력한 한 줄을 일정이나 메모로 저장하고 말풍선으로 알립니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 해석은 Core 의 QuickEntryParser 가 합니다. 날짜·시각이 있으면 일정(시간 일정은 10분 전 알람), 없으면 메모입니다.
    /// "할일" 로 시작하면 할 일이고, 기한 낱말(내일, 금요일 3시 …)은 할 일 탭과 같은 규칙(TodoInput)으로 기한이 됩니다.
    /// 일정의 #태그는 일정 메모 칸에 적어 둡니다.
    /// 저장했다는 말풍선에는 [되돌리기] 가 붙어, 잘못 넣었으면 바로 지울 수 있습니다.
    /// 창에서 Tab 으로 종류를 고르면 그 종류로 저장합니다. 일정으로 골랐는데 날짜·시각이 없으면 오늘 종일 일정, 할 일로 고르면 기한 낱말을 읽은 할 일, 메모로 고르면 글 그대로 메모입니다.
    /// 미리보기에는 일정이면 알람 시각(시작 10분 전)까지 보입니다.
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

        //== 되돌리기를 누를 시간을 넉넉히 둔다(보통 말풍선 7초)
        private const float UndoSeconds = 10f;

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

        #endregion

        #region Properties

        /// <summary>메뉴에 보일 단축키 글. HotkeyController 가 설정한 조합을 넣습니다. 비면 메뉴에 단축키를 쓰지 않습니다.</summary>
        public string HotkeyLabel { get; set; } = "Ctrl+Alt+Space";

        #endregion

        #region Initialization

        private void OnEnable()
        {
            if (_view != null)
            {
                _view.Preview = Describe;
                _view.DetectKind = DetectKind;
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

        #region Public API

        public void Open()
        {
            if (_view == null || AppLock.BlockIfLocked())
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

        private static QuickEntryView.EntryKind DetectKind(string text)
        {
            QuickEntry entry = QuickEntryParser.Parse(text, DateTime.Now);
            switch (entry.EntryKind)
            {
                case QuickEntry.Kind.Schedule:
                    return QuickEntryView.EntryKind.Schedule;
                case QuickEntry.Kind.Todo:
                    return QuickEntryView.EntryKind.Todo;
                case QuickEntry.Kind.Memo:
                    return QuickEntryView.EntryKind.Memo;
                default:
                    return QuickEntryView.EntryKind.Auto;
            }
        }

        private static string Describe(string text, QuickEntryView.EntryKind kind)
        {
            DateTime now = DateTime.Now;
            QuickEntry entry = QuickEntryParser.Parse(text, now);
            QuickEntryView.EntryKind resolved = kind == QuickEntryView.EntryKind.Auto ? DetectKind(text) : kind;
            switch (resolved)
            {
                case QuickEntryView.EntryKind.Schedule:
                    return DescribeSchedule(entry, text, now);
                case QuickEntryView.EntryKind.Todo:
                    //== 할 일은 저장할 때와 같은 규칙으로 기한을 읽어 미리 보여 준다
                    TodoEntry todo = TodoInput.CreateOne(entry.IsTodo ? entry.TodoText : text, now, null);
                    return todo.Due.HasValue
                        ? Texts.Format("quick.describe.todo_due", todo.OneLineText, FormatDue(todo.Due.Value, todo.DueTime))
                        : Texts.Format("quick.describe.todo", todo.OneLineText);
                case QuickEntryView.EntryKind.Memo:
                    return Texts.Format("quick.describe.memo", MemoTitle(text));
                default:
                    return string.Empty;
            }
        }

        //== 일정 미리보기: 언제 + 시간 일정이면 알람 시각과 남은 시간
        private static string DescribeSchedule(QuickEntry entry, string text, DateTime now)
        {
            if (entry.IsSchedule == false)
            {
                return Texts.Format("quick.describe.schedule_today", text.Trim());
            }

            string line = QuickEntryParser.Describe(entry);
            if (entry.IsAllDay)
            {
                return line;
            }

            DateTime alarmAt = entry.StartAt.AddMinutes(-ScheduleAlarmMinutes);
            return alarmAt > now
                ? line + " · " + Texts.Format("quick.describe.alarm_at", DateTimeInput.FormatTime(alarmAt))
                : line;
        }

        private static string MemoTitle(string text)
        {
            MemoEntry memo = new MemoEntry { Text = text };
            return memo.Title;
        }

        private static string FormatDue(DateTime date, TimeSpan? time)
        {
            string day = Texts.FormatDate(date, "format.month_day");
            return time.HasValue ? day + " " + DateTimeInput.FormatTime(date.Date.Add(time.Value)) : day;
        }

        private void OnSubmitted(string text, QuickEntryView.EntryKind kind)
        {
            if (_app == null)
            {
                return;
            }

            DateTime now = DateTime.Now;
            QuickEntry entry = QuickEntryParser.Parse(text, now);
            QuickEntryView.EntryKind resolved = kind == QuickEntryView.EntryKind.Auto ? DetectKind(text) : kind;
            switch (resolved)
            {
                case QuickEntryView.EntryKind.Schedule:
                    if (entry.IsSchedule)
                    {
                        SaveSchedule(entry);
                    }
                    else
                    {
                        SaveTodaySchedule(text, now);
                    }

                    break;
                case QuickEntryView.EntryKind.Memo:
                    SaveMemo(text);
                    break;
                case QuickEntryView.EntryKind.Todo:
                    SaveTodo(entry.IsTodo ? entry.TodoText : text);
                    break;
            }
        }

        //== 일정으로 골랐지만 날짜·시각 낱말이 없을 때: 오늘 종일 일정
        private void SaveTodaySchedule(string text, DateTime now)
        {
            ScheduleEntry schedule = new ScheduleEntry();
            schedule.Title = text.Trim();
            schedule.StartAt = now.Date;
            schedule.EndAt = now.Date.AddDays(1).AddMinutes(-1);
            schedule.IsAllDay = true;
            schedule.AlarmMinutesBefore = -1;

            if (_app.Schedules == null || _app.Schedules.Upsert(schedule) <= 0)
            {
                Say(Texts.Get("quick.save_failed"), Texts.Get("quick.save_failed_schedule"), null);
                return;
            }

            long id = schedule.Id;
            SayWithUndo(Texts.Get("quick.saved_schedule"), Texts.Format("quick.describe.schedule_today", schedule.Title), _dashboard != null ? new Action(_dashboard.OpenSchedule) : null, () => _app.Schedules.Remove(id));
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

            long id = schedule.Id;
            SayWithUndo(Texts.Get("quick.saved_schedule"), QuickEntryParser.DescribeWhen(entry), _dashboard != null ? new Action(_dashboard.OpenSchedule) : null, () => _app.Schedules.Remove(id));
        }

        private void SaveMemo(string text)
        {
            MemoEntry memo = new MemoEntry();
            memo.Text = text;

            if (_app.Memos == null || _app.Memos.Upsert(memo) <= 0)
            {
                Say(Texts.Get("quick.save_failed"), Texts.Get("quick.save_failed_memo"), null);
                return;
            }

            long id = memo.Id;
            SayWithUndo(Texts.Get("quick.saved_memo"), memo.Title, _dashboard != null ? new Action(_dashboard.OpenMemo) : null, () => _app.Memos.Remove(id));
        }

        private void SaveTodo(string text)
        {
            //== 할 일 탭과 같은 규칙: "할일 내일 3시 보고서" → 글 "보고서", 기한 내일 15:00
            TodoEntry todo = TodoInput.CreateOne(text, DateTime.Now, null);

            if (_app.Todos == null || _app.Todos.Upsert(todo) <= 0)
            {
                Say(Texts.Get("quick.save_failed"), Texts.Get("quick.save_failed_todo"), null);
                return;
            }

            string body = todo.Due.HasValue ? Texts.Format("quick.saved_todo_due", todo.OneLineText, FormatDue(todo.Due.Value, todo.DueTime)) : todo.OneLineText;
            long id = todo.Id;
            SayWithUndo(Texts.Get("quick.saved_todo"), body, _dashboard != null ? new Action(_dashboard.OpenTodo) : null, () => _app.Todos.Remove(id));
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

        //== 저장 확인 말풍선에 [되돌리기] 를 붙인다. 누르면 방금 넣은 것을 지우고 짧게 알린다
        private void SayWithUndo(string title, string body, Action onClick, Func<bool> undo)
        {
            if (_bubbles == null)
            {
                Log.Info($"[QuickEntry] {title}: {body}");
                return;
            }

            BubbleMessage message = BubbleMessage.Create(title, body, UndoSeconds);
            if (onClick != null)
            {
                message.WithClick(onClick, Texts.Get("bubble.hint.view"));
            }

            message.WithAction(Texts.Get("quick.undo"), () =>
            {
                bool isRemoved = undo != null && undo();
                _bubbles.Say(null, Texts.Get(isRemoved ? "quick.undone" : "quick.undo_failed"), null, null, 3f);
            });
            _bubbles.Say(message);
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
