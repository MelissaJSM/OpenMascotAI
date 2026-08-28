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
    }
}
