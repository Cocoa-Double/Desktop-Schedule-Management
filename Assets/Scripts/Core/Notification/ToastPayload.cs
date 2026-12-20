using System;
using System.Collections.Generic;
using System.Xml;

namespace DesktopSchedule.Core.Notification
{
    /// <summary>
    /// Windows 토스트 알림 XML 에서 제목과 본문을 꺼냅니다.
    /// </summary>
    /// <remarks>
    /// 토스트는 &lt;toast&gt;&lt;visual&gt;&lt;binding&gt;&lt;text&gt;제목&lt;/text&gt;&lt;text&gt;본문&lt;/text&gt;… 구조입니다.
    /// 첫 &lt;text&gt; 를 제목, 나머지 &lt;text&gt; 를 줄바꿈으로 이어 본문으로 봅니다. hint-style 이 붙은 부가 글(앱 이름 등)과 attribution 은 뺍니다.
    /// 제목·본문은 NotificationText.Clean 으로 다듬습니다(보이지 않는 서식 글자, 마크다운 기호, 긴 주소).
    /// 형식이 틀리면 false 를 돌려주고 예외를 던지지 않습니다. wpndatabase 같은 비공개 저장소에서 읽으므로 형식이 바뀌어도 앱이 멈추지 않게 합니다.
    /// </remarks>
    public static class ToastPayload
    {
        #region Constants

        //== FILETIME(1601-01-01 UTC 부터 100ns 단위)으로 받아들일 최소값. 이보다 작으면 시각이 아닌 값으로 본다
        private const long MinFileTime = 116444736000000000L;

        #endregion

        #region Public API

        public static bool TryParse(string xml, out string title, out string body)
        {
            title = string.Empty;
            body = string.Empty;
            if (string.IsNullOrWhiteSpace(xml))
            {
                return false;
            }

            XmlDocument document = new XmlDocument();
            try
            {
                document.XmlResolver = null;
                document.LoadXml(xml.Trim('\uFEFF', '\0', ' ', '\r', '\n', '\t'));
            }
            catch (XmlException)
            {
                return false;
            }

            XmlNodeList nodes = document.GetElementsByTagName("text");
            List<string> texts = new List<string>(nodes.Count);
            for (int i = 0; i < nodes.Count; i++)
            {
                XmlElement element = nodes[i] as XmlElement;
                if (element == null || IsSecondary(element))
                {
                    continue;
                }

                string text = element.InnerText.Trim();
                if (text.Length > 0)
                {
                    texts.Add(text);
                }
            }

            if (texts.Count == 0)
            {
                return false;
            }

            title = NotificationText.Clean(texts[0]).Replace('\n', ' ');
            body = texts.Count > 1 ? NotificationText.Clean(string.Join("\n", texts.GetRange(1, texts.Count - 1))) : string.Empty;
            return title.Length > 0 || body.Length > 0;
        }

        /// <summary>FILETIME(UTC)을 이 PC 시각으로. 값이 이상하면 fallback.</summary>
        public static DateTime FromFileTime(long fileTime, DateTime fallback)
        {
            if (fileTime < MinFileTime)
            {
                return fallback;
            }

            try
            {
                return DateTime.FromFileTimeUtc(fileTime).ToLocalTime();
            }
            catch (ArgumentOutOfRangeException)
            {
                return fallback;
            }
        }

        #endregion

        #region Private Helpers

        //== attribution(출처 표시)과 hint-style 이 붙은 작은 글은 본문이 아니다
        private static bool IsSecondary(XmlElement element)
        {
            string placement = element.GetAttribute("placement");
            if (string.Equals(placement, "attribution", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            XmlNode parent = element.ParentNode;
            while (parent != null)
            {
                if (string.Equals(parent.Name, "actions", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                parent = parent.ParentNode;
            }

            return false;
        }

        #endregion
    }
}
