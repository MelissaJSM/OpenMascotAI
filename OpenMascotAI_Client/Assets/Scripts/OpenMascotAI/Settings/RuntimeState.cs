namespace OpenMascotAI.Settings
{
    /// <summary>
    /// 저장되지 않는 세션 상태 — 구 SettingData의 비영속 필드 이관.
    /// 영속 설정은 SettingsService.Current, 여기는 앱 생명주기 동안만 유효한 플래그.
    /// </summary>
    public static class RuntimeState
    {
        // 구 IsIntroServer(인트로 서버 연결 확인)는 설정 재구축 17에서 삭제됐다 —
        // 읽는 곳이 0건인 기록 전용 필드였고, 헬스체크 결과는 인트로 단계 진행 판정으로만 쓰인다.
        public static bool IsStartMode;        // 부팅 시퀀스 진행 중
        public static bool IsThink;            // 추론 모드 토글
        public static bool IsRealTalk;         // 리얼톡 모드 토글
        public static bool CanPressedPicture;  // 캡처 가능 상태
        public static bool IsExistedVad;       // VAD 모델 파일 존재
        public static string VadModelPath;     // VAD 모델 경로
        public static string ServerVersion = "";   // /health.version (없으면 "") — 클라이언트 버전 호환 안내 근거

        // ── 화자 검증(내 목소리만 듣기, 2026-09-02) — 서버 /asr/status·/asr 응답의 세션 캐시 ──
        public static bool SpeakerEnrolled;        // 등록 있음(현재 모델) → /asr에 임계값을 실어 보낸다
        public static bool SpeakerStale;           // 등록은 있으나 모델이 바뀜 → 재등록 필요
        public static bool SpeakerReady;           // 서버에 화자 모델 설치됨
        public static bool SpeakerError;           // 마지막 /asr가 speaker_error/bad_format — 다음 정상 응답에 해제
        public static float SpeakerRejectUntil;    // 거부 점등 종료 시각(realtimeSinceStartup) — RejectFlash가 판정
        public static float LastSpeakerSimilarity = -1f;   // 최근 판정 유사도(-1 = 없음)
        public static bool LastSpeakerAccepted;
        public static event System.Action SpeakerVerdictChanged;
        public static void NotifySpeakerVerdict() => SpeakerVerdictChanged?.Invoke();
    }
}
