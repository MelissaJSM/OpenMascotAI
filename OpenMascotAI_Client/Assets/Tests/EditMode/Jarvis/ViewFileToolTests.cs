using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using OpenMascotAI.Jarvis;
using OpenMascotAI.Jarvis.Tools;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>
    /// view_file(보고서 F21 클라 몫) — 서버가 이미지(jpg·jpeg·png, webp는 당분간 제외 — G22)일 때만 tool_request로 보낸다. 클라는 경로를 판정하고(네트워크·장치 경로는
    /// 파일 시스템을 건드리기 전에 글자로 거부, 실제 경로도 다시 본다), 있는 20MB 이하 그림 파일만 기존 /upload/image로 올려 image_id를 돌려준다.
    /// 실패는 거부 사유 코드(bad_path·unsupported_type·not_found·too_large·not_image·upload_failed). FakeHost는 JarvisDispatcherTests와 공유.
    /// </summary>
    public class ViewFileToolTests
    {
        string _dir; JarvisPaths _paths; IJarvisTool _tool; FakeHost _host;

        static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52 };
        static readonly byte[] Jpeg = { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01 };
        static readonly byte[] Webp = { 0x52, 0x49, 0x46, 0x46, 0x10, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50, 0x56, 0x50, 0x38, 0x20 };   // "RIFF" ···· "WEBP" "VP8 "

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "jarvis-view-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _paths = new JarvisPaths(_dir, _dir, _ => null);   // 바탕화면 = 임시 폴더 → 상대 경로가 여기로 온다
            _tool = FileViewTools.Create(_paths).Single();
            _host = new FakeHost();
        }

        [TearDown] public void TearDown() { try { Directory.Delete(_dir, true); } catch { } }

        string Put(string name, byte[] data) { var p = Path.Combine(_dir, name); File.WriteAllBytes(p, data); return p; }

        ToolOutcome Run(string path, IJarvisTool tool = null)
            => Task.Run(() => (tool ?? _tool).RunAsync(new ToolArgs(new Dictionary<string, object> { ["path"] = path }), _host, CancellationToken.None)).GetAwaiter().GetResult();

        [Test]
        public void Png_UploadsOriginalBytes_AndReturnsImageId()
        {
            Put("a.png", Png);
            var r = Run("a.png");
            Assert.IsTrue(r.Ok, r.Error + " " + r.Output);
            Assert.AreEqual("img_1", r.Output, "결과는 서버가 준 image_id 그대로 — 서버가 다음 호출에 그림을 붙인다");
            Assert.AreEqual(1, _host.Uploads.Count);
            Assert.AreEqual("image/png", _host.Uploads[0].type);
            StringAssert.EndsWith(".png", _host.Uploads[0].name, "서버 /upload/image는 이름의 확장자로 저장 형식을 정한다");
            Assert.AreEqual(Png.Length, _host.Uploads[0].length, "원본 바이트를 그대로 올린다");
        }

        [Test]
        public void Jpeg_UsesItsContentType()
        {
            Put("b.JPEG", Jpeg);
            Assert.IsTrue(Run("b.JPEG").Ok);
            Assert.AreEqual("image/jpeg", _host.Uploads[0].type);
            StringAssert.EndsWith(".jpg", _host.Uploads[0].name);
        }

        /// <summary>
        /// webp는 당분간 뺀다(조정자 결정 G22 — 로컬 llama.cpp가 webp를 못 읽을 수 있어 서버도 같이 뺀다). 확장자가 .webp면 unsupported_type(안내는 png·jpg만),
        /// 이름만 .png인 webp 내용은 not_image. 어느 쪽도 올리지 않는다.
        /// </summary>
        [Test]
        public void Webp_IsNotSupported_ForNow()
        {
            CollectionAssert.AreEquivalent(new[] { ".jpg", ".jpeg", ".png" }, FileViewTools.ImageExtensions);
            Put("c.webp", Webp);
            var r = Run("c.webp");
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("unsupported_type", r.Error);
            StringAssert.Contains("png·jpg만", r.Output);
            Put("d.png", Webp);
            Assert.AreEqual("not_image", Run("d.png").Error, "내용이 webp면 이름이 .png여도 그림으로 보지 않는다");
            Assert.AreEqual(0, _host.Uploads.Count);
        }

        /// <summary>형식은 확장자가 아니라 내용으로 정한다 — 이름만 .jpg인 PNG는 PNG로 올린다(서버 저장 확장자와 내용이 어긋나지 않게).</summary>
        [Test]
        public void ContentDecidesType_NotTheExtension()
        {
            Put("photo.jpg", Png);
            Assert.IsTrue(Run("photo.jpg").Ok);
            Assert.AreEqual("image/png", _host.Uploads[0].type);
            StringAssert.EndsWith(".png", _host.Uploads[0].name);
        }

        [Test]
        public void NotAnImage_IsRefused_WithoutUpload()
        {
            Put("fake.png", Encoding.UTF8.GetBytes("hello, not an image"));
            var r = Run("fake.png");
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("not_image", r.Error);
            Assert.AreEqual(0, _host.Uploads.Count);
        }

        [Test]
        public void UnsupportedExtensions_AreRefused_EvenIfTheFileExists()
        {
            Put("a.gif", Png);
            Put("doc.pdf", Png);
            Put("noext", Png);
            foreach (var p in new[] { "a.gif", "doc.pdf", "noext", "memo.txt" })
            {
                var r = Run(p);
                Assert.IsFalse(r.Ok, p);
                Assert.AreEqual("unsupported_type", r.Error, p);
            }
            Assert.AreEqual(0, _host.Uploads.Count);
        }

        [Test]
        public void Missing_IsNotFound_AndEmptyPathIsBadPath()
        {
            Assert.AreEqual("not_found", Run("nope.png").Error);
            Assert.AreEqual("bad_path", Run("  ").Error);
            Assert.AreEqual("bad_path", Run(null).Error);
        }

        /// <summary>서버 업로드 상한(upload_limits.IMAGE_MAX_BYTES 20MB)을 넘는 파일은 읽지도 올리지도 않는다.</summary>
        [Test]
        public void LargerThanUploadLimit_IsTooLarge()
        {
            Assert.AreEqual(20L * 1024 * 1024, FileViewTools.MaxBytes);
            var p = Put("big.png", Png);
            using (var fs = new FileStream(p, FileMode.Open, FileAccess.Write)) fs.SetLength(FileViewTools.MaxBytes + 1);
            var r = Run("big.png");
            Assert.AreEqual("too_large", r.Error);
            Assert.AreEqual(0, _host.Uploads.Count);
        }

        /// <summary>네트워크(UNC)·장치 경로는 파일 시스템을 건드리기 전에 글자로 거부한다 — 경로를 푸는 순간 네트워크 접속이 일어난다(서버 file_view와 같은 규칙).</summary>
        [TestCase(@"\\server\share\a.png")]
        [TestCase("//server/share/a.png")]
        [TestCase(@"\/server\share\a.png")]
        [TestCase(@"\\?\C:\a.png")]
        [TestCase(@"\\.\pipe\a.png")]
        [TestCase(@"\??\C:\a.png")]
        [TestCase("\"\\\\server\\share\\a.png\"")]
        public void NetworkAndDevicePaths_AreRefusedByText(string raw)
        {
            var r = Run(raw);
            Assert.AreEqual("bad_path", r.Error, raw);
            Assert.AreEqual(0, _host.Uploads.Count);
        }

        /// <summary>환경 변수·별칭을 푼 결과가 네트워크 경로여도 거부한다(정규화한 글자로 한 번 더).</summary>
        [Test]
        public void NetworkPathFromEnvironmentVariable_IsRefused()
        {
            var paths = new JarvisPaths(_dir, _dir, n => n == "SHARE" ? @"\\server\share" : null);
            var tool = FileViewTools.Create(paths).Single();
            Assert.AreEqual("bad_path", Run(@"%SHARE%\a.png", tool).Error);
        }

        /// <summary>실제 경로(링크·정션을 따라간 끝)가 네트워크·장치이거나 그림 확장자가 아니면 거부 — 이름만 그림인 링크로 다른 파일을 빼내지 못하게.</summary>
        [Test]
        public void FinalPath_IsCheckedAgain()
        {
            Put("link.png", Png);
            Assert.IsFalse(FileViewTools.TryResolve(_paths, "link.png", out _, out var refusal, _ => @"\\server\share\x.png"));
            Assert.AreEqual("bad_path", refusal.Error);
            Assert.IsFalse(FileViewTools.TryResolve(_paths, "link.png", out _, out refusal, _ => @"C:\Users\me\.ssh\id_rsa"));
            Assert.AreEqual("unsupported_type", refusal.Error);
            Assert.IsTrue(FileViewTools.TryResolve(_paths, "link.png", out var path, out refusal, p => p));
            Assert.AreEqual(Path.Combine(_dir, "link.png"), path);
            Assert.IsNull(refusal);
        }

        /// <summary>실제 경로 헬퍼 — "\\?\" 접두를 떼고(로컬 C:\…, 네트워크 \\서버\공유\…), 없는 파일은 null, 있는 파일은 긴 이름 경로.</summary>
        [Test]
        public void FinalPath_StripsTheExtendedPrefix_AndResolvesExistingFiles()
        {
            Assert.AreEqual(@"C:\a.png", OpenMascotAI.Native.Win32.FromExtendedPath(@"\\?\C:\a.png"));
            Assert.AreEqual(@"\\srv\sh\a.png", OpenMascotAI.Native.Win32.FromExtendedPath(@"\\?\UNC\srv\sh\a.png"));
            Assert.AreEqual(@"\\?\Volume{x}\a.png", OpenMascotAI.Native.Win32.FromExtendedPath(@"\\?\Volume{x}\a.png"), "드라이브 문자가 없으면 그대로(장치 경로로 거부된다)");
            var p = Put("real.png", Png);
            var real = OpenMascotAI.Native.Win32.FinalPath(p);
            Assert.IsNotNull(real);
            Assert.AreEqual(OpenMascotAI.Native.Win32.LongPath(p).ToLowerInvariant(), real.ToLowerInvariant(), "임시 폴더의 8.3 짧은 이름도 긴 이름으로 풀린다");
            Assert.IsNull(OpenMascotAI.Native.Win32.FinalPath(Path.Combine(_dir, "none.png")));
            Assert.IsNull(OpenMascotAI.Native.Win32.FinalPath(null));
        }

        [Test]
        public void FolderAlias_IsNormalizedLikeOtherFileTools()
        {
            Put("a.png", Png);
            Assert.IsTrue(Run(@"바탕화면\a.png").Ok, "바탕화면 별칭(JarvisPaths.Normalize)");
            Assert.IsTrue(Run(Path.Combine(_dir, "a.png")).Ok, "절대 경로");
        }

        [Test]
        public void UploadFailure_IsUploadFailed_AndNoHostIsNotReady()
        {
            Put("a.png", Png);
            _host.UploadResult = null;
            var r = Run("a.png");
            Assert.IsFalse(r.Ok);
            Assert.AreEqual("upload_failed", r.Error);
            var none = Task.Run(() => _tool.RunAsync(new ToolArgs(new Dictionary<string, object> { ["path"] = "a.png" }), null, CancellationToken.None)).GetAwaiter().GetResult();
            Assert.AreEqual("not_ready", none.Error);
        }

        /// <summary>K5 디스패처 규칙 그대로 — 서버 risk safe + 클라 위험 그룹 없음이면 확인 패널 없이 실행된다. 읽기 계열이라 같은 턴의 반출 도구는 확인을 받는다(부록 S13).</summary>
        [Test]
        public void Dispatcher_SafeRisk_RunsWithoutConfirm_AndMarksTurnRead()
        {
            Put("a.png", Png);
            var reg = new JarvisToolRegistry();
            reg.Register(_tool);
            var d = new JarvisDispatcher(reg, _host, new JarvisExecutionLog(20));
            var res = Task.Run(() => d.HandleAsync(new ToolRequestMsg { call_id = "v1", name = "view_file", args_json = "{\"path\":\"a.png\"}", risk = "safe" }, CancellationToken.None)).GetAwaiter().GetResult();
            Assert.IsTrue(res.ok, res.error + " " + res.output);
            Assert.AreEqual("img_1", res.output);
            Assert.AreEqual(0, _host.Confirms.Count, "safe + 위험 그룹 없음 → 확인 없음(K5 JarvisRiskPolicy.ShouldConfirm)");
            Assert.IsTrue(JarvisDispatcher.IsReadTool("view_file"), "그림을 들여오는 읽기 — 뒤따르는 반출 도구는 확인");
            Assert.IsFalse(JarvisDispatcher.IsReadTool("clipboard_history"), "뺀 도구는 읽기 목록에서도 빠진다");
            Assert.IsFalse(JarvisDispatcher.IsReadTool("ocr_active_window"));
        }

        /// <summary>allow_file이 꺼져 있으면 디스패처가 먼저 막는다(category_disabled) — 업로드하지 않는다.</summary>
        [Test]
        public void Dispatcher_FileCategoryOff_RefusesBeforeUpload()
        {
            Put("a.png", Png);
            var reg = new JarvisToolRegistry();
            reg.Register(_tool);
            _host.Settings = new JarvisSettings { enabled = true, allowFile = false };
            var d = new JarvisDispatcher(reg, _host, new JarvisExecutionLog(20));
            var res = Task.Run(() => d.HandleAsync(new ToolRequestMsg { call_id = "v2", name = "view_file", args_json = "{\"path\":\"a.png\"}", risk = "safe" }, CancellationToken.None)).GetAwaiter().GetResult();
            Assert.AreEqual("category_disabled", res.error);
            Assert.AreEqual(0, _host.Uploads.Count);
        }

        /// <summary>이미지 첨부 도구는 최근 실행 기록·루틴에 남기지 않는다(capture_screen과 같은 이유 — 결과가 다음 호출에 붙는 그림이라 되풀이할 동작이 아니다).</summary>
        [Test]
        public void ViewFile_IsNotRecordedForRoutines()
        {
            Put("a.png", Png);
            var reg = new JarvisToolRegistry();
            reg.Register(_tool);
            var recent = new JarvisRecentCalls(20);
            var d = new JarvisDispatcher(reg, _host, new JarvisExecutionLog(20), null, recent);
            var res = Task.Run(() => d.HandleAsync(new ToolRequestMsg { call_id = "v3", name = "view_file", args_json = "{\"path\":\"a.png\"}", risk = "safe" }, CancellationToken.None)).GetAwaiter().GetResult();
            Assert.IsTrue(res.ok);
            Assert.AreEqual(0, recent.Last(5).Count);
        }
    }
}
