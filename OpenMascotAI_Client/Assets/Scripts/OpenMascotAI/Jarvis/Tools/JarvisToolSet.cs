// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/JarvisToolSet.cs
// 자비스 클라이언트 실행 도구의 조립 지점 — 카테고리별 *Tools.Create()를 한 목록으로 모은다.
// JarvisHost.Bind가 CreateAll 결과를 JarvisToolRegistry에 등록하고, 디스패처가 서버의 tool_call로 찾아 실행한다.
// EN: Assembles every client-side Jarvis tool (one *Tools.Create() per category) into the list that
//     JarvisHost.Bind registers in JarvisToolRegistry. Stores are passed as getters so Bind order does not matter.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>도구 조립 지점 — JarvisHost.Bind가 여기서 만든 목록을 레지스트리에 등록한다.</summary>
    public static class JarvisToolSet
    {
        /// <summary>
        /// 서버 카탈로그(Core/ai/jarvis_tools.py)의 15개 카테고리 전부를 여기서 조립한다.
        /// 타이머·메모 저장소·되돌리기 저널은 호스트가 들고 있으므로 인스턴스가 아니라 게터를 받는다(Bind 순서·재생성에 안 깨진다).
        /// UndoTools(undo_last·list_undo)는 self 카테고리에 속한다.
        /// </summary>
        public static IEnumerable<IJarvisTool> CreateAll(JarvisPaths paths, Func<TimerTools.Service> timers, Func<NotesStore> notes, Func<JarvisUndoJournal> undo,
                                                          Func<RoutineStore> routines = null, Func<JarvisRecentCalls> recent = null,
                                                          Func<JarvisDispatcher> dispatcher = null, Func<JarvisToolRegistry> registry = null)
        {
            var list = new List<IJarvisTool>();
            list.AddRange(AppTools.Create(paths));
            list.AddRange(WindowTools.Create());
            list.AddRange(SystemTools.Create(paths));
            list.AddRange(DisplayTools.Create());
            list.AddRange(FileTools.Create(paths));
            list.AddRange(WebTools.Create());
            list.AddRange(BrowserTools.Create());       // web — 활성 브라우저 주소 읽기
            list.AddRange(ShellTools.Create());
            list.AddRange(MediaTools.Create(paths));
            list.AddRange(InputTools.Create());
            list.AddRange(TimerTools.Create(timers));
            list.AddRange(ClipboardTools.Create());
            list.AddRange(NotesTools.Create(notes));
            list.AddRange(ScreenTools.Create(paths));
            list.AddRange(SelfTools.Create());
            list.AddRange(UndoTools.Create(undo));      // self 카테고리 — 마스코트 자신의 작업 이력
            list.AddRange(RoutineTools.Create(routines, recent, dispatcher, registry));   // self — 저장된 명령 묶음
            list.AddRange(NetworkTools.Create());
            return list;
        }
    }
}
