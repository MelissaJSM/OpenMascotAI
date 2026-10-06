// ──────────────────────────────────────────────────────────────────────────────
// Characters/AutoGen/Live2DSensitiveRegions.cs
// Live2D 모델의 눈·입 드로어블 바운즈에서 머리 크기를 추정해 가슴·아래·머리·몸 자동 터치 영역(모델 로컬 사각형)을 만들고,
// 클릭 점이 어느 파츠 그룹에 떨어지는지 판정한다(순수·결정적). 로더(CharacterLoader.Sensitive)가 Estimate로 만들어 LoadedCharacter에
// 두고, 히트 테스트(CharacterHitService)가 ClassifyRespectingPrefixes를 부른다.
// EN: Estimates rectangular touch regions (chest, lower body, head, body) in model-local space from eye/mouth drawable bounds and
//     classifies a hit point into a part group, honoring user-assigned drawable prefixes. Built by CharacterLoader at load time,
//     queried by CharacterHitService.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Characters.AutoGen
{
    /// <summary>
    /// Live2D 민감 부위(가슴/아래) + 머리·몸(스펙 2026-09-09 자동 파츠 그룹) 자동 영역(민감 터치 스펙 §3-2) —
    /// 눈·입 드로어블 바운즈로 머리 크기를 추정해 턱 아래 띠 두 개와 머리·몸 사각형을 모델 좌표로 만든다.
    /// 순수·결정적. 좌표계는 드로어블 정점(모델 로컬) 단위.
    /// 상수는 초기값이며 동봉 3모델(Lucia·hiyori·LiveroiD) 실측으로 보정한다(보정값도 여기에 반영).
    /// </summary>
    public sealed class Live2DSensitiveRegions
    {
        /// <summary>머리 높이 H = HeadPerEyeMouth × (눈 중심 y − 입 중심 y). 애니메이션 비율에서 눈–입 간격은 머리 높이의 약 1/3.</summary>
        public const float HeadPerEyeMouth = 2.8f;
        /// <summary>턱 = 입 중심 − ChinBelowMouth × d.</summary>
        public const float ChinBelowMouth = 0.55f;
        /// <summary>가슴 띠 = 턱 아래 ChestTop×H ~ ChestBottom×H, 좌우 ±ChestHalfWidth×H(눈 중심 기준).</summary>
        public const float ChestTop = 0.4f, ChestBottom = 1.3f, ChestHalfWidth = 0.75f;
        /// <summary>아래 띠 = 턱 아래 LowerTop×H ~ LowerBottom×H, 좌우 ±LowerHalfWidth×H(눈 중심 기준).</summary>
        public const float LowerTop = 2.3f, LowerBottom = 3.2f, LowerHalfWidth = 0.5f;
        /// <summary>모델 바닥이 턱 아래 이 깊이(×H)까지 내려와야 아래 영역을 만든다(반신 모델 제외).</summary>
        public const float LowerRequiredDepth = 2.6f;
        /// <summary>클램프 후 높이가 이보다(×H) 작으면 버린다.</summary>
        public const float MinHeightFrac = 0.1f;
        /// <summary>입 드로어블을 못 찾았을 때 d = 눈 바운즈 높이 × 이 값.</summary>
        public const float MouthlessEyeHeightFactor = 1.6f;
        /// <summary>눈–입 간격이 눈 바운즈 높이의 이 배수에 못 미치면 입을 믿지 않는다(실측 2026-10-06: Lucia 0.68·hiyori 1.1·LiveroiD 1.25배).</summary>
        public const float MinMouthGapPerEyeHeight = 0.3f;

        /// <summary>머리 = 턱 ~ 눈 + HeadTopAboveEye×H(머리카락 여유), 좌우 ±HeadHalfWidth×H. 몸 = 모델 바닥 ~ 턱, 모델 폭 전체(스펙 자동 파츠 그룹 §3).</summary>
        public const float HeadTopAboveEye = 0.9f, HeadHalfWidth = 0.8f;

        /// <summary>가슴 영역(모델 로컬). 추정 실패·클램프로 사라지면 null.</summary>
        public Rect? Chest { get; private set; }
        /// <summary>아래 영역(모델 로컬). 반신 모델(바닥이 얕음)이면 null.</summary>
        public Rect? Lower { get; private set; }
        /// <summary>머리 영역(모델 로컬) — 턱부터 눈 위 머리카락 여유까지.</summary>
        public Rect? Head { get; private set; }
        /// <summary>몸 영역(모델 로컬) — 모델 바닥부터 턱까지 폭 전체. 가슴·아래 띠가 이 안에 겹친다.</summary>
        public Rect? Body { get; private set; }
        /// <summary>입 위치를 추정에 썼는가 — 입을 못 찾았거나 믿기 어려워 눈 높이로 대신했으면 false(진단 문구용).</summary>
        public bool MouthUsed { get; private set; }

        /// <summary>
        /// 눈 바운즈(필수)·입 바운즈(없거나 믿기 어려우면 눈 높이로 대체)·모델 전체 바운즈에서 네 영역을 추정한다.
        /// 입이 눈보다 위거나 눈에 바짝 붙어 있으면(<see cref="MinMouthGapPerEyeHeight"/>) 입을 잘못 짚은 것으로 보고 버린다 —
        /// 입 모양 파라미터가 눈썹·볼을 같이 움직이는 모델에서 통째로 포기하지 않기 위해서다.
        /// 눈 높이가 0이거나 추정한 머리가 모델보다 크면(눈에 다른 부위가 섞임) 아무 영역도 없는 인스턴스를 돌려준다(예외 없음).
        /// 각 영역은 모델 바운즈로 클램프하고 너무 납작하면 버린다.
        /// </summary>
        public static Live2DSensitiveRegions Estimate(Rect eyes, Rect? mouth, Rect model)
        {
            var r = new Live2DSensitiveRegions();
            float cx = eyes.center.x, ey = eyes.center.y;
            float gap = mouth.HasValue ? ey - mouth.Value.center.y : 0f;
            bool useMouth = mouth.HasValue && gap > 0f && gap >= MinMouthGapPerEyeHeight * eyes.height;
            float d = useMouth ? gap : eyes.height * MouthlessEyeHeightFactor;
            if (d <= 0f) return r;
            float my = useMouth ? mouth.Value.center.y : ey - d;
            float h = HeadPerEyeMouth * d;
            if (h > model.height) return r;   // 머리가 모델보다 클 수는 없다 — 엉뚱한 영역을 내느니 없는 편이 낫다
            r.MouthUsed = useMouth;
            float chin = my - ChinBelowMouth * d;
            r.Head = Clamp(Rect.MinMaxRect(cx - HeadHalfWidth * h, chin, cx + HeadHalfWidth * h, ey + HeadTopAboveEye * h), model, h);
            if (model.yMin < chin) r.Body = Clamp(Rect.MinMaxRect(model.xMin, model.yMin, model.xMax, chin), model, h);
            r.Chest = Clamp(Rect.MinMaxRect(cx - ChestHalfWidth * h, chin - ChestBottom * h, cx + ChestHalfWidth * h, chin - ChestTop * h), model, h);
            if (model.yMin <= chin - LowerRequiredDepth * h)
                r.Lower = Clamp(Rect.MinMaxRect(cx - LowerHalfWidth * h, chin - LowerBottom * h, cx + LowerHalfWidth * h, chin - LowerTop * h), model, h);
            return r;
        }

        /// <summary>영역을 모델 바운즈 안으로 자른다. 폭이 0 이하거나 높이가 MinHeightFrac×H 미만이면 null(영역 없음).</summary>
        static Rect? Clamp(Rect rect, Rect model, float h)
        {
            float xMin = Mathf.Max(rect.xMin, model.xMin), xMax = Mathf.Min(rect.xMax, model.xMax);
            float yMin = Mathf.Max(rect.yMin, model.yMin), yMax = Mathf.Min(rect.yMax, model.yMax);
            if (xMax - xMin <= 0f || yMax - yMin < MinHeightFrac * h) return null;
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        /// <summary>점(모델 좌표) → "Chest"/"LowerBody"/"Head"/"Body"/null. 순서 = 가슴 → 아래 → 머리 → 몸(가슴·아래 띠는 몸 사각형 안에 겹쳐 있으므로 먼저 본다).
        /// 사용자가 드로어블을 지정한 그룹은 호출자가 그 그룹을 비활성(false)으로 넘긴다(스펙 자동 파츠 그룹 §4).</summary>
        public string Classify(Vector2 p, bool chestEnabled, bool lowerEnabled, bool headEnabled, bool bodyEnabled)
        {
            if (chestEnabled && Chest.HasValue && Chest.Value.Contains(p)) return Vrm.VrmBoneGroups.Chest;
            if (lowerEnabled && Lower.HasValue && Lower.Value.Contains(p)) return Vrm.VrmBoneGroups.LowerBody;
            if (headEnabled && Head.HasValue && Head.Value.Contains(p)) return Vrm.VrmBoneGroups.Head;
            if (bodyEnabled && Body.HasValue && Body.Value.Contains(p)) return Vrm.VrmBoneGroups.Body;
            return null;
        }

        /// <summary>매니페스트를 반영한 분류 — 그룹별 활성 판정(그 그룹에 지정 드로어블이 있으면 자동 영역을 끈다)과
        /// "지정 드로어블 > 자동 영역"(민감 터치 스펙 §3-4) 우선 규칙을 한곳에서 적용한다. 순수 함수라 EditMode로 덮인다.</summary>
        public string ClassifyRespectingPrefixes(Vector2 p, CharacterManifest m, string drawableName)
        {
            if (m == null) return null;
            var token = Classify(p,
                chestEnabled: !m.HasDrawablePrefixes(Vrm.VrmBoneGroups.Chest), lowerEnabled: !m.HasDrawablePrefixes(Vrm.VrmBoneGroups.LowerBody),
                headEnabled: !m.HasDrawablePrefixes(Vrm.VrmBoneGroups.Head), bodyEnabled: !m.HasDrawablePrefixes(Vrm.VrmBoneGroups.Body));
            // 지정 드로어블 > 자동 영역(민감 터치 스펙 §3-4) — 머리·몸 기하 영역은 사용자가 어느 그룹에든 직접 지정한 드로어블을 가리지 않는다.
            // (예: 가슴 드로어블을 Chest에 지정하면 가슴 영역이 꺼져 그 점이 몸으로 떨어지는데, 그때 접두사 매칭이 이기게 null을 준다.)
            // 가슴·아래는 지금 우선순위를 그대로 둔다 — 그 그룹에 지정이 있으면 위에서 이미 꺼진다.
            if ((token == Vrm.VrmBoneGroups.Head || token == Vrm.VrmBoneGroups.Body) && m.IsDrawableClaimed(drawableName)) return null;
            return token;
        }

        /// <summary>진단 카드용 한 줄.</summary>
        public string Describe()
        {
            string R(Rect? x, string label) => x.HasValue
                ? label + " x[" + x.Value.xMin.ToString("F3") + ".." + x.Value.xMax.ToString("F3") + "] y[" + x.Value.yMin.ToString("F3") + ".." + x.Value.yMax.ToString("F3") + "]"
                : label + " 없음";
            return R(Chest, "가슴") + " / " + R(Lower, "아래") + " / " + R(Head, "머리") + " / " + R(Body, "몸");
        }
    }
}
