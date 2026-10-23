// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/ModalCardLook.cs
// 창 안 가운데 확인 카드(창 전체를 덮는 딤 + 가운데 판 — 설정 창 '저장하지 않고 닫을까요?'·'언어 바꾸기', 대화 기록 창 삭제 확인)의 모양 손질(캐릭터 앱 C9 —
// C5C6 캡처: 카드가 반투명처럼 보이고 뒤 글이 비쳤다). 판의 첫 자식인 그림자(Alert/DialogShadow — 판보다 사방 24px 넓은 부드러운 그림자, 검정 0.5)가 판 위에
// 그려져 판을 절반쯤 어둡게 했고, 그 색이 딤(검정 0.55) 아래 창과 거의 같아 판의 경계가 사라졌다 — 판 둘레 그림자 띠 너머로 칸 이름 첫 글자·카드 머리가 비쳤다.
// 딤은 더 어둡게(Layout/UiTheme.ModalDim), 그림자는 끈다(딤 위 카드에는 그림자가 필요 없다 — 바탕화면 위에 뜨는 팝업의 그림자는 그대로 둔다).
// 씬은 고치지 않는다(색과 SetActive만 — 투명 창 알파 0 프레임 금지와 상관없는 불투명 딤). 멱등.
// 부르는 곳: GUI/SettingsUi/SettingsSaveStatusView.Bind(닫기 확인 카드 — 언어 바꾸기 카드는 그것을 복제해 물려받는다), GUI/Log/LogController(대화 기록 삭제 확인 카드).
// EN: Look of an in-window modal card — a darker full-window dim and no shadow drawn over the card body (the shadow is the panel's
//     first child, so it darkened the panel to the dim's colour and the card looked see-through).
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>창 안 가운데 확인 카드 모양(런타임, 멱등).</summary>
    public static class ModalCardLook
    {
        /// <summary>판 위에 그려지는 그림자 — 딤 루트 기준 경로(알림 팝업 프리팹 AlartDimmer 구조).</summary>
        public const string ShadowPath = "Alert/DialogShadow";

        /// <summary>
        /// dimRoot(창 전체를 덮는 딤 — Image가 붙은 카드 루트)의 딤 색을 UiTheme.ModalDim으로 바꾸고 판 위 그림자를 끈다. 딤 Image가 없으면 아무것도 하지 않고 false.
        /// </summary>
        public static bool Apply(GameObject dimRoot)
        {
            var dim = dimRoot != null ? dimRoot.GetComponent<Image>() : null;
            if (dim == null) return false;
            dim.color = UiTheme.ModalDim;
            var shadow = dimRoot.transform.Find(ShadowPath);
            if (shadow != null && shadow.gameObject.activeSelf) shadow.gameObject.SetActive(false);
            return true;
        }
    }
}
