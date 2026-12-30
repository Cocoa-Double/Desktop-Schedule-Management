#if UNITY_ANDROID
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using DesktopSchedule.Core.Google;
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
    /// <item>.ics 보내기: 읽기 전용 파일 제공자(personal.cocoa.nekoschedule.IcsFileProvider, exported=false, grantUriPermissions=true).</item>
    /// <item>구글 로그인·설정 링크: 번들 ID 스킴(GoogleClientSetup.AppScheme)의 딥링크 intent-filter 는 늘 넣습니다(사용자가 넣은 클라이언트의 로그인 응답과 PC QR 설정 링크).
    /// Assets/Resources/google_mobile.json 이 있으면(개인·지인용 빌드) 그 클라이언트 ID 를 뒤집은 스킴도 넣습니다(DeepLinkAuthReceiver).</item>
    /// <item>앱 이름: 폰에 보일 이름을 AppName(Neko Schedule) 으로(launcher 의 strings.xml app_name). 제품 이름과 같지만 직접 맞춰 둡니다.</item>
    /// <item>백업 끄기: application 에 allowBackup=false 와 dataExtractionRules(모든 영역 제외). 로그인 토큰·동기화 비밀번호 파일이 백업·기기 옮기기로 나가지 않게 합니다.</item>
    /// <item>홈 위젯: personal.cocoa.nekoschedule.NekoWidget receiver 와 그 레이아웃·크기 정보·배경·이름 리소스(res 에 파일로 씀). 자바는 R 대신 이름으로 찾습니다.</item>
    /// </list>
    /// <para>그레이들 프로젝트는 빌드마다 새로 만들어지지만, 같은 항목이 이미 있으면 다시 넣지 않습니다.</para>
    /// </remarks>
    public sealed class AndroidManifestPatcher : IPostGenerateGradleAndroidProject
    {
        #region Constants

        private const string AndroidNs = "http://schemas.android.com/apk/res/android";

        //== 안드로이드 12+ 의 클라우드 백업·기기 간 옮기기에서 앱 데이터를 모두 뺀다(allowBackup=false 는 기기 간 옮기기를 막지 못함)
        private const string BackupRulesFile = "neko_data_extraction_rules";
        private const string BackupRulesResource = "@xml/" + BackupRulesFile;
        private const string BackupRulesXml =
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
            "<data-extraction-rules>\n" +
            "  <cloud-backup>\n    <exclude domain=\"root\"/>\n    <exclude domain=\"file\"/>\n    <exclude domain=\"database\"/>\n    <exclude domain=\"sharedpref\"/>\n    <exclude domain=\"external\"/>\n  </cloud-backup>\n" +
            "  <device-transfer>\n    <exclude domain=\"root\"/>\n    <exclude domain=\"file\"/>\n    <exclude domain=\"database\"/>\n    <exclude domain=\"sharedpref\"/>\n    <exclude domain=\"external\"/>\n  </device-transfer>\n" +
            "</data-extraction-rules>\n";
        private const string ProviderName = "personal.cocoa.nekoschedule.IcsFileProvider";
        private const string WidgetName = "personal.cocoa.nekoschedule.NekoWidget";
        private const int WidgetItemCount = 6;
        private const string AppName = "Neko Schedule";
        private const string AuthoritySuffix = ".icsfiles";
        private const string GoogleClientPath = "Assets/Resources/google_mobile.json";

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
            SetAppName(Path.Combine(path, "..", "launcher", "src", "main", "res", "values", "strings.xml"));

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

            //== 백업 끄기: 데이터 폴더(로그인 토큰·동기화 비밀번호 파일 포함)가 구글 자동 백업·adb 백업·기기 간 옮기기로 나가지 않게
            if (application.GetAttribute("allowBackup", AndroidNs) != "false")
            {
                SetAndroid(application, "allowBackup", "false");
                isChanged = true;
            }

            if (application.GetAttribute("dataExtractionRules", AndroidNs) != BackupRulesResource)
            {
                SetAndroid(application, "dataExtractionRules", BackupRulesResource);
                isChanged = true;
            }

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

            //== 구글 로그인·설정 링크 딥링크: 번들 ID 스킴은 늘, 빌드에 넣은 클라이언트가 있으면 그 뒤집은 스킴도
            isChanged |= AddSchemeFilter(document, activity, ns, GoogleClientSetup.AppScheme);
            string scheme = ReadGoogleScheme();
            if (scheme != null)
            {
                isChanged |= AddSchemeFilter(document, activity, ns, scheme);
            }

            //== 홈 위젯
            if (application.SelectSingleNode($"receiver[@android:name='{WidgetName}']", ns) == null)
            {
                XmlElement receiver = document.CreateElement("receiver");
                SetAndroid(receiver, "name", WidgetName);
                SetAndroid(receiver, "exported", "false");
                SetAndroid(receiver, "label", "@string/neko_widget_label");
                XmlElement filter = document.CreateElement("intent-filter");
                filter.AppendChild(CreateNamed(document, "action", "android.appwidget.action.APPWIDGET_UPDATE"));
                receiver.AppendChild(filter);
                XmlElement meta = CreateNamed(document, "meta-data", "android.appwidget.provider");
                SetAndroid(meta, "resource", "@xml/neko_widget_info");
                receiver.AppendChild(meta);
                application.AppendChild(receiver);
                isChanged = true;
            }

            string res = Path.Combine(Path.GetDirectoryName(manifestPath) ?? string.Empty, "res");
            WriteWidgetResources(res);
            Write(res, "xml", BackupRulesFile + ".xml", BackupRulesXml);

            if (isChanged)
            {
                //== BOM 없이 쓴다(XmlDocument.Save 는 BOM 을 붙임)
                XmlWriterSettings settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true };
                using (XmlWriter writer = XmlWriter.Create(manifestPath, settings))
                {
                    document.Save(writer);
                }
                Debug.Log($"[Android] 매니페스트에 .ics 공유·구글 로그인·홈 위젯 항목을 넣었다: {manifestPath}");
            }

            return true;
        }

        private static void SetAppName(string stringsPath)
        {
            if (File.Exists(stringsPath) == false)
            {
                Debug.LogWarning($"[Android] {stringsPath} 가 없어 앱 이름을 바꾸지 못했다(폰에는 제품 이름이 보임).");
                return;
            }

            string text = File.ReadAllText(stringsPath);
            string replaced = Regex.Replace(text, "<string name=\"app_name\">[^<]*</string>", "<string name=\"app_name\">" + AppName + "</string>");
            if (replaced != text)
            {
                File.WriteAllText(stringsPath, replaced, new UTF8Encoding(false));
            }
        }

        //== 위젯 리소스. 색은 모바일 테마(MobileTheme)와 같은 하늘색 계열
        private static void WriteWidgetResources(string res)
        {
            StringBuilder items = new StringBuilder();
            for (int i = 0; i < WidgetItemCount; i++)
            {
                items.Append("  <TextView android:id=\"@+id/neko_widget_item").Append(i).Append("\" android:layout_width=\"match_parent\" android:layout_height=\"wrap_content\" android:layout_marginTop=\"4dp\" android:textColor=\"#1F3A5F\" android:textSize=\"13sp\" android:maxLines=\"1\" android:ellipsize=\"end\" android:visibility=\"gone\"/>\n");
            }

            Write(res, "layout", "neko_widget.xml",
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
                "<LinearLayout xmlns:android=\"" + AndroidNs + "\" android:id=\"@+id/neko_widget_root\" android:layout_width=\"match_parent\" android:layout_height=\"match_parent\" android:orientation=\"vertical\" android:padding=\"12dp\" android:background=\"@drawable/neko_widget_bg\">\n" +
                "  <TextView android:id=\"@+id/neko_widget_header\" android:layout_width=\"match_parent\" android:layout_height=\"wrap_content\" android:textColor=\"#2B76C0\" android:textSize=\"14sp\" android:textStyle=\"bold\" android:maxLines=\"1\" android:ellipsize=\"end\"/>\n" +
                items +
                "</LinearLayout>\n");
            Write(res, "drawable", "neko_widget_bg.xml",
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
                "<shape xmlns:android=\"" + AndroidNs + "\" android:shape=\"rectangle\">\n" +
                "  <solid android:color=\"#F4FAFF\"/>\n  <corners android:radius=\"16dp\"/>\n  <stroke android:width=\"1dp\" android:color=\"#B9DDF5\"/>\n" +
                "</shape>\n");
            Write(res, "xml", "neko_widget_info.xml",
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n" +
                "<appwidget-provider xmlns:android=\"" + AndroidNs + "\" android:minWidth=\"180dp\" android:minHeight=\"110dp\" android:targetCellWidth=\"3\" android:targetCellHeight=\"2\" android:updatePeriodMillis=\"1800000\" android:initialLayout=\"@layout/neko_widget\" android:resizeMode=\"horizontal|vertical\" android:widgetCategory=\"home_screen\"/>\n");
            Write(res, "values", "neko_widget_strings.xml",
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<resources>\n  <string name=\"neko_widget_label\">" + AppName + "</string>\n</resources>\n");
        }

        private static void Write(string res, string folder, string fileName, string content)
        {
            string directory = Path.Combine(res, folder);
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, fileName), content, new UTF8Encoding(false));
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

        private static bool AddSchemeFilter(XmlDocument document, XmlElement activity, XmlNamespaceManager ns, string scheme)
        {
            if (activity.SelectSingleNode($"intent-filter/data[@android:scheme='{scheme}']", ns) != null)
            {
                return false;
            }

            XmlElement filter = document.CreateElement("intent-filter");
            filter.AppendChild(CreateNamed(document, "action", "android.intent.action.VIEW"));
            filter.AppendChild(CreateNamed(document, "category", "android.intent.category.DEFAULT"));
            filter.AppendChild(CreateNamed(document, "category", "android.intent.category.BROWSABLE"));
            XmlElement data = document.CreateElement("data");
            SetAndroid(data, "scheme", scheme);
            filter.AppendChild(data);
            activity.AppendChild(filter);
            return true;
        }

        //== 빌드에 넣은 클라이언트(개인·지인용 빌드)의 뒤집은 스킴. 없으면 null(공개 릴리즈는 없는 게 정상)
        private static string ReadGoogleScheme()
        {
            if (File.Exists(GoogleClientPath) == false)
            {
                return null;
            }

            try
            {
                GoogleClientFile file = JsonUtility.FromJson<GoogleClientFile>(File.ReadAllText(GoogleClientPath));
                string scheme = GoogleClientSetup.ReversedClientScheme(file != null && file.client_id != null ? file.client_id.Trim() : null);
                if (scheme == null)
                {
                    Debug.LogWarning($"[Android] {GoogleClientPath} 의 client_id 형식이 달라 그 스킴을 넣지 않았다.");
                }

                return scheme;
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
