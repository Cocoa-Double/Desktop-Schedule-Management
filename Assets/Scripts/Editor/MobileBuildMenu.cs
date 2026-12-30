using System.Collections.Generic;
using System.IO;
using DesktopSchedule.Core.Google;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DesktopSchedule.Editor
{
    /// <summary>
    /// 빌드 메뉴(Tools > Neko Schedule): PC·안드로이드 모두 빌드, 모바일 > 안드로이드 빌드·빌드 설정 점검.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 모바일 씬(Assets/Scenes/Mobile.unity)은 빈 씬입니다. 열리면 MobileBoot 가 화면을 코드로 만듭니다.
    /// 빌드 설정의 씬 목록은 데스크톱(Main)용으로 두고, 모바일 빌드는 이 메뉴가 Mobile 씬 하나만 넣어 만듭니다. PC 빌드는 빌드 설정의 켜진 씬(모바일 씬 제외)으로 만듭니다.
    /// '모두 빌드'는 지금 빌드 대상이 아닌 쪽을 먼저 만들고 지금 대상을 마지막에 만들어, 끝나면 빌드 대상이 처음 것으로 돌아옵니다
    /// (안드로이드 대상으로 남으면 에디터에서 데스크톱 씬을 실행할 때 Windows 코드가 빠진 채로 돌기 때문).
    /// </para>
    /// <para>
    /// 빌드는 차례(큐)로 돌립니다. 빌드 대상을 바꾼 뒤에는 **에디터 스크립트가 새 대상으로 다시 컴파일되고 다시 읽힐 때까지 기다렸다가** 빌드합니다.
    /// 같은 호출 안에서 대상을 바꾸고 바로 빌드하면 `#if UNITY_ANDROID` 로 묶인 에디터 코드(AndroidManifestPatcher, 알림 패키지의 매니페스트 처리)가
    /// 아직 없는 상태라 매니페스트 항목이 모두 빠진 APK 가 나옵니다(모두 빌드에서만 생기던 문제). 남은 차례는 SessionState 에 두고, 다시 읽힌 뒤
    /// [InitializeOnLoad] 정적 생성자가 이어서 돌립니다. 다시 읽기가 없으면 30초 뒤에 그냥 이어 갑니다.
    /// </para>
    /// <para>
    /// 빌드 결과가 최신이 되도록 빌드마다 먼저 준비합니다(PrepareBuild): 열린 씬·에셋 저장, 바깥에서 바뀐 파일 다시 읽기(AssetDatabase.Refresh),
    /// 컴파일 중이거나 컴파일 오류가 있으면 멈춤(옛 스크립트로 빌드되지 않게), UI.csv → String Table 동기화.
    /// 그리고 대상마다 Addressables 내용(현지화 테이블 등)을 그 대상으로 다시 만든 뒤 플레이어를 빌드합니다(BuildAddressables). 끝난 시각을 콘솔과 결과 창에 남깁니다.
    /// </para>
    /// <para>
    /// 빌드 전에 점검합니다(Preflight): 제품·패키지 이름을 ProjectIdentity 값으로 맞추고(안드로이드 personal.cocoa.neko_schedule, 아이폰 personal.cocoa.nekoschedule),
    /// IL2CPP·ARM64·최소 SDK 를 확인합니다. 빌드에 넣는 구글 클라이언트(Resources/google_mobile.json)는 개인·지인용 빌드에만 둡니다.
    /// 없으면 사용자가 휴대폰에서 자기 클라이언트 ID 를 넣습니다(PC 설정의 QR, docs/GOOGLE_SETUP.md). 공개 릴리즈는 없이 빌드합니다.
    /// </para>
    /// <para>
    /// 빌드 대상이 다르면 먼저 바꿉니다(처음엔 오래 걸림, 위의 다시 읽기 기다림 포함). 결과물은 프로젝트 폴더의 Builds 아래(Windows, Android)에 둡니다(저장소에 올리지 않음).
    /// 안드로이드 서명: 저장소 맨 위에 keystore.properties 가 있으면 그 릴리즈 키로 서명하고 끝나면 Player Settings 를 되돌립니다(ReleaseKeystore). 없으면 Unity 디버그 키.
    /// </para>
    /// <para>
    /// 안드로이드 빌드 뒤에는 최종 매니페스트를 확인합니다(VerifyAndroidManifest): .ics 파일 제공자, 휴대폰 알림 수신기, 백업 끄기, 앱 딥링크 스킴(구글 로그인·설정 링크).
    /// Unity 6 의 증분 빌드가 두 번째 패스(Tundra additional run)를 돌 때 IPostGenerateGradleAndroidProject·AndroidProjectFilesModifier 콜백을 하나도 부르지 않고
    /// 끝나는 일이 있어(이때 AndroidManifestPatcher 와 알림 패키지의 항목이 모두 빠진 APK 가 나옴), 빠졌으면 빌드 캐시를 지우고(CleanBuildCache) 한 번 다시 빌드합니다.
    /// </para>
    /// </remarks>
    [InitializeOnLoad]
    public static class MobileBuildMenu
    {
        #region Constants

        private const string ScenePath = "Assets/Scenes/Mobile.unity";
        private const string AndroidPath = "Builds/Android/DesktopSchedule.apk";
        private const string WindowsFolder = "Builds/Windows";
        private const string GoogleClientPath = "Assets/Resources/google_mobile.json";
        private const int AndroidMinSdk = 25;
        private const string GradleProjectPath = "Library/Bee/Android/Prj";
        private const string ProviderMarker = "personal.cocoa.nekoschedule.IcsFileProvider";
        private const string NotificationMarker = "com.unity.androidnotifications.UnityNotificationManager";

        private const string StepAndroid = "Android";
        private const string StepWindows = "Windows";
        private const string QueueKey = "NekoSchedule.Build.Queue";
        private const string ResultsKey = "NekoSchedule.Build.Results";
        private const string TitleKey = "NekoSchedule.Build.Title";
        private const string RevealKey = "NekoSchedule.Build.Reveal";
        private const string AwaitReloadKey = "NekoSchedule.Build.AwaitReload";
        private const string SwitchedAtKey = "NekoSchedule.Build.SwitchedAt";
        private const float ReloadTimeout = 30f;

        #endregion

        #region Initialization

        //== 빌드 대상을 바꾸느라 에디터가 다시 읽혔으면 남은 빌드 차례를 이어서 돌린다
        static MobileBuildMenu()
        {
            if (string.IsNullOrEmpty(SessionState.GetString(QueueKey, string.Empty)))
            {
                return;
            }

            SessionState.SetBool(AwaitReloadKey, false);
            EditorApplication.delayCall += RunQueue;
        }

        #endregion

        #region Menu

        [MenuItem("Tools/Neko Schedule/PC·안드로이드 모두 빌드", false, 0)]
        private static void BuildAll()
        {
            if (PrepareBuild("PC·안드로이드 모두 빌드") == false)
            {
                return;
            }

            //== 지금 대상이 아닌 쪽을 먼저, 지금 대상을 마지막에 만든다(끝나면 대상이 처음 것으로 돌아옴)
            bool isAndroidActive = EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;
            StartQueue("PC·안드로이드 모두 빌드", isAndroidActive ? StepWindows + "," + StepAndroid : StepAndroid + "," + StepWindows, false);
        }

        [MenuItem("Tools/Neko Schedule/모바일/안드로이드 빌드 (APK)")]
        private static void BuildAndroid()
        {
            if (PrepareBuild("모바일 빌드"))
            {
                StartQueue("모바일 빌드", StepAndroid, true);
            }
        }

        [MenuItem("Tools/Neko Schedule/모바일/빌드 설정 점검")]
        private static void CheckOnly()
        {
            List<string> notes = new List<string>();
            Preflight(BuildTarget.Android, notes);

            string message = notes.Count == 0 ? "고칠 것이 없습니다." : string.Join("\n\n", notes);
            EditorUtility.DisplayDialog("모바일 빌드 설정 점검", message, "확인");
        }

        #endregion

        #region Private Helpers - Queue

        private static void StartQueue(string title, string steps, bool isRevealed)
        {
            SessionState.SetString(QueueKey, steps);
            SessionState.SetString(ResultsKey, string.Empty);
            SessionState.SetString(TitleKey, title);
            SessionState.SetBool(RevealKey, isRevealed);
            SessionState.SetBool(AwaitReloadKey, false);
            RunQueue();
        }

        //== 차례의 맨 앞을 돌린다. 대상이 다르면 바꾸고 다시 읽힐 때까지 기다린다(정적 생성자나 delayCall 이 다시 부름)
        private static void RunQueue()
        {
            string queue = SessionState.GetString(QueueKey, string.Empty);
            if (queue.Length == 0)
            {
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += RunQueue;
                return;
            }

            if (SessionState.GetBool(AwaitReloadKey, false))
            {
                if (EditorApplication.timeSinceStartup - SessionState.GetFloat(SwitchedAtKey, 0f) < ReloadTimeout)
                {
                    EditorApplication.delayCall += RunQueue;
                    return;
                }

                SessionState.SetBool(AwaitReloadKey, false);
                Debug.Log("[Build] 대상을 바꾼 뒤 에디터 다시 읽기가 없어 그대로 이어 간다.");
            }

            int comma = queue.IndexOf(',');
            string step = comma < 0 ? queue : queue.Substring(0, comma);
            string rest = comma < 0 ? string.Empty : queue.Substring(comma + 1);
            bool isAndroid = step == StepAndroid;
            BuildTarget target = isAndroid ? BuildTarget.Android : BuildTarget.StandaloneWindows64;
            if (EditorUserBuildSettings.activeBuildTarget != target)
            {
                BuildTargetGroup group = isAndroid ? BuildTargetGroup.Android : BuildTargetGroup.Standalone;
                Debug.Log($"[Build] 빌드 대상을 {target} 로 바꾼다. 에디터 스크립트가 다시 읽힌 뒤 빌드한다.");
                if (EditorUserBuildSettings.SwitchActiveBuildTarget(group, target) == false)
                {
                    Debug.LogError($"[Build] {target} 로 바꾸지 못했다. Unity Hub 에서 해당 빌드 모듈을 설치했는지 확인할 것.");
                    FinishStep(step, false, rest);
                    return;
                }

                SessionState.SetBool(AwaitReloadKey, true);
                SessionState.SetFloat(SwitchedAtKey, (float)EditorApplication.timeSinceStartup);
                EditorApplication.delayCall += RunQueue;
                return;
            }

            //== 빌드 중 에디터가 멈춰도 같은 차례를 다시 돌리지 않게 먼저 뺀다
            SessionState.SetString(QueueKey, rest);
            bool isRevealed = SessionState.GetBool(RevealKey, false);
            bool isOk = isAndroid ? BuildAndroidApk(isRevealed) : BuildWindows(isRevealed);
            FinishStep(step, isOk, rest);
        }

        private static void FinishStep(string step, bool isOk, string rest)
        {
            string results = SessionState.GetString(ResultsKey, string.Empty);
            SessionState.SetString(ResultsKey, results + (results.Length > 0 ? "," : string.Empty) + step + "=" + (isOk ? "1" : "0"));
            SessionState.SetString(QueueKey, rest);
            if (rest.Length > 0)
            {
                EditorApplication.delayCall += RunQueue;
                return;
            }

            ShowSummary();
        }

        //== 모두 빌드면 결과 창을 보이고 차례 기록을 지운다
        private static void ShowSummary()
        {
            string title = SessionState.GetString(TitleKey, "빌드");
            string[] results = SessionState.GetString(ResultsKey, string.Empty).Split(',');
            SessionState.EraseString(ResultsKey);
            SessionState.EraseString(TitleKey);
            SessionState.EraseBool(RevealKey);
            SessionState.EraseBool(AwaitReloadKey);
            SessionState.EraseFloat(SwitchedAtKey);
            if (results.Length < 2)
            {
                return;
            }

            bool isWindowsOk = false;
            bool isAndroidOk = false;
            for (int i = 0; i < results.Length; i++)
            {
                isWindowsOk |= results[i] == StepWindows + "=1";
                isAndroidOk |= results[i] == StepAndroid + "=1";
            }

            string result = $"PC: {(isWindowsOk ? "성공" : "실패")}\n안드로이드: {(isAndroidOk ? "성공" : "실패")}\n({System.DateTime.Now:HH:mm:ss} 빌드)";
            Debug.Log("[Build] " + title + " 끝. " + result.Replace("\n", ", "));
            if (EditorUtility.DisplayDialog(title, result + (isWindowsOk && isAndroidOk ? string.Empty : "\n\n실패한 쪽은 콘솔을 확인해 주세요."), "Builds 폴더 열기", "닫기"))
            {
                EditorUtility.RevealInFinder(isWindowsOk ? WindowsFolder : AndroidPath);
            }
        }

        #endregion

        #region Private Helpers

        //== 빌드가 최신 파일로 되도록 준비한다. 멈춰야 하면 창으로 알리고 false
        private static bool PrepareBuild(string title)
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo() == false)
            {
                return false;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorUtility.DisplayDialog(title, "바뀐 스크립트·에셋을 아직 읽는 중입니다(컴파일·임포트).\n끝난 뒤 다시 눌러 주세요. 지금 빌드하면 옛 코드로 만들어질 수 있습니다.", "확인");
                return false;
            }

            if (EditorUtility.scriptCompilationFailed)
            {
                EditorUtility.DisplayDialog(title, "스크립트 컴파일 오류가 있습니다. 콘솔의 오류를 고친 뒤 다시 빌드해 주세요.", "확인");
                return false;
            }

            if (LocalizationCsvSync.SyncForBuild() == false)
            {
                Debug.LogWarning("[Build] 문자열 동기화를 하지 못했다(컴파일·임포트 중). 마지막으로 동기화한 String Table 로 빌드한다.");
            }

            AssetDatabase.SaveAssets();
            return true;
        }

        //== 지금 빌드 대상으로 Addressables 내용(현지화 테이블 등)을 다시 만든다. Addressables 설정이 없으면 건너뛴다
        private static bool BuildAddressables(string target)
        {
            AddressableAssetSettings settings = AddressableAssetSettingsDefaultObject.Settings;
            if (settings == null)
            {
                return true;
            }

            AddressableAssetSettings.BuildPlayerContent(out AddressablesPlayerBuildResult result);
            if (result != null && string.IsNullOrEmpty(result.Error) == false)
            {
                Debug.LogError($"[Build] {target} Addressables 내용 빌드 실패: {result.Error}");
                return false;
            }

            Debug.Log($"[Build] {target} Addressables 내용을 다시 만들었다.");
            return true;
        }

        private static bool BuildAndroidApk(bool isRevealed)
        {
            EditorUserBuildSettings.buildAppBundle = false;
            return Build(BuildTargetGroup.Android, BuildTarget.Android, AndroidPath, BuildOptions.None, isRevealed);
        }

        //== PC(Windows 64비트) 빌드. 빌드 설정의 켜진 씬에서 모바일 씬을 뺀 것으로 만든다
        private static bool BuildWindows(bool isRevealed)
        {
            List<string> scenes = new List<string>();
            EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
            for (int i = 0; i < buildScenes.Length; i++)
            {
                if (buildScenes[i].enabled && buildScenes[i].path != ScenePath)
                {
                    scenes.Add(buildScenes[i].path);
                }
            }

            if (scenes.Count == 0)
            {
                Debug.LogError("[Build] 빌드 설정에 켜진 PC 씬이 없다(File > Build Profiles 의 씬 목록).");
                return false;
            }

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
            {
                Debug.LogError("[Build] 빌드 대상이 Windows 가 아니다(빌드 차례가 대상을 먼저 바꾼다).");
                return false;
            }

            List<string> notes = new List<string>();
            if (ProjectIdentity.Apply(notes))
            {
                notes.Add("ProjectSettings 가 바뀌었습니다. 함께 커밋해 주세요.");
            }

            for (int i = 0; i < notes.Count; i++)
            {
                Debug.Log("[Build] " + notes[i]);
            }

            if (BuildAddressables("PC") == false)
            {
                return false;
            }

            Directory.CreateDirectory(WindowsFolder);
            string path = WindowsFolder + "/" + PlayerSettings.productName + ".exe";
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None
            };

            BuildSummary summary = BuildPipeline.BuildPlayer(options).summary;
            if (summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[Build] PC 빌드 실패({summary.result}). 오류 {summary.totalErrors}개, 콘솔을 확인할 것.");
                return false;
            }

            Debug.Log($"[Build] PC 빌드 성공: {Path.GetFullPath(path)} ({summary.totalSize / (1024 * 1024)} MB, {summary.totalTime:mm\\:ss}, {System.DateTime.Now:HH:mm:ss} 끝)");
            if (isRevealed)
            {
                EditorUtility.RevealInFinder(path);
            }

            return true;
        }

        private static bool Build(BuildTargetGroup group, BuildTarget target, string path, BuildOptions buildOptions, bool isRevealed)
        {
            if (File.Exists(ScenePath) == false)
            {
                Debug.LogError($"[Mobile] 모바일 씬({ScenePath})이 없다.");
                return false;
            }

            if (EditorUserBuildSettings.activeBuildTarget != target)
            {
                Debug.LogError($"[Mobile] 빌드 대상이 {target} 가 아니다(빌드 차례가 대상을 먼저 바꾼다).");
                return false;
            }

            List<string> notes = new List<string>();
            Preflight(target, notes);
            for (int i = 0; i < notes.Count; i++)
            {
                Debug.Log("[Mobile] " + notes[i]);
            }

            if (BuildAddressables(target.ToString()) == false)
            {
                return false;
            }

            string directory = Path.GetDirectoryName(path);
            if (string.IsNullOrEmpty(directory) == false)
            {
                Directory.CreateDirectory(directory);
            }

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = path,
                target = target,
                targetGroup = group,
                options = buildOptions
            };

            using (ReleaseKeystore keystore = target == BuildTarget.Android ? ReleaseKeystore.Apply() : null)
            {
                BuildSummary summary = BuildAndVerify(options, buildOptions, target);
                if (summary.result == BuildResult.Succeeded)
                {
                    keystore?.RecordBuilt();
                    Debug.Log($"[Mobile] {target} 빌드 성공{(keystore == null ? string.Empty : keystore.IsSigned ? "(릴리즈 키 서명)" : "(디버그 키 서명)")}: {Path.GetFullPath(path)} ({summary.totalSize / (1024 * 1024)} MB, {summary.totalTime:mm\\:ss}, {System.DateTime.Now:HH:mm:ss} 끝)");
                    if (isRevealed)
                    {
                        EditorUtility.RevealInFinder(path);
                    }

                    return true;
                }

                Debug.LogError($"[Mobile] {target} 빌드 실패({summary.result}). 오류 {summary.totalErrors}개, 콘솔을 확인할 것.");
                return false;
            }
        }

        //== 플레이어를 빌드하고, 안드로이드면 최종 매니페스트를 확인해 빠졌으면 빌드 캐시를 지우고 한 번 더 빌드한다
        private static BuildSummary BuildAndVerify(BuildPlayerOptions options, BuildOptions buildOptions, BuildTarget target)
        {
            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result == BuildResult.Succeeded && target == BuildTarget.Android)
            {
                List<string> missing = VerifyAndroidManifest();
                if (missing.Count > 0)
                {
                    Debug.LogWarning($"[Mobile] 최종 매니페스트에 {string.Join(", ", missing)} 이(가) 빠졌다(Unity 증분 빌드가 안드로이드 콜백을 건너뜀). 빌드 캐시를 지우고 다시 빌드한다.");
                    options.options = buildOptions | BuildOptions.CleanBuildCache;
                    report = BuildPipeline.BuildPlayer(options);
                    summary = report.summary;
                    missing = summary.result == BuildResult.Succeeded ? VerifyAndroidManifest() : missing;
                    if (summary.result == BuildResult.Succeeded && missing.Count > 0)
                    {
                        Debug.LogError($"[Mobile] 다시 빌드해도 매니페스트에 {string.Join(", ", missing)} 이(가) 없다. 콘솔에서 [Android] 줄을 확인할 것.");
                        EditorUtility.DisplayDialog("모바일 빌드", $"APK 는 만들었지만 매니페스트에 {string.Join(", ", missing)} 이(가) 빠졌습니다.\n이 APK 로는 해당 기능이 동작하지 않습니다. 콘솔을 확인해 주세요.", "확인");
                    }
                }
            }

            return summary;
        }

        //== 마지막 안드로이드 빌드의 최종(패키징된) 매니페스트에서 빠진 항목 이름. 매니페스트를 못 찾으면 확인하지 않는다(빈 목록)
        private static List<string> VerifyAndroidManifest()
        {
            List<string> missing = new List<string>();
            string manifest = FindPackagedManifest();
            if (manifest == null)
            {
                Debug.LogWarning($"[Mobile] {GradleProjectPath} 아래에서 최종 매니페스트를 찾지 못해 확인을 건너뛴다.");
                return missing;
            }

            string text = File.ReadAllText(manifest);
            if (text.Contains(ProviderMarker) == false)
            {
                missing.Add(".ics 파일 제공자");
            }

            if (text.Contains(NotificationMarker) == false)
            {
                missing.Add("휴대폰 알림 수신기");
            }

            if (text.Contains("android:allowBackup=\"false\"") == false)
            {
                missing.Add("백업 끄기");
            }

            if (text.Contains("android:scheme=\"" + GoogleClientSetup.AppScheme + "\"") == false)
            {
                missing.Add("앱 딥링크(구글 로그인·설정 링크)");
            }

            string scheme = ReadGoogleScheme();
            if (scheme != null && text.Contains("android:scheme=\"" + scheme + "\"") == false)
            {
                missing.Add("빌드에 넣은 구글 클라이언트 딥링크");
            }

            return missing;
        }

        //== launcher 모듈이 패키징한 매니페스트(release·debug 중 가장 최근 것)
        private static string FindPackagedManifest()
        {
            if (Directory.Exists(GradleProjectPath) == false)
            {
                return null;
            }

            string latest = null;
            System.DateTime latestTime = System.DateTime.MinValue;
            foreach (string file in Directory.GetFiles(GradleProjectPath, "AndroidManifest.xml", SearchOption.AllDirectories))
            {
                string normalized = file.Replace('\\', '/');
                if (normalized.Contains("/launcher/build/intermediates/packaged_manifests/") == false)
                {
                    continue;
                }

                System.DateTime time = File.GetLastWriteTimeUtc(file);
                if (time > latestTime)
                {
                    latestTime = time;
                    latest = file;
                }
            }

            return latest;
        }

        //== google_mobile.json 의 클라이언트 ID 를 뒤집은 딥링크 스킴(AndroidManifestPatcher 와 같은 규칙). 없으면 null
        private static string ReadGoogleScheme()
        {
            if (File.Exists(GoogleClientPath) == false)
            {
                return null;
            }

            GoogleClientFile file = JsonUtility.FromJson<GoogleClientFile>(File.ReadAllText(GoogleClientPath));
            return GoogleClientSetup.ReversedClientScheme(file != null && file.client_id != null ? file.client_id.Trim() : null);
        }

        [System.Serializable]
        private sealed class GoogleClientFile
        {
            public string client_id;
        }

        //== 고칠 수 있는 것은 고치고 notes 에 남긴다
        private static void Preflight(BuildTarget target, List<string> notes)
        {
            NamedBuildTarget named = target == BuildTarget.iOS ? NamedBuildTarget.iOS : NamedBuildTarget.Android;
            if (ProjectIdentity.Apply(notes))
            {
                notes.Add("ProjectSettings 가 바뀌었습니다. 함께 커밋해 주세요.");
            }

            if (target == BuildTarget.Android)
            {
                if (PlayerSettings.GetScriptingBackend(named) != ScriptingImplementation.IL2CPP)
                {
                    PlayerSettings.SetScriptingBackend(named, ScriptingImplementation.IL2CPP);
                    notes.Add("스크립트 백엔드를 IL2CPP 로 바꿨습니다(64비트 빌드에 필요).");
                }

                if ((PlayerSettings.Android.targetArchitectures & AndroidArchitecture.ARM64) == 0)
                {
                    PlayerSettings.Android.targetArchitectures |= AndroidArchitecture.ARM64;
                    notes.Add("대상 아키텍처에 ARM64 를 더했습니다.");
                }

                if ((int)PlayerSettings.Android.minSdkVersion < AndroidMinSdk)
                {
                    PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)AndroidMinSdk;
                    notes.Add($"최소 안드로이드 버전을 API {AndroidMinSdk}(7.1)로 올렸습니다(앱 바로가기에 필요).");
                }

                int targetSdk = (int)PlayerSettings.Android.targetSdkVersion;
                if (targetSdk != 0 && targetSdk < 33)
                {
                    notes.Add($"대상 SDK 가 API {targetSdk} 입니다. 휴대폰 알림(Mobile Notifications)은 API 33 이상이 필요합니다. Player Settings 에서 '자동(최신)'으로 두기를 권합니다.");
                }
            }

            if (target == BuildTarget.Android || target == BuildTarget.iOS)
            {
                notes.Add(File.Exists(GoogleClientPath)
                    ? $"빌드에 내 구글 클라이언트({GoogleClientPath})가 들어갑니다. 개인·지인용 빌드에만 쓰고, 공개 릴리즈는 이 파일을 빼고 빌드해 주세요(docs/RELEASE.md)."
                    : "빌드에 구글 클라이언트가 없습니다(공개 릴리즈는 이게 정상). 사용자는 PC 설정의 QR 이나 휴대폰 설정에서 자기 클라이언트 ID 를 넣습니다(docs/GOOGLE_SETUP.md).");
            }
        }

        #endregion
    }
}
