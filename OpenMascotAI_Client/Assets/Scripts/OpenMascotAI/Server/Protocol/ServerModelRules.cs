// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/ServerModelRules.cs
// 서버 헬스체크의 model_name으로 기능 가능 여부를 가르는 순수 규칙 — 소형 gemma3(1b·270m)은 이미지(리얼톡·캡처)를 못 보고,
// gemma3 계열은 생각 모드가 없다. ServerClient.Transport(헬스 OK 버튼 활성화·재접속 복원 판정)가 쓴다. EditMode 테스트 대상.
// EN: Pure capability rules keyed on the health-check model name — small gemma3 builds cannot take images and the
//     gemma3 family has no think mode. Used by ServerClient.Transport for button states and reconnect restore.
// ──────────────────────────────────────────────────────────────────────────────
using System.Text.RegularExpressions;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>
    /// 모델 이름 → 가능한 기능. 전에는 헬스 OK 처리 안에 정규식이 흩어져 있었고 이름이 null이면 예외로 헬스체크가 끝없이 재시도했다 —
    /// 이제 null·빈 이름은 "제한 없음"으로 본다. 판정 자체(gemma-?3 · 1b|270m)는 예전 그대로다.
    /// </summary>
    public static class ServerModelRules
    {
        /// <summary>gemma3 계열인가(대소문자 무시, "gemma3"·"gemma-3").</summary>
        public static bool IsGemma3(string modelName)
            => !string.IsNullOrEmpty(modelName) && Regex.IsMatch(modelName, "gemma-?3", RegexOptions.IgnoreCase);

        /// <summary>이미지를 받을 수 있는가 — 소형 gemma3(1b·270m)만 아니다. 아니면 리얼톡·화면 캡처를 막는다.</summary>
        public static bool SupportsImages(string modelName)
            => !(IsGemma3(modelName) && Regex.IsMatch(modelName, "1b|270m", RegexOptions.IgnoreCase));

        /// <summary>생각 모드가 있는가 — gemma3 계열은 없다(생각 버튼을 끈다).</summary>
        public static bool SupportsThink(string modelName) => !IsGemma3(modelName);
    }
}
