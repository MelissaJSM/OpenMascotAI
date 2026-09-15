using System.IO;
using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    public class SettingsServiceTests
    {
        string _dir;
        string _path;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(),
                "lucia-svc-test-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _path = Path.Combine(_dir, "settings.json");
            SettingsService.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            SettingsService.ResetForTests();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        [Test]
        public void Init_NoFileNoLegacy_CreatesDefaultsAndSavesFile()
        {
            SettingsService.Init(_path, legacy: null);
            Assert.IsNotNull(SettingsService.Current);
            Assert.AreEqual(3, SettingsService.Current.graphics.presetId);
            Assert.IsTrue(File.Exists(_path), "기본값으로 파일을 즉시 생성");
        }

        [Test]
        public void Init_WithLegacy_MigratesAndDeletesLegacyKeys()
        {
            var legacy = new FakeLegacySource();
            legacy.Data["presetIndex"] = 5;
            SettingsService.Init(_path, legacy);
            Assert.AreEqual(5, SettingsService.Current.graphics.presetId);
            Assert.IsFalse(legacy.HasKey("presetIndex"), "마이그레이션 후 1차 키 삭제");
            Assert.IsTrue(File.Exists(_path));
        }

        [Test]
        public void Init_WithLegacyPosition_ScalesToMeters_AndWritesV5File()
        {
            var legacy = new FakeLegacySource();
            legacy.Data["Live2D_X"] = 1000f; legacy.Data["Live2D_Y"] = -500f; legacy.Data["Live2D_Z"] = 0f;
            SettingsService.Init(_path, legacy);
            Assert.AreEqual(5, SettingsService.Current.version);
            var lucia = SettingsService.Current.FindCharacterState("Lucia");
            Assert.IsTrue(lucia.hasPosition);
            Assert.AreEqual(1f, lucia.posX, 1e-6f);
            Assert.AreEqual(-0.5f, lucia.posY, 1e-6f);
            StringAssert.Contains("\"version\": 5", File.ReadAllText(_path));   // 마이그레이션 직후 저장된 파일도 v5
            Assert.AreEqual("ko", SettingsService.Current.misc.uiLanguage);    // PlayerPrefs 이관도 기존 설치 — 한국어 유지
        }

        [Test]
        public void Init_ExistingFile_LoadsAndIgnoresLegacy()
        {
            var pre = new AppSettings();
            pre.voice.micDevice = "파일우선";
            SettingsStore.Save(_path, pre);
            var legacy = new FakeLegacySource();
            legacy.Data["MicDevice"] = "레거시";
            SettingsService.Init(_path, legacy);
            Assert.AreEqual("파일우선", SettingsService.Current.voice.micDevice);
            Assert.IsTrue(legacy.HasKey("MicDevice"), "파일이 있으면 레거시는 건드리지 않는다");
        }

        [Test]
        public void Init_V1File_UpgradesToV5_AndPersistsOnSave()
        {
            File.WriteAllText(_path, "{\"version\":1,\"character\":{\"scaleFactor\":1.25,\"hasPosition\":true,\"posX\":1,\"posY\":2,\"posZ\":3}}");
            SettingsService.Init(_path, null);
            Assert.AreEqual(5, SettingsService.Current.version);
            var st = SettingsService.Current.FindCharacterState("Lucia");
            Assert.IsNotNull(st);
            Assert.AreEqual(1.25f, st.scaleFactor, 1e-5f);
            Assert.IsTrue(st.hasPosition);
            Assert.AreEqual(0.001f, st.posX, 1e-7f);   // v1 posX 1 → v3 ÷1000
#pragma warning disable 618   // v1 이관 전용 필드를 일부러 검사하는 자리
            Assert.AreEqual(0f, SettingsService.Current.character.scaleFactor);
#pragma warning restore 618
            Assert.IsTrue(SettingsService.Save());
            StringAssert.Contains("\"version\": 5", File.ReadAllText(_path));
        }

        [Test]
        public void Draft_CommitPersists_CancelDiscards()
        {
            SettingsService.Init(_path, null);
            var draft = SettingsService.BeginDraft();
            Assert.AreNotSame(SettingsService.Current, draft, "딥카피여야 한다");
            draft.voice.micDevice = "드래프트";
            Assert.AreEqual("default", SettingsService.Current.voice.micDevice, "커밋 전 Current 불변");

            SettingsService.CommitDraft();
            Assert.AreEqual("드래프트", SettingsService.Current.voice.micDevice);
            Assert.IsNull(SettingsService.Draft);
            Assert.AreEqual("드래프트", SettingsStore.Load(_path).voice.micDevice, "커밋은 즉시 저장");

            var d2 = SettingsService.BeginDraft();
            d2.voice.micDevice = "버릴값";
            SettingsService.CancelDraft();
            Assert.IsNull(SettingsService.Draft);
            Assert.AreEqual("드래프트", SettingsService.Current.voice.micDevice);
        }

        [Test]
        public void Draft_DeepCopy_NestedGraphicsIndependent()
        {
            SettingsService.Init(_path, null);
            var draft = SettingsService.BeginDraft();
            draft.graphics.custom.antiMode = 4;
            draft.windows.Add(new WindowRect { id = "Win_Log", hasPos = true, x = 1f });
            Assert.AreEqual(0, SettingsService.Current.graphics.custom.antiMode);
            Assert.AreEqual(0, SettingsService.Current.windows.Count);
        }

        [Test]
        public void Active_ReturnsDraftWhileEditing_ElseCurrent()
        {
            SettingsService.Init(_path, null);
            Assert.AreSame(SettingsService.Current, SettingsService.Active);
            var draft = SettingsService.BeginDraft();
            Assert.AreSame(draft, SettingsService.Active);
            SettingsService.CancelDraft();
            Assert.AreSame(SettingsService.Current, SettingsService.Active);
        }

        [Test]
        public void ResetToDefaults_ReplacesCurrentAndSaves()
        {
            SettingsService.Init(_path, null);
            SettingsService.Current.voice.micDevice = "지워질값";
            SettingsService.Save();
            SettingsService.ResetToDefaults();
            Assert.AreEqual("default", SettingsService.Current.voice.micDevice);
            Assert.AreEqual("default", SettingsStore.Load(_path).voice.micDevice);
        }

        [Test]
        public void ResetToDefaults_KeepsUiLanguage()
        {
            // 초기화로 화면 언어가 OS 언어로 되돌아가면 지금 읽고 있는 화면이 통째로 바뀐다(스펙 2026-09-15 ui-i18n §9).
            SettingsService.Init(_path, null);
            SettingsService.Current.misc.uiLanguage = "en";
            SettingsService.Save();
            SettingsService.ResetToDefaults();
            Assert.AreEqual("en", SettingsService.Current.misc.uiLanguage);
            Assert.AreEqual("en", SettingsStore.Load(_path).misc.uiLanguage);
        }

        [Test]
        public void Init_V4File_EmptyUiLanguage_BecomesKorean()
        {
            // 기존 설치(파일 있음) — OS 언어와 무관하게 한국어 유지(스펙 2026-09-15 ui-i18n §9).
            File.WriteAllText(_path, "{\"version\":4}");
            SettingsService.Init(_path, null);
            Assert.AreEqual("ko", SettingsService.Current.misc.uiLanguage);
            Assert.AreEqual(5, SettingsService.Current.version);
        }

        [Test]
        public void Init_V4File_WithEnglish_StaysEnglish()
        {
            File.WriteAllText(_path, "{\"version\":4,\"misc\":{\"uiLanguage\":\"en\"}}");
            SettingsService.Init(_path, null);
            Assert.AreEqual("en", SettingsService.Current.misc.uiLanguage);
            Assert.AreEqual(5, SettingsService.Current.version);
        }

        [Test]
        public void Init_NoFile_LeavesUiLanguageUndecided_SoOsDecides()
        {
            // 새 설치 = 파일 없음 → 기본값(version=CurrentVersion)이라 v5 채우기를 타지 않는다.
            SettingsService.Init(_path, legacy: null);
            Assert.AreEqual("", SettingsService.Current.misc.uiLanguage);
        }

        [Test]
        public void Init_MigrationSaveFails_KeepsLegacyKeys()
        {
            // 존재하지 않는 하위 디렉터리 → SettingsStore.Save가 조용히 실패(경고 로그)
            var badPath = Path.Combine(_dir, "no-such-subdir", "settings.json");
            var legacy = new FakeLegacySource();
            legacy.Data["presetIndex"] = 5;
            SettingsService.Init(badPath, legacy);
            Assert.IsTrue(legacy.HasKey("presetIndex"), "저장 실패 시 레거시 키 보존 — 다음 부팅 재마이그레이션");
            Assert.AreEqual(5, SettingsService.Current.graphics.presetId, "메모리 값은 마이그레이션 결과 유지");
        }
        [Test]
        public void Init_LoadedFile_IsNormalized()
        {
            // 범위 밖 저장값(구식·수동 편집)은 로드 직후 클램프되어야 한다 — Store.Save는 정규화하지 않는다.
            var pre = new AppSettings();
            pre.chat.iconFade = 2;
            pre.graphics.presetId = 99;
#pragma warning disable 618   // v1 이관 전용 필드를 일부러 검사하는 자리
            pre.character.posX = float.NaN; pre.character.hasPosition = true;
#pragma warning restore 618
            SettingsStore.Save(_path, pre);
            SettingsService.Init(_path, null);
            Assert.AreEqual(1, SettingsService.Current.chat.iconFade);
            Assert.AreEqual(GraphicsSettings.CustomPresetId, SettingsService.Current.graphics.presetId);
#pragma warning disable 618   // v1 이관 전용 필드를 일부러 검사하는 자리
            Assert.IsFalse(SettingsService.Current.character.hasPosition, "NaN 위치 → 미설정");
#pragma warning restore 618
        }

        [Test]
        public void Init_CorruptFileNoLegacy_KeepsBakAndRegeneratesDefaults()
        {
            File.WriteAllText(_path, "{ this is not json");
            SettingsService.Init(_path, null);
            Assert.IsTrue(File.Exists(_path + ".bak"), "손상 원본은 .bak으로 보존");
            Assert.AreEqual("{ this is not json", File.ReadAllText(_path + ".bak"));
            Assert.IsNotNull(SettingsService.Current);
            Assert.AreEqual(3, SettingsService.Current.graphics.presetId, "기본값 재생성");
            Assert.IsNotNull(SettingsStore.Load(_path), "정상 파일로 재생성됨");
        }

        [Test]
        public void Init_MigrationSucceeds_FlushesLegacySource()
        {
            var legacy = new FakeLegacySource();
            legacy.Data["presetIndex"] = 5;
            SettingsService.Init(_path, legacy);
            Assert.GreaterOrEqual(legacy.FlushCount, 1, "삭제 직후 flush — 비정상 종료에도 삭제 확정");
        }

        [Test]
        public void Init_MigrationSaveFails_DoesNotDeleteOrFlush()
        {
            var badPath = Path.Combine(_dir, "no-such-subdir", "settings.json");
            var legacy = new FakeLegacySource();
            legacy.Data["presetIndex"] = 5;
            SettingsService.Init(badPath, legacy);
            Assert.AreEqual(0, legacy.Deleted.Count, "저장 실패 시 삭제 없음");
        }

        [Test]
        public void CarryOverExternalFields_PreservesExternalWriters_KeepsDraftEdits()
        {
            // 설정창 밖에서 Current에 직접 기록되는 필드(트레이 도킹·서버 캐릭터명·잠금·창·캐릭터 배치)는
            // 커밋 시 Draft로 이월돼야 하고, 설정창이 편집하는 필드는 Draft 값이 이겨야 한다.
            var cur = new AppSettings();
            var draft = SettingsService.Clone(cur);
            // 설정창 편집(Draft만)
            draft.character.idleMotion = false;
            draft.server.ip = "10.0.0.2";
            draft.voice.micDevice = "편집";
            draft.update.checkOnStartup = false;
            // 설정창 밖 기록(Current만)
            cur.misc.statusDockLeft = true;
            cur.voice.callName = "서버가바꾼이름";
            cur.locking.lockingOn = true; cur.locking.pwHash = "h";
            cur.Window("Win_Log").hasPos = true; cur.Window("Win_Log").x = 42f;
            var luciaState = cur.CharacterState("Lucia");
            luciaState.hasPosition = true; luciaState.posX = 1f; luciaState.posY = 2f; luciaState.posZ = 3f;
            luciaState.scaleFactor = 1.5f;
            cur.update.skippedVersion = "v9.9.9";
            cur.update.pendingTag = "v9.9.9";
            cur.server.ip = "외부";   // 서버 IP는 의도적으로 비이월(설정창 입력 우선)

            SettingsService.CarryOverExternalFields(cur, draft);

            Assert.IsTrue(draft.misc.statusDockLeft);
            Assert.AreEqual("서버가바꾼이름", draft.voice.callName);
            Assert.IsTrue(draft.locking.lockingOn); Assert.AreEqual("h", draft.locking.pwHash);
            Assert.AreEqual(42f, draft.Window("Win_Log").x);
            var draftLucia = draft.FindCharacterState("Lucia");
            Assert.IsNotNull(draftLucia);
            Assert.IsTrue(draftLucia.hasPosition);
            Assert.AreEqual(1f, draftLucia.posX); Assert.AreEqual(2f, draftLucia.posY); Assert.AreEqual(3f, draftLucia.posZ);
            Assert.AreEqual(1.5f, draftLucia.scaleFactor);
            Assert.AreEqual("v9.9.9", draft.update.skippedVersion);
            Assert.AreEqual("v9.9.9", draft.update.pendingTag, "pendingTag는 탭이 Current에 직접 기록 — 이월");
            Assert.IsFalse(draft.update.checkOnStartup, "checkOnStartup은 설정창 토글이 Draft를 편집 — Draft 값 유지");
            // Draft 편집은 보존
            Assert.IsFalse(draft.character.idleMotion, "character 섹션 통째 이월 금지 — 편집 필드 보존");
            Assert.AreEqual("10.0.0.2", draft.server.ip, "서버 IP는 비이월");
            Assert.AreEqual("편집", draft.voice.micDevice);
        }

        [Test]
        public void CarryOverExternalFields_NullSafe()
        {
            Assert.DoesNotThrow(() => SettingsService.CarryOverExternalFields(null, new AppSettings()));
            Assert.DoesNotThrow(() => SettingsService.CarryOverExternalFields(new AppSettings(), null));
        }
        [Test]
        public void Init_UnreadableFile_UsesInMemoryDefaults_WithoutOverwritingOrMigrating()
        {
            // 일시적 IO 실패(공유 위반)로 못 읽은 정상 파일을 기본값으로 덮어쓰거나
            // 레거시를 재마이그레이션하면 안 된다 — 메모리 기본값으로만 기동한다.
            var pre = new AppSettings(); pre.voice.micDevice = "정상파일";
            SettingsStore.Save(_path, pre);
            var legacy = new FakeLegacySource();
            legacy.Data["presetIndex"] = 5;
            using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                SettingsService.Init(_path, legacy);
                Assert.IsNotNull(SettingsService.Current, "기동은 계속된다");
            }
            Assert.AreEqual("정상파일", SettingsStore.Load(_path).voice.micDevice, "파일 무손상");
            Assert.IsFalse(File.Exists(_path + ".bak"));
            Assert.IsTrue(legacy.HasKey("presetIndex"), "레거시 미접촉");
            Assert.AreEqual(3, SettingsService.Current.graphics.presetId, "마이그레이션하지 않은 기본값");
        }

        [Test]
        public void LoadedFromFallback_SetOnlyWhenUnreadable_ClearedByReadableInitSaveAndReset()
        {
            // 부팅 자동 저장(LocBootstrap의 언어 채우기 등)이 못 읽은 실파일을 기본값으로 덮지 않게 하는 표식.
            SettingsStore.Save(_path, new AppSettings());
            using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                SettingsService.Init(_path, null);
                Assert.IsTrue(SettingsService.LoadedFromFallback, "읽기 실패 분기 → 표식");
                Assert.IsFalse(SettingsService.Save(), "잠긴 동안 저장 실패");
                Assert.IsTrue(SettingsService.LoadedFromFallback, "저장 실패는 표식 유지");
            }
            Assert.IsTrue(SettingsService.Save(), "잠금 해제 뒤 명시적 저장 성공");
            Assert.IsFalse(SettingsService.LoadedFromFallback, "저장 성사 → 해제");

            using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                SettingsService.Init(_path, null);
            Assert.IsTrue(SettingsService.LoadedFromFallback);
            SettingsService.Init(_path, null);
            Assert.IsFalse(SettingsService.LoadedFromFallback, "정상 로드 → 해제");

            using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                SettingsService.Init(_path, null);
            SettingsService.ResetForTests();
            Assert.IsFalse(SettingsService.LoadedFromFallback, "ResetForTests → 해제");
        }

        [Test]
        public void LoadedFromFallback_FalseForMissingAndCorruptFiles()
        {
            SettingsService.Init(_path, null);
            Assert.IsFalse(SettingsService.LoadedFromFallback, "파일 없음(기본값 생성)");
            File.WriteAllText(_path, "{ this is not json");
            SettingsService.Init(_path, null);
            Assert.IsFalse(SettingsService.LoadedFromFallback, "손상 파일(.bak 보존 뒤 재생성)");
        }
    }
}
