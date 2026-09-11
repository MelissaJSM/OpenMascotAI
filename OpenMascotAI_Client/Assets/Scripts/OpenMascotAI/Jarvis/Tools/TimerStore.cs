using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>예약 하나 — 타이머(상대 시간)·알람(시각)·리마인더(날짜+시각)를 같은 구조로 다룬다.</summary>
    public sealed class TimerEntry
    {
        public string Id;
        /// <summary>timer | alarm | reminder | pomodoro</summary>
        public string Kind;
        public string Label;
        public DateTime Due;
        /// <summary>예약한 시각 — 타이머 길이(Due - Created) 계산용. 구 저장 파일에는 없어서 MinValue일 수 있다.</summary>
        public DateTime Created;
        /// <summary>none | daily | weekdays | weekly — 알람·리마인더만. 구 저장 파일은 none.</summary>
        public string Repeat = TimerStore.RepeatNone;
        public bool IsRepeating => !string.IsNullOrEmpty(Repeat) && Repeat != TimerStore.RepeatNone;
        // ── 포모도로 전용 ──
        public int WorkMin, BreakMin, Cycles, CyclesLeft;
        /// <summary>true = 지금 휴식 단계(다음 만료가 "휴식 끝"). PopDue가 돌려주는 복사본에서는 "방금 끝난 단계"가 휴식인지.</summary>
        public bool InBreak;

        public TimerEntry Clone() => (TimerEntry)MemberwiseClone();
    }

    /// <summary>
    /// 타이머·알람·리마인더 영속 저장소(JSON 한 파일). 앱을 껐다 켜도 남아야 하므로 변경 때마다 곧바로 쓴다.
    /// 시각 계산에 "지금"을 인자로 받는다 — 테스트가 시계를 고정할 수 있고, 만료 검사(PopDue)도 같은 규칙을 쓴다.
    ///
    /// **스레드 안전**: 만료 검사(PopDue)는 호스트의 메인스레드 Tick이, 추가·취소·조회는 도구(스레드풀)가 부른다.
    /// 같은 List를 두 스레드가 동시에 만지면 목록이 깨지거나 저장 파일이 반쯤 쓰인다 — 공개 멤버 전부를
    /// 하나의 락(_gate)으로 감싼다(파일 저장도 락 안에서 — 동시 쓰기 금지).
    /// </summary>
    public sealed class TimerStore
    {
        public const string KindTimer = "timer", KindAlarm = "alarm", KindReminder = "reminder", KindPomodoro = "pomodoro";
        public const string RepeatNone = "none", RepeatDaily = "daily", RepeatWeekdays = "weekdays", RepeatWeekly = "weekly";
        public const string PomodoroLabel = "포모도로";
        static readonly string[] KoreanWeekdays = { "일", "월", "화", "수", "목", "금", "토" };

        readonly string _file;
        readonly object _gate = new object();
        readonly List<TimerEntry> _entries = new List<TimerEntry>();
        int _nextId = 1;

        public TimerStore(string file) { _file = file; lock (_gate) Load(); }

        /// <summary>만료 시각 오름차순 스냅샷 — 훑는 동안 다른 스레드가 목록을 바꿔도 안전하다.</summary>
        public IReadOnlyList<TimerEntry> Entries { get { lock (_gate) return _entries.ToArray(); } }

        // ── 추가 ────────────────────────────────────────────────────────────
        /// <summary>지금부터 <paramref name="seconds"/>초 뒤.</summary>
        public TimerEntry AddTimer(int seconds, string label, DateTime now)
        {
            if (seconds <= 0) throw new ArgumentException("타이머는 1초 이상이어야 해요");
            lock (_gate) return Add(KindTimer, Label(label, "타이머"), now.AddSeconds(seconds), now);
        }

        public TimerEntry AddAlarm(string time, string label, DateTime now) => AddAlarm(time, label, null, now);

        /// <summary>"HH:mm"·"H:mm"·"HHmm" 시각. 오늘 그 시각이 이미 지났으면 내일로. repeat(daily/weekdays/weekly)는 만료 뒤 재예약된다.</summary>
        public TimerEntry AddAlarm(string time, string label, string repeat, DateTime now)
        {
            ParseHourMinute(time, out int h, out int m);
            var rep = NormalizeRepeat(repeat);
            var due = new DateTime(now.Year, now.Month, now.Day, h, m, 0, now.Kind);
            if (due <= now) due = due.AddDays(1);
            due = FirstOccurrence(due, rep);
            lock (_gate) return Add(KindAlarm, Label(label, "알람"), due, now, rep);
        }

        public TimerEntry AddReminder(string when, string text, DateTime now) => AddReminder(when, text, null, now);

        /// <summary>"yyyy-MM-dd HH:mm"(T 구분자·초 포함 허용) 또는 연도 없는 "MM-dd HH:mm"(지났으면 내년). repeat는 AddAlarm과 같다.</summary>
        public TimerEntry AddReminder(string when, string text, string repeat, DateTime now)
        {
            var due = ParseDateTime(when, now);   // 파싱 예외는 락 밖에서 던진다
            var rep = NormalizeRepeat(repeat);
            due = FirstOccurrence(due, rep);
            lock (_gate) return Add(KindReminder, Label(text, "알림"), due, now, rep);
        }

        /// <summary>포모도로 시작 — 한 번에 하나만(기존 것은 지운다). 첫 만료 = 집중 끝.</summary>
        public TimerEntry AddPomodoro(int workMin, int breakMin, int cycles, DateTime now)
        {
            if (workMin <= 0 || breakMin <= 0 || cycles <= 0) throw new ArgumentException("포모도로 시간·횟수는 1 이상이어야 해요");
            lock (_gate)
            {
                _entries.RemoveAll(x => x.Kind == KindPomodoro);
                var e = new TimerEntry
                {
                    Kind = KindPomodoro, Label = PomodoroLabel, Due = now.AddMinutes(workMin), Created = now,
                    WorkMin = workMin, BreakMin = breakMin, Cycles = cycles, CyclesLeft = cycles, InBreak = false,
                };
                return Insert(e);
            }
        }

        /// <summary>빈 값·null은 none. 대소문자 무시. 모르는 값은 ArgumentException(도구가 bad_arg로 돌려준다).</summary>
        public static string NormalizeRepeat(string raw)
        {
            var r = (raw ?? "").Trim().ToLowerInvariant();
            switch (r)
            {
                case "": case RepeatNone: return RepeatNone;
                case RepeatDaily: case RepeatWeekdays: case RepeatWeekly: return r;
                default: throw new ArgumentException("반복 주기를 알아듣지 못했어요: " + raw + " (daily / weekdays / weekly)");
            }
        }

        /// <summary>weekdays인데 첫 시각이 토·일이면 다음 월요일 같은 시각으로.</summary>
        static DateTime FirstOccurrence(DateTime due, string repeat)
        {
            if (repeat != RepeatWeekdays) return due;
            while (due.DayOfWeek == DayOfWeek.Saturday || due.DayOfWeek == DayOfWeek.Sunday) due = due.AddDays(1);
            return due;
        }

        /// <summary>due 다음 회차 중 now보다 뒤인 첫 시각 — 여러 회차를 놓쳤어도 한 번만 통보하고 미래로 건너뛴다.</summary>
        public static DateTime NextOccurrence(DateTime due, string repeat, DateTime now)
        {
            var d = due;
            do
            {
                d = repeat == RepeatWeekly ? d.AddDays(7) : d.AddDays(1);
                if (repeat == RepeatWeekdays)
                    while (d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday) d = d.AddDays(1);
            } while (d <= now);
            return d;
        }

        /// <summary>목록 표시·성공 문구용 반복 표식: " (매일)" / " (평일)" / " (매주 금요일)". 반복 아니면 빈 문자열.</summary>
        public static string RepeatTag(TimerEntry e)
        {
            if (e == null || !e.IsRepeating) return "";
            switch (e.Repeat)
            {
                case RepeatDaily: return " (매일)";
                case RepeatWeekdays: return " (평일)";
                case RepeatWeekly: return " (매주 " + KoreanWeekdays[(int)e.Due.DayOfWeek] + "요일)";
                default: return "";
            }
        }

        static string Label(string raw, string fallback) => string.IsNullOrWhiteSpace(raw) ? fallback : raw.Trim();

        /// <summary>락을 잡은 채로만 부른다.</summary>
        TimerEntry Add(string kind, string label, DateTime due, DateTime now, string repeat = RepeatNone)
            => Insert(new TimerEntry { Kind = kind, Label = label, Due = due, Created = now, Repeat = repeat ?? RepeatNone });

        /// <summary>id 부여·추가·정렬·저장. 락을 잡은 채로만 부른다.</summary>
        TimerEntry Insert(TimerEntry e)
        {
            e.Id = _nextId++.ToString(CultureInfo.InvariantCulture);
            _entries.Add(e);
            Sort();
            Save();
            return e;
        }

        // ── 만료·취소 ───────────────────────────────────────────────────────
        /// <summary>
        /// 만료된 항목을 돌려준다(빠른 순서대로). 호출자가 알림을 띄운다.
        /// 일회성은 목록에서 빠지고, 반복 알림·포모도로는 남은 채 다음 시각으로 옮겨진다 — 돌려주는 것은
        /// 그 회차의 복사본(Due·단계가 통보 시점 값)이다.
        /// </summary>
        public List<TimerEntry> PopDue(DateTime now)
        {
            lock (_gate)
            {
                var due = new List<TimerEntry>();
                for (int i = _entries.Count - 1; i >= 0; i--)
                {
                    var e = _entries[i];
                    if (e.Due > now) continue;
                    if (e.Kind == KindPomodoro)
                    {
                        due.Add(AdvancePomodoro(e, now, out bool finished));
                        if (finished) _entries.RemoveAt(i);
                    }
                    else if (e.IsRepeating)
                    {
                        due.Add(e.Clone());
                        e.Due = NextOccurrence(e.Due, e.Repeat, now);
                    }
                    else
                    {
                        due.Add(e);
                        _entries.RemoveAt(i);
                    }
                }
                if (due.Count > 0) { due.Reverse(); Sort(); Save(); }
                return due;
            }
        }

        /// <summary>
        /// 포모도로 단계 전환. 돌려주는 복사본의 InBreak = "방금 끝난 단계가 휴식이었나", CyclesLeft = 전환 뒤 값
        /// (DueAnnouncement가 이 둘로 문구를 만든다). 마지막 휴식이 끝나면 finished=true.
        /// </summary>
        static TimerEntry AdvancePomodoro(TimerEntry e, DateTime now, out bool finished)
        {
            var fired = e.Clone();
            finished = false;
            if (!e.InBreak)
            {
                e.InBreak = true;
                e.Due = now.AddMinutes(e.BreakMin);
            }
            else
            {
                e.CyclesLeft--;
                if (e.CyclesLeft <= 0) finished = true;
                else { e.InBreak = false; e.Due = now.AddMinutes(e.WorkMin); }
            }
            fired.CyclesLeft = e.CyclesLeft;
            return fired;
        }

        /// <summary>
        /// id 완전 일치 우선, 없으면 라벨 완전 일치, 그다음 라벨 부분 일치 하나를 지운다.
        /// 숫자만으로 된 질의는 부분 일치를 쓰지 않는다 — "1"이 "회의 1차"를 지우면 안 된다.
        /// </summary>
        public bool Cancel(string idOrLabel)
        {
            var q = (idOrLabel ?? "").Trim();
            if (q.Length == 0) return false;
            lock (_gate)
            {
                int idx = _entries.FindIndex(e => string.Equals(e.Id, q, StringComparison.OrdinalIgnoreCase));
                if (idx < 0) idx = _entries.FindIndex(e => string.Equals(e.Label, q, StringComparison.OrdinalIgnoreCase));
                if (idx < 0 && !AllDigits(q))
                    idx = _entries.FindIndex(e => (e.Label ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
                if (idx < 0) return false;
                _entries.RemoveAt(idx);
                Save();
                return true;
            }
        }

        // ── 표시 ────────────────────────────────────────────────────────────
        public string Format(DateTime now)
        {
            lock (_gate)
            {
                if (_entries.Count == 0) return "(예약된 타이머·알람이 없어요)";
                var sb = new StringBuilder();
                for (int i = 0; i < _entries.Count; i++)
                {
                    var e = _entries[i];
                    if (i > 0) sb.Append('\n');
                    if (e.Kind == KindPomodoro)
                    {
                        sb.Append('[').Append(e.Id).Append("] 포모도로 — ").Append(e.InBreak ? "휴식" : "집중").Append(' ')
                          .Append(e.Cycles - e.CyclesLeft + 1).Append('/').Append(e.Cycles)
                          .Append(" (").Append(e.Due.ToString("HH:mm", CultureInfo.InvariantCulture)).Append("에 ")
                          .Append(e.InBreak ? "집중" : "휴식").Append(", ").Append(Remaining(e.Due - now)).Append(" 남음)");
                        continue;
                    }
                    sb.Append('[').Append(e.Id).Append("] ").Append(KindName(e.Kind)).Append(' ').Append(e.Label)
                      .Append(" — ").Append(e.Due.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture))
                      .Append(" (").Append(Remaining(e.Due - now)).Append(" 남음)").Append(RepeatTag(e));
                }
                return sb.ToString();
            }
        }

        /// <summary>
        /// 만료 통보 문구. 서버 알림 프롬프트(notification.py)에는 이 문자열 하나만 전달되므로
        /// 종류·길이가 빠지면 모델이 지어낸다 — 2026-08-26 실측에서 30초 타이머를 "1분짜리 타이머"라고 말했다.
        /// </summary>
        public static string DueAnnouncement(TimerEntry e)
        {
            if (e == null) return "";
            if (e.Kind == KindPomodoro)
            {
                int cycle = e.Cycles - e.CyclesLeft + 1;
                if (!e.InBreak) return $"'{PomodoroLabel}' 집중 끝났어요, {e.BreakMin}분 쉬세요 ({cycle}/{e.Cycles} 사이클)";
                if (e.CyclesLeft <= 0) return $"'{PomodoroLabel}' {e.Cycles}사이클 모두 끝났어요";
                return $"'{PomodoroLabel}' 휴식 끝, {e.WorkMin}분 집중 시작이에요 ({cycle}/{e.Cycles} 사이클)";
            }
            string label = string.IsNullOrEmpty(e.Label) ? KindName(e.Kind) : e.Label;
            return "'" + label + "' 시간이 됐어요 (" + DueDetail(e) + RepeatSuffix(e) + ")";
        }

        /// <summary>통보 괄호 안 반복 표기 — 모델이 "매일인지"를 지어내지 않게 실어 보낸다.</summary>
        static string RepeatSuffix(TimerEntry e)
        {
            var tag = RepeatTag(e);   // " (매일)" → ", 매일"
            return tag.Length == 0 ? "" : ", " + tag.Substring(2, tag.Length - 3);
        }

        /// <summary>괄호 안 상세 — 타이머는 길이, 알람·알림은 예정 시각. 길이를 모르면(구 저장 파일) 종류만.</summary>
        static string DueDetail(TimerEntry e)
        {
            if (e.Kind != KindAlarm && e.Kind != KindReminder)
            {
                var span = e.Due - e.Created;
                return e.Created > DateTime.MinValue && span.Ticks > 0 ? Duration(span) + " 타이머" : "타이머";
            }
            return e.Due.ToString("HH:mm", CultureInfo.InvariantCulture) + " " + KindName(e.Kind);
        }

        /// <summary>기간 한국어 표기 — Remaining과 달리 0인 자리를 떨군다("1분 0초"가 아니라 "1분").</summary>
        public static string Duration(TimeSpan ts)
        {
            if (ts.Ticks <= 0) return "0초";
            if (ts.TotalDays >= 1) return ts.Hours > 0 ? $"{(int)ts.TotalDays}일 {ts.Hours}시간" : $"{(int)ts.TotalDays}일";
            if (ts.TotalHours >= 1) return ts.Minutes > 0 ? $"{(int)ts.TotalHours}시간 {ts.Minutes}분" : $"{(int)ts.TotalHours}시간";
            if (ts.TotalMinutes >= 1) return ts.Seconds > 0 ? $"{(int)ts.TotalMinutes}분 {ts.Seconds}초" : $"{(int)ts.TotalMinutes}분";
            return $"{ts.Seconds}초";
        }

        public static string KindName(string kind)
        {
            switch (kind)
            {
                case KindAlarm: return "알람";
                case KindReminder: return "알림";
                case KindPomodoro: return "포모도로";
                default: return "타이머";
            }
        }

        /// <summary>남은 시간 한국어 표기 — "N일 M시간" / "N시간 M분" / "N분 S초" / "N초".</summary>
        public static string Remaining(TimeSpan ts)
        {
            if (ts.Ticks <= 0) return "0초";
            if (ts.TotalDays >= 1) return $"{(int)ts.TotalDays}일 {ts.Hours}시간";
            if (ts.TotalHours >= 1) return $"{(int)ts.TotalHours}시간 {ts.Minutes}분";
            if (ts.TotalMinutes >= 1) return $"{(int)ts.TotalMinutes}분 {ts.Seconds}초";
            return $"{ts.Seconds}초";
        }

        // ── 파싱 ────────────────────────────────────────────────────────────
        static void ParseHourMinute(string raw, out int hour, out int minute)
        {
            var t = (raw ?? "").Trim();
            hour = minute = 0;
            if (t.Length == 0) throw new ArgumentException("시각이 비었어요");
            int c = t.IndexOf(':');
            if (c > 0)
            {
                if (!TryNum(t.Substring(0, c), out hour) || !TryNum(t.Substring(c + 1), out minute))
                    throw new ArgumentException("시각을 알아듣지 못했어요: " + t);
            }
            else if (t.Length == 4 && AllDigits(t)) { hour = int.Parse(t.Substring(0, 2), CultureInfo.InvariantCulture); minute = int.Parse(t.Substring(2), CultureInfo.InvariantCulture); }
            else if (t.Length <= 2 && AllDigits(t)) { hour = int.Parse(t, CultureInfo.InvariantCulture); minute = 0; }
            else throw new ArgumentException("시각을 알아듣지 못했어요: " + t);
            if (hour < 0 || hour > 23 || minute < 0 || minute > 59)
                throw new ArgumentException("시각 범위를 벗어났어요: " + t);
        }

        static bool TryNum(string s, out int v)
            => int.TryParse((s ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v);

        static bool AllDigits(string s)
        {
            foreach (char ch in s) if (ch < '0' || ch > '9') return false;
            return true;
        }

        static readonly string[] FullFormats =
        {
            "yyyy-MM-dd HH:mm", "yyyy-MM-dd H:mm", "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTH:mm",
            "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm:ss", "yyyy/MM/dd HH:mm", "yyyy/MM/dd H:mm",
        };
        static readonly string[] MonthDayFormats = { "MM-dd HH:mm", "M-d H:mm", "M-d HH:mm", "MM/dd HH:mm", "M/d H:mm" };

        static DateTime ParseDateTime(string raw, DateTime now)
        {
            var t = (raw ?? "").Trim();
            if (t.Length == 0) throw new ArgumentException("날짜·시각이 비었어요");
            if (DateTime.TryParseExact(t, FullFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
                return d;
            if (DateTime.TryParseExact(t, MonthDayFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var md))
            {
                // 연도가 없으면 올해로 보고, 이미 지난 날짜면 내년으로 민다.
                var due = new DateTime(now.Year, md.Month, md.Day, md.Hour, md.Minute, 0, now.Kind);
                if (due <= now) due = due.AddYears(1);
                return due;
            }
            throw new ArgumentException("날짜·시각을 알아듣지 못했어요: " + t);
        }

        // ── 영속 ────────────────────────────────────────────────────────────
        void Sort() => _entries.Sort((x, y) => x.Due.CompareTo(y.Due));

        /// <summary>생성자 전용 — 락을 잡은 채로 부른다.</summary>
        void Load()
        {
            _entries.Clear();
            try
            {
                if (string.IsNullOrEmpty(_file) || !File.Exists(_file)) return;
                if (!(JarvisJson.Parse(File.ReadAllText(_file, Encoding.UTF8)) is List<object> root)) return;
                int max = 0;
                var noId = new List<TimerEntry>();
                foreach (var item in root)
                {
                    if (!(item is Dictionary<string, object> o)) continue;
                    if (!(Str(o, "due") is string ds)) continue;
                    if (!DateTime.TryParse(ds, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var due)) continue;
                    var e = new TimerEntry { Id = Str(o, "id"), Kind = Str(o, "kind") ?? KindTimer, Label = Str(o, "label") ?? "", Due = due };
                    // created는 나중에 추가된 필드 — 없는 구 파일도 그대로 읽고, 길이 표기만 생략된다.
                    if (Str(o, "created") is string cs
                        && DateTime.TryParse(cs, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var created))
                        e.Created = created;
                    // repeat·포모도로 필드는 2026-09-11에 추가 — 없는 구 파일은 none/0/false로 읽는다.
                    try { e.Repeat = NormalizeRepeat(Str(o, "repeat")); }
                    catch (ArgumentException) { e.Repeat = RepeatNone; }   // 손으로 고친 파일의 모르는 값은 일회성으로
                    e.WorkMin = Num(o, "work_min"); e.BreakMin = Num(o, "break_min");
                    e.Cycles = Num(o, "cycles"); e.CyclesLeft = Num(o, "cycles_left");
                    e.InBreak = o.TryGetValue("in_break", out var ib) && ib is bool b && b;
                    if (string.IsNullOrEmpty(e.Id)) noId.Add(e);
                    else if (int.TryParse(e.Id, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > max) max = n;
                    _entries.Add(e);
                }
                _nextId = max + 1;
                foreach (var e in noId) e.Id = _nextId++.ToString(CultureInfo.InvariantCulture);
                Sort();
            }
            catch (Exception)
            {
                // 손상된 파일 하나가 자비스 전체를 못 쓰게 만들면 안 된다 — 비운 채로 시작하고 다음 저장에서 덮어쓴다.
                _entries.Clear();
                _nextId = 1;
            }
        }

        static string Str(Dictionary<string, object> o, string key) => o.TryGetValue(key, out var v) ? v as string : null;
        static int Num(Dictionary<string, object> o, string key) => o.TryGetValue(key, out var v) && v is double d ? (int)d : 0;

        /// <summary>락을 잡은 채로만 부른다 — 두 스레드가 같은 파일을 동시에 쓰면 반쯤 쓰인 JSON이 남는다.</summary>
        void Save()
        {
            try
            {
                if (string.IsNullOrEmpty(_file)) return;
                var dir = Path.GetDirectoryName(_file);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var list = new List<object>();
                foreach (var e in _entries)
                    list.Add(new Dictionary<string, object>
                    {
                        ["id"] = e.Id, ["kind"] = e.Kind, ["label"] = e.Label,
                        ["due"] = e.Due.ToString("o", CultureInfo.InvariantCulture),
                        ["created"] = e.Created.ToString("o", CultureInfo.InvariantCulture),
                        ["repeat"] = e.Repeat ?? RepeatNone,
                        ["work_min"] = (double)e.WorkMin, ["break_min"] = (double)e.BreakMin,
                        ["cycles"] = (double)e.Cycles, ["cycles_left"] = (double)e.CyclesLeft,
                        ["in_break"] = e.InBreak,
                    });
                File.WriteAllText(_file, JarvisJson.Write(list), Encoding.UTF8);
            }
            catch (Exception) { /* 디스크가 막혀도 메모리 상태는 살려둔다 — 다음 변경에서 다시 시도 */ }
        }
    }
}
