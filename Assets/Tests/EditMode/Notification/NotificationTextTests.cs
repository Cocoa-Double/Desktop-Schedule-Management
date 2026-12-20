using DesktopSchedule.Core.Notification;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Notification
{
    public class NotificationTextTests
    {
        [Test]
        public void RemovesDirectionalIsolates()
        {
            Assert.AreEqual("Wigkx / Design&PM (#update, Global)", NotificationText.Clean("\u2068Wigkx / Design&PM\u2069 (\u2068#update\u2069, \u2068Global\u2069)"));
        }

        [Test]
        public void StripsDiscordMarkdown()
        {
            string body = "\u2068@Traymon Tamer\u2069 Week 3 update is live\n- **__Release__** monsters and eggs\n    - Releasing gives ~~old~~ stones\n- Wait, what's **__resonance__**?: fusing";
            Assert.AreEqual("@Traymon Tamer Week 3 update is live\n• Release monsters and eggs\n• Releasing gives old stones\n• Wait, what's resonance?: fusing", NotificationText.Clean(body));
        }

        [Test]
        public void ShortensLongUrl()
        {
            Assert.AreEqual("소식: store.steampowered.com/…", NotificationText.Clean("소식: https://store.steampowered.com/news/app/5045040/view/370021728263340930"));
            Assert.AreEqual("github.com/a/b", NotificationText.Clean("https://www.github.com/a/b"));
        }

        [Test]
        public void MentionsAndEmoji()
        {
            Assert.AreEqual("@멘션 :pepe: #채널 보세요", NotificationText.Clean("<@!123> <:pepe:456> <#789> 보세요"));
            Assert.AreEqual("문서 여기 봐", NotificationText.Clean("[문서](https://example.com/x) <https://example.com/y|여기> 봐"));
        }

        [Test]
        public void KeepsSnakeCaseAndMath()
        {
            Assert.AreEqual("file_name_v2 와 2*3*4", NotificationText.Clean("file_name_v2 와 2*3*4"));
            Assert.AreEqual("정말 중요", NotificationText.Clean("*정말* `중요`"));
        }

        [Test]
        public void HeadingsQuotesAndBlankLines()
        {
            Assert.AreEqual("공지\n내용\n인용", NotificationText.Clean("## 공지\n\n\n내용   \n> 인용\n```cs\n```"));
        }

        [Test]
        public void KeepsEmojiJoiner()
        {
            string family = "👨\u200D👩\u200D👧";
            Assert.AreEqual(family, NotificationText.Clean(family));
        }

        [Test]
        public void Excerpt_Cuts()
        {
            Assert.AreEqual("a\nb…", NotificationText.Excerpt("a\nb\nc", 2, 100));
            Assert.AreEqual("abc…", NotificationText.Excerpt("abcdef", 5, 3));
            Assert.AreEqual("ab", NotificationText.Excerpt("ab", 5, 3));
        }
    }
}
