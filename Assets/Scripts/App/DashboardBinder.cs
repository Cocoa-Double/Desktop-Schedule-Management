using System;
using System.Collections.Generic;
using System.IO;
using Cocoa.Lib.Desktop;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Focus;
using DesktopSchedule.Core.Memo;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Data;
using DesktopSchedule.UI.Dashboard;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 일정·할 일·메모·집중·알림 창(DashboardView)에 앱의 저장소·타이머·받은 알림을 묶고, 창을 여는 함수를 모아 둡니다.
    /// </summary>
    /// <remarks>
    /// UI 는 App 을 모르므로 여기서 이어 줍니다. 메뉴는 이 컴포넌트의 Open 함수들을 부릅니다.
    /// 창을 열 때 바탕화면 창에 포커스를 가져와 바로 글을 칠 수 있게 합니다. 앱이 잠겨 있으면(AppLock) 열지 않고 잠금 화면을 부릅니다.
    /// 메모 내보내기 요청은 MemoExportService 로 파일을 쓰고 결과를 말풍선으로 알립니다(누르면 폴더 열기). 일정 [보내기]는 IcsSender 로 넘깁니다.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class DashboardBinder : MonoBehaviour
    {
        #region Fields

        [SerializeField]
        private AppBootstrap _app;

        [SerializeField]
        private FocusController _focus;

        [SerializeField]
        private DashboardView _view;

        [Tooltip("알림 탭에 보일 알림. 비우면 알림 탭이 비어 있습니다.")]
        [SerializeField]
        private NotificationController _notifications;

        [Tooltip("일정 편집의 알람 소리 고르기·미리 듣기. 비우면 소리 줄을 숨깁니다.")]
        [SerializeField]
        private AppAudio _audio;

        [Tooltip("메모 내보내기 결과를 알릴 말풍선. 비우면 로그로만 남습니다.")]
        [SerializeField]
        private BubblePresenter _bubbles;

        [Tooltip("할 일 탭의 AI 정리. 비우면 단추가 나오지 않습니다.")]
        [SerializeField]
        private AiController _ai;

        #endregion

        #region Properties

        public bool IsReady
        {
            get { return _view != null; }
        }

        #endregion

        #region Initialization

        //== AppBootstrap·FocusController 의 Awake 에서 저장소와 타이머가 만들어진 뒤에 묶는다
        private void Start()
        {
            if (_view == null)
            {
                Log.Warning("[Dashboard] DashboardView 가 연결되지 않아 창을 쓸 수 없다.");
                enabled = false;
                return;
            }

            Action stopFocus = null;
            Action<FocusSettings> saveFocusSettings = null;
            if (_focus != null)
            {
                stopFocus = _focus.Stop;
                saveFocusSettings = _focus.SaveSettings;
            }

            _view.Bind(
                _app != null ? _app.Schedules : null,
                _app != null ? _app.Todos : null,
                _app != null ? _app.Memos : null,
                _focus != null ? _focus.Timer : null,
                stopFocus,
                saveFocusSettings,
                _notifications != null ? _notifications.Inbox : null,
                _notifications != null ? new Func<bool>(() => _notifications.IsAvailable) : null,
                _notifications != null ? new Func<bool>(() => _notifications.IsEnabled) : null,
                _audio);
            _view.MemoExportRequested += ExportMemos;
            _view.ScheduleSendRequested += SendSchedule;
            if (_notifications != null)
            {
                _view.SetNotificationDiagnosis(_notifications.Diagnose);
            }

            if (_ai != null)
            {
                _view.SetTodoOrganizer(_ai);
            }
        }

        private void OnDestroy()
        {
            if (_view != null)
            {
                _view.MemoExportRequested -= ExportMemos;
                _view.ScheduleSendRequested -= SendSchedule;
            }
        }

        #endregion

        #region Public API

        public void OpenSchedule()
        {
            Open(DashboardView.Tab.Schedule);
        }

        /// <summary>'오늘' 홈 탭을 엽니다(메뉴의 '열기').</summary>
        public void OpenToday()
        {
            Open(DashboardView.Tab.Today);
        }

        /// <summary>창이 열려 있으면 닫고, 닫혀 있으면 '오늘' 탭으로 엽니다(전역 단축키).</summary>
        public void ToggleSchedule()
        {
            if (_view == null || AppLock.BlockIfLocked())
            {
                return;
            }

            if (_view.IsOpen)
            {
                _view.Close();
                return;
            }

            OpenToday();
        }

        public void OpenNewSchedule()
        {
            if (_view == null || AppLock.BlockIfLocked())
            {
                return;
            }

            _view.OpenNewSchedule();
            FocusDesktopWindow();
        }

        /// <summary>찾기 탭을 열고 검색 칸에 초점을 둡니다.</summary>
        public void OpenSearch()
        {
            if (_view == null || AppLock.BlockIfLocked())
            {
                return;
            }

            _view.OpenSearch();
            FocusDesktopWindow();
        }

        /// <summary>할 일 탭의 오늘 목록을 열고 바로 쓸 수 있게 입력 칸에 초점을 둡니다. 여러 줄을 붙여 넣으면 나눠서 넣습니다.</summary>
        public void OpenTodayTodo()
        {
            if (_view == null || AppLock.BlockIfLocked())
            {
                return;
            }

            _view.OpenTodayTodoInput();
            FocusDesktopWindow();
        }

        /// <summary>할 일 탭을 열고 바로 쓸 수 있게 입력 칸에 초점을 둡니다.</summary>
        public void OpenTodo()
        {
            if (_view == null || AppLock.BlockIfLocked())
            {
                return;
            }

            _view.OpenTodoInput();
            FocusDesktopWindow();
        }

        public void OpenMemo()
        {
            Open(DashboardView.Tab.Memo);
        }

        public void OpenNewMemo()
        {
            if (_view == null || AppLock.BlockIfLocked())
            {
                return;
            }

            _view.OpenNewMemo();
            FocusDesktopWindow();
        }

        public void OpenFocus()
        {
            Open(DashboardView.Tab.Focus);
        }

        public void OpenNotifications()
        {
            Open(DashboardView.Tab.Notification);
        }

        #endregion

        #region Private Helpers

        private void Open(DashboardView.Tab tab)
        {
            if (_view == null || AppLock.BlockIfLocked())
            {
                return;
            }

            _view.Open(tab);
            FocusDesktopWindow();
        }

        //== 일정 편집의 [보내기]: 남에게 보낼 .ics 를 만들고 탐색기에서 보여 준다
        private void SendSchedule(ScheduleEntry entry)
        {
            IcsSender.Send(new[] { entry }, _bubbles);
        }

        private void ExportMemos(IReadOnlyList<MemoEntry> memos, MemoExportFormat format)
        {
            bool isExported = MemoExportService.TryExport(memos, format, Texts.Get("memo.export.title"), Texts.Get("memo.untitled"), out string path);
            if (_bubbles == null)
            {
                return;
            }

            if (isExported)
            {
                _bubbles.Say(Texts.Get("bubble.memo_export.title"), Texts.Format("bubble.memo_export.done", memos.Count, Path.GetFileName(path)), OpenExportFolder, Texts.Get("bubble.hint.folder"));
            }
            else
            {
                _bubbles.Say(Texts.Get("bubble.memo_export.title"), Texts.Get("bubble.memo_export.failed"));
            }
        }

        private static void OpenExportFolder()
        {
            try
            {
                string folder = MemoExportService.GetFolder();
                Directory.CreateDirectory(folder);
                Application.OpenURL(new Uri(folder).AbsoluteUri);
            }
            catch (Exception exception)
            {
                Log.Warning($"[Memo] 내보내기 폴더를 열지 못했다: {exception.Message}");
            }
        }

        private static void FocusDesktopWindow()
        {
            DesktopWindow.Current?.Focus();
        }

        #endregion
    }
}
