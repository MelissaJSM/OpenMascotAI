using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using OpenMascotAI.Settings;
using UnityEngine;
using UnityEngine.TestTools;

namespace OpenMascotAI.Characters.Tests
{
    public class CharacterHostTests
    {
        string _runtime; GameObject _go; CharacterHost _host;

        [SetUp]
        public void SetUp()
        {
            DefaultPack.RequireOrIgnore();
            _runtime = Path.Combine(Path.GetTempPath(), "default-host-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_runtime);
            SettingsService.ResetForTests();
            SettingsService.Init(Path.Combine(_runtime, "settings.json"), null);
            _go = new GameObject("host");
            _host = _go.AddComponent<CharacterHost>();
        }

        [TearDown]
        public void TearDown()
        {
            _host.Shutdown();
            UnityEngine.Object.DestroyImmediate(_go);   // using System과의 'Object' 모호성 회피
            SettingsService.ResetForTests();
            if (Directory.Exists(_runtime)) Directory.Delete(_runtime, true);
        }

        /// <summary>기본 캐릭터 폴더를 복제해 가져오기 경로로 두 번째 캐릭터를 등록한다(매니페스트를 지워 자동 매핑을 태운다).</summary>
        ImportResult ImportCloneOfDefault(string cloneName)
        {
            var clone = Path.Combine(_runtime, cloneName);
            CharacterLibrary.CopyDirectory(Path.Combine(_runtime, "Characters", CharacterPaths.DefaultId), clone);
            var model3 = _host.Current.Manifest.model3;   // 루시아면 멜리사3.model3.json, 히요리면 hiyori_free_t08.model3.json
            File.Delete(Path.Combine(clone, CharacterManifest.FileName));
            return _host.Library.Import(Path.Combine(clone, model3));
        }

        [Test]
        public void Initialize_LoadsCurrentId_DefaultCharacter_AndRaisesEvent()
        {
            int raised = 0; LoadedCharacter got = null;
            _host.CharacterChanged += c => { raised++; got = c; };
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, DefaultPack.PackRoot);
            Assert.IsNotNull(_host.Current);
            Assert.AreEqual(CharacterPaths.DefaultId, _host.Current.Id);
            Assert.AreEqual(1, raised);
            Assert.AreSame(_host.Current, got);
            Assert.AreEqual(CharacterPaths.DefaultId, SettingsService.Current.characters.currentId);
            Assert.IsTrue(Directory.Exists(Path.Combine(_runtime, "Characters", CharacterPaths.DefaultId)));
        }

        [Test]
        public void Initialize_UnknownCurrentId_FallsBackToDefault()
        {
            SettingsService.Current.characters.currentId = "Nope";
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, DefaultPack.PackRoot);
            Assert.AreEqual(CharacterPaths.DefaultId, _host.Current.Id);
            Assert.AreEqual(CharacterPaths.DefaultId, SettingsService.Current.characters.currentId);
        }

        [Test]
        public void SwitchToSync_ReplacesModel_DisposesPrevious_SavesCurrentId()
        {
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, DefaultPack.PackRoot);
            // 두 번째 캐릭터 = 기본 캐릭터 복제(가져오기 경로로 등록)
            var imported = ImportCloneOfDefault("Clone");
            Assert.IsTrue(imported.Success, imported.Error);
            var prevRoot = _host.Current.Root;
            int raised = 0; _host.CharacterChanged += _ => raised++;
            Assert.IsTrue(_host.SwitchToSync(imported.Entry.Id, out var err), err);
            Assert.AreEqual(imported.Entry.Id, _host.Current.Id);
            Assert.AreEqual(1, raised);
            Assert.IsTrue(prevRoot == null);   // 파괴됨(Unity null)
            Assert.AreEqual(imported.Entry.Id, SettingsService.Current.characters.currentId);
        }

        [Test]
        public void CharacterChanged_HandlerThrows_OtherHandlersStillRun()
        {
            LogAssert.Expect(LogType.Exception, new Regex("핸들러 폭발"));
            bool second = false;
            _host.CharacterChanged += _ => throw new InvalidOperationException("핸들러 폭발");
            _host.CharacterChanged += _ => second = true;
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, DefaultPack.PackRoot);
            Assert.IsNotNull(_host.Current, "핸들러 예외가 로드 자체를 되돌리면 안 된다");
            Assert.IsTrue(second, "앞 핸들러의 예외가 뒤 핸들러를 막으면 안 된다");
        }

        [Test]
        public void Shutdown_ClearsCurrentAndUnlocksLoading()
        {
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, DefaultPack.PackRoot);
            _host.Shutdown();
            Assert.IsNull(_host.Current);
            Assert.IsFalse(_host.IsLoading);
            _host.Shutdown();   // 멱등 — 두 번 불러도 안전
            Assert.IsNull(_host.Current);
        }

        [Test]
        public void SwitchToSync_Failure_KeepsCurrent()
        {
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, DefaultPack.PackRoot);
            var before = _host.Current;
            Assert.IsFalse(_host.SwitchToSync("Missing", out var err));
            Assert.IsNotEmpty(err);
            Assert.AreSame(before, _host.Current);
            Assert.AreEqual(CharacterPaths.DefaultId, SettingsService.Current.characters.currentId);
        }

        /// <summary>
        /// 부팅 Adopt는 저장된 id를 그대로 다시 싣는 게 보통이다 — 같은 값이면 settings.json을 다시 쓰지 않는다.
        /// </summary>
        [Test]
        public void Initialize_DoesNotRewriteSettings_WhenCurrentIdUnchanged()
        {
            SettingsService.Current.characters.currentId = CharacterPaths.DefaultId;
            Assert.IsTrue(SettingsService.Save());
            var path = SettingsService.FilePath;
            var before = File.GetLastWriteTimeUtc(path);
            System.Threading.Thread.Sleep(30);
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, DefaultPack.PackRoot);
            Assert.AreEqual(CharacterPaths.DefaultId, _host.Current.Id);
            Assert.AreEqual(before, File.GetLastWriteTimeUtc(path), "currentId가 같으면 부팅 Adopt가 settings.json을 다시 쓰지 않는다");
        }

        /// <summary>id가 실제로 바뀌면 저장은 일어난다(생략 최적화가 교체를 잃어버리면 안 된다).</summary>
        [Test]
        public void SwitchToSync_DifferentId_WritesSettings()
        {
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, DefaultPack.PackRoot);
            var imported = ImportCloneOfDefault("Clone2");
            Assert.IsTrue(imported.Success, imported.Error);
            Assert.IsTrue(SettingsService.Save());
            var before = File.GetLastWriteTimeUtc(SettingsService.FilePath);
            System.Threading.Thread.Sleep(30);
            Assert.IsTrue(_host.SwitchToSync(imported.Entry.Id, out var err), err);
            Assert.AreNotEqual(before, File.GetLastWriteTimeUtc(SettingsService.FilePath));
            Assert.AreEqual(imported.Entry.Id, SettingsService.Current.characters.currentId);
        }

        [Test]
        public void NotifyEmotionImageChanged_RaisesPerHandler_IsolatesExceptions()
        {
            var got = new System.Collections.Generic.List<string>();
            _host.EmotionImageChanged += s => got.Add("a:" + s);
            _host.EmotionImageChanged += s => throw new InvalidOperationException("boom");
            _host.EmotionImageChanged += s => got.Add("b:" + s);
            LogAssert.Expect(LogType.Exception, new Regex("boom"));
            _host.NotifyEmotionImageChanged(EmotionImageSlots.Happy);
            CollectionAssert.AreEqual(new[] { "a:Happy", "b:Happy" }, got);
            // 널을 넘겨도 발행 경로 자체는 죽지 않는다 — 구독된 폭발 핸들러는 여전히 던지므로(핸들러가 걸러야 하는 값이다) 동일하게 격리·로그된다.
            LogAssert.Expect(LogType.Exception, new Regex("boom"));
            _host.NotifyEmotionImageChanged(null);
        }
    }
}
