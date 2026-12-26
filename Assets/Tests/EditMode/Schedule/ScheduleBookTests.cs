using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Sync;
using DesktopSchedule.Tests.Common;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Schedule
{
    public class ScheduleBookTests
    {
        #region Constants

        private static readonly DateTime BaseTime = new DateTime(2026, 12, 15, 9, 0, 0);

        #endregion

        #region Private Helpers

        //== 시작 = BaseTime + startMinute, 길이 durationMinute 분
        private static ScheduleEntry Create(int startMinute, int durationMinute = 60, long id = 0)
        {
            ScheduleEntry entry = new ScheduleEntry();
            entry.Id = id;
            entry.Title = "schedule" + startMinute;
            entry.StartAt = BaseTime.AddMinutes(startMinute);
            entry.EndAt = entry.StartAt.AddMinutes(durationMinute);
            return entry;
        }

        private static ScheduleBook CreateBook(out FakeClock clock)
        {
            clock = new FakeClock(BaseTime);
            return new ScheduleBook(clock);
        }

        #endregion

        #region Upsert

        [Test]
        public void Upsert_IssuesIdsInOrder_AndWritesBackToCaller()
        {
            ScheduleBook book = CreateBook(out _);
            ScheduleEntry first = Create(0);
            ScheduleEntry second = Create(30);

            Assert.AreEqual(1, book.Upsert(first));
            Assert.AreEqual(2, book.Upsert(second));
            Assert.AreEqual(1, first.Id);
            Assert.AreEqual(2, second.Id);
        }

        [Test]
        public void Upsert_StoresCopy_CallerEditsDoNotLeak()
        {
            ScheduleBook book = CreateBook(out _);
            ScheduleEntry entry = Create(0);
            long id = book.Upsert(entry);

            entry.Title = "changed";

            Assert.IsTrue(book.TryGet(id, out ScheduleEntry stored));
            Assert.AreEqual("schedule0", stored.Title);
        }

        [Test]
        public void Upsert_ExistingId_ReplacesAndKeepsSorted()
        {
            ScheduleBook book = CreateBook(out _);
            long early = book.Upsert(Create(0));
            book.Upsert(Create(60));

            //== 맨 앞 일정을 맨 뒤로 옮긴다
            ScheduleEntry moved = Create(120, 60, early);
            book.Upsert(moved);

            IReadOnlyList<ScheduleEntry> all = book.GetAll();
            Assert.AreEqual(2, all.Count);
            Assert.AreEqual(early, all[1].Id);
        }

        [Test]
        public void Upsert_SameTick_StillAdvancesUpdatedTicks()
        {
            ScheduleBook book = CreateBook(out _);
            ScheduleEntry entry = Create(0);
            book.Upsert(entry);
            long firstTicks = entry.UpdatedTicks;

            book.Upsert(entry);

            Assert.Greater(entry.UpdatedTicks, firstTicks);
        }

        [Test]
        public void Upsert_ExplicitId_MovesNextIdPastIt()
        {
            ScheduleBook book = CreateBook(out _);
            book.Upsert(Create(0, 60, 10));

            Assert.AreEqual(11, book.Upsert(Create(30)));
        }

        [Test]
        public void Upsert_RaisesChanged()
        {
            ScheduleBook book = CreateBook(out _);
            int count = 0;
            book.Changed += () => count++;

            book.Upsert(Create(0));

            Assert.AreEqual(1, count);
        }

        #endregion

        #region Google

        [Test]
        public void NeedsGooglePush_NewThenPushedThenEdited()
        {
            ScheduleBook book = CreateBook(out FakeClock clock);
            long id = book.Upsert(Create(0));
            book.TryGet(id, out ScheduleEntry stored);
            Assert.IsTrue(stored.NeedsGooglePush);

            book.MarkGooglePushed(id, "g1", stored.UpdatedTicks);
            book.TryGet(id, out stored);
            Assert.IsFalse(stored.NeedsGooglePush);
            Assert.AreEqual("g1", stored.GoogleEventId);

            clock.Advance(TimeSpan.FromMinutes(1));
            ScheduleEntry edit = stored.Clone();
            edit.Title = "edited";
            book.Upsert(edit);
            book.TryGet(id, out stored);
            Assert.IsTrue(stored.NeedsGooglePush);
            Assert.AreEqual("g1", stored.GoogleEventId);
        }

        [Test]
        public void MarkGooglePushed_EditedWhilePushing_StillNeedsPush()
        {
            ScheduleBook book = CreateBook(out FakeClock clock);
            long id = book.Upsert(Create(0));
            book.TryGet(id, out ScheduleEntry stored);
            long sentTicks = stored.UpdatedTicks;

            //== 올리는 요청이 가는 사이에 사용자가 고친다
            clock.Advance(TimeSpan.FromSeconds(5));
            ScheduleEntry edit = stored.Clone();
            edit.Title = "edited";
            book.Upsert(edit);

            book.MarkGooglePushed(id, "g1", sentTicks);
            book.TryGet(id, out stored);

            Assert.AreEqual("g1", stored.GoogleEventId);
            Assert.IsTrue(stored.NeedsGooglePush);
        }

        [Test]
        public void Remove_PushedEntry_QueuesGoogleDelete()
        {
            ScheduleBook book = CreateBook(out _);
            long pushed = book.Upsert(Create(0));
            long local = book.Upsert(Create(30));
            book.TryGet(pushed, out ScheduleEntry pushedEntry);
            book.MarkGooglePushed(pushed, "g1", pushedEntry.UpdatedTicks);

            Assert.IsTrue(book.Remove(pushed));
            Assert.IsTrue(book.Remove(local));
            Assert.IsFalse(book.Remove(local));

            CollectionAssert.AreEqual(new[] { "g1" }, book.PendingGoogleDeleteIds);
            Assert.IsTrue(book.MarkGoogleDeleted("g1"));
            Assert.IsFalse(book.MarkGoogleDeleted("g1"));
            Assert.AreEqual(0, book.PendingGoogleDeleteIds.Count);
        }

        [Test]
        public void Shared_PushThenUnshare_NeedsRemove_ThenCleared()
        {
            ScheduleBook book = CreateBook(out FakeClock clock);
            ScheduleEntry entry = Create(0);
            long id = book.Upsert(entry);
            book.TryGet(id, out ScheduleEntry stored);
            Assert.IsFalse(stored.NeedsSharedPush);

            clock.Advance(TimeSpan.FromMinutes(1));
            ScheduleEntry edit = stored.Clone();
            edit.IsShared = true;
            book.Upsert(edit);
            book.TryGet(id, out stored);
            Assert.IsTrue(stored.NeedsSharedPush);

            book.MarkSharedPushed(id, "s1", stored.UpdatedTicks);
            book.TryGet(id, out stored);
            Assert.IsFalse(stored.NeedsSharedPush);
            Assert.IsTrue(stored.NeedsGooglePush);

            clock.Advance(TimeSpan.FromMinutes(1));
            edit = stored.Clone();
            edit.IsShared = false;
            book.Upsert(edit);
            book.TryGet(id, out stored);
            Assert.IsTrue(stored.NeedsSharedRemove);

            book.MarkSharedPushed(id, null, 0);
            book.TryGet(id, out stored);
            Assert.IsFalse(stored.NeedsSharedRemove);
            Assert.IsFalse(stored.HasSharedEvent);
        }

        [Test]
        public void Remove_SharedEntry_QueuesSharedDelete()
        {
            ScheduleBook book = CreateBook(out _);
            ScheduleEntry entry = Create(0);
            entry.IsShared = true;
            long id = book.Upsert(entry);
            book.TryGet(id, out ScheduleEntry stored);
            book.MarkSharedPushed(id, "s1", stored.UpdatedTicks);

            book.Remove(id);

            Assert.AreEqual(1, book.PendingSharedDeleteIds.Count);
            Assert.AreEqual("s1", book.PendingSharedDeleteIds[0]);
            Assert.AreEqual(0, book.PendingGoogleDeleteIds.Count);
            Assert.IsTrue(book.MarkSharedDeleted("s1"));
            Assert.AreEqual(0, book.PendingSharedDeleteIds.Count);
        }

        [Test]
        public void ApplySync_KeepsLocalSharedEventId()
        {
            ScheduleBook book = CreateBook(out FakeClock clock);
            ScheduleEntry entry = Create(0);
            entry.IsShared = true;
            long id = book.Upsert(entry);
            book.TryGet(id, out ScheduleEntry stored);
            book.MarkSharedPushed(id, "s1", stored.UpdatedTicks);

            //== 다른 기기가 제목을 고쳤다(그 기기 복사본에는 공유 캘린더 ID 가 없음)
            ScheduleEntry incoming = stored.Clone();
            incoming.SharedEventId = null;
            incoming.SharedSyncedTicks = 0;
            incoming.Title = "고침";
            incoming.UpdatedTicks = stored.UpdatedTicks + 100;
            book.ApplySync(new[] { incoming }, new SyncTombstone[0]);

            book.TryGet(id, out stored);
            Assert.AreEqual("고침", stored.Title);
            Assert.AreEqual("s1", stored.SharedEventId);
            Assert.IsTrue(stored.NeedsSharedPush);
        }

        #endregion

        #region GetRange

        [Test]
        public void GetRange_ReturnsOverlappingOnly_HalfOpen()
        {
            ScheduleBook book = CreateBook(out _);
            //== 구간은 09:00~10:00. 07~08 앞, 08~09 맞닿기만 함, 08:30~10 걸침, 09:15~09:45 안, 10:00 시작은 구간 끝이라 제외
            long before = book.Upsert(Create(-120, 60));
            long touching = book.Upsert(Create(-60, 60));
            long spanning = book.Upsert(Create(-30, 90));
            long inside = book.Upsert(Create(15, 30));
            long after = book.Upsert(Create(60, 30));

            IReadOnlyList<ScheduleEntry> range = book.GetRange(BaseTime, BaseTime.AddHours(1));

            List<long> ids = new List<long>();
            for (int i = 0; i < range.Count; i++)
            {
                ids.Add(range[i].Id);
            }

            CollectionAssert.AreEqual(new[] { spanning, inside }, ids);
            CollectionAssert.DoesNotContain(ids, before);
            CollectionAssert.DoesNotContain(ids, touching);
            CollectionAssert.DoesNotContain(ids, after);
        }

        [Test]
        public void GetRange_PointEntry_IncludedAtStartOnly()
        {
            ScheduleBook book = CreateBook(out _);
            long atStart = book.Upsert(Create(0, 0));
            book.Upsert(Create(60, 0));

            IReadOnlyList<ScheduleEntry> range = book.GetRange(BaseTime, BaseTime.AddHours(1));

            Assert.AreEqual(1, range.Count);
            Assert.AreEqual(atStart, range[0].Id);
        }

        #endregion

        #region Load

        [Test]
        public void Load_DropsNulls_SortsAndFixesNextId()
        {
            ScheduleSaveData data = new ScheduleSaveData();
            data.NextId = 2;
            data.Entries.Add(Create(60, 60, 5));
            data.Entries.Add(null);
            data.Entries.Add(Create(0, 60, 3));

            ScheduleBook book = new ScheduleBook(new FakeClock(BaseTime), data);

            IReadOnlyList<ScheduleEntry> all = book.GetAll();
            Assert.AreEqual(2, all.Count);
            Assert.AreEqual(3, all[0].Id);
            Assert.AreEqual(6, book.Upsert(Create(120)));
        }

        [Test]
        public void Load_NullData_StartsEmpty_WithoutChanged()
        {
            int count = 0;
            ScheduleBook book = new ScheduleBook(new FakeClock(BaseTime));
            book.Changed += () => count++;

            book.Load(null);

            Assert.AreEqual(0, book.GetAll().Count);
            Assert.AreEqual(0, count);
        }

        #endregion
    }
}
