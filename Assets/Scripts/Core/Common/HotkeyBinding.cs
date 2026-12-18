using System;
using System.Collections.Generic;
using System.Text;

namespace DesktopSchedule.Core.Common
{
    /// <summary>
    /// 전역 단축키 조합 하나(수식 키 + 키 하나). 키는 Windows 가상 키 코드(VK)로 담는다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 저장은 "Ctrl+Alt+Space" 같은 글로 한다(ToString / TryParse). 빈 글은 '없음'이다.
    /// 다른 앱의 입력을 가로채지 않으므로 평소 타자와 겹치지 않게, F 키가 아니면 Ctrl·Alt·Win 중 하나는 있어야 쓸 수 있다(IsUsable).
    /// </para>
    /// </remarks>
    public readonly struct HotkeyBinding : IEquatable<HotkeyBinding>
    {
        #region Constants

        public const int VkF1 = 0x70;
        public const int VkF24 = 0x87;

        private static readonly Dictionary<int, string> Names = BuildNames();
        private static readonly Dictionary<string, int> Keys = BuildKeys();

        #endregion

        #region Fields

        public readonly bool Control;

        public readonly bool Alt;

        public readonly bool Shift;

        public readonly bool Win;

        //== 가상 키 코드. 0 이면 없음
        public readonly int Key;

        #endregion

        #region Initialization

        public HotkeyBinding(bool control, bool alt, bool shift, bool win, int key)
        {
            Control = control;
            Alt = alt;
            Shift = shift;
            Win = win;
            Key = key;
        }

        #endregion

        #region Properties

        public static HotkeyBinding None
        {
            get { return default; }
        }

        public bool IsEmpty
        {
            get { return Key == 0; }
        }

        /// <summary>쓸 수 있는 조합인지. 이름 있는 키여야 하고, F 키가 아니면 Ctrl·Alt·Win 중 하나가 있어야 한다.</summary>
        public bool IsUsable
        {
            get
            {
                if (IsEmpty || Names.ContainsKey(Key) == false)
                {
                    return false;
                }

                bool isFunctionKey = Key >= VkF1 && Key <= VkF24;
                return isFunctionKey || Control || Alt || Win;
            }
        }

        #endregion

        #region Public API

        /// <summary>"Ctrl+Alt+Space" 형식. 비었으면 빈 글.</summary>
        public override string ToString()
        {
            if (IsEmpty)
            {
                return string.Empty;
            }

            StringBuilder builder = new StringBuilder();
            if (Control)
            {
                builder.Append("Ctrl+");
            }

            if (Alt)
            {
                builder.Append("Alt+");
            }

            if (Shift)
            {
                builder.Append("Shift+");
            }

            if (Win)
            {
                builder.Append("Win+");
            }

            builder.Append(GetKeyName(Key));
            return builder.ToString();
        }

        /// <summary>ToString 의 글을 읽는다. 빈 글은 None 으로 true. 대소문자·띄어쓰기는 무시한다.</summary>
        public static bool TryParse(string text, out HotkeyBinding binding)
        {
            binding = None;
            if (string.IsNullOrWhiteSpace(text))
            {
                return true;
            }

            bool control = false;
            bool alt = false;
            bool shift = false;
            bool win = false;
            int key = 0;
            string[] parts = text.Split('+');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i].Trim().ToUpperInvariant();
                switch (part)
                {
                    case "CTRL":
                    case "CONTROL":
                        control = true;
                        continue;
                    case "ALT":
                        alt = true;
                        continue;
                    case "SHIFT":
                        shift = true;
                        continue;
                    case "WIN":
                        win = true;
                        continue;
                }

                if (key != 0 || Keys.TryGetValue(part, out key) == false)
                {
                    return false;
                }
            }

            if (key == 0)
            {
                return false;
            }

            binding = new HotkeyBinding(control, alt, shift, win, key);
            return true;
        }

        /// <summary>가상 키 이름. 모르는 키면 "0x41" 같은 글.</summary>
        public static string GetKeyName(int key)
        {
            return Names.TryGetValue(key, out string name) ? name : "0x" + key.ToString("X2");
        }

        public bool Equals(HotkeyBinding other)
        {
            return Control == other.Control && Alt == other.Alt && Shift == other.Shift && Win == other.Win && Key == other.Key;
        }

        public override bool Equals(object obj)
        {
            return obj is HotkeyBinding other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Key * 16 + (Control ? 1 : 0) + (Alt ? 2 : 0) + (Shift ? 4 : 0) + (Win ? 8 : 0);
        }

        public static bool operator ==(HotkeyBinding a, HotkeyBinding b)
        {
            return a.Equals(b);
        }

        public static bool operator !=(HotkeyBinding a, HotkeyBinding b)
        {
            return a.Equals(b) == false;
        }

        #endregion

        #region Private Helpers

        private static Dictionary<int, string> BuildNames()
        {
            Dictionary<int, string> names = new Dictionary<int, string>
            {
                { 0x20, "Space" }, { 0x0D, "Enter" }, { 0x09, "Tab" },
                { 0x21, "PageUp" }, { 0x22, "PageDown" }, { 0x23, "End" }, { 0x24, "Home" },
                { 0x25, "Left" }, { 0x26, "Up" }, { 0x27, "Right" }, { 0x28, "Down" },
                { 0x2D, "Insert" }, { 0x2E, "Delete" },
                { 0xBA, ";" }, { 0xBB, "=" }, { 0xBC, "," }, { 0xBD, "-" }, { 0xBE, "." }, { 0xBF, "/" }, { 0xC0, "`" },
                { 0xDB, "[" }, { 0xDC, "\\" }, { 0xDD, "]" }, { 0xDE, "'" }
            };

            for (int c = 'A'; c <= 'Z'; c++)
            {
                names[c] = ((char)c).ToString();
            }

            for (int d = 0; d <= 9; d++)
            {
                names['0' + d] = d.ToString();
                names[0x60 + d] = "Num" + d;
            }

            for (int f = 0; f < 24; f++)
            {
                names[VkF1 + f] = "F" + (f + 1);
            }

            return names;
        }

        private static Dictionary<string, int> BuildKeys()
        {
            Dictionary<string, int> keys = new Dictionary<string, int>();
            foreach (KeyValuePair<int, string> pair in BuildNames())
            {
                keys[pair.Value.ToUpperInvariant()] = pair.Key;
            }

            //== '+' 는 구분자라 "=" 키 이름을 대신 쓴다. 흔한 다른 이름도 받는다
            keys["SPACEBAR"] = 0x20;
            keys["RETURN"] = 0x0D;
            keys["DEL"] = 0x2E;
            return keys;
        }

        #endregion
    }
}
