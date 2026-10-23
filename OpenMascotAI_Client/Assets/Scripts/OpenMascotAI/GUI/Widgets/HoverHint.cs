// ──────────────────────────────────────────────────────────────────────────────
// GUI/Widgets/HoverHint.cs
// 풍선 도움말(스펙 2026-10-16 character-app-ui §5-1) — 대상 위에 커서가 잠깐 머물면 대상 아래(자리가 없으면 위)에 짧은 글 카드를 띄운다.
// 상태등 풍선(StatusLights)과 같은 지연 규칙(Layout/HoverDelay)·SetActive만 쓰는 방식이고, 레이캐스트 대상은 만들지 않는다(투명 창 클릭 통과 보존).
// 커서 위치는 Legacy Input(클릭 투과 중에도 갱신 — StatusLights와 같은 출처). 자리 계산은 Layout/HoverHintPlacement.
// 풍선 글은 사람이 검토하는 보조 설명이라 기본 화면 글 검사가 건너뛴다(UiTextRole.Tip).
// 대상이 스크롤 목록 안이면(설정 창 카드 머리의 '바로 저장' 배지 등) 커서가 그 목록의 보이는 칸(viewport) 안에 있을 때만 띄운다 — 스크롤로 가려진 대상의 자리에
// 커서가 와도(아래 줄·제목줄 위) 풍선이 뜨지 않게(캐릭터 앱 C5).
// 쓰는 곳: '고급 설정 보기' 스위치(C2)·숨긴 값 알림 [보기](C2)·'바로 저장' 표시(C5 — SaveInstantlyBadges)·표정·모션 창의 원래 파일 경로(C8).
// 풍선 카드는 판의 레이아웃 묶음 밖이다(LayoutElement.ignoreLayout — 표정·모션 창 판(CharacterMappingPanel)은 루트에 세로 묶음이 있어 풍선이 묶음의 마지막 자식이
// 되면 창 폭 띠로 붙고 본문이 줄어 버튼이 뛰었다, 캐릭터 앱 C9 — C7·C8 검토 후속 I-1). 풍선 글은 서식 태그를 읽지 않는다(원래 파일 경로 글 — richText 끔).
// EN: Hover hint — after the usual hover delay, shows a small text card below (or above) the target inside a layer; SetActive only,
//     no raycast targets; skipped by the simple-view text check. Inside a scroll list it only shows while the cursor is in the visible viewport.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.Widgets
{
    /// <summary>풍선 도움말 — 대상에 붙여 두면 커서가 머물 때 글 카드를 띄운다.</summary>
    public sealed class HoverHint : MonoBehaviour
    {
        const float PadX = 10f, PadY = 5f;
        /// <summary>풍선 글의 최대 폭(px) — 넘으면 줄을 바꾼다.</summary>
        const float MaxTextWidth = 340f;
        const string TipName = "HoverHintTip";

        static readonly Vector3[] s_corners = new Vector3[4];
        readonly HoverDelay _hover = new HoverDelay();
        RectTransform _target, _layer, _tipRt;
        RectTransform _clip;   // 대상이 든 스크롤 목록의 보이는 칸(없으면 null) — Attach가 정한다
        TMP_Text _tipText;
        string _text = "";
        bool _shown;
        bool _buildFailed;

        /// <summary>
        /// target에 풍선을 단다(이미 있으면 그 풍선의 판·글만 바꾼다 — 이미 만든 풍선 카드는 새 판으로 옮긴다). layer = 풍선을 그릴 판(대상이 든 창의 루트 —
        /// 창 위에 그려지고 창을 벗어나지 않는다). text는 번역된 글(부르는 쪽이 Loc.T). target·layer가 없으면 null.
        /// </summary>
        public static HoverHint Attach(RectTransform target, RectTransform layer, string text)
        {
            if (target == null || layer == null) return null;
            var hint = target.GetComponent<HoverHint>();
            if (hint == null) hint = target.gameObject.AddComponent<HoverHint>();
            // 판이 바뀌면 이미 만든 풍선 카드도 새 판 아래로 — 옛 판에 남으면 자리 계산(새 판 기준)과 그리는 곳이 어긋난다(C1 검토 후속 M5)
            if (hint._tipRt != null && hint._layer != layer) hint._tipRt.SetParent(layer, false);
            hint._target = target;
            hint._layer = layer;
            var scroll = target.GetComponentInParent<ScrollRect>(true);
            hint._clip = scroll != null ? (scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform) : null;
            hint.SetText(text);
            return hint;
        }

        /// <summary>풍선 글을 바꾼다 — 비우면 띄우지 않는다.</summary>
        public void SetText(string text)
        {
            _text = text ?? "";
            if (_tipText != null) _tipText.text = _text;
            if (_shown) Place();
        }

        /// <summary>커서가 대상 위에 머무는지 보고 띄우거나 숨긴다(상태등 풍선과 같은 지연).</summary>
        void LateUpdate()
        {
            int hovered = -1;
            if (_target != null && _layer != null && _text.Length > 0)
            {
                var canvas = _target.GetComponentInParent<Canvas>();
                var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                if (RectTransformUtility.RectangleContainsScreenPoint(_target, Input.mousePosition, cam)
                    && (_clip == null || RectTransformUtility.RectangleContainsScreenPoint(_clip, Input.mousePosition, cam))) hovered = 0;
            }
            bool show = _hover.Update(hovered, Time.unscaledTime) == 0;
            if (show == _shown) return;
            if (show && !EnsureTip()) return;
            _shown = show;
            if (!show) { _tipRt.gameObject.SetActive(false); return; }
            _tipText.text = _text;
            _tipRt.gameObject.SetActive(true);   // 켜고 나서 크기·자리를 맞춘다(같은 LateUpdate 안 — 빈 카드가 그려지는 프레임은 없다)
            Place();
        }

        /// <summary>대상이 꺼지면 풍선도 내린다.</summary>
        void OnDisable()
        {
            _shown = false;
            if (_tipRt != null) _tipRt.gameObject.SetActive(false);
        }

        /// <summary>풍선은 이 컴포넌트가 만든 런타임 오브젝트라 함께 치운다.</summary>
        void OnDestroy()
        {
            if (_tipRt != null) Destroy(_tipRt.gameObject);
        }

        /// <summary>글 크기에 맞춰 카드 크기를 정하고, 대상 아래(자리가 없으면 위)에 판 안으로 둔다.</summary>
        void Place()
        {
            if (_tipRt == null || _tipText == null || _layer == null || _target == null) return;
            var pref = _tipText.GetPreferredValues(_text, MaxTextWidth, 0f);
            var size = new Vector2(Mathf.Ceil(Mathf.Min(pref.x, MaxTextWidth)) + PadX * 2f, Mathf.Ceil(pref.y) + PadY * 2f);
            _tipRt.sizeDelta = size;
            _target.GetWorldCorners(s_corners);   // 0 = 왼쪽 아래, 2 = 오른쪽 위
            Vector2 a = _layer.InverseTransformPoint(s_corners[0]);
            Vector2 b = _layer.InverseTransformPoint(s_corners[2]);
            var target = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            var layerRect = _layer.rect;
            var pos = HoverHintPlacement.Place(target, size, layerRect);
            _tipRt.anchoredPosition = pos - layerRect.min;   // 기준점 = 판의 왼쪽 아래
            _tipRt.SetAsLastSibling();
        }

        /// <summary>
        /// 풍선 카드를 처음 쓸 때 판 아래에 만든다 — 상태등 풍선과 같은 둥근 카드·Surface 색, 글자는 작은 글씨·본문 색, 레이캐스트 대상 없음, 판의 레이아웃 묶음 밖
        /// (ignoreLayout — 판에 세로 묶음이 있어도 끌려 들어가지 않는다). 한글 글꼴은 대상 안의 글에서(없으면 판 안의 글에서) 빌린다. 못 만들면 false(다시 시도하지 않는다).
        /// </summary>
        bool EnsureTip()
        {
            if (_tipRt != null) return true;
            if (_buildFailed) return false;
            var source = _target.GetComponentInChildren<TMP_Text>(true);
            if (source == null) source = _layer.GetComponentInChildren<TMP_Text>(true);   // '??'는 쓰지 않는다 — 에디터의 컴포넌트 가짜 null(C7·C8 검토 후속 I-2)
            if (source == null || source.font == null) { _buildFailed = true; return false; }

            var go = new GameObject(TipName, typeof(RectTransform));
            go.SetActive(false);
            _tipRt = (RectTransform)go.transform;
            _tipRt.SetParent(_layer, false);
            go.AddComponent<LayoutElement>().ignoreLayout = true;   // 판의 레이아웃 묶음 밖(C7·C8 검토 후속 I-1 — 표정·모션 창 판의 세로 묶음)
            _tipRt.anchorMin = _tipRt.anchorMax = Vector2.zero;
            _tipRt.pivot = Vector2.zero;
            _tipRt.localScale = Vector3.one;
            var bg = go.AddComponent<Image>();
            bg.sprite = UiSprites.RoundedControl;
            bg.type = Image.Type.Sliced;
            bg.color = UiTheme.Surface;
            bg.raycastTarget = false;
            UiTextRole.Mark(go, UiTextRole.Kind.Tip);   // 풍선 글은 기본 화면 글 검사 밖(사람이 검토)

            var textGo = new GameObject("Label", typeof(RectTransform));
            var textRt = (RectTransform)textGo.transform;
            textRt.SetParent(_tipRt, false);
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(PadX, PadY);
            textRt.offsetMax = new Vector2(-PadX, -PadY);
            _tipText = textGo.AddComponent<TextMeshProUGUI>();
            _tipText.font = source.font;
            _tipText.fontSharedMaterial = source.fontSharedMaterial;
            _tipText.fontSize = UiTheme.FontSmall;
            _tipText.color = UiTheme.TextPrimary;
            _tipText.alignment = TextAlignmentOptions.TopLeft;
            _tipText.textWrappingMode = TextWrappingModes.Normal;
            _tipText.overflowMode = TextOverflowModes.Overflow;
            _tipText.raycastTarget = false;
            _tipText.richText = false;   // 풍선 글은 평문 — 파일 경로에 '<'가 들어도 태그로 읽지 않는다(C7·C8 검토 후속 M-13)
            return true;
        }
    }
}
