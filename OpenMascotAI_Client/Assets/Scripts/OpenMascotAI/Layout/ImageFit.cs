// ──────────────────────────────────────────────────────────────────────────────
// Layout/ImageFit.cs
// 이미지를 표시 상한 안에 넣는 축소 크기 계산(비율 유지·확대 없음)과 캔버스 단위 → 화면 픽셀 환산 — 순수 함수.
// 가이드 이미지(GUI/Guide/GuideDocument, 표시 높이 260)와 핫키 캡처 보관·전송본(Capture/DesktopCapture, 긴 변 1920)이
// GPU 축소(Capture/TextureScaler) 전에 목표 크기를 정할 때 쓴다(P29·P31). EditMode 테스트 대상.
// EN: Pure downscale-to-fit size math (aspect kept, never upscales) plus canvas-unit → pixel conversion, used to size the
//     GPU downscale of guide images and hotkey captures before they are kept or uploaded.
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Layout
{
    /// <summary>표시 상한 안으로 줄일 크기. 상한이 0 이하인 축은 제한 없음. 이미 안에 들어가면 그대로(축소 불필요 = false).</summary>
    public static class ImageFit
    {
        /// <summary>
        /// width×height를 maxWidth×maxHeight 안에 들도록 비율을 지켜 줄인 크기(fitWidth×fitHeight). 줄여야 하면 true.
        /// 더 빡빡한 축 기준으로 줄이고 각 변은 최소 1px, 상한 ≤ 0인 축은 제한 없음. 원본 크기가 0 이하면 false와 원본 그대로.
        /// </summary>
        public static bool Within(int width, int height, int maxWidth, int maxHeight, out int fitWidth, out int fitHeight)
        {
            fitWidth = width; fitHeight = height;
            if (width <= 0 || height <= 0) return false;
            double scale = 1.0;
            if (maxWidth > 0 && width > maxWidth) scale = Math.Min(scale, (double)maxWidth / width);
            if (maxHeight > 0 && height > maxHeight) scale = Math.Min(scale, (double)maxHeight / height);
            if (scale >= 1.0) return false;
            fitWidth = Math.Max(1, (int)Math.Round(width * scale, MidpointRounding.AwayFromZero));
            fitHeight = Math.Max(1, (int)Math.Round(height * scale, MidpointRounding.AwayFromZero));
            if (maxWidth > 0) fitWidth = Math.Min(fitWidth, maxWidth);      // 반올림이 상한을 1px 넘기지 않게
            if (maxHeight > 0) fitHeight = Math.Min(fitHeight, maxHeight);
            return true;
        }

        /// <summary>긴 변이 maxSide를 넘으면 긴 변 = maxSide가 되게 줄인 크기(Within의 정사각 상한판). 줄여야 하면 true.</summary>
        public static bool LongSide(int width, int height, int maxSide, out int fitWidth, out int fitHeight)
            => Within(width, height, maxSide, maxSide, out fitWidth, out fitHeight);

        /// <summary>캔버스 단위 길이 → 실제 화면 픽셀(캔버스 배율을 곱해 올림). 배율이 0 이하·NaN·무한이면 1로 본다.</summary>
        public static int DisplayPixels(float canvasUnits, float canvasScale)
        {
            if (float.IsNaN(canvasScale) || float.IsInfinity(canvasScale) || canvasScale <= 0f) canvasScale = 1f;
            return Math.Max(1, (int)Math.Ceiling(canvasUnits * (double)canvasScale - 1e-4));
        }
    }
}
