using System;
using System.Diagnostics;
using System.IO;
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

            string stageDir = Directory.GetParent(Application.dataPath)?.FullName;   // 이 exe의 폴더 = stage
            if (!UpdateFlowModel.TryParseApplyArgs(args, out var appDir, out var pid))
            {
                // 플래그는 있는데 인자가 깨짐(리뷰: 드라이브 루트 설치의 끝 백슬래시 등) — 절대 일반 부팅으로 흘러가면 안 된다.
                // 그대로 두면 stage의 새 exe가 창 없는 유령 프로세스로 남고 구 앱은 이미 종료돼 있다.
                try { File.AppendAllText(Path.Combine(stageDir ?? ".", "apply-args-error.log"), string.Join(" | ", args) + "\n"); } catch { /* ignored */ }
                Environment.Exit(1);
                return;
            }
            string logPath = UpdatePlan.ApplyLogPath(appDir);
            int code = 1;
            try
            {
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
                try { File.AppendAllText(logPath, "bootstrap exception: " + e + "\n"); } catch { /* ignored */ }
            }
            // 씬·설정 로드 전에 끝낸다 — Application.Quit은 프레임 끝이라 그 사이 씬 Awake가 _update/ 안에 뭔가 쓸 수 있다.
            Environment.Exit(code);
#endif
        }

        static bool WaitForProcessExit(int pid, TimeSpan timeout)
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                return p.WaitForExit((int)timeout.TotalMilliseconds);
            }
            catch (ArgumentException) { return true; }   // 이미 없는 프로세스
            catch (Exception) { return false; }
        }
    }
}
