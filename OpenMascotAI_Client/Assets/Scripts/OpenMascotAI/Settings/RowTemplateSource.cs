// ──────────────────────────────────────────────────────────────────────────────
// Settings/RowTemplateSource.cs
// 설정 창 런타임 줄의 견본 자리(순수 상수, C4a 검토 후속) — 설정 창 루트(SettingPanel) 기준 자비스 탭 카드의 RowTemplate(라벨 + 버튼)·ToggleTemplate(라벨 + 스위치).
// 서버 연결 탭 상태 카드 줄·숨긴 값 알림·캐릭터 탭 안내 줄·그래픽 탭 '직접 설정' 안내·'고급 설정 보기' 스위치가 이 견본을 복제한다(GUI/SettingsUi/RuntimeRows —
// 전에는 다섯 곳이 경로를 따로 적었다). 자비스 탭 카드를 바꾸는 단계는 이 자리와 견본의 자식 이름을 지키거나 여기를 함께 고친다 — EditMode RowTemplateSceneTests가
// 씬 파일에서 견본을 찾는다.
// EN: Where the runtime settings rows find their templates (the Jarvis tab card's RowTemplate and ToggleTemplate) — shared by the
//     runtime helper and the scene test that guards it.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Settings
{
    /// <summary>런타임 줄 견본의 자리와 자식 이름(설정 창 루트 기준).</summary>
    public static class RowTemplateSource
    {
        /// <summary>견본이 든 카드 — 자비스 탭 페이지 Content의 카드("Card").</summary>
        public const string CardPath = "ContentArea/Jarvis/Viewport/Content/Card";
        /// <summary>라벨 + 버튼 줄 견본 이름(비활성).</summary>
        public const string RowTemplate = "RowTemplate";
        /// <summary>라벨 + 스위치 줄 견본 이름(비활성).</summary>
        public const string ToggleTemplate = "ToggleTemplate";
        /// <summary>두 견본의 라벨 자식 이름.</summary>
        public const string Label = "Label";
        /// <summary>RowTemplate의 버튼 자식 이름.</summary>
        public const string Button = "ResetButton";
        /// <summary>ToggleTemplate의 스위치 자식 이름('고급 설정 보기' 스위치가 자리를 옮긴다).</summary>
        public const string SwitchTrack = "SwitchTrack";
        /// <summary>RowTemplate 경로(설정 창 루트 기준).</summary>
        public const string RowTemplatePath = CardPath + "/" + RowTemplate;
        /// <summary>ToggleTemplate 경로(설정 창 루트 기준).</summary>
        public const string ToggleTemplatePath = CardPath + "/" + ToggleTemplate;
    }
}
