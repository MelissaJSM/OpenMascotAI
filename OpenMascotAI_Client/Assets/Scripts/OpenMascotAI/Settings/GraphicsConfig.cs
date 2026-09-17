// ──────────────────────────────────────────────────────────────────────────────
// Settings/GraphicsConfig.cs
// 그래픽 상태 값 객체 — 프리셋 에셋과 settings.json 커스텀이 같은 형태를 쓴다. 적용은 GUI/SettingsUi/GraphicsApplier.
// GraphicsPresetAsset(에셋)·GraphicsSettings.custom(저장)·GraphicsPanelController(편집)가 든다.
// EN: Value object describing the whole graphics state, shared by preset assets and the saved custom
//     config. Applied by GraphicsApplier, edited by GraphicsPanelController.
// ──────────────────────────────────────────────────────────────────────────────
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
        /// <summary>FXAA 빠른 모드.</summary>
        public bool fxaaFastMode = true;
        /// <summary>FXAA 알파 보존 — 투명 창이라 알파를 잃으면 안 된다.</summary>
        public bool fxaaKeepAlpha = true;
        public int smaaQuality = 1;             // 0 Low, 1 Medium, 2 High
        public float taaJitterSpread = 1f;      // 슬라이더 0~1 원시값 (구 저장 방식 유지)
        /// <summary>TAA 정지 블렌딩 슬라이더 원시값 0~1.</summary>
        public float taaStationaryBlending = 1f;
        /// <summary>TAA 이동 블렌딩 슬라이더 원시값 0~1.</summary>
        public float taaMotionBlending = 1f;
        /// <summary>TAA 선명도 슬라이더 원시값 0~1.</summary>
        public float taaSharpness = 1f;
        public int anisotropic = 1;             // UnityEngine.AnisotropicFiltering 0~2
        public int mipmapLimit = 1;             // QualitySettings.globalTextureMipmapLimit
        public int renderingPath = 1;           // 드롭다운 인덱스: 0 VertexLit, 1 Forward, 2 Deferred — 엔진 값은 GraphicsRules.EngineRenderingPath
        /// <summary>동적 해상도 사용.</summary>
        public bool dynamicResolution = true;

        /// <summary>얕은 복사 — 필드가 전부 값 타입이라 충분하다(프리셋 공유 인스턴스를 편집할 때 쓴다).</summary>
        public GraphicsConfig Clone() => (GraphicsConfig)MemberwiseClone();

        /// <summary>NaN이면 기본값, 아니면 0..1로 자른다.</summary>
        static float Clamp01OrDefault(float v, float def)
            => float.IsNaN(v) ? def : Mathf.Clamp01(v);

        /// <summary>로드 직후 범위 밖·NaN 값을 드롭다운/슬라이더 범위로 정화.</summary>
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
