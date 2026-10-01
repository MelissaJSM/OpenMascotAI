// ──────────────────────────────────────────────────────────────────────────────
// GUI/Window/WindowChrome.cs
// 설정/로그/매핑 창 크롬(타이틀바·✕)의 동작부 — 씬에 베이크된 CloseButton에 리스너를 걸어 WindowAnimator.Hide 뒤
// CloseAction을 실행한다. CloseAction은 UiRuntimeBootstrap.Windows가 각 창의 기존 닫기 메서드로 배선한다.
// 닫기 전 확인(BeforeClose — 설정창의 미저장 변경 확인 카드, C3)과 Esc 같은 코드 경로의 닫기(RequestClose, C13)도 여기서 한 줄로 지난다.
// EN: Behaviour half of the baked window chrome — binds the close button to WindowAnimator.Hide followed by the
//     installer-provided CloseAction.
// ──────────────────────────────────────────────────────────────────────────────
using UnityEngine;

namespace OpenMascotAI.GUI.Window
{
    /// <summary>다크 커스텀 창 크롬의 **동작부**: ✕ 닫기 배선.
    /// 구조(ChromeShadow/ChromeBg/ChromeTitleBar/Title/Close)는 5차 T6에서 씬에 베이크됐고
    /// 생성 코드 Build()는 T9에서 제거됐다 — 이제 이 컴포넌트는 직렬화된 CloseButton에
    /// 리스너를 걸 뿐이다. Title은 씬에 저장된 직렬화 값이라 유지(감사가 참조).
    /// ✕ 닫기는 WindowAnimator.Hide 완료 후 CloseAction 실행 — 애니메이터가 SetActive(false)를 **끝낸 뒤** 콜백을 부르므로(D33),
    /// CloseAction의 기존 닫기 메서드가 SetActive(false)를 또 불러도 무해(이미 비활성).</summary>
    public class WindowChrome : MonoBehaviour
    {
        /// <summary>창 제목(씬 직렬화 값) — 런타임에서 그리지 않고 베이커 감사만 참조한다.</summary>
        public string Title = "";
        /// <summary>크롬 ✕ 버튼 — 베이크 시 할당. Awake에서 리스너 바인딩.</summary>
        public UnityEngine.UI.Button CloseButton;
        /// <summary>✕ 클릭 시 실행 — 설치기가 기존 닫기 경로로 배선. null이면 애니메이터 Hide→SetActive(false).</summary>
        public System.Action CloseAction;
        /// <summary>
        /// 닫기 직전 확인(C3) — false를 돌려주면 닫지 않는다(퇴장 애니메이션도 시작하지 않는다). 인자는 Esc로 닫으려는가.
        /// 설정창은 미저장 변경이 있으면 여기서 확인 카드를 띄우고 false를 돌려준다. null이면 늘 닫는다.
        /// </summary>
        public System.Func<bool, bool> BeforeClose;

        // 리스너 이중 등록 가드 — 비활성 패널은 첫 활성화까지 Awake가 지연되므로 Awake가
        // 여러 경로와 겹치지 않게 한 번만 등록한다.
        // 비직렬화 인스턴스 필드 — 도메인 리로드 후 항상 false로 시작.
        bool _closeBound;

        /// <summary>✕ 버튼에 OnCloseClicked를 한 번만 등록한다.</summary>
        void Awake()
        {
            if (CloseButton != null && !_closeBound)
            {
                CloseButton.onClick.AddListener(OnCloseClicked);
                _closeBound = true;
            }
        }

        /// <summary>✕ 클릭 — RequestClose(Esc 아님).</summary>
        void OnCloseClicked() => RequestClose(false);

        /// <summary>
        /// ✕와 같은 닫기(C13 Esc 경로도 이것을 부른다) — BeforeClose가 막지 않으면 WindowAnimator가 있을 때 퇴장 애니메이션 뒤 CloseAction,
        /// 없으면 즉시 SetActive(false)+CloseAction. 이미 꺼진 창이면 아무것도 하지 않는다.
        /// </summary>
        public void RequestClose(bool fromEscape)
        {
            if (!gameObject.activeInHierarchy) return;
            if (BeforeClose != null && !BeforeClose(fromEscape)) return;
            var anim = GetComponent<WindowAnimator>();
            if (anim != null)
                anim.Hide(() => CloseAction?.Invoke());
            else
            {
                gameObject.SetActive(false);
                CloseAction?.Invoke();
            }
        }
    }
}
