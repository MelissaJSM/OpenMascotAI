using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.UI;
using ProjectLucia.Settings;
using ProjectLucia.Status;

namespace ProjectLucia.GUI.SettingsUi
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
        Camera Cam { get { if (_cam == null) _cam = Camera.main; return _cam; } }
        readonly PostProcessLayer _ppl;

        /// <summary>
        /// 슬라이더 값 표시 텍스트 갱신 훅 (Task 9 리뷰 I5 → Stage 3에서 책임 이관).
        /// 위젯 값은 SetValueWithoutNotify로 밀어 넣으므로 씬 onValueChanged가 뜨지 않아
        /// 라벨이 굳는다. 호출부마다 5줄씩 복사하던 갱신을 이 훅 하나로 모은다.
        /// </summary>
        public System.Action ValueLabelsChanged;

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

        TMP_Dropdown Dd(UISettingEnums.DropDownEnum e) => _dropdowns[(int)e];
        Toggle Tg(UISettingEnums.TogglesEnum e) => _toggles[(int)e];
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

        /// <summary>프리셋 변경(사용자·로드 공통 진입점): 위젯 표시 + interactable + 적용.</summary>
        public void OnPresetChanged(int presetId)
        {
            Gfx.presetId = presetId;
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
            if (dynRes != null) dynRes.gameObject.SetActive(GraphicsRules.IsMsaa(c.antiMode));

            var frameLimitParent = Sb(UISettingEnums.ScrollbarEnum.FrameLimitScrollbar)?.transform.parent;
            if (frameLimitParent != null)
                frameLimitParent.gameObject.SetActive(GraphicsRules.FrameLimitActive(c.vsync));
        }
    }
}
