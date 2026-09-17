// ──────────────────────────────────────────────────────────────────────────────
// Characters/Motion/MotionClipData.cs
// motion3.json 하나를 재생용 데이터(커브 배열·페이드·루프)로 파싱한 결과. AnimationClip/Playables 없이 MotionPlayer가 직접 평가한다.
// CharacterLoader가 캐릭터 폴더의 클립을 읽을 때, Live2DAutoSet이 생성물을 기록 전 검증할 때 FromMotion3Json을 부른다.
// EN: Playback representation of one motion3.json — per-curve AnimationCurves, kinds, and fade settings, converted with the SDK's
//     segment parser so values match the importer. Built by CharacterLoader (character folder clips) and by Live2DAutoSet's
//     pre-write self-check; consumed by MotionPlayer.
// ──────────────────────────────────────────────────────────────────────────────
using Live2D.Cubism.Framework.Json;
using UnityEngine;

namespace OpenMascotAI.Characters.Motion
{
    /// <summary>커브가 기록하는 대상 — 파라미터 / 파츠 불투명도 / 모델 불투명도 / 무시(EyeBlink·LipSync·키 없음).</summary>
    public enum MotionCurveKind { Parameter, PartOpacity, ModelOpacity, Ignored }

    /// <summary>
    /// motion3.json 1개의 재생 데이터. AnimationClip을 만들지 않는다(빌드에서 legacy 강제 → Playables 불가).
    /// 커브 변환은 SDK CubismMotion3Json.ConvertCurveSegmentsToKeyframes 그대로 — 임포터가 만든 .fade.asset과 동일 값.
    /// Model/EyeBlink·Model/LipSync는 현재 앱에서도 AutoEyeBlinkInput/AudioMouthInput의 LateUpdate가 덮어써 무효 → Ignored.
    /// </summary>
    public sealed class MotionClipData
    {
        /// <summary>클립 이름 — 캐릭터 폴더 상대 파일명(진단·MotionEnded 식별용).</summary>
        public string Name = "";
        public float Length;          // Meta.Duration
        public bool Loop;             // Meta.Loop
        public float FadeInTime = 1f; // Meta 미지정(-1) → 1.0 (SDK CubismFadeMotionData.CreateInstance와 동일)
        public float FadeOutTime = 1f;
        /// <summary>커브별 대상 ID(파라미터/파츠 ID). Kinds·Curves·FadeIns·FadeOuts와 같은 인덱스.</summary>
        public string[] Ids = new string[0];
        /// <summary>커브별 기록 대상 종류 — Ignored는 재생 시 건너뛴다.</summary>
        public MotionCurveKind[] Kinds = new MotionCurveKind[0];
        /// <summary>커브별 키프레임(시각 초 → 값). 비루프 재생은 끝 시각 이후 마지막 키 값을 유지한다.</summary>
        public AnimationCurve[] Curves = new AnimationCurve[0];
        public float[] FadeIns = new float[0];   // 커브별 페이드(-1 = 미지정)
        public float[] FadeOuts = new float[0];

        /// <summary>커브 개수(Ids.Length).</summary>
        public int CurveCount => Ids.Length;

        /// <summary>motion3.json 본문을 파싱한다. 손상된 JSON·길이 0·세그먼트 변환 실패는 예외 대신 null — 호출자는 그 클립을 건너뛴다.</summary>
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
