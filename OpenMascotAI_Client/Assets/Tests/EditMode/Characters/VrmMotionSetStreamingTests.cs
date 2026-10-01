using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Characters.Vrm.Motion;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>
    /// VrmMotionSet.LoadRoutine(프레임 분산) — 슬라이스 크기·로드 순서·중단 안전성.
    /// 실제 .vrma를 로드해야 의미가 있으므로 동봉 기본 세트에서 몇 개만 복사해 작은 팩을 만든다
    /// (46개 전부를 매 테스트마다 싣는 건 ~700ms라 낭비).
    /// </summary>
    public class VrmMotionSetStreamingTests
    {
        string _packRoot; GameObject _holder; VrmMotionSet _set;
        const int TouchClips = 2, IdleClips = 2, ReactClips = 1;

        static string ShippedVrmaDir(params string[] parts)
            => Path.Combine(new[] { LuciaPack.PackRoot, "DefaultVrma" }.Concat(parts).ToArray());

        [SetUp]
        public void SetUp()
        {
            _packRoot = Path.Combine(Path.GetTempPath(), "lucia-vrma-stream-" + System.Guid.NewGuid().ToString("N"));
            CopySome(ShippedVrmaDir("touch", "head"), Path.Combine(_packRoot, "DefaultVrma", "touch", "head"), TouchClips);
            CopySome(ShippedVrmaDir("idle", "neutral"), Path.Combine(_packRoot, "DefaultVrma", "idle", "neutral"), IdleClips);
            CopySome(ShippedVrmaDir("react", "happy"), Path.Combine(_packRoot, "DefaultVrma", "react", "happy"), ReactClips);
            _holder = new GameObject("VrmaClips");
        }

        [TearDown]
        public void TearDown()
        {
            _set?.Dispose(); _set = null;
            if (_holder != null) Object.DestroyImmediate(_holder);
            if (Directory.Exists(_packRoot)) Directory.Delete(_packRoot, true);
        }

        static void CopySome(string from, string to, int count)
        {
            if (!Directory.Exists(from)) Assert.Ignore("동봉 기본 모션 세트가 없어 건너뜀: " + from);
            var files = Directory.GetFiles(from, "*.vrma").OrderBy(f => f).Take(count).ToArray();
            if (files.Length < count) Assert.Ignore($"기본 모션 {count}개가 필요한데 {files.Length}개뿐: " + from);
            Directory.CreateDirectory(to);
            foreach (var f in files) File.Copy(f, Path.Combine(to, Path.GetFileName(f)));
        }

        System.Collections.IEnumerator Routine(List<string> diag)
        {
            _set = new VrmMotionSet();
            return _set.LoadRoutine("", new string[0], _packRoot, _holder.transform, diag);
        }

        [Test]
        public void LoadRoutine_YieldsExactlyOncePerLoadedClip()
        {
            var e = Routine(new List<string>());
            int slices = 0;
            while (e.MoveNext()) slices++;
            // 클립 1개 = 슬라이스 1개. 묶어 싣기 시작하면 최악 프레임이 그만큼 늘어나므로 여기서 못 박는다.
            Assert.AreEqual(TouchClips + IdleClips + ReactClips, slices);
        }

        [Test]
        public void LoadRoutine_EndsIdenticalToSyncLoad()
        {
            var streamedDiag = new List<string>();
            var e = Routine(streamedDiag);
            while (e.MoveNext()) { }

            var syncDiag = new List<string>();
            var sync = new VrmMotionSet();
            try
            {
                sync.Load("", new string[0], _packRoot, _holder.transform, syncDiag);
                Assert.AreEqual(sync.DefaultTouch.Count, _set.DefaultTouch.Count);
                Assert.AreEqual(sync.DefaultIdle.Count, _set.DefaultIdle.Count);
                CollectionAssert.AreEquivalent(sync.DefaultTouchByPart.Keys, _set.DefaultTouchByPart.Keys);
                CollectionAssert.AreEquivalent(sync.DefaultIdleByMood.Keys, _set.DefaultIdleByMood.Keys);
                CollectionAssert.AreEquivalent(sync.DefaultReactByMood.Keys, _set.DefaultReactByMood.Keys);
                // 진단 줄은 소요 ms만 다르다 — 버킷별 내역까지 같은 형식이어야 한다.
                Assert.AreEqual(1, streamedDiag.Count, string.Join(" | ", streamedDiag));
                Assert.AreEqual(Summary(syncDiag[0]), Summary(streamedDiag[0]));
            }
            finally { sync.Dispose(); }
        }

        static string Summary(string line) => line.Substring(0, line.LastIndexOf("·로드", System.StringComparison.Ordinal));

        [Test]
        public void SyncManifestClips_KeepsDefaultInstances_AndLoadsOnlyChangedFolderClips()
        {
            // P30(실제 .vrma): 체크 변경은 폴더 클립만 바꾼다 — 기본 세트 인스턴스는 그대로(기본 52클립 재로드 576~608ms 제거).
            var charDir = Path.Combine(_packRoot, "Char");
            CopySome(ShippedVrmaDir("idle", "neutral"), charDir, 2);
            var names = Directory.GetFiles(charDir, "*.vrma").Select(Path.GetFileName).OrderBy(f => f, System.StringComparer.Ordinal).ToArray();
            _set = new VrmMotionSet();
            _set.Load(charDir, new[] { names[0] }, _packRoot, _holder.transform, new List<string>());
            Assert.IsTrue(_set.DefaultsComplete);
            var touchBefore = _set.DefaultTouch.ToList();
            var idleBefore = _set.DefaultIdle.ToList();
            var first = (VrmaClip)_set.Clips[names[0]];

            var diag = new List<string>();
            var removed = _set.SyncManifestClips(charDir, new[] { names[1] }, _holder.transform, diag);

            CollectionAssert.AreEqual(new IVrmMotionClip[] { first }, removed);
            Assert.IsFalse(_set.Clips.ContainsKey(names[0]));
            Assert.IsTrue(_set.Clips.ContainsKey(names[1]), string.Join(" | ", diag));
            CollectionAssert.AreEqual(touchBefore, _set.DefaultTouch, "기본 touch 인스턴스 그대로");
            CollectionAssert.AreEqual(idleBefore, _set.DefaultIdle, "기본 idle 인스턴스 그대로");
            Assert.IsNull(first.Pose, "뺀 폴더 클립은 폐기(숨은 인스턴스 파괴)");
        }

        [Test]
        public void LoadRoutine_LoadsTouchBeforeIdleAndReact()
        {
            var e = Routine(new List<string>());
            for (int i = 0; i < TouchClips; i++) Assert.IsTrue(e.MoveNext(), "슬라이스 " + i);
            // 찌르면 그 즉시 필요한 touch가 먼저 — idle(대기 타이머)·react(감정 전환)는 아직 비어 있어도 된다.
            Assert.AreEqual(TouchClips, _set.DefaultTouch.Count);
            Assert.AreEqual(0, _set.DefaultIdle.Count);
            Assert.AreEqual(0, _set.DefaultReactByMood.Count);
        }

        [Test]
        public void LoadRoutine_PickUnionDegradesGracefully_WhileStillLoading()
        {
            var e = Routine(new List<string>());
            var set = _set;
            // 클립 0개: 매니페스트 목록 → 버킷 → 폴백 버킷 → 평탄 목록이 전부 비어도 예외 없이 null.
            Assert.IsNull(set.PickUnion(new[] { "없음.vrma" }, set.DefaultIdleByMood, "happy", "neutral", set.DefaultIdle, null, () => 0, null, out _));
            Assert.IsNull(set.PickUnion(null, set.DefaultTouchByPart, "head", "general", set.DefaultTouch, null, () => 0, null, out _));
            e.MoveNext();
            // 1개 실린 뒤에는 head 버킷이 바로 후보가 된다.
            Assert.IsNotNull(set.PickUnion(null, set.DefaultTouchByPart, "head", "general", set.DefaultTouch, null, () => 0, null, out _));
        }

        [Test]
        public void LoadRoutine_Stops_WhenSetDisposedMidLoad()
        {
            var diag = new List<string>();
            var e = Routine(diag);
            Assert.IsTrue(e.MoveNext());
            Assert.AreEqual(1, _set.DefaultTouch.Count);

            _set.Dispose();                       // 캐릭터 교체 — 세트가 통째로 폐기된다
            Assert.IsFalse(e.MoveNext(), "폐기된 세트를 계속 채우면 안 된다");
            Assert.IsTrue(_set.IsDisposed);
            Assert.AreEqual(0, _set.DefaultTouch.Count);
            Assert.AreEqual(0, _set.DefaultIdle.Count);
            Assert.IsFalse(diag.Any(d => d.Contains("VRMA 폴더")), "중단된 로드는 완료 진단을 남기지 않는다");
        }

        [Test]
        public void LoadRoutine_SelfDisposes_WhenHolderDestroyedMidLoad()
        {
            var diag = new List<string>();
            var e = Routine(diag);
            Assert.IsTrue(e.MoveNext());

            Object.DestroyImmediate(_holder); _holder = null;   // 캐릭터 Root 파괴 → 홀더도 함께 사라진 상황
            Assert.IsFalse(e.MoveNext());
            Assert.IsTrue(_set.IsDisposed, "이미 만든 클립까지 스스로 회수해야 한다");
            Assert.AreEqual(0, _set.DefaultTouch.Count);
            Assert.IsTrue(diag.Any(d => d.Contains("모션 로드 중단")));
        }
    }
}
