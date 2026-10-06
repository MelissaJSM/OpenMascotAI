// ──────────────────────────────────────────────────────────────────────────────
// Live2D/CharacterScreenBoundsProvider.cs
// 캐릭터(2D/3D) 렌더러 바운즈를 스크린 Rect로 투영해 캐시하는 공급자 — 위성 UI(말풍선·입력창·감정 카드) 배치의 입력.
// UiRuntimeBootstrap.Core가 캐릭터 교체마다 Bind(root, cam)하고, SatelliteLayoutEngine.LateUpdate가 NeedsRecalculate/Recalculate로 구동한다.
// 3D는 StablePose로 바인드 직후 포즈를 루트 로컬 박스로 고정하고, 원시 Rect는 Layout.BoundsStabilizer로 미세 진동을 흡수한다.
// 머리 기준 배치(2026-10-06)의 재료도 여기서 낸다 — 쉬는 자세의 실루엣(높이별 가로 범위)과 머리 윗선을 한 번 잡아 두고(Characters/CharacterSilhouette),
// 캐릭터 루트의 스크린 위치·배율만 매번 다시 잰다.
// EN: Projects the character's renderer bounds to a cached screen Rect for satellite-UI layout. Rebound per character by UiRuntimeBootstrap,
//     driven by SatelliteLayoutEngine; 3D uses a captured stable pose box, and BoundsStabilizer damps idle-motion jitter.
//     Also supplies the head-anchored layout inputs: a rest-pose silhouette profile and head-top line captured once
//     (CharacterSilhouette), re-anchored each time to the root's current screen position and scale.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Characters;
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
        bool _stableSeen;   // 이 캐릭터의 고정 박스를 한 번이라도 잡았는가 — 첫 캡처 전에는 바운즈를 내놓지 않는다(Recalculate 참조)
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

        // ── 머리 기준 배치 재료: 쉬는 자세의 실루엣·머리 윗선 ──
        // 프로필 좌표 = (캡처 시점 스크린 px − 루트의 스크린 위치) ÷ (루트 로컬 1단위의 px). 루트를 옮기거나 배율을 바꿔도
        // 원점·배율만 다시 재면 같은 프로필을 그대로 쓴다(모션으로 팔·머리카락이 움직여도 위성 UI는 출렁이지 않는다).
        LoadedCharacter _character;      // 실루엣을 뽑을 캐릭터. null이면 캐릭터 사각형 기준 배치만
        SilhouetteProfile _silhouette;   // 아직 못 잡았거나 실패했으면 null
        bool _anchorCaptured;            // 이 캐릭터에서 한 번이라도 잡았는가 — 2D는 바인드 뒤 한 번만 잡는다
        bool _headTopKnown; float _headTopProfileY;   // 머리 윗선(프로필 좌표 y)

        /// <summary>쉬는 자세 실루엣(프로필 좌표). 아직 못 잡았거나 실패했으면 null — 소비자는 캐릭터 사각형으로 돌아간다.</summary>
        public SilhouetteProfile Silhouette => _silhouette;
        /// <summary>프로필 원점(캐릭터 루트)의 스크린 위치(px) — 마지막 Recalculate 기준.</summary>
        public Vector2 SilhouetteOrigin { get; private set; }
        /// <summary>프로필 단위 1의 스크린 px — 마지막 Recalculate 기준. 0이면 실루엣·머리 윗선을 쓸 수 없다.</summary>
        public float SilhouetteScale { get; private set; }
        /// <summary>머리 윗선을 아는가(얼굴을 못 찾은 2D 모델·머리 본이 없는 3D 모델은 false).</summary>
        public bool HasHeadTop { get; private set; }
        /// <summary>머리 윗선의 스크린 y(px) — HasHeadTop일 때만 유효.</summary>
        public float HeadTopScreenY { get; private set; }

        /// <summary>캐릭터 교체 시 재바인드: 렌더러 목록을 다시 모으고 고정 박스·스냅샷·안정화 상태·실루엣을 초기화한다. model=null이면 바운즈 없음.
        /// character는 실루엣·머리 윗선을 뽑을 캐릭터(model이 그 루트) — null이면 캐릭터 사각형 기준 배치만 한다.</summary>
        public void Bind(GameObject model, Camera cam, LoadedCharacter character = null)
        {
            _model = model;
            _cam = cam;
            _character = character;
            _renderers = model != null ? model.GetComponentsInChildren<Renderer>(true) : null;
            HasBounds = false;
            _stableCaptured = false; _stableSeen = false; _bindFrame = Time.frameCount;
            _silhouette = null; _anchorCaptured = false; _headTopKnown = false;
            HasHeadTop = false; SilhouetteScale = 0f;
            _snapshotValid = false;
            // 모델 교체 시 이전 모델의 안정화 상태를 들고 가면 첫 프레임에 엉뚱한
            // 위치에서 스무딩이 시작된다 — 새 원시값을 즉시 채택하도록 초기화.
            _stabilizer.Reset();
        }

        /// <summary>
        /// 캐릭터를 순간이동시킨 직후(교체 뒤 저장 위치·배율 복원)에 부른다 — 평활 이력을 버려 다음 Recalculate가 새 자리를 그대로 채택한다.
        /// Bind의 초기화만으로는 부족하다: Bind는 복원보다 앞이라 그때 채택하는 값은 로더 기본 자리(화면 중앙·배율 1)이고,
        /// 복원 뒤 Rect가 거기서부터 평활(SmoothFactor)로 따라오느라 위성 UI가 화면 중앙에서 캐릭터 옆까지 미끄러져 온다.
        /// </summary>
        public void SnapToCurrent() { _stabilizer.Reset(); _snapshotValid = false; }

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

            // 고정 박스를 아직 못 잡은 호출(바인드·재캡처 뒤 몇 프레임 + 캡처하는 그 호출)인가 — 아래에서 평활을 건너뛰는 데 쓴다.
            bool settling = StablePose && !_stableCaptured;
            bool stableCapturedNow = false;
            if (StablePose)
            {
                // 캡처: 바인드 뒤 몇 프레임 지난 첫 계산에서 현재 월드 바운즈 8코너를 루트 로컬로 저장.
                // 적용: 이후엔 저장된 로컬 코너를 현재 루트 transform으로 되돌려 월드 박스를 만든다 — 포즈 변화는 무시, 이동·배율·요만 따라간다.
                if (!_stableCaptured && Time.frameCount >= _bindFrame + StableCaptureDelayFrames)
                {
                    var min0 = bounds.min; var max0 = bounds.max; var mt = _model.transform;
                    for (int i = 0; i < 8; i++)
                        _stableLocal[i] = mt.InverseTransformPoint(new Vector3((i & 1) == 0 ? min0.x : max0.x, (i & 2) == 0 ? min0.y : max0.y, (i & 4) == 0 ? min0.z : max0.z));
                    _stableCaptured = true; _stableSeen = true; stableCapturedNow = true;
                }
                if (_stableCaptured)
                {
                    var mt = _model.transform;
                    var wb = new Bounds(mt.TransformPoint(_stableLocal[0]), Vector3.zero);
                    for (int i = 1; i < 8; i++) wb.Encapsulate(mt.TransformPoint(_stableLocal[i]));
                    bounds = wb;
                }
                else if (!_stableSeen)
                {
                    // 새 캐릭터의 첫 고정 박스를 기다리는 몇 프레임 — 이때의 바운즈는 T포즈에서 쉬는 자세로 자리 잡는 중의 값이라 내놓지 않는다.
                    // 내놓으면 위성 UI가 "임시 자리(팔 벌린 폭 옆) → 머리 기준 자리"로 두 번 옮겨 다닌다. 발밑 계산(배율 컨트롤러 Bind)용 WorldBounds만 갱신한다.
                    // (재캡처 대기는 다르다 — 이미 잡아 둔 실루엣이 있으니 지금 바운즈로 계속 따라간다.)
                    WorldBounds = bounds;
                    return;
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
            // 실루엣·머리 윗선: 3D는 고정 박스를 잡는 그 호출에서 함께(같은 자세), 2D는 바인드 뒤 첫 계산(쉬는 자세)에서 한 번만 잡는다.
            if (_character != null && (StablePose ? stableCapturedNow : !_anchorCaptured)) CaptureAnchor(rawRect);
            UpdateAnchorOnScreen();
            // 드래그(프레임당 수 px 이상 이동)는 데드밴드(4px)를 즉시 넘겨 그대로
            // 통과하므로 지연 없이 따라간다. idle 모션의 1~3px 미세 진동만 흡수되고,
            // 그보다 큰 변화는 SmoothFactor(0.35) 평활로 수 프레임 내 부드럽게 수렴한다.
            // 단, 고정 박스를 잡는 중(settling)에는 원시값을 그대로 채택한다 — 이때의 변화는 흔들림이 아니라 "자세가 자리 잡는 중"이다
            // (교체 첫 프레임의 3D 바운즈는 T포즈 기준이라 팔 너비만큼 넓다). 평활로 따라가면 박스를 잡은 뒤에도 위성 UI가 10프레임쯤 미끄러진다.
            if (settling) _stabilizer.Reset();
            ScreenRect = _stabilizer.Apply(rawRect);
            HasBounds = true;
        }

        /// <summary>지금 자세의 실루엣과 머리 윗선을 프로필 좌표로 잡아 둔다. rawRect = 지금 바운즈의 스크린 사각형(프로필 세로 범위로 쓴다).
        /// 실패(읽을 수 없는 메시 등)하면 둘 다 비우고 경고 한 줄 — 배치는 캐릭터 사각형 기준으로 돌아간다.</summary>
        void CaptureAnchor(Rect rawRect)
        {
            _anchorCaptured = true;
            _silhouette = null; _headTopKnown = false;
            if (!TryRootOnScreen(out var origin, out float pxPerUnit)) return;
            try
            {
                var toProfile = SilhouetteProfile.WorldToProfile(_cam.projectionMatrix * _cam.worldToCameraMatrix,
                    _cam.pixelWidth, _cam.pixelHeight, origin, pxPerUnit);
                float pad = rawRect.height * 0.02f + 2f;   // 바운즈는 8코너 투영이라 메시보다 조금 넉넉하다 — 그래도 한 뼘 더
                _silhouette = CharacterSilhouette.Build(_character, toProfile,
                    (rawRect.yMin - pad - origin.y) / pxPerUnit, (rawRect.yMax + pad - origin.y) / pxPerUnit);
                if (CharacterSilhouette.TryHeadTopWorld(_character, out var top))
                {
                    _headTopProfileY = toProfile.MultiplyPoint(top).y;
                    _headTopKnown = true;
                }
            }
            catch (System.Exception e)
            {
                _silhouette = null; _headTopKnown = false;
                Debug.LogWarning("[SatelliteLayout] 실루엣을 잡지 못해 캐릭터 사각형 기준으로 배치합니다: " + e.Message);   // loc-ignore 진단 로그
            }
        }

        /// <summary>잡아 둔 실루엣·머리 윗선을 지금 루트의 스크린 위치·배율에 맞춘다(평활 없음 — 끌기·배율 변경을 그대로 따라간다).</summary>
        void UpdateAnchorOnScreen()
        {
            if ((_silhouette == null && !_headTopKnown) || !TryRootOnScreen(out var origin, out float pxPerUnit))
            {
                SilhouetteScale = 0f; HasHeadTop = false;
                return;
            }
            SilhouetteOrigin = origin; SilhouetteScale = pxPerUnit;
            HasHeadTop = _headTopKnown;
            HeadTopScreenY = origin.y + _headTopProfileY * pxPerUnit;
        }

        /// <summary>캐릭터 루트의 스크린 위치와 루트 로컬 1단위의 px(카메라 오른쪽 방향으로 잰다). 루트가 카메라 뒤거나 배율이 0이면 false.</summary>
        bool TryRootOnScreen(out Vector2 origin, out float pxPerUnit)
        {
            var t = _model.transform;
            Vector3 o = _cam.WorldToScreenPoint(t.position);
            Vector3 u = _cam.WorldToScreenPoint(t.position + _cam.transform.right * t.lossyScale.x);
            origin = o; pxPerUnit = u.x - o.x;
            return o.z > 0f && pxPerUnit > 1e-3f;
        }
    }
}
