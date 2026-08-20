using NUnit.Framework;
using OpenMascotAI.Audio;

namespace OpenMascotAI.Audio.Tests
{
    public class TranscriptFilterTests
    {
        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Clean_EmptyInput_ReturnsNull(string input)
        {
            Assert.That(TranscriptFilter.Clean(input), Is.Null);
        }

        [TestCase("[음악]")]
        [TestCase("(박수)")]
        [TestCase("[BLANK_AUDIO]")]
        public void Clean_BracketedTags_ReturnsNull(string input)
        {
            Assert.That(TranscriptFilter.Clean(input), Is.Null);
        }

        [TestCase(".....")]
        [TestCase("-- --")]
        [TestCase("♪♪♪")]
        public void Clean_NoLetters_ReturnsNull(string input)
        {
            Assert.That(TranscriptFilter.Clean(input), Is.Null);
        }

        [Test]
        public void Clean_RepetitiveHallucination_ReturnsNull()
        {
            Assert.That(TranscriptFilter.Clean("아 아 아 아 아"), Is.Null);
        }

        [Test]
        public void Clean_NormalText_ReturnsTrimmed()
        {
            Assert.That(TranscriptFilter.Clean("  안녕 루시아  "), Is.EqualTo("안녕 루시아"));
        }

        [Test]
        public void Clean_NormalTextWithSomeRepeats_Passes()
        {
            // '아'가 3회 나오지만 전체의 80% 미만이므로 통과해야 한다
            Assert.That(TranscriptFilter.Clean("아니 아니 그건 아니지"), Is.EqualTo("아니 아니 그건 아니지"));
        }

        [Test]
        public void Clean_ShortText_NotFilteredByRepetition()
        {
            // 공백 제외 5자 미만은 반복 검사 제외
            Assert.That(TranscriptFilter.Clean("네네"), Is.EqualTo("네네"));
        }
    }
}
