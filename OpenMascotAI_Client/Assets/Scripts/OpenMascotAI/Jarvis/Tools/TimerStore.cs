// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/TimerStore.cs
// 타이머·알람·리마인더·포모도로의 모델(TimerEntry)과 JSON 영속 저장소(timers.json). TimerTools.Service가 하나 만들어 들고,
// 추가·취소·조회는 타이머 도구(스레드풀)가, 만료 검사(PopDue)는 JarvisHost의 메인스레드 Tick이 부른다 — 공개 멤버 전부 락.
// 시각 파싱·반복 재예약·포모도로 단계 전환·통보 문구(DueAnnouncement)까지 순수 로직으로 여기 있어 EditMode 테스트 대상.
// 저장할 때마다 Changed를 알리고(설정창 자비스 탭 목록, F15), 그 목록의 삭제 버튼은 번호가 정확히 같은 것만 지운다(RemoveById).
// 알람·리마인더는 만료 때 돌릴 저장 루틴 이름(Routine, 보고서 F20 — 서버가 판정해 저장된 이름으로 바꿔 보낸 routine 인자)을 함께 남긴다(timers.json "routine").
// EN: Model + JSON store for timers, alarms, reminders and the pomodoro session. Tools add/cancel/list from the thread
//     pool while the host's main-thread Tick pops due entries, so every public member takes one lock. Also holds the
//     time parsing, repeat rescheduling and the Korean announcement strings sent to the LLM.
// ──────────────────────────────────────────────────────────────────────────────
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
        /// <summary>저장소가 매기는 증가 번호(문자열) — cancel_timer의 id_or_label이 먼저 이걸로 맞춘다.</summary>
        public string Id;
        /// <summary>timer | alarm | reminder | pomodoro</summary>
        public string Kind;
        /// <summary>사용자 라벨(없으면 종류 기본 이름 "타이머"/"알람"/"알림").</summary>
        public string Label;
        /// <summary>다음 만료 시각(로컬). 반복·포모도로는 만료 뒤 앞으로 밀린다.</summary>
        public DateTime Due;
        /// <summary>예약한 시각 — 타이머 길이(Due - Created) 계산용. 구 저장 파일에는 없어서 MinValue일 수 있다.</summary>
        public DateTime Created;
        /// <summary>
        /// none | daily | weekdays | weekends | weekly | 요일 목록("mon,wed,fri") — 알람·리마인더. 되풀이 타이머는 "every:초"(TimerStore.IntervalPrefix).
        /// 구 저장 파일은 none.
        /// </summary>
        public string Repeat = TimerStore.RepeatNone;
        /// <summary>반복 예약인가(Repeat가 none이 아님) — 만료 뒤 목록에 남는다.</summary>
        public bool IsRepeating => !string.IsNullOrEmpty(Repeat) && Repeat != TimerStore.RepeatNone;
        /// <summary>
        /// 만료 때 돌릴 저장 루틴 이름(보고서 F20) — 알람·리마인더만, 없으면 null. 서버 routine_schedule이 확인 단계가 없는 루틴만 통과시키고
        /// 저장된 이름으로 바꿔 보낸다. 만료 때 TimerTools.Service가 RoutineDue로 알리고, JarvisHost가 RoutineTools.RunScheduledAsync로 돌린다.
        /// </summary>
        public string Routine;
        // ── 포모도로 전용 ──
        /// <summary>집중 분·휴식 분·총 사이클·남은 사이클(휴식이 끝날 때마다 1 감소).</summary>
        public int WorkMin, BreakMin, Cycles, CyclesLeft;
        /// <summary>true = 지금 휴식 단계(다음 만료가 "휴식 끝"). PopDue가 돌려주는 복사본에서는 "방금 끝난 단계"가 휴식인지.</summary>
        public bool InBreak;

        /// <summary>얕은 복사 — 반복·포모도로 만료 시 "그 회차" 값을 호출자에게 넘기고 원본은 다음 시각으로 옮기기 위해.</summary>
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
        /// <summary>TimerEntry.Kind 값(저장 파일에도 이 문자열로 남는다).</summary>
        public const string KindTimer = "timer", KindAlarm = "alarm", KindReminder = "reminder", KindPomodoro = "pomodoro";
        /// <summary>TimerEntry.Repeat 값 — 모델의 repeat 인자와 같은 철자.</summary>
        public const string RepeatNone = "none", RepeatDaily = "daily", RepeatWeekdays = "weekdays", RepeatWeekly = "weekly";
        /// <summary>주말(토·일) 반복(점검 2026-11-17 T3) — "주말마다"가 weekly로 가 토요일만 울렸다.</summary>
        public const string RepeatWeekends = "weekends";
        /// <summary>되풀이 타이머의 Repeat 값 머리 — "every:1800"(초). set_timer의 repeat=true가 만든다("30분마다").</summary>
        public const string IntervalPrefix = "every:";
        /// <summary>되풀이 타이머의 가장 짧은 간격(초) — 이보다 짧으면 통보가 겹쳐 쌓인다.</summary>
        public const int MinIntervalSeconds = 60;
        /// <summary>요일 목록의 철자(월~일 순서 — 저장·표시 순서) — 모델의 repeat 인자("mon,wed,fri")와 같다.</summary>
        static readonly string[] DayTokens = { "mon", "tue", "wed", "thu", "fri", "sat", "sun" };
        static readonly DayOfWeek[] DayOrder =
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday,
        };
        const int WeekdayMask = (1 << (int)DayOfWeek.Monday) | (1 << (int)DayOfWeek.Tuesday) | (1 << (int)DayOfWeek.Wednesday)
                              | (1 << (int)DayOfWeek.Thursday) | (1 << (int)DayOfWeek.Friday);
        const int WeekendMask = (1 << (int)DayOfWeek.Saturday) | (1 << (int)DayOfWeek.Sunday);
        /// <summary>포모도로 항목의 고정 라벨(취소 시 "포모도로"로 찾는다).</summary>
        public const string PomodoroLabel = "포모도로";
        static readonly string[] KoreanWeekdays = { "일", "월", "화", "수", "목", "금", "토" };   // DayOfWeek 순서(일=0)

        readonly string _file;                                        // timers.json 경로(null/빈 문자열이면 메모리 전용)
        readonly JarvisStoreFile _store;                              // 원자적 쓰기·깨진 파일 격리·못 읽은 원본 보존(D25)
        readonly object _gate = new object();                         // 목록·_nextId·파일 쓰기를 함께 보호하는 단일 락
        readonly List<TimerEntry> _entries = new List<TimerEntry>();  // 항상 Due 오름차순 유지(Sort)
        int _nextId = 1;                                              // 다음에 매길 Id(로드 시 최대값+1)

        /// <summary>file(timers.json)을 읽어 시작한다 — 없으면 빈 목록, 손상되면 원본을 .corrupt 사본으로 옮기고 빈 목록(D25).</summary>
        public TimerStore(string file) { _file = file; _store = new JarvisStoreFile(file); lock (_gate) Load(); }

        /// <summary>만료 시각 오름차순 스냅샷 — 훑는 동안 다른 스레드가 목록을 바꿔도 안전하다.</summary>
        public IReadOnlyList<TimerEntry> Entries { get { lock (_gate) return _entries.ToArray(); } }

        /// <summary>
        /// 목록이 바뀌어 저장했다(추가·취소·만료·삭제 — 자비스 도구든 설정창 삭제 버튼이든) — 설정창 자비스 탭 목록이 다시 그릴 표식을 남긴다(보고서 F15).
        /// 도구 스레드에서 락을 잡은 채 부르므로 구독자는 표식만 남기고 곧바로 돌아와야 한다(저장소를 다시 읽는 일은 메인 스레드에서).
        /// </summary>
        public event Action Changed;

        /// <summary>
        /// 번호(id)가 정확히 같은 예약 하나를 지운다(설정창 자비스 탭의 삭제 버튼, F15) — Cancel과 달리 라벨로는 찾지 않는다: 그사이 자비스가 지워
        /// 번호가 없어졌을 때 라벨이 그 번호와 같은 다른 예약을 지우면 안 된다. 같은 저장 경로(timers.json)에 쓴다. 지웠으면 true.
        /// </summary>
        public bool RemoveById(string id)
        {
            var key = (id ?? "").Trim();
            if (key.Length == 0) return false;
            lock (_gate)
            {
                RetryLoadBeforeFirstWrite();
                int idx = _entries.FindIndex(e => string.Equals(e.Id, key, StringComparison.Ordinal));
                if (idx < 0) return false;
                _entries.RemoveAt(idx);
                Save();
                return true;
            }
        }

        // ── 추가 ────────────────────────────────────────────────────────────
        /// <summary>지금부터 <paramref name="seconds"/>초 뒤.</summary>
        public TimerEntry AddTimer(int seconds, string label, DateTime now) => AddTimer(seconds, label, now, false);

        /// <summary>
        /// 지금부터 <paramref name="seconds"/>초 뒤. repeat가 참이면 같은 길이로 되풀이한다(점검 2026-11-17 T3 — "30분마다"가 한 번짜리로 예약됐다):
        /// 만료 뒤 목록에 남아 다음 회차로 밀리고, 취소(cancel_timer)해야 멈춘다. 되풀이는 1분 이상만.
        /// </summary>
        public TimerEntry AddTimer(int seconds, string label, DateTime now, bool repeat)
        {
            if (seconds <= 0) throw new ArgumentException("타이머는 1초 이상이어야 해요");
            if (repeat && seconds < MinIntervalSeconds) throw new ArgumentException("되풀이 타이머는 1분 이상이어야 해요");
            string rep = repeat ? IntervalPrefix + seconds.ToString(CultureInfo.InvariantCulture) : RepeatNone;
            lock (_gate) return Add(KindTimer, Label(label, "타이머"), now.AddSeconds(seconds), now, rep);
        }

        /// <summary>반복 없는 알람(구 호출·테스트용 오버로드).</summary>
        public TimerEntry AddAlarm(string time, string label, DateTime now) => AddAlarm(time, label, null, now);

        /// <summary>
        /// "HH:mm"·"H:mm"·"HHmm" 시각. 오늘 그 시각이 이미 지났으면 내일로. repeat(daily/weekdays/weekly)는 만료 뒤 재예약된다.
        /// routine은 만료 때 돌릴 저장 루틴 이름(F20, 앞뒤 공백 제거 — 비었으면 없음).
        /// </summary>
        public TimerEntry AddAlarm(string time, string label, string repeat, DateTime now, string routine = null)
        {
            ParseHourMinute(time, out int h, out int m);
            var rep = NormalizeRepeat(repeat);
            var due = new DateTime(now.Year, now.Month, now.Day, h, m, 0, now.Kind);
            if (due <= now) due = due.AddDays(1);
            due = FirstOccurrence(due, rep);
            lock (_gate) return Add(KindAlarm, Label(label, "알람"), due, now, rep, routine);
        }

        /// <summary>반복 없는 리마인더(구 호출·테스트용 오버로드).</summary>
        public TimerEntry AddReminder(string when, string text, DateTime now) => AddReminder(when, text, null, now);

        /// <summary>"yyyy-MM-dd HH:mm"(T 구분자·초 포함 허용) 또는 연도 없는 "MM-dd HH:mm"(지났으면 내년). repeat·routine은 AddAlarm과 같다.</summary>
        public TimerEntry AddReminder(string when, string text, string repeat, DateTime now, string routine = null)
        {
            var due = ParseDateTime(when, now);   // 파싱 예외는 락 밖에서 던진다
            var rep = NormalizeRepeat(repeat);
            due = FirstOccurrence(due, rep);
            lock (_gate) return Add(KindReminder, Label(text, "알림"), due, now, rep, routine);
        }

        /// <summary>포모도로 시작 — 한 번에 하나만(기존 것은 지운다). 첫 만료 = 집중 끝.</summary>
        public TimerEntry AddPomodoro(int workMin, int breakMin, int cycles, DateTime now)
        {
            if (workMin <= 0 || breakMin <= 0 || cycles <= 0) throw new ArgumentException("포모도로 시간·횟수는 1 이상이어야 해요");
            lock (_gate)
            {
                RetryLoadBeforeFirstWrite();
                _entries.RemoveAll(x => x.Kind == KindPomodoro);
                var e = new TimerEntry
                {
                    Kind = KindPomodoro, Label = PomodoroLabel, Due = now.AddMinutes(workMin), Created = now,
                    WorkMin = workMin, BreakMin = breakMin, Cycles = cycles, CyclesLeft = cycles, InBreak = false,
                };
                return Insert(e);
            }
        }

        /// <summary>
        /// 반복 값을 저장 철자로 맞춘다. 빈 값·null은 none, 대소문자 무시. 요일 목록("mon,wed,fri" — 쉼표·공백·가운뎃점 구분, 영어 요일 이름·한국어 요일도
        /// 받는다)은 월~일 순서로 다시 적고, 일곱 요일 전부는 daily, 월~금은 weekdays, 토·일은 weekends로 접는다(점검 2026-11-17 T3 — 값이 넷뿐이라
        /// "월수금"이 평일 전부로, "주말마다"가 토요일만 예약됐다). "every:초"는 되풀이 타이머(저장 파일을 다시 읽을 때). 모르는 값은
        /// ArgumentException(도구가 bad_arg로 돌려준다 — 모델이 고쳐 부른다).
        /// </summary>
        public static string NormalizeRepeat(string raw)
        {
            var r = (raw ?? "").Trim().ToLowerInvariant();
            switch (r)
            {
                case "": case RepeatNone: return RepeatNone;
                case RepeatDaily: case RepeatWeekdays: case RepeatWeekly: case RepeatWeekends: return r;
                case "everyday": case "every day": return RepeatDaily;
                case "weekend": return RepeatWeekends;
            }
            if (IntervalSeconds(r) > 0) return r;
            int mask = ParseDayList(r);
            if (mask == 0)
                throw new ArgumentException("반복 주기를 알아듣지 못했어요: " + raw + " (daily / weekdays / weekends / weekly / mon,wed,fri)");
            if (mask == (WeekdayMask | WeekendMask)) return RepeatDaily;
            if (mask == WeekdayMask) return RepeatWeekdays;
            if (mask == WeekendMask) return RepeatWeekends;
            var sb = new StringBuilder();
            for (int i = 0; i < DayOrder.Length; i++)
            {
                if ((mask & (1 << (int)DayOrder[i])) == 0) continue;
                if (sb.Length > 0) sb.Append(',');
                sb.Append(DayTokens[i]);
            }
            return sb.ToString();
        }

        /// <summary>요일 목록 글 → 요일 비트(비트 번호 = DayOfWeek). 모르는 낱말이 하나라도 있으면 0.</summary>
        static int ParseDayList(string text)
        {
            int mask = 0;
            foreach (var part in text.Split(new[] { ',', ' ', '/', '·', '+', '&' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int day = DayIndex(part);
                if (day >= 0) { mask |= 1 << (int)DayOrder[day]; continue; }
                // 붙여 쓴 한국어 요일("월수금") — 글자마다 요일이어야 한다
                foreach (char ch in part)
                {
                    int one = DayIndex(ch.ToString());
                    if (one < 0) return 0;
                    mask |= 1 << (int)DayOrder[one];
                }
            }
            return mask;
        }

        /// <summary>요일 낱말 하나 → DayOrder 번호(월=0 … 일=6). "mon"·"monday"·"월"·"월요일". 모르면 -1.</summary>
        static int DayIndex(string word)
        {
            var w = (word ?? "").Trim().TrimEnd('.');
            if (w.EndsWith("요일", StringComparison.Ordinal)) w = w.Substring(0, w.Length - 2);
            for (int i = 0; i < DayTokens.Length; i++)
            {
                if (w == DayTokens[i] || w == KoreanWeekdays[(int)DayOrder[i]]) return i;
                // 영어 온전한 이름(monday·tuesday…) — 앞 세 글자가 같고 "day"로 끝난다
                if (w.Length > 3 && w.StartsWith(DayTokens[i], StringComparison.Ordinal) && w.EndsWith("day", StringComparison.Ordinal)) return i;
            }
            return -1;
        }

        /// <summary>반복 값이 가리키는 요일 비트 — weekdays·weekends·요일 목록만. 그 밖(none·daily·weekly·every:초)은 0.</summary>
        static int DayMask(string repeat)
        {
            if (string.IsNullOrEmpty(repeat)) return 0;
            switch (repeat)
            {
                case RepeatNone: case RepeatDaily: case RepeatWeekly: return 0;
                case RepeatWeekdays: return WeekdayMask;
                case RepeatWeekends: return WeekendMask;
            }
            return IntervalSeconds(repeat) > 0 ? 0 : ParseDayList(repeat);
        }

        /// <summary>반복 값이 요일을 고른 것이면 그 요일들(월~일 순서), 아니면 빈 배열 — 설정 창 자비스 탭 목록이 요일 이름을 번역해 보인다.</summary>
        public static DayOfWeek[] RepeatDays(string repeat)
        {
            int mask = DayMask(repeat);
            var days = new List<DayOfWeek>();
            foreach (var d in DayOrder)
                if ((mask & (1 << (int)d)) != 0) days.Add(d);
            return days.ToArray();
        }

        /// <summary>되풀이 타이머의 간격(초) — "every:1800"이면 1800, 아니면 0.</summary>
        public static int IntervalSeconds(string repeat)
        {
            if (string.IsNullOrEmpty(repeat) || !repeat.StartsWith(IntervalPrefix, StringComparison.Ordinal)) return 0;
            return int.TryParse(repeat.Substring(IntervalPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int sec) && sec > 0 ? sec : 0;
        }

        /// <summary>요일을 고른 반복(weekdays·weekends·요일 목록)인데 첫 시각이 그 요일이 아니면, 그 요일이 되는 가장 가까운 날 같은 시각으로.</summary>
        static DateTime FirstOccurrence(DateTime due, string repeat)
        {
            int mask = DayMask(repeat);
            if (mask == 0) return due;
            while ((mask & (1 << (int)due.DayOfWeek)) == 0) due = due.AddDays(1);
            return due;
        }

        /// <summary>due 다음 회차 중 now보다 뒤인 첫 시각 — 여러 회차를 놓쳤어도 한 번만 통보하고 미래로 건너뛴다.</summary>
        public static DateTime NextOccurrence(DateTime due, string repeat, DateTime now)
        {
            int interval = IntervalSeconds(repeat);
            if (interval > 0)
            {
                // 되풀이 타이머 — 놓친 회차 수만큼 한 번에 건너뛴다(앱이 오래 꺼져 있었어도 하루치 회차를 하나씩 돌지 않는다)
                long missed = now > due ? (long)((now - due).TotalSeconds / interval) : 0;
                var next = due.AddSeconds((missed + 1) * (double)interval);
                while (next <= now) next = next.AddSeconds(interval);
                return next;
            }
            int mask = DayMask(repeat);
            var d = due;
            do
            {
                d = repeat == RepeatWeekly ? d.AddDays(7) : d.AddDays(1);
                if (mask != 0)
                    while ((mask & (1 << (int)d.DayOfWeek)) == 0) d = d.AddDays(1);
            } while (d <= now);
            return d;
        }

        /// <summary>
        /// 목록 표시·성공 문구용 반복 표식: " (매일)" / " (평일)" / " (주말)" / " (매주 금요일)" / " (매주 월·수·금요일)" / " (30분마다)".
        /// 반복 아니면 빈 문자열.
        /// </summary>
        public static string RepeatTag(TimerEntry e)
        {
            if (e == null || !e.IsRepeating) return "";
            switch (e.Repeat)
            {
                case RepeatDaily: return " (매일)";
                case RepeatWeekdays: return " (평일)";
                case RepeatWeekends: return " (주말)";
                case RepeatWeekly: return " (매주 " + KoreanWeekdays[(int)e.Due.DayOfWeek] + "요일)";
            }
            int interval = IntervalSeconds(e.Repeat);
            if (interval > 0) return " (" + Duration(TimeSpan.FromSeconds(interval)) + "마다)";
            var days = RepeatDays(e.Repeat);
            if (days.Length == 0) return "";
            var sb = new StringBuilder(" (매주 ");
            for (int i = 0; i < days.Length; i++)
            {
                if (i > 0) sb.Append('·');
                sb.Append(KoreanWeekdays[(int)days[i]]);
            }
            return sb.Append("요일)").ToString();
        }

        /// <summary>라벨 정리 — 비었으면 종류 기본 이름(fallback), 아니면 Trim.</summary>
        static string Label(string raw, string fallback) => string.IsNullOrWhiteSpace(raw) ? fallback : raw.Trim();

        /// <summary>루틴 이름 정리 — 비었으면 null(루틴 없음), 아니면 Trim(F20).</summary>
        static string RoutineName(string raw) => string.IsNullOrWhiteSpace(raw) ? null : raw.Trim();

        /// <summary>락을 잡은 채로만 부른다.</summary>
        TimerEntry Add(string kind, string label, DateTime due, DateTime now, string repeat = RepeatNone, string routine = null)
        {
            RetryLoadBeforeFirstWrite();
            return Insert(new TimerEntry { Kind = kind, Label = label, Due = due, Created = now, Repeat = repeat ?? RepeatNone, Routine = RoutineName(routine) });
        }

        /// <summary>기동 때 timers.json을 못 읽었으면(잠김) 첫 변경 직전에 한 번 다시 읽는다 — 성공하면 옛 예약 위에 더한다(검토 사소 5).
        /// 락을 잡은 채로만 부른다. 만료 검사(PopDue)는 부르지 않는다 — 빈 목록이라 바꿀 것이 없고, 한 번뿐인 기회를 기동 직후에 써 버린다.</summary>
        void RetryLoadBeforeFirstWrite()
        {
            if (_store.TakeRetryRead()) Load();
        }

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
                RetryLoadBeforeFirstWrite();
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
        /// <summary>list_timers 출력 — "[id] 종류 라벨 — MM-dd HH:mm (남은 시간) (반복) (루틴 '이름')" 한 줄씩, 포모도로는 단계·사이클 표기. 비었으면 안내 문구.</summary>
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
                      .Append(" (").Append(Remaining(e.Due - now)).Append(" 남음)").Append(RepeatTag(e)).Append(RoutineTag(e));
                }
                return sb.ToString();
            }
        }

        /// <summary>목록·성공 문구용 루틴 표식(F20, LLM 전용): " (루틴 '출근 모드')". 루틴이 없으면 빈 문자열.</summary>
        public static string RoutineTag(TimerEntry e)
            => e == null || string.IsNullOrEmpty(e.Routine) ? "" : " (루틴 '" + e.Routine + "')";   // loc-ignore 도구 결과(LLM 전용)

        /// <summary>
        /// 만료 뒤 이만큼 넘게 지나서야 처리된 예약은 루틴을 돌리지 않는다(조정자 결정 G21) — 앱이 꺼져 있던 동안 지난 알람은 켠 뒤 첫 만료 감시에서
        /// 한꺼번에 나오는데, 그때 루틴까지 돌면 사용자가 예상하지 못한 시각에 동작이 일어난다. 토스트·캐릭터 통보는 그대로 한다.
        /// </summary>
        public static readonly TimeSpan RoutineLateLimit = TimeSpan.FromMinutes(10);

        /// <summary>루틴이 붙은 예약이 만료 뒤 RoutineLateLimit(10분)을 넘겨 처리되는가 — 그러면 루틴은 돌리지 않는다(TimerTools.Service.RoutineMissed).</summary>
        public static bool IsRoutineMissed(TimerEntry e, DateTime now)
            => e != null && !string.IsNullOrEmpty(e.Routine) && now - e.Due > RoutineLateLimit;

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
                // 되풀이 타이머는 간격이 길이다 — Due - Created는 회차가 지날수록 늘어난다
                int interval = IntervalSeconds(e.Repeat);
                if (interval > 0) return Duration(TimeSpan.FromSeconds(interval)) + " 타이머";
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

        /// <summary>Kind 문자열 → 한국어 종류 이름(모르는 값은 "타이머").</summary>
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
        /// <summary>"HH:mm"·"H:mm"·"HHmm"(4자리)·"H"(1~2자리, 정각)를 시·분으로. 형식·범위 오류는 ArgumentException.</summary>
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

        /// <summary>불변 문화권 정수 파싱(앞뒤 공백 허용).</summary>
        static bool TryNum(string s, out int v)
            => int.TryParse((s ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v);

        /// <summary>ASCII 숫자만으로 된 문자열인가(빈 문자열은 true) — 시각 형식 판별·Cancel의 숫자 질의 판정.</summary>
        static bool AllDigits(string s)
        {
            foreach (char ch in s) if (ch < '0' || ch > '9') return false;
            return true;
        }

        /// <summary>연도가 있는 리마인더 시각 형식(구분자 공백/T, '-'/'/', 초 선택).</summary>
        static readonly string[] FullFormats =
        {
            "yyyy-MM-dd HH:mm", "yyyy-MM-dd H:mm", "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTH:mm",
            "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm:ss", "yyyy/MM/dd HH:mm", "yyyy/MM/dd H:mm",
        };
        /// <summary>연도 없는 형식 — 올해로 보고, 이미 지났으면 내년으로 민다.</summary>
        static readonly string[] MonthDayFormats = { "MM-dd HH:mm", "M-d H:mm", "M-d HH:mm", "MM/dd HH:mm", "M/d H:mm" };

        /// <summary>리마인더 when 인자 → 만료 시각. FullFormats 먼저, 다음 MonthDayFormats. 둘 다 아니면 ArgumentException.</summary>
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
        /// <summary>Due 오름차순 정렬 — 락을 잡은 채로만 부른다.</summary>
        void Sort() => _entries.Sort((x, y) => x.Due.CompareTo(y.Due));

        /// <summary>생성자에서, 그리고 기동 때 못 읽었으면 첫 변경 직전에 한 번 더 부른다 — 락을 잡은 채로 부른다(목록을 파일 내용으로 바꾼다).</summary>
        void Load()
        {
            _entries.Clear();
            try
            {
                // 없음·손상·못 읽음은 null — 손상 원본은 JarvisStoreFile이 .corrupt 사본으로 옮겨 다음 저장이 덮지 못한다.
                if (!(_store.ReadList() is List<object> root)) return;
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
                    // routine은 K10(F20)에 추가 — 없는 구 파일은 루틴 없음(null).
                    e.Routine = RoutineName(Str(o, "routine"));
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
                // 항목 해석 중 예외(드묾) — 손상된 파일 하나가 자비스 전체를 못 쓰게 만들면 안 된다. 비운 채로 시작한다.
                _entries.Clear();
                _nextId = 1;
            }
        }

        /// <summary>JSON 객체의 문자열 필드(없거나 문자열이 아니면 null).</summary>
        static string Str(Dictionary<string, object> o, string key) => o.TryGetValue(key, out var v) ? v as string : null;
        /// <summary>JSON 객체의 숫자 필드 — JarvisJson은 숫자를 double로 읽으므로 int로 내린다(없으면 0).</summary>
        static int Num(Dictionary<string, object> o, string key) => o.TryGetValue(key, out var v) && v is double d ? (int)d : 0;

        /// <summary>락을 잡은 채로만 부른다 — 두 스레드가 같은 파일을 동시에 쓰면 반쯤 쓰인 JSON이 남는다. 쓰기는 임시 파일 → 교체(원자적).
        /// 실패해도 메모리 상태는 살려둔다(JarvisStoreFile이 예외를 삼킨다) — 다음 변경에서 다시 시도.</summary>
        void Save()
        {
            if (string.IsNullOrEmpty(_file)) return;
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
                    ["routine"] = e.Routine ?? "",
                });
            _store.WriteList(list);
            // 자비스 탭 목록 갱신 표식(F15) — 락 안이라 구독자는 표식만 남긴다. 구독자가 던져도 저장·도구 결과는 그대로 간다.
            try { Changed?.Invoke(); } catch (Exception) { }
        }
    }
}
