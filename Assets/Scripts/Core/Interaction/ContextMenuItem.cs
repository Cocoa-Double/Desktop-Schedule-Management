using System;

namespace DesktopSchedule.Core.Interaction
{
    /// <summary>
    /// 우클릭 메뉴의 항목 하나입니다. 무엇을 보여 줄지(UI)와 고르면 무엇을 할지(App)를 잇는 순수 모델입니다.
    /// </summary>
    /// <remarks>
    /// UI 는 이 모델만 보고 그리며, 실행할 일은 항목을 만드는 App 이 정합니다. 그래서 UI 와 Character 가 서로를 몰라도 됩니다.
    /// </remarks>
    public sealed class ContextMenuItem
    {
        #region Fields

        private readonly string _label;
        private readonly Action _onSelected;
        private readonly bool _isChecked;
        private readonly bool _isSeparator;

        #endregion

        #region Properties

        /// <summary>표시할 글자.</summary>
        public string Label
        {
            get { return _label; }
        }

        /// <summary>지금 선택된 상태로 표시할지. 예: 재생 중인 애니메이션.</summary>
        public bool IsChecked
        {
            get { return _isChecked; }
        }

        /// <summary>구분선인지.</summary>
        public bool IsSeparator
        {
            get { return _isSeparator; }
        }

        /// <summary>고를 수 있는지. 실행할 일이 없으면 흐리게 표시합니다.</summary>
        public bool IsEnabled
        {
            get { return _isSeparator == false && _onSelected != null; }
        }

        #endregion

        #region Initialization

        public ContextMenuItem(string label, Action onSelected, bool isChecked = false)
            : this(label, onSelected, isChecked, false)
        {
        }

        private ContextMenuItem(string label, Action onSelected, bool isChecked, bool isSeparator)
        {
            _label = label ?? string.Empty;
            _onSelected = onSelected;
            _isChecked = isChecked;
            _isSeparator = isSeparator;
        }

        /// <summary>구분선 항목을 만듭니다.</summary>
        public static ContextMenuItem CreateSeparator()
        {
            return new ContextMenuItem(string.Empty, null, false, true);
        }

        #endregion

        #region Public API

        /// <summary>항목을 실행합니다. 고를 수 없는 항목이면 아무것도 하지 않습니다.</summary>
        public void Select()
        {
            if (IsEnabled == false)
            {
                return;
            }

            _onSelected.Invoke();
        }

        #endregion
    }
}
