using UnityEngine;

namespace DesktopSchedule.UI.Theme
{
    /// <summary>
    /// 입력 칸의 Enter 를 앱 전체에서 같은 규칙으로 받습니다. 한 줄 칸은 Enter = 저장(보내기), 여러 줄 칸은 Enter = 저장, Shift·Alt+Enter = 줄바꿈.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 칸마다 하나씩 만들어 두고, 그 칸을 그리기 전에 매 이벤트 TryConsume 을 부릅니다. true 면 저장할 차례입니다(이벤트는 이미 먹었음).
    /// 저장 같은 상태 변경은 DeferredActions 로 미뤄 Layout 과 컨트롤 수가 어긋나지 않게 합니다.
    /// </para>
    /// <para>
    /// 한 번의 Enter 는 키 이벤트(Return)와 글자 이벤트('\n') 둘로 옵니다. 글자 이벤트까지 삼켜야 칸에 줄바꿈이 남지 않습니다.
    /// IME 조합 중의 Enter 는 조합 확정이므로 넘깁니다. 줄바꿈은 이벤트를 줄바꿈 글자 이벤트로 바꿔 칸이 직접 넣게 해, 커서가 보통 타자처럼 움직입니다.
    /// </para>
    /// </remarks>
    public sealed class UiEnterKey
    {
        #region Fields

        private bool _isCharPending;

        #endregion

        #region Public API

        /// <summary>
        /// 이름이 controlName 인 칸에 초점이 있고 Enter 를 눌렀으면 이벤트를 먹고 true. allowsNewline 이면 Shift·Alt+Enter 는 줄바꿈으로 넘기고 false.
        /// </summary>
        public bool TryConsume(string controlName, bool allowsNewline = false)
        {
            Event current = Event.current;
            if (current == null || current.type != EventType.KeyDown)
            {
                return false;
            }

            bool isEnterKey = current.keyCode == KeyCode.Return || current.keyCode == KeyCode.KeypadEnter;
            bool isEnterChar = current.keyCode == KeyCode.None && (current.character == '\n' || current.character == '\r');
            if (isEnterKey == false && isEnterChar == false)
            {
                //== 다른 키가 오면 삼킬 글자 이벤트는 오지 않는 것으로 본다
                if (current.keyCode != KeyCode.None)
                {
                    _isCharPending = false;
                }

                return false;
            }

            if (GUI.GetNameOfFocusedControl() != controlName)
            {
                return false;
            }

            //== 방금 처리한 Enter 의 글자 이벤트
            if (isEnterChar && _isCharPending)
            {
                _isCharPending = false;
                current.Use();
                return false;
            }

#if ENABLE_LEGACY_INPUT_MANAGER
            if (isEnterKey && string.IsNullOrEmpty(Input.compositionString) == false)
            {
                return false;
            }
#endif

            if (isEnterChar)
            {
                //== 키 이벤트 없이 글자만 온 경우(드묾): 줄바꿈을 막기만 한다
                current.Use();
                return false;
            }

            _isCharPending = true;
            if (allowsNewline && (current.shift || current.alt))
            {
                current.keyCode = KeyCode.None;
                current.character = '\n';
                current.modifiers = EventModifiers.None;
                return false;
            }

            current.Use();
            return true;
        }

        #endregion
    }
}
