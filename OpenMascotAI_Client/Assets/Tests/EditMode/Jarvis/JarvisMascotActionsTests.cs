using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>
    /// mascot action → 위험 그룹·on/off 해석. 도구(확인을 걸지)와 디스패처(무엇을 물을지)가 이 표를
    /// 함께 보므로, 여기가 어긋나면 "동의한 것"과 "실행된 것"이 달라진다. 서버 _mascot_risk와 1:1.
    /// </summary>
    public class JarvisMascotActionsTests
    {
        [TestCase("quit", "app_exit")]
        [TestCase("restart", "app_exit")]
        [TestCase("set_character", "mascot_mode")]
        [TestCase("  TOGGLE_THINK ", "mascot_mode")]
        // toggle_observe: 처음에는 무확인이었으나 실사용 로그에서 의도치 않은 모드 전환 확인(2026-09-01) —
        // 서술문을 명령으로 오인해 관찰(리얼톡) 모드가 조용히 켜졌다. 판단을 뒤집어 mascot_mode로 옮겼다.
        [TestCase("toggle_observe", "mascot_mode")]
        [TestCase(" Toggle_Observe ", "mascot_mode")]
        [TestCase("open_settings", null)]
        [TestCase("", null)]
        [TestCase(null, null)]
        public void RiskGroup_MatchesServerTable(string action, string expected)
            => Assert.AreEqual(expected, JarvisMascotActions.RiskGroup(action));

        [Test]
        public void RiskGroup_UsesTheSharedConstants()
        {
            Assert.AreEqual(JarvisRiskGroups.AppExit, JarvisMascotActions.RiskGroup("quit"));
            Assert.AreEqual(JarvisRiskGroups.MascotMode, JarvisMascotActions.RiskGroup(JarvisMascotActions.SetCharacter));
            CollectionAssert.Contains(JarvisRiskGroups.All, JarvisRiskGroups.MascotMode);
        }

        [TestCase("on", true)]
        [TestCase("TRUE", true)]
        [TestCase("1", true)]
        [TestCase("켜줘", true)]
        [TestCase("off", false)]
        [TestCase("0", false)]
        [TestCase("꺼", false)]
        [TestCase("끄기", false)]
        public void TryParseOnOff_ReadsKnownValues(string value, bool expected)
        {
            Assert.IsTrue(JarvisMascotActions.TryParseOnOff(value, out bool on));
            Assert.AreEqual(expected, on);
        }

        /// <summary>값이 없거나 모르는 값이면 "현재 상태의 반대"라 켠다/끈다를 단정할 수 없다 — 확인 문구가
        /// 거짓말하지 않도록 false를 돌려준다(호출부는 일반 문구로 떨어진다).</summary>
        [TestCase("")]
        [TestCase(null)]
        [TestCase("   ")]
        [TestCase("toggle")]
        [TestCase("아무거나")]
        public void TryParseOnOff_RefusesToGuess(string value)
            => Assert.IsFalse(JarvisMascotActions.TryParseOnOff(value, out _));
    }
}
