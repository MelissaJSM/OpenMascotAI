// ──────────────────────────────────────────────────────────────────────────────
// Settings/GraphicsPresetLibrary.cs
// 프리셋 에셋 목록 ScriptableObject(Resources 로드)와 선택 상태 → GraphicsConfig 해석.
// GUI/SettingsUi/GraphicsPanelController가 LoadDefault/Resolve로 쓰고, Editor/GraphicsPresetSeeder가 채운다.
// EN: Resources-loaded ScriptableObject listing the preset assets (index = presetId) and resolving the
//     active GraphicsConfig. Used by GraphicsPanelController; populated by GraphicsPresetSeeder.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using UnityEngine;

namespace OpenMascotAI.Settings
{
    /// <summary>
    /// 프리셋 에셋 목록(인덱스 = presetId 0~5). Resources.Load로 접근해 씬 수정 없이 쓴다.
    /// </summary>
    [CreateAssetMenu(fileName = "GraphicsPresetLibrary", menuName = "OpenMascotAI/Graphics Preset Library")]
    public class GraphicsPresetLibrary : ScriptableObject
    {
        /// <summary>Resources.Load 경로(확장자 없음).</summary>
        public const string ResourcesPath = "GraphicsPresetLibrary";
        /// <summary>프리셋 에셋 — 인덱스가 presetId.</summary>
        public List<GraphicsPresetAsset> presets = new List<GraphicsPresetAsset>();

        // 1회 로드 캐시
        static GraphicsPresetLibrary _cached;
        /// <summary>Resources에서 라이브러리를 1회 로드해 캐시. 에셋이 없으면 null(Resolve가 커스텀으로 폴백).</summary>
        public static GraphicsPresetLibrary LoadDefault()
        {
            if (_cached == null) _cached = Resources.Load<GraphicsPresetLibrary>(ResourcesPath);
            return _cached;
        }

        /// <summary>
        /// 선택 상태가 가리키는 config 해석 — 비커스텀=라이브러리 에셋(공유 인스턴스, 변경 금지),
        /// 커스텀=gfx.custom. 라이브러리 부재·프리셋 누락은 커스텀으로 폴백.
        /// </summary>
        public static GraphicsConfig Resolve(GraphicsPresetLibrary lib, GraphicsSettings gfx)
        {
            if (gfx.IsCustom) return gfx.custom;
            var cfg = lib != null ? lib.ConfigOf(gfx.presetId) : null;
            return cfg ?? gfx.custom;
        }

        /// <summary>presetId(0~5) 프리셋의 권장 fps(GraphicsPresetAsset.suggestedFps). 범위 밖·미설정·커스텀이면 0(프레임 제한을 건드리지 않음).</summary>
        public int SuggestedFpsOf(int presetId)
        {
            if (presetId < 0 || presetId >= presets.Count) return 0;
            var asset = presets[presetId];
            return asset != null ? Mathf.Max(0, asset.suggestedFps) : 0;
        }

        /// <summary>presetId(0~5)의 config. 범위 밖·미설정이면 null.
        /// 반환값은 에셋의 공유 인스턴스다 — 절대 변경하지 말 것(변경 필요 시 .Clone()).</summary>
        public GraphicsConfig ConfigOf(int presetId)
        {
            if (presetId < 0 || presetId >= presets.Count) return null;
            var asset = presets[presetId];
            return asset != null ? asset.config : null;
        }
    }
}
