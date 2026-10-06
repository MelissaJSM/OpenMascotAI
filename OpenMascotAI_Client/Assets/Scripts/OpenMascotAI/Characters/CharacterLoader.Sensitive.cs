// ──────────────────────────────────────────────────────────────────────────────
// Characters/CharacterLoader.Sensitive.cs — CharacterLoader의 2D 민감 부위·자동 파츠 그룹 조각(partial).
// 역할 맵 구성(ResolveRoleMap, 매핑 창 "만들기"와 공용) · 로드 시 비어 있는 자동 그룹에 반응 클립 보충(TopUpAutoGroupClips) ·
// 눈/입 파라미터를 흔들어 얼굴 앵커를 찾고 자동 영역을 추정(EstimateSensitiveRegions). LoadSteps가 정해진 순서로 부른다.
// EN: CharacterLoader partial for Live2D sensitive/auto part groups: builds the parameter role map (shared with
//     the mapping window), tops up empty auto groups with generated reaction clips at load, and probes eye/mouth
//     parameters to estimate head/body/chest/lower regions. Called from LoadSteps in a fixed order.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Live2D.Cubism.Core;
using Live2D.Cubism.Rendering;
using OpenMascotAI.Characters.AutoGen;
using UnityEngine;

namespace OpenMascotAI.Characters
{
    /// <summary>2D 민감 부위(스펙 2026-09-09): 역할 맵 공용 구성, 얼굴 앵커 탐지 → 자동 영역, 로드 시 자동 파츠 그룹 클립 보충.</summary>
    public static partial class CharacterLoader
    {
        /// <summary>
        /// 자동 생성기용 역할 맵 구성 — 매핑 창 "만들기"와 로더(보충·절차 반응)가 같은 결정을 쓴다(스펙 §5-2).
        /// 파라미터 목록(모델) + cdi3 표시 이름(보조 힌트, 못 읽으면 notes에 남기고 표준 ID 단계만) + 런타임 소유 ID(금지) + 시선 소유 ID.
        /// </summary>
        public static Live2DRoleMap ResolveRoleMap(LoadedCharacter c, Model3Info info, CharacterManifest m, string model3DirAbs, List<string> notes)
        {
            var names = new Dictionary<string, string>();
            if (info != null && !string.IsNullOrEmpty(info.DisplayInfo) && !string.IsNullOrEmpty(model3DirAbs))
            {
                try { names = Live2DAutoSet.DisplayNamesFromJson(File.ReadAllText(Path.Combine(model3DirAbs, info.DisplayInfo))); }
                catch (Exception e) { notes?.Add("cdi3를 읽지 못해 이름 힌트를 건너뜁니다(" + e.GetType().Name + ")"); }
            }
            var descs = new List<Live2DParamDescriptor>();
            if (c?.Model != null)
                foreach (var p in c.Model.Parameters)
                    descs.Add(new Live2DParamDescriptor
                    {
                        Id = p.Id, Min = p.MinimumValue, Max = p.MaximumValue, Default = p.DefaultValue,
                        DisplayName = names.TryGetValue(p.Id, out var n) ? n : "",
                    });
            return Live2DParamResolver.Resolve(descs, RuntimeOwnedParameterIds(m, info), LookOwnedParameterIds(m));
        }

        /// <summary>model3 폴더(절대) — 캐릭터 폴더 안일 때만. 밖이거나 해석 불가면 null(매니페스트는 사용자가 손댈 수 있는 텍스트다).</summary>
        static string Model3DirInside(string characterDir, CharacterManifest m, out string baseDir)
        {
            var m3 = CharacterPaths.NormalizeRelative(m.model3);
            baseDir = m3.Contains("/") ? m3.Substring(0, m3.LastIndexOf('/') + 1) : "";
            try
            {
                var abs = Path.GetDirectoryName(Path.GetFullPath(Path.Combine(characterDir, m3.Replace('/', Path.DirectorySeparatorChar))));
                return !string.IsNullOrEmpty(abs) && CharacterPaths.IsInside(characterDir, abs) ? abs : null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// 로드 시 자동 파츠 그룹(머리·몸·가슴·아래) 반응 클립 보충(스펙 2026-09-09 자동 파츠 그룹 §5-4) — 조건은
        /// <see cref="Live2DAutoSet.NeedsAutoGroupTopUp(CharacterManifest, bool)"/> 하나이고, <b>비어 있는 그룹만</b> 개별로 채운다
        /// (<see cref="Live2DAutoSet.AutoGroupTopUpTargets"/>): 어느 그룹에 원작자 클립이 있으면 그쪽 결과를 비워서
        /// 기록도 연결도 하지 않는다(안 그러면 변환이 좁혀 둔 목록·사용자가 끈 체크가 되살아난다).
        /// 전신 터치 목록도 마찬가지로 건드리지 않는다(<c>wireWholeBodyTouch: false</c>) — 사용자가 비워 둔 목록을 되살리지 않는다.
        /// forceOwnSet은 "변환 전에 자동 세트가 있었다" — 변환이 원작자 목록에서 oma_를 뺀 뒤라도 전제는 유지한다(모션 체크리스트 §3-2).
        /// BuildMotions 앞에서 불러야 새 파일이 모션 사전에 실린다. 실패는 진단에만 남기고 로드는 계속.
        /// </summary>
        static void TopUpAutoGroupClips(LoadedCharacter c, string dir, CharacterManifest m, Live2DRoleMap map, List<string> diag, bool forceOwnSet = false)
        {
            if (!Live2DAutoSet.NeedsAutoGroupTopUp(m, forceOwnSet)) return;
            // 게이트가 통과했으니 이제 "어느 그룹을" 채울지 받는다(Build·Prune 인자).
            Live2DAutoSet.AutoGroupTopUpTargets(m, out var fillChest, out var fillLower, out var fillHead, out var fillBody);
            var model3DirAbs = Model3DirInside(dir, m, out var baseDir);
            if (model3DirAbs == null) { diag.Add("파츠 그룹 반응 클립 보충 실패: model3 경로가 캐릭터 폴더 밖이거나 해석 불가"); return; }
            var result = Live2DMotionCatalog.Build(map, new string[0], needIdle: false, needTouch: fillHead || fillBody, needReact: false,
                                                   needSensitive: fillChest || fillLower, needHeadTouch: fillHead);
            Live2DAutoSet.PruneForTopUp(result, fillChest, fillLower, fillHead, fillBody);   // WriteAll 앞 — 대상 아닌 그룹은 파일도 연결도 없음
            int written = Live2DAutoSet.WriteAll(model3DirAbs, result);
            if (written == 0)
            {
                diag.Add("파츠 그룹 반응 클립: 쓸 파라미터 없음 → 전신/절차 폴백");
                diag.AddRange(result.Notes);
                return;
            }
            var wired = Live2DAutoSet.Apply(m, result, baseDir, wireWholeBodyTouch: false);
            bool saved = m.Save(dir);
            var parts = new List<string>();
            Live2DAutoSet.TopUpBreakdown(result, out var headN, out var bodyN, out var chestN, out var lowerN);   // WriteAll 뒤 = 실제 쓰인 수
            if (headN > 0) parts.Add("머리 " + headN);
            if (bodyN > 0) parts.Add("몸 " + bodyN);
            if (chestN > 0) parts.Add("가슴 " + chestN);
            if (lowerN > 0) parts.Add("아래 " + lowerN);
            diag.Add("파츠 그룹 반응 클립 " + written + "개 보충(" + string.Join("·", parts) + ")"
                     + (saved ? "" : " — ⚠ 매니페스트 저장 실패(다음 실행에 다시 보충)"));
            diag.AddRange(wired);
            diag.AddRange(result.Notes);
        }

        /// <summary>
        /// 얼굴 앵커 탐지 → 자동 영역(스펙 §3-1·§3-2). 눈(깜빡임 파라미터)·입(립싱크 파라미터)을 최소↔최대로 두 번 갱신해
        /// 정점이 움직인 드로어블을 찾는다. 파라미터는 원래 값으로 되돌린다. 마지막 RefreshParameterStore/ForceUpdateNow 앞에서 부른다.
        /// model3의 그룹을 그대로 믿지 않는다(2026-10-06, 규칙은 Live2DFaceAnchor): 표준 눈 뜨기·입 벌리기 ID가 있으면 그것만 흔들고,
        /// 눈 무리에서 동떨어진 드로어블은 빼고, 눈동자(시선) 파라미터로 찾은 자리와 맞춰 본다 — 깜빡임 그룹에 꼬리 파라미터를 넣어 둔
        /// 모델(LiveroiD_A-Y01)에서 꼬리가 "눈"에 섞여 추정이 통째로 포기되던 것을 막는다.
        /// </summary>
        static void EstimateSensitiveRegions(LoadedCharacter c, CharacterManifest m, Model3Info info, Live2DRoleMap roleMap, List<string> diag)
        {
            var model = c?.Model;
            if (model == null || m == null) return;
            var drawables = model.Drawables;
            if (drawables == null || drawables.Length == 0) return;
            // 프로브는 네이티브 갱신·정점 읽기를 건드린다 — 여기서 터지면 LoadSteps의 catch가 캐릭터를 통째로 버린다.
            // 자동 영역은 있으면 좋은 보조 기능이므로 진단으로 강등하고 수동 매핑에 맡긴다.
            try
            {
                var ci = model.CanvasInformation;
                float canvasH = ci.PixelsPerUnit > 0f ? ci.CanvasHeight / ci.PixelsPerUnit : 1f;
                float eps = canvasH * 0.002f;

                // 눈·입 프로브는 전 드로어블을 본다 — 쉬는 자세에서 숨어 있는 감은 눈 메시가 흔들리면 그것도 눈이다.
                var notes = new List<string>();
                Rect? blinkEyes = null;
                var eyeIds = Live2DFaceAnchor.EyeProbeIds(Live2DOwnedParameters.BlinkOwnedParameterIds(info));
                if (Live2DFaceAnchor.TryRobustUnion(ProbeMoved(model, drawables, eyeIds, eps), out var fromBlink, out int dropped))
                {
                    blinkEyes = fromBlink;
                    if (dropped > 0) notes.Add("눈 무리 밖 드로어블 " + dropped + "개 제외");
                }
                // 눈동자는 눈 안에 있다 — 깜빡임 쪽이 비었거나 엉뚱한 자리면 눈동자 자리를 눈으로 삼는다.
                Rect? eyeBall = Live2DFaceAnchor.TryRobustUnion(ProbeMoved(model, drawables, EyeBallIds(roleMap), eps), out var fromEyeBall, out _)
                    ? fromEyeBall : (Rect?)null;
                var eyes = Live2DFaceAnchor.ResolveEyes(blinkEyes, eyeBall, out bool usedEyeBall);
                if (!eyes.HasValue)
                { diag.Add("민감 부위 자동 영역: 눈이 움직이는 드로어블을 찾지 못해 생략 — 매핑 창에서 수동 지정"); return; }
                if (usedEyeBall) notes.Add("눈동자 파라미터로 눈 위치를 잡음");
                // 입은 이상치를 빼지 않는다 — 영역 상수가 "입 벌리기가 움직이는 것 전부"의 합집합에 맞춰져 있다(Lucia는 얼굴 메시가 같이 움직인다).
                var mouthIds = Live2DFaceAnchor.MouthProbeIds(Live2DOwnedParameters.MouthOwnedParameterIds(m, info));
                Rect? mouth = Live2DFaceAnchor.TryUnion(ProbeMoved(model, drawables, mouthIds, eps), out var mr) ? mr : (Rect?)null;

                // 모델 바운즈는 "표시 중인" 드로어블만(스펙 §3-1) — 히트 판정(CharacterHitService.HitTriangles)과 같은
                // 가시성 신호를 쓴다: SDK는 가시성 변화 시 CubismRenderer.MeshRenderer.enabled만 토글한다.
                // 숨겨 둔 대체 의상·하반신 메시가 섞이면 반신 모델에서도 아래 영역이 켜진다.
                Rect? all = null;
                foreach (var d in drawables)
                {
                    var r = d != null ? d.GetComponent<CubismRenderer>() : null;
                    if (r == null || r.MeshRenderer == null || !r.MeshRenderer.enabled) continue;
                    var b = BoundsOf(d);
                    if (b.HasValue) all = all.HasValue ? Union(all.Value, b.Value) : b;
                }
                if (!all.HasValue) { diag.Add("민감 부위 자동 영역: 표시 중인 드로어블 정점이 없어 생략"); return; }

                c.SensitiveRegions = Live2DSensitiveRegions.Estimate(eyes.Value, mouth, all.Value);
                if (!c.SensitiveRegions.MouthUsed) notes.Add(mouth.HasValue ? "입 위치가 눈과 맞지 않아 눈 높이 폴백" : "입 미탐지 → 눈 높이 폴백");
                diag.Add("민감 부위 자동 영역: " + c.SensitiveRegions.Describe() + (notes.Count > 0 ? " (" + string.Join(", ", notes) + ")" : ""));
            }
            catch (Exception e)
            {
                c.SensitiveRegions = null;
                diag.Add("민감 부위 자동 영역: 추정 실패(" + e.GetType().Name + ") — 매핑 창에서 수동 지정");
            }
        }

        /// <summary>역할 맵이 찾은 눈동자(시선) 파라미터 ID — 표준 ID가 아니어도 cdi3 이름으로 찾은 것까지. 없으면 빈 목록.</summary>
        static List<string> EyeBallIds(Live2DRoleMap roleMap)
        {
            var ids = new List<string>();
            if (roleMap == null) return ids;
            if (roleMap.Roles.TryGetValue(Live2DRole.EyeBallX, out var x)) ids.Add(x.Id);
            if (roleMap.Roles.TryGetValue(Live2DRole.EyeBallY, out var y)) ids.Add(y.Id);
            return ids;
        }

        /// <summary>ids 파라미터를 전부 최소 → 최대로 흔들었을 때 바운즈가 eps 이상 움직인 드로어블마다 "두 자세의 바운즈 합집합"을 모은다.
        /// 값은 복원한다. 해당 파라미터가 모델에 없으면 빈 목록(갱신도 하지 않는다).</summary>
        static List<Rect> ProbeMoved(CubismModel model, CubismDrawable[] drawables, IEnumerable<string> ids, float eps)
        {
            var moved = new List<Rect>();
            var wanted = new HashSet<string>(ids ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
            var ps = model.Parameters.Where(p => p != null && wanted.Contains(p.Id)).ToList();
            if (ps.Count == 0) return moved;
            var saved = ps.Select(p => p.Value).ToArray();
            try
            {
                foreach (var p in ps) p.Value = p.MinimumValue;
                model.ForceUpdateNow();
                var a = drawables.Select(BoundsOf).ToArray();
                foreach (var p in ps) p.Value = p.MaximumValue;
                model.ForceUpdateNow();
                var b = drawables.Select(BoundsOf).ToArray();
                for (int i = 0; i < drawables.Length; i++)
                {
                    if (!a[i].HasValue || !b[i].HasValue) continue;
                    var ra = a[i].Value; var rb = b[i].Value;
                    float shift = Mathf.Max((ra.center - rb.center).magnitude, Mathf.Abs(ra.height - rb.height), Mathf.Abs(ra.width - rb.width));
                    if (shift < eps) continue;
                    moved.Add(Union(ra, rb));
                }
                return moved;
            }
            finally
            {
                for (int i = 0; i < ps.Count; i++) ps[i].Value = saved[i];
                model.ForceUpdateNow();
            }
        }

        /// <summary>드로어블 정점(모델 로컬)의 AABB. 정점이 없으면 null.</summary>
        static Rect? BoundsOf(CubismDrawable d)
        {
            var v = d != null ? d.VertexPositions : null;   // 로드 1회 — 할당 getter여도 된다
            if (v == null || v.Length == 0) return null;
            float xMin = float.MaxValue, xMax = float.MinValue, yMin = float.MaxValue, yMax = float.MinValue;
            foreach (var p in v) { if (p.x < xMin) xMin = p.x; if (p.x > xMax) xMax = p.x; if (p.y < yMin) yMin = p.y; if (p.y > yMax) yMax = p.y; }
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        /// <summary>두 사각형을 덮는 최소 사각형.</summary>
        static Rect Union(Rect a, Rect b)
            => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
    }
}
