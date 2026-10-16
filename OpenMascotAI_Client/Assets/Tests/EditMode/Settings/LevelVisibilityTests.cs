// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/LevelVisibilityTests.cs
// 설정 줄의 단계 × 상황 보임 판정(Settings/LevelVisibility, 스펙 2026-10-16 character-app-ui §4-5 — C1 검토 후속 I2)의 순서 — 단계로 숨겼다 보이면 숨기기 전의
// 활성으로 돌아가고, 숨긴 동안 코드가 바꾼 상황은 기억했다 반영하며, 단계가 숨기지 않은 줄의 활성은 건드리지 않는다. 돌려준 값 = 줄에 적용할 SetActive(null = 그대로).
// 줄의 활성은 테스트가 그 값을 적용한 것처럼 따로 든다(Row — GUI의 SettingLevelTag와 같은 쓰임).
// EN: Order tests for LevelVisibility — hide/show restores the pre-hide state, context changes while hidden are remembered,
//     rows the level never hid are left alone. The returned value is the SetActive to apply (null = leave it).
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;

namespace OpenMascotAI.Settings.Tests
{
    public class LevelVisibilityTests
    {
        /// <summary>줄 하나 — 활성(Active)과 판정(V). 돌려받은 값을 그대로 적용한다(SettingLevelTag와 같다).</summary>
        sealed class Row
        {
            public bool Active;
            public LevelVisibility V;
            public Row(bool active) { Active = active; }
            public bool? View(bool levelVisible) { var r = V.ApplyView(levelVisible, Active); if (r.HasValue) Active = r.Value; return r; }
            public bool? Context(bool visible) { var r = V.SetContext(visible, Active); if (r.HasValue) Active = r.Value; return r; }
        }

        [Test]
        public void ZeroValue_IsNotHidden_AndContextVisible()
        {
            var v = default(LevelVisibility);
            Assert.That(v.HiddenByLevel, Is.False);
            Assert.That(v.ContextVisible, Is.True);
        }

        [Test]
        public void Showing_ARowTheLevelNeverHid_LeavesItAlone()
        {
            var shown = new Row(true);
            Assert.That(shown.View(true), Is.Null);
            var off = new Row(false);   // 원래 코드가 꺼 둔 줄(예: 대기 모션이 꺼져 무작위 칸이 없음)
            Assert.That(off.View(true), Is.Null, "단계가 보이라고 해도 원래 코드가 끈 줄을 켜지 않는다");
            Assert.That(off.Active, Is.False);
        }

        [Test]
        public void HideThenShow_RestoresTheRowAsItWas()
        {
            var on = new Row(true);
            Assert.That(on.View(false), Is.False, "켜져 있던 줄을 끈다");
            Assert.That(on.View(false), Is.Null, "이미 꺼졌다");
            Assert.That(on.View(true), Is.True, "숨기기 전처럼 켠다");
            Assert.That(on.V.HiddenByLevel, Is.False);

            var off = new Row(false);
            Assert.That(off.View(false), Is.Null, "꺼져 있던 줄은 할 일이 없다");
            Assert.That(off.View(true), Is.Null, "숨기기 전에 꺼져 있었으니 그대로 둔다");
            Assert.That(off.Active, Is.False);
        }

        [Test]
        public void ContextChange_WhileHidden_IsRememberedAndAppliedOnShow()
        {
            var r = new Row(true);
            r.View(false);
            Assert.That(r.Context(false), Is.Null, "단계가 숨긴 동안에는 기억만");
            Assert.That(r.Active, Is.False);
            Assert.That(r.View(true), Is.Null, "그사이 원래 코드가 껐으니 보여도 꺼진 채");
            Assert.That(r.Active, Is.False);

            var later = new Row(false);
            later.View(false);
            Assert.That(later.Context(true), Is.Null);
            Assert.That(later.View(true), Is.True, "그사이 원래 코드가 켰으니 보일 때 켠다(MSAA일 때 되살리는 다이나믹 해상도 같은 줄)");
        }

        [Test]
        public void ContextChange_WhenNotHidden_AppliesAtOnce()
        {
            var r = new Row(true);
            Assert.That(r.Context(false), Is.False);
            Assert.That(r.Context(false), Is.Null, "이미 꺼졌다");
            Assert.That(r.Context(true), Is.True);
            Assert.That(r.V.ContextVisible, Is.True);
        }

        [Test]
        public void HidingAgain_KeepsTheFirstRemembered_AndRehidesARowSomeoneTurnedOn()
        {
            var r = new Row(true);
            r.View(false);
            r.Active = true;                    // 표지를 모르는 코드가 SetActive(true)로 켰다
            Assert.That(r.View(false), Is.False, "다시 숨긴다");
            Assert.That(r.V.ContextVisible, Is.True, "처음 숨길 때 기억한 상황이 남는다");
            Assert.That(r.View(true), Is.True);
        }

        [Test]
        public void ShowWithoutHide_AfterContextOff_DoesNotTurnItBackOn()
        {
            var r = new Row(true);
            r.Context(false);
            Assert.That(r.View(true), Is.Null, "단계가 숨긴 적 없으면 원래 코드의 끔이 이긴다");
            Assert.That(r.Active, Is.False);
            Assert.That(r.View(false), Is.Null);
            Assert.That(r.View(true), Is.Null, "숨기기 전에도 꺼져 있었다");
        }

        [Test]
        public void ContextVisibleNow_IsTheRememberedContextWhileHidden_ElseTheRowItself()
        {
            // C2 검토 후속 M2 — "고급" 소제목이 뒤 줄의 상황을 본다
            var plain = new Row(false);   // 원래 코드가 꺼 둔 줄 — 단계가 숨긴 적 없다(0값의 ContextVisible은 true지만 줄은 꺼져 있다)
            Assert.That(plain.V.ContextVisibleNow(plain.Active), Is.False);
            var hidden = new Row(true);
            hidden.View(false);
            Assert.That(hidden.V.ContextVisibleNow(hidden.Active), Is.True, "단계가 숨겨도 상황으로는 보인다");
            hidden.Context(false);
            Assert.That(hidden.V.ContextVisibleNow(hidden.Active), Is.False, "숨긴 동안 원래 코드가 껐다");
        }
    }
}
