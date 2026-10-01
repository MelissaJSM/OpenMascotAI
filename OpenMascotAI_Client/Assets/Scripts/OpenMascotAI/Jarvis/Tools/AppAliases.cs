// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/AppAliases.cs
// 앱 이름 해석표 — 한/영 별칭 → exe 이름·URI, 셸 호스트/스크립트/실행 파일 판정, launch_app이 실제로 실행할 대상(ResolveTarget) 확정.
// AppTools(launch_app·close_app 위험 판정)·FileTools(open_with)·ShellLaunch 게이트가 같은 함수를 타야 우회가 안 생긴다.
// 위험 판정은 디스패처가 메인스레드에서 동기 호출하므로 scanStartMenu=false 경로는 파일 열거를 하지 않는다.
// EN: Alias table and target-resolution rules shared by launch_app, open_with and the shell gate: alias → exe/URI,
//     shell-host/script/executable classification, Start-menu shortcut fallback, and fuzzy matching (AppNameMatch).
//     RiskGroup callers pass scanStartMenu=false because they run synchronously on the main thread.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;

using OpenMascotAI.Native;
namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>앱 별칭표(한/영) + 실행 대상 규칙. 별칭 → 실행 파일명/URI.</summary>
    public static class AppAliases
    {
        /// <summary>내장 별칭 → 실행 대상(exe 파일명 또는 URI 스킴). 대소문자 무시. 사용자 별칭(UserAliases)이 이 표보다 우선한다.</summary>
        static readonly Dictionary<string, string> Map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["메모장"] = "notepad.exe", ["notepad"] = "notepad.exe",
            ["계산기"] = "calc.exe", ["calc"] = "calc.exe", ["calculator"] = "calc.exe",
            ["그림판"] = "mspaint.exe", ["paint"] = "mspaint.exe",
            ["탐색기"] = "explorer.exe", ["파일 탐색기"] = "explorer.exe", ["explorer"] = "explorer.exe",
            ["설정"] = "ms-settings:", ["settings"] = "ms-settings:",
            ["작업 관리자"] = "taskmgr.exe", ["작업관리자"] = "taskmgr.exe", ["taskmgr"] = "taskmgr.exe", ["task manager"] = "taskmgr.exe",
            ["터미널"] = "wt.exe", ["terminal"] = "wt.exe", ["윈도우 터미널"] = "wt.exe",
            ["cmd"] = "cmd.exe", ["명령 프롬프트"] = "cmd.exe", ["powershell"] = "powershell.exe", ["파워셸"] = "powershell.exe",
            ["크롬"] = "chrome.exe", ["chrome"] = "chrome.exe", ["구글 크롬"] = "chrome.exe",
            ["엣지"] = "msedge.exe", ["edge"] = "msedge.exe", ["브라우저"] = "https://", ["browser"] = "https://",
            ["카카오톡"] = "KakaoTalk.exe", ["카톡"] = "KakaoTalk.exe", ["kakaotalk"] = "KakaoTalk.exe",
            ["디스코드"] = "Discord.exe", ["discord"] = "Discord.exe",
            ["스팀"] = "steam.exe", ["steam"] = "steam.exe",
            ["스포티파이"] = "Spotify.exe", ["spotify"] = "Spotify.exe",
            ["vscode"] = "Code.exe", ["비주얼 스튜디오 코드"] = "Code.exe", ["코드"] = "Code.exe",
            ["워드"] = "WINWORD.EXE", ["엑셀"] = "EXCEL.EXE", ["파워포인트"] = "POWERPNT.EXE",
            ["제어판"] = "control.exe", ["control panel"] = "control.exe",
            ["스니핑"] = "ms-screenclip:", ["캡처 도구"] = "ms-screenclip:",
            ["카메라"] = "microsoft.windows.camera:", ["camera"] = "microsoft.windows.camera:",
            // 4차(2026-09-11): 영어 이름의 한글 발음 — 유사 매칭(AppNameMatch)의 안전망. 값은 exe 이름(설치 여부는 시작 메뉴 폴백이 처리).
            ["노션"] = "Notion.exe", ["notion"] = "Notion.exe",
            ["슬랙"] = "slack.exe", ["slack"] = "slack.exe",
            ["줌"] = "Zoom.exe", ["zoom"] = "Zoom.exe",
            ["옵시디언"] = "Obsidian.exe", ["obsidian"] = "Obsidian.exe",
            ["피그마"] = "Figma.exe", ["figma"] = "Figma.exe",
            ["포토샵"] = "Photoshop.exe", ["photoshop"] = "Photoshop.exe",
            ["프리미어"] = "Adobe Premiere Pro.exe", ["premiere"] = "Adobe Premiere Pro.exe",
            ["블렌더"] = "blender.exe", ["blender"] = "blender.exe",
            ["유니티"] = "Unity Hub.exe", ["unity"] = "Unity Hub.exe",
            ["파이어폭스"] = "firefox.exe", ["firefox"] = "firefox.exe",
            ["웨일"] = "whale.exe", ["whale"] = "whale.exe",
            ["브레이브"] = "brave.exe", ["brave"] = "brave.exe",
            ["텔레그램"] = "Telegram.exe", ["telegram"] = "Telegram.exe",
            ["라인"] = "LINE.exe", ["line"] = "LINE.exe",
            ["아웃룩"] = "OUTLOOK.EXE", ["outlook"] = "OUTLOOK.EXE",
            ["팀즈"] = "ms-teams.exe", ["teams"] = "ms-teams.exe",
            ["원노트"] = "ONENOTE.EXE", ["onenote"] = "ONENOTE.EXE",
            ["노트패드"] = "notepad++.exe", ["notepad++"] = "notepad++.exe",
            ["반디집"] = "Bandizip.exe", ["bandizip"] = "Bandizip.exe",
            ["한글"] = "Hwp.exe", ["한컴"] = "Hwp.exe", ["hwp"] = "Hwp.exe", ["hangul"] = "Hwp.exe",
            ["배틀넷"] = "Battle.net.exe", ["battle.net"] = "Battle.net.exe",
            ["에픽"] = "EpicGamesLauncher.exe", ["에픽게임즈"] = "EpicGamesLauncher.exe", ["epic games"] = "EpicGamesLauncher.exe",
            ["롤"] = "LeagueClient.exe", ["리그오브레전드"] = "LeagueClient.exe", ["league of legends"] = "LeagueClient.exe",
            ["오버워치"] = "Overwatch.exe", ["overwatch"] = "Overwatch.exe",
            ["발로란트"] = "VALORANT.exe", ["valorant"] = "VALORANT.exe",
            ["마인크래프트"] = "Minecraft.exe", ["minecraft"] = "Minecraft.exe",
            ["오비에스"] = "obs64.exe", ["obs"] = "obs64.exe",
            ["파이참"] = "pycharm64.exe", ["pycharm"] = "pycharm64.exe",
            ["인텔리제이"] = "idea64.exe", ["intellij"] = "idea64.exe",
            ["안드로이드 스튜디오"] = "studio64.exe", ["android studio"] = "studio64.exe",
            ["커서"] = "Cursor.exe", ["cursor"] = "Cursor.exe",
            ["포스트맨"] = "Postman.exe", ["postman"] = "Postman.exe",
            ["도커"] = "Docker Desktop.exe", ["docker"] = "Docker Desktop.exe",
        };

        /// <summary>내장 별칭 이름 전부(유사 매칭 후보용).</summary>
        public static IEnumerable<string> BuiltinNames => Map.Keys;

        /// <summary>별칭 → 실행 대상(사용자 별칭 우선, 다음 내장표). 별칭이 아니면 null — 경로·exe 이름은 여기서 해석하지 않는다.</summary>
        public static string Resolve(string nameOrPath)
        {
            if (string.IsNullOrWhiteSpace(nameOrPath)) return null;
            var user = UserAliases.Lookup(nameOrPath);   // 사용자 별칭이 내장표보다 우선(2026-08-28)
            if (user != null) return user;
            return Map.TryGetValue(nameOrPath.Trim(), out var v) ? v : null;
        }

        /// <summary>프로세스 이름(확장자·경로 제거). 별칭이면 별칭의 exe 기준.</summary>
        public static string ProcessNameFor(string nameOrPath)
        {
            var r = Resolve(nameOrPath) ?? nameOrPath ?? "";
            var n = Path.GetFileNameWithoutExtension(r.Trim());
            return string.IsNullOrEmpty(n) ? r.Trim() : n;
        }

        /// <summary>
        /// 인자를 붙이면 사실상 임의 명령 실행이 되는 셸/스크립트 호스트(확장자 뺀 파일명 기준).
        /// explorer는 여기 넣지 않는다 — 폴더 열기가 흔한 쓰임이라 IsExplorer로 따로, 인자가 실행 파일일 때만 본다.
        /// 바로가기 이름에 섞여 나오는 낱말(powershell·terminal·터미널 …)도 여기 두면 IsShellHost가 알아본다.
        /// </summary>
        public static readonly HashSet<string> ShellHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "cmd", "powershell", "pwsh", "wt", "wscript", "cscript",
            "mshta", "rundll32", "regsvr32", "msiexec", "bash", "wsl",
            "terminal", "파워셸", "터미널", "명령 프롬프트",
        };

        /// <summary>실행하면 곧 코드가 도는 스크립트 확장자 — 인자 유무와 무관하게 run_powershell과 같은 위험으로 본다.</summary>
        static readonly string[] ScriptExts = { ".bat", ".cmd", ".ps1", ".vbs", ".js", ".wsf" };
        /// <summary>스크립트는 아니지만 "여는" 순간 코드가 도는 확장자 — open_path·play_file 위험 판정용.</summary>
        static readonly string[] ExecExts = { ".exe", ".com", ".msi", ".scr", ".lnk" };

        /// <summary>IsShellHost가 바로가기 이름을 낱말로 쪼갤 때 쓰는 구분자("Windows PowerShell"·"windows-terminal").</summary>
        static readonly char[] WordSeps = { ' ', '\t', '-', '_' };

        /// <summary>
        /// 셸 호스트인가. 파일명이 그대로 목록에 있거나("cmd.exe"·"명령 프롬프트"),
        /// 시작 메뉴 바로가기처럼 이름에 셸 낱말을 품고 있으면("Windows PowerShell"·"windows-terminal") 참이다.
        /// .lnk 대상을 실제로 푸는(IShellLink) 대신 이름만 보는 값싼 판정 — 위험 판정은 메인스레드 동기 호출이다.
        /// </summary>
        public static bool IsShellHost(string target)
        {
            var b = BaseName(target);
            if (b.Length == 0) return false;
            if (ShellHosts.Contains(b)) return true;
            bool command = false, prompt = false;
            foreach (var w in b.Split(WordSeps, StringSplitOptions.RemoveEmptyEntries))
            {
                if (ShellHosts.Contains(w)) return true;
                if (string.Equals(w, "command", StringComparison.OrdinalIgnoreCase)) command = true;
                else if (string.Equals(w, "prompt", StringComparison.OrdinalIgnoreCase)) prompt = true;
            }
            return command && prompt;   // "Command Prompt"
        }

        /// <summary>바로가기(.lnk) — 무엇을 가리키는지 이름만으로는 알 수 없으므로 인자를 붙이면 셸과 같이 본다.</summary>
        public static bool IsShortcut(string target) => Ext(target) == ".lnk";

        /// <summary>
        /// 탐색기(explorer)인가 — 별칭("탐색기"·"파일 탐색기")과 파일명 둘 다 알아본다.
        /// explorer는 인자를 그대로 열어 주므로 인자가 실행 파일이면 셸과 같지만, 폴더 열기는 지극히 평범한 쓰임이다.
        /// 그래서 ShellHosts에 넣지 않고 여기서 따로 판정한다(IsShellGated·IsShellRisky·launch_app 위험 판정).
        /// </summary>
        public static bool IsExplorer(string nameOrPath)
        {
            if (string.IsNullOrWhiteSpace(nameOrPath)) return false;
            if (string.Equals(Resolve(nameOrPath), "explorer.exe", StringComparison.OrdinalIgnoreCase)) return true;
            return string.Equals(BaseName(nameOrPath), "explorer", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>확장자가 스크립트(.bat/.cmd/.ps1/.vbs/.js/.wsf)인가 — 확장자 없는 이름은 거짓.</summary>
        public static bool IsScriptFile(string target)
        {
            var ext = Ext(target);
            return ext.Length > 0 && Array.IndexOf(ScriptExts, ext) >= 0;
        }

        /// <summary>스크립트(.bat/.ps1 …) + 실행 파일(.exe/.msi/.lnk …) — "열기"만으로 코드가 도는 대상.</summary>
        public static bool IsExecutableFile(string target)
        {
            var ext = Ext(target);
            if (ext.Length == 0) return false;
            return Array.IndexOf(ScriptExts, ext) >= 0 || Array.IndexOf(ExecExts, ext) >= 0;
        }

        /// <summary>경로·따옴표·확장자를 뗀 파일 이름. 잘못된 문자로 Path가 던지면 빈 문자열(판정은 "아니다" 쪽으로).</summary>
        static string BaseName(string target)
        {
            if (string.IsNullOrWhiteSpace(target)) return "";
            try { return Path.GetFileNameWithoutExtension(target.Trim().Trim('"')) ?? ""; } catch { return ""; }
        }

        /// <summary>소문자 확장자(점 포함). 없거나 Path가 던지면 빈 문자열.</summary>
        static string Ext(string target)
        {
            if (string.IsNullOrWhiteSpace(target)) return "";
            try { return (Path.GetExtension(target.Trim().Trim('"')) ?? "").ToLowerInvariant(); } catch { return ""; }
        }

        // ── 열기·쓰기 확인 판정의 확장자 목록(부록 S4). 서버 Core/jarvis/risk.py의 같은 이름 집합과 글자 단위로 맞춘다(파리티). ──
        /// <summary>
        /// "열기"가 뷰어·편집기를 띄울 뿐 코드가 돌지 않는 문서·미디어 확장자 — 열기(open_path·play_file·open_with)·
        /// 인자 붙은 실행의 **허용 목록**이다. 이 밖은 확인을 받는다(거부 목록 방식의 구멍을 뒤집음).
        /// .svg는 스크립트를 품을 수 있고 기본 앱이 브라우저일 수 있어 뺐다 — 열 때 확인을 받는다(검토 2).
        /// </summary>
        static readonly HashSet<string> DocMediaExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".txt", ".md", ".rtf", ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".csv", ".tsv",
            ".hwp", ".hwpx", ".odt", ".ods", ".odp", ".json", ".xml", ".log", ".ini", ".cfg", ".yaml", ".yml",
            ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".ico", ".tif", ".tiff", ".heic",
            ".mp3", ".wav", ".flac", ".m4a", ".aac", ".ogg", ".wma", ".opus",
            ".mp4", ".mkv", ".avi", ".mov", ".webm", ".wmv", ".flv", ".m4v", ".mpg", ".mpeg",
        };

        /// <summary>
        /// 만들거나 "열면" 코드가 돌 수 있는 실행·스크립트 확장자 — 쓰기·이름변경·복사·이동의 대상이 이 형식이면 확인한다(부록 S4).
        /// 열기 판정은 허용 목록(DocMediaExts) 뒤집기로 하므로 완전할 필요가 없고, 여기 목록은 "쓰기로 새 코드 파일을 만드는" 경우 전용이다.
        /// </summary>
        static readonly HashSet<string> CodeExecExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".bat", ".cmd", ".ps1", ".psm1", ".psc1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".hta",
            ".exe", ".com", ".msi", ".scr", ".lnk", ".pif", ".cpl", ".msc", ".reg", ".inf", ".scf", ".url",
            ".jar", ".sh", ".py", ".pyw", ".gadget", ".application",
        };

        /// <summary>대상이 문서·미디어 확장자인가(열기·인자 허용 목록).</summary>
        public static bool IsDocOrMedia(string path) { var e = Ext(path); return e.Length > 0 && DocMediaExts.Contains(e); }

        /// <summary>대상이 실행·스크립트(코드) 확장자인가 — 쓰기·이름변경으로 새 코드 파일을 만들면 확인 대상(부록 S4).</summary>
        public static bool IsCodeOrExecFile(string path) { var e = Ext(path); return e.Length > 0 && CodeExecExts.Contains(e); }

        /// <summary>
        /// 열기 계열(open_path·play_file·open_with)이 확인을 받아야 하는가 — 폴더·확장자 없음·문서·미디어는 통과, 그 밖은 확인(부록 S4 ③).
        /// 인자는 호출부가 **정규화한 경로**여야 한다(판정과 실행이 같은 경로를 보도록, 검증 새-1).
        /// </summary>
        public static bool OpenNeedsConfirm(string normalizedPath)
        {
            var e = Ext(normalizedPath);
            if (e.Length == 0) return false;        // 폴더·확장자 없는 대상 — 기본 앱/탐색기로 열 뿐
            return !DocMediaExts.Contains(e);       // 문서·미디어가 아니면 확인
        }

        /// <summary>
        /// launch_app에 붙은 인자를 확인 없이 둬도 되는가(부록 S4 ①) — 인자가 '문서·미디어 파일 경로 하나'뿐일 때만 허용.
        /// 플래그(-, /)·여러 인자(공백)·비문서 파일은 확인 대상. 감싼 따옴표는 벗기고 본다.
        /// </summary>
        public static bool LaunchArgsAllowed(string args)
        {
            var a = (args ?? "").Trim();
            if (a.Length == 0) return true;
            if (a.Length >= 2 && a[0] == '"' && a[a.Length - 1] == '"') a = a.Substring(1, a.Length - 2);
            if (a.IndexOf(' ') >= 0 || a.IndexOf('\t') >= 0) return false;   // 인자 여럿 또는 따옴표 밖 공백
            if (a.StartsWith("-", StringComparison.Ordinal) || a.StartsWith("/", StringComparison.Ordinal)) return false;   // 플래그
            return IsDocOrMedia(a);
        }

        /// <summary>
        /// launch_app이 실제로 실행할 대상 — 별칭 → 정규화된 실제 경로 → 시작 메뉴 바로가기 → 원문.
        /// 위험 판정(RiskGroup)과 실행(Launch)이 반드시 같은 결론을 보도록 한 곳에 모은다.
        /// </summary>
        public static string ResolveTarget(string nameOrPath, JarvisPaths paths)
            => ResolveTarget(nameOrPath, paths, true);

        /// <param name="scanStartMenu">
        /// false면 시작 메뉴를 훑지 않고 이미 만들어 둔 색인만 본다 — 위험 판정(RiskGroup)은
        /// 메인스레드에서 동기 호출되므로 수천 개 파일 열거를 하면 안 된다(스펙 IJarvisTool.RiskGroup 계약).
        /// 색인이 없으면 평범한 이름으로 취급한다(셸 호스트 판정은 이름만으로도 충분하다).
        /// </param>
        public static string ResolveTarget(string nameOrPath, JarvisPaths paths, bool scanStartMenu)
            => ResolveTargetEx(nameOrPath, paths, scanStartMenu, out _, out _);

        /// <summary>
        /// ResolveTarget + 유사 매칭(4차 스펙 §3.3). 정확한 별칭·경로·시작 메뉴 부분 포함이 전부 없을 때
        /// 내장 별칭·사용자 별칭·시작 메뉴 이름을 후보로 AppNameMatch를 돌린다. 뼈대가 같은 유일 후보면 자동 채택하고
        /// pickedName에 그 이름을 남긴다(결과 문구용). 후보가 여럿이거나 약하면 suggestions만 채우고 원문을 돌려준다.
        /// 셸 호스트·스크립트·바로가기 이름은 자동 채택하지 않는다(정확 일치만 — 우회 방지).
        /// 위험 판정(scanStartMenu=false)도 같은 함수를 타 실행과 같은 결론을 본다.
        /// </summary>
        public static string ResolveTargetEx(string nameOrPath, JarvisPaths paths, bool scanStartMenu, out string pickedName, out List<string> suggestions)
        {
            pickedName = null; suggestions = new List<string>();
            if (string.IsNullOrWhiteSpace(nameOrPath)) return null;
            Func<string, string> findShortcut = key => scanStartMenu ? AppTools.FindStartMenuShortcut(key) : AppTools.FindStartMenuShortcutCached(key);
            var alias = Resolve(nameOrPath);
            if (alias != null) return ResolveAliasExe(alias, nameOrPath, Native.Win32.FindOnPath, findShortcut);
            var norm = paths?.Normalize(nameOrPath);
            if (norm != null && (File.Exists(norm) || Directory.Exists(norm))) return norm;
            var lnk = findShortcut(nameOrPath);
            if (lnk != null) return lnk;
            // 경로처럼 생긴 입력(구분자·확장자)은 유사 매칭 대상이 아니다 — 파일 이름 오타를 앱으로 바꿔치기하지 않는다.
            if (LooksLikePath(nameOrPath)) return nameOrPath;
            // 1단계: 별칭 이름(내장 + 사용자) — 같은 exe를 가리키는 이름("노션"·"notion")은 한 그룹으로 세어 동점이 되지 않는다.
            var winner = AppNameMatch.BestGrouped(nameOrPath, AliasCandidates(), out int score, out suggestions);
            if (winner == null && suggestions.Count > 0) return nameOrPath;          // 별칭끼리 동점·약한 후보 — 되묻는다
            if (winner == null)
            {
                // 2단계: 시작 메뉴 바로가기 이름
                winner = AppNameMatch.Best(nameOrPath, AppTools.StartMenuNames(scanStartMenu), out score, out suggestions);
                if (winner == null) return nameOrPath;
            }
            if (IsShellHost(winner)) { suggestions = new List<string> { winner }; return nameOrPath; }
            var target = Resolve(winner);
            string resolved = target != null ? ResolveAliasExe(target, winner, Native.Win32.FindOnPath, findShortcut) : findShortcut(winner);
            if (resolved == null || IsShellHost(resolved) || IsScriptFile(resolved)) { suggestions = new List<string> { winner }; return nameOrPath; }
            pickedName = winner;
            suggestions = new List<string>();
            return resolved;
        }

        /// <summary>내장 별칭 + 사용자 별칭을 (이름, 그룹=대상) 쌍으로 — 같은 대상은 한 후보로 센다.</summary>
        static IEnumerable<KeyValuePair<string, string>> AliasCandidates()
        {
            foreach (var kv in Map) yield return new KeyValuePair<string, string>(kv.Key, kv.Value);
            foreach (var name in UserAliases.Names(sites: false))
                yield return new KeyValuePair<string, string>(name, UserAliases.Lookup(name) ?? name);
        }

        /// <summary>
        /// 별칭 단계만의 유사 매칭 — close_app·is_running이 "위드"를 "워드"(WINWORD)로 알아듣는 데 쓴다(리뷰 M3).
        /// 자동 채택할 별칭 이름을 돌려주고(셸 호스트 제외), 아니면 null + suggestions.
        /// </summary>
        public static string FuzzyAliasName(string name, out List<string> suggestions)
        {
            suggestions = new List<string>();
            if (string.IsNullOrWhiteSpace(name) || LooksLikePath(name)) return null;
            var winner = AppNameMatch.BestGrouped(name, AliasCandidates(), out _, out suggestions);
            if (winner == null) return null;
            var target = Resolve(winner);
            if (IsShellHost(winner) || (target != null && (IsShellHost(target) || IsScriptFile(target))))
            {
                suggestions = new List<string> { winner };   // 셸 호스트는 제안까지만 — 사용자가 정확히 말해야 한다
                return null;
            }
            return winner;
        }

        /// <summary>구분자·드라이브·확장자가 있으면 경로로 본다. 잘못된 문자가 섞여 Path가 던지면 경로로 취급한다(유사 매칭 안 함).</summary>
        static bool LooksLikePath(string s)
        {
            var t = (s ?? "").Trim();
            if (t.IndexOfAny(new[] { '\\', '/', ':' }) >= 0) return true;
            try { return Path.HasExtension(t); } catch (Exception) { return true; }
        }

        /// <summary>
        /// 별칭이 준 실행 대상 확정. 맨 exe 이름은 ShellExecute가 System32·PATH·App Paths 등록 앱만 찾는다 —
        /// 카카오톡처럼 App Paths 미등록 앱은 오류 2(파일 없음)로 죽는다(실측 2026-08-28). 그래서
        /// PATH에서 못 찾으면 시작 메뉴 바로가기로 폴백한다: 입력 원문 → 같은 exe를 가리키는 별칭 동의어
        /// ("카톡" 입력도 "카카오톡.lnk"를 찾도록) → exe 이름 순. 그래도 없으면 맨 이름 그대로
        /// (App Paths 등록 앱은 ShellExecute가 마지막으로 찾아 준다).
        /// onPath·findShortcut은 환경 의존이라 주입받는다(테스트가 순수하게 표를 검증할 수 있게).
        /// </summary>
        public static string ResolveAliasExe(string alias, string original, Func<string, bool> onPath, Func<string, string> findShortcut)
        {
            if (!IsBareExeName(alias)) return alias;        // URI(ms-settings:)·경로 지정은 그대로
            if (onPath(alias)) return alias;                // 메모장·계산기·셸 호스트 — 기존 동작 유지
            foreach (var key in ShortcutKeys(alias, original))
            {
                var lnk = findShortcut(key);
                if (lnk != null) return lnk;
            }
            return alias;
        }

        /// <summary>경로·스킴 없이 exe 파일명만 있는가("KakaoTalk.exe") — 별칭표 값의 기본 꼴.</summary>
        static bool IsBareExeName(string target)
        {
            if (string.IsNullOrWhiteSpace(target)) return false;
            var t = target.Trim();
            if (t.IndexOf('\\') >= 0 || t.IndexOf('/') >= 0 || t.IndexOf(':') >= 0) return false;
            return t.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>시작 메뉴 폴백에서 시도할 검색어 — 입력 원문, 같은 exe의 별칭 동의어, exe 이름(중복 제거).</summary>
        static IEnumerable<string> ShortcutKeys(string alias, string original)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(original) && seen.Add(original.Trim())) yield return original.Trim();
            foreach (var kv in Map)
                if (string.Equals(kv.Value, alias, StringComparison.OrdinalIgnoreCase) && seen.Add(kv.Key)) yield return kv.Key;
            var bare = BaseName(alias);
            if (bare.Length > 0 && seen.Add(bare)) yield return bare;
        }

        /// <summary>
        /// ShellLaunch.Open이 실행을 허용하는 대상인가 — URI 스킴, 또는 .exe/.lnk/.bat/.cmd/.msc/확장자 없음.
        /// 문서 확장자(.txt 등)는 launch_app이 아니라 open_path(OpenDocument)로 열어야 하므로 여기서 거른다.
        /// </summary>
        public static bool IsAllowedTarget(string target)
        {
            if (string.IsNullOrWhiteSpace(target)) return false;
            var t = target.Trim();
            if (t.Contains(":") && !Path.IsPathRooted(t)) return true;  // URI 스킴(ms-settings:, https:, steam: …)
            var ext = Path.GetExtension(t).ToLowerInvariant();
            return ext == ".exe" || ext == ".lnk" || ext == ".bat" || ext == ".cmd" || ext == ".msc" || ext == "";
        }
    }
}
