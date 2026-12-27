using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;

namespace DesktopSchedule.Editor
{
    /// <summary>
    /// 제품·회사·패키지 이름과 모든 대상에 필요한 스크립트 기호(COCOALIB_LOCALIZATION_PRELOAD)를 정해 둔 값으로 맞춥니다. 에디터가 켜지거나 스크립트를 다시 읽을 때마다 확인하고, 다르면 고쳐 저장합니다(ProjectSettings 가 바뀌면 커밋).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 제품 이름 Neko Schedule 은 PC 의 exe 이름·창 제목에, 회사 Cocoa 와 함께 저장 폴더(LocalLow\Cocoa\Neko Schedule)·PlayerPrefs 경로에 쓰입니다. 예전 자리(DefaultCompany\Desktop-Schedule-Management 등)의 저장 폴더·설정은
    /// PC 앱이 처음 켜질 때 App/LegacyDataMigration 이 옮깁니다.
    /// </para>
    /// <para>
    /// 패키지 이름: 안드로이드 personal.cocoa.neko_schedule, 아이폰 personal.cocoa.nekoschedule(번들 ID 는 '_' 를 쓸 수 없음). 구글 OAuth(iOS 유형) 클라이언트도 아이폰 번들 ID 로 만듭니다.
    /// 화면에 보이는 이름은 Core AppIdentity.Name 과 같아야 합니다(에디터 어셈블리는 Core 를 참조하지 않아 값을 따로 둠).
    /// </para>
    /// </remarks>
    [InitializeOnLoad]
    public static class ProjectIdentity
    {
        #region Constants

        public const string ProductName = "Neko Schedule";
        public const string CompanyName = "Cocoa";
        public const string AndroidPackage = "personal.cocoa.neko_schedule";
        public const string IosBundleId = "personal.cocoa.nekoschedule";

        //== 모든 대상(PC·안드로이드·아이폰)에 있어야 하는 스크립트 기호. CocoaLib 현지화의 미리 읽기(PreloadTables, Localizer.TryGet)가 이 기호로 켜진다
        private static readonly string[] RequiredDefines = { "COCOALIB_LOCALIZATION_PRELOAD" };

        private static readonly NamedBuildTarget[] Targets = { NamedBuildTarget.Standalone, NamedBuildTarget.Android, NamedBuildTarget.iOS };

        #endregion

        #region Initialization

        static ProjectIdentity()
        {
            //== 가져오기 도중에 설정을 바꾸지 않도록 한 박자 늦춘다
            EditorApplication.delayCall += () =>
            {
                List<string> notes = new List<string>();
                if (Apply(notes))
                {
                    AssetDatabase.SaveAssets();
                    for (int i = 0; i < notes.Count; i++)
                    {
                        UnityEngine.Debug.Log("[Project] " + notes[i]);
                    }
                }
            };
        }

        #endregion

        #region Public API

        /// <summary>다른 값을 고칩니다. 고친 것이 있으면 true(notes 에 무엇을 고쳤는지).</summary>
        public static bool Apply(List<string> notes)
        {
            bool isChanged = false;
            if (PlayerSettings.productName != ProductName)
            {
                notes.Add($"제품 이름을 '{PlayerSettings.productName}' 에서 '{ProductName}' 으로 바꿨습니다(PC 저장 폴더는 앱이 처음 켜질 때 옮겨짐).");
                PlayerSettings.productName = ProductName;
                isChanged = true;
            }

            if (PlayerSettings.companyName != CompanyName)
            {
                notes.Add($"회사 이름을 '{PlayerSettings.companyName}' 에서 '{CompanyName}' 으로 바꿨습니다(PC 저장 폴더는 앱이 처음 켜질 때 옮겨짐).");
                PlayerSettings.companyName = CompanyName;
                isChanged = true;
            }

            isChanged |= SetId(NamedBuildTarget.Android, AndroidPackage, notes);
            isChanged |= SetId(NamedBuildTarget.iOS, IosBundleId, notes);
            for (int i = 0; i < Targets.Length; i++)
            {
                isChanged |= EnsureDefines(Targets[i], notes);
            }

            return isChanged;
        }

        #endregion

        #region Private Helpers

        //== 이미 있는 기호는 그대로 두고 빠진 것만 더한다
        private static bool EnsureDefines(NamedBuildTarget target, List<string> notes)
        {
            PlayerSettings.GetScriptingDefineSymbols(target, out string[] defines);
            List<string> list = new List<string>(defines ?? new string[0]);
            List<string> added = new List<string>();
            for (int i = 0; i < RequiredDefines.Length; i++)
            {
                if (list.Contains(RequiredDefines[i]) == false)
                {
                    list.Add(RequiredDefines[i]);
                    added.Add(RequiredDefines[i]);
                }
            }

            if (added.Count == 0)
            {
                return false;
            }

            PlayerSettings.SetScriptingDefineSymbols(target, list.ToArray());
            notes.Add($"{target.TargetName} 스크립트 기호에 {string.Join(", ", added)} 을 더했습니다.");
            return true;
        }

        private static bool SetId(NamedBuildTarget target, string id, List<string> notes)
        {
            string current = PlayerSettings.GetApplicationIdentifier(target);
            if (current == id)
            {
                return false;
            }

            PlayerSettings.SetApplicationIdentifier(target, id);
            notes.Add($"{target.TargetName} 패키지 이름을 '{current}' 에서 '{id}' 로 바꿨습니다.");
            return true;
        }

        #endregion
    }
}
