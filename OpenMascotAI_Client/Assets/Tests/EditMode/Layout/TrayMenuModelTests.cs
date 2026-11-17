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
                CaptureScreen = () => { },
                ToggleSnooze = _ => { }, SnoozeRemaining = _ => 0,
                ToggleMic = () => { }, ToggleRealTalk = () => { }, ToggleThink = () => { },
                ToggleJarvis = () => { },
                ToggleDockLeft = () => { },
                OpenLock = () => { },
                OpenGuide = () => { }, OpenAbout = () => { },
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
                // 2026-10-08 묶음 재구성: 창 열기 → 대화 → 듣기·말하기+먼저 말 걸기 → AI 모드 → 캐릭터·화면 → 관리 → 앱 다시 시작·종료
                // 이름은 스펙 2026-10-16 character-app-ui §6(캐릭터 앱 C7 — 도움말·정보는 C4d): 잠금·비밀번호는 한 항목(합친 잠금 탭)
                "설정", "대화 기록", "도움말", "---",
                "새 대화 시작", "화면 캡처", "---",
                "마이크", "목소리 끄기", "리얼톡", "먼저 말 걸기 30분 쉬기", "먼저 말 걸기 1시간 쉬기", "---",
                "생각 모드", "자비스 모드", "---",
                "캐릭터 보이기", "가운데로 불러오기", "위치·크기 초기화", "상태등 왼쪽에 표시", "---",
                "잠금·비밀번호", "업데이트", "정보", "설정 초기화…", "---",
                "앱 다시 시작", "종료",
            }));
        }

        [Test]
        public void ResetSettings_IsLastBeforeRestartGroup()
        {
            // 되돌릴 수 없는 동작 — 자주 누르는 항목 옆을 피해 관리 묶음 맨 아래(바로 뒤가 구분선). 말줄임표는 '창이 열린다'(스펙 §6)
            var items = TrayMenuModel.Build(DummyActions());
            int reset = items.FindIndex(i => i.Label == "설정 초기화…");
            Assert.That(items[reset + 1].Kind, Is.EqualTo(TrayItemKind.Separator));
            Assert.That(items[reset + 2].Label, Is.EqualTo("앱 다시 시작"));
        }

        [Test]
        public void Build_HasTwentyTwoItemsInSevenGroups()
        {
            // 스펙 §6 — 7묶음 순서는 그대로, 잠금 + 비밀번호 관리를 한 항목으로(23 → 22항목, 구분선 6)
            var items = TrayMenuModel.Build(DummyActions());
            Assert.That(items.Count(i => i.Kind != TrayItemKind.Separator), Is.EqualTo(22));
            Assert.That(items.Count(i => i.Kind == TrayItemKind.Separator), Is.EqualTo(6));
            var labels = items.Where(i => i.Kind != TrayItemKind.Separator).Select(i => i.Label).ToArray();
            foreach (var old in new[] { "로그", "조용한 모드", "30분 조용히", "1시간 조용히", "마스코트 표시", "잠금", "비밀번호 관리", "설정 초기화", "재시작" })
                Assert.That(labels, Has.No.Member(old), "옛 이름: " + old);
        }

        [Test]
        public void LockAndPassword_IsOneItem_OpeningTheMergedLockTab()
        {
            // 옛 '잠금'·'비밀번호 관리'가 같은 잠금 탭을 열었다 — 탭만 여는 항목은 탭 이름 그대로(스펙 §6)
            bool opened = false;
            var a = DummyActions();
            a.OpenLock = () => opened = true;
            a.Locked = () => true;
            var items = TrayMenuModel.Build(a);
            var item = items.Single(i => i.Label == "잠금·비밀번호");
            Assert.That(items[items.IndexOf(item) - 1].Kind, Is.EqualTo(TrayItemKind.Separator), "관리 묶음의 첫 항목");
            Assert.That(item.Kind, Is.EqualTo(TrayItemKind.Action));
            Assert.That(item.IsEnabled(), Is.False, "잠금 중에는 막는다(탭을 여는 동작)");
            item.Execute();
            Assert.That(opened, Is.True);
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
            // '캐릭터 보이기'(옛 '마스코트 표시')는 잠금 중에도 살아 있다 — 창이 숨겨진 채 잠기면 트레이가 유일한 복구 경로이고,
            // 창을 되살려도 보이는 건 잠금 패널이라 우회가 아니다(C10).
            var a = DummyActions();
            a.Locked = () => true;
            var enabled = NonSeparators(TrayMenuModel.Build(a))
                .Where(i => i.IsEnabled == null || i.IsEnabled())
                .Select(i => i.Label).ToArray();
            Assert.That(enabled, Is.EquivalentTo(new[] { "캐릭터 보이기", "앱 다시 시작", "종료" }));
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
            // 위치를 settings.json에 기록하는 동작 — 잠금 중에는 막는다(캐릭터 보이기와 다르다).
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

        // ── 캐릭터 보이기 토글(C10 — 옛 이름 '마스코트 표시') ─────────────────────

        [Test]
        public void MascotToggle_IsCheckedToggle_ReflectingVisibility()
        {
            bool visible = true;
            int toggled = 0;
            var a = DummyActions();
            a.MascotVisible = () => visible;
            a.ToggleMascot = () => { toggled++; visible = !visible; };
            var item = TrayMenuModel.Build(a).First(i => i.Label == "캐릭터 보이기");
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
            var item = TrayMenuModel.Build(a).First(i => i.Label == "캐릭터 보이기");
            Assert.That(item.IsEnabled == null || item.IsEnabled(), Is.True);
        }

        [Test]
        public void Build_Throws_WhenMascotVisibilitySourceMissing()
        {
            var a = DummyActions();
            a.MascotVisible = null;
            var ex = Assert.Throws<System.InvalidOperationException>(() => TrayMenuModel.Build(a));
            Assert.That(ex.Message, Does.Contain("캐릭터 보이기"));
        }

        // ── 위치·크기 초기화(C12) ───────────────────────────────────────────────
        // 대화 기록 창 우클릭에만 있던 항목을 트레이(=캐릭터 우클릭 메뉴와 같은 구성)에도 둔다.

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
        // 트레이와 캐릭터 우클릭 메뉴(같은 표)에서 확인 없이 새 세션을 연다(이전 대화는 대화 기록 창 왼쪽 목록에 남는다 — 캐릭터 앱 C6). 잠금 중에는 막는다(위치·크기 초기화와 같은 규칙).

        [Test]
        public void NewConversation_IsLockGatedAction_OpeningTheConversationGroup()
        {
            bool called = false;
            var a = DummyActions();
            a.StartNewConversation = () => called = true;
            a.Locked = () => true;
            var items = TrayMenuModel.Build(a);
            int at = items.FindIndex(i => i.Label == "새 대화 시작");
            var item = items[at];
            Assert.That(items[at - 1].Kind, Is.EqualTo(TrayItemKind.Separator), "대화 묶음의 첫 항목");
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

        // ── 목소리 끄기(F10 — 옛 이름 '조용한 모드') ──────────────────────────────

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
            Assert.That(item.Label, Is.EqualTo("목소리 끄기"), "하는 일 그대로의 이름(스펙 §6 — 옛 '조용한 모드'는 '30분 조용히'와 같은 말로 다른 일을 했다)");
            Assert.That(item.Kind, Is.EqualTo(TrayItemKind.Toggle));
            Assert.That(item.IsChecked(), Is.False);
            item.Execute();
            Assert.That(item.IsChecked(), Is.True, "체크는 그릴 때마다 현재 상태를 묻는다");

            a.Locked = () => true;
            var locked = TrayMenuModel.Build(a).First(i => i.Label == "목소리 끄기");
            Assert.That(locked.IsEnabled(), Is.False, "설정 파일에 기록하므로 잠금 중에는 막는다");
        }

        [Test]
        public void Build_Throws_WhenQuietStateSourceMissing()
        {
            var a = DummyActions();
            a.QuietOn = null;
            var ex = Assert.Throws<System.InvalidOperationException>(() => TrayMenuModel.Build(a));
            Assert.That(ex.Message, Does.Contain("목소리 끄기"));
        }

        // ── 화면 캡처(F8/C9) ─────────────────────────────────────────────────────
        // Pause 키가 없는 키보드의 진입점 — 전역 핫키 '화면 캡처'와 같은 경로. 잠긴 채 찍는 우회 통로가 되면 안 된다.

        [Test]
        public void CaptureScreen_IsLockGatedActionAfterNewConversation()
        {
            bool called = false;
            var a = DummyActions();
            a.CaptureScreen = () => called = true;
            a.Locked = () => true;
            var items = TrayMenuModel.Build(a);
            int newConv = items.FindIndex(i => i.Label == "새 대화 시작");
            var item = items[newConv + 1];
            Assert.That(item.Label, Is.EqualTo("화면 캡처"));
            Assert.That(item.Kind, Is.EqualTo(TrayItemKind.Action));
            Assert.That(item.IsEnabled(), Is.False, "잠금 중에는 막는다");
            item.Execute();
            Assert.That(called, Is.True);
        }

        [Test]
        public void Build_Throws_WhenCaptureScreenMissing()
        {
            var a = DummyActions();
            a.CaptureScreen = null;
            var ex = Assert.Throws<System.InvalidOperationException>(() => TrayMenuModel.Build(a));
            Assert.That(ex.Message, Does.Contain("화면 캡처"));
        }

        // ── 먼저 말 걸기 30분·1시간 쉬기(F13 — 옛 이름 '30분·1시간 조용히') ─────────────

        [Test]
        public void Snooze_IsCheckedToggle_WithRemainingMinutesInTheLabel()
        {
            int remaining30 = 0, toggled = 0;
            var a = DummyActions();
            a.SnoozeRemaining = m => m == 30 ? remaining30 : 0;
            a.ToggleSnooze = m => toggled = m;
            a.Locked = () => false;
            var items = TrayMenuModel.Build(a);
            int realTalk = items.FindIndex(i => i.Label == "리얼톡");
            var s30 = items[realTalk + 1];
            var s60 = items[realTalk + 2];
            Assert.That(s30.Label, Is.EqualTo("먼저 말 걸기 30분 쉬기"));
            Assert.That(s60.Label, Is.EqualTo("먼저 말 걸기 1시간 쉬기"));
            Assert.That(s30.Kind, Is.EqualTo(TrayItemKind.Toggle));
            Assert.That(s30.IsChecked(), Is.False);
            Assert.That(s30.DisplayLabel, Is.EqualTo("먼저 말 걸기 30분 쉬기"), "꺼져 있으면 남은 시간이 없다");

            remaining30 = 12;
            Assert.That(s30.IsChecked(), Is.True, "체크는 그릴 때마다 현재 상태를 묻는다");
            Assert.That(s30.DisplayLabel, Is.EqualTo("먼저 말 걸기 30분 쉬기 (12분 남음)"));
            Assert.That(s60.IsChecked(), Is.False, "다른 길이로 켠 상태는 체크하지 않는다");
            Assert.That(s60.DisplayLabel, Is.EqualTo("먼저 말 걸기 1시간 쉬기"));

            s60.Execute();
            Assert.That(toggled, Is.EqualTo(60));
            s30.Execute();
            Assert.That(toggled, Is.EqualTo(30));
        }

        [Test]
        public void Snooze_IsLockGated()
        {
            var a = DummyActions();
            a.Locked = () => true;
            var items = TrayMenuModel.Build(a);
            Assert.That(items.First(i => i.Label == "먼저 말 걸기 30분 쉬기").IsEnabled(), Is.False, "설정 파일에 기록하므로 잠금 중에는 막는다");
            Assert.That(items.First(i => i.Label == "먼저 말 걸기 1시간 쉬기").IsEnabled(), Is.False);
        }

        [Test]
        public void Build_Throws_WhenSnoozeWiringMissing()
        {
            var a = DummyActions();
            a.ToggleSnooze = null;
            var ex = Assert.Throws<System.InvalidOperationException>(() => TrayMenuModel.Build(a));
            Assert.That(ex.Message, Does.Contain("쉬기"));
            var b = DummyActions();
            b.SnoozeRemaining = null;
            ex = Assert.Throws<System.InvalidOperationException>(() => TrayMenuModel.Build(b));
            Assert.That(ex.Message, Does.Contain("쉬기"));
        }

        [Test]
        public void SnoozeLabel_Texts()
        {
            Assert.That(TrayMenuModel.SnoozeLabel(30, 0), Is.EqualTo("먼저 말 걸기 30분 쉬기"));
            Assert.That(TrayMenuModel.SnoozeLabel(60, 0), Is.EqualTo("먼저 말 걸기 1시간 쉬기"));
            Assert.That(TrayMenuModel.SnoozeLabel(60, 41), Is.EqualTo("먼저 말 걸기 1시간 쉬기 (41분 남음)"));
            CollectionAssert.AreEqual(new[] { 30, 60 }, TrayMenuModel.SnoozeOptions);
            StringAssert.Contains("30분", TrayMenuModel.SnoozeNotice(30, true));
            StringAssert.Contains("1시간", TrayMenuModel.SnoozeNotice(60, true));
            StringAssert.Contains("리얼톡", TrayMenuModel.SnoozeNotice(30, true), "무엇을 쉬는지 — 목소리를 끄는 '목소리 끄기'와 다르다");
            StringAssert.Contains("다시", TrayMenuModel.SnoozeNotice(60, false));
            foreach (var s in new[] { TrayMenuModel.SnoozeNotice(30, true), TrayMenuModel.SnoozeNotice(60, false) })
            {
                StringAssert.DoesNotContain("루시아", s);
                StringAssert.DoesNotContain("멜리사", s);
            }
        }

        [Test]
        public void ModeNotice_SaysWhatEachModeDoes_OnAndOff()
        {
            // 점검 2026-11-17 CU-01 — 모드를 켜도 그 모드가 무엇인지 화면 어디에도 나오지 않았다. 켤 때는 하는 일을, 끌 때는 꺼졌다는 것을 한 줄로.
            StringAssert.Contains("화면", TrayMenuModel.ModeNotice(TrayMode.RealTalk, true));
            StringAssert.Contains("생각", TrayMenuModel.ModeNotice(TrayMode.Think, true));
            StringAssert.Contains("컴퓨터", TrayMenuModel.ModeNotice(TrayMode.Jarvis, true));
            var all = new List<string>();
            foreach (TrayMode mode in System.Enum.GetValues(typeof(TrayMode)))
            {
                StringAssert.Contains("켰어요", TrayMenuModel.ModeNotice(mode, true), mode.ToString());
                StringAssert.Contains("껐어요", TrayMenuModel.ModeNotice(mode, false), mode.ToString());
                all.Add(TrayMenuModel.ModeNotice(mode, true));
                all.Add(TrayMenuModel.ModeNotice(mode, false));
            }
            Assert.That(all.Distinct().Count(), Is.EqualTo(all.Count), "모드·켬끔마다 다른 글");
            foreach (var s in all)
            {
                StringAssert.DoesNotContain("루시아", s);
                StringAssert.DoesNotContain("멜리사", s);
            }
        }

        [Test]
        public void ServerMode_CanTurnOnOnlyWhileConnected_ButAlwaysOff()
        {
            // 점검 2026-11-17 K-25 — 서버가 끊긴 동안 켠 리얼톡·생각 모드는 재접속 시도가 실패할 때마다 말없이 꺼졌다. 켜기는 연결된 동안만, 끄기는 늘.
            Assert.That(TrayMenuModel.CanToggleServerMode(nowOn: false, serverConnected: false), Is.False, "끊긴 동안에는 켜지 않는다");
            Assert.That(TrayMenuModel.CanToggleServerMode(nowOn: false, serverConnected: true), Is.True);
            Assert.That(TrayMenuModel.CanToggleServerMode(nowOn: true, serverConnected: false), Is.True, "끄는 것은 늘 된다");
            Assert.That(TrayMenuModel.CanToggleServerMode(nowOn: true, serverConnected: true), Is.True);
            StringAssert.Contains("서버", TrayMenuModel.NeedsServerNotice);
        }

        [Test]
        public void ContextMenu_UsesTheLiveLabel()
        {
            int remaining = 5;
            var a = DummyActions();
            a.SnoozeRemaining = m => m == 60 ? remaining : 0;
            var menu = ContextMenuModel.FromTray(TrayMenuModel.Build(a));
            Assert.That(menu.Any(i => i.Label == "먼저 말 걸기 1시간 쉬기 (5분 남음)" && i.Checked == true), Is.True, "캐릭터 우클릭 메뉴도 남은 시간을 보인다");
        }

        [Test]
        public void NativeLabel_DoublesAmpersands_ForEveryEnglishTrayLabel()
        {
            // Win32 메뉴는 '&'를 단축키 밑줄로 먹는다 — 영어 "Lock & password"가 "Lock  password"로 보였다(캐릭터 앱 C9 — C7·C8 검토 후속 I-3)
            Assert.That(TrayMenuModel.NativeLabel("Lock & password"), Is.EqualTo("Lock && password"));
            Assert.That(TrayMenuModel.NativeLabel("잠금·비밀번호"), Is.EqualTo("잠금·비밀번호"));
            Assert.That(TrayMenuModel.NativeLabel(null), Is.EqualTo(""));
            // 번역 표(Resources/Localization/en.json)를 그대로 읽어 영어 트레이 라벨 모두를 본다
            var table = System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath, "Resources", "Localization", "en.json"));
            try
            {
                Assert.That(OpenMascotAI.Localization.Loc.Init(OpenMascotAI.Localization.Loc.English, table), Is.True, "영어 번역 표(Resources/Localization/en.json)를 읽지 못했다");
                var labels = TrayMenuModel.Build(DummyActions()).Where(i => i.Kind != TrayItemKind.Separator).Select(i => i.Label).ToList();
                labels.AddRange(TrayMenuModel.SnoozeOptions.Select(m => TrayMenuModel.SnoozeLabel(m, 12)));
                Assert.That(labels.Any(l => l.Contains("&")), Is.True, "'&'가 든 영어 라벨(Lock & password)이 없다 — 이 테스트가 볼 것이 없다");
                foreach (var label in labels)
                {
                    var native = TrayMenuModel.NativeLabel(label);
                    Assert.That(native.Replace("&&", ""), Does.Not.Contain("&"), label);
                    Assert.That(native.Replace("&&", "&"), Is.EqualTo(label), label);
                }
            }
            finally
            {
                OpenMascotAI.Localization.Loc.ResetForTests();   // 다른 테스트는 한국어 원문을 본다
            }
        }
    }
}
