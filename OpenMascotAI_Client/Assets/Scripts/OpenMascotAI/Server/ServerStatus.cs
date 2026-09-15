using System;
using System.Collections.Generic;
using System.Data;
using UnityEngine;
// ReSharper disable InconsistentNaming

namespace OpenMascotAI.Server
{
    #region Request Data Structures (요청 데이터 구조)

    /// <summary>
    /// 일반적인 텍스트 대화 요청 데이터를 담는 클래스입니다.
    /// </summary>
    [Serializable]
    class RequestData
    {
        [Tooltip("사용자가 입력한 텍스트")]
        public string text;

        [Tooltip("감정 분석 활성화 여부")]
        public bool emotion;
    }

    #endregion

    #region Response Data Structures (응답 데이터 구조)

    /// <summary>
    /// 서버로부터 받은 대화 응답 데이터를 담는 클래스입니다.
    /// </summary>
    [Serializable]
    class ServerResponse
    {
        [Tooltip("LLM이 생성한 텍스트 응답")]
        public string llm_response;

        [Tooltip("분석된 감정 상태 (예: Happy, Sad, Idle)")]
        public string emotion_analysis;

        [Tooltip("TTS 생성 결과 음성 파일 URL")]
        public string audio_url; 
    }

    /// <summary>
    /// 서버의 상태 정보를 담는 클래스입니다.
    /// </summary>
    [Serializable]
    class ServerStatus
    {
        [Tooltip("서버 상태 문자열 (예: ok, error)")]
        public string status;
    }

    /// <summary>
    /// 서버 모니터링 응답 데이터를 담는 클래스입니다.
    /// </summary>
    [Serializable]
    public class MonitoringResponse
    {
        [Tooltip("모니터링 상태")]
        public string status;

        [Tooltip("감지된 GPU 정보 목록")]
        public GpuInfo[] gpus;
    }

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
    /// 이미지 업로드 결과 응답을 담는 클래스입니다.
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
    [Serializable]
    public class ObservePayload
    {
        public string image_id;
        public string process;   // 활성 창 프로세스명 (스펙 2026-09-02 §4-2, 비면 서버가 '메타 없음')
        public string title;     // 활성 창 제목 (클라에서 200자 절단)
        public string speak_level;   // 발화 적극성 quiet|normal|active|silent (스펙 2026-09-08 speak-level §3-2·quiet-observe §4, 비면 서버가 normal)
        public bool lookup = true;   // 모르는 대상 웹 검색 허용(스펙 2026-09-08 observe-lookup §3-4)
    }
        
    // 알림 전송용 페이로드
    [Serializable]
    public class NotificationPayload
    {
        public string app_name; public string content; public string image_id;
    }

    [Serializable] public class ObserveResult 
    { 
        public string op; 
        public bool should_speak; 
        public string llm_response; 
        public string reason;
        public string emotion;        
        public string audio_filename; 
    }
        
    [Serializable] public class ChatResult { public string op; public string llm_response; public string emotion; public string audio_filename; }

    /// <summary>스트리밍 채팅 문장 세그먼트(서버→클라, flat) — 스펙 2026-08-31 §4. req_id = 클라가 보낸 chat의 식별자 에코(2026-09-02 §3).
    /// source: chat|observe|notification(빈 값=chat, 구 서버) — 선톡 스트리밍(2026-09-10 §4-1).</summary>
    [Serializable] public class ChatSegment { public string op; public string turn_id; public int seq; public string text; public string emotion; public string audio_filename; public bool tts_enabled; public string req_id; public string source; }

    /// <summary>스트리밍 채팅 턴 종료(서버→클라, flat). emotion은 전문 재분석 결과 — 표정만 갱신. req_id 에코 포함.
    /// source: chat|observe|notification(빈 값=chat, 구 서버) — 선톡 스트리밍(2026-09-10 §4-1).</summary>
    [Serializable] public class ChatEnd { public string op; public string turn_id; public string llm_response; public string emotion; public int segments; public string error; public string req_id; public string source; }

    /// <summary>monitoring 응답. auto_roles = 자동(-1) 지정인데 GPU가 2장 이상이라 어느 장치인지 확정 못 한 기능 태그(스펙 2026-09-09 §3-2).</summary>
    [Serializable] public class MonitoringPacket { public string op; public string status; public GpuInfo[] gpus; public string[] auto_roles; }

    #endregion

    #region MySQL Status (MySQL 상태 정보)

    /// <summary>
    /// MySQL 데이터베이스 연결 상태 정보를 정의하는 클래스입니다.
    /// </summary>
    [Serializable]
    public class MysqlStatusInfo
    {
        [Tooltip("현재 연결 상태 (Open, Closed 등)")]
        public ConnectionState state;

        [Tooltip("상태 설명 메시지")]
        public string message;

        [Tooltip("UI 표시용 텍스트 색상")]
        public Color textColor;

        public MysqlStatusInfo(ConnectionState state, string message, Color textColor)
        {
            this.state = state;
            this.message = message;
            this.textColor = textColor;
        }

        /// <summary>
        /// 미리 정의된 상태별 정보 목록입니다(현재 어디서도 읽지 않는 죽은 코드). message는 원문(키)으로 남겨둔다 —
        /// 나중에 표시할 일이 생기면 Loc.T(message)로 번역한다(정적 초기화라 여기서 번역하면 원문으로 굳는다).
        /// </summary>
        public static List<MysqlStatusInfo> statusInfos = new List<MysqlStatusInfo>
        {
            new(ConnectionState.Closed, "닫힘", Color.red),   // loc-key
            new(ConnectionState.Open, "열림", Color.green),   // loc-key
            new(ConnectionState.Connecting, "연결 중", Color.yellow),   // loc-key
            new(ConnectionState.Executing, "명령 실행 중", Color.black),   // loc-key
            new(ConnectionState.Fetching, "데이터 수신 중", Color.black),   // loc-key
            new(ConnectionState.Broken, "연결 손상됨", Color.red)   // loc-key
        };
    }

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
    /// </summary>
    [Serializable] public class LogQueryPayload { public string request_id; public int limit; public int offset; }

    /// <summary>
    /// 로그 1건 삭제 요청 페이로드입니다.
    /// </summary>
    [Serializable] public class LogDeletePayload { public string request_id; public int log_id; }

    /// <summary>
    /// 로그 전체 삭제 요청 페이로드입니다.
    /// </summary>
    [Serializable] public class LogDeleteAllPayload { public string request_id; }

    /// <summary>
    /// 로그 목록 조회 응답입니다. (request_id는 최상위 — logs는 LogData 6필드와 1:1)
    /// </summary>
    [Serializable] public class LogQueryResult { public string op; public string request_id; public List<LogData> logs; }

    /// <summary>
    /// 서버가 로그 1행을 기록한 직후 밀어 주는 푸시(2026-09-11, record_log). log는 LogData 6필드와 1:1 —
    /// 로그창이 열려 있으면 그 한 건만 붙인다(LogController.AppendLog).
    /// </summary>
    [Serializable] public class LogAddedMsg { public string op; public LogData log; }

    /// <summary>
    /// 로그 삭제/전체 삭제 응답입니다. (request_id는 최상위)
    /// </summary>
    [Serializable] public class LogOpResult { public string op; public string request_id; public bool ok; }

    /// <summary>
    /// 통신상태 점검용 코드입니다.
    /// </summary>
    [Serializable]
    public class HealthResponse
    {
        public string status;
        public string model_name;
        public string character_name;

        [Tooltip("서버 버전(X.Y.Z) — 구버전 서버는 키가 없어 null (JsonUtility). 클라이언트 버전 호환 안내 근거")]
        public string version;
    }

    #endregion
}
