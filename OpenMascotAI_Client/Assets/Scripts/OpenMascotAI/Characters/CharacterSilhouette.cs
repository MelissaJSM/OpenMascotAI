// ──────────────────────────────────────────────────────────────────────────────
// Characters/CharacterSilhouette.cs
// 로드된 캐릭터(2D·3D)의 "지금 자세" 메시에서 실루엣 프로필(높이별 가로 범위)과 머리 윗선을 뽑는다 — 위성 UI 머리 기준 배치의 재료.
// 2D는 켜진 Cubism 드로어블의 삼각형, 3D는 켜진 렌더러의 메시(스킨 메시는 BakeMesh로 현재 포즈)를 쓴다.
// Live2D/CharacterScreenBoundsProvider가 쉬는 자세일 때 한 번 불러 고정해 두고, 프로필은 Layout/SilhouetteProfile에 담긴다.
// EN: Extracts a silhouette profile (per-row horizontal extents) and the head-top point from a loaded character's
//     current pose — Cubism drawable triangles for 2D, baked skinned meshes for 3D. Called once at rest pose by
//     CharacterScreenBoundsProvider for the head-anchored satellite layout.
// ──────────────────────────────────────────────────────────────────────────────
using Live2D.Cubism.Rendering;
using OpenMascotAI.Characters.Vrm;
using OpenMascotAI.Layout;
using UnityEngine;

namespace OpenMascotAI.Characters
{
    /// <summary>캐릭터 실루엣·머리 윗선 추출. Unity 오브젝트를 읽으므로 메인 스레드 전용이고, 한 번 부를 때 메시 크기만큼 할당한다(매 프레임용이 아니다).</summary>
    public static class CharacterSilhouette
    {
        /// <summary>프로필 행 수 기본값 — 화면 키 750px 캐릭터에서 행 하나가 약 4px.</summary>
        public const int DefaultRows = 192;

        /// <summary>
        /// 지금 자세의 메시 삼각형을 <paramref name="worldToProfile"/>(월드 → 프로필 좌표, 원근 나눗셈 포함)로 옮겨 프로필을 만든다.
        /// 꺼진 렌더러(숨긴 드로어블·아직 안 보이는 메시)는 넣지 않는다. 넣을 것이 하나도 없으면 null.
        /// </summary>
        public static SilhouetteProfile Build(LoadedCharacter c, Matrix4x4 worldToProfile, float yMin, float yMax, int rows = DefaultRows)
        {
            if (c == null || c.Root == null) return null;
            var profile = new SilhouetteProfile(yMin, yMax, rows);
            if (c.Kind == CharacterKind.Vrm) AddVrm(c, worldToProfile, profile);
            else AddLive2D(c, worldToProfile, profile);
            return profile.IsEmpty ? null : profile;
        }

        /// <summary>
        /// 머리 윗선 위의 한 점(월드) — 귀·모자·더듬이 끝이 아니라 머리통 위. 2D는 로더가 눈·입으로 잡은 머리 영역의 윗변,
        /// 3D는 머리 본의 터치용 구(VrmHitColliders)의 꼭대기. 얼굴을 못 찾은 2D 모델·머리 본이 없는 3D 모델은 false.
        /// </summary>
        public static bool TryHeadTopWorld(LoadedCharacter c, out Vector3 top)
        {
            top = default;
            if (c == null || c.Root == null) return false;
            if (c.Kind == CharacterKind.Vrm) return TryVrmHeadTop(c, out top);

            var head = c.SensitiveRegions != null ? c.SensitiveRegions.Head : null;
            if (!head.HasValue) return false;
            // 자동 영역은 드로어블 정점 좌표(모델 로컬)다 — 히트 판정(CharacterHitService.ClassifyAutoRegion)과 같이 드로어블 transform으로 월드에 올린다.
            var drawables = c.Model != null ? c.Model.Drawables : null;
            var space = drawables != null && drawables.Length > 0 && drawables[0] != null ? drawables[0].transform : c.Root.transform;
            top = space.TransformPoint(new Vector3(head.Value.center.x, head.Value.yMax, 0f));
            return true;
        }

        /// <summary>3D 머리 윗선 = Head 본 바로 밑에 붙은 터치용 구(Hit_Head)의 꼭대기(월드 위쪽). 본을 따라 움직이므로 부르는 시점의 자세 기준이다.</summary>
        static bool TryVrmHeadTop(LoadedCharacter c, out Vector3 top)
        {
            top = default;
            var bone = c.Vrm != null && c.Vrm.Humanoid != null ? c.Vrm.Humanoid.GetBoneTransform(HumanBodyBones.Head) : null;
            if (bone == null) return false;
            for (int i = 0; i < bone.childCount; i++)
            {
                var zone = bone.GetChild(i).GetComponent<VrmHitZone>();
                if (zone == null || zone.Group != VrmBoneGroups.Head) continue;
                var sphere = zone.GetComponent<SphereCollider>();
                if (sphere == null) continue;
                var s = sphere.transform.lossyScale;
                float radius = sphere.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));   // 구 콜라이더의 월드 반지름 규칙(가장 큰 축 배율)
                top = sphere.transform.TransformPoint(sphere.center) + Vector3.up * radius;
                return true;
            }
            return false;
        }

        /// <summary>2D: 켜진 드로어블의 삼각형. SDK는 가시성이 바뀌면 MeshRenderer.enabled만 토글한다 — 히트 판정·자동 영역과 같은 가시성 신호를 쓴다.</summary>
        static void AddLive2D(LoadedCharacter c, Matrix4x4 worldToProfile, SilhouetteProfile profile)
        {
            var drawables = c.Model != null ? c.Model.Drawables : null;
            if (drawables == null) return;
            foreach (var d in drawables)
            {
                var r = d != null ? d.GetComponent<CubismRenderer>() : null;
                if (r == null || r.MeshRenderer == null || !r.MeshRenderer.enabled) continue;
                // VertexPositions·Indices getter는 부를 때마다 배열을 새로 만든다 — 캡처는 한 번이라 괜찮다.
                AddMesh(d.VertexPositions, d.Indices, worldToProfile * d.transform.localToWorldMatrix, profile);
            }
        }

        /// <summary>3D: Vrm10Instance 밑의 켜진 렌더러. 스킨 메시는 지금 포즈로 구워서 읽는다. 모션 클립 인스턴스(Root/VrmaClips)는 Vrm10Instance 밖이라 빠진다.</summary>
        static void AddVrm(LoadedCharacter c, Matrix4x4 worldToProfile, SilhouetteProfile profile)
        {
            if (c.Vrm == null) return;
            var baked = new Mesh();
            try
            {
                foreach (var r in c.Vrm.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null || !r.enabled) continue;
                    Mesh mesh = null;
                    if (r is SkinnedMeshRenderer skinned)
                    {
                        if (skinned.sharedMesh == null) continue;
                        skinned.BakeMesh(baked, true);   // useScale: 구운 정점이 렌더러 transform의 로컬(배율 포함) 기준 → localToWorldMatrix로 월드
                        mesh = baked;
                    }
                    else
                    {
                        var filter = r.GetComponent<MeshFilter>();
                        if (filter != null) mesh = filter.sharedMesh;
                    }
                    if (mesh == null) continue;
                    AddMesh(mesh.vertices, mesh.triangles, worldToProfile * r.transform.localToWorldMatrix, profile);
                }
            }
            finally { LoadedCharacter.SafeDestroy(baked); }
        }

        /// <summary>메시 하나의 삼각형을 프로필에 넣는다 — 정점은 한 번씩만 옮기고(원근 나눗셈 포함) 삼각형은 그 결과를 가리킨다.</summary>
        static void AddMesh(Vector3[] vertices, int[] indices, Matrix4x4 toProfile, SilhouetteProfile profile)
        {
            if (vertices == null || indices == null || vertices.Length == 0) return;
            var points = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++) points[i] = toProfile.MultiplyPoint(vertices[i]);
            for (int i = 0; i + 2 < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                if (a < 0 || b < 0 || c < 0 || a >= points.Length || b >= points.Length || c >= points.Length) continue;
                profile.AddTriangle(points[a], points[b], points[c]);
            }
        }
    }
}
