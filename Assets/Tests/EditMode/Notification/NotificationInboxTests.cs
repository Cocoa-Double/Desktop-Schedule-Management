using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Notification;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Notification
{
    public class NotificationInboxTests
    {
        #region Constants

        private static readonly DateTime BaseTime = new DateTime(2026, 11, 30, 9, 0, 0);

        #endregion

        #region Private Helpers

        private static NotificationItem Create(long id, NotificationApp app = NotificationApp.Slack, int minuteOffset = 0)
        {
            return new NotificationItem(id, "app", app, "title" + id, "body", BaseTime.AddMinutes(minuteOffset));
        }

        #endregion

        #region Add

        [Test]
        public void Add_SameId_IgnoredAndEventNotRaised()
        {
            NotificationInbox inbox = new NotificationInbox();
            int addedEventCount = 0;
            inbox.NotificationAdded += _ => addedEventCount++;

            Assert.IsTrue(inbox.Add(Create(1)));
            Assert.IsFalse(inbox.Add(Create(1)));

            Assert.AreEqual(1, inbox.Count);
            Assert.AreEqual(1, addedEventCount);
        }

        [Test]
        public void Add_OutOfOrder_SortedNewestFirst()
        {
            NotificationInbox inbox = new NotificationInbox();

            inbox.Add(Create(1, minuteOffset: 10));
            inbox.Add(Create(2, minuteOffset: 30));
            inbox.Add(Create(3, minuteOffset: 20));

            Assert.AreEqual(2, inbox.Items[0].Id);
            Assert.AreEqual(3, inbox.Items[1].Id);
            Assert.AreEqual(1, inbox.Items[2].Id);
        }

        [Test]
        public void Add_SameTime_HigherIdFirst()
        {
            NotificationInbox inbox = new NotificationInbox();

            inbox.Add(Create(5));
            inbox.Add(Create(7));
            inbox.Add(Create(6));

            Assert.AreEqual(7, inbox.Items[0].Id);
            Assert.AreEqual(6, inbox.Items[1].Id);
            Assert.AreEqual(5, inbox.Items[2].Id);
        }

        [Test]
        public void LastId_TracksMaxId()
        {
            NotificationInbox inbox = new NotificationInbox();

            inbox.Add(Create(10));
            inbox.Add(Create(3));

            Assert.AreEqual(10, inbox.LastId);
        }

        #endregion

        #region Pull

        [Test]
        public void Pull_RequestsSinceLastId_AndSkipsAlreadyReceived()
        {
            NotificationInbox inbox = new NotificationInbox();
            FakeNotificationSource source = new FakeNotificationSource();
            source.Push(Create(1));
            source.Push(Create(2));

            Assert.AreEqual(2, inbox.Pull(source));
            Assert.AreEqual(0, source.LastRequestedSinceId);

            source.Push(Create(3));

            Assert.AreEqual(1, inbox.Pull(source));
            Assert.AreEqual(2, source.LastRequestedSinceId);
            Assert.AreEqual(3, inbox.Count);
        }

        [Test]
        public void Pull_UnavailableSource_ReturnsZero()
        {
            NotificationInbox inbox = new NotificationInbox();
            FakeNotificationSource source = new FakeNotificationSource { IsAvailable = false };
            source.Push(Create(1));

            Assert.AreEqual(0, inbox.Pull(source));
            Assert.AreEqual(0, inbox.Count);
        }

        #endregion

        #region Unread

        [Test]
        public void GetUnreadCount_ByApp()
        {
            NotificationInbox inbox = new NotificationInbox();
            inbox.Add(Create(1, NotificationApp.Slack));
            inbox.Add(Create(2, NotificationApp.Slack));
            inbox.Add(Create(3, NotificationApp.KakaoTalk));

            inbox.MarkRead(1);

            Assert.AreEqual(1, inbox.GetUnreadCount(NotificationApp.Slack));
            Assert.AreEqual(1, inbox.GetUnreadCount(NotificationApp.KakaoTalk));
            Assert.AreEqual(2, inbox.GetUnreadCount());
        }

        [Test]
        public void MarkRead_AlreadyRead_ReturnsFalseAndEventOnce()
        {
            NotificationInbox inbox = new NotificationInbox();
            int readEventCount = 0;
            inbox.NotificationRead += _ => readEventCount++;
            inbox.Add(Create(1));

            Assert.IsTrue(inbox.MarkRead(1));
            Assert.IsFalse(inbox.MarkRead(1));
            Assert.IsFalse(inbox.MarkRead(999));
            Assert.AreEqual(1, readEventCount);
        }

        [Test]
        public void MarkAllRead_OnlyTargetApp()
        {
            NotificationInbox inbox = new NotificationInbox();
            inbox.Add(Create(1, NotificationApp.Slack));
            inbox.Add(Create(2, NotificationApp.KakaoTalk));

            Assert.AreEqual(1, inbox.MarkAllRead(NotificationApp.Slack));
            Assert.AreEqual(0, inbox.GetUnreadCount(NotificationApp.Slack));
            Assert.AreEqual(1, inbox.GetUnreadCount(NotificationApp.KakaoTalk));
        }

        [Test]
        public void GetItems_UnreadOnlyFilter()
        {
            NotificationInbox inbox = new NotificationInbox();
            inbox.Add(Create(1, NotificationApp.Slack, 0));
            inbox.Add(Create(2, NotificationApp.Slack, 1));
            inbox.Add(Create(3, NotificationApp.KakaoTalk, 2));
            inbox.MarkRead(2);

            List<NotificationItem> results = new List<NotificationItem>();

            Assert.AreEqual(1, inbox.GetItems(NotificationApp.Slack, results, unreadOnly: true));
            Assert.AreEqual(1, results[0].Id);
        }

        #endregion

        #region Capacity

        [Test]
        public void Capacity_RemovesOldestReadFirst()
        {
            NotificationInbox inbox = new NotificationInbox(3);
            List<long> removedIds = new List<long>();
            inbox.NotificationRemoved += item => removedIds.Add(item.Id);

            inbox.Add(Create(1, minuteOffset: 0));
            inbox.Add(Create(2, minuteOffset: 1));
            inbox.Add(Create(3, minuteOffset: 2));
            inbox.MarkRead(2);

            inbox.Add(Create(4, minuteOffset: 3));

            Assert.AreEqual(3, inbox.Count);
            CollectionAssert.AreEqual(new long[] { 2 }, removedIds);
            Assert.IsTrue(inbox.TryGet(1, out _));
        }

        [Test]
        public void Capacity_NoRead_RemovesOldest()
        {
            NotificationInbox inbox = new NotificationInbox(2);

            inbox.Add(Create(1, minuteOffset: 0));
            inbox.Add(Create(2, minuteOffset: 1));
            inbox.Add(Create(3, minuteOffset: 2));

            Assert.AreEqual(2, inbox.Count);
            Assert.IsFalse(inbox.TryGet(1, out _));
        }

        [Test]
        public void Clear_KeepsLastId()
        {
            NotificationInbox inbox = new NotificationInbox();
            inbox.Add(Create(5));

            inbox.Clear();

            Assert.AreEqual(0, inbox.Count);
            Assert.AreEqual(5, inbox.LastId);
        }

        #endregion

        #region SyncRead

        [Test]
        public void SyncRead_DismissedOnPlatform_MarkedRead()
        {
            FakeNotificationSource source = new FakeNotificationSource();
            source.Push(Create(1));
            source.Push(Create(2));
            source.Push(Create(3));
            NotificationInbox inbox = new NotificationInbox();
            inbox.Pull(source);
            List<long> readIds = new List<long>();
            inbox.NotificationRead += item => readIds.Add(item.Id);

            source.Dismiss(2);

            Assert.AreEqual(1, inbox.SyncRead(source));
            CollectionAssert.AreEqual(new long[] { 2 }, readIds);
            Assert.AreEqual(2, inbox.GetUnreadCount());
        }

        [Test]
        public void SyncRead_SourceCannotTell_ChangesNothing()
        {
            FakeNotificationSource source = new FakeNotificationSource();
            source.Push(Create(1));
            NotificationInbox inbox = new NotificationInbox();
            inbox.Pull(source);

            source.Dismiss(1);
            source.CanCollectActive = false;

            Assert.AreEqual(0, inbox.SyncRead(source));
            Assert.AreEqual(1, inbox.GetUnreadCount());
        }

        [Test]
        public void SyncRead_AlreadyRead_NotReported()
        {
            FakeNotificationSource source = new FakeNotificationSource();
            source.Push(Create(1));
            source.Push(Create(2));
            NotificationInbox inbox = new NotificationInbox();
            inbox.Pull(source);
            inbox.MarkRead(1);
            int readEvents = 0;
            inbox.NotificationRead += _ => readEvents++;

            source.Dismiss(1);
            source.Dismiss(2);

            Assert.AreEqual(1, inbox.SyncRead(source));
            Assert.AreEqual(1, readEvents);
        }

        #endregion
    }
}
