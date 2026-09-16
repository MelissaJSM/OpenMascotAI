using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Tests.Layout
{
    public class GuideSourceTests
    {
        [Test]
        public void DocUrl_Korean_PointsAtKoManual()
        {
            Assert.That(GuideSource.DocUrlFor("ko"),
                Is.EqualTo("https://raw.githubusercontent.com/MelissaJSM/OpenMascotAI/main/docs/manual/ko/client/guide.md"));
        }

        [Test]
        public void DocUrl_English_PointsAtEnManual()
        {
            Assert.That(GuideSource.DocUrlFor("en"),
                Is.EqualTo("https://raw.githubusercontent.com/MelissaJSM/OpenMascotAI/main/docs/manual/en/client/guide.md"));
        }

        [Test]
        public void DocUrl_UnknownLanguage_FallsBackToKorean()
        {
            // 언어 값이 비었거나 모르는 값이면 한국어를 준다 — 빈 화면보다 낫다.
            Assert.That(GuideSource.DocUrlFor(null), Is.EqualTo(GuideSource.DocUrlFor("ko")));
            Assert.That(GuideSource.DocUrlFor(""), Is.EqualTo(GuideSource.DocUrlFor("ko")));
            Assert.That(GuideSource.DocUrlFor("fr"), Is.EqualTo(GuideSource.DocUrlFor("ko")));
        }

        [Test]
        public void CacheFile_IsPerLanguage()
        {
            // 언어를 바꿨을 때 옛 언어의 캐시가 보이면 안 된다.
            Assert.That(GuideSource.CacheFileFor("ko"), Is.EqualTo("guide_cache_ko.md"));
            Assert.That(GuideSource.CacheFileFor("en"), Is.EqualTo("guide_cache_en.md"));
            Assert.That(GuideSource.CacheFileFor("ko"), Is.Not.EqualTo(GuideSource.CacheFileFor("en")));
        }

        [Test]
        public void CacheFile_UnknownLanguage_FallsBackToKorean()
        {
            Assert.That(GuideSource.CacheFileFor("fr"), Is.EqualTo("guide_cache_ko.md"));
        }

        [Test]
        public void SiteUrl_IsThePublishedManual()
        {
            // 브라우저로 열어 줄 주소 — 앱 안에서 못 읽을 때 안내에 쓴다.
            Assert.That(GuideSource.SiteUrlFor("ko"), Is.EqualTo("https://melissa-industry.gitbook.io/openmascotai"));
            Assert.That(GuideSource.SiteUrlFor("en"), Is.EqualTo("https://melissa-industry.gitbook.io/openmascotai/en"));
        }
    }
}
