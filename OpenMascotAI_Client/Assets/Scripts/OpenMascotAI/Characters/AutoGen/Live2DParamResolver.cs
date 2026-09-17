// ──────────────────────────────────────────────────────────────────────────────
// Characters/AutoGen/Live2DParamResolver.cs
// Live2D 모델의 실제 파라미터 ID를 생성기 역할(Live2DRole: 몸·머리 회전, 눈동자, 눈웃음, 눈썹, 입꼬리, 볼, 호흡)에 배정한다.
// 표준 ID 정확 일치 → cdi3 표시 이름/ID 부분 일치 → 좌우 통합 파라미터 순, 순수·결정적. 결과(Live2DRoleMap)는
// Live2DMotionCatalog.Build의 입력이고 CubismMotionDriver의 절차 터치 반응도 같은 맵을 쓴다. CharacterLoader.Sensitive가 부른다.
// EN: Maps a Live2D model's parameter IDs onto generator roles (body/head angles, eyes, brows, mouth, cheek, breath) using
//     standard IDs, then cdi3 display-name/ID hints, then unified L/R fallbacks. Pure and deterministic; the resulting
//     Live2DRoleMap feeds Live2DMotionCatalog.Build and CubismMotionDriver's procedural touch reaction.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenMascotAI.Characters.AutoGen
{
    /// <summary>생성기가 아는 파라미터 역할(스펙 §6). 모델의 실제 ID는 Live2DParamResolver가 찾는다.</summary>
    public enum Live2DRole
    {
        BodyX, BodyY, BodyZ,      // 몸 회전 — Body가 Head보다 앞이어야 이름 힌트에서 "bodyanglex"가 "anglex"보다 먼저 선점한다
        HeadX, HeadY, HeadZ,      // 머리 회전(X/Y는 통상 시선 소유, Z는 자유 = 생존 채널)
        EyeBallX, EyeBallY,       // 눈동자(통상 시선 소유)
        EyeSmileL, EyeSmileR,
        BrowLY, BrowRY, BrowLForm, BrowRForm, BrowLAngle, BrowRAngle,
        MouthForm, Cheek, Breath,
    }

    /// <summary>모델 파라미터 1개의 요약(순수 데이터) — CubismModel.Parameters + cdi3 표시 이름.</summary>
    public struct Live2DParamDescriptor
    {
        /// <summary>모델 파라미터 ID(예: ParamAngleX) — 커브·표정 JSON에 그대로 쓴다.</summary>
        public string Id;
        /// <summary>모델이 정한 최솟값 — 범위 비율 f&lt;0의 기준.</summary>
        public float Min;
        /// <summary>모델이 정한 최댓값 — 범위 비율 f&gt;0의 기준.</summary>
        public float Max;
        /// <summary>기본값(정지 자세) — 범위 비율 f=0이며 표정 Add 델타의 원점.</summary>
        public float Default;
        /// <summary>cdi3 표시 이름 — 없으면 빈 문자열.</summary>
        public string DisplayName;
    }

    /// <summary>해석 결과. ExpressionForbidden = 시선 소유 역할(표정에서 생략, 모션은 허용 — 스펙 §4).</summary>
    public sealed class Live2DRoleMap
    {
        /// <summary>해석된 역할 → 파라미터. 없는 역할은 키 자체가 없다(카탈로그는 그 커브를 조용히 생략).</summary>
        public readonly Dictionary<Live2DRole, Live2DParamDescriptor> Roles = new Dictionary<Live2DRole, Live2DParamDescriptor>();
        /// <summary>시선(Look) 컨트롤러가 소유한 파라미터의 역할 — 표정에는 쓰지 않고 모션에서는 "생존 채널" 판정에서 뺀다.</summary>
        public readonly HashSet<Live2DRole> ExpressionForbidden = new HashSet<Live2DRole>();
        /// <summary>역할이 해석됐는가.</summary>
        public bool Has(Live2DRole r) => Roles.ContainsKey(r);
    }

    /// <summary>
    /// 파라미터 → 역할 해석(스펙 §6). 순수·결정적. 순서: 표준 ID 정확 일치 → cdi3 이름/ID 부분 일치 → 실패.
    /// 한 파라미터는 한 역할에만 배정된다(선점). bannedIds(눈깜빡임·립싱크)는 어디에도 쓰지 않는다.
    /// 편차(의도): 2단계는 cdi3 표시 이름뿐 아니라 원시 ID도 함께 검색한다(스펙 §6은 cdi3 이름만 언급) —
    /// MyBodyAngleX 같은 비표준 ID도 신호가 있기 때문이다.
    /// </summary>
    public static class Live2DParamResolver
    {
        // Cubism 표준 파라미터 ID. Norm()이 대소문자·공백·밑줄·하이픈을 지우므로 구형 PARAM_ANGLE_X 표기도 같은 키가 된다.
        static readonly (Live2DRole role, string std)[] Standard =
        {
            (Live2DRole.BodyX, "ParamBodyAngleX"), (Live2DRole.BodyY, "ParamBodyAngleY"), (Live2DRole.BodyZ, "ParamBodyAngleZ"),
            (Live2DRole.HeadX, "ParamAngleX"), (Live2DRole.HeadY, "ParamAngleY"), (Live2DRole.HeadZ, "ParamAngleZ"),
            (Live2DRole.EyeBallX, "ParamEyeBallX"), (Live2DRole.EyeBallY, "ParamEyeBallY"),
            (Live2DRole.EyeSmileL, "ParamEyeLSmile"), (Live2DRole.EyeSmileR, "ParamEyeRSmile"),
            (Live2DRole.BrowLY, "ParamBrowLY"), (Live2DRole.BrowRY, "ParamBrowRY"),
            (Live2DRole.BrowLForm, "ParamBrowLForm"), (Live2DRole.BrowRForm, "ParamBrowRForm"),
            (Live2DRole.BrowLAngle, "ParamBrowLAngle"), (Live2DRole.BrowRAngle, "ParamBrowRAngle"),
            (Live2DRole.MouthForm, "ParamMouthForm"), (Live2DRole.Cheek, "ParamCheek"), (Live2DRole.Breath, "ParamBreath"),
        };

        /// <summary>
        /// 이 마커가 이름/ID에 있으면 머리 행의 광역 키워드(anglex·각도x 등) 후보에서 제외한다 — 몸·눈·머리카락·팔다리·꼬리 등
        /// "각도"를 가진 다른 부위의 도용 방지. 영문 "arm"은 모든 ID의 "Param"에 들어 있어 쓸 수 없다(한/일만).
        /// </summary>
        static readonly string[] HeadGuardMarkers =
        {
            "body", "몸", "体", "身体", "eye", "눈", "目", "瞳", "眼",
            "hair", "髪", "머리카락", "腕", "팔", "hand", "手", "손", "leg", "脚", "다리",
            "tail", "尻尾", "꼬리", "wing", "羽", "날개", "skirt", "スカート", "치마", "ribbon", "リボン", "리본",
        };

        /// <summary>머리 회전 역할인가 — HeadGuardMarkers 가드를 적용할 행을 고르는 데 쓴다.</summary>
        static bool IsHeadRole(Live2DRole r) => r == Live2DRole.HeadX || r == Live2DRole.HeadY || r == Live2DRole.HeadZ;

        // cdi3 표시 이름/ID 부분 일치 힌트(정규화 후 Contains). 표 순서 = 선점 순서 — Body*가 Head*보다 먼저다.
        // 키워드 출처: Cubism 공식 표시 이름 한(Hiyori cdi3 실측: "몸의 회전 X"·"볼터치"·"입 변형"·"왼쪽 눈썹 모양"·"왼쪽 눈 웃는 얼굴")
        // /영("Body Rotation X"·"Brow L Form")/일("体の回転 X"·"左眉 変形"·"照れ")/중("身体旋转 X"·"左眉 变形"·"脸红"·"嘴 变形"·"眼珠 X") + 관용 표현.
        static readonly (Live2DRole role, string[] kws)[] NameHints =
        {
            (Live2DRole.BodyX, new[] { "bodyanglex", "bodyrotationx", "bodyx", "몸의회전x", "몸좌우", "몸통좌우", "몸각도x", "体の回転x", "体の角度x", "体x", "身体旋转x" }),
            (Live2DRole.BodyY, new[] { "bodyangley", "bodyrotationy", "bodyy", "몸의회전y", "몸상하", "몸통상하", "몸각도y", "体の回転y", "体の角度y", "体y", "身体旋转y" }),
            (Live2DRole.BodyZ, new[] { "bodyanglez", "bodyrotationz", "bodyz", "몸의회전z", "몸기울", "몸통기울", "몸각도z", "体の回転z", "体の角度z", "体z", "身体旋转z" }),
            // "각도x"(한)·"角度x"(일/중)는 공식 머리 표기지만 몸·눈썹·팔 등 다른 부위 이름에도 들어간다 — HeadGuardMarkers가 거른다.
            (Live2DRole.HeadX, new[] { "anglex", "각도x", "머리좌우", "얼굴좌우", "顔の回転x", "角度x" }),
            (Live2DRole.HeadY, new[] { "angley", "각도y", "머리상하", "얼굴상하", "顔の回転y", "角度y" }),
            (Live2DRole.HeadZ, new[] { "anglez", "각도z", "머리기울", "갸웃", "顔の回転z", "角度z" }),
            (Live2DRole.EyeBallX, new[] { "eyeballx", "눈알x", "눈동자좌우", "눈동자x", "目玉x", "瞳x", "眼珠x" }),
            (Live2DRole.EyeBallY, new[] { "eyebally", "눈알y", "눈동자상하", "눈동자y", "目玉y", "瞳y", "眼珠y" }),
            (Live2DRole.EyeSmileL, new[] { "eyelsmile", "왼쪽눈웃", "왼눈웃음", "左目笑", "左眼微笑" }),
            (Live2DRole.EyeSmileR, new[] { "eyersmile", "오른쪽눈웃", "오른눈웃음", "右目笑", "右眼微笑" }),
            (Live2DRole.BrowLY, new[] { "browly", "왼쪽눈썹상하", "왼눈썹높이", "左眉上下" }),
            (Live2DRole.BrowRY, new[] { "browry", "오른쪽눈썹상하", "오른눈썹높이", "右眉上下" }),
            (Live2DRole.BrowLForm, new[] { "browlform", "왼쪽눈썹모양", "왼눈썹형태", "左眉変形", "左眉变形" }),
            (Live2DRole.BrowRForm, new[] { "browrform", "오른쪽눈썹모양", "오른눈썹형태", "右眉変形", "右眉变形" }),
            (Live2DRole.BrowLAngle, new[] { "browlangle", "왼쪽눈썹각도", "왼눈썹각도", "左眉角度" }),
            (Live2DRole.BrowRAngle, new[] { "browrangle", "오른쪽눈썹각도", "오른눈썹각도", "右眉角度" }),
            (Live2DRole.MouthForm, new[] { "mouthform", "입변형", "입꼬리", "입모양", "口変形", "嘴变形" }),
            (Live2DRole.Cheek, new[] { "cheek", "볼터치", "홍조", "照れ", "頬", "脸红" }),
            (Live2DRole.Breath, new[] { "breath", "호흡", "呼吸" }),
        };

        /// <summary>
        /// 좌우 통합 파라미터(LiveroiD_A-Y01 실측: 눈썹 모양이 `ParamBrowForm | 困り眉` 하나) — 이름에 좌/우 표지가 없으면
        /// L/R 역할 쌍이 둘 다 비어 있을 때 <b>L 역할에만</b> 배정한다(레시피는 L/R에 같은 값을 주므로 한 번만 쓰면 된다;
        /// 두 역할에 같은 ID를 넣으면 표정 Add가 두 번 더해져 델타가 2배가 된다).
        /// </summary>
        static readonly (Live2DRole lRole, Live2DRole rRole, string[] kws)[] UnifiedPairHints =
        {
            (Live2DRole.BrowLY, Live2DRole.BrowRY, new[] { "browy", "눈썹높이", "눈썹상하", "눈썹위아래", "眉上下" }),
            (Live2DRole.BrowLForm, Live2DRole.BrowRForm, new[] { "browform", "눈썹모양", "눈썹형태", "困り眉", "眉変形", "眉变形" }),
            (Live2DRole.BrowLAngle, Live2DRole.BrowRAngle, new[] { "browangle", "눈썹각도", "眉角度" }),
            (Live2DRole.EyeSmileL, Live2DRole.EyeSmileR, new[] { "eyesmile", "눈웃음", "눈미소", "目笑", "眼微笑" }),
        };

        /// <summary>이 표지가 있으면 한쪽 눈/눈썹이다 — 통합 힌트에서 제외한다("browl"은 ParamBrowLForm 같은 표준 ID의 측면 표지).</summary>
        static readonly string[] SideMarkers = { "left", "right", "左", "右", "왼", "오른", "browl", "browr", "eyel", "eyer" };

        /// <summary>
        /// 파라미터 목록을 역할 맵으로 해석한다(클래스 요약의 3단계 + 시선 소유 표시). 같은 입력이면 같은 출력.
        /// bannedIds: 어떤 역할에도 배정하지 않을 ID(눈깜빡임·립싱크·하모닉 등 다른 컨트롤러가 덮어쓰는 것).
        /// lookOwnedIds: 시선 컨트롤러 소유 ID — 배정은 하되 ExpressionForbidden에 표시한다.
        /// ID 비교는 전부 Norm() 정규화 뒤 수행한다.
        /// </summary>
        public static Live2DRoleMap Resolve(IReadOnlyList<Live2DParamDescriptor> parameters,
            IEnumerable<string> bannedIds, IEnumerable<string> lookOwnedIds)
        {
            var map = new Live2DRoleMap();
            var ps = (parameters ?? new List<Live2DParamDescriptor>()).Where(p => !string.IsNullOrEmpty(p.Id)).ToList();
            var banned = new HashSet<string>((bannedIds ?? Enumerable.Empty<string>()).Select(Norm));
            var used = new HashSet<string>(StringComparer.Ordinal);

            // 1) 표준 ID 정확 일치("param" 접두사 유무 허용)
            foreach (var (role, std) in Standard)
            {
                var key = Norm(std); var keyBare = StripParam(key);
                foreach (var p in ps)
                {
                    if (used.Contains(p.Id) || banned.Contains(Norm(p.Id))) continue;
                    var n = Norm(p.Id);
                    if (n == key || StripParam(n) == keyBare) { map.Roles[role] = p; used.Add(p.Id); break; }
                }
            }

            // 2) cdi3 이름/ID 부분 일치 — 파라미터마다 표에서 "첫" 일치 행을 찾는다. 그 행의 역할이 이미
            //    찼으면 다음 행으로 흘려보내지 않고 버린다(엉뚱한 역할로 넘어가느니 미해석이 안전하다).
            //    머리 행의 광역 키워드(각도x 등)가 몸/눈 파라미터를 훔치지 않도록 마커 가드를 둔다.
            foreach (var p in ps)
            {
                if (used.Contains(p.Id) || banned.Contains(Norm(p.Id))) continue;
                var hay = Norm(p.DisplayName) + "|" + Norm(p.Id);
                int best = Array.FindIndex(NameHints, h => h.kws.Any(k => hay.Contains(k))
                    && !(IsHeadRole(h.role) && HeadGuardMarkers.Any(mk => hay.Contains(mk))));
                if (best < 0) continue;
                var role = NameHints[best].role;
                if (map.Roles.ContainsKey(role)) continue;
                map.Roles[role] = p; used.Add(p.Id);
            }

            // 2.5) 좌우 통합 파라미터 — 표지 없는 이름이 L/R 쌍 모두 빈 역할에 맞으면 L에만 배정(요약 참고).
            foreach (var p in ps)
            {
                if (used.Contains(p.Id) || banned.Contains(Norm(p.Id))) continue;
                var hay = Norm(p.DisplayName) + "|" + Norm(p.Id);
                if (SideMarkers.Any(mk => hay.Contains(mk))) continue;
                foreach (var (lRole, rRole, kws) in UnifiedPairHints)
                {
                    if (map.Roles.ContainsKey(lRole) || map.Roles.ContainsKey(rRole)) continue;
                    if (!kws.Any(k => hay.Contains(k))) continue;
                    map.Roles[lRole] = p; used.Add(p.Id);
                    break;
                }
            }

            // 3) 시선 소유 역할 표시(표정 금지 — 스펙 §4)
            var look = new HashSet<string>((lookOwnedIds ?? Enumerable.Empty<string>()).Select(Norm));
            foreach (var kv in map.Roles)
                if (look.Contains(Norm(kv.Value.Id))) map.ExpressionForbidden.Add(kv.Key);
            return map;
        }

        /// <summary>소문자 + 모든 공백(U+3000 포함)/밑줄/하이픈 제거, 전각 영숫자(ＦＦ０１~ＦＦ５Ｅ)는 반각으로 접는다. CJK는 그대로.</summary>
        internal static string Norm(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new System.Text.StringBuilder(s.Length);
            foreach (var raw in s)
            {
                var ch = raw;
                if (ch >= '！' && ch <= '～') ch = (char)(ch - 0xFEE0);
                if (char.IsWhiteSpace(ch) || ch == '_' || ch == '-') continue;
                sb.Append(char.ToLowerInvariant(ch));
            }
            return sb.ToString();
        }

        /// <summary>정규화된 ID에서 "param" 접두사를 뗀다 — 접두사 없는 비표준 ID(AngleX)도 표준(ParamAngleX)과 같은 키로 맞추기 위해.</summary>
        static string StripParam(string norm)
            => norm.StartsWith("param", StringComparison.Ordinal) ? norm.Substring(5) : norm;
    }
}
