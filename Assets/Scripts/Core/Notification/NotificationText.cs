using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace DesktopSchedule.Core.Notification
{
    /// <summary>
    /// 메신저 알림 글을 사람이 읽을 글로 다듬습니다. 앱이 서식용으로 넣은 기호·보이지 않는 글자는 빼고 내용만 남깁니다.
    /// </summary>
    /// <remarks>
    /// <list type="number">
    /// <item>보이지 않는 서식 글자(방향 표시 U+2066~2069·200E/200F, 폭 없는 공백 200B, BOM 등)와 제어 글자를 뺍니다. 이모지를 잇는 ZWJ(200D)는 남깁니다.</item>
    /// <item>디스코드·슬랙 꼴: &lt;:이모지:123&gt; → :이모지:, &lt;#123&gt; → #채널, &lt;@123&gt; → @멘션, &lt;주소|글&gt; → 글, [글](주소) → 글.</item>
    /// <item>마크다운: **굵게**, __밑줄__, ~~취소~~, ||가림||, `코드`, ```블록```, 낱말을 감싼 *기울임*·_기울임_, 줄 앞의 # 제목·&gt; 인용, \ 이스케이프를 벗깁니다. snake_case 같은 낱말 안의 _ 는 둡니다.</item>
    /// <item>줄 앞의 - * • 목록표는 • 로 맞춥니다. 긴 주소는 "도메인/…" 으로 줄입니다.</item>
    /// <item>줄마다 앞뒤 공백과 겹친 공백을 지우고 빈 줄은 뺍니다.</item>
    /// </list>
    /// 글자를 고치기만 하고 내용을 지어내지 않습니다. 원문은 저장하지 않으므로(읽음 상태만 저장) 다듬은 글만 화면에 쓰입니다.
    /// </remarks>
    public static class NotificationText
    {
        #region Constants

        private const int UrlKeepLength = 32;

        private static readonly Regex CustomEmoji = new Regex(@"<a?:(\w{1,64}):\d+>", RegexOptions.Compiled);
        private static readonly Regex ChannelMention = new Regex(@"<#\d+>", RegexOptions.Compiled);
        private static readonly Regex UserMention = new Regex(@"<@[!&]?\d+>", RegexOptions.Compiled);
        private static readonly Regex SlackLabeled = new Regex(@"<(?:https?://|mailto:|[@#!])[^|>\s]*\|([^>]+)>", RegexOptions.Compiled);
        private static readonly Regex SlackBare = new Regex(@"<((?:https?://|mailto:)[^>\s]+)>", RegexOptions.Compiled);
        private static readonly Regex MaskedLink = new Regex(@"\[([^\]\n]+)\]\((?:https?://)[^)\s]+\)", RegexOptions.Compiled);
        private static readonly Regex CodeFence = new Regex(@"```[a-zA-Z0-9_+-]*\n?|```", RegexOptions.Compiled);
        private static readonly Regex Paired = new Regex(@"(\*\*|__|~~|\|\|)(?=\S)(.+?)(?<=\S)\1", RegexOptions.Compiled);
        private static readonly Regex InlineCode = new Regex(@"`([^`\n]+)`", RegexOptions.Compiled);
        private static readonly Regex Italic = new Regex(@"(?<![\w*_\\])([*_])(?=\S)(.+?)(?<=\S)\1(?![\w*_])", RegexOptions.Compiled);
        private static readonly Regex Escaped = new Regex(@"\\([*_~|`>#\[\]()\\-])", RegexOptions.Compiled);
        private static readonly Regex LongUrl = new Regex(@"https?://([^/\s]+)(/[^\s]*)?", RegexOptions.Compiled);
        private static readonly Regex Spaces = new Regex(@"[ \u00A0\u3000]{2,}", RegexOptions.Compiled);

        #endregion

        #region Public API

        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            string result = RemoveInvisible(text);
            result = CodeFence.Replace(result, string.Empty);
            result = CustomEmoji.Replace(result, ":$1:");
            result = ChannelMention.Replace(result, "#채널");
            result = UserMention.Replace(result, "@멘션");
            result = SlackLabeled.Replace(result, "$1");
            result = SlackBare.Replace(result, "$1");
            result = MaskedLink.Replace(result, "$1");

            //== **__굵은 밑줄__** 처럼 겹친 것은 바깥부터 벗겨지므로 더 이상 바뀌지 않을 때까지
            for (int i = 0; i < 4; i++)
            {
                string next = Paired.Replace(result, "$2");
                if (next == result)
                {
                    break;
                }

                result = next;
            }

            result = InlineCode.Replace(result, "$1");
            result = Italic.Replace(result, "$2");
            result = Escaped.Replace(result, "$1");
            result = LongUrl.Replace(result, ShortenUrl);
            return TidyLines(result);
        }

        /// <summary>앞에서부터 maxLines 줄, maxChars 글자까지. 잘랐으면 끝에 '…'.</summary>
        public static string Excerpt(string text, int maxLines, int maxChars)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            string[] lines = text.Split('\n');
            StringBuilder builder = new StringBuilder();
            bool isCut = lines.Length > maxLines;
            for (int i = 0; i < lines.Length && i < maxLines; i++)
            {
                if (i > 0)
                {
                    builder.Append('\n');
                }

                builder.Append(lines[i]);
            }

            if (builder.Length > maxChars)
            {
                builder.Length = maxChars;
                isCut = true;
            }

            return isCut ? builder.ToString().TrimEnd() + "…" : builder.ToString();
        }

        #endregion

        #region Private Helpers

        //== 서식(Cf)·제어(Cc) 글자를 뺀다. 줄바꿈과 이모지 잇기(ZWJ)는 남기고 탭은 공백으로
        private static string RemoveInvisible(string text)
        {
            StringBuilder builder = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\n' || c == '\u200D')
                {
                    builder.Append(c);
                    continue;
                }

                if (c == '\t')
                {
                    builder.Append(' ');
                    continue;
                }

                UnicodeCategory category = char.GetUnicodeCategory(c);
                if (category == UnicodeCategory.Format || category == UnicodeCategory.Control)
                {
                    continue;
                }

                builder.Append(c);
            }

            return builder.ToString();
        }

        private static string ShortenUrl(Match match)
        {
            string host = match.Groups[1].Value;
            string path = match.Groups[2].Value;
            if (host.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
            {
                host = host.Substring(4);
            }

            if (path.Length <= 1)
            {
                return host;
            }

            string full = host + path;
            return full.Length <= UrlKeepLength ? full : host + "/…";
        }

        //== 줄 앞뒤 공백, 겹친 공백, 빈 줄을 지우고 제목·인용 표시를 벗기며 목록표를 • 로
        private static string TidyLines(string text)
        {
            string[] lines = text.Replace("\r", string.Empty).Split('\n');
            StringBuilder builder = new StringBuilder(text.Length);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = Spaces.Replace(lines[i], " ").Trim();
                line = StripLinePrefix(line);
                if (line.Length == 0)
                {
                    continue;
                }

                if (builder.Length > 0)
                {
                    builder.Append('\n');
                }

                builder.Append(line);
            }

            return builder.ToString();
        }

        private static string StripLinePrefix(string line)
        {
            //== # 제목, > 인용(여러 번 겹칠 수 있음)
            bool isChanged = true;
            while (isChanged && line.Length > 0)
            {
                isChanged = false;
                if (line.StartsWith(">", StringComparison.Ordinal))
                {
                    line = line.Substring(1).TrimStart();
                    isChanged = true;
                }
                else if (line.StartsWith("#", StringComparison.Ordinal))
                {
                    int hashes = 0;
                    while (hashes < line.Length && hashes < 3 && line[hashes] == '#')
                    {
                        hashes++;
                    }

                    if (hashes < line.Length && line[hashes] == ' ')
                    {
                        line = line.Substring(hashes + 1).TrimStart();
                        isChanged = true;
                    }
                }
            }

            if (line.Length > 2 && (line[0] == '-' || line[0] == '*' || line[0] == '•') && line[1] == ' ')
            {
                line = "• " + line.Substring(2).TrimStart();
            }

            return line;
        }

        #endregion
    }
}
