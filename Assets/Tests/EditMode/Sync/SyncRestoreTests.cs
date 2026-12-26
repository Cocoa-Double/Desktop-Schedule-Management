using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Memo;
using DesktopSchedule.Core.Sync;
using DesktopSchedule.Tests.Common;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Sync
{
    public class SyncRestoreTests
    {
        #region Private Helpers

        private static readonly DateTime BaseTime = new DateTime(2026, 12, 26, 9, 0, 0);

        private static MemoEntry Memo(string syncId, string text, long ticks)
        {
            return new MemoEntry { SyncId = syncId, Text = text, UpdatedTicks = ticks };
        }

        private static int Prepare(List<MemoEntry> current, List<MemoEntry> restored, List<SyncTombstone> deleted, long now)
        {
            return SyncRestore.Prepare(current, restored, deleted, e => e.SyncId, (e, id) => e.SyncId = id, e => e.UpdatedTicks, (e, t) => e.UpdatedTicks = t, now);
        }

        #endregion

        #region Tests

        [Test]
        public void Prepare_BumpsTicksToNow_KeepingOrder()
        {
            long now = BaseTime.Ticks;
            List<MemoEntry> restored = new List<MemoEntry>
            {
                Memo("b", "둘째", 200),
                Memo("a", "첫째", 100),
                Memo("c", "셋째", 300)
            };

            Prepare(new List<MemoEntry>(), restored, new List<SyncTombstone>(), now);

            Assert.AreEqual(now - 1, restored[0].UpdatedTicks);
            Assert.AreEqual(now - 2, restored[1].UpdatedTicks);
            Assert.AreEqual(now, restored[2].UpdatedTicks);
        }

        [Test]
        public void Prepare_TombstonesItemsMissingFromBackup()
        {
            long now = BaseTime.Ticks;
            List<MemoEntry> current = new List<MemoEntry> { Memo("a", "있음", 100), Memo("new", "백업 뒤에 쓴 것", 500) };
            List<MemoEntry> restored = new List<MemoEntry> { Memo("a", "옛 내용", 100) };
            List<SyncTombstone> deleted = new List<SyncTombstone>();

            int added = Prepare(current, restored, deleted, now);

            Assert.AreEqual(1, added);
            Assert.AreEqual(1, deleted.Count);
            Assert.AreEqual("new", deleted[0].SyncId);
            Assert.AreEqual(now, deleted[0].DeletedTicks);
        }

        [Test]
        public void Prepare_DropsTombstonesOfRestoredItems_AndFillsMissingIds()
        {
            long now = BaseTime.Ticks;
            List<MemoEntry> restored = new List<MemoEntry> { Memo("a", "되살림", 100), Memo(null, "아이디 없음", 50), Memo("a", "같은 아이디", 60) };
            List<SyncTombstone> deleted = new List<SyncTombstone> { new SyncTombstone("a", 90), new SyncTombstone("z", 80) };

            Prepare(null, restored, deleted, now);

            Assert.AreEqual(1, deleted.Count);
            Assert.AreEqual("z", deleted[0].SyncId);
            Assert.IsFalse(string.IsNullOrEmpty(restored[1].SyncId));
            Assert.AreNotEqual("a", restored[2].SyncId);
        }

        [Test]
        public void Restored_WinsOverNewerEditOnOtherDevice()
        {
            //== 백업 뒤 다른 기기에서 고친 내용(시각 now-1분)보다 되돌린 내용이 이긴다
            long now = BaseTime.Ticks;
            List<MemoEntry> restored = new List<MemoEntry> { Memo("a", "되돌린 내용", BaseTime.AddDays(-3).Ticks) };
            Prepare(new List<MemoEntry> { Memo("a", "지금 내용", BaseTime.AddMinutes(-2).Ticks) }, restored, new List<SyncTombstone>(), now);

            SyncSet<MemoEntry> local = new SyncSet<MemoEntry>("pc", restored, new List<SyncTombstone>());
            SyncSet<MemoEntry> phone = new SyncSet<MemoEntry>("phone", new List<MemoEntry> { Memo("a", "폰에서 고침", BaseTime.AddMinutes(-1).Ticks) }, new List<SyncTombstone>());
            SyncMergeResult<MemoEntry> result = SyncMerge.Merge(new[] { local, phone }, e => e.SyncId, e => e.UpdatedTicks, 0);

            Assert.AreEqual("되돌린 내용", result.Items[0].Text);
        }

        #endregion
    }
}
