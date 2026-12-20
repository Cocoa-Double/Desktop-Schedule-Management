using System.Collections.Generic;
using System.Text;

namespace DesktopSchedule.Core.Common
{
    /// <summary>
    /// 트레이 아이콘 툴팁 글 만들기. Windows 는 127 자까지만 보이므로 넘치면 가장 긴 줄부터 줄여 맞춘다.
    /// </summary>
    public static class TrayTooltip
    {
        #region Constants

        public const int MaxLength = 127;
        private const string Ellipsis = "…";

        #endregion

        #region Public API

        /// <summary>빈 줄은 빼고 줄바꿈으로 잇는다. 넘치면 가장 긴 줄 끝을 '…' 로 줄인다.</summary>
        public static string Compose(IReadOnlyList<string> lines, int maxLength = MaxLength)
        {
            List<string> kept = new List<string>();
            if (lines != null)
            {
                for (int i = 0; i < lines.Count; i++)
                {
                    if (string.IsNullOrEmpty(lines[i]) == false)
                    {
                        kept.Add(lines[i]);
                    }
                }
            }

            int total = Length(kept);
            while (total > maxLength && kept.Count > 0)
            {
                int longest = 0;
                for (int i = 1; i < kept.Count; i++)
                {
                    if (kept[i].Length > kept[longest].Length)
                    {
                        longest = i;
                    }
                }

                string line = kept[longest];
                int keep = line.Length - (total - maxLength) - Ellipsis.Length;
                if (keep <= 0)
                {
                    //== 이 줄을 다 줄여도 모자라면 줄째 뺀다
                    kept.RemoveAt(longest);
                }
                else
                {
                    kept[longest] = line.Substring(0, keep) + Ellipsis;
                }

                total = Length(kept);
            }

            StringBuilder builder = new StringBuilder(total);
            for (int i = 0; i < kept.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append('\n');
                }

                builder.Append(kept[i]);
            }

            return builder.ToString();
        }

        #endregion

        #region Private Helpers

        private static int Length(List<string> lines)
        {
            int total = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                total += lines[i].Length + (i > 0 ? 1 : 0);
            }

            return total;
        }

        #endregion
    }
}
