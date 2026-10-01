using System;
using NUnit.Framework;
using OpenMascotAI.Capture.Sampling;

namespace OpenMascotAI.Capture.Sampling.Tests
{
    public class PixelSamplerTests
    {
        /// <summary>(b,g,r) 튜플 나열 → BGRX 바이트 배열(X=0).</summary>
        static byte[] Bgrx(params (byte b, byte g, byte r)[] px)
        {
            var a = new byte[px.Length * 4];
            for (int i = 0; i < px.Length; i++) { a[i * 4] = px[i].b; a[i * 4 + 1] = px[i].g; a[i * 4 + 2] = px[i].r; a[i * 4 + 3] = 0; }
            return a;
        }

        [Test]
        public void ChannelOrder_BgrxToRgba_AlphaIs255()
        {
            // 1×1: B=10,G=20,R=30 → R,G,B,255
            var src = Bgrx((10, 20, 30));
            var dst = new byte[4];
            PixelSampler.SampleBgrxToRgba(src, 1, 1, true, 1, 1, dst);
            Assert.That(dst, Is.EqualTo(new byte[] { 30, 20, 10, 255 }));
        }

        [Test]
        public void Nearest_2x2To1x1_TakesArrayOrigin_FloorRule()
        {
            // floor(0 * 2) = 0 → 원본 배열 row 0, col 0 픽셀(bottom-up 입력이면 화면 왼쪽 아래)
            var src = Bgrx((1, 1, 1), (2, 2, 2),   // row 0
                           (3, 3, 3), (4, 4, 4));  // row 1
            var dst = new byte[4];
            PixelSampler.SampleBgrxToRgba(src, 2, 2, true, 1, 1, dst);
            Assert.That(dst, Is.EqualTo(new byte[] { 1, 1, 1, 255 }));
        }

        [Test]
        public void BottomUpInput_RowOrderIsIdentity_MatchesLegacyResize()
        {
            // 2×2 → 2×2 항등: row 0 = (A,B), row 1 = (C,D) 그대로(기존 ResizeToLowRes와 같은 규칙 = 뒤집지 않음)
            var src = Bgrx((0, 0, 0xA0), (0, 0, 0xB0),
                           (0, 0, 0xC0), (0, 0, 0xD0));
            var dst = new byte[16];
            PixelSampler.SampleBgrxToRgba(src, 2, 2, true, 2, 2, dst);
            Assert.That(dst[0], Is.EqualTo(0xA0)); Assert.That(dst[4], Is.EqualTo(0xB0));
            Assert.That(dst[8], Is.EqualTo(0xC0)); Assert.That(dst[12], Is.EqualTo(0xD0));
        }

        [Test]
        public void TopDownInput_IsFlippedToBottomUpOutput()
        {
            // 입력 row 0 = 위쪽(A,B)이면 출력 row 0(아래쪽)에는 입력의 마지막 행(C,D)이 온다
            var src = Bgrx((0, 0, 0xA0), (0, 0, 0xB0),
                           (0, 0, 0xC0), (0, 0, 0xD0));
            var dst = new byte[16];
            PixelSampler.SampleBgrxToRgba(src, 2, 2, false, 2, 2, dst);
            Assert.That(dst[0], Is.EqualTo(0xC0)); Assert.That(dst[4], Is.EqualTo(0xD0));
            Assert.That(dst[8], Is.EqualTo(0xA0)); Assert.That(dst[12], Is.EqualTo(0xB0));
        }

        [Test]
        public void Downscale_4x4To2x2_SamplesEvenIndices()
        {
            // xStride = yStride = 2 → 원본 (0,0),(2,0),(0,2),(2,2)
            var px = new (byte, byte, byte)[16];
            for (int i = 0; i < 16; i++) px[i] = (0, 0, (byte)i); // R = 선형 인덱스
            var src = Bgrx(px);
            var dst = new byte[16];
            PixelSampler.SampleBgrxToRgba(src, 4, 4, true, 2, 2, dst);
            Assert.That(dst[0], Is.EqualTo(0));  Assert.That(dst[4], Is.EqualTo(2));
            Assert.That(dst[8], Is.EqualTo(8));  Assert.That(dst[12], Is.EqualTo(10));
        }

        [Test]
        public void IdenticalToLegacyIndexRule_NonIntegerStride()
        {
            // 기존 ResizeToLowRes 인덱스 규칙(Mathf.FloorToInt(x * (float)srcW/targetW))을 그대로 재현해 전 픽셀 비교
            const int srcW = 19, srcH = 11, dstW = 7, dstH = 4;
            var rnd = new Random(1234);
            var src = new byte[srcW * srcH * 4]; rnd.NextBytes(src);
            var dst = new byte[dstW * dstH * 4];
            PixelSampler.SampleBgrxToRgba(src, srcW, srcH, true, dstW, dstH, dst);

            float xStride = (float)srcW / dstW, yStride = (float)srcH / dstH;
            for (int y = 0; y < dstH; y++)
            for (int x = 0; x < dstW; x++)
            {
                int px = (int)Math.Floor(x * xStride), py = (int)Math.Floor(y * yStride);
                int s = (py * srcW + px) * 4, d = (y * dstW + x) * 4;
                Assert.That(dst[d], Is.EqualTo(src[s + 2]), "R at " + x + "," + y);
                Assert.That(dst[d + 1], Is.EqualTo(src[s + 1]), "G at " + x + "," + y);
                Assert.That(dst[d + 2], Is.EqualTo(src[s]), "B at " + x + "," + y);
                Assert.That(dst[d + 3], Is.EqualTo(255), "A at " + x + "," + y);
            }
        }

        [Test]
        public void FillOpaqueAlpha_SetsOnlyEveryFourthByte()
        {
            // P31: GDI 결과(BI_RGB 32bpp)는 알파가 0 — BGRA32로 바로 올리기 전에 알파만 채운다(색 채널은 그대로).
            var px = Bgrx((10, 20, 30), (40, 50, 60));
            PixelSampler.FillOpaqueAlpha(px, px.Length);
            Assert.That(px, Is.EqualTo(new byte[] { 10, 20, 30, 255, 40, 50, 60, 255 }));
        }

        [Test]
        public void FillOpaqueAlpha_StopsAtByteCount()
        {
            // 재사용 버퍼가 이번 캡처보다 크면 앞부분만 쓴다.
            var px = Bgrx((1, 2, 3), (4, 5, 6));
            PixelSampler.FillOpaqueAlpha(px, 4);
            Assert.That(px, Is.EqualTo(new byte[] { 1, 2, 3, 255, 4, 5, 6, 0 }));
        }

        [Test]
        public void GdiBuffer_UploadedAsBgra32_KeepsScreenColors_AndEncodesToJpg()
        {
            // P31: 핫키 캡처는 GDI 32bpp(B,G,R,X — 알파 0)를 채널 변환 없이 BGRA32 텍스처로 올리고 알파만 채운다.
            // 채널 순서가 화면 색 그대로인지, 긴 변 1920 이하라 축소 없이 갤러리에 들어간 BGRA32 텍스처를 업로드 경로(EncodeToJPG)가 인코딩하는지 확인한다.
            const int n = 8;
            var px = new byte[n * n * 4];
            for (int i = 0; i < n * n; i++) { px[i * 4] = 200; px[i * 4 + 1] = 100; px[i * 4 + 2] = 30; px[i * 4 + 3] = 0; }   // B=200 G=100 R=30, 알파 0(GDI)
            PixelSampler.FillOpaqueAlpha(px, px.Length);
            var tex = new UnityEngine.Texture2D(n, n, UnityEngine.TextureFormat.BGRA32, false);
            UnityEngine.Texture2D back = null;
            try
            {
                tex.LoadRawTextureData(px);
                tex.Apply(false, false);
                UnityEngine.Color32 c = tex.GetPixel(3, 3);
                Assert.AreEqual(30, c.r); Assert.AreEqual(100, c.g); Assert.AreEqual(200, c.b); Assert.AreEqual(255, c.a);
                var jpg = UnityEngine.ImageConversion.EncodeToJPG(tex);
                Assert.IsNotNull(jpg);
                Assert.Greater(jpg.Length, 0);
                back = new UnityEngine.Texture2D(2, 2);
                Assert.IsTrue(UnityEngine.ImageConversion.LoadImage(back, jpg));
                UnityEngine.Color32 d = back.GetPixel(3, 3);
                Assert.That(Math.Abs(d.r - 30), Is.LessThanOrEqualTo(8), "R");
                Assert.That(Math.Abs(d.g - 100), Is.LessThanOrEqualTo(8), "G");
                Assert.That(Math.Abs(d.b - 200), Is.LessThanOrEqualTo(8), "B");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
                if (back != null) UnityEngine.Object.DestroyImmediate(back);
            }
        }

        [Test]
        public void FillOpaqueAlpha_RejectsBadArguments()
        {
            Assert.Throws<ArgumentNullException>(() => PixelSampler.FillOpaqueAlpha(null, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => PixelSampler.FillOpaqueAlpha(new byte[4], 8));
            Assert.Throws<ArgumentOutOfRangeException>(() => PixelSampler.FillOpaqueAlpha(new byte[4], -1));
        }

        [Test]
        public void TooSmallBuffers_Throw()
        {
            Assert.Throws<ArgumentException>(() => PixelSampler.SampleBgrxToRgba(new byte[4], 2, 2, true, 1, 1, new byte[4]));
            Assert.Throws<ArgumentException>(() => PixelSampler.SampleBgrxToRgba(new byte[16], 2, 2, true, 2, 2, new byte[8]));
        }
    }
}
