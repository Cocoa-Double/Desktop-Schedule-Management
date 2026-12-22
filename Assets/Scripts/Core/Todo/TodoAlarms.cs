using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Schedule;

namespace DesktopSchedule.Core.Todo
{
    /// <summary>
    /// 시각까지 정한 할 일을 알람으로 바꿉니다. 일정 알람과 같은 AlarmPlanner 로 울리도록, 기한 시각에 시작하는 알람 일정(복사본)을 만듭니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 일정 Id 와 겹치지 않게 Id 를 음수(-할 일 Id)로 둡니다. 알람을 받은 쪽은 IsTodoAlarm 으로 구분해 할 일 탭을 열거나 '끝냈어' 를 붙입니다.
    /// 끝낸 할 일, 날짜만 정한 할 일, 기한이 없는 할 일은 울리지 않습니다. 기한 시각에 울립니다(미리 울리지 않음).
    /// </para>
    /// <para>
    /// 만든 일정은 저장하지 않습니다. 할 일이 바뀔 때마다 다시 만들어 알람을 다시 계산합니다.
    /// </para>
    /// </remarks>
    public static class TodoAlarms
    {
        #region Public API

        /// <summary>todos 가운데 울릴 것을 알람 일정으로 만들어 results 에 더합니다(results 는 비우지 않음). 더한 수.</summary>
        public static int Collect(IReadOnlyList<TodoEntry> todos, List<ScheduleEntry> results)
        {
            if (todos == null || results == null)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < todos.Count; i++)
            {
                TodoEntry todo = todos[i];
                if (todo == null || todo.IsDone || todo.Id <= 0 || todo.DueTime.HasValue == false)
                {
                    continue;
                }

                DateTime at = new DateTime(todo.DueTicks);
                ScheduleEntry alarm = new ScheduleEntry();
                alarm.Id = -todo.Id;
                alarm.Title = todo.OneLineText;
                alarm.StartAt = at;
                alarm.EndAt = at;
                alarm.AlarmMinutesBefore = 0;
                results.Add(alarm);
                count++;
            }

            return count;
        }

        /// <summary>할 일에서 만든 알람인지.</summary>
        public static bool IsTodoAlarm(ScheduleEntry entry)
        {
            return entry != null && entry.Id < 0;
        }

        /// <summary>할 일 알람의 할 일 Id. 할 일 알람이 아니면 0.</summary>
        public static long GetTodoId(ScheduleEntry entry)
        {
            return IsTodoAlarm(entry) ? -entry.Id : 0;
        }

        #endregion
    }
}
