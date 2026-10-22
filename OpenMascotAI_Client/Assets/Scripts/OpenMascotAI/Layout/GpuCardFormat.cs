// ──────────────────────────────────────────────────────────────────────────────
// Layout/GpuCardFormat.cs
// 설정창 서버 그래픽카드 카드에 보일 문자열(제목·사용량·용도·자동 선택 안내) 포맷 — 순수 함수.
// GUI/Widgets/GpuVramItemUI가 서버 gpu_report(Server/WirePayloads) 값을 넘겨 표시 문구를 만들고, SaveController가 대기 문구를 쓴다.
// 화면 말은 용어 사전대로(스펙 2026-10-16 character-app-ui §3-5, 캐릭터 앱 C4c — 고급 카드): 그래픽카드(옛 GPU)·사용률(옛 부하)·용도는 서버가 보내는 태그
// (LLM·TTS·감정분석·ASR)를 쉬운 이름(대화 모델·목소리·감정 분석·음성 인식)으로 바꿔 보인다 — 서버 값은 그대로다.
// EN: Pure string formatting for the server GPU card (title, VRAM usage, role tags, auto-pick note).
//     Fed from the server's gpu_report payload by GpuVramItemUI; EditMode-tested. Server role tags are shown under their glossary names.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Globalization;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout
{
    /// <summary>서버 그래픽카드 카드 문자열 포맷(스펙 2026-09-09 §4-2) — 순수 함수, EditMode 테스트 대상.
    /// 서버가 못 준 값은 음수(-1)로 온다 — 서버 gpu_report가 None→-1로 보내고, 구 서버의 필드 누락은 기본값 -1.
    /// (JsonUtility는 JSON null을 int 필드에 0으로 쓰므로 null 계약은 쓸 수 없다 — EditMode 실측.)</summary>
    public static class GpuCardFormat
    {
        /// <summary>용도 태그가 하나도 없을 때 문구(Loc.T로 번역해 표시).</summary>
        public const string NoRoles = "사용 중인 기능 없음";   // loc-key
        /// <summary>서버 연결 전 카드 자리표시 문구(해요체 — 캐릭터 앱 C4c). 씬에 구운 같은 자리의 글(Settings/SettingsLayoutSpec.GpuWaitingText)과 같은 글이다.</summary>
        public const string WaitingForServer = "서버에 연결되면 보여요";   // loc-key
        // 항목 구분자(가운뎃점)
        const string Sep = " · ";
        /// <summary>서버가 보내는 감정 분석 태그(서버 Core/hardware/gpu_roles.py ROLE_EMOTION — 값이 한국어다).</summary>
        const string ServerEmotionTag = "감정분석";   // loc-ignore — 서버가 보내는 값(비교용 원문)

        /// <summary>서버 용도 태그 → 화면 이름(용어 사전). 표에 없는 태그는 그대로 보인다.</summary>
        static readonly Dictionary<string, string> RoleNames = new Dictionary<string, string>
        {
            ["LLM"] = "대화 모델",            // loc-key
            ["TTS"] = "목소리",               // loc-key
            [ServerEmotionTag] = "감정 분석",  // loc-key
            ["ASR"] = "음성 인식",            // loc-key
        };

        /// <summary>"그래픽카드 0 · 이름" — 이름이 없으면 "그래픽카드 0"(용어 사전 — 옛 "GPU 0"). 이름(장치 이름)은 번역하지 않는다.</summary>
        public static string Title(int id, string name)
            => string.IsNullOrEmpty(name) ? Loc.F("그래픽카드 {0}", id) : Loc.F("그래픽카드 {0}", id) + Sep + name;

        /// <summary>"44.8 / 47.4 GB · 사용률 37%". used&lt;0 → "?", total&lt;=0 → "?", load&lt;0 → 사용률 생략. GB는 1024 기준 소수 1자리.</summary>
        public static string Usage(int usedMb, int totalMb, int loadPct)
        {
            string used = usedMb < 0 ? "?" : Gb(usedMb);
            string total = totalMb <= 0 ? "?" : Gb(totalMb);
            string s = used + " / " + total + " GB";
            return loadPct < 0 ? s : s + Sep + Loc.F("사용률 {0}%", loadPct);
        }

        /// <summary>서버 용도 태그 하나의 화면 이름(번역 전 원문) — LLM → 대화 모델, TTS → 목소리, 감정분석 → 감정 분석, ASR → 음성 인식. 모르는 태그는 그대로(null은 "").</summary>
        public static string RoleName(string role)
            => role != null && RoleNames.TryGetValue(role, out var name) ? name : (role ?? "");

        /// <summary>용도 태그 목록을 화면 이름으로 바꿔 " · "로 잇는다(각 이름 번역). 비면 NoRoles.</summary>
        public static string Roles(string[] roles)
            => roles == null || roles.Length == 0 ? Loc.T(NoRoles) : string.Join(Sep, Array.ConvertAll(roles, r => Loc.T(RoleName(r))));

        /// <summary>서버가 기본 그래픽카드로 자동으로 고른 용도가 있으면 "자동으로 고른 그래픽카드: …"(용도는 화면 이름), 없으면 "".</summary>
        public static string AutoNote(string[] autoRoles)
            => autoRoles == null || autoRoles.Length == 0 ? "" : Loc.F("자동으로 고른 그래픽카드: {0}", string.Join(Sep, Array.ConvertAll(autoRoles, r => Loc.T(RoleName(r)))));

        /// <summary>MB → GB 문자열(1024 기준, 소수 1자리, 불변 문화권).</summary>
        static string Gb(int mb) => (mb / 1024f).ToString("F1", CultureInfo.InvariantCulture);
    }
}
