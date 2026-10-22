// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/InlineConfirmCard.cs
// 설정창 탭 안의 인라인 확인 카드(안내 한 줄 + [취소][확인])를 런타임에 복제해 붙이는 헬퍼 — 베이크된 확인 카드
// ('일반' 탭 '설정 초기화'의 ResetConfirmCard — Settings/SettingsLayoutSpec.ConfirmCardSourcePath, 옛 초기화 탭 ConfirmCard)를 원본으로
// 외관을 공유하고, 영속 onClick은 버린 뒤 런타임 리스너만 건다.
// 펼친 카드가 스크롤 창 밖이면 다 보일 때까지만 스크롤한다(Layout/ScrollRevealMath). UiRuntimeBootstrap.Tabs(서버 재부팅)가 쓴다.
// 설정 창의 확인 카드는 모두 적어 두어(Track — Create가 만든 것은 저절로, 베이크된 '설정 초기화'·잠그기 카드는 배선하는 곳이) 펼쳐진 카드가 있는 동안
// 하단 [확인]·[취소]를 숨기게 한다(AnyOpen — 카드에 [취소]가 따로 있다, 스펙 2026-10-16 character-app-ui §9-1 ⑥⑩, 캐릭터 앱 C5).
// EN: Runtime helper that clones the baked inline confirm card (Reset tab) into another settings page, relabels it,
//     drops persistent onClick calls and wires runtime listeners; Show() also scrolls the card into view. Tracks the settings
//     window's confirm cards so the footer can hide its OK/Cancel while one is open.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>
    /// 인라인 확인 카드 복제·표시. 원본 구조 계약(ResetTabBaker와 같은 이름): 카드 안 "Notice"(TMP) ·
    /// "ConfirmOk"·"ConfirmCancel"(Button, 라벨은 자식 TMP). 카드는 스크롤 목록(VerticalLayoutGroup) 안에 두면
    /// 켜고 끌 때 아래 카드들이 저절로 밀리고 당겨진다. 표시/숨김은 SetActive만 쓴다(투명 창 알파 0 프레임 금지 규칙).
    /// </summary>
    public static class InlineConfirmCard
    {
        /// <summary>카드 안 안내 문구(TMP) 오브젝트 이름.</summary>
        public const string NoticeName = "Notice";
        /// <summary>확인·취소 버튼 오브젝트 이름.</summary>
        public const string OkName = "ConfirmOk", CancelName = "ConfirmCancel";

        // 설정 창의 확인 카드(Track) — 펼쳐진 것이 있으면 하단 [확인]·[취소]를 숨긴다(AnyOpen). 씬을 다시 읽으면 옛 카드는 파괴되어(Unity null) 걸러진다.
        static readonly List<GameObject> s_tracked = new List<GameObject>();

        /// <summary>설정 창의 확인 카드를 적어 둔다(이미 있으면 그대로, 파괴된 옛 카드는 이때 지운다) — 하단 줄이 AnyOpen으로 본다.</summary>
        public static void Track(GameObject card)
        {
            s_tracked.RemoveAll(c => c == null);
            if (card != null && !s_tracked.Contains(card)) s_tracked.Add(card);
        }

        /// <summary>
        /// 적어 둔 확인 카드 가운데 지금 화면에 펼쳐진 것(activeInHierarchy — 보고 있는 탭의 펼친 카드만 그렇다: 다른 탭 페이지·닫힌 창·보기로 숨긴 카드는 아니다)이
        /// 있는가. 하단 줄 표시기(SettingsSaveStatusView)가 조작 직후·1초마다 부른다.
        /// </summary>
        public static bool AnyOpen()
        {
            for (int i = 0; i < s_tracked.Count; i++)
                if (s_tracked[i] != null && s_tracked[i].activeInHierarchy) return true;
            return false;
        }

        /// <summary>
        /// <paramref name="source"/>(베이크된 확인 카드)를 <paramref name="parent"/>의 <paramref name="siblingIndex"/> 자리에 복제해
        /// 안내·버튼 라벨을 바꾸고 버튼을 배선한 뒤 **비활성**으로 돌려준다. 두 버튼 모두 누르면 카드를 먼저 접는다.
        /// 원본에 영속 onClick이 남아 있어도 복제본에는 딸려 오지 않게 이벤트 인스턴스째 교체한다(가이드 버튼과 같은 방식).
        /// 원본이 없거나 구조(Notice·ConfirmOk·ConfirmCancel)가 다르면 복제본을 지우고 null.
        /// </summary>
        public static GameObject Create(Transform source, Transform parent, int siblingIndex, string name,
            string notice, string okLabel, string cancelLabel, Action onOk, Action onCancel)
        {
            if (source == null || parent == null) return null;
            var go = Object.Instantiate(source.gameObject, parent, false);
            go.name = name;
            go.SetActive(false);
            go.transform.SetSiblingIndex(Mathf.Clamp(siblingIndex, 0, parent.childCount - 1));

            var noticeText = FindByName(go.transform, NoticeName)?.GetComponent<TMP_Text>();
            var ok = FindByName(go.transform, OkName)?.GetComponent<Button>();
            var cancel = FindByName(go.transform, CancelName)?.GetComponent<Button>();
            if (noticeText == null || ok == null || cancel == null)
            {
                Object.Destroy(go);
                return null;
            }
            noticeText.text = notice;
            SetLabel(ok, okLabel);
            SetLabel(cancel, cancelLabel);
            ok.onClick = new Button.ButtonClickedEvent();
            cancel.onClick = new Button.ButtonClickedEvent();
            ok.onClick.AddListener(() => { go.SetActive(false); onOk?.Invoke(); });
            cancel.onClick.AddListener(() => { go.SetActive(false); onCancel?.Invoke(); });
            Track(go);
            return go;
        }

        /// <summary>카드를 펼치고, 스크롤 목록 안이면 카드가 다 보일 때까지만 스크롤한다.</summary>
        public static void Show(GameObject card)
        {
            if (card == null) return;
            card.SetActive(true);
            Reveal(card.transform as RectTransform);
        }

        /// <summary>
        /// <paramref name="target"/>이 든 ScrollRect를 최소한만 움직여 target이 창 안에 다 들어오게 한다.
        /// 방금 켠 카드의 레이아웃을 먼저 확정한다(Canvas.ForceUpdateCanvases — 매핑 창 확인 카드와 같은 방식).
        /// </summary>
        public static void Reveal(RectTransform target)
        {
            if (target == null) return;
            var sr = target.GetComponentInParent<ScrollRect>();
            if (sr == null || sr.content == null) return;
            Canvas.ForceUpdateCanvases();
            var content = sr.content;
            var view = sr.viewport != null ? sr.viewport : (RectTransform)sr.transform;
            float contentHeight = content.rect.height, viewHeight = view.rect.height;
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);   // 0 = 왼쪽 아래, 1 = 왼쪽 위
            // 콘텐츠 위 끝에서 잰 거리(아래로 +) — ScrollRevealMath의 좌표계
            float top = content.rect.yMax - content.InverseTransformPoint(corners[1]).y;
            float bottom = content.rect.yMax - content.InverseTransformPoint(corners[0]).y;
            float offset = ScrollRevealMath.FromNormalized(sr.verticalNormalizedPosition, viewHeight, contentHeight);
            float next = ScrollRevealMath.RevealOffset(offset, viewHeight, contentHeight, top, bottom);
            sr.verticalNormalizedPosition = ScrollRevealMath.ToNormalized(next, viewHeight, contentHeight);
        }

        /// <summary>버튼 라벨(자식 TMP) 교체.</summary>
        static void SetLabel(Button button, string label)
        {
            var tmp = button.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null) tmp.text = label;
        }

        /// <summary>비활성 자식까지 이름으로 찾는다 — 직계 Find는 카드 안쪽 행(ConfirmRow)을 못 본다.</summary>
        static Transform FindByName(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }
    }
}
