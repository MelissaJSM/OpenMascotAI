using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout.Tests
{
    public class MonitorSelectionModelTests
    {
        const string EnTable = "{\"entries\":[" +
            "{\"ko\":\"기본 (주 모니터)\",\"en\":\"Default (primary monitor)\",\"ctx\":\"\"}," +
            "{\"ko\":\"모니터\",\"en\":\"Monitor\",\"ctx\":\"\"}," +
            "{\"ko\":\", 주\",\"en\":\", primary\",\"ctx\":\"\"}]}";

        [TearDown] public void ResetLanguage() => Loc.ResetForTests();

        static List<MonitorSelectionModel.MonitorDesc> TwoMonitors() => new()
        {
            new MonitorSelectionModel.MonitorDesc("LG ULTRAGEAR", 2560, 1440),
            new MonitorSelectionModel.MonitorDesc("DELL U2419", 1920, 1080),
        };

        [Test]
        public void BuildOptions_Display_TranslatesFixedWords_RawStaysKorean()
        {
            Loc.Init(Loc.English, EnTable);
            var descs = new List<MonitorSelectionModel.MonitorDesc>
            {
                new MonitorSelectionModel.MonitorDesc("", 2560, 1440),
                new MonitorSelectionModel.MonitorDesc("DELL U2419", 1920, 1080),
            };
            Assert.That(MonitorSelectionModel.BuildOptions(descs, display: true),
                Is.EqualTo(new[] { "Default (primary monitor)", "1: Monitor (2560×1440, primary)", "2: DELL U2419 (1920×1080)" }));
            Assert.That(MonitorSelectionModel.BuildOptions(descs),
                Is.EqualTo(new[] { "기본 (주 모니터)", "1: 모니터 (2560×1440, 주)", "2: DELL U2419 (1920×1080)" }));
        }

        [Test]
        public void FormatLabel_Primary_HasIndexNameSizeAndPrimaryMark()
        {
            Assert.That(MonitorSelectionModel.FormatLabel(0, "LG ULTRAGEAR", 2560, 1440),
                Is.EqualTo("1: LG ULTRAGEAR (2560×1440, 주)"));
        }

        [Test]
        public void FormatLabel_Secondary_NoPrimaryMark()
        {
            Assert.That(MonitorSelectionModel.FormatLabel(1, "DELL U2419", 1920, 1080),
                Is.EqualTo("2: DELL U2419 (1920×1080)"));
        }

        [Test]
        public void FormatLabel_EmptyName_UsesFallbackName()
        {
            Assert.That(MonitorSelectionModel.FormatLabel(1, "", 1920, 1080),
                Is.EqualTo("2: 모니터 (1920×1080)"));
        }

        [Test]
        public void BuildOptions_FirstIsDefault_ThenOnePerMonitor()
        {
            var opts = MonitorSelectionModel.BuildOptions(TwoMonitors());
            Assert.That(opts.Count, Is.EqualTo(3));
            Assert.That(opts[0], Is.EqualTo(MonitorSelectionModel.DefaultLabel));
            Assert.That(opts[1], Is.EqualTo("1: LG ULTRAGEAR (2560×1440, 주)"));
            Assert.That(opts[2], Is.EqualTo("2: DELL U2419 (1920×1080)"));
        }

        [Test]
        public void ResolveIndex_EmptyOrDefault_ReturnsMinusOne()
        {
            var labels = MonitorSelectionModel.BuildLabels(TwoMonitors());
            Assert.That(MonitorSelectionModel.ResolveIndex(null, labels), Is.EqualTo(-1));
            Assert.That(MonitorSelectionModel.ResolveIndex("", labels), Is.EqualTo(-1));
            Assert.That(MonitorSelectionModel.ResolveIndex(MonitorSelectionModel.DefaultLabel, labels), Is.EqualTo(-1));
        }

        [Test]
        public void ResolveIndex_SavedLabelFound_ReturnsDisplayIndex()
        {
            var labels = MonitorSelectionModel.BuildLabels(TwoMonitors());
            Assert.That(MonitorSelectionModel.ResolveIndex("2: DELL U2419 (1920×1080)", labels),
                Is.EqualTo(1));
        }

        [Test]
        public void ResolveIndex_SavedLabelMissing_ReturnsMinusOne()
        {
            // 모니터가 뽑혔거나 구성이 바뀐 경우 — 주 모니터 폴백 신호
            var labels = MonitorSelectionModel.BuildLabels(TwoMonitors());
            Assert.That(MonitorSelectionModel.ResolveIndex("3: 옛날모니터 (1024×768)", labels),
                Is.EqualTo(-1));
        }

        [Test]
        public void SettingFromOption_DefaultLabelBecomesEmpty_OthersKept()
        {
            Assert.That(MonitorSelectionModel.SettingFromOption(MonitorSelectionModel.DefaultLabel),
                Is.EqualTo(""));
            Assert.That(MonitorSelectionModel.SettingFromOption("2: DELL U2419 (1920×1080)"),
                Is.EqualTo("2: DELL U2419 (1920×1080)"));
        }
    }
}
