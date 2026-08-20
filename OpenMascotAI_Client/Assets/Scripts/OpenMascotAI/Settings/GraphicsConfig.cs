using System;
using UnityEngine;

namespace OpenMascotAI.Settings
{
    /// <summary>
    /// 그래픽 상태 전체를 값 하나로 기술한다. 프리셋(ScriptableObject) 1개 = 이 값 1개,
    /// Custom = settings.json에 저장된 이 값 1개. 적용은 GraphicsApplier 단일 경로.
    /// 기본값은 구 GetPlayerPref의 커스텀 기본값과 동일(동작 보존).
    /// </summary>
    [Serializable]
    public class GraphicsConfig
    {
        public int qualityLevel = 3;            // Unity 품질 레벨(엔진 묶음 설정)
        public int vsync = 1;                   // 0 없음, 1 켬, 2 절반
        public int antiMode = 0;                // 0 None, 1 FXAA, 2 SMAA, 3 TAA, 4 MSAA (구 AntiListEnum 순서)
        public int msaaQuality = 1;             // 드롭다운 인덱스: 0=2x, 1=4x, 2=8x
        public bool fxaaFastMode = true;
        public bool fxaaKeepAlpha = true;
        public int smaaQuality = 1;             // 0 Low, 1 Medium, 2 High
        public float taaJitterSpread = 1f;      // 슬라이더 0~1 원시값 (구 저장 방식 유지)
        public float taaStationaryBlending = 1f;
        public float taaMotionBlending = 1f;
        public float taaSharpness = 1f;
        public int anisotropic = 1;             // UnityEngine.AnisotropicFiltering 0~2
        public int mipmapLimit = 1;             // QualitySettings.globalTextureMipmapLimit
        public int renderingPath = 1;           // 드롭다운 인덱스: 0 VertexLit, 1 Forward, 2 Deferred — 엔진 값은 GraphicsRules.EngineRenderingPath
        public bool dynamicResolution = true;

        public GraphicsConfig Clone() => (GraphicsConfig)MemberwiseClone();

        static float Clamp01OrDefault(float v, float def)
            => float.IsNaN(v) ? def : Mathf.Clamp01(v);

        public void Normalize()
        {
            qualityLevel = Mathf.Clamp(qualityLevel, 0, 5);
            vsync = Mathf.Clamp(vsync, 0, 2);
            antiMode = Mathf.Clamp(antiMode, 0, 4);
            msaaQuality = Mathf.Clamp(msaaQuality, 0, 2);
            smaaQuality = Mathf.Clamp(smaaQuality, 0, 2);
            anisotropic = Mathf.Clamp(anisotropic, 0, 2);
            mipmapLimit = Mathf.Clamp(mipmapLimit, 0, 3);
            renderingPath = Mathf.Clamp(renderingPath, 0, 2);
            taaJitterSpread = Clamp01OrDefault(taaJitterSpread, 1f);
            taaStationaryBlending = Clamp01OrDefault(taaStationaryBlending, 1f);
            taaMotionBlending = Clamp01OrDefault(taaMotionBlending, 1f);
            taaSharpness = Clamp01OrDefault(taaSharpness, 1f);
        }
    }
}
