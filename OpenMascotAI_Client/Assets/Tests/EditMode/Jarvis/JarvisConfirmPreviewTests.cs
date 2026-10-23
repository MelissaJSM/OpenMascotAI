// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Jarvis/JarvisConfirmPreviewTests.cs
// 자비스 확인 창 미리보기(-jarvisconfirmpreview — 설명서 그림 jarvis-confirm.png 무인 촬영, 캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획)의 요청 — 실제 전원 동작 확인과 같은 글·그룹·버튼 수.
// EN: The -jarvisconfirmpreview request matches the dispatcher's power "sleep" confirm (text, group, no "don't ask again").
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tests
{
    public class JarvisConfirmPreviewTests
    {
        [Test]
        public void PowerSleep_IsTheSameRequestTheDispatcherBuilds()
        {
            var req = JarvisConfirmPreview.PowerSleep(30, confirmRemember: true);
            Assert.That(req.ToolName, Is.EqualTo("power"));
            Assert.That(req.Title, Is.EqualTo("정말 할까요?"));
            Assert.That(req.Message, Is.EqualTo("컴퓨터를 절전 모드로 바꿀까요?"), "C8 결정 G5 — 원시 값('sleep')이 아니라 사람 말");
            Assert.That(req.Message, Is.EqualTo(JarvisDispatcher.BuildConfirmMessage("power", new ToolArgs(new System.Collections.Generic.Dictionary<string, object> { ["action"] = "sleep" }), JarvisRiskGroups.Power)));
            Assert.That(req.Group, Is.EqualTo(JarvisRiskGroups.Power));
            Assert.That(req.WaitSec, Is.EqualTo(30));
            Assert.That(req.Detail, Is.Null);
        }

        [Test]
        public void PowerSleep_NeverOffersDontAskAgain()
        {
            // 전원 동작은 기억하지 않는다(JarvisConfirmAllow.CanRememberGroup) — 설정이 켜져 있어도 [아니오]·[네] 두 버튼
            Assert.That(JarvisConfirmPreview.PowerSleep(30, confirmRemember: true).CanRemember, Is.False);
            Assert.That(JarvisConfirmPreview.PowerSleep(45, confirmRemember: false).CanRemember, Is.False);
        }
    }
}
