using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Memo
{
    /// <summary>
    /// 메모 저장소. PC 로컬에만 저장한다.
    /// </summary>
    /// <remarks>
    /// 목록은 고정한 메모 먼저, 그다음 최근에 고친 순이다. 돌려준 메모 객체를 직접 고치지 말고 고친 뒤 Upsert 로 다시 넣는다.
    /// </remarks>
    public interface IMemoRepository
    {
        /// <summary>메모가 추가·수정·삭제되었다.</summary>
        event Action Changed;

        IReadOnlyList<MemoEntry> GetAll();

        bool TryGet(long id, out MemoEntry entry);

        //== 검색 칸의 글로 찾는다. 규칙은 MemoQuery 참고. 빈 글이면 전부
        IReadOnlyList<MemoEntry> Search(string queryText);

        //== 쓰인 태그(직접 단 태그 + 본문 해시태그)와 메모 수. 많이 쓴 순, 같으면 이름 순
        IReadOnlyList<KeyValuePair<string, int>> GetTagCounts();

        //== Id가 0이면 신규 발급. 직접 단 태그를 정리하고 수정 시각을 갱신한다. 발급된 Id 반환
        long Upsert(MemoEntry entry);

        bool Remove(long id);
    }
}
