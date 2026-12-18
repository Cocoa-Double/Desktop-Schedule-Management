using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Todo
{
    /// <summary>
    /// 기한 있는 할 일을 달력·하루 목록에 얹기. 안 끝낸 할 일만 본다(끝낸 것은 달력을 어지럽히지 않게).
    /// </summary>
    public static class TodoCalendar
    {
        #region Public API

        /// <summary>칸마다 그날이 기한인 안 끝낸 할 일 수. counts 앞에서부터 덮어쓴다.</summary>
        public static void CountDue(IReadOnlyList<TodoEntry> todos, DateTime gridStart, int days, int[] counts)
        {
            if (counts == null || counts.Length < days)
            {
                throw new ArgumentException("counts 가 칸 수보다 짧다.", nameof(counts));
            }

            Array.Clear(counts, 0, days);
            if (todos == null)
            {
                return;
            }

            DateTime start = gridStart.Date;
            for (int i = 0; i < todos.Count; i++)
            {
                TodoEntry todo = todos[i];
                if (todo == null || todo.IsDone || todo.Due.HasValue == false)
                {
                    continue;
                }

                int index = (int)(todo.Due.Value.Date - start).TotalDays;
                if (index >= 0 && index < days)
                {
                    counts[index]++;
                }
            }
        }

        /// <summary>그날이 기한인 안 끝낸 할 일(저장소 순서). results 는 먼저 비운다.</summary>
        public static void CollectDue(IReadOnlyList<TodoEntry> todos, DateTime day, List<TodoEntry> results)
        {
            if (results == null)
            {
                throw new ArgumentNullException(nameof(results));
            }

            results.Clear();
            if (todos == null)
            {
                return;
            }

            for (int i = 0; i < todos.Count; i++)
            {
                TodoEntry todo = todos[i];
                if (todo != null && todo.IsDone == false && todo.Due.HasValue && todo.Due.Value.Date == day.Date)
                {
                    results.Add(todo);
                }
            }
        }

        #endregion
    }
}
