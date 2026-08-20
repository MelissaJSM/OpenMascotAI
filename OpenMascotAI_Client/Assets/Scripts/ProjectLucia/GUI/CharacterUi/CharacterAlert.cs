using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectLucia.GUI.CharacterUi
{
    /// <summary>Dimmers/CharacterAlert(베이크) — 캐릭터 관련 메시지 팝업(스펙 §6.4). ✕는 WirePopupCloses가, ok는 여기서 배선.</summary>
    public static class CharacterAlert
    {
        const string Name = "CharacterAlert";
        static Transform s_dimmers;
        // 어느 팝업에 리스너를 걸어 뒀는지 기억한다. bool 래치였다면 씬이 다시 로드돼
        // 팝업이 새 인스턴스가 됐을 때 재배선을 건너뛰어 ok가 죽는다.
        static Transform s_wiredPopup;

        public static void Wire(Transform dimmers)
        {
            s_dimmers = dimmers;
            var popup = Popup();
            if (popup == null) { Debug.LogWarning("[CharacterAlert] Dimmers/CharacterAlert 미발견 — 베이커 미실행?"); return; }
            var ok = popup.Find("Alert/Bottom/ok")?.GetComponent<Button>();
            if (ok != null && popup != s_wiredPopup) { ok.onClick.AddListener(() => popup.gameObject.SetActive(false)); s_wiredPopup = popup; }
        }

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

        static Transform Popup() => s_dimmers != null ? s_dimmers.Find(Name) : null;
    }
}
