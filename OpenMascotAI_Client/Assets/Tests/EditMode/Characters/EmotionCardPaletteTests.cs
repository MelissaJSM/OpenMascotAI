using NUnit.Framework;
using OpenMascotAI.Characters;
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>
    /// 감정 카드 테두리 색(스펙 2026-09-16 §4.2). 색을 직접 들고 있지 않고 UiTheme 토큰만
    /// 가리켜야 한다 — 테마를 바꾸면 카드도 따라와야 하기 때문.
    /// </summary>
    public class EmotionCardPaletteTests
    {
        [Test]
        public void EverySlotMapsToItsThemeToken()
        {
            Assert.AreEqual(UiTheme.EmotionIdle,    EmotionCardPalette.BorderFor(EmotionImageSlots.Idle));
            Assert.AreEqual(UiTheme.EmotionHappy,   EmotionCardPalette.BorderFor(EmotionImageSlots.Happy));
            Assert.AreEqual(UiTheme.EmotionSad,     EmotionCardPalette.BorderFor(EmotionImageSlots.Sad));
            Assert.AreEqual(UiTheme.EmotionAngry,   EmotionCardPalette.BorderFor(EmotionImageSlots.Angry));
            Assert.AreEqual(UiTheme.EmotionLoading, EmotionCardPalette.BorderFor(EmotionImageSlots.Loading));
        }

        [Test]
        public void EverySlotInAllHasAColor()
        {
            // 슬롯이 늘어나면 이 테스트가 먼저 깨져야 한다(색 없는 슬롯이 조용히 Idle로 떨어지지 않게).
            foreach (var slot in EmotionImageSlots.All)
                Assert.AreNotEqual(default(UnityEngine.Color), EmotionCardPalette.BorderFor(slot), slot);
        }

        [Test]
        public void UnknownOrEmptySlotFallsBackToIdle()
        {
            Assert.AreEqual(UiTheme.EmotionIdle, EmotionCardPalette.BorderFor(null));
            Assert.AreEqual(UiTheme.EmotionIdle, EmotionCardPalette.BorderFor(""));
            Assert.AreEqual(UiTheme.EmotionIdle, EmotionCardPalette.BorderFor("Excited"));
            // 슬롯 상수는 항상 정규형으로 전달된다(EmotionImageSlots.SlotFor의 산출물) — 정확 일치만 인정.
            Assert.AreEqual(UiTheme.EmotionIdle, EmotionCardPalette.BorderFor("happy"));
        }

        [Test]
        public void SlotForEmotionStringReachesTheRightColor()
        {
            // 서버가 보내는 감정 문자열 → 슬롯 → 색까지 한 번에 확인(실제 호출 경로).
            Assert.AreEqual(UiTheme.EmotionSad,   EmotionCardPalette.BorderFor(EmotionImageSlots.SlotFor("fear")));
            Assert.AreEqual(UiTheme.EmotionHappy, EmotionCardPalette.BorderFor(EmotionImageSlots.SlotFor("tender")));
            Assert.AreEqual(UiTheme.EmotionIdle,  EmotionCardPalette.BorderFor(EmotionImageSlots.SlotFor("surprise")));
        }
    }
}
