// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/FileViewTools.cs
// 자비스 file 카테고리 도구 view_file(보고서 F21)의 클라 몫 — 그림 파일(jpg·jpeg·png)을 기존 채팅 첨부와 같은 /upload/image로 올리고 image_id를 돌려준다.
// webp는 당분간 뺀다(조정자 결정 G22 — 로컬 llama.cpp가 webp를 못 읽을 수 있어 서버 S9도 같이 뺀다). 다시 넣을 때는 확장자 표·Sniff·문구를 함께 고친다.
// 서버(Core/jarvis/file_view)는 그림일 때만 tool_request를 보내고(PDF·DOCX는 서버가 직접 읽는다), 받은 image_id를 capture_screen처럼 다음 LLM 호출에 붙인다.
// 경로 판정 순서가 계약이다: 빈 경로 → 글자로 네트워크(UNC)·장치 경로 거부(파일 시스템을 건드리기 전 — 경로를 푸는 순간 네트워크 접속이 일어난다) →
// JarvisPaths.Normalize(따옴표·%ENV%·~·폴더 별칭·바탕화면 기준) → 정규화한 글자로 한 번 더 → 그림 확장자 → 실제 경로(링크·정션을 따라간 끝)로 한 번 더 →
// 있음 → 20MB 이하(서버 업로드 상한) → 내용이 그림인가(머리 바이트) → 업로드. 읽기는 다른 파일 도구처럼 폴더를 가리지 않는다(시스템 폴더 보호는 쓰기 쪽 규칙).
// 올리는 형식(이름의 확장자·MIME)은 확장자가 아니라 내용으로 정한다. 실패는 사유 코드(bad_path·unsupported_type·not_found·too_large·not_image·read_failed·upload_failed).
// 위험 그룹은 없다(서버 risk safe) — K5 규칙(JarvisRiskPolicy.ShouldConfirm)대로 확인 없이 실행되고, 디스패처가 읽기 표식(부록 S13)을 세운다.
// EN: Client half of the Jarvis view_file tool: validates the path (UNC/device refused by text before any filesystem access, then the
//     final path after links is re-checked), requires an existing image (jpg/jpeg/png by extension and by magic bytes; webp is excluded for now) within the
//     server's 20 MB upload cap, uploads the original bytes to /upload/image through IJarvisHost and returns the image_id.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>view_file — 그림 파일 보여 주기(서버가 다음 호출에 그림을 붙인다). 경로·형식 판정은 순수, 업로드만 호스트가 한다.</summary>
    public static class FileViewTools
    {
        /// <summary>올릴 수 있는 파일 크기 상한 — 서버 upload_limits.IMAGE_MAX_BYTES(20MB)와 같다(넘으면 서버가 413으로 거절한다).</summary>
        public const long MaxBytes = 20L * 1024 * 1024;

        /// <summary>그림 확장자 — 서버 file_view가 "image"로 보는 것과 같다. webp는 당분간 뺀다(G22, 서버 S9도 같이 뺀다).</summary>
        public static readonly string[] ImageExtensions = { ".jpg", ".jpeg", ".png" };

        /// <summary>내용으로 본 그림 형식 — 업로드 이름의 확장자(서버가 저장 형식을 이걸로 정한다)와 MIME.</summary>
        sealed class ImageKind
        {
            public string Extension, ContentType;
        }

        static readonly ImageKind Jpeg = new ImageKind { Extension = ".jpg", ContentType = "image/jpeg" };
        static readonly ImageKind Png = new ImageKind { Extension = ".png", ContentType = "image/png" };

        /// <summary>view_file 도구 하나를 만든다. paths는 경로 정규화(JarvisPaths)에 쓴다. 실제 경로 조회는 Win32.FinalPath.</summary>
        public static IEnumerable<IJarvisTool> Create(JarvisPaths paths)
        {
            yield return new LambdaTool("view_file", JarvisCategories.File, (a, h, ct) => RunAsync(paths, a.GetString("path"), h, ct));
        }

        /// <summary>실패 결과 — error는 짧은 코드, output은 모델이 사용자에게 전할 사람 말(LLM 전용 한국어).</summary>
        static ToolOutcome Fail(string error, string output) => ToolOutcome.Failure(error, output);

        /// <summary>
        /// 경로 판정(파일 내용은 읽지 않는다) — 통과하면 true와 함께 읽을 경로(실제 경로를 풀었으면 그 경로)를, 아니면 false와 거부 결과를 준다.
        /// finalPath는 링크·정션을 따라간 실제 경로를 돌려주는 함수(테스트용 주입, 기본 Win32.FinalPath — 못 풀면 null이고 그때는 정규화 경로를 쓴다).
        /// </summary>
        public static bool TryResolve(JarvisPaths paths, string raw, out string path, out ToolOutcome refusal, Func<string, string> finalPath = null)
        {
            path = null;
            refusal = null;
            var badPath = Fail("bad_path", "네트워크·장치 경로의 파일은 볼 수 없어요. 이 PC에 있는 파일 경로로 알려 주세요.");   // loc-ignore 도구 결과(LLM 전용)
            var text = (raw ?? "").Trim().Trim('"').Trim('\'').Trim();
            if (text.Length == 0) { refusal = Fail("bad_path", "볼 파일 경로가 비어 있어요."); return false; }   // loc-ignore 도구 결과(LLM 전용)
            if (IsNetworkOrDevicePath(text)) { refusal = badPath; return false; }
            string normalized;
            try { normalized = paths?.Normalize(text); }
            catch (Exception) { normalized = null; }
            if (string.IsNullOrEmpty(normalized) || IsNetworkOrDevicePath(normalized)) { refusal = badPath; return false; }
            if (!HasImageExtension(normalized)) { refusal = Unsupported(); return false; }

            string real = null;
            var resolve = finalPath ?? new Func<string, string>(OpenMascotAI.Native.Win32.FinalPath);
            try { real = resolve(normalized); }
            catch (Exception) { real = null; }
            if (!string.IsNullOrEmpty(real))
            {
                // 링크·정션·네트워크 드라이브(Z: → \\서버\공유)가 가리키는 끝이 네트워크·장치면 거부, 그림 확장자가 아니면 거부(이름만 그림인 링크로 다른 파일을 빼내지 못하게).
                if (IsNetworkOrDevicePath(real)) { refusal = badPath; return false; }
                if (!HasImageExtension(real)) { refusal = Unsupported(); return false; }
                path = real;
            }
            else path = normalized;   // 없는 파일·조회 실패 — 존재 확인은 호출자가 한다(글자 판정은 이미 통과)
            return true;
        }

        /// <summary>그림이 아닌 형식 — 서버는 그림만 보내지만 클라도 같은 목록으로 한 번 더 막는다.</summary>
        static ToolOutcome Unsupported()
            => Fail("unsupported_type", "그림 파일은 png·jpg만 보여 줄 수 있어요.");   // loc-ignore 도구 결과(LLM 전용)

        /// <summary>확장자가 그림 확장자 4종 중 하나인가(대소문자 무시).</summary>
        static bool HasImageExtension(string path)
        {
            string ext;
            try { ext = Path.GetExtension(path) ?? ""; } catch (Exception) { return false; }
            foreach (var e in ImageExtensions)
                if (string.Equals(ext, e, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>
        /// 네트워크(UNC)·장치·개체 이름 공간 경로인가 — 구분자를 역슬래시로 맞춘 뒤 \\로 시작하거나(\\서버\공유, \\?\…, \\.\…) \??\로 시작하면 참.
        /// 글자만 본다(파일 시스템을 건드리지 않는다). 슬래시·역슬래시를 섞은 "//서버/공유"·"\/서버"도 같은 모양으로 본다.
        /// </summary>
        public static bool IsNetworkOrDevicePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            var p = path.Trim().Replace('/', '\\');
            return p.StartsWith(@"\\", StringComparison.Ordinal) || p.StartsWith(@"\??\", StringComparison.Ordinal);
        }

        /// <summary>머리 바이트로 본 그림 형식 — JPEG(FF D8 FF)·PNG(89 50 4E 47 0D 0A 1A 0A). 아니면 null(webp 내용도 null — G22).</summary>
        static ImageKind Sniff(byte[] d)
        {
            if (d == null) return null;
            if (d.Length >= 3 && d[0] == 0xFF && d[1] == 0xD8 && d[2] == 0xFF) return Jpeg;
            if (d.Length >= 8 && d[0] == 0x89 && d[1] == 0x50 && d[2] == 0x4E && d[3] == 0x47
                && d[4] == 0x0D && d[5] == 0x0A && d[6] == 0x1A && d[7] == 0x0A) return Png;
            return null;
        }

        /// <summary>실행 본체(스레드풀) — 경로 판정 → 있음·크기 → 읽기 → 형식 → 호스트 업로드 → image_id.</summary>
        static async Task<ToolOutcome> RunAsync(JarvisPaths paths, string raw, IJarvisHost host, CancellationToken ct)
        {
            if (host == null) return Fail("not_ready", "그림을 올릴 준비가 아직 안 됐어요.");   // loc-ignore 도구 결과(LLM 전용)
            if (!TryResolve(paths, raw, out var path, out var refusal)) return refusal;
            string name = SafeName(path);
            byte[] data;
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists) return Fail("not_found", "파일이 없어요: " + name);   // loc-ignore 도구 결과(LLM 전용)
                if (info.Length > MaxBytes) return TooLarge(name);
                data = File.ReadAllBytes(path);
            }
            catch (Exception e) { return Fail("read_failed", "파일을 읽지 못했어요: " + name + " (" + e.Message + ")"); }   // loc-ignore 도구 결과(LLM 전용)
            if (data.Length > MaxBytes) return TooLarge(name);   // 확인과 읽기 사이에 커졌다
            var kind = Sniff(data);
            if (kind == null) return Fail("not_image", "그림 파일이 아니에요(내용이 png·jpg가 아님): " + name);   // loc-ignore 도구 결과(LLM 전용)
            ct.ThrowIfCancellationRequested();

            string id;
            try { id = await host.UploadImageAsync(data, "view" + kind.Extension, kind.ContentType, ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { throw; }
            catch (Exception) { id = null; }
            if (string.IsNullOrEmpty(id)) return Fail("upload_failed", "그림을 서버에 올리지 못했어요: " + name);   // loc-ignore 도구 결과(LLM 전용)
            return ToolOutcome.Success(id);   // 서버가 이 image_id를 다음 LLM 호출에 그림으로 붙인다(capture_screen과 같은 계약)
        }

        /// <summary>업로드 상한 초과 결과.</summary>
        static ToolOutcome TooLarge(string name)
            => Fail("too_large", "그림이 너무 커서 올리지 않았어요(최대 20MB): " + name);   // loc-ignore 도구 결과(LLM 전용)

        /// <summary>결과 문장에 싣는 파일 이름(경로 전체가 아니라 이름만 — 도구 결과 상한·사용자 폴더 구조 노출을 줄인다).</summary>
        static string SafeName(string path)
        {
            try { var n = Path.GetFileName(path); return string.IsNullOrEmpty(n) ? path : n; }
            catch (Exception) { return path; }
        }
    }
}
