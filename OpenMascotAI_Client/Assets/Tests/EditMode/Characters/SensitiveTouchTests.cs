using NUnit.Framework;
using OpenMascotAI.Characters.Vrm;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>민감 부위 터치(스펙 2026-08-28) — 그룹 어휘·우선순위·에스컬레이션·단계 픽 계약.</summary>
    public class SensitiveTouchTests
    {
        [Test]
        public void BoneGroups_HaveSensitiveTokensAndFolders()
        {
            Assert.Contains(VrmBoneGroups.Chest, VrmBoneGroups.All);
            Assert.Contains(VrmBoneGroups.LowerBody, VrmBoneGroups.All);
            Assert.AreEqual("chest", VrmBoneGroups.TouchFolderOf(VrmBoneGroups.Chest));
            Assert.AreEqual("lower", VrmBoneGroups.TouchFolderOf(VrmBoneGroups.LowerBody));
            Assert.IsTrue(VrmBoneGroups.IsSensitiveFolder("chest"));
            Assert.IsTrue(VrmBoneGroups.IsSensitiveFolder("lower"));
            Assert.IsFalse(VrmBoneGroups.IsSensitiveFolder("body"));
            // 민감 클립은 중앙 저작 — 미러링 대상이 아니다
            Assert.IsFalse(VrmBoneGroups.ShouldMirrorTouch("chest", "RightArm"));
            Assert.IsFalse(VrmBoneGroups.ShouldMirrorTouch("lower", "RightLeg"));
        }

        [Test]
        public void HitPriority_SensitiveBeatsBodyEvenWhenFarther()
        {
            // 세부(민감) 콜라이더는 몸통 캡슐 안에 겹쳐 있다 — 거리가 조금 멀어도 세부가 이겨야 한다
            Assert.IsTrue(VrmBoneGroups.HitBeats(VrmBoneGroups.Chest, 1.02f, VrmBoneGroups.Body, 1.00f));
            Assert.IsFalse(VrmBoneGroups.HitBeats(VrmBoneGroups.Body, 1.00f, VrmBoneGroups.Chest, 1.02f));
            // 같은 우선순위끼리는 가까운 쪽
            Assert.IsTrue(VrmBoneGroups.HitBeats(VrmBoneGroups.Head, 0.9f, VrmBoneGroups.Body, 1.0f));
            Assert.IsFalse(VrmBoneGroups.HitBeats(VrmBoneGroups.Body, 1.1f, VrmBoneGroups.Head, 0.9f));
            // 첫 히트(비교 대상 없음)
            Assert.IsTrue(VrmBoneGroups.HitBeats(VrmBoneGroups.Body, 1.0f, null, float.MaxValue));
        }

        [Test]
        public void ColliderSpecs_ContainChestAndLowerBodySpheres()
        {
            bool chest = false, lower = false;
            foreach (var s in VrmBoneGroups.Colliders)
            {
                if (s.Group == VrmBoneGroups.Chest && s.To == HumanBodyBones.LastBone) chest = true;
                if (s.Group == VrmBoneGroups.LowerBody && s.From == HumanBodyBones.Hips && s.To == HumanBodyBones.LastBone) lower = true;
            }
            Assert.IsTrue(chest, "Chest 구 콜라이더 스펙 없음");
            Assert.IsTrue(lower, "LowerBody 구 콜라이더 스펙 없음");
        }

        [Test]
        public void Escalation_StagesRiseAndClampAndReset()
        {
            var e = new TouchEscalation();
            Assert.AreEqual(0, e.OnTouch("chest", 100f));   // 첫 터치
            Assert.AreEqual(1, e.OnTouch("chest", 103f));   // 10초 내 반복
            Assert.AreEqual(2, e.OnTouch("chest", 106f));
            Assert.AreEqual(2, e.OnTouch("chest", 109f));   // 상한 유지
            Assert.AreEqual(0, e.OnTouch("chest", 120f));   // 마지막(109) + 10초 초과 → 리셋
        }

        [Test]
        public void Escalation_GroupsAreIndependentAndClearable()
        {
            var e = new TouchEscalation();
            e.OnTouch("chest", 100f);
            Assert.AreEqual(0, e.OnTouch("lower", 101f), "그룹별 독립 카운트");
            Assert.AreEqual(1, e.OnTouch("chest", 102f));
            e.Clear();
            Assert.AreEqual(0, e.OnTouch("chest", 103f), "Clear 후 처음부터");
        }

        sealed class FakeClip : OpenMascotAI.Characters.Vrm.Motion.IVrmMotionClip
        {
            public string Name { get; set; } = "";
            public float Length => 1f; public float FadeInTime => 0.5f; public float FadeOutTime => 0.5f;
        }

        [Test]
        public void Scan_ParsesStagePrefixAndKnowsSensitiveParts()
        {
            Assert.Contains("chest", OpenMascotAI.Characters.Vrm.Motion.DefaultVrmaScan.Parts);
            Assert.Contains("lower", OpenMascotAI.Characters.Vrm.Motion.DefaultVrmaScan.Parts);
            Assert.AreEqual(0, OpenMascotAI.Characters.Vrm.Motion.DefaultVrmaScan.StageOfName("s0_cover_flinch.vrma"));
            Assert.AreEqual(2, OpenMascotAI.Characters.Vrm.Motion.DefaultVrmaScan.StageOfName("s2_swat_angry.vrma"));
            Assert.AreEqual(-1, OpenMascotAI.Characters.Vrm.Motion.DefaultVrmaScan.StageOfName("wave.vrma"), "접두사 없음 = 전 단계 공용");
            Assert.AreEqual(-1, OpenMascotAI.Characters.Vrm.Motion.DefaultVrmaScan.StageOfName("s9_x.vrma"), "정의 밖 단계는 공용 취급");
            Assert.AreEqual(0, OpenMascotAI.Characters.Vrm.Motion.DefaultVrmaScan.StageOfName("S0_x.vrma"), "대문자 접두사도 인식");
        }

        [Test]
        public void PickSensitiveUnion_PrefersStageThenCommon_AndStopsThere()
        {
            var set = new OpenMascotAI.Characters.Vrm.Motion.VrmMotionSet();
            var s0 = new FakeClip { Name = "s0_a.vrma" };
            var s2 = new FakeClip { Name = "s2_b.vrma" };
            var common = new FakeClip { Name = "plain.vrma" };
            set.DefaultTouchByPart["chest"] = new System.Collections.Generic.List<OpenMascotAI.Characters.Vrm.Motion.IVrmMotionClip> { s0, s2, common };
            Assert.AreSame(s0, set.PickSensitiveUnion(null, "chest", 0, null, () => 0, null));
            Assert.AreSame(s2, set.PickSensitiveUnion(null, "chest", 2, null, () => 0, null));
            // 단계 1 클립이 없다 → 공용(단계 토큰 없음)으로
            Assert.AreSame(common, set.PickSensitiveUnion(null, "chest", 1, null, () => 0, null));
            // 공용도 없으면 여기서 끝 — 다른 단계 클립을 억지로 끌어오지 않는다(스펙 2026-09-09 §4-2, 끄덕 폴백은 호출부).
            set.DefaultTouchByPart["chest"] = new System.Collections.Generic.List<OpenMascotAI.Characters.Vrm.Motion.IVrmMotionClip> { s0, s2 };
            Assert.IsNull(set.PickSensitiveUnion(null, "chest", 1, null, () => 0, null));
        }

        [Test]
        public void ShySynthetic_HasRecipeAndUsability()
        {
            Assert.IsTrue(OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.TryGetRecipe(
                OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.ShyKey, out var recipe));
            Assert.Greater(recipe.Length, 0);
            Assert.IsTrue(OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.IsUsable(
                OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.ShyKey, k => k == "surprised"));
            // 기존 로딩 합성 회귀 없음
            Assert.IsTrue(OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.TryGetRecipe(
                OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.LoadingKey, out _));
        }

        [Test]
        public void Manifest_NormalizeAppendsSensitiveGroups()
        {
            var m = CharacterManifest.FromJson("{\"schemaVersion\":2,\"displayName\":\"t\"}");
            bool chest = false, lower = false;
            foreach (var g in m.partGroups)
            {
                if (g.name == VrmBoneGroups.Chest) { chest = true; Assert.Contains(VrmBoneGroups.Chest, g.bones); }
                if (g.name == VrmBoneGroups.LowerBody) lower = true;
            }
            Assert.IsTrue(chest && lower, "기존 매니페스트에도 민감 그룹이 보충돼야 매핑 UI에 노출된다");
            // 이미 있으면 중복 추가하지 않는다
            var again = CharacterManifest.FromJson(UnityEngine.JsonUtility.ToJson(m));
            int count = 0;
            foreach (var g in again.partGroups) if (g.name == VrmBoneGroups.Chest) count++;
            Assert.AreEqual(1, count);
        }

        [Test]
        public void ProceduralReaction_DampsToZeroAndFadesCheek()
        {
            var r = new ProceduralTouchReaction();
            r.Start(stage: 0, now: 10f);
            Assert.IsTrue(r.IsActive(10.1f));
            var early = r.Sample(10.1f);
            Assert.IsTrue(early.CheekActive);
            Assert.Greater(early.Cheek, 0.5f, "홍조는 빠르게 올라온다");
            Assert.AreNotEqual(0f, early.BodyX, "몸 비틀림 진동");
            var end = r.Sample(10f + ProceduralTouchReaction.Duration);
            Assert.AreEqual(0f, end.Cheek, 0.05f, "끝에서 홍조 소거");
            Assert.AreEqual(0f, end.BodyX, 0.05f, "끝에서 진동 감쇠");
            Assert.IsFalse(r.IsActive(10f + ProceduralTouchReaction.Duration + 0.01f));
        }

        static int HeadShakeSignChanges(ProceduralTouchReaction r, float start)
        {
            int changes = 0, last = 0;
            for (int i = 0; i <= 600; i++)
            {
                float v = r.Sample(start + ProceduralTouchReaction.Duration * i / 600f).HeadX;
                int s = v > 0.05f ? 1 : v < -0.05f ? -1 : 0;
                if (s != 0 && last != 0 && s != last) changes++;
                if (s != 0) last = s;
            }
            return changes;
        }

        [Test]
        public void ProceduralReaction_ShakesHead_MoreWithStage()
        {
            // 스펙 2026-09-09 §6: 도리도리 단계 0 = 2회, 1 = 3회, 2 = 4회(부호 변화 3·5·7회 이상), 진폭도 커진다.
            var r = new ProceduralTouchReaction();
            r.Start(0, 0f); int c0 = HeadShakeSignChanges(r, 0f);
            r.Start(1, 100f); int c1 = HeadShakeSignChanges(r, 100f);
            r.Start(2, 200f); int c2 = HeadShakeSignChanges(r, 200f);
            Assert.GreaterOrEqual(c0, 3); Assert.GreaterOrEqual(c1, 5); Assert.GreaterOrEqual(c2, 7);
            Assert.Less(c0, c1); Assert.Less(c1, c2);
            float Peak(int stage, float start) { r.Start(stage, start); float m = 0f; for (int i = 0; i <= 600; i++) m = Mathf.Max(m, Mathf.Abs(r.Sample(start + ProceduralTouchReaction.Duration * i / 600f).HeadX)); return m; }
            Assert.Greater(Peak(2, 300f), Peak(0, 400f));
            Assert.LessOrEqual(Peak(2, 500f), 1f, "정규화 단위(−1..1)를 넘지 않는다");
        }

        [Test]
        public void ProceduralReaction_FaceChannels_TroubledThenAngry_NoBlushWhenAngry()
        {
            var r = new ProceduralTouchReaction();
            r.Start(1, 0f); var shy = r.Sample(0.4f);
            Assert.Greater(shy.Brow, 0f, "1단계 눈썹은 곤란(+)");
            Assert.Less(shy.Mouth, 0f);
            Assert.IsTrue(shy.CheekActive);
            r.Start(2, 10f); var angry = r.Sample(10.4f);
            Assert.Less(angry.Brow, -0.5f, "2단계 눈썹은 화남(−)");
            Assert.Less(angry.Mouth, shy.Mouth, "2단계 입꼬리가 더 내려간다");
            Assert.IsFalse(angry.CheekActive, "2단계는 홍조를 쓰지 않는다");
        }

        [Test]
        public void ProceduralReaction_RestartAtStage2_DropsBlushImmediately()
        {
            // 1단계 반응(1.8s)이 끝나기 전 빠른 재클릭으로 2단계가 시작되면, 직전 홍조를 이어받지 않고 즉시 꺼져야 한다
            // — CubismMotionDriver는 이 계약(CheekActive=false)을 보고 스냅샷에 남은 홍조를 0으로 지운다(스펙 2026-09-09 §6).
            var r = new ProceduralTouchReaction();
            r.Start(1, 0f);
            Assert.IsTrue(r.Sample(0.5f).CheekActive, "1단계 반응 진행 중엔 홍조가 켜져 있다");
            r.Start(2, 0.6f);   // 반응 수명(1.8s) 안에서 재시작
            Assert.IsFalse(r.Sample(0.7f).CheekActive, "2단계 재시작 직후 홍조는 꺼진다");
            Assert.AreEqual(0f, r.Sample(0.7f).Cheek, 1e-6f);
        }
    }
}
