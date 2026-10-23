// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/InlineConfirmCard.cs
// 설정창 탭 안의 인라인 확인 카드(안내 한 줄 + [취소][확인])를 런타임에 복제해 붙이는 헬퍼 — 베이크된 확인 카드
// ('일반' 탭 '설정 초기화'의 ResetConfirmCard — Settings/SettingsLayoutSpec.ConfirmCardSourcePath, 옛 초기화 탭 ConfirmCard)를 원본으로
// 외관을 공유하고, 영속 onClick은 버린 뒤 런타임 리스너만 건다.
// 펼친 카드가 스크롤 창 밖이면 다 보일 때까지만 스크롤한다(Layout/ScrollRevealMath). UiRuntimeBootstrap.Tabs(서버 재부팅)·VoiceTabController(내 목소리 등록 지우기)·
// JarvisTabController('다시 묻지 않기' 허용 모두 지우기)가 쓴다(캐릭터 앱 C6 — 뒤 둘은 카드 안, 지우는 줄 바로 아래: 카드의 세로 레이아웃이 자식 높이를 정하지 않으면
// 복제한 카드가 제 높이를 스스로 맞춘다). 되돌릴 수 있는 일(허용 지우기)이면 확인 글자를 보통 색으로(danger: false — 원본의 확인 글자는 위험색).
// 설정 창의 확인 카드는 모두 적어 두어(Track — Create가 만든 것은 저절로, 베이크된 '설정 초기화'·잠그기 카드는 배선하는 곳이) 펼쳐진 카드가 있는 동안
// 하단 [확인]·[취소]를 숨기게 한다(AnyOpen — 카드에 [취소]가 따로 있다, 스펙 2026-10-16 character-app-ui §9-1 ⑥⑩, 캐릭터 앱 C5). 창을 열 때·Esc 때는 하단 줄
// 표시기가 적어 둔 카드(Tracked)를 접는다(C5·C6 검토 후속 I2 — 펼친 채 창을 닫으면 다음에 열 때도 펼쳐져 하단 [확인]·[취소]가 숨은 채였다). 둘 다 그 창 안의
// 카드만 본다(AnyOpen의 창 인자 — C5·C6 검토 후속 M1, 캐릭터 앱 C9).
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
        /// 적어 둔 확인 카드 가운데 window 안(그 창 루트의 자손 — null이면 어느 창이든)에서 지금 화면에 펼쳐진 것(activeInHierarchy — 보고 있는 탭의 펼친 카드만
        /// 그렇다: 다른 탭 페이지·닫힌 창·보기로 숨긴 카드는 아니다)이 있는가. 하단 줄 표시기(SettingsSaveStatusView)가 설정 창 루트를 넘겨 조작 직후·1초마다 부른다 —
        /// 다른 창이 Create로 만든 카드는 세지 않는다(C5·C6 검토 후속 M1 — 캐릭터 앱 C9: 전에는 적어 둔 카드를 모두 셌다).
        /// </summary>
        public static bool AnyOpen(Transform window)
        {
            for (int i = 0; i < s_tracked.Count; i++)
                if (IsOpenIn(s_tracked[i], window)) return true;
            return false;
        }

        /// <summary>card가 window 안(null이면 어디든)에서 지금 화면에 펼쳐져 있는가.</summary>
        static bool IsOpenIn(GameObject card, Transform window)
            => card != null && card.activeInHierarchy && (window == null || card.transform.IsChildOf(window));

        /// <summary>
        /// 적어 둔 확인 카드(파괴된 옛 카드는 뺀다)의 사본 — 하단 줄 표시기(GUI/SettingsUi/SettingsSaveStatusView)가 창을 열 때·Esc 때 펼쳐 둔 카드를 접는 데 쓴다
        /// (C5·C6 검토 후속 I2). 읽기 전용 — 적는 것은 Track뿐이다.
        /// </summary>
        public static IReadOnlyList<GameObject> Tracked
        {
            get
            {
                s_tracked.RemoveAll(c => c == null);
                return s_tracked.ToArray();
            }
        }

        /// <summary>
        /// <paramref name="source"/>(베이크된 확인 카드)를 <paramref name="parent"/>의 <paramref name="siblingIndex"/> 자리에 복제해
        /// 안내·버튼 라벨을 바꾸고 버튼을 배선한 뒤 **비활성**으로 돌려준다. 두 버튼 모두 누르면 카드를 먼저 접는다.
        /// 원본에 영속 onClick이 남아 있어도 복제본에는 딸려 오지 않게 이벤트 인스턴스째 교체한다(가이드 버튼과 같은 방식).
        /// danger가 false면 확인 글자를 보통 색으로 바꾼다(원본 — 설정 초기화 — 의 확인 글자는 위험색). 부모의 세로 레이아웃이 자식 높이를 정하지 않으면(카드 안 —
        /// 자비스·내 목소리 카드) 복제본이 안내 글 높이를 따라 제 높이를 맞춘다(세로 맞춤). 원본이 없거나 구조(Notice·ConfirmOk·ConfirmCancel)가 다르면 복제본을 지우고 null.
        /// </summary>
        public static GameObject Create(Transform source, Transform parent, int siblingIndex, string name,
            string notice, string okLabel, string cancelLabel, Action onOk, Action onCancel, bool danger = true)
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
            if (!danger)
            {
                var okText = ok.GetComponentInChildren<TMP_Text>(true);
                if (okText != null) okText.color = UiTheme.TextPrimary;
            }
            FitHeightIfParentDoesNot(go, parent);
            ok.onClick = new Button.ButtonClickedEvent();
            cancel.onClick = new Button.ButtonClickedEvent();
            ok.onClick.AddListener(() => { go.SetActive(false); onOk?.Invoke(); });
            cancel.onClick.AddListener(() => { go.SetActive(false); onCancel?.Invoke(); });
            Track(go);
            return go;
        }

        /// <summary>
        /// 설정 창 안 어디서든 복제 원본('일반' 탭 '설정 초기화' 확인 카드 — Settings/SettingsLayoutSpec.ConfirmCardSourcePath, 설정 창 루트 기준)을 찾는다 —
        /// from에서 위로 올라가며 그 경로를 품은 루트(설정 창)를 찾는다. 없으면 null.
        /// </summary>
        public static Transform FindSource(Transform from)
        {
            for (var t = from; t != null; t = t.parent)
            {
                var source = t.Find(OpenMascotAI.Settings.SettingsLayoutSpec.ConfirmCardSourcePath);
                if (source != null) return source;
            }
            return null;
        }

        /// <summary>안내 글만 바꾼다(펼칠 때마다 수가 바뀌는 확인 — 자비스 '다시 묻지 않기' 허용 모두 지우기). 카드나 글이 없으면 아무것도 하지 않는다.</summary>
        public static void SetNotice(GameObject card, string notice)
        {
            var text = card != null ? FindByName(card.transform, NoticeName)?.GetComponent<TMP_Text>() : null;
            if (text != null) text.text = notice;
        }

        /// <summary>
        /// 부모의 세로 레이아웃이 자식 높이를 정하지 않으면(카드 안 — 자비스·내 목소리 카드의 세로 레이아웃은 childControlHeight=0이라 줄 높이를 sizeDelta로 둔다)
        /// 복제한 카드에 세로 맞춤을 달아 제 세로 레이아웃(안내 글 높이를 더한다)의 높이를 쓰게 한다. 페이지 목록(높이를 정한다)이면 그대로.
        /// </summary>
        static void FitHeightIfParentDoesNot(GameObject card, Transform parent)
        {
            if (!parent.TryGetComponent(out VerticalLayoutGroup group) || group.childControlHeight) return;
            if (!card.TryGetComponent(out ContentSizeFitter fit)) fit = card.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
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
        /// 방금 켠 카드의 레이아웃을 먼저 확정한다(Canvas.ForceUpdateCanvases — 매핑 창 확인 카드와 같은 방식). 카드 안에 붙어 제 높이를 스스로 맞추는 카드(세로 맞춤 —
        /// 자비스·내 목소리)는 그 한 번으로는 부모가 옛 높이로 자리를 잡아 아래 끝이 짧게 재어지므로(실빌드에서 버튼 줄이 창 아래에 걸렸다) 카드부터, 그다음 목록을
        /// 바로 다시 짜고 잰다(매핑 창 RebuildLayout과 같은 차례).
        /// </summary>
        public static void Reveal(RectTransform target)
        {
            if (target == null) return;
            var sr = target.GetComponentInParent<ScrollRect>();
            if (sr == null || sr.content == null) return;
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(target);       // 카드 제 높이(세로 맞춤)부터
            LayoutRebuilder.ForceRebuildLayoutImmediate(sr.content);   // 그다음 목록 — 카드를 품은 카드의 높이와 아래 줄 자리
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
