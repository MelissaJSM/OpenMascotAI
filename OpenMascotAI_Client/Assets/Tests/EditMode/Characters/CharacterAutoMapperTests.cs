using System.Linq;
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
            Assert.AreEqual(4, m.partGroups.Length);   // HitArea 2(Head/Body, 자동 Head/Body 토큰과 이름 겹침이라 안 늘어남) + 민감 그룹 보장 2(2026-09-09)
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
            Assert.AreEqual(4, m.partGroups.Length);   // HitArea 0 + 자동 그룹 4(Head/Body/Chest/LowerBody, 2026-09-09 자동 파츠 그룹 §4)
            foreach (var token in new[] { Vrm.VrmBoneGroups.Head, Vrm.VrmBoneGroups.Body, Vrm.VrmBoneGroups.Chest, Vrm.VrmBoneGroups.LowerBody })
            {
                var g = m.partGroups.First(x => x.name == token);
                CollectionAssert.AreEqual(new[] { token }, g.bones);
                Assert.AreEqual(0, g.drawableIdPrefixes.Length, token);
                Assert.AreEqual(0, g.motions.Length, token);
            }
        }

        [Test]
        public void Build_ExcludesStageTokenedClipsFromWholeBodyPools()
        {
            // 자동 생성 민감 클립(_sN_)은 Chest/LowerBody 파츠 그룹 전용 — 파일명에 "touch"가 있어도 전신 터치 풀엔 들어가지 않는다(스펙 2026-09-09 §4-1).
            var info = new Model3Info { Moc = "m.moc3" };
            var files = new[] { "m.model3.json", "oma_touch_startle.motion3.json", "oma_touch_chest_s0_flinch.motion3.json",
                "oma_touch_lower_s2_stomp_angry.motion3.json", "oma_idle_breath.motion3.json" };
            var m = CharacterAutoMapper.Build(info, "m.model3.json", files, "루시아");
            CollectionAssert.AreEqual(new[] { "oma_touch_startle.motion3.json" }, m.touchMotions);
            CollectionAssert.DoesNotContain(m.touchMotions, "oma_touch_chest_s0_flinch.motion3.json");
            CollectionAssert.DoesNotContain(m.touchMotions, "oma_touch_lower_s2_stomp_angry.motion3.json");
            CollectionAssert.AreEqual(new[] { "oma_idle_breath.motion3.json" }, m.idleMotions);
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
            Assert.AreEqual(4, m.partGroups.Length);   // HitArea 1(Head, 자동 Head 토큰과 이름 겹침) + Body/Chest/LowerBody 자동 보장 3(2026-09-09)
            Assert.AreEqual("Head", m.partGroups[0].name);
            Assert.AreEqual(0, m.partGroups[0].motions.Length);
            var body = m.partGroups.First(x => x.name == Vrm.VrmBoneGroups.Body);
            CollectionAssert.AreEqual(new[] { Vrm.VrmBoneGroups.Body }, body.bones);
            Assert.AreEqual(0, body.drawableIdPrefixes.Length);
        }

        [Test]
        public void Build_AlwaysHasSensitiveGroups_SoGeneratedClipsCanBeWired()
        {
            // "가져오기 → 만들기"·"자동 매핑 → 만들기"는 Normalize를 거치지 않은 Build 결과를 그대로 쓴다.
            // Chest/LowerBody가 없으면 Live2DAutoSet.Apply가 "그룹이 없어" 경로로 빠져 민감 클립이 다음 기동까지 미배선으로 남는다.
            var m = CharacterAutoMapper.Build(Standard(), "Hiyori.model3.json", new[] { "Hiyori.model3.json" }, "Hiyori");
            foreach (var token in new[] { Vrm.VrmBoneGroups.Chest, Vrm.VrmBoneGroups.LowerBody })
            {
                var g = m.partGroups.FirstOrDefault(x => x.name == token);
                Assert.IsNotNull(g, token + " 그룹이 없다");
                CollectionAssert.AreEqual(new[] { token }, g.bones);
                Assert.AreEqual(0, g.drawableIdPrefixes.Length, token + ": 2D는 사용자가 매핑할 때까지 비어 있어야 한다");
                Assert.AreEqual(0, g.motions.Length);
            }
            // Head/Body는 이미 HitArea로 존재하므로(hiyori) 자동 토큰이 덮어쓰지 않는다 — bones는 그대로 비어 있어야.
            var head = m.partGroups.First(x => x.name == "Head");
            CollectionAssert.AreEqual(new[] { "HitAreaHead" }, head.drawableIdPrefixes);
            Assert.AreEqual(0, head.bones.Length);

            var r = new AutoGen.Live2DAutoSetResult();
            r.SensitiveChest.Add(("oma_touch_chest_s0_flinch.motion3.json", "{}"));
            r.SensitiveLower.Add(("oma_touch_lower_s0_guard.motion3.json", "{}"));
            var summary = AutoGen.Live2DAutoSet.Apply(m, r, "");
            Assert.IsFalse(summary.Any(x => x.Contains("그룹이 없어")), string.Join("\n", summary));
            CollectionAssert.AreEqual(new[] { "oma_touch_chest_s0_flinch.motion3.json" },
                m.partGroups.First(x => x.name == Vrm.VrmBoneGroups.Chest).motions);
            CollectionAssert.AreEqual(new[] { "oma_touch_lower_s0_guard.motion3.json" },
                m.partGroups.First(x => x.name == Vrm.VrmBoneGroups.LowerBody).motions);
        }

        [Test]
        public void EnsureAutoGroups_Live2D_AddsHeadBodyChestLower_Idempotent_KeepsExisting()
        {
            var m = new CharacterManifest { type = "Live2D", model3 = "a.model3.json" };
            m.partGroups = new[] { new PartGroup { name = "Body", drawableIdPrefixes = new[] { "HitArea" }, motions = new[] { "m7.motion3.json" } } };
            m.EnsureAutoGroups();
            CollectionAssert.AreEquivalent(new[] { "Body", "Head", "Chest", "LowerBody" }, m.partGroups.Select(g => g.name).ToList());
            var body = m.partGroups.First(g => g.name == "Body");
            CollectionAssert.AreEqual(new[] { "HitArea" }, body.drawableIdPrefixes);   // hiyori식 지정은 그대로
            CollectionAssert.AreEqual(new[] { "m7.motion3.json" }, body.motions);
            Assert.AreEqual(0, body.bones.Length);   // 접두사로 매핑된 그룹은 bones가 비어 있어야(고아 구멍 보충 대상이 아님)
            var head = m.partGroups.First(g => g.name == "Head");
            CollectionAssert.AreEqual(new[] { "Head" }, head.bones); Assert.AreEqual(0, head.drawableIdPrefixes.Length); Assert.AreEqual(0, head.motions.Length);
            int n = m.partGroups.Length; m.EnsureAutoGroups(); Assert.AreEqual(n, m.partGroups.Length);
        }

        [Test]
        public void EnsureAutoGroups_Vrm_KeepsEightGroups()
        {
            var m = new CharacterManifest { type = "Vrm", vrm = "a.vrm" };
            m.partGroups = OpenMascotAI.Characters.Vrm.VrmBoneGroups.All.Select(t => new PartGroup { name = t, bones = new[] { t }, motions = new string[0] }).ToArray();
            m.EnsureAutoGroups();
            Assert.AreEqual(8, m.partGroups.Length);
        }

        [Test]
        public void EnsureAutoGroups_Vrm_EmptyPartGroups_AddsOnlyChestAndLowerBody()
        {
            // 3D는 CharacterAutoMapper.BuildVrm이 본 그룹 8개를 이미 채우므로, 이게 아니라면(빈 매니페스트)
            // EnsureAutoGroups 자체는 민감 2개만 보충한다 — Head/Body는 3D 몫이 아니다.
            var m = new CharacterManifest { type = "Vrm", vrm = "a.vrm" };
            m.partGroups = new PartGroup[0];
            m.EnsureAutoGroups();
            CollectionAssert.AreEquivalent(new[] { Vrm.VrmBoneGroups.Chest, Vrm.VrmBoneGroups.LowerBody }, m.partGroups.Select(g => g.name).ToList());
        }

        [Test]
        public void EnsureAutoGroups_FillsBonesOnAutoNamedGroupWithoutBonesOrPrefixes()
        {
            // Id가 빈 HitArea("Head")나 사용자가 새로 지은 이름처럼 bones도 유효 drawableIdPrefixes도 없는 그룹은
            // 토큰 매칭이 영영 안 걸리는 고아 구멍(FindPartGroup이 못 찾음) — bones만 보충하고 기존 값(motions 등)은 안 건드린다.
            var m = new CharacterManifest { type = "Live2D", model3 = "a.model3.json" };
            m.partGroups = new[] { new PartGroup { name = "Head", drawableIdPrefixes = new string[0], motions = new[] { "m1.motion3.json" } } };
            m.EnsureAutoGroups();
            var head = m.partGroups.First(g => g.name == "Head");
            CollectionAssert.AreEqual(new[] { "Head" }, head.bones);
            CollectionAssert.AreEqual(new[] { "m1.motion3.json" }, head.motions);
            Assert.AreEqual(4, m.partGroups.Length);   // Body/Chest/LowerBody는 새로 추가
        }

        [Test]
        public void IsAutoGroup_NamesTheGroupsThatComeBackOnLoad()
        {
            // 점검 2026-11-17 K-21 — 자동 부위는 지워서 저장해도 다음 로드에 되살아난다: 설정 창이 [삭제]를 받지 않게 알려 주는 판정
            var l2d = new CharacterManifest { type = "Live2D", model3 = "a.model3.json" };
            foreach (var name in new[] { "Head", "Body", "Chest", "LowerBody" }) Assert.IsTrue(l2d.IsAutoGroup(name), name);
            foreach (var name in new[] { "부위 1", "LeftArm", "head", "", null }) Assert.IsFalse(l2d.IsAutoGroup(name), name ?? "null");

            var vrm = new CharacterManifest { type = "Vrm", vrm = "a.vrm" };
            Assert.IsTrue(vrm.IsAutoGroup(Vrm.VrmBoneGroups.Chest));
            Assert.IsTrue(vrm.IsAutoGroup(Vrm.VrmBoneGroups.LowerBody));
            Assert.IsFalse(vrm.IsAutoGroup(Vrm.VrmBoneGroups.Head), "3D의 머리·몸·팔·다리는 자동 매핑이 한 번 만들 뿐이라 지우면 지워진다");

            // 판정과 실제가 같다 — 지운 채 저장한 파일을 다시 읽으면 자동 부위만 돌아온다
            l2d.EnsureAutoGroups();
            l2d.partGroups = l2d.partGroups.Where(g => g.name != "Chest").Concat(new[] { new PartGroup { name = "부위 1" } }).ToArray();
            var reloaded = CharacterManifest.FromJson(l2d.ToJson());
            Assert.IsTrue(reloaded.partGroups.Any(g => g.name == "Chest"), "가슴은 되살아난다");
            l2d.partGroups = l2d.partGroups.Where(g => g.name != "부위 1").ToArray();
            reloaded = CharacterManifest.FromJson(l2d.ToJson());
            Assert.IsFalse(reloaded.partGroups.Any(g => g.name == "부위 1"), "직접 만든 부위는 지우면 지워진다");
        }
    }
}
