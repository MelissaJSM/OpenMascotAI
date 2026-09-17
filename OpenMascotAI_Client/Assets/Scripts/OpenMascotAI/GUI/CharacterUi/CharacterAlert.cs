// ──────────────────────────────────────────────────────────────────────────────
// GUI/CharacterUi/CharacterAlert.cs
// 캐릭터 카드·매핑 창·감정 이미지 카드가 실패를 알릴 때 쓰는 공용 팝업(Dimmers/CharacterAlert, 베이크)의 정적 배선.
// UiRuntimeBootstrap.Windows가 부팅 시 Wire(dimmers)로 ok 버튼을 걸고, 이후 어디서든 Show(title, message).
// EN: Static helper for the baked character alert popup. Wired once at boot by UiRuntimeBootstrap.Windows;
//     CharacterUi controllers call Show(title, message) to report failures.
// ──────────────────────────────────────────────────────────────────────────────
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.CharacterUi
{
    /// <summary>Dimmers/CharacterAlert(베이크) — 캐릭터 관련 메시지 팝업(스펙 §6.4). ✕는 WirePopupCloses가, ok는 여기서 배선.</summary>
    public static class CharacterAlert
    {
        const string Name = "CharacterAlert";   // Dimmers 아래 팝업 오브젝트 이름(베이커와 합의)
        static Transform s_dimmers;             // Wire가 받은 Dimmers 루트 — 팝업은 매번 여기서 다시 찾는다(씬 재로드 대비)
        // 어느 팝업에 리스너를 걸어 뒀는지 기억한다. bool 래치였다면 씬이 다시 로드돼
        // 팝업이 새 인스턴스가 됐을 때 재배선을 건너뛰어 ok가 죽는다.
        static Transform s_wiredPopup;

        /// <summary>Dimmers 루트를 기억하고 팝업의 ok 버튼에 "닫기"를 건다. 같은 팝업 인스턴스에는 한 번만 건다(재호출 안전).</summary>
        public static void Wire(Transform dimmers)
        {
            s_dimmers = dimmers;
            var popup = Popup();
            if (popup == null) { Debug.LogWarning("[CharacterAlert] Dimmers/CharacterAlert 미발견 — 베이커 미실행?"); return; }
            var ok = popup.Find("Alert/Bottom/ok")?.GetComponent<Button>();
            if (ok != null && popup != s_wiredPopup) { ok.onClick.AddListener(() => popup.gameObject.SetActive(false)); s_wiredPopup = popup; }
        }

        /// <summary>제목·본문을 채워 팝업을 맨 위에 띄운다. 팝업이 없으면(베이커 미실행) 경고 로그로 대신한다. 메인스레드 전용.</summary>
        public static void Show(string title, string message)
        {
            var popup = Popup();
            if (popup == null) { Debug.LogWarning($"[CharacterAlert:{title}] {message}"); return; }
            var head = popup.Find("Alert/Head/Text (TMP)")?.GetComponent<TMP_Text>();
            var main = popup.Find("Alert/Main/Text (TMP)")?.GetComponent<TMP_Text>();
            if (head != null) head.text = title;
            if (main != null) main.text = message;
            popup.gameObject.SetActive(true);
            popup.SetAsLastSibling();
        }

        /// <summary>Dimmers 아래 팝업 Transform. Wire 전이거나 오브젝트가 없으면 null.</summary>
        static Transform Popup() => s_dimmers != null ? s_dimmers.Find(Name) : null;
    }
}
