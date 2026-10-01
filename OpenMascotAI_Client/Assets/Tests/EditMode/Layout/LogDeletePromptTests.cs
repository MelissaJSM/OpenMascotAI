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
            StringAssert.Contains("추출한 기억도 함께 지워지며 되돌릴 수 없습니다", LogDeletePrompt.AllMessage);
            StringAssert.Contains("직접 적은 기억은 남습니다", LogDeletePrompt.AllMessage);
            StringAssert.Contains("이 대화에서 추출한 기억도 함께 지워", LogDeletePrompt.OneMessage);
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
    }
}
