// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/SettingsSaveUiBaker.cs
// MainScene 설정창의 저장 방식 안내 요소를 굽는 증분 베이커(C3) — 하단 줄 상태 문구(BottomBar/SaveStatus: "저장 안 된 변경 있음"·서버 탭 잠금 이유),
// 닫기 확인 카드(SettingPanel/UnsavedCloseAlert: 로그창 삭제 확인 카드를 복제해 [계속 편집]/[버리기]/[저장하고 닫기]), 즉시 적용 카드의
// "즉시 적용" 배지(캐릭터·감정 이미지·캐릭터 사이즈·잠금·비밀번호 카드 머리). 이 요소들 말고는 건드리지 않는다. 배선은 런타임
// (GUI/SettingsUi/SettingsSaveStatusView, UiRuntimeBootstrap.Windows). 메뉴 Tools/OpenMascotAI/Bake Settings Save UI 또는
// -executeMethod OpenMascotAI.EditorTools.SettingsSaveUiBaker.Bake(저장)·Verify(저장 없이 검사). 멱등(있으면 재사용해 값만 맞춘다).
// 씬만 저장한다 — 동적 폰트 아틀라스(Assets/Fonts, git 제외 사용자 파일)를 일부러 저장하지 않으려고 AssetDatabase.SaveAssets는 부르지 않는다.
// EN: Incremental scene baker for the settings window save cues (C3): the footer status label, the close-without-saving confirm card
//     (cloned from the log window's delete card) and "Applies instantly" badges on immediate-apply cards. Wiring is runtime-only.
//     Bake saves the scene only; Verify checks without saving. Idempotent.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using OpenMascotAI.GUI.SettingsUi;
using OpenMascotAI.Layout;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>설정창 저장 안내 요소 베이크(증분·멱등) + 저장 없는 검증.</summary>
    public static class SettingsSaveUiBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        /// <summary>설정창 경로(씬 루트부터).</summary>
        public const string PanelPath = "GUI/TotalCanvas/SettingPanel";
        /// <summary>닫기 확인 카드의 복제 원본 — 로그창 삭제 확인 카드(같은 창 안 모달, 외관이 이미 스킨을 받았다).</summary>
        const string AlertSourcePath = "GUI/TotalCanvas/LogPanel/AllDeleteAlert";

        /// <summary>닫기 확인 카드 머리 문구(번역 키) — 씬은 지금 SettingsLayoutSpec.CloseCardTitle을 굽는다(캐릭터 앱 C9 — 옛 '알림'; 이 베이커는 재실행하지 않지만 대조 값을 맞춰 둔다).</summary>
        public const string AlertHead = "설정 창 닫기";
        /// <summary>닫기 확인 카드 본문(번역 키).</summary>
        public const string AlertBody = "저장하지 않고 닫을까요?\n바꾼 설정이 아직 저장되지 않았어요.";
        /// <summary>카드 버튼 라벨(번역 키).</summary>
        public const string KeepLabel = "계속 편집", DiscardLabel = "버리기", SaveLabel = "저장하고 닫기";
        /// <summary>카드 크기 — 버튼 세 개(136px)가 영어 라벨까지 들어가는 폭.</summary>
        static readonly Vector2 AlertSize = new Vector2(480f, 250f);
        const float ButtonWidth = 136f, ButtonHeight = 33f, ButtonInset = 20f;

        /// <summary>즉시 적용 배지 오브젝트 이름(카드 머리 CardHeader의 자식).</summary>
        public const string BadgeName = "ImmediateBadge";
        /// <summary>배지 문구(번역 키).</summary>
        public const string BadgeText = "즉시 적용";
        /// <summary>
        /// 배지를 다는 카드 — (ContentArea 아래 페이지, 카드 머리 원문). 확인 없이 바로 저장되고 취소로 되돌아가지 않는 카드만 단다:
        /// 캐릭터 선택·가져오기·삭제·텍스처 품질, 감정 이미지, 캐릭터 크기, 잠금(잠금·부팅 시 잠금), 비밀번호 변경.
        /// 사운드(장치는 바로 들리지만 저장은 확인 때)·3D 뷰(취소하면 되돌아간다)는 확인을 따르므로 달지 않는다.
        /// 자비스 마스터는 카드가 자비스 전체(대부분 확인 대상)라 행 아래 안내 줄("설정 저장 없이 즉시 적용됩니다")이 이미 맡는다.
        /// </summary>
        public static readonly (string Page, string Header)[] BadgeCards =
        {
            ("Menu", "캐릭터"),
            ("Menu", "감정 이미지"),
            ("Menu", "캐릭터 사이즈 설정"),
            ("Lock", "잠금"),
            ("Password", "비밀번호 변경"),
        };

        /// <summary>요소를 굽고 SelfCheck 뒤 씬을 저장한다. 원본·대상 경로가 없으면 예외.</summary>
        [MenuItem("Tools/OpenMascotAI/Bake Settings Save UI")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var panel = FindInScene(scene, PanelPath) ?? throw new Exception(PanelPath + " 없음");
            var source = FindInScene(scene, AlertSourcePath) ?? throw new Exception(AlertSourcePath + " 없음(복제 원본)");

            EnsureStatusLabel(panel);
            EnsureCloseAlert(panel, source);
            foreach (var (page, header) in BadgeCards) EnsureBadge(FindCardHeader(panel, page, header));

            SelfCheck(panel);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            Debug.Log("[SettingsSaveUiBaker] OK — 하단 상태 문구·닫기 확인 카드·즉시 적용 배지 " + BadgeCards.Length + "개");
        }

        /// <summary>검증만(씬 저장 없음).</summary>
        [MenuItem("Tools/OpenMascotAI/Verify Settings Save UI")]
        public static void Verify()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var panel = FindInScene(scene, PanelPath) ?? throw new Exception(PanelPath + " 없음");
            SelfCheck(panel);
            Debug.Log("[SettingsSaveUiBaker] VERIFY OK");
        }

        // ── 하단 상태 문구 ─────────────────────────────────────────────────────────

        /// <summary>
        /// BottomBar/SaveStatus — 취소 버튼 왼쪽 끝까지 가로로 늘린 오른쪽 정렬 한 줄(FontSmall·보조색·말줄임, 클릭 투과). 기본 꺼짐·빈 문구 —
        /// 내용과 표시는 런타임(SettingsSaveStatusView)이 정한다. 오른쪽 끝은 취소 버튼의 실제 자리에서 잰다(버튼이 옮겨지면 따라간다).
        /// </summary>
        static void EnsureStatusLabel(Transform panel)
        {
            var bottomBar = panel.Find("BottomBar") ?? throw new Exception("BottomBar 없음");
            var cancel = bottomBar.Find("Cancel") as RectTransform ?? throw new Exception("BottomBar/Cancel 없음");
            var t = bottomBar.Find(SettingsSaveStatusView.StatusName) as RectTransform;
            if (t == null)
            {
                var go = new GameObject(SettingsSaveStatusView.StatusName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                t = (RectTransform)go.transform;
                t.SetParent(bottomBar, false);
            }
            float rightInset = -cancel.anchoredPosition.x + cancel.sizeDelta.x + 12f;
            t.anchorMin = new Vector2(0f, 0f);
            t.anchorMax = new Vector2(1f, 1f);
            t.pivot = new Vector2(1f, 0.5f);
            t.offsetMin = new Vector2(16f, 0f);
            t.offsetMax = new Vector2(-rightInset, 0f);
            var tmp = t.GetComponent<TMP_Text>();
            var font = BodyFont(panel);
            tmp.font = font;
            tmp.fontSharedMaterial = font.material;
            tmp.text = "";
            tmp.fontSize = UiTheme.FontSmall;
            tmp.color = UiTheme.TextSecondary;
            tmp.alignment = TextAlignmentOptions.MidlineRight;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            t.gameObject.SetActive(false);
            MarkChanged(t);
            MarkChanged(tmp);
        }

        // ── 닫기 확인 카드 ─────────────────────────────────────────────────────────

        /// <summary>
        /// SettingPanel/UnsavedCloseAlert — 로그창 삭제 확인 카드를 씬 인스턴스째 복제(스킨 외관 공유)하고 언팩한 뒤, 문구·크기·버튼 셋을 맞춘다.
        /// 자리는 제목줄(ChromeTitleBar) 바로 앞 — 창 내용·하단 줄은 덮고 제목줄(끌기·✕)은 위에 남는다(로그창 카드와 같은 관계). 기본 꺼짐,
        /// 영속 onClick은 전부 지운다(배선은 런타임 전용).
        /// </summary>
        static void EnsureCloseAlert(Transform panel, Transform source)
        {
            var alertRoot = panel.Find(SettingsSaveStatusView.AlertName);
            if (alertRoot == null)
            {
                var go = Object.Instantiate(source.gameObject, panel);
                go.name = SettingsSaveStatusView.AlertName;
                if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
                    PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                alertRoot = go.transform;
            }
            var title = panel.Find("ChromeTitleBar") ?? throw new Exception("ChromeTitleBar 없음");
            int titleIndex = title.GetSiblingIndex();
            alertRoot.SetSiblingIndex(alertRoot.GetSiblingIndex() < titleIndex ? titleIndex - 1 : titleIndex);
            alertRoot.gameObject.SetActive(false);

            var alert = alertRoot.Find("Alert") as RectTransform ?? throw new Exception("Alert 없음");
            alert.sizeDelta = AlertSize;
            MarkChanged(alert);
            SetText(alert.Find("Head/Text (TMP)"), AlertHead);
            SetText(alert.Find("Main/Text (TMP)"), AlertBody);

            var bottom = alert.Find("Bottom") ?? throw new Exception("Alert/Bottom 없음");
            var keep = RenameButton(bottom, "cancel", SettingsSaveStatusView.KeepName);
            var save = RenameButton(bottom, "ok", SettingsSaveStatusView.SaveName);
            var discard = bottom.Find(SettingsSaveStatusView.DiscardName) as RectTransform;
            if (discard == null)
            {
                discard = (RectTransform)Object.Instantiate(save.gameObject, bottom).transform;
                discard.name = SettingsSaveStatusView.DiscardName;
            }
            PlaceButton(keep, new Vector2(0f, 0.5f), new Vector2(ButtonInset, 0f));
            PlaceButton(discard, new Vector2(0.5f, 0.5f), Vector2.zero);
            PlaceButton(save, new Vector2(1f, 0.5f), new Vector2(-ButtonInset, 0f));
            keep.SetSiblingIndex(0); discard.SetSiblingIndex(1); save.SetSiblingIndex(2);
            SetLabel(keep, KeepLabel, UiTheme.TextPrimary);
            SetLabel(discard, DiscardLabel, UiTheme.Danger);
            SetLabel(save, SaveLabel, UiTheme.TextPrimary);
            ClearPersistentCalls(alertRoot);
        }

        /// <summary>Bottom 아래 버튼을 새 이름으로 — 이미 바꿨으면 새 이름으로 찾는다(멱등).</summary>
        static RectTransform RenameButton(Transform bottom, string oldName, string newName)
        {
            var t = bottom.Find(newName) ?? bottom.Find(oldName) ?? throw new Exception("Alert/Bottom/" + oldName + " 없음");
            t.name = newName;
            return (RectTransform)t;
        }

        /// <summary>버튼 자리 — 세로 가운데, 가로는 앵커(왼쪽·가운데·오른쪽)에 맞춘 피벗과 여백.</summary>
        static void PlaceButton(RectTransform b, Vector2 anchor, Vector2 pos)
        {
            b.anchorMin = anchor;
            b.anchorMax = anchor;
            b.pivot = anchor;
            b.anchoredPosition = pos;
            b.sizeDelta = new Vector2(ButtonWidth, ButtonHeight);
            MarkChanged(b);
        }

        /// <summary>버튼 라벨(자식 TMP) 문구·색.</summary>
        static void SetLabel(Transform button, string text, Color color)
        {
            var tmp = button.GetComponentInChildren<TMP_Text>(true) ?? throw new Exception(button.name + " 라벨 TMP 없음");
            tmp.text = text;
            tmp.color = color;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            MarkChanged(tmp);
        }

        // ── 즉시 적용 배지 ─────────────────────────────────────────────────────────

        /// <summary>
        /// 카드 머리 오른쪽 끝의 "즉시 적용" 알약 — 배경(카드와 같은 둥근 스프라이트, 강조색 22%)과 강조색 글자(FontSmall). 가로 묶음 + 크기 맞춤으로
        /// 번역된 글자 길이에 따라 저절로 늘어난다. 클릭을 막지 않는다(raycastTarget 끔). 머리 글자와 같은 폰트를 쓴다.
        /// </summary>
        static void EnsureBadge(Transform header)
        {
            var headerText = header.GetComponent<TMP_Text>() ?? throw new Exception(header.name + " 머리에 TMP 없음");
            var card = header.parent;
            var cardImage = card != null ? card.GetComponent<Image>() : null;
            var badge = header.Find(BadgeName) as RectTransform;
            if (badge == null)
            {
                var go = new GameObject(BadgeName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
                    typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
                badge = (RectTransform)go.transform;
                badge.SetParent(header, false);
                var labelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                labelGo.transform.SetParent(badge, false);
            }
            badge.anchorMin = new Vector2(1f, 0.5f);
            badge.anchorMax = new Vector2(1f, 0.5f);
            badge.pivot = new Vector2(1f, 0.5f);
            badge.anchoredPosition = Vector2.zero;

            var img = badge.GetComponent<Image>();
            img.sprite = cardImage != null ? cardImage.sprite : null;
            img.type = Image.Type.Sliced;
            var tint = UiTheme.Accent;
            tint.a = 0.22f;
            img.color = tint;
            img.raycastTarget = false;

            var hlg = badge.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(8, 8, 2, 2);
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var fitter = badge.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var label = badge.Find("Label")?.GetComponent<TMP_Text>() ?? throw new Exception(BadgeName + "/Label 없음");
            label.font = headerText.font;
            label.fontSharedMaterial = headerText.fontSharedMaterial;
            label.text = BadgeText;
            label.fontSize = UiTheme.FontSmall;
            label.color = UiTheme.Accent;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;

            MarkChanged(badge);
            MarkChanged(img);
            MarkChanged(hlg);
            MarkChanged(fitter);
            MarkChanged(label);
        }

        // ── 검증 ──────────────────────────────────────────────────────────────────

        /// <summary>
        /// 구운 결과 검사 — 상태 문구(자리·글자 크기 토큰·클릭 투과·기본 꺼짐), 닫기 확인 카드(자리·기본 꺼짐·문구·버튼 셋과 라벨·영속 호출 없음·
        /// 버튼 셋이 카드 폭 안에서 겹치지 않음·글자 크기 토큰), 배지(대상 카드마다 하나·문구·글자 크기·클릭 투과). 어긋나면 예외.
        /// </summary>
        static void SelfCheck(Transform panel)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            var allowed = new HashSet<float> { UiTheme.FontHeading, UiTheme.FontDialog, UiTheme.FontBody, UiTheme.FontTitle, UiTheme.FontMedium, UiTheme.FontSmall };

            var bottomBar = panel.Find("BottomBar");
            var status = bottomBar != null ? bottomBar.Find(SettingsSaveStatusView.StatusName) as RectTransform : null;
            Must(status != null, "BottomBar/" + SettingsSaveStatusView.StatusName + " 없음");
            var stmp = status.GetComponent<TMP_Text>();
            Must(stmp != null && Mathf.Approximately(stmp.fontSize, UiTheme.FontSmall), "상태 문구 글자 크기가 FontSmall이 아님");
            Must(!stmp.raycastTarget, "상태 문구가 클릭을 받는다 — 투명 창 클릭 통과가 깨진다");
            Must(stmp.textWrappingMode == TextWrappingModes.NoWrap, "상태 문구는 한 줄이어야 한다");
            Must(!status.gameObject.activeSelf, "상태 문구는 기본 꺼짐(런타임이 켠다)");
            var cancel = bottomBar.Find("Cancel") as RectTransform;
            Must(cancel != null && Mathf.Approximately(-status.offsetMax.x, -cancel.anchoredPosition.x + cancel.sizeDelta.x + 12f),
                "상태 문구 오른쪽 끝이 취소 버튼 왼쪽 12px가 아님");

            var alertRoot = panel.Find(SettingsSaveStatusView.AlertName);
            Must(alertRoot != null, SettingsSaveStatusView.AlertName + " 없음");
            Must(!alertRoot.gameObject.activeSelf, "닫기 확인 카드는 기본 꺼짐");
            var title = panel.Find("ChromeTitleBar");
            Must(title != null && alertRoot.GetSiblingIndex() == title.GetSiblingIndex() - 1, "닫기 확인 카드가 제목줄 바로 앞이 아님");
            var rootRt = (RectTransform)alertRoot;
            Must(rootRt.anchorMin == Vector2.zero && rootRt.anchorMax == Vector2.one, "닫기 확인 카드의 딤이 창 전체를 덮지 않는다");
            Must(alertRoot.GetComponent<Image>() != null && alertRoot.GetComponent<Image>().raycastTarget, "딤이 클릭을 막지 않는다(뒤 창 조작이 새어 나간다)");
            var alert = alertRoot.Find("Alert") as RectTransform;
            Must(alert != null && alert.sizeDelta == AlertSize, "카드 크기가 다르다");
            Must(TextOf(alert.Find("Head/Text (TMP)")) == AlertHead, "카드 머리 문구가 다르다");
            Must(TextOf(alert.Find("Main/Text (TMP)")) == AlertBody, "카드 본문 문구가 다르다");
            var bottom = alert.Find("Bottom");
            Must(bottom != null && bottom.childCount == 3, "카드 버튼이 셋이 아니다");
            Must(LabelOf(bottom, SettingsSaveStatusView.KeepName) == KeepLabel, "계속 편집 라벨");
            Must(LabelOf(bottom, SettingsSaveStatusView.DiscardName) == DiscardLabel, "버리기 라벨");
            Must(LabelOf(bottom, SettingsSaveStatusView.SaveName) == SaveLabel, "저장하고 닫기 라벨");
            Must(ButtonInset * 2f + ButtonWidth * 3f + 2f * 8f <= AlertSize.x, "버튼 셋이 카드 폭에 들어가지 않는다");
            Must(alert.Find("DialogClose")?.GetComponent<Button>() != null, "카드 ✕(DialogClose) 없음");
            foreach (var b in alertRoot.GetComponentsInChildren<Button>(true))
                Must(new SerializedObject(b).FindProperty("m_OnClick.m_PersistentCalls.m_Calls").arraySize == 0,
                    "카드에 영속 onClick 잔존: " + b.name + " (배선은 런타임 전용)");
            foreach (var t in alertRoot.GetComponentsInChildren<TMP_Text>(true))
                Must(allowed.Contains(t.fontSize), $"카드 글자 크기 {t.fontSize}가 UiTheme 토큰이 아님: {t.name}");

            foreach (var (page, header) in BadgeCards)
            {
                var h = FindCardHeader(panel, page, header);
                var badge = h.Find(BadgeName);
                Must(badge != null, $"{page}/'{header}' 카드에 배지 없음");
                int count = 0;
                foreach (Transform c in h) if (c.name == BadgeName) count++;
                Must(count == 1, $"{page}/'{header}' 카드 배지가 {count}개");
                var label = badge.Find("Label")?.GetComponent<TMP_Text>();
                Must(label != null && label.text == BadgeText, "배지 문구가 다르다");
                Must(Mathf.Approximately(label.fontSize, UiTheme.FontSmall), "배지 글자 크기가 FontSmall이 아님");
                Must(!label.raycastTarget && !badge.GetComponent<Image>().raycastTarget, "배지가 클릭을 받는다");
                Must(badge.GetComponent<ContentSizeFitter>() != null, "배지가 글자 길이를 따라 늘지 않는다");
            }
        }

        // ── 유틸 ──────────────────────────────────────────────────────────────────

        /// <summary>페이지(ContentArea/{page}/Viewport/Content) 안에서 머리 원문이 header인 카드의 CardHeader. 없거나 둘 이상이면 예외.</summary>
        static Transform FindCardHeader(Transform panel, string page, string header)
        {
            var content = panel.Find("ContentArea/" + page + "/Viewport/Content") ?? throw new Exception(page + " 페이지 Content 없음");
            Transform found = null;
            foreach (Transform card in content)
            {
                var h = card.Find("CardHeader");
                if (h == null || TextOf(h) != header) continue;
                if (found != null) throw new Exception($"{page}에 머리 '{header}' 카드가 둘 이상");
                found = h;
            }
            return found ?? throw new Exception($"{page}에 머리 '{header}' 카드 없음");
        }

        /// <summary>본문용 폰트(Galmuri11-Bold) — 설정창 행 라벨에서 빌린다. 없으면 예외.</summary>
        static TMP_FontAsset BodyFont(Transform panel)
        {
            foreach (var t in panel.GetComponentsInChildren<TMP_Text>(true))
                if (t.font != null && t.font.name.StartsWith("Galmuri11-Bold", StringComparison.Ordinal)) return t.font;
            throw new Exception("설정창에서 Galmuri11-Bold 폰트를 쓰는 TMP를 못 찾음");
        }

        /// <summary>t의 TMP 문구를 바꾸고 기록한다(TMP 없으면 예외).</summary>
        static void SetText(Transform t, string text)
        {
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            if (tmp == null) throw new Exception("TMP 없음: " + (t != null ? t.name : "(null)"));
            if (tmp.text == text) return;
            tmp.text = text;
            MarkChanged(tmp);
        }

        /// <summary>t의 TMP 문구(없으면 null).</summary>
        static string TextOf(Transform t)
        {
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            return tmp != null ? tmp.text : null;
        }

        /// <summary>Bottom 아래 버튼 라벨 문구.</summary>
        static string LabelOf(Transform bottom, string button)
        {
            var b = bottom.Find(button);
            var tmp = b != null ? b.GetComponentInChildren<TMP_Text>(true) : null;
            return tmp != null ? tmp.text : null;
        }

        /// <summary>서브트리 Button.onClick 영속 호출 제거 — 배선은 런타임 전용(복제 원본의 DeleteAllLogs가 딸려 오면 엉뚱한 동작을 한다).</summary>
        static void ClearPersistentCalls(Transform root)
        {
            foreach (var b in root.GetComponentsInChildren<Button>(true))
            {
                var so = new SerializedObject(b);
                var calls = so.FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
                if (calls != null && calls.arraySize > 0) { calls.arraySize = 0; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
        }

        /// <summary>"루트이름/자식/경로" 형식의 경로를 씬 루트부터 따라가 찾는다. 없으면 null.</summary>
        static Transform FindInScene(Scene scene, string path)
        {
            int slash = path.IndexOf('/');
            string rootName = slash < 0 ? path : path.Substring(0, slash);
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != rootName) continue;
                return slash < 0 ? root.transform : root.transform.Find(path.Substring(slash + 1));
            }
            return null;
        }

        /// <summary>변경을 dirty로 표시하고, 프리팹 인스턴스 안이면 오버라이드로 기록한다(안 하면 씬 저장에서 사라진다).</summary>
        static void MarkChanged(Object c)
        {
            EditorUtility.SetDirty(c);
            if (PrefabUtility.IsPartOfPrefabInstance(c))
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }
    }
}
