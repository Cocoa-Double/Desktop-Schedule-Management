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

        //== 기기 사이에서 같은 항목을 찾는 전역 ID(SyncIds.NewItemId). 한 번 정하면 바뀌지 않고, 비어 있으면 저장소가 채운다
        public string SyncId;

        public string Text;

        public bool IsDone;

        //== 기한. 시각을 안 정했으면 그날 0시. 0 이면 기한 없음
        public long DueTicks;

        //== 기한에 시각까지 정했는지. 예전 저장 파일에는 없어서 false(날짜만)로 읽힌다
        public bool HasDueTime;

        public long CreatedTicks;

        //== 사용자가 정한 시작 날짜(0시). 0 이면 등록한 시각을 시작으로 본다
        public long StartTicks;

        //== 끝낸 시각. 끝내지 않았으면 0
        public long DoneTicks;

        //== 메모(끝낸 뒤 남기는 결과·느낀 점 등). 예전 저장 파일에는 없어서 null 로 읽힌다
        public string Memo;

        //== 끝낸 뒤 할 일 목록에서 치웠는지('하루 탭으로 옮기기'). 지우지 않고 하루 탭에서 끝낸 날에 보인다. 다시 안 끝냄으로 바꾸면 풀린다
        public bool IsArchived;

        public long UpdatedTicks;

        #endregion

        #region Properties

        /// <summary>기한 날짜(0시). 넣으면 시각 지정은 지워진다.</summary>
        public DateTime? Due
        {
            get { return DueTicks > 0 ? new DateTime(DueTicks).Date : (DateTime?)null; }
            set
            {
                DueTicks = value.HasValue ? value.Value.Date.Ticks : 0;
                HasDueTime = false;
            }
        }

        /// <summary>기한 시각까지. 시각을 안 정했으면 null.</summary>
        public TimeSpan? DueTime
        {
            get { return DueTicks > 0 && HasDueTime ? new DateTime(DueTicks).TimeOfDay : (TimeSpan?)null; }
        }

        /// <summary>목록·달력·찾기처럼 한 줄에 보일 글. 여러 줄(고치기에서 Shift·Alt+Enter 로 넣은 줄바꿈)은 " · " 로 잇습니다.</summary>
        public string OneLineText
        {
            get { return ToOneLine(Text); }
        }

        /// <summary>여러 줄 글을 한 줄로: 빈 줄은 빼고 줄마다 앞뒤 공백을 지운 뒤 " · " 로 잇습니다.</summary>
        public static string ToOneLine(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('\n') < 0 && text.IndexOf('\r') < 0)
            {
                return text ?? string.Empty;
            }

            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            System.Text.StringBuilder builder = new System.Text.StringBuilder(text.Length + 8);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0)
                {
                    continue;
                }

                if (builder.Length > 0)
                {
                    builder.Append(" · ");
                }

                builder.Append(line);
            }

            return builder.ToString();
        }

        /// <summary>기한 날짜와 (있으면) 시각을 함께 넣는다. date 가 null 이면 기한 없음.</summary>
        public void SetDue(DateTime? date, TimeSpan? time)
        {
            if (date.HasValue == false)
            {
                DueTicks = 0;
                HasDueTime = false;
                return;
            }

            DateTime day = date.Value.Date;
            DueTicks = time.HasValue ? day.Add(time.Value).Ticks : day.Ticks;
            HasDueTime = time.HasValue;
        }

        /// <summary>시작. 사용자가 시작 날짜를 정했으면 그날 0시, 아니면 등록한 시각.</summary>
        public DateTime Start
        {
            get { return new DateTime(StartTicks > 0 ? StartTicks : CreatedTicks); }
        }

        /// <summary>시작 날짜를 사용자가 정했는지(false 면 등록한 시각).</summary>
        public bool HasCustomStart
        {
            get { return StartTicks > 0; }
        }

        /// <summary>시작 날짜를 정합니다. null 이면 등록한 시각으로 되돌립니다.</summary>
        public void SetStartDate(DateTime? date)
        {
            StartTicks = date.HasValue ? date.Value.Date.Ticks : 0;
        }

        public bool HasMemo
        {
            get { return string.IsNullOrWhiteSpace(Memo) == false; }
        }

        /// <summary>기한이 지났는데 아직 안 끝냈는지. 날짜 단위로 본다(오늘이 기한이면 아직 안 지남).</summary>
        public bool IsOverdue(DateTime today)
        {
            return IsDone == false && DueTicks > 0 && new DateTime(DueTicks).Date < today.Date;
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
