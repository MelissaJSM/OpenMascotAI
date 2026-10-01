using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    /// <summary>
    /// 창 배율 저장값(보고서 C15) — 기타 탭 드롭다운 100/125/150%. 저장값은 퍼센트 정수(misc.windowScalePercent), 기본 100(기존 사용자 변화 없음).
    /// 손으로 고친 값·손상값은 가장 가까운 선택지로 접는다.
    /// </summary>
    public class WindowScaleModelTests
    {
        [Test]
        public void Options_AreThreeFixedPercents_DefaultIs100()
        {
            CollectionAssert.AreEqual(new[] { 100, 125, 150 }, WindowScaleModel.Percents);
            Assert.AreEqual(100, WindowScaleModel.DefaultPercent);
            Assert.AreEqual(100, new AppSettings().misc.windowScalePercent, "새 설치·예전 settings.json(키 없음)은 100%");
        }

        [TestCase(100, 100)]
        [TestCase(125, 125)]
        [TestCase(150, 150)]
        [TestCase(0, 100)]
        [TestCase(-20, 100)]
        [TestCase(110, 100)]
        [TestCase(113, 125)]
        [TestCase(130, 125)]
        [TestCase(140, 150)]
        [TestCase(1000, 150)]
        public void Normalize_SnapsToTheNearestOption(int saved, int expected)
        {
            Assert.AreEqual(expected, WindowScaleModel.Normalize(saved));
        }

        [Test]
        public void DropdownIndex_RoundTrips_AndClampsOutOfRange()
        {
            for (int i = 0; i < WindowScaleModel.Percents.Length; i++)
                Assert.AreEqual(i, WindowScaleModel.IndexOf(WindowScaleModel.FromIndex(i)));
            Assert.AreEqual(0, WindowScaleModel.IndexOf(100));
            Assert.AreEqual(2, WindowScaleModel.IndexOf(150));
            Assert.AreEqual(1, WindowScaleModel.IndexOf(130), "저장값이 목록 밖이면 가장 가까운 선택지");
            Assert.AreEqual(100, WindowScaleModel.FromIndex(-1));
            Assert.AreEqual(150, WindowScaleModel.FromIndex(9));
        }

        [Test]
        public void Factor_And_Label()
        {
            Assert.AreEqual(1f, WindowScaleModel.Factor(100));
            Assert.AreEqual(1.25f, WindowScaleModel.Factor(125));
            Assert.AreEqual(1.5f, WindowScaleModel.Factor(150));
            Assert.AreEqual(1f, WindowScaleModel.Factor(7), "손상값은 100%");
            Assert.AreEqual("125%", WindowScaleModel.Label(125));
            CollectionAssert.AreEqual(new[] { "100%", "125%", "150%" }, WindowScaleModel.Labels());
        }

        [Test]
        public void AppSettingsNormalize_FixesAHandEditedValue()
        {
            var s = new AppSettings();
            s.misc.windowScalePercent = 133;
            s.Normalize();
            Assert.AreEqual(125, s.misc.windowScalePercent);
        }
    }
}
