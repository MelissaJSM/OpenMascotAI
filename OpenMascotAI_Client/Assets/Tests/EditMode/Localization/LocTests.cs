using NUnit.Framework;

namespace OpenMascotAI.Localization.Tests
{
    /// <summary>Loc 조회·폴백·포맷·표 파싱(스펙 2026-09-15 ui-i18n §4-1·§4-2).</summary>
    public class LocTests
    {
        const string Table = "{\"version\": 1, \"note\": null, \"flag\": true, \"entries\": [" +
            "{\"ko\":\"설정\",\"en\":\"Settings\",\"ctx\":\"\"}," +
            "{\"ko\":\"열기\",\"en\":\"Open\",\"ctx\":\"\"}," +
            "{\"ko\":\"열기\",\"en\":\"Open folder\",\"ctx\":\"폴더\"}," +
            "{\"ko\":\"{0}개 남음\",\"en\":\"{0} left\",\"ctx\":\"\"}," +
            "{\"ko\":\"{0}와 {1}\",\"en\":\"{2} broken\",\"ctx\":\"\"}," +
            "{\"ko\":\"빈 번역\",\"en\":\"\",\"ctx\":\"\"}," +
            "{\"ko\":\"따옴표 \\\"인용\\\"\\n줄\",\"en\":\"Quote \\\"q\\\"\\nline \\u00e9\",\"ctx\":\"\"}" +
            "]}";

        [TearDown] public void TearDown() => Loc.ResetForTests();

        [Test]
        public void Default_IsKorean_ReturnsSource()
        {
            Assert.That(Loc.Language, Is.EqualTo(Loc.Korean));
            Assert.That(Loc.T("설정"), Is.EqualTo("설정"));
        }

        [Test]
        public void English_TranslatesKnown_FallsBackUnknown()
        {
            Assert.That(Loc.Init(Loc.English, Table), Is.True);
            Assert.That(Loc.IsEnglish, Is.True);
            Assert.That(Loc.T("설정"), Is.EqualTo("Settings"));
            Assert.That(Loc.T("표에 없음"), Is.EqualTo("표에 없음"));
        }

        [Test]
        public void Ctx_SelectsContextEntry_AndNoCtxUsesPlain()
        {
            Loc.Init(Loc.English, Table);
            Assert.That(Loc.T("열기", ctx: "폴더"), Is.EqualTo("Open folder"));
            Assert.That(Loc.T("열기"), Is.EqualTo("Open"));
            Assert.That(Loc.T("설정", ctx: "없는 문맥"), Is.EqualTo("설정"));
        }

        [Test]
        public void EmptyTranslation_FallsBackToSource()
        {
            Loc.Init(Loc.English, Table);
            Assert.That(Loc.T("빈 번역"), Is.EqualTo("빈 번역"));
        }

        [Test]
        public void F_FormatsTranslatedTemplate()
        {
            Loc.Init(Loc.English, Table);
            Assert.That(Loc.F("{0}개 남음", 3), Is.EqualTo("3 left"));
        }

        [Test]
        public void F_BrokenTranslation_UsesSourceTemplate()
        {
            Loc.Init(Loc.English, Table);
            Assert.That(Loc.F("{0}와 {1}", "a", "b"), Is.EqualTo("a와 b"));
        }

        [Test]
        public void F_BrokenSource_ReturnsTemplateWithoutThrowing()
        {
            Assert.That(Loc.F("{1}만", 1), Is.EqualTo("{1}만"));
        }

        [Test]
        public void JsonEscapes_AreDecoded()
        {
            Loc.Init(Loc.English, Table);
            Assert.That(Loc.T("따옴표 \"인용\"\n줄"), Is.EqualTo("Quote \"q\"\nline \u00e9"));
        }

        [Test]
        public void Init_Korean_IgnoresTable()
        {
            Assert.That(Loc.Init(Loc.Korean, Table), Is.True);
            Assert.That(Loc.T("설정"), Is.EqualTo("설정"));
        }

        [Test]
        public void Init_UnknownLanguage_IsKorean()
        {
            Loc.Init("ja", Table);
            Assert.That(Loc.Language, Is.EqualTo(Loc.Korean));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("{\"entries\": [")]
        [TestCase("{\"other\": []}")]
        [TestCase("[1, 2]")]
        public void Init_BadTable_FallsBackKorean_ReturnsFalse(string json)
        {
            Assert.That(Loc.Init(Loc.English, json), Is.False);
            Assert.That(Loc.IsEnglish, Is.False);
        }

        [Test]
        public void NullAndEmpty_PassThrough()
        {
            Loc.Init(Loc.English, Table);
            Assert.That(Loc.T(null), Is.Null);
            Assert.That(Loc.T(""), Is.EqualTo(""));
        }

        [Test]
        public void Table_SkipsEmptyTranslations()
        {
            Assert.That(LocTable.TryParse(Table, out var table, out var error), Is.True, error);
            Assert.That(table.Count, Is.EqualTo(6));
        }

        [Test]
        public void HasHangul_DetectsSyllablesOnly()
        {
            Assert.That(Loc.HasHangul("Settings 설정"), Is.True);
            Assert.That(Loc.HasHangul("Settings"), Is.False);
            Assert.That(Loc.HasHangul(null), Is.False);
        }
    }
}
