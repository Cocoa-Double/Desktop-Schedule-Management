using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// 일정 저장소. 로컬 JSON 구현을 기본으로 하고, 추후 모바일 연동(Google Drive appDataFolder) 구현으로 교체할 수 있게 분리한다.
    /// </summary>
    public interface IScheduleRepository
    {
        IReadOnlyList<ScheduleEntry> GetAll();

        //== [from, to) 구간과 겹치는 일정만 반환
        IReadOnlyList<ScheduleEntry> GetRange(DateTime from, DateTime to);

        bool TryGet(long id, out ScheduleEntry entry);

        //== Id가 0이면 신규 발급 후 저장. 발급된 Id를 반환
        long Upsert(ScheduleEntry entry);

        bool Remove(long id);
    }
}
