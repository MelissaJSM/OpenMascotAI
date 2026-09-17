// ──────────────────────────────────────────────────────────────────────────────
// GUI/TextManager.cs
// 씬에 배선된 TMP_Text 참조 보관소(UISettingEnums.TextsEnum 인덱스 배열 + 말풍선 텍스트).
// GameManager.TextManager로 노출되며 PanelManager(말풍선 본문)·SideBarManager(슬라이더 값 라벨)·
// SettingsBindingInstaller(폰트 크기 미리보기)가 읽는다. 로직 없음 — 참조만.
// EN: Scene-wired registry of TMP_Text components indexed by UISettingEnums.TextsEnum, plus the
//     speech-bubble text. Read through GameManager.TextManager by PanelManager/SideBarManager.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace OpenMascotAI.GUI
{
    /// <summary>
    /// UI 텍스트 요소들을 중앙에서 관리하는 매니저 클래스입니다.
    /// 설정창, 상태 표시, 대화창 등의 텍스트 컴포넌트에 접근할 수 있는 참조를 제공합니다.
    /// </summary>
    public class TextManager : MonoBehaviour
    {
        #region Inspector Fields (인스펙터 설정)

        /// <summary>TextsEnum 인덱스 순서의 텍스트 배열. 결번 슬롯은 null이므로 소비자는 인덱스·널 가드 필수.</summary>
        [Tooltip("관리할 TMP_Text 리스트 (UISettingEnums.TextsEnum 순서와 일치해야 함)")]
        [SerializeField] private List<TMP_Text> texts;

        /// <summary>말풍선 본문 텍스트 — 폰트 크기 슬라이더 미리보기가 fontSize를 직접 바꾼다.</summary>
        [Tooltip("대화창(말풍선)에 표시되는 텍스트 컴포넌트")]
        [SerializeField] private TMP_Text talkText;

        #endregion

        #region Public Properties (공개 속성)

        /// <summary>
        /// 등록된 모든 텍스트 컴포넌트 리스트를 반환합니다.
        /// </summary>
        public List<TMP_Text> Texts => texts;

        /// <summary>
        /// 대화창 텍스트 컴포넌트를 반환합니다.
        /// </summary>
        public TMP_Text TalkText => talkText;

        #endregion
    }
}
