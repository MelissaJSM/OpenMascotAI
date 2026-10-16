using NUnit.Framework;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Characters.Tests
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
            Assert.AreEqual("생각 중", EmotionImageSlots.Label("Loading"), "표정·모션 창과 같은 이름(스펙 2026-10-16 character-app-ui §3-1)");
            Assert.AreEqual("X", EmotionImageSlots.Label("X"));
            Assert.AreEqual("", EmotionImageSlots.Label(null));
        }

        [Test]
        public void RawLabel_StaysKoreanInEnglish_LabelTranslates()
        {
            try
            {
                Loc.Init(Loc.English, "{\"entries\":[{\"ko\":\"기쁨\",\"en\":\"Happy\",\"ctx\":\"\"}]}");   // loc-ignore — 테스트 표
                Assert.AreEqual("Happy", EmotionImageSlots.Label("Happy"));
                Assert.AreEqual("기쁨", EmotionImageSlots.RawLabel("Happy"), "베이커는 원문을 굽는다");
                Assert.AreEqual("X", EmotionImageSlots.RawLabel("X"));
            }
            finally { Loc.ResetForTests(); }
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
