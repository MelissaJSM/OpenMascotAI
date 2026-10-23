// ──────────────────────────────────────────────────────────────────────────────
// Layout/ChatBubbleWidth.cs
// 대화 기록 창 말풍선의 최대 폭(캐릭터 앱 C11 — 덩어리 3 M3C 실빌드 촬영 시험에서 찾음) — 행 폭의 비율(카톡풍 70%)을 넘지 않고, 말풍선 옆에
// 붙는 시간 글이 행 안에 들어갈 자리도 남긴다. 어시스턴트 행은 프로필 원 옆에서 버블을 시작하고 버블 오른쪽에 시간을 붙이는데, 버블이 70%까지
// 넓어지면 시간 글('yyyy-MM-dd HH:mm:ss' — 약 144px)이 행 오른쪽 끝을 넘어 스크롤 영역 가장자리에서 잘렸다(한국어 긴 답에서 흔하다).
// 순수 계산 — GUI/Log/ChatRowBuilder가 시간 글을 먼저 재고 부른다.
// EN: Max chat-bubble width for the chat-history window — the row-width fraction, but always leaving room for the time label beside it.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>대화 기록 창 말풍선의 최대 폭.</summary>
    public static class ChatBubbleWidth
    {
        /// <summary>
        /// 말풍선 최대 폭 = min(행 폭 × fraction, 행 폭 − lead − timeGap − timeWidth) — 그래도 minWidth 아래로는 줄이지 않는다.
        /// lead = 행 왼쪽에서 버블까지(어시스턴트 행은 프로필 원과 간격, 사용자 행은 0 — 시간이 버블 왼쪽에 붙는다), timeGap·timeWidth = 버블 옆 시간 글의 간격과 폭.
        /// </summary>
        public static float Max(float rowWidth, float lead, float timeGap, float timeWidth, float fraction, float minWidth)
            => Mathf.Max(minWidth, Mathf.Min(rowWidth * fraction, rowWidth - lead - timeGap - timeWidth));
    }
}
