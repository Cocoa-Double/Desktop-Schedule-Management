using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DesktopSchedule.UI.Theme
{
    /// <summary>
    /// 입력 칸에 커서가 있는 동안 IME(한글·일본어·중국어 조합 입력)를 켭니다. 입력 칸이 있는 화면이 OnGUI 끝에서 Sync 를 부릅니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// IMGUI 입력 칸은 조합 중인 글자(예: ㅎ → 하 → 한)를 기존 입력 관리자(UnityEngine.Input)에서 받습니다.
    /// 그래서 Player Settings 의 Active Input Handling 이 Input System 만이면 조합 입력이 되지 않습니다. Both 로 두어야 합니다.
    /// 영어·유럽어·러시아어·태국어처럼 IME 없이 바로 치는 언어는 이와 관계없이 입력됩니다.
    /// </para>
    /// <para>
    /// 투명 바탕화면 창은 평소 키보드를 받지 않으므로, 입력 칸에 커서가 있을 때만 IME 를 켜고 나머지 때는 꺼 둡니다.
    /// </para>
    /// </remarks>
    public static class UiIme
    {
        #region Static Fields

        private static bool _isEnabled;
#if !ENABLE_LEGACY_INPUT_MANAGER
        private static bool _hasWarned;
#endif

        #endregion

        #region Public API

        /// <summary>지금 키보드 포커스가 있는 IMGUI 컨트롤(입력 칸)이 있으면 IME 를 켭니다. Repaint 때만 바꿉니다.</summary>
        public static void Sync()
        {
            if (Event.current == null || Event.current.type != EventType.Repaint)
            {
                return;
            }

            SetEnabled(GUIUtility.keyboardControl != 0);
        }

        /// <summary>입력 칸이 있던 화면을 닫을 때 부릅니다.</summary>
        public static void Disable()
        {
            SetEnabled(false);
        }

        #endregion

        #region Private Helpers

        private static void SetEnabled(bool isEnabled)
        {
            if (_isEnabled == isEnabled)
            {
                return;
            }

            _isEnabled = isEnabled;

#if ENABLE_LEGACY_INPUT_MANAGER
            Input.imeCompositionMode = isEnabled ? IMECompositionMode.On : IMECompositionMode.Auto;
#else
            if (isEnabled && _hasWarned == false)
            {
                _hasWarned = true;
                Debug.LogWarning("[UiIme] Active Input Handling 이 Input System 만이라 IMGUI 입력 칸에서 한글·일본어·중국어 조합 입력이 되지 않는다. Player Settings 에서 Both 로 바꿀 것.");
            }
#endif

#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                keyboard.SetIMEEnabled(isEnabled);
            }
#endif
        }

        #endregion
    }
}
