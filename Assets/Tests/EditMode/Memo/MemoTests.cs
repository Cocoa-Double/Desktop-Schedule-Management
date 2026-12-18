using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Memo;
using DesktopSchedule.Tests.Common;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Memo
{
    public class MemoTests
    {
        #region Constants

        private static readonly DateTime BaseTime = new DateTime(2026, 12, 18, 9, 0, 0);

        #endregion

        #region Private Helpers

        private static MemoEntry Create(string text, params string[] tags)
        {
            MemoEntry entry = new MemoEntry();
            entry.Text = text;
            entry.Tags = new List<string>(tags);
            return entry;
        }

        private static MemoBook CreateBook(out FakeClock clock)
        {
            clock = new FakeClock(BaseTime);
            return new MemoBook(clock);
        }

        #endregion

        #region MemoTags

        [Test]
        public void Normalize_StripsHashAndCutsAtSeparator()
        {
            Assert.AreEqual("업무", MemoTags.Normalize("  #업무 "));
            Assert.AreEqual("a", MemoTags.Normalize("##a,b"));
            Assert.AreEqual(string.Empty, MemoTags.Normalize("#"));
            Assert.AreEqual(MemoTags.MaxTagLength, MemoTags.Normalize(new string('가', 50)).Length);
        }

        [Test]
        public void ParseInput_AcceptsCommaSpaceHash_DedupesIgnoringCase()
        {
            List<string> tags = MemoTags.ParseInput("업무, 급함 #업무 #Work #work");

            CollectionAssert.AreEqual(new[] { "업무", "급함", "Work" }, tags);
        }

        [Test]
        public void ExtractHashtags_OnlyAtWordStart()
        {
            List<string> tags = MemoTags.ExtractHashtags("회의 #업무\n#급함, C# 공부 (#메모) 끝 #정리.");

            CollectionAssert.AreEqual(new[] { "업무", "급함", "메모", "정리" }, tags);
        }

        [Test]
        public void Format_PrefixesHash()
        {
            Assert.AreEqual("#a #b", MemoTags.Format(new[] { "a", "b" }));
            Assert.AreEqual(string.Empty, MemoTags.Format(new string[0]));
        }

        #endregion

        #region MemoEntry

        [Test]
        public void Title_IsFirstNonEmptyLine()
        {
            Assert.AreEqual("첫 줄", Create("\n  첫 줄  \n둘째").Title);
            Assert.AreEqual("(빈 메모)", Create("   ").Title);
        }

        [Test]
        public void AllTags_MergesExplicitAndHashtags()
        {
            MemoEntry entry = Create("내용 #급함 #업무", "업무");

            CollectionAssert.AreEqual(new[] { "업무", "급함" }, entry.AllTags);
            Assert.IsTrue(entry.HasTag("#급함"));
            Assert.IsTrue(entry.HasTag("업무"));
            Assert.IsFalse(entry.HasTag("기타"));
        }

        #endregion

        #region MemoQuery

        [Test]
        public void Query_TagAndWordsMustAllMatch()
        {
            MemoEntry entry = Create("내일 회의 자료 준비", "업무");

            Assert.IsTrue(MemoQuery.Parse("회의 #업무").Matches(entry));
            Assert.IsTrue(MemoQuery.Parse("#업무").Matches(entry));
            Assert.IsTrue(MemoQuery.Parse("").Matches(entry));
            Assert.IsFalse(MemoQuery.Parse("회의 #개인").Matches(entry));
            Assert.IsFalse(MemoQuery.Parse("회의 점심").Matches(entry));
        }

        [Test]
        public void Query_WordMatchesTagPartially_IgnoringCase()
        {
            MemoEntry entry = Create("본문", "Project");

            Assert.IsTrue(MemoQuery.Parse("proj").Matches(entry));
            Assert.IsTrue(MemoQuery.Parse("#project").Matches(entry));
            Assert.IsFalse(MemoQuery.Parse("#proj").Matches(entry));
        }

        [Test]
        public void Query_JoinedTagsAreSplit()
        {
            MemoQuery query = MemoQuery.Parse("#a#b");

            CollectionAssert.AreEqual(new[] { "a", "b" }, query.Tags);
        }

        #endregion

        #region MemoBook

        [Test]
        public void Upsert_IssuesIds_KeepsCreated_UpdatesTime()
        {
            MemoBook book = CreateBook(out FakeClock clock);
            MemoEntry entry = Create("a");
            long id = book.Upsert(entry);
            long created = entry.CreatedTicks;

            clock.Advance(TimeSpan.FromMinutes(5));
            MemoEntry edit = entry.Clone();
            edit.CreatedTicks = 0;
            edit.Text = "b";
            book.Upsert(edit);

            Assert.AreEqual(1, id);
            Assert.IsTrue(book.TryGet(id, out MemoEntry stored));
            Assert.AreEqual(created, stored.CreatedTicks);
            Assert.AreEqual(BaseTime.AddMinutes(5).Ticks, stored.UpdatedTicks);
        }

        [Test]
        public void GetAll_PinnedFirstThenRecent()
        {
            MemoBook book = CreateBook(out FakeClock clock);
            long old = book.Upsert(Create("old"));
            clock.Advance(TimeSpan.FromMinutes(1));
            long recent = book.Upsert(Create("recent"));
            clock.Advance(TimeSpan.FromMinutes(1));
            MemoEntry pinned = Create("pinned");
            pinned.IsPinned = true;
            clock.Advance(TimeSpan.FromMinutes(-10));
            long pinnedId = book.Upsert(pinned);

            IReadOnlyList<MemoEntry> all = book.GetAll();
            Assert.AreEqual(pinnedId, all[0].Id);
            Assert.AreEqual(recent, all[1].Id);
            Assert.AreEqual(old, all[2].Id);
        }

        [Test]
        public void Upsert_RemovingHashtagFromText_RemovesTag()
        {
            MemoBook book = CreateBook(out _);
            MemoEntry entry = Create("할 일 #업무");
            long id = book.Upsert(entry);

            MemoEntry edit = entry.Clone();
            edit.Text = "할 일";
            book.Upsert(edit);

            book.TryGet(id, out MemoEntry stored);
            Assert.IsFalse(stored.HasTag("업무"));
            Assert.AreEqual(0, book.GetTagCounts().Count);
        }

        [Test]
        public void Upsert_NormalizesExplicitTags()
        {
            MemoBook book = CreateBook(out _);
            MemoEntry entry = Create("본문", "#업무", "업무", " ", "Work");
            long id = book.Upsert(entry);

            book.TryGet(id, out MemoEntry stored);
            CollectionAssert.AreEqual(new[] { "업무", "Work" }, stored.Tags);
        }

        [Test]
        public void GetTagCounts_CountsIgnoringCase_SortedByCountThenName()
        {
            MemoBook book = CreateBook(out _);
            book.Upsert(Create("1 #업무"));
            book.Upsert(Create("2", "업무", "개인"));
            book.Upsert(Create("3 #Work"));
            book.Upsert(Create("4", "work"));

            IReadOnlyList<KeyValuePair<string, int>> counts = book.GetTagCounts();

            Assert.AreEqual(3, counts.Count);
            Assert.AreEqual(2, counts[0].Value);
            Assert.AreEqual(2, counts[1].Value);
            Assert.AreEqual("개인", counts[2].Key);
            Assert.AreEqual(1, counts[2].Value);
        }

        [Test]
        public void Search_FiltersByQuery()
        {
            MemoBook book = CreateBook(out _);
            book.Upsert(Create("회의 자료 #업무"));
            book.Upsert(Create("장보기 목록 #개인"));

            Assert.AreEqual(1, book.Search("#업무").Count);
            Assert.AreEqual(1, book.Search("목록").Count);
            Assert.AreEqual(2, book.Search("  ").Count);
            Assert.AreEqual(0, book.Search("회의 #개인").Count);
        }

        [Test]
        public void Remove_RaisesChanged()
        {
            MemoBook book = CreateBook(out _);
            long id = book.Upsert(Create("a"));
            int count = 0;
            book.Changed += () => count++;

            Assert.IsTrue(book.Remove(id));
            Assert.IsFalse(book.Remove(id));
            Assert.AreEqual(1, count);
        }

        [Test]
        public void Load_DropsNulls_FixesNextId()
        {
            MemoSaveData data = new MemoSaveData();
            data.Entries.Add(new MemoEntry { Id = 7, Text = "a" });
            data.Entries.Add(null);

            MemoBook book = new MemoBook(new FakeClock(BaseTime), data);

            Assert.AreEqual(1, book.GetAll().Count);
            Assert.AreEqual(8, book.Upsert(Create("b")));
        }

        #endregion
    }
}
