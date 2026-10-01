// ──────────────────────────────────────────────────────────────────────────────
// Layout/MainWindowPick.cs
// 메인 창 핸들 고르기의 순수 판정 — 자기 창: 정적 캐시(살아 있고 자기 pid) → 활성 창(자기 pid의 UnityWndClass) → 열거한 최상위 창 중 자기 pid의
// UnityWndClass. 다른 인스턴스 창: 같은 앱 이름·다른 pid의 UnityWndClass. Win32 호출은 Windows/Display/MainWindowLocator가 한다.
// EN: Pure selection rules for the main window handle (cached → active → enumerated own UnityWndClass window) and for
//     another running instance's window; the Win32 calls live in Windows/Display/MainWindowLocator.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Layout
{
    /// <summary>EnumWindows로 모은 최상위 창 하나.</summary>
    public struct WindowCandidate
    {
        /// <summary>창 핸들(HWND 값).</summary>
        public long Handle;
        /// <summary>창을 만든 프로세스 id.</summary>
        public int Pid;
        /// <summary>창 클래스 이름(GetClassName).</summary>
        public string ClassName;
        /// <summary>보이는 창인가(IsWindowVisible).</summary>
        public bool Visible;
        /// <summary>소유자가 있는 창인가(대화상자 등 — GW_OWNER).</summary>
        public bool Owned;
        /// <summary>프로세스 이름(확장자 없이) — 다른 인스턴스 판정에만 쓴다(자기 창 고르기에서는 비워 둬도 된다).</summary>
        public string ProcessName;
    }

    /// <summary>
    /// 메인 창 핸들 고르기(스펙 2026-09-29 D20). 전에는 GetActiveWindow 한 번으로만 얻어, 다른 앱이 전경이면(자동 실행으로 떴을 때·
    /// 인트로 중 다른 창을 눌렀을 때) NULL이 되어 투명 창·클릭 투과·트레이가 통째로 빠졌다.
    /// </summary>
    public static class MainWindowPick
    {
        /// <summary>Unity 스탠드얼론 플레이어의 메인 창 클래스 이름.</summary>
        public const string UnityWindowClass = "UnityWndClass";

        /// <summary>
        /// 자기 메인 창. ① 정적 캐시가 살아 있고(IsWindow) 자기 pid면 그대로 ② 활성 창이 자기 pid의 UnityWndClass면 그것(자기 프로세스라도
        /// 대화상자·IME 창이 활성일 수 있다) ③ 열거한 창 중 자기 pid의 UnityWndClass(보이고 소유자 없는 창 우선, 없으면 숨은 창도). 못 찾으면 0.
        /// </summary>
        public static long ChooseOwn(long cached, bool cachedAlive, int cachedPid, long active, int activePid, string activeClass,
                                     IReadOnlyList<WindowCandidate> enumerated, int ownPid)
        {
            if (cached != 0 && cachedAlive && cachedPid == ownPid) return cached;
            if (active != 0 && activePid == ownPid && activeClass == UnityWindowClass) return active;
            return Best(enumerated, c => c.Pid == ownPid);
        }

        /// <summary>
        /// 이미 떠 있는 다른 인스턴스의 메인 창(D23) — 같은 앱 이름(대소문자 무시)·다른 pid의 UnityWndClass 창.
        /// 숨긴 창(자비스 'mascot hide')도 후보다(보이는 창 우선). 못 찾으면 0.
        /// </summary>
        public static long ChooseOtherInstance(IReadOnlyList<WindowCandidate> enumerated, int ownPid, string appProcessName)
            => Best(enumerated, c => c.Pid != ownPid && string.Equals(c.ProcessName, appProcessName, StringComparison.OrdinalIgnoreCase));

        /// <summary>조건에 맞는 UnityWndClass 창 중 가장 나은 것 — 보이고 소유자 없는 창 > 소유자 없는 숨은 창 > 나머지. 없으면 0.</summary>
        static long Best(IReadOnlyList<WindowCandidate> list, Func<WindowCandidate, bool> match)
        {
            if (list == null) return 0;
            long best = 0; int bestRank = -1;
            foreach (var c in list)
            {
                if (c.Handle == 0 || c.ClassName != UnityWindowClass || !match(c)) continue;
                int rank = (c.Owned ? 0 : 2) + (c.Visible ? 1 : 0);
                if (rank > bestRank) { best = c.Handle; bestRank = rank; }
            }
            return best;
        }
    }
}
