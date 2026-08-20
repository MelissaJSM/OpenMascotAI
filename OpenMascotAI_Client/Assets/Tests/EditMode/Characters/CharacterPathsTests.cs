using System.IO;
using NUnit.Framework;

namespace ProjectLucia.Characters.Tests
{
    public class CharacterPathsTests
    {
        [Test]
        public void IsInside_RejectsEscapes_AndSiblingPrefix()
        {
            var root = Path.Combine(Path.GetTempPath(), "lucia-root");
            Assert.IsTrue(CharacterPaths.IsInside(root, Path.Combine(root, "A", "m.json")));
            Assert.IsFalse(CharacterPaths.IsInside(root, Path.Combine(root, "..", "x")));
            Assert.IsFalse(CharacterPaths.IsInside(root, root + "2"));       // "lucia-root2" 는 밖
            Assert.IsTrue(CharacterPaths.IsInside(root, root));               // 루트 자체는 안
        }

        [Test]
        public void IsInside_EmptyOrWhitespaceCandidate_ReturnsFalse_ValidSubpathStillTrue()
        {
            var root = Path.Combine(Path.GetTempPath(), "lucia-root");
            Assert.IsFalse(CharacterPaths.IsInside(root, ""));
            Assert.IsFalse(CharacterPaths.IsInside(root, "   "));
            Assert.IsTrue(CharacterPaths.IsInside(root, Path.Combine(root, "A")));
        }

        [Test]
        public void NormalizeRelative_UsesForwardSlash_NoLeading()
        {
            Assert.AreEqual("a/b.json", CharacterPaths.NormalizeRelative("\\a\\b.json"));
            Assert.AreEqual("a/b.json", CharacterPaths.NormalizeRelative("./a/b.json"));
        }

        [Test]
        public void NormalizeRelative_DoesNotBlockEscape_CharacterizationOnly()
        {
            Assert.AreEqual("../x", CharacterPaths.NormalizeRelative("../x"));
        }

        [Test]
        public void SafeFolderName_ReplacesInvalidChars_KeepsKorean()
        {
            Assert.AreEqual("멜리사3", CharacterPaths.SafeFolderName("멜리사3"));
            Assert.AreEqual("a_b_c", CharacterPaths.SafeFolderName("a:b?c"));
            Assert.AreEqual("Character", CharacterPaths.SafeFolderName("   "));
        }

        [Test]
        public void SafeFolderName_RejectsDotOnlyOrTrailingDot()
        {
            Assert.AreEqual("Character", CharacterPaths.SafeFolderName(".."));
            Assert.AreEqual("멜리사", CharacterPaths.SafeFolderName("멜리사."));
        }

        [Test]
        public void Roots_DeriveFromPortableRoot()
        {
            Assert.AreEqual(Path.Combine("P", "Characters"), CharacterPaths.RuntimeRoot("P"));
            Assert.AreEqual(Path.Combine("P", "CharacterPacks"), CharacterPaths.PackRoot("P"));
        }
    }
}
