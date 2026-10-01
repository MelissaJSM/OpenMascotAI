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

        // ── 알려진 폴더(D31) — OneDrive 폴더 백업·위치 이동 PC에서는 문서·사진 등이 홈 아래 고정 이름이 아니다 ──

        static JarvisPaths WithKnown(System.Func<string, string> known)
            => new JarvisPaths(@"C:\Users\me", @"C:\Users\me\Desktop", _ => null, null, known);

        [Test]
        public void KnownFolder_UsesShellLookup_WhenItAnswers()
        {
            var p = WithKnown(key => key == JarvisPaths.DocumentsKey ? @"D:\OneDrive\문서" : null);
            Assert.AreEqual(@"D:\OneDrive\문서", p.KnownFolder("documents"));
            Assert.AreEqual(@"D:\OneDrive\문서", p.KnownFolder("내 문서"));
            Assert.AreEqual(@"D:\OneDrive\문서\a.txt", p.Normalize(@"문서\a.txt"), "문서에 저장해줘 → 옮겨 둔 실제 문서 폴더");
        }

        [TestCase("documents", "Documents")]
        [TestCase("다운로드", "Downloads")]
        [TestCase("사진", "Pictures")]
        [TestCase("음악", "Music")]
        [TestCase("동영상", "Videos")]
        public void KnownFolder_AskEachFolderByItsKey(string alias, string key)
        {
            var p = WithKnown(k => @"X:\" + k);
            Assert.AreEqual(@"X:\" + key, p.KnownFolder(alias));
        }

        [Test]
        public void KnownFolder_LookupNullEmptyOrThrowing_FallsBackToHomeName()
        {
            Assert.AreEqual(@"C:\Users\me\Downloads", WithKnown(_ => null).KnownFolder("downloads"));
            Assert.AreEqual(@"C:\Users\me\Pictures", WithKnown(_ => "  ").KnownFolder("pictures"));
            Assert.AreEqual(@"C:\Users\me\Music", WithKnown(_ => throw new System.InvalidOperationException()).KnownFolder("music"));
        }

        [Test]
        public void KnownFolder_DesktopAndHome_IgnoreLookup()
        {
            // 바탕화면은 생성자에 주입한 값(이미 알려진 폴더 API로 얻는다), 홈은 프로필 그대로.
            var p = WithKnown(_ => @"X:\wrong");
            Assert.AreEqual(@"C:\Users\me\Desktop", p.KnownFolder("desktop"));
            Assert.AreEqual(@"C:\Users\me", p.KnownFolder("~"));
        }

        // ── 시스템 폴더 보호(쓰기·삭제 도구만 본다) ─────────────────────────
        static JarvisPaths Protected()
            => new JarvisPaths(@"C:\Users\me", @"C:\Users\me\Desktop", _ => null,
                               new[] { @"C:\FakeWin", @"C:\Fake Program Files\", @"C:\FakeData\Microsoft" });

        [TestCase(@"C:\FakeWin", true)]
        [TestCase(@"C:\FakeWin\", true)]
        [TestCase(@"C:\FakeWin\System32\drivers\etc\hosts", true)]
        [TestCase(@"c:\fakewin\system32\x.dll", true)]              // 대소문자 무시
        [TestCase(@"C:\FakeWin\..\Users\me\a.txt", false)]          // 정규화 뒤 밖이면 보호 아님
        [TestCase(@"C:\Fake Program Files\App\a.exe", true)]
        [TestCase(@"C:\FakeData\Microsoft\Windows\x", true)]
        [TestCase(@"C:\FakeData\Other\x", false)]
        [TestCase(@"C:\FakeWindows\x.txt", false)]                  // 접두만 같은 다른 폴더
        [TestCase(@"C:\Users\me\Desktop\a.txt", false)]
        [TestCase(null, false)]
        [TestCase("   ", false)]
        public void IsProtected_Table(string input, bool expected)
            => Assert.AreEqual(expected, Protected().IsProtected(input));

        [Test]
        public void IsProtected_NoRoots_IsAlwaysFalse()
        {
            // env가 아무것도 못 주는 환경(테스트·비윈도우)에서는 보호 목록이 비고, 어떤 경로도 막지 않는다.
            Assert.IsFalse(_p.IsProtected(@"C:\Windows\System32\x"));
        }

        [Test]
        public void IsProtected_DefaultRootsComeFromEnvironment()
        {
            var p = new JarvisPaths(@"C:\Users\me", @"C:\Users\me\Desktop",
                                    name => name == "WINDIR" ? @"C:\FakeWin" : name == "ProgramData" ? @"C:\FakeData" : null);
            Assert.IsTrue(p.IsProtected(@"C:\FakeWin\System32\x.dll"));
            Assert.IsTrue(p.IsProtected(@"C:\FakeData\Microsoft\x"));
            Assert.IsFalse(p.IsProtected(@"C:\FakeData\Steam\x"));
        }
    }
}
