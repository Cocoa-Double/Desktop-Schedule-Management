using System.IO;
using DesktopSchedule.Core.Common;
using NUnit.Framework;

namespace DesktopSchedule.Tests
{
    /// <summary>
    /// 이 어셈블리의 모든 테스트 전에 화면 글을 CSV 의 한국어 열로 맞춥니다.
    /// </summary>
    /// <remarks>
    /// Core 의 글(단계 이름, 빈 제목, 빠른 입력 미리보기)은 Texts 로 찾으므로, 공급자가 없으면 키가 그대로 나옵니다.
    /// 테스트는 한국어 결과를 확인하므로 앱과 같은 원본(Assets/Localization/UI.csv)의 ko 열을 넣습니다.
    /// 에디터에서 테스트를 돌리면 현재 폴더가 프로젝트 폴더입니다.
    /// </remarks>
    [SetUpFixture]
    public sealed class KoreanTextsSetUp
    {
        #region Constants

        public const string CsvPath = "Assets/Localization/UI.csv";

        #endregion

        #region Public API

        public static CsvTable LoadCsv()
        {
            return CsvTable.Parse(File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), CsvPath)));
        }

        [OneTimeSetUp]
        public void SetUp()
        {
            Texts.SetSource(DictionaryTextSource.FromCsv(LoadCsv(), "ko"));
        }

        [OneTimeTearDown]
        public void TearDown()
        {
            Texts.SetSource(null);
        }

        #endregion
    }
}
