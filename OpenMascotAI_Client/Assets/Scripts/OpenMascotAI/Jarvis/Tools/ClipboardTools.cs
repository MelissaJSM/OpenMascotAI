// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/ClipboardTools.cs
// 자비스 clipboard 카테고리 도구(get_clipboard_text·set_clipboard_text). JarvisToolSet.CreateAll이 등록.
// 확인창 없음. 클립보드는 Unity GUIUtility.systemCopyBuffer(IJarvisHost 경유)라 mainThread:true로 선언한다.
// clipboard_history(Win+V 기록)는 S9에서 서버 카탈로그와 함께 뺐다 — 데스크톱 앱은 그 기록을 읽을 수 없어 늘 미지원으로만 답했다.
// EN: Clipboard tools for Jarvis mode. Read/write go through IJarvisHost (Unity's systemCopyBuffer), so both
//     run on the main thread. clipboard_history was retired with the server catalog in S9.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 클립보드 도구(get_clipboard_text·set_clipboard_text).
    /// 실제 접근은 호스트(GUIUtility.systemCopyBuffer)가 하므로 전부 메인스레드 도구다.
    /// </summary>
    public static class ClipboardTools
    {
        /// <summary>클립보드 도구 2종을 만든다. 읽기는 ToolResultPayload.MaxOutputChars까지만 돌려준다(긴 텍스트가 프롬프트를 삼키지 않게).</summary>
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
        }
    }
}
