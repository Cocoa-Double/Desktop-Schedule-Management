using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Notification;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Notification
{
    public class MessengerSignalTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 12, 29, 10, 0, 0);

        [Test]
        public void Flash_FromKakaoTalk_Matches()
        {
            Assert.IsTrue(MessengerSignalRules.TryMatch(MessengerSignalRules.Default, "kakaotalk.EXE", MessengerSignalKind.Flash, "EVA_Window", 0, 0, false, out NotificationApp app));
            Assert.AreEqual(NotificationApp.KakaoTalk, app);
        }

        [Test]
        public void Flash_FromUnknownProcess_DoesNotMatch()
        {
            Assert.IsFalse(MessengerSignalRules.TryMatch(MessengerSignalRules.Default, "notepad.exe", MessengerSignalKind.Flash, null, 0, 0, false, out _));
        }

        [Test]
        public void Popup_NeedsSmallToolWindow()
        {
            IReadOnlyList<MessengerSignalRule> rules = MessengerSignalRules.Default;
            Assert.IsTrue(MessengerSignalRules.TryMatch(rules, "KakaoTalk.exe", MessengerSignalKind.Popup, "EVA_Window", 320, 120, true, out _));
            Assert.IsFalse(MessengerSignalRules.TryMatch(rules, "KakaoTalk.exe", MessengerSignalKind.Popup, "EVA_Window", 320, 120, false, out _), "대화 창처럼 도구 창이 아니면 아니다");
            Assert.IsFalse(MessengerSignalRules.TryMatch(rules, "KakaoTalk.exe", MessengerSignalKind.Popup, "EVA_Window", 900, 700, true, out _), "큰 창은 아니다");
        }

        [Test]
        public void Overrides_AddRulesBeforeDefaults_AndReportErrors()
        {
            List<string> errors = new List<string>();
            List<MessengerSignalRule> rules = MessengerSignalRules.ParseOverrides("{\"rules\":[{\"app\":\"telegram\",\"process\":\"Telegram.exe\",\"kind\":\"flash\"},{\"app\":\"nope\",\"process\":\"x.exe\",\"kind\":\"flash\"}]}", errors);
            Assert.AreEqual(1, errors.Count);
            Assert.AreEqual(NotificationApp.Telegram, rules[0].App);
            Assert.AreEqual(MessengerSignalRules.Default.Count + 1, rules.Count);
        }

        [Test]
        public void Overrides_Replace_DropsDefaults()
        {
            List<MessengerSignalRule> rules = MessengerSignalRules.ParseOverrides("{\"replace\":true,\"rules\":[{\"app\":\"kakaotalk\",\"process\":\"KakaoTalk.exe\",\"kind\":\"popup\",\"class\":\"EVA_\",\"maxWidth\":500}]}", null);
            Assert.AreEqual(1, rules.Count);
            Assert.AreEqual(500, rules[0].MaxWidth);
            Assert.IsFalse(MessengerSignalRules.TryMatch(rules, "KakaoTalk.exe", MessengerSignalKind.Popup, "Other", 300, 100, true, out _), "클래스가 다르면 아니다");
        }

        [Test]
        public void Overrides_BrokenJson_KeepsDefaults()
        {
            List<string> errors = new List<string>();
            List<MessengerSignalRule> rules = MessengerSignalRules.ParseOverrides("{ broken", errors);
            Assert.AreEqual(MessengerSignalRules.Default.Count, rules.Count);
            Assert.IsTrue(errors.Count > 0);
        }

        [Test]
        public void Tracker_HoldsThenMakesOneItem_ForFlashAndPopupBurst()
        {
            WindowSignalTracker tracker = new WindowSignalTracker();
            List<NotificationItem> items = new List<NotificationItem>();
            tracker.OnSignal(NotificationApp.KakaoTalk, "KakaoTalk.exe", T0);
            tracker.OnSignal(NotificationApp.KakaoTalk, "KakaoTalk.exe", T0.AddSeconds(1));
            Assert.AreEqual(0, tracker.Flush(T0.AddSeconds(2), items), "붙잡는 동안은 만들지 않는다");
            Assert.AreEqual(1, tracker.Flush(T0.AddSeconds(5), items));
            Assert.Less(items[0].Id, 0);
            Assert.AreEqual(NotificationApp.KakaoTalk, items[0].App);
            Assert.IsTrue(WindowSignalTracker.IsSignalItem(items[0]));
        }

        [Test]
        public void Tracker_DropsSignal_WhenToastArrivedForSameMessage()
        {
            WindowSignalTracker tracker = new WindowSignalTracker();
            List<NotificationItem> items = new List<NotificationItem>();
            tracker.OnSignal(NotificationApp.KakaoTalk, "KakaoTalk.exe", T0);
            tracker.OnToast(NotificationApp.KakaoTalk, T0.AddSeconds(1));
            Assert.AreEqual(0, tracker.Flush(T0.AddSeconds(10), items));
        }

        [Test]
        public void Tracker_KeepsSignal_WhenToastIsFromAnotherApp()
        {
            WindowSignalTracker tracker = new WindowSignalTracker();
            List<NotificationItem> items = new List<NotificationItem>();
            tracker.OnSignal(NotificationApp.KakaoTalk, "KakaoTalk.exe", T0);
            tracker.OnToast(NotificationApp.Slack, T0);
            Assert.AreEqual(1, tracker.Flush(T0.AddSeconds(10), items));
        }

        [Test]
        public void Tracker_NewMessageLater_MakesAnotherItem()
        {
            WindowSignalTracker tracker = new WindowSignalTracker();
            List<NotificationItem> items = new List<NotificationItem>();
            tracker.OnSignal(NotificationApp.KakaoTalk, "KakaoTalk.exe", T0);
            tracker.Flush(T0.AddSeconds(5), items);
            tracker.OnSignal(NotificationApp.KakaoTalk, "KakaoTalk.exe", T0.AddSeconds(30));
            tracker.Flush(T0.AddSeconds(40), items);
            Assert.AreEqual(2, items.Count);
            Assert.AreNotEqual(items[0].Id, items[1].Id);
        }

        [Test]
        public void Inbox_SyncRead_LeavesSignalItemsAlone()
        {
            NotificationInbox inbox = new NotificationInbox();
            inbox.Add(new NotificationItem(-1, "window:KakaoTalk.exe", NotificationApp.KakaoTalk, string.Empty, "new", T0));
            inbox.Add(new NotificationItem(5, "slack", NotificationApp.Slack, "a", "b", T0));
            FakeNotificationSource source = new FakeNotificationSource();
            inbox.SyncRead(source);
            Assert.IsTrue(inbox.TryGet(-1, out NotificationItem signal));
            Assert.IsFalse(signal.IsRead);
        }
    }
}
