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
        /// <summary>timer | alarm | reminder</summary>
        public string Kind;
        public string Label;
        public DateTime Due;
        /// <summary>예약한 시각 — 타이머 길이(Due - Created) 계산용. 구 저장 파일에는 없어서 MinValue일 수 있다.</summary>
        public DateTime Created;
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
        public const string KindTimer = "timer", KindAlarm = "alarm", KindReminder = "reminder";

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

        /// <summary>"HH:mm"·"H:mm"·"HHmm" 시각. 오늘 그 시각이 이미 지났으면 내일로 잡는다.</summary>
        public TimerEntry AddAlarm(string time, string label, DateTime now)
        {
            ParseHourMinute(time, out int h, out int m);
            var due = new DateTime(now.Year, now.Month, now.Day, h, m, 0, now.Kind);
            if (due <= now) due = due.AddDays(1);
            lock (_gate) return Add(KindAlarm, Label(label, "알람"), due, now);
        }

        /// <summary>"yyyy-MM-dd HH:mm"(T 구분자·초 포함 허용) 또는 연도 없는 "MM-dd HH:mm"(지났으면 내년).</summary>
        public TimerEntry AddReminder(string when, string text, DateTime now)
        {
            var due = ParseDateTime(when, now);   // 파싱 예외는 락 밖에서 던진다
            lock (_gate) return Add(KindReminder, Label(text, "알림"), due, now);
        }

        static string Label(string raw, string fallback) => string.IsNullOrWhiteSpace(raw) ? fallback : raw.Trim();

        /// <summary>락을 잡은 채로만 부른다.</summary>
        TimerEntry Add(string kind, string label, DateTime due, DateTime now)
        {
            var e = new TimerEntry { Id = _nextId++.ToString(CultureInfo.InvariantCulture), Kind = kind, Label = label, Due = due, Created = now };
            _entries.Add(e);
            Sort();
            Save();
            return e;
        }

        // ── 만료·취소 ───────────────────────────────────────────────────────
        /// <summary>만료된 항목을 목록에서 빼서 돌려준다(빠른 순서대로). 호출자가 알림을 띄운다.</summary>
        public List<TimerEntry> PopDue(DateTime now)
        {
            lock (_gate)
            {
                var due = new List<TimerEntry>();
                for (int i = _entries.Count - 1; i >= 0; i--)
                {
                    if (_entries[i].Due > now) continue;
                    due.Add(_entries[i]);
                    _entries.RemoveAt(i);
                }
                if (due.Count > 0) { due.Reverse(); Save(); }
                return due;
            }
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
                    sb.Append('[').Append(e.Id).Append("] ").Append(KindName(e.Kind)).Append(' ').Append(e.Label)
                      .Append(" — ").Append(e.Due.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture))
                      .Append(" (").Append(Remaining(e.Due - now)).Append(" 남음)");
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
            string label = string.IsNullOrEmpty(e.Label) ? KindName(e.Kind) : e.Label;
            return "'" + label + "' 시간이 됐어요 (" + DueDetail(e) + ")";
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
                    });
                File.WriteAllText(_file, JarvisJson.Write(list), Encoding.UTF8);
            }
            catch (Exception) { /* 디스크가 막혀도 메모리 상태는 살려둔다 — 다음 변경에서 다시 시도 */ }
        }
    }
}
