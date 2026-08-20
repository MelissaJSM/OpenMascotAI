using NUnit.Framework;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    public class CharacterTextureLoaderTests
    {
        static byte[] Png(int size) => Png(size, size);

        static byte[] Png(int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32((byte)(i % 255), 10, 20, 255);
            t.SetPixels32(px); t.Apply();
            var bytes = t.EncodeToPNG();
            Object.DestroyImmediate(t);
            return bytes;
        }

        [Test]
        public void Original_KeepsSize_Mipmaps_ClampTrilinear()
        {
            var tex = CharacterTextureLoader.Load(Png(64), TextureQuality.Original, out var diag);
            Assert.IsNotNull(tex);
            Assert.AreEqual(64, tex.width);
            Assert.Greater(tex.mipmapCount, 1);
            Assert.AreEqual(TextureWrapMode.Clamp, tex.wrapMode);
            Assert.AreEqual(FilterMode.Trilinear, tex.filterMode);
            Assert.AreEqual(4, tex.anisoLevel);
            StringAssert.Contains("64", diag);
            Object.DestroyImmediate(tex);
        }

        [Test]
        public void Down2048_DownscalesOnlyWhenLarger()
        {
            var big = CharacterTextureLoader.Load(Png(4096), TextureQuality.Down2048, out _);
            Assert.AreEqual(2048, big.width);
            var small = CharacterTextureLoader.Load(Png(64), TextureQuality.Down2048, out _);
            Assert.AreEqual(64, small.width);
            Object.DestroyImmediate(big); Object.DestroyImmediate(small);
        }

        [Test]
        public void Down2048_NonSquare_ScalesByLongerSide()
        {
            var wide = CharacterTextureLoader.Load(Png(4096, 1024), TextureQuality.Down2048, out _);
            Assert.AreEqual(2048, wide.width);
            Assert.AreEqual(512, wide.height);
            Object.DestroyImmediate(wide);

            var small = CharacterTextureLoader.Load(Png(512, 256), TextureQuality.Down2048, out _);
            Assert.AreEqual(512, small.width);
            Assert.AreEqual(256, small.height);
            Object.DestroyImmediate(small);
        }

        [Test]
        public void CompressedBC3_ProducesDxt5()
        {
            var tex = CharacterTextureLoader.Load(Png(64), TextureQuality.CompressedBC3, out _);
            Assert.AreEqual(TextureFormat.DXT5, tex.format);
            Object.DestroyImmediate(tex);
        }

        [Test]
        public void Garbage_ReturnsNull()
        {
            Assert.IsNull(CharacterTextureLoader.Load(new byte[] { 1, 2, 3 }, TextureQuality.Original, out var diag));
            Assert.IsNotEmpty(diag);
        }

        /// <summary>투명 흰색 배경 + 가운데 불투명 빨강 사각형 — 흰 테두리가 생기는 전형적 입력.</summary>
        static Texture2D OpaqueSquareOnTransparentWhite(int size, int lo, int hi)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 0);
            for (int y = lo; y <= hi; y++)
                for (int x = lo; x <= hi; x++)
                    px[y * size + x] = new Color32(255, 0, 0, 255);
            t.SetPixels32(px); t.Apply();
            return t;
        }

        [Test]
        public void DilateAlpha_FillsTransparentTexelsAroundOpaqueArea()
        {
            var t = OpaqueSquareOnTransparentWhite(32, 12, 19);

            int n = CharacterTextureLoader.DilateAlpha(t);

            Assert.Greater(n, 0);
            var outside = t.GetPixel(20, 16);   // 사각형 바로 바깥 — 빨강이 번져 있어야 한다
            Assert.AreEqual(1f, outside.r, 0.02f);
            Assert.AreEqual(0f, outside.g, 0.02f);
            Assert.AreEqual(0f, outside.b, 0.02f);
            Assert.AreEqual(0f, outside.a, 0.01f, "알파는 그대로 0이어야 한다");
            Object.DestroyImmediate(t);
        }

        [Test]
        public void DilateAlpha_SkipsFormatsWithoutAlpha()
        {
            var t = new Texture2D(8, 8, TextureFormat.RGB24, false);
            Assert.AreEqual(0, CharacterTextureLoader.DilateAlpha(t));
            Object.DestroyImmediate(t);
        }

        [Test]
        public void Load_ReportsAlphaDilationInDiagnostics()
        {
            var src = OpaqueSquareOnTransparentWhite(64, 24, 39);
            var png = src.EncodeToPNG();
            Object.DestroyImmediate(src);

            var tex = CharacterTextureLoader.Load(png, TextureQuality.Original, out var diag);

            Assert.IsNotNull(tex);
            StringAssert.Contains("알파팽창", diag);
            Object.DestroyImmediate(tex);
        }

        [Test]
        public void Load_FullyOpaqueTexture_ReportsNoDilation()
        {
            var tex = CharacterTextureLoader.Load(Png(64), TextureQuality.Original, out var diag);
            Assert.IsNotNull(tex);
            StringAssert.DoesNotContain("알파팽창", diag);
            Object.DestroyImmediate(tex);
        }
    }
}
