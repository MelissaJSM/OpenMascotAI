// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/JarvisToolWait.cs
// 서버가 tool_result를 기다리는 시간 — 서버 Core/jarvis/turn.py _client_tool_wait와 같은 식(K10 검토 1). 대기열(JarvisToolRequestQueue)이 앞의 일
// (예약 루틴·긴 도구) 뒤에 오래 쌓인 요청을 실행할지 가른다. 도구 타임아웃(jarvis.tool_timeout) + 서버 위험이 confirm이면 확인 대기(jarvis.confirm_wait)
// + 왕복 여유 3초. 루틴 실행(routine action=run)은 도구 타임아웃 × 서버 ROUTINE_MAX_STEPS(10) + 확인 대기 + 3초. 값은 클라 설정(JarvisSettings)이
// chat 페이로드로 보낸 그대로다(서버는 1~300·0~300으로 자를 뿐). 서버 식이 바뀌면 여기와 테스트(JarvisToolRequestQueueTests)를 같이 고친다. 순수.
// EN: Mirrors the server's wait for a tool_result (turn.py _client_tool_wait) so queued requests the server has already given up on
//     are not executed late. Pure.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis
{
    /// <summary>서버 tool_result 대기 시간 계산(순수).</summary>
    public static class JarvisToolWait
    {
        /// <summary>서버 _ROUNDTRIP_SLACK_SEC — 클라 UI·왕복 지연 여유(초).</summary>
        public const float RoundtripSlackSec = 3f;
        /// <summary>서버 catalog.ROUTINE_MAX_STEPS — 루틴 실행(run)의 대기는 도구 타임아웃의 이 배수.</summary>
        public const int ServerRoutineMaxSteps = 10;
        /// <summary>설정이 없을 때 쓰는 서버 기본값(jarvis.tool_timeout·confirm_wait 기본 30초).</summary>
        const float DefaultToolTimeoutSec = 30f, DefaultConfirmWaitSec = 30f;

        /// <summary>서버가 이 요청의 tool_result를 기다리는 시간(초, 서버가 요청을 보낸 때부터).</summary>
        public static float ServerWaitSec(ToolRequestMsg req, JarvisSettings s)
        {
            float tool = s != null ? Clamp(s.toolTimeoutSec, 1f, 300f) : DefaultToolTimeoutSec;
            float confirm = s != null ? Clamp(s.confirmWaitSec, 0f, 300f) : DefaultConfirmWaitSec;
            if (IsRoutineRun(req)) return tool * ServerRoutineMaxSteps + confirm + RoundtripSlackSec;
            return tool + (req != null && req.risk == "confirm" ? confirm : 0f) + RoundtripSlackSec;
        }

        /// <summary>
        /// 대기열에서 waitedSec 기다린 요청을 이제 시작해도 결과가 서버 대기 안에 닿지 않는가 — 왕복 여유(3초)까지 대기열에서 써 버렸으면 참
        /// (safe 요청이면 도구 타임아웃만큼 기다린 때부터). 서버는 이미 timeout으로 넘어갔거나 곧 넘어간다.
        /// </summary>
        public static bool IsStale(ToolRequestMsg req, JarvisSettings s, float waitedSec)
            => !float.IsNaN(waitedSec) && waitedSec + RoundtripSlackSec >= ServerWaitSec(req, s);

        /// <summary>routine(action=run)인가 — 서버와 같이 action을 공백 제거·소문자로 본다.</summary>
        static bool IsRoutineRun(ToolRequestMsg req)
        {
            if (req == null || req.name != "routine") return false;
            var action = req.ParseArgs().GetString("action");
            return string.Equals((action ?? "").Trim(), "run", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>설정 정수를 서버와 같은 범위로 자른다.</summary>
        static float Clamp(int v, float lo, float hi) => Math.Max(lo, Math.Min(hi, v));
    }
}
