// ──────────────────────────────────────────────────────────────────────────────
// Live2D/CharacterScaleController.cs
// 캐릭터 배율(factor) 컨트롤러 — Ctrl+휠·설정 슬라이더 입력을 받아 발밑을 고정한 채 localScale을 바꾸고, 캐릭터별 scaleFactor를 디바운스 저장한다.
// UiRuntimeBootstrap.Core가 AddComponent·Bind(캐릭터 교체마다)하고, CharacterCardController(슬라이더)·SettingController(ApplyFromSavedState)·
// DebugTabController가 쓴다. 순수 계산은 Layout.ScaleMath.
// EN: Character scale controller: Ctrl+wheel over the silhouette or the settings slider → foot-anchored localScale change,
//     staged into the per-character scaleFactor and flushed with a 0.5s debounce. Bound per character by UiRuntimeBootstrap; math in ScaleMath.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using UnityEngine;
using OpenMascotAI.GUI.SettingsUi;

using OpenMascotAI.GUI.Window;
using OpenMascotAI.GUI.Satellite;
namespace OpenMascotAI.Live2D
{
    /// <summary>
    /// 곱셈식 스케일 + 발밑 고정. 입력: Ctrl+휠(실루엣 위에서만) + 슬라이더.
    /// [캐릭터 교체] factor의 원본은 **현재 캐릭터별** 상태 —
    /// SettingsService.Current.CurrentCharacterState().scaleFactor (0 = 미설정 → 1f).
    /// 캐릭터를 바꾸면 그 캐릭터의 배율이 복원된다(UiRuntimeBootstrap 재바인드).
    /// 저장은 디바운스: 값은 즉시 Current에 스테이징, flush(파일 저장 + 위치 저장)는
    /// 마지막 변경 후 0.5초 뒤 1회 또는 OnDisable 시점.
    /// </summary>
    public class CharacterScaleController : MonoBehaviour
    {
        /// <summary>마지막 변경 뒤 파일 저장까지의 디바운스(초).</summary>
        public const float SaveDebounceSeconds = 0.5f;

        /// <summary>휠 줌은 커서가 실루엣 위일 때만 — 그 판정.</summary>
        public CharacterHitService HitService;
        /// <summary>배율 변경 직후 같은 프레임에 바운즈를 다시 계산시킨다.</summary>
        public CharacterScreenBoundsProvider BoundsProvider;
        /// <summary>위성 UI 배치 엔진 — 배율이 바뀌면 재배치를 요청한다(위성 UI 크기는 바꾸지 않는다).</summary>
        public GUI.Satellite.SatelliteLayoutEngine Engine;
        /// <summary>UI 위 커서 게이트 — 드래그 컨트롤러와 동일 정책 (UI 위에선 휠 줌 금지).</summary>
        public GUI.Window.ClickThroughController ClickThrough;
        /// <summary>배율을 적용할 캐릭터 루트(Bind가 설정).</summary>
        public Transform Model;
        /// <summary>위치 저장 경로 — 발밑 고정 보정이 피벗을 옮기므로 factor와 함께 저장.
        /// UiRuntimeBootstrap이 GameManager.SaveController를 주입한다.</summary>
        public SaveController Save;

        Vector3 _baseScale;        // factor 1 기준 원본 localScale (구 시스템 변조 전)
        Vector3 _footOffsetAtUnit; // factor 1 기준 피벗→발밑 오프셋
        float _factor = 1f;
        bool _savePending;    // Current에 스테이징됐지만 아직 파일에 안 쓴 변경이 있음
        float _saveDueTime;   // 디바운스 만료 시각(Time.unscaledTime)

        /// <summary>현재 배율(1 = 원본 크기).</summary>
        public float Factor => _factor;
        /// <summary>factor 변경 시 발화 (슬라이더 UI 동기화용).</summary>
        public event System.Action<float> FactorChanged;

        /// <summary>캐릭터 교체 시 재바인드: 원본 스케일·발밑 오프셋을 잡고 저장된 factor를 적용한다(저장은 하지 않음).
        /// baseScale = factor 1 기준 localScale(LoadedCharacter.BaseScale), worldBounds = 현재 렌더러 바운즈(발밑 y).</summary>
        public void Bind(Transform model, Vector3 baseScale, Bounds worldBounds)
        {
            Model = model;
            _baseScale = baseScale;
            // 바인드 시점 스케일(구 시스템이 이미 발라놨을 수 있음) 기준의 현재 factor
            float current = baseScale.x > 0f ? model.localScale.x / baseScale.x : 1f;
            var footWorld = new Vector3(worldBounds.center.x, worldBounds.min.y, model.position.z);
            _footOffsetAtUnit = current > 0f ? (footWorld - model.position) / current : Vector3.zero;

            float loaded = LoadFactor();
            // old==new라 PreserveFoot은 no-op — 저장된 피벗 위치는 저장된 factor와
            // 짝으로 기록됐으므로(FlushSave) 위치 보정 없이 그대로 복원하는 것이 정확하다.
            _factor = loaded;
            ApplyFactor(loaded, notify: true, stage: false); // 값 변화 없음 — 저장 불필요
        }

        /// <summary>
        /// 저장 상태 기준 재적용 — LoadSettings/ResetSettings의 isClick=false 의미 유지.
        /// 저장 상태 = Current.CurrentCharacterState().scaleFactor (0이면 미설정 → 1f).
        /// [T15 이월 수리] 리셋(ResetToDefaults) 직후엔 scaleFactor가 0(미설정)이므로 pending
        /// flush를 취소하고(값을 되살리는 버그 방지), 그 외(LoadSettings 재적용)엔 미기록
        /// 변경분을 즉시 확정한다 — 무조건 취소 시 디바운스 중이던 위치 저장이 소실되던 문제 수리.
        /// </summary>
        public void ApplyFromSavedState()
        {
            if (Model == null) return;
            OpenMascotAI.Settings.SettingsService.EnsureInitialized();
            if (_savePending
                && OpenMascotAI.Settings.SettingsService.Current.CurrentCharacterState().scaleFactor != 0f)
                FlushSave();
            else _savePending = false;
            float loaded = LoadFactor();
            ApplyFactor(loaded, notify: true, stage: false);
        }

        /// <summary>현재 캐릭터의 저장된 factor(클램프). 0(미설정)이면 1.</summary>
        float LoadFactor()
        {
            OpenMascotAI.Settings.SettingsService.EnsureInitialized();
            float saved = OpenMascotAI.Settings.SettingsService.Current.CurrentCharacterState().scaleFactor;
            // 0 = 미설정 센티널 (ClampFactor 하한이 양수라 실값과 겹치지 않는다)
            return saved != 0f ? ScaleMath.ClampFactor(saved) : 1f;
        }

        /// <summary>디바운스 저장 처리 + Ctrl+휠 입력(UI 위·실루엣 밖은 무시).</summary>
        void Update()
        {
            FlushSaveIfDue();

            if (Model == null) return;
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (!ctrl) return;
            float wheel = Input.mouseScrollDelta.y;
            if (Mathf.Approximately(wheel, 0f)) return;
            // UI 위에선 휠 줌 금지 (스크롤 충돌 방지) — 드래그 컨트롤러와 동일 게이트
            bool overUi = (ClickThrough != null && ClickThrough.IsPointerOverUi)
                || (UnityEngine.EventSystems.EventSystem.current != null
                    && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject());
            if (overUi) return;
            if (HitService == null || !HitService.IsPointOnCharacter(Input.mousePosition)) return;

            ApplyFactor(ScaleMath.ApplyWheel(_factor, wheel), notify: true);
        }

        /// <summary>슬라이더(0..1) → factor. notify:false로 슬라이더↔이벤트 루프 방지.</summary>
        public void SetFromSlider(float slider01)
        {
            ApplyFactor(ScaleMath.SliderToFactor(slider01), notify: false);
        }

        /// <summary>factor 적용의 단일 경로: localScale·발밑 고정 위치·위성 UI·바운즈 갱신. stage=true면 Current에 값을 쓰고 디바운스 저장을 예약, notify=true면 FactorChanged 발화.</summary>
        void ApplyFactor(float newFactor, bool notify, bool stage = true)
        {
            // 캐릭터 미로드(로드 실패/교체 직전) 상태에서도 사이드바 슬라이더·"위치 초기화"가
            // SetFromSlider로 들어올 수 있다 — Model이 없으면 아무것도 하지 않는다(재바인드 시 복원).
            if (Model == null) return;
            float old = _factor;
            _factor = newFactor;
            Model.localScale = new Vector3(
                _baseScale.x * newFactor, _baseScale.y * newFactor, _baseScale.z * newFactor);   // 3D는 z도 함께(원근 왜곡 방지); 2D는 z 무관
            Model.position = ScaleMath.PreserveFoot(
                Model.position, _footOffsetAtUnit, old, newFactor);

            // 위성 UI는 자리만 다시 잡는다 — 크기는 캐릭터 배율을 따라가지 않는다(SatelliteLayoutEngine.UiScale 고정).
            if (Engine != null) Engine.MarkDirty();
            if (BoundsProvider != null) BoundsProvider.Recalculate();

            if (stage)
            {
                // 값만 스테이징(메모리 상태 Current) — 파일 flush는 디바운스 (휠 연타 시 저장 폭주 방지).
                // Draft가 아니라 Current에 쓴다 — 스케일은 설정창 밖(휠)에서도 바뀌는 즉시 확정값이며,
                // 커밋 시 삼켜지지 않도록 SettingController.OnSettingsApply가 Draft로 이월한다.
                OpenMascotAI.Settings.SettingsService.EnsureInitialized();
                OpenMascotAI.Settings.SettingsService.Current.CurrentCharacterState().scaleFactor = newFactor;
                _savePending = true;
                _saveDueTime = Time.unscaledTime + SaveDebounceSeconds;
            }

            if (notify) FactorChanged?.Invoke(newFactor);
        }

        /// <summary>디바운스가 만료됐으면 저장.</summary>
        void FlushSaveIfDue()
        {
            if (_savePending && Time.unscaledTime >= _saveDueTime) FlushSave();
        }

        /// <summary>캐릭터 교체 직전 호출 — 디바운스 중인 이전 캐릭터의 위치/배율을 확정.</summary>
        public void FlushSave()
        {
            if (!_savePending) return;
            _savePending = false;
            // 위치 기록은 SaveController.SaveLive2DLocation이 유일한 경로 (내부에서 파일 저장까지 수행).
            if (Model != null && Save != null)
            {
                Save.SaveLive2DLocation(Model.position);
                return;
            }
            // 위치를 함께 기록할 수 없는 상태(미배선) — factor만이라도 확정한다. 배율 조절은 자동 기록이라 SaveAuto(D22).
            OpenMascotAI.Settings.SettingsService.SaveAuto();
        }

        /// <summary>비활성/종료 시 디바운스 중이던 저장을 확정한다.</summary>
        void OnDisable()
        {
            FlushSave(); // 종료/비활성 시 미기록분 확정
        }
    }
}
