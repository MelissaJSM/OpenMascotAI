using NUnit.Framework;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout.Tests
{
    public class OutputDeviceModelTests
    {
        const string Speaker = "{0.0.0.00000000}.{aaaa}";
        const string Headset = "{0.0.0.00000000}.{bbbb}";
        const string Hdmi = "{0.0.0.00000000}.{cccc}";

        static readonly OutputDeviceModel.Device[] Devices =
        {
            new OutputDeviceModel.Device(Speaker, "스피커(Realtek)"),
            new OutputDeviceModel.Device(Headset, "헤드셋"),
        };

        [Test]
        public void Build_DefaultFirst_ThenDevices()
        {
            var o = OutputDeviceModel.Build(Devices, "", "");
            Assert.That(o.Labels, Is.EqualTo(new[] { OutputDeviceModel.DefaultLabel, "스피커(Realtek)", "헤드셋" }));
            Assert.That(o.Ids, Is.EqualTo(new[] { "", Speaker, Headset }));
            Assert.That(o.Names, Is.EqualTo(new[] { "", "스피커(Realtek)", "헤드셋" }));
        }

        [Test]
        public void Build_DuplicateAndEmptyNames()
        {
            var o = OutputDeviceModel.Build(new[]
            {
                new OutputDeviceModel.Device(Speaker, "모니터"),
                new OutputDeviceModel.Device(Headset, "모니터"),
                new OutputDeviceModel.Device(Hdmi, ""),
                new OutputDeviceModel.Device("", "id 없음"),
            }, "", "");
            Assert.That(o.Labels, Is.EqualTo(new[] { OutputDeviceModel.DefaultLabel, "모니터", "모니터 (2)", OutputDeviceModel.UnknownName }));
            Assert.That(o.Names, Is.EqualTo(new[] { "", "모니터", "모니터", OutputDeviceModel.UnknownName }));
            Assert.That(o.Ids, Is.EqualTo(new[] { "", Speaker, Headset, Hdmi }));
        }

        [Test]
        public void Build_SavedMissing_AppendsMissingOption()
        {
            var o = OutputDeviceModel.Build(Devices, Hdmi, "HDMI TV");
            Assert.That(o.Labels[o.Labels.Count - 1], Is.EqualTo("HDMI TV" + OutputDeviceModel.MissingSuffix));
            Assert.That(o.Ids[o.Ids.Count - 1], Is.EqualTo(Hdmi));
            Assert.That(o.Names[o.Names.Count - 1], Is.EqualTo("HDMI TV"));
            Assert.That(OutputDeviceModel.IndexOfId(o, Hdmi), Is.EqualTo(3));
        }

        [Test]
        public void Build_SavedMissingWithoutName_UsesUnknown()
        {
            var o = OutputDeviceModel.Build(null, Hdmi, null);
            Assert.That(o.Labels, Is.EqualTo(new[] { OutputDeviceModel.DefaultLabel, OutputDeviceModel.UnknownName + OutputDeviceModel.MissingSuffix }));
        }

        [Test]
        public void Build_SavedFound_CaseInsensitive_NoMissingOption()
        {
            var o = OutputDeviceModel.Build(Devices, Headset.ToUpperInvariant(), "헤드셋");
            Assert.That(o.Labels.Count, Is.EqualTo(3));
            Assert.That(OutputDeviceModel.IndexOfId(o, Headset.ToUpperInvariant()), Is.EqualTo(2));
        }

        [Test]
        public void IndexOfId_EmptyOrUnknown_IsDefault()
        {
            var o = OutputDeviceModel.Build(Devices, "", "");
            Assert.That(OutputDeviceModel.IndexOfId(o, ""), Is.EqualTo(0));
            Assert.That(OutputDeviceModel.IndexOfId(o, null), Is.EqualTo(0));
            Assert.That(OutputDeviceModel.IndexOfId(o, Hdmi), Is.EqualTo(0));
            Assert.That(OutputDeviceModel.IndexOfId(null, Speaker), Is.EqualTo(0));
        }

        [Test]
        public void Resolve_FoundMissingEmpty()
        {
            Assert.That(OutputDeviceModel.Resolve(Devices, Headset, out bool missing), Is.EqualTo(Headset));
            Assert.That(missing, Is.False);
            Assert.That(OutputDeviceModel.Resolve(Devices, Hdmi, out missing), Is.EqualTo(""));
            Assert.That(missing, Is.True);
            Assert.That(OutputDeviceModel.Resolve(Devices, "", out missing), Is.EqualTo(""));
            Assert.That(missing, Is.False);
            Assert.That(OutputDeviceModel.Resolve(null, Speaker, out missing), Is.EqualTo(""));
            Assert.That(missing, Is.True);
            Assert.That(OutputDeviceModel.Resolve(Devices, Headset.ToUpperInvariant(), out missing), Is.EqualTo(Headset));
            Assert.That(missing, Is.False);
        }

        [Test]
        public void NeedsRoute_DefaultSaved_NoRoute_NoChange()
        {
            Assert.That(OutputDeviceModel.NeedsRoute(Devices, "", "", "", out string target, out bool missing), Is.False);
            Assert.That(target, Is.EqualTo(""));
            Assert.That(missing, Is.False);
            Assert.That(OutputDeviceModel.NeedsRoute(Devices, null, null, null, out target, out missing), Is.False);
            Assert.That(target, Is.EqualTo(""));
        }

        [Test]
        public void NeedsRoute_DefaultSaved_RoutedElsewhere_Clears()
        {
            Assert.That(OutputDeviceModel.NeedsRoute(Devices, "", Headset, "", out string target, out bool missing), Is.True);
            Assert.That(target, Is.EqualTo(""));
            Assert.That(missing, Is.False);
        }

        [Test]
        public void NeedsRoute_Found_BothRolesSameIgnoringCase_NoChange()
        {
            Assert.That(OutputDeviceModel.NeedsRoute(Devices, Headset.ToUpperInvariant(), Headset.ToLowerInvariant(), Headset.ToLowerInvariant(),
                out string target, out bool missing), Is.False);
            Assert.That(target, Is.EqualTo(Headset));
            Assert.That(missing, Is.False);
        }

        [Test]
        public void NeedsRoute_Found_ConsoleDiffers_RepairsPartialSet()
        {
            Assert.That(OutputDeviceModel.NeedsRoute(Devices, Headset, Headset, "", out string target, out bool missing), Is.True);
            Assert.That(target, Is.EqualTo(Headset));
            Assert.That(missing, Is.False);
            Assert.That(OutputDeviceModel.NeedsRoute(Devices, Headset, Headset, Speaker, out target, out missing), Is.True);
        }

        [Test]
        public void NeedsRoute_Missing_AlreadyRoutedToSaved_NoChange()
        {
            Assert.That(OutputDeviceModel.NeedsRoute(Devices, Hdmi, Hdmi, Hdmi, out string target, out bool missing), Is.False);
            Assert.That(missing, Is.True);
            Assert.That(target, Is.EqualTo(Hdmi));
        }

        [Test]
        public void NeedsRoute_Missing_RoutedElsewhere_KeepsSavedId()
        {
            // 미리보기로 헤드셋에 지정한 뒤 취소 — 저장 장치(HDMI)가 빠져 있어도 지정은 HDMI로 되돌린다.
            Assert.That(OutputDeviceModel.NeedsRoute(Devices, Hdmi, Headset, Headset, out string target, out bool missing), Is.True);
            Assert.That(missing, Is.True);
            Assert.That(target, Is.EqualTo(Hdmi));
            Assert.That(OutputDeviceModel.NeedsRoute(Devices, Hdmi, "", "", out target, out missing), Is.True);
            Assert.That(target, Is.EqualTo(Hdmi));
        }

        [Test]
        public void NeedsRoute_NullDevices_SavedNonEmpty_IsMissing()
        {
            Assert.That(OutputDeviceModel.NeedsRoute(null, Speaker, "", "", out string target, out bool missing), Is.True);
            Assert.That(missing, Is.True);
            Assert.That(target, Is.EqualTo(Speaker));
        }

        [Test]
        public void AdoptableRoute_SavedNonEmpty_ReturnsEmpty()
        {
            Assert.That(OutputDeviceModel.AdoptableRoute(Speaker, Headset, Headset), Is.EqualTo(""));
        }

        [Test]
        public void AdoptableRoute_BothEmpty_ReturnsEmpty()
        {
            Assert.That(OutputDeviceModel.AdoptableRoute("", "", ""), Is.EqualTo(""));
        }

        [Test]
        public void AdoptableRoute_MultimediaSet_PrefersMultimedia()
        {
            Assert.That(OutputDeviceModel.AdoptableRoute("", Headset, Speaker), Is.EqualTo(Headset));
        }

        [Test]
        public void AdoptableRoute_OnlyConsoleSet_UsesConsole()
        {
            Assert.That(OutputDeviceModel.AdoptableRoute("", "", Speaker), Is.EqualTo(Speaker));
        }

        [Test]
        public void AdoptableRoute_Nulls_ReturnsEmpty()
        {
            Assert.That(OutputDeviceModel.AdoptableRoute(null, null, null), Is.EqualTo(""));
        }

        [Test]
        public void EndpointPath_RoundTrip()
        {
            string path = OutputDeviceModel.ToEndpointPath(Headset);
            Assert.That(path, Is.EqualTo(@"\\?\SWD#MMDEVAPI#" + Headset + "#{e6327cad-dcec-4949-ae8a-991e976a79d2}"));
            Assert.That(OutputDeviceModel.FromEndpointPath(path), Is.EqualTo(Headset));
            Assert.That(OutputDeviceModel.ToEndpointPath(""), Is.EqualTo(""));
            Assert.That(OutputDeviceModel.FromEndpointPath(null), Is.EqualTo(""));
            Assert.That(OutputDeviceModel.FromEndpointPath(Headset), Is.EqualTo(Headset));
            string lowerPrefixPath = @"\\?\swd#mmdevapi#" + Headset + "#{e6327cad-dcec-4949-ae8a-991e976a79d2}";
            Assert.That(OutputDeviceModel.FromEndpointPath(lowerPrefixPath), Is.EqualTo(Headset));
        }

        [Test]
        public void Build_English_SavedUnknownRawName_ShowsTranslated()
        {
            try
            {
                Loc.Init(Loc.English, "{\"entries\":[" +
                    "{\"ko\":\"알 수 없는 장치\",\"en\":\"Unknown device\",\"ctx\":\"\"}," +   // loc-ignore — 테스트 표
                    "{\"ko\":\" (연결 안 됨)\",\"en\":\" (disconnected)\",\"ctx\":\"\"}]}");   // loc-ignore — 테스트 표
                var o = OutputDeviceModel.Build(null, Hdmi, OutputDeviceModel.UnknownName);
                Assert.That(o.Labels[o.Labels.Count - 1], Is.EqualTo("Unknown device (disconnected)"));
                Assert.That(o.Names[o.Names.Count - 1], Is.EqualTo(OutputDeviceModel.UnknownName), "저장 이름은 원문 유지");
            }
            finally { Loc.ResetForTests(); }
        }
    }
}
