// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/SingleInstanceModel.cs
// 다중 인스턴스 방지(D23)의 순수 규칙 — 이름 있는 뮤텍스 이름, 트레이 재시작·업데이트 적용이 새 프로세스에 넘기는 옛 pid 인자
// (--wait-pid <pid>) 만들기·읽기, 가드를 건너뛰는 적용 모드 판정. Win32 호출은 Windows/Process/SingleInstanceGuard가 한다.
// EN: Pure rules for the single-instance guard — the named mutex, the "--wait-pid <pid>" hand-off argument passed by the
//     tray restart and the update applier, and skipping the guard in apply mode. Win32 lives in SingleInstanceGuard.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Globalization;

namespace OpenMascotAI.Intro
{
    /// <summary>뮤텍스를 확인한 뒤 할 일(<see cref="SingleInstanceModel.Decide"/>).</summary>
    public enum InstanceDecision
    {
        /// <summary>처음 뜬 인스턴스 — 뮤텍스를 쥐고 평소대로 뜬다.</summary>
        Run,
        /// <summary>이미 다른 인스턴스가 떠 있다 — 그 창을 앞으로 가져오고 이 프로세스를 끝낸다.</summary>
        FocusExistingAndExit,
        /// <summary>재시작·업데이트로 뜬 새 프로세스인데 옛 프로세스가 아직 종료 중이다 — 뮤텍스 핸들을 쥔 채 넘겨받아 계속 뜬다
        /// (여기서 끝내면 옛 것이 마저 끝난 뒤 아무것도 남지 않는다).</summary>
        TakeOverFromSlowExit,
    }

    /// <summary>
    /// 단일 인스턴스 규칙(스펙 2026-09-29 D23). 두 인스턴스가 같은 client_id로 서로의 서버 연결을 끊고 설정·자비스 파일 쓰기가 경쟁했다.
    /// 씬 로드 전에 이름 있는 뮤텍스를 잡고, 이미 있으면 기존 창을 앞으로 가져온 뒤 끝낸다. 트레이 "재시작"·업데이트 적용이 띄운
    /// 새 프로세스는 옛 프로세스가 아직 뮤텍스를 쥔 채 살아 있으므로 --wait-pid로 옛 pid를 받아 그 종료를 기다린 뒤 잡는다.
    /// </summary>
    public static class SingleInstanceModel
    {
        /// <summary>뮤텍스 이름 — Local\ 이라 로그인 세션마다 하나(다른 사용자 세션은 따로 뜬다).</summary>
        public const string MutexName = @"Local\OpenMascotAI.Client";

        /// <summary>옛 pid를 넘기는 인자 이름 — "--wait-pid &lt;pid&gt;".</summary>
        public const string WaitPidFlag = "--wait-pid";

        /// <summary>옛 프로세스 종료를 기다리는 최대 시간.</summary>
        public static readonly TimeSpan HandoffWait = TimeSpan.FromSeconds(10);

        /// <summary>재시작·업데이트 뒤 새 프로세스에 넘길 인자.</summary>
        public static string BuildRelaunchArguments(int oldPid)
            => WaitPidFlag + " " + oldPid.ToString(CultureInfo.InvariantCulture);

        /// <summary>GetCommandLineArgs()에서 옛 pid를 읽는다. 플래그가 없거나 값이 양의 정수가 아니면 false(pid = 0).</summary>
        public static bool TryParseWaitPid(string[] args, out int pid)
        {
            pid = 0;
            if (args == null) return false;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] != WaitPidFlag) continue;
                if (int.TryParse(args[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out int v) && v > 0) { pid = v; return true; }
                return false;
            }
            return false;
        }

        /// <summary>가드를 걸어야 하는가 — 업데이트 적용 모드(--apply-update, 창 없는 도우미)는 옛 앱이 뮤텍스를 쥔 채 뜨므로 제외한다.</summary>
        public static bool ShouldGuard(string[] args) => !UpdateFlowModel.HasApplyFlag(args);

        /// <summary>
        /// 뮤텍스 확인 뒤 할 일. mutexExisted = CreateMutex가 ERROR_ALREADY_EXISTS, waitedForOldPid = --wait-pid로 옛 프로세스를 기다렸다,
        /// oldPidExited = 그 기다림 안에 옛 프로세스가 끝났다. 옛 프로세스가 HandoffWait을 넘겨서도 종료 중이면(뮤텍스는 그것이 쥐고 있다)
        /// 스스로 끝내지 않고 넘겨받는다(검토 사소 1). 옛 것은 끝났는데 뮤텍스가 있으면 그 사이 다른 인스턴스가 뜬 것 — 평소 규칙대로.
        /// </summary>
        public static InstanceDecision Decide(bool mutexExisted, bool waitedForOldPid, bool oldPidExited)
        {
            if (!mutexExisted) return InstanceDecision.Run;
            if (waitedForOldPid && !oldPidExited) return InstanceDecision.TakeOverFromSlowExit;
            return InstanceDecision.FocusExistingAndExit;
        }
    }
}
