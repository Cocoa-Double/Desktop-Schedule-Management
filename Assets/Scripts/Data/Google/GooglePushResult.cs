namespace DesktopSchedule.Data.Google
{
    /// <summary>
    /// 구글 캘린더(기본 캘린더 또는 공유 캘린더)에 올린 한 번의 결과.
    /// </summary>
    public sealed class GooglePushResult
    {
        #region Nested Types

        public enum Kind
        {
            //== 끝까지 진행함. 일부 실패는 Failed 로 센다
            Completed = 0,

            //== 이미 연동 중이라 시작하지 않음
            Busy,

            //== 로그인하지 못함(취소, 시간 초과, 클라이언트 파일 없음 등)
            LoginFailed,

            //== 자동으로 올리려 했는데 로그인이 필요해 멈춤(브라우저를 열지 않음)
            NeedsLogin,

            //== 중간에 취소됨(앱 종료 등)
            Canceled,

            //== 예상하지 못한 예외
            Error
        }

        #endregion

        #region Fields

        public int Inserted;
        public int Updated;
        public int Deleted;
        public int Failed;

        //== 공유 캘린더를 이번에 새로 만들었는지(처음 또는 사용자가 구글에서 지운 뒤)
        public bool IsCalendarCreated;

        #endregion

        #region Properties

        public Kind Status { get; private set; }

        /// <summary>끝까지 진행했고 실패한 항목도 없는지.</summary>
        public bool IsAllSucceeded
        {
            get { return Status == Kind.Completed && Failed == 0; }
        }

        #endregion

        #region Public API

        public static GooglePushResult Busy()
        {
            return new GooglePushResult { Status = Kind.Busy };
        }

        public static GooglePushResult LoginFailed()
        {
            return new GooglePushResult { Status = Kind.LoginFailed };
        }

        public static GooglePushResult NeedsLogin()
        {
            return new GooglePushResult { Status = Kind.NeedsLogin };
        }

        public static GooglePushResult Canceled()
        {
            return new GooglePushResult { Status = Kind.Canceled };
        }

        public static GooglePushResult Error()
        {
            return new GooglePushResult { Status = Kind.Error };
        }

        public override string ToString()
        {
            if (Status != Kind.Completed)
            {
                return Status.ToString();
            }

            return $"추가 {Inserted}, 수정 {Updated}, 삭제 {Deleted}, 실패 {Failed}";
        }

        #endregion
    }
}
