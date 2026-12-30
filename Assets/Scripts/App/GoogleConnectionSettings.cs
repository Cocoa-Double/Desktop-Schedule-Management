using System;
using System.IO;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Google;
using DesktopSchedule.Data.Google;
using DesktopSchedule.Platform.Windows;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 설정 › 데이터·보안 › 구글 연결: 사용자가 자기 Google Cloud 프로젝트에 만든 클라이언트를 앱에 넣는 일을 돕습니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// PC: [파일 고르기]로 내려받은 데스크톱 클라이언트 JSON 을 고르면 형식을 확인하고 데이터 폴더의 google_client.json 으로 복사합니다.
    /// 클라이언트가 바뀌면 예전 로그인을 지우고 구글 기능을 새 클라이언트로 다시 만들게 합니다(AppBootstrap.ResetGoogleClient).
    /// </para>
    /// <para>
    /// 휴대폰: iOS 유형 클라이언트 ID(비밀 키 없는 공개 값)를 적어 두면 설정 링크를 QR 로 보여 주고([QR 보기]), [ID 복사]로 클립보드에도 넣습니다.
    /// 휴대폰 카메라로 QR 을 찍으면 휴대폰 앱이 열려 ID 를 저장합니다(GoogleClientSetup.BuildSetupLink).
    /// </para>
    /// <para>공개 릴리즈에는 작성자 클라이언트가 없으므로 이 화면이 구글 연동의 시작점입니다(docs/GOOGLE_SETUP.md).</para>
    /// </remarks>
    public sealed class GoogleConnectionSettings : IDisposable
    {
        #region Constants

        public const string GuideUrl = "https://github.com/Cocoa-Double/Desktop-Schedule-Management/blob/main/docs/GOOGLE_SETUP.md";

        private const string JsonFilter = "JSON (*.json)\0*.json\0";

        #endregion

        #region Fields

        private readonly AppSettings _settings;
        private readonly Func<AppBootstrap> _app;
        private readonly Action _save;

        //== 마지막으로 파일을 골랐을 때의 결과 글 키(설명 줄에 붙임)
        private string _resultKey;

        private Texture2D _qr;
        private string _qrClientId;

        #endregion

        #region Properties

        /// <summary>QR 을 펼쳐 보이는 중인지.</summary>
        public bool IsQrShown { get; private set; }

        /// <summary>휴대폰용 클라이언트 ID 가 올바른 모양으로 적혀 있는지.</summary>
        public bool HasMobileClient
        {
            get { return GoogleClientSetup.IsValidClientId(MobileClientId); }
        }

        public bool CanPickFile
        {
            get { return WindowsFileDialog.IsAvailable; }
        }

        private string MobileClientId
        {
            get { return GoogleClientSetup.ExtractClientId(_settings.GoogleMobileClientId); }
        }

        #endregion

        #region Initialization

        public GoogleConnectionSettings(AppSettings settings, Func<AppBootstrap> app, Action save)
        {
            _settings = settings;
            _app = app;
            _save = save;
        }

        public void Dispose()
        {
            DestroyQr();
        }

        #endregion

        #region Public API - PC

        /// <summary>PC 클라이언트 상태 글: 준비됨(앞 몇 자리) / 아직 없음 + 마지막으로 고른 결과.</summary>
        public string DescribeClient()
        {
            string state = GoogleClientSecrets.TryPeek(out GoogleClientSecrets secrets)
                ? Texts.Format("settings.google_client.ready", GoogleClientSetup.Abbreviate(secrets.ClientId))
                : Texts.Get("settings.google_client.none");
            return string.IsNullOrEmpty(_resultKey) ? state : state + "\n" + Texts.Get(_resultKey);
        }

        /// <summary>파일 고르기 창으로 데스크톱 클라이언트 JSON 을 골라 데이터 폴더에 넣습니다.</summary>
        public void PickClientFile()
        {
            if (WindowsFileDialog.TryOpen(Texts.Get("settings.google_client.pick_title"), JsonFilter, out string path) == false)
            {
                return;
            }

            string json;
            try
            {
                json = File.ReadAllText(path);
            }
            catch (Exception e)
            {
                Log.Warning($"[Google] 고른 파일을 읽지 못했다: {e.Message}");
                _resultKey = "settings.google_client.not_json";
                return;
            }

            if (GoogleClientSecrets.TryParse(json, out GoogleClientSecrets picked, out string problem) == false)
            {
                _resultKey = problem == "not_desktop" ? "settings.google_client.not_desktop" : "settings.google_client.not_json";
                return;
            }

            string previous = GoogleClientSecrets.TryPeek(out GoogleClientSecrets old) ? old.ClientId : null;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(GoogleClientSecrets.FilePath));
                File.WriteAllText(GoogleClientSecrets.FilePath, json);
            }
            catch (Exception e)
            {
                Log.Error($"[Google] {GoogleClientSecrets.FileName} 을 쓰지 못했다: {e.Message}");
                _resultKey = "settings.google_client.write_failed";
                return;
            }

            if (previous != null && previous != picked.ClientId)
            {
                _app()?.ResetGoogleClient();
            }

            _resultKey = "settings.google_client.saved";
            Log.Info("[Google] 구글 클라이언트 파일을 넣었다.");
        }

        public void OpenGuide()
        {
            Application.OpenURL(GuideUrl);
        }

        #endregion

        #region Public API - Phone

        public string GetMobileClientText()
        {
            return _settings.GoogleMobileClientId ?? string.Empty;
        }

        public void SetMobileClientText(string value)
        {
            _settings.GoogleMobileClientId = value != null ? value.Trim() : string.Empty;
            _save();
        }

        /// <summary>휴대폰 클라이언트 ID 칸의 설명: 비었음 / 모양이 맞지 않음 / 준비됨.</summary>
        public string DescribeMobileClient()
        {
            if (string.IsNullOrWhiteSpace(_settings.GoogleMobileClientId))
            {
                return Texts.Get("settings.google_mobile_client.desc");
            }

            return HasMobileClient ? Texts.Format("settings.google_mobile_client.ready", GoogleClientSetup.AppScheme) : Texts.Get("settings.google_mobile_client.invalid");
        }

        public void ToggleQr()
        {
            IsQrShown = IsQrShown == false && HasMobileClient;
        }

        /// <summary>휴대폰으로 넘길 설정 링크 QR(ID 가 바뀌면 다시 만듦).</summary>
        public Texture GetQr()
        {
            string clientId = MobileClientId;
            if (clientId == null)
            {
                return null;
            }

            if (_qr == null || _qrClientId != clientId)
            {
                DestroyQr();
                _qr = QrTexture.Create(GoogleClientSetup.BuildSetupLink(clientId));
                _qrClientId = clientId;
            }

            return _qr;
        }

        /// <summary>휴대폰 클라이언트 ID 를 클립보드에 넣습니다(메신저로 보내 휴대폰에서 붙여 넣기).</summary>
        public void CopyMobileClientId()
        {
            string clientId = MobileClientId;
            if (clientId != null)
            {
                GUIUtility.systemCopyBuffer = clientId;
                _resultKey = null;
            }
        }

        #endregion

        #region Private Helpers

        private void DestroyQr()
        {
            if (_qr != null)
            {
                UnityEngine.Object.Destroy(_qr);
            }

            _qr = null;
            _qrClientId = null;
        }

        #endregion
    }
}
