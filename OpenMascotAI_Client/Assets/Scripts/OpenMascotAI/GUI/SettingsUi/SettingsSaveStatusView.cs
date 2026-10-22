// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/SettingsSaveStatusView.cs
// 설정창 하단 줄과 닫기 확인 카드의 표시기(C3·C16) — 미저장 변경(Draft≠Current, 설정창 밖 기록 필드 제외 + 3D 뷰 편집)을 사용자 조작 직후·1초마다
// 다시 재서 확인 버튼 강조·"저장하지 않은 변경이 있어요"를 그리고(판정은 Layout/SettingsFooterModel), 저장할 것이 없는 탭(잠금·도움말·정보·개발자 도구)과
// 인라인 확인 카드가 펼쳐진 동안(GUI/Widgets/InlineConfirmCard.AnyOpen — 카드에 [취소]가 따로 있다)은 확인·취소를 숨긴다(캐릭터 앱 C5, 스펙 2026-10-16
// character-app-ui §9-1 — 서버 연결 탭도 [확인]으로 저장한다). ✕·Esc로 닫으려 할 때 미저장 변경이 있으면 "저장하지 않고 닫을까요?" 카드([저장하고 닫기]/
// [버리기]/[계속 편집])를 띄운다.
// 씬 요소(BottomBar/SaveStatus, UnsavedCloseAlert)는 Editor/SettingsSaveUiBaker가 굽고, UiRuntimeBootstrap.Windows가 SettingPanel에 붙여 Bind한다.
// EN: Footer + close-confirm presenter for the settings window: re-measures unsaved changes after user input (and every second),
//     highlights OK / shows "unsaved changes" (SettingsFooterModel), hides OK/Cancel on tabs with nothing to save and while an inline
//     confirm card is open, and shows the "close without saving?" card. Scene parts baked by SettingsSaveUiBaker.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.GUI.CharacterUi;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using S = OpenMascotAI.Settings.SettingsService;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>
    /// 설정창 하단 줄·닫기 확인 카드. SettingPanel에 붙어 있어 창이 닫혀 있는 동안은 Update가 돌지 않는다(폴링 비용 없음).
    /// 미저장 판정은 JSON 비교라 매 프레임 하지 않는다 — 마우스 버튼을 떼거나 키·휠을 쓴 다음 프레임(값이 반영된 뒤), 그리고 1초마다 한 번.
    /// 표시·숨김은 SetActive만 쓴다(투명 창 알파 0 프레임 금지 규칙).
    /// </summary>
    public sealed class SettingsSaveStatusView : MonoBehaviour
    {
        /// <summary>하단 상태 문구(TMP) — BottomBar 직계.</summary>
        public const string StatusName = "SaveStatus";
        /// <summary>닫기 확인 카드 루트 — SettingPanel 직계(창 전체를 덮는 딤 + 가운데 카드).</summary>
        public const string AlertName = "UnsavedCloseAlert";
        /// <summary>카드 버튼 이름(Alert/Bottom 아래) — 계속 편집·버리기·저장하고 닫기.</summary>
        public const string KeepName = "KeepEditing", DiscardName = "Discard", SaveName = "SaveAndClose";

        /// <summary>미저장 변경을 다시 재는 최소 주기(초) — 사용자 조작이 없을 때의 백업(설정창 밖 기록·드래그 중 값 변화).</summary>
        const float FallbackInterval = 1f;

        SettingController _ctrl;
        Button _ok, _cancel;
        Image _okImage;
        Color _okBaseColor;
        TMP_Text _status;
        GameObject _alert;
        bool _dirty;
        bool? _appliedOkInteractable;   // 이 표시기가 마지막으로 정한 확인 버튼 잠금(null = 아직 안 씀)
        int _checkAtFrame = -1;
        float _nextFallback;

        /// <summary>미저장 변경이 있는가(마지막으로 잰 값).</summary>
        public bool Dirty => _dirty;

        /// <summary>닫기 확인 카드가 떠 있는가.</summary>
        public bool AlertVisible => _alert != null && _alert.activeSelf;

        /// <summary>
        /// 참조를 찾아 카드 버튼을 배선한다. settingRt는 SettingPanel. 상태 문구·카드가 없으면(베이크 전 씬) 그 부분만 빠지고
        /// 확인 강조·버튼 숨김은 계속한다 — 카드가 없으면 닫기 확인 없이 닫는다(AllowClose가 true).
        /// </summary>
        public void Bind(SettingController ctrl, RectTransform settingRt)
        {
            _ctrl = ctrl;
            _ok = ctrl != null ? ctrl.RightButton : null;
            _cancel = ctrl != null ? ctrl.CancelButton : null;
            _okImage = _ok != null ? _ok.GetComponent<Image>() : null;
            if (_okImage != null) _okBaseColor = _okImage.color;

            var bottomBar = _ok != null ? _ok.transform.parent : null;
            _status = bottomBar != null ? bottomBar.Find(StatusName)?.GetComponent<TMP_Text>() : null;
            if (_status == null)
                Debug.LogWarning("[SettingsSaveStatus] BottomBar/" + StatusName + " 없음(SettingsSaveUiBaker 재실행 필요) — 상태 문구 생략");

            _alert = settingRt != null ? settingRt.Find(AlertName)?.gameObject : null;
            if (_alert != null)
            {
                _alert.SetActive(false);
                WireAlertButton(KeepName, HideAlert);
                WireAlertButton(DiscardName, () => { HideAlert(); _ctrl?.DiscardAndClose(); });
                WireAlertButton(SaveName, () => { HideAlert(); _ctrl?.SaveAndClose(); });
                var close = _alert.transform.Find("Alert/DialogClose")?.GetComponent<Button>();
                if (close != null) { close.onClick = new Button.ButtonClickedEvent(); close.onClick.AddListener(HideAlert); }
            }
            else Debug.LogWarning("[SettingsSaveStatus] " + AlertName + " 없음(SettingsSaveUiBaker 재실행 필요) — 닫기 확인 없이 닫는다");
        }

        /// <summary>카드 버튼 하나 — 영속 호출이 남아 있어도 딸려 오지 않게 이벤트 인스턴스째 교체한 뒤 건다.</summary>
        void WireAlertButton(string name, System.Action run)
        {
            var b = _alert.transform.Find("Alert/Bottom/" + name)?.GetComponent<Button>();
            if (b == null) { Debug.LogWarning("[SettingsSaveStatus] 카드 버튼 없음: " + name); return; }
            b.onClick = new Button.ButtonClickedEvent();
            b.onClick.AddListener(() => run());
        }

        /// <summary>
        /// 닫아도 되는가(SettingController.ConfirmCloseAllowed). 카드가 떠 있으면 Esc는 카드를 접고(계속 편집) ✕는 그대로 둔다 — 둘 다 false.
        /// 미저장 변경이 있으면 카드를 띄우고 false, 없으면 true. 카드가 없는 씬이면 늘 true.
        /// </summary>
        public bool AllowClose(bool fromEscape)
        {
            if (_alert == null) return true;
            if (AlertVisible)
            {
                if (fromEscape) HideAlert();
                return false;
            }
            Refresh();
            if (!_dirty) return true;
            ShowAlert();
            return false;
        }

        /// <summary>창을 열었을 때 — 지난번 카드를 접고 하단 줄을 새로 그린다.</summary>
        public void OnOpened()
        {
            HideAlert();
            Refresh();
        }

        /// <summary>창이 닫힐 때(확인·취소·잠금 공통) — 카드를 접는다.</summary>
        public void OnClosed() => HideAlert();

        /// <summary>미저장 변경을 다시 재고 하단 줄에 반영한다.</summary>
        public void Refresh()
        {
            _dirty = MeasureDirty();
            _nextFallback = Time.unscaledTime + FallbackInterval;
            int tab = _ctrl != null ? _ctrl.CurrentTab : 0;
            Apply(SettingsFooterModel.Decide(
                noSaveTab: SettingController.IsNoSaveTab(tab),
                confirmOpen: InlineConfirmCard.AnyOpen(),   // 펼친 확인 카드에 [취소]가 따로 있다 — 하단 [취소]까지 두 벌로 보이지 않게(스펙 §9-1 ⑥⑩)
                dirty: _dirty));
        }

        /// <summary>Draft가 Current와 다른가(설정창 밖 기록 필드 제외) 또는 3D 뷰를 바꿨는가 — 캐릭터 카드는 부트스트랩 뒤쪽에서 생겨 그때그때 찾는다.</summary>
        bool MeasureDirty()
        {
            if (_ctrl == null || !_ctrl.SettingsOpen) return false;
            if (S.HasUnsavedChanges()) return true;
            CharacterCardController card = GameManager.Instance != null ? GameManager.Instance.CharacterCard : null;
            return card != null && card.HasPendingViewEdits;
        }

        /// <summary>판정 결과를 버튼·문구에 칠한다.</summary>
        void Apply(SettingsFooterState state)
        {
            if (_ok != null)
            {
                if (_ok.gameObject.activeSelf != state.ShowButtons) _ok.gameObject.SetActive(state.ShowButtons);
                // 잠금은 매번 다시 걸고, 풀기는 이 표시기가 잠갔던 것을 풀 때만 한다 — 1초 주기 재측정이 다운로드 중 잠금
                // (PanelManager.DataDownLoadLock)이나 잠금 화면(LockOfPanel)이 건 interactable=false를 풀어 버리지 않게.
                if (!state.OkInteractable) _ok.interactable = false;
                else if (_appliedOkInteractable == false) _ok.interactable = true;
                _appliedOkInteractable = state.OkInteractable;
                if (_okImage != null) _okImage.color = state.OkHighlighted ? UiTheme.Accent : _okBaseColor;
            }
            if (_cancel != null && _cancel.gameObject.activeSelf != state.ShowButtons) _cancel.gameObject.SetActive(state.ShowButtons);
            if (_status != null)
            {
                var text = SettingsFooterModel.StatusText(state.Status);
                _status.text = text;
                _status.color = state.Status == SettingsFooterStatus.Unsaved ? UiTheme.Warning : UiTheme.TextSecondary;
                bool show = !string.IsNullOrEmpty(text);
                if (_status.gameObject.activeSelf != show) _status.gameObject.SetActive(show);
            }
        }

        /// <summary>카드를 띄운다 — 창 안에서 맨 위(제목줄 바로 아래 형제)로.</summary>
        void ShowAlert()
        {
            if (_alert == null) return;
            _alert.SetActive(true);
        }

        /// <summary>카드를 접는다(계속 편집).</summary>
        void HideAlert()
        {
            if (_alert != null && _alert.activeSelf) _alert.SetActive(false);
        }

        /// <summary>창이 열려 있는 동안 — 마우스를 떼거나 키·휠을 쓴 다음 프레임(값이 위젯→Draft로 반영된 뒤)과 1초마다 다시 잰다.</summary>
        void Update()
        {
            if (_ctrl == null || !_ctrl.SettingsOpen) return;
            if (Input.GetMouseButtonUp(0) || Input.GetMouseButtonUp(1) || Input.anyKeyDown || Input.mouseScrollDelta.y != 0f)
                _checkAtFrame = Time.frameCount + 1;
            if ((_checkAtFrame >= 0 && Time.frameCount >= _checkAtFrame) || Time.unscaledTime >= _nextFallback)
            {
                _checkAtFrame = -1;
                Refresh();
            }
        }
    }
}
