using System;

namespace DesktopSchedule.Data.Backup
{
    /// <summary>
    /// 백업 파일 하나의 정보(목록 표시용). 내용은 읽지 않고 파일 이름과 시각만 담는다.
    /// </summary>
    public readonly struct BackupInfo
    {
        public readonly string Path;

        public readonly DateTime CreatedAt;

        //== 자동 백업인지(하루 한 번, 오래된 것은 지운다)
        public readonly bool IsAuto;

        public BackupInfo(string path, DateTime createdAt, bool isAuto)
        {
            Path = path;
            CreatedAt = createdAt;
            IsAuto = isAuto;
        }
    }
}
