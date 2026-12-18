using System;
using DesktopSchedule.Core.Memo;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Memo
{
    public class MemoExporterTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 18, 16, 30, 0);

        private static MemoEntry Memo(string text, bool isPinned = false, params string[] tags)
        {
            MemoEntry memo = new MemoEntry { Id = 1, Text = text, IsPinned = isPinned, UpdatedTicks = new DateTime(2026, 12, 17, 9, 5, 0).Ticks };
            memo.Tags.AddRange(tags);
            return memo;
        }

        [Test]
        public void Markdown_TitleMetaBody()
        {
            string text = MemoExporter.Export(new[] { Memo("장보기\r\n우유\r\n계란", true, "집") }, MemoExportFormat.Markdown, "메모", "(빈 메모)", Now);

            StringAssert.StartsWith("# 메모\n\n> 2026-12-18 16:30 · 1\n\n", text);
            StringAssert.Contains("## 📌 장보기\n\n_2026-12-17 09:05 · #집_\n\n우유\n계란\n\n---\n", text);
        }

        [Test]
        public void PlainText_EmptyTitleUsesUntitled()
        {
            string text = MemoExporter.Export(new[] { Memo("   ") }, MemoExportFormat.PlainText, "Notes", "(empty)", Now);

            StringAssert.Contains("■ (empty)\n[2026-12-17 09:05]\n\n", text);
        }

        [Test]
        public void HashtagsInBodyAreListed()
        {
            string text = MemoExporter.Export(new[] { Memo("회의\n#업무 정리") }, MemoExportFormat.PlainText, "t", "u", Now);
            StringAssert.Contains("[2026-12-17 09:05] #업무", text);
        }

        [Test]
        public void Extension()
        {
            Assert.AreEqual(".md", MemoExporter.GetExtension(MemoExportFormat.Markdown));
            Assert.AreEqual(".txt", MemoExporter.GetExtension(MemoExportFormat.PlainText));
        }
    }
}
