using System;
using DesktopSchedule.Core.Schedule;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Schedule
{
    public class IcsCalendarTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 18, 9, 0, 0);

        private static ScheduleEntry Timed(long id, string title, DateTime start, int minutes = 60)
        {
            return new ScheduleEntry { Id = id, Title = title, StartAt = start, EndAt = start.AddMinutes(minutes) };
        }

        [Test]
        public void Export_RoundTrip_TimedWithAlarmAndRepeat()
        {
            ScheduleEntry entry = Timed(3, "팀 회의, 주간", new DateTime(2026, 12, 21, 10, 0, 0));
            entry.Memo = "준비물; 노트북\n자료";
            entry.AlarmMinutesBefore = 10;
            entry.Repeat = ScheduleRepeat.Weekly;

            string ics = IcsCalendar.Export(new[] { entry }, Now);
            StringAssert.Contains("UID:desktop-schedule-3@local\r\n", ics);
            StringAssert.Contains("SUMMARY:팀 회의\\, 주간\r\n", ics);
            StringAssert.Contains("RRULE:FREQ=WEEKLY\r\n", ics);
            StringAssert.Contains("TRIGGER:-PT10M\r\n", ics);

            IcsCalendar.ImportResult result = IcsCalendar.Import(ics);
            Assert.AreEqual(1, result.Entries.Count);
            ScheduleEntry read = result.Entries[0];
            Assert.AreEqual("팀 회의, 주간", read.Title);
            Assert.AreEqual("준비물; 노트북\n자료", read.Memo);
            Assert.AreEqual(entry.StartAt, read.StartAt);
            Assert.AreEqual(entry.EndAt, read.EndAt);
            Assert.AreEqual(10, read.AlarmMinutesBefore);
            Assert.AreEqual(ScheduleRepeat.Weekly, read.Repeat);
            Assert.AreEqual(0L, read.Id);
        }

        [Test]
        public void Export_AllDay_DateValuesAndRoundTrip()
        {
            ScheduleEntry entry = new ScheduleEntry { Id = 1, Title = "휴가", IsAllDay = true, StartAt = new DateTime(2026, 12, 24), EndAt = new DateTime(2026, 12, 25, 23, 59, 0) };
            string ics = IcsCalendar.Export(new[] { entry }, Now);
            StringAssert.Contains("DTSTART;VALUE=DATE:20261224\r\n", ics);
            StringAssert.Contains("DTEND;VALUE=DATE:20261226\r\n", ics);

            ScheduleEntry read = IcsCalendar.Import(ics).Entries[0];
            Assert.IsTrue(read.IsAllDay);
            Assert.AreEqual(entry.StartAt, read.StartAt);
            Assert.AreEqual(entry.EndAt, read.EndAt);
        }

        [Test]
        public void Export_FoldsLongLines()
        {
            ScheduleEntry entry = Timed(1, new string('가', 60), Now);
            string ics = IcsCalendar.Export(new[] { entry }, Now);
            foreach (string line in ics.Split(new[] { "\r\n" }, StringSplitOptions.None))
            {
                Assert.LessOrEqual(System.Text.Encoding.UTF8.GetByteCount(line), 75);
            }

            Assert.AreEqual(entry.Title, IcsCalendar.Import(ics).Entries[0].Title);
        }

        [Test]
        public void Import_ExternalCalendar()
        {
            string ics = "BEGIN:VCALENDAR\nBEGIN:VEVENT\nSUMMARY:Lunch\nDTSTART;TZID=Asia/Seoul:20261219T120000\nDURATION:PT1H30M\nBEGIN:VALARM\nTRIGGER:-PT1H\nEND:VALARM\nEND:VEVENT\n"
                + "BEGIN:VEVENT\nSUMMARY:Gym\nDTSTART:20261220T070000\nDTEND:20261220T080000\nRRULE:FREQ=WEEKLY;INTERVAL=2\nEND:VEVENT\n"
                + "BEGIN:VEVENT\nSUMMARY:Standup\nDTSTART:20261221T090000\nRRULE:FREQ=WEEKLY;BYDAY=MO,TU,WE,TH,FR;UNTIL=20270131T000000Z\nEND:VEVENT\n"
                + "BEGIN:VEVENT\nSUMMARY:Cancelled\nDTSTART:20261222T090000\nSTATUS:CANCELLED\nEND:VEVENT\n"
                + "BEGIN:VEVENT\nSUMMARY:No start\nEND:VEVENT\nEND:VCALENDAR\n";

            IcsCalendar.ImportResult result = IcsCalendar.Import(ics);

            Assert.AreEqual(3, result.Entries.Count);
            Assert.AreEqual(1, result.Unsupported);
            Assert.AreEqual(1, result.Skipped);

            ScheduleEntry lunch = result.Entries[0];
            Assert.AreEqual(new DateTime(2026, 12, 19, 12, 0, 0), lunch.StartAt);
            Assert.AreEqual(new DateTime(2026, 12, 19, 13, 30, 0), lunch.EndAt);
            Assert.AreEqual(60, lunch.AlarmMinutesBefore);

            Assert.AreEqual(ScheduleRepeat.None, result.Entries[1].Repeat);
            Assert.AreEqual(ScheduleRepeat.Weekdays, result.Entries[2].Repeat);
            Assert.IsTrue(result.Entries[2].RepeatUntil.HasValue);
        }

        [Test]
        public void Import_UnfoldsContinuationLines()
        {
            string ics = "BEGIN:VEVENT\r\nSUMMARY:Long ti\r\n tle\r\nDTSTART:20261219T120000\r\nEND:VEVENT\r\n";
            Assert.AreEqual("Long title", IcsCalendar.Import(ics).Entries[0].Title);
        }

        [Test]
        public void Escape_Unescape()
        {
            Assert.AreEqual("a\\;b\\,c\\\\d\\ne", IcsCalendar.Escape("a;b,c\\d\ne"));
            Assert.AreEqual("a;b,c\\d\ne", IcsCalendar.Unescape("a\\;b\\,c\\\\d\\ne"));
        }

        [Test]
        public void Export_ForSharing_DropsMemoAlarmDDay_UsesSyncIdUid()
        {
            ScheduleEntry entry = Timed(3, "점심", new DateTime(2026, 12, 21, 12, 0, 0));
            entry.SyncId = "abc123";
            entry.Memo = "개인 메모";
            entry.AlarmMinutesBefore = 10;
            entry.IsDDay = true;
            entry.Link = "https://example.com";

            string ics = IcsCalendar.Export(new[] { entry }, Now, true);

            StringAssert.Contains("UID:desktop-schedule-abc123@local\r\n", ics);
            StringAssert.DoesNotContain("개인 메모", ics);
            StringAssert.DoesNotContain("VALARM", ics);
            StringAssert.DoesNotContain("DDAY", ics);
            StringAssert.Contains("URL:https://example.com\r\n", ics);

            IcsCalendar.ImportResult result = IcsCalendar.Import(ics);
            Assert.AreEqual("abc123", result.Entries[0].SyncId);
        }

        [Test]
        public void SyncIdFromUid_OnlyAppUidsWithGlobalId()
        {
            Assert.AreEqual("abc123", IcsCalendar.SyncIdFromUid("desktop-schedule-abc123@local"));
            Assert.IsNull(IcsCalendar.SyncIdFromUid("desktop-schedule-42@local"));
            Assert.IsNull(IcsCalendar.SyncIdFromUid("xyz@google.com"));
            Assert.IsNull(IcsCalendar.SyncIdFromUid(null));
        }

        [Test]
        public void MergeInto_UpdatesTime_KeepsMissingMemoAndAlarm()
        {
            ScheduleEntry existing = Timed(5, "점심", new DateTime(2026, 12, 21, 12, 0, 0));
            existing.Memo = "내 메모";
            existing.AlarmMinutesBefore = 10;
            existing.IsShared = true;
            existing.SharedEventId = "s1";
            ScheduleEntry incoming = Timed(0, "점심", new DateTime(2026, 12, 21, 13, 0, 0));

            Assert.IsTrue(IcsCalendar.MergeInto(existing, incoming, out ScheduleEntry merged));
            Assert.AreEqual(5L, merged.Id);
            Assert.AreEqual(incoming.StartAt, merged.StartAt);
            Assert.AreEqual("내 메모", merged.Memo);
            Assert.AreEqual(10, merged.AlarmMinutesBefore);
            Assert.AreEqual("s1", merged.SharedEventId);

            Assert.IsFalse(IcsCalendar.MergeInto(merged, incoming, out _));
        }
    }
}
