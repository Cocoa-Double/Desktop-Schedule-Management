using System;
using DesktopSchedule.Core.Secret;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Secret
{
    public class SecretLockTests
    {
        private const int FastIterations = 1000;

        [Test]
        public void Unlock_RightPassword_SameKey()
        {
            SecretRecord record = SecretLock.Create("correct horse", out byte[] key, FastIterations);
            Assert.IsTrue(SecretLock.TryUnlock(record, "correct horse", out byte[] again));
            CollectionAssert.AreEqual(key, again);
            Assert.AreEqual(SecretLock.KeyLength, key.Length);
        }

        [Test]
        public void Unlock_WrongPassword_Fails()
        {
            SecretRecord record = SecretLock.Create("correct horse", out _, FastIterations);
            Assert.IsFalse(SecretLock.TryUnlock(record, "correct horsE", out byte[] key));
            Assert.IsNull(key);
        }

        [Test]
        public void Record_HasNoPasswordOrKey()
        {
            SecretRecord record = SecretLock.Create("correct horse", out byte[] key, FastIterations);
            string keyText = Convert.ToBase64String(key);
            Assert.AreNotEqual(keyText, record.Verifier);
            Assert.IsFalse(record.Verifier.Contains("correct"));
        }

        [Test]
        public void SamePassword_DifferentSalt_DifferentKey()
        {
            SecretLock.Create("correct horse", out byte[] a, FastIterations);
            SecretLock.Create("correct horse", out byte[] b, FastIterations);
            Assert.AreNotEqual(Convert.ToBase64String(a), Convert.ToBase64String(b));
        }

        [Test]
        public void ShortPassword_Rejected()
        {
            Assert.IsFalse(SecretLock.IsAcceptable("12345"));
            Assert.Throws<ArgumentException>(() => SecretLock.Create("12345", out _, FastIterations));
        }

        [Test]
        public void BrokenRecord_Fails()
        {
            Assert.IsFalse(SecretLock.TryUnlock(new SecretRecord { Salt = "!!", Verifier = "x", Iterations = 1 }, "abcdef", out _));
            Assert.IsFalse(SecretLock.TryUnlock(null, "abcdef", out _));
        }
    }
}
