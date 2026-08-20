namespace OpenMascotAI.Status
{
    #region Download Configuration (다운로드 URL 및 설정)
    // 설정 재구축 17(Stage 5): 구 Status/SettingData.cs에서 분리됐다 — 같은 파일에 있던
    // SettingData 정적 클래스가 SettingsService/RuntimeState로 전면 이관되며 삭제되어,
    // 살아남은 다운로드 상수·GPU 구조체만 이 파일로 옮겼다(네임스페이스 동일 — 소비자 무변경).

    // 구 클라 전사 모델·화자인식(voxceleb) 관련 URL·SHA1은 서버 ASR 전환으로 삭제됨 — VAD(silero)만 유지
    public static class DownloadUrl
    {
        public static readonly string VadUrl = "https://huggingface.co/deepghs/silero-vad-onnx/resolve/main/silero_vad.onnx";

        // RAG 관련 URL 삭제됨
    }

    public static class DownloadSha1
    {
        public static readonly string VadExpectedSHA1 = "e1e78d47ed5f5577c6d6b64b392a53936c2ca93e";

        // RAG 관련 SHA1 삭제됨
    }
    #endregion

    #region Data Structures (데이터 구조)
    public class GpuData
    {
        public int GPUIndex;
        public string GPUName;
    }
    // 구 VramStatus(로컬 전사 모델 VRAM 표)는 서버 ASR 전환으로 삭제됨
    #endregion
}
