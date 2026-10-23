// ──────────────────────────────────────────────────────────────────────────────
// Settings/UiDebugArgs.cs
// 검사·촬영용 명령행 인자 읽기(순수, 스펙 2026-10-16 character-app-ui §4-1·§10-1 나) — -uiview simple|advanced(그 실행에서만 고급 보기를 정한다),
// -uilang ko|en(그 실행에서만 화면 언어), -uitextdump <파일>(보이는 글을 모아 쓸 곳), -panelports 시작-끝(관리 패널을 찾을 포트 — 실빌드 확인이 사용자의
// 실제 관리 패널 대신 가짜 패널을 보게, 캐릭터 앱 C3), -introaction address|code|details(시작 화면 원인별 버튼을 그 실행에서 대신 누른다 — 넘겨주기 확인),
// -vadmissing(소리·마이크 탭 '말 시작·끝 감지 파일' 카드만 파일이 없는 화면으로 보인다 — 받기 줄의 글 쏟기·캡처용, 파일·마이크는 건드리지 않는다, 캐릭터 앱 C4b),
// -guidebuiltin(도움말 탭이 인터넷의 설명서·캐시를 읽지 않고 앱에 든 요약본을 바로 보인다 — 그 탭의 글 쏟기·캡처가 네트워크와 상관없이 같은 글을 보게, 캐릭터 앱 C4d),
// -confirmpreview 이름,…(확인 카드를 하나씩 펼쳐 보인다 — 새로 붙인 확인 창과 그 동안 숨는 하단 줄의 무인 캡처·글 쏟기용, 아무것도 누르지 않는다, 캐릭터 앱 C5·C6),
// -hangulbreak legacy|modern(그 실행에서만 한글 줄바꿈 규칙 — 옛 규칙(글자 사이) / 현대 규칙(띄어쓰기)을 같은 빌드로 견주는 캡처용, 캐릭터 앱 C7·C8),
// -contextmenu(캐릭터 우클릭 메뉴를 띄워 보인다 — 트레이와 같은 표의 새 이름 캡처·글 쏟기용, 아무것도 누르지 않는다, 캐릭터 앱 C7·C8),
// -logsample <파일>(대화 기록 창을 예시 대화 JSON으로 연다 — 서버에 묻지 않는다)·-lockpreview(잠그지 않고 잠금 화면만 보였다 숨긴다)·
// -jarvisconfirmpreview(자비스 확인 창 하나를 도구 없이 보였다 닫는다) — 설명서 그림 무인 촬영용, 아무것도 누르지 않는다(캐릭터 앱 C10 · 덩어리 3 M3C 그림 계획),
// -mappingwindowreveal <카드 이름>(-mappingwindow로 연 표정·모션 창에서 그 카드가 보이게 스크롤한다 — 창 아래쪽 고급 카드 그림, 캐릭터 앱 C13).
// 모두 저장하지 않는다(관리 패널 주소창 ?view=·?lang=과 같은 역할).
// 읽는 곳: GUI/SettingsUi/SettingsViewFilter(-uiview)·GUI/Localize/LocBootstrap(-uilang)·GUI/Localize/UiTextDump(-uitextdump)·Server/ControlPanelFinder(-panelports)·
// Intro/IntroFlowController(-introaction)·GUI/SettingsUi/VadCardView(-vadmissing)·GUI/Guide/GuideDocument(-guidebuiltin)·GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs
// (-confirmpreview·-hangulbreak·-contextmenu·-logsample·-lockpreview·-jarvisconfirmpreview·-mappingwindowreveal).
// EN: Pure readers for the test/screenshot flags -uiview, -uilang, -uitextdump, -panelports, -introaction, -vadmissing, -guidebuiltin,
//     -confirmpreview, -hangulbreak, -contextmenu, -logsample, -lockpreview, -jarvisconfirmpreview and -mappingwindowreveal (never persisted).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Globalization;

namespace OpenMascotAI.Settings
{
    /// <summary>-introaction 값 — 시작 화면에서 대신 누를 것(검사용). 0값은 없음.</summary>
    public enum IntroDebugAction
    {
        /// <summary>누르지 않는다.</summary>
        None,
        /// <summary>[서버 주소 바꾸기].</summary>
        ChangeAddress,
        /// <summary>[접속 코드 넣기].</summary>
        EnterAccessCode,
        /// <summary>'▸ 자세히'를 펼친다.</summary>
        ExpandDetails,
    }

    /// <summary>검사·촬영용 인자(-uiview·-uilang·-uitextdump·-panelports·-introaction·-vadmissing·-guidebuiltin·-confirmpreview·-hangulbreak·-contextmenu·-logsample·-lockpreview·-jarvisconfirmpreview·-mappingwindowreveal) 읽기 — 값이 틀리거나 없으면 '지정 없음'.</summary>
    public static class UiDebugArgs
    {
        /// <summary>그 실행의 보기 — simple·advanced.</summary>
        public const string ViewFlag = "-uiview";
        /// <summary>그 실행의 화면 언어 — ko·en.</summary>
        public const string LangFlag = "-uilang";
        /// <summary>보이는 글을 모아 쓸 파일.</summary>
        public const string TextDumpFlag = "-uitextdump";
        /// <summary>그 실행에서 관리 패널을 찾을 포트 대역 — 시작-끝.</summary>
        public const string PanelPortsFlag = "-panelports";
        /// <summary>그 실행에서 시작 화면 원인별 버튼을 대신 누른다 — address·code·details.</summary>
        public const string IntroActionFlag = "-introaction";
        /// <summary>그 실행에서 '말 시작·끝 감지 파일' 카드를 파일이 없는 화면으로 보인다(값 없음 — 있으면 켜짐).</summary>
        public const string VadMissingFlag = "-vadmissing";
        /// <summary>그 실행에서 도움말 탭을 앱에 든 요약본으로 바로 보인다(값 없음 — 있으면 켜짐).</summary>
        public const string GuideBuiltInFlag = "-guidebuiltin";
        /// <summary>그 실행에서 확인 카드를 하나씩 펼쳐 보인다 — 이름을 쉼표로(ConfirmPreviewNames). 아무것도 누르지 않는다.</summary>
        public const string ConfirmPreviewFlag = "-confirmpreview";
        /// <summary>그 실행의 한글 줄바꿈 규칙 — legacy(글자 사이에서도 끊는다 — TMP 옛 규칙)·modern(띄어쓰기에서만). TMP Settings 에셋은 그대로(캐릭터 앱 C7·C8).</summary>
        public const string HangulBreakFlag = "-hangulbreak";
        /// <summary>그 실행에서 캐릭터 우클릭 메뉴를 띄워 보인다(값 없음 — 있으면 켜짐). 아무것도 누르지 않는다(캐릭터 앱 C7·C8).</summary>
        public const string ContextMenuFlag = "-contextmenu";
        /// <summary>그 실행에서 대화 기록 창을 예시 대화 파일(JSON)로 연다 — 서버에 묻지 않고 저장하지 않는다(덩어리 3 M3C 그림 — log.png).</summary>
        public const string LogSampleFlag = "-logsample";
        /// <summary>그 실행에서 잠금 화면을 잠그지 않고 보였다 숨긴다(값 없음 — 있으면 켜짐, 덩어리 3 M3C 그림 — lock-screen.png).</summary>
        public const string LockPreviewFlag = "-lockpreview";
        /// <summary>그 실행에서 자비스 확인 창 하나(전원 동작 sleep)를 도구 없이 보였다 닫는다(값 없음 — 있으면 켜짐, 덩어리 3 M3C 그림 — jarvis-confirm.png).</summary>
        public const string JarvisConfirmPreviewFlag = "-jarvisconfirmpreview";
        /// <summary>-mappingwindow로 연 표정·모션 창에서 그 카드가 보이게 스크롤할 카드의 오브젝트 이름(고급 카드 GroupCard·DiagCard — 캐릭터 앱 C13 · 덩어리 3 M3C 그림 — mapping-advanced.png).</summary>
        public const string MappingRevealFlag = "-mappingwindowreveal";

        /// <summary>
        /// -confirmpreview가 받는 이름 — 설정 창 '설정 초기화'·잠그기·서버 다시 시작·내 목소리 등록 지우기·자비스 허용 모두 지우기·언어 바꾸기, 표정·모션 창 만든 것
        /// 지우기·부위 삭제, 대화 기록 창 전체 삭제 실패 줄(캐릭터 앱 C5·C6), '설정 초기화' 카드를 펼친 채 Esc·✕로 닫고 다시 열기(resetclose — C5·C6 검토 후속 I2:
        /// 첫 Esc는 카드만 접고, 다시 열면 카드가 접혀 있다), 설정 창 '저장하지 않고 닫을까요?' 카드(close — 바꾼 것이 없어도 띄운다)와 대화 기록 창 [전체 삭제] 확인
        /// 카드(logdelete — 카드 머리·불투명 판, 캐릭터 앱 C9). 부르는 쪽은 적힌 차례대로 보인다.
        /// </summary>
        public static readonly IReadOnlyList<string> ConfirmPreviewNames = new[] { "reset", "lock", "reboot", "voice", "jarvis", "language", "mapdelete", "mapgroup", "logfail", "resetclose", "close", "logdelete" };
        /// <summary>-panelports가 받는 포트 수의 상한(찾기가 오래 걸리지 않게).</summary>
        public const int MaxPanelPorts = 50;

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

        /// <summary>
        /// -panelports 시작-끝(예: 47990-47993 — 둘 다 1~65535, 끝 ≥ 시작, MaxPanelPorts개 이하) — 맞으면 true와 시작·개수, 없거나 틀리면 false(start·count 0).
        /// 실빌드 확인이 사용자의 실제 관리 패널(3990~4009)을 찾지 않고 스크래치 포트의 가짜 패널을 보게 한다.
        /// </summary>
        public static bool PanelPorts(string[] args, out int start, out int count)
        {
            start = 0;
            count = 0;
            var v = ValueOf(args, PanelPortsFlag);
            if (string.IsNullOrWhiteSpace(v)) return false;
            var parts = v.Split('-');
            if (parts.Length != 2
                || !int.TryParse(parts[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int first)
                || !int.TryParse(parts[1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int last)) return false;
            if (first < 1 || last > 65535 || last < first || last - first + 1 > MaxPanelPorts) return false;
            start = first;
            count = last - first + 1;
            return true;
        }

        /// <summary>-introaction 값 — address·code·details(대소문자 무시), 없거나 모르는 값이면 None.</summary>
        public static IntroDebugAction IntroAction(string[] args)
        {
            var v = ValueOf(args, IntroActionFlag);
            if (string.Equals(v, "address", StringComparison.OrdinalIgnoreCase)) return IntroDebugAction.ChangeAddress;
            if (string.Equals(v, "code", StringComparison.OrdinalIgnoreCase)) return IntroDebugAction.EnterAccessCode;
            if (string.Equals(v, "details", StringComparison.OrdinalIgnoreCase)) return IntroDebugAction.ExpandDetails;
            return IntroDebugAction.None;
        }

        /// <summary>-hangulbreak 값 — modern이면 true(띄어쓰기에서만 끊는다), legacy면 false(글자 사이에서도), 없거나 모르는 값이면 null(에셋 값 그대로). 대소문자 무시.</summary>
        public static bool? ModernHangulBreak(string[] args)
        {
            var v = ValueOf(args, HangulBreakFlag);
            if (string.Equals(v, "modern", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(v, "legacy", StringComparison.OrdinalIgnoreCase)) return false;
            return null;
        }

        /// <summary>-contextmenu가 있는가(대소문자 무시) — 값을 받지 않는 켜기 인자. 메뉴를 띄우기만 하고 항목을 누르지 않는다.</summary>
        public static bool ContextMenu(string[] args) => HasSwitch(args, ContextMenuFlag);

        /// <summary>-logsample 파일 경로 — 없거나 비었으면 null(-uitextdump와 같은 꼴). 파일 읽기와 앞뒤 맞추기는 그리는 쪽(GUI/Log/LogController.Sample).</summary>
        public static string LogSamplePath(string[] args)
        {
            var v = ValueOf(args, LogSampleFlag);
            return string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        }

        /// <summary>-lockpreview가 있는가(대소문자 무시) — 값을 받지 않는 켜기 인자. 잠금 상태·저장값은 그대로다.</summary>
        public static bool LockPreview(string[] args) => HasSwitch(args, LockPreviewFlag);

        /// <summary>-jarvisconfirmpreview가 있는가(대소문자 무시) — 값을 받지 않는 켜기 인자. 도구를 부르지 않고 아무것도 누르지 않는다.</summary>
        public static bool JarvisConfirmPreview(string[] args) => HasSwitch(args, JarvisConfirmPreviewFlag);

        /// <summary>-mappingwindowreveal 카드 이름 — 없거나 비었으면 null(-logsample과 같은 꼴). 카드를 찾아 스크롤하는 것은 부르는 쪽(GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs).</summary>
        public static string MappingRevealCard(string[] args)
        {
            var v = ValueOf(args, MappingRevealFlag);
            return string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        }

        /// <summary>-vadmissing이 있는가(대소문자 무시) — 값을 받지 않는 켜기 인자. 카드의 보임만 바꾸고 파일·마이크·저장값은 그대로다.</summary>
        public static bool VadMissing(string[] args) => HasSwitch(args, VadMissingFlag);

        /// <summary>-guidebuiltin이 있는가(대소문자 무시) — 값을 받지 않는 켜기 인자. 도움말 탭이 원격 설명서·캐시를 읽지 않는다(캐시도 쓰지 않는다).</summary>
        public static bool GuideBuiltIn(string[] args) => HasSwitch(args, GuideBuiltInFlag);

        /// <summary>-confirmpreview 값 — 쉼표로 나눈 이름 가운데 아는 것(ConfirmPreviewNames)만, 소문자로, 적힌 차례대로, 겹치면 한 번. 없거나 아는 이름이 없으면 빈 목록.</summary>
        public static IReadOnlyList<string> ConfirmPreview(string[] args)
        {
            var names = new List<string>();
            var v = ValueOf(args, ConfirmPreviewFlag);
            if (string.IsNullOrWhiteSpace(v)) return names;
            foreach (var raw in v.Split(','))
            {
                var name = raw.Trim().ToLowerInvariant();
                if (name.Length == 0 || names.Contains(name)) continue;
                foreach (var known in ConfirmPreviewNames)
                    if (known == name) { names.Add(name); break; }
            }
            return names;
        }

        /// <summary>값 없는 켜기 인자가 있는가 — 인자 하나가 이름과 같을 때만(다른 인자의 값 글자 안에 든 것은 아니다). 대소문자 무시.</summary>
        static bool HasSwitch(string[] args, string flag)
        {
            if (args == null) return false;
            foreach (var a in args)
                if (string.Equals(a, flag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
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
