using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    public class DownloadMathTests
    {
        // ── URL 폴백 (구 ResolveFinalUrl의 ?download=1 규칙) ──
        [Test] public void FallbackUrl_쿼리없으면_물음표로_붙인다()
            => Assert.AreEqual("http://a/f?download=1", DownloadMath.FallbackUrl("http://a/f"));

        [Test] public void FallbackUrl_쿼리있으면_앰퍼샌드로_붙인다()
            => Assert.AreEqual("http://a/f?x=1&download=1", DownloadMath.FallbackUrl("http://a/f?x=1"));

        [Test] public void FallbackUrl_http가_아니면_그대로()
            => Assert.AreEqual("file:///C:/t/a.zip", DownloadMath.FallbackUrl("file:///C:/t/a.zip"));

        // ── 5xx 재시도 판정 (구 DownloadRoutine의 재시도 규칙: 5xx만, 최대 2회) ──
        [Test] public void ShouldRetry_500번대_첫두번은_참()
        {
            Assert.IsTrue(DownloadMath.ShouldRetry(503, 0));
            Assert.IsTrue(DownloadMath.ShouldRetry(500, 1));
        }

        [Test] public void ShouldRetry_한계도달_거짓() => Assert.IsFalse(DownloadMath.ShouldRetry(503, 2));
        [Test] public void ShouldRetry_404는_거짓() => Assert.IsFalse(DownloadMath.ShouldRetry(404, 0));

        [Test] public void BackoffSeconds_지수백오프_1초_2초()
        {
            Assert.AreEqual(1f, DownloadMath.BackoffSeconds(0));
            Assert.AreEqual(2f, DownloadMath.BackoffSeconds(1));
        }

        // ── SHA1 판정 (대소문자 무시, 빈 값은 불일치) ──
        [Test] public void Sha1Matches_대소문자_무시() => Assert.IsTrue(DownloadMath.Sha1Matches("ABC1", "abc1"));
        [Test] public void Sha1Matches_불일치() => Assert.IsFalse(DownloadMath.Sha1Matches("abc1", "abc2"));
        [Test] public void Sha1Matches_실제값이_비면_거짓() => Assert.IsFalse(DownloadMath.Sha1Matches(null, "abc1"));

        // ── 남은 시간 추정 (구 DownloadRoutine 규칙: elapsed/progress - elapsed) ──
        [Test] public void EstimateRemaining_절반진행_경과와_동일()
            => Assert.AreEqual(10f, DownloadMath.EstimateRemainingSeconds(0.5f, 10f), 0.001f);

        [Test] public void EstimateRemaining_진행0은_0()
            => Assert.AreEqual(0f, DownloadMath.EstimateRemainingSeconds(0f, 10f), 0.001f);

        [Test] public void EstimateRemaining_음수반환_없음()
            => Assert.GreaterOrEqual(DownloadMath.EstimateRemainingSeconds(0.99f, 0.1f), 0f);

        // ── 진행 메타 문자열 (승인 목업: "47% · 8초 남음") ──
        [Test] public void ProgressMeta_형식()
            => Assert.AreEqual("47% · 8초 남음", DownloadMath.ProgressMeta(0.47f, 8.2f));
    }
}
