// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/JarvisProtocol.cs
// 서버↔클라 자비스 와이어 DTO(JsonUtility 직렬화, 필드명 = JSON 키): tool_request/status 수신, tool_result 송신,
// chat 요청의 jarvis 객체(허용·확인 토글, 루틴·별칭 이름, 예약 루틴 정의 routine_defs — S9 F20). ServerClient.Protocol/ServerClient.Jarvis가
// 읽고 쓰며, 서버 Core/jarvis와 키가 1:1이다(routine_defs는 Core/jarvis/routine_schedule이 읽는다).
// EN: Wire DTOs for the Jarvis protocol (field names are the JSON keys): incoming tool_request/status,
//     outgoing tool_result, and the `jarvis` block of a chat request. Used by ServerClient; mirrors Core/jarvis.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis
{
    /// <summary>서버 → 클라 `tool_request` (스펙 §3, 최상위 평면 객체). args는 JsonUtility가 못 읽는 자유 형식이라 args_json 문자열로 온다.</summary>
    [Serializable]
    public class ToolRequestMsg
    {
        /// <summary>항상 "tool_request".</summary>
        public string op;
        /// <summary>서버가 준 호출 id — tool_result에 그대로 되돌려 짝을 맞춘다.</summary>
        public string call_id;
        /// <summary>도구 이름(레지스트리 키).</summary>
        public string name;
        /// <summary>인자 객체의 JSON 텍스트(ParseArgs로 푼다).</summary>
        public string args_json;
        /// <summary>서버 쪽 위험 판정 — 클라 RiskGroup이 null일 때만 참고한다(클라 설정이 최종).</summary>
        public string risk;     // "safe" | "confirm"
        /// <summary>실행 전에 캐릭터가 말할 한마디(선택) — ServerClient.Jarvis가 PanelManager.ResponseTextProcess로 내보낸다.</summary>
        public string say;      // 선택 — 실행 전 캐릭터 한마디
        /// <summary>이 도구 요청이 속한 chat 턴의 식별자(서버 S7 묶음이 싣는다) — 클라가 대기 중인 턴에 대조한다(부록 S14). 구 서버는 빈 값.</summary>
        public string req_id;

        /// <summary>args_json을 ToolArgs로. 비었거나 객체가 아니면 빈 인자(예외 없음).</summary>
        public ToolArgs ParseArgs()
        {
            if (!string.IsNullOrEmpty(args_json) && JarvisJson.TryParseObject(args_json, out var o)) return new ToolArgs(o);
            return new ToolArgs(new Dictionary<string, object>());
        }
    }

    /// <summary>서버 → 클라 `status` (stage == "tool_running" 등). req_id는 어느 턴의 진행 신호인지(서버 S7, 부록 S14) — 구 서버는 빈 값.</summary>
    [Serializable]
    public class StatusMsg { public string op; public string stage; public string req_id; }

    /// <summary>클라 → 서버 `tool_result` data(Packet&lt;T&gt;.data로 감싸 보낸다).</summary>
    [Serializable]
    public class ToolResultPayload
    {
        /// <summary>output 상한(자) — 모델 컨텍스트를 아끼려 여기서 자른다(서버 예산과 맞춤).</summary>
        public const int MaxOutputChars = 2000;
        /// <summary>tool_request.call_id 그대로.</summary>
        public string call_id;
        /// <summary>성공 여부.</summary>
        public bool ok;
        /// <summary>모델이 읽을 출력(실패 시에는 상세 설명). 항상 빈 문자열 이상.</summary>
        public string output;
        /// <summary>실패 코드(denied_by_user, confirm_timeout, timeout, not_supported …). 성공이면 "".</summary>
        public string error;

        /// <summary>성공 결과 — output을 상한에서 자른다.</summary>
        public static ToolResultPayload Success(string callId, string output)
            => new ToolResultPayload { call_id = callId, ok = true, output = Truncate(output) ?? "", error = "" };

        /// <summary>실패 결과 — error가 null이면 "error".</summary>
        public static ToolResultPayload Failure(string callId, string error, string output = null)
            => new ToolResultPayload { call_id = callId, ok = false, output = Truncate(output) ?? "", error = error ?? "error" };

        /// <summary>MaxOutputChars를 넘으면 마지막 글자를 "…"로 바꿔 상한 안에 맞춘다. null은 null.</summary>
        public static string Truncate(string s)
        {
            if (s == null) return null;
            return s.Length <= MaxOutputChars ? s : s.Substring(0, MaxOutputChars - 1) + "…";
        }
    }

    /// <summary>예약 루틴 정의의 단계 하나 — 도구 이름과 인자 JSON 문자열(서버가 json.loads로 읽는다, 빈 글이면 인자 없음).</summary>
    [Serializable]
    public class RoutineStepWire
    {
        /// <summary>도구 이름(카탈로그 철자).</summary>
        public string tool;
        /// <summary>인자 객체의 JSON 텍스트(JarvisJson.Write).</summary>
        public string args_json;
    }

    /// <summary>
    /// 예약 루틴 정의 하나(보고서 F20) — chat 페이로드 jarvis.routine_defs의 원소. 서버 routine_schedule이 알람·리마인더의 routine 인자를
    /// 이 정의로 판정한다(서버 risk_for OR 이 needs_confirm — 하나라도 확인이면 예약 거부). 만드는 곳은 JarvisRoutineDefs.Build.
    /// </summary>
    [Serializable]
    public class RoutineDefWire
    {
        /// <summary>저장된 루틴 이름.</summary>
        public string name;
        /// <summary>실행 순서대로의 단계(상한 JarvisRoutineDefs.MaxSteps까지만 싣는다).</summary>
        public RoutineStepWire[] steps;
        /// <summary>클라 판정 — 단계 중 하나라도 확인이 필요한가(RoutineTools.NeedsConfirm, 실행 경로와 같은 사전 판정).</summary>
        public bool needs_confirm;
    }

    /// <summary>`chat` 요청의 `jarvis` 객체 — 서버 jarvis_tools.build_tools/risk_for가 읽는 평면 키(스펙 §3). JarvisSettings와 1:1.</summary>
    [Serializable]
    public class JarvisChatPayload
    {
        /// <summary>자비스 모드 ON — false면 서버가 도구를 아예 붙이지 않는다.</summary>
        public bool enabled;
        /// <summary>위험 그룹별 확인 토글 — 서버 risk_for가 tool_request.risk를 정할 때 본다.</summary>
        public bool confirm_master, confirm_powershell, confirm_power, confirm_recycle, confirm_force_kill, confirm_file_overwrite, confirm_input,
                    confirm_app_exit, confirm_mascot_mode;
        /// <summary>카테고리별 허용 — 꺼진 카테고리의 도구는 서버가 카탈로그에서 뺀다.</summary>
        public bool allow_app, allow_window, allow_system, allow_display, allow_file, allow_web, allow_shell, allow_media,
                    allow_input, allow_timer, allow_clipboard, allow_notes, allow_screen, allow_self, allow_network, allow_memory;
        /// <summary>도구 턴에도 페르소나 LoRA를 쓸지 — 기본 false면 서버가 이 요청만 LoRA scale 0으로 내린다.</summary>
        public bool use_lora;
        /// <summary>턴당 최대 도구 호출 수 · 도구 타임아웃(초) · 확인 대기(초) — 서버가 클라 대기 시간을 이에 맞춘다.</summary>
        public int max_calls, tool_timeout, confirm_wait;
        /// <summary>저장된 루틴 이름 — 서버가 routine 도구 설명 끝에 "Saved: …"로 붙여 모델이 이름을 알게 한다(2026-09-11 배터리).</summary>
        public string[] routines;
        /// <summary>사용자 별칭 이름(앱 경로 대상 / URL 대상) — launch_app·open_site 설명 끝에 "Known: …"(4차 스펙 §4).</summary>
        public string[] app_aliases, site_aliases;
        /// <summary>
        /// 저장된 루틴 정의 전부(보고서 F20) — 서버 routine_schedule이 알람·리마인더의 routine 인자를 판정한다. 목록이 있으면(빈 목록 포함) 서버는
        /// '정의를 보내는 클라'로 보고, 없는 이름은 routine_not_found로 답한다. 자비스가 꺼져 있으면 빈 목록(서버가 도구를 붙이지 않는다).
        /// </summary>
        public RoutineDefWire[] routine_defs;

        /// <summary>
        /// 설정 객체를 와이어 형태로 평탄화한다. 설정이 null이면 enabled=false만 담긴 페이로드. ServerClient가 chat마다 부른다.
        /// routineDefs는 JarvisHost.RoutineDefs(자비스가 켜져 있을 때만 채운다) — null이면 빈 목록.
        /// </summary>
        public static JarvisChatPayload From(JarvisSettings s, string[] routineNames = null, string[] appAliases = null, string[] siteAliases = null,
                                             RoutineDefWire[] routineDefs = null)
        {
            if (s == null) return new JarvisChatPayload { enabled = false };
            return new JarvisChatPayload
            {
                routines = routineNames ?? new string[0],
                routine_defs = routineDefs ?? new RoutineDefWire[0],
                app_aliases = appAliases ?? new string[0], site_aliases = siteAliases ?? new string[0],
                enabled = s.enabled,
                confirm_master = s.confirmMaster, confirm_powershell = s.confirmPowershell, confirm_power = s.confirmPower,
                confirm_recycle = s.confirmRecycle, confirm_force_kill = s.confirmForceKill, confirm_file_overwrite = s.confirmFileOverwrite,
                confirm_input = s.confirmInput, confirm_app_exit = s.confirmAppExit, confirm_mascot_mode = s.confirmMascotMode,
                allow_app = s.allowApp, allow_window = s.allowWindow, allow_system = s.allowSystem, allow_display = s.allowDisplay,
                allow_file = s.allowFile, allow_web = s.allowWeb, allow_shell = s.allowShell, allow_media = s.allowMedia,
                allow_input = s.allowInput, allow_timer = s.allowTimer, allow_clipboard = s.allowClipboard, allow_notes = s.allowNotes,
                allow_screen = s.allowScreen, allow_self = s.allowSelf, allow_network = s.allowNetwork, allow_memory = s.allowMemory,
                use_lora = s.useLora,
                max_calls = s.maxCalls, tool_timeout = s.toolTimeoutSec, confirm_wait = s.confirmWaitSec,
            };
        }
    }
}
