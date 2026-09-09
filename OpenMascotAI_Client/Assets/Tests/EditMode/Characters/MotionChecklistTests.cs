using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Characters.AutoGen;
using OpenMascotAI.Characters.Ui;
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

        static CharacterManifest Live2D(string policy, string[] idle = null, string[] touch = null, string[] react = null, string[] chest = null, string[] lower = null,
                                        string[] head = null, string[] body = null)
        {
            var m = new CharacterManifest { type = "Live2D", model3 = "a.model3.json", motionSource = policy, schemaVersion = 2 };
            m.idleMotions = idle ?? new string[0]; m.touchMotions = touch ?? new string[0]; m.reactMotions = react ?? new string[0];
            m.EnsureAutoGroups();
            if (chest != null) m.partGroups.First(g => g.name == VrmBoneGroups.Chest).motions = chest;
            if (lower != null) m.partGroups.First(g => g.name == VrmBoneGroups.LowerBody).motions = lower;
            if (head != null) m.partGroups.First(g => g.name == VrmBoneGroups.Head).motions = head;
            if (body != null) m.partGroups.First(g => g.name == VrmBoneGroups.Body).motions = body;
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
                           chest: new[] { "artist/chest.motion3.json", "oma_touch_chest_s0_flinch.motion3.json" },
                           head: new[] { "artist/pat.motion3.json" }, body: new[] { "artist/poke.motion3.json" });
            MotionChecklistMigration.Apply(m, new string[0]);
            CollectionAssert.AreEqual(new[] { "artist/chest.motion3.json" }, m.partGroups.First(g => g.name == VrmBoneGroups.Chest).motions);
            Assert.IsTrue(Live2DAutoSet.NeedsAutoGroupTopUp(m), "빈 LowerBody가 있으니 보충 자체는 돈다");
            Live2DAutoSet.AutoGroupTopUpTargets(m, out var chest, out var lower, out var head, out var body);
            Assert.IsFalse(chest, "원작자 클립이 있는 민감 그룹은 자동 보충 대상이 아니다");
            Assert.IsTrue(lower);
            Assert.IsFalse(head); Assert.IsFalse(body);
        }

        [Test]
        public void AutoGroupTopUpTargets_PerGroup_OnlyEmptyGroupsAreFilled()
        {
            // 스펙 §5-1: 그룹별로 "있고 비었는가"를 따로 본다 — OR 하나로 묶으면 찬 그룹까지 덧붙는다.
            var chestOnly = Live2D("author", chest: new[] { "artist/chest.motion3.json" });
            Live2DAutoSet.AutoGroupTopUpTargets(chestOnly, out var c1, out var l1, out _, out _);
            Assert.IsFalse(c1); Assert.IsTrue(l1);

            var bothEmpty = Live2D("author");
            Live2DAutoSet.AutoGroupTopUpTargets(bothEmpty, out var c2, out var l2, out _, out _);
            Assert.IsTrue(c2); Assert.IsTrue(l2);

            var bothFull = Live2D("author", chest: new[] { "artist/chest.motion3.json" }, lower: new[] { "artist/lower.motion3.json" });
            Live2DAutoSet.AutoGroupTopUpTargets(bothFull, out var c3, out var l3, out _, out _);
            Assert.IsFalse(c3); Assert.IsFalse(l3);
        }

        [Test]
        public void LoaderPruning_TopUpFillsOnlyEmptyAutoGroups_AndNeverWholeBodyList()
        {
            // 로더(TopUpAutoGroupClips)의 순수 부분 시뮬레이션: Head 비어 있음·Body에 원작자·Chest 원작자·LowerBody 비어 있음.
            var m = Live2D("author", chest: new[] { "artist/chest.motion3.json" }, body: new[] { "artist/body.motion3.json" });
            m.touchMotions = new string[0];   // 전신 목록은 사용자가 비워 둔 상태 — 보충이 되살리면 안 된다
            Live2DAutoSet.AutoGroupTopUpTargets(m, out var chest, out var lower, out var head, out var body);
            Assert.IsFalse(chest); Assert.IsTrue(lower); Assert.IsTrue(head); Assert.IsFalse(body);
            var r = new Live2DAutoSetResult();
            foreach (var n in new[] { "oma_touch_startle", "oma_touch_happy", "oma_touch_shy", "oma_touch_dislike", "oma_touch_tickle", "oma_touch_tilt" }) r.Touch.Add((n + ".motion3.json", "{}"));
            r.HeadTouch.Add(("oma_touch_head_pat.motion3.json", "{}")); r.HeadTouch.Add(("oma_touch_head_shake.motion3.json", "{}"));
            r.SensitiveChest.Add(("oma_touch_chest_s0_flinch.motion3.json", "{}")); r.SensitiveLower.Add(("oma_touch_lower_s0_guard.motion3.json", "{}"));
            Live2DAutoSet.PruneForTopUp(r, chest, lower, head, body);
            Assert.AreEqual(0, r.SensitiveChest.Count); Assert.AreEqual(1, r.SensitiveLower.Count);
            Assert.AreEqual(2, r.HeadTouch.Count);
            Assert.IsTrue(r.Touch.All(x => Live2DAutoSet.TouchPartOf(x.fileName) == Live2DAutoSet.TouchPart.Head), "Body가 대상이 아니면 Body 배정 파일은 만들지 않는다");
            Live2DAutoSet.Apply(m, r, "", wireWholeBodyTouch: false);
            CollectionAssert.AreEqual(new[] { "artist/chest.motion3.json" }, m.partGroups.First(g => g.name == VrmBoneGroups.Chest).motions);
            CollectionAssert.AreEqual(new[] { "oma_touch_lower_s0_guard.motion3.json" }, m.partGroups.First(g => g.name == VrmBoneGroups.LowerBody).motions);
            CollectionAssert.AreEquivalent(new[] { "oma_touch_happy.motion3.json", "oma_touch_shy.motion3.json", "oma_touch_tilt.motion3.json", "oma_touch_head_pat.motion3.json", "oma_touch_head_shake.motion3.json" },
                m.partGroups.First(g => g.name == VrmBoneGroups.Head).motions);
            CollectionAssert.AreEqual(new[] { "artist/body.motion3.json" }, m.partGroups.First(g => g.name == VrmBoneGroups.Body).motions);
            Assert.AreEqual(0, m.touchMotions.Length, "전신 목록은 보충하지 않는다");
        }

        [Test]
        public void PruneForTopUp_NoHeadNoBody_DropsAllTouch()
        {
            var r = new Live2DAutoSetResult();
            r.Touch.Add(("oma_touch_startle.motion3.json", "{}")); r.HeadTouch.Add(("oma_touch_head_pat.motion3.json", "{}"));
            Live2DAutoSet.PruneForTopUp(r, chest: true, lower: false, head: false, body: false);
            Assert.AreEqual(0, r.Touch.Count); Assert.AreEqual(0, r.HeadTouch.Count);
        }

        /// <summary>보충이 카탈로그에 요구하는 그대로의 결과(대기·반응·표정 없음, 터치 6 + 머리 전용 2 + 민감 3+3).</summary>
        static Live2DAutoSetResult TopUpBuild()
            => Live2DMotionCatalog.Build(
                Live2DParamResolver.Resolve(Live2DParamResolverTests.StandardSet(), new string[0], Live2DParamResolverTests.LookOwned),
                new string[0], needIdle: false, needTouch: true, needReact: false, needSensitive: true, needHeadTouch: true);

        [Test]
        public void PruneForTopUp_BodyOnly_KeepsBodyTouchAndNothingElse()
        {
            var r = TopUpBuild();
            Live2DAutoSet.PruneForTopUp(r, chest: false, lower: false, head: false, body: true);
            CollectionAssert.AreEquivalent(
                new[] { "oma_touch_startle.motion3.json", "oma_touch_tickle.motion3.json", "oma_touch_dislike.motion3.json" },
                r.Touch.Select(x => x.fileName).ToList());
            Assert.AreEqual(0, r.HeadTouch.Count, "머리가 대상이 아니면 머리 전용도 만들지 않는다");
            Assert.AreEqual(0, r.SensitiveChest.Count); Assert.AreEqual(0, r.SensitiveLower.Count);
        }

        [Test]
        public void PruneForTopUp_AllFour_RemovesNothing()
        {
            var r = TopUpBuild();
            Live2DAutoSet.PruneForTopUp(r, chest: true, lower: true, head: true, body: true);
            Assert.AreEqual(6, r.Touch.Count); Assert.AreEqual(2, r.HeadTouch.Count);
            Assert.AreEqual(3, r.SensitiveChest.Count); Assert.AreEqual(3, r.SensitiveLower.Count);
        }

        [Test]
        public void TopUpBreakdown_SumMatchesWrittenCount_AndSkipsPrunedGroup()
        {
            // 진단 줄("머리 M·몸 M…")이 실제 기록 수(WriteAll 반환)와 어긋나지 않는다는 불변식 — 손으로 세던 것을 헬퍼로 옮긴 이유.
            var dir = Path.Combine(Path.GetTempPath(), "oma_topup_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var r = TopUpBuild();
                Live2DAutoSet.PruneForTopUp(r, chest: false, lower: true, head: true, body: true);
                int written = Live2DAutoSet.WriteAll(dir, r);   // 집계는 WriteAll 뒤에 — 기록 실패 항목이 r에서 빠진 뒤라야 같다
                Live2DAutoSet.TopUpBreakdown(r, out var head, out var body, out var chest, out var lower);
                Assert.AreEqual(written, head + body + chest + lower, "진단 집계가 실제 기록 수와 어긋난다");
                Assert.AreEqual(0, chest, "대상이 아닌 가슴 그룹은 몫이 0");
                Assert.AreEqual(5, head, "터치 머리 배정 3종 + 머리 전용 2종");
                Assert.AreEqual(3, body); Assert.AreEqual(3, lower);
            }
            finally { Directory.Delete(dir, true); }
        }

        [Test]
        public void AutoGroupTopUpTargets_AuthorHeadClip_LeavesHeadAlone_ButFillsBody()
        {
            // 로더 시나리오의 거울상: 원작자가 머리만 채웠다 → 머리는 건드리지 않고 몸·가슴·아래만 보충한다.
            var m = Live2D("author", touch: new[] { "oma_touch_shy.motion3.json" }, head: new[] { "artist/pat.motion3.json" });
            Live2DAutoSet.AutoGroupTopUpTargets(m, out var chest, out var lower, out var head, out var body);
            Assert.IsFalse(head, "원작자 클립이 있는 머리 그룹은 자동 보충 대상이 아니다");
            Assert.IsTrue(body); Assert.IsTrue(chest); Assert.IsTrue(lower);
        }

        [Test]
        public void NeedsAutoGroupTopUp_ForceOwnSet_IsTheSingleGate()
        {
            // 로더는 이 하나로 게이트를 판정한다(직접 조합하지 않는다) — forceOwnSet은 "변환 전에 자동 세트가 있었다"(스펙 §3-2).
            var m = Live2D("author");   // 자동 세트 없음 + 자동 그룹 4개 모두 비어 있음
            Assert.IsFalse(Live2DAutoSet.NeedsAutoGroupTopUp(m), "만들기를 누른 적 없으면 보충하지 않는다");
            Assert.IsFalse(Live2DAutoSet.NeedsAutoGroupTopUp(m, false), "한 인자 버전은 forceOwnSet:false와 같다");
            Assert.IsTrue(Live2DAutoSet.NeedsAutoGroupTopUp(m, true), "빈 그룹이 있으면 forceOwnSet이 게이트를 잇는다");
            foreach (var g in m.partGroups) g.motions = new[] { "artist/x.motion3.json" };
            Assert.IsFalse(Live2DAutoSet.NeedsAutoGroupTopUp(m, true), "채울 그룹이 없으면 forceOwnSet이어도 거짓");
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
            Assert.IsFalse(Live2DAutoSet.NeedsAutoGroupTopUp(m), "게이트만 보면 보충이 끊긴다 — forceOwnSet이 필요한 이유");
            Live2DAutoSet.AutoGroupTopUpTargets(m, out var chest, out var lower, out _, out _);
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

        [Test]
        public void TouchPartOf_AssignsByNameTable_AndHeadPrefix()
        {
            Assert.AreEqual(Live2DAutoSet.TouchPart.Head, Live2DAutoSet.TouchPartOf("oma_touch_happy.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.TouchPart.Head, Live2DAutoSet.TouchPartOf("live2d/OMA_TOUCH_TILT.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.TouchPart.Head, Live2DAutoSet.TouchPartOf("oma_touch_shy.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.TouchPart.Head, Live2DAutoSet.TouchPartOf("oma_touch_head_pat.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.TouchPart.Body, Live2DAutoSet.TouchPartOf("oma_touch_startle.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.TouchPart.Body, Live2DAutoSet.TouchPartOf("oma_touch_tickle.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.TouchPart.Body, Live2DAutoSet.TouchPartOf("oma_touch_dislike.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.TouchPart.None, Live2DAutoSet.TouchPartOf("oma_touch_chest_s0_flinch.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.TouchPart.None, Live2DAutoSet.TouchPartOf("artist/poke.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.TouchPart.None, Live2DAutoSet.TouchPartOf(null));
            Assert.IsTrue(Live2DAutoSet.IsHeadOnly("oma_touch_head_shake.motion3.json"));
            Assert.IsFalse(Live2DAutoSet.IsHeadOnly("oma_touch_happy.motion3.json"));
        }

        [Test]
        public void BelongsTo_RoutesByListKind()
        {
            Assert.IsTrue(Live2DAutoSet.BelongsTo("oma_touch_happy.motion3.json", MotionListKind.Touch, null));
            Assert.IsFalse(Live2DAutoSet.BelongsTo("oma_touch_head_pat.motion3.json", MotionListKind.Touch, null), "머리 전용은 전신 목록 제외");
            Assert.IsTrue(Live2DAutoSet.BelongsTo("oma_touch_head_pat.motion3.json", MotionListKind.Group, VrmBoneGroups.Head));
            Assert.IsTrue(Live2DAutoSet.BelongsTo("oma_touch_happy.motion3.json", MotionListKind.Group, VrmBoneGroups.Head));
            Assert.IsFalse(Live2DAutoSet.BelongsTo("oma_touch_happy.motion3.json", MotionListKind.Group, VrmBoneGroups.Body));
            Assert.IsTrue(Live2DAutoSet.BelongsTo("oma_touch_startle.motion3.json", MotionListKind.Group, VrmBoneGroups.Body));
            Assert.IsTrue(Live2DAutoSet.BelongsTo("oma_touch_chest_s0_flinch.motion3.json", MotionListKind.Group, VrmBoneGroups.Chest));
            Assert.IsFalse(Live2DAutoSet.BelongsTo("oma_touch_chest_s0_flinch.motion3.json", MotionListKind.Touch, null));
            Assert.IsTrue(Live2DAutoSet.BelongsTo("oma_idle_breath.motion3.json", MotionListKind.Idle, null));
            Assert.IsTrue(Live2DAutoSet.BelongsTo("oma_react_happy.motion3.json", MotionListKind.React, null));
            Assert.IsFalse(Live2DAutoSet.BelongsTo("oma_touch_happy.motion3.json", MotionListKind.Group, "Tail"));
            Assert.IsFalse(Live2DAutoSet.BelongsTo("artist/x.motion3.json", MotionListKind.Touch, null));
        }

        [Test]
        public void AutoGroupTopUpTargets_FourFlags_OnlyEmptyGroups()
        {
            var m = new CharacterManifest { type = "Live2D", model3 = "a.model3.json" }; m.EnsureAutoGroups();
            m.partGroups.First(g => g.name == VrmBoneGroups.Body).motions = new[] { "artist/body.motion3.json" };
            Live2DAutoSet.AutoGroupTopUpTargets(m, out var chest, out var lower, out var head, out var body);
            Assert.IsTrue(chest); Assert.IsTrue(lower); Assert.IsTrue(head); Assert.IsFalse(body);
            m.touchMotions = new[] { "oma_touch_shy.motion3.json" };
            Assert.IsTrue(Live2DAutoSet.NeedsAutoGroupTopUp(m));
            foreach (var g in m.partGroups) if (g.motions.Length == 0) g.motions = new[] { "x.motion3.json" };
            Assert.IsFalse(Live2DAutoSet.NeedsAutoGroupTopUp(m));
        }

        [Test]
        public void Unapply_ClearsOwnFromAllFourAutoGroups()
        {
            var m = new CharacterManifest { type = "Live2D", model3 = "a.model3.json" }; m.EnsureAutoGroups();
            m.partGroups.First(g => g.name == VrmBoneGroups.Head).motions = new[] { "artist/pat.motion3.json", "oma_touch_head_pat.motion3.json", "oma_touch_happy.motion3.json" };
            m.partGroups.First(g => g.name == VrmBoneGroups.Body).motions = new[] { "oma_touch_startle.motion3.json" };
            var summary = Live2DAutoSet.Unapply(m);
            CollectionAssert.AreEqual(new[] { "artist/pat.motion3.json" }, m.partGroups.First(g => g.name == VrmBoneGroups.Head).motions);
            Assert.AreEqual(0, m.partGroups.First(g => g.name == VrmBoneGroups.Body).motions.Length);
            Assert.IsTrue(summary.Any(s => s.Contains("파츠 그룹 반응 모션 3개")));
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
