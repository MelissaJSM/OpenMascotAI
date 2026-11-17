// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/SettingsSaveStatusView.cs
// 설정창 하단 줄과 닫기 확인 카드의 표시기(C3·C16) — 미저장 변경(Draft≠Current, 설정창 밖 기록 필드 제외 + 3D 뷰 편집)을 사용자 조작 직후·1초마다
// 다시 재서 확인 버튼 강조·"저장하지 않은 변경이 있어요"를 그리고(판정은 Layout/SettingsFooterModel), 저장할 것이 없는 탭(잠금·도움말·정보·개발자 도구)과
// 인라인 확인 카드가 펼쳐진 동안(GUI/Widgets/InlineConfirmCard.AnyOpen — 카드에 [취소]가 따로 있다)은 확인·취소를 숨긴다 — Esc는 펼친 카드를 먼저 접고, 창을 열 때는
// 펼쳐 둔 카드를 모두 접는다(C5·C6 검토 후속 I2 — 펼친 채 닫으면 다시 열어도 하단 줄이 숨은 채였다)(캐릭터 앱 C5, 스펙 2026-10-16
// character-app-ui §9-1 — 서버 연결 탭도 [확인]으로 저장한다). ✕·Esc로 닫으려 할 때 미저장 변경이 있으면 "저장하지 않고 닫을까요?" 카드([저장하고 닫기]/
// [버리기]/[계속 편집])를 띄운다. [확인]이 화면 언어를 바꾸면 그 카드 껍데기를 복제한 '언어 바꾸기' 카드([취소]/[저장하고 다시 시작] — [버리기]는 숨김,
// 글은 Settings/ConfirmText)로 먼저 묻는다(§9-2 — 처음 물을 때 만든다). 두 카드는 불투명 판으로 보이게 딤을 더 어둡게 하고 판 위 그림자를 끈다(Bind 때 한 번 —
// GUI/Widgets/ModalCardLook, 캐릭터 앱 C9: 반투명처럼 보여 뒤 글이 비쳤다). 인라인 확인 카드는 이 창 안의 것만 센다(C5·C6 검토 후속 M1).
// 씬 요소(BottomBar/SaveStatus, UnsavedCloseAlert)는 Editor/SettingsSaveUiBaker가 굽고, UiRuntimeBootstrap.Windows가 SettingPanel에 붙여 Bind한다.
// EN: Footer + close-confirm presenter for the settings window: re-measures unsaved changes after user input (and every second),
//     highlights OK / shows "unsaved changes" (SettingsFooterModel), hides OK/Cancel on tabs with nothing to save and while an inline
//     confirm card is open, shows the "close without saving?" card, and asks before an OK that changes the UI language restarts the app.
//     Scene parts baked by SettingsSaveUiBaker.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.GUI.CharacterUi;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Layout;
using OpenMascotAI.Settings;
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
        /// <summary>언어 바꾸기 확인 카드 — 닫기 확인 카드를 런타임에 복제한 것(SettingPanel 직계, 닫기 확인 카드 바로 뒤 — 둘 다 제목줄 앞).</summary>
        public const string LanguageAlertName = "LanguageRestartAlert";
        /// <summary>언어 바꾸기 카드의 [저장하고 다시 시작] 폭(px) — 닫기 확인 카드 버튼(136)으로는 그 이름이 모자란다. [버리기]를 숨겨 가운데가 빈다.</summary>
        const float LanguageOkWidth = 200f;

        /// <summary>미저장 변경을 다시 재는 최소 주기(초) — 사용자 조작이 없을 때의 백업(설정창 밖 기록·드래그 중 값 변화).</summary>
        const float FallbackInterval = 1f;

        SettingController _ctrl;
        Button _ok, _cancel;
        Image _okImage;
        Color _okBaseColor;
        TMP_Text _status;
        GameObject _alert;
        GameObject _languageAlert;   // 언어 바꾸기 확인 카드(처음 물을 때 _alert를 복제해 만든다)
        bool _dirty;
        bool _saveFailed;   // 방금 [확인]이 설정 파일에 쓰지 못했다 — 하단 줄에 그 글을 보인다(K-10)
        bool? _appliedOkInteractable;   // 이 표시기가 마지막으로 정한 확인 버튼 잠금(null = 아직 안 씀)
        int _checkAtFrame = -1;
        float _nextFallback;

        /// <summary>미저장 변경이 있는가(마지막으로 잰 값).</summary>
        public bool Dirty => _dirty;

        /// <summary>닫기 확인 카드나 언어 바꾸기 확인 카드가 떠 있는가.</summary>
        public bool AlertVisible => (_alert != null && _alert.activeSelf) || (_languageAlert != null && _languageAlert.activeSelf);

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
                ModalCardLook.Apply(_alert);   // 불투명 판으로 — 언어 바꾸기 카드는 이 카드를 복제해 물려받는다(캐릭터 앱 C9)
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
        /// 닫아도 되는가(SettingController.ConfirmCloseAllowed) — 걸음은 Layout/SettingsFooterModel.CloseStep. 닫기 확인 카드가 떠 있으면 Esc는 카드를 접고(계속 편집)
        /// ✕는 그대로 둔다 — 둘 다 false. 인라인 확인 카드(설정 초기화 등)가 지금 탭에 펼쳐져 있으면 Esc는 그 카드만 접고 false(다음 Esc가 창을 닫는다 — C5·C6 검토 후속 I2),
        /// ✕는 그대로 닫으러 간다(펼쳐 둔 카드는 다시 열 때 접는다 — OnOpened). 미저장 변경이 있으면 카드를 띄우고 false, 없으면 true. 닫기 확인 카드가 없는 씬이면 묻지 않는다.
        /// </summary>
        public bool AllowClose(bool fromEscape)
        {
            switch (SettingsFooterModel.CloseStep(AlertVisible, InlineConfirmCard.AnyOpen(transform), fromEscape))
            {
                case SettingsCloseStep.HideAlert: HideAlert(); return false;
                case SettingsCloseStep.KeepAlert: return false;
                case SettingsCloseStep.FoldConfirm: FoldConfirmCards(onlyShown: true); Refresh(); return false;
            }
            if (_alert == null) return true;
            Refresh();
            if (!_dirty) return true;
            ShowAlert();
            return false;
        }

        /// <summary>
        /// 창을 열었을 때 — 지난번 카드(닫기 확인·언어 바꾸기)와 펼쳐 둔 인라인 확인 카드를 접고 하단 줄을 새로 그린다(C5·C6 검토 후속 I2 — 펼친 채 ✕로 닫으면 다음에 열 때도
        /// 펼쳐져 하단 [확인]·[취소]가 숨은 채였다).
        /// </summary>
        public void OnOpened()
        {
            _saveFailed = false;
            HideAlert();
            FoldConfirmCards(onlyShown: false);
            Refresh();
        }

        /// <summary>
        /// 적어 둔 인라인 확인 카드(InlineConfirmCard.Tracked) 가운데 이 창(설정 창) 안의 것을 접는다 — onlyShown이면 지금 화면에 펼쳐진 것만(Esc), 아니면 펼쳐 둔 것 모두
        /// (창을 열 때 — 다른 탭에 펼쳐 둔 카드도). 단계 표지가 있는 카드는 상황으로 접는다(SettingLevelTag.SetContext — 그냥 SetActive(false)면 보기를 '고급'으로 바꿀 때
        /// 기억해 둔 상황으로 되살아난다). 다른 창의 카드는 건드리지 않는다(C5·C6 검토 후속 M1 — 캐릭터 앱 C9).
        /// </summary>
        void FoldConfirmCards(bool onlyShown)
        {
            foreach (var card in InlineConfirmCard.Tracked)
            {
                if (!card.transform.IsChildOf(transform)) continue;
                bool open = onlyShown ? card.activeInHierarchy : SettingLevelTag.IsContextVisible(card);
                if (open) SettingLevelTag.SetContext(card, false);
            }
        }

        /// <summary>창이 닫힐 때(확인·취소·잠금 공통) — 카드를 접는다.</summary>
        public void OnClosed() { _saveFailed = false; HideAlert(); }

        /// <summary>
        /// [확인]이 설정 파일에 쓰지 못했다(점검 2026-11-17 K-10) — 창은 열린 채 남고 하단 줄에 "설정을 저장하지 못했어요"를 보인다(다시 [확인]해 저장되거나
        /// 창을 닫으면 지운다 — OnClosed·OnOpened).
        /// </summary>
        public void ShowSaveFailed()
        {
            _saveFailed = true;
            Refresh();
        }

        /// <summary>미저장 변경을 다시 재고 하단 줄에 반영한다.</summary>
        public void Refresh()
        {
            _dirty = MeasureDirty();
            _nextFallback = Time.unscaledTime + FallbackInterval;
            int tab = _ctrl != null ? _ctrl.CurrentTab : 0;
            Apply(SettingsFooterModel.Decide(
                noSaveTab: SettingController.IsNoSaveTab(tab),
                confirmOpen: InlineConfirmCard.AnyOpen(transform),   // 펼친 확인 카드에 [취소]가 따로 있다 — 하단 [취소]까지 두 벌로 보이지 않게(스펙 §9-1 ⑥⑩)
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
                // 저장 실패 글이 '저장하지 않은 변경이 있어요'보다 먼저다 — 방금 [확인]이 실패했다는 것을 알려야 한다(K-10)
                var text = _saveFailed ? SettingsFooterModel.SaveFailedText : SettingsFooterModel.StatusText(state.Status);
                _status.text = text;
                _status.color = _saveFailed || state.Status == SettingsFooterStatus.Unsaved ? UiTheme.Warning : UiTheme.TextSecondary;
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

        /// <summary>
        /// 무인 미리보기(-confirmpreview close — 캐릭터 앱 C9): 바꾼 것이 없어도 '저장하지 않고 닫을까요?' 카드를 띄운다(누르지 않는다 — 접는 것은 HideAlert). 카드가 없는 씬이면 false.
        /// </summary>
        public bool ShowClosePreview()
        {
            if (_alert == null) return false;
            ShowAlert();
            return true;
        }

        /// <summary>떠 있는 카드(닫기 확인·언어 바꾸기 확인)를 접는다 — 계속 편집. 무인 미리보기(-confirmpreview language)도 이것으로 접는다.</summary>
        public void HideAlert()
        {
            if (_alert != null && _alert.activeSelf) _alert.SetActive(false);
            if (_languageAlert != null && _languageAlert.activeSelf) _languageAlert.SetActive(false);
        }

        /// <summary>
        /// [확인]이 화면 언어를 바꿔 앱이 다시 시작되기 전에 묻는 카드를 띄운다(스펙 §9-2 — SettingController.OnSettingsApply가 부른다). [취소]는 카드만 접고
        /// 설정 창에 그대로 남는다, [저장하고 다시 시작]은 SettingController.ConfirmLanguageRestart로 저장한다. 껍데기(닫기 확인 카드)가 없는 씬이면 false —
        /// 부르는 쪽이 묻지 않고 저장한다(예전 동작). 닫기 확인 카드가 떠 있었으면 접는다([저장하고 닫기]에서 이어 온 경우).
        /// </summary>
        public bool ShowLanguageRestart()
        {
            var card = EnsureLanguageAlert();
            if (card == null) return false;
            if (_alert != null && _alert.activeSelf) _alert.SetActive(false);
            card.SetActive(true);
            return true;
        }

        /// <summary>
        /// 언어 바꾸기 카드를 처음 쓸 때 만든다 — 닫기 확인 카드(같은 창 안 모달 — 딤·판·머리·본문·버튼 셋·✕)를 복제해 머리·본문·버튼 글을 Settings/ConfirmText로 바꾸고,
        /// [버리기]는 숨기며, [저장하고 다시 시작]은 이름이 들어가게 넓힌다. 복제본은 닫기 확인 카드 바로 뒤(둘 다 제목줄 앞 — 제목줄은 딤 위에 남는다).
        /// 원본의 영속 onClick은 이벤트 인스턴스째 바꿔 딸려 오지 않게 한다. 껍데기가 없거나 구조가 다르면 null.
        /// </summary>
        GameObject EnsureLanguageAlert()
        {
            if (_languageAlert != null) return _languageAlert;
            if (_alert == null) return null;
            var go = Instantiate(_alert, _alert.transform.parent, false);
            go.name = LanguageAlertName;
            go.SetActive(false);
            go.transform.SetSiblingIndex(_alert.transform.GetSiblingIndex() + 1);
            var head = go.transform.Find("Alert/Head/Text (TMP)")?.GetComponent<TMP_Text>();
            var main = go.transform.Find("Alert/Main/Text (TMP)")?.GetComponent<TMP_Text>();
            var keep = go.transform.Find("Alert/Bottom/" + KeepName)?.GetComponent<Button>();
            var discard = go.transform.Find("Alert/Bottom/" + DiscardName);
            var save = go.transform.Find("Alert/Bottom/" + SaveName)?.GetComponent<Button>();
            if (head == null || main == null || keep == null || save == null)
            {
                Debug.LogWarning("[SettingsSaveStatus] 언어 바꾸기 카드 — 닫기 확인 카드 구조가 다름(머리·본문·[계속 편집]·[저장하고 닫기]) — 묻지 않고 저장한다");
                Destroy(go);
                return null;
            }
            head.text = ConfirmText.LanguageTitle;
            main.text = ConfirmText.Language;
            SetButtonLabel(keep, ConfirmText.Cancel);
            SetButtonLabel(save, ConfirmText.LanguageOk);
            var saveRt = (RectTransform)save.transform;
            saveRt.sizeDelta = new Vector2(LanguageOkWidth, saveRt.sizeDelta.y);
            if (discard != null) discard.gameObject.SetActive(false);
            keep.onClick = new Button.ButtonClickedEvent();
            keep.onClick.AddListener(HideAlert);
            save.onClick = new Button.ButtonClickedEvent();
            save.onClick.AddListener(() => { HideAlert(); _ctrl?.ConfirmLanguageRestart(); });
            var close = go.transform.Find("Alert/DialogClose")?.GetComponent<Button>();
            if (close != null) { close.onClick = new Button.ButtonClickedEvent(); close.onClick.AddListener(HideAlert); }
            _languageAlert = go;
            return go;
        }

        /// <summary>버튼 안 TMP 라벨 글 바꾸기(결손 허용).</summary>
        static void SetButtonLabel(Button button, string text)
        {
            var label = button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
            if (label != null) label.text = text;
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
