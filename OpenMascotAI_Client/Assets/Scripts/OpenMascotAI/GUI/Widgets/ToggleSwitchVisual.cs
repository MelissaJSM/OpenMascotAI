using System.Collections;
using OpenMascotAI.Layout;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>Toggle을 스위치 형태로: 트랙(라운드) + 노브(원). 상태에 따라 노브 이동·트랙 색 전환.
    /// 구조(SwitchTrack/SwitchKnob)와 참조 3종(_toggle/_track/_knob)은 5차 T6에서 씬에
    /// 베이크됐고 생성 코드 Apply()/BuildInternal()은 T9에서 제거됐다 — 남은 것은 상태
    /// 반영 동작뿐이다. TrackW/KnobD/Pad는 노브의 좌우 종점 계산에 계속 쓰이므로,
    /// 씬에 구워진 트랙 크기(38×20)와 어긋나지 않게 유지할 것.</summary>
    public class ToggleSwitchVisual : MonoBehaviour
    {
        [SerializeField] Toggle _toggle;
        [SerializeField] Image _track;
        [SerializeField] RectTransform _knob;
        Coroutine _slide;
        bool _lastOn;
        // 6차 F13: 창이 넓어져 스위치를 키웠다(구 38×20 / 노브 14). 이 값들은 씬의
        // SwitchTrack·SwitchKnob 크기와 **한 쌍**이다 — 한쪽만 바꾸면 노브가 트랙 밖으로
        // 어긋난다. 씬 쪽은 UiToggleWidthFixup이 같은 값으로 맞춰 놓았다.
        const float TrackW = 56f, KnobD = 18f, Pad = 4f;
        const float SlideDuration = 0.1f;

        /// <summary>
        /// 활성화 시마다 노브 애니 리스너 재구독 + 현재 상태 즉시 반영 (5차 T8 리뷰 반영).
        ///
        /// 왜 필요한가: 5차 T6에서 씬을 완전 베이크하면서 구조(SwitchTrack/SwitchKnob)와
        /// 직렬화 필드는 씬에 남았지만, 구 생성 코드가 걸던 **런타임 리스너는 직렬화되지
        /// 않아 소실**됐다. 그 결과 노브가 슬라이드 없이 스냅했다(기능은 아래 LateUpdate
        /// 폴링이 커버해 무해했지만 순수 시각 회귀).
        ///
        /// 부트스트랩이 전수 루프를 도는 대신 컴포넌트 자신이 재구독한다 — 이 컴포넌트가
        /// 붙은 프리팹이 런타임 Instantiate돼도 자동 적용되고, 활성/비활성을 반복해도
        /// Remove 선행 덕에 멱등이다.
        ///
        /// 주의: RemoveListener는 **비퍼시스턴트(코드) 리스너만** 제거한다 — 씬에 저작된
        /// 퍼시스턴트 콜(SetXxx 핸들러 14건)은 건드리지 않는다. 그래서 익명 람다가 아니라
        /// 명명 메서드여야 한다(익명 람다는 RemoveListener로 못 지워 멱등성이 깨진다).
        /// </summary>
        void OnEnable()
        {
            Subscribe();
            // 비활성 중 SetIsOnWithoutNotify로 바뀐 상태를 재활성 첫 프레임 전에 확정.
            // (중복 호출 무해 — Refresh는 멱등하고, 참조 미배선 시 자체 가드로 즉시 return.)
            Refresh(false);
        }

        void Subscribe()
        {
            if (_toggle == null) return;
            _toggle.onValueChanged.RemoveListener(OnToggleChanged);
            _toggle.onValueChanged.AddListener(OnToggleChanged);
        }

        /// <summary>사용자 클릭 등 통지 경로 — 애니메이션 있는 갱신.</summary>
        void OnToggleChanged(bool _) => Refresh(true);

        /// <summary>SetIsOnWithoutNotify 경로는 onValueChanged가 발화하지 않아 폴링으로 보정
        /// (설정창 열 때마다 LoadSettings가 해당 경로로 상태를 주입 — 실재 stale 경로).</summary>
        void LateUpdate()
        {
            if (_toggle != null && _toggle.isOn != _lastOn) Refresh(false);
        }

        void Refresh(bool animate)
        {
            // 참조 3종은 씬에 직렬화돼 있다 — 결손(수동 추가·구조 어긋남) 시 방어.
            if (_toggle == null || _track == null || _knob == null) return;
            bool on = _toggle.isOn;
            _lastOn = on;
            _track.color = on ? UiTheme.Accent : UiTheme.TrackOff;
            float x = on ? TrackW - Pad - KnobD / 2f : Pad + KnobD / 2f;
            var target = new Vector2(x, 0f);
            if (_slide != null) { StopCoroutine(_slide); _slide = null; }
            // 코드 경유 isOn 변경은 비활성 상태에서도 발화 — 코루틴 불가 시 즉시 반영
            if (animate && isActiveAndEnabled)
                _slide = StartCoroutine(SlideTo(target));
            else
                _knob.anchoredPosition = target;
        }

        IEnumerator SlideTo(Vector2 target)
        {
            var from = _knob.anchoredPosition;
            for (float t = 0f; t < SlideDuration; t += Time.unscaledDeltaTime)
            {
                float u = t / SlideDuration;
                _knob.anchoredPosition = Vector2.Lerp(from, target, u * u * (3f - 2f * u));
                yield return null;
            }
            _knob.anchoredPosition = target;
            _slide = null;
        }

        void OnDisable()
        {
            // 퇴장 중이던 슬라이드 즉시 확정 (재활성 시 어긋난 노브 방지)
            if (_slide != null) { StopCoroutine(_slide); _slide = null; }
            if (_toggle != null && _knob != null && _track != null)
                Refresh(false);
        }
    }
}
