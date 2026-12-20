using System;
using System.Collections.Generic;
using System.Threading;
using Cocoa.Lib.Save;
using Cocoa.Lib.Util;
using Cysharp.Threading.Tasks;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.Data.Ai;
using DesktopSchedule.UI.Settings;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 할 일 AI 정리. 기본은 이 PC 의 Claude Code(사용자의 Claude 구독, 따로 결제 없음), 원하면 Claude·OpenAI·Gemini API 키. 할 일 탭의 'AI 정리' 가 부르는 ITodoOrganizer 입니다. App 오브젝트에 붙입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 할 일 입력 칸의 글을 보내면 AI 가 할 일 하나씩으로 나누고 다듬어 우리 양식("12/24 15:00 보고서 초안" 한 줄에 하나)으로 돌려줍니다.
    /// 결과는 저장하지 않고 입력 칸에 넣어 주며, 사용자가 확인·수정한 뒤 Enter 로 넣습니다. '정리 양식' 에 적은 규칙(예: 동사로 끝내기)을 지시문에 덧붙입니다.
    /// </para>
    /// <para>
    /// 보내는 것은 그 글과 지시문뿐이며, '정리' 를 누를 때만 보냅니다(자동으로 보내지 않음). 회사 정보가 바깥 AI 로 나가므로 설정 설명에 적어 둡니다.
    /// API 키는 AiKeyStore 로 암호화해 따로 두고, AI 종류·모델·양식만 "ai_settings" 에 저장합니다. 키와 보낸 글은 로그에 남기지 않습니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class AiController : MonoBehaviour, ITodoOrganizer
    {
        #region Constants

        private const string SaveKey = "ai_settings";
        //== 드롭다운 순서. 저장 값은 AiProvider 숫자 그대로(순서를 바꿔도 예전 설정이 유지됨)
        private static readonly AiProvider[] ProviderOrder = { AiProvider.None, AiProvider.ClaudeCode, AiProvider.Claude, AiProvider.OpenAI, AiProvider.Gemini };
        private static readonly string[] ProviderKeys = { "ai.provider.none", "ai.provider.claude_code", "ai.provider.claude", "ai.provider.openai", "ai.provider.gemini" };
        private const string ClaudeCodeGuideUrl = "https://code.claude.com/docs/en/quickstart";

        //== AI 마다 API 키를 만드는 곳
        private const string ClaudeKeyUrl = "https://console.anthropic.com/settings/keys";
        private const string OpenAiKeyUrl = "https://platform.openai.com/api-keys";
        private const string GeminiKeyUrl = "https://aistudio.google.com/app/apikey";

        #endregion

        #region Fields

        [Tooltip("시험 결과를 띄울 말풍선.")]
        [SerializeField]
        private BubblePresenter _bubbles;

        [Tooltip("할 일 탭의 'AI 설정 열기' 로 열 설정 창.")]
        [SerializeField]
        private SettingsController _settingsWindow;

        private AiSettings _settings;
        private AiKeyStore _keys;
        private bool _isBusy;
        private CancellationTokenSource _lifetime;

        //== 키는 칸에 보일 때마다 파일에서 읽지 않도록 고른 AI 의 것만 들고 있는다
        private AiProvider _cachedProvider = (AiProvider)(-1);
        private string _cachedKey = string.Empty;

        //== 찾은 claude 실행 파일. AI 를 고를 때와 '확인' 때 다시 찾는다
        private string _claudeCodePath;

        private readonly List<string> _providerOptions = new List<string>();
        private int _optionsVersion = -1;

        #endregion

        #region Properties

        public bool IsReady
        {
            get
            {
                switch (Provider)
                {
                    case AiProvider.None:
                        return false;
                    case AiProvider.ClaudeCode:
                        return _claudeCodePath != null;
                    default:
                        return string.IsNullOrEmpty(GetKey()) == false;
                }
            }
        }

        public bool IsBusy
        {
            get { return _isBusy; }
        }

        private AiProvider Provider
        {
            get { return Array.IndexOf(ProviderOrder, (AiProvider)_settings.Provider) >= 0 ? (AiProvider)_settings.Provider : AiProvider.None; }
        }

        private bool IsApiProvider
        {
            get { return Provider == AiProvider.Claude || Provider == AiProvider.OpenAI || Provider == AiProvider.Gemini; }
        }

        #endregion

        #region Initialization

        private void Awake()
        {
            _lifetime = new CancellationTokenSource();
            _keys = new AiKeyStore();
            LoadResult<AiSettings> loaded = SaveManager.Default.Load<AiSettings>(SaveKey);
            _settings = loaded.IsSuccess && loaded.Value != null ? loaded.Value : new AiSettings();
            RefreshClaudeCode();
        }

        private void OnDestroy()
        {
            if (_lifetime != null)
            {
                _lifetime.Cancel();
                _lifetime.Dispose();
                _lifetime = null;
            }
        }

        #endregion

        #region Public API

        public void Organize(string text, Action<IReadOnlyList<string>, string> onDone)
        {
            OrganizeAsync(text, onDone).Forget();
        }

        public void OpenSetup()
        {
            if (_settingsWindow != null)
            {
                _settingsWindow.OpenPage("settings.tab.ai");
            }
        }

        /// <summary>설정 창의 'AI' 탭. 맨 위에 사용법을 두고, 고른 AI 의 키 발급 페이지를 바로 열 수 있게 합니다.</summary>
        public SettingsPage BuildSettingsPage()
        {
            return new SettingsPage("settings.tab.ai")
                .Header("settings.section.ai")
                .Note("ai.guide", "ai.guide.desc")
                .Choice("ai.provider", "ai.provider.desc", GetProviderOptions, () => Array.IndexOf(ProviderOrder, Provider), SetProvider)
                .Note("ai.cc.found", "ai.cc.found.desc").When(() => Provider == AiProvider.ClaudeCode && _claudeCodePath != null)
                .Note("ai.cc.missing", "ai.cc.missing.desc").When(() => Provider == AiProvider.ClaudeCode && _claudeCodePath == null)
                .Button("ai.cc.install", "ai.cc.install.desc", "ai.cc.install.button", () => Application.OpenURL(ClaudeCodeGuideUrl)).When(() => Provider == AiProvider.ClaudeCode)
                .Button("ai.cc.recheck", null, "ai.cc.recheck.button", RefreshClaudeCode).When(() => Provider == AiProvider.ClaudeCode && _claudeCodePath == null)
                .Note("ai.gemini.note", "ai.gemini.note.desc").When(() => Provider == AiProvider.Gemini)
                .Button("ai.get_key", "ai.get_key.desc", "ai.get_key.button", OpenKeyPage).When(() => IsApiProvider)
                .Text("ai.key", "ai.key.desc", GetKey, SetKey, true).When(() => IsApiProvider)
                .Text("ai.model", "ai.model.desc", GetModelSetting, SetModel).When(() => IsApiProvider)
                .Text("ai.style", "ai.style.desc", () => _settings.Style ?? string.Empty, value => Change(() => _settings.Style = value)).When(IsProviderChosen)
                .Button("ai.test", "ai.test.desc", "ai.test.button", RunTest, () => IsReady && _isBusy == false).When(IsProviderChosen);
        }

        #endregion

        #region Private Helpers

        private async UniTaskVoid OrganizeAsync(string text, Action<IReadOnlyList<string>, string> onDone)
        {
            if (_isBusy)
            {
                return;
            }

            string input = AiTodoFormat.TrimInput(text);
            if (input.Length == 0)
            {
                onDone?.Invoke(Array.Empty<string>(), "todo.error.empty");
                return;
            }

            if (IsReady == false)
            {
                onDone?.Invoke(Array.Empty<string>(), "ai.error.no_key");
                return;
            }

            _isBusy = true;
            List<string> lines = new List<string>();
            string errorKey = null;
            try
            {
                string instruction = AiTodoFormat.BuildInstruction(DateTime.Now, _settings.Style);
                string reply = Provider == AiProvider.ClaudeCode
                    ? await ClaudeCodeClient.CompleteAsync(instruction, input, _lifetime.Token)
                    : await AiTodoClient.CompleteAsync(Provider, GetKey(), GetModel(), instruction, input, _lifetime.Token);
                if (AiTodoFormat.TryParseLines(reply, lines) == false || lines.Count == 0)
                {
                    errorKey = "ai.error.reply";
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (AiTodoException exception)
            {
                errorKey = exception.ReasonKey;
                Log.Warning($"[Ai] 정리 실패({Provider}): {exception.Message}");
            }
            catch (Exception exception)
            {
                errorKey = "ai.error.network";
                Log.Warning($"[Ai] 정리 실패({Provider}): {exception.GetType().Name}");
            }
            finally
            {
                _isBusy = false;
            }

            onDone?.Invoke(lines, errorKey);
        }

        private void RunTest()
        {
            Organize(Texts.Get("ai.test.sample"), (lines, errorKey) =>
            {
                if (_bubbles == null)
                {
                    return;
                }

                string body = errorKey != null ? Texts.Get(errorKey) : string.Join("\n", lines);
                _bubbles.Say(Texts.Get(errorKey != null ? "ai.test.failed" : "ai.test.ok"), body);
            });
        }

        private void OpenKeyPage()
        {
            switch (Provider)
            {
                case AiProvider.Claude:
                    Application.OpenURL(ClaudeKeyUrl);
                    break;
                case AiProvider.OpenAI:
                    Application.OpenURL(OpenAiKeyUrl);
                    break;
                case AiProvider.Gemini:
                    Application.OpenURL(GeminiKeyUrl);
                    break;
            }
        }

        private bool IsProviderChosen()
        {
            return Provider != AiProvider.None;
        }

        private void SetProvider(int index)
        {
            Change(() => _settings.Provider = (int)ProviderOrder[Mathf.Clamp(index, 0, ProviderOrder.Length - 1)]);
            RefreshClaudeCode();
        }

        //== claude 실행 파일을 다시 찾는다(설치한 뒤 '다시 찾기')
        private void RefreshClaudeCode()
        {
            _claudeCodePath = ClaudeCodeClient.FindExecutable();
            if (Provider == AiProvider.ClaudeCode)
            {
                Log.Info(_claudeCodePath != null ? "[Ai] Claude Code 를 찾았다." : "[Ai] Claude Code 를 찾지 못했다.");
            }
        }

        private string GetKey()
        {
            AiProvider provider = Provider;
            if (_cachedProvider != provider)
            {
                _cachedProvider = provider;
                _cachedKey = _keys.Get(provider);
            }

            return _cachedKey;
        }

        private void SetKey(string value)
        {
            _cachedKey = value ?? string.Empty;
            _keys.Set(Provider, _cachedKey);
        }

        //== 설정 칸에 보일 값(비어 있으면 기본 모델을 쓴다)
        private string GetModelSetting()
        {
            switch (Provider)
            {
                case AiProvider.Claude:
                    return _settings.ClaudeModel ?? string.Empty;
                case AiProvider.OpenAI:
                    return _settings.OpenAiModel ?? string.Empty;
                case AiProvider.Gemini:
                    return _settings.GeminiModel ?? string.Empty;
                default:
                    return string.Empty;
            }
        }

        //== 비워 두면 기본 모델
        private string GetModel()
        {
            string model;
            switch (Provider)
            {
                case AiProvider.Claude:
                    model = _settings.ClaudeModel;
                    break;
                case AiProvider.OpenAI:
                    model = _settings.OpenAiModel;
                    break;
                case AiProvider.Gemini:
                    model = _settings.GeminiModel;
                    break;
                default:
                    return string.Empty;
            }

            return string.IsNullOrWhiteSpace(model) ? AiTodoClient.GetDefaultModel(Provider) : model;
        }

        private void SetModel(string value)
        {
            switch (Provider)
            {
                case AiProvider.Claude:
                    Change(() => _settings.ClaudeModel = value);
                    break;
                case AiProvider.OpenAI:
                    Change(() => _settings.OpenAiModel = value);
                    break;
                case AiProvider.Gemini:
                    Change(() => _settings.GeminiModel = value);
                    break;
            }
        }

        private void Change(Action apply)
        {
            apply();
            SaveResult result = SaveManager.Default.Save(SaveKey, _settings);
            if (result.IsSuccess == false)
            {
                Log.Error($"[Ai] 설정 저장 실패({result.Status}).");
            }
        }

        private IReadOnlyList<string> GetProviderOptions()
        {
            if (_optionsVersion != Texts.Version)
            {
                _optionsVersion = Texts.Version;
                _providerOptions.Clear();
                for (int i = 0; i < ProviderKeys.Length; i++)
                {
                    _providerOptions.Add(Texts.Get(ProviderKeys[i]));
                }
            }

            return _providerOptions;
        }

        #endregion
    }

    /// <summary>
    /// AI 정리 설정. API 키는 여기 두지 않습니다(AiKeyStore). 저장 직렬화를 위해 필드는 public 으로 둡니다.
    /// </summary>
    [Serializable]
    public sealed class AiSettings
    {
        //== AiProvider 숫자. 0 이면 쓰지 않음
        public int Provider;

        //== AI 마다 모델 이름. 비우면 기본값(AiTodoClient.Default…Model)
        public string ClaudeModel;

        public string OpenAiModel;

        public string GeminiModel;

        //== 정리 양식(지시문에 덧붙일 사용자 규칙). 비우면 없음
        public string Style;
    }
}
