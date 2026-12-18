using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Schedule;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 일정 임박 연출. 시간 일정이 Lead Minutes 안으로 다가오면 캐릭터가 시계를 보며 안절부절못하는 연출(imminent)을 합니다. 씬에 하나만 둡니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 말풍선은 띄우지 않습니다(알림은 알람이 맡음). 일정 하나(반복이면 그 발생)마다 들어올 때 한 번, 시작 전까지 RepeatSeconds 마다 다시 합니다.
    /// 캐릭터가 쉬는 중·드래그 중·알람 중이면 디렉터가 건너뜁니다. 시트에 imminent 애니메이션이 없으면 아무것도 보이지 않습니다.
    /// </para>
    /// <para>
    /// 앞당김 시간은 설정(AppSettings.ImminentMinutes)에서 바꾸며, 0 이면 끕니다. 일정 목록은 CheckIntervalSeconds 마다 다시 봅니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class ImminentController : MonoBehaviour
    {
        #region Constants

        private const float CheckIntervalSeconds = 15f;

        #endregion

        #region Fields

        [SerializeField]
        private AppBootstrap _app;

        [SerializeField]
        private CharacterDirector _director;

        [Tooltip("시작 몇 분 전부터 연출할지. 0 이면 끕니다. 설정 창이 덮어씁니다.")]
        [SerializeField]
        private int _leadMinutes = 10;

        [Tooltip("임박한 동안 다시 연출하는 간격(초).")]
        [SerializeField]
        private float _repeatSeconds = 180f;

        private readonly List<ScheduleOccurrence> _buffer = new List<ScheduleOccurrence>();
        private float _nextCheckTime;

        //== 지금 다가오는 일정(Id, 시작 시각)과 다음 연출 시각
        private long _currentId;
        private long _currentStartTicks;
        private float _nextCueTime;

        #endregion

        #region Properties

        /// <summary>시작 몇 분 전부터 연출할지. 0 이면 끕니다.</summary>
        public int LeadMinutes
        {
            get { return _leadMinutes; }
            set
            {
                _leadMinutes = Mathf.Max(0, value);
                _nextCheckTime = 0f;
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
            if (_leadMinutes <= 0 || _app == null || _app.Schedules == null || _director == null)
            {
                Forget();
                return;
            }

            DateTime now = DateTime.Now;
            if (UpcomingSchedule.TryFindNext(_app.Schedules.GetAll(), now, TimeSpan.FromMinutes(_leadMinutes), _buffer, out ScheduleOccurrence next) == false)
            {
                Forget();
                return;
            }

            bool isNew = next.Entry.Id != _currentId || next.StartAt.Ticks != _currentStartTicks;
            if (isNew)
            {
                _currentId = next.Entry.Id;
                _currentStartTicks = next.StartAt.Ticks;
                _nextCueTime = 0f;
            }

            if (Time.unscaledTime < _nextCueTime)
            {
                return;
            }

            //== 못 했으면(쉬는 중 등) 다음 확인 때 다시 시도한다
            if (_director.PlayImminent())
            {
                _nextCueTime = Time.unscaledTime + Mathf.Max(CheckIntervalSeconds, _repeatSeconds);
            }
        }

        #endregion

        #region Private Helpers

        private void Forget()
        {
            _currentId = 0;
            _currentStartTicks = 0;
            _nextCueTime = 0f;
        }

        #endregion
    }
}
