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

        readonly List<(string id, float at)> _pending = new List<(string, float)>();   // 종결 미수신 chat: (req_id, 마지막 활동 시각) — 오래된 순
        readonly Func<string> _newId;                                                   // req_id 생성기(테스트 주입)
        bool _expiredSinceTake;                                                         // TTL로 지운 pending이 있었는가 — TakeExpired가 가져간다(D26)

        /// <summary>idFactory는 테스트용 주입 지점 — 기본은 GUID(N 형식).</summary>
        public ChatTurnLedger(Func<string> idFactory = null)
        {
            _newId = idFactory ?? (() => Guid.NewGuid().ToString("N"));
        }

        /// <summary>재생 중(자막·오디오) 턴의 turn_id. null이면 없음.</summary>
        public string CurrentTurnId { get; private set; }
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
            return id;
        }

        /// <summary>종결·오류 프레임 — 해당 req_id의 자격을 지운다. 빈 값이면(구 서버) 가장 오래된 1건.</summary>
        public bool Resolve(string reqId)
        {
            if (string.IsNullOrEmpty(reqId))
            {
                if (_pending.Count == 0) return false;
                _pending.RemoveAt(0);
                return true;
            }
            int i = _pending.FindIndex(p => p.id == reqId);
            if (i < 0) return false;
            _pending.RemoveAt(i);
            return true;
        }

        /// <summary>source가 선톡(관찰·알림)인가 — 빈 값(구 서버)·"chat"은 채팅 턴.</summary>
        public static bool IsBackground(string source) => !string.IsNullOrEmpty(source) && source != "chat";

        /// <summary>리얼톡(화면 관찰) 발화의 source 값 — 서버 handlers/observe.py의 stream_plain_turn(source="observe").</summary>
        public const string ObserveSource = "observe";

        /// <summary>
        /// 리얼톡이 꺼진 뒤 도착한 관찰 발화를 버릴지(2026-09-13 버그 수정). 끄는 순간 이미 서버로 올라간 틱은
        /// 서버가 끝까지 처리해 한마디를 보내므로, 받는 쪽에서 시작을 막는다. 알림 선톡은 리얼톡과 무관한 기능이라
        /// 대상이 아니다. 클라 배선은 Judge의 busy에 합친다 — 새 턴 승격만 막히고 이미 재생 중인 턴의 후속
        /// 세그먼트는 Accept라 말하던 문장이 도중에 끊기지 않는다.
        /// </summary>
        public static bool DropObserveSpeech(string source, bool realTalkOn) => source == ObserveSource && !realTalkOn;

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
                CurrentTurnId = turnId;
                return SegmentVerdict.Promote;
            }
            if (string.IsNullOrEmpty(reqId))
            {
                if (_pending.Count == 0) return SegmentVerdict.Stale;   // 자격 0 — 취소된 턴의 늦은 첫 프레임
                _pending.RemoveAt(0);
            }
            else
            {
                int i = _pending.FindIndex(p => p.id == reqId);
                if (i < 0) return SegmentVerdict.Stale;
                _pending.RemoveAt(i);
            }
            CurrentTurnId = turnId;
            return SegmentVerdict.Promote;
        }

        /// <summary>재생 종료 — 자기 턴일 때만 지운다(그 사이 승격된 새 턴 보호).</summary>
        public void EndTurn(string turnId)
        {
            if (turnId != null && turnId == CurrentTurnId) CurrentTurnId = null;
        }

        /// <summary>사용자 중단·새 메시지 — 재생 턴만 지우고 pending은 남긴다(서버 종결 프레임이 지운다).</summary>
        public void CancelCurrentTurn() => CurrentTurnId = null;

        /// <summary>연결 끊김·종료 — 종결 프레임이 영원히 오지 않으므로 전부 초기화(만료 알림도 버린다 — 끊김 정리가 따로 한다).</summary>
        public void HardReset()
        {
            _pending.Clear();
            CurrentTurnId = null;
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
                if (now - _pending[i].at > PendingTtlSec) { _pending.RemoveAt(i); removed++; }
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

        /// <summary>서버가 살아서 이 턴을 처리 중이라는 신호(tool_request·tool_running) — 모든 pending의 만료 시각을 지금으로 미룬다.</summary>
        public void Touch(float now)
        {
            for (int i = 0; i < _pending.Count; i++) _pending[i] = (_pending[i].id, now);
        }
    }
}
