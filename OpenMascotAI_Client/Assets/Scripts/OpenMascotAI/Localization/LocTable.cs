using System.Collections.Generic;

namespace OpenMascotAI.Localization
{
    /// <summary>(문맥, 원문) → 번역. 빈 번역은 싣지 않는다(원문 폴백).</summary>
    public sealed class LocTable
    {
        public static readonly LocTable Empty = new LocTable(new Dictionary<string, string>());

        readonly Dictionary<string, string> _map;

        LocTable(Dictionary<string, string> map) { _map = map; }

        public int Count => _map.Count;

        static string KeyOf(string ko, string ctx) => (ctx ?? "") + "\u0001" + ko;

        public bool TryGet(string ko, string ctx, out string en)
        {
            if (ko != null && _map.TryGetValue(KeyOf(ko, ctx), out en)) return true;
            en = null;
            return false;
        }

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
