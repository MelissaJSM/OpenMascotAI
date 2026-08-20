using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    public class IdleIntervalModelTests
    {
        [Test]
        public void LoadFrom01_RestoresLegacyClampBehavior()
        {
            // 구 SideBarManager.Awake: min은 [1,59], max는 [min+1,60]로 클램프
            var m = new IdleIntervalModel();
            m.LoadFrom01(min01: 0f, max01: 0f);
            Assert.AreEqual(1, m.MinSec);
            Assert.AreEqual(2, m.MaxSec);   // max는 최소 min+1
        }

        [Test]
        public void SetMaxFrom01_ClampsAboveMin()
        {
            var m = new IdleIntervalModel();
            m.LoadFrom01(RangeMath.To01(5), RangeMath.To01(10));
            m.SetMaxFrom01(0f);             // 희망 1초 → min+1=6으로 클램프
            Assert.AreEqual(6, m.MaxSec);
            Assert.AreEqual(5, m.MinSec);
        }

        [Test]
        public void SetMinFrom01_ClampsBelowMax()
        {
            var m = new IdleIntervalModel();
            m.LoadFrom01(RangeMath.To01(5), RangeMath.To01(10));
            m.SetMinFrom01(1f);             // 희망 60초 → max-1=9로 클램프
            Assert.AreEqual(9, m.MinSec);
        }

        [Test]
        public void Roundtrip01_IsStable()
        {
            var m = new IdleIntervalModel();
            m.LoadFrom01(RangeMath.To01(7), RangeMath.To01(30));
            Assert.AreEqual(7, m.MinSec);
            Assert.AreEqual(30, m.MaxSec);
            var m2 = new IdleIntervalModel();
            m2.LoadFrom01(m.Min01, m.Max01);
            Assert.AreEqual(7, m2.MinSec);
            Assert.AreEqual(30, m2.MaxSec);
        }

        [Test]
        public void FixedSec_MapsSliderToSeconds()
        {
            Assert.AreEqual(1, IdleIntervalModel.FixedSecFrom01(0f));
            Assert.AreEqual(60, IdleIntervalModel.FixedSecFrom01(1f));
        }
    }
}
