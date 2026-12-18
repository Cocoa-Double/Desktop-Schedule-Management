using System;
using DesktopSchedule.Core.Quick;
using DesktopSchedule.Core.Schedule;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Quick
{
    public class QuickEntryParserTests
    {
        #region Constants

        //== 2026-12-18 은 금요일
        private static readonly DateTime Now = new DateTime(2026, 12, 18, 10, 0, 0);

        #endregion

        #region Private Helpers

        private static QuickEntry Schedule(string text)
        {
            QuickEntry entry = QuickEntryParser.Parse(text, Now);
            Assert.IsTrue(entry.IsSchedule, $"'{text}' 는 일정이어야 한다");
            return entry;
        }

        private static QuickEntry Memo(string text)
        {
            QuickEntry entry = QuickEntryParser.Parse(text, Now);
            Assert.IsTrue(entry.IsMemo, $"'{text}' 는 메모여야 한다");
            return entry;
        }

        #endregion

        #region Schedule

        [Test]
        public void TomorrowAfternoon_WithTag()
        {
            QuickEntry entry = Schedule("내일 3시 회의 #업무");

            Assert.AreEqual(new DateTime(2026, 12, 19, 15, 0, 0), entry.StartAt);
            Assert.AreEqual(entry.StartAt.AddHours(1), entry.EndAt);
            Assert.AreEqual("회의", entry.Title);
            CollectionAssert.AreEqual(new[] { "업무" }, entry.Tags);
            Assert.IsTrue(entry.IsPmGuessed);
            Assert.IsFalse(entry.IsAllDay);
        }

        [Test]
        public void MeridiemWithMinutes_Today()
        {
            QuickEntry entry = Schedule("오후 2시 30분 치과");

            Assert.AreEqual(new DateTime(2026, 12, 18, 14, 30, 0), entry.StartAt);
            Assert.AreEqual("치과", entry.Title);
            Assert.IsFalse(entry.IsPmGuessed);
        }

        [Test]
        public void PastTimeWithoutDate_MovesToTomorrow()
        {
            QuickEntry entry = Schedule("9시 회의");

            Assert.AreEqual(new DateTime(2026, 12, 19, 9, 0, 0), entry.StartAt);
            Assert.IsFalse(entry.IsPmGuessed);
        }

        [Test]
        public void MonthDay_TwoTokens_IsAllDay()
        {
            QuickEntry entry = Schedule("12월 24일 크리스마스 파티");

            Assert.IsTrue(entry.IsAllDay);
            Assert.AreEqual(new DateTime(2026, 12, 24), entry.StartAt);
            Assert.AreEqual("크리스마스 파티", entry.Title);
        }

        [Test]
        public void PastMonthDay_GoesToNextYear()
        {
            Assert.AreEqual(new DateTime(2027, 1, 3), Schedule("1월3일 여행").StartAt);
        }

        [Test]
        public void SlashDate_WithColonTime()
        {
            QuickEntry entry = Schedule("12/22 13:30 면접");

            Assert.AreEqual(new DateTime(2026, 12, 22, 13, 30, 0), entry.StartAt);
            Assert.AreEqual("면접", entry.Title);
        }

        [Test]
        public void Weekday_ThisWeekIncludingToday()
        {
            Assert.AreEqual(new DateTime(2026, 12, 18, 19, 0, 0), Schedule("금요일 회식 오후 7시").StartAt);
            Assert.AreEqual(new DateTime(2026, 12, 21), Schedule("월요일 보고").StartAt);
        }

        [Test]
        public void NextWeekWeekday_OneOrTwoTokens()
        {
            Assert.AreEqual(new DateTime(2026, 12, 21, 10, 0, 0), Schedule("다음주 월요일 10시 보고").StartAt);
            Assert.AreEqual(new DateTime(2026, 12, 25), Schedule("다음 주 금요일 휴가").StartAt);
        }

        [Test]
        public void Particles_AreIgnored()
        {
            QuickEntry until = Schedule("15:00까지 보고서");
            Assert.AreEqual(new DateTime(2026, 12, 18, 15, 0, 0), until.StartAt);
            Assert.AreEqual("보고서", until.Title);

            QuickEntry dateOnly = Schedule("내일까지 제출");
            Assert.IsTrue(dateOnly.IsAllDay);
            Assert.AreEqual(new DateTime(2026, 12, 19), dateOnly.StartAt);
        }

        [Test]
        public void HalfHour()
        {
            QuickEntry entry = Schedule("3시반 미팅");

            Assert.AreEqual(new DateTime(2026, 12, 18, 15, 30, 0), entry.StartAt);
            Assert.IsTrue(entry.IsPmGuessed);
        }

        [Test]
        public void OnlyFirstTimeIsUsed_RestStaysInTitle()
        {
            QuickEntry entry = Schedule("내일 오전 10시 회의 4시 정리");

            Assert.AreEqual(new DateTime(2026, 12, 19, 10, 0, 0), entry.StartAt);
            Assert.AreEqual("회의 4시 정리", entry.Title);
        }

        [Test]
        public void NoTitle_UsesPlaceholder()
        {
            Assert.AreEqual("(제목 없음)", Schedule("내일 5시").Title);
        }

        #endregion

        #region Memo

        [Test]
        public void NoDateOrTime_IsMemo_KeepsText()
        {
            QuickEntry entry = Memo("장보기 목록 #개인");

            Assert.AreEqual("장보기 목록 #개인", entry.MemoText);
            CollectionAssert.AreEqual(new[] { "개인" }, entry.Tags);
        }

        [TestCase("3시간 동안 공부")]
        [TestCase("1224호 회의실 예약")]
        [TestCase("시청 앞에서 만나기")]
        [TestCase("다음 버전 기획")]
        public void NumbersAndWordsWithoutTime_AreMemo(string text)
        {
            Memo(text);
        }

        [Test]
        public void Empty_IsNone()
        {
            Assert.AreEqual(QuickEntry.Kind.None, QuickEntryParser.Parse("   ", Now).EntryKind);
        }

        #endregion

        #region Describe

        [Test]
        public void Describe_ScheduleAndMemo()
        {
            Assert.AreEqual("일정 · 12/19(토) 15:00 회의 #업무  (오후로 봤어요)", QuickEntryParser.Describe(Schedule("내일 3시 회의 #업무")));
            Assert.AreEqual("일정 · 12/24(목) 종일 파티", QuickEntryParser.Describe(Schedule("12월 24일 파티")));
            Assert.AreEqual("메모 · 첫 줄", QuickEntryParser.Describe(Memo("첫 줄\n둘째 줄")));
        }

        #endregion

        #region Repeat, Todo

        [Test]
        public void EveryWeekday_Time()
        {
            QuickEntry entry = Schedule("평일 9시 스탠드업");
            Assert.AreEqual(ScheduleRepeat.Weekdays, entry.Repeat);
            Assert.AreEqual("스탠드업", entry.Title);
            Assert.AreEqual(9, entry.StartAt.Hour);
        }

        [Test]
        public void EveryDay_WithoutDate_IsScheduleFromToday()
        {
            QuickEntry entry = Schedule("매일 약 챙기기");
            Assert.AreEqual(ScheduleRepeat.Daily, entry.Repeat);
            Assert.IsTrue(entry.IsAllDay);
            Assert.AreEqual(Now.Date, entry.StartAt);
        }

        [Test]
        public void EveryMonth_Day()
        {
            QuickEntry entry = Schedule("매월 25일 월급");
            Assert.AreEqual(ScheduleRepeat.Monthly, entry.Repeat);
            Assert.AreEqual(new DateTime(2026, 12, 25), entry.StartAt);
            Assert.AreEqual("월급", entry.Title);
        }

        [Test]
        public void EveryMonth_PastDay_NextMonth()
        {
            QuickEntry entry = Schedule("매달 5일 관리비");
            Assert.AreEqual(new DateTime(2027, 1, 5), entry.StartAt);
        }

        [TestCase("할일 우유 사기")]
        [TestCase("할 일 우유 사기")]
        [TestCase("할일: 우유 사기")]
        [TestCase("todo 우유 사기")]
        public void TodoPrefix(string text)
        {
            QuickEntry entry = QuickEntryParser.Parse(text, Now);
            Assert.IsTrue(entry.IsTodo);
            Assert.AreEqual("우유 사기", entry.TodoText);
        }

        [Test]
        public void TodoWordInside_NotTodo()
        {
            Assert.IsFalse(QuickEntryParser.Parse("할일정리 노트", Now).IsTodo);
        }

        #endregion
    }
}
