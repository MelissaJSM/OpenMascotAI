using System;
using System.IO;
using OpenMascotAI.Intro;
using UnityEngine;

using OpenMascotAI.Native;
namespace OpenMascotAI.Windows.Process
{
    /// <summary>적용 모드 진입점 — `-batchmode -nographics --apply-update &lt;appDir&gt; &lt;pid&gt;` 로 기동된 새 빌드
    /// (= &lt;appDir&gt;/_update/stage/ 안의 exe)가 씬이 돌기 전에 파일 교체를 끝내고 프로세스를 끝낸다.
    /// 정상 기동에선 인자가 없어 아무 일도 하지 않는다. 로그는 &lt;appDir&gt;/_update/apply.log
    /// (배치모드라 Unity 로그가 보이지 않는다; 정상 부팅의 CleanupLeftovers가 update-last.log로 보존).
    ///
    /// 프로세스 조회·종료는 System.Diagnostics.Process가 아니라 Win32(<see cref="Win32Process"/>)를 쓴다 —
    /// IL2CPP에서 Process.Kill/Environment.Exit가 프로세스를 끝내지 못해 유령 batchmode 프로세스가 남았다(E2E 실측 2026-08-21).</summary>
    public static class UpdateApplyBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
#if !UNITY_EDITOR
            var args = Environment.GetCommandLineArgs();
            if (!UpdateFlowModel.HasApplyFlag(args)) return;   // 정상 부팅

            // 여기서부터는 절대 씬 로드로 흘러가면 안 된다 — RuntimeInitializeOnLoad는 예외를 삼키고 씬 진행을 계속하므로,
            // 예외가 밖으로 새면 창 없는 유령 batchmode 프로세스가 남는다. 그래서 전 구간을 try로 감싸고 finally에서만 끝낸다.
            int code = 1;   // 기본값: 실패로 종료 — 성공 경로만 applier.Run의 반환값으로 덮어쓴다
            string stageDir = null;
            string appDir = null;
            try
            {
                stageDir = Directory.GetParent(Application.dataPath)?.FullName;   // 이 exe의 폴더 = stage
                if (stageDir == null)
                    AppendQuiet(Path.Combine(".", "bootstrap-fatal.log"), "stageDir null — Application.dataPath 상위 폴더를 못 찾음");   // loc-ignore 적용기 진단 로그

                if (!UpdateFlowModel.TryParseApplyArgs(args, out appDir, out var pid))
                {
                    // 플래그는 있는데 인자가 깨짐(드라이브 루트 설치의 끝 백슬래시 등) — 절대 일반 부팅으로 흘러가면 안 된다.
                    AppendQuiet(Path.Combine(stageDir ?? ".", "apply-args-error.log"), string.Join(" | ", args));
                    code = 1;
                    return;
                }

                string logPath = UpdatePlan.ApplyLogPath(appDir);
                Directory.CreateDirectory(Path.GetDirectoryName(logPath));
                var applier = new UpdateApplier
                {
                    Log = line => AppendQuiet(logPath, line),
                    WaitForExit = (p, t) => Win32Process.WaitForExit(p, t, Path.GetFileNameWithoutExtension(UpdatePlan.ExeName)),
                    Relaunch = exe => AppRelauncher.Relaunch(exe),
                };
                code = applier.Run(stageDir, appDir, pid);
            }
            catch (Exception e)
            {
                AppendQuiet(Path.Combine(stageDir ?? ".", "bootstrap-fatal.log"), "bootstrap exception: " + e);
                // 최후 수단: 구 앱은 이미 종료됐다 — appDir을 알면 거기 exe(적용 전이면 구 버전, 적용 뒤면 새 버전)라도 띄운다.
                if (appDir != null)
                {
                    try { AppRelauncher.Relaunch(Path.Combine(appDir, UpdatePlan.ExeName)); } catch { /* ignored */ }
                }
            }
            finally
            {
                // 씬·설정 로드 전에 끝낸다 — Application.Quit은 프레임 끝이라 그 사이 씬 Awake가 _update/ 안에 뭔가 쓸 수 있다.
                // 종료코드는 읽는 쪽이 없으니(구 앱은 이미 종료) 로그로만 남긴다.
                AppendQuiet(Path.Combine(stageDir ?? ".", "apply-exit.log"), "exit code " + code);
                Win32Process.ExitNow(code);
            }
#endif
        }

        static void AppendQuiet(string path, string line)
        {
            try { File.AppendAllText(path, $"[{DateTime.Now:HH:mm:ss}] {line}" + Environment.NewLine); } catch { /* ignored */ }
        }
    }
}
