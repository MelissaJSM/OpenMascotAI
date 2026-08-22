using System;
using System.Collections.Generic;
using System.Diagnostics;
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
                Process.Start(new ProcessStartInfo(p) { UseShellExecute = true }); return ToolOutcome.Success("opened " + p);
            }));
            yield return new LambdaTool("open_with", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path"); var app = AppAliases.Resolve(a.GetString("app")) ?? a.GetString("app");
                Process.Start(new ProcessStartInfo(app, "\"" + p + "\"") { UseShellExecute = true }); return ToolOutcome.Success($"opened {p} with {app}");
            }));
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
                var p = Need(P, a, "path"); Directory.CreateDirectory(Path.GetDirectoryName(p) ?? P.Desktop);
                if (a.GetBool("append")) File.AppendAllText(p, a.GetString("text", "")); else File.WriteAllText(p, a.GetString("text", ""));
                return ToolOutcome.Success("written " + p);
            }), risk: a => !a.GetBool("append") && Exists(P, a.GetString("path")) ? JarvisRiskGroups.FileOverwrite : null);
            yield return new LambdaTool("create_folder", JarvisCategories.File, (a, h, ct) => Do(() => { var p = Need(P, a, "path"); Directory.CreateDirectory(p); return ToolOutcome.Success("created " + p); }));
            yield return new LambdaTool("rename", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path"); var dst = Path.Combine(Path.GetDirectoryName(p), a.GetString("new_name"));
                if (File.Exists(p)) File.Move(p, dst); else if (Directory.Exists(p)) Directory.Move(p, dst); else return ToolOutcome.Failure("not_found", p);
                return ToolOutcome.Success($"renamed to {dst}");
            }));
            yield return new LambdaTool("copy", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var s = Need(P, a, "src"); var d = Need(P, a, "dst");
                if (File.Exists(s)) { Directory.CreateDirectory(Path.GetDirectoryName(d)); File.Copy(s, d, true); }
                else if (Directory.Exists(s)) CopyDir(s, d); else return ToolOutcome.Failure("not_found", s);
                return ToolOutcome.Success($"copied to {d}");
            }), risk: a => Exists(P, a.GetString("dst")) ? JarvisRiskGroups.FileOverwrite : null);
            yield return new LambdaTool("move", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var s = Need(P, a, "src"); var d = Need(P, a, "dst");
                if (File.Exists(s)) { Directory.CreateDirectory(Path.GetDirectoryName(d)); if (File.Exists(d)) File.Delete(d); File.Move(s, d); }
                else if (Directory.Exists(s)) Directory.Move(s, d); else return ToolOutcome.Failure("not_found", s);
                return ToolOutcome.Success($"moved to {d}");
            }), risk: a => Exists(P, a.GetString("dst")) ? JarvisRiskGroups.FileOverwrite : null);
            yield return new LambdaTool("move_to_recycle_bin", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var p = Need(P, a, "path"); if (!File.Exists(p) && !Directory.Exists(p)) return ToolOutcome.Failure("not_found", p);
                return Win32.MoveToRecycleBin(p) ? ToolOutcome.Success("recycled " + p) : ToolOutcome.Failure("recycle_failed", p);
            }), risk: _ => JarvisRiskGroups.Recycle);
            yield return new LambdaTool("zip", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var dst = Need(P, a, "dst"); if (!dst.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) dst += ".zip";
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
            }));
            yield return new LambdaTool("unzip", JarvisCategories.File, (a, h, ct) => Do(() =>
            {
                var src = Need(P, a, "src"); if (!File.Exists(src)) return ToolOutcome.Failure("not_found", src);
                var dst = a.Has("dst") ? P.Normalize(a.GetString("dst")) : Path.Combine(Path.GetDirectoryName(src), Path.GetFileNameWithoutExtension(src));
                ZipFile.ExtractToDirectory(src, dst, true); return ToolOutcome.Success("extracted to " + dst);
            }));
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
