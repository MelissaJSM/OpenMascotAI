// ──────────────────────────────────────────────────────────────────────────────
// Layout/EmotionCardGate.cs
// 감정 카드(ThinkPanel)를 이번 프레임에 띄울지·숨길지·그대로 둘지 정하는 순수 판정.
// Live2D/EmotialController.Card가 매 프레임 폴링해 Decide 결과대로 표시를 바꾼다.
// EN: Pure per-frame decision (Show/Hide/None) for the emotion card, owning the "should it be visible"
//     rule in one place. Polled by EmotialController.Card.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Layout
{
    /// <summary>감정 카드에 대해 이번 프레임에 해야 할 일.</summary>
    public enum EmotionCardAction
    {
        /// <summary>바꿀 것 없음 — 원하는 상태와 현재 상태가 같다.</summary>
        None,
        /// <summary>wanted 슬롯으로 띄운다(다른 슬롯이 떠 있으면 교체).</summary>
        Show,
        /// <summary>내린다.</summary>
        Hide,
    }

    /// <summary>
    /// 감정 카드 표시 판정 — 스펙 2026-09-16 "감정 카드 표시 상태 소유권" §2.2. 순수 계산만 한다.
    ///
    /// 카드가 떠 있어야 하는지를 **한 곳에서** 정한다. 이전에는 표시·숨김이 감정 도착·대화 종료·
    /// 창 열기 등 여러 호출의 부수효과로 흩어져 있었고, 창이 닫힐 때 되돌리는 경로가 없어
    /// 말풍선이 살아 있는 채로 설정창을 닫으면 카드가 영영 안 떴다(사용자 실측 결함).
    /// </summary>
    public static class EmotionCardGate
    {
        /// <summary>
        /// <paramref name="wanted"/>는 띄워야 할 슬롯(빈 값이면 없음), <paramref name="shown"/>은 지금
        /// 떠 있는 슬롯(빈 값이면 안 떠 있음 — 퇴장 페이드 중도 "안 떠 있음"으로 친다).
        /// <paramref name="blocked"/>는 설정창·로그창이 열려 있는지, <paramref name="enabled"/>는
        /// 감정 말풍선 설정 토글.
        /// </summary>
        public static EmotionCardAction Decide(string wanted, string shown, bool blocked, bool enabled)
        {
            string target = blocked || !enabled ? null : Normalize(wanted);
            string current = Normalize(shown);
            if (target == current) return EmotionCardAction.None;
            return target == null ? EmotionCardAction.Hide : EmotionCardAction.Show;
        }

        /// <summary>빈 문자열을 null로 통일해 "없음" 비교를 한 가지로 만든다.</summary>
        static string Normalize(string slot) => string.IsNullOrEmpty(slot) ? null : slot;
    }
}
