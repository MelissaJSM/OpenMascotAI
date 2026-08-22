using System.IO;
using NUnit.Framework;
using OpenMascotAI.Jarvis;

namespace OpenMascotAI.Jarvis.Tests
{
    public class JarvisPathsTests
    {
        JarvisPaths _p;
        [SetUp] public void SetUp() => _p = new JarvisPaths(@"C:\Users\me", @"C:\Users\me\Desktop", name => name == "USERPROFILE" ? @"C:\Users\me" : name == "TEMP" ? @"C:\Temp" : null);

        [TestCase(@"C:\x\y.txt", @"C:\x\y.txt")]
        [TestCase(@"~\Documents\a.txt", @"C:\Users\me\Documents\a.txt")]
        [TestCase(@"~/Documents/a.txt", @"C:\Users\me\Documents\a.txt")]
        [TestCase(@"%USERPROFILE%\Downloads", @"C:\Users\me\Downloads")]
        [TestCase(@"%TEMP%\x", @"C:\Temp\x")]
        [TestCase(@"memo.txt", @"C:\Users\me\Desktop\memo.txt")]
        [TestCase(@"  memo.txt  ", @"C:\Users\me\Desktop\memo.txt")]
        [TestCase(@"바탕화면\a.txt", @"C:\Users\me\Desktop\a.txt")]
        [TestCase(@"바탕 화면/a.txt", @"C:\Users\me\Desktop\a.txt")]
        [TestCase(@"문서\a.txt", @"C:\Users\me\Documents\a.txt")]
        [TestCase(@"다운로드\a.zip", @"C:\Users\me\Downloads\a.zip")]
        [TestCase(@"사진\a.jpg", @"C:\Users\me\Pictures\a.jpg")]
        public void Normalize_Table(string input, string expected)
        {
            Assert.AreEqual(expected, _p.Normalize(input));
        }

        [Test]
        public void Normalize_EmptyOrNull_ReturnsNull()
        {
            Assert.IsNull(_p.Normalize(null));
            Assert.IsNull(_p.Normalize("   "));
        }

        [Test]
        public void KnownFolder_Aliases()
        {
            Assert.AreEqual(@"C:\Users\me\Desktop", _p.KnownFolder("desktop"));
            Assert.AreEqual(@"C:\Users\me\Documents", _p.KnownFolder("documents"));
            Assert.AreEqual(@"C:\Users\me\Downloads", _p.KnownFolder("downloads"));
            Assert.IsNull(_p.KnownFolder("nope"));
        }

        [Test]
        public void Default_Constructs()
        {
            var p = JarvisPaths.Default();
            Assert.IsNotNull(p.Desktop);
        }
    }
}
