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
        public LambdaTool(string name, string category, System.Func<ToolArgs, IJarvisHost, CancellationToken, Task<ToolOutcome>> run,
                          System.Func<ToolArgs, string> risk = null, bool mainThread = false) : base(name, category)
        { _run = run; _risk = risk; _main = mainThread; }
        public override string RiskGroup(ToolArgs args) { try { return _risk?.Invoke(args); } catch { return "unknown"; } }
        public override bool NeedsMainThread => _main;
        public override Task<ToolOutcome> RunAsync(ToolArgs args, IJarvisHost host, CancellationToken ct) => _run(args, host, ct);
    }
}
