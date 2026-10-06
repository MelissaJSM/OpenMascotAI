// ──────────────────────────────────────────────────────────────────────────────
// Characters/AutoGen/Live2DFaceAnchor.cs
// Live2D 얼굴 앵커(눈·입) 탐지의 순수 규칙 — 어떤 파라미터를 흔들어 볼지, 움직인 드로어블 중 무엇을 눈으로 볼지.
// model3의 깜빡임·립싱크 그룹을 그대로 믿으면 틀리는 모델이 있다(작가가 자동 깜빡임 타이머로 꼬리를 흔들려고 꼬리 파라미터를
// 깜빡임 그룹에 넣거나, 입 모양 파라미터가 눈썹을 같이 움직이는 경우). 로더(CharacterLoader.Sensitive)가 프로브 결과를 여기에 넘긴다.
// EN: Pure rules for locating the Live2D face anchor (eyes, mouth): which parameters to probe and which moved
//     drawables count as the eyes. Guards against model3 EyeBlink/LipSync groups that also drive unrelated parts
//     (tails wagging on the blink timer, brows following the mouth shape). Fed by CharacterLoader.Sensitive.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using UnityEngine;

namespace OpenMascotAI.Characters.AutoGen
{
    /// <summary>얼굴 앵커 탐지 규칙(순수·결정적). 좌표는 드로어블 정점(모델 로컬) 단위.</summary>
    public static class Live2DFaceAnchor
    {
        /// <summary>무리의 가운데 높이보다 이 배수 넘게 큰 드로어블은 그 무리(눈)의 부품이 아니다.
        /// 실측(2026-10-06): 눈 부품끼리는 최대 2.2배(Lucia 1.75·hiyori 1.4·LiveroiD 2.2), 섞여 든 꼬리는 9.3배.</summary>
        public const float OutlierHeightFactor = 4f;
        /// <summary>무리의 가운데 y에서 (가운데 높이 × 이 배수) 넘게 떨어진 드로어블은 그 무리의 부품이 아니다.
        /// 실측: 눈 부품끼리는 최대 1.5배, 꼬리는 9배.</summary>
        public const float OutlierOffsetFactor = 4f;
        /// <summary>이 개수보다 적으면 가운데값을 믿을 수 없어 이상치를 고르지 않는다.</summary>
        public const int OutlierMinCount = 3;
        /// <summary>깜빡임으로 찾은 영역이 눈동자 영역보다 이 배수 넘게 크면(세로) 눈 말고 다른 것이 섞였다. 실측: 정상 1.0~1.3배, 꼬리가 섞이면 11배.</summary>
        public const float EyeBallHeightFactor = 3f;

        // 표준 ID(Live2DParamResolver.Norm 정규화 뒤 비교 — 구형 PARAM_EYE_L_OPEN 표기도 같은 키가 된다).
        static readonly string[] StandardEyeOpen = { "parameyelopen", "parameyeropen" };
        static readonly string[] StandardMouthOpen = { "parammouthopeny" };

        /// <summary>
        /// 눈을 찾으려고 흔들 파라미터 — 깜빡임 그룹에 표준 눈 뜨기 ID(ParamEyeLOpen·ParamEyeROpen, 구형 PARAM_EYE_L_OPEN 표기 포함)가
        /// 있으면 그것만, 없으면 그룹 전체. 순서는 입력 그대로.
        /// </summary>
        public static List<string> EyeProbeIds(IEnumerable<string> blinkIds) => PreferStandard(blinkIds, StandardEyeOpen);

        /// <summary>입을 찾으려고 흔들 파라미터 — 표준 입 벌리기 ID(ParamMouthOpenY)가 있으면 그것만, 없으면 전체.</summary>
        public static List<string> MouthProbeIds(IEnumerable<string> mouthIds) => PreferStandard(mouthIds, StandardMouthOpen);

        /// <summary>ids 가운데 표준 ID가 하나라도 있으면 표준 ID만, 없으면 전부(빈 문자열은 버린다).</summary>
        static List<string> PreferStandard(IEnumerable<string> ids, string[] standard)
        {
            var all = new List<string>(); var preferred = new List<string>();
            if (ids != null)
                foreach (var id in ids)
                {
                    if (string.IsNullOrEmpty(id)) continue;
                    all.Add(id);
                    if (Array.IndexOf(standard, Live2DParamResolver.Norm(id)) >= 0) preferred.Add(id);
                }
            return preferred.Count > 0 ? preferred : all;
        }

        /// <summary>사각형들을 덮는 최소 사각형. 비어 있으면 false.</summary>
        public static bool TryUnion(IReadOnlyList<Rect> rects, out Rect union)
        {
            union = default;
            if (rects == null || rects.Count == 0) return false;
            union = rects[0];
            for (int i = 1; i < rects.Count; i++) union = Union(union, rects[i]);
            return true;
        }

        /// <summary>
        /// 이상치를 뺀 합집합 — 무리보다 훨씬 크거나(<see cref="OutlierHeightFactor"/>) 세로로 동떨어진(<see cref="OutlierOffsetFactor"/>)
        /// 사각형을 버린다. 좌우로 갈라진 두 무리(왼눈·오른눈)는 그대로 둔다(가로 위치는 보지 않는다). dropped = 버린 개수.
        /// </summary>
        public static bool TryRobustUnion(IReadOnlyList<Rect> rects, out Rect union, out int dropped)
        {
            union = default; dropped = 0;
            if (rects == null || rects.Count == 0) return false;
            if (rects.Count < OutlierMinCount) return TryUnion(rects, out union);

            var heights = new float[rects.Count]; var centers = new float[rects.Count];
            for (int i = 0; i < rects.Count; i++) { heights[i] = rects[i].height; centers[i] = rects[i].center.y; }
            Array.Sort(heights); Array.Sort(centers);
            float midHeight = heights[heights.Length / 2], midY = centers[centers.Length / 2];
            if (midHeight <= 0f) return TryUnion(rects, out union);

            bool any = false;
            foreach (var r in rects)
            {
                if (r.height > OutlierHeightFactor * midHeight || Mathf.Abs(r.center.y - midY) > OutlierOffsetFactor * midHeight) { dropped++; continue; }
                union = any ? Union(union, r) : r;
                any = true;
            }
            if (any) return true;
            dropped = 0;   // 전부 버려지는 모양이면 판단을 믿을 수 없다 — 그대로 합친다
            return TryUnion(rects, out union);
        }

        /// <summary>
        /// 깜빡임으로 찾은 눈과 눈동자(시선) 파라미터로 찾은 눈을 맞춰 본다 — 눈동자는 눈 안에 있다.
        /// 둘이 어긋나면(중심이 눈동자 높이 넘게 벗어나거나 <see cref="EyeBallHeightFactor"/>배 넘게 크면) 눈동자 쪽을 쓴다.
        /// 한쪽만 있으면 그쪽, 둘 다 없으면 null. usedEyeBall = 눈동자 쪽을 골랐는가.
        /// </summary>
        public static Rect? ResolveEyes(Rect? fromBlink, Rect? fromEyeBall, out bool usedEyeBall)
        {
            usedEyeBall = false;
            if (!fromEyeBall.HasValue || fromEyeBall.Value.height <= 0f) return fromBlink;
            if (fromBlink.HasValue)
            {
                var blink = fromBlink.Value; var ball = fromEyeBall.Value;
                bool agrees = Mathf.Abs(blink.center.y - ball.center.y) <= ball.height
                              && blink.height <= EyeBallHeightFactor * ball.height;
                if (agrees) return fromBlink;
            }
            usedEyeBall = true;
            return fromEyeBall;
        }

        /// <summary>두 사각형을 덮는 최소 사각형.</summary>
        static Rect Union(Rect a, Rect b)
            => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
    }
}
