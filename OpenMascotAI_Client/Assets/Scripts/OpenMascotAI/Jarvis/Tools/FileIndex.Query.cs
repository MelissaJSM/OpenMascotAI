// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/FileIndex.Query.cs
// FileIndex(partial)의 검색 조각 — Search(find_files)·CandidateFiles(search_in_files)·패턴 매처·id 테이블 조회(경로 조립·id 해석).
// 상태·기동은 FileIndex.cs, 구축·감시·캐시는 FileIndex.Scan.cs. *Locked 메서드는 Lock 안에서만 부른다.
// EN: Query half of FileIndex: name/path search used by find_files, candidate enumeration for search_in_files,
//     the glob-to-matcher builder, and read-only id-table helpers (path reconstruction, path→id lookup).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis.Tools
{
    // FileIndex — 검색·랭킹·포맷 (FileIndex.cs 분할)
    public static partial class FileIndex
    {
        // ── 검색 ────────────────────────────────────────────────────────────
        /// <summary>
        /// 색인 검색 — 준비 전이거나 rootFilter가 색인 밖이면 null(호출자가 실시간 열거로 폴백).
        /// 패턴은 find_files와 동일(*·?, 와일드카드 없으면 부분 일치), '\'가 들면 전체 경로 매칭
        /// (경로 매칭은 항목마다 경로를 조립하므로 이름 매칭보다 느리다 — 드문 사용을 전제).
        /// 결과는 경로 정렬(결정적), 폴더는 "[dir] " 프리픽스.
        /// </summary>
        public static List<string> Search(string pattern, int max, string rootFilter = null)
        {
            if (string.IsNullOrWhiteSpace(pattern) || max <= 0) return null;
            bool fullPath = pattern.IndexOf('\\') >= 0;
            var matcher = BuildMatcher(pattern);
            var picked = new List<KeyValuePair<string, bool>>();
            lock (Lock)
            {
                if (!_ready) return null;
                int rootId = -1;
                if (rootFilter != null && (rootId = ResolveIdLocked(rootFilter)) < 0) return null;
                for (int i = 0; i < _names.Count; i++)
                {
                    var name = _names[i];
                    if (name == null) continue;      // 툼스톤
                    if (_parents[i] < 0) continue;   // 루트 자체 — 이름 칸에 전체 경로가 들어 있어 이름 매칭이 오탐한다
                    if (rootId >= 0 && !IsDescendantLocked(i, rootId)) continue;
                    if (!fullPath)
                    {
                        if (!matcher(name)) continue;
                        picked.Add(new KeyValuePair<string, bool>(BuildPathLocked(i), _dirs[i]));
                    }
                    else
                    {
                        var p = BuildPathLocked(i);
                        if (!matcher(p)) continue;
                        picked.Add(new KeyValuePair<string, bool>(p, _dirs[i]));
                    }
                    if (picked.Count >= 5000) break;   // 정렬 비용 상한 — 이 위는 어차피 max로 잘린다
                }
            }
            picked.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
            var outLines = new List<string>(Math.Min(max, picked.Count));
            foreach (var kv in picked)
            {
                outLines.Add(kv.Value ? "[dir] " + kv.Key : kv.Key);
                if (outLines.Count >= max) break;
            }
            return outLines;
        }

        /// <summary>
        /// 내용 검색(search_in_files)의 후보 파일 열거 — 이름 필터를 색인 안에서 적용하고
        /// 통과한 것만 경로를 조립해 최대 maxPaths개 돌려준다(경로 정렬 — 예산에 걸려도 훑는
        /// 순서가 결정적이게). 준비 전이거나 rootFilter가 색인 밖이면 null(호출자 폴백).
        /// </summary>
        public static List<string> CandidateFiles(string rootFilter, Func<string, bool> nameFilter, int maxPaths)
        {
            if (nameFilter == null || maxPaths <= 0) return null;
            var picked = new List<string>();
            lock (Lock)
            {
                if (!_ready) return null;
                int rootId = -1;
                if (rootFilter != null && (rootId = ResolveIdLocked(rootFilter)) < 0) return null;
                for (int i = 0; i < _names.Count; i++)
                {
                    var name = _names[i];
                    if (name == null || _dirs[i]) continue;   // 파일만
                    if (rootId >= 0 && !IsDescendantLocked(i, rootId)) continue;
                    if (!nameFilter(name)) continue;
                    picked.Add(BuildPathLocked(i));
                    if (picked.Count >= maxPaths) break;
                }
            }
            picked.Sort(StringComparer.OrdinalIgnoreCase);
            return picked;
        }

        /// <summary>패턴 → 매처(순수). '\' 포함이면 전체 경로, 아니면 이름을 넣어 부른다.</summary>
        public static Func<string, bool> BuildMatcher(string pattern)
        {
            bool fullPath = pattern.IndexOf('\\') >= 0;
            bool hasWild = pattern.IndexOf('*') >= 0 || pattern.IndexOf('?') >= 0;
            if (!hasWild)
            {
                var needle = pattern.Trim();
                return s => Target(s, fullPath).IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
            }
            var trimmed = pattern.Trim();
            // "*q*" 순수 부분 일치는 정규식 없이 (대량 항목 × 정규식 비용 절감)
            if (trimmed.Length > 2 && trimmed[0] == '*' && trimmed[trimmed.Length - 1] == '*'
                && trimmed.IndexOf('*', 1) == trimmed.Length - 1 && trimmed.IndexOf('?') < 0)
            {
                var mid = trimmed.Substring(1, trimmed.Length - 2);
                return s => Target(s, fullPath).IndexOf(mid, StringComparison.OrdinalIgnoreCase) >= 0;
            }
            var rx = new Regex("^" + Regex.Escape(trimmed).Replace(@"\*", ".*").Replace(@"\?", ".") + "$",
                               RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return s => rx.IsMatch(Target(s, fullPath));
        }

        /// <summary>매처가 비교할 문자열 — 전체 경로 모드면 그대로, 아니면 마지막 '\' 뒤의 이름만.</summary>
        static string Target(string s, bool fullPath)
        {
            if (fullPath) return s;
            int cut = s.LastIndexOf('\\');
            return cut >= 0 ? s.Substring(cut + 1) : s;
        }

        /// <summary>path가 root 자신 또는 그 하위인가 — "C:\A\DocsEvil"이 "C:\A\Docs"에 걸리지 않게 경계까지 본다(순수).</summary>
        public static bool IsUnderRoot(string path, string root)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(root)) return false;
            var p = path.TrimEnd('\\'); var r = root.TrimEnd('\\');
            if (p.Length == r.Length) return string.Equals(p, r, StringComparison.OrdinalIgnoreCase);
            return p.Length > r.Length && p[r.Length] == '\\'
                   && p.StartsWith(r, StringComparison.OrdinalIgnoreCase);
        }

        // ── id 테이블 조작(조회) ─────────────────────────────────────────────
        /// <summary>항목 id → 전체 경로. 부모 사슬을 루트까지 올라가 이름을 이어 붙인다(항목마다 O(깊이)).</summary>
        static string BuildPathLocked(int id)
        {
            // 루트 이름이 전체 경로 — 위로 걸어 올라가며 이름을 모아 합친다
            var segs = new List<string>(12);
            for (int i = id; i >= 0; i = _parents[i]) segs.Add(_names[i]);
            var path = segs[segs.Count - 1];
            for (int k = segs.Count - 2; k >= 0; k--) path = Path.Combine(path, segs[k]);
            return path;
        }

        /// <summary>id가 ancestor 자신이거나 그 아래인가 — rootFilter 적용에 쓴다.</summary>
        static bool IsDescendantLocked(int id, int ancestor)
        {
            for (int i = id; i >= 0; i = _parents[i]) if (i == ancestor) return true;
            return false;
        }

        /// <summary>경로 → 항목 id(-1 = 색인에 없음). 루트 매칭 후 자식 맵으로 구간을 내려간다.</summary>
        static int ResolveIdLocked(string path)
        {
            int rootId = -1; string rootPath = null;
            foreach (var rid in _rootIds)
            {
                var rp = _names[rid];
                if (rp == null || !IsUnderRoot(path, rp)) continue;
                if (rootPath == null || rp.Length > rootPath.Length) { rootId = rid; rootPath = rp; }
            }
            if (rootId < 0) return -1;
            var p = path.TrimEnd('\\'); var r = rootPath.TrimEnd('\\');
            if (p.Length == r.Length) return rootId;
            int cur = rootId;
            foreach (var seg in p.Substring(r.Length + 1).Split('\\'))
            {
                if (seg.Length == 0) continue;
                if (!_children.TryGetValue(cur, out var kids) || !kids.TryGetValue(seg, out cur)) return -1;
            }
            return cur;
        }

    }
}
