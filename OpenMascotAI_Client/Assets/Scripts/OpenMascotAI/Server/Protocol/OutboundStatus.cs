// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/OutboundStatus.cs
// 외부 전송 표시(보고서 F5)의 순수 규칙 — /health 200 응답의 llm_mode(local|api)·api_preset·web_tools를 원문 JSON에서 읽고(구 서버는
// 키가 없어 "모름"), 서버 탭 상태 줄 꼬리(" · API 모드(openai) · 웹 검색 켬")·상태등 옆 "외부 전송" 표시 여부(API 모드일 때만)·
// 서버 등 호버 라벨 줄을 만든다. JsonUtility는 키가 없음과 false·""를 가르지 못해 원문에서 직접 읽는다(tts_enabled와 같은 이유).
// ServerClient(헬스 OK)·StatusLights가 쓴다. Server.Protocol asmdef — EditMode 테스트 대상.
// EN: Pure rules for the outbound-traffic indicator (F5): reads llm_mode / api_preset / web_tools from the raw /health JSON
//     (absent on old servers = unknown) and renders the server-tab status tail, the "external" badge visibility (API mode only)
//     and the server light's hover line.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Text;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>서버가 대화를 이 컴퓨터 밖으로 보내는지(외부 API·웹 검색) — /health 한 번의 해석 결과(불변).</summary>
    public readonly struct OutboundStatus
    {
        /// <summary>프리셋 이름을 이 글자 수까지만 보인다 — 넘으면 자르고 말줄임표를 붙인다(상태 줄 폭 보호).</summary>
        public const int MaxPresetChars = 24;

        /// <summary>서버가 llm_mode를 알려 줬는가(S7 이상) — false면 구 서버라 아무것도 표시하지 않는다.</summary>
        public readonly bool Known;
        /// <summary>대화 모델이 외부 API인가(llm_mode == "api").</summary>
        public readonly bool ApiMode;
        /// <summary>API 프리셋 이름(API 모드일 때만, 아니면 빈 문자열).</summary>
        public readonly string Preset;
        /// <summary>일반 채팅에서 웹 검색을 쓰는가(web_tools).</summary>
        public readonly bool WebTools;

        /// <summary>필드를 그대로 채운다(Preset null은 빈 문자열).</summary>
        public OutboundStatus(bool known, bool apiMode, string preset, bool webTools)
        {
            Known = known;
            ApiMode = apiMode;
            Preset = preset ?? "";
            WebTools = webTools;
        }

        /// <summary>모름(구 서버·아직 헬스 확인 전).</summary>
        public static OutboundStatus Unknown => new OutboundStatus(false, false, "", false);

        /// <summary>/health 원문 JSON을 읽는다 — llm_mode 문자열이 없으면 Unknown. 깨진 값은 예외 없이 모름·꺼짐으로 본다.</summary>
        public static OutboundStatus Parse(string healthJson)
        {
            var mode = ReadString(healthJson, "llm_mode");
            if (mode == null) return Unknown;
            bool api = string.Equals(mode.Trim(), "api", StringComparison.OrdinalIgnoreCase);
            var preset = api ? Shorten((ReadString(healthJson, "api_preset") ?? "").Trim()) : "";
            return new OutboundStatus(true, api, preset, ReadBool(healthJson, "web_tools"));
        }

        /// <summary>프리셋 이름이 MaxPresetChars를 넘으면 잘라 말줄임표 한 글자를 붙인다.</summary>
        static string Shorten(string s) => s.Length > MaxPresetChars ? s.Substring(0, MaxPresetChars) + "…" : s;

        /// <summary>최상위 키 key의 값 위치(':' 다음 공백을 건너뛴 곳) — 없으면 -1. 값 안의 따옴표는 \"로 이스케이프돼 있어
        /// "key"(이름 바로 뒤 따옴표) 꼴은 진짜 키에서만 나온다(LogWindowMarker와 같은 전제).</summary>
        static int ValueStart(string json, string key)
        {
            if (string.IsNullOrEmpty(json)) return -1;
            var quoted = "\"" + key + "\"";
            int k = json.IndexOf(quoted, StringComparison.Ordinal);
            if (k < 0) return -1;
            int i = k + quoted.Length;
            while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
            if (i >= json.Length || json[i] != ':') return -1;
            i++;
            while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
            return i < json.Length ? i : -1;
        }

        /// <summary>최상위 문자열 값(이스케이프 \" \\ \/ \n \t \uXXXX를 푼다) — 없거나 문자열이 아니거나 닫히지 않았으면 null.</summary>
        static string ReadString(string json, string key)
        {
            int i = ValueStart(json, key);
            if (i < 0 || json[i] != '"') return null;
            var sb = new StringBuilder();
            for (i++; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (++i >= json.Length) return null;
                char e = json[i];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 't': sb.Append('\t'); break;
                    case 'r': sb.Append('\r'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (i + 4 >= json.Length) return null;
                        if (!int.TryParse(json.Substring(i + 1, 4), System.Globalization.NumberStyles.HexNumber,
                                System.Globalization.CultureInfo.InvariantCulture, out int code)) return null;
                        sb.Append((char)code);
                        i += 4;
                        break;
                    default: sb.Append(e); break;   // \" \\ \/
                }
            }
            return null;
        }

        /// <summary>최상위 불리언 값 — true일 때만 true(없음·다른 값은 false).</summary>
        static bool ReadBool(string json, string key)
        {
            int i = ValueStart(json, key);
            return i >= 0 && string.CompareOrdinal(json, i, "true", 0, 4) == 0;
        }

        /// <summary>상태등 옆 "외부 전송" 표시를 띄울지 — API 모드일 때만(웹 검색만 켠 로컬 모드는 상태 줄·라벨로만 알린다).</summary>
        public bool ShowsBadge => Known && ApiMode;

        /// <summary>외부로 나가는 것 목록 — "외부 서비스(openai) · 웹 검색 켜짐"(스펙 2026-10-16 character-app-ui §3-5 — 옛 "API 모드(openai) · 웹 검색 켬"). 모름이거나 나가는 것이 없으면 빈 문자열.</summary>
        public string Detail()
        {
            if (!Known) return "";
            var parts = new System.Collections.Generic.List<string>(2);
            if (ApiMode) parts.Add(Preset.Length > 0 ? Loc.F("외부 서비스({0})", Preset) : Loc.T("외부 서비스"));
            if (WebTools) parts.Add(Loc.T("웹 검색 켜짐"));
            return string.Join(" · ", parts);
        }

        /// <summary>서버 연결 탭 상태 줄 꼬리 — " · " + Detail(). 나가는 것이 없거나 모름이면 빈 문자열.</summary>
        public string StatusTail()
        {
            var detail = Detail();
            return detail.Length == 0 ? "" : " · " + detail;
        }

        /// <summary>서버 등 호버 라벨 줄 — "외부 전송: …" 또는 "외부 전송: 없음". 모름이면 빈 문자열.</summary>
        public string LightLine()
        {
            if (!Known) return "";
            var detail = Detail();
            return detail.Length == 0 ? Loc.T("외부 전송: 없음") : Loc.F("외부 전송: {0}", detail);
        }

        /// <summary>상태등 옆 표시의 글자.</summary>
        public static string BadgeText => Loc.T("외부 전송");
    }
}
