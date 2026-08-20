using NUnit.Framework;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    public class AlphaDilationTests
    {
        const int W = 16, H = 16;

        /// <summary>투명 흰색 배경(255,255,255,0) 캔버스.</summary>
        static Color32[] TransparentWhite(int w, int h)
        {
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 0);
            return px;
        }

        static void Fill(Color32[] px, int w, int x0, int y0, int x1, int y1, Color32 c)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    px[y * w + x] = c;
        }

        static Color32 At(Color32[] px, int w, int x, int y) => px[y * w + x];

        [Test]
        public void Dilate_SpreadsOpaqueColorOutward_StoppingAtMaxDepth()
        {
            var px = TransparentWhite(W, H);
            Fill(px, W, 6, 6, 9, 9, new Color32(255, 0, 0, 255));   // 불투명 빨강 사각형

            int filled = AlphaDilation.Dilate(px, W, H, 3);

            Assert.Greater(filled, 0, "채운 텍셀이 없다");

            // 깊이 1·3 — 사각형 색이 그대로 번진다(알파는 0 유지)
            var d1 = At(px, W, 10, 8);
            Assert.AreEqual(255, d1.r); Assert.AreEqual(0, d1.g); Assert.AreEqual(0, d1.b); Assert.AreEqual(0, d1.a);
            var d3 = At(px, W, 12, 8);
            Assert.AreEqual(255, d3.r); Assert.AreEqual(0, d3.g); Assert.AreEqual(0, d3.b); Assert.AreEqual(0, d3.a);

            // 깊이 4 — maxDepth를 넘으므로 원래 흰색 그대로
            var d4 = At(px, W, 13, 8);
            Assert.AreEqual(255, d4.r); Assert.AreEqual(255, d4.g); Assert.AreEqual(255, d4.b); Assert.AreEqual(0, d4.a);

            // 불투명 텍셀은 손대지 않는다
            for (int y = 6; y <= 9; y++)
                for (int x = 6; x <= 9; x++)
                {
                    var o = At(px, W, x, y);
                    Assert.AreEqual(255, o.r); Assert.AreEqual(0, o.g); Assert.AreEqual(0, o.b); Assert.AreEqual(255, o.a);
                }
        }

        [Test]
        public void Dilate_AveragesNeighbourColours()
        {
            var px = TransparentWhite(W, H);
            px[5 * W + 5] = new Color32(255, 0, 0, 255);   // 빨강
            px[5 * W + 7] = new Color32(0, 0, 255, 255);   // 파랑
            // (6,5)는 그 사이 투명 텍셀 — 8이웃 중 불투명은 이 둘뿐이다

            int filled = AlphaDilation.Dilate(px, W, H, 1);

            Assert.Greater(filled, 0);
            var mid = At(px, W, 6, 5);
            Assert.AreEqual(127, mid.r, 1);
            Assert.AreEqual(127, mid.b, 1);
            Assert.AreEqual(0, mid.g);
            Assert.AreEqual(0, mid.a);
        }

        [Test]
        public void Dilate_NoOpaquePixels_ReturnsZeroAndLeavesArrayUntouched()
        {
            var px = TransparentWhite(W, H);
            var before = (Color32[])px.Clone();

            Assert.AreEqual(0, AlphaDilation.Dilate(px, W, H));

            for (int i = 0; i < px.Length; i++)
            {
                Assert.AreEqual(before[i].r, px[i].r);
                Assert.AreEqual(before[i].g, px[i].g);
                Assert.AreEqual(before[i].b, px[i].b);
                Assert.AreEqual(before[i].a, px[i].a);
            }
        }

        [Test]
        public void Dilate_FullyOpaque_ReturnsZero()
        {
            var px = new Color32[W * H];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(10, 20, 30, 255);

            Assert.AreEqual(0, AlphaDilation.Dilate(px, W, H));
        }

        [Test]
        public void Dilate_NeverModifiesAlpha()
        {
            var px = TransparentWhite(W, H);
            Fill(px, W, 4, 4, 6, 6, new Color32(0, 255, 0, 255));
            px[10 * W + 10] = new Color32(0, 0, 0, 128);   // 반투명 — 알파도 그대로여야 한다
            var alphaBefore = new byte[px.Length];
            for (int i = 0; i < px.Length; i++) alphaBefore[i] = px[i].a;

            AlphaDilation.Dilate(px, W, H, AlphaDilation.DefaultMaxDepth);

            for (int i = 0; i < px.Length; i++)
                Assert.AreEqual(alphaBefore[i], px[i].a, "알파가 바뀐 텍셀 index=" + i);
        }

        /// <summary>
        /// 레벨 색 계산 병렬화가 결과를 바꾸지 않는다 — 잡음 이미지·홀수 크기(청크 경계가 행 경계와 어긋남)로
        /// 순차 경로와 바이트 동일함을 고정한다. 프런티어는 ParallelThreshold(4096)를 넘어 실제 병렬 경로를 탄다.
        /// </summary>
        [Test]
        public void Dilate_ParallelMatchesSequential_OnNoisyImage()
        {
            int w = 257, h = 131;   // 홀수 크기: 청크 경계 검증
            var rnd = new System.Random(12345);
            var src = new Color32[w * h];
            for (int i = 0; i < src.Length; i++)
            {
                bool opaque = rnd.Next(100) < 30;
                src[i] = opaque ? new Color32((byte)rnd.Next(256), (byte)rnd.Next(256), (byte)rnd.Next(256), 255) : new Color32(255, 255, 255, 0);
            }
            var a = (Color32[])src.Clone(); var b = (Color32[])src.Clone();
            int na = AlphaDilation.Dilate(a, w, h, 6, parallel: false);
            int nb = AlphaDilation.Dilate(b, w, h, 6, parallel: true);
            Assert.Greater(na, 0, "채운 텍셀이 없으면 비교가 무의미하다");
            Assert.AreEqual(na, nb);
            for (int i = 0; i < a.Length; i++)
                if (!a[i].Equals(b[i])) Assert.Fail($"pixel {i} differs: {a[i]} vs {b[i]}");
        }
    }
}
