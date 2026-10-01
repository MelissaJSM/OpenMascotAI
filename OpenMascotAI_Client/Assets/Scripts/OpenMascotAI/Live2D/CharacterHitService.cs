// ──────────────────────────────────────────────────────────────────────────────
// Live2D/CharacterHitService.cs
// 커서가 캐릭터 실루엣 위인지·어느 파츠인지 판정하는 서비스(2D: Cubism AABB+삼각형, 3D: 본 콜라이더 Physics.Raycast). 프레임당 결과 캐시.
// UiRuntimeBootstrap.Core가 캐릭터 교체마다 Bind(LoadedCharacter, cam)하고, 클릭스루(ClickThroughController)·드래그·우클릭·휠 배율 컨트롤러가
// IsPointOnCharacter/TryHitPart를 부른다. 메인 스레드 전용.
// EN: Silhouette/part hit test shared by click-through, drag, context-menu and scale controllers — Cubism AABB then triangle test for 2D,
//     bone-collider raycast for 3D — with a per-frame result cache. Rebound on every character switch by UiRuntimeBootstrap.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework.Raycasting;
using Live2D.Cubism.Rendering;
using OpenMascotAI.Characters;
using OpenMascotAI.Characters.Vrm;
using UnityEngine;

namespace OpenMascotAI.Live2D
{
    /// <summary>
    /// 실루엣 히트 판정. 1차: CubismRaycaster AABB(전 드로어블 Precision=BoundingBox 유지,
    /// SDK 빠른 경로). 2차: AABB 통과 후보만 캐시된 인덱스로 삼각형 내부 판정(무할당).
    /// 프레임당 결과 캐시 — 여러 소비자(클릭스루/드래그/터치)가 공유.
    /// </summary>
    public class CharacterHitService : MonoBehaviour
    {
        /// <summary>드로어블별 삼각형 판정 재료 — 정적 인덱스와 매 프레임 갱신되는 Mesh를 가진 렌더러.</summary>
        struct MeshCache
        {
            public int[] Indices;          // 정적 토폴로지 (Bind에서 1회 복사)
            public CubismRenderer Renderer; // 매 프레임 갱신되는 Mesh 보유
        }

        CubismRaycaster _raycaster;
        Camera _cam;
        // Bind에서 모델의 레이캐스터블 개수만큼 재할당 — SDK Raycast는 버퍼가 차면
        // 순회를 중단하므로 밀집 지점에서 뒤쪽 드로어블이 누락되지 않게 한다.
        CubismRaycastHit[] _hits = new CubismRaycastHit[16];
        readonly Dictionary<CubismDrawable, MeshCache> _meshCache = new();
        // Mesh.GetVertices용 공유 버퍼 — Bind에서 최대 정점 수로 capacity 확보해 무할당.
        readonly List<Vector3> _vertexScratch = new();

        // 프레임 캐시: 같은 프레임·같은 좌표(1px 미만) 질의는 계산하지 않고 아래 값을 돌려준다.
        int _cachedFrame = -1;
        Vector2 _cachedPos;
        bool _cachedResult;
        CubismDrawable _cachedDrawable;
        Vector3 _cachedWorldPos;   // 2D 히트점(월드) — 민감 영역 분류용(스펙 2026-09-09 §3-4)
        LoadedCharacter _character;   // 현재 바인드된 캐릭터(종류·루트·민감 영역·매니페스트)
        string _cachedPartId;         // 3D 전용 캐시(파츠 토큰) — 2D는 TryHitPart가 매번 다시 계산
        readonly RaycastHit[] _physHits = new RaycastHit[16];   // 3D Physics.RaycastNonAlloc 버퍼

        /// <summary>현재 캐릭터에 바인드 — 종류별 판정기(2D: CubismRaycaster+삼각형, 3D: 본 콜라이더 Physics.Raycast).</summary>
        public void Bind(LoadedCharacter character, Camera cam)
        {
            _character = character;
            _cam = cam;
            _cachedFrame = -1; _cachedPartId = null; _cachedDrawable = null;
            _meshCache.Clear(); _raycaster = null;
            if (character != null && character.Kind == CharacterKind.Live2D) BindLive2D(character.Root);
        }

        /// <summary>2D 바인드: 레이캐스터 확보·Precision 통일·히트 버퍼 크기·드로어블 인덱스 캐시·정점 버퍼 capacity를 1회 준비한다(이후 무할당).</summary>
        void BindLive2D(GameObject model)
        {
            _raycaster = model != null ? model.GetComponent<CubismRaycaster>() : null;
            if (model == null) return;

            // 씬에 레이캐스터가 없는 캐릭터 대비 — 추가 시 Start()의 Refresh()가
            // 아래 정규화 이후에 돌므로 캐시가 올바르게 잡힌다.
            if (_raycaster == null) _raycaster = model.AddComponent<CubismRaycaster>();

            // 런타임 Precision 통일: AABB 1차 필터로만 쓰므로 BoundingBox 유지가 목적.
            // 한계: 캐릭터 교체 시에는 새 모델 인스턴스에 CubismRaycastable이 씬 수준으로
            // 존재해야 하며, 기존 raycaster 재사용 시 내부 캐시(Refresh)가 자동 갱신되지
            // 않는다 — 교체 시스템 도입 시 raycaster 재생성이 필요하다.
            var raycastables = model.GetComponentsInChildren<CubismRaycastable>(true);
            foreach (var rc in raycastables)
                rc.Precision = CubismRaycastablePrecision.BoundingBox;

            // 히트 버퍼를 레이캐스터블 개수에 맞춰 확보 — SDK Raycast는 버퍼가 차면
            // 순회를 중단하므로 후보 누락을 막는다. (Bind 1회 할당 — 무할당 원칙 유지)
            var bufferSize = Mathf.Max(16, raycastables.Length);
            if (_hits.Length < bufferSize) _hits = new CubismRaycastHit[bufferSize];

            var maxIndex = 0;
            foreach (var d in model.GetComponentsInChildren<CubismDrawable>(true))
            {
                var indices = d.Indices; // 정적 토폴로지 1회 캐시 (getter는 호출마다 새 배열 할당)
                _meshCache[d] = new MeshCache
                {
                    Indices = indices,
                    Renderer = d.GetComponent<CubismRenderer>(),
                };
                for (int i = 0; i < indices.Length; i++)
                    if (indices[i] > maxIndex) maxIndex = indices[i];
            }
            if (_vertexScratch.Capacity < maxIndex + 1)
                _vertexScratch.Capacity = maxIndex + 1;
        }

        /// <summary>스크린 좌표가 캐릭터 실루엣 위인지. 프레임당 동일 좌표는 캐시.</summary>
        public bool IsPointOnCharacter(Vector2 screenPos) => TryHitPart(screenPos, out _);

        /// <summary>파츠 ID: 2D = 드로어블 이름(단, 자동 영역 안이면 "Chest"/"LowerBody"/"Head"/"Body" 토큰 — 민감 터치 §3-4·자동 파츠 그룹 §4),
        /// 3D = 본 그룹 토큰(VrmBoneGroups). 없으면 null. 반환값 = 캐릭터 위 여부.</summary>
        public bool TryHitPart(Vector2 screenPos, out string partId)
        {
            if (_character != null && _character.Kind == CharacterKind.Vrm) return TryHitVrm(screenPos, out partId);
            var ok = TryHit(screenPos, out var d);
            partId = d != null ? d.name : null;
            if (ok && d != null) partId = ClassifyAutoRegion(d) ?? partId;
            return ok;
        }

        /// <summary>히트점을 모델 좌표로 바꿔 자동 영역 4종(머리·몸·가슴·아래)에 넣어 본다. 사용자가 드로어블을 지정한 그룹은 그 그룹의 자동 영역을 끈다(매니페스트를 매번 본다 —
        /// 매핑 창에서 지정한 직후에도 반영). 지정 드로어블 > 자동 영역(민감 터치 스펙 §3-4) — 머리·몸 기하 영역은 사용자가 어느 그룹에든 직접 지정한 드로어블을
        /// 가리지 않는다(판정은 Live2DSensitiveRegions.ClassifyRespectingPrefixes에 있다). HitTriangles와 같은 변환(드로어블 transform = 모델 로컬)을 쓴다.</summary>
        string ClassifyAutoRegion(CubismDrawable d)
        {
            var regions = _character?.SensitiveRegions; var m = _character?.Manifest;
            if (regions == null || m == null) return null;
            Vector2 local = d.transform.InverseTransformPoint(_cachedWorldPos);
            return regions.ClassifyRespectingPrefixes(local, m, d.name);
        }

        /// <summary>3D 판정: 카메라 레이로 본 콜라이더(VrmHitZone)를 모두 맞혀 HitBeats 우선순위로 하나를 고른다. 현재 캐릭터 루트 밖의 콜라이더는 무시.</summary>
        bool TryHitVrm(Vector2 screenPos, out string partId)
        {
            if (Time.frameCount == _cachedFrame && (screenPos - _cachedPos).sqrMagnitude < 1f) { partId = _cachedPartId; return _cachedResult; }
            partId = null; bool result = false;
            if (_cam != null && _character != null && _character.Root != null)
            {
                var ray = _cam.ScreenPointToRay(screenPos);
                // 물리는 스크립트 시뮬레이션이고 자동 동기화도 꺼져 있다(P32 — ProjectSettings/DynamicsManager). 본을 따라 움직인 히트 콜라이더 위치를
                // 레이캐스트 전에 물리 세계로 반영한다 — 빠지면 터치 판정이 로드 때 자세에 굳는다. 같은 프레임·같은 좌표는 위 캐시가 걸러 프레임당 한 번꼴.
                Physics.SyncTransforms();
                int n = Physics.RaycastNonAlloc(ray, _physHits, 100f);
                float best = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    var zone = _physHits[i].collider != null ? _physHits[i].collider.GetComponent<VrmHitZone>() : null;
                    if (zone == null || !zone.transform.IsChildOf(_character.Root.transform)) continue;
                    // 민감 구(가슴/아래)는 몸통 캡슐 안에 겹쳐 있어 거리만으로는 캡슐이 항상 이긴다 — 우선순위 비교(VrmBoneGroups.HitBeats)
                    if (VrmBoneGroups.HitBeats(zone.Group, _physHits[i].distance, partId, best)) { best = _physHits[i].distance; partId = zone.Group; result = true; }
                }
            }
            _cachedFrame = Time.frameCount; _cachedPos = screenPos; _cachedResult = result; _cachedPartId = partId; _cachedDrawable = null;
            return result;
        }

        /// <summary>2D 전용 — 히트 드로어블. 종류 무관 판정은 TryHitPart를 쓴다.</summary>
        public bool TryHit(Vector2 screenPos, out CubismDrawable drawable)
        {
            // 같은 프레임 내 소비자(클릭스루/드래그)가 같은 마우스 좌표를 질의하는 용도 — 서브픽셀 지터 흡수
            if (Time.frameCount == _cachedFrame && (screenPos - _cachedPos).sqrMagnitude < 1f)
            {
                drawable = _cachedDrawable;
                return _cachedResult;
            }

            drawable = null;
            var result = false;
            if (_raycaster != null && _cam != null)
            {
                var ray = _cam.ScreenPointToRay(screenPos);
                var count = _raycaster.Raycast(ray, _hits); // 1차: AABB
                for (int i = 0; i < count; i++)
                {
                    var d = _hits[i].Drawable;
                    if (d == null) continue;
                    if (HitTriangles(d, _hits[i].WorldPosition)) // 2차: 삼각형
                    {
                        drawable = d;
                        _cachedWorldPos = _hits[i].WorldPosition;
                        result = true;
                        break;
                    }
                }
            }

            _cachedFrame = Time.frameCount;
            _cachedPos = screenPos;
            _cachedResult = result;
            _cachedDrawable = drawable;
            // VRM 전용 캐시 상태(TryHitVrm이 읽는다). 2D의 partId는 TryHitPart가 매 호출 다시 계산한다 — 민감 영역 토큰이
            // 드로어블 이름을 대체할 수 있어서(스펙 2026-09-09 §3-4) 이 필드를 2D 빠른 경로로 쓰면 토큰이 사라진다.
            _cachedPartId = drawable != null ? drawable.name : null;
            return result;
        }

        /// <summary>2차 정밀 판정: 드로어블의 현재 Mesh 삼각형 중 하나라도 점을 품으면 true. 숨겨진(MeshRenderer.enabled=false) 드로어블은 false.</summary>
        bool HitTriangles(CubismDrawable d, Vector3 worldPoint)
        {
            if (!_meshCache.TryGetValue(d, out var cache)
                || cache.Indices == null || cache.Renderer == null)
            {
                return false;
            }

            // 비표시 드로어블 차단 — SDK는 가시성 변화 시 MeshRenderer.enabled만 토글한다
            // (CubismRenderer.UpdateVisibility). 표정 전환으로 숨긴 파츠 위 클릭 방지.
            if (cache.Renderer.MeshRenderer == null || !cache.Renderer.MeshRenderer.enabled)
                return false;

            // CubismDrawable.VertexPositions getter는 호출마다 새 배열을 할당하므로 쓰지 않는다.
            // 렌더러 Mesh는 SDK가 매 프레임 동기화하며(OnDrawableVertexPositionsDidChange),
            // SDK의 Triangles 판정(CubismRaycaster.RaycastDrawable)도 같은 Mesh를 읽는다.
            var mesh = cache.Renderer.Mesh;
            if (mesh == null) return false;
            mesh.GetVertices(_vertexScratch); // 기존 버퍼 재사용 — 무할당

            var indices = cache.Indices;
            var vertexCount = _vertexScratch.Count;
            Vector2 p = d.transform.InverseTransformPoint(worldPoint);

            for (int i = 0; i + 2 < indices.Length; i += 3)
            {
                int i0 = indices[i], i1 = indices[i + 1], i2 = indices[i + 2];
                if (i0 >= vertexCount || i1 >= vertexCount || i2 >= vertexCount) continue;
                Vector2 a = _vertexScratch[i0];
                Vector2 b = _vertexScratch[i1];
                Vector2 c = _vertexScratch[i2];
                if (PointInTriangle(p, a, b, c)) return true;
            }
            return false;
        }

        /// <summary>외적 부호 판정 — 세 변에 대한 p의 부호가 모두 같으면 내부(경계 포함).</summary>
        static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(p, a, b);
            float d2 = Cross(p, b, c);
            float d3 = Cross(p, c, a);
            bool hasNeg = d1 < 0f || d2 < 0f || d3 < 0f;
            bool hasPos = d1 > 0f || d2 > 0f || d3 > 0f;
            // 부호가 섞이면 외부. 셋 다 0이면 퇴화 삼각형(면적 0) — SDK의 det≈0 스킵과 동치로 제외.
            return !(hasNeg && hasPos) && (hasNeg || hasPos);
        }

        /// <summary>(a−p)×(b−p)의 z 성분 — p가 변 ab의 어느 쪽인지.</summary>
        static float Cross(Vector2 p, Vector2 a, Vector2 b)
        {
            return (a.x - p.x) * (b.y - p.y) - (a.y - p.y) * (b.x - p.x);
        }
    }
}
