// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Layout/ChatSpeakerNameTests.cs
// 대화 기록 창 어시스턴트 이름(Layout/ChatSpeakerName, 스펙 2026-10-16 character-app-ui §5-5 — 캐릭터 앱 C4a) — 비었거나 기본 이름이면 기본 이름(영어 화면은
// 번역 "Lucia Valentine"), 그 밖의 이름은 사용자 데이터라 그대로.
// EN: Assistant display name — the default name is translated, other names are shown as given.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout.Tests
{
    public class ChatSpeakerNameTests
    {
        [TearDown]
        public void TearDown() => Loc.ResetForTests();

        [Test]
        public void EmptyOrDefaultName_ShowsTheDefaultName()
        {
            Assert.That(ChatSpeakerName.Assistant(null), Is.EqualTo("루시아 발렌타인"));
            Assert.That(ChatSpeakerName.Assistant("   "), Is.EqualTo("루시아 발렌타인"));
            Assert.That(ChatSpeakerName.Assistant(" 루시아 발렌타인 "), Is.EqualTo("루시아 발렌타인"));
        }

        [Test]
        public void OtherNames_AreUserData_ShownAsGiven()
        {
            Assert.That(ChatSpeakerName.Assistant(" 히요리 "), Is.EqualTo("히요리"));
        }

        [Test]
        public void EnglishScreen_TranslatesOnlyTheDefaultName()
        {
            Assert.That(Loc.Init(Loc.English, "{\"entries\":[{\"ko\":\"루시아 발렌타인\",\"en\":\"Lucia Valentine\",\"ctx\":\"\"}]}"), Is.True);   // loc-ignore — 테스트 표
            Assert.That(ChatSpeakerName.Assistant(""), Is.EqualTo("Lucia Valentine"));
            Assert.That(ChatSpeakerName.Assistant("루시아 발렌타인"), Is.EqualTo("Lucia Valentine"), "서버가 기본 이름을 그대로 준 경우");
            Assert.That(ChatSpeakerName.Assistant("히요리"), Is.EqualTo("히요리"));
        }
    }
}
