using NUnit.Framework;
using ProjectLucia.Settings;

namespace ProjectLucia.Settings.Tests
{
    public class GraphicsRulesTests
    {
        [Test]
        public void MsaaSamples_MapsDropdownIndex()
        {
            Assert.AreEqual(2, GraphicsRules.MsaaSamples(0));
            Assert.AreEqual(4, GraphicsRules.MsaaSamples(1));
            Assert.AreEqual(8, GraphicsRules.MsaaSamples(2));
            Assert.AreEqual(0, GraphicsRules.MsaaSamples(-1), "범위 밖 → 0 (구 SetMsaaQuality 규칙)");
            Assert.AreEqual(0, GraphicsRules.MsaaSamples(3));
        }

        [Test]
        public void EngineMsaa_OnlyWhenMsaaMode()
        {
            var c = new GraphicsConfig { antiMode = 4, msaaQuality = 1 };
            Assert.AreEqual(4, GraphicsRules.EngineMsaa(c));
            c.antiMode = 1; // FXAA
            Assert.AreEqual(0, GraphicsRules.EngineMsaa(c), "MSAA 외 모드는 엔진 AA 끔");
        }

        [Test]
        public void PostProcessAaMode_MsaaMapsToNone()
        {
            // PostProcessLayer.Antialiasing: 0 None, 1 FXAA, 2 SMAA, 3 TAA — antiMode 0~3과 동일 배열
            Assert.AreEqual(0, GraphicsRules.PostProcessAaMode(new GraphicsConfig { antiMode = 0 }));
            Assert.AreEqual(1, GraphicsRules.PostProcessAaMode(new GraphicsConfig { antiMode = 1 }));
            Assert.AreEqual(3, GraphicsRules.PostProcessAaMode(new GraphicsConfig { antiMode = 3 }));
            Assert.AreEqual(0, GraphicsRules.PostProcessAaMode(new GraphicsConfig { antiMode = 4 }), "MSAA면 PPAA 없음");
        }

        [Test]
        public void TargetFps_MapsSlider30To300()
        {
            Assert.AreEqual(30, GraphicsRules.TargetFps(0f));
            Assert.AreEqual(300, GraphicsRules.TargetFps(1f));
            Assert.AreEqual(111, GraphicsRules.TargetFps(0.3f)); // Lerp(30,300,0.3)=111
        }

        [Test]
        public void FrameLimitActive_OnlyWithoutVsync()
        {
            Assert.IsTrue(GraphicsRules.FrameLimitActive(0));
            Assert.IsFalse(GraphicsRules.FrameLimitActive(1));
            Assert.IsFalse(GraphicsRules.FrameLimitActive(2));
        }
        [Test]
        public void EngineRenderingPath_MapsDropdownToUnityEnum()
        {
            // 드롭다운 0 버텍스릿 / 1 포워드 / 2 디퍼드. UnityEngine.RenderingPath는
            // VertexLit=0, Forward=1, DeferredLighting(구식 라이트 프리패스)=2, DeferredShading=3 —
            // 구 코드의 (RenderingPath)2 캐스팅은 구식 디퍼드였다. '디퍼드'는 DeferredShading이어야 한다.
            Assert.AreEqual(0, GraphicsRules.EngineRenderingPath(0));
            Assert.AreEqual(1, GraphicsRules.EngineRenderingPath(1));
            Assert.AreEqual(3, GraphicsRules.EngineRenderingPath(2));
            Assert.AreEqual(1, GraphicsRules.EngineRenderingPath(-1), "범위 밖 → Forward");
            Assert.AreEqual(1, GraphicsRules.EngineRenderingPath(9), "범위 밖 → Forward");
        }
    }
}
