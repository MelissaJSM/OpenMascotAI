// ──────────────────────────────────────────────────────────────────────────────
// Notifications/SelfToastFilter.cs
// 우리가 띄운 트레이 풍선이 윈도우 토스트 리스너로 되돌아오는 되먹임 차단(순수 로직).
// TrayIconService.SelfToasts가 소유 — ShowBalloon 직후 Remember, NotificationManager의 토스트 폴링에서 ShouldSuppress.
// EN: Pure content-based filter that drops our own tray balloons when Windows echoes them back through the toast
//     listener. Owned by TrayIconService (Remember after ShowBalloon); NotificationManager calls ShouldSuppress per toast.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.Text;

namespace OpenMascotAI.Notifications
{
    /// <summary>
    /// 우리가 띄운 트레이 풍선(Shell_NotifyIcon NIF_INFO)이 윈도우 토스트 리스너로 되돌아오는 것을 걸러 낸다.
    ///
    /// 왜 필요한가: Win10+는 트레이 풍선을 토스트로 변환해 액션 센터에 넣고,
    /// UserNotificationListener는 그것을 남의 앱 알림과 구분 없이 돌려준다(LuciaToastListener.cpp).
    /// 그래서 자비스가 띄운 타이머·notify 알림을 캐릭터가 "남이 보낸 알림"으로 다시 읽는 되먹임이 생긴다.
    /// (2026-08-26 실측: Player.log에 `[일반 알림] OpenMascotAI.exe: Lucia - … 시간이에요`)
    ///
    /// 왜 앱 이름으로 안 거르는가: 패키징되지 않은 앱은 AUMID가 없어 리스너가 돌려주는 앱 이름이
    /// 실행 파일명(`OpenMascotAI.exe`)이거나 빈 문자열이다 — 이름 변경·조회 실패에 그대로 깨진다.
    /// 그래서 **내용**으로 대조한다: 방금 띄운 본문의 앞부분이 토스트 내용에 들어 있으면 우리 것으로 본다.
    /// 리스너는 제목과 본문을 "제목 - 본문"으로 합쳐 주므로(LuciaToastListener.cpp:93) 통짜 비교가 아니라
    /// 부분 일치라야 하고, 본문이 "끝"처럼 짧아 식별력이 없을 때만 제목까지 함께 확인한다.
    ///
    /// 한 건은 한 번만 막는다 — 대조에 성공하면 기록을 지운다. 같은 문구의 진짜 알림이 뒤이어 와도 통과한다.
    /// 순수 로직(엔진 참조 없음) — 시각은 호출자가 초 단위로 넘긴다.
    /// </summary>
    public sealed class SelfToastFilter
    {
        /// <summary>기억해 두는 시간(초). 리스너 내부 1초 sleep + Poll 1초 게이트 + 액션 센터 등록 지연을 넉넉히 덮는다.</summary>
        public const float DefaultWindowSeconds = 8f;

        /// <summary>대조에 쓰는 앞부분 길이 — 윈도우가 뒤를 잘라도 맞도록 짧게 끊는다.</summary>
        const int KeyLength = 32;

        /// <summary>기억 상한 — 알림 폭주 시 무한정 자라지 않게. 넘치면 가장 오래된 것부터 버린다.</summary>
        const int MaxEntries = 16;

        /// <summary>본문만으로 우리 것이라 단정하기에 충분한 길이 — 이보다 짧으면 제목까지 맞아야 한다.</summary>
        const int MinBodyLength = 4;

        /// <summary>아직 되돌아오지 않은 풍선 기록(오래된 순).</summary>
        readonly List<Entry> _pending = new List<Entry>();
        /// <summary>기억 유지 시간(초).</summary>
        readonly float _window;

        /// <summary>풍선 1건의 대조 키 — 정규화·절단한 제목/본문과 만료 시각.</summary>
        struct Entry { public string Title; public string Body; public float Until; }

        /// <summary>기억 유지 시간을 정한다(0 이하면 기본값).</summary>
        public SelfToastFilter(float windowSeconds = DefaultWindowSeconds)
        {
            _window = windowSeconds > 0f ? windowSeconds : DefaultWindowSeconds;
        }

        /// <summary>지금 기억 중인 건수(테스트·진단용).</summary>
        public int PendingCount => _pending.Count;

        /// <summary>풍선을 띄운 직후 호출 — 이 내용이 토스트로 되돌아오면 버린다.</summary>
        public void Remember(string title, string text, float now)
        {
            Prune(now);
            string body = Clip(Normalize(text));
            string head = Clip(Normalize(title));
            // 본문이 짧은데 제목까지 없으면 무엇과도 헷갈릴 수 있다 — 아예 기억하지 않는다(과잉 억제 방지).
            if (body.Length == 0 && head.Length == 0) return;
            if (body.Length < MinBodyLength && head.Length == 0) return;
            if (_pending.Count >= MaxEntries) _pending.RemoveAt(0);
            _pending.Add(new Entry { Title = head, Body = body, Until = now + _window });
        }

        /// <summary>이 토스트 내용이 방금 우리가 띄운 것인가 — 맞으면 기록을 소비하고 true.</summary>
        public bool ShouldSuppress(string content, float now)
        {
            Prune(now);
            if (_pending.Count == 0) return false;
            string haystack = Normalize(content);
            if (haystack.Length == 0) return false;
            for (int i = 0; i < _pending.Count; i++)
            {
                if (!Matches(_pending[i], haystack)) continue;
                _pending.RemoveAt(i);   // 한 건은 한 번만
                return true;
            }
            return false;
        }

        /// <summary>만료된 기록 제거. 되돌아오지 않은 풍선(감지 꺼짐 등)이 쌓이지 않게 한다.</summary>
        void Prune(float now)
        {
            for (int i = _pending.Count - 1; i >= 0; i--)
                if (_pending[i].Until <= now) _pending.RemoveAt(i);
        }

        /// <summary>
        /// 이 기록이 토스트 내용과 맞는가. 본문이 충분히 길면 본문만으로 판정하고,
        /// 짧으면(빈 notify·"끝" 같은 한 글자) 제목까지 함께 나와야 우리 것으로 본다.
        /// </summary>
        static bool Matches(Entry e, string haystack)
        {
            bool bodyHit = e.Body.Length > 0 && haystack.IndexOf(e.Body, System.StringComparison.Ordinal) >= 0;
            if (e.Body.Length >= MinBodyLength) return bodyHit;
            if (e.Title.Length == 0) return false;
            if (haystack.IndexOf(e.Title, System.StringComparison.Ordinal) < 0) return false;
            return e.Body.Length == 0 || bodyHit;
        }

        /// <summary>대조에 쓸 앞부분만 남긴다 — 윈도우가 뒤를 잘라도 맞도록.</summary>
        static string Clip(string s) => s.Length <= KeyLength ? s : s.Substring(0, KeyLength);

        /// <summary>공백 접기 + 트림 — 리스너가 텍스트 요소를 이어 붙이며 공백을 바꿔도 맞도록.</summary>
        static string Normalize(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            var sb = new StringBuilder(s.Length);
            bool space = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsWhiteSpace(c)) { space = sb.Length > 0; continue; }
                if (space) { sb.Append(' '); space = false; }
                sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
