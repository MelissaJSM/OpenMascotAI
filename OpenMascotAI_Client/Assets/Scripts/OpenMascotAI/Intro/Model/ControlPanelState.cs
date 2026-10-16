// ──────────────────────────────────────────────────────────────────────────────
// Intro/Model/ControlPanelState.cs
// 관리 패널 찾기·상태 읽기의 순수 규칙(스펙 2026-10-16 character-app-ui §8-4, 결정 5) — 서버 런처(OpenMascotAI_Server/openmascotai.py의
// find_running_panel·verify_manager·focus_panel_window)와 같은 계약: 창 제목 둘("OpenMascotAI — 관리 패널"·"OpenMascotAI — Control Panel"), 127.0.0.1의
// 포트 3990~4009, 한 포트 확인 5초, GET /api/state가 200이고 최상위에 status(객체)·downloads가 있으면 관리 패널. 그 status(감독자 스냅샷)를 관리 패널 홈과
// 같은 규칙(Ui/web/js/service_state.js launching·tabs/monitoring/status_card.js headline)으로 멈춤·켜는 중·켜지 못함·준비됨·모름으로 읽는다 —
// overall 한 칸만 보면 [다시 시도] 직후의 "오류 발생"·메인이 죽은 뒤의 "running(process)"를 잘못 읽는다(스펙의 정정). 모르는 상태 낱말은 '모름'.
// 엔진을 쓰지 않는 작은 JSON 읽기(최상위 칸만 — 중첩은 건너뛴다)를 둔다. 찾기·열기(창 목록·포트·브라우저)는 Server/ControlPanelFinder, 원인 판정은 ServerCause.
// 서버 쪽 값(창 제목·포트·시간·상태 낱말)이 바뀌면 scripts/ui/test_client_panel_contract.py가 잡는다.
// EN: Pure rules for finding and reading the control panel — same contract as the server launcher (window titles, ports
//     3990-4009, 5 s probe, /api/state with status + downloads) and the panel home's state rules; unknown words read as Unknown.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace OpenMascotAI.Intro
{
    /// <summary>관리 패널 찾기·상태 읽기의 결과(스펙 §8-4) — 원인 판정(ServerCause)의 입력. 0값은 찾지 않음.</summary>
    public enum PanelFinding
    {
        /// <summary>찾지 않았다(다른 PC, 또는 상태등처럼 늘 찾지 않는 곳).</summary>
        NotSearched,
        /// <summary>창도 포트도 없다 — 관리 패널이 꺼져 있다.</summary>
        NotFound,
        /// <summary>관리 패널은 있는데 서버 상태를 읽지 못했다(모르는 상태 낱말 포함).</summary>
        Unknown,
        /// <summary>서버가 멈춰 있다(깨끗이 멈춤·꺼짐).</summary>
        Stopped,
        /// <summary>서버를 켜는 중이다(기동 단계·다시 시작·메인 준비 전).</summary>
        Starting,
        /// <summary>서버를 켜지 못했다(오류 표시, 또는 메인이 내려간 뒤의 진단).</summary>
        Failed,
        /// <summary>서버가 준비됐다(메인이 살아 있고 받는 쪽 램프가 준비됨).</summary>
        Ready,
    }

    /// <summary>/api/state의 status(감독자 스냅샷)에서 판정에 쓰는 칸만 — 없는 글 칸은 null, 없는 참·거짓 칸은 false.</summary>
    public readonly struct PanelStatus
    {
        /// <summary>overall — stopped·running(process)·running(booting)·restarting·"오류 발생".</summary>
        public readonly string Overall;
        /// <summary>in(받는 쪽 — 메인 서버 /health) — running(ready)·running(booting)·stopped.</summary>
        public readonly string In;
        /// <summary>부품 램프 llm·tts·asr — stopped·disabled·booting·running·error.</summary>
        public readonly string Llm, Tts, Asr;
        /// <summary>running — 메인 프로세스가 살아 있다.</summary>
        public readonly bool Running;
        /// <summary>error_hint — 켜지 못함·멈춤 표시.</summary>
        public readonly bool ErrorHint;
        /// <summary>diagnosis가 null이 아니다(홈 '문제' 카드).</summary>
        public readonly bool HasDiagnosis;

        /// <summary>필드를 그대로 채운다.</summary>
        public PanelStatus(string overall, string inbound, string llm, string tts, string asr, bool running, bool errorHint, bool hasDiagnosis)
        {
            Overall = overall;
            In = inbound;
            Llm = llm;
            Tts = tts;
            Asr = asr;
            Running = running;
            ErrorHint = errorHint;
            HasDiagnosis = hasDiagnosis;
        }
    }

    /// <summary>관리 패널 계약 상수와 /api/state 읽기·판정(순수, EditMode ControlPanelStateTests).</summary>
    public static class ControlPanelState
    {
        /// <summary>관리 패널 네이티브 창 제목(한국어) — 서버 openmascotai.py WINDOW_TITLE과 같은 글자(줄표 '—' 포함).</summary>
        public const string WindowTitleKo = "OpenMascotAI — 관리 패널";   // loc-ignore — 다른 프로그램의 창 제목(찾기용 비교)
        /// <summary>관리 패널 네이티브 창 제목(영어) — 서버 WINDOW_TITLE_EN.</summary>
        public const string WindowTitleEn = "OpenMascotAI — Control Panel";
        /// <summary>관리 패널이 듣는 주소(서버 MANAGER_HOST).</summary>
        public const string Host = "127.0.0.1";
        /// <summary>관리 패널 포트 대역 시작(서버 MANAGER_PORT_START·origin_guard.PANEL_PORTS).</summary>
        public const int PortStart = 3990;
        /// <summary>관리 패널 포트 수(서버 MANAGER_PORT_COUNT — 3990~4009).</summary>
        public const int PortCount = 20;
        /// <summary>쓰는 포트 하나를 확인하는 시간 제한(초, 서버 PANEL_PROBE_TIMEOUT) — 추론 중인 패널의 /api/state는 GPU 열거로 늦을 수 있다.</summary>
        public const int ProbeTimeoutSec = 5;
        /// <summary>관리 패널 상태 경로(서버 verify_manager — 읽기만).</summary>
        public const string StatePath = "/api/state";

        /// <summary>감독자 overall의 '오류 발생'(서버 ui_str 원문 그대로 온다).</summary>
        const string FailedOverall = "오류 발생";   // loc-ignore — 서버 상태값(overall) 비교
        /// <summary>판정이 아는 overall 낱말(감독자 Core/manager/supervisor*.py — service_state.js 머리 주석과 같다). 그 밖은 '모름'.</summary>
        static readonly string[] KnownOverall = { "stopped", "running(process)", "running(booting)", "restarting", FailedOverall };

        /// <summary>그 포트의 상태 주소("http://127.0.0.1:3990/api/state").</summary>
        public static string StateUrl(int port) => PanelUrl(port) + StatePath;

        /// <summary>그 포트의 관리 패널 주소(브라우저로 연다 — "http://127.0.0.1:3990").</summary>
        public static string PanelUrl(int port) => "http://" + Host + ":" + port.ToString(CultureInfo.InvariantCulture);

        /// <summary>찾을 포트 차례 — start부터 count개(서버 find_running_panel과 같은 순서, 첫 패널에서 멈춘다). count가 0 이하면 없음.</summary>
        public static IEnumerable<int> Ports(int start, int count)
        {
            for (int i = 0; i < count; i++) yield return start + i;
        }

        /// <summary>창 제목이 관리 패널인가(서버 focus_window의 FindWindowW와 같이 글자 그대로 — 브라우저 탭 제목 "… - Chrome"은 아니다).</summary>
        public static bool IsPanelWindowTitle(string title) => title == WindowTitleKo || title == WindowTitleEn;

        /// <summary>
        /// /api/state 본문 → 판정 칸. 관리 패널 계약(서버 verify_manager — 최상위에 status 객체와 downloads 칸)에 맞지 않거나 JSON이 깨졌으면 false(관리 패널이 아니다).
        /// status의 칸은 최상위 칸만 읽는다(downloads 줄의 running·gpu의 llm 같은 다른 객체의 같은 이름은 보지 않는다).
        /// </summary>
        public static bool TryParse(string json, out PanelStatus status)
        {
            status = default;
            if (!TryMembers(json, out var top)) return false;
            if (!top.TryGetValue("status", out var statusJson) || !top.ContainsKey("downloads")) return false;
            if (!TryMembers(statusJson, out var s)) return false;   // status가 객체가 아니다
            status = new PanelStatus(StringOf(s, "overall"), StringOf(s, "in"), StringOf(s, "llm"), StringOf(s, "tts"), StringOf(s, "asr"),
                BoolOf(s, "running"), BoolOf(s, "error_hint"), s.TryGetValue("diagnosis", out var d) && d != "null");
            return true;
        }

        /// <summary>
        /// 감독자 스냅샷 → 서버 상태(관리 패널 홈과 같은 규칙, 스펙 §8-4): 모르는 overall 낱말 → 모름, 오류 표시이거나 메인이 내려간 뒤의 진단 → 켜지 못함,
        /// 다시 시작하는 중·메인 준비 전(running(booting)) → 켜는 중, 메인이 없으면 기동 단계(Launching)는 켜는 중·아니면 멈춤, 메인이 있는데 받는 쪽이 문제 → 모름,
        /// 받는 쪽이 준비됨 → 준비됨, 그 밖 → 켜는 중.
        /// </summary>
        public static PanelFinding Classify(PanelStatus s)
        {
            if (Array.IndexOf(KnownOverall, s.Overall) < 0) return PanelFinding.Unknown;
            if (s.ErrorHint || (s.HasDiagnosis && !s.Running)) return PanelFinding.Failed;
            if (s.Overall == "restarting" || s.Overall == "running(booting)") return PanelFinding.Starting;
            if (!s.Running) return Launching(s) ? PanelFinding.Starting : PanelFinding.Stopped;
            if (IsProblem(s.In)) return PanelFinding.Unknown;
            return s.In == "running(ready)" ? PanelFinding.Ready : PanelFinding.Starting;
        }

        /// <summary>
        /// 메인 프로세스가 뜨기 전의 기동 단계인가(service_state.js launching과 같다) — 오류 표시·진단 없이 [다시 시도]가 막 시작했거나(overall은 아직 "오류 발생"),
        /// 메인 직전("running(process)")이거나, 부품 하나라도 booting이다. 이때 running(메인 생존)은 아직 거짓이다.
        /// </summary>
        public static bool Launching(PanelStatus s)
            => !s.Running && !s.ErrorHint && !s.HasDiagnosis
               && (s.Overall == FailedOverall || s.Overall == "running(process)" || s.Llm == "booting" || s.Tts == "booting" || s.Asr == "booting");

        /// <summary>램프 값이 '문제 있음'인가(service_state.js plainState의 problem — error·"오류 발생").</summary>
        static bool IsProblem(string lamp) => lamp == "error" || lamp == FailedOverall;

        // ── 작은 JSON 읽기(최상위 칸만) ──
        /// <summary>json이 객체면 최상위 칸(이름 → 값 원문, 앞뒤 공백 없이)을 돌려준다. 깨졌으면 false. 값 안의 문자열·중첩은 건너뛴다.</summary>
        static bool TryMembers(string json, out Dictionary<string, string> members)
        {
            members = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(json)) return false;
            int i = SkipSpace(json, 0);
            if (i >= json.Length || json[i] != '{') return false;
            i = SkipSpace(json, i + 1);
            if (i < json.Length && json[i] == '}') return SkipSpace(json, i + 1) == json.Length;
            while (true)
            {
                if (!ReadString(json, ref i, out var name)) return false;
                i = SkipSpace(json, i);
                if (i >= json.Length || json[i] != ':') return false;
                i = SkipSpace(json, i + 1);
                int start = i;
                if (!SkipValue(json, ref i)) return false;
                members[name] = json.Substring(start, i - start);
                i = SkipSpace(json, i);
                if (i >= json.Length) return false;
                if (json[i] == ',') { i = SkipSpace(json, i + 1); continue; }
                if (json[i] == '}') return SkipSpace(json, i + 1) == json.Length;
                return false;
            }
        }

        /// <summary>칸 값이 JSON 글이면 푼 글, 아니면(null·숫자·없음) null.</summary>
        static string StringOf(Dictionary<string, string> members, string key)
        {
            if (!members.TryGetValue(key, out var raw) || raw.Length == 0 || raw[0] != '"') return null;
            int i = 0;
            return ReadString(raw, ref i, out var value) ? value : null;
        }

        /// <summary>칸 값이 true일 때만 true(없음·다른 값은 false).</summary>
        static bool BoolOf(Dictionary<string, string> members, string key)
            => members.TryGetValue(key, out var raw) && raw == "true";

        /// <summary>공백(스페이스·탭·줄바꿈)을 건너뛴 자리.</summary>
        static int SkipSpace(string s, int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
            return i;
        }

        /// <summary>
        /// s[i]의 JSON 글을 읽어 value에 풀고 i를 닫는 따옴표 뒤로 옮긴다(역슬래시 이스케이프 — 따옴표·역슬래시·빗금·b·f·n·r·t·u+16진 넷). 글이 아니거나 닫히지 않았으면 false.
        /// </summary>
        static bool ReadString(string s, ref int i, out string value)
        {
            value = null;
            if (i >= s.Length || s[i] != '"') return false;
            var sb = new StringBuilder();
            for (int k = i + 1; k < s.Length; k++)
            {
                char c = s[k];
                if (c == '"') { value = sb.ToString(); i = k + 1; return true; }
                if (c != '\\') { sb.Append(c); continue; }
                if (++k >= s.Length) return false;
                switch (s[k])
                {
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (k + 4 >= s.Length || !int.TryParse(s.Substring(k + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code)) return false;
                        sb.Append((char)code);
                        k += 4;
                        break;
                    default: sb.Append(s[k]); break;   // 따옴표·역슬래시·빗금
                }
            }
            return false;
        }

        /// <summary>s[i]에서 시작하는 JSON 값 하나(글·객체·배열·그 밖의 낱말)를 건너뛰고 i를 그 뒤로 옮긴다. 깨졌으면 false.</summary>
        static bool SkipValue(string s, ref int i)
        {
            if (i >= s.Length) return false;
            char first = s[i];
            if (first == '"') return ReadString(s, ref i, out _);
            if (first == '{' || first == '[')
            {
                int depth = 0;
                while (i < s.Length)
                {
                    char c = s[i];
                    if (c == '"') { if (!ReadString(s, ref i, out _)) return false; continue; }
                    if (c == '{' || c == '[') depth++;
                    else if (c == '}' || c == ']')
                    {
                        depth--;
                        if (depth == 0) { i++; return true; }
                    }
                    i++;
                }
                return false;
            }
            int start = i;
            while (i < s.Length && s[i] != ',' && s[i] != '}' && s[i] != ']' && s[i] != ' ' && s[i] != '\t' && s[i] != '\r' && s[i] != '\n') i++;
            return i > start;
        }
    }
}
