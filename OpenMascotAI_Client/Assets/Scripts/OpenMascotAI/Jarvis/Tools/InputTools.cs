using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Jarvis.Tools.Native;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 입력 도구(type_text·send_hotkey·press_key) — 셋 다 위험 그룹 input(항상 확인).
    /// send_hotkey는 HotkeyParser.IsDangerous에 걸리면 파싱 성공 여부와 무관하게 거부한다
    /// (닫기/잠금/실행창 단축키는 확인 한 번보다 아예 안 보내는 편이 안전).
    /// </summary>
    public static class InputTools
    {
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
