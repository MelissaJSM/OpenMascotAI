using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Jarvis;

namespace OpenMascotAI.Jarvis.Tests
{
    public class JarvisJsonTests
    {
        [Test]
        public void Parse_ObjectWithAllTypes()
        {
            var o = (Dictionary<string, object>)JarvisJson.Parse(
                "{\"s\":\"한글 \\\"q\\\" \\n \\u00e9\",\"i\":30,\"f\":1.5,\"neg\":-2e2,\"b\":true,\"n\":null,\"a\":[1,\"x\",[true]],\"o\":{\"k\":\"v\"}}");
            Assert.AreEqual("한글 \"q\" \n é", o["s"]);
            Assert.AreEqual(30d, o["i"]);
            Assert.AreEqual(1.5d, o["f"]);
            Assert.AreEqual(-200d, o["neg"]);
            Assert.AreEqual(true, o["b"]);
            Assert.IsNull(o["n"]);
            var a = (List<object>)o["a"];
            Assert.AreEqual(3, a.Count); Assert.AreEqual("x", a[1]); Assert.AreEqual(true, ((List<object>)a[2])[0]);
            Assert.AreEqual("v", ((Dictionary<string, object>)o["o"])["k"]);
        }

        [Test]
        public void Parse_WhitespaceAndEmptyContainers()
        {
            Assert.AreEqual(0, ((Dictionary<string, object>)JarvisJson.Parse(" { } ")).Count);
            Assert.AreEqual(0, ((List<object>)JarvisJson.Parse("[ ]")).Count);
        }

        [TestCase("{\"a\":1,}")]
        [TestCase("{\"a\" 1}")]
        [TestCase("[1,2")]
        [TestCase("")]
        [TestCase("{\"a\":tru}")]
        [TestCase("\"unterminated")]
        public void Parse_Invalid_Throws(string json)
        {
            Assert.Throws<JarvisJsonException>(() => JarvisJson.Parse(json));
        }

        [Test]
        public void TryParseObject_ReturnsFalseOnNonObject()
        {
            Assert.IsFalse(JarvisJson.TryParseObject("[1]", out _));
            Assert.IsFalse(JarvisJson.TryParseObject("nope", out _));
            Assert.IsTrue(JarvisJson.TryParseObject("{\"x\":1}", out var o) && (double)o["x"] == 1d);
        }

        [Test]
        public void Write_RoundTripsAndEscapes()
        {
            var v = new Dictionary<string, object>
            {
                ["title"] = "메모장 \"a\"\\b\n",
                ["n"] = 3d, ["b"] = false, ["nil"] = null,
                ["list"] = new List<object> { 1d, "x", new Dictionary<string, object> { ["k"] = true } },
            };
            var json = JarvisJson.Write(v);
            var back = (Dictionary<string, object>)JarvisJson.Parse(json);
            Assert.AreEqual("메모장 \"a\"\\b\n", back["title"]);
            Assert.AreEqual(3d, back["n"]);
            Assert.AreEqual(false, back["b"]);
            Assert.IsNull(back["nil"]);
            Assert.AreEqual(true, ((Dictionary<string, object>)((List<object>)back["list"])[2])["k"]);
            Assert.IsFalse(json.Contains("\n"), "개행은 이스케이프되어야 한다");
        }

        [Test]
        public void Write_IntegerDoublesHaveNoDecimalPoint_AndNonFiniteBecomesNull()
        {
            Assert.AreEqual("{\"a\":30}", JarvisJson.Write(new Dictionary<string, object> { ["a"] = 30d }));
            Assert.AreEqual("{\"a\":30}", JarvisJson.Write(new Dictionary<string, object> { ["a"] = 30 }));
            Assert.AreEqual("{\"a\":null}", JarvisJson.Write(new Dictionary<string, object> { ["a"] = double.NaN }));
        }

        [Test]
        public void Write_Float_UsesShortRoundTrip()
        {
            Assert.AreEqual("{\"a\":1.1}", JarvisJson.Write(new Dictionary<string, object> { ["a"] = 1.1f }));
            Assert.AreEqual("{\"a\":2}", JarvisJson.Write(new Dictionary<string, object> { ["a"] = 2f }));
            Assert.AreEqual("{\"a\":null}", JarvisJson.Write(new Dictionary<string, object> { ["a"] = float.NaN }));
        }

        /// <summary>정확히 depth개 중첩된 빈 리스트를 만든다(가장 안쪽도 리스트) — 읽기/쓰기 깊이 한도 경계 테스트용.</summary>
        static object BuildNested(int depth)
        {
            object v = new List<object>();
            for (int i = 1; i < depth; i++) v = new List<object> { v };
            return v;
        }

        [Test]
        public void Parse_64Deep_DoesNotThrow()
        {
            var ok = new string('[', JarvisJson.MaxDepth) + new string(']', JarvisJson.MaxDepth);
            Assert.DoesNotThrow(() => JarvisJson.Parse(ok));
        }

        [Test]
        public void Parse_65Deep_Throws()
        {
            var deep = new string('[', JarvisJson.MaxDepth + 1) + new string(']', JarvisJson.MaxDepth + 1);
            Assert.Throws<JarvisJsonException>(() => JarvisJson.Parse(deep));
        }

        [Test]
        public void Write_64Deep_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => JarvisJson.Write(BuildNested(JarvisJson.MaxDepth)));
        }

        [Test]
        public void Write_65Deep_Throws()
        {
            Assert.Throws<JarvisJsonException>(() => JarvisJson.Write(BuildNested(JarvisJson.MaxDepth + 1)));
        }

        [Test]
        public void Parse_SurrogatePairEscape()
        {
            var o = (Dictionary<string, object>)JarvisJson.Parse("{\"e\":\"\\ud83d\\ude00\"}");
            Assert.AreEqual("😀", o["e"]);
        }
    }
}
