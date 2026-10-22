// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/NewConversationPrompt.cs
// "새 대화 시작"(보고서 F3) 확인 카드(Dimmers/NewConversationAlert, Editor/ServerFeatureUiBaker가 굽는다)의 이름 — 트레이·캐릭터 우클릭 '새 대화 시작'은 확인 없이 바로
// 시작해(스펙 2026-10-16 character-app-ui §9-4, 2026-10-13 사용자 결정 — 이전 대화는 대화 기록 창 왼쪽 목록에 남는다, 캐릭터 앱 C6) 이 카드를 쓰지 않는다. 카드는 씬에
// 남고(지우려면 베이크가 필요하다), 옛 베이커(ServerFeatureUiBaker·NewConversationCardBaker — 재실행 금지)가 아래 이름으로 그 카드를 찾아 대조한다. ✕·클릭스루는
// 다른 팝업처럼 UiRuntimeBootstrap.WirePopupCloses가 건다.
// EN: Names of the baked "start a new conversation" card under Dimmers — unused since the tray starts a new conversation without
//     asking; kept for the old bakers that look the card up.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>새 대화 시작 확인 카드(베이크 — 쓰지 않는다)의 오브젝트 이름·버튼 경로.</summary>
    public static class NewConversationPrompt
    {
        /// <summary>Dimmers 아래 카드 오브젝트 이름(베이커와 합의).</summary>
        public const string PopupName = "NewConversationAlert";
        /// <summary>카드 안 확인·취소 버튼 경로(AlartDimmer 프리팹 구조).</summary>
        public const string OkPath = "Alert/Bottom/ok", CancelPath = "Alert/Bottom/cancel";
    }
}
