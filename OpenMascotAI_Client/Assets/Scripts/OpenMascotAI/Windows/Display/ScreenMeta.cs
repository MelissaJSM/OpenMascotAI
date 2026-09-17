// ──────────────────────────────────────────────────────────────────────────────
// Windows/Display/ScreenMeta.cs
// 리얼톡 observe 패킷에 실리는 활성 창 메타(프로세스명·제목) 값 형식. ForegroundProbe가 만들고 DesktopObserver → ServerClient가 보낸다.
// EN: Value type carrying the foreground window's process name and title for the observe packet. Built by
//     ForegroundProbe, passed through DesktopObserver.OnScreenChanged to ServerClient.
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Windows.Display
{
    /// <summary>
    /// 캡처 시점의 활성 창 정보 — observe 패킷의 process·title 필드(스펙 2026-09-02 §4-2).
    /// 둘 다 빈 문자열이면 서버는 '메타 없음'으로 보고 예산·dHash만 적용한다.
    /// </summary>
    [Serializable]
    public struct ScreenMeta
    {
        /// <summary>활성 창 프로세스의 실행 파일 이름(확장자 없음). 소문자 필드명 = JSON 키.</summary>
        public string process;
        /// <summary>활성 창 제목(200자 절단).</summary>
        public string title;

        /// <summary>null은 빈 문자열로 정규화한다(서버의 '메타 없음' 판정이 빈 문자열 기준이라).</summary>
        public ScreenMeta(string process, string title)
        {
            this.process = process ?? "";
            this.title = title ?? "";
        }

        /// <summary>메타 없음(둘 다 빈 문자열).</summary>
        public static ScreenMeta Empty => new ScreenMeta("", "");
    }
}
