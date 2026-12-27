using System;
using System.Collections.Generic;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
using Unity.Notifications;
#endif

namespace DesktopSchedule.Mobile
{
    /// <summary>
    /// 일정·할 일 알람을 OS 로컬 알림으로 미리 예약합니다(Unity Mobile Notifications). 앱이 꺼져 있어도 폰이 직접 울립니다. 푸시 서버는 없습니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 다시 예약할 때마다 예약해 둔 것을 모두 지우고 앞으로 14일 안의 알람을 이른 순으로 최대 60개 예약합니다(iOS 는 앱당 64개 한도, AlarmSchedule).
    /// 그래서 앱을 열 때·내용이 바뀔 때(동기화 포함)·앱을 내릴 때 다시 예약해 먼 알람을 채웁니다. 오래 앱을 열지 않으면 14일 뒤 알람은 울리지 않을 수 있습니다.
    /// </para>
    /// <para>
    /// 처음 예약할 때 알림 권한을 묻습니다(안드로이드 13+·iOS). 거절하면 예약은 해도 보이지 않습니다. 에디터에서는 예약하지 않고 개수만 기록합니다.
    /// 알림 글에는 일정 제목과 시각만 넣습니다.
    /// </para>
    /// </remarks>
    public sealed class MobileAlarmNotifier
    {
        #region Constants

        public const int MaxScheduled = 60;
        public static readonly TimeSpan Horizon = TimeSpan.FromDays(14);

        private const string ChannelId = "alarms";

        #endregion

        #region Fields

        private readonly List<ScheduleEntry> _sources = new List<ScheduleEntry>();
        private readonly List<AlarmInstance> _alarms = new List<AlarmInstance>();
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        private bool _isInitialized;
#endif

        #endregion

        #region Public API

        /// <summary>예약을 모두 새로 합니다. 예약한 수.</summary>
        /// <param name="isEnabled">false 면 예약을 모두 지우고 아무것도 예약하지 않습니다(설정의 '알람 받기').</param>
        /// <param name="includeTodos">할 일 기한도 알릴지(설정의 '할 일 기한 알림').</param>
        public int Reschedule(IReadOnlyList<ScheduleEntry> schedules, IReadOnlyList<TodoEntry> todos, DateTime now, bool isEnabled, bool includeTodos)
        {
            _sources.Clear();
            _alarms.Clear();
            if (isEnabled)
            {
                if (schedules != null)
                {
                    _sources.AddRange(schedules);
                }

                if (includeTodos)
                {
                    TodoAlarms.Collect(todos, _sources);
                }

                AlarmSchedule.Collect(_sources, now, now + Horizon, MaxScheduled, _alarms);
            }

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            EnsureInitialized();
            NotificationCenter.CancelAllScheduledNotifications();
            for (int i = 0; i < _alarms.Count; i++)
            {
                AlarmInstance alarm = _alarms[i];
                Notification notification = new Notification
                {
                    Title = TitleOf(alarm.Entry),
                    Text = BodyOf(alarm),
                    ShowInForeground = true
                };
                NotificationCenter.ScheduleNotification(notification, new NotificationDateTimeSchedule(alarm.AlarmAt));
            }
#endif
            Log.Info($"[Mobile] 알림 {_alarms.Count}개를 예약했다.");
            return _alarms.Count;
        }

        #endregion

        #region Private Helpers

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        private void EnsureInitialized()
        {
            if (_isInitialized)
            {
                return;
            }

            _isInitialized = true;
            NotificationCenterArgs args = NotificationCenterArgs.Default;
            args.AndroidChannelId = ChannelId;
            args.AndroidChannelName = Texts.Get("mobile.notify.channel");
            args.AndroidChannelDescription = Texts.Get("mobile.notify.channel.desc");
            NotificationCenter.Initialize(args);
            NotificationCenter.RequestPermission();
        }
#endif

        private static string TitleOf(ScheduleEntry entry)
        {
            return string.IsNullOrEmpty(entry.Title) ? Texts.Get("schedule.untitled") : entry.Title;
        }

        //== "15:00 시작", 종일이면 "종일", 할 일이면 "15:00까지"
        private static string BodyOf(AlarmInstance alarm)
        {
            if (alarm.Entry.IsAllDay)
            {
                return Texts.FormatDate(alarm.StartAt, "format.day_title") + " · " + Texts.Get("schedule.field.all_day");
            }

            string time = DateTimeInput.FormatTime(alarm.StartAt);
            if (TodoAlarms.IsTodoAlarm(alarm.Entry))
            {
                return Texts.Format("mobile.notify.todo", time);
            }

            string text = Texts.Format("mobile.notify.schedule", time);
            return alarm.StartAt.Date == alarm.AlarmAt.Date ? text : Texts.FormatDate(alarm.StartAt, "format.day_title") + " " + text;
        }

        #endregion
    }
}
