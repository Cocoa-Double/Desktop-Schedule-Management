using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DesktopSchedule.Core.Memo
{
    /// <summary>메모 내보내기 형식.</summary>
    public enum MemoExportFormat
    {
        Markdown = 0,
        PlainText = 1
    }

    /// <summary>
    /// 메모 목록을 한 파일 내용으로 만든다(메모 탭의 내보내기). 파일 쓰기는 Data 쪽이 한다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 마크다운: 메모마다 "## 제목", 한 줄 정보(고친 시각·태그·고정), 본문, 구분선. 본문 첫 줄은 제목이므로 본문에서 뺀다.
    /// 텍스트: 메모마다 "■ 제목", "[시각] #태그", 본문, 빈 줄.
    /// </para>
    /// <para>
    /// 맨 위 제목 줄(title)은 부르는 쪽이 현재 언어로 넘긴다. 시각은 문화권에 기대지 않는 yyyy-MM-dd HH:mm 로 쓴다.
    /// 제목이 비면 untitled 를 쓴다.
    /// </para>
    /// </remarks>
    public static class MemoExporter
    {
        #region Constants

        private const string TimeFormat = "yyyy-MM-dd HH:mm";

        #endregion

        #region Public API

        public static string Export(IReadOnlyList<MemoEntry> memos, MemoExportFormat format, string title, string untitled, DateTime now)
        {
            StringBuilder builder = new StringBuilder();
            string stamp = now.ToString(TimeFormat, CultureInfo.InvariantCulture);
            int count = memos != null ? memos.Count : 0;
            if (format == MemoExportFormat.Markdown)
            {
                builder.Append("# ").Append(title).Append('\n').Append('\n');
                builder.Append("> ").Append(stamp).Append(" · ").Append(count).Append('\n').Append('\n');
            }
            else
            {
                builder.Append(title).Append('\n');
                builder.Append(stamp).Append(" · ").Append(count).Append('\n').Append('\n');
            }

            for (int i = 0; i < count; i++)
            {
                MemoEntry memo = memos[i];
                if (memo == null)
                {
                    continue;
                }

                SplitTitle(memo.Text, out string memoTitle, out string body);
                if (string.IsNullOrEmpty(memoTitle))
                {
                    memoTitle = untitled;
                }

                string time = memo.UpdatedAt.ToString(TimeFormat, CultureInfo.InvariantCulture);
                string tags = FormatTags(memo.AllTags);
                if (format == MemoExportFormat.Markdown)
                {
                    builder.Append("## ").Append(memo.IsPinned ? "📌 " : string.Empty).Append(memoTitle).Append('\n').Append('\n');
                    builder.Append("_").Append(time).Append(tags.Length > 0 ? " · " + tags : string.Empty).Append("_\n\n");
                    if (body.Length > 0)
                    {
                        builder.Append(body).Append('\n').Append('\n');
                    }

                    builder.Append("---\n\n");
                }
                else
                {
                    builder.Append("■ ").Append(memoTitle).Append('\n');
                    builder.Append('[').Append(time).Append(']').Append(tags.Length > 0 ? " " + tags : string.Empty).Append('\n');
                    if (body.Length > 0)
                    {
                        builder.Append(body).Append('\n');
                    }

                    builder.Append('\n');
                }
            }

            return builder.ToString();
        }

        /// <summary>형식의 파일 확장자(점 포함).</summary>
        public static string GetExtension(MemoExportFormat format)
        {
            return format == MemoExportFormat.Markdown ? ".md" : ".txt";
        }

        #endregion

        #region Private Helpers

        //== 첫 줄 = 제목, 나머지 = 본문(앞뒤 빈 줄 정리, 줄바꿈은 \n 으로)
        private static void SplitTitle(string text, out string title, out string body)
        {
            string normalized = (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Trim();
            int lineEnd = normalized.IndexOf('\n');
            if (lineEnd < 0)
            {
                title = normalized;
                body = string.Empty;
                return;
            }

            title = normalized.Substring(0, lineEnd).Trim();
            body = normalized.Substring(lineEnd + 1).Trim('\n');
        }

        private static string FormatTags(List<string> tags)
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
    }
}
