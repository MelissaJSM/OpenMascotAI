using NUnit.Framework;

namespace ProjectLucia.Characters.Tests
{
    public class EmotionImageSlotsTests
    {
        [Test]
        public void All_IsFiveInBuiltInOrder()
        {
            CollectionAssert.AreEqual(new[] { "Idle", "Happy", "Sad", "Angry", "Loading" }, EmotionImageSlots.All);
            Assert.AreEqual(0, EmotionImageSlots.BuiltInIndex(EmotionImageSlots.Idle));
            Assert.AreEqual(4, EmotionImageSlots.BuiltInIndex(EmotionImageSlots.Loading));
            Assert.AreEqual(-1, EmotionImageSlots.BuiltInIndex("Nope"));
            Assert.AreEqual(-1, EmotionImageSlots.BuiltInIndex(null));
            Assert.AreEqual(-1, EmotionImageSlots.BuiltInIndex("idle"), "슬롯 이름은 대소문자 구분(정규형만)");
            Assert.IsTrue(EmotionImageSlots.IsValid("Sad"));
            Assert.IsFalse(EmotionImageSlots.IsValid(""));
        }

        [Test]
        public void Label_Korean_UnknownEchoesSlot()
        {
            Assert.AreEqual("평상", EmotionImageSlots.Label("Idle"));
            Assert.AreEqual("기쁨", EmotionImageSlots.Label("Happy"));
            Assert.AreEqual("슬픔", EmotionImageSlots.Label("Sad"));
            Assert.AreEqual("화남", EmotionImageSlots.Label("Angry"));
            Assert.AreEqual("생각중", EmotionImageSlots.Label("Loading"));
            Assert.AreEqual("X", EmotionImageSlots.Label("X"));
            Assert.AreEqual("", EmotionImageSlots.Label(null));
        }

        // 구 EmotialController.EmotionMapBalloon + LogController.EmotionProfile 통합 대응표
        [TestCase("Angry", "Angry")]
        [TestCase("angry", "Angry")]
        [TestCase(" ANGRY ", "Angry")]
        [TestCase("Fear", "Sad")]
        [TestCase("Sad", "Sad")]
        [TestCase("Happy", "Happy")]
        [TestCase("Tender", "Happy")]
        [TestCase("Loading", "Loading")]
        [TestCase("Idle", "Idle")]
        [TestCase("Neutral", "Idle")]
        [TestCase("Surprise", "Idle")]
        [TestCase("whatever", "Idle")]
        [TestCase("", "Idle")]
        [TestCase("   ", "Idle")]
        [TestCase(null, "Idle")]
        public void SlotFor_MapsEmotionStrings(string emotion, string expected)
            => Assert.AreEqual(expected, EmotionImageSlots.SlotFor(emotion));

        [Test]
        public void ChatSlotFor_FoldsLoadingIntoIdle()
        {
            Assert.AreEqual("Idle", EmotionImageSlots.ChatSlotFor("Loading"));
            Assert.AreEqual("Happy", EmotionImageSlots.ChatSlotFor("tender"));
            Assert.AreEqual("Idle", EmotionImageSlots.ChatSlotFor(null));
        }
    }
}
