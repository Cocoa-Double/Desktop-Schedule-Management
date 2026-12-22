using System;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Platform.Windows;
using DesktopSchedule.UI.Settings;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 전역 단축키를 한곳에서 받습니다. 빠른 입력, 일정 창 열기·닫기, 찾기, 알람 끄기. 씬에 하나만 둡니다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 조합은 설정(AppSettings 의 *Hotkey 글)에서 바꾸며 SettingsController 가 시작할 때와 바꿀 때 Set 으로 넣습니다. 빈 조합은 끈 것입니다.
    /// 두 동작이 같은 조합을 쓰지 못하게 Set 이 거절합니다.
    /// </para>
    /// <para>
    /// 설정 창이 단축키를 받는 동안(HotkeyCapture.IsActive)은 멈춥니다. 감지 방식(눌렀다 다 떼면 한 번)은 GlobalHotkey 참고.
    /// </para>
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class HotkeyController : MonoBehaviour
    {
        #region Nested Types

        public enum Command
        {
            QuickEntry = 0,
            Dashboard = 1,
            Search = 2,
            DismissAlarm = 3
        }

        #endregion

        #region Constants

        private static readonly int ActionCount = Enum.GetValues(typeof(Command)).Length;

        #endregion

        #region Fields

        [SerializeField]
        private QuickEntryController _quickEntry;

        [SerializeField]
        private DashboardBinder _dashboard;

        [Tooltip("트레이로 숨겨 두었을 때 단축키를 누르면 먼저 꺼냅니다. 비우면 그대로 실행합니다.")]
        [SerializeField]
        private TrayController _tray;

        [Tooltip("알람 끄기 단축키가 알람을 멈추고 알람 말풍선을 닫을 곳. 비우면 씬에서 찾습니다.")]
        [SerializeField]
        private BubblePresenter _bubbles;

        private readonly HotkeyBinding[] _bindings = new HotkeyBinding[ActionCount];
        private readonly GlobalHotkey[] _hotkeys = new GlobalHotkey[ActionCount];

        #endregion

        #region Unity Events

        private void Update()
        {
            if (HotkeyCapture.IsActive)
            {
                return;
            }

            for (int i = 0; i < ActionCount; i++)
            {
                if (_hotkeys[i] != null && _hotkeys[i].Poll())
                {
                    Run((Command)i);
                }
            }
        }

        #endregion

        #region Public API

        public HotkeyBinding Get(Command command)
        {
            return _bindings[(int)command];
        }

        /// <summary>조합을 바꿉니다. 다른 동작과 겹치면 바꾸지 않고 이유 글 키를, 바꿨으면 null 을 돌려줍니다.</summary>
        public string Set(Command command, HotkeyBinding binding)
        {
            if (binding.IsEmpty == false)
            {
                if (binding.IsUsable == false)
                {
                    return "settings.hotkey.need_modifier";
                }

                for (int i = 0; i < ActionCount; i++)
                {
                    if (i != (int)command && _bindings[i] == binding)
                    {
                        return "settings.hotkey.conflict";
                    }
                }
            }

            _bindings[(int)command] = binding;
            _hotkeys[(int)command] = binding.IsEmpty ? null : new GlobalHotkey(binding);
            if (command == Command.QuickEntry && _quickEntry != null)
            {
                _quickEntry.HotkeyLabel = binding.ToString();
            }

            Log.Info($"[Hotkey] {command} = {(binding.IsEmpty ? "(없음)" : binding.ToString())}");
            return null;
        }

        #endregion

        #region Private Helpers

        private void Run(Command command)
        {
            //== 알람 끄기는 창을 열지 않으므로 숨긴 고양이를 꺼내지 않는다
            if (command == Command.DismissAlarm)
            {
                if (_bubbles == null)
                {
                    _bubbles = FindAnyObjectByType<BubblePresenter>();
                }

                if (_bubbles != null)
                {
                    _bubbles.DismissAlarm();
                }

                return;
            }

            //== 숨긴 채로 창을 열면 아무것도 안 보이므로 먼저 꺼낸다
            if (_tray != null && _tray.IsHidden)
            {
                _tray.Restore();
            }

            switch (command)
            {
                case Command.QuickEntry:
                    if (_quickEntry != null)
                    {
                        _quickEntry.Toggle();
                    }

                    break;
                case Command.Dashboard:
                    if (_dashboard != null)
                    {
                        _dashboard.ToggleSchedule();
                    }

                    break;
                case Command.Search:
                    if (_dashboard != null)
                    {
                        _dashboard.OpenSearch();
                    }

                    break;
            }
        }

        #endregion
    }
}
