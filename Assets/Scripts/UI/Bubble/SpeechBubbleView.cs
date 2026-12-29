using System;
using System.Collections.Generic;
using DesktopSchedule.UI.Theme;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DesktopSchedule.UI.Bubble
{
    /// <summary>
    /// 캐릭터 머리 위에 뜨는 말풍선. 알람·집중 타이머·저장 확인 같은 짧은 알림을 보여 줍니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 앱이 매 프레임 SetAnchor 로 캐릭터 머리 위치(화면 좌표)를 알려 주면 그 위에 가운데 맞춰 그립니다. 화면 밖으로 나가지 않게 당깁니다.
    /// 여러 개가 오면 차례로 보여 줍니다(최대 MaxQueue 개, 넘치면 오래된 것부터 버림).
    /// </para>
    /// <para>
    /// 정한 시간이 지나면 닫힙니다. 커서를 올려 두면 닫히지 않습니다. 누르면 그 알림의 동작(예: 일정 창 열기)을 하고 닫습니다.
    /// 작은 버튼(BubbleMessage.Actions, 예: "5분 뒤")이 있으면 아래 줄에 그리고, 버튼을 누르면 그 버튼의 동작만 합니다.
    /// 그리기는 GUILayout 없이 사각형을 직접 계산해, 내용이 바뀌는 순간에도 레이아웃 오류가 나지 않게 합니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class SpeechBubbleView : MonoBehaviour, IScreenPanel
    {
        #region Constants

        private const int MaxQueue = 5;

        //== UI 크기 1배 기준. 그릴 때 배율을 곱한다
        private const float MaxWidth = 300f;
        private const float MinWidth = 120f;
        private const float Padding = 12f;
        private const float GapAboveAnchor = 10f;

        //== 대시보드 창(-50)보다 위
        private const int GuiDepth = -60;

        #endregion

        #region Fields

        [Tooltip("글자 크기.")]
        [SerializeField]
        private int _fontSize = 14;

        private readonly Queue<BubbleMessage> _queue = new Queue<BubbleMessage>();
        private BubbleMessage _current;
        private float _remaining;

        //== 화면 좌표(왼쪽 아래 원점). 앱이 매 프레임 넣어 준다. 넣기 전에는 화면 가운데 아래쪽
        private Vector2 _anchor;
        private bool _hasAnchor;

        private Rect _rect;
        private bool _hasRect;

        //== 본문을 줄로 나눈 것(너비 재기용). 본문이 바뀔 때만 다시 나눈다
        private string _bodyLinesSource;
        private string[] _bodyLines;

        private UiStyles _styles;
        private GUIStyle _bubbleStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _hintStyle;
        private GUIStyle _tailStyle;
        private GUIStyle _actionStyle;

        //== 이번 말풍선의 버튼 사각형(그릴 때 계산). 누른 곳 판정에 쓴다
        private readonly List<Rect> _actionRects = new List<Rect>();

        #endregion

        #region Properties

        public bool IsOpen
        {
            get { return _current != null; }
        }

        #endregion

        #region Unity Events

        private void Update()
        {
            if (_current == null)
            {
                ShowNext();
                return;
            }

            //== 커서를 올려 두면 읽는 중으로 보고 기다린다
            if (_hasRect && IsMouseOver())
            {
                return;
            }

            _remaining -= Time.unscaledDeltaTime;
            if (_remaining <= 0f)
            {
                _current = null;
                ShowNext();
            }
        }

        private void OnGUI()
        {
            if (_current == null)
            {
                return;
            }

            GUI.depth = GuiDepth;
            EnsureStyles();
            _styles.Begin();
            CalculateRect();

            Event current = Event.current;
            LayoutActions();
            if (current.type == EventType.MouseDown && _rect.Contains(current.mousePosition))
            {
                current.Use();
                BubbleMessage clicked = _current;
                int actionIndex = FindAction(current.mousePosition);
                _current = null;
                UiControls.RaiseClicked();
                if (actionIndex >= 0)
                {
                    clicked.Actions[actionIndex].Run?.Invoke();
                }
                else
                {
                    clicked.OnClick?.Invoke();
                }

                ShowNext();
                return;
            }

            //== 아래쪽 꼬리를 먼저 그려 테두리가 꼬리 위를 덮게 한다. 말풍선이 캐릭터를 가리킨다
            float tailSize = _styles.Px(18f);
            float tailX = Mathf.Clamp(_anchor.x, _rect.x + tailSize, _rect.xMax - tailSize);
            GUI.Label(new Rect(tailX - tailSize * 0.5f, _rect.yMax - tailSize * 0.45f, tailSize, tailSize), "▼", _tailStyle);

            GUI.Box(_rect, GUIContent.none, _bubbleStyle);
            float padding = _styles.Px(Padding);
            float x = _rect.x + padding;
            float y = _rect.y + padding;
            float width = _rect.width - padding * 2f;

            if (string.IsNullOrEmpty(_current.Title) == false)
            {
                float titleHeight = UiControls.TextHeight(_titleStyle, _current.Title, width);
                GUI.Label(new Rect(x, y, width, titleHeight), _current.Title, _titleStyle);
                y += titleHeight + _styles.Px(2f);
            }

            if (string.IsNullOrEmpty(_current.Body) == false)
            {
                float bodyHeight = UiControls.TextHeight(_bodyStyle, _current.Body, width);
                GUI.Label(new Rect(x, y, width, bodyHeight), _current.Body, _bodyStyle);
                y += bodyHeight + _styles.Px(2f);
            }

            if (_current.OnClick != null && string.IsNullOrEmpty(_current.ClickHint) == false)
            {
                GUI.Label(new Rect(x, y, width, HintHeight(width)), _current.ClickHint, _hintStyle);
            }

            for (int i = 0; i < _actionRects.Count; i++)
            {
                GUI.Box(_actionRects[i], _current.Actions[i].Label, _actionStyle);
            }
        }

        #endregion

        #region Public API

        /// <summary>말풍선을 띄웁니다. 보여 주는 것이 있으면 다음 차례로 기다립니다.</summary>
        public void Show(BubbleMessage message)
        {
            if (message == null)
            {
                return;
            }

            while (_queue.Count >= MaxQueue)
            {
                _queue.Dequeue();
            }

            _queue.Enqueue(message);
            if (_current == null)
            {
                ShowNext();
            }
        }

        /// <summary>그 말풍선만 닫습니다. 보여 주는 중이면 다음 차례를 띄우고, 기다리는 중이면 차례에서 뺍니다. 닫았으면 true.</summary>
        public bool Dismiss(BubbleMessage message)
        {
            if (message == null)
            {
                return false;
            }

            if (_current == message)
            {
                _current = null;
                ShowNext();
                return true;
            }

            bool removed = false;
            int count = _queue.Count;
            for (int i = 0; i < count; i++)
            {
                BubbleMessage waiting = _queue.Dequeue();
                if (waiting == message)
                {
                    removed = true;
                    continue;
                }

                _queue.Enqueue(waiting);
            }

            return removed;
        }

        /// <summary>지금 말풍선과 기다리는 것을 모두 닫습니다.</summary>
        public void Clear()
        {
            _queue.Clear();
            _current = null;
        }

        /// <summary>말풍선이 가리킬 곳(캐릭터 머리 위). 화면 좌표(왼쪽 아래 원점, 픽셀).</summary>
        public void SetAnchor(Vector2 screenPosition)
        {
            _anchor = screenPosition;
            _hasAnchor = true;
        }

        public bool ContainsScreenPoint(Vector2 screenPosition)
        {
            return _current != null && _hasRect && UiScreen.Contains(_rect, screenPosition);
        }

        #endregion

        #region Private Helpers

        private void ShowNext()
        {
            if (_queue.Count == 0)
            {
                return;
            }

            _current = _queue.Dequeue();
            _remaining = Mathf.Max(1f, _current.Seconds);
            _hasRect = false;
        }

        //== 버튼 줄: 말풍선 아래쪽 안쪽에 오른쪽 정렬. 말풍선 너비(최대 MaxWidth)에 다 안 들어가면 줄을 나눈다(앞 단추가 말풍선 왼쪽 밖으로 나갔음)
        private void LayoutActions()
        {
            _actionRects.Clear();
            int count = _current.Actions != null ? _current.Actions.Count : 0;
            if (count == 0)
            {
                return;
            }

            float padding = _styles.Px(Padding);
            float height = ActionRowHeight();
            float gap = _styles.Px(6f);
            float inner = _rect.width - padding * 2f;
            int rows = CountActionRows(inner);
            float y = _rect.yMax - padding - rows * height - (rows - 1) * gap;
            int first = 0;
            while (first < count)
            {
                //== 이 줄에 들어가는 단추 수를 세고, 줄 오른쪽 끝에 붙인다
                int last = first;
                float rowWidth = ActionWidth(first, inner);
                while (last + 1 < count && rowWidth + gap + ActionWidth(last + 1, inner) <= inner)
                {
                    last++;
                    rowWidth += gap + ActionWidth(last, inner);
                }

                float x = _rect.xMax - padding - rowWidth;
                for (int i = first; i <= last; i++)
                {
                    float width = ActionWidth(i, inner);
                    _actionRects.Add(new Rect(x, y, width, height));
                    x += width + gap;
                }

                first = last + 1;
                y += height + gap;
            }
        }

        //== 단추 하나의 너비(글 + 여백). 말풍선 안 너비보다 길면 그 너비로 줄인다(글은 단추 안에서 잘림)
        private float ActionWidth(int index, float inner)
        {
            return Mathf.Min(inner, UiControls.TextWidth(_actionStyle, _current.Actions[index].Label) + _styles.Px(16f));
        }

        //== 안 너비 inner 에 단추들을 앞에서부터 채울 때의 줄 수(LayoutActions 와 같은 규칙)
        private int CountActionRows(float inner)
        {
            int count = _current.Actions != null ? _current.Actions.Count : 0;
            if (count == 0)
            {
                return 0;
            }

            float gap = _styles.Px(6f);
            int rows = 1;
            float rowWidth = ActionWidth(0, inner);
            for (int i = 1; i < count; i++)
            {
                float width = ActionWidth(i, inner);
                if (rowWidth + gap + width > inner)
                {
                    rows++;
                    rowWidth = width;
                    continue;
                }

                rowWidth += gap + width;
            }

            return rows;
        }

        private int FindAction(Vector2 point)
        {
            for (int i = 0; i < _actionRects.Count; i++)
            {
                if (_actionRects[i].Contains(point))
                {
                    return i;
                }
            }

            return -1;
        }

        private float HintHeight(float width)
        {
            return UiControls.TextHeight(_hintStyle, _current.ClickHint, width) + _styles.Px(4f);
        }

        private float ActionRowHeight()
        {
            return _styles.Px(26f);
        }

        private bool HasActions()
        {
            return _current.Actions != null && _current.Actions.Count > 0;
        }

        private bool IsMouseOver()
        {
            //== Update 에서는 IMGUI 이벤트가 없으므로 Input System 의 커서 위치(왼쪽 아래 원점)로 마지막에 그린 사각형과 비교한다
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return false;
            }

            return ContainsScreenPoint(mouse.position.ReadValue());
        }

        private void CalculateRect()
        {
            float padding = _styles.Px(Padding);
            float width = Mathf.Clamp(MeasureWidth(), _styles.Px(MinWidth), _styles.Px(MaxWidth));
            float inner = width - padding * 2f;
            float height = padding * 2f;
            if (string.IsNullOrEmpty(_current.Title) == false)
            {
                height += UiControls.TextHeight(_titleStyle, _current.Title, inner) + _styles.Px(2f);
            }

            if (string.IsNullOrEmpty(_current.Body) == false)
            {
                height += UiControls.TextHeight(_bodyStyle, _current.Body, inner) + _styles.Px(2f);
            }

            if (_current.OnClick != null && string.IsNullOrEmpty(_current.ClickHint) == false)
            {
                height += HintHeight(inner);
            }

            if (HasActions())
            {
                int rows = CountActionRows(inner);
                height += rows * ActionRowHeight() + (rows - 1) * _styles.Px(6f) + _styles.Px(6f);
            }

            if (_hasAnchor == false)
            {
                _anchor = new Vector2(Screen.width * 0.5f, Screen.height * 0.3f);
            }

            //== 앵커는 왼쪽 아래 원점이므로 IMGUI(왼쪽 위 원점)로 바꾼다
            float anchorY = Screen.height - _anchor.y;
            float x = Mathf.Clamp(_anchor.x - width * 0.5f, 0f, Mathf.Max(0f, Screen.width - width));
            float y = Mathf.Clamp(anchorY - height - _styles.Px(GapAboveAnchor), 0f, Mathf.Max(0f, Screen.height - height));
            _rect = new Rect(x, y, width, height);
            _hasRect = true;
        }

        //== 줄바꿈 없이 가장 긴 줄 너비. 최대 너비를 넘으면 줄바꿈된다
        private float MeasureWidth()
        {
            float width = 0f;
            if (string.IsNullOrEmpty(_current.Title) == false)
            {
                width = Mathf.Max(width, UiControls.TextWidth(_titleStyle, _current.Title));
            }

            if (string.IsNullOrEmpty(_current.Body) == false)
            {
                if (ReferenceEquals(_bodyLinesSource, _current.Body) == false)
                {
                    _bodyLinesSource = _current.Body;
                    _bodyLines = _current.Body.Split('\n');
                }

                string[] lines = _bodyLines;
                for (int i = 0; i < lines.Length; i++)
                {
                    width = Mathf.Max(width, UiControls.TextWidth(_bodyStyle, lines[i]));
                }
            }

            if (_current.OnClick != null && string.IsNullOrEmpty(_current.ClickHint) == false)
            {
                width = Mathf.Max(width, UiControls.TextWidth(_hintStyle, _current.ClickHint));
            }

            if (HasActions())
            {
                float actions = 0f;
                for (int i = 0; i < _current.Actions.Count; i++)
                {
                    actions += UiControls.TextWidth(_actionStyle, _current.Actions[i].Label) + _styles.Px(22f);
                }

                width = Mathf.Max(width, actions);
            }

            return width + _styles.Px(Padding) * 2f + _styles.Px(4f);
        }

        private void EnsureStyles()
        {
            UiStyles styles = UiStyles.Get(_fontSize);
            if (styles == _styles)
            {
                return;
            }

            _styles = styles;
            _bubbleStyle = styles.Bubble;
            _titleStyle = new GUIStyle(styles.BubbleTitle) { wordWrap = true };
            _bodyStyle = new GUIStyle(styles.BubbleBody) { wordWrap = true };
            //== 안내 줄도 말풍선 너비에서 줄바꿈한다(넘치면 말풍선 밖으로 글이 나갔다)
            _hintStyle = new GUIStyle(styles.BubbleHint) { wordWrap = true };
            _tailStyle = new GUIStyle(styles.Label) { alignment = TextAnchor.MiddleCenter, wordWrap = false, fontSize = styles.PxInt(16f), margin = new RectOffset(), padding = new RectOffset() };
            _tailStyle.normal.textColor = UiTheme.Frame;
            _actionStyle = new GUIStyle(styles.SmallButton) { margin = new RectOffset(), alignment = TextAnchor.MiddleCenter };
        }

        #endregion
    }

    /// <summary>
    /// 말풍선 하나의 내용.
    /// </summary>
    public sealed class BubbleMessage
    {
        #region Properties

        /// <summary>굵게 보일 첫 줄. 비우면 본문만.</summary>
        public string Title { get; set; }

        public string Body { get; set; }

        /// <summary>보여 줄 시간(초). 최소 1초.</summary>
        public float Seconds { get; set; } = 6f;

        /// <summary>눌렀을 때 할 일. 없으면 눌러도 닫기만 합니다.</summary>
        public Action OnClick { get; set; }

        /// <summary>누를 수 있을 때 아래에 보일 작은 안내. 예: "눌러서 일정 보기"</summary>
        public string ClickHint { get; set; }

        /// <summary>아래 줄의 작은 버튼들(예: "5분 뒤"). 없으면 null.</summary>
        public List<BubbleAction> Actions { get; private set; }

        #endregion

        #region Public API

        public static BubbleMessage Create(string title, string body, float seconds = 6f)
        {
            return new BubbleMessage { Title = title, Body = body, Seconds = seconds };
        }

        public BubbleMessage WithClick(Action onClick, string hint)
        {
            OnClick = onClick;
            ClickHint = hint;
            return this;
        }

        /// <summary>아래 줄에 작은 버튼을 더합니다. 누르면 OnClick 대신 이 동작을 하고 닫습니다.</summary>
        public BubbleMessage WithAction(string label, Action run)
        {
            if (Actions == null)
            {
                Actions = new List<BubbleAction>();
            }

            Actions.Add(new BubbleAction(label, run));
            return this;
        }

        #endregion
    }

    /// <summary>
    /// 말풍선 아래 줄의 작은 버튼 하나.
    /// </summary>
    public readonly struct BubbleAction
    {
        public readonly string Label;

        public readonly Action Run;

        public BubbleAction(string label, Action run)
        {
            Label = label;
            Run = run;
        }
    }
}
