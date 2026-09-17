// ──────────────────────────────────────────────────────────────────────────────
// Localization/LocTable.cs
// (문맥, 한국어 원문) → 영어 번역의 불변 조회 표. Loc.Init이 TryParse로 만들어 Loc.T가 조회한다. 파싱은 LocJson에 위임.
// EN: Immutable (ctx, Korean source) → English lookup table built by Loc.Init via TryParse and queried by Loc.T;
//     JSON parsing is delegated to LocJson.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;

namespace OpenMascotAI.Localization
{
    /// <summary>(문맥, 원문) → 번역. 빈 번역은 싣지 않는다(원문 폴백).</summary>
    public sealed class LocTable
    {
        /// <summary>항목이 없는 표 — 한국어 모드·파싱 실패 시 Loc가 쓴다(모든 조회가 원문 폴백).</summary>
        public static readonly LocTable Empty = new LocTable(new Dictionary<string, string>());

        readonly Dictionary<string, string> _map;

        /// <summary>완성된 맵을 감싼다 — 외부는 TryParse/Empty로만 만든다.</summary>
        LocTable(Dictionary<string, string> map) { _map = map; }

        /// <summary>실린 번역 항목 수(빈 번역은 제외된 뒤의 수).</summary>
        public int Count => _map.Count;

        /// <summary>맵 키 — 문맥과 원문을 제어문자 하나로 이어 붙인다(ctx null은 ""와 같다).</summary>
        static string KeyOf(string ko, string ctx) => (ctx ?? "") + "\u0001" + ko;

        /// <summary>(ctx, ko)의 번역을 찾는다. ko가 null이거나 항목이 없으면 false(en은 null).</summary>
        public bool TryGet(string ko, string ctx, out string en)
        {
            if (ko != null && _map.TryGetValue(KeyOf(ko, ctx), out en)) return true;
            en = null;
            return false;
        }

        /// <summary>표 JSON을 읽어 표를 만든다. 문법 오류면 false(table은 Empty, error에 사유). 원문이나 번역이 빈 항목은 건너뛴다.</summary>
        public static bool TryParse(string json, out LocTable table, out string error)
        {
            table = Empty;
            if (!LocJson.TryParseEntries(json, out var entries, out error)) return false;
            var map = new Dictionary<string, string>(entries.Count);
            foreach (var e in entries)
                if (!string.IsNullOrEmpty(e.Ko) && !string.IsNullOrEmpty(e.En))
                    map[KeyOf(e.Ko, e.Ctx)] = e.En;
            table = new LocTable(map);
            return true;
        }
    }
}
