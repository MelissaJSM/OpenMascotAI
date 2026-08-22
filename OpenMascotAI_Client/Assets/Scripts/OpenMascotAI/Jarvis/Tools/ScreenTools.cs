using System;
using System.Collections.Generic;
using System.IO;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 화면 도구(capture_screen·save_screenshot·ocr_active_window).
    /// 실제 캡처는 Unity 메인스레드(GDI + Texture2D)라 호스트가 맡는다 — 여기서는 인자 해석과 파일 저장만 한다.
    /// capture_screen의 결과는 서버 /upload/image가 준 image_id다(모델이 그 id로 화면을 본다).
    /// </summary>
    public static class ScreenTools
    {
        public static IEnumerable<IJarvisTool> Create(JarvisPaths paths)
        {
            yield return new LambdaTool("capture_screen", JarvisCategories.Screen, async (a, h, ct) =>
            {
                if (h == null) return ToolOutcome.Failure("not_ready");
                var id = await h.CaptureScreenToImageIdAsync(a.GetInt("monitor", 0), a.GetString("window"), ct).ConfigureAwait(false);
                return string.IsNullOrEmpty(id)
                    ? ToolOutcome.Failure("capture_failed", "화면을 캡처하거나 서버에 올리지 못했어요")
                    : ToolOutcome.Success(id);
            });

            yield return new LambdaTool("save_screenshot", JarvisCategories.Screen, async (a, h, ct) =>
            {
                if (h == null) return ToolOutcome.Failure("not_ready");
                var jpeg = await h.CaptureScreenJpegAsync(0, null, ct).ConfigureAwait(false);
                if (jpeg == null || jpeg.Length == 0) return ToolOutcome.Failure("capture_failed", "화면을 캡처하지 못했어요");
                try
                {
                    var path = paths.Normalize(a.GetString("path")) ?? DefaultPath(paths);
                    // 폴더를 받았으면(있는 폴더거나 확장자가 없으면) 그 안에 기본 이름으로 저장한다.
                    if (Directory.Exists(path) || Path.GetExtension(path).Length == 0) path = Path.Combine(path, DefaultName());
                    var dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllBytes(path, jpeg);
                    return ToolOutcome.Success("saved " + path);
                }
                catch (Exception e) { return ToolOutcome.Failure("save_failed", e.Message); }
            });

            // OCR 엔진을 싣지 않는다(용량·라이선스) — 대신 캡처해서 모델이 직접 읽는 길을 안내한다.
            yield return new LambdaTool("ocr_active_window", JarvisCategories.Screen,
                (a, h, ct) => System.Threading.Tasks.Task.FromResult(
                    ToolOutcome.NotSupported("OCR은 아직 지원하지 않아요 — capture_screen으로 화면을 보고 설명할 수 있어요")));
        }

        static string DefaultName() => $"screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.jpg";

        static string DefaultPath(JarvisPaths paths)
            => Path.Combine(paths.KnownFolder("pictures") ?? paths.Desktop, "Screenshots", DefaultName());
    }
}
