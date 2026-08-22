using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Characters.Vrm;
using UnityEngine;
using UnityEngine.TestTools;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>
    /// 모델 코퍼스 스모크 테스트 — <c>CharacterPacks/</c> 아래 캐릭터 폴더 <b>전부</b>를 실제 로더로
    /// 한 번씩 열어 본다. 목적은 라이브러리(Cubism SDK·UniVRM) 버전을 올렸을 때
    /// "기존 아바타가 여전히 열리는가 / 우리 연동 코드가 여전히 동작하는가"를 한 번에 확인하는 안전망.
    ///
    /// 검사 깊이는 얕고 넓게: 로드 성공, 핵심 구성요소 존재, 매니페스트가 가리키는 표정·모션이 전부
    /// 연결됨, 몇 프레임 돌려도 예외 없음. 렌더 품질·수치는 각 전용 테스트(CharacterLoaderTests,
    /// VrmLoaderTests)의 몫이다.
    ///
    /// 코퍼스는 폴더를 자동 발견한다 — 표본(새 Cubism Editor 출력, VRM 1.0 등)을 늘릴 땐
    /// CharacterPacks/에 폴더만 추가하면 된다. 모션 전용 폴더(DefaultVrma)는 CharacterLibrary가
    /// 캐릭터로 인식하지 않으므로 자연히 제외된다. CharacterPacks/는 저장소 밖 자산(.gitignore)이라
    /// 없는 환경에서는 건너뛴다(기존 팩 테스트와 같은 관례).
    /// </summary>
    public class CharacterCorpusSmokeTests
    {
        // ── 코퍼스 발견 ─────────────────────────────────────────────────────────

        /// <summary>CharacterPacks/ 직하 폴더 중 캐릭터 본체(*.model3.json 또는 *.vrm)가 있는 것.</summary>
        public static IEnumerable<string> PackIds()
        {
            if (!Directory.Exists(LuciaPack.PackRoot)) yield break;
            foreach (var dir in Directory.GetDirectories(LuciaPack.PackRoot).OrderBy(d => d, System.StringComparer.Ordinal))
            {
                if (Directory.EnumerateFiles(dir, "*.model3.json").Any() || Directory.EnumerateFiles(dir, "*.vrm").Any())
                    yield return Path.GetFileName(dir);
            }
        }

        // ── 픽스처 ───────────────────────────────────────────────────────────────

        string _runtime; GameObject _parent; GameObject _lookCenter; LoadedCharacter _loaded;

        [SetUp]
        public void SetUp()
        {
            _runtime = Path.Combine(Path.GetTempPath(), "lucia-corpus-" + System.Guid.NewGuid().ToString("N"));
            _parent = new GameObject("Live2D Character");
            _lookCenter = new GameObject("LookCenter");
            _lookCenter.transform.localPosition = new Vector3(0f, 0f, -2000f);
        }

        [TearDown]
        public void TearDown()
        {
            _loaded?.Dispose(); _loaded = null;
            VrmSceneLight.RestoreAmbient();
            if (_parent != null) Object.DestroyImmediate(_parent);
            if (_lookCenter != null) Object.DestroyImmediate(_lookCenter);
            if (Directory.Exists(_runtime)) Directory.Delete(_runtime, true);
        }

        /// <summary>팩 폴더를 임시 런타임 루트로 복사해 라이브러리 항목으로 만든다 — 원본 폴더에 매니페스트를 쓰지 않기 위해.</summary>
        CharacterEntry Stage(string packId)
        {
            var src = Path.Combine(LuciaPack.PackRoot, packId);
            if (!Directory.Exists(src)) Assert.Ignore($"CharacterPacks/{packId} 없음 — 건너뜀");
            var dst = Path.Combine(_runtime, packId);
            CharacterLibrary.CopyDirectory(src, dst);
            var lib = new CharacterLibrary(_runtime, LuciaPack.PackRoot);
            var entry = lib.Get(packId);
            Assert.IsNotNull(entry, $"{packId}: CharacterLibrary가 캐릭터로 인식하지 못함");
            foreach (var w in entry.Warnings) TestContext.Out.WriteLine($"[{packId}] [warn] {w}");
            return entry;
        }

        LoaderContext Ctx() => new LoaderContext
        {
            Parent = _parent.transform, AudioInput = null, LookTarget = null,
            LookCenter = _lookCenter.transform, SortingOrder = 22,
        };

        // ── 코퍼스 구성 ───────────────────────────────────────────────────────────

        [Test]
        public void Corpus_IsDiscovered_AndIncludesDefaultCharacter()
        {
            LuciaPack.RequireOrIgnore();
            var ids = PackIds().ToList();
            TestContext.Out.WriteLine("코퍼스: " + string.Join(", ", ids));
            Assert.IsTrue(ids.Contains(CharacterPaths.DefaultId), "기본 캐릭터(Lucia)는 항상 코퍼스에 있어야 한다");
            Assert.IsFalse(ids.Contains(CharacterPaths.DefaultVrmaDirName), "모션 전용 폴더는 캐릭터가 아니다");
        }

        [Test]
        public void Corpus_CoversBothKinds()
        {
            // 라이브러리 업데이트 안전망으로서의 의미는 두 종류가 모두 들어 있을 때 생긴다.
            // RadDoll(.vrm)은 테스트 전용 자산이라 없으면 건너뛰되, 있으면 양쪽이 잡혀야 한다.
            LuciaPack.RequireOrIgnore(); RadDollPack.RequireOrIgnore();
            var kinds = new HashSet<CharacterKind>();
            foreach (var id in PackIds())
            {
                var entry = Stage(id);
                kinds.Add(entry.Manifest.Kind);
            }
            CollectionAssert.AreEquivalent(new[] { CharacterKind.Live2D, CharacterKind.Vrm }, kinds);
        }

        // ── 팩별 스모크 ──────────────────────────────────────────────────────────

        [UnityTest]
        public IEnumerator Pack_Loads_AndReferencedPartsAreWired([ValueSource(nameof(PackIds))] string packId)
        {
            var entry = Stage(packId);
            var m = entry.Manifest;

            LoadedCharacter c = null; string err = "";
            if (m.Kind == CharacterKind.Vrm)
                yield return VrmCharacterLoader.LoadAsync(entry, Ctx(), (r, e) => { c = r; err = e; }, immediate: true);
            else
                CharacterLoader.TryLoadSync(entry, Ctx(), out c, out err);

            Assert.IsNotNull(c, $"{packId}: 로드 실패 — {err}");
            _loaded = c;
            foreach (var d in c.Diagnostics) TestContext.Out.WriteLine($"[{packId}] [diag] {d}");

            // 공통
            Assert.AreEqual(m.Kind, c.Kind);
            Assert.IsNotNull(c.Root, $"{packId}: Root 없음");
            Assert.AreSame(_parent.transform, c.Root.transform.parent);
            Assert.AreEqual(0, c.RebuildDiagnostics.Count, $"{packId}: 로드 직후 재빌드 진단이 있으면 안 된다");

            if (m.Kind == CharacterKind.Live2D) AssertLive2D(packId, c);
            else AssertVrm(packId, c);
        }

        static void AssertLive2D(string packId, LoadedCharacter c)
        {
            var m = c.Manifest;
            Assert.IsNotNull(c.Model, $"{packId}: CubismModel 없음");
            Assert.Greater(c.Model.Drawables.Length, 0, $"{packId}: Drawable 0개");
            Assert.Greater(c.Model.Parameters.Length, 0, $"{packId}: Parameter 0개");
            Assert.IsNotNull(c.Driver, $"{packId}: 모션 드라이버 없음");
            Assert.IsNotNull(c.Expression, $"{packId}: 표정 컨트롤러 없음");
            Assert.IsNotNull(c.ExpressionList, $"{packId}: 표정 목록 없음");

            // 매니페스트가 가리키는 표정 슬롯은 전부 연결돼야 한다(파일 누락·파싱 실패면 빠진다).
            foreach (var slot in m.expressions.Where(e => !string.IsNullOrEmpty(e.file)).Select(e => e.slot))
                Assert.IsTrue(c.SlotToIndex.ContainsKey(slot), $"{packId}: 표정 슬롯 '{slot}' 미연결 — {m.ExpressionFor(slot)}");
            Assert.AreEqual(c.SlotToIndex.Count, c.ExpressionList.CubismExpressionObjects.Length, $"{packId}: 표정 목록 길이가 슬롯 수와 다름");

            // 매니페스트가 가리키는 모션도 전부 파싱돼 캐시에 있어야 한다.
            foreach (var file in m.idleMotions.Concat(m.touchMotions).Where(f => !string.IsNullOrEmpty(f)).Distinct())
                Assert.IsTrue(c.Motions.ContainsKey(file), $"{packId}: 모션 '{file}' 미로드");

            // 몇 프레임 돌려도 예외 없음(모션 없이 빈 틱).
            Assert.DoesNotThrow(() => { for (int i = 0; i < 10; i++) c.Driver.OnLateUpdate(); }, $"{packId}: 드라이버 틱 예외");
        }

        static void AssertVrm(string packId, LoadedCharacter c)
        {
            var m = c.Manifest;
            Assert.IsNotNull(c.Vrm, $"{packId}: Vrm10Instance 없음");
            Assert.IsNotNull(c.VrmDriver, $"{packId}: VrmDriver 없음");
            Assert.IsNotNull(c.TiltPivot, $"{packId}: TiltPivot 없음");
            Assert.IsNotNull(c.VrmMotions, $"{packId}: 모션 세트 없음");
            Assert.IsNotNull(c.Vrm.Humanoid.GetBoneTransform(HumanBodyBones.Head), $"{packId}: Head 본 없음");
            Assert.IsNotNull(c.Vrm.Humanoid.GetBoneTransform(HumanBodyBones.Hips), $"{packId}: Hips 본 없음");

            var keys = c.Vrm.Runtime.Expression.ExpressionKeys.Select(k => k.Name).ToList();
            Assert.Greater(keys.Count, 0, $"{packId}: Expression 키 0개");
            // 매니페스트가 가리키는 표정 키는 모델에 실제로 있어야 한다 — 합성 키(oma:loading 등)는 성분 중 하나라도 있으면 된다(2026-08-22).
            foreach (var e in m.expressions.Where(e => !string.IsNullOrEmpty(e.file)))
                Assert.IsTrue(VrmSyntheticExpressions.IsUsable(e.file, keys.Contains), $"{packId}: 표정 슬롯 '{e.slot}' → 키 '{e.file}' 가 모델에 없음");

            Assert.DoesNotThrow(() => { for (int i = 0; i < 10; i++) c.VrmDriver.SimulateFrameForTest(1f / 60f); }, $"{packId}: 드라이버 틱 예외");
        }
    }
}
