using NUnit.Framework;

namespace OpenMascotAI.Characters.Tests
{
    public class CharacterAutoMapperTests
    {
        static Model3Info Standard() => Model3Reader.FromJson(Model3ReaderTests.StandardJson);

        [Test]
        public void Standard_UsesModel3Groups_HitAreas_AndNameHeuristics()
        {
            var files = new[] { "Hiyori.model3.json", "expressions/smile.exp3.json", "expressions/angry.exp3.json",
                "motions/idle_01.motion3.json", "motions/idle_02.motion3.json", "motions/tap_01.motion3.json", "motions/head_01.motion3.json" };
            var m = CharacterAutoMapper.Build(Standard(), "Hiyori.model3.json", files, "Hiyori");
            Assert.AreEqual("Hiyori", m.displayName);
            Assert.AreEqual("expressions/smile.exp3.json", m.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("expressions/angry.exp3.json", m.ExpressionFor(EmotionSlots.Angry));
            Assert.AreEqual("", m.ExpressionFor(EmotionSlots.Sad));
            Assert.AreEqual("", m.ExpressionFor(EmotionSlots.Loading));
            CollectionAssert.AreEqual(new[] { "motions/idle_01.motion3.json", "motions/idle_02.motion3.json" }, m.idleMotions);
            CollectionAssert.AreEquivalent(new[] { "motions/tap_01.motion3.json", "motions/head_01.motion3.json" }, m.touchMotions);
            Assert.AreEqual(2, m.partGroups.Length);
            Assert.AreEqual("Head", m.partGroups[0].name);
            CollectionAssert.AreEqual(new[] { "HitAreaHead" }, m.partGroups[0].drawableIdPrefixes);
            CollectionAssert.AreEqual(new[] { "motions/head_01.motion3.json" }, m.partGroups[0].motions);
            Assert.AreEqual("Body", m.partGroups[1].name);
            CollectionAssert.AreEqual(new[] { "motions/tap_01.motion3.json" }, m.partGroups[1].motions);   // "TapBody" = Tap+Name 규칙
            Assert.IsFalse(m.hasLookParameters);                    // 자동 매핑은 파라미터 재정의를 만들지 않는다
        }

        [Test]
        public void LuciaStyle_NoModel3Entries_ScansFolder_AndMatchesKoreanNames()
        {
            var info = new Model3Info { Moc = "m.moc3", EyeBlinkIds = new[] { "ParamEyeLOpen" } };
            var files = new[] { "m.model3.json", "하트눈.exp3.json", "경멸.exp3.json", "빠직.exp3.json", "해킹중.exp3.json", "talk.exp3.json",
                "motion2.motion3.json", "motion1.motion3.json", "돌아가기.motion3.json" };
            var m = CharacterAutoMapper.Build(info, "m.model3.json", files, "멜리사3");
            Assert.AreEqual("하트눈.exp3.json", m.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("경멸.exp3.json", m.ExpressionFor(EmotionSlots.Sad));
            Assert.AreEqual("빠직.exp3.json", m.ExpressionFor(EmotionSlots.Angry));
            Assert.AreEqual("해킹중.exp3.json", m.ExpressionFor(EmotionSlots.Loading));
            // 그룹도 키워드도 없음 → 전체 모션이 대기, 터치 = 대기와 동일. 정렬은 서수(결정적).
            CollectionAssert.AreEqual(new[] { "motion1.motion3.json", "motion2.motion3.json", "돌아가기.motion3.json" }, m.idleMotions);
            CollectionAssert.AreEqual(m.idleMotions, m.touchMotions);
            Assert.AreEqual(0, m.partGroups.Length);
        }

        [Test]
        public void Irregular_NoKeywords_LeavesSlotsEmpty_AllMotionsIdle()
        {
            var info = new Model3Info { Moc = "m.moc3" };
            var files = new[] { "m.model3.json", "exp_a.exp3.json", "exp_b.exp3.json", "mtn_1.motion3.json" };
            var m = CharacterAutoMapper.Build(info, "m.model3.json", files, "X");
            foreach (var slot in EmotionSlots.All) Assert.AreEqual("", m.ExpressionFor(slot), slot);
            CollectionAssert.AreEqual(new[] { "mtn_1.motion3.json" }, m.idleMotions);
            CollectionAssert.AreEqual(new[] { "mtn_1.motion3.json" }, m.touchMotions);
        }

        [Test]
        public void OneFile_ClaimedByOneSlotOnly_InSlotOrder()
        {
            var info = new Model3Info { Moc = "m.moc3" };
            var files = new[] { "m.model3.json", "happy_sad.exp3.json" };   // Happy 선점 → Sad 비어야
            var m = CharacterAutoMapper.Build(info, "m.model3.json", files, "X");
            Assert.AreEqual("happy_sad.exp3.json", m.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("", m.ExpressionFor(EmotionSlots.Sad));
        }

        [Test]
        public void FilenameKeywords_SplitIdleAndTouch_WhenNoGroups()
        {
            var info = new Model3Info { Moc = "m.moc3" };
            var files = new[] { "m.model3.json", "idle_a.motion3.json", "tap_b.motion3.json", "other.motion3.json" };
            var m = CharacterAutoMapper.Build(info, "m.model3.json", files, "X");
            CollectionAssert.AreEqual(new[] { "idle_a.motion3.json" }, m.idleMotions);
            CollectionAssert.AreEqual(new[] { "tap_b.motion3.json" }, m.touchMotions);
        }

        [Test]
        public void Model3DeclaredMotionPaths_AreRebasedOntoModel3Directory()
        {
            // model3-declared paths are relative to the model3 file itself ("sub/"), not the character root.
            var info = new Model3Info { Moc = "m.moc3" };
            info.MotionGroups.Add(new Model3Info.MotionGroup { Name = "Idle", Files = { "motions/idle.motion3.json" } });
            var files = new[] { "sub/m.model3.json", "sub/motions/idle.motion3.json" };
            var m = CharacterAutoMapper.Build(info, "sub/m.model3.json", files, "X");
            CollectionAssert.AreEqual(new[] { "sub/motions/idle.motion3.json" }, m.idleMotions);   // rebased, no duplicate from folder scan
        }

        [Test]
        public void Model3ExpressionName_ParticipatesInMatching()
        {
            var info = new Model3Info { Moc = "m.moc3" };
            info.Expressions.Add(new Model3Info.Expression { Name = "기쁨", File = "e_01.exp3.json" });
            var files = new[] { "m.model3.json", "e_01.exp3.json" };
            var m = CharacterAutoMapper.Build(info, "m.model3.json", files, "X");
            Assert.AreEqual("e_01.exp3.json", m.ExpressionFor(EmotionSlots.Happy));
        }

        [Test]
        public void HitArea_WithNoMatchingMotionGroup_YieldsEmptyMotionsArray()
        {
            var info = new Model3Info { Moc = "m.moc3" };
            info.HitAreas.Add(new Model3Info.HitArea { Name = "Head", Id = "HitAreaHead" });
            var files = new[] { "m.model3.json" };
            var m = CharacterAutoMapper.Build(info, "m.model3.json", files, "X");
            Assert.AreEqual(1, m.partGroups.Length);
            Assert.AreEqual(0, m.partGroups[0].motions.Length);
        }
    }
}
