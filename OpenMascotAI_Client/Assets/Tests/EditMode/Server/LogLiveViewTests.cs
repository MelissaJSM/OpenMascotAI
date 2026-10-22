using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>
    /// 로그창 실시간 갱신(2026-09-11) 순수 판정 — 빈 상태 안내 문구·log_added 중복 편입 여부.
    /// LogController는 MonoBehaviour라 여기서 판정만 떼어 검증한다.
    /// </summary>
    public class LogLiveViewTests
    {
        [Test]
        public void EmptyHintSaysWaitingWhenServerIsNotConnected()
        {
            // 빈 목록이 "로그 없음"인지 "서버 없음"인지 화면에서 구분돼야 한다(제보 원인).
            Assert.AreEqual(LogLiveView.HintWaitingServer, LogLiveView.EmptyHint(serverConnected: false, rowCount: 0));
        }

        [Test]
        public void EmptyHintSaysNoLogsWhenConnectedAndEmpty()
        {
            Assert.AreEqual(LogLiveView.HintNoLogs, LogLiveView.EmptyHint(serverConnected: true, rowCount: 0));
        }

        [Test]
        public void NoHintWhileRowsAreShown()
        {
            Assert.IsNull(LogLiveView.EmptyHint(serverConnected: true, rowCount: 3));
            Assert.IsNull(LogLiveView.EmptyHint(serverConnected: false, rowCount: 3));   // 끊겨도 받아둔 행은 남긴다
        }

        [Test]
        public void AppendsUnknownPositiveId()
        {
            Assert.IsTrue(LogLiveView.ShouldAppend(new[] { 1, 2 }, 3));
            Assert.IsTrue(LogLiveView.ShouldAppend(new int[0], 1));
        }

        [Test]
        public void SkipsIdAlreadyShown()
        {
            // 재연결 재조회와 log_added 푸시가 겹쳐도 같은 행이 두 번 붙지 않는다.
            Assert.IsFalse(LogLiveView.ShouldAppend(new[] { 1, 2 }, 2));
        }

        [Test]
        public void SkipsInvalidId()
        {
            // JsonUtility는 누락 필드를 0으로 채운다 — id 없는 푸시는 무시.
            Assert.IsFalse(LogLiveView.ShouldAppend(new int[0], 0));
            Assert.IsFalse(LogLiveView.ShouldAppend(new int[0], -1));
        }

        [Test]
        public void Hints_UsePoliteStyle()
        {
            // 대화 기록 창 안내 — 해요체(캐릭터 앱 C7, 공통 §5-4 — 옛 "…없습니다."·"…표시합니다")
            Assert.AreEqual("저장된 대화가 없어요.", LogLiveView.HintNoLogs);
            Assert.AreEqual("최근 2000건만 보여요", LogLiveView.HintTruncated);
            foreach (var hint in new[] { LogLiveView.HintNoLogs, LogLiveView.HintTruncated, LogLiveView.HintWaitingServer })
                StringAssert.DoesNotContain("니다", hint);
        }

        [Test]
        public void HintTruncatedIsDistinctNonEmptyText()
        {
            // 서버 truncated 필드 반영(2026-09-17 리뷰 후속) — 다른 안내 문구와 겹치지 않는 별도 텍스트.
            Assert.IsFalse(string.IsNullOrEmpty(LogLiveView.HintTruncated));
            Assert.AreNotEqual(LogLiveView.HintNoLogs, LogLiveView.HintTruncated);
            Assert.AreNotEqual(LogLiveView.HintWaitingServer, LogLiveView.HintTruncated);
        }

        [Test]
        public void SessionFilter_SkipsOtherSession_WhenBothKnown()
        {
            // 보고 있는 세션과 다른 세션의 푸시(웹에서 전환한 뒤 온 선톡 등)는 붙이지 않는다(스펙 2026-10-08 §6-2).
            Assert.IsFalse(LogLiveView.ShouldAppend(new int[0], 9, sessionId: 2, currentSessionId: 1));
            Assert.IsTrue(LogLiveView.ShouldAppend(new int[0], 9, sessionId: 1, currentSessionId: 1));
        }

        [Test]
        public void SessionFilter_IsIgnored_WhenEitherSideIsUnknown()
        {
            // 구버전 서버(session_id 없음 → 0)나 세션을 아직 모르는 창(0)은 예전 규칙 그대로.
            Assert.IsTrue(LogLiveView.ShouldAppend(new int[0], 9, sessionId: 0, currentSessionId: 1));
            Assert.IsTrue(LogLiveView.ShouldAppend(new int[0], 9, sessionId: 2, currentSessionId: 0));
        }

        [Test]
        public void SessionFilter_StillDedupes_AndRejectsInvalidId()
        {
            Assert.IsFalse(LogLiveView.ShouldAppend(new[] { 9 }, 9, sessionId: 1, currentSessionId: 1));
            Assert.IsFalse(LogLiveView.ShouldAppend(new int[0], 0, sessionId: 1, currentSessionId: 1));
        }
    }
}
