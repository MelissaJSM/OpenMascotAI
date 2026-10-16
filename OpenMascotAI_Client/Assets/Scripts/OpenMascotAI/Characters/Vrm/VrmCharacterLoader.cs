// ──────────────────────────────────────────────────────────────────────────────
// Characters/Vrm/VrmCharacterLoader.cs
// .vrm 캐릭터 로드 파이프라인 — UniVRM 로드 → 계층 조립(Root/TiltPivot)·정면 판정·키 측정·콜라이더·조명·VrmDriver 배선 → 모션 세트 프레임 분산 로드.
// CharacterLoader.LoadAsync가 매니페스트 Kind==Vrm이면 여기로 위임하고, 완료 콜백은 CharacterHost.Adopt로 이어진다.
// RebuildMotionSet은 체크리스트 변경 시 CharacterLoader가 다시 부른다(기본 세트가 다 실렸으면 폴더 클립만 증감 — P30). 코루틴은 메인 스레드.
// EN: Loads a .vrm into a LoadedCharacter: UniVRM import, root/tilt hierarchy, facing fix, height measure, colliders, light,
//     VrmDriver wiring, then frame-sliced motion-set load. Delegated to from CharacterLoader.LoadAsync; result goes to CharacterHost.Adopt.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using Live2D.Cubism.Framework.LookAt;
using OpenMascotAI.Settings;
using UniGLTF;
using UniVRM10;
using UnityEngine;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Characters.Vrm
{
    /// <summary>
    /// .vrm → Vrm10Instance 런타임 로드(스펙 2026-08-17 §3.3). 계층: ctx.Parent / Root(id) / TiltPivot / [Vrm10Instance].
    /// 모델이 카메라(-Z)를 보도록 정면을 판정해 180° 돌리고, 본 콜라이더·조명·VrmDriver를 붙인다. BaseScale = 1(실측 키).
    /// </summary>
    public static class VrmCharacterLoader
    {
        /// <summary>로드 코루틴. 실패는 done(null, 메시지), 성공은 모션 세트까지 실은 뒤 done(c, ""). 예외로 빠져나가지 않는다 —
        /// 호출자 코루틴(CharacterHost.SwitchRoutine)이 죽으면 IsLoading이 영구 잠긴다.</summary>
        /// <param name="immediate">true = ImmediateCaller(동기, 에디터 테스트). false = RuntimeOnlyAwaitCaller(프레임 분산; 비플레이 에디터에서도 자동으로 동기 — RuntimeOnlyAwaitCaller는 플레이 밖에서 NotSupportedException).</param>
        public static IEnumerator LoadAsync(CharacterEntry entry, LoaderContext ctx, Action<LoadedCharacter, string> done, bool immediate = false)
        {
            var m = entry?.Manifest;
            if (m == null || m.Kind != CharacterKind.Vrm || string.IsNullOrEmpty(m.vrm)) { done(null, Loc.T("VRM 캐릭터 설정이 아니에요.")); yield break; }
            ctx = ctx ?? new LoaderContext();
            var path = Path.Combine(entry.Dir, m.vrm);
            if (!File.Exists(path)) { done(null, Loc.F("VRM 파일이 없어요: {0}", m.vrm)); yield break; }

            Task<Vrm10Instance> task;
            try
            {
                task = Vrm10.LoadPathAsync(path, canLoadVrm0X: true, showMeshes: false,
                    awaitCaller: (immediate || !Application.isPlaying) ? (IAwaitCaller)new ImmediateCaller() : new RuntimeOnlyAwaitCaller());
            }
            catch (Exception e) { done(null, Loc.F("VRM 로드 시작 실패: {0}", e.Message)); yield break; }
            while (!task.IsCompleted) yield return null;
            if (task.IsFaulted || task.IsCanceled || task.Result == null)
            {
                var msg = task.Exception != null ? task.Exception.GetBaseException().Message : Loc.T("알 수 없는 오류");
                done(null, Loc.F("VRM 로드 실패: {0}", msg)); yield break;
            }

            var vrm = task.Result;
            var c = new LoadedCharacter { Id = entry.Id, Entry = entry, Kind = CharacterKind.Vrm, Vrm = vrm, BaseScale = 1f };
            try
            {
                Assemble(c, vrm, ctx);
            }
            catch (Exception e)
            {
                c.Dispose();
                // Root에 아직 안 붙었을 수 있다(계층 구성 전 예외) — 인스턴스 자원을 직접 회수.
                var gltf = vrm != null ? vrm.GetComponent<RuntimeGltfInstance>() : null;
                if (gltf != null) gltf.Dispose();
                done(null, Loc.F("VRM 배선 실패: {0}", e.Message)); yield break;
            }

            // 옛 모션 출처 정책 → 체크 상태(스펙 2026-09-09 모션 체크리스트 §3-2). 내장 키는 폴더 스캔만으로 얻는다(클립 로드 전).
            // ScanKeys 진단은 버린다(null) — 아래 VrmMotionSet.LoadRoutine이 같은 폴더를 다시 훑으며 같은 문구를 남긴다.
            // 호출 앞 가드: 이미 변환된 매니페스트는 폴더 스캔도 건너뛴다(인자는 먼저 평가된다 — 안쪽 가드만으론 매 로드 스캔).
            if (m.NeedsChecklistMigration)
                CharacterLoader.MigrateMotionChecklist(m, entry.Dir,
                    OpenMascotAI.Characters.Vrm.Motion.DefaultVrmaScan.ScanKeys(CharacterPaths.PackRootDefault(), null), c.Diagnostics);

            // 모션 세트: .vrm 본체와 같은 규약으로 프레임에 나눠 싣는다(비플레이/immediate면 그 자리에서 동기).
            // 완료 후에야 done → CharacterHost.Adopt이므로, 화면에 오르는 순간의 세트는 예나 지금이나 완성본이다.
            if (immediate || !Application.isPlaying) RebuildMotionSet(c, c.Diagnostics);
            else
            {
                var motions = RebuildMotionSetRoutine(c, c.Diagnostics);
                while (true)
                {
                    bool more;
                    // 여기서 예외가 새면 이 코루틴과 함께 호출자(CharacterHost.SwitchRoutine)까지 죽어 IsLoading이
                    // true로 박힌 채 영구 잠금이 된다 — 모션은 있으면 좋은 보조 자산이므로 진단만 남기고 넘어간다.
                    try { more = motions.MoveNext(); }
                    catch (Exception e) { c.Diagnostics.Add("기본 모션 로드 실패: " + e.Message); break; }   // loc-ignore
                    if (!more) break;
                    yield return motions.Current;
                }
                // 스트리밍 도중 캐릭터가 폐기됐다면(교체·창 종료) 반쯤 만든 것을 넘기지 않는다.
                if (c.Root == null) { c.Dispose(); done(null, Loc.T("불러오는 사이 캐릭터가 바뀌었어요.")); yield break; }
            }
            done(c, "");
        }

        /// <summary>로드된 인스턴스를 씬 계층에 넣고 정면·키·콜라이더·조명·드라이버를 배선한다(동기). 예외는 LoadAsync가 잡아 정리한다.</summary>
        static void Assemble(LoadedCharacter c, Vrm10Instance vrm, LoaderContext ctx)
        {
            // 컨트롤 릭은 Vrm10Runtime 생성 시점의 본 월드 회전을 기준 프레임으로 굳힌다(Vrm10ControlBone: initLocal·inv(G)·q·G).
            // 아래에서 인스턴스를 180° 돌리기 전에 지금(임포트 원점·identity) 만들어 두어야 VrmDriver가 쓰는 정규화 축이
            // "모델 원래 프레임(정면 +Z)"과 일치한다 — 회전 후 생성되면 팔·머리 회전 부호가 거울상이 된다.
            var _ = vrm.Runtime;

            // 계층: Root / TiltPivot / vrm
            var root = new GameObject(c.Id);
            if (ctx.Parent != null) { root.transform.SetParent(ctx.Parent, false); root.layer = ctx.Parent.gameObject.layer; }
            root.transform.localPosition = Vector3.zero; root.transform.localRotation = Quaternion.identity; root.transform.localScale = Vector3.one;
            var tilt = new GameObject("TiltPivot").transform;
            tilt.SetParent(root.transform, false);
            vrm.transform.SetParent(tilt, false);
            vrm.transform.localPosition = Vector3.zero; vrm.transform.localRotation = Quaternion.identity; vrm.transform.localScale = Vector3.one;
            c.Root = root; c.TiltPivot = tilt;

            // 정면 판정: 카메라는 -Z에서 +Z를 본다 → 모델은 -Z를 봐야 한다. Unity에서 +Z를 보는 캐릭터의 오른손은 +X.
            var lArm = vrm.Humanoid != null ? vrm.Humanoid.GetBoneTransform(HumanBodyBones.LeftUpperArm) : null;
            var rArm = vrm.Humanoid != null ? vrm.Humanoid.GetBoneTransform(HumanBodyBones.RightUpperArm) : null;
            bool facesPlusZ = lArm != null && rArm != null && rArm.position.x > lArm.position.x;
            if (facesPlusZ) vrm.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            c.Diagnostics.Add(facesPlusZ ? "VRM 정면 +Z → 180° 회전(카메라 방향)" : "VRM 정면 -Z(그대로)");   // loc-ignore

            // 오프스크린 바운즈 갱신(바운즈 측정 전에 먼저).
            // 메시는 여기서 보이게 하지 않는다 — Vrm10.LoadPathAsync를 showMeshes:false로 불렀으므로
            // 렌더러는 아직 꺼진 채이고, 켜는 시점은 CharacterHost.Adopt다(스펙 §6.3 / 2026-08-20 회귀 수정).
            // 이유: 여기서 켜면 저장 위치·배율이 적용되기 전에 화면에 오른다. 모션 세트를 프레임에
            // 나눠 싣게 된 뒤로 그 사이가 클립 1개당 1프레임(RadDoll 46클립 + 중첩 코루틴 1 = 47프레임,
            // ~800ms)까지 벌어져, 캐릭터가 원점·배율 1로 잠깐 보였다가 제자리로 튀었다.
            // 아래 렌더러 바운즈 측정은 렌더러가 꺼져 있어도 유효하다(Renderer.bounds는 enabled와 무관).
            var gltf = vrm.GetComponent<RuntimeGltfInstance>();
            if (gltf != null) gltf.EnableUpdateWhenOffscreen();

            // 키·중심(m): 렌더러 바운즈(바인드 포즈 = T포즈; 팔은 옆이라 높이/중심 y에 영향 없음). 머리 본 기준 추정은 귀·머리카락을 놓쳐 과소(RadDoll: 머리 본+0.15 = 1.17 vs 바운즈 1.27, 케모미미 끝까지).
            // SkinnedMeshRenderer.bounds는 첫 렌더 전에도 localBounds×rootBone으로 유효. 머리 본은 폴백용.
            var head = vrm.Humanoid != null ? vrm.Humanoid.GetBoneTransform(HumanBodyBones.Head) : null;
            bool hasB = false; var wb = new Bounds(root.transform.position, Vector3.zero);
            foreach (var r in vrm.GetComponentsInChildren<Renderer>()) { if (r == null) continue; if (!hasB) { wb = r.bounds; hasB = true; } else wb.Encapsulate(r.bounds); }
            float rootY = root.transform.position.y;
            float height = hasB ? Mathf.Max(0.5f, wb.max.y - rootY) : (head != null ? Mathf.Max(0.5f, head.position.y - rootY + 0.15f) : 1.6f);
            float centerY = hasB ? Mathf.Clamp(wb.center.y - rootY, 0.25f * height, 0.75f * height) : height * 0.5f;
            tilt.localPosition = new Vector3(0f, centerY, 0f);
            vrm.transform.localPosition = new Vector3(0f, -centerY, 0f);
            c.PlacementOffsetLocal = new Vector3(0f, centerY, 0f);

            // 콜라이더·조명·드라이버
            VrmHitColliders.Build(vrm, height);
            // 에디터 테스트에선 SettingsService가 초기화되지 않았을 수 있다 — 기본값으로.
            var settings = SettingsService.Current;
            var state = settings != null ? settings.CharacterState(c.Id) : new CharacterState();
            c.Light = VrmSceneLight.Create(ctx.Parent != null ? ctx.Parent : root.transform, state.lightIntensity);
            var driver = vrm.gameObject.AddComponent<VrmDriver>();
            driver.Bind(vrm, tilt, ctx.LookTarget as ICubismLookTarget, ctx.AudioInput, c.Light.GetComponent<Light>());
            driver.SetTilt(state.cameraPitch);
            driver.SetYaw(state.cameraYaw);
            c.VrmDriver = driver;
            // 모션 세트는 여기서 만들지 않는다 — LoadAsync가 프레임에 나눠 싣는다(클립 46개 × ~15ms = 한 프레임 700ms).

            // 진단
            int springs = vrm.SpringBone != null && vrm.SpringBone.Springs != null ? vrm.SpringBone.Springs.Count : 0;
            int bones = 0; foreach (HumanBodyBones b in Enum.GetValues(typeof(HumanBodyBones))) if (b != HumanBodyBones.LastBone && vrm.Humanoid != null && vrm.Humanoid.GetBoneTransform(b) != null) bones++;
            var meta = vrm.Vrm != null ? vrm.Vrm.Meta : null;
            c.Diagnostics.Add($"VRM 표정 {vrm.Runtime.Expression.ExpressionKeys.Count}·Humanoid 본 {bones}·SpringBone {springs}그룹·키 {height:F2}m" + (meta != null && !string.IsNullOrEmpty(meta.Name) ? $"·메타 '{meta.Name}'" : ""));   // loc-ignore
            foreach (var slot in EmotionSlots.All)
            {
                var key = c.Manifest.ExpressionFor(slot);
                if (key.Length > 0 && !HasKey(vrm, key)) c.Diagnostics.Add($"표정 키 없음({slot}): {key}");   // loc-ignore
            }
            c.Diagnostics.Add("BaseScale 1 (VRM 실측 키)");   // loc-ignore
        }

        /// <summary>
        /// 매니페스트 목록(idle·touch·그룹) 합집합 + 기본 세트를 c.VrmMotions에 맞춘다. 홀더 GO는 Root/VrmaClips —
        /// 클립 인스턴스는 BoxMan 렌더러가 꺼져 있어 바운즈/히트(VrmHitColliders)에 잡히지 않는다.
        /// 기본 세트까지 다 실린 세트가 있으면 매니페스트(폴더) 클립만 증감한다(P30 — 매핑 창의 체크·프리셋마다 기본 52클립을 한 프레임에
        /// 다시 읽던 576~608ms 멈춤 제거). 클립 인스턴스는 캐릭터 루트 아래(Root/VrmaClips)라 같은 홀더에 이어 싣고, 캐릭터가 폐기되면 함께 회수된다.
        /// 뺀 클립이 재생 큐에 있으면 모션을 정지한다(폐기된 클립을 샘플링하지 않게). 세트가 없거나 로드가 끝나지 않았으면
        /// 모션을 멈추고 통째로 다시 싣는다(첫 로드·로드 중단 뒤). diag = 기록 대상(로드 시 c.Diagnostics, 재빌드 시 c.RebuildDiagnostics).
        /// </summary>
        public static void RebuildMotionSet(LoadedCharacter c, System.Collections.Generic.List<string> diag)
        {
            if (c == null || c.Root == null || c.Manifest == null) return;
            var set = c.VrmMotions;
            var holderT = c.Root.transform.Find("VrmaClips");
            if (set != null && set.DefaultsComplete && holderT != null)
            {
                var removed = set.SyncManifestClips(c.Entry.Dir, c.Manifest.AllMotionFiles(), holderT, diag);
                if (c.VrmDriver != null)
                    foreach (var clip in removed)
                        if (c.VrmDriver.IsMotionQueued(clip)) { c.VrmDriver.StopAllMotions(); break; }
                return;
            }
            c.VrmDriver?.StopAllMotions();   // 세트를 통째로 갈아 끼운다 — 재생 중인 클립이 곧 폐기된다
            var e = RebuildMotionSetRoutine(c, diag);
            while (e.MoveNext()) { }
        }

        /// <summary>
        /// RebuildMotionSet의 프레임 분산판(스트리밍은 VrmMotionSet.LoadRoutine이 한다).
        /// 세트는 클립을 한 개도 싣기 전에 c.VrmMotions에 꽂는다 — 소유권을 처음부터 캐릭터가 쥐고 있어야
        /// 스트리밍 도중 c.Dispose()가 오더라도 그때까지 만든 클립이 함께 회수된다(그 Dispose가 로드도 중단시킨다).
        /// </summary>
        public static IEnumerator RebuildMotionSetRoutine(LoadedCharacter c, System.Collections.Generic.List<string> diag)
        {
            if (c == null || c.Root == null || c.Manifest == null) yield break;
            c.VrmMotions?.Dispose();
            var holderT = c.Root.transform.Find("VrmaClips");
            if (holderT == null) { var h = new GameObject("VrmaClips"); h.transform.SetParent(c.Root.transform, false); holderT = h.transform; }
            var set = new OpenMascotAI.Characters.Vrm.Motion.VrmMotionSet();
            c.VrmMotions = set;
            var inner = set.LoadRoutine(c.Entry.Dir, c.Manifest.AllMotionFiles(), CharacterPaths.PackRootDefault(), holderT, diag);
            while (inner.MoveNext()) yield return inner.Current;
        }

        /// <summary>런타임 표정 키 목록에 key가 있는가(진단용).</summary>
        static bool HasKey(Vrm10Instance vrm, string key)
        {
            foreach (var k in vrm.Runtime.Expression.ExpressionKeys) if (k.Name == key) return true;
            return false;
        }
    }
}
