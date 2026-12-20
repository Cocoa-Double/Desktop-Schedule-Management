using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Todo;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Todo
{
    public class TodoTidyTests
    {
        //== 2026-12-21 월요일 10:00
        private static readonly DateTime Now = new DateTime(2026, 12, 21, 10, 0, 0);

        [Test]
        public void Empty_NoLines()
        {
            Assert.IsEmpty(TodoTidy.Tidy("  \n ", Now));
        }

        [Test]
        public void KakaoCopy_StripsHeadersAndChatter()
        {
            string text = "[김팀장] [오후 3:12] 안녕하세요\n[김팀장] [오후 3:12] 장표 정리 부탁드려요\n[나] [오후 3:13] 넵 알겠습니다!\n[김팀장] [오후 3:14] 감사합니다ㅎㅎ";
            CollectionAssert.AreEqual(new[] { "장표 정리 부탁드려요" }, TodoTidy.Tidy(text, Now));
        }

        [Test]
        public void KakaoExport_StripsHeader()
        {
            string text = "--------------- 2026년 12월 20일 일요일 ---------------\n2026. 12. 20. 오후 3:12, 김팀장 : 견적서 보내기";
            CollectionAssert.AreEqual(new[] { "견적서 보내기" }, TodoTidy.Tidy(text, Now));
        }

        [Test]
        public void NameTimeHeader_AndUrl_Dropped()
        {
            string text = "Kim [3:12 PM]\nhttps://example.com/very/long/path\n발표 자료 검토";
            CollectionAssert.AreEqual(new[] { "발표 자료 검토" }, TodoTidy.Tidy(text, Now));
        }

        [Test]
        public void Sentences_SplitAndGreetingRemoved()
        {
            string text = "안녕하세요, 이번 주 회의록 공유드립니다. 예산안 검토 필요합니다. 감사합니다.";
            CollectionAssert.AreEqual(new[] { "이번 주 회의록 공유드립니다", "예산안 검토 필요합니다" }, TodoTidy.Tidy(text, Now));
        }

        [Test]
        public void NumberDot_NotSplit()
        {
            List<string> lines = TodoTidy.Tidy("버전 1. 2 정리", Now);
            Assert.AreEqual(1, lines.Count);
        }

        [Test]
        public void Bullets_AndDuplicates()
        {
            string text = "- 장보기\n* 장보기\n• 빨래.";
            CollectionAssert.AreEqual(new[] { "장보기", "빨래" }, TodoTidy.Tidy(text, Now));
        }

        [Test]
        public void English_Chatter()
        {
            string text = "Hi!\nSend the invoice\nThanks 👍\nok";
            CollectionAssert.AreEqual(new[] { "Send the invoice" }, TodoTidy.Tidy(text, Now));
        }

        [Test]
        public void MaxItems_Capped()
        {
            List<string> parts = new List<string>();
            for (int i = 0; i < AiTodoFormat.MaxItems + 5; i++)
            {
                parts.Add("할 일 " + i);
            }

            Assert.AreEqual(AiTodoFormat.MaxItems, TodoTidy.Tidy(string.Join("\n", parts), Now).Count);
        }

        [Test]
        public void DateWord_MovedToFront()
        {
            CollectionAssert.AreEqual(new[] { "12/22 세탁소" }, TodoTidy.Tidy("내일 세탁소", Now));
        }

        [Test]
        public void FormatDue_DateAndTime()
        {
            Assert.AreEqual("12/24", AiTodoFormat.FormatDue(new DateTime(2026, 12, 24), null));
            Assert.AreEqual("1/5 09:30", AiTodoFormat.FormatDue(new DateTime(2027, 1, 5), new TimeSpan(9, 30, 0)));
        }
    }
}
