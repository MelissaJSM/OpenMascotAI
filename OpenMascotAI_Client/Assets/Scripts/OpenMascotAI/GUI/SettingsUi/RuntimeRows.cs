// ──────────────────────────────────────────────────────────────────────────────
// GUI/SettingsUi/RuntimeRows.cs
// 설정 창 런타임 줄의 공용 도우미(C4a 검토 후속) — ① 견본 찾기: 자비스 탭 카드의 RowTemplate·ToggleTemplate(자리는 순수 Settings/RowTemplateSource, EditMode
// RowTemplateSceneTests가 씬에서 본다). ② 줄 복제: 높이 RowHeight, 라벨은 줄 높이로 늘린 회색 보조 글(두 줄까지), 템플릿에 남은 영속 호출은 버린다. ③ 버튼 글.
// ④ [관리 패널 열기]: 열기를 페이지 밖의 GameManager에서 돌린다. 쓰는 곳: 서버 연결 탭 상태 카드(ServerStatusExtras)·숨긴 값 알림(HiddenValuesNotice)·캐릭터 탭
// 안내 줄(CharacterServerHint)·그래픽 탭 '직접 설정' 안내(GraphicsCustomNotes)·'고급 설정 보기' 스위치(AdvancedViewSwitch — 견본 찾기만). 전에는 다섯 곳이 견본
// 경로를 따로 적었고, 숨긴 값 알림만 라벨 늘리기를 빠뜨려 두 줄 글이 첫 줄 끝에서 말줄임이 됐다. 보이고 숨기는 것은 SetActive만(투명 창 알파 0 프레임 금지).
// EN: Shared helper for runtime settings rows — template lookup (Jarvis card RowTemplate/ToggleTemplate, path in Settings/RowTemplateSource),
//     row cloning with a stretched two-line label, button labels, and opening the control panel on a long-lived host.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Layout;
using OpenMascotAI.Server;
using OpenMascotAI.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI.SettingsUi
{
    /// <summary>설정 창 런타임 줄 공용 도우미 — 견본 찾기·줄 복제·라벨 늘리기·버튼 글·[관리 패널 열기].</summary>
    public static class RuntimeRows
    {
        /// <summary>복제한 줄의 높이(px) — 글이 두 줄까지.</summary>
        public const float RowHeight = 44f;

        /// <summary>라벨 + 버튼 줄 견본(자비스 탭 카드의 비활성 RowTemplate). 설정 창 루트가 없거나 견본이 없으면 null.</summary>
        public static RectTransform RowTemplate(Transform settingRt)
            => settingRt != null ? settingRt.Find(RowTemplateSource.RowTemplatePath) as RectTransform : null;

        /// <summary>라벨 + 스위치 줄 견본(자비스 탭 카드의 비활성 ToggleTemplate). 없으면 null.</summary>
        public static RectTransform ToggleTemplate(Transform settingRt)
            => settingRt != null ? settingRt.Find(RowTemplateSource.ToggleTemplatePath) as RectTransform : null;

        /// <summary>
        /// 견본을 복제한 줄(이미 있으면 그 줄)을 parent의 index 자리에 둔다 — 높이 RowHeight, 라벨은 StretchLabel, 버튼의 영속 호출은 버린다. 줄을 켜서 돌려준다
        /// (보일지는 부르는 쪽이 SetActive로 정한다). 라벨·버튼이 없으면 그 out은 null.
        /// </summary>
        public static RectTransform CloneRow(Transform parent, RectTransform template, string name, int index, out TMP_Text label, out Button button)
        {
            var existing = parent.Find(name) as RectTransform;
            var row = existing != null ? existing : (RectTransform)UnityEngine.Object.Instantiate(template.gameObject, parent, false).transform;   // 템플릿이 비활성이라 복제본도 비활성
            row.name = name;
            row.SetSiblingIndex(Mathf.Min(index, parent.childCount - 1));
            if (!row.TryGetComponent(out LayoutElement le)) le = row.gameObject.AddComponent<LayoutElement>();
            le.minHeight = RowHeight;
            le.preferredHeight = RowHeight;
            row.sizeDelta = new Vector2(row.sizeDelta.x, RowHeight);
            label = row.Find(RowTemplateSource.Label)?.GetComponent<TMP_Text>();
            if (label != null) StretchLabel(label);
            button = row.Find(RowTemplateSource.Button)?.GetComponent<Button>();
            if (button != null) button.onClick = new Button.ButtonClickedEvent();
            if (!row.gameObject.activeSelf) row.gameObject.SetActive(true);
            return row;
        }

        /// <summary>
        /// 복제한 줄의 라벨을 줄 높이만큼 위아래로 늘리고 회색 보조 글(두 줄까지, 넘치면 말줄임)로 — 템플릿 라벨은 가운데 앵커에 높이 34px 고정이라 두 줄(16pt 약 40px)이
        /// 들어가지 못하고 첫 줄 끝에서 말줄임이 됐다(2026-10-17 실빌드 캡처). 가로 자리·버튼 몫은 그대로.
        /// </summary>
        public static void StretchLabel(TMP_Text label)
        {
            var lrt = label.rectTransform;
            lrt.anchorMin = new Vector2(lrt.anchorMin.x, 0f);
            lrt.anchorMax = new Vector2(lrt.anchorMax.x, 1f);
            lrt.sizeDelta = new Vector2(lrt.sizeDelta.x, 0f);
            lrt.anchoredPosition = new Vector2(lrt.anchoredPosition.x, 0f);
            label.color = UiTheme.TextSecondary;
            label.fontSize = UiTheme.FontMedium;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
        }

        /// <summary>버튼 글(번역은 부르는 쪽 — ServerCauseModel 등).</summary>
        public static void SetButtonLabel(Button button, string text)
        {
            var t = button != null ? button.GetComponentInChildren<TMP_Text>(true) : null;
            if (t == null) return;
            t.text = text;
            t.color = UiTheme.TextPrimary;
        }

        /// <summary>
        /// [관리 패널 열기] — 창 제목 → 포트 → 브라우저(다른 창을 띄우기 직전 메인 창의 최상위를 내린다), 창도 포트도 없으면 done(NotRunning). 열기를 페이지 밖의 오래 사는
        /// 오브젝트(GameManager)에서 돌린다: 누른 뒤 탭이나 설정 창을 닫아도 누른 일이 끝까지 가고 열기 표시(ControlPanelFinder.Opening)를 끝나는 길에서 놓는다(C4a 검토
        /// 후속 — 페이지 오브젝트에서 돌면 페이지가 꺼질 때 멈춰 클릭이 사라지고 표시가 7초까지 남았다). 막는 것은 열기 중일 때뿐이다(C3 검토 후속 I1 — 배경 찾기 중에도
        /// 받는다; 열기가 그 찾기를 기다린다). 시작했으면 true.
        /// </summary>
        public static bool OpenPanel(Action<PanelOpenOutcome> done)
        {
            if (ControlPanelFinder.Opening) return false;
            var host = GameManager.Instance;
            if (host == null) return false;
            host.StartCoroutine(ControlPanelFinder.Open(ExternalLinks.BeforeExternalWindow, done));
            return true;
        }
    }
}
