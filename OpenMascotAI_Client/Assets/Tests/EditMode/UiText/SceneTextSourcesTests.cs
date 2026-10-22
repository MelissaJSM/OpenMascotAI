// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/UiText/SceneTextSourcesTests.cs
// 씬에 구운 자리 글과 런타임이 같은 자리에 다시 쓰는 글이 같은 원문인지(캐릭터 앱 C4c·C4d, 스펙 2026-10-16 character-app-ui §2-5·§3-5·§3-8) — 씬 글자 표
// (Settings/SettingsLayoutSpec)는 순수 어셈블리 Settings에 있어 다른 어셈블리의 상수를 부를 수 없다. 그래서 같은 글을 두 곳에 적고 여기서 맞춘다(한국어 원문 —
// 번역 키가 같으면 영어도 같다). 이 테스트 어셈블리는 Settings·Server.Protocol·Intro·Layout을 함께 참조한다. 옛 베이커(재실행 금지)가 대조하는 상수와 씬 글자 표의 새 글도
// 같은 원문이어야 한다(캐릭터 앱 C7 — 대화 기록 [전체 삭제] 확인·쓰지 않는 옛 새 대화 카드).
// EN: The baked placeholder text and the runtime text written over it must be the same source string (the scene table cannot
//     reference the other pure assemblies, so both keep the literal and this test pins them together).
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;
using OpenMascotAI.Intro;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Server.Protocol;
using OpenMascotAI.Settings;

namespace OpenMascotAI.UiText.Tests
{
    public class SceneTextSourcesTests
    {
        [SetUp]
        public void SetUp() => Loc.ResetForTests();   // 한국어 원문끼리 견준다

        [Test]
        public void BakedPlaceholders_MatchTheRuntimeText()
        {
            Assert.That(SettingsLayoutSpec.AccessCodeHint, Is.EqualTo(AccessTokenRules.DefaultHint), "접속 코드 안내 — AccessTokenRow가 늘 다시 쓴다");
            Assert.That(SettingsLayoutSpec.StatusCheckingText, Is.EqualTo(ServerCauseModel.CheckingLine), "상태 줄 첫 글 — ServerClient가 기동 때 쓴다");
            Assert.That(SettingsLayoutSpec.GpuWaitingText, Is.EqualTo(GpuCardFormat.WaitingForServer), "그래픽카드 카드 기다림 글 — SaveController가 다시 쓴다");
            Assert.That(SettingsLayoutSpec.NotesButtonLabel, Is.EqualTo(UpdateFlowModel.NotesLabel), "[바뀐 점 보기 ↗] — 업데이트 탭(씬)과 업데이트 창(코드)이 같은 이름");
        }

        [Test]
        public void BakedCopy_MatchesTheConstantsTheOldBakersCheck()
        {
            Assert.That(SettingsLayoutSpec.ChatHistoryDeleteAllText, Is.EqualTo(LogDeletePrompt.AllMessage),
                "대화 기록 [전체 삭제] 확인 — 씬 카드 글(옛 LogDeleteConfirmBaker가 대조)과 런타임 글");
            Assert.That(SettingsLayoutSpec.NewConversationCardBody, Is.EqualTo(NewConversationRequest.ConfirmBody),
                "쓰지 않는 옛 새 대화 카드 — 씬 글(옛 ServerFeatureUiBaker·NewConversationCardBaker가 대조)과 상수");
        }

        [Test]
        public void PanelScreenNames_InTheAccessCodeHint_FollowPanelScreens()
        {
            // 접속 코드 안내의 관리 패널 화면 이름은 PanelScreens.Devices와 같은 말(Server.Protocol은 Intro를 참조하지 않아 글로 둔다)
            StringAssert.Contains("'" + PanelScreens.Devices + "'", AccessTokenRules.DefaultHint);
        }
    }
}
