// ──────────────────────────────────────────────────────────────────────────────
// Layout/EscapeCloseRule.cs
// Esc 키로 무엇을 닫을지의 순수 판정(C13) — 위에 그려지는 순서대로 가이드 뷰어 → 팝업(Dimmers) → 맨 위 창(설정·로그·매핑) → 말풍선.
// 컨텍스트 메뉴·자비스 확인 패널·잠금 화면·캡처 영역 선택·펼친 드롭다운처럼 Esc를 스스로 처리하는 것이 떠 있으면 아무것도 닫지 않는다
// (같은 Esc로 둘이 닫히지 않게). 가이드 뷰어·팝업은 Esc를 스스로 받지 않으므로 라우터가 닫는다. GUI/Widgets/EscapeKeyRouter가 Esc를 누른 프레임에 부른다.
// EN: Pure decision for the Esc key, in drawing order: guide viewer, then a Dimmers popup, then the topmost window (settings/log/mapping),
//     then the speech balloon; do nothing while an overlay that handles Esc itself (context menu, Jarvis confirm, lock screen, snipping,
//     an expanded dropdown) is up.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;

namespace OpenMascotAI.Layout
{
    /// <summary>Esc 대상 종류.</summary>
    public enum EscapeTargetKind { None, Window, Balloon, Guide, Popup }

    /// <summary>창 하나의 상태 — 호출자가 정한 식별자, 열려 있는가, 쌓인 순서(클수록 위).</summary>
    public readonly struct EscapeWindow
    {
        /// <summary>호출자가 정한 창 식별자(판정 결과로 돌려준다).</summary>
        public readonly int Id;
        /// <summary>열려 있는가(닫히는 중이면 false).</summary>
        public readonly bool Open;
        /// <summary>쌓인 순서 — 같은 부모 아래 형제 순서처럼 클수록 위에 그려진다.</summary>
        public readonly int Order;

        /// <summary>필드를 그대로 채운다.</summary>
        public EscapeWindow(int id, bool open, int order)
        {
            Id = id;
            Open = open;
            Order = order;
        }
    }

    /// <summary>판정 결과 — Kind가 Window면 WindowId가 닫을 창. Guide·Popup은 라우터가 무엇인지 안다(가이드 뷰어 하나, 맨 위 팝업).</summary>
    public readonly struct EscapeTarget
    {
        /// <summary>대상 종류.</summary>
        public readonly EscapeTargetKind Kind;
        /// <summary>닫을 창 식별자(Kind == Window일 때만 뜻이 있다).</summary>
        public readonly int WindowId;

        /// <summary>필드를 그대로 채운다.</summary>
        public EscapeTarget(EscapeTargetKind kind, int windowId)
        {
            Kind = kind;
            WindowId = windowId;
        }
    }

    /// <summary>Esc 대상 판정(순수, EditMode 테스트 대상).</summary>
    public static class EscapeCloseRule
    {
        /// <summary>
        /// overlayOwnsEscape: Esc를 스스로 처리하는 것(메뉴·자비스 확인·잠금·캡처 선택·펼친 드롭다운)이 떠 있는가 — 그러면 None.
        /// 아니면 가이드 뷰어(캔버스 맨 끝 레이어)가 떠 있으면 Guide, 팝업(Dimmers — 창보다 위)이 떠 있으면 Popup,
        /// 그다음 열린 창 중 Order가 가장 큰 것, 열린 창이 없고 말풍선이 떠 있으면 Balloon, 아무것도 없으면 None.
        /// </summary>
        public static EscapeTarget Decide(bool overlayOwnsEscape, bool guideOpen, bool popupOpen,
            IReadOnlyList<EscapeWindow> windows, bool balloonOpen)
        {
            if (overlayOwnsEscape) return new EscapeTarget(EscapeTargetKind.None, 0);
            if (guideOpen) return new EscapeTarget(EscapeTargetKind.Guide, 0);
            if (popupOpen) return new EscapeTarget(EscapeTargetKind.Popup, 0);
            bool found = false;
            EscapeWindow top = default;
            if (windows != null)
            {
                for (int i = 0; i < windows.Count; i++)
                {
                    var w = windows[i];
                    if (!w.Open) continue;
                    if (!found || w.Order > top.Order) { top = w; found = true; }
                }
            }
            if (found) return new EscapeTarget(EscapeTargetKind.Window, top.Id);
            return balloonOpen ? new EscapeTarget(EscapeTargetKind.Balloon, 0) : new EscapeTarget(EscapeTargetKind.None, 0);
        }
    }
}
