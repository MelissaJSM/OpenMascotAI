// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Layout/UiTextDumpModelTests.cs
// 화면 글 모음(UiTextDumpModel, 스펙 2026-10-16 character-app-ui §10-1) — 검사기 입력 꼴, 같은 글 한 번, 빈 글·서식 태그 걷기, 분류 누락 줄, JSON 이스케이프.
// EN: The on-screen text collector — checker input shape, dedupe, tag stripping, unclassified rows and JSON escaping.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;

namespace OpenMascotAI.Layout.Tests
{
    public class UiTextDumpModelTests
    {
        [Test]
        public void Add_DedupesPerLangAndPlace_AndDropsBlanks()
        {
            var m = new UiTextDumpModel();
            Assert.That(m.Add("ko", "settings/Menu", "캐릭터"), Is.True);
            Assert.That(m.Add("ko", "settings/Menu", " 캐릭터 "), Is.False, "앞뒤 공백만 다르면 같은 글");
            Assert.That(m.Add("en", "settings/Menu", "캐릭터"), Is.True, "언어가 다르면 따로");
            Assert.That(m.Add("ko", "log", "캐릭터"), Is.True, "자리가 다르면 따로");
            Assert.That(m.Add("ko", "log", "   "), Is.False);
            Assert.That(m.Add("ko", "log", null), Is.False);
            Assert.That(m.Count, Is.EqualTo(3));
        }

        [Test]
        public void StripTags_RemovesRichText()
        {
            Assert.That(UiTextDumpModel.StripTags("<b>서버가 꺼져 있어요</b>\n<color=#888>할 일</color>"), Is.EqualTo("서버가 꺼져 있어요\n할 일"));
            Assert.That(UiTextDumpModel.StripTags(null), Is.EqualTo(""));
        }

        [Test]
        public void ToJson_IsTheCheckerInputShape()
        {
            var m = new UiTextDumpModel();
            m.Add("ko", "tray", "설정");
            m.AddUnclassified("ko", "settings/Jarvis", "Card/Toggle_새 줄");
            m.AddUnclassified("ko", "settings/Jarvis", "Card/Toggle_새 줄");   // 같은 줄은 한 번
            Assert.That(m.ToJson(), Is.EqualTo(
                "[\n" +
                "  {\"lang\": \"ko\", \"where\": \"tray\", \"text\": \"설정\"},\n" +
                "  {\"lang\": \"ko\", \"where\": \"settings/Jarvis\", \"text\": \"\", \"unclassified\": \"Card/Toggle_새 줄\"}\n" +
                "]\n"));
        }

        [Test]
        public void AddOverflow_RecordsPathAndText_Once()
        {
            // 칸을 넘친 글(캐릭터 앱 C7·C8 — 한글 줄바꿈 규칙 전후 비교): 글은 비우고 "경로 | 글", 같은 자리·경로는 한 번
            var m = new UiTextDumpModel();
            Assert.That(m.AddOverflow("ko", "settings/Etc", "DoNotDisturbCard/DndHint", "<b>리얼톡</b> 쉬어요\n둘째 줄"), Is.True);
            Assert.That(m.AddOverflow("ko", "settings/Etc", "DoNotDisturbCard/DndHint", "다른 글"), Is.False);
            Assert.That(m.AddOverflow("ko", "settings/Etc", "", "글"), Is.False, "경로가 없으면 넣지 않는다");
            Assert.That(m.ToJson(), Is.EqualTo(
                "[\n" +
                "  {\"lang\": \"ko\", \"where\": \"settings/Etc\", \"text\": \"\", \"overflow\": \"DoNotDisturbCard/DndHint | 리얼톡 쉬어요⏎둘째 줄\"}\n" +
                "]\n"));
        }

        [Test]
        public void ToJson_EscapesQuotesBackslashesAndControls()
        {
            var m = new UiTextDumpModel();
            m.Add("en", "x", "say \"hi\"\\path\nnext\ttab" + (char)1);
            var json = m.ToJson();
            StringAssert.Contains("say \\\"hi\\\"\\\\path\\nnext\\ttab", json);
            StringAssert.Contains("\\" + "u0001", json);
            Assert.That(new UiTextDumpModel().ToJson(), Is.EqualTo("[\n]\n"), "빈 모음");
        }
    }
}
