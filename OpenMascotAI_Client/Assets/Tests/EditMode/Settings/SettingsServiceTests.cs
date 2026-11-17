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
        public void Init_WithLegacyPosition_ScalesToMeters_AndWritesCurrentVersionFile()
        {
            var legacy = new FakeLegacySource();
            legacy.Data["Live2D_X"] = 1000f; legacy.Data["Live2D_Y"] = -500f; legacy.Data["Live2D_Z"] = 0f;
            SettingsService.Init(_path, legacy);
            Assert.AreEqual(6, SettingsService.Current.version);
            var lucia = SettingsService.Current.FindCharacterState("Lucia");
            Assert.IsTrue(lucia.hasPosition);
            Assert.AreEqual(1f, lucia.posX, 1e-6f);
            Assert.AreEqual(-0.5f, lucia.posY, 1e-6f);
            StringAssert.Contains("\"version\": 6", File.ReadAllText(_path));   // 마이그레이션 직후 저장된 파일도 현재 버전(v6)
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
        public void Init_V1File_UpgradesToCurrentVersion_AndPersistsOnSave()
        {
            File.WriteAllText(_path, "{\"version\":1,\"character\":{\"scaleFactor\":1.25,\"hasPosition\":true,\"posX\":1,\"posY\":2,\"posZ\":3}}");
            SettingsService.Init(_path, null);
            Assert.AreEqual(6, SettingsService.Current.version);
            var st = SettingsService.Current.FindCharacterState("Lucia");
            Assert.IsNotNull(st);
            Assert.AreEqual(1.25f, st.scaleFactor, 1e-5f);
            Assert.IsTrue(st.hasPosition);
            Assert.AreEqual(0.001f, st.posX, 1e-7f);   // v1 posX 1 → v3 ÷1000
#pragma warning disable 618   // v1 이관 전용 필드를 일부러 검사하는 자리
            Assert.AreEqual(0f, SettingsService.Current.character.scaleFactor);
#pragma warning restore 618
            Assert.IsTrue(SettingsService.Save());
            StringAssert.Contains("\"version\": 6", File.ReadAllText(_path));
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
            Assert.AreEqual(6, SettingsService.Current.version);
        }

        [Test]
        public void Init_V4File_WithEnglish_StaysEnglish()
        {
            File.WriteAllText(_path, "{\"version\":4,\"misc\":{\"uiLanguage\":\"en\"}}");
            SettingsService.Init(_path, null);
            Assert.AreEqual("en", SettingsService.Current.misc.uiLanguage);
            Assert.AreEqual(6, SettingsService.Current.version);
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
            pre.chat.iconFade = 9;   // 범위 밖 → 근접(1)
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
        public void CarryOverExternalFields_KeepsLastFeatureState_ButRestoreToggleIsDraftEdited()
        {
            // 마지막 마이크·리얼톡 상태는 트레이·자비스 토글이 Current에 직접 기록한다(D27) — 설정창 확인이 되돌리면 안 된다.
            // "시작할 때 마지막 상태로 켜기" 토글 자체는 설정창(기타 탭)이 Draft를 편집한다.
            var cur = new AppSettings();
            var draft = SettingsService.Clone(cur);
            cur.misc.lastMicOn = true;
            cur.misc.lastRealTalkOn = true;
            draft.misc.restoreLastState = true;

            SettingsService.CarryOverExternalFields(cur, draft);

            Assert.IsTrue(draft.misc.lastMicOn);
            Assert.IsTrue(draft.misc.lastRealTalkOn);
            Assert.IsTrue(draft.misc.restoreLastState, "옵션 토글은 Draft 값 유지");
        }

        [Test]
        public void NewInstall_FrameLimitIs60Fps()
        {
            SettingsService.Init(_path, legacy: null);
            Assert.AreEqual(60, GraphicsRules.TargetFps(SettingsService.Current.graphics.frameLimit), "새 설치 기본 60fps(결정 G1)");
        }

        [Test]
        public void ExistingFile_KeepsSavedFrameLimit_NoMigration()
        {
            // 기본값을 60fps로 바꿔도 이미 저장된 값(구 기본 0.3 = 111fps 포함)은 그대로다 — 기본값 변경은 새 설치에만(결정 G1).
            // 로드(Init) 자체는 값을 옮기지 않는다 — 저사양 프리셋의 일회 이관은 부팅 이음매의 MigrateLegacyFrameLimit 몫이고 High는 대상도 아니다(K11).
            File.WriteAllText(_path, "{\"version\":5,\"graphics\":{\"presetId\":3,\"frameLimit\":0.3}}");
            SettingsService.Init(_path, null);
            Assert.AreEqual(0.3f, SettingsService.Current.graphics.frameLimit, 1e-6f);
            Assert.AreEqual(111, GraphicsRules.TargetFps(SettingsService.Current.graphics.frameLimit));
            StringAssert.Contains("\"frameLimit\":0.3", File.ReadAllText(_path).Replace(" ", ""), "로드가 파일 값을 바꿔 쓰지 않는다");
        }

        // ── K11: 업데이트 전 저사양 프리셋의 저장 프레임 제한 일회 이관(G18 사용자 확인) ──

        /// <summary>출하 프리셋의 권장 fps(VeryLow 30·Low 45·Medium 60) — 부팅 이음매는 GraphicsPresetLibrary.SuggestedFpsOf를 넘긴다.</summary>
        static int PresetFps(int presetId) => presetId == 0 ? 30 : presetId == 1 ? 45 : presetId == 2 ? 60 : 0;

        [Test]
        public void MigrateLegacyFrameLimit_LowPresetWithOldDefault_SavesPresetFpsAndMarker_Once()
        {
            File.WriteAllText(_path, "{\"version\":5,\"graphics\":{\"presetId\":1,\"frameLimit\":0.3},\"misc\":{\"uiLanguage\":\"ko\"}}");
            SettingsService.Init(_path, null);
            Assert.IsTrue(SettingsService.MigrateLegacyFrameLimit(PresetFps), "옮기고 자동 저장");
            Assert.AreEqual(45, GraphicsRules.TargetFps(SettingsService.Current.graphics.frameLimit), "Low → 45fps(고를 때와 같은 값)");
            var onDisk = SettingsStore.Load(_path);
            Assert.AreEqual(45, GraphicsRules.TargetFps(onDisk.graphics.frameLimit), "파일에도 반영");
            Assert.IsTrue(onDisk.graphics.frameLimitMigrated, "표식 저장");

            // 다음 기동 — 표식이 있어 다시 판정하지 않는다(사용자가 그 뒤 111fps로 되돌려도 그대로다).
            onDisk.graphics.frameLimit = 0.3f;
            SettingsStore.Save(_path, onDisk);
            SettingsService.Init(_path, null);
            Assert.IsFalse(SettingsService.MigrateLegacyFrameLimit(PresetFps), "할 일 없음 — 저장도 하지 않는다");
            Assert.AreEqual(111, GraphicsRules.TargetFps(SettingsService.Current.graphics.frameLimit));
        }

        [Test]
        public void MigrateLegacyFrameLimit_HighPreset_KeepsSavedValue_ButStoresMarker()
        {
            File.WriteAllText(_path, "{\"version\":5,\"graphics\":{\"presetId\":3,\"frameLimit\":0.3},\"misc\":{\"uiLanguage\":\"ko\"}}");
            SettingsService.Init(_path, null);
            Assert.IsTrue(SettingsService.MigrateLegacyFrameLimit(PresetFps), "표식만 세우고 저장");
            var onDisk = SettingsStore.Load(_path);
            Assert.AreEqual(111, GraphicsRules.TargetFps(onDisk.graphics.frameLimit), "High는 K4 전에도 111fps — 그대로");
            Assert.IsTrue(onDisk.graphics.frameLimitMigrated);
        }

        [Test]
        public void MigrateLegacyFrameLimit_NewInstall_KeepsTheDefault_AndMarks()
        {
            SettingsService.Init(_path, null);
            Assert.IsTrue(SettingsService.CreatedThisSession, "전제: 새 설치의 첫 실행");
            Assert.IsTrue(SettingsService.MigrateLegacyFrameLimit(PresetFps));
            Assert.AreEqual(60, GraphicsRules.TargetFps(SettingsService.Current.graphics.frameLimit), "새 설치 기본 60fps 그대로");
            Assert.IsTrue(SettingsStore.Load(_path).graphics.frameLimitMigrated, "새 설치는 판정할 것이 없다 — 표식만");
        }

        [Test]
        public void MigrateLegacyFrameLimit_FallbackSession_TouchesNeitherMemoryNorFile()
        {
            // 못 읽은 세션의 Current는 기본값이라 실제 설정이 아니다 — 판정하지 않고, 파일도 그대로 둔다(다음 정상 기동에 판정).
            var pre = new AppSettings();
            pre.graphics.presetId = 0;
            pre.graphics.frameLimit = 0.3f;
            SettingsStore.Save(_path, pre);
            using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                SettingsService.Init(_path, null);
            Assert.IsTrue(SettingsService.LoadedFromFallback, "전제: 폴백 세션");
            Assert.IsFalse(SettingsService.MigrateLegacyFrameLimit(PresetFps));
            Assert.IsFalse(SettingsService.Current.graphics.frameLimitMigrated, "메모리 기본값에 표식을 세우지 않는다");
            var onDisk = SettingsStore.Load(_path);
            Assert.AreEqual(0, onDisk.graphics.presetId);
            Assert.AreEqual(0.3f, onDisk.graphics.frameLimit, 1e-6f, "파일 불변");
            Assert.IsFalse(onDisk.graphics.frameLimitMigrated);

            SettingsService.Init(_path, null);   // 잠금이 풀린 다음 기동
            Assert.IsTrue(SettingsService.MigrateLegacyFrameLimit(PresetFps));
            Assert.AreEqual(30, GraphicsRules.TargetFps(SettingsStore.Load(_path).graphics.frameLimit), "VeryLow → 30fps");
        }

        [Test]
        public void MigrateLegacyFrameLimit_UnknownPresetFps_DefersWithoutWriting()
        {
            File.WriteAllText(_path, "{\"version\":5,\"graphics\":{\"presetId\":2,\"frameLimit\":0.3},\"misc\":{\"uiLanguage\":\"ko\"}}");
            SettingsService.Init(_path, null);
            Assert.IsFalse(SettingsService.MigrateLegacyFrameLimit(null), "프리셋 라이브러리 없음 — 미룬다");
            StringAssert.DoesNotContain("frameLimitMigrated", File.ReadAllText(_path), "파일을 다시 쓰지 않았다");
            Assert.AreEqual(0.3f, SettingsService.Current.graphics.frameLimit, 1e-6f);
        }

        [Test]
        public void MigrateLegacyFrameLimit_JudgesOnlyOnFirstCallAfterLoad()
        {
            // 부팅 이음매는 설정창을 열 때도 지난다 — 그때 Current의 값만 옮기면 확인이 Draft로 덮어 값은 되돌고 표식만 남는다. 판정은 로드 뒤 첫 호출뿐.
            File.WriteAllText(_path, "{\"version\":5,\"graphics\":{\"presetId\":0,\"frameLimit\":0.3},\"misc\":{\"uiLanguage\":\"ko\"}}");
            SettingsService.Init(_path, null);
            Assert.IsFalse(SettingsService.MigrateLegacyFrameLimit(null), "첫 호출 — 권장 fps를 몰라 미뤘다");
            SettingsService.BeginDraft();
            Assert.IsFalse(SettingsService.MigrateLegacyFrameLimit(PresetFps), "같은 세션의 다음 호출(설정창 열기)은 판정하지 않는다");
            Assert.AreEqual(0.3f, SettingsService.Current.graphics.frameLimit, 1e-6f);
            Assert.IsFalse(SettingsService.Current.graphics.frameLimitMigrated);
            SettingsService.CancelDraft();

            SettingsService.Init(_path, null);   // 다음 기동
            Assert.IsTrue(SettingsService.MigrateLegacyFrameLimit(PresetFps));
            Assert.AreEqual(30, GraphicsRules.TargetFps(SettingsService.Current.graphics.frameLimit));
        }

        [Test]
        public void CarryOverExternalFields_KeepsFrameLimitMarker_ButFrameLimitIsDraftEdited()
        {
            // 표식은 부팅 이음매가 Current에 세운다 — 설정창 확인이 되돌리면 다음 기동에 다시 판정한다. 프레임 제한 값은 그래픽 탭이 Draft를 편집한다.
            var cur = new AppSettings();
            var draft = SettingsService.Clone(cur);
            cur.graphics.frameLimitMigrated = true;
            draft.graphics.frameLimit = 0.5f;

            SettingsService.CarryOverExternalFields(cur, draft);

            Assert.IsTrue(draft.graphics.frameLimitMigrated);
            Assert.AreEqual(0.5f, draft.graphics.frameLimit, 1e-6f, "슬라이더 편집은 Draft 값 유지");
        }

        [Test]
        public void HasUnsavedChanges_IgnoresFrameLimitMarker()
        {
            var cur = new AppSettings();
            var draft = SettingsService.Clone(cur);
            cur.graphics.frameLimitMigrated = true;   // 설정창을 연 뒤 세워졌다(이미 저장됨)
            Assert.IsFalse(SettingsService.HasUnsavedChanges(cur, draft), "이관 표식은 미저장 변경이 아니다");
            draft.graphics.frameLimit = 0.5f;
            Assert.IsTrue(SettingsService.HasUnsavedChanges(cur, draft), "프레임 제한 슬라이더는 미저장 변경");
        }

        [Test]
        public void RestoreLastState_DefaultsOff_AndOldFilesReadAsOff()
        {
            Assert.IsFalse(new AppSettings().misc.restoreLastState, "기본 꺼짐");
            File.WriteAllText(_path, "{\"version\":5,\"misc\":{\"uiLanguage\":\"ko\"}}");
            SettingsService.Init(_path, null);
            Assert.IsFalse(SettingsService.Current.misc.restoreLastState);
            Assert.IsFalse(SettingsService.Current.misc.lastMicOn);
            Assert.IsFalse(SettingsService.Current.misc.lastRealTalkOn);
        }

        // ── K8: 조용한 모드·하루 첫 인사·접속 토큰 ──

        [Test]
        public void K8Fields_Defaults_AndOldFilesReadAsDefaults()
        {
            var d = new AppSettings();
            Assert.IsFalse(d.misc.quietMode, "조용한 모드 기본 꺼짐");
            Assert.IsTrue(d.misc.dailyGreeting, "하루 첫 인사 기본 켬(결정 G11)");
            Assert.AreEqual("", d.misc.lastGreetingDate);
            Assert.AreEqual("", d.server.accessToken, "토큰 기본 없음(같은 컴퓨터 서버는 토큰 없이 통과)");
            // 새 키가 없는 기존 파일 — 기본값으로 읽히고 다른 값은 그대로다.
            File.WriteAllText(_path, "{\"version\":5,\"server\":{\"ip\":\"10.0.0.2\",\"port\":\"3545\"},\"misc\":{\"uiLanguage\":\"ko\"}}");
            SettingsService.Init(_path, null);
            Assert.IsFalse(SettingsService.Current.misc.quietMode);
            Assert.IsTrue(SettingsService.Current.misc.dailyGreeting);
            Assert.AreEqual("", SettingsService.Current.misc.lastGreetingDate);
            Assert.AreEqual("", SettingsService.Current.server.accessToken);
            Assert.AreEqual("10.0.0.2", SettingsService.Current.server.ip);
        }

        [Test]
        public void CarryOverExternalFields_KeepsQuietModeAndGreetingDate_ButTokenAndGreetingToggleAreDraftEdited()
        {
            // 조용한 모드는 트레이 토글, 마지막 인사 날짜는 greeting_result가 Current에 직접 기록 — 설정창 확인이 되돌리면 안 된다.
            // 하루 첫 인사 토글(기타 탭)과 접속 토큰(서버 탭)은 설정창이 Draft를 편집한다.
            var cur = new AppSettings();
            var draft = SettingsService.Clone(cur);
            cur.misc.quietMode = true;
            cur.misc.lastGreetingDate = "2026-10-01";
            draft.misc.dailyGreeting = false;
            draft.server.accessToken = "Tok_abcdefghijklmnop1234";

            SettingsService.CarryOverExternalFields(cur, draft);

            Assert.IsTrue(draft.misc.quietMode);
            Assert.AreEqual("2026-10-01", draft.misc.lastGreetingDate);
            Assert.IsFalse(draft.misc.dailyGreeting, "옵션 토글은 Draft 값 유지");
            Assert.AreEqual("Tok_abcdefghijklmnop1234", draft.server.accessToken, "토큰은 서버 주소처럼 설정창 입력이 우선(비이월)");
        }

        [Test]
        public void HasUnsavedChanges_IgnoresQuietToggleAndGreetingRecord()
        {
            var cur = new AppSettings();
            var draft = SettingsService.Clone(cur);
            cur.misc.quietMode = true;              // 트레이에서 켰다(이미 저장됨)
            cur.misc.lastGreetingDate = "2026-10-01";
            Assert.IsFalse(SettingsService.HasUnsavedChanges(cur, draft), "설정창 밖 기록은 미저장 변경이 아니다");
            draft.server.accessToken = "x";
            Assert.IsTrue(SettingsService.HasUnsavedChanges(cur, draft), "토큰 입력은 미저장 변경");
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

        // ── D22: 못 읽은 세션의 자동 저장·명시적 저장 ─────────────────────────────

        /// <summary>정상 파일을 만든 뒤 배타 잠금으로 열어 둔 채 Init — 폴백 세션을 만든다(잠금은 풀고 돌아온다).</summary>
        void InitFallbackSession(string micDevice)
        {
            var pre = new AppSettings(); pre.voice.micDevice = micDevice;
            SettingsStore.Save(_path, pre);
            using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                SettingsService.Init(_path, null);
            Assert.IsTrue(SettingsService.LoadedFromFallback, "전제: 폴백 세션");
        }

        string[] UnreadableBackups() => Directory.GetFiles(_dir, "settings.json.unreadable-*.bak");

        [Test]
        public void SaveAuto_InFallbackSession_SkipsAndLeavesFileUntouched()
        {
            // 부팅 자동 저장(헬스 OK의 캐릭터명·잠금 기본 비밀번호·사운드 장치 가져오기)이 못 읽은 실파일을 기본값으로 덮으면 안 된다.
            InitFallbackSession("정상파일");
            SettingsService.Current.voice.callName = "서버가준이름";
            Assert.IsFalse(SettingsService.SaveAuto(), "폴백 세션의 자동 저장은 건너뛴다");
            Assert.IsFalse(SettingsService.SaveAuto(), "두 번째도 건너뛴다(경고는 한 번만)");
            Assert.AreEqual("정상파일", SettingsStore.Load(_path).voice.micDevice, "파일 불변");
            Assert.AreEqual(0, UnreadableBackups().Length, "자동 저장은 사본도 만들지 않는다");
            Assert.IsTrue(SettingsService.LoadedFromFallback, "표식 유지");
        }

        [Test]
        public void SaveAuto_InNormalSession_Saves()
        {
            SettingsService.Init(_path, null);
            SettingsService.Current.voice.callName = "자동";
            Assert.IsTrue(SettingsService.SaveAuto());
            Assert.AreEqual("자동", SettingsStore.Load(_path).voice.callName);
        }

        [Test]
        public void Save_InFallbackSession_CopiesOriginalAsideThenWrites()
        {
            // 사용자가 명시적으로 저장(설정창 확인·초기화)하면 쓰기는 하되, 이 세션이 한 번도 반영하지 못한 원본을 먼저 남긴다.
            InitFallbackSession("정상파일");
            SettingsService.Current.voice.micDevice = "사용자선택";
            Assert.IsTrue(SettingsService.Save());

            var baks = UnreadableBackups();
            Assert.AreEqual(1, baks.Length, "원본 사본 1개");
            Assert.AreEqual("정상파일", SettingsStore.Load(baks[0]).voice.micDevice, "사본은 원본 내용");
            Assert.AreEqual("사용자선택", SettingsStore.Load(_path).voice.micDevice, "본파일은 새 값");
            Assert.IsFalse(SettingsService.LoadedFromFallback, "저장 성사 → 폴백 해제");

            Assert.IsTrue(SettingsService.Save(), "해제 뒤 저장은 평소대로");
            Assert.AreEqual(1, UnreadableBackups().Length, "사본은 한 번만");
        }

        [Test]
        public void Save_InFallbackSession_KeepsOneUnreadableCopyPerSession()
        {
            // 원본은 읽히는데 교체는 안 되는 잠금(다른 프로그램이 읽기 공유로 열고 있음) — 사본은 매번 성공하고 저장은 매번 실패해
            // 명시적 저장마다 .unreadable-*.bak이 쌓였다(K2 검토 후속). 첫 사본이 이미 원본을 담고 있으니 세션당 하나면 된다.
            InitFallbackSession("정상파일");
            using (new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                SettingsService.Current.voice.micDevice = "사용자선택";
                Assert.IsFalse(SettingsService.Save(), "교체가 막혀 저장 실패");
                Assert.IsFalse(SettingsService.Save(), "다시 눌러도 실패");
            }
            Assert.AreEqual(1, UnreadableBackups().Length, "세션당 사본 1개");
            Assert.IsTrue(SettingsService.Save(), "잠금이 풀리면 저장");
            Assert.AreEqual(1, UnreadableBackups().Length, "새 사본을 더 만들지 않는다");
            Assert.AreEqual("정상파일", SettingsStore.Load(UnreadableBackups()[0]).voice.micDevice, "사본은 원본 내용");
            Assert.AreEqual("사용자선택", SettingsStore.Load(_path).voice.micDevice);
        }

        [Test]
        public void UnreadableCopyFlag_IsResetForTests()
        {
            InitFallbackSession("정상파일");
            using (new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read))
                SettingsService.Save();
            Assert.AreEqual(1, UnreadableBackups().Length);
            SettingsService.ResetForTests();
            foreach (var b in UnreadableBackups()) File.Delete(b);
            InitFallbackSession("두번째");
            Assert.IsTrue(SettingsService.Save());
            Assert.AreEqual(1, UnreadableBackups().Length, "새 세션은 다시 사본을 남긴다");
        }

        [Test]
        public void FallbackNotice_HasNoPersonName()
        {
            StringAssert.Contains(".bak", SettingsService.FallbackSessionNotice);
            StringAssert.DoesNotContain("멜리사", SettingsService.FallbackSessionNotice);
        }

        [Test]
        public void Save_InFallbackSession_WhileStillLocked_FailsWithoutWriting()
        {
            InitFallbackSession("정상파일");
            using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                SettingsService.Current.voice.micDevice = "못씀";
                Assert.IsFalse(SettingsService.Save(), "여전히 못 읽으면 사본도 못 뜬다 — 쓰지 않는다");
            }
            Assert.AreEqual(0, UnreadableBackups().Length);
            Assert.AreEqual("정상파일", SettingsStore.Load(_path).voice.micDevice, "원본 무손상");
            Assert.IsTrue(SettingsService.LoadedFromFallback, "표식 유지");
        }

        [Test]
        public void ResetToDefaults_InFallbackSession_KeepsOriginalCopy()
        {
            InitFallbackSession("정상파일");
            SettingsService.ResetToDefaults();
            Assert.AreEqual(1, UnreadableBackups().Length, "초기화도 명시적 저장 — 원본 사본을 남긴다");
            Assert.AreEqual("default", SettingsStore.Load(_path).voice.micDevice);
        }

        [Test]
        public void RecordCharacterPosition_InFallbackSession_KeepsFileUntouched()
        {
            // 캐릭터 끌기·배율 조절·가운데로 불러오기는 저장할 뜻이 있는 조작이 아니다 — 못 읽은 실파일을 덮으면 안 된다(D22 검토).
            InitFallbackSession("정상파일");
            Assert.IsFalse(SettingsService.RecordCharacterPosition(1f, 2f, 3f), "폴백 세션은 저장하지 않는다");
            var st = SettingsService.Current.CurrentCharacterState();
            Assert.IsTrue(st.hasPosition, "메모리에는 남는다(이번 세션 동안 쓰인다)");
            Assert.AreEqual(2f, st.posY);
            var onDisk = SettingsStore.Load(_path);
            Assert.AreEqual("정상파일", onDisk.voice.micDevice, "파일 불변");
            Assert.IsNull(onDisk.FindCharacterState(onDisk.characters.currentId), "파일에 위치가 생기지 않는다");
            Assert.AreEqual(0, UnreadableBackups().Length, "사본도 만들지 않는다");
        }

        [Test]
        public void RecordWindowPositionAndSize_InFallbackSession_KeepsFileUntouched()
        {
            // 창 끌기·크기 조절·끄는 도중 창 닫힘(DraggableWindow·WindowResizeGrip)도 자동 기록이다.
            InitFallbackSession("정상파일");
            Assert.IsFalse(SettingsService.RecordWindowPosition("Win_Log", 10f, 20f));
            Assert.IsFalse(SettingsService.RecordWindowSize("Win_Log", 300f, 400f));
            var w = SettingsService.Current.FindWindow("Win_Log");
            Assert.IsTrue(w.hasPos); Assert.IsTrue(w.hasSize);
            Assert.AreEqual(400f, w.h);
            var onDisk = SettingsStore.Load(_path);
            Assert.IsNull(onDisk.FindWindow("Win_Log"), "파일 불변");
            Assert.AreEqual(0, UnreadableBackups().Length);
        }

        [Test]
        public void RecordPositionAndSize_InNormalSession_SaveLikeBefore()
        {
            SettingsService.Init(_path, null);
            Assert.IsTrue(SettingsService.RecordCharacterPosition(1f, 2f, 3f));
            Assert.IsTrue(SettingsService.RecordWindowPosition("Win_Log", 10f, 20f));
            Assert.IsTrue(SettingsService.RecordWindowSize("Win_Log", 300f, 400f));
            var onDisk = SettingsStore.Load(_path);
            var st = onDisk.FindCharacterState(onDisk.characters.currentId);
            Assert.IsNotNull(st); Assert.IsTrue(st.hasPosition); Assert.AreEqual(3f, st.posZ);
            var w = onDisk.FindWindow("Win_Log");
            Assert.AreEqual(20f, w.y); Assert.AreEqual(300f, w.w);
        }

        [Test]
        public void RecordWindow_EmptyId_IsIgnored()
        {
            SettingsService.Init(_path, null);
            Assert.IsFalse(SettingsService.RecordWindowPosition("", 1f, 1f));
            Assert.IsFalse(SettingsService.RecordWindowSize(null, 1f, 1f));
            Assert.AreEqual(0, SettingsService.Current.windows.Count);
        }

        [Test]
        public void MarkUpdateNow_InFallbackSession_RevertsMemory_AndKeepsFileUntouched()
        {
            // [지금 업데이트]가 남기는 값은 재시작을 넘기는 표식뿐이다 — 못 읽은 실파일을 덮지 않고 메모리 값도 되돌린다
            // (남기면 같은 세션의 소프트 재시작(언어 변경 등) 때 인트로가 묻지 않고 업데이트를 진행한다 — K2 재검토 1).
            InitFallbackSession("정상파일");
            var u = SettingsService.Current.update;
            u.skippedVersion = "v1.0.1";
            Assert.IsFalse(SettingsService.MarkUpdateNow("v1.2.0"), "폴백 세션은 저장하지 않는다");
            Assert.AreEqual("", u.pendingTag, "표식을 되돌린다");
            Assert.AreEqual("v1.0.1", u.skippedVersion, "나중에로 건너뛴 기록도 되돌린다");
            var onDisk = SettingsStore.Load(_path);
            Assert.AreEqual("정상파일", onDisk.voice.micDevice, "파일 불변");
            Assert.AreEqual("", onDisk.update.pendingTag);
            Assert.AreEqual(0, UnreadableBackups().Length, "사본도 만들지 않는다");
        }

        [Test]
        public void MarkUpdateNow_InNormalSession_SavesMarker_AndClearsSkippedVersion()
        {
            SettingsService.Init(_path, null);
            SettingsService.Current.update.skippedVersion = "v1.1.0";
            Assert.IsTrue(SettingsService.MarkUpdateNow("v1.2.0"));
            var onDisk = SettingsStore.Load(_path);
            Assert.AreEqual("v1.2.0", onDisk.update.pendingTag);
            Assert.AreEqual("", onDisk.update.skippedVersion, "나중에로 건너뛴 기록도 해제");
        }

        [Test]
        public void MarkUpdateNow_EmptyTag_IsIgnored()
        {
            SettingsService.Init(_path, null);
            Assert.IsFalse(SettingsService.MarkUpdateNow(""));
            Assert.IsFalse(SettingsService.MarkUpdateNow(null));
            Assert.AreEqual("", SettingsService.Current.update.pendingTag);
        }

        [Test]
        public void Save_InFallbackSession_WhenFileWasDeleted_WritesWithoutCopy()
        {
            InitFallbackSession("정상파일");
            File.Delete(_path);
            Assert.IsTrue(SettingsService.Save(), "지워진 원본은 남길 것이 없다");
            Assert.AreEqual(0, UnreadableBackups().Length);
            Assert.IsTrue(File.Exists(_path));
        }

        // ── 미저장 변경 판정(C3) ─────────────────────────────────────────────────
        // 설정창의 "저장하지 않은 변경이 있어요"·닫기 확인 카드가 쓴다. 설정창 밖에서 Current에 바로 쓰는 필드
        // (CarryOverExternalFields 이월 대상)는 확인을 누르지 않아도 이미 저장돼 있으므로 비교에서 뺀다.

        [Test]
        public void HasUnsavedChanges_FalseForFreshDraft_TrueAfterDraftEdit()
        {
            SettingsService.Init(_path, null);
            Assert.IsFalse(SettingsService.HasUnsavedChanges(), "Draft가 없으면(설정창 닫힘) 미저장 변경도 없다");
            SettingsService.BeginDraft();
            Assert.IsFalse(SettingsService.HasUnsavedChanges(), "막 연 Draft는 Current와 같다");
            int original = SettingsService.Current.chat.bubbleText;
            SettingsService.Draft.chat.bubbleText = original == 0 ? 1 : 0;
            Assert.IsTrue(SettingsService.HasUnsavedChanges());
            SettingsService.Draft.chat.bubbleText = original;
            Assert.IsFalse(SettingsService.HasUnsavedChanges(), "같은 값으로 되돌리면 다시 미저장 변경 없음");
        }

        [Test]
        public void HasUnsavedChanges_IgnoresFieldsWrittenOutsideTheSettingsWindow()
        {
            var cur = new AppSettings();
            var draft = SettingsService.Clone(cur);
            // 설정창 밖 기록자(트레이·로그창·서버 헬스·잠금·창 위치·캐릭터 배치·업데이트 표식·자비스 마스터)는 Current에만 쓴다.
            cur.misc.statusDockLeft = true;
            cur.misc.logConversationOnly = true;
            cur.misc.lastMicOn = true;
            cur.misc.lastRealTalkOn = true;
            cur.misc.firstRunHintShown = true;
            cur.voice.callName = "서버가바꾼이름";
            cur.locking.lockingOn = true; cur.locking.bootingLocked = true; cur.locking.pwHash = "h";
            cur.Window("Win_Log").hasPos = true; cur.Window("Win_Log").x = 42f;
            var st = cur.CharacterState("Lucia");
            st.scaleFactor = 1.7f; st.cameraYaw = 30f; st.hasPosition = true; st.posX = 0.5f;
            cur.characters.currentId = "Other";
            cur.update.skippedVersion = "v9.9.9"; cur.update.pendingTag = "v9.9.9"; cur.update.feedUrlOverride = "file:///x.json";
            cur.jarvis.enabled = true;
            cur.graphics.frameLimitMigrated = true;   // 저장 프레임 제한 일회 이관 표식(K11)

            Assert.IsFalse(SettingsService.HasUnsavedChanges(cur, draft));
        }

        [Test]
        public void HasUnsavedChanges_CountsDraftEditedFields_IncludingServerAddress()
        {
            var cur = new AppSettings();
            var d1 = SettingsService.Clone(cur); d1.server.ip = "10.0.0.2";
            Assert.IsTrue(SettingsService.HasUnsavedChanges(cur, d1), "서버 주소는 이월하지 않는다(설정창 입력 우선) — 미저장 변경");
            var d2 = SettingsService.Clone(cur); d2.jarvis.allowShell = !cur.jarvis.allowShell;
            Assert.IsTrue(SettingsService.HasUnsavedChanges(cur, d2), "자비스는 마스터만 즉시 저장 — 나머지는 Draft 편집");
            var d3 = SettingsService.Clone(cur); d3.update.checkOnStartup = !cur.update.checkOnStartup;
            Assert.IsTrue(SettingsService.HasUnsavedChanges(cur, d3), "업데이트 탭 토글은 Draft 편집");
            var d4 = SettingsService.Clone(cur); d4.graphics.custom.msaaQuality = cur.graphics.custom.msaaQuality + 1;
            Assert.IsTrue(SettingsService.HasUnsavedChanges(cur, d4), "중첩 섹션의 값도 센다");
            var d5 = SettingsService.Clone(cur); d5.sound.volume = 0.123f;
            Assert.IsTrue(SettingsService.HasUnsavedChanges(cur, d5), "사운드는 미리 들려 주지만 저장은 확인 때");
        }

        [Test]
        public void HasUnsavedChanges_DoesNotMutateInputs()
        {
            var cur = new AppSettings();
            cur.misc.statusDockLeft = true;
            var draft = SettingsService.Clone(cur);
            draft.misc.statusDockLeft = false;   // 이월 대상 — 비교에서는 무시되지만 Draft 원본은 그대로여야 한다
            SettingsService.HasUnsavedChanges(cur, draft);
            Assert.IsFalse(draft.misc.statusDockLeft, "비교용 사본에만 이월한다 — 편집 중인 Draft를 바꾸지 않는다");
            Assert.IsTrue(cur.misc.statusDockLeft);
        }

        [Test]
        public void HasUnsavedChanges_NullSafe()
        {
            Assert.IsFalse(SettingsService.HasUnsavedChanges(null, new AppSettings()));
            Assert.IsFalse(SettingsService.HasUnsavedChanges(new AppSettings(), null));
        }

        // ── 첫 실행(C14) ─────────────────────────────────────────────────────────

        [Test]
        public void CreatedThisSession_TrueOnlyWhenThisRunCreatedTheFile()
        {
            SettingsService.Init(_path, null);
            Assert.IsTrue(SettingsService.CreatedThisSession, "설정 파일이 없어 새로 만든 세션 = 첫 실행");

            SettingsService.ResetForTests();
            SettingsService.Init(_path, null);   // 이제 파일이 있다
            Assert.IsFalse(SettingsService.CreatedThisSession, "다음 실행부터는 첫 실행이 아니다");
        }

        [Test]
        public void CreatedThisSession_FalseForMigratedCorruptAndUnreadable()
        {
            var legacy = new FakeLegacySource();
            legacy.Data["presetIndex"] = 5;
            SettingsService.Init(Path.Combine(_dir, "migrated.json"), legacy);
            Assert.IsFalse(SettingsService.CreatedThisSession, "옛 PlayerPrefs에서 옮겨 온 설치는 쓰던 사람이다");

            SettingsService.ResetForTests();
            var corrupt = Path.Combine(_dir, "corrupt.json");
            File.WriteAllText(corrupt, "{ not json");
            SettingsService.Init(corrupt, null);
            Assert.IsFalse(SettingsService.CreatedThisSession, "손상돼 다시 만든 파일도 쓰던 설치다");
        }

        [Test]
        public void FirstRunHintShown_DefaultsFalse_AndOldFilesReadAsFalse()
        {
            Assert.IsFalse(new AppSettings().misc.firstRunHintShown);
            File.WriteAllText(_path, "{\"version\":5,\"misc\":{\"uiLanguage\":\"ko\"}}");
            SettingsService.Init(_path, null);
            Assert.IsFalse(SettingsService.Current.misc.firstRunHintShown);
        }

        [Test]
        public void FirstRunHintShown_IsCarriedOver_SoConfirmDoesNotUndoIt()
        {
            // 안내를 띄운 기록은 설정창 밖 상태 기록 — 설정창을 연 채 안내가 뜬 뒤 확인을 눌러도 되돌아가지 않아야 한다.
            var cur = new AppSettings();
            var draft = SettingsService.Clone(cur);
            cur.misc.firstRunHintShown = true;
            SettingsService.CarryOverExternalFields(cur, draft);
            Assert.IsTrue(draft.misc.firstRunHintShown);
        }

        // ── K9: 핫키·방해 금지·알림 필터 ─────────────────────────────────────

        [Test]
        public void K9Sections_Defaults_AndOldFilesKeepEverythingElse()
        {
            var d = new AppSettings();
            Assert.IsFalse(d.doNotDisturb.scheduleOn, "방해 금지 시간대는 기본 꺼짐");
            Assert.AreEqual(23 * 60, d.doNotDisturb.startMinute);
            Assert.AreEqual(7 * 60, d.doNotDisturb.endMinute);
            Assert.AreEqual("", d.doNotDisturb.apps);
            Assert.AreEqual(0L, d.doNotDisturb.snoozeUntilUtcTicks);
            Assert.AreEqual("", d.notificationFilter.allowApps);
            Assert.AreEqual("", d.notificationFilter.blockApps);
            Assert.AreEqual(0, d.notificationFilter.minIntervalSec, "간격 제한 없음 = 예전 동작");
            Assert.IsTrue(d.notificationFilter.collectWhenBusy);
            // 새 섹션이 없는 기존 파일 — 기본값으로 읽히고 다른 값은 그대로다.
            File.WriteAllText(_path, "{\"version\":5,\"server\":{\"ip\":\"10.0.0.9\",\"port\":\"3545\"},\"misc\":{\"uiLanguage\":\"ko\",\"alertNotification\":2}}");
            SettingsService.Init(_path, null);
            var c = SettingsService.Current;
            Assert.AreEqual("10.0.0.9", c.server.ip);
            Assert.AreEqual(2, c.misc.alertNotification);
            Assert.AreEqual(new HotkeyCombo(HotkeyRules.ModShift, HotkeyRules.VkPause), c.hotkeys.screenCapture);
            Assert.AreEqual(new HotkeyCombo(0, HotkeyRules.VkPause), c.hotkeys.regionCapture);
            Assert.IsFalse(c.doNotDisturb.scheduleOn);
            Assert.IsTrue(c.notificationFilter.collectWhenBusy);
        }

        [Test]
        public void K9Sections_Normalize_ClampsBrokenValues()
        {
            var s = new AppSettings();
            s.doNotDisturb.startMinute = -5;
            s.doNotDisturb.endMinute = 99999;
            s.doNotDisturb.apps = null;
            s.doNotDisturb.snoozeUntilUtcTicks = -1;
            s.notificationFilter.minIntervalSec = -3;
            s.notificationFilter.allowApps = null;
            s.Normalize();
            Assert.AreEqual(0, s.doNotDisturb.startMinute);
            Assert.AreEqual(24 * 60 - 1, s.doNotDisturb.endMinute);
            Assert.AreEqual("", s.doNotDisturb.apps);
            Assert.AreEqual(0L, s.doNotDisturb.snoozeUntilUtcTicks);
            Assert.AreEqual(0, s.notificationFilter.minIntervalSec);
            Assert.AreEqual("", s.notificationFilter.allowApps);
            s.notificationFilter.minIntervalSec = 99999;
            s.Normalize();
            Assert.AreEqual(NotificationFilterSettings.MaxIntervalSec, s.notificationFilter.minIntervalSec);
        }

        [Test]
        public void Snooze_IsCarriedOver_ButScheduleAndHotkeysAreDraftEdited()
        {
            // "30분·1시간 조용히"는 트레이 토글이 Current에 직접 기록 — 설정창 확인이 되돌리면 안 된다. 시간대·핫키는 설정창이 Draft를 편집한다.
            var cur = new AppSettings();
            var draft = SettingsService.Clone(cur);
            cur.doNotDisturb.snoozeUntilUtcTicks = 638_000_000_000_000_000L;
            cur.doNotDisturb.snoozeMinutes = 30;
            draft.doNotDisturb.scheduleOn = true;
            draft.hotkeys.Set(HotkeyAction.MicToggle, new HotkeyCombo(HotkeyRules.ModCtrl | HotkeyRules.ModAlt, 0x4D));

            SettingsService.CarryOverExternalFields(cur, draft);

            Assert.AreEqual(638_000_000_000_000_000L, draft.doNotDisturb.snoozeUntilUtcTicks);
            Assert.AreEqual(30, draft.doNotDisturb.snoozeMinutes);
            Assert.IsTrue(draft.doNotDisturb.scheduleOn, "시간대 토글은 Draft 값 유지");
            Assert.AreEqual(new HotkeyCombo(HotkeyRules.ModCtrl | HotkeyRules.ModAlt, 0x4D), draft.hotkeys.micToggle, "핫키는 Draft 값 유지");
        }

        [Test]
        public void HasUnsavedChanges_IgnoresSnooze_ButSeesHotkeyAndFilterEdits()
        {
            var cur = new AppSettings();
            var draft = SettingsService.Clone(cur);
            cur.doNotDisturb.snoozeUntilUtcTicks = 1234;   // 트레이에서 켰다(이미 저장됨)
            cur.doNotDisturb.snoozeMinutes = 60;
            Assert.IsFalse(SettingsService.HasUnsavedChanges(cur, draft), "트레이 일시 방해 금지는 미저장 변경이 아니다");
            draft.hotkeys.Set(HotkeyAction.OpenInput, new HotkeyCombo(HotkeyRules.ModCtrl | HotkeyRules.ModShift, 0x49));
            Assert.IsTrue(SettingsService.HasUnsavedChanges(cur, draft), "단축키를 바꾸면 미저장 변경");
            var draft2 = SettingsService.Clone(cur);
            draft2.notificationFilter.blockApps = "Slack";
            Assert.IsTrue(SettingsService.HasUnsavedChanges(cur, draft2), "알림 필터를 바꾸면 미저장 변경");
        }

        // ── '고급 설정 보기'(misc.showAdvanced, 스펙 2026-10-16 character-app-ui §4-1) ─────────────────

        [Test]
        public void ShowAdvanced_DefaultsOff_AndOldFilesReadAsOff()
        {
            Assert.IsFalse(new AppSettings().misc.showAdvanced, "처음엔 꺼짐(새 설치)");
            File.WriteAllText(_path, "{\"version\":6,\"misc\":{\"uiLanguage\":\"ko\"}}");
            SettingsService.Init(_path, null);
            Assert.IsFalse(SettingsService.Current.misc.showAdvanced, "키가 없는 예전 파일도 꺼짐(기존 설치)");
            Assert.AreEqual(AppSettings.CurrentVersion, SettingsService.Current.version, "스키마 버전은 그대로");
        }

        [Test]
        public void ShowAdvanced_IsCarriedOver_SoConfirmAndUnsavedCheckIgnoreIt()
        {
            // 메뉴 아래 스위치가 Current에 바로 쓰고 바로 저장한다 — 설정 창의 확인이 되돌리거나 '저장하지 않은 변경'으로 세면 안 된다.
            var cur = new AppSettings();
            var draft = SettingsService.Clone(cur);
            cur.misc.showAdvanced = true;
            Assert.IsFalse(SettingsService.HasUnsavedChanges(cur, draft), "스위치는 미저장 변경이 아니다");
            SettingsService.CarryOverExternalFields(cur, draft);
            Assert.IsTrue(draft.misc.showAdvanced);
        }

        [Test]
        public void ShowAdvanced_SurvivesConfirm_AndTurnsOffOnReset()
        {
            SettingsService.Init(_path, null);
            var draft = SettingsService.BeginDraft();
            SettingsService.Current.misc.showAdvanced = true;   // 설정 창이 열린 채 스위치를 켰다(Current에 바로)
            SettingsService.Save();
            SettingsService.CarryOverExternalFields(SettingsService.Current, draft);
            SettingsService.CommitDraft();
            Assert.IsTrue(SettingsService.Current.misc.showAdvanced, "[확인]이 스위치를 되돌리지 않는다");
            Assert.IsTrue(SettingsStore.Load(_path).misc.showAdvanced);
            SettingsService.ResetToDefaults();
            Assert.IsFalse(SettingsService.Current.misc.showAdvanced, "설정 초기화 뒤에는 꺼진다");
            Assert.IsFalse(SettingsStore.Load(_path).misc.showAdvanced);
        }

        [Test]
        public void TryCommitDraft_SaveFails_KeepsDraftAndCurrent_ThenSucceedsOnRetry()
        {
            // 점검 2026-11-17 K-10 — [확인]이 파일에 못 써도 "설정을 저장했어요"가 나갔다. 저장하지 못하면 창이 열린 채 남도록 Current·Draft를 그대로 둔다.
            SettingsService.Init(_path, null);
            var before = SettingsService.Current;
            var draft = SettingsService.BeginDraft();
            draft.voice.micDevice = "새장치";
            using (new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.Read))   // 다른 프로그램이 잡고 있어 교체가 막힌다
            {
                Assert.IsFalse(SettingsService.TryCommitDraft(), "저장 실패를 돌려준다");
                Assert.AreSame(before, SettingsService.Current, "실패하면 Current는 그대로");
                Assert.AreSame(draft, SettingsService.Draft, "실패하면 Draft도 그대로(창이 열린 채 남는다)");
                Assert.AreEqual("default", SettingsService.Current.voice.micDevice);
            }
            Assert.IsTrue(SettingsService.TryCommitDraft(), "잠금이 풀리면 저장");
            Assert.AreSame(draft, SettingsService.Current);
            Assert.IsNull(SettingsService.Draft);
            Assert.AreEqual("새장치", SettingsStore.Load(_path).voice.micDevice);
        }

        [Test]
        public void TryCommitDraft_NoDraft_SavesCurrent()
        {
            SettingsService.Init(_path, null);
            SettingsService.Current.voice.micDevice = "직접";
            Assert.IsTrue(SettingsService.TryCommitDraft(), "Draft가 없으면 Current를 그대로 저장한 결과");
            Assert.AreEqual("직접", SettingsStore.Load(_path).voice.micDevice);
        }
    }
}
