using UnityEngine;

namespace OpenMascotAI.Characters.AutoGen
{
    /// <summary>
    /// Live2D 민감 부위(가슴/아래) 자동 영역(스펙 2026-09-09 §3-2) — 눈·입 드로어블 바운즈로 머리 크기를 추정해
    /// 턱 아래 띠 두 개를 모델 좌표 사각형으로 만든다. 순수·결정적. 좌표계는 드로어블 정점(모델 로컬) 단위.
    /// 상수는 초기값이며 동봉 3모델(Lucia·hiyori·LiveroiD) 실측으로 보정한다(보정값도 여기에 반영).
    /// </summary>
    public sealed class Live2DSensitiveRegions
    {
        /// <summary>머리 높이 H = HeadPerEyeMouth × (눈 중심 y − 입 중심 y). 애니메이션 비율에서 눈–입 간격은 머리 높이의 약 1/3.</summary>
        public const float HeadPerEyeMouth = 2.8f;
        /// <summary>턱 = 입 중심 − ChinBelowMouth × d.</summary>
        public const float ChinBelowMouth = 0.55f;
        public const float ChestTop = 0.4f, ChestBottom = 1.3f, ChestHalfWidth = 0.75f;
        public const float LowerTop = 2.3f, LowerBottom = 3.2f, LowerHalfWidth = 0.5f;
        /// <summary>모델 바닥이 턱 아래 이 깊이(×H)까지 내려와야 아래 영역을 만든다(반신 모델 제외).</summary>
        public const float LowerRequiredDepth = 2.6f;
        /// <summary>클램프 후 높이가 이보다(×H) 작으면 버린다.</summary>
        public const float MinHeightFrac = 0.1f;
        /// <summary>입 드로어블을 못 찾았을 때 d = 눈 바운즈 높이 × 이 값.</summary>
        public const float MouthlessEyeHeightFactor = 1.6f;

        public Rect? Chest { get; private set; }
        public Rect? Lower { get; private set; }

        public static Live2DSensitiveRegions Estimate(Rect eyes, Rect? mouth, Rect model)
        {
            var r = new Live2DSensitiveRegions();
            float cx = eyes.center.x, ey = eyes.center.y;
            float d = mouth.HasValue ? ey - mouth.Value.center.y : eyes.height * MouthlessEyeHeightFactor;
            if (d <= 0f) return r;
            float my = mouth.HasValue ? mouth.Value.center.y : ey - d;
            float h = HeadPerEyeMouth * d;
            float chin = my - ChinBelowMouth * d;
            r.Chest = Clamp(Rect.MinMaxRect(cx - ChestHalfWidth * h, chin - ChestBottom * h, cx + ChestHalfWidth * h, chin - ChestTop * h), model, h);
            if (model.yMin <= chin - LowerRequiredDepth * h)
                r.Lower = Clamp(Rect.MinMaxRect(cx - LowerHalfWidth * h, chin - LowerBottom * h, cx + LowerHalfWidth * h, chin - LowerTop * h), model, h);
            return r;
        }

        static Rect? Clamp(Rect rect, Rect model, float h)
        {
            float xMin = Mathf.Max(rect.xMin, model.xMin), xMax = Mathf.Min(rect.xMax, model.xMax);
            float yMin = Mathf.Max(rect.yMin, model.yMin), yMax = Mathf.Min(rect.yMax, model.yMax);
            if (xMax - xMin <= 0f || yMax - yMin < MinHeightFrac * h) return null;
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        /// <summary>점(모델 좌표) → "Chest"/"LowerBody"/null. 사용자가 그룹에 드로어블을 지정했으면 호출자가 그 그룹을 비활성(false)으로 넘긴다.</summary>
        public string Classify(Vector2 p, bool chestEnabled, bool lowerEnabled)
        {
            if (chestEnabled && Chest.HasValue && Chest.Value.Contains(p)) return Vrm.VrmBoneGroups.Chest;
            if (lowerEnabled && Lower.HasValue && Lower.Value.Contains(p)) return Vrm.VrmBoneGroups.LowerBody;
            return null;
        }

        /// <summary>진단 카드용 한 줄.</summary>
        public string Describe()
        {
            string R(Rect? x, string label) => x.HasValue
                ? label + " x[" + x.Value.xMin.ToString("F3") + ".." + x.Value.xMax.ToString("F3") + "] y[" + x.Value.yMin.ToString("F3") + ".." + x.Value.yMax.ToString("F3") + "]"
                : label + " 없음";
            return R(Chest, "가슴") + " / " + R(Lower, "아래");
        }
    }
}
