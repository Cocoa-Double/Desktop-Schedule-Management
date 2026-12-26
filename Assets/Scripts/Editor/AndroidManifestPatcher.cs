#if UNITY_ANDROID
using System;
using System.IO;
using System.Xml;
using UnityEditor.Android;
using UnityEngine;

namespace DesktopSchedule.Editor
{
    /// <summary>
    /// 안드로이드 빌드 때 만들어진 그레이들 프로젝트의 매니페스트에 휴대폰 앱에 필요한 항목을 넣습니다. 그래서 사용자 지정 매니페스트를 두지 않아도 됩니다.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>.ics 받기: 시작 액티비티에 VIEW·SEND(text/calendar 등) intent-filter. 카톡·메일·파일 앱의 '열기'·'공유'로 이 앱을 고를 수 있게 합니다.</item>
    /// <item>.ics 보내기: 읽기 전용 파일 제공자(com.cocoa.desktopschedule.IcsFileProvider, exported=false, grantUriPermissions=true).</item>
    /// <item>구글 로그인: Assets/Resources/google_mobile.json 이 있으면 그 클라이언트 ID 를 뒤집은 스킴의 딥링크 intent-filter(DeepLinkAuthReceiver).</item>
    /// </list>
    /// <para>그레이들 프로젝트는 빌드마다 새로 만들어지지만, 같은 항목이 이미 있으면 다시 넣지 않습니다.</para>
    /// </remarks>
    public sealed class AndroidManifestPatcher : IPostGenerateGradleAndroidProject
    {
        #region Constants

        private const string AndroidNs = "http://schemas.android.com/apk/res/android";
        private const string ProviderName = "com.cocoa.desktopschedule.IcsFileProvider";
        private const string AuthoritySuffix = ".icsfiles";
        private const string GoogleClientPath = "Assets/Resources/google_mobile.json";
        private const string GoogleSuffix = ".apps.googleusercontent.com";

        private static readonly string[] CalendarMimeTypes = { "text/calendar", "text/x-vcalendar", "application/ics" };

        #endregion

        #region Nested Types

        [Serializable]
        private sealed class GoogleClientFile
        {
            public string client_id;
        }

        #endregion

        #region Properties

        public int callbackOrder
        {
            get { return 100; }
        }

        #endregion

        #region Public API

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            //== 시작 액티비티는 unityLibrary 매니페스트에 있다(버전에 따라 launcher 쪽일 수도 있어 둘 다 본다)
            string[] candidates =
            {
                Path.Combine(path, "src", "main", "AndroidManifest.xml"),
                Path.Combine(path, "..", "launcher", "src", "main", "AndroidManifest.xml")
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i]) && TryPatch(candidates[i]))
                {
                    return;
                }
            }

            Debug.LogError("[Android] 시작 액티비티를 찾지 못해 매니페스트에 .ics 공유·구글 로그인 항목을 넣지 못했다.");
        }

        #endregion

        #region Private Helpers

        private static bool TryPatch(string manifestPath)
        {
            XmlDocument document = new XmlDocument();
            document.Load(manifestPath);
            XmlNamespaceManager ns = new XmlNamespaceManager(document.NameTable);
            ns.AddNamespace("android", AndroidNs);

            XmlElement activity = FindLauncherActivity(document, ns);
            if (activity == null)
            {
                return false;
            }

            XmlElement application = (XmlElement)activity.ParentNode;
            bool isChanged = false;

            //== .ics 열기(VIEW)와 공유받기(SEND)
            if (HasCalendarFilter(activity, ns) == false)
            {
                activity.AppendChild(CreateCalendarFilter(document, "android.intent.action.VIEW"));
                activity.AppendChild(CreateCalendarFilter(document, "android.intent.action.SEND"));
                isChanged = true;
            }

            //== 보낼 파일 제공자
            if (application.SelectSingleNode($"provider[@android:name='{ProviderName}']", ns) == null)
            {
                XmlElement provider = document.CreateElement("provider");
                SetAndroid(provider, "name", ProviderName);
                SetAndroid(provider, "authorities", "${applicationId}" + AuthoritySuffix);
                SetAndroid(provider, "exported", "false");
                SetAndroid(provider, "grantUriPermissions", "true");
                application.AppendChild(provider);
                isChanged = true;
            }

            //== 구글 로그인 딥링크
            string scheme = ReadGoogleScheme();
            if (scheme != null && activity.SelectSingleNode($"intent-filter/data[@android:scheme='{scheme}']", ns) == null)
            {
                XmlElement filter = document.CreateElement("intent-filter");
                filter.AppendChild(CreateNamed(document, "action", "android.intent.action.VIEW"));
                filter.AppendChild(CreateNamed(document, "category", "android.intent.category.DEFAULT"));
                filter.AppendChild(CreateNamed(document, "category", "android.intent.category.BROWSABLE"));
                XmlElement data = document.CreateElement("data");
                SetAndroid(data, "scheme", scheme);
                filter.AppendChild(data);
                activity.AppendChild(filter);
                isChanged = true;
            }
            else if (scheme == null)
            {
                Debug.LogWarning($"[Android] {GoogleClientPath} 이 없거나 client_id 형식이 달라 구글 로그인 딥링크를 넣지 않았다. 휴대폰에서 구글 로그인을 할 수 없다.");
            }

            if (isChanged)
            {
                document.Save(manifestPath);
                Debug.Log($"[Android] 매니페스트에 .ics 공유·구글 로그인 항목을 넣었다: {manifestPath}");
            }

            return true;
        }

        private static XmlElement FindLauncherActivity(XmlDocument document, XmlNamespaceManager ns)
        {
            XmlNodeList activities = document.SelectNodes("/manifest/application/activity", ns);
            if (activities == null)
            {
                return null;
            }

            foreach (XmlNode node in activities)
            {
                if (node.SelectSingleNode("intent-filter/category[@android:name='android.intent.category.LAUNCHER']", ns) != null)
                {
                    return (XmlElement)node;
                }
            }

            return null;
        }

        private static bool HasCalendarFilter(XmlElement activity, XmlNamespaceManager ns)
        {
            return activity.SelectSingleNode($"intent-filter/data[@android:mimeType='{CalendarMimeTypes[0]}']", ns) != null;
        }

        private static XmlElement CreateCalendarFilter(XmlDocument document, string action)
        {
            XmlElement filter = document.CreateElement("intent-filter");
            filter.AppendChild(CreateNamed(document, "action", action));
            filter.AppendChild(CreateNamed(document, "category", "android.intent.category.DEFAULT"));
            for (int i = 0; i < CalendarMimeTypes.Length; i++)
            {
                XmlElement data = document.CreateElement("data");
                SetAndroid(data, "mimeType", CalendarMimeTypes[i]);
                filter.AppendChild(data);
            }

            return filter;
        }

        private static XmlElement CreateNamed(XmlDocument document, string tag, string name)
        {
            XmlElement element = document.CreateElement(tag);
            SetAndroid(element, "name", name);
            return element;
        }

        //== 접두사를 붙여 만들어야 저장할 때 android: 로 나온다
        private static void SetAndroid(XmlElement element, string attribute, string value)
        {
            XmlAttribute node = element.OwnerDocument.CreateAttribute("android", attribute, AndroidNs);
            node.Value = value;
            element.SetAttributeNode(node);
        }

        //== "1234-abc.apps.googleusercontent.com" → "com.googleusercontent.apps.1234-abc" (DeepLinkAuthReceiver.SchemeFor 와 같음)
        private static string ReadGoogleScheme()
        {
            if (File.Exists(GoogleClientPath) == false)
            {
                return null;
            }

            try
            {
                GoogleClientFile file = JsonUtility.FromJson<GoogleClientFile>(File.ReadAllText(GoogleClientPath));
                string clientId = file != null ? file.client_id : null;
                if (string.IsNullOrEmpty(clientId) || clientId.EndsWith(GoogleSuffix, StringComparison.Ordinal) == false)
                {
                    return null;
                }

                return "com.googleusercontent.apps." + clientId.Substring(0, clientId.Length - GoogleSuffix.Length);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Android] {GoogleClientPath} 을 읽지 못했다: {e.Message}");
                return null;
            }
        }

        #endregion
    }
}
#endif
