using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using OpenMascotAI.Jarvis.Tools.Native;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 파일·폴더 도구(열기·목록·검색·정보·읽기/쓰기·이름 변경·복사/이동·휴지통·압축·최근 파일).
    /// 경로는 모두 JarvisPaths.Normalize를 거친다(별칭·상대경로·%ENV%).
    /// </summary>
    public static class FileTools
    {
        static readonly string[] TextExt = { ".txt", ".md", ".json", ".csv", ".log", ".xml", ".yaml", ".yml", ".ini", ".cfg", ".py", ".cs", ".js", ".ts", ".html", ".css", ".bat", ".ps1", ".sql" };

        public static IEnumerable<IJarvisTool> Create(JarvisPaths P)
        {
            yield return new LambdaTool("open_path", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path"); if (!File.Exists(p) && !Directory.Exists(p)) return ToolOutcome.Failure("not_found", p);
                return ShellLaunch.OpenDocument(p, h?.Settings, "opened " + p);
            }), risk: a => AppAliases.IsExecutableFile(a.GetString("path")) ? JarvisRiskGroups.Powershell : null);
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
                Directory.CreateDirectory(Path.GetDirectoryName(p) ?? P.Desktop);
                if (a.GetBool("append")) File.AppendAllText(p, a.GetString("text", "")); else File.WriteAllText(p, a.GetString("text", ""));
                return ToolOutcome.Success("written " + p);
            }), risk: a => !a.GetBool("append") && Exists(P, a.GetString("path")) ? JarvisRiskGroups.FileOverwrite : null);
            yield return new LambdaTool("create_folder", JarvisCategories.File, (a, h, ct) => Do(() => { var p = Need(P, a, "path"); Directory.CreateDirectory(p); return ToolOutcome.Success("created " + p); }));
            yield return new LambdaTool("rename", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path");
                var name = a.GetString("new_name");
                // new_name은 순수 파일 이름이어야 한다 — 경로 구분자·..·루트가 들어오면 rename이 곧 move가 된다.
                if (!IsBareName(name)) return ToolOutcome.Failure("invalid_name", "새 이름에는 폴더 경로를 넣을 수 없어요");
                var dst = Path.Combine(Path.GetDirectoryName(p) ?? P.Desktop, name.Trim());
                var g = Guard(P, p, dst); if (g != null) return g;
                if (File.Exists(p)) File.Move(p, dst); else if (Directory.Exists(p)) Directory.Move(p, dst); else return ToolOutcome.Failure("not_found", p);
                return ToolOutcome.Success($"renamed to {dst}");
            }));
            yield return new LambdaTool("copy", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var s = Need(P, a, "src"); var d = Need(P, a, "dst");
                var g = Guard(P, d); if (g != null) return g;
                if (File.Exists(s)) { Directory.CreateDirectory(Path.GetDirectoryName(d)); File.Copy(s, d, true); }
                else if (Directory.Exists(s)) CopyDir(s, d); else return ToolOutcome.Failure("not_found", s);
                return ToolOutcome.Success($"copied to {d}");
            }), risk: a => Exists(P, a.GetString("dst")) ? JarvisRiskGroups.FileOverwrite : null);
            yield return new LambdaTool("move", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var s = Need(P, a, "src"); var d = Need(P, a, "dst");
                var g = Guard(P, s, d); if (g != null) return g;
                if (File.Exists(s)) { Directory.CreateDirectory(Path.GetDirectoryName(d)); if (File.Exists(d)) File.Delete(d); File.Move(s, d); }
                else if (Directory.Exists(s)) Directory.Move(s, d); else return ToolOutcome.Failure("not_found", s);
                return ToolOutcome.Success($"moved to {d}");
            }), risk: a => Exists(P, a.GetString("dst")) ? JarvisRiskGroups.FileOverwrite : null);
            yield return new LambdaTool("move_to_recycle_bin", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path"); var g = Guard(P, p); if (g != null) return g;
                if (!File.Exists(p) && !Directory.Exists(p)) return ToolOutcome.Failure("not_found", p);
                return Win32.MoveToRecycleBin(p) ? ToolOutcome.Success("recycled " + p) : ToolOutcome.Failure("recycle_failed", p);
            }), risk: _ => JarvisRiskGroups.Recycle);
            yield return new LambdaTool("zip", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var dst = ZipTarget(P, a); var g = Guard(P, dst); if (g != null) return g;
                // 이미 있는 zip을 지우는 건 덮어쓰기다 — risk 델리게이트가 file_overwrite로 확인을 받은 뒤에만 여기 온다.
                if (File.Exists(dst)) File.Delete(dst);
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
                return ToolOutcome.Success($"zipped {n} files → {dst}");
            }), risk: a => ZipTargetExists(P, a) ? JarvisRiskGroups.FileOverwrite : null);
            yield return new LambdaTool("unzip", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var src = Need(P, a, "src"); if (!File.Exists(src)) return ToolOutcome.Failure("not_found", src);
                var dst = UnzipTarget(P, a, src); var g = Guard(P, dst); if (g != null) return g;
                ZipFile.ExtractToDirectory(src, dst, true); return ToolOutcome.Success("extracted to " + dst);
            }), risk: a => UnzipTargetNotEmpty(P, a) ? JarvisRiskGroups.FileOverwrite : null);
            yield return new LambdaTool("recent_files", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var recent = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
                var items = new DirectoryInfo(recent).GetFiles("*.lnk").OrderByDescending(f => f.LastWriteTime).Take(Math.Max(1, Math.Min(50, a.GetInt("max", 20))));
                return ToolOutcome.Success(string.Join("\n", items.Select(f => $"{Path.GetFileNameWithoutExtension(f.Name)} ({f.LastWriteTime:MM-dd HH:mm})")));
            }));
        }

        static ToolOutcome Outcome(Func<ToolOutcome> f) { try { return f(); } catch (Exception e) { return ToolOutcome.Failure("io_error", e.Message); } }
        static Task<ToolOutcome> Do(Func<ToolOutcome> f) => Task.FromResult(Outcome(f));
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
            // 어떤 앱으로 열든 대상이 실행 파일이면 코드가 돈다(open_path·play_file과 같은 규칙).
            // 탐색기도 여기에 걸린다 — open_with의 인자가 곧 path라 "탐색기로 evil.exe 열기"는 실행과 같다.
            if (AppAliases.IsExecutableFile(a.GetString("path"))) return JarvisRiskGroups.Powershell;
            return null;
        }

        /// <summary>zip이 실제로 만들 파일 경로(.zip 보정 포함) — 실행과 위험 판정이 같은 결론을 보도록 한 곳에서 만든다.</summary>
        static string ZipTarget(JarvisPaths P, ToolArgs a)
        {
            var dst = P.Normalize(a.GetString("dst")) ?? throw new ArgumentException("missing dst");
            return dst.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ? dst : dst + ".zip";
        }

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

        static void CopyDir(string s, string d)
        {
            Directory.CreateDirectory(d);
            foreach (var f in Directory.GetFiles(s)) File.Copy(f, Path.Combine(d, Path.GetFileName(f)), true);
            foreach (var sub in Directory.GetDirectories(s)) CopyDir(sub, Path.Combine(d, Path.GetFileName(sub)));
        }
    }
}
