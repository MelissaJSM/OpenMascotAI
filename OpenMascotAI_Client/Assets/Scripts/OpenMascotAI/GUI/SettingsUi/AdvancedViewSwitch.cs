// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/AdvancedViewSwitch.cs
// 설정 창 왼쪽 메뉴 맨 아래 '고급 설정 보기' 스위치(스펙 2026-10-16 character-app-ui §4-1) — 관리 패널과 같은 이름·같은 동작. 씬을 고치지 않고 런타임에
// 자비스 탭의 비활성 ToggleTemplate(라벨 + 스위치 — 자비스 행과 같은 모양)을 복제해 NavRail 아래쪽에 붙인다. 자리·높이는 Layout/NavRailMetrics
// (탭 순서 베이커가 같은 상수로 최소 창의 세로 예산을 SelfCheck한다). 레일 폭이 좁아 라벨은 두 줄까지 감긴다(FontSmall 한 줄에 다 들어가지 않는다).
// 누르면 SettingsViewFilter.SetAdvanced — Current에 바로 쓰고 바로 저장한다('바로 저장'은 풍선 도움말로 알린다, 관리 패널과 같음). 다른 길(숨긴 값 알림
// [보기])로 보기가 바뀌면 ViewChanged로 스위치를 맞춘다. 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
// 부르는 곳: UiRuntimeBootstrap.Install(SettingsViewFilter.Install 바로 뒤).
// EN: The "Show advanced" switch at the bottom of the settings nav rail — cloned at runtime from the Jarvis tab's toggle template,
//     placed with NavRailMetrics, saves instantly through SettingsViewFilter.SetAdvanced and follows ViewChanged.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>'고급 설정 보기' 스위치 줄 — 메뉴 맨 아래(런타임 생성).</summary>
    public static class AdvancedViewSwitch
    {
        /// <summary>스위치 줄 오브젝트 이름(NavRail 직계 자식).</summary>
        public const string ObjectName = "AdvancedViewSwitch";
        /// <summary>스위치 이름(관리 패널과 같다 — 영어 "Show advanced").</summary>
        public const string Label = "고급 설정 보기";   // loc-key
        /// <summary>풍선 도움말 — '바로 저장'을 알린다(관리 패널은 스위치 밑 글씨 대신 같은 풍선을 쓴다).</summary>
        public const string Tip = "세부 조정·개발자 도구 같은 고급 항목을 보이거나 숨겨요. 누르면 바로 저장돼요.";   // loc-key

        // 줄 안 배치(px) — 레일 폭(176 − 좌우 여백 8 × 2 = 160)에 라벨과 스위치(56)를 함께 둔다. 템플릿은 카드 폭(686)용이라 여백을 줄인다.
        const float LabelLeft = 8f;
        const float SwitchRight = 6f;
        const float SwitchWidth = 56f;
        const float Gap = 6f;
        const float LabelMinSize = 12f;

        /// <summary>
        /// 스위치 줄을 만들고 배선한다(멱등 — 이미 있으면 그 Toggle을 지금 보기에 맞추고 ViewChanged 구독만 다시 단다: 새 씬을 읽기 시작할 때
        /// SettingsViewFilter.ResetForScene이 구독을 비우므로 일찍 돌아가면 스위치가 다른 길로 바뀐 보기를 따라가지 못한다 — C2 검토 후속 M5).
        /// 자비스 탭 템플릿이나 NavRail이 없으면 경고 한 줄과 null(보기는 저장값 그대로).
        /// </summary>
        public static Toggle Install(RectTransform settingRt)
        {
            var rail = settingRt != null ? settingRt.Find("NavRail") as RectTransform : null;
            var template = settingRt != null
                ? settingRt.Find("ContentArea/Jarvis/Viewport/Content/Card/" + JarvisTabNames.ToggleTemplate) as RectTransform
                : null;
            if (rail == null || template == null)
            {
                Debug.LogWarning("[SettingsView] '고급 설정 보기' 스위치를 만들 수 없음 — NavRail " + (rail != null) + ", 자비스 ToggleTemplate " + (template != null));
                return null;
            }
            var existing = rail.Find(ObjectName);
            if (existing != null)
            {
                var again = existing.GetComponent<Toggle>();
                if (again != null) { again.SetIsOnWithoutNotify(SettingsViewFilter.Advanced); Follow(again); }
                return again;
            }

            var go = Object.Instantiate(template.gameObject, rail, false);   // 템플릿이 비활성이라 복제본도 비활성 — 배선을 마친 뒤 켠다
            go.name = ObjectName;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, NavRailMetrics.SwitchBottomInset);
            rt.sizeDelta = new Vector2(-2f * NavRailMetrics.SideInset, NavRailMetrics.SwitchHeight);

            var label = rt.Find(JarvisTabNames.Label)?.GetComponent<TMP_Text>();
            if (label != null)
            {
                var lrt = label.rectTransform;
                lrt.anchoredPosition = new Vector2(LabelLeft, 0f);
                lrt.sizeDelta = new Vector2(-(LabelLeft + Gap + SwitchWidth + SwitchRight), NavRailMetrics.SwitchHeight - 4f);
                label.text = Loc.T(Label);
                label.fontSize = UiTheme.FontSmall;
                label.enableAutoSizing = true;
                label.fontSizeMin = LabelMinSize;
                label.fontSizeMax = UiTheme.FontSmall;
                label.textWrappingMode = TextWrappingModes.Normal;
                label.overflowMode = TextOverflowModes.Overflow;
                label.raycastTarget = false;
            }
            var track = rt.Find("SwitchTrack") as RectTransform;
            if (track != null) track.anchoredPosition = new Vector2(-SwitchRight, 0f);

            var toggle = go.GetComponent<Toggle>();
            if (toggle == null)
            {
                Debug.LogWarning("[SettingsView] '고급 설정 보기' 템플릿에 Toggle 없음 — 스위치 생략");
                Object.Destroy(go);
                return null;
            }
            toggle.onValueChanged = new Toggle.ToggleEvent();   // 템플릿에 남은 영속 호출을 버린다(가이드 버튼과 같은 방식)
            toggle.SetIsOnWithoutNotify(SettingsViewFilter.Advanced);
            toggle.onValueChanged.AddListener(SettingsViewFilter.SetAdvanced);
            Follow(toggle);
            go.SetActive(true);   // ToggleSwitchVisual이 OnEnable에서 노브를 지금 상태로 맞추고 onValueChanged를 다시 구독한다
            HoverHint.Attach(rt, settingRt, Loc.T(Tip));
            Debug.Log("[SettingsView] '고급 설정 보기' 스위치 설치 — " + (toggle.isOn ? "켜짐" : "꺼짐"));
            return toggle;
        }

        /// <summary>다른 길(숨긴 값 알림 [보기])로 보기가 바뀌면 스위치를 맞춘다 — 알림 없이(onValueChanged를 다시 부르지 않게).</summary>
        static void Follow(Toggle toggle)
            => SettingsViewFilter.ViewChanged += on => { if (toggle != null && toggle.isOn != on) toggle.SetIsOnWithoutNotify(on); };
    }
}
