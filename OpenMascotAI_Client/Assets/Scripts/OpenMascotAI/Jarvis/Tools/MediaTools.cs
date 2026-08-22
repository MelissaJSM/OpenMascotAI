using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using OpenMascotAI.Jarvis.Tools.Native;
using OpenMascotAI.Settings;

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
                return Task.FromResult(ToolOutcome.Success(action));
            });

            yield return new LambdaTool("get_now_playing", JarvisCategories.Media, (a, h, ct) => Task.Run(() =>
            {
                try
                {
                    var r = PsRunner.Run(NowPlayingScript, 10);
                    var line = (r.Stdout ?? "").Trim();
                    if (r.ExitCode != 0 || line.Length == 0 || line == "NONE")
                        return ToolOutcome.NotSupported("재생 중인 미디어가 없어요");
                    var parts = line.Split('|');
                    if (parts.Length < 4) return ToolOutcome.NotSupported("재생 중인 미디어가 없어요");
                    return ToolOutcome.Success($"{parts[0]} | {parts[1]} | {parts[2]} | {parts[3]}");
                }
                catch (Exception e) { return ToolOutcome.NotSupported("지금 재생 정보를 가져오지 못했어요: " + e.Message); }
            }, ct));

            yield return new LambdaTool("play_file", JarvisCategories.Media, (a, h, ct) =>
            {
                var p = paths.Normalize(a.GetString("path"));
                if (p == null || !File.Exists(p)) return Task.FromResult(ToolOutcome.Failure("not_found", p));
                try { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true }); return Task.FromResult(ToolOutcome.Success("playing " + p)); }
                catch (Exception e) { return Task.FromResult(ToolOutcome.Failure("play_failed", e.Message)); }
            });

            yield return new LambdaTool("open_camera", JarvisCategories.Media,
                (a, h, ct) => Task.FromResult(OpenUri("microsoft.windows.camera:", "camera opened")));

            yield return new LambdaTool("open_sound_mixer", JarvisCategories.Media,
                (a, h, ct) => Task.FromResult(OpenUri("ms-settings:apps-volume", "sound mixer opened")));
        }

        static ToolOutcome OpenUri(string uri, string okMessage)
        {
            try { Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true }); return ToolOutcome.Success(okMessage); }
            catch (Exception e) { return ToolOutcome.Failure("open_failed", e.Message); }
        }

        // AsTask 리플렉션 헬퍼로 WinRT IAsyncOperation을 동기 대기 — 세션/미디어 속성이 없으면(예외) 'NONE'을 찍는다.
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
