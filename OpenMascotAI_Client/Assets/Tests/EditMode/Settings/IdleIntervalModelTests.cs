using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    /// <summary>대기 모션 간격 — 단위는 분(ActionManager 타이머가 minutes * 60초). C4: 이름·표시를 분으로 맞췄다(동작은 그대로).</summary>
    public class IdleIntervalModelTests
    {
        [Test]
        public void LoadFrom01_RestoresLegacyClampBehavior()
        {
            // 구 SideBarManager.Awake: min은 [1,59], max는 [min+1,60]로 클램프
            var m = new IdleIntervalModel();
            m.LoadFrom01(min01: 0f, max01: 0f);
            Assert.AreEqual(1, m.MinMinutes);
            Assert.AreEqual(2, m.MaxMinutes);   // max는 최소 min+1
        }

        [Test]
        public void SetMaxFrom01_ClampsAboveMin()
        {
            var m = new IdleIntervalModel();
            m.LoadFrom01(RangeMath.To01(5), RangeMath.To01(10));
            m.SetMaxFrom01(0f);             // 희망 1분 → min+1=6으로 클램프
            Assert.AreEqual(6, m.MaxMinutes);
            Assert.AreEqual(5, m.MinMinutes);
        }

        [Test]
        public void SetMinFrom01_ClampsBelowMax()
        {
            var m = new IdleIntervalModel();
            m.LoadFrom01(RangeMath.To01(5), RangeMath.To01(10));
            m.SetMinFrom01(1f);             // 희망 60분 → max-1=9로 클램프
            Assert.AreEqual(9, m.MinMinutes);
        }

        [Test]
        public void Roundtrip01_IsStable()
        {
            var m = new IdleIntervalModel();
            m.LoadFrom01(RangeMath.To01(7), RangeMath.To01(30));
            Assert.AreEqual(7, m.MinMinutes);
            Assert.AreEqual(30, m.MaxMinutes);
            var m2 = new IdleIntervalModel();
            m2.LoadFrom01(m.Min01, m.Max01);
            Assert.AreEqual(7, m2.MinMinutes);
            Assert.AreEqual(30, m2.MaxMinutes);
        }

        [Test]
        public void FixedMinutes_MapsSliderToMinutes()
        {
            Assert.AreEqual(1, IdleIntervalModel.FixedMinutesFrom01(0f));
            Assert.AreEqual(60, IdleIntervalModel.FixedMinutesFrom01(1f));
        }

        [Test]
        public void Range_IsOneToSixtyMinutes()
        {
            Assert.AreEqual(1f, RangeMath.IdleMinMinutes);
            Assert.AreEqual(60f, RangeMath.IdleMaxMinutes);
            Assert.AreEqual(30, RangeMath.ToMinutes(RangeMath.To01(30)));
        }

        [Test]
        public void Label_ShowsMinutesUnit()
        {
            // 값 라벨이 단위 없는 숫자라 "10"을 10초로 읽었다(C4) — 실제 타이머는 분.
            Assert.AreEqual("10분", IdleIntervalModel.Label(10));
            Assert.AreEqual("1분", IdleIntervalModel.Label(1));
        }
    }
}
