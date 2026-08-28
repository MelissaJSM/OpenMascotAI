using System;
using System.Collections.Generic;
using System.IO;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>앱 별칭표(한/영) + 실행 대상 규칙. 별칭 → 실행 파일명/URI.</summary>
    public static class AppAliases
    {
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
        };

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

        static readonly string[] ScriptExts = { ".bat", ".cmd", ".ps1", ".vbs", ".js", ".wsf" };
        /// <summary>스크립트는 아니지만 "여는" 순간 코드가 도는 확장자 — open_path·play_file 위험 판정용.</summary>
        static readonly string[] ExecExts = { ".exe", ".com", ".msi", ".scr", ".lnk" };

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
        /// 그래서 ShellHosts에 넣지 않고 여기서 따로 판정한다(IsShellish·launch_app 위험 판정).
        /// </summary>
        public static bool IsExplorer(string nameOrPath)
        {
            if (string.IsNullOrWhiteSpace(nameOrPath)) return false;
            if (string.Equals(Resolve(nameOrPath), "explorer.exe", StringComparison.OrdinalIgnoreCase)) return true;
            return string.Equals(BaseName(nameOrPath), "explorer", StringComparison.OrdinalIgnoreCase);
        }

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

        static string BaseName(string target)
        {
            if (string.IsNullOrWhiteSpace(target)) return "";
            try { return Path.GetFileNameWithoutExtension(target.Trim().Trim('"')) ?? ""; } catch { return ""; }
        }

        static string Ext(string target)
        {
            if (string.IsNullOrWhiteSpace(target)) return "";
            try { return (Path.GetExtension(target.Trim().Trim('"')) ?? "").ToLowerInvariant(); } catch { return ""; }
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
        {
            if (string.IsNullOrWhiteSpace(nameOrPath)) return null;
            var alias = Resolve(nameOrPath);
            if (alias != null) return alias;
            var norm = paths?.Normalize(nameOrPath);
            if (norm != null && (File.Exists(norm) || Directory.Exists(norm))) return norm;
            var lnk = scanStartMenu ? AppTools.FindStartMenuShortcut(nameOrPath) : AppTools.FindStartMenuShortcutCached(nameOrPath);
            return lnk ?? nameOrPath;   // 없으면 PATH/ShellExecute에 맡긴다
        }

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
