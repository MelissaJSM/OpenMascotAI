// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Intro/ControlPanelStateTests.cs
// 관리 패널 찾기·상태 읽기(Intro/Model/ControlPanelState, 스펙 2026-10-16 character-app-ui §8-4) — 계약 상수(창 제목·포트·시간·경로),
// /api/state 읽기(관리 패널 계약 — status 객체 + downloads, 다른 객체의 같은 이름 칸은 보지 않는다, JSON이 깨지면 패널이 아니다),
// 감독자 스냅샷 → 멈춤·켜는 중·켜지 못함·준비됨·모름(관리 패널 홈 service_state.js·status_card.js와 같은 경계, 모르는 낱말은 모름).
// 서버 원문과의 대조는 scripts/ui/test_client_panel_contract.py.
// EN: Contract constants, /api/state parsing and the supervisor-snapshot classification for the control panel finder.
// ──────────────────────────────────────────────────────────────────────────────
using System.Linq;
using NUnit.Framework;

namespace OpenMascotAI.Intro.Tests
{
    public class ControlPanelStateTests
    {
        const string Failed = "오류 발생";   // 감독자 overall 원문

        /// <summary>판정용 스냅샷 — 이름을 붙인 인자로 필요한 칸만.</summary>
        static PanelStatus S(string overall, bool running = false, string inbound = "stopped", string llm = "stopped",
                             string tts = "stopped", string asr = "stopped", bool errorHint = false, bool diagnosis = false)
            => new PanelStatus(overall, inbound, llm, tts, asr, running, errorHint, diagnosis);

        /// <summary>JSON 글 안의 유니코드 이스케이프(역슬래시 + u + 16진 넷)를 만든다 — 소스에 그 글자를 바로 쓰지 않는다.</summary>
        static string U(string hex) => "\\" + "u" + hex;

        // ── 계약 상수(서버 openmascotai.py·origin_guard.py와 같다 — 파이썬 대조 테스트가 원문을 본다) ──
        [Test]
        public void Contract_MatchesTheServerLauncher()
        {
            Assert.That(ControlPanelState.WindowTitleKo, Is.EqualTo("OpenMascotAI — 관리 패널"));
            Assert.That(ControlPanelState.WindowTitleEn, Is.EqualTo("OpenMascotAI — Control Panel"));
            Assert.That(ControlPanelState.PortStart, Is.EqualTo(3990));
            Assert.That(ControlPanelState.PortCount, Is.EqualTo(20));
            Assert.That(ControlPanelState.ProbeTimeoutSec, Is.EqualTo(5));
            Assert.That(ControlPanelState.StateUrl(3990), Is.EqualTo("http://127.0.0.1:3990/api/state"));
            Assert.That(ControlPanelState.PanelUrl(4009), Is.EqualTo("http://127.0.0.1:4009"));
        }

        [Test]
        public void Ports_GoInOrder_FromTheStart()
        {
            Assert.That(ControlPanelState.Ports(ControlPanelState.PortStart, ControlPanelState.PortCount).ToArray(),
                Is.EqualTo(Enumerable.Range(3990, 20).ToArray()));
            Assert.That(ControlPanelState.Ports(47990, 3).ToArray(), Is.EqualTo(new[] { 47990, 47991, 47992 }));
            Assert.That(ControlPanelState.Ports(3990, 0), Is.Empty);
            Assert.That(ControlPanelState.Ports(3990, -2), Is.Empty);
        }

        [Test]
        public void WindowTitle_MatchesExactly()
        {
            Assert.That(ControlPanelState.IsPanelWindowTitle("OpenMascotAI — 관리 패널"), Is.True);
            Assert.That(ControlPanelState.IsPanelWindowTitle("OpenMascotAI — Control Panel"), Is.True);
            Assert.That(ControlPanelState.IsPanelWindowTitle("OpenMascotAI — 관리 패널 - Chrome"), Is.False, "브라우저 탭은 창 제목이 다르다 — 그때는 포트로 찾는다");
            Assert.That(ControlPanelState.IsPanelWindowTitle("OpenMascotAI - 관리 패널"), Is.False, "줄표(—)까지 같아야 한다");
            Assert.That(ControlPanelState.IsPanelWindowTitle(null), Is.False);
        }

        // ── /api/state 읽기 ──
        [Test]
        public void TryParse_ReadsOnlyTheTopLevelStatus()
        {
            // 서버 routes/system.py get_state의 모양 — downloads 줄의 running·gpu의 llm처럼 다른 객체의 같은 이름 칸이 앞뒤에 있어도 status 칸만 읽는다
            const string json = "{\"status\":{\"overall\":\"running(process)\",\"in\":\"running(ready)\",\"out\":\"running(idle)\",\"llm\":\"running\","
                              + "\"tts\":\"disabled\",\"asr\":\"stopped\",\"audio\":\"running(ready)\",\"error_hint\":false,\"running\":true,"
                              + "\"provider_mode\":\"local\",\"llm_backend\":{\"active\":\"vulkan\",\"label\":\"Vulkan\"},\"diagnosis\":null},"
                              + "\"downloads\":[{\"key\":\"llm\",\"status\":\"idle\",\"running\":false}],\"gpu\":{\"llm\":[0],\"error_hint\":true},\"version\":\"1.2.3\"}";
            Assert.That(ControlPanelState.TryParse(json, out var s), Is.True);
            Assert.That(s.Overall, Is.EqualTo("running(process)"));
            Assert.That(s.In, Is.EqualTo("running(ready)"));
            Assert.That(s.Llm, Is.EqualTo("running"));
            Assert.That(s.Tts, Is.EqualTo("disabled"));
            Assert.That(s.Asr, Is.EqualTo("stopped"));
            Assert.That(s.Running, Is.True);
            Assert.That(s.ErrorHint, Is.False, "gpu 객체의 error_hint는 보지 않는다");
            Assert.That(s.HasDiagnosis, Is.False);
            Assert.That(ControlPanelState.Classify(s), Is.EqualTo(PanelFinding.Ready));
        }

        [Test]
        public void TryParse_DiagnosisObjectAndEscapedWords()
        {
            // 서버는 한글을 그대로 보내지만(ensure_ascii=False) 이스케이프로 와도 읽는다 — "오류 발생"
            var failed = U("C624") + U("B958") + " " + U("BC1C") + U("C0DD");
            var json = "{ \"downloads\" : {} , \"status\" : { \"overall\" : \"" + failed + "\" , \"running\" : false , \"error_hint\" : true ,"
                     + " \"diagnosis\" : { \"code\" : \"llm_crash\", \"summary\": \"x \\\" y\" } } }";
            Assert.That(ControlPanelState.TryParse(json, out var s), Is.True);
            Assert.That(s.Overall, Is.EqualTo(Failed));
            Assert.That(s.ErrorHint, Is.True);
            Assert.That(s.HasDiagnosis, Is.True);
            Assert.That(s.In, Is.Null, "없는 칸은 null");
            Assert.That(ControlPanelState.Classify(s), Is.EqualTo(PanelFinding.Failed));
        }

        [TestCase((string)null)]
        [TestCase("")]
        [TestCase("not json")]
        [TestCase("[1,2]")]
        [TestCase("{\"status\":{\"overall\":\"stopped\"}}")]                       // downloads 없음 — 관리 패널 계약이 아니다
        [TestCase("{\"downloads\":[],\"status\":\"stopped\"}")]                     // status가 객체가 아니다
        [TestCase("{\"downloads\":[],\"status\":{\"overall\":\"stopped\"}")]        // 닫히지 않았다
        [TestCase("{\"downloads\":[],\"status\":{\"overall\":\"stopped}}")]         // 글이 닫히지 않았다
        [TestCase("{\"downloads\":[] \"status\":{}}")]                              // 쉼표 없음
        public void TryParse_RejectsWhatIsNotThePanelContract(string json)
            => Assert.That(ControlPanelState.TryParse(json, out _), Is.False, json ?? "(null)");

        [Test]
        public void TryParse_EmptyStatusObject_IsAPanelWithUnknownState()
        {
            Assert.That(ControlPanelState.TryParse("{\"status\":{},\"downloads\":[]}", out var s), Is.True);
            Assert.That(ControlPanelState.Classify(s), Is.EqualTo(PanelFinding.Unknown), "overall이 없으면 읽지 못한 것");
        }

        // ── 판정(관리 패널 홈과 같은 경계) ──
        [Test]
        public void Stopped_IncludingCleanStopAndLeftovers()
        {
            Assert.That(ControlPanelState.Classify(S("stopped")), Is.EqualTo(PanelFinding.Stopped));
            Assert.That(ControlPanelState.Classify(S("stopped", tts: "disabled", asr: "disabled")), Is.EqualTo(PanelFinding.Stopped), "깨끗이 멈춤(cleanStop)");
            Assert.That(ControlPanelState.Classify(S("stopped", llm: "running")), Is.EqualTo(PanelFinding.Stopped), "메인 없이 남은 보조 서버 — 홈은 꺼짐으로 둔다");
        }

        [Test]
        public void Launching_BeforeTheMainProcess_IsStarting()
        {
            Assert.That(ControlPanelState.Classify(S("running(process)")), Is.EqualTo(PanelFinding.Starting), "메인을 띄우기 직전");
            Assert.That(ControlPanelState.Classify(S(Failed)), Is.EqualTo(PanelFinding.Starting), "[다시 시도] 직후 — overall은 아직 오류 발생, 오류 표시·진단은 지워졌다");
            Assert.That(ControlPanelState.Classify(S("stopped", llm: "booting")), Is.EqualTo(PanelFinding.Starting), "부품 하나라도 booting");
            Assert.That(ControlPanelState.Launching(S("running(process)")), Is.True);
            Assert.That(ControlPanelState.Launching(S("running(process)", diagnosis: true)), Is.False, "진단이 있으면 기동이 아니다 — 메인이 죽은 뒤에도 overall이 남는다");
            Assert.That(ControlPanelState.Launching(S("running(process)", running: true)), Is.False);
        }

        [Test]
        public void RestartingAndBooting_AreStarting()
        {
            Assert.That(ControlPanelState.Classify(S("restarting")), Is.EqualTo(PanelFinding.Starting));
            Assert.That(ControlPanelState.Classify(S("restarting", running: true, inbound: "running(ready)")), Is.EqualTo(PanelFinding.Starting));
            Assert.That(ControlPanelState.Classify(S("running(booting)", running: true, inbound: "running(booting)")), Is.EqualTo(PanelFinding.Starting));
            Assert.That(ControlPanelState.Classify(S("running(process)", running: true, inbound: "running(booting)")), Is.EqualTo(PanelFinding.Starting), "메인은 살았고 받는 쪽 준비 전");
        }

        [Test]
        public void Failed_IsTheErrorHint_OrADiagnosisAfterTheMainWentDown()
        {
            Assert.That(ControlPanelState.Classify(S(Failed, errorHint: true)), Is.EqualTo(PanelFinding.Failed));
            Assert.That(ControlPanelState.Classify(S(Failed, running: true, errorHint: true)), Is.EqualTo(PanelFinding.Failed), "오류 정리 중(메인이 아직 살아 있다)");
            Assert.That(ControlPanelState.Classify(S("running(process)", diagnosis: true)), Is.EqualTo(PanelFinding.Failed), "메인이 죽은 뒤 — overall은 그대로, 진단만 먼저 온다");
            Assert.That(ControlPanelState.Classify(S("running(process)", running: true, inbound: "running(ready)", diagnosis: true)),
                Is.EqualTo(PanelFinding.Ready), "메인이 살아 있으면 진단만으로는 켜지 못함이 아니다(홈과 같다)");
        }

        [Test]
        public void Ready_IsTheMainAliveAndInboundReady()
            => Assert.That(ControlPanelState.Classify(S("running(process)", running: true, inbound: "running(ready)", llm: "running")), Is.EqualTo(PanelFinding.Ready));

        [Test]
        public void UnknownWords_ReadAsUnknown()
        {
            Assert.That(ControlPanelState.Classify(S("paused")), Is.EqualTo(PanelFinding.Unknown), "감독자가 새 낱말을 내면 '모름' — 틀린 안내 대신 홈에서 확인");
            Assert.That(ControlPanelState.Classify(S(null)), Is.EqualTo(PanelFinding.Unknown));
            Assert.That(ControlPanelState.Classify(S("running(process)", running: true, inbound: "error")), Is.EqualTo(PanelFinding.Unknown), "켜졌지만 받는 쪽이 문제");
            Assert.That(ControlPanelState.Classify(default(PanelStatus)), Is.EqualTo(PanelFinding.Unknown));
            Assert.That(default(PanelFinding), Is.EqualTo(PanelFinding.NotSearched), "0값은 찾지 않음");
        }
    }
}
