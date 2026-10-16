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
            // 스펙 2026-10-16 character-app-ui §3-5 — 해요체, '클라' 대신 '캐릭터 앱'(캐릭터 앱 C3)
            Assert.AreEqual(" · 버전이 달라요(서버 v1.2.5 · 캐릭터 앱 v1.3.0) — 서버 PC에서 서버를 업데이트해 주세요", VersionCompat.StatusSuffix(VersionCompatLevel.Mismatch, "1.3.0", "1.2.5"));
            Assert.AreEqual(" · 서버 버전을 알 수 없어요(오래된 서버)", VersionCompat.StatusSuffix(VersionCompatLevel.Unknown, "1.3.0", ""));
        }

        // ── 어느 쪽이 낮은지에 따라 안내(A8 #14) — 클라가 낮은데 "서버 PC에서 업데이트하세요"라고 하던 문구 ──

        [Test] public void StatusSuffix_ClientOlder_AsksToUpdateClient()
            => Assert.AreEqual(" · 버전이 달라요(서버 v1.3.0 · 캐릭터 앱 v1.2.5) — '업데이트' 탭에서 앱을 업데이트해 주세요",
                VersionCompat.StatusSuffix(VersionCompatLevel.Mismatch, "1.2.5", "1.3.0"));

        [Test] public void ServerIsOlder_ComparesFullVersion()
        {
            Assert.IsTrue(VersionCompat.ServerIsOlder("1.3.0", "1.2.9"));
            Assert.IsFalse(VersionCompat.ServerIsOlder("1.2.5", "1.3.0"));
            Assert.IsFalse(VersionCompat.ServerIsOlder("1.2.5", "dev"), "모르면 서버가 낮다고 하지 않는다");
        }

        [Test] public void MismatchNotice_ServerOlder()
            => Assert.AreEqual("서버(v1.2.9)가 이 앱(v1.3.0)보다 오래된 버전이에요. 서버 PC에서 서버를 업데이트해 주세요.",
                VersionCompat.MismatchNotice("1.3.0", "1.2.9"));

        [Test] public void MismatchNotice_ClientOlder()
            => Assert.AreEqual("이 앱(v1.2.5)이 서버(v1.3.0)보다 오래된 버전이에요. 설정의 업데이트 탭에서 앱을 업데이트해 주세요.",
                VersionCompat.MismatchNotice("1.2.5", "1.3.0"));

        [Test] public void MismatchNotice_EmptyWhenNotAMismatch()
        {
            Assert.AreEqual("", VersionCompat.MismatchNotice("1.2.5", "1.2.6"), "patch 차이는 호환");
            Assert.AreEqual("", VersionCompat.MismatchNotice("1.2.5", null), "서버 버전 모름");
        }

        [Test] public void MismatchNotice_HasNoPersonName()
        {
            foreach (var t in new[] { VersionCompat.MismatchNotice("1.3.0", "1.2.9"), VersionCompat.MismatchNotice("1.2.5", "1.3.0") })
            {
                StringAssert.DoesNotContain("멜리사", t);
                StringAssert.DoesNotContain("루시아", t);
            }
        }
    }
}
