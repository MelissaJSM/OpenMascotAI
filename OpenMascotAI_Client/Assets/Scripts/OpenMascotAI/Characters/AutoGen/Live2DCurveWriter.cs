// ──────────────────────────────────────────────────────────────────────────────
// Characters/AutoGen/Live2DCurveWriter.cs
// Live2D 자동 생성기의 저수준 저작 도우미(순수): 범위 비율 f → 파라미터 값(Level), 키 목록 → 단조 베지어 세그먼트(ToSegments),
// motion3/exp3 JSON 직렬화(MotionJson/ExpressionJson). Live2DMotionCatalog가 클립·표정마다 부르고 CubismMotionDriver도 Level을 쓴다.
// EN: Pure authoring helpers for the Live2D auto-generator — range-ratio to value mapping, monotone Hermite→Bezier segments,
//     and motion3/exp3 JSON serialization via the SDK DTOs. Used by Live2DMotionCatalog (and Level by CubismMotionDriver).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using Live2D.Cubism.Framework.Json;
using UnityEngine;

namespace OpenMascotAI.Characters.AutoGen
{
    /// <summary>
    /// exp3/motion3 JSON 저작 도우미(순수). SDK DTO(CubismExp3Json/CubismMotion3Json)를 직접 만들어
    /// JsonUtility.ToJson으로 직렬화한다 — 소비자(LoadFrom)도 JsonUtility라 스키마가 어긋날 수 없다.
    /// </summary>
    public static class Live2DCurveWriter
    {
        /// <summary>생성 motion3의 Meta.Fps — 키 시각은 초 단위 실수라 재생에는 영향이 없고, SDK 메타 필수값으로만 쓴다.</summary>
        public const float Fps = 30f;

        /// <summary>
        /// Default 중심 범위 비율 f(−1..+1) → 실제 파라미터 값. f=+1이면 Max, f=−1이면 Min, 0이면 Default.
        /// 진폭을 절대값이 아니라 모델 범위 비율로 정해 "안 보이는 모션"을 원천 차단한다(스펙 §5). 항상 클램프.
        /// </summary>
        public static float Level(Live2DParamDescriptor p, float f)
        {
            float v = f >= 0f ? p.Default + f * (p.Max - p.Default) : p.Default + f * (p.Default - p.Min);
            return Mathf.Clamp(v, p.Min, p.Max);
        }

        /// <summary>
        /// (시각, 값) 키 목록(오름차순, 2개 이상) → motion3 Segments 배열(제한 베지어, 식별자 1).
        /// 접선은 <b>단조 3차 에르미트(Fritsch–Carlson)</b>로 잡는다 — 키 사이 값이 두 키 값 사이를 벗어나지 않으므로
        /// 키가 곧 극값이다(저작한 진폭 f가 그대로 나오고, 키를 넘는 오버슈트가 없다). 양끝 접선은 0: 클립은 정지에서
        /// 출발해 정지로 돌아오고(EmotialController는 loop:false로 재생), 루프로 틀어도 이음매가 C1이다.
        /// 제한 |m| ≤ 3·min(이웃 기울기) 덕에 제어점이 항상 두 키 값 사이에 있어 [min,max] 클램프는 키가 범위 안이면
        /// 절대 걸리지 않는다(범위 밖 키에 대한 안전망으로만 남긴다).
        /// 이전 Catmull-Rom 구현은 이웃이 비대칭인 키(움찔 −0.5 등)를 지나 더 깊게 파이고 한쪽 기울기로 출발해 "툭" 튀었다.
        /// </summary>
        public static float[] ToSegments(IReadOnlyList<Vector2> keys, float min, float max)
        {
            if (keys == null || keys.Count < 2) throw new ArgumentException("키가 2개 이상이어야 한다");
            int n = keys.Count;

            // 1) 구간 기울기
            var d = new float[n - 1];
            for (int i = 0; i < n - 1; i++)
            {
                float dt = keys[i + 1].x - keys[i].x;
                if (dt <= 0f) throw new ArgumentException("키 시각은 오름차순이어야 한다");
                d[i] = (keys[i + 1].y - keys[i].y) / dt;
            }

            // 2) 키 접선 — 양끝 0, 극값(이웃 기울기 부호 반전)·평탄 이웃 0, 그 외 평균을 3·min으로 제한(단조 보장 조건)
            var m = new float[n];
            for (int i = 1; i < n - 1; i++)
            {
                if (d[i - 1] == 0f || d[i] == 0f || (d[i - 1] > 0f) != (d[i] > 0f)) continue;
                float lim = 3f * Mathf.Min(Mathf.Abs(d[i - 1]), Mathf.Abs(d[i]));
                m[i] = Mathf.Clamp(0.5f * (d[i - 1] + d[i]), -lim, lim);
            }

            // 3) 에르미트 → 베지어(제어점 = 키 ± 접선·dt/3). SDK ParseBezierSegment가 같은 식으로 접선을 되읽는다.
            var s = new List<float>(2 + 7 * (n - 1)) { keys[0].x, Mathf.Clamp(keys[0].y, min, max) };
            for (int i = 1; i < n; i++)
            {
                var p1 = keys[i - 1]; var p2 = keys[i];
                float dt = p2.x - p1.x;
                s.Add(1f);   // 베지어 세그먼트 식별자
                s.Add(p1.x + dt / 3f); s.Add(Mathf.Clamp(p1.y + m[i - 1] * dt / 3f, min, max));
                s.Add(p2.x - dt / 3f); s.Add(Mathf.Clamp(p2.y - m[i] * dt / 3f, min, max));
                s.Add(p2.x); s.Add(Mathf.Clamp(p2.y, min, max));
            }
            return s.ToArray();
        }

        /// <summary>
        /// CubismMotion3Json 미러 — SDK 클래스는 생성자가 private(LoadFrom 팩토리 전용)라 직접 new할 수 없다.
        /// 필드명·타입을 그대로 복제해 JsonUtility.ToJson 결과가 SDK와 동일한 JSON이 되게 한다.
        /// (역직렬화 쪽 JsonUtility.FromJson은 생성자를 거치지 않으므로 LoadFrom은 영향받지 않는다.)
        /// </summary>
        [Serializable]
        sealed class MotionJsonRoot
        {
            /// <summary>motion3 스키마 버전 — 항상 3.</summary>
            public int Version;
            /// <summary>길이·Fps·루프·페이드·개수 집계.</summary>
            public CubismMotion3Json.SerializableMeta Meta;
            /// <summary>파라미터 커브(Target "Parameter") 배열.</summary>
            public CubismMotion3Json.SerializableCurve[] Curves;
            /// <summary>사용자 데이터 — 생성기는 쓰지 않아 빈 배열.</summary>
            public CubismMotion3Json.SerializableUserData[] UserData;
        }

        /// <summary>motion3.json 본문. 커브별 페이드는 미지정(-1) — Meta 페이드만 쓴다.</summary>
        public static string MotionJson(float duration, bool loop, float fade, IReadOnlyList<(string id, float[] segments)> curves)
        {
            if (duration <= 0f) throw new ArgumentException("duration은 0보다 커야 한다 — MotionClipData가 0 이하를 거부한다");
            if (curves == null) throw new ArgumentNullException(nameof(curves));
            int totalSegments = 0, totalPoints = 0;
            var arr = new CubismMotion3Json.SerializableCurve[curves.Count];
            for (int i = 0; i < curves.Count; i++)
            {
                var (id, seg) = curves[i];
                if (seg == null || seg.Length < 9 || (seg.Length - 2) % 7 != 0)
                    throw new ArgumentException("ToSegments가 만든 베지어 전용 배열이어야 한다: " + id);
                int segCount = (seg.Length - 2) / 7;   // 베지어만 쓰므로 세그먼트당 7값(식별자1 + 점3×2)
                totalSegments += segCount;
                totalPoints += 1 + segCount * 3;
                arr[i] = new CubismMotion3Json.SerializableCurve
                { Target = "Parameter", Id = id, Segments = seg, FadeInTime = -1f, FadeOutTime = -1f };
            }
            var m = new MotionJsonRoot
            {
                Version = 3,
                Meta = new CubismMotion3Json.SerializableMeta
                {
                    Duration = duration, Fps = Fps, Loop = loop, AreBeziersRestricted = true,
                    CurveCount = curves.Count, TotalSegmentCount = totalSegments, TotalPointCount = totalPoints,
                    UserDataCount = 0, TotalUserDataSize = 0, FadeInTime = fade, FadeOutTime = fade,
                },
                Curves = arr,
                UserData = new CubismMotion3Json.SerializableUserData[0],
            };
            return JsonUtility.ToJson(m);
        }

        /// <summary>
        /// exp3.json 본문 — 전부 Add 블렌드(값 = 목표 − Default 델타), 페이드 0.5초.
        /// 스펙 §5 초안은 0..1 파라미터에 Overwrite를 적었지만 델타 기반 Add로 통일했다(2026-08-20 리뷰 비준):
        /// 델타라 모션·다른 입력과 합성돼도 기준선을 밀어 올릴 뿐이고 상한은 런타임 클램프가 지킨다.
        /// 스펙 §5도 같은 문구로 정정됨.
        /// </summary>
        public static string ExpressionJson(IReadOnlyList<(string id, float addValue)> parameters)
        {
            if (parameters == null) throw new ArgumentNullException(nameof(parameters));
            var e = new CubismExp3Json
            {
                Type = "Live2D Expression",
                FadeInTime = 0.5f,
                FadeOutTime = 0.5f,
                Parameters = parameters
                    .Select(p => new CubismExp3Json.SerializableExpressionParameter { Id = p.id, Value = p.addValue, Blend = "Add" })
                    .ToArray(),
            };
            return JsonUtility.ToJson(e);
        }
    }
}
