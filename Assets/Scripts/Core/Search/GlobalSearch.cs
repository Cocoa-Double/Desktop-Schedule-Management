using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Memo;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;

namespace DesktopSchedule.Core.Search
{
    /// <summary>
    /// 일정·할 일·메모를 한 번에 찾는다(대시보드 '찾기' 탭).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 띄어쓰기로 나눈 낱말을 모두 포함해야 맞다(AND, 대소문자 무시, 부분 일치).
    /// 일정은 제목·장소·메모, 할 일은 글에서 찾는다. #태그 낱말은 그 글자 그대로(# 포함) 들어 있어야 한다(빠른 입력은 일정 메모에 #태그를 남긴다).
    /// 메모는 메모 탭과 같은 규칙(MemoQuery: #태그는 정확히 같은 태그)을 쓴다.
    /// </para>
    /// <para>
    /// 순서: 일정은 오늘 이후 다가오는 순 다음에 지난 것은 최근 순, 할 일은 안 끝낸 것 먼저(저장소 순서), 메모는 저장소 순서(고정 먼저, 최근 순).
    /// 종류마다 MaxPerKind 개까지. 빈 검색어는 아무것도 찾지 않는다.
    /// </para>
    /// </remarks>
    public static class GlobalSearch
    {
        #region Constants

        public const int MaxPerKind = 30;

        private const int SnippetRadius = 18;

        private static readonly char[] Separators = { ' ', '\t', '\r', '\n', '\u3000' };

        #endregion

        #region Public API

        /// <param name="results">앞에서부터 덮어쓴다(먼저 비운다).</param>
        public static void Run(string queryText, IReadOnlyList<ScheduleEntry> schedules, IReadOnlyList<TodoEntry> todos, IReadOnlyList<MemoEntry> memos, DateTime now, List<SearchHit> results)
        {
            if (results == null)
            {
                throw new ArgumentNullException(nameof(results));
            }

            results.Clear();
            string[] words = Split(queryText);
            if (words.Length == 0)
            {
                return;
            }

            if (schedules != null)
            {
                AddSchedules(words, schedules, now, results);
            }

            if (todos != null)
            {
                AddTodos(words, todos, results);
            }

            if (memos != null)
            {
                AddMemos(queryText, words, memos, results);
            }
        }

        /// <summary>낱말들을 모두 포함하는지(대소문자 무시).</summary>
        public static bool ContainsAll(string text, string[] words)
        {
            if (string.IsNullOrEmpty(text))
            {
                return words.Length == 0;
            }

            for (int i = 0; i < words.Length; i++)
            {
                if (text.IndexOf(words[i], StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>처음 찾은 낱말 둘레 한 줄. 줄바꿈은 띄어쓰기로, 잘린 쪽에는 … 를 붙인다.</summary>
        public static string MakeSnippet(string text, string[] words)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            int index = -1;
            int length = 0;
            for (int i = 0; i < words.Length && index < 0; i++)
            {
                index = text.IndexOf(words[i], StringComparison.OrdinalIgnoreCase);
                length = words[i].Length;
            }

            if (index < 0)
            {
                index = 0;
                length = 0;
            }

            int start = Math.Max(0, index - SnippetRadius);
            int end = Math.Min(text.Length, index + length + SnippetRadius);
            string piece = text.Substring(start, end - start).Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ').Trim();
            return (start > 0 ? "…" : string.Empty) + piece + (end < text.Length ? "…" : string.Empty);
        }

        #endregion

        #region Private Helpers

        private static string[] Split(string queryText)
        {
            return string.IsNullOrWhiteSpace(queryText) ? Array.Empty<string>() : queryText.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
        }

        private static void AddSchedules(string[] words, IReadOnlyList<ScheduleEntry> schedules, DateTime now, List<SearchHit> results)
        {
            List<KeyValuePair<DateTime, ScheduleEntry>> upcoming = new List<KeyValuePair<DateTime, ScheduleEntry>>();
            List<KeyValuePair<DateTime, ScheduleEntry>> past = new List<KeyValuePair<DateTime, ScheduleEntry>>();
            DateTime today = now.Date;
            for (int i = 0; i < schedules.Count; i++)
            {
                ScheduleEntry entry = schedules[i];
                if (entry == null || ContainsAll((entry.Title ?? string.Empty) + "\n" + (entry.Location ?? string.Empty) + "\n" + (entry.Memo ?? string.Empty), words) == false)
                {
                    continue;
                }

                //== 반복이면 오늘 이후 다음 발생, 없으면(끝났거나 지난 일정) 시작 날
                if (ScheduleRecurrence.TryGetNextStart(entry, today, out DateTime next))
                {
                    upcoming.Add(new KeyValuePair<DateTime, ScheduleEntry>(next, entry));
                }
                else
                {
                    past.Add(new KeyValuePair<DateTime, ScheduleEntry>(entry.StartAt, entry));
                }
            }

            upcoming.Sort((a, b) => a.Key != b.Key ? a.Key.CompareTo(b.Key) : a.Value.Id.CompareTo(b.Value.Id));
            past.Sort((a, b) => a.Key != b.Key ? b.Key.CompareTo(a.Key) : a.Value.Id.CompareTo(b.Value.Id));

            int count = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                List<KeyValuePair<DateTime, ScheduleEntry>> list = pass == 0 ? upcoming : past;
                for (int i = 0; i < list.Count && count < MaxPerKind; i++, count++)
                {
                    ScheduleEntry entry = list[i].Value;
                    bool isInTitle = ContainsAll(entry.Title ?? string.Empty, words);
                    //== 장소에서 찾았으면 장소를, 아니면 메모에서 찾은 곳을 보인다
                    string snippet = isInTitle ? string.Empty : ContainsAll(entry.Location ?? string.Empty, words) ? entry.Location.Trim() : MakeSnippet(entry.Memo, words);
                    results.Add(new SearchHit(SearchKind.Schedule, entry.Id, entry.Title, snippet, list[i].Key));
                }
            }
        }

        private static void AddTodos(string[] words, IReadOnlyList<TodoEntry> todos, List<SearchHit> results)
        {
            int count = 0;
            for (int i = 0; i < todos.Count && count < MaxPerKind; i++)
            {
                TodoEntry entry = todos[i];
                if (entry == null || ContainsAll(entry.Text, words) == false)
                {
                    continue;
                }

                results.Add(new SearchHit(SearchKind.Todo, entry.Id, entry.OneLineText, string.Empty, entry.Due, entry.IsDone));
                count++;
            }
        }

        private static void AddMemos(string queryText, string[] words, IReadOnlyList<MemoEntry> memos, List<SearchHit> results)
        {
            MemoQuery query = MemoQuery.Parse(queryText);
            int count = 0;
            for (int i = 0; i < memos.Count && count < MaxPerKind; i++)
            {
                MemoEntry entry = memos[i];
                if (entry == null || query.Matches(entry) == false)
                {
                    continue;
                }

                results.Add(new SearchHit(SearchKind.Memo, entry.Id, FirstLine(entry.Text), MakeSnippet(entry.Text, words), entry.UpdatedAt));
                count++;
            }
        }

        //== 메모 제목. MemoEntry.Title 은 현지화 글에 기대므로 여기서는 본문 첫 줄만(비면 UI 가 채운다)
        private static string FirstLine(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            string trimmed = text.TrimStart();
            int lineEnd = trimmed.IndexOfAny(new[] { '\r', '\n' });
            return lineEnd >= 0 ? trimmed.Substring(0, lineEnd).TrimEnd() : trimmed.TrimEnd();
        }

        #endregion
    }
}
