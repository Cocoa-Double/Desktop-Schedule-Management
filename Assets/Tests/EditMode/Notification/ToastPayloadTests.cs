using System;
using DesktopSchedule.Core.Notification;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Notification
{
    public class ToastPayloadTests
    {
        [Test]
        public void TryParse_TitleAndBody()
        {
            const string xml = "<toast launch=\"x\"><visual><binding template=\"ToastGeneric\"><text>홍길동</text><text>회의 자료 확인 부탁해요</text><text>두 번째 줄</text></binding></visual></toast>";

            Assert.IsTrue(ToastPayload.TryParse(xml, out string title, out string body));
            Assert.AreEqual("홍길동", title);
            Assert.AreEqual("회의 자료 확인 부탁해요\n두 번째 줄", body);
        }

        [Test]
        public void TryParse_SkipsAttributionAndActions()
        {
            const string xml = "<toast><visual><binding template=\"ToastGeneric\"><text>#general</text><text>점심 뭐 먹지</text><text placement=\"attribution\">Slack</text></binding></visual><actions><input id=\"r\" type=\"text\"><text>무시</text></input></actions></toast>";

            Assert.IsTrue(ToastPayload.TryParse(xml, out string title, out string body));
            Assert.AreEqual("#general", title);
            Assert.AreEqual("점심 뭐 먹지", body);
        }

        [Test]
        public void TryParse_TitleOnly()
        {
            Assert.IsTrue(ToastPayload.TryParse("<toast><visual><binding><text>알림</text></binding></visual></toast>", out string title, out string body));
            Assert.AreEqual("알림", title);
            Assert.AreEqual(string.Empty, body);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("not xml")]
        [TestCase("<toast><visual><binding></binding></visual></toast>")]
        public void TryParse_Invalid_ReturnsFalse(string xml)
        {
            Assert.IsFalse(ToastPayload.TryParse(xml, out _, out _));
        }

        [Test]
        public void FromFileTime_ConvertsUtcToLocal()
        {
            DateTime utc = new DateTime(2026, 12, 18, 3, 0, 0, DateTimeKind.Utc);
            Assert.AreEqual(utc.ToLocalTime(), ToastPayload.FromFileTime(utc.ToFileTimeUtc(), DateTime.MinValue));
        }

        [Test]
        public void FromFileTime_Invalid_ReturnsFallback()
        {
            DateTime fallback = new DateTime(2026, 1, 1);
            Assert.AreEqual(fallback, ToastPayload.FromFileTime(0, fallback));
        }
    }
}
