using System;
using DesktopSchedule.Core.Common;
using DesktopSchedule.UI.Dashboard;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Quit
{
    /// <summary>
    /// 종료를 눌렀을 때 화면 가운데에 띄우는 확인 창. 트레이로 보내기 / 종료 / 취소 중에서 고르고, '다음부터 묻지 않기' 를 켤 수 있습니다.
    /// </summary>
    /// <remarks>
    /// 고른 결과는 Open 에 넘긴 콜백으로 돌려줍니다(무엇을 할지는 앱이 정함). Esc 는 취소입니다.
    /// 다른 창(일정, 설정, 첫 실행 안내, 말풍선)보다 위에 그립니다. 같은 오브젝트의 ScreenPanelHitTester 가 열린 동안 클릭을 받게 합니다.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class QuitPromptView : MonoBehaviour, IScreenPanel
    {
        #region Nested Types

        public enum Choice
        {
            Cancel,
            Tray,
            Quit
        }

        #endregion

        #region Constants

        //== 말풍선(-60)보다도 위
        private const int GuiDepth = -65;

        #endregion

        #region Fields

        [Tooltip("글자 크기(UI 크기 1배 기준).")]
        [SerializeField]
        private int _fontSize = 14;

        [Tooltip("창 너비(UI 크기 1배 기준, 픽셀). 높이는 내용에 맞춥니다.")]
        [SerializeField]
        private float _width = 420f;

        private readonly DeferredActions _deferred = new DeferredActions();
        private bool _isOpen;
        private bool _canTray;
        private bool _isRemember;
        private Action<Choice, bool> _onChosen;
        private Rect _rect;
        private UiStyles _styles;

        //== 지난 그리기에서 잰 내용 높이. 창 높이가 모자라 아래가 잘리지 않게 한다
        private float _contentHeight;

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
            if (current.type == EventType.KeyDown && current.keyCode == KeyCode.Escape)
            {
                current.Use();
                Choose(Choice.Cancel);
                return;
            }

            UpdateRect();
            DrawWindow();
        }

        #endregion

        #region Public API

        /// <summary>확인 창을 엽니다. 고르면 닫히고 onChosen(고른 것, 다음부터 묻지 않기)을 부릅니다.</summary>
        /// <param name="canTray">트레이로 보낼 수 있는지(트레이 아이콘이 없으면 끔). 끄면 그 단추는 누를 수 없고 안내가 붙습니다.</param>
        public void Open(bool canTray, Action<Choice, bool> onChosen)
        {
            _deferred.Add(() =>
            {
                _isOpen = true;
                _canTray = canTray;
                _isRemember = false;
                _onChosen = onChosen;
            });
        }

        public bool ContainsScreenPoint(Vector2 screenPosition)
        {
            return _isOpen && _rect.Contains(new Vector2(screenPosition.x, Screen.height - screenPosition.y));
        }

        #endregion

        #region Private Helpers

        private void UpdateRect()
        {
            UiStyles s = _styles;
            float width = Mathf.Min(_width * s.Scale, Screen.width);
            float padding = s.Px(20f);
            float textWidth = width - padding * 2f;
            float height = padding * 2f
                + s.Title.CalcHeight(new GUIContent(Texts.Get("quit.title")), textWidth)
                + s.Px(6f)
                + s.Label.CalcHeight(new GUIContent(Texts.Get(_canTray ? "quit.body" : "quit.body_no_tray")), textWidth)
                + s.Px(12f)
                + s.Px(28f)
                + s.Px(12f)
                + s.Px(34f);
            //== 글꼴·여백 때문에 어림이 모자라면 지난번 실제로 잰 높이를 쓴다
            height = Mathf.Max(height, _contentHeight + padding * 2f);
            height = Mathf.Min(height, Screen.height);
            _rect = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
        }

        private void DrawWindow()
        {
            UiStyles s = _styles;
            if (Event.current.type == EventType.Repaint)
            {
                s.Window.Draw(_rect, false, false, false, false);
            }

            float padding = s.Px(20f);
            Rect area = new Rect(_rect.x + padding, _rect.y + padding, _rect.width - padding * 2f, _rect.height - padding * 2f);
            GUILayout.BeginArea(area);
            GUILayout.BeginVertical();

            //== 글은 바깥 여백(좌우 4)을 뺀 너비로 준다. area 너비 그대로 주면 오른쪽으로 여백만큼 넘쳐 가운데 제목이 단추 줄보다 오른쪽으로 밀린다
            float textWidth = area.width - s.Label.margin.horizontal;
            GUILayout.Label(Texts.Get("quit.title"), s.Title, GUILayout.Width(textWidth));
            GUILayout.Space(s.Px(6f));
            GUILayout.Label(Texts.Get(_canTray ? "quit.body" : "quit.body_no_tray"), s.Label, GUILayout.Width(textWidth));
            GUILayout.Space(s.Px(12f));

            //== [다음부터 묻지 않기 ······ (스위치)]. 글과 스위치 칸을 같은 높이로 그려 글이 스위치 가운데 높이에 선다
            float rowHeight = s.Px(28f);
            GUILayout.BeginHorizontal();
            GUILayout.Label(Texts.Get("quit.remember"), s.Label, GUILayout.ExpandWidth(true), GUILayout.Height(rowHeight));
            float switchWidth = s.Px(64f);
            Rect switchCell = GUILayoutUtility.GetRect(GUIContent.none, s.TextField, GUILayout.Width(switchWidth), GUILayout.Height(rowHeight));
            float switchHeight = s.Px(26f);
            Rect switchRect = new Rect(switchCell.x, Mathf.Round(switchCell.y + (switchCell.height - switchHeight) * 0.5f), switchWidth, switchHeight);
            bool remember = UiControls.Switch(switchRect, _isRemember, s);
            if (remember != _isRemember)
            {
                _isRemember = remember;
            }

            GUILayout.EndHorizontal();
            GUILayout.Space(s.Px(12f));

            //== [트레이로 보내기] [종료] [취소]
            GUILayout.BeginHorizontal();
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && _canTray;
            if (UiControls.LayoutButton(Texts.Get("quit.to_tray"), s.Button, GUILayout.Height(s.Px(34f))))
            {
                Choose(Choice.Tray);
            }

            GUI.enabled = wasEnabled;
            if (UiControls.LayoutButton(Texts.Get("quit.quit"), s.SecondaryButton, GUILayout.Height(s.Px(34f))))
            {
                Choose(Choice.Quit);
            }

            if (UiControls.LayoutButton(Texts.Get("common.cancel"), s.SecondaryButton, GUILayout.Height(s.Px(34f))))
            {
                Choose(Choice.Cancel);
            }

            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            if (Event.current.type == EventType.Repaint)
            {
                float measured = GUILayoutUtility.GetLastRect().yMax;
                if (Mathf.Abs(measured - _contentHeight) > 0.5f)
                {
                    _contentHeight = measured;
                }
            }

            GUILayout.EndArea();
        }

        //== 닫기는 다음 Layout 에, 콜백은 그 뒤에 부른다(그리는 도중에 앱이 창을 숨기거나 끄지 않게)
        private void Choose(Choice choice)
        {
            bool remember = _isRemember && choice != Choice.Cancel;
            Action<Choice, bool> callback = _onChosen;
            _deferred.Add(() =>
            {
                _isOpen = false;
                _onChosen = null;
                callback?.Invoke(choice, remember);
            });
        }

        #endregion
    }
}
