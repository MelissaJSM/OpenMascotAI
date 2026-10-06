// ──────────────────────────────────────────────────────────────────────────────
// Layout/BubbleScrollRules.cs
// 스크롤 따라 내려가기 판정(ScrollFollowRule)과 말풍선 닫기 보류(BubbleCloseGate) — 순수(C7).
// 따라 내려가기: 새 글을 붙이기 직전에 맨 아래(정규화 위치 ≤ 0.05)를 보고 있었으면 붙인 뒤 맨 아래로, 위로 올려 읽는 중이면 그대로 둔다.
// 로그창(GUI/Log/LogController.Live)이 먼저 쓰던 규칙을 말풍선(GUI/PanelManager)과 함께 쓴다.
// 닫기 보류: 턴이 끝나 말풍선을 닫을 때 마우스가 그 위에 있으면 닫지 않고, 떠난 뒤 AfterLeaveSec(2초)이 지나면 닫는다.
// EN: Pure rules (C7): "follow the newest text only if the reader was already at the bottom" (shared by the log window and the
//     speech bubble), and "hold the bubble open while the pointer is on it, close 2 s after it leaves".
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Layout
{
    /// <summary>스크롤 바닥 따라가기 규칙 — ScrollRect.verticalNormalizedPosition 기준(0 = 맨 아래, 1 = 맨 위).</summary>
    public static class ScrollFollowRule
    {
        /// <summary>이 값 이하면 맨 아래로 본다 — 손으로 거의 끝까지 내린 것도 따라간다.</summary>
        public const float BottomThreshold = 0.05f;

        /// <summary>새 글을 붙이기 직전의 위치가 맨 아래(근처)인가 — 그때만 붙인 뒤 맨 아래로 따라간다.
        /// 내용이 상자보다 짧으면 ScrollRect가 0을 돌려주므로 처음에는 늘 따라간다.</summary>
        public static bool IsAtBottom(float verticalNormalizedPosition) => verticalNormalizedPosition <= BottomThreshold;
    }

    /// <summary>
    /// 말풍선 닫기 보류 — 읽는 중(마우스가 말풍선 위)이면 닫지 않는다. 한 번 보류했다가 떠나면 그때부터 AfterLeaveSec 뒤에 닫는다
    /// (다시 올라오면 처음부터). 시각은 호출자가 주입한다. 한 번의 닫기 시도마다 새로 만든다.
    /// </summary>
    public sealed class BubbleCloseGate
    {
        /// <summary>마우스가 떠난 뒤 닫기까지(초) — 턴 끝의 기본 여유(2초)와 같다.</summary>
        public const float AfterLeaveSec = 2f;

        bool _held;                                // 한 번이라도 보류했는가
        float _leftAt = float.NaN;                 // 마지막으로 떠난 시각(보류 중이면 NaN)

        /// <summary>지금 닫아도 되는가. hovering = 마우스가 말풍선 위, now = 단조 증가 시각(초).</summary>
        public bool CanClose(bool hovering, float now)
        {
            if (hovering)
            {
                _held = true;
                _leftAt = float.NaN;
                return false;
            }
            if (!_held) return true;                    // 보류한 적 없다 — 원래대로 바로 닫는다
            if (float.IsNaN(_leftAt)) _leftAt = now;    // 막 떠났다
            return now - _leftAt >= AfterLeaveSec;
        }
    }

    /// <summary>턴 끝 정리에서 할 일 — 말풍선을 닫는가, 감정 카드를 내리는가.</summary>
    public readonly struct TurnEndActions
    {
        /// <summary>말풍선을 지금 닫는다.</summary>
        public readonly bool CloseBubble;
        /// <summary>감정 카드를 지금 내린다.</summary>
        public readonly bool ClearCard;

        /// <summary>두 결정을 담는다.</summary>
        public TurnEndActions(bool closeBubble, bool clearCard) { CloseBubble = closeBubble; ClearCard = clearCard; }
    }

    /// <summary>
    /// 턴 끝 정리 계획(C7 보완, 2026-10-06 실빌드 실측) — 마우스가 말풍선 위면 말풍선과 **감정 카드를 함께** 남긴다.
    /// 카드만 먼저 내리면 위성 스택(카드 → 말풍선 → 입력창)이 카드 높이만큼 올라가 말풍선이 읽던 커서 밑에서 빠져나가고,
    /// 닫기 보류(BubbleCloseGate)가 "떠났다"로 보아 2초 뒤 닫혔다. 마이크 재개는 이 계획과 무관하게 턴 끝에 바로 한다.
    /// </summary>
    public static class TurnEndRule
    {
        /// <summary>턴 끝 — hovered(마우스가 말풍선 위)면 둘 다 남기고, 아니면 둘 다 바로 정리한다.</summary>
        public static TurnEndActions AtEnd(bool hovered) => hovered ? new TurnEndActions(false, false) : new TurnEndActions(true, true);

        /// <summary>보류가 끝났을 때 — 닫기 보류가 닫으라고 하면 말풍선과 카드를 같이 내리고, 다른 글이 말풍선을 인수했으면(takenOver) 둘 다 새 주인에게 맡긴다.</summary>
        public static TurnEndActions AfterHold(bool takenOver) => takenOver ? new TurnEndActions(false, false) : new TurnEndActions(true, true);
    }
}
