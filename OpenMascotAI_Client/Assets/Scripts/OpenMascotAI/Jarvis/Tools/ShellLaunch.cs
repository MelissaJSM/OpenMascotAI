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
        const string ShellDisabledText = "셸·스크립트 실행은 설정에서 '셸' 카테고리를 켠 뒤에 할 수 있어요";

        /// <summary>
        /// 인자를 붙인 셸 호스트(cmd /c …)·바로가기(.lnk) 또는 스크립트 파일(.bat/.ps1 …)인가.
        /// 인자 없는 cmd·wt·바로가기는 창만 열리므로 셸 실행으로 보지 않는다(launch_app 위험 판정과 같은 규칙).
        /// .lnk는 대상이 무엇인지 이름만으론 알 수 없으니 인자가 붙으면 셸로 친다.
        /// explorer만 예외 — 인자가 실행 파일일 때만 셸이다(폴더 열기는 자유).
        /// </summary>
        public static bool IsShellish(string target, string args)
        {
            if (AppAliases.IsScriptFile(target)) return true;
            if (string.IsNullOrWhiteSpace(args)) return false;
            // 탐색기는 폴더를 여는 흔한 쓰임이라 막지 않는다 — 인자가 실행 파일·스크립트일 때만 셸로 본다
            // (IsExecutableFile은 앞뒤 따옴표를 벗기고 확장자를 본다).
            if (AppAliases.IsExplorer(target)) return AppAliases.IsExecutableFile(args);
            return AppAliases.IsShellHost(target) || AppAliases.IsShortcut(target);
        }

        /// <summary>앱/실행 대상 열기 — 허용 대상(.exe/.lnk/.bat/.cmd/.msc·URI) 검사 + 셸 게이트.</summary>
        public static ToolOutcome Open(string target, string args, JarvisSettings settings, string okMessage = null, string failCode = "launch_failed")
        {
            if (string.IsNullOrWhiteSpace(target)) return ToolOutcome.Failure("missing_target", "무엇을 열지 알아듣지 못했어요");
            if (!AppAliases.IsAllowedTarget(target)) return ToolOutcome.Failure("not_allowed", "실행 파일(.exe/.lnk/.bat/.cmd)·URI만 실행할 수 있어요");
            return Guarded(target, args, settings, okMessage ?? ("launched: " + target), failCode);
        }

        /// <summary>문서·미디어를 연결 프로그램으로 열기 — 확장자 제한은 없지만 스크립트·셸은 셸 게이트를 지난다.</summary>
        public static ToolOutcome OpenDocument(string path, JarvisSettings settings, string okMessage = null, string failCode = "open_failed")
        {
            if (string.IsNullOrWhiteSpace(path)) return ToolOutcome.Failure("missing_target", "무엇을 열지 알아듣지 못했어요");
            return Guarded(path, null, settings, okMessage ?? ("opened " + path), failCode);
        }

        /// <summary>URL·URI(http/https·ms-settings:·mailto: …) — 셸 게이트 없이 바로 연다.</summary>
        public static ToolOutcome OpenUrl(string uri, string okMessage = null, string failCode = "open_failed")
        {
            if (string.IsNullOrWhiteSpace(uri)) return ToolOutcome.Failure("missing_target", "어디를 열지 알아듣지 못했어요");
            return Start(uri, null, okMessage ?? ("opened " + uri), failCode);
        }

        static ToolOutcome Guarded(string target, string args, JarvisSettings settings, string okMessage, string failCode)
        {
            // settings가 null인 경로는 디스패처가 이미 category_disabled로 막는다(도구 단위 테스트만 null로 부른다).
            if (settings != null && !settings.allowShell && IsShellish(target, args))
                return ToolOutcome.Failure(ShellDisabled, ShellDisabledText);
            return Start(target, args, okMessage, failCode);
        }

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
