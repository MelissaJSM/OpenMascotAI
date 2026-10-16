// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Intro/ServerCauseTests.cs
// 서버에 붙지 못한 원인 판정과 문구(Intro/Model/ServerCause, 스펙 2026-10-16 character-app-ui §8-2 — 11칸)·관리 패널 화면 이름(PanelScreens) — /health 결과 ×
// 주소 종류(이 컴퓨터·다른 PC) × 관리 패널 찾기 결과 → 원인, 원인별 버튼·설명서 링크, 제목·본문(해요체, 주소·관리 패널 화면 이름), 상태 줄의 짧은 한 줄.
// EN: Cause decision matrix (health x local/remote x panel finding), per-cause button and manual link, and the shared copy.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace OpenMascotAI.Intro.Tests
{
    public class ServerCauseTests
    {
        // ── 판정 ──
        [TestCase(ServerHealthStatus.Ready, ServerCause.None)]
        [TestCase(ServerHealthStatus.WarmingUp, ServerCause.Starting)]
        [TestCase(ServerHealthStatus.AccessDenied, ServerCause.AccessRejected)]
        [TestCase(ServerHealthStatus.RateLimited, ServerCause.AccessThrottled)]
        [TestCase(ServerHealthStatus.OtherResponse, ServerCause.OtherProgram)]
        [TestCase(ServerHealthStatus.BadAddress, ServerCause.AddressInvalid)]
        [TestCase(ServerHealthStatus.NameNotResolved, ServerCause.AddressNotFound)]
        public void Answers_DecideTheCause_WhereverTheServerIs(ServerHealthStatus health, ServerCause expected)
        {
            Assert.That(ServerCauseModel.Decide(true, health, PanelFinding.Stopped), Is.EqualTo(expected), "이 컴퓨터");
            Assert.That(ServerCauseModel.Decide(false, health, PanelFinding.NotSearched), Is.EqualTo(expected), "다른 PC");
        }

        [TestCase(ServerHealthStatus.Refused, ServerCause.RemoteRefused)]
        [TestCase(ServerHealthStatus.TimedOut, ServerCause.RemoteUnreachable)]
        [TestCase(ServerHealthStatus.Failed, ServerCause.RemoteUnreachable)]
        public void RemoteServer_NoAnswer_IsRefusedOrUnreachable(ServerHealthStatus health, ServerCause expected)
        {
            Assert.That(ServerCauseModel.Decide(false, health, PanelFinding.NotSearched), Is.EqualTo(expected));
            Assert.That(ServerCauseModel.Decide(false, health, PanelFinding.Ready), Is.EqualTo(expected), "다른 PC면 이 컴퓨터의 관리 패널을 보지 않는다");
        }

        [TestCase(PanelFinding.NotFound, ServerCause.LocalOff)]
        [TestCase(PanelFinding.NotSearched, ServerCause.LocalUnchecked)]   // 찾지 않았으면 꺼짐이라 단정하지 않는다(C3 검토 후속 M2)
        [TestCase(PanelFinding.Stopped, ServerCause.LocalStopped)]
        [TestCase(PanelFinding.Unknown, ServerCause.LocalPanelUnknown)]
        [TestCase(PanelFinding.Starting, ServerCause.Starting)]
        [TestCase(PanelFinding.Failed, ServerCause.LocalFailed)]
        [TestCase(PanelFinding.Ready, ServerCause.LocalReadyUnreachable)]
        public void LocalServer_NoAnswer_FollowsThePanel(PanelFinding panel, ServerCause expected)
        {
            foreach (var health in new[] { ServerHealthStatus.Refused, ServerHealthStatus.TimedOut, ServerHealthStatus.Failed })
                Assert.That(ServerCauseModel.Decide(true, health, panel), Is.EqualTo(expected), health.ToString());
        }

        // ── 원인별 버튼·링크(스펙 §8-2 맨 오른쪽 칸) ──
        [TestCase(ServerCause.LocalOff, CauseAction.ChangeAddress, CauseAction.ChangeAddress)]
        [TestCase(ServerCause.LocalStopped, CauseAction.OpenPanel, CauseAction.None)]
        [TestCase(ServerCause.LocalPanelUnknown, CauseAction.OpenPanel, CauseAction.None)]
        [TestCase(ServerCause.Starting, CauseAction.OpenPanel, CauseAction.None)]
        [TestCase(ServerCause.LocalFailed, CauseAction.OpenPanel, CauseAction.None)]
        [TestCase(ServerCause.NotReadyTooLong, CauseAction.OpenPanel, CauseAction.None)]
        [TestCase(ServerCause.LocalReadyUnreachable, CauseAction.ChangeAddress, CauseAction.ChangeAddress)]
        [TestCase(ServerCause.RemoteRefused, CauseAction.ChangeAddress, CauseAction.ChangeAddress)]
        [TestCase(ServerCause.RemoteUnreachable, CauseAction.ChangeAddress, CauseAction.ChangeAddress)]
        [TestCase(ServerCause.AddressNotFound, CauseAction.ChangeAddress, CauseAction.ChangeAddress)]
        [TestCase(ServerCause.AddressInvalid, CauseAction.ChangeAddress, CauseAction.ChangeAddress)]
        [TestCase(ServerCause.AccessRejected, CauseAction.EnterAccessCode, CauseAction.EnterAccessCode)]
        [TestCase(ServerCause.AccessThrottled, CauseAction.EnterAccessCode, CauseAction.EnterAccessCode)]
        [TestCase(ServerCause.OtherProgram, CauseAction.ChangeAddress, CauseAction.ChangeAddress)]
        [TestCase(ServerCause.LocalUnchecked, CauseAction.OpenPanel, CauseAction.None)]
        [TestCase(ServerCause.None, CauseAction.None, CauseAction.None)]
        public void Action_OpenPanelOnlyOnThisComputer(ServerCause cause, CauseAction local, CauseAction remote)
        {
            Assert.That(ServerCauseModel.ActionOf(cause, true), Is.EqualTo(local));
            Assert.That(ServerCauseModel.ActionOf(cause, false), Is.EqualTo(remote));
        }

        [Test]
        public void Links_InstallForOff_FirewallForUnreachable()
        {
            foreach (ServerCause c in Enum.GetValues(typeof(ServerCause)))
            {
                var want = c == ServerCause.LocalOff || c == ServerCause.LocalUnchecked ? CauseLink.InstallServer
                         : c == ServerCause.RemoteUnreachable ? CauseLink.Firewall : CauseLink.None;
                Assert.That(ServerCauseModel.LinkOf(c), Is.EqualTo(want), c.ToString());
            }
            Assert.That(ServerCauseModel.LinkPage(CauseLink.InstallServer), Is.EqualTo("getting-started/install-server"));
            Assert.That(ServerCauseModel.LinkPage(CauseLink.Firewall), Is.EqualTo("firewall"));
            Assert.That(ServerCauseModel.LinkPage(CauseLink.None), Is.Empty);
            Assert.That(ServerCauseModel.IsWaiting(ServerCause.Starting), Is.True);
            Assert.That(ServerCauseModel.IsWaiting(ServerCause.NotReadyTooLong), Is.False, "180초를 넘긴 뒤는 실패 화면");
        }

        // ── 문구 ──
        static readonly Regex Hamnida = new Regex("(니다|니까)([.?!…]|$)");

        [Test]
        public void EveryCause_HasATitleAndABody_InTheHaeyoStyle()
        {
            foreach (ServerCause c in Enum.GetValues(typeof(ServerCause)))
            {
                var title = ServerCauseModel.Title(c, "192.0.2.10", 5);
                var body = ServerCauseModel.Body(c);
                if (c == ServerCause.None)
                {
                    Assert.That(title + body, Is.Empty);
                    continue;
                }
                Assert.That(title, Is.Not.Empty, c.ToString());
                Assert.That(body, Is.Not.Empty, c.ToString());
                Assert.That(Hamnida.IsMatch(title) || Hamnida.IsMatch(body), Is.False, c + " — 해요체");
                Assert.That(body, Does.Not.Contain("토큰").And.Not.Contain("서버 탭"), c + " — 새 이름(접속 코드·'서버 연결' 탭)");
            }
        }

        [Test]
        public void Titles_NameTheAddress_ForRemoteAndAddressCauses()
        {
            Assert.That(ServerCauseModel.Title(ServerCause.RemoteRefused, " 192.0.2.10 "), Is.EqualTo("서버 PC(192.0.2.10)가 연결을 받지 않아요"));
            Assert.That(ServerCauseModel.Title(ServerCause.RemoteUnreachable, "192.0.2.10"), Is.EqualTo("서버 PC(192.0.2.10)에 닿지 못했어요"));
            Assert.That(ServerCauseModel.Title(ServerCause.AddressNotFound, "no-such-host.invalid"), Is.EqualTo("'no-such-host.invalid'라는 주소를 찾지 못했어요"));
            Assert.That(ServerCauseModel.Title(ServerCause.AddressInvalid, "bad host"), Is.EqualTo("서버 주소의 형식이 맞지 않아요"));
            Assert.That(ServerCauseModel.Title(ServerCause.LocalOff, ""), Is.EqualTo("서버가 꺼져 있어요"));
            Assert.That(ServerCauseModel.Title(ServerCause.NotReadyTooLong, ""), Is.EqualTo("서버가 3분 넘게 준비 중이에요"));
        }

        [Test]
        public void Starting_CountsSeconds_OnlyOnTheStartScreen()
        {
            Assert.That(ServerCauseModel.Title(ServerCause.Starting, "", 12), Is.EqualTo("서버를 켜는 중이에요… 12초"));
            Assert.That(ServerCauseModel.ShortLine(ServerCause.Starting, ""), Is.EqualTo("서버를 켜는 중이에요"), "상태 줄·상태등에는 초를 붙이지 않는다");
            Assert.That(IntroFlowModel.WarmingUpText(12), Is.EqualTo(ServerCauseModel.Title(ServerCause.Starting, "", 12)), "준비 대기 화면과 같은 말");
        }

        [Test]
        public void Bodies_PointAtThePanelScreensAndTheDefaultPort()
        {
            Assert.That(ServerCauseModel.Body(ServerCause.LocalOff), Does.Contain("홈에서 [시작]을 눌러 주세요"));
            Assert.That(ServerCauseModel.Body(ServerCause.LocalStopped), Is.EqualTo("관리 패널은 켜져 있어요. 관리 패널 홈에서 [시작]을 눌러 주세요."));
            Assert.That(ServerCauseModel.Body(ServerCause.LocalPanelUnknown), Is.EqualTo("관리 패널은 켜져 있어요. 관리 패널 홈에서 서버 상태를 확인해 주세요."));
            Assert.That(ServerCauseModel.Body(ServerCause.LocalFailed), Is.EqualTo("관리 패널 홈의 '문제가 생겼습니다' 카드에서 원인과 해결 방법을 확인해 주세요."),
                "관리 패널 홈의 카드 머리글 그대로(C3 검토 후속 M8)");
            Assert.That(ServerCauseModel.Body(ServerCause.LocalReadyUnreachable), Does.Contain("서버 주소와 포트 번호").And.Contain("'기기 연결'").And.Contain("(기본 포트 3545)"));
            Assert.That(ServerCauseModel.Body(ServerCause.RemoteRefused), Does.Contain("'기기 연결'에서 '다른 기기에서 접속 허용'을 켰는지").And.Contain("(기본 3545)"));
            Assert.That(ServerCauseModel.Body(ServerCause.RemoteUnreachable), Does.Contain("Windows 방화벽"));
            Assert.That(ServerCauseModel.Body(ServerCause.AccessRejected), Does.Contain("접속 코드").And.Contain("'기기 연결'"));
            Assert.That(ServerCauseModel.Body(ServerCause.AddressNotFound), Is.EqualTo("서버 PC 관리 패널의 '기기 연결'에 나오는 주소를 넣어 주세요."));
            Assert.That(ServerCauseModel.Body(ServerCause.AddressInvalid), Does.Contain("서버 주소 칸을 비워 두고").And.Contain("'기기 연결'"),
                "형식 오류·'아무 주소'(0.0.0.0)는 할 일을 쉽게(C3 검토 후속 M8)");
        }

        [Test]
        public void StatusLine_SaysDisconnectedWithTheCause()
        {
            Assert.That(ServerCauseModel.DisconnectedLine(ServerCause.None, ""), Is.EqualTo("연결 끊김"));
            Assert.That(ServerCauseModel.DisconnectedLine(ServerCause.LocalOff, ""), Is.EqualTo("연결 끊김 — 서버가 꺼져 있어요"));
            Assert.That(ServerCauseModel.DisconnectedLine(ServerCause.RemoteUnreachable, "192.0.2.10"), Is.EqualTo("연결 끊김 — 서버 PC(192.0.2.10)에 닿지 못했어요"));
            Assert.That(ServerCauseModel.ShortLine(ServerCause.None, ""), Is.Empty);
            Assert.That(ServerCauseModel.DisconnectedLine(ServerCause.LocalUnchecked, ""), Is.EqualTo("연결 끊김 — 관리 패널에서 서버가 켜져 있는지 확인해 주세요"));
        }

        // ── C3 검토 후속(캐릭터 앱 C4a Task 0) ──
        [Test]
        public void LocalServer_NotLookedUp_IsNeutral_AndSaysTheNextStep()
        {
            // 메인 화면은 서버 연결 탭이 보일 때만 관리 패널을 찾는다 — 찾지 않았으면 "서버가 꺼져 있어요"라고 단정하지 않는다(M2)
            Assert.That(ServerCauseModel.Decide(true, ServerHealthStatus.Refused, PanelFinding.NotSearched), Is.EqualTo(ServerCause.LocalUnchecked));
            Assert.That(ServerCauseModel.Title(ServerCause.LocalUnchecked, ""), Is.EqualTo("서버에 연결하지 못했어요"));
            Assert.That(ServerCauseModel.ShortLine(ServerCause.LocalUnchecked, ""), Is.EqualTo("관리 패널에서 서버가 켜져 있는지 확인해 주세요"));
            Assert.That(ServerCauseModel.ShortLine(ServerCause.LocalUnchecked, ""), Does.Not.Contain("꺼져 있어요"));
        }

        [Test]
        public void ReadyButUnreachable_IsTheOnlyCauseToRecheck()
        {
            // 관리 패널을 찾는 사이 서버가 막 준비됐을 수 있다 — L5 나만 /health를 한 번 더 본다(M1)
            foreach (ServerCause c in Enum.GetValues(typeof(ServerCause)))
                Assert.That(ServerCauseModel.ShouldRecheckHealth(c), Is.EqualTo(c == ServerCause.LocalReadyUnreachable), c.ToString());
        }

        [Test]
        public void NotReadyTooLong_NamesTheServerPc_WhenRemote()
        {
            Assert.That(ServerCauseModel.Body(ServerCause.NotReadyTooLong), Is.EqualTo("관리 패널에서 진행 상황을 확인해 주세요."));
            Assert.That(ServerCauseModel.Body(ServerCause.NotReadyTooLong, false, " 192.0.2.10 "), Is.EqualTo("서버 PC(192.0.2.10)의 관리 패널에서 진행 상황을 확인해 주세요."));
            Assert.That(ServerCauseModel.Body(ServerCause.LocalOff, false, "192.0.2.10"), Is.EqualTo(ServerCauseModel.Body(ServerCause.LocalOff)), "다른 원인은 주소와 상관없다");
        }

        [Test]
        public void Detail_IsSafe_OnAnEmptyProbe()
        {
            // 확인 전의 0값 결과(M6) — 주소·원문은 빈 글이고 '▸ 자세히'는 결과 한 줄
            Assert.That(default(HealthProbe).Url, Is.Empty);
            Assert.That(default(HealthProbe).Error, Is.Empty);
            Assert.That(ServerCauseModel.Detail(default(HealthProbe), PanelFinding.NotSearched, null), Is.EqualTo("결과: Failed"));
        }

        [Test]
        public void Labels_AndNotes()
        {
            Assert.That(ServerCauseModel.ActionLabel(CauseAction.ChangeAddress), Is.EqualTo("서버 주소 바꾸기"));
            Assert.That(ServerCauseModel.ActionLabel(CauseAction.OpenPanel), Is.EqualTo("관리 패널 열기"));
            Assert.That(ServerCauseModel.ActionLabel(CauseAction.EnterAccessCode), Is.EqualTo("접속 코드 넣기"));
            Assert.That(ServerCauseModel.ActionLabel(CauseAction.None), Is.Empty);
            Assert.That(ServerCauseModel.LinkLabel(CauseLink.InstallServer), Is.EqualTo("켜는 방법 보기 ↗"));
            Assert.That(ServerCauseModel.LinkLabel(CauseLink.Firewall), Is.EqualTo("방화벽 여는 방법 ↗"));
            Assert.That(ServerCauseModel.LinkLabel(CauseLink.None), Is.Empty);
            Assert.That(ServerCauseModel.Footnote, Is.EqualTo("서버 없이 시작해도 돼요. 서버가 켜지면 저절로 연결돼요."));
            Assert.That(ServerCauseModel.PanelNotRunning, Is.EqualTo("관리 패널이 꺼져 있어요. 서버를 켜는 방법은 설명서를 봐 주세요."));
            Assert.That(ServerCauseModel.RemotePanelHint(" 192.0.2.10 "), Is.EqualTo("서버 PC(192.0.2.10)의 관리 패널에서 바꿀 수 있어요."));
            Assert.That(ServerCauseModel.LocalPanelHint, Is.Not.Empty);
        }

        [Test]
        public void CharacterTabHint_SaysWhereTheCharacterIsSet()
        {
            // 스펙 §3-1(캐릭터 앱 C4a) — 이 컴퓨터면 글 + [관리 패널 열기], 다른 PC면 버튼 없이 그 PC의 관리 패널을 말한다
            Assert.That(ServerCauseModel.CharacterTabHint, Is.EqualTo("이름·성격·목소리는 서버에서 정해요."));
            Assert.That(ServerCauseModel.CharacterTabRemoteHint(" 192.0.2.10 "),
                Is.EqualTo("이름·성격·목소리는 서버에서 정해요. 서버 PC(192.0.2.10)의 관리 패널에서 바꿀 수 있어요."));
        }

        [Test]
        public void Detail_CarriesTheRawFacts_ForTheDetailsFold()
        {
            var probe = new HealthProbe(ServerHealthStatus.Refused, "http://localhost:47545/health", 0, "Cannot connect to destination host");
            var d = ServerCauseModel.Detail(probe, PanelFinding.NotFound, null);
            Assert.That(d, Does.Contain("http://localhost:47545/health").And.Contain("Refused").And.Contain("Cannot connect to destination host").And.Contain("찾지 못함"));
            var answered = ServerCauseModel.Detail(new HealthProbe(ServerHealthStatus.OtherResponse, "http://192.0.2.10:3545/health", 404, "HTTP/1.1 404 Not Found"),
                                                   PanelFinding.NotSearched, null);
            Assert.That(answered, Does.Contain("응답 코드 404"));
            Assert.That(answered, Does.Not.Contain("관리 패널"), "찾지 않았으면 패널 줄이 없다");
            var found = ServerCauseModel.Detail(probe, PanelFinding.Stopped, "http://127.0.0.1:3990");
            Assert.That(found, Does.Contain("http://127.0.0.1:3990").And.Contain("Stopped"));
        }

        [Test]
        public void StatusLines_ForTheServerConnectionTab()
        {
            // 스펙 §3-5 상태 줄 — 확인 중… / 연결됨 / 다시 시작하는 중… / 서버를 다시 시작하지 못했어요 ▸ 자세히(응답 코드)
            Assert.That(ServerCauseModel.CheckingLine, Is.EqualTo("확인 중…"));
            Assert.That(ServerCauseModel.ConnectedLine, Is.EqualTo("연결됨"));
            Assert.That(ServerCauseModel.RestartingLine, Is.EqualTo("다시 시작하는 중…"));
            Assert.That(ServerCauseModel.RestartFailedLine, Is.EqualTo("서버를 다시 시작하지 못했어요"));
            Assert.That(ServerCauseModel.RestartDetail(500, "HTTP/1.1 500 Internal Server Error"),
                Is.EqualTo("결과: 응답 코드 500\n원문: HTTP/1.1 500 Internal Server Error"));
            Assert.That(ServerCauseModel.RestartDetail(0, "Request timeout"), Is.EqualTo("원문: Request timeout"));
            Assert.That(ServerCauseModel.RestartDetail(0, null), Is.Empty);
        }

        [Test]
        public void PanelScreens_AreTheControlPanelNames()
        {
            Assert.That(PanelScreens.Home, Is.EqualTo("홈"));
            Assert.That(PanelScreens.Start, Is.EqualTo("시작"));
            Assert.That(PanelScreens.Devices, Is.EqualTo("기기 연결"));
            Assert.That(PanelScreens.AllowRemote, Is.EqualTo("다른 기기에서 접속 허용"));
            Assert.That(PanelScreens.Downloads, Is.EqualTo("다운로드"));
            Assert.That(PanelScreens.Updates, Is.EqualTo("업데이트"));
            Assert.That(PanelScreens.ProblemCard, Is.EqualTo("문제가 생겼습니다"), "관리 패널 홈 '문제' 카드의 머리글 그대로(C3 검토 후속 M8)");
            Assert.That(PanelScreens.ChatModel + PanelScreens.PerformanceMemory + PanelScreens.VoiceListening + PanelScreens.Data + PanelScreens.SpeakerModel,
                Is.EqualTo("대화 모델성능·메모리목소리·듣기데이터내 목소리 인식 모델"));
        }
    }
}
