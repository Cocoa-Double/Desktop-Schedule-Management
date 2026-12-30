using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace DesktopSchedule.Editor
{
    /// <summary>
    /// 릴리즈 묶기(Tools > Neko Schedule > 릴리즈 묶기): 만들어 둔 PC 빌드를 GitHub 릴리즈에 올릴 zip 으로 묶습니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Builds/Windows 를 Builds/Release/NekoSchedule-v{버전}-win64.zip 으로 묶습니다. zip 안은 "Neko Schedule/" 폴더 하나라 풀면 폴더가 생깁니다.
    /// 배포하면 안 되는 폴더(*_BurstDebugInformation_DoNotShip, *_BackUpThisFolder_ButDontShipItWithYourGame)와 .pdb 는 뺍니다.
    /// 저장소 루트의 LICENSE, THIRD_PARTY_NOTICES.md(글꼴 OFL 전문 포함, 글꼴을 함께 배포하므로 꼭 넣어야 함), README.md 를 함께 넣습니다.
    /// 안드로이드 APK 가 있으면 NekoSchedule-v{버전}-android.apk 로 옆에 복사합니다(마지막 빌드가 디버그 키 서명이면 이름에 -debug, ReleaseKeystore).
    /// Assets/Resources/google_mobile.json(작성자 구글 클라이언트)이 있으면 그 APK 를 공개 릴리즈에 넣을지 묻습니다(공개 APK 에는 넣지 않음).
    /// 끝으로 SHA256SUMS.txt 를 씁니다(받은 사람이 파일이 바뀌지 않았는지 확인).
    /// </para>
    /// <para>
    /// 버전은 Player Settings 의 Version(bundleVersion)입니다. 빌드는 하지 않으니 먼저 'PC·안드로이드 모두 빌드'를 돌립니다. 빌드가 오래됐으면 묻습니다.
    /// 순서 전체는 docs/RELEASE.md.
    /// </para>
    /// </remarks>
    public static class ReleasePackager
    {
        #region Constants

        private const string WindowsFolder = "Builds/Windows";
        private const string AndroidPath = "Builds/Android/DesktopSchedule.apk";
        private const string ReleaseFolder = "Builds/Release";
        private const string BuiltInClientPath = "Assets/Resources/google_mobile.json";
        private const string ZipRoot = "Neko Schedule/";

        //== 이보다 오래된 빌드면 묶기 전에 묻는다
        private const double StaleHours = 6.0;

        private static readonly string[] IncludedDocs = { "LICENSE", "THIRD_PARTY_NOTICES.md", "README.md" };
        private static readonly string[] ExcludedFolderMarks = { "_DoNotShip", "_ButDontShipItWithYourGame" };

        #endregion

        #region Menu

        [MenuItem("Tools/Neko Schedule/릴리즈 묶기 (zip)", false, 20)]
        private static void Package()
        {
            string version = PlayerSettings.bundleVersion.Trim();
            if (System.Text.RegularExpressions.Regex.IsMatch(version, @"^\d+\.\d+\.\d+$") == false)
            {
                EditorUtility.DisplayDialog("릴리즈 묶기", $"Player Settings 의 Version 이 '{version}' 입니다. 1.0.0 처럼 세 자리로 맞춘 뒤 다시 빌드해 주세요(Edit > Project Settings > Player).", "확인");
                return;
            }

            string exe = WindowsFolder + "/" + PlayerSettings.productName + ".exe";
            if (File.Exists(exe) == false)
            {
                EditorUtility.DisplayDialog("릴리즈 묶기", $"PC 빌드가 없습니다({exe}).\n먼저 Tools > Neko Schedule > PC·안드로이드 모두 빌드 를 돌려 주세요.", "확인");
                return;
            }

            DateTime built = File.GetLastWriteTime(exe);
            if ((DateTime.Now - built).TotalHours > StaleHours
                && EditorUtility.DisplayDialog("릴리즈 묶기", $"PC 빌드가 {built:MM-dd HH:mm} 에 만들어졌습니다. 그 뒤에 고친 내용은 들어가지 않습니다.\n그래도 묶을까요?", "묶기", "취소") == false)
            {
                return;
            }

            List<string> missing = new List<string>();
            for (int i = 0; i < IncludedDocs.Length; i++)
            {
                if (File.Exists(IncludedDocs[i]) == false)
                {
                    missing.Add(IncludedDocs[i]);
                }
            }

            if (missing.Count > 0)
            {
                EditorUtility.DisplayDialog("릴리즈 묶기", "저장소 루트에 다음 파일이 없습니다: " + string.Join(", ", missing) + "\n(글꼴 라이선스 때문에 THIRD_PARTY_NOTICES.md 는 꼭 함께 배포해야 합니다.)", "확인");
                return;
            }

            try
            {
                Directory.CreateDirectory(ReleaseFolder);
                List<string> outputs = new List<string>();
                string zipPath = $"{ReleaseFolder}/NekoSchedule-v{version}-win64.zip";
                int count = WriteZip(zipPath);
                outputs.Add(zipPath);

                bool isApkIncluded = File.Exists(AndroidPath);
                if (isApkIncluded && File.Exists(BuiltInClientPath))
                {
                    isApkIncluded = EditorUtility.DisplayDialog("릴리즈 묶기", $"{BuiltInClientPath}(내 구글 클라이언트)가 있습니다. 이 상태로 만든 APK 는 받은 사람도 내 구글 프로젝트로 로그인하게 됩니다(테스트 사용자 100명 제한).\n공개 릴리즈면 이 파일을 빼고 안드로이드를 다시 빌드해 주세요(docs/RELEASE.md).", "APK 빼고 묶기", "그래도 넣기") == false;
                }

                if (isApkIncluded)
                {
                    string suffix = ReleaseKeystore.WasLastApkSigned ? string.Empty : "-debug";
                    string apkPath = $"{ReleaseFolder}/NekoSchedule-v{version}-android{suffix}.apk";
                    File.Copy(AndroidPath, apkPath, true);
                    outputs.Add(apkPath);
                }

                WriteChecksums(outputs);
                Debug.Log($"[Release] v{version} 묶기 끝: {string.Join(", ", outputs)} (zip 안 파일 {count}개)");
                if (EditorUtility.DisplayDialog("릴리즈 묶기", $"v{version} 을 묶었습니다.\n\n{string.Join("\n", outputs)}\n{ReleaseFolder}/SHA256SUMS.txt\n\n다음 순서는 docs/RELEASE.md 를 봐 주세요.", "폴더 열기", "닫기"))
                {
                    EditorUtility.RevealInFinder(zipPath);
                }
            }
            catch (Exception exception)
            {
                Debug.LogError("[Release] 묶기 실패: " + exception);
                EditorUtility.DisplayDialog("릴리즈 묶기", "묶지 못했습니다. 콘솔을 확인해 주세요.\n" + exception.Message, "확인");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        #endregion

        #region Private Helpers

        //== 빌드 폴더(빼는 폴더 제외)와 문서를 "Neko Schedule/" 아래에 넣는다. 넣은 파일 수
        private static int WriteZip(string zipPath)
        {
            if (File.Exists(zipPath))
            {
                File.Delete(zipPath);
            }

            string root = Path.GetFullPath(WindowsFolder);
            string[] files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
            int count = 0;
            using (FileStream stream = new FileStream(zipPath, FileMode.CreateNew))
            using (ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Create))
            {
                for (int i = 0; i < files.Length; i++)
                {
                    string relative = files[i].Substring(root.Length).TrimStart('\\', '/').Replace('\\', '/');
                    if (IsExcluded(relative))
                    {
                        continue;
                    }

                    EditorUtility.DisplayProgressBar("릴리즈 묶기", relative, (float)i / files.Length);
                    Add(archive, files[i], ZipRoot + relative);
                    count++;
                }

                for (int i = 0; i < IncludedDocs.Length; i++)
                {
                    Add(archive, IncludedDocs[i], ZipRoot + IncludedDocs[i]);
                    count++;
                }
            }

            return count;
        }

        private static bool IsExcluded(string relative)
        {
            if (relative.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            int slash = relative.IndexOf('/');
            string top = slash < 0 ? relative : relative.Substring(0, slash);
            for (int i = 0; i < ExcludedFolderMarks.Length; i++)
            {
                if (top.IndexOf(ExcludedFolderMarks[i], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static void Add(ZipArchive archive, string path, string entryName)
        {
            ZipArchiveEntry entry = archive.CreateEntry(entryName, System.IO.Compression.CompressionLevel.Optimal);
            entry.LastWriteTime = File.GetLastWriteTime(path);
            using (Stream target = entry.Open())
            using (FileStream source = File.OpenRead(path))
            {
                source.CopyTo(target);
            }
        }

        //== sha256sum 형식(해시 두 칸 띄고 파일 이름)
        private static void WriteChecksums(List<string> paths)
        {
            StringBuilder builder = new StringBuilder();
            using (SHA256 sha = SHA256.Create())
            {
                for (int i = 0; i < paths.Count; i++)
                {
                    using (FileStream stream = File.OpenRead(paths[i]))
                    {
                        byte[] hash = sha.ComputeHash(stream);
                        builder.Append(BitConverter.ToString(hash).Replace("-", string.Empty).ToLowerInvariant()).Append("  ").Append(Path.GetFileName(paths[i])).Append('\n');
                    }
                }
            }

            File.WriteAllText(ReleaseFolder + "/SHA256SUMS.txt", builder.ToString(), new UTF8Encoding(false));
        }

        #endregion
    }
}
