using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Notification;
using DesktopSchedule.Platform.Windows;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 메신저마다 이 PC 에 설치된 앱의 아이콘을 받아 텍스처로 들고 있습니다. 머리 위 동그라미·알림 탭·설정 줄이 같이 씁니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 알림의 앱 식별자(AUMID)나 켜져 있는 실행 파일 경로를 받으면(Offer) 다음 Tick 에서 하나씩 아이콘을 읽습니다(한 프레임에 하나, 셸 호출이 수 ms 걸림).
    /// 같은 출처는 한 번만 시도하고, 못 받으면 다른 출처를 기다립니다. 끝내 없으면 null 이라 그리는 쪽이 글자 배지를 씁니다.
    /// </para>
    /// <para>
    /// 기타·미분류는 여러 앱이 섞이므로 아이콘을 두지 않습니다. 텍스처는 메모리에만 두고 파일로 남기지 않습니다(저장소에 로고 파일을 넣지 않는 방식).
    /// </para>
    /// </remarks>
    public sealed class AppIconCache : IDisposable
    {
        #region Constants

        //== 받아 올 아이콘 크기(픽셀). 머리 위 동그라미(최대 UI 2배)에 충분하게
        private const int IconSize = 96;

        //== 메신저 창 신호로 만든 알림의 출처 앞머리(WindowSignalTracker.SourcePrefix 와 같음)
        private const string WindowSourcePrefix = "window:";

        #endregion

        #region Fields

        private readonly Dictionary<NotificationApp, Texture2D> _icons = new Dictionary<NotificationApp, Texture2D>();
        private readonly HashSet<string> _tried = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Queue<KeyValuePair<NotificationApp, string>> _pending = new Queue<KeyValuePair<NotificationApp, string>>();

        #endregion

        #region Events

        /// <summary>새 아이콘을 받았을 때(다시 그리기용).</summary>
        public event Action<NotificationApp> IconLoaded;

        #endregion

        #region Public API

        /// <summary>그 앱의 아이콘. 아직 없거나 받을 수 없으면 null.</summary>
        public Texture2D Get(NotificationApp app)
        {
            return _icons.TryGetValue(app, out Texture2D icon) ? icon : null;
        }

        public bool Has(NotificationApp app)
        {
            return _icons.ContainsKey(app);
        }

        /// <summary>알림의 앱 식별자를 아이콘 출처로 넣습니다. 창 신호 알림("window:KakaoTalk.exe")은 출처가 아니라 건너뜁니다.</summary>
        public void OfferAppId(NotificationApp app, string appId)
        {
            if (string.IsNullOrWhiteSpace(appId) || appId.StartsWith(WindowSourcePrefix, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            Enqueue(app, "id:" + appId);
        }

        /// <summary>켜져 있는 실행 파일 경로를 아이콘 출처로 넣습니다.</summary>
        public void OfferFile(NotificationApp app, string path)
        {
            if (string.IsNullOrWhiteSpace(path) == false)
            {
                Enqueue(app, "file:" + path);
            }
        }

        /// <summary>기다리는 출처 하나를 읽습니다. 매 프레임 부릅니다.</summary>
        public void Tick()
        {
            while (_pending.Count > 0)
            {
                KeyValuePair<NotificationApp, string> next = _pending.Dequeue();
                if (_icons.ContainsKey(next.Key))
                {
                    continue;
                }

                string source = next.Value;
                bool isFile = source.StartsWith("file:", StringComparison.Ordinal);
                string value = source.Substring(isFile ? 5 : 3);
                bool isLoaded = isFile
                    ? WindowsAppIcons.TryLoadForFile(value, IconSize, out byte[] rgba, out int width, out int height)
                    : WindowsAppIcons.TryLoadForAppId(value, IconSize, out rgba, out width, out height);
                if (isLoaded && rgba != null && rgba.Length == width * height * 4)
                {
                    Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                    {
                        hideFlags = HideFlags.HideAndDontSave,
                        wrapMode = TextureWrapMode.Clamp,
                        filterMode = FilterMode.Bilinear
                    };
                    texture.LoadRawTextureData(rgba);
                    texture.Apply(false, true);
                    _icons[next.Key] = texture;
                    IconLoaded?.Invoke(next.Key);
                }

                //== 한 프레임에 하나만(셸 호출이 느릴 수 있음)
                return;
            }
        }

        public void Dispose()
        {
            foreach (Texture2D icon in _icons.Values)
            {
                if (icon != null)
                {
                    UnityEngine.Object.Destroy(icon);
                }
            }

            _icons.Clear();
            _pending.Clear();
        }

        #endregion

        #region Private Helpers

        private void Enqueue(NotificationApp app, string source)
        {
            if (WindowsAppIcons.IsAvailable == false || NotificationApps.IsMessenger(app) == false || _icons.ContainsKey(app) || _tried.Add(source) == false)
            {
                return;
            }

            _pending.Enqueue(new KeyValuePair<NotificationApp, string>(app, source));
        }

        #endregion
    }
}
