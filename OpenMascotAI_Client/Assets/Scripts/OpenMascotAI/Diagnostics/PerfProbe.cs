using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace OpenMascotAI.Diagnostics
{
    /// <summary>성능 측정 누적기 — 디버그 탭 '측정 모드'가 채우고 렌더한다. 엔진 비의존(EditMode 테스트).
    /// 런타임 계측점(IntroFlowController·CharacterLoader/Host·DesktopObserver·ServerClient)은 아래 정적 슬롯에 쓰고,
    /// 디버그 탭은 정지 시점에 그것을 읽어 결과 블록을 만든다. 숫자 포맷은 InvariantCulture(로캘 무관).</summary>
    public static class PerfProbe
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>유휴 창 — 프레임 시간·프레임당 관리 힙 할당 누적.</summary>
        public sealed class IdleWindow
        {
            public int Frames { get; private set; }
            public double SumFrameMs { get; private set; }
            public double MaxFrameMs { get; private set; }
            public long SumAllocBytes { get; private set; }
            public int FramesWithAlloc { get; private set; }
            public double AvgFrameMs => Frames == 0 ? 0 : SumFrameMs / Frames;
            public double AllocBytesPerFrame => Frames == 0 ? 0 : (double)SumAllocBytes / Frames;

            public void AddFrame(double frameMs, long allocBytes)
            {
                Frames++;
                SumFrameMs += frameMs;
                if (frameMs > MaxFrameMs) MaxFrameMs = frameMs;
                if (allocBytes > 0) { SumAllocBytes += allocBytes; FramesWithAlloc++; }
            }

            public void Reset() { Frames = 0; SumFrameMs = 0; MaxFrameMs = 0; SumAllocBytes = 0; FramesWithAlloc = 0; }
        }

        /// <summary>프로세스 CPU 점유율(%) — 전체 코어 기준(8코어에서 1코어 풀 = 12.5%).</summary>
        public static double CpuPercent(double cpuMsDelta, double wallMsDelta, int processorCount)
            => wallMsDelta <= 0 || processorCount <= 0 ? 0 : 100.0 * cpuMsDelta / (wallMsDelta * processorCount);

        /// <summary>단계 타임라인 — Mark(label, 절대 ms)를 순서대로 쌓고 인접 차이를 렌더한다. 스레드 안전.</summary>
        public sealed class StageTimeline
        {
            readonly string _name;
            readonly List<(string label, double atMs)> _marks = new List<(string, double)>();

            public StageTimeline(string name) { _name = name; }

            public void Mark(string label, double atMs) { lock (_marks) _marks.Add((label, atMs)); }

            public int Count { get { lock (_marks) return _marks.Count; } }

            public string Render()
            {
                lock (_marks)
                {
                    var sb = new StringBuilder(_name).Append(": ");
                    double prev = 0;
                    for (int i = 0; i < _marks.Count; i++)
                    {
                        if (i > 0) sb.Append(" | ");
                        sb.Append(_marks[i].label).Append(" +").Append((_marks[i].atMs - prev).ToString("0", Inv)).Append("ms");
                        prev = _marks[i].atMs;
                    }
                    sb.Append(" | total ").Append(prev.ToString("0", Inv)).Append("ms");
                    return sb.ToString();
                }
            }
        }

        /// <summary>캡처 1회 분해. AllocBytes = 그 캡처에서 실제 새로 할당된 바이트(DesktopObserver: 재사용 버퍼 재할당분 + JPG 바이트; 보통은 JPG 바이트만) — 계측점 주석·보고에 의미를 명시한다.</summary>
        public sealed class CaptureSample
        {
            public double GrabMs, ConvertMs, EncodeMs, UploadMs, MainThreadMs;
            public long Bytes, AllocBytes;
            /// <summary>JPG 인코딩이 워커 스레드에서 됐으면 true, 메인 스레드(폴백)면 false — DesktopObserver가 채운다(워커 EncodeArrayToJPG 지원 여부 확인용).</summary>
            public bool EncodeOnWorker;
            /// <summary>업로드 시간 매칭용 — 이 샘플이 가리키는 JPG 바이트 배열(참조 동일성으로 짝을 맞춘다; 렌더에는 쓰지 않음).</summary>
            public object ImageRef;
        }

        public static string RenderCapture(CaptureSample c)
            => string.Format(Inv,
                "capture: grab {0:0.0}ms · convert {1:0.0}ms · encode {2:0.0}ms · upload {3:0.0}ms · main-thread {4:0.0}ms · jpeg {5:0.0}KB · alloc {6:0.0}MB · encode@{7}",
                c.GrabMs, c.ConvertMs, c.EncodeMs, c.UploadMs, c.MainThreadMs, c.Bytes / 1024.0, c.AllocBytes / 1048576.0, c.EncodeOnWorker ? "worker" : "main");

        public static string RenderIdle(IdleWindow w, double cpuPercent, double seconds)
            => string.Format(Inv,
                "idle {0:0}s: cpu {1:0.0}% · frame avg {2:0.00}ms max {3:0.0}ms · alloc {4:0}B/frame ({5}/{6} frames)",
                seconds, cpuPercent, w.AvgFrameMs, w.MaxFrameMs, w.AllocBytesPerFrame, w.FramesWithAlloc, w.Frames);

        // ── 런타임이 채우는 공유 슬롯 ─────────────────────────────────────────
        /// <summary>기동 타임라인 — 절대 ms = 프로세스 기동 기준(Time.realtimeSinceStartup×1000). 씬 전환을 넘어 살아남는다.</summary>
        public static readonly StageTimeline Startup = new StageTimeline("startup");
        /// <summary>가장 최근 캐릭터 로드 타임라인(BeginCharacterLoad가 새로 만든다). 없으면 null.</summary>
        public static StageTimeline LastCharacterLoad;
        /// <summary>가장 최근 캡처 분해(DesktopObserver가 만들고 ServerClient가 UploadMs를 채운다). 없으면 null.</summary>
        public static CaptureSample LastCapture;
        /// <summary>계측점이 남기는 한 줄 — 디버그 탭이 구독해 DebugLog.Verbose로 흘린다.</summary>
        public static event Action<string> Logged;
        public static void Log(string line) => Logged?.Invoke(line);
        /// <summary>구독자(측정 모드)가 있는지 — 이벤트는 외부에서 null 비교가 안 되므로(+=/-=만 허용) 호출부가
        /// 비용이 큰 포맷 문자열을 미리 만들지 않게 이 프로퍼티로 가드한다(A10).</summary>
        public static bool HasListener => Logged != null;

        static readonly Stopwatch LoadClock = new Stopwatch();
        /// <summary>캐릭터 로드 시작 — 새 타임라인 + 상대 시계 리셋. 이후 MarkCharacterLoad는 이 시각 기준 상대 ms를 찍는다.</summary>
        public static void BeginCharacterLoad(string id) { LastCharacterLoad = new StageTimeline("load " + id); LoadClock.Restart(); }
        public static void MarkCharacterLoad(string label) => LastCharacterLoad?.Mark(label, LoadClock.Elapsed.TotalMilliseconds);
    }
}
