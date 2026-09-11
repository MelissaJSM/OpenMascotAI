using System;
using System.Collections.Generic;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis
{
    /// <summary>서버 → 클라 `tool_request` (스펙 §3, 최상위 평면 객체). args는 JsonUtility가 못 읽는 자유 형식이라 args_json 문자열로 온다.</summary>
    [Serializable]
    public class ToolRequestMsg
    {
        public string op;
        public string call_id;
        public string name;
        public string args_json;
        public string risk;     // "safe" | "confirm"
        public string say;      // 선택 — 실행 전 캐릭터 한마디

        public ToolArgs ParseArgs()
        {
            if (!string.IsNullOrEmpty(args_json) && JarvisJson.TryParseObject(args_json, out var o)) return new ToolArgs(o);
            return new ToolArgs(new Dictionary<string, object>());
        }
    }

    /// <summary>서버 → 클라 `status` (stage == "tool_running" 등).</summary>
    [Serializable]
    public class StatusMsg { public string op; public string stage; }

    /// <summary>클라 → 서버 `tool_result` data(Packet&lt;T&gt;.data로 감싸 보낸다).</summary>
    [Serializable]
    public class ToolResultPayload
    {
        public const int MaxOutputChars = 2000;
        public string call_id;
        public bool ok;
        public string output;
        public string error;

        public static ToolResultPayload Success(string callId, string output)
            => new ToolResultPayload { call_id = callId, ok = true, output = Truncate(output) ?? "", error = "" };

        public static ToolResultPayload Failure(string callId, string error, string output = null)
            => new ToolResultPayload { call_id = callId, ok = false, output = Truncate(output) ?? "", error = error ?? "error" };

        public static string Truncate(string s)
        {
            if (s == null) return null;
            return s.Length <= MaxOutputChars ? s : s.Substring(0, MaxOutputChars - 1) + "…";
        }
    }

    /// <summary>`chat` 요청의 `jarvis` 객체 — 서버 jarvis_tools.build_tools/risk_for가 읽는 평면 키(스펙 §3). JarvisSettings와 1:1.</summary>
    [Serializable]
    public class JarvisChatPayload
    {
        public bool enabled;
        public bool confirm_master, confirm_powershell, confirm_power, confirm_recycle, confirm_force_kill, confirm_file_overwrite, confirm_input,
                    confirm_app_exit, confirm_mascot_mode;
        public bool allow_app, allow_window, allow_system, allow_display, allow_file, allow_web, allow_shell, allow_media,
                    allow_input, allow_timer, allow_clipboard, allow_notes, allow_screen, allow_self, allow_network;
        /// <summary>도구 턴에도 페르소나 LoRA를 쓸지 — 기본 false면 서버가 이 요청만 LoRA scale 0으로 내린다.</summary>
        public bool use_lora;
        public int max_calls, tool_timeout, confirm_wait;
        /// <summary>저장된 루틴 이름 — 서버가 routine 도구 설명 끝에 "Saved: …"로 붙여 모델이 이름을 알게 한다(2026-09-11 배터리).</summary>
        public string[] routines;
        /// <summary>사용자 별칭 이름(앱 경로 대상 / URL 대상) — launch_app·open_site 설명 끝에 "Known: …"(4차 스펙 §4).</summary>
        public string[] app_aliases, site_aliases;

        public static JarvisChatPayload From(JarvisSettings s, string[] routineNames = null, string[] appAliases = null, string[] siteAliases = null)
        {
            if (s == null) return new JarvisChatPayload { enabled = false };
            return new JarvisChatPayload
            {
                routines = routineNames ?? new string[0],
                app_aliases = appAliases ?? new string[0], site_aliases = siteAliases ?? new string[0],
                enabled = s.enabled,
                confirm_master = s.confirmMaster, confirm_powershell = s.confirmPowershell, confirm_power = s.confirmPower,
                confirm_recycle = s.confirmRecycle, confirm_force_kill = s.confirmForceKill, confirm_file_overwrite = s.confirmFileOverwrite,
                confirm_input = s.confirmInput, confirm_app_exit = s.confirmAppExit, confirm_mascot_mode = s.confirmMascotMode,
                allow_app = s.allowApp, allow_window = s.allowWindow, allow_system = s.allowSystem, allow_display = s.allowDisplay,
                allow_file = s.allowFile, allow_web = s.allowWeb, allow_shell = s.allowShell, allow_media = s.allowMedia,
                allow_input = s.allowInput, allow_timer = s.allowTimer, allow_clipboard = s.allowClipboard, allow_notes = s.allowNotes,
                allow_screen = s.allowScreen, allow_self = s.allowSelf, allow_network = s.allowNetwork,
                use_lora = s.useLora,
                max_calls = s.maxCalls, tool_timeout = s.toolTimeoutSec, confirm_wait = s.confirmWaitSec,
            };
        }
    }
}
