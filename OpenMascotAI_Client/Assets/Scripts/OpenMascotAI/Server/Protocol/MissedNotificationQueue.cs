// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/MissedNotificationQueue.cs
// 바쁠 때(답변 재생·응답 대기·입력 중·방해 금지·잠금) 온 앱 알림을 모았다가 한가해지면 "놓친 알림 n건" 한 번으로 서버에 보내는 대기열(보고서 F14).
// 상한 Capacity건(넘치면 가장 오래된 것부터 버리되 건수는 센다)·나이 MaxAgeSec(두 시간 넘은 알림은 뒤늦게 말하지 않는다)·한가 여유 IdleGraceSec는
// 공통 기반 IdleDeferral(K8 선톡 미루기와 같은 모델)이 맡는다. 카톡 팝업 그림은 마지막 한 장만 남긴다 — 새 그림이 오거나 항목이 버려지면 앞 그림 파일
// 경로를 호출자에게 돌려줘 지우게 한다(D24: 캡처 파일이 쌓이지 않게). 요약 글(서버 notification op의 content)은 LLM이 읽는 한국어다(화면에 안 보임).
// Windows/Watchers/NotificationManager가 쓴다. 엔진 비의존, EditMode 테스트 대상. 메인 스레드 전용.
// EN: Collects app notifications that arrive while the character is busy (answering, waiting, typing, do-not-disturb, locked) and releases
//     them as one "n missed notifications" summary once idle (report F14). Capacity/age/idle grace come from the shared IdleDeferral core
//     (same model as the K8 deferred speech queue). Only the newest KakaoTalk image is kept; superseded or dropped image paths are handed
//     back so the caller can delete the files. The summary text is Korean for the LLM (never shown on screen).
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.Text;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>모아 둔 알림 한 건.</summary>
    public sealed class MissedNotification
    {
        /// <summary>알림을 띄운 앱 이름(서버 app_name과 같은 값).</summary>
        public string App;
        /// <summary>알림 글(서버 content와 같은 값).</summary>
        public string Content;
        /// <summary>첨부 그림 파일(카톡 팝업 캡처) — 더 새 그림이 오면 null로 비운다(파일은 호출자가 지운다).</summary>
        public string ImagePath;
    }

    /// <summary>한 번에 보낼 요약 — 서버 notification op의 app_name·content·첨부 그림.</summary>
    public sealed class MissedNotificationSummary
    {
        /// <summary>놓친 건수(상한을 넘어 버린 것 포함).</summary>
        public int Count;
        /// <summary>요약 글에 실은 건수(상한 이하).</summary>
        public int Listed;
        /// <summary>app_name — 실은 알림의 앱 이름들(처음 나온 순, 같은 앱은 한 번, 길면 줄임).</summary>
        public string AppName;
        /// <summary>content — "놓친 알림 n건…" 머리와 한 줄씩의 알림(LLM용 한국어).</summary>
        public string Content;
        /// <summary>마지막으로 온 그림(없으면 null) — 보낸 뒤 호출자가 지운다(업로드 경로가 지운다).</summary>
        public string ImagePath;
    }

    /// <summary>놓친 알림 모으기(순수, 메인 스레드).</summary>
    public sealed class MissedNotificationQueue
    {
        /// <summary>모아 둘 수 있는 건수 — 넘치면 가장 오래된 것부터 버린다(건수는 요약에 남는다).</summary>
        public const int Capacity = 10;
        /// <summary>이보다 오래된 알림은 꺼낼 때 버린다(초) — 두 시간. 밤새 쌓인 알림을 아침에 몰아 말하지 않는다.</summary>
        public const float MaxAgeSec = 2f * 60f * 60f;
        /// <summary>한가해진 뒤 요약을 보내기까지의 여유(초) — 답이 끝나자마자 이어 붙지 않게.</summary>
        public const float IdleGraceSec = 3f;
        /// <summary>요약 한 줄에 싣는 알림 글자 수 상한(넘으면 줄이고 "…").</summary>
        public const int ItemMaxChars = 80;
        /// <summary>app_name 글자 수 상한(넘으면 줄이고 "…").</summary>
        public const int AppNameMaxChars = 40;

        const string Ellipsis = "…";
        const string UnknownApp = "알림";        // loc-ignore — 서버(LLM)로 보내는 app_name 대체값
        const string EmptyContent = "(내용 없음)";   // loc-ignore — 서버(LLM)로 보내는 알림 글 대체값

        readonly IdleDeferral<MissedNotification> _core = new IdleDeferral<MissedNotification>(Capacity, MaxAgeSec, IdleGraceSec);
        readonly List<MissedNotification> _scratch = new List<MissedNotification>();   // 버린 항목 받기(재사용)
        int _overflow;   // 상한을 넘어 버린 건수 — 요약의 n에 더한다

        /// <summary>모아 둔 건수(상한 이하).</summary>
        public int Count => _core.Count;

        /// <summary>놓친 건수(모아 둔 것 + 넘쳐 버린 것).</summary>
        public int Missed => _core.Count + _overflow;

        /// <summary>
        /// 알림 한 건을 모은다. imagePath(카톡 캡처)가 있으면 앞서 모아 둔 그림은 더 쓰지 않으므로 그 경로를 obsoleteImages에 담는다.
        /// 상한을 넘어 버린 항목에 그림이 있었으면 그것도 담는다(호출자가 파일을 지운다). obsoleteImages가 null이면 담지 않는다.
        /// </summary>
        public void Add(string app, string content, string imagePath, float now, List<string> obsoleteImages)
        {
            if (!string.IsNullOrEmpty(imagePath))
            {
                for (int i = 0; i < _core.Count; i++)
                {
                    var old = _core[i];
                    if (string.IsNullOrEmpty(old.ImagePath)) continue;
                    obsoleteImages?.Add(old.ImagePath);
                    old.ImagePath = null;
                }
            }
            _scratch.Clear();
            _overflow += _core.Push(new MissedNotification { App = app, Content = content, ImagePath = imagePath }, now, _scratch);
            Release(_scratch, obsoleteImages);
        }

        /// <summary>요약을 보낼 때인가 — 모아 둔 것이 있고 한가함이 IdleGraceSec 넘게 이어졌을 때(아니면 잰 시간을 지운다).</summary>
        public bool ShouldFlush(bool idle, float now) => _core.ShouldFlush(idle, now);

        /// <summary>
        /// 오래된 것을 버린 뒤 남은 알림을 모두 꺼내 요약 한 건으로 만든다(버린 항목의 그림은 obsoleteImages에). 남은 것이 없으면 false(센 건수도 비운다).
        /// </summary>
        public bool TryTakeSummary(float now, out MissedNotificationSummary summary, List<string> obsoleteImages)
        {
            _scratch.Clear();
            var items = _core.TakeAll(now, _scratch);
            Release(_scratch, obsoleteImages);
            int overflow = _overflow;
            _overflow = 0;
            if (items.Count == 0) { summary = null; return false; }
            summary = Summarize(items, items.Count + overflow, obsoleteImages);
            return true;
        }

        /// <summary>전부 버린다(알림 감지를 껐을 때·씬 정리) — 그림 경로는 obsoleteImages에.</summary>
        public void Clear(List<string> obsoleteImages)
        {
            _scratch.Clear();
            _core.Clear(_scratch);
            Release(_scratch, obsoleteImages);
            _overflow = 0;
        }

        /// <summary>버린 항목의 그림 경로를 out 목록에 옮긴다.</summary>
        static void Release(List<MissedNotification> gone, List<string> obsoleteImages)
        {
            foreach (var g in gone)
                if (!string.IsNullOrEmpty(g.ImagePath)) obsoleteImages?.Add(g.ImagePath);
            gone.Clear();
        }

        /// <summary>요약 만들기 — 머리("놓친 알림 n건(바쁜 동안 온 것을 모았어요)", 넘친 게 있으면 "중 최근 k건") + 한 줄씩 "i. [앱] 글" + 그림 안내.</summary>
        static MissedNotificationSummary Summarize(List<MissedNotification> items, int count, List<string> obsoleteImages)
        {
            string image = null, imageApp = null;
            for (int i = items.Count - 1; i >= 0; i--)
            {
                if (string.IsNullOrEmpty(items[i].ImagePath)) continue;
                if (image == null) { image = items[i].ImagePath; imageApp = AppOf(items[i]); }
                else obsoleteImages?.Add(items[i].ImagePath);   // 마지막 한 장만(Add가 이미 비웠어야 하지만 방어)
            }

            var sb = new StringBuilder();
            if (count > items.Count)
                sb.Append("놓친 알림 ").Append(count).Append("건 중 최근 ").Append(items.Count).Append("건(바쁜 동안 온 것을 모았어요)");   // loc-ignore — LLM용 요약
            else
                sb.Append("놓친 알림 ").Append(count).Append("건(바쁜 동안 온 것을 모았어요)");   // loc-ignore — LLM용 요약
            var apps = new List<string>();
            for (int i = 0; i < items.Count; i++)
            {
                string app = AppOf(items[i]);
                if (!apps.Contains(app)) apps.Add(app);
                sb.Append('\n').Append(i + 1).Append(". [").Append(app).Append("] ").Append(Shorten(ContentOf(items[i]), ItemMaxChars));
            }
            if (image != null) sb.Append("\n(함께 보낸 그림은 마지막으로 온 ").Append(imageApp).Append(" 알림 화면이에요)");   // loc-ignore — LLM용 요약

            return new MissedNotificationSummary
            {
                Count = count,
                Listed = items.Count,
                AppName = Shorten(string.Join(", ", apps), AppNameMaxChars),
                Content = sb.ToString(),
                ImagePath = image,
            };
        }

        /// <summary>앱 이름(비면 대체값, 앞뒤 공백 제거).</summary>
        static string AppOf(MissedNotification n) => string.IsNullOrWhiteSpace(n.App) ? UnknownApp : n.App.Trim();

        /// <summary>알림 글(비면 대체값, 줄바꿈은 한 줄로).</summary>
        static string ContentOf(MissedNotification n)
            => string.IsNullOrWhiteSpace(n.Content) ? EmptyContent : n.Content.Replace('\r', ' ').Replace('\n', ' ').Trim();

        /// <summary>max 글자를 넘으면 줄이고 끝에 "…"(전체가 max 글자 이하).</summary>
        static string Shorten(string s, int max)
        {
            if (s == null || s.Length <= max) return s ?? "";
            return s.Substring(0, max - Ellipsis.Length) + Ellipsis;
        }
    }
}
