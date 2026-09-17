// ──────────────────────────────────────────────────────────────────────────────
// Windows/Process/AppRelauncher.cs
// 새 프로세스 기동 헬퍼 — 트레이 "재시작"(UiRuntimeBootstrap.Tray)과 업데이트 적용기(UpdateApplier.Relaunch)가 쓴다.
// UseShellExecute=false의 Process.Start를 먼저, 막히면 shell32 ShellExecute 직접 호출로 폴백한다.
// EN: Launches a new instance of the app for restart and update-apply flows. Tries Process.Start without the
//     shell first (the shell path fails silently in the Unity runtime), then falls back to raw ShellExecute.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace OpenMascotAI.Windows.Process
{
    /// <summary>
    /// 재시작용 새 프로세스 기동.
    ///
    /// 왜 이렇게까지 하는가: 원래는 Process.Start(경로) 한 줄이었는데 실제 빌드에서
    /// 조용히 실패했다. Process.Start(string)은 UseShellExecute가 기본 true라 셸을 거치는데
    /// 유니티 런타임에는 그 경로가 없다. 게다가 네이티브 오류 코드가 0으로 잡혀 예외
    /// 메시지가 "Success"로 찍혔다 — 실측 로그가 "재시작 실패 … : Success"였다.
    ///
    /// 그래서 셸을 거치지 않는 경로를 먼저 쓰고, 그것마저 막히면 OS의 ShellExecute를
    /// 직접 부른다. 어느 쪽으로 떴는지 로그에 남겨 다음에 또 헤매지 않게 한다.
    /// </summary>
    public static class AppRelauncher
    {
        /// <summary>새 인스턴스를 띄웠으면 true. 실패하면 현 프로세스를 종료해선 안 된다.</summary>
        public static bool Relaunch(string exePath) => Relaunch(exePath, null);

        /// <summary>인자와 함께 기동 — 업데이트 적용 모드(`--apply-update …`)가 쓴다.
        /// 따옴표·이스케이프는 호출부 책임(예: UpdateFlowModel.BuildApplyArguments).</summary>
        public static bool Relaunch(string exePath, string arguments)
        {
            if (string.IsNullOrWhiteSpace(exePath))
            {
                Debug.LogError("[Relaunch] 실행 파일 경로가 비어 있다");
                return false;
            }
            if (!File.Exists(exePath))
            {
                Debug.LogError("[Relaunch] 실행 파일을 찾을 수 없다: " + exePath);
                return false;
            }
            return TryManaged(exePath, arguments) || TryShellExecute(exePath, arguments);
        }

        /// <summary>셸을 거치지 않는 기동(CreateProcess) — 정상 경로.</summary>
        static bool TryManaged(string exePath, string arguments)
        {
            try
            {
                var psi = new ProcessStartInfo(exePath)
                {
                    UseShellExecute = false,
                    Arguments = arguments ?? string.Empty,
                    // 작업 디렉터리를 물려받으면 상대 경로로 찾는 자원이 어긋난다.
                    WorkingDirectory = Path.GetDirectoryName(exePath) ?? string.Empty,
                };
                var child = System.Diagnostics.Process.Start(psi);
                if (child == null)
                {
                    Debug.LogWarning("[Relaunch] 프로세스 핸들을 받지 못했다 — 다른 경로로 재시도");
                    return false;
                }
                Debug.Log($"[Relaunch] 새 프로세스 {child.Id} 기동");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Relaunch] 기본 경로 실패({Describe(e)}) — ShellExecute로 재시도");
                return false;
            }
        }

        /// <summary>OS의 ShellExecute 직접 호출 — 위 경로가 막혔을 때의 대비책.</summary>
        static bool TryShellExecute(string exePath, string arguments)
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            try
            {
                var dir = Path.GetDirectoryName(exePath) ?? string.Empty;
                var result = ShellExecute(IntPtr.Zero, "open", exePath, arguments, dir, ShowNormal);
                // ShellExecute는 성공 시 32보다 큰 값을 준다 — 32 이하는 전부 오류 코드다.
                if ((long)result > 32)
                {
                    Debug.Log("[Relaunch] ShellExecute로 기동 성공");
                    return true;
                }
                Debug.LogError($"[Relaunch] ShellExecute 실패 (코드 {(long)result}): {exePath}");
                return false;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Relaunch] ShellExecute 예외 — {Describe(e)}\n{exePath}");
                return false;
            }
#else
            Debug.LogError("[Relaunch] 대비 경로 없음(윈도우 빌드 전용): " + exePath);
            return false;
#endif
        }

        /// <summary>예외 메시지만으로는 원인을 알 수 없던 전례가 있어 종류·네이티브 코드까지 남긴다.</summary>
        static string Describe(Exception e) =>
            e is Win32Exception w
                ? $"{e.GetType().Name} Win32 {w.NativeErrorCode}: {e.Message}"
                : $"{e.GetType().Name}: {e.Message}";

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        const int ShowNormal = 1; // SW_SHOWNORMAL

        /// <summary>셸 실행("open") — BCL의 UseShellExecute 경로가 Unity 런타임에서 조용히 실패해 OS 함수를 직접 부른다. 반환값 32 이하 = 오류 코드.</summary>
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr ShellExecute(IntPtr hwnd, string operation, string file,
            string parameters, string directory, int showCmd);
#endif
    }
}
