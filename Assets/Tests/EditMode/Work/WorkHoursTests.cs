using System;
using DesktopSchedule.Core.Work;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Work
{
    public class WorkHoursTests
    {
        //== 2026-12-21 은 월요일
        private static readonly DateTime Monday = new DateTime(2026, 12, 21);

        private static WorkHours Office()
        {
            return new WorkHours(true, 9 * 60, 18 * 60, WorkHours.Weekdays, new[] { new TimeWindow(12 * 60, 13 * 60) });
        }

        [Test]
        public void Disabled_IsDisabled()
        {
            WorkHours hours = new WorkHours(false, 540, 1080);
            Assert.AreEqual(WorkPeriod.Disabled, hours.GetPeriod(Monday.AddHours(10)));
            Assert.IsFalse(WorkHours.IsRestPeriod(WorkPeriod.Disabled));
        }

        [Test]
        public void Weekday_WorkBreakOff()
        {
            WorkHours hours = Office();
            Assert.AreEqual(WorkPeriod.OffDuty, hours.GetPeriod(Monday.AddHours(8).AddMinutes(59)));
            Assert.AreEqual(WorkPeriod.Work, hours.GetPeriod(Monday.AddHours(9)));
            Assert.AreEqual(WorkPeriod.Break, hours.GetPeriod(Monday.AddHours(12).AddMinutes(30)));
            Assert.AreEqual(WorkPeriod.Work, hours.GetPeriod(Monday.AddHours(13)));
            Assert.AreEqual(WorkPeriod.OffDuty, hours.GetPeriod(Monday.AddHours(18)));
        }

        [Test]
        public void Weekend_IsOffDuty()
        {
            Assert.AreEqual(WorkPeriod.OffDuty, Office().GetPeriod(Monday.AddDays(-1).AddHours(10)));
            Assert.AreEqual(WorkPeriod.OffDuty, Office().GetPeriod(Monday.AddDays(5).AddHours(10)));
        }

        [Test]
        public void Overnight_UsesStartDay()
        {
            WorkHours night = new WorkHours(true, 22 * 60, 6 * 60, WorkHours.Weekdays);

            //== 금요일 22시 출근 → 토요일 새벽은 근무, 일요일 23시는 쉬는 날, 월요일 새벽(일요일 출근분)은 쉬는 날
            DateTime friday = Monday.AddDays(4);
            Assert.AreEqual(WorkPeriod.Work, night.GetPeriod(friday.AddHours(23)));
            Assert.AreEqual(WorkPeriod.Work, night.GetPeriod(friday.AddDays(1).AddHours(3)));
            Assert.AreEqual(WorkPeriod.OffDuty, night.GetPeriod(Monday.AddDays(-1).AddHours(23)));
            Assert.AreEqual(WorkPeriod.OffDuty, night.GetPeriod(Monday.AddHours(3)));
            Assert.AreEqual(WorkPeriod.OffDuty, night.GetPeriod(friday.AddHours(12)));
        }

        [Test]
        public void BreakOutsideShift_IsOffDuty()
        {
            WorkHours hours = new WorkHours(true, 540, 1080, WorkHours.Weekdays, new[] { new TimeWindow(19 * 60, 20 * 60) });
            Assert.AreEqual(WorkPeriod.OffDuty, hours.GetPeriod(Monday.AddHours(19).AddMinutes(30)));
        }

        [Test]
        public void EmptyBreak_Ignored()
        {
            WorkHours hours = new WorkHours(true, 540, 1080, WorkHours.Weekdays, new[] { new TimeWindow(600, 600) });
            Assert.AreEqual(0, hours.Breaks.Count);
            Assert.AreEqual(WorkPeriod.Work, hours.GetPeriod(Monday.AddHours(10)));
        }

        [Test]
        public void Format_PadsAndWraps()
        {
            Assert.AreEqual("09:05", WorkHours.Format(545));
            Assert.AreEqual("00:30", WorkHours.Format(WorkHours.MinutesPerDay + 30));
        }
    }
}
