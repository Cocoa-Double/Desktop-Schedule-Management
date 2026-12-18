using DesktopSchedule.Core.Common;
using UnityEngine;

namespace DesktopSchedule.UI.Settings
{
    /// <summary>
    /// 설정 창에서 단축키를 받는 동안의 상태와, Unity 키 코드를 Windows 가상 키로 바꾸는 표.
    /// </summary>
    /// <remarks>
    /// 받는 동안(IsActive) 전역 단축키는 멈춰야 한다. 그러지 않으면 지금 조합을 누르는 순간 그 동작(예: 빠른 입력)이 열린다.
    /// </remarks>
    public static class HotkeyCapture
    {
        #region Properties

        /// <summary>설정 창이 단축키 입력을 기다리는 중인지.</summary>
        public static bool IsActive { get; internal set; }

        #endregion

        #region Public API

        /// <summary>IMGUI 키 이벤트를 조합으로. 수식 키만 눌렀거나 모르는 키면 false.</summary>
        public static bool TryRead(Event current, out HotkeyBinding binding)
        {
            binding = HotkeyBinding.None;
            int key = ToVirtualKey(current.keyCode);
            if (key == 0)
            {
                return false;
            }

            //== Windows 에서 command 는 Win 키
            binding = new HotkeyBinding(current.control, current.alt, current.shift, current.command, key);
            return true;
        }

        public static int ToVirtualKey(KeyCode keyCode)
        {
            if (keyCode >= KeyCode.A && keyCode <= KeyCode.Z)
            {
                return 'A' + (keyCode - KeyCode.A);
            }

            if (keyCode >= KeyCode.Alpha0 && keyCode <= KeyCode.Alpha9)
            {
                return '0' + (keyCode - KeyCode.Alpha0);
            }

            if (keyCode >= KeyCode.Keypad0 && keyCode <= KeyCode.Keypad9)
            {
                return 0x60 + (keyCode - KeyCode.Keypad0);
            }

            if (keyCode >= KeyCode.F1 && keyCode <= KeyCode.F15)
            {
                return HotkeyBinding.VkF1 + (keyCode - KeyCode.F1);
            }

            switch (keyCode)
            {
                case KeyCode.Space: return 0x20;
                case KeyCode.Return: return 0x0D;
                case KeyCode.Tab: return 0x09;
                case KeyCode.PageUp: return 0x21;
                case KeyCode.PageDown: return 0x22;
                case KeyCode.End: return 0x23;
                case KeyCode.Home: return 0x24;
                case KeyCode.LeftArrow: return 0x25;
                case KeyCode.UpArrow: return 0x26;
                case KeyCode.RightArrow: return 0x27;
                case KeyCode.DownArrow: return 0x28;
                case KeyCode.Insert: return 0x2D;
                case KeyCode.Delete: return 0x2E;
                case KeyCode.Semicolon: return 0xBA;
                case KeyCode.Equals: return 0xBB;
                case KeyCode.Comma: return 0xBC;
                case KeyCode.Minus: return 0xBD;
                case KeyCode.Period: return 0xBE;
                case KeyCode.Slash: return 0xBF;
                case KeyCode.BackQuote: return 0xC0;
                case KeyCode.LeftBracket: return 0xDB;
                case KeyCode.Backslash: return 0xDC;
                case KeyCode.RightBracket: return 0xDD;
                case KeyCode.Quote: return 0xDE;
                default: return 0;
            }
        }

        #endregion
    }
}
