using System;
using DesktopSchedule.Core.Common;
using DesktopSchedule.UI.Dashboard;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Quit
{
    /// <summary>
    /// 처음 트레이로 보낼 때 한 번 띄우는 안내 창. 어디를 누르면 다시 나오는지 알려 주고, [숨기기] / [취소] 를 고릅니다.
    /// </summary>
    /// <remarks>
    /// 고른 결과는 Open 에 넘긴 콜백으로 돌려줍니다(true = 숨기기). Esc 는 취소입니다. 한 번만 보일지는 앱이 정합니다.
    /// 종료 확인 창과 같은 깊이로 다른 창보다 위에 그립니다. 같은 오브젝트의 ScreenPanelHitTester 가 열린 동안 클릭을 받게 합니다.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class TrayHintView : MonoBehaviour, IScreenPanel
    {
        #region Constants

        private const int GuiDepth = -65;

        #endregion

        #region Fields

        [Tooltip("글자 크기(UI 크기 1배 기준).")]
        [SerializeField]
        private int _fontSize = 14;

        [Tooltip("창 너비(UI 크기 1배 기준, 픽셀). 높이는 내용에 맞춥니다.")]
        [SerializeField]
        private float _width = 440f;

        private readonly DeferredActions _deferred = new DeferredActions();
        private bool _isOpen;
        private string _body;
        private Action<bool> _onChosen;
        private readonly UiModalWindow _window = new UiModalWindow();
        private UiStyles _styles;

        #endregion

        #region Properties

        public bool IsOpen
        {
            get { return _isOpen; }
        }

        #endregion

        #region Unity Events

        private void OnGUI()
        {
            //== 열기도 미뤄 두므로 닫혀 있을 때도 먼저 실행해야 열린다
            _deferred.RunOnLayout();
            if (_isOpen == false)
            {
                return;
            }

            GUI.depth = GuiDepth;
            _styles = UiStyles.Get(_fontSize);
            _styles.Begin();

            Event current = Event.current;
            if (current.type == EventType.KeyDown && (current.keyCode == KeyCode.Escape || current.keyCode == KeyCode.Return || current.keyCode == KeyCode.KeypadEnter))
            {
                bool isHide = current.keyCode != KeyCode.Escape;
                current.Use();
                Choose(isHide);
                return;
            }

            UpdateRect();
            DrawWindow();
        }

        #endregion

        #region Public API

        /// <summary>안내를 엽니다. 고르면 닫히고 onChosen(숨기기면 true)을 부릅니다.</summary>
        /// <param name="hotkeyLabel">다시 불러낼 단축키 글(예: "Ctrl+Alt+D"). 비우면 단축키 안내를 뺍니다.</param>
        public void Open(string hotkeyLabel, Action<bool> onChosen)
        {
            _deferred.Add(() =>
            {
                _isOpen = true;
                _onChosen = onChosen;
                _body = Texts.Get("tray_hint.body");
                if (string.IsNullOrEmpty(hotkeyLabel) == false)
                {
                    _body += "\n" + Texts.Format("tray_hint.hotkey", hotkeyLabel);
                }
            });
        }

        public bool ContainsScreenPoint(Vector2 screenPosition)
        {
            return _isOpen && _window.Contains(screenPosition);
        }

        #endregion

        #region Private Helpers

        private void UpdateRect()
        {
            UiStyles s = _styles;
            float textWidth = UiModalWindow.InnerWidth(s, _width);
            float height = UiControls.TextHeight(s.Title, Texts.Get("tray_hint.title"), textWidth)
                + s.Px(6f)
                + UiControls.TextHeight(s.Label, _body, textWidth)
                + s.Px(14f)
                + s.Px(UiModalWindow.ButtonHeight);
            _window.Place(s, _width, height);
        }

        private void DrawWindow()
        {
            UiStyles s = _styles;
            float textWidth = _window.Begin(s);
            GUILayout.Label(Texts.Get("tray_hint.title"), s.Title, GUILayout.Width(textWidth));
            GUILayout.Space(s.Px(6f));
            GUILayout.Label(_body, s.Label, GUILayout.Width(textWidth));
            GUILayout.Space(s.Px(14f));

            //== [숨기기] [취소]
            GUILayout.BeginHorizontal();
            if (UiModalWindow.Button(Texts.Get("tray_hint.hide"), s.Button, s))
            {
                Choose(true);
            }

            if (UiModalWindow.Button(Texts.Get("common.cancel"), s.SecondaryButton, s))
            {
                Choose(false);
            }

            GUILayout.EndHorizontal();
            _window.End();
        }

        //== 닫기는 다음 Layout 에, 콜백은 그 뒤에 부른다(그리는 도중에 앱이 창을 숨기지 않게)
        private void Choose(bool isHide)
        {
            Action<bool> callback = _onChosen;
            _deferred.Add(() =>
            {
                _isOpen = false;
                _onChosen = null;
                callback?.Invoke(isHide);
            });
        }

        #endregion
    }
}
