using System;
using System.Collections.Generic;
using System.Text;

namespace DesktopSchedule.Core.Todo
{
    /// <summary>
    /// 한 번에 적은 여러 할 일을 항목으로 나눕니다. 붙여 넣은 목록, 한 줄에 쉼표로 늘어놓은 것, "1) 2) 3)" 처럼 번호를 붙인 것을 받습니다.
    /// </summary>
    /// <remarks>
    /// 나누는 규칙(예측할 수 있게 단순하게):
    /// <list type="number">
    /// <item>줄바꿈과 세미콜론(; ；)은 늘 나눕니다.</item>
    /// <item>줄 앞의 글머리표(- * • · ▪ ☐ □ ✓ [ ] [x])와 번호(1. 1) (1) ①)는 떼어 냅니다.</item>
    /// <item>한 줄 안에서 번호가 1, 2, 3 … 차례로 이어지면(예: "1) 장보기 2) 빨래") 번호마다 나눕니다.</item>
    /// <item>쉼표(, ， 、)는 세 조각 이상으로 나뉠 때만 나눕니다. "자료 정리, 공유" 처럼 두 조각은 한 할 일의 설명일 때가 많아 그대로 둡니다.</item>
    /// <item>괄호·따옴표 안의 구분 글자, 숫자 사이 쉼표(1,000)는 나누지 않습니다.</item>
    /// <item>앞뒤 공백을 지우고 빈 조각은 버립니다.</item>
    /// </list>
    /// </remarks>
    public static class TodoSplitter
    {
        #region Constants

        private const int MinCommaParts = 3;

        private static readonly string[] BulletPrefixes = { "[ ]", "[x]", "[X]", "-", "*", "•", "·", "▪", "◦", "☐", "□", "☑", "✓", "✔", ">" };

        private const string CircledNumbers = "①②③④⑤⑥⑦⑧⑨⑩⑪⑫⑬⑭⑮⑯⑰⑱⑲⑳";

        #endregion

        #region Public API

        /// <summary>text 를 할 일 글 목록으로 나눕니다. 결과는 먼저 비웁니다.</summary>
        public static void Split(string text, List<string> results)
        {
            if (results == null)
            {
                throw new ArgumentNullException(nameof(results));
            }

            results.Clear();
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            List<string> lines = SplitOutside(text.Replace("\r\n", "\n").Replace('\r', '\n'), IsHardSeparator, false);
            List<string> numbered = new List<string>();
            for (int i = 0; i < lines.Count; i++)
            {
                SplitInlineNumbers(lines[i], numbered);
                for (int j = 0; j < numbered.Count; j++)
                {
                    string line = StripMarker(numbered[j]);
                    List<string> commaParts = SplitOutside(line, IsComma, true);
                    if (commaParts.Count >= MinCommaParts)
                    {
                        AddTrimmed(commaParts, results);
                    }
                    else
                    {
                        AddTrimmed(line, results);
                    }
                }
            }
        }

        /// <summary>Split 결과를 새 목록으로.</summary>
        public static List<string> Split(string text)
        {
            List<string> results = new List<string>();
            Split(text, results);
            return results;
        }

        #endregion

        #region Private Helpers

        private static bool IsHardSeparator(char c)
        {
            return c == '\n' || c == ';' || c == '；';
        }

        private static bool IsComma(char c)
        {
            return c == ',' || c == '，' || c == '、';
        }

        //== 괄호·따옴표 밖의 구분 글자에서 나눈다. skipDigitComma 면 숫자 사이 쉼표는 넘긴다
        private static List<string> SplitOutside(string text, Func<char, bool> isSeparator, bool skipDigitComma)
        {
            List<string> parts = new List<string>();
            StringBuilder current = new StringBuilder();
            int depth = 0;
            char quote = '\0';
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (quote != '\0')
                {
                    if (c == quote || (quote == '「' && c == '」') || (quote == '“' && c == '”'))
                    {
                        quote = '\0';
                    }

                    current.Append(c);
                    continue;
                }

                if (c == '"' || c == '\'' || c == '「' || c == '“')
                {
                    //== 영어 축약(it's)은 따옴표로 보지 않는다
                    bool isApostrophe = c == '\'' && i > 0 && char.IsLetter(text[i - 1]);
                    if (isApostrophe == false)
                    {
                        quote = c;
                    }

                    current.Append(c);
                    continue;
                }

                if (c == '(' || c == '[' || c == '{' || c == '（')
                {
                    depth++;
                }
                else if ((c == ')' || c == ']' || c == '}' || c == '）') && depth > 0)
                {
                    depth--;
                }

                bool isDigitComma = skipDigitComma && c == ',' && i > 0 && i + 1 < text.Length && char.IsDigit(text[i - 1]) && char.IsDigit(text[i + 1]);
                if (depth == 0 && isSeparator(c) && isDigitComma == false)
                {
                    parts.Add(current.ToString());
                    current.Length = 0;
                    continue;
                }

                current.Append(c);
            }

            parts.Add(current.ToString());
            return parts;
        }

        //== "1) 장보기 2) 빨래 3) 청소" 처럼 한 줄 안에서 1부터 차례로 이어지는 번호마다 나눈다. 차례가 아니면 한 줄 그대로
        private static void SplitInlineNumbers(string line, List<string> results)
        {
            results.Clear();
            List<int> starts = new List<int>();
            int expected = 1;
            for (int i = 0; i < line.Length; i++)
            {
                bool isBoundary = i == 0 || char.IsWhiteSpace(line[i - 1]);
                if (isBoundary == false)
                {
                    continue;
                }

                if (TryReadNumberMarker(line, i, out int number, out _) && number == expected)
                {
                    starts.Add(i);
                    expected++;
                }
            }

            if (starts.Count < 2 || starts[0] != FirstNonSpace(line))
            {
                results.Add(line);
                return;
            }

            for (int i = 0; i < starts.Count; i++)
            {
                int end = i + 1 < starts.Count ? starts[i + 1] : line.Length;
                results.Add(line.Substring(starts[i], end - starts[i]));
            }
        }

        private static int FirstNonSpace(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (char.IsWhiteSpace(text[i]) == false)
                {
                    return i;
                }
            }

            return text.Length;
        }

        //== 1. 1) (1) ① 꼴 번호를 읽는다. length 는 번호와 뒤 공백까지의 길이
        private static bool TryReadNumberMarker(string text, int index, out int number, out int length)
        {
            number = 0;
            length = 0;
            if (index >= text.Length)
            {
                return false;
            }

            int circled = CircledNumbers.IndexOf(text[index]);
            if (circled >= 0)
            {
                number = circled + 1;
                length = 1;
                return SkipSpaces(text, index, ref length);
            }

            int i = index;
            bool isParen = text[i] == '(';
            if (isParen)
            {
                i++;
            }

            int digitsStart = i;
            while (i < text.Length && i - digitsStart < 3 && char.IsDigit(text[i]))
            {
                number = number * 10 + (text[i] - '0');
                i++;
            }

            if (i == digitsStart || i >= text.Length)
            {
                return false;
            }

            char close = text[i];
            bool isValid = isParen ? close == ')' : close == '.' || close == ')';
            if (isValid == false)
            {
                return false;
            }

            i++;

            //== "1.5" 나 "12.24"(날짜) 처럼 바로 숫자가 붙으면 번호가 아니다. 번호 뒤에는 공백이 와야 한다
            if (i < text.Length && char.IsWhiteSpace(text[i]) == false)
            {
                return false;
            }

            length = i - index;
            return SkipSpaces(text, index, ref length);
        }

        private static bool SkipSpaces(string text, int index, ref int length)
        {
            while (index + length < text.Length && char.IsWhiteSpace(text[index + length]))
            {
                length++;
            }

            return true;
        }

        //== 줄 앞의 글머리표·번호를 떼어 낸다
        private static string StripMarker(string line)
        {
            string trimmed = line.Trim();
            if (TryReadNumberMarker(trimmed, 0, out _, out int length) && length < trimmed.Length)
            {
                return trimmed.Substring(length).Trim();
            }

            for (int i = 0; i < BulletPrefixes.Length; i++)
            {
                string prefix = BulletPrefixes[i];
                if (trimmed.StartsWith(prefix, StringComparison.Ordinal) && trimmed.Length > prefix.Length)
                {
                    return trimmed.Substring(prefix.Length).Trim();
                }
            }

            return trimmed;
        }

        private static void AddTrimmed(List<string> parts, List<string> results)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                AddTrimmed(StripMarker(parts[i]), results);
            }
        }

        private static void AddTrimmed(string part, List<string> results)
        {
            string trimmed = part.Trim();
            if (trimmed.Length > 0)
            {
                results.Add(trimmed);
            }
        }

        #endregion
    }
}
