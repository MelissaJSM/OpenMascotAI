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

        protected static Task<ToolOutcome> Ok(string output) => Task.FromResult(ToolOutcome.Success(output));
        protected static Task<ToolOutcome> Fail(string error, string output = null) => Task.FromResult(ToolOutcome.Failure(error, output));
        protected static Task<ToolOutcome> NotSupported(string why) => Task.FromResult(ToolOutcome.NotSupported(why));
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
