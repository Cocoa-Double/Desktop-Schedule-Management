using System.IO;
using UnityEditor;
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
    /// 빌드 대상이 다르면 먼저 바꿉니다(처음엔 오래 걸림). 결과물은 프로젝트 폴더의 Builds 아래에 둡니다(저장소에 올리지 않음).
    /// 패키지 이름·서명·최소 OS 버전은 Player Settings 에서 정합니다.
    /// </para>
    /// </remarks>
    public static class MobileBuildMenu
    {
        #region Constants

        private const string ScenePath = "Assets/Scenes/Mobile.unity";
        private const string AndroidPath = "Builds/Android/DesktopSchedule.apk";
        private const string IosPath = "Builds/iOS";

        #endregion

        #region Menu

        [MenuItem("Tools/Desktop Schedule/모바일/씬 만들기·열기")]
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

        [MenuItem("Tools/Desktop Schedule/모바일/안드로이드 빌드 (APK)")]
        private static void BuildAndroid()
        {
            EditorUserBuildSettings.buildAppBundle = false;
            Build(BuildTargetGroup.Android, BuildTarget.Android, AndroidPath);
        }

        [MenuItem("Tools/Desktop Schedule/모바일/iOS 빌드 (Xcode 프로젝트)")]
        private static void BuildIos()
        {
            Build(BuildTargetGroup.iOS, BuildTarget.iOS, IosPath);
        }

        #endregion

        #region Private Helpers

        private static void Build(BuildTargetGroup group, BuildTarget target, string path)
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
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[Mobile] {target} 빌드 성공: {Path.GetFullPath(path)} ({summary.totalSize / (1024 * 1024)} MB, {summary.totalTime:mm\\:ss})");
                EditorUtility.RevealInFinder(path);
            }
            else
            {
                Debug.LogError($"[Mobile] {target} 빌드 실패({summary.result}). 오류 {summary.totalErrors}개, 콘솔을 확인할 것.");
            }
        }

        #endregion
    }
}
