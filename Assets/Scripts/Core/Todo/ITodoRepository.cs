using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Todo
{
    /// <summary>
    /// 할 일 저장소. 목록은 안 끝낸 것(기한 빠른 순, 기한 없는 것은 뒤, 같으면 만든 순) 다음에 끝낸 것(최근에 끝낸 순)이다.
    /// </summary>
    public interface ITodoRepository
    {
        /// <summary>할 일이 추가·수정·삭제되었다.</summary>
        event Action Changed;

        IReadOnlyList<TodoEntry> GetAll();

        bool TryGet(long id, out TodoEntry entry);

        //== 안 끝낸 할 일 수
        int RemainingCount { get; }

        //== Id 가 0 이면 신규 발급. 만든 시각·끝낸 시각·수정 시각을 맞춘다. 발급된 Id 반환(저장할 수 없으면 0)
        long Upsert(TodoEntry entry);

        bool Remove(long id);

        //== 끝낸 할 일을 모두 지우고 지운 수를 반환
        int RemoveDone();

        //== 끝낸 할 일을 할 일 목록에서 치우고(IsArchived) 치운 수를 반환. 지우지 않아 하루 탭에서 끝낸 날에 보인다
        int ArchiveDone();
    }
}
