using System.IO;
using System.Linq;
using NUnit.Framework;
using ProjectLucia.Characters.Vrm.Motion;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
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
    }
}
