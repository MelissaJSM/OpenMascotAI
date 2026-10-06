using System.Collections;
using System.IO;
using Live2D.Cubism.Rendering;
using NUnit.Framework;
using OpenMascotAI.Characters.Vrm;
using OpenMascotAI.Layout;
using UnityEngine;
using UnityEngine.TestTools;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>
    /// 실루엣 프로필·머리 윗선 추출(위성 UI 머리 기준 배치, 2026-10-06) — 동봉 팩(Lucia 2D·RadDoll 3D)을 실제 로더로 열어 본다.
    /// 좌표는 월드 그대로(worldToProfile = 단위행렬) 두고, 세로 범위는 넉넉히 잡는다.
    /// </summary>
    public class CharacterSilhouetteTests
    {
        const float YMin = -1f, YMax = 3f;
        const int Rows = 800;   // 행 높이 5mm — 판정에 행 오차가 끼지 않게

        string _runtime; GameObject _parent; LoadedCharacter _loaded;

        [SetUp]
        public void SetUp()
        {
            _runtime = Path.Combine(Path.GetTempPath(), "oma-silhouette-" + System.Guid.NewGuid().ToString("N"));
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

        LoaderContext Ctx() => new LoaderContext { Parent = _parent.transform, AudioInput = null, LookTarget = null, SortingOrder = 22 };

        LoadedCharacter LoadLucia()
        {
            LuciaPack.RequireOrIgnore();
            CharacterLibrary.CopyDirectory(LuciaPack.Dir, Path.Combine(_runtime, "Lucia"));
            var entry = new CharacterLibrary(_runtime, LuciaPack.PackRoot).Get("Lucia");
            Assert.IsNotNull(entry);
            Assert.IsTrue(CharacterLoader.TryLoadSync(entry, Ctx(), out var c, out var err), err);
            _loaded = c;
            return c;
        }

        /// <summary>RadDoll을 열고 메시를 켠 뒤 안식 자세(팔 내림)를 적용한다 — 런타임에서 실루엣을 잡는 시점과 같은 상태.</summary>
        IEnumerator LoadRadDoll(System.Action<LoadedCharacter> done)
        {
            RadDollPack.RequireOrIgnore();
            var dir = Path.Combine(_runtime, "RadDoll"); Directory.CreateDirectory(dir);
            File.Copy(RadDollPack.Path, Path.Combine(dir, "RadDollV3_VRM.vrm"));
            var entry = new CharacterLibrary(_runtime, LuciaPack.PackRoot).Get("RadDoll");
            Assert.IsNotNull(entry);
            LoadedCharacter c = null; string err = "";
            yield return VrmCharacterLoader.LoadAsync(entry, Ctx(), (r, e) => { c = r; err = e; }, immediate: true);
            Assert.IsNotNull(c, err);
            _loaded = c;
            c.ShowMeshes();
            for (int i = 0; i < 3; i++) c.VrmDriver.SimulateFrameForTest(1f / 60f);
            done(c);
        }

        static float Width(SilhouetteProfile p, float y0, float y1)
        {
            Assert.That(p.TryExtent(y0, y1, out float xMin, out float xMax), Is.True, $"y[{y0},{y1}]에 실루엣이 있어야 한다");
            return xMax - xMin;
        }

        // ── 공통 ─────────────────────────────────────────────────────────────

        [Test]
        public void NullCharacter_HasNoProfileAndNoHeadTop()
        {
            Assert.That(CharacterSilhouette.Build(null, Matrix4x4.identity, YMin, YMax, Rows), Is.Null);
            Assert.That(CharacterSilhouette.TryHeadTopWorld(null, out _), Is.False);
        }

        // ── 2D ───────────────────────────────────────────────────────────────

        [Test]
        public void Lucia_AtHeadHeight_TheSilhouetteIsMuchNarrowerThanTheWholeModel()
        {
            var c = LoadLucia();
            var p = CharacterSilhouette.Build(c, Matrix4x4.identity, YMin, YMax, Rows);
            Assert.That(p, Is.Not.Null);
            Assert.That(CharacterSilhouette.TryHeadTopWorld(c, out var top), Is.True);

            float whole = Width(p, YMin, YMax);
            float atHead = Width(p, top.y - 0.12f, top.y);   // 입력창 한 줄 높이쯤
            TestContext.Out.WriteLine($"Lucia 전체 폭 {whole:F3} / 머리 높이 폭 {atHead:F3} / 머리 윗선 y {top.y:F3}");
            Assert.That(whole, Is.GreaterThan(0.6f), "긴 머리카락까지 합친 전체 폭");
            Assert.That(atHead, Is.LessThan(whole * 0.5f), "머리 옆에 붙을 때는 머리 폭만 피하면 된다");
        }

        [Test]
        public void Lucia_HeadTop_IsBelowTheHatTop_AndInTheUpperPartOfTheModel()
        {
            var c = LoadLucia();
            Assert.That(CharacterSilhouette.TryHeadTopWorld(c, out var top), Is.True);
            var p = CharacterSilhouette.Build(c, Matrix4x4.identity, YMin, YMax, Rows);
            Assert.That(p.TryExtent(top.y + 0.02f, YMax, out _, out _), Is.True, "머리 윗선 위로 모자가 더 있다");
            Assert.That(p.TryExtent(top.y + 0.2f, YMax, out _, out _), Is.False, "그렇다고 모델 꼭대기보다 한참 아래는 아니다");
            Assert.That(Mathf.Abs(top.x), Is.LessThan(0.1f), "머리는 모델 가운데 근처");
        }

        [Test]
        public void Live2D_HiddenDrawables_AreNotInTheProfile()
        {
            var c = LoadLucia();
            // 켜진 드로어블 하나만 남기고 전부 끈다 → 프로필은 그 하나의 범위와 같아야 한다.
            MeshRenderer kept = null;
            foreach (var r in c.Root.GetComponentsInChildren<CubismRenderer>(true))
            {
                if (r.MeshRenderer == null) continue;
                if (kept == null && r.MeshRenderer.enabled && r.MeshRenderer.bounds.size.x > 0.01f) { kept = r.MeshRenderer; continue; }
                r.MeshRenderer.enabled = false;
            }
            Assert.That(kept, Is.Not.Null);
            var p = CharacterSilhouette.Build(c, Matrix4x4.identity, YMin, YMax, Rows);
            Assert.That(p, Is.Not.Null);
            Assert.That(p.TryExtent(YMin, YMax, out float xMin, out float xMax), Is.True);
            Assert.That(xMin, Is.EqualTo(kept.bounds.min.x).Within(0.005f));
            Assert.That(xMax, Is.EqualTo(kept.bounds.max.x).Within(0.005f));
        }

        // ── 3D ───────────────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator RadDoll_AtHeadHeight_TheSilhouetteIsNarrowerThanAtTheJacket()
        {
            LoadedCharacter c = null;
            yield return LoadRadDoll(x => c = x);
            var p = CharacterSilhouette.Build(c, Matrix4x4.identity, YMin, YMax, Rows);
            Assert.That(p, Is.Not.Null);
            Assert.That(CharacterSilhouette.TryHeadTopWorld(c, out var top), Is.True);

            float atHead = Width(p, top.y - 0.12f, top.y);
            float atJacket = Width(p, 0.4f, 0.9f);
            TestContext.Out.WriteLine($"RadDoll 머리 높이 폭 {atHead:F3} / 재킷 높이 폭 {atJacket:F3} / 머리 윗선 y {top.y:F3}");
            Assert.That(atHead, Is.LessThan(atJacket * 0.6f));
        }

        [UnityTest]
        public IEnumerator RadDoll_HeadTop_IsAboveTheHeadBone_AndBelowTheEarTips()
        {
            LoadedCharacter c = null;
            yield return LoadRadDoll(x => c = x);
            Assert.That(CharacterSilhouette.TryHeadTopWorld(c, out var top), Is.True);
            float headBone = c.Vrm.Humanoid.GetBoneTransform(HumanBodyBones.Head).position.y;
            var p = CharacterSilhouette.Build(c, Matrix4x4.identity, YMin, YMax, Rows);
            Assert.That(top.y, Is.GreaterThan(headBone + 0.05f));
            Assert.That(p.TryExtent(top.y + 0.05f, YMax, out _, out _), Is.True, "머리 윗선 위로 귀(케모미미)가 더 솟아 있다");
        }

        [UnityTest]
        public IEnumerator Vrm_Profile_AndHeadTop_FollowTheRootScale()
        {
            LoadedCharacter c = null;
            yield return LoadRadDoll(x => c = x);
            var full = CharacterSilhouette.Build(c, Matrix4x4.identity, YMin, YMax, Rows);
            Assert.That(CharacterSilhouette.TryHeadTopWorld(c, out var topFull), Is.True);
            Assert.That(full.TryExtent(0.4f, 0.9f, out float a0, out float a1), Is.True);

            // 루트를 절반으로 — 구운 스킨 메시가 배율을 두 번 먹거나 안 먹으면 여기서 어긋난다.
            c.Root.transform.localScale = Vector3.one * 0.5f;
            var half = CharacterSilhouette.Build(c, Matrix4x4.identity, YMin, YMax, Rows);
            Assert.That(CharacterSilhouette.TryHeadTopWorld(c, out var topHalf), Is.True);
            Assert.That(half.TryExtent(0.2f, 0.45f, out float b0, out float b1), Is.True);

            Assert.That(b0, Is.EqualTo(a0 * 0.5f).Within(0.01f));
            Assert.That(b1, Is.EqualTo(a1 * 0.5f).Within(0.01f));
            Assert.That(topHalf.y, Is.EqualTo(topFull.y * 0.5f).Within(0.005f));
            Assert.That(half.TryExtent(topFull.y * 0.75f, YMax, out _, out _), Is.False, "절반 크기면 원래 키의 3/4 위에는 아무것도 없다");
        }

        [UnityTest]
        public IEnumerator Vrm_DisabledRenderers_AreIgnored()
        {
            LoadedCharacter c = null;
            yield return LoadRadDoll(x => c = x);
            foreach (var r in c.Root.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            Assert.That(CharacterSilhouette.Build(c, Matrix4x4.identity, YMin, YMax, Rows), Is.Null);
        }

        [UnityTest]
        public IEnumerator Build_UsesTheGivenMapping()
        {
            // worldToProfile이 2배 확대 + (10, 20) 이동이면 프로필도 그대로 옮겨진다.
            LoadedCharacter c = null;
            yield return LoadRadDoll(x => c = x);
            var world = CharacterSilhouette.Build(c, Matrix4x4.identity, YMin, YMax, Rows);
            Assert.That(world.TryExtent(0.4f, 0.9f, out float a0, out float a1), Is.True);

            var map = Matrix4x4.TRS(new Vector3(10f, 20f, 0f), Quaternion.identity, new Vector3(2f, 2f, 1f));
            var moved = CharacterSilhouette.Build(c, map, 20f + 2f * YMin, 20f + 2f * YMax, Rows);
            Assert.That(moved.TryExtent(20.8f, 21.8f, out float b0, out float b1), Is.True);
            Assert.That(b0, Is.EqualTo(10f + 2f * a0).Within(0.01f));
            Assert.That(b1, Is.EqualTo(10f + 2f * a1).Within(0.01f));
        }
    }
}
