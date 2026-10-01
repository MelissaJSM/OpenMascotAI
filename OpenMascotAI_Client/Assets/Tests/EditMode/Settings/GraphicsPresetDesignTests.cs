using NUnit.Framework;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.Settings.Tests
{
    /// <summary>
    /// 프리셋 에셋의 설계 계약 검증 (2026-08-14 재설계).
    /// 배경: 2D 라인아트 앱에서 후처리 AA(FXAA/TAA)는 화면 전체를 블러시켜
    /// "품질을 낮췄는데 선명해지는" 비단조성을 만들었다(VeryLow 역전 실측).
    /// 개별 수치는 인스펙터에서 자유 조정 가능하므로 고정하지 않고,
    /// 위반 시 사용자 가시 결함이 되는 불변식만 고정한다.
    /// </summary>
    public class GraphicsPresetDesignTests
    {
        static GraphicsPresetLibrary LoadLibrary()
        {
            var lib = Resources.Load<GraphicsPresetLibrary>(GraphicsPresetLibrary.ResourcesPath);
            Assert.IsNotNull(lib, "GraphicsPresetLibrary.asset이 Resources에 있어야 한다");
            return lib;
        }

        [Test]
        public void Library_HasSixPresets_OrderedByQualityLevel()
        {
            var lib = LoadLibrary();
            Assert.AreEqual(6, lib.presets.Count);
            for (int i = 0; i < lib.presets.Count; i++)
            {
                Assert.IsNotNull(lib.presets[i], $"프리셋 {i} 에셋 누락");
                Assert.AreEqual(i, lib.presets[i].config.qualityLevel,
                    $"{lib.presets[i].displayName}: qualityLevel은 라이브러리 인덱스와 일치해야 한다");
            }
        }

        [Test]
        public void Presets_NeverUseBlurringPostAa()
        {
            // FXAA(1)·TAA(3)는 2D 라인아트를 블러시켜 '낮은 프리셋이 더 선명한' 역전을 만든다.
            // 프리셋은 None(0)/SMAA(2)/MSAA(4)만 허용 — Custom은 사용자 자유.
            var lib = LoadLibrary();
            foreach (var preset in lib.presets)
            {
                int anti = preset.config.antiMode;
                Assert.IsTrue(anti == 0 || anti == 2 || anti == 4,
                    $"{preset.displayName}: 블러형 후처리 AA(FXAA/TAA) 금지 (antiMode={anti})");
            }
        }

        [Test]
        public void Presets_MsaaRequiresNonDeferredPath()
        {
            // MSAA는 Deferred에서 무효 — 죽은 조합이 프리셋에 있으면 'AA 켜짐'이 거짓말이 된다.
            var lib = LoadLibrary();
            foreach (var preset in lib.presets)
            {
                if (GraphicsRules.IsMsaa(preset.config.antiMode))
                    Assert.AreNotEqual(2, preset.config.renderingPath,
                        $"{preset.displayName}: MSAA + Deferred는 무효 조합");
            }
        }
        [Test]
        public void LowerPresets_UseFrameLimitInsteadOfVsync()
        {
            // 결정 G2(P22): 수직 동기 1·2는 144Hz 모니터에서 144·72fps가 되어 저사양 프리셋이 High보다 더 많이 그렸다.
            // VeryLow·Low·Medium은 수직 동기를 끄고, 고를 때 프레임 제한 슬라이더를 권장 fps(30·45·60)로 옮긴다.
            var lib = LoadLibrary();
            int[] expected = { 30, 45, 60 };
            for (int i = 0; i < expected.Length; i++)
            {
                var p = lib.presets[i];
                Assert.AreEqual(0, p.config.vsync, $"{p.displayName}: 수직 동기 대신 프레임 제한");
                Assert.AreEqual(expected[i], p.suggestedFps, $"{p.displayName}: 권장 fps");
                Assert.AreEqual(expected[i], lib.SuggestedFpsOf(i));
            }
            for (int i = expected.Length; i < lib.presets.Count; i++)
                Assert.AreEqual(0, lib.presets[i].suggestedFps, $"{lib.presets[i].displayName}: High 이상은 프레임 제한을 건드리지 않는다");
        }

        [Test]
        public void UpToHigh_HaveNoMsaa_TopTiersKeepMsaa8x()
        {
            // 결정 G2(P21): 기본 High의 MSAA 4x는 Live2D 가장자리를 1배 화면에서 알아보기 어려워 껐다. Medium(2x)도 끈다 —
            // 남겨 두면 Medium이 High보다 무거워지는 역전(2026-08 재설계가 막으려던 것, K4 검토). VeryHigh·Ultra는 8x 유지.
            var lib = LoadLibrary();
            for (int i = 0; i <= 3; i++)
            {
                Assert.IsFalse(GraphicsRules.IsMsaa(lib.presets[i].config.antiMode), $"{lib.presets[i].displayName}: MSAA 없음");
                Assert.AreEqual(0, GraphicsRules.EngineMsaa(lib.presets[i].config));
            }
            for (int i = 4; i < lib.presets.Count; i++)
                Assert.AreEqual(8, GraphicsRules.EngineMsaa(lib.presets[i].config), $"{lib.presets[i].displayName}: MSAA 8x 유지");
        }

        [Test]
        public void EveryPreset_HasAFrameCap_NewInstallIs60Fps()
        {
            // 인트로는 그래픽 탭 전체 적용이 없어 프레임 페이싱만 따로 적용한다(K4 검토) — 어떤 프리셋이든 상한이 있어야 하고,
            // 새 설치(High·기본 슬라이더)는 60fps다. 독립 실행형 기본 품질 레벨(Medium)의 수직 동기가 0이라 이게 없으면 인트로가 무제한으로 그린다.
            var lib = LoadLibrary();
            var fresh = new GraphicsSettings();
            Assert.AreEqual(60, GraphicsRules.TargetFrameRateFor(GraphicsPresetLibrary.Resolve(lib, fresh), fresh.frameLimit));
            for (int i = 0; i < lib.presets.Count; i++)
                Assert.IsNotNull(GraphicsRules.TargetFrameRateFor(lib.presets[i].config, fresh.frameLimit), $"{lib.presets[i].displayName}: 프레임 상한");
        }

        [Test]
        public void SuggestedFpsOf_OutOfRangeOrMissing_IsZero()
        {
            var lib = LoadLibrary();
            Assert.AreEqual(0, lib.SuggestedFpsOf(-1));
            Assert.AreEqual(0, lib.SuggestedFpsOf(GraphicsSettings.CustomPresetId), "커스텀은 권장 fps 없음");
            Assert.AreEqual(0, lib.SuggestedFpsOf(99));
        }

        [Test]
        public void Resolve_NonCustomReturnsLibraryConfig_CustomReturnsCustom()
        {
            var lib = LoadLibrary();
            var gfx = new GraphicsSettings();
            for (int i = 0; i < lib.presets.Count; i++)
            {
                gfx.presetId = i;
                Assert.AreSame(lib.presets[i].config, GraphicsPresetLibrary.Resolve(lib, gfx),
                    $"presetId {i} → 라이브러리 에셋 config(공유 인스턴스)");
            }
            gfx.presetId = GraphicsSettings.CustomPresetId;
            Assert.AreSame(gfx.custom, GraphicsPresetLibrary.Resolve(lib, gfx), "Custom → 저장된 커스텀 값");
        }

        [Test]
        public void Resolve_MissingLibraryOrPreset_FallsBackToCustom()
        {
            var gfx = new GraphicsSettings { presetId = 2 };
            Assert.AreSame(gfx.custom, GraphicsPresetLibrary.Resolve(null, gfx), "라이브러리 없음 → 커스텀 폴백");
            var empty = UnityEngine.ScriptableObject.CreateInstance<GraphicsPresetLibrary>();
            try
            {
                Assert.AreSame(gfx.custom, GraphicsPresetLibrary.Resolve(empty, gfx), "프리셋 누락 → 커스텀 폴백");
            }
            finally { UnityEngine.Object.DestroyImmediate(empty); }
        }
    }
}
