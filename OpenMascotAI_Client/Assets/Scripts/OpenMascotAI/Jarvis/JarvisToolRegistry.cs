using System.Collections.Generic;

namespace OpenMascotAI.Jarvis
{
    /// <summary>이름 → 도구 구현. 서버 카탈로그 이름과 1:1.</summary>
    public sealed class JarvisToolRegistry
    {
        readonly Dictionary<string, IJarvisTool> _tools = new Dictionary<string, IJarvisTool>();
        public int Count => _tools.Count;
        public void Register(IJarvisTool tool) { if (tool != null && !string.IsNullOrEmpty(tool.Name)) _tools[tool.Name] = tool; }
        public void RegisterAll(IEnumerable<IJarvisTool> tools) { if (tools == null) return; foreach (var t in tools) Register(t); }
        public IJarvisTool Find(string name) => name != null && _tools.TryGetValue(name, out var t) ? t : null;
        public IEnumerable<string> Names => _tools.Keys;
    }
}
