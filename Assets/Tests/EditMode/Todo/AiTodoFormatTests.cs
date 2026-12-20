using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Todo;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Todo
{
    public class AiTodoFormatTests
    {
        [Test]
        public void Parse_FencedJson_ToLines()
        {
            string reply = "Here you go:\n```json\n{\"todos\":[{\"text\":\"보고서 초안\",\"due\":\"2026-12-24\",\"time\":\"15:00\"},{\"text\":\"장보기\",\"due\":null,\"time\":null},{\"text\":\"  \"}]}\n```";
            List<string> lines = new List<string>();
            Assert.IsTrue(AiTodoFormat.TryParseLines(reply, lines));
            CollectionAssert.AreEqual(new[] { "12/24 15:00 보고서 초안", "장보기" }, lines);
        }

        [Test]
        public void Parse_DateOnly_AndBadTime()
        {
            List<string> lines = new List<string>();
            Assert.IsTrue(AiTodoFormat.TryParseLines("{\"todos\":[{\"text\":\"A\",\"due\":\"2027-01-03\",\"time\":\"25:99\"}]}", lines));
            CollectionAssert.AreEqual(new[] { "1/3 A" }, lines);
        }

        [Test]
        public void Parse_Garbage_False()
        {
            List<string> lines = new List<string>();
            Assert.IsFalse(AiTodoFormat.TryParseLines("sorry, I can't", lines));
            Assert.IsFalse(AiTodoFormat.TryParseLines("{\"items\":[]}", lines));
        }

        [Test]
        public void Lines_RoundTrip_ThroughTodoInput()
        {
            DateTime now = new DateTime(2026, 12, 21, 10, 0, 0);
            List<TodoEntry> entries = TodoInput.Create("12/24 15:00 보고서 초안", now, now.Date);
            Assert.AreEqual(1, entries.Count);
            Assert.AreEqual("보고서 초안", entries[0].Text);
            Assert.AreEqual(new DateTime(2026, 12, 24), entries[0].Due);
            Assert.AreEqual(new TimeSpan(15, 0, 0), entries[0].DueTime);
        }

        [Test]
        public void Instruction_HasStyle()
        {
            string text = AiTodoFormat.BuildInstruction(new DateTime(2026, 12, 21), "동사로 끝내기");
            StringAssert.Contains("동사로 끝내기", text);
            StringAssert.Contains("2026-12-21", text);
        }

        [Test]
        public void MiniJson_RoundTrip()
        {
            string quoted = MiniJson.Quote("a\"b\\c\n가");
            Assert.AreEqual("a\"b\\c\n가", MiniJson.Parse(quoted));
            object root = MiniJson.Parse("{\"a\":[1,{\"b\":true}],\"c\":null,\"d\":\"\\u0041\"}");
            Assert.AreEqual(true, MiniJson.Get(root, "a", 1, "b"));
            Assert.AreEqual(1.0, MiniJson.Get(root, "a", 0));
            Assert.AreEqual("A", MiniJson.Get(root, "d"));
            Assert.IsNull(MiniJson.Get(root, "c"));
        }
    }
}
