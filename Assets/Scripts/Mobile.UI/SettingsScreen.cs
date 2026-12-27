using System;
using DesktopSchedule.Core.Common;
using UnityEngine;
using UnityEngine.UI;

namespace DesktopSchedule.Mobile.UI
{
    /// <summary>
    /// 모바일 설정 화면. 지금은 기기 간 동기화만 있습니다: 상태 글, [맞추기](처음이면 구글 로그인), 동기화 비밀번호.
    /// </summary>
    /// <remarks>
    /// 화면은 하루 화면 위를 덮고 [◀] 로 닫습니다. 상태 글은 MobileApp 이 SetStatus 로 자주 바꿉니다.
    /// 동기화 비밀번호는 입력을 마쳤을 때(키보드 완료·칸 밖 누르기) PasswordChanged 로 알립니다. 데스크톱의 동기화 비밀번호와 같아야 서로 읽힙니다.
    /// </remarks>
    public sealed class SettingsScreen
    {
        #region Fields

        private readonly RectTransform _root;
        private readonly RectTransform _list;
        private readonly Text _title;
        private Text _status;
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
            _root.gameObject.SetActive(false);
        }

        /// <summary>글을 지금 언어로 다시 만듭니다(언어가 바뀌었을 때).</summary>
        public void Rebuild()
        {
            MobileUi.ApplyFont(_title);
            _title.text = Texts.Get("settings.title");
            MobileUi.Clear(_list);

            Text section = MobileUi.CreateText("Section", _list, Texts.Get("settings.section.sync"), MobileTheme.BodySize, MobileTheme.Ink);
            MobileUi.SetBold(section);
            section.alignment = TextAnchor.LowerLeft;
            MobileUi.SetSize(section, MobileTheme.SectionHeight);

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
