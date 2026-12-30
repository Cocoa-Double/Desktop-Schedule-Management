using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;

namespace DesktopSchedule.UI.Settings
{
    /// <summary>
    /// 설정 창의 탭 하나. 줄(SettingsRow)을 위에서부터 늘어놓습니다.
    /// </summary>
    /// <remarks>
    /// 앱(App)이 옵션마다 값을 읽고 쓰는 함수를 넣어 만듭니다. UI 는 무엇을 바꾸는지 모르고 그리기만 합니다.
    /// 새 옵션은 앱에서 줄을 하나 더하면 됩니다. 글은 키로 받아 그릴 때 현재 언어로 바꿉니다.
    /// </remarks>
    public sealed class SettingsPage
    {
        #region Fields

        private readonly List<SettingsRow> _rows = new List<SettingsRow>();

        #endregion

        #region Initialization

        public SettingsPage(string titleKey)
        {
            TitleKey = titleKey;
        }

        #endregion

        #region Properties

        /// <summary>왼쪽 탭에 보일 이름 키.</summary>
        public string TitleKey { get; }

        public IReadOnlyList<SettingsRow> Rows
        {
            get { return _rows; }
        }

        #endregion

        #region Public API

        /// <summary>여러 페이지의 줄을 차례로 이어 탭 하나로 만듭니다(설정 탭 묶기). null 페이지는 건너뜁니다.</summary>
        public static SettingsPage Combine(string titleKey, params SettingsPage[] pages)
        {
            SettingsPage combined = new SettingsPage(titleKey);
            for (int i = 0; i < pages.Length; i++)
            {
                if (pages[i] != null)
                {
                    combined._rows.AddRange(pages[i]._rows);
                }
            }

            return combined;
        }

        /// <summary>바로 앞에 더한 줄을 isVisible 이 true 일 때만 보입니다(고른 값에 따라 필요한 줄만 보일 때).</summary>
        public SettingsPage When(Func<bool> isVisible)
        {
            if (_rows.Count > 0)
            {
                _rows[_rows.Count - 1].VisibleGetter = isVisible;
            }

            return this;
        }

        /// <summary>바로 앞에 더한 줄의 이름 왼쪽에 배지를 붙입니다.</summary>
        public SettingsPage WithBadge(string text, int rgb)
        {
            if (_rows.Count > 0)
            {
                _rows[_rows.Count - 1].BadgeText = text;
                _rows[_rows.Count - 1].BadgeColor = rgb;
            }

            return this;
        }

        /// <summary>바로 앞에 더한 줄의 배지 자리에 그림(앱 아이콘 등)을 그립니다. get 이 null 을 주면 글자 배지(WithBadge)를 씁니다.</summary>
        public SettingsPage WithIcon(Func<UnityEngine.Texture> get)
        {
            if (_rows.Count > 0)
            {
                _rows[_rows.Count - 1].BadgeIconGetter = get;
            }

            return this;
        }

        /// <summary>바로 앞에 더한 줄의 설명을 매번 get 으로 받아 보입니다(동기화 상태처럼 바뀌는 글). 고정 설명 키보다 먼저 씁니다.</summary>
        public SettingsPage WithDescription(Func<string> get)
        {
            if (_rows.Count > 0)
            {
                _rows[_rows.Count - 1].DescriptionGetter = get;
            }

            return this;
        }

        /// <summary>"▶ 시스템" 같은 묶음 제목.</summary>
        public SettingsPage Header(string labelKey)
        {
            _rows.Add(new SettingsHeaderRow(labelKey));
            return this;
        }

        public SettingsPage Toggle(string labelKey, string descriptionKey, Func<bool> get, Action<bool> set, Func<bool> isEnabled = null)
        {
            _rows.Add(new SettingsToggleRow(labelKey, descriptionKey, get, set, isEnabled));
            return this;
        }

        /// <summary>드롭다운. options 는 그릴 때마다 부르므로 앱이 캐시해 둡니다.</summary>
        public SettingsPage Choice(string labelKey, string descriptionKey, Func<IReadOnlyList<string>> options, Func<int> get, Action<int> set, Func<bool> isEnabled = null)
        {
            _rows.Add(new SettingsChoiceRow(labelKey, descriptionKey, options, get, set, isEnabled));
            return this;
        }

        public SettingsPage Slider(string labelKey, string descriptionKey, float min, float max, Func<float> get, Action<float> set, Func<float, string> format, Func<bool> isEnabled = null)
        {
            _rows.Add(new SettingsSliderRow(labelKey, descriptionKey, min, max, get, set, format, isEnabled));
            return this;
        }

        public SettingsPage Button(string labelKey, string descriptionKey, string buttonKey, Action onClick, Func<bool> isEnabled = null)
        {
            _rows.Add(new SettingsButtonRow(labelKey, descriptionKey, buttonKey, onClick, isEnabled));
            return this;
        }

        /// <summary>설명만 있는 줄(사용법 안내 등). 컨트롤이 없습니다.</summary>
        public SettingsPage Note(string labelKey, string descriptionKey)
        {
            _rows.Add(new SettingsNoteRow(labelKey, descriptionKey));
            return this;
        }

        /// <summary>글 입력 칸. 바뀔 때마다 set 을 부릅니다. isSecret 이면 ● 로 가려 보입니다(API 키 등).</summary>
        public SettingsPage Text(string labelKey, string descriptionKey, Func<string> get, Action<string> set, bool isSecret = false, Func<bool> isEnabled = null)
        {
            _rows.Add(new SettingsTextRow(labelKey, descriptionKey, get, set, isSecret, isEnabled));
            return this;
        }

        /// <summary>그림 하나를 보이는 줄(QR 코드 등). 그림은 오른쪽에 size(1배 기준 픽셀) 정사각형으로 그립니다. get 이 null 이면 빈 칸.</summary>
        public SettingsPage Picture(string labelKey, string descriptionKey, Func<UnityEngine.Texture> get, float size)
        {
            _rows.Add(new SettingsPictureRow(labelKey, descriptionKey, get, size));
            return this;
        }

        /// <summary>단축키 입력. set 은 받아들이지 못하면 이유 글 키를, 받아들였으면 null 을 돌려줍니다.</summary>
        public SettingsPage Hotkey(string labelKey, string descriptionKey, Func<HotkeyBinding> get, Func<HotkeyBinding, string> set, Func<bool> isEnabled = null)
        {
            _rows.Add(new SettingsHotkeyRow(labelKey, descriptionKey, get, set, isEnabled));
            return this;
        }

        #endregion
    }

    /// <summary>설정 줄 하나.</summary>
    public abstract class SettingsRow
    {
        #region Initialization

        protected SettingsRow(string labelKey, string descriptionKey, Func<bool> isEnabled)
        {
            LabelKey = labelKey;
            DescriptionKey = descriptionKey;
            EnabledGetter = isEnabled;
        }

        #endregion

        #region Properties

        public string LabelKey { get; }

        /// <summary>이름 왼쪽에 그릴 작은 배지 글자(메신저 표시 등). 비우면 없음.</summary>
        public string BadgeText { get; set; }

        /// <summary>배지 색 0xRRGGBB.</summary>
        public int BadgeColor { get; set; }

        /// <summary>배지 자리에 그릴 그림(앱 아이콘). null 을 주면 글자 배지.</summary>
        public Func<UnityEngine.Texture> BadgeIconGetter { get; set; }

        /// <summary>이름 아래 작은 설명. 비우면 없음.</summary>
        public string DescriptionKey { get; }

        /// <summary>바뀌는 설명. 있으면 DescriptionKey 대신 씁니다.</summary>
        public Func<string> DescriptionGetter { get; set; }

        public bool IsEnabled
        {
            get { return EnabledGetter == null || EnabledGetter(); }
        }

        /// <summary>그릴지. 숨긴 줄은 자리도 차지하지 않습니다.</summary>
        public bool IsVisible
        {
            get { return VisibleGetter == null || VisibleGetter(); }
        }

        internal Func<bool> VisibleGetter { get; set; }

        private Func<bool> EnabledGetter { get; }

        #endregion
    }

    public sealed class SettingsHeaderRow : SettingsRow
    {
        public SettingsHeaderRow(string labelKey) : base(labelKey, null, null)
        {
        }
    }

    public sealed class SettingsToggleRow : SettingsRow
    {
        public SettingsToggleRow(string labelKey, string descriptionKey, Func<bool> get, Action<bool> set, Func<bool> isEnabled) : base(labelKey, descriptionKey, isEnabled)
        {
            Get = get ?? throw new ArgumentNullException(nameof(get));
            Set = set ?? throw new ArgumentNullException(nameof(set));
        }

        public Func<bool> Get { get; }

        public Action<bool> Set { get; }
    }

    public sealed class SettingsChoiceRow : SettingsRow
    {
        public SettingsChoiceRow(string labelKey, string descriptionKey, Func<IReadOnlyList<string>> options, Func<int> get, Action<int> set, Func<bool> isEnabled) : base(labelKey, descriptionKey, isEnabled)
        {
            Options = options ?? throw new ArgumentNullException(nameof(options));
            Get = get ?? throw new ArgumentNullException(nameof(get));
            Set = set ?? throw new ArgumentNullException(nameof(set));
        }

        public Func<IReadOnlyList<string>> Options { get; }

        public Func<int> Get { get; }

        public Action<int> Set { get; }
    }

    public sealed class SettingsSliderRow : SettingsRow
    {
        public SettingsSliderRow(string labelKey, string descriptionKey, float min, float max, Func<float> get, Action<float> set, Func<float, string> format, Func<bool> isEnabled) : base(labelKey, descriptionKey, isEnabled)
        {
            Min = min;
            Max = max;
            Get = get ?? throw new ArgumentNullException(nameof(get));
            Set = set ?? throw new ArgumentNullException(nameof(set));
            Format = format;
        }

        public float Min { get; }

        public float Max { get; }

        public Func<float> Get { get; }

        public Action<float> Set { get; }

        /// <summary>오른쪽에 보일 값 글. 비우면 숨김.</summary>
        public Func<float, string> Format { get; }
    }

    public sealed class SettingsButtonRow : SettingsRow
    {
        public SettingsButtonRow(string labelKey, string descriptionKey, string buttonKey, Action onClick, Func<bool> isEnabled) : base(labelKey, descriptionKey, isEnabled)
        {
            ButtonKey = buttonKey;
            OnClick = onClick ?? throw new ArgumentNullException(nameof(onClick));
        }

        public string ButtonKey { get; }

        public Action OnClick { get; }
    }

    public sealed class SettingsNoteRow : SettingsRow
    {
        public SettingsNoteRow(string labelKey, string descriptionKey) : base(labelKey, descriptionKey, null)
        {
        }
    }

    public sealed class SettingsPictureRow : SettingsRow
    {
        public SettingsPictureRow(string labelKey, string descriptionKey, Func<UnityEngine.Texture> get, float size) : base(labelKey, descriptionKey, null)
        {
            Get = get ?? throw new ArgumentNullException(nameof(get));
            Size = size;
        }

        public Func<UnityEngine.Texture> Get { get; }

        /// <summary>그림 한 변(UI 크기 1배 기준 픽셀).</summary>
        public float Size { get; }
    }

    public sealed class SettingsTextRow : SettingsRow
    {
        public SettingsTextRow(string labelKey, string descriptionKey, Func<string> get, Action<string> set, bool isSecret, Func<bool> isEnabled) : base(labelKey, descriptionKey, isEnabled)
        {
            Get = get ?? throw new ArgumentNullException(nameof(get));
            Set = set ?? throw new ArgumentNullException(nameof(set));
            IsSecret = isSecret;
        }

        public Func<string> Get { get; }

        public Action<string> Set { get; }

        public bool IsSecret { get; }
    }

    public sealed class SettingsHotkeyRow : SettingsRow
    {
        public SettingsHotkeyRow(string labelKey, string descriptionKey, Func<HotkeyBinding> get, Func<HotkeyBinding, string> set, Func<bool> isEnabled) : base(labelKey, descriptionKey, isEnabled)
        {
            Get = get ?? throw new ArgumentNullException(nameof(get));
            Set = set ?? throw new ArgumentNullException(nameof(set));
        }

        public Func<HotkeyBinding> Get { get; }

        //== 받아들이지 못하면 이유 글 키, 받아들였으면 null
        public Func<HotkeyBinding, string> Set { get; }
    }
}
