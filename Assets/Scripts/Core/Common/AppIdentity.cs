namespace DesktopSchedule.Core.Common
{
    /// <summary>
    /// 앱 이름과, 이름을 바꾸기 전 이름. 화면·파일·폴더에 보이는 이름은 여기서 가져옵니다.
    /// </summary>
    /// <remarks>
    /// <para>앱 이름은 Neko Schedule 입니다(예전 이름 Desktop Schedule). 제품 이름(Player Settings productName)도 같고 회사 이름은 Cocoa(예전 DefaultCompany)이며, 에디터의 ProjectIdentity 가 맞춰 둡니다.</para>
    /// <para>
    /// 이름을 바꾸지 않는 것: 코드 네임스페이스(DesktopSchedule.*), 암호화에 쓰는 문자열(SyncCipher·SecretVault 등 — 바꾸면 저장된 파일을 못 엶),
    /// .ics UID 앞부분 desktop-schedule-(이미 보낸 일정과 같은 일정으로 알아보게). 옛 이름의 저장 폴더·문서 폴더·자동 실행 값은 PC 앱이 처음 켜질 때 옮깁니다(App/LegacyDataMigration).
    /// </para>
    /// </remarks>
    public static class AppIdentity
    {
        /// <summary>화면에 보이는 앱 이름.</summary>
        public const string Name = "Neko Schedule";

        /// <summary>회사 이름(Player Settings companyName). 저장 폴더 LocalLow\회사\제품 이름 과 PlayerPrefs 레지스트리 경로에 쓰입니다.</summary>
        public const string CompanyName = "Cocoa";

        /// <summary>예전 회사 이름(Unity 기본값).</summary>
        public const string LegacyCompanyName = "DefaultCompany";

        /// <summary>문서 폴더 아래 백업·내보내기 폴더 이름.</summary>
        public const string DocumentsFolderName = Name;

        /// <summary>예전 문서 폴더 이름.</summary>
        public const string LegacyDocumentsFolderName = "Desktop Schedule";

        /// <summary>예전 제품 이름(저장 폴더·PlayerPrefs·자동 실행 값 이름에 쓰였음).</summary>
        public const string LegacyProductName = "Desktop-Schedule-Management";
    }
}
