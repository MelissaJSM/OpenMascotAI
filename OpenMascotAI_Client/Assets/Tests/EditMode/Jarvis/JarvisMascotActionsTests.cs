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
        public void NotDone_RoundTrips_AndPlainResultsAreNot()
        {
            // 하지 않은 동작의 까닭(숨은 개발자 도구 탭 — 대신 켜지 않는다) — 표지를 붙여 돌려주고 도구가 떼어 낸다(캐릭터 앱 C7)
            var result = JarvisMascotActions.NotDone("'개발자 도구' 탭은 켜야 보이는 탭이에요");
            Assert.That(JarvisMascotActions.TryNotDone(result, out var why), Is.True);
            Assert.That(why, Is.EqualTo("'개발자 도구' 탭은 켜야 보이는 탭이에요"));
            Assert.That(JarvisMascotActions.TryNotDone("설정 창 '일반' 탭을 열었어요", out _), Is.False);
            Assert.That(JarvisMascotActions.TryNotDone(null, out _), Is.False);
        }

        [Test]
        public void SelfTools_ReportsNotDoneAsAFailure()
        {
            // C2 검토 후속 — 숨은 탭을 열지 않았는데 성공으로 적혀 모델·실행 기록이 '열었다'로 읽었다. 이제 실패(not_done)이고 까닭은 그대로 모델에 간다.
            var notDone = OpenMascotAI.Jarvis.Tools.SelfTools.OutcomeOf("open_tab", JarvisMascotActions.NotDone("켜야 보이는 탭이에요"));
            Assert.That(notDone.Ok, Is.False);
            Assert.That(notDone.Error, Is.EqualTo("not_done"));
            Assert.That(notDone.Output, Is.EqualTo("켜야 보이는 탭이에요"));
            Assert.That(OpenMascotAI.Jarvis.Tools.SelfTools.OutcomeOf("open_tab", "설정 창 '일반' 탭을 열었어요").Ok, Is.True);
            Assert.That(OpenMascotAI.Jarvis.Tools.SelfTools.OutcomeOf("fly", null).Error, Is.EqualTo("not_supported"));
        }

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

        // ── M2: move_to 위치 값 파서(MascotCorner) ──────────────────────────
        const float M = MascotCorner.Margin;

        [TestCase("가운데", 0.5f, 0.5f)]
        [TestCase("center", 0.5f, 0.5f)]
        [TestCase("중앙", 0.5f, 0.5f)]
        [TestCase("왼쪽 아래", M, M)]
        [TestCase("bottom-left", M, M)]
        [TestCase("좌하단", M, M)]
        [TestCase("오른쪽 아래", 1f - M, M)]
        [TestCase("bottom right", 1f - M, M)]
        [TestCase("우하단", 1f - M, M)]
        [TestCase("왼쪽 위", M, 1f - M)]
        [TestCase("top-left", M, 1f - M)]
        [TestCase("좌상단", M, 1f - M)]
        [TestCase("오른쪽 위", 1f - M, 1f - M)]
        [TestCase("우상단", 1f - M, 1f - M)]
        [TestCase("왼쪽", M, 0.5f)]
        [TestCase("right", 1f - M, 0.5f)]
        [TestCase("위", 0.5f, 1f - M)]
        [TestCase("아래", 0.5f, M)]
        public void MascotCorner_Parses(string value, float ax, float ay)
        {
            Assert.IsTrue(MascotCorner.TryParse(value, out var gotX, out var gotY), value);
            Assert.AreEqual(ax, gotX, 0.001f, value + " x");
            Assert.AreEqual(ay, gotY, 0.001f, value + " y");
        }

        [TestCase("")]
        [TestCase(null)]
        [TestCase("아무데나")]
        [TestCase("저쪽")]
        public void MascotCorner_UnknownIsRejected(string value)
            => Assert.IsFalse(MascotCorner.TryParse(value, out _, out _));
    }
}
