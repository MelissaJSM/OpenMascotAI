// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/SettingLevelTag.cs
// 설정 줄 표지(스펙 2026-10-16 character-app-ui §4-3·§4-5) — SettingLevels의 단계를 단 카드·행·코드 행. 보임 = 단계로 보임 && 상황으로 보임.
// 단계로 숨길 때는 그 순간의 활성 여부를 '상황'으로 기억해 두었다가 단계가 풀리면 그대로 돌려준다 — 단계가 숨기지 않은 동안에는 SetActive를
// 건드리지 않는다(원래 코드의 켜고 끄기를 덮지 않게). 단계로 숨을 수 있는 줄을 코드가 켜고 끌 때는 SetActive 대신 SetContext를 부른다
// (예: 다이나믹 해상도 — MSAA면 GraphicsPanelController가 되살린다). 보이고 숨기는 것은 SetActive로만(투명 창 알파 0 프레임 금지 — 2026-08-22 교훈).
// 판정(숨길 때 기억·풀 때 되돌림·상황 바꾸기)은 순수 Settings/LevelVisibility(EditMode LevelVisibilityTests — C1 검토 후속 I2), 이 표지는 그 값을 줄에 적용만 한다.
// 상황을 바꾸면 SettingsViewFilter에 알린다 — 기본 카드 안 "고급" 소제목이 뒤 고급 줄의 상황을 따라간다(C2 검토 후속 M2).
// 붙이는 곳: SettingsViewFilter(씬 줄 Install·코드 줄 TagCodeRow). 씬에 굽지 않는다 — 런타임 AddComponent.
// EN: Marker for a settings card/row with a SettingLevels level. Visible = level-visible && context-visible; while the level
//     hides it, the row's own on/off state is remembered and restored. Code that toggles a row the level may hide calls SetContext.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>설정 줄 표지 — 단계와 상황을 한곳에서 합친다(SetActive만 쓴다).</summary>
    public sealed class SettingLevelTag : MonoBehaviour
    {
        /// <summary>SettingLevels 줄 Id(씬 줄은 "페이지/대상", 카드에서 나온 단계는 "페이지/카드").</summary>
        public string Id { get; private set; }
        /// <summary>단계.</summary>
        public SettingLevel Level { get; private set; }

        LevelVisibility _visibility;  // 단계 × 상황 보임 판정(순수) — 단계가 숨겼는가·상황이 원하는 보임

        /// <summary>go에 표지를 달거나(이미 있으면 그 표지) Id·단계를 바꾼다. go가 없으면 null.</summary>
        public static SettingLevelTag Attach(GameObject go, string id, SettingLevel level)
        {
            if (go == null) return null;
            var t = go.GetComponent<SettingLevelTag>();
            if (t == null) t = go.AddComponent<SettingLevelTag>();
            t.Id = id;
            t.Level = level;
            return t;
        }

        /// <summary>
        /// 보기를 적용한다 — levelVisible이 false면 지금 활성 여부를 상황으로 기억하고 끈다. true면 이 표지가 껐던 경우에만 기억한 상황으로 돌린다
        /// (표지가 끄지 않은 줄의 활성은 건드리지 않는다).
        /// </summary>
        public void ApplyView(bool levelVisible) => Apply(_visibility.ApplyView(levelVisible, gameObject.activeSelf));

        /// <summary>
        /// 상황으로 켜고 끈다 — 표지가 없거나 단계가 숨기지 않은 줄이면 바로 SetActive, 단계가 숨긴 줄이면 기억만 하고 단계가 풀릴 때 반영한다.
        /// 단계로 숨을 수 있는 줄을 켜고 끄는 코드는 SetActive 대신 이것을 부른다(스펙 §4-5).
        /// </summary>
        public static void SetContext(GameObject go, bool visible)
        {
            if (go == null) return;
            var t = go.GetComponent<SettingLevelTag>();
            if (t != null) t.Apply(t._visibility.SetContext(visible, go.activeSelf));
            else if (go.activeSelf != visible) go.SetActive(visible);
            SettingsViewFilter.OnRowContextChanged();   // "고급" 소제목이 뒤 줄을 따라간다(C2 검토 후속 M2)
        }

        /// <summary>
        /// 그 줄이 지금 상황으로 보이는가 — 단계가 숨긴 줄이면 기억한 상황, 아니면 줄의 활성(LevelVisibility.ContextVisibleNow). 표지가 없으면 활성. go가 없으면 false.
        /// </summary>
        public static bool IsContextVisible(GameObject go)
        {
            if (go == null) return false;
            var t = go.GetComponent<SettingLevelTag>();
            return t != null ? t._visibility.ContextVisibleNow(go.activeSelf) : go.activeSelf;
        }

        /// <summary>판정이 돌려준 활성을 줄에 적용한다 — null이면 건드리지 않는다(SetActive만 — 투명 창 알파 0 프레임 금지).</summary>
        void Apply(bool? active)
        {
            if (active.HasValue && gameObject.activeSelf != active.Value) gameObject.SetActive(active.Value);
        }
    }
}
