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
    }
}
