// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/DialogHeadInset.cs
// 팝업(알림·확인 카드) 머리 제목이 오른쪽 위 ✕(Alert/DialogClose)에 닿지 않게 하는 런타임 손질(캐릭터 앱 C6 — C4a가 넘긴 것: 영어 실패 알림 제목 "Import character"가
// ✕에 붙어 보였다, 2026-10-17 캡처). 머리 글 칸의 좌우를 ✕ 자리만큼 똑같이 비워 가운데 정렬은 그대로 두고, 그래도 긴 제목(영어 'Auto-assign from folder files' 등)은
// 머리 칸 안에서 두 줄로 감기며 글자를 줄인다(자동 크기 — 가장 작게 UiTheme.FontCaption, 가장 크게 원래 크기). 씬은 고치지 않는다(팝업 프리팹·옛 베이커 재실행 없음).
// 부르는 곳: UiRuntimeBootstrap.Windows(팝업 ✕ 배선 직후 한 번 — 캔버스 아래 'Alert/DialogClose'가 있는 팝업 전부). 그 뒤에 팝업을 복제해 만드는 카드(자비스 확인 패널·
// 언어 바꾸기 카드)는 복제할 때 이 손질을 물려받는다.
// EN: Keeps popup titles clear of the top-right close button — equal side insets on the title text, and long titles wrap and shrink to fit.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using TMPro;
using UnityEngine;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>팝업 머리 제목의 좌우 여백·자동 크기(런타임, 멱등).</summary>
    public static class DialogHeadInset
    {
        /// <summary>✕와 제목 사이 틈(px).</summary>
        const float Gap = 6f;

        /// <summary>root 아래(비활성 포함) 'Alert/DialogClose'가 있는 팝업마다 머리 제목을 손질한다. 손질한 팝업 수를 돌려준다.</summary>
        public static int ApplyAll(Transform root)
        {
            if (root == null) return 0;
            int n = 0;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == "DialogClose" && t.parent != null && t.parent.name == "Alert" && Apply(t.parent)) n++;
            return n;
        }

        /// <summary>
        /// 판(Alert) 하나 — 머리 글(Head/Text (TMP))의 좌우 여백을 ✕의 폭 + 판 오른쪽에서 떨어진 거리 + 틈으로 똑같이 두고(가운데 정렬 유지), 머리 칸에 다 들어가지 않으면
        /// 감기며 글자를 줄인다(가장 크게 = 원래 크기 — 이미 자동 크기면 그 최대). 머리 글이나 ✕가 없으면 false. 다시 불러도 같은 값이다(멱등).
        /// </summary>
        public static bool Apply(Transform alert)
        {
            var close = alert != null ? alert.Find("DialogClose") as RectTransform : null;
            var head = alert != null ? alert.Find("Head/Text (TMP)")?.GetComponent<TMP_Text>() : null;
            if (close == null || head == null) return false;
            float side = close.rect.width + Mathf.Abs(close.anchoredPosition.x) + Gap;
            head.margin = new Vector4(side, head.margin.y, side, head.margin.w);
            if (!head.enableAutoSizing) head.fontSizeMax = head.fontSize;
            head.fontSizeMin = Mathf.Min(UiTheme.FontCaption, head.fontSizeMax);
            head.enableAutoSizing = true;
            head.textWrappingMode = TextWrappingModes.Normal;
            return true;
        }
    }
}
