// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/JarvisListModel.cs
// 설정창 자비스 탭 "예약·메모 목록"(보고서 F15)의 순수 모델 — 타이머·알람·리마인더·포모도로, 할 일, 메모, 루틴을 한 줄씩의 화면 문구(번역)로 만들고,
// 항목 삭제를 각 저장소의 정확 일치 삭제(TimerStore.RemoveById·NotesStore.DeleteNoteById/DeleteTodoById·RoutineStore.RemoveByName)로 보낸다
// — 자비스 도구와 같은 저장 경로다. 저장소는 스냅샷(배열 복사)으로 읽으므로 자비스가 동시에 목록을 바꿔도 깨지지 않고, 이미 지워진 항목의 삭제는
// false로 끝난다(화면은 저장소 변경 알림으로 다시 그린다). GUI/SettingsUi/JarvisTabController.Lists가 쓴다. EditMode 테스트 대상.
// S9 클라 몫: 예약 루틴이 붙은 알람·리마인더 줄에 루틴 이름을, 지원 중단 도구(JarvisToolSet.RetiredTools)가 든 루틴 줄에 '지원 중단'을 붙인다.
// EN: Pure model for the Jarvis tab's reminders/notes lists (report F15): one translated display line per timer/alarm/reminder/pomodoro,
//     to-do, note and routine, and deletion routed to each store's exact-match delete (same persistence path as the Jarvis tools).
//     Stores are read as snapshots, so concurrent Jarvis edits are safe; deleting an item that is already gone just returns false.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Globalization;
using OpenMascotAI.Jarvis.Tools;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Jarvis
{
    /// <summary>목록 종류(화면 구역 순서).</summary>
    public enum JarvisListKind
    {
        /// <summary>타이머·알람·리마인더·포모도로(TimerStore).</summary>
        Timer,
        /// <summary>할 일(NotesStore.Todos).</summary>
        Todo,
        /// <summary>메모(NotesStore.Notes).</summary>
        Note,
        /// <summary>루틴(RoutineStore).</summary>
        Routine,
    }

    /// <summary>목록 한 줄 — 종류, 삭제에 쓰는 열쇠(번호, 루틴은 이름), 화면 문구.</summary>
    public sealed class JarvisListRow
    {
        /// <summary>종류.</summary>
        public JarvisListKind Kind;
        /// <summary>삭제 열쇠 — 타이머·할 일·메모는 저장소 번호(id), 루틴은 이름.</summary>
        public string Id;
        /// <summary>화면 문구(번역됨).</summary>
        public string Text;
    }

    /// <summary>자비스 탭 목록 모델(순수).</summary>
    public static class JarvisListModel
    {
        /// <summary>TimerStore가 라벨이 없을 때 넣는 기본 이름(한국어 원문) — 이 라벨이면 종류 이름만 보인다(영어 화면에 한국어 라벨이 남지 않게).</summary>
        static readonly string[] DefaultLabels = { "타이머", "알람", "알림", TimerStore.PomodoroLabel };   // loc-ignore — 저장값 비교용 원문

        /// <summary>구역 제목(번역).</summary>
        public static string Title(JarvisListKind kind)
        {
            switch (kind)
            {
                case JarvisListKind.Timer: return Loc.T("타이머·알람·리마인더");
                case JarvisListKind.Todo: return Loc.T("할 일");
                case JarvisListKind.Note: return Loc.T("메모");
                default: return Loc.T("루틴");
            }
        }

        /// <summary>빈 상태 문구(번역).</summary>
        public static string EmptyText(JarvisListKind kind)
        {
            switch (kind)
            {
                case JarvisListKind.Timer: return Loc.T("예약된 타이머·알람이 없어요");
                case JarvisListKind.Todo: return Loc.T("할 일이 없어요");
                case JarvisListKind.Note: return Loc.T("저장된 메모가 없어요");
                default: return Loc.T("저장된 루틴이 없어요");
            }
        }

        /// <summary>
        /// 예약 줄 — 울릴 시각 순(저장소 순서). "알람 '회의' · 10-05 09:30 · 평일"처럼 종류·라벨·시각(MM-dd HH:mm)·반복, 포모도로는 "포모도로 1/4 · 집중 중 · 10:25까지".
        /// 라벨이 종류 기본 이름이면 종류만 적는다. 만료 때 돌릴 루틴이 있으면 끝에 " · 루틴 '출근 모드'"(F20).
        /// </summary>
        public static List<JarvisListRow> TimerRows(IReadOnlyList<TimerEntry> entries)
        {
            var rows = new List<JarvisListRow>();
            if (entries == null) return rows;
            foreach (var e in entries)
            {
                if (e == null) continue;
                rows.Add(new JarvisListRow { Kind = JarvisListKind.Timer, Id = e.Id, Text = TimerText(e) });
            }
            return rows;
        }

        /// <summary>할 일 줄(최근 것이 앞) — 완료한 것은 "… · 완료".</summary>
        public static List<JarvisListRow> TodoRows(IReadOnlyList<Todo> todos)
        {
            var rows = new List<JarvisListRow>();
            if (todos == null) return rows;
            foreach (var t in todos)
            {
                if (t == null) continue;
                string text = OneLine(t.Text);
                rows.Add(new JarvisListRow { Kind = JarvisListKind.Todo, Id = t.Id, Text = t.Done ? Loc.F("{0} · 완료", text) : text });
            }
            return rows;
        }

        /// <summary>메모 줄(최근 것이 앞) — "제목 · MM-dd HH:mm". 본문은 싣지 않는다.</summary>
        public static List<JarvisListRow> NoteRows(IReadOnlyList<Note> notes)
        {
            var rows = new List<JarvisListRow>();
            if (notes == null) return rows;
            foreach (var n in notes)
            {
                if (n == null) continue;
                string title = string.IsNullOrWhiteSpace(n.Title) ? Loc.T("(제목 없음)") : OneLine(n.Title);
                rows.Add(new JarvisListRow
                {
                    Kind = JarvisListKind.Note, Id = n.Id,
                    Text = title + " · " + n.Created.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture),
                });
            }
            return rows;
        }

        /// <summary>
        /// 루틴 줄 — "이름 · n단계". 열쇠는 이름(저장소에서 대소문자 무시 유일). S9에서 뺀 도구가 든 루틴은 " · 지원 중단된 도구 포함"을 붙인다 —
        /// 서버가 그 루틴의 예약을 거부하고, 실행하면 그 단계는 건너뛴다(다시 저장하라는 신호).
        /// </summary>
        public static List<JarvisListRow> RoutineRows(IReadOnlyList<Routine> routines)
        {
            var rows = new List<JarvisListRow>();
            if (routines == null) return rows;
            foreach (var r in routines)
            {
                if (r == null) continue;
                int steps = r.Steps != null ? r.Steps.Count : 0;
                rows.Add(new JarvisListRow
                {
                    Kind = JarvisListKind.Routine, Id = r.Name,
                    Text = HasRetiredTool(r)
                        ? Loc.F("{0} · {1}단계 · 지원 중단된 도구 포함", OneLine(r.Name), steps)
                        : Loc.F("{0} · {1}단계", OneLine(r.Name), steps),
                });
            }
            return rows;
        }

        /// <summary>루틴에 지원 중단 도구(JarvisToolSet.RetiredTools) 단계가 있는가.</summary>
        static bool HasRetiredTool(Routine r)
        {
            if (r?.Steps == null) return false;
            foreach (var s in r.Steps)
                if (s != null && JarvisToolSet.IsRetired(s.Tool)) return true;
            return false;
        }

        /// <summary>
        /// 삭제 — 종류에 맞는 저장소의 정확 일치 삭제로 보낸다(자비스 도구와 같은 저장 경로·같은 락). 저장소가 없거나 이미 지워졌으면 false.
        /// </summary>
        public static bool Delete(JarvisListKind kind, string id, TimerStore timers, NotesStore notes, RoutineStore routines)
        {
            switch (kind)
            {
                case JarvisListKind.Timer: return timers != null && timers.RemoveById(id);
                case JarvisListKind.Todo: return notes != null && notes.DeleteTodoById(id);
                case JarvisListKind.Note: return notes != null && notes.DeleteNoteById(id);
                case JarvisListKind.Routine: return routines != null && routines.RemoveByName(id);
                default: return false;
            }
        }

        /// <summary>예약 한 줄(번역).</summary>
        static string TimerText(TimerEntry e)
        {
            if (e.Kind == TimerStore.KindPomodoro)
            {
                int cycle = e.Cycles - e.CyclesLeft + 1;
                string phase = e.InBreak ? Loc.T("휴식") : Loc.T("집중");
                return Loc.F("포모도로 {0}/{1} · {2} 중 · {3}까지", cycle, e.Cycles, phase, e.Due.ToString("HH:mm", CultureInfo.InvariantCulture));
            }
            string kind = KindName(e.Kind);
            string when = e.Due.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture);
            string label = OneLine(e.Label);
            string text = label.Length == 0 || Array.IndexOf(DefaultLabels, label) >= 0
                ? kind + " · " + when
                : kind + " '" + label + "' · " + when;
            string repeat = RepeatName(e);
            if (repeat.Length > 0) text += " · " + repeat;
            if (!string.IsNullOrEmpty(e.Routine)) text += " · " + Loc.F("루틴 '{0}'", OneLine(e.Routine));
            return text;
        }

        /// <summary>예약 종류 이름(번역) — 리마인더는 탭 라벨과 같은 "리마인더"(TimerStore.KindName의 "알림"은 LLM용).</summary>
        static string KindName(string kind)
        {
            switch (kind)
            {
                case TimerStore.KindAlarm: return Loc.T("알람");
                case TimerStore.KindReminder: return Loc.T("리마인더");
                default: return Loc.T("타이머");
            }
        }

        /// <summary>반복 이름(번역) — 반복 없으면 "". 매주는 다음 울릴 날의 요일.</summary>
        static string RepeatName(TimerEntry e)
        {
            if (e == null || !e.IsRepeating) return "";
            switch (e.Repeat)
            {
                case TimerStore.RepeatDaily: return Loc.T("매일");
                case TimerStore.RepeatWeekdays: return Loc.T("평일");
                case TimerStore.RepeatWeekends: return Loc.T("주말");
                case TimerStore.RepeatWeekly: return Loc.F("매주 {0}", WeekdayName(e.Due.DayOfWeek));
            }
            // 되풀이 타이머("30분마다")와 요일 목록("매주 월요일·수요일·금요일") — 점검 2026-11-17 T3
            int interval = TimerStore.IntervalSeconds(e.Repeat);
            if (interval > 0) return Loc.F("{0}마다", JarvisDispatcher.DelayText(interval));
            var days = TimerStore.RepeatDays(e.Repeat);
            if (days.Length == 0) return "";
            var names = new string[days.Length];
            for (int i = 0; i < days.Length; i++) names[i] = WeekdayName(days[i]);
            return Loc.F("매주 {0}", string.Join("·", names));
        }

        /// <summary>요일 이름(번역).</summary>
        static string WeekdayName(DayOfWeek d)
        {
            switch (d)
            {
                case DayOfWeek.Monday: return Loc.T("월요일");
                case DayOfWeek.Tuesday: return Loc.T("화요일");
                case DayOfWeek.Wednesday: return Loc.T("수요일");
                case DayOfWeek.Thursday: return Loc.T("목요일");
                case DayOfWeek.Friday: return Loc.T("금요일");
                case DayOfWeek.Saturday: return Loc.T("토요일");
                default: return Loc.T("일요일");
            }
        }

        /// <summary>한 줄로 — 줄바꿈을 공백으로, 앞뒤 공백 제거(null은 "").</summary>
        static string OneLine(string s) => (s ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
    }
}
