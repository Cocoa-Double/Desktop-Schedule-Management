using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;

namespace DesktopSchedule.Core.Notification
{
    /// <summary>
    /// 메신저 창 신호(작업 표시줄 깜빡임·자체 알림 창)를 알림 목록에 넣을 알림으로 바꿉니다. Windows 알림으로도 온 것은 하나로 합칩니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 신호는 바로 알림으로 만들지 않고 HoldSeconds 동안 붙잡아 둡니다. 그사이(또는 앞뒤 DedupSeconds 안)에 같은 메신저의 Windows 알림이 오면 버립니다.
    /// 한 메시지에 깜빡임과 팝업이 함께 오거나 깜빡임이 여러 번 와도, 같은 메신저 신호가 MergeSeconds 안에 이어지면 알림 하나로 칩니다.
    /// </para>
    /// <para>
    /// 만든 알림의 Id 는 음수입니다(Windows 알림 저장소 Id 와 겹치지 않고, NotificationInbox.SyncRead 가 건드리지 않음).
    /// 내용은 알 수 없으므로 '새 메시지'라는 글만 넣습니다. 그 메신저 창을 앞으로 가져오면(사용자가 확인함) 컨트롤러가 그 메신저의 이 알림들을 읽음으로 바꿉니다.
    /// 무엇이 어느 창에서 왔는지는 저장하지 않습니다(사용 기록을 남기지 않는 원칙).
    /// </para>
    /// </remarks>
    public sealed class WindowSignalTracker
    {
        #region Constants

        public const double HoldSeconds = 3.0;
        public const double DedupSeconds = 10.0;
        public const double MergeSeconds = 6.0;

        /// <summary>창 신호로 만든 알림의 원본 앱 식별자 앞머리.</summary>
        public const string SourcePrefix = "window:";

        #endregion

        #region Nested Types

        private struct Pending
        {
            public NotificationApp App;
            public string ProcessName;
            public DateTime FirstAt;
            public DateTime LastAt;
        }

        #endregion

        #region Fields

        private readonly List<Pending> _pending = new List<Pending>();
        private readonly Dictionary<NotificationApp, DateTime> _lastToastAt = new Dictionary<NotificationApp, DateTime>();
        private readonly Dictionary<NotificationApp, DateTime> _lastSignalAt = new Dictionary<NotificationApp, DateTime>();
        private long _nextId = -1;

        #endregion

        #region Public API

        /// <summary>메신저 창 신호가 왔다.</summary>
        public void OnSignal(NotificationApp app, string processName, DateTime now)
        {
            //== 바로 앞 신호에 이어지면(같은 메시지의 깜빡임 반복·팝업) 붙잡은 것을 늘리거나, 이미 알림으로 만든 뒤면 무시
            if (_lastSignalAt.TryGetValue(app, out DateTime last) && (now - last).TotalSeconds < MergeSeconds)
            {
                _lastSignalAt[app] = now;
                for (int i = 0; i < _pending.Count; i++)
                {
                    if (_pending[i].App == app)
                    {
                        Pending pending = _pending[i];
                        pending.LastAt = now;
                        _pending[i] = pending;
                        break;
                    }
                }

                return;
            }

            _lastSignalAt[app] = now;
            _pending.Add(new Pending { App = app, ProcessName = processName, FirstAt = now, LastAt = now });
        }

        /// <summary>같은 메신저의 Windows 알림이 들어왔다(중복을 버리는 기준).</summary>
        public void OnToast(NotificationApp app, DateTime arrivedAt)
        {
            if (_lastToastAt.TryGetValue(app, out DateTime last) == false || arrivedAt > last)
            {
                _lastToastAt[app] = arrivedAt;
            }
        }

        /// <summary>
        /// 붙잡아 둔 지 HoldSeconds 가 지난 신호를 알림으로 만들어 results 에 더하고 개수를 돌려줍니다. 앞뒤 DedupSeconds 안에 Windows 알림이 온 것은 버립니다.
        /// </summary>
        public int Flush(DateTime now, List<NotificationItem> results)
        {
            int added = 0;
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                Pending pending = _pending[i];
                if ((now - pending.LastAt).TotalSeconds < HoldSeconds)
                {
                    continue;
                }

                _pending.RemoveAt(i);
                if (_lastToastAt.TryGetValue(pending.App, out DateTime toastAt) && Math.Abs((toastAt - pending.FirstAt).TotalSeconds) <= DedupSeconds)
                {
                    continue;
                }

                results.Add(new NotificationItem(_nextId--, SourcePrefix + pending.ProcessName, pending.App, string.Empty, Texts.Get("notification.signal.body"), pending.FirstAt));
                added++;
            }

            return added;
        }

        /// <summary>창 신호로 만든 알림인지.</summary>
        public static bool IsSignalItem(NotificationItem item)
        {
            return item != null && item.Id < 0;
        }

        #endregion
    }
}
