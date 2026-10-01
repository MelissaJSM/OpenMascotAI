using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>헬스체크 model_name으로 기능 가능 여부를 가르는 규칙 — ServerClient.Transport의 인라인 정규식을 옮겨 왔다(D27).</summary>
    public class ServerModelRulesTests
    {
        [TestCase("gemma-3-1b-it-Q4_K_M.gguf", false)]
        [TestCase("gemma3-270m", false)]
        [TestCase("Gemma-3-1B", false)]
        [TestCase("gemma-3-27b-it", true)]
        [TestCase("gemma-4-31b", true)]
        [TestCase("Qwen3.8-27B", true)]
        [TestCase("llama-1b", true)]   // gemma3이 아니면 크기와 무관(기존 규칙 그대로)
        [TestCase("", true)]
        [TestCase(null, true)]
        public void SupportsImages_OnlySmallGemma3IsLimited(string model, bool expected)
            => Assert.AreEqual(expected, ServerModelRules.SupportsImages(model));

        [TestCase("gemma-3-27b-it", false)]
        [TestCase("gemma3-1b", false)]
        [TestCase("gemma-4-31b", true)]
        [TestCase("Qwen3.8-27B", true)]
        [TestCase(null, true)]
        public void SupportsThink_Gemma3HasNoThinkMode(string model, bool expected)
            => Assert.AreEqual(expected, ServerModelRules.SupportsThink(model));

        [TestCase("gemma-3-27b", true)]
        [TestCase("GEMMA3", true)]
        [TestCase("gemma-4", false)]
        [TestCase(null, false)]
        public void IsGemma3(string model, bool expected)
            => Assert.AreEqual(expected, ServerModelRules.IsGemma3(model));
    }
}
