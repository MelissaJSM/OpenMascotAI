// ──────────────────────────────────────────────────────────────────────────────
// Diagnostics/DebugTabModel.cs
// 설정창 디버그 탭(지금 이름 '개발자 도구' — 고급 전용)의 표시 문자열 조립(순수 함수) — FPS·메모리·캐릭터·좌표·포커스 줄과 로그 본문(TMP 리치 텍스트/평문),
// 탭 맨 위 경고 한 줄(공통 §4-1 — 기록에 대화 내용이 섞인다, 스펙 2026-10-16 character-app-ui §3-8, 캐릭터 앱 C4d).
// DebugTabController가 매 갱신마다 부른다. 로그 항목 형식은 DebugLogBuffer, 문구는 Loc.
// EN: Pure string formatting for the settings window's debug tab (status lines plus the TMP rich-text / plain log body).
//     Called by DebugTabController on every refresh; engine-free so EditMode tests cover it.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Diagnostics
{
    /// <summary>디버그 탭 표시 문자열 조립 — 엔진 비의존(EditMode 테스트). 값이 없으면 <see cref="Dash"/>.</summary>
    public static class DebugTabModel
    {
        /// <summary>값이 없을 때 표시하는 대시.</summary>
        public const string Dash = "—";
        /// <summary>로그 본문에 그리는 최신 줄 수 상한.</summary>
        public const int MaxLines = 200;       // 탭 본문에 그리는 최신 줄 수
        /// <summary>한 줄 최대 글자 수 — 초과분은 FormatLine이 "…"로 자른다.</summary>
        public const int MaxLineChars = 300;   // 한 줄 최대 글자 수(TMP 정점 한계 방어)
        /// <summary>로그 본문 누적 글자 예산 — RenderRichText가 이 안에 들도록 오래된 줄을 버린다.</summary>
        public const int MaxTotalChars = 14000;   // TMP 메시 한계(≈16k 글자) 방어 — 이 예산을 넘기면 더 오래된 줄부터 버린다
        /// <summary>앱 기록이 하나도 없을 때의 본문 문구(카드 이름 '앱 기록' — 옛 '로그', 캐릭터 앱 C4d).</summary>
        public static string EmptyText => Loc.T("(기록 없음)");
        /// <summary>탭 맨 위 경고 한 줄 — 문제를 알릴 때 쓰는 화면이고 아래 기록에 대화 내용이 들어 있을 수 있다(공통 §4-1, 스펙 §3-8).</summary>
        public static string WarningText => Loc.T("문제를 알릴 때 쓰는 화면이에요. 아래 기록에는 대화 내용이 들어 있을 수 있으니 공유하기 전에 확인해 주세요.");
        /// <summary>레벨별 글자색(hex, '#' 없음) — RenderRichText의 color 태그에 쓴다.</summary>
        // 레벨 색(UiTheme: TextSecondary / TextPrimary / 경고 호박색 / Danger)
        public const string VerboseHex = "8B90A8", LogHex = "E8EAF2", WarningHex = "FFC857", ErrorHex = "FF5F57";

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>"60 (16.7 ms)" 꼴 — 평활 프레임 시간(초)에서 FPS와 ms를 만든다. 0 이하·NaN이면 Dash.</summary>
        public static string FormatFps(float smoothedDeltaSeconds)
        {
            if (!(smoothedDeltaSeconds > 0f)) return Dash;
            return string.Format(Inv, "{0:0} ({1:0.0} ms)", 1f / smoothedDeltaSeconds, smoothedDeltaSeconds * 1000f);
        }

        /// <summary>메모리 줄 — 총 할당(Profiler.GetTotalAllocatedMemoryLong)과 관리 힙(GC.GetTotalMemory)을 MB 정수로.</summary>
        public static string FormatMemory(long allocatedBytes, long managedBytes)
            => Loc.F("할당 {0} MB / 관리힙 {1} MB", allocatedBytes / (1024L * 1024), managedBytes / (1024L * 1024));

        /// <summary>"id (kind)" — 현재 캐릭터 id와 종류(2D/3D). id가 비면 Dash.</summary>
        public static string FormatCharacter(string id, string kind)
            => string.IsNullOrEmpty(id) ? Dash : id + " (" + kind + ")";

        /// <summary>캐릭터 위치·배율 줄 "(x, y)  ×f". has=false(캐릭터 없음)면 Dash.</summary>
        public static string FormatPositionScale(bool has, float x, float y, float factor)
            => has ? string.Format(Inv, "({0:0.0}, {1:0.0})  ×{2:0.00}", x, y, factor) : Dash;

        /// <summary>화면 이동 한계 줄 "x min~max, y min~max". has=false면 Dash.</summary>
        public static string FormatScreenBounds(bool has, float xMin, float xMax, float yMin, float yMax)
            => has ? string.Format(Inv, "x {0:0}~{1:0}, y {2:0}~{3:0}", xMin, xMax, yMin, yMax) : Dash;

        /// <summary>포커스 모드 줄 — true 프로그램 집중, false 윈도우 집중, null(미판정) Dash.</summary>
        public static string FormatFocus(bool? programFocus)
            => programFocus == null ? Dash : (programFocus.Value ? Loc.T("프로그램 집중 모드") : Loc.T("윈도우 집중 모드"));

        /// <summary>마우스 줄 — 화면 좌표와 캐릭터 위에 있는지 여부.</summary>
        public static string FormatMouse(int x, int y, bool onCharacter)
            => Loc.F("({0}, {1})  캐릭터 위: {2}", x, y, onCharacter ? Loc.T("예") : Loc.T("아니오"));

        /// <summary>마우스가 닿은 파츠 id — 없으면 Dash.</summary>
        public static string FormatHitPart(string partId) => string.IsNullOrEmpty(partId) ? Dash : partId;

        /// <summary>레벨 한 글자 태그(V/L/W/E) — FormatLine의 "[V]" 부분.</summary>
        public static string LevelTag(DebugLogLevel l)
            => l == DebugLogLevel.Verbose ? "V" : l == DebugLogLevel.Log ? "L" : l == DebugLogLevel.Warning ? "W" : "E";

        /// <summary>레벨 → 글자색 hex(VerboseHex 등). 알 수 없는 값은 ErrorHex.</summary>
        public static string LevelHex(DebugLogLevel l)
            => l == DebugLogLevel.Verbose ? VerboseHex : l == DebugLogLevel.Log ? LogHex : l == DebugLogLevel.Warning ? WarningHex : ErrorHex;

        /// <summary>"HH:mm:ss.fff [V] 메시지" — 줄바꿈은 공백으로, MaxLineChars 초과는 "…"로 절단.</summary>
        public static string FormatLine(DebugLogEntry e)
        {
            var msg = (e.Message ?? "").Replace("\r", "").Replace('\n', ' ');
            if (msg.Length > MaxLineChars) msg = msg.Substring(0, MaxLineChars - 1) + "…";
            return e.Time.ToString("HH:mm:ss.fff", Inv) + " [" + LevelTag(e.Level) + "] " + msg;
        }

        /// <summary>
        /// 탭 본문용 TMP 리치 텍스트 — 최신 MaxLines줄까지, 그리고 누적 글자 수가 MaxTotalChars를 넘지 않도록
        /// 더 오래된 줄부터 버린다(최신 줄은 그 한 줄만으로 예산을 넘겨도 항상 포함). 줄마다 레벨 색. 비어 있으면 EmptyText.
        /// 대상 TMP는 richText=true, parseCtrlCharacters=false 여야 한다(백슬래시 시퀀스가 제어문자로 바뀌는 것을 막는다).
        /// </summary>
        public static string RenderRichText(IReadOnlyList<DebugLogEntry> entries)
        {
            if (entries == null || entries.Count == 0) return EmptyText;
            int lower = Math.Max(0, entries.Count - MaxLines);
            int last = entries.Count - 1;
            int start = last;
            int total = 0;
            for (int i = last; i >= lower; i--)
            {
                int len = FormatLine(entries[i]).Length;
                if (i != last && total + len > MaxTotalChars) break;
                total += len;
                start = i;
            }
            var sb = new StringBuilder();
            for (int i = start; i < entries.Count; i++)
            {
                var e = entries[i];
                sb.Append("<color=#").Append(LevelHex(e.Level)).Append('>')
                  .Append(Escape(FormatLine(e))).Append("</color>\n");
            }
            return sb.ToString();
        }

        /// <summary>[복사]용 평문 — 전부, 태그 없음.</summary>
        public static string RenderPlainText(IReadOnlyList<DebugLogEntry> entries)
        {
            var sb = new StringBuilder();
            if (entries != null)
                for (int i = 0; i < entries.Count; i++) sb.Append(FormatLine(entries[i])).Append('\n');
            return sb.ToString();
        }

        /// <summary>메시지 속 '&lt;'가 TMP 태그로 해석되지 않게 폭 0 공백을 끼운다.</summary>
        static string Escape(string s) => s.Replace("<", "<\u200B");
    }
}
