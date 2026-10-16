// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/HiddenValuesNotice.cs
// 숨긴 값 알림 줄(스펙 2026-10-16 character-app-ui §4-6, 공통 설계 §4-3) — '고급 설정 보기'가 꺼져 있을 때 그 페이지의 고급 칸 값이 기본값과 다르면 페이지
// 맨 아래(관리 패널과 같은 자리 — '일반' 탭은 '설정 초기화' 카드 바로 위)에 한 줄: "고급 설정에서 바꾼 값이 {N}개 있어요 ({이름, 이름})" + [보기].
// [보기]는 스위치를 켜고(바로 저장 — SettingsViewFilter.SetAdvanced) 보기가 바뀐 뒤 보이는 첫 바뀐 칸(상황으로 숨은 칸 — 대기 모션을 끈 무작위 칸 — 은
// 건너뛰고, 다 숨었으면 첫 칸의 카드)으로 스크롤한 뒤 잠깐 강조한다. 강조한 글자와 원래 색은 필드에 두어 페이지가 숨거나 창이 닫히면(OnDisable)·다시
// 누르기 전에 되돌린다(C2 검토 후속 M1·M2 — 코루틴이 멈추면 강조색이 남았다). 판정은 순수 Settings/HiddenValues(비교 대상 =
// [확인]이면 저장될 값 — SettingsService.Active, 화면 품질이 정한 최대 프레임은 GraphicsPresetLibrary의 권장 fps로 뺀다). 줄은 런타임이 끼우는 줄이라 카드가
// 아니다(이름 앞붙이 SettingLevels.RuntimeRowPrefix — 베이커 순서 검사·기동 자가 점검 밖). 컴포넌트는 페이지(ContentArea/<페이지>)에 붙어 그 페이지가 보이는
// 동안만 0.5초마다 다시 센다(편집 중인 Draft를 따라간다). 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
// 부르는 곳: UiRuntimeBootstrap.Install(AdvancedViewSwitch 뒤 — InstallAll).
// EN: Hidden-values line at the bottom of a settings page while "Show advanced" is off — counts advanced values that differ from the
//     defaults (Settings/HiddenValues, Draft while editing) and offers [Show], which turns the view on, scrolls to the first such
//     field and flashes it. Lives on the page object; refreshes while the page is visible.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections;
using System.Collections.Generic;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Layout;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>한 설정 페이지의 숨긴 값 알림 줄 — 페이지 오브젝트에 붙는다.</summary>
    public sealed class HiddenValuesNotice : MonoBehaviour
    {
        /// <summary>알림 줄 오브젝트 이름(페이지 Viewport/Content의 직계 자식 — 카드가 아니다).</summary>
        public const string RowName = SettingLevels.RuntimeRowPrefix + "HiddenValues";
        /// <summary>알림 글 — {0} = 바꾼 값 수, {1} = 쉬운 이름들(관리 패널과 같은 말, 영어 "Changed in advanced settings: {0} ({1})").</summary>
        public const string NoticeFormat = "고급 설정에서 바꾼 값이 {0}개 있어요 ({1})";   // loc-key
        /// <summary>[보기] 버튼 글.</summary>
        public const string ShowLabel = "보기";   // loc-key
        /// <summary>[보기] 풍선 도움말.</summary>
        public const string ShowTip = "'고급 설정 보기'를 켜고 그 칸으로 가요";   // loc-key

        const float RefreshInterval = 0.5f;   // 페이지가 보이는 동안 다시 세는 간격(초)
        const float FlashSeconds = 1.5f;      // [보기] 뒤 첫 칸을 강조하는 시간(초)
        const float RowHeight = 44f;          // 알림 줄 높이(px) — 글이 두 줄까지

        string _page;
        RectTransform _row;
        TMP_Text _text;
        Func<int, int> _suggestedFps;
        float _next;
        TMP_Text[] _flashLabels;   // 지금 강조 중인 글자(없으면 null) — 되돌릴 대상
        Color[] _flashOriginal;    // 그 글자들의 원래 색

        /// <summary>
        /// 숨긴 값이 있을 수 있는 페이지마다(단계 표에 알림 이름이 있는 고급 줄이 있는 페이지) 알림 줄을 만든다(멱등). 줄 모양은 자비스 탭의 비활성
        /// RowTemplate(라벨 + 버튼)을 복제한다. 만든 페이지 수를 돌려준다(템플릿이 없으면 0과 경고 한 줄).
        /// </summary>
        public static int InstallAll(RectTransform settingRt)
        {
            var template = settingRt != null
                ? settingRt.Find("ContentArea/Jarvis/Viewport/Content/Card/" + JarvisTabNames.RowTemplate) as RectTransform
                : null;
            if (template == null) { Debug.LogWarning("[SettingsView] 숨긴 값 알림 — 자비스 RowTemplate 없음, 알림 생략"); return 0; }
            var pages = new List<string>();
            foreach (var e in SettingLevels.All)
                if (e.Level == SettingLevel.Advanced && e.NoticeName != null && !pages.Contains(e.Page)) pages.Add(e.Page);
            var lib = GraphicsPresetLibrary.LoadDefault();
            Func<int, int> fps = lib != null ? (Func<int, int>)lib.SuggestedFpsOf : null;
            int made = 0;
            foreach (var page in pages)
            {
                var pageTr = settingRt.Find("ContentArea/" + page);
                var content = pageTr != null ? pageTr.Find("Viewport/Content") : null;
                if (content == null) continue;
                // 이미 있으면 그것을 — 'GetComponent() ?? AddComponent()'는 Unity의 파괴된 오브젝트 판정을 건너뛴다(C3 검토 후속 M11)
                if (!pageTr.TryGetComponent(out HiddenValuesNotice notice)) notice = pageTr.gameObject.AddComponent<HiddenValuesNotice>();
                if (notice.Build(page, content, template, settingRt, fps)) made++;
            }
            Debug.Log("[SettingsView] 숨긴 값 알림 줄 " + made + "곳(" + string.Join(", ", pages) + ")");
            return made;
        }

        /// <summary>줄을 만들어 페이지 맨 아래(일반 탭은 '설정 초기화' 간격 줄 바로 위)에 둔다. 이미 있으면 그 줄을 쓴다.</summary>
        bool Build(string page, Transform content, RectTransform template, RectTransform settingRt, Func<int, int> fps)
        {
            _page = page;
            _suggestedFps = fps;
            var existing = content.Find(RowName) as RectTransform;
            _row = existing != null ? existing : (RectTransform)Instantiate(template.gameObject, content, false).transform;   // 템플릿이 비활성이라 복제본도 비활성
            _row.name = RowName;
            _row.SetSiblingIndex(SiblingIndexFor(content, _row));
            if (!_row.TryGetComponent(out LayoutElement le)) le = _row.gameObject.AddComponent<LayoutElement>();
            le.minHeight = RowHeight;
            le.preferredHeight = RowHeight;
            _row.sizeDelta = new Vector2(_row.sizeDelta.x, RowHeight);

            _text = _row.Find(JarvisTabNames.Label)?.GetComponent<TMP_Text>();
            if (_text != null)
            {
                _text.color = UiTheme.TextSecondary;
                _text.fontSize = UiTheme.FontMedium;
                _text.textWrappingMode = TextWrappingModes.Normal;
                _text.overflowMode = TextOverflowModes.Ellipsis;
                _text.raycastTarget = false;
            }
            var button = _row.Find(JarvisTabNames.Button)?.GetComponent<Button>();
            if (button == null || _text == null) { Debug.LogWarning("[SettingsView] 숨긴 값 알림 줄 결손 — " + page); return false; }
            var buttonLabel = button.GetComponentInChildren<TMP_Text>(true);
            if (buttonLabel != null) { buttonLabel.text = Loc.T(ShowLabel); buttonLabel.color = UiTheme.TextPrimary; }
            button.onClick = new Button.ButtonClickedEvent();   // 템플릿에 남은 영속 호출을 버린다
            button.onClick.AddListener(OnShow);
            HoverHint.Attach((RectTransform)button.transform, settingRt, Loc.T(ShowTip));
            SettingsViewFilter.ViewChanged += _ => Refresh();
            Refresh();
            return true;
        }

        /// <summary>줄 자리 — '설정 초기화' 간격 줄(또는 카드) 바로 앞, 그런 카드가 없는 페이지는 마지막 카드 바로 뒤(줄 자신은 세지 않는다).</summary>
        static int SiblingIndexFor(Transform content, Transform self)
        {
            var anchor = content.Find(SettingsLayoutSpec.ResetGapName) ?? content.Find(SettingsLayoutSpec.ResetCardId);
            if (anchor != null)
            {
                int at = anchor.GetSiblingIndex();
                return self.GetSiblingIndex() < at ? at - 1 : at;
            }
            int last = -1;
            foreach (Transform child in content)
                if (child != self && child.Find("CardHeader") != null) last = child.GetSiblingIndex();
            int index = last + 1;
            return self.GetSiblingIndex() <= last ? index - 1 : index;
        }

        /// <summary>페이지가 다시 보이면 바로 센다.</summary>
        void OnEnable() => _next = 0f;

        /// <summary>페이지가 숨거나 창이 닫혔다 — 강조 코루틴은 멈췄으니 강조한 글자를 원래 색으로 되돌린다(C2 검토 후속 M1).</summary>
        void OnDisable() => EndFlash();

        /// <summary>페이지가 보이는 동안 RefreshInterval마다 다시 센다(편집 중인 Draft를 따라간다).</summary>
        void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + RefreshInterval;
            Refresh();
        }

        /// <summary>
        /// 고급이 꺼져 있고 바꾼 값이 있으면 줄을 보이고 글을 맞춘다, 아니면 숨긴다. 이름은 번역(Loc.T — SettingLevels의 // loc-key 원문)해 ", "로 잇는다.
        /// </summary>
        public void Refresh()
        {
            if (_row == null) return;
            string text = null;
            if (!SettingsViewFilter.Advanced && SettingsService.Active != null)
            {
                var changed = HiddenValues.Changed(_page, SettingsService.Active, _suggestedFps);
                if (changed.Count > 0)
                {
                    var names = HiddenValues.NoticeNames(changed);
                    var shown = new string[names.Count];
                    for (int i = 0; i < names.Count; i++) shown[i] = Loc.T(names[i]);
                    text = Loc.F(NoticeFormat, changed.Count, string.Join(", ", shown));
                }
            }
            bool show = text != null;
            if (show && _text != null && _text.text != text) _text.text = text;
            if (_row.gameObject.activeSelf != show) _row.gameObject.SetActive(show);
        }

        /// <summary>[보기] — '고급 설정 보기'를 켜고(바로 저장) 보이는 첫 바뀐 칸으로 스크롤해 잠깐 강조한다. 앞 강조가 남아 있으면 먼저 되돌린다.</summary>
        void OnShow()
        {
            var changed = HiddenValues.Changed(_page, SettingsService.Active, _suggestedFps);
            EndFlash();
            SettingsViewFilter.SetAdvanced(true);
            if (changed.Count > 0 && isActiveAndEnabled) StartCoroutine(RevealAndFlash(changed));
        }

        /// <summary>
        /// 보기가 바뀐 레이아웃이 반영된 뒤 보이는 첫 바뀐 칸(RevealTarget)이 보이게 스크롤하고(최소한만), 그 안의 글자를 강조색으로 잠깐 바꿨다 되돌린다
        /// (알파는 건드리지 않는다). 강조한 글자·원래 색은 필드에 둔다 — 중간에 멈춰도 OnDisable·다음 [보기]가 되돌린다.
        /// </summary>
        IEnumerator RevealAndFlash(List<HiddenValueChange> changed)
        {
            yield return null;
            var target = RevealTarget(changed);
            if (target == null) yield break;
            InlineConfirmCard.Reveal(target);
            _flashLabels = target.GetComponentsInChildren<TMP_Text>(false);
            _flashOriginal = new Color[_flashLabels.Length];
            for (int i = 0; i < _flashLabels.Length; i++) { _flashOriginal[i] = _flashLabels[i].color; _flashLabels[i].color = UiTheme.Accent; }
            yield return new WaitForSecondsRealtime(FlashSeconds);
            EndFlash();
        }

        /// <summary>
        /// [보기]가 갈 곳(C2 검토 후속 M2) — 바뀐 칸 가운데 보기를 적용한 뒤 지금 보이는(activeInHierarchy) 첫 줄. 모두 상황으로 숨었으면(대기 모션을 끈 무작위·고정 칸)
        /// 첫 칸이 든 카드(CardHeader를 자식으로 가진 가장 가까운 조상). 없으면 null.
        /// </summary>
        static RectTransform RevealTarget(List<HiddenValueChange> changed)
        {
            if (changed == null || changed.Count == 0) return null;
            foreach (var c in changed)
            {
                var row = SettingsViewFilter.RowOf(c.Entry);
                if (row != null && row.gameObject.activeInHierarchy) return row;
            }
            for (Transform t = SettingsViewFilter.RowOf(changed[0].Entry); t != null; t = t.parent)
                if (t.Find("CardHeader") != null) return t.gameObject.activeInHierarchy ? t as RectTransform : null;
            return null;
        }

        /// <summary>강조한 글자를 원래 색으로 되돌리고 비운다(강조 중이 아니면 아무것도 안 한다).</summary>
        void EndFlash()
        {
            if (_flashLabels == null) return;
            for (int i = 0; i < _flashLabels.Length; i++)
                if (_flashLabels[i] != null) _flashLabels[i].color = _flashOriginal[i];
            _flashLabels = null;
            _flashOriginal = null;
        }
    }
}
