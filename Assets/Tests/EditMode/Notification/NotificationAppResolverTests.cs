using DesktopSchedule.Core.Notification;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Notification
{
    public class NotificationAppResolverTests
    {
        [TestCase("com.squirrel.slack.slack", NotificationApp.Slack)]
        [TestCase("C:\\Program Files (x86)\\Kakao\\KakaoTalk\\KakaoTalk.exe", NotificationApp.KakaoTalk)]
        [TestCase("Microsoft.WindowsStore_8wekyb3d8bbwe!App", NotificationApp.Etc)]
        [TestCase("", NotificationApp.Default)]
        [TestCase(null, NotificationApp.Default)]
        public void Resolve_DefaultRules(string sourceAppId, NotificationApp expected)
        {
            Assert.AreEqual(expected, NotificationAppResolver.Default.Resolve(sourceAppId));
        }

        [Test]
        public void Resolve_FirstRegisteredRuleWins()
        {
            NotificationAppResolver resolver = new NotificationAppResolver();
            resolver.Register("talk", NotificationApp.KakaoTalk);
            resolver.Register("slack", NotificationApp.Slack);

            Assert.AreEqual(NotificationApp.KakaoTalk, resolver.Resolve("slacktalk"));
        }
    }
}
