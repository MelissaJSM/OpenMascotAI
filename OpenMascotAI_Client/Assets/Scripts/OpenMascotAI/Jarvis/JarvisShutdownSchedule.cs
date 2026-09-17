// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/JarvisShutdownSchedule.cs
// `mascot quit/restart`의 지연 종료 예약(순수 로직). JarvisHost.MascotCommand → ScheduleShutdown이 Schedule을,
// JarvisHost.Update → PumpShutdown이 ShouldFire/Take를 부른다. 디스패처 확인 문구와 SelfTools 위험 판정도 Parse를 공유.
// EN: Pure state for deferred app quit/restart requested by the `mascot` tool: schedule now, fire later from
//     JarvisHost.Update once the farewell has started (or after a hard cap). Parse() is shared for risk/wording.
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Jarvis
{
    /// <summary>예약된 앱 종료의 종류.</summary>
    public enum JarvisShutdownKind
    {
        /// <summary>예약 없음.</summary>
        None = 0,
        /// <summary>앱 종료(트레이 종료 경로).</summary>
        Quit,
        /// <summary>새 프로세스 기동 뒤 종료(트레이 재시작 경로).</summary>
        Restart,
    }

    /// <summary>
    /// `mascot quit`/`mascot restart`의 **지연 종료 예약**(순수 로직 — 호스트가 Update에서 돌린다).
    ///
    /// 왜 지연시키는가: 앱이 죽으면 도구 결과를 보고할 수단이 사라진다. 그래서 도구는 예약만 하고
    /// 곧바로 결과 문장을 돌려주고(모델이 그 문장으로 작별 인사를 만든다), 실제 종료는 인사가
    /// 나가기 시작한 뒤에 일어난다 — 안 그러면 사용자는 아무 말도 못 듣고 창이 사라진다.
    ///
    /// 발화 조건: (서버가 응답 중이 아님 + 확인 패널 없음 + 도구 실행 중 아님) 이 모두 참이고
    /// 예약 후 최소 <see cref="MinDelaySec"/>초가 지났을 때. 다만 <see cref="HardCapSec"/>초가
    /// 지나면 조건과 무관하게 실행한다(대화가 끝없이 이어져 예약이 영원히 매달리는 것을 막는다).
    /// </summary>
    public sealed class JarvisShutdownSchedule
    {
        /// <summary>예약 후 최소 대기(초) — 작별 인사가 시작될 여유.</summary>
        public const float MinDelaySec = 1.5f;
        /// <summary>이 시간이 지나면 조건과 무관하게 실행(초).</summary>
        public const float HardCapSec = 30f;

        /// <summary>도구 결과 문장 — 모델이 이 말을 받아 작별 인사를 만든다.</summary>
        public const string QuitReply = "곧 종료할게요";   // loc-ignore
        /// <summary>재시작 예약 시 도구 결과 문장.</summary>
        public const string RestartReply = "곧 다시 시작할게요";   // loc-ignore
        /// <summary>이미 예약된 상태에서 다시 부를 때의 결과 문장(재예약하지 않는다).</summary>
        public const string AlreadyReply = "이미 종료 준비 중이에요";   // loc-ignore

        /// <summary>현재 예약된 종류(None이면 없음).</summary>
        public JarvisShutdownKind Pending { get; private set; }
        /// <summary>예약이 걸려 있는가.</summary>
        public bool IsPending => Pending != JarvisShutdownKind.None;
        /// <summary>예약 시각(호출자가 넘긴 now — 호스트는 Time.unscaledTime).</summary>
        float _at;

        /// <summary>action 문자열 → 종류(모르는 값은 None). 도구의 위험 그룹 판정과 호스트가 같은 표를 본다.</summary>
        public static JarvisShutdownKind Parse(string action)
        {
            var a = (action ?? "").Trim().ToLowerInvariant();
            if (a == "quit") return JarvisShutdownKind.Quit;
            if (a == "restart") return JarvisShutdownKind.Restart;
            return JarvisShutdownKind.None;
        }

        /// <summary>예약. 이미 예약돼 있으면 false — 호출부는 <see cref="AlreadyReply"/>를 돌려주고 다시 예약하지 않는다.</summary>
        public bool Schedule(JarvisShutdownKind kind, float now)
        {
            if (kind == JarvisShutdownKind.None || IsPending) return false;
            Pending = kind;
            _at = now;
            return true;
        }

        /// <summary>예약 취소 — 호스트 파괴(OnDestroy) 때 뒤늦게 터지지 않게 한다.</summary>
        public void Cancel() { Pending = JarvisShutdownKind.None; }

        /// <summary>지금 실행해야 하는가.</summary>
        /// <param name="serverBusy">서버 응답/발화 진행 중(ServerClient.IsBusyForNotification)</param>
        /// <param name="pendingConfirm">확인 패널이 열려 있음</param>
        /// <param name="toolBusy">도구 실행 중</param>
        public bool ShouldFire(float now, bool serverBusy, bool pendingConfirm, bool toolBusy)
        {
            if (!IsPending) return false;
            float elapsed = now - _at;
            if (elapsed >= HardCapSec) return true;           // 대화가 안 끝나도 언젠가는 실행한다
            if (elapsed < MinDelaySec) return false;          // 인사가 시작될 틈
            return !serverBusy && !pendingConfirm && !toolBusy;
        }

        /// <summary>예약을 비우고 종류를 돌려준다(실행 직전 1회).</summary>
        public JarvisShutdownKind Take()
        {
            var k = Pending;
            Pending = JarvisShutdownKind.None;
            return k;
        }

        /// <summary>종류별 도구 결과 문장(None은 null).</summary>
        public static string ReplyFor(JarvisShutdownKind kind)
            => kind == JarvisShutdownKind.Restart ? RestartReply : kind == JarvisShutdownKind.Quit ? QuitReply : null;
    }
}
