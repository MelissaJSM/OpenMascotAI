using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    public class UpdateTabModelTests
    {
        [Test] public void Evaluate_Newer_OffersUpdate()
        {
            var v = UpdateTabModel.Evaluate("1.2.5", "v1.2.6", null);
            Assert.AreEqual("v1.2.6 사용 가능", v.LatestText);
            Assert.IsTrue(v.CanUpdate);
        }
        [Test] public void Evaluate_SameOrOlder_IsUpToDate()
        {
            Assert.AreEqual("최신 버전입니다", UpdateTabModel.Evaluate("1.2.6", "v1.2.6", null).LatestText);
            Assert.IsFalse(UpdateTabModel.Evaluate("1.2.6", "v1.2.5", null).CanUpdate);
        }
        [Test] public void Evaluate_Error_ShowsFailure_NoUpdate()
        {
            var v = UpdateTabModel.Evaluate("1.2.5", null, "API 실패: 0 Cannot connect");
            StringAssert.StartsWith("확인 실패", v.LatestText);
            Assert.IsFalse(v.CanUpdate);
        }
        [Test] public void Evaluate_UnparseableTag_NoUpdate()
        {
            var v = UpdateTabModel.Evaluate("1.2.5", "nightly", null);
            Assert.IsFalse(v.CanUpdate);
            StringAssert.Contains("nightly", v.LatestText);
        }
        [Test] public void Constants()
        {
            Assert.AreEqual("—", UpdateTabModel.IdleText);
            Assert.AreEqual("확인 중…", UpdateTabModel.CheckingText);
        }
    }
}
