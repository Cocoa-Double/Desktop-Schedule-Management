using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Memo;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Sync;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.Tests.Common;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Sync
{
    public class SyncBookTests
    {
        #region Private Helpers

        private static readonly DateTime BaseTime = new DateTime(2026, 12, 26, 9, 0, 0);

        private static ScheduleEntry Schedule(string title)
        {
            return new ScheduleEntry { Title = title, StartAt = BaseTime.AddHours(1), EndAt = BaseTime.AddHours(2) };
        }

        //== 한 기기의 저장 내용으로 합칠 묶음을 만든다
        private static SyncSet<ScheduleEntry> SetOf(string device, ScheduleBook book)
        {
            return new SyncSet<ScheduleEntry>(device, book.SaveData.Entries, book.SaveData.Deleted);
        }

        //== 두 기기를 합쳐 각자 반영한다
        private static void SyncBoth(ScheduleBook pc, ScheduleBook phone, DateTime now)
        {
            SyncMergeResult<ScheduleEntry> result = SyncMerge.Merge(new[] { SetOf("pc", pc), SetOf("phone", phone) }, e => e.SyncId, e => e.UpdatedTicks, (now - SyncMerge.TombstoneLifetime).Ticks);
            pc.ApplySync(result.Items, result.Deleted);
            phone.ApplySync(result.Items, result.Deleted);
        }

        #endregion

        #region Tests

        [Test]
        public void Upsert_AssignsSyncId_AndKeepsIt()
        {
            ScheduleBook book = new ScheduleBook(new FakeClock(BaseTime));
            ScheduleEntry entry = Schedule("회의");
            long id = book.Upsert(entry);
            string syncId = entry.SyncId;

            ScheduleEntry copy = new ScheduleEntry { Id = id, Title = "회의 2", StartAt = entry.StartAt, EndAt = entry.EndAt };
            book.Upsert(copy);

            Assert.IsFalse(string.IsNullOrEmpty(syncId));
            Assert.IsTrue(book.TryGet(id, out ScheduleEntry stored));
            Assert.AreEqual(syncId, stored.SyncId);
        }

        [Test]
        public void Upsert_CopiedEntry_GetsNewSyncId()
        {
            ScheduleBook book = new ScheduleBook(new FakeClock(BaseTime));
            ScheduleEntry original = Schedule("원본");
            book.Upsert(original);

            ScheduleEntry copy = book.GetAll()[0].Clone();
            copy.Id = 0;
            book.Upsert(copy);

            Assert.AreEqual(2, book.GetAll().Count);
            Assert.AreNotEqual(book.GetAll()[0].SyncId, book.GetAll()[1].SyncId);
        }

        [Test]
        public void Load_FillsMissingSyncIds()
        {
            ScheduleSaveData data = new ScheduleSaveData();
            data.Entries.Add(new ScheduleEntry { Id = 1, Title = "old" });
            data.Deleted = null;

            ScheduleBook book = new ScheduleBook(new FakeClock(BaseTime), data);

            Assert.IsFalse(string.IsNullOrEmpty(book.GetAll()[0].SyncId));
            Assert.IsNotNull(book.SaveData.Deleted);
        }

        [Test]
        public void Remove_RecordsTombstone()
        {
            FakeClock clock = new FakeClock(BaseTime);
            ScheduleBook book = new ScheduleBook(clock);
            ScheduleEntry entry = Schedule("x");
            long id = book.Upsert(entry);
            clock.Now = BaseTime.AddMinutes(5);

            book.Remove(id);

            Assert.AreEqual(1, book.SaveData.Deleted.Count);
            Assert.AreEqual(entry.SyncId, book.SaveData.Deleted[0].SyncId);
            Assert.AreEqual(BaseTime.AddMinutes(5).Ticks, book.SaveData.Deleted[0].DeletedTicks);
        }

        [Test]
        public void Load_PrunesTombstonesOlderThanLifetime()
        {
            ScheduleSaveData data = new ScheduleSaveData();
            data.Deleted.Add(new SyncTombstone("old", BaseTime.AddDays(-91).Ticks));
            data.Deleted.Add(new SyncTombstone("recent", BaseTime.AddDays(-10).Ticks));

            ScheduleBook book = new ScheduleBook(new FakeClock(BaseTime), data);

            Assert.AreEqual(1, book.SaveData.Deleted.Count);
            Assert.AreEqual("recent", book.SaveData.Deleted[0].SyncId);
        }

        [Test]
        public void TwoDevices_NewItemsAppearOnBoth_WithOwnLocalIds()
        {
            FakeClock clock = new FakeClock(BaseTime);
            ScheduleBook pc = new ScheduleBook(clock);
            ScheduleBook phone = new ScheduleBook(clock);
            pc.Upsert(Schedule("PC 일정"));
            phone.Upsert(Schedule("폰 일정 1"));
            phone.Upsert(Schedule("폰 일정 2"));

            SyncBoth(pc, phone, clock.Now);

            Assert.AreEqual(3, pc.GetAll().Count);
            Assert.AreEqual(3, phone.GetAll().Count);
            HashSet<long> pcIds = new HashSet<long>();
            for (int i = 0; i < pc.GetAll().Count; i++)
            {
                Assert.IsTrue(pcIds.Add(pc.GetAll()[i].Id), "로컬 Id 가 겹치면 안 된다");
            }
        }

        [Test]
        public void TwoDevices_EditOnPhone_ReachesPc_WithoutBumpingTicks()
        {
            FakeClock clock = new FakeClock(BaseTime);
            ScheduleBook pc = new ScheduleBook(clock);
            ScheduleBook phone = new ScheduleBook(clock);
            ScheduleEntry entry = Schedule("원래");
            pc.Upsert(entry);
            SyncBoth(pc, phone, clock.Now);

            clock.Now = BaseTime.AddMinutes(10);
            ScheduleEntry onPhone = phone.GetAll()[0].Clone();
            onPhone.Title = "폰에서 고침";
            phone.Upsert(onPhone);
            long phoneTicks = phone.GetAll()[0].UpdatedTicks;
            SyncBoth(pc, phone, clock.Now);

            Assert.AreEqual("폰에서 고침", pc.GetAll()[0].Title);
            Assert.AreEqual(phoneTicks, pc.GetAll()[0].UpdatedTicks);
            Assert.AreEqual(entry.Id, pc.GetAll()[0].Id);
        }

        [Test]
        public void TwoDevices_DeleteOnPhone_RemovesOnPc_AndQueuesGoogleDelete()
        {
            FakeClock clock = new FakeClock(BaseTime);
            ScheduleBook pc = new ScheduleBook(clock);
            ScheduleBook phone = new ScheduleBook(clock);
            ScheduleEntry entry = Schedule("구글에 올린 일정");
            long id = pc.Upsert(entry);
            pc.MarkGooglePushed(id, "google-1", pc.GetAll()[0].UpdatedTicks);
            SyncBoth(pc, phone, clock.Now);

            clock.Now = BaseTime.AddMinutes(10);
            phone.Remove(phone.GetAll()[0].Id);
            SyncBoth(pc, phone, clock.Now);

            Assert.AreEqual(0, pc.GetAll().Count);
            Assert.IsTrue(new List<string>(pc.PendingGoogleDeleteIds).Contains("google-1"));
            Assert.AreEqual(1, pc.SaveData.Deleted.Count);
        }

        [Test]
        public void ApplySync_KeepsLocalGoogleInfo_WhenIncomingHasNone()
        {
            FakeClock clock = new FakeClock(BaseTime);
            ScheduleBook pc = new ScheduleBook(clock);
            ScheduleEntry entry = Schedule("x");
            long id = pc.Upsert(entry);
            pc.MarkGooglePushed(id, "google-1", pc.GetAll()[0].UpdatedTicks);

            ScheduleEntry incoming = pc.GetAll()[0].Clone();
            incoming.GoogleEventId = null;
            incoming.GoogleSyncedTicks = 0;
            incoming.Title = "고침";
            incoming.UpdatedTicks += 100;
            pc.ApplySync(new[] { incoming }, Array.Empty<SyncTombstone>());

            Assert.AreEqual("고침", pc.GetAll()[0].Title);
            Assert.AreEqual("google-1", pc.GetAll()[0].GoogleEventId);
        }

        [Test]
        public void ApplySync_NoChange_DoesNotRaiseChanged()
        {
            FakeClock clock = new FakeClock(BaseTime);
            ScheduleBook pc = new ScheduleBook(clock);
            pc.Upsert(Schedule("x"));
            int changed = 0;
            pc.Changed += () => changed++;

            pc.ApplySync(new List<ScheduleEntry>(pc.GetAll()), new List<SyncTombstone>());

            Assert.AreEqual(0, changed);
        }

        [Test]
        public void Todo_RemoveDone_RecordsTombstones_AndSyncKeepsDoneTicks()
        {
            FakeClock clock = new FakeClock(BaseTime);
            TodoBook pc = new TodoBook(clock);
            TodoBook phone = new TodoBook(clock);
            TodoEntry done = new TodoEntry { Text = "끝낸 일", IsDone = true };
            pc.Upsert(done);

            SyncMergeResult<TodoEntry> result = SyncMerge.Merge(new[] { new SyncSet<TodoEntry>("pc", pc.SaveData.Entries, pc.SaveData.Deleted), new SyncSet<TodoEntry>("phone", phone.SaveData.Entries, phone.SaveData.Deleted) }, e => e.SyncId, e => e.UpdatedTicks, 0);
            phone.ApplySync(result.Items, result.Deleted);
            Assert.AreEqual(BaseTime.Ticks, phone.GetAll()[0].DoneTicks);

            clock.Now = BaseTime.AddMinutes(1);
            pc.RemoveDone();
            Assert.AreEqual(1, pc.SaveData.Deleted.Count);
            Assert.AreEqual(done.SyncId, pc.SaveData.Deleted[0].SyncId);
        }

        [Test]
        public void Memo_Upsert_AssignsSyncId_AndRemoveRecordsTombstone()
        {
            MemoBook book = new MemoBook(new FakeClock(BaseTime));
            MemoEntry memo = new MemoEntry { Text = "메모 #업무" };
            long id = book.Upsert(memo);

            Assert.IsFalse(string.IsNullOrEmpty(memo.SyncId));
            book.Remove(id);
            Assert.AreEqual(memo.SyncId, book.SaveData.Deleted[0].SyncId);
        }

        [Test]
        public void SyncDocument_Create_DeepCopies()
        {
            ScheduleBook book = new ScheduleBook(new FakeClock(BaseTime));
            book.Upsert(Schedule("x"));

            SyncDocument document = SyncDocument.Create("pc", BaseTime, book.SaveData, null, null);
            document.Schedules[0].Title = "바꿈";

            Assert.AreEqual("x", book.GetAll()[0].Title);
            Assert.IsTrue(document.IsSupported);
            Assert.AreEqual(1, document.Version);
        }

        #endregion
    }
}
