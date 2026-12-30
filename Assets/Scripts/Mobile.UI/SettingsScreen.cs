using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 설정 화면. PC 설정 창과 같은 구조입니다: 머리줄([◀] 설정) 아래 왼쪽에 옆 탭, 오른쪽에 고른 탭의 묶음 제목(▶ 이름)과 설정 카드.
    /// </summary>
    /// <remarks>
    /// <para>탭(PC 와 같은 이름·순서, 휴대폰에 있는 항목만): 화면·글자(화면 모드, 글자 크기, 언어) · 소리·알람(알람 받기, 할 일 기한 알림, 휴대폰 알림 설정 열기) · 데이터·보안(기기 간 동기화: 상태와 [지금 동기화], 동기화 비밀번호). docs/UI_GUIDE.md 3장을 따릅니다.</para>
    /// <para>카드는 Row 바탕 + RowBorder 테두리이고 왼쪽에 굵은 이름과 흐린 설명, 오른쪽에 조작(스위치·펼침 단추·단추)이 하나 있습니다. 카드 어디를 눌러도 그 조작이 동작합니다. 글을 넣는 칸과 상태 글이 붙는 동기화 단추는 좁은 화면에서 읽히게 카드 안 아래쪽에 카드 너비로 둡니다.</para>
    /// <para>화면은 하루 화면 위를 덮고 [◀] 로 닫습니다. 상태 글은 MobileApp 이 SetStatus 로 자주 바꿉니다(그 글만 바꾸고 다시 만들지 않음). 알람·언어 값은 MobileApp 이 저장하고 열기 전에 SetAlarmOptions·SetLanguages 로 넣습니다.</para>
    /// <para>스위치를 바꾸면 이벤트로 알리고 그 카드만 바꿉니다. 내용은 언어·글자 크기·화면 모드가 바뀔 때와 탭을 바꿀 때만 다시 만듭니다. 고른 탭은 화면을 닫았다 열어도 그대로입니다.</para>
    /// <para>동기화 비밀번호는 입력을 마쳤을 때(키보드 완료·칸 밖 누르기) PasswordChanged 로 알립니다. 데스크톱의 동기화 비밀번호와 같아야 서로 읽힙니다.</para>
    /// </remarks>
    public sealed class SettingsScreen : MobileScreen
    {
        #region Constants

        private static readonly string[] SizeKeys = { "settings.font_size.small", "settings.font_size.medium", "settings.font_size.large" };
        private static readonly string[] ThemeKeys = { "settings.theme.system", "settings.theme.light", "settings.theme.dark" };

        //== 옆 탭(PC 탭 순서에서 휴대폰에 항목이 있는 것만)
        private static readonly string[] TabKeys = { "settings.section.display", "settings.tab.sound", "settings.tab.data_security" };
        private const int TabDisplay = 0;
        private const int TabSound = 1;
        private const int TabDataSecurity = 2;

        private const float SidebarWidth = 260f;
        private const float TabHeight = 112f;
        private const float SidebarPadding = 12f;
        private const float TabSpacing = 8f;
        private const float TabLabelInset = 16f;

        //== 카드 안쪽 여백, 이름과 설명 사이, 오른쪽 펼침 단추가 차지하는 비율(카드 너비의 45%)
        private const float CardInset = 24f;
        private const float CardTextSpacing = 6f;
        private const float DropdownRatio = 0.45f;
        private const float DropdownHeight = 96f;
        private const float DropdownIconSize = 44f;
        private const float ButtonWidth = 220f;
        private const float ButtonHeight = 96f;
        private const float WideControlHeight = 104f;

        #endregion

        #region Fields

        private readonly RectTransform _list;
        private readonly Text _title;
        private readonly Button[] _tabButtons = new Button[TabKeys.Length];
        private readonly MobileChoicePicker _choicePicker;
        private int _tabIndex = TabDisplay;
        private Text _status;
        private Button _syncButton;
        private bool _isLoginWaiting;
        private bool _isAlarmEnabled = true;
        private bool _isTodoAlarmEnabled = true;
        private readonly List<string> _languageCodes = new List<string>();
        private string _languageCode = string.Empty;
        private int _sizeIndex = 1;
        private int _themeIndex;
        private InputField _password;
        private string _statusText = string.Empty;
        private string _passwordText = string.Empty;
        private string _clientId;
        private bool _hasBuiltInClient;
        private InputField _clientField;
        private Text _clientStatus;
        private GameObject _todoAlarmCard;

        #endregion

        #region Events

        public event Action BackRequested;

        /// <summary>[지금 동기화]를 눌렀습니다. 로그인이 없으면 로그인부터 합니다.</summary>
        public event Action SyncRequested;

        /// <summary>브라우저 로그인을 기다리는 동안 [로그인 취소]를 눌렀습니다.</summary>
        public event Action LoginCancelRequested;

        /// <summary>동기화 비밀번호를 바꿨습니다(빈 글이면 지움).</summary>
        public event Action<string> PasswordChanged;

        /// <summary>구글 클라이언트 ID 칸을 고쳤을 때(빈 글이면 지우기). 클라이언트 ID·설정 링크·JSON 중 무엇이든 넘깁니다.</summary>
        public event Action<string> ClientIdChanged;

        /// <summary>'알람 받기'를 바꿨습니다.</summary>
        public event Action<bool> AlarmEnabledChanged;

        /// <summary>'할 일 기한 알림'을 바꿨습니다.</summary>
        public event Action<bool> TodoAlarmEnabledChanged;

        /// <summary>휴대폰 알림 설정 카드의 [열기]를 눌렀습니다.</summary>
        public event Action NotificationSettingsRequested;

        /// <summary>언어를 골랐습니다(언어 코드).</summary>
        public event Action<string> LanguageSelected;

        /// <summary>글자 크기를 골랐습니다(0 작게, 1 보통, 2 크게).</summary>
        public event Action<int> SizeSelected;

        /// <summary>화면 모드를 골랐습니다(0 시스템 설정, 1 밝게, 2 어둡게).</summary>
        public event Action<int> ThemeSelected;

        #endregion

        #region Properties

        public bool IsOpen
        {
            get { return Root.gameObject.activeSelf; }
        }

        #endregion

        #region Initialization

        public SettingsScreen(RectTransform parent) : base("SettingsScreen", parent)
        {
            MobileUi.CreateHeaderIconButton(Header, "Back", MobileIcon.ChevronLeft, () => BackRequested?.Invoke());
            _title = MobileUi.CreateHeaderTitle(Header);

            CreateSidebar();

            //== 오른쪽 내용: 옆 탭 오른쪽부터 화면 끝까지
            _list = MobileUi.CreateScrollList("List", Root, out ScrollRect scroll);
            RectTransform listRect = (RectTransform)scroll.transform;
            MobileUi.Stretch(listRect);
            listRect.offsetMin = new Vector2(SidebarWidth, 0f);
            listRect.offsetMax = new Vector2(0f, -MobileTheme.HeaderHeight);

            _choicePicker = new MobileChoicePicker(Root);
            Root.gameObject.SetActive(false);
        }

        #endregion

        #region Public API

        public void Open()
        {
            Root.gameObject.SetActive(true);
            Root.SetAsLastSibling();
            Rebuild();
        }

        public void Close()
        {
            _choicePicker.Close();
            Root.gameObject.SetActive(false);
        }

        /// <summary>알람 설정 값(열기 전에 넣음).</summary>
        public void SetAlarmOptions(bool isEnabled, bool isTodoEnabled)
        {
            _isAlarmEnabled = isEnabled;
            _isTodoAlarmEnabled = isTodoEnabled;
        }

        /// <summary>지금 글자 크기(0 작게, 1 보통, 2 크게).</summary>
        public void SetSizeIndex(int index)
        {
            _sizeIndex = Mathf.Clamp(index, 0, SizeKeys.Length - 1);
        }

        /// <summary>지금 화면 모드(0 시스템 설정, 1 밝게, 2 어둡게).</summary>
        public void SetThemeIndex(int index)
        {
            _themeIndex = Mathf.Clamp(index, 0, ThemeKeys.Length - 1);
        }

        /// <summary>고를 수 있는 언어와 지금 언어(열기 전에 넣음).</summary>
        public void SetLanguages(IReadOnlyList<string> codes, string current)
        {
            _languageCodes.Clear();
            if (codes != null)
            {
                _languageCodes.AddRange(codes);
            }

            _languageCode = current ?? string.Empty;
        }

        /// <summary>글을 지금 언어로 다시 만듭니다(언어가 바뀌었을 때). 고른 탭은 그대로 둡니다.</summary>
        public void Rebuild()
        {
            MobileUi.SetHeaderTitle(_title, Texts.Get("settings.title"));
            ApplyTabs();
            BuildContent();
        }

        /// <summary>브라우저에서 구글 로그인을 기다리는 중인지. 기다리는 동안 동기화 단추가 [로그인 취소]로 바뀝니다.</summary>
        public void SetLoginWaiting(bool isWaiting)
        {
            if (_isLoginWaiting == isWaiting)
            {
                return;
            }

            _isLoginWaiting = isWaiting;
            ApplySyncButton();
        }

        /// <summary>동기화 상태 글. 동기화 카드의 설명 자리에 보이며, 그 글만 바꿉니다(다시 만들지 않음).</summary>
        public void SetStatus(string text)
        {
            _statusText = text ?? string.Empty;
            if (_status != null && _status.text != _statusText)
            {
                _status.text = _statusText;
            }
        }

        /// <summary>입력 칸에 보일 동기화 비밀번호(열기 전에 넣음).</summary>
        /// <summary>넣어 둔 구글 클라이언트 ID(없으면 null)와 빌드에 넣은 클라이언트가 있는지를 보입니다.</summary>
        public void SetClientId(string clientId, bool hasBuiltInClient)
        {
            _clientId = clientId;
            _hasBuiltInClient = hasBuiltInClient;
            if (_clientField != null && _clientField.isFocused == false)
            {
                _clientField.text = _clientId ?? string.Empty;
            }

            if (_clientStatus != null)
            {
                _clientStatus.text = DescribeClient();
            }
        }

        public void SetPassword(string password)
        {
            _passwordText = password ?? string.Empty;
            if (_password != null && _password.isFocused == false)
            {
                _password.text = _passwordText;
            }
        }

        #endregion

        #region Private Helpers - Sidebar

        //== 왼쪽 옆 탭 열(Sidebar 바탕, 오른쪽 가장자리에 옅은 선)
        private void CreateSidebar()
        {
            Image sidebar = MobileUi.CreateImage("Sidebar", Root, MobileTheme.Sidebar);
            RectTransform rect = sidebar.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(SidebarWidth, -MobileTheme.HeaderHeight);
            rect.anchoredPosition = new Vector2(0f, -MobileTheme.HeaderHeight);

            VerticalLayoutGroup layout = MobileUi.AddColumnLayout(sidebar, TabSpacing);
            int padding = Mathf.RoundToInt(SidebarPadding);
            layout.padding = new RectOffset(padding, padding, padding, padding);

            Image edge = MobileUi.CreateImage("Edge", rect, MobileTheme.RowBorder);
            edge.raycastTarget = false;
            LayoutElement edgeElement = edge.gameObject.AddComponent<LayoutElement>();
            edgeElement.ignoreLayout = true;
            RectTransform edgeRect = edge.rectTransform;
            edgeRect.anchorMin = new Vector2(1f, 0f);
            edgeRect.anchorMax = new Vector2(1f, 1f);
            edgeRect.pivot = new Vector2(1f, 0.5f);
            edgeRect.sizeDelta = new Vector2(MobileTheme.Line, 0f);
            edgeRect.anchoredPosition = Vector2.zero;

            for (int i = 0; i < TabKeys.Length; i++)
            {
                int index = i;
                Button tab = MobileUi.CreateButton("Tab", rect, string.Empty, MobileTheme.SectionSize, Color.clear, Color.clear, MobileTheme.InkMuted, () => SelectTab(index));
                MobileUi.SetSize(tab, TabHeight);
                Text label = tab.GetComponentInChildren<Text>();
                label.alignment = TextAnchor.MiddleLeft;
                label.rectTransform.offsetMin = new Vector2(TabLabelInset, 0f);
                label.rectTransform.offsetMax = new Vector2(-TabLabelInset * 0.5f, 0f);
                MobileUi.SetBold(label);
                _tabButtons[i] = tab;
            }
        }

        //== 탭 글(지금 언어)과 고른 탭 모양: 고른 탭은 Surface 판 + RowBorder 테두리 + AccentText 글, 나머지는 판 없이 InkMuted 글
        private void ApplyTabs()
        {
            for (int i = 0; i < _tabButtons.Length; i++)
            {
                Button tab = _tabButtons[i];
                bool isSelected = i == _tabIndex;
                if (isSelected)
                {
                    MobileUi.SetButtonColors(tab, MobileTheme.Surface, MobileTheme.RowPressed, MobileTheme.RowBorder);
                }
                else
                {
                    MobileUi.SetButtonColors(tab, Color.clear, Color.clear);
                }

                MobileUi.SetLabel(tab, Texts.Get(TabKeys[i]));
                Text label = tab.GetComponentInChildren<Text>(true);
                label.color = isSelected ? MobileTheme.AccentText : MobileTheme.InkMuted;
            }
        }

        //== 탭을 바꾸면 오른쪽 내용만 다시 만들고 맨 위로 올린다
        private void SelectTab(int index)
        {
            if (index == _tabIndex)
            {
                return;
            }

            _tabIndex = index;
            ApplyTabs();
            BuildContent();
            _list.anchoredPosition = Vector2.zero;
        }

        #endregion

        #region Private Helpers - Content

        private void BuildContent()
        {
            MobileUi.Clear(_list);
            _status = null;
            _syncButton = null;
            _password = null;
            _clientField = null;
            _clientStatus = null;
            _todoAlarmCard = null;

            switch (_tabIndex)
            {
                case TabSound:
                    BuildSoundTab();
                    break;
                case TabDataSecurity:
                    BuildDataSecurityTab();
                    break;
                default:
                    BuildDisplayTab();
                    break;
            }
        }

        //== 화면·글자: 화면 모드, 글자 크기, 언어(PC '화면·글자' 묶음과 같은 순서)
        private void BuildDisplayTab()
        {
            AddSection("settings.section.display");
            AddDropdownCard("settings.theme", "settings.theme.desc", Texts.Get(ThemeKeys[_themeIndex]), OpenThemes);

            //== 글자 크기는 화면 전체 배율로 바꾼다(글·단추·여백이 같이)
            AddDropdownCard("settings.font_size", "settings.font_size.desc", Texts.Get(SizeKeys[_sizeIndex]), OpenSizes);
            if (_languageCodes.Count > 0)
            {
                AddDropdownCard("settings.language", null, LanguageNames.GetNativeName(_languageCode), OpenLanguages);
            }
        }

        //== 소리·알람: 알람 받기, 할 일 기한 알림(알람을 끄면 숨김), 휴대폰 알림 설정
        private void BuildSoundTab()
        {
            AddSection("settings.section.alarm");

            //== 스위치를 눌러도 화면을 다시 만들지 않는다(할 일 알림 카드만 보이고 숨김)
            AddSwitchCard("mobile.settings.alarms", "mobile.settings.alarms.desc", _isAlarmEnabled, isOn =>
            {
                _isAlarmEnabled = isOn;
                if (_todoAlarmCard != null)
                {
                    _todoAlarmCard.SetActive(isOn);
                }

                AlarmEnabledChanged?.Invoke(isOn);
            });
            _todoAlarmCard = AddSwitchCard("mobile.settings.todo_alarms", "mobile.settings.todo_alarms.desc", _isTodoAlarmEnabled, isOn =>
            {
                _isTodoAlarmEnabled = isOn;
                TodoAlarmEnabledChanged?.Invoke(isOn);
            });
            _todoAlarmCard.SetActive(_isAlarmEnabled);

            AddButtonCard("mobile.settings.notification_system", "mobile.settings.notification_system.desc", "schedule.link.open", () => NotificationSettingsRequested?.Invoke());
        }

        //== 데이터·보안: 기기 간 동기화(상태 글 + [지금 동기화]), 동기화 비밀번호
        private void BuildDataSecurityTab()
        {
            AddSection("settings.section.sync");

            //== 상태 글은 설명 아래(설명 자리)에 두고, 길면(로그인 안내 등) 줄 수만큼 카드가 늘어난다
            RectTransform syncCard = AddStackedCard("Sync", "settings.drive_sync", "settings.drive_sync.desc");
            _status = MobileUi.CreateText("Status", syncCard, _statusText, MobileTheme.SmallSize, MobileTheme.Ink, TextAnchor.UpperLeft);
            MobileUi.SetWrapped(_status, 0f);

            //== 브라우저 로그인을 기다리는 동안에는 같은 자리 단추가 [로그인 취소]가 된다
            _syncButton = MobileUi.CreateButton("SyncNow", syncCard, string.Empty, MobileTheme.BodySize, MobileTheme.Accent, MobileTheme.AccentPressed, MobileTheme.InkOnAccent, OnSyncClicked);
            MobileUi.SetBold(_syncButton.GetComponentInChildren<Text>());
            MobileUi.SetSize(_syncButton, WideControlHeight);
            ApplySyncButton();

            RectTransform passwordCard = AddStackedCard("Password", "settings.drive_sync_password", "settings.drive_sync_password.desc");
            _password = MobileUi.CreateInputField("PasswordField", passwordCard, Texts.Get("settings.drive_sync_password"), MobileTheme.BodySize, true);
            _password.text = _passwordText;
            _password.onEndEdit.AddListener(OnPasswordEdited);
            MobileUi.SetSize(_password, WideControlHeight);

            //== 구글 클라이언트: PC 설정의 QR 을 카메라로 찍으면 저절로 들어오고, 여기에 붙여 넣어도 된다(ID·JSON 모두)
            RectTransform clientCard = AddStackedCard("GoogleClient", "mobile.google_client", "mobile.google_client.desc");
            _clientStatus = MobileUi.CreateText("ClientStatus", clientCard, DescribeClient(), MobileTheme.SmallSize, MobileTheme.Ink, TextAnchor.UpperLeft);
            MobileUi.SetWrapped(_clientStatus, 0f);
            _clientField = MobileUi.CreateInputField("ClientField", clientCard, Texts.Get("mobile.google_client.placeholder"), MobileTheme.SmallSize, false);
            _clientField.text = _clientId ?? string.Empty;
            _clientField.onEndEdit.AddListener(OnClientIdEdited);
            MobileUi.SetSize(_clientField, WideControlHeight);
        }

        private string DescribeClient()
        {
            if (string.IsNullOrEmpty(_clientId) == false)
            {
                return Texts.Get("mobile.google_client.ready");
            }

            return Texts.Get(_hasBuiltInClient ? "mobile.google_client.built_in" : "mobile.google_client.none");
        }

        private void OnClientIdEdited(string text)
        {
            string value = text != null ? text.Trim() : string.Empty;
            if (value == (_clientId ?? string.Empty))
            {
                return;
            }

            ClientIdChanged?.Invoke(value);
        }

        //== "▶ 이름" 묶음 제목(굵은 AccentText, 위 여백으로 묶음을 나눔)
        private void AddSection(string key)
        {
            Text section = MobileUi.CreateText("Section", _list, "▶ " + Texts.Get(key), MobileTheme.SectionSize, MobileTheme.AccentText, TextAnchor.LowerLeft);
            MobileUi.SetBold(section);
            MobileUi.SetWrapped(section, MobileTheme.SectionHeight);
        }

        #endregion

        #region Private Helpers - Cards

        //== [이름·설명 ........ (스위치)] 카드. 카드 어디를 눌러도 바뀐다
        private GameObject AddSwitchCard(string titleKey, string descriptionKey, bool isOn, Action<bool> onToggle)
        {
            Button card = CreateCardButton("SwitchCard", null);
            CreateTextColumn(card.transform, titleKey, descriptionKey, 1f);
            MobileSwitch toggle = MobileUi.CreateSwitch(card.transform, onToggle);
            toggle.IsOn = isOn;
            card.onClick.AddListener(toggle.Flip);
            return card.gameObject;
        }

        //== [이름·설명 ...... [지금 값 ▾]] 카드. 펼침 단추는 카드 너비의 45%, 카드나 단추를 누르면 고르기 판이 열린다
        private GameObject AddDropdownCard(string titleKey, string descriptionKey, string value, Action open)
        {
            Button card = CreateCardButton("DropdownCard", open);
            CreateTextColumn(card.transform, titleKey, descriptionKey, 1f - DropdownRatio);

            Button dropdown = MobileUi.CreateButton("Dropdown", card.transform, value, MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Ink, open);
            MobileUi.SetButtonColors(dropdown, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.FieldBorder);
            LayoutElement dropdownElement = dropdown.gameObject.AddComponent<LayoutElement>();
            dropdownElement.minWidth = 0f;
            dropdownElement.preferredWidth = 0f;
            dropdownElement.flexibleWidth = DropdownRatio;
            dropdownElement.minHeight = DropdownHeight;
            dropdownElement.flexibleHeight = 0f;

            //== [값 글(늘어남) | ▾] 가로 배치. 긴 값(언어 이름)은 줄을 바꾸고 단추가 그만큼 높아진다
            HorizontalLayoutGroup layout = MobileUi.AddRowLayout(dropdown, MobileTheme.Gap * 0.5f, TextAnchor.MiddleLeft, false, false);
            int inset = Mathf.RoundToInt(MobileTheme.RowInset * 0.8f);
            int vertical = Mathf.RoundToInt(MobileTheme.Gap * 0.75f);
            layout.padding = new RectOffset(inset, Mathf.RoundToInt(MobileTheme.Gap), vertical, vertical);

            Text label = dropdown.GetComponentInChildren<Text>();
            label.alignment = TextAnchor.MiddleLeft;
            LayoutElement labelElement = label.gameObject.AddComponent<LayoutElement>();
            labelElement.minWidth = 0f;
            labelElement.preferredWidth = 0f;
            labelElement.flexibleWidth = 1f;
            MobileUi.SetWrapped(label, 0f);
            MobileUi.CreateIcon(dropdown.transform, MobileIcon.ChevronDown, MobileTheme.InkMuted, DropdownIconSize);
            return card.gameObject;
        }

        //== [이름·설명 ........ [단추]] 카드(보조 단추, 링크처럼 AccentText 글). 카드 어디를 눌러도 같은 동작
        private GameObject AddButtonCard(string titleKey, string descriptionKey, string buttonKey, Action onClick)
        {
            Button card = CreateCardButton("ButtonCard", onClick);
            CreateTextColumn(card.transform, titleKey, descriptionKey, 1f);
            Button button = MobileUi.CreateButton("Action", card.transform, Texts.Get(buttonKey), MobileTheme.BodySize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.AccentText, onClick);
            MobileUi.SetBold(button.GetComponentInChildren<Text>());
            MobileUi.SetSize(button, ButtonHeight, ButtonWidth);
            return card.gameObject;
        }

        //== 누를 수 있는 카드(Row 바탕 + RowBorder 테두리, 안쪽 여백 24). 가로로 [이름·설명][조작]을 놓는다
        private Button CreateCardButton(string name, Action onClick)
        {
            Button card = MobileUi.CreateButton(name, _list, string.Empty, MobileTheme.BodySize, MobileTheme.Row, MobileTheme.RowPressed, MobileTheme.Ink, onClick);
            MobileUi.HideLabel(card);

            LayoutElement element = card.gameObject.AddComponent<LayoutElement>();
            element.minHeight = MobileTheme.RowHeight;
            element.flexibleWidth = 1f;
            element.flexibleHeight = 0f;

            HorizontalLayoutGroup layout = MobileUi.AddRowLayout(card, MobileTheme.Gap, TextAnchor.MiddleLeft, false, false);
            int inset = Mathf.RoundToInt(CardInset);
            layout.padding = new RectOffset(inset, inset, inset, inset);
            return card;
        }

        //== 글 입력·상태 글처럼 넓은 조작이 든 카드. 세로로 [이름][설명] 아래에 조작을 카드 너비로 붙인다
        private RectTransform AddStackedCard(string name, string titleKey, string descriptionKey)
        {
            Image card = MobileUi.CreateCard(name + "Card", _list, MobileTheme.Row);
            LayoutElement element = card.gameObject.AddComponent<LayoutElement>();
            element.minHeight = MobileTheme.RowHeight;
            element.flexibleWidth = 1f;
            element.flexibleHeight = 0f;

            VerticalLayoutGroup layout = MobileUi.AddColumnLayout(card, MobileTheme.Gap * 0.75f);
            int inset = Mathf.RoundToInt(CardInset);
            layout.padding = new RectOffset(inset, inset, inset, inset);

            AddCardTexts(card.rectTransform, titleKey, descriptionKey);
            return card.rectTransform;
        }

        //== 카드 왼쪽 글 열(굵은 이름 + 흐린 설명). flexible 은 남는 너비를 나눠 갖는 몫(글 길이와 상관없이 정해진 비율)
        private void CreateTextColumn(Transform card, string titleKey, string descriptionKey, float flexible)
        {
            RectTransform column = MobileUi.CreateRect("Texts", card);
            LayoutElement element = column.gameObject.AddComponent<LayoutElement>();
            element.minWidth = 0f;
            element.preferredWidth = 0f;
            element.flexibleWidth = flexible;

            MobileUi.AddColumnLayout(column, CardTextSpacing, TextAnchor.MiddleLeft);

            AddCardTexts(column, titleKey, descriptionKey);
        }

        //== 이름(BodySize 굵게 Ink)과 설명(SmallSize InkMuted). 둘 다 줄을 바꾸고 줄 수만큼 높아진다
        private static void AddCardTexts(RectTransform parent, string titleKey, string descriptionKey)
        {
            Text title = MobileUi.CreateText("Title", parent, Texts.Get(titleKey), MobileTheme.BodySize, MobileTheme.Ink, TextAnchor.MiddleLeft);
            MobileUi.SetBold(title);
            MobileUi.SetWrapped(title, 0f);
            if (string.IsNullOrEmpty(descriptionKey))
            {
                return;
            }

            Text description = MobileUi.CreateText("Description", parent, Texts.Get(descriptionKey), MobileTheme.SmallSize, MobileTheme.InkMuted, TextAnchor.UpperLeft);
            MobileUi.SetWrapped(description, 0f);
        }

        #endregion

        #region Private Helpers - Pickers

        private void OpenSizes()
        {
            _choicePicker.OpenKeys("settings.font_size", SizeKeys, _sizeIndex, index =>
            {
                if (index == _sizeIndex)
                {
                    return;
                }

                _sizeIndex = index;
                SizeSelected?.Invoke(index);
                Rebuild();
            });
        }

        //== 밝게·어둡게가 바뀌면 MobileApp 이 화면을 새 색으로 다시 만든다(이 화면도 다시 생김)
        private void OpenThemes()
        {
            _choicePicker.OpenKeys("settings.theme", ThemeKeys, _themeIndex, index =>
            {
                if (index == _themeIndex)
                {
                    return;
                }

                _themeIndex = index;
                Rebuild();
                ThemeSelected?.Invoke(index);
            });
        }

        private void OpenLanguages()
        {
            string[] names = new string[_languageCodes.Count];
            for (int i = 0; i < names.Length; i++)
            {
                names[i] = LanguageNames.GetNativeName(_languageCodes[i]);
            }

            _choicePicker.Open(Texts.Get("settings.language"), names, _languageCodes.IndexOf(_languageCode), index =>
            {
                string code = _languageCodes[index];
                if (code == _languageCode)
                {
                    return;
                }

                _languageCode = code;
                LanguageSelected?.Invoke(code);
            });
        }

        #endregion

        #region Private Helpers - Sync

        private void OnPasswordEdited(string value)
        {
            value = value ?? string.Empty;
            if (value == _passwordText)
            {
                return;
            }

            _passwordText = value;
            PasswordChanged?.Invoke(value);
        }

        private void OnSyncClicked()
        {
            if (_isLoginWaiting)
            {
                LoginCancelRequested?.Invoke();
            }
            else
            {
                SyncRequested?.Invoke();
            }
        }

        private void ApplySyncButton()
        {
            if (_syncButton == null)
            {
                return;
            }

            Text label = _syncButton.GetComponentInChildren<Text>();
            if (_isLoginWaiting)
            {
                MobileUi.SetButtonColors(_syncButton, MobileTheme.Field, MobileTheme.RowPressed);
                label.color = MobileTheme.Error;
                MobileUi.SetLabel(_syncButton, Texts.Get("mobile.sync.cancel_login"));
            }
            else
            {
                MobileUi.SetButtonColors(_syncButton, MobileTheme.Accent, MobileTheme.AccentPressed);
                label.color = MobileTheme.InkOnAccent;
                MobileUi.SetLabel(_syncButton, Texts.Get("settings.drive_sync_now"));
            }
        }

        #endregion
    }
}
