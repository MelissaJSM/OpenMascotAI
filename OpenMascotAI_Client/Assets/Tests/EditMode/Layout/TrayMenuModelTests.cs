using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    public class TrayMenuModelTests
    {
        static TrayMenuActions DummyActions()
        {
            return new TrayMenuActions
            {
                OpenSettings = () => { }, OpenLogs = () => { }, ToggleMascot = () => { }, CenterMascot = () => { },
                ResetPlacement = () => { },
                StartNewConversation = () => { },
                ToggleQuiet = () => { }, QuietOn = () => false,
                ToggleMic = () => { }, ToggleRealTalk = () => { }, ToggleThink = () => { },
                ToggleJarvis = () => { },
                ToggleDockLeft = () => { },
                OpenLock = () => { },
                OpenGuide = () => { }, OpenAbout = () => { }, OpenPassword = () => { },
                ResetSettings = () => { }, OpenUpdate = () => { },
                Restart = () => { }, Quit = () => { },
                MicOn = () => true, RealTalkOn = () => false, ThinkOn = () => false,
                MascotVisible = () => true,
                JarvisOn = () => false,
                DockLeft = () => false,
            };
        }

        [Test]
        public void Build_MatchesSpecOrderAndKinds()
        {
            var items = TrayMenuModel.Build(DummyActions());
            var labels = items.Select(i => i.Kind == TrayItemKind.Separator ? "---" : i.Label).ToArray();
            Assert.That(labels, Is.EqualTo(new[]
            {
                "설정", "로그", "새 대화 시작", "마스코트 표시", "가운데로 불러오기", "위치·크기 초기화", "---",
                "마이크", "조용한 모드", "리얼톡", "생각 모드", "자비스 모드", "상태등 왼쪽에 표시", "---",
                "잠금", "가이드", "About me", "비밀번호 관리", "설정 초기화", "업데이트", "---",
                "재시작", "종료",
            }));
        }

        [Test]
        public void CommandIds_AreUniqueAndPositive_ForNonSeparators()
        {
            var items = TrayMenuModel.Build(DummyActions()).Where(i => i.Kind != TrayItemKind.Separator).ToList();
            Assert.That(items.Select(i => i.CommandId).Distinct().Count(), Is.EqualTo(items.Count));
            Assert.That(items.All(i => i.CommandId > 0), Is.True);
        }

        [Test]
        public void ToggleItems_ReflectCheckDelegates()
        {
            var items = TrayMenuModel.Build(DummyActions());
            var mic = items.First(i => i.Label == "마이크");
            Assert.That(mic.Kind, Is.EqualTo(TrayItemKind.Toggle));
            Assert.That(mic.IsChecked(), Is.True);   // MicOn = () => true
            var rt = items.First(i => i.Label == "리얼톡");
            Assert.That(rt.IsChecked(), Is.False);
        }

        [Test]
        public void Build_Throws_WhenExecuteMissing()
        {
            // P1 리뷰 이월 — 배선 누락 항목은 Build(설치) 시점에 즉사해야 한다.
            var a = DummyActions();
            a.Quit = null;
            var ex = Assert.Throws<System.InvalidOperationException>(() => TrayMenuModel.Build(a));
            Assert.That(ex.Message, Does.Contain("종료"));
        }

        [Test]
        public void ExecuteDelegates_AreWired()
        {
            bool called = false;
            var a = DummyActions();
            a.Quit = () => called = true;
            var quit = TrayMenuModel.Build(a).First(i => i.Label == "종료");
            quit.Execute();
            Assert.That(called, Is.True);
        }

        // ── 잠금 중 항목 활성 여부 ─────────────────────────────────────────────
        // 잠금(LockPanel)이 떠 있는 동안 트레이/캐릭터 우클릭 메뉴가 우회 통로가 되면
        // 안 된다. 액션 델리게이트의 unlocked() 가드는 남기되(심층 방어), 메뉴 자체가
        // 회색으로 보여야 "눌렀는데 반응이 없다"는 혼란이 없다.

        static IEnumerable<TrayMenuItem> NonSeparators(IEnumerable<TrayMenuItem> items)
            => items.Where(i => i.Kind != TrayItemKind.Separator);

        [Test]
        public void WhenLocked_OnlyMascotToggleRestartAndQuitStayEnabled()
        {
            // '마스코트 표시'는 잠금 중에도 살아 있다 — 창이 숨겨진 채 잠기면 트레이가 유일한 복구 경로이고,
            // 창을 되살려도 보이는 건 잠금 패널이라 우회가 아니다(C10).
            var a = DummyActions();
            a.Locked = () => true;
            var enabled = NonSeparators(TrayMenuModel.Build(a))
                .Where(i => i.IsEnabled == null || i.IsEnabled())
                .Select(i => i.Label).ToArray();
            Assert.That(enabled, Is.EquivalentTo(new[] { "마스코트 표시", "재시작", "종료" }));
        }

        [Test]
        public void WhenUnlocked_AllItemsEnabled()
        {
            var a = DummyActions();
            a.Locked = () => false;
            Assert.That(NonSeparators(TrayMenuModel.Build(a))
                .All(i => i.IsEnabled == null || i.IsEnabled()), Is.True);
        }

        [Test]
        public void WhenLockedDelegateMissing_AllItemsEnabled()
        {
            // Locked 미배선(기존 호출부·테스트 더미) = 잠금 개념 없음 → 전부 활성.
            var items = TrayMenuModel.Build(DummyActions());
            Assert.That(NonSeparators(items).All(i => i.IsEnabled == null || i.IsEnabled()), Is.True);
        }

        [Test]
        public void IsEnabled_IsEvaluatedAtCallTime()
        {
            // 잠금은 메뉴 설치 후에 켜지고 꺼진다 — 설치 시점 값으로 굳으면 안 된다.
            bool locked = false;
            var a = DummyActions();
            a.Locked = () => locked;
            var settings = TrayMenuModel.Build(a).First(i => i.Label == "설정");

            Assert.That(settings.IsEnabled(), Is.True);
            locked = true;
            Assert.That(settings.IsEnabled(), Is.False);
        }

        [Test]
        public void CenterMascot_IsActionDisabledWhileLocked()
        {
            // 위치를 settings.json에 기록하는 동작 — 잠금 중에는 막는다(마스코트 표시와 다르다).
            var a = DummyActions();
            a.Locked = () => true;
            var center = TrayMenuModel.Build(a).First(i => i.Label == "가운데로 불러오기");
            Assert.That(center.Kind, Is.EqualTo(TrayItemKind.Action));
            Assert.That(center.IsEnabled(), Is.False);
        }

        [Test]
        public void Build_Throws_WhenCenterMascotMissing()
        {
            var a = DummyActions();
            a.CenterMascot = null;
            var ex = Assert.Throws<System.InvalidOperationException>(() => TrayMenuModel.Build(a));
            Assert.That(ex.Message, Does.Contain("가운데로 불러오기"));
        }

        // ── 마스코트 표시 토글(C10) ─────────────────────────────────────────────

        [Test]
        public void MascotToggle_IsCheckedToggle_ReflectingVisibility()
        {
            bool visible = true;
            int toggled = 0;
            var a = DummyActions();
            a.MascotVisible = () => visible;
            a.ToggleMascot = () => { toggled++; visible = !visible; };
            var item = TrayMenuModel.Build(a).First(i => i.Label == "마스코트 표시");
            Assert.That(item.Kind, Is.EqualTo(TrayItemKind.Toggle), "보이기만 하던 실행 항목이 아니라 숨김↔표시 토글");
            Assert.That(item.IsChecked(), Is.True);
            item.Execute();
            Assert.That(toggled, Is.EqualTo(1));
            Assert.That(item.IsChecked(), Is.False, "체크는 그릴 때마다 현재 상태를 묻는다");
        }

        [Test]
        public void MascotToggle_HasNoLockGate()
        {
            // 창이 숨으면 우클릭 메뉴에 닿을 수 없다 — 트레이 항목은 늘 활성이어야 한다.
            var a = DummyActions();
            a.Locked = () => true;
            var item = TrayMenuModel.Build(a).First(i => i.Label == "마스코트 표시");
            Assert.That(item.IsEnabled == null || item.IsEnabled(), Is.True);
        }

        [Test]
        public void Build_Throws_WhenMascotVisibilitySourceMissing()
        {
            var a = DummyActions();
            a.MascotVisible = null;
            var ex = Assert.Throws<System.InvalidOperationException>(() => TrayMenuModel.Build(a));
            Assert.That(ex.Message, Does.Contain("마스코트 표시"));
        }

        // ── 위치·크기 초기화(C12) ───────────────────────────────────────────────
        // 로그창 우클릭에만 있던 항목을 트레이(=캐릭터 우클릭 메뉴와 같은 구성)에도 둔다.

        [Test]
        public void ResetPlacement_FollowsCenterMascot_AndIsLockGated()
        {
            bool called = false;
            var a = DummyActions();
            a.ResetPlacement = () => called = true;
            a.Locked = () => true;
            var items = TrayMenuModel.Build(a);
            int center = items.FindIndex(i => i.Label == "가운데로 불러오기");
            var reset = items[center + 1];
            Assert.That(reset.Label, Is.EqualTo("위치·크기 초기화"));
            Assert.That(reset.Kind, Is.EqualTo(TrayItemKind.Action));
            Assert.That(reset.IsEnabled(), Is.False, "위치·배율을 설정 파일에 기록하므로 잠금 중에는 막는다");
            reset.Execute();
            Assert.That(called, Is.True);
        }

        [Test]
        public void Build_Throws_WhenResetPlacementMissing()
        {
            var a = DummyActions();
            a.ResetPlacement = null;
            var ex = Assert.Throws<System.InvalidOperationException>(() => TrayMenuModel.Build(a));
            Assert.That(ex.Message, Does.Contain("위치·크기 초기화"));
        }

        // ── 새 대화 시작(F3) ─────────────────────────────────────────────────────
        // 트레이와 캐릭터 우클릭 메뉴(같은 표)에서 확인 카드를 띄운다. 서버의 대화 경계를 옮기므로 잠금 중에는 막는다(위치·크기 초기화와 같은 규칙).

        [Test]
        public void NewConversation_IsLockGatedActionAfterLogs()
        {
            bool called = false;
            var a = DummyActions();
            a.StartNewConversation = () => called = true;
            a.Locked = () => true;
            var items = TrayMenuModel.Build(a);
            int logs = items.FindIndex(i => i.Label == "로그");
            var item = items[logs + 1];
            Assert.That(item.Label, Is.EqualTo("새 대화 시작"));
            Assert.That(item.Kind, Is.EqualTo(TrayItemKind.Action));
            Assert.That(item.IsEnabled(), Is.False, "잠금 중에는 막는다");
            item.Execute();
            Assert.That(called, Is.True);
        }

        [Test]
        public void Build_Throws_WhenNewConversationMissing()
        {
            var a = DummyActions();
            a.StartNewConversation = null;
            var ex = Assert.Throws<System.InvalidOperationException>(() => TrayMenuModel.Build(a));
            Assert.That(ex.Message, Does.Contain("새 대화 시작"));
        }

        // ── 조용한 모드(F10) ─────────────────────────────────────────────────────

        [Test]
        public void QuietMode_IsCheckedToggleAfterMic_AndLockGated()
        {
            bool quiet = false;
            var a = DummyActions();
            a.QuietOn = () => quiet;
            a.ToggleQuiet = () => quiet = !quiet;
            a.Locked = () => false;
            var items = TrayMenuModel.Build(a);
            int mic = items.FindIndex(i => i.Label == "마이크");
            var item = items[mic + 1];
            Assert.That(item.Label, Is.EqualTo("조용한 모드"), "서버 설명서(tts-filter-rag.md)에 적힌 이름 그대로");
            Assert.That(item.Kind, Is.EqualTo(TrayItemKind.Toggle));
            Assert.That(item.IsChecked(), Is.False);
            item.Execute();
            Assert.That(item.IsChecked(), Is.True, "체크는 그릴 때마다 현재 상태를 묻는다");

            a.Locked = () => true;
            var locked = TrayMenuModel.Build(a).First(i => i.Label == "조용한 모드");
            Assert.That(locked.IsEnabled(), Is.False, "설정 파일에 기록하므로 잠금 중에는 막는다");
        }

        [Test]
        public void Build_Throws_WhenQuietStateSourceMissing()
        {
            var a = DummyActions();
            a.QuietOn = null;
            var ex = Assert.Throws<System.InvalidOperationException>(() => TrayMenuModel.Build(a));
            Assert.That(ex.Message, Does.Contain("조용한 모드"));
        }
    }
}
