// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/GraphicsApplier.cs
// GraphicsConfig를 엔진(QualitySettings·카메라·PostProcessLayer·프레임 제한)에 반영하는 유일한 경로.
// GraphicsPanelController.ApplyPreview가 프리셋 변경·슬라이더 드래그·로드 때마다 부른다.
// EN: The single place that pushes a GraphicsConfig into the engine (QualitySettings, camera, PostProcessLayer,
//     frame cap). Called by GraphicsPanelController.ApplyPreview on every preset change, slider drag and load.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;
using OpenMascotAI.Settings;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>
    /// GraphicsConfig → 엔진 반영의 유일한 경로.
    /// 구 DropdownManager/ToggleManager/SideBarManager에 흩어져 있던 적용 코드 집약.
    /// </summary>
    public static class GraphicsApplier
    {
        /// <summary>설정값을 엔진에 적용한다. cam/ppl이 null이면 그 부분만 건너뛴다. frameLimit01은 0~1 슬라이더 값(GraphicsRules.TargetFps가 fps로 환산). 메인 스레드 전용.</summary>
        public static void Apply(GraphicsConfig c, float frameLimit01, Camera cam, PostProcessLayer ppl)
        {
            if (c == null) return;

            // 리뷰 I6: 슬라이더 드래그처럼 매 프레임 들어오는 호출에서 무거운 항목(품질 레벨 전환·
            // 이방성·밉맵)은 값이 실제로 바뀔 때만 건드린다. vsync/antiAliasing 등은 경량이라 그대로.
            if (QualitySettings.GetQualityLevel() != c.qualityLevel)
                QualitySettings.SetQualityLevel(c.qualityLevel, false);
            QualitySettings.vSyncCount = c.vsync;
            if (QualitySettings.anisotropicFiltering != (AnisotropicFiltering)c.anisotropic)
                QualitySettings.anisotropicFiltering = (AnisotropicFiltering)c.anisotropic;
            if (QualitySettings.globalTextureMipmapLimit != c.mipmapLimit)
                QualitySettings.globalTextureMipmapLimit = c.mipmapLimit;
            QualitySettings.antiAliasing = GraphicsRules.EngineMsaa(c);

            if (cam != null)
            {
                cam.renderingPath = (RenderingPath)GraphicsRules.EngineRenderingPath(c.renderingPath);   // 2(디퍼드)→DeferredShading(3)
                cam.allowMSAA = GraphicsRules.IsMsaa(c.antiMode);
                cam.allowDynamicResolution = c.dynamicResolution;
            }

            if (ppl != null)
            {
                ppl.antialiasingMode = (PostProcessLayer.Antialiasing)GraphicsRules.PostProcessAaMode(c);
                var fxaa = ppl.fastApproximateAntialiasing;
                if (fxaa != null)
                {
                    fxaa.fastMode = c.fxaaFastMode;
                    fxaa.keepAlpha = c.fxaaKeepAlpha;
                }
                if (ppl.subpixelMorphologicalAntialiasing != null)
                    ppl.subpixelMorphologicalAntialiasing.quality =
                        (SubpixelMorphologicalAntialiasing.Quality)c.smaaQuality;
                var taa = ppl.temporalAntialiasing;
                if (taa != null)
                {
                    taa.jitterSpread = c.taaJitterSpread;
                    taa.stationaryBlending = c.taaStationaryBlending;
                    taa.motionBlending = c.taaMotionBlending;
                    taa.sharpness = c.taaSharpness;
                }
            }

            // 프레임 제한 — VSync 없음일 때만 (구 SetFrameLimitSideBar 규칙)
            if (GraphicsRules.FrameLimitActive(c.vsync))
                Application.targetFrameRate = GraphicsRules.TargetFps(frameLimit01);
        }
    }
}
