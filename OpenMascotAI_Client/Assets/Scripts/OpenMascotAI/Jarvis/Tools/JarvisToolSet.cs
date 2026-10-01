// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/Tools/JarvisToolSet.cs
// 자비스 클라이언트 실행 도구의 조립 지점 — 카테고리별 *Tools.Create()를 한 목록으로 모은다.
// JarvisHost.Bind가 CreateAll 결과를 JarvisToolRegistry에 등록하고, 디스패처가 서버의 tool_call로 찾아 실행한다.
// 서버가 S9에서 카탈로그에서 뺀 도구(지원 중단 — RetiredTools)는 여기서도 등록하지 않는다. 그 목록은 저장 루틴 표시(자비스 탭 '지원 중단')와
// 루틴 러너의 안내가 쓴다.
// EN: Assembles every client-side Jarvis tool (one *Tools.Create() per category) into the list that
//     JarvisHost.Bind registers in JarvisToolRegistry. Stores are passed as getters so Bind order does not matter.
//     Tools the server catalog retired in S9 are not registered; RetiredTools names them for saved-routine labels.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;

namespace OpenMascotAI.Jarvis.Tools
{
    /// <summary>도구 조립 지점 — JarvisHost.Bind가 여기서 만든 목록을 레지스트리에 등록한다.</summary>
    public static class JarvisToolSet
    {
        /// <summary>
        /// 지원 중단 도구(S9) — 서버 카탈로그가 뺀 도구 3개. 클라에서도 늘 미지원으로만 답하던 것들이다(Win+V 기록은 데스크톱 앱이 못 읽고,
        /// OCR 엔진을 싣지 않았고, 야간 모드는 공개 API가 없다). 예전에 저장한 루틴에 남아 있을 수 있어 이름만 남긴다 —
        /// 그런 루틴은 서버가 예약을 거부하고(모르는 도구), 자비스 탭 목록은 '지원 중단'을 표시하며, 실행하면 그 단계만 안내하고 넘어간다.
        /// </summary>
        public static readonly string[] RetiredTools = { "clipboard_history", "ocr_active_window", "set_night_light" };

        /// <summary>지원 중단 도구 이름인가(대소문자 구분 — 도구 이름은 카탈로그 철자 그대로).</summary>
        public static bool IsRetired(string name) => name != null && Array.IndexOf(RetiredTools, name) >= 0;

        /// <summary>
        /// 서버 카탈로그(Core/jarvis/catalog.py)의 클라 실행 카테고리 전부를 여기서 조립한다(memory는 서버 실행 도구만 있어 클라 도구가 없다).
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
            list.AddRange(FileViewTools.Create(paths));   // file — 그림 파일 보여 주기(view_file 이미지 첨부, S9)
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
