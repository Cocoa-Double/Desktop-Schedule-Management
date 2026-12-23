using System;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.Tests.Common;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Todo
{
    public class TodoBookTests
    {
        #region Private Helpers

        private static readonly DateTime BaseTime = new DateTime(2026, 12, 18, 9, 0, 0);

        private static TodoEntry Create(string text, DateTime? due = null)
        {
            TodoEntry entry = new TodoEntry();
            entry.Text = text;
            entry.Due = due;
            return entry;
        }

        #endregion

        #region Tests

        [Test]
        public void Upsert_AssignsIdAndCreated()
        {
            TodoBook book = new TodoBook(new FakeClock(BaseTime));
            TodoEntry entry = Create("  우유  ");

            long id = book.Upsert(entry);

            Assert.AreEqual(1, id);
            Assert.AreEqual(BaseTime.Ticks, entry.CreatedTicks);
            Assert.AreEqual("우유", book.GetAll()[0].Text);
        }

        [Test]
        public void Order_UndoneByDue_ThenDoneByRecent()
        {
            FakeClock clock = new FakeClock(BaseTime);
            TodoBook book = new TodoBook(clock);
            long noDue = book.Upsert(Create("a"));
            long late = book.Upsert(Create("b", BaseTime.AddDays(3)));
            long soon = book.Upsert(Create("c", BaseTime.AddDays(1)));
            long done1 = book.Upsert(Create("d"));
            long done2 = book.Upsert(Create("e"));

            book.TryGet(done1, out TodoEntry first);
            first = first.Clone();
            first.IsDone = true;
            book.Upsert(first);
            clock.Advance(TimeSpan.FromMinutes(1));
            book.TryGet(done2, out TodoEntry second);
            second = second.Clone();
            second.IsDone = true;
            book.Upsert(second);

            long[] ids = Array.ConvertAll(new[] { 0, 1, 2, 3, 4 }, i => book.GetAll()[i].Id);
            CollectionAssert.AreEqual(new[] { soon, late, noDue, done2, done1 }, ids);
            Assert.AreEqual(3, book.RemainingCount);
        }

        [Test]
        public void Undo_ClearsDoneTicks()
        {
            TodoBook book = new TodoBook(new FakeClock(BaseTime));
            TodoEntry entry = Create("a");
            entry.IsDone = true;
            book.Upsert(entry);
            Assert.Greater(entry.DoneTicks, 0);

            entry.IsDone = false;
            book.Upsert(entry);
            Assert.AreEqual(0, entry.DoneTicks);
        }

        [Test]
        public void RemoveDone_RemovesOnlyDone()
        {
            TodoBook book = new TodoBook(new FakeClock(BaseTime));
            book.Upsert(Create("a"));
            TodoEntry done = Create("b");
            done.IsDone = true;
            book.Upsert(done);
            int changed = 0;
            book.Changed += () => changed++;

            Assert.AreEqual(1, book.RemoveDone());
            Assert.AreEqual(1, book.GetAll().Count);
            Assert.AreEqual(1, changed);
            Assert.AreEqual(0, book.RemoveDone());
            Assert.AreEqual(1, changed);
        }

        [Test]
        public void ArchiveDone_KeepsDoneButMarksArchived()
        {
            TodoBook book = new TodoBook(new FakeClock(BaseTime));
            book.Upsert(Create("a"));
            TodoEntry done = Create("b");
            done.IsDone = true;
            long doneId = book.Upsert(done);
            int changed = 0;
            book.Changed += () => changed++;

            Assert.AreEqual(1, book.ArchiveDone());
            Assert.AreEqual(2, book.GetAll().Count);
            Assert.IsTrue(book.TryGet(doneId, out TodoEntry stored) && stored.IsArchived);
            Assert.AreEqual(BaseTime.Ticks, stored.DoneTicks);
            Assert.AreEqual(1, changed);
            Assert.AreEqual(0, book.ArchiveDone());
            Assert.AreEqual(1, changed);
        }

        [Test]
        public void Upsert_Undone_ClearsArchived()
        {
            TodoBook book = new TodoBook(new FakeClock(BaseTime));
            TodoEntry done = Create("b");
            done.IsDone = true;
            long id = book.Upsert(done);
            book.ArchiveDone();
            book.TryGet(id, out TodoEntry stored);

            TodoEntry copy = stored.Clone();
            copy.IsDone = false;
            book.Upsert(copy);

            Assert.IsTrue(book.TryGet(id, out TodoEntry reopened));
            Assert.IsFalse(reopened.IsArchived);
            Assert.AreEqual(0, reopened.DoneTicks);
        }

        [Test]
        public void Load_FixesNextId()
        {
            TodoSaveData data = new TodoSaveData();
            data.NextId = 1;
            data.Entries.Add(new TodoEntry { Id = 7, Text = "x" });
            data.Entries.Add(null);
            TodoBook book = new TodoBook(new FakeClock(BaseTime), data);

            Assert.AreEqual(8, book.Upsert(Create("y")));
            Assert.AreEqual(2, book.GetAll().Count);
        }

        [Test]
        public void IsOverdue()
        {
            TodoEntry entry = Create("a", BaseTime.AddDays(-1));
            Assert.IsTrue(entry.IsOverdue(BaseTime));
            entry.Due = BaseTime;
            Assert.IsFalse(entry.IsOverdue(BaseTime));
        }

        #endregion
    }
}
