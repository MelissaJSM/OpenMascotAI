using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    /// <summary>"내 목소리만 듣기" 카드 버튼 규칙 — 서버 상태 하나에서 등록/삭제/보정 버튼의 활성·문구를 정한다(스펙 §4-2).</summary>
    public class SpeakerCardButtonsTests
    {
        [Test]
        public void NoServer_AllDisabled()
        {
            var b = SpeakerCardButtons.Derive(null);
            Assert.That(b.Enroll, Is.False);
            Assert.That(b.EnrollLabel, Is.EqualTo(SpeakerCardButtons.LabelEnroll));
            Assert.That(b.Delete, Is.False);
            Assert.That(b.Calibrate, Is.False);
        }

        [Test]
        public void ModelMissing_AllDisabled_ButDeleteAllowedIfEnrolled()
        {
            var b = SpeakerCardButtons.Derive(new SpeakerCardButtons.Status(ready: false, enrolled: false, stale: false));
            Assert.That(b.Enroll, Is.False);
            Assert.That(b.Delete, Is.False);
            Assert.That(b.Calibrate, Is.False);

            // 모델은 없는데 등록 흔적이 남았으면 삭제는 열어 준다(예전 규칙 유지)
            b = SpeakerCardButtons.Derive(new SpeakerCardButtons.Status(ready: false, enrolled: true, stale: false));
            Assert.That(b.Enroll, Is.False);
            Assert.That(b.Delete, Is.True);
            Assert.That(b.Calibrate, Is.False);
        }

        [Test]
        public void NotEnrolled_EnrollOnly()
        {
            var b = SpeakerCardButtons.Derive(new SpeakerCardButtons.Status(ready: true, enrolled: false, stale: false));
            Assert.That(b.Enroll, Is.True);
            Assert.That(b.EnrollLabel, Is.EqualTo(SpeakerCardButtons.LabelEnroll));
            Assert.That(b.Delete, Is.False);
            Assert.That(b.Calibrate, Is.False);
        }

        [Test]
        public void Enrolled_EnrollLockedAsDone()
        {
            var b = SpeakerCardButtons.Derive(new SpeakerCardButtons.Status(ready: true, enrolled: true, stale: false));
            Assert.That(b.Enroll, Is.False, "등록됨이면 실수로 다시 눌러 덮어쓰지 못하게 잠근다");
            Assert.That(b.EnrollLabel, Is.EqualTo(SpeakerCardButtons.LabelDone));
            Assert.That(b.Delete, Is.True);
            Assert.That(b.Calibrate, Is.True);
        }

        [Test]
        public void Stale_ReEnrollOpen_CalibrateClosed()
        {
            var b = SpeakerCardButtons.Derive(new SpeakerCardButtons.Status(ready: true, enrolled: false, stale: true));
            Assert.That(b.Enroll, Is.True);
            Assert.That(b.EnrollLabel, Is.EqualTo(SpeakerCardButtons.LabelReEnroll));
            Assert.That(b.Delete, Is.True);
            Assert.That(b.Calibrate, Is.False);
        }
    }
}
