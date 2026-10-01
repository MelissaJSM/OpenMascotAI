// ──────────────────────────────────────────────────────────────────────────────
// Settings/GraphicsPresetAsset.cs
// 그래픽 프리셋 ScriptableObject — GraphicsConfig 1개 + 표시 이름 + 고를 때 옮길 권장 fps. GraphicsPresetLibrary가 presetId 순으로 든다.
// Editor/GraphicsPresetSeeder가 초기 에셋을 만든다.
// EN: ScriptableObject holding one GraphicsConfig, its dropdown name and the suggested frame cap applied when picked;
//     collected by GraphicsPresetLibrary and seeded by the editor's GraphicsPresetSeeder.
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
        /// <summary>
        /// 사용자가 이 프리셋을 고를 때 프레임 제한 슬라이더를 옮길 fps — 0이면 건드리지 않는다(결정 G2, P22).
        /// 저사양 프리셋은 수직 동기를 끄고 이 값으로 프레임을 묶는다 — 수직 동기 1·2는 144Hz 모니터에서 144·72fps가 되어 High보다 더 많이 그렸다.
        /// 로드(저장값 복원)에는 적용하지 않는다(GraphicsPanelController.OnPresetChanged만) — 예외는 업데이트 전 저사양 프리셋에 남은 구 기본 111fps의
        /// 일회 이관(FrameLimitMigrationRules, K11)으로, 고를 때와 같은 이 값으로 옮긴다.
        /// </summary>
        [Tooltip("프리셋을 고를 때 프레임 제한 슬라이더를 이 fps로 옮긴다. 0 = 그대로 둔다")]
        public int suggestedFps;
    }
}
