using NUnit.Framework;
using OpenMascotAI.Characters;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>모션 출처 정책(스펙 2026-08-28 모션 출처) — 직렬화·보정·선택 규칙 계약.</summary>
    public class MotionSourcePolicyTests
    {
        [Test]
        public void Manifest_MotionSource_RoundTripsAndDefaultsToAuthor()
        {
            var m = CharacterManifest.FromJson("{\"schemaVersion\":2}");
            Assert.AreEqual(MotionSourcePolicy.Author, m.MotionSource, "미지정 = Author(기존 캐릭터 호환)");
            m.MotionSource = MotionSourcePolicy.Builtin;
            var again = CharacterManifest.FromJson(UnityEngine.JsonUtility.ToJson(m));
            Assert.AreEqual(MotionSourcePolicy.Builtin, again.MotionSource);
            m.MotionSource = MotionSourcePolicy.Mixed;
            Assert.AreEqual(MotionSourcePolicy.Mixed, CharacterManifest.FromJson(UnityEngine.JsonUtility.ToJson(m)).MotionSource);
            // 알 수 없는 값은 Author로 보정
            var junk = CharacterManifest.FromJson("{\"schemaVersion\":2,\"motionSource\":\"banana\"}");
            Assert.AreEqual(MotionSourcePolicy.Author, junk.MotionSource);
        }

        sealed class FakeClip : OpenMascotAI.Characters.Vrm.Motion.IVrmMotionClip
        {
            public string Name { get; set; } = "";
            public float Length => 1f; public float FadeInTime => 0.5f; public float FadeOutTime => 0.5f;
        }

        [Test]
        public void PickBucket_Builtin_SkipsManifestList()
        {
            var set = new OpenMascotAI.Characters.Vrm.Motion.VrmMotionSet();
            var authorClip = new FakeClip { Name = "author.vrma" };
            var bucketClip = new FakeClip { Name = "bucket.vrma" };
            set.Clips["author.vrma"] = authorClip;
            var byBucket = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<OpenMascotAI.Characters.Vrm.Motion.IVrmMotionClip>>
            { ["body"] = new() { bucketClip } };
            // Author: 매니페스트 목록 우선
            var a = set.PickBucket(new[] { "author.vrma" }, byBucket, "body", "general", null, () => 0, null,
                                   MotionSourcePolicy.Author, out var srcA);
            Assert.AreSame(authorClip, a); Assert.AreEqual(OpenMascotAI.Characters.Vrm.Motion.VrmMotionSet.SourceManifest, srcA);
            // Builtin: 목록 무시 → 버킷
            var b = set.PickBucket(new[] { "author.vrma" }, byBucket, "body", "general", null, () => 0, null,
                                   MotionSourcePolicy.Builtin, out var srcB);
            Assert.AreSame(bucketClip, b); Assert.AreEqual("body", srcB);
        }

        [Test]
        public void PickBucket_Mixed_PoolsBothAndReportsSource()
        {
            var set = new OpenMascotAI.Characters.Vrm.Motion.VrmMotionSet();
            var authorClip = new FakeClip { Name = "author.vrma" };
            var bucketClip = new FakeClip { Name = "bucket.vrma" };
            set.Clips["author.vrma"] = authorClip;
            var byBucket = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<OpenMascotAI.Characters.Vrm.Motion.IVrmMotionClip>>
            { ["body"] = new() { bucketClip } };
            // randIndex 0 → 합산 풀의 첫 후보(매니페스트 쪽), 1 → 버킷 쪽. Pick의 나머지 연산 규약과 동일.
            var m0 = set.PickBucket(new[] { "author.vrma" }, byBucket, "body", "general", null, () => 0, null,
                                    MotionSourcePolicy.Mixed, out var src0);
            var m1 = set.PickBucket(new[] { "author.vrma" }, byBucket, "body", "general", null, () => 1, null,
                                    MotionSourcePolicy.Mixed, out var src1);
            Assert.AreSame(authorClip, m0); Assert.AreEqual(OpenMascotAI.Characters.Vrm.Motion.VrmMotionSet.SourceManifest, src0);
            Assert.AreSame(bucketClip, m1); Assert.AreEqual("body", src1);
            // 매니페스트 후보가 없으면 Mixed는 기존 체인과 동일
            var m2 = set.PickBucket(null, byBucket, "body", "general", null, () => 0, null,
                                    MotionSourcePolicy.Mixed, out var src2);
            Assert.AreSame(bucketClip, m2); Assert.AreEqual("body", src2);
            // 합산 풀이 완전히 비면(매니페스트·요청 버킷 모두 없음) 기존 체인의 폴백 버킷으로 내려간다
            var fallbackClip = new FakeClip { Name = "general.vrma" };
            var byBucket2 = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<OpenMascotAI.Characters.Vrm.Motion.IVrmMotionClip>>
            { ["general"] = new() { fallbackClip } };
            var m3 = set.PickBucket(null, byBucket2, "body", "general", null, () => 0, null,
                                    MotionSourcePolicy.Mixed, out var src3);
            Assert.AreSame(fallbackClip, m3); Assert.AreEqual("general", src3);
        }

        [Test]
        public void Live2D_FilterBySource_MatchesPolicyDisplayContract()
        {
            // 2026-08-29 개정(표시=재생 통일): Author=원작자만(없으면 전체 폴백), Builtin=생성물만, Mixed=전부.
            var files = new[] { "motion1.motion3.json", "oma_idle_sway.motion3.json" };
            CollectionAssert.AreEqual(new[] { "oma_idle_sway.motion3.json" },
                OpenMascotAI.Characters.AutoGen.Live2DAutoSet.FilterBySource(files, MotionSourcePolicy.Builtin));
            CollectionAssert.AreEqual(new[] { "motion1.motion3.json" },
                OpenMascotAI.Characters.AutoGen.Live2DAutoSet.FilterBySource(files, MotionSourcePolicy.Author));
            CollectionAssert.AreEqual(files,
                OpenMascotAI.Characters.AutoGen.Live2DAutoSet.FilterBySource(files, MotionSourcePolicy.Mixed));
            // Author인데 원작자가 0개 = "원작자 우선, 없으면 내장 폴백" — 전체(생성물)로 폴백해 기존 캐릭터가 벙어리가 되지 않는다
            var onlyGenerated = new[] { "oma_idle_sway.motion3.json" };
            CollectionAssert.AreEqual(onlyGenerated,
                OpenMascotAI.Characters.AutoGen.Live2DAutoSet.FilterBySource(onlyGenerated, MotionSourcePolicy.Author));
            Assert.IsNull(OpenMascotAI.Characters.AutoGen.Live2DAutoSet.FilterBySource(null, MotionSourcePolicy.Builtin));
            Assert.IsNull(OpenMascotAI.Characters.AutoGen.Live2DAutoSet.FilterBySource(null, MotionSourcePolicy.Author));
        }
    }
}
