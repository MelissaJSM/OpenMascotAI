using NUnit.Framework;
using ProjectLucia.Layout;

namespace ProjectLucia.Layout.Tests
{
    public class CharacterMenuGateTests
    {
        [Test]
        public void OnCharacterWithNoBlockers_Opens()
        {
            Assert.IsTrue(CharacterMenuGate.ShouldOpen(
                overUi: false, onCharacter: true, pressing: false, menuOpen: false));
        }

        [Test]
        public void OverUi_DoesNotOpen()
        {
            // 설정창·팝업 위 우클릭이 캐릭터 메뉴를 띄우면 안 된다.
            Assert.IsFalse(CharacterMenuGate.ShouldOpen(
                overUi: true, onCharacter: true, pressing: false, menuOpen: false));
        }

        [Test]
        public void OffCharacter_DoesNotOpen()
        {
            // 실루엣 밖이면 바탕화면 우클릭이 그대로 통과해야 한다.
            Assert.IsFalse(CharacterMenuGate.ShouldOpen(
                overUi: false, onCharacter: false, pressing: false, menuOpen: false));
        }

        [Test]
        public void WhilePressing_DoesNotOpen()
        {
            Assert.IsFalse(CharacterMenuGate.ShouldOpen(
                overUi: false, onCharacter: true, pressing: true, menuOpen: false));
        }

        [Test]
        public void WhenMenuAlreadyOpen_DoesNotOpen()
        {
            // 닫는 것은 메뉴 자신의 몫이다. 여기서 또 열면 실행 순서에 따라 결과가 달라진다.
            Assert.IsFalse(CharacterMenuGate.ShouldOpen(
                overUi: false, onCharacter: true, pressing: false, menuOpen: true));
        }

        [Test]
        public void ExactlyOneCombinationOpens()
        {
            int opened = 0;
            for (int mask = 0; mask < 16; mask++)
            {
                bool overUi = (mask & 1) != 0;
                bool onCharacter = (mask & 2) != 0;
                bool pressing = (mask & 4) != 0;
                bool menuOpen = (mask & 8) != 0;
                if (CharacterMenuGate.ShouldOpen(overUi, onCharacter, pressing, menuOpen)) opened++;
            }
            Assert.AreEqual(1, opened, "16개 조합 중 열리는 것은 (UI밖·캐릭터위·안누름·안열림) 하나뿐이어야 한다");
        }
    }
}
