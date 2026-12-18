using System.Collections.Generic;
using DesktopSchedule.Core.Notification;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Notification
{
    public class NotificationDiagnosisTests
    {
        private static List<NotificationSourceSummary> Sources(params NotificationSourceSummary[] items)
        {
            return new List<NotificationSourceSummary>(items);
        }

        [Test]
        public void Unavailable_WhenStoreUnreadable()
        {
            Assert.AreEqual(NotificationDiagnosisKind.Unavailable, NotificationDiagnosis.Diagnose(false, Sources(), NotificationApp.KakaoTalk, out _));
        }

        [Test]
        public void NeverRegistered_WhenAppMissing()
        {
            var sources = Sources(new NotificationSourceSummary("slack", NotificationApp.Slack, 3));
            Assert.AreEqual(NotificationDiagnosisKind.NeverRegistered, NotificationDiagnosis.Diagnose(true, sources, NotificationApp.KakaoTalk, out int count));
            Assert.AreEqual(0, count);
        }

        [Test]
        public void NoToasts_WhenRegisteredButEmpty()
        {
            var sources = Sources(new NotificationSourceSummary("Kakao.KakaoTalk", NotificationApp.KakaoTalk, 0));
            Assert.AreEqual(NotificationDiagnosisKind.NoToasts, NotificationDiagnosis.Diagnose(true, sources, NotificationApp.KakaoTalk, out _));
        }

        [Test]
        public void Ok_SumsAcrossHandlers()
        {
            var sources = Sources(
                new NotificationSourceSummary("Kakao.KakaoTalk", NotificationApp.KakaoTalk, 2),
                new NotificationSourceSummary("C:\\KakaoTalk\\KakaoTalk.exe", NotificationApp.KakaoTalk, 1));
            Assert.AreEqual(NotificationDiagnosisKind.Ok, NotificationDiagnosis.Diagnose(true, sources, NotificationApp.KakaoTalk, out int count));
            Assert.AreEqual(3, count);
        }
    }
}
