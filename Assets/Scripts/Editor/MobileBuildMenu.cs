using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DesktopSchedule.Editor
{
    /// <summary>
    /// 모바일 씬 만들기와 모바일 빌드 메뉴(Tools > Desktop Schedule > 모바일).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 모바일 씬(Assets/Scenes/Mobile.unity)은 빈 씬입니다. 열리면 MobileBoot 가 화면을 코드로 만듭니다.
    /// 빌드 설정의 씬 목록은 데스크톱(Main)용으로 두고, 모바일 빌드는 이 메뉴가 Mobile 씬 하나만 넣어 만듭니다.
    /// </para>
    /// <para>
    /// 빌드 전에 점검합니다(Preflight): 제품·패키지 이름을 ProjectIdentity 값으로 맞추고(안드로이드 personal.cocoa.neko_schedule, 아이폰 personal.cocoa.nekoschedule),
    /// IL2CPP·ARM64·최소 SDK 를 확인하고, 구글 클라이언트 파일(Resources/google_mobile.json)이 없으면 동기화가 안 된다고 묻습니다.
    /// </para>
    /// <para>
    /// 빌드 대상이 다르면 먼저 바꿉니다(처음엔 오래 걸림). 결과물은 프로젝트 폴더의 Builds 아래에 둡니다(저장소에 올리지 않음).
    /// '빌드 후 폰에 설치'는 USB 디버깅으로 연결한 폰에 바로 깔고 실행합니다. 서명은 아직 디버그 키입니다(직접 배포할 때는 Player Settings 에서 키 저장소를 정함).
    /// </para>
    /// </remarks>
    public static class MobileBuildMenu
    {
        #region Constants

        private const string ScenePath = "Assets/Scenes/Mobile.unity";
        private const string AndroidPath = "Builds/Android/DesktopSchedule.apk";
        private const string IosPath = "Builds/iOS";
        private const string GoogleClientPath = "Assets/Resources/google_mobile.json";
        private const int AndroidMinSdk = 25;

        #endregion

        #region Menu

        [MenuItem("Tools/Neko Schedule/모바일/씬 만들기·열기")]
        private static void CreateOrOpenScene()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo() == false)
            {
                return;
            }

            if (File.Exists(ScenePath))
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.Log($"[Mobile] 모바일 씬을 만들었다: {ScenePath}. 플레이하면 모바일 화면이 보인다(Game 창을 세로 해상도로).");
            }
        }

        [MenuItem("Tools/Neko Schedule/모바일/안드로이드 빌드 (APK)")]
        private static void BuildAndroid()
        {
            EditorUserBuildSettings.buildAppBundle = false;
            Build(BuildTargetGroup.Android, BuildTarget.Android, AndroidPath, BuildOptions.None);
        }

        [MenuItem("Tools/Neko Schedule/모바일/안드로이드 빌드 후 폰에 설치")]
        private static void BuildAndRunAndroid()
        {
            EditorUserBuildSettings.buildAppBundle = false;
            Build(BuildTargetGroup.Android, BuildTarget.Android, AndroidPath, BuildOptions.AutoRunPlayer);
        }

        [MenuItem("Tools/Neko Schedule/모바일/iOS 빌드 (Xcode 프로젝트)")]
        private static void BuildIos()
        {
            Build(BuildTargetGroup.iOS, BuildTarget.iOS, IosPath, BuildOptions.None);
        }

        [MenuItem("Tools/Neko Schedule/모바일/빌드 설정 점검")]
        private static void CheckOnly()
        {
            List<string> notes = new List<string>();
            bool hasClient = Preflight(BuildTarget.Android, notes);
            if (hasClient == false)
            {
                notes.Add($"구글 클라이언트 파일({GoogleClientPath})이 없습니다. 휴대폰에서 구글 로그인·동기화를 할 수 없습니다(docs/MOBILE_SETUP.md).");
            }

            string message = notes.Count == 0 ? "고칠 것이 없습니다." : string.Join("\n\n", notes);
            EditorUtility.DisplayDialog("모바일 빌드 설정 점검", message, "확인");
        }

        #endregion

        #region Private Helpers

        private static void Build(BuildTargetGroup group, BuildTarget target, string path, BuildOptions buildOptions)
        {
            if (File.Exists(ScenePath) == false)
            {
                EditorUtility.DisplayDialog("모바일 빌드", "모바일 씬이 없습니다. 먼저 '씬 만들기·열기'를 실행해 주세요.", "확인");
                return;
            }

            if (EditorUserBuildSettings.activeBuildTarget != target && EditorUserBuildSettings.SwitchActiveBuildTarget(group, target) == false)
            {
                EditorUtility.DisplayDialog("모바일 빌드", $"{target} 로 바꾸지 못했습니다. Unity Hub 에서 해당 빌드 모듈을 설치했는지 확인해 주세요.", "확인");
                return;
            }

            List<string> notes = new List<string>();
            bool hasClient = Preflight(target, notes);
            for (int i = 0; i < notes.Count; i++)
            {
                Debug.Log("[Mobile] " + notes[i]);
            }

            if (hasClient == false && EditorUtility.DisplayDialog("모바일 빌드", $"구글 클라이언트 파일({GoogleClientPath})이 없습니다.\n이대로 빌드하면 휴대폰에서 구글 로그인·동기화를 할 수 없습니다(docs/MOBILE_SETUP.md).", "그래도 빌드", "취소") == false)
            {
                return;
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

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[Mobile] {target} 빌드 성공: {Path.GetFullPath(path)} ({summary.totalSize / (1024 * 1024)} MB, {summary.totalTime:mm\\:ss})");
                if ((buildOptions & BuildOptions.AutoRunPlayer) == 0)
                {
                    EditorUtility.RevealInFinder(path);
                }
            }
            else
            {
                Debug.LogError($"[Mobile] {target} 빌드 실패({summary.result}). 오류 {summary.totalErrors}개, 콘솔을 확인할 것.");
            }
        }

        //== 고칠 수 있는 것은 고치고 notes 에 남긴다. 구글 클라이언트 파일이 있으면 true
        private static bool Preflight(BuildTarget target, List<string> notes)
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

            return File.Exists(GoogleClientPath);
        }

        #endregion
    }
}
