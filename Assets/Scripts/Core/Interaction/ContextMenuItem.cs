using System;

namespace DesktopSchedule.Core.Interaction
{
    /// <summary>
    /// 우클릭 메뉴의 항목 하나입니다. 무엇을 보여 줄지(UI)와 고르면 무엇을 할지(App)를 잇는 순수 모델입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// UI 는 이 모델만 보고 그리며, 실행할 일은 항목을 만드는 App 이 정합니다. 그래서 UI 와 Character 가 서로를 몰라도 됩니다.
    /// </para>
    /// <para>
    /// 모양은 셋입니다. 보통 항목, 맨 위에 옅은 바탕으로 띄우는 머리 줄(Header, 예: 다음 일정), 왼쪽에 체크 상자를 그리는 체크 줄(Check, 예: 오늘 할 일).
    /// 오른쪽 열에 단축키 글(Shortcut)을 붙일 수 있습니다. 메뉴가 단축키를 배우는 자리가 되도록 같은 일을 하는 단축키를 적습니다.
    /// </para>
    /// </remarks>
    public sealed class ContextMenuItem
    {
        #region Nested Types

        public enum Kind
        {
            Normal = 0,

            //== 맨 위 강조 줄(다음 일정 등)
            Header = 1,

            //== 왼쪽에 체크 상자
            Check = 2,

            Separator = 3
        }

        #endregion

        #region Fields

        private readonly string _label;
        private readonly Action _onSelected;
        private readonly bool _isChecked;
        private readonly Kind _kind;
        private string _shortcut;

        #endregion

        #region Properties

        /// <summary>표시할 글자.</summary>
        public string Label
        {
            get { return _label; }
        }

        /// <summary>지금 선택된 상태로 표시할지. 예: 재생 중인 애니메이션, 끝낸 할 일.</summary>
        public bool IsChecked
        {
            get { return _isChecked; }
        }

        public Kind ItemKind
        {
            get { return _kind; }
        }

        /// <summary>구분선인지.</summary>
        public bool IsSeparator
        {
            get { return _kind == Kind.Separator; }
        }

        /// <summary>오른쪽 열에 보일 단축키 글. 없으면 빈 글.</summary>
        public string Shortcut
        {
            get { return _shortcut ?? string.Empty; }
        }

        /// <summary>고를 수 있는지. 실행할 일이 없으면 흐리게 표시합니다.</summary>
        public bool IsEnabled
        {
            get { return _kind != Kind.Separator && _onSelected != null; }
        }

        #endregion

        #region Initialization

        public ContextMenuItem(string label, Action onSelected, bool isChecked = false)
            : this(label, onSelected, isChecked, Kind.Normal)
        {
        }

        private ContextMenuItem(string label, Action onSelected, bool isChecked, Kind kind)
        {
            _label = label ?? string.Empty;
            _onSelected = onSelected;
            _isChecked = isChecked;
            _kind = kind;
        }

        /// <summary>구분선 항목을 만듭니다.</summary>
        public static ContextMenuItem CreateSeparator()
        {
            return new ContextMenuItem(string.Empty, null, false, Kind.Separator);
        }

        /// <summary>맨 위 강조 줄을 만듭니다(예: "15:00 팀 회의 · 42분 뒤").</summary>
        public static ContextMenuItem CreateHeader(string label, Action onSelected)
        {
            return new ContextMenuItem(label, onSelected, false, Kind.Header);
        }

        /// <summary>왼쪽에 체크 상자가 있는 줄을 만듭니다(예: 오늘 할 일).</summary>
        public static ContextMenuItem CreateCheck(string label, bool isChecked, Action onSelected)
        {
            return new ContextMenuItem(label, onSelected, isChecked, Kind.Check);
        }

        #endregion

        #region Public API

        /// <summary>오른쪽 열의 단축키 글을 붙입니다. 자신을 돌려줍니다.</summary>
        public ContextMenuItem WithShortcut(string shortcut)
        {
            _shortcut = shortcut;
            return this;
        }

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
