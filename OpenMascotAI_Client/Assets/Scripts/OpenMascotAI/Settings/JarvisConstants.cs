namespace OpenMascotAI.Settings
{
    /// <summary>자비스 도구 카테고리 이름 — 서버 jarvis_tools.CATEGORIES와 1:1. 설정 allow_*·도구 Category·디스패처가 같은 문자열을 쓴다.</summary>
    public static class JarvisCategories
    {
        public const string App = "app", Window = "window", System = "system", Display = "display", File = "file", Web = "web",
            Shell = "shell", Media = "media", Input = "input", Timer = "timer", Clipboard = "clipboard", Notes = "notes",
            Screen = "screen", Self = "self", Network = "network";
        public static readonly string[] All = { App, Window, System, Display, File, Web, Shell, Media, Input, Timer, Clipboard, Notes, Screen, Self, Network };
    }

    /// <summary>확인(안전 등급) 그룹 이름 — 서버 jarvis_tools.RISK_GROUPS와 1:1. 오타는 확인 우회로 이어질 수 있어 문자열 리터럴 대신 이 상수를 쓴다.</summary>
    public static class JarvisRiskGroups
    {
        public const string Powershell = "powershell", Power = "power", Recycle = "recycle", ForceKill = "force_kill", FileOverwrite = "file_overwrite", Input = "input",
            AppExit = "app_exit", MascotMode = "mascot_mode", AliasRegister = "alias_register";
        public static readonly string[] All = { Powershell, Power, Recycle, ForceKill, FileOverwrite, Input, AppExit, MascotMode, AliasRegister };
    }
}
