using System;
using System.Collections.Generic;
using DesktopSchedule.UI.Dashboard;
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
    /// 그리기는 GUILayout 없이 사각형을 직접 계산해, 내용이 바뀌는 순간에도 레이아웃 오류가 나지 않게 합니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class SpeechBubbleView : MonoBehaviour, IScreenPanel
    {
        #region Constants

        private const int MaxQueue = 5;
        private const float MaxWidth = 280f;
        private const float MinWidth = 120f;
        private const float Padding = 10f;
        private const float GapAboveAnchor = 8f;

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

        private DashboardStyles _baseStyles;
        private GUIStyle _bubbleStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _bodyStyle;
        private GUIStyle _hintStyle;
        private int _stylesFontSize;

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
            CalculateRect();

            Event current = Event.current;
            if (current.type == EventType.MouseDown && _rect.Contains(current.mousePosition))
            {
                current.Use();
                BubbleMessage clicked = _current;
                _current = null;
                clicked.OnClick?.Invoke();
                ShowNext();
                return;
            }

            GUI.Box(_rect, GUIContent.none, _bubbleStyle);
            float x = _rect.x + Padding;
            float y = _rect.y + Padding;
            float width = _rect.width - Padding * 2f;

            if (string.IsNullOrEmpty(_current.Title) == false)
            {
                float titleHeight = _titleStyle.CalcHeight(new GUIContent(_current.Title), width);
                GUI.Label(new Rect(x, y, width, titleHeight), _current.Title, _titleStyle);
                y += titleHeight + 2f;
            }

            if (string.IsNullOrEmpty(_current.Body) == false)
            {
                float bodyHeight = _bodyStyle.CalcHeight(new GUIContent(_current.Body), width);
                GUI.Label(new Rect(x, y, width, bodyHeight), _current.Body, _bodyStyle);
                y += bodyHeight + 2f;
            }

            if (_current.OnClick != null && string.IsNullOrEmpty(_current.ClickHint) == false)
            {
                GUI.Label(new Rect(x, y, width, _hintStyle.lineHeight + 4f), _current.ClickHint, _hintStyle);
            }

            //== 아래쪽 꼬리. 말풍선이 캐릭터를 가리키게 한다
            float tailX = Mathf.Clamp(_anchor.x, _rect.x + 12f, _rect.xMax - 12f);
            GUI.Label(new Rect(tailX - 8f, _rect.yMax - 6f, 16f, 14f), "▼", _hintStyle);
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
            return _current != null && _hasRect && _rect.Contains(new Vector2(screenPosition.x, Screen.height - screenPosition.y));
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
            float width = Mathf.Clamp(MeasureWidth(), MinWidth, MaxWidth);
            float inner = width - Padding * 2f;
            float height = Padding * 2f;
            if (string.IsNullOrEmpty(_current.Title) == false)
            {
                height += _titleStyle.CalcHeight(new GUIContent(_current.Title), inner) + 2f;
            }

            if (string.IsNullOrEmpty(_current.Body) == false)
            {
                height += _bodyStyle.CalcHeight(new GUIContent(_current.Body), inner) + 2f;
            }

            if (_current.OnClick != null && string.IsNullOrEmpty(_current.ClickHint) == false)
            {
                height += _hintStyle.lineHeight + 4f;
            }

            if (_hasAnchor == false)
            {
                _anchor = new Vector2(Screen.width * 0.5f, Screen.height * 0.3f);
            }

            //== 앵커는 왼쪽 아래 원점이므로 IMGUI(왼쪽 위 원점)로 바꾼다
            float anchorY = Screen.height - _anchor.y;
            float x = Mathf.Clamp(_anchor.x - width * 0.5f, 0f, Mathf.Max(0f, Screen.width - width));
            float y = Mathf.Clamp(anchorY - height - GapAboveAnchor, 0f, Mathf.Max(0f, Screen.height - height));
            _rect = new Rect(x, y, width, height);
            _hasRect = true;
        }

        //== 줄바꿈 없이 가장 긴 줄 너비. 최대 너비를 넘으면 줄바꿈된다
        private float MeasureWidth()
        {
            float width = 0f;
            if (string.IsNullOrEmpty(_current.Title) == false)
            {
                width = Mathf.Max(width, _titleStyle.CalcSize(new GUIContent(_current.Title)).x);
            }

            if (string.IsNullOrEmpty(_current.Body) == false)
            {
                string[] lines = _current.Body.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    width = Mathf.Max(width, _bodyStyle.CalcSize(new GUIContent(lines[i])).x);
                }
            }

            return width + Padding * 2f + 4f;
        }

        private void EnsureStyles()
        {
            if (_bubbleStyle != null && _stylesFontSize == _fontSize)
            {
                return;
            }

            _baseStyles = DashboardStyles.Create(_fontSize);
            _stylesFontSize = _fontSize;

            _bubbleStyle = new GUIStyle(_baseStyles.Window) { padding = new RectOffset(0, 0, 0, 0) };
            _titleStyle = new GUIStyle(_baseStyles.Label) { fontStyle = FontStyle.Bold };
            _titleStyle.normal.textColor = DashboardStyles.AccentColor;
            _bodyStyle = new GUIStyle(_baseStyles.Label);
            _hintStyle = new GUIStyle(_baseStyles.MutedLabel) { fontSize = Mathf.Max(10, _fontSize - 3), alignment = TextAnchor.MiddleLeft, wordWrap = false };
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

        #endregion
    }
}
