using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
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

        // ── K4 (P20·P22·P24) ──────────────────────────────────────────────
        [Test]
        public void DefaultFrameLimit_Is60Fps()
        {
            // 결정 G1: 새 설치의 프레임 제한은 60fps(구 기본 0.3 = 111fps). 슬라이더 값은 (60-30)/270.
            Assert.AreEqual(60, GraphicsRules.DefaultFps);
            Assert.AreEqual((60f - 30f) / 270f, GraphicsRules.DefaultFrameLimit01, 1e-6f);
            Assert.AreEqual(60, GraphicsRules.TargetFps(GraphicsRules.DefaultFrameLimit01));
        }

        [TestCase(30)]
        [TestCase(45)]
        [TestCase(60)]
        [TestCase(111)]
        [TestCase(144)]
        [TestCase(300)]
        public void FrameLimitFor_IsInverseOfTargetFps(int fps)
        {
            Assert.AreEqual(fps, GraphicsRules.TargetFps(GraphicsRules.FrameLimitFor(fps)));
        }

        [Test]
        public void FrameLimitFor_ClampsOutOfRange()
        {
            Assert.AreEqual(0f, GraphicsRules.FrameLimitFor(10), 1e-6f);
            Assert.AreEqual(1f, GraphicsRules.FrameLimitFor(1000), 1e-6f);
        }

        [Test]
        public void FrameLimitOnPresetPick_ZeroKeepsCurrent_OtherwiseMovesToSuggestedFps()
        {
            // 프리셋의 권장 fps가 0(High 이상·커스텀)이면 사용자가 맞춰 둔 값을 건드리지 않는다.
            Assert.AreEqual(0.3f, GraphicsRules.FrameLimitOnPresetPick(0, 0.3f), 1e-6f);
            Assert.AreEqual(0.9f, GraphicsRules.FrameLimitOnPresetPick(-5, 0.9f), 1e-6f);
            // VeryLow 30 · Low 45 · Medium 60 (결정 G2) — 수직 동기 대신 이 값으로 프레임을 묶는다.
            Assert.AreEqual(30, GraphicsRules.TargetFps(GraphicsRules.FrameLimitOnPresetPick(30, 0.9f)));
            Assert.AreEqual(45, GraphicsRules.TargetFps(GraphicsRules.FrameLimitOnPresetPick(45, 0.9f)));
            Assert.AreEqual(60, GraphicsRules.TargetFps(GraphicsRules.FrameLimitOnPresetPick(60, 0.3f)));
        }

        [Test]
        public void TargetFrameRateFor_OnlyWithoutVsync()
        {
            // 인트로·메인 공통 프레임 페이싱(K4 검토): 수직 동기 없음이면 슬라이더 fps, 수직 동기가 있으면 목표 fps를 정하지 않는다(Unity가 무시).
            Assert.AreEqual(60, GraphicsRules.TargetFrameRateFor(new GraphicsConfig { vsync = 0 }, GraphicsRules.DefaultFrameLimit01));
            Assert.AreEqual(30, GraphicsRules.TargetFrameRateFor(new GraphicsConfig { vsync = 0 }, 0f));
            Assert.IsNull(GraphicsRules.TargetFrameRateFor(new GraphicsConfig { vsync = 1 }, 0.5f));
            Assert.IsNull(GraphicsRules.TargetFrameRateFor(new GraphicsConfig { vsync = 2 }, 0.5f));
            Assert.IsNull(GraphicsRules.TargetFrameRateFor(null, 0.5f));
        }

        [Test]
        public void FpsLabel_PutsTheUnitOnTheTargetFps()
        {
            // 스펙 2026-10-16 character-app-ui §3-2 — 최대 프레임 "60fps"(숫자에는 단위)
            Assert.AreEqual("60fps", GraphicsRules.FpsLabel(GraphicsRules.DefaultFrameLimit01));
            Assert.AreEqual("30fps", GraphicsRules.FpsLabel(0f));
            Assert.AreEqual("300fps", GraphicsRules.FpsLabel(1f));
            Assert.AreEqual("300fps", GraphicsRules.FpsLabel(7f), "슬라이더 밖은 자른다(TargetFps)");
        }

        [Test]
        public void PostProcessLayerNeeded_OnlyForPostProcessAa()
        {
            // 효과 없는 PostProcessLayer도 매 프레임 전체 화면 복사 2회 + 합성 1회를 돌린다(P24) — 후처리 AA를 쓸 때만 켠다.
            Assert.IsFalse(GraphicsRules.PostProcessLayerNeeded(new GraphicsConfig { antiMode = 0 }), "AA 없음");
            Assert.IsTrue(GraphicsRules.PostProcessLayerNeeded(new GraphicsConfig { antiMode = 1 }), "FXAA");
            Assert.IsTrue(GraphicsRules.PostProcessLayerNeeded(new GraphicsConfig { antiMode = 2 }), "SMAA");
            Assert.IsTrue(GraphicsRules.PostProcessLayerNeeded(new GraphicsConfig { antiMode = 3 }), "TAA");
            Assert.IsFalse(GraphicsRules.PostProcessLayerNeeded(new GraphicsConfig { antiMode = 4 }), "MSAA는 엔진 AA라 레이어 불필요");
            Assert.IsFalse(GraphicsRules.PostProcessLayerNeeded(null));
        }
    }
}
