using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 네트워크 도구(get_network_status·toggle_wifi·toggle_bluetooth·ping·speed_test_open).
    /// 어댑터 목록은 .NET(NetworkInterface), 무선 SSID·신호는 netsh 출력 파싱이다.
    /// Wi-Fi 껐다 켜기는 어댑터를 통째로 내리는 일이라(원격 접속·다운로드가 끊긴다) power 위험 그룹으로 확인을 받는다.
    /// </summary>
    public static class NetworkTools
    {
        /// <summary>`netsh wlan show interfaces` 같은 "키 : 값" 출력에서 한 줄을 뽑는다. 없으면 null.</summary>
        public static string ParseNetsh(string output, string key)
        {
            if (string.IsNullOrEmpty(output) || string.IsNullOrWhiteSpace(key)) return null;
            var m = Regex.Match(output, @"^[ \t]*" + Regex.Escape(key.Trim()) + @"[ \t]*:[ \t]*(.+?)[ \t]*$",
                                RegexOptions.Multiline | RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.Trim() : null;
        }

        /// <summary>
        /// 사람이 읽는 네트워크 요약. 마지막 줄은 항상 `network: up|down, internet: reachable|unreachable|skipped`.
        /// probeInternet=false면 외부로 패킷을 보내지 않고, probeWifi=false면 netsh 프로세스도 띄우지 않는다(테스트·오프라인).
        /// </summary>
        public static string StatusText(bool probeInternet = true, bool probeWifi = true)
        {
            var sb = new StringBuilder();
            bool up = false;
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    string ip = null;
                    try
                    {
                        foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                            if (ua.Address != null && ua.Address.AddressFamily == AddressFamily.InterNetwork)
                            { ip = ua.Address.ToString(); break; }
                    }
                    catch (Exception) { }
                    if (ip == null) continue;   // IPv4가 없는 가상 어댑터는 접속 상태로 보지 않는다
                    up = true;
                    sb.Append("- ").Append(ni.Name).Append(" [").Append(ni.NetworkInterfaceType).Append("] ").Append(ip).Append('\n');
                }
            }
            catch (Exception e) { sb.Append("- (어댑터 목록 실패: ").Append(e.Message).Append(")\n"); }

            if (probeWifi)
            {
                try
                {
                    var r = PsRunner.RunCmd("netsh wlan show interfaces", 8);
                    var text = r.Combined;
                    var ssid = ParseNetsh(text, "SSID");
                    var signal = ParseNetsh(text, "Signal") ?? ParseNetsh(text, "신호");   // 한글 윈도우
                    if (!string.IsNullOrEmpty(ssid))
                        sb.Append("- wifi: ").Append(ssid).Append(string.IsNullOrEmpty(signal) ? "" : " (" + signal + ")").Append('\n');
                }
                catch (Exception) { }   // 무선 어댑터가 없으면 netsh가 실패한다 — 유선만 보고하면 된다
            }

            string internet = !probeInternet ? "skipped" : (PingOnce("1.1.1.1", 1500) ? "reachable" : "unreachable");
            sb.Append("network: ").Append(up ? "up" : "down").Append(", internet: ").Append(internet);
            return sb.ToString();
        }

        static bool PingOnce(string host, int timeoutMs)
        {
            try
            {
                using (var p = new Ping())
                {
                    var reply = p.Send(host, timeoutMs);
                    return reply != null && reply.Status == IPStatus.Success;
                }
            }
            catch (Exception) { return false; }
        }

        public static IEnumerable<IJarvisTool> Create()
        {
            yield return new LambdaTool("get_network_status", JarvisCategories.Network,
                (a, h, ct) => Task.Run(() =>
                {
                    try { return ToolOutcome.Success(StatusText()); }
                    catch (Exception e) { return ToolOutcome.Failure("network_status_failed", e.Message); }
                }, ct));

            yield return new LambdaTool("toggle_wifi", JarvisCategories.Network, (a, h, ct) => Task.Run(() =>
            {
                bool on = a.GetBool("on", true);
                try
                {
                    var r = PsRunner.RunCmd($"netsh interface set interface \"Wi-Fi\" admin={(on ? "enable" : "disable")}", 15);
                    if (r.ExitCode != 0)
                        return ToolOutcome.Failure("wifi_failed",
                            $"Wi-Fi를 {(on ? "켜지" : "끄지")} 못했어요 — 관리자 권한이 필요하거나 어댑터 이름이 'Wi-Fi'가 아닐 수 있어요");
                    return ToolOutcome.Success("wifi: " + (on ? "on" : "off"));
                }
                catch (Exception e) { return ToolOutcome.Failure("wifi_failed", e.Message); }
            }, ct), risk: a => JarvisRiskGroups.Power);

            // 블루투스 라디오 전원은 데스크톱 앱에 열린 API가 없다(RadioManager는 패키지 앱 동의 필요) — 설정 창까지만.
            // 설정 페이지를 여는 것뿐이라 power 확인을 받지 않는다(아무것도 끄지 않는 일에 "정말요?"를 묻지 않는다).
            yield return new LambdaTool("toggle_bluetooth", JarvisCategories.Network, (a, h, ct) =>
            {
                bool on = a.GetBool("on", true);
                try { Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true }); } catch (Exception) { }
                return Task.FromResult(ToolOutcome.NotSupported(
                    $"블루투스는 제가 직접 {(on ? "켤" : "끌")} 수 없어요 — 설정 창을 열어뒀으니 스위치만 눌러주세요"));
            });

            yield return new LambdaTool("ping", JarvisCategories.Network, (a, h, ct) => Task.Run(() =>
            {
                var target = (a.GetString("host") ?? "").Trim();
                if (target.Length == 0) target = "1.1.1.1";
                int ok = 0; long sum = 0;
                try
                {
                    using (var p = new Ping())
                    {
                        for (int i = 0; i < 4; i++)
                        {
                            if (ct.IsCancellationRequested) break;
                            try
                            {
                                var reply = p.Send(target, 2000);
                                if (reply != null && reply.Status == IPStatus.Success) { ok++; sum += reply.RoundtripTime; }
                            }
                            // 이름을 못 찾거나 주소 형식이 틀리면 네 번 반복해도 결과가 같다 — 곧바로 알려준다.
                            catch (PingException) { return ToolOutcome.Failure("host_not_found", "호스트를 찾을 수 없어요: " + target); }
                            catch (Exception) { }   // 한 번 실패해도 나머지는 계속 — 응답률이 곧 결과다
                        }
                    }
                }
                catch (Exception e) { return ToolOutcome.Failure("ping_failed", e.Message); }
                if (ok == 0) return ToolOutcome.Failure("unreachable", $"{target}: 4번 보냈지만 응답이 없어요");
                return ToolOutcome.Success($"{target}: {ok}/4 replies, avg {sum / ok} ms");
            }, ct));

            yield return new LambdaTool("speed_test_open", JarvisCategories.Network, (a, h, ct) =>
            {
                try { Process.Start(new ProcessStartInfo("https://fast.com/") { UseShellExecute = true }); }
                catch (Exception e) { return Task.FromResult(ToolOutcome.Failure("open_failed", e.Message)); }
                return Task.FromResult(ToolOutcome.Success("속도 측정 페이지(fast.com)를 열었어요"));
            });
        }
    }
}
