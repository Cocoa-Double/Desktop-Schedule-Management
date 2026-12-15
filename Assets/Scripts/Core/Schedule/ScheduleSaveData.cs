using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>
    /// 일정 저장 파일 한 개의 내용. JsonUtility 로 직렬화하므로 필드는 public 으로 둔다.
    /// </summary>
    [Serializable]
    public sealed class ScheduleSaveData
    {
        #region Fields

        //== 다음에 발급할 일정 Id
        public long NextId = 1;

        //== 시작 시각 순
        public List<ScheduleEntry> Entries = new List<ScheduleEntry>();

        //== 구글에 올린 뒤 로컬에서 지운 일정의 구글 일정 ID. 구글 연동 때 처리할지 정하기 전까지 기록만 남긴다
        public List<string> RemovedGoogleEventIds = new List<string>();

        #endregion
    }
}
