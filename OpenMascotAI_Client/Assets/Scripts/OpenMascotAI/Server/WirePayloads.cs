// ──────────────────────────────────────────────────────────────────────────────
// Server/WirePayloads.cs
// 클라↔서버 와이어 DTO 모음(JsonUtility 직렬화). HTTP 응답(/health·/upload/image·/asr·/asr/status·/asr/speaker/*·monitoring GPU),
// WS 수신 프레임(observe_result·chat_result·chat_segment·chat_end·monitoring·log_*_result·session_*_result·log_added·greeting_result·new_conversation_result),
// WS 송신 페이로드(Packet<T> 봉투 + chat·chat_cancel·observe·notification·greeting·new_conversation·client_pong·log_query/log_delete/log_delete_all·session_list/session_switch/session_rename/session_delete).
// 필드명은 서버 JSON 키와 1:1이라 바꾸면 양쪽을 같이 고쳐야 한다. 소비자는 ServerClient 조각들과 로그창.
// EN: Wire DTOs shared with the server (JsonUtility): HTTP responses, incoming WS frames and outgoing WS payloads
//     wrapped in Packet<T>. Field names mirror the server's JSON keys; change both sides together.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using UnityEngine;
// ReSharper disable InconsistentNaming

// WirePayloads: 서버와 주고받는 DTO 모음(구 ServerStatus.cs, 2026-09-17 개명 — 미사용 5타입 삭제).
// Protocol asmdef는 noEngineReferences: true라 [Serializable]·JsonUtility 의존 DTO를 받을 수 없어
// Assembly-CSharp(이 파일)에 둔다.
namespace OpenMascotAI.Server
{
    #region Response Data Structures (응답 데이터 구조)

    /// <summary>
    /// 개별 GPU의 상태 정보를 담는 클래스입니다.
    /// </summary>
    [Serializable]
    public class GpuInfo
    {
        [Tooltip("GPU 인덱스 ID")]
        public int gpu_id;

        [Tooltip("GPU 모델명")]
        public string gpu_name;

        [Tooltip("현재 사용 중인 VRAM 용량 (MB). 서버가 못 재면 -1(gpu_report가 None→-1; JsonUtility는 null을 0으로 써 버린다) → GpuCardFormat이 \"?\"로 표시. 구 서버 필드 누락도 -1")]
        public int gpu_used = -1;

        [Tooltip("전체 VRAM 용량 (MB)")]
        public int gpu_total;

        [Tooltip("부하 %(0~100). 서버가 못 재면 -1(gpu_report가 None→-1). 구 서버 필드 누락은 기본값 -1 — 음수 = 부하 생략(GpuCardFormat 계약)")]
        public int gpu_load = -1;

        [Tooltip("이 GPU를 쓰는 기능 태그(LLM·TTS·감정분석·ASR). 구 서버는 null")]
        public string[] gpu_roles;
    }

    /// <summary>
    /// 이미지 업로드 결과 응답을 담는 클래스입니다. (POST /upload/image — ok면 image_id를 chat/observe/notification에 실어 보낸다)
    /// </summary>
    [Serializable] public class UploadImageResponse { public bool ok; public string image_id; }

    /// <summary>
    /// 서버 /asr 응답(발화 WAV 판정 결과)을 담는 클래스입니다.
    /// </summary>
    [Serializable]
    public class AsrResponse
    {
        [Tooltip("판정 성공 여부")]
        public bool ok;

        [Tooltip("판정 코드 (ok/silent/disabled/not_ready/error/non_korean/not_owner/bad_format/speaker_error)")]
        public string code;

        [Tooltip("인식된 텍스트")]
        public string text;

        [Tooltip("감지된 언어")]
        public string language;

        [Tooltip("화자 판정 유사도 (판정 안 했으면 -2 = SpeakerVerdict.NotJudged)")]
        public float similarity = OpenMascotAI.Server.Protocol.SpeakerVerdict.NotJudged;
    }

    /// <summary>
    /// 서버 /asr/status 응답(마이크 시작 게이트용 ASR 설정/준비 상태)을 담는 클래스입니다.
    /// </summary>
    [Serializable]
    public class AsrStatusResponse
    {
        [Tooltip("서버에서 ASR 기능이 활성화되어 있는지 여부")]
        public bool enabled;

        [Tooltip("ASR 모델이 요청을 처리할 준비가 되었는지 여부")]
        public bool ready;

        [Tooltip("현재 모델로 등록된 화자가 있는지 여부")]
        public bool speaker_enrolled;

        [Tooltip("등록은 있으나 화자 모델이 바뀌어 재등록이 필요한지 여부")]
        public bool speaker_stale;

        [Tooltip("서버에 화자 임베딩 모델이 설치되어 판정 가능한지 여부")]
        public bool speaker_ready;
    }

    /// <summary>
    /// ok 여부만 돌려주는 응답(예: DELETE /asr/speaker)을 담는 클래스입니다.
    /// </summary>
    [Serializable]
    public class OkResponse
    {
        [Tooltip("성공 여부")]
        public bool ok;

        [Tooltip("실패 사유 코드 (성공이면 없음)")]
        public string code;
    }

    /// <summary>
    /// 서버 /asr/speaker/enroll 응답(등록 샘플 5개 업로드 결과)을 담는 클래스입니다.
    /// </summary>
    [Serializable]
    public class SpeakerEnrollResponse
    {
        [Tooltip("등록 성공 여부")]
        public bool ok;

        [Tooltip("결과 코드 (ok/count/bad_format/too_short/inconsistent/speaker_error/error)")]
        public string code;

        [Tooltip("bad_format·too_short·inconsistent일 때 문제 샘플 번호 (없으면 -1)")]
        public int index = -1;

        [Tooltip("등록에 쓰인 샘플 수")]
        public int sample_count;

        [Tooltip("서버가 권장하는 엄격도 임계값")]
        public float suggested_threshold;
    }

    /// <summary>
    /// 서버 /asr/speaker/calibrate 응답(보정 샘플 1개 업로드 결과)을 담는 클래스입니다.
    /// </summary>
    [Serializable]
    public class SpeakerCalibrateResponse
    {
        [Tooltip("보정 성공 여부")]
        public bool ok;

        [Tooltip("결과 코드 (ok/not_enrolled/bad_format/too_short/speaker_error)")]
        public string code;

        [Tooltip("등록 화자와의 유사도")]
        public float similarity;

        [Tooltip("서버가 권장하는 엄격도 임계값")]
        public float suggested_threshold;
    }

    // [DTO Definition]
    /// <summary>op observe(클라→서버) 페이로드 — 업로드한 화면 캡처와 활성 창 메타, 발화 적극성·검색 허용을 함께 보낸다(ProcessObserveRoutine).</summary>
    [Serializable]
    public class ObservePayload
    {
        /// <summary>/upload/image가 돌려준 캡처 id.</summary>
        public string image_id;
        public string process;   // 활성 창 프로세스명 (스펙 2026-09-02 §4-2, 비면 서버가 '메타 없음')
        public string title;     // 활성 창 제목 (클라에서 200자 절단)
        public string speak_level;   // 발화 적극성 quiet|normal|active|silent (스펙 2026-09-08 speak-level §3-2·quiet-observe §4, 비면 서버가 normal)
        public bool lookup = true;   // 모르는 대상 웹 검색 허용(스펙 2026-09-08 observe-lookup §3-4)
        public bool tts = true;      // 조용한 모드(보고서 F10)면 false — 서버가 이 발화의 목소리를 만들지 않는다(구 서버는 무시)
    }

    // 알림 전송용 페이로드
    /// <summary>op notification(클라→서버) 페이로드 — 알림을 띄운 앱 이름·본문·(있으면) 업로드한 캡처 id(NotificationRoutine).
    /// tts: 조용한 모드(보고서 F10)면 false.</summary>
    [Serializable]
    public class NotificationPayload
    {
        public string app_name; public string content; public string image_id; public bool tts = true;
    }

    /// <summary>op greeting(클라→서버, 보고서 F22) — 그날 첫 접속 때 한 번. tts: 조용한 모드면 false. 서버는 greeting_result 한 건으로 답한다.</summary>
    [Serializable] public class GreetingPayload { public bool tts = true; }

    /// <summary>greeting_result(서버→클라, 보고서 F22) — spoken(말했는가)·reason(spoken|already_greeted|superseded|empty|error)·date(서버 기준 오늘).
    /// 클라는 spoken·already_greeted일 때만 그날 인사를 마친 것으로 기록한다(DailyGreetingSession).</summary>
    [Serializable] public class GreetingResult { public string op; public bool spoken; public string reason; public string date; }

    /// <summary>op new_conversation(클라→서버, 보고서 F3) — 서버가 진행 중인 턴 뒤에 새 세션을 열고(빈 세션이면 재사용) request_id를 에코한다.</summary>
    [Serializable] public class NewConversationPayload { public string request_id; }

    /// <summary>new_conversation_result(서버→클라, 보고서 F3·세션 2026-10-08) — ok=false면 새 대화를 열지 못했다. session_id = 새(또는 재사용한) 세션 —
    /// 현재 클라는 읽지 않는다(로그창이 다시 조회해 받는다). created(새로 만들었는가 — 빈 세션이면 false, "이미 새 대화예요")는 일부러 필드로 두지 않는다:
    /// 구 서버는 키가 없어 JsonUtility가 false로 남기고 Started가 AlreadyNew로 바뀌어 버리므로, 원문 JSON에서 따로 판정한다(NewConversationRequest.ParseCreated).
    /// boundary_log_id도 로그창이 다시 조회해 받으므로 여기서는 읽지 않는다.</summary>
    [Serializable] public class NewConversationResult { public string op; public string request_id; public bool ok; public int session_id; }

    /// <summary>observe_result/notification_result(서버→클라, 비스트리밍 선톡) — should_speak이 false면 나머지는 reason만 의미 있다.</summary>
    [Serializable] public class ObserveResult
    {
        /// <summary>프레임 op 에코.</summary>
        public string op;
        /// <summary>캐릭터가 말을 걸지 여부(서버 게이트 판정).</summary>
        public bool should_speak;
        /// <summary>발화 문장(should_speak일 때).</summary>
        public string llm_response;
        /// <summary>판정 사유 — 디버그 로그용.</summary>
        public string reason;
        /// <summary>발화 감정(빈 값이면 Neutral).</summary>
        public string emotion;
        /// <summary>TTS 결과 파일명(없으면 읽기 시간 폴백).</summary>
        public string audio_filename;
        /// <summary>단발 선톡의 출처 — 외부 트리거(notify)·하루 첫 인사(greeting)일 때만 서버가 싣는다(S7). 없으면(관찰·알림·구 서버) op로 정한다.</summary>
        public string source;
    }

    /// <summary>chat_result(서버→클라, 레거시 단일 프레임 답변 — 서버 STREAM_CHAT=False일 때만). 필드는 ObserveResult와 같은 뜻.</summary>
    [Serializable] public class ChatResult { public string op; public string llm_response; public string emotion; public string audio_filename; }

    /// <summary>스트리밍 채팅 문장 세그먼트(서버→클라, flat) — 스펙 2026-08-31 §4. req_id = 클라가 보낸 chat의 식별자 에코(2026-09-02 §3).
    /// source: chat|observe|notification(빈 값=chat, 구 서버) — 선톡 스트리밍(2026-09-10 §4-1).</summary>
    [Serializable] public class ChatSegment { public string op; public string turn_id; public int seq; public string text; public string emotion; public string audio_filename; public bool tts_enabled; public string req_id; public string source; }

    /// <summary>스트리밍 채팅 턴 종료(서버→클라, flat). emotion은 전문 재분석 결과 — 표정만 갱신. req_id 에코 포함.
    /// source: chat|observe|notification(빈 값=chat, 구 서버) — 선톡 스트리밍(2026-09-10 §4-1).</summary>
    [Serializable] public class ChatEnd { public string op; public string turn_id; public string llm_response; public string emotion; public int segments; public string error; public string req_id; public string source; }

    /// <summary>error(서버→클라, 무방출 오류 종결 — Core/server/handlers/common.ws_error). message는 서버 예외 문자열 그대로,
    /// req_id는 어느 chat의 실패인지(구 서버·레거시 자비스 경로는 없음). 클라가 사유를 말풍선으로 보인다(C1).</summary>
    [Serializable] public class ServerErrorFrame { public string op; public int code; public string message; public string req_id; }

    /// <summary>monitoring 응답. auto_roles = 자동(-1) 지정인데 GPU가 2장 이상이라 어느 장치인지 확정 못 한 기능 태그(스펙 2026-09-09 §3-2).</summary>
    [Serializable] public class MonitoringPacket { public string op; public string status; public GpuInfo[] gpus; public string[] auto_roles; }

    #endregion

    #region WebSocket DTOs (웹소켓 데이터 전송 객체)

    // ========= JSON 직렬화용 DTO =========

    /// <summary>
    /// 웹소켓 통신을 위한 기본 패킷 구조입니다.
    /// </summary>
    /// <typeparam name="T">데이터 페이로드 타입</typeparam>
    [Serializable]
    public class Packet<T>
    {
        [Tooltip("작업 코드 (Operation Code)")]
        public string op;

        [Tooltip("실제 전송할 데이터")]
        public T data;
    }

    /// <summary>
    /// 채팅 전송용 페이로드입니다.
    /// </summary>
    [Serializable]
    public class ChatPayload
    {
        [Tooltip("채팅 메시지 내용")]
        public string text;

        [Tooltip("감정 분석 요청 여부")]
        public bool emotion;

        [Tooltip("첨부된 이미지 ID 목록")]
        public List<string> image_ids;

        [Tooltip("사고 모드")]
        public bool think;

        [Tooltip("클라 발급 요청 식별자 — 서버가 세그먼트·종결·오류 프레임에 에코(스펙 2026-09-02 §3)")]
        public string req_id;

        [Tooltip("사용자 입력 시각 (YYYY-MM-DD HH:MM:SS) — 서버가 로그 기록 시 사용, 없으면 수신 시각 폴백")]
        public string user_time;

        [Tooltip("자비스 모드 설정(평면) — 서버 jarvis_tools가 읽는다. enabled=false면 서버는 기존 경로")]
        public OpenMascotAI.Jarvis.JarvisChatPayload jarvis;

        [Tooltip("조용한 모드(보고서 F10)면 false — 서버가 이 턴의 목소리를 만들지 않는다(글·감정은 그대로). 구 서버는 무시")]
        public bool tts = true;

    }

    /// <summary>진행 중 스트리밍 턴 중단 요청(클라→서버)용 페이로드입니다.</summary>
    [Serializable]
    public class ChatCancelPayload
    {
        [Tooltip("중단할 턴 ID (chat_segment.turn_id) — 서버는 검증하지 않고 디버깅 로그용")]
        public string turn_id;
    }

    /// <summary>
    /// 클라이언트 핑/퐁 응답용 페이로드입니다.
    /// </summary>
    [Serializable]
    public class ClientPongPayload
    {
        [Tooltip("타임스탬프")]
        public float ts;
    }

    /// <summary>
    /// 데이터가 없는 요청(예: 모니터링 시작)을 위한 빈 페이로드입니다.
    /// </summary>
    [Serializable]
    public class EmptyPayload { }
    
    // ========= 로그 RPC(log_query / log_delete / log_delete_all)용 DTO =========

    /// <summary>
    /// 로그 목록 조회 요청 페이로드입니다. (limit=0, offset=0이면 전체 조회)
    /// q: 검색어(부분 일치, C12) — 비면(JsonUtility는 null을 ""로 쓴다) 기존 동작(전체). 서버 계약(S7)의 선택 필드라 구버전 서버는 무시한다.
    /// </summary>
    [Serializable] public class LogQueryPayload { public string request_id; public int limit; public int offset; public string q; }

    /// <summary>
    /// 로그 1건 삭제 요청 페이로드입니다.
    /// </summary>
    [Serializable] public class LogDeletePayload { public string request_id; public int log_id; }

    /// <summary>
    /// 로그 전체 삭제 요청 페이로드입니다.
    /// </summary>
    [Serializable] public class LogDeleteAllPayload { public string request_id; }

    /// <summary>
    /// 로그 목록 조회 응답입니다. (request_id는 최상위 — logs는 LogData와 1:1)
    /// truncated: 서버가 최신 LOG_QUERY_MAX_ROWS(2000)행으로 잘라 보냈으면 true(2026-09-17 리뷰 후속).
    /// 구버전 서버는 이 필드를 보내지 않으므로 JsonUtility 기본값 false로 안전하게 남는다.
    /// session_id: 이 목록이 속한 대화 세션(스펙 2026-10-08 §5-1 — log_query는 늘 현재 세션만 돌려준다). 구버전 서버는 키가 없어 0.
    /// </summary>
    [Serializable] public class LogQueryResult { public string op; public string request_id; public List<LogData> logs; public bool truncated; public int session_id; }

    /// <summary>
    /// 서버가 로그 1행을 기록한 직후 밀어 주는 푸시(2026-09-11, record_log). log는 LogData 7필드와 1:1 —
    /// 로그창이 열려 있으면 그 한 건만 붙인다(LogController.AppendLog).
    /// </summary>
    [Serializable] public class LogAddedMsg { public string op; public LogData log; }

    /// <summary>
    /// 로그 삭제/전체 삭제 응답입니다. (request_id는 최상위)
    /// </summary>
    [Serializable] public class LogOpResult { public string op; public string request_id; public bool ok; }

    // ========= 대화 세션 RPC(session_list / session_switch / session_rename / session_delete)용 DTO — 스펙 2026-10-08 §5-1 =========
    // 응답은 로그 op와 같은 규칙: request_id 에코, 실패면 ok=false이고 int 필드는 0·문자열 필드는 ""(JsonUtility가 null을 못 가른다), error에 사유.

    /// <summary>세션 목록 요청.</summary>
    [Serializable] public class SessionListPayload { public string request_id; }

    /// <summary>현재 세션 전환 요청 — 다음 턴부터 그 세션의 히스토리를 읽는다.</summary>
    [Serializable] public class SessionSwitchPayload { public string request_id; public int session_id; }

    /// <summary>세션 제목 변경 요청(1~40자, 정제는 서버가).</summary>
    [Serializable] public class SessionRenamePayload { public string request_id; public int session_id; public string title; }

    /// <summary>세션 삭제 요청 — 그 세션의 로그와 거기서 추출한 기억이 지워진다.</summary>
    [Serializable] public class SessionDeletePayload { public string request_id; public int session_id; }

    /// <summary>세션 한 건(session_list_result.sessions[]) — 서버 sessions 표의 열 + 로그 수.</summary>
    [Serializable] public class SessionData { public int id; public string title; public string created_at; public string updated_at; public int count; }

    /// <summary>session_list_result — current_session_id와 updated_at 내림차순 목록.</summary>
    [Serializable] public class SessionListResult { public string op; public string request_id; public bool ok; public int current_session_id; public List<SessionData> sessions; public string error; }

    /// <summary>session_switch_result(session_id)·session_rename_result(title)·session_delete_result(current_session_id) 공용 — 쓰이지 않는 필드는 0/"".</summary>
    [Serializable] public class SessionOpResult { public string op; public string request_id; public bool ok; public int session_id; public string title; public int current_session_id; public string error; }

    /// <summary>
    /// 통신상태 점검용 코드입니다.
    /// </summary>
    [Serializable]
    public class HealthResponse
    {
        /// <summary>서버 상태 문자열(현재 클라는 읽지 않는다).</summary>
        public string status;
        /// <summary>로드된 LLM 이름 — gemma-3 1b/270m 판정(멀티모달 버튼 잠금)에 쓴다.</summary>
        public string model_name;
        /// <summary>서버 캐릭터 이름 — 호출명(voice.callName)으로 저장된다.</summary>
        public string character_name;

        [Tooltip("서버 버전(X.Y.Z) — 구버전 서버는 키가 없어 null (JsonUtility). 클라이언트 버전 호환 안내 근거")]
        public string version;

        [Tooltip("서버 TTS(목소리) 켜짐 여부 — 구버전 서버는 키가 없어 false로 보이므로, 키 존재는 원문 문자열로 따로 판정한다(mascot_status)")]
        public bool tts_enabled;
    }

    #endregion
}
