using NUnit.Framework;
using OpenMascotAI.Audio;

namespace OpenMascotAI.Audio.Tests
{
    /// <summary>
    /// MicStallWatch — 녹음 중 마이크가 멈췄는지(장치 분리·시작 실패) 판정하는 순수 규칙(D30).
    /// 헤드셋을 뽑아도 상태등이 "듣는 중"에 머물던 결함: 녹음 위치가 더 나아가지 않거나 장치가 녹음을 멈췄으면 알려야 한다.
    /// </summary>
    public class MicStallWatchTests
    {
        [Test]
        public void Advancing_IsOk()
        {
            var w = new MicStallWatch();
            w.Start(0.0, 0);
            Assert.AreEqual(MicHealth.Ok, w.Observe(1.0, deviceRecording: true, position: 16000));
            Assert.AreEqual(MicHealth.Ok, w.Observe(2.0, true, 32000));
            Assert.AreEqual(MicHealth.Ok, w.Observe(3.0, true, 48000));
        }

        [Test]
        public void PositionFrozen_AfterAdvancing_IsLost()
        {
            var w = new MicStallWatch();
            w.Start(0.0, 0);
            Assert.AreEqual(MicHealth.Ok, w.Observe(1.0, true, 16000));
            Assert.AreEqual(MicHealth.Ok, w.Observe(2.0, true, 16000), "1초 멈춤은 아직 판정하지 않는다");
            Assert.AreEqual(MicHealth.Ok, w.Observe(3.0, true, 16000));
            Assert.AreEqual(MicHealth.Lost, w.Observe(3.6, true, 16000), "마지막 전진 뒤 StallSec 이상 멈추면 끊김");
        }

        [Test]
        public void NeverAdvanced_IsNeverStarted_OnlyAfterFirstSampleGrace()
        {
            // 장치가 막혀(권한 거부 등) 시작은 됐는데 소리가 한 번도 들어오지 않은 경우 — 끊김이 아니라 "열 수 없다"로 안내한다.
            // 첫 소리까지는 정지 판정(2.5초)이 아니라 따로 둔 유예(8초)를 기다린다(K3 검토).
            var w = new MicStallWatch();
            w.Start(10.0, 0);
            for (double t = 11.0; t < 18.0; t += 1.0)
                Assert.AreEqual(MicHealth.Ok, w.Observe(t, true, 0), "유예 안에서는 판정하지 않는다: " + t);
            Assert.AreEqual(MicHealth.NeverStarted, w.Observe(10.0 + MicStallWatch.FirstSampleGraceSec, true, 0));
        }

        [Test]
        public void SlowFirstSample_LikeBluetoothHeadset_IsOk()
        {
            // 블루투스 헤드셋(HFP 전환)·잠든 USB 장치는 첫 샘플까지 몇 초 걸린다 — 정상 장치를 "열 수 없다"로 끄면 안 된다(K3 검토).
            var w = new MicStallWatch();
            w.Start(0.0, 0);
            for (double t = 1.0; t <= 7.0; t += 1.0) Assert.AreEqual(MicHealth.Ok, w.Observe(t, true, 0));
            Assert.AreEqual(MicHealth.Ok, w.Observe(7.5, true, 16000), "7.5초 만에 들어오기 시작");
            Assert.AreEqual(MicHealth.Ok, w.Observe(9.0, true, 16000));
            Assert.AreEqual(MicHealth.Lost, w.Observe(10.0, true, 16000), "들어오기 시작한 뒤부터는 2.5초 정지로 끊김");
        }

        [Test]
        public void FirstSampleGrace_IsSeparateAndLongerThanStall()
        {
            Assert.AreEqual(8.0, MicStallWatch.FirstSampleGraceSec);
            Assert.Greater(MicStallWatch.FirstSampleGraceSec, MicStallWatch.StallSec);
        }

        [Test]
        public void DeviceStoppedRecording_IsLostImmediately()
        {
            var w = new MicStallWatch();
            w.Start(0.0, 0);
            Assert.AreEqual(MicHealth.Ok, w.Observe(1.0, true, 16000));
            Assert.AreEqual(MicHealth.Lost, w.Observe(2.0, deviceRecording: false, position: 32000), "장치가 녹음을 멈췄다");
        }

        [Test]
        public void DeviceStoppedBeforeAnySound_IsNeverStarted_AfterGrace()
        {
            // 첫 소리 전의 "녹음 아님"도 유예 뒤에 판정한다 — 장치 전환 중 잠깐 녹음이 아닌 것으로 보일 수 있다.
            var w = new MicStallWatch();
            w.Start(0.0, 0);
            Assert.AreEqual(MicHealth.Ok, w.Observe(1.0, deviceRecording: false, position: 0));
            Assert.AreEqual(MicHealth.Ok, w.Observe(5.0, deviceRecording: false, position: 0));
            Assert.AreEqual(MicHealth.NeverStarted, w.Observe(MicStallWatch.FirstSampleGraceSec, deviceRecording: false, position: 0));
        }

        [Test]
        public void Reports_OnlyOnce_UntilRestarted()
        {
            var w = new MicStallWatch();
            w.Start(0.0, 0);
            w.Observe(1.0, true, 100);
            Assert.AreEqual(MicHealth.Lost, w.Observe(4.0, true, 100));
            Assert.AreEqual(MicHealth.Ok, w.Observe(5.0, true, 100), "한 번 알린 뒤에는 다시 알리지 않는다");
            w.Start(10.0, 0);
            w.Observe(11.0, true, 100);
            Assert.AreEqual(MicHealth.Lost, w.Observe(14.0, true, 100), "다시 시작하면 다시 본다");
        }

        [Test]
        public void RingWrap_CountsAsAdvance()
        {
            // 링버퍼가 한 바퀴 돌아 위치가 줄어도 전진이다(위치가 달라졌다).
            var w = new MicStallWatch();
            w.Start(0.0, 0);
            Assert.AreEqual(MicHealth.Ok, w.Observe(1.0, true, 959000));
            Assert.AreEqual(MicHealth.Ok, w.Observe(2.0, true, 15000));
            Assert.AreEqual(MicHealth.Ok, w.Observe(3.0, true, 31000));
        }

        [Test]
        public void LongMainThreadHitch_WithAdvance_IsOk()
        {
            // 메인 스레드가 오래 막혀도(모달 대화상자 등) 그동안 장치는 녹음한다 — 다음 확인 때 위치가 달라져 있으면 정상.
            var w = new MicStallWatch();
            w.Start(0.0, 0);
            w.Observe(1.0, true, 16000);
            Assert.AreEqual(MicHealth.Ok, w.Observe(30.0, true, 480000));
        }

        [Test]
        public void NegativePosition_IsNotAnAdvance()
        {
            var w = new MicStallWatch();
            w.Start(0.0, 0);
            w.Observe(1.0, true, 16000);
            Assert.AreEqual(MicHealth.Ok, w.Observe(2.0, true, -1));
            Assert.AreEqual(MicHealth.Lost, w.Observe(3.6, true, -1));
        }

        [Test]
        public void DueForCheck_EveryInterval()
        {
            var w = new MicStallWatch();
            w.Start(0.0, 0);
            Assert.IsFalse(w.DueForCheck(0.5));
            Assert.IsTrue(w.DueForCheck(MicStallWatch.CheckIntervalSec));
            w.Observe(1.0, true, 10);
            Assert.IsFalse(w.DueForCheck(1.5));
            Assert.IsTrue(w.DueForCheck(2.0));
        }

        [Test]
        public void NotStarted_IsAlwaysOk()
        {
            var w = new MicStallWatch();
            Assert.IsFalse(w.DueForCheck(100.0), "Start 전에는 확인하지 않는다");
            Assert.AreEqual(MicHealth.Ok, w.Observe(100.0, false, 0));
        }
    }
}
