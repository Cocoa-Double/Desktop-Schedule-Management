using System;
using Cocoa.Lib.Desktop;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Focus;
using DesktopSchedule.UI.Dashboard;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 일정·할 일·메모·집중·알림 창(DashboardView)에 앱의 저장소·타이머·받은 알림을 묶고, 창을 여는 함수를 모아 둡니다.
    /// </summary>
    /// <remarks>
    /// UI 는 App 을 모르므로 여기서 이어 줍니다. 메뉴는 이 컴포넌트의 Open 함수들을 부릅니다.
    /// 창을 열 때 바탕화면 창에 포커스를 가져와 바로 글을 칠 수 있게 합니다.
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
        }

        #endregion

        #region Public API

        public void OpenSchedule()
        {
            Open(DashboardView.Tab.Schedule);
        }

        /// <summary>창이 열려 있으면 닫고, 닫혀 있으면 일정 탭으로 엽니다(전역 단축키).</summary>
        public void ToggleSchedule()
        {
            if (_view == null)
            {
                return;
            }

            if (_view.IsOpen)
            {
                _view.Close();
                return;
            }

            OpenSchedule();
        }

        public void OpenNewSchedule()
        {
            if (_view == null)
            {
                return;
            }

            _view.OpenNewSchedule();
            FocusDesktopWindow();
        }

        /// <summary>찾기 탭을 열고 검색 칸에 초점을 둡니다.</summary>
        public void OpenSearch()
        {
            if (_view == null)
            {
                return;
            }

            _view.OpenSearch();
            FocusDesktopWindow();
        }

        /// <summary>할 일 탭을 열고 바로 쓸 수 있게 입력 칸에 초점을 둡니다.</summary>
        public void OpenTodo()
        {
            if (_view == null)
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
            if (_view == null)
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
            if (_view == null)
            {
                return;
            }

            _view.Open(tab);
            FocusDesktopWindow();
        }

        private static void FocusDesktopWindow()
        {
            DesktopWindow.Current?.Focus();
        }

        #endregion
    }
}
