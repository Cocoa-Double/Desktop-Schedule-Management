namespace DesktopSchedule.Data.Sync
{
    /// <summary>
    /// 드라이브 동기화 한 번의 결과.
    /// </summary>
    public sealed class DriveSyncResult
    {
        #region Nested Types

        public enum Kind
        {
            //== 끝까지 진행함
            Completed = 0,
            //== 이미 동기화 중이라 시작하지 않음
            Busy,
            //== 드라이브 로그인이 없음(자동 동기화는 브라우저를 열지 않는다)
            NeedsLogin,
            //== 로그인하지 못함(취소, 시간 초과, 드라이브 권한을 빼고 동의)
            LoginFailed,
            //== 구글 클라우드 프로젝트에서 Drive API 를 켜지 않음
            ApiDisabled,
            //== 비밀 모드로 잠겨 있어 읽고 쓰지 않음
            Locked,
            //== 비밀 모드인데 동기화 비밀번호가 없어 올리지 않음(기기 안 데이터를 평문으로 내보내지 않게)
            NeedsSyncPassword,
            //== 동기화 비밀번호가 너무 짧음
            SyncPasswordTooShort,
            //== 저장 파일을 읽지 못한 상태라 덮어쓰지 않음
            ReadOnly,
            //== 중간에 취소됨(앱 종료 등)
            Canceled,
            //== 네트워크 오류나 예상하지 못한 예외
            Error,
            //== 구글 클라이언트(PC google_client.json, 휴대폰 클라이언트 ID)가 아직 없음
            NoClient
        }

        #endregion

        #region Fields

        //== 합친 다른 기기 수
        public int Devices;

        //== 이 PC 에서 바뀐 항목 수(추가·수정·삭제)
        public int Changes;

        //== 이 PC 파일을 올렸는지(바뀐 게 없으면 올리지 않음)
        public bool Uploaded;

        //== 읽지 못한 다른 기기 파일 수(동기화 비밀번호가 다르거나 없음, 더 새 버전, 받기 실패)
        public int Unreadable;

        #endregion

        #region Properties

        public Kind Status { get; private set; }

        #endregion

        #region Public API

        public static DriveSyncResult Of(Kind status)
        {
            return new DriveSyncResult { Status = status };
        }

        public static DriveSyncResult Completed(int devices, int changes, bool uploaded, int unreadable)
        {
            return new DriveSyncResult { Status = Kind.Completed, Devices = devices, Changes = changes, Uploaded = uploaded, Unreadable = unreadable };
        }

        public override string ToString()
        {
            if (Status != Kind.Completed)
            {
                return Status.ToString();
            }

            return $"기기 {Devices}, 바뀜 {Changes}, 올림 {Uploaded}, 못 읽음 {Unreadable}";
        }

        #endregion
    }
}
