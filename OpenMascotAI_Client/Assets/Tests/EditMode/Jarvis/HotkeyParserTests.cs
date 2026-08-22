using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;

namespace OpenMascotAI.Jarvis.Tests
{
    public class HotkeyParserTests
    {
        [Test]
        public void Parse_Combos()
        {
            CollectionAssert.AreEqual(new byte[] { 0x11, 0x10, 0x53 }, HotkeyParser.Parse("ctrl+shift+s"));
            CollectionAssert.AreEqual(new byte[] { 0x12, 0x73 }, HotkeyParser.Parse("alt+f4"));
            CollectionAssert.AreEqual(new byte[] { 0x5B, 0x44 }, HotkeyParser.Parse("win+d"));
            CollectionAssert.AreEqual(new byte[] { 0x0D }, HotkeyParser.Parse("enter"));
            CollectionAssert.AreEqual(new byte[] { 0x1B }, HotkeyParser.Parse("esc"));
            CollectionAssert.AreEqual(new byte[] { 0x11, 0x56 }, HotkeyParser.Parse("Ctrl + V"));
            CollectionAssert.AreEqual(new byte[] { 0x2E }, HotkeyParser.Parse("delete"));
        }

        [Test]
        public void Parse_Unknown_ReturnsNull()
        {
            Assert.IsNull(HotkeyParser.Parse("ctrl+뭐시기"));
            Assert.IsNull(HotkeyParser.Parse(""));
        }

        [Test]
        public void Dangerous_Combos_Flagged()
        {
            Assert.IsTrue(HotkeyParser.IsDangerous("ctrl+alt+delete"));
            Assert.IsTrue(HotkeyParser.IsDangerous("alt+f4"));
            Assert.IsTrue(HotkeyParser.IsDangerous("win+l"));
            Assert.IsFalse(HotkeyParser.IsDangerous("ctrl+s"));
        }

        /// <summary>
        /// 모델은 수식키 순서도, 이름도 제멋대로다 — "l+win"·"delete+ctrl+alt"(순서),
        /// "windows+r"·"cmd+l"·"control+alt+delete"(별칭)도 같은 키를 누르므로 같은 위험 조합이어야 한다.
        /// </summary>
        [TestCase("l+win", true)]
        [TestCase("delete+ctrl+alt", true)]
        [TestCase("windows+r", true)]
        [TestCase("control+alt+delete", true)]
        [TestCase("cmd+l", true)]
        [TestCase("ctrl+s", false)]
        public void Dangerous_IgnoresKeyOrder(string combo, bool expected)
            => Assert.AreEqual(expected, HotkeyParser.IsDangerous(combo));
    }
}
