using System;

namespace DesktopSchedule.Core.Search
{
    /// <summary>찾은 것의 종류.</summary>
    public enum SearchKind
    {
        Schedule = 0,
        Todo = 1,
        Memo = 2
    }

    /// <summary>
    /// 전체 검색 결과 하나. 목록에 보일 제목·한 줄 미리보기·날짜와, 열 때 쓸 종류·Id 를 담는다.
    /// </summary>
    public readonly struct SearchHit
    {
        public readonly SearchKind Kind;

        public readonly long Id;

        public readonly string Title;

        //== 찾은 낱말 둘레 한 줄. 제목에서 찾았으면 비어 있을 수 있다
        public readonly string Snippet;

        //== 일정: 다음(없으면 마지막) 발생 시작, 할 일: 기한, 메모: 고친 시각. 없으면 null
        public readonly DateTime? Date;

        //== 할 일을 끝냈는지
        public readonly bool IsDone;

        public SearchHit(SearchKind kind, long id, string title, string snippet, DateTime? date, bool isDone = false)
        {
            Kind = kind;
            Id = id;
            Title = title ?? string.Empty;
            Snippet = snippet ?? string.Empty;
            Date = date;
            IsDone = isDone;
        }
    }
}
