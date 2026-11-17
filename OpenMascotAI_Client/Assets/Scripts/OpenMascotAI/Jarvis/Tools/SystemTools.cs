// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/SystemTools.cs
// 자비스 도구 — 시스템(set_volume·get_volume·set_mute·set_app_volume·set_audio_output·power·cancel_shutdown·get_system_info·
// get_battery·empty_recycle_bin·open_settings_page·toggle_dark_mode·set_wallpaper) + 장치 이름 매칭 헬퍼(AudioDeviceMatch).
// 확인: power(잠금 포함 전 동작)·empty_recycle_bin만. 메인스레드: get_system_info만(UnityEngine.SystemInfo). 나머지는 스레드풀.
// 볼륨·출력 장치는 CoreAudio COM, 전원은 Win32/shutdown.exe, 테마는 PsRunner로 레지스트리, 배경은 SystemParametersInfo.
// 볼륨·음소거·출력 장치·테마·배경은 이전 값을 잡아 WithUndo로 되돌리기를 등록한다(값이 그대로면 등록 안 함).
// EN: Jarvis system tools — volume/mute/per-app volume/output device (Core Audio COM), power (Win32 + shutdown.exe,
//     always confirmed), system info (main thread, UnityEngine.SystemInfo), battery, recycle bin (confirmed),
//     ms-settings pages, dark mode (registry via PowerShell) and wallpaper. Reversible ones register undo entries.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

using OpenMascotAI.Native;
namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>장치 이름 매칭(순수) — 완전 일치 → 부분 일치가 하나일 때. 여럿이면 -1 + 후보, 없으면 -1 + 빈 목록.</summary>
    public static class AudioDeviceMatch
    {
        /// <summary>names에서 query에 맞는 인덱스. 반환 -1이면 candidates로 구분한다 — 여럿이면 후보 목록, 없으면 빈 목록.</summary>
        public static int Pick(System.Collections.Generic.IList<string> names, string query, out System.Collections.Generic.List<string> candidates)
        {
            candidates = new System.Collections.Generic.List<string>();
            var q = (query ?? "").Trim();
            if (names == null || q.Length == 0) return -1;
            for (int i = 0; i < names.Count; i++)
                if (string.Equals(names[i], q, StringComparison.OrdinalIgnoreCase)) return i;
            int found = -1;
            for (int i = 0; i < names.Count; i++)
                if ((names[i] ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) { candidates.Add(names[i]); found = i; }
            if (candidates.Count == 1) { candidates.Clear(); return found; }
            return -1;
        }
    }

    /// <summary>
    /// 전원 도구(power)의 OS 창구 — 기본값은 실제 Win32·shutdown.exe 호출이고 테스트는 가짜로 갈아 끼운다(D29).
    /// 결과로 성공을 판정한다: 잠금·절전은 API 반환값, shutdown.exe는 종료 코드.
    /// </summary>
    public sealed class PowerPort
    {
        /// <summary>워크스테이션 잠금 — 받아들여졌으면 true.</summary>
        public Func<bool> Lock = Win32.LockWorkStation;
        /// <summary>절전(false)·최대 절전(true) — 들어갔다 돌아왔으면 true, 들어가지 못했으면 false.</summary>
        public Func<bool, bool> Suspend = hibernate => Win32.SetSuspendState(hibernate, false, false);
        /// <summary>shutdown.exe를 인자로 실행해 종료 코드를 돌려준다 — 시작 실패는 -1, 5초 안에 안 끝나면 0(명령은 받아들여졌다).</summary>
        public Func<string, int> RunShutdown = RunShutdownExe;

        /// <summary>RunShutdown 기본 구현 — UseShellExecute=false(IL2CPP에서 동작하는 경로)로 숨겨 띄우고 종료 코드를 읽는다.
        /// 지연 예약(/t N)도 명령 자체는 곧바로 끝나므로 명령 실행 성공까지만 판정된다.</summary>
        static int RunShutdownExe(string args)
        {
            using (var p = Process.Start(new ProcessStartInfo("shutdown.exe", args) { UseShellExecute = false, CreateNoWindow = true }))
            {
                if (p == null) return -1;
                return p.WaitForExit(5000) ? p.ExitCode : 0;
            }
        }
    }

    /// <summary>
    /// 시스템 도구(볼륨·음소거·앱별 볼륨·출력 장치·전원·시스템 정보·배터리·휴지통·설정 페이지·다크 모드·배경화면).
    /// 볼륨은 Core Audio COM(CoreAudio), 전원은 Win32/shutdown.exe, 나머지는 셸 URI·레지스트리.
    /// </summary>
    public static class SystemTools
    {
        /// <summary>시스템 도구 14종을 만든다. paths는 set_wallpaper의 경로 정규화에만 쓴다.</summary>
        public static IEnumerable<IJarvisTool> Create(JarvisPaths paths)
        {
            yield return new LambdaTool("set_volume", JarvisCategories.System, (a, h, ct) => Task.FromResult(Audio(() =>
            {
                int level = Math.Max(0, Math.Min(100, a.GetInt("level", 50)));
                int prev = CoreAudio.GetMasterVolume();
                CoreAudio.SetMasterVolume(level);
                var r = ToolOutcome.Success($"volume: {level}%{RoutedNote()}");
                if (prev == level) return r;   // 값이 그대로면 되돌릴 게 없다(배경·테마·밝기와 같은 규칙)
                return r.WithUndo($"볼륨: {prev}% → {level}%", () => Task.FromResult(Audio(() => { CoreAudio.SetMasterVolume(prev); return $"볼륨을 {prev}%로 되돌렸어요"; })));
            })));

            yield return new LambdaTool("get_volume", JarvisCategories.System, (a, h, ct) => Task.FromResult(Audio(()
                => $"volume: {CoreAudio.GetMasterVolume()}%{(CoreAudio.GetMute() ? " (muted)" : "")}{RoutedNote()}")));

            yield return new LambdaTool("set_mute", JarvisCategories.System, (a, h, ct) => Task.FromResult(Audio(() =>
            {
                bool on = a.GetBool("on", true);
                bool prev = CoreAudio.GetMute();
                CoreAudio.SetMute(on);
                var r = ToolOutcome.Success((on ? "muted" : "unmuted") + RoutedNote());
                if (prev == on) return r;
                return r.WithUndo(on ? "음소거" : "음소거 해제", () => Task.FromResult(Audio(() => { CoreAudio.SetMute(prev); return prev ? "다시 음소거했어요" : "음소거를 풀었어요"; })));
            })));

            // 마이크 음소거(점검 2026-11-17 T2) — 마이크 도구가 없을 때 "마이크 음소거"가 스피커 set_mute로 갔다(실측 10/10). 기본 녹음 장치(통신 장치 포함)를
            // 음소거한다. 캐릭터 앱의 음성 입력도 같은 마이크라 음소거 뒤에는 말로 다시 풀 수 없다 — 결과 글에 실어 모델이 알리게 한다.
            yield return new LambdaTool("set_mic_mute", JarvisCategories.System, (a, h, ct) => Task.FromResult(Audio(() =>
            {
                bool on = a.GetBool("on", true);
                bool prev = CoreAudio.GetCaptureMute();
                CoreAudio.SetCaptureMute(on);
                var r = ToolOutcome.Success(on
                    ? "마이크를 음소거했어요 — 이제 말로 불러도 들리지 않으니, 다시 켜려면 글로 '마이크 음소거 풀어줘'라고 하거나 되돌리기를 쓰세요"
                    : "마이크 음소거를 풀었어요");
                if (prev == on) return r;
                return r.WithUndo(on ? "마이크 음소거" : "마이크 음소거 해제", () => Task.FromResult(Audio(() => { CoreAudio.SetCaptureMute(prev); return prev ? "마이크를 다시 음소거했어요" : "마이크 음소거를 풀었어요"; })));
            })));

            yield return new LambdaTool("set_app_volume", JarvisCategories.System, (a, h, ct) =>
            {
                string app = a.GetString("app");
                if (string.IsNullOrWhiteSpace(app)) return Task.FromResult(ToolOutcome.Failure("missing app"));
                int level = Math.Max(0, Math.Min(100, a.GetInt("level", 50)));
                try
                {
                    var names = Win32Process.ProcessNameMap();   // 세션마다 스냅샷을 다시 뜨지 않도록 한 번만
                    int hits = CoreAudio.SetAppVolume(AppAliases.ProcessNameFor(app), level, pid => names.TryGetValue(pid, out var n) ? n : null);
                    return Task.FromResult(hits > 0
                        ? ToolOutcome.Success($"{app} volume: {level}% ({hits} session{(hits > 1 ? "s" : "")})")
                        : ToolOutcome.Failure("session_not_found", $"'{app}' 오디오 세션이 없어요 — 소리를 내고 있는 앱만 조절할 수 있어요"));
                }
                catch (Exception e) { return Task.FromResult(ToolOutcome.Failure("audio_failed", e.Message)); }
            });

            // 출력 장치 전환(3차 스펙 §4) — 부분 이름 매칭, 빈 device는 목록. 성공 시 이전 장치로 되돌리기.
            yield return new LambdaTool("set_audio_output", JarvisCategories.System, (a, h, ct) => Task.FromResult(Audio(() =>
            {
                System.Collections.Generic.List<CoreAudio.RenderDevice> devices;
                try { devices = CoreAudio.ListRenderDevices(); }
                catch (Exception e)
                {
                    ShellLaunch.OpenUrl("ms-settings:sound");
                    return ToolOutcome.NotSupported("재생 장치 목록을 읽지 못했어요 — 소리 설정 창을 열어뒀어요 (" + e.Message + ")");
                }
                if (devices.Count == 0) return ToolOutcome.Failure("not_found", "재생 장치가 하나도 없어요");
                var q = (a.GetString("device") ?? "").Trim();
                if (q.Length == 0) return ToolOutcome.Success(DescribeOutputs(devices));
                var names = devices.ConvertAll(d => d.Name);
                int idx = AudioDeviceMatch.Pick(names, q, out var cands);
                if (idx < 0)
                    return cands.Count > 1
                        ? ToolOutcome.Failure("ambiguous", $"'{q}'에 맞는 장치가 여럿이에요: {string.Join(", ", cands)} — 어느 것인가요?")
                        : ToolOutcome.Failure("not_found", $"'{q}' 장치가 없어요\n" + DescribeOutputs(devices));
                var target = devices[idx];
                if (CoreAudio.ProcessRenderRouted)
                {
                    // 앱별 출력 지정 중 — IsDefault·역할별 스냅샷은 캐릭터 출력 장치로 가상화돼 시스템 기본을 알 수 없다(스펙 sound-settings §7).
                    // "이미 …" 판단과 되돌리기(스냅샷)는 믿을 수 없어 건너뛰고, 전환 자체는 IPolicyConfig가 실제 시스템 기본을 바꾼다.
                    try { CoreAudio.SetDefaultRenderDevice(target.Id); }
                    catch (Exception e)
                    {
                        ShellLaunch.OpenUrl("ms-settings:sound");
                        return ToolOutcome.NotSupported("이 PC에서는 출력 장치를 직접 바꾸지 못했어요 — 소리 설정 창을 열어뒀어요 (" + e.Message + ")");
                    }
                    return ToolOutcome.Success($"소리를 '{target.Name}'(으)로 바꿨어요 — 캐릭터 목소리는 설정 창 '소리·마이크' 탭에서 고른 장치로 계속 나가요");
                }
                var prev = devices.Find(d => d.IsDefault);
                if (target.IsDefault) return ToolOutcome.Success($"이미 '{target.Name}'(으)로 나가고 있어요");
                // 역할별(콘솔·멀티미디어·통신) 이전 장치를 각각 기억한다 — 통신만 헤드셋이던 구성을 되돌리기가 뭉개면 안 된다(리뷰 M5).
                string[] prevRoles;
                try { prevRoles = CoreAudio.DefaultRenderDeviceIds(); } catch { prevRoles = null; }
                try { CoreAudio.SetDefaultRenderDevice(target.Id); }
                catch (Exception e)
                {
                    // 비공개 API라 보증이 없다 — 중간에 실패했으면 이전 구성으로 되돌리려 시도한 뒤 정직하게 알리고 소리 설정 페이지를 열어 준다.
                    try { if (prevRoles != null) CoreAudio.SetDefaultRenderDeviceRoles(prevRoles); } catch { }
                    ShellLaunch.OpenUrl("ms-settings:sound");
                    return ToolOutcome.NotSupported("이 PC에서는 출력 장치를 직접 바꾸지 못했어요 — 소리 설정 창을 열어뒀어요 (" + e.Message + ")");
                }
                var ok = ToolOutcome.Success($"소리를 '{target.Name}'(으)로 바꿨어요");
                if (prev == null || prevRoles == null) return ok;
                return ok.WithUndo($"출력 장치: {prev.Name} → {target.Name}", () => Task.FromResult(Audio(() =>
                {
                    var now = CoreAudio.ListRenderDevices();
                    foreach (var id in prevRoles)
                        if (!string.IsNullOrEmpty(id) && !now.Exists(d => string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase)))
                            return ToolOutcome.Failure("undo_stale", "그 뒤에 바뀌어서 되돌릴 수 없어요: 이전 장치가 지금 없어요");
                    CoreAudio.SetDefaultRenderDeviceRoles(prevRoles);
                    return ToolOutcome.Success($"소리를 '{prev.Name}'(으)로 되돌렸어요");
                })));
            })));

            yield return new LambdaTool("power", JarvisCategories.System,
                (a, h, ct) => Task.FromResult(Power(a.GetString("action"), a.GetInt("delay_sec", 0))),
                // 잠금 포함 전 동작 power 확인 — 구현 초기에 "잠금은 되돌릴 수 있으니 확인 없이"
                // 예외를 뒀지만, 설정 탭 문구("전원·네트워크 토글 (잠금·절전…)")·체크리스트 10번과
                // 어긋났고 실측에서도 묻지 않고 잠겨 놀랐다는 제보(2026-08-28) — 예외 제거.
                risk: a => JarvisRiskGroups.Power);

            yield return new LambdaTool("cancel_shutdown", JarvisCategories.System, (a, h, ct) =>
            {
                var r = PsRunner.RunCmd("shutdown /a", 10);
                return Task.FromResult(r.ExitCode == 0
                    ? ToolOutcome.Success("예약된 종료를 취소했어요")
                    : ToolOutcome.Success("취소할 예약된 종료가 없어요"));
            });

            yield return new LambdaTool("get_system_info", JarvisCategories.System,
                (a, h, ct) => Task.FromResult(ToolOutcome.Success(SystemInfoText())), mainThread: true);

            yield return new LambdaTool("get_battery", JarvisCategories.System,
                (a, h, ct) => Task.FromResult(ToolOutcome.Success(BatteryText())));

            yield return new LambdaTool("empty_recycle_bin", JarvisCategories.System, (a, h, ct) =>
            {
                try
                {
                    // SHERB_NOCONFIRMATION(1) | SHERB_NOPROGRESSUI(2) | SHERB_NOSOUND(4)
                    int rc = Win32.SHEmptyRecycleBin(IntPtr.Zero, null, 1 | 2 | 4);
                    // 0x8000FFFF(E_UNEXPECTED)는 "이미 비어 있음"으로 오는 경우가 많다.
                    return Task.FromResult(rc == 0 || rc == unchecked((int)0x8000FFFF)
                        ? ToolOutcome.Success("휴지통을 비웠어요")
                        : ToolOutcome.Failure("empty_failed", $"0x{rc:X8}"));
                }
                catch (Exception e) { return Task.FromResult(ToolOutcome.Failure("empty_failed", e.Message)); }
            }, risk: _ => JarvisRiskGroups.Recycle);

            yield return new LambdaTool("open_settings_page", JarvisCategories.System, (a, h, ct) =>
            {
                string page = a.GetString("page", "home");
                string uri = SettingsUri(page);
                if (uri == null) return Task.FromResult(ToolOutcome.Failure("unknown_page", $"'{page}' 설정 페이지를 몰라요"));
                return Task.FromResult(ShellLaunch.OpenUrl(uri, "opened: " + uri));
            });

            yield return new LambdaTool("toggle_dark_mode", JarvisCategories.System, (a, h, ct) =>
            {
                bool on = a.GetBool("on", true);
                // 이전 값 — 앱·시스템 두 키를 따로 읽는다("사용자 지정" 모드는 둘이 다르다). 못 읽으면 되돌리기를 등록하지 않는다.
                var read = PsRunner.Run($"$p = Get-ItemProperty -Path '{ThemeKey}'; \"$($p.AppsUseLightTheme)`n$($p.SystemUsesLightTheme)\"", 15);
                var prev = read.ExitCode == 0 && read.Stderr.Length == 0 ? ParseInts(read.Stdout, 2) : null;
                int light = on ? 0 : 1;
                var r = ApplyTheme(light, light);
                if (!r.Ok || prev == null) return Task.FromResult(r);
                int prevApps = prev[0], prevSystem = prev[1];
                if (prevApps == light && prevSystem == light) return Task.FromResult(r);
                return Task.FromResult(r.WithUndo(on ? "테마: 어두운 모드" : "테마: 밝은 모드", () => Task.FromResult(ApplyTheme(prevApps, prevSystem))));
            });

            yield return new LambdaTool("set_wallpaper", JarvisCategories.System, (a, h, ct) =>
            {
                string path = paths.Normalize(a.GetString("path"));
                if (string.IsNullOrEmpty(path)) return Task.FromResult(ToolOutcome.Failure("missing path"));
                if (!File.Exists(path)) return Task.FromResult(ToolOutcome.Failure("not_found", path));
                // SystemParametersInfo는 그림이 아닌 파일에도 true를 돌려주고 배경을 검게 만든다 — 확장자를 먼저 거른다.
                if (Array.IndexOf(WallpaperExt, Path.GetExtension(path).ToLowerInvariant()) < 0)
                    return Task.FromResult(ToolOutcome.Failure("not_image", "배경화면은 jpg·png·bmp 그림만 쓸 수 있어요"));
                string prev = Win32.GetWallpaperPath();
                var r = ApplyWallpaper(path);
                if (!r.Ok || string.IsNullOrEmpty(prev) || !File.Exists(prev) || string.Equals(prev, path, StringComparison.OrdinalIgnoreCase))
                    return Task.FromResult(r);
                return Task.FromResult(r.WithUndo($"배경화면: {Path.GetFileName(path)}", () => Task.FromResult(
                    File.Exists(prev) ? ApplyWallpaper(prev) : ToolOutcome.Failure("undo_stale", "그 뒤에 바뀌어서 되돌릴 수 없어요: 이전 배경 파일이 없어요"))));
            });
        }

        /// <summary>다크 모드 값이 있는 레지스트리 키(PowerShell 드라이브 표기) — AppsUseLightTheme·SystemUsesLightTheme 두 DWORD.</summary>
        const string ThemeKey = @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        /// <summary>앱·시스템 테마 값을 각각 쓴다(0=어두움, 1=밝음). PowerShell은 Set-ItemProperty가 실패해도(권한·키 없음)
        /// 종료 코드 0으로 끝나는 일이 있다 — 오류 스트림에 뭔가 찍혔으면 실패로 본다(DisplayTools 밝기와 같은 판정).</summary>
        static ToolOutcome ApplyTheme(int appsLight, int systemLight)
        {
            var r = PsRunner.Run($"Set-ItemProperty -Path '{ThemeKey}' -Name AppsUseLightTheme -Value {appsLight} -Type DWord; " +
                                 $"Set-ItemProperty -Path '{ThemeKey}' -Name SystemUsesLightTheme -Value {systemLight} -Type DWord", 15);
            if (!(r.ExitCode == 0 && r.Stderr.Length == 0)) return ToolOutcome.Failure("theme_failed", r.Combined);
            if (appsLight == systemLight) return ToolOutcome.Success(appsLight == 0 ? "어두운 모드로 바꿨어요" : "밝은 모드로 바꿨어요");
            return ToolOutcome.Success($"테마를 되돌렸어요 (앱 {(appsLight == 0 ? "어두움" : "밝음")}, 시스템 {(systemLight == 0 ? "어두움" : "밝음")})");
        }

        /// <summary>SystemParametersInfo(SPI_SETDESKWALLPAPER)로 배경을 바꾸고 레지스트리에 기록·브로드캐스트한다. 되돌리기도 같은 경로.</summary>
        static ToolOutcome ApplyWallpaper(string path)
        {
            try
            {
                bool ok = Win32.SystemParametersInfo(Win32.SPI_SETDESKWALLPAPER, 0, path, Win32.SPIF_UPDATEINIFILE | Win32.SPIF_SENDWININICHANGE);
                return ok ? ToolOutcome.Success("배경화면을 바꿨어요: " + Path.GetFileName(path)) : ToolOutcome.Failure("wallpaper_failed", path);
            }
            catch (Exception e) { return ToolOutcome.Failure("wallpaper_failed", e.Message); }
        }

        /// <summary>PowerShell 출력 첫 줄의 정수(없으면 null) — 밝기 이전 값 읽기.</summary>
        public static int? ParseFirstInt(string stdout)
        {
            var v = ParseInts(stdout, 1);
            return v == null ? (int?)null : v[0];
        }

        /// <summary>PowerShell 출력을 줄 단위 정수 count개로. 줄이 모자라거나 하나라도 정수가 아니면 null — 테마 두 키 읽기.</summary>
        public static int[] ParseInts(string stdout, int count)
        {
            var lines = (stdout ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length < count) return null;
            var result = new int[count];
            for (int i = 0; i < count; i++)
                if (!int.TryParse(lines[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out result[i])) return null;
            return result;
        }

        /// <summary>배경화면으로 허용하는 확장자 — 윈도우가 바탕화면 배경으로 받아주는 형식.</summary>
        static readonly string[] WallpaperExt = { ".jpg", ".jpeg", ".png", ".bmp" };

        /// <summary>현재 라우팅 상태(ProcessRenderRouted)를 넣어 DescribeOutputs를 부르는 편의 오버로드.</summary>
        static string DescribeOutputs(System.Collections.Generic.List<CoreAudio.RenderDevice> devices)
            => DescribeOutputs(devices, CoreAudio.ProcessRenderRouted);

        /// <summary>출력 장치 목록 문구. routed(앱별 출력 지정 중)면 IsDefault가 캐릭터 출력 장치로 가상화돼 있어 "(현재)"를 표시하지 않는다.</summary>
        public static string DescribeOutputs(System.Collections.Generic.List<CoreAudio.RenderDevice> devices, bool routed)
        {
            var sb = new StringBuilder();
            if (routed) sb.Append("현재: (캐릭터 목소리는 설정 창 '소리·마이크' 탭에서 따로 지정됨 — 시스템 기본은 확인 불가)");
            else
            {
                var cur = devices.Find(d => d.IsDefault);
                sb.Append("현재: ").Append(cur != null ? cur.Name : "(모름)");
            }
            foreach (var d in devices) sb.Append("\n- ").Append(d.Name).Append(!routed && d.IsDefault ? " (현재)" : "");
            return sb.ToString();
        }

        /// <summary>앱별 출력 지정 중이면 마스터 볼륨·음소거가 캐릭터 출력 장치 기준이라는 꼬리표(가상화된 기본 장치를 조절하므로).</summary>
        static string RoutedNote() => CoreAudio.ProcessRenderRouted ? " (캐릭터 출력 장치 기준)" : "";

        // ── 설정 페이지 별칭 ──────────────────────────────────────────────
        /// <summary>open_settings_page의 page 별칭(영문·한글) → ms-settings: 뒤에 붙는 URI 꼬리. "home"은 빈 꼬리(설정 홈).</summary>
        static readonly Dictionary<string, string> SettingsPages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["display"] = "display", ["디스플레이"] = "display", ["화면"] = "display",
            ["sound"] = "sound", ["소리"] = "sound", ["사운드"] = "sound",
            ["bluetooth"] = "bluetooth", ["블루투스"] = "bluetooth",
            ["network"] = "network", ["네트워크"] = "network", ["wifi"] = "network", ["와이파이"] = "network",
            ["update"] = "windowsupdate", ["업데이트"] = "windowsupdate", ["windows update"] = "windowsupdate",
            ["apps"] = "appsfeatures", ["앱"] = "appsfeatures",
            ["privacy"] = "privacy", ["개인정보"] = "privacy",
            ["night_light"] = "nightlight", ["야간 모드"] = "nightlight", ["nightlight"] = "nightlight",
            ["personalization"] = "personalization", ["개인 설정"] = "personalization", ["배경"] = "personalization",
            ["power"] = "powersleep", ["전원"] = "powersleep", ["절전"] = "powersleep",
            ["storage"] = "storagesense", ["저장소"] = "storagesense",
            ["notifications"] = "notifications", ["알림"] = "notifications",
            ["mouse"] = "mousetouchpad", ["마우스"] = "mousetouchpad",
            ["keyboard"] = "typing", ["키보드"] = "typing",
            ["language"] = "regionlanguage", ["언어"] = "regionlanguage",
            ["datetime"] = "dateandtime", ["시간"] = "dateandtime", ["날짜"] = "dateandtime",
            ["about"] = "about", ["정보"] = "about",
            ["home"] = "", ["홈"] = "",
        };

        /// <summary>설정 페이지 별칭 → ms-settings URI. 이미 `ms-settings:`면 그대로. 모르면 null.</summary>
        public static string SettingsUri(string page)
        {
            var p = (page ?? "").Trim();
            if (p.Length == 0) return null;
            if (p.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase)) return p;
            return SettingsPages.TryGetValue(p, out var tail) ? "ms-settings:" + tail : null;
        }

        // ── 전원 ─────────────────────────────────────────────────────────
        /// <summary>shutdown.exe 인자. 잠금·절전·최대 절전은 shutdown.exe를 쓰지 않으므로 null.</summary>
        public static string ShutdownArgs(string action, int delaySec)
        {
            int d = Math.Max(0, delaySec);
            switch ((action ?? "").Trim().ToLowerInvariant())
            {
                case "shutdown": return $"/s /t {d}";
                case "restart": return $"/r /t {d}";
                case "sign_out": return "/l";
                default: return null;
            }
        }

        /// <summary>실제 OS 창구로 power를 실행한다(power 도구가 부르는 진입점).</summary>
        public static ToolOutcome Power(string action, int delaySec) => Power(action, delaySec, null);

        /// <summary>
        /// power 도구 본체 — lock/sleep/hibernate는 Win32 직접 호출(즉시), shutdown/restart/sign_out은 shutdown.exe(delay_sec 지연, cancel_shutdown으로 취소 가능).
        /// shutdown.exe는 UseShellExecute=false 경로라 IL2CPP에서도 동작한다. 모르는 action은 unknown_action.
        /// port가 null이면 실제 OS 창구(테스트는 가짜를 넘긴다).
        /// </summary>
        public static ToolOutcome Power(string action, int delaySec, PowerPort port)
        {
            var io = port ?? new PowerPort();
            var act = (action ?? "").Trim().ToLowerInvariant();
            try
            {
                switch (act)
                {
                    case "lock":
                        // 반환값으로 판정(D29) — 전에는 잠금이 거부돼도 "잠갔어요"라고 했다.
                        return io.Lock()
                            ? ToolOutcome.Success("잠갔어요")
                            : ToolOutcome.Failure("lock_failed", "잠그지 못했어요 — 이 PC에서 잠금이 막혀 있을 수 있어요(그룹 정책·원격 세션)");
                    case "sleep":
                        return io.Suspend(false)
                            ? ToolOutcome.Success("절전으로 들어갈게요")
                            : ToolOutcome.Failure("sleep_failed", "절전에 들어가지 못했어요 — 전원 설정에서 절전이 꺼져 있을 수 있어요");
                    case "hibernate":
                        return io.Suspend(true)
                            ? ToolOutcome.Success("최대 절전으로 들어갈게요")
                            : ToolOutcome.Failure("sleep_failed", "최대 절전에 들어가지 못했어요 — 이 PC에서 최대 절전이 꺼져 있을 수 있어요(powercfg /hibernate on)");
                    case "shutdown":
                    case "restart":
                    case "sign_out":
                    {
                        var args = ShutdownArgs(act, delaySec);
                        // 지연 예약은 명령이 곧바로 0으로 끝나므로 "명령이 받아들여졌는가"까지만 본다 — 1190(이미 예약됨)·5(권한 없음) 등은 실패.
                        int exit = io.RunShutdown(args);
                        if (exit != 0)
                            return ToolOutcome.Failure("shutdown_failed", exit < 0
                                ? "shutdown.exe를 실행하지 못했어요"
                                : $"shutdown.exe가 거절했어요 (코드 {exit}{(exit == 1190 ? " — 이미 예약된 종료가 있어요, cancel_shutdown으로 먼저 취소하세요" : "")})");
                        string what = act == "shutdown" ? "종료" : act == "restart" ? "재시작" : "로그아웃";
                        // 예약 시간은 사람 단위로 돌려준다(점검 2026-11-17 T1) — 모델이 "2시간 뒤"를 720초로 넣고도 "2시간 뒤에 꺼져요"라고 말했다.
                        // 결과 글이 "12분 뒤(14:15쯤)"이면 모델의 마무리 말이 실제 예약을 따라간다.
                        return ToolOutcome.Success(delaySec > 0 && act != "sign_out"
                            ? $"{TimerStore.Duration(TimeSpan.FromSeconds(delaySec))} 뒤({DateTime.Now.AddSeconds(delaySec).ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture)}쯤) {what}할게요 (cancel_shutdown으로 취소)"
                            : $"{what}할게요");
                    }
                    default:
                        return ToolOutcome.Failure("unknown_action", $"'{action}' — lock/sleep/hibernate/shutdown/restart/sign_out 중에서 골라주세요");
                }
            }
            catch (Exception e) { return ToolOutcome.Failure("power_failed", e.Message); }
        }

        // ── 시스템 정보 ───────────────────────────────────────────────────
        /// <summary>바이트 → "12.3 GB".</summary>
        public static string Gb(long bytes)
            => (bytes / 1073741824.0).ToString("0.#", CultureInfo.InvariantCulture) + " GB";

        /// <summary>get_system_info 본문 — OS/CPU/RAM/GPU(UnityEngine.SystemInfo, 메인스레드 필요)·고정 디스크 여유·가동 시간·배터리. 각 구역은 실패해도 나머지를 채운다.</summary>
        static string SystemInfoText()
        {
            var sb = new StringBuilder();
            try
            {
                sb.Append("OS: ").Append(UnityEngine.SystemInfo.operatingSystem).Append('\n');
                sb.Append("CPU: ").Append(UnityEngine.SystemInfo.processorType).Append(" (").Append(UnityEngine.SystemInfo.processorCount).Append(" threads)\n");
                sb.Append("RAM: ").Append(UnityEngine.SystemInfo.systemMemorySize).Append(" MB\n");
                sb.Append("GPU: ").Append(UnityEngine.SystemInfo.graphicsDeviceName).Append(" (").Append(UnityEngine.SystemInfo.graphicsMemorySize).Append(" MB)\n");
            }
            catch { /* 배치/테스트 환경에서 일부 값이 없을 수 있다 */ }

            try
            {
                foreach (var d in DriveInfo.GetDrives())
                {
                    // DriveType을 먼저 본다 — IsReady는 네트워크/광학 드라이브에서 수 초씩 멈출 수 있다(메인스레드 정지).
                    if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                    sb.Append("Disk ").Append(d.Name).Append(": ").Append(Gb(d.AvailableFreeSpace)).Append(" free / ").Append(Gb(d.TotalSize)).Append('\n');
                }
            }
            catch { }

            try
            {
                var up = TimeSpan.FromMilliseconds(Win32.GetTickCount64());
                sb.Append("Uptime: ").Append((int)up.TotalHours).Append("시간 ").Append(up.Minutes).Append("분\n");
            }
            catch { }

            sb.Append("Battery: ").Append(BatteryText());
            return sb.ToString().TrimEnd();
        }

        /// <summary>get_battery 본문 — GetSystemPowerStatus로 잔량·충전 여부·남은 시간. 배터리가 없으면 "none (desktop)".</summary>
        static string BatteryText()
        {
            try
            {
                if (!Win32.GetSystemPowerStatus(out var s)) return "unknown";
                // BatteryFlag 128 = 배터리 없음, LifePercent 255 = 알 수 없음 → 데스크톱
                if ((s.BatteryFlag & 128) != 0 || s.BatteryLifePercent == 255) return "none (desktop)";
                string ac = s.ACLineStatus == 1 ? "charging" : "on battery";
                var sb = new StringBuilder();
                sb.Append(s.BatteryLifePercent).Append("% (").Append(ac).Append(')');
                if (s.ACLineStatus != 1 && s.BatteryLifeTime > 0)
                    sb.Append(" — 약 ").Append(s.BatteryLifeTime / 3600).Append("시간 ").Append(s.BatteryLifeTime % 3600 / 60).Append("분 남음");
                return sb.ToString();
            }
            catch (Exception e) { return "unknown (" + e.Message + ")"; }
        }

        // ── 헬퍼 ─────────────────────────────────────────────────────────
        /// <summary>Core Audio COM 호출을 한 겹 감싼다 — 오디오 장치가 없거나 COM이 막힌 환경에서 도구가 죽지 않게.</summary>
        static ToolOutcome Audio(Func<string> act)
        {
            try { return ToolOutcome.Success(act()); }
            catch (Exception e) { return ToolOutcome.Failure("audio_failed", e.Message); }
        }

        /// <summary>결과에 Undo를 실어야 하는 오디오 도구용 — 람다가 ToolOutcome을 직접 만든다.</summary>
        static ToolOutcome Audio(Func<ToolOutcome> act)
        {
            try { return act(); }
            catch (Exception e) { return ToolOutcome.Failure("audio_failed", e.Message); }
        }

        // pid→이름은 Win32Process.ProcessNameMap()으로 — BCL Process는 IL2CPP에서 32비트 앱 이름을 놓칠 수 있다(close_app 오보 수정과 같은 이유).
    }
}
