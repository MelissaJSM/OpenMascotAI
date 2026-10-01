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

        /// <summary>
        /// 부록 S6 — 긍정어 하나가 섞였다고 승인하지 않는다. 모든 낱말이 긍정일 때만 '예'이고,
        /// 머뭇거림 낱말("잠깐"·"안"·"좀"·"기다려"·"말고")은 거부 쪽으로 센다.
        /// </summary>
        [TestCase("어 잠깐만")]
        [TestCase("확인 좀 해볼게")]
        [TestCase("어 안 할래")]
        [TestCase("잠깐만")]
        [TestCase("기다려")]
        [TestCase("좀 있다 해")]
        [TestCase("이따 할게")]
        public void HesitationAndMixed_AreNotApproved(string text)
        {
            Assert.IsFalse(JarvisRiskPolicy.IsAffirmative(text), text + " 는 승인되면 안 된다");
        }

        [TestCase("어 잠깐만")]
        [TestCase("어 안 할래")]
        [TestCase("잠깐")]
        [TestCase("기다려")]
        [TestCase("이거 말고")]
        public void Hesitation_CountsAsNegative(string text)
        {
            Assert.IsTrue(JarvisRiskPolicy.IsNegative(text), text + " 는 거부로 봐야 한다");
        }

        [Test]
        public void KeptApprovals_StillPass()
        {
            foreach (var yes in new[] { "응", "네", "해 줘", "응 해줘", "네, 해주세요", "오케이 진행해", "그래", "좋아" })
                Assert.IsTrue(JarvisRiskPolicy.IsAffirmative(yes), yes);
        }

        /// <summary>
        /// 부록 S6 — 고위험 그룹(powershell·power·force_kill)의 확인은 화자 등록이 없으면 음성 답을 받지 않는다.
        /// 저위험 그룹과 화자 등록이 된 경우는 음성 답을 그대로 받고, 타이핑 답은 이 제한과 무관하다(호출부가 가른다).
        /// </summary>
        [TestCase("powershell", false, false)]
        [TestCase("power", false, false)]
        [TestCase("force_kill", false, false)]
        [TestCase("powershell", true, true)]
        [TestCase("power", true, true)]
        [TestCase("recycle", false, true)]
        [TestCase("file_overwrite", false, true)]
        [TestCase("input", false, true)]
        [TestCase(null, false, true)]
        public void VoiceAnswerAllowed_HighRiskNeedsEnrollment(string group, bool enrolled, bool expected)
        {
            Assert.AreEqual(expected, JarvisRiskPolicy.VoiceAnswerAllowed(group, enrolled));
        }

        /// <summary>검토(최종) 4 — 여러 단계를 한 번에 묻는 루틴 확인은 가장 엄한 그룹(PowerShell > 전원 > 강제 종료 > 그 밖의 첫 그룹)을 쓴다.</summary>
        [Test]
        public void MostSevereGroup_PrefersHighRisk()
        {
            Assert.AreEqual(JarvisRiskGroups.Power, JarvisRiskPolicy.MostSevereGroup(new[] { "recycle", "power" }));
            Assert.AreEqual(JarvisRiskGroups.Powershell, JarvisRiskPolicy.MostSevereGroup(new[] { "input", "power", "powershell" }));
            Assert.AreEqual(JarvisRiskGroups.ForceKill, JarvisRiskPolicy.MostSevereGroup(new[] { "file_overwrite", "force_kill" }));
            Assert.AreEqual(JarvisRiskGroups.Recycle, JarvisRiskPolicy.MostSevereGroup(new[] { "recycle", "input" }), "고위험이 없으면 첫 그룹");
            Assert.IsNull(JarvisRiskPolicy.MostSevereGroup(new string[0]));
            Assert.IsNull(JarvisRiskPolicy.MostSevereGroup(new[] { null, "" }));
            Assert.IsNull(JarvisRiskPolicy.MostSevereGroup(null));
        }

        /// <summary>검토 3 — 다른 기기 서버 동의 확인도 고위험: 화자 등록이 없으면 음성 "응"으로 승인하지 않는다(버튼·입력만).</summary>
        [Test]
        public void VoiceAnswerAllowed_RemoteConsentIsHighRisk()
        {
            Assert.IsFalse(JarvisRiskPolicy.VoiceAnswerAllowed(JarvisRiskPolicy.RemoteConsentGroup, false));
            Assert.IsTrue(JarvisRiskPolicy.VoiceAnswerAllowed(JarvisRiskPolicy.RemoteConsentGroup, true));
            CollectionAssert.DoesNotContain(JarvisRiskGroups.All, JarvisRiskPolicy.RemoteConsentGroup, "서버 RISK_GROUPS 파리티 목록에는 넣지 않는다(클라 전용 확인)");
        }
    }
}
