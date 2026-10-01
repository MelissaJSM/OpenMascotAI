// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/NewConversationPrompt.cs
// "새 대화 시작"(보고서 F3) 확인 카드(Dimmers/NewConversationAlert, Editor/ServerFeatureUiBaker가 굽는다)의 정적 배선 — 트레이·캐릭터 우클릭 메뉴가
// Show(onOk)로 띄우고, [새 대화 시작]을 누르면 카드를 닫은 뒤 onOk를 한 번 부른다. [취소]·✕·Esc는 아무것도 하지 않고 닫는다
// (✕는 부트스트랩 WirePopupCloses, Esc는 EscapeKeyRouter가 그 ✕를 누른다). 문구는 베이커가 Server.Protocol.NewConversationRequest 상수로 굽고
// 씬 번역기(SceneLocalizer)가 번역한다. UiRuntimeBootstrap.Windows가 부팅 때 Wire(dimmers)를 부른다. 메인 스레드 전용.
// EN: Static wiring for the baked "start a new conversation" confirm card under Dimmers. Show(onOk) opens it; the confirm button
//     closes it and runs onOk once, cancel/✕/Esc just close. Wired once at boot by UiRuntimeBootstrap.Windows.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>새 대화 시작 확인 카드(베이크) — 확인 버튼 배선과 표시.</summary>
    public static class NewConversationPrompt
    {
        /// <summary>Dimmers 아래 카드 오브젝트 이름(베이커와 합의).</summary>
        public const string PopupName = "NewConversationAlert";
        /// <summary>카드 안 확인·취소 버튼 경로(AlartDimmer 프리팹 구조).</summary>
        public const string OkPath = "Alert/Bottom/ok", CancelPath = "Alert/Bottom/cancel";

        static Transform s_dimmers;      // Wire가 받은 Dimmers 루트 — 카드는 매번 여기서 다시 찾는다(씬 재로드 대비)
        static Transform s_wiredPopup;   // 리스너를 건 카드 인스턴스 — 씬이 다시 로드되면 새 인스턴스에 다시 건다
        static Action s_onOk;            // 지금 떠 있는 카드의 확인 동작(한 번만)

        /// <summary>Dimmers 루트를 기억하고 카드의 확인·취소 버튼을 건다. 같은 카드 인스턴스에는 한 번만 건다(재호출 안전).</summary>
        public static void Wire(Transform dimmers)
        {
            s_dimmers = dimmers;
            var popup = Popup();
            if (popup == null) { Debug.LogWarning("[NewConversationPrompt] Dimmers/" + PopupName + " 미발견 — ServerFeatureUiBaker 미실행?"); return; }
            if (popup == s_wiredPopup) return;
            var ok = popup.Find(OkPath)?.GetComponent<Button>();
            var cancel = popup.Find(CancelPath)?.GetComponent<Button>();
            if (ok == null || cancel == null) { Debug.LogError("[NewConversationPrompt] 확인·취소 버튼 미발견 — 카드 구조가 다르다"); return; }
            var popupGo = popup.gameObject;
            ok.onClick.AddListener(() =>
            {
                popupGo.SetActive(false);
                var run = s_onOk;
                s_onOk = null;
                run?.Invoke();
            });
            cancel.onClick.AddListener(() =>
            {
                popupGo.SetActive(false);
                s_onOk = null;
            });
            s_wiredPopup = popup;
        }

        /// <summary>카드를 맨 위에 띄운다 — 확인을 누르면 onOk. 카드가 없거나 배선되지 않았으면(베이커 미실행) 띄우지 않고 false
        /// (확인 없이 진행하지 않는다). 이미 떠 있으면 확인 동작만 바꾼다.</summary>
        public static bool Show(Action onOk)
        {
            var popup = Popup();
            if (popup == null || popup != s_wiredPopup) return false;
            s_onOk = onOk;
            popup.gameObject.SetActive(true);
            popup.SetAsLastSibling();
            return true;
        }

        /// <summary>Dimmers 아래 카드 Transform. Wire 전이거나 오브젝트가 없으면 null.</summary>
        static Transform Popup() => s_dimmers != null ? s_dimmers.Find(PopupName) : null;
    }
}
