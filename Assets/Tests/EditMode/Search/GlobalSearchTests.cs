using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Memo;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Search;
using DesktopSchedule.Core.Todo;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Search
{
    public class GlobalSearchTests
    {
        #region Private Helpers

        private static readonly DateTime Now = new DateTime(2026, 12, 18, 9, 0, 0);

        private static ScheduleEntry Schedule(long id, string title, DateTime start, string memo = null, ScheduleRepeat repeat = ScheduleRepeat.None)
        {
            return new ScheduleEntry { Id = id, Title = title, StartAt = start, EndAt = start.AddHours(1), Memo = memo, Repeat = repeat };
        }

        private static List<SearchHit> Run(string query, ScheduleEntry[] schedules = null, TodoEntry[] todos = null, MemoEntry[] memos = null)
        {
            List<SearchHit> results = new List<SearchHit>();
            GlobalSearch.Run(query, schedules, todos, memos, Now, results);
            return results;
        }

        #endregion

        #region Tests

        [Test]
        public void EmptyQuery_FindsNothing()
        {
            Assert.AreEqual(0, Run("  ", new[] { Schedule(1, "회의", Now) }).Count);
        }

        [Test]
        public void AllWordsMustMatch_IgnoreCase()
        {
            List<SearchHit> results = Run("팀 MEETING", new[] { Schedule(1, "팀 meeting", Now), Schedule(2, "팀 점심", Now) });
            Assert.AreEqual(1, results.Count);
            Assert.AreEqual(1L, results[0].Id);
        }

        [Test]
        public void Schedules_UpcomingFirstThenPastRecent()
        {
            List<SearchHit> results = Run("회의", new[]
            {
                Schedule(1, "회의 A", Now.AddDays(-10)),
                Schedule(2, "회의 B", Now.AddDays(3)),
                Schedule(3, "회의 C", Now.AddDays(-2)),
                Schedule(4, "회의 D", Now.AddDays(1))
            });

            CollectionAssert.AreEqual(new long[] { 4, 2, 3, 1 }, results.ConvertAll(hit => hit.Id));
        }

        [Test]
        public void Repeating_DateIsNextOccurrence()
        {
            List<SearchHit> results = Run("스탠드업", new[] { Schedule(1, "스탠드업", Now.AddDays(-30).Date.AddHours(10), repeat: ScheduleRepeat.Daily) });
            Assert.AreEqual(Now.Date.AddHours(10), results[0].Date);
        }

        [Test]
        public void ScheduleMemo_GivesSnippet()
        {
            List<SearchHit> results = Run("#업무", new[] { Schedule(1, "보고", Now, "준비물 #업무 자료") });
            Assert.AreEqual(1, results.Count);
            StringAssert.Contains("#업무", results[0].Snippet);
        }

        [Test]
        public void TodosAndMemos()
        {
            TodoEntry todo = new TodoEntry { Id = 5, Text = "우유 사기", IsDone = true };
            MemoEntry memo = new MemoEntry { Id = 7, Text = "장보기 목록\n우유, 계란" };
            List<SearchHit> results = Run("우유", todos: new[] { todo }, memos: new[] { memo });

            Assert.AreEqual(2, results.Count);
            Assert.AreEqual(SearchKind.Todo, results[0].Kind);
            Assert.IsTrue(results[0].IsDone);
            Assert.AreEqual(SearchKind.Memo, results[1].Kind);
            Assert.AreEqual("장보기 목록", results[1].Title);
        }

        [Test]
        public void Snippet_TrimsWithEllipsis()
        {
            string text = new string('가', 40) + "찾는말" + new string('나', 40);
            string snippet = GlobalSearch.MakeSnippet(text, new[] { "찾는말" });
            StringAssert.StartsWith("…", snippet);
            StringAssert.EndsWith("…", snippet);
            StringAssert.Contains("찾는말", snippet);
        }

        #endregion
    }
}
