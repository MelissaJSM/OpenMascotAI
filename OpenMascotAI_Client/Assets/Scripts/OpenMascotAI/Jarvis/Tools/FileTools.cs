// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/FileTools.cs
// 자비스 file 카테고리 도구(open_path·open_with·list_dir·find_files·search_in_files·get_file_info·read_text_file·write_text_file·
// create_folder·rename·copy·move·move_to_recycle_bin·zip·unzip·recent_files). JarvisToolSet.CreateAll이 등록, 스레드풀 실행.
// 확인창: 덮어쓰기(write/copy/move/zip/unzip)는 file_overwrite, 휴지통은 recycle, 실행 파일 열기·셸 호스트로 open_with는 powershell 그룹.
// 쓰기 계열은 되돌리기(WithUndo)를 달고, 되돌리기가 지우는 건 언제나 휴지통(Win32.MoveToRecycleBin)으로 보낸다. 실행은 ShellLaunch 경유.
// EN: File-system tools. Every path goes through JarvisPaths.Normalize; system folders are refused by Guard.
//     Write-type tools register undo closures that verify the file is unchanged before reverting; anything undo
//     deletes goes to the Recycle Bin. Launching/opening is delegated to ShellLaunch (ShellExecuteW, IL2CPP-safe).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

using OpenMascotAI.Native;
namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 파일·폴더 도구(열기·목록·검색·정보·읽기/쓰기·이름 변경·복사/이동·휴지통·압축·최근 파일).
    /// 경로는 모두 JarvisPaths.Normalize를 거친다(별칭·상대경로·%ENV%).
    /// </summary>
    public static class FileTools
    {
        /// <summary>read_text_file이 열어 주는 확장자 — 바이너리를 텍스트로 읽어 깨진 글자를 돌려주지 않게 화이트리스트.</summary>
        static readonly string[] TextExt = { ".txt", ".md", ".json", ".csv", ".log", ".xml", ".yaml", ".yml", ".ini", ".cfg", ".py", ".cs", ".js", ".ts", ".html", ".css", ".bat", ".ps1", ".sql" };

        /// <summary>파일 도구 16종을 만든다. P는 경로 정규화·보호 폴더 판정(JarvisPaths)에 쓴다.</summary>
        public static IEnumerable<IJarvisTool> Create(JarvisPaths P)
        {
            yield return new LambdaTool("open_path", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path"); if (!File.Exists(p) && !Directory.Exists(p)) return ToolOutcome.Failure("not_found", p);
                return ShellLaunch.OpenDocument(p, h?.Settings, "opened " + p);
            }), risk: a => OpenRisk(P, a.GetString("path")));
            yield return new LambdaTool("open_with", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                // app은 launch_app의 name_or_path와 똑같이 해석·검증한다(별칭 → 실제 경로 → 시작 메뉴) —
                // 여기만 느슨하면 open_with가 launch_app 가드의 우회로가 된다.
                var rawApp = a.GetString("app");
                var app = AppAliases.ResolveTarget(rawApp, P);
                if (string.IsNullOrWhiteSpace(app)) return ToolOutcome.Failure("missing app");
                var p = Need(P, a, "path");
                return ShellLaunch.OpenResolved(app, rawApp, "\"" + p + "\"", h?.Settings, $"opened {p} with {app}");
            }), risk: a => OpenWithRisk(P, a));
            yield return new LambdaTool("list_dir", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path"); if (!Directory.Exists(p)) return ToolOutcome.Failure("not_found", p);
                var pat = a.GetString("pattern", "*"); var sb = new StringBuilder(); int n = 0;
                foreach (var d in Directory.EnumerateDirectories(p)) { sb.AppendLine("[dir] " + Path.GetFileName(d)); if (++n >= 200) break; }
                foreach (var f in Directory.EnumerateFiles(p, pat)) { var fi = new FileInfo(f); sb.AppendLine($"{fi.Name} ({Size(fi.Length)}, {fi.LastWriteTime:yyyy-MM-dd})"); if (++n >= 200) break; }
                return ToolOutcome.Success(sb.Length == 0 ? "(empty)" : sb.ToString().TrimEnd());
            }));
            yield return new LambdaTool("find_files", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var pat = a.GetString("pattern"); if (string.IsNullOrWhiteSpace(pat)) return ToolOutcome.Failure("missing pattern");
                if (!pat.Contains("*") && !pat.Contains("?")) pat = "*" + pat + "*";
                int max = Math.Max(1, Math.Min(50, a.GetInt("max", 50)));
                // 색인 즉답 경로(2026-08-28, Everything 원리) — 준비돼 있고 root가 색인 범위면
                // 스캔 없이 반환. 미준비·색인 밖 root·색인 꺼짐이면 null이 와 기존 열거로 폴백.
                var indexed = FileIndex.Search(pat, max, a.Has("root") ? P.Normalize(a.GetString("root")) : null);
                if (indexed != null)
                    return ToolOutcome.Success(indexed.Count == 0 ? "(no match)" : string.Join("\n", indexed));
                var roots = a.Has("root") ? new[] { P.Normalize(a.GetString("root")) } : new[] { P.KnownFolder("desktop"), P.KnownFolder("documents"), P.KnownFolder("downloads") };
                var sb = new StringBuilder(); int n = 0;
                foreach (var root in roots)
                {
                    if (root == null || !Directory.Exists(root)) continue;
                    foreach (var f in SafeEnumerate(root, pat)) { sb.AppendLine(f); if (++n >= max) break; }
                    if (n >= max) break;
                }
                return ToolOutcome.Success(n == 0 ? "(no match)" : sb.ToString().TrimEnd());
            }));
            // 이름이 아니라 내용을 기억할 때 쓰는 grep — 알맹이는 FileGrep(줄 단위 스트리밍·시간/개수 상한).
            yield return new LambdaTool("search_in_files", JarvisCategories.File, (a, h, ct) => Do(() => FileGrep.Search(P, a, ct)));
            yield return new LambdaTool("get_file_info", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path");
                if (File.Exists(p)) { var fi = new FileInfo(p); return ToolOutcome.Success($"{fi.Name}: {Size(fi.Length)}, modified {fi.LastWriteTime:yyyy-MM-dd HH:mm}, created {fi.CreationTime:yyyy-MM-dd}, type {fi.Extension}"); }
                if (Directory.Exists(p)) { var di = new DirectoryInfo(p); return ToolOutcome.Success($"{di.Name}: folder, {di.GetFiles().Length} files, {di.GetDirectories().Length} folders, modified {di.LastWriteTime:yyyy-MM-dd}"); }
                return ToolOutcome.Failure("not_found", p);
            }));
            yield return new LambdaTool("read_text_file", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path"); if (!File.Exists(p)) return ToolOutcome.Failure("file_not_found", p);
                if (!TextExt.Contains(Path.GetExtension(p).ToLowerInvariant())) return ToolOutcome.Failure("not_text", "텍스트 파일만 읽을 수 있어요");
                int max = Math.Max(1, Math.Min(4000, a.GetInt("max_chars", 4000)));
                // 통째로 읽으면 수백 MB짜리 로그 하나에 메모리가 터진다 — 앞의 max자만 흘려 읽는다.
                var buf = new char[max];
                int n;
                using (var sr = new StreamReader(p, true)) n = sr.ReadBlock(buf, 0, max);
                return ToolOutcome.Success(new string(buf, 0, n));
            }));
            yield return new LambdaTool("write_text_file", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path"); var g = Guard(P, p); if (g != null) return g;
                bool append = a.GetBool("append");
                bool existed = File.Exists(p);
                long prevLen = existed ? new FileInfo(p).Length : 0;
                byte[] prev = existed && !append && prevLen <= 1_000_000 ? File.ReadAllBytes(p) : null;
                var text = a.GetString("text", "");
                Directory.CreateDirectory(Path.GetDirectoryName(p) ?? P.Desktop);
                // (위험 판정은 risk 델리게이트가, 실행 전 확인은 디스패처가 이미 끝냈다 — 여기서는 쓰기만 한다.)
                if (append) File.AppendAllText(p, text); else File.WriteAllText(p, text);
                var ok = ToolOutcome.Success("written " + p);
                if (!existed) return ok.WithUndo($"파일 작성: {p}", () => Recycle(p, "파일"));
                // 되돌리기 전제 = "지금 파일 내용이 자비스가 쓴 그대로"여야 한다. 사용자가 그 뒤에 손으로 고친 파일을
                // 잘라내거나 덮어쓰면 되돌리기가 새로운 되돌릴 수 없는 작업이 된다(리뷰 2026-09-11 #1) — 바이트 비교로 막는다.
                byte[] wrote = Encoding.UTF8.GetBytes(text);   // File.AppendAllText/WriteAllText = UTF-8(BOM 없음)
                if (append) return ok.WithUndo($"파일 추가: {p}", () => UndoDo(() =>
                {
                    if (!File.Exists(p)) return Stale($"{p}이(가) 없어요");
                    using (var fs = new FileStream(p, FileMode.Open, FileAccess.ReadWrite))
                    {
                        if (fs.Length != prevLen + wrote.Length || !TailEquals(fs, wrote)) return Stale("그 뒤에 파일이 편집됐어요");
                        fs.SetLength(prevLen);
                    }
                    return ToolOutcome.Success($"추가한 내용을 지웠어요: {p}");
                }));
                if (prev != null) return ok.WithUndo($"파일 덮어쓰기: {p}", () => UndoDo(() =>
                {
                    if (!File.Exists(p)) return Stale($"{p}이(가) 없어요");
                    if (!BytesEqual(File.ReadAllBytes(p), wrote)) return Stale("그 뒤에 파일이 편집됐어요");
                    File.WriteAllBytes(p, prev);
                    return ToolOutcome.Success($"이전 내용으로 되돌렸어요: {p}");
                }));
                return ok;   // 1MB 초과 덮어쓰기는 되돌리지 않는다(메모리에 안 담는다)
            }), risk: a => WriteRisk(P, a.GetString("path"), a.GetBool("append")));
            yield return new LambdaTool("create_folder", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path");
                bool existed = Directory.Exists(p);
                Directory.CreateDirectory(p);
                var ok = ToolOutcome.Success("created " + p);
                if (existed) return ok;
                return ok.WithUndo($"폴더 만들기: {p}", () => UndoDo(() =>
                {
                    if (!Directory.Exists(p)) return Stale($"{p}이(가) 없어요");
                    if (Directory.EnumerateFileSystemEntries(p).Any()) return Stale("폴더가 비어 있지 않아요");
                    Directory.Delete(p);
                    return ToolOutcome.Success($"폴더를 지웠어요: {p}");
                }));
            }));
            yield return new LambdaTool("rename", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path");
                var name = a.GetString("new_name");
                // new_name은 순수 파일 이름이어야 한다 — 경로 구분자·..·루트가 들어오면 rename이 곧 move가 된다.
                if (!IsBareName(name)) return ToolOutcome.Failure("invalid_name", "새 이름에는 폴더 경로를 넣을 수 없어요");
                var dst = Path.Combine(Path.GetDirectoryName(p) ?? P.Desktop, name.Trim());
                var g = Guard(P, p, dst); if (g != null) return g;
                if (File.Exists(p)) File.Move(p, dst); else if (Directory.Exists(p)) Directory.Move(p, dst); else return ToolOutcome.Failure("not_found", p);
                return ToolOutcome.Success($"renamed to {dst}")
                    .WithUndo($"이름 변경: {Path.GetFileName(p)} → {name.Trim()}", () => UndoDo(() => MoveBack(P, dst, p)));
            }), risk: a => RenameRisk(P, a.GetString("path"), a.GetString("new_name")));
            yield return new LambdaTool("copy", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var s = Need(P, a, "src"); var d = Need(P, a, "dst");
                var g = Guard(P, d); if (g != null) return g;
                bool existed = File.Exists(d) || Directory.Exists(d);
                if (File.Exists(s)) { Directory.CreateDirectory(Path.GetDirectoryName(d)); File.Copy(s, d, true); }
                else if (Directory.Exists(s)) CopyDir(s, d); else return ToolOutcome.Failure("not_found", s);
                var ok = ToolOutcome.Success($"copied to {d}");
                return existed ? ok : ok.WithUndo($"복사: {d}", () => Recycle(d, "복사본"));
            }), risk: a => DestWriteRisk(P, a.GetString("dst")));
            yield return new LambdaTool("move", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var s = Need(P, a, "src"); var d = Need(P, a, "dst");
                var g = Guard(P, s, d); if (g != null) return g;
                bool overwrote = File.Exists(d);
                if (File.Exists(s)) { Directory.CreateDirectory(Path.GetDirectoryName(d)); if (File.Exists(d)) File.Delete(d); File.Move(s, d); }
                else if (Directory.Exists(s)) Directory.Move(s, d); else return ToolOutcome.Failure("not_found", s);
                return ToolOutcome.Success($"moved to {d}")
                    .WithUndo($"이동: {s} → {d}" + (overwrote ? " (덮어쓴 파일은 복구 불가)" : ""), () => UndoDo(() => MoveBack(P, d, s)));
            }), risk: a => DestWriteRisk(P, a.GetString("dst")));
            yield return new LambdaTool("move_to_recycle_bin", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path"); var g = Guard(P, p); if (g != null) return g;
                if (!File.Exists(p) && !Directory.Exists(p)) return ToolOutcome.Failure("not_found", p);
                if (!Win32.MoveToRecycleBin(p)) return ToolOutcome.Failure("recycle_failed", p);
                return ToolOutcome.Success("recycled " + p).WithUndo($"휴지통: {p}", () => UndoDo(() => RecycleBinIndex.Restore(p)));
            }), risk: _ => JarvisRiskGroups.Recycle);
            yield return new LambdaTool("zip", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var dst = ZipTarget(P, a); var g = Guard(P, dst); if (g != null) return g;
                bool existed = File.Exists(dst);
                // 이미 있는 zip을 지우는 건 덮어쓰기다 — risk 델리게이트가 file_overwrite로 확인을 받은 뒤에만 여기 온다.
                if (existed) File.Delete(dst);
                int n = 0;
                using (var z = ZipFile.Open(dst, ZipArchiveMode.Create))
                {
                    foreach (var raw in a.GetStringList("paths"))
                    {
                        var p = P.Normalize(raw);
                        if (File.Exists(p)) { z.CreateEntryFromFile(p, Path.GetFileName(p)); n++; }
                        else if (Directory.Exists(p)) foreach (var f in Directory.EnumerateFiles(p, "*", SearchOption.AllDirectories)) { z.CreateEntryFromFile(f, Path.GetRelativePath(Path.GetDirectoryName(p), f).Replace('\\', '/')); n++; }
                    }
                }
                var ok = ToolOutcome.Success($"zipped {n} files → {dst}");
                return existed ? ok : ok.WithUndo($"압축: {dst}", () => Recycle(dst, "압축 파일"));
            }), risk: a => ZipTargetExists(P, a) ? JarvisRiskGroups.FileOverwrite : null);
            yield return new LambdaTool("unzip", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var src = Need(P, a, "src"); if (!File.Exists(src)) return ToolOutcome.Failure("not_found", src);
                var dst = UnzipTarget(P, a, src); var g = Guard(P, dst); if (g != null) return g;
                bool existed = Directory.Exists(dst);
                ZipFile.ExtractToDirectory(src, dst, true);
                var ok = ToolOutcome.Success("extracted to " + dst);
                return existed ? ok : ok.WithUndo($"압축 풀기: {dst}", () => Recycle(dst, "풀린 폴더"));
            }), risk: a => UnzipRisk(P, a));
            yield return new LambdaTool("recent_files", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var recent = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
                var items = new DirectoryInfo(recent).GetFiles("*.lnk").OrderByDescending(f => f.LastWriteTime).Take(Math.Max(1, Math.Min(50, a.GetInt("max", 20))));
                return ToolOutcome.Success(string.Join("\n", items.Select(f => $"{Path.GetFileNameWithoutExtension(f.Name)} ({f.LastWriteTime:MM-dd HH:mm})")));
            }));
        }

        /// <summary>도구 본문 실행 — IO·인자 예외(Need의 ArgumentException 포함)를 io_error 실패로 바꾼다.</summary>
        static ToolOutcome Outcome(Func<ToolOutcome> f) { try { return f(); } catch (Exception e) { return ToolOutcome.Failure("io_error", e.Message); } }
        /// <summary>Outcome을 Task로 감싼 것 — 파일 IO는 동기지만 도구는 스레드풀에서 돌므로 완료된 Task로 돌려준다.</summary>
        static Task<ToolOutcome> Do(Func<ToolOutcome> f) => Task.FromResult(Outcome(f));

        // ── 되돌리기 헬퍼(스펙 2026-09-11 §3.3) ─────────────────────────────
        /// <summary>되돌리기 전제(파일이 자비스가 남긴 그대로)가 깨졌을 때의 실패 — undo_stale 코드.</summary>
        static ToolOutcome Stale(string why) => ToolOutcome.Failure("undo_stale", "그 뒤에 바뀌어서 되돌릴 수 없어요: " + why);
        /// <summary>Do와 같다 — 역연산 람다임을 읽는 자리에서 드러내려는 이름일 뿐이다.</summary>
        static Task<ToolOutcome> UndoDo(Func<ToolOutcome> f) => Task.FromResult(Outcome(f));

        /// <summary>바이트 배열 완전 일치(덮어쓰기 되돌리기 전제 검사).</summary>
        static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        /// <summary>스트림 꼬리가 tail과 같은가(append 되돌리기 전제). 위치는 호출자가 신경 쓰지 않아도 된다.</summary>
        static bool TailEquals(FileStream fs, byte[] tail)
        {
            if (fs.Length < tail.Length) return false;
            var buf = new byte[tail.Length];
            fs.Position = fs.Length - tail.Length;
            int read = 0;
            while (read < buf.Length) { int n = fs.Read(buf, read, buf.Length - read); if (n <= 0) break; read += n; }
            return read == buf.Length && BytesEqual(buf, tail);
        }

        /// <summary>되돌리기가 지우는 건 언제나 휴지통으로 — 되돌리기가 새로운 되돌릴 수 없는 작업이 되면 안 된다.
        /// (휴지통이 없는 드라이브(네트워크·이동식)에서는 SHFileOperation이 영구 삭제하므로, 지우는 대상이
        /// 자비스가 이번 세션에 만든 파일뿐이라는 점에 기대어 허용한다.)</summary>
        static Task<ToolOutcome> Recycle(string p, string what) => UndoDo(() =>
        {
            if (!File.Exists(p) && !Directory.Exists(p)) return Stale($"{what}이(가) 이미 없어요: {p}");
            return Win32.MoveToRecycleBin(p) ? ToolOutcome.Success($"{what}을(를) 휴지통으로 보냈어요: {p}") : ToolOutcome.Failure("recycle_failed", p);
        });

        /// <summary>rename·move 역연산 — from이 그대로 있고 to 자리가 비어 있을 때만.</summary>
        static ToolOutcome MoveBack(JarvisPaths P, string from, string to)
        {
            if (!File.Exists(from) && !Directory.Exists(from)) return Stale($"{from}이(가) 없어요");
            if (File.Exists(to) || Directory.Exists(to)) return Stale($"{to}에 이미 다른 파일이 있어요");
            var g = Guard(P, from, to); if (g != null) return g;
            Directory.CreateDirectory(Path.GetDirectoryName(to) ?? P.Desktop);
            if (File.Exists(from)) File.Move(from, to); else Directory.Move(from, to);
            return ToolOutcome.Success($"되돌렸어요: {to}");
        }
        /// <summary>필수 경로 인자를 정규화해 돌려준다. 없으면 ArgumentException — Outcome이 io_error로 바꾼다.</summary>
        static string Need(JarvisPaths P, ToolArgs a, string key) => P.Normalize(a.GetString(key)) ?? throw new ArgumentException("missing " + key);

        /// <summary>대상 존재 여부(위험 판정용). 정규화·조회 실패는 true로 — 확인을 건너뛰는 것보다 한 번 더 묻는 편이 낫다.</summary>
        static bool Exists(JarvisPaths P, string raw) { try { var p = P.Normalize(raw); return p != null && (File.Exists(p) || Directory.Exists(p)); } catch { return true; } }

        /// <summary>시스템 폴더(Windows·Program Files·ProgramData\Microsoft) 쓰기·삭제 차단. 걸리면 Failure, 아니면 null.</summary>
        static ToolOutcome Guard(JarvisPaths P, params string[] paths)
        {
            foreach (var p in paths)
                if (p != null && P.IsProtected(p))
                    return ToolOutcome.Failure("protected_path", "시스템 폴더는 자비스가 건드리지 않아요");
            return null;
        }

        /// <summary>rename의 new_name 검사 — 경로 구분자·상위 이동·루트 경로를 거부한다.</summary>
        static bool IsBareName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            var n = name.Trim();
            if (n.IndexOf('\\') >= 0 || n.IndexOf('/') >= 0) return false;
            if (n.Contains("..")) return false;
            if (n == "." ) return false;
            try { if (Path.IsPathRooted(n)) return false; } catch (Exception) { return false; }
            return n.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
        }

        /// <summary>
        /// open_with의 위험 판정 — 셸 호스트·바로가기를 앱으로 지정했거나 실행 파일을 열면 run_powershell과 같은 그룹.
        /// open_with는 앱에 경로를 인자로 붙여 실행하므로 셸 호스트를 고르면 그대로 임의 명령 실행이 된다.
        /// </summary>
        static string OpenWithRisk(JarvisPaths P, ToolArgs a)
        {
            var raw = a.GetString("app");
            var app = AppAliases.ResolveTarget(raw, P, false);   // 위험 판정은 시작 메뉴를 훑지 않는다
            if (AppAliases.IsShellHost(app) || AppAliases.IsShellHost(raw) || AppAliases.IsScriptFile(app)
                || AppAliases.IsShortcut(app) || AppAliases.IsShortcut(raw))
                return JarvisRiskGroups.Powershell;
            // 어떤 앱으로 열든 대상이 문서·미디어 허용 목록 밖이면 확인(open_path와 같은 규칙, 부록 S4 ③) —
            // "탐색기로 evil.exe 열기"처럼 open_with의 인자가 곧 실행이 되는 경우를 거부 목록 대신 허용 목록으로 막는다.
            return OpenRisk(P, a.GetString("path"));
        }

        /// <summary>
        /// 열기 계열(open_path·open_with·play_file) 위험 판정 — 정규화한 경로가 문서·미디어·폴더가 아니면 확인(부록 S4 ③).
        /// 정규화 전 원문이 아니라 실행과 같은 정규화 경로를 본다(검증 새-1). 정규화 실패는 원문 확장자로 판정한다.
        /// </summary>
        static string OpenRisk(JarvisPaths P, string rawPath)
        {
            string p;
            try { p = P.Normalize(rawPath) ?? rawPath; } catch (Exception) { p = rawPath; }
            return AppAliases.OpenNeedsConfirm(p) ? JarvisRiskGroups.Powershell : null;
        }

        /// <summary>
        /// write_text_file 위험 판정(부록 S4 ②) — 실행·스크립트 파일을 만들거나 덧붙이면(append 무관) 확인,
        /// 민감 위치(시작프로그램·앱 데이터·설정 파일)에 쓰면 확인, 그 밖에는 기존 규칙(새 파일 아님 + 이미 있음 = 덮어쓰기).
        /// </summary>
        static string WriteRisk(JarvisPaths P, string rawPath, bool append)
        {
            var sc = SensitiveOrCode(P, rawPath);
            if (sc != null) return sc;
            return !append && Exists(P, rawPath) ? JarvisRiskGroups.FileOverwrite : null;
        }

        /// <summary>rename 위험 판정 — 새 이름이 실행·스크립트 확장자이거나 대상이 민감 위치면 확인(부록 S4 ②). 그 밖은 확인 없음(기존).</summary>
        static string RenameRisk(JarvisPaths P, string rawPath, string newName)
        {
            // 새 이름을 현재 폴더에 붙여 대상 경로를 만든 뒤 판정한다(실행이 만들 실제 경로와 같게).
            string dst = null;
            try { var src = P.Normalize(rawPath); if (src != null && !string.IsNullOrWhiteSpace(newName)) dst = Path.Combine(Path.GetDirectoryName(src) ?? P.Desktop, newName.Trim()); }
            catch (Exception) { dst = newName; }
            return SensitiveOrCode(P, dst ?? newName);
        }

        /// <summary>copy·move의 dst 위험 판정 — 실행·스크립트 파일을 만들거나 민감 위치로 옮기면 확인, 그 밖은 기존 덮어쓰기 규칙(부록 S4 ②).</summary>
        static string DestWriteRisk(JarvisPaths P, string rawDst)
        {
            var sc = SensitiveOrCode(P, rawDst);
            if (sc != null) return sc;
            return Exists(P, rawDst) ? JarvisRiskGroups.FileOverwrite : null;
        }

        /// <summary>unzip 위험 판정 — 푸는 폴더가 민감 위치면 확인(압축 안에 실행 파일이 섞여 있을 수 있다), 아니면 기존 덮어쓰기 규칙(부록 S4 ②).</summary>
        static string UnzipRisk(JarvisPaths P, ToolArgs a)
        {
            try
            {
                var src = P.Normalize(a.GetString("src"));
                if (src != null)
                {
                    var dst = UnzipTarget(P, a, src);
                    if (dst != null && P.IsSensitiveWriteTarget(dst)) return JarvisRiskGroups.Powershell;
                }
            }
            catch (Exception) { return JarvisRiskGroups.Powershell; }   // 판정 실패는 한 번 더 묻는 쪽
            return UnzipTargetNotEmpty(P, a) ? JarvisRiskGroups.FileOverwrite : null;
        }

        /// <summary>대상이 실행·스크립트 확장자이거나 민감 위치면 powershell 그룹(항상 확인), 아니면 null. 정규화 실패는 원문으로 본다(부록 S4).</summary>
        static string SensitiveOrCode(JarvisPaths P, string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath)) return null;
            string p;
            try { p = P.Normalize(rawPath) ?? rawPath; } catch (Exception) { p = rawPath; }
            if (AppAliases.IsCodeOrExecFile(p)) return JarvisRiskGroups.Powershell;
            try { if (P.IsSensitiveWriteTarget(p)) return JarvisRiskGroups.Powershell; } catch (Exception) { return JarvisRiskGroups.Powershell; }
            return null;
        }

        /// <summary>zip이 실제로 만들 파일 경로(.zip 보정 포함) — 실행과 위험 판정이 같은 결론을 보도록 한 곳에서 만든다.</summary>
        static string ZipTarget(JarvisPaths P, ToolArgs a)
        {
            var dst = P.Normalize(a.GetString("dst")) ?? throw new ArgumentException("missing dst");
            return dst.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ? dst : dst + ".zip";
        }

        /// <summary>zip의 위험 판정 — 만들 파일이 이미 있으면 덮어쓰기 확인. 판정 실패는 true(한 번 더 묻는 쪽).</summary>
        static bool ZipTargetExists(JarvisPaths P, ToolArgs a)
        {
            try { return File.Exists(ZipTarget(P, a)); } catch (Exception) { return true; }
        }

        /// <summary>unzip이 풀어놓을 폴더 — dst가 없으면 zip 이름의 형제 폴더.</summary>
        static string UnzipTarget(JarvisPaths P, ToolArgs a, string src)
            => a.Has("dst") ? P.Normalize(a.GetString("dst"))
                            : Path.Combine(Path.GetDirectoryName(src) ?? P.Desktop, Path.GetFileNameWithoutExtension(src));

        /// <summary>풀 폴더가 이미 있고 비어 있지 않으면 덮어쓰기 확인 — ExtractToDirectory(overwrite:true)가 파일을 갈아치운다.</summary>
        static bool UnzipTargetNotEmpty(JarvisPaths P, ToolArgs a)
        {
            try
            {
                var src = P.Normalize(a.GetString("src"));
                if (src == null) return false;
                var dst = UnzipTarget(P, a, src);
                if (dst == null || !Directory.Exists(dst)) return false;
                return Directory.EnumerateFileSystemEntries(dst).Any();
            }
            catch (Exception) { return true; }
        }

        /// <summary>바이트 수를 B/KB/MB/GB 문자열로(목록·정보 표시용).</summary>
        public static string Size(long b) => b < 1024 ? b + " B" : b < 1048576 ? (b / 1024.0).ToString("0.#") + " KB" : b < 1073741824 ? (b / 1048576.0).ToString("0.#") + " MB" : (b / 1073741824.0).ToString("0.##") + " GB";

        /// <summary>하위 폴더 접근 거부 등으로 열거 중 예외가 나도 멈추지 않도록 한 폴더씩 목록을 미리 뽑아 순회한다.</summary>
        static IEnumerable<string> SafeEnumerate(string root, string pat)
        {
            var stack = new Stack<string>(); stack.Push(root);
            while (stack.Count > 0)
            {
                var d = stack.Pop();
                List<string> files = null, dirs = null;
                try { files = Directory.EnumerateFiles(d, pat).ToList(); dirs = Directory.EnumerateDirectories(d).ToList(); } catch { }
                if (files != null) foreach (var f in files) yield return f;
                if (dirs != null) foreach (var s in dirs) stack.Push(s);
            }
        }

        /// <summary>폴더 재귀 복사(같은 이름 파일은 덮어쓴다) — copy 도구의 폴더 분기.</summary>
        static void CopyDir(string s, string d)
        {
            Directory.CreateDirectory(d);
            foreach (var f in Directory.GetFiles(s)) File.Copy(f, Path.Combine(d, Path.GetFileName(f)), true);
            foreach (var sub in Directory.GetDirectories(s)) CopyDir(sub, Path.Combine(d, Path.GetFileName(sub)));
        }
    }
}
