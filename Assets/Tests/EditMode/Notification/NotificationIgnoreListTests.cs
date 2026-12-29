using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Notification;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Notification
{
    public class NotificationIgnoreListTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 12, 29, 10, 0, 0);

        private static NotificationItem Item(long id, NotificationApp app, string title)
        {
            return new NotificationItem(id, "src", app, title, "body", T0.AddSeconds(id));
        }

        [Test]
        public void Add_IgnoresSameAppAndTitle_CaseAndSpaceInsensitive()
        {
            NotificationIgnoreList list = new NotificationIgnoreList();
            Assert.IsTrue(list.Add(Item(1, NotificationApp.KakaoTalk, "홍길동")));
            Assert.IsTrue(list.IsIgnored(Item(2, NotificationApp.KakaoTalk, "  홍길동 ")));
            Assert.IsFalse(list.IsIgnored(Item(3, NotificationApp.Slack, "홍길동")), "다른 앱의 같은 제목은 무시하지 않는다");
            Assert.IsFalse(list.IsIgnored(Item(4, NotificationApp.KakaoTalk, "김철수")));
        }

        [Test]
        public void Add_SameRuleTwice_AddsOnce()
        {
            NotificationIgnoreList list = new NotificationIgnoreList();
            int changed = 0;
            list.Changed += () => changed++;
            list.Add(Item(1, NotificationApp.Slack, "#general"));
            Assert.IsFalse(list.Add(Item(2, NotificationApp.Slack, "#GENERAL")));
            Assert.AreEqual(1, list.Count);
            Assert.AreEqual(1, changed);
        }

        [Test]
        public void Untitled_CannotBeIgnored()
        {
            NotificationIgnoreList list = new NotificationIgnoreList();
            NotificationItem signal = Item(-1, NotificationApp.KakaoTalk, string.Empty);
            Assert.IsFalse(NotificationIgnoreList.CanIgnore(signal));
            Assert.IsFalse(list.Add(signal));
            Assert.IsFalse(list.IsIgnored(signal));
        }

        [Test]
        public void EtcAndDefault_ShareKey()
        {
            NotificationIgnoreList list = new NotificationIgnoreList();
            list.Add(Item(1, NotificationApp.Etc, "Windows Update"));
            Assert.IsTrue(list.IsIgnored(Item(2, NotificationApp.Default, "Windows Update")));
        }

        [Test]
        public void Remove_And_Clear()
        {
            NotificationIgnoreList list = new NotificationIgnoreList();
            list.Add(Item(1, NotificationApp.Claude, "작업 끝남"));
            list.Add(Item(2, NotificationApp.Slack, "봇"));
            Assert.IsTrue(list.Remove(Item(3, NotificationApp.Claude, "작업 끝남")));
            Assert.IsFalse(list.IsIgnored(Item(4, NotificationApp.Claude, "작업 끝남")));
            list.Clear();
            Assert.AreEqual(0, list.Count);
        }

        [Test]
        public void LoadAndCapture_RoundTrip_SkipsBlankAndDuplicate()
        {
            List<NotificationIgnoreRule> saved = new List<NotificationIgnoreRule>
            {
                new NotificationIgnoreRule { App = "kakaotalk", Title = "단톡방" },
                new NotificationIgnoreRule { App = "kakaotalk", Title = " 단톡방" },
                new NotificationIgnoreRule { App = "", Title = "x" },
                new NotificationIgnoreRule { App = "slack", Title = " " },
                null,
            };

            NotificationIgnoreList list = new NotificationIgnoreList();
            int changed = 0;
            list.Changed += () => changed++;
            list.Load(saved);
            Assert.AreEqual(1, list.Count);
            Assert.AreEqual(0, changed, "불러오기는 저장을 부르지 않는다");
            Assert.IsTrue(list.IsIgnored(Item(1, NotificationApp.KakaoTalk, "단톡방")));

            List<NotificationIgnoreRule> captured = list.Capture();
            Assert.AreEqual(1, captured.Count);
            Assert.AreEqual("kakaotalk", captured[0].App);
            Assert.AreEqual("단톡방", captured[0].Title);
        }
    }
}
