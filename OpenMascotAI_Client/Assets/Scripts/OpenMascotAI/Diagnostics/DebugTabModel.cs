using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace OpenMascotAI.Diagnostics
{
    /// <summary>디버그 탭 표시 문자열 조립 — 엔진 비의존(EditMode 테스트). 값이 없으면 <see cref="Dash"/>.</summary>
    public static class DebugTabModel
    {
        public const string Dash = "—";
        public const int MaxLines = 200;       // 탭 본문에 그리는 최신 줄 수
        public const int MaxLineChars = 300;   // 한 줄 최대 글자 수(TMP 정점 한계 방어)
        public const int MaxTotalChars = 14000;   // TMP 메시 한계(≈16k 글자) 방어 — 이 예산을 넘기면 더 오래된 줄부터 버린다
        public const string EmptyText = "(로그 없음)";
        // 레벨 색(UiTheme: TextSecondary / TextPrimary / 경고 호박색 / Danger)
        public const string VerboseHex = "8B90A8", LogHex = "E8EAF2", WarningHex = "FFC857", ErrorHex = "FF5F57";

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string FormatFps(float smoothedDeltaSeconds)
        {
            if (!(smoothedDeltaSeconds > 0f)) return Dash;
            return string.Format(Inv, "{0:0} ({1:0.0} ms)", 1f / smoothedDeltaSeconds, smoothedDeltaSeconds * 1000f);
        }

        public static string FormatMemory(long allocatedBytes, long managedBytes)
            => string.Format(Inv, "할당 {0} MB / 관리힙 {1} MB", allocatedBytes / (1024L * 1024), managedBytes / (1024L * 1024));

        public static string FormatCharacter(string id, string kind)
            => string.IsNullOrEmpty(id) ? Dash : id + " (" + kind + ")";

        public static string FormatPositionScale(bool has, float x, float y, float factor)
            => has ? string.Format(Inv, "({0:0.0}, {1:0.0})  ×{2:0.00}", x, y, factor) : Dash;

        public static string FormatScreenBounds(bool has, float xMin, float xMax, float yMin, float yMax)
            => has ? string.Format(Inv, "x {0:0}~{1:0}, y {2:0}~{3:0}", xMin, xMax, yMin, yMax) : Dash;

        public static string FormatFocus(bool? programFocus)
            => programFocus == null ? Dash : (programFocus.Value ? "프로그램 집중 모드" : "윈도우 집중 모드");

        /// <summary>집중 모드 + 유휴 렌더 간격(IdleRenderRules.Describe 문자열). 간격 설명이 비면 집중 모드만.</summary>
        public static string FormatFocus(bool? programFocus, string renderDescription)
            => programFocus == null || string.IsNullOrEmpty(renderDescription) ? FormatFocus(programFocus) : FormatFocus(programFocus) + " · " + renderDescription;

        public static string FormatMouse(int x, int y, bool onCharacter)
            => string.Format(Inv, "({0}, {1})  캐릭터 위: {2}", x, y, onCharacter ? "예" : "아니오");

        public static string FormatHitPart(string partId) => string.IsNullOrEmpty(partId) ? Dash : partId;

        public static string LevelTag(DebugLogLevel l)
            => l == DebugLogLevel.Verbose ? "V" : l == DebugLogLevel.Log ? "L" : l == DebugLogLevel.Warning ? "W" : "E";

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
