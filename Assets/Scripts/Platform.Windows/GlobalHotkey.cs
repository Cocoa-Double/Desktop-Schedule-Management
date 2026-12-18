using System.Runtime.InteropServices;
using DesktopSchedule.Core.Common;

namespace DesktopSchedule.Platform.Windows
{
    /// <summary>
    /// 다른 앱을 쓰는 중에도 눌리는 전역 단축키(예: Ctrl+Alt+Space)를 감지합니다. 매 프레임 Poll 을 부릅니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// RegisterHotKey 는 창 메시지를 받아야 해서 Unity 창 메시지 루프에 손을 대야 하므로, 대신 GetAsyncKeyState 로 키 상태를 읽습니다.
    /// 다른 앱의 키 입력을 가로채지는 않습니다(그 앱에도 같은 키가 갑니다).
    /// </para>
    /// <para>
    /// 조합을 누른 뒤 모든 키에서 손을 떼는 순간에 한 번 true 를 돌려줍니다. 누르고 있는 동안 창을 앞으로 가져오면 Alt 가 메뉴를 여는 등 엉키기 때문입니다.
    /// Windows 가 아니면 늘 false 입니다.
    /// </para>
    /// </remarks>
    public sealed class GlobalHotkey
    {
        #region Constants

        public const int VkControl = 0x11;
        public const int VkAlt = 0x12;
        public const int VkShift = 0x10;
        public const int VkSpace = 0x20;
        public const int VkLeftWin = 0x5B;
        public const int VkRightWin = 0x5C;

        #endregion

        #region Fields

        private readonly bool _useControl;
        private readonly bool _useAlt;
        private readonly bool _useShift;
        private readonly bool _useWin;
        private readonly int _key;

        //== 조합이 눌렸고 아직 손을 떼지 않음
        private bool _isArmed;

        #endregion

        #region Initialization

        /// <param name="key">가상 키 코드. 예: VkSpace</param>
        public GlobalHotkey(bool useControl, bool useAlt, bool useShift, int key, bool useWin = false)
        {
            _useControl = useControl;
            _useAlt = useAlt;
            _useShift = useShift;
            _useWin = useWin;
            _key = key;
        }

        /// <summary>저장된 조합으로 만듭니다. 빈 조합이면 Poll 은 늘 false.</summary>
        public GlobalHotkey(HotkeyBinding binding) : this(binding.Control, binding.Alt, binding.Shift, binding.Key, binding.Win)
        {
        }

        #endregion

        #region Public API

        /// <summary>조합을 눌렀다가 다 뗀 프레임에만 true.</summary>
        public bool Poll()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (_key == 0)
            {
                return false;
            }

            bool isKeyDown = IsDown(_key);
            bool isComboDown = isKeyDown
                && IsDown(VkControl) == _useControl
                && IsDown(VkAlt) == _useAlt
                && IsDown(VkShift) == _useShift
                && IsWinDown() == _useWin;

            if (isComboDown)
            {
                _isArmed = true;
                return false;
            }

            if (_isArmed == false)
            {
                return false;
            }

            //== 조합 키를 하나라도 누르고 있으면 다 뗄 때까지 기다린다
            bool isAnyHeld = isKeyDown || (_useControl && IsDown(VkControl)) || (_useAlt && IsDown(VkAlt)) || (_useShift && IsDown(VkShift)) || (_useWin && IsWinDown());
            if (isAnyHeld)
            {
                return false;
            }

            _isArmed = false;
            return true;
#else
            return false;
#endif
        }

        #endregion

        #region Native

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private static bool IsDown(int virtualKey)
        {
            return (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
        }

        private static bool IsWinDown()
        {
            return IsDown(VkLeftWin) || IsDown(VkRightWin);
        }

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int virtualKey);
#endif

        #endregion
    }
}
