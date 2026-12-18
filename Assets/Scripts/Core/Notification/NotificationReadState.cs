using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Notification
{
    /// <summary>
    /// 앱을 다시 켜도 읽은 알림이 다시 안 읽음으로 보이지 않도록 저장하는 읽음 표시. 저장 직렬화를 위해 필드는 public 으로 둔다.
    /// </summary>
    /// <remarks>
    /// 알림 저장소의 Id 와 도착 시각만 남긴다(제목·내용·읽은 시각은 남기지 않는다). Windows 가 알림 저장소를 새로 만들면 Id 가
    /// 다시 쓰일 수 있어 도착 시각까지 같아야 같은 알림으로 본다. 지금 받은 편지함에 있는 읽은 알림만 저장하므로 크기는 편지함 용량을 넘지 않는다.
    /// </remarks>
    [Serializable]
    public sealed class NotificationReadState
    {
        #region Fields

        public List<long> Ids = new List<long>();

        //== Ids 와 같은 순서의 도착 시각(Ticks)
        public List<long> ArrivedTicks = new List<long>();

        #endregion
    }
}
