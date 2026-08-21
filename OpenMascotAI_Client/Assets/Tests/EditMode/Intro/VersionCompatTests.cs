using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    /// <summary>클라이언트↔서버 버전 호환 판정(스펙 서버 업데이트 §4) — major.minor 불일치만 경고, patch 차이는 호환.</summary>
    public class VersionCompatTests
    {
        [Test] public void Judge_Match() => Assert.AreEqual(VersionCompatLevel.Match, VersionCompat.Judge("1.2.5", "1.2.5"));
        [Test] public void Judge_PatchDiff_IsCompatible() => Assert.AreEqual(VersionCompatLevel.PatchDiff, VersionCompat.Judge("1.2.6", "1.2.5"));
        [Test] public void Judge_MinorOrMajorDiff_IsMismatch()
        {
            Assert.AreEqual(VersionCompatLevel.Mismatch, VersionCompat.Judge("1.3.0", "1.2.9"));
            Assert.AreEqual(VersionCompatLevel.Mismatch, VersionCompat.Judge("2.0.0", "1.9.9"));
        }
        [Test] public void Judge_Unknown_WhenServerVersionMissing()
        {
            Assert.AreEqual(VersionCompatLevel.Unknown, VersionCompat.Judge("1.2.5", null));
            Assert.AreEqual(VersionCompatLevel.Unknown, VersionCompat.Judge("1.2.5", "dev"));
        }
        [Test] public void StatusSuffix_Texts()
        {
            Assert.AreEqual("", VersionCompat.StatusSuffix(VersionCompatLevel.Match, "1.2.5", "1.2.5"));
            Assert.AreEqual("", VersionCompat.StatusSuffix(VersionCompatLevel.PatchDiff, "1.2.6", "1.2.5"));
            Assert.AreEqual(" · 서버 v1.2.5 ≠ 클라 v1.3.0 — 서버 PC에서 업데이트하세요", VersionCompat.StatusSuffix(VersionCompatLevel.Mismatch, "1.3.0", "1.2.5"));
            Assert.AreEqual(" · 서버 버전 확인 불가(구버전 서버)", VersionCompat.StatusSuffix(VersionCompatLevel.Unknown, "1.3.0", ""));
        }
    }
}
