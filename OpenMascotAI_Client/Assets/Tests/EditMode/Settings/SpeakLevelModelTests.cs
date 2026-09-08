using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    public class SpeakLevelModelTests
    {
        [Test]
        public void Constants_AreDropdownIndices()
        {
            Assert.AreEqual(0, SpeakLevelModel.Quiet);
            Assert.AreEqual(1, SpeakLevelModel.Normal);
            Assert.AreEqual(2, SpeakLevelModel.Active);
            Assert.AreEqual(3, SpeakLevelModel.Silent);
            Assert.AreEqual(SpeakLevelModel.Normal, SpeakLevelModel.Default);
        }

        [TestCase(0, "quiet")] [TestCase(1, "normal")] [TestCase(2, "active")] [TestCase(3, "silent")]
        public void ToWire_MapsIndexToServerString(int index, string expected)
            => Assert.AreEqual(expected, SpeakLevelModel.ToWire(index));

        [TestCase(-1)] [TestCase(4)] [TestCase(99)]
        public void ToWire_OutOfRange_IsNormal(int index)
            => Assert.AreEqual("normal", SpeakLevelModel.ToWire(index));

        [Test]
        public void Clamp_KeepsRangeAndDefaultsOutOfRangeToNormal()
        {
            Assert.AreEqual(0, SpeakLevelModel.Clamp(0));
            Assert.AreEqual(2, SpeakLevelModel.Clamp(2));
            Assert.AreEqual(3, SpeakLevelModel.Clamp(3));
            Assert.AreEqual(1, SpeakLevelModel.Clamp(4));
            Assert.AreEqual(1, SpeakLevelModel.Clamp(-5));
            Assert.AreEqual(1, SpeakLevelModel.Clamp(7));
        }
    }
}
