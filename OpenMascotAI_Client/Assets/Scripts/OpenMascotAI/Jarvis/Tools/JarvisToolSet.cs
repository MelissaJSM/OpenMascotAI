using System.Collections.Generic;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>도구 조립 지점 — JarvisHost.Bind가 여기서 만든 목록을 레지스트리에 등록한다.</summary>
    public static class JarvisToolSet
    {
        /// <summary>이후 태스크가 나머지 카테고리 도구를 계속 추가한다(timer·clipboard·notes·screen·self·network).</summary>
        public static IEnumerable<IJarvisTool> CreateAll(JarvisPaths paths)
        {
            var list = new List<IJarvisTool>();
            list.AddRange(AppTools.Create(paths));
            list.AddRange(WindowTools.Create());
            list.AddRange(SystemTools.Create(paths));
            list.AddRange(DisplayTools.Create());
            list.AddRange(FileTools.Create(paths));
            list.AddRange(WebTools.Create());
            list.AddRange(ShellTools.Create());
            list.AddRange(MediaTools.Create(paths));
            list.AddRange(InputTools.Create());
            return list;
        }
    }
}
