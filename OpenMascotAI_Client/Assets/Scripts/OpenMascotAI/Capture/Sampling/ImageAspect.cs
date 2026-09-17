// ──────────────────────────────────────────────────────────────────────────────
// Capture/Sampling/ImageAspect.cs
// 캡처 텍스처의 가로/세로 비를 AspectRatioFitter용으로 계산하는 순수 함수. CaptureGalleryManager.ApplyAspect가 부른다. EditMode 테스트 대상.
// EN: Pure aspect-ratio helper for the gallery's AspectRatioFitter (degenerate sizes fall back to 1:1).
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Capture.Sampling
{
    /// <summary>
    /// 캡처 이미지의 종횡비 계산.
    ///
    /// 갤러리 썸네일과 크게보기는 고정 사각형에 텍스처를 그대로 늘려 넣고 있었다 —
    /// 어떤 비율로 찍든 찌그러지거나 늘어졌다(2026-08-26 제보). AspectRatioFitter에
    /// 이 값을 넣어 비율을 지킨다.
    ///
    /// 비정상 크기(0·음수)는 정사각으로 떨어뜨린다 — Fitter에 0이나 Infinity가 들어가면
    /// 레이아웃이 NaN으로 번져 화면에서 사라진다.
    /// </summary>
    public static class ImageAspect
    {
        /// <summary>가로/세로 비. 크기가 비정상이면 1(정사각).</summary>
        public static float Of(int width, int height)
            => width > 0 && height > 0 ? width / (float)height : 1f;
    }
}
