// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/WsOpParser.cs
// WS 수신 프레임에서 최상위 "op"·"request_id"·"req_id" 문자열만 IndexOf로 빠르게 뽑는 헬퍼 — ServerClient의 HandleIncoming(op 분기)·
// ResolvePending(로그 RPC 상관)·error 처리가 수신 루프에서 JsonUtility 전체 파싱 전에 부른다. 상태 없음·스레드 안전. 순수 C#.
// EN: Cheap IndexOf-based extraction of the top-level op / request_id / req_id strings from an incoming WS frame,
//     used on the receive loop before full JsonUtility parsing. Stateless, thread-safe, unit-tested.
// ──────────────────────────────────────────────────────────────────────────────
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

        /// <summary>key(따옴표 포함)가 처음 나오는 곳 뒤의 ':' 다음 첫 "…" 문자열을 돌려준다. 이스케이프·비문자열 값은 고려하지 않는다.</summary>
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
