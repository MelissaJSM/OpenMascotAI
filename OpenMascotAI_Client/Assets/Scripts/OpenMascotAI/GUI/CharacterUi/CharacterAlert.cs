// ──────────────────────────────────────────────────────────────────────────────
// GUI/CharacterUi/CharacterAlert.cs
// 캐릭터 카드·매핑 창·감정 이미지 카드가 실패를 알릴 때 쓰는 공용 팝업(Dimmers/CharacterAlert, 베이크)의 정적 배선.
// UiRuntimeBootstrap.Windows가 부팅 시 Wire(dimmers)로 ok 버튼을 걸고, 이후 어디서든 Show(title, message[, detail]).
// detail(이유 원문·파일·경로)이 있으면 본문과 [확인] 사이에 '▸ 자세히'(GUI/Widgets/DetailToggle — 접힌 채, 펼친 글은 기본 화면 글 검사 밖)를 보인다
// (스펙 2026-10-16 character-app-ui §5-1, 캐릭터 앱 C4a). 팝업 판(Alert)의 세로 레이아웃이 자식 높이를 정하게 하고(붙박이 줄은 지금 높이로 고정) 판에 맞춤
// (ContentSizeFitter)을 달아 자세히가 보이거나 펼쳐지면 그만큼 늘고, 없으면 원래 높이로 돌아온다. [확인] 글은 보일 때마다 지금 언어로(프리팹 글 'Ok'가 남아 있었다).
// 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
// EN: Static helper for the baked character alert popup. Wired once at boot by UiRuntimeBootstrap.Windows;
//     CharacterUi controllers call Show(title, message[, detail]) to report failures — the raw detail goes into a Details fold.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.CharacterUi
{
    /// <summary>Dimmers/CharacterAlert(베이크) — 캐릭터 관련 메시지 팝업(스펙 §6.4). ✕는 WirePopupCloses가, ok는 여기서 배선.</summary>
    public static class CharacterAlert
    {
        const string Name = "CharacterAlert";   // Dimmers 아래 팝업 오브젝트 이름(베이커와 합의)
        const string DetailName = "Detail";      // Alert 아래 '▸ 자세히' 오브젝트 이름(런타임 생성)
        const float DetailFontSize = 16f;        // 팝업 버튼 글과 같은 크기(본문 20 · 버튼 16)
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
        public static void Show(string title, string message) => Show(title, message, null);

        /// <summary>
        /// 제목·본문을 채우고 detail(이유 원문 — 비면 숨김)을 '▸ 자세히'에 접어 둔 채 팝업을 맨 위에 띄운다(캐릭터 앱 C4a). 팝업이 없으면 경고 로그로 대신한다.
        /// 메인스레드 전용.
        /// </summary>
        public static void Show(string title, string message, string detail)
        {
            var popup = Popup();
            if (popup == null) { Debug.LogWarning($"[CharacterAlert:{title}] {message}" + (string.IsNullOrEmpty(detail) ? "" : " — " + detail)); return; }
            var head = popup.Find("Alert/Head/Text (TMP)")?.GetComponent<TMP_Text>();
            var main = popup.Find("Alert/Main/Text (TMP)")?.GetComponent<TMP_Text>();
            if (head != null) head.text = title;
            if (main != null) main.text = message;
            var okLabel = popup.Find("Alert/Bottom/ok")?.GetComponentInChildren<TMP_Text>(true);
            if (okLabel != null) okLabel.text = Loc.T("확인");   // 프리팹 글 'Ok'가 남아 있었다(2026-10-17 실빌드 캡처) — 보일 때마다 지금 언어로
            var toggle = EnsureDetail(popup, main);
            if (toggle != null)
            {
                toggle.SetExpanded(false);
                toggle.SetDetail(detail ?? "");   // 비면 접힘 줄째 숨는다(DetailToggle)
            }
            popup.gameObject.SetActive(true);
            popup.SetAsLastSibling();
        }

        /// <summary>팝업 판(Alert)의 화면 사각형용 — 무인 촬영(-characteralert)이 쓴다. 팝업이 없으면 null.</summary>
        public static RectTransform Panel() => Popup() != null ? Popup().Find("Alert") as RectTransform : null;

        /// <summary>그 팝업의 '▸ 자세히'(없으면 만든 것) — 무인 촬영이 펼칠 때 쓴다. 팝업·본문 글이 없으면 null.</summary>
        public static DetailToggle DetailFold()
        {
            var popup = Popup();
            return popup != null ? EnsureDetail(popup, popup.Find("Alert/Main/Text (TMP)")?.GetComponent<TMP_Text>()) : null;
        }

        /// <summary>
        /// Alert 아래 '▸ 자세히'를 찾거나 본문과 [확인] 줄(Bottom) 사이에 만든다(글꼴은 본문에서 빌린다 — 런타임 TMP 기본 글꼴에는 한글이 없다). Alert의 세로 레이아웃을
        /// 높이 제어형으로 바꾸고(MakeHeightDriven) 세로 맞춤을 달아 자세히 높이만큼 늘게 한다. 만들 수 없으면 null.
        /// </summary>
        static DetailToggle EnsureDetail(Transform popup, TMP_Text fontSource)
        {
            var alert = popup.Find("Alert");
            if (alert == null) return null;
            var existing = alert.Find(DetailName);
            if (existing != null) return existing.GetComponent<DetailToggle>();
            var toggle = DetailToggle.Create(alert, fontSource, DetailName, DetailFontSize);
            if (toggle == null) return null;
            var inset = toggle.GetComponent<VerticalLayoutGroup>();
            if (inset != null) inset.padding = new RectOffset(20, 20, 0, 6);   // 판 가장자리에서 띄운다
            var bottom = alert.Find("Bottom");
            if (bottom != null) toggle.transform.SetSiblingIndex(bottom.GetSiblingIndex());
            MakeHeightDriven(alert, toggle.transform);
            if (alert.GetComponent<ContentSizeFitter>() == null)
                alert.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return toggle;
        }

        /// <summary>
        /// 판(Alert)의 세로 레이아웃이 자식 높이를 정하게 한다 — 붙박이 줄(머리·본문·[확인] 줄)은 지금 높이를 LayoutElement로 고정하고(레이아웃을 건너뛰는 ✕는 그대로)
        /// 자세히는 제 선호 높이를 쓴다. 높이를 제어하지 않는 그룹 아래 자세히의 맞춤만으로는 펼친 높이가 판에 한 박자 늦게 들어가 [확인] 줄과 겹쳤다(2026-10-17
        /// 실빌드 캡처 — '그룹 밑 맞춤' 교훈과 같다). 이미 높이를 제어하면 그대로 둔다.
        /// </summary>
        static void MakeHeightDriven(Transform alert, Transform detail)
        {
            var group = alert.GetComponent<VerticalLayoutGroup>();
            if (group == null || group.childControlHeight) return;
            foreach (Transform child in alert)
            {
                if (child == detail || !(child is RectTransform rt)) continue;
                if (!child.TryGetComponent(out LayoutElement le)) le = child.gameObject.AddComponent<LayoutElement>();
                if (le.ignoreLayout) continue;
                if (le.preferredHeight < 0f) { le.minHeight = rt.rect.height; le.preferredHeight = rt.rect.height; }
            }
            group.childControlHeight = true;
            group.childForceExpandHeight = false;
        }

        /// <summary>Dimmers 아래 팝업 Transform. Wire 전이거나 오브젝트가 없으면 null.</summary>
        static Transform Popup() => s_dimmers != null ? s_dimmers.Find(Name) : null;
    }
}
