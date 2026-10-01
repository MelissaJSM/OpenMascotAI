// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/InputTools.cs
// 자비스 input 카테고리 도구(type_text·send_hotkey·press_key). JarvisToolSet.CreateAll이 등록.
// 셋 다 위험 그룹 input이라 항상 확인창을 거친다. 스레드풀에서 돌며 키 입력은 Win32 keybd_event/SendInput(Native.Win32)로 보낸다.
// 창 조회·포커스·키 입력은 InputPort 창구를 거친다(테스트는 가짜 창구로 실제 키보드를 건드리지 않는다).
// EN: Keyboard-injection tools (type text, hotkey chord, single key). All three are in the "input" risk group
//     (always confirmed); dangerous chords (Alt+F4, Win+L …) are refused outright via HotkeyParser.
//     Window lookup/focus and key injection go through InputPort so tests can swap in fakes.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

using OpenMascotAI.Native;
namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 입력 도구가 쓰는 창·키 입력 창구 — 기본값은 실제 Win32 호출이고, 테스트는 항목을 가짜로 갈아 끼운다(D29).
    /// 모든 항목은 null이 아니어야 한다(기본값을 그대로 두거나 바꿔 끼운다).
    /// </summary>
    public sealed class InputPort
    {
        /// <summary>제목·프로세스 이름으로 창 하나를 찾는다(못 찾으면 null) — 기본은 WindowQuery.Match(Live()).</summary>
        public Func<string, Win32.WindowInfo> FindWindow = name => WindowQuery.Match(WindowQuery.Live(), name);
        /// <summary>창을 앞으로 가져온다(최소화 복원·Alt 우회 포함, Win32.Focus).</summary>
        public Action<IntPtr> Focus = Win32.Focus;
        /// <summary>지금 전경 창.</summary>
        public Func<IntPtr> Foreground = Win32.GetForegroundWindow;
        /// <summary>창을 만든 프로세스 pid — 전경 창이 대상 앱의 대화상자인지 가릴 때.</summary>
        public Func<IntPtr, int> PidOf = h => { Win32.GetWindowThreadProcessId(h, out int pid); return pid; };
        /// <summary>대기(ms) — 포커스 전환이 입력보다 먼저 끝나도록.</summary>
        public Action<int> Sleep = Thread.Sleep;
        /// <summary>유니코드 문자 입력 — 모두 들어갔으면 true(Win32.TypeUnicode).</summary>
        public Func<string, bool> TypeText = Win32.TypeUnicode;
        /// <summary>조합키 — 적힌 순서대로 누르고 역순으로 뗀다.</summary>
        public Action<byte[]> SendChord = PressChord;
        /// <summary>가상 키 한 번 누르기(누름+뗌).</summary>
        public Action<int> Tap = Win32.Tap;

        /// <summary>조합키 기본 구현 — ctrl → shift → s 순으로 누르고 역순으로 뗀다(수식키를 먼저 떼면 앱이 조합으로 안 본다).</summary>
        static void PressChord(byte[] vks)
        {
            foreach (var vk in vks) Win32.keybd_event(vk, 0, 0, IntPtr.Zero);
            for (int i = vks.Length - 1; i >= 0; i--) Win32.keybd_event(vks[i], 0, Win32.KEYEVENTF_KEYUP, IntPtr.Zero);
        }
    }

    /// <summary>
    /// 입력 도구(type_text·send_hotkey·press_key) — 셋 다 위험 그룹 input(항상 확인).
    /// send_hotkey는 HotkeyParser.IsDangerous에 걸리면 파싱 성공 여부와 무관하게 거부한다
    /// (닫기/잠금/실행창 단축키는 확인 한 번보다 아예 안 보내는 편이 안전).
    /// window 인자를 준 입력은 그 창을 찾아 앞으로 가져온 뒤 전경 창이 그 창(또는 같은 앱의 대화상자)인지 확인하고서야 보낸다 —
    /// 못 찾거나 못 가져오면 아무것도 보내지 않고 실패로 알린다(D29: 전에는 엉뚱한 활성 창에 입력하고 "입력했어요"라고 했다).
    /// </summary>
    public static class InputTools
    {
        /// <summary>입력 도구 3종을 만든다. port가 null이면 실제 Win32 창구(테스트는 가짜를 넘긴다).</summary>
        public static IEnumerable<IJarvisTool> Create(InputPort port = null)
        {
            var io = port ?? new InputPort();
            yield return new LambdaTool("type_text", JarvisCategories.Input, (a, h, ct) => Task.Run(() =>
            {
                var text = a.GetString("text");
                if (string.IsNullOrEmpty(text)) return ToolOutcome.Failure("missing text");
                var blocked = FocusTarget(a.GetString("window"), io);
                if (blocked != null) return blocked;
                if (!io.TypeText(text))
                    return ToolOutcome.Failure("input_blocked", "입력이 들어가지 않았어요 — 대상 창이 관리자 권한으로 실행 중이면 입력을 받지 않아요");
                return ToolOutcome.Success("typed " + text.Length + " chars");
            }, ct), risk: _ => JarvisRiskGroups.Input,
            // C17 — 60자 넘는 입력 내용은 확인 패널 첫 줄에 다 안 보이므로 상세 영역(스크롤 박스)에 전문을 싣는다.
            confirmDetail: a => { var t = a.GetString("text"); return !string.IsNullOrEmpty(t) && t.Length > 60 ? t : null; });

            yield return new LambdaTool("send_hotkey", JarvisCategories.Input, (a, h, ct) => Task.Run(() =>
            {
                var keys = a.GetString("keys");
                if (HotkeyParser.IsDangerous(keys))
                    return ToolOutcome.Failure("refused", "위험한 단축키는 보내지 않아요: " + keys);
                var vks = HotkeyParser.Parse(keys);
                if (vks == null) return ToolOutcome.Failure("unknown_hotkey", keys);
                var blocked = FocusTarget(a.GetString("window"), io);
                if (blocked != null) return blocked;
                io.SendChord(vks);
                return ToolOutcome.Success("sent " + keys);
            }, ct), risk: _ => JarvisRiskGroups.Input);

            yield return new LambdaTool("press_key", JarvisCategories.Input, (a, h, ct) => Task.Run(() =>
            {
                var key = a.GetString("key");
                var vks = HotkeyParser.Parse(key);
                if (vks == null || vks.Length != 1) return ToolOutcome.Failure("unknown_key", key);
                io.Tap(vks[0]);
                return ToolOutcome.Success("pressed " + key);
            }, ct), risk: _ => JarvisRiskGroups.Input);
        }

        /// <summary>
        /// window 인자가 있으면 그 창을 찾아 포커스하고 살짝 대기한 뒤(포커스 전환이 입력보다 먼저 끝나도록) 전경 창이 그 창인지 확인한다.
        /// 입력해도 되면 null, 못 찾았거나(window_not_found) 앞으로 가져오지 못했으면(focus_failed) 사유를 담은 실패 — 그때는 아무것도 보내지 않는다.
        /// 전경 창이 대상 앱의 다른 창(대화상자 등, 같은 pid)이면 대상으로 본다. window가 없으면 활성 창에 입력하는 것이 도구 설계라 그대로 null.
        /// </summary>
        static ToolOutcome FocusTarget(string window, InputPort io)
        {
            if (string.IsNullOrWhiteSpace(window)) return null;
            var w = io.FindWindow(window);
            if (w == null)
                return ToolOutcome.Failure("window_not_found", $"'{window}' 창을 찾지 못해 입력하지 않았어요 — list_windows로 창 제목을 확인해 주세요");
            io.Focus(w.Handle);
            io.Sleep(150);
            var fg = io.Foreground();
            bool onTarget = fg == w.Handle || (fg != IntPtr.Zero && w.Pid != 0 && io.PidOf(fg) == w.Pid);
            if (!onTarget)
                return ToolOutcome.Failure("focus_failed", $"'{w.Title}' 창을 앞으로 가져오지 못해 입력하지 않았어요 — 다른 창이 입력을 쥐고 있을 수 있어요");
            return null;
        }
    }
}
