using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Jarvis;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>세션 최근 실행 기록 — 루틴 스펙 §3.2.</summary>
    public class JarvisRecentCallsTests
    {
        static Dictionary<string, object> A(string v) => new Dictionary<string, object> { ["x"] = v };

        [Test]
        public void Last_ReturnsExecutionOrder_OldestFirst()
        {
            var r = new JarvisRecentCalls(20);
            r.Record("a", A("1")); r.Record("b", A("2")); r.Record("c", A("3"));
            var last2 = r.Last(2);
            CollectionAssert.AreEqual(new[] { "b", "c" }, last2.Select(e => e.Tool));
            Assert.AreEqual("2", last2[0].Args["x"]);
            Assert.AreEqual(3, r.Last(10).Count, "있는 만큼만");
            Assert.AreEqual(0, r.Last(0).Count);
        }

        [Test]
        public void Cap_DropsOldest_ArgsCopied_EmptyToolIgnored()
        {
            var r = new JarvisRecentCalls(2);
            var args = A("1");
            r.Record("a", args); r.Record("b", A("2")); r.Record("c", A("3"));
            args["x"] = "changed";
            CollectionAssert.AreEqual(new[] { "b", "c" }, r.Last(5).Select(e => e.Tool));
            r.Record("", A("z")); r.Record(null, null);
            Assert.AreEqual(2, r.Count);
            r.Record("d", null);
            Assert.AreEqual(0, r.Last(1)[0].Args.Count, "null 인자는 빈 딕셔너리");
            r.Clear(); Assert.AreEqual(0, r.Count);
        }
    }
}
