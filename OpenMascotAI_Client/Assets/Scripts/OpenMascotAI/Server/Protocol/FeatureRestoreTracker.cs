// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/FeatureRestoreTracker.cs
// 재접속·시작 복원(D27/F6)의 순수 판정 — 재접속 실패로 끄기 직전 켜져 있던 마이크·리얼톡·생각 모드를 기억했다가(또는 "시작할 때
// 마지막 상태로 켜기"의 저장값으로 채워 두었다가) 헬스 OK 뒤 무엇을 다시 켤지 정한다. 마이크는 서버 ASR 준비를 몇 번 기다린다.
// ServerClient.Transport가 메인 스레드에서 쓴다(스레드 안전 아님). Server.Protocol asmdef — EditMode 테스트 대상.
// EN: Pure restore bookkeeping for reconnects and "restore last state on startup": remembers which of mic / RealTalk /
//     think mode were on when the reconnect failure path turned them off, then decides what to switch back on after the
//     next health OK (skipping RealTalk on small models or while locked, and anything the user touched meanwhile).
// ──────────────────────────────────────────────────────────────────────────────
namespace OpenMascotAI.Server.Protocol
{
    /// <summary>재접속 뒤 되살리는 기능.</summary>
    public enum RestorableFeature
    {
        /// <summary>마이크(음성 인식 스트림).</summary>
        Mic,
        /// <summary>리얼톡(화면 관찰).</summary>
        RealTalk,
        /// <summary>생각 모드.</summary>
        Think,
    }

    /// <summary>기능의 지금 상태 — 재접속 실패로 끄기 직전 기억할 때와 헬스 OK 판정이 같은 규칙으로 읽는다.</summary>
    public struct FeatureState
    {
        /// <summary>마이크 스트림이 돌고 있다.</summary>
        public bool MicRunning;
        /// <summary>창(설정·로그·잠금) 때문에 멈춰 뒀고 마지막 창이 닫히면 다시 켜질 상태다.</summary>
        public bool MicHeldForWindow;
        /// <summary>리얼톡·생각 모드가 켜져 있다.</summary>
        public bool RealTalkOn, ThinkOn;

        /// <summary>마이크를 "켜져 있는 것"으로 본다 — 창 때문에 멈춰 둔 것도 사용자가 켜 둔 상태다(끊긴 동안 창을 닫으면 게이트의 재개가
        /// 서버 없이 실패해 기억이 지워지므로, 이것까지 기억해야 재접속 뒤 되살아난다).</summary>
        public bool MicOn => MicRunning || MicHeldForWindow;
    }

    /// <summary>헬스 OK 순간의 판단 재료.</summary>
    public struct FeatureRestoreContext
    {
        /// <summary>서버 모델이 이미지를 받는가 — 소형 모델이면 false(리얼톡을 되살리지 않는다).</summary>
        public bool ImagesSupported;
        /// <summary>서버 모델에 생각 모드가 있는가 — gemma3 계열이면 false.</summary>
        public bool ThinkSupported;
        /// <summary>잠금 화면 중인가 — 잠금 중에는 리얼톡을 켜지 않는다.</summary>
        public bool Locked;
        /// <summary>지금 이미 켜져 있는가(토글 API라 켜진 것을 또 누르면 꺼진다).</summary>
        public bool MicOn, RealTalkOn, ThinkOn;
    }

    /// <summary>다시 켤 기능 목록.</summary>
    public struct FeatureRestorePlan
    {
        /// <summary>켤 기능.</summary>
        public bool Mic, RealTalk, Think;
        /// <summary>하나라도 켜는가.</summary>
        public bool Any => Mic || RealTalk || Think;
    }

    /// <summary>마이크 복원 한 걸음 — 서버 ASR 준비를 기다리는 동안의 결정.</summary>
    public enum MicRestoreStep
    {
        /// <summary>준비됐다 — 지금 켠다.</summary>
        StartNow,
        /// <summary>아직 준비 전 — 조금 뒤 다시 본다.</summary>
        RetryLater,
        /// <summary>끝내 준비되지 않았다 — 한 번 켜 보게 해 평소 안내("인식 준비 안 됨")가 뜨게 한다.</summary>
        GiveUpWithNotice,
        /// <summary>더는 원하지 않는다(사용자가 만졌다·이미 켜졌다·다시 끊겼다) — 조용히 그만둔다.</summary>
        Abandon,
    }

    /// <summary>
    /// 재접속 실패 경로(ServerClient.ConnectLoop)는 마이크·리얼톡·생각 모드를 끄고, 전에는 헬스 OK가 버튼만 되살려 켜 둔 기능이 꺼진 채 남았다.
    /// 서버 "설정 적용"은 서버 전체를 다시 띄우므로 적용할 때마다 다시 켜야 했다. 이 추적기는 끄기 직전 상태를 기억하고
    /// 헬스 OK 때 <see cref="Consume"/>로 한 번에 계획을 돌려준다(쓰고 나면 비운다 — 막혀서 못 켠 것도 버린다).
    /// </summary>
    public sealed class FeatureRestoreTracker
    {
        /// <summary>마이크 복원이 서버 ASR 준비를 다시 확인하는 간격(초).</summary>
        public const float MicRetryIntervalSec = 5f;
        /// <summary>준비 전일 때 다시 확인하는 횟수 — 간격과 곱해 약 1분.</summary>
        public const int MicRetryAttempts = 12;

        /// <summary>되살릴 마이크가 남아 있는가.</summary>
        public bool PendingMic { get; private set; }
        /// <summary>되살릴 리얼톡이 남아 있는가.</summary>
        public bool PendingRealTalk { get; private set; }
        /// <summary>되살릴 생각 모드가 남아 있는가.</summary>
        public bool PendingThink { get; private set; }
        /// <summary>되살릴 것이 하나라도 있는가.</summary>
        public bool HasPending => PendingMic || PendingRealTalk || PendingThink;

        /// <summary>
        /// 재접속 실패로 기능을 끄기 직전 — 켜져 있던 것을 기억한다. 여러 번 실패해도 앞서 기억한 것은 지우지 않는다(두 번째부터는 이미 꺼진 상태를 본다).
        /// </summary>
        public void RememberBeforeOff(bool micOn, bool realTalkOn, bool thinkOn)
        {
            PendingMic |= micOn;
            PendingRealTalk |= realTalkOn;
            PendingThink |= thinkOn;
        }

        /// <summary>지금 상태로 기억한다 — 마이크는 창 때문에 멈춰 둔 것도 켜진 것으로 센다(<see cref="FeatureState.MicOn"/>).</summary>
        public void RememberBeforeOff(FeatureState now) => RememberBeforeOff(now.MicOn, now.RealTalkOn, now.ThinkOn);

        /// <summary>시작 복원 — "시작할 때 마지막 상태로 켜기"가 켜져 있으면 저장된 마지막 상태로 채운다(생각 모드는 대상이 아니다).</summary>
        public void Seed(bool micOn, bool realTalkOn) => RememberBeforeOff(micOn, realTalkOn, false);

        /// <summary>사용자가 그 기능을 직접 켜거나 껐다 — 끊긴 동안 만진 것은 되살리지 않는다.</summary>
        public void UserToggled(RestorableFeature feature)
        {
            switch (feature)
            {
                case RestorableFeature.Mic: PendingMic = false; break;
                case RestorableFeature.RealTalk: PendingRealTalk = false; break;
                case RestorableFeature.Think: PendingThink = false; break;
            }
        }

        /// <summary>
        /// 헬스 OK — 다시 켤 목록을 정하고 기억을 비운다. 이미 켜진 것은 건드리지 않고, 리얼톡은 소형 모델·잠금 중이면,
        /// 생각 모드는 모델에 없으면 켜지 않는다. 마이크는 잠금 중이어도 계획에 남긴다(호출부가 창 게이트에 맡겨 잠금 해제 때 켠다).
        /// </summary>
        public FeatureRestorePlan Consume(FeatureRestoreContext ctx)
        {
            var plan = new FeatureRestorePlan
            {
                Mic = PendingMic && !ctx.MicOn,
                RealTalk = PendingRealTalk && !ctx.RealTalkOn && ctx.ImagesSupported && !ctx.Locked,
                Think = PendingThink && !ctx.ThinkOn && ctx.ThinkSupported,
            };
            PendingMic = PendingRealTalk = PendingThink = false;
            return plan;
        }

        /// <summary>
        /// 마이크 복원 다음 걸음. attemptsDone = 지금까지 "아직 준비 전"을 본 횟수, stillWanted = 여전히 연결돼 있고 마이크가 꺼져 있으며
        /// 사용자가 그 사이 마이크를 만지지 않았는가.
        /// </summary>
        public static MicRestoreStep NextMicStep(int attemptsDone, bool asrReady, bool stillWanted)
        {
            if (!stillWanted) return MicRestoreStep.Abandon;
            if (asrReady) return MicRestoreStep.StartNow;
            return attemptsDone >= MicRetryAttempts ? MicRestoreStep.GiveUpWithNotice : MicRestoreStep.RetryLater;
        }
    }
}
