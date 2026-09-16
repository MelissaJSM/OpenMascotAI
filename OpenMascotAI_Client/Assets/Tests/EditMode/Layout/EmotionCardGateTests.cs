using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>
    /// 감정 카드 표시 판정(스펙 2026-09-16 감정 카드 표시 상태 소유권 §2.2).
    /// 이 표가 곧 카드의 전체 동작이다 — 창을 열고 닫는 것, 대화가 끝나는 것,
    /// 설정 토글이 전부 "띄워야 할 슬롯 vs 지금 떠 있는 슬롯" 비교 하나로 정해진다.
    /// </summary>
    public class EmotionCardGateTests
    {
        [Test]
        public void NothingWantedAndNothingShown_DoesNothing()
        {
            Assert.AreEqual(EmotionCardAction.None,
                EmotionCardGate.Decide(null, null, blocked: false, enabled: true));
        }

        [Test]
        public void EmotionArrives_Shows()
        {
            Assert.AreEqual(EmotionCardAction.Show,
                EmotionCardGate.Decide("happy", null, blocked: false, enabled: true));
        }

        [Test]
        public void AlreadyShowingSameSlot_DoesNothing()
        {
            // 매 프레임 재호출이 헛돌지 않아야 한다 — 같은 슬롯이면 Show를 다시 부르지 않는다
            // (부르면 등장 애니메이션이 매 프레임 되감긴다).
            Assert.AreEqual(EmotionCardAction.None,
                EmotionCardGate.Decide("happy", "happy", blocked: false, enabled: true));
        }

        [Test]
        public void EmotionChanges_ShowsTheNewSlot()
        {
            Assert.AreEqual(EmotionCardAction.Show,
                EmotionCardGate.Decide("sad", "happy", blocked: false, enabled: true));
        }

        [Test]
        public void WindowOpens_Hides()
        {
            Assert.AreEqual(EmotionCardAction.Hide,
                EmotionCardGate.Decide("happy", "happy", blocked: true, enabled: true));
        }

        [Test]
        public void WindowStaysOpen_DoesNothing()
        {
            Assert.AreEqual(EmotionCardAction.None,
                EmotionCardGate.Decide("happy", null, blocked: true, enabled: true));
        }

        [Test]
        public void WindowCloses_RestoresTheLastEmotion()
        {
            // 이 스펙의 회귀 가드. 설정창·로그창을 말풍선이 살아 있는 채로 닫으면
            // 카드가 직전 감정 그대로 돌아와야 한다(2026-09-16 사용자 실측 결함).
            Assert.AreEqual(EmotionCardAction.Show,
                EmotionCardGate.Decide("happy", null, blocked: false, enabled: true));
        }

        [Test]
        public void ConversationEnds_Hides()
        {
            // 대화 종료는 wanted를 비우는 것으로 표현된다 — 창을 닫아도 되살아나지 않는다.
            Assert.AreEqual(EmotionCardAction.Hide,
                EmotionCardGate.Decide(null, "happy", blocked: false, enabled: true));
            Assert.AreEqual(EmotionCardAction.None,
                EmotionCardGate.Decide(null, null, blocked: true, enabled: true));
        }

        [Test]
        public void SettingDisabled_HidesRegardlessOfWanted()
        {
            // 설정에서 감정 말풍선을 끄면 떠 있던 카드가 즉시 사라진다(기존엔 다음 감정까지 남았다).
            Assert.AreEqual(EmotionCardAction.Hide,
                EmotionCardGate.Decide("happy", "happy", blocked: false, enabled: false));
            Assert.AreEqual(EmotionCardAction.None,
                EmotionCardGate.Decide("happy", null, blocked: false, enabled: false));
        }

        [Test]
        public void EmptyStringCountsAsNothing()
        {
            // 슬롯 해석이 실패하면 빈 문자열이 올라온다 — null과 같게 다뤄야 Hide가 두 번 돌지 않는다.
            Assert.AreEqual(EmotionCardAction.None,
                EmotionCardGate.Decide("", "", blocked: false, enabled: true));
            Assert.AreEqual(EmotionCardAction.Hide,
                EmotionCardGate.Decide("", "happy", blocked: false, enabled: true));
            Assert.AreEqual(EmotionCardAction.Show,
                EmotionCardGate.Decide("happy", "", blocked: false, enabled: true));
        }
    }
}
