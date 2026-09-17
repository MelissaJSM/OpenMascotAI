// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/JarvisToolRegistry.cs
// 도구 이름 → 구현 조회표. JarvisHost.Bind가 JarvisToolSet.CreateAll 결과를 RegisterAll하고, 디스패처가 Find로 찾는다.
// EN: Name → IJarvisTool lookup. Populated once in JarvisHost.Bind, queried by JarvisDispatcher per request.
//     Not thread-safe for writes — registration happens on the main thread before any request.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;

namespace OpenMascotAI.Jarvis
{
    /// <summary>이름 → 도구 구현. 서버 카탈로그 이름과 1:1.</summary>
    public sealed class JarvisToolRegistry
    {
        readonly Dictionary<string, IJarvisTool> _tools = new Dictionary<string, IJarvisTool>();
        /// <summary>등록된 도구 수(로그·mascot status에 표시).</summary>
        public int Count => _tools.Count;
        /// <summary>도구 등록 — 같은 이름은 나중 것이 덮어쓴다. null·이름 없는 도구는 무시.</summary>
        public void Register(IJarvisTool tool) { if (tool != null && !string.IsNullOrEmpty(tool.Name)) _tools[tool.Name] = tool; }
        /// <summary>여러 도구를 한 번에 등록(null 목록은 무시).</summary>
        public void RegisterAll(IEnumerable<IJarvisTool> tools) { if (tools == null) return; foreach (var t in tools) Register(t); }
        /// <summary>이름으로 찾기 — 없으면 null(디스패처는 not_implemented로 보고한다).</summary>
        public IJarvisTool Find(string name) => name != null && _tools.TryGetValue(name, out var t) ? t : null;
        /// <summary>등록된 도구 이름 열거.</summary>
        public IEnumerable<string> Names => _tools.Keys;
    }
}
