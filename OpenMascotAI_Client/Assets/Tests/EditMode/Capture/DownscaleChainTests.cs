using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Capture.Sampling;

namespace OpenMascotAI.Capture.Sampling.Tests
{
    /// <summary>GPU 축소(Capture/TextureScaler)의 단계 계획과 임시 자원 반환 — 순수 부분(K4 검토).</summary>
    public class DownscaleChainTests
    {
        [Test]
        public void Plan_HalvesWhileAboveTarget_ThenFitsTarget()
        {
            CollectionAssert.AreEqual(new[] { (1920, 1080), (1280, 720) }, DownscaleChain.Plan(3840, 2160, 1280, 720));
            CollectionAssert.AreEqual(new[] { (4096, 4096), (2048, 2048), (1024, 1024), (1000, 1000) }, DownscaleChain.Plan(8192, 8192, 1000, 1000));
        }

        [Test]
        public void Plan_ExactHalf_HasNoSameSizeCopy()
        {
            // 반으로 줄인 크기가 목표와 같으면 같은 크기 복사를 덧붙이지 않는다.
            CollectionAssert.AreEqual(new[] { (1920, 1080) }, DownscaleChain.Plan(3840, 2160, 1920, 1080));
            CollectionAssert.AreEqual(new[] { (960, 540), (480, 270) }, DownscaleChain.Plan(1920, 1080, 480, 270));
        }

        [Test]
        public void Plan_SmallShrink_IsOneStep()
        {
            CollectionAssert.AreEqual(new[] { (1999, 999) }, DownscaleChain.Plan(2000, 1000, 1999, 999));
        }

        [Test]
        public void Plan_NoShrinkOrBadSize_IsEmpty()
        {
            Assert.AreEqual(0, DownscaleChain.Plan(100, 100, 100, 100).Count, "같은 크기");
            Assert.AreEqual(0, DownscaleChain.Plan(100, 100, 200, 50).Count, "확대는 하지 않는다");
            Assert.AreEqual(0, DownscaleChain.Plan(0, 100, 50, 50).Count);
            Assert.AreEqual(0, DownscaleChain.Plan(100, 100, 0, 50).Count);
        }

        /// <summary>임시 RenderTexture 대신 쓰는 가짜 자원 — 크기와 반환 여부만 기록한다.</summary>
        sealed class Res
        {
            public int W, H;
            public bool Released;
        }

        [Test]
        public void Run_ReleasesIntermediates_ReturnsLastTarget()
        {
            var acquired = new List<Res>();
            var blits = new List<(Res from, Res to)>();
            var last = DownscaleChain.Run(DownscaleChain.Plan(3840, 2160, 1280, 720),
                (w, h) => { var r = new Res { W = w, H = h }; acquired.Add(r); return r; },
                (from, to) => blits.Add((from, to)),
                r => r.Released = true);
            Assert.AreEqual(2, acquired.Count);
            Assert.AreSame(acquired[1], last);
            Assert.AreEqual(1280, last.W); Assert.AreEqual(720, last.H);
            Assert.IsNull(blits[0].from, "첫 단계는 원본(null)에서 복사");
            Assert.AreSame(acquired[0], blits[1].from);
            Assert.IsTrue(acquired[0].Released, "중간 단계는 다음 단계 뒤 반환");
            Assert.IsFalse(last.Released, "마지막 대상은 호출자가 읽고 반환");
        }

        [Test]
        public void Run_BlitThrows_ReleasesEverythingAcquired()
        {
            // 복사 중 예외가 나도 임시 자원이 새지 않아야 한다(K4 검토).
            var acquired = new List<Res>();
            int step = 0;
            Assert.Throws<InvalidOperationException>(() => DownscaleChain.Run(DownscaleChain.Plan(8192, 8192, 1000, 1000),
                (w, h) => { var r = new Res { W = w, H = h }; acquired.Add(r); return r; },
                (from, to) => { if (++step == 2) throw new InvalidOperationException("blit"); },
                r => r.Released = true));
            Assert.AreEqual(2, acquired.Count);
            Assert.IsTrue(acquired.TrueForAll(r => r.Released), "예외 시점까지 얻은 자원(현재 대상 포함) 전부 반환");
        }

        [Test]
        public void Run_AcquireThrows_ReleasesPreviousStep()
        {
            var acquired = new List<Res>();
            Assert.Throws<InvalidOperationException>(() => DownscaleChain.Run(DownscaleChain.Plan(3840, 2160, 1280, 720),
                (w, h) => { if (acquired.Count == 1) throw new InvalidOperationException("acquire"); var r = new Res { W = w, H = h }; acquired.Add(r); return r; },
                (from, to) => { },
                r => r.Released = true));
            Assert.AreEqual(1, acquired.Count);
            Assert.IsTrue(acquired[0].Released);
        }

        [Test]
        public void Run_NoSteps_ReturnsNull_AcquiresNothing()
        {
            int acquires = 0;
            var last = DownscaleChain.Run(DownscaleChain.Plan(100, 100, 100, 100),
                (w, h) => { acquires++; return new Res(); }, (from, to) => { }, r => r.Released = true);
            Assert.IsNull(last);
            Assert.AreEqual(0, acquires);
        }
    }
}
