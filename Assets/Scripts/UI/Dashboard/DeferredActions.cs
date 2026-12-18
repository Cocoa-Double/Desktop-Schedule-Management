using System;
using System.Collections.Generic;
using UnityEngine;

namespace DesktopSchedule.UI.Dashboard
{
    /// <summary>
    /// IMGUI 에서 화면 구성을 바꾸는 동작을 다음 Layout 이벤트로 미룹니다.
    /// </summary>
    /// <remarks>
    /// GUILayout 은 Layout 이벤트에서 잰 컨트롤 수와 그 뒤 이벤트의 컨트롤 수가 같아야 합니다.
    /// 버튼을 누른 이벤트 안에서 편집 칸을 열고 닫으면 수가 달라져 오류가 나므로, 그런 동작은 여기에 넣고 그리기 시작에 RunOnLayout 을 부릅니다.
    /// </remarks>
    public sealed class DeferredActions
    {
        #region Fields

        private readonly List<Action> _actions = new List<Action>();
        private readonly List<Action> _running = new List<Action>();

        #endregion

        #region Public API

        public void Add(Action action)
        {
            if (action != null)
            {
                _actions.Add(action);
            }
        }

        /// <summary>Layout 이벤트면 쌓인 동작을 순서대로 실행합니다. 실행 중에 더해진 동작은 다음 Layout 에 실행합니다.</summary>
        public void RunOnLayout()
        {
            if (_actions.Count == 0 || Event.current == null || Event.current.type != EventType.Layout)
            {
                return;
            }

            _running.AddRange(_actions);
            _actions.Clear();
            for (int i = 0; i < _running.Count; i++)
            {
                _running[i]();
            }

            _running.Clear();
        }

        #endregion
    }
}
