// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/SilentTurnTiming.cs
// 목소리 없는 턴(목소리 끄기·서버 TTS 꺼짐·음성 파일 실패)의 시간 규칙 — 순수(점검 2026-11-17 K-3).
// 말풍선을 읽을 시간(ReadingSec = 글자 수×0.3+2초, 최소 3초)은 그대로 두고, 마이크·터치·리얼톡·알림을 막는 '턴 진행 중' 상태만
// 답이 다 보인 뒤 짧은 여유(ReleaseGraceSec) 뒤에 푼다. 전에는 읽을 시간 내내 턴이 끝나지 않아 200자 답이면 약 62초 동안 막혔다.
// 턴을 끝낸 뒤 남은 시간(LingerSec) 동안 말풍선·감정 카드만 남기고, 그 사이 다른 글이 말풍선을 인수했거나 새 턴이 시작됐으면
// 닫지 않는다(ShouldCloseLingering). ServerClient(Media·Streaming 조각)가 부른다. Server.Protocol asmdef — EditMode 테스트 대상.
// EN: Pure timing rules for a turn without voice: the bubble keeps its full reading time, but the "turn in progress" state that
//     blocks the mic, touch, RealTalk and notifications is released after a short grace once the whole answer is shown.
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>목소리 없는 턴의 읽기 시간·턴 해제 여유·말풍선 남기는 시간(순수).</summary>
    public static class SilentTurnTiming
    {
        /// <summary>읽을 시간의 최소값(초).</summary>
        public const float MinReadingSec = 3f;
        /// <summary>글자당 읽는 시간(초).</summary>
        public const float SecPerChar = 0.3f;
        /// <summary>글자 수와 무관하게 더하는 여유(초).</summary>
        public const float ReadingTailSec = 2f;
        /// <summary>답이 다 보인 뒤 '턴 진행 중'을 풀기까지의 여유(초) — 목소리 있는 턴의 재생 뒤 여유(2초)보다 길지 않게.</summary>
        public const float ReleaseGraceSec = 1.5f;

        /// <summary>말풍선을 읽을 시간(초) — 글자 수×0.3+2, 최소 3초. 빈 글은 최소값.</summary>
        public static float ReadingSec(string text)
        {
            if (string.IsNullOrEmpty(text)) return MinReadingSec;
            return Math.Max(MinReadingSec, text.Length * SecPerChar + ReadingTailSec);
        }

        /// <summary>답이 다 보인 뒤 턴을 끝내기까지 기다릴 시간(초) — 여유(ReleaseGraceSec)와 읽을 시간 중 짧은 쪽(음수는 0).</summary>
        public static float ReleaseAfterSec(float readingSec) => Math.Min(ReleaseGraceSec, Math.Max(0f, readingSec));

        /// <summary>턴을 끝낸 뒤 말풍선을 더 남겨 둘 시간(초) — 읽을 시간에서 이미 기다린 여유를 뺀 나머지(0 이상).
        /// 둘을 더하면 읽을 시간 그대로라 말풍선이 떠 있는 시간은 전과 같다.</summary>
        public static float LingerSec(float readingSec) => Math.Max(0f, readingSec - ReleaseAfterSec(readingSec));

        /// <summary>
        /// 남겨 둔 말풍선을 지금 닫아도 되는가 — 턴을 끝낼 때의 말풍선 세대(bubbleGenAtRelease)가 그대로이고(다른 글이 인수하지 않았다)
        /// 새 턴이 진행 중이 아닐 때만(speakingOrWaiting=false). 말풍선 표시를 꺼 둔 설정에서는 세대가 바뀌지 않으므로 새 턴 여부도 함께 본다 —
        /// 새 턴의 감정 카드를 옛 턴의 닫기가 내리지 않게.
        /// </summary>
        public static bool ShouldCloseLingering(int bubbleGenAtRelease, int bubbleGenNow, bool speakingOrWaiting)
            => bubbleGenAtRelease == bubbleGenNow && !speakingOrWaiting;
    }
}
