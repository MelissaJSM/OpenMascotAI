using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Characters.AutoGen;

namespace OpenMascotAI.Characters.Tests
{
    public class Live2DParamResolverTests
    {
        internal static Live2DParamDescriptor P(string id, float min = -30f, float max = 30f, float def = 0f, string name = "")
            => new Live2DParamDescriptor { Id = id, Min = min, Max = max, Default = def, DisplayName = name };

        /// <summary>표준 전체 세트 — 카탈로그 테스트도 재사용한다.</summary>
        internal static List<Live2DParamDescriptor> StandardSet() => new List<Live2DParamDescriptor>
        {
            P("ParamAngleX"), P("ParamAngleY"), P("ParamAngleZ"),
            P("ParamBodyAngleX", -10f, 10f), P("ParamBodyAngleY", -10f, 10f), P("ParamBodyAngleZ", -10f, 10f),
            P("ParamEyeBallX", -1f, 1f), P("ParamEyeBallY", -1f, 1f),
            P("ParamEyeLSmile", 0f, 1f), P("ParamEyeRSmile", 0f, 1f),
            P("ParamBrowLY", -1f, 1f), P("ParamBrowRY", -1f, 1f),
            P("ParamBrowLForm", -1f, 1f), P("ParamBrowRForm", -1f, 1f),
            P("ParamBrowLAngle", -1f, 1f), P("ParamBrowRAngle", -1f, 1f),
            P("ParamMouthForm", -1f, 1f), P("ParamCheek", 0f, 1f), P("ParamBreath", 0f, 1f),
        };

        internal static readonly string[] LookOwned =
            { "ParamAngleX", "ParamAngleY", "ParamBodyAngleX", "ParamBodyAngleY", "ParamBodyAngleZ", "ParamEyeBallX", "ParamEyeBallY" };

        [Test]
        public void Resolve_StandardIds_MapsEveryRole()
        {
            var map = Live2DParamResolver.Resolve(StandardSet(), new string[0], LookOwned);
            foreach (Live2DRole role in System.Enum.GetValues(typeof(Live2DRole)))
                Assert.IsTrue(map.Has(role), role + " 미해석");
            Assert.AreEqual("ParamAngleZ", map.Roles[Live2DRole.HeadZ].Id);
            Assert.AreEqual("ParamBodyAngleX", map.Roles[Live2DRole.BodyX].Id);   // HeadX가 선점하지 않아야 한다
        }

        [Test]
        public void Resolve_LegacyUnderscoreIds_MapAsStandard()
        {
            var ps = new List<Live2DParamDescriptor> { P("PARAM_ANGLE_Z"), P("PARAM_MOUTH_FORM", -1f, 1f) };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            Assert.AreEqual("PARAM_ANGLE_Z", map.Roles[Live2DRole.HeadZ].Id);
            Assert.AreEqual("PARAM_MOUTH_FORM", map.Roles[Live2DRole.MouthForm].Id);
        }

        [Test]
        public void Resolve_BannedIds_AreNeverUsed()
        {
            var map = Live2DParamResolver.Resolve(StandardSet(), new[] { "ParamCheek", "ParamBreath" }, new string[0]);
            Assert.IsFalse(map.Has(Live2DRole.Cheek));
            Assert.IsFalse(map.Has(Live2DRole.Breath));
        }

        [Test]
        public void Resolve_LookOwnedIds_MarkExpressionForbidden()
        {
            var map = Live2DParamResolver.Resolve(StandardSet(), new string[0], LookOwned);
            Assert.IsTrue(map.ExpressionForbidden.Contains(Live2DRole.HeadX));
            Assert.IsTrue(map.ExpressionForbidden.Contains(Live2DRole.EyeBallY));
            Assert.IsFalse(map.ExpressionForbidden.Contains(Live2DRole.HeadZ));   // AngleZ는 시선 비소유
            Assert.IsFalse(map.ExpressionForbidden.Contains(Live2DRole.MouthForm));
        }

        [Test]
        public void Resolve_EachParamClaimedOnce()
        {
            var map = Live2DParamResolver.Resolve(StandardSet(), new string[0], new string[0]);
            var ids = map.Roles.Values.Select(p => p.Id).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count(), "한 파라미터가 두 역할에 배정됐다");
        }

        [Test]
        public void Resolve_NothingMatches_EmptyMap()
        {
            var ps = new List<Live2DParamDescriptor> { P("Param1"), P("Param2") };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            Assert.AreEqual(0, map.Roles.Count);
        }

        [Test]
        public void Resolve_BodyMarkedNames_NeverClaimHead()
        {
            // 몸/눈 마커가 있는 이름은 머리 행의 광역 키워드(각도x)에 도용되지 않는다.
            var ps = new List<Live2DParamDescriptor>
            {
                P("ParamA", -10f, 10f, name: "体の角度X"),
                P("ParamB", -1f, 1f, name: "눈동자 각도 X"),
            };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            Assert.AreEqual("ParamA", map.Roles[Live2DRole.BodyX].Id);
            Assert.IsFalse(map.Has(Live2DRole.HeadX), "머리 행이 몸/눈 파라미터를 훔쳤다");
        }

        [Test]
        public void Resolve_LeftoverBodyParam_DoesNotFallThroughToHead()
        {
            // 표준 BodyX가 이미 찼을 때 비표준 몸 파라미터가 HeadX로 흘러가면 안 된다 — 버려져야 한다.
            var ps = new List<Live2DParamDescriptor> { P("ParamBodyAngleX", -10f, 10f), P("MyBodyAngleX", -10f, 10f) };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            Assert.AreEqual("ParamBodyAngleX", map.Roles[Live2DRole.BodyX].Id);
            Assert.IsFalse(map.Has(Live2DRole.HeadX));
        }

        [Test]
        public void Norm_FoldsIdeographicSpaceAndFullWidth()
        {
            var ps = new List<Live2DParamDescriptor> { P("ParamC", -10f, 10f, name: "体の回転　Ｘ") };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            Assert.AreEqual("ParamC", map.Roles[Live2DRole.BodyX].Id);
        }

        [Test]
        public void NameHints_CoverEveryRole()
        {
            // 나중에 역할이 추가될 때 힌트 행 없이 조용히 출시되지 않게 고정한다(리플렉션으로 표를 읽는다).
            var field = typeof(Live2DParamResolver).GetField("NameHints",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var table = ((Live2DRole role, string[] kws)[])field.GetValue(null);
            CollectionAssert.AreEquivalent(System.Enum.GetValues(typeof(Live2DRole)), table.Select(h => h.role).Distinct().ToList());
        }

        [Test]
        public void Resolve_BannedId_AppearsInNoRole_OthersStillResolve()
        {
            var map = Live2DParamResolver.Resolve(StandardSet(), new[] { "ParamCheek", "ParamBreath" }, new string[0]);
            Assert.IsFalse(map.Roles.Values.Any(p => p.Id == "ParamCheek" || p.Id == "ParamBreath"));
            Assert.AreEqual(17, map.Roles.Count, "금지가 다른 역할까지 지웠다");
        }

        [Test]
        public void Resolve_AllNullInputs_ReturnsEmptyWithoutThrow()
        {
            var map = Live2DParamResolver.Resolve(null, null, null);
            Assert.AreEqual(0, map.Roles.Count);
        }

        [Test]
        public void Resolve_Cdi3Names_FallbackMatchesNonStandardIds()
        {
            var ps = new List<Live2DParamDescriptor>
            {
                P("Param1", name: "머리 좌우"), P("Param2", name: "머리 기울이기"),
                P("Param3", -10f, 10f, name: "体の回転X"), P("Param4", -1f, 1f, name: "口変形"),
                P("Param5", 0f, 1f, name: "頬染め"), P("Param6", 0f, 1f, name: "呼吸"),
            };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            Assert.AreEqual("Param1", map.Roles[Live2DRole.HeadX].Id);
            Assert.AreEqual("Param2", map.Roles[Live2DRole.HeadZ].Id);
            Assert.AreEqual("Param3", map.Roles[Live2DRole.BodyX].Id);
            Assert.AreEqual("Param4", map.Roles[Live2DRole.MouthForm].Id);
            Assert.AreEqual("Param5", map.Roles[Live2DRole.Cheek].Id);
            Assert.AreEqual("Param6", map.Roles[Live2DRole.Breath].Id);
        }

        [Test]
        public void Resolve_BodyClaimsBeforeHead_OnIdContains()
        {
            // 비표준 접두사 ID "MyBodyAngleX"는 "anglex"도 포함한다 — Body가 먼저 선점해야 HeadX로 오배정되지 않는다.
            var ps = new List<Live2DParamDescriptor> { P("MyBodyAngleX", -10f, 10f) };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            Assert.AreEqual("MyBodyAngleX", map.Roles[Live2DRole.BodyX].Id);
            Assert.IsFalse(map.Has(Live2DRole.HeadX));
        }

        [Test]
        public void Resolve_StandardWinsOverName()
        {
            // 표준 ID가 있으면 이름이 다른 역할을 가리켜도 표준이 이긴다(1단계가 먼저 선점).
            var ps = new List<Live2DParamDescriptor> { P("ParamAngleZ", name: "머리 좌우") };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            Assert.AreEqual("ParamAngleZ", map.Roles[Live2DRole.HeadZ].Id);
            Assert.IsFalse(map.Has(Live2DRole.HeadX));
        }

        [Test]
        public void Resolve_OfficialKoreanDisplayNames()
        {
            // Cubism 공식 한국어 cdi3 표기(이 리포의 Hiyori cdi3 실측) — 비표준 ID에 이 이름만 붙어도 해석돼야 한다.
            var ps = new List<Live2DParamDescriptor>
            {
                P("P1", -10f, 10f, name: "몸의 회전 X"), P("P2", 0f, 1f, name: "볼터치"), P("P3", -1f, 1f, name: "입 변형"),
                P("P4", -1f, 1f, name: "왼쪽 눈썹 모양"), P("P5", 0f, 1f, name: "오른쪽 눈 웃는 얼굴"), P("P6", name: "각도 Z"),
                P("P7", -1f, 1f, name: "눈알 Y"),
            };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            Assert.AreEqual("P1", map.Roles[Live2DRole.BodyX].Id);
            Assert.AreEqual("P2", map.Roles[Live2DRole.Cheek].Id);
            Assert.AreEqual("P3", map.Roles[Live2DRole.MouthForm].Id);
            Assert.AreEqual("P4", map.Roles[Live2DRole.BrowLForm].Id);
            Assert.AreEqual("P5", map.Roles[Live2DRole.EyeSmileR].Id);
            Assert.AreEqual("P6", map.Roles[Live2DRole.HeadZ].Id);
            Assert.AreEqual("P7", map.Roles[Live2DRole.EyeBallY].Id);
        }

        [Test]
        public void Resolve_OfficialEnglishAndChineseDisplayNames()
        {
            var ps = new List<Live2DParamDescriptor>
            {
                P("E1", -10f, 10f, name: "Body Rotation X"), P("C1", -10f, 10f, name: "身体旋转 Y"), P("C2", 0f, 1f, name: "脸红"),
                P("C3", -1f, 1f, name: "嘴 变形"), P("C4", -1f, 1f, name: "左眉 变形"), P("C5", 0f, 1f, name: "右眼 微笑"),
                P("C6", -1f, 1f, name: "眼珠 X"), P("C7", -1f, 1f, name: "左眉 上下"),
            };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            Assert.AreEqual("E1", map.Roles[Live2DRole.BodyX].Id);
            Assert.AreEqual("C1", map.Roles[Live2DRole.BodyY].Id);
            Assert.AreEqual("C2", map.Roles[Live2DRole.Cheek].Id);
            Assert.AreEqual("C3", map.Roles[Live2DRole.MouthForm].Id);
            Assert.AreEqual("C4", map.Roles[Live2DRole.BrowLForm].Id);
            Assert.AreEqual("C5", map.Roles[Live2DRole.EyeSmileR].Id);
            Assert.AreEqual("C6", map.Roles[Live2DRole.EyeBallX].Id);
            Assert.AreEqual("C7", map.Roles[Live2DRole.BrowLY].Id);
        }

        [Test]
        public void Resolve_HairOrLimbAngles_NeverClaimHead()
        {
            // "ParamHairAngleZ"·"팔 각도 X"는 anglez/각도x를 품지만 머리가 아니다 — 머리 행이 훔치면 갸웃이 머리카락을 돌린다.
            var ps = new List<Live2DParamDescriptor>
            {
                P("ParamHairAngleZ"), P("ParamArm1", name: "팔 각도 X"), P("ParamTail1", name: "尻尾の角度Y"),
            };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            Assert.IsFalse(map.Has(Live2DRole.HeadZ), "머리카락이 HeadZ로 배정됐다");
            Assert.IsFalse(map.Has(Live2DRole.HeadX), "팔이 HeadX로 배정됐다");
            Assert.IsFalse(map.Has(Live2DRole.HeadY), "꼬리가 HeadY로 배정됐다");
        }

        [Test]
        public void Resolve_UnifiedBrowForm_FillsLeftRoleOnly()
        {
            // LiveroiD_A-Y01 실측: 눈썹 모양이 좌우 통합 `ParamBrowForm | 困り眉` 하나 — L 역할에만 배정(R은 비움: 같은 ID를 두 역할에
            // 넣으면 표정 Add가 두 번 더해진다). 좌우 표지가 있는 이름은 통합 힌트를 타지 않는다.
            var ps = new List<Live2DParamDescriptor>
            {
                P("ParamBrowForm", 0f, 1f, name: "困り眉"), P("ParamEyeSmile", 0f, 1f, name: "目　笑顔"),
                P("ParamBrowLY", -1f, 1f, name: "左眉　上下"), P("ParamBrowRY", -1f, 1f, name: "右眉　上下"),
            };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            Assert.AreEqual("ParamBrowForm", map.Roles[Live2DRole.BrowLForm].Id);
            Assert.IsFalse(map.Has(Live2DRole.BrowRForm), "통합 파라미터가 R에도 들어갔다(델타 2배)");
            Assert.AreEqual("ParamEyeSmile", map.Roles[Live2DRole.EyeSmileL].Id);
            Assert.IsFalse(map.Has(Live2DRole.EyeSmileR));
            Assert.AreEqual("ParamBrowLY", map.Roles[Live2DRole.BrowLY].Id);
            Assert.AreEqual("ParamBrowRY", map.Roles[Live2DRole.BrowRY].Id);
        }

        [Test]
        public void Resolve_UnifiedHint_DoesNotStealWhenOneSideAlreadyResolved()
        {
            // 왼눈썹 모양이 표준으로 잡혀 있으면 표지 없는 "眉変形"은 통합이 아니라 정체불명 — 건드리지 않는다.
            var ps = new List<Live2DParamDescriptor> { P("ParamBrowLForm", -1f, 1f), P("ParamX", -1f, 1f, name: "眉変形") };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            Assert.AreEqual("ParamBrowLForm", map.Roles[Live2DRole.BrowLForm].Id);
            Assert.IsFalse(map.Roles.Values.Any(p => p.Id == "ParamX"));
        }

        [Test]
        public void Norm_FoldsFullWidthUnderscoreBeforeStripping()
        {
            // 전각 밑줄(＿)은 접힌 뒤 제거돼야 한다 — 접기 전에 제거 검사를 하면 param_angle_x로 남아 미해석된다.
            var ps = new List<Live2DParamDescriptor> { P("ＰＡＲＡＭ＿ＡＮＧＬＥ＿Ｘ") };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            Assert.AreEqual("ＰＡＲＡＭ＿ＡＮＧＬＥ＿Ｘ", map.Roles[Live2DRole.HeadX].Id);
        }
    }
}
