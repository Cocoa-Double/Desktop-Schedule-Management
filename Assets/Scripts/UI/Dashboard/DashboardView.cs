using System;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Focus;
using DesktopSchedule.Core.Memo;
using DesktopSchedule.Core.Schedule;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// 일정·메모·집중을 한 창에서 보는 화면. 우클릭 메뉴나 단축키로 열고, 제목 표시줄을 끌어 옮깁니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 프리팹 없이 IMGUI 로 그리는 첫 버전입니다. 쓰기 편한지 확인한 뒤 모양을 다듬거나 uGUI·UI Toolkit 으로 바꿉니다.
    /// 앱이 Bind 로 저장소와 타이머를 넘겨야 그립니다. 묶지 않은 탭은 "준비되지 않음"으로 보입니다.
    /// </para>
    /// <para>
    /// 창이 열린 동안 창 위에서만 클릭을 받도록 같은 오브젝트의 DashboardHitTester 가 판정합니다. 창 밖 클릭은 뒤의 바탕화면으로 갑니다.
    /// ESC 는 글을 입력하는 중이 아닐 때 창을 닫습니다. 창 위치는 다음 실행까지 기억합니다.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class DashboardView : MonoBehaviour
    {
        #region Nested Types

        public enum Tab
        {
            Schedule = 0,
            Memo = 1,
            Focus = 2
        }

        #endregion

        #region Constants

        private const int WindowId = 0x5D5D;
        private const string PositionKeyX = "DesktopSchedule.Dashboard.X";
        private const string PositionKeyY = "DesktopSchedule.Dashboard.Y";

        //== 우클릭 메뉴(-100)보다 아래, 다른 OnGUI 보다 위
        private const int GuiDepth = -50;

        private static readonly string[] TabLabels = { "일정", "메모", "집중" };

        #endregion

        #region Fields

        [Tooltip("글자 크기.")]
        [SerializeField]
        private int _fontSize = 14;

        [Tooltip("창 크기(픽셀).")]
        [SerializeField]
        private Vector2 _size = new Vector2(460f, 560f);

        private DashboardStyles _styles;
        private int _stylesFontSize;

        private bool _isOpen;
        private Tab _tab;
        private Rect _rect;
        private bool _hasRect;

        private ScheduleTab _scheduleTab;
        private MemoTab _memoTab;
        private FocusTab _focusTab;

        private readonly DeferredActions _deferred = new DeferredActions();

        #endregion

        #region Events

        /// <summary>창이 열리거나 닫혔습니다.</summary>
        public event Action<bool> OpenChanged;

        #endregion

        #region Properties

        public bool IsOpen
        {
            get { return _isOpen; }
        }

        public Tab CurrentTab
        {
            get { return _tab; }
        }

        #endregion

        #region Unity Events

        private void OnGUI()
        {
            if (_isOpen == false)
            {
                return;
            }

            GUI.depth = GuiDepth;
            if (_styles == null || _stylesFontSize != _fontSize)
            {
                _styles = DashboardStyles.Create(_fontSize);
                _stylesFontSize = _fontSize;
            }

            EnsureRect();

            Event current = Event.current;
            if (current.type == EventType.KeyDown && current.keyCode == KeyCode.Escape && GUIUtility.keyboardControl == 0)
            {
                current.Use();
                Close();
                return;
            }

            _rect = GUI.Window(WindowId, _rect, DrawWindow, "Desktop Schedule", _styles.Window);
            _rect = ClampToScreen(_rect);
        }

        private void OnDisable()
        {
            Close();
        }

        private void OnDestroy()
        {
            _scheduleTab?.Dispose();
            _memoTab?.Dispose();
        }

        #endregion

        #region Public API

        /// <summary>저장소와 타이머를 묶습니다. 이미 묶었으면 새로 묶습니다. 넘기지 않은 것(null)의 탭은 비워 둡니다.</summary>
        /// <param name="stopFocus">집중 중지 함수(휴식 중이면 캐릭터를 깨움). null 이면 타이머의 Stop.</param>
        /// <param name="saveFocusSettings">집중 설정 저장 함수. null 이면 저장하지 않고 적용만.</param>
        public void Bind(IScheduleRepository schedules, IMemoRepository memos, FocusTimer focusTimer, Action stopFocus, Action<FocusSettings> saveFocusSettings)
        {
            _scheduleTab?.Dispose();
            _memoTab?.Dispose();

            _scheduleTab = schedules != null ? new ScheduleTab(schedules, SystemClock.Default) : null;
            _memoTab = memos != null ? new MemoTab(memos) : null;
            _focusTab = focusTimer != null ? new FocusTab(focusTimer, stopFocus, saveFocusSettings) : null;
        }

        public void Open(Tab tab)
        {
            _deferred.Add(() => _tab = tab);
            if (_isOpen)
            {
                return;
            }

            //== 열 때는 아직 OnGUI 밖이므로 바로 바꿔도 된다
            _tab = tab;
            _isOpen = true;
            OpenChanged?.Invoke(true);
        }

        /// <summary>새 일정 입력을 연 채로 창을 엽니다.</summary>
        public void OpenNewSchedule()
        {
            Open(Tab.Schedule);
            _scheduleTab?.BeginNew();
        }

        /// <summary>새 메모 입력을 연 채로 창을 엽니다.</summary>
        public void OpenNewMemo()
        {
            Open(Tab.Memo);
            _memoTab?.BeginNew();
        }

        public void Toggle(Tab tab)
        {
            if (_isOpen && _tab == tab)
            {
                Close();
                return;
            }

            Open(tab);
        }

        public void Close()
        {
            if (_isOpen == false)
            {
                return;
            }

            _isOpen = false;
            GUIUtility.keyboardControl = 0;
            SavePosition();
            OpenChanged?.Invoke(false);
        }

        /// <summary>화면 좌표(왼쪽 아래 원점)가 열린 창 위인지. 클릭 통과 판정에 씁니다.</summary>
        public bool ContainsScreenPoint(Vector2 screenPosition)
        {
            if (_isOpen == false || _hasRect == false)
            {
                return false;
            }

            return _rect.Contains(new Vector2(screenPosition.x, Screen.height - screenPosition.y));
        }

        #endregion

        #region Private Helpers

        private void DrawWindow(int id)
        {
            _deferred.RunOnLayout();

            //== 오른쪽 위 닫기 단추
            if (GUI.Button(new Rect(_rect.width - 30f, 4f, 24f, 22f), "×", _styles.SmallButton))
            {
                _deferred.Add(Close);
            }

            int selected = GUILayout.Toolbar((int)_tab, TabLabels, _styles.Tab);
            if (selected != (int)_tab)
            {
                Tab next = (Tab)selected;
                _deferred.Add(() => _tab = next);
            }

            GUILayout.Space(8f);
            float contentWidth = _rect.width - _styles.Window.padding.horizontal;

            switch (_tab)
            {
                case Tab.Schedule:
                    DrawOrPlaceholder(_scheduleTab != null, () => _scheduleTab.Draw(_styles));
                    break;
                case Tab.Memo:
                    DrawOrPlaceholder(_memoTab != null, () => _memoTab.Draw(_styles, contentWidth));
                    break;
                default:
                    DrawOrPlaceholder(_focusTab != null, () => _focusTab.Draw(_styles));
                    break;
            }

            //== 제목 표시줄(위쪽 28픽셀)을 끌어 창을 옮긴다
            GUI.DragWindow(new Rect(0f, 0f, _rect.width - 34f, 28f));
        }

        private void DrawOrPlaceholder(bool isReady, Action draw)
        {
            if (isReady)
            {
                draw();
                return;
            }

            GUILayout.Label("준비되지 않았어요. 앱 설정(DashboardBinder)을 확인하세요.", _styles.MutedLabel);
        }

        //== 처음 열 때 저장된 위치, 없으면 화면 오른쪽 아래(작업 표시줄 위 여유)
        private void EnsureRect()
        {
            if (_hasRect)
            {
                _rect.size = _size;
                return;
            }

            float defaultX = Screen.width - _size.x - 40f;
            float defaultY = Screen.height - _size.y - 120f;
            float x = PlayerPrefs.GetFloat(PositionKeyX, defaultX);
            float y = PlayerPrefs.GetFloat(PositionKeyY, defaultY);
            _rect = ClampToScreen(new Rect(x, y, _size.x, _size.y));
            _hasRect = true;
        }

        private static Rect ClampToScreen(Rect rect)
        {
            rect.x = Mathf.Clamp(rect.x, 0f, Mathf.Max(0f, Screen.width - rect.width));
            rect.y = Mathf.Clamp(rect.y, 0f, Mathf.Max(0f, Screen.height - rect.height));
            return rect;
        }

        private void SavePosition()
        {
            if (_hasRect == false)
            {
                return;
            }

            PlayerPrefs.SetFloat(PositionKeyX, _rect.x);
            PlayerPrefs.SetFloat(PositionKeyY, _rect.y);
            PlayerPrefs.Save();
        }

        #endregion
    }
}
