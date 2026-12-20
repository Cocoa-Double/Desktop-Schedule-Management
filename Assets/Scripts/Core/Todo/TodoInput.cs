using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Quick;
using DesktopSchedule.Core.Schedule;

namespace DesktopSchedule.Core.Todo
{
    /// <summary>
    /// 할 일 입력 칸의 글을 할 일들로 만듭니다. TodoSplitter 로 나누고, 조각마다 빠른 입력과 같은 규칙으로 기한(내일, 금요일, 3시 …)을 읽습니다.
    /// </summary>
    /// <remarks>
    /// "금요일까지 보고서" → 글 "보고서", 기한 금요일. 날짜·시각 낱말이 없으면 기한은 defaultDue(오늘 목록에서 넣으면 오늘, 아니면 없음).
    /// 반복 낱말(매일 등)은 할 일에 쓰지 않으므로 글에 그대로 둡니다. 시작은 정하지 않으므로 저장할 때의 등록 시각이 시작이 됩니다.
    /// </remarks>
    public static class TodoInput
    {
        #region Public API

        /// <summary>text 를 나눠 할 일로 만듭니다. Id·등록 시각은 저장소가 채웁니다.</summary>
        public static List<TodoEntry> Create(string text, DateTime now, DateTime? defaultDue)
        {
            List<string> parts = TodoSplitter.Split(text);
            List<TodoEntry> entries = new List<TodoEntry>(parts.Count);
            for (int i = 0; i < parts.Count; i++)
            {
                entries.Add(CreateOne(parts[i], now, defaultDue));
            }

            return entries;
        }

        /// <summary>조각 하나를 할 일로. 기한 낱말이 있으면 기한으로 옮기고 글에서 뺍니다.</summary>
        public static TodoEntry CreateOne(string part, DateTime now, DateTime? defaultDue)
        {
            string text = part.Trim();
            QuickEntry parsed = QuickEntryParser.Parse(text, now);
            if (parsed.IsTodo)
            {
                text = parsed.TodoText;
                parsed = QuickEntryParser.Parse(text, now);
            }

            TodoEntry entry = new TodoEntry { Text = text };
            if (parsed.IsSchedule && parsed.Repeat == ScheduleRepeat.None)
            {
                entry.Text = BuildTitle(parsed, text);
                entry.SetDue(parsed.StartAt.Date, parsed.IsAllDay ? (TimeSpan?)null : parsed.StartAt.TimeOfDay);
                return entry;
            }

            entry.SetDue(defaultDue, null);
            return entry;
        }

        #endregion

        #region Private Helpers

        //== 날짜·시각만 있고 글이 없으면(예: "내일 3시") 원래 글을 그대로 쓴다. #태그는 글 끝에 되돌린다
        private static string BuildTitle(QuickEntry parsed, string original)
        {
            bool isUntitled = string.IsNullOrWhiteSpace(parsed.Title) || parsed.Title == Texts.Get("schedule.untitled");
            if (isUntitled)
            {
                return original;
            }

            string title = parsed.Title;
            for (int i = 0; i < parsed.Tags.Count; i++)
            {
                title += " #" + parsed.Tags[i];
            }

            return title;
        }

        #endregion
    }
}
