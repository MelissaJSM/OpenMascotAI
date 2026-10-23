// ──────────────────────────────────────────────────────────────────────────────
// Notifications/DoNotDisturbRules.cs
// 방해 금지(보고서 F13)의 순수 판정 — 일시 방해 금지(트레이 '먼저 말 걸기 30분·1시간 쉬기', UTC 만료) → 정해 둔 시간대(현지 시각, 자정 넘김 허용) →
// 앞에 있는 창의 프로그램(쉼표 구분 exe 이름, 대소문자·".exe" 무시) 순으로 보고 막힘 사유를 돌려준다. 앞 창 조회(P/Invoke)는 목록이 있을 때만
// 델리게이트로 부른다. 시각 입력("23:00"·"7:30"·"0730"·"7") 해석·표시도 여기. Windows/Watchers/DoNotDisturbGate(리얼톡·알림)와
// 설정창 기타 탭·트레이가 쓴다. 엔진 비의존, EditMode 테스트 대상.
// EN: Pure do-not-disturb decision: temporary snooze (UTC expiry) first, then the scheduled quiet hours (local time, may span midnight),
//     then the foreground program list (comma-separated exe names, case/extension-insensitive; the foreground probe is only called when
//     the list is non-empty). Also parses and formats "HH:mm" input. Used for both RealTalk capture and notification speech.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Globalization;

namespace OpenMascotAI.Notifications
{
    /// <summary>방해 금지로 막힌 까닭(None = 막히지 않음).</summary>
    public enum DndReason
    {
        /// <summary>막히지 않았다.</summary>
        None = 0,
        /// <summary>트레이 '먼저 말 걸기 30분·1시간 쉬기' 중.</summary>
        Snoozed,
        /// <summary>정해 둔 시간대 안.</summary>
        QuietHours,
        /// <summary>목록의 프로그램이 앞에 있다.</summary>
        BusyApp,
    }

    /// <summary>판정 입력 — 설정 값(시간대·목록·일시 방해 금지)과 지금 시각(현지 분·UTC ticks).</summary>
    public readonly struct DndInput
    {
        /// <summary>시간대 사용 여부.</summary>
        public readonly bool ScheduleOn;
        /// <summary>시작·끝 시각(자정부터 분).</summary>
        public readonly int StartMinute, EndMinute;
        /// <summary>지금 현지 시각(자정부터 분).</summary>
        public readonly int NowMinute;
        /// <summary>프로그램 목록 원문(쉼표 구분).</summary>
        public readonly string Apps;
        /// <summary>일시 방해 금지 끝(UTC ticks, 0 = 없음).</summary>
        public readonly long SnoozeUntilUtcTicks;
        /// <summary>지금(UTC ticks).</summary>
        public readonly long NowUtcTicks;

        /// <summary>필드를 그대로 채운다.</summary>
        public DndInput(bool scheduleOn, int startMinute, int endMinute, int nowMinute, string apps, long snoozeUntilUtcTicks, long nowUtcTicks)
        {
            ScheduleOn = scheduleOn;
            StartMinute = startMinute;
            EndMinute = endMinute;
            NowMinute = nowMinute;
            Apps = apps;
            SnoozeUntilUtcTicks = snoozeUntilUtcTicks;
            NowUtcTicks = nowUtcTicks;
        }
    }

    /// <summary>방해 금지 판정과 시각 입력 규칙(순수).</summary>
    public static class DoNotDisturbRules
    {
        /// <summary>하루의 분.</summary>
        public const int MinutesPerDay = 24 * 60;

        static readonly char[] Separators = { ',', ';', '\n', '\r' };

        /// <summary>
        /// 막힘 판정 — 일시 방해 금지 → 시간대(켜져 있을 때만) → 앞 창 프로그램(목록이 있을 때만 foregroundExe를 부른다; null이거나 빈 이름이면
        /// 막지 않는다) 순. 앞의 것이 걸리면 뒤는 보지 않는다.
        /// </summary>
        public static DndReason Judge(in DndInput input, Func<string> foregroundExe)
        {
            if (SnoozeActive(input.SnoozeUntilUtcTicks, input.NowUtcTicks)) return DndReason.Snoozed;
            if (input.ScheduleOn && InQuietHours(input.StartMinute, input.EndMinute, input.NowMinute)) return DndReason.QuietHours;
            if (ParseList(input.Apps).Count == 0 || foregroundExe == null) return DndReason.None;
            return AppMatches(input.Apps, foregroundExe()) ? DndReason.BusyApp : DndReason.None;
        }

        /// <summary>
        /// 시간대 안인가 — [start, end) 반열린 구간(끝 시각부터는 다시 말한다). start &gt; end면 자정을 넘긴다(23:00~07:00).
        /// start == end는 빈 구간(막지 않는다 — "하루 종일"은 트레이 일시 방해 금지나 리얼톡 끄기로 한다).
        /// </summary>
        public static bool InQuietHours(int startMinute, int endMinute, int nowMinute)
        {
            int s = Wrap(startMinute), e = Wrap(endMinute), n = Wrap(nowMinute);
            if (s == e) return false;
            return s < e ? n >= s && n < e : n >= s || n < e;
        }

        /// <summary>현지 시각 → 자정부터 분(초는 버린다).</summary>
        public static int MinuteOfDay(DateTime local) => local.Hour * 60 + local.Minute;

        /// <summary>일시 방해 금지 중인가 — 끝 시각(UTC ticks)이 지금보다 뒤일 때(0 = 없음).</summary>
        public static bool SnoozeActive(long untilUtcTicks, long nowUtcTicks) => untilUtcTicks > 0 && untilUtcTicks > nowUtcTicks;

        /// <summary>남은 분(올림) — 끝났거나 없으면 0. 트레이 항목의 "(n분 남음)"에 쓴다.</summary>
        public static int SnoozeRemainingMinutes(long untilUtcTicks, long nowUtcTicks)
        {
            if (!SnoozeActive(untilUtcTicks, nowUtcTicks)) return 0;
            return (int)Math.Ceiling(TimeSpan.FromTicks(untilUtcTicks - nowUtcTicks).TotalMinutes);
        }

        /// <summary>지금부터 minutes분 뒤의 끝 시각(UTC ticks).</summary>
        public static long SnoozeUntil(long nowUtcTicks, int minutes) => nowUtcTicks + TimeSpan.FromMinutes(minutes).Ticks;

        /// <summary>
        /// 트레이 '먼저 말 걸기 30분·1시간 쉬기' 토글 — 같은 길이로 켜 둔 일시 방해 금지가 아직 살아 있으면 끄고(0·0), 아니면(꺼져 있거나 다른 길이·만료) 지금부터
        /// minutes분으로 켠다. 켜졌으면 true.
        /// </summary>
        public static bool ToggleSnooze(ref long untilUtcTicks, ref int snoozeMinutes, int minutes, long nowUtcTicks)
        {
            if (snoozeMinutes == minutes && SnoozeActive(untilUtcTicks, nowUtcTicks))
            {
                untilUtcTicks = 0;
                snoozeMinutes = 0;
                return false;
            }
            untilUtcTicks = SnoozeUntil(nowUtcTicks, minutes);
            snoozeMinutes = minutes;
            return true;
        }

        /// <summary>그 길이(minutes)로 켜 둔 일시 방해 금지의 남은 분 — 다른 길이로 켰거나 꺼졌으면 0(트레이 항목의 체크·남은 시간).</summary>
        public static int SnoozeRemainingFor(long untilUtcTicks, int snoozeMinutes, int minutes, long nowUtcTicks)
            => snoozeMinutes == minutes ? SnoozeRemainingMinutes(untilUtcTicks, nowUtcTicks) : 0;

        /// <summary>프로그램 목록 원문 → 비교용 이름 목록(쉼표·세미콜론·줄바꿈 구분, 앞뒤 공백 제거, 소문자, ".exe" 제거, 빈 항목·중복 제거).</summary>
        public static List<string> ParseList(string csv)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(csv)) return result;
            foreach (var raw in csv.Split(Separators))
            {
                var name = NormalizeExe(raw);
                if (name.Length > 0 && !result.Contains(name)) result.Add(name);
            }
            return result;
        }

        /// <summary>앞 창 프로그램(exeName)이 목록에 있는가 — 이름이 통째로 같아야 한다(대소문자·".exe" 무시). 목록·이름이 비면 false.</summary>
        public static bool AppMatches(string csv, string exeName)
        {
            var exe = NormalizeExe(exeName);
            if (exe.Length == 0) return false;
            return ParseList(csv).Contains(exe);
        }

        /// <summary>비교용 프로그램 이름 — 앞뒤 공백 제거, 소문자, 끝의 ".exe" 제거. null은 "".</summary>
        public static string NormalizeExe(string name)
        {
            var n = (name ?? "").Trim().ToLowerInvariant();
            if (n.EndsWith(".exe", StringComparison.Ordinal)) n = n.Substring(0, n.Length - 4).TrimEnd();
            return n;
        }

        /// <summary>
        /// 시각 입력 해석 — "HH:mm"·"H:mm"·"HHmm"(4자리)·"H"·"HH"(정각). 시 0~24("24:00"은 자정 0), 분 0~59. 그 밖은 false.
        /// </summary>
        public static bool TryParseTime(string text, out int minute)
        {
            minute = 0;
            var t = (text ?? "").Trim();
            if (t.Length == 0) return false;
            int hour, min;
            int colon = t.IndexOf(':');
            if (colon >= 0)
            {
                if (!TryDigits(t.Substring(0, colon), 1, 2, out hour) || !TryDigits(t.Substring(colon + 1), 2, 2, out min)) return false;
            }
            else if (t.Length == 4)
            {
                if (!TryDigits(t.Substring(0, 2), 2, 2, out hour) || !TryDigits(t.Substring(2), 2, 2, out min)) return false;
            }
            else
            {
                if (!TryDigits(t, 1, 2, out hour)) return false;
                min = 0;
            }
            if (min > 59 || hour > 24 || (hour == 24 && min != 0)) return false;
            minute = hour == 24 ? 0 : hour * 60 + min;
            return true;
        }

        /// <summary>자정부터 분 → "HH:mm"(하루 범위로 접는다).</summary>
        public static string FormatTime(int minute)
        {
            int m = Wrap(minute);
            return (m / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (m % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        /// <summary>분을 0~1439로 접는다.</summary>
        static int Wrap(int minute)
        {
            int m = minute % MinutesPerDay;
            return m < 0 ? m + MinutesPerDay : m;
        }

        /// <summary>숫자만으로 된 minLen~maxLen 글자를 정수로.</summary>
        static bool TryDigits(string s, int minLen, int maxLen, out int value)
        {
            value = 0;
            if (s == null || s.Length < minLen || s.Length > maxLen) return false;
            foreach (char c in s)
            {
                if (c < '0' || c > '9') return false;
                value = value * 10 + (c - '0');
            }
            return true;
        }
    }
}
