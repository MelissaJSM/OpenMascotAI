// ──────────────────────────────────────────────────────────────────────────────
// Layout/GpuCardFormat.cs
// 설정창 서버 그래픽카드 카드에 보일 문자열(제목·사용량·용도·자동 선택 안내) 포맷 — 순수 함수.
// GUI/Widgets/GpuVramItemUI가 서버 gpu_report(Server/WirePayloads) 값을 넘겨 표시 문구를 만들고, SaveController가 대기 문구를 쓴다.
// EN: Pure string formatting for the server GPU card (title, VRAM usage, role tags, auto-pick note).
//     Fed from the server's gpu_report payload by GpuVramItemUI; EditMode-tested.
// ──────────────────────────────────────────────────────────────────────────────
using System;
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
        /// <summary>서버 연결 전 카드 자리표시 문구.</summary>
        public const string WaitingForServer = "서버 연결 후 표시됩니다";   // loc-key
        // 항목 구분자(가운뎃점)
        const string Sep = " · ";

        /// <summary>"GPU 0 · 이름" — 이름이 없으면 "GPU 0".</summary>
        public static string Title(int id, string name)
            => string.IsNullOrEmpty(name) ? "GPU " + id : "GPU " + id + Sep + name;

        /// <summary>"44.8 / 47.4 GB · 부하 37%". used&lt;0 → "?", total&lt;=0 → "?", load&lt;0 → 부하 생략. GB는 1024 기준 소수 1자리.</summary>
        public static string Usage(int usedMb, int totalMb, int loadPct)
        {
            string used = usedMb < 0 ? "?" : Gb(usedMb);
            string total = totalMb <= 0 ? "?" : Gb(totalMb);
            string s = used + " / " + total + " GB";
            return loadPct < 0 ? s : s + Sep + Loc.F("부하 {0}%", loadPct);
        }

        /// <summary>용도 태그 목록을 " · "로 잇는다(각 태그 번역). 비면 NoRoles.</summary>
        public static string Roles(string[] roles)
            => roles == null || roles.Length == 0 ? Loc.T(NoRoles) : string.Join(Sep, Array.ConvertAll(roles, r => Loc.T(r)));

        /// <summary>서버가 기본 GPU로 자동 선택한 용도가 있으면 "자동 선택(기본 GPU): …", 없으면 "".</summary>
        public static string AutoNote(string[] autoRoles)
            => autoRoles == null || autoRoles.Length == 0 ? "" : Loc.F("자동 선택(기본 GPU): {0}", string.Join(Sep, Array.ConvertAll(autoRoles, r => Loc.T(r))));

        /// <summary>MB → GB 문자열(1024 기준, 소수 1자리, 불변 문화권).</summary>
        static string Gb(int mb) => (mb / 1024f).ToString("F1", CultureInfo.InvariantCulture);
    }
}
