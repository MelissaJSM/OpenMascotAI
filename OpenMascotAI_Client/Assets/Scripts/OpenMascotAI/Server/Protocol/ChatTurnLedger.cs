// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/ChatTurnLedger.cs
// 채팅 대기 회계·턴 식별의 순수 로직 — chat 송신마다 req_id를 발급(Register)하고, chat_segment(Judge)·chat_end/error(Resolve)가
// 에코한 req_id로 승격/종결을 귀속시킨다. 선톡(source=observe|notification) 승격 조건과 리얼톡 OFF 뒤 늦은 발화 폐기도 여기.
// ServerClient.Streaming/Protocol 조각이 메인 스레드에서 부른다(스레드 안전 아님). Server.Protocol asmdef — EditMode 테스트 대상.
// EN: Pure turn ledger: issues a req_id per outgoing chat, promotes/accepts/rejects incoming segments by turn_id and
//     req_id, resolves pending entries on chat_end/error, and expires them by TTL. Driven by ServerClient on the
//     main thread; not thread-safe. Unit-tested in EditMode.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>세그먼트 프레임 판정 결과.</summary>
    public enum SegmentVerdict
    {
        /// <summary>진행 중 턴의 후속 세그먼트.</summary>
        Accept,
        /// <summary>대기 중 chat의 첫 세그먼트(seq 0) — 새 턴으로 승격, 해당 req_id 자격 소모(선톡 배경 턴은 자격을 소모하지 않음).</summary>
        Promote,
        /// <summary>낡은 턴(취소·선점된 턴)의 프레임 — 무시.</summary>
        Stale,
    }

    /// <summary>
    /// 클라 채팅 대기 회계(스펙 2026-09-02 §5-1). 보낸 chat마다 req_id를 발급·등록하고, 서버가 에코한
    /// req_id로 세그먼트 승격·종결·오류를 해당 chat에 정확히 귀속시킨다. 서버가 종결 프레임을 못 보낸
    /// chat은 TTL로 만료된다. req_id가 빈 프레임(구 서버)은 옛 카운터 규칙(가장 오래된 1건 소모)으로 폴백.
    /// 순수 C# — MonoBehaviour 배선은 ServerClient.Streaming.cs.
    /// </summary>
    public sealed class ChatTurnLedger
    {
        // 서버가 종결 프레임을 못 보낸 chat의 만료. 자비스 도구 턴은 첫 세그먼트까지 수 분이 걸릴 수 있으므로
        // 도구 활동 신호(tool_request·tool_running 하트비트 10초)마다 Touch로 갱신한다 — TTL은 '신호 없는 침묵'의 상한.
        /// <summary>종결 프레임 없는 chat이 대기 자격을 유지하는 최대 시간(초). Touch로 연장된다.</summary>
        public const float PendingTtlSec = 300f;
        /// <summary>한 턴의 만료를 Touch로 미룰 수 있는 최대 횟수(부록 S14 ③) — 10초 하트비트 기준 넉넉히 ~30분. 넘으면 더 연장하지 않아 TTL이 작동한다.</summary>
        public const int MaxTouchExtensions = 180;
        /// <summary>최초 등록 뒤 Touch로 미룰 수 있는 총 시간(초) — 이 창을 넘으면 도구 신호가 와도 연장하지 않는다(부록 S14 ③: 신호만 계속 와도 영원히 매달리지 않게).</summary>
        public const float MaxExtendWindowSec = 1800f;

        readonly List<(string id, float at)> _pending = new List<(string, float)>();   // 종결 미수신 chat: (req_id, 마지막 활동 시각) — 오래된 순
        readonly Dictionary<string, float> _firstAt = new Dictionary<string, float>(); // req_id별 최초 등록 시각(Touch 총 연장 창 기준)
        readonly Dictionary<string, int> _touches = new Dictionary<string, int>();     // req_id별 Touch 연장 횟수(상한 MaxTouchExtensions)
        readonly Dictionary<string, int> _calls = new Dictionary<string, int>();       // 턴(req_id)별 클라가 센 도구 실행 수(부록 S14 ②) — "" = 구 서버(식별자 없음)
        readonly Func<string> _newId;                                                   // req_id 생성기(테스트 주입)
        bool _expiredSinceTake;                                                         // TTL로 지운 pending이 있었는가 — TakeExpired가 가져간다(D26)

        /// <summary>idFactory는 테스트용 주입 지점 — 기본은 GUID(N 형식).</summary>
        public ChatTurnLedger(Func<string> idFactory = null)
        {
            _newId = idFactory ?? (() => Guid.NewGuid().ToString("N"));
        }

        /// <summary>재생 중(자막·오디오) 턴의 turn_id. null이면 없음.</summary>
        public string CurrentTurnId { get; private set; }
        /// <summary>
        /// 재생 중인 턴을 연 **클라 요청 ID**(Register가 발급한 req_id) — 서버가 시작한 선톡 턴이면 null.
        /// 서버 턴 ID(CurrentTurnId)와는 종류가 다르다. 첫 세그먼트로 승격된 뒤 같은 턴에 오는 도구 신호를 대조하는 데 쓴다(부록 S14).
        /// </summary>
        public string CurrentReqId { get; private set; }
        /// <summary>재생 중인 턴이 사용자 chat 턴인가(선톡이 아니라) — 구 서버(req_id 없음) 도구 신호 판정에 쓴다.</summary>
        bool _currentIsChat;
        /// <summary>종결 프레임을 아직 못 받은 chat 수.</summary>
        public int PendingCount => _pending.Count;
        /// <summary>종결 프레임을 못 받은 chat이 남아 있는가 — 관찰·알림 게이트가 본다.</summary>
        public bool IsWaiting => _pending.Count > 0;

        /// <summary>새 chat 송신 직전 호출 — req_id를 발급·등록해 돌려준다.</summary>
        public string Register(float now)
        {
            Expire(now);
            var id = _newId();
            _pending.Add((id, now));
            _firstAt[id] = now;
            _touches[id] = 0;
            _calls.Remove(id);        // 같은 id가 재사용돼도(테스트) 호출 수는 새로 센다
            _calls.Remove("");        // 구 서버(req_id 없음) 공용 카운터는 새 대화마다 초기화 — 턴 사이에 누적돼 영구 거부되는 것을 막는다
            return id;
        }

        /// <summary>
        /// _pending[i]를 지운다 — 최초 시각·연장 회계는 함께 지우고, 호출 수(_calls)는 clearCalls일 때만 지운다.
        /// 첫 세그먼트 승격은 턴이 이어지는 것이라 호출 수를 남기고(턴 중간부터 다시 세지 않게), 종결·만료는 지운다.
        /// </summary>
        void RemovePendingAt(int i, bool clearCalls)
        {
            var id = _pending[i].id;
            _pending.RemoveAt(i);
            if (string.IsNullOrEmpty(id)) return;
            _firstAt.Remove(id); _touches.Remove(id);
            if (clearCalls) _calls.Remove(id);
        }

        /// <summary>종결·오류 프레임 — 해당 req_id의 자격을 지운다(턴이 끝났으니 호출 수 회계도). 빈 값이면(구 서버) 가장 오래된 1건.</summary>
        public bool Resolve(string reqId)
        {
            if (string.IsNullOrEmpty(reqId))
            {
                if (_pending.Count == 0) return false;
                RemovePendingAt(0, clearCalls: true);
                return true;
            }
            int i = _pending.FindIndex(p => p.id == reqId);
            if (i < 0) return false;
            RemovePendingAt(i, clearCalls: true);
            return true;
        }

        /// <summary>
        /// 이 도구 신호(tool_request·tool_running)를 받아도 되는가(부록 S14 ①) — 사용자 chat 턴이 대기 중이거나 재생 중일 때만.
        /// req_id(새 서버가 싣는 **클라 요청 ID**)가 있으면 대기 중인 요청이거나 재생 중인 chat 턴을 연 요청(CurrentReqId)인지 대조한다 —
        /// 서버 턴 ID와는 비교하지 않는다. 없으면(구 서버) 대기 chat이 있거나 재생 중인 턴이 chat 턴일 때만 받는다.
        /// 서버가 시작한 선톡(관찰·알림) 턴은 도구 수락 대상이 아니다.
        /// </summary>
        public bool AcceptsToolSignal(string reqId)
        {
            if (string.IsNullOrEmpty(reqId)) return _pending.Count > 0 || (CurrentTurnId != null && _currentIsChat);
            return _pending.Exists(p => p.id == reqId) || (_currentIsChat && reqId == CurrentReqId);
        }

        /// <summary>재생 턴을 바꾼다 — 이전 턴이 다른 요청이었으면 그 턴의 호출 수 회계를 지운다(그 턴은 끝났다).</summary>
        void SetCurrent(string turnId, string reqId, bool isChat)
        {
            if (CurrentReqId != null && CurrentReqId != reqId) _calls.Remove(CurrentReqId);
            CurrentTurnId = turnId; CurrentReqId = reqId; _currentIsChat = isChat;
        }

        /// <summary>재생 턴이 끝났다 — 그 턴의 호출 수 회계를 지우고 현재 턴 표식을 비운다.</summary>
        void EndCurrent()
        {
            if (CurrentReqId != null) _calls.Remove(CurrentReqId);
            CurrentTurnId = null; CurrentReqId = null; _currentIsChat = false;
        }

        /// <summary>이 턴(req_id, 빈 값은 구 서버 공용 카운터)의 도구 실행 수를 1 늘려 돌려준다(부록 S14 ② — 클라에서도 한도를 센다).</summary>
        public int CountToolCall(string reqId)
        {
            var key = reqId ?? "";
            int n = (_calls.TryGetValue(key, out var c) ? c : 0) + 1;
            _calls[key] = n;
            return n;
        }

        /// <summary>source가 선톡(관찰·알림)인가 — 빈 값(구 서버)·"chat"은 채팅 턴.</summary>
        public static bool IsBackground(string source) => !string.IsNullOrEmpty(source) && source != "chat";

        /// <summary>리얼톡(화면 관찰) 발화의 source 값 — 서버 handlers/observe.py의 stream_plain_turn(source="observe").</summary>
        public const string ObserveSource = "observe";
        /// <summary>알림 감지 발화의 source 값 — 클라가 관찰 잠금을 걸고 보낸 notification op의 응답(서버 notification.SOURCE_NOTIFICATION).</summary>
        public const string NotificationSource = "notification";
        /// <summary>외부 트리거(POST /notify) 발화의 source 값 — 서버가 시작한 턴이라 클라 잠금이 없다(보고서 F23).</summary>
        public const string NotifySource = "notify";
        /// <summary>하루 첫 인사 발화의 source 값(보고서 F22) — 클라가 greeting op로 부탁했지만 관찰 잠금은 걸지 않는다.</summary>
        public const string GreetingSource = "greeting";

        /// <summary>
        /// 이 출처의 종결(chat_end·결과 프레임)이 관찰 잠금을 푸는가 — 클라가 잠금을 걸고 보낸 관찰·알림만. 외부 트리거·하루 첫 인사의 종결로
        /// 풀면 업로드·응답을 기다리던 다른 관찰 요청의 잠금이 풀려 겹쳐 나간다(S7 검토 (c)). 빈 값(chat·구 서버)은 아니다.
        /// </summary>
        public static bool HoldsObserveLock(string source) => source == ObserveSource || source == NotificationSource;

        /// <summary>답변 재생 중에 도착하면 버리지 않고 현재 답변 뒤로 미룰 선톡인가 — 외부 트리거·하루 첫 인사(S7 검토 (a)). 관찰·알림은 기존 규칙(버림).</summary>
        public static bool IsDeferrable(string source) => source == NotifySource || source == GreetingSource;

        /// <summary>
        /// 미뤄 둔 선톡 턴의 종결(chat_end)이 그 턴을 버리게 하는가 — 사용자가 말을 걸어 서버가 끊은 턴(error "cancelled")이나 문장 0건.
        /// 시간 초과·오류로 도중에 끝난 턴은 평소 재생처럼 받은 문장까지 말한다.
        /// </summary>
        public static bool DropsDeferredTurn(string error, int segments) => segments <= 0 || error == CancelledEndError;

        /// <summary>chat_end.error — 사용자 chat·chat_cancel이 서버 턴을 끊었다(서버 segment_stream.stream_plain_turn).</summary>
        public const string CancelledEndError = "cancelled";

        /// <summary>
        /// 리얼톡이 꺼진 뒤 도착한 관찰 발화를 버릴지(2026-09-13 버그 수정). 끄는 순간 이미 서버로 올라간 틱은
        /// 서버가 끝까지 처리해 한마디를 보내므로, 받는 쪽에서 시작을 막는다. 알림 선톡은 리얼톡과 무관한 기능이라
        /// 대상이 아니다. 클라 배선은 Judge의 busy에 합친다 — 새 턴 승격만 막히고 이미 재생 중인 턴의 후속
        /// 세그먼트는 Accept라 말하던 문장이 도중에 끊기지 않는다.
        /// </summary>
        public static bool DropObserveSpeech(string source, bool realTalkOn) => source == ObserveSource && !realTalkOn;

        /// <summary>
        /// 위와 같되 방해 금지('먼저 말 걸기 쉬기'·방해 금지 시간·프로그램)가 시작된 뒤 도착한 관찰 발화도 버린다(점검 2026-11-17 K-18).
        /// 쉬기를 켜는 순간 이미 서버로 올라간 틱의 한마디가 "쉬는 중"인데도 한 번 더 나왔다 — 리얼톡 끄기와 같은 까닭이라 같은 자리에서 막는다.
        /// 알림 발화(source=notification)는 대상이 아니다(자비스 타이머 통보는 방해 금지와 무관하고, 앱 알림은 보내기 전에 걸러진다).
        /// </summary>
        public static bool DropObserveSpeech(string source, bool realTalkOn, bool doNotDisturb)
            => source == ObserveSource && (!realTalkOn || doNotDisturb);

        /// <summary>세그먼트 프레임 판정. Promote면 CurrentTurnId를 turnId로 바꾼다(호출자가 이전 턴을 정리한다).
        /// 선톡(source≠chat) 첫 프레임은 내 chat 대기가 없고 재생 중인 답변도 없을 때만 승격하며 pending을 소모하지
        /// 않는다(스펙 2026-09-10 §4-2 — 기존 OnObserveResult의 무시 조건과 동일). busy는 호출자의 _hasActiveAnswer.</summary>
        public SegmentVerdict Judge(string turnId, int seq, string reqId, float now, string source = null, bool busy = false)
        {
            Expire(now);
            if (!string.IsNullOrEmpty(turnId) && turnId == CurrentTurnId) return SegmentVerdict.Accept;
            if (seq != 0) return SegmentVerdict.Stale;
            if (IsBackground(source))
            {
                if (_pending.Count > 0 || busy) return SegmentVerdict.Stale;
                SetCurrent(turnId, null, isChat: false);   // 선톡 턴 — 요청 ID가 없고 도구 수락 대상이 아니다
                return SegmentVerdict.Promote;
            }
            string consumed;
            if (string.IsNullOrEmpty(reqId))
            {
                if (_pending.Count == 0) return SegmentVerdict.Stale;   // 자격 0 — 취소된 턴의 늦은 첫 프레임
                consumed = _pending[0].id;                              // 구 서버: 가장 오래된 대기 요청이 이 턴의 요청
                RemovePendingAt(0, clearCalls: false);
            }
            else
            {
                int i = _pending.FindIndex(p => p.id == reqId);
                if (i < 0) return SegmentVerdict.Stale;
                consumed = reqId;
                RemovePendingAt(i, clearCalls: false);
            }
            // 승격은 턴이 이어지는 것 — 호출 수는 남기고, 같은 요청의 뒤따르는 도구 신호를 받을 수 있게 요청 ID를 기억한다.
            SetCurrent(turnId, consumed, isChat: true);
            return SegmentVerdict.Promote;
        }

        /// <summary>재생 종료 — 자기 턴일 때만 지운다(그 사이 승격된 새 턴 보호). 그 턴의 호출 수 회계도 지운다.</summary>
        public void EndTurn(string turnId)
        {
            if (turnId != null && turnId == CurrentTurnId) EndCurrent();
        }

        /// <summary>사용자 중단·새 메시지 — 재생 턴만 지우고 pending은 남긴다(서버 종결 프레임이 지운다). 재생 턴의 호출 수 회계는 지운다.</summary>
        public void CancelCurrentTurn() => EndCurrent();

        /// <summary>연결 끊김·종료 — 종결 프레임이 영원히 오지 않으므로 전부 초기화(만료 알림도 버린다 — 끊김 정리가 따로 한다).</summary>
        public void HardReset()
        {
            _pending.Clear();
            _firstAt.Clear();
            _touches.Clear();
            _calls.Clear();
            CurrentTurnId = null;
            CurrentReqId = null;
            _currentIsChat = false;
            _expiredSinceTake = false;
        }

        /// <summary>TTL을 넘긴 pending 제거(서버가 종결 프레임을 못 보낸 chat 방어) — 지운 건수를 돌려주고, 하나라도 지웠으면
        /// <see cref="TakeExpired"/>가 알린다(Register·Judge 안에서 지운 것도 포함).
        /// Register·Judge가 매 호출 부르므로(리얼톡 관찰 틱 포함) 빈 목록에서 델리게이트·클로저 재할당을 피한다.</summary>
        public int Expire(float now)
        {
            if (_pending.Count == 0) return 0;
            int removed = 0;
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                if (now - _pending[i].at > PendingTtlSec) { RemovePendingAt(i, clearCalls: true); removed++; }
            }
            if (removed > 0) _expiredSinceTake = true;
            return removed;
        }

        /// <summary>
        /// 지난 호출 뒤 TTL 만료로 지운 pending이 있었는가(가져가면 초기화). 호출부(ServerClient.Update)가 대기가 다 사라졌고
        /// 재생 중도 아니면 마이크 억제·로딩 표정을 푼다(D26 — 전에는 조용히 지워 "상태등은 켜졌는데 말이 안 먹히는" 상태가 남았다).
        /// Resolve·HardReset은 만료가 아니다(각자 정리 경로가 있다).
        /// </summary>
        public bool TakeExpired()
        {
            bool had = _expiredSinceTake;
            _expiredSinceTake = false;
            return had;
        }

        /// <summary>
        /// 마이크 억제를 풀어도 되는가 — 대기 중인 chat도, 재생 중인 턴도 없고, 호출부의 재생(playing = 자막·오디오)·첨부 업로드도 없을 때만.
        /// 남은 것이 있으면 그쪽의 종료(ResponseTextEnd(true))가 푼다. 끊김·TTL 만료 정리(D26)가 쓴다.
        /// </summary>
        public bool IdleForMic(bool playing, bool uploading)
            => _pending.Count == 0 && CurrentTurnId == null && !playing && !uploading;

        /// <summary>
        /// 끊김·TTL 만료 정리에서 마이크 억제를 풀지 — 억제가 실제로 걸려 있고(suppressed) <see cref="IdleForMic"/>일 때만.
        /// 억제가 안 걸려 있는데 재개를 부르면 VoicePipeline.Resume의 쿨다운이 괜히 돌아 말 첫머리를 버린다.
        /// </summary>
        public bool ShouldReleaseMic(bool suppressed, bool playing, bool uploading)
            => suppressed && IdleForMic(playing, uploading);

        /// <summary>
        /// 서버가 살아서 처리 중이라는 신호(구 서버 — req_id 없음). 모든 pending의 만료를 미루되, 각 턴의 연장 횟수·총 시간 상한
        /// 안에서만(부록 S14 ③) — 신호만 계속 와도 영원히 매달리지 않게 한다. 하나라도 연장했으면 true.
        /// </summary>
        public bool Touch(float now)
        {
            bool any = false;
            for (int i = 0; i < _pending.Count; i++)
                if (TryExtendAt(i, now)) any = true;
            return any;
        }

        /// <summary>
        /// 특정 턴(req_id)의 신호(새 서버) — 그 턴 하나만 상한 안에서 연장한다(부록 S14 ③). 대상이 없거나 상한을 넘었으면 false.
        /// req_id가 비면 구 서버로 보고 전체 연장(Touch(now))으로 떨어진다.
        /// </summary>
        public bool Touch(string reqId, float now)
        {
            if (string.IsNullOrEmpty(reqId)) return Touch(now);
            int i = _pending.FindIndex(p => p.id == reqId);
            return i >= 0 && TryExtendAt(i, now);
        }

        /// <summary>pending[i]의 만료 시각을 now로 미룬다 — 연장 횟수(MaxTouchExtensions)·총 창(MaxExtendWindowSec) 안일 때만. 미뤘으면 true.</summary>
        bool TryExtendAt(int i, float now)
        {
            var id = _pending[i].id;
            float first = _firstAt.TryGetValue(id, out var f) ? f : _pending[i].at;
            int touched = _touches.TryGetValue(id, out var t) ? t : 0;
            if (touched >= MaxTouchExtensions || now - first > MaxExtendWindowSec) return false;   // 상한 초과 — 더는 미루지 않아 TTL이 작동한다
            _pending[i] = (id, now);
            _touches[id] = touched + 1;
            return true;
        }
    }
}
