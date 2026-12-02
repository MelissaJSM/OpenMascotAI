using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    class FakeLegacySource : ILegacySource
    {
        public readonly Dictionary<string, object> Data = new Dictionary<string, object>();
        /// <summary>Migrate가 접근(HasKey/Get*)한 키 전부 — "삭제 목록 ⊇ 읽은 키" 불변식 검증용.</summary>
        public readonly HashSet<string> Touched = new HashSet<string>();
        public readonly HashSet<string> Deleted = new HashSet<string>();
        public int FlushCount;
        public bool HasKey(string key) { Touched.Add(key); return Data.ContainsKey(key); }
        public int GetInt(string key, int def) { Touched.Add(key); return Data.TryGetValue(key, out var v) && v is int i ? i : def; }
        public float GetFloat(string key, float def) { Touched.Add(key); return Data.TryGetValue(key, out var v) && v is float f ? f : def; }
        public string GetString(string key, string def) { Touched.Add(key); return Data.TryGetValue(key, out var v) && v is string s ? s : def; }
        public void DeleteKey(string key) { Deleted.Add(key); Data.Remove(key); }
        public void Flush() => FlushCount++;
    }

    public class LegacyMigrationTests
    {
        [Test]
        public void HasLegacyData_FalseOnEmpty_TrueWithMarkerKey()
        {
            Assert.IsFalse(LegacyMigration.HasLegacyData(new FakeLegacySource()));
            var src = new FakeLegacySource();
            src.Data["presetIndex"] = 2;
            Assert.IsTrue(LegacyMigration.HasLegacyData(src));
            var src2 = new FakeLegacySource();
            src2.Data["IsInputKeyboard"] = 1;
            Assert.IsTrue(LegacyMigration.HasLegacyData(src2));
        }

        [Test]
        public void Migrate_KeyboardOff_ThenUpgrade_HidesInputBox()
        {
            // 키보드 입력을 꺼 둔 PlayerPrefs 시절 설치 → v2로 찍힌 뒤 v6 승격에서 입력창 숨김(2026-10-08 합침). 구 3옵션 값 2는 숨김이 아니다.
            var src = new FakeLegacySource();
            src.Data["IsInputKeyboard"] = 0;
            src.Data["IconFade"] = 2;
            var m = LegacyMigration.Migrate(src);
            Assert.AreEqual(ChatInputModeModel.Near, m.chat.iconFade);
            m.UpgradeSchema();
            Assert.AreEqual(ChatInputModeModel.Hidden, m.chat.iconFade);

            var on = new FakeLegacySource();
            on.Data["IsInputKeyboard"] = 1;
            on.Data["IconFade"] = 2;
            var n = LegacyMigration.Migrate(on);
            n.UpgradeSchema();
            Assert.AreEqual(ChatInputModeModel.Near, n.chat.iconFade);
        }

        [Test]
        public void Migrate_EmptySource_EqualsDefaults()
        {
            var m = LegacyMigration.Migrate(new FakeLegacySource());
            var d = new AppSettings();
            Assert.AreEqual(d.graphics.presetId, m.graphics.presetId);
            Assert.AreEqual("루시아 발렌타인", m.voice.callName, "옛 PlayerPrefs 이관의 부르는 이름 기본값은 루시아 시절 값 그대로 — 새 설치 기본값(히요리)과 다르다(스펙 2026-12-02 §3-0)");
            var lucia = m.FindCharacterState("Lucia");
            Assert.IsNotNull(lucia, "Migrate는 항상 Lucia 상태를 만든다(값이 기본값이어도)");
            Assert.IsNull(m.FindCharacterState("hiyori"), "옛 위치·크기는 루시아 시절 값 — 새 기본 캐릭터 행으로 가지 않는다(LegacyDefaultId)");
            Assert.IsFalse(lucia.hasPosition);
            Assert.AreEqual(0f, lucia.scaleFactor);
            Assert.AreEqual(0, m.windows.Count);
        }

        [Test]
        public void Migrate_NoFrameLimitKey_UsesSameDefaultAsNewInstall()
        {
            // 구 PlayerPrefs에 FrameLimit이 없으면 새 설치와 같은 기본값(60fps, 결정 G1) — 기본값 출처는 GraphicsRules 한 곳.
            var m = LegacyMigration.Migrate(new FakeLegacySource());
            Assert.AreEqual(GraphicsRules.DefaultFrameLimit01, m.graphics.frameLimit, 1e-6f);
        }

        [Test]
        public void Migrate_ReadsAllSections()
        {
            var src = new FakeLegacySource();
            src.Data["IsInputKeyboard"] = 0;
            src.Data["IsMouseChaser"] = 0;
            src.Data["IsTouchMotion"] = 0;
            src.Data["IsIdleMotion"] = 0;
            src.Data["IsIdleMotionRandom"] = 0;
            src.Data["IsThinkBalloon"] = 0;
            src.Data["IdleMotionRandomMax"] = 0.8f;
            src.Data["IdleMotionRandomMin"] = 0.2f;
            src.Data["IdleMotionFixed"] = 0.5f;
            src.Data["talkingFontSize"] = 0.7f;
            src.Data["BubbleTextValue"] = 1;
            src.Data["RealTalkPixel"] = "High";
            src.Data["MinSendInterval"] = 0.4f;
            src.Data["presetIndex"] = 6;
            src.Data["FrameLimit"] = 0.9f;
            src.Data["DynamicResolution"] = 0;
            src.Data["RenderingPath"] = 2;
            src.Data["IconFade"] = 2;              // 구 3옵션 → Normalize로 1 흡수
            src.Data["antiIndex"] = 4;
            src.Data["Vsync"] = 0;
            src.Data["FXAAFastMode"] = 0;
            src.Data["FXAAAlphaKeep"] = 0;
            src.Data["JitterSpread"] = 0.3f;
            src.Data["StaionaryBlending"] = 0.4f;
            src.Data["MotionBlending"] = 0.5f;
            src.Data["Sharpness"] = 0.6f;
            src.Data["MsaaQuality"] = 2;
            src.Data["SmaaQuality"] = 0;
            src.Data["AnisotropicFiltering"] = 2;
            src.Data["MipMap"] = 3;
            src.Data["MicDevice"] = "USB Mic";
            src.Data["IsCallNow"] = 1;
            src.Data["CallName"] = "루시아";
            src.Data["IsDebug"] = 1;
            src.Data["IsCaptureVisible"] = 0;
            src.Data["IsEmotion"] = 1;
            src.Data["IsAlertNotification"] = 2;
            src.Data["StatusDockLeft"] = 1;
            src.Data["SetserverIP"] = "1.2.3.4";
            src.Data["SetserverPort"] = "5000";
            src.Data["IsLockingOn"] = 1;
            src.Data["IsBootingLocked"] = 1;
            src.Data["LockPasswordHash"] = "aGFzaA==";
            src.Data["LockPasswordSalt"] = "c2FsdA==";
            src.Data["Live2DScaleFactor"] = 2.5f;
            src.Data["Live2D_X"] = 1f;
            src.Data["Live2D_Y"] = 2f;
            src.Data["Live2D_Z"] = 3f;
            src.Data["Win_Setting_X"] = 100f;
            src.Data["Win_Setting_Y"] = 200f;
            src.Data["Win_Log_W"] = 640f;
            src.Data["Win_Log_H"] = 480f;

            var m = LegacyMigration.Migrate(src);

#pragma warning disable 618   // v5 이관 전용 필드 — v6 승격 전 값 확인
            Assert.IsFalse(m.chat.keyboardInput);
#pragma warning restore 618
            Assert.IsFalse(m.character.lookTarget);
            Assert.IsFalse(m.character.touchMotion);
            Assert.IsFalse(m.character.idleMotion);
            Assert.IsFalse(m.character.idleMotionRandom);
            Assert.IsFalse(m.character.thinkBalloon);
            Assert.AreEqual(0.8f, m.character.idleRandomMax, 1e-5f);
            Assert.AreEqual(0.2f, m.character.idleRandomMin, 1e-5f);
            Assert.AreEqual(0.5f, m.character.idleFixed, 1e-5f);
            Assert.AreEqual(0.7f, m.chat.talkingFontSize, 1e-5f);
            Assert.AreEqual(1, m.chat.bubbleText);
            Assert.AreEqual("High", m.desktop.realTalkPixel);
            Assert.AreEqual(0.4f, m.desktop.minSendInterval, 1e-5f);
            Assert.AreEqual(6, m.graphics.presetId);
            Assert.AreEqual(0.9f, m.graphics.frameLimit, 1e-5f);
            Assert.IsFalse(m.graphics.custom.dynamicResolution);
            Assert.AreEqual(2, m.graphics.custom.renderingPath);
            Assert.AreEqual(1, m.chat.iconFade);        // 구 3옵션 값 2 → 근접 흡수(2는 v6부터 숨김)
            Assert.AreEqual(4, m.graphics.custom.antiMode);
            Assert.AreEqual(0, m.graphics.custom.vsync);
            Assert.IsFalse(m.graphics.custom.fxaaFastMode);
            Assert.IsFalse(m.graphics.custom.fxaaKeepAlpha);
            Assert.AreEqual(0.3f, m.graphics.custom.taaJitterSpread, 1e-5f);
            Assert.AreEqual(0.4f, m.graphics.custom.taaStationaryBlending, 1e-5f);
            Assert.AreEqual(0.5f, m.graphics.custom.taaMotionBlending, 1e-5f);
            Assert.AreEqual(0.6f, m.graphics.custom.taaSharpness, 1e-5f);
            Assert.AreEqual(2, m.graphics.custom.msaaQuality);
            Assert.AreEqual(0, m.graphics.custom.smaaQuality);
            Assert.AreEqual(2, m.graphics.custom.anisotropic);
            Assert.AreEqual(3, m.graphics.custom.mipmapLimit);
            Assert.AreEqual("USB Mic", m.voice.micDevice);
            Assert.IsTrue(m.voice.callNow);
            Assert.AreEqual("루시아", m.voice.callName);
            Assert.IsFalse(m.desktop.captureVisible);
            Assert.IsTrue(m.misc.emotion);
            Assert.AreEqual(2, m.misc.alertNotification);
            Assert.IsTrue(m.misc.statusDockLeft);
            Assert.AreEqual("1.2.3.4", m.server.ip);
            Assert.AreEqual("5000", m.server.port);
            Assert.IsTrue(m.locking.lockingOn);
            Assert.IsTrue(m.locking.bootingLocked);
            Assert.AreEqual("aGFzaA==", m.locking.pwHash);
            Assert.AreEqual("c2FsdA==", m.locking.pwSalt);
            var lucia = m.FindCharacterState("Lucia");
            Assert.AreEqual(2.5f, lucia.scaleFactor, 1e-5f);
            Assert.IsTrue(lucia.hasPosition);
            Assert.AreEqual(1f, lucia.posX);
            Assert.AreEqual(3f, lucia.posZ);
            var ws = m.Window("Win_Setting");
            Assert.IsTrue(ws.hasPos);
            Assert.AreEqual(100f, ws.x);
            Assert.IsFalse(ws.hasSize);
            var wl = m.Window("Win_Log");
            Assert.IsTrue(wl.hasSize);
            Assert.AreEqual(640f, wl.w);
            Assert.IsFalse(wl.hasPos);
            Assert.AreEqual(2, m.windows.Count);
        }

        [Test]
        public void Migrate_RaisesLegacyLowRealTalkPixelToHigh()
        {
            var src = new FakeLegacySource();
            src.Data["RealTalkPixel"] = "Low";
            var m = LegacyMigration.Migrate(src);
            Assert.AreEqual("High", m.desktop.realTalkPixel);

            var src2 = new FakeLegacySource();
            src2.Data["RealTalkPixel"] = "Ultra";
            Assert.AreEqual("Ultra", LegacyMigration.Migrate(src2).desktop.realTalkPixel);
        }

        [Test]
        public void Migrate_PositionRequiresAllThreeKeys()
        {
            var src = new FakeLegacySource();
            src.Data["Live2D_X"] = 1f;   // Y/Z 없음 → 미설정 취급
            var m = LegacyMigration.Migrate(src);
            Assert.IsFalse(m.FindCharacterState("Lucia").hasPosition);
        }

        [Test]
        public void DeleteLegacyKeys_RemovesKnownAndDeadKeys_KeepsForeign()
        {
            var src = new FakeLegacySource();
            src.Data["presetIndex"] = 3;
            src.Data["IsWhisperModel"] = 1;        // 죽은 키
            src.Data["LockPassword"] = "3545";     // 평문 legacy — 삭제만
            src.Data["SetsqlPassword"] = "secret"; // 죽은 키
            src.Data["Live2DSizeValue"] = 1f;      // 구 가산식 스케일 — 삭제만
            src.Data["Reporter_show"] = 1;         // 제거된 로그 뷰어(Reporter) 잔재 — 삭제
            src.Data["Reporter_size"] = 32f;
            // 잠금 4키 — Task 14에서 Lock 섹션 이관 완료, 신규 마이그레이션은 바로 삭제
            src.Data["IsLockingOn"] = 1;
            src.Data["IsBootingLocked"] = 1;
            src.Data["LockPasswordHash"] = "aGFzaA==";
            src.Data["LockPasswordSalt"] = "c2FsdA==";
            LegacyMigration.DeleteLegacyKeys(src);
            Assert.IsFalse(src.HasKey("presetIndex"));
            Assert.IsFalse(src.HasKey("IsWhisperModel"));
            Assert.IsFalse(src.HasKey("LockPassword"));
            Assert.IsFalse(src.HasKey("SetsqlPassword"));
            Assert.IsFalse(src.HasKey("Live2DSizeValue"));
            Assert.IsFalse(src.HasKey("Reporter_show"));
            Assert.IsFalse(src.HasKey("Reporter_size"));
            Assert.IsFalse(src.HasKey("IsLockingOn"), "잠금 키는 Lock 섹션 이관 후 삭제");
            Assert.IsFalse(src.HasKey("IsBootingLocked"), "잠금 키는 Lock 섹션 이관 후 삭제");
            Assert.IsFalse(src.HasKey("LockPasswordHash"), "잠금 키는 Lock 섹션 이관 후 삭제");
            Assert.IsFalse(src.HasKey("LockPasswordSalt"), "잠금 키는 Lock 섹션 이관 후 삭제");
        }
        [Test]
        public void HasLegacyData_TrueWithScatteredKeysOnly_FalseWithForeignOnly()
        {
            // 설정창을 한 번도 확정하지 않은 설치본(presetIndex/IsInputKeyboard 없음)도
            // 창·캐릭터 위치·잠금·프로필 같은 산재 키만으로 마이그레이션 대상이어야 한다.
            foreach (var key in new[] { "Live2D_X", "Live2DScaleFactor", "Win_Setting_X", "Win_Log_W",
                                        "LockPasswordHash", "IsLockingOn", "UserName", "SetserverIP" })
            {
                var src = new FakeLegacySource();
                src.Data[key] = 1;
                Assert.IsTrue(LegacyMigration.HasLegacyData(src), $"{key}만 있어도 마이그레이션 대상");
            }
            var foreign = new FakeLegacySource();
            foreign.Data["OtherAsset_foo"] = 1;   // 진짜 외부(ThirdParty) 키
            Assert.IsFalse(LegacyMigration.HasLegacyData(foreign), "ThirdParty 키만으로는 대상 아님");
        }

        static readonly string[] DeadKeys =
        {
            "ChangeThreshold", "StabilityDuration", "CheckInterval",
            "IsWhisperModel", "WhisperQuantization", "SimilarityThreshold",
            "defaultModel", "SavedGPUName",
            "SetMySqlIP", "SetdatabaseName", "SetsqlUserName", "SetsqlPassword", "SetsqlPort",
            "Live2DSizeValue", "LockPassword",
        };

        [Test]
        public void DeleteLegacyKeys_CoversEveryKeyMigrateReads()
        {
            // 불변식: Migrate가 접근한 키는 전부 DeleteLegacyKeys 대상이어야 한다 —
            // 향후 키를 추가하면서 삭제 목록을 빠뜨리면 레지스트리에 고아 키가 남는다.
            var src = new FakeLegacySource();
            src.Data["Live2D_X"] = 1f; src.Data["Live2D_Y"] = 2f; src.Data["Live2D_Z"] = 3f;   // && 단락 회피
            src.Data["Win_Setting_X"] = 1f; src.Data["Win_Setting_Y"] = 1f;
            src.Data["Win_Setting_W"] = 1f; src.Data["Win_Setting_H"] = 1f;
            src.Data["Win_Log_X"] = 1f; src.Data["Win_Log_Y"] = 1f;
            src.Data["Win_Log_W"] = 1f; src.Data["Win_Log_H"] = 1f;
            LegacyMigration.Migrate(src);
            var read = new HashSet<string>(src.Touched);

            var del = new FakeLegacySource();
            LegacyMigration.DeleteLegacyKeys(del);
            read.ExceptWith(del.Deleted);
            Assert.IsEmpty(read, "Migrate가 읽지만 삭제 목록에 없는 키: " + string.Join(", ", read));
        }

        [Test]
        public void DeleteLegacyKeys_DeadKeys_NeverReadButAllDeleted()
        {
            var src = new FakeLegacySource();
            foreach (var k in DeadKeys) src.Data[k] = "x";
            src.Data["OtherAsset_foo"] = 1;   // 진짜 외부(ThirdParty) 키 — 보존
            LegacyMigration.Migrate(src);
            foreach (var k in DeadKeys)
                Assert.IsFalse(src.Touched.Contains(k), $"죽은 키 {k}는 값을 읽지 않는다");
            LegacyMigration.DeleteLegacyKeys(src);
            foreach (var k in DeadKeys)
                Assert.IsFalse(src.HasKey(k), $"죽은 키 {k} 삭제");
            Assert.IsTrue(src.HasKey("OtherAsset_foo"), "외부 키는 보존");
        }

        [Test]
        public void DeleteLegacyKeys_FlushesSourceAfterDeleting()
        {
            // PlayerPrefs는 기본적으로 종료 시에만 디스크에 반영된다 — 비정상 종료 시 삭제가
            // 되돌아가면 잠금 4키가 부활해 재이관 브리지가 옛 값을 덮을 수 있으므로 즉시 flush.
            var src = new FakeLegacySource();
            src.Data["presetIndex"] = 1;
            LegacyMigration.DeleteLegacyKeys(src);
            Assert.GreaterOrEqual(src.FlushCount, 1, "삭제 후 Flush 호출");
            Assert.IsFalse(src.HasKey("presetIndex"));
        }
        [Test]
        public void Migrate_StampsVersion2_SoV3UpgradeScalesLegacyWorldPositions()
        {
            var src = new FakeLegacySource();
            src.Data["Live2D_X"] = 1000f; src.Data["Live2D_Y"] = -500f; src.Data["Live2D_Z"] = 0f;
            var m = LegacyMigration.Migrate(src);
            Assert.AreEqual(2, m.version, "PlayerPrefs 위치는 구 세계(z=-2000) 단위 — v2로 찍어 v3 승격(÷1000)을 타야 한다");
            m.UpgradeSchema();
            Assert.AreEqual(6, m.version);
            var lucia = m.FindCharacterState("Lucia");
            Assert.AreEqual(1f, lucia.posX, 1e-6f);
            Assert.AreEqual(-0.5f, lucia.posY, 1e-6f);
        }
    }
}
