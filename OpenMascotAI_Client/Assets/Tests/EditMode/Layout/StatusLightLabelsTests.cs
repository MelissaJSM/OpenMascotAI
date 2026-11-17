using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>상태등 호버 라벨·트레이 툴팁 문구(C6) — 색만으로는 뜻을 알 수 없던 아이콘에 사람 말을 붙인다.</summary>
    public class StatusLightLabelsTests
    {
        [Test]
        public void Server_LabelsEveryLink()
        {
            Assert.AreEqual("서버: 연결됨", StatusLightLabels.Server(ServerLink.Connected));
            Assert.AreEqual("서버: 준비 중", StatusLightLabels.Server(ServerLink.Preparing));
            Assert.AreEqual("서버: 연결 중", StatusLightLabels.Server(ServerLink.Connecting));
            Assert.AreEqual("서버: 연결 끊김", StatusLightLabels.Server(ServerLink.Disconnected));
            Assert.AreEqual("서버: 접속 코드가 맞지 않아요", StatusLightLabels.Server(ServerLink.AccessDenied));
        }

        [Test]
        public void ServerDetail_AddsTheCause_OnlyWhenDisconnected()
        {
            // 캐릭터 앱 C3 — 상태등 풍선도 서버 연결 탭 상태 줄과 같은 짧은 원인 한 줄(스펙 2026-10-16 character-app-ui §8-6)
            Assert.AreEqual("서버: 연결 끊김 — 서버가 꺼져 있어요",
                StatusLightLabels.ServerDetail(ServerLink.Disconnected, false, "", causeLine: "서버가 꺼져 있어요"));
            Assert.AreEqual("서버: 연결 끊김 — 서버가 꺼져 있어요\n목소리: 꺼짐",
                StatusLightLabels.ServerDetail(ServerLink.Disconnected, true, "외부 전송: 없음", causeLine: "서버가 꺼져 있어요"));
            Assert.AreEqual("서버: 연결 끊김", StatusLightLabels.ServerDetail(ServerLink.Disconnected, false, "", causeLine: ""), "원인을 모르면 그대로");
            Assert.AreEqual("서버: 연결됨", StatusLightLabels.ServerDetail(ServerLink.Connected, false, "", causeLine: "서버가 꺼져 있어요"), "붙어 있으면 원인 줄이 없다");
            Assert.AreEqual("서버: 접속 코드가 맞지 않아요", StatusLightLabels.ServerDetail(ServerLink.AccessDenied, false, "", causeLine: "서버가 접속을 거절했어요"));
            Assert.AreEqual(StatusLightLabels.Server(ServerLink.Disconnected), StatusLightLabels.Disconnected(null));
        }

        [Test]
        public void ServerDetail_AddsQuietAndOutboundLines()
        {
            const string outbound = "외부 전송: API 모드(openai)";
            Assert.AreEqual("서버: 연결됨", StatusLightLabels.ServerDetail(ServerLink.Connected, false, ""));
            Assert.AreEqual("서버: 연결됨\n목소리: 꺼짐", StatusLightLabels.ServerDetail(ServerLink.Connected, true, null));
            Assert.AreEqual("서버: 연결됨\n" + outbound, StatusLightLabels.ServerDetail(ServerLink.Connected, false, outbound));
            Assert.AreEqual("서버: 연결됨\n목소리: 꺼짐\n" + outbound, StatusLightLabels.ServerDetail(ServerLink.Connected, true, outbound));
        }

        [Test]
        public void ServerDetail_HidesOutboundWhenNotConnected_ButKeepsQuiet()
        {
            // 끊긴 동안의 외부 전송 정보는 낡았다 — 서버 모드는 다시 붙을 때 새로 받는다.
            Assert.AreEqual("서버: 연결 끊김\n목소리: 꺼짐",
                StatusLightLabels.ServerDetail(ServerLink.Disconnected, true, "외부 전송: 없음"));
            Assert.AreEqual("서버: 접속 코드가 맞지 않아요", StatusLightLabels.ServerDetail(ServerLink.AccessDenied, false, "외부 전송: 없음"));
        }

        [Test]
        public void Throttled_SaysTooManyAttempts_WithTheWait_NotTokenMismatch()
        {
            // 429는 토큰이 지금 맞아도 온다(서버의 주소별 실패 창) — "토큰이 맞지 않아요" 대신 기다리는 중이라고, 남은 초(Retry-After 반영)와 함께(K8 검토 4).
            var plain = StatusLightLabels.Server(ServerLink.AccessThrottled);
            Assert.AreEqual("서버: 접속 시도가 너무 잦아요 · 잠시 뒤 다시 시도해요", plain);
            StringAssert.DoesNotContain("토큰이 맞지", plain);
            Assert.AreEqual("서버: 접속 시도가 너무 잦아요 · 42초 뒤 다시 시도해요",
                StatusLightLabels.ServerDetail(ServerLink.AccessThrottled, false, "", retryInSec: 42));
            Assert.AreEqual(plain, StatusLightLabels.ServerDetail(ServerLink.AccessThrottled, false, "", retryInSec: 0), "남은 시간을 모르면 잠시 뒤");
            Assert.AreEqual("서버: 접속 코드가 맞지 않아요",
                StatusLightLabels.ServerDetail(ServerLink.AccessDenied, false, "", retryInSec: 42), "토큰 거부 줄에는 초를 붙이지 않는다");
        }

        [Test]
        public void QuietLine_Text()
            => Assert.AreEqual("목소리: 꺼짐", StatusLightLabels.QuietLine, "트레이 이름이 '목소리 끄기'(옛 '조용한 모드') — 상태등은 꺼졌다는 사실만(스펙 §5-2)");

        // ── K9: 방해 금지 줄·단축키 실패 줄 ───────────────────────────────────

        [Test]
        public void DndLine_SaysWhyTheCharacterIsQuiet_InJudgeOrder()
        {
            Assert.AreEqual("먼저 말 걸기: 쉬는 중 (12분 남음)", StatusLightLabels.DndLine(true, 12, true, true), "일시 방해 금지가 먼저");
            Assert.AreEqual("먼저 말 걸기: 방해 금지 시간", StatusLightLabels.DndLine(false, 0, true, true));
            Assert.AreEqual("먼저 말 걸기: 방해 금지 프로그램 사용 중", StatusLightLabels.DndLine(false, 0, false, true));
            Assert.AreEqual("", StatusLightLabels.DndLine(false, 0, false, false), "막히지 않았으면 줄이 없다");
        }

        [Test]
        public void RealTalkDetail_AddsDndLineOnlyWhenBlocked()
        {
            Assert.AreEqual("리얼톡: 켜짐", StatusLightLabels.RealTalkDetail(true, ""));
            Assert.AreEqual("리얼톡: 켜짐\n먼저 말 걸기: 방해 금지 시간", StatusLightLabels.RealTalkDetail(true, StatusLightLabels.DndLine(false, 0, true, false)));
            Assert.AreEqual("리얼톡: 꺼짐", StatusLightLabels.RealTalkDetail(false, null));
        }

        [Test]
        public void ServerDetail_AddsHotkeyFailureLine()
        {
            Assert.AreEqual("", StatusLightLabels.HotkeyFailLine(0));
            var line = StatusLightLabels.HotkeyFailLine(2);
            StringAssert.Contains("2개", line);
            StringAssert.Contains("설정 '일반' 탭", line, "바꾸는 곳은 일반 탭(옛 기타 탭 — 캐릭터 앱 C4c)");
            Assert.AreEqual("서버: 연결됨\n" + line, StatusLightLabels.ServerDetail(ServerLink.Connected, false, "", hotkeyLine: line));
            Assert.AreEqual("서버: 연결 끊김\n" + line, StatusLightLabels.ServerDetail(ServerLink.Disconnected, false, "외부 전송: 없음", hotkeyLine: line),
                "끊겨 있어도 단축키 줄은 보인다(서버와 무관한 앱 상태)");
        }

        [Test]
        public void Vad_LabelsEveryReason()
        {
            // 점검 2026-11-17 CU-10 — 등 이름은 트레이 항목과 같은 '마이크'(옛 '음성 입력'), 파일 이름은 소리·마이크 탭 카드와 같은 '말 시작·끝 감지 파일'(옛 '말 감지 파일')
            Assert.AreEqual("마이크: 듣는 중", StatusLightLabels.Vad(VadLightReason.Listening));
            Assert.AreEqual("마이크: 꺼짐", StatusLightLabels.Vad(VadLightReason.Off));
            Assert.AreEqual("마이크: 말 시작·끝 감지 파일 없음", StatusLightLabels.Vad(VadLightReason.NoModel));
            Assert.AreEqual("마이크: 연결 문제", StatusLightLabels.Vad(VadLightReason.MicFault));
            Assert.AreEqual("마이크: 내 목소리 확인 오류", StatusLightLabels.Vad(VadLightReason.SpeakerError));
            Assert.AreEqual("마이크: 등록되지 않은 목소리", StatusLightLabels.Vad(VadLightReason.Rejected));
        }

        [Test]
        public void WindowPause_LinesSayWhyMicAndRealTalkRest()
        {
            // 점검 2026-11-17 K-11 — 설정·대화 기록 창을 열어 둔 동안 마이크와 리얼톡이 안내 없이 멈췄다. 라벨이 까닭을 말한다.
            StringAssert.StartsWith("마이크:", StatusLightLabels.MicPausedForWindow);
            StringAssert.Contains("창", StatusLightLabels.MicPausedForWindow);
            Assert.AreEqual("리얼톡: 켜짐\n" + StatusLightLabels.RealTalkPausedForWindow, StatusLightLabels.RealTalkDetail(true, "", true));
            Assert.AreEqual("리얼톡: 켜짐\n먼저 말 걸기: 방해 금지 시간\n" + StatusLightLabels.RealTalkPausedForWindow,
                StatusLightLabels.RealTalkDetail(true, StatusLightLabels.DndLine(false, 0, true, false), true));
            Assert.AreEqual("리얼톡: 꺼짐", StatusLightLabels.RealTalkDetail(false, "", true), "꺼져 있으면 쉰다는 줄이 없다");
            Assert.AreEqual("리얼톡: 켜짐", StatusLightLabels.RealTalkDetail(true, "", false));
        }

        [Test]
        public void ServerFixHint_OnlyWhileNotConnected_MatchesWhereSettingsOpens()
        {
            // 점검 2026-11-17 CU-05 — 붙지 못한 동안 메뉴의 '설정'은 서버 연결 탭을 바로 연다. 라벨이 그 길을 알린다.
            foreach (var link in new[] { ServerLink.Disconnected, ServerLink.AccessDenied, ServerLink.AccessThrottled })
            {
                Assert.That(TrayMenuModel.SettingsOpensAtServerTab(link), Is.True, link.ToString());
                StringAssert.Contains("서버 연결 탭", StatusLightLabels.ServerFixHint(link), link.ToString());
            }
            foreach (var link in new[] { ServerLink.Connected, ServerLink.Connecting, ServerLink.Preparing })
            {
                Assert.That(TrayMenuModel.SettingsOpensAtServerTab(link), Is.False, link.ToString());
                Assert.AreEqual("", StatusLightLabels.ServerFixHint(link), link.ToString());
            }
        }

        [Test]
        public void Toggles_LabelOnAndOff()
        {
            Assert.AreEqual("리얼톡: 켜짐", StatusLightLabels.RealTalk(true));
            Assert.AreEqual("리얼톡: 꺼짐", StatusLightLabels.RealTalk(false));
            Assert.AreEqual("생각 모드: 켜짐", StatusLightLabels.Think(true));
            Assert.AreEqual("생각 모드: 꺼짐", StatusLightLabels.Think(false));
            Assert.AreEqual("자비스 모드: 켜짐", StatusLightLabels.Jarvis(true));
            Assert.AreEqual("자비스 모드: 꺼짐", StatusLightLabels.Jarvis(false));
        }

        [Test]
        public void TrayTooltip_AppNameThenServerState()
        {
            Assert.AreEqual("OpenMascotAI\n서버: 연결 끊김", StatusLightLabels.TrayTooltip("OpenMascotAI", ServerLink.Disconnected));
        }

        [Test]
        public void TrayTooltip_NeverExceedsShellLimit()
        {
            // NOTIFYICONDATA.szTip은 128자(널 포함) — 넘기면 등록·갱신이 통째로 실패한다.
            var tip = StatusLightLabels.TrayTooltip(new string('A', 300), ServerLink.Connected);
            Assert.LessOrEqual(tip.Length, StatusLightLabels.TrayTooltipMax);
            Assert.AreEqual(127, StatusLightLabels.TrayTooltipMax);
            StringAssert.EndsWith("서버: 연결됨", tip, "앱 이름을 줄여서라도 연결 상태는 남긴다");
        }

        [Test]
        public void TrayTooltip_EmptyAppName_IsJustState()
            => Assert.AreEqual("서버: 연결 중", StatusLightLabels.TrayTooltip(null, ServerLink.Connecting));
    }
}
