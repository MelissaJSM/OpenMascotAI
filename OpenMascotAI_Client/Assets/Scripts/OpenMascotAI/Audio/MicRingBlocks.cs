// ──────────────────────────────────────────────────────────────────────────────
// Audio/MicRingBlocks.cs
// 마이크 링버퍼에서 "이번 프레임에 읽을 고정 블록들의 오프셋"을 계산하는 순수 산술. MicrophoneRecord.Update가 매 프레임 부른다.
// EN: Pure ring-buffer arithmetic that plans fixed-size block reads (with wrap-around and carry) for MicrophoneRecord.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Audio
{
    /// <summary>
    /// 마이크 링버퍼(AudioClip) 블록 읽기 계획 — 순수 산술. MicrophoneRecord.Update가 호출하고 EditMode 테스트가 고정한다.
    /// 전제: 모노(clipSamples = clip.samples × channels, channels = 1). 고정 블록 단위로만 읽고, 블록 미만 잔여분은 링에 남긴다(lastPos 유지 → 다음 호출에 캐리).
    /// 할당 없음 — 오프셋은 호출자가 준 배열에 채운다.
    /// </summary>
    public static class MicRingBlocks
    {
        /// <summary>lastPos→micPos 사이의 아직 읽지 않은 샘플 수(랩어라운드 포함). micPos == lastPos면 0.</summary>
        public static int AvailableSamples(int lastPos, int micPos, int clipSamples)
        {
            if (micPos >= lastPos) return micPos - lastPos;
            return clipSamples - lastPos + micPos;   // 랩어라운드
        }

        /// <summary>
        /// 읽을 블록들의 시작 오프셋(링 인덱스)을 offsetsOut에 채우고 블록 수를 돌려준다.
        /// 블록 수 = AvailableSamples / blockSamples (잔여는 캐리), offsetsOut.Length를 넘지 않는다(넘치는 분량도 다음 호출에 캐리).
        /// newLastPos = 마지막 블록 다음 위치(% clipSamples); 블록이 0개면 lastPos 그대로.
        /// </summary>
        public static int PlanBlocks(int lastPos, int micPos, int clipSamples, int blockSamples, int[] offsetsOut, out int newLastPos)
        {
            newLastPos = lastPos;
            if (blockSamples <= 0 || clipSamples <= 0 || offsetsOut == null) return 0;

            int n = AvailableSamples(lastPos, micPos, clipSamples) / blockSamples;
            if (n > offsetsOut.Length) n = offsetsOut.Length;

            int pos = lastPos;
            for (int i = 0; i < n; i++)
            {
                offsetsOut[i] = pos;
                pos = (pos + blockSamples) % clipSamples;
            }
            newLastPos = pos;
            return n;
        }
    }
}
