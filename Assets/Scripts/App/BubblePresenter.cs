using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Focus;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Data.Google;
using DesktopSchedule.UI.Bubble;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 앱 소식을 캐릭터 머리 위 말풍선으로 알립니다. 알람, 집중 타이머 전환, 구글 연동 결과, 시작할 때 오늘 일정 요약.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 매 프레임 캐릭터 그림의 위쪽 가운데를 화면 좌표로 바꿔 말풍선 위치를 맞춥니다. 캐릭터를 끌어 옮겨도 따라갑니다.
    /// 말투는 캐릭터(도도하고 졸린 고양이)에 맞춰 짧은 반말로 씁니다.
    /// </para>
    /// <para>
    /// 알람 말풍선은 30초 동안 떠 있고, 누르면 일정 창이 열립니다. 다른 기능도 Say 로 말풍선을 띄울 수 있습니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class BubblePresenter : MonoBehaviour
    {
        #region Constants

        private const float AlarmSeconds = 30f;
        private const float NormalSeconds = 7f;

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

        [Tooltip("말풍선이 가리킬 캐릭터 그림.")]
        [SerializeField]
        private SpriteRenderer _characterRenderer;

        [Tooltip("화면 좌표로 바꿀 카메라. 비우면 Camera.main.")]
        [SerializeField]
        private Camera _camera;

        [Tooltip("시작할 때 오늘 일정을 요약해 알려 줍니다.")]
        [SerializeField]
        private bool _isBriefOnStart = true;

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
            }

            if (_focus != null && _focus.Timer != null)
            {
                _focus.Timer.PhaseStarted += OnFocusPhaseStarted;
                _focus.Timer.PhaseFinished += OnFocusPhaseFinished;
            }

            if (_isBriefOnStart)
            {
                BriefToday();
            }
        }

        private void OnDestroy()
        {
            if (_app != null)
            {
                _app.AlarmTriggered -= OnAlarm;
                _app.GooglePushCompleted -= OnGooglePushed;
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
            if (_bubble == null || _characterRenderer == null || _bubble.IsOpen == false)
            {
                return;
            }

            Camera target = _camera != null ? _camera : Camera.main;
            if (target == null)
            {
                return;
            }

            Bounds bounds = _characterRenderer.bounds;
            Vector3 head = target.WorldToScreenPoint(new Vector3(bounds.center.x, bounds.max.y, bounds.center.z));
            _bubble.SetAnchor(new Vector2(head.x, head.y));
        }

        #endregion

        #region Public API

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
            string title = string.IsNullOrEmpty(entry.Title) ? "(제목 없음)" : entry.Title;
            string body;
            if (entry.IsAllDay)
            {
                body = "오늘 하루 일정이야.";
            }
            else if (entry.AlarmMinutesBefore > 0)
            {
                body = $"{entry.StartAt:HH:mm} 시작. {FormatMinutes(entry.AlarmMinutesBefore)} 남았어.";
            }
            else
            {
                body = $"{entry.StartAt:HH:mm}, 지금이야.";
            }

            Say(title, body, OpenSchedule(), "눌러서 일정 보기", AlarmSeconds);
        }

        private void OnFocusPhaseStarted(FocusPhase phase)
        {
            if (phase != FocusPhase.ShortBreak && phase != FocusPhase.LongBreak)
            {
                return;
            }

            FocusTimer timer = _focus.Timer;
            int minutes = (int)Math.Round(timer.Remaining.TotalMinutes);
            string body = phase == FocusPhase.LongBreak
                ? $"많이 했네. {minutes}분 푹 쉬어. 오늘 {timer.CompletedToday}번째."
                : $"{minutes}분 쉬어. 오늘 {timer.CompletedToday}번째.";
            Say("집중 끝", body, OpenFocus(), "눌러서 타이머 보기");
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
                ? $"다시 집중하자. {timer.Settings.FocusMinutes}분."
                : "준비되면 다시 시작해.";
            Say("쉬는 시간 끝", body, OpenFocus(), "눌러서 타이머 보기");
        }

        private void OnGooglePushed(GooglePushResult result)
        {
            switch (result.Status)
            {
                case GooglePushResult.Kind.Completed:
                    if (result.Failed > 0)
                    {
                        Say("구글 캘린더", $"일부 못 올렸어. 실패 {result.Failed}개. 로그를 봐 줘.");
                    }
                    else if (result.Inserted + result.Updated + result.Deleted == 0)
                    {
                        Say("구글 캘린더", "올릴 게 없었어. 다 최신이야.");
                    }
                    else
                    {
                        Say("구글 캘린더", $"올렸어. 추가 {result.Inserted} · 수정 {result.Updated} · 삭제 {result.Deleted}");
                    }

                    break;
                case GooglePushResult.Kind.LoginFailed:
                    Say("구글 캘린더", "로그인이 안 됐어. google_client.json 이랑 브라우저 로그인을 확인해 줘.", null, null, 10f);
                    break;
                case GooglePushResult.Kind.Error:
                    Say("구글 캘린더", "연동하다 문제가 생겼어. 로그를 봐 줘.", null, null, 10f);
                    break;
            }
        }

        //== 앱을 켰을 때 한 번. 남은 일정 수와 다음 일정
        private void BriefToday()
        {
            if (_app == null || _app.Schedules == null)
            {
                return;
            }

            DateTime now = DateTime.Now;
            IReadOnlyList<ScheduleEntry> today = _app.Schedules.GetRange(now.Date, now.Date.AddDays(1));
            if (today.Count == 0)
            {
                Say(null, "오늘은 일정 없어. 느긋하게 가자.", OpenSchedule(), "눌러서 일정 보기");
                return;
            }

            ScheduleEntry next = null;
            for (int i = 0; i < today.Count; i++)
            {
                if (today[i].IsAllDay || today[i].StartAt >= now)
                {
                    next = today[i];
                    break;
                }
            }

            string body = next == null
                ? "오늘 일정은 다 지났어."
                : "다음은 " + (next.IsAllDay ? "종일 " : next.StartAt.ToString("HH:mm") + " ") + (string.IsNullOrEmpty(next.Title) ? "(제목 없음)" : next.Title) + ".";
            Say($"오늘 일정 {today.Count}개", body, OpenSchedule(), "눌러서 일정 보기", 10f);
        }

        private Action OpenSchedule()
        {
            return _dashboard != null && _dashboard.IsReady ? new Action(_dashboard.OpenSchedule) : null;
        }

        private Action OpenFocus()
        {
            return _dashboard != null && _dashboard.IsReady ? new Action(_dashboard.OpenFocus) : null;
        }

        private static string FormatMinutes(int minutes)
        {
            if (minutes >= 60 && minutes % 60 == 0)
            {
                return $"{minutes / 60}시간";
            }

            return $"{minutes}분";
        }

        #endregion
    }
}
