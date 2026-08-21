using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    public class SemVerTests
    {
        [TestCase("v1.2.6", 1, 2, 6)]
        [TestCase("1.2.6", 1, 2, 6)]
        [TestCase("V1.2.6", 1, 2, 6)]
        [TestCase("1.2", 1, 2, 0)]
        [TestCase("v2", 2, 0, 0)]
        [TestCase("1.2.6-beta.1", 1, 2, 6)]
        [TestCase("1.2.6+build7", 1, 2, 6)]
        [TestCase(" v1.2.6 ", 1, 2, 6)]
        public void TryParse_Accepts(string text, int ma, int mi, int pa)
        {
            Assert.IsTrue(SemVer.TryParse(text, out var v), text);
            Assert.AreEqual(new SemVer(ma, mi, pa), v);
        }

        [TestCase("")] [TestCase(null)] [TestCase("abc")] [TestCase("1.2.3.4")] [TestCase("1..2")]
        [TestCase("-1.0")] [TestCase("v")] [TestCase("1.x")]
        public void TryParse_Rejects(string text) => Assert.IsFalse(SemVer.TryParse(text, out _), text ?? "null");

        [Test] public void Compare_NumericNotLexical()
        {
            Assert.IsTrue(new SemVer(1, 2, 10) > new SemVer(1, 2, 9));
            Assert.IsTrue(new SemVer(1, 10, 0) > new SemVer(1, 9, 9));
            Assert.IsTrue(new SemVer(2, 0, 0) > new SemVer(1, 99, 99));
            Assert.IsTrue(new SemVer(1, 2, 5) < new SemVer(1, 2, 6));
        }

        [Test] public void Equals_AndToString()
        {
            SemVer.TryParse("v1.2.6", out var a); SemVer.TryParse("1.2.6", out var b);
            Assert.AreEqual(a, b);
            Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
            Assert.AreEqual("1.2.6", a.ToString());
        }
    }
}
