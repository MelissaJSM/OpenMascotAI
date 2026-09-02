using System;
using NUnit.Framework;
using OpenMascotAI.Server.Protocol;
using UnityEngine;

namespace OpenMascotAI.Server.Protocol.Tests
{
    public class SpeakerVerdictTests
    {
        [Test]
        public void IsJudged_SentinelIsNotJudged_CosineRangeIsJudged()
        {
            // 센티널(-2)만 "판정 없음" — 코사인 치역 [-1,1]은 전부 실제 판정으로 봐야 한다.
            Assert.IsFalse(SpeakerVerdict.IsJudged(SpeakerVerdict.NotJudged));
            Assert.IsFalse(SpeakerVerdict.IsJudged(-2f));
            Assert.IsTrue(SpeakerVerdict.IsJudged(-1f));
            Assert.IsTrue(SpeakerVerdict.IsJudged(-0.05f));
            Assert.IsTrue(SpeakerVerdict.IsJudged(0f));
            Assert.IsTrue(SpeakerVerdict.IsJudged(1f));
        }

        /// <summary>센티널 방식이 성립하려면 JsonUtility가 "키 없음"에서 필드 초기자를 덮어쓰지 않아야 한다.</summary>
        [Serializable]
        private class Probe
        {
            public float similarity = SpeakerVerdict.NotJudged;
            public int index = -1;
        }

        [Test]
        public void JsonUtility_MissingKeys_KeepFieldInitializers()
        {
            var p = JsonUtility.FromJson<Probe>("{\"ok\":true}");
            Assert.AreEqual(SpeakerVerdict.NotJudged, p.similarity, "키가 없으면 초기자(-2)가 살아야 센티널이 성립한다");
            Assert.AreEqual(-1, p.index);
        }
    }
}
