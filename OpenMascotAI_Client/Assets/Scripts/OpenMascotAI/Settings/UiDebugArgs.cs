// ──────────────────────────────────────────────────────────────────────────────
// Settings/UiDebugArgs.cs
// 검사·촬영용 명령행 인자 읽기(순수, 스펙 2026-10-16 character-app-ui §4-1·§10-1 나) — -uiview simple|advanced(그 실행에서만 고급 보기를 정한다),
// -uilang ko|en(그 실행에서만 화면 언어), -uitextdump <파일>(보이는 글을 모아 쓸 곳). 셋 다 저장하지 않는다(관리 패널 주소창 ?view=·?lang=과 같은 역할).
// 읽는 곳: GUI/SettingsUi/SettingsViewFilter(-uiview)·GUI/Localize/LocBootstrap(-uilang)·GUI/Localize/UiTextDump(-uitextdump).
// EN: Pure readers for the test/screenshot flags -uiview, -uilang and -uitextdump (never persisted).
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Settings
{
    /// <summary>검사·촬영용 인자(-uiview·-uilang·-uitextdump) 읽기 — 값이 틀리거나 없으면 '지정 없음'.</summary>
    public static class UiDebugArgs
    {
        /// <summary>그 실행의 보기 — simple·advanced.</summary>
        public const string ViewFlag = "-uiview";
        /// <summary>그 실행의 화면 언어 — ko·en.</summary>
        public const string LangFlag = "-uilang";
        /// <summary>보이는 글을 모아 쓸 파일.</summary>
        public const string TextDumpFlag = "-uitextdump";

        /// <summary>-uiview 값 — simple이면 false(고급 끔), advanced면 true, 없거나 모르는 값이면 null(지정 없음). 대소문자 무시.</summary>
        public static bool? View(string[] args)
        {
            var v = ValueOf(args, ViewFlag);
            if (string.Equals(v, "simple", StringComparison.OrdinalIgnoreCase)) return false;
            if (string.Equals(v, "advanced", StringComparison.OrdinalIgnoreCase)) return true;
            return null;
        }

        /// <summary>-uilang 값 — "ko"·"en"(UiLanguageModel 값), 없거나 모르는 값이면 null. 대소문자 무시.</summary>
        public static string Language(string[] args)
        {
            var v = ValueOf(args, LangFlag);
            if (string.Equals(v, UiLanguageModel.Korean, StringComparison.OrdinalIgnoreCase)) return UiLanguageModel.Korean;
            if (string.Equals(v, UiLanguageModel.English, StringComparison.OrdinalIgnoreCase)) return UiLanguageModel.English;
            return null;
        }

        /// <summary>-uitextdump 파일 경로 — 없거나 비었으면 null.</summary>
        public static string TextDumpPath(string[] args)
        {
            var v = ValueOf(args, TextDumpFlag);
            return string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        }

        /// <summary>"-이름 값" 꼴의 값 — 이름 바로 뒤 인자가 없거나 다른 인자("-"로 시작)면 null. 이름은 대소문자 무시.</summary>
        static string ValueOf(string[] args, string flag)
        {
            if (args == null) return null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (!string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) continue;
                var v = args[i + 1];
                return v != null && v.StartsWith("-", StringComparison.Ordinal) ? null : v;
            }
            return null;
        }
    }
}
