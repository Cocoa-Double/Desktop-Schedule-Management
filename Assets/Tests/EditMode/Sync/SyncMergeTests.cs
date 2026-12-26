using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Sync;
using DesktopSchedule.Core.Todo;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Sync
{
    public class SyncMergeTests
    {
        #region Private Helpers

        private static TodoEntry Todo(string syncId, string text, long updated)
        {
            return new TodoEntry { SyncId = syncId, Text = text, UpdatedTicks = updated };
        }

        private static SyncSet<TodoEntry> Set(string device, IReadOnlyList<TodoEntry> items, params SyncTombstone[] deleted)
        {
            return new SyncSet<TodoEntry>(device, items, deleted);
        }

        private static SyncMergeResult<TodoEntry> Merge(long pruneBefore, params SyncSet<TodoEntry>[] sets)
        {
            return SyncMerge.Merge(sets, e => e.SyncId, e => e.UpdatedTicks, pruneBefore);
        }

        #endregion

        #region Tests

        [Test]
        public void Merge_UnionOfDifferentItems()
        {
            SyncMergeResult<TodoEntry> result = Merge(0, Set("pc", new[] { Todo("a", "PC", 10) }), Set("phone", new[] { Todo("b", "Phone", 20) }));

            Assert.AreEqual(2, result.Items.Count);
            Assert.AreEqual("a", result.Items[0].SyncId);
            Assert.AreEqual("b", result.Items[1].SyncId);
            Assert.AreEqual(0, result.Deleted.Count);
        }

        [Test]
        public void Merge_LaterEditWins()
        {
            SyncMergeResult<TodoEntry> result = Merge(0, Set("pc", new[] { Todo("a", "old", 10) }), Set("phone", new[] { Todo("a", "new", 20) }));

            Assert.AreEqual(1, result.Items.Count);
            Assert.AreEqual("new", result.Items[0].Text);
        }

        [Test]
        public void Merge_SameTicks_DeviceOrderDecides_InAnyOrder()
        {
            SyncMergeResult<TodoEntry> first = Merge(0, Set("aaa", new[] { Todo("a", "from aaa", 10) }), Set("zzz", new[] { Todo("a", "from zzz", 10) }));
            SyncMergeResult<TodoEntry> second = Merge(0, Set("zzz", new[] { Todo("a", "from zzz", 10) }), Set("aaa", new[] { Todo("a", "from aaa", 10) }));

            Assert.AreEqual("from zzz", first.Items[0].Text);
            Assert.AreEqual("from zzz", second.Items[0].Text);
        }

        [Test]
        public void Merge_TombstoneAfterEdit_Deletes()
        {
            SyncMergeResult<TodoEntry> result = Merge(0, Set("pc", new[] { Todo("a", "kept on pc", 10) }), Set("phone", Array.Empty<TodoEntry>(), new SyncTombstone("a", 15)));

            Assert.AreEqual(0, result.Items.Count);
            Assert.AreEqual(1, result.Deleted.Count);
            Assert.AreEqual(15, result.Deleted[0].DeletedTicks);
        }

        [Test]
        public void Merge_TombstoneAtSameTicks_Deletes()
        {
            SyncMergeResult<TodoEntry> result = Merge(0, Set("pc", new[] { Todo("a", "x", 15) }), Set("phone", Array.Empty<TodoEntry>(), new SyncTombstone("a", 15)));

            Assert.AreEqual(0, result.Items.Count);
        }

        [Test]
        public void Merge_EditAfterTombstone_Revives()
        {
            SyncMergeResult<TodoEntry> result = Merge(0, Set("pc", new[] { Todo("a", "edited later", 30) }), Set("phone", Array.Empty<TodoEntry>(), new SyncTombstone("a", 15)));

            Assert.AreEqual(1, result.Items.Count);
            Assert.AreEqual(0, result.Deleted.Count);
        }

        [Test]
        public void Merge_KeepsLatestTombstoneOnly()
        {
            SyncMergeResult<TodoEntry> result = Merge(0, Set("pc", Array.Empty<TodoEntry>(), new SyncTombstone("a", 10)), Set("phone", Array.Empty<TodoEntry>(), new SyncTombstone("a", 25)));

            Assert.AreEqual(1, result.Deleted.Count);
            Assert.AreEqual(25, result.Deleted[0].DeletedTicks);
        }

        [Test]
        public void Merge_PrunesOldTombstones_StillDeletesItem()
        {
            SyncMergeResult<TodoEntry> result = Merge(100, Set("pc", new[] { Todo("a", "x", 10) }, new SyncTombstone("a", 50)));

            Assert.AreEqual(0, result.Items.Count);
            Assert.AreEqual(0, result.Deleted.Count);
        }

        [Test]
        public void Merge_SkipsItemsWithoutSyncId()
        {
            SyncMergeResult<TodoEntry> result = Merge(0, Set("pc", new[] { Todo(null, "x", 10), Todo("", "y", 10), null }));

            Assert.AreEqual(0, result.Items.Count);
        }

        [Test]
        public void SyncIds_AddTombstone_KeepsLatest()
        {
            List<SyncTombstone> list = new List<SyncTombstone>();
            SyncIds.AddTombstone(list, "a", 20);
            SyncIds.AddTombstone(list, "a", 10);
            SyncIds.AddTombstone(list, null, 30);

            Assert.AreEqual(1, list.Count);
            Assert.AreEqual(20, list[0].DeletedTicks);
        }

        [Test]
        public void SyncIds_NewItemId_IsUnique32Chars()
        {
            string a = SyncIds.NewItemId();
            string b = SyncIds.NewItemId();

            Assert.AreEqual(32, a.Length);
            Assert.AreNotEqual(a, b);
        }

        #endregion
    }
}
