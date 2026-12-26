using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Cocoa.Lib.Util;
using DesktopSchedule.Core.Common;
using DesktopSchedule.Core.Schedule;
using DesktopSchedule.Data;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 고른 일정을 남에게 보낼 .ics 파일로 만들고, 탐색기에서 그 파일을 골라 보여 줍니다(카카오톡·메일 창에 끌어다 놓게). 구글 계정이 없는 사람에게 일정을 줄 때 씁니다.
    /// </summary>
    /// <remarks>
    /// 파일에는 메모·알람·D-Day 를 넣지 않습니다(ScheduleIcsService.TryExportForSharing). 앱이 직접 보내지는 않습니다.
    /// 받은 사람이 이 앱을 쓰면 같은 일정(UID)으로 가져와, 다시 보낸 파일은 새로 늘지 않고 고쳐집니다.
    /// </remarks>
    public static class IcsSender
    {
        #region Public API

        /// <summary>파일을 만들고 결과를 말풍선으로 알립니다. 말풍선을 누르면 다시 탐색기에서 보여 줍니다.</summary>
        public static void Send(IReadOnlyList<ScheduleEntry> entries, BubblePresenter bubbles)
        {
            string title = Texts.Get("bubble.ics.title");
            if (entries == null || entries.Count == 0)
            {
                bubbles?.Say(title, Texts.Get("bubble.ics.send_none"));
                return;
            }

            if (ScheduleIcsService.TryExportForSharing(entries, out string path) == false)
            {
                bubbles?.Say(title, Texts.Get("bubble.ics.failed"), null, null, 10f);
                return;
            }

            Reveal(path);
            string body = Texts.Format("bubble.ics.sent", entries.Count, Path.GetFileName(path));
            bubbles?.Say(title, body, () => Reveal(path), Texts.Get("bubble.hint.folder"), 10f);
        }

        /// <summary>탐색기에서 파일을 골라 보여 줍니다. Windows 가 아니면 폴더를 엽니다.</summary>
        public static void Reveal(string path)
        {
            try
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                Process.Start("explorer.exe", "/select,\"" + path + "\"");
#else
                Application.OpenURL(new Uri(Path.GetDirectoryName(path) ?? path).AbsoluteUri);
#endif
            }
            catch (Exception exception)
            {
                Log.Warning($"[Ics] 파일 위치를 열지 못했다: {exception.Message}");
            }
        }

        #endregion
    }
}
