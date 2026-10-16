// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/GraphicsCustomNotes.cs
// 그래픽 탭 '직접 설정' 안내 두 줄(스펙 2026-10-16 character-app-ui §3-2, 캐릭터 앱 C4a) — 화면 품질 카드(PresetCard)의 '전체 품질' 줄 바로 아래에:
// ① 기본 보기 + 화면 품질이 '직접 설정' — "세부 값은 고급 설정에서 바꿀 수 있어요" + [보기]('고급 설정 보기'를 켜고(바로 저장) 첫 고급 카드 '프레임'으로 스크롤).
// ② 고급 보기 + '직접 설정'이 아님 — "세부 값은 화면 품질이 '직접 설정'일 때만 바꿀 수 있어요(최대 프레임 빼고)" + [직접 설정으로 바꾸기](드롭다운을 직접 설정으로 —
//    사용자가 고른 것과 같은 길: 씬 onValueChanged → DropdownManager.DropdownController → GraphicsPanelController.OnPresetChanged, 저장은 [확인]).
// 보일지는 순수 Settings/SettingsViewRules(CustomDetailsHintVisible·CustomOnlyNoteVisible), 직접 설정인지는 [확인]이면 저장될 값(SettingsService.Active — 편집 중이면 Draft).
// 줄은 자비스 탭의 비활성 RowTemplate 복제(ServerStatusExtras.CloneRow) — 카드 안 런타임 줄(이름 앞붙이 SettingLevels.RuntimeRowPrefix — 기동 자가 점검·표지 없는 줄
// 찾기 밖, 단계 표지 없이 이 컴포넌트가 보기를 따라 켜고 끈다). 그래픽 페이지(ContentArea/Graphic)에 붙어 그 페이지가 보이는 동안 0.5초마다, '고급 설정 보기'가
// 바뀌면 바로 맞춘다. 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
// 부르는 곳: UiRuntimeBootstrap.Install(캐릭터 탭 안내 줄 뒤).
// EN: Two notes under the Display quality preset row — in the simple view with Custom, details live in advanced settings [Show];
//     in the advanced view without Custom, details only change with Custom [Switch to Custom] (same path as picking it).
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>그래픽 탭 화면 품질 카드의 '직접 설정' 안내 두 줄 — 그래픽 페이지 오브젝트에 붙는다.</summary>
    public sealed class GraphicsCustomNotes : MonoBehaviour
    {
        /// <summary>기본 보기 안내 줄 이름(화면 품질 카드의 직계 자식).</summary>
        public const string HintRowName = SettingLevels.RuntimeRowPrefix + "CustomHint";
        /// <summary>고급 보기 안내 줄 이름.</summary>
        public const string NoteRowName = SettingLevels.RuntimeRowPrefix + "CustomOnly";
        /// <summary>기본 보기 + 직접 설정 — 세부 칸이 고급이라 숨어 있다.</summary>
        public const string HintText = "세부 값은 고급 설정에서 바꿀 수 있어요";   // loc-key
        /// <summary>고급 보기 + 직접 설정 아님 — 세부 칸이 흐린 까닭(최대 프레임은 언제나 바꿀 수 있다 — GraphicsPanelController.SetFrameLimit).</summary>
        public const string NoteText = "세부 값은 화면 품질이 '직접 설정'일 때만 바꿀 수 있어요(최대 프레임 빼고)";   // loc-key
        /// <summary>[직접 설정으로 바꾸기].</summary>
        public const string SwitchLabel = "직접 설정으로 바꾸기";   // loc-key

        const float RefreshInterval = 0.5f;   // 페이지가 보이는 동안 다시 맞추는 간격(초)

        RectTransform _hint, _note, _firstAdvanced;
        TMP_Dropdown _preset;
        float _next;

        /// <summary>
        /// 화면 품질 카드에 두 줄을 만든다(멱등 — 이미 있으면 그 줄을 쓴다). 카드·'전체 품질' 줄과 그 드롭다운·자비스 RowTemplate 가운데 하나라도 없으면 경고 한 줄과 null.
        /// </summary>
        public static GraphicsCustomNotes Install(RectTransform settingRt)
        {
            var page = settingRt != null ? settingRt.Find("ContentArea/Graphic") : null;
            var card = page != null ? page.Find("Viewport/Content/PresetCard") : null;
            var row = card != null ? card.Find("Preset") : null;
            var preset = row != null ? row.GetComponentInChildren<TMP_Dropdown>(true) : null;   // DropdownManager의 PresetDropDown과 같은 위젯
            var template = settingRt != null
                ? settingRt.Find("ContentArea/Jarvis/Viewport/Content/Card/" + JarvisTabNames.RowTemplate) as RectTransform
                : null;
            if (row == null || template == null || preset == null)
            {
                Debug.LogWarning("[SettingsView] 그래픽 탭 '직접 설정' 안내 생략 — 화면 품질 줄 " + (row != null) + ", 자비스 RowTemplate " + (template != null)
                                 + ", 드롭다운 " + (preset != null));
                return null;
            }
            if (!page.TryGetComponent(out GraphicsCustomNotes notes)) notes = page.gameObject.AddComponent<GraphicsCustomNotes>();   // '?? AddComponent'는 쓰지 않는다(C3 검토 후속 M11)
            return notes.Build(card, row, template, preset, page.Find("Viewport/Content/FrameRateCard") as RectTransform) ? notes : null;
        }

        /// <summary>'전체 품질' 줄 바로 아래에 기본 보기 줄 → 고급 보기 줄. 템플릿 결손이면 false.</summary>
        bool Build(Transform card, Transform row, RectTransform template, TMP_Dropdown preset, RectTransform firstAdvanced)
        {
            _preset = preset;
            _firstAdvanced = firstAdvanced;
            int at = row.GetSiblingIndex() + 1;
            _hint = ServerStatusExtras.CloneRow(card, template, HintRowName, at, out var hintText, out var showButton);
            _note = ServerStatusExtras.CloneRow(card, template, NoteRowName, at + 1, out var noteText, out var switchButton);
            if (hintText == null || showButton == null || noteText == null || switchButton == null)
            {
                Debug.LogWarning("[SettingsView] 그래픽 탭 '직접 설정' 안내 결손(자비스 RowTemplate의 Label·버튼)");
                return false;
            }
            hintText.text = Loc.T(HintText);
            ServerStatusExtras.SetButtonLabel(showButton, Loc.T(HiddenValuesNotice.ShowLabel));
            showButton.onClick.AddListener(OnShowDetails);
            noteText.text = Loc.T(NoteText);
            ServerStatusExtras.SetButtonLabel(switchButton, Loc.T(SwitchLabel));
            switchButton.onClick.AddListener(OnSwitchToCustom);
            SettingsViewFilter.ViewChanged -= OnViewChanged;   // 다시 설치해도 한 번만
            SettingsViewFilter.ViewChanged += OnViewChanged;
            Refresh();
            Debug.Log("[SettingsView] 그래픽 탭 '직접 설정' 안내 두 줄 설치");
            return true;
        }

        /// <summary>페이지가 다시 보이면 바로 맞춘다.</summary>
        void OnEnable() => _next = 0f;

        /// <summary>구독을 푼다(정적 이벤트 — 오브젝트가 사라진 뒤 부르지 않게).</summary>
        void OnDestroy() => SettingsViewFilter.ViewChanged -= OnViewChanged;

        /// <summary>'고급 설정 보기'가 바뀌면 바로 맞춘다.</summary>
        void OnViewChanged(bool advanced) => Refresh();

        /// <summary>그래픽 페이지가 보이는 동안 RefreshInterval마다 맞춘다(화면 품질을 바꾸거나 [취소]로 되돌린 Draft를 따라간다).</summary>
        void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + RefreshInterval;
            Refresh();
        }

        /// <summary>지금 보기 × 직접 설정 여부로 두 줄을 켜고 끈다(SettingsViewRules).</summary>
        void Refresh()
        {
            bool advanced = SettingsViewFilter.Advanced;
            bool custom = SettingsService.Active != null && SettingsService.Active.graphics.IsCustom;
            Show(_hint, SettingsViewRules.CustomDetailsHintVisible(advanced, custom));
            Show(_note, SettingsViewRules.CustomOnlyNoteVisible(advanced, custom));
        }

        /// <summary>줄을 켜고 끈다(같으면 그대로 — SetActive만).</summary>
        static void Show(RectTransform row, bool on)
        {
            if (row != null && row.gameObject.activeSelf != on) row.gameObject.SetActive(on);
        }

        /// <summary>[보기] — '고급 설정 보기'를 켜고(바로 저장) 레이아웃이 바뀐 다음 프레임에 첫 고급 카드(프레임)가 보이게 스크롤한다.</summary>
        void OnShowDetails()
        {
            SettingsViewFilter.SetAdvanced(true);
            if (isActiveAndEnabled && _firstAdvanced != null) StartCoroutine(RevealNextFrame());
        }

        /// <summary>보기를 적용한 다음 프레임에 스크롤한다(숨은 카드가 막 켜진 레이아웃을 InlineConfirmCard.Reveal이 확정한다).</summary>
        IEnumerator RevealNextFrame()
        {
            yield return null;
            if (_firstAdvanced != null && _firstAdvanced.gameObject.activeInHierarchy) InlineConfirmCard.Reveal(_firstAdvanced);
        }

        /// <summary>[직접 설정으로 바꾸기] — 화면 품질 드롭다운을 직접 설정으로(onValueChanged가 사용자가 고른 것과 같은 길로 세부 칸을 켠다). 저장은 [확인].</summary>
        void OnSwitchToCustom()
        {
            if (_preset == null) return;
            _preset.value = GraphicsSettings.CustomPresetId;
            Refresh();
        }
    }
}
