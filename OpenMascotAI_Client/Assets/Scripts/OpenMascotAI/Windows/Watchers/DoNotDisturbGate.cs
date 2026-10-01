// ──────────────────────────────────────────────────────────────────────────────
// Windows/Watchers/DoNotDisturbGate.cs
// 방해 금지(보고서 F13)의 런타임 입구 — 설정(doNotDisturb)·지금 시각(현지 분·UTC)·앞 창 프로세스(목록이 있을 때만 ForegroundProbe로 조회)를 모아
// Notifications.DoNotDisturbRules.Judge에 넘긴다. 리얼톡 캡처(DesktopObserver — 막히면 캡처·업로드·observe를 하지 않는다)와 알림 발화
// (NotificationManager — 막히면 놓친 알림으로 모으거나 버린다), 상태등 라벨(StatusLights)이 같은 판정을 쓴다. 사용자가 직접 보낸 채팅·하루 첫 인사는 거치지 않는다.
// 메인 스레드 전용. 상태등처럼 매 프레임 묻는 곳은 Cached(1초 묶음)를 쓴다.
// EN: Runtime entry point for do-not-disturb: gathers settings, the current time and (only when a program list is set) the foreground
//     process, then asks DoNotDisturbRules. Shared by RealTalk capture, notification speech and the status-light label. Main thread only.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Notifications;
using UnityEngine;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.Windows.Watchers
{
    /// <summary>방해 금지 판정 입구(메인 스레드).</summary>
    public static class DoNotDisturbGate
    {
        /// <summary>Cached가 같은 답을 돌려주는 시간(초) — 앞 창 조회(P/Invoke·프로세스 이름)를 매 프레임 하지 않게.</summary>
        const float CacheSec = 1f;

        // 매번 델리게이트를 새로 만들지 않게 캐시(정적 메서드 그룹 변환은 캐시되지 않는다)
        static readonly Func<string> s_foreground = () => ForegroundProbe.Query().process;
        static DndReason s_cached;
        static float s_cachedAt = float.NegativeInfinity;

        /// <summary>지금 막혀 있는 까닭(None = 말을 걸어도 된다). 설정이 없으면 None.</summary>
        public static DndReason Now()
        {
            var d = S.Current != null ? S.Current.doNotDisturb : null;
            if (d == null) return DndReason.None;
            var input = new DndInput(d.scheduleOn, d.startMinute, d.endMinute, DoNotDisturbRules.MinuteOfDay(DateTime.Now),
                                     d.apps, d.snoozeUntilUtcTicks, DateTime.UtcNow.Ticks);
            return DoNotDisturbRules.Judge(input, s_foreground);
        }

        /// <summary>Now를 1초 묶음으로 — 상태등 라벨처럼 매 프레임 묻는 곳.</summary>
        public static DndReason Cached()
        {
            float t = Time.unscaledTime;
            if (t - s_cachedAt < CacheSec) return s_cached;
            s_cachedAt = t;
            s_cached = Now();
            return s_cached;
        }

        /// <summary>일시 방해 금지 남은 분(올림, 없으면 0) — 길이와 무관.</summary>
        public static int SnoozeRemainingMinutes()
        {
            var d = S.Current != null ? S.Current.doNotDisturb : null;
            return d == null ? 0 : DoNotDisturbRules.SnoozeRemainingMinutes(d.snoozeUntilUtcTicks, DateTime.UtcNow.Ticks);
        }

        /// <summary>판정을 다시 하게 한다(트레이 토글·설정 확인 직후 상태등이 1초를 기다리지 않게).</summary>
        public static void Invalidate() => s_cachedAt = float.NegativeInfinity;
    }
}
