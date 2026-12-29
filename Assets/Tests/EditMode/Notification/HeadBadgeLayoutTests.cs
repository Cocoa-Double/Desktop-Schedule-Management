using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Notification;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Notification
{
    public class HeadBadgeLayoutTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 12, 29, 10, 0, 0);

        private static NotificationItem Item(long id, NotificationApp app, bool isRead = false)
        {
            NotificationItem item = new NotificationItem(id, "src", app, "t", "b", T0.AddSeconds(id));
            if (isRead)
            {
                item.MarkRead();
            }

            return item;
        }

        [Test]
        public void Collect_CountsUnreadPerApp_InListOrder_EtcLast()
        {
            List<NotificationItem> items = new List<NotificationItem>
            {
                Item(1, NotificationApp.Etc),
                Item(2, NotificationApp.KakaoTalk),
                Item(3, NotificationApp.KakaoTalk),
                Item(4, NotificationApp.Slack, true),
                Item(5, NotificationApp.Default),
                Item(6, NotificationApp.Slack),
                Item(7, NotificationApp.Claude),
            };

            List<HeadBadge> badges = new List<HeadBadge>();
            HeadBadgeLayout.Collect(items, badges);
            Assert.AreEqual(4, badges.Count);
            Assert.AreEqual(NotificationApp.Slack, badges[0].App);
            Assert.AreEqual(1, badges[0].Count, "읽은 알림은 세지 않는다");
            Assert.AreEqual(NotificationApp.KakaoTalk, badges[1].App);
            Assert.AreEqual(2, badges[1].Count);
            Assert.AreEqual(NotificationApp.Claude, badges[2].App);
            Assert.AreEqual(NotificationApp.Etc, badges[3].App);
            Assert.AreEqual(2, badges[3].Count, "기타·미분류는 하나로 묶는다");
        }

        [Test]
        public void Collect_TooMany_MergesRestIntoMore()
        {
            NotificationApp[] apps = { NotificationApp.Slack, NotificationApp.KakaoTalk, NotificationApp.Teams, NotificationApp.Discord, NotificationApp.Telegram, NotificationApp.Line, NotificationApp.Line };
            List<NotificationItem> items = new List<NotificationItem>();
            for (int i = 0; i < apps.Length; i++)
            {
                items.Add(Item(i + 1, apps[i]));
            }

            List<HeadBadge> badges = new List<HeadBadge>();
            HeadBadgeLayout.Collect(items, badges, 5);
            Assert.AreEqual(5, badges.Count);
            Assert.IsTrue(badges[4].IsMore);
            Assert.AreEqual(2, badges[4].HiddenApps, "텔레그램·라인");
            Assert.AreEqual(3, badges[4].Count);
        }

        [Test]
        public void Collect_NothingUnread_Empty()
        {
            List<HeadBadge> badges = new List<HeadBadge> { new HeadBadge(NotificationApp.Slack, 1, false, 0) };
            HeadBadgeLayout.Collect(new List<NotificationItem> { Item(1, NotificationApp.Slack, true) }, badges);
            Assert.AreEqual(0, badges.Count);
        }

        [Test]
        public void Place_One_IsCenterTop()
        {
            HeadBadgeLayout.Place(0, 1, 100f, 26f, out float x, out float drop);
            Assert.AreEqual(0f, x, 1e-4f);
            Assert.AreEqual(0f, drop, 1e-4f);
        }

        [Test]
        public void Place_Two_IsSymmetricAroundCenter()
        {
            HeadBadgeLayout.Place(0, 2, 100f, 26f, out float leftX, out float leftDrop);
            HeadBadgeLayout.Place(1, 2, 100f, 26f, out float rightX, out float rightDrop);
            Assert.Less(leftX, 0f);
            Assert.AreEqual(-leftX, rightX, 1e-4f);
            Assert.AreEqual(leftDrop, rightDrop, 1e-4f);
            Assert.Greater(leftDrop, 0f, "가운데에서 벗어나면 호를 따라 내려온다");
        }

        [Test]
        public void Place_Three_CenterIsHighest_OuterDropMore()
        {
            HeadBadgeLayout.Place(1, 3, 100f, 26f, out float centerX, out float centerDrop);
            HeadBadgeLayout.Place(0, 3, 100f, 26f, out _, out float outerDrop);
            HeadBadgeLayout.Place(0, 5, 100f, 26f, out _, out float farDrop);
            Assert.AreEqual(0f, centerX, 1e-4f);
            Assert.AreEqual(0f, centerDrop, 1e-4f);
            Assert.Greater(farDrop, outerDrop);
        }

        [TestCase(5, "5")]
        [TestCase(99, "99")]
        [TestCase(100, "99+")]
        public void CountText_CapsAt99(int count, string expected)
        {
            Assert.AreEqual(expected, HeadBadgeLayout.CountText(count));
        }
    }
}
