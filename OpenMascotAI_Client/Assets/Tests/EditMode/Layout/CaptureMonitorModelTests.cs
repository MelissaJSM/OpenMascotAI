using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout.Tests
{
    public class CaptureMonitorModelTests
    {
        static readonly CaptureMonitorModel.Region Lg = new(0, 0, 2560, 1440);
        static readonly CaptureMonitorModel.Region Dell = new(2560, 0, 1920, 1080);
        static readonly CaptureMonitorModel.Region LeftSide = new(-1920, 200, 1920, 1080);

        [TearDown] public void ResetLanguage() => Loc.ResetForTests();

        static List<CaptureMonitorModel.Monitor> Sorted() => CaptureMonitorModel.Sort(new[]
        {
            new CaptureMonitorModel.Monitor("DELL U2419", Dell, false),
            new CaptureMonitorModel.Monitor("LG ULTRAGEAR", Lg, true),
        });

        [Test]
        public void BuildOptions_Display_TranslatesDefaultAndWords_RawStaysKorean()
        {
            Loc.Init(Loc.English, "{\"entries\":[" +
                "{\"ko\":\"캐릭터가 있는 화면\",\"en\":\"Screen with the character\",\"ctx\":\"\"}," +
                "{\"ko\":\"모니터\",\"en\":\"Monitor\",\"ctx\":\"\"}," +
                "{\"ko\":\", 주\",\"en\":\", primary\",\"ctx\":\"\"}]}");
            var sorted = new List<CaptureMonitorModel.Monitor>
            {
                new CaptureMonitorModel.Monitor("", CaptureMonitorModel.Region.FromLtrb(0, 0, 1920, 1080), true),
            };
            Assert.That(CaptureMonitorModel.BuildOptions(sorted, display: true),
                Is.EqualTo(new[] { "Screen with the character", "1: Monitor (1920×1080, primary)" }));
            Assert.That(CaptureMonitorModel.BuildOptions(sorted),
                Is.EqualTo(new[] { "캐릭터가 있는 화면", "1: 모니터 (1920×1080, 주)" }));
        }

        [Test]
        public void Sort_PrimaryFirst_ThenLeftToRight()
        {
            var sorted = CaptureMonitorModel.Sort(new[]
            {
                new CaptureMonitorModel.Monitor("B", Dell, false),
                new CaptureMonitorModel.Monitor("P", Lg, true),
                new CaptureMonitorModel.Monitor("A", LeftSide, false),
            });
            Assert.That(sorted.ConvertAll(m => m.Name), Is.EqualTo(new[] { "P", "A", "B" }));
        }

        [Test]
        public void BuildOptions_DefaultThenLabels()
        {
            var opts = CaptureMonitorModel.BuildOptions(Sorted());
            Assert.That(opts, Is.EqualTo(new[]
            {
                "캐릭터가 있는 화면",
                "1: LG ULTRAGEAR (2560×1440, 주)",
                "2: DELL U2419 (1920×1080)",
            }));
        }

        [Test]
        public void BuildOptions_NullList_OnlyDefault()
        {
            Assert.That(CaptureMonitorModel.BuildOptions(null), Is.EqualTo(new[] { CaptureMonitorModel.DefaultLabel }));
        }

        [Test]
        public void SettingOption_RoundTrip()
        {
            Assert.That(CaptureMonitorModel.SettingFromOption(CaptureMonitorModel.DefaultLabel), Is.EqualTo(""));
            Assert.That(CaptureMonitorModel.SettingFromOption("2: DELL U2419 (1920×1080)"), Is.EqualTo("2: DELL U2419 (1920×1080)"));
            Assert.That(CaptureMonitorModel.OptionFromSetting(""), Is.EqualTo(CaptureMonitorModel.DefaultLabel));
            Assert.That(CaptureMonitorModel.OptionFromSetting(null), Is.EqualTo(CaptureMonitorModel.DefaultLabel));
            Assert.That(CaptureMonitorModel.OptionFromSetting("2: DELL U2419 (1920×1080)"), Is.EqualTo("2: DELL U2419 (1920×1080)"));
        }

        [Test]
        public void Choose_Default_UsesCharacterMonitor()
        {
            var r = CaptureMonitorModel.Choose("", null, Dell, Lg, out bool missing);
            Assert.That(r, Is.EqualTo(Dell));
            Assert.That(missing, Is.False);
        }

        [Test]
        public void Choose_Default_NoCharacter_UsesPrimary()
        {
            var r = CaptureMonitorModel.Choose("", null, null, Lg, out bool missing);
            Assert.That(r, Is.EqualTo(Lg));
            Assert.That(missing, Is.False);
        }

        [Test]
        public void Choose_Selected_Found_ReturnsItsBounds()
        {
            var r = CaptureMonitorModel.Choose("2: DELL U2419 (1920×1080)", Sorted(), Lg, Lg, out bool missing);
            Assert.That(r, Is.EqualTo(Dell));
            Assert.That(missing, Is.False);
        }

        [Test]
        public void Choose_Selected_Missing_FallsBackToCharacter()
        {
            var r = CaptureMonitorModel.Choose("3: BENQ (1920×1080)", Sorted(), Dell, Lg, out bool missing);
            Assert.That(r, Is.EqualTo(Dell));
            Assert.That(missing, Is.True);
        }

        [Test]
        public void Choose_Selected_NullList_MissingAndPrimary()
        {
            var r = CaptureMonitorModel.Choose("2: DELL U2419 (1920×1080)", null, null, Lg, out bool missing);
            Assert.That(r, Is.EqualTo(Lg));
            Assert.That(missing, Is.True);
        }

        [Test]
        public void Choose_DefaultLabelSaved_TreatedAsDefault()
        {
            var r = CaptureMonitorModel.Choose(CaptureMonitorModel.DefaultLabel, Sorted(), Dell, Lg, out bool missing);
            Assert.That(r, Is.EqualTo(Dell));
            Assert.That(missing, Is.False);
        }

        [Test]
        public void Region_FromLtrb_EqualsSameRect()
        {
            Assert.That(CaptureMonitorModel.Region.FromLtrb(2560, 0, 4480, 1080), Is.EqualTo(Dell));
            Assert.That(CaptureMonitorModel.Region.FromLtrb(0, 0, 1920, 1080), Is.Not.EqualTo(Dell));
            Assert.That(new CaptureMonitorModel.Region(0, 0, 0, 10).IsEmpty, Is.True);
        }
    }
}
