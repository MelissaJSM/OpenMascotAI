using NUnit.Framework;

namespace OpenMascotAI.Settings.Tests
{
    public class UiLanguageModelTests
    {
        [TestCase("ko", false, "ko")]
        [TestCase("en", true, "en")]
        [TestCase("", true, "ko")]
        [TestCase("", false, "en")]
        [TestCase(null, false, "en")]
        [TestCase("ja", false, "ko")]
        public void Resolve_SavedWins_EmptyFollowsOs_UnknownIsKorean(string saved, bool osKorean, string expected)
        {
            Assert.That(UiLanguageModel.Resolve(saved, osKorean), Is.EqualTo(expected));
        }

        [Test]
        public void NeedsPersist_OnlyWhenUndecided()
        {
            Assert.That(UiLanguageModel.NeedsPersist(""), Is.True);
            Assert.That(UiLanguageModel.NeedsPersist(null), Is.True);
            Assert.That(UiLanguageModel.NeedsPersist("ko"), Is.False);
        }

        [Test]
        public void DropdownIndex_RoundTrips()
        {
            Assert.That(UiLanguageModel.IndexOf("en"), Is.EqualTo(1));
            Assert.That(UiLanguageModel.IndexOf("ko"), Is.EqualTo(0));
            Assert.That(UiLanguageModel.IndexOf(""), Is.EqualTo(0));
            Assert.That(UiLanguageModel.FromIndex(1), Is.EqualTo("en"));
            Assert.That(UiLanguageModel.FromIndex(0), Is.EqualTo("ko"));
            Assert.That(UiLanguageModel.FromIndex(5), Is.EqualTo("ko"));
        }
    }
}
