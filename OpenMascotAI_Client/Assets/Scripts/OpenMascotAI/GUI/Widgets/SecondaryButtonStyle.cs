// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/SecondaryButtonStyle.cs
// 런타임에 만드는 보조 버튼(주 버튼보다 한 단계 약한 동작 — 취소·"비밀번호를 잊었나요?"·"웹 문서 열기" 등)의 외관 — Surface 톤 틴트와 흐린 라벨.
// LockController.Recovery(K1 검토 후속)와 가이드 뷰어의 '웹 문서 열기'(GUI/Guide/GuideViewer, K1 후속 통합)가 쓴다.
// EN: Look of runtime-built secondary buttons (cancel, "forgot password?", the guide viewer's "open web document") —
//     Surface-tone tint and a dimmer label; the single source for every runtime secondary button.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>
    /// 보조 버튼 스타일. 주 버튼(복제 원본)을 그대로 쓰면 [취소]·[비밀번호를 잊었나요?]가 [확인]·[되돌리기]와 같은 무게로 보여
    /// 무엇이 주 동작인지 흐려진다. 배경은 Surface 톤으로 카드에 묻히고(호버 때 드러남) 라벨은 보조 글자색이다.
    /// 선택(Selected) 색을 평상 색과 같게 둔다 — 누른 뒤 선택 상태로 남은 버튼이 하얗게 떠 보이지 않게(고스트 버튼 정리와 같은 이유).
    /// </summary>
    public static class SecondaryButtonStyle
    {
        /// <summary>버튼 틴트·배경·라벨 색을 보조 스타일로 바꾼다. image·label이 null이면 그 부분은 건너뛴다.</summary>
        public static void Apply(Button button, Image image, TMP_Text label)
        {
            if (button == null) return;
            if (image != null) image.color = Color.white;   // 실색은 틴트가 담당(가이드 뷰어 보조 버튼과 같은 방식)
            var colors = button.colors;
            colors.normalColor = UiTheme.Surface;
            colors.highlightedColor = UiTheme.SurfaceBorder;
            colors.pressedColor = UiTheme.TrackOff;
            colors.selectedColor = UiTheme.Surface;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            if (label != null) label.color = UiTheme.TextSecondary;
        }
    }
}
