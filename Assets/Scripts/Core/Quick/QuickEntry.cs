using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Schedule;

namespace DesktopSchedule.Core.Quick
{
    /// <summary>
    /// 빠른 입력 한 줄을 해석한 결과. 일정이면 시각·제목·반복, 할 일이면 글, 메모면 본문을 담는다.
    /// </summary>
    public sealed class QuickEntry
    {
        #region Nested Types

        public enum Kind
        {
            //== 빈 입력
            None = 0,

            //== 날짜나 시각이 있음
            Schedule = 1,

            //== 날짜·시각이 없음
            Memo = 2,

            //== "할일" 로 시작
            Todo = 3
        }

        #endregion

        #region Properties

        public Kind EntryKind { get; internal set; }

        /// <summary>일정 제목(날짜·시각·#태그를 뺀 나머지). 메모면 비어 있다.</summary>
        public string Title { get; internal set; } = string.Empty;

        /// <summary>메모 본문(입력 그대로, #태그 포함). 일정이면 비어 있다.</summary>
        public string MemoText { get; internal set; } = string.Empty;

        /// <summary>입력의 #태그(앞의 # 없이).</summary>
        public List<string> Tags { get; } = new List<string>();

        /// <summary>일정 시작. 종일이면 그날 0시.</summary>
        public DateTime StartAt { get; internal set; }

        /// <summary>일정 끝. 시간 일정은 시작 + 1시간, 종일이면 그날 23:59.</summary>
        public DateTime EndAt { get; internal set; }

        public bool IsAllDay { get; internal set; }

        /// <summary>반복 규칙(매일, 평일, 매주, 매월, 매년).</summary>
        public ScheduleRepeat Repeat { get; internal set; }

        /// <summary>할 일 글("할일" 뒤의 나머지). 할 일이 아니면 비어 있다.</summary>
        public string TodoText { get; internal set; } = string.Empty;

        /// <summary>시각을 오전·오후 없이 써서 오후로 짐작했는지(예: "3시" → 15:00). 미리보기에 알려 준다.</summary>
        public bool IsPmGuessed { get; internal set; }

        public bool IsSchedule
        {
            get { return EntryKind == Kind.Schedule; }
        }

        public bool IsMemo
        {
            get { return EntryKind == Kind.Memo; }
        }

        public bool IsTodo
        {
            get { return EntryKind == Kind.Todo; }
        }

        #endregion
    }
}
