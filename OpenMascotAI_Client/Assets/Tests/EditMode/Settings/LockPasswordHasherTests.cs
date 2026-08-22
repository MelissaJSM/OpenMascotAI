using System;
using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    /// <summary>
    /// LockPasswordHasher — 원본 LockController.Security Helpers의 포맷을 고정한다:
    /// 솔트 = 무작위 byte[](저장은 Base64), 해시 = SHA256(salt ‖ UTF8(pw)) byte[](저장은 Base64).
    /// </summary>
    public class LockPasswordHasherTests
    {
        [Test]
        public void GenerateSalt_ReturnsRequestedSize_AndDistinct()
        {
            var a = LockPasswordHasher.GenerateSalt(16);
            var b = LockPasswordHasher.GenerateSalt(16);
            Assert.That(a.Length, Is.EqualTo(16));
            Assert.That(b.Length, Is.EqualTo(16));
            Assert.That(a, Is.Not.EqualTo(b));
        }

        [Test]
        public void ComputeHash_IsDeterministicPerSalt_AndSaltSensitive()
        {
            var salt = LockPasswordHasher.GenerateSalt(16);
            var h1 = LockPasswordHasher.ComputeHash("3545", salt);
            var h2 = LockPasswordHasher.ComputeHash("3545", salt);
            Assert.That(h1.Length, Is.EqualTo(32));                       // SHA256
            Assert.That(h1, Is.EqualTo(h2));
            Assert.That(h1, Is.Not.EqualTo(LockPasswordHasher.ComputeHash("3545", LockPasswordHasher.GenerateSalt(16))));
        }

        [Test]
        public void Verify_MatchesOnlyCorrectPassword_OnBase64Stored()
        {
            var salt   = LockPasswordHasher.GenerateSalt(16);
            var salt64 = Convert.ToBase64String(salt);
            var hash64 = Convert.ToBase64String(LockPasswordHasher.ComputeHash("secret", salt));
            Assert.That(LockPasswordHasher.Verify("secret", salt64, hash64), Is.True);
            Assert.That(LockPasswordHasher.Verify("Secret", salt64, hash64), Is.False);
            Assert.That(LockPasswordHasher.Verify("",       salt64, hash64), Is.False);
            // 손상된 저장값(Base64 아님)은 예외 없이 false — 원본 VerifyPassword의 catch 경로
            Assert.That(LockPasswordHasher.Verify("secret", "not-base64!", hash64), Is.False);
        }

        [Test]
        public void FixedTimeEquals_HandlesLengthMismatchAndNull()
        {
            Assert.That(LockPasswordHasher.FixedTimeEquals(new byte[] { 1, 2, 3 }, new byte[] { 1, 2, 3, 4 }), Is.False);
            Assert.That(LockPasswordHasher.FixedTimeEquals(new byte[] { 1, 2, 3 }, new byte[] { 1, 2, 3 }), Is.True);
            Assert.That(LockPasswordHasher.FixedTimeEquals(new byte[] { 1, 2, 3 }, new byte[] { 1, 2, 4 }), Is.False);
            Assert.That(LockPasswordHasher.FixedTimeEquals(null, new byte[0]), Is.False);
        }

        [Test]
        public void DefaultPassword_IsLegacyValue()
            => Assert.That(LockPasswordHasher.DefaultPassword, Is.EqualTo("3545"));
    }
}
