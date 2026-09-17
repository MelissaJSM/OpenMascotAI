// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/TimerTools.cs
// 자비스 도구 — 타이머(set_timer·set_alarm·add_reminder·start_pomodoro·list_timers·cancel_timer·notify·get_datetime)와
// 만료 감시 서비스(TimerTools.Service). 확인 없음. notify만 메인스레드(토스트 UI), 나머지는 스레드풀에서 TimerStore를 락으로 건드린다.
// JarvisHost.Bind가 Service를 하나 만들어 Update마다 Tick하고, 만료 시 토스트 + 캐릭터 통보(AnnounceTimer)를 낸다.
// EN: Jarvis timer tools plus the Service that JarvisHost ticks every frame on the main thread to fire due entries
//     (toast + character announcement). No confirm; only notify needs the main thread. Storage is TimerStore.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using OpenMascotAI.Settings;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>
    /// 타이머 도구(set_timer·set_alarm·add_reminder·start_pomodoro·list_timers·cancel_timer·notify·get_datetime).
    /// 만료 감시는 도구가 아니라 호스트의 매 프레임 Tick이 한다 — 도구 호출이 끝난 뒤에도 예약은 살아 있어야 하고,
    /// 스레드를 따로 띄우면 종료·도메인 리로드에서 새기 때문이다.
    /// </summary>
    public static class TimerTools
    {
        /// <summary>저장소 + 만료 감시. JarvisHost가 하나 만들어 들고 Update에서 Tick한다.</summary>
        public sealed class Service
        {
            /// <summary>만료 검사 주기(초) — 매 프레임 파일 시각을 비교할 이유가 없다.</summary>
            const float TickSeconds = 1f;

            /// <summary>예약 저장소(timers.json) — 도구는 스레드풀에서, Tick은 메인스레드에서 같은 인스턴스를 쓴다(저장소가 락으로 보호).</summary>
            public TimerStore Store { get; }
            float _acc;   // Tick 누적 시간(초) — TickSeconds마다 0으로

            /// <summary>dataDir(자비스 데이터 폴더) 아래 timers.json으로 저장소를 연다.</summary>
            public Service(string dataDir)
            {
                Store = new TimerStore(Path.Combine(dataDir ?? "", "timers.json"));
            }

            /// <summary>메인스레드에서 매 프레임 호출. 만료된 예약마다 토스트 + 캐릭터 알림.</summary>
            public void Tick(float dt, IJarvisHost host)
            {
                _acc += dt;
                if (_acc < TickSeconds) return;
                _acc = 0f;
                List<TimerEntry> due;
                try { due = Store.PopDue(DateTime.Now); }
                catch (Exception) { return; }
                foreach (var e in due)
                {
                    host?.ShowToast(AppInfo.DisplayName, ToastText(e));
                    // 캐릭터에게는 종류·길이까지 실어 보낸다 — 라벨만 주면 모델이 길이를 지어낸다(실측).
                    host?.AnnounceTimer(TimerStore.DueAnnouncement(e));
                }
            }
        }

        /// <summary>
        /// 만료 토스트 문구(화면용 — UI 언어로 번역). 한국어 결과는 캐릭터 통보(TimerStore.DueAnnouncement, LLM 전용·한국어 고정)와
        /// 예전 토스트("{라벨} 시간이에요"·포모도로는 통보 문구)와 같다. 라벨이 종류 기본 이름이면 종류별 문구로 번역한다.
        /// </summary>
        public static string ToastText(TimerEntry e)
        {
            if (e.Kind == TimerStore.KindPomodoro)
            {
                int cycle = e.Cycles - e.CyclesLeft + 1;
                if (!e.InBreak) return Loc.F("'포모도로' 집중 끝났어요, {0}분 쉬세요 ({1}/{2} 사이클)", e.BreakMin, cycle, e.Cycles);
                if (e.CyclesLeft <= 0) return Loc.F("'포모도로' {0}사이클 모두 끝났어요", e.Cycles);
                return Loc.F("'포모도로' 휴식 끝, {0}분 집중 시작이에요 ({1}/{2} 사이클)", e.WorkMin, cycle, e.Cycles);
            }
            if (string.IsNullOrEmpty(e.Label) || e.Label == TimerStore.KindName(e.Kind))
            {
                switch (e.Kind)
                {
                    case TimerStore.KindAlarm: return Loc.T("알람 시간이에요");
                    case TimerStore.KindReminder: return Loc.T("알림 시간이에요");
                    default: return Loc.T("타이머 시간이에요");
                }
            }
            return Loc.F("{0} 시간이에요", e.Label);
        }

        /// <summary>타이머 도구 8종을 만든다. svc는 지연 getter — 서비스가 아직 없으면 각 도구가 not_ready로 답한다(StoreTool.With).</summary>
        public static IEnumerable<IJarvisTool> Create(Func<Service> svc)
        {
            yield return new LambdaTool("set_timer", JarvisCategories.Timer, (a, h, ct) => With(svc, s =>
            {
                int seconds = a.GetInt("seconds", 60);
                var now = DateTime.Now;
                var e = s.Store.AddTimer(seconds, a.GetString("label"), now);
                return ToolOutcome.Success($"[{e.Id}] {e.Label} — {TimerStore.Remaining(e.Due - now)} 뒤에 알려드릴게요");   // loc-ignore
            }));

            yield return new LambdaTool("set_alarm", JarvisCategories.Timer, (a, h, ct) => With(svc, s =>
            {
                var e = s.Store.AddAlarm(a.GetString("time"), a.GetString("label"), a.GetString("repeat"), DateTime.Now);
                return ToolOutcome.Success($"[{e.Id}] {e.Label} 알람 — {e.Due.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture)}{TimerStore.RepeatTag(e)}");   // loc-ignore
            }));

            yield return new LambdaTool("add_reminder", JarvisCategories.Timer, (a, h, ct) => With(svc, s =>
            {
                var e = s.Store.AddReminder(a.GetString("datetime"), a.GetString("text"), a.GetString("repeat"), DateTime.Now);
                return ToolOutcome.Success($"[{e.Id}] {e.Label} — {e.Due.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture)}에 알려드릴게요{TimerStore.RepeatTag(e)}");   // loc-ignore
            }));

            // 포모도로 — 한 번에 하나. 단계 전환 통보는 Service.Tick → TimerStore.DueAnnouncement.
            yield return new LambdaTool("start_pomodoro", JarvisCategories.Timer, (a, h, ct) => With(svc, s =>
            {
                int work = Clamp(a.GetInt("work_min", 25), 1, 180);
                int brk = Clamp(a.GetInt("break_min", 5), 1, 60);
                int cycles = Clamp(a.GetInt("cycles", 4), 1, 12);
                var e = s.Store.AddPomodoro(work, brk, cycles, DateTime.Now);
                return ToolOutcome.Success($"[{e.Id}] 포모도로 시작 — {work}분 집중 / {brk}분 휴식 × {cycles}. 멈추려면 '포모도로 취소'");   // loc-ignore
            }));

            yield return new LambdaTool("list_timers", JarvisCategories.Timer,
                (a, h, ct) => With(svc, s => ToolOutcome.Success(s.Store.Format(DateTime.Now))));

            yield return new LambdaTool("cancel_timer", JarvisCategories.Timer, (a, h, ct) => With(svc, s =>
            {
                var key = a.GetString("id_or_label") ?? a.GetString("id") ?? a.GetString("label");
                return s.Store.Cancel(key)
                    ? ToolOutcome.Success($"'{key}' 취소했어요")   // loc-ignore
                    : ToolOutcome.Failure("not_found", $"'{key}' 예약을 못 찾았어요");   // loc-ignore
            }));

            // 알림 창은 메인스레드에서 띄운다(호스트가 트레이 아이콘·UI를 만진다).
            yield return new LambdaTool("notify", JarvisCategories.Timer, (a, h, ct) =>
            {
                var text = a.GetString("text", "");
                if (h == null) return Task.FromResult(ToolOutcome.Failure("not_ready"));
                h.ShowToast(a.GetString("title", AppInfo.DisplayName), text);
                return Task.FromResult(ToolOutcome.Success("알림을 띄웠어요"));   // loc-ignore
            }, mainThread: true);

            yield return new LambdaTool("get_datetime", JarvisCategories.Timer,
                (a, h, ct) => Task.FromResult(ToolOutcome.Success(DateTime.Now.ToString("yyyy-MM-dd (ddd) HH:mm:ss", Korean))));
        }

        /// <summary>날짜 표시는 한국어 요일로 — 배치/서버 환경에서 문화권을 못 찾으면 불변 문화로 떨어진다.</summary>
        static readonly CultureInfo Korean = MakeKorean();

        /// <summary>ko-KR 문화권을 얻되 실패하면 불변 문화권(요일이 영어 약자로 나온다).</summary>
        static CultureInfo MakeKorean()
        {
            // ICU가 빠진 빌드에서는 CultureNotFoundException이 아니라 다른 예외(플랫폼별)가 날 수 있다 —
            // 날짜 한 줄 때문에 도구가 죽으면 안 되니 무엇이 나오든 불변 문화로 떨어진다.
            try { return CultureInfo.GetCultureInfo("ko-KR"); }
            catch (Exception) { return CultureInfo.InvariantCulture; }
        }

        /// <summary>정수 범위 고정(포모도로 인자 상한용).</summary>
        static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;

        /// <summary>서비스가 없으면 not_ready, ArgumentException(시각 형식 등)은 bad_arg, 그 외 예외는 timer_failed로 감싸는 공용 껍데기.</summary>
        static Task<ToolOutcome> With(Func<Service> svc, Func<Service, ToolOutcome> body)
            => StoreTool.With(svc, body, "타이머 저장소가 아직 준비되지 않았어요", "timer_failed");   // loc-ignore
    }
}
