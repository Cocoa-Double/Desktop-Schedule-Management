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
    /// 알람·언어 값은 MobileApp 이 저장하고 열기 전에 SetAlarmOptions·SetLanguages 로 넣습니다. 바꾸면 이벤트로 알리고 화면을 다시 그립니다.
    /// 동기화 비밀번호는 입력을 마쳤을 때(키보드 완료·칸 밖 누르기) PasswordChanged 로 알립니다. 데스크톱의 동기화 비밀번호와 같아야 서로 읽힙니다.
    /// </remarks>
    public sealed class SettingsScreen
    {
        #region Fields

        private readonly RectTransform _root;
        private readonly RectTransform _list;
        private readonly Text _title;
        private readonly MobileChoicePicker _choicePicker;
        private Text _status;
        private bool _isAlarmEnabled = true;
        private bool _isTodoAlarmEnabled = true;
        private readonly List<string> _languageCodes = new List<string>();
        private string _languageCode = string.Empty;
        private InputField _password;
        private string _statusText = string.Empty;
        private string _passwordText = string.Empty;

        #endregion

        #region Events

        public event Action BackRequested;

        /// <summary>[맞추기]를 눌렀습니다. 로그인이 없으면 로그인부터 합니다.</summary>
        public event Action SyncRequested;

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

            Image header = MobileUi.CreateImage("Header", _root, MobileTheme.TitleBar);
            RectTransform headerRect = header.rectTransform;
            MobileUi.AddEdgeLine(headerRect, false);
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.sizeDelta = new Vector2(0f, MobileTheme.HeaderHeight);
            HorizontalLayoutGroup row = header.gameObject.AddComponent<HorizontalLayoutGroup>();
            int padding = Mathf.RoundToInt(MobileTheme.Gap);
            row.padding = new RectOffset(padding, padding, padding, padding);
            row.spacing = MobileTheme.Gap;
            row.childAlignment = TextAnchor.MiddleLeft;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = true;

            float buttonHeight = MobileTheme.HeaderHeight - MobileTheme.Gap * 2f;
            Button back = MobileUi.CreateButton("Back", header.transform, "◀", MobileTheme.TitleSize, MobileTheme.Field, MobileTheme.RowPressed, MobileTheme.Ink, () => BackRequested?.Invoke());
            MobileUi.SetSize(back, buttonHeight, MobileTheme.HeaderButtonWidth);
            _title = MobileUi.CreateText("Title", header.transform, string.Empty, MobileTheme.TitleSize, MobileTheme.Ink);
            MobileUi.SetBold(_title);
            MobileUi.SetSize(_title, buttonHeight);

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
            AddToggle("mobile.settings.alarms", _isAlarmEnabled, () =>
            {
                _isAlarmEnabled = _isAlarmEnabled == false;
                AlarmEnabledChanged?.Invoke(_isAlarmEnabled);
                Rebuild();
            });
            AddDescription("mobile.settings.alarms.desc");
            if (_isAlarmEnabled)
            {
                AddToggle("mobile.settings.todo_alarms", _isTodoAlarmEnabled, () =>
                {
                    _isTodoAlarmEnabled = _isTodoAlarmEnabled == false;
                    TodoAlarmEnabledChanged?.Invoke(_isTodoAlarmEnabled);
                    Rebuild();
                });
                AddDescription("mobile.settings.todo_alarms.desc");
            }

            Button system = AddRowButton(Texts.Get("mobile.settings.notification_system"), () => NotificationSettingsRequested?.Invoke());
            system.GetComponentInChildren<Text>().color = MobileTheme.Accent;
            AddDescription("mobile.settings.notification_system.desc");

            if (_languageCodes.Count > 0)
            {
                AddSection("settings.section.system");
                AddRowButton(Texts.Get("settings.language") + " : " + LanguageNames.GetNativeName(_languageCode), OpenLanguages);
            }

            AddSection("settings.section.sync");

            Text description = MobileUi.CreateText("Description", _list, Texts.Get("settings.drive_sync.desc"), MobileTheme.SmallSize, MobileTheme.InkMuted, TextAnchor.UpperLeft);
            MobileUi.SetSize(description, MobileTheme.RowHeight * 1.4f);

            _status = MobileUi.CreateText("Status", _list, _statusText, MobileTheme.BodySize, MobileTheme.Ink);
            MobileUi.SetSize(_status, MobileTheme.RowHeight);

            Button sync = MobileUi.CreateButton("Sync", _list, Texts.Get("settings.drive_sync_now"), MobileTheme.BodySize, MobileTheme.Accent, MobileTheme.AccentPressed, MobileTheme.InkOnAccent, () => SyncRequested?.Invoke());
            MobileUi.SetSize(sync, MobileTheme.RowHeight);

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
            Text section = MobileUi.CreateText("Section", _list, Texts.Get(key), MobileTheme.BodySize, MobileTheme.Ink, TextAnchor.LowerLeft);
            MobileUi.SetBold(section);
            MobileUi.SetSize(section, MobileTheme.SectionHeight);
        }

        private void AddDescription(string key)
        {
            Text description = MobileUi.CreateText("Description", _list, Texts.Get(key), MobileTheme.SmallSize, MobileTheme.InkMuted, TextAnchor.UpperLeft);
            MobileUi.SetSize(description, MobileTheme.RowHeight * 0.9f);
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

        private void AddToggle(string key, bool isOn, Action onClick)
        {
            AddRowButton(Texts.Get(key) + " : " + Texts.Get(isOn ? "common.on" : "common.off"), onClick);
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

        #endregion
    }
}
