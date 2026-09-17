// ──────────────────────────────────────────────────────────────────────────────
// Characters/Live2DOwnedParameters.cs
// 시선·립싱크·눈깜빡임·호흡이 매 프레임 건드리는 Live2D 파라미터 ID의 결정 규칙(매니페스트 지정 > model3 그룹 > 기본값).
// CharacterLoader.Wire(컴포넌트 부착)와 AutoGen 생성기(금지 목록)·ResolveRoleMap이 같은 답을 얻도록 한 곳에 모았다. 순수 함수.
// EN: Decides which Live2D parameter IDs the runtime systems (look-at, lip-sync, eye-blink, breathing) own —
//     manifest override > model3 group > default — so CharacterLoader.Wire and the AutoGen generators' forbidden
//     lists agree. Pure functions.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.Linq;
using Live2D.Cubism.Framework.LookAt;

namespace OpenMascotAI.Characters
{
    /// <summary>
    /// Live2D 런타임 시스템(시선·립싱크·눈깜빡임·호흡)이 <b>소유한</b> 파라미터 ID 집합 — 배선(<see cref="CharacterLoader"/>.Wire)과
    /// 자동 생성기(금지 목록)가 같은 결정을 한 곳에서 내리도록 모은 곳(스펙 §4). <see cref="CharacterLoader"/>가 같은 이름으로 위임한다.
    /// </summary>
    public static class Live2DOwnedParameters
    {
        /// <summary>매니페스트에 시선 지정이 없을 때의 기본 시선 배선 7종(파라미터 id·축·배율) — Cubism 표준 ID 기준. Wire.WireLook이 그대로 붙인다.</summary>
        internal static readonly (string id, CubismLookAxis axis, float factor)[] AutoLook =
        {
            ("ParamAngleX", CubismLookAxis.X, 30f), ("ParamAngleY", CubismLookAxis.Y, 30f),
            ("ParamBodyAngleX", CubismLookAxis.X, 10f), ("ParamBodyAngleY", CubismLookAxis.Y, 10f), ("ParamBodyAngleZ", CubismLookAxis.X, 10f),
            ("ParamEyeBallX", CubismLookAxis.X, 1f), ("ParamEyeBallY", CubismLookAxis.Y, 1f),
        };

        /// <summary>
        /// 시선 시스템이 매 프레임 값을 더하는(Additive, 2026-08-20 이전엔 Override) 파라미터 ID들 — 자동 생성기가 표정에서
        /// 이 파라미터들을 피한다(스펙 2026-08-20 §4; 표정 델타가 시선 중심을 밀어 버리므로). 모션은 Additive 덕에 시선 위에
        /// 그대로 보인다. 매니페스트 지정이 있으면 그 목록, 없으면 AutoLook 기본 7종.
        /// 주의: "선언된" 목록이라 모델에 없는 ID도 포함될 수 있다(로더는 실제 존재하는 것에만 컴포넌트를 붙인다) — 금지 목록 용도로는 무해하다.
        /// </summary>
        public static IEnumerable<string> LookOwnedParameterIds(CharacterManifest m)
            => (m != null && m.hasLookParameters)
                ? (m.lookParameters ?? new LookParameterSpec[0]).Select(s => s.id)
                : AutoLook.Select(a => a.id);

        /// <summary>
        /// 립싱크가 소유한(매 프레임 쓰는) 파라미터 ID들 — Wire의 입 배선과 같은 결정을 한 곳에서 낸다.
        /// 자동 생성기가 금지 목록에 넣는다(스펙 §4). 매니페스트 지정 > model3 LipSync 그룹 > 기본값 순.
        /// </summary>
        public static IEnumerable<string> MouthOwnedParameterIds(CharacterManifest m, Model3Info info)
            => (m != null && m.hasMouthParameters) ? (m.mouthParameters ?? new string[0])
             : (info != null && info.LipSyncIds != null && info.LipSyncIds.Length > 0) ? info.LipSyncIds
             : new[] { "ParamMouthOpenY" };

        /// <summary>
        /// 눈 깜빡임이 소유한 파라미터 ID들 — model3 EyeBlink 그룹이 있으면 그것, 없으면 SDK 기본 쌍
        /// (Wire의 폴백과 같은 결정). 자동 생성기가 금지 목록에 넣는다(스펙 §4).
        /// </summary>
        public static IEnumerable<string> BlinkOwnedParameterIds(Model3Info info)
            => (info != null && info.EyeBlinkIds != null && info.EyeBlinkIds.Length > 0)
                ? info.EyeBlinkIds
                : new[] { "ParamEyeLOpen", "ParamEyeROpen" };

        /// <summary>
        /// 하모닉 모션(호흡)이 소유한 파라미터 ID들 — Wire의 호흡 배선과 같은 결정을 한 곳에서 낸다.
        /// Override 블렌드라 모션 값을 덮어쓰므로 자동 생성기가 금지 목록에 넣는다(스펙 §4).
        /// </summary>
        public static IEnumerable<string> HarmonicOwnedParameterIds(CharacterManifest m)
            => (m != null && m.hasHarmonicParameters) ? (m.harmonicParameters ?? new string[0])
             : new[] { "ParamBreath" };

        /// <summary>
        /// 런타임이 매 프레임 값을 <b>덮어쓰거나 곱하는</b> 파라미터(깜빡임 Multiply·하모닉 Override) — 자동 생성기가
        /// 모션·표정 어디에도 쓰면 안 되는 목록이다(스펙 §4). 립싱크(<see cref="MouthOwnedParameterIds"/>)는 Wire가
        /// Additive로 배선하므로 생성물 위에 더해질 뿐 지우지 않는다 → 여기 넣지 않는다(2026-08-20 LiveroiD_A-Y01 실측:
        /// model3 LipSync 그룹에 ParamMouthForm이 들어 있어 입꼬리가 통째로 금지되고 Sad 표정이 사라졌다).
        /// 시선은 "표정에서만" 금지라 역시 여기 없다(<see cref="LookOwnedParameterIds"/>).
        /// </summary>
        public static IEnumerable<string> RuntimeOwnedParameterIds(CharacterManifest m, Model3Info info)
            => BlinkOwnedParameterIds(info)
                .Concat(HarmonicOwnedParameterIds(m));
    }
}
