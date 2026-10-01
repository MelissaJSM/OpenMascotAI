// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/EscapeKeyRouter.cs
// Esc 키로 맨 위의 것을 닫는다(C13) — 위에 그려지는 순서대로 가이드 뷰어(✕와 같은 GuideViewer.Hide) → 팝업(Dimmers 아래 맨 위 팝업의 ✕
// = 취소 쪽, 부트스트랩 WirePopupCloses 배선) → 맨 위 창(설정·로그·캐릭터 매핑, 크롬 ✕와 같은 WindowChrome.RequestClose라 설정창의 미저장
// 확인 카드도 지나고, 카드가 떠 있으면 Esc는 카드를 접는다) → 말풍선(✕와 같은 ServerClient.ForceStopResponse).
// 컨텍스트 메뉴·자비스 확인 패널·잠금 화면·캡처 영역 선택·펼친 드롭다운·설정창 단축키 행의 키 입력받기(F8/C9)처럼 Esc를 스스로 처리하는 것이 떠 있으면 손대지 않는다
// (판정은 Layout/EscapeCloseRule). 그들보다 먼저 돌아(실행 순서 -50) 같은 Esc를 보고 닫히기 전 상태로 판정한다. 입력창의 글은 지우지 않는다.
// UiRuntimeBootstrap.Windows(InstallEscapeRouter)가 GameManager GO에 붙여 Bind한다.
// EN: Routes the Esc key to the topmost thing, in drawing order: the guide viewer (same as its ✕), a Dimmers popup (its ✕ = cancel),
//     the topmost window (same path as its ✕, so the settings unsaved-changes card still applies), then the speech balloon;
//     stays out of the way while an overlay that handles Esc itself is up. Runs before them (order -50).
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using OpenMascotAI.GUI.Window;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>
    /// Esc 라우터. 레거시 Input으로 읽는다(투명 창 호환 — 컨텍스트 메뉴·자비스 확인 패널과 같은 선례). 기본 실행 순서(0)인 메뉴·패널보다 먼저 돌아야
    /// "메뉴가 Esc로 닫힌 직후 같은 프레임에 창까지 닫히는" 일이 없다 — 그래서 -50.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class EscapeKeyRouter : MonoBehaviour
    {
        // 창 식별자(EscapeCloseRule에 넘기는 값)
        const int SettingsId = 1, LogId = 2, MappingId = 3;

        GameManager _gm;
        RectTransform _setting, _log, _mapping, _bubble;
        Transform _dimmers;
        GameObject _lockPanel;
        readonly EscapeWindow[] _windows = new EscapeWindow[3];

        /// <summary>창·말풍선·팝업 컨테이너·잠금 패널 참조를 받는다(없는 것은 대상에서 빠진다).</summary>
        public void Bind(GameManager gm, RectTransform settingRt, RectTransform logRt, RectTransform mappingRt,
            RectTransform bubble, Transform dimmers, GameObject lockPanel)
        {
            _gm = gm;
            _setting = settingRt;
            _log = logRt;
            _mapping = mappingRt;
            _bubble = bubble;
            _dimmers = dimmers;
            _lockPanel = lockPanel;
        }

        /// <summary>Esc를 누른 프레임에만 판정·실행한다.</summary>
        void Update()
        {
            if (!Input.GetKeyDown(KeyCode.Escape)) return;
            var popup = TopPopup();
            var target = EscapeCloseRule.Decide(OverlayOwnsEscape(), OpenMascotAI.GUI.Guide.GuideViewer.IsOpen, popup != null,
                CollectWindows(), BalloonOpen());
            switch (target.Kind)
            {
                case EscapeTargetKind.Guide: OpenMascotAI.GUI.Guide.GuideViewer.Hide(); break;   // 뷰어 ✕와 같은 경로
                case EscapeTargetKind.Popup: ClosePopup(popup); break;
                case EscapeTargetKind.Window: CloseWindow(target.WindowId); break;
                case EscapeTargetKind.Balloon: CloseBalloon(); break;
            }
        }

        /// <summary>
        /// Esc를 스스로 처리하는 것 — 컨텍스트 메뉴, 자비스 확인 패널(Esc = 아니오), 잠금 화면, 캡처 영역 선택(Esc = 취소),
        /// 펼쳐진 드롭다운 목록(Esc = 목록만 접기, TMP_Dropdown 취소 처리). 이때 라우터까지 움직이면 같은 Esc로 둘이 닫힌다.
        /// 가이드 뷰어·Dimmers 팝업은 Esc를 스스로 받지 않으므로 여기가 아니라 라우터가 닫는 대상이다(EscapeCloseRule).
        /// </summary>
        bool OverlayOwnsEscape()
        {
            if (OpenMascotAI.GUI.Widgets.ContextMenu.IsOpen) return true;   // UnityEngine.ContextMenu(특성)와 이름이 겹친다 — 전체 이름으로
            if (_lockPanel != null && _lockPanel.activeInHierarchy) return true;
            var jarvis = _gm != null ? _gm.JarvisHost : null;
            if (jarvis != null && jarvis.HasPendingConfirm) return true;
            var snipping = _gm != null ? _gm.SnippingOverlay : null;
            if (snipping != null && snipping.IsSelecting) return true;
            // 설정창 단축키 행이 키를 입력받는 중(F8/C9) — 그때의 Esc는 입력받기 취소다(그 행이 처리한다). 취소 직후 Esc를 아직 누르고 있는 동안도 포함한다.
            if (OpenMascotAI.GUI.SettingsUi.HotkeyRowsController.OwnsEscape) return true;
            // 드롭다운 목록은 이벤트 시스템(실행 순서 0)이 이번 프레임에 Esc로 접는다 — 여기서는 펼쳐져 있는지만 본다(Esc를 누른 프레임에만 찾는다).
            foreach (var dd in Object.FindObjectsByType<TMPro.TMP_Dropdown>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (dd.IsExpanded) return true;
            return false;
        }

        /// <summary>떠 있는 팝업 중 맨 위(Dimmers 아래 켜진 것 중 형제 순서가 가장 큰 것) — 없으면 null.</summary>
        Transform TopPopup()
        {
            if (_dimmers == null) return null;
            for (int i = _dimmers.childCount - 1; i >= 0; i--)
            {
                var child = _dimmers.GetChild(i);
                if (child.gameObject.activeSelf) return child;
            }
            return null;
        }

        /// <summary>
        /// 팝업을 그 팝업의 ✕(Alert/DialogClose)로 닫는다 — 부트스트랩(WirePopupCloses)이 배선한 "팝업 끄기 + 정리" 경로라 취소와 같다
        /// (초기화·잠금 같은 확인 팝업은 아무것도 하지 않고 닫히고, 비밀번호 변경 팝업은 입력칸까지 비운다). ✕가 없거나 누를 수 없으면 두고 본다.
        /// </summary>
        void ClosePopup(Transform popup)
        {
            var closeTr = popup != null ? popup.Find("Alert/DialogClose") : null;
            var close = closeTr != null ? closeTr.GetComponent<Button>() : null;
            if (close != null && close.isActiveAndEnabled && close.interactable) close.onClick.Invoke();
            else if (popup != null) Debug.LogWarning("[EscapeKeyRouter] 팝업 '" + popup.name + "'에 누를 수 있는 Alert/DialogClose가 없어 Esc로 닫지 않는다");
        }

        /// <summary>세 창의 열림·쌓인 순서(같은 캔버스 아래 형제 순서 — 클수록 위).</summary>
        EscapeWindow[] CollectWindows()
        {
            var settings = _gm != null ? _gm.SettingController : null;
            var log = _gm != null ? _gm.LogController : null;
            _windows[0] = new EscapeWindow(SettingsId, _setting != null && settings != null && settings.SettingsOpen, Order(_setting));
            _windows[1] = new EscapeWindow(LogId, _log != null && log != null && log.LogsOpen, Order(_log));
            _windows[2] = new EscapeWindow(MappingId, _mapping != null && _mapping.gameObject.activeSelf, Order(_mapping));
            return _windows;
        }

        /// <summary>형제 순서(없으면 -1).</summary>
        static int Order(RectTransform rt) => rt != null ? rt.GetSiblingIndex() : -1;

        /// <summary>말풍선이 떠 있는가.</summary>
        bool BalloonOpen() => _bubble != null && _bubble.gameObject.activeInHierarchy;

        /// <summary>창 하나를 ✕와 같은 경로로 닫는다(설정창은 미저장 확인 카드를 지난다).</summary>
        void CloseWindow(int id)
        {
            var rt = id == SettingsId ? _setting : id == LogId ? _log : _mapping;
            var chrome = rt != null ? rt.GetComponent<WindowChrome>() : null;
            if (chrome != null) chrome.RequestClose(true);
        }

        /// <summary>말풍선 ✕와 같은 동작 — 진행 중인 답을 멈추고 말풍선을 닫는다.</summary>
        void CloseBalloon()
        {
            var server = _gm != null ? _gm.ServerClient : null;
            if (server != null) server.ForceStopResponse();
        }
    }
}
