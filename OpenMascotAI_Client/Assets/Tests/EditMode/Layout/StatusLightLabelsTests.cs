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
        }

        [Test]
        public void Vad_LabelsEveryReason()
        {
            Assert.AreEqual("음성 입력: 듣는 중", StatusLightLabels.Vad(VadLightReason.Listening));
            Assert.AreEqual("음성 입력: 꺼짐", StatusLightLabels.Vad(VadLightReason.Off));
            Assert.AreEqual("음성 입력: 음성 감지 모델 없음", StatusLightLabels.Vad(VadLightReason.NoModel));
            Assert.AreEqual("음성 입력: 마이크 연결 문제", StatusLightLabels.Vad(VadLightReason.MicFault));
            Assert.AreEqual("음성 입력: 화자 확인 오류", StatusLightLabels.Vad(VadLightReason.SpeakerError));
            Assert.AreEqual("음성 입력: 등록되지 않은 목소리", StatusLightLabels.Vad(VadLightReason.Rejected));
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
