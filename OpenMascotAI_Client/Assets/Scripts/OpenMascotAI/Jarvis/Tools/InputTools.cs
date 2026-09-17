// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/InputTools.cs
// 자비스 input 카테고리 도구(type_text·send_hotkey·press_key). JarvisToolSet.CreateAll이 등록.
// 셋 다 위험 그룹 input이라 항상 확인창을 거친다. 스레드풀에서 돌며 키 입력은 Win32 keybd_event/SendInput(Native.Win32)로 보낸다.
// EN: Keyboard-injection tools (type text, hotkey chord, single key). All three are in the "input" risk group
//     (always confirmed); dangerous chords (Alt+F4, Win+L …) are refused outright via HotkeyParser.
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
    /// 입력 도구(type_text·send_hotkey·press_key) — 셋 다 위험 그룹 input(항상 확인).
    /// send_hotkey는 HotkeyParser.IsDangerous에 걸리면 파싱 성공 여부와 무관하게 거부한다
    /// (닫기/잠금/실행창 단축키는 확인 한 번보다 아예 안 보내는 편이 안전).
    /// </summary>
    public static class InputTools
    {
        /// <summary>입력 도구 3종을 만든다. window 인자가 있으면 먼저 그 창을 포커스한 뒤 입력한다(FocusIfNamed).</summary>
        public static IEnumerable<IJarvisTool> Create()
        {
            yield return new LambdaTool("type_text", JarvisCategories.Input, (a, h, ct) => Task.Run(() =>
            {
                var text = a.GetString("text");
                if (string.IsNullOrEmpty(text)) return ToolOutcome.Failure("missing text");
                FocusIfNamed(a.GetString("window"));
                Win32.TypeUnicode(text);
                return ToolOutcome.Success("typed " + text.Length + " chars");
            }, ct), risk: _ => JarvisRiskGroups.Input);

            yield return new LambdaTool("send_hotkey", JarvisCategories.Input, (a, h, ct) => Task.Run(() =>
            {
                var keys = a.GetString("keys");
                if (HotkeyParser.IsDangerous(keys))
                    return ToolOutcome.Failure("refused", "위험한 단축키는 보내지 않아요: " + keys);
                var vks = HotkeyParser.Parse(keys);
                if (vks == null) return ToolOutcome.Failure("unknown_hotkey", keys);
                FocusIfNamed(a.GetString("window"));
                // 조합키는 적힌 순서대로 누르고(ctrl → shift → s) 역순으로 뗀다 — 수식키를 먼저 떼면 앱이 조합으로 안 본다.
                foreach (var vk in vks) Win32.keybd_event(vk, 0, 0, IntPtr.Zero);
                for (int i = vks.Length - 1; i >= 0; i--) Win32.keybd_event(vks[i], 0, Win32.KEYEVENTF_KEYUP, IntPtr.Zero);
                return ToolOutcome.Success("sent " + keys);
            }, ct), risk: _ => JarvisRiskGroups.Input);

            yield return new LambdaTool("press_key", JarvisCategories.Input, (a, h, ct) => Task.Run(() =>
            {
                var key = a.GetString("key");
                var vks = HotkeyParser.Parse(key);
                if (vks == null || vks.Length != 1) return ToolOutcome.Failure("unknown_key", key);
                Win32.Tap(vks[0]);
                return ToolOutcome.Success("pressed " + key);
            }, ct), risk: _ => JarvisRiskGroups.Input);
        }

        /// <summary>window 인자가 있으면 그 창을 찾아 포커스하고 살짝 대기한다(포커스 전환이 입력보다 먼저 끝나도록).</summary>
        static void FocusIfNamed(string window)
        {
            if (string.IsNullOrWhiteSpace(window)) return;
            var w = WindowQuery.Match(WindowQuery.Live(), window);
            if (w == null) return;
            Win32.Focus(w.Handle);
            Thread.Sleep(150);
        }
    }
}
