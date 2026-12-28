using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 설정 화면: 알람(받기, 할 일 기한, 휴대폰 알림 설정 열기), 언어, 기기 간 동기화(상태 글, [맞추기], 동기화 비밀번호).
    /// </summary>
    /// <remarks>
    /// 화면은 하루 화면 위를 덮고 [◀] 로 닫습니다. 상태 글은 MobileApp 이 SetStatus 로 자주 바꿉니다.
    /// 알람·언어 값은 MobileApp 이 저장하고 열기 전에 SetAlarmOptions·SetLanguages 로 넣습니다. 스위치를 바꾸면 이벤트로 알리고 그 줄만 바꿉니다(화면은 언어가 바뀔 때만 다시 만듦).
    /// 동기화 비밀번호는 입력을 마쳤을 때(키보드 완료·칸 밖 누르기) PasswordChanged 로 알립니다. 데스크톱의 동기화 비밀번호와 같아야 서로 읽힙니다.
    /// </remarks>
    public sealed class SettingsScreen
    {
        #region Constants

        private static readonly string[] SizeKeys = { "settings.font_size.small", "settings.font_size.medium", "settings.font_size.large" };
        private static readonly string[] ThemeKeys = { "settings.theme.system", "settings.theme.light", "settings.theme.dark" };

        #endregion

        #region Fields

        private readonly RectTransform _root;
        private readonly RectTransform _list;
        private readonly Text _title;
        private readonly MobileChoicePicker _choicePicker;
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
        private GameObject _todoAlarmRow;
        private GameObject _todoAlarmDescription;

        #endregion

        #region Events

        public event Action BackRequested;

        /// <summary>[맞추기]를 눌렀습니다. 로그인이 없으면 로그인부터 합니다.</summary>
        public event Action SyncRequested;

        /// <summary>브라우저 로그인을 기다리는 동안 [로그인 취소]를 눌렀습니다.</summary>
        public event Action LoginCancelRequested;

        /// <summary>동기화 비밀번호를 바꿨습니다(빈 글이면 지움).</summary>
        public event Action<string> PasswordChanged;

        /// <summary>'알람 받기'를 바꿨습니다.</summary>
        public event Action<bool> AlarmEnabledChanged;

        /// <summary>'할 일 기한 알림'을 바꿨습니다.</summary>
        public event Action<bool> TodoAlarmEnabledChanged;

        /// <summary>[휴대폰 알림 설정 열기]를 눌렀습니다.</summary>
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
            get { return _root.gameObject.activeSelf; }
        }

        #endregion

        #region Initialization

        public SettingsScreen(RectTransform parent)
        {
            _root = MobileUi.CreateRect("SettingsScreen", parent);
            MobileUi.Stretch(_root);
            Image background = MobileUi.CreateImage("Background", _root, MobileTheme.Panel);
            MobileUi.Stretch(background.rectTransform);
            background.raycastTarget = true;

            Image header = MobileUi.CreateHeader(_root);
            MobileUi.CreateHeaderIconButton(header.transform, "Back", MobileIcon.ChevronLeft, () => BackRequested?.Invoke());
            _title = MobileUi.CreateHeaderTitle(header.transform);

            _list = MobileUi.CreateScrollList("List", _root, out ScrollRect scroll);
            RectTransform listRect = (RectTransform)scroll.transform;
            MobileUi.Stretch(listRect);
            listRect.offsetMax = new Vector2(0f, -MobileTheme.HeaderHeight);

            _choicePicker = new MobileChoicePicker(_root);
            _root.gameObject.SetActive(false);
        }

        #endregion

        #region Public API

        public void Open()
        {
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            Rebuild();
        }

        public void Close()
        {
            _choicePicker.Close();
            _root.gameObject.SetActive(false);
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

        /// <summary>글을 지금 언어로 다시 만듭니다(언어가 바뀌었을 때).</summary>
        public void Rebuild()
        {
            MobileUi.ApplyFont(_title);
            _title.text = Texts.Get("settings.title");
            MobileUi.Clear(_list);

            AddSection("settings.section.alarm");
            //== 스위치를 눌러도 화면을 다시 만들지 않는다(할 일 알림 줄만 보이고 숨김)
            AddToggle("mobile.settings.alarms", _isAlarmEnabled, isOn =>
            {
                _isAlarmEnabled = isOn;
                _todoAlarmRow.SetActive(isOn);
                _todoAlarmDescription.SetActive(isOn);
                AlarmEnabledChanged?.Invoke(isOn);
            });
            AddDescription("mobile.settings.alarms.desc");
            _todoAlarmRow = AddToggle("mobile.settings.todo_alarms", _isTodoAlarmEnabled, isOn =>
            {
                _isTodoAlarmEnabled = isOn;
                TodoAlarmEnabledChanged?.Invoke(isOn);
            });
            _todoAlarmDescription = AddDescription("mobile.settings.todo_alarms.desc");
            _todoAlarmRow.SetActive(_isAlarmEnabled);
            _todoAlarmDescription.SetActive(_isAlarmEnabled);

            Button system = AddRowButton(Texts.Get("mobile.settings.notification_system"), () => NotificationSettingsRequested?.Invoke());
            system.GetComponentInChildren<Text>().color = MobileTheme.Accent;
            AddDescription("mobile.settings.notification_system.desc");

            AddSection("settings.section.system");
            if (_languageCodes.Count > 0)
            {
                AddRowButton(Texts.Get("settings.language") + " : " + LanguageNames.GetNativeName(_languageCode), OpenLanguages);
            }

            //== 글자 크기는 화면 전체 배율로 바꾼다(글·단추·여백이 같이)
            AddRowButton(Texts.Get("settings.font_size") + " : " + Texts.Get(SizeKeys[_sizeIndex]), OpenSizes);
            AddRowButton(Texts.Get("settings.theme") + " : " + Texts.Get(ThemeKeys[_themeIndex]), OpenThemes);

            AddSection("settings.section.sync");

            Text description = MobileUi.CreateText("Description", _list, Texts.Get("settings.drive_sync.desc"), MobileTheme.SmallSize, MobileTheme.InkMuted, TextAnchor.UpperLeft);
            MobileUi.SetSize(description, MobileTheme.RowHeight * 1.4f);

            //== 상태 글은 길면(로그인 안내 등) 줄 수만큼 늘어난다
            _status = MobileUi.CreateText("Status", _list, _statusText, MobileTheme.BodySize, MobileTheme.Ink);
            LayoutElement statusSize = MobileUi.SetSize(_status, MobileTheme.RowHeight);
            statusSize.preferredHeight = -1f;

            //== 브라우저 로그인을 기다리는 동안에는 같은 자리 단추가 [로그인 취소]가 된다
            _syncButton = MobileUi.CreateButton("Sync", _list, string.Empty, MobileTheme.BodySize, MobileTheme.Accent, MobileTheme.AccentPressed, MobileTheme.InkOnAccent, OnSyncClicked);
            MobileUi.SetSize(_syncButton, MobileTheme.RowHeight);
            ApplySyncButton();

            Text passwordLabel = MobileUi.CreateText("PasswordLabel", _list, Texts.Get("settings.drive_sync_password"), MobileTheme.BodySize, MobileTheme.Ink, TextAnchor.LowerLeft);
            MobileUi.SetBold(passwordLabel);
            MobileUi.SetSize(passwordLabel, MobileTheme.SectionHeight);

            _password = MobileUi.CreateInputField("Password", _list, Texts.Get("settings.drive_sync_password"), MobileTheme.BodySize, true);
            _password.text = _passwordText;
            _password.onEndEdit.AddListener(OnPasswordEdited);
            MobileUi.SetSize(_password, MobileTheme.RowHeight);

            Text passwordHint = MobileUi.CreateText("PasswordHint", _list, Texts.Get("settings.drive_sync_password.desc"), MobileTheme.SmallSize, MobileTheme.InkMuted, TextAnchor.UpperLeft);
            MobileUi.SetSize(passwordHint, MobileTheme.RowHeight * 2f);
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

        public void SetStatus(string text)
        {
            _statusText = text ?? string.Empty;
            if (_status != null && _status.text != _statusText)
            {
                _status.text = _statusText;
            }
        }

        /// <summary>입력 칸에 보일 동기화 비밀번호(열기 전에 넣음).</summary>
        public void SetPassword(string password)
        {
            _passwordText = password ?? string.Empty;
            if (_password != null && _password.isFocused == false)
            {
                _password.text = _passwordText;
            }
        }

        #endregion

        #region Private Helpers

        private void AddSection(string key)
        {
            Text section = MobileUi.CreateText("Section", _list, Texts.Get(key), MobileTheme.SectionSize, MobileTheme.InkMuted, TextAnchor.LowerLeft);
            MobileUi.SetBold(section);
            MobileUi.SetSize(section, MobileTheme.SectionHeight);
        }

        private GameObject AddDescription(string key)
        {
            Text description = MobileUi.CreateText("Description", _list, Texts.Get(key), MobileTheme.SmallSize, MobileTheme.InkMuted, TextAnchor.UpperLeft);
            MobileUi.SetSize(description, MobileTheme.RowHeight * 0.9f);
            return description.gameObject;
        }

        //== 왼쪽 글 줄 단추(일정 고치기 화면의 '종일 : 켜짐' 줄과 같은 모양)
        private Button AddRowButton(string text, Action onClick)
        {
            Button button = MobileUi.CreateButton("Row", _list, text, MobileTheme.BodySize, MobileTheme.Row, MobileTheme.RowPressed, MobileTheme.Ink, onClick);
            Text label = button.GetComponentInChildren<Text>();
            label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.offsetMin = new Vector2(MobileTheme.Padding * 0.6f, 0f);
            MobileUi.SetSize(button, MobileTheme.RowHeight);
            return button;
        }

        //== [이름 ............ (스위치)] 한 줄. 줄 어디를 눌러도 바뀐다
        private GameObject AddToggle(string key, bool isOn, Action<bool> onToggle)
        {
            RectTransform row = MobileUi.CreateRect("Toggle", _list);
            HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.padding = new RectOffset(Mathf.RoundToInt(MobileTheme.Padding * 0.3f), 0, 0, 0);
            MobileUi.SetSize(row, MobileTheme.RowHeight);
            Text label = MobileUi.CreateText("Label", row, Texts.Get(key), MobileTheme.BodySize, MobileTheme.Ink, TextAnchor.MiddleLeft);
            LayoutElement labelElement = label.gameObject.AddComponent<LayoutElement>();
            labelElement.flexibleWidth = 1f;
            MobileSwitch toggle = MobileUi.CreateSwitch(row, onToggle);
            toggle.IsOn = isOn;
            MobileUi.MakeRowToggle(row, toggle);
            return row.gameObject;
        }

        private void OpenSizes()
        {
            string[] names = new string[SizeKeys.Length];
            for (int i = 0; i < names.Length; i++)
            {
                names[i] = Texts.Get(SizeKeys[i]);
            }

            _choicePicker.Open(Texts.Get("settings.font_size"), names, _sizeIndex, index =>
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
            string[] names = new string[ThemeKeys.Length];
            for (int i = 0; i < names.Length; i++)
            {
                names[i] = Texts.Get(ThemeKeys[i]);
            }

            _choicePicker.Open(Texts.Get("settings.theme"), names, _themeIndex, index =>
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
