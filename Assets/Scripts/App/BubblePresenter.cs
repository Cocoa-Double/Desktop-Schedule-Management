using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Focus;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.Data.Google;
using DesktopSchedule.Data.Sync;
using DesktopSchedule.UI.Bubble;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 앱 소식을 캐릭터 머리 위 말풍선으로 알립니다. 알람, 집중 타이머 전환, 구글 연동 결과, 시작할 때 오늘 일정·할 일 요약.
    /// 안 읽은 알림이 있는 앱을 머리 위에 띄우는 동그라미(HeadBadges)의 자리도 여기서 맞춥니다(내용은 NotificationController 가 넣음).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 매 프레임 캐릭터 그림의 위쪽 가운데를 화면 좌표로 바꿔 말풍선 위치를 맞춥니다. 캐릭터를 끌어 옮겨도 따라갑니다.
    /// 말투는 캐릭터(도도하고 졸린 고양이)에 맞춰 짧은 반말로 씁니다. 글은 Texts(Assets/Localization/UI.csv 의 bubble.*)에서 가져옵니다.
    /// </para>
    /// <para>
    /// 알람 말풍선은 30초 동안 떠 있고, 누르면 일정 창이 열립니다. 단추는 [확인](소리를 멈추고 닫음), 시작 전이면 [시작할 때 다시], 그리고 [5분 뒤] 입니다. 다른 기능도 Say 로 말풍선을 띄울 수 있습니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class BubblePresenter : MonoBehaviour
    {
        #region Constants

        private const float AlarmSeconds = 30f;
        private const float NormalSeconds = 7f;
        private const float GlanceSeconds = 6f;

        //== 고양이를 눌렀을 때 '머리를 두 번 누르면 메뉴' 안내를 붙일 횟수. 횟수만 남기고(사용 기록 아님) 다 채우면 더 붙이지 않는다
        private const string GlanceHintKey = "hint.glance_menu";
        private const int GlanceHintTimes = 3;

        //== 알람 말풍선의 다시 알림 버튼(분)
        private static readonly int[] SnoozeMinutes = { 5 };

        #endregion

        #region Fields

        [SerializeField]
        private SpeechBubbleView _bubble;

        [SerializeField]
        private AppBootstrap _app;

        [SerializeField]
        private FocusController _focus;

        [Tooltip("말풍선을 누르면 열 창. 비우면 누를 수 없습니다.")]
        [SerializeField]
        private DashboardBinder _dashboard;

        [Tooltip("알람 소리. 말풍선을 누르거나 확인·다시 알림을 누르면 멈춥니다. 비우면 소리를 다루지 않습니다.")]
        [SerializeField]
        private AlarmRinger _ringer;

        //== 마지막으로 띄운 알람 말풍선. 알람 끄기 단축키가 이것만 닫는다
        private BubbleMessage _alarmMessage;

        [Tooltip("말풍선이 가리킬 캐릭터 그림.")]
        [SerializeField]
        private SpriteRenderer _characterRenderer;

        [Tooltip("화면 좌표로 바꿀 카메라. 비우면 Camera.main.")]
        [SerializeField]
        private Camera _camera;

        [Tooltip("시작할 때 오늘 일정을 요약해 알려 줍니다.")]
        [SerializeField]
        private bool _isBriefOnStart = true;

        private readonly List<ScheduleOccurrence> _briefOccurrences = new List<ScheduleOccurrence>();

        //== 말풍선·머리 위 알림 동그라미가 떠 있는 동안 쓰는 캐릭터 위치 기준 머리 위 거리(흔들림 방지)
        private Vector2 _anchorOffset;
        private bool _hasAnchorOffset;

        //== 머리 위 알림 동그라미. 말풍선과 같은 오브젝트에 실행 중에 붙인다(같은 ScreenPanelHitTester 가 클릭을 받음)
        private NotificationHeadBadgesView _headBadges;

        #endregion

        #region Initialization

        //== AppBootstrap·FocusController 의 Awake 에서 저장소와 타이머가 만들어진 뒤에 구독한다
        private void Start()
        {
            if (_bubble == null)
            {
                enabled = false;
                return;
            }

            if (_app != null)
            {
                _app.AlarmTriggered += OnAlarm;
                _app.GooglePushCompleted += OnGooglePushed;
                _app.DriveSyncCompleted += OnDriveSynced;
                if (_app.SharedCalendar != null)
                {
                    _app.SharedCalendar.Completed += OnSharedPushed;
                }
            }

            if (_focus != null && _focus.Timer != null)
            {
                _focus.Timer.PhaseStarted += OnFocusPhaseStarted;
                _focus.Timer.PhaseFinished += OnFocusPhaseFinished;
            }

            if (_isBriefOnStart)
            {
                //== 현지화가 준비되기 전에는 키가 보이므로 준비를 기다린다
                if (Texts.IsReady)
                {
                    BriefToday();
                }
                else
                {
                    Texts.Changed += BriefWhenReady;
                }
            }
        }

        private void OnDestroy()
        {
            Texts.Changed -= BriefWhenReady;
            if (_app != null)
            {
                _app.AlarmTriggered -= OnAlarm;
                _app.GooglePushCompleted -= OnGooglePushed;
                _app.DriveSyncCompleted -= OnDriveSynced;
                if (_app.SharedCalendar != null)
                {
                    _app.SharedCalendar.Completed -= OnSharedPushed;
                }
            }

            if (_focus != null && _focus.Timer != null)
            {
                _focus.Timer.PhaseStarted -= OnFocusPhaseStarted;
                _focus.Timer.PhaseFinished -= OnFocusPhaseFinished;
            }
        }

        #endregion

        #region Unity Events

        private void LateUpdate()
        {
            bool hasBadges = _headBadges != null && _headBadges.HasBadges;
            if (_headBadges != null)
            {
                //== 말풍선이 뜨면 같은 자리라 잠시 감춘다. 캐릭터가 숨겨져 있으면(트레이·사라지기) 감춘다
                _headBadges.IsSuppressed = _bubble != null && _bubble.IsOpen;
                _headBadges.IsCharacterHidden = _characterRenderer == null || _characterRenderer.enabled == false || _characterRenderer.gameObject.activeInHierarchy == false;
            }

            if (_bubble == null || _characterRenderer == null || (_bubble.IsOpen == false && hasBadges == false))
            {
                _hasAnchorOffset = false;
                return;
            }

            Camera target = _camera != null ? _camera : Camera.main;
            if (target == null)
            {
                return;
            }

            //== 그림 경계는 애니메이션 칸마다 달라져 말풍선이 위아래로 흔들렸다. 말풍선이 뜬 동안은
            //== 캐릭터 위치에서의 거리를 잡아 두고(가장 높이 올라간 값만 받아들임) 캐릭터가 움직일 때만 따라간다
            Bounds bounds = _characterRenderer.bounds;
            Vector3 origin = _characterRenderer.transform.position;
            Vector2 offset = new Vector2(bounds.center.x - origin.x, bounds.max.y - origin.y);
            if (_hasAnchorOffset == false)
            {
                _anchorOffset = offset;
                _hasAnchorOffset = true;
            }
            else if (offset.y > _anchorOffset.y)
            {
                _anchorOffset.y = offset.y;
            }

            Vector3 head = target.WorldToScreenPoint(new Vector3(origin.x + _anchorOffset.x, origin.y + _anchorOffset.y, bounds.center.z));
            Vector2 anchor = new Vector2(Mathf.Round(head.x), Mathf.Round(head.y));
            _bubble.SetAnchor(anchor);
            if (_headBadges != null)
            {
                _headBadges.SetAnchor(anchor);
            }
        }

        #endregion

        #region Properties

        /// <summary>
        /// 캐릭터 머리 위 알림 동그라미(안 읽은 알림이 있는 앱). 처음 부를 때 말풍선 오브젝트에 붙여 만듭니다. 말풍선이 없으면 null.
        /// </summary>
        public NotificationHeadBadgesView HeadBadges
        {
            get
            {
                if (_headBadges == null && _bubble != null)
                {
                    _headBadges = _bubble.GetComponent<NotificationHeadBadgesView>();
                    if (_headBadges == null)
                    {
                        _headBadges = _bubble.gameObject.AddComponent<NotificationHeadBadgesView>();
                    }
                }

                return _headBadges;
            }
        }

        /// <summary>고양이를 한 번 눌렀을 때 '지금·다음' 요약을 띄울지(설정 '누르면 오늘 요약'). SettingsController 가 넣습니다.</summary>
        public static bool IsGlanceEnabled { get; set; } = true;

        #endregion

        #region Public API

        /// <summary>
        /// 고양이를 한 번 눌렀을 때의 '지금·다음' 요약: 오늘 다음 일정과 남은 시간, 오늘 남은 일정 수와 할 일 수. 누르면 일정 창이 열립니다.
        /// 이미 말풍선이 떠 있으면 새로 띄우지 않습니다.
        /// </summary>
        public void SayGlance()
        {
            if (IsGlanceEnabled == false || _bubble == null || _bubble.IsOpen || _app == null || _app.Schedules == null || AppLock.IsLocked)
            {
                return;
            }

            DateTime now = DateTime.Now;
            ScheduleRecurrence.Collect(_app.Schedules.GetAll(), now.Date, now.Date.AddDays(1), _briefOccurrences);
            int remaining = 0;
            ScheduleOccurrence? next = null;
            for (int i = 0; i < _briefOccurrences.Count; i++)
            {
                ScheduleOccurrence occurrence = _briefOccurrences[i];
                if (occurrence.Entry.IsAllDay == false && occurrence.StartAt < now)
                {
                    continue;
                }

                remaining++;
                if (next.HasValue == false && occurrence.Entry.IsAllDay == false)
                {
                    next = occurrence;
                }
            }

            string line;
            if (next.HasValue)
            {
                ScheduleEntry entry = next.Value.Entry;
                string title = ScheduleText.TitleOf(entry);
                line = Texts.Format("bubble.glance.next", DateTimeInput.FormatTime(next.Value.StartAt) + " " + title, DurationText.FormatRemaining(next.Value.StartAt - now));
            }
            else
            {
                line = Texts.Get("bubble.glance.no_next");
            }

            int todoCount = _app.Todos != null ? _app.Todos.RemainingCount : 0;
            string body = line + "\n" + Texts.Format("bubble.glance.counts", remaining, todoCount);

            BubbleMessage message = BubbleMessage.Create(null, body, GlanceSeconds);
            Action open = OpenSchedule();
            int hintShown = PlayerPrefs.GetInt(GlanceHintKey, 0);
            if (hintShown < GlanceHintTimes)
            {
                PlayerPrefs.SetInt(GlanceHintKey, hintShown + 1);
                message.WithClick(open, Texts.Get("bubble.glance.hint"));
            }
            else
            {
                message.WithClick(open, open != null ? Texts.Get("bubble.hint.schedule") : null);
            }

            Say(message);
        }

        /// <summary>말풍선을 띄웁니다. 다른 말풍선이 있으면 차례를 기다립니다.</summary>
        public void Say(BubbleMessage message)
        {
            if (_bubble != null)
            {
                _bubble.Show(message);
            }
        }

        /// <summary>제목과 본문으로 말풍선을 띄웁니다. onClick 이 있으면 누를 때 실행합니다.</summary>
        public void Say(string title, string body, Action onClick = null, string clickHint = null, float seconds = NormalSeconds)
        {
            BubbleMessage message = BubbleMessage.Create(title, body, seconds);
            if (onClick != null)
            {
                message.WithClick(onClick, clickHint);
            }

            Say(message);
        }

        #endregion

        #region Private Helpers

        private void OnAlarm(ScheduleEntry entry)
        {
            if (TodoAlarms.IsTodoAlarm(entry))
            {
                OnTodoAlarm(entry);
                return;
            }

            //== 발표·화면 공유 중에는 일정 제목을 보이지 않는다
            string title = QuietMode.IsQuiet || AppLock.IsLocked ? Texts.Get("bubble.alarm.quiet_title") : ScheduleText.TitleOf(entry);
            DateTime now = DateTime.Now;
            string body;
            if (entry.IsAllDay)
            {
                //== 하루 전·1주일 전 알람이면 오늘이 아니라 그날 일정이라고 말한다
                body = entry.StartAt.Date > now.Date
                    ? Texts.Format("bubble.alarm.all_day_ahead", Texts.FormatDate(entry.StartAt, "format.day_title"))
                    : Texts.Get("bubble.alarm.all_day");
            }
            else if (entry.StartAt > now.AddSeconds(30))
            {
                //== 다시 알림이면 '몇 분 전' 설정과 남은 시간이 다르므로 실제 남은 시간으로 말한다. 오늘이 아니면 날짜도 붙인다
                int minutes = Mathf.Max(1, Mathf.RoundToInt((float)(entry.StartAt - now).TotalMinutes));
                string when = entry.StartAt.Date == now.Date
                    ? DateTimeInput.FormatTime(entry.StartAt)
                    : Texts.FormatDate(entry.StartAt, "format.day_title") + " " + DateTimeInput.FormatTime(entry.StartAt);
                body = Texts.Format("bubble.alarm.before", when, DurationText.FormatLead(minutes));
            }
            else if (entry.StartAt < now.AddMinutes(-1))
            {
                body = Texts.Format("bubble.alarm.started", DateTimeInput.FormatTime(entry.StartAt));
            }
            else
            {
                body = Texts.Format("bubble.alarm.now", DateTimeInput.FormatTime(entry.StartAt));
            }

            //== 확인할 때까지 울리면 말풍선도 그동안 남겨 둔다
            bool isRepeating = _ringer != null && _ringer.IsRepeatUntilConfirmed && entry.IsAlarmSilent == false;
            BubbleMessage message = BubbleMessage.Create(title, body, isRepeating ? AlarmRinger.MaxRingSeconds : AlarmSeconds);
            Action open = OpenSchedule();
            message.WithClick(() =>
            {
                StopRinging();
                open?.Invoke();
            }, open != null ? Texts.Get("bubble.hint.schedule") : null);

            //== 단추: [확인] 은 늘, 시작 전이면 [시작할 때 다시], 그리고 [5분 뒤]
            message.WithAction(Texts.Get("bubble.alarm.confirm"), StopRinging);
            if (_app != null)
            {
                bool isBeforeStart = entry.IsAllDay == false && entry.StartAt > now.AddMinutes(1);
                if (isBeforeStart)
                {
                    message.WithAction(Texts.Get("bubble.alarm.at_start"), () => SnoozeAlarm(entry, Mathf.CeilToInt((float)(entry.StartAt - DateTime.Now).TotalMinutes)));
                }

                message.WithAction(Texts.Format("bubble.alarm.snooze", SnoozeMinutes[0]), () => SnoozeAlarm(entry, SnoozeMinutes[0]));
            }

            _alarmMessage = message;
            Say(message);
        }

        //== 시각까지 정한 할 일의 기한. 누르면 할 일 탭, [끝냈어] 로 바로 끝낼 수 있다
        private void OnTodoAlarm(ScheduleEntry entry)
        {
            bool isRepeating = _ringer != null && _ringer.IsRepeatUntilConfirmed && entry.IsAlarmSilent == false;
            string title = Texts.Get("bubble.alarm.todo_title");
            string body = QuietMode.IsQuiet || AppLock.IsLocked ? Texts.Get("bubble.alarm.quiet_todo") : Texts.Format("bubble.alarm.todo_due", ScheduleText.TitleOf(entry), DateTimeInput.FormatTime(entry.StartAt));
            BubbleMessage message = BubbleMessage.Create(title, body, isRepeating ? AlarmRinger.MaxRingSeconds : AlarmSeconds);
            Action open = _dashboard != null && _dashboard.IsReady ? new Action(_dashboard.OpenTodo) : null;
            message.WithClick(() =>
            {
                StopRinging();
                open?.Invoke();
            }, open != null ? Texts.Get("bubble.hint.todo") : null);

            long todoId = TodoAlarms.GetTodoId(entry);
            if (_app != null && _app.Todos != null)
            {
                message.WithAction(Texts.Get("bubble.alarm.todo_done"), () =>
                {
                    StopRinging();
                    if (_app.Todos.TryGet(todoId, out TodoEntry todo) && todo.IsDone == false)
                    {
                        TodoEntry copy = todo.Clone();
                        copy.IsDone = true;
                        _app.Todos.Upsert(copy);
                    }
                });

                message.WithAction(Texts.Format("bubble.alarm.snooze", SnoozeMinutes[0]), () => SnoozeAlarm(entry, SnoozeMinutes[0]));
            }

            _alarmMessage = message;
            Say(message);
        }

        /// <summary>
        /// 알람 끄기 단축키: 울리는 알람을 멈추고 마지막 알람 말풍선을 닫습니다([확인] 과 같음). 한 일이 있으면 true.
        /// </summary>
        public bool DismissAlarm()
        {
            bool wasRinging = _ringer != null && _ringer.IsRinging;
            StopRinging();
            bool closed = _alarmMessage != null && _bubble != null && _bubble.Dismiss(_alarmMessage);
            _alarmMessage = null;
            return wasRinging || closed;
        }

        private void StopRinging()
        {
            if (_ringer != null)
            {
                _ringer.Stop();
            }
        }

        private void SnoozeAlarm(ScheduleEntry entry, int minutes)
        {
            StopRinging();
            DateTime? at = _app.Snooze(entry, minutes);
            if (at.HasValue)
            {
                Say(null, Texts.Format("bubble.alarm.snoozed", DateTimeInput.FormatTime(at.Value)), null, null, 4f);
            }
        }

        private void OnFocusPhaseStarted(FocusPhase phase)
        {
            if (phase != FocusPhase.ShortBreak && phase != FocusPhase.LongBreak)
            {
                return;
            }

            FocusTimer timer = _focus.Timer;
            int minutes = (int)Math.Round(timer.Remaining.TotalMinutes);
            string body = Texts.Format(phase == FocusPhase.LongBreak ? "bubble.focus_done.long" : "bubble.focus_done.short", minutes, timer.CompletedToday);
            Say(Texts.Get("bubble.focus_done.title"), body, OpenFocus(), Texts.Get("bubble.hint.focus"));
        }

        private void OnFocusPhaseFinished(FocusPhase phase, bool isCompleted)
        {
            if (isCompleted == false || (phase != FocusPhase.ShortBreak && phase != FocusPhase.LongBreak))
            {
                return;
            }

            //== 집중을 바로 시작하는 설정이면 PhaseFinished 다음에 PhaseStarted 가 오므로, 다음 프레임 상태를 보지 않고 설정으로 판단한다
            FocusTimer timer = _focus.Timer;
            string body = timer.Settings.AutoStartFocus
                ? Texts.Format("bubble.break_done.auto", timer.Settings.FocusMinutes)
                : Texts.Get("bubble.break_done.manual");
            Say(Texts.Get("bubble.break_done.title"), body, OpenFocus(), Texts.Get("bubble.hint.focus"));
        }

        private void OnGooglePushed(GooglePushResult result)
        {
            SayPushResult(Texts.Get("bubble.google.title"), result);
        }

        //== 자동으로 올린 것은 조용히 하고, 사용자가 눌렀을 때만 결과를 말한다
        private void OnSharedPushed(GooglePushResult result, bool isManual)
        {
            if (isManual == false)
            {
                return;
            }

            string title = Texts.Get("bubble.shared.title");
            if (result.Status == GooglePushResult.Kind.Completed && result.IsCalendarCreated && result.Failed == 0)
            {
                Say(title, Texts.Format("bubble.shared.created", result.Inserted), null, null, 10f);
                return;
            }

            SayPushResult(title, result);
        }

        private void SayPushResult(string title, GooglePushResult result)
        {
            switch (result.Status)
            {
                case GooglePushResult.Kind.Completed:
                    if (result.Failed > 0)
                    {
                        Say(title, Texts.Format("bubble.google.partial", result.Failed));
                    }
                    else if (result.Inserted + result.Updated + result.Deleted == 0)
                    {
                        Say(title, Texts.Get("bubble.google.nothing"));
                    }
                    else
                    {
                        Say(title, Texts.Format("bubble.google.done", result.Inserted, result.Updated, result.Deleted));
                    }

                    break;
                case GooglePushResult.Kind.LoginFailed:
                    Say(title, Texts.Get("bubble.google.login_failed"), null, null, 10f);
                    break;
                case GooglePushResult.Kind.Error:
                    Say(title, Texts.Get("bubble.google.error"), null, null, 10f);
                    break;
            }
        }

        //== 자동 동기화는 조용히 하고, '지금 맞추기'를 눌렀을 때만 결과를 말한다
        private void OnDriveSynced(DriveSyncResult result, bool isManual)
        {
            if (isManual == false)
            {
                return;
            }

            string title = Texts.Get("bubble.sync.title");
            if (result.Status != DriveSyncResult.Kind.Completed)
            {
                Say(title, DriveSyncRunner.Describe(result, null), null, null, 10f);
                return;
            }

            string body = result.Changes > 0 ? Texts.Format("bubble.sync.done", result.Changes, result.Devices) : Texts.Format("bubble.sync.nothing", result.Devices);
            if (result.Unreadable > 0)
            {
                body += "\n" + Texts.Format("sync.status.unreadable", result.Unreadable);
            }

            Say(title, body);
        }

        private void BriefWhenReady()
        {
            if (Texts.IsReady == false)
            {
                return;
            }

            Texts.Changed -= BriefWhenReady;
            BriefToday();
        }

        /// <summary>
        /// 오늘 일정 수와 다음 일정, 남은 할 일 수를 알려 줍니다. 앱을 켰을 때와 출근 시각(업무 모드)에 씁니다.
        /// </summary>
        /// <param name="headline">본문 맨 앞에 붙일 한 줄(예: 출근 인사). 비우면 없음.</param>
        public void BriefToday(string headline = null)
        {
            if (_app == null || _app.Schedules == null)
            {
                return;
            }

            DateTime now = DateTime.Now;
            ScheduleRecurrence.Collect(_app.Schedules.GetAll(), now.Date, now.Date.AddDays(1), _briefOccurrences);
            int todoCount = _app.Todos != null ? _app.Todos.RemainingCount : 0;
            string todoLine = todoCount > 0 ? "\n" + Texts.Format("bubble.brief.todo", todoCount) : string.Empty;

            string lead = string.IsNullOrEmpty(headline) ? string.Empty : headline + "\n";
            if (_briefOccurrences.Count == 0)
            {
                Say(null, lead + Texts.Get("bubble.brief.none") + todoLine, OpenSchedule(), Texts.Get("bubble.hint.schedule"));
                return;
            }

            ScheduleOccurrence? next = null;
            for (int i = 0; i < _briefOccurrences.Count; i++)
            {
                if (_briefOccurrences[i].Entry.IsAllDay || _briefOccurrences[i].StartAt >= now)
                {
                    next = _briefOccurrences[i];
                    break;
                }
            }

            string body;
            if (next.HasValue == false)
            {
                body = Texts.Get("bubble.brief.all_passed");
            }
            else
            {
                ScheduleEntry entry = next.Value.Entry;
                string when = entry.IsAllDay ? Texts.Get("schedule.field.all_day") : DateTimeInput.FormatTime(next.Value.StartAt);
                string title = ScheduleText.TitleOf(entry);
                body = Texts.Format("bubble.brief.next", when + " " + title);
            }

            Say(Texts.Format("bubble.brief.title", _briefOccurrences.Count), lead + body + todoLine, OpenSchedule(), Texts.Get("bubble.hint.schedule"), 10f);
        }

        private Action OpenSchedule()
        {
            return _dashboard != null && _dashboard.IsReady ? new Action(_dashboard.OpenSchedule) : null;
        }

        private Action OpenFocus()
        {
            return _dashboard != null && _dashboard.IsReady ? new Action(_dashboard.OpenFocus) : null;
        }

        #endregion
    }
}
