// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/GraphicsPanelController.cs
// 그래픽 탭 오케스트레이션(순수 C# 클래스) — 프리셋/커스텀 위젯 ↔ SettingsService.Active.graphics ↔ GraphicsApplier.
// SettingController.GraphicsPanel이 지연 생성하고, 위젯 이벤트는 DropdownManager(프리셋)·SideBarManager(슬라이더·커스텀)가 여기로 넘긴다.
// EN: Graphics-tab orchestrator (plain C# class): syncs preset/custom widgets with Active.graphics and applies them
//     through GraphicsApplier. Lazily created by SettingController.GraphicsPanel; widget managers forward events here.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.UI;
using OpenMascotAI.Settings;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>
    /// 그래픽 탭 UI 오케스트레이션. 구 SaveController.OnGraphic(거대 switch) +
    /// DropdownManager.DropdownController(interactable 나열)를 대체한다.
    /// 위젯 참조는 기존 매니저 리스트를 그대로 사용(씬 무수정).
    /// </summary>
    public sealed class GraphicsPanelController
    {
        readonly List<TMP_Dropdown> _dropdowns;
        readonly List<Toggle> _toggles;
        readonly List<Scrollbar> _scrollbars;
        readonly List<GameObject> _antiPanels;   // DropdownManager.antiList
        // 리뷰 I4: 생성 시점의 Camera.main을 붙들면 카메라 교체·씬 재로드 후 죽은 참조가 된다 — 지연 재해결.
        Camera _cam;
        /// <summary>적용 대상 카메라 — 죽은 참조면 Camera.main으로 다시 잡는다.</summary>
        Camera Cam { get { if (_cam == null) _cam = Camera.main; return _cam; } }
        readonly PostProcessLayer _ppl;

        /// <summary>
        /// 슬라이더 값 표시 텍스트 갱신 훅 (Task 9 리뷰 I5 → Stage 3에서 책임 이관).
        /// 위젯 값은 SetValueWithoutNotify로 밀어 넣으므로 씬 onValueChanged가 뜨지 않아
        /// 라벨이 굳는다. 호출부마다 5줄씩 복사하던 갱신을 이 훅 하나로 모은다.
        /// </summary>
        public System.Action ValueLabelsChanged;

        /// <summary>씬 매니저의 위젯 리스트를 그대로 받는다(복사하지 않으므로 인덱스는 UISettingEnums와 일치해야 한다).</summary>
        public GraphicsPanelController(
            List<TMP_Dropdown> dropdowns, List<Toggle> toggles, List<Scrollbar> scrollbars,
            List<GameObject> antiPanels, Camera cam, PostProcessLayer ppl)
        {
            _dropdowns = dropdowns;
            _toggles = toggles;
            _scrollbars = scrollbars;
            _antiPanels = antiPanels;
            _cam = cam;
            _ppl = ppl;
        }

        /// <summary>enum 인덱스로 드롭다운을 찾는다.</summary>
        TMP_Dropdown Dd(UISettingEnums.DropDownEnum e) => _dropdowns[(int)e];
        /// <summary>enum 인덱스로 토글을 찾는다.</summary>
        Toggle Tg(UISettingEnums.TogglesEnum e) => _toggles[(int)e];
        /// <summary>enum 인덱스로 스크롤바를 찾는다.</summary>
        Scrollbar Sb(UISettingEnums.ScrollbarEnum e) => _scrollbars[(int)e];

        /// <summary>리뷰 M9: 15개 스텁 진입점이 각자 EnsureInitialized를 부르지 않아도 되도록
        /// 신 상태 접근의 유일한 관문에서 초기화를 보장한다(멱등).</summary>
        GraphicsSettings Gfx
        {
            get
            {
                SettingsService.EnsureInitialized();
                return SettingsService.Active.graphics;
            }
        }

        /// <summary>현재 선택 상태가 가리키는 config (비커스텀=에셋, 커스텀=Active.custom).</summary>
        public GraphicsConfig Resolve()
            => GraphicsPresetLibrary.Resolve(GraphicsPresetLibrary.LoadDefault(), Gfx);   // 순수 해석은 라이브러리에(테스트 대상)

        /// <summary>
        /// 사용자 프리셋 변경(드롭다운 onValueChanged — DropdownManager.DropdownController(true)): 위젯 표시 + interactable + 적용.
        /// 프리셋에 권장 fps가 있으면(VeryLow 30·Low 45·Medium 60, 결정 G2) 프레임 제한 슬라이더도 그 값으로 옮긴다 — 저사양 프리셋은
        /// 수직 동기 대신 프레임 제한으로 묶이므로(P22). 로드 경로(LoadFromActive)는 이 함수를 타지 않아 저장된 프레임 제한은 그대로다.
        /// </summary>
        public void OnPresetChanged(int presetId)
        {
            Gfx.presetId = presetId;
            var lib = GraphicsPresetLibrary.LoadDefault();
            int suggestedFps = Gfx.IsCustom || lib == null ? 0 : lib.SuggestedFpsOf(presetId);
            float frameLimit = GraphicsRules.FrameLimitOnPresetPick(suggestedFps, Gfx.frameLimit);
            if (!Mathf.Approximately(frameLimit, Gfx.frameLimit))
            {
                Gfx.frameLimit = frameLimit;
                Sb(UISettingEnums.ScrollbarEnum.FrameLimitScrollbar)?.SetValueWithoutNotify(frameLimit);   // 값 라벨은 아래 ValueLabelsChanged가 다시 그린다
            }
            var cfg = Resolve();
            PushConfigToWidgets(cfg);
            SetCustomInteractable(Gfx.IsCustom);
            ApplyPreview();
            ValueLabelsChanged?.Invoke();
        }

        /// <summary>
        /// 프레임 제한 슬라이더 — 프리셋과 무관하게 항상 편집 가능하므로 커스텀 위임이
        /// 아니라 신 상태를 직접 갱신하고 적용한다(구 SideBarManager 직접 접근 대체).
        /// </summary>
        public void SetFrameLimit(float value01)
        {
            Gfx.frameLimit = value01;
            ApplyPreview();
        }

        /// <summary>커스텀 세부 위젯 변경 시 호출 — Active.custom 갱신 + 적용.</summary>
        public void OnCustomWidgetChanged()
        {
            if (!Gfx.IsCustom) return;
            ReadWidgetsIntoConfig(Gfx.custom);
            ApplyPreview();
        }

        /// <summary>현재 상태(프리셋 또는 커스텀)를 엔진에 적용하고 종속 UI(AA 패널·프레임 제한 행)를 맞춘다. 미리보기라 Draft 편집 중에도 즉시 반영된다.</summary>
        public void ApplyPreview()
        {
            var cfg = Resolve();
            GraphicsApplier.Apply(cfg, Gfx.frameLimit, Cam, _ppl);
            UpdateDependentUi(cfg);
        }

        /// <summary>로드 경로(설정창 열기/취소 복원): 저장 상태 → 위젯 전체 동기화.</summary>
        public void LoadFromActive()
        {
            Dd(UISettingEnums.DropDownEnum.PresetDropDown).SetValueWithoutNotify(Gfx.presetId);
            Sb(UISettingEnums.ScrollbarEnum.FrameLimitScrollbar).SetValueWithoutNotify(Gfx.frameLimit);
            var cfg = Resolve();
            PushConfigToWidgets(cfg);
            SetCustomInteractable(Gfx.IsCustom);
            ApplyPreview();
            ValueLabelsChanged?.Invoke();
        }

        /// <summary>config → 커스텀 세부 위젯 표시(조용히 — onValueChanged를 띄우지 않는다).</summary>
        void PushConfigToWidgets(GraphicsConfig c)
        {
            Dd(UISettingEnums.DropDownEnum.VSync).SetValueWithoutNotify(c.vsync);
            Dd(UISettingEnums.DropDownEnum.AntiDropDown).SetValueWithoutNotify(c.antiMode);
            Dd(UISettingEnums.DropDownEnum.MSAAQuality).SetValueWithoutNotify(c.msaaQuality);
            Dd(UISettingEnums.DropDownEnum.SmaaQuality).SetValueWithoutNotify(c.smaaQuality);
            Dd(UISettingEnums.DropDownEnum.AnisotropicFiltering).SetValueWithoutNotify(c.anisotropic);
            Dd(UISettingEnums.DropDownEnum.MipMap).SetValueWithoutNotify(c.mipmapLimit);
            Dd(UISettingEnums.DropDownEnum.RenderingPath).SetValueWithoutNotify(c.renderingPath);
            Tg(UISettingEnums.TogglesEnum.IsFXAAFastMode).SetIsOnWithoutNotify(c.fxaaFastMode);
            Tg(UISettingEnums.TogglesEnum.IsFXAAAlphaKeep).SetIsOnWithoutNotify(c.fxaaKeepAlpha);
            Tg(UISettingEnums.TogglesEnum.IsDynamicResolution).SetIsOnWithoutNotify(c.dynamicResolution);
            Sb(UISettingEnums.ScrollbarEnum.JitterSpreadScrollbar).SetValueWithoutNotify(c.taaJitterSpread);
            Sb(UISettingEnums.ScrollbarEnum.StaionaryBlendingScrollbar).SetValueWithoutNotify(c.taaStationaryBlending);
            Sb(UISettingEnums.ScrollbarEnum.MotionBlendingScrollbar).SetValueWithoutNotify(c.taaMotionBlending);
            Sb(UISettingEnums.ScrollbarEnum.SharpnessScrollbar).SetValueWithoutNotify(c.taaSharpness);
        }

        /// <summary>커스텀 세부 위젯 → config(사용자 조작 반영, OnCustomWidgetChanged 전용).</summary>
        void ReadWidgetsIntoConfig(GraphicsConfig c)
        {
            c.vsync = Dd(UISettingEnums.DropDownEnum.VSync).value;
            c.antiMode = Dd(UISettingEnums.DropDownEnum.AntiDropDown).value;
            c.msaaQuality = Dd(UISettingEnums.DropDownEnum.MSAAQuality).value;
            c.smaaQuality = Dd(UISettingEnums.DropDownEnum.SmaaQuality).value;
            c.anisotropic = Dd(UISettingEnums.DropDownEnum.AnisotropicFiltering).value;
            c.mipmapLimit = Dd(UISettingEnums.DropDownEnum.MipMap).value;
            c.renderingPath = Dd(UISettingEnums.DropDownEnum.RenderingPath).value;
            c.fxaaFastMode = Tg(UISettingEnums.TogglesEnum.IsFXAAFastMode).isOn;
            c.fxaaKeepAlpha = Tg(UISettingEnums.TogglesEnum.IsFXAAAlphaKeep).isOn;
            c.dynamicResolution = Tg(UISettingEnums.TogglesEnum.IsDynamicResolution).isOn;
            c.taaJitterSpread = Sb(UISettingEnums.ScrollbarEnum.JitterSpreadScrollbar).value;
            c.taaStationaryBlending = Sb(UISettingEnums.ScrollbarEnum.StaionaryBlendingScrollbar).value;
            c.taaMotionBlending = Sb(UISettingEnums.ScrollbarEnum.MotionBlendingScrollbar).value;
            c.taaSharpness = Sb(UISettingEnums.ScrollbarEnum.SharpnessScrollbar).value;
        }

        /// <summary>커스텀 프리셋일 때만 세부 위젯을 조작 가능하게 한다(에셋 프리셋은 읽기 전용 표시).</summary>
        void SetCustomInteractable(bool on)
        {
            Dd(UISettingEnums.DropDownEnum.VSync).interactable = on;
            Dd(UISettingEnums.DropDownEnum.AntiDropDown).interactable = on;
            Dd(UISettingEnums.DropDownEnum.MSAAQuality).interactable = on;
            Dd(UISettingEnums.DropDownEnum.SmaaQuality).interactable = on;
            Dd(UISettingEnums.DropDownEnum.AnisotropicFiltering).interactable = on;
            Dd(UISettingEnums.DropDownEnum.MipMap).interactable = on;
            Dd(UISettingEnums.DropDownEnum.RenderingPath).interactable = on;
            Tg(UISettingEnums.TogglesEnum.IsFXAAFastMode).interactable = on;
            Tg(UISettingEnums.TogglesEnum.IsFXAAAlphaKeep).interactable = on;
            Tg(UISettingEnums.TogglesEnum.IsDynamicResolution).interactable = on;
            Sb(UISettingEnums.ScrollbarEnum.JitterSpreadScrollbar).interactable = on;
            Sb(UISettingEnums.ScrollbarEnum.StaionaryBlendingScrollbar).interactable = on;
            Sb(UISettingEnums.ScrollbarEnum.MotionBlendingScrollbar).interactable = on;
            Sb(UISettingEnums.ScrollbarEnum.SharpnessScrollbar).interactable = on;
        }

        /// <summary>종속 UI: AA 모드별 패널 전환(구 SetAntiUI), MSAA↔동적해상도 토글 표시,
        /// VSync↔프레임 제한 슬라이더 표시(구 SetVsync).</summary>
        void UpdateDependentUi(GraphicsConfig c)
        {
            if (_antiPanels != null)
            {
                // '직전 패널 추적'(_lastAntiPanel) 방식은 씬에 활성 상태로 구워진 패널
                // (실측: dump/FXAA/TAA가 active=1로 저장됨)을 아무도 끄지 않아, 다른 AA 모드
                // 프리셋에서 TAA 하위 옵션이 남아 보이는 결함이 있었다 — 매번 전 패널을
                // 현재 모드 기준으로 정렬한다 (SetActive는 동일 상태면 no-op라 비용 없음).
                for (int i = 0; i < _antiPanels.Count; i++)
                    if (_antiPanels[i] != null)
                        _antiPanels[i].SetActive(i == c.antiMode);
            }

            var dynRes = Tg(UISettingEnums.TogglesEnum.IsDynamicResolution);
            // 숨김 줄(SettingLevels — 효과 없는 칸, 결정 3) — MSAA여도 단계 표지가 이기게 SetContext로(스펙 2026-10-16 §4-5)
            if (dynRes != null) SettingLevelTag.SetContext(dynRes.gameObject, GraphicsRules.IsMsaa(c.antiMode));

            var frameLimitParent = Sb(UISettingEnums.ScrollbarEnum.FrameLimitScrollbar)?.transform.parent;
            if (frameLimitParent != null)
                frameLimitParent.gameObject.SetActive(GraphicsRules.FrameLimitActive(c.vsync));
        }
    }
}
