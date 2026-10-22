// ──────────────────────────────────────────────────────────────────────────────
// Characters/Vrm/VrmSyntheticExpressions.cs
// 모델에 없는 표정(로딩·창피)을 VRM 표준 프리셋의 가중 합성으로 정의하는 순수 레시피 표. VrmDriver.AccumulateEmotion이 "oma:" 키를 만나면
// 성분으로 풀고, SetEmotionKey·매핑 UI가 IsUsable로 사용 가능 여부를 판정한다. EmotialController가 로딩/민감 반응에서 키를 고른다.
// EN: Recipe table for synthetic VRM expressions ("oma:loading", "oma:shy") composed from standard presets.
//     VrmDriver expands them per component; EmotialController picks the keys for loading and sensitive-touch reactions.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Characters.Vrm
{
    /// <summary>
    /// 모델이 제공하지 않는 표정을 VRM 프리셋 키의 가중 합성으로 만든다(2026-08-22, 사용자 요청 "3D에도 로딩 표정이 있어야 한다").
    /// 키 이름은 매니페스트 expressions[].file에 그대로 저장되며, 모델 키와 겹치지 않게 "oma:" 접두사를 쓴다.
    /// 드라이버(<c>VrmDriver.ApplyExpressions</c>)가 이 키를 만나면 레시피의 성분 키에 (성분 가중 × 페이드 가중)을 나눠 준다 —
    /// 모델에 없는 성분은 건너뛴다(하나도 없으면 표정 없음과 같다).
    /// </summary>
    public static class VrmSyntheticExpressions
    {
        /// <summary>로딩(생각 중) 얼굴 — 눈을 위로(lookUp), 살짝 놀란 눈썹(surprised), 입을 아주 조금 벌림(oh). 2D 생성기의 oma_loading(한쪽 눈썹 위·입 오므림)에 대응.</summary>
        public const string LoadingKey = "oma:loading";
        /// <summary>표정·모션 창 고르기 목록에 보이는 로딩 합성 표정 이름(번역 — 감정 칸 이름 '생각 중' + 자동 생성 표시, 캐릭터 앱 C8). 키(oma:loading)는 풍선.</summary>
        public static string LoadingLabel => Ui.MappingNames.AutoGenLabel(Loc.T("생각 중"));
        /// <summary>로딩 표정 레시피 — (프리셋 키, 가중치) 성분 목록.</summary>
        public static readonly (string key, float weight)[] LoadingRecipe =
        {
            ("lookUp", 0.55f), ("surprised", 0.2f), ("oh", 0.1f),
        };

        /// <summary>창피(수줍음) 얼굴 — 민감 부위 터치 반응(스펙 2026-08-28 §5). VRM 표준 프리셋만 조합.</summary>
        public const string ShyKey = "oma:shy";
        /// <summary>창피 표정 레시피 — (프리셋 키, 가중치) 성분 목록.</summary>
        public static readonly (string key, float weight)[] ShyRecipe =
        {
            ("surprised", 0.4f), ("sad", 0.3f), ("lookDown", 0.3f),
        };

        /// <summary>합성 키면 레시피를 돌려준다(true). 모델 키·빈 문자열은 false.</summary>
        public static bool TryGetRecipe(string key, out (string key, float weight)[] recipe)
        {
            if (string.Equals(key, LoadingKey, StringComparison.Ordinal)) { recipe = LoadingRecipe; return true; }
            if (string.Equals(key, ShyKey, StringComparison.Ordinal)) { recipe = ShyRecipe; return true; }
            recipe = null; return false;
        }

        /// <summary>표정 키 집합(모델 키 + 합성 키)으로 주어진 키를 쓸 수 있는가 — 합성 키는 성분이 하나라도 모델에 있으면 된다.</summary>
        public static bool IsUsable(string key, Func<string, bool> modelHasKey)
        {
            if (string.IsNullOrEmpty(key) || modelHasKey == null) return false;
            if (!TryGetRecipe(key, out var recipe)) return modelHasKey(key);
            foreach (var (k, _) in recipe) if (modelHasKey(k)) return true;
            return false;
        }
    }
}
