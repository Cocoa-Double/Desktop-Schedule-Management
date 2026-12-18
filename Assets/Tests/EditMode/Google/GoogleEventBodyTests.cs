using System;
using DesktopSchedule.Core.Google;
using DesktopSchedule.Core.Schedule;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Google
{
    public class GoogleEventBodyTests
    {
        #region Private Helpers

        private static ScheduleEntry Create(DateTime start, DateTime end, bool isAllDay = false, int alarmBefore = -1)
        {
            ScheduleEntry entry = new ScheduleEntry();
            entry.Title = "회의";
            entry.StartAt = start;
            entry.EndAt = end;
            entry.IsAllDay = isAllDay;
            entry.AlarmMinutesBefore = alarmBefore;
            return entry;
        }

        //== 테스트 PC 의 시간대와 관계없이 기대값을 만든다
        private static string Expected(DateTime time)
        {
            return GoogleEventBody.FormatDateTime(time);
        }

        #endregion

        #region Timed

        [Test]
        public void Build_Timed_WritesDateTimeWithOffset_AndPopupReminder()
        {
            DateTime start = new DateTime(2026, 12, 18, 9, 0, 0);
            ScheduleEntry entry = Create(start, start.AddHours(1), alarmBefore: 10);

            string json = GoogleEventBody.Build(entry);

            StringAssert.Contains("\"summary\":\"회의\"", json);
            StringAssert.Contains("\"start\":{\"dateTime\":\"" + Expected(start) + "\"}", json);
            StringAssert.Contains("\"end\":{\"dateTime\":\"" + Expected(start.AddHours(1)) + "\"}", json);
            StringAssert.Contains("\"reminders\":{\"useDefault\":false,\"overrides\":[{\"method\":\"popup\",\"minutes\":10}]}", json);
            StringAssert.DoesNotContain("\"date\"", json);
            StringAssert.DoesNotContain("description", json);
        }

        [Test]
        public void Build_Timed_EndBeforeStart_ClampsToStart()
        {
            DateTime start = new DateTime(2026, 12, 18, 9, 0, 0);

            string json = GoogleEventBody.Build(Create(start, start.AddHours(-1)));

            StringAssert.Contains("\"end\":{\"dateTime\":\"" + Expected(start) + "\"}", json);
        }

        [Test]
        public void Build_NoAlarm_DisablesDefaultReminders()
        {
            DateTime start = new DateTime(2026, 12, 18, 9, 0, 0);

            string json = GoogleEventBody.Build(Create(start, start.AddHours(1)));

            StringAssert.EndsWith("\"reminders\":{\"useDefault\":false}}", json);
        }

        [Test]
        public void FormatDateTime_HasOffsetSuffix()
        {
            string text = GoogleEventBody.FormatDateTime(new DateTime(2026, 12, 18, 9, 30, 15));

            StringAssert.StartsWith("2026-12-18T09:30:15", text);
            StringAssert.IsMatch(@"[+-]\d\d:\d\d$", text);
        }

        #endregion

        #region All Day

        [Test]
        public void Build_AllDay_SameDayEnd_UsesNextDayAsExclusiveEnd()
        {
            DateTime day = new DateTime(2026, 12, 18);

            string json = GoogleEventBody.Build(Create(day, day.AddHours(23).AddMinutes(59), true));

            StringAssert.Contains("\"start\":{\"date\":\"2026-12-18\"}", json);
            StringAssert.Contains("\"end\":{\"date\":\"2026-12-19\"}", json);
            StringAssert.DoesNotContain("dateTime", json);
        }

        [Test]
        public void GetAllDayRange_MidnightEnd_IsAlreadyExclusive()
        {
            DateTime day = new DateTime(2026, 12, 18);
            ScheduleEntry entry = Create(day, day.AddDays(2), true);

            GoogleEventBody.GetAllDayRange(entry, out DateTime startDate, out DateTime endDate);

            Assert.AreEqual(day, startDate);
            Assert.AreEqual(day.AddDays(2), endDate);
        }

        [Test]
        public void GetAllDayRange_EndBeforeStart_IsOneDay()
        {
            DateTime day = new DateTime(2026, 12, 18);
            ScheduleEntry entry = Create(day, day.AddDays(-3), true);

            GoogleEventBody.GetAllDayRange(entry, out DateTime startDate, out DateTime endDate);

            Assert.AreEqual(day.AddDays(1), endDate);
        }

        #endregion

        #region Escape

        [Test]
        public void Build_EscapesQuotesBackslashAndNewline_KeepsKorean()
        {
            DateTime start = new DateTime(2026, 12, 18, 9, 0, 0);
            ScheduleEntry entry = Create(start, start.AddHours(1));
            entry.Title = "a\"b\\c";
            entry.Memo = "첫 줄\n둘째 줄\u0001";

            string json = GoogleEventBody.Build(entry);

            StringAssert.Contains("\"summary\":\"a\\\"b\\\\c\"", json);
            StringAssert.Contains("\"description\":\"첫 줄\\n둘째 줄\\u0001\"", json);
        }

        [Test]
        public void Build_EmptyTitle_UsesPlaceholder()
        {
            DateTime start = new DateTime(2026, 12, 18, 9, 0, 0);
            ScheduleEntry entry = Create(start, start.AddHours(1));
            entry.Title = null;

            StringAssert.Contains("\"summary\":\"(제목 없음)\"", GoogleEventBody.Build(entry));
        }

        #endregion
    }
}
