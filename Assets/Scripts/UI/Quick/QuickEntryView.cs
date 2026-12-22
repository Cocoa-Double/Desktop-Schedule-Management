using System;
using DesktopSchedule.Core.Common;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Quick
{
    /// <summary>
    /// 한 줄 빠른 입력창. "내일 3시 회의 #업무" 처럼 치고 Enter 를 누르면 Submitted 로 글과 종류를 넘깁니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 화면 위쪽 가운데에 뜨고, 열리면 입력 칸에 바로 커서가 갑니다. Enter 는 보내기, Tab 은 종류 바꾸기, ESC 는 닫기입니다.
    /// 위쪽 [일정][할 일][메모] 칩은 지금 저장될 종류를 보여 줍니다. 처음에는 글을 보고 앱이 고른 종류(DetectKind)이고,
    /// Tab 을 누르거나 칩을 누르면 그 종류로 고정됩니다(창을 닫으면 다시 자동).
    /// 앱이 Preview 함수를 넘기면 입력 칸 아래에 어떻게 저장될지(언제, 알람 시각) 미리 보여 줍니다.
    /// </para>
    /// <para>
    /// 그리기는 GUILayout 없이 사각형을 직접 계산합니다. 열린 동안 창 위에서만 클릭을 받도록 IScreenPanel 로 알립니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class QuickEntryView : MonoBehaviour, IScreenPanel
    {
        #region Nested Types

        /// <summary>저장할 종류. Auto 는 글을 보고 앱이 정합니다.</summary>
        public enum EntryKind
        {
            Auto = 0,
            Schedule = 1,
            Todo = 2,
            Memo = 3
        }

        #endregion

        #region Constants

        private const string FieldName = "DesktopSchedule.QuickEntry";

        //== UI 크기 1배 기준
        private const float Width = 560f;
        private const float Padding = 14f;
        private const float ChipHeight = 26f;

        //== 말풍선(-60)보다 위
        private const int GuiDepth = -70;

        private static readonly EntryKind[] KindOrder = { EntryKind.Schedule, EntryKind.Todo, EntryKind.Memo };
        private static readonly string[] KindKeys = { "quick.kind.schedule", "quick.kind.todo", "quick.kind.memo" };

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

        //== Tab·칩으로 고른 종류. Auto 면 글을 보고 정한다
        private EntryKind _forcedKind = EntryKind.Auto;

        private UiStyles _styles;
        private GUIStyle _fieldStyle;
        private GUIStyle _previewStyle;
        private GUIStyle _helpStyle;

        #endregion

        #region Events

        /// <summary>Enter 로 보낸 글과 종류(Auto 면 앱이 정함). 보낸 뒤 창은 닫힙니다.</summary>
        public event Action<string, EntryKind> Submitted;

        #endregion

        #region Properties

        public bool IsOpen
        {
            get { return _isOpen; }
        }

        /// <summary>입력 중인 글과 종류를 미리보기 한 줄로 바꾸는 함수. 비우면 미리보기를 보이지 않습니다.</summary>
        public Func<string, EntryKind, string> Preview { get; set; }

        /// <summary>글을 보고 앱이 고를 종류. 비우면 Tab 전에는 칩을 고르지 않은 채로 둡니다.</summary>
        public Func<string, EntryKind> DetectKind { get; set; }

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
            float chipHeight = _styles.Px(ChipHeight);
            float width = Mathf.Min(_styles.Px(Width), Screen.width - 20f);
            float textWidth = width - padding * 2f - _fieldStyle.padding.horizontal;
            float height = padding * 2f + chipHeight + _styles.Px(8f) + fieldHeight + _styles.Px(4f) + lineHeight * 2f;
            _rect = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.18f, width, height);
            _hasRect = true;

            //== 입력 칸이 Enter·ESC·Tab 을 먹기 전에 먼저 본다
            Event current = Event.current;
            bool isFocused = GUI.GetNameOfFocusedControl() == FieldName;
            if (current.type == EventType.KeyDown)
            {
                if (current.keyCode == KeyCode.Escape)
                {
                    current.Use();
                    Close();
                    return;
                }

                if ((current.keyCode == KeyCode.Return || current.keyCode == KeyCode.KeypadEnter) && isFocused)
                {
                    current.Use();
                    Submit();
                    return;
                }

                if (current.keyCode == KeyCode.Tab || current.character == '\t')
                {
                    //== Tab 은 초점 옮기기 대신 종류 바꾸기(Shift+Tab 은 거꾸로). 글자 이벤트의 '\t' 도 삼킨다
                    if (current.keyCode == KeyCode.Tab)
                    {
                        CycleKind(current.shift ? -1 : 1);
                    }

                    current.Use();
                    return;
                }
            }

            GUI.Box(_rect, GUIContent.none, _styles.Window);
            float x = _rect.x + padding;
            float y = _rect.y + padding;
            float inner = _rect.width - padding * 2f;

            DrawChips(x, y, inner, chipHeight);
            y += chipHeight + _styles.Px(8f);

            GUI.SetNextControlName(FieldName);
            _text = GUI.TextField(new Rect(x, y, inner, fieldHeight), _text ?? string.Empty, 300, _fieldStyle);
            y += fieldHeight + _styles.Px(4f);

            //== 미리보기·도움말은 입력 칸 안 글 시작점(칸 안쪽 왼쪽 여백)에 맞춘다
            float textX = x + _fieldStyle.padding.left;
            string preview = Preview != null && string.IsNullOrWhiteSpace(_text) == false ? Preview(_text, _forcedKind) : string.Empty;
            GUI.Label(new Rect(textX, y, textWidth, lineHeight), preview, _previewStyle);
            y += lineHeight;
            GUI.Label(new Rect(textX, y, textWidth, lineHeight), Texts.Get("quick.help"), _helpStyle);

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
            _forcedKind = EntryKind.Auto;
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

        //== [일정][할 일][메모]  ··· Tab 바꾸기
        private void DrawChips(float x, float y, float width, float height)
        {
            EntryKind shown = GetShownKind();
            float gap = _styles.Px(6f);
            for (int i = 0; i < KindOrder.Length; i++)
            {
                string label = Texts.Get(KindKeys[i]);
                GUIStyle style = KindOrder[i] == shown ? _styles.SelectedChip : _styles.Chip;
                float chipWidth = style.CalcSize(new GUIContent(label)).x + _styles.Px(8f);
                if (UiControls.Button(new Rect(x, y, chipWidth, height), label, style))
                {
                    _forcedKind = KindOrder[i];
                    _needsFocus = true;
                }

                x += chipWidth + gap;
            }

            string tabHint = Texts.Get("quick.tab_hint");
            float hintWidth = _helpStyle.CalcSize(new GUIContent(tabHint)).x;
            GUI.Label(new Rect(_rect.xMax - _styles.Px(Padding) - hintWidth, y, hintWidth, height), tabHint, _helpStyle);
        }

        private EntryKind GetShownKind()
        {
            if (_forcedKind != EntryKind.Auto)
            {
                return _forcedKind;
            }

            if (DetectKind == null || string.IsNullOrWhiteSpace(_text))
            {
                return EntryKind.Auto;
            }

            return DetectKind(_text);
        }

        private void CycleKind(int step)
        {
            EntryKind shown = GetShownKind();
            int index = Array.IndexOf(KindOrder, shown);
            if (index < 0)
            {
                index = step > 0 ? -1 : 0;
            }

            _forcedKind = KindOrder[(index + step + KindOrder.Length) % KindOrder.Length];
        }

        private void Submit()
        {
            string text = _text;
            EntryKind kind = _forcedKind;
            Close();
            if (string.IsNullOrWhiteSpace(text) == false)
            {
                Submitted?.Invoke(text.Trim(), kind);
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

            //== 미리보기·도움말은 한 줄 칸에 그리므로 줄바꿈하지 않고 자른다(줄바꿈되면 칸 위아래로 넘쳐 겹친다)
            _previewStyle = new GUIStyle(styles.StrongLabel) { wordWrap = false, clipping = TextClipping.Clip, margin = new RectOffset(), padding = new RectOffset() };
            _helpStyle = new GUIStyle(styles.SmallLabel) { wordWrap = false, clipping = TextClipping.Clip, alignment = TextAnchor.MiddleLeft, margin = new RectOffset(), padding = new RectOffset() };
        }

        #endregion
    }
}
