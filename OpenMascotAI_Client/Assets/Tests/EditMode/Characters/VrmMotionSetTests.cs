using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Characters.Vrm.Motion;

namespace OpenMascotAI.Characters.Tests
{
    public class VrmMotionSetTests
    {
        [Test]
        public void ShippedPackDirs_AllowsOnlyDefaultCharacterAndDefaultVrma()
        {
            Assert.IsTrue(CharacterPaths.ShouldShipPackDir("hiyori"));
            Assert.IsTrue(CharacterPaths.ShouldShipPackDir("DefaultVrma"));
            Assert.IsFalse(CharacterPaths.ShouldShipPackDir("Lucia"));        // 사용자 개인 빌드용 — 배포판에 넣지 않는다(스펙 2026-12-02 §3-0)
            Assert.IsFalse(CharacterPaths.ShouldShipPackDir("RadDoll"));       // 테스트 자산 — 동봉 금지
            Assert.IsFalse(CharacterPaths.ShouldShipPackDir(""));
        }

        [Test]
        public void DefaultId_IsLowercaseHiyori_SameAsSettings()
        {
            // 소문자 — 사용자 앱에 이미 있는 Characters/hiyori(가져온 캐릭터, id = 폴더 이름)가 그대로 기본 캐릭터가 된다(스펙 2026-12-02 §3-0).
            Assert.AreEqual("hiyori", CharacterPaths.DefaultId);
            Assert.AreEqual(global::OpenMascotAI.Settings.CharactersSettings.DefaultId, CharacterPaths.DefaultId, "설정의 기본 id와 같아야 한다");
        }

        [Test]
        public void DefaultVrmaDirs_UnderPackRoot()
        {
            var root = Path.Combine("X", "CharacterPacks");
            Assert.AreEqual(Path.Combine(root, "DefaultVrma", "idle"), CharacterPaths.DefaultVrmaIdleDir(root));
            Assert.AreEqual(Path.Combine(root, "DefaultVrma", "touch"), CharacterPaths.DefaultVrmaTouchDir(root));
        }

        [Test]
        public void Pick_PrefersCharacterList_ThenDefaults_ThenNull()
        {
            var a = new FakeClip { Name = "a" }; var d = new FakeClip { Name = "d" };
            var set = new VrmMotionSet();
            set.Clips["a.vrma"] = a;
            set.DefaultIdle.Add(d);
            Assert.AreSame(a, set.Pick(new[] { "a.vrma", "missing.vrma" }, set.DefaultIdle, () => 0));
            Assert.AreSame(d, set.Pick(new[] { "missing.vrma" }, set.DefaultIdle, () => 0));   // 목록엔 있으나 로드 안 됨 → 기본 세트
            Assert.AreSame(d, set.Pick(new string[0], set.DefaultIdle, () => 0));
            Assert.IsNull(set.Pick(new string[0], set.DefaultTouch, () => 0));
        }

        [Test]
        public void Pick_UsesRandomIndex_OverLoadedCandidatesOnly()
        {
            var a = new FakeClip { Name = "a" }; var b = new FakeClip { Name = "b" };
            var set = new VrmMotionSet(); set.Clips["a.vrma"] = a; set.Clips["b.vrma"] = b;
            Assert.AreSame(b, set.Pick(new[] { "a.vrma", "x.vrma", "b.vrma" }, null, () => 1));   // 후보 [a,b] 중 1
        }

        /// <summary>폐기 여부를 기록하는 가짜 클립 — 증분 재빌드(SyncManifestClips)의 소유·폐기 검증용.</summary>
        sealed class DisposableClip : IVrmMotionClip, System.IDisposable
        {
            public string Name { get; set; } = "";
            public float Length => 1f; public float FadeInTime => 0.5f; public float FadeOutTime => 0.5f;
            public bool Disposed;
            public void Dispose() => Disposed = true;
        }

        [Test]
        public void SyncManifestClips_ChangesOnlyManifestClips_DefaultsUntouched()
        {
            // P30: 매핑 창의 체크·프리셋 변경 — 폴더(매니페스트) 클립만 증감하고 기본 세트(52클립)는 다시 읽지 않는다.
            var set = new VrmMotionSet();
            var keep = new DisposableClip { Name = "keep.vrma" }; var drop = new DisposableClip { Name = "drop.vrma" };
            var builtin = new FakeClip { Name = "builtin.vrma" };
            set.Clips["keep.vrma"] = keep; set.Clips["drop.vrma"] = drop;
            set.DefaultIdle.Add(builtin); set.DefaultKeys[builtin] = "idle/neutral/builtin.vrma"; set.DefaultByKey["idle/neutral/builtin.vrma"] = builtin;
            var loaded = new List<string>();
            var removed = set.SyncManifestClips(new[] { "keep.vrma", "new.vrma", "", null, "new.vrma" },
                rel => { loaded.Add(rel); return (new DisposableClip { Name = rel }, null); }, new List<string>());
            CollectionAssert.AreEqual(new[] { "new.vrma" }, loaded, "이미 실린 클립은 다시 읽지 않는다(중복·빈 값 무시)");
            Assert.AreSame(keep, set.Clips["keep.vrma"]);
            Assert.IsFalse(set.Clips.ContainsKey("drop.vrma"));
            Assert.IsTrue(set.Clips.ContainsKey("new.vrma"));
            CollectionAssert.AreEqual(new IVrmMotionClip[] { drop }, removed);
            Assert.IsTrue(drop.Disposed, "뺀 클립은 폐기");
            Assert.IsFalse(keep.Disposed);
            Assert.AreSame(builtin, set.DefaultIdle[0], "기본 세트는 그대로");
            Assert.AreSame(builtin, set.DefaultByKey["idle/neutral/builtin.vrma"]);
        }

        [Test]
        public void Contains_TracksLiveClips_AfterIncrementalRebuild()
        {
            // K4 후속: 로딩 루프가 붙잡아 둔 클립이 증분 재빌드로 빠지면(폐기) 다시 재생하지 않게 — 세트에 아직 있는지 묻는다.
            var set = new VrmMotionSet();
            var keep = new DisposableClip { Name = "keep.vrma" }; var drop = new DisposableClip { Name = "drop.vrma" };
            var builtin = new FakeClip { Name = "builtin.vrma" };
            set.Clips["keep.vrma"] = keep; set.Clips["drop.vrma"] = drop;
            set.DefaultReactByMood["loading"] = new List<IVrmMotionClip> { builtin };
            set.DefaultKeys[builtin] = "react/loading/builtin.vrma"; set.DefaultByKey["react/loading/builtin.vrma"] = builtin;
            Assert.IsTrue(set.Contains(keep));
            Assert.IsTrue(set.Contains(drop));
            Assert.IsTrue(set.Contains(builtin), "기본 세트 클립도 살아 있는 클립");
            Assert.IsFalse(set.Contains(null));
            Assert.IsFalse(set.Contains(new FakeClip { Name = "stranger" }));

            set.SyncManifestClips(new[] { "keep.vrma" }, rel => (null, null), new List<string>());
            Assert.IsFalse(set.Contains(drop), "증분으로 빠진(폐기된) 클립");
            Assert.IsTrue(set.Contains(keep));
            Assert.IsTrue(set.Contains(builtin));

            set.Dispose();
            Assert.IsFalse(set.Contains(keep), "폐기된 세트의 클립은 하나도 살아 있지 않다");
            Assert.IsFalse(set.Contains(builtin));
        }

        [Test]
        public void SyncManifestClips_LoadFailure_GoesToDiagnostics()
        {
            var set = new VrmMotionSet();
            var diag = new List<string>();
            var removed = set.SyncManifestClips(new[] { "bad.vrma" }, rel => (null, "읽기 실패: " + rel), diag);
            Assert.AreEqual(0, removed.Count);
            Assert.IsFalse(set.Clips.ContainsKey("bad.vrma"));
            Assert.IsTrue(diag.Exists(d => d.Contains("읽기 실패: bad.vrma")), string.Join(" | ", diag));
        }

        [Test]
        public void SyncManifestClips_LoadedClipsAreOwned_DisposedWithTheSet()
        {
            var set = new VrmMotionSet();
            DisposableClip made = null;
            set.SyncManifestClips(new[] { "a.vrma" }, rel => (made = new DisposableClip { Name = rel }, null), null);
            set.Dispose();
            Assert.IsNotNull(made);
            Assert.IsTrue(made.Disposed, "증분으로 실은 클립도 세트가 소유한다");
        }

        [Test]
        public void DefaultsComplete_OnlyAfterFullLoad_AndNotAfterDispose()
        {
            // 증분 재빌드의 전제: 기본 세트까지 끝까지 실린 세트. 로드 중단·폐기된 세트는 전체 재로드로 간다.
            var set = new VrmMotionSet();
            Assert.IsFalse(set.DefaultsComplete);
            var noPack = Path.Combine(Path.GetTempPath(), "omai-no-pack-" + System.Guid.NewGuid().ToString("N"));
            set.Load("", new string[0], noPack, null, new List<string>());
            Assert.IsTrue(set.DefaultsComplete, "기본 폴더가 비어 있어도 끝까지 돌았으면 완료");
            set.Dispose();
            Assert.IsFalse(set.DefaultsComplete);
        }

        [Test]
        public void DefaultVrmaReactDir_UnderPackRoot()
        {
            var root = System.IO.Path.Combine("X", "CharacterPacks");
            Assert.AreEqual(System.IO.Path.Combine(root, "DefaultVrma", "react"), CharacterPaths.DefaultVrmaReactDir(root));
        }

        [Test]
        public void PickUnion_FallsBackThroughMoodThenNeutralThenFlatList()
        {
            var happy = new FakeClip { Name = "happy" };
            var neutral = new FakeClip { Name = "neutral" };
            var flat = new FakeClip { Name = "flat" };
            var set = new VrmMotionSet();

            set.DefaultIdleByMood["happy"] = new List<IVrmMotionClip> { happy };
            set.DefaultIdleByMood["neutral"] = new List<IVrmMotionClip> { neutral };
            set.DefaultIdle.Add(flat);

            Assert.AreSame(happy, set.PickUnion(null, set.DefaultIdleByMood, "happy", "neutral", set.DefaultIdle, null, () => 0, null, out _));
            Assert.AreSame(neutral, set.PickUnion(null, set.DefaultIdleByMood, "angry", "neutral", set.DefaultIdle, null, () => 0, null, out _), "빈 감정 → neutral");

            set.DefaultIdleByMood.Remove("neutral");
            Assert.AreSame(flat, set.PickUnion(null, set.DefaultIdleByMood, "angry", "neutral", set.DefaultIdle, null, () => 0, null, out _), "neutral도 없으면 전체 목록");
        }

        [Test]
        public void Pick_ExcludesLastPlayed_WhenOtherCandidatesExist()
        {
            var a = new FakeClip { Name = "a" };
            var b = new FakeClip { Name = "b" };
            var set = new VrmMotionSet();
            set.DefaultIdle.Add(a); set.DefaultIdle.Add(b);
            // 후보 [a,b]에서 a를 빼면 남는 건 b뿐 — 난수와 무관하게 b가 나와야 한다.
            Assert.AreSame(b, set.Pick(null, set.DefaultIdle, () => 0, exclude: a));
            Assert.AreSame(b, set.Pick(null, set.DefaultIdle, () => 1, exclude: a));
        }

        [Test]
        public void Pick_KeepsLastPlayed_WhenItIsTheOnlyCandidate()
        {
            var a = new FakeClip { Name = "a" };
            var set = new VrmMotionSet();
            set.DefaultIdle.Add(a);
            Assert.AreSame(a, set.Pick(null, set.DefaultIdle, () => 0, exclude: a), "후보가 하나뿐이면 반복이라도 재생");
        }

        [Test]
        public void TouchFolderOf_FoldsLeftRightIntoOneFolder()
        {
            Assert.AreEqual("head", OpenMascotAI.Characters.Vrm.VrmBoneGroups.TouchFolderOf(OpenMascotAI.Characters.Vrm.VrmBoneGroups.Head));
            Assert.AreEqual("body", OpenMascotAI.Characters.Vrm.VrmBoneGroups.TouchFolderOf(OpenMascotAI.Characters.Vrm.VrmBoneGroups.Body));
            Assert.AreEqual("arm", OpenMascotAI.Characters.Vrm.VrmBoneGroups.TouchFolderOf(OpenMascotAI.Characters.Vrm.VrmBoneGroups.LeftArm));
            Assert.AreEqual("arm", OpenMascotAI.Characters.Vrm.VrmBoneGroups.TouchFolderOf(OpenMascotAI.Characters.Vrm.VrmBoneGroups.RightArm));
            Assert.AreEqual("leg", OpenMascotAI.Characters.Vrm.VrmBoneGroups.TouchFolderOf(OpenMascotAI.Characters.Vrm.VrmBoneGroups.LeftLeg));
            Assert.AreEqual("leg", OpenMascotAI.Characters.Vrm.VrmBoneGroups.TouchFolderOf(OpenMascotAI.Characters.Vrm.VrmBoneGroups.RightLeg));
        }

        [Test]
        public void TouchFolderOf_UnknownOrNull_IsGeneral()
        {
            Assert.AreEqual("general", OpenMascotAI.Characters.Vrm.VrmBoneGroups.TouchFolderOf(null));
            Assert.AreEqual("general", OpenMascotAI.Characters.Vrm.VrmBoneGroups.TouchFolderOf("Tail"));
        }

        [Test]
        public void TouchFolders_AreAllKnownScanBuckets()
        {
            foreach (var g in OpenMascotAI.Characters.Vrm.VrmBoneGroups.All)
                CollectionAssert.Contains(DefaultVrmaScan.Parts, OpenMascotAI.Characters.Vrm.VrmBoneGroups.TouchFolderOf(g));
        }

        [Test]
        public void MoodBucketOf_MapsEverySlotToAKnownScanBucket()
        {
            foreach (var slot in EmotionSlots.All)
                CollectionAssert.Contains(DefaultVrmaScan.Moods, DefaultVrmaScan.MoodBucketOf(slot));
            CollectionAssert.Contains(DefaultVrmaScan.Moods, DefaultVrmaScan.MoodBucketOf(null));        // 슬롯 없음(Idle/Neutral)
            CollectionAssert.Contains(DefaultVrmaScan.Moods, DefaultVrmaScan.MoodBucketOf("Bewildered"));  // 알 수 없는 값
        }

        [Test]
        public void MoodBucketOf_LoadingHasItsOwnBucket_NotFoldedIntoNeutral()
        {
            // 로딩만 루프로 재생되므로 다른 감정과 같은 폴더로 접히면 대기 중 모션이 통째로 사라진다.
            Assert.AreEqual("loading", DefaultVrmaScan.MoodBucketOf(EmotionSlots.Loading));
            Assert.AreEqual("neutral", DefaultVrmaScan.MoodBucketOf(null));
            Assert.AreEqual("happy", DefaultVrmaScan.MoodBucketOf(EmotionSlots.Happy));
            Assert.AreEqual("sad", DefaultVrmaScan.MoodBucketOf(EmotionSlots.Sad));
            Assert.AreEqual("angry", DefaultVrmaScan.MoodBucketOf(EmotionSlots.Angry));
        }

        // ───────────────────────────────── 클립 출처와 좌우 반전
        //
        // 좌우 반전의 전제는 "클립이 왼쪽 기준으로 저작됐다"인데, 그 약속을 한 건 touch/arm·touch/leg뿐이다.
        // touch/general/wave는 오른팔 기준이라 뒤집으면 만진 팔이 아니라 반대쪽 팔이 움직인다.
        // 그래서 반전 판단은 "무엇을 만졌나"가 아니라 "클립을 실제로 어디서 골랐나"로 해야 한다.

        [Test]
        public void PickUnion_ReportsTheBucketItActuallyPickedFrom()
        {
            var arm = new FakeClip { Name = "arm" };
            var general = new FakeClip { Name = "general" };
            var set = new VrmMotionSet();
            set.DefaultTouchByPart["arm"] = new List<IVrmMotionClip> { arm };
            set.DefaultTouchByPart["general"] = new List<IVrmMotionClip> { general };

            Assert.AreSame(arm, set.PickUnion(null, set.DefaultTouchByPart, "arm", "general", set.DefaultTouch, null, () => 0, null, out var s1));
            Assert.AreEqual("arm", s1);

            // arm 폴더가 비면 general로 흘러간다 — 출처도 general이어야 한다(요청한 arm이 아니라).
            set.DefaultTouchByPart["arm"].Clear();
            Assert.AreSame(general, set.PickUnion(null, set.DefaultTouchByPart, "arm", "general", set.DefaultTouch, null, () => 0, null, out var s2));
            Assert.AreEqual("general", s2, "폴백으로 흘러갔는데 요청 버킷을 출처라고 하면 반대쪽 팔이 움직인다");
        }

        [Test]
        public void PickUnion_FlatFallbackAndManifestList_AreNotLeftAuthoredBuckets()
        {
            var flat = new FakeClip { Name = "flat" };
            var manifest = new FakeClip { Name = "m" };
            var set = new VrmMotionSet();
            set.DefaultTouch.Add(flat);

            Assert.AreSame(flat, set.PickUnion(null, set.DefaultTouchByPart, "arm", "general", set.DefaultTouch, null, () => 0, null, out var sFlat));
            Assert.AreEqual(VrmMotionSet.SourceFlat, sFlat);
            CollectionAssert.DoesNotContain(DefaultVrmaScan.Parts, sFlat, "평탄 폴백 출처가 폴더 이름과 겹치면 안 된다");

            set.Clips["m.vrma"] = manifest;
            Assert.AreSame(manifest, set.PickUnion(new[] { "m.vrma" }, set.DefaultTouchByPart, "arm", "general", set.DefaultTouch, null, () => 0, null, out var sMan));
            Assert.AreEqual(VrmMotionSet.SourceManifest, sMan);
            CollectionAssert.DoesNotContain(DefaultVrmaScan.Parts, sMan, "매니페스트 출처가 폴더 이름과 겹치면 안 된다");
        }

        [Test]
        public void PickUnion_ReportsNullSource_WhenNothingIsAvailable()
        {
            var set = new VrmMotionSet();
            Assert.IsNull(set.PickUnion(null, set.DefaultTouchByPart, "arm", "general", set.DefaultTouch, null, () => 0, null, out var s));
            Assert.IsNull(s);
        }

        [Test]
        public void ShouldMirrorTouch_OnlyForLeftAuthoredBuckets_OnARightSideTouch()
        {
            const string right = OpenMascotAI.Characters.Vrm.VrmBoneGroups.RightArm;
            const string left = OpenMascotAI.Characters.Vrm.VrmBoneGroups.LeftArm;

            // 왼쪽 기준으로 저작된 두 폴더 + 오른쪽 접촉 = 유일한 반전 조건.
            Assert.IsTrue(OpenMascotAI.Characters.Vrm.VrmBoneGroups.ShouldMirrorTouch("arm", right));
            Assert.IsTrue(OpenMascotAI.Characters.Vrm.VrmBoneGroups.ShouldMirrorTouch("leg", OpenMascotAI.Characters.Vrm.VrmBoneGroups.RightLeg));

            // 왼쪽 접촉은 클립 그대로.
            Assert.IsFalse(OpenMascotAI.Characters.Vrm.VrmBoneGroups.ShouldMirrorTouch("arm", left));

            // general로 흘러갔으면 오른쪽을 만졌어도 뒤집지 않는다 — wave가 오른팔 기준이라서다.
            Assert.IsFalse(OpenMascotAI.Characters.Vrm.VrmBoneGroups.ShouldMirrorTouch("general", right),
                "general 폴백을 뒤집으면 오른팔 기준 wave가 왼팔로 재생된다");
            Assert.IsFalse(OpenMascotAI.Characters.Vrm.VrmBoneGroups.ShouldMirrorTouch("head", right));
            Assert.IsFalse(OpenMascotAI.Characters.Vrm.VrmBoneGroups.ShouldMirrorTouch("body", right));
            Assert.IsFalse(OpenMascotAI.Characters.Vrm.VrmBoneGroups.ShouldMirrorTouch(VrmMotionSet.SourceFlat, right));
            Assert.IsFalse(OpenMascotAI.Characters.Vrm.VrmBoneGroups.ShouldMirrorTouch(VrmMotionSet.SourceManifest, right),
                "캐릭터가 직접 넣은 클립은 좌우 규약을 약속한 적이 없다");
            Assert.IsFalse(OpenMascotAI.Characters.Vrm.VrmBoneGroups.ShouldMirrorTouch(null, right));
        }

        /// <summary>
        /// 반전 대상 폴더(arm·leg)는 전부 스캔이 아는 버킷이어야 하고, 출처 표식은 그 어휘 밖이어야 한다 —
        /// 겹치면 매니페스트 클립이 arm으로 오인돼 뒤집힌다.
        /// </summary>
        [Test]
        public void MirrorableBuckets_AreScanBuckets_AndSourceMarkersAreNot()
        {
            CollectionAssert.Contains(DefaultVrmaScan.Parts, OpenMascotAI.Characters.Vrm.VrmBoneGroups.TouchArm);
            CollectionAssert.Contains(DefaultVrmaScan.Parts, OpenMascotAI.Characters.Vrm.VrmBoneGroups.TouchLeg);
            CollectionAssert.DoesNotContain(DefaultVrmaScan.Parts, VrmMotionSet.SourceFlat);
            CollectionAssert.DoesNotContain(DefaultVrmaScan.Parts, VrmMotionSet.SourceManifest);
            CollectionAssert.DoesNotContain(DefaultVrmaScan.Moods, VrmMotionSet.SourceFlat);
            CollectionAssert.DoesNotContain(DefaultVrmaScan.Moods, VrmMotionSet.SourceManifest);
        }
    }
}
