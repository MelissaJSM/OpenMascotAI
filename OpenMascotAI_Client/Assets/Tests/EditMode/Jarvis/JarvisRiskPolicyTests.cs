using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tests
{
    public class JarvisRiskPolicyTests
    {
        [TestCase("safe", null, true, true, false)]
        [TestCase("confirm", null, true, true, true)]
        [TestCase("confirm", null, false, true, false)]
        [TestCase("safe", "recycle", true, true, true)]
        [TestCase("safe", "recycle", true, false, false)]
        [TestCase("safe", "powershell", false, true, true)]
        [TestCase("confirm", "powershell", false, false, false)]
        [TestCase(null, null, true, true, false)]
        public void ShouldConfirm_Table(string serverRisk, string localGroup, bool master, bool flag, bool expected)
        {
            var s = new JarvisSettings { confirmMaster = master, confirmRecycle = flag, confirmPowershell = flag };
            Assert.AreEqual(expected, JarvisRiskPolicy.ShouldConfirm(serverRisk, localGroup, s));
        }

        [Test]
        public void IsAffirmative_AndNegative_Korean()
        {
            foreach (var yes in new[] { "응", "네", "예", "어", "해", "해줘", "그래", "ㅇㅇ", "yes", "ok", "오케이", "진행해", "응 해줘", "네, 해주세요" })
                Assert.IsTrue(JarvisRiskPolicy.IsAffirmative(yes), yes);
            foreach (var no in new[] { "아니", "아니요", "아니오", "하지마", "하지 마", "취소", "no", "ㄴㄴ", "안돼", "됐어", "그만" })
                Assert.IsTrue(JarvisRiskPolicy.IsNegative(no), no);
            Assert.IsFalse(JarvisRiskPolicy.IsAffirmative("오늘 날씨 어때"));
            Assert.IsFalse(JarvisRiskPolicy.IsNegative("오늘 날씨 어때"));
            Assert.IsFalse(JarvisRiskPolicy.IsAffirmative("아니 해줘"), "부정어가 섞이면 긍정으로 보지 않는다");
        }

        /// <summary>
        /// 긍정은 토큰 완전 일치 + 토큰 3개 이하만 — 접두 일치를 쓰던 시절엔 "진행상황 알려줘"("진행"),
        /// "확인해 주세요"("확인"), "그래프 보여줘"("그래")가 전부 '예'로 삼켜져 확인 패널이 저절로 통과됐다.
        /// </summary>
        [TestCase("진행상황 알려줘", false)]
        [TestCase("확인해 주세요", false)]
        [TestCase("그래프 보여줘", false)]
        [TestCase("해줘야 하나", false)]
        [TestCase("응 해줘", true)]
        [TestCase("네, 해주세요", true)]
        [TestCase("오케이 진행해", true)]
        [TestCase("확인", true)]
        [TestCase("진행해", true)]
        [TestCase("해 줘", true)]
        public void IsAffirmative_ExactTokenOnly(string text, bool expected)
        {
            Assert.AreEqual(expected, JarvisRiskPolicy.IsAffirmative(text), text);
        }

        [Test]
        public void IsNegative_KeepsPrefixMatching_FailTowardNo()
        {
            // 부정은 접두 일치를 유지한다 — 놓치는 것보다 넓게 잡는 편이 안전하다.
            Assert.IsTrue(JarvisRiskPolicy.IsNegative("아니야"));
            Assert.IsTrue(JarvisRiskPolicy.IsNegative("취소해"));
            Assert.IsFalse(JarvisRiskPolicy.IsAffirmative("취소해"));
        }
    }
}
