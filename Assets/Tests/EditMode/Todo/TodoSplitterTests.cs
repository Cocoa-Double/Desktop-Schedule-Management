using System.Collections.Generic;
using DesktopSchedule.Core.Todo;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Todo
{
    public class TodoSplitterTests
    {
        private static void AssertSplit(string text, params string[] expected)
        {
            List<string> result = TodoSplitter.Split(text);
            CollectionAssert.AreEqual(expected, result, string.Join(" | ", result));
        }

        [Test]
        public void SingleLine_Kept()
        {
            AssertSplit("보고서 쓰기", "보고서 쓰기");
        }

        [Test]
        public void Empty_Nothing()
        {
            AssertSplit("  \n ");
        }

        [Test]
        public void Lines_WithBulletsAndNumbers()
        {
            AssertSplit("- 장보기\n* 빨래\n• 청소\n1. 메일 답장\n2) 회의 준비\n(3) 결재\n④ 정산\n[ ] 운동\n☐ 독서",
                "장보기", "빨래", "청소", "메일 답장", "회의 준비", "결재", "정산", "운동", "독서");
        }

        [Test]
        public void Semicolon_Splits()
        {
            AssertSplit("장보기; 빨래；청소", "장보기", "빨래", "청소");
        }

        [Test]
        public void TwoCommaParts_Kept()
        {
            AssertSplit("회의록 정리, 공유", "회의록 정리, 공유");
        }

        [Test]
        public void ThreeCommaParts_Split()
        {
            AssertSplit("우유, 계란, 빵", "우유", "계란", "빵");
            AssertSplit("우유、계란、빵", "우유", "계란", "빵");
        }

        [Test]
        public void Brackets_And_Quotes_Protect()
        {
            AssertSplit("자료(표, 그림, 요약) 만들기", "자료(표, 그림, 요약) 만들기");
            AssertSplit("\"A, B, C\" 문구 고치기", "\"A, B, C\" 문구 고치기");
        }

        [Test]
        public void DigitComma_NotSeparator()
        {
            AssertSplit("1,000원 입금, 영수증, 정산", "1,000원 입금", "영수증", "정산");
        }

        [Test]
        public void InlineNumbers_Split()
        {
            AssertSplit("1) 장보기 2) 빨래 3) 청소", "장보기", "빨래", "청소");
            AssertSplit("1. 메일 2. 회의", "메일", "회의");
        }

        [Test]
        public void InlineNumbers_OutOfOrder_Kept()
        {
            AssertSplit("회의실 2) 예약", "회의실 2) 예약");
        }

        [Test]
        public void Dates_AreNotNumbers()
        {
            AssertSplit("12.24 까지 보고서", "12.24 까지 보고서");
            AssertSplit("3.5 버전 배포", "3.5 버전 배포");
        }

        [Test]
        public void Apostrophe_NotQuote()
        {
            AssertSplit("it's done, fix a, fix b", "it's done", "fix a", "fix b");
        }

        [Test]
        public void CrLf_Lines()
        {
            AssertSplit("A\r\nB\rC", "A", "B", "C");
        }
    }
}
