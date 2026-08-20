using UnityEngine;

namespace ProjectLucia.Settings
{
    /// <summary>그래픽 프리셋 1개 = 에셋 1개. 값 수정은 인스펙터에서(코드 빌드 불필요).</summary>
    [CreateAssetMenu(fileName = "GraphicsPreset", menuName = "ProjectLucia/Graphics Preset")]
    public class GraphicsPresetAsset : ScriptableObject
    {
        [Tooltip("설정 드롭다운에 보이는 이름")]
        public string displayName;
        public GraphicsConfig config = new GraphicsConfig();
    }
}
