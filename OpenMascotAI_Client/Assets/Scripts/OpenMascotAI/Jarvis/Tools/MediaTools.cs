// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/MediaTools.cs
// 자비스 media 카테고리 도구(media_control·get_now_playing·play_file·open_camera·open_sound_mixer). JarvisToolSet.CreateAll이 등록.
// 확인창: play_file이 실행 파일이면 powershell 그룹, 나머지는 없음. 스레드풀 실행.
// 미디어 키는 Native.Win32.Tap(keybd_event), 재생 정보는 WinRT SMTC를 PowerShell(PsRunner) 경유로 읽는다(클라에 WinRT 프로젝션 없음). 열기는 ShellLaunch.
// EN: Media tools. media_control taps VK_MEDIA_* keys; get_now_playing queries the WinRT media session manager
//     through a PowerShell script because the IL2CPP client has no WinRT projection; play_file/camera/mixer open via ShellLaunch.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

using OpenMascotAI.Native;
namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 미디어 도구(media_control·get_now_playing·play_file·open_camera·open_sound_mixer).
    /// media_control은 미디어 키(VK_MEDIA_*)를 그대로 눌러 시스템 기본 핸들러(현재 포커스 앱)에 맡긴다.
    /// get_now_playing은 GlobalSystemMediaTransportControlsSessionManager(WinRT)를 PowerShell로 호출한다 —
    /// 이 API를 지원하지 않는 앱(재생 세션이 없는 경우)은 NotSupported로 알린다.
    /// </summary>
    public static class MediaTools
    {
        /// <summary>미디어 도구 5종을 만든다. paths는 play_file의 경로 정규화용.</summary>
        public static IEnumerable<IJarvisTool> Create(JarvisPaths paths)
        {
            yield return new LambdaTool("media_control", JarvisCategories.Media, (a, h, ct) =>
            {
                var action = (a.GetString("action") ?? "").Trim().ToLowerInvariant();
                int vk;
                switch (action)
                {
                    case "play_pause": vk = Win32.VK_MEDIA_PLAY_PAUSE; break;
                    case "next": vk = Win32.VK_MEDIA_NEXT_TRACK; break;
                    case "prev": vk = Win32.VK_MEDIA_PREV_TRACK; break;
                    case "stop": vk = Win32.VK_MEDIA_STOP; break;
                    default: return Task.FromResult(ToolOutcome.Failure("unknown_action", action));
                }
                Win32.Tap(vk);
                // 미디어 키는 '보냈다'까지만 안다 — 어떤 앱이 어떻게 반응했는지, 지금 무슨 곡인지는 알 수 없다.
                // 모르는 자리를 비워 두면 모델이 채워 넣는다(타이머 길이를 지어낸 것과 같은 계열) — 모른다고 적는다.
                return Task.FromResult(ToolOutcome.Success(
                    $"미디어 키 '{MediaActionName(action)}'를 보냈어요 — 지금 재생 중인 곡은 알 수 없어요(get_now_playing으로 확인)"));
            });

            yield return new LambdaTool("get_now_playing", JarvisCategories.Media, (a, h, ct) => Task.Run(() =>
            {
                try
                {
                    var r = PsRunner.Run(NowPlayingScript, 10);
                    var line = (r.Stdout ?? "").Trim();
                    if (r.ExitCode != 0 || line.Length == 0 || line == "NONE")
                        return ToolOutcome.NotSupported("재생 중인 미디어가 없어요");
                    var text = FormatNowPlaying(line);
                    if (text == null) return ToolOutcome.NotSupported("재생 중인 미디어가 없어요");
                    return ToolOutcome.Success(text);
                }
                catch (Exception e) { return ToolOutcome.NotSupported("지금 재생 정보를 가져오지 못했어요: " + e.Message); }
            }, ct));

            yield return new LambdaTool("play_file", JarvisCategories.Media, (a, h, ct) =>
            {
                var p = paths.Normalize(a.GetString("path"));
                if (p == null || !File.Exists(p)) return Task.FromResult(ToolOutcome.Failure("not_found", p));
                return Task.FromResult(ShellLaunch.OpenDocument(p, h?.Settings, "playing " + p, "play_failed"));
                // 실행·스크립트가 아니라 '문서·미디어·폴더 허용 목록 밖'이면 확인(open_path와 같은 규칙, 부록 S4 ③). 정규화 경로로 판정한다.
            }, risk: a => { string np; try { np = paths.Normalize(a.GetString("path")) ?? a.GetString("path"); } catch (Exception) { np = a.GetString("path"); } return AppAliases.OpenNeedsConfirm(np) ? JarvisRiskGroups.Powershell : null; });

            yield return new LambdaTool("open_camera", JarvisCategories.Media,
                (a, h, ct) => Task.FromResult(ShellLaunch.OpenUrl("microsoft.windows.camera:", "camera opened")));

            yield return new LambdaTool("open_sound_mixer", JarvisCategories.Media,
                (a, h, ct) => Task.FromResult(ShellLaunch.OpenUrl("ms-settings:apps-volume", "sound mixer opened")));
        }

        // AsTask 리플렉션 헬퍼로 WinRT IAsyncOperation을 동기 대기 — 세션/미디어 속성이 없으면(예외) 'NONE'을 찍는다.
        /// <summary>media_control 동작 이름 — 결과 문구용. 모르는 값은 그대로 돌려준다(호출부가 이미 걸렀다).</summary>
        public static string MediaActionName(string action)
        {
            switch ((action ?? "").Trim().ToLowerInvariant())
            {
                case "play_pause": return "재생/일시정지";
                case "next": return "다음 곡";
                case "prev": return "이전 곡";
                case "stop": return "정지";
                default: return action ?? "";
            }
        }

        /// <summary>
        /// NowPlayingScript 출력("제목|아티스트|앱|상태")을 라벨 붙인 한 줄로. 쓸 수 없으면 null.
        ///
        /// 라벨이 필요한 이유: 라벨 없이 넘기면 모델이 어느 칸이 제목이고 어느 칸이 가수인지 뒤집는다.
        /// 빈 칸도 "(없음)"으로 채운다 — 비워 두면 모델이 지어낸다.
        /// </summary>
        public static string FormatNowPlaying(string line)
        {
            var raw = (line ?? "").Trim();
            if (raw.Length == 0 || raw == "NONE") return null;
            var parts = raw.Split('|');
            if (parts.Length < 4) return null;
            return "제목: " + Field(parts[0]) + " | 아티스트: " + Field(parts[1])
                 + " | 앱: " + Field(parts[2]) + " | 상태: " + Field(parts[3]);
        }

        /// <summary>빈 칸을 "(없음)"으로 — 모델이 빈자리를 지어내지 않게.</summary>
        static string Field(string v)
        {
            var t = (v ?? "").Trim();
            return t.Length == 0 ? "(없음)" : t;
        }

        /// <summary>
        /// get_now_playing이 PsRunner로 돌리는 PowerShell — GlobalSystemMediaTransportControlsSessionManager(WinRT)의 현재 세션에서
        /// "제목|아티스트|앱|상태" 한 줄을 찍는다. WinRT IAsyncOperation은 AsTask 리플렉션 헬퍼로 동기 대기하고, 세션·속성이 없거나
        /// 예외면 'NONE'. 값 안의 '|'는 '/'로 바꿔 구분자와 충돌하지 않게 한다.
        /// </summary>
        const string NowPlayingScript = @"
try {
    Add-Type -AssemblyName System.Runtime.WindowsRuntime
    $asTaskGeneric = ([System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
        $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'
    })[0]
    Function Await($WinRtTask, $ResultType) {
        $asTask = $asTaskGeneric.MakeGenericMethod($ResultType)
        $netTask = $asTask.Invoke($null, @($WinRtTask))
        $netTask.Wait(-1) | Out-Null
        $netTask.Result
    }
    [Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager,Windows.Media.Control,ContentType=WindowsRuntime] | Out-Null
    $mgr = Await ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager]::RequestAsync()) ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager])
    $session = $mgr.GetCurrentSession()
    if ($null -eq $session) { Write-Output 'NONE'; exit 0 }
    $info = Await ($session.TryGetMediaPropertiesAsync()) ([Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties])
    $playback = $session.GetPlaybackInfo()
    $title = ($info.Title -replace '\|', '/')
    $artist = ($info.Artist -replace '\|', '/')
    $app = ($session.SourceAppUserModelId -replace '\|', '/')
    Write-Output ($title + '|' + $artist + '|' + $app + '|' + $playback.PlaybackStatus)
} catch {
    Write-Output 'NONE'
}
";
    }
}
