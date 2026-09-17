// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/ScreenTools.cs
// 자비스 도구 — 화면(capture_screen·save_screenshot·ocr_active_window). 도구 자체는 스레드풀에서 돌고,
// 캡처(GDI+Texture2D)는 호스트가 메인스레드로 되돌려 수행한다. save_screenshot은 기존 파일이 있을 때만 확인(file_overwrite).
// EN: Jarvis screen tools — capture_screen (returns a server image_id), save_screenshot (JPEG to disk, confirm on
//     overwrite) and ocr_active_window (NotSupported stub). Capture itself is done by IJarvisHost on the main thread.
// ──────────────────────────────────────────────────────────────────────────────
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
        /// <summary>세 도구를 만든다. paths는 저장 경로 정규화·보호 폴더 판정·기본 저장 위치(사진 폴더)에 쓴다.</summary>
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
                string path;
                try { path = ResolveTarget(paths, a.GetString("path")); }
                catch (Exception e) { return ToolOutcome.Failure("bad_path", e.Message); }
                if (path == null) return ToolOutcome.Failure("bad_path", "저장 경로를 알아듣지 못했어요");
                if (paths.IsProtected(path)) return ToolOutcome.Failure("protected_path", "시스템 폴더는 자비스가 건드리지 않아요");
                var jpeg = await h.CaptureScreenJpegAsync(0, null, ct).ConfigureAwait(false);
                if (jpeg == null || jpeg.Length == 0) return ToolOutcome.Failure("capture_failed", "화면을 캡처하지 못했어요");
                try
                {
                    var dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    File.WriteAllBytes(path, jpeg);
                    return ToolOutcome.Success("저장했어요: " + path);   // 확장자를 바꿨을 수 있으니 최종 경로를 그대로 알린다
                }
                catch (Exception e) { return ToolOutcome.Failure("save_failed", e.Message); }
            }, risk: a => TargetExists(paths, a.GetString("path")) ? JarvisRiskGroups.FileOverwrite : null);

            // OCR 엔진을 싣지 않는다(용량·라이선스) — 대신 캡처해서 모델이 직접 읽는 길을 안내한다.
            yield return new LambdaTool("ocr_active_window", JarvisCategories.Screen,
                (a, h, ct) => System.Threading.Tasks.Task.FromResult(
                    ToolOutcome.NotSupported("OCR은 아직 지원하지 않아요 — capture_screen으로 화면을 보고 설명할 수 있어요")));
        }

        /// <summary>기본 파일 이름 — 현재 시각 기반이라 같은 초에 두 번 저장하면 덮어쓴다(덮어쓰기 확인은 TargetExists가 잡는다).</summary>
        public static string DefaultName() => $"screenshot_{DateTime.Now:yyyyMMdd_HHmmss}.jpg";

        /// <summary>경로 인자가 없을 때의 저장 위치 — 사진 폴더(없으면 바탕화면) 아래 Screenshots\기본 이름.</summary>
        public static string DefaultPath(JarvisPaths paths)
            => Path.Combine(paths.KnownFolder("pictures") ?? paths.Desktop, "Screenshots", DefaultName());

        /// <summary>인자 경로 → 실제로 쓸 파일 경로. 폴더면 그 안에 기본 이름, 확장자가 JPEG가 아니면 .jpg로 바꾼다(내용이 JPEG다).</summary>
        public static string ResolveTarget(JarvisPaths paths, string raw)
        {
            var path = paths.Normalize(raw) ?? DefaultPath(paths);
            // 폴더를 받았으면(있는 폴더거나 확장자가 없으면) 그 안에 기본 이름으로 저장한다.
            if (Directory.Exists(path) || Path.GetExtension(path).Length == 0) path = Path.Combine(path, DefaultName());
            var ext = Path.GetExtension(path);
            if (!string.Equals(ext, ".jpg", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(ext, ".jpeg", StringComparison.OrdinalIgnoreCase))
                path = Path.ChangeExtension(path, ".jpg");
            return path;
        }

        /// <summary>덮어쓰기 확인 판정 — 예외가 나면 안전 쪽이 아니라 "확인 필요" 쪽으로 답한다(도구 계약).</summary>
        public static bool TargetExists(JarvisPaths paths, string raw)
        {
            try { var p = ResolveTarget(paths, raw); return p != null && File.Exists(p); }
            catch (Exception) { return true; }
        }
    }
}
