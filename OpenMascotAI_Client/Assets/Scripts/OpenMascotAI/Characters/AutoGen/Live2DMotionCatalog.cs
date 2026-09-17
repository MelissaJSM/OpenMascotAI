// ──────────────────────────────────────────────────────────────────────────────
// Characters/AutoGen/Live2DMotionCatalog.cs
// Live2D 자동 생성 세트의 레시피 카탈로그: 표정 4종(happy/sad/angry/loading)과 모션 클립(대기 11·터치 6·반응 4·민감 단계 6·머리 전용 2)을
// 역할 맵(Live2DRoleMap)으로 실제 파라미터 커브로 풀어 Live2DAutoSetResult(파일명+JSON)로 만든다. 순수·결정적, 디스크는 만지지 않는다.
// 매핑 창 "만들기"(CharacterMappingController.AutoGenerate)와 로드 시 보충(CharacterLoader.Sensitive)이 Build를 부르고 결과를 Live2DAutoSet에 넘긴다.
// EN: Recipe catalog for the Live2D auto-generated set — expressions and idle/touch/react/sensitive-stage/head-only motion clips
//     defined as range-ratio keyframes per role, resolved against a Live2DRoleMap into motion3/exp3 JSON. Pure and deterministic;
//     the mapping window's "generate" and CharacterLoader's top-up call Build and hand the result to Live2DAutoSet.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OpenMascotAI.Characters.AutoGen
{
    /// <summary>생성 결과 — 파일명(확장자 포함)과 JSON 본문. 경로 결합·기록은 호출자 몫(순수 유지).</summary>
    public sealed class Live2DAutoSetResult
    {
        /// <summary>표정(감정 슬롯, oma_&lt;slot&gt;.exp3.json, 본문) — 빈 슬롯으로 요청된 것만 들어간다.</summary>
        public readonly List<(string slot, string fileName, string json)> Expressions = new List<(string, string, string)>();
        /// <summary>대기 모션(루프) — 중립 5종 + 감정별 6종(파일명 "idle_"+mood 규약).</summary>
        public readonly List<(string fileName, string json)> Idle = new List<(string, string)>();
        /// <summary>전신 터치 모션(단발) 6종 — Apply가 부위 배정표로 머리/몸 그룹에도 나눠 연결한다.</summary>
        public readonly List<(string fileName, string json)> Touch = new List<(string, string)>();
        /// <summary>감정 전환 반응(2026-08-29 추가) — 비루프 단발, 파일명에 "react_"+mood를 담아 재생 쪽에서 골라낸다.</summary>
        public readonly List<(string fileName, string json)> React = new List<(string, string)>();
        /// <summary>민감 부위 단계 반응(스펙 2026-09-09 §4-1) — Chest/LowerBody 파츠 그룹 motions에만 연결되고 전신 터치 풀에는 들어가지 않는다.
        /// 파일명 "_sN_" 토큰으로 단계를 고른다(Live2DAutoSet.PickStagedFile).</summary>
        public readonly List<(string fileName, string json)> SensitiveChest = new List<(string, string)>();
        /// <summary>아래(LowerBody) 그룹의 단계 반응 s0/s1/s2 — SensitiveChest와 같은 규약.</summary>
        public readonly List<(string fileName, string json)> SensitiveLower = new List<(string, string)>();
        /// <summary>머리 전용 터치(스펙 2026-09-09 자동 파츠 그룹 §5-2) — Head 그룹에만 연결, 전신 목록엔 넣지 않는다.</summary>
        public readonly List<(string fileName, string json)> HeadTouch = new List<(string, string)>();
        /// <summary>건너뜀·요약 — 진단 카드에 그대로 붙인다.</summary>
        public readonly List<string> Notes = new List<string>();
        /// <summary>생성물이 하나도 없는가 — Notes만 있어도 true(호출자는 WriteAll 반환값으로 "없음"과 "기록 실패"를 구분한다).</summary>
        public bool IsEmpty => Expressions.Count == 0 && Idle.Count == 0 && Touch.Count == 0 && React.Count == 0
                               && SensitiveChest.Count == 0 && SensitiveLower.Count == 0 && HeadTouch.Count == 0;
    }

    /// <summary>
    /// 기본기 세트 카탈로그(스펙 §5). 역할이 해석된 파라미터만 쓰고, 커브가 하나도 안 남는 클립은
    /// 생성하지 않는다. 난수·시각을 쓰지 않아 같은 입력이면 같은 출력(결정적).
    /// 키 값은 전부 범위 비율 f(−1..+1, Live2DCurveWriter.Level 규약)이고, 루프 클립은 시작=끝이다.
    /// 커브는 단조 보간(Live2DCurveWriter.ToSegments)이라 키가 곧 극값이다 — 키 사이 오버슈트가 없으므로
    /// 극값 키를 자유롭게 찍어도 된다(영점 교차 키 규약 불필요). 부위별 극값 시각은 어긋내고 반동은 0.25초 이상.
    /// 시선 블렌드는 2026-08-20부터 Additive라 머리 X/Y·몸 X/Y/Z·눈동자 채널도 시선 위에 보이지만, 매니페스트가
    /// 시선을 Override로 되돌리거나 다른 소유자가 생길 때를 대비해 대기·터치 클립 모두 생존 채널(머리 Z·눈썹·입꼬리·볼·눈웃음)에
    /// |f| ≥ 0.3의 가시 진폭을 싣는 규약(스펙 §4, 2026-08-29 "살짝 까딱거리고 끝" 신고로 0.15 → 0.3 상향)은 유지한다.
    /// </summary>
    public static class Live2DMotionCatalog
    {
        /// <summary>자동 생성물 파일명 접두사 — 이 접두사가 곧 "생성기 소유" 판정(Live2DAutoSet.IsOwnFile)이자 덮어쓰기 허용 범위다.</summary>
        public const string FilePrefix = "oma_";

        // 눈썹 부호 규약(Cubism 표준): Form −1 = 각진 화남 / +1 = 둥근 곤란·온화, Angle −1 = 화남 / +1 = 곤란.
        // 근거: 이 리포 Hiyori 원작자 exp3(happy Form +0.67, angry Form −1) + 공식 Mao 샘플(angry Angle −1·Form −1, 곤란 Form +1).
        static readonly (string slot, string fileName, (Live2DRole role, float f)[] parts)[] ExpressionRecipes =
        {
            (EmotionSlots.Happy, "oma_happy.exp3.json", new[]
            { (Live2DRole.EyeSmileL, 1f), (Live2DRole.EyeSmileR, 1f), (Live2DRole.MouthForm, 1f), (Live2DRole.Cheek, 1f),
              (Live2DRole.BrowLForm, 0.5f), (Live2DRole.BrowRForm, 0.5f), (Live2DRole.BrowLY, 0.2f), (Live2DRole.BrowRY, 0.2f) }),
            // Sad의 눈썹 높이 −0.25는 보조 단서다 — 각도/모양 파라미터가 없는 모델(눈썹 높이만 있는 간이 모델)에서도
            // Sad가 성립하게 한다. −0.7처럼 세게 내리면 화난 얼굴이 된다(2026-08-20 품질 점검).
            (EmotionSlots.Sad, "oma_sad.exp3.json", new[]
            { (Live2DRole.BrowLAngle, 0.7f), (Live2DRole.BrowRAngle, 0.7f), (Live2DRole.BrowLForm, 0.6f),
              (Live2DRole.BrowRForm, 0.6f), (Live2DRole.BrowLY, -0.25f), (Live2DRole.BrowRY, -0.25f), (Live2DRole.MouthForm, -1f) }),
            (EmotionSlots.Angry, "oma_angry.exp3.json", new[]
            { (Live2DRole.BrowLAngle, -0.8f), (Live2DRole.BrowRAngle, -0.8f), (Live2DRole.BrowLForm, -0.7f),
              (Live2DRole.BrowRForm, -0.7f), (Live2DRole.BrowLY, -0.4f), (Live2DRole.BrowRY, -0.4f), (Live2DRole.MouthForm, -0.7f) }),
            (EmotionSlots.Loading, "oma_loading.exp3.json", new[]
            { (Live2DRole.BrowLY, 0.5f), (Live2DRole.BrowRY, -0.2f), (Live2DRole.BrowLAngle, 0.3f), (Live2DRole.MouthForm, -0.3f) }),
        };

        /// <summary>
        /// 카탈로그 전체를 역할 맵에 맞춰 생성한다. 표정은 emptyEmotionSlots에 든 슬롯만, 모션은 need* 플래그가 켜진 종류만 만든다
        /// (로드 시 보충은 needIdle/needReact를 끄고 부위 몫만 켠다). 역할이 없어 커브가 하나도 안 남는 클립·파라미터가 없는 표정은
        /// 만들지 않고 Notes에 이유를 남긴다. 디스크는 만지지 않는다 — 기록은 Live2DAutoSet.WriteAll.
        /// </summary>
        public static Live2DAutoSetResult Build(Live2DRoleMap map, IReadOnlyCollection<string> emptyEmotionSlots,
            bool needIdle, bool needTouch, bool needReact = true, bool needSensitive = true, bool needHeadTouch = true)
        {
            var r = new Live2DAutoSetResult();

            foreach (var (slot, fileName, parts) in ExpressionRecipes)
            {
                if (!emptyEmotionSlots.Contains(slot)) continue;
                var ps = new List<(string, float)>();
                var why = new List<string>();   // 건너뛸 때 "어떤 역할이 왜 빠졌나"를 진단에 남긴다 — 없으면 사용자가 원인을 알 길이 없다
                foreach (var (role, f) in parts)
                {
                    if (!map.Roles.TryGetValue(role, out var p)) { why.Add(RoleLabel(role) + " 없음"); continue; }
                    if (map.ExpressionForbidden.Contains(role)) { why.Add(RoleLabel(role) + " 시선 소유"); continue; }
                    float add = Live2DCurveWriter.Level(p, f) - p.Default;   // Add 블렌드용 델타
                    if (Mathf.Abs(add) > 1e-4f) ps.Add((p.Id, add));
                    else why.Add(RoleLabel(role) + "(" + p.Id + ") " + (f < 0f ? "기본값이 최솟값이라 내릴 여지 없음" : "기본값이 최댓값이라 올릴 여지 없음"));
                }
                if (ps.Count == 0) { r.Notes.Add(slot + " 표정: 쓸 파라미터 없음 → 건너뜀 (" + string.Join(", ", why) + ")"); continue; }
                r.Expressions.Add((slot, fileName, Live2DCurveWriter.ExpressionJson(ps)));
            }

            if (needIdle)
            {
                AddClip(r.Idle, r.Notes, "oma_idle_breath.motion3.json", 5.0f, true, 1.0f, BreathCurves(map), map);
                AddClip(r.Idle, r.Notes, "oma_idle_sway.motion3.json", 7.5f, true, 1.0f, SwayCurves(map), map);
                if (map.Has(Live2DRole.HeadX) || map.Has(Live2DRole.HeadY) || map.Has(Live2DRole.HeadZ))
                    AddClip(r.Idle, r.Notes, "oma_idle_look.motion3.json", 5.5f, true, 1.0f, LookCurves(map), map);
                else r.Notes.Add("oma_idle_look.motion3.json: 머리 역할 없음 → 건너뜀");
                AddClip(r.Idle, r.Notes, "oma_idle_nod.motion3.json", 5.5f, true, 1.0f, IdleNodCurves(map), map);
                AddClip(r.Idle, r.Notes, "oma_idle_tilt.motion3.json", 6.5f, true, 1.0f, IdleTiltCurves(map), map);
                // 2026-08-29(2차): 감정별 대기 6종 — 파일명 "idle_"+mood 규약(Live2DAutoSet.FilterIdleByMood가 이 규약으로 고른다).
                AddClip(r.Idle, r.Notes, "oma_idle_happy_sway.motion3.json", 5.5f, true, 1.0f, IdleHappySwayCurves(map), map);
                AddClip(r.Idle, r.Notes, "oma_idle_happy_hum.motion3.json", 5.0f, true, 1.0f, IdleHappyHumCurves(map), map);
                AddClip(r.Idle, r.Notes, "oma_idle_sad_droop.motion3.json", 6.5f, true, 1.0f, IdleSadDroopCurves(map), map);
                AddClip(r.Idle, r.Notes, "oma_idle_sad_sigh.motion3.json", 6.0f, true, 1.0f, IdleSadSighCurves(map), map);
                AddClip(r.Idle, r.Notes, "oma_idle_angry_glance.motion3.json", 5.0f, true, 1.0f, IdleAngryGlanceCurves(map), map);
                AddClip(r.Idle, r.Notes, "oma_idle_angry_tap.motion3.json", 4.5f, true, 1.0f, IdleAngryTapCurves(map), map);
            }
            if (needTouch)
            {
                AddClip(r.Touch, r.Notes, "oma_touch_startle.motion3.json", 1.6f, false, 0.3f, StartleCurves(map));
                AddClip(r.Touch, r.Notes, "oma_touch_happy.motion3.json", 1.8f, false, 0.3f, TouchHappyCurves(map));
                AddClip(r.Touch, r.Notes, "oma_touch_shy.motion3.json", 2.0f, false, 0.3f, TouchShyCurves(map));
                AddClip(r.Touch, r.Notes, "oma_touch_dislike.motion3.json", 1.8f, false, 0.3f, TouchDislikeCurves(map));
                AddClip(r.Touch, r.Notes, "oma_touch_tickle.motion3.json", 2.2f, false, 0.3f, TouchTickleCurves(map));
                AddClip(r.Touch, r.Notes, "oma_touch_tilt.motion3.json", 1.6f, false, 0.3f, TouchTiltCurves(map));
            }
            if (needReact)
            {
                AddClip(r.React, r.Notes, "oma_react_happy.motion3.json", 2.0f, false, 0.3f, ReactHappyCurves(map));
                AddClip(r.React, r.Notes, "oma_react_sad.motion3.json", 2.2f, false, 0.3f, ReactSadCurves(map));
                AddClip(r.React, r.Notes, "oma_react_angry.motion3.json", 2.0f, false, 0.3f, ReactAngryCurves(map));
                AddClip(r.React, r.Notes, "oma_react_loading.motion3.json", 1.8f, false, 0.3f, ReactLoadingCurves(map));
            }
            if (needSensitive)
            {
                // 민감 부위 단계 클립(스펙 2026-09-09 §4-1) — 3D touch/chest·touch/lower s0/s1/s2와 같은 어휘. 얼굴(홍조·눈썹·입)을 클립에 내장한다.
                AddClip(r.SensitiveChest, r.Notes, "oma_touch_chest_s0_flinch.motion3.json", 1.6f, false, 0.3f, ChestFlinchCurves(map));
                AddClip(r.SensitiveChest, r.Notes, "oma_touch_chest_s1_shrink_shake.motion3.json", 2.0f, false, 0.3f, ChestShrinkShakeCurves(map));
                AddClip(r.SensitiveChest, r.Notes, "oma_touch_chest_s2_swat_angry.motion3.json", 1.8f, false, 0.3f, ChestSwatAngryCurves(map));
                AddClip(r.SensitiveLower, r.Notes, "oma_touch_lower_s0_guard.motion3.json", 1.6f, false, 0.3f, LowerGuardCurves(map));
                AddClip(r.SensitiveLower, r.Notes, "oma_touch_lower_s1_crouch_shy.motion3.json", 2.0f, false, 0.3f, LowerCrouchShyCurves(map));
                AddClip(r.SensitiveLower, r.Notes, "oma_touch_lower_s2_stomp_angry.motion3.json", 2.0f, false, 0.3f, LowerStompAngryCurves(map));
            }
            if (needHeadTouch)
            {
                // 머리 전용 터치(스펙 2026-09-09 자동 파츠 그룹 §5-2) — 전신 목록엔 넣지 않고 Head 그룹에만 연결한다.
                AddClip(r.HeadTouch, r.Notes, "oma_touch_head_pat.motion3.json", 2.4f, false, 0.3f, HeadPatCurves(map));
                AddClip(r.HeadTouch, r.Notes, "oma_touch_head_shake.motion3.json", 1.6f, false, 0.3f, HeadShakeCurves(map));
            }
            return r;
        }

        /// <summary>진단용 역할 이름 — 사용자가 cdi3/모델에서 무엇을 찾아야 하는지 바로 알 수 있는 한국어 표기.</summary>
        internal static string RoleLabel(Live2DRole r)
        {
            switch (r)
            {
                case Live2DRole.BodyX: return "몸 회전 X"; case Live2DRole.BodyY: return "몸 회전 Y"; case Live2DRole.BodyZ: return "몸 회전 Z";
                case Live2DRole.HeadX: return "머리 각도 X"; case Live2DRole.HeadY: return "머리 각도 Y"; case Live2DRole.HeadZ: return "머리 각도 Z";
                case Live2DRole.EyeBallX: return "눈동자 X"; case Live2DRole.EyeBallY: return "눈동자 Y";
                case Live2DRole.EyeSmileL: return "왼눈 웃음"; case Live2DRole.EyeSmileR: return "오른눈 웃음";
                case Live2DRole.BrowLY: return "왼눈썹 높이"; case Live2DRole.BrowRY: return "오른눈썹 높이";
                case Live2DRole.BrowLForm: return "왼눈썹 모양"; case Live2DRole.BrowRForm: return "오른눈썹 모양";
                case Live2DRole.BrowLAngle: return "왼눈썹 각도"; case Live2DRole.BrowRAngle: return "오른눈썹 각도";
                case Live2DRole.MouthForm: return "입꼬리"; case Live2DRole.Cheek: return "볼 홍조"; case Live2DRole.Breath: return "호흡";
                default: return r.ToString();
            }
        }

        /// <summary>커브 목록을 motion3 JSON으로 직렬화해 into에 넣는다. 커브가 없으면 건너뛰고, survivalMap이 주어지면(대기 클립)
        /// 시선 비소유 채널이 하나도 없을 때도 건너뛴다 — 두 경우 모두 notes에 이유를 남긴다.</summary>
        static void AddClip(List<(string, string)> into, List<string> notes, string fileName,
            float duration, bool loop, float fade, List<(string id, float[] seg)> curves,
            Live2DRoleMap survivalMap = null)
        {
            if (curves.Count == 0) { notes.Add(fileName + ": 쓸 파라미터 없음 → 건너뜀"); return; }
            if (survivalMap != null && !HasSurvivalChannel(survivalMap, curves))
            { notes.Add(fileName + ": 커브가 전부 시선 소유 → 건너뜀(시선이 켜지면 멈춘 것처럼 보인다)"); return; }
            into.Add((fileName, Live2DCurveWriter.MotionJson(duration, loop, fade, curves)));
        }

        /// <summary>
        /// 대기 클립은 시선 비소유 커브(생존 채널)를 하나 이상 가져야 한다 — 전부 시선 소유면 기본 상태
        /// (시선 켜짐)에서 정지해 보인다(스펙 §4). 터치 클립은 단발이라 이 제약을 걸지 않는다.
        /// </summary>
        static bool HasSurvivalChannel(Live2DRoleMap map, List<(string id, float[] seg)> curves)
        {
            var lookIds = new HashSet<string>(
                map.ExpressionForbidden.Where(map.Roles.ContainsKey).Select(rr => map.Roles[rr].Id),
                System.StringComparer.Ordinal);
            return curves.Any(c => !lookIds.Contains(c.id));
        }

        /// <summary>역할이 있으면 키(t, f)를 실제 값 커브로 바꿔 담는다. 없으면 조용히 생략.</summary>
        static void Add(List<(string id, float[] seg)> curves, Live2DRoleMap map, Live2DRole role,
            params (float t, float f)[] keys)
        {
            if (!map.Roles.TryGetValue(role, out var p)) return;
            var pts = keys.Select(k => new Vector2(k.t, Live2DCurveWriter.Level(p, k.f))).ToList();
            curves.Add((p.Id, Live2DCurveWriter.ToSegments(pts, p.Min, p.Max)));
        }

        // ── 클립 정의 ──────────────────────────────────────────────────────

        /// <summary>
        /// 호흡 대기 — 주의: ParamBreath는 대부분의 모델에서 CubismHarmonicMotionController(Override,
        /// ExecutionOrder 600)가 소유해 모션 값을 덮어쓴다(스펙 §4 정정, 2026-08-20 리뷰). 호출부가
        /// 하모닉 ID를 금지 목록에 넣으므로 기본 모델에서는 Breath 역할이 아예 해석되지 않고,
        /// 이 클립은 몸 X·머리 Z의 가시 진폭(|f| ≥ 0.3)만으로 성립해야 한다. Breath 커브는
        /// manifest가 다른 하모닉 파라미터를 지정한 모델(ParamBreath 자유)을 위해 남겨 둔다.
        /// 생존 채널: HeadZ(2026-08-29 강화: 0.4 = ±30° 모델에서 12°). BodyY·눈썹 Y는 시선이 켜지면
        /// 덮이는 보조 채널(2026-08-29 신규 추가)이라 생존 판정에는 넣지 않는다.
        /// </summary>
        static List<(string id, float[] seg)> BreathCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.Breath, (0f, 0f), (1.2f, 1f), (2.5f, 0.1f), (3.7f, 0.95f), (5f, 0f));
            Add(c, m, Live2DRole.BodyX, (0f, 0f), (1.5f, 0.55f), (2.6f, 0f), (3.8f, -0.5f), (5f, 0f));
            Add(c, m, Live2DRole.BodyY, (0f, 0f), (1.3f, 0.3f), (2.7f, 0f), (3.9f, -0.28f), (5f, 0f));
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (1f, 0.4f), (2.2f, -0.24f), (3.3f, 0.32f), (4.2f, -0.24f), (5f, 0f));
            Add(c, m, Live2DRole.BrowLY, (0f, 0f), (1.5f, 0.1f), (3f, 0f), (4.2f, -0.08f), (5f, 0f));
            Add(c, m, Live2DRole.BrowRY, (0f, 0f), (1.5f, 0.1f), (3f, 0f), (4.2f, -0.08f), (5f, 0f));
            return c;
        }

        /// <summary>좌우 스웨이 — 몸이 주역, 머리 X는 반대(카운터), 머리 Z는 다른 주기. 눈동자도 살짝 따라간다(2026-08-29 신규).
        /// 왕복 횟수를 늘리고(1.5회 → 2.5회) 길이도 6s → 7.5s로 늘렸다. 생존 채널: HeadZ(2026-08-29 강화: 0.5).</summary>
        static List<(string id, float[] seg)> SwayCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyX, (0f, 0f), (1f, 0.7f), (2.4f, 0f), (3.6f, -0.65f), (5f, 0f), (6.2f, 0.4f), (7.5f, 0f));
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (1.2f, 0.45f), (2.7f, 0f), (4f, -0.4f), (5.4f, 0f), (6.6f, 0.25f), (7.5f, 0f));
            Add(c, m, Live2DRole.HeadX, (0f, 0f), (1.3f, -0.35f), (2.9f, 0f), (4.1f, 0.32f), (5.5f, 0f), (6.7f, -0.2f), (7.5f, 0f));
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (0.8f, 0.5f), (2f, 0f), (3.2f, -0.45f), (4.4f, 0.1f), (5.6f, 0.4f), (6.8f, -0.15f), (7.5f, 0f));
            Add(c, m, Live2DRole.EyeBallX, (0f, 0f), (1.1f, 0.2f), (2.5f, 0f), (3.8f, -0.18f), (5.2f, 0f), (6.4f, 0.12f), (7.5f, 0f));
            return c;
        }

        /// <summary>둘러보기 — 눈이 먼저, 머리가 따라간다. 좌우 진폭을 어긋내 기계적 대칭을 피한다. 둘러보다 살짝 미소가
        /// 스쳤다 간다(입꼬리, 2026-08-29 신규). 생존 채널: HeadZ(2026-08-29 강화: 0.35).</summary>
        static List<(string id, float[] seg)> LookCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.EyeBallX, (0f, 0f), (0.7f, 0.8f), (1.9f, 0.72f), (2.6f, 0f), (3.4f, -0.65f), (4.4f, -0.58f), (5.5f, 0f));
            Add(c, m, Live2DRole.HeadX, (0f, 0f), (1f, 0.7f), (2f, 0.65f), (2.8f, 0f), (3.7f, -0.62f), (4.6f, -0.55f), (5.5f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (1.2f, -0.25f), (2.6f, 0f), (3.9f, 0.2f), (5.5f, 0f));
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (1.4f, 0.35f), (2.8f, 0f), (4.1f, -0.3f), (5.5f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (2.2f, 0.3f), (3.2f, 0.25f), (4.2f, 0f), (5.5f, 0f));
            return c;
        }

        /// <summary>
        /// 움찔 — 0.28초 반동(스프링 안전 하한 0.25초 위) 후 작은 되돌림을 지나 진정. 몸 X/Z·머리 Y는 시선이 켜지면
        /// 덮이므로 얼굴 생존 채널을 싣는다: 눈썹 치켜뜸(+1 → 서서히 복귀)과 입꼬리 살짝 처짐 — 머리 Z만 남아도 "!"로 읽힌다.
        /// 2026-08-29: 몸·머리·입꼬리 진폭을 전반적으로 상향(눈썹은 이미 최대라 유지).
        /// </summary>
        static List<(string id, float[] seg)> StartleCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyX, (0f, 0f), (0.28f, -0.8f), (0.7f, -0.55f), (1.1f, 0.12f), (1.6f, 0f));
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.28f, 0.5f), (0.75f, 0.32f), (1.15f, -0.08f), (1.6f, 0f));
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (0.26f, -0.7f), (0.7f, -0.45f), (1.1f, 0.1f), (1.6f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.28f, 0.6f), (0.7f, 0.38f), (1.15f, -0.08f), (1.6f, 0f));
            Add(c, m, Live2DRole.BrowLY, (0f, 0f), (0.22f, 1f), (0.8f, 0.7f), (1.6f, 0f));
            Add(c, m, Live2DRole.BrowRY, (0f, 0f), (0.22f, 1f), (0.8f, 0.7f), (1.6f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.25f, -0.6f), (0.9f, -0.35f), (1.6f, 0f));
            return c;
        }

        /// <summary>기쁨 터치 — 끄덕 2박(사이 영점 교차 키) + 웃음이 잠깐 왔다 간다. 2026-08-29: 끄덕 진폭·머리 Z·볼·입꼬리
        /// 상향 + 몸 Z 신규 추가.</summary>
        static List<(string id, float[] seg)> TouchHappyCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.25f, -0.7f), (0.45f, 0f), (0.62f, 0.15f), (0.8f, 0f), (1f, -0.55f), (1.2f, 0f), (1.5f, 0.08f), (1.8f, 0f));
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (0.5f, 0.3f), (1.1f, 0.25f), (1.8f, 0f));
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.45f, 0.25f), (1.15f, 0.2f), (1.8f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.35f, 1f), (1.3f, 0.95f), (1.8f, 0f));
            Add(c, m, Live2DRole.EyeSmileL, (0f, 0f), (0.35f, 1f), (1.3f, 1f), (1.8f, 0f));
            Add(c, m, Live2DRole.EyeSmileR, (0f, 0f), (0.35f, 1f), (1.3f, 1f), (1.8f, 0f));
            Add(c, m, Live2DRole.Cheek, (0f, 0f), (0.4f, 1f), (1.3f, 1f), (1.8f, 0f));
            return c;
        }

        /// <summary>대기 끄덕 — 작은 끄덕 2박(HeadY 주역 ±0.5) + 머리 Z 흔들림(생존 채널) + 입꼬리 잔결(2026-08-29 신규 클립).</summary>
        static List<(string id, float[] seg)> IdleNodCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (1.1f, -0.5f), (2f, 0f), (2.8f, -0.35f), (3.6f, 0f), (4.6f, 0.08f), (5.5f, 0f));
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (1.6f, 0.32f), (3.1f, -0.28f), (4.5f, 0.15f), (5.5f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (1.3f, 0.15f), (2.9f, 0.1f), (4.2f, -0.05f), (5.5f, 0f));
            return c;
        }

        /// <summary>대기 갸웃 — 머리를 갸웃하고(HeadZ ±0.6) 눈동자가 따라가며(EyeBallX ±0.4) 몸이 살짝 따라 튼다(2026-08-29 신규 클립).</summary>
        static List<(string id, float[] seg)> IdleTiltCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (1.4f, 0.6f), (3f, 0f), (4.4f, -0.55f), (6.5f, 0f));
            Add(c, m, Live2DRole.EyeBallX, (0f, 0f), (1.6f, 0.4f), (3.2f, 0f), (4.6f, -0.35f), (6.5f, 0f));
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (1.8f, 0.2f), (3.4f, 0f), (4.8f, -0.18f), (6.5f, 0f));
            return c;
        }

        /// <summary>감정 전환 반응 — 기쁨. 들썩 2박(BodyY/HeadY) 후 활짝 웃고(EyeSmile/MouthForm/Cheek 1.0) 원래대로 복귀한다
        /// (2026-08-29 신규 — 2D 감정 전환 반응 재생 배선용).</summary>
        static List<(string id, float[] seg)> ReactHappyCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyY, (0f, 0f), (0.3f, 0.4f), (0.6f, 0f), (0.9f, 0.3f), (1.2f, 0f), (2f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.3f, -0.45f), (0.6f, 0f), (0.9f, -0.35f), (1.2f, 0f), (2f, 0f));
            Add(c, m, Live2DRole.EyeSmileL, (0f, 0f), (0.4f, 1f), (1.4f, 1f), (2f, 0f));
            Add(c, m, Live2DRole.EyeSmileR, (0f, 0f), (0.4f, 1f), (1.4f, 1f), (2f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.4f, 1f), (1.4f, 0.9f), (2f, 0f));
            Add(c, m, Live2DRole.Cheek, (0f, 0f), (0.45f, 1f), (1.4f, 1f), (2f, 0f));
            return c;
        }

        /// <summary>감정 전환 반응 — 슬픔. 몸이 가라앉듯 처지고(BodyY −) 머리를 숙이며(HeadY −0.6) 입꼬리·눈썹이 시무룩해졌다가
        /// 원래대로 복귀한다(2026-08-29 신규 — 2D 감정 전환 반응 재생 배선용).</summary>
        static List<(string id, float[] seg)> ReactSadCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyY, (0f, 0f), (0.5f, -0.4f), (1.3f, -0.3f), (2.2f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.5f, -0.6f), (1.3f, -0.45f), (2.2f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.5f, -0.7f), (1.5f, -0.55f), (2.2f, 0f));
            Add(c, m, Live2DRole.BrowLY, (0f, 0f), (0.5f, -0.3f), (1.5f, -0.2f), (2.2f, 0f));
            Add(c, m, Live2DRole.BrowRY, (0f, 0f), (0.5f, -0.3f), (1.5f, -0.2f), (2.2f, 0f));
            return c;
        }

        // ── 감정별 대기 6종(2026-08-29 2차, 9종 → 21종 확충) ──────────────────
        // 파일명 규약 "oma_idle_<mood>_<이름>"은 Live2DAutoSet.FilterIdleByMood가 "idle_"+mood 부분 문자열로 고른다.

        /// <summary>대기(기쁨) — 들뜬 스웨이. 몸 X 큰 왕복 + 몸 Y 통통 + 눈웃음 잔결 + 입꼬리 유지(생존 채널).</summary>
        static List<(string id, float[] seg)> IdleHappySwayCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyX, (0f, 0f), (1.1f, 0.75f), (2.6f, 0f), (4f, -0.7f), (5.5f, 0f));
            Add(c, m, Live2DRole.BodyY, (0f, 0f), (0.7f, 0.35f), (1.4f, 0f), (2.1f, 0.32f), (2.8f, 0f), (3.5f, 0.3f), (4.2f, 0f), (4.9f, 0.28f), (5.5f, 0f));
            Add(c, m, Live2DRole.EyeSmileL, (0f, 0f), (0.5f, 0.4f), (2.5f, 0.35f), (4.5f, 0.1f), (5.5f, 0f));
            Add(c, m, Live2DRole.EyeSmileR, (0f, 0f), (0.5f, 0.4f), (2.5f, 0.35f), (4.5f, 0.1f), (5.5f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.4f, 0.45f), (2.7f, 0.42f), (5f, 0.1f), (5.5f, 0f));
            return c;
        }

        /// <summary>대기(기쁨) — 콧노래 끄덕. HeadY 2박 끄덕 + HeadZ 리듬(생존 채널) + 볼 홍조 은은.</summary>
        static List<(string id, float[] seg)> IdleHappyHumCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (1f, -0.4f), (1.8f, 0f), (2.6f, -0.35f), (3.4f, 0f), (5f, 0f));
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (0.8f, 0.35f), (1.6f, -0.3f), (2.4f, 0.32f), (3.2f, -0.28f), (4f, 0.3f), (4.6f, 0f), (5f, 0f));
            Add(c, m, Live2DRole.Cheek, (0f, 0f), (1f, 0.25f), (3f, 0.2f), (4.5f, 0f), (5f, 0f));
            return c;
        }

        /// <summary>대기(슬픔) — 축 처짐. HeadY 숙임(−0.5 부근 느린 흔들림) + 몸 Y 가라앉음 + 눈썹 시무룩(생존 채널) 유지.
        /// 루프 시작=끝 규약대로 0에서 빠르게 유지값에 닿았다 끝에서 다시 0으로 돌아온다.</summary>
        static List<(string id, float[] seg)> IdleSadDroopCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.5f, -0.5f), (2f, -0.55f), (4f, -0.45f), (5.8f, -0.5f), (6.2f, -0.2f), (6.5f, 0f));
            Add(c, m, Live2DRole.BodyY, (0f, 0f), (0.6f, -0.4f), (3f, -0.42f), (5.8f, -0.38f), (6.2f, -0.15f), (6.5f, 0f));
            Add(c, m, Live2DRole.BrowLY, (0f, 0f), (0.5f, -0.35f), (3f, -0.34f), (5.8f, -0.33f), (6.2f, -0.1f), (6.5f, 0f));
            Add(c, m, Live2DRole.BrowRY, (0f, 0f), (0.5f, -0.35f), (3f, -0.34f), (5.8f, -0.33f), (6.2f, -0.1f), (6.5f, 0f));
            return c;
        }

        /// <summary>대기(슬픔) — 한숨풍. 몸 Y가 천천히 부풀었다 훅 꺼지고 HeadY가 살짝 떨어지며 입꼬리(생존 채널)가 처진다.</summary>
        static List<(string id, float[] seg)> IdleSadSighCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyY, (0f, 0f), (3f, 0.4f), (3.8f, -0.5f), (4.6f, -0.1f), (6f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (3.2f, -0.15f), (4f, -0.4f), (5f, -0.15f), (6f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (3.5f, -0.35f), (4.5f, -0.33f), (5.7f, -0.05f), (6f, 0f));
            return c;
        }

        /// <summary>대기(분노) — 홱홱 곁눈질. HeadX/EyeBallX가 0.25초 이상 반동을 두고 한쪽을 노려본 뒤 천천히 복귀,
        /// 눈썹(생존 채널)은 성난 채로 유지한다.</summary>
        static List<(string id, float[] seg)> IdleAngryGlanceCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.HeadX, (0f, 0f), (0.28f, 0.65f), (1.5f, 0.55f), (2.4f, 0f), (2.68f, -0.6f), (3.9f, -0.5f), (5f, 0f));
            Add(c, m, Live2DRole.EyeBallX, (0f, 0f), (0.26f, 0.8f), (1.5f, 0.65f), (2.4f, 0f), (2.66f, -0.8f), (3.9f, -0.65f), (5f, 0f));
            Add(c, m, Live2DRole.BrowLY, (0f, 0f), (0.4f, -0.35f), (2.3f, -0.33f), (4.6f, -0.33f), (5f, 0f));
            Add(c, m, Live2DRole.BrowRY, (0f, 0f), (0.4f, -0.35f), (2.3f, -0.33f), (4.6f, -0.33f), (5f, 0f));
            return c;
        }

        /// <summary>대기(분노) — 발구름풍 리듬. 몸 Y/Z가 짧은 박자로 반복하고 HeadZ(생존 채널)가 까딱거린다.</summary>
        static List<(string id, float[] seg)> IdleAngryTapCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyY, (0f, 0f), (0.35f, -0.45f), (0.7f, 0f), (1.35f, -0.45f), (1.7f, 0f), (2.35f, -0.45f), (2.7f, 0f), (3.35f, -0.45f), (3.7f, 0f), (4.5f, 0f));
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.3f, 0.3f), (0.7f, 0f), (1.3f, 0.3f), (1.7f, 0f), (2.3f, 0.3f), (2.7f, 0f), (3.3f, 0.3f), (3.7f, 0f), (4.5f, 0f));
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (0.4f, 0.35f), (0.9f, 0f), (1.4f, 0.35f), (1.9f, 0f), (2.4f, 0.35f), (2.9f, 0f), (3.4f, 0.35f), (3.9f, 0f), (4.5f, 0f));
            return c;
        }

        // ── 터치 4종(2026-08-29 2차) ────────────────────────────────────────

        /// <summary>터치 — 부끄럼. 볼 홍조 최대 + 고개를 옆·아래로 돌리며(HeadX/HeadY) 눈웃음이 반쯤 어린다.</summary>
        static List<(string id, float[] seg)> TouchShyCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.Cheek, (0f, 0f), (0.4f, 1f), (1.5f, 1f), (2f, 0f));
            Add(c, m, Live2DRole.HeadX, (0f, 0f), (0.35f, 0.5f), (1.4f, 0.45f), (2f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.4f, 0.3f), (1.4f, 0.25f), (2f, 0f));
            Add(c, m, Live2DRole.EyeSmileL, (0f, 0f), (0.45f, 0.5f), (1.4f, 0.5f), (2f, 0f));
            Add(c, m, Live2DRole.EyeSmileR, (0f, 0f), (0.45f, 0.5f), (1.4f, 0.5f), (2f, 0f));
            return c;
        }

        /// <summary>터치 — 싫어. 몸·머리가 0.27초 반동으로 홱 물러난 뒤 눈썹을 찡그리고(−) 입꼬리도 처진다(−).</summary>
        static List<(string id, float[] seg)> TouchDislikeCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.27f, -0.6f), (0.75f, -0.4f), (1.2f, 0.05f), (1.8f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.28f, -0.6f), (0.75f, -0.4f), (1.2f, 0.05f), (1.8f, 0f));
            Add(c, m, Live2DRole.BrowLForm, (0f, 0f), (0.3f, -0.6f), (1f, -0.4f), (1.8f, 0f));
            Add(c, m, Live2DRole.BrowRForm, (0f, 0f), (0.3f, -0.6f), (1f, -0.4f), (1.8f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.3f, -0.6f), (1f, -0.4f), (1.8f, 0f));
            return c;
        }

        /// <summary>터치 — 간지럼. 몸 Z가 좌우로 3박 비틀리며 눈웃음·입꼬리가 함께 밝아진다.</summary>
        static List<(string id, float[] seg)> TouchTickleCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.3f, 0.6f), (0.65f, -0.55f), (1f, 0.55f), (1.35f, -0.5f), (1.7f, 0.3f), (2.2f, 0f));
            Add(c, m, Live2DRole.EyeSmileL, (0f, 0f), (0.4f, 0.9f), (1.6f, 0.85f), (2.2f, 0f));
            Add(c, m, Live2DRole.EyeSmileR, (0f, 0f), (0.4f, 0.9f), (1.6f, 0.85f), (2.2f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.4f, 0.8f), (1.6f, 0.75f), (2.2f, 0f));
            return c;
        }

        /// <summary>터치 — 갸웃. 머리를 크게 한쪽으로 기울이고(HeadZ) 눈동자가 위로 향해(EyeBallY) "응?" 느낌을 낸다.</summary>
        static List<(string id, float[] seg)> TouchTiltCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (0.3f, 0.75f), (1.1f, 0.65f), (1.6f, 0f));
            Add(c, m, Live2DRole.EyeBallY, (0f, 0f), (0.3f, 0.6f), (1.1f, 0.5f), (1.6f, 0f));
            return c;
        }

        // ── 반응 2종(2026-08-29 2차) ────────────────────────────────────────

        /// <summary>감정 전환 반응 — 분노. 몸 X/HeadX가 0.26초 반동으로 홱 돌아섰다 복귀하고, 눈썹이 곤두서며(각도·모양)
        /// 입꼬리가 처진다(2026-08-29 2차 — 2D 감정 전환 반응 재생 배선용).</summary>
        static List<(string id, float[] seg)> ReactAngryCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyX, (0f, 0f), (0.28f, 0.75f), (0.8f, 0.55f), (1.4f, 0.1f), (2f, 0f));
            Add(c, m, Live2DRole.HeadX, (0f, 0f), (0.26f, 0.7f), (0.8f, 0.5f), (1.4f, 0.1f), (2f, 0f));
            Add(c, m, Live2DRole.BrowLAngle, (0f, 0f), (0.3f, -0.8f), (1.2f, -0.6f), (2f, 0f));
            Add(c, m, Live2DRole.BrowRAngle, (0f, 0f), (0.3f, -0.8f), (1.2f, -0.6f), (2f, 0f));
            Add(c, m, Live2DRole.BrowLForm, (0f, 0f), (0.3f, -0.7f), (1.2f, -0.5f), (2f, 0f));
            Add(c, m, Live2DRole.BrowRForm, (0f, 0f), (0.3f, -0.7f), (1.2f, -0.5f), (2f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.3f, -0.6f), (1.2f, -0.4f), (2f, 0f));
            return c;
        }

        /// <summary>감정 전환 반응 — 로딩(생각 진입). 머리를 갸웃하고(HeadZ) 눈동자가 위로(EyeBallY), 눈썹 한쪽만
        /// 들어 "음…" 하는 표정을 낸다(2026-08-29 2차 — 2D는 로딩 루프가 없어 이 단발 반응만 재생한다).</summary>
        static List<(string id, float[] seg)> ReactLoadingCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (0.4f, 0.55f), (1.2f, 0.5f), (1.8f, 0f));
            Add(c, m, Live2DRole.EyeBallY, (0f, 0f), (0.4f, 0.5f), (1.2f, 0.45f), (1.8f, 0f));
            Add(c, m, Live2DRole.BrowLY, (0f, 0f), (0.4f, 0.5f), (1.2f, 0.45f), (1.8f, 0f));
            Add(c, m, Live2DRole.BrowRY, (0f, 0f), (0.4f, -0.2f), (1.2f, -0.15f), (1.8f, 0f));
            return c;
        }

        // ── 민감 부위 단계 클립(스펙 2026-09-09 §4-1) ──────────────────────────

        /// <summary>도리도리 키: t0 다음 반주기부터 +amp/−amp를 번갈아 cycles회 왕복하고 마지막 반주기에 0으로 돌아온다.
        /// 반주기(period/2)는 0.11초 이상(단조 보간이라 키가 곧 극값 — 더 짧으면 페이드 0.3s에 묻힌다).</summary>
        static void AppendShake(List<(float t, float f)> keys, float t0, float amp, int cycles, float period)
        {
            float half = period * 0.5f, t = t0, sign = 1f;
            for (int i = 0; i < cycles * 2; i++) { t += half; keys.Add((t, sign * amp)); sign = -sign; }
            keys.Add((t + half, 0f));
        }

        /// <summary>lead 키 뒤에 도리도리를 붙이고 end에서 0으로 끝나는 키 배열 — t0은 lead의 마지막 키 시각, period는 왕복 1회 길이(반주기 0.11초 이상).
        /// 도리도리가 end를 넘으면 예외(클립 길이 안에서 끝나야 끝 키가 기본값으로 돌아온다).</summary>
        static (float t, float f)[] Shake(float t0, float amp, int cycles, float period, float end, params (float t, float f)[] lead)
        {
            var keys = new List<(float t, float f)>(lead);
            AppendShake(keys, t0, amp, cycles, period);
            if (keys[keys.Count - 1].t > end) throw new System.ArgumentException("도리도리가 클립 길이를 넘었다: " + keys[keys.Count - 1].t + " > " + end);
            if (keys[keys.Count - 1].t < end) keys.Add((end, 0f));
            return keys.ToArray();
        }

        /// <summary>가슴 s0 — 움찔 뒤로: 몸 Z 반동·머리 Y 튐·머리 X 살짝 돌림 + 홍조 빠르게 + 눈웃음 찡그림 + 눈썹 치켜뜸 + 입꼬리 살짝.</summary>
        static List<(string id, float[] seg)> ChestFlinchCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.28f, -0.6f), (0.7f, -0.4f), (1.1f, 0.08f), (1.6f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.25f, 0.5f), (0.6f, 0.3f), (1f, -0.05f), (1.6f, 0f));
            Add(c, m, Live2DRole.HeadX, (0f, 0f), (0.3f, -0.3f), (0.9f, -0.2f), (1.6f, 0f));
            Add(c, m, Live2DRole.Cheek, (0f, 0f), (0.25f, 1f), (1.1f, 1f), (1.6f, 0f));
            Add(c, m, Live2DRole.EyeSmileL, (0f, 0f), (0.3f, 0.6f), (1.1f, 0.55f), (1.6f, 0f));
            Add(c, m, Live2DRole.EyeSmileR, (0f, 0f), (0.3f, 0.6f), (1.1f, 0.55f), (1.6f, 0f));
            Add(c, m, Live2DRole.BrowLY, (0f, 0f), (0.22f, 0.8f), (0.9f, 0.5f), (1.6f, 0f));
            Add(c, m, Live2DRole.BrowRY, (0f, 0f), (0.22f, 0.8f), (0.9f, 0.5f), (1.6f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.3f, -0.4f), (1f, -0.3f), (1.6f, 0f));
            return c;
        }

        /// <summary>가슴 s1 — 움츠림 유지 + 고개 돌린 뒤 도리도리 3회(±0.7, 0.3s 주기) + 홍조 + 곤란 눈썹(+) + 입꼬리 처짐.</summary>
        static List<(string id, float[] seg)> ChestShrinkShakeCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.3f, -0.5f), (1.5f, -0.45f), (2f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.3f, -0.4f), (1.5f, -0.35f), (2f, 0f));
            Add(c, m, Live2DRole.HeadX, Shake(0.55f, 0.7f, 3, 0.3f, 2f, (0f, 0f), (0.3f, -0.6f), (0.55f, -0.6f)));
            Add(c, m, Live2DRole.Cheek, (0f, 0f), (0.25f, 1f), (1.6f, 1f), (2f, 0f));
            Add(c, m, Live2DRole.BrowLForm, (0f, 0f), (0.35f, 0.6f), (1.6f, 0.55f), (2f, 0f));
            Add(c, m, Live2DRole.BrowRForm, (0f, 0f), (0.35f, 0.6f), (1.6f, 0.55f), (2f, 0f));
            Add(c, m, Live2DRole.BrowLAngle, (0f, 0f), (0.35f, 0.5f), (1.6f, 0.45f), (2f, 0f));
            Add(c, m, Live2DRole.BrowRAngle, (0f, 0f), (0.35f, 0.5f), (1.6f, 0.45f), (2f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.35f, -0.5f), (1.6f, -0.45f), (2f, 0f));
            Add(c, m, Live2DRole.EyeSmileL, (0f, 0f), (0.35f, 0.4f), (1.6f, 0.4f), (2f, 0f));
            Add(c, m, Live2DRole.EyeSmileR, (0f, 0f), (0.35f, 0.4f), (1.6f, 0.4f), (2f, 0f));
            return c;
        }

        /// <summary>가슴 s2 — 밀치기: 몸 Z 앞으로 튐·몸 X 흔들림 + 빠른 도리도리 4회(±1.0, 0.22s 주기) + 화난 눈썹(−)·입꼬리 −0.9. 홍조 없음.</summary>
        static List<(string id, float[] seg)> ChestSwatAngryCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.2f, 0.7f), (0.5f, -0.2f), (0.9f, 0.1f), (1.8f, 0f));
            Add(c, m, Live2DRole.BodyX, (0f, 0f), (0.2f, 0.4f), (0.45f, -0.35f), (0.7f, 0.2f), (1.1f, 0f), (1.8f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.2f, -0.3f), (1f, -0.2f), (1.8f, 0f));
            Add(c, m, Live2DRole.HeadX, Shake(0.12f, 1f, 4, 0.22f, 1.8f, (0f, 0f), (0.12f, 0.3f)));
            Add(c, m, Live2DRole.BrowLForm, (0f, 0f), (0.2f, -1f), (1.3f, -0.9f), (1.8f, 0f));
            Add(c, m, Live2DRole.BrowRForm, (0f, 0f), (0.2f, -1f), (1.3f, -0.9f), (1.8f, 0f));
            Add(c, m, Live2DRole.BrowLAngle, (0f, 0f), (0.2f, -0.8f), (1.3f, -0.7f), (1.8f, 0f));
            Add(c, m, Live2DRole.BrowRAngle, (0f, 0f), (0.2f, -0.8f), (1.3f, -0.7f), (1.8f, 0f));
            Add(c, m, Live2DRole.BrowLY, (0f, 0f), (0.2f, -0.6f), (1.3f, -0.5f), (1.8f, 0f));
            Add(c, m, Live2DRole.BrowRY, (0f, 0f), (0.2f, -0.6f), (1.3f, -0.5f), (1.8f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.2f, -0.9f), (1.3f, -0.8f), (1.8f, 0f));
            return c;
        }

        /// <summary>아래 s0 — 웅크림 움찔: 몸 Y 내려앉음·몸 Z 뒤로·머리 숙임 + 홍조 + 눈썹 치켜뜸 + 눈웃음 + 입꼬리 살짝.</summary>
        static List<(string id, float[] seg)> LowerGuardCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyY, (0f, 0f), (0.28f, -0.4f), (0.8f, -0.3f), (1.2f, 0.05f), (1.6f, 0f));
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.28f, -0.4f), (0.8f, -0.25f), (1.6f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.25f, -0.5f), (0.8f, -0.35f), (1.6f, 0f));
            Add(c, m, Live2DRole.Cheek, (0f, 0f), (0.25f, 1f), (1.1f, 1f), (1.6f, 0f));
            Add(c, m, Live2DRole.BrowLY, (0f, 0f), (0.22f, 0.7f), (0.9f, 0.45f), (1.6f, 0f));
            Add(c, m, Live2DRole.BrowRY, (0f, 0f), (0.22f, 0.7f), (0.9f, 0.45f), (1.6f, 0f));
            Add(c, m, Live2DRole.EyeSmileL, (0f, 0f), (0.3f, 0.5f), (1.1f, 0.45f), (1.6f, 0f));
            Add(c, m, Live2DRole.EyeSmileR, (0f, 0f), (0.3f, 0.5f), (1.1f, 0.45f), (1.6f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.3f, -0.3f), (1f, -0.25f), (1.6f, 0f));
            return c;
        }

        /// <summary>아래 s1 — 웅크림 유지·몸 Z 떨림 + 고개 돌린 뒤 도리도리 3회(±0.6) + 홍조 + 곤란 눈썹(+) + 입꼬리 −0.6.</summary>
        static List<(string id, float[] seg)> LowerCrouchShyCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyY, (0f, 0f), (0.3f, -0.7f), (1.6f, -0.65f), (2f, 0f));
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.3f, -0.15f), (0.6f, 0.15f), (0.9f, -0.15f), (1.2f, 0.15f), (1.5f, -0.1f), (2f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.3f, -0.6f), (1.6f, -0.55f), (2f, 0f));
            Add(c, m, Live2DRole.HeadX, Shake(0.55f, 0.6f, 3, 0.3f, 2f, (0f, 0f), (0.3f, -0.5f), (0.55f, -0.5f)));
            Add(c, m, Live2DRole.Cheek, (0f, 0f), (0.25f, 1f), (1.6f, 1f), (2f, 0f));
            Add(c, m, Live2DRole.BrowLForm, (0f, 0f), (0.35f, 0.6f), (1.6f, 0.55f), (2f, 0f));
            Add(c, m, Live2DRole.BrowRForm, (0f, 0f), (0.35f, 0.6f), (1.6f, 0.55f), (2f, 0f));
            Add(c, m, Live2DRole.BrowLAngle, (0f, 0f), (0.35f, 0.5f), (1.6f, 0.45f), (2f, 0f));
            Add(c, m, Live2DRole.BrowRAngle, (0f, 0f), (0.35f, 0.5f), (1.6f, 0.45f), (2f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.35f, -0.6f), (1.6f, -0.55f), (2f, 0f));
            return c;
        }

        /// <summary>아래 s2 — 발구름: 몸 Y 리듬(−0.3 → +0.5 → −0.6 → +0.2)·몸 Z 앞으로 + 빠른 도리도리 4회(±1.0) + 화난 눈썹(−)·입꼬리 −1. 홍조 없음.</summary>
        static List<(string id, float[] seg)> LowerStompAngryCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyY, (0f, 0f), (0.15f, -0.3f), (0.35f, 0.5f), (0.6f, -0.6f), (0.85f, 0.2f), (1.1f, -0.2f), (1.5f, 0f), (2f, 0f));
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.2f, 0.6f), (0.6f, 0.3f), (1.2f, 0.05f), (2f, 0f));
            Add(c, m, Live2DRole.HeadX, Shake(0.12f, 1f, 4, 0.22f, 2f, (0f, 0f), (0.12f, 0.3f)));
            Add(c, m, Live2DRole.BrowLForm, (0f, 0f), (0.2f, -1f), (1.4f, -0.9f), (2f, 0f));
            Add(c, m, Live2DRole.BrowRForm, (0f, 0f), (0.2f, -1f), (1.4f, -0.9f), (2f, 0f));
            Add(c, m, Live2DRole.BrowLAngle, (0f, 0f), (0.2f, -0.8f), (1.4f, -0.7f), (2f, 0f));
            Add(c, m, Live2DRole.BrowRAngle, (0f, 0f), (0.2f, -0.8f), (1.4f, -0.7f), (2f, 0f));
            Add(c, m, Live2DRole.BrowLY, (0f, 0f), (0.2f, -0.7f), (1.4f, -0.6f), (2f, 0f));
            Add(c, m, Live2DRole.BrowRY, (0f, 0f), (0.2f, -0.7f), (1.4f, -0.6f), (2f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.2f, -1f), (1.4f, -0.9f), (2f, 0f));
            return c;
        }

        // ── 머리 전용 터치(스펙 2026-09-09 자동 파츠 그룹 §5-2) ───────────────

        /// <summary>쓰다듬 — 머리를 손 쪽으로 천천히 기울여(HeadZ +0.6) 유지, 눈웃음 1.0(눈 감듯)·입꼬리 +0.8·볼 0.5, 몸 Z 살짝. 끝에 천천히 복귀.</summary>
        static List<(string id, float[] seg)> HeadPatCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (0.6f, 0.6f), (1.8f, 0.55f), (2.4f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.6f, 0.2f), (1.8f, 0.2f), (2.4f, 0f));
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.7f, 0.2f), (1.8f, 0.2f), (2.4f, 0f));
            Add(c, m, Live2DRole.EyeSmileL, (0f, 0f), (0.5f, 1f), (1.9f, 1f), (2.4f, 0f));
            Add(c, m, Live2DRole.EyeSmileR, (0f, 0f), (0.5f, 1f), (1.9f, 1f), (2.4f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.5f, 0.8f), (1.9f, 0.8f), (2.4f, 0f));
            Add(c, m, Live2DRole.Cheek, (0f, 0f), (0.5f, 0.5f), (1.9f, 0.5f), (2.4f, 0f));
            return c;
        }

        /// <summary>털기 — 짧은 도리도리 2회(±0.5, 0.26s 주기) + 머리 Z 잔결, 눈썹 치켜뜸 → 복귀, 입꼬리 −0.3.</summary>
        static List<(string id, float[] seg)> HeadShakeCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.HeadX, Shake(0.15f, 0.5f, 2, 0.26f, 1.6f, (0f, 0f), (0.15f, 0.2f)));
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (0.3f, 0.3f), (0.6f, -0.3f), (0.9f, 0.2f), (1.6f, 0f));
            Add(c, m, Live2DRole.BrowLY, (0f, 0f), (0.2f, 0.7f), (0.9f, 0.4f), (1.6f, 0f));
            Add(c, m, Live2DRole.BrowRY, (0f, 0f), (0.2f, 0.7f), (0.9f, 0.4f), (1.6f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.3f, -0.3f), (1.1f, -0.25f), (1.6f, 0f));
            return c;
        }
    }
}
