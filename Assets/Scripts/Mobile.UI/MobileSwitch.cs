using System;
using DesktopSchedule.Core.Common;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 켜기/끄기 스위치. 데스크톱 UiControls 의 스위치와 같은 모양입니다: 둥근 판 안에 흰 손잡이와 '켜짐/꺼짐' 글.
    /// </summary>
    /// <remarks>
    /// 꺼지면 회청색 판(Track, 테두리 없음)에 손잡이가 왼쪽, 켜지면 강조색 판에 손잡이가 오른쪽입니다. 크기는 MobileTheme.SwitchWidth × SwitchHeight 로 정해져 있어
    /// 레이아웃 그룹 안에서 늘어나지 않습니다. 글은 언어가 바뀌면 Refresh 로 다시 씁니다.
    /// </remarks>
    public sealed class MobileSwitch
    {
        #region Fields

        private readonly Button _button;
        private readonly RectTransform _knob;
        private readonly Text _label;
        private readonly Action<bool> _onToggle;
        private bool _isOn;

        #endregion

        #region Initialization

        public MobileSwitch(Transform parent, Action<bool> onToggle)
        {
            _onToggle = onToggle;
            _button = MobileUi.CreateButton("Switch", parent, string.Empty, MobileTheme.SmallSize, MobileTheme.Row, MobileTheme.RowPressed, MobileTheme.Ink, Toggle);
            LayoutElement element = _button.gameObject.AddComponent<LayoutElement>();
            element.minWidth = MobileTheme.SwitchWidth;
            element.preferredWidth = MobileTheme.SwitchWidth;
            element.flexibleWidth = 0f;
            element.minHeight = MobileTheme.SwitchHeight;
            element.preferredHeight = MobileTheme.SwitchHeight;
            element.flexibleHeight = 0f;
            RectTransform rect = (RectTransform)_button.transform;
            rect.sizeDelta = new Vector2(MobileTheme.SwitchWidth, MobileTheme.SwitchHeight);

            _label = _button.GetComponentInChildren<Text>();
            MobileUi.SetBold(_label);

            float knobSize = MobileTheme.SwitchHeight - KnobInset * 2f;
            Image knob = MobileUi.CreateImage("Knob", _button.transform, Color.white);
            MobileSkin.Apply(knob, Color.white, Color.clear, knobSize * 0.5f, 0f);
            knob.raycastTarget = false;
            _knob = knob.rectTransform;
            _knob.anchorMin = new Vector2(0f, 0.5f);
            _knob.anchorMax = new Vector2(0f, 0.5f);
            _knob.pivot = new Vector2(0f, 0.5f);
            _knob.sizeDelta = new Vector2(knobSize, knobSize);
            Apply();
        }

        #endregion

        #region Constants

        private const float KnobInset = 8f;

        #endregion

        #region Properties

        public bool IsOn
        {
            get { return _isOn; }
            set
            {
                _isOn = value;
                Apply();
            }
        }

        public GameObject GameObject
        {
            get { return _button.gameObject; }
        }

        #endregion

        #region Public API

        /// <summary>눌렀을 때처럼 바꾸고 알립니다(줄 전체를 눌렀을 때).</summary>
        public void Flip()
        {
            Toggle();
        }

        /// <summary>'켜짐/꺼짐' 글을 지금 언어로 다시 씁니다.</summary>
        public void Refresh()
        {
            Apply();
        }

        #endregion

        #region Private Helpers

        private void Toggle()
        {
            _isOn = _isOn == false;
            Apply();
            _onToggle?.Invoke(_isOn);
        }

        private void Apply()
        {
            float height = MobileTheme.SwitchHeight;
            float radius = height * 0.5f;
            MobileUi.SetButtonColors(_button, _isOn ? MobileTheme.Accent : MobileTheme.Track, _isOn ? MobileTheme.AccentPressed : MobileTheme.TrackPressed, radius);
            float knobSize = height - KnobInset * 2f;
            _knob.anchorMin = new Vector2(_isOn ? 1f : 0f, 0.5f);
            _knob.anchorMax = _knob.anchorMin;
            _knob.pivot = new Vector2(_isOn ? 1f : 0f, 0.5f);
            _knob.anchoredPosition = new Vector2(_isOn ? -KnobInset : KnobInset, 0f);

            MobileUi.ApplyFont(_label);
            _label.text = Texts.Get(_isOn ? "common.on" : "common.off");
            _label.color = _isOn ? MobileTheme.InkOnAccent : MobileTheme.Ink;
            RectTransform labelRect = _label.rectTransform;
            labelRect.offsetMin = new Vector2(_isOn ? KnobInset * 2f : knobSize + KnobInset * 2f, 0f);
            labelRect.offsetMax = new Vector2(_isOn ? -(knobSize + KnobInset * 2f) : -KnobInset * 2f, 0f);
        }

        #endregion
    }
}
