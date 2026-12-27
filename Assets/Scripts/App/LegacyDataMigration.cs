using System;
using System.IO;
using Cocoa.Lib.Desktop;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Platform.Windows;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 앱 이름을 Desktop Schedule 에서 Neko Schedule 로 바꾼 뒤 처음 켜질 때, 예전 이름의 저장 자리를 새 자리로 옮깁니다(PC).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 씬보다 먼저(BeforeSceneLoad) 돌아, 저장소·설정·창이 읽기 전에 끝냅니다. 옮길 것이 없으면 아무것도 하지 않으므로 매번 돌아도 됩니다.
    /// </para>
    /// <list type="bullet">
    /// <item>저장 폴더: LocalLow\회사\Desktop-Schedule-Management → LocalLow\회사\Neko Schedule. 새 폴더에 없는 파일만 옮기고(Player.log 제외), 빈 예전 폴더는 지웁니다.
    /// 일정·할 일·메모, 구글 로그인, 동기화 기록, 비밀 모드 기록이 여기 있습니다(암호화 키는 경로와 상관없음).</item>
    /// <item>문서 폴더: 문서\Desktop Schedule(백업·내보내기·가져오기) → 문서\Neko Schedule. 새 폴더가 없으면 통째로, 있으면 없는 파일만 옮깁니다.</item>
    /// <item>PlayerPrefs(창 위치·크기, 볼륨 등): 실행한 Windows 빌드에서 레지스트리 HKCU\Software\회사\예전 이름 → 새 이름(RegistryValueCopier).</item>
    /// <item>자동 실행: 예전 이름의 Run 값을 지웁니다. 새 이름 값은 DesktopWindow 가 설정에 맞춰 다시 씁니다(DesktopStartup.Reapply).</item>
    /// </list>
    /// </remarks>
    public static class LegacyDataMigration
    {
        #region Public API

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Run()
        {
            MoveContents(LegacyPersistentPath(), Application.persistentDataPath, true);
            MoveDocuments();
            MovePlayerPrefs();
            DesktopStartup.RemoveValue(AppIdentity.LegacyProductName);
        }

        #endregion

        #region Private Helpers

        //== 저장 폴더는 LocalLow\회사\제품 이름 이므로 형제 폴더가 예전 자리다
        private static string LegacyPersistentPath()
        {
            try
            {
                string current = Path.GetFullPath(Application.persistentDataPath);
                string parent = Path.GetDirectoryName(current.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                if (string.IsNullOrEmpty(parent))
                {
                    return null;
                }

                string legacy = Path.Combine(parent, AppIdentity.LegacyProductName);
                return string.Equals(legacy, current, StringComparison.OrdinalIgnoreCase) ? null : legacy;
            }
            catch (Exception e)
            {
                Log.Warning($"[Migration] 예전 저장 폴더를 찾지 못했다: {e.Message}");
                return null;
            }
        }

        private static void MoveDocuments()
        {
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrEmpty(documents))
            {
                return;
            }

            string legacy = Path.Combine(documents, AppIdentity.LegacyDocumentsFolderName);
            string target = Path.Combine(documents, AppIdentity.DocumentsFolderName);
            if (Directory.Exists(legacy) == false)
            {
                return;
            }

            try
            {
                if (Directory.Exists(target) == false)
                {
                    Directory.Move(legacy, target);
                    Log.Info($"[Migration] 문서 폴더를 옮겼다: {legacy} → {target}");
                    return;
                }
            }
            catch (Exception e)
            {
                Log.Warning($"[Migration] 문서 폴더를 통째로 옮기지 못해 파일별로 옮긴다: {e.Message}");
            }

            MoveContents(legacy, target, false);
        }

        //== 대상에 없는 파일만 옮긴다. 다 옮겨 비면 예전 폴더를 지운다
        private static void MoveContents(string from, string to, bool skipLogs)
        {
            if (string.IsNullOrEmpty(from) || Directory.Exists(from) == false)
            {
                return;
            }

            int moved = 0;
            int kept = 0;
            try
            {
                string root = Path.GetFullPath(from);
                foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                {
                    string relative = file.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    if (skipLogs && relative.StartsWith("Player", StringComparison.OrdinalIgnoreCase) && relative.EndsWith(".log", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    string destination = Path.Combine(to, relative);
                    if (File.Exists(destination))
                    {
                        kept++;
                        continue;
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(destination) ?? to);
                    File.Move(file, destination);
                    moved++;
                }

                DeleteIfEmpty(root);
            }
            catch (Exception e)
            {
                Log.Warning($"[Migration] {from} 을 옮기다 멈췄다({moved}개 옮김): {e.Message}");
                return;
            }

            if (moved > 0 || kept > 0)
            {
                Log.Info($"[Migration] {from} → {to}: {moved}개 옮김, 이미 있어 둔 것 {kept}개.");
            }
        }

        //== 빈 하위 폴더부터 지우고, 비었으면 자신도 지운다(로그 등이 남았으면 그대로 둠)
        private static void DeleteIfEmpty(string folder)
        {
            foreach (string child in Directory.GetDirectories(folder))
            {
                DeleteIfEmpty(child);
            }

            if (Directory.GetFileSystemEntries(folder).Length == 0)
            {
                Directory.Delete(folder);
            }
        }

        private static void MovePlayerPrefs()
        {
            string company = Application.companyName;
            int copied = RegistryValueCopier.CopyValues($@"Software\{company}\{AppIdentity.LegacyProductName}", $@"Software\{company}\{Application.productName}");
            if (copied > 0)
            {
                Log.Info($"[Migration] 예전 설정(PlayerPrefs) {copied}개를 옮겼다.");
            }
        }

        #endregion
    }
}
