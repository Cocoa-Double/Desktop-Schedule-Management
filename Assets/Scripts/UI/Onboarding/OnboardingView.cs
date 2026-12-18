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

            GUILayout.Label(Texts.Format("onboarding.progress", _index + 1, _steps.Count), s.SmallLabel);
            GUILayout.Label(Texts.Get(step.TitleKey), s.Title);
            GUILayout.Space(s.Px(6f));

            //== 줄바꿈 글은 가로 묶음 안에서 높이를 잘못 재므로 너비를 직접 준다(세로 스크롤바 자리는 뺀다)
            float contentWidth = area.width - s.Px(18f);
            _scroll = GUILayout.BeginScrollView(_scroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.ExpandHeight(true));
            GUILayout.Label(Texts.Get(step.BodyKey), s.Label, GUILayout.Width(contentWidth));
            if (step.Page != null)
            {
                GUILayout.Space(s.Px(12f));
                DrawRows(step.Page, contentWidth);
            }

            GUILayout.EndScrollView();
            GUILayout.Space(s.Px(8f));
            DrawFooter();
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

                GUILayout.BeginVertical(GUILayout.Width(textWidth));
                GUILayout.Label(Texts.Get(row.LabelKey), s.StrongLabel, GUILayout.Width(textWidth));
                if (string.IsNullOrEmpty(row.DescriptionKey) == false)
                {
                    GUILayout.Space(s.Px(2f));
                    GUILayout.Label(Texts.Get(row.DescriptionKey), s.SmallLabel, GUILayout.Width(textWidth));
                }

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
            _rowStyle = new GUIStyle(s.SettingRow)
            {
                padding = new RectOffset(s.PxInt(14f), s.PxInt(14f), s.PxInt(10f), s.PxInt(10f)),
                margin = new RectOffset(0, 0, 0, s.PxInt(8f))
            };
        }

        private void DrawControl(SettingsRow row)
        {
            UiStyles s = _styles;
            switch (row)
            {
                case SettingsToggleRow toggle:
                {
                    Rect rect = GUILayoutUtility.GetRect(s.Px(64f), s.Px(28f), GUILayout.ExpandWidth(false));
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
                    if (UiControls.LayoutButton("◀", s.SecondaryButton, GUILayout.ExpandWidth(false)) && count > 0)
                    {
                        _deferred.Add(() => choice.Set((index - 1 + count) % count));
                    }

                    string text = index >= 0 && index < count ? options[index] : "-";
                    GUILayout.Label(text, s.StrongLabel, GUILayout.MinWidth(s.Px(110f)), GUILayout.ExpandWidth(false));
                    if (UiControls.LayoutButton("▶", s.SecondaryButton, GUILayout.ExpandWidth(false)) && count > 0)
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

        private void DrawFooter()
        {
            UiStyles s = _styles;
            bool isLast = _index >= _steps.Count - 1;
            GUILayout.BeginHorizontal();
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
