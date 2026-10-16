// ──────────────────────────────────────────────────────────────────────────────
// GUI/SideBarManager.cs
// 설정창 슬라이더(ScrollbarEnum) 묶음의 잔여 진입점 — 캐릭터 크기 슬라이더는 CharacterScaleController로 위임,
// 그래픽 슬라이더 5종은 값 라벨 갱신만 담당(적용은 GraphicsPanelController/GraphicsApplier). 나머지
// Set* 메서드는 설정 재구축으로 SettingsBindingInstaller에 이관돼 빈 껍데기(씬 이벤트 호환)로 남았다.
// 호출처: SaveController.ScrollbarController(false)(복원), GraphicsPanelController.ValueLabelsChanged 훅,
// UiRuntimeBootstrap(ScaleController 주입·FactorChanged 구독).
// EN: Legacy slider entry points — delegates character scale to CharacterScaleController and only refreshes
//     value labels for the graphics sliders; the remaining Set* methods are empty shells kept for scene events.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using OpenMascotAI.Live2D;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using UnityEngine;
using UnityEngine.UI;
using OpenMascotAI.GUI.SettingsUi;

namespace OpenMascotAI.GUI
{
    /// <summary>
    /// 사이드바 UI의 스크롤바(슬라이더)들을 관리하고, 해당 값에 따라 설정을 변경하는 매니저 클래스입니다.
    /// Live2D 크기, 폰트 크기, 그래픽 설정, Idle 모션 시간, 화면 감지 설정 등을 처리합니다.
    /// </summary>
    public class SideBarManager : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        /// <summary>ScrollbarEnum 인덱스 순서의 슬라이더 배열(씬 배선).</summary>
        [Tooltip("관리할 스크롤바 리스트 (UISettingEnums.ScrollbarEnum 순서와 일치해야 함)")]
        [SerializeField] private List<Scrollbar> scrollbars; 
        /// <summary>슬라이더 목록(ScrollbarEnum 인덱스).</summary>
        public List<Scrollbar> Scrollbars => scrollbars;

        // 구 Live2D Size Range(minValue/maxValue)는 소비자 0으로 삭제(2026-08-15) — 스케일 범위는 CharacterScaleController가 소유.

        #endregion

        // 설정 재구축(Stage 3): 폰트 pt·대기 모션 초·전송 간격 범위 상수는 값 변환과 함께
        // 이관됐다 — 폰트/전송 간격은 SettingsBindingInstaller의 미리보기 훅,
        // 대기 모션 초 환산은 OpenMascotAI.Settings.RangeMath.

        #region Private Fields (비공개 필드)

        // 설정 재구축(Stage 3): 대기 모션 min<max 내부 상태(_idleMinSec/_idleMaxSec)는
        // OpenMascotAI.Settings.IdleIntervalModel로 이관됐다(설치기가 보유).

        // 매니저 참조 (Awake에서 GameManager.Instance로 취득)
        private TextManager _textManager;
        private SettingController _settingController;

        // 설정 재구축(Stage 2): PostProcessLayer/TAA 캐시는 그래픽 스텁만 쓰던 것이라 제거됨
        // (적용은 GraphicsApplier 단일 경로).

        #endregion

        #region Unity Lifecycle (유니티 생명주기)

        /// <summary>GameManager(실행 순서 -1000)의 Awake가 끝난 뒤 매니저 참조를 캐시한다.</summary>
        private void Awake()
        {
            // 매니저 참조 가져오기
            _textManager          = GameManager.Instance.TextManager;
            _settingController    = GameManager.Instance.SettingController;
        }

        #endregion

        #region Helper Methods (보조 메서드)

        /// <summary>
        /// 값 표시 텍스트 설정 — 설치기(SettingsBindingInstaller.SetText)와 동일한 널·범위 가드.
        /// ValueLabelsChanged 훅을 통해 부팅 경로에서도 도는 만큼, 씬 리스트가 드리프트해
        /// 슬롯이 비어도 조용히 무시하고 나머지 라벨은 살린다.
        /// </summary>
        private void SetText(int idx, string text)
        {
            var list = _textManager != null ? _textManager.Texts : null;
            if (list == null || idx < 0 || idx >= list.Count || list[idx] == null) return;
            list[idx].text = text;
        }

        #endregion

        #region Font Size Settings (폰트 크기 설정)

        /// <summary>
        /// 대화창 폰트 크기를 설정합니다.
        /// </summary>
        public void SetTalkFontSize(bool isClick)
        {
            // 설정 재구축(Stage 3): 실배선은 SettingsBindingInstaller — 씬 이벤트 진입점만 유지
        }

        #endregion

        #region Idle Motion Settings (Idle 모션 설정)

        /// <summary>
        /// Idle 모션 랜덤 재생의 최대 시간을 설정합니다.
        /// </summary>
        public void SetIdleMotionRandomMax(bool isClick)
        {
            // 설정 재구축(Stage 3): 실배선은 SettingsBindingInstaller — 씬 이벤트 진입점만 유지
        }

        /// <summary>
        /// Idle 모션 랜덤 재생의 최소 시간을 설정합니다.
        /// </summary>
        public void SetIdleMotionRandomMin(bool isClick)
        {
            // 설정 재구축(Stage 3): 실배선은 SettingsBindingInstaller — 씬 이벤트 진입점만 유지
        }

        /// <summary>
        /// Idle 모션 고정 재생 시간을 설정합니다.
        /// </summary>
        public void SetIdleMotionFixed(bool isClick)
        {
            // 설정 재구축(Stage 3): 실배선은 SettingsBindingInstaller — 씬 이벤트 진입점만 유지
        }

        #endregion

        #region Live2D Size Settings (Live2D 크기 설정)

        /// <summary>[UI 재구축] 신 곱셈식 스케일 컨트롤러 (UiRebuildInstaller가 주입).
        /// null이면 구 가산식 경로 폴백.</summary>
        public CharacterScaleController ScaleController { get; set; }

        /// <summary>
        /// Live2D 모델의 크기를 조절합니다.
        /// </summary>
        public void ScrollbarController(bool isClick)
        {
            // [UI 재구축] 신 스케일 컨트롤러가 설치돼 있으면 그쪽으로 위임 (곱셈식 factor)
            if (ScaleController != null)
            {
                if (isClick)
                {
                    float tNew = Scrollbars[(int)UISettingEnums.ScrollbarEnum.Live2dSizeScrollbar].value;
                    ScaleController.SetFromSlider(tNew);
                    // 크기 칸 값 = 실제 배율(슬라이더 자리가 아니다 — 원본 크기 "100%", 캐릭터 앱 C4a)
                    SetText((int)UISettingEnums.TextsEnum.L2dSizeText, OpenMascotAI.Layout.ScaleMath.PercentLabel(OpenMascotAI.Layout.ScaleMath.SliderToFactor(tNew)));
                }
                else
                {
                    // 저장값 복원 경로(LoadSettings/ResetSettings) — 슬라이더 현재값이 아니라
                    // 저장 상태 기준. notify로 FactorChanged → SyncSliderFromFactor가
                    // 슬라이더·텍스트를 갱신한다.
                    ScaleController.ApplyFromSavedState();
                }
                return;
            }

            // [UI 재구축] 구 가산식 폴백 제거 (Live2dSize 호출 경로 소멸).
            // 부팅 중(IsStartMode)에는 LoadSettings가 UiRebuildInstaller.Install보다 먼저
            // 돌므로 미설치가 정상이며, 설치 직후 Bind가 저장 factor를 적용한다.
            // 그 외 시점의 미설치는 비정상 상태다.
            if (!RuntimeState.IsStartMode)
                Debug.LogWarning("[SideBarManager] ScaleController 미설치 — 크기 조절을 무시합니다 (UiRebuildInstaller.Install 필요)");
        }

        /// <summary>
        /// [UI 재구축] 휠 줌 → 슬라이더 역방향 동기화 (SetValueWithoutNotify로 루프 방지).
        /// </summary>
        public void SyncSliderFromFactor(float factor)
        {
            float t = OpenMascotAI.Layout.ScaleMath.FactorToSlider(factor);
            Scrollbars[(int)UISettingEnums.ScrollbarEnum.Live2dSizeScrollbar].SetValueWithoutNotify(t);
            SetText((int)UISettingEnums.TextsEnum.L2dSizeText, OpenMascotAI.Layout.ScaleMath.PercentLabel(factor));
        }

        #endregion

        #region Frame Limit Settings (프레임 제한 설정)

        /// <summary>
        /// 프레임 제한을 설정합니다. (VSync가 꺼져있을 때만 동작)
        /// </summary>
        public void SetFrameLimitSideBar(bool isClick)
        {
            // 설정 재구축(Stage 3): 신 상태 갱신·적용은 GraphicsPanelController가 단독 담당.
            // 여기서는 씬 이벤트 진입점과 값 표시 텍스트만 유지한다.
            if (isClick)
                _settingController.GraphicsPanel.SetFrameLimit(
                    Scrollbars[(int)UISettingEnums.ScrollbarEnum.FrameLimitScrollbar].value);
            // 최대 프레임 값 글 — 단위를 붙인다("60fps", 캐릭터 앱 C4a)
            SetText((int)UISettingEnums.TextsEnum.FrameLimitSidebarText,
                OpenMascotAI.Settings.GraphicsRules.FpsLabel(Scrollbars[(int)UISettingEnums.ScrollbarEnum.FrameLimitScrollbar].value));
        }

        #endregion

        #region TAA Settings (TAA 설정)

        /// <summary>
        /// TAA Jitter Spread 값을 설정합니다.
        /// </summary>
        public void SetTAAJitterSpreadSideBar(bool isClick)
        {
            // 설정 재구축(Stage 2): 적용은 GraphicsApplier 단일 경로. 값 표시 텍스트만 유지.
            if (isClick) _settingController.GraphicsPanel.OnCustomWidgetChanged();
            SetText((int)UISettingEnums.TextsEnum.JitterSpreadSidebarText,
                Scrollbars[(int)UISettingEnums.ScrollbarEnum.JitterSpreadScrollbar].value.ToString("F2"));
        }

        /// <summary>
        /// TAA Stationary Blending 값을 설정합니다.
        /// </summary>
        public void SetTAAStationaryBlendingSideBar(bool isClick)
        {
            // 설정 재구축(Stage 2): 적용은 GraphicsApplier 단일 경로. 값 표시 텍스트만 유지.
            if (isClick) _settingController.GraphicsPanel.OnCustomWidgetChanged();
            SetText((int)UISettingEnums.TextsEnum.StationaryBlendingSidebarText,
                Scrollbars[(int)UISettingEnums.ScrollbarEnum.StaionaryBlendingScrollbar].value.ToString("F2"));
        }

        /// <summary>
        /// TAA Motion Blending 값을 설정합니다.
        /// </summary>
        public void SetTAAMotionBlendingSideBar(bool isClick)
        {
            // 설정 재구축(Stage 2): 적용은 GraphicsApplier 단일 경로. 값 표시 텍스트만 유지.
            if (isClick) _settingController.GraphicsPanel.OnCustomWidgetChanged();
            SetText((int)UISettingEnums.TextsEnum.MotionBlendingSidebarText,
                Scrollbars[(int)UISettingEnums.ScrollbarEnum.MotionBlendingScrollbar].value.ToString("F2"));
        }

        /// <summary>
        /// TAA Sharpness 값을 설정합니다.
        /// </summary>
        public void SetTAASharpnessSideBar(bool isClick)
        {
            // 설정 재구축(Stage 2): 적용은 GraphicsApplier 단일 경로. 값 표시 텍스트만 유지.
            if (isClick) _settingController.GraphicsPanel.OnCustomWidgetChanged();
            SetText((int)UISettingEnums.TextsEnum.SharpnessSidebarText,
                Scrollbars[(int)UISettingEnums.ScrollbarEnum.SharpnessScrollbar].value.ToString("F2"));
        }

        /// <summary>
        /// 그래픽 슬라이더 5종의 값 표시 텍스트만 현재 위젯 값 기준으로 다시 그린다.
        /// GraphicsPanelController.ValueLabelsChanged 훅의 구현부 — 프리셋 전환·로드가
        /// SetValueWithoutNotify로 값을 밀어 넣어 씬 이벤트가 뜨지 않을 때 라벨을 살린다.
        /// (isClick=false 경로라 적용 부수효과 없음.)
        /// </summary>
        public void RefreshGraphicsValueLabels()
        {
            SetFrameLimitSideBar(false);
            SetTAAJitterSpreadSideBar(false);
            SetTAAStationaryBlendingSideBar(false);
            SetTAAMotionBlendingSideBar(false);
            SetTAASharpnessSideBar(false);
        }

        #endregion

        #region DesktopObserver Settings (화면 감지 설정)

        /// <summary>
        /// 최소 전송 간격을 설정합니다.
        /// </summary>
        public void SetMinSendInterval(bool isClick)
        {
            // 설정 재구축(Stage 3): 실배선은 SettingsBindingInstaller — 씬 이벤트 진입점만 유지
        }

        #endregion
    }
}
