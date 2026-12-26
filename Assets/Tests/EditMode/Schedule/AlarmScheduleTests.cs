using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Schedule;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Schedule
{
    public class AlarmScheduleTests
    {
        #region Private Helpers

        private static readonly DateTime Now = new DateTime(2026, 12, 26, 9, 0, 0);

        private static ScheduleEntry Entry(long id, string title, DateTime start, int alarmMinutes, ScheduleRepeat repeat = ScheduleRepeat.None)
        {
            return new ScheduleEntry { Id = id, Title = title, StartAt = start, EndAt = start.AddHours(1), AlarmMinutesBefore = alarmMinutes, Repeat = repeat };
        }

        #endregion

        #region Tests

        [Test]
        public void Collect_UsesAlarmLeadAndSkipsPastAndOff()
        {
            List<ScheduleEntry> entries = new List<ScheduleEntry>
            {
                Entry(1, "회의", Now.AddHours(2), 10),
                Entry(2, "지난 것", Now.AddHours(-2), 10),
                Entry(3, "알람 없음", Now.AddHours(3), -1),
                Entry(4, "곧 시작(알람은 이미 지남)", Now.AddMinutes(5), 10)
            };
            List<AlarmInstance> results = new List<AlarmInstance>();

            AlarmSchedule.Collect(entries, Now, Now.AddDays(14), 64, results);

            Assert.AreEqual(1, results.Count);
            Assert.AreEqual("회의", results[0].Entry.Title);
            Assert.AreEqual(Now.AddHours(2).AddMinutes(-10), results[0].AlarmAt);
        }

        [Test]
        public void Collect_ExpandsRepeatingInRange()
        {
            List<ScheduleEntry> entries = new List<ScheduleEntry> { Entry(1, "매일", Now.Date.AddHours(8), 0, ScheduleRepeat.Daily) };
            List<AlarmInstance> results = new List<AlarmInstance>();

            AlarmSchedule.Collect(entries, Now, Now.AddDays(3), 64, results);

            //== 오늘 8시는 지났고 내일·모레·글피 8시
            Assert.AreEqual(3, results.Count);
            Assert.AreEqual(Now.Date.AddDays(1).AddHours(8), results[0].AlarmAt);
            Assert.AreEqual(Now.Date.AddDays(3).AddHours(8), results[2].AlarmAt);
        }

        [Test]
        public void Collect_KeepsEarliestUpToMax()
        {
            List<ScheduleEntry> entries = new List<ScheduleEntry>
            {
                Entry(1, "셋째", Now.AddHours(5), 0),
                Entry(2, "첫째", Now.AddHours(1), 0),
                Entry(3, "둘째", Now.AddHours(3), 0)
            };
            List<AlarmInstance> results = new List<AlarmInstance>();

            AlarmSchedule.Collect(entries, Now, Now.AddDays(1), 2, results);

            Assert.AreEqual(2, results.Count);
            Assert.AreEqual("첫째", results[0].Entry.Title);
            Assert.AreEqual("둘째", results[1].Entry.Title);
        }

        [Test]
        public void Collect_DayBeforeAlarm_ForEventNextWeek()
        {
            List<ScheduleEntry> entries = new List<ScheduleEntry> { Entry(1, "여행", Now.AddDays(7), 1440) };
            List<AlarmInstance> results = new List<AlarmInstance>();

            AlarmSchedule.Collect(entries, Now, Now.AddDays(14), 64, results);

            Assert.AreEqual(1, results.Count);
            Assert.AreEqual(Now.AddDays(6), results[0].AlarmAt);
            Assert.AreEqual(Now.AddDays(7), results[0].StartAt);
        }

        #endregion
    }
}
