using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Notification;
using DesktopSchedule.UI.Theme;
using UnityEngine;

namespace DesktopSchedule.UI.Bubble
{
    /// <summary>
    /// 캐릭터 머리 위에 안 읽은 알림이 있는 앱을 띄웁니다. 이 PC 에 설치된 앱의 아이콘(UiAppIcons)을 그대로 그리고, 없으면 짧은 이름 동그라미를 그립니다. 위에는 그 앱의 안 읽은 개수를 붙입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 자리는 HeadBadgeLayout 이 정합니다. 1개면 머리 바로 위 가운데, 2개면 가운데를 두고 좌우로 하나씩, 그 이상도 가운데 기준으로 대칭이 되게 호를 따라 퍼집니다.
    /// 앱이 매 프레임 SetAnchor 로 머리 위치(화면 좌표)를 넣어 줍니다(말풍선과 같은 기준).
    /// </para>
    /// <para>
    /// 누르면 그 앱만 고른 알림 탭이 열리고(Clicked), 오른쪽 단추로 누르면 그 앱 알림을 모두 읽음으로 합니다(ReadRequested). 커서를 올리면 앱 이름과 개수를 아래에 보입니다.
    /// 말풍선이 떠 있는 동안(IsSuppressed), 앱이 숨기라고 한 동안(IsHidden: 설정 끔, 발표 중), 캐릭터가 숨겨진 동안(IsCharacterHidden)은 그리지 않습니다.
    /// 그리기는 GUILayout 없이 사각형을 직접 계산합니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class NotificationHeadBadgesView : MonoBehaviour, IScreenPanel
    {
        #region Constants

        //== UI 크기 1배 기준. 그릴 때 배율을 곱한다
        private const float Diameter = 34f;
        private const float ArcRadius = 96f;
        private const float ArcStepDegrees = 26f;
        private const float GapAboveAnchor = 6f;
        private const float CountHeight = 16f;
        private const float CountOverlap = 6f;
        private const float LabelInset = 5f;

        //== 대시보드 창(-50)보다 아래, 말풍선(-60)보다 아래
        private const int GuiDepth = -45;

        #endregion

        #region Fields

        [Tooltip("글자 크기.")]
        [SerializeField]
        private int _fontSize = 14;

        private readonly List<HeadBadge> _badges = new List<HeadBadge>();

        //== 동그라미·개수 사각형(IMGUI 좌표). 그릴 때 계산해 누른 곳 판정에 쓴다
        private readonly List<Rect> _circleRects = new List<Rect>();
        private readonly List<Rect> _countRects = new List<Rect>();

        //== 동그라미 안 글. 배지·언어·배율이 바뀔 때만 다시 고른다
        private readonly List<string> _labels = new List<string>();
        private int _labelsTextVersion = -1;
        private int _labelsGeneration = -1;
        private int _labelFontSize;

        private Vector2 _anchor;
        private bool _hasAnchor;
        private UiStyles _styles;
        private GUIStyle _hoverStyle;

        #endregion

        #region Events

        /// <summary>동그라미를 눌렀을 때. 그 앱(기타 묶음은 Etc, '+n' 은 null).</summary>
        public event Action<NotificationApp?> Clicked;

        /// <summary>동그라미를 오른쪽 단추로 눌렀을 때. 그 앱 알림을 모두 읽음으로 하라는 뜻('+n' 은 null).</summary>
        public event Action<NotificationApp?> ReadRequested;

        #endregion

        #region Properties

        /// <summary>말풍선이 떠 있어 잠시 감출지. 앱이 매 프레임 넣습니다.</summary>
        public bool IsSuppressed { get; set; }

        /// <summary>설정·발표 중 등으로 감출지(알림 쪽이 넣음).</summary>
        public bool IsHidden { get; set; }

        /// <summary>캐릭터가 숨겨져 있어 감출지(말풍선 쪽이 매 프레임 넣음).</summary>
        public bool IsCharacterHidden { get; set; }

        /// <summary>띄울 동그라미가 있는지(감춤과 상관없이).</summary>
        public bool HasBadges
        {
            get { return _badges.Count > 0; }
        }

        public bool IsOpen
        {
            get { return _badges.Count > 0 && _hasAnchor && IsSuppressed == false && IsHidden == false && IsCharacterHidden == false; }
        }

        #endregion

        #region Unity Events

        private void OnGUI()
        {
            if (IsOpen == false)
            {
                _circleRects.Clear();
                _countRects.Clear();
                return;
            }

            GUI.depth = GuiDepth;
            EnsureStyles();
            _styles.Begin();
            Layout();

            Event current = Event.current;
            if (current.type == EventType.MouseDown)
            {
                int index = Find(current.mousePosition);
                if (index >= 0)
                {
                    current.Use();
                    UiControls.RaiseClicked();
                    HeadBadge badge = _badges[index];
                    NotificationApp? app = badge.IsMore ? (NotificationApp?)null : badge.App;
                    if (current.button == 1)
                    {
                        ReadRequested?.Invoke(app);
                    }
                    else
                    {
                        Clicked?.Invoke(app);
                    }
                }

                return;
            }

            if (current.type != EventType.Repaint)
            {
                return;
            }

            int hovered = Find(current.mousePosition);
            for (int i = 0; i < _badges.Count; i++)
            {
                HeadBadge badge = _badges[i];
                //== 설치된 앱의 아이콘이 있으면 자르지 않고 원래 모양 그대로, 없으면 짧은 이름 동그라미
                Texture icon = badge.IsMore ? null : UiAppIcons.Get(badge.App);
                if (icon != null)
                {
                    GUI.DrawTexture(_circleRects[i], icon, ScaleMode.ScaleToFit, true);
                }
                else
                {
                    int color = badge.IsMore ? NotificationApps.Get(NotificationApp.Etc).BadgeColor : NotificationApps.Get(badge.App).BadgeColor;
                    UiBadge.DrawRound(_circleRects[i], _labels[i], color, _styles, _labelFontSize);
                }

                UiBadge.DrawRound(_countRects[i], HeadBadgeLayout.CountText(badge.Count), UiBadge.ToRgb(UiTheme.Error), _styles, CountFontSize());
            }

            if (hovered >= 0)
            {
                DrawHoverName(hovered);
            }
        }

        #endregion

        #region Public API

        /// <summary>띄울 동그라미(HeadBadgeLayout.Collect 결과). 비우면 아무것도 그리지 않습니다.</summary>
        public void SetBadges(IReadOnlyList<HeadBadge> badges)
        {
            _badges.Clear();
            if (badges != null)
            {
                for (int i = 0; i < badges.Count && i < HeadBadgeLayout.MaxBadges; i++)
                {
                    _badges.Add(badges[i]);
                }
            }

            _labelsTextVersion = -1;
        }

        /// <summary>동그라미들이 둘러쌀 곳(캐릭터 머리 위). 화면 좌표(왼쪽 아래 원점, 픽셀).</summary>
        public void SetAnchor(Vector2 screenPosition)
        {
            _anchor = screenPosition;
            _hasAnchor = true;
        }

        public bool ContainsScreenPoint(Vector2 screenPosition)
        {
            if (IsOpen == false)
            {
                return false;
            }

            for (int i = 0; i < _circleRects.Count; i++)
            {
                if (UiScreen.Contains(_circleRects[i], screenPosition) || UiScreen.Contains(_countRects[i], screenPosition))
                {
                    return true;
                }
            }

            return false;
        }

        #endregion

        #region Private Helpers

        //== 가운데 동그라미 위쪽이 머리 위 GapAboveAnchor 에 오게 하고, 나머지는 호를 따라 아래로 내려온다. 화면 밖으로 나가면 안쪽으로 당긴다
        private void Layout()
        {
            _circleRects.Clear();
            _countRects.Clear();
            float diameter = _styles.Px(Diameter);
            float countHeight = _styles.Px(CountHeight);
            float anchorY = Screen.height - _anchor.y;
            float topCenterY = anchorY - _styles.Px(GapAboveAnchor) - diameter * 0.5f;
            EnsureLabels(diameter);

            GUIStyle countStyle = UiBadge.RoundTextStyle(_styles, CountFontSize());
            for (int i = 0; i < _badges.Count; i++)
            {
                HeadBadgeLayout.Place(i, _badges.Count, _styles.Px(ArcRadius), ArcStepDegrees, out float offsetX, out float drop);
                float centerX = _anchor.x + offsetX;
                float centerY = topCenterY + drop;
                Rect circle = new Rect(centerX - diameter * 0.5f, centerY - diameter * 0.5f, diameter, diameter);

                string countText = HeadBadgeLayout.CountText(_badges[i].Count);
                float countWidth = Mathf.Max(countHeight, UiControls.TextWidth(countStyle, countText) + _styles.Px(8f));
                Rect count = new Rect(centerX - countWidth * 0.5f, circle.y - countHeight + _styles.Px(CountOverlap), countWidth, countHeight);

                //== 화면 안으로(개수 알약까지 들어가게)
                float shiftX = Mathf.Clamp(circle.x, 0f, Mathf.Max(0f, Screen.width - diameter)) - circle.x;
                float shiftY = Mathf.Clamp(count.y, 0f, Mathf.Max(0f, Screen.height - diameter - countHeight)) - count.y;
                circle.position += new Vector2(shiftX, shiftY);
                count.position += new Vector2(shiftX, shiftY);
                _circleRects.Add(circle);
                _countRects.Add(count);
            }
        }

        //== 동그라미 안 글: 짧은 이름, 안 들어가면 한 단계 작은 글자, 그래도 안 들어가면 첫 글자. '+n' 은 숨은 앱 수
        private void EnsureLabels(float diameter)
        {
            if (_labelsTextVersion == Texts.Version && _labelsGeneration == UiStyles.Generation && _labels.Count == _badges.Count)
            {
                return;
            }

            _labelsTextVersion = Texts.Version;
            _labelsGeneration = UiStyles.Generation;
            _labels.Clear();
            float inner = diameter - _styles.Px(LabelInset) * 2f;
            int normal = Mathf.Max(8, _styles.SmallLabel.fontSize);
            int small = Mathf.Max(8, normal - _styles.PxInt(2f));
            _labelFontSize = normal;
            for (int i = 0; i < _badges.Count; i++)
            {
                string label = LabelOf(_badges[i]);
                if (UiControls.TextWidth(UiBadge.RoundTextStyle(_styles, normal), label) > inner)
                {
                    _labelFontSize = small;
                }

                _labels.Add(label);
            }

            //== 작은 글자로도 안 들어가는 것은 첫 글자로(모든 동그라미가 같은 글자 크기를 쓰게 한 뒤)
            GUIStyle style = UiBadge.RoundTextStyle(_styles, _labelFontSize);
            for (int i = 0; i < _labels.Count; i++)
            {
                if (_badges[i].IsMore == false && UiControls.TextWidth(style, _labels[i]) > inner)
                {
                    _labels[i] = NotificationApps.Get(_badges[i].App).Initial;
                }
            }
        }

        private static string LabelOf(HeadBadge badge)
        {
            if (badge.IsMore)
            {
                return "+" + badge.HiddenApps;
            }

            return Texts.Get(NotificationApps.Get(badge.App).ShortNameKey);
        }

        private int CountFontSize()
        {
            return Mathf.Max(8, _styles.SmallLabel.fontSize - _styles.PxInt(2f));
        }

        private int Find(Vector2 guiPoint)
        {
            for (int i = 0; i < _circleRects.Count; i++)
            {
                if (_circleRects[i].Contains(guiPoint) || _countRects[i].Contains(guiPoint))
                {
                    return i;
                }
            }

            return -1;
        }

        //== 커서를 올린 동그라미 아래에 "카카오톡 3개" 를 작은 판으로(한 줄, 화면 밖이면 당김)
        private void DrawHoverName(int index)
        {
            HeadBadge badge = _badges[index];
            string name = badge.IsMore ? Texts.Format("notification.head.more", badge.HiddenApps) : Texts.Get(NotificationApps.Get(badge.App).NameKey);
            string text = Texts.Format("notification.head.hover", name, badge.Count);
            float width = UiControls.TextWidth(_hoverStyle, text);
            float height = _styles.Px(24f);
            Rect circle = _circleRects[index];
            Rect rect = new Rect(circle.center.x - width * 0.5f, circle.yMax + _styles.Px(4f), width, height);
            rect = UiScreen.ClampToScreen(rect);
            GUI.Label(rect, text, _hoverStyle);
        }

        private void EnsureStyles()
        {
            UiStyles styles = UiStyles.Get(_fontSize);
            if (styles == _styles)
            {
                return;
            }

            _styles = styles;
            _hoverStyle = new GUIStyle(styles.Bubble)
            {
                font = styles.SmallLabel.font,
                fontSize = styles.SmallLabel.fontSize,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                clipping = TextClipping.Clip,
                padding = new RectOffset(styles.PxInt(8f), styles.PxInt(8f), 0, 0)
            };
            _hoverStyle.normal.textColor = UiTheme.Ink;
            _labelsGeneration = -1;
        }

        #endregion
    }
}
