using System;
using DesktopSchedule.Core.Common;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Common
{
    public class DateTimeInputTests
    {
        #region Constants

        private static readonly DateTime Today = new DateTime(2026, 12, 18, 15, 30, 0);

        #endregion

        #region Date

        [TestCase("2026-12-25", 2026, 12, 25)]
        [TestCase("2027.1.3", 2027, 1, 3)]
        [TestCase("2027/01/03", 2027, 1, 3)]
        [TestCase("20270103", 2027, 1, 3)]
        [TestCase("12-25", 2026, 12, 25)]
        [TestCase("1/3", 2026, 1, 3)]
        [TestCase("12.25.", 2026, 12, 25)]
        [TestCase("1225", 2026, 12, 25)]
        [TestCase("오늘", 2026, 12, 18)]
        [TestCase(" 내일 ", 2026, 12, 19)]
        [TestCase("모레", 2026, 12, 20)]
        public void TryParseDate_Accepts(string text, int year, int month, int day)
        {
            Assert.IsTrue(DateTimeInput.TryParseDate(text, Today, out DateTime date));
            Assert.AreEqual(new DateTime(year, month, day), date);
        }

        [TestCase("")]
        [TestCase("13-01")]
        [TestCase("2-29")]
        [TestCase("abc")]
        [TestCase("2026-02-30")]
        public void TryParseDate_Rejects(string text)
        {
            Assert.IsFalse(DateTimeInput.TryParseDate(text, Today, out _));
        }

        #endregion

        #region Time

        [TestCase("9", 9, 0)]
        [TestCase("09", 9, 0)]
        [TestCase("9:30", 9, 30)]
        [TestCase("21:05", 21, 5)]
        [TestCase("930", 9, 30)]
        [TestCase("0930", 9, 30)]
        [TestCase("21시", 21, 0)]
        [TestCase("9시30분", 9, 30)]
        [TestCase("오후 3시", 15, 0)]
        [TestCase("오전 9:30", 9, 30)]
        [TestCase("오전 12시", 0, 0)]
        [TestCase("오후 12시", 12, 0)]
        [TestCase("0", 0, 0)]
        public void TryParseTime_Accepts(string text, int hour, int minute)
        {
            Assert.IsTrue(DateTimeInput.TryParseTime(text, out TimeSpan time));
            Assert.AreEqual(new TimeSpan(hour, minute, 0), time);
        }

        [TestCase("")]
        [TestCase("24")]
        [TestCase("9:60")]
        [TestCase("9:5")]
        [TestCase("오후 13시")]
        [TestCase("12345")]
        [TestCase("-1")]
        [TestCase("abc")]
        public void TryParseTime_Rejects(string text)
        {
            Assert.IsFalse(DateTimeInput.TryParseTime(text, out _));
        }

        #endregion

        #region Format

        [Test]
        public void Format_RoundTrips()
        {
            DateTime value = new DateTime(2026, 1, 5, 7, 3, 0);

            Assert.AreEqual("2026-01-05", DateTimeInput.FormatDate(value));
            Assert.AreEqual("07:03", DateTimeInput.FormatTime(value));
            Assert.AreEqual("1월 5일 (월)", DateTimeInput.FormatDayTitle(value));
        }

        #endregion
    }
}
