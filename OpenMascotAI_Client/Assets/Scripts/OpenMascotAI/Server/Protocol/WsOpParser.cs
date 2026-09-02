using System;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>
    /// WS 수신 JSON을 JsonUtility로 파싱하기 전에 문자열 필드 하나만 경량 추출합니다.
    /// (수신 스레드에서 op 분기·request_id 상관용 — 없으면 null)
    /// 엄밀한 JSON 파싱이 아니라 키의 "첫 출현" 기준 IndexOf 스캔이다 — 서버가 op/request_id를
    /// 최상위에 두고 같은 키가 문자열 값 안에 먼저 나오지 않는다는 전제(현 프로토콜)에서만 정확하다.
    /// </summary>
    public static class WsOpParser
    {
        /// <summary>최상위 "op" 문자열 값. 없으면 null.</summary>
        public static string QuickOp(string json) => QuickString(json, "\"op\"");

        /// <summary>최상위 "request_id" 문자열 값. 없으면 null. (QuickOp과 동일 기법)</summary>
        public static string QuickRequestId(string json) => QuickString(json, "\"request_id\"");

        /// <summary>최상위 "req_id" 문자열 값(채팅 대기 회계 에코, 스펙 2026-09-02 §3). 없으면 null.</summary>
        public static string QuickReqId(string json) => QuickString(json, "\"req_id\"");

        private static string QuickString(string json, string key)
        {
            int i = json.IndexOf(key, StringComparison.Ordinal);
            if (i < 0) return null;
            int c = json.IndexOf(':', i + key.Length);
            if (c < 0) return null;
            int q1 = json.IndexOf('"', c + 1);
            if (q1 < 0) return null;
            int q2 = json.IndexOf('"', q1 + 1);
            if (q2 < 0) return null;
            return json.Substring(q1 + 1, q2 - q1 - 1);
        }
    }
}
