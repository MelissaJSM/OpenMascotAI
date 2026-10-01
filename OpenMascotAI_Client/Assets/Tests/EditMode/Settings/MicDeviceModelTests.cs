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

        // ── 표시 라벨(C16) — 씬에 직렬화된 기본 라벨 원문("Default microphone")은 저장·매칭 키로 남기고 화면에만 번역 라벨을 쓴다.

        [Test]
        public void DisplayOptions_ReplacesOnlyTheDefaultLabel()
        {
            var raw = MicDeviceModel.BuildOptions(Def, Devices);
            Assert.That(MicDeviceModel.DisplayOptions(raw, Def, "시스템 기본 마이크"),
                Is.EqualTo(new[] { "시스템 기본 마이크", "USB Mic", "Realtek Mic" }));
            Assert.That(raw[0], Is.EqualTo(Def), "원문 목록은 그대로 — 저장값은 원문이다");
        }

        [Test]
        public void DisplayOptions_EmptyDisplay_KeepsRawLabel_AndNullSafe()
        {
            var raw = MicDeviceModel.BuildOptions(Def, Devices);
            Assert.That(MicDeviceModel.DisplayOptions(raw, Def, ""), Is.EqualTo(raw), "번역이 없으면 원문 라벨");
            Assert.That(MicDeviceModel.DisplayOptions(null, Def, "x"), Is.Empty);
        }

        [Test]
        public void DisplayOptions_DeviceNamedLikeTheDefault_IsOnlyReplacedAtIndexZero()
        {
            // 장치 이름이 우연히 기본 라벨과 같아도 0번(시스템 기본) 자리만 바꾼다 — 그 장치는 실제 장치다.
            var raw = new[] { Def, Def };
            Assert.That(MicDeviceModel.DisplayOptions(raw, Def, "시스템 기본 마이크"),
                Is.EqualTo(new[] { "시스템 기본 마이크", Def }));
        }
    }
}
