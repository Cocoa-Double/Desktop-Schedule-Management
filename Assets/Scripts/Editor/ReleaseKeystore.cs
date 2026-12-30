using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DesktopSchedule.Editor
{
    /// <summary>
    /// 안드로이드 릴리즈 서명 키를 저장소 밖 파일(keystore.properties)에서 읽어 빌드하는 동안만 Player Settings 에 넣고, 끝나면 되돌립니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 저장소 맨 위(프로젝트 폴더)의 keystore.properties 를 봅니다. .gitignore 에 들어 있어 올라가지 않습니다(키 저장소 파일 *.keystore·*.jks 도).
    /// <code>
    /// storeFile=../keys/neko-release.keystore
    /// storePassword=...
    /// keyAlias=neko
    /// keyPassword=...
    /// </code>
    /// storeFile 은 프로젝트 폴더 기준 상대 경로나 절대 경로. 파일이 없거나 값이 빠졌으면 Player Settings 를 그대로 둡니다(Unity 디버그 키 또는 직접 넣은 키).
    /// </para>
    /// <para>
    /// 빌드 뒤 되돌리므로 ProjectSettings 에 키 경로가 남지 않습니다(비밀번호는 Unity 가 원래 저장하지 않음).
    /// 마지막 APK 가 릴리즈 키로 서명됐는지는 EditorPrefs(LastApkSignedKey)에 남겨 릴리즈 묶기(ReleasePackager)가 파일 이름(-debug)을 정할 때 씁니다.
    /// </para>
    /// </remarks>
    public sealed class ReleaseKeystore : IDisposable
    {
        #region Constants

        public const string PropertiesFile = "keystore.properties";
        public const string LastApkSignedKey = "NekoSchedule.Build.ApkSigned";

        #endregion

        #region Fields

        private readonly bool _useCustomKeystore;
        private readonly string _keystoreName;
        private readonly string _keystorePass;
        private readonly string _keyaliasName;
        private readonly string _keyaliasPass;
        private readonly bool _isApplied;

        #endregion

        #region Properties

        /// <summary>이 빌드가 릴리즈 키(사용자 지정 키 저장소)로 서명되는지.</summary>
        public bool IsSigned
        {
            get { return PlayerSettings.Android.useCustomKeystore; }
        }

        /// <summary>마지막으로 만든 APK 가 릴리즈 키로 서명됐는지(모르면 지금 Player Settings 값).</summary>
        public static bool WasLastApkSigned
        {
            get { return EditorPrefs.GetBool(LastApkSignedKey, PlayerSettings.Android.useCustomKeystore); }
        }

        #endregion

        #region Initialization

        private ReleaseKeystore()
        {
            _useCustomKeystore = PlayerSettings.Android.useCustomKeystore;
            _keystoreName = PlayerSettings.Android.keystoreName;
            _keystorePass = PlayerSettings.Android.keystorePass;
            _keyaliasName = PlayerSettings.Android.keyaliasName;
            _keyaliasPass = PlayerSettings.Android.keyaliasPass;
            _isApplied = TryApply();
        }

        #endregion

        #region Public API

        /// <summary>keystore.properties 가 있으면 넣습니다. using 으로 감싸 빌드가 끝나면 되돌립니다.</summary>
        public static ReleaseKeystore Apply()
        {
            return new ReleaseKeystore();
        }

        /// <summary>빌드가 끝난 APK 의 서명 여부를 남깁니다.</summary>
        public void RecordBuilt()
        {
            EditorPrefs.SetBool(LastApkSignedKey, IsSigned);
        }

        public void Dispose()
        {
            if (_isApplied == false)
            {
                return;
            }

            PlayerSettings.Android.useCustomKeystore = _useCustomKeystore;
            PlayerSettings.Android.keystoreName = _keystoreName;
            PlayerSettings.Android.keystorePass = _keystorePass;
            PlayerSettings.Android.keyaliasName = _keyaliasName;
            PlayerSettings.Android.keyaliasPass = _keyaliasPass;
        }

        #endregion

        #region Private Helpers

        private static bool TryApply()
        {
            string root = Directory.GetCurrentDirectory();
            string propertiesPath = Path.Combine(root, PropertiesFile);
            if (File.Exists(propertiesPath) == false)
            {
                if (PlayerSettings.Android.useCustomKeystore == false)
                {
                    Debug.Log($"[Mobile] {PropertiesFile} 이 없어 디버그 키로 서명한다(공개 배포용이면 docs/RELEASE.md 의 서명 키 만들기).");
                }

                return false;
            }

            Dictionary<string, string> values = Parse(File.ReadAllLines(propertiesPath));
            if (TryGet(values, "storeFile", out string storeFile) == false || TryGet(values, "storePassword", out string storePassword) == false
                || TryGet(values, "keyAlias", out string keyAlias) == false || TryGet(values, "keyPassword", out string keyPassword) == false)
            {
                Debug.LogWarning($"[Mobile] {PropertiesFile} 에 storeFile·storePassword·keyAlias·keyPassword 중 빠진 값이 있어 서명 키를 넣지 않았다.");
                return false;
            }

            string storePath = Path.GetFullPath(Path.IsPathRooted(storeFile) ? storeFile : Path.Combine(root, storeFile));
            if (File.Exists(storePath) == false)
            {
                Debug.LogWarning($"[Mobile] 서명 키 저장소({storePath})가 없어 서명 키를 넣지 않았다.");
                return false;
            }

            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = storePath;
            PlayerSettings.Android.keystorePass = storePassword;
            PlayerSettings.Android.keyaliasName = keyAlias;
            PlayerSettings.Android.keyaliasPass = keyPassword;
            Debug.Log($"[Mobile] {PropertiesFile} 의 릴리즈 키({keyAlias})로 서명한다.");
            return true;
        }

        private static Dictionary<string, string> Parse(string[] lines)
        {
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == '!')
                {
                    continue;
                }

                int separator = line.IndexOf('=');
                if (separator <= 0)
                {
                    continue;
                }

                values[line.Substring(0, separator).Trim()] = line.Substring(separator + 1).Trim();
            }

            return values;
        }

        private static bool TryGet(Dictionary<string, string> values, string key, out string value)
        {
            return values.TryGetValue(key, out value) && string.IsNullOrEmpty(value) == false;
        }

        #endregion
    }
}
