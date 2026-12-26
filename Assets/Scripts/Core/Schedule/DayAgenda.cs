using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Todo;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// 하루 화면에 보일 내용(그날 일정, 할 일, 한 일)을 모읍니다. 모바일 하루 화면이 씁니다(데스크톱 하루 탭과 같은 규칙).
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>일정: 반복을 펼친 그날의 발생. 종일이 먼저, 그다음 시작 시각 순(같으면 제목 순).</item>
    /// <item>할 일: 오늘이면 기한이 오늘이거나 지났거나 없는 것(오늘 할 일을 놓치지 않게), 다른 날이면 그날이 기한인 것. 끝낸 것은 빼고, 저장소 순서를 지킨다.</item>
    /// <item>한 일: 그날 끝낸 할 일, 끝낸 시각 순. 하루 탭으로 옮긴 것(IsArchived)도 들어간다.</item>
    /// </list>
    /// 같은 인스턴스를 다시 Build 하면 목록을 비우고 새로 채운다.
    /// </remarks>
    public sealed class DayAgenda
    {
        #region Fields

        private readonly List<ScheduleOccurrence> _schedules = new List<ScheduleOccurrence>();
        private readonly List<TodoEntry> _todos = new List<TodoEntry>();
        private readonly List<TodoEntry> _done = new List<TodoEntry>();

        #endregion

        #region Properties

        public DateTime Day { get; private set; }

        public bool IsToday { get; private set; }

        public IReadOnlyList<ScheduleOccurrence> Schedules
        {
            get { return _schedules; }
        }

        public IReadOnlyList<TodoEntry> Todos
        {
            get { return _todos; }
        }

        public IReadOnlyList<TodoEntry> Done
        {
            get { return _done; }
        }

        /// <summary>오늘 할 일이 maxTodos 를 넘어 빠진 수.</summary>
        public int HiddenTodoCount { get; private set; }

        #endregion

        #region Public API

        /// <param name="schedules">일정 전체. null 이면 비움.</param>
        /// <param name="todos">할 일 전체. null 이면 비움.</param>
        /// <param name="day">보일 날(시각은 버림).</param>
        /// <param name="today">오늘(시각은 버림).</param>
        /// <param name="maxTodos">오늘의 할 일을 이만큼만 담는다. 다른 날은 모두 담는다.</param>
        public void Build(IReadOnlyList<ScheduleEntry> schedules, IReadOnlyList<TodoEntry> todos, DateTime day, DateTime today, int maxTodos = int.MaxValue)
        {
            Day = day.Date;
            today = today.Date;
            IsToday = Day == today;
            HiddenTodoCount = 0;
            _schedules.Clear();
            _todos.Clear();
            _done.Clear();

            if (schedules != null)
            {
                ScheduleRecurrence.Collect(schedules, Day, Day.AddDays(1), _schedules);
                _schedules.Sort(CompareOccurrence);
            }

            if (todos == null)
            {
                return;
            }

            for (int i = 0; i < todos.Count; i++)
            {
                TodoEntry todo = todos[i];
                if (todo == null)
                {
                    continue;
                }

                if (todo.IsDone)
                {
                    if (todo.DoneTicks > 0 && new DateTime(todo.DoneTicks).Date == Day)
                    {
                        _done.Add(todo);
                    }

                    continue;
                }

                bool isOnDay = IsToday ? todo.Due.HasValue == false || todo.Due.Value <= today : todo.Due.HasValue && todo.Due.Value == Day;
                if (isOnDay == false)
                {
                    continue;
                }

                if (IsToday == false || _todos.Count < maxTodos)
                {
                    _todos.Add(todo);
                }
                else
                {
                    HiddenTodoCount++;
                }
            }

            _done.Sort((a, b) => a.DoneTicks.CompareTo(b.DoneTicks));
        }

        #endregion

        #region Private Helpers

        private static int CompareOccurrence(ScheduleOccurrence a, ScheduleOccurrence b)
        {
            int byAllDay = b.Entry.IsAllDay.CompareTo(a.Entry.IsAllDay);
            if (byAllDay != 0)
            {
                return byAllDay;
            }

            int byStart = a.StartAt.CompareTo(b.StartAt);
            return byStart != 0 ? byStart : string.CompareOrdinal(a.Entry.Title, b.Entry.Title);
        }

        #endregion
    }
}
