// ──────────────────────────────────────────────────────────────────────────────
// Characters/LoadedCharacter.cs
// 로드된 캐릭터 1개의 런타임 핸들(Live2D·VRM 공용): 루트 GO·모델·드라이버·표정/모션 사전·감정 이미지·진단·소유 오브젝트 목록과 Dispose.
// LoaderContext(로더가 씬에서 받는 참조)도 여기. CharacterLoader/VrmCharacterLoader가 만들고 CharacterHost.Current로 소비자에게 전달된다.
// EN: Runtime handle for one loaded character (Live2D or VRM): root object, model, drivers, expression/motion
//     tables, emotion images, diagnostics, owned assets and Dispose. Also holds LoaderContext (scene refs the
//     loader needs). Built by the loaders and published via CharacterHost.Current / CharacterChanged.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework.Expression;
using OpenMascotAI.Characters.Motion;
using UnityEngine;
using Object = UnityEngine.Object;

namespace OpenMascotAI.Characters
{
    /// <summary>로더가 씬에서 받아야 하는 참조.</summary>
    public sealed class LoaderContext
    {
        public Transform Parent;                 // "Live2D Character" (씬 루트 RectTransform)
        public AudioSource AudioInput;           // GameManager.AudioSource — 립싱크
        public Object LookTarget;                // 씬 CubismLookTarget(ICubismLookTarget) 컴포넌트
        // 시선 Center는 받지 않는다 — SDK 5-r.4부터 Center는 ICubismLookCenter 전용이고, 이 앱은 0 오프셋(null)을 쓴다(CharacterLoader.Wire 참조).
        public int SortingOrder = 22;            // 씬 실측
    }

    /// <summary>로드된 캐릭터 1개 — 파괴 책임 포함.</summary>
    public sealed class LoadedCharacter
    {
        /// <summary>캐릭터 ID(= 폴더명). settings currentId에 저장되는 값.</summary>
        public string Id = "";
        /// <summary>로드에 쓴 라이브러리 항목 — 폴더 경로·매니페스트·경고의 출처.</summary>
        public CharacterEntry Entry;
        /// <summary>씬 루트 GameObject(Live2D는 CubismModel GO, VRM은 Vrm10Instance 부모). Dispose가 파괴한다.</summary>
        public GameObject Root;
        /// <summary>Live2D 모델(VRM은 null).</summary>
        public CubismModel Model;
        /// <summary>Live2D 모션 드라이버(재생·터치 반응). VRM은 null.</summary>
        public CubismMotionDriver Driver;
        /// <summary>Live2D 물리 릭 — 로더가 physics3로 직접 만들어 컨트롤러에 넣은 것(모션이 키한 출력 양보에 드라이버가 쓴다, 스펙 2026-09-24 §3-4).
        /// 물리 없는 모델·VRM은 null.</summary>
        public Live2D.Cubism.Framework.Physics.CubismPhysicsRig PhysicsRig;
        /// <summary>Live2D 표정 컨트롤러 — 슬롯 인덱스(SlotToIndex)로 표정을 켠다.</summary>
        public CubismExpressionController Expression;
        /// <summary>표정 SO 목록(Owned) — RebuildExpressions가 통째로 갈아 끼운다.</summary>
        public CubismExpressionList ExpressionList;
        /// <summary>표정 슬롯 이름 → ExpressionList 인덱스. 파일 없는 슬롯은 항목이 없다("표정 없음" = -1).</summary>
        public readonly Dictionary<string, int> SlotToIndex = new Dictionary<string, int>();
        /// <summary>모션 파일 상대 경로 → 파싱된 클립(Live2D). 매니페스트 AllMotionFiles 기준으로 BuildMotions가 채운다.</summary>
        public readonly Dictionary<string, MotionClipData> Motions = new Dictionary<string, MotionClipData>(StringComparer.Ordinal);
        /// <summary>감정 이미지(말풍선·채팅 프로필) — 슬롯 이름(EmotionImageSlots) 키. 없는 슬롯 = 내장 폴백.</summary>
        public readonly Dictionary<string, Sprite> EmotionImages = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        /// <summary>Live2D / Vrm — 소비자가 어느 드라이버·필드를 볼지 가른다.</summary>
        public CharacterKind Kind = CharacterKind.Live2D;
        // ── VRM 전용(스펙 2026-08-17 §3.3) — Live2D는 null ──
        /// <summary>VRM 인스턴스(UniVRM). 표정·본 접근의 진입점.</summary>
        public UniVRM10.Vrm10Instance Vrm;
        public OpenMascotAI.Characters.Vrm.VrmDriver VrmDriver;   // 필드 `Vrm`과 네임스페이스 `Vrm`이 겹치므로 식(expression) 문맥에선 항상 전체 이름을 쓴다
        public OpenMascotAI.Characters.Vrm.Motion.VrmMotionSet VrmMotions;   // VRM 전용 — 매니페스트 .vrma + 기본 세트(소유)
        /// <summary>Root/TiltPivot/[Vrm10Instance] — 시야각 기울기 축(바운즈 중심).</summary>
        public Transform TiltPivot;
        /// <summary>VRM 전용 씬 조명 GO(VrmSceneLight 참조 카운트). Dispose에서 Release + 파괴.</summary>
        public GameObject Light;
        /// <summary>정규화 배율 — 기준 캔버스 높이에 맞춘 루트 스케일(Live2D는 Normalize, VRM은 키 기준). 사용자 배율은 이 위에 곱한다.</summary>
        public float BaseScale = 1f;
        /// <summary>배치 기준점(화면 중앙에 맞출 점)의 루트 로컬 오프셋. Live2D는 zero(루트≈중심), VRM은 (0, 키/2, 0)(피벗이 발바닥). 배율은 TransformVector로 반영.</summary>
        public Vector3 PlacementOffsetLocal = Vector3.zero;
        /// <summary>루트 위치 → 배치 기준점(월드).</summary>
        public Vector3 PlacementPoint(Vector3 rootPosition) => Root != null ? rootPosition + Root.transform.TransformVector(PlacementOffsetLocal) : rootPosition;
        /// <summary>배치 기준점(월드) → 루트 위치.</summary>
        public Vector3 RootPositionFor(Vector3 placementPoint) => Root != null ? placementPoint - Root.transform.TransformVector(PlacementOffsetLocal) : placementPoint;
        /// <summary>로드 시점의 진단 — 재빌드로 바뀌지 않는다(텍스처·배선 정보의 원본).</summary>
        public readonly List<string> Diagnostics = new List<string>();
        /// <summary>가장 최근 표정/모션 재빌드의 진단만 담는다. 재빌드마다 통째로 갈아 끼운다(중복 누적 방지).</summary>
        public readonly List<string> RebuildDiagnostics = new List<string>();
        /// <summary>2D 자동 영역 4종(머리·몸·가슴·아래, 스펙 2026-09-09 §3 + 자동 파츠 그룹 §4) — 로더가 눈·입 드로어블로 추정. 못 찾으면 null(수동 매핑만).</summary>
        public AutoGen.Live2DSensitiveRegions SensitiveRegions;
        internal readonly List<Object> Owned = new List<Object>();   // 텍스처·마스크·SO·moc

        /// <summary>Entry의 매니페스트 바로가기(Entry가 없으면 null).</summary>
        public CharacterManifest Manifest => Entry?.Manifest;

        /// <summary>
        /// 메시를 화면에 보이게 한다(VRM 전용 — Live2D는 로드 시점부터 보이므로 무동작).
        ///
        /// VRM은 <see cref="OpenMascotAI.Characters.Vrm.VrmCharacterLoader"/>가 showMeshes:false로 싣고
        /// 렌더러를 끈 채 넘긴다. 켜는 건 <see cref="CharacterHost.Adopt"/> 한 곳뿐이고, 그 안에서
        /// 저장 위치·배율을 적용하는 CharacterChanged 발행과 <b>같은 프레임</b>에 일어난다 —
        /// 로더가 켜던 시절에는 그 사이에 모션 세트 스트리밍(클립 1개당 1프레임)이 끼어들어
        /// 캐릭터가 원점·배율 1로 47프레임(RadDoll 46클립, ~800ms) 동안 보였다(2026-08-20 회귀 수정).
        ///
        /// 켜기는 CharacterChanged <b>앞</b>이어야 한다: 바운즈 계산(CharacterScreenBoundsProvider.Recalculate,
        /// CharacterBoundsUtil)이 <c>Renderer.enabled</c>가 false인 렌더러를 건너뛰므로, 뒤에 켜면
        /// 그 프레임의 바운즈가 비어 위치·배율이 엉뚱하게 잡힌다. 렌더링은 프레임 끝에 한 번뿐이라
        /// 같은 프레임 안의 순서 차이는 화면에 보이지 않는다.
        /// </summary>
        public void ShowMeshes()
        {
            if (Vrm == null) return;
            var gltf = Vrm.GetComponent<UniGLTF.RuntimeGltfInstance>();
            if (gltf != null) gltf.ShowMeshes();
        }

        /// <summary>캐릭터를 통째로 파괴 — 드라이버 언바인드 → VRM 모션 세트·조명 해제 → Root·소유 오브젝트 파괴 → 참조 비움.
        /// 로드 도중 실패한 반제품에도 안전(null 필드는 건너뜀). 메인 스레드 전용, 재호출 무해.</summary>
        public void Dispose()
        {
            // 파괴 전에 모션/드라이버를 먼저 멈춘다 — 사라진 파라미터를 만지지 않도록.
            if (Driver != null) Driver.Unbind();
            if (VrmDriver != null) VrmDriver.Unbind();
            if (VrmMotions != null) { VrmMotions.Dispose(); VrmMotions = null; }   // Root 파괴 전 명시 폐기(클립 인스턴스는 Root/VrmaClips 아래)
            // 참조 카운트(마지막 사용자만 복원) — Light가 만들어진 캐릭터만 Acquire했으므로 그 경우에만 Release(배선 실패 중간 Dispose가 남의 카운트를 깎지 않게). `Vrm.`은 필드로 해석되므로 전체 이름.
            if (Kind == CharacterKind.Vrm && Light != null) OpenMascotAI.Characters.Vrm.VrmSceneLight.Release();
            // VRM: Root 파괴가 RuntimeGltfInstance.OnDestroy를 불러 텍스처·메시·재질을 회수한다(UniVRM v0.131.2 실측).
            if (Root != null) SafeDestroy(Root);
            if (Light != null) SafeDestroy(Light);
            foreach (var o in Owned) if (o != null) SafeDestroy(o);
            Owned.Clear();
            EmotionImages.Clear();
            Root = null; Model = null; Driver = null; PhysicsRig = null; Expression = null; ExpressionList = null;
            Vrm = null; VrmDriver = null; TiltPivot = null; Light = null;
        }

        /// <summary>플레이 중이면 Destroy, 에디터(EditMode 테스트)면 DestroyImmediate — 로더·카드가 공유하는 파괴 헬퍼.</summary>
        internal static void SafeDestroy(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }
    }
}
