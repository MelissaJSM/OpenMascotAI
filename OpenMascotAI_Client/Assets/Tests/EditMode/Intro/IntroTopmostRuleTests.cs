using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    /// <summary>
    /// 인트로 창의 최상위 판정(K3 검토) — 인트로는 최상위 전체 화면이라 [변경 내용 보기]로 연 브라우저가 그 아래 깔려 읽을 수 없었다.
    /// 링크를 누르면 최상위를 내리고, 질문에 답하면 되돌린다. 바뀌었을 때만 true를 돌려 호출부가 창에 한 번만 적용하게 한다.
    /// </summary>
    public class IntroTopmostRuleTests
    {
        [Test]
        public void StartsTopmost()
            => Assert.IsTrue(new IntroTopmostRule().Topmost);

        [Test]
        public void NotesOpened_LowersTopmost_Once()
        {
            var r = new IntroTopmostRule();
            Assert.IsTrue(r.OnNotesOpened(), "처음 누르면 바뀐다");
            Assert.IsFalse(r.Topmost, "브라우저가 위로 올라오게 최상위를 내린다");
            Assert.IsFalse(r.OnNotesOpened(), "다시 눌러도 이미 내려가 있다");
            Assert.IsFalse(r.Topmost);
        }

        [Test]
        public void Answered_RestoresTopmost_Once()
        {
            var r = new IntroTopmostRule();
            r.OnNotesOpened();
            Assert.IsTrue(r.OnPromptAnswered(), "결정 뒤 되돌린다");
            Assert.IsTrue(r.Topmost);
            Assert.IsFalse(r.OnPromptAnswered(), "이미 최상위면 할 일이 없다");
        }

        [Test]
        public void AnsweredWithoutOpeningNotes_ChangesNothing()
        {
            var r = new IntroTopmostRule();
            Assert.IsFalse(r.OnPromptAnswered());
            Assert.IsTrue(r.Topmost);
        }

        [Test]
        public void NextPrompt_CanLowerAgain()
        {
            // 업데이트 질문 뒤 검증 불가 질문이 이어질 수 있다 — 거기서도 링크를 누르면 다시 내린다.
            var r = new IntroTopmostRule();
            r.OnNotesOpened();
            r.OnPromptAnswered();
            Assert.IsTrue(r.OnNotesOpened());
            Assert.IsFalse(r.Topmost);
        }
    }
}
