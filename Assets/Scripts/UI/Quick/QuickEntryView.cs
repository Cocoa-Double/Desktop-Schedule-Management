using System;
using DesktopSchedule.Core.Common;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Quick
{
    /// <summary>
    /// 한 줄 빠른 입력창. "내일 3시 회의 #업무" 처럼 치고 Enter 를 누르면 Submitted 로 글을 넘깁니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 화면 위쪽 가운데에 뜨고, 열리면 입력 칸에 바로 커서가 갑니다. Enter 는 보내기, ESC 는 닫기입니다.
    /// 앱이 Preview 함수를 넘기면 입력 칸 아래에 어떻게 저장될지(일정·메모) 미리 보여 줍니다.
    /// </para>
    /// <para>
    /// 그리기는 GUILayout 없이 사각형을 직접 계산합니다. 열린 동안 창 위에서만 클릭을 받도록 IScreenPanel 로 알립니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class QuickEntryView : MonoBehaviour, IScreenPanel
    {
        #region Constants

        private const string FieldName = "DesktopSchedule.QuickEntry";

        //== UI 크기 1배 기준
        private const float Width = 560f;
        private const float Padding = 14f;

        //== 말풍선(-60)보다 위
        private const int GuiDepth = -70;

        #endregion

        #region Fields

        [Tooltip("글자 크기.")]
        [SerializeField]
        private int _fontSize = 16;

        private bool _isOpen;
        private bool _needsFocus;
        private string _text = string.Empty;
        private Rect _rect;
        private bool _hasRect;

        private UiStyles _styles;
        private GUIStyle _fieldStyle;
        private GUIStyle _previewStyle;
        private GUIStyle _helpStyle;

        #endregion

        #region Events

        /// <summary>Enter 로 보낸 글. 보낸 뒤 창은 닫힙니다.</summary>
        public event Action<string> Submitted;

        #endregion

        #region Properties

        public bool IsOpen
        {
            get { return _isOpen; }
        }

        /// <summary>입력 중인 글을 미리보기 한 줄로 바꾸는 함수. 비우면 미리보기를 보이지 않습니다.</summary>
        public Func<string, string> Preview { get; set; }

        #endregion

        #region Unity Events

        private void OnGUI()
        {
            if (_isOpen == false)
            {
                return;
            }

            GUI.depth = GuiDepth;
            EnsureStyles();
            _styles.Begin();

            float padding = _styles.Px(Padding);
            float lineHeight = _styles.Label.lineHeight + _styles.Px(6f);
            float fieldHeight = _fieldStyle.lineHeight + _styles.Px(16f);
            float width = Mathf.Min(_styles.Px(Width), Screen.width - 20f);

            //== 도움말은 길어서 줄바꿈될 수 있다. 입력 칸 글 너비로 재어 창 높이에 넣는다(재지 않으면 창 아래로 넘친다)
            float textWidth = width - padding * 2f - _fieldStyle.padding.horizontal;
            string help = Texts.Get("quick.help");
            float helpHeight = Mathf.Max(lineHeight, _helpStyle.CalcHeight(new GUIContent(help), textWidth) + _styles.Px(6f));
            float height = padding * 2f + fieldHeight + lineHeight + helpHeight + _styles.Px(4f);
            _rect = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.18f, width, height);
            _hasRect = true;

            //== 입력 칸이 Enter·ESC 를 먹기 전에 먼저 본다
            Event current = Event.current;
            if (current.type == EventType.KeyDown)
            {
                if (current.keyCode == KeyCode.Escape)
                {
                    current.Use();
                    Close();
                    return;
                }

                if ((current.keyCode == KeyCode.Return || current.keyCode == KeyCode.KeypadEnter) && GUI.GetNameOfFocusedControl() == FieldName)
                {
                    current.Use();
                    Submit();
                    return;
                }
            }

            GUI.Box(_rect, GUIContent.none, _styles.Window);
            float x = _rect.x + padding;
            float y = _rect.y + padding;
            float inner = _rect.width - padding * 2f;

            GUI.SetNextControlName(FieldName);
            _text = GUI.TextField(new Rect(x, y, inner, fieldHeight), _text ?? string.Empty, 300, _fieldStyle);
            y += fieldHeight + _styles.Px(4f);

            //== 미리보기·도움말은 입력 칸 안 글 시작점(칸 안쪽 왼쪽 여백)에 맞춘다
            float textX = x + _fieldStyle.padding.left;
            string preview = Preview != null && string.IsNullOrWhiteSpace(_text) == false ? Preview(_text) : string.Empty;
            GUI.Label(new Rect(textX, y, textWidth, lineHeight), preview, _previewStyle);
            y += lineHeight;
            GUI.Label(new Rect(textX, y, textWidth, helpHeight), help, _helpStyle);

            if (_needsFocus && current.type == EventType.Repaint)
            {
                GUI.FocusControl(FieldName);
                _needsFocus = false;
            }

            UiIme.Sync();
        }

        #endregion

        #region Public API

        public void Open()
        {
            _text = string.Empty;
            _isOpen = true;
            _needsFocus = true;
        }

        public void Close()
        {
            if (_isOpen == false)
            {
                return;
            }

            _isOpen = false;
            _hasRect = false;
            GUIUtility.keyboardControl = 0;
            UiIme.Disable();
        }

        public void Toggle()
        {
            if (_isOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        public bool ContainsScreenPoint(Vector2 screenPosition)
        {
            return _isOpen && _hasRect && _rect.Contains(new Vector2(screenPosition.x, Screen.height - screenPosition.y));
        }

        #endregion

        #region Private Helpers

        private void Submit()
        {
            string text = _text;
            Close();
            if (string.IsNullOrWhiteSpace(text) == false)
            {
                Submitted?.Invoke(text.Trim());
            }
        }

        private void EnsureStyles()
        {
            UiStyles styles = UiStyles.Get(_fontSize);
            if (styles == _styles)
            {
                return;
            }

            _styles = styles;
            _fieldStyle = new GUIStyle(styles.TextField) { fontSize = styles.FontSize + styles.PxInt(2f), padding = new RectOffset(styles.PxInt(12f), styles.PxInt(12f), styles.PxInt(7f), styles.PxInt(7f)) };

            //== 미리보기는 한 줄 칸에 그리므로 줄바꿈하지 않고 자른다(줄바꿈되면 칸 위아래로 넘쳐 도움말과 겹친다). 도움말은 잰 높이만큼 줄바꿈
            _previewStyle = new GUIStyle(styles.StrongLabel) { wordWrap = false, clipping = TextClipping.Clip, margin = new RectOffset(), padding = new RectOffset() };
            _helpStyle = new GUIStyle(styles.SmallLabel) { wordWrap = true, margin = new RectOffset(), padding = new RectOffset() };
        }

        #endregion
    }
}
