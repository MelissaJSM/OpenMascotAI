using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI
{
    /// <summary>UiRuntimeBootstrap의 창(설정·로그·매핑) 배선 — 크롬 닫기·위치 복원·리사이즈 그립·팝업 ✕·CanvasGroup 확보 부분(partial).</summary>
    public static partial class UiRuntimeBootstrap
    {
        /// <summary>
        /// 창 델리게이트 배선. 컴포넌트·크롬 구조·CloseButton 참조는 T6이 구웠으므로
        /// GetComponent로 취득만 한다(AddComponent·chrome.Build() 없음 — 구조는 씬이 출처).
        /// 배선하는 것은 비직렬화 2종뿐: WindowChrome.CloseAction(System.Action)과
        /// 저장 위치 복원(settings.json의 Windows 섹션 조회 — 런타임 상태).
        /// </summary>
        /// <returns>창 패널 RectTransform (결손 시 null).</returns>
        static RectTransform AttachWindow(PanelManager pm, int panelIndex, string label,
            System.Action close)
        {
            var panel = PanelGo(pm, panelIndex);
            if (panel == null)
            {
                Debug.LogError($"[UiBootstrap] {label} 창 패널 미배선 (Panels[{panelIndex}]) — 배선 생략");
                return null;
            }

            var chrome = panel.GetComponent<WindowChrome>();
            if (chrome != null) chrome.CloseAction = close;
            else Debug.LogError($"[UiBootstrap] {label} 창 WindowChrome 없음 — ✕ 닫기 배선 생략");

            var win = panel.GetComponent<DraggableWindow>();
            if (win != null)
            {
                // 저장 위치/크기 복원 — 저장값(settings.json)은 씬에 구울 수 없다(런타임 필수).
                // 패널이 비활성이라 OnEnable이 아직 안 돌았어도 안전(내부 rect 지연 획득).
                win.RestoreSavedPosition();
            }
            else Debug.LogError($"[UiBootstrap] {label} 창 DraggableWindow 없음 — 드래그/위치 복원 생략");

            if (panel.GetComponent<WindowAnimator>() == null)
                Debug.LogWarning($"[UiBootstrap] {label} 창 WindowAnimator 없음 — 등장/퇴장 애니메이션 생략");

            return (RectTransform)panel.transform;
        }

        static void PreAttachCanvasGroup(PanelManager pm, int panelIndex)
        {
            var panel = PanelGo(pm, panelIndex);
            if (panel != null) GetOrAddCanvasGroup(panel);
        }

        static CanvasGroup GetOrAddCanvasGroup(GameObject go)
        {
            var cg = go.GetComponent<CanvasGroup>();
            return cg != null ? cg : go.AddComponent<CanvasGroup>();
        }

        /// <summary>
        /// 리사이즈 그립 배선. 씬 실측: 창 직계 "ResizeGrip"에 WindowResizeGrip이 있고
        /// Target/Window/MinSize는 전부 직렬화 완료(설정 720×450 / 로그 560×400).
        /// 비직렬화분은 두 가지뿐 — System.Action인 OnResized(리사이즈 후 화면 재클램프)와
        /// ClickThroughController.ResizeGrips 등록(드래그가 그립 rect를 벗어나도 창을
        /// 인터랙티브 유지). 직렬화분은 결손 시에만 보정한다.
        /// </summary>
        static void WireResizeGrip(RectTransform windowRt, ClickThroughController clickThrough,
            string label)
        {
            if (windowRt == null) return;
            var gripTr = windowRt.Find("ResizeGrip");
            var grip = gripTr != null ? gripTr.GetComponent<WindowResizeGrip>() : null;
            if (grip == null)
            {
                Debug.LogError($"[UiBootstrap] {label} 창 ResizeGrip 미발견 — 크기 조절 불능");
                return;
            }
            var win = windowRt.GetComponent<DraggableWindow>();
            if (grip.Target == null) grip.Target = windowRt;       // 직렬화 결손 보정
            if (grip.Window == null) grip.Window = win;            // 직렬화 결손 보정
            if (win != null) grip.OnResized = win.ClampNowToScreen;
            if (clickThrough != null) clickThrough.ResizeGrips.Add(grip);
        }

        /// <summary>
        /// 팝업 ✕(DialogClose) 재배선. DarkDialog.CreateClose가 만든 버튼의 onClick은
        /// AddListener라 직렬화되지 않는다 — 씬 실측으로 m_PersistentCalls가 8건 전부
        /// 빈 배열임을 확인했다(= 이 배선이 유일한 동작 경로).
        ///
        /// 경로: &lt;팝업 루트&gt;/Alert/DialogClose (씬 YAML 실측 — Dimmers 하위 6종 +
        /// 로그창 팝업 2종 = 8건). 동작은 DarkDialog와 동일하게 "팝업 SetActive(false)
        /// → onClose" 순서.
        ///
        /// LockPasswordChange만 onClose를 갖는다: 잠금 메뉴 재표시 없이 입력 3종 클리어
        /// + 오류 문구 숨김 + IME 해제만 수행(4차 리뷰 반영).
        ///
        /// **클릭스루 등록도 여기서 함께 한다** — 4차 F3에서 Dimmers가 SettingPanel을 떠나
        /// TotalCanvas 직계로 독립하면서, 트레이로 팝업만 띄웠을 때 설정 창 rect가 덮어주던
        /// 인터랙티브 판정이 사라졌다. 팝업은 풀스트레치라 활성 시 화면 전체를 덮으므로
        /// 개별 Register가 모달 정합(뒤 클릭 차단)을 만든다. 비활성 팝업은
        /// activeInHierarchy 가드로 판정에서 자연 제외된다.
        /// (Dimmers 루트 자체는 등록하지 않는다 — 항상 활성이라 화면이 영구
        /// 인터랙티브해져 데스크톱 클릭 통과가 죽는다.)
        /// </summary>
        static void WirePopupCloses(Transform dimmers, RectTransform logRt, LockController lockCtrl,
            LogController logCtrl, ClickThroughController clickThrough)
        {
            if (dimmers != null)
            {
                for (int i = 0; i < dimmers.childCount; i++)
                {
                    var popup = dimmers.GetChild(i);
                    if (clickThrough != null) clickThrough.Register(popup as RectTransform);
                    System.Action onClose = popup.name == "LockPasswordChange" && lockCtrl != null
                        ? lockCtrl.ClearPasswordChangeInputs : null;
                    WireDialogClose(popup, "Dimmers/" + popup.name, onClose);
                }
            }
            else Debug.LogError("[UiBootstrap] Dimmers 미발견 — 팝업 ✕ 재배선·클릭스루 등록 전부 생략");

            // 로그 팝업 2종은 로그창 내부 모달로 남아 있다 (LogPanel 직계 — 씬 실측).
            if (logRt == null) return;
            WireDialogClose(logRt.Find("AllDeleteAlert"), "LogPanel/AllDeleteAlert", null);
            // 피드백 팝업은 닫을 때 입력칸을 비워야 한다. 구 스킨 ✕(Head/Exit)가 씬 배선으로
            // EndRightAlertPanel을 부르던 몫인데, 그 ✕가 DialogClose와 중복이라 제거되면서
            // 여기로 옮겨왔다. 없으면 다음에 열 때 이전 입력이 남는다.
            WireDialogClose(logRt.Find("FeedbackAlert"), "LogPanel/FeedbackAlert",
                logCtrl != null ? (System.Action)logCtrl.EndRightAlertPanel : null);
        }

        /// <summary>팝업 1개의 ✕ 배선. <paramref name="path"/>는 진단 전용 경로 문자열 —
        /// 5차 T6에서 이름 오인(Shutdown vs Subject)으로 직계 Find가 조용히 null을 반환해
        /// 삭제가 no-op이 된 사고가 있었다. **미발견은 절대 무성으로 넘기지 않는다** —
        /// 팝업 루트 자체가 없는 경우와 ✕만 없는 경우를 구분해 각각 남긴다.</summary>
        static void WireDialogClose(Transform popup, string path, System.Action onClose)
        {
            if (popup == null)
            {
                Debug.LogWarning($"[UiBootstrap] 팝업 루트 미발견 — {path} (✕ 배선 생략)");
                return;
            }
            var closeTr = popup.Find("Alert/DialogClose");
            var btn = closeTr != null ? closeTr.GetComponent<Button>() : null;
            if (btn == null)
            {
                Debug.LogError($"[UiBootstrap] '{path}/Alert/DialogClose' 미발견 — "
                               + "팝업 ✕ 배선 생략 (해당 팝업은 ✕로 닫히지 않는다)");
                return;
            }
            var popupGo = popup.gameObject;
            btn.onClick.AddListener(() =>
            {
                popupGo.SetActive(false);
                onClose?.Invoke();
            });
        }
    }
}
