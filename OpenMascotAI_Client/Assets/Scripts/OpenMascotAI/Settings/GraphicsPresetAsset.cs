// ──────────────────────────────────────────────────────────────────────────────
// Settings/GraphicsPresetAsset.cs
// 그래픽 프리셋 ScriptableObject — GraphicsConfig 1개 + 표시 이름. GraphicsPresetLibrary가 presetId 순으로 든다.
// Editor/GraphicsPresetSeeder가 초기 에셋을 만든다.
// EN: ScriptableObject holding one GraphicsConfig plus its dropdown name; collected by GraphicsPresetLibrary
//     and seeded by the editor's GraphicsPresetSeeder.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.Settings
{
    /// <summary>그래픽 프리셋 1개 = 에셋 1개. 값 수정은 인스펙터에서(코드 빌드 불필요).</summary>
    [CreateAssetMenu(fileName = "GraphicsPreset", menuName = "OpenMascotAI/Graphics Preset")]
    public class GraphicsPresetAsset : ScriptableObject
    {
        /// <summary>설정 드롭다운에 보이는 프리셋 이름.</summary>
        [Tooltip("설정 드롭다운에 보이는 이름")]
        public string displayName;
        /// <summary>이 프리셋의 그래픽 값(공유 인스턴스 — 런타임에서 변경 금지).</summary>
        public GraphicsConfig config = new GraphicsConfig();
    }
}
