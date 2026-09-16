using OpenMascotAI.Characters.Ui;
using OpenMascotAI.Layout;
using UnityEngine;
using UnityEngine.UI;

using OpenMascotAI.GUI.Window;
using OpenMascotAI.GUI.Widgets;
namespace OpenMascotAI.GUI.Satellite
{
    /// <summary>
    /// 감정 카드(스펙 2026-09-16) — ThinkPanel에 붙어 배경 카드(그림자·테두리·채움·꼬리)를
    /// 런타임에 구성하고 표시/숨김·감정 적용을 담당한다.
    ///
    /// 두 가지 제약이 구조를 정한다:
    /// ① SatelliteLayoutEngine이 ThinkPanel.localScale을 주기적으로 덮어쓴다 → 팝 스케일을 쓰려면
    ///    WindowAnimator를 <b>안쪽 Card</b>에 붙여야 한다(ThinkPanel에 붙이면 무력화).
    /// ② ThinkPanel은 클릭스루 등록 대상이 아니다 → 카드의 모든 Image는 raycastTarget=false여야
    ///    한다. 하나라도 레이캐스트 대상이면 ClickThroughController의 EventSystem 폴백에 걸려
    ///    카드가 바탕화면 클릭을 삼킨다.
    /// </summary>
    public class ThinkBalloonView : MonoBehaviour
    {
        /// <summary>꼬리 방향 근거. null이면 오른쪽 스택(꼬리 왼쪽)으로 가정한다.</summary>
        public SatelliteLayoutEngine Engine;

        RectTransform _panel;
        RectTransform _card;
        WindowAnimator _anim;
        Image _border, _fill, _tailBorder, _tailFill, _image;
        bool _hasSide;
        HorizontalSide _side;

        /// <summary>퇴장 재생 중 — 이 동안 Show()가 들어오면 WindowAnimator에 되감기를 시켜야 한다
        /// (안 그러면 퇴장이 완주해 방금 띄우라고 한 카드가 사라진다).</summary>
        bool _hiding;

        /// <summary>카드가 실제로 보이는 중인가. 퇴장 페이드(0.12초) 동안 ThinkPanel.activeSelf는 아직 true라
        /// 표시 판정으로 쓸 수 없다 — 사라지는 중인 카드를 "떠 있다"고 보면 갱신이 헛돈다.</summary>
        public bool IsShown => !_hiding && gameObject.activeSelf && _card != null && _card.gameObject.activeSelf;

        /// <summary>View가 붙어 있으면 페이드 아웃, 없으면 즉시 비활성 — 숨김 호출부 2곳 공용.</summary>
        public static void HideOrDeactivate(GameObject thinkPanel)
        {
            if (thinkPanel == null) return;
            var view = thinkPanel.GetComponent<ThinkBalloonView>();
            if (view != null) view.Hide();
            else thinkPanel.SetActive(false);
        }

        void Awake() => EnsureBuilt();

        /// <summary>패널이 켜지는 모든 경로 공통 — Show()를 거치지 않고 ThinkPanel만 켜는 레거시 경로에서도
        /// 카드가 비어 보이지 않게 한다(Hide 완료 뒤 Card는 꺼진 채로 남는다).
        /// Show()의 "Card 먼저" 순서와 충돌하지 않는다 — 이미 켜져 있으면 no-op.</summary>
        void OnEnable()
        {
            EnsureBuilt();
            if (_card != null && !_card.gameObject.activeSelf) _card.gameObject.SetActive(true);
        }

        /// <summary>
        /// 카드 계층을 만든다(멱등). ThinkPanel은 씬에서 비활성이라 컴포넌트를 붙여도 Awake가 돌지
        /// 않는다 — 설치기(UiRuntimeBootstrap)가 붙인 직후 직접 부른다.
        /// 씬 초기 상태를 믿지 않고 크기·앵커·회전·raycastTarget을 전부 코드에서 정렬한다.
        /// </summary>
        public void EnsureBuilt()
        {
            if (_card != null) return;
            _panel = (RectTransform)transform;
            // 엔진이 pivot(0,0) + 오버레이 캔버스를 전제로 position을 찍는다 — 씬 베이크에 기대지 않고 못 박는다.
            _panel.anchorMin = _panel.anchorMax = _panel.pivot = Vector2.zero;
            _panel.sizeDelta = ThinkBalloonGeometry.CardSize;

            _card = _panel.Find("Card") as RectTransform;
            if (_card == null)
            {
                var go = new GameObject("Card", typeof(RectTransform));
                _card = (RectTransform)go.transform;
                _card.SetParent(_panel, false);
            }
            Stretch(_card, 0f, 0f);
            _card.localScale = Vector3.one;

            var shadow = MakeImage(_card, "Shadow", UiSprites.Shadow);
            Stretch((RectTransform)shadow.transform, -ThinkBalloonGeometry.ShadowSpread, ThinkBalloonGeometry.ShadowDrop);
            shadow.color = new Color(0f, 0f, 0f, 0.45f);

            _border = MakeImage(_card, "Border", UiSprites.RoundedWindow);
            Stretch((RectTransform)_border.transform, 0f, 0f);
            _border.color = UiTheme.EmotionIdle;

            _fill = MakeImage(_card, "Fill", UiSprites.RoundedWindow);
            Stretch((RectTransform)_fill.transform, ThinkBalloonGeometry.BorderWidth, 0f);
            _fill.color = UiTheme.Surface;

            _tailBorder = MakeImage(_card, "TailBorder", UiSprites.Triangle);
            Center((RectTransform)_tailBorder.transform, ThinkBalloonGeometry.TailBase, ThinkBalloonGeometry.TailHeight);
            _tailBorder.color = UiTheme.EmotionIdle;

            _tailFill = MakeImage(_card, "TailFill", UiSprites.Triangle);
            Center((RectTransform)_tailFill.transform, ThinkBalloonGeometry.TailBase, ThinkBalloonGeometry.TailHeight);
            _tailFill.color = UiTheme.Surface;

            _image = AdoptEmotionImage();

            // WindowAnimator는 카드 계층이 다 만들어진 뒤에 붙인다 — OnEnable(등장 재생)이
            // 반쯤 만들어진 계층에서 돌지 않게.
            _anim = _card.GetComponent<WindowAnimator>();
            if (_anim == null) _anim = _card.gameObject.AddComponent<WindowAnimator>();

            // 클릭스루 계약(클래스 주석 ②) 1회 스윕 — 누가 나중에 Image를 하나 더 얹어도
            // 카드가 바탕화면 클릭을 삼키지 않게. 입양해 온 이미지까지 포함한다.
            foreach (var g in _card.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;

            UpdateTail(force: true);
        }

        /// <summary>감정 카드를 띄운다(꺼져 있었으면 등장 재생, 이미 떠 있으면 내용만 교체).</summary>
        public void Show(string slot, Sprite sprite)
        {
            EnsureBuilt();
            ApplyEmotion(slot, sprite);
            // Card를 먼저 켠다 — ThinkPanel이 꺼져 있는 동안엔 OnEnable이 안 돌고,
            // 이어서 ThinkPanel을 켤 때 비로소 한 번 돌아 등장이 정확히 1회 재생된다.
            if (!_card.gameObject.activeSelf) _card.gameObject.SetActive(true);
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            else if (_hiding && _anim != null) _anim.Show();   // 퇴장 중이었다면 되감는다
            _hiding = false;
            UpdateTail(force: true);
        }

        /// <summary>이미지·테두리 색만 교체 — 등장 애니메이션 없음(감정 전환·설정에서 슬롯 이미지 변경).</summary>
        public void ApplyEmotion(string slot, Sprite sprite)
        {
            EnsureBuilt();
            var c = EmotionCardPalette.BorderFor(slot);
            if (_border != null) _border.color = c;
            if (_tailBorder != null) _tailBorder.color = c;
            // sprite가 null이면 직전 이미지를 유지한다(구 ApplyBalloonSprite와 같은 동작).
            if (sprite != null && _image != null) _image.sprite = sprite;
        }

        /// <summary>페이드 아웃 후 ThinkPanel을 비활성으로 — 레이아웃 엔진이 자리를 비우도록.</summary>
        public void Hide()
        {
            if (!gameObject.activeSelf) return;
            EnsureBuilt();
            if (_anim == null) { gameObject.SetActive(false); return; }
            _hiding = true;
            _anim.Hide(() =>
            {
                if (this == null) return;
                _hiding = false;
                gameObject.SetActive(false);
            });
        }

        void LateUpdate() => UpdateTail(force: false);

        /// <summary>꼬리는 방향이 바뀐 프레임에만 만진다 — 위성 레이아웃의 유휴 절감 원칙과 같다.</summary>
        void UpdateTail(bool force)
        {
            var side = Engine != null ? Engine.CurrentSpeechSide : HorizontalSide.Right;
            if (!force && _hasSide && side == _side) return;
            _side = side;
            _hasSide = true;
            PlaceTail(_tailBorder, side, border: true);
            PlaceTail(_tailFill, side, border: false);
        }

        static void PlaceTail(Image img, HorizontalSide side, bool border)
        {
            if (img == null) return;
            var p = ThinkBalloonGeometry.Tail(side, border);
            var rt = (RectTransform)img.transform;
            rt.anchoredPosition = p.AnchoredPosition;
            rt.localRotation = Quaternion.Euler(0f, 0f, p.ZRotation);
        }

        /// <summary>씬의 ThinkCharacterImage를 카드 안으로 들인다 — 삭제하고 새로 만들면
        /// EmotialController.thinkBalloonImage의 씬 직렬화 참조가 끊긴다.</summary>
        Image AdoptEmotionImage()
        {
            var t = _panel.Find("ThinkCharacterImage") ?? _card.Find("ThinkCharacterImage");
            Image img;
            if (t != null)
            {
                t.SetParent(_card, false);
                img = t.GetComponent<Image>();
                if (img == null) img = t.gameObject.AddComponent<Image>();
            }
            else
            {
                Debug.LogWarning("[ThinkBalloonView] ThinkCharacterImage 없음 — 새로 만든다");   // loc-ignore
                img = MakeImage(_card, "ThinkCharacterImage", null);
            }
            var rt = (RectTransform)img.transform;
            Stretch(rt, ThinkBalloonGeometry.Padding, 0f);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.type = Image.Type.Simple;
            rt.SetAsLastSibling();   // 카드 맨 위
            return img;
        }

        static Image MakeImage(RectTransform parent, string name, Sprite sprite)
        {
            var t = parent.Find(name) as RectTransform;
            if (t == null)
            {
                var go = new GameObject(name, typeof(RectTransform));
                t = (RectTransform)go.transform;
                t.SetParent(parent, false);
            }
            var img = t.GetComponent<Image>();
            if (img == null) img = t.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            // 9-slice 스프라이트만 Sliced — 삼각형은 border가 0이라 Simple로 늘린다.
            img.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.preserveAspect = false;
            img.raycastTarget = false;   // 클릭스루 유지 — 위 클래스 주석 ② 참조
            t.localScale = Vector3.one;
            t.localRotation = Quaternion.identity;
            t.SetAsLastSibling();        // 호출 순서 = z순서 — 재사용(부분 계층)에서도 결정적으로
            return img;
        }

        /// <summary>부모를 꽉 채우되 사방으로 <paramref name="inset"/>만큼 줄인다(음수면 키운다).
        /// <paramref name="yOffset"/>은 아래로 내리는 거리(그림자용).</summary>
        static void Stretch(RectTransform rt, float inset, float yOffset)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(inset, inset - yOffset);
            rt.offsetMax = new Vector2(-inset, -inset - yOffset);
        }

        static void Center(RectTransform rt, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, height);
        }
    }
}
