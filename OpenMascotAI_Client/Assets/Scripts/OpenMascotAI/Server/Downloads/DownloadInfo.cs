// ──────────────────────────────────────────────────────────────────────────────
// Server/Downloads/DownloadInfo.cs
// 클라가 직접 내려받는 모델 파일(현재 silero VAD 하나)의 URL·기대 SHA1 상수. IntroFlowController(자동)와
// AudioModelDownloader(수동 버튼)가 FileDownloadService.Download 인자로 넘긴다. 파일을 바꾸면 URL(커밋)과 SHA1을 함께 갱신할 것.
// URL은 브랜치(main)가 아니라 커밋 고정 주소다 — 원본 저장소가 파일을 바꿔도 고정한 해시와 어긋나지 않는다(D36).
// EN: URL and expected SHA1 for the client-downloaded model files (only silero VAD today); consumed by the intro
//     auto-download and the manual downloader. Update both constants together when the file changes.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Server.Downloads
{
    #region Download Configuration (다운로드 URL 및 설정)
    // 설정 재구축 17(Stage 5): 구 Status/SettingData.cs에서 분리됐다 — 같은 파일에 있던
    // SettingData 정적 클래스가 SettingsService/RuntimeState로 전면 이관되며 삭제되어,
    // 살아남은 다운로드 상수만 이 파일로 옮겼다(네임스페이스 동일 — 소비자 무변경).

    // 구 클라 전사 모델·화자인식(voxceleb) 관련 URL·SHA1은 서버 ASR 전환으로 삭제됨 — VAD(silero)만 유지
    /// <summary>다운로드 원본 URL 모음.</summary>
    public static class DownloadUrl
    {
        /// <summary>
        /// silero VAD ONNX(Hugging Face resolve 링크 — 리다이렉트는 FileDownloadService가 해석). 커밋 193243f7(2024-08-31, 그 저장소의 main 최신)에 고정 —
        /// resolve/main이면 원본이 파일을 바꾸는 순간 아래 SHA1과 어긋나 새 사용자의 음성 기능이 실패한다(D36).
        /// 고정 커밋의 파일 SHA1이 VadExpectedSHA1과 같음을 내려받아 확인했다(2026-10-01, 2,327,524바이트).
        /// </summary>
        public static readonly string VadUrl = "https://huggingface.co/deepghs/silero-vad-onnx/resolve/193243f7d961b15e6de789d3f90cb0ee867e7b62/silero_vad.onnx";

        // RAG 관련 URL 삭제됨
    }

    /// <summary>다운로드 파일의 기대 SHA1(소문자 hex) — 불일치면 파일을 지우고 실패 처리.</summary>
    public static class DownloadSha1
    {
        /// <summary>silero_vad.onnx의 SHA1.</summary>
        public static readonly string VadExpectedSHA1 = "e1e78d47ed5f5577c6d6b64b392a53936c2ca93e";

        // RAG 관련 SHA1 삭제됨
    }
    #endregion
}
