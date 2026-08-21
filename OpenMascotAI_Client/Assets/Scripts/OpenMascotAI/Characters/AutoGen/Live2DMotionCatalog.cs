using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OpenMascotAI.Characters.AutoGen
{
    /// <summary>생성 결과 — 파일명(확장자 포함)과 JSON 본문. 경로 결합·기록은 호출자 몫(순수 유지).</summary>
    public sealed class Live2DAutoSetResult
    {
        public readonly List<(string slot, string fileName, string json)> Expressions = new List<(string, string, string)>();
        public readonly List<(string fileName, string json)> Idle = new List<(string, string)>();
        public readonly List<(string fileName, string json)> Touch = new List<(string, string)>();
        /// <summary>건너뜀·요약 — 진단 카드에 그대로 붙인다.</summary>
        public readonly List<string> Notes = new List<string>();
        public bool IsEmpty => Expressions.Count == 0 && Idle.Count == 0 && Touch.Count == 0;
    }

    /// <summary>
    /// 기본기 세트 카탈로그(스펙 §5). 역할이 해석된 파라미터만 쓰고, 커브가 하나도 안 남는 클립은
    /// 생성하지 않는다. 난수·시각을 쓰지 않아 같은 입력이면 같은 출력(결정적).
    /// 키 값은 전부 범위 비율 f(−1..+1, Live2DCurveWriter.Level 규약)이고, 루프 클립은 시작=끝이다.
    /// 커브는 단조 보간(Live2DCurveWriter.ToSegments)이라 키가 곧 극값이다 — 키 사이 오버슈트가 없으므로
    /// 극값 키를 자유롭게 찍어도 된다(영점 교차 키 규약 불필요). 부위별 극값 시각은 어긋내고 반동은 0.25초 이상.
    /// 시선 블렌드는 2026-08-20부터 Additive라 머리 X/Y·몸 X/Y/Z·눈동자 채널도 시선 위에 보이지만, 매니페스트가
    /// 시선을 Override로 되돌리거나 다른 소유자가 생길 때를 대비해 대기·터치 클립 모두 생존 채널(머리 Z·눈썹·입꼬리·볼·눈웃음)에
    /// |f| ≥ 0.15의 가시 진폭을 싣는 규약(스펙 §4)은 유지한다.
    /// </summary>
    public static class Live2DMotionCatalog
    {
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

        public static Live2DAutoSetResult Build(Live2DRoleMap map, IReadOnlyCollection<string> emptyEmotionSlots,
            bool needIdle, bool needTouch)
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
                AddClip(r.Idle, r.Notes, "oma_idle_sway.motion3.json", 6.0f, true, 1.0f, SwayCurves(map), map);
                if (map.Has(Live2DRole.HeadX) || map.Has(Live2DRole.HeadY) || map.Has(Live2DRole.HeadZ))
                    AddClip(r.Idle, r.Notes, "oma_idle_look.motion3.json", 5.5f, true, 1.0f, LookCurves(map), map);
                else r.Notes.Add("oma_idle_look.motion3.json: 머리 역할 없음 → 건너뜀");
            }
            if (needTouch)
            {
                AddClip(r.Touch, r.Notes, "oma_touch_startle.motion3.json", 1.6f, false, 0.3f, StartleCurves(map));
                AddClip(r.Touch, r.Notes, "oma_touch_happy.motion3.json", 1.8f, false, 0.3f, TouchHappyCurves(map));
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
        /// 이 클립은 몸 X·머리 Z의 가시 진폭(|f| ≥ 0.15)만으로 성립해야 한다. Breath 커브는
        /// manifest가 다른 하모닉 파라미터를 지정한 모델(ParamBreath 자유)을 위해 남겨 둔다.
        /// 생존 채널: HeadZ(시선이 켜지면 이것만 보인다 — 0.2 = ±30° 모델에서 6°).
        /// </summary>
        static List<(string id, float[] seg)> BreathCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.Breath, (0f, 0f), (1.2f, 1f), (2.5f, 0.1f), (3.7f, 0.95f), (5f, 0f));
            Add(c, m, Live2DRole.BodyX, (0f, 0f), (1.5f, 0.25f), (2.6f, 0f), (3.8f, -0.2f), (5f, 0f));
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (1f, 0.2f), (2.2f, -0.12f), (3.3f, 0.16f), (4.2f, -0.12f), (5f, 0f));
            return c;
        }

        /// <summary>좌우 스웨이 — 몸이 주역, 머리 X는 반대(카운터), 머리 Z는 다른 주기. 생존 채널: HeadZ(0.3 = ±30° 모델에서 9°).</summary>
        static List<(string id, float[] seg)> SwayCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyX, (0f, 0f), (1.3f, 0.35f), (3f, 0f), (4.4f, -0.32f), (6f, 0f));
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (1.5f, 0.18f), (3.1f, 0f), (4.6f, -0.16f), (6f, 0f));
            Add(c, m, Live2DRole.HeadX, (0f, 0f), (1.6f, -0.14f), (3.2f, 0f), (4.7f, 0.12f), (6f, 0f));
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (0.9f, 0.3f), (2.1f, 0f), (3.4f, -0.28f), (4.8f, 0.1f), (6f, 0f));
            return c;
        }

        /// <summary>둘러보기 — 눈이 먼저, 머리가 따라간다. 좌우 진폭을 어긋내 기계적 대칭을 피한다. 생존 채널: HeadZ(0.2).</summary>
        static List<(string id, float[] seg)> LookCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.EyeBallX, (0f, 0f), (0.7f, 0.55f), (1.9f, 0.5f), (2.6f, 0f), (3.4f, -0.45f), (4.4f, -0.4f), (5.5f, 0f));
            Add(c, m, Live2DRole.HeadX, (0f, 0f), (1f, 0.45f), (2f, 0.42f), (2.8f, 0f), (3.7f, -0.4f), (4.6f, -0.35f), (5.5f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (1.2f, -0.08f), (2.6f, 0f), (3.9f, 0.06f), (5.5f, 0f));
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (1.4f, 0.2f), (2.8f, 0f), (4.1f, -0.16f), (5.5f, 0f));
            return c;
        }

        /// <summary>
        /// 움찔 — 0.28초 반동(스프링 안전 하한 0.25초 위) 후 작은 되돌림을 지나 진정. 몸 X/Z·머리 Y는 시선이 켜지면
        /// 덮이므로 얼굴 생존 채널을 싣는다: 눈썹 치켜뜸(+1 → 서서히 복귀)과 입꼬리 살짝 처짐 — 머리 Z만 남아도 "!"로 읽힌다.
        /// </summary>
        static List<(string id, float[] seg)> StartleCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyX, (0f, 0f), (0.28f, -0.5f), (0.7f, -0.35f), (1.1f, 0.08f), (1.6f, 0f));
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.28f, 0.3f), (0.75f, 0.2f), (1.15f, -0.05f), (1.6f, 0f));
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (0.26f, -0.4f), (0.7f, -0.28f), (1.1f, 0.06f), (1.6f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.28f, 0.35f), (0.7f, 0.22f), (1.15f, -0.05f), (1.6f, 0f));
            Add(c, m, Live2DRole.BrowLY, (0f, 0f), (0.22f, 1f), (0.8f, 0.7f), (1.6f, 0f));
            Add(c, m, Live2DRole.BrowRY, (0f, 0f), (0.22f, 1f), (0.8f, 0.7f), (1.6f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.25f, -0.35f), (0.9f, -0.2f), (1.6f, 0f));
            return c;
        }

        /// <summary>기쁨 터치 — 끄덕 2박(사이 영점 교차 키) + 웃음이 잠깐 왔다 간다.</summary>
        static List<(string id, float[] seg)> TouchHappyCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.25f, -0.45f), (0.45f, 0f), (0.62f, 0.1f), (0.8f, 0f), (1f, -0.35f), (1.2f, 0f), (1.5f, 0.05f), (1.8f, 0f));
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (0.5f, 0.18f), (1.1f, 0.15f), (1.8f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.35f, 0.9f), (1.3f, 0.85f), (1.8f, 0f));
            Add(c, m, Live2DRole.EyeSmileL, (0f, 0f), (0.35f, 1f), (1.3f, 1f), (1.8f, 0f));
            Add(c, m, Live2DRole.EyeSmileR, (0f, 0f), (0.35f, 1f), (1.3f, 1f), (1.8f, 0f));
            Add(c, m, Live2DRole.Cheek, (0f, 0f), (0.4f, 0.8f), (1.3f, 0.8f), (1.8f, 0f));
            return c;
        }
    }
}
