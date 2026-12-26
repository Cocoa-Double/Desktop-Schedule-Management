using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 화면 아래(탭 줄 위)에 잠깐 떴다 사라지는 한 줄 알림. 받은 일정을 넣었다거나 공유에 실패했다는 것처럼 답이 필요 없는 결과를 알립니다.
    /// </summary>
    /// <remarks>새 알림이 오면 앞의 것을 바로 바꿉니다. 사라지는 시각은 Tick 으로 확인합니다(MobileApp.Update).</remarks>
    public sealed class MobileToast
    {
        #region Constants

        private const float ShowSeconds = 3.5f;

        #endregion

        #region Fields

        private readonly RectTransform _root;
        private readonly Text _label;
        private float _hideAt = -1f;

        #endregion

        #region Initialization

        public MobileToast(RectTransform parent)
        {
            Image background = MobileUi.CreateImage("Toast", parent, new Color(0.12f, 0.12f, 0.14f, 0.92f));
            _root = background.rectTransform;
            _root.anchorMin = new Vector2(0f, 0f);
            _root.anchorMax = new Vector2(1f, 0f);
            _root.pivot = new Vector2(0.5f, 0f);
            _root.offsetMin = new Vector2(MobileTheme.Padding, MobileTheme.TabBarHeight + MobileTheme.Gap * 2f);
            _root.offsetMax = new Vector2(-MobileTheme.Padding, MobileTheme.TabBarHeight + MobileTheme.Gap * 2f + MobileTheme.RowHeight * 1.2f);
            background.raycastTarget = false;

            _label = MobileUi.CreateText("Label", _root, string.Empty, MobileTheme.BodySize, Color.white, TextAnchor.MiddleCenter);
            MobileUi.Stretch(_label.rectTransform);
            _label.rectTransform.offsetMin = new Vector2(MobileTheme.Padding * 0.5f, 0f);
            _label.rectTransform.offsetMax = new Vector2(-MobileTheme.Padding * 0.5f, 0f);
            _label.horizontalOverflow = HorizontalWrapMode.Wrap;
            _label.raycastTarget = false;
            _root.gameObject.SetActive(false);
        }

        #endregion

        #region Public API

        public void Show(string message)
        {
            _label.font = MobileUi.Font;
            _label.text = message ?? string.Empty;
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            _hideAt = Time.unscaledTime + ShowSeconds;
        }

        public void Tick(float now)
        {
            if (_hideAt >= 0f && now >= _hideAt)
            {
                _hideAt = -1f;
                _root.gameObject.SetActive(false);
            }
        }

        #endregion
    }
}
