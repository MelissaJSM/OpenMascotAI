// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/ToolBase.cs
// 자비스 도구의 공통 뼈대 — IJarvisTool 기본 구현(ToolBase)·저장소 도구 공용 껍데기(StoreTool)·람다 도구(LambdaTool).
// 같은 폴더의 *Tools.Create()가 LambdaTool로 도구를 선언하고, JarvisToolSet이 모아 JarvisToolRegistry에 넣는다.
// 확인창·메인스레드·타임아웃 판단은 여기 가상 멤버를 JarvisDispatcher가 읽어 결정한다(도구 자신은 실행만 한다).
// EN: Base plumbing for Jarvis tools — ToolBase (IJarvisTool defaults), StoreTool (shared not_ready/bad_arg
//     wrapper for store-backed tools) and LambdaTool (declare a tool inline). Every *Tools.Create() builds on
//     these; JarvisDispatcher reads RiskGroup/NeedsMainThread/TimeoutSteps to decide confirm, thread and budget.
// ──────────────────────────────────────────────────────────────────────────────
using System.Threading;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>IJarvisTool 공통 기본값 — 이름/카테고리는 생성자, 위험 그룹 없음, 스레드풀 실행.</summary>
    public abstract class ToolBase : IJarvisTool
    {
        /// <summary>name = 모델이 부르는 도구 이름(서버 카탈로그와 일치), category = JarvisCategories 값(설정에서 켜고 끄는 단위).</summary>
        protected ToolBase(string name, string category) { Name = name; Category = category; }
        /// <summary>모델이 tool_call로 부르는 이름.</summary>
        public string Name { get; }
        /// <summary>카테고리(JarvisCategories) — 디스패처가 설정의 허용 여부를 이걸로 검사한다.</summary>
        public string Category { get; }
        /// <summary>인자별 위험 그룹(JarvisRiskGroups) — null이면 확인 없이 실행, 값이 있으면 디스패처가 확인 패널을 띄운다.</summary>
        public virtual string RiskGroup(ToolArgs args) => null;
        /// <summary>true면 디스패처가 Unity 메인스레드에서 RunAsync를 부른다(UI·Texture·MonoBehaviour를 만지는 도구). 기본은 스레드풀.</summary>
        public virtual bool NeedsMainThread => false;
        /// <summary>디스패처 타임아웃 배수 — 여러 단계를 순서대로 도는 도구(routine run)는 단계 수를 돌려준다.</summary>
        public virtual int TimeoutSteps(ToolArgs args) => 1;
        /// <summary>확인 패널 아래쪽 상세(여러 줄) — null이면 첫 줄만. shell 도구의 스크립트는 디스패처가 따로 넣는다.</summary>
        public virtual string ConfirmDetail(ToolArgs args) => null;
        /// <summary>도구가 실행 도중 스스로 확인 패널을 띄우는가(routine run) — 디스패처가 확인 대기 시간을 타임아웃 예산에 더한다.</summary>
        public virtual bool ConfirmsInside(ToolArgs args) => false;
        /// <summary>실제 실행. host는 Unity 쪽 기능(확인창·캡처·토스트) 창구, ct는 새 채팅·타임아웃 취소 — 취소 시 OperationCanceledException을 던져도 된다.</summary>
        public abstract Task<ToolOutcome> RunAsync(ToolArgs args, IJarvisHost host, CancellationToken ct);
    }

    /// <summary>
    /// 저장소(타이머·메모)를 쓰는 도구들의 공용 껍데기 — 저장소가 아직 없으면 not_ready,
    /// 인자가 나쁘면 bad_arg, 나머지는 도구별 오류 코드. 같은 try/catch를 파일마다 베끼지 않는다.
    /// </summary>
    public static class StoreTool
    {
        /// <summary>ArgumentException은 bad_arg로 바꿔 돌려준다 — 타이머·노트 도구가 같은 규칙을 쓴다(잘못된 인자 = 사용자 실수).</summary>
        public static Task<ToolOutcome> With<T>(System.Func<T> getter, System.Func<T, ToolOutcome> body, string notReady, string failCode)
            where T : class
        {
            T s;
            try { s = getter?.Invoke(); } catch (System.Exception) { s = null; }
            if (s == null) return Task.FromResult(ToolOutcome.Failure("not_ready", notReady));
            try { return Task.FromResult(body(s)); }
            catch (System.ArgumentException e) { return Task.FromResult(ToolOutcome.Failure("bad_arg", e.Message)); }
            catch (System.Exception e) { return Task.FromResult(ToolOutcome.Failure(failCode, e.Message)); }
        }
    }

    /// <summary>람다로 만드는 간단 도구 — 한 파일에 여러 도구를 선언할 때.</summary>
    public sealed class LambdaTool : ToolBase
    {
        readonly System.Func<ToolArgs, IJarvisHost, CancellationToken, Task<ToolOutcome>> _run;
        readonly System.Func<ToolArgs, string> _risk; readonly bool _main;
        readonly System.Func<ToolArgs, int> _timeoutSteps; readonly System.Func<ToolArgs, string> _detail;
        readonly System.Func<ToolArgs, bool> _confirmsInside;
        /// <summary>
        /// run = 실행 본체(필수). 나머지는 ToolBase 가상 멤버에 대응하는 선택 훅 —
        /// risk(위험 그룹 판정)·mainThread(메인스레드 실행)·timeoutSteps(타임아웃 배수)·confirmDetail(확인 패널 상세)·confirmsInside(내부 확인 여부).
        /// </summary>
        public LambdaTool(string name, string category, System.Func<ToolArgs, IJarvisHost, CancellationToken, Task<ToolOutcome>> run,
                          System.Func<ToolArgs, string> risk = null, bool mainThread = false,
                          System.Func<ToolArgs, int> timeoutSteps = null, System.Func<ToolArgs, string> confirmDetail = null,
                          System.Func<ToolArgs, bool> confirmsInside = null) : base(name, category)
        { _run = run; _risk = risk; _main = mainThread; _timeoutSteps = timeoutSteps; _detail = confirmDetail; _confirmsInside = confirmsInside; }
        /// <summary>confirmsInside 훅 위임 — 훅이 없거나 예외면 false(확인 대기 예산을 더하지 않는다).</summary>
        public override bool ConfirmsInside(ToolArgs args) { try { return _confirmsInside?.Invoke(args) ?? false; } catch { return false; } }
        /// <summary>risk 훅 위임 — 판정 중 예외가 나면 "unknown"으로 답해 안전 쪽(확인 필요)으로 기운다.</summary>
        public override string RiskGroup(ToolArgs args) { try { return _risk?.Invoke(args); } catch { return "unknown"; } }
        /// <summary>생성자 mainThread 값 그대로.</summary>
        public override bool NeedsMainThread => _main;
        /// <summary>timeoutSteps 훅 위임 — 항상 1 이상, 예외면 1.</summary>
        public override int TimeoutSteps(ToolArgs args) { try { return System.Math.Max(1, _timeoutSteps?.Invoke(args) ?? 1); } catch { return 1; } }
        /// <summary>confirmDetail 훅 위임 — 훅이 없거나 예외면 null(패널은 첫 줄만).</summary>
        public override string ConfirmDetail(ToolArgs args) { try { return _detail?.Invoke(args); } catch { return null; } }
        /// <summary>run 람다를 그대로 호출한다(예외·취소 처리는 디스패처 몫).</summary>
        public override Task<ToolOutcome> RunAsync(ToolArgs args, IJarvisHost host, CancellationToken ct) => _run(args, host, ct);
    }
}
