using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Characters.AutoGen;
using OpenMascotAI.Characters.Vrm;

namespace OpenMascotAI.Characters.Tests
{
    public class MotionChecklistTests
    {
        static readonly string[] Keys =
        {
            "idle/neutral/breath.vrma", "idle/happy/sway.vrma",
            "touch/head/pat.vrma", "touch/body/poke.vrma", "touch/general/wave.vrma", "touch/root.vrma", "touch/chest/s0_cover_flinch.vrma", "touch/lower/s0_hands_guard.vrma",
            "react/happy/jump.vrma",
        };

        static CharacterManifest Live2D(string policy, string[] idle = null, string[] touch = null, string[] react = null, string[] chest = null, string[] lower = null)
        {
            var m = new CharacterManifest { type = "Live2D", model3 = "a.model3.json", motionSource = policy, schemaVersion = 2 };
            m.idleMotions = idle ?? new string[0]; m.touchMotions = touch ?? new string[0]; m.reactMotions = react ?? new string[0];
            m.EnsureSensitiveGroups();
            if (chest != null) m.partGroups.First(g => g.name == VrmBoneGroups.Chest).motions = chest;
            if (lower != null) m.partGroups.First(g => g.name == VrmBoneGroups.LowerBody).motions = lower;
            return m;
        }

        static CharacterManifest Vrm(string policy, string[] idle = null, string[] touch = null, string[] head = null, string[] chest = null)
        {
            var m = new CharacterManifest { type = "Vrm", vrm = "a.vrm", motionSource = policy, schemaVersion = 2 };
            m.idleMotions = idle ?? new string[0]; m.touchMotions = touch ?? new string[0];
            m.partGroups = VrmBoneGroups.All.Select(t => new PartGroup { name = t, bones = new[] { t }, motions = new string[0] }).ToArray();
            if (head != null) m.partGroups.First(g => g.name == VrmBoneGroups.Head).motions = head;
            if (chest != null) m.partGroups.First(g => g.name == VrmBoneGroups.Chest).motions = chest;
            return m;
        }

        [Test]
        public void Migrate2D_Author_DropsOwnFilesOnlyWhereAuthorExists()
        {
            var m = Live2D("author", idle: new[] { "m1.motion3.json", "oma_idle_breath.motion3.json" }, touch: new[] { "oma_touch_shy.motion3.json" },
                           react: new[] { "oma_react_happy.motion3.json" }, chest: new[] { "oma_touch_chest_s0_flinch.motion3.json" });
            var summary = MotionChecklistMigration.Apply(m, new string[0]);
            CollectionAssert.AreEqual(new[] { "m1.motion3.json" }, m.idleMotions);
            CollectionAssert.AreEqual(new[] { "oma_touch_shy.motion3.json" }, m.touchMotions);
            CollectionAssert.AreEqual(new[] { "oma_react_happy.motion3.json" }, m.reactMotions);
            CollectionAssert.AreEqual(new[] { "oma_touch_chest_s0_flinch.motion3.json" }, m.partGroups.First(g => g.name == VrmBoneGroups.Chest).motions);
            Assert.AreEqual(3, m.schemaVersion); Assert.AreEqual(0, m.builtinDisabled.Length);
            StringAssert.Contains("author", summary);
        }

        [Test]
        public void Migrate2D_Builtin_DropsAuthorFiles()
        {
            var m = Live2D("builtin", idle: new[] { "m1.motion3.json", "oma_idle_breath.motion3.json" }, chest: new[] { "artist/chest.motion3.json", "oma_touch_chest_s0_flinch.motion3.json" });
            MotionChecklistMigration.Apply(m, new string[0]);
            CollectionAssert.AreEqual(new[] { "oma_idle_breath.motion3.json" }, m.idleMotions);
            CollectionAssert.AreEqual(new[] { "oma_touch_chest_s0_flinch.motion3.json" }, m.partGroups.First(g => g.name == VrmBoneGroups.Chest).motions);
        }

        [Test]
        public void Migrate2D_Mixed_LeavesListsAlone()
        {
            var m = Live2D("mixed", idle: new[] { "m1.motion3.json", "oma_idle_breath.motion3.json" });
            MotionChecklistMigration.Apply(m, new string[0]);
            CollectionAssert.AreEqual(new[] { "m1.motion3.json", "oma_idle_breath.motion3.json" }, m.idleMotions);
            Assert.AreEqual(3, m.schemaVersion);
        }

        [Test]
        public void MigrateVrm_Author_DisablesIdleBuiltins_OnlyWhenAuthorIdleExists()
        {
            var m = Vrm("author", idle: new[] { "my_idle.vrma" });
            MotionChecklistMigration.Apply(m, Keys);
            CollectionAssert.AreEquivalent(new[] { "idle/neutral/breath.vrma", "idle/happy/sway.vrma" }, m.builtinDisabled);
            var none = Vrm("author");
            MotionChecklistMigration.Apply(none, Keys);
            Assert.AreEqual(0, none.builtinDisabled.Length);
        }

        [Test]
        public void MigrateVrm_Author_TouchRule_PreservesOldChain()
        {
            // 자동 배정된 3D 매니페스트는 8개 그룹이 (비어도) 전부 있다 → 옛 재생 체인에서 touchMotions는 쓰이지 않았다 = 아무것도 끄지 않는다
            var m = Vrm("author", touch: new[] { "my_touch.vrma" });
            MotionChecklistMigration.Apply(m, Keys);
            Assert.AreEqual(0, m.builtinDisabled.Length, "그룹이 부위를 덮고 있으면 touchMotions는 근거가 아니다");
            var head = Vrm("author", head: new[] { "head_only.vrma" });
            MotionChecklistMigration.Apply(head, Keys);
            CollectionAssert.AreEquivalent(new[] { "touch/head/pat.vrma" }, head.builtinDisabled);
            var chest = Vrm("author", chest: new[] { "chest_custom.vrma" });
            MotionChecklistMigration.Apply(chest, Keys);
            CollectionAssert.AreEquivalent(new[] { "touch/chest/s0_cover_flinch.vrma" }, chest.builtinDisabled);
        }

        [Test]
        public void MigrateVrm_Author_TouchMotions_OnlyCountWhenNoGroupCoversThePart()
        {
            // 손으로 쓴 매니페스트: 파츠 그룹이 아예 없어 옛 체인이 touchMotions를 실제로 썼다 → 부위 내장은 끄되 general 폴백(루트 키 포함)은 남긴다
            var m = Vrm("author", touch: new[] { "my_touch.vrma" });
            m.partGroups = new PartGroup[0];
            MotionChecklistMigration.Apply(m, Keys);
            CollectionAssert.AreEquivalent(new[] { "touch/head/pat.vrma", "touch/body/poke.vrma" }, m.builtinDisabled);
        }

        [Test]
        public void Migrate2D_AuthorGroup_KeepsAuthorClip_AndLoaderDoesNotTopUpAgain()
        {
            // 변환이 그룹에서 oma_를 빼도 원작자 클립이 남는다 → 그 그룹은 보충 대상이 아니다.
            // (되돌려 넣으면 PickStagedFile이 단계 클립을 먼저 골라 원작자 클립이 재생에서 사라진다.)
            // 현실적인 경우: Chest만 원작자가 채우고 LowerBody는 비어 있다 — 게이트는 참이지만 채우는 쪽은 아래뿐이다.
            var m = Live2D("author", touch: new[] { "oma_touch_shy.motion3.json" },
                           chest: new[] { "artist/chest.motion3.json", "oma_touch_chest_s0_flinch.motion3.json" });
            MotionChecklistMigration.Apply(m, new string[0]);
            CollectionAssert.AreEqual(new[] { "artist/chest.motion3.json" }, m.partGroups.First(g => g.name == VrmBoneGroups.Chest).motions);
            Assert.IsTrue(Live2DAutoSet.NeedsSensitiveTopUp(m), "빈 LowerBody가 있으니 보충 자체는 돈다");
            Live2DAutoSet.SensitiveTopUpTargets(m, out var chest, out var lower);
            Assert.IsFalse(chest, "원작자 클립이 있는 민감 그룹은 자동 보충 대상이 아니다");
            Assert.IsTrue(lower);
        }

        [Test]
        public void SensitiveTopUpTargets_PerGroup_OnlyEmptyGroupsAreFilled()
        {
            // 스펙 §5-1: 그룹별로 "있고 비었는가"를 따로 본다 — OR 하나로 묶으면 찬 그룹까지 덧붙는다.
            var chestOnly = Live2D("author", chest: new[] { "artist/chest.motion3.json" });
            Live2DAutoSet.SensitiveTopUpTargets(chestOnly, out var c1, out var l1);
            Assert.IsFalse(c1); Assert.IsTrue(l1);

            var bothEmpty = Live2D("author");
            Live2DAutoSet.SensitiveTopUpTargets(bothEmpty, out var c2, out var l2);
            Assert.IsTrue(c2); Assert.IsTrue(l2);

            var bothFull = Live2D("author", chest: new[] { "artist/chest.motion3.json" }, lower: new[] { "artist/lower.motion3.json" });
            Live2DAutoSet.SensitiveTopUpTargets(bothFull, out var c3, out var l3);
            Assert.IsFalse(c3); Assert.IsFalse(l3);
        }

        [Test]
        public void LoaderPruning_TopUpWritesOnlyTargetGroup()
        {
            // 로더(TopUpSensitiveClips)가 하는 일을 순수하게 재현: 대상이 아닌 그룹의 결과를 비운 뒤 Apply.
            var m = Live2D("author", touch: new[] { "oma_touch_shy.motion3.json" }, chest: new[] { "artist/chest.motion3.json" });
            var r = new Live2DAutoSetResult();
            r.SensitiveChest.Add(("oma_touch_chest_s0_flinch.motion3.json", "{}"));
            r.SensitiveLower.Add(("oma_touch_lower_s0_guard.motion3.json", "{}"));
            r.SensitiveLower.Add(("oma_touch_lower_s1_twist.motion3.json", "{}"));

            Live2DAutoSet.SensitiveTopUpTargets(m, out var fillChest, out var fillLower);
            if (!fillChest) r.SensitiveChest.Clear();
            if (!fillLower) r.SensitiveLower.Clear();
            Live2DAutoSet.Apply(m, r, "");

            CollectionAssert.AreEqual(new[] { "artist/chest.motion3.json" }, m.partGroups.First(g => g.name == VrmBoneGroups.Chest).motions);
            CollectionAssert.AreEqual(new[] { "oma_touch_lower_s0_guard.motion3.json", "oma_touch_lower_s1_twist.motion3.json" },
                                      m.partGroups.First(g => g.name == VrmBoneGroups.LowerBody).motions);
        }

        [Test]
        public void HasOwnSet_ReadsIdleTouchReactOnly()
        {
            Assert.IsFalse(Live2DAutoSet.HasOwnSet(null));
            Assert.IsFalse(Live2DAutoSet.HasOwnSet(Live2D("author", idle: new[] { "artist/idle.motion3.json" })));
            Assert.IsTrue(Live2DAutoSet.HasOwnSet(Live2D("author", idle: new[] { "live2d/oma_idle_breath.motion3.json" })));
            Assert.IsTrue(Live2DAutoSet.HasOwnSet(Live2D("author", touch: new[] { "oma_touch_shy.motion3.json" })));
            Assert.IsTrue(Live2DAutoSet.HasOwnSet(Live2D("author", react: new[] { "oma_react_happy.motion3.json" })));
            // 그룹의 oma_는 근거가 아니다 — 보충 전제는 "만들기"를 눌러 대기/터치/반응이 채워졌다는 뜻이다
            Assert.IsFalse(Live2DAutoSet.HasOwnSet(Live2D("author", chest: new[] { "oma_touch_chest_s0_flinch.motion3.json" })));
        }

        [Test]
        public void Migrate2D_Author_StripsOwnFiles_ButTopUpPreConditionSurvives()
        {
            // 변환(author)이 원작자가 있는 목록에서 oma_를 빼면 HasOwnSet이 false로 뒤집힌다 →
            // 로더는 변환 전 값을 기억해 보충을 계속한다(스펙 §3-2).
            var m = Live2D("author", idle: new[] { "artist/idle.motion3.json", "oma_idle_breath.motion3.json" },
                           touch: new[] { "artist/poke.motion3.json", "oma_touch_shy.motion3.json" },
                           react: new[] { "artist/react.motion3.json", "oma_react_happy.motion3.json" });
            Assert.IsTrue(Live2DAutoSet.HasOwnSet(m), "변환 전에는 자동 세트가 있다");
            MotionChecklistMigration.Apply(m, new string[0]);
            Assert.IsFalse(Live2DAutoSet.HasOwnSet(m), "변환이 oma_를 뺐다");
            Assert.IsFalse(Live2DAutoSet.NeedsSensitiveTopUp(m), "게이트만 보면 보충이 끊긴다 — forceOwnSet이 필요한 이유");
            Live2DAutoSet.SensitiveTopUpTargets(m, out var chest, out var lower);
            Assert.IsTrue(chest && lower, "두 그룹 모두 비어 있으므로 forceOwnSet이면 둘 다 채운다");
        }

        [Test]
        public void Migrate_EmptyEntriesAreNeitherAuthorNorProgram()
        {
            // 3D: 빈 항목만 있는 목록·그룹은 원작자 근거가 못 된다 → 내장을 하나도 끄지 않는다
            var m = Vrm("author", touch: new[] { "" }, head: new string[] { null });
            MotionChecklistMigration.Apply(m, Keys);
            Assert.AreEqual(0, m.builtinDisabled.Length, "빈 항목은 원작자 근거가 못 된다");
            // 2D: 원작자가 없어 목록을 좁히지 않는 경우에도 빈 항목 자체는 결과에서 뺀다
            var live = Live2D("author", idle: new[] { "", "oma_idle_breath.motion3.json" });
            MotionChecklistMigration.Apply(live, new string[0]);
            CollectionAssert.AreEqual(new[] { "oma_idle_breath.motion3.json" }, live.idleMotions);
        }

        [Test]
        public void TouchPartOfKey_RootAndEmptyAreGeneral()
        {
            Assert.AreEqual(VrmBoneGroups.TouchGeneral, MotionChecklistMigration.TouchPartOfKey("touch/root.vrma"));
            Assert.AreEqual(VrmBoneGroups.TouchGeneral, MotionChecklistMigration.TouchPartOfKey(""));
            Assert.AreEqual(VrmBoneGroups.TouchGeneral, MotionChecklistMigration.TouchPartOfKey(null));
            Assert.AreEqual(VrmBoneGroups.TouchHead, MotionChecklistMigration.TouchPartOfKey("touch/head/pat.vrma"));
        }

        [Test]
        public void MigrateVrm_Builtin_ClearsAuthorLists_AndKeepsBuiltinsOn()
        {
            var m = Vrm("builtin", idle: new[] { "my_idle.vrma" }, touch: new[] { "my_touch.vrma" }, head: new[] { "h.vrma" });
            MotionChecklistMigration.Apply(m, Keys);
            Assert.AreEqual(0, m.idleMotions.Length); Assert.AreEqual(0, m.touchMotions.Length);
            Assert.AreEqual(0, m.partGroups.First(g => g.name == VrmBoneGroups.Head).motions.Length);
            Assert.AreEqual(0, m.builtinDisabled.Length);
        }

        [Test]
        public void MigrateVrm_ReactUntouched_AndIdempotent()
        {
            var m = Vrm("author", idle: new[] { "my_idle.vrma" });
            m.reactMotions = new[] { "r.vrma" };
            MotionChecklistMigration.Apply(m, Keys);
            CollectionAssert.AreEqual(new[] { "r.vrma" }, m.reactMotions);
            Assert.IsFalse(m.builtinDisabled.Any(k => k.StartsWith("react/")));
            var snapshot = m.ToJson();
            Assert.AreEqual("", MotionChecklistMigration.Apply(m, Keys), "schema 3이면 아무 것도 안 하고 빈 요약");
            Assert.AreEqual(snapshot, m.ToJson());
        }

        [Test]
        public void OwnFileList_ClassifiesGeneratedNames()
        {
            Assert.AreEqual(Live2DAutoSet.OwnList.Idle, Live2DAutoSet.OwnFileList("live2d/oma_idle_happy_sway.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.OwnList.Touch, Live2DAutoSet.OwnFileList("oma_touch_shy.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.OwnList.React, Live2DAutoSet.OwnFileList("oma_react_loading.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.OwnList.Chest, Live2DAutoSet.OwnFileList("oma_touch_chest_s1_shrink_shake.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.OwnList.Lower, Live2DAutoSet.OwnFileList("oma_touch_lower_s2_stomp_angry.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.OwnList.None, Live2DAutoSet.OwnFileList("artist/poke.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.OwnList.None, Live2DAutoSet.OwnFileList(null));
        }

        sealed class FakeClip : OpenMascotAI.Characters.Vrm.Motion.IVrmMotionClip
        {
            public string Name { get; set; } = "";
            public float Length => 1f; public float FadeInTime => 0.5f; public float FadeOutTime => 0.5f;
        }

        static OpenMascotAI.Characters.Vrm.Motion.VrmMotionSet SetWith(out FakeClip author, out FakeClip bucketA, out FakeClip bucketB, out FakeClip fallback)
        {
            var set = new OpenMascotAI.Characters.Vrm.Motion.VrmMotionSet();
            author = new FakeClip { Name = "author.vrma" }; set.Clips["author.vrma"] = author;
            bucketA = new FakeClip { Name = "a.vrma" }; bucketB = new FakeClip { Name = "b.vrma" }; fallback = new FakeClip { Name = "g.vrma" };
            set.DefaultTouchByPart["body"] = new System.Collections.Generic.List<OpenMascotAI.Characters.Vrm.Motion.IVrmMotionClip> { bucketA, bucketB };
            set.DefaultTouchByPart["general"] = new System.Collections.Generic.List<OpenMascotAI.Characters.Vrm.Motion.IVrmMotionClip> { fallback };
            set.DefaultKeys[bucketA] = "touch/body/a.vrma"; set.DefaultKeys[bucketB] = "touch/body/b.vrma"; set.DefaultKeys[fallback] = "touch/general/g.vrma";
            return set;
        }

        [Test]
        public void PickUnion_PoolsManifestAndEnabledBucket_ReportsSource()
        {
            var set = SetWith(out var author, out var a, out var b, out _);
            var none = new string[0];
            var p0 = set.PickUnion(new[] { "author.vrma" }, set.DefaultTouchByPart, "body", "general", null, none, () => 0, null, out var s0);
            var p1 = set.PickUnion(new[] { "author.vrma" }, set.DefaultTouchByPart, "body", "general", null, none, () => 1, null, out var s1);
            var p2 = set.PickUnion(new[] { "author.vrma" }, set.DefaultTouchByPart, "body", "general", null, none, () => 2, null, out var s2);
            Assert.AreSame(author, p0); Assert.AreEqual(OpenMascotAI.Characters.Vrm.Motion.VrmMotionSet.SourceManifest, s0);
            Assert.AreSame(a, p1); Assert.AreEqual("body", s1);
            Assert.AreSame(b, p2); Assert.AreEqual("body", s2);
        }

        [Test]
        public void PickUnion_RespectsBuiltinDisabled_AndFallsBack()
        {
            var set = SetWith(out _, out var a, out var b, out var fallback);
            var offA = new[] { "touch/body/a.vrma" };
            for (int r = 0; r < 4; r++) Assert.AreSame(b, set.PickUnion(null, set.DefaultTouchByPart, "body", "general", null, offA, () => r, null, out _));
            var offBoth = new[] { "touch/body/a.vrma", "touch/body/b.vrma" };
            Assert.AreSame(fallback, set.PickUnion(null, set.DefaultTouchByPart, "body", "general", null, offBoth, () => 0, null, out var src));
            Assert.AreEqual("general", src);
            var offAll = new[] { "touch/body/a.vrma", "touch/body/b.vrma", "touch/general/g.vrma" };
            Assert.IsNull(set.PickUnion(null, set.DefaultTouchByPart, "body", "general", null, offAll, () => 0, null, out var srcNull));
            Assert.IsNull(srcNull);
        }

        [Test]
        public void PickSensitiveUnion_MixesStagedBuiltinsWithGroupClips_ThenCommon()
        {
            var set = new OpenMascotAI.Characters.Vrm.Motion.VrmMotionSet();
            var s1 = new FakeClip { Name = "s1_shrink_back.vrma" }; var s2 = new FakeClip { Name = "s2_swat_angry.vrma" }; var common = new FakeClip { Name = "poke.vrma" };
            var mine = new FakeClip { Name = "mine.vrma" }; set.Clips["mine.vrma"] = mine;
            set.DefaultTouchByPart["chest"] = new System.Collections.Generic.List<OpenMascotAI.Characters.Vrm.Motion.IVrmMotionClip> { s1, s2, common };
            set.DefaultKeys[s1] = "touch/chest/s1_shrink_back.vrma"; set.DefaultKeys[s2] = "touch/chest/s2_swat_angry.vrma"; set.DefaultKeys[common] = "touch/chest/poke.vrma";
            var none = new string[0];
            var picks = new System.Collections.Generic.HashSet<OpenMascotAI.Characters.Vrm.Motion.IVrmMotionClip>();
            for (int r = 0; r < 6; r++) picks.Add(set.PickSensitiveUnion(new[] { "mine.vrma" }, "chest", 1, none, () => r, null));
            CollectionAssert.AreEquivalent(new OpenMascotAI.Characters.Vrm.Motion.IVrmMotionClip[] { s1, mine }, picks.ToList());
            Assert.AreSame(mine, set.PickSensitiveUnion(new[] { "mine.vrma" }, "chest", 0, none, () => 3, null));
            Assert.AreSame(common, set.PickSensitiveUnion(null, "chest", 0, none, () => 0, null));
            Assert.IsNull(set.PickSensitiveUnion(null, "chest", 1, new[] { "touch/chest/s1_shrink_back.vrma", "touch/chest/poke.vrma" }, () => 0, null));
        }
    }
}
