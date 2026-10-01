// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/ExternalLinks.cs
// 메인 씬에서 외부 창(브라우저 링크·탐색기 폴더)을 여는 단일 창구(K3 후속) — 열기 직전에 메인 창의 최상위를 내려, 뜬 창이 최상위 전체 화면
// 투명 창 아래에 깔리지 않게 한다. 되돌리기(설정창 닫힘·포커스 복귀)는 ExternalLinkTopmostGuard가 Layout/ExternalLinkTopmostRule로 판정한다.
// 업데이트 탭 [변경 내용 보기]·가이드 '웹 문서 열기'·TMP 링크(TMPLinkManager)·캐릭터 [폴더 열기]·자비스 탭 [파일 편집](메모장)이 쓴다.
// 인트로 씬은 IntroTopmostRule을 따로 쓴다.
// EN: Single entry for opening external windows (browser links, Explorer folders) from the main scene (K3 follow-up): lowers the
//     main window's topmost flag first so the new window is not buried under the full-screen overlay; ExternalLinkTopmostGuard restores it.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>외부 링크 열기 — 최상위를 먼저 내리고 연다(브라우저가 뜬 뒤에 내리면 HWND_NOTOPMOST가 우리 창을 그 위에 둔다).</summary>
    public static class ExternalLinks
    {
        /// <summary>기본 브라우저로 url을 연다(Application.OpenURL). 빈 주소는 무시한다. 열기 전에 최상위를 내린다.</summary>
        public static void OpenUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            BeforeExternalWindow();
            Application.OpenURL(url.Trim());
        }

        /// <summary>외부 창(탐색기 등)을 직접 띄우기 직전에 부른다 — 최상위를 내린다. 가드가 없으면(인트로·에디터 초기화 전) 아무것도 하지 않는다.</summary>
        public static void BeforeExternalWindow()
        {
            var guard = ExternalLinkTopmostGuard.Current;
            if (guard != null) guard.OnLinkOpened();
        }
    }
}
