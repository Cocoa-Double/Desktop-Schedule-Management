using DesktopSchedule.Core.Todo;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Todo
{
    public class TodoOneLineTests
    {
        [Test]
        public void SingleLine_Unchanged()
        {
            Assert.AreEqual("장보기", TodoEntry.ToOneLine("장보기"));
        }

        [Test]
        public void MultiLine_JoinedWithDot()
        {
            Assert.AreEqual("프로그램 업데이트 · Alt + Enter 구별 · 저장 뒤 빈 줄 없애기", TodoEntry.ToOneLine("프로그램 업데이트\r\n  Alt + Enter 구별\n\n저장 뒤 빈 줄 없애기 \n"));
        }

        [Test]
        public void Null_IsEmpty()
        {
            Assert.AreEqual(string.Empty, TodoEntry.ToOneLine(null));
        }

        [Test]
        public void Property_UsesText()
        {
            TodoEntry entry = new TodoEntry { Text = "a\nb" };
            Assert.AreEqual("a · b", entry.OneLineText);
        }
    }
}
