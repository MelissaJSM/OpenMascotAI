using System.Collections.Generic;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>도구 조립 지점 — JarvisHost.Bind가 여기서 만든 목록을 레지스트리에 등록한다.</summary>
    public static class JarvisToolSet
    {
        /// <summary>지금은 비어 있다 — 이후 태스크가 각 카테고리 도구를 추가한다.
        /// 예: list.AddRange(WindowTools.Create(paths)); list.AddRange(FileTools.Create(paths)); ...</summary>
        public static IEnumerable<IJarvisTool> CreateAll(JarvisPaths paths)
        {
            var list = new List<IJarvisTool>();
            return list;
        }
    }
}
