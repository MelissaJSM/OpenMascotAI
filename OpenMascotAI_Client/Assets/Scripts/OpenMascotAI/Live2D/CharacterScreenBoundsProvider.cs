// ──────────────────────────────────────────────────────────────────────────────
// Live2D/CharacterScreenBoundsProvider.cs
// 캐릭터(2D/3D) 렌더러 바운즈를 스크린 Rect로 투영해 캐시하는 공급자 — 위성 UI(말풍선·입력창·감정 카드) 배치의 입력.
// UiRuntimeBootstrap.Core가 캐릭터 교체마다 Bind(root, cam)하고, SatelliteLayoutEngine.LateUpdate가 NeedsRecalculate/Recalculate로 구동한다.
// 3D는 StablePose로 바인드 직후 포즈를 루트 로컬 박스로 고정하고, 원시 Rect는 Layout.BoundsStabilizer로 미세 진동을 흡수한다.
// EN: Projects the character's renderer bounds to a cached screen Rect for satellite-UI layout. Rebound per character by UiRuntimeBootstrap,
//     driven by SatelliteLayoutEngine; 3D uses a captured stable pose box, and BoundsStabilizer damps idle-motion jitter.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using UnityEngine;

namespace OpenMascotAI.Live2D
{
    /// <summary>
    /// Live2D 모델의 월드 바운드를 스크린 Rect로 계산해 캐시한다.
    /// 계산은 SatelliteLayoutEngine.LateUpdate가 Recalculate()를 호출해 구동한다(자체 Update 없음 —
    /// 중복 계산 방지). 엔진은 <see cref="NeedsRecalculate"/>(모델 transform·화면 크기 변화, O(1))가
    /// 참이거나 주기 폴링 시점에만 Renderer 순회를 돌린다. 다른 모든 컨트롤러는 이 값을 소비한다
    /// (캐릭터 비의존 — 모델 참조만 갈아끼우면 됨).
    /// </summary>
    public class CharacterScreenBoundsProvider : MonoBehaviour
    {
        GameObject _model;
        Camera _cam;
        Renderer[] _renderers;   // Bind 시점의 루트 밑 렌더러 전부(비활성 포함) — 매 Recalculate에서 enabled만 합친다
        // 4차 공사(R8): idle 모션의 미세 진동으로 위성 UI(말풍선/입력창/이모티콘)가
        // 출렁이는 문제 — 원시 Rect를 그대로 쓰지 않고 안정화 계층을 거친다.
        readonly BoundsStabilizer _stabilizer = new BoundsStabilizer();

        /// <summary>
        /// 3D(VRM): 포즈에 따라 매 프레임 변하는 SkinnedMesh 바운즈 대신, 바인드 후 안정된 첫 포즈(A포즈·시선 중립)를 한 번 캡처해
        /// 루트 로컬 고정 박스로 쓴다(루트 이동·배율·요 회전만 따라감). 머리 회전·스프링본·호흡이 위성 UI를 흔들지 않게(2026-08-18 스모크).
        /// </summary>
        public bool StablePose;
        bool _stableCaptured; int _bindFrame; readonly Vector3[] _stableLocal = new Vector3[8];   // 고정 박스 8코너(루트 로컬)·캡처 여부·바인드 프레임
        const int StableCaptureDelayFrames = 6;   // 로드 프레임의 T포즈·스프링본 초기 출렁임을 피해 A포즈가 잡힌 뒤 캡처(스프링본 리셋 뒤 한두 프레임 여유 포함, 2026-08-18)

        /// <summary>틸트/배율 변경 등으로 고정 박스를 다시 잡아야 할 때.</summary>
        public void RecaptureStable() { _stableCaptured = false; _bindFrame = Time.frameCount; _snapshotValid = false; }

        // 변경 감지 스냅샷 — 마지막 Recalculate 시점의 모델 transform·화면 크기. NeedsRecalculate()가 비교한다.
        bool _snapshotValid; Vector3 _snapPos, _snapScale; Quaternion _snapRot; int _snapW, _snapH;

        /// <summary>마지막 Recalculate가 유효한 바운즈를 냈는가. false면 ScreenRect/WorldBounds는 옛 값.</summary>
        public bool HasBounds { get; private set; }
        /// <summary>스크린 픽셀 Rect (원점 좌하단).</summary>
        public Rect ScreenRect { get; private set; }
        /// <summary>월드 바운드 (발밑 계산 등에 사용).</summary>
        public Bounds WorldBounds { get; private set; }
        /// <summary>투영에 쓰는 카메라(소비자가 같은 카메라로 역변환할 때).</summary>
        public Camera Cam => _cam;

        /// <summary>캐릭터 교체 시 재바인드: 렌더러 목록을 다시 모으고 고정 박스·스냅샷·안정화 상태를 초기화한다. model=null이면 바운즈 없음.</summary>
        public void Bind(GameObject model, Camera cam)
        {
            _model = model;
            _cam = cam;
            _renderers = model != null ? model.GetComponentsInChildren<Renderer>(true) : null;
            HasBounds = false;
            _stableCaptured = false; _bindFrame = Time.frameCount;
            _snapshotValid = false;
            // 모델 교체 시 이전 모델의 안정화 상태를 들고 가면 첫 프레임에 엉뚱한
            // 위치에서 스무딩이 시작된다 — 새 원시값을 즉시 채택하도록 초기화.
            _stabilizer.Reset();
        }

        /// <summary>
        /// 마지막 Recalculate 이후 입력이 바뀌어 재계산이 필요한지 — 모델 transform(위치·배율·회전)·
        /// 화면 크기·Bind/RecaptureStable·안정 포즈 캡처 대기. Renderer 순회 없이 O(1).
        /// 모델 transform 밖의 변화(아이들 모션의 드로어블 이동 등)는 잡지 못하므로 호출자가 주기 폴링을 겸한다.
        /// </summary>
        public bool NeedsRecalculate()
        {
            if (!_snapshotValid) return true;
            if (_model == null) return HasBounds;          // 모델이 사라졌으면 HasBounds를 내리기 위해 1회
            if (StablePose && !_stableCaptured) return true; // 고정 박스 캡처 대기 중(바인드 직후 수 프레임)
            var t = _model.transform;
            return t.position != _snapPos || t.lossyScale != _snapScale || t.rotation != _snapRot
                || Screen.width != _snapW || Screen.height != _snapH;
        }

        /// <summary>NeedsRecalculate 비교용으로 지금의 모델 transform·화면 크기를 기록한다.</summary>
        void Snapshot()
        {
            _snapW = Screen.width; _snapH = Screen.height;
            if (_model == null) { _snapshotValid = false; return; }
            var t = _model.transform;
            _snapPos = t.position; _snapScale = t.lossyScale; _snapRot = t.rotation;
            _snapshotValid = true;
        }

        /// <summary>드래그/스케일 직후 같은 프레임에 최신값이 필요할 때 직접 호출.
        /// 순서: 스냅샷 → 켜진 렌더러 합집합 → (StablePose면 고정 박스 캡처/적용) → 8코너 스크린 투영 → 안정화 → ScreenRect.</summary>
        public void Recalculate()
        {
            HasBounds = false;
            Snapshot();
            if (_model == null || _cam == null || _renderers == null) return;

            var has = false;
            var bounds = new Bounds();
            foreach (var r in _renderers)
            {
                if (r == null || !r.enabled) continue;
                if (!has) { bounds = r.bounds; has = true; }
                else bounds.Encapsulate(r.bounds);
            }
            if (!has) return;

            if (StablePose)
            {
                // 캡처: 바인드 뒤 몇 프레임 지난 첫 계산에서 현재 월드 바운즈 8코너를 루트 로컬로 저장.
                // 적용: 이후엔 저장된 로컬 코너를 현재 루트 transform으로 되돌려 월드 박스를 만든다 — 포즈 변화는 무시, 이동·배율·요만 따라간다.
                if (!_stableCaptured && Time.frameCount >= _bindFrame + StableCaptureDelayFrames)
                {
                    var min0 = bounds.min; var max0 = bounds.max; var mt = _model.transform;
                    for (int i = 0; i < 8; i++)
                        _stableLocal[i] = mt.InverseTransformPoint(new Vector3((i & 1) == 0 ? min0.x : max0.x, (i & 2) == 0 ? min0.y : max0.y, (i & 4) == 0 ? min0.z : max0.z));
                    _stableCaptured = true;
                }
                if (_stableCaptured)
                {
                    var mt = _model.transform;
                    var wb = new Bounds(mt.TransformPoint(_stableLocal[0]), Vector3.zero);
                    for (int i = 1; i < 8; i++) wb.Encapsulate(mt.TransformPoint(_stableLocal[i]));
                    bounds = wb;
                }
            }

            WorldBounds = bounds;
            var min = bounds.min;
            var max = bounds.max;
            // 8코너 투영 (원근 카메라 대응)
            Vector2 sMin = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 sMax = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    (i & 1) == 0 ? min.x : max.x,
                    (i & 2) == 0 ? min.y : max.y,
                    (i & 4) == 0 ? min.z : max.z);
                var s = _cam.WorldToScreenPoint(corner);
                sMin = Vector2.Min(sMin, s);
                sMax = Vector2.Max(sMax, s);
            }
            var rawRect = Rect.MinMaxRect(sMin.x, sMin.y, sMax.x, sMax.y);
            // 드래그(프레임당 수 px 이상 이동)는 데드밴드(4px)를 즉시 넘겨 그대로
            // 통과하므로 지연 없이 따라간다. idle 모션의 1~3px 미세 진동만 흡수되고,
            // 그보다 큰 변화는 SmoothFactor(0.35) 평활로 수 프레임 내 부드럽게 수렴한다.
            ScreenRect = _stabilizer.Apply(rawRect);
            HasBounds = true;
        }
    }
}
