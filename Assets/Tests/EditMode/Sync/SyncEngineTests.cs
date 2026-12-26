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
    public class SyncEngineTests
    {
        #region Private Helpers

        private static readonly DateTime BaseTime = new DateTime(2026, 12, 26, 9, 0, 0);

        private sealed class Device
        {
            public readonly string Id;
            public readonly FakeClock Clock;
            public readonly ScheduleBook Schedules;
            public readonly TodoBook Todos;
            public readonly MemoBook Memos;

            public Device(string id, DateTime now)
            {
                Id = id;
                Clock = new FakeClock(now);
                Schedules = new ScheduleBook(Clock);
                Todos = new TodoBook(Clock);
                Memos = new MemoBook(Clock);
            }

            public SyncDocument Document()
            {
                return SyncDocument.Create(Id, Clock.Now, Schedules.SaveData, Todos.SaveData, Memos.SaveData);
            }

            public void Apply(SyncOutcome outcome)
            {
                Schedules.ApplySync(outcome.Schedules.Items, outcome.Schedules.Deleted);
                Todos.ApplySync(outcome.Todos.Items, outcome.Todos.Deleted);
                Memos.ApplySync(outcome.Memos.Items, outcome.Memos.Deleted);
            }

            //== 다른 기기 파일들을 받아 합치고 반영한다(동기화 한 번)
            public int Sync(params SyncDocument[] others)
            {
                SyncOutcome outcome = SyncEngine.Merge(Document(), others, SyncEngine.PruneBefore(Clock.Now), out int skipped);
                Apply(outcome);
                return skipped;
            }
        }

        private static ScheduleEntry Schedule(string title)
        {
            return new ScheduleEntry { Title = title, StartAt = BaseTime.AddHours(1), EndAt = BaseTime.AddHours(2) };
        }

        #endregion

        #region Tests

        [Test]
        public void Merge_BringsAllKindsFromOtherDevice()
        {
            Device pc = new Device("pc", BaseTime);
            Device phone = new Device("phone", BaseTime);
            phone.Schedules.Upsert(Schedule("회의"));
            phone.Todos.Upsert(new TodoEntry { Text = "장보기" });
            phone.Memos.Upsert(new MemoEntry { Text = "메모" });

            pc.Sync(phone.Document());

            Assert.AreEqual(1, pc.Schedules.GetAll().Count);
            Assert.AreEqual("회의", pc.Schedules.GetAll()[0].Title);
            Assert.AreEqual(1, pc.Todos.GetAll().Count);
            Assert.AreEqual(1, pc.Memos.GetAll().Count);
        }

        [Test]
        public void Merge_DeletionOnOtherDevice_RemovesLocally()
        {
            Device pc = new Device("pc", BaseTime);
            Device phone = new Device("phone", BaseTime);
            long id = pc.Schedules.Upsert(Schedule("회의"));
            phone.Sync(pc.Document());
            Assert.AreEqual(1, phone.Schedules.GetAll().Count);

            phone.Clock.Now = BaseTime.AddMinutes(5);
            phone.Schedules.Remove(phone.Schedules.GetAll()[0].Id);
            pc.Clock.Now = BaseTime.AddMinutes(6);
            pc.Sync(phone.Document());

            Assert.IsFalse(pc.Schedules.TryGet(id, out _));
            Assert.AreEqual(1, pc.Schedules.SaveData.Deleted.Count);
        }

        [Test]
        public void Merge_SkipsUnsupportedAndSameDeviceFiles()
        {
            Device pc = new Device("pc", BaseTime);
            SyncDocument future = new SyncDocument { Version = SyncDocument.CurrentVersion + 1, DeviceId = "phone" };
            future.Schedules.Add(new ScheduleEntry { SyncId = "x", Title = "미래", UpdatedTicks = BaseTime.Ticks });
            SyncDocument copied = pc.Document();
            copied.Schedules.Add(new ScheduleEntry { SyncId = "y", Title = "복사본", UpdatedTicks = BaseTime.Ticks });
            SyncDocument noId = new SyncDocument { DeviceId = "" };

            int skipped = pc.Sync(future, copied, noId, null);

            Assert.AreEqual(3, skipped);
            Assert.AreEqual(0, pc.Schedules.GetAll().Count);
        }

        [Test]
        public void Merge_ThreeDevices_NewestEditWins()
        {
            Device pc = new Device("pc", BaseTime);
            Device phone = new Device("phone", BaseTime);
            Device laptop = new Device("laptop", BaseTime);
            pc.Todos.Upsert(new TodoEntry { Text = "처음" });
            phone.Sync(pc.Document());
            laptop.Sync(pc.Document());

            phone.Clock.Now = BaseTime.AddMinutes(1);
            TodoEntry onPhone = phone.Todos.GetAll()[0].Clone();
            onPhone.Text = "폰에서";
            phone.Todos.Upsert(onPhone);

            laptop.Clock.Now = BaseTime.AddMinutes(2);
            TodoEntry onLaptop = laptop.Todos.GetAll()[0].Clone();
            onLaptop.Text = "노트북에서";
            laptop.Todos.Upsert(onLaptop);

            pc.Clock.Now = BaseTime.AddMinutes(3);
            pc.Sync(phone.Document(), laptop.Document());

            Assert.AreEqual(1, pc.Todos.GetAll().Count);
            Assert.AreEqual("노트북에서", pc.Todos.GetAll()[0].Text);
        }

        [Test]
        public void Merge_DoesNotChangeLocalIdsOrTicks()
        {
            Device pc = new Device("pc", BaseTime);
            Device phone = new Device("phone", BaseTime);
            long localId = pc.Memos.Upsert(new MemoEntry { Text = "내 메모" });
            long ticks = pc.Memos.GetAll()[0].UpdatedTicks;
            phone.Memos.Upsert(new MemoEntry { Text = "폰 메모" });

            pc.Clock.Now = BaseTime.AddHours(1);
            pc.Sync(phone.Document());

            Assert.IsTrue(pc.Memos.TryGet(localId, out MemoEntry mine));
            Assert.AreEqual(ticks, mine.UpdatedTicks);
            Assert.AreEqual(2, pc.Memos.GetAll().Count);
        }

        [Test]
        public void PruneBefore_Is90DaysAgo()
        {
            Assert.AreEqual(BaseTime.AddDays(-90).Ticks, SyncEngine.PruneBefore(BaseTime));
        }

        #endregion
    }
}
