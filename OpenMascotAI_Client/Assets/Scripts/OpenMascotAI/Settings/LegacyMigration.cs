// ──────────────────────────────────────────────────────────────────────────────
// Settings/LegacyMigration.cs
// 구 PlayerPrefs 설정 → AppSettings 1회 변환(감지·변환·키 삭제)과 그 소스 추상화(ILegacySource).
// SettingsService.Init이 settings.json이 없을 때 HasLegacyData → Migrate → 저장 성공 시 DeleteLegacyKeys 순으로 부른다.
// EN: One-shot migration of the legacy PlayerPrefs settings into AppSettings (detect, convert, delete keys)
//     behind the ILegacySource seam so it can be tested in memory. Driven by SettingsService.Init.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Settings
{
    /// <summary>PlayerPrefs 추상화 — 마이그레이션을 인메모리로 테스트하기 위한 이음새.</summary>
    public interface ILegacySource
    {
        /// <summary>키 존재 여부.</summary>
        bool HasKey(string key);
        /// <summary>정수 값(없으면 def). bool은 1/0으로 저장돼 있다.</summary>
        int GetInt(string key, int def);
        /// <summary>실수 값(없으면 def).</summary>
        float GetFloat(string key, float def);
        /// <summary>문자열 값(없으면 def).</summary>
        string GetString(string key, string def);
        /// <summary>키 삭제(없으면 무시).</summary>
        void DeleteKey(string key);
        /// <summary>삭제를 즉시 디스크에 반영(PlayerPrefs.Save). 비정상 종료 시 삭제가 되돌아가는 것을 막는다.</summary>
        void Flush();
    }

    /// <summary>
    /// 구 PlayerPrefs 키 전체 → AppSettings 1회 변환. 키 목록·기본값은
    /// 구 SaveController.GetPlayerPref + 산재 사용처(스펙 6절 표)에서 그대로 옮겼다.
    /// settings.json 생성 후 DeleteLegacyKeys로 1차 키를 정리한다.
    /// </summary>
    public static class LegacyMigration
    {
        // 창 레이아웃 prefix — UiRuntimeBootstrap이 주입하는 값과 일치해야 한다.
        // 실측(2026-08-14): PrefsKeyPrefix는 UiRuntimeBootstrap이 아니라 MainScene.unity에
        // DraggableWindow 컴포넌트 값으로 직접 구워져 있다("Win_Setting", "Win_Log" 2개뿐,
        // 다른 프리픽스 없음 — grep -rn "PrefsKeyPrefix" Assets 로 전수 확인).
        static readonly string[] WindowPrefixes = { "Win_Setting", "Win_Log" };

        // 마이그레이션 트리거 마커 — 설정창 확정 키(presetIndex/IsInputKeyboard)만 보면, 설정창을 한 번도
        // 확정하지 않고 창·캐릭터 위치·잠금·프로필만 저장한 설치본이 마이그레이션·키 삭제를 통째로 건너뛴다
        // (2026-08-15 감사). 각 산재 계열의 대표 키를 함께 본다. Reporter_*(ThirdParty)는 절대 포함하지 않는다.
        static readonly string[] MarkerKeys =
        {
            "presetIndex", "IsInputKeyboard",                       // 설정 탭 확정
            "Live2D_X", "Live2DScaleFactor",                        // 캐릭터 배치·스케일
            "IsLockingOn", "IsBootingLocked", "LockPasswordHash",   // 잠금
            "UserName", "SetserverIP", "CallName",                  // 프로필·서버·음성
            "StatusDockLeft", "IsDebug",                            // 트레이·기타
        };

        /// <summary>마이그레이션할 구 데이터가 있는가 — MarkerKeys 중 하나 또는 창 위치/크기 키가 있으면 true.</summary>
        public static bool HasLegacyData(ILegacySource src)
        {
            foreach (var k in MarkerKeys)
                if (src.HasKey(k)) return true;
            foreach (var prefix in WindowPrefixes)                  // 창 위치·크기
                if (src.HasKey(prefix + "_X") || src.HasKey(prefix + "_W")) return true;
            return false;
        }

        /// <summary>구 키 전부를 읽어 새 AppSettings를 만든다(version=2 형태·Normalize까지). 키는 지우지 않는다 — 저장 성공 뒤 DeleteLegacyKeys.</summary>
        public static AppSettings Migrate(ILegacySource src)
        {
            var s = new AppSettings();
            // PlayerPrefs의 Live2D_X/Y/Z는 구 세계(카메라 z=-2000) 단위 — v2 스키마 모양으로 채우고 version=2를 찍어
            // 호출자(SettingsService.Init)의 UpgradeSchema가 v3 승격(÷1000)을 적용하게 한다.
            s.version = 2;

            bool B(string key, bool def) => src.GetInt(key, def ? 1 : 0) == 1;

            // Character
            s.character.touchMotion      = B("IsTouchMotion", true);
            s.character.idleMotion       = B("IsIdleMotion", true);
            s.character.idleMotionRandom = B("IsIdleMotionRandom", true);
            s.character.idleRandomMax    = src.GetFloat("IdleMotionRandomMax", 0f);
            s.character.idleRandomMin    = src.GetFloat("IdleMotionRandomMin", 0f);
            s.character.idleFixed        = src.GetFloat("IdleMotionFixed", 0f);
            s.character.lookTarget       = B("IsMouseChaser", true);
            s.character.thinkBalloon     = B("IsThinkBalloon", true);
            var lucia = s.CharacterState(CharactersSettings.LegacyDefaultId);   // 옛 PlayerPrefs 위치·크기는 루시아 시절 값(스펙 2026-12-02 §3-0)
            lucia.scaleFactor = src.GetFloat("Live2DScaleFactor", 0f);
            if (src.HasKey("Live2D_X") && src.HasKey("Live2D_Y") && src.HasKey("Live2D_Z"))
            {
                lucia.hasPosition = true;
                lucia.posX = src.GetFloat("Live2D_X", 0f);
                lucia.posY = src.GetFloat("Live2D_Y", 0f);
                lucia.posZ = src.GetFloat("Live2D_Z", 0f);
            }

            // Chat
#pragma warning disable 618   // v5 이관 전용 필드 — v6 승격(UpgradeSchema)이 입력창 숨김으로 옮긴다
            s.chat.keyboardInput   = B("IsInputKeyboard", true);
#pragma warning restore 618
            s.chat.talkingFontSize = src.GetFloat("talkingFontSize", 0.3f);
            s.chat.bubbleText      = src.GetInt("BubbleTextValue", 2);
            s.chat.iconFade        = Math.Min(src.GetInt("IconFade", 1), ChatInputModeModel.Near);   // 구 3옵션 값 2 → 근접(2는 v6부터 숨김)

            // Graphics
            s.graphics.presetId   = src.GetInt("presetIndex", 3);
            s.graphics.frameLimit = src.GetFloat("FrameLimit", GraphicsRules.DefaultFrameLimit01);   // 키가 없으면 새 설치와 같은 60fps(G1)
            var c = s.graphics.custom;
            c.antiMode              = src.GetInt("antiIndex", 0);
            c.vsync                 = src.GetInt("Vsync", 1);
            c.fxaaFastMode          = B("FXAAFastMode", true);
            c.fxaaKeepAlpha         = B("FXAAAlphaKeep", true);
            c.taaJitterSpread       = src.GetFloat("JitterSpread", 1f);
            c.taaStationaryBlending = src.GetFloat("StaionaryBlending", 1f);
            c.taaMotionBlending     = src.GetFloat("MotionBlending", 1f);
            c.taaSharpness          = src.GetFloat("Sharpness", 1f);
            c.msaaQuality           = src.GetInt("MsaaQuality", 1);
            c.smaaQuality           = src.GetInt("SmaaQuality", 1);
            c.anisotropic           = src.GetInt("AnisotropicFiltering", 1);
            c.mipmapLimit           = src.GetInt("MipMap", 1);
            c.dynamicResolution     = B("DynamicResolution", true);
            c.renderingPath         = src.GetInt("RenderingPath", 1);
            // 구 저장엔 커스텀 qualityLevel 개념이 없었다 — 기본값 유지

            // Server / Voice / Desktop / Profile
            s.server.ip   = src.GetString("SetserverIP", "");
            s.server.port = src.GetString("SetserverPort", "");
            s.voice.micDevice = src.GetString("MicDevice", "default");
            s.voice.callNow   = B("IsCallNow", false);
            s.voice.callName  = src.GetString("CallName", "루시아 발렌타인");   // loc-ignore — 캐릭터 이름
            s.desktop.minSendInterval = src.GetFloat("MinSendInterval", 9f / 59f);
            // 레거시 값도 판독 불가 구간이면 바로 올린다 — 호출자의 UpgradeSchema(v4)와 중복이지만 무해하고,
            // Migrate 결과를 그대로 쓰는 경로에서도 기본이 High로 보장된다(스펙 2026-09-08 §7).
            var px = src.GetString("RealTalkPixel", "High");
            s.desktop.realTalkPixel   = (px == "Low" || px == "Medium") ? "High" : px;
            s.desktop.captureVisible  = B("IsCaptureVisible", true);

            // Lock
            s.locking.lockingOn     = B("IsLockingOn", false);
            s.locking.bootingLocked = B("IsBootingLocked", false);
            s.locking.pwHash = src.GetString("LockPasswordHash", "");
            s.locking.pwSalt = src.GetString("LockPasswordSalt", "");

            // Misc
            s.misc.emotion           = B("IsEmotion", false);
            s.misc.alertNotification = src.GetInt("IsAlertNotification", 0);
            s.misc.statusDockLeft    = B("StatusDockLeft", false);

            // Windows (창별 위치·크기 — 있는 것만)
            foreach (var prefix in WindowPrefixes)
            {
                bool hasPos  = src.HasKey(prefix + "_X") && src.HasKey(prefix + "_Y");
                bool hasSize = src.HasKey(prefix + "_W") && src.HasKey(prefix + "_H");
                if (!hasPos && !hasSize) continue;
                var w = s.Window(prefix);
                if (hasPos)  { w.hasPos = true;  w.x = src.GetFloat(prefix + "_X", 0f); w.y = src.GetFloat(prefix + "_Y", 0f); }
                if (hasSize) { w.hasSize = true; w.w = src.GetFloat(prefix + "_W", 0f); w.h = src.GetFloat(prefix + "_H", 0f); }
            }

            s.Normalize();
            return s;
        }

        /// <summary>1차 코드의 알려진 키 전부 + 죽은 키 삭제. Reporter_*(제거된 로그 뷰어 잔재)도 함께 지운다.</summary>
        public static void DeleteLegacyKeys(ILegacySource src)
        {
            var keys = new List<string>
            {
                // 설정 탭 계열 (구 SaveController)
                "IsInputKeyboard", "IsMouseChaser", "IsTouchMotion", "IsIdleMotion",
                "IsIdleMotionRandom", "IsThinkBalloon", "IdleMotionRandomMax",
                "IdleMotionRandomMin", "IdleMotionFixed", "talkingFontSize",
                "BubbleTextValue", "RealTalkPixel", "MinSendInterval",
                "presetIndex", "FrameLimit", "DynamicResolution", "RenderingPath",
                "IconFade", "antiIndex", "Vsync", "FXAAFastMode", "FXAAAlphaKeep",
                "JitterSpread", "StaionaryBlending", "MotionBlending", "Sharpness",
                "MsaaQuality", "SmaaQuality", "AnisotropicFiltering", "MipMap",
                "MicDevice", "IsCallNow", "CallName",
                "IsDebug", "IsCaptureVisible", "IsEmotion", "IsAlertNotification",
                "StatusDockLeft", "SetserverIP", "SetserverPort",
                // 산재 계열
                // 잠금 4키(Task 14에서 삭제 복원): LockController가 Current.locking만 쓰므로 신규
                // 마이그레이션에서는 바로 지워도 안전하다. 병존기에 이미 마이그레이션을 마친 설치본은
                // LockController.ReconcileLegacyLockKeys가 남은 키를 흡수한 뒤 지운다.
                "IsLockingOn", "IsBootingLocked", "LockPasswordHash", "LockPasswordSalt",
                "Live2DScaleFactor", "Live2D_X", "Live2D_Y", "Live2D_Z",
                // 죽은 키 (값을 읽지 않고 삭제만 — 구 DeleteKey 대상 일체)
                // 유저 프로필 서버 이관(2026-08-27): 이름·생일·성별은 더 읽지 않지만
                // PII라 레지스트리에 남기지 않는다 (MarkerKeys의 감지가 삭제보다 먼저 돈다)
                "UserName", "UserBirthDate", "UserGender",
                "ChangeThreshold", "StabilityDuration", "CheckInterval",
                "IsWhisperModel", "WhisperQuantization", "SimilarityThreshold",
                "defaultModel", "SavedGPUName",
                "SetMySqlIP", "SetdatabaseName", "SetsqlUserName", "SetsqlPassword", "SetsqlPort",
                "Live2DSizeValue", "LockPassword",
                // Unity-Logs-Viewer(Reporter) 제거(디버그 탭 대체) — 에셋이 남긴 PlayerPrefs
                "Reporter_clearOnNewSceneLoaded", "Reporter_collapse", "Reporter_currentView", "Reporter_filterText",
                "Reporter_show", "Reporter_showClearOnNewSceneLoadedButton", "Reporter_showCopyButton", "Reporter_showError",
                "Reporter_showFps", "Reporter_showFpsButton", "Reporter_showGraph", "Reporter_showLog", "Reporter_showMemButton",
                "Reporter_showMemory", "Reporter_showSaveButton", "Reporter_showScene", "Reporter_showSceneButton",
                "Reporter_showSearchText", "Reporter_showTime", "Reporter_showTimeButton", "Reporter_showWarning", "Reporter_size",
            };
            foreach (var prefix in WindowPrefixes)
            {
                keys.Add(prefix + "_X"); keys.Add(prefix + "_Y");
                keys.Add(prefix + "_W"); keys.Add(prefix + "_H");
            }
            foreach (var k in keys) src.DeleteKey(k);
            src.Flush();   // 즉시 반영 — LockController.ReconcileLegacyLockKeys와 동일 규칙
        }
    }
}
