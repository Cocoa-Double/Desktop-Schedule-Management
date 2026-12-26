using System;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.Data;
using DesktopSchedule.Mobile.UI;
using UnityEngine;

namespace DesktopSchedule.Mobile
{
    /// <summary>
    /// 모바일 앱을 조립합니다(컴포지션 루트). 일정·할 일·메모 저장소를 만들고, 하루 화면을 그리고, 바뀌면 다시 그립니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 저장소는 데스크톱과 같은 JSON 저장소(앱 저장 공간 persistentDataPath)입니다. 23-1 에서는 이 폰에서 만든 내용만 보이고,
    /// PC 내용은 23-2 의 드라이브 동기화로 들어옵니다.
    /// </para>
    /// <para>
    /// 자정을 넘기면(앱을 켜 둔 채이거나 다시 열었을 때) 오늘을 보고 있었다면 새 오늘로 옮깁니다. 화면은 세로로 고정합니다.
    /// 씬에는 아무것도 두지 않고 MobileBoot 가 이 컴포넌트를 만듭니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class MobileApp : MonoBehaviour
    {
        #region Constants

        private const float DateCheckSeconds = 5f;

        #endregion

        #region Fields

        private IClock _clock;
        private JsonScheduleRepository _schedules;
        private JsonTodoRepository _todos;
        private JsonMemoRepository _memos;
        private readonly DayAgenda _agenda = new DayAgenda();
        private DayScreen _dayScreen;
        private DateTime _day;
        private DateTime _today;
        private float _nextDateCheckAt;
        private bool _isDirty;
        private bool _scrollToTop = true;

        #endregion

        #region Properties

        public JsonScheduleRepository Schedules
        {
            get { return _schedules; }
        }

        public JsonTodoRepository Todos
        {
            get { return _todos; }
        }

        public JsonMemoRepository Memos
        {
            get { return _memos; }
        }

        #endregion

        #region Initialization

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.Portrait;

            _clock = SystemClock.Default;
            _schedules = new JsonScheduleRepository(_clock);
            _todos = new JsonTodoRepository(_clock);
            _memos = new JsonMemoRepository(_clock);
            _today = _clock.Now.Date;
            _day = _today;

            EnsureCamera();
            MobileUi.EnsureEventSystem();
            MobileUi.Font = MobileTheme.GetFont(Texts.LanguageCode);
            Canvas canvas = MobileUi.CreateCanvas("MobileCanvas");
            DontDestroyOnLoad(canvas.gameObject);
            RectTransform safe = MobileUi.CreateRect("SafeArea", canvas.transform);
            MobileUi.Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaFitter>();

            _dayScreen = new DayScreen(safe);
            _dayScreen.DayMoved += OnDayMoved;
            _dayScreen.TodayRequested += OnTodayRequested;
            _dayScreen.TodoToggled += OnTodoToggled;

            _schedules.Changed += MarkDirty;
            _todos.Changed += MarkDirty;
            Texts.Changed += OnTextsChanged;
            _isDirty = true;
            Log.Info("[Mobile] 앱을 시작했다.");
        }

        private void OnDestroy()
        {
            if (_schedules != null)
            {
                _schedules.Changed -= MarkDirty;
            }

            if (_todos != null)
            {
                _todos.Changed -= MarkDirty;
            }

            Texts.Changed -= OnTextsChanged;
        }

        #endregion

        #region Unity Events

        private void Update()
        {
            if (Time.unscaledTime >= _nextDateCheckAt)
            {
                _nextDateCheckAt = Time.unscaledTime + DateCheckSeconds;
                CheckDateRollover();
            }

            if (_isDirty)
            {
                _isDirty = false;
                Refresh();
            }
        }

        //== 다시 열었을 때 날짜가 바뀌었을 수 있다
        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
            {
                CheckDateRollover();
            }
        }

        #endregion

        #region Private Helpers

        private void Refresh()
        {
            _agenda.Build(_schedules.GetAll(), _todos.GetAll(), _day, _clock.Now.Date);
            _dayScreen.Show(_agenda, _scrollToTop);
            _scrollToTop = false;
        }

        private void MarkDirty()
        {
            _isDirty = true;
        }

        private void CheckDateRollover()
        {
            DateTime today = _clock.Now.Date;
            if (today == _today)
            {
                return;
            }

            if (_day == _today)
            {
                _day = today;
                _scrollToTop = true;
            }

            _today = today;
            _isDirty = true;
        }

        private void OnDayMoved(int days)
        {
            _day = _day.AddDays(days);
            _scrollToTop = true;
            _isDirty = true;
        }

        private void OnTodayRequested()
        {
            _day = _clock.Now.Date;
            _scrollToTop = true;
            _isDirty = true;
        }

        private void OnTodoToggled(long id)
        {
            if (_todos.TryGet(id, out TodoEntry todo) == false)
            {
                return;
            }

            TodoEntry copy = todo.Clone();
            copy.IsDone = todo.IsDone == false;
            _todos.Upsert(copy);
        }

        private void OnTextsChanged()
        {
            MobileUi.Font = MobileTheme.GetFont(Texts.LanguageCode);
            _isDirty = true;
        }

        //== 오버레이 Canvas 만 있으면 화면 밖이 지워지지 않으므로 배경색 카메라를 둔다
        private static void EnsureCamera()
        {
            if (Camera.main != null)
            {
                return;
            }

            GameObject go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            Camera camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = MobileTheme.Panel;
            camera.orthographic = true;
            camera.cullingMask = 0;
            DontDestroyOnLoad(go);
        }

        #endregion
    }
}
