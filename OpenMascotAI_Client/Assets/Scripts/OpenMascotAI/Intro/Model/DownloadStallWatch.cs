// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/DownloadStallWatch.cs
// 다운로드 멈춤 감지(순수) — 받은 바이트가 StallSec 동안 늘지 않으면 멈춘 것으로 본다(D36). 전체 시간 제한은 두지 않는다.
// Server/Downloads/FileDownloadService가 요청마다 Start하고 매 프레임 IsStalled로 묻는다.
// EN: Pure stall detector for downloads — stalled when the received byte count has not grown for StallSec. No overall
//     time limit (large update zips on slow links are fine while bytes keep arriving).
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Intro
{
    /// <summary>받은 바이트 기준 멈춤 감지(순수, 단일 스레드). 시각 단위는 초.</summary>
    public sealed class DownloadStallWatch
    {
        /// <summary>받은 바이트가 이만큼(초) 늘지 않으면 멈춘 것으로 본다.</summary>
        public const double StallSec = 30.0;

        ulong _lastBytes;     // 마지막으로 본 받은 바이트 수
        double _lastGrowth;   // 바이트가 마지막으로 늘어난 시각(시작 시각 포함)

        /// <summary>새 요청을 시작했다 — 바이트 0, 시계를 지금부터.</summary>
        public void Start(double now)
        {
            _lastBytes = 0;
            _lastGrowth = now;
        }

        /// <summary>지금까지 받은 바이트를 보고, 마지막 증가 뒤 StallSec이 지났으면 true.</summary>
        public bool IsStalled(double now, ulong downloadedBytes)
        {
            if (downloadedBytes > _lastBytes)
            {
                _lastBytes = downloadedBytes;
                _lastGrowth = now;
                return false;
            }
            return now - _lastGrowth >= StallSec;
        }
    }
}
