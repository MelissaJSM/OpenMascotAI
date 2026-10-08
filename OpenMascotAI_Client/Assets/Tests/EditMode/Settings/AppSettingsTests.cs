using NUnit.Framework;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.Settings.Tests
{
    public class AppSettingsTests
    {
        [Test]
        public void Defaults_MatchLegacyGetPlayerPrefDefaults()
        {
            var s = new AppSettings();
            // 구 SaveController.GetPlayerPref의 기본값과 1:1 (동작 보존 기준)
            Assert.IsTrue(s.character.touchMotion);
            Assert.IsTrue(s.character.idleMotion);
            Assert.IsTrue(s.character.idleMotionRandom);
            Assert.IsTrue(s.character.lookTarget);
            Assert.IsTrue(s.character.thinkBalloon);
#pragma warning disable 618   // v1 이관 전용 필드를 일부러 검사하는 자리
            Assert.AreEqual(0f, s.character.scaleFactor);   // 0 = 미설정 센티널
            Assert.IsFalse(s.character.hasPosition);
#pragma warning restore 618
#pragma warning disable 618   // v5 이관 전용 필드의 기본값 확인
            Assert.IsTrue(s.chat.keyboardInput);
#pragma warning restore 618
            Assert.AreEqual(0.3f, s.chat.talkingFontSize, 1e-5f);
            Assert.AreEqual(2, s.chat.bubbleText);
            Assert.AreEqual(1, s.chat.iconFade);
            Assert.AreEqual(3, s.graphics.presetId);
            // 새 설치 기본 60fps(결정 G1, 구 0.3 = 111fps). 기존 파일의 값은 그대로 읽힌다(SettingsServiceTests).
            Assert.AreEqual(GraphicsRules.DefaultFrameLimit01, s.graphics.frameLimit, 1e-6f);
            Assert.AreEqual(60, GraphicsRules.TargetFps(s.graphics.frameLimit));
            Assert.AreEqual("", s.server.ip);
            Assert.AreEqual("default", s.voice.micDevice);
            Assert.IsFalse(s.voice.callNow);
            Assert.AreEqual("루시아 발렌타인", s.voice.callName);
            // 구 기본 Mathf.InverseLerp(1,60,10) = 9/59
            Assert.AreEqual(9f / 59f, s.desktop.minSendInterval, 1e-5f);
            Assert.AreEqual("High", s.desktop.realTalkPixel);
            Assert.IsTrue(s.desktop.captureVisible);
            Assert.AreEqual(1, s.desktop.speakLevel);
            Assert.IsTrue(s.desktop.realTalkLookup);
            Assert.IsFalse(s.locking.lockingOn);
            Assert.AreEqual("", s.locking.pwHash);
            Assert.AreEqual(0, s.windows.Count);
            Assert.IsTrue(!s.misc.statusDockLeft);
            Assert.AreEqual(0, s.misc.alertNotification);
            Assert.AreEqual(6, s.version);
        }

        [Test]
        public void Normalize_SpeakLevel_OutOfRange_FallsBackToNormal()
        {
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":4,\"desktop\":{\"speakLevel\":9}}");
            s.Normalize();
            Assert.AreEqual(1, s.desktop.speakLevel);
        }

        [Test]
        public void UpgradeSchema_V3ToV4_RaisesLowAndMediumRealTalkPixelToHigh_Once()
        {
            // 스펙 2026-09-08 §7: Low(180)·Medium(360)은 판독 불가 수준 — 한 번만 High로 올린다.
            var low = JsonUtility.FromJson<AppSettings>("{\"version\":3,\"desktop\":{\"realTalkPixel\":\"Low\"}}");
            low.UpgradeSchema();
            Assert.AreEqual("High", low.desktop.realTalkPixel);
            Assert.AreEqual(6, low.version);
            low.UpgradeSchema();                                   // 멱등 — 두 번 돌아도 값·버전이 그대로다
            Assert.AreEqual("High", low.desktop.realTalkPixel);
            Assert.AreEqual(6, low.version);

            var medium = JsonUtility.FromJson<AppSettings>("{\"version\":3,\"desktop\":{\"realTalkPixel\":\"Medium\"}}");
            medium.UpgradeSchema();
            Assert.AreEqual("High", medium.desktop.realTalkPixel);

            var ultra = JsonUtility.FromJson<AppSettings>("{\"version\":3,\"desktop\":{\"realTalkPixel\":\"Ultra\"}}");
            ultra.UpgradeSchema();
            Assert.AreEqual("Ultra", ultra.desktop.realTalkPixel);
        }

        [Test]
        public void UpgradeSchema_V4_RespectsUserChoiceOfLow()
        {
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":4,\"desktop\":{\"realTalkPixel\":\"Low\"}}");
            s.UpgradeSchema();
            Assert.AreEqual("Low", s.desktop.realTalkPixel);   // 이미 v4 — 사용자가 다시 내린 값은 존중
        }

        [Test]
        public void UpgradeSchema_V4ToV5_FillsEmptyUiLanguageWithKorean_Once()
        {
            // 스펙 2026-09-15 ui-i18n §9: 구 파일이 있다 = 기존 설치 — OS 언어와 무관하게 한국어를 유지한다.
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":4}");
            s.UpgradeSchema();
            Assert.AreEqual("ko", s.misc.uiLanguage);
            Assert.AreEqual(6, s.version);
            s.misc.uiLanguage = "en";
            s.UpgradeSchema();                                 // 멱등 — 이미 v5면 사용자가 고른 값을 덮지 않는다
            Assert.AreEqual("en", s.misc.uiLanguage);
            Assert.AreEqual(6, s.version);
        }

        [Test]
        public void UpgradeSchema_V4ToV5_KeepsExplicitUiLanguage()
        {
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":4,\"misc\":{\"uiLanguage\":\"en\"}}");
            s.UpgradeSchema();
            Assert.AreEqual("en", s.misc.uiLanguage);          // 이미 고른 값이 있으면 그대로
            Assert.AreEqual(6, s.version);
        }

        [Test]
        public void UpgradeSchema_V5ToV6_KeyboardOff_BecomesHiddenInput_Once()
        {
            // 2026-10-08: "키보드 입력" 토글을 입력창 표시 드롭다운의 "숨김"으로 합쳤다 — 꺼 두었던 사람은 숨김으로 옮긴다.
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":5,\"chat\":{\"keyboardInput\":false,\"iconFade\":0}}");
            s.UpgradeSchema();
            Assert.AreEqual(ChatInputModeModel.Hidden, s.chat.iconFade);
            Assert.AreEqual(6, s.version);
#pragma warning disable 618   // v5 이관 전용 필드 — 옮긴 뒤 기본값으로 되돌린다
            Assert.IsTrue(s.chat.keyboardInput, "옛 필드는 다음 저장에 의미 없는 false를 남기지 않게 되돌린다");
#pragma warning restore 618
            s.chat.iconFade = ChatInputModeModel.Always;
            s.UpgradeSchema();                                 // 멱등 — 이미 v6면 사용자가 고른 값을 덮지 않는다
            Assert.AreEqual(ChatInputModeModel.Always, s.chat.iconFade);
        }

        [Test]
        public void UpgradeSchema_V5ToV6_KeyboardOn_KeepsModeAndAbsorbsLegacyTwo()
        {
            var always = JsonUtility.FromJson<AppSettings>("{\"version\":5,\"chat\":{\"keyboardInput\":true,\"iconFade\":0}}");
            always.UpgradeSchema();
            Assert.AreEqual(ChatInputModeModel.Always, always.chat.iconFade);

            // v5까지 2는 구 3옵션 잔재(근접과 같은 동작) — 숨김으로 오인하지 않고 근접으로 접는다.
            var legacyTwo = JsonUtility.FromJson<AppSettings>("{\"version\":5,\"chat\":{\"keyboardInput\":true,\"iconFade\":2}}");
            legacyTwo.UpgradeSchema();
            Assert.AreEqual(ChatInputModeModel.Near, legacyTwo.chat.iconFade);
        }

        [Test]
        public void Normalize_KeepsHiddenInputMode()
        {
            var s = new AppSettings();
            s.chat.iconFade = ChatInputModeModel.Hidden;
            s.Normalize();
            Assert.AreEqual(ChatInputModeModel.Hidden, s.chat.iconFade);
            s.chat.iconFade = -1;
            s.Normalize();
            Assert.AreEqual(ChatInputModeModel.Default, s.chat.iconFade);
        }

        [Test]
        public void Defaults_LeaveUiLanguageUndecided_SoOsDecides()
        {
            // 새 설치는 version=CurrentVersion으로 태어나 v5 채우기를 타지 않는다 — ""로 남아 LocBootstrap이 OS 언어로 정한다.
            var s = new AppSettings();
            Assert.AreEqual("", s.misc.uiLanguage);
            s.UpgradeSchema();
            Assert.AreEqual("", s.misc.uiLanguage);
            Assert.AreEqual(AppSettings.CurrentVersion, s.version);
        }

        [Test]
        public void Sound_Defaults()
        {
            var s = new AppSettings();
            Assert.That(s.sound.outputDeviceId, Is.EqualTo(""));
            Assert.That(s.sound.outputDeviceName, Is.EqualTo(""));
            Assert.That(s.sound.volume, Is.EqualTo(1f));
            Assert.That(s.sound.routeAdopted, Is.False);
        }

        [Test]
        public void Sound_MissingInJson_Defaults()
        {
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":4,\"voice\":{\"micDevice\":\"USB Mic\"}}");
            Assert.That(s.sound, Is.Not.Null);
            Assert.That(s.sound.outputDeviceId, Is.EqualTo(""));
            Assert.That(s.sound.volume, Is.EqualTo(1f));
            Assert.That(s.sound.routeAdopted, Is.False);
        }

        [Test]
        public void Normalize_Sound_CorruptValues()
        {
            var s = new AppSettings();
            s.sound.volume = float.NaN;
            s.sound.outputDeviceId = null;
            s.sound.outputDeviceName = "헤드셋";
            s.Normalize();
            Assert.That(s.sound.volume, Is.EqualTo(1f));
            Assert.That(s.sound.outputDeviceId, Is.EqualTo(""));
            Assert.That(s.sound.outputDeviceName, Is.EqualTo(""));

            s.sound.volume = 1.7f;
            s.Normalize();
            Assert.That(s.sound.volume, Is.EqualTo(1f));

            s.sound = null;
            s.Normalize();
            Assert.That(s.sound, Is.Not.Null);
        }

        [Test]
        public void Desktop_TargetMonitor_DefaultsToEmpty()
        {
            Assert.That(new AppSettings().desktop.targetMonitor, Is.EqualTo(""));
        }

        [Test]
        public void Desktop_CaptureMonitor_DefaultsToEmpty()
        {
            Assert.That(new AppSettings().desktop.captureMonitor, Is.EqualTo(""));
        }

        [Test]
        public void Desktop_CaptureMonitor_MissingKeyInJson_IsEmpty()
        {
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":4,\"desktop\":{\"targetMonitor\":\"2: X (1920×1080)\"}}");
            Assert.That(s.desktop.captureMonitor, Is.EqualTo(""));
        }

        [Test]
        public void GraphicsConfig_Defaults_MatchLegacy()
        {
            var c = new GraphicsConfig();
            Assert.AreEqual(3, c.qualityLevel);
            Assert.AreEqual(1, c.vsync);
            Assert.AreEqual(0, c.antiMode);
            Assert.AreEqual(1, c.msaaQuality);
            Assert.IsTrue(c.fxaaFastMode);
            Assert.IsTrue(c.fxaaKeepAlpha);
            Assert.AreEqual(1, c.smaaQuality);
            Assert.AreEqual(1f, c.taaJitterSpread);
            Assert.AreEqual(1, c.anisotropic);
            Assert.AreEqual(1, c.mipmapLimit);
            Assert.AreEqual(1, c.renderingPath);
            Assert.IsTrue(c.dynamicResolution);
        }

        [Test]
        public void Normalize_ClampsOutOfRangeAndNaN()
        {
            var s = new AppSettings();
            s.chat.iconFade = 7;              // 손으로 고친 범위 밖 값 → 근접(1). 2는 v6부터 숨김이라 유효하다
            s.graphics.presetId = 99;
            s.graphics.frameLimit = float.NaN;
            s.chat.talkingFontSize = -0.5f;
            s.graphics.custom.antiMode = 42;
            s.graphics.custom.vsync = -1;
            s.graphics.custom.taaSharpness = float.NaN;
            s.Normalize();
            Assert.AreEqual(1, s.chat.iconFade);
            Assert.AreEqual(6, s.graphics.presetId);
            Assert.AreEqual(GraphicsRules.DefaultFrameLimit01, s.graphics.frameLimit, 1e-6f); // NaN → 기본값(60fps)
            Assert.AreEqual(0f, s.chat.talkingFontSize);
            Assert.AreEqual(4, s.graphics.custom.antiMode);
            Assert.AreEqual(0, s.graphics.custom.vsync);
            Assert.AreEqual(1f, s.graphics.custom.taaSharpness); // NaN → 기본값
        }

        [Test]
        public void GraphicsConfig_Clone_IsIndependent()
        {
            var a = new GraphicsConfig { antiMode = 3, taaSharpness = 0.5f };
            var b = a.Clone();
            b.antiMode = 1;
            Assert.AreEqual(3, a.antiMode);
            Assert.AreEqual(0.5f, b.taaSharpness);
        }

        [Test]
        public void Window_FindOrCreate_ReturnsSameEntryById()
        {
            var s = new AppSettings();
            var w1 = s.Window("Win_Setting");
            w1.hasPos = true; w1.x = 10f;
            var w2 = s.Window("Win_Setting");
            Assert.AreSame(w1, w2);
            Assert.AreEqual(1, s.windows.Count);
            Assert.AreNotSame(w1, s.Window("Win_Log"));
            Assert.AreEqual(2, s.windows.Count);
        }

        [Test]
        public void JsonRoundtrip_PreservesValues()
        {
            var s = new AppSettings();
            s.voice.micDevice = "테스터";
            s.graphics.presetId = 6;
            s.graphics.custom.antiMode = 4;
            s.Window("Win_Log").hasSize = true;
            s.Window("Win_Log").w = 640f;
            var json = JsonUtility.ToJson(s);
            var r = JsonUtility.FromJson<AppSettings>(json);
            Assert.AreEqual("테스터", r.voice.micDevice);
            Assert.AreEqual(6, r.graphics.presetId);
            Assert.AreEqual(4, r.graphics.custom.antiMode);
            Assert.AreEqual(640f, r.Window("Win_Log").w);
        }
        [Test]
        public void Normalize_NaNPosition_ClearsHasPosition()
        {
            var s = new AppSettings();
#pragma warning disable 618   // v1 이관 전용 필드를 일부러 검사하는 자리
            s.character.hasPosition = true;
            s.character.posX = 1f; s.character.posY = float.NaN; s.character.posZ = 0f;
            s.Normalize();
            Assert.IsFalse(s.character.hasPosition, "NaN 위치 → 미설정(중앙 복구 경로)");
#pragma warning restore 618
        }

        [Test]
        public void Normalize_ClampsAlertAndIdleRandom()
        {
            var s = new AppSettings();
            s.misc.alertNotification = -3;
            s.character.idleRandomMax = 5f;
            s.character.idleRandomMin = float.NaN;
            s.Normalize();
            Assert.AreEqual(0, s.misc.alertNotification);
            Assert.AreEqual(1f, s.character.idleRandomMax);
            Assert.AreEqual(0f, s.character.idleRandomMin);
        }

        [Test]
        public void Normalize_SanitizesSpeakerThreshold()
        {
            // 손상값이 그대로 /asr에 실리면 서버가 전부 거부(NaN·1.0)하거나 전부 통과(0)한다.
            var nan = new AppSettings();
            nan.voice.speakerThreshold = float.NaN;
            nan.Normalize();
            Assert.AreEqual(SpeakerThresholdModel.Default, nan.voice.speakerThreshold);

            var high = new AppSettings();
            high.voice.speakerThreshold = 3f;
            high.Normalize();
            Assert.AreEqual(SpeakerThresholdModel.Max, high.voice.speakerThreshold);

            var low = new AppSettings();
            low.voice.speakerThreshold = -1f;
            low.Normalize();
            Assert.AreEqual(SpeakerThresholdModel.Min, low.voice.speakerThreshold);
        }

        [Test]
        public void FindWindow_DoesNotCreateEntry()
        {
            var s = new AppSettings();
            Assert.IsNull(s.FindWindow("Win_Log"), "읽기 경로는 항목을 만들지 않는다");
            Assert.AreEqual(0, s.windows.Count);
            var w = s.Window("Win_Log");
            Assert.AreSame(w, s.FindWindow("Win_Log"));
        }

        [Test]
        public void Update_Defaults_CheckOn_NothingSkipped_NoOverride()
        {
            var s = new AppSettings();
            Assert.IsTrue(s.update.checkOnStartup);
            Assert.AreEqual("", s.update.skippedVersion);
            Assert.AreEqual("", s.update.feedUrlOverride);
            Assert.AreEqual("", s.update.pendingTag);
        }

        [Test]
        public void Update_MissingInOldJson_FallsBackToDefaults()
        {
            // 기존 사용자의 settings.json에는 update 섹션이 없다 — 기본값으로 채워져야 한다(마이그레이션 불필요).
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":3,\"misc\":{\"emotion\":true}}");
            Assert.IsTrue(s.misc.emotion);
            Assert.IsNotNull(s.update);
            Assert.IsTrue(s.update.checkOnStartup);
            Assert.AreEqual("", s.update.skippedVersion);
        }

        [Test]
        public void Voice_MissingSpeakerThresholdInOldJson_KeepsDefault()
        {
            // 구 설치본의 voice 섹션에는 speakerThreshold 키가 없다 — 0(전부 통과)이 아니라 기본값이어야 한다.
            var s = JsonUtility.FromJson<AppSettings>(
                "{\"version\":3,\"voice\":{\"micDevice\":\"mic1\",\"callNow\":true}}");
            Assert.AreEqual("mic1", s.voice.micDevice);
            Assert.IsTrue(s.voice.callNow);
            Assert.AreEqual(SpeakerThresholdModel.Default, s.voice.speakerThreshold);
        }

        [Test]
        public void Misc_OldDebugKeyInJson_IsIgnored()
        {
            // 구 설치본 settings.json의 misc.debug는 필드가 사라졌으므로 무시돼야 한다(JsonUtility는 미지 키를 버린다).
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":3,\"misc\":{\"debug\":true,\"emotion\":true}}");
            Assert.IsTrue(s.misc.emotion);
        }

        [Test]
        public void Update_RoundTripsThroughJson()
        {
            var s = new AppSettings();
            s.update.checkOnStartup = false; s.update.skippedVersion = "v1.2.6"; s.update.feedUrlOverride = "file:///C:/t/latest.json";
            var back = JsonUtility.FromJson<AppSettings>(JsonUtility.ToJson(s));
            Assert.IsFalse(back.update.checkOnStartup);
            Assert.AreEqual("v1.2.6", back.update.skippedVersion);
            Assert.AreEqual("file:///C:/t/latest.json", back.update.feedUrlOverride);
        }

        [Test]
        public void UiLanguage_DefaultsEmpty_NormalizeFillsNull()
        {
            var s = new AppSettings();
            Assert.AreEqual("", s.misc.uiLanguage);
            s.misc.uiLanguage = null;
            s.Normalize();
            Assert.AreEqual("", s.misc.uiLanguage);
        }

        [Test]
        public void UiLanguage_OldFileWithoutField_ReadsEmpty()
        {
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":4,\"misc\":{\"emotion\":true}}");
            Assert.AreEqual("", s.misc.uiLanguage);
            Assert.IsTrue(s.misc.emotion);
        }
    }
}
