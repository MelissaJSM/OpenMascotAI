using Live2D.Cubism.Framework.Json;
using UnityEngine;

namespace OpenMascotAI.Characters.Motion
{
    public enum MotionCurveKind { Parameter, PartOpacity, ModelOpacity, Ignored }

    /// <summary>
    /// motion3.json 1개의 재생 데이터. AnimationClip을 만들지 않는다(빌드에서 legacy 강제 → Playables 불가).
    /// 커브 변환은 SDK CubismMotion3Json.ConvertCurveSegmentsToKeyframes 그대로 — 임포터가 만든 .fade.asset과 동일 값.
    /// Model/EyeBlink·Model/LipSync는 현재 앱에서도 AutoEyeBlinkInput/AudioMouthInput의 LateUpdate가 덮어써 무효 → Ignored.
    /// </summary>
    public sealed class MotionClipData
    {
        public string Name = "";
        public float Length;          // Meta.Duration
        public bool Loop;             // Meta.Loop
        public float FadeInTime = 1f; // Meta 미지정(-1) → 1.0 (SDK CubismFadeMotionData.CreateInstance와 동일)
        public float FadeOutTime = 1f;
        public string[] Ids = new string[0];
        public MotionCurveKind[] Kinds = new MotionCurveKind[0];
        public AnimationCurve[] Curves = new AnimationCurve[0];
        public float[] FadeIns = new float[0];   // 커브별 페이드(-1 = 미지정)
        public float[] FadeOuts = new float[0];

        public int CurveCount => Ids.Length;

        public static MotionClipData FromMotion3Json(string json, string name)
        {
            // 파싱뿐 아니라 세그먼트 변환도 던질 수 있다(잘린 배열·미지 세그먼트 타입) → 전체를 감싼다.
            try
            {
                var m = CubismMotion3Json.LoadFrom(json);
                if (m == null || m.Curves == null) return null;
                if (m.Meta.Duration <= 0f) return null;   // 길이 0 → 루프 시 elapsed % Length 가 NaN

                var clip = new MotionClipData
                {
                    Name = name ?? "",
                    Length = m.Meta.Duration,
                    Loop = m.Meta.Loop,
                    FadeInTime = m.Meta.FadeInTime < 0f ? 1f : m.Meta.FadeInTime,
                    FadeOutTime = m.Meta.FadeOutTime < 0f ? 1f : m.Meta.FadeOutTime,
                    Ids = new string[m.Curves.Length],
                    Kinds = new MotionCurveKind[m.Curves.Length],
                    Curves = new AnimationCurve[m.Curves.Length],
                    FadeIns = new float[m.Curves.Length],
                    FadeOuts = new float[m.Curves.Length],
                };
                for (int i = 0; i < m.Curves.Length; i++)
                {
                    var c = m.Curves[i];
                    clip.Ids[i] = c.Id ?? "";
                    clip.Kinds[i] = c.Target == "Parameter" ? MotionCurveKind.Parameter
                        : c.Target == "PartOpacity" ? MotionCurveKind.PartOpacity
                        : (c.Target == "Model" && c.Id == "Opacity") ? MotionCurveKind.ModelOpacity
                        : MotionCurveKind.Ignored;
                    var keys = CubismMotion3Json.ConvertCurveSegmentsToKeyframes(c.Segments ?? new float[0]);
                    clip.Curves[i] = new AnimationCurve(keys);
                    // SDK는 키가 없는 바인딩을 버린다 — 우리도 기록하지 않는다(안 그러면 파라미터를 0으로 몰아버린다).
                    if (keys.Length == 0) clip.Kinds[i] = MotionCurveKind.Ignored;
                    clip.FadeIns[i] = c.FadeInTime < 0f ? -1f : c.FadeInTime;
                    clip.FadeOuts[i] = c.FadeOutTime < 0f ? -1f : c.FadeOutTime;
                }
                return clip;
            }
            catch (System.Exception) { return null; }
        }
    }
}
