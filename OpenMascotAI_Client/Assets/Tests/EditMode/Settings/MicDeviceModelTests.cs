using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    /// <summary>저장된 마이크 이름 → 실제 녹음 장치(null = 시스템 기본) 판정과 드롭다운 옵션.</summary>
    public class MicDeviceModelTests
    {
        const string Def = "Default microphone";
        static readonly string[] Devices = { "USB Mic", "Realtek Mic" };

        [TestCase("")]
        [TestCase(null)]
        [TestCase("default")]
        [TestCase(Def)]
        public void Resolve_DefaultForms_AreSystemDefault(string saved)
        {
            Assert.That(MicDeviceModel.Resolve(saved, Def, Devices, out bool missing), Is.Null);
            Assert.That(missing, Is.False);
        }

        [Test]
        public void Resolve_Present_ReturnsDevice()
        {
            Assert.That(MicDeviceModel.Resolve("USB Mic", Def, Devices, out bool missing), Is.EqualTo("USB Mic"));
            Assert.That(missing, Is.False);
        }

        [Test]
        public void Resolve_Absent_SystemDefaultAndMissing()
        {
            Assert.That(MicDeviceModel.Resolve("Bluetooth", Def, Devices, out bool missing), Is.Null);
            Assert.That(missing, Is.True);
            Assert.That(MicDeviceModel.Resolve("USB Mic", Def, null, out missing), Is.Null);
            Assert.That(missing, Is.True);
        }

        [Test]
        public void BuildOptions_DefaultThenDevices_SkipsEmpty()
        {
            Assert.That(MicDeviceModel.BuildOptions(Def, new[] { "USB Mic", "", null, "Realtek Mic" }),
                Is.EqualTo(new[] { Def, "USB Mic", "Realtek Mic" }));
            Assert.That(MicDeviceModel.BuildOptions(Def, null), Is.EqualTo(new[] { Def }));
        }
    }
}
