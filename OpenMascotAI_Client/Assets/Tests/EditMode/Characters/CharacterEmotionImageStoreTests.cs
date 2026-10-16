using System.IO;
using NUnit.Framework;

namespace OpenMascotAI.Characters.Tests
{
    public class CharacterEmotionImageStoreTests
    {
        string _root, _charDir, _srcDir;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "lucia-emostore-" + System.Guid.NewGuid().ToString("N"));
            _charDir = Path.Combine(_root, "Characters", "Foo");
            _srcDir = Path.Combine(_root, "src");
            Directory.CreateDirectory(_charDir); Directory.CreateDirectory(_srcDir);
        }

        [TearDown]
        public void TearDown() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        string MakeSrc(string name, byte[] bytes = null)
        {
            var p = Path.Combine(_srcDir, name);
            File.WriteAllBytes(p, bytes ?? new byte[] { 1, 2, 3 });
            return p;
        }

        [Test]
        public void Assign_CopiesIntoEmotionDir_ReturnsRelativePath()
        {
            var src = MakeSrc("face.PNG", new byte[] { 9, 8, 7 });
            Assert.IsTrue(CharacterEmotionImageStore.Assign(_charDir, EmotionImageSlots.Happy, src, out var rel, out var err), err);
            Assert.AreEqual("emotion/Happy.png", rel);
            var dst = Path.Combine(_charDir, "emotion", "Happy.png");
            Assert.IsTrue(File.Exists(dst));
            CollectionAssert.AreEqual(new byte[] { 9, 8, 7 }, File.ReadAllBytes(dst));
            Assert.IsTrue(File.Exists(src), "원본은 남는다");
        }

        [Test]
        public void Assign_ReplacesOtherExtensionOfSameSlot()
        {
            Assert.IsTrue(CharacterEmotionImageStore.Assign(_charDir, EmotionImageSlots.Sad, MakeSrc("a.png"), out _, out _));
            Assert.IsTrue(CharacterEmotionImageStore.Assign(_charDir, EmotionImageSlots.Sad, MakeSrc("b.jpg"), out var rel, out _));
            Assert.AreEqual("emotion/Sad.jpg", rel);
            Assert.IsFalse(File.Exists(Path.Combine(_charDir, "emotion", "Sad.png")), "같은 슬롯의 옛 확장자 잔재는 지운다");
            Assert.IsTrue(File.Exists(Path.Combine(_charDir, "emotion", "Sad.jpg")));
        }

        [Test]
        public void Assign_LeavesOtherSlotsAlone()
        {
            Assert.IsTrue(CharacterEmotionImageStore.Assign(_charDir, EmotionImageSlots.Idle, MakeSrc("i.png"), out _, out _));
            Assert.IsTrue(CharacterEmotionImageStore.Assign(_charDir, EmotionImageSlots.Angry, MakeSrc("a.png"), out _, out _));
            Assert.IsTrue(File.Exists(Path.Combine(_charDir, "emotion", "Idle.png")));
            Assert.IsTrue(File.Exists(Path.Combine(_charDir, "emotion", "Angry.png")));
        }

        [Test]
        public void Assign_RejectsBadExtension_MissingSource_UnknownSlot()
        {
            Assert.IsFalse(CharacterEmotionImageStore.Assign(_charDir, EmotionImageSlots.Idle, MakeSrc("x.gif"), out var rel, out var err));
            Assert.AreEqual("", rel); StringAssert.Contains("PNG/JPG", err);
            Assert.IsFalse(CharacterEmotionImageStore.Assign(_charDir, EmotionImageSlots.Idle, Path.Combine(_srcDir, "nope.png"), out _, out err));
            StringAssert.Contains("찾을 수 없어요", err);
            Assert.IsFalse(CharacterEmotionImageStore.Assign(_charDir, "Bogus", MakeSrc("y.png"), out _, out err));
            StringAssert.Contains("감정 칸", err);
            Assert.IsFalse(Directory.Exists(Path.Combine(_charDir, "emotion")), "실패 경로에서는 아무것도 만들지 않는다");
        }

        [Test]
        public void Assign_SourceIsAlreadyDestination_IsNoOpSuccess()
        {
            Assert.IsTrue(CharacterEmotionImageStore.Assign(_charDir, EmotionImageSlots.Idle, MakeSrc("i.png", new byte[] { 5 }), out var rel, out _));
            var dst = Path.Combine(_charDir, "emotion", "Idle.png");
            Assert.IsTrue(CharacterEmotionImageStore.Assign(_charDir, EmotionImageSlots.Idle, dst, out var rel2, out var err), err);
            Assert.AreEqual(rel, rel2);
            CollectionAssert.AreEqual(new byte[] { 5 }, File.ReadAllBytes(dst));
        }

        [Test]
        public void Reset_DeletesOnlyManagedFile()
        {
            Assert.IsTrue(CharacterEmotionImageStore.Assign(_charDir, EmotionImageSlots.Happy, MakeSrc("h.png"), out var rel, out _));
            Assert.IsTrue(CharacterEmotionImageStore.Reset(_charDir, EmotionImageSlots.Happy, rel));
            Assert.IsFalse(File.Exists(Path.Combine(_charDir, "emotion", "Happy.png")));
            Assert.IsFalse(CharacterEmotionImageStore.Reset(_charDir, EmotionImageSlots.Happy, rel), "이미 없으면 false");
        }

        [Test]
        public void Reset_IgnoresHandMappedOrForeignPaths()
        {
            var custom = Path.Combine(_charDir, "art", "my.png"); Directory.CreateDirectory(Path.GetDirectoryName(custom)); File.WriteAllBytes(custom, new byte[] { 1 });
            Assert.IsFalse(CharacterEmotionImageStore.Reset(_charDir, EmotionImageSlots.Happy, "art/my.png"));
            Assert.IsTrue(File.Exists(custom), "손으로 매핑한 파일은 지우지 않는다");
            var other = Path.Combine(_charDir, "emotion", "Sad.png"); Directory.CreateDirectory(Path.GetDirectoryName(other)); File.WriteAllBytes(other, new byte[] { 1 });
            Assert.IsFalse(CharacterEmotionImageStore.Reset(_charDir, EmotionImageSlots.Happy, "emotion/Sad.png"), "다른 슬롯 파일도 지우지 않는다");
            Assert.IsTrue(File.Exists(other));
            Assert.IsFalse(CharacterEmotionImageStore.Reset(_charDir, EmotionImageSlots.Happy, "../emotion/Happy.png"));
            Assert.IsFalse(CharacterEmotionImageStore.Reset(_charDir, EmotionImageSlots.Happy, ""));
            Assert.IsFalse(CharacterEmotionImageStore.Reset(_charDir, EmotionImageSlots.Happy, null));
        }

        [Test]
        public void IsAllowedExtension_CaseInsensitive()
        {
            Assert.IsTrue(CharacterEmotionImageStore.IsAllowedExtension("a.PNG"));
            Assert.IsTrue(CharacterEmotionImageStore.IsAllowedExtension("a.jpeg"));
            Assert.IsFalse(CharacterEmotionImageStore.IsAllowedExtension("a.webp"));
            Assert.IsFalse(CharacterEmotionImageStore.IsAllowedExtension(null));
        }
    }
}
