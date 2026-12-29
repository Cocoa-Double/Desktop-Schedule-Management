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

        private static NotificationApp Resolve(string id)
        {
            return NotificationAppResolver.CreateDefault().Resolve(id);
        }

        [TestCase("com.squirrel.slack.slack", NotificationApp.Slack)]
        [TestCase("Kakao.KakaoTalk", NotificationApp.KakaoTalk)]
        [TestCase("Kakao.KakaoWork", NotificationApp.KakaoWork)]
        [TestCase("MSTeams_8wekyb3d8bbwe!MSTeams", NotificationApp.Teams)]
        [TestCase("com.squirrel.Teams.Teams", NotificationApp.Teams)]
        [TestCase("com.squirrel.Discord.Discord", NotificationApp.Discord)]
        [TestCase("TelegramDesktop", NotificationApp.Telegram)]
        [TestCase("LINE", NotificationApp.Line)]
        [TestCase("C:\\Users\\me\\AppData\\Local\\LINE\\bin\\LineLauncher.exe", NotificationApp.Line)]
        [TestCase("com.worksmobile.works", NotificationApp.NaverWorks)]
        [TestCase("5319275A.WhatsAppDesktop_cv1g1gvanyjgm!App", NotificationApp.WhatsApp)]
        [TestCase("com.tosslab.jandi", NotificationApp.Jandi)]
        [TestCase("com.squirrel.AnthropicClaude.claude", NotificationApp.Claude)]
        [TestCase("Claude_pzs8sxrjxfjjc!Claude", NotificationApp.Claude)]
        public void Resolve_KnownMessengers(string id, NotificationApp expected)
        {
            Assert.AreEqual(expected, Resolve(id));
        }

        [TestCase("Microsoft.Windows.Pipeline")]
        [TestCase("Contoso.OnlineBanking")]
        [TestCase("Microsoft.SteamsTool")]
        [TestCase("Contoso.Claudette")]
        public void Resolve_ShortNamesNeedWholeToken(string id)
        {
            Assert.AreEqual(NotificationApp.Etc, Resolve(id));
        }

        [Test]
        public void Resolve_Empty_IsDefault()
        {
            Assert.AreEqual(NotificationApp.Default, Resolve(string.Empty));
        }

        [Test]
        public void Catalog_KeysRoundTrip()
        {
            for (int i = 0; i < NotificationApps.All.Count; i++)
            {
                NotificationApps.Info info = NotificationApps.All[i];
                Assert.IsTrue(NotificationApps.TryParse(info.Key, out NotificationApp app));
                Assert.AreEqual(info.App, app);
                Assert.IsTrue(NotificationApps.IsMessenger(info.App));
            }

            Assert.IsFalse(NotificationApps.IsMessenger(NotificationApp.Etc));
            Assert.AreEqual("etc", NotificationApps.Get(NotificationApp.Default).Key);
        }
    }
}
