// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/ShellLaunch.cs
// "열기" 실행의 단일 창구 — 앱·문서·URL을 ShellExecute로 띄우면서 셸 게이트(allowShell 꺼짐이면 스크립트·셸 호스트 거부)를 한 곳에서 건다.
// AppTools(launch_app·open_with)·FileTools(open_path)·MediaTools(play_file)·WebTools·SystemTools(ms-settings:)·UserAliases가 부른다.
// IL2CPP: Process.Start(UseShellExecute=true)가 플레이어에 없어 shell32 ShellExecuteW를 직접 호출한다(에디터는 BCL 경로).
// 확인창은 여기서 띄우지 않는다 — 위험 판정(IsShellRisky)은 도구의 RiskGroup이 읽고 디스패처가 묻는다.
// EN: Single choke point for ShellExecute-style launches (apps, documents, URIs) so the "shell category off" gate cannot
//     be bypassed by any one tool. In IL2CPP players it P/Invokes ShellExecuteW because the BCL UseShellExecute=true
//     path is missing; the editor keeps the Process.Start path.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Diagnostics;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// ShellExecute(=탐색기 '열기') 실행을 한 곳으로 모은 헬퍼.
    /// 도구마다 Process.Start를 직접 부르면 셸/스크립트 가드가 한 군데만 빠져도 우회로가 생긴다 —
    /// launch_app·open_with·open_path·play_file·설정 URI·URL이 모두 여기를 지난다.
    /// - Open: 앱/실행 대상(허용 확장자·URI 검사 + 셸 게이트)
    /// - OpenDocument: 문서·미디어 열기(확장자 제한 없음, 셸 게이트만)
    /// - OpenUrl: http/https·ms-settings:·mailto: 등 URI(게이트 없음 — 브라우저·설정 창을 여는 것뿐)
    /// </summary>
    public static class ShellLaunch
    {
        /// <summary>셸 카테고리가 꺼져 있을 때 돌려주는 오류 코드(서버가 사용자에게 안내한다).</summary>
        public const string ShellDisabled = "shell_disabled";
        /// <summary>셸 게이트에 걸렸을 때 모델·사용자에게 보이는 안내 문구.</summary>
        const string ShellDisabledText = "셸·스크립트 실행은 설정에서 '셸' 카테고리를 켠 뒤에 할 수 있어요";

        // ── 게이트(막을 것)와 위험(확인받을 것)은 일부러 다르다 ────────────────────────
        // 실측(스펙 부록 H.7, 2026-08-29): allow_shell:false에서 run_powershell은 프롬프트에 없었는데
        // 모델이 launch_app{"powershell"}을 **인자 없이** 불러 셸 창을 띄웠다(등급 safe). 예전 규칙은
        // "인자 없는 셸 호스트 = 창만 열림 = 안전"이라 게이트를 그대로 통과시켰다 — 사용자가 끈 카테고리가
        // 콘솔 한 장으로 사실상 켜진다. 그래서 **게이트**는 인자 없는 셸 호스트까지 막는다.
        // **위험 판정**은 건드리지 않는다: 셸을 켜 둔 사용자에게 빈 콘솔을 열 때마다 확인을 받게 하는 건
        // 과한 마찰이라, powershell 확인 그룹은 여전히 스크립트·인자 붙은 셸 호스트·인자 붙은 .lnk만이다.

        /// <summary>
        /// 셸 게이트 판정 — allowShell이 꺼져 있을 때 시작 전에 거부할 대상인가.
        /// 스크립트 파일(.bat/.ps1 …) · 셸 호스트(cmd·powershell·wt … 인자 유무 무관) · 인자 붙은 바로가기(.lnk).
        /// .lnk는 대상이 무엇인지 이름만으론 알 수 없으니 인자가 붙으면 셸로 친다
        /// (이름에 셸 낱말이 있는 바로가기는 IsShellHost가 인자 없이도 잡는다).
        /// explorer만 예외 — 인자가 실행 파일일 때만 셸이다(폴더 열기는 자유).
        /// </summary>
        public static bool IsShellGated(string target, string args)
        {
            if (AppAliases.IsScriptFile(target)) return true;
            // 탐색기는 폴더를 여는 흔한 쓰임이라 막지 않는다 — 인자가 실행 파일·스크립트일 때만 셸로 본다
            // (IsExecutableFile은 앞뒤 따옴표를 벗기고 확장자를 본다).
            if (AppAliases.IsExplorer(target)) return AppAliases.IsExecutableFile(args);
            if (AppAliases.IsShellHost(target)) return true;   // 인자 없는 콘솔도 게이트 대상(부록 H.7)
            return AppAliases.IsShortcut(target) && !string.IsNullOrWhiteSpace(args);
        }

        /// <summary>
        /// 셸 위험 판정 — 셸을 켜 둔 사용자에게 powershell 확인 그룹을 태울 대상인가(예전 IsShellish 그대로).
        /// 인자를 붙인 셸 호스트(cmd /c …)·바로가기(.lnk) 또는 스크립트 파일(.bat/.ps1 …).
        /// 인자 없는 cmd·wt·바로가기는 창만 열리므로 확인까지 받지는 않는다(launch_app 위험 판정과 같은 규칙).
        /// </summary>
        public static bool IsShellRisky(string target, string args)
        {
            if (AppAliases.IsScriptFile(target)) return true;
            if (string.IsNullOrWhiteSpace(args)) return false;
            if (AppAliases.IsExplorer(target)) return AppAliases.IsExecutableFile(args);
            return AppAliases.IsShellHost(target) || AppAliases.IsShortcut(target);
        }

        /// <summary>앱/실행 대상 열기 — 허용 대상(.exe/.lnk/.bat/.cmd/.msc·URI) 검사 + 셸 게이트.</summary>
        public static ToolOutcome Open(string target, string args, JarvisSettings settings, string okMessage = null, string failCode = "launch_failed")
            => OpenResolved(target, null, args, settings, okMessage, failCode);

        /// <summary>
        /// 별칭이 해석된 대상 열기 — 게이트는 해석된 경로와 원문 이름을 **둘 다** 본다.
        /// "파워셸"·"Windows PowerShell"처럼 원문만 셸로 보이는 경우(시작 메뉴 색인이 없을 때)와
        /// 전체 경로만 셸로 보이는 경우가 모두 있어, 한쪽만 보면 우회로가 남는다(launch_app 위험 판정과 같은 이유).
        /// </summary>
        public static ToolOutcome OpenResolved(string target, string rawName, string args, JarvisSettings settings, string okMessage = null, string failCode = "launch_failed")
        {
            if (string.IsNullOrWhiteSpace(target)) return ToolOutcome.Failure("missing_target", "무엇을 열지 알아듣지 못했어요");
            if (!AppAliases.IsAllowedTarget(target)) return ToolOutcome.Failure("not_allowed", "실행 파일(.exe/.lnk/.bat/.cmd)·URI만 실행할 수 있어요");
            return Guarded(target, rawName, args, settings, okMessage ?? ("launched: " + target), failCode);
        }

        /// <summary>문서·미디어를 연결 프로그램으로 열기 — 확장자 제한은 없지만 스크립트·셸은 셸 게이트를 지난다.</summary>
        public static ToolOutcome OpenDocument(string path, JarvisSettings settings, string okMessage = null, string failCode = "open_failed")
        {
            if (string.IsNullOrWhiteSpace(path)) return ToolOutcome.Failure("missing_target", "무엇을 열지 알아듣지 못했어요");
            return Guarded(path, null, null, settings, okMessage ?? ("opened " + path), failCode);
        }

        /// <summary>URL·URI(http/https·ms-settings:·mailto: …) — 셸 게이트 없이 바로 연다.</summary>
        public static ToolOutcome OpenUrl(string uri, string okMessage = null, string failCode = "open_failed")
        {
            if (string.IsNullOrWhiteSpace(uri)) return ToolOutcome.Failure("missing_target", "어디를 열지 알아듣지 못했어요");
            return Start(uri, null, okMessage ?? ("opened " + uri), failCode);
        }

        /// <summary>셸 게이트를 거친 뒤 Start — allowShell이 꺼져 있고 대상(해석된 경로 또는 원문 이름)이 게이트 대상이면 shell_disabled로 거부한다.</summary>
        static ToolOutcome Guarded(string target, string rawName, string args, JarvisSettings settings, string okMessage, string failCode)
        {
            // settings가 null인 경로는 디스패처가 이미 category_disabled로 막는다(도구 단위 테스트만 null로 부른다).
            if (settings != null && !settings.allowShell && (IsShellGated(target, args) || IsShellGated(rawName, args)))
                return ToolOutcome.Failure(ShellDisabled, ShellDisabledText);
            return Start(target, args, okMessage, failCode);
        }

        /// <summary>실제 ShellExecute — 에디터는 BCL Process.Start(UseShellExecute=true), 플레이어(IL2CPP)는 ShellExecuteW P/Invoke. 예외·오류 코드는 failCode 실패로 돌려준다.</summary>
        static ToolOutcome Start(string target, string args, string okMessage, string failCode)
        {
#if UNITY_EDITOR
            // 에디터(Mono)에서는 BCL 경로가 정상 동작한다 — 개발 중 편의를 위해 유지.
            try
            {
                var psi = new ProcessStartInfo(target) { UseShellExecute = true };
                if (!string.IsNullOrEmpty(args)) psi.Arguments = args;
                using (Process.Start(psi)) { }   // ShellExecute는 핸들을 돌려주지 않을 수 있다(null 안전)
                return ToolOutcome.Success(okMessage);
            }
            catch (Exception e) { return ToolOutcome.Failure(failCode, e.Message); }
#else
            // IL2CPP 플레이어에는 Process.Start의 UseShellExecute=true 경로가 없다 —
            // 실측(2026-08-28): launch_app·open_url 전부 launch_failed(에디터·순수 .NET은 정상).
            // AppRelauncher(2026-08-21)와 같은 결론이라 OS ShellExecute를 직접 부른다.
            // 동사(verb)는 null = 형식별 기본 동작(문서·URI 호환이 "open" 고정보다 넓다).
            try
            {
                var result = (long)ShellExecuteW(IntPtr.Zero, null, target,
                    string.IsNullOrEmpty(args) ? null : args, null, ShowNormal);
                if (result > 32) return ToolOutcome.Success(okMessage);   // 문서 계약: >32 = 성공
                return ToolOutcome.Failure(failCode, $"ShellExecute 오류 {result}({DescribeShellError(result)}): {target}");
            }
            catch (Exception e) { return ToolOutcome.Failure(failCode, e.Message); }
#endif
        }

#if !UNITY_EDITOR
        const int ShowNormal = 1; // SW_SHOWNORMAL

        /// <summary>shell32 ShellExecuteW — 반환값이 32보다 크면 성공(HINSTANCE 관례), 그 이하는 오류 코드.</summary>
        [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr ShellExecuteW(IntPtr hwnd, string operation, string file,
            string parameters, string directory, int showCmd);

        /// <summary>ShellExecute 오류 코드(≤32) 중 흔한 것의 한 줄 설명 — 로그만 보고 원인을 좁히기 위함.</summary>
        static string DescribeShellError(long code)
        {
            switch (code)
            {
                case 2: return "파일 없음";
                case 3: return "경로 없음";
                case 5: return "접근 거부";
                case 8: return "메모리 부족";
                case 31: return "연결된 앱 없음";
                case 32: return "DLL 없음";
                default: return "기타";
            }
        }
#endif
    }
}
