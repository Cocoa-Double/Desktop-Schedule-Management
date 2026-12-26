using System;
using DesktopSchedule.Core.Secret;
using DesktopSchedule.Core.Sync;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Sync
{
    public class SyncEnvelopeTests
    {
        #region Tests

        [Test]
        public void BuildThenParse_RoundTrips()
        {
            byte[] salt = { 1, 2, 3, 4 };
            byte[] sealedData = { 9, 8, 7 };

            string text = SyncEnvelope.Build(salt, 1000, sealedData);

            Assert.IsTrue(SyncEnvelope.IsSealed(text));
            Assert.IsTrue(SyncEnvelope.TryParse(text, out byte[] s, out int iterations, out byte[] data));
            Assert.AreEqual(Convert.ToBase64String(salt), Convert.ToBase64String(s));
            Assert.AreEqual(1000, iterations);
            Assert.AreEqual(Convert.ToBase64String(sealedData), Convert.ToBase64String(data));
        }

        [Test]
        public void TryParse_RejectsPlainJsonAndBrokenText()
        {
            Assert.IsFalse(SyncEnvelope.IsSealed("{\"Version\":1}"));
            Assert.IsFalse(SyncEnvelope.TryParse("{\"Version\":1}", out _, out _, out _));
            Assert.IsFalse(SyncEnvelope.TryParse("DSSYNC1\nAQID\n1000", out _, out _, out _));
            Assert.IsFalse(SyncEnvelope.TryParse("DSSYNC1\n!!!\n1000\nAQID", out _, out _, out _));
            Assert.IsFalse(SyncEnvelope.TryParse("DSSYNC1\nAQID\n-5\nAQID", out _, out _, out _));
            Assert.IsFalse(SyncEnvelope.TryParse("DSSYNC1\nAQID\n999999999\nAQID", out _, out _, out _));
        }

        [Test]
        public void TryParse_AcceptsWindowsLineEnds()
        {
            Assert.IsTrue(SyncEnvelope.TryParse("DSSYNC1\r\nAQID\r\n10\r\nBAUG", out byte[] salt, out int iterations, out _));
            Assert.AreEqual(3, salt.Length);
            Assert.AreEqual(10, iterations);
        }

        [Test]
        public void DeriveKey_SamePasswordAndSalt_GivesSameKey()
        {
            byte[] salt = SecretLock.NewSalt();

            byte[] a = SecretLock.DeriveKey("sync-pass", salt, 1000);
            byte[] b = SecretLock.DeriveKey("sync-pass", salt, 1000);
            byte[] other = SecretLock.DeriveKey("sync-pass2", salt, 1000);

            Assert.AreEqual(32, a.Length);
            Assert.AreEqual(Convert.ToBase64String(a), Convert.ToBase64String(b));
            Assert.AreNotEqual(Convert.ToBase64String(a), Convert.ToBase64String(other));
        }

        #endregion
    }
}
