using DesktopSchedule.Core.Google;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Google
{
    public class GoogleClientSetupTests
    {
        private const string Id = "123456789012-abc123def456.apps.googleusercontent.com";

        [TestCase(Id, true)]
        [TestCase("123-abc.apps.googleusercontent.com", true)]
        [TestCase("abc.apps.googleusercontent.com", false)]
        [TestCase("123-abc.apps.googleusercontent.com.evil", false)]
        [TestCase(" 123-abc.apps.googleusercontent.com", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void IsValidClientId(string id, bool expected)
        {
            Assert.AreEqual(expected, GoogleClientSetup.IsValidClientId(id));
        }

        [Test]
        public void ExtractClientId_FindsIdInsideDownloadedJson()
        {
            string json = "{\"installed\":{\"client_id\":\"123456789012-ABC123def456.apps.googleusercontent.com\",\"project_id\":\"neko\"}}";
            Assert.AreEqual(Id, GoogleClientSetup.ExtractClientId(json));
            Assert.AreEqual(Id, GoogleClientSetup.ExtractClientId("  " + Id + "\n"));
            Assert.IsNull(GoogleClientSetup.ExtractClientId("hello"));
        }

        [Test]
        public void SetupLink_RoundTrip()
        {
            string link = GoogleClientSetup.BuildSetupLink(Id);
            StringAssert.StartsWith("personal.cocoa.nekoschedule://setup?client_id=", link);
            Assert.IsTrue(GoogleClientSetup.TryParseSetupLink(link, out string parsed));
            Assert.AreEqual(Id, parsed);
        }

        [TestCase("personal.cocoa.nekoschedule://setup?client_id=not-an-id")]
        [TestCase("personal.cocoa.nekoschedule://other?client_id=123-abc.apps.googleusercontent.com")]
        [TestCase("evil://setup?client_id=123-abc.apps.googleusercontent.com")]
        [TestCase("personal.cocoa.nekoschedule://setup")]
        public void SetupLink_RejectsOthers(string url)
        {
            Assert.IsFalse(GoogleClientSetup.TryParseSetupLink(url, out _));
        }

        [Test]
        public void Redirect_OnlyOAuthPath()
        {
            string scheme = GoogleClientSetup.AppScheme;
            Assert.AreEqual("personal.cocoa.nekoschedule:/oauth2redirect", GoogleClientSetup.RedirectUriFor(scheme));
            Assert.IsTrue(GoogleClientSetup.IsRedirect("personal.cocoa.nekoschedule:/oauth2redirect?code=1&state=2", scheme));
            Assert.IsFalse(GoogleClientSetup.IsRedirect(GoogleClientSetup.BuildSetupLink(Id), scheme), "설정 링크는 로그인 응답이 아니다");
            Assert.IsFalse(GoogleClientSetup.IsRedirect("other:/oauth2redirect?code=1", scheme));
        }

        [Test]
        public void ReversedClientScheme()
        {
            Assert.AreEqual("com.googleusercontent.apps.123-abc", GoogleClientSetup.ReversedClientScheme("123-abc.apps.googleusercontent.com"));
            Assert.IsNull(GoogleClientSetup.ReversedClientScheme("nope"));
        }

        [Test]
        public void Abbreviate_HidesMostOfId()
        {
            Assert.AreEqual("123456…", GoogleClientSetup.Abbreviate(Id));
        }
    }
}
