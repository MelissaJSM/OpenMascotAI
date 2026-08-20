using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    public class CharacterEmotionImageLoaderTests
    {
        string _dir;

        [SetUp] public void SetUp() { _dir = Path.Combine(Path.GetTempPath(), "lucia-emoload-" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); }
        [TearDown] public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        /// <summary>코드로 만든 w×h 단색 PNG(외부 픽스처 불필요).</summary>
        public static string WritePng(string path, int w, int h, Color32 color)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h]; for (int i = 0; i < px.Length; i++) px[i] = color;
            tex.SetPixels32(px); tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            return path;
        }

        [Test]
        public void TryLoad_Png_ReturnsSpriteWithSize()
        {
            var p = WritePng(Path.Combine(_dir, "a.png"), 8, 6, new Color32(255, 0, 0, 255));
            Assert.IsTrue(CharacterEmotionImageLoader.TryLoad(p, "Happy", out var tex, out var sprite, out var diag), diag);
            try
            {
                Assert.AreEqual(8, tex.width); Assert.AreEqual(6, tex.height);
                Assert.AreEqual(8f, sprite.rect.width); Assert.AreEqual(6f, sprite.rect.height);
                Assert.AreSame(tex, sprite.texture);
                Assert.AreEqual("", diag, "정상 크기면 진단 없음");
                StringAssert.Contains("Happy", tex.name);
            }
            finally { Object.DestroyImmediate(sprite); Object.DestroyImmediate(tex); }
        }

        [Test]
        public void TryLoad_CorruptBytes_Fails_NoLeak()
        {
            var p = Path.Combine(_dir, "bad.png"); File.WriteAllBytes(p, new byte[] { 1, 2, 3, 4, 5 });
            Assert.IsFalse(CharacterEmotionImageLoader.TryLoad(p, "Sad", out var tex, out var sprite, out var diag));
            Assert.IsTrue(tex == null); Assert.IsTrue(sprite == null);
            StringAssert.Contains("디코드 실패", diag); StringAssert.Contains("Sad", diag);
        }

        [Test]
        public void TryLoad_EmptyOrMissingFile_Fails()
        {
            var p = Path.Combine(_dir, "empty.png"); File.WriteAllBytes(p, new byte[0]);
            Assert.IsFalse(CharacterEmotionImageLoader.TryLoad(p, "Idle", out _, out _, out var diag));
            StringAssert.Contains("비어 있음", diag);
            Assert.IsFalse(CharacterEmotionImageLoader.TryLoad(Path.Combine(_dir, "nope.png"), "Idle", out _, out _, out diag));
            StringAssert.Contains("읽기 실패", diag);
        }
    }
}
