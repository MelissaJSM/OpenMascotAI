using System.Threading;
using System.Threading.Tasks;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>IJarvisTool 공통 기본값 — 이름/카테고리는 생성자, 위험 그룹 없음, 스레드풀 실행.</summary>
    public abstract class ToolBase : IJarvisTool
    {
        protected ToolBase(string name, string category) { Name = name; Category = category; }
        public string Name { get; }
        public string Category { get; }
        public virtual string RiskGroup(ToolArgs args) => null;
        public virtual bool NeedsMainThread => false;
        /// <summary>디스패처 타임아웃 배수 — 여러 단계를 순서대로 도는 도구(routine run)는 단계 수를 돌려준다.</summary>
        public virtual int TimeoutSteps(ToolArgs args) => 1;
        /// <summary>확인 패널 아래쪽 상세(여러 줄) — null이면 첫 줄만. shell 도구의 스크립트는 디스패처가 따로 넣는다.</summary>
        public virtual string ConfirmDetail(ToolArgs args) => null;
        /// <summary>도구가 실행 도중 스스로 확인 패널을 띄우는가(routine run) — 디스패처가 확인 대기 시간을 타임아웃 예산에 더한다.</summary>
        public virtual bool ConfirmsInside(ToolArgs args) => false;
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
        public LambdaTool(string name, string category, System.Func<ToolArgs, IJarvisHost, CancellationToken, Task<ToolOutcome>> run,
                          System.Func<ToolArgs, string> risk = null, bool mainThread = false,
                          System.Func<ToolArgs, int> timeoutSteps = null, System.Func<ToolArgs, string> confirmDetail = null,
                          System.Func<ToolArgs, bool> confirmsInside = null) : base(name, category)
        { _run = run; _risk = risk; _main = mainThread; _timeoutSteps = timeoutSteps; _detail = confirmDetail; _confirmsInside = confirmsInside; }
        public override bool ConfirmsInside(ToolArgs args) { try { return _confirmsInside?.Invoke(args) ?? false; } catch { return false; } }
        public override string RiskGroup(ToolArgs args) { try { return _risk?.Invoke(args); } catch { return "unknown"; } }
        public override bool NeedsMainThread => _main;
        public override int TimeoutSteps(ToolArgs args) { try { return System.Math.Max(1, _timeoutSteps?.Invoke(args) ?? 1); } catch { return 1; } }
        public override string ConfirmDetail(ToolArgs args) { try { return _detail?.Invoke(args); } catch { return null; } }
        public override Task<ToolOutcome> RunAsync(ToolArgs args, IJarvisHost host, CancellationToken ct) => _run(args, host, ct);
    }
}
