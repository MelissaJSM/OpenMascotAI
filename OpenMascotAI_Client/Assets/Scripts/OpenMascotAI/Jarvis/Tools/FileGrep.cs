// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/FileGrep.cs
// search_in_files 도구의 본체(내용 grep) — FileTools.Create가 등록하고 스레드풀에서 부른다. 확인창 없음(읽기 전용).
// FileIndex가 준비돼 있으면 색인 후보만 열고, 아니면 바탕화면·문서·다운로드를 직접 걷는다. 시간·개수 상한은 결과 마지막 줄에 알린다.
// 클라우드 전용(OneDrive 온라인 전용 등) 파일은 열지 않는다 — 열면 내려받기가 시작된다(D31).
// EN: Content grep behind search_in_files: streams files line by line, prefers FileIndex candidates over a
//     directory walk, and reports time/count limits explicitly instead of truncating silently. Cloud-only
//     placeholders (offline / recall-on-access) are skipped so a search never triggers downloads.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// search_in_files의 알맹이 — 이름이 아니라 "내용"으로 파일을 찾는 grep(FileTools.Create가 등록한다).
    /// 통째로 읽지 않고 한 줄씩 흘려 읽으며, 시간·개수 상한에 걸리면 말없이 자르지 않고 마지막 줄에 그 사실을 적는다.
    /// </summary>
    public static class FileGrep
    {
        /// <summary>pattern을 안 주면 훑을 확장자 — 바이너리를 열어보느라 시간을 버리지 않도록 텍스트 계열만.</summary>
        public const string DefaultPattern = "*.txt;*.md;*.log;*.csv;*.json;*.xml;*.ini;*.yml;*.yaml;*.cs;*.py;*.js;*.ts;*.html;*.css;*.bat;*.ps1";
        public const long MaxFileBytes = 5L * 1024 * 1024;   // 이보다 큰 파일은 건너뛴다(로그 한 개에 예산을 다 쓰지 않도록)
        /// <summary>한 번의 검색에서 실제로 여는 파일 수 상한(이름 필터 탈락은 세지 않는다).</summary>
        public const int MaxFilesScanned = 20000;
        /// <summary>검색 시간 예산(ms) — 도구 타임아웃(기본 30s)보다 넉넉히 짧게 잡아 결과를 돌려줄 여유를 남긴다.</summary>
        public const int TimeBudgetMs = 8000;
        /// <summary>결과 한 줄에 적는 본문 길이 상한 — 긴 로그 줄이 응답을 삼키지 않게.</summary>
        public const int MaxLineChars = 120;
        /// <summary>일치 없음 안내(테스트가 문구를 대조한다).</summary>
        public const string NoMatchMessage = "(내용이 일치하는 파일이 없어요)";
        /// <summary>시간·개수 상한에 걸려 중단했을 때 결과 끝에 붙이는 안내.</summary>
        public const string LimitMessage = "(시간/개수 제한으로 여기까지만 훑었어요 — 폴더를 좁혀서 다시 시도해 보세요)";

        /// <summary>기본 상한(TimeBudgetMs·MaxFilesScanned)으로 검색 — search_in_files 도구가 부르는 진입점.</summary>
        public static ToolOutcome Search(JarvisPaths P, ToolArgs a, CancellationToken ct)
            => Search(P, a, ct, TimeBudgetMs, MaxFilesScanned);

        /// <summary>상한을 인자로 받는 본체 — 테스트가 8초를 기다리지 않도록 열어 둔다.</summary>
        public static ToolOutcome Search(JarvisPaths P, ToolArgs a, CancellationToken ct, int budgetMs, int fileCap)
        {
            var query = (a.GetString("query") ?? "").Trim();
            if (query.Length == 0) return ToolOutcome.Failure("bad_arg", "파일 안에서 무엇을 찾을지 알려주세요");
            int max = Math.Max(1, Math.Min(50, a.GetInt("max", 20)));
            var globs = Globs(a.GetString("pattern", DefaultPattern));
            // 기본 검색 범위는 find_files와 같다 — 바탕화면·문서·다운로드.
            var roots = a.Has("root") ? new[] { P.Normalize(a.GetString("root")) }
                                      : new[] { P.KnownFolder("desktop"), P.KnownFolder("documents"), P.KnownFolder("downloads") };
            var sw = Stopwatch.StartNew();
            var sb = new StringBuilder();
            int hits = 0, scanned = 0; bool stopped = false;
            // 색인 후보 경로(2026-08-28) — 폴더 워크 없이 색인이 아는 파일만 내용을 읽는다.
            // 범위는 색인 루트 전체(find_files와 동일하게 넓어짐). 파일 개수 상한은 "실제로 연 파일"
            // 기준 — 후보 나열은 공짜이므로 이름 필터 탈락을 세지 않는다. 미준비·색인 밖 root·색인
            // 꺼짐이면 null이 와 기존 워크 폴백.
            var indexed = FileIndex.CandidateFiles(
                a.Has("root") ? P.Normalize(a.GetString("root")) : null,
                name => MatchesAny(name, globs), fileCap);
            if (indexed != null)
            {
                foreach (var file in indexed)
                {
                    if (ct.IsCancellationRequested || sw.ElapsedMilliseconds > budgetMs || scanned >= fileCap) { stopped = true; break; }
                    scanned++;
                    // find_files와 같은 절대 경로를 그대로 적는다 — 모델이 결과를 바로 read_text_file·open_path에 넘길 수 있게.
                    hits += ScanFile(file, query, Full(file), max - hits, sb, ct);
                    if (hits >= max) break;
                }
            }
            else foreach (var root in roots)
            {
                if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root)) continue;
                foreach (var file in SafeWalk(root))
                {
                    if (ct.IsCancellationRequested || sw.ElapsedMilliseconds > budgetMs || scanned >= fileCap) { stopped = true; break; }
                    scanned++;
                    if (!MatchesAny(Path.GetFileName(file), globs)) continue;
                    // find_files와 같은 절대 경로를 그대로 적는다 — 모델이 결과를 바로 read_text_file·open_path에 넘길 수 있게.
                    hits += ScanFile(file, query, Full(file), max - hits, sb, ct);
                    if (hits >= max) break;
                }
                if (stopped || hits >= max) break;
            }

            var text = sb.ToString().TrimEnd();
            if (text.Length == 0) text = NoMatchMessage;
            if (stopped) text += "\n" + LimitMessage;
            return ToolOutcome.Success(text);
        }

        /// <summary>FILE_ATTRIBUTE_OFFLINE — 내용이 이 PC에 없다.</summary>
        const uint AttrOffline = 0x1000;
        /// <summary>FILE_ATTRIBUTE_RECALL_ON_OPEN — 열면 원격에서 가져온다.</summary>
        const uint AttrRecallOnOpen = 0x40000;
        /// <summary>FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS — 읽으면 원격에서 내려받는다(OneDrive 온라인 전용 파일).</summary>
        const uint AttrRecallOnDataAccess = 0x400000;

        /// <summary>
        /// 클라우드 전용(내용이 이 PC에 없는) 파일인가 — OFFLINE·RECALL_ON_OPEN·RECALL_ON_DATA_ACCESS 중 하나라도 있으면 true.
        /// 이런 파일을 열면 OneDrive가 내려받기 시작해 검색 한 번에 수백 MB를 받아 올 수 있다(D31). 특성을 못 읽었으면(0xFFFFFFFF) false.
        /// </summary>
        public static bool IsCloudPlaceholder(uint attributes)
        {
            if (attributes == OpenMascotAI.Native.Win32.InvalidFileAttributes) return false;
            return (attributes & (AttrOffline | AttrRecallOnOpen | AttrRecallOnDataAccess)) != 0;
        }

        /// <summary>파일 특성 비트 — Win32에서 그대로 읽고(BCL FileAttributes에는 RECALL_* 비트가 없다), 실패하면 FileInfo 값으로 폴백.</summary>
        static uint AttributesOf(FileInfo fi)
        {
            uint raw = OpenMascotAI.Native.Win32.FileAttributesOf(fi.FullName);
            if (raw != OpenMascotAI.Native.Win32.InvalidFileAttributes) return raw;
            try { return (uint)fi.Attributes; } catch (Exception) { return OpenMascotAI.Native.Win32.InvalidFileAttributes; }
        }

        /// <summary>파일 하나를 줄 단위로 훑어 sb에 적고, 적은 줄 수를 돌려준다. 파일별 오류는 삼킨다(한 파일 때문에 검색 전체가 죽지 않도록).</summary>
        static int ScanFile(string path, string query, string display, int remaining, StringBuilder sb, CancellationToken ct)
        {
            if (remaining <= 0) return 0;
            int added = 0;
            try
            {
                var fi = new FileInfo(path);
                if (!fi.Exists || fi.Length > MaxFileBytes) return 0;
                if (IsCloudPlaceholder(AttributesOf(fi))) return 0;   // 온라인 전용 파일 — 열면 OneDrive가 내려받는다(D31)
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (LooksBinary(fs)) return 0;   // 앞 4KB에 0x00이 있으면 텍스트가 아니다 — 깨진 글자를 뱉지 않는다
                    fs.Position = 0;
                    using (var sr = new StreamReader(fs, Encoding.UTF8, true))
                    {
                        string line; int no = 0;
                        while (added < remaining && (line = sr.ReadLine()) != null)
                        {
                            no++;
                            if (ct.IsCancellationRequested) break;
                            if (line.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                            sb.Append(display).Append(':').Append(no).Append(": ").AppendLine(Shorten(line));
                            added++;
                        }
                    }
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (PathTooLongException) { }
            catch (IOException) { }
            catch (NotSupportedException) { }
            catch (ArgumentException) { }
            return added;
        }

        /// <summary>앞 4KB에 NUL 바이트가 있으면 바이너리로 본다. 스트림 위치를 옮기므로 호출자가 되돌린다.</summary>
        static bool LooksBinary(Stream fs)
        {
            var buf = new byte[4096];
            int n = fs.Read(buf, 0, buf.Length);
            for (int i = 0; i < n; i++) if (buf[i] == 0) return true;
            return false;
        }

        /// <summary>결과 줄을 MaxLineChars로 자르고 말줄임표를 붙인다.</summary>
        static string Shorten(string line)
        {
            var t = (line ?? "").Trim();
            return t.Length <= MaxLineChars ? t : t.Substring(0, MaxLineChars - 1) + "…";
        }

        /// <summary>결과에 적을 경로 — 항상 절대 경로여야 후속 도구가 그대로 다시 쓸 수 있다(길어도 자르지 않는다).</summary>
        static string Full(string file)
        {
            try { return Path.GetFullPath(file); } catch (Exception) { return file; }
        }

        /// <summary>"*.md;*.txt"·"보고서" 같은 이름 필터를 정규식으로 — 와일드카드가 없으면 find_files처럼 *…*로 감싼다.</summary>
        static List<Regex> Globs(string pattern)
        {
            var list = new List<Regex>();
            foreach (var raw in (pattern ?? "").Split(';', ',', '|'))
            {
                var g = raw.Trim();
                if (g.Length == 0) continue;
                if (!g.Contains("*") && !g.Contains("?")) g = "*" + g + "*";
                var rx = "^" + Regex.Escape(g).Replace("\\*", ".*").Replace("\\?", ".") + "$";
                try { list.Add(new Regex(rx, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)); } catch (ArgumentException) { }
            }
            if (list.Count == 0) list.Add(new Regex(".*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
            return list;
        }

        /// <summary>파일 이름이 글롭 중 하나라도 맞는가.</summary>
        static bool MatchesAny(string name, List<Regex> globs)
        {
            foreach (var g in globs) if (g.IsMatch(name ?? "")) return true;
            return false;
        }

        /// <summary>접근 거부·긴 경로로 한 폴더가 막혀도 검색 전체가 멈추지 않도록 스택으로 직접 내려간다(FileTools.SafeEnumerate와 같은 규칙).</summary>
        static IEnumerable<string> SafeWalk(string root)
        {
            var stack = new Stack<string>(); stack.Push(root);
            while (stack.Count > 0)
            {
                var d = stack.Pop();
                List<string> files = null, dirs = null;
                try { files = new List<string>(Directory.EnumerateFiles(d)); dirs = new List<string>(Directory.EnumerateDirectories(d)); }
                catch (UnauthorizedAccessException) { }
                catch (PathTooLongException) { }
                catch (IOException) { }
                catch (ArgumentException) { }
                if (files != null) foreach (var f in files) yield return f;
                if (dirs != null) foreach (var s in dirs) stack.Push(s);
            }
        }
    }
}
