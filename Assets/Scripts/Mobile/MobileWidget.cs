using System;
using System.Collections.Generic;
using System.Text;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Core.Todo;
using DesktopSchedule.Mobile.UI;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;
#endif

namespace DesktopSchedule.Mobile
{
    /// <summary>
    /// 안드로이드 홈 위젯(Plugins/Android/NekoWidget.java)에 보일 글을 만들어 넘깁니다. 오늘부터 7일 치를 날마다 머리줄 + 몇 줄로 넘겨,
    /// 앱을 며칠 열지 않아도 위젯이 그날 묶음으로 넘어가게 합니다(7일이 지나면 '앱을 열어 주세요').
    /// </summary>
    /// <remarks>
    /// <para>
    /// 한 날의 줄은 하루 화면과 같은 순서(DayAgenda): 일정('15:00 제목', 시각 글은 DayScreen.FormatWhen) 다음 할 일('□ 내용'), 6줄까지이고 넘치면 마지막 줄이 '외 N개'입니다.
    /// 위젯은 홈 화면에 늘 보이므로 제목만 넣고 메모·장소는 넣지 않습니다.
    /// </para>
    /// <para>글이 지난번과 같으면 넘기지 않습니다. 에디터·아이폰에서는 만들기만 하고 넘기지 않습니다.</para>
    /// </remarks>
    public sealed class MobileWidget
    {
        #region Constants

        public const int Days = 7;
        public const int MaxLines = 6;

        #endregion

        #region Fields

        private readonly DayAgenda _agenda = new DayAgenda();
        private readonly StringBuilder _builder = new StringBuilder();
        private readonly List<string> _lines = new List<string>();
        private string _lastPayload;

        #endregion

        #region Public API

        /// <summary>글을 만들고, 바뀌었으면 위젯에 넘깁니다.</summary>
        public void Publish(IReadOnlyList<ScheduleEntry> schedules, IReadOnlyList<TodoEntry> todos, DateTime today)
        {
            string payload = Build(schedules, todos, today.Date);
            if (payload == _lastPayload)
            {
                return;
            }

            _lastPayload = payload;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (AndroidJavaClass widget = new AndroidJavaClass("personal.cocoa.nekoschedule.NekoWidget"))
                {
                    widget.CallStatic("save", activity, payload);
                }
            }
            catch (Exception e)
            {
                _lastPayload = null;
                Log.Warning($"[Mobile] 위젯을 고치지 못했다: {e.Message}");
            }
#endif
        }

        /// <summary>위젯에 넘길 글. 줄마다 "F|글", "D|yyyy-MM-dd|머리줄", "I|한 줄".</summary>
        public string Build(IReadOnlyList<ScheduleEntry> schedules, IReadOnlyList<TodoEntry> todos, DateTime today)
        {
            _builder.Clear();
            _builder.Append("F|").Append(OneLine(Texts.Get("mobile.widget.open"))).Append('\n');
            for (int d = 0; d < Days; d++)
            {
                DateTime day = today.AddDays(d);
                _agenda.Build(schedules, todos, day, today);
                _builder.Append("D|").Append(day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)).Append('|')
                    .Append(OneLine(Texts.FormatDate(day, "format.day_title"))).Append('\n');

                CollectLines();
                for (int i = 0; i < _lines.Count; i++)
                {
                    _builder.Append("I|").Append(_lines[i]).Append('\n');
                }
            }

            return _builder.ToString();
        }

        #endregion

        #region Private Helpers

        private void CollectLines()
        {
            _lines.Clear();
            int total = _agenda.Schedules.Count + _agenda.Todos.Count;
            if (total == 0)
            {
                _lines.Add(OneLine(Texts.Get("mobile.widget.empty")));
                return;
            }

            //== 넘치면 마지막 한 줄을 '외 N개' 로 쓴다
            int room = total > MaxLines ? MaxLines - 1 : MaxLines;
            for (int i = 0; i < _agenda.Schedules.Count && _lines.Count < room; i++)
            {
                ScheduleOccurrence occurrence = _agenda.Schedules[i];
                string title = string.IsNullOrEmpty(occurrence.Entry.Title) ? Texts.Get("schedule.untitled") : occurrence.Entry.Title;
                _lines.Add(OneLine(DayScreen.FormatWhen(_agenda.TimeLabelOf(occurrence), occurrence) + "  " + title));
            }

            for (int i = 0; i < _agenda.Todos.Count && _lines.Count < room; i++)
            {
                _lines.Add(OneLine("□ " + _agenda.Todos[i].OneLineText));
            }

            if (total > _lines.Count)
            {
                _lines.Add(OneLine(Texts.Format("mobile.widget.more", total - _lines.Count)));
            }
        }

        //== 줄바꿈이 섞이면 위젯 글의 줄 구분이 깨진다
        private static string OneLine(string text)
        {
            return string.IsNullOrEmpty(text) ? string.Empty : text.Replace('\r', ' ').Replace('\n', ' ');
        }

        #endregion
    }
}
