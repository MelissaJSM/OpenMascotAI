// ──────────────────────────────────────────────────────────────────────────────
// Windows/Display/MainWindowLocator.cs
// 메인 창 핸들 찾기(Win32 어댑터) — 정적 캐시(살아 있고 자기 pid) → GetActiveWindow(자기 pid의 UnityWndClass) → EnumWindows로 자기 pid의 최상위
// UnityWndClass 창. 고르는 규칙은 Layout.MainWindowPick(순수·테스트), 창 열거·조회 선언은 Native/Win32를 다시 쓴다. TransparentApp(투명 창
// 초기화)·TrayIconService(트레이 설치)가 같은 함수와 같은 재시도 프레임 수(RetryFrames)를 쓰고, Process/SingleInstanceGuard가 이미 떠 있는
// 다른 인스턴스의 창을 찾을 때도 쓴다.
// EN: Win32 adapter that finds the main window handle — cached handle, then GetActiveWindow, then EnumWindows for this
//     process's top-level UnityWndClass window (selection rules in Layout.MainWindowPick, enumeration via Native/Win32).
//     Shared by TransparentApp, TrayIconService and SingleInstanceGuard (which looks up another running instance's window).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using OpenMascotAI.Layout;
using OpenMascotAI.Native;

namespace OpenMascotAI.Windows.Display
{
    /// <summary>
    /// 메인 창 핸들 찾기(스펙 2026-09-29 D20). GetActiveWindow는 다른 앱이 전경이면 NULL이라(자동 실행으로 떴을 때·인트로 중 다른 창을
    /// 눌렀을 때) 그 하나만 믿으면 투명 창·클릭 투과·트레이가 빠진다. 열거는 창 수만큼 Win32를 부르므로 캐시가 살아 있으면 건너뛴다.
    /// IL2CPP 제약: EnumWindows 콜백은 정적 메서드 + [AOT.MonoPInvokeCallback], 상태는 lParam의 GCHandle(Native/Win32와 같은 방식).
    /// </summary>
    public static class MainWindowLocator
    {
        /// <summary>핸들을 못 찾았을 때 다시 찾아보는 최대 프레임 수 — TransparentApp(초기화)·TrayIconService(설치) 공용.</summary>
        public const int RetryFrames = 120;

        #region Win32 (Native/Win32에 없는 것만)

        /// <summary>호출 스레드에 붙은 활성 창 — 다른 앱이 전경이면 NULL.</summary>
        [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
        /// <summary>창 클래스 이름(UnityWndClass 판정).</summary>
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr hWnd, StringBuilder name, int maxCount);

        #endregion

        /// <summary>EnumWindows 콜백이 lParam(GCHandle)으로 받는 상태.</summary>
        sealed class EnumState
        {
            public List<WindowCandidate> Result;
            public StringBuilder ClassBuffer;
            public bool WithProcessNames;
            public Dictionary<int, string> NameCache;
        }

        // 델리게이트를 정적 필드로 고정 — 호출마다 새 델리게이트를 만들면 네이티브 호출 중 GC될 수 있다.
        static readonly Win32.EnumWindowsProc s_enumCallback = EnumCallback;

        /// <summary>마지막으로 찾은 메인 창(정적 캐시) — 씬이 바뀌어도(인트로 → 메인) 살아 있다. 에디터에서는 쓰지 않는다.</summary>
        public static IntPtr Cached { get; private set; }

        /// <summary>
        /// 자기 메인 창. 캐시(살아 있고 자기 pid) → 활성 창(자기 pid의 UnityWndClass) → 열거(자기 pid의 UnityWndClass) 순. 찾으면 캐시를 갱신하고,
        /// 못 찾으면 Zero. 예외는 밖으로 내지 않는다(실패 = Zero).
        /// </summary>
        public static IntPtr Find()
        {
            try
            {
                int own = Win32Process.CurrentPid;
                var cached = Cached;
                bool alive = cached != IntPtr.Zero && Win32.IsWindow(cached);
                int cachedPid = alive ? PidOf(cached) : 0;
                if (alive && cachedPid == own) return cached;   // 흔한 경로 — 열거 없이 끝낸다

                var active = GetActiveWindow();
                int activePid = active != IntPtr.Zero ? PidOf(active) : 0;
                string activeClass = active != IntPtr.Zero ? ClassOf(active, new StringBuilder(64)) : null;
                bool activeIsOurs = active != IntPtr.Zero && activePid == own && activeClass == MainWindowPick.UnityWindowClass;
                var list = activeIsOurs ? null : Enumerate(false);
                long pick = MainWindowPick.ChooseOwn((long)cached, alive, cachedPid, (long)active, activePid, activeClass, list, own);
                var h = new IntPtr(pick);
                if (h != IntPtr.Zero) Cached = h;
                return h;
            }
            catch (Exception) { return IntPtr.Zero; }
        }

        /// <summary>
        /// 이미 떠 있는 다른 인스턴스의 메인 창(D23) — 같은 실행 파일 이름(appProcessName, 확장자 없이)·다른 pid의 UnityWndClass 창.
        /// 못 찾으면 Zero.
        /// </summary>
        public static IntPtr FindOtherInstance(string appProcessName)
        {
            try
            {
                var list = Enumerate(true);
                return new IntPtr(MainWindowPick.ChooseOtherInstance(list, Win32Process.CurrentPid, appProcessName));
            }
            catch (Exception) { return IntPtr.Zero; }
        }

        /// <summary>창을 만든 프로세스 id(실패 0).</summary>
        static int PidOf(IntPtr h)
        {
            Win32.GetWindowThreadProcessId(h, out int pid);
            return pid;
        }

        /// <summary>창 클래스 이름(실패 "") — buffer를 다시 쓴다.</summary>
        static string ClassOf(IntPtr h, StringBuilder buffer)
        {
            buffer.Length = 0;
            int n = GetClassNameW(h, buffer, buffer.Capacity);
            return n > 0 ? buffer.ToString(0, n) : "";
        }

        /// <summary>최상위 창을 전부 모은다. withProcessNames면 pid별 실행 파일 이름도 채운다(UnityWndClass 창만 조회 — 비싸다).</summary>
        static List<WindowCandidate> Enumerate(bool withProcessNames)
        {
            var state = new EnumState
            {
                Result = new List<WindowCandidate>(),
                ClassBuffer = new StringBuilder(64),
                WithProcessNames = withProcessNames,
                NameCache = withProcessNames ? new Dictionary<int, string>() : null,
            };
            var gch = GCHandle.Alloc(state);
            try { Win32.EnumWindows(s_enumCallback, GCHandle.ToIntPtr(gch)); }
            finally { gch.Free(); }
            return state.Result;
        }

        /// <summary>EnumWindows 콜백 — 창 하나를 후보로 담는다. 네이티브로 예외가 새면 크래시이므로 여기서 막는다.</summary>
        [AOT.MonoPInvokeCallback(typeof(Win32.EnumWindowsProc))]
        static bool EnumCallback(IntPtr h, IntPtr lParam)
        {
            try
            {
                var state = GCHandle.FromIntPtr(lParam).Target as EnumState;
                if (state == null) return true;
                string cls = ClassOf(h, state.ClassBuffer);
                int pid = PidOf(h);
                string proc = null;
                if (state.WithProcessNames && cls == MainWindowPick.UnityWindowClass && pid > 0)
                {
                    if (!state.NameCache.TryGetValue(pid, out proc))
                    {
                        proc = Win32Process.NameOf(pid);
                        state.NameCache[pid] = proc;
                    }
                }
                state.Result.Add(new WindowCandidate
                {
                    Handle = (long)h,
                    Pid = pid,
                    ClassName = cls,
                    Visible = Win32.IsWindowVisible(h),
                    Owned = Win32.GetWindow(h, Win32.GW_OWNER) != IntPtr.Zero,
                    ProcessName = proc,
                });
            }
            catch (Exception) { /* 개별 창 조회 실패는 건너뛴다 */ }
            return true;
        }
    }
}
