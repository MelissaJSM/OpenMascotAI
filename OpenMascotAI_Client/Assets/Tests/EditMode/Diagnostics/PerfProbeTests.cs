using NUnit.Framework;
using OpenMascotAI.Diagnostics;

namespace OpenMascotAI.Diagnostics.Tests
{
    public class PerfProbeTests
    {
        [Test] public void IdleWindow_AveragesFrameAndAlloc()
        {
            var w = new PerfProbe.IdleWindow();
            w.AddFrame(frameMs: 10, allocBytes: 0); w.AddFrame(20, 1024); w.AddFrame(30, 0);
            Assert.That(w.Frames, Is.EqualTo(3));
            Assert.That(w.AvgFrameMs, Is.EqualTo(20).Within(0.001));
            Assert.That(w.MaxFrameMs, Is.EqualTo(30));
            Assert.That(w.AllocBytesPerFrame, Is.EqualTo(1024.0 / 3).Within(0.001));
            Assert.That(w.FramesWithAlloc, Is.EqualTo(1));
        }

        [Test] public void CpuPercent_FromProcessorTimeDelta()
            => Assert.That(PerfProbe.CpuPercent(cpuMsDelta: 500, wallMsDelta: 1000, processorCount: 8), Is.EqualTo(6.25).Within(0.001));

        [Test] public void Stages_RecordOrderedDurations()
        {
            var s = new PerfProbe.StageTimeline("startup");
            s.Mark("intro", 100); s.Mark("health", 350); s.Mark("main", 900);
            Assert.That(s.Render(), Is.EqualTo("startup: intro +100ms | health +250ms | main +550ms | total 900ms"));
        }

        [Test] public void CaptureSample_RendersStages()
        {
            var c = new PerfProbe.CaptureSample { GrabMs = 12.5, ConvertMs = 3.2, EncodeMs = 4.1, UploadMs = 30, MainThreadMs = 7.3, Bytes = 12345, AllocBytes = 16777216 };
            Assert.That(PerfProbe.RenderCapture(c),
                Is.EqualTo("capture: grab 12.5ms · convert 3.2ms · encode 4.1ms · upload 30.0ms · main-thread 7.3ms · jpeg 12.1KB · alloc 16.0MB · encode@main"));
        }

        [Test] public void CaptureSample_RendersEncodeThread()
        {
            var c = new PerfProbe.CaptureSample { EncodeOnWorker = true };
            Assert.That(PerfProbe.RenderCapture(c), Does.EndWith(" · encode@worker"));
            c.EncodeOnWorker = false;
            Assert.That(PerfProbe.RenderCapture(c), Does.EndWith(" · encode@main"));
        }
    }
}
