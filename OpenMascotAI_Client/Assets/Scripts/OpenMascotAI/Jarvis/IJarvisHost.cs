// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/IJarvisHost.cs
// 순수 어셈블리(OpenMascotAI.Jarvis)가 Unity 세계에 기대는 기능의 인터페이스 + 확인 요청 DTO(ConfirmRequest).
// 구현은 JarvisHost(MonoBehaviour, JarvisHost/ 폴더의 partial 4개). 디스패처·도구(Tools/)가 host 인자로 받아 쓰고,
// EditMode 테스트는 페이크로 대체한다.
// EN: Host interface that the pure Jarvis assembly uses to reach Unity (confirm UI, main-thread hop, clipboard,
//     capture, toasts, mascot self-control). Implemented by JarvisHost; faked in EditMode tests.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Threading;
using System.Threading.Tasks;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis
{
    /// <summary>확인 UI 요청 — 패널 문구·스크립트 전문(shell)·대기 시간.</summary>
    public sealed class ConfirmRequest
    {
        /// <summary>도구 이름·패널 제목·첫 줄 질문·본문 상세(셸 스크립트 전문 등, 없으면 null)·자동 닫힘까지의 초.</summary>
        public string ToolName; public string Title; public string Message; public string Detail; public int WaitSec;
        /// <summary>이 확인의 위험 그룹(JarvisRiskGroups, null=안전) — 호스트가 고위험 그룹의 음성 답 제한(부록 S6)에 쓴다.</summary>
        public string Group;
        /// <summary>
        /// 호스트가 채운다 — 사용자가 "아니오"를 누른 게 아니라 대기 시간이 끝나 저절로 닫혔을 때 true.
        /// ConfirmAsync는 둘 다 false를 돌려주므로(계약 유지), 디스패처가 이 플래그로 오류 코드를
        /// denied_by_user / confirm_timeout으로 갈라 서버에 알린다.
        /// </summary>
        public bool TimedOut;
        /// <summary>디스패처가 채운다 — 이 확인을 "다시 묻지 않기"로 기억할 수 있는가(설정 ON + app_exit·unknown 아님). 패널이 세 번째 버튼을 보인다.</summary>
        public bool CanRemember;
        /// <summary>호스트가 채운다 — 사용자가 "네, 다시 묻지 않기"를 눌렀다(답은 true). 텍스트·음성 "응"은 세우지 않는다.</summary>
        public bool Remember;
    }

    /// <summary>
    /// 순수 어셈블리(OpenMascotAI.Jarvis)가 Unity/씬 세계에 기대는 기능을 추상화한다.
    /// 구현은 Assembly-CSharp의 JarvisHost(MonoBehaviour). 테스트는 페이크로 대체한다. (스펙 §7.1, 충돌 #5)
    /// </summary>
    public interface IJarvisHost
    {
        /// <summary>현재 자비스 설정(SettingsService.Current.jarvis). 설정이 아직 없으면 null — 디스패처는 null을 "꺼짐"으로 본다.</summary>
        JarvisSettings Settings { get; }
        /// <summary>데이터 폴더(타이머·메모·할일 영속) — settings.json 옆 Jarvis/.</summary>
        string DataDir { get; }
        /// <summary>
        /// 메인스레드 실행(도구가 NeedsMainThread=false인데 일부만 메인이 필요할 때).
        /// 디스패처가 실행 로그 꼬리(JarvisExecutionLog.Add·Log)를 남길 때도 이걸로 메인스레드로 되돌아온다.
        /// </summary>
        Task<T> RunOnMainAsync<T>(Func<T> fn);
        /// <summary>
        /// 네/아니오 확인. 사용자 거부와 대기 시간 초과는 false(초과는 ConfirmRequest.TimedOut으로 구분),
        /// ct 취소(새 채팅 인터럽트)는 false가 아니라 OperationCanceledException으로 끝난다.
        /// </summary>
        Task<bool> ConfirmAsync(ConfirmRequest req, CancellationToken ct);
        /// <summary>메인스레드에서 호출됨 — 구현체가 스레드 안전을 따로 챙기지 않아도 된다.</summary>
        void Log(string line);

        // ── 플랜 ③ 도구들이 쓰는 호스트 기능 ───────────────────────────────
        /// <summary>화면(모니터/창)을 JPEG로 캡처해 서버 /upload/image에 올리고 image_id를 돌려준다. 실패 시 null.</summary>
        Task<string> CaptureScreenToImageIdAsync(int monitor, string windowTitle, CancellationToken ct);
        /// <summary>메인스레드에서 화면(모니터/창)을 캡처해 JPEG 바이트로 돌려준다(파일 저장용). 실패 시 null.</summary>
        Task<byte[]> CaptureScreenJpegAsync(int monitor, string windowTitle, CancellationToken ct);
        /// <summary>
        /// 그림 파일 바이트를 그대로 서버 /upload/image(채팅 첨부와 같은 경로·상한)에 올리고 image_id를 돌려준다 — 자비스 view_file(보고서 F21)이 쓴다.
        /// fileName의 확장자가 서버의 저장 형식이 된다(.jpg·.png·.webp). 실패·서버 없음·종료 중·ct 취소는 null. 어느 스레드에서 불러도 된다.
        /// </summary>
        Task<string> UploadImageAsync(byte[] data, string fileName, string contentType, CancellationToken ct);
        /// <summary>Windows 토스트/풍선 알림.</summary>
        void ShowToast(string title, string text);
        /// <summary>타이머·알람 만료를 캐릭터가 말하게 한다(서버 notification 경로, 바쁘면 재시도 큐).
        /// 라벨이 아니라 **완성된 통보 문구**를 받는다 — 서버 알림 프롬프트에 이 문자열만 전달되므로
        /// 종류·길이가 빠지면 모델이 지어낸다(TimerStore.DueAnnouncement).</summary>
        void AnnounceTimer(string text);
        /// <summary>클립보드 텍스트 읽기 — 메인스레드에서만 부른다(클립보드 도구는 NeedsMainThread=true). 비었으면 빈 문자열.</summary>
        string ClipboardGet();
        /// <summary>클립보드 텍스트 쓰기 — 메인스레드 전용.</summary>
        void ClipboardSet(string text);
        /// <summary>마스코트 자체 제어(self 카테고리). 처리했으면 결과 문자열, 미지원이면 null.</summary>
        string MascotCommand(string action, string value);
        /// <summary>마스코트 현재 상태 한 줄(관찰·생각 모드, 캐릭터, 서버 연결, 도구 수) — mascot status 도구 결과로 모델에 간다.</summary>
        string MascotStatus();
    }
}
