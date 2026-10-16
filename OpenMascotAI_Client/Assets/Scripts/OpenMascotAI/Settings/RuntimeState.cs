// ──────────────────────────────────────────────────────────────────────────────
// Settings/RuntimeState.cs
// 저장되지 않는 세션 전역 상태 — 부팅·모드 토글·VAD 모델 존재·서버 버전·화자 검증 캐시.
// AudioBridge(마이크 파이프라인)·GUI(설정 탭·트레이·InputHandler)·Capture 등 여러 곳이 정적 필드를 직접 읽고 쓴다(메인스레드).
// EN: Non-persisted session globals (boot/mode flags, VAD model presence, server version, speaker-verification
//     cache) read and written directly by the audio pipeline and GUI; main-thread only.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Settings
{
    /// <summary>시작 화면이 메인 화면에 넘겨주는 '설정 창을 열어 커서를 둘 칸'(스펙 2026-10-16 character-app-ui §8-5, 결정 6). 0값은 없음.</summary>
    public enum SettingsHandoff
    {
        /// <summary>넘겨줄 것 없음.</summary>
        None,
        /// <summary>[서버 주소 바꾸기] — '서버 연결' 탭의 서버 주소 칸.</summary>
        ServerAddress,
        /// <summary>[접속 코드 넣기] — '서버 연결' 탭의 접속 코드 칸.</summary>
        AccessCode,
    }

    /// <summary>
    /// 저장되지 않는 세션 상태 — 구 SettingData의 비영속 필드 이관.
    /// 영속 설정은 SettingsService.Current, 여기는 앱 생명주기 동안만 유효한 플래그.
    /// </summary>
    public static class RuntimeState
    {
        // 시작 화면 [서버 주소 바꾸기]·[접속 코드 넣기](캐릭터 앱 C3) — 서버 없이 시작한 뒤 메인 화면 설치가 끝나면 한 번 쓰고 비운다
        // (GUI/Bootstrap/UiRuntimeBootstrap.Handoff). 시작 화면에는 설정 창이 없어 새 화면을 만들지 않는다.
        public static SettingsHandoff PendingSettingsHandoff;
        // 구 IsIntroServer(인트로 서버 연결 확인)는 설정 재구축 17에서 삭제됐다 —
        // 읽는 곳이 0건인 기록 전용 필드였고, 헬스체크 결과는 인트로 단계 진행 판정으로만 쓰인다.
        public static bool IsStartMode;        // 부팅 시퀀스 진행 중
        public static bool IsThink;            // 추론 모드 토글
        public static bool IsRealTalk;         // 리얼톡 모드 토글
        public static bool CanPressedPicture;  // 캡처 가능 상태
        public static bool IsExistedVad;       // VAD 모델 파일 존재
        public static bool MicFault;           // 마이크가 끊겼거나 열리지 않아 멈춘 상태(D30) — 상태등을 빨갛게, 다시 켜는 데 성공하면 해제
        public static bool AppDirReadOnly;     // 인트로가 확인한 앱 폴더 쓰기 불가(Program Files 등, A8 #17) — 메인 씬이 기동 뒤 한 번 알린다
        public static string VadModelPath;     // VAD 모델 경로
        public static string ServerVersion = "";   // /health.version (없으면 "") — 클라이언트 버전 호환 안내 근거
        public static int ServerTtsEnabled = -1;    // /health.tts_enabled — -1 알 수 없음(구 서버), 0 꺼짐, 1 켜짐 (mascot_status M13)
        // 이 세션에서 자비스 사용을 동의받은 다른 기기 서버 주소(정규화) — 저장하지 않는다(앱을 다시 켜면 다시 묻는다, 부록 S14 ④·검토 3).
        // 설정 자비스 탭(켤 때)과 디스패처의 도구 실행 전 확인이 함께 쓴다. null·빈 값 = 동의 없음.
        public static string JarvisRemoteConsentHost;

        // ── 화자 검증(내 목소리만 듣기, 2026-09-02) — 서버 /asr/status·/asr 응답의 세션 캐시 ──
        public static bool SpeakerEnrolled;        // 등록 있음(현재 모델) → /asr에 임계값을 실어 보낸다
        public static bool SpeakerStale;           // 등록은 있으나 모델이 바뀜 → 재등록 필요
        public static bool SpeakerReady;           // 서버에 화자 모델 설치됨
        public static bool SpeakerError;           // 마지막 /asr가 speaker_error/bad_format — 다음 정상 응답에 해제
        public static float SpeakerRejectUntil;    // 거부 점등 종료 시각(realtimeSinceStartup) — RejectFlash가 판정
        // 최근 판정 유사도. -2 = 판정 없음(SpeakerVerdict.NotJudged와 같은 값 — Settings는 Protocol을 참조하지 않아 리터럴).
        // 코사인 치역 [-1,1] 밖이라 정상 판정과 겹치지 않는다. 표시 조건은 SpeakerVerdict.IsJudged(LastSpeakerSimilarity)로 쓴다.
        public static float LastSpeakerSimilarity = -2f;
        public static bool LastSpeakerAccepted;
        // 판정 갱신 카운터 — 음성 탭 카드가 Update에서 값 변화를 보고 다시 그린다. 이벤트를 두지 않는다:
        // 씬 재로드(ProgramRebooter)를 넘어 static 구독자가 살아남아 파괴된 MonoBehaviour를 붙드는 함정
        // (SettingsService.CancelDraft 전례)이 있고, 폴링은 그 수명 문제를 아예 만들지 않는다.
        public static int SpeakerVerdictVersion;

        /// <summary>재시작·초기화로 씬을 다시 올릴 때 화자 세션 캐시를 비운다 — 이전 세션의 등록/판정이 남으면 안 된다.</summary>
        public static void ResetSpeakerSession()
        {
            SpeakerEnrolled = false;
            SpeakerStale = false;
            SpeakerReady = false;
            SpeakerError = false;
            SpeakerRejectUntil = 0f;
            LastSpeakerSimilarity = -2f;   // 판정 없음 센티널(SpeakerVerdict.NotJudged)
            LastSpeakerAccepted = false;
            SpeakerVerdictVersion++;
        }
    }
}
