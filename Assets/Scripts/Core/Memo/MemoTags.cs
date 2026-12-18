using System;
using System.Collections.Generic;
using System.Text;

namespace DesktopSchedule.Core.Memo
{
    /// <summary>
    /// 태그 문자열을 다룬다. 정리(Normalize), 입력 칸 해석(ParseInput), 본문 해시태그 추출(ExtractHashtags), 합치기(Merge).
    /// </summary>
    /// <remarks>
    /// 태그는 앞의 # 를 떼고 앞뒤 공백을 지운 값으로 보관한다. 대소문자는 처음 쓴 대로 두고, 비교만 대소문자를 무시한다.
    /// 태그 안에는 공백·쉼표·# 가 들어갈 수 없다. 입력 칸에서는 이 셋이 태그를 나누는 기호다.
    /// </remarks>
    public static class MemoTags
    {
        #region Constants

        public const int MaxTagLength = 30;

        #endregion

        #region Public API

        /// <summary>태그 하나를 정리한다. 앞의 # 들을 떼고, 공백·쉼표·# 가 있으면 그 앞까지만 쓴다. 쓸 수 없으면 빈 문자열.</summary>
        public static string Normalize(string tag)
        {
            if (string.IsNullOrEmpty(tag))
            {
                return string.Empty;
            }

            string trimmed = tag.Trim().TrimStart('#');
            int end = 0;
            while (end < trimmed.Length && IsSeparator(trimmed[end]) == false)
            {
                end++;
            }

            string result = trimmed.Substring(0, end);
            return result.Length > MaxTagLength ? result.Substring(0, MaxTagLength) : result;
        }

        /// <summary>태그 입력 칸을 해석한다. "업무, 급함", "#업무 #급함", "업무 급함" 모두 같은 결과. 중복은 하나로.</summary>
        public static List<string> ParseInput(string input)
        {
            List<string> result = new List<string>();
            if (string.IsNullOrEmpty(input))
            {
                return result;
            }

            StringBuilder current = new StringBuilder();
            for (int i = 0; i <= input.Length; i++)
            {
                bool isEnd = i == input.Length;
                if (isEnd || IsSeparator(input[i]))
                {
                    AddUnique(result, current.ToString());
                    current.Clear();
                    continue;
                }

                current.Append(input[i]);
            }

            return result;
        }

        /// <summary>본문에서 #해시태그를 뽑는다. # 바로 뒤부터 공백·쉼표·#·닫는 괄호·문장 부호 앞까지. "C#" 처럼 # 앞에 글자가 붙어 있으면 태그로 보지 않는다.</summary>
        public static List<string> ExtractHashtags(string text)
        {
            List<string> result = new List<string>();
            if (string.IsNullOrEmpty(text))
            {
                return result;
            }

            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != '#')
                {
                    continue;
                }

                bool isWordStart = i == 0 || char.IsWhiteSpace(text[i - 1]) || text[i - 1] == ',' || text[i - 1] == '(';
                if (isWordStart == false)
                {
                    continue;
                }

                int end = i + 1;
                while (end < text.Length && IsSeparator(text[end]) == false && IsHashtagEnd(text[end]) == false)
                {
                    end++;
                }

                AddUnique(result, text.Substring(i + 1, end - i - 1));
                i = end - 1;
            }

            return result;
        }

        /// <summary>여러 태그 목록을 순서대로 합친다. 대소문자를 무시하고 처음 나온 표기를 남긴다.</summary>
        public static List<string> Merge(IReadOnlyList<string> first, IReadOnlyList<string> second)
        {
            List<string> result = new List<string>();
            if (first != null)
            {
                for (int i = 0; i < first.Count; i++)
                {
                    AddUnique(result, first[i]);
                }
            }

            if (second != null)
            {
                for (int i = 0; i < second.Count; i++)
                {
                    AddUnique(result, second[i]);
                }
            }

            return result;
        }

        /// <summary>표시용 문자열. 예: "#업무 #급함"</summary>
        public static string Format(IReadOnlyList<string> tags)
        {
            if (tags == null || tags.Count == 0)
            {
                return string.Empty;
            }

            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < tags.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(' ');
                }

                builder.Append('#').Append(tags[i]);
            }

            return builder.ToString();
        }

        #endregion

        #region Private Helpers

        private static bool IsSeparator(char c)
        {
            return char.IsWhiteSpace(c) || c == ',' || c == '#';
        }

        //== 문장 속 해시태그 뒤에 붙기 쉬운 문장 부호. "(#메모)", "#업무." 의 괄호·마침표는 태그에 넣지 않는다
        private static bool IsHashtagEnd(char c)
        {
            return c == ')' || c == ']' || c == '.' || c == '!' || c == '?' || c == ':' || c == ';';
        }

        private static void AddUnique(List<string> list, string tag)
        {
            string normalized = Normalize(tag);
            if (normalized.Length == 0)
            {
                return;
            }

            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], normalized, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            list.Add(normalized);
        }

        #endregion
    }
}
