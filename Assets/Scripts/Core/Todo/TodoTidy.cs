using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using DesktopSchedule.Core.Notification;

namespace DesktopSchedule.Core.Todo
{
    /// <summary>
    /// AI 없이 이 PC 안에서 하는 기본 정리. 메신저에서 복사한 글·메모를 할 일 한 줄씩(앞에 "12/24 15:00" 같은 기한)으로 바꿉니다.
    /// 설치·가입·결제 없이 누구나 쓰는 기본값이며, 글은 밖으로 나가지 않습니다.
    /// </summary>
    /// <remarks>
    /// <list type="number">
    /// <item>메신저 꼴을 벗깁니다: 카카오톡 PC 복사("[이름] [오후 3:12] 내용"), 카카오톡 내보내기("2026. 12. 20. 오후 3:12, 이름 : 내용"), "이름 [3:12 PM]" 머리 줄, 날짜 구분선("--- 2026년 12월 20일 ---"), 시각만 있는 줄.</item>
    /// <item>할 일이 아닌 줄을 뺍니다: 주소만 있는 줄, 인사·맞장구(안녕하세요, 감사합니다, 넵, ㅋㅋ, 👍 …), "사진"·"이모티콘"·"삭제된 메시지입니다".</item>
    /// <item>서식 기호를 벗기고(NotificationText.Clean) 문장 끝(. ! ? 뒤 공백)에서도 나눈 뒤, 인사로 시작한 문장은 뺍니다. 숫자 뒤의 점("12. 24.")에서는 나누지 않습니다.</item>
    /// <item>나머지는 할 일 입력과 같은 규칙(TodoSplitter → TodoInput)으로 나누고 기한을 읽어, 기한을 줄 앞에 적습니다.</item>
    /// <item>같은 할 일은 하나만 두고, 끝의 마침표·물결표를 지우며, 최대 AiTodoFormat.MaxItems 개까지.</item>
    /// </list>
    /// 지어내지 않고 지우고 나누기만 합니다. 결과는 입력 칸에 넣을 뿐 저장하지 않으며, 사용자가 확인한 뒤 Enter 로 넣습니다.
    /// </remarks>
    public static class TodoTidy
    {
        #region Constants

        private const string Clock = @"(?:(?:오전|오후|AM|PM|am|pm)\s*)?\d{1,2}:\d{2}(?::\d{2})?(?:\s*(?:AM|PM|am|pm))?";

        private static readonly Regex KakaoCopyHeader = new Regex(@"^\[[^\[\]\n]{1,40}\]\s*\[\s*" + Clock + @"\s*\]\s*", RegexOptions.Compiled);
        private static readonly Regex KakaoExportHeader = new Regex(@"^\d{4}\.\s*\d{1,2}\.\s*\d{1,2}\.?\s*" + Clock + @"\s*,\s*[^:\n]{1,40}?\s:\s*", RegexOptions.Compiled);
        private static readonly Regex NameTimeLine = new Regex(@"^[^\[\]\n]{1,40}?\s*\[\s*" + Clock + @"\s*\]\s*$", RegexOptions.Compiled);
        private static readonly Regex ClockOnlyLine = new Regex(@"^\[?\s*" + Clock + @"\s*\]?$", RegexOptions.Compiled);
        private static readonly Regex DividerLine = new Regex(@"^[-=_~─━]{3,}.*[-=_~─━]{3,}$|^[-=_~─━]{3,}$", RegexOptions.Compiled);
        private static readonly Regex UrlOnlyLine = new Regex(@"^<?(?:https?://|www\.)\S+>?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex LaughOnly = new Regex(@"^[ㅋㅎㅠㅜㅇㄱㄴㅏ]+$", RegexOptions.Compiled);

        //== 줄·문장 전체가 이것이면 할 일이 아니다(끝의 기호·이모지를 지운 뒤 소문자로 비교)
        private static readonly HashSet<string> Chatter = new HashSet<string>(StringComparer.Ordinal)
        {
            "안녕하세요", "안녕하십니까", "안녕", "감사합니다", "고맙습니다", "감사해요", "고마워요", "고마워", "감사", "수고하셨습니다", "수고하세요", "수고하셨어요", "수고 많으셨습니다",
            "넵", "네", "넹", "예", "응", "웅", "ㅇㅇ", "ㅇㅋ", "오케이", "오키", "좋아요", "좋습니다", "알겠습니다", "알겠어요", "알겠어", "확인했습니다", "확인했어요", "확인", "확인요",
            "넵 알겠습니다", "네 알겠습니다", "넵 감사합니다", "네 감사합니다", "넵넵", "네네", "죄송합니다", "실례합니다", "잘 부탁드립니다", "좋은 아침입니다", "좋은 하루 되세요",
            "사진", "동영상", "이모티콘", "파일", "삭제된 메시지입니다", "메시지가 삭제되었습니다",
            "hi", "hello", "hey", "thanks", "thank you", "thx", "ty", "ok", "okay", "k", "got it", "sure", "sounds good", "noted", "lgtm", "yes", "yep", "no problem", "np",
            "こんにちは", "おはようございます", "ありがとうございます", "ありがとう", "了解です", "了解しました", "承知しました", "お疲れ様です", "よろしくお願いします"
        };

        //== 이것으로 시작한 문장은 인사로 보고 뺀다
        private static readonly string[] GreetingPrefixes = { "안녕하세요", "안녕하십니까", "좋은 아침", "수고하십니다", "수고 많으십니다", "hi ", "hello ", "hey ", "good morning", "お疲れ様です" };

        //== 인사 뒤에 이만큼 이하가 남으면(호칭 등) 인사 문장으로 본다
        private const int ShortTail = 12;

        private const string TrailingTrim = ".。~～!！ \u3000";

        #endregion

        #region Public API

        /// <summary>text 를 정리해 입력 칸에 넣을 줄을 lines 에 채웁니다(먼저 비움). now 는 '내일' 같은 말의 기준.</summary>
        public static void Tidy(string text, DateTime now, List<string> lines)
        {
            if (lines == null)
            {
                throw new ArgumentNullException(nameof(lines));
            }

            lines.Clear();
            if (string.IsNullOrWhiteSpace(text))
            {
                return;
            }

            string kept = KeepTaskLines(text);
            string cleaned = NotificationText.Clean(kept);
            List<string> parts = TodoSplitter.Split(SplitSentences(cleaned));
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < parts.Count && lines.Count < AiTodoFormat.MaxItems; i++)
            {
                string part = StripGreeting(parts[i].Trim()).TrimEnd(TrailingTrim.ToCharArray());
                if (part.Length == 0 || IsChatter(part))
                {
                    continue;
                }

                TodoEntry entry = TodoInput.CreateOne(part, now, null);
                string body = (entry.Text ?? string.Empty).Trim().TrimEnd(TrailingTrim.ToCharArray());
                if (body.Length == 0 || IsChatter(body))
                {
                    continue;
                }

                string line = entry.Due.HasValue ? AiTodoFormat.FormatDue(entry.Due.Value, entry.DueTime) + " " + body : body;
                if (seen.Add(Collapse(line)))
                {
                    lines.Add(line);
                }
            }
        }

        /// <summary>Tidy 결과를 새 목록으로.</summary>
        public static List<string> Tidy(string text, DateTime now)
        {
            List<string> lines = new List<string>();
            Tidy(text, now, lines);
            return lines;
        }

        #endregion

        #region Private Helpers

        //== 메신저 머리·구분선·시각·주소만 있는 줄을 빼고 내용만 남긴다
        private static string KeepTaskLines(string text)
        {
            string[] raw = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            StringBuilder builder = new StringBuilder(text.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                string line = raw[i].Trim();
                if (line.Length == 0 || DividerLine.IsMatch(line) || ClockOnlyLine.IsMatch(line) || NameTimeLine.IsMatch(line) || UrlOnlyLine.IsMatch(line))
                {
                    continue;
                }

                line = KakaoCopyHeader.Replace(line, string.Empty);
                line = KakaoExportHeader.Replace(line, string.Empty).Trim();
                if (line.Length == 0 || UrlOnlyLine.IsMatch(line))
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

        //== ". ", "! ", "? " 뒤에서 줄을 나눈다. 숫자 뒤의 점(12. 24.)과 줄 끝은 그대로
        private static string SplitSentences(string text)
        {
            StringBuilder builder = new StringBuilder(text.Length + 8);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                builder.Append(c);
                bool isEnd = c == '.' || c == '!' || c == '?' || c == '。' || c == '！' || c == '？';
                if (isEnd == false || i + 1 >= text.Length || text[i + 1] != ' ')
                {
                    continue;
                }

                char before = i > 0 ? text[i - 1] : ' ';
                if (char.IsDigit(before) || before == '.' || before == ' ')
                {
                    continue;
                }

                builder.Append('\n');
                i++;
            }

            return builder.ToString();
        }

        private static bool IsChatter(string text)
        {
            string core = StripDecoration(text).ToLowerInvariant();
            if (core.Length == 0 || LaughOnly.IsMatch(core) || Chatter.Contains(core))
            {
                return true;
            }

            for (int i = 0; i < GreetingPrefixes.Length; i++)
            {
                if (core.StartsWith(GreetingPrefixes[i].Trim(), StringComparison.Ordinal) && core.Length <= GreetingPrefixes[i].Length + ShortTail)
                {
                    return true;
                }
            }

            return false;
        }

        //== "안녕하세요, 내일까지 보고서 부탁드려요" → 인사를 떼고 "내일까지 보고서 부탁드려요". 짧은 꼬리(호칭 등)만 남으면 그대로 두어 IsChatter 가 뺀다
        private static string StripGreeting(string part)
        {
            for (int i = 0; i < GreetingPrefixes.Length; i++)
            {
                string prefix = GreetingPrefixes[i];
                if (part.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == false)
                {
                    continue;
                }

                string rest = part.Substring(prefix.Length).TrimStart(' ', ',', '，', '.', '!', '~', '、');
                return rest.Length > ShortTail ? rest : part;
            }

            return part;
        }

        //== 끝(과 앞)의 문장 부호·이모지·ㅎㅎ 를 지운 핵심 글. 비교용
        private static string StripDecoration(string text)
        {
            StringBuilder builder = new StringBuilder(text.Length);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsLetterOrDigit(c) || c == ' ')
                {
                    builder.Append(c);
                }
            }

            string result = Regex.Replace(builder.ToString(), @"\s{2,}", " ").Trim();

            //== "감사합니다ㅎㅎ", "넵ㅋㅋ" 처럼 웃음 글자가 붙은 것
            return result.TrimEnd('ㅋ', 'ㅎ', 'ㅠ', 'ㅜ', ' ');
        }

        private static string Collapse(string text)
        {
            return Regex.Replace(text, @"\s+", " ").Trim();
        }

        #endregion
    }
}
