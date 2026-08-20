using System.IO;
using NUnit.Framework;
using ProjectLucia.Settings;

namespace ProjectLucia.Settings.Tests
{
    public class SettingsStoreTests
    {
        string _dir;
        string PathOf(string name) => System.IO.Path.Combine(_dir, name);

        [SetUp]
        public void SetUp()
        {
            _dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                "lucia-store-test-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [Test]
        public void Load_MissingFile_ReturnsNull()
        {
            Assert.IsNull(SettingsStore.Load(PathOf("settings.json")));
        }

        [Test]
        public void SaveThenLoad_Roundtrips()
        {
            var path = PathOf("settings.json");
            var s = new AppSettings();
            s.profile.userName = "왕복";
            s.graphics.presetId = 6;
            SettingsStore.Save(path, s);
            var r = SettingsStore.Load(path);
            Assert.IsNotNull(r);
            Assert.AreEqual("왕복", r.profile.userName);
            Assert.AreEqual(6, r.graphics.presetId);
            Assert.IsFalse(File.Exists(path + ".tmp"), "임시 파일이 남으면 안 된다");
        }

        [Test]
        public void Save_OverwritesExisting()
        {
            var path = PathOf("settings.json");
            var s = new AppSettings();
            SettingsStore.Save(path, s);
            s.profile.userName = "두번째";
            SettingsStore.Save(path, s);
            Assert.AreEqual("두번째", SettingsStore.Load(path).profile.userName);
        }

        [Test]
        public void Load_CorruptJson_MovesToBakAndReturnsNull()
        {
            var path = PathOf("settings.json");
            File.WriteAllText(path, "{ this is not json !!!");
            Assert.IsNull(SettingsStore.Load(path));
            Assert.IsFalse(File.Exists(path), "손상 원본은 치워져야 한다");
            Assert.IsTrue(File.Exists(path + ".bak"), "손상 원본은 .bak으로 보존");
        }

        [Test]
        public void Load_EmptyFile_TreatedAsCorrupt()
        {
            var path = PathOf("settings.json");
            File.WriteAllText(path, "");
            Assert.IsNull(SettingsStore.Load(path));
            Assert.IsTrue(File.Exists(path + ".bak"));
        }

        [Test]
        public void Load_CorruptTwice_SecondBakOverwritesFirst()
        {
            var path = PathOf("settings.json");
            File.WriteAllText(path, "bad1");
            SettingsStore.Load(path);
            File.WriteAllText(path, "bad2");
            Assert.IsNull(SettingsStore.Load(path));
            Assert.AreEqual("bad2", File.ReadAllText(path + ".bak"));
        }
        [Test]
        public void Save_ReturnsTrue_OnSuccess_False_OnFailure()
        {
            Assert.IsTrue(SettingsStore.Save(PathOf("settings.json"), new AppSettings()));
            var bad = System.IO.Path.Combine(_dir, "no-such-subdir", "settings.json");
            Assert.IsFalse(SettingsStore.Save(bad, new AppSettings()), "디렉터리 없음 → 실패를 알린다(예외 없이)");
        }

        [Test]
        public void Save_WhenReplaceFails_KeepsExistingFileAndCleansTmp()
        {
            // 기존 파일을 독점 잠금 → 임시 파일까지는 써지지만 교체(Replace)가 실패한다.
            var path = PathOf("settings.json");
            var first = new AppSettings(); first.profile.userName = "원본";
            Assert.IsTrue(SettingsStore.Save(path, first));
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var second = new AppSettings(); second.profile.userName = "덮어쓰기";
                Assert.IsFalse(SettingsStore.Save(path, second), "교체 실패는 false");
                Assert.IsFalse(File.Exists(path + ".tmp"), "고아 임시 파일 정리");
            }
            Assert.AreEqual("원본", SettingsStore.Load(path).profile.userName, "기존 파일은 손상 없이 보존");
        }

        [Test]
        public void Load_LockedFile_ReturnsNullWithoutThrowing_FileUntouched()
        {
            // 일시적 IO 실패(공유 위반)는 손상이 아니다 — 파일을 치우지 않고 null만 돌려준다.
            var path = PathOf("settings.json");
            var s = new AppSettings(); s.profile.userName = "잠김";
            SettingsStore.Save(path, s);
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Assert.DoesNotThrow(() => Assert.IsNull(SettingsStore.Load(path)));
                Assert.IsFalse(File.Exists(path + ".bak"), "IO 실패는 .bak 이동 대상이 아니다");
            }
            Assert.AreEqual("잠김", SettingsStore.Load(path).profile.userName, "잠금 해제 후 정상 로드");
        }
    }
}
