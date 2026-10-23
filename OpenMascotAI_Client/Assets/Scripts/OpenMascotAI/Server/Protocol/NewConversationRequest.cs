// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/NewConversationRequest.cs
// 새 대화 시작(보고서 F3)의 순수 규칙 — 보낸 요청(request_id) 하나의 응답 대조와 시간 초과 판정,
// created 판정(ParseCreated — 빈 세션 재사용은 AlreadyNew), 결과별 안내 문구, 확인 카드 문구.
// 서버는 new_conversation을 연결별 큐에 넣어 진행 중인 턴 뒤에 처리하므로, 서버가 앞선 일(채팅 대기·선톡)을 하는 동안은 기다리고
// 한가해진 뒤 QuietTimeoutSec 동안 new_conversation_result가 없으면 시간 초과를 알린다 — 구 서버(op를 모름)면 "최신 버전인지 확인",
// 이 op를 아는 서버(/health에 llm_mode)면 "답이 늦다"(K8 검토 2b). 바쁜 동안은 긴 자비스 턴도 기다린다(AbsoluteTimeoutSec는 안전 상한, 2a).
// 시간 초과를 알린 뒤 온 응답도 실제 결과로 한 번 받는다(2c).
// 새 대화를 여는 흐름(Preflight — 연결·기다리는 요청 확인, Send — 보내고 결과마다 안내)도 여기 하나다 — 트레이·캐릭터 메뉴 '새 대화 시작'과 대화 기록 창
// "+ 새 대화"가 함께 쓴다(확인 없이, C5·C6 검토 후속 M8 — 전에는 두 곳에 같은 흐름이 따로 있었다).
// ServerClient(요청·응답·Update 시간 초과)와 확인 카드 베이커(문구 상수)가 쓴다. Server.Protocol asmdef — EditMode 테스트 대상.
// EN: Pure rules for "start a new conversation" (F3): matches the reply to the request id, times out only after the server
//     has gone quiet (it queues the op behind the turn in progress; a safety cap sits past the longest busy turn), still accepts a
//     late reply once after the timeout notice, reads the reply's created flag (a reused empty session is AlreadyNew), and holds
//     the notices and confirm-card copy.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>새 대화 시작 요청 하나의 결과.</summary>
    public enum NewConversationOutcome
    {
        /// <summary>서버가 새 세션을 열었다(ok=true, created=true).</summary>
        Started,
        /// <summary>서버가 실패를 알렸다(ok=false).</summary>
        Failed,
        /// <summary>응답이 오지 않았다 — 구 서버(op를 모름, /health에 llm_mode 없음)일 가능성이 크다.</summary>
        TimedOut,
        /// <summary>서버에 연결돼 있지 않다(보내기 전·응답 전 끊김).</summary>
        NotConnected,
        /// <summary>새 대화 시작을 아는 서버(/health에 llm_mode, S7 이상)인데 답이 늦다 — 결과가 오면 다시 알린다(K8 검토 2b).</summary>
        Delayed,
        /// <summary>서버가 새로 만들지 않고 비어 있던 현재 세션을 그대로 썼다(ok=true, created=false) — "이미 새 대화예요"(스펙 2026-10-08 §6-2).</summary>
        AlreadyNew,
    }

    /// <summary>보낸 new_conversation 하나 — request_id 대조와 시간 초과 판정(순수, 메인 스레드).</summary>
    public sealed class NewConversationRequest
    {
        /// <summary>서버가 한가해진 뒤 이만큼(초) 응답이 없으면 시간 초과로 본다.</summary>
        public const float QuietTimeoutSec = 15f;
        /// <summary>
        /// 바쁨 표식이 끝내 풀리지 않을 때의 안전 상한(초, 보낸 때부터) — 채팅 대기 회계가 바쁨을 유지할 수 있는 최장(도구 신호 연장 창 1800초 +
        /// 신호 없는 침묵 TTL 300초)보다 짧지 않다. 예전 상한(330초)은 바쁨을 무시해 긴 자비스 턴(도구 8회, 회당 300초) 도중에
        /// "서버가 답하지 않았다"고 잘못 알렸다(K8 검토 2a).
        /// </summary>
        public const float AbsoluteTimeoutSec = ChatTurnLedger.MaxExtendWindowSec + ChatTurnLedger.PendingTtlSec;

        // 확인 카드 문구 넷 — 트레이·우클릭 '새 대화 시작'은 확인 없이 바로 시작한다(스펙 2026-10-16 character-app-ui §9-4, 2026-10-13 사용자 결정 — 캐릭터 앱 C6).
        // 카드(Dimmers/NewConversationAlert)는 씬에 남아 쓰지 않는다(지우려면 베이크가 필요) — 아래 상수는 그 씬 글자의 원문이고 옛 베이커(ServerFeatureUiBaker·
        // NewConversationCardBaker — 재실행 금지)가 대조한다. 본문의 창 이름은 '대화 기록 창'(캐릭터 앱 C7 — 씬 글은 SettingsLayoutSpec.NewConversationCardBody,
        // 같은 글 — EditMode UiText/SceneTextSourcesTests가 맞춘다).
        /// <summary>확인 카드 머리 문구(번역 키 — 베이커가 씬에 굽고 SceneLocalizer가 번역한다).</summary>
        public const string ConfirmTitle = "새 대화 시작";   // loc-key
        /// <summary>확인 카드 본문(번역 키) — 대화 세션(2026-10-08): 지금 대화는 목록에 남고 돌아올 수 있다.</summary>
        public const string ConfirmBody = "지금 대화는 목록에 남고 새 대화를 시작해요. 대화 기록 창에서 언제든 돌아올 수 있어요.";   // loc-key
        /// <summary>확인 카드 확인 버튼(번역 키).</summary>
        public const string ConfirmOk = "새 대화 시작";   // loc-key
        /// <summary>확인 카드 취소 버튼(번역 키).</summary>
        public const string ConfirmCancel = "취소";   // loc-key

        /// <summary>요청 식별자(서버가 new_conversation_result.request_id로 에코한다).</summary>
        public string RequestId { get; }

        readonly float _sentAt;   // 보낸 시각 — AbsoluteTimeoutSec 기준
        float _quietSince;        // 서버가 마지막으로 바빴던 시각(처음엔 보낸 시각) — QuietTimeoutSec 기준
        bool _answered;           // 응답을 받았다(늦은 응답 포함) — 같은 응답을 두 번 알리지 않는다

        /// <summary>보낸 시각(now)과 식별자로 만든다.</summary>
        public NewConversationRequest(string requestId, float now)
        {
            RequestId = requestId;
            _sentAt = now;
            _quietSince = now;
        }

        /// <summary>이 요청의 응답인가 — 빈 값은 아니다.</summary>
        public bool Matches(string requestId) => !string.IsNullOrEmpty(requestId) && requestId == RequestId;

        /// <summary>시간 초과인가 — serverBusy(채팅 대기·재생·선톡 대기)인 동안은 기다리고, 한가해진 뒤 QuietTimeoutSec이 지나면 true.
        /// 보낸 뒤 AbsoluteTimeoutSec이 지나면(바쁨 표식이 끝내 안 풀린 경우) 바쁘더라도 true. 매 프레임 부른다(바쁜 시각을 기록한다).</summary>
        public bool TimedOut(float now, bool serverBusy)
        {
            if (now - _sentAt >= AbsoluteTimeoutSec) return true;
            if (serverBusy) { _quietSince = now; return false; }
            return now - _quietSince >= QuietTimeoutSec;
        }

        /// <summary>시간 초과를 이미 알렸는가 — 그 뒤에도 응답을 기다린다(늦은 응답은 실제 결과로 알린다, K8 검토 2c).</summary>
        public bool TimeoutNotified { get; private set; }

        /// <summary>시간 초과를 알렸다고 표시한다 — 다시 알리지 않고, 이후 응답은 늦은 응답(late)으로 받는다.</summary>
        public void MarkTimeoutNotified() => TimeoutNotified = true;

        /// <summary>이 요청의 응답을 받는다 — request_id가 맞고 아직 받지 않았을 때 한 번만 true. late = 시간 초과를 알린 뒤에 왔다.</summary>
        public bool TryAccept(string requestId, out bool late)
        {
            late = TimeoutNotified;
            if (_answered || !Matches(requestId)) return false;
            _answered = true;
            return true;
        }

        /// <summary>시간 초과 때 알릴 결과 — 서버가 이 op를 안다(/health에 llm_mode, S7 이상)면 늦을 뿐(Delayed), 모르면 구 서버(TimedOut).</summary>
        public static NewConversationOutcome TimeoutOutcome(bool serverKnowsOp)
            => serverKnowsOp ? NewConversationOutcome.Delayed : NewConversationOutcome.TimedOut;

        /// <summary>응답의 ok·created → 결과. created=false(빈 세션 재사용)는 AlreadyNew.</summary>
        public static NewConversationOutcome OutcomeFor(bool ok, bool created)
            => !ok ? NewConversationOutcome.Failed : created ? NewConversationOutcome.Started : NewConversationOutcome.AlreadyNew;

        /// <summary>응답의 ok → 결과(created를 모르면 새로 만든 것으로 본다 — 구 서버).</summary>
        public static NewConversationOutcome OutcomeFor(bool ok) => OutcomeFor(ok, true);

        const string CreatedKey = "\"created\"";

        /// <summary>
        /// new_conversation_result 원문 JSON의 최상위 created. 키가 없거나(구 서버) 값이 불리언이 아니면 true. JsonUtility는 없음과 false를 가르지
        /// 못해 원문에서 읽는다(LogWindowMarker.ParseWindowStart와 같은 이유). 본문 안의 큰따옴표는 \" 로 이스케이프돼 있어 "키" 꼴은 진짜 키에서만 나온다.
        /// </summary>
        public static bool ParseCreated(string json)
        {
            if (string.IsNullOrEmpty(json)) return true;
            int k = json.IndexOf(CreatedKey, StringComparison.Ordinal);
            if (k < 0) return true;
            int i = k + CreatedKey.Length;
            while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
            if (i >= json.Length || json[i] != ':') return true;
            i++;
            while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
            return string.CompareOrdinal(json, i, "false", 0, 5) != 0;
        }

        /// <summary>결과 안내 말풍선 문구(사람 이름 없음). 시작했으면 이전 대화가 어디 있는지도 말한다 — 트레이·대화 기록 창 "+ 새 대화"가 같은 문장(스펙 §5-2).</summary>
        public static string Notice(NewConversationOutcome outcome)
        {
            switch (outcome)
            {
                case NewConversationOutcome.Started:
                    return Loc.T("새 대화를 시작했어요. 이전 대화는 대화 기록 창 왼쪽 목록에 있어요.");
                case NewConversationOutcome.AlreadyNew:
                    return Loc.T("이미 새 대화예요.");
                case NewConversationOutcome.Failed:
                    return Loc.T("새 대화를 시작하지 못했어요. 잠시 뒤 다시 해 주세요.");
                case NewConversationOutcome.TimedOut:
                    return Loc.T("서버가 답하지 않아 새 대화를 시작하지 못했어요. 서버가 최신 버전인지 확인해 주세요.");
                case NewConversationOutcome.Delayed:
                    return Loc.T("서버의 답이 늦어지고 있어요. 새 대화 결과는 답이 오면 알려 드릴게요.");
                default:   // 연결 없음 — 할 일까지(캐릭터 앱 C9 — C7·C8 검토 후속 M-12: 전에는 무슨 일만 말했다)
                    return Loc.T("서버에 연결되어 있지 않아 새 대화를 시작하지 못했어요. 서버에 연결된 뒤 다시 해 주세요.");
            }
        }

        /// <summary>이미 보낸 요청의 응답을 기다리는 중에 다시 눌렀을 때의 안내.</summary>
        public static string AlreadyPendingNotice => Loc.T("새 대화를 시작하는 중이에요. 지금 답이 끝나면 적용돼요.");

        /// <summary>
        /// 새 대화 시작의 앞 단계 — 트레이·캐릭터 메뉴 '새 대화 시작'과 대화 기록 창 "+ 새 대화"가 함께 쓴다(확인 없이 — 2026-10-13 사용자 결정, C5·C6 검토 후속 M8).
        /// 연결돼 있지 않으면 그 안내를, 응답을 기다리는 요청이 있으면 기다리는 중 안내를 notify로 넣고 false. 보내도 되면 true.
        /// </summary>
        public static bool Preflight(bool connected, bool pending, Action<string> notify)
        {
            if (!connected) { notify?.Invoke(Notice(NewConversationOutcome.NotConnected)); return false; }
            if (pending) { notify?.Invoke(AlreadyPendingNotice); return false; }
            return true;
        }

        /// <summary>
        /// 새 대화 시작 요청을 보낸다(request — ServerClient.RequestNewConversation). 보냈으면 결과마다(시간 초과·늦음 안내 뒤 늦게 온 실제 결과도) onOutcome을 부른 뒤
        /// 그 안내를 notify로 넣는다. 보내지 못했으면(이미 기다리는 요청) onNotSent를 부르고 기다리는 중 안내를 넣는다. 보냈으면 true.
        /// </summary>
        public static bool Send(Func<Action<NewConversationOutcome>, bool> request, Action<string> notify,
            Action<NewConversationOutcome> onOutcome = null, Action onNotSent = null)
        {
            bool sent = request != null && request(outcome =>
            {
                onOutcome?.Invoke(outcome);
                notify?.Invoke(Notice(outcome));
            });
            if (!sent)
            {
                onNotSent?.Invoke();
                notify?.Invoke(AlreadyPendingNotice);
            }
            return sent;
        }
    }
}
