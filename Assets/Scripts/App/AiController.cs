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
    /// 할 일 정리. 할 일 탭의 '정리'·'AI 정리' 가 부르는 ITodoOrganizer 입니다. App 오브젝트에 붙입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 누구나 돈·가입·설치 없이 쓰는 것이 기본이고, 구독이나 API 키가 있으면 골라 씁니다. 설정 목록은 비용별로 묶어 앞에 표시합니다.
    /// </para>
    /// <list type="bullet">
    /// <item>무료: 기본 정리(AI 없이 이 PC 안에서, TodoTidy. 기본값), 내 PC 의 AI(Ollama, 글이 밖으로 나가지 않음), Gemini API 무료 키(Google 이 글을 제품 개선에 쓸 수 있음).</item>
    /// <item>구독: Claude Pro/Max(Claude Code, claude -p), ChatGPT(Codex, codex exec). 키 없이 이미 내는 구독 안에서.</item>
    /// <item>종량제: Claude·GPT API 키. AI 회사에 쓴 만큼 따로 결제.</item>
    /// </list>
    /// <para>
    /// AI 가 실패하면(설치 안 됨·로그인·한도·연결) 같은 글을 기본 정리로 나눠 넣고, 무엇이 안 됐는지를 함께 알려 줍니다.
    /// </para>
    /// <para>
    /// AI 로 정리할 때: 할 일 입력 칸의 글을 보내면 AI 가 할 일 하나씩으로 나누고 다듬어 우리 양식("12/24 15:00 보고서 초안" 한 줄에 하나)으로 돌려줍니다.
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
        //== 설정 목록 순서: 무료 → 구독 → 종량제 → 끄기. 저장 값은 AiProvider 숫자 그대로(순서를 바꿔도 예전 설정이 유지됨)
        private static readonly AiProvider[] ProviderOrder =
        {
            AiProvider.Basic, AiProvider.Ollama, AiProvider.Gemini,
            AiProvider.ClaudeCode, AiProvider.Codex,
            AiProvider.Claude, AiProvider.OpenAI,
            AiProvider.None
        };

        private static readonly string[] ProviderKeys =
        {
            "ai.provider.basic", "ai.provider.ollama", "ai.provider.gemini",
            "ai.provider.claude_code", "ai.provider.codex",
            "ai.provider.claude", "ai.provider.openai",
            "ai.provider.none"
        };

        //== 설치·로그인 안내
        private const string ClaudeCodeGuideUrl = "https://code.claude.com/docs/en/quickstart";
        private const string CodexGuideUrl = "https://developers.openai.com/codex/cli";
        private const string OllamaDownloadUrl = "https://ollama.com/download";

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

        //== 찾은 실행 파일. AI 를 고를 때와 '다시 찾기' 때 다시 찾는다
        private string _claudeCodePath;
        private string _codexPath;

        //== Ollama 상태. null 이면 꺼짐(응답 없음), 비어 있으면 모델 없음
        private List<string> _ollamaModels;
        private bool _isCheckingOllama;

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
                    case AiProvider.Basic:
                        return true;
                    case AiProvider.ClaudeCode:
                        return _claudeCodePath != null;
                    case AiProvider.Codex:
                        return _codexPath != null;
                    case AiProvider.Ollama:
                        return string.IsNullOrEmpty(GetOllamaModel()) == false;
                    default:
                        return string.IsNullOrEmpty(GetKey()) == false;
                }
            }
        }

        public bool UsesAi
        {
            get { return Provider != AiProvider.Basic && Provider != AiProvider.None; }
        }

        public bool IsBusy
        {
            get { return _isBusy; }
        }

        private AiProvider Provider
        {
            get { return Array.IndexOf(ProviderOrder, (AiProvider)_settings.Provider) >= 0 ? (AiProvider)_settings.Provider : AiProvider.Basic; }
        }

        private bool IsApiProvider
        {
            get { return Provider == AiProvider.Claude || Provider == AiProvider.OpenAI || Provider == AiProvider.Gemini; }
        }

        private bool IsOllamaReady
        {
            get { return _ollamaModels != null && _ollamaModels.Count > 0; }
        }

        #endregion

        #region Initialization

        private void Awake()
        {
            _lifetime = new CancellationTokenSource();
            _keys = new AiKeyStore();
            LoadResult<AiSettings> loaded = SaveManager.Default.Load<AiSettings>(SaveKey);
            _settings = loaded.IsSuccess && loaded.Value != null ? loaded.Value : new AiSettings();

            //== 아직 고른 적이 없으면(예전 기본값 '사용 안 함' 포함) 무료 기본 정리로
            if (_settings.HasChosen == false && _settings.Provider == (int)AiProvider.None)
            {
                _settings.Provider = (int)AiProvider.Basic;
            }

            RefreshTools();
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

        /// <summary>설정 창의 'AI' 탭. 맨 위에 사용법, 그 아래 고른 방식에 필요한 줄만 보입니다.</summary>
        public SettingsPage BuildSettingsPage()
        {
            return new SettingsPage("settings.tab.ai")
                .Header("settings.section.ai")
                .Note("ai.guide", "ai.guide.desc")
                .Choice("ai.provider", "ai.provider.desc", GetProviderOptions, () => Array.IndexOf(ProviderOrder, Provider), SetProvider)

                //== 무료 · 기본 정리
                .Note("ai.basic", "ai.basic.desc").When(() => Provider == AiProvider.Basic)

                //== 무료 · Ollama
                .Note("ai.ollama.checking", null).When(() => Provider == AiProvider.Ollama && _isCheckingOllama)
                .Note("ai.ollama.ready", "ai.ollama.ready.desc").When(() => Provider == AiProvider.Ollama && _isCheckingOllama == false && IsOllamaReady)
                .Note("ai.ollama.no_model", "ai.ollama.no_model.desc").When(() => Provider == AiProvider.Ollama && _isCheckingOllama == false && _ollamaModels != null && _ollamaModels.Count == 0)
                .Note("ai.ollama.off", "ai.ollama.off.desc").When(() => Provider == AiProvider.Ollama && _isCheckingOllama == false && _ollamaModels == null)
                .Choice("ai.ollama.model", "ai.ollama.model.desc", () => _ollamaModels, GetOllamaModelIndex, SetOllamaModel).When(() => Provider == AiProvider.Ollama && IsOllamaReady)
                .Button("ai.ollama.install", "ai.ollama.install.desc", "ai.ollama.install.button", () => Application.OpenURL(OllamaDownloadUrl)).When(() => Provider == AiProvider.Ollama && IsOllamaReady == false)

                //== 구독 · Claude Code
                .Note("ai.cc.found", "ai.cc.found.desc").When(() => Provider == AiProvider.ClaudeCode && _claudeCodePath != null)
                .Note("ai.cc.missing", "ai.cc.missing.desc").When(() => Provider == AiProvider.ClaudeCode && _claudeCodePath == null)
                .Button("ai.cc.install", "ai.cc.install.desc", "ai.cc.install.button", () => Application.OpenURL(ClaudeCodeGuideUrl)).When(() => Provider == AiProvider.ClaudeCode)

                //== 구독 · Codex
                .Note("ai.codex.found", "ai.codex.found.desc").When(() => Provider == AiProvider.Codex && _codexPath != null)
                .Note("ai.codex.missing", "ai.codex.missing.desc").When(() => Provider == AiProvider.Codex && _codexPath == null)
                .Button("ai.cc.install", "ai.codex.install.desc", "ai.cc.install.button", () => Application.OpenURL(CodexGuideUrl)).When(() => Provider == AiProvider.Codex)

                //== 설치한 뒤 다시 찾기(Ollama·Claude Code·Codex 공통)
                .Button("ai.cc.recheck", null, "ai.cc.recheck.button", RefreshTools, () => _isCheckingOllama == false).When(NeedsRecheck)

                //== API 키
                .Note("ai.gemini.note", "ai.gemini.note.desc").When(() => Provider == AiProvider.Gemini)
                .Button("ai.get_key", "ai.get_key.desc", "ai.get_key.button", OpenKeyPage).When(() => IsApiProvider)
                .Text("ai.key", "ai.key.desc", GetKey, SetKey, true).When(() => IsApiProvider)
                .Text("ai.model", "ai.model.desc", GetModelSetting, SetModel).When(() => IsApiProvider)

                //== 공통
                .Text("ai.style", "ai.style.desc", () => _settings.Style ?? string.Empty, value => Change(() => _settings.Style = value)).When(() => UsesAi)
                .Button("ai.test", "ai.test.desc", "ai.test.button", RunTest, () => IsReady && _isBusy == false).When(() => Provider != AiProvider.None);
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

            //== 기본 정리는 바로(이 PC 안에서) 끝난다
            if (Provider == AiProvider.Basic)
            {
                onDone?.Invoke(TodoTidy.Tidy(input, DateTime.Now), null);
                return;
            }

            _isBusy = true;
            List<string> lines = new List<string>();
            string errorKey = null;
            AiProvider provider = Provider;
            try
            {
                string instruction = AiTodoFormat.BuildInstruction(DateTime.Now, _settings.Style);
                string reply = await CompleteAsync(provider, instruction, input);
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
                Log.Warning($"[Ai] 정리 실패({provider}): {exception.Message}");
            }
            catch (Exception exception)
            {
                errorKey = "ai.error.network";
                Log.Warning($"[Ai] 정리 실패({provider}): {exception.GetType().Name}");
            }
            finally
            {
                _isBusy = false;
            }

            //== AI 가 안 되면 기본 정리로라도 나눠 준다(무엇이 안 됐는지는 errorKey 로 함께 알림)
            if (errorKey != null)
            {
                lines.Clear();
                TodoTidy.Tidy(input, DateTime.Now, lines);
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
                string title = errorKey != null ? "ai.test.failed" : UsesAi ? "ai.test.ok" : "ai.test.basic";
                _bubbles.Say(Texts.Get(title), body);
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

        private void SetProvider(int index)
        {
            Change(() =>
            {
                _settings.Provider = (int)ProviderOrder[Mathf.Clamp(index, 0, ProviderOrder.Length - 1)];
                _settings.HasChosen = true;
            });
            RefreshTools();
        }

        private UniTask<string> CompleteAsync(AiProvider provider, string instruction, string input)
        {
            switch (provider)
            {
                case AiProvider.ClaudeCode:
                    return ClaudeCodeClient.CompleteAsync(instruction, input, _lifetime.Token);
                case AiProvider.Codex:
                    return CodexClient.CompleteAsync(instruction, input, _lifetime.Token);
                case AiProvider.Ollama:
                    return OllamaClient.CompleteAsync(GetOllamaModel(), instruction, input, _lifetime.Token);
                default:
                    return AiTodoClient.CompleteAsync(provider, GetKey(), GetModel(), instruction, input, _lifetime.Token);
            }
        }

        //== 설치형(Ollama·Claude Code·Codex)인데 아직 쓸 수 없을 때만 '다시 찾기'
        private bool NeedsRecheck()
        {
            switch (Provider)
            {
                case AiProvider.Ollama:
                    return IsOllamaReady == false;
                case AiProvider.ClaudeCode:
                    return _claudeCodePath == null;
                case AiProvider.Codex:
                    return _codexPath == null;
                default:
                    return false;
            }
        }

        //== 설치형 AI 를 다시 찾는다(시작할 때, AI 를 고를 때, '다시 찾기'). Ollama 는 고른 경우에만 묻는다
        private void RefreshTools()
        {
            _claudeCodePath = ClaudeCodeClient.FindExecutable();
            _codexPath = CodexClient.FindExecutable();
            if (Provider == AiProvider.ClaudeCode)
            {
                Log.Info(_claudeCodePath != null ? "[Ai] Claude Code 를 찾았다." : "[Ai] Claude Code 를 찾지 못했다.");
            }
            else if (Provider == AiProvider.Codex)
            {
                Log.Info(_codexPath != null ? "[Ai] Codex 를 찾았다." : "[Ai] Codex 를 찾지 못했다.");
            }
            else if (Provider == AiProvider.Ollama)
            {
                RefreshOllamaAsync().Forget();
            }
        }

        private async UniTaskVoid RefreshOllamaAsync()
        {
            if (_isCheckingOllama)
            {
                return;
            }

            _isCheckingOllama = true;
            try
            {
                _ollamaModels = await OllamaClient.ListModelsAsync(_lifetime.Token);
                Log.Info(_ollamaModels == null ? "[Ai] Ollama 가 응답하지 않는다." : $"[Ai] Ollama 모델 {_ollamaModels.Count}개.");
            }
            catch (OperationCanceledException)
            {
                //== 앱이 꺼짐
            }
            finally
            {
                _isCheckingOllama = false;
            }
        }

        //== 고른 모델이 목록에 없으면(지웠거나 처음) 첫 모델. 목록을 아직 모르면 고른 것 그대로
        private string GetOllamaModel()
        {
            string chosen = _settings.OllamaModel;
            if (_ollamaModels == null)
            {
                return chosen;
            }

            if (string.IsNullOrEmpty(chosen) == false && _ollamaModels.Contains(chosen))
            {
                return chosen;
            }

            return _ollamaModels.Count > 0 ? _ollamaModels[0] : null;
        }

        private int GetOllamaModelIndex()
        {
            return _ollamaModels == null ? -1 : Mathf.Max(0, _ollamaModels.IndexOf(GetOllamaModel()));
        }

        private void SetOllamaModel(int index)
        {
            if (_ollamaModels != null && index >= 0 && index < _ollamaModels.Count)
            {
                Change(() => _settings.OllamaModel = _ollamaModels[index]);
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
        //== AiProvider 숫자. 0 이면 쓰지 않음. HasChosen 이 false 인 0 은 기본 정리로 읽는다
        public int Provider;

        //== 사용자가 목록에서 직접 고른 적이 있는지
        public bool HasChosen;

        //== Ollama 모델 이름. 비우면 받은 모델 중 첫 번째
        public string OllamaModel;

        //== AI 마다 모델 이름. 비우면 기본값(AiTodoClient.Default…Model)
        public string ClaudeModel;

        public string OpenAiModel;

        public string GeminiModel;

        //== 정리 양식(지시문에 덧붙일 사용자 규칙). 비우면 없음
        public string Style;
    }
}
