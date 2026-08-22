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
    }
}
