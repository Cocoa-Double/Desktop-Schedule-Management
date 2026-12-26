using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// 일정 저장소. 일정은 PC 로컬에만 저장한다. 구글 캘린더는 사용자가 연동 메뉴를 눌렀을 때 로컬 일정을 올리는 쪽으로만 쓴다.
    /// </summary>
    /// <remarks>
    /// 목록은 시작 시각 순이다. 돌려준 일정 객체를 직접 고치지 말고 고친 뒤 Upsert 로 다시 넣는다.
    /// </remarks>
    public interface IScheduleRepository
    {
        /// <summary>일정이 추가·수정·삭제되었다. 알람 재계산, 화면 갱신에 쓴다.</summary>
        event Action Changed;

        IReadOnlyList<ScheduleEntry> GetAll();

        //== [from, to) 구간과 겹치는 일정만 반환
        IReadOnlyList<ScheduleEntry> GetRange(DateTime from, DateTime to);

        bool TryGet(long id, out ScheduleEntry entry);

        //== Id가 0이면 신규 발급 후 저장. 발급된 Id를 반환. 수정 시각(UpdatedTicks)을 갱신한다
        long Upsert(ScheduleEntry entry);

        bool Remove(long id);

        //== 다음 구글 연동 때 구글에서 지울 일정 ID. 구글에 올린 뒤 로컬에서 지운 일정이 쌓인다
        IReadOnlyList<string> PendingGoogleDeleteIds { get; }

        //== 구글에 올린 결과를 기록. pushedUpdatedTicks 는 올릴 때 읽은 수정 시각. 올리는 사이에 고쳤으면 다음 연동 때 다시 올린다
        bool MarkGooglePushed(long id, string googleEventId, long pushedUpdatedTicks);

        //== 구글에서 지웠다고 기록(이미 구글에 없던 경우 포함). 지울 목록에서 뺀다
        bool MarkGoogleDeleted(string googleEventId);

        //== 공유 캘린더에서 지울 일정 ID. 공유 캘린더에 올린 뒤 로컬에서 지운 일정이 쌓인다
        IReadOnlyList<string> PendingSharedDeleteIds { get; }

        //== 공유 캘린더에 올린 결과를 기록. sharedEventId 가 비면 공유 캘린더에서 뺀 것(공유를 끔)
        bool MarkSharedPushed(long id, string sharedEventId, long pushedUpdatedTicks);

        //== 공유 캘린더에서 지웠다고 기록. 지울 목록에서 뺀다
        bool MarkSharedDeleted(string sharedEventId);
    }
}
