using System.Collections.Generic;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// 고를 수 있는 알람 소리 목록과 미리 듣기. 앱(App)이 소리 재생기로 구현하고 화면(UI)이 씁니다.
    /// </summary>
    public interface IAlarmSounds
    {
        /// <summary>고를 수 있는 소리 Id(기본·없음 제외). 순서대로 보여 줍니다.</summary>
        IReadOnlyList<string> Ids { get; }

        /// <summary>화면에 보일 이름(현재 언어). Default·None 도 받습니다.</summary>
        string GetLabel(string id);

        /// <summary>한 번 들려줍니다. Default 는 설정의 기본 소리, None 은 아무것도 하지 않습니다.</summary>
        void Preview(string id);
    }

    /// <summary>ScheduleEntry.AlarmSound 의 특별한 값.</summary>
    public static class AlarmSounds
    {
        //== 설정의 기본 소리를 따름
        public const string Default = "";

        //== 소리 없이 말풍선·캐릭터만
        public const string None = "none";

        /// <summary>default 를 포함한 선택지(기본, 소리들, 없음) 중 다음 것. 목록에 없는 값이면 기본으로.</summary>
        public static string Next(IReadOnlyList<string> ids, string current, int step)
        {
            List<string> all = new List<string> { Default };
            if (ids != null)
            {
                all.AddRange(ids);
            }

            all.Add(None);
            int index = all.IndexOf(string.IsNullOrEmpty(current) ? Default : current);
            if (index < 0)
            {
                return Default;
            }

            int count = all.Count;
            return all[((index + step) % count + count) % count];
        }
    }
}
