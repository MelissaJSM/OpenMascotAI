// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/InstructionController.cs
// 가이드(도움말 디머)·About 패널의 켜기/끄기와 웹 설명서 열기(씬 컴포넌트). 트레이 메뉴(UiRuntimeBootstrap.Tray)와
// 씬 버튼 onClick이 부르고, GuideViewer는 OnInstructionWebSite를 "웹 문서 열기" 폴백으로 쓴다.
// EN: Toggles the help dimmer / About panel and opens the online manual. Invoked from the tray menu,
//     scene button onClick calls and GuideViewer's "open web" fallback.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>
    /// 도움말 및 정보(About Me) 패널을 제어하고 외부 웹사이트 연결 기능을 제공하는 컨트롤러입니다.
    /// </summary>
    public class InstructionController : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        [Header("Instruction Panels")]
        [Tooltip("도움말 화면의 배경 디머(Dimmer) 패널")]
        [SerializeField] private GameObject instructionDimmer;

        [Tooltip("개발자 정보(About Me) 패널")]
        [SerializeField] private GameObject instructionAboutMe;

        #endregion

        #region Panel Control (패널 제어)

        /// <summary>
        /// 도움말 패널(디머)을 활성화합니다.
        /// </summary>
        public void OnInstruction()
        {
            if (instructionDimmer != null)
                instructionDimmer.SetActive(true);
        }

        /// <summary>
        /// 도움말 패널(디머)을 비활성화합니다.
        /// </summary>
        public void OffInstruction()
        {
            if (instructionDimmer != null)
                instructionDimmer.SetActive(false);
        }

        /// <summary>
        /// 개발자 정보(About Me) 패널을 활성화하고, 도움말 패널은 닫습니다.
        /// </summary>
        public void OnInstructionAboutMe()
        {
            if (instructionAboutMe != null)
                instructionAboutMe.SetActive(true);
            OffInstruction();
        }

        /// <summary>
        /// 개발자 정보(About Me) 패널을 비활성화합니다.
        /// </summary>
        public void OffInstructionAboutMe()
        {
            if (instructionAboutMe != null)
                instructionAboutMe.SetActive(false);
        }

        #endregion

        #region External Links (외부 링크)

        /// <summary>
        /// 온라인 설명서(GitBook)를 기본 브라우저로 엽니다. 주소는 GuideSource가 한 곳에서 들고 있고,
        /// 현재 UI 언어(Loc.Language)에 맞는 판(ko/en)을 연다 — 옛 projectlucia_client 주소 잔재를 정리(2026-09-22).
        /// </summary>
        public void OnInstructionWebSite()
        {
            // 메인 창 최상위를 먼저 내려 브라우저가 그 아래 깔리지 않게 한다(ExternalLinks, K3 후속).
            ExternalLinks.OpenUrl(OpenMascotAI.Layout.GuideSource.SiteUrlFor(OpenMascotAI.Localization.Loc.Language));
        }

        #endregion
    }
}
