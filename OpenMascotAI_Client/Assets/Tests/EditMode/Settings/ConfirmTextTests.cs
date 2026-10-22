// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/ConfirmTextTests.cs
// 새로 붙이는 확인 창 문구(Settings/ConfirmText — 스펙 2026-10-16 character-app-ui §9-2, 캐릭터 앱 C5·C6): 스펙 표의 글 그대로(제목 = 하려는 일, 본문 = 바뀌거나
// 지워지는 것과 되돌릴 수 있는지, 버튼 = 동사), 해요체, 옛 이름·기술 낱말 없음. 영어 화면에서도 갈리는지는 이 파일의 작은 번역 표로 본다(번역 표 채움과 같은 글).
// EN: Copy of the new confirmations — exactly the spec table, polite informal style, no old names or tech words; English via a tiny table.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    public class ConfirmTextTests
    {
        [TearDown]
        public void ResetLanguage() => Loc.ResetForTests();

        [Test]
        public void Language_SaysTheRestart_AndVerbButtons()
        {
            // 일반 탭 언어 바꾸기 — [확인]을 눌렀을 때, 고친 언어가 지금과 다를 때만(스펙 §9-2). [취소]는 설정 창에 그대로 남는다
            Assert.That(ConfirmText.LanguageTitle, Is.EqualTo("언어 바꾸기"));
            Assert.That(ConfirmText.Language, Is.EqualTo("언어를 바꾸면 앱이 다시 시작돼요. 지금 저장하고 다시 시작할까요?"));
            Assert.That(ConfirmText.LanguageOk, Is.EqualTo("저장하고 다시 시작"));
            Assert.That(ConfirmText.Cancel, Is.EqualTo("취소"));
        }

        [Test]
        public void Language_English()
        {
            const string table = "{\"entries\":["
                + "{\"ko\":\"언어 바꾸기\",\"en\":\"Change language\",\"ctx\":\"\"},"
                + "{\"ko\":\"언어를 바꾸면 앱이 다시 시작돼요. 지금 저장하고 다시 시작할까요?\",\"en\":\"Changing the language restarts the app. Save and restart now?\",\"ctx\":\"\"},"
                + "{\"ko\":\"저장하고 다시 시작\",\"en\":\"Save and restart\",\"ctx\":\"\"},"
                + "{\"ko\":\"취소\",\"en\":\"Cancel\",\"ctx\":\"\"}]}";
            Assert.That(Loc.Init(Loc.English, table), Is.True);
            Assert.That(ConfirmText.LanguageTitle, Is.EqualTo("Change language"));
            Assert.That(ConfirmText.Language, Is.EqualTo("Changing the language restarts the app. Save and restart now?"));
            Assert.That(ConfirmText.LanguageOk, Is.EqualTo("Save and restart"));
            Assert.That(ConfirmText.Cancel, Is.EqualTo("Cancel"));
        }
    }
}
