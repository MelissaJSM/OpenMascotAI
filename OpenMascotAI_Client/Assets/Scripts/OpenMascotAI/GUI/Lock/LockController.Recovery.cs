// ──────────────────────────────────────────────────────────────────────────────
// GUI/Lock/LockController.Recovery.cs
// LockController의 잠금 화면 복구 조각(R8) — 잠금 카드 아래에 [비밀번호를 잊었나요?]를 런타임으로 붙이고, 누르면 같은 카드 안에서
// "설정을 처음 상태로 되돌리면 잠금이 풀립니다" 확인 보기로 바꾼 뒤 [되돌리기]에서 초기화 탭과 같은 경로(ProgramRebooter.OnReset)로
// 설정을 초기화하고 재시작한다. 잠금 중에는 메뉴·설정창이 전부 막혀 있어 앱 안에서 풀 방법이 없었다.
// UiRuntimeBootstrap.Install이 InstallRecovery를 1회 부르고, LockManagement(잠글 때)가 ShowLockView로 보기를 되돌린다.
// EN: Lock-screen recovery partial — adds a "Forgot your password?" button to the lock card and a confirm view that resets
//     settings through the Reset tab's path (ProgramRebooter.OnReset) and restarts. Built at runtime from the card's own parts.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Windows.Process;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.Lock
{
    /// <summary>
    /// LockController의 잠금 화면 복구 부분(partial). 2단계: [비밀번호를 잊었나요?] → 확인 보기의 [되돌리기].
    /// 보안이 낮아지지 않는다 — 비밀번호 해시는 settings.json에 있어 파일을 지우면 어차피 풀리고, 초기화는 대화 기록·기억(서버 DB)을 건드리지 않는다.
    /// 모양은 잠금 카드의 기존 요소(제목·안내 텍스트·[확인] 버튼)를 복제해 맞추고, 표시/숨김은 SetActive만 쓴다(투명 창 알파 0 프레임 금지).
    /// [비밀번호를 잊었나요?]·[취소]는 보조 버튼 스타일(SecondaryButtonStyle) — 주 동작([확인]·[되돌리기])과 같은 무게로 보이지 않게(K1 검토 후속).
    /// </summary>
    public partial class LockController
    {
        // 런타임 생성 오브젝트 이름
        const string ForgotButtonName = "ForgotPassword";
        const string RecoveryViewName = "ResetConfirm";
        // [비밀번호를 잊었나요?] 줄 — 잠금 카드를 이만큼 아래로 늘리고 본문(Lock)을 그만큼 올린다.
        const float ForgotStripHeight = 50f;
        const float ForgotButtonWidth = 240f, ForgotButtonHeight = 34f, ForgotBottomMargin = 8f;
        // 확인 보기의 두 버튼 폭·간격 — 높이와 아래 여백은 원래 [확인] 버튼 값을 그대로 쓴다.
        const float RecoveryButtonWidth = 180f, RecoveryButtonGap = 20f;

        const string ForgotLabel = "비밀번호를 잊었나요?";   // loc-key
        const string RecoveryNotice = "설정을 처음 상태로 되돌리면 잠금이 풀립니다.\n대화 기록과 기억은 서버에 그대로 남습니다.";   // loc-key
        const string RecoveryOkLabel = "되돌리기";   // loc-key
        const string RecoveryCancelLabel = "취소";   // loc-key

        GameObject _lockView;        // 잠금 카드 본문(Lock — 제목·안내·비밀번호 입력칸·[확인])
        GameObject _recoveryView;    // 초기화 확인 보기(런타임 생성)
        GameObject _forgotButton;    // [비밀번호를 잊었나요?](런타임 생성)
        Button _recoveryOk;          // [되돌리기] — 누른 뒤 중복 실행을 막으려고 잠근다
        bool _recovering;            // 초기화·재시작 진행 중(씬 전환 전까지)

        /// <summary>
        /// 잠금 화면 복구 경로를 만든다(1회·멱등) — UiRuntimeBootstrap.Install이 부팅 잠금 판정 전에 부른다.
        /// 잠금 카드(LockPanel/LockCard)를 아래로 늘려 [비밀번호를 잊었나요?]를 두고, 본문(Lock)과 같은 자리에 확인 보기를 만든다.
        /// 구조가 예상과 다르면 경고만 남기고 아무것도 바꾸지 않는다(잠금 자체는 그대로 동작).
        /// </summary>
        public void InstallRecovery()
        {
            if (_recoveryView != null) return;
            var lockPanel = _panelManager != null ? _panelManager.Panels[(int)UISettingEnums.PanelsEnum.LockPanel] : null;
            var card = lockPanel != null ? lockPanel.transform.Find("LockCard") as RectTransform : null;
            var body = card != null ? card.Find("Lock") as RectTransform : null;
            var head = body != null ? body.Find("Head") : null;
            var main = body != null ? body.Find("Main") : null;
            var okSource = body != null ? body.Find("Bottom/Ok") as RectTransform : null;
            if (head == null || main == null || okSource == null || okSource.GetComponent<Button>() == null)
            {
                Debug.LogWarning("[LockController] 잠금 카드 구조가 예상과 다름(LockCard/Lock/Head·Main·Bottom/Ok) — 비밀번호 복구 경로 생략");
                return;
            }
            // 아래 배치 산술은 본문(Lock)과 [확인]이 아래 끝 기준(앵커·피벗 y = 0)으로 붙어 있다고 가정한다 — 이름만 맞고 앵커가 다르면
            // 카드를 늘린 만큼 본문이 엉뚱하게 밀려 잠금 화면이 깨진다. 확인하고 틀리면 건너뛴다(잠금 자체는 그대로, K1 검토 후속).
            if (!BottomAnchored(body) || !BottomAnchored(okSource))
            {
                Debug.LogWarning($"[LockController] 잠금 카드 앵커가 예상과 다름(본문·[확인]은 아래 끝 기준이어야 함) — 본문 {Describe(body)}, 확인 {Describe(okSource)}; 비밀번호 복구 경로 생략");
                return;
            }

            // 1) 카드를 아래로 늘린다 — 본문은 카드 아래 기준으로 붙어 있어 늘린 만큼 올려야 제자리에 남는다.
            card.sizeDelta = new Vector2(card.sizeDelta.x, card.sizeDelta.y + ForgotStripHeight);
            body.anchoredPosition = new Vector2(body.anchoredPosition.x, body.anchoredPosition.y + ForgotStripHeight);

            // 2) [비밀번호를 잊었나요?] — 늘린 줄 가운데, 보조 버튼이라 글자는 한 단계 작게·보조 스타일.
            _forgotButton = CloneButton(okSource, card, ForgotButtonName, Loc.T(ForgotLabel), ShowRecoveryView);
            Place((RectTransform)_forgotButton.transform, 0f, ForgotBottomMargin, ForgotButtonWidth, ForgotButtonHeight);
            var forgotText = _forgotButton.GetComponentInChildren<TMP_Text>(true);
            if (forgotText != null) forgotText.fontSize = UiTheme.FontSmall;
            ApplySecondaryStyle(_forgotButton);

            // 3) 확인 보기 — 본문과 같은 자리·크기. 제목·안내는 본문 것을 복제(같은 글꼴·크기), 버튼은 [확인]을 복제해 [취소][되돌리기].
            var viewGo = new GameObject(RecoveryViewName, typeof(RectTransform));
            viewGo.layer = card.gameObject.layer;
            var view = (RectTransform)viewGo.transform;
            view.SetParent(card, false);
            view.anchorMin = body.anchorMin;
            view.anchorMax = body.anchorMax;
            view.pivot = body.pivot;
            view.sizeDelta = body.sizeDelta;
            view.anchoredPosition = body.anchoredPosition;
            SetChildText(Object.Instantiate(head.gameObject, view, false), Loc.T(ForgotLabel));
            SetChildText(Object.Instantiate(main.gameObject, view, false), Loc.T(RecoveryNotice));
            // 원래 [확인]은 본문 아래 끝에서 anchoredPosition.y만큼 떠 있다(Bottom 칸의 아래 끝 = 본문 아래 끝).
            float buttonBottom = okSource.anchoredPosition.y, buttonHeight = okSource.rect.height;
            float half = (RecoveryButtonWidth + RecoveryButtonGap) * 0.5f;
            var cancel = CloneButton(okSource, view, "RecoveryCancel", Loc.T(RecoveryCancelLabel), HideRecoveryView);
            Place((RectTransform)cancel.transform, -half, buttonBottom, RecoveryButtonWidth, buttonHeight);
            ApplySecondaryStyle(cancel);   // [되돌리기]가 주 동작 — [취소]는 보조
            var ok = CloneButton(okSource, view, "RecoveryOk", Loc.T(RecoveryOkLabel), ConfirmRecovery);
            Place((RectTransform)ok.transform, half, buttonBottom, RecoveryButtonWidth, buttonHeight);
            _recoveryOk = ok.GetComponent<Button>();
            viewGo.SetActive(false);

            _lockView = body.gameObject;
            _recoveryView = viewGo;
            Debug.Log("[LockController] 잠금 화면 복구 경로 준비 완료([비밀번호를 잊었나요?])");
        }

        /// <summary>[비밀번호를 잊었나요?](1단계) — 잠금 본문을 접고 초기화 확인 보기를 연다. 입력하던 비밀번호·실패 문구는 비운다.</summary>
        void ShowRecoveryView()
        {
            if (_recoveryView == null) return;
            SetTextWithoutNotify(UISettingEnums.InputEnum.LockPasswordInput, string.Empty);
            SetActiveSafe(unlockAnnouncementObject, false);
            _inputHandler.IsLockIME = false;   // 입력칸이 사라지므로 IME 강제 해제를 풀어 둔다(돌아오면 포커스가 다시 건다)
            SetActiveSafe(_lockView, false);
            SetActiveSafe(_forgotButton, false);
            SetActiveSafe(_recoveryView, true);
        }

        /// <summary>확인 보기의 [취소] — 잠금 본문으로 돌아가 비밀번호 입력칸에 포커스.</summary>
        void HideRecoveryView()
        {
            ShowLockView();
            FocusInput(UISettingEnums.InputEnum.LockPasswordInput);
        }

        /// <summary>잠금 본문 보기로 되돌린다 — 잠글 때마다 LockManagement가 부른다(확인 보기가 열린 채 남지 않게). 복구 경로가 없으면 아무것도 안 한다.</summary>
        void ShowLockView()
        {
            if (_recoveryView == null) return;
            SetActiveSafe(_recoveryView, false);
            SetActiveSafe(_lockView, true);
            SetActiveSafe(_forgotButton, true);
        }

        /// <summary>
        /// 확인 보기의 [되돌리기](2단계) — 초기화 탭과 같은 경로로 설정을 기본값으로 되돌리고 인트로부터 다시 시작한다.
        /// 잠금 상태·비밀번호도 settings.json에 있어 함께 기본값이 된다(재시작 뒤 잠금 해제, 비밀번호는 기본값).
        /// 대화 기록·기억은 서버 DB라 그대로다. 두 번 눌러도 한 번만 실행한다.
        /// </summary>
        void ConfirmRecovery()
        {
            if (_recovering) return;
            var rebooter = GameManager.Instance != null ? GameManager.Instance.ProgramRebooter : null;
            if (rebooter == null) rebooter = FindFirstObjectByType<ProgramRebooter>();
            if (rebooter == null) { Debug.LogError("[LockController] ProgramRebooter 미발견 — 잠금 화면 설정 초기화 불능"); return; }
            _recovering = true;
            if (_recoveryOk != null) _recoveryOk.interactable = false;
            Debug.Log("[LockController] 잠금 화면에서 설정 초기화(비밀번호 분실) → 재시작");
            rebooter.OnReset();
        }

        /// <summary>잠금 카드의 [확인] 버튼을 parent 아래에 복제해 이름·라벨·동작을 바꾼다 —
        /// 원본의 영속 호출(UnlockController)은 이벤트 인스턴스째 버린다(복제하면 영속 호출도 따라온다).</summary>
        static GameObject CloneButton(Transform source, Transform parent, string name, string label, UnityAction onClick)
        {
            var go = Object.Instantiate(source.gameObject, parent, false);
            go.name = name;
            var button = go.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(onClick);
            SetChildText(go, label);
            return go;
        }

        /// <summary>앵커·피벗의 y가 모두 0인가(부모 아래 끝 기준 배치) — InstallRecovery의 배치 산술 전제.</summary>
        static bool BottomAnchored(RectTransform rt)
            => rt != null && Mathf.Approximately(rt.anchorMin.y, 0f) && Mathf.Approximately(rt.anchorMax.y, 0f) && Mathf.Approximately(rt.pivot.y, 0f);

        /// <summary>로그용 앵커·피벗 요약.</summary>
        static string Describe(RectTransform rt)
            => rt == null ? "(없음)" : $"anchor y {rt.anchorMin.y:0.##}~{rt.anchorMax.y:0.##}, pivot y {rt.pivot.y:0.##}";   // loc-ignore 로그 전용

        /// <summary>복제한 버튼을 보조 버튼 스타일로(배경은 카드에 묻히고 라벨은 흐리게, 호버 때 드러남).</summary>
        static void ApplySecondaryStyle(GameObject go)
        {
            var button = go != null ? go.GetComponent<Button>() : null;
            if (button == null) return;
            OpenMascotAI.GUI.Widgets.SecondaryButtonStyle.Apply(button, button.targetGraphic as Image, go.GetComponentInChildren<TMP_Text>(true));
        }

        /// <summary>복제본 안의 첫 TMP 텍스트를 바꾼다(없으면 무시).</summary>
        static void SetChildText(GameObject go, string text)
        {
            var tmp = go.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null) tmp.text = text;
        }

        /// <summary>부모 아래 가운데 기준으로 x만큼 옮기고 아래 끝에서 bottom만큼 띄운 width×height 자리에 둔다.</summary>
        static void Place(RectTransform rt, float x, float bottom, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(x, bottom);
        }
    }
}
