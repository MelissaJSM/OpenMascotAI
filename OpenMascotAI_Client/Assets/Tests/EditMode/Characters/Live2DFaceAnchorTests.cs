using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Characters.AutoGen;
using OpenMascotAI.Characters.Vrm;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>
    /// 얼굴 앵커(눈·입) 탐지 규칙(2026-10-06) — model3의 깜빡임·립싱크 그룹에 다른 부위 파라미터가 섞인 모델에서도
    /// 눈을 찾고, 잘 잡히던 모델의 결과는 그대로 두는지.
    /// 숫자는 LiveroiD_A-Y01 실측에서 가져왔다(깜빡임 그룹에 꼬리 파라미터 둘, 립싱크 그룹에 입 모양 파라미터).
    /// </summary>
    public class Live2DFaceAnchorTests
    {
        // ── 흔들 파라미터 고르기 ─────────────────────────────────────────────

        [Test]
        public void EyeProbeIds_PrefersStandardEyeOpen_WhenTheGroupAlsoHoldsOtherParameters()
        {
            var ids = Live2DFaceAnchor.EyeProbeIds(new[] { "ParamEyeROpen", "ParamEyeLOpen", "Param", "Param14" });
            CollectionAssert.AreEqual(new[] { "ParamEyeROpen", "ParamEyeLOpen" }, ids);
        }

        [Test]
        public void EyeProbeIds_KeepsTheWholeGroup_WhenNoStandardIdIsPresent()
        {
            var ids = Live2DFaceAnchor.EyeProbeIds(new[] { "MabutaL", "MabutaR" });
            CollectionAssert.AreEqual(new[] { "MabutaL", "MabutaR" }, ids);
        }

        [Test]
        public void EyeProbeIds_RecognizesOldStyleIds()
        {
            var ids = Live2DFaceAnchor.EyeProbeIds(new[] { "PARAM_TAIL", "PARAM_EYE_L_OPEN", "PARAM_EYE_R_OPEN" });
            CollectionAssert.AreEqual(new[] { "PARAM_EYE_L_OPEN", "PARAM_EYE_R_OPEN" }, ids);
        }

        [Test]
        public void EyeProbeIds_NullOrEmpty_IsEmpty()
        {
            Assert.That(Live2DFaceAnchor.EyeProbeIds(null), Is.Empty);
            Assert.That(Live2DFaceAnchor.EyeProbeIds(new string[0]), Is.Empty);
        }

        [Test]
        public void MouthProbeIds_PrefersStandardMouthOpen()
        {
            var ids = Live2DFaceAnchor.MouthProbeIds(new[] { "ParamMouthOpenY", "ParamMouthForm" });
            CollectionAssert.AreEqual(new[] { "ParamMouthOpenY" }, ids);
        }

        [Test]
        public void MouthProbeIds_KeepsAll_WhenNoStandardIdIsPresent()
        {
            var ids = Live2DFaceAnchor.MouthProbeIds(new[] { "ParamA", "ParamI" });
            CollectionAssert.AreEqual(new[] { "ParamA", "ParamI" }, ids);
        }

        // ── 이상치를 뺀 합집합 ───────────────────────────────────────────────

        /// <summary>왼눈·오른눈 부품 8개 — 합집합 x[-0.078, 0.078] y[0.028, 0.075].</summary>
        static List<Rect> EyeParts() => new List<Rect>
        {
            Rect.MinMaxRect(-0.078f, 0.028f, -0.017f, 0.069f), Rect.MinMaxRect(-0.076f, 0.039f, -0.043f, 0.075f),
            Rect.MinMaxRect(-0.072f, 0.035f, -0.059f, 0.054f), Rect.MinMaxRect(-0.067f, 0.028f, -0.026f, 0.044f),
            Rect.MinMaxRect(0.017f, 0.028f, 0.078f, 0.069f), Rect.MinMaxRect(0.043f, 0.039f, 0.076f, 0.075f),
            Rect.MinMaxRect(0.059f, 0.035f, 0.072f, 0.054f), Rect.MinMaxRect(0.026f, 0.028f, 0.067f, 0.044f),
        };
        static readonly Rect Tail = Rect.MinMaxRect(-0.311f, -0.436f, 0.424f, -0.109f);

        static void AssertEyes(Rect r)
        {
            Assert.That(r.xMin, Is.EqualTo(-0.078f).Within(1e-4f)); Assert.That(r.xMax, Is.EqualTo(0.078f).Within(1e-4f));
            Assert.That(r.yMin, Is.EqualTo(0.028f).Within(1e-4f)); Assert.That(r.yMax, Is.EqualTo(0.075f).Within(1e-4f));
        }

        [Test]
        public void Union_CoversEveryRect()
        {
            var all = EyeParts(); all.Add(Tail);
            Assert.That(Live2DFaceAnchor.TryUnion(all, out var u), Is.True);
            Assert.That(u.yMin, Is.EqualTo(-0.436f).Within(1e-4f));
            Assert.That(u.xMax, Is.EqualTo(0.424f).Within(1e-4f));
            Assert.That(Live2DFaceAnchor.TryUnion(new List<Rect>(), out _), Is.False);
        }

        [Test]
        public void RobustUnion_DropsAHugeFarAwayDrawable()
        {
            var all = EyeParts(); all.Add(Tail);
            Assert.That(Live2DFaceAnchor.TryRobustUnion(all, out var u, out int dropped), Is.True);
            AssertEyes(u);
            Assert.That(dropped, Is.EqualTo(1));
        }

        [Test]
        public void RobustUnion_CleanCluster_IsThePlainUnion()
        {
            Assert.That(Live2DFaceAnchor.TryRobustUnion(EyeParts(), out var u, out int dropped), Is.True);
            AssertEyes(u);
            Assert.That(dropped, Is.EqualTo(0));
        }

        [Test]
        public void RobustUnion_DropsASmallDrawableFarBelow()
        {
            var all = EyeParts(); all.Add(Rect.MinMaxRect(-0.02f, -0.32f, 0.02f, -0.29f));   // 눈 부품만 한 크기지만 한참 아래
            Assert.That(Live2DFaceAnchor.TryRobustUnion(all, out var u, out int dropped), Is.True);
            AssertEyes(u);
            Assert.That(dropped, Is.EqualTo(1));
        }

        [Test]
        public void RobustUnion_KeepsBothEyes_EvenWhenOneSideHasMoreParts()
        {
            var all = EyeParts();
            all.Add(Rect.MinMaxRect(-0.070f, 0.030f, -0.030f, 0.060f)); all.Add(Rect.MinMaxRect(-0.060f, 0.040f, -0.040f, 0.050f));
            all.Add(Rect.MinMaxRect(-0.075f, 0.032f, -0.020f, 0.066f));   // 왼눈 7개 : 오른눈 4개
            Assert.That(Live2DFaceAnchor.TryRobustUnion(all, out var u, out int dropped), Is.True);
            AssertEyes(u);
            Assert.That(dropped, Is.EqualTo(0));
        }

        [Test]
        public void RobustUnion_WithTooFewRects_DoesNotJudgeOutliers()
        {
            var two = new List<Rect> { EyeParts()[0], Tail };
            Assert.That(Live2DFaceAnchor.TryRobustUnion(two, out var u, out int dropped), Is.True);
            Assert.That(u.yMin, Is.EqualTo(-0.436f).Within(1e-4f));
            Assert.That(dropped, Is.EqualTo(0));
        }

        [Test]
        public void RobustUnion_Empty_IsFalse()
        {
            Assert.That(Live2DFaceAnchor.TryRobustUnion(new List<Rect>(), out _, out _), Is.False);
            Assert.That(Live2DFaceAnchor.TryRobustUnion(null, out _, out _), Is.False);
        }

        // ── 눈동자와 맞춰 보기 ───────────────────────────────────────────────

        static readonly Rect CleanEyes = Rect.MinMaxRect(-0.078f, 0.028f, 0.078f, 0.075f);
        static readonly Rect Iris = Rect.MinMaxRect(-0.064f, 0.025f, 0.064f, 0.070f);

        [Test]
        public void ResolveEyes_BlinkAgreesWithEyeBall_KeepsBlink()
        {
            var r = Live2DFaceAnchor.ResolveEyes(CleanEyes, Iris, out bool usedEyeBall);
            Assert.That(r, Is.EqualTo((Rect?)CleanEyes));
            Assert.That(usedEyeBall, Is.False);
        }

        [Test]
        public void ResolveEyes_BlinkSwallowedOtherParts_UsesEyeBall()
        {
            var polluted = Rect.MinMaxRect(-0.311f, -0.436f, 0.424f, 0.075f);   // 눈 + 꼬리
            var r = Live2DFaceAnchor.ResolveEyes(polluted, Iris, out bool usedEyeBall);
            Assert.That(r, Is.EqualTo((Rect?)Iris));
            Assert.That(usedEyeBall, Is.True);
        }

        [Test]
        public void ResolveEyes_BlinkIsSomewhereElse_UsesEyeBall()
        {
            var elsewhere = Rect.MinMaxRect(-0.05f, -0.50f, 0.05f, -0.46f);   // 눈 크기지만 허리 높이
            var r = Live2DFaceAnchor.ResolveEyes(elsewhere, Iris, out bool usedEyeBall);
            Assert.That(r, Is.EqualTo((Rect?)Iris));
            Assert.That(usedEyeBall, Is.True);
        }

        [Test]
        public void ResolveEyes_OnlyOneSource_UsesIt()
        {
            Assert.That(Live2DFaceAnchor.ResolveEyes(CleanEyes, null, out bool a), Is.EqualTo((Rect?)CleanEyes));
            Assert.That(a, Is.False);
            Assert.That(Live2DFaceAnchor.ResolveEyes(null, Iris, out bool b), Is.EqualTo((Rect?)Iris));
            Assert.That(b, Is.True);
            Assert.That(Live2DFaceAnchor.ResolveEyes(null, null, out _), Is.Null);
        }
    }

    /// <summary>
    /// 실제 모델로 본 자동 영역 — 동봉 팩 Lucia는 결과가 그대로여야 하고(터치 영역 상수가 이 값에 맞춰져 있다),
    /// 깜빡임 그룹에 꼬리가 섞인 LiveroiD_A-Y01은 이제 얼굴을 찾아야 한다. LiveroiD·hiyori는 저장소 밖 자산이라 없으면 건너뛴다.
    /// </summary>
    public class Live2DFaceAnchorPackTests
    {
        string _runtime; GameObject _parent; LoadedCharacter _loaded;

        [SetUp]
        public void SetUp()
        {
            _runtime = Path.Combine(Path.GetTempPath(), "oma-face-" + System.Guid.NewGuid().ToString("N"));
            _parent = new GameObject("Live2D Character");
        }

        [TearDown]
        public void TearDown()
        {
            _loaded?.Dispose(); _loaded = null;
            VrmSceneLight.RestoreAmbient();
            if (_parent != null) Object.DestroyImmediate(_parent);
            if (Directory.Exists(_runtime)) Directory.Delete(_runtime, true);
        }

        LoadedCharacter Load(string sourceDir, string id)
        {
            if (!Directory.Exists(sourceDir) || !Directory.EnumerateFiles(sourceDir, "*.model3.json").Any())
                Assert.Ignore(id + " 모델이 없어 건너뜀: " + sourceDir);
            CharacterLibrary.CopyDirectory(sourceDir, Path.Combine(_runtime, id));
            var entry = new CharacterLibrary(_runtime, LuciaPack.PackRoot).Get(id);
            Assert.IsNotNull(entry);
            var ctx = new LoaderContext { Parent = _parent.transform, AudioInput = null, LookTarget = null, SortingOrder = 22 };
            Assert.IsTrue(CharacterLoader.TryLoadSync(entry, ctx, out var c, out var err), err);
            _loaded = c;
            foreach (var d in c.Diagnostics) if (d.Contains("자동 영역")) TestContext.Out.WriteLine(d);
            return c;
        }

        static string UserCharacter(string id) => Path.Combine(LuciaPack.ProjectRoot, "Builds", "Characters", id);

        static void AssertRect(Rect? actual, float xMin, float xMax, float yMin, float yMax, string label)
        {
            Assert.That(actual.HasValue, Is.True, label + " 없음");
            Assert.That(actual.Value.xMin, Is.EqualTo(xMin).Within(0.002f), label + " xMin");
            Assert.That(actual.Value.xMax, Is.EqualTo(xMax).Within(0.002f), label + " xMax");
            Assert.That(actual.Value.yMin, Is.EqualTo(yMin).Within(0.002f), label + " yMin");
            Assert.That(actual.Value.yMax, Is.EqualTo(yMax).Within(0.002f), label + " yMax");
        }

        [Test]
        public void Lucia_Regions_AreUnchanged()
        {
            LuciaPack.RequireOrIgnore();
            var r = Load(LuciaPack.Dir, "Lucia").SensitiveRegions;
            Assert.IsNotNull(r);
            // 2026-10-06 실측(탐지 강화 전) — 가슴·아래 영역 상수가 이 값에서 맞는다. 값이 움직이면 터치 반응 부위가 틀어진다.
            AssertRect(r.Chest, -0.065f, 0.095f, 0.288f, 0.384f, "가슴");
            AssertRect(r.Lower, -0.038f, 0.069f, 0.085f, 0.181f, "아래");
            AssertRect(r.Head, -0.070f, 0.101f, 0.426f, 0.582f, "머리");
            AssertRect(r.Body, -0.378f, 0.406f, -0.698f, 0.426f, "몸");
        }

        [Test]
        public void Hiyori_Regions_AreUnchanged()
        {
            var r = Load(UserCharacter("hiyori"), "hiyori").SensitiveRegions;
            Assert.IsNotNull(r);
            AssertRect(r.Chest, -0.130f, 0.129f, 0.133f, 0.289f, "가슴");
            AssertRect(r.Lower, -0.087f, 0.086f, -0.196f, -0.040f, "아래");
            AssertRect(r.Head, -0.139f, 0.138f, 0.358f, 0.600f, "머리");
            AssertRect(r.Body, -0.190f, 0.217f, -0.670f, 0.358f, "몸");
        }

        [Test]
        public void LiveroiD_WithTailParametersInTheBlinkGroup_StillFindsTheFace()
        {
            var r = Load(UserCharacter("LiveroiD_A-Y01"), "LiveroiD_A-Y01").SensitiveRegions;
            Assert.IsNotNull(r);
            Assert.That(r.Head.HasValue, Is.True, "머리 영역");
            Assert.That(r.Chest.HasValue, Is.True, "가슴 영역");
            Assert.That(r.Body.HasValue, Is.True, "몸 영역");
            // 실측: 눈 중심 (0, 0.051)·입 중심 (0, -0.008) → 턱 약 -0.04, 머리 윗선 약 0.20(귀 끝 0.267보다 아래)
            Assert.That(r.Head.Value.center.x, Is.EqualTo(0f).Within(0.01f));
            Assert.That(r.Head.Value.yMin, Is.InRange(-0.08f, 0.0f), "턱");
            Assert.That(r.Head.Value.yMax, Is.InRange(0.15f, 0.25f), "머리 윗선");
            Assert.That(r.Chest.Value.yMax, Is.LessThan(r.Head.Value.yMin), "가슴은 턱 아래");
            Assert.That(r.MouthUsed, Is.True, "입 벌리기 파라미터로 입을 찾았다");
        }
    }
}
