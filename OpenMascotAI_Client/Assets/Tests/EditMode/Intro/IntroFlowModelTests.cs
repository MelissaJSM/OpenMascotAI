using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    public class IntroFlowModelTests
    {
        // ── 단계 전이 ──
        [Test] public void Next_설정로드_다음은_업데이트확인()
            => Assert.AreEqual(IntroStep.UpdateCheck, IntroFlowModel.Next(IntroStep.LoadSettings));

        [Test] public void Next_업데이트확인_다음은_서버헬스()
            => Assert.AreEqual(IntroStep.ServerHealth, IntroFlowModel.Next(IntroStep.UpdateCheck));

        [Test] public void Next_서버헬스_다음은_VAD확보()
            => Assert.AreEqual(IntroStep.VadEnsure, IntroFlowModel.Next(IntroStep.ServerHealth));

        [Test] public void Next_VAD확보_다음은_완료()
            => Assert.AreEqual(IntroStep.Done, IntroFlowModel.Next(IntroStep.VadEnsure));

        // ── 상태 문구 (승인 목업 단일 출처) ──
        [Test] public void StatusText_설정로드()
            => Assert.AreEqual("사용자 설정을 불러오고 있습니다…", IntroFlowModel.StatusText(IntroStep.LoadSettings));

        [Test] public void StatusText_서버헬스()
            => Assert.AreEqual("서버 상태를 확인하고 있습니다…", IntroFlowModel.StatusText(IntroStep.ServerHealth));

        [Test] public void StatusText_VAD확보()
            => Assert.AreEqual("음성 인식에 필요한 파일을 확인하고 있습니다…", IntroFlowModel.StatusText(IntroStep.VadEnsure));

        [Test] public void StatusText_완료()
            => Assert.AreEqual("시작합니다…", IntroFlowModel.StatusText(IntroStep.Done));

        // ── 실패 종류 매핑 ──
        [Test] public void FailureFor_서버헬스_실패는_Server()
            => Assert.AreEqual(IntroFailure.Server, IntroFlowModel.FailureFor(IntroStep.ServerHealth));

        [Test] public void FailureFor_VAD확보_실패는_Download()
            => Assert.AreEqual(IntroFailure.Download, IntroFlowModel.FailureFor(IntroStep.VadEnsure));

        // ── 실패 문구·버튼 (승인 목업 단일 출처) ──
        [Test] public void FailureText_서버()
            => Assert.AreEqual("서버에 연결할 수 없습니다. 서버가 켜져 있는지 확인해 주세요.",
                IntroFlowModel.FailureText(IntroFailure.Server));

        [Test] public void FailureText_다운로드()
            => Assert.AreEqual("VAD 모델을 내려받지 못했습니다. 네트워크 연결을 확인해 주세요.",
                IntroFlowModel.FailureText(IntroFailure.Download));

        [Test] public void ContinueLabel_서버는_그래도시작()
            => Assert.AreEqual("그래도 시작", IntroFlowModel.ContinueLabel(IntroFailure.Server));

        [Test] public void ContinueLabel_다운로드는_음성꺼짐_경고포함()
            => Assert.AreEqual("그래도 시작 (음성 인식 꺼짐)", IntroFlowModel.ContinueLabel(IntroFailure.Download));

        // ── 헬스 URL 조립 (구 IntroHealthCheck·CheckServerHealth와 동일 규칙) ──
        [Test] public void HealthUrl_IP와_포트로_조립()
            => Assert.AreEqual("http://127.0.0.1:8000/health", IntroFlowModel.HealthUrl("127.0.0.1", "8000"));

        [Test] public void HealthUrl_빈_ip포트는_기본_로컬서버로_폴백()
        {
            // 신규 포터블 설치 첫 실행: 설정이 비어 "http://:/health"가 되어 UriFormatException으로 인트로가 멈추던 결함.
            Assert.AreEqual("http://localhost:3545/health", IntroFlowModel.HealthUrl("", ""));
            Assert.AreEqual("http://localhost:3545/health", IntroFlowModel.HealthUrl(null, null));
            Assert.AreEqual("http://10.0.0.2:3545/health", IntroFlowModel.HealthUrl("10.0.0.2", "  "));
            Assert.AreEqual("http://localhost:9000/health", IntroFlowModel.HealthUrl(" ", "9000"));
        }

        [Test] public void HealthUrl_앞뒤공백은_제거()
            => Assert.AreEqual("http://h:1/health", IntroFlowModel.HealthUrl(" h ", " 1 "));

        // ── VAD 경로 조립 (구 MicrophoneRecord.IsExistedVadFind와 동일 규칙) ──
        [Test] public void VadModelPath_streamingAssets_Vad_파일명()
            => Assert.AreEqual(System.IO.Path.Combine("SA", "Vad", "silero_vad.onnx"),
                IntroFlowModel.VadModelPath("SA", "silero_vad.onnx"));

        // ── 업데이트 확인 단계 (2026-08-21) ──
        [Test] public void StatusText_업데이트확인()
            => Assert.AreEqual("업데이트를 확인하고 있습니다…", IntroFlowModel.StatusText(IntroStep.UpdateCheck));

        [Test] public void FailureFor_업데이트확인_실패는_Update()
            => Assert.AreEqual(IntroFailure.Update, IntroFlowModel.FailureFor(IntroStep.UpdateCheck));

        [Test] public void FailureText_업데이트()
            => Assert.AreEqual("업데이트에 실패했습니다. 네트워크 연결을 확인해 주세요.",
                IntroFlowModel.FailureText(IntroFailure.Update));

        [Test] public void ContinueLabel_업데이트는_업데이트없이()
            => Assert.AreEqual("그래도 시작 (업데이트 없이)", IntroFlowModel.ContinueLabel(IntroFailure.Update));

        // ── 폴스루 가지 (품질 리뷰 반영: 종단·기본값 계약 고정) ──
        [Test] public void Next_완료는_완료에_머문다()
            => Assert.AreEqual(IntroStep.Done, IntroFlowModel.Next(IntroStep.Done));

        [Test] public void FailureFor_설정로드는_None()
            => Assert.AreEqual(IntroFailure.None, IntroFlowModel.FailureFor(IntroStep.LoadSettings));

        [Test] public void FailureText_None은_빈문자열()
            => Assert.AreEqual("", IntroFlowModel.FailureText(IntroFailure.None));

        // ── 서버 확인(D21) — 503 warming_up은 "준비 중"으로 기다리고, 연결 실패만 실패 화면 ──

        [Test] public void Health_200은_Ready()
            => Assert.AreEqual(ServerHealthStatus.Ready, IntroFlowModel.ClassifyHealth(200, false, "{\"status\":\"ok\"}"));

        [Test] public void Health_503은_WarmingUp()
            => Assert.AreEqual(ServerHealthStatus.WarmingUp, IntroFlowModel.ClassifyHealth(503, false, "{\"status\":\"warming_up\"}"));

        [Test] public void Health_503_warming_up은_키_공백이_있어도_WarmingUp()
            => Assert.AreEqual(ServerHealthStatus.WarmingUp, IntroFlowModel.ClassifyHealth(503, false, "{ \"status\" : \"warming_up\" }"));

        [Test] public void Health_warming_up은_503에만_적용()
        {
            // K3 검토: 본문 판정은 503에만 — 다른 오류 응답의 본문에 같은 글자가 있어도 준비 중으로 보지 않는다(그 주소의 다른 응답이다).
            Assert.AreEqual(ServerHealthStatus.OtherResponse, IntroFlowModel.ClassifyHealth(500, false, "{\"status\":\"warming_up\"}"));
            Assert.AreEqual(ServerHealthStatus.OtherResponse, IntroFlowModel.ClassifyHealth(502, false, "{\"status\":\"warming_up\"}"));
        }

        [Test] public void Health_200은_본문과_관계없이_Ready()
            => Assert.AreEqual(ServerHealthStatus.Ready, IntroFlowModel.ClassifyHealth(200, false, "{\"status\":\"warming_up\"}"));

        [Test] public void Health_503이어도_status키_warming_up이_아니면_다른_응답()
        {
            // 서버의 503은 {"status":"warming_up"} 하나뿐이다 — 프록시의 "Service Unavailable"·다른 키의 부분 문자열은 준비 중이 아니다.
            Assert.AreEqual(ServerHealthStatus.OtherResponse, IntroFlowModel.ClassifyHealth(503, false, null));
            Assert.AreEqual(ServerHealthStatus.OtherResponse, IntroFlowModel.ClassifyHealth(503, false, "Service Unavailable"));
            Assert.AreEqual(ServerHealthStatus.OtherResponse, IntroFlowModel.ClassifyHealth(503, false, "{\"detail\":\"warming_up\"}"));
            Assert.AreEqual(ServerHealthStatus.OtherResponse, IntroFlowModel.ClassifyHealth(503, false, "{\"status\":\"not_warming_up\"}"));
            Assert.AreEqual(ServerHealthStatus.OtherResponse, IntroFlowModel.ClassifyHealth(503, false, "{\"status\":\"warming_up_done\"}"));
        }

        // ── 접속 코드 거부(보안 S2 2단계) — 서버가 꺼진 것과 따로, 401(틀림)과 429(잠시 막힘)도 따로 알린다(스펙 2026-10-16 character-app-ui §8-2 A1·A2) ──

        [Test] public void Health_401은_AccessDenied_429는_RateLimited()
        {
            Assert.AreEqual(ServerHealthStatus.AccessDenied, IntroFlowModel.ClassifyHealth(401, false, "{\"detail\":\"access token required\"}"));
            Assert.AreEqual(ServerHealthStatus.RateLimited, IntroFlowModel.ClassifyHealth(429, false, "{\"detail\":\"too many failed attempts\"}"));
            Assert.AreEqual(ServerHealthStatus.Failed, IntroFlowModel.ClassifyHealth(401, true, null), "전송 오류면 응답이 없던 것");
            Assert.AreEqual(ServerHealthStatus.OtherResponse, IntroFlowModel.ClassifyHealth(403, false, null), "다른 거부는 그 주소의 다른 응답");
        }

        [Test] public void Health_IsAccessProblem은_401과_429만()
        {
            Assert.IsTrue(IntroFlowModel.IsAccessProblem(ServerHealthStatus.AccessDenied));
            Assert.IsTrue(IntroFlowModel.IsAccessProblem(ServerHealthStatus.RateLimited));
            Assert.IsFalse(IntroFlowModel.IsAccessProblem(ServerHealthStatus.OtherResponse));
            Assert.IsFalse(IntroFlowModel.IsAccessProblem(ServerHealthStatus.Failed));
        }

        // ── 전송 오류 세 갈래(스펙 §8-1 — UnityWebRequest.error 글) ──

        [TestCase("Cannot connect to destination host", ServerHealthStatus.Refused)]
        [TestCase("Connection refused", ServerHealthStatus.Refused)]
        [TestCase("Request timeout", ServerHealthStatus.TimedOut)]
        [TestCase("Operation timed out", ServerHealthStatus.TimedOut)]
        [TestCase("Cannot resolve destination host", ServerHealthStatus.NameNotResolved)]
        [TestCase("Unknown Error", ServerHealthStatus.Failed)]
        [TestCase("", ServerHealthStatus.Failed)]
        [TestCase(null, ServerHealthStatus.Failed)]
        public void Transport_오류글로_가른다(string error, ServerHealthStatus expected)
        {
            Assert.AreEqual(expected, IntroFlowModel.ClassifyTransport(error));
            Assert.AreEqual(expected, IntroFlowModel.ClassifyHealth(0, true, null, error), "전송 오류면 응답 코드와 상관없이 오류 글로");
        }

        [Test] public void Health_전송오류는_응답코드가_있어도_오류글로()
            => Assert.AreEqual(ServerHealthStatus.TimedOut, IntroFlowModel.ClassifyHealth(200, true, "", "Request timeout"));

        [Test] public void IsTransportFailure_응답을_못_받은_갈래만()
        {
            foreach (var s in new[] { ServerHealthStatus.Failed, ServerHealthStatus.Refused, ServerHealthStatus.TimedOut,
                                      ServerHealthStatus.NameNotResolved, ServerHealthStatus.BadAddress })
                Assert.IsTrue(IntroFlowModel.IsTransportFailure(s), s.ToString());
            foreach (var s in new[] { ServerHealthStatus.Ready, ServerHealthStatus.WarmingUp, ServerHealthStatus.AccessDenied,
                                      ServerHealthStatus.RateLimited, ServerHealthStatus.OtherResponse })
                Assert.IsFalse(IntroFlowModel.IsTransportFailure(s), s.ToString());
        }

        [Test] public void HealthProbe_기본값은_실패이고_글은_빈칸()
        {
            Assert.AreEqual(ServerHealthStatus.Failed, default(HealthProbe).Status);
            var p = new HealthProbe(ServerHealthStatus.Refused, null, 0, null);
            Assert.AreEqual("", p.Url);
            Assert.AreEqual("", p.Error);
        }

        [Test] public void FailureText_AccessDenied는_서버탭_접속토큰을_가리킨다()
        {
            var text = IntroFlowModel.FailureText(IntroFailure.AccessDenied);
            StringAssert.Contains("접속 토큰", text);
            StringAssert.Contains("서버 탭", text);
            Assert.AreEqual(text, IntroFlowModel.FailureText(IntroFailure.AccessDenied, DownloadFailureKind.None));
            Assert.AreEqual("그래도 시작", IntroFlowModel.ContinueLabel(IntroFailure.AccessDenied));
        }

        [Test] public void Health_기본값은_Failed()
            => Assert.AreEqual(ServerHealthStatus.Failed, default(ServerHealthStatus), "초기화 안 된 값이 준비됨으로 읽히면 안 된다(K3 검토)");

        [Test] public void Health_연결실패는_Failed_다른_응답은_OtherResponse()
        {
            Assert.AreEqual(ServerHealthStatus.Failed, IntroFlowModel.ClassifyHealth(0, true, null));
            Assert.AreEqual(ServerHealthStatus.OtherResponse, IntroFlowModel.ClassifyHealth(404, false, "not found"));
            Assert.AreEqual(ServerHealthStatus.Failed, IntroFlowModel.ClassifyHealth(0, false, null), "응답 코드 없이 끝남(드묾)은 실패");
        }

        [Test] public void Health_전송오류면_200이어도_Failed()
            => Assert.AreEqual(ServerHealthStatus.Failed, IntroFlowModel.ClassifyHealth(200, true, ""));

        [Test] public void Health_대기_상수()
        {
            Assert.AreEqual(2f, IntroFlowModel.HealthRetryIntervalSec);
            Assert.AreEqual(180f, IntroFlowModel.HealthWarmupMaxSec);
            Assert.AreEqual(30f, IntroFlowModel.AutoContinueSec);
        }

        [Test] public void WarmingUpText_경과초를_보여준다()
            => Assert.AreEqual("서버가 준비 중입니다… 12초", IntroFlowModel.WarmingUpText(12));

        [Test] public void CountdownLabel_남은초를_붙인다()
            => Assert.AreEqual("그래도 시작 (27초)", IntroFlowModel.CountdownLabel("그래도 시작", 27));

        [Test] public void FailureText_서버_준비_시간초과()
            => Assert.AreEqual("서버가 아직 준비 중입니다. 서버 관리 창에서 모델을 불러오고 있는지 확인해 주세요.",
                IntroFlowModel.FailureText(IntroFailure.ServerNotReady));

        [Test] public void ContinueLabel_서버준비_시간초과도_그래도시작()
            => Assert.AreEqual("그래도 시작", IntroFlowModel.ContinueLabel(IntroFailure.ServerNotReady));

        [Test] public void WarmingUpSkipLabel_승인된_그래도시작_재사용()
            // K3 후속: 서버 준비 대기 화면에도 [그래도 시작]을 둔다 — 새 문장 없이 실패 화면의 승인 문구를 그대로 쓴다(G14).
            => Assert.AreEqual(IntroFlowModel.ContinueLabel(IntroFailure.ServerNotReady), IntroFlowModel.WarmingUpSkipLabel);

        // ── 실패 사유별 문구(A8 #17) — 기존 승인 문구는 네트워크 사유로 그대로, 새 사유만 문장을 더한다(G14) ──

        [Test] public void FailureText_네트워크_사유는_기존_문구()
        {
            Assert.AreEqual(IntroFlowModel.FailureText(IntroFailure.Download), IntroFlowModel.FailureText(IntroFailure.Download, DownloadFailureKind.Network));
            Assert.AreEqual(IntroFlowModel.FailureText(IntroFailure.Update), IntroFlowModel.FailureText(IntroFailure.Update, DownloadFailureKind.Network));
            Assert.AreEqual(IntroFlowModel.FailureText(IntroFailure.Server), IntroFlowModel.FailureText(IntroFailure.Server, DownloadFailureKind.WriteDenied), "서버 실패는 사유와 무관");
        }

        [TestCase(DownloadFailureKind.WriteDenied, "VAD 모델을 저장할 수 없습니다. 앱 폴더와 사용자 폴더에 쓸 권한이 있는지 확인해 주세요.")]
        [TestCase(DownloadFailureKind.DiskFull, "디스크 공간이 부족해 VAD 모델을 저장하지 못했습니다. 여유 공간을 확보해 주세요.")]
        [TestCase(DownloadFailureKind.Stalled, "VAD 모델 내려받기가 30초 넘게 멈췄습니다. 네트워크 연결을 확인해 주세요.")]
        [TestCase(DownloadFailureKind.Integrity, "내려받은 VAD 모델 파일이 올바르지 않습니다. 다시 시도해 주세요.")]
        [TestCase(DownloadFailureKind.Other, "VAD 모델을 준비하지 못했습니다. 다시 시도해 주세요.")]
        public void FailureText_다운로드_사유별(DownloadFailureKind kind, string expected)
            => Assert.AreEqual(expected, IntroFlowModel.FailureText(IntroFailure.Download, kind));

        [TestCase(DownloadFailureKind.WriteDenied, "앱 폴더에 쓸 수 없어 업데이트하지 못했습니다. 쓰기 가능한 폴더로 옮기거나 권한을 확인해 주세요.")]
        [TestCase(DownloadFailureKind.DiskFull, "디스크 공간이 부족해 업데이트하지 못했습니다. 여유 공간을 확보해 주세요.")]
        [TestCase(DownloadFailureKind.Stalled, "업데이트 내려받기가 30초 넘게 멈췄습니다. 네트워크 연결을 확인해 주세요.")]
        [TestCase(DownloadFailureKind.Integrity, "내려받은 업데이트 파일이 올바르지 않습니다. 다시 시도해 주세요.")]
        [TestCase(DownloadFailureKind.Other, "업데이트를 적용하지 못했습니다. 다시 시도해 주세요.")]
        public void FailureText_업데이트_사유별(DownloadFailureKind kind, string expected)
            => Assert.AreEqual(expected, IntroFlowModel.FailureText(IntroFailure.Update, kind));

        [Test] public void FailureText_사유없음은_기존_문구()
            => Assert.AreEqual(IntroFlowModel.FailureText(IntroFailure.Download), IntroFlowModel.FailureText(IntroFailure.Download, DownloadFailureKind.None));

        [Test] public void AppFolderNotice_사람이름없이()
        {
            var t = IntroFlowModel.AppFolderNotWritableNotice;
            StringAssert.Contains("앱 폴더", t);
            StringAssert.DoesNotContain("멜리사", t);
            StringAssert.DoesNotContain("루시아", t);
        }
    }
}
