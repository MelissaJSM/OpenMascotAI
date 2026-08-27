using System.Collections.Generic;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 클립보드 도구(get_clipboard_text·set_clipboard_text·clipboard_history).
    /// 실제 접근은 호스트(GUIUtility.systemCopyBuffer)가 하므로 전부 메인스레드 도구다.
    /// </summary>
    public static class ClipboardTools
    {
        public static IEnumerable<IJarvisTool> Create()
        {
            yield return new LambdaTool("get_clipboard_text", JarvisCategories.Clipboard, (a, h, ct) =>
            {
                if (h == null) return Task.FromResult(ToolOutcome.Failure("not_ready"));
                var text = h.ClipboardGet() ?? "";
                if (text.Length == 0) return Task.FromResult(ToolOutcome.Success("(클립보드가 비어 있어요)"));
                return Task.FromResult(ToolOutcome.Success(text.Length <= ToolResultPayload.MaxOutputChars ? text : text.Substring(0, ToolResultPayload.MaxOutputChars)));
            }, mainThread: true);

            yield return new LambdaTool("set_clipboard_text", JarvisCategories.Clipboard, (a, h, ct) =>
            {
                if (h == null) return Task.FromResult(ToolOutcome.Failure("not_ready"));
                var text = a.GetString("text", "");
                h.ClipboardSet(text);
                return Task.FromResult(ToolOutcome.Success($"클립보드에 넣었어요({text.Length}자)"));
            }, mainThread: true);

            // Win+V 기록은 CloudClipboard WinRT API가 패키지 앱(대화형 사용자 동의)만 허용한다 — 데스크톱 앱에서는 못 읽는다.
            yield return new LambdaTool("clipboard_history", JarvisCategories.Clipboard,
                (a, h, ct) => Task.FromResult(ToolOutcome.NotSupported("클립보드 기록(Win+V)은 아직 읽을 수 없어요")));
        }
    }
}
