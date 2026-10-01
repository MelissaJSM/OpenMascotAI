// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/GraphicsApplier.cs
// GraphicsConfig를 엔진(QualitySettings·카메라·PostProcessLayer·프레임 제한)에 반영하는 유일한 경로.
// 후처리 AA를 쓰지 않으면 PostProcessLayer를 끈다(P24) — 끌 때 TAA가 남긴 카메라 투영 설정도 되돌린다.
// GraphicsPanelController.ApplyPreview가 프리셋 변경·슬라이더 드래그·로드 때마다 부르고, 인트로 씬은 프레임 페이싱(ApplyFramePacing)만 부른다.
// EN: The single place that pushes a GraphicsConfig into the engine (QualitySettings, camera, PostProcessLayer,
//     frame cap). Disables the PostProcessLayer unless a post-process AA mode is selected (restoring the camera
//     projection TAA may have left). Called by GraphicsPanelController.ApplyPreview on every preset change, slider drag and load.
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
            // 품질 레벨 전환이 수직 동기를 그 레벨 값으로 되돌리므로 그 뒤에 적용한다. 프레임 제한은 VSync 없음일 때만(구 SetFrameLimitSideBar 규칙).
            ApplyFramePacing(c, frameLimit01);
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
                // P24: 레이어는 후처리 AA(FXAA/SMAA/TAA)를 쓸 때만 켠다 — 효과가 없어도 켜져 있으면 매 프레임 전체 화면 복사 2회 + 합성 1회가
                // 돌고 투명 픽셀에 디더 노이즈를 쓴다(보고서 부록 A.3). 프리셋은 후처리 AA를 쓰지 않으므로 기본 상태에서는 꺼진다.
                bool needed = GraphicsRules.PostProcessLayerNeeded(c);
                if (ppl.enabled && !needed) RestoreCameraProjection(cam != null ? cam : ppl.GetComponent<Camera>());
                ppl.enabled = needed;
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
        }

        /// <summary>
        /// 프레임 페이싱만 적용한다 — 수직 동기와 (수직 동기 없음이면) 목표 fps. 품질 레벨·AA·카메라는 건드리지 않는다.
        /// 인트로 씬처럼 그래픽 탭 전체 적용(Apply)이 없는 곳에서도 프레임 상한을 지키게 한다(K4 검토 — 독립 실행형 기본 품질 레벨 Medium의
        /// 수직 동기가 0이라, 이게 없으면 서버 준비 대기 동안 제한 없이 그린다). Apply도 품질 레벨 전환 직후 이걸 부른다. 메인 스레드 전용.
        /// </summary>
        public static void ApplyFramePacing(GraphicsConfig c, float frameLimit01)
        {
            if (c == null) return;
            QualitySettings.vSyncCount = c.vsync;
            var fps = GraphicsRules.TargetFrameRateFor(c, frameLimit01);
            if (fps.HasValue) Application.targetFrameRate = fps.Value;
        }

        /// <summary>
        /// PostProcessLayer를 끌 때 TAA가 남긴 카메라 투영 설정을 기본으로 되돌린다 — 지터 투영 행렬(고정된 projectionMatrix)·
        /// 비지터 행렬·투명 렌더링 지터 플래그. 레이어가 꺼지면 이것을 되돌려 줄 코드(PostProcessLayer.OnPreCull)가 더는 돌지 않아,
        /// TAA를 쓰던 세션에서 끈 뒤 모니터 전환·창 크기 변경이 오면 Live2D 투영이 어긋날 수 있다(V4 검증 주의점). cam이 null이면 할 일 없음.
        /// </summary>
        static void RestoreCameraProjection(Camera cam)
        {
            if (cam == null) return;
            if (!cam.usePhysicalProperties) cam.ResetProjectionMatrix();   // 물리 카메라는 TAA가 OnPostRender에서 스스로 되돌린다(패키지 규약)
            cam.nonJitteredProjectionMatrix = cam.projectionMatrix;
            cam.useJitteredProjectionMatrixForTransparentRendering = true;   // Unity 기본값(TAA가 false로 바꿔 둔다)
        }
    }
}
