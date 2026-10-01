using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>
    /// 로그창 대화 경계선(C12) — log_query_result의 선택 필드 window_start_log_id(경계 log id, 그 id 다음부터가 캐릭터가 기억하는 대화).
    /// 구버전 서버는 키가 없다 — 그때는 선을 그리지 않는다.
    /// </summary>
    public class LogWindowMarkerTests
    {
        [Test]
        public void ParseWindowStart_ReadsTopLevelNumber()
        {
            Assert.AreEqual(12, LogWindowMarker.ParseWindowStart(
                "{\"op\":\"log_query_result\",\"request_id\":\"r\",\"logs\":[],\"truncated\":false,\"window_start_log_id\":12}"));
            Assert.AreEqual(7, LogWindowMarker.ParseWindowStart("{\"window_start_log_id\" : 7 ,\"logs\":[]}"));
        }

        [Test]
        public void ParseWindowStart_MissingNullZeroOrBroken_IsNoMarker()
        {
            Assert.IsNull(LogWindowMarker.ParseWindowStart("{\"op\":\"log_query_result\",\"logs\":[]}"), "구버전 서버");
            Assert.IsNull(LogWindowMarker.ParseWindowStart("{\"window_start_log_id\":null}"));
            Assert.IsNull(LogWindowMarker.ParseWindowStart("{\"window_start_log_id\":0}"), "0 = 경계 없음(처음부터 전부)");
            Assert.IsNull(LogWindowMarker.ParseWindowStart("{\"window_start_log_id\":-3}"));
            Assert.IsNull(LogWindowMarker.ParseWindowStart("{\"window_start_log_id\":\"5\"}"), "숫자가 아니면 무시");
            Assert.IsNull(LogWindowMarker.ParseWindowStart(null));
            Assert.IsNull(LogWindowMarker.ParseWindowStart(""));
        }

        [Test]
        public void ParseWindowStart_IgnoresTheKeyQuotedInsideLogText()
        {
            // 대화 본문의 큰따옴표는 \" 로 이스케이프돼 있어 진짜 키와 겹치지 않는다.
            const string json = "{\"logs\":[{\"id\":1,\"user\":\"\\\"window_start_log_id\\\": 99\"}],\"window_start_log_id\":4}";
            Assert.AreEqual(4, LogWindowMarker.ParseWindowStart(json));
        }

        [Test]
        public void MarkerIndex_IsBeforeTheFirstRowAfterTheBoundary()
        {
            var ids = new[] { 3, 4, 7, 8 };
            Assert.AreEqual(2, LogWindowMarker.MarkerIndex(ids, 4), "경계 4 → id 7 위에 선");
            Assert.AreEqual(2, LogWindowMarker.MarkerIndex(ids, 5), "사이 id가 지워졌어도 다음 행 위");
            Assert.AreEqual(4, LogWindowMarker.MarkerIndex(ids, 8), "경계 뒤로 아직 대화가 없으면 맨 아래");
        }

        [Test]
        public void MarkerIndex_NoLineWhenNothingAboveOrNoBoundary()
        {
            var ids = new[] { 10, 11 };
            Assert.AreEqual(-1, LogWindowMarker.MarkerIndex(ids, 3), "선 위에 보이는 행이 없으면 그리지 않는다");
            Assert.AreEqual(-1, LogWindowMarker.MarkerIndex(ids, null));
            Assert.AreEqual(-1, LogWindowMarker.MarkerIndex(new int[0], 5));
            Assert.AreEqual(-1, LogWindowMarker.MarkerIndex(null, 5));
        }

        [Test]
        public void MarkerText_IsNotEmpty()
        {
            Assert.IsNotEmpty(LogWindowMarker.MarkerText);
        }
    }
}
