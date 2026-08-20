using Live2D.Cubism.Framework;
using NUnit.Framework;
using OpenMascotAI.Characters.Motion;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    public class CubismMotionDriverTests
    {
        [Test]
        public void ExecutionOrder_IsFadeControllerSlot_AndUnboundIsSafe()
        {
            var go = new GameObject("drv");
            try
            {
                var d = go.AddComponent<CubismMotionDriver>();
                Assert.AreEqual(CubismUpdateExecutionOrder.CubismFadeController, d.ExecutionOrder);
                Assert.IsFalse(d.NeedsUpdateOnEditing);
                Assert.IsFalse(d.TryGetParameter("X", out _));
                Assert.DoesNotThrow(() => d.OnLateUpdate());   // Bind 전 호출도 안전
                Assert.AreEqual(1f, d.ModelOpacity);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
