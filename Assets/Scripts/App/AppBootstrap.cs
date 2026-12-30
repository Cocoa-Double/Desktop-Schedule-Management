using System;
using System.Collections.Generic;
using System.Threading;
using Cocoa.Lib.Util;
using Cysharp.Threading.Tasks;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Memo;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.Data;
using DesktopSchedule.Data.Backup;
using DesktopSchedule.Data.Google;
using DesktopSchedule.Data.Sync;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 앱을 조립합니다. 일정·할 일·메모 저장소, 백업, 알람 계산을 만들고, 알람 시각이 되면 캐릭터에게 Alarm 동작을 재생시킵니다. 구글 캘린더 연동의 진입점도 둡니다. 씬에 하나만 둡니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// AlarmPlanner 는 타이머가 없으므로 여기서 다음 알람 시각을 기억해 두고 매 프레임 현재 시각과 비교합니다.
    /// 시각이 되면 먼저 Rebuild 로 다시 계산해, 절전 등으로 유예 시간(10분)보다 오래 지난 알람은 울리지 않고 넘깁니다.
    /// </para>
    /// <para>
    /// 일정이 추가·수정·삭제되면(저장소 Changed) 알람을 다시 계산합니다. 다른 컴포넌트는 Schedules 로 저장소를 받아 씁니다.
    /// 시각까지 정한 할 일도 기한 시각에 울립니다(TodoAlarms 가 음수 Id 의 알람 일정으로 바꿈). 할 일이 바뀌어도 다시 계산합니다.
    /// 일정 편집 화면이 생기기 전까지는 인스펙터 우측 메뉴 '테스트 알람 일정 추가'로 알람을 확인합니다.
    /// </para>
    /// <para>
    /// 구글 연동(PushToGoogle)은 처음 부를 때 persistentDataPath 의 google_client.json 을 읽어 준비합니다. 파일이 없으면 경로를 로그로 알리고 끝냅니다.
    /// 앱이 꺼지면 진행 중이던 연동은 취소됩니다.
    /// </para>
    /// <para>
    /// 구글 드라이브 기기 간 동기화(DriveSyncRunner)도 여기서 만들고 매 프레임 돌립니다. 켜고 끄기는 설정(SettingsController)이 SetDriveSyncEnabled 로 알려 줍니다.
    /// 공유 캘린더(SharedCalendarRunner)도 여기서 만들고 매 프레임 돌립니다.
    /// </para>
    /// </remarks>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class AppBootstrap : MonoBehaviour
    {
        #region Constants

        private const int TestAlarmDelaySeconds = 60;

        #endregion

        #region Fields

        [Tooltip("알람을 알릴 캐릭터.")]
        [SerializeField]
        private CharacterDirector _character;

        private IClock _clock;
        private JsonScheduleRepository _repository;
        private JsonMemoRepository _memos;
        private JsonTodoRepository _todos;
        private BackupService _backup;
        private AlarmPlanner _planner;

        //== 다음 알람 시각. 없으면 long.MaxValue
        private long _nextAlarmTicks = long.MaxValue;

        private readonly List<ScheduleEntry> _dueEntries = new List<ScheduleEntry>();

        //== 알람 계산에 넘길 목록: 일정 + 시각을 정한 할 일(TodoAlarms)
        private readonly List<ScheduleEntry> _alarmSources = new List<ScheduleEntry>();

        //== 휴식 모드 동안 울리지 않고 모아 둔 알람. 깰 때 TakeHeldAlarms 로 한 번에 알린다
        private readonly List<ScheduleEntry> _heldAlarms = new List<ScheduleEntry>();

        //== 처음 연동할 때 만든다
        private GoogleCalendarPusher _googlePusher;

        //== 캘린더에 올리는 중에 클라이언트가 바뀌면 끝난 뒤 버린다
        private bool _isGoogleResetPending;

        //== 앱이 꺼질 때 진행 중인 연동을 취소한다
        private CancellationTokenSource _lifetime;

        //== 구글 드라이브 기기 간 동기화
        private DriveSyncRunner _driveSync;

        //== 공유를 켠 일정을 공유 캘린더에 올림
        private SharedCalendarRunner _sharedCalendar;

        #endregion

        #region Events

        /// <summary>알람이 울렸습니다. 말풍선 등 다른 표시를 붙일 때 씁니다.</summary>
        public event Action<ScheduleEntry> AlarmTriggered;

        /// <summary>알람을 울리기 직전(캐릭터 반응 전). 트레이로 숨겨 두었으면 먼저 꺼내도록 씁니다.</summary>
        public event Action<ScheduleEntry> AlarmTriggering;

        /// <summary>구글 연동이 끝났습니다. 결과 표시를 붙일 때 씁니다.</summary>
        public event Action<GooglePushResult> GooglePushCompleted;

        /// <summary>드라이브 동기화를 한 번 마쳤습니다. 두 번째 값은 사용자가 '지금 맞추기'를 눌렀는지.</summary>
        public event Action<DriveSyncResult, bool> DriveSyncCompleted;

        #endregion

        #region Properties

        /// <summary>일정 저장소. Awake 이후부터 쓸 수 있습니다.</summary>
        public IScheduleRepository Schedules
        {
            get { return _repository; }
        }

        /// <summary>메모 저장소. Awake 이후부터 쓸 수 있습니다.</summary>
        public IMemoRepository Memos
        {
            get { return _memos; }
        }

        /// <summary>할 일 저장소. Awake 이후부터 쓸 수 있습니다.</summary>
        public ITodoRepository Todos
        {
            get { return _todos; }
        }

        /// <summary>백업 만들기·되돌리기. Awake 이후부터 쓸 수 있습니다.</summary>
        public BackupService Backup
        {
            get { return _backup; }
        }

        /// <summary>
        /// 켜 두면 알람 시각이 되어도 울리지 않고 모아 둡니다(휴식 모드). 끈 뒤 TakeHeldAlarms 로 모아 둔 것을 받습니다.
        /// </summary>
        public bool IsAlarmHeld { get; set; }

        /// <summary>구글 연동 중인지. 메뉴에서 다시 누르지 못하게 할 때 씁니다.</summary>
        public bool IsGooglePushing
        {
            get { return _googlePusher != null && _googlePusher.IsPushing; }
        }

        /// <summary>드라이브 동기화. Awake 이후부터 쓸 수 있습니다.</summary>
        public DriveSyncRunner DriveSync
        {
            get { return _driveSync; }
        }

        /// <summary>공유 캘린더 올리기·초대. Awake 이후부터 쓸 수 있습니다.</summary>
        public SharedCalendarRunner SharedCalendar
        {
            get { return _sharedCalendar; }
        }

        #endregion

        #region Initialization

        private void Awake()
        {
            if (_character == null)
            {
                Log.Warning("[App] 캐릭터가 연결되지 않아 알람을 표시하지 않는다.");
            }

            _lifetime = new CancellationTokenSource();
            _clock = SystemClock.Default;
            _repository = new JsonScheduleRepository(_clock);
            _memos = new JsonMemoRepository(_clock);
            _todos = new JsonTodoRepository(_clock);
            _backup = new BackupService(_repository, _todos, _memos, _clock);
            _planner = new AlarmPlanner(_clock);

            _planner.AlarmTriggered += OnAlarmTriggered;
            _repository.Changed += RebuildAlarms;
            _todos.Changed += RebuildAlarms;
            RebuildAlarms();

            _driveSync = new DriveSyncRunner(_repository, _todos, _memos, _clock, _lifetime.Token, CreateDriveSyncService);
            _driveSync.Completed += OnDriveSyncCompleted;
            _sharedCalendar = new SharedCalendarRunner(_repository, _lifetime.Token);
        }

        private void OnDestroy()
        {
            if (_repository != null)
            {
                _repository.Changed -= RebuildAlarms;
            }

            if (_todos != null)
            {
                _todos.Changed -= RebuildAlarms;
            }

            if (_planner != null)
            {
                _planner.AlarmTriggered -= OnAlarmTriggered;
            }

            if (_lifetime != null)
            {
                _lifetime.Cancel();
                _lifetime.Dispose();
                _lifetime = null;
            }

            _googlePusher?.Dispose();
            _googlePusher = null;
            if (_driveSync != null)
            {
                _driveSync.Completed -= OnDriveSyncCompleted;
                _driveSync.Dispose();
                _driveSync = null;
            }

            _sharedCalendar?.Dispose();
            _sharedCalendar = null;
        }

        #endregion

        #region Unity Events

        private void Update()
        {
            _driveSync?.Tick(Time.unscaledTime);
            _sharedCalendar?.Tick(Time.unscaledTime);
            if (_clock.Now.Ticks < _nextAlarmTicks)
            {
                return;
            }

            //== 오래 지난 알람(절전에서 깨어난 경우 등)을 걸러 내려고 울리기 직전에 다시 계산한다
            _planner.Rebuild(CollectAlarmSources());
            _dueEntries.Clear();
            _planner.CollectDue(_dueEntries);
            UpdateNextAlarm();
        }

        #endregion

        #region Public API

        /// <summary>
        /// 로컬 일정을 구글 캘린더에 올립니다(추가·수정·삭제). 로그인이 필요하면 브라우저를 엽니다. 연동 중이면 무시합니다.
        /// </summary>
        public void PushToGoogle()
        {
            PushToGoogleAsync().Forget();
        }

        /// <summary>드라이브 자동 동기화를 켜고 끕니다. syncNow 면 바로 맞추고 필요하면 로그인합니다.</summary>
        public void SetDriveSyncEnabled(bool isEnabled, bool syncNow)
        {
            _driveSync?.SetEnabled(isEnabled, syncNow);
        }

        /// <summary>
        /// 구글 클라이언트(google_client.json)를 바꾼 뒤. 저장된 로그인은 예전 클라이언트 것이라 지우고, 캘린더 올리기·공유 캘린더·동기화가 다음에 새 클라이언트로 다시 만들게 합니다.
        /// </summary>
        public void ResetGoogleClient()
        {
            GoogleSignIn.Forget();
            if (IsGooglePushing == false)
            {
                _googlePusher?.Dispose();
                _googlePusher = null;
            }
            else
            {
                _isGoogleResetPending = true;
            }

            _sharedCalendar?.ResetClient();
            _driveSync?.ResetService();
        }

        /// <summary>드라이브와 지금 한 번 맞춥니다. 로그인이 없으면 브라우저를 엽니다.</summary>
        public void SyncDriveNow()
        {
            _driveSync?.SyncNow();
        }

        /// <summary>휴식 모드 동안 모아 둔 알람을 results 에 옮기고 비웁니다. 옮긴 수.</summary>
        public int TakeHeldAlarms(List<ScheduleEntry> results)
        {
            int count = _heldAlarms.Count;
            results?.AddRange(_heldAlarms);
            _heldAlarms.Clear();
            return count;
        }

        /// <summary>울린 알람을 minutes 분 뒤에 한 번 더 울립니다(말풍선의 "5분 뒤"). 앱을 끄면 사라집니다.</summary>
        /// <param name="entry">AlarmTriggered 로 받은 일정.</param>
        /// <returns>다시 울릴 시각. 준비 전이면 null.</returns>
        public DateTime? Snooze(ScheduleEntry entry, int minutes)
        {
            if (_planner == null || entry == null)
            {
                return null;
            }

            DateTime at = _planner.Snooze(entry, minutes);
            UpdateNextAlarm();
            Log.Info($"[App] 다시 알림: {entry.Title} → {at:HH:mm}");
            return at;
        }

        /// <summary>테스트용: 1분 뒤 시작하는 알람 일정을 추가합니다.</summary>
        [ContextMenu("테스트 알람 일정 추가 (1분 뒤)")]
        public void AddTestAlarmSchedule()
        {
            if (_repository == null)
            {
                Log.Warning("[App] 플레이 중에만 추가할 수 있다.");
                return;
            }

            DateTime startAt = _clock.Now.AddSeconds(TestAlarmDelaySeconds);
            ScheduleEntry entry = new ScheduleEntry();
            entry.Title = $"테스트 알람 {startAt:HH:mm:ss}";
            entry.StartAt = startAt;
            entry.EndAt = startAt.AddMinutes(30);
            entry.AlarmMinutesBefore = 0;

            long id = _repository.Upsert(entry);
            if (id > 0)
            {
                Log.Info($"[App] 테스트 일정 #{id} 추가, {startAt:HH:mm:ss} 에 알람.");
            }
        }

        #endregion

        #region Private Helpers

        private void RebuildAlarms()
        {
            int count = _planner.Rebuild(CollectAlarmSources());
            UpdateNextAlarm();
            Log.Info($"[App] 대기 알람 {count}개.");
        }

        private List<ScheduleEntry> CollectAlarmSources()
        {
            _alarmSources.Clear();
            _alarmSources.AddRange(_repository.GetAll());
            TodoAlarms.Collect(_todos.GetAll(), _alarmSources);
            return _alarmSources;
        }

        private void UpdateNextAlarm()
        {
            _nextAlarmTicks = _planner.TryGetNextAlarmAt(out DateTime alarmAt) ? alarmAt.Ticks : long.MaxValue;
        }

        private async UniTaskVoid PushToGoogleAsync()
        {
            if (IsGooglePushing || _lifetime == null)
            {
                return;
            }

            if (_googlePusher == null)
            {
                if (GoogleClientSecrets.TryLoad(out GoogleClientSecrets secrets) == false)
                {
                    GooglePushCompleted?.Invoke(GooglePushResult.LoginFailed());
                    return;
                }

                _googlePusher = new GoogleCalendarPusher(_repository, secrets);
            }

            GooglePushResult result = await _googlePusher.PushAsync(_lifetime.Token);
            if (_isGoogleResetPending)
            {
                _isGoogleResetPending = false;
                _googlePusher?.Dispose();
                _googlePusher = null;
            }

            if (result.Status == GooglePushResult.Kind.Canceled || result.Status == GooglePushResult.Kind.Busy)
            {
                return;
            }

            if (result.IsAllSucceeded == false)
            {
                Log.Error($"[App] 구글 연동이 모두 끝나지 않았다: {result}");
            }

            GooglePushCompleted?.Invoke(result);
        }

        //== persistentDataPath 의 google_client.json(데스크톱 클라이언트)으로 만든다. 없으면 null
        private DriveSyncService CreateDriveSyncService()
        {
            return GoogleClientSecrets.TryLoad(out GoogleClientSecrets secrets) ? new DriveSyncService(_repository, _todos, _memos, secrets, _clock) : null;
        }

                private void OnDriveSyncCompleted(DriveSyncResult result, bool isManual)
        {
            DriveSyncCompleted?.Invoke(result, isManual);
        }

        private void OnAlarmTriggered(ScheduleEntry entry)
        {
            if (IsAlarmHeld)
            {
                Log.Info($"[App] 휴식 중이라 알람을 모아 둔다: {entry.Title} ({entry.StartAt:HH:mm})");
                if (_heldAlarms.Contains(entry) == false)
                {
                    _heldAlarms.Add(entry);
                }

                return;
            }

            Log.Info($"[App] 알람: {entry.Title} ({entry.StartAt:HH:mm})");
            AlarmTriggering?.Invoke(entry);

            if (_character != null)
            {
                _character.PlayAlarm();
            }

            AlarmTriggered?.Invoke(entry);
        }

        #endregion
    }
}
