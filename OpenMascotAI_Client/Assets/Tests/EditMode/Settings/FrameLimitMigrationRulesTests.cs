using NUnit.Framework;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.Settings.Tests
{
    /// <summary>
    /// 저장 프레임 제한 일회 이관(G18 사용자 확인, K11). K4가 VeryLow·Low·Medium의 수직 동기를 꺼서, 업데이트 전 그 프리셋에 옛 기본값 0.3(111fps)이
    /// 저장된 사용자는 업데이트 뒤 111fps로 돌았다 — 그 경우만 프리셋을 고를 때와 같은 값(30·45·60fps)으로 한 번 옮긴다.
    /// 새 설치·High 이상·Custom·직접 바꾼 값은 그대로 두고, 표식은 첫 판정 때 세워 다시 건드리지 않는다.
    /// </summary>
    public class FrameLimitMigrationRulesTests
    {
        /// <summary>출하 프리셋의 권장 fps(VeryLow 30·Low 45·Medium 60, 나머지 0) — 실제 에셋은 RealPresetLibrary 테스트가 본다.</summary>
        static int Fps(int presetId) => presetId == 0 ? 30 : presetId == 1 ? 45 : presetId == 2 ? 60 : 0;

        static GraphicsSettings Saved(int presetId, float frameLimit) => new GraphicsSettings { presetId = presetId, frameLimit = frameLimit };

        [Test]
        public void LegacyDefault_IsTheOld111FpsValue_AndOnlyThatValue()
        {
            Assert.AreEqual(111, GraphicsRules.TargetFps(FrameLimitMigrationRules.LegacyDefaultFrameLimit01), "K4 전 기본 0.3 = 111fps");
            Assert.IsTrue(FrameLimitMigrationRules.IsLegacyDefault(0.3f));
            Assert.IsFalse(FrameLimitMigrationRules.IsLegacyDefault(GraphicsRules.DefaultFrameLimit01), "새 기본 60fps");
            Assert.IsFalse(FrameLimitMigrationRules.IsLegacyDefault(0.2985f), "슬라이더로 맞춘 111fps 근처 값은 사용자가 바꾼 값");
            Assert.AreEqual(111, GraphicsRules.TargetFps(0.2985f), "전제: 화면에는 같은 111로 보인다");
            Assert.IsFalse(FrameLimitMigrationRules.IsLegacyDefault(float.NaN));
        }

        [Test]
        public void LegacyDefault_SurvivesTheSettingsFileRoundTrip()
        {
            // settings.json은 JsonUtility가 17자리로 쓴다(0.3f → 0.30000001192092898) — 읽어 들이면 정확히 0.3f로 돌아와야 판정이 선다.
            var s = new AppSettings();
            s.graphics.frameLimit = 0.3f;
            var back = JsonUtility.FromJson<AppSettings>(JsonUtility.ToJson(s, true));
            Assert.IsTrue(FrameLimitMigrationRules.IsLegacyDefault(back.graphics.frameLimit));
            Assert.IsTrue(FrameLimitMigrationRules.IsLegacyDefault(
                JsonUtility.FromJson<AppSettings>("{\"graphics\":{\"frameLimit\":0.30000001192092898}}").graphics.frameLimit));
            Assert.IsTrue(FrameLimitMigrationRules.IsLegacyDefault(
                JsonUtility.FromJson<AppSettings>("{\"graphics\":{\"frameLimit\":0.3}}").graphics.frameLimit), "손으로 쓴 0.3도 같은 값");
            Assert.IsFalse(JsonUtility.FromJson<AppSettings>("{\"graphics\":{\"frameLimit\":0.3}}").graphics.frameLimitMigrated,
                "표식 키가 없는 예전 파일은 판정 전(false)으로 읽힌다");
        }

        [TestCase(0, 30)]   // VeryLow
        [TestCase(1, 45)]   // Low
        [TestCase(2, 60)]   // Medium
        public void LowPreset_WithLegacyDefault_MovesToThePresetFps_Once(int presetId, int fps)
        {
            var g = Saved(presetId, 0.3f);
            Assert.IsTrue(FrameLimitMigrationRules.Apply(g, newInstall: false, Fps), "옮겼다 — 저장할 것");
            Assert.AreEqual(fps, GraphicsRules.TargetFps(g.frameLimit));
            Assert.AreEqual(GraphicsRules.FrameLimitOnPresetPick(fps, 0.3f), g.frameLimit, 1e-6f, "프리셋을 고를 때와 같은 값");
            Assert.IsTrue(g.frameLimitMigrated);

            Assert.IsFalse(FrameLimitMigrationRules.Apply(g, false, Fps), "두 번째 기동은 할 일 없음");
            g.frameLimit = 0.3f;   // 뒤에 사용자가 직접 111fps를 다시 골랐다
            Assert.IsFalse(FrameLimitMigrationRules.Apply(g, false, Fps), "표식이 서면 다시 건드리지 않는다");
            Assert.AreEqual(0.3f, g.frameLimit, 1e-6f);
        }

        [TestCase(3)]   // High — K4 전에도 수직 동기가 없어 111fps 그대로였다
        [TestCase(4)]   // VeryHigh
        [TestCase(5)]   // Ultra
        [TestCase(GraphicsSettings.CustomPresetId)]
        public void HighAndAboveOrCustom_KeepTheSavedValue_ButAreMarked(int presetId)
        {
            var g = Saved(presetId, 0.3f);
            Assert.IsTrue(FrameLimitMigrationRules.Apply(g, false, Fps), "표식만 세운다 — 저장할 것");
            Assert.AreEqual(0.3f, g.frameLimit, 1e-6f, "프레임 제한은 그대로");
            Assert.AreEqual(111, GraphicsRules.TargetFps(g.frameLimit));
            Assert.IsTrue(g.frameLimitMigrated);
        }

        [TestCase(0, 0f)]
        [TestCase(1, 0.5f)]
        [TestCase(2, 0.2985f)]
        [TestCase(2, 1f)]
        public void LowPreset_WithAValueTheUserChanged_KeepsIt(int presetId, float saved)
        {
            var g = Saved(presetId, saved);
            Assert.IsTrue(FrameLimitMigrationRules.Apply(g, false, Fps), "표식만");
            Assert.AreEqual(saved, g.frameLimit, 1e-6f, "바꿔 둔 값은 그대로");
            Assert.IsTrue(g.frameLimitMigrated);
        }

        [Test]
        public void AlreadyMigrated_DoesNothing()
        {
            var g = Saved(1, 0.3f);
            g.frameLimitMigrated = true;
            Assert.IsFalse(FrameLimitMigrationRules.Apply(g, false, Fps));
            Assert.AreEqual(0.3f, g.frameLimit, 1e-6f);
        }

        [Test]
        public void NewInstall_IsNeverMoved_ButMarked()
        {
            var fresh = new AppSettings().graphics;   // 파일을 막 만든 설치 — High·60fps
            Assert.IsTrue(FrameLimitMigrationRules.Apply(fresh, newInstall: true, Fps));
            Assert.AreEqual(GraphicsRules.DefaultFrameLimit01, fresh.frameLimit, 1e-6f);
            Assert.IsTrue(fresh.frameLimitMigrated);

            var lowLegacy = Saved(0, 0.3f);   // 새 설치는 값이 무엇이든 대상이 아니다
            Assert.IsTrue(FrameLimitMigrationRules.Apply(lowLegacy, newInstall: true, Fps));
            Assert.AreEqual(0.3f, lowLegacy.frameLimit, 1e-6f);
            Assert.IsTrue(lowLegacy.frameLimitMigrated);
        }

        [Test]
        public void UnknownPresetFps_DefersWithoutTheMarker()
        {
            // 프리셋 라이브러리를 못 읽었으면(권장 fps 모름) 표식 없이 미뤄 다음 기동에 다시 본다.
            var g = Saved(0, 0.3f);
            Assert.IsFalse(FrameLimitMigrationRules.Apply(g, false, null));
            Assert.IsFalse(FrameLimitMigrationRules.Apply(g, false, _ => 0));
            Assert.AreEqual(0.3f, g.frameLimit, 1e-6f);
            Assert.IsFalse(g.frameLimitMigrated);
            Assert.IsTrue(FrameLimitMigrationRules.Apply(g, false, Fps), "다음 기동에 라이브러리가 있으면 옮긴다");
            Assert.AreEqual(30, GraphicsRules.TargetFps(g.frameLimit));
        }

        [Test]
        public void Decide_CoversEveryBranch()
        {
            const float legacy = FrameLimitMigrationRules.LegacyDefaultFrameLimit01;
            Assert.AreEqual(FrameLimitMigrationRules.Outcome.None, FrameLimitMigrationRules.Decide(true, false, 0, legacy, 30), "이미 판정함");
            Assert.AreEqual(FrameLimitMigrationRules.Outcome.MarkOnly, FrameLimitMigrationRules.Decide(false, true, 0, legacy, 30), "새 설치");
            Assert.AreEqual(FrameLimitMigrationRules.Outcome.MarkOnly, FrameLimitMigrationRules.Decide(false, false, 3, legacy, 0), "High");
            Assert.AreEqual(FrameLimitMigrationRules.Outcome.MarkOnly, FrameLimitMigrationRules.Decide(false, false, -1, legacy, 30), "범위 밖 id");
            Assert.AreEqual(FrameLimitMigrationRules.Outcome.MarkOnly, FrameLimitMigrationRules.Decide(false, false, 1, 0.5f, 45), "바꾼 값");
            Assert.AreEqual(FrameLimitMigrationRules.Outcome.None, FrameLimitMigrationRules.Decide(false, false, 2, legacy, 0), "권장 fps 모름");
            Assert.AreEqual(FrameLimitMigrationRules.Outcome.Migrate, FrameLimitMigrationRules.Decide(false, false, 2, legacy, 60));
        }

        [Test]
        public void Apply_NullSettings_IsSafe()
        {
            Assert.IsFalse(FrameLimitMigrationRules.Apply(null, false, Fps));
        }

        [Test]
        public void RealPresetLibrary_MovesLowPresetsTo30_45_60_AndLeavesTheRest()
        {
            // 출하 프리셋 에셋(GraphicsPresetAsset.suggestedFps)이 출처 — 설명서의 "VeryLow·Low·Medium을 고르면 30·45·60fps"와 같은 값이다.
            var lib = Resources.Load<GraphicsPresetLibrary>(GraphicsPresetLibrary.ResourcesPath);
            Assert.IsNotNull(lib, "GraphicsPresetLibrary.asset이 Resources에 있어야 한다");
            int[] expected = { 30, 45, 60 };
            for (int id = 0; id < lib.presets.Count; id++)
            {
                var g = Saved(id, 0.3f);
                Assert.IsTrue(FrameLimitMigrationRules.Apply(g, false, lib.SuggestedFpsOf));
                if (id < expected.Length)
                {
                    Assert.AreEqual(expected[id], GraphicsRules.TargetFps(g.frameLimit), lib.presets[id].displayName);
                    Assert.AreEqual(GraphicsRules.FrameLimitOnPresetPick(lib.SuggestedFpsOf(id), 0.3f), g.frameLimit, 1e-6f, "고를 때와 같은 값");
                }
                else
                    Assert.AreEqual(0.3f, g.frameLimit, 1e-6f, lib.presets[id].displayName + ": 그대로");
            }
        }
    }
}
