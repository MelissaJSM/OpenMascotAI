// ──────────────────────────────────────────────────────────────────────────────
// Notifications/NotificationFilter.cs
// 알림 필터(보고서 F14)의 순수 판정 — ① 허용·차단 목록(쉼표 구분 낱말: exe 이름과 통째로 같거나, 앱 이름·알림 제목에 들어 있으면 해당;
// 차단이 허용보다 먼저, 허용 목록이 비면 전부 허용) ② 같은 앱 알림 사이 최소 간격(통과한 알림 기준, 막힌 알림은 시계를 맞추지 않는다)
// ③ 경로(NotificationRouting: 미연결이면 버림, 바쁨·잠금·방해 금지면 모으기 또는 버림, 아니면 바로 보냄).
// Windows/Watchers/NotificationManager가 토스트·카톡 팝업마다 부른다(자비스 타이머 알림은 거치지 않는다). 엔진 비의존, EditMode 테스트 대상.
// EN: Pure notification filter: allow/block keyword lists (exact exe name, or contained in the app name / notification title; block wins,
//     an empty allow list allows all), a per-app minimum interval counted from the last passed notification, and the routing decision
//     (offline drops; busy, locked or do-not-disturb collects when enabled, else drops; otherwise send now).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Notifications
{
    /// <summary>필터 판정.</summary>
    public enum NotificationFilterVerdict
    {
        /// <summary>통과 — 이 알림으로 앱의 간격 시계를 맞췄다.</summary>
        Pass,
        /// <summary>차단 목록에 걸렸다.</summary>
        Blocked,
        /// <summary>허용 목록이 있는데 거기에 없다.</summary>
        NotAllowed,
        /// <summary>같은 앱의 직전 알림 뒤 최소 간격이 아직 안 지났다.</summary>
        TooSoon,
    }

    /// <summary>
    /// 허용·차단·앱별 최소 간격 판정기. 간격 시계(앱마다 마지막으로 통과한 시각)를 들고 있어 NotificationManager가 인스턴스 하나를 쓴다.
    /// 시각은 호출자의 단조 시계(초, realtimeSinceStartup 등)다.
    /// </summary>
    public sealed class NotificationFilter
    {
        readonly Dictionary<string, double> _lastPass = new Dictionary<string, double>();

        /// <summary>
        /// 알림 한 건 판정. appName = 알림을 띄운 앱의 표시 이름, exeName = 알 수 있으면 실행 파일 이름(카톡 팝업 "KakaoTalk", 토스트는 null),
        /// content = 알림 글("제목 - 본문" — 제목만 낱말 비교에 쓴다; 글이 없는 카톡 팝업은 null), allowCsv·blockCsv = 설정 원문, minIntervalSec = 0이면 간격 제한 없음.
        /// 통과하면 그 앱의 간격 시계를 now로 맞춘다.
        /// </summary>
        public NotificationFilterVerdict Check(string appName, string exeName, string content, string allowCsv, string blockCsv,
                                               double minIntervalSec, double now)
        {
            string title = TitleOf(content);
            if (Matches(DoNotDisturbRules.ParseList(blockCsv), appName, exeName, title)) return NotificationFilterVerdict.Blocked;
            var allow = DoNotDisturbRules.ParseList(allowCsv);
            if (allow.Count > 0 && !Matches(allow, appName, exeName, title)) return NotificationFilterVerdict.NotAllowed;
            string key = AppKey(appName, exeName);
            if (minIntervalSec > 0 && _lastPass.TryGetValue(key, out double last) && now - last < minIntervalSec)
                return NotificationFilterVerdict.TooSoon;
            _lastPass[key] = now;
            return NotificationFilterVerdict.Pass;
        }



        /// <summary>
        /// 낱말 목록(정규화됨 — DoNotDisturbRules.ParseList) 중 하나라도 해당하는가 — exe 이름과 통째로 같거나(확장자 무시), 앱 이름·제목에 들어 있으면
        /// (대소문자 무시) 해당.
        /// </summary>
        public static bool Matches(IReadOnlyList<string> keywords, string appName, string exeName, string title)
        {
            if (keywords == null || keywords.Count == 0) return false;
            string exe = DoNotDisturbRules.NormalizeExe(exeName);
            string app = (appName ?? "").ToLowerInvariant();
            string head = (title ?? "").ToLowerInvariant();
            foreach (var k in keywords)
            {
                if (string.IsNullOrEmpty(k)) continue;
                if (exe.Length > 0 && exe == k) return true;
                if (app.IndexOf(k, StringComparison.Ordinal) >= 0) return true;
                if (head.IndexOf(k, StringComparison.Ordinal) >= 0) return true;
            }
            return false;
        }

        /// <summary>알림 글의 제목 — 토스트 리스너가 "제목 - 본문"으로 합쳐 보낸다(LuciaToastListener). 구분이 없으면 글 전체가 제목.</summary>
        public static string TitleOf(string content)
        {
            if (string.IsNullOrEmpty(content)) return "";
            int cut = content.IndexOf(" - ", StringComparison.Ordinal);
            return cut < 0 ? content : content.Substring(0, cut);
        }

        /// <summary>간격 시계의 앱 키 — exe 이름을 알면 그것, 아니면 앱 표시 이름(소문자·앞뒤 공백 제거).</summary>
        static string AppKey(string appName, string exeName)
        {
            string exe = DoNotDisturbRules.NormalizeExe(exeName);
            return exe.Length > 0 ? "exe:" + exe : "app:" + (appName ?? "").Trim().ToLowerInvariant();
        }
    }

    /// <summary>필터를 통과한 알림의 경로.</summary>
    public enum NotificationRoute
    {
        /// <summary>버린다.</summary>
        Drop,
        /// <summary>지금 서버로 보낸다.</summary>
        SendNow,
        /// <summary>놓친 알림으로 모았다가 한가해지면 한 번에(Server.Protocol.MissedNotificationQueue).</summary>
        Collect,
    }

    /// <summary>알림 경로 판정(순수).</summary>
    public static class NotificationRouting
    {
        /// <summary>
        /// connected = 서버 연결, locked = 잠금 화면, dnd = 방해 금지 중, busy = 캐릭터가 바쁨(답변 재생·응답 대기·관찰 처리·입력 중),
        /// collect = "바쁠 때 온 알림 모으기" 설정. 미연결이면 버린다(다시 붙은 뒤 묵은 알림을 몰아 말하지 않게). 바쁨·잠금·방해 금지면
        /// 모으기가 켜졌을 때 모으고 아니면 예전처럼 버린다. 그 밖에는 바로 보낸다.
        /// </summary>
        public static NotificationRoute Decide(bool connected, bool locked, bool dnd, bool busy, bool collect)
        {
            if (!connected) return NotificationRoute.Drop;
            if (locked || dnd || busy) return collect ? NotificationRoute.Collect : NotificationRoute.Drop;
            return NotificationRoute.SendNow;
        }
    }
}
