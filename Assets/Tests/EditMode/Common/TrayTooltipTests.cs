using DesktopSchedule.Core.Common;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Common
{
    public class TrayTooltipTests
    {
        [Test]
        public void Compose_JoinsNonEmptyLines()
        {
            Assert.AreEqual("A\nB", TrayTooltip.Compose(new[] { "A", null, "", "B" }));
        }

        [Test]
        public void Compose_ShortensLongestLine_ToFit()
        {
            string title = "Desktop Schedule";
            string next = "다음 일정 14:00 " + new string('가', 200);
            string unread = "안 읽은 알림 3";
            string result = TrayTooltip.Compose(new[] { title, next, unread });

            Assert.AreEqual(TrayTooltip.MaxLength, result.Length);
            StringAssert.StartsWith(title + "\n다음 일정 14:00 ", result);
            StringAssert.EndsWith("…\n" + unread, result);
        }

        [Test]
        public void Compose_UnderLimit_Unchanged()
        {
            Assert.AreEqual("짧은\n글", TrayTooltip.Compose(new[] { "짧은", "글" }));
        }

        [Test]
        public void Compose_TinyLimit_DropsLines()
        {
            string result = TrayTooltip.Compose(new[] { "abc", "defgh" }, 3);
            Assert.LessOrEqual(result.Length, 3);
        }
    }
}
