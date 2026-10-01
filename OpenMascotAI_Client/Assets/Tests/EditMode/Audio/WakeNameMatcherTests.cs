using NUnit.Framework;
using OpenMascotAI.Audio;

namespace OpenMascotAI.Audio.Tests
{
    /// <summary>
    /// 호출 활성화의 이름 판정(C11). 전에는 서버 캐릭터 이름 전체가 띄어쓰기까지 맞아야 했다("모모세 히요리") —
    /// 이제 공백을 무시하고, 이름을 이루는 2자 이상 낱말 하나만 불러도("히요리야") 호출로 본다.
    /// </summary>
    public class WakeNameMatcherTests
    {
        [Test]
        public void FullName_AtStart_IsStripped()
        {
            var m = WakeNameMatcher.Match("루시아 발렌타인, 오늘 날씨 어때", "루시아 발렌타인");
            Assert.IsTrue(m.Called);
            Assert.AreEqual("오늘 날씨 어때", m.Remainder);
            Assert.IsTrue(m.HasMessage);
        }

        [Test]
        public void FullName_IgnoresSpacing()
        {
            var m = WakeNameMatcher.Match("모모세히요리 오늘 날씨 어때", "모모세 히요리");
            Assert.IsTrue(m.Called);
            Assert.AreEqual("오늘 날씨 어때", m.Remainder);

            var m2 = WakeNameMatcher.Match("모모 세 히요리 지금 몇 시야?", "모모세 히요리");
            Assert.IsTrue(m2.Called, "음성 인식이 이름 중간에 공백을 넣어도");
            Assert.AreEqual("지금 몇 시야?", m2.Remainder);
        }

        [Test]
        public void OneWordOfTheName_IsEnough()
        {
            var m = WakeNameMatcher.Match("히요리야 오늘 뭐 해?", "모모세 히요리");
            Assert.IsTrue(m.Called);
            Assert.AreEqual("오늘 뭐 해?", m.Remainder, "부르는 말 끝(야)까지 뗀다");
            Assert.AreEqual("히요리", m.MatchedName);
        }

        [Test]
        public void SingleCharacterWord_DoesNotCount()
        {
            // "김"처럼 한 글자 낱말은 흔한 말에 섞여 있어 호출로 치지 않는다(2자 이상만).
            Assert.IsFalse(WakeNameMatcher.Match("김밥 먹을래", "김 히요리").Called);
            Assert.IsTrue(WakeNameMatcher.Match("히요리 김밥 먹을래?", "김 히요리").Called);
        }

        [Test]
        public void NameOnly_HasNoMessage()
        {
            foreach (var u in new[] { "히요리야", "히요리!", "  모모세 히요리  ", "히요리님." })
            {
                var m = WakeNameMatcher.Match(u, "모모세 히요리");
                Assert.IsTrue(m.Called, u);
                Assert.IsFalse(m.HasMessage, u + " — 이름만 부르면 보낼 말이 없다");
            }
        }

        [Test]
        public void NameAtTheEnd_IsStripped_KeepingSentencePunctuation()
        {
            var m = WakeNameMatcher.Match("오늘 날씨 어때, 히요리야?", "모모세 히요리");
            Assert.IsTrue(m.Called);
            Assert.AreEqual("오늘 날씨 어때?", m.Remainder);
        }

        [Test]
        public void NameInTheMiddle_IsKept()
        {
            // 부르는 말이 아니라 문장 속 이름 — 떼면 문장이 망가진다("오늘 랑 놀았어").
            var m = WakeNameMatcher.Match("오늘 히요리랑 놀았어", "모모세 히요리");
            Assert.IsTrue(m.Called);
            Assert.AreEqual("오늘 히요리랑 놀았어", m.Remainder);
        }

        [Test]
        public void NameFollowedByOtherParticle_AtStart_IsKept()
        {
            var m = WakeNameMatcher.Match("히요리는 오늘 뭐 했어?", "모모세 히요리");
            Assert.IsTrue(m.Called);
            Assert.AreEqual("히요리는 오늘 뭐 했어?", m.Remainder);
        }

        [Test]
        public void NotCalled_WhenNameAbsent()
        {
            var m = WakeNameMatcher.Match("오늘 날씨 어때", "모모세 히요리");
            Assert.IsFalse(m.Called);
            Assert.IsFalse(m.HasMessage);
        }

        [Test]
        public void LatinName_IsCaseInsensitive()
        {
            var m = WakeNameMatcher.Match("hiyori, play some music", "Hiyori");
            Assert.IsTrue(m.Called);
            Assert.AreEqual("play some music", m.Remainder);
        }

        [Test]
        public void LatinName_MatchesWholeWordsOnly()
        {
            // 공백을 무시하면 라틴 문자 이름이 낱말을 넘나든다("is a map" 속 "s a m") — 앞뒤가 글자가 아닌 온전한 낱말만 친다(K6 검토).
            Assert.IsFalse(WakeNameMatcher.Match("It is a map", "Sam").Called);
            Assert.IsFalse(WakeNameMatcher.Match("He is a mad man", "Sam").Called);
            Assert.IsFalse(WakeNameMatcher.Match("That's a very good idea", "Avery").Called, "낱말 안의 공백도 무시하지 않는다");
            Assert.IsFalse(WakeNameMatcher.Match("Samantha is here", "Sam").Called, "더 긴 낱말의 앞부분");

            var m = WakeNameMatcher.Match("Sam, come here", "Sam");
            Assert.IsTrue(m.Called);
            Assert.AreEqual("come here", m.Remainder);
            Assert.IsTrue(WakeNameMatcher.Match("hey sam", "Sam").Called);
        }

        [Test]
        public void LatinName_KoreanParticle_CountsAsBoundary()
        {
            // 한국어 조사는 이름에 붙여 쓴다 — 라틴 글자가 이어질 때만 낱말 중간으로 본다.
            var m = WakeNameMatcher.Match("Sam아, 이리 와", "Sam");
            Assert.IsTrue(m.Called);
            Assert.AreEqual("이리 와", m.Remainder);
        }

        [Test]
        public void LatinFullName_AnySpacingBetweenItsWords()
        {
            var m = WakeNameMatcher.Match("hatsune  miku, sing a song", "Hatsune Miku");
            Assert.IsTrue(m.Called);
            Assert.AreEqual("Hatsune Miku", m.MatchedName);
            Assert.AreEqual("sing a song", m.Remainder);
        }

        [Test]
        public void EmptyInputs_AreNotCalled()
        {
            Assert.IsFalse(WakeNameMatcher.Match(null, "히요리").Called);
            Assert.IsFalse(WakeNameMatcher.Match("", "히요리").Called);
            Assert.IsFalse(WakeNameMatcher.Match("히요리야 안녕", null).Called);
            Assert.IsFalse(WakeNameMatcher.Match("히요리야 안녕", "   ").Called);
        }

        [Test]
        public void ParticleWithoutBoundary_IsNotTreatedAsVocative()
        {
            // "히요리아니야?"의 "아"는 부르는 말끝이 아니다 — 떼지 않고 문장을 그대로 보낸다.
            var m = WakeNameMatcher.Match("히요리아니야?", "모모세 히요리");
            Assert.IsTrue(m.Called);
            Assert.AreEqual("히요리아니야?", m.Remainder);
        }
    }
}
