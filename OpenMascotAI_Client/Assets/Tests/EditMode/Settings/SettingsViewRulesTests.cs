// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/SettingsViewRulesTests.cs
// 설정 창 보기 규칙(Settings/SettingsViewRules, 스펙 2026-10-16 character-app-ui §2-2·§4-3 — C1 검토 후속 I2·C2 검토 후속 M2) — 고급 전용 탭만 숨고, 숨은 탭
// 버튼과 그 바로 앞 구분선이 함께 숨으며 다른 칸은 그대로, 끄는데 숨은 탭을 보던 중이면 캐릭터 탭으로, "고급" 소제목은 뒤 줄이 하나라도 보일 때만,
// 그래픽 탭 '직접 설정' 안내 두 줄은 보기 × 직접 설정 여부로(캐릭터 앱 C4a).
// EN: Settings-view rules — only the advanced-only tab hides, its button and the divider right before it hide together, other
//     children are left alone, turning advanced off on a hidden tab moves to the fallback, and the sub-heading needs a visible row.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;

namespace OpenMascotAI.Settings.Tests
{
    public class SettingsViewRulesTests
    {
        const NavChildKind B = NavChildKind.Button, D = NavChildKind.Divider, O = NavChildKind.Other;

        [Test]
        public void IsPageHidden_OnlyTheAdvancedOnlyTab_WithoutAdvanced()
        {
            Assert.That(SettingsViewRules.IsPageHidden("Debug", false), Is.True, "개발자 도구 — 고급 전용");
            Assert.That(SettingsViewRules.IsPageHidden("Debug", true), Is.False);
            Assert.That(SettingsViewRules.IsPageHidden("Guide", false), Is.False, "도움말·정보는 늘 보인다");
            Assert.That(SettingsViewRules.IsPageHidden("About", false), Is.False);
            Assert.That(SettingsViewRules.IsPageHidden("Menu", false), Is.False, "줄 단위로 나누는 페이지는 탭째 숨지 않는다");
            Assert.That(SettingsViewRules.IsPageHidden(null, false), Is.False);
        }

        [Test]
        public void NavChildVisibility_HidesTheHiddenTabButton_AndTheDividerRightBeforeIt()
        {
            // 탭 0 1 | 2 | 3 — 마지막 묶음(구분선 + 탭 3)이 고급 전용
            var kinds = new[] { B, B, D, B, D, B };
            var show = SettingsViewRules.NavChildVisibility(kinds, tab => tab == 3);
            Assert.That(show, Is.EqualTo(new bool?[] { true, true, true, true, false, false }));
            var all = SettingsViewRules.NavChildVisibility(kinds, tab => false);
            Assert.That(all, Is.EqualTo(new bool?[] { true, true, true, true, true, true }), "고급을 켜면 되살린다");
        }

        [Test]
        public void NavChildVisibility_LeavesOtherChildren_AndLooseDividersAlone()
        {
            var kinds = new[] { O, B, D, O, B, D };
            var show = SettingsViewRules.NavChildVisibility(kinds, tab => tab == 1);
            Assert.That(show, Is.EqualTo(new bool?[] { null, true, null, null, false, null }), "버튼 바로 앞이 아닌 구분선·다른 칸은 그대로");
            Assert.That(SettingsViewRules.NavChildVisibility(null, tab => true), Is.Empty);
            Assert.That(SettingsViewRules.NavChildVisibility(new[] { B }, null), Is.EqualTo(new bool?[] { true }), "판정이 없으면 다 보인다");
        }

        [Test]
        public void TabAfterViewChange_MovesOnlyWhenTurningOffOnAHiddenTab()
        {
            const int character = 0, debug = 10;
            System.Func<int, bool> hidden = tab => tab == debug;
            Assert.That(SettingsViewRules.TabAfterViewChange(false, true, debug, hidden, character), Is.EqualTo(character), "끄는데 개발자 도구를 보던 중");
            Assert.That(SettingsViewRules.TabAfterViewChange(false, true, 3, hidden, character), Is.Null, "다른 탭이면 그대로");
            Assert.That(SettingsViewRules.TabAfterViewChange(false, false, debug, hidden, character), Is.Null, "창이 닫혀 있으면 그대로");
            Assert.That(SettingsViewRules.TabAfterViewChange(true, true, debug, hidden, character), Is.Null, "켤 때는 옮기지 않는다");
            Assert.That(SettingsViewRules.TabAfterViewChange(false, true, debug, null, character), Is.Null);
        }

        [Test]
        public void HeaderVisible_NeedsOneContextVisibleRow()
        {
            Assert.That(SettingsViewRules.HeaderVisible(new[] { false, false, false, false }), Is.False, "대기 모션을 끄면 무작위·고정 칸이 다 숨는다 — 머리만 남은 '고급'은 숨긴다");
            Assert.That(SettingsViewRules.HeaderVisible(new[] { true, false, false, false }), Is.True);
            Assert.That(SettingsViewRules.HeaderVisible(new[] { false, false, false, true }), Is.True);
            Assert.That(SettingsViewRules.HeaderVisible(new bool[0]), Is.False);
            Assert.That(SettingsViewRules.HeaderVisible(null), Is.False);
        }

        // 그래픽 탭 '직접 설정' 안내 두 줄(캐릭터 앱 C4a, 스펙 §3-2) — 기본 보기 + 직접 설정이면 "고급에서 바꿀 수 있어요", 고급 보기 + 직접 설정 아님이면 "직접 설정일 때만"
        [TestCase(false, true, true)]
        [TestCase(false, false, false)]
        [TestCase(true, true, false)]
        [TestCase(true, false, false)]
        public void CustomDetailsHintVisible_OnlyInTheSimpleViewWithCustom(bool advanced, bool custom, bool shown)
        {
            Assert.That(SettingsViewRules.CustomDetailsHintVisible(advanced, custom), Is.EqualTo(shown));
        }

        [TestCase(true, false, true)]
        [TestCase(true, true, false)]
        [TestCase(false, false, false)]
        [TestCase(false, true, false)]
        public void CustomOnlyNoteVisible_OnlyInTheAdvancedViewWithoutCustom(bool advanced, bool custom, bool shown)
        {
            Assert.That(SettingsViewRules.CustomOnlyNoteVisible(advanced, custom), Is.EqualTo(shown));
        }

        // 소리·마이크 탭 '말 시작·끝 감지 파일' 카드(캐릭터 앱 C4b, 스펙 §3-4) — 파일이 없으면 늘(받기 줄), 있으면 고급 보기에서만('있음' 줄)
        [TestCase(false, false, true)]
        [TestCase(false, true, true)]
        [TestCase(true, false, false)]
        [TestCase(true, true, true)]
        public void VoiceDetectionCardVisible_AlwaysWhenMissing_OnlyAdvancedWhenPresent(bool fileExists, bool advanced, bool shown)
        {
            Assert.That(SettingsViewRules.VoiceDetectionCardVisible(fileExists, advanced), Is.EqualTo(shown));
        }

        // 그 카드의 받기 진행 칸(캐릭터 앱 C9 — C4b 검토 후속 M1) — 받는 중이면 건드리지 않고(null), 파일이 있으면 보이고, 없으면 실패·취소 글이 남아 있을 때만
        [Test]
        public void VoiceDetectionStatusVisible_KeepsTheFailureLineWhenThePageReopens()
        {
            Assert.That(SettingsViewRules.VoiceDetectionStatusVisible(fileExists: false, downloading: true, hasResultLine: true), Is.Null, "받는 중 — 진행 칸은 받기가 맡는다");
            Assert.That(SettingsViewRules.VoiceDetectionStatusVisible(fileExists: false, downloading: false, hasResultLine: true), Is.True, "실패·취소 글이 남는다(전에는 사라졌다)");
            Assert.That(SettingsViewRules.VoiceDetectionStatusVisible(fileExists: false, downloading: false, hasResultLine: false), Is.False, "처음에는 [받기]를 누르기 전까지 숨김");
            Assert.That(SettingsViewRules.VoiceDetectionStatusVisible(fileExists: true, downloading: false, hasResultLine: false), Is.True, "파일이 있으면(옛 규칙 그대로)");
        }
    }
}
