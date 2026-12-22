using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.UI.Dashboard;
using DesktopSchedule.UI.Settings;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Onboarding
{
    /// <summary>
    /// 첫 실행 안내 창. 쪽마다 제목·설명과 바로 바꿀 설정 몇 줄을 보여 주고, 이전·다음·건너뛰기로 넘깁니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 화면 가운데에 뜨며 옮길 수 없습니다. Esc 나 '건너뛰기', 마지막 쪽의 '시작하기' 로 닫히고, 어느 쪽이든 Finished 를 보냅니다(다시 띄우지 않게).
    /// 설정 줄은 스위치, ◀ 값 ▶ 선택, 단추, 단축키 보기(바꾸기는 설정 창에서)만 그립니다. 쓸 수 없는 줄(IsEnabled false)은 숨깁니다.
    /// </para>
    /// <para>
    /// 같은 오브젝트의 ScreenPanelHitTester 가 열린 동안 창 위 클릭을 받게 합니다. 설정 창보다 위에 그립니다.
    /// </para>
    /// </remarks>
    public sealed class OnboardingView : MonoBehaviour, IScreenPanel
    {
        #region Constants

        //== 설정 창(-55)보다 위, 말풍선(-60)보다 아래
        private const int GuiDepth = -58;

        //== 오른쪽 조작 칸 너비(UI 크기 1배 기준)
        private const float ControlWidth = 190f;

        #endregion

        #region Fields

        [Tooltip("글자 크기(UI 크기 1배 기준).")]
        [SerializeField]
        private int _fontSize = 14;

        [Tooltip("창 크기(UI 크기 1배 기준, 픽셀).")]
        [SerializeField]
        private Vector2 _size = new Vector2(560f, 500f);

        private readonly List<OnboardingStep> _steps = new List<OnboardingStep>();
        private readonly DeferredActions _deferred = new DeferredActions();
        private int _index;
        private bool _isOpen;
        private Rect _rect;
        private Vector2 _scroll;
        private UiStyles _styles;

        //== 설정 줄 모양에 안쪽 여백·줄 간격을 더한 복사본. 원본이 바뀌면(배율) 다시 만든다
        private GUIStyle _rowSource;
        private GUIStyle _rowStyle;
        private GUIStyle _arrowButton;
        private GUIStyle _choiceValue;

        #endregion

        #region Events

        /// <summary>끝까지 봤거나 건너뛰었다. 다시 띄우지 않도록 앱이 기록합니다.</summary>
        public event Action Finished;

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
            if (_isOpen == false || _steps.Count == 0)
            {
                return;
            }

            GUI.depth = GuiDepth;
            _styles = UiStyles.Get(_fontSize);
            _styles.Begin();
            _deferred.RunOnLayout();

            Vector2 size = _size * _styles.Scale;
            size.x = Mathf.Min(size.x, Screen.width);
            size.y = Mathf.Min(size.y, Screen.height);
            _rect = new Rect((Screen.width - size.x) * 0.5f, (Screen.height - size.y) * 0.5f, size.x, size.y);

            Event current = Event.current;
            if (current.type == EventType.KeyDown && current.keyCode == KeyCode.Escape)
            {
                current.Use();
                Finish();
                return;
            }

            DrawWindow();
        }

        #endregion

        #region Public API

        /// <summary>안내를 처음 쪽부터 엽니다.</summary>
        public void Open(IReadOnlyList<OnboardingStep> steps)
        {
            _steps.Clear();
            if (steps != null)
            {
                for (int i = 0; i < steps.Count; i++)
                {
                    if (steps[i] != null)
                    {
                        _steps.Add(steps[i]);
                    }
                }
            }

            _index = 0;
            _scroll = Vector2.zero;
            _isOpen = _steps.Count > 0;
        }

        public bool ContainsScreenPoint(Vector2 screenPosition)
        {
            return _isOpen && _rect.Contains(new Vector2(screenPosition.x, Screen.height - screenPosition.y));
        }

        #endregion

        #region Private Helpers

        private void DrawWindow()
        {
            UiStyles s = _styles;
            if (Event.current.type == EventType.Repaint)
            {
                s.Window.Draw(_rect, false, false, false, false);
            }

            OnboardingStep step = _steps[Mathf.Clamp(_index, 0, _steps.Count - 1)];
            float padding = s.Px(20f);
            Rect area = new Rect(_rect.x + padding, _rect.y + padding, _rect.width - padding * 2f, _rect.height - padding * 2f);
            GUILayout.BeginArea(area);

            //== 줄바꿈 글은 가로 묶음 안에서 높이를 잘못 재므로 너비를 직접 준다. 스크롤 안팎 모두 같은 너비(세로 스크롤바 자리 뺌)로 맞춰
            //== 제목 가운데·설정 줄 오른쪽 끝·아래 단추 줄 오른쪽 끝이 한 줄에 서게 한다
            float contentWidth = UiControls.ListWidth(area.width, s);
            float textWidth = contentWidth - s.Label.margin.horizontal;
            GUILayout.Label(Texts.Format("onboarding.progress", _index + 1, _steps.Count), s.SmallLabel, GUILayout.Width(textWidth));
            GUILayout.Label(Texts.Get(step.TitleKey), s.Title, GUILayout.Width(textWidth));
            GUILayout.Space(s.Px(6f));

            _scroll = UiControls.BeginVerticalScroll(_scroll, GUILayout.ExpandHeight(true));
            GUILayout.Label(Texts.Get(step.BodyKey), s.Label, GUILayout.Width(textWidth));
            if (step.Page != null)
            {
                GUILayout.Space(s.Px(12f));
                DrawRows(step.Page, textWidth);
            }

            GUILayout.EndScrollView();
            GUILayout.Space(s.Px(8f));
            DrawFooter(contentWidth);
            GUILayout.EndArea();
        }

        //== 한 줄 = [이름·설명(줄바꿈) | 조작]. 줄 안쪽 여백과 줄 사이 간격을 두고, 글 칸 너비는 직접 정한다
        private void DrawRows(SettingsPage page, float width)
        {
            UiStyles s = _styles;
            EnsureRowStyle(s);
            float controlWidth = s.Px(ControlWidth);
            float badgeSize = s.Px(22f);
            for (int i = 0; i < page.Rows.Count; i++)
            {
                SettingsRow row = page.Rows[i];
                if (row is SettingsHeaderRow || row.IsEnabled == false)
                {
                    continue;
                }

                bool hasBadge = string.IsNullOrEmpty(row.BadgeText) == false;
                float badgeWidth = hasBadge ? badgeSize + s.Px(8f) : 0f;
                float textWidth = Mathf.Max(s.Px(80f), width - _rowStyle.padding.horizontal - controlWidth - s.Px(12f) - badgeWidth);
                GUILayout.BeginHorizontal(_rowStyle, GUILayout.Width(width));
                if (hasBadge)
                {
                    GUILayout.BeginVertical(GUILayout.Width(badgeSize));
                    GUILayout.FlexibleSpace();
                    UiBadge.Layout(badgeSize, row.BadgeText, row.BadgeColor, s);
                    GUILayout.FlexibleSpace();
                    GUILayout.EndVertical();
                    GUILayout.Space(s.Px(8f));
                }

                //== 이름·설명은 조작 칸처럼 줄 높이 가운데에 둔다(조작이 더 높으면 글만 위에 붙지 않게). 글 너비는 바깥 여백을 빼고 준다
                float labelWidth = textWidth - s.StrongLabel.margin.horizontal;
                GUILayout.BeginVertical(GUILayout.Width(textWidth));
                GUILayout.FlexibleSpace();
                GUILayout.Label(Texts.Get(row.LabelKey), s.StrongLabel, GUILayout.Width(labelWidth));
                if (string.IsNullOrEmpty(row.DescriptionKey) == false)
                {
                    GUILayout.Space(s.Px(2f));
                    GUILayout.Label(Texts.Get(row.DescriptionKey), s.SmallLabel, GUILayout.Width(labelWidth));
                }

                GUILayout.FlexibleSpace();
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                GUILayout.BeginVertical(GUILayout.Width(controlWidth));
                GUILayout.FlexibleSpace();
                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                DrawControl(row);
                GUILayout.EndHorizontal();
                GUILayout.FlexibleSpace();
                GUILayout.EndVertical();
                GUILayout.EndHorizontal();
            }
        }

        private void EnsureRowStyle(UiStyles s)
        {
            if (_rowSource == s.SettingRow)
            {
                return;
            }

            _rowSource = s.SettingRow;
            //== 줄 상자의 왼쪽·오른쪽 끝을 위 설명 글(Label 바깥 여백)과 아래 단추 줄 끝에 맞춘다
            _rowStyle = new GUIStyle(s.SettingRow)
            {
                padding = new RectOffset(s.PxInt(14f), s.PxInt(14f), s.PxInt(10f), s.PxInt(10f)),
                margin = new RectOffset(s.Label.margin.left, s.Label.margin.right, 0, s.PxInt(8f))
            };

            //== ◀ 값 ▶: 화살표는 정사각형, 값 글은 같은 높이·바깥 여백으로 가운데 정렬
            RectOffset buttonMargin = s.SecondaryButton.margin;
            _arrowButton = new GUIStyle(s.SecondaryButton) { padding = new RectOffset() };
            _choiceValue = new GUIStyle(s.StrongLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Clip,
                margin = new RectOffset(buttonMargin.left, buttonMargin.right, buttonMargin.top, buttonMargin.bottom),
                padding = new RectOffset()
            };
        }

        private void DrawControl(SettingsRow row)
        {
            UiStyles s = _styles;
            switch (row)
            {
                case SettingsToggleRow toggle:
                {
                    //== 다른 조작(단추·글)과 같은 오른쪽 바깥 여백을 두어 오른쪽 끝을 맞춘다
                    Rect rect = GUILayoutUtility.GetRect(GUIContent.none, s.TextField, GUILayout.Width(s.Px(64f)), GUILayout.Height(s.Px(28f)));
                    bool value = toggle.Get();
                    bool next = UiControls.Switch(rect, value, s);
                    if (next != value)
                    {
                        _deferred.Add(() => toggle.Set(next));
                    }

                    break;
                }

                case SettingsChoiceRow choice:
                {
                    IReadOnlyList<string> options = choice.Options();
                    int count = options != null ? options.Count : 0;
                    int index = choice.Get();
                    //== [◀] 값 [▶]: 모두 같은 높이. 값 칸 너비를 고정해 값 길이가 바뀌어도 화살표가 움직이지 않는다
                    float h = s.Px(UiControls.FieldHeight);
                    float valueWidth = Mathf.Max(s.Px(60f), s.Px(ControlWidth) - (h + _arrowButton.margin.horizontal) * 2f - _choiceValue.margin.horizontal);
                    if (UiControls.LayoutButton("◀", _arrowButton, GUILayout.Width(h), GUILayout.Height(h)) && count > 0)
                    {
                        _deferred.Add(() => choice.Set((index - 1 + count) % count));
                    }

                    string text = index >= 0 && index < count ? options[index] : "-";
                    GUILayout.Label(text, _choiceValue, GUILayout.Width(valueWidth), GUILayout.Height(h));
                    if (UiControls.LayoutButton("▶", _arrowButton, GUILayout.Width(h), GUILayout.Height(h)) && count > 0)
                    {
                        _deferred.Add(() => choice.Set((index + 1) % count));
                    }

                    break;
                }

                case SettingsButtonRow button:
                    if (UiControls.LayoutButton(Texts.Get(button.ButtonKey), s.Button, GUILayout.ExpandWidth(false)))
                    {
                        _deferred.Add(button.OnClick);
                    }

                    break;

                case SettingsHotkeyRow hotkey:
                {
                    HotkeyBinding binding = hotkey.Get();
                    GUILayout.Label(binding.IsEmpty ? Texts.Get("settings.hotkey.none") : binding.ToString(), s.StrongLabel, GUILayout.ExpandWidth(false));
                    break;
                }
            }
        }

        //== 단추 줄은 스크롤 안 내용과 같은 너비로 그려 오른쪽 끝을 설정 줄과 맞춘다
        private void DrawFooter(float width)
        {
            UiStyles s = _styles;
            bool isLast = _index >= _steps.Count - 1;
            GUILayout.BeginHorizontal(GUILayout.Width(width));
            if (isLast == false && UiControls.LayoutButton(Texts.Get("onboarding.skip"), s.SecondaryButton, GUILayout.ExpandWidth(false)))
            {
                _deferred.Add(Finish);
            }

            GUILayout.FlexibleSpace();
            if (_index > 0 && UiControls.LayoutButton(Texts.Get("onboarding.back"), s.SecondaryButton, GUILayout.ExpandWidth(false)))
            {
                _deferred.Add(() => Move(-1));
            }

            if (UiControls.LayoutButton(Texts.Get(isLast ? "onboarding.start" : "onboarding.next"), s.Button, GUILayout.ExpandWidth(false)))
            {
                _deferred.Add(isLast ? (Action)Finish : () => Move(1));
            }

            GUILayout.EndHorizontal();
        }

        private void Move(int delta)
        {
            _index = Mathf.Clamp(_index + delta, 0, _steps.Count - 1);
            _scroll = Vector2.zero;
        }

        private void Finish()
        {
            if (_isOpen == false)
            {
                return;
            }

            _isOpen = false;
            GUIUtility.keyboardControl = 0;
            Finished?.Invoke();
        }

        #endregion
    }
}
