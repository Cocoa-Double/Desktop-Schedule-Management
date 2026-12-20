using System;
using System.Collections.Generic;
using Cocoa.Lib.Save;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.Core.Work;
using DesktopSchedule.UI.Bubble;
using DesktopSchedule.UI.Settings;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 업무 모드(출근·퇴근 시각, 일하는 요일, 휴식 시간대)와 휴식 모드. App 오브젝트에 붙입니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 휴식 모드: 캐릭터가 엎드려 자고, 메시지 알림 수집·재촉을 멈추며, 일정 알람도 울리지 않고 모아 둡니다.
    /// 깨면 모아 둔 알람을 말풍선 하나로 알리고, 그 사이 온 메시지는 "자리 비운 사이 n개" 로 알립니다.
    /// 들어가는 길은 두 가지입니다. 우클릭·트레이 메뉴의 '휴식하기'(수동), 그리고 업무 모드의 휴식 시간대와 업무 시간 밖(자동).
    /// 수동으로 바꾼 상태는 다음 시간대가 바뀔 때(예: 점심이 끝날 때)까지 유지하고, 그 뒤로는 다시 시간표를 따릅니다.
    /// </para>
    /// <para>
    /// 출근 시각이 되면 오늘 일정·할 일 요약을, 퇴근 시각이 되면 내일 첫 일정과 오늘까지인 남은 할 일(내일로 넘기기 버튼)을 말풍선으로 알립니다.
    /// 앱을 켠 순간의 상태로는 인사하지 않습니다(켤 때 요약은 BubblePresenter 가 따로 합니다).
    /// </para>
    /// <para>
    /// 설정값만 보고 시간표를 계산할 뿐, 실제 출퇴근·자리 비움·휴식 여부는 감지하지도 저장하지도 않습니다(ARCHITECTURE §0).
    /// 저장하는 것은 SaveManager 의 "work_mode" 설정 하나뿐입니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class WorkModeController : MonoBehaviour
    {
        #region Constants

        private const string SaveKey = "work_mode";
        private const float CheckIntervalSeconds = 5f;
        private const float WrapUpSeconds = 20f;
        private const float WakeSummarySeconds = 15f;

        //== 시각 드롭다운 간격(분)
        private const int TimeStep = 30;

        //== 일하는 요일 드롭다운: 평일·월~토·매일
        private static readonly int[] DayMasks = { WorkHours.Weekdays, WorkHours.MondayToSaturday, WorkHours.EveryDay };
        private static readonly string[] DayKeys = { "work.days.weekdays", "work.days.mon_sat", "work.days.every_day" };

        #endregion

        #region Fields

        [SerializeField]
        private AppBootstrap _app;

        [Tooltip("휴식 모드에서 재울 캐릭터.")]
        [SerializeField]
        private CharacterDirector _director;

        [Tooltip("휴식 모드에서 멈출 메시지 알림 수집.")]
        [SerializeField]
        private NotificationController _notifications;

        [Tooltip("출근 인사·퇴근 정리·깬 뒤 알람 요약을 띄울 곳.")]
        [SerializeField]
        private BubblePresenter _bubbles;

        [Tooltip("말풍선을 누르면 열 창.")]
        [SerializeField]
        private DashboardBinder _dashboard;

        private WorkModeSettings _settings;
        private WorkHours _hours;
        private WorkPeriod _period = WorkPeriod.Disabled;
        private bool _hasPeriod;

        //== 수동으로 정한 휴식 여부. null 이면 시간표를 따른다. 시간대가 바뀌면 지운다
        private bool? _manualRest;
        private bool _isResting;
        private float _nextCheckTime;

        private readonly List<string> _timeOptions = new List<string>();
        private readonly List<string> _dayOptions = new List<string>();
        private int _optionsVersion = -1;
        private readonly List<ScheduleEntry> _heldAlarms = new List<ScheduleEntry>();
        private readonly List<ScheduleOccurrence> _occurrences = new List<ScheduleOccurrence>();
        private readonly List<TodoEntry> _carryOver = new List<TodoEntry>();

        #endregion

        #region Events

        /// <summary>휴식 모드가 켜지거나 꺼졌습니다.</summary>
        public event Action<bool> RestChanged;

        #endregion

        #region Properties

        /// <summary>휴식 모드인지(수동 또는 시간표).</summary>
        public bool IsResting
        {
            get { return _isResting; }
        }

        /// <summary>지금 시간표상 어디인지. 업무 모드를 안 쓰면 Disabled.</summary>
        public WorkPeriod Period
        {
            get { return _period; }
        }

        public bool IsWorkModeEnabled
        {
            get { return _settings != null && _settings.IsEnabled; }
        }

        #endregion

        #region Initialization

        private void Awake()
        {
            LoadResult<WorkModeSettings> loaded = SaveManager.Default.Load<WorkModeSettings>(SaveKey);
            _settings = loaded.IsSuccess && loaded.Value != null ? loaded.Value : new WorkModeSettings();
            RebuildHours();
        }

        private void OnDestroy()
        {
            //== 끄는 중에 모아 둔 알람이 사라지지 않도록, 다음 실행에서는 AlarmPlanner 유예 규칙에 맡긴다
            if (_app != null)
            {
                _app.IsAlarmHeld = false;
            }
        }

        #endregion

        #region Unity Events

        private void Update()
        {
            if (Time.unscaledTime < _nextCheckTime)
            {
                return;
            }

            _nextCheckTime = Time.unscaledTime + CheckIntervalSeconds;
            Evaluate(false);
        }

        #endregion

        #region Public API

        /// <summary>휴식 모드를 켜거나 끕니다(수동). 다음 시간대가 바뀔 때까지 유지합니다.</summary>
        public void SetResting(bool isResting)
        {
            _manualRest = isResting;
            Evaluate(false);
        }

        public void ToggleRest()
        {
            SetResting(_isResting == false);
        }

        /// <summary>설정 창의 '업무' 탭.</summary>
        public SettingsPage BuildSettingsPage()
        {
            return new SettingsPage("settings.tab.work")
                .Header("settings.section.work_hours")
                .Toggle("work.enabled", "work.enabled.desc", () => _settings.IsEnabled, value => Change(() => _settings.IsEnabled = value))
                .Choice("work.start", null, GetTimeOptions, () => TimeIndex(_settings.StartMinutes), index => Change(() => _settings.StartMinutes = index * TimeStep), IsEnabledSetting)
                .Choice("work.end", "work.end.desc", GetTimeOptions, () => TimeIndex(_settings.EndMinutes), index => Change(() => _settings.EndMinutes = index * TimeStep), IsEnabledSetting)
                .Choice("work.days", null, GetDayOptions, () => Mathf.Clamp(_settings.DaysPreset, 0, DayMasks.Length - 1), index => Change(() => _settings.DaysPreset = index), IsEnabledSetting)
                .Header("settings.section.work_break")
                .Toggle("work.break1", "work.break.desc", () => _settings.IsBreak1Enabled, value => Change(() => _settings.IsBreak1Enabled = value), IsEnabledSetting)
                .Choice("work.break.start", null, GetTimeOptions, () => TimeIndex(_settings.Break1StartMinutes), index => Change(() => _settings.Break1StartMinutes = index * TimeStep), () => IsEnabledSetting() && _settings.IsBreak1Enabled)
                .Choice("work.break.end", null, GetTimeOptions, () => TimeIndex(_settings.Break1EndMinutes), index => Change(() => _settings.Break1EndMinutes = index * TimeStep), () => IsEnabledSetting() && _settings.IsBreak1Enabled)
                .Toggle("work.break2", null, () => _settings.IsBreak2Enabled, value => Change(() => _settings.IsBreak2Enabled = value), IsEnabledSetting)
                .Choice("work.break.start", null, GetTimeOptions, () => TimeIndex(_settings.Break2StartMinutes), index => Change(() => _settings.Break2StartMinutes = index * TimeStep), () => IsEnabledSetting() && _settings.IsBreak2Enabled)
                .Choice("work.break.end", null, GetTimeOptions, () => TimeIndex(_settings.Break2EndMinutes), index => Change(() => _settings.Break2EndMinutes = index * TimeStep), () => IsEnabledSetting() && _settings.IsBreak2Enabled)
                .Header("settings.section.work_reaction")
                .Toggle("work.greet", "work.greet.desc", () => _settings.IsGreetOnWork, value => Change(() => _settings.IsGreetOnWork = value), IsEnabledSetting)
                .Toggle("work.wrap_up", "work.wrap_up.desc", () => _settings.IsWrapUpOnLeave, value => Change(() => _settings.IsWrapUpOnLeave = value), IsEnabledSetting)
                .Toggle("work.rest_off_duty", "work.rest_off_duty.desc", () => _settings.IsRestOffDuty, value => Change(() => _settings.IsRestOffDuty = value), IsEnabledSetting);
        }

        #endregion

        #region Private Helpers - State

        //== 시간표와 수동 상태로 휴식 여부를 정하고, 바뀐 것만 적용한다
        private void Evaluate(bool isSettingChange)
        {
            WorkPeriod period = _hours.GetPeriod(DateTime.Now);
            bool isFirst = _hasPeriod == false;
            WorkPeriod previous = _period;
            _period = period;
            _hasPeriod = true;

            if (isFirst == false && previous != period)
            {
                //== 시간대가 바뀌면 수동으로 정한 상태는 끝낸다(점심이 끝나면 다시 시간표대로)
                _manualRest = null;
                if (isSettingChange == false)
                {
                    OnPeriodChanged(previous, period);
                }
            }

            bool isScheduledRest = period == WorkPeriod.Break || (period == WorkPeriod.OffDuty && _settings.IsRestOffDuty);
            ApplyRest(_manualRest ?? isScheduledRest);
        }

        private void ApplyRest(bool isResting)
        {
            if (_isResting == isResting)
            {
                return;
            }

            _isResting = isResting;
            Log.Info(isResting ? "[WorkMode] 휴식 모드 시작." : "[WorkMode] 휴식 모드 끝.");

            if (_director != null)
            {
                _director.SetModeResting(isResting);
            }

            if (_notifications != null)
            {
                _notifications.IsPaused = isResting;
            }

            if (_app != null)
            {
                _app.IsAlarmHeld = isResting;
                if (isResting == false)
                {
                    AnnounceHeldAlarms();
                }
            }

            RestChanged?.Invoke(isResting);
        }

        private void OnPeriodChanged(WorkPeriod previous, WorkPeriod current)
        {
            if (current == WorkPeriod.Work && previous == WorkPeriod.OffDuty && _settings.IsGreetOnWork && _bubbles != null)
            {
                _bubbles.BriefToday(Texts.Get("work.bubble.start"));
                return;
            }

            bool isLeaving = current == WorkPeriod.OffDuty && (previous == WorkPeriod.Work || previous == WorkPeriod.Break);
            if (isLeaving && _settings.IsWrapUpOnLeave)
            {
                WrapUp();
            }
        }

        #endregion

        #region Private Helpers - Bubbles

        //== 퇴근: 내일 첫 일정, 오늘까지인 남은 할 일과 내일로 넘기기
        private void WrapUp()
        {
            if (_bubbles == null || _app == null)
            {
                return;
            }

            DateTime now = DateTime.Now;
            DateTime tomorrow = now.Date.AddDays(1);
            string body = Texts.Get("work.bubble.tomorrow_none");
            if (_app.Schedules != null)
            {
                ScheduleRecurrence.Collect(_app.Schedules.GetAll(), tomorrow, tomorrow.AddDays(1), _occurrences);
                for (int i = 0; i < _occurrences.Count; i++)
                {
                    ScheduleEntry entry = _occurrences[i].Entry;
                    string when = entry.IsAllDay ? Texts.Get("schedule.field.all_day") : DateTimeInput.FormatTime(_occurrences[i].StartAt);
                    string title = string.IsNullOrEmpty(entry.Title) ? Texts.Get("schedule.untitled") : entry.Title;
                    body = Texts.Format("work.bubble.tomorrow_first", when + " " + title);
                    break;
                }
            }

            CollectCarryOver(now);
            BubbleMessage message = BubbleMessage.Create(Texts.Get("work.bubble.end"), body, WrapUpSeconds);
            if (_carryOver.Count > 0)
            {
                message.Body += "\n" + Texts.Format("work.bubble.todo_left", _carryOver.Count);
                message.WithAction(Texts.Get("work.bubble.carry_over"), CarryOverToTomorrow);
            }

            if (_dashboard != null && _dashboard.IsReady)
            {
                message.WithClick(_carryOver.Count > 0 ? new Action(_dashboard.OpenTodo) : _dashboard.OpenSchedule, Texts.Get(_carryOver.Count > 0 ? "bubble.hint.todo" : "bubble.hint.schedule"));
            }

            _bubbles.Say(message);
        }

        private void CollectCarryOver(DateTime now)
        {
            _carryOver.Clear();
            if (_app.Todos == null)
            {
                return;
            }

            IReadOnlyList<TodoEntry> todos = _app.Todos.GetAll();
            for (int i = 0; i < todos.Count; i++)
            {
                TodoEntry todo = todos[i];
                if (todo != null && todo.IsDone == false && todo.Due.HasValue && todo.Due.Value <= now.Date)
                {
                    _carryOver.Add(todo);
                }
            }
        }

        //== 오늘까지(지난 것 포함)인 안 끝낸 할 일의 기한을 내일로. 정한 시각은 그대로 둔다
        private void CarryOverToTomorrow()
        {
            if (_app == null || _app.Todos == null)
            {
                return;
            }

            DateTime now = DateTime.Now;
            CollectCarryOver(now);
            DateTime tomorrow = now.Date.AddDays(1);
            for (int i = 0; i < _carryOver.Count; i++)
            {
                TodoEntry todo = _carryOver[i].Clone();
                todo.SetDue(tomorrow, todo.DueTime);
                _app.Todos.Upsert(todo);
            }

            Log.Info($"[WorkMode] 할 일 {_carryOver.Count}개를 내일로 넘겼다.");
            _carryOver.Clear();
        }

        //== 깼을 때: 자는 동안 울리지 않은 알람을 한 번에
        private void AnnounceHeldAlarms()
        {
            _heldAlarms.Clear();
            int count = _app.TakeHeldAlarms(_heldAlarms);
            if (count == 0 || _bubbles == null)
            {
                return;
            }

            ScheduleEntry first = _heldAlarms[0];
            string title = string.IsNullOrEmpty(first.Title) ? Texts.Get("schedule.untitled") : first.Title;
            string body = count == 1 ? Texts.Format("work.bubble.held_one", DateTimeInput.FormatTime(first.StartAt) + " " + title) : Texts.Format("work.bubble.held_many", count, title);
            Action open = _dashboard != null && _dashboard.IsReady ? new Action(_dashboard.OpenSchedule) : null;
            _bubbles.Say(Texts.Get("work.bubble.held_title"), body, open, open != null ? Texts.Get("bubble.hint.schedule") : null, WakeSummarySeconds);
        }

        #endregion

        #region Private Helpers - Settings

        private bool IsEnabledSetting()
        {
            return _settings.IsEnabled;
        }

        private void Change(Action apply)
        {
            apply();
            SaveResult result = SaveManager.Default.Save(SaveKey, _settings);
            if (result.IsSuccess == false)
            {
                Log.Error($"[WorkMode] 설정 저장 실패({result.Status}).");
            }

            RebuildHours();

            //== 설정을 바꿔 시간대가 바뀐 것은 출근·퇴근으로 치지 않는다
            Evaluate(true);
        }

        private void RebuildHours()
        {
            List<TimeWindow> breaks = new List<TimeWindow>(2);
            if (_settings.IsBreak1Enabled)
            {
                breaks.Add(new TimeWindow(_settings.Break1StartMinutes, _settings.Break1EndMinutes));
            }

            if (_settings.IsBreak2Enabled)
            {
                breaks.Add(new TimeWindow(_settings.Break2StartMinutes, _settings.Break2EndMinutes));
            }

            int days = DayMasks[Mathf.Clamp(_settings.DaysPreset, 0, DayMasks.Length - 1)];
            _hours = new WorkHours(_settings.IsEnabled, _settings.StartMinutes, _settings.EndMinutes, days, breaks);
        }

        private static int TimeIndex(int minutes)
        {
            return Mathf.Clamp(Mathf.RoundToInt(WorkHours.ClampMinutes(minutes) / (float)TimeStep), 0, WorkHours.MinutesPerDay / TimeStep - 1);
        }

        private IReadOnlyList<string> GetTimeOptions()
        {
            RefreshOptions();
            return _timeOptions;
        }

        private IReadOnlyList<string> GetDayOptions()
        {
            RefreshOptions();
            return _dayOptions;
        }

        private void RefreshOptions()
        {
            if (_optionsVersion == Texts.Version)
            {
                return;
            }

            _optionsVersion = Texts.Version;
            _timeOptions.Clear();
            for (int minutes = 0; minutes < WorkHours.MinutesPerDay; minutes += TimeStep)
            {
                _timeOptions.Add(WorkHours.Format(minutes));
            }

            _dayOptions.Clear();
            for (int i = 0; i < DayKeys.Length; i++)
            {
                _dayOptions.Add(Texts.Get(DayKeys[i]));
            }
        }

        #endregion
    }

    /// <summary>
    /// 업무 모드 설정. 저장 직렬화를 위해 필드는 public 으로 둡니다. 시각은 0시부터 센 분입니다.
    /// </summary>
    [Serializable]
    public sealed class WorkModeSettings
    {
        public bool IsEnabled;

        public int StartMinutes = 9 * 60;

        public int EndMinutes = 18 * 60;

        //== 0 평일, 1 월~토, 2 매일
        public int DaysPreset;

        public bool IsBreak1Enabled = true;

        public int Break1StartMinutes = 12 * 60;

        public int Break1EndMinutes = 13 * 60;

        public bool IsBreak2Enabled;

        public int Break2StartMinutes = 15 * 60;

        public int Break2EndMinutes = 15 * 60 + 30;

        //== 출근 시각에 오늘 요약
        public bool IsGreetOnWork = true;

        //== 퇴근 시각에 내일 첫 일정과 남은 할 일
        public bool IsWrapUpOnLeave = true;

        //== 업무 시간 밖에는 휴식 모드(알림 수집·재촉 멈춤, 알람은 깰 때)
        public bool IsRestOffDuty = true;
    }
}
