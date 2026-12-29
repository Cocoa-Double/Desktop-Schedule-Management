using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DesktopSchedule.Core.Common;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace DesktopSchedule.Editor
{
    /// <summary>
    /// 문자열 원본 CSV(Assets/Localization/UI.csv)를 Unity Localization 의 String Table Collection "UI" 로 옮깁니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 앱에 보이는 글은 모두 CSV 에 적고, 이 도구가 테이블을 만듭니다. 첫 줄은 머리글(key, ko, en, ja …), 그 아래는 키마다 한 줄입니다.
    /// 머리글의 언어 코드마다 Locale 에셋이 없으면 만들고(Assets/Localization/Locales), Localization Settings 가 없으면 처음에 만듭니다.
    /// 키를 추가·수정하고, CSV 에서 사라진 키는 테이블에서도 지웁니다. 키 ID 는 유지합니다.
    /// </para>
    /// <para>
    /// CSV 를 저장하면(임포트되면) 자동으로 실행합니다. 에디터를 열 때 CSV 가 마지막 동기화 뒤에 바뀌었으면 그때도 실행합니다.
    /// 메뉴 Tools > Desktop Schedule > 문자열 동기화 로 직접 실행할 수도 있습니다.
    /// 빈 칸은 테이블에서도 비워 두며, 실행 중에는 대체 언어(영어) 값이 보입니다.
    /// </para>
    /// <para>
    /// CocoaLib 의 Table Generator(구글 시트 → 마스터 테이블 → String Table) 대신 저장소 안의 CSV 하나로 관리하려고 둡니다. 실행 중 조회는 CocoaLib Localizer 가 합니다.
    /// </para>
    /// </remarks>
    [InitializeOnLoad]
    internal sealed class LocalizationCsvSync : AssetPostprocessor
    {
        #region Constants

        public const string CsvPath = "Assets/Localization/UI.csv";
        public const string TableName = "UI";

        private const string SettingsPath = "Assets/Localization/LocalizationSettings.asset";
        private const string LocalesFolder = "Assets/Localization/Locales";
        private const string TablesFolder = "Assets/Localization/Tables";
        private const string StampPath = "Library/DesktopSchedule.LocalizationSync.txt";
        private const string MenuPath = "Tools/Neko Schedule/문자열 동기화";
        private const string LogTag = "[LocalizationCsvSync]";

        #endregion

        #region Initialization

        static LocalizationCsvSync()
        {
            EditorApplication.delayCall += SyncIfChanged;
        }

        #endregion

        #region Unity Events

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            for (int i = 0; i < imported.Length; i++)
            {
                if (string.Equals(imported[i], CsvPath, StringComparison.OrdinalIgnoreCase))
                {
                    //== 임포트 콜백 안에서는 다른 에셋을 만들고 저장하기에 안전하지 않아 다음 틱에 한다
                    EditorApplication.delayCall += () => Sync(true);
                    return;
                }
            }
        }

        #endregion

        #region Menu

        [MenuItem(MenuPath, false, 20)]
        private static void SyncFromMenu()
        {
            Sync(true);
        }

        #endregion

        #region Internal Methods

        /// <summary>
        /// 빌드 직전에 부릅니다. CSV 를 지금 바로 테이블로 옮깁니다(바뀐 것이 없어도). 컴파일·임포트 중이면 옮기지 못하고 false.
        /// </summary>
        internal static bool SyncForBuild()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return false;
            }

            Sync(false);
            return true;
        }

        #endregion

        #region Private Helpers - Sync

        private static void SyncIfChanged()
        {
            if (File.Exists(CsvPath) == false || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            bool hasTable = LocalizationEditorSettings.GetStringTableCollection(TableName) != null;
            if (hasTable && File.Exists(StampPath) && File.ReadAllText(StampPath) == GetStamp())
            {
                return;
            }

            Sync(false);
        }

        private static void Sync(bool isVerbose)
        {
            if (File.Exists(CsvPath) == false)
            {
                Debug.LogWarning($"{LogTag} {CsvPath} 가 없다.");
                return;
            }

            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += () => Sync(isVerbose);
                return;
            }

            CsvTable csv = CsvTable.Parse(File.ReadAllText(CsvPath, Encoding.UTF8));
            if (csv.Header.Length < 2 || csv.Header[0] != "key")
            {
                Debug.LogError($"{LogTag} {CsvPath} 첫 줄은 key, 언어 코드… 여야 한다.");
                return;
            }

            if (HasDuplicateKey(csv))
            {
                return;
            }

            EnsureFolder(LocalesFolder);
            EnsureFolder(TablesFolder);
            EnsureSettings();

            List<int> columns = new List<int>();
            for (int column = 1; column < csv.Header.Length; column++)
            {
                if (csv.Header[column].Length == 0)
                {
                    continue;
                }

                EnsureLocale(new LocaleIdentifier(csv.Header[column]));
                columns.Add(column);
            }

            StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection(TableName)
                ?? LocalizationEditorSettings.CreateStringTableCollection(TableName, TablesFolder);

            StringTable[] tables = new StringTable[csv.Header.Length];
            for (int i = 0; i < columns.Count; i++)
            {
                LocaleIdentifier id = new LocaleIdentifier(csv.Header[columns[i]]);
                tables[columns[i]] = (collection.GetTable(id) as StringTable) ?? (collection.AddNewTable(id) as StringTable);
            }

            HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
            int changed = 0;
            for (int r = 0; r < csv.Rows.Count; r++)
            {
                CsvTable.Row row = csv.Rows[r];
                keys.Add(row.Key);
                if (collection.SharedData.GetEntry(row.Key) == null)
                {
                    collection.SharedData.AddKey(row.Key);
                    EditorUtility.SetDirty(collection.SharedData);
                }

                for (int i = 0; i < columns.Count; i++)
                {
                    StringTable table = tables[columns[i]];
                    if (table == null)
                    {
                        continue;
                    }

                    string value = row.Get(columns[i]);
                    StringTableEntry entry = table.GetEntry(row.Key);
                    if (entry != null && entry.Value == value)
                    {
                        continue;
                    }

                    if (entry == null && string.IsNullOrEmpty(value))
                    {
                        continue;
                    }

                    table.AddEntry(row.Key, value);
                    EditorUtility.SetDirty(table);
                    changed++;
                }
            }

            //== CSV 에서 사라진 키는 테이블에서도 지운다
            List<string> removed = new List<string>();
            foreach (SharedTableData.SharedTableEntry entry in collection.SharedData.Entries)
            {
                if (keys.Contains(entry.Key) == false)
                {
                    removed.Add(entry.Key);
                }
            }

            for (int i = 0; i < removed.Count; i++)
            {
                collection.RemoveEntry(removed[i]);
            }

            if (removed.Count > 0)
            {
                EditorUtility.SetDirty(collection);
                EditorUtility.SetDirty(collection.SharedData);
                Debug.Log($"{LogTag} CSV 에 없는 키를 지웠다: {string.Join(", ", removed)}");
            }

            AssetDatabase.SaveAssets();
            File.WriteAllText(StampPath, GetStamp());

            if (isVerbose || changed > 0 || removed.Count > 0)
            {
                Debug.Log($"{LogTag} 키 {keys.Count}개 · 언어 {columns.Count}개 · 바뀐 칸 {changed}개 · 지운 키 {removed.Count}개");
            }
        }

        private static bool HasDuplicateKey(CsvTable csv)
        {
            HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < csv.Rows.Count; i++)
            {
                if (keys.Add(csv.Rows[i].Key) == false)
                {
                    Debug.LogError($"{LogTag} {csv.Rows[i].LineNumber}번째 줄의 키 '{csv.Rows[i].Key}' 가 겹쳐 동기화하지 않는다.");
                    return true;
                }
            }

            return false;
        }

        private static void EnsureSettings()
        {
            if (LocalizationEditorSettings.ActiveLocalizationSettings != null)
            {
                return;
            }

            LocalizationSettings settings = AssetDatabase.LoadAssetAtPath<LocalizationSettings>(SettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<LocalizationSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
                Debug.Log($"{LogTag} Localization Settings 를 만들었다: {SettingsPath}");
            }

            LocalizationEditorSettings.ActiveLocalizationSettings = settings;
        }

        private static void EnsureLocale(LocaleIdentifier id)
        {
            if (LocalizationEditorSettings.GetLocale(id) != null)
            {
                return;
            }

            Locale locale = Locale.CreateLocale(id);
            AssetDatabase.CreateAsset(locale, $"{LocalesFolder}/{id.Code}.asset");
            LocalizationEditorSettings.AddLocale(locale, false);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static string GetStamp()
        {
            return File.GetLastWriteTimeUtc(CsvPath).Ticks.ToString();
        }

        #endregion
    }
}
