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
            "touch/head/pat.vrma", "touch/body/poke.vrma", "touch/general/wave.vrma", "touch/chest/s0_cover_flinch.vrma", "touch/lower/s0_hands_guard.vrma",
            "react/happy/jump.vrma",
        };

        static CharacterManifest Live2D(string policy, string[] idle = null, string[] touch = null, string[] react = null, string[] chest = null)
        {
            var m = new CharacterManifest { type = "Live2D", model3 = "a.model3.json", motionSource = policy, schemaVersion = 2 };
            m.idleMotions = idle ?? new string[0]; m.touchMotions = touch ?? new string[0]; m.reactMotions = react ?? new string[0];
            m.EnsureSensitiveGroups();
            if (chest != null) m.partGroups.First(g => g.name == VrmBoneGroups.Chest).motions = chest;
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
            var m = Vrm("author", touch: new[] { "my_touch.vrma" });
            MotionChecklistMigration.Apply(m, Keys);
            CollectionAssert.AreEquivalent(new[] { "touch/head/pat.vrma", "touch/body/poke.vrma", "touch/general/wave.vrma" }, m.builtinDisabled);
            var head = Vrm("author", head: new[] { "head_only.vrma" });
            MotionChecklistMigration.Apply(head, Keys);
            CollectionAssert.AreEquivalent(new[] { "touch/head/pat.vrma" }, head.builtinDisabled);
            var chest = Vrm("author", chest: new[] { "chest_custom.vrma" });
            MotionChecklistMigration.Apply(chest, Keys);
            CollectionAssert.AreEquivalent(new[] { "touch/chest/s0_cover_flinch.vrma" }, chest.builtinDisabled);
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
    }
}
