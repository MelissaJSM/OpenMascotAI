using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Jarvis;

namespace OpenMascotAI.Jarvis.Tests
{
    public class ToolArgsTests
    {
        static ToolArgs Args(string json) => new ToolArgs((Dictionary<string, object>)JarvisJson.Parse(json));

        [Test]
        public void Getters_WithDefaultsAndCoercion()
        {
            var a = Args("{\"s\":\"x\",\"i\":30,\"f\":2.7,\"b\":true,\"bs\":\"true\",\"is\":\"12\",\"list\":[\"a\",1,true],\"nil\":null}");
            Assert.AreEqual("x", a.GetString("s"));
            Assert.AreEqual("d", a.GetString("missing", "d"));
            Assert.AreEqual("30", a.GetString("i"), "숫자는 문자열로 강제 변환");
            Assert.AreEqual(30, a.GetInt("i"));
            Assert.AreEqual(3, a.GetInt("f"), "반올림");
            Assert.AreEqual(12, a.GetInt("is"), "숫자 문자열 허용");
            Assert.AreEqual(7, a.GetInt("missing", 7));
            Assert.IsTrue(a.GetBool("b"));
            Assert.IsTrue(a.GetBool("bs"));
            Assert.IsFalse(a.GetBool("missing"));
            Assert.IsTrue(a.GetBool("missing", true));
            CollectionAssert.AreEqual(new[] { "a", "1", "true" }, a.GetStringList("list"));
            Assert.AreEqual(0, a.GetStringList("nil").Count);
            Assert.IsTrue(a.Has("s")); Assert.IsFalse(a.Has("nil")); Assert.IsFalse(a.Has("missing"));
            Assert.AreEqual(8, a.Count);
        }

        [Test]
        public void GetString_NestedObject_ReturnsJsonText()
        {
            var a = Args("{\"o\":{\"k\":1}}");
            Assert.AreEqual("{\"k\":1}", a.GetString("o"));
        }

        [Test]
        public void GetInt_OutOfRangeOrNonNumeric_FallsBack()
        {
            var a = Args("{\"x\":\"abc\",\"big\":1e30}");
            Assert.AreEqual(-1, a.GetInt("x", -1));
            Assert.AreEqual(int.MaxValue, a.GetInt("big"));
        }

        [Test]
        public void ToolOutcome_Factories()
        {
            var ok = ToolOutcome.Success("done");
            Assert.IsTrue(ok.Ok); Assert.AreEqual("done", ok.Output); Assert.IsNull(ok.Error);
            var fail = ToolOutcome.Failure("not_found", "x");
            Assert.IsFalse(fail.Ok); Assert.AreEqual("not_found", fail.Error); Assert.AreEqual("x", fail.Output);
            Assert.AreEqual("not_supported", ToolOutcome.NotSupported("why").Error);
            Assert.AreEqual("why", ToolOutcome.NotSupported("why").Output);
        }
    }
}
