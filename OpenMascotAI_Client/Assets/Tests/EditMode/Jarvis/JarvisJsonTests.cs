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
    }
}
