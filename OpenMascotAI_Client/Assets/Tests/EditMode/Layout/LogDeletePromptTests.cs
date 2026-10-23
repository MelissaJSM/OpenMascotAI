using NUnit.Framework;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>로그 삭제 확인 카드(C5) — 전체 삭제와 한 건 삭제가 같은 카드를 쓰고, 둘 다 함께 지워지는 기억을 알린다.</summary>
    public class LogDeletePromptTests
    {
        [Test]
        public void Messages_WarnAboutExtractedMemories()
        {
            StringAssert.Contains("뽑아낸 기억도 함께 지워지고 되돌릴 수 없어요", LogDeletePrompt.AllMessage);
            StringAssert.Contains("직접 적은 기억은 남아요", LogDeletePrompt.AllMessage);
            StringAssert.Contains("여기서 뽑아낸 기억도 함께 지워", LogDeletePrompt.OneMessage);
        }

        [Test]
        public void Messages_UsePoliteStyle_AndTheChatHistoryName()
        {
            // 대화 기록 창 삭제 확인 셋 — 해요체(캐릭터 앱 C7, 공통 §5-4 — 옛 "…없습니다"), 창 이름은 '대화 기록'(옛 '채팅 기록')
            Assert.That(LogDeletePrompt.AllMessage, Does.StartWith("대화 기록을 모두 지울까요?"));
            foreach (var m in new[] { LogDeletePrompt.AllMessage, LogDeletePrompt.OneMessage, LogDeletePrompt.SessionMessage })
            {
                StringAssert.DoesNotContain("니다", m);
                StringAssert.DoesNotContain("채팅", m);
            }
        }

        [Test]
        public void Title_IsTheButtonOrMenuThatOpenedTheCard()
        {
            // 카드 머리 = 그 카드를 연 버튼·메뉴 이름(캐릭터 앱 C9 — 옛 머리는 알림 팝업 프리팹의 '알림')
            Assert.That((LogDeletePrompt.AllTitle, LogDeletePrompt.OneTitle, LogDeletePrompt.SessionTitle), Is.EqualTo(("전체 삭제", "대화 한 건 삭제", "이 대화 삭제")));
            var p = new LogDeletePrompt();
            p.BeginAll();
            Assert.AreEqual(LogDeletePrompt.AllTitle, p.Title);
            p.BeginOne(3);
            Assert.AreEqual(LogDeletePrompt.OneTitle, p.Title);
            p.BeginSession(9);
            Assert.AreEqual(LogDeletePrompt.SessionTitle, p.Title);
            p.Answer(false);
            Assert.AreEqual(LogDeletePrompt.AllTitle, p.Title, "답한 뒤에는 전체 삭제 카드");
        }

        [Test]
        public void OneAndSession_SayWhatIsDeleted()
        {
            // 한 건 = 로그 한 줄, 세션 = 그 대화의 모든 말 — 카드 머리와 글로 가른다(캐릭터 앱 C9 — C7·C8 검토 후속 I-4). 한 건 글에 '내 말'을 넣지 않는다 —
            // 캐릭터가 먼저 건 말 행에는 내 말이 없다(캐릭터 앱 C10 — C9 검토 후속: 옛 글 '이 대화 한 건(내 말과 그 답)을 지울까요?')
            StringAssert.StartsWith("이 대화 한 건을 지울까요?", LogDeletePrompt.OneMessage);
            StringAssert.DoesNotContain("내 말", LogDeletePrompt.OneMessage);
            StringAssert.Contains("이 대화의 모든 말", LogDeletePrompt.SessionMessage);
            StringAssert.DoesNotContain("목록에서", LogDeletePrompt.SessionMessage, "영구 삭제를 가볍게 들리게 하지 않는다");
            Assert.That(LogDeletePrompt.OneMessage.Split('\n')[0], Is.Not.EqualTo(LogDeletePrompt.SessionMessage.Split('\n')[0]));
        }

        [Test]
        public void BeginAll_ThenConfirm_DeletesAll()
        {
            var p = new LogDeletePrompt();
            p.BeginAll();
            Assert.IsFalse(p.IsSingle);
            Assert.AreEqual(LogDeletePrompt.AllMessage, p.Message);
            Assert.AreEqual(LogDeleteAction.DeleteAll, p.Answer(true));
        }

        [Test]
        public void BeginOne_ThenConfirm_DeletesThatOne_Once()
        {
            var p = new LogDeletePrompt();
            Assert.IsTrue(p.BeginOne(42));
            Assert.IsTrue(p.IsSingle);
            Assert.AreEqual(42, p.PendingId);
            Assert.AreEqual(LogDeletePrompt.OneMessage, p.Message);
            Assert.AreEqual(LogDeleteAction.DeleteOne, p.Answer(true));
            Assert.AreEqual(42, p.LastAnsweredId);
            // 답한 뒤에는 다시 전체 삭제 모드 — 같은 카드를 툴바 [전체 삭제]로 열면 전체 문구여야 한다.
            Assert.IsFalse(p.IsSingle);
            Assert.AreEqual(LogDeletePrompt.AllMessage, p.Message);
        }

        [Test]
        public void Cancel_DoesNothing_AndResetsToAll()
        {
            var p = new LogDeletePrompt();
            p.BeginOne(7);
            Assert.AreEqual(LogDeleteAction.None, p.Answer(false));
            Assert.IsFalse(p.IsSingle);
            p.BeginOne(8);
            p.Reset();   // ✕·창 닫기
            Assert.IsFalse(p.IsSingle);
            Assert.AreEqual(LogDeleteAction.DeleteAll, p.Answer(true), "Reset 뒤 같은 카드는 전체 삭제 카드다");
        }

        [Test]
        public void BeginOne_RejectsInvalidId()
        {
            var p = new LogDeletePrompt();
            Assert.IsFalse(p.BeginOne(0));
            Assert.IsFalse(p.BeginOne(-3));
            Assert.IsFalse(p.IsSingle);
        }

        [Test]
        public void BeginAll_AfterBeginOne_SwitchesToAll()
        {
            var p = new LogDeletePrompt();
            p.BeginOne(5);
            p.BeginAll();
            Assert.IsFalse(p.IsSingle);
            Assert.AreEqual(LogDeleteAction.DeleteAll, p.Answer(true));
        }

        [Test]
        public void BeginSession_ThenConfirm_DeletesThatSession_Once()
        {
            // 로그 창 왼쪽 목록의 우클릭 '이 대화 삭제'(스펙 2026-10-08 §6-2) — 같은 카드의 세 번째 모드.
            var p = new LogDeletePrompt();
            Assert.IsTrue(p.BeginSession(7));
            Assert.IsTrue(p.IsSession);
            Assert.IsFalse(p.IsSingle);
            Assert.AreEqual(7, p.PendingSessionId);
            Assert.AreEqual(LogDeletePrompt.SessionMessage, p.Message);
            Assert.AreEqual(LogDeleteAction.DeleteSession, p.Answer(true));
            Assert.AreEqual(7, p.LastAnsweredSessionId);
            Assert.AreEqual(0, p.LastAnsweredId, "세션 답은 로그 id(LastAnsweredId)를 건드리지 않는다");
            Assert.IsFalse(p.IsSession);
            Assert.AreEqual(LogDeletePrompt.AllMessage, p.Message, "답한 뒤에는 전체 삭제 모드");
        }

        [Test]
        public void BeginSession_RejectsInvalidId_AndCancelResets()
        {
            var p = new LogDeletePrompt();
            Assert.IsFalse(p.BeginSession(0));
            Assert.IsFalse(p.IsSession);
            p.BeginSession(3);
            Assert.AreEqual(LogDeleteAction.None, p.Answer(false));
            Assert.IsFalse(p.IsSession);
        }

        [Test]
        public void Modes_AreExclusive()
        {
            var p = new LogDeletePrompt();
            p.BeginOne(5);
            p.BeginSession(2);
            Assert.IsFalse(p.IsSingle);
            Assert.AreEqual(0, p.PendingId);
            p.BeginAll();
            Assert.IsFalse(p.IsSession);
            Assert.AreEqual(LogDeleteAction.DeleteAll, p.Answer(true));
        }

        [Test]
        public void SessionMessage_WarnsAboutExtractedMemories()
        {
            StringAssert.Contains("뽑아낸 기억", LogDeletePrompt.SessionMessage);
            Assert.AreNotEqual(LogDeletePrompt.OneMessage, LogDeletePrompt.SessionMessage);
        }

        [Test]
        public void AllFailedLine_SaysWhatHappened_TheLikelyCauses_AndWhereToLook()
        {
            // 전체 삭제 실패 — 말풍선 대사만 있던 것에 창 안 한 줄(스펙 2026-10-16 character-app-ui §5-2·§9-4, 캐릭터 앱 C6). 관리 패널 탭 이름은 부르는 쪽이 넘긴다
            Assert.AreEqual("대화 기록을 지우지 못했어요. 연결이 끊겼거나, 자동 백업이 켜져 있는데 지우기 전 백업을 만들지 못했을 수 있어요(그때는 지우지 않아요). "
                            + "관리 패널 '데이터' 탭에서 확인해 주세요.", LogDeletePrompt.AllFailedLine("데이터"));
            StringAssert.DoesNotContain("로그", LogDeletePrompt.AllFailedLine("데이터"), "창 이름은 '대화 기록'");
        }
    }
}
