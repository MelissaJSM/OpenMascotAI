using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Characters.Vrm.Motion;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>실제 .vrma가 CharacterPacks/DefaultVrma/{idle,touch}에 있을 때만 도는 통합 테스트(없으면 Ignore — 사용자가 나중에 넣는다).</summary>
    public class VrmaClipTests
    {
        static string FirstVrma()
        {
            foreach (var dir in new[] { CharacterPaths.DefaultVrmaIdleDir(LuciaPack.PackRoot), CharacterPaths.DefaultVrmaTouchDir(LuciaPack.PackRoot) })
                // 하위 버킷 폴더(idle/neutral, touch/general …)까지 훑는다 — 기본 세트가 버킷별로 나뉜 뒤
                // 직속 .vrma가 없어져 이 테스트가 조용히 Ignore로 빠져 있었다(2026-08-19).
                if (Directory.Exists(dir)) { var f = Directory.GetFiles(dir, "*.vrma", SearchOption.AllDirectories).FirstOrDefault(); if (f != null) return f; }
            return null;
        }

        [Test]
        public void LoadsSamplesAndDisposes_IfAnyVrmaPresent()
        {
            var path = FirstVrma();
            if (path == null) Assert.Ignore("CharacterPacks/DefaultVrma/{idle,touch}에 .vrma 없음 — 건너뜀");
            var holder = new GameObject("holder");
            try
            {
                var clip = VrmaClip.LoadSync(path, holder.transform, out var err);
                Assert.IsNotNull(clip, err);
                Assert.Greater(clip.Length, 0f);
                Assert.IsNotNull(clip.Pose); Assert.IsNotNull(clip.TPose);
                clip.Sample(Mathf.Min(0.1f, clip.Length));
                var q = clip.Pose.GetNormalizedLocalRotation(HumanBodyBones.Hips, HumanBodyBones.LastBone);
                Assert.IsFalse(float.IsNaN(q.x));
                Assert.IsTrue(clip.TPose.GetWorldTransform(HumanBodyBones.Hips).HasValue);
                clip.Dispose();
                Assert.AreEqual(0, holder.transform.childCount);
            }
            finally { Object.DestroyImmediate(holder); }
        }

        /// <summary>
        /// 외부 저작 클립의 수평 재센터링(2026-08-28 3차 제보: 사용자 캐릭터의 idle_loop.vrma가
        /// 골반 X 오프셋을 품은 채 재생돼 캐릭터가 옆으로 밀렸다). 로드 시 클립 전 구간의 골반 X
        /// 오프셋 평균을 재서(HipsXBias) 드라이버가 빼게 한다 — 앱 동봉 클립은 평균이 ~0이라 무영향.
        /// </summary>
        [Test]
        public void LoadSync_MeasuresHipsXBias_ForOffCenterClip()
        {
            // 클립 내내 골반이 +5cm 옆에 있는 "옆으로 저작된" 클립을 만들어 내보낸다.
            var b = new OpenMascotAI.Vrma.VrmaBuilder("bias_test", 1.0f)
                .Key(0f, p => p.Hips(x: 0.05f, z: 0f))
                .Key(1.0f, p => p.Hips(x: 0.05f, z: 0f));
            var path = Path.Combine(Path.GetTempPath(), "oma_bias_test.vrma");
            var holder = new GameObject("holder");
            try
            {
                OpenMascotAI.Vrma.VrmaExporter.Write(b, path);
                var clip = VrmaClip.LoadSync(path, holder.transform, out var err);
                Assert.IsNotNull(clip, err);
                Assert.AreEqual(0.05f, clip.HipsXBias, 0.01f, "클립 전 구간의 골반 X 오프셋 평균이 잡혀야 한다");
                clip.Dispose();
            }
            finally
            {
                Object.DestroyImmediate(holder);
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Test]
        public void LoadSync_HipsXBias_IsNearZero_ForShippedClips()
        {
            var path = FirstVrma();
            if (path == null) Assert.Ignore("CharacterPacks/DefaultVrma/{idle,touch}에 .vrma 없음 — 건너뜀");
            var holder = new GameObject("holder");
            try
            {
                var clip = VrmaClip.LoadSync(path, holder.transform, out var err);
                Assert.IsNotNull(clip, err);
                Assert.AreEqual(0f, clip.HipsXBias, 0.012f, "동봉 클립은 평균 상한(±1cm) 계약 덕에 바이어스가 거의 0이어야 한다");
                clip.Dispose();
            }
            finally { Object.DestroyImmediate(holder); }
        }
    }
}
