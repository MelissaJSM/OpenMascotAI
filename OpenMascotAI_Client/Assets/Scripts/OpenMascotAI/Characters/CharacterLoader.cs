// ──────────────────────────────────────────────────────────────────────────────
// Characters/CharacterLoader.cs — CharacterLoader의 본체(partial의 중심 조각).
// Live2D 캐릭터 로드 파이프라인: model3 해석 → moc3/텍스처 프리패치·검사 → 텍스처 디코드(코루틴은 1장/프레임) → CubismModel 생성 →
// 배선(Wire) → 표정/체크리스트 변환/역할 맵/클립 보충/모션/민감 영역 → 정규화·ParameterStore 재바인드 → 감정 이미지.
// 진입점: CharacterHost가 TryLoadSync(기동)·LoadAsync(교체 코루틴)를 부르고, VRM은 LoadAsync가 VrmCharacterLoader로 위임한다.
// 매핑 창은 RebuildExpressions/RebuildMotions/LoadMotionForPreview로 재로드 없이 부분 재구성한다. 메인 스레드 전용.
// 다른 조각: .Assets(파일 읽기) .Wire(씬 배선) .Emotion(감정 이미지) .Sensitive(민감 부위) .Checklist(체크리스트 변환).
// EN: Core of the Live2D character load pipeline — parse model3, prefetch/validate moc3 and textures, decode
//     textures (one per frame on the coroutine path), build the CubismModel, wire components, build expressions/
//     motions, estimate sensitive regions, normalize scale and rebind the ParameterStore, then load emotion images.
//     Entered from CharacterHost via TryLoadSync (boot) / LoadAsync (switch); VRM is delegated to VrmCharacterLoader.
//     The mapping window uses Rebuild* to partially rebuild without a reload. Main thread only.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework;
using Live2D.Cubism.Framework.Expression;
using Live2D.Cubism.Framework.Json;
using OpenMascotAI.Characters.Motion;
using OpenMascotAI.Diagnostics;
using UnityEngine;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Characters
{
    /// <summary>스펙 §4 — model3 → CubismModel 런타임 생성 + 씬과 동일한 부가 배선.</summary>
    public static partial class CharacterLoader
    {
        /// <summary>
        /// 기준 캔버스 높이(월드 단위 = 미터) = 멜리사3 실측 CanvasHeight/PixelsPerUnit(1.414465).
        /// 세계 단위 통일(스펙 2026-08-17 §2): 카메라 z=-2·FOV 60 세계에서 멜리사3 BaseScale=1,
        /// 다른 모델은 같은 화면 높이로 정규화된다. (구 씬은 루트 스케일 1000·카메라 z=-2000 — 픽셀 결과 동일.)
        /// </summary>
        public const float ReferenceCanvasHeightUnits = 1.414465f; // 2026-08-15 멜리사3 실측 (2026-08-17 ×1000 제거)

        /// <summary>ctx.AudioInput이 없을 때 남기는 진단 문구(소비자·테스트가 문자열을 공유한다).</summary>
        public const string DiagNoAudioSource = "AudioSource 없음 → 립싱크 입력 미부착";   // loc-ignore — 진단

        // 시선·립싱크·눈깜빡임·호흡이 소유한 파라미터 ID는 Live2DOwnedParameters가 정의한다 — 아래는 기존 공개 이름을 유지하는 위임.
        /// <inheritdoc cref="Live2DOwnedParameters.LookOwnedParameterIds"/>
        public static IEnumerable<string> LookOwnedParameterIds(CharacterManifest m)
            => Live2DOwnedParameters.LookOwnedParameterIds(m);

        /// <inheritdoc cref="Live2DOwnedParameters.MouthOwnedParameterIds"/>
        public static IEnumerable<string> MouthOwnedParameterIds(CharacterManifest m, Model3Info info)
            => Live2DOwnedParameters.MouthOwnedParameterIds(m, info);

        /// <inheritdoc cref="Live2DOwnedParameters.BlinkOwnedParameterIds"/>
        public static IEnumerable<string> BlinkOwnedParameterIds(Model3Info info)
            => Live2DOwnedParameters.BlinkOwnedParameterIds(info);

        /// <inheritdoc cref="Live2DOwnedParameters.HarmonicOwnedParameterIds"/>
        public static IEnumerable<string> HarmonicOwnedParameterIds(CharacterManifest m)
            => Live2DOwnedParameters.HarmonicOwnedParameterIds(m);

        /// <inheritdoc cref="Live2DOwnedParameters.RuntimeOwnedParameterIds"/>
        public static IEnumerable<string> RuntimeOwnedParameterIds(CharacterManifest m, Model3Info info)
            => Live2DOwnedParameters.RuntimeOwnedParameterIds(m, info);

        /// <summary>동기 로드(기동·테스트·에디터) — LoadSteps를 프레임 양보 없이 끝까지 돌린다(파일 읽기는 프리패치 블로킹 대기).
        /// VRM은 비동기 전용이라 거절한다. 실패 시 result=null + error. 메인 스레드 전용.</summary>
        public static bool TryLoadSync(CharacterEntry entry, LoaderContext ctx, out LoadedCharacter result, out string error)
        {
            if (entry?.Manifest != null && entry.Manifest.Kind == CharacterKind.Vrm) { result = null; error = Loc.T("VRM 캐릭터는 이 방법으로 불러올 수 없어요(비동기로만 불러와요)."); return false; }
            PerfProbe.BeginCharacterLoad(entry?.Id ?? "?");   // 측정 전용(PerfProbe.LastCharacterLoad) — 아래 LoadSteps 단계 경계가 표식을 찍는다
            LoadedCharacter r = null; string e = null;
            var steps = LoadSteps(entry, ctx, (rr, ee) => { r = rr; e = ee; }, blockingIo: true);
            while (steps.MoveNext()) { }
            result = r; error = e ?? "";
            return r != null;
        }

        /// <summary>코루틴용 — 텍스처 1장/프레임으로 분할. 완료 시 done(loaded 또는 null, error).</summary>
        public static IEnumerator LoadAsync(CharacterEntry entry, LoaderContext ctx, Action<LoadedCharacter, string> done)
        {
            // VRM은 전용 로더로 위임(스펙 2026-08-17 §3.3). 중첩 yield 없이 열거자를 그대로 넘긴다 — 수동 MoveNext 소비자(TryLoadSync 류)와도 호환.
            // 식 문맥에서 `Vrm.`은 LoadedCharacter.Vrm 필드가 아니라 네임스페이스임을 전체 이름으로 명시.
            PerfProbe.BeginCharacterLoad(entry?.Id ?? "?");   // 측정 전용 — VRM은 단계 표식 없이 Host의 adopt만 찍힌다
            if (entry?.Manifest != null && entry.Manifest.Kind == CharacterKind.Vrm) return OpenMascotAI.Characters.Vrm.VrmCharacterLoader.LoadAsync(entry, ctx, done);
            return LoadSteps(entry, ctx, done, blockingIo: false);
        }

        /// <summary>blockingIo=true(동기 경로): 프리패치 결과를 블로킹으로 기다린다. false(코루틴): 읽기가 끝날 때까지 프레임을 넘긴다.
        /// 어느 쪽이든 moc3·텍스처 파일 읽기는 워커에서 병렬로 먼저 시작된다(BeginPrefetch) — 메인은 검사·디코드만.</summary>
        static IEnumerator LoadSteps(CharacterEntry entry, LoaderContext ctx, Action<LoadedCharacter, string> done, bool blockingIo)
        {
            if (entry == null || entry.Manifest == null) { done(null, Loc.T("캐릭터 항목이 비어 있음")); yield break; }
            ctx = ctx ?? new LoaderContext();
            var manifest = entry.Manifest;
            var dir = entry.Dir;
            var model3Path = Path.Combine(dir, manifest.model3);
            if (!File.Exists(model3Path)) { done(null, Loc.F("model3 없음: {0}", model3Path)); yield break; }

            var info = Model3Reader.FromFile(model3Path);
            if (info == null) { done(null, Loc.F("model3 해석 실패: {0}", model3Path)); yield break; }
            var mocPath = Path.Combine(dir, info.Moc);
            if (string.IsNullOrEmpty(info.Moc) || !File.Exists(mocPath)) { done(null, Loc.F("moc3 없음: {0}", info.Moc)); yield break; }
            foreach (var t in info.Textures)
                if (!File.Exists(Path.Combine(dir, t))) { done(null, Loc.F("텍스처 없음: {0}", t)); yield break; }
            PerfProbe.MarkCharacterLoad("manifest");

            // moc3·텍스처 파일을 워커에서 병렬로 읽기 시작(메인은 아래서 검사·디코드만). 텍스처 바이트는 LoadImage 직전까지 dict에만 산다.
            var mocFull = SafeFullPath(mocPath);
            var readPaths = new List<string> { mocFull };
            foreach (var t in info.Textures) readPaths.Add(SafeFullPath(Path.Combine(dir, t)));
            var prefetch = BeginPrefetch(readPaths);

            // moc3는 GameObject를 만들기 전에 읽고 검사한다 — ToModel 안에서 실패하면 반쯤 만들어진 모델이 남는다.
            if (!blockingIo) while (!IsPrefetchReady(prefetch, mocFull)) yield return null;
            if (!TryTakePrefetched(prefetch, mocFull, out var mocBytes, out var mocErr)) { done(null, Loc.F("moc3 읽기 실패: {0} — {1}", info.Moc, mocErr)); yield break; }
            if (!HasMocConsistency(mocBytes)) { done(null, Loc.F("moc3 형식이 손상되었거나 지원 버전보다 높음: {0}", info.Moc)); yield break; }
            PerfProbe.MarkCharacterLoad("moc");

            var loaded = new LoadedCharacter { Id = entry.Id, Entry = entry };
            loaded.Diagnostics.AddRange(entry.Warnings);

            // 1) 텍스처(프레임 분할)
            var textures = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in info.Textures)
            {
                var full = SafeFullPath(Path.Combine(dir, t));
                if (!blockingIo) while (!IsPrefetchReady(prefetch, full)) yield return null;
                if (!TryTakePrefetched(prefetch, full, out var png, out var readErr)) { loaded.Dispose(); done(null, Loc.F("텍스처 읽기 실패: {0} — {1}", t, readErr)); yield break; }
                var tex = CharacterTextureLoader.Load(png, manifest.TextureQuality, out var diag);
                if (tex == null) { loaded.Dispose(); done(null, Loc.F("텍스처 디코드 실패: {0} ({1})", t, diag)); yield break; }
                tex.name = Path.GetFileName(t);
                textures[full] = tex;
                loaded.Owned.Add(tex);
                loaded.Diagnostics.Add("텍스처 " + t + ": " + diag);   // loc-ignore — 진단(CharacterHost.SummaryKeys가 매칭)
                yield return null;
            }
            PerfProbe.MarkCharacterLoad("textures");

            // 2) 모델
            GameObject root;
            CubismModel model;
            string physics3Json = null;   // Wire가 물리 릭을 직접 만들어 소유한다(스펙 2026-09-24 §3-4)
            try
            {
                var json = CubismModel3Json.LoadAtPath(model3Path, (type, path) => LoadAsset(type, path, textures, mocFull, mocBytes));
                if (json == null) throw new IOException("model3 파싱 실패");
                model = json.ToModel(CubismBuiltinPickers.MaterialPicker, CubismBuiltinPickers.TexturePicker, true);
                if (model == null) throw new IOException("ToModel 실패(moc 손상?)");
                root = model.gameObject;
                // SDK의 Physics3Json 게터는 참조 파일을 다시 읽는다(작은 동기 IO 1회). 실패해도 모델은 이미 섰으므로 "물리 없음"으로만 떨어뜨린다.
                try { physics3Json = json.Physics3Json; } catch (Exception) { physics3Json = null; }
            }
            catch (Exception ex) { loaded.Dispose(); done(null, Loc.F("모델 생성 실패: {0}", ex.Message)); yield break; }
            PerfProbe.MarkCharacterLoad("model");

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
                Wire(loaded, info, manifest, ctx, physics3Json);
                PerfProbe.MarkCharacterLoad("wire");
                BuildExpressions(loaded, dir, manifest, loaded.Diagnostics);
                PerfProbe.MarkCharacterLoad("expressions");
                // 옛 모션 출처 정책 → 체크 상태(스펙 2026-09-09 모션 체크리스트 §3-2). 보충·모션 빌드보다 먼저 — 목록이 확정된 뒤에 그 위에서 판단한다.
                // 첫 로드에서 매니페스트를 두 번 저장할 수 있다(변환 + 아래 보충) — 의도한 것이다: 각자 독립적으로 멱등하고,
                // 한쪽이 실패해도 다음 로드에 그쪽만 다시 한다.
                // 변환은 원작자 목록에서 oma_를 빼므로 "자동 세트가 있다"는 보충 전제가 뒤집힐 수 있다 — 변환 전 상태를 기억해 넘긴다(스펙 §3-2).
                bool hadOwnSetBeforeMigration = AutoGen.Live2DAutoSet.HasOwnSet(manifest);
                MigrateMotionChecklist(manifest, dir, NoBuiltinKeys, loaded.Diagnostics);
                // 역할 맵(스펙 2026-09-09 §5-2 공용) — 절차 폴백 환산과 보충 생성이 같은 맵을 쓴다
                var roleMap = ResolveRoleMap(loaded, info, manifest, Path.GetDirectoryName(model3Path), loaded.Diagnostics);
                if (loaded.Driver != null) loaded.Driver.BindTouchRoles(roleMap);
                TopUpAutoGroupClips(loaded, dir, manifest, roleMap, loaded.Diagnostics, forceOwnSet: hadOwnSetBeforeMigration);   // BuildMotions 앞 — 새 파일(머리·몸·가슴·아래)을 모션 사전에 실으려면
                BuildMotions(loaded, dir, manifest, loaded.Diagnostics);
                SuggestSensitiveGroups(loaded, manifest, loaded.Diagnostics);
                // 마지막 RefreshParameterStore/ForceUpdateNow 앞 — 순서가 계약이다(SDK 확인 2026-09-09).
                // ① 이 시점엔 CubismModel._parameterStore가 아직 null이라(아래 RefreshParameterStore 주석의 함정)
                //    Update()가 RestoreParameters()를 부르지 않는다 → 프로브가 쓴 min/max가 그대로 산다.
                // ② RefreshParameterStore()는 Refresh() → SaveParameters()로 "매 프레임 되돌릴 기준선"을 찍는다.
                //    프로브를 그 뒤로 옮기면 흔든 포즈가 기준선에 실릴 수 있다. 프로브 → 복원 → 기준선 순서를 지킨다.
                EstimateSensitiveRegions(loaded, manifest, info, roleMap, loaded.Diagnostics);
                PerfProbe.MarkCharacterLoad("motions");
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
            catch (Exception ex) { loaded.Dispose(); done(null, Loc.F("배선 실패: {0}", ex.Message)); yield break; }

            PerfProbe.MarkCharacterLoad("normalize");

            // 3) 감정 이미지(말풍선·채팅 프로필) — 실패는 슬롯 단위 진단, 캐릭터 로드는 계속.
            foreach (var slot in EmotionImageSlots.All) LoadEmotionImage(loaded, dir, manifest, slot, loaded.Diagnostics);
            PerfProbe.MarkCharacterLoad("emotion_images");

            done(loaded, "");
        }

        /// <summary>2D 민감 부위(Chest/LowerBody) 자동 제안(2026-08-29 사용자 요청 "자동으로 할 수 있는 건 자동으로") —
        /// 그룹이 비어 있으면 드로어블 이름 휴리스틱(Live2DAutoSet.SuggestSensitiveDrawables)으로 **메모리에서만** 채운다.
        /// 저장하지 않는 이유: 로드마다 결정적으로 재제안되므로 영속화가 불필요하고, 오탐이면 사용자가 매핑 창에서
        /// 고치는 순간 그 저장에 함께 실린다. 사용자가 이미 지정한 그룹(접두사 있음)은 절대 건드리지 않는다.
        /// 3D는 본 콜라이더가 자동이라 해당 없음.</summary>
        static void SuggestSensitiveGroups(LoadedCharacter c, CharacterManifest m, List<string> diag)
        {
            if (c.Model == null || m?.partGroups == null) return;
            var ids = new List<string>();
            foreach (var d in c.Model.Drawables) if (d != null) ids.Add(d.name);   // 히트 판정(CharacterHitService)이 쓰는 것과 같은 이름
            var (chest, lower) = AutoGen.Live2DAutoSet.SuggestSensitiveDrawables(ids);
            FillSensitiveGroup(m, Vrm.VrmBoneGroups.Chest, chest, "가슴", diag);   // loc-ignore
            FillSensitiveGroup(m, Vrm.VrmBoneGroups.LowerBody, lower, "아래", diag);   // loc-ignore
        }

        /// <summary>token 이름의 파츠 그룹에 사용자 지정 접두사가 없을 때만 휴리스틱 결과(found)를 메모리상 drawableIdPrefixes로 넣고 진단 1줄.</summary>
        static void FillSensitiveGroup(CharacterManifest m, string token, string[] found, string label, List<string> diag)
        {
            if (found.Length == 0) return;
            foreach (var g in m.partGroups)
            {
                if (g == null || g.name != token) continue;
                if (m.HasDrawablePrefixes(token)) return;   // 사용자 지정 존중(자동 영역 판정과 같은 단일 출처 — 스펙 2026-09-09 §3-3)
                g.drawableIdPrefixes = found;
                diag?.Add(label + " 부위 자동 매핑(이름 휴리스틱): " + string.Join(", ", found) + " — 틀리면 매핑 창에서 수정");   // loc-ignore
                return;
            }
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
                if (!File.Exists(path)) { diag.Add("표정 파일 없음: " + file); continue; }   // loc-ignore
                // 손상 JSON은 JsonUtility가 null이 아니라 예외를 던진다 — 파일 단위로 격리해야 한 슬롯 결함이
                // 나머지 슬롯(로드 시엔 캐릭터 전체)을 무너뜨리지 않는다(스펙 §6.4).
                CubismExp3Json json;
                try { json = CubismExp3Json.LoadFrom(File.ReadAllText(path)); }
                catch (Exception e) { diag.Add("표정 파싱 실패: " + file + " (" + e.Message + ")"); continue; }   // loc-ignore
                if (json == null) { diag.Add("표정 파싱 실패: " + file); continue; }   // loc-ignore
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
                if (!File.Exists(path)) { diag.Add("모션 파일 없음: " + file); continue; }   // loc-ignore
                var clip = MotionClipData.FromMotion3Json(File.ReadAllText(path), file);
                if (clip == null) { diag.Add("모션 파싱 실패: " + file); continue; }   // loc-ignore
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
                        //
                        // 이 호출은 SDK 갱신 체인 밖(UI 콜백 = Update 단계)에서 돈다 — 표정이 켜져 있으면 그 값이
                        // 파라미터에 더해진 채 ParameterStore(150)가 기준선으로 저장해 영구 잔류한다(2026-09-09 실측:
                        // 로딩 표정 중 재빌드 → 눈 −0.2·해킹중 0.75 고정, 이후 표정이 끝나도 눈이 감긴 채 남음).
                        // 페이드 북키핑(EndTime·_lastExpressionIndex)만 남기고 파라미터 값은 되돌린다.
                        var ps = c.Model != null ? c.Model.Parameters : null;
                        var saved = ps != null ? new float[ps.Length] : null;
                        if (saved != null) for (int i = 0; i < ps.Length; i++) saved[i] = ps[i] != null ? ps[i].Value : 0f;
                        try { c.Expression.OnLateUpdate(); }
                        finally { if (saved != null) for (int i = 0; i < ps.Length; i++) if (ps[i] != null) ps[i].Value = saved[i]; }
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
        /// VRM은 폴더 클립만 증감하고 기본 세트는 유지한다 — 재생 정지 여부도 VrmCharacterLoader.RebuildMotionSet이 정한다(P30).
        /// </summary>
        public static void RebuildMotions(LoadedCharacter c, bool clearDiagnostics = true)
        {
            if (c == null || c.Root == null) return;
            if (c.Kind == CharacterKind.Vrm)
            {
                if (clearDiagnostics) c.RebuildDiagnostics.Clear();
                OpenMascotAI.Characters.Vrm.VrmCharacterLoader.RebuildMotionSet(c, c.RebuildDiagnostics);
                return;
            }
            if (clearDiagnostics) c.RebuildDiagnostics.Clear();
            // 미리보기 중 만들기/삭제 — 캐릭터는 화면에 남으므로 즉시 정지(StopAll) 대신 끝값으로 페이드 복귀(복귀 항목은 클립을 참조하지 않아 Motions.Clear와 무관)
            c.Driver?.Player.FadeOutAll(Time.time);
            c.Motions.Clear();
            BuildMotions(c, c.Entry.Dir, c.Manifest, c.RebuildDiagnostics);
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

        /// <summary>세계 단위 정규화 — 캔버스 높이(CanvasHeight/PixelsPerUnit)를 ReferenceCanvasHeightUnits에 맞추는 BaseScale을 구해 루트 스케일에 적용한다(스펙 2026-08-17 §2).</summary>
        static void Normalize(LoadedCharacter c)
        {
            var ci = c.Model.CanvasInformation;
            float units = ci.PixelsPerUnit > 0f ? ci.CanvasHeight / ci.PixelsPerUnit : 0f;
            c.BaseScale = (units > 0f && ReferenceCanvasHeightUnits > 0f) ? ReferenceCanvasHeightUnits / units : 1f;
            c.Root.transform.localScale = new Vector3(c.BaseScale, c.BaseScale, c.BaseScale);   // 구 씬과 동일하게 z도 맞춘다
            c.Diagnostics.Add($"캔버스 {ci.CanvasWidth}x{ci.CanvasHeight}px, {ci.PixelsPerUnit}px/unit → BaseScale {c.BaseScale:F4}");   // loc-ignore
        }
    }
}
