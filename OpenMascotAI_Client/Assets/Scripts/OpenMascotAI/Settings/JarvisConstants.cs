// ──────────────────────────────────────────────────────────────────────────────
// Settings/JarvisConstants.cs
// 자비스 도구 카테고리·확인 그룹 이름 상수 — 서버 jarvis_tools의 CATEGORIES/RISK_GROUPS와 1:1.
// JarvisSettings(allow_*/confirm_*)·Jarvis/Tools 클래스·JarvisDispatcher·JarvisConfirmAllow가 문자열 리터럴 대신 이 상수를 쓴다.
// EN: String constants for Jarvis tool categories and confirmation risk groups, mirrored from the server's
//     jarvis_tools. Used by JarvisSettings, the tool classes and the dispatcher instead of raw literals.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Settings
{
    /// <summary>
    /// 자비스 도구 카테고리 이름 — 서버 catalog.CATEGORIES와 1:1(순서까지). 설정 allow_*·도구 Category·디스패처가 같은 문자열을 쓴다.
    /// memory(기억 관리 — remember_fact·forget_fact, S9)는 서버 실행 도구만 있어 클라 도구는 없고, 허용 토글만 chat 페이로드(allow_memory)로 간다.
    /// </summary>
    public static class JarvisCategories
    {
        /// <summary>카테고리 문자열(서버 CATEGORIES 키).</summary>
        public const string App = "app", Window = "window", System = "system", Display = "display", File = "file", Web = "web",
            Shell = "shell", Media = "media", Input = "input", Timer = "timer", Clipboard = "clipboard", Notes = "notes",
            Screen = "screen", Self = "self", Network = "network", Memory = "memory";
        /// <summary>전체 카테고리(설정 UI·검증용).</summary>
        public static readonly string[] All = { App, Window, System, Display, File, Web, Shell, Media, Input, Timer, Clipboard, Notes, Screen, Self, Network, Memory };
    }

    /// <summary>확인(안전 등급) 그룹 이름 — 서버 jarvis_tools.RISK_GROUPS와 1:1. 오타는 확인 우회로 이어질 수 있어 문자열 리터럴 대신 이 상수를 쓴다.</summary>
    public static class JarvisRiskGroups
    {
        /// <summary>그룹 문자열(서버 RISK_GROUPS 키).</summary>
        public const string Powershell = "powershell", Power = "power", Recycle = "recycle", ForceKill = "force_kill", FileOverwrite = "file_overwrite", Input = "input",
            AppExit = "app_exit", MascotMode = "mascot_mode", AliasRegister = "alias_register";
        /// <summary>전체 그룹(검증용).</summary>
        public static readonly string[] All = { Powershell, Power, Recycle, ForceKill, FileOverwrite, Input, AppExit, MascotMode, AliasRegister };
    }
}
