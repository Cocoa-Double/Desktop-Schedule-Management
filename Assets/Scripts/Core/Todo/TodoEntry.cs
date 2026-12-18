using System;

namespace DesktopSchedule.Core.Todo
{
    /// <summary>
    /// 할 일 하나. 저장 직렬화를 위해 필드는 public 으로 둔다.
    /// </summary>
    /// <remarks>
    /// 저장소에서 받은 할 일을 고쳤으면 ITodoRepository.Upsert 로 다시 넣는다. 그래야 저장되고 완료 시각이 맞춰진다.
    /// </remarks>
    [Serializable]
    public sealed class TodoEntry
    {
        #region Fields

        public long Id;

        public string Text;

        public bool IsDone;

        //== 기한(그날 0시). 0 이면 기한 없음
        public long DueTicks;

        public long CreatedTicks;

        //== 끝낸 시각. 끝내지 않았으면 0
        public long DoneTicks;

        public long UpdatedTicks;

        #endregion

        #region Properties

        public DateTime? Due
        {
            get { return DueTicks > 0 ? new DateTime(DueTicks) : (DateTime?)null; }
            set { DueTicks = value.HasValue ? value.Value.Date.Ticks : 0; }
        }

        /// <summary>기한이 지났는데 아직 안 끝냈는지.</summary>
        public bool IsOverdue(DateTime today)
        {
            return IsDone == false && DueTicks > 0 && new DateTime(DueTicks) < today.Date;
        }

        #endregion

        #region Public API

        public TodoEntry Clone()
        {
            return (TodoEntry)MemberwiseClone();
        }

        #endregion
    }
}
