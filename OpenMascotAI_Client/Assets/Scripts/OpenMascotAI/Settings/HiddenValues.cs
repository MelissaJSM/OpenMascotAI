// ──────────────────────────────────────────────────────────────────────────────
// Settings/HiddenValues.cs
// 숨긴 값 알림의 순수 판정(스펙 2026-10-16 character-app-ui §4-6, 공통 설계 §4-3) — '고급 설정 보기'가 꺼져 있을 때 한 페이지의 고급 칸(단계 표
// SettingLevels에서 숨긴 값 알림 이름이 있는 고급 줄의 설정 경로) 값이 기본값(new AppSettings())과 다른지 센다. 비교 대상은 [확인]을 누르면 저장될 값
// (설정 창이 열려 있으면 Draft — 부르는 쪽이 SettingsService.Active를 넘긴다)이라 고급을 켜고 바꾼 뒤 끄면 저장 전에도 알림이 뜬다.
// 같다는 판정: 켜기·끄기·정수는 그대로, 실수는 작은 오차(FloatTolerance) 허용, 글은 앞뒤 공백 무시, 포트는 ""와 "3545"(기본 포트)를 같게 본다.
// 빼는 것(결정 9): 화면 품질이 '직접 설정'이 아닐 때의 graphics.custom.*(쓰이지 않는 값 — 기본 화면의 '직접 설정' 안내가 대신 알린다), 화면 품질이
// 정한 최대 프레임(최저·낮음·보통을 고르면 GraphicsPanelController가 graphics.frameLimit를 그 프리셋 권장 fps로 옮긴다 — 그 값과 같으면 세지
// 않는다), 기본값을 바꾸기 전의 옛 기본값(IsLegacyDefault — 사용자가 바꾼 적 없는 값, C2 검토 후속 I2), 숨김·내부 칸과 알림 이름이 없는 줄(표에서
// 고급이 아니다). 값은 리플렉션 없이 경로 표(Readers)로 읽는다(IL2CPP — EditMode
// HiddenValuesTests가 리플렉션으로 표를 대조한다). 화면 줄은 GUI/SettingsUi/HiddenValuesNotice가 그린다.
// EN: Pure rules for the hidden-values notice: lists advanced settings on a page whose values differ from the defaults (the Draft
//     while the settings window is open), skipping custom graphics values unless the preset is Custom and a preset-chosen frame
//     limit. Values are read through an explicit path table (no runtime reflection — IL2CPP); a reflection test guards the table.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Settings
{
    /// <summary>기본값과 다른 고급 칸 하나 — 단계 표 줄과 그 설정 경로.</summary>
    public readonly struct HiddenValueChange
    {
        /// <summary>그 칸이 든 단계 표 줄(알림 이름·페이지·대상).</summary>
        public readonly SettingLevelEntry Entry;
        /// <summary>바뀐 설정 경로("section.field").</summary>
        public readonly string Path;

        /// <summary>필드를 그대로 채운다.</summary>
        public HiddenValueChange(SettingLevelEntry entry, string path)
        {
            Entry = entry;
            Path = path;
        }
    }

    /// <summary>숨긴 값 알림 판정(순수, EditMode HiddenValuesTests).</summary>
    public static class HiddenValues
    {
        /// <summary>서버 기본 포트 — Server/Protocol/ServerUrls.DefaultPort와 같은 값(이 어셈블리는 Server.Protocol을 모른다). 빈 포트 칸과 같게 본다.</summary>
        public const string DefaultPort = "3545";
        /// <summary>실수 칸을 같다고 볼 오차(슬라이더 0~1 값·초 단위 값).</summary>
        public const float FloatTolerance = 0.0001f;

        const string CustomGraphicsPrefix = "graphics.custom.";
        const string FrameLimitPath = "graphics.frameLimit";
        const string PortPath = "server.port";
        const string UseLoraPath = "jarvis.useLora";
        /// <summary>캐릭터 말투(LoRA)의 옛 기본값 — 2026-08-27(99ca8bec)에 끔 → 켬으로 바꿨다. 그 전에 만든 settings.json에는 끔이 그대로 있다.</summary>
        const bool LegacyUseLora = false;

        static readonly AppSettings s_defaults = new AppSettings();

        // 고급 칸 경로 → 값 읽기(리플렉션 없이 — IL2CPP). 단계 표에서 알림 이름이 있는 고급 줄의 경로와 정확히 같아야 한다(EditMode 대조).
        static readonly Dictionary<string, Func<AppSettings, object>> Readers = new Dictionary<string, Func<AppSettings, object>>(StringComparer.Ordinal)
        {
            // 캐릭터 — 대기 모션 간격
            ["character.idleMotionRandom"] = s => s.character.idleMotionRandom,
            ["character.idleRandomMax"] = s => s.character.idleRandomMax,
            ["character.idleRandomMin"] = s => s.character.idleRandomMin,
            ["character.idleFixed"] = s => s.character.idleFixed,
            // 그래픽 — 최대 프레임·화면 품질 세부('직접 설정'일 때만 센다)
            ["graphics.frameLimit"] = s => s.graphics.frameLimit,
            ["graphics.custom.vsync"] = s => s.graphics.custom.vsync,
            ["graphics.custom.antiMode"] = s => s.graphics.custom.antiMode,
            ["graphics.custom.msaaQuality"] = s => s.graphics.custom.msaaQuality,
            ["graphics.custom.fxaaFastMode"] = s => s.graphics.custom.fxaaFastMode,
            ["graphics.custom.fxaaKeepAlpha"] = s => s.graphics.custom.fxaaKeepAlpha,
            ["graphics.custom.smaaQuality"] = s => s.graphics.custom.smaaQuality,
            ["graphics.custom.taaJitterSpread"] = s => s.graphics.custom.taaJitterSpread,
            ["graphics.custom.taaStationaryBlending"] = s => s.graphics.custom.taaStationaryBlending,
            ["graphics.custom.taaMotionBlending"] = s => s.graphics.custom.taaMotionBlending,
            ["graphics.custom.taaSharpness"] = s => s.graphics.custom.taaSharpness,
            ["graphics.custom.anisotropic"] = s => s.graphics.custom.anisotropic,
            ["graphics.custom.mipmapLimit"] = s => s.graphics.custom.mipmapLimit,
            ["graphics.custom.renderingPath"] = s => s.graphics.custom.renderingPath,
            // 자비스 — 한 번 더 묻기 세부
            ["jarvis.confirmPower"] = s => s.jarvis.confirmPower,
            ["jarvis.confirmRecycle"] = s => s.jarvis.confirmRecycle,
            ["jarvis.confirmForceKill"] = s => s.jarvis.confirmForceKill,
            ["jarvis.confirmFileOverwrite"] = s => s.jarvis.confirmFileOverwrite,
            ["jarvis.confirmInput"] = s => s.jarvis.confirmInput,
            ["jarvis.confirmMascotMode"] = s => s.jarvis.confirmMascotMode,
            ["jarvis.confirmPowershell"] = s => s.jarvis.confirmPowershell,
            ["jarvis.confirmAppExit"] = s => s.jarvis.confirmAppExit,
            ["jarvis.confirmWaitSec"] = s => s.jarvis.confirmWaitSec,
            ["jarvis.textConfirm"] = s => s.jarvis.textConfirm,
            ["jarvis.confirmRemember"] = s => s.jarvis.confirmRemember,
            // 자비스 — 도구 허용
            ["jarvis.allowApp"] = s => s.jarvis.allowApp,
            ["jarvis.allowWindow"] = s => s.jarvis.allowWindow,
            ["jarvis.allowSystem"] = s => s.jarvis.allowSystem,
            ["jarvis.allowDisplay"] = s => s.jarvis.allowDisplay,
            ["jarvis.allowFile"] = s => s.jarvis.allowFile,
            ["jarvis.allowWeb"] = s => s.jarvis.allowWeb,
            ["jarvis.allowShell"] = s => s.jarvis.allowShell,
            ["jarvis.allowMedia"] = s => s.jarvis.allowMedia,
            ["jarvis.allowInput"] = s => s.jarvis.allowInput,
            ["jarvis.allowTimer"] = s => s.jarvis.allowTimer,
            ["jarvis.allowClipboard"] = s => s.jarvis.allowClipboard,
            ["jarvis.allowNotes"] = s => s.jarvis.allowNotes,
            ["jarvis.allowScreen"] = s => s.jarvis.allowScreen,
            ["jarvis.allowSelf"] = s => s.jarvis.allowSelf,
            ["jarvis.allowNetwork"] = s => s.jarvis.allowNetwork,
            ["jarvis.allowMemory"] = s => s.jarvis.allowMemory,
            // 자비스 — 실행 기록 남기기·한도·파일 색인·캐릭터 말투
            ["jarvis.showInLog"] = s => s.jarvis.showInLog,
            ["jarvis.maxCalls"] = s => s.jarvis.maxCalls,
            ["jarvis.toolTimeoutSec"] = s => s.jarvis.toolTimeoutSec,
            ["jarvis.fileIndexOn"] = s => s.jarvis.fileIndexOn,
            ["jarvis.fileIndexAllDrives"] = s => s.jarvis.fileIndexAllDrives,
            ["jarvis.fileIndexWatch"] = s => s.jarvis.fileIndexWatch,
            ["jarvis.useLora"] = s => s.jarvis.useLora,
            // (서버 연결의 포트 번호는 기본 보기로 올라가 숨긴 값이 아니다 — 점검 2026-11-17 K-12. 포트 표기 비교 Same은 그대로 둔다)
            // 일반 — 리얼톡 세부·알림 거르기·감정 상태 함께 보내기
            ["desktop.realTalkPixel"] = s => s.desktop.realTalkPixel,
            ["desktop.minSendInterval"] = s => s.desktop.minSendInterval,
            ["desktop.captureMonitor"] = s => s.desktop.captureMonitor,
            ["desktop.realTalkLookup"] = s => s.desktop.realTalkLookup,
            ["desktop.captureVisible"] = s => s.desktop.captureVisible,
            ["notificationFilter.allowApps"] = s => s.notificationFilter.allowApps,
            ["notificationFilter.blockApps"] = s => s.notificationFilter.blockApps,
            ["notificationFilter.minIntervalSec"] = s => s.notificationFilter.minIntervalSec,
            ["notificationFilter.collectWhenBusy"] = s => s.notificationFilter.collectWhenBusy,
            ["misc.emotion"] = s => s.misc.emotion,
        };

        /// <summary>값을 읽을 수 있는 경로(고급 칸) — EditMode가 단계 표와 대조한다.</summary>
        public static IEnumerable<string> ReadablePaths => Readers.Keys;

        /// <summary>경로의 값(상자에 넣은 bool·int·float·string). 표에 없는 경로·빈 설정이면 false.</summary>
        public static bool TryRead(AppSettings s, string path, out object value)
        {
            value = null;
            if (s == null || path == null || !Readers.TryGetValue(path, out var read)) return false;
            value = read(s);
            return true;
        }

        /// <summary>
        /// 그 페이지에서 기본값과 다른 고급 칸(표 순서). values = [확인]이면 저장될 값(SettingsService.Active). suggestedFpsOf = 화면 품질 프리셋 →
        /// 권장 fps(GraphicsPresetLibrary.SuggestedFpsOf — 없으면 최대 프레임을 기본값하고만 견준다). 페이지가 비었거나 values가 없으면 빈 목록.
        /// </summary>
        public static List<HiddenValueChange> Changed(string page, AppSettings values, Func<int, int> suggestedFpsOf = null)
        {
            var list = new List<HiddenValueChange>();
            if (values == null || string.IsNullOrEmpty(page)) return list;
            foreach (var e in SettingLevels.All)
            {
                if (e.Page != page || e.Level != SettingLevel.Advanced || e.NoticeName == null) continue;
                foreach (var path in e.Paths)
                {
                    if (IsExcluded(path, values)) continue;
                    if (!TryRead(values, path, out var now) || !TryRead(s_defaults, path, out var def)) continue;
                    if (Same(path, now, def)) continue;
                    if (IsLegacyDefault(path, now)) continue;
                    if (path == FrameLimitPath && IsPresetFrameLimit(values, suggestedFpsOf)) continue;
                    list.Add(new HiddenValueChange(e, path));
                }
            }
            return list;
        }

        /// <summary>알림에 쓸 이름(표 순서, 같은 이름은 한 번) — 번역 전 원문(SettingLevels의 // loc-key 상수).</summary>
        public static List<string> NoticeNames(IReadOnlyList<HiddenValueChange> changed)
        {
            var names = new List<string>();
            if (changed == null) return names;
            foreach (var c in changed)
                if (c.Entry != null && c.Entry.NoticeName != null && !names.Contains(c.Entry.NoticeName)) names.Add(c.Entry.NoticeName);
            return names;
        }

        /// <summary>비교에서 빼는 칸인가 — 화면 품질이 '직접 설정'이 아닐 때의 graphics.custom.*(쓰이지 않는 값).</summary>
        public static bool IsExcluded(string path, AppSettings values)
            => path != null && path.StartsWith(CustomGraphicsPrefix, StringComparison.Ordinal)
               && values != null && values.graphics != null && !values.graphics.IsCustom;

        /// <summary>
        /// 두 값이 같은가 — 포트는 ""와 기본 포트를 같게, 글은 앞뒤 공백을 무시하고, 실수는 FloatTolerance까지, 그 밖(켜기·끄기·정수)은 그대로.
        /// </summary>
        public static bool Same(string path, object a, object b)
        {
            if (path == PortPath) return NormalizePort(a as string) == NormalizePort(b as string);
            if (a is string || b is string) return string.Equals((a as string ?? "").Trim(), (b as string ?? "").Trim(), StringComparison.Ordinal);
            if (a is float fa && b is float fb) return Math.Abs(fa - fb) <= FloatTolerance;
            return Equals(a, b);
        }

        /// <summary>
        /// 기본값을 바꾸기 전의 옛 기본값인가(C2 검토 후속 I2) — JsonUtility는 모든 칸을 써서 그 전에 만든 settings.json에는 옛 기본값이 남는다. 사용자가 바꾼 값이
        /// 아니라 세지 않는다: 최대 프레임 0.3(K4 2026-10-01이 0.111로 바꿨고 K11 이관은 최저·낮음·보통만 옮겨 높음 이상은 0.3이 남는다 —
        /// FrameLimitMigrationRules.IsLegacyDefault), 캐릭터 말투(LoRA) 끔(2026-08-27에 켬으로).
        /// </summary>
        public static bool IsLegacyDefault(string path, object value)
        {
            if (path == FrameLimitPath) return value is float f && FrameLimitMigrationRules.IsLegacyDefault(f);
            if (path == UseLoraPath) return value is bool b && b == LegacyUseLora;
            return false;
        }

        /// <summary>최대 프레임이 지금 화면 품질 프리셋의 권장 fps와 같은가(프리셋을 고를 때 GraphicsPanelController가 옮겨 놓은 값).</summary>
        static bool IsPresetFrameLimit(AppSettings values, Func<int, int> suggestedFpsOf)
        {
            if (suggestedFpsOf == null || values.graphics.IsCustom) return false;
            int fps = suggestedFpsOf(values.graphics.presetId);
            return fps > 0 && Math.Abs(values.graphics.frameLimit - GraphicsRules.FrameLimitFor(fps)) <= FloatTolerance;
        }

        /// <summary>포트 표기 — 앞뒤 공백을 걷고, 비었으면 기본 포트.</summary>
        static string NormalizePort(string port)
        {
            var p = (port ?? "").Trim();
            return p.Length == 0 ? DefaultPort : p;
        }
    }
}
