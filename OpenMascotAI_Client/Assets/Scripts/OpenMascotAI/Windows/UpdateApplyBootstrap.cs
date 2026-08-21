using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using OpenMascotAI.Intro;
using UnityEngine;

namespace OpenMascotAI.Windows
{
    /// <summary>적용 모드 진입점 — `-batchmode -nographics --apply-update &lt;appDir&gt; &lt;pid&gt;` 로 기동된 새 빌드
    /// (= &lt;appDir&gt;/_update/stage/ 안의 exe)가 씬이 돌기 전에 파일 교체를 끝내고 프로세스를 끝낸다.
    /// 정상 기동에선 인자가 없어 아무 일도 하지 않는다. 로그는 &lt;appDir&gt;/_update/apply.log
    /// (배치모드라 Unity 로그가 보이지 않는다; 정상 부팅의 CleanupLeftovers가 update-last.log로 보존).</summary>
    public static class UpdateApplyBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
#if !UNITY_EDITOR
            var args = Environment.GetCommandLineArgs();
            if (!UpdateFlowModel.HasApplyFlag(args)) return;   // 정상 부팅

            // 여기서부터는 절대 씬 로드로 흘러가면 안 된다 — RuntimeInitializeOnLoad는 예외를 삼키고 씬 진행을 계속하므로,
            // 예외가 밖으로 새면 창 없는 유령 batchmode 프로세스가 남는다. 그래서 전 구간을 try로 감싸고 finally에서만 Exit한다.
            int code = 1;   // 기본값: 실패로 종료 — 성공 경로만 applier.Run의 반환값으로 덮어쓴다
            string stageDir = null;
            try
            {
                stageDir = Directory.GetParent(Application.dataPath)?.FullName;   // 이 exe의 폴더 = stage
                if (stageDir == null)
                {
                    try { File.AppendAllText(Path.Combine(".", "bootstrap-fatal.log"), $"[{DateTime.Now:HH:mm:ss}] stageDir null — Application.dataPath 상위 폴더를 못 찾음\n"); } catch { /* ignored */ }
                }

                if (!UpdateFlowModel.TryParseApplyArgs(args, out var appDir, out var pid))
                {
                    // 플래그는 있는데 인자가 깨짐(리뷰: 드라이브 루트 설치의 끝 백슬래시 등) — 절대 일반 부팅으로 흘러가면 안 된다.
                    // 그대로 두면 stage의 새 exe가 창 없는 유령 프로세스로 남고 구 앱은 이미 종료돼 있다.
                    try { File.AppendAllText(Path.Combine(stageDir ?? ".", "apply-args-error.log"), string.Join(" | ", args) + "\n"); } catch { /* ignored */ }
                    code = 1;
                    return;
                }

                string logPath = UpdatePlan.ApplyLogPath(appDir);
                Directory.CreateDirectory(Path.GetDirectoryName(logPath));
                var applier = new UpdateApplier
                {
                    Log = line => { try { File.AppendAllText(logPath, $"[{DateTime.Now:HH:mm:ss}] {line}\n"); } catch { /* ignored */ } },
                    WaitForExit = WaitForProcessExit,
                    Relaunch = exe => AppRelauncher.Relaunch(exe),
                };
                code = applier.Run(stageDir, appDir, pid);
            }
            catch (Exception e)
            {
                try { File.AppendAllText(Path.Combine(stageDir ?? ".", "bootstrap-fatal.log"), $"[{DateTime.Now:HH:mm:ss}] bootstrap exception: {e}\n"); } catch { /* ignored */ }
            }
            finally
            {
                // 씬·설정 로드 전에 끝낸다 — Application.Quit은 프레임 끝이라 그 사이 씬 Awake가 _update/ 안에 뭔가 쓸 수 있다.
                // Environment.Exit는 IL2CPP 플레이어에서 프로세스를 끝내지 못한다(E2E 실측 2026-08-21: apply ok 뒤에도 stage exe가
                // 살아남아 유령 batchmode 프로세스가 됐다). 로그는 AppendAllText로 이미 flush됐으니 자기 프로세스를 바로 Kill한다.
                // 종료코드는 Kill 전에 로그로만 남는다(읽는 쪽도 없다 — 구 앱은 이미 종료).
                try { File.AppendAllText(Path.Combine(stageDir ?? ".", "apply-exit.log"), $"[{DateTime.Now:HH:mm:ss}] exit code {code}\n"); } catch { /* ignored */ }
                try { Process.GetCurrentProcess().Kill(); } catch { /* ignored */ }
                Environment.Exit(code);   // Kill이 막힌 경우의 폴백
            }
#endif
        }

        /// <summary>구 프로세스 종료 대기 — 핸들 WaitForExit 대신 존재 폴링(SYNCHRONIZE 권한 불필요, 관리자 구 앱도 OK).
        /// 같은 pid가 다른 프로세스에 재사용된 경우(이름이 우리 exe가 아님)도 '종료'로 본다.</summary>
        static bool WaitForProcessExit(int pid, TimeSpan timeout)
        {
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed < timeout)
            {
                try
                {
                    using var p = Process.GetProcessById(pid);
                    if (p.HasExited) return true;
                    string name;
                    try { name = p.ProcessName; } catch { name = null; }
                    if (name != null && !name.StartsWith("OpenMascotAI", StringComparison.OrdinalIgnoreCase)) return true;   // pid 재사용
                }
                catch (ArgumentException) { return true; }   // 이미 없는 프로세스
                catch (InvalidOperationException) { return true; }
                Thread.Sleep(200);
            }
            return false;
        }
    }
}
