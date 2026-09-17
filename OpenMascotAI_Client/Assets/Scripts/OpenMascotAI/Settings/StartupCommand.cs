// ──────────────────────────────────────────────────────────────────────────────
// Settings/StartupCommand.cs
// 윈도우 시작 시 자동 실행(HKCU Run) 값의 이름 상수와 커맨드 문자열 포맷 — 순수. 레지스트리 접근은 Windows/Process/StartupRegistrar.
// EN: Pure constants/formatting for the HKCU Run auto-start value; the registry itself is touched by StartupRegistrar.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Settings
{
    /// <summary>
    /// 윈도우 시작 시 자동 실행(HKCU Run) 값의 순수 로직 — 값 이름 상수와 커맨드 문자열 포맷.
    /// 레지스트리 실제 접근은 Windows/StartupRegistrar(Assembly-CSharp)가 담당한다.
    /// </summary>
    public static class StartupCommand
    {
        /// <summary>레지스트리 값 이름 — 한 번 배포되면 바꿀 수 없다(기존 사용자 등록이 고아가 된다).</summary>
        public const string ValueName = "OpenMascotAI";

        /// <summary>Run 값 데이터 — 공백 경로가 깨지지 않게 따옴표로 감싼다. 빈 입력은 빈 문자열.</summary>
        public static string Format(string exePath)
            => string.IsNullOrWhiteSpace(exePath) ? "" : "\"" + exePath + "\"";
    }
}
