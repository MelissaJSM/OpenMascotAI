// ──────────────────────────────────────────────────────────────────────────────
// Windows/Process/SingleInstanceGuard.cs
// 다중 인스턴스 방지(D23) — 씬 로드 전(RuntimeInitializeOnLoad BeforeSceneLoad)에 이름 있는 뮤텍스(Local\OpenMascotAI.Client)를 잡는다.
// 이미 있으면 기존 창을 앞으로 가져오고 이 프로세스를 즉시 끝낸다. 트레이 재시작·업데이트 적용이 띄운 새 프로세스(--wait-pid <옛 pid>)는
// 옛 프로세스 종료를 최대 10초 기다린 뒤 잡고, 그래도 옛 것이 종료 중이면 넘겨받아 계속 뜬다. 적용 모드(--apply-update)와 에디터에서는
// 아무 일도 하지 않는다. 규칙은 Intro.SingleInstanceModel(Decide).
// EN: Single-instance guard: before any scene loads, takes a named mutex; if another instance already holds it, brings that
//     instance's window forward and exits immediately. Processes started by the tray restart / update applier wait (up to 10 s)
//     for the old pid first. Skipped in apply mode and in the editor. Rules live in Intro.SingleInstanceModel.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Runtime.InteropServices;
using OpenMascotAI.Intro;
using OpenMascotAI.Native;
using UnityEngine;

using OpenMascotAI.Windows.Display;
namespace OpenMascotAI.Windows.Process
{
    /// <summary>
    /// 단일 인스턴스 가드. 두 인스턴스가 같은 client_id로 서로의 서버 연결을 끊고(서버는 같은 id의 옛 소켓을 닫는다) 설정·자비스 파일 쓰기가
    /// 경쟁하던 문제(자동 실행 + 바로가기 실행)를 막는다. ProjectSettings의 forceSingleInstance는 재시작 흐름과 충돌해 쓰지 않는다.
    /// 프로세스 종료는 Win32 ExitProcess(Win32Process.ExitNow) — 씬 Awake가 돌기 전에 끝내야 두 번째 인스턴스가 서버에 붙지 않는다.
    /// BCL Process 대신 P/Invoke만 쓴다(IL2CPP 실빌드에서 BCL이 조용히 실패한 전례).
    /// </summary>
    public static class SingleInstanceGuard
    {
        /// <summary>이름 있는 뮤텍스 생성/열기 — 이미 있으면 GetLastError가 ERROR_ALREADY_EXISTS.</summary>
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr CreateMutexW(IntPtr attributes, [MarshalAs(UnmanagedType.Bool)] bool initialOwner, string name);
        /// <summary>핸들 닫기(이미 있던 뮤텍스를 연 경우).</summary>
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool CloseHandle(IntPtr handle);
        /// <summary>창 표시 — 자비스 'mascot hide'로 숨긴 기존 창도 되살린다.</summary>
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool ShowWindow(IntPtr hWnd, int cmd);
        /// <summary>기존 창을 전경으로 — 방금 사용자가 띄운 프로세스라 전경 전환 권한이 있다.</summary>
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool SetForegroundWindow(IntPtr hWnd);

        const int ErrorAlreadyExists = 183;   // ERROR_ALREADY_EXISTS
        const int SwShow = 5;                 // SW_SHOW

#if !UNITY_EDITOR
        // 프로세스가 끝날 때까지 쥐고 있는 뮤텍스 핸들 — 닫지 않는다(OS가 종료 때 회수, 그때 다음 인스턴스가 잡을 수 있다).
        static IntPtr s_mutex;
#endif

        /// <summary>
        /// 씬 로드 전 진입점 — 가드 대상이 아니면(적용 모드) 바로 반환. --wait-pid가 있으면 옛 프로세스 종료를 기다린 뒤 뮤텍스를 만든다.
        /// 판정은 SingleInstanceModel.Decide: 처음이면 쥐고 뜬다 / 이미 있으면 기존 인스턴스 창을 앞으로 가져오고 ExitProcess /
        /// 옛 프로세스가 기다림을 넘겨서도 종료 중이면 경고를 남기고 핸들을 쥔 채 넘겨받아 계속 뜬다(스스로 끝내면 아무것도 안 남는다).
        /// 뮤텍스를 못 만들거나 예외가 나면 경고만 남기고 평소대로 기동한다(막지 않는다).
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
#if !UNITY_EDITOR
            try
            {
                var args = Environment.GetCommandLineArgs();
                if (!SingleInstanceModel.ShouldGuard(args)) return;   // 업데이트 적용 모드 — 구 앱이 뮤텍스를 쥔 채 뜬다
                string ownName = Win32Process.NameOf(Win32Process.CurrentPid);
                if (string.IsNullOrEmpty(ownName)) ownName = System.IO.Path.GetFileNameWithoutExtension(UpdatePlan.ExeName);

                bool waited = SingleInstanceModel.TryParseWaitPid(args, out int oldPid) && oldPid != Win32Process.CurrentPid;
                bool oldExited = waited && Win32Process.WaitForExit(oldPid, SingleInstanceModel.HandoffWait, ownName);
                if (waited && !oldExited)
                    Debug.LogWarning($"[SingleInstance] 옛 프로세스 {oldPid}가 {SingleInstanceModel.HandoffWait.TotalSeconds:0}초 안에 끝나지 않음 — 넘겨받아 그대로 진행한다");

                var h = CreateMutexW(IntPtr.Zero, false, SingleInstanceModel.MutexName);
                int err = Marshal.GetLastWin32Error();
                if (h == IntPtr.Zero)
                {
                    Debug.LogWarning($"[SingleInstance] 뮤텍스를 만들지 못함(Win32 {err}) — 중복 실행 방지 없이 계속");
                    return;
                }

                switch (SingleInstanceModel.Decide(err == ErrorAlreadyExists, waited, oldExited))
                {
                    case InstanceDecision.Run:
                        s_mutex = h;
                        return;
                    case InstanceDecision.TakeOverFromSlowExit:
                        // 옛 프로세스가 아직 쥐고 있는 뮤텍스를 열어 둔 채 계속 뜬다 — 옛 것이 끝나도 이 핸들이 이름을 살려 두므로
                        // 이후 실행은 여전히 이 인스턴스를 "이미 떠 있음"으로 본다.
                        s_mutex = h;
                        return;
                }

                // 이미 다른 인스턴스가 떠 있다 — 그 창을 앞으로 가져오고 이 프로세스는 씬이 돌기 전에 끝낸다.
                CloseHandle(h);
                FocusExistingInstance(ownName);
                Debug.Log("[SingleInstance] 이미 실행 중 — 기존 창을 앞으로 가져오고 이 프로세스를 끝낸다");
                Win32Process.ExitNow(0);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SingleInstance] 확인 실패 — 평소대로 기동: " + e.Message);
            }
#endif
        }

        /// <summary>기존 인스턴스의 메인 창(같은 실행 파일 이름·다른 pid의 UnityWndClass)을 보이게 하고 전경으로. 못 찾으면 아무것도 안 한다.</summary>
        static void FocusExistingInstance(string ownName)
        {
            var w = MainWindowLocator.FindOtherInstance(ownName);
            if (w == IntPtr.Zero)
            {
                Debug.LogWarning("[SingleInstance] 기존 인스턴스의 창을 찾지 못함");
                return;
            }
            ShowWindow(w, SwShow);
            SetForegroundWindow(w);
        }
    }
}
