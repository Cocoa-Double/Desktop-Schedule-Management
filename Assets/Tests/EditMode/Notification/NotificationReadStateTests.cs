using System;
using DesktopSchedule.Core.Notification;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Notification
{
    public class NotificationReadStateTests
    {
        private static readonly DateTime Base = new DateTime(2026, 12, 19, 1, 0, 0);

        private static NotificationItem Item(long id, int minutes)
        {
            return new NotificationItem(id, "Kakao.KakaoTalk", NotificationApp.KakaoTalk, "t" + id, "b", Base.AddMinutes(minutes));
        }

        [Test]
        public void Restore_MarksSameNotificationRead_AfterRestart()
        {
            NotificationInbox first = new NotificationInbox();
            first.Add(Item(1, 0));
            first.Add(Item(2, 1));
            first.MarkRead(1);
            NotificationReadState saved = first.CaptureRead();

            NotificationInbox second = new NotificationInbox();
            second.RestoreRead(saved);
            second.Add(Item(1, 0));
            second.Add(Item(2, 1));

            Assert.IsTrue(second.TryGet(1, out NotificationItem one) && one.IsRead);
            Assert.IsTrue(second.TryGet(2, out NotificationItem two) && two.IsRead == false);
            Assert.AreEqual(1, second.GetUnreadCount());
        }

        [Test]
        public void Restore_ReusedIdWithOtherTime_StaysUnread()
        {
            NotificationInbox first = new NotificationInbox();
            first.Add(Item(5, 0));
            first.MarkRead(5);
            NotificationReadState saved = first.CaptureRead();

            NotificationInbox second = new NotificationInbox();
            second.RestoreRead(saved);
            second.Add(Item(5, 30));

            Assert.AreEqual(1, second.GetUnreadCount());
        }

        [Test]
        public void Capture_OnlyReadItems()
        {
            NotificationInbox inbox = new NotificationInbox();
            inbox.Add(Item(1, 0));
            inbox.Add(Item(2, 1));
            inbox.Add(Item(3, 2));
            inbox.MarkRead(2);

            NotificationReadState state = inbox.CaptureRead();
            CollectionAssert.AreEqual(new long[] { 2 }, state.Ids);
            CollectionAssert.AreEqual(new long[] { Base.AddMinutes(1).Ticks }, state.ArrivedTicks);
        }

        [Test]
        public void Restore_NullState_DoesNothing()
        {
            NotificationInbox inbox = new NotificationInbox();
            inbox.RestoreRead(null);
            inbox.Add(Item(1, 0));
            Assert.AreEqual(1, inbox.GetUnreadCount());
        }
    }
}
