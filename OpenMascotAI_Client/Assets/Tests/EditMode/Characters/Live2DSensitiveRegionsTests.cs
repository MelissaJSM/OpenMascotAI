using NUnit.Framework;
using OpenMascotAI.Characters.AutoGen;
using OpenMascotAI.Characters.Vrm;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    public class Live2DSensitiveRegionsTests
    {
        // 전신 모델 가정(모델 단위 임의): 눈 중심 y=1.0, 입 중심 y=0.9 → d=0.1, H=0.28, 턱=0.845. 모델 바닥 y=-0.6.
        static readonly Rect Eyes = Rect.MinMaxRect(-0.12f, 0.97f, 0.12f, 1.03f);
        static readonly Rect Mouth = Rect.MinMaxRect(-0.03f, 0.88f, 0.03f, 0.92f);
        static readonly Rect FullBody = Rect.MinMaxRect(-0.5f, -0.6f, 0.5f, 1.3f);

        [Test]
        public void Estimate_FullBody_PutsChestAndLowerBelowChin()
        {
            var r = Live2DSensitiveRegions.Estimate(Eyes, Mouth, FullBody);
            Assert.IsTrue(r.Chest.HasValue, "가슴 영역 없음");
            Assert.IsTrue(r.Lower.HasValue, "아래 영역 없음");
            float d = 0.1f, H = Live2DSensitiveRegions.HeadPerEyeMouth * d, chin = 0.9f - Live2DSensitiveRegions.ChinBelowMouth * d;
            Assert.AreEqual(chin - Live2DSensitiveRegions.ChestTop * H, r.Chest.Value.yMax, 1e-4f);
            Assert.AreEqual(chin - Live2DSensitiveRegions.ChestBottom * H, r.Chest.Value.yMin, 1e-4f);
            Assert.AreEqual(chin - Live2DSensitiveRegions.LowerTop * H, r.Lower.Value.yMax, 1e-4f);
            Assert.AreEqual(chin - Live2DSensitiveRegions.LowerBottom * H, r.Lower.Value.yMin, 1e-4f);
            Assert.AreEqual(0f, r.Chest.Value.center.x, 1e-4f, "얼굴 중심 x를 따른다");
            Assert.Less(r.Lower.Value.yMax, r.Chest.Value.yMin, "두 영역은 겹치지 않는다");
        }

        [Test]
        public void Estimate_HalfBody_HasNoLowerRegion()
        {
            // 반신(허리까지): 모델 바닥이 턱 아래 2.6H에 못 미치면 아래 영역을 만들지 않는다.
            var half = Rect.MinMaxRect(-0.5f, 0.3f, 0.5f, 1.3f);
            var r = Live2DSensitiveRegions.Estimate(Eyes, Mouth, half);
            Assert.IsTrue(r.Chest.HasValue);
            Assert.IsFalse(r.Lower.HasValue);
        }

        [Test]
        public void Estimate_ClampsToModelBounds_AndDropsSlivers()
        {
            // 모델이 가슴 띠 중간에서 끝나면 클램프, 너무 얇게 남으면(0.1H 미만) 버린다.
            float d = 0.1f, H = Live2DSensitiveRegions.HeadPerEyeMouth * d, chin = 0.9f - Live2DSensitiveRegions.ChinBelowMouth * d;
            var cutMid = Rect.MinMaxRect(-0.5f, chin - 0.9f * H, 0.5f, 1.3f);
            var r = Live2DSensitiveRegions.Estimate(Eyes, Mouth, cutMid);
            Assert.IsTrue(r.Chest.HasValue);
            Assert.AreEqual(cutMid.yMin, r.Chest.Value.yMin, 1e-4f);
            var cutTop = Rect.MinMaxRect(-0.5f, chin - 0.45f * H, 0.5f, 1.3f);   // 0.05H만 남음
            Assert.IsFalse(Live2DSensitiveRegions.Estimate(Eyes, Mouth, cutTop).Chest.HasValue);
        }

        [Test]
        public void Estimate_WithoutMouth_UsesEyeHeightFallback()
        {
            var r = Live2DSensitiveRegions.Estimate(Eyes, null, FullBody);
            Assert.IsTrue(r.Chest.HasValue);
            float d = Eyes.height * Live2DSensitiveRegions.MouthlessEyeHeightFactor, H = Live2DSensitiveRegions.HeadPerEyeMouth * d;
            float my = Eyes.center.y - d, chin = my - Live2DSensitiveRegions.ChinBelowMouth * d;
            Assert.AreEqual(chin - Live2DSensitiveRegions.ChestTop * H, r.Chest.Value.yMax, 1e-4f);
        }

        static void AssertSameRegions(Live2DSensitiveRegions expected, Live2DSensitiveRegions actual)
        {
            Assert.AreEqual(expected.Chest, actual.Chest, "가슴");
            Assert.AreEqual(expected.Lower, actual.Lower, "아래");
            Assert.AreEqual(expected.Head, actual.Head, "머리");
            Assert.AreEqual(expected.Body, actual.Body, "몸");
        }

        [Test]
        public void Estimate_WithUsableMouth_ReportsMouthUsed()
        {
            Assert.IsTrue(Live2DSensitiveRegions.Estimate(Eyes, Mouth, FullBody).MouthUsed);
            Assert.IsFalse(Live2DSensitiveRegions.Estimate(Eyes, null, FullBody).MouthUsed);
        }

        [Test]
        public void Estimate_MouthAboveEyes_IgnoresTheMouth()
        {
            // 입 모양 파라미터가 눈썹을 같이 움직이는 모델에서 "입"이 눈 위로 잡힌다 — 통째로 포기하지 않고 입 없이 추정한다.
            var badMouth = Rect.MinMaxRect(-0.03f, 1.1f, 0.03f, 1.14f);
            var r = Live2DSensitiveRegions.Estimate(Eyes, badMouth, FullBody);
            Assert.IsTrue(r.Head.HasValue);
            Assert.IsFalse(r.MouthUsed);
            AssertSameRegions(Live2DSensitiveRegions.Estimate(Eyes, null, FullBody), r);
        }

        [Test]
        public void Estimate_MouthTooCloseBelowEyes_IgnoresTheMouth()
        {
            // 눈 높이(0.06)의 0.3배(0.018)도 안 떨어진 "입" — 눈·눈썹과 섞인 것이다.
            var tooClose = Rect.MinMaxRect(-0.03f, 0.98f, 0.03f, 1.0f);   // 중심 0.99, 눈 중심 1.0
            var r = Live2DSensitiveRegions.Estimate(Eyes, tooClose, FullBody);
            Assert.IsFalse(r.MouthUsed);
            AssertSameRegions(Live2DSensitiveRegions.Estimate(Eyes, null, FullBody), r);
        }

        [Test]
        public void Estimate_HeadTallerThanTheModel_YieldsNothing()
        {
            // 눈을 잘못 짚어(다른 부위가 섞여) "눈"이 세로로 길면 머리가 모델보다 커진다 — 엉뚱한 영역을 내느니 없는 편이 낫다.
            var hugeEyes = Rect.MinMaxRect(-0.3f, 0.5f, 0.4f, 1.03f);   // 높이 0.53 → d = 0.85, H = 2.37 > 모델 키 1.9
            var r = Live2DSensitiveRegions.Estimate(hugeEyes, null, FullBody);
            Assert.IsFalse(r.Chest.HasValue); Assert.IsFalse(r.Lower.HasValue);
            Assert.IsFalse(r.Head.HasValue); Assert.IsFalse(r.Body.HasValue);
            Assert.IsNull(r.Classify(new Vector2(0f, 0.5f), true, true, true, true));
        }

        [Test]
        public void Classify_ReturnsTokens_RespectsEnableFlags_AndBoundary()
        {
            var r = Live2DSensitiveRegions.Estimate(Eyes, Mouth, FullBody);
            var chestPt = r.Chest.Value.center; var lowerPt = r.Lower.Value.center;
            Assert.AreEqual(VrmBoneGroups.Chest, r.Classify(chestPt, true, true, true, true));
            Assert.AreEqual(VrmBoneGroups.LowerBody, r.Classify(lowerPt, true, true, true, true));
            Assert.IsNull(r.Classify(chestPt, false, true, false, false), "가슴 비활성(사용자 지정)이면 토큰 없음");
            Assert.IsNull(r.Classify(lowerPt, true, false, false, false));
            Assert.IsNull(r.Classify(new Vector2(0f, 1.0f), true, true, false, false), "얼굴은 민감 영역이 아니다");
            Assert.IsNull(r.Classify(new Vector2(r.Chest.Value.xMax + 0.01f, chestPt.y), true, true, false, false), "가로 경계 밖");
        }

        [Test]
        public void Estimate_HeadAndBody_FromFaceAnchor()
        {
            var r = Live2DSensitiveRegions.Estimate(Eyes, Mouth, FullBody);
            float d = 0.1f, H = Live2DSensitiveRegions.HeadPerEyeMouth * d, chin = 0.9f - Live2DSensitiveRegions.ChinBelowMouth * d, ey = 1.0f;
            Assert.IsTrue(r.Head.HasValue); Assert.IsTrue(r.Body.HasValue);
            Assert.AreEqual(chin, r.Head.Value.yMin, 1e-4f);
            Assert.AreEqual(Mathf.Min(ey + Live2DSensitiveRegions.HeadTopAboveEye * H, FullBody.yMax), r.Head.Value.yMax, 1e-4f);
            Assert.AreEqual(Mathf.Max(-Live2DSensitiveRegions.HeadHalfWidth * H, FullBody.xMin), r.Head.Value.xMin, 1e-4f);
            Assert.AreEqual(FullBody.yMin, r.Body.Value.yMin, 1e-4f);
            Assert.AreEqual(chin, r.Body.Value.yMax, 1e-4f);
            Assert.AreEqual(FullBody.xMin, r.Body.Value.xMin, 1e-4f); Assert.AreEqual(FullBody.xMax, r.Body.Value.xMax, 1e-4f);
        }

        [Test]
        public void Classify_Order_ChestLowerHeadBody_AndFlags()
        {
            var r = Live2DSensitiveRegions.Estimate(Eyes, Mouth, FullBody);
            var chestPt = r.Chest.Value.center; var lowerPt = r.Lower.Value.center;
            var headPt = new Vector2(0f, 1.0f);   // 눈 높이 = 머리
            var bodyPt = new Vector2(0.45f, r.Chest.Value.center.y);   // 가슴 띠 높이지만 가슴 폭 밖 → 몸
            Assert.AreEqual(VrmBoneGroups.Chest, r.Classify(chestPt, true, true, true, true), "가슴 띠 안은 몸이 아니라 가슴");
            Assert.AreEqual(VrmBoneGroups.LowerBody, r.Classify(lowerPt, true, true, true, true));
            Assert.AreEqual(VrmBoneGroups.Head, r.Classify(headPt, true, true, true, true));
            Assert.AreEqual(VrmBoneGroups.Body, r.Classify(bodyPt, true, true, true, true));
            Assert.AreEqual(VrmBoneGroups.Body, r.Classify(chestPt, false, true, true, true), "가슴 비활성이면 그 점은 몸");
            Assert.IsNull(r.Classify(headPt, true, true, false, true));
            Assert.IsNull(r.Classify(bodyPt, true, true, true, false));
            Assert.IsNull(r.Classify(new Vector2(0f, 1.5f), true, true, true, true), "모델 위쪽 밖");
        }

        static CharacterManifest ManifestWithChestDrawable(params string[] prefixes)
            => new CharacterManifest
            {
                partGroups = new[] { new PartGroup { name = VrmBoneGroups.Chest, bones = new string[0], motions = new string[0], drawableIdPrefixes = prefixes } }
            };

        [Test]
        public void ClassifyRespectingPrefixes_ClaimedDrawable_BeatsHeadAndBodyRegions()
        {
            // 회귀(민감 터치 스펙 §3-4): 가슴 드로어블을 Chest에 직접 지정하면 가슴 자동 영역이 꺼져 그 점이 몸으로
            // 떨어지는데, 그러면 접두사 매칭(가슴 단계 반응)이 아니라 몸 그룹이 반응해 버렸다 → 지정 드로어블은 null을 준다.
            var r = Live2DSensitiveRegions.Estimate(Eyes, Mouth, FullBody);
            var chestPt = r.Chest.Value.center;
            var headPt = new Vector2(0f, 1.0f);
            var claimed = ManifestWithChestDrawable("ArtMesh12");

            Assert.IsNull(r.ClassifyRespectingPrefixes(chestPt, claimed, "ArtMesh12"), "지정 드로어블 > 자동 몸 영역");
            Assert.AreEqual(VrmBoneGroups.Body, r.ClassifyRespectingPrefixes(chestPt, claimed, "ArtMesh99"), "임자 없는 드로어블은 그대로 몸");
            Assert.IsNull(r.ClassifyRespectingPrefixes(headPt, claimed, "ArtMesh12"), "머리 사각형 안이어도 지정 드로어블이 이긴다");
            Assert.AreEqual(VrmBoneGroups.Head, r.ClassifyRespectingPrefixes(headPt, claimed, "ArtMesh99"));

            // 가슴 그룹에 지정이 없으면(자동 영역 활성) 지금 우선순위 그대로 — 가슴 토큰.
            var none = ManifestWithChestDrawable(new string[0]);
            Assert.AreEqual(VrmBoneGroups.Chest, r.ClassifyRespectingPrefixes(chestPt, none, "ArtMesh12"));
            Assert.IsNull(r.ClassifyRespectingPrefixes(chestPt, null, "ArtMesh12"), "매니페스트 없으면 판정 안 함");
        }

        [Test]
        public void IsDrawableClaimed_MatchesPrefixOrdinal()
        {
            var m = ManifestWithChestDrawable("ArtMesh12");
            Assert.IsTrue(m.IsDrawableClaimed("ArtMesh12"));
            Assert.IsTrue(m.IsDrawableClaimed("ArtMesh120"), "접두사 매칭(FindPartGroup과 같은 규칙)");
            Assert.IsFalse(m.IsDrawableClaimed("artmesh12"), "Ordinal — 대소문자 구분");
            Assert.IsFalse(m.IsDrawableClaimed("ArtMesh1"));
            Assert.IsFalse(m.IsDrawableClaimed(null));
            Assert.IsFalse(ManifestWithChestDrawable(new string[0]).IsDrawableClaimed("ArtMesh12"));
            Assert.IsFalse(new CharacterManifest().IsDrawableClaimed("ArtMesh12"));
        }

        [Test]
        public void Describe_MentionsHeadAndBody()
        {
            var s = Live2DSensitiveRegions.Estimate(Eyes, Mouth, FullBody).Describe();
            StringAssert.Contains("머리", s); StringAssert.Contains("몸", s);
        }

        [Test]
        public void Describe_MentionsBothRegionsOrAbsence()
        {
            var full = Live2DSensitiveRegions.Estimate(Eyes, Mouth, FullBody).Describe();
            StringAssert.Contains("가슴", full); StringAssert.Contains("아래", full);
            var none = Live2DSensitiveRegions.Estimate(Eyes, Mouth, Rect.MinMaxRect(-0.5f, 0.3f, 0.5f, 1.3f)).Describe();
            StringAssert.Contains("아래 없음", none);
        }
    }
}
