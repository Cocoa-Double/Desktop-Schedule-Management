using System;
using System.Globalization;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// 일정 색 목록. 구글 캘린더의 일정 색 11가지와 같은 색이라 구글에 올릴 때 colorId 로 그대로 바뀐다.
    /// </summary>
    /// <remarks>
    /// 저장 파일에는 Id(글)로 남으므로 Id 는 바꾸지 않는다. 빈 Id 는 기본색(앱의 파란색)이다.
    /// iCalendar(.ics)로 주고받을 때는 COLOR(RFC 7986, CSS 색 이름)를 쓴다.
    /// 화면 이름은 문구 키 "schedule.color.{Id}" 다.
    /// </remarks>
    public static class ScheduleColors
    {
        #region Static

        /// <summary>고를 수 있는 색. 0번이 기본색.</summary>
        public static readonly Swatch[] All =
        {
            new Swatch(string.Empty, 0x3A8EDB, null, null, false),
            new Swatch("tomato", 0xD50000, "11", "red", false),
            new Swatch("flamingo", 0xE67C73, "4", "salmon", false),
            new Swatch("tangerine", 0xF4511E, "6", "orangered", false),
            new Swatch("banana", 0xF6BF26, "5", "gold", true),
            new Swatch("sage", 0x33B679, "2", "mediumseagreen", false),
            new Swatch("basil", 0x0B8043, "10", "green", false),
            new Swatch("peacock", 0x039BE5, "7", "deepskyblue", false),
            new Swatch("blueberry", 0x3F51B5, "9", "royalblue", false),
            new Swatch("lavender", 0x7986CB, "1", "mediumpurple", false),
            new Swatch("grape", 0x8E24AA, "3", "purple", false),
            new Swatch("graphite", 0x616161, "8", "dimgray", false)
        };

        #endregion

        #region Public API

        /// <summary>Id 의 색. 없는 Id(빈 글 포함)는 기본색.</summary>
        public static Swatch Get(string id)
        {
            int index = IndexOf(id);
            return All[index < 0 ? 0 : index];
        }

        /// <summary>목록에서의 번호. 빈 글은 0, 없는 Id 는 -1.</summary>
        public static int IndexOf(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return 0;
            }

            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>CSS 색 이름(.ics 의 COLOR)에 맞는 Id. 없으면 null.</summary>
        public static string FromCssName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            string trimmed = name.Trim();
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].CssName != null && string.Equals(All[i].CssName, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return All[i].Id;
                }
            }

            return null;
        }

        #endregion

        #region Nested Types

        /// <summary>색 하나. Rgb 는 0xRRGGBB, GoogleColorId 는 구글 캘린더 일정 색 번호(기본색이면 null).</summary>
        public readonly struct Swatch
        {
            public readonly string Id;
            public readonly int Rgb;
            public readonly string GoogleColorId;
            public readonly string CssName;

            //== 밝은 색이라 위에 쓸 글자를 진하게 해야 하는지
            public readonly bool IsLight;

            public Swatch(string id, int rgb, string googleColorId, string cssName, bool isLight)
            {
                Id = id;
                Rgb = rgb;
                GoogleColorId = googleColorId;
                CssName = cssName;
                IsLight = isLight;
            }

            /// <summary>"#RRGGBB"(리치 텍스트 색 태그용).</summary>
            public string Hex
            {
                get { return "#" + Rgb.ToString("X6", CultureInfo.InvariantCulture); }
            }
        }

        #endregion
    }
}
