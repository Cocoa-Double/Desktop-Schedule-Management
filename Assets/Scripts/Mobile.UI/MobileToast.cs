using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 화면 아래(탭 줄과 입력 줄 위)에 잠깐 떴다 사라지는 알약 모양 한 줄 알림. 저장했다거나 공유에 실패했다는 것처럼 답이 필요 없는 결과를 알립니다.
    /// </summary>
    /// <remarks>
    /// 새 알림이 오면 앞의 것을 바로 바꿉니다. 너비는 글 길이에 맞추고(화면 너비 안), 나타나고 사라질 때 0.15초 동안 서서히 바뀝니다.
    /// 시간은 Tick 으로 확인합니다(MobileApp.Update). 하루·할 일 화면의 입력 줄을 가리지 않게 그 위에 띄웁니다.
    /// </remarks>
    public sealed class MobileToast
    {
        #region Constants

        private const float ShowSeconds = 3.5f;
        private const float FadeSeconds = 0.15f;
        private const float Height = 112f;
        private const float MinWidth = 360f;

        #endregion

        #region Fields

        private readonly RectTransform _root;
        private readonly CanvasGroup _group;
        private readonly Text _label;
        private float _shownAt = -1f;
        private float _hideAt = -1f;

        #endregion

        #region Initialization

        public MobileToast(RectTransform parent)
        {
            Image background = MobileUi.CreateImage("Toast", parent, Color.white);
            MobileSkin.Apply(background, MobileTheme.Toast, Color.clear, Height * 0.5f, 0f);
            background.raycastTarget = false;
            _root = background.rectTransform;
            Vector2 bottom = new Vector2(0.5f, 0f);
            MobileUi.Place(_root, bottom, bottom, new Vector2(MinWidth, Height), new Vector2(0f, MobileTheme.TabBarHeight + MobileTheme.InputBarHeight + MobileTheme.Gap));
            _group = background.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;

            //== 밝은 테마는 어두운 알림에 흰 글, 어두운 테마는 밝은 알림에 진한 글
            _label = MobileUi.CreateText("Label", _root, string.Empty, MobileTheme.SmallSize, MobileTheme.IsDark ? MobileTheme.Panel : Color.white, TextAnchor.MiddleCenter);
            MobileUi.Stretch(_label.rectTransform);
            _label.rectTransform.offsetMin = new Vector2(MobileTheme.Padding, 0f);
            _label.rectTransform.offsetMax = new Vector2(-MobileTheme.Padding, 0f);
            _label.horizontalOverflow = HorizontalWrapMode.Wrap;
            _label.verticalOverflow = VerticalWrapMode.Overflow;
            _root.gameObject.SetActive(false);
        }

        #endregion

        #region Public API

        public void Show(string message)
        {
            MobileUi.ApplyFont(_label);
            _label.text = message ?? string.Empty;

            //== 글 길이에 맞춘 너비(부모 너비 - 양쪽 여백까지). 넘치면 줄을 바꾸고 줄 수만큼 높아진다(위로 늘어남)
            float maxWidth = ((RectTransform)_root.parent).rect.width - MobileTheme.Padding * 2f;
            float width = Mathf.Clamp(_label.preferredWidth + MobileTheme.Padding * 2f, MinWidth, Mathf.Max(MinWidth, maxWidth));
            _root.sizeDelta = new Vector2(width, Height);
            float height = Mathf.Max(Height, Mathf.Ceil(_label.preferredHeight) + MobileTheme.Gap * 2f);
            if (height > Height)
            {
                _root.sizeDelta = new Vector2(width, height);
            }

            bool wasShown = _root.gameObject.activeSelf && _hideAt >= 0f;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            _shownAt = wasShown ? Time.unscaledTime - FadeSeconds : Time.unscaledTime;
            _hideAt = Time.unscaledTime + ShowSeconds;
            _group.alpha = wasShown ? 1f : 0f;
        }

        public void Tick(float now)
        {
            if (_hideAt < 0f)
            {
                return;
            }

            if (now >= _hideAt + FadeSeconds)
            {
                _hideAt = -1f;
                _root.gameObject.SetActive(false);
                return;
            }

            float fadeIn = Mathf.Clamp01((now - _shownAt) / FadeSeconds);
            float fadeOut = Mathf.Clamp01((_hideAt + FadeSeconds - now) / FadeSeconds);
            float alpha = Mathf.Min(fadeIn, fadeOut);
            //== 다 보이는 동안(3초 남짓)은 같은 값을 넣지 않는다(Canvas 를 다시 그리게 하지 않게)
            if (_group.alpha != alpha)
            {
                _group.alpha = alpha;
            }
        }

        #endregion
    }
}
