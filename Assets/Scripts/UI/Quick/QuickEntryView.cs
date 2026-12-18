using System;
using DesktopSchedule.UI.Dashboard;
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
        private const float Width = 520f;
        private const float Padding = 12f;

        //== 말풍선(-60)보다 위
        private const int GuiDepth = -70;

        #endregion

        #region Fields

        [Tooltip("글자 크기.")]
        [SerializeField]
        private int _fontSize = 16;

        [Tooltip("입력 칸 아래에 보일 사용법.")]
        [SerializeField]
        private string _help = "날짜·시각이 있으면 일정, 없으면 메모 · Enter 저장 · ESC 닫기";

        private bool _isOpen;
        private bool _needsFocus;
        private string _text = string.Empty;
        private Rect _rect;
        private bool _hasRect;

        private DashboardStyles _styles;
        private GUIStyle _fieldStyle;
        private int _stylesFontSize;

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

            float lineHeight = _styles.Label.lineHeight + 6f;
            float fieldHeight = _fieldStyle.lineHeight + 14f;
            float height = Padding * 2f + fieldHeight + lineHeight * 2f + 4f;
            float width = Mathf.Min(Width, Screen.width - 20f);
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
            float x = _rect.x + Padding;
            float y = _rect.y + Padding;
            float inner = _rect.width - Padding * 2f;

            GUI.SetNextControlName(FieldName);
            _text = GUI.TextField(new Rect(x, y, inner, fieldHeight), _text ?? string.Empty, 300, _fieldStyle);
            y += fieldHeight + 4f;

            string preview = Preview != null && string.IsNullOrWhiteSpace(_text) == false ? Preview(_text) : string.Empty;
            GUI.Label(new Rect(x, y, inner, lineHeight), preview, _styles.Label);
            y += lineHeight;
            GUI.Label(new Rect(x, y, inner, lineHeight), _help, _styles.MutedLabel);

            if (_needsFocus && current.type == EventType.Repaint)
            {
                GUI.FocusControl(FieldName);
                _needsFocus = false;
            }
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
            if (_styles != null && _stylesFontSize == _fontSize)
            {
                return;
            }

            _styles = DashboardStyles.Create(_fontSize);
            _stylesFontSize = _fontSize;
            _fieldStyle = new GUIStyle(_styles.TextField) { fontSize = _fontSize + 2, padding = new RectOffset(10, 10, 6, 6) };
        }

        #endregion
    }
}
