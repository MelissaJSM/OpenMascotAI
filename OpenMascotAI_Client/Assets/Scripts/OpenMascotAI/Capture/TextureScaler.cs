// ──────────────────────────────────────────────────────────────────────────────
// Capture/TextureScaler.cs
// 텍스처를 GPU에서 목표 크기로 줄여 새 Texture2D로 돌려주는 헬퍼(Graphics.Blit → RenderTexture → ReadPixels). 2배 이상 줄일 때는
// 반씩 단계적으로 줄여(2×2 평균과 같은 효과) 큰 배율에서도 글자·선이 덜 깨진다. 핫키 캡처 보관·전송본(DesktopCapture, 긴 변 1920)·
// 자비스 스크린샷(JarvisHost.Tools, 1280)·가이드 이미지(GUI/Guide/GuideDocument, 표시 높이)가 쓴다. 목표 크기 계산은 Layout/ImageFit,
// 단계 계획과 임시 RenderTexture 반환(예외 포함)은 Capture/Sampling/DownscaleChain(순수, 테스트 대상).
// EN: GPU downscale helper (progressive 2x Blit steps, then ReadPixels into a new Texture2D) shared by hotkey captures,
//     Jarvis screenshots and guide images; target sizes come from Layout/ImageFit. Main thread only.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Capture.Sampling;
using OpenMascotAI.Diagnostics;
using UnityEngine;

namespace OpenMascotAI.Capture
{
    /// <summary>GPU 축소 헬퍼 — 메인 스레드 전용. 원본은 건드리지 않고(읽기 불가 텍스처도 된다), 돌려준 텍스처의 소유·파괴는 호출자 몫.</summary>
    public static class TextureScaler
    {
        /// <summary>
        /// src를 width×height로 줄인 새 Texture2D(format, 밉맵 없음, sRGB). 목표의 2배 이상이면 반씩 줄여 가다 마지막에 목표 크기로 맞춘다 —
        /// 쌍선형 한 번에 크게 줄이면 건너뛴 텍셀이 계단·글자 깨짐으로 남는다. 반으로 줄인 크기가 목표와 같으면 같은 크기 복사는 하지 않는다.
        /// 단계 사이의 임시 RenderTexture는 복사 중 예외가 나도 모두 반환된다(DownscaleChain.Run). keepReadable=false면 CPU 사본을 버린다(표시 전용).
        /// 실패하면 null(호출자는 원본을 쓴다). 목표가 원본과 같거나 크면 축소하지 않고 null.
        /// </summary>
        public static Texture2D Downscale(Texture src, int width, int height, TextureFormat format, bool keepReadable)
        {
            if (src == null) return null;
            var steps = DownscaleChain.Plan(src.width, src.height, width, height);
            if (steps.Count == 0) return null;
            var prevActive = RenderTexture.active;
            RenderTexture result = null;
            Texture2D dst = null;
            try
            {
                result = DownscaleChain.Run(steps,
                    (w, h) =>
                    {
                        var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                        rt.filterMode = FilterMode.Bilinear;
                        return rt;
                    },
                    (from, to) => Graphics.Blit(from != null ? from : src, to),
                    RenderTexture.ReleaseTemporary);
                RenderTexture.active = result;   // 마지막 단계 = 목표 크기(DownscaleChain.Plan 규약)
                dst = new Texture2D(width, height, format, false);
                dst.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                dst.Apply(false, !keepReadable);
                return dst;
            }
            catch (System.Exception e)
            {
                if (dst != null) Object.Destroy(dst);   // ReadPixels·Apply가 던지면 반쯤 만든 텍스처가 남는다
                DebugLog.Verbose("[TextureScaler] 축소 실패: " + e.Message);
                return null;
            }
            finally
            {
                RenderTexture.active = prevActive;
                if (result != null) RenderTexture.ReleaseTemporary(result);   // 중간 단계는 Run이 반환했다(예외 때도)
            }
        }
    }
}
