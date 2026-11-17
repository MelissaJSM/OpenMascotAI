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
        public void PendingHint_SaysBusyWhileCharacterIsAnswering()
        {
            // 점검 2026-11-17 K-2 — 답을 만드는 중에 창을 열면 서버가 턴 뒤에야 답한다: 기다리는 동안 그 까닭을 보인다.
            Assert.AreEqual(LogLiveView.HintWaitingServer, LogLiveView.PendingHint(serverConnected: false, serverBusy: false));
            Assert.AreEqual(LogLiveView.HintWaitingServer, LogLiveView.PendingHint(serverConnected: false, serverBusy: true), "끊겨 있으면 연결 대기가 먼저");
            Assert.AreEqual(LogLiveView.HintServerBusy, LogLiveView.PendingHint(serverConnected: true, serverBusy: true));
            Assert.IsNull(LogLiveView.PendingHint(serverConnected: true, serverBusy: false), "한가하면 응답 전에는 비워 둔다(깜빡임 방지)");
        }

        [Test]
        public void TimedOutHint_NeverSaysNoLogs()
        {
            // K-2 — 시간 초과는 "저장된 대화가 없어요"가 아니다(전에는 10초 뒤 그렇게 보였다).
            Assert.AreEqual(LogLiveView.HintServerBusy, LogLiveView.TimedOutHint(serverConnected: true, serverBusy: true));
            Assert.AreEqual(LogLiveView.HintLoadFailed, LogLiveView.TimedOutHint(serverConnected: true, serverBusy: false));
            Assert.AreEqual(LogLiveView.HintWaitingServer, LogLiveView.TimedOutHint(serverConnected: false, serverBusy: true));
            foreach (var busy in new[] { true, false })
                foreach (var connected in new[] { true, false })
                    Assert.AreNotEqual(LogLiveView.HintNoLogs, LogLiveView.TimedOutHint(connected, busy));
            CollectionAssert.AllItemsAreUnique(new[]
            {
                LogLiveView.HintNoLogs, LogLiveView.HintTruncated, LogLiveView.HintWaitingServer, LogLiveView.HintServerBusy, LogLiveView.HintLoadFailed,
            });
            foreach (var hint in new[] { LogLiveView.HintServerBusy, LogLiveView.HintLoadFailed })
                StringAssert.DoesNotContain("니다", hint);
        }

        [Test]
        public void ReloadAfterBusy_OnlyWhenWaitingConnectedAndIdle()
        {
            // K-2 — 답이 끝나면 창이 스스로 다시 읽는다. 기다리지 않았거나, 끊겼거나, 아직 답하는 중이면 읽지 않는다.
            Assert.IsTrue(LogLiveView.ShouldReloadAfterBusy(waitingForIdle: true, serverConnected: true, serverBusy: false));
            Assert.IsFalse(LogLiveView.ShouldReloadAfterBusy(waitingForIdle: true, serverConnected: true, serverBusy: true));
            Assert.IsFalse(LogLiveView.ShouldReloadAfterBusy(waitingForIdle: true, serverConnected: false, serverBusy: false), "끊긴 동안은 재연결이 다시 읽는다");
            Assert.IsFalse(LogLiveView.ShouldReloadAfterBusy(waitingForIdle: false, serverConnected: true, serverBusy: false));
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
