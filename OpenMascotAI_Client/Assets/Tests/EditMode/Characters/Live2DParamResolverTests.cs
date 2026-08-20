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
    }
}
