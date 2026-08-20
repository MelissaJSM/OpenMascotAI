using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework;
using Live2D.Cubism.Framework.Expression;
using Live2D.Cubism.Framework.HarmonicMotion;
using Live2D.Cubism.Framework.Json;
using Live2D.Cubism.Framework.LookAt;
using Live2D.Cubism.Framework.MotionFade;
using Live2D.Cubism.Framework.MouthMovement;
using Live2D.Cubism.Framework.Raycasting;
using Live2D.Cubism.Rendering;
using Live2D.Cubism.Rendering.Masking;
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
        /// <summary>
        /// CubismLookController.Center — 구 씬은 Main Camera Transform.
        /// localPosition x,y가 0인 트랜스폼이어야 한다(모델 루트 금지: 배치 좌표만큼 시선이 어긋난다).
        /// </summary>
        public Transform LookCenter;
        public int SortingOrder = 22;            // 씬 실측
    }

    /// <summary>로드된 캐릭터 1개 — 파괴 책임 포함.</summary>
    public sealed class LoadedCharacter
    {
        public string Id = "";
        public CharacterEntry Entry;
        public GameObject Root;
        public CubismModel Model;
        public CubismMotionDriver Driver;
        public CubismExpressionController Expression;
        public CubismExpressionList ExpressionList;
        public readonly Dictionary<string, int> SlotToIndex = new Dictionary<string, int>();
        public readonly Dictionary<string, MotionClipData> Motions = new Dictionary<string, MotionClipData>(StringComparer.Ordinal);
        /// <summary>감정 이미지(말풍선·채팅 프로필) — 슬롯 이름(EmotionImageSlots) 키. 없는 슬롯 = 내장 폴백.</summary>
        public readonly Dictionary<string, Sprite> EmotionImages = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        public CharacterKind Kind = CharacterKind.Live2D;
        // ── VRM 전용(스펙 2026-08-17 §3.3) — Live2D는 null ──
        public UniVRM10.Vrm10Instance Vrm;
        public OpenMascotAI.Characters.Vrm.VrmDriver VrmDriver;   // 필드 `Vrm`과 네임스페이스 `Vrm`이 겹치므로 식(expression) 문맥에선 항상 전체 이름을 쓴다
        public OpenMascotAI.Characters.Vrm.Motion.VrmMotionSet VrmMotions;   // VRM 전용 — 매니페스트 .vrma + 기본 세트(소유)
        /// <summary>Root/TiltPivot/[Vrm10Instance] — 시야각 기울기 축(바운즈 중심).</summary>
        public Transform TiltPivot;
        public GameObject Light;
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
        internal readonly List<Object> Owned = new List<Object>();   // 텍스처·마스크·SO·moc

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
            Root = null; Model = null; Driver = null; Expression = null; ExpressionList = null;
            Vrm = null; VrmDriver = null; TiltPivot = null; Light = null;
        }

        internal static void SafeDestroy(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }
    }

    /// <summary>스펙 §4 — model3 → CubismModel 런타임 생성 + 씬과 동일한 부가 배선.</summary>
    public static class CharacterLoader
    {
        /// <summary>
        /// 기준 캔버스 높이(월드 단위 = 미터) = 멜리사3 실측 CanvasHeight/PixelsPerUnit(1.414465).
        /// 세계 단위 통일(스펙 2026-08-17 §2): 카메라 z=-2·FOV 60 세계에서 멜리사3 BaseScale=1,
        /// 다른 모델은 같은 화면 높이로 정규화된다. (구 씬은 루트 스케일 1000·카메라 z=-2000 — 픽셀 결과 동일.)
        /// </summary>
        public const float ReferenceCanvasHeightUnits = 1.414465f; // 2026-08-15 멜리사3 실측 (2026-08-17 ×1000 제거)

        /// <summary>ctx.AudioInput이 없을 때 남기는 진단 문구(소비자·테스트가 문자열을 공유한다).</summary>
        public const string DiagNoAudioSource = "AudioSource 없음 → 립싱크 입력 미부착";

        static readonly (string id, CubismLookAxis axis, float factor)[] AutoLook =
        {
            ("ParamAngleX", CubismLookAxis.X, 30f), ("ParamAngleY", CubismLookAxis.Y, 30f),
            ("ParamBodyAngleX", CubismLookAxis.X, 10f), ("ParamBodyAngleY", CubismLookAxis.Y, 10f), ("ParamBodyAngleZ", CubismLookAxis.X, 10f),
            ("ParamEyeBallX", CubismLookAxis.X, 1f), ("ParamEyeBallY", CubismLookAxis.Y, 1f),
        };

        /// <summary>
        /// 시선 시스템이 매 프레임 값을 더하는(Additive, 2026-08-20 이전엔 Override) 파라미터 ID들 — 자동 생성기가 표정에서
        /// 이 파라미터들을 피한다(스펙 2026-08-20 §4; 표정 델타가 시선 중심을 밀어 버리므로). 모션은 Additive 덕에 시선 위에
        /// 그대로 보인다. 매니페스트 지정이 있으면 그 목록, 없으면 AutoLook 기본 7종.
        /// 주의: "선언된" 목록이라 모델에 없는 ID도 포함될 수 있다(로더는 실제 존재하는 것에만 컴포넌트를 붙인다) — 금지 목록 용도로는 무해하다.
        /// </summary>
        public static IEnumerable<string> LookOwnedParameterIds(CharacterManifest m)
            => (m != null && m.hasLookParameters)
                ? (m.lookParameters ?? new LookParameterSpec[0]).Select(s => s.id)
                : AutoLook.Select(a => a.id);

        /// <summary>
        /// 립싱크가 소유한(매 프레임 쓰는) 파라미터 ID들 — Wire의 입 배선과 같은 결정을 한 곳에서 낸다.
        /// 자동 생성기가 금지 목록에 넣는다(스펙 §4). 매니페스트 지정 > model3 LipSync 그룹 > 기본값 순.
        /// </summary>
        public static IEnumerable<string> MouthOwnedParameterIds(CharacterManifest m, Model3Info info)
            => (m != null && m.hasMouthParameters) ? (m.mouthParameters ?? new string[0])
             : (info != null && info.LipSyncIds != null && info.LipSyncIds.Length > 0) ? info.LipSyncIds
             : new[] { "ParamMouthOpenY" };

        /// <summary>
        /// 눈 깜빡임이 소유한 파라미터 ID들 — model3 EyeBlink 그룹이 있으면 그것, 없으면 SDK 기본 쌍
        /// (Wire의 폴백과 같은 결정). 자동 생성기가 금지 목록에 넣는다(스펙 §4).
        /// </summary>
        public static IEnumerable<string> BlinkOwnedParameterIds(Model3Info info)
            => (info != null && info.EyeBlinkIds != null && info.EyeBlinkIds.Length > 0)
                ? info.EyeBlinkIds
                : new[] { "ParamEyeLOpen", "ParamEyeROpen" };

        /// <summary>
        /// 하모닉 모션(호흡)이 소유한 파라미터 ID들 — Wire의 호흡 배선과 같은 결정을 한 곳에서 낸다.
        /// Override 블렌드라 모션 값을 덮어쓰므로 자동 생성기가 금지 목록에 넣는다(스펙 §4).
        /// </summary>
        public static IEnumerable<string> HarmonicOwnedParameterIds(CharacterManifest m)
            => (m != null && m.hasHarmonicParameters) ? (m.harmonicParameters ?? new string[0])
             : new[] { "ParamBreath" };

        /// <summary>
        /// 런타임이 매 프레임 값을 <b>덮어쓰거나 곱하는</b> 파라미터(깜빡임 Multiply·하모닉 Override) — 자동 생성기가
        /// 모션·표정 어디에도 쓰면 안 되는 목록이다(스펙 §4). 립싱크(<see cref="MouthOwnedParameterIds"/>)는 Wire가
        /// Additive로 배선하므로 생성물 위에 더해질 뿐 지우지 않는다 → 여기 넣지 않는다(2026-08-20 LiveroiD_A-Y01 실측:
        /// model3 LipSync 그룹에 ParamMouthForm이 들어 있어 입꼬리가 통째로 금지되고 Sad 표정이 사라졌다).
        /// 시선은 "표정에서만" 금지라 역시 여기 없다(<see cref="LookOwnedParameterIds"/>).
        /// </summary>
        public static IEnumerable<string> RuntimeOwnedParameterIds(CharacterManifest m, Model3Info info)
            => BlinkOwnedParameterIds(info)
                .Concat(HarmonicOwnedParameterIds(m));

        public static bool TryLoadSync(CharacterEntry entry, LoaderContext ctx, out LoadedCharacter result, out string error)
        {
            if (entry?.Manifest != null && entry.Manifest.Kind == CharacterKind.Vrm) { result = null; error = "VRM 캐릭터는 비동기 로드만 지원합니다."; return false; }
            LoadedCharacter r = null; string e = null;
            var steps = LoadSteps(entry, ctx, (rr, ee) => { r = rr; e = ee; });
            while (steps.MoveNext()) { }
            result = r; error = e ?? "";
            return r != null;
        }

        /// <summary>코루틴용 — 텍스처 1장/프레임으로 분할. 완료 시 done(loaded 또는 null, error).</summary>
        public static IEnumerator LoadAsync(CharacterEntry entry, LoaderContext ctx, Action<LoadedCharacter, string> done)
        {
            // VRM은 전용 로더로 위임(스펙 2026-08-17 §3.3). 중첩 yield 없이 열거자를 그대로 넘긴다 — 수동 MoveNext 소비자(TryLoadSync 류)와도 호환.
            // 식 문맥에서 `Vrm.`은 LoadedCharacter.Vrm 필드가 아니라 네임스페이스임을 전체 이름으로 명시.
            if (entry?.Manifest != null && entry.Manifest.Kind == CharacterKind.Vrm) return OpenMascotAI.Characters.Vrm.VrmCharacterLoader.LoadAsync(entry, ctx, done);
            return LoadSteps(entry, ctx, done);
        }

        static IEnumerator LoadSteps(CharacterEntry entry, LoaderContext ctx, Action<LoadedCharacter, string> done)
        {
            if (entry == null || entry.Manifest == null) { done(null, "캐릭터 항목이 비어 있음"); yield break; }
            ctx = ctx ?? new LoaderContext();
            var manifest = entry.Manifest;
            var dir = entry.Dir;
            var model3Path = Path.Combine(dir, manifest.model3);
            if (!File.Exists(model3Path)) { done(null, "model3 없음: " + model3Path); yield break; }

            var info = Model3Reader.FromFile(model3Path);
            if (info == null) { done(null, "model3 해석 실패: " + model3Path); yield break; }
            var mocPath = Path.Combine(dir, info.Moc);
            if (string.IsNullOrEmpty(info.Moc) || !File.Exists(mocPath)) { done(null, "moc3 없음: " + info.Moc); yield break; }
            foreach (var t in info.Textures)
                if (!File.Exists(Path.Combine(dir, t))) { done(null, "텍스처 없음: " + t); yield break; }

            // moc3는 GameObject를 만들기 전에 읽고 검사한다 — ToModel 안에서 실패하면 반쯤 만들어진 모델이 남는다.
            var mocFull = SafeFullPath(mocPath);
            if (!TryReadAllBytes(mocFull, out var mocBytes, out var mocErr)) { done(null, "moc3 읽기 실패: " + info.Moc + " — " + mocErr); yield break; }
            if (!HasMocConsistency(mocBytes)) { done(null, "moc3 형식이 손상되었거나 지원 버전보다 높음: " + info.Moc); yield break; }

            var loaded = new LoadedCharacter { Id = entry.Id, Entry = entry };
            loaded.Diagnostics.AddRange(entry.Warnings);

            // 1) 텍스처(프레임 분할)
            var textures = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in info.Textures)
            {
                var full = SafeFullPath(Path.Combine(dir, t));
                if (!TryReadAllBytes(full, out var png, out var readErr)) { loaded.Dispose(); done(null, "텍스처 읽기 실패: " + t + " — " + readErr); yield break; }
                var tex = CharacterTextureLoader.Load(png, manifest.TextureQuality, out var diag);
                if (tex == null) { loaded.Dispose(); done(null, "텍스처 디코드 실패: " + t + " (" + diag + ")"); yield break; }
                tex.name = Path.GetFileName(t);
                textures[full] = tex;
                loaded.Owned.Add(tex);
                loaded.Diagnostics.Add("텍스처 " + t + ": " + diag);
                yield return null;
            }

            // 2) 모델
            GameObject root;
            CubismModel model;
            try
            {
                var json = CubismModel3Json.LoadAtPath(model3Path, (type, path) => LoadAsset(type, path, textures, mocFull, mocBytes));
                if (json == null) throw new IOException("model3 파싱 실패");
                model = json.ToModel(CubismBuiltinPickers.MaterialPicker, CubismBuiltinPickers.TexturePicker, true);
                if (model == null) throw new IOException("ToModel 실패(moc 손상?)");
                root = model.gameObject;
            }
            catch (Exception ex) { loaded.Dispose(); done(null, "모델 생성 실패: " + ex.Message); yield break; }

            loaded.Root = root; loaded.Model = model;
            root.name = entry.Id;
            if (ctx.Parent != null)
            {
                root.transform.SetParent(ctx.Parent, false);
                root.layer = ctx.Parent.gameObject.layer;
                foreach (var tr in root.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = root.layer;
            }
            root.transform.localPosition = Vector3.zero;

            try
            {
                Wire(loaded, info, manifest, ctx);
                BuildExpressions(loaded, dir, manifest, loaded.Diagnostics);
                BuildMotions(loaded, dir, manifest, loaded.Diagnostics);
                Normalize(loaded);
                var upd = root.GetComponent<CubismUpdateController>();
                if (upd != null) upd.Refresh();
                // ParameterStore 재바인드 — 반드시 ForceUpdateNow 앞.
                // SDK 함정: CubismModel.Revive()는 InstantiateFrom 시점에 딱 한 번 돌면서 RefreshParameterStore()로
                // GetComponent<CubismParameterStore>()를 잡는다. 그런데 CubismModel3Json.ToModel(..., OW:true)은
                // 인스턴스화가 끝난 뒤에야 CubismParameterStore를 붙이고, Revive()는 이미 살아났으면 즉시 되돌아간다
                // → CubismModel._parameterStore가 null로 남고 OnModelUpdate가 RestoreParameters()를 부르지 않는다.
                // 기준선 복원이 없으면 Multiply(눈깜빡임)·Additive(호흡·표정 Add) 블렌드가 매 프레임 누적되어
                // 눈이 감긴 채 굳고 파라미터가 포화된다. SDK가 공개한 RefreshParameterStore()가 정확히 이 용도다.
                model.RefreshParameterStore();
                model.ForceUpdateNow();
            }
            catch (Exception ex) { loaded.Dispose(); done(null, "배선 실패: " + ex.Message); yield break; }

            // 3) 감정 이미지(말풍선·채팅 프로필) — 실패는 슬롯 단위 진단, 캐릭터 로드는 계속.
            foreach (var slot in EmotionImageSlots.All) LoadEmotionImage(loaded, dir, manifest, slot, loaded.Diagnostics);

            done(loaded, "");
        }

        static object LoadAsset(Type type, string path, Dictionary<string, Texture2D> textures, string mocFull, byte[] mocBytes)
        {
            var full = SafeFullPath(path);
            // 예외는 바깥 try/catch가 "모델 생성 실패"로 바꾼다.
            if (type == typeof(string)) return File.Exists(full) ? File.ReadAllText(full) : null;
            if (type == typeof(byte[]))
            {
                // moc3는 형식 검사 때 이미 읽었다 — 다시 읽지 않는다.
                if (string.Equals(full, mocFull, StringComparison.OrdinalIgnoreCase)) return mocBytes;
                return File.Exists(full) ? File.ReadAllBytes(full) : null;
            }
            if (type == typeof(Texture2D)) return textures.TryGetValue(full, out var t) ? t : null;
            return null;
        }

        /// <summary>파일 읽기 — 잠김·권한·경로 문제를 전부 실패 사유 문자열로 바꾼다.</summary>
        static bool TryReadAllBytes(string path, out byte[] bytes, out string error)
        {
            bytes = null; error = "";
            try { bytes = File.ReadAllBytes(path); return true; }
            catch (Exception e) { error = e.Message; return false; }
        }

        /// <summary>moc3 형식 검사(손상·미지원 버전). 네이티브 호출이므로 예외까지 실패로 처리한다.</summary>
        static bool HasMocConsistency(byte[] moc)
        {
            if (moc == null || moc.Length < 64) return false;   // moc3 헤더보다 짧으면 볼 것도 없다
            try { return CubismMoc.HasMocConsistency(moc); }
            catch (Exception) { return false; }
        }

        /// <summary>Path.GetFullPath는 비정상 경로에서 던진다 — 실패 시 원본을 그대로 쓴다.</summary>
        static string SafeFullPath(string path)
        {
            try { return Path.GetFullPath(path); }
            catch (Exception) { return path; }
        }

        static void Wire(LoadedCharacter c, Model3Info info, CharacterManifest m, LoaderContext ctx)
        {
            var root = c.Root; var model = c.Model;

            // Playables 경로 제거(스펙 §4.1-3)
            var fade = root.GetComponent<CubismFadeController>(); if (fade != null) Object.DestroyImmediate(fade);
            var animator = root.GetComponent<Animator>(); if (animator != null) Object.DestroyImmediate(animator);

            // moc 소유(언로드 시 파괴)
            if (model.Moc != null) c.Owned.Add(model.Moc);

            // 렌더
            var render = root.GetComponent<CubismRenderController>();
            render.SortingMode = CubismSortingMode.BackToFrontOrder;
            render.SortingOrder = ctx.SortingOrder;
            render.Opacity = 1f;

            // 마스크 텍스처(씬 에셋과 동일 값)
            var mask = root.GetComponent<CubismMaskController>();
            if (mask != null)
            {
                var mt = ScriptableObject.CreateInstance<CubismMaskTexture>();
                mt.Size = 1024; mt.Subdivisions = 3;
                mask.MaskTexture = mt;
                c.Owned.Add(mt);
            }

            // 레이캐스트: 전 드로어블
            foreach (var d in model.Drawables)
                if (d.GetComponent<CubismRaycastable>() == null)
                    d.gameObject.AddComponent<CubismRaycastable>().Precision = CubismRaycastablePrecision.BoundingBox;
            if (root.GetComponent<CubismRaycaster>() == null) root.AddComponent<CubismRaycaster>();

            var paramById = new Dictionary<string, CubismParameter>();
            foreach (var p in model.Parameters) if (!paramById.ContainsKey(p.Id)) paramById[p.Id] = p;

            // 눈깜빡임
            if (root.GetComponent<CubismEyeBlinkController>() == null) root.AddComponent<CubismEyeBlinkController>();
            if (root.GetComponentsInChildren<CubismEyeBlinkParameter>().Length == 0)
                foreach (var id in BlinkOwnedParameterIds(info))
                    if (paramById.TryGetValue(id, out var p)) p.gameObject.AddComponent<CubismEyeBlinkParameter>();
            if (root.GetComponentsInChildren<CubismEyeBlinkParameter>().Length == 0) c.Diagnostics.Add("눈깜빡임 파라미터 없음");
            var blink = root.AddComponent<CubismAutoEyeBlinkInput>();
            blink.Mean = 2.5f; blink.MaximumDeviation = 2f; blink.Timescale = 20f;

            // 립싱크
            var mouthIds = MouthOwnedParameterIds(m, info);
            foreach (var id in mouthIds)
                if (paramById.TryGetValue(id, out var p) && p.GetComponent<CubismMouthParameter>() == null)
                    p.gameObject.AddComponent<CubismMouthParameter>();
            var mouth = root.GetComponent<CubismMouthController>() ?? root.AddComponent<CubismMouthController>();
            // 구 씬 실측 BlendMode 1 = Additive(enum은 Override=0/Additive=1/Multiply=2).
            // Multiply면 기본값 0인 모델에서 0을 곱하게 되어 입이 아예 안 열린다.
            mouth.BlendMode = CubismParameterBlendMode.Additive; mouth.MouthOpening = 1f;
            if (root.GetComponentsInChildren<CubismMouthParameter>().Length == 0) c.Diagnostics.Add("립싱크 파라미터 없음");
            if (ctx.AudioInput != null)
            {
                var ami = root.AddComponent<CubismAudioMouthInput>();
                ami.AudioInput = ctx.AudioInput; ami.SamplingQuality = CubismAudioSamplingQuality.High; ami.Gain = 2f; ami.Smoothing = 0.2f;
            }
            else c.Diagnostics.Add(DiagNoAudioSource);

            // 시선 — Additive(2026-08-20 품질 점검에서 Override→Additive): CubismLookParameter.TickAndEvaluate는
            // "목표 위치 × Factor"라는 0 중심 오프셋을 돌려주므로 더하기 블렌드가 곧 "모션 위에 시선"이다.
            // Override였을 때는 시선이 켜지면(기본값) 머리 X/Y·몸 X/Y/Z·눈동자 채널의 대기·터치 모션이 매 프레임 덮여
            // 머리 Z만 보였다. 누적은 없다 — ParameterStore가 SaveParameters(150, 모션 직후·시선 이전) 값을 다음 프레임
            // OnModelUpdate에서 복원하므로 표정 Add와 같은 규약으로 보호된다(CharacterLoaderTests.Lucia_ModelUpdate_RestoresParameterBaseline).
            // 마우스 극단 + 모션 극값이 겹치면 Core 클램프로 포화될 뿐 떨림은 없다.
            var look = root.AddComponent<CubismLookController>();
            look.BlendMode = CubismParameterBlendMode.Additive; look.Damping = 0.15f;
            // SDK(CubismLookController.OnLateUpdate) 계산식:
            //   GoalPosition = transform.InverseTransformPoint(target.GetPosition()) - Center.localPosition;
            // Center.localPosition이 목표에서 그대로 빠진다. 모델 루트를 주면 캐릭터 배치 좌표(구 씬 기준 수백 단위)만큼
            // 목표가 밀려 시선 파라미터가 한쪽 극단에 고정된다. 구 씬은 Main Camera Transform을 썼다
            // (localPosition (0,0,-2000) — z만 있고 어떤 시선 축도 z를 쓰지 않는다).
            look.Center = ctx.LookCenter != null ? ctx.LookCenter : (ctx.Parent != null ? ctx.Parent : root.transform);
            if (ctx.LookCenter == null)
                c.Diagnostics.Add(ctx.Parent != null
                    ? "시선 Center 미지정 → 부모 앵커로 대체"
                    : "시선 Center 미지정 → 모델 루트로 대체(배치 좌표만큼 시선이 어긋날 수 있음)");
            if (ctx.LookTarget != null) look.Target = ctx.LookTarget; else c.Diagnostics.Add("CubismLookTarget 없음 → 시선 추적 비활성");
            int lookCount = 0;
            if (m.hasLookParameters)
            {
                foreach (var spec in m.lookParameters)
                    if (paramById.TryGetValue(spec.id, out var p))
                    {
                        // 매니페스트가 같은 id를 두 번 적어도 컴포넌트는 하나만 — 중복이면 앞선 설정을 갱신한다.
                        var lp = p.GetComponent<CubismLookParameter>();
                        if (lp == null) { lp = p.gameObject.AddComponent<CubismLookParameter>(); lookCount++; }
                        lp.Axis = string.Equals(spec.axis, "Y", StringComparison.OrdinalIgnoreCase) ? CubismLookAxis.Y
                            : string.Equals(spec.axis, "Z", StringComparison.OrdinalIgnoreCase) ? CubismLookAxis.Z : CubismLookAxis.X;
                        lp.Factor = spec.factor;
                    }
                    else c.Diagnostics.Add("시선 파라미터 없음(매니페스트): " + spec.id);
            }
            else
                foreach (var (id, axis, factor) in AutoLook)
                    if (paramById.TryGetValue(id, out var p))
                    {
                        var lp = p.GetComponent<CubismLookParameter>();
                        if (lp == null) { lp = p.gameObject.AddComponent<CubismLookParameter>(); lookCount++; }
                        lp.Axis = axis; lp.Factor = factor;
                    }
            c.Diagnostics.Add("시선 파라미터 " + lookCount + "개");

            // 호흡
            var harmonic = root.AddComponent<CubismHarmonicMotionController>();
            // 구 씬 실측 BlendMode 0 = Override(enum은 Override=0/Additive=1/Multiply=2).
            // CubismHarmonicMotionParameter.Evaluate()는 원점 ± 진폭의 "절대값"을 돌려준다 →
            // Additive로 두면 기준선에 절대값이 계속 더해져 파라미터가 최대치로 포화되고 호흡이 안 보인다.
            harmonic.BlendMode = CubismParameterBlendMode.Override; harmonic.ChannelTimescales = new[] { 1f };
            var breathIds = HarmonicOwnedParameterIds(m);
            int breathCount = 0;
            foreach (var id in breathIds)
                if (paramById.TryGetValue(id, out var p) && p.GetComponent<CubismHarmonicMotionParameter>() == null)
                {
                    var hp = p.gameObject.AddComponent<CubismHarmonicMotionParameter>();
                    // 자연스러운 전 구간 호흡: 원점 중앙 ± 전 진폭, 3초 주기.
                    hp.Direction = CubismHarmonicMotionDirection.Centric;
                    hp.NormalizedOrigin = 0.5f; hp.NormalizedRange = 0.5f; hp.Duration = 3f;
                    breathCount++;
                }
            c.Diagnostics.Add("호흡 파라미터 " + breathCount + "개");

            // 표정 컨트롤러(ToModel OW=true가 부착) 확보
            c.Expression = root.GetComponent<CubismExpressionController>() ?? root.AddComponent<CubismExpressionController>();
            // 씬 실측: MainScene 오버라이드 UseLegacyBlendCalculation=1 — 표정 전환 블렌딩을 현재 앱과 동일하게
            c.Expression.UseLegacyBlendCalculation = true;

            // 모션 드라이버
            c.Driver = root.AddComponent<CubismMotionDriver>();
            c.Driver.Bind(model);
        }

        /// <summary>diag = 기록 대상(로드 시 c.Diagnostics, 재빌드 시 c.RebuildDiagnostics).</summary>
        static void BuildExpressions(LoadedCharacter c, string dir, CharacterManifest m, List<string> diag)
        {
            var list = ScriptableObject.CreateInstance<CubismExpressionList>();
            c.Owned.Add(list);   // 파일 IO 전에 등록 — 도중 예외가 나도 SO가 새지 않는다
            var objs = new List<CubismExpressionData>();
            foreach (var slot in EmotionSlots.All)
            {
                var file = m.ExpressionFor(slot);
                if (string.IsNullOrEmpty(file)) continue;
                var path = Path.Combine(dir, file);
                if (!File.Exists(path)) { diag.Add("표정 파일 없음: " + file); continue; }
                // 손상 JSON은 JsonUtility가 null이 아니라 예외를 던진다 — 파일 단위로 격리해야 한 슬롯 결함이
                // 나머지 슬롯(로드 시엔 캐릭터 전체)을 무너뜨리지 않는다(스펙 §6.4).
                CubismExp3Json json;
                try { json = CubismExp3Json.LoadFrom(File.ReadAllText(path)); }
                catch (Exception e) { diag.Add("표정 파싱 실패: " + file + " (" + e.Message + ")"); continue; }
                if (json == null) { diag.Add("표정 파싱 실패: " + file); continue; }
                var data = CubismExpressionData.CreateInstance(json);
                data.name = file;
                c.Owned.Add(data);
                c.SlotToIndex[slot] = objs.Count;
                objs.Add(data);
            }
            list.CubismExpressionObjects = objs.ToArray();
            c.ExpressionList = list;
            c.Expression.ExpressionsList = list;
            c.Expression.CurrentExpressionIndex = -1;
        }

        /// <summary>diag = 기록 대상(로드 시 c.Diagnostics, 재빌드 시 c.RebuildDiagnostics).</summary>
        static void BuildMotions(LoadedCharacter c, string dir, CharacterManifest m, List<string> diag)
        {
            foreach (var file in m.AllMotionFiles())
            {
                var path = Path.Combine(dir, file);
                if (!File.Exists(path)) { diag.Add("모션 파일 없음: " + file); continue; }
                var clip = MotionClipData.FromMotion3Json(File.ReadAllText(path), file);
                if (clip == null) { diag.Add("모션 파싱 실패: " + file); continue; }
                c.Motions[file] = clip;
            }
        }

        /// <summary>
        /// 매핑 창에서 표정 슬롯 변경 시 — 모델 재로드 없이 표정 리스트만 재구성(스펙 §6.2).
        /// clearDiagnostics=false면 재빌드 진단을 갈아 끼우지 않고 이어 쓴다 — 자동 매핑처럼
        /// 여러 재빌드를 연달아 호출해 한 진단 목록에 모아 보여줘야 할 때 쓴다.
        /// </summary>
        public static void RebuildExpressions(LoadedCharacter c, bool clearDiagnostics = true)
        {
            if (c == null || c.Root == null || c.Expression == null) return;
            // 재빌드 진단은 매번 갈아 끼운다 — 로드 진단(c.Diagnostics)은 건드리지 않는다.
            if (clearDiagnostics) c.RebuildDiagnostics.Clear();
            // 기존 표정 SO 파괴(Owned에서 제거)
            if (c.ExpressionList != null)
            {
                foreach (var d in c.ExpressionList.CubismExpressionObjects ?? new CubismExpressionData[0])
                    if (d != null) { c.Owned.Remove(d); LoadedCharacter.SafeDestroy(d); }
                c.Owned.Remove(c.ExpressionList);
                LoadedCharacter.SafeDestroy(c.ExpressionList);
                c.ExpressionList = null;
            }
            c.SlotToIndex.Clear();
            c.Expression.CurrentExpressionIndex = -1;
            try
            {
                BuildExpressions(c, c.Entry.Dir, c.Manifest, c.RebuildDiagnostics);
                if (c.Expression.isActiveAndEnabled)
                {
                    try
                    {
                        // 인덱스 -1 상태로 1회 갱신 → 내부 _lastExpressionIndex 재동기화. 같은 프레임에 같은 인덱스를
                        // 다시 지정해도 StartExpression이 돈다(스테일 가드 우회).
                        c.Expression.OnLateUpdate();
                    }
                    catch (Exception e) { Debug.LogWarning("[CharacterLoader] 표정 컨트롤러 재동기화 실패: " + e.Message); }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[CharacterLoader] 표정 재빌드 실패: " + e.Message);
                c.SlotToIndex.Clear();
            }
        }

        /// <summary>
        /// 대기/터치/파츠 모션 목록 변경 시 — 모션 사전만 재구성.
        /// clearDiagnostics=false면 재빌드 진단을 갈아 끼우지 않고 이어 쓴다(RebuildExpressions 참고).
        /// </summary>
        public static void RebuildMotions(LoadedCharacter c, bool clearDiagnostics = true)
        {
            if (c == null || c.Root == null) return;
            if (c.Kind == CharacterKind.Vrm)
            {
                if (clearDiagnostics) c.RebuildDiagnostics.Clear();
                c.VrmDriver?.StopAllMotions();
                OpenMascotAI.Characters.Vrm.VrmCharacterLoader.RebuildMotionSet(c, c.RebuildDiagnostics);
                return;
            }
            if (clearDiagnostics) c.RebuildDiagnostics.Clear();
            c.Driver?.Player.StopAll();
            c.Motions.Clear();
            BuildMotions(c, c.Entry.Dir, c.Manifest, c.RebuildDiagnostics);
        }

        /// <summary>슬롯의 기존 스프라이트·텍스처를 파괴하고 Owned/사전에서 제거한다(없으면 무시).</summary>
        static void DestroyEmotionImage(LoadedCharacter c, string slot)
        {
            if (!c.EmotionImages.TryGetValue(slot, out var old)) return;
            c.EmotionImages.Remove(slot);
            if (old == null) return;
            var oldTex = old.texture;
            c.Owned.Remove(old); LoadedCharacter.SafeDestroy(old);
            if (oldTex != null) { c.Owned.Remove(oldTex); LoadedCharacter.SafeDestroy(oldTex); }
        }

        /// <summary>
        /// 슬롯 1개 로드 — "새 것 성공 후 교체". 빈 슬롯이면 기존 항목 파괴·제거 후 true(비움은 의도된 제거).
        /// 파일이 있으면 경로 검사·디코드를 먼저 하고, 실패하면 기존 항목을 건드리지 않고 false + diag 1줄.
        /// 성공했을 때만 기존 항목을 파괴하고 새 것으로 바꾼다. 경로 탈출(캐릭터 폴더 밖)은 거부한다(스펙 §3.2).
        /// </summary>
        static bool LoadEmotionImage(LoadedCharacter c, string dir, CharacterManifest m, string slot, List<string> diag)
        {
            var file = m.EmotionImageFor(slot);
            if (string.IsNullOrEmpty(file)) { DestroyEmotionImage(c, slot); return true; }
            var full = SafeFullPath(Path.Combine(dir, file));
            if (!CharacterPaths.IsInside(dir, full)) { diag?.Add($"감정 이미지 경로가 캐릭터 폴더 밖({slot}): {file}"); return false; }
            if (!File.Exists(full)) { diag?.Add($"감정 이미지 파일 없음({slot}): {file}"); return false; }
            if (!CharacterEmotionImageLoader.TryLoad(full, slot, out var tex, out var sprite, out var d)) { diag?.Add(d); return false; }
            DestroyEmotionImage(c, slot);
            c.Owned.Add(tex); c.Owned.Add(sprite);
            c.EmotionImages[slot] = sprite;
            if (!string.IsNullOrEmpty(d)) diag?.Add(d);
            return true;
        }

        /// <summary>
        /// 설정 카드에서 슬롯 변경/비움 시 — 모델 재로드 없이 그 슬롯만 다시 읽는다. 진단은 c.Diagnostics에 쌓지 않고
        /// 반환값으로만 돌려준다(카드가 상태줄에 표시). 빈 슬롯은 항목 제거 후 true.
        /// 새 파일 로드가 실패하면 기존 이미지를 유지한다(비움은 제거).
        /// </summary>
        public static bool ReloadEmotionImage(LoadedCharacter c, string slot, out string diag)
        {
            diag = "";
            if (c == null || c.Entry == null || c.Manifest == null || !EmotionImageSlots.IsValid(slot)) return false;
            var list = new List<string>();
            bool ok = LoadEmotionImage(c, c.Entry.Dir, c.Manifest, slot, list);
            diag = list.Count > 0 ? string.Join(" | ", list) : "";
            return ok;
        }

        /// <summary>미리보기 재생용 — 캐시에 있으면 그것, 없으면 파일에서 파싱(캐시에 넣지 않음).</summary>
        public static MotionClipData LoadMotionForPreview(LoadedCharacter c, string relFile)
        {
            if (c == null || string.IsNullOrEmpty(relFile)) return null;
            if (c.Motions.TryGetValue(relFile, out var cached)) return cached;
            var path = Path.Combine(c.Entry.Dir, relFile);
            if (!File.Exists(path)) return null;
            return MotionClipData.FromMotion3Json(File.ReadAllText(path), relFile);
        }

        static void Normalize(LoadedCharacter c)
        {
            var ci = c.Model.CanvasInformation;
            float units = ci.PixelsPerUnit > 0f ? ci.CanvasHeight / ci.PixelsPerUnit : 0f;
            c.BaseScale = (units > 0f && ReferenceCanvasHeightUnits > 0f) ? ReferenceCanvasHeightUnits / units : 1f;
            c.Root.transform.localScale = new Vector3(c.BaseScale, c.BaseScale, c.BaseScale);   // 구 씬과 동일하게 z도 맞춘다
            c.Diagnostics.Add($"캔버스 {ci.CanvasWidth}x{ci.CanvasHeight}px, {ci.PixelsPerUnit}px/unit → BaseScale {c.BaseScale:F4}");
        }
    }
}
