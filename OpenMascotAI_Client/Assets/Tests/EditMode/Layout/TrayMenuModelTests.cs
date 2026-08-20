using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ProjectLucia.Layout;

namespace ProjectLucia.Layout.Tests
{
    public class TrayMenuModelTests
    {
        static TrayMenuActions DummyActions()
        {
            return new TrayMenuActions
            {
                OpenSettings = () => { }, OpenLogs = () => { },
                ToggleMic = () => { }, ToggleRealTalk = () => { }, ToggleThink = () => { },
                ToggleDockLeft = () => { },
                OpenLock = () => { },
                OpenGuide = () => { }, OpenAbout = () => { }, OpenPassword = () => { },
                ResetSettings = () => { },
                Restart = () => { }, Quit = () => { },
                MicOn = () => true, RealTalkOn = () => false, ThinkOn = () => false,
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
                "설정", "로그", "---",
                "마이크", "리얼톡", "생각 모드", "상태등 왼쪽에 표시", "---",
                "잠금", "가이드", "About me", "비밀번호 관리", "설정 초기화", "---",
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
    }
}
