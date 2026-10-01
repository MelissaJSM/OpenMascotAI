// ──────────────────────────────────────────────────────────────────────────────
// Capture/Sampling/PixelSampler.cs
// DesktopCapture.CaptureRegionBgrx가 준 BGRX 원본을 리얼톡 관찰용 저해상 RGBA로 최근접 샘플링하는 순수 코드(워커 스레드, 엔진 의존 없음).
// DesktopObserver가 부르고 결과를 JPG로 인코딩해 서버에 보낸다. EditMode 테스트 대상.
// EN: Pure nearest-neighbor downsampler BGRX → RGBA (bottom-up) for the RealTalk observer's low-res frames.
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Capture.Sampling
{
    /// <summary>
    /// 캡처 원본(32bpp BGRX)에서 저해상 RGBA 픽셀을 바로 뽑는 순수 샘플러(엔진 의존 없음, 워커 스레드 호출 가능).
    /// 전화면 RGBA/Color32 중간 버퍼 없이 최근접(nearest-neighbor) 샘플 지점만 읽어 채널 순서(B,G,R→R,G,B, A=255)를 바꾼다.
    ///
    /// 행 규약: 출력은 항상 Unity 텍스처 원시 데이터 순서(row 0 = 이미지 아래쪽, bottom-up)다 — 이 배열을
    /// <c>ImageConversion.EncodeArrayToJPG</c>/<c>LoadRawTextureData</c>에 넣으면 화면과 같은 방향의 이미지가 된다.
    /// 입력이 bottom-up(GDI <c>GetDIBits</c> 양수 높이)이면 행 매핑은 항등이고, top-down이면 상하를 뒤집어 맞춘다.
    /// </summary>
    public static class PixelSampler
    {
        /// <summary>
        /// 32bpp BGRA 버퍼의 알파(픽셀마다 4번째 바이트)를 255로 채운다 — 색 채널은 그대로. GDI(BI_RGB) 결과는 알파가 0이라
        /// BGRA32 텍스처로 바로 올리면(핫키 캡처, P31) 투명해진다. byteCount(4의 배수로 내려 본다)까지만 쓴다 — 재사용 버퍼가 더 커도 된다.
        /// </summary>
        /// <param name="bgra">픽셀 버퍼(B,G,R,A 순)</param>
        /// <param name="byteCount">채울 바이트 수(0 ≤ byteCount ≤ bgra.Length)</param>
        public static void FillOpaqueAlpha(byte[] bgra, int byteCount)
        {
            if (bgra == null) throw new ArgumentNullException(nameof(bgra));
            if (byteCount < 0 || byteCount > bgra.Length) throw new ArgumentOutOfRangeException(nameof(byteCount));
            for (int i = 3; i < byteCount; i += 4) bgra[i] = 255;
        }

        /// <summary>
        /// BGRX 원본을 최근접 샘플링으로 dstW×dstH RGBA(bottom-up)로 채운다.
        /// 인덱스 규칙은 기존 DesktopObserver.ResizeToLowRes와 동일: srcX = floor(x * (float)srcW / dstW), srcY = floor(y * (float)srcH / dstH)
        /// (단정도 float 곱 → floor). 따라서 같은 입력에 대해 기존 경로(전화면 Color32 변환 후 리사이즈)와 픽셀 단위로 같은 결과가 나온다.
        /// </summary>
        /// <param name="bgrx">원본 픽셀 (srcW*srcH*4 바이트 이상, B,G,R,X 순)</param>
        /// <param name="srcW">원본 가로</param>
        /// <param name="srcH">원본 세로</param>
        /// <param name="bottomUp">원본 row 0이 이미지 아래쪽이면 true(GetDIBits 양수 높이), 위쪽이면 false</param>
        /// <param name="dstW">출력 가로</param>
        /// <param name="dstH">출력 세로</param>
        /// <param name="dstRgba">출력 버퍼 (dstW*dstH*4 바이트 이상, R,G,B,A=255 순, row 0 = 아래쪽)</param>
        public static void SampleBgrxToRgba(byte[] bgrx, int srcW, int srcH, bool bottomUp, int dstW, int dstH, byte[] dstRgba)
        {
            if (bgrx == null) throw new ArgumentNullException(nameof(bgrx));
            if (dstRgba == null) throw new ArgumentNullException(nameof(dstRgba));
            if (srcW <= 0 || srcH <= 0 || dstW <= 0 || dstH <= 0) throw new ArgumentOutOfRangeException("srcW/srcH/dstW/dstH", "크기는 양수여야 합니다.");
            if (bgrx.Length < srcW * srcH * 4) throw new ArgumentException("bgrx 길이가 srcW*srcH*4보다 작습니다.", nameof(bgrx));
            if (dstRgba.Length < dstW * dstH * 4) throw new ArgumentException("dstRgba 길이가 dstW*dstH*4보다 작습니다.", nameof(dstRgba));

            float xStride = (float)srcW / dstW;
            float yStride = (float)srcH / dstH;
            int srcRowBytes = srcW * 4;

            for (int y = 0; y < dstH; y++)
            {
                int sy = (int)Math.Floor(y * yStride);
                if (sy >= srcH) sy = srcH - 1; // 부동소수 오차 방어(정상 범위에선 도달 불가)
                int srcRow = bottomUp ? sy : (srcH - 1 - sy); // 출력은 bottom-up 고정
                int srcBase = srcRow * srcRowBytes;
                int dstBase = y * dstW * 4;

                for (int x = 0; x < dstW; x++)
                {
                    int sx = (int)Math.Floor(x * xStride);
                    if (sx >= srcW) sx = srcW - 1;
                    int s = srcBase + sx * 4;
                    int d = dstBase + x * 4;
                    dstRgba[d + 0] = bgrx[s + 2]; // R
                    dstRgba[d + 1] = bgrx[s + 1]; // G
                    dstRgba[d + 2] = bgrx[s + 0]; // B
                    dstRgba[d + 3] = 255;         // A
                }
            }
        }
    }
}
