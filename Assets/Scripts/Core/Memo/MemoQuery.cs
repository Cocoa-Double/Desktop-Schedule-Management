using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Memo
{
    /// <summary>
    /// 메모 검색어. 검색 칸의 글을 해석해 메모 하나가 맞는지 판정한다.
    /// </summary>
    /// <remarks>
    /// 띄어쓰기로 나눈 낱말을 모두 만족해야 맞다(AND).
    /// <list type="bullet">
    /// <item>#업무 처럼 # 로 시작하면 그 태그가 있어야 한다(대소문자 무시, 정확히 같은 태그).</item>
    /// <item>그 밖의 낱말은 본문이나 태그 어딘가에 들어 있으면 된다(대소문자 무시, 부분 일치).</item>
    /// </list>
    /// 빈 검색어는 모든 메모와 맞다.
    /// </remarks>
    public sealed class MemoQuery
    {
        #region Fields

        private readonly List<string> _tags = new List<string>();
        private readonly List<string> _words = new List<string>();

        #endregion

        #region Properties

        /// <summary>조건이 하나도 없는지(모든 메모와 맞음).</summary>
        public bool IsEmpty
        {
            get { return _tags.Count == 0 && _words.Count == 0; }
        }

        public IReadOnlyList<string> Tags
        {
            get { return _tags; }
        }

        public IReadOnlyList<string> Words
        {
            get { return _words; }
        }

        #endregion

        #region Initialization

        private MemoQuery()
        {
        }

        #endregion

        #region Public API

        public static MemoQuery Parse(string text)
        {
            MemoQuery query = new MemoQuery();
            if (string.IsNullOrWhiteSpace(text))
            {
                return query;
            }

            string[] tokens = text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < tokens.Length; i++)
            {
                string token = tokens[i];
                if (token[0] == '#')
                {
                    //== "#업무#급함" 처럼 붙여 써도 각각 태그 조건으로 본다
                    List<string> tags = MemoTags.ParseInput(token);
                    for (int t = 0; t < tags.Count; t++)
                    {
                        query._tags.Add(tags[t]);
                    }
                }
                else
                {
                    query._words.Add(token);
                }
            }

            return query;
        }

        public bool Matches(MemoEntry entry)
        {
            if (entry == null)
            {
                return false;
            }

            for (int i = 0; i < _tags.Count; i++)
            {
                if (entry.HasTag(_tags[i]) == false)
                {
                    return false;
                }
            }

            for (int i = 0; i < _words.Count; i++)
            {
                if (ContainsWord(entry, _words[i]) == false)
                {
                    return false;
                }
            }

            return true;
        }

        #endregion

        #region Private Helpers

        private static bool ContainsWord(MemoEntry entry, string word)
        {
            if (entry.Text != null && entry.Text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            List<string> tags = entry.AllTags;
            for (int i = 0; i < tags.Count; i++)
            {
                if (tags[i].IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        #endregion
    }
}
