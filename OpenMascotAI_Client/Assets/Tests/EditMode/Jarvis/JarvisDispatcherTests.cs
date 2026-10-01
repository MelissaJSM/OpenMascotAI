using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tests
{
    sealed class FakeHost : IJarvisHost
    {
        // 디스패처가 settings.enabled를 보므로 테스트 기본값은 "켜짐"이다(기본 설정은 꺼짐).
        public JarvisSettings Settings { get; set; } = new JarvisSettings { enabled = true };
        public string DataDir => System.IO.Path.GetTempPath();
        public List<string> Logs = new List<string>();
        public List<ConfirmRequest> Confirms = new List<ConfirmRequest>();
        public bool ConfirmAnswer = true;
        /// <summary>true면 "대기 시간 초과"를 흉내낸다 — 답은 false지만 ConfirmRequest.TimedOut을 세운다(실제 패널의 카운트다운과 같은 동작).</summary>
        public bool ConfirmTimeout;
        /// <summary>확인 패널이 열려 있는 시간을 흉내낸다(ms) — 루틴이 확인 대기를 타임아웃 예산에 넣는지 본다.</summary>
        public int ConfirmDelayMs;
        /// <summary>true면 "네, 다시 묻지 않기"를 누른 것처럼 req.Remember를 세운다(CanRemember일 때만 — 실제 패널과 같다).</summary>
        public bool RememberOnYes;
        public int MainCalls;
        public Task<T> RunOnMainAsync<T>(Func<T> fn) { MainCalls++; return Task.FromResult(fn()); }
        public async Task<bool> ConfirmAsync(ConfirmRequest req, CancellationToken ct)
        {
            Confirms.Add(req);
            if (ConfirmDelayMs > 0) await Task.Delay(ConfirmDelayMs, ct).ConfigureAwait(false);
            if (ConfirmTimeout) { req.TimedOut = true; return false; }
            if (ConfirmAnswer && RememberOnYes && req.CanRemember) req.Remember = true;
            return ConfirmAnswer;
        }
        public void Log(string line) => Logs.Add(line);
        public Task<string> CaptureScreenToImageIdAsync(int monitor, string windowTitle, CancellationToken ct) => Task.FromResult<string>(null);
        public Task<byte[]> CaptureScreenJpegAsync(int monitor, string windowTitle, CancellationToken ct) => Task.FromResult<byte[]>(null);
        /// <summary>view_file 업로드 대역 — 받은 (파일 이름, 형식, 바이트 수)를 남기고 UploadResult를 image_id로 돌려준다(null = 업로드 실패).</summary>
        public List<(string name, string type, int length)> Uploads = new List<(string, string, int)>();
        public string UploadResult = "img_1";
        public Task<string> UploadImageAsync(byte[] data, string fileName, string contentType, CancellationToken ct)
        {
            Uploads.Add((fileName, contentType, data != null ? data.Length : 0));
            return Task.FromResult(UploadResult);
        }
        public List<string> Toasts = new List<string>();
        public void ShowToast(string title, string text) { Toasts.Add(text); }
        public void AnnounceTimer(string label) { }
        public string Clip = "";
        public string ClipboardGet() => Clip;
        public void ClipboardSet(string t) => Clip = t;
        public string MascotCommand(string action, string value) => null;
        public string MascotStatus() => "";
    }

    sealed class FakeTool : IJarvisTool
    {
        public string Name { get; set; } = "fake";
        public string Category { get; set; } = "app";
        public string Group;
        public bool NeedsMainThread { get; set; }
        public Func<ToolArgs, ToolOutcome> Run = a => ToolOutcome.Success("ran " + a.GetString("x", ""));
        public int Delay;
        public string RiskGroup(ToolArgs args) => Group;
        public async Task<ToolOutcome> RunAsync(ToolArgs args, IJarvisHost host, CancellationToken ct)
        {
            if (Delay > 0) await Task.Delay(Delay, ct).ConfigureAwait(false);
            return Run(args);
        }
    }

    public class JarvisDispatcherTests
    {
        FakeHost _host; JarvisToolRegistry _reg; JarvisExecutionLog _log; JarvisDispatcher _d;

        [SetUp]
        public void SetUp()
        {
            _host = new FakeHost(); _reg = new JarvisToolRegistry(); _log = new JarvisExecutionLog(20);
            _d = new JarvisDispatcher(_reg, _host, _log);
        }

        /// <summary>
        /// Unity EditMode 테스트는 메인스레드에 SynchronizationContext를 깔아둔다. 그 스레드에서 바로
        /// Task.Result/.Wait()로 막으면, ConfigureAwait(false) 없는 컨티뉴에이션이 같은 스레드로 돌아오려다
        /// 교착될 수 있다. 별도 스레드에서 태스크를 시작·대기해 메인스레드를 막지 않는다.
        /// </summary>
        static T Run<T>(Func<Task<T>> f) => Task.Run(f).GetAwaiter().GetResult();

        static ToolRequestMsg Req(string name, string argsJson = "{}", string risk = "safe", string id = "c1")
            => new ToolRequestMsg { call_id = id, name = name, args_json = argsJson, risk = risk };

        [Test]
        public void Success_WithUndo_IsPushedToJournal_FailureIsNot()
        {
            var journal = new JarvisUndoJournal(20);
            var d = new JarvisDispatcher(_reg, _host, _log, journal);
            var undone = 0;
            _reg.Register(new FakeTool
            {
                Name = "rev", Category = "file",
                Run = a => a.GetString("x") == "fail"
                    ? ToolOutcome.Failure("boom")
                    : ToolOutcome.Success("ok").WithUndo("되돌리기 설명", () => { undone++; return Task.FromResult(ToolOutcome.Success("reverted")); })
            });
            _reg.Register(new FakeTool { Name = "plain", Category = "file" });

            Assert.IsTrue(Run(() => d.HandleAsync(Req("rev", "{\"x\":\"ok\"}"), CancellationToken.None)).ok);
            Assert.IsFalse(Run(() => d.HandleAsync(Req("rev", "{\"x\":\"fail\"}"), CancellationToken.None)).ok);
            Assert.IsTrue(Run(() => d.HandleAsync(Req("plain"), CancellationToken.None)).ok);

            Assert.AreEqual(1, journal.Count, "성공 + Undo 있는 것만");
            Assert.AreEqual("rev", journal.Entries[0].Tool);
            Assert.AreEqual("되돌리기 설명", journal.Entries[0].Description);
            journal.Take(1)[0].Revert().GetAwaiter().GetResult();
            Assert.AreEqual(1, undone);
        }

        [Test]
        public void Success_IsRecordedInRecent_ExceptSelfAndScreen_AndFailures()
        {
            var recent = new JarvisRecentCalls(20);
            var d = new JarvisDispatcher(_reg, _host, _log, null, recent);
            _reg.Register(new FakeTool { Name = "open", Category = "app" });
            _reg.Register(new FakeTool { Name = "shot", Category = "screen" });
            _reg.Register(new FakeTool { Name = "me", Category = "self" });
            _reg.Register(new FakeTool { Name = "bad", Category = "app", Run = a => ToolOutcome.Failure("boom") });
            Run(() => d.HandleAsync(Req("open", "{\"x\":\"1\"}"), CancellationToken.None));
            Run(() => d.HandleAsync(Req("shot"), CancellationToken.None));
            Run(() => d.HandleAsync(Req("me"), CancellationToken.None));
            Run(() => d.HandleAsync(Req("bad"), CancellationToken.None));
            Run(() => d.HandleAsync(Req("open", "{\"x\":\"2\"}"), CancellationToken.None));
            var last = recent.Last(10);
            Assert.AreEqual(2, last.Count, "성공한 app 호출 2건만");
            Assert.AreEqual("1", last[0].Args["x"]); Assert.AreEqual("2", last[1].Args["x"]);
        }

        [Test]
        public void RunStepAsync_SkipsConfirm_ButChecksCategory()
        {
            _reg.Register(new FakeTool { Name = "risky", Category = "app", Group = JarvisRiskGroups.Power });
            _reg.Register(new FakeTool { Name = "sh", Category = "shell" });
            var r = Run(() => _d.RunStepAsync("risky", new ToolArgs(null), CancellationToken.None));
            Assert.IsTrue(r.Ok); Assert.AreEqual(0, _host.Confirms.Count, "루틴 단계는 확인 없이");
            Assert.AreEqual("category_disabled", Run(() => _d.RunStepAsync("sh", new ToolArgs(null), CancellationToken.None)).Error);
            Assert.AreEqual("not_implemented", Run(() => _d.RunStepAsync("nope", new ToolArgs(null), CancellationToken.None)).Error);
            Assert.IsTrue(_d.StepNeedsConfirm(_reg.Find("risky"), new ToolArgs(null)));
            Assert.IsFalse(_d.StepNeedsConfirm(_reg.Find("sh"), new ToolArgs(null)));
        }

        [Test]
        public void TimeoutSteps_MultipliesDispatcherTimeout()
        {
            _d.TimeoutOverrideMs = 120;
            Func<ToolArgs, IJarvisHost, CancellationToken, Task<ToolOutcome>> slow = async (a, h, ct) => { await Task.Delay(300, ct); return ToolOutcome.Success("slow ok"); };
            _reg.Register(new OpenMascotAI.Jarvis.Tools.LambdaTool("slow1", "app", slow));
            _reg.Register(new OpenMascotAI.Jarvis.Tools.LambdaTool("slow5", "app", slow, timeoutSteps: _ => 5));
            Assert.AreEqual("timeout", Run(() => _d.HandleAsync(Req("slow1"), CancellationToken.None)).error);
            Assert.IsTrue(Run(() => _d.HandleAsync(Req("slow5"), CancellationToken.None)).ok, "5배면 300ms 도구가 끝난다");
        }

        [Test]
        public void ConfirmDetail_GoesToPanel()
        {
            _reg.Register(new OpenMascotAI.Jarvis.Tools.LambdaTool("det", "app", (a, h, ct) => Task.FromResult(ToolOutcome.Success("x")),
                risk: _ => JarvisRiskGroups.AliasRegister, confirmDetail: a => "1. one\n2. two"));
            Run(() => _d.HandleAsync(Req("det"), CancellationToken.None));
            Assert.AreEqual(1, _host.Confirms.Count);
            Assert.AreEqual("1. one\n2. two", _host.Confirms[0].Detail);
        }

        [Test]
        public void ConfirmAllow_SkipsConfirm_RememberAdds_CanRememberRules()
        {
            var file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "jarvis-allow-d-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var allow = new JarvisConfirmAllow(file);
                var d = new JarvisDispatcher(_reg, _host, _log, null, null, allow);
                int ran = 0;
                _reg.Register(new FakeTool { Name = "launch_app", Category = "app", Group = JarvisRiskGroups.Powershell, Run = a => { ran++; return ToolOutcome.Success("x"); } });
                _reg.Register(new FakeTool { Name = "mascot", Category = "self", Group = JarvisRiskGroups.AppExit });
                _reg.Register(new FakeTool { Name = "odd", Category = "app", Group = "unknown" });

                // 1) 처음: 확인 뜨고 CanRemember=true, 사용자가 "다시 묻지 않기"로 답함
                _host.RememberOnYes = true;
                Assert.IsTrue(Run(() => d.HandleAsync(Req("launch_app", "{\"name_or_path\":\"chrome\"}"), CancellationToken.None)).ok);
                Assert.AreEqual(1, _host.Confirms.Count); Assert.IsTrue(_host.Confirms[0].CanRemember);
                Assert.AreEqual(1, allow.Count); Assert.IsTrue(_host.Logs.Exists(l => l.Contains("다음부터 묻지 않음")));

                // 2) 같은 대상: 확인 없이 실행 + 로그
                _host.RememberOnYes = false;
                Assert.IsTrue(Run(() => d.HandleAsync(Req("launch_app", "{\"name_or_path\":\"Chrome\"}"), CancellationToken.None)).ok);
                Assert.AreEqual(1, _host.Confirms.Count, "기억한 대상은 묻지 않는다");
                Assert.IsTrue(_host.Logs.Exists(l => l.Contains("기억한 허용으로 확인 생략")));
                Assert.AreEqual(2, ran);

                // 3) 다른 대상: 다시 묻는다
                Assert.IsTrue(Run(() => d.HandleAsync(Req("launch_app", "{\"name_or_path\":\"slack\"}"), CancellationToken.None)).ok);
                Assert.AreEqual(2, _host.Confirms.Count);

                // 4) app_exit·unknown은 CanRemember=false
                Run(() => d.HandleAsync(Req("mascot", "{\"action\":\"quit\"}"), CancellationToken.None));
                Assert.IsFalse(_host.Confirms[2].CanRemember, "앱 종료는 기억 불가");
                Run(() => d.HandleAsync(Req("odd"), CancellationToken.None));
                Assert.IsFalse(_host.Confirms[3].CanRemember, "판정 실패는 기억 불가");

                // 5) 설정 OFF면 CanRemember=false이고, 기억한 허용도 적용하지 않는다(다시 묻는다)
                _host.Settings.confirmRemember = false;
                Run(() => d.HandleAsync(Req("launch_app", "{\"name_or_path\":\"vscode\"}"), CancellationToken.None));
                Assert.IsFalse(_host.Confirms[4].CanRemember);
                Run(() => d.HandleAsync(Req("launch_app", "{\"name_or_path\":\"chrome\"}"), CancellationToken.None));
                Assert.AreEqual(6, _host.Confirms.Count, "설정이 꺼지면 기억한 chrome도 다시 묻는다");
                _host.Settings.confirmRemember = true;

                // 5.5) 같은 이름이라도 인자가 다르면 다시 묻는다(리뷰 C1)
                Run(() => d.HandleAsync(Req("launch_app", "{\"name_or_path\":\"chrome\",\"args\":\"--incognito\"}"), CancellationToken.None));
                Assert.AreEqual(7, _host.Confirms.Count);

                // 6) 루틴 사전 판정도 allow를 본다
                Assert.IsFalse(d.StepNeedsConfirm(_reg.Find("launch_app"), new ToolArgs(new Dictionary<string, object> { ["name_or_path"] = "chrome" })));
                Assert.IsTrue(d.StepNeedsConfirm(_reg.Find("launch_app"), new ToolArgs(new Dictionary<string, object> { ["name_or_path"] = "slack" })));
            }
            finally { if (System.IO.File.Exists(file)) System.IO.File.Delete(file); }
        }

        /// <summary>부록 S13 — 같은 턴에서 읽기(클립보드·파일·화면·브라우저 주소) 뒤에 오는 반출(주소 열기·네트워크)은 확인을 거친다.</summary>
        [Test]
        public void ReadThenExport_ForcesConfirm_AndResetsOnCancel()
        {
            _reg.Register(new FakeTool { Name = "get_clipboard_text", Category = "clipboard" });
            _reg.Register(new FakeTool { Name = "open_url", Category = "web" });

            // 1) 읽기 없이 open_url 단독 — 확인 없음
            Assert.IsTrue(Run(() => _d.HandleAsync(Req("open_url", "{\"url\":\"https://a.com\"}"), CancellationToken.None)).ok);
            Assert.AreEqual(0, _host.Confirms.Count, "읽기가 없으면 반출은 확인 없이");

            // 2) 읽기 뒤 open_url — 확인
            Run(() => _d.HandleAsync(Req("get_clipboard_text"), CancellationToken.None));
            Run(() => _d.HandleAsync(Req("open_url", "{\"url\":\"https://a.com\"}"), CancellationToken.None));
            Assert.AreEqual(1, _host.Confirms.Count, "읽기 뒤 반출은 확인");
            Assert.IsFalse(_host.Confirms[0].CanRemember, "반출 확인은 기억 대상 아님");

            // 3) 취소(새 채팅)로 표식 초기화 — 다시 반출해도 확인 없음
            _d.ResetTurnGuards();
            Run(() => _d.HandleAsync(Req("open_url", "{\"url\":\"https://a.com\"}"), CancellationToken.None));
            Assert.AreEqual(1, _host.Confirms.Count, "초기화 뒤에는 확인 없음");
        }

        [Test]
        public void ReadThenExport_DeniedByUser_IsReported()
        {
            _reg.Register(new FakeTool { Name = "read_text_file", Category = "file" });
            _reg.Register(new FakeTool { Name = "ping", Category = "network" });
            _host.ConfirmAnswer = false;
            Run(() => _d.HandleAsync(Req("read_text_file", "{\"path\":\"a.txt\"}"), CancellationToken.None));
            var r = Run(() => _d.HandleAsync(Req("ping", "{\"host\":\"a.com\"}"), CancellationToken.None));
            Assert.IsFalse(r.ok); Assert.AreEqual("denied_by_user", r.error);
        }

        // ── 검토 3: 다른 기기 서버 + 세션 동의 없음이면 도구 실행 전에 동의를 한 번 받는다 ──

        [Test]
        public void RemoteConsent_AskedOnce_ThenRemembered_ForSession()
        {
            int ran = 0;
            _reg.Register(new FakeTool { Name = "t", Run = a => { ran++; return ToolOutcome.Success("x"); } });
            string consented = null;
            _d.RemoteConsentHost = () => consented == null ? "192.168.0.5" : null;
            _d.RemoteConsentGranted = h => consented = h;

            Assert.IsTrue(Run(() => _d.HandleAsync(Req("t"), CancellationToken.None)).ok);
            Assert.AreEqual(1, _host.Confirms.Count, "처음엔 동의를 묻는다");
            Assert.AreEqual(JarvisRiskPolicy.RemoteConsentGroup, _host.Confirms[0].Group, "동의 확인은 고위험(음성 승인 제한)");
            Assert.IsFalse(_host.Confirms[0].CanRemember, "동의는 '다시 묻지 않기' 대상이 아니다");
            StringAssert.Contains("192.168.0.5", _host.Confirms[0].Message);
            Assert.AreEqual("192.168.0.5", consented, "승인하면 세션 동의를 기록");
            Assert.AreEqual(1, ran);

            Assert.IsTrue(Run(() => _d.HandleAsync(Req("t"), CancellationToken.None)).ok);
            Assert.AreEqual(1, _host.Confirms.Count, "동의 뒤에는 다시 묻지 않는다");
            Assert.AreEqual(2, ran);
        }

        [Test]
        public void RemoteConsent_Denied_RefusesTool_AndDoesNotReaskInSameTurn()
        {
            int ran = 0;
            _reg.Register(new FakeTool { Name = "t", Run = a => { ran++; return ToolOutcome.Success("x"); } });
            _d.RemoteConsentHost = () => "192.168.0.5";
            _host.ConfirmAnswer = false;

            var r1 = Run(() => _d.HandleAsync(Req("t"), CancellationToken.None));
            Assert.IsFalse(r1.ok); Assert.AreEqual("denied_by_user", r1.error);
            Assert.AreEqual(0, ran, "거부하면 도구를 실행하지 않는다");
            Assert.AreEqual(1, _host.Confirms.Count);

            var r2 = Run(() => _d.HandleAsync(Req("t"), CancellationToken.None));
            Assert.AreEqual("denied_by_user", r2.error);
            Assert.AreEqual(1, _host.Confirms.Count, "같은 턴에서는 다시 묻지 않고 거부");

            _d.ResetTurnGuards();   // 새 채팅·취소
            Run(() => _d.HandleAsync(Req("t"), CancellationToken.None));
            Assert.AreEqual(2, _host.Confirms.Count, "다음 턴에는 다시 묻는다");
            Assert.AreEqual(0, ran);
        }

        [Test]
        public void RemoteConsent_PredicateFailure_FailsClosed_AndRoutineStepIsBlocked()
        {
            int ran = 0;
            _reg.Register(new FakeTool { Name = "t", Run = a => { ran++; return ToolOutcome.Success("x"); } });
            _d.RemoteConsentHost = () => throw new InvalidOperationException("boom");
            _host.ConfirmAnswer = false;
            Run(() => _d.HandleAsync(Req("t"), CancellationToken.None));
            Assert.AreEqual(1, _host.Confirms.Count, "판정이 죽으면 묻는 쪽으로");
            Assert.AreEqual(0, ran);

            // 루틴 단계는 모달 없이 막는다(루틴 실행 호출 자체가 HandleCore에서 동의를 거친다).
            _d.RemoteConsentHost = () => "192.168.0.5";
            var step = Run(() => _d.RunStepAsync("t", new ToolArgs(null), CancellationToken.None));
            Assert.IsFalse(step.Ok); Assert.AreEqual("denied_by_user", step.Error);
            Assert.AreEqual(0, ran);
        }

        [Test]
        public void RemoteConsent_NotWired_KeepsExistingBehavior()
        {
            _reg.Register(new FakeTool { Name = "t" });
            Assert.IsTrue(Run(() => _d.HandleAsync(Req("t"), CancellationToken.None)).ok);
            Assert.AreEqual(0, _host.Confirms.Count, "루프백(동의 불필요)이면 묻지 않는다");
        }

        [Test]
        public void ReadExportClassification_Table()
        {
            Assert.IsTrue(JarvisDispatcher.IsReadTool("get_clipboard_text"));
            Assert.IsTrue(JarvisDispatcher.IsReadTool("read_text_file"));
            Assert.IsTrue(JarvisDispatcher.IsReadTool("capture_screen"));
            Assert.IsFalse(JarvisDispatcher.IsReadTool("list_dir"), "이름/메타 조회는 본문 읽기가 아니다");
            Assert.IsTrue(JarvisDispatcher.IsExportTool("open_url"));
            Assert.IsTrue(JarvisDispatcher.IsExportTool("ping"));
            Assert.IsFalse(JarvisDispatcher.IsExportTool("get_network_status"), "로컬 상태 조회는 반출이 아니다");
        }

        [Test]
        public void NoJournal_StillWorks()
        {
            _reg.Register(new FakeTool { Name = "rev", Category = "file", Run = a => ToolOutcome.Success("ok").WithUndo("d", () => Task.FromResult(ToolOutcome.Success("r"))) });
            Assert.IsTrue(Run(() => _d.HandleAsync(Req("rev"), CancellationToken.None)).ok);
        }

        [Test]
        public void NotImplemented_WhenToolMissing()
        {
            var r = Run(() => _d.HandleAsync(Req("no_such"), CancellationToken.None));
            Assert.IsFalse(r.ok); Assert.AreEqual("not_implemented", r.error); Assert.AreEqual("c1", r.call_id);
            Assert.AreEqual(1, _log.Count);
        }

        [Test]
        public void JarvisDisabled_BlocksBeforeRun()
        {
            int ran = 0;
            _reg.Register(new FakeTool { Name = "t", Run = a => { ran++; return ToolOutcome.Success("x"); } });
            _host.Settings.enabled = false;
            var r = Run(() => _d.HandleAsync(Req("t"), CancellationToken.None));
            Assert.IsFalse(r.ok); Assert.AreEqual("jarvis_disabled", r.error); Assert.AreEqual(0, ran);
        }

        [Test]
        public void CategoryDisabled_BlocksBeforeRun()
        {
            int ran = 0;
            _reg.Register(new FakeTool { Name = "t", Category = "shell", Run = a => { ran++; return ToolOutcome.Success("x"); } });
            var r = Run(() => _d.HandleAsync(Req("t"), CancellationToken.None));
            Assert.AreEqual("category_disabled", r.error); Assert.AreEqual(0, ran);
        }

        [Test]
        public void SafeTool_RunsWithoutConfirm_AndReturnsOutput()
        {
            _reg.Register(new FakeTool { Name = "t" });
            var r = Run(() => _d.HandleAsync(Req("t", "{\"x\":\"1\"}"), CancellationToken.None));
            Assert.IsTrue(r.ok); Assert.AreEqual("ran 1", r.output); Assert.AreEqual(0, _host.Confirms.Count);
            StringAssert.Contains("[JARVIS] t", _host.Logs[0]);
            // 도구 자체는 스레드풀에서 돌았지만(NeedsMainThread=false), 로그 꼬리(ExecutionLog.Add·host.Log)는
            // 메인스레드로 마샬링돼야 한다 — RunOnMainAsync가 최소 1번은 불려야 한다.
            Assert.IsTrue(_host.MainCalls >= 1);
        }

        [Test]
        public void ConfirmTool_AsksHost_DeniedReturnsDeniedByUser()
        {
            _reg.Register(new FakeTool { Name = "t", Group = "recycle" });
            _host.ConfirmAnswer = false;
            var r = Run(() => _d.HandleAsync(Req("t"), CancellationToken.None));
            Assert.IsFalse(r.ok); Assert.AreEqual("denied_by_user", r.error);
            Assert.AreEqual(1, _host.Confirms.Count); Assert.AreEqual("t", _host.Confirms[0].ToolName);
            Assert.AreEqual(30, _host.Confirms[0].WaitSec);
        }

        [Test]
        public void ConfirmTool_Timeout_ReturnsConfirmTimeout()
        {
            // 대답이 없어 저절로 닫힌 경우는 '거부'와 구분해야 서버가 다르게 이어 말할 수 있다.
            _reg.Register(new FakeTool { Name = "t", Group = "recycle" });
            _host.ConfirmTimeout = true;
            var r = Run(() => _d.HandleAsync(Req("t"), CancellationToken.None));
            Assert.IsFalse(r.ok); Assert.AreEqual("confirm_timeout", r.error);
            Assert.AreEqual(1, _host.Confirms.Count); Assert.IsTrue(_host.Confirms[0].TimedOut);
        }

        [Test]
        public void ServerConfirm_WithMasterOff_DoesNotAsk()
        {
            _reg.Register(new FakeTool { Name = "t" });
            _host.Settings.confirmMaster = false;
            var r = Run(() => _d.HandleAsync(Req("t", risk: "confirm"), CancellationToken.None));
            Assert.IsTrue(r.ok); Assert.AreEqual(0, _host.Confirms.Count);
        }

        [Test]
        public void ShellScript_GoesToConfirmDetail()
        {
            _reg.Register(new FakeTool { Name = "run_powershell", Category = "shell", Group = "powershell" });
            _host.Settings.allowShell = true;
            Run(() => _d.HandleAsync(Req("run_powershell", "{\"script\":\"Get-Process | Sort CPU\"}"), CancellationToken.None));
            Assert.AreEqual("Get-Process | Sort CPU", _host.Confirms[0].Detail);
        }

        [Test]
        public void MainThreadTool_UsesHostMainThread()
        {
            _reg.Register(new FakeTool { Name = "t", NeedsMainThread = true });
            Run(() => _d.HandleAsync(Req("t"), CancellationToken.None));
            // 도구 실행(NeedsMainThread) 1번 + 로그 꼬리 마샬링 1번 = 2번.
            Assert.AreEqual(2, _host.MainCalls);
        }

        [Test]
        public void ToolException_BecomesError()
        {
            _reg.Register(new FakeTool { Name = "t", Run = a => throw new InvalidOperationException("boom") });
            var r = Run(() => _d.HandleAsync(Req("t"), CancellationToken.None));
            Assert.IsFalse(r.ok); StringAssert.Contains("boom", r.error);
        }

        [Test]
        public void Timeout_ReturnsTimeoutError()
        {
            _reg.Register(new FakeTool { Name = "t", Delay = 2000 });
            _d.TimeoutOverrideMs = 50;
            var r = Run(() => _d.HandleAsync(Req("t"), CancellationToken.None));
            Assert.IsFalse(r.ok); Assert.AreEqual("timeout", r.error);
        }

        [Test]
        public void Cancellation_ReturnsSuperseded()
        {
            _reg.Register(new FakeTool { Name = "t", Delay = 2000 });
            var cts = new CancellationTokenSource();
            var task = Task.Run(() => _d.HandleAsync(Req("t"), cts.Token));
            cts.Cancel();
            var r = task.GetAwaiter().GetResult();
            Assert.IsFalse(r.ok); Assert.AreEqual("superseded", r.error);
        }

        [Test]
        public void Output_IsTruncated()
        {
            _reg.Register(new FakeTool { Name = "t", Run = a => ToolOutcome.Success(new string('y', 9000)) });
            var r = Run(() => _d.HandleAsync(Req("t"), CancellationToken.None));
            Assert.AreEqual(ToolResultPayload.MaxOutputChars, r.output.Length);
            StringAssert.EndsWith("…", r.output);
        }

        [Test]
        public void RiskGroupException_IsTreatedAsConfirm()
        {
            _reg.Register(new ThrowingRiskTool());
            var r = Run(() => _d.HandleAsync(Req("throwing"), CancellationToken.None));
            Assert.IsTrue(r.ok);
            // fail-closed: RiskGroup()이 죽으면 "unknown" 그룹으로 취급 → 마스터 확인 ON이면 한 번 물어야 한다.
            Assert.AreEqual(1, _host.Confirms.Count);
        }

        [Test]
        public void RiskGroupException_WithConfirmMasterOff_StillRunsWithoutAsking()
        {
            _host.Settings.confirmMaster = false;
            _reg.Register(new ThrowingRiskTool());
            var r = Run(() => _d.HandleAsync(Req("throwing"), CancellationToken.None));
            Assert.IsTrue(r.ok);
            Assert.AreEqual(0, _host.Confirms.Count);
        }

        sealed class ThrowingRiskTool : IJarvisTool
        {
            public string Name => "throwing"; public string Category => "app"; public bool NeedsMainThread => false;
            public string RiskGroup(ToolArgs args) => throw new Exception("risk boom");
            public Task<ToolOutcome> RunAsync(ToolArgs a, IJarvisHost h, CancellationToken ct) => Task.FromResult(ToolOutcome.Success("ok"));
        }

        [Test]
        public void Summarize_IsBoundedEvenWithHugeKeyAndValue()
        {
            var huge = new string('k', 10000);
            var d = new Dictionary<string, object> { { huge, new string('v', 10000) } };
            var summary = JarvisDispatcher.Summarize(new ToolArgs(d));
            Assert.LessOrEqual(summary.Length, 121);
        }

        [Test]
        public void ShowInLog_False_SuppressesHostLog_ButKeepsExecutionLog()
        {
            _reg.Register(new FakeTool { Name = "t" });
            _host.Settings.showInLog = false;
            var r = Run(() => _d.HandleAsync(Req("t"), CancellationToken.None));
            Assert.IsTrue(r.ok);
            Assert.AreEqual(0, _host.Logs.Count);
            Assert.AreEqual(1, _log.Count);
        }

        [Test]
        public void ExecutionLog_KeepsLastN_NewestFirst()
        {
            var log = new JarvisExecutionLog(3);
            for (int i = 0; i < 5; i++) log.Add(new JarvisExecutionEntry { Tool = "t" + i, Ok = true, Summary = "", ElapsedMs = i });
            Assert.AreEqual(3, log.Count);
            Assert.AreEqual("t4", log.Entries[0].Tool);
            Assert.AreEqual("t2", log.Entries[2].Tool);
            log.Clear(); Assert.AreEqual(0, log.Count);
        }

        [Test]
        public void ExecutionLog_Add_Null_IsNoOp()
        {
            var log = new JarvisExecutionLog(3);
            Assert.DoesNotThrow(() => log.Add(null));
            Assert.AreEqual(0, log.Count);
        }

        [Test]
        public void ToolRegistry_RegisterAll_Null_IsNoOp()
        {
            var reg = new JarvisToolRegistry();
            Assert.DoesNotThrow(() => reg.RegisterAll(null));
            Assert.AreEqual(0, reg.Count);
        }
    }
}
