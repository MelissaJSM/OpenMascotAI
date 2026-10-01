// ──────────────────────────────────────────────────────────────────────────────
// Audio/MicStallWatch.cs
// 녹음 중인 마이크가 멈췄는지 판정하는 순수 규칙 — 소리가 들어오기 시작한 뒤 장치가 녹음을 멈췄거나 녹음 위치가 StallSec 넘게
// 나아가지 않으면 끊김(Lost), 첫 소리가 FirstSampleGraceSec 안에 오지 않으면 시작 실패(NeverStarted)로 한 번 알린다(D30·K3 검토).
// MicrophoneRecord.Update가 1초마다 Observe를 부른다.
// EN: Pure stall detector for a recording microphone — reports Lost (device unplugged / stopped) or NeverStarted
//     (no samples within a separate first-sample grace) once when the device stops recording or the ring position stops advancing.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Audio
{
    /// <summary>녹음 중인 마이크의 상태 판정 결과.</summary>
    public enum MicHealth
    {
        /// <summary>정상(또는 아직 판정할 때가 아님).</summary>
        Ok,
        /// <summary>소리가 들어오다가 끊겼다 — 장치 분리 등.</summary>
        Lost,
        /// <summary>녹음은 시작됐지만 소리가 한 번도 들어오지 않았다 — 장치가 막혔거나(권한) 열리지 않았다.</summary>
        NeverStarted,
    }

    /// <summary>
    /// 마이크 멈춤 감시(순수). 헤드셋을 뽑아도 Unity는 예외 없이 녹음 위치만 멈추거나 녹음을 끝내 버려, 상태등은 "듣는 중"인데
    /// 무음이었다(D30). 호출부는 CheckIntervalSec마다 장치의 녹음 여부와 위치를 넘기고, Ok가 아니면 녹음을 멈추고 안내한다.
    /// 첫 소리 전에는 StallSec이 아니라 FirstSampleGraceSec을 기다린다 — 블루투스 헤드셋(HFP 전환)·잠든 USB 장치는 첫 샘플까지
    /// 1~3초 이상 걸려, 2.5초로 보면 정상 장치를 "열 수 없다"로 껐다(K3 검토). 그 사이에는 장치가 녹음 중이 아닌 것으로 보여도 기다린다.
    /// 한 번 알린 뒤에는 Start로 다시 시작하기 전까지 Ok만 돌려준다(같은 끊김을 두 번 알리지 않는다). 시각 단위는 초.
    /// </summary>
    public sealed class MicStallWatch
    {
        /// <summary>장치 상태를 확인하는 간격(초).</summary>
        public const double CheckIntervalSec = 1.0;
        /// <summary>녹음 위치가 이만큼(초) 나아가지 않으면 멈춘 것으로 본다 — 확인 간격 두세 번.</summary>
        public const double StallSec = 2.5;
        /// <summary>첫 소리를 기다리는 유예(초) — 블루투스 헤드셋(HFP 전환)·잠든 USB 장치는 첫 샘플까지 몇 초 걸린다.</summary>
        public const double FirstSampleGraceSec = 8.0;

        bool _running;        // Start 뒤, 알리기 전
        bool _everAdvanced;   // 소리가 한 번이라도 들어왔다(위치가 바뀌었다)
        double _startedAt;    // Start 시각 — 첫 소리 유예의 기준
        int _lastPos;         // 마지막으로 본 녹음 위치
        double _lastAdvance;  // 위치가 마지막으로 바뀐 시각
        double _lastCheck;    // 마지막 확인 시각

        /// <summary>녹음을 시작했다 — 감시를 처음부터 다시 한다. position = 시작 직후 녹음 위치(보통 0).</summary>
        public void Start(double now, int position)
        {
            _running = true;
            _everAdvanced = false;
            _startedAt = now;
            _lastPos = position;
            _lastAdvance = now;
            _lastCheck = now;
        }

        /// <summary>확인할 때가 됐는가 — 감시 중이고 마지막 확인 뒤 CheckIntervalSec이 지났을 때.</summary>
        public bool DueForCheck(double now) => _running && now - _lastCheck >= CheckIntervalSec;

        /// <summary>
        /// 한 번 확인한다. deviceRecording = 장치가 아직 녹음 중인가(Microphone.IsRecording), position = 지금 녹음 위치(음수는 위치 없음).
        /// 첫 소리 전: Start 뒤 FirstSampleGraceSec이 지나도록 위치가 그대로면 NeverStarted(녹음 여부와 관계없이 유예를 다 기다린다).
        /// 소리가 들어온 뒤: 장치가 녹음을 멈췄거나 위치가 StallSec 넘게 그대로면 Lost. 어느 쪽이든 한 번만 돌려준다.
        /// </summary>
        public MicHealth Observe(double now, bool deviceRecording, int position)
        {
            if (!_running) return MicHealth.Ok;
            _lastCheck = now;
            if (deviceRecording && position >= 0 && position != _lastPos)
            {
                _lastPos = position;
                _lastAdvance = now;
                _everAdvanced = true;
                return MicHealth.Ok;
            }
            if (!_everAdvanced) return now - _startedAt >= FirstSampleGraceSec ? Report() : MicHealth.Ok;
            if (!deviceRecording) return Report();
            return now - _lastAdvance >= StallSec ? Report() : MicHealth.Ok;
        }

        /// <summary>감시를 멈추고(다음 Start까지 Ok) 소리가 들어온 적이 있었는지에 따라 결과를 고른다.</summary>
        MicHealth Report()
        {
            _running = false;
            return _everAdvanced ? MicHealth.Lost : MicHealth.NeverStarted;
        }
    }
}
