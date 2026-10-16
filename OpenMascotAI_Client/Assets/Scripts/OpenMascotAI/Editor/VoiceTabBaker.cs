// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/VoiceTabBaker.cs
// MainScene 설정창 음성 탭에 "내 목소리만 듣기" 카드(SpeakerCard: 자비스 카드 복제 + 슬라이더 템플릿)를 굽는 베이커.
// 메뉴 Tools/OpenMascotAI/Bake Voice Speaker Card 또는 -executeMethod ...VoiceTabBaker.Bake. 멱등(기존 카드 삭제 후 재생성).
// 선행 = JarvisTabBaker(RowTemplate·ToggleTemplate 원본). 행 조립·배선은 런타임 VoiceTabController; SoundTabBaker가 이 카드의 템플릿을 다시 복제한다.
// EN: Scene baker for the Voice tab's speaker-verification card. Clones the Jarvis card (keeping only the
//     inactive row/toggle templates) and derives a SliderTemplate from the Etc tab's min-send-interval
//     scrollbar row with standardized child names. Idempotent; rows are assembled at runtime.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.GUI;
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
    /// <summary>
    /// 설정창 '음성' 탭에 "내 목소리만 듣기" 카드를 베이크(1회, 멱등).
    ///  - ContentArea/Voice/Viewport/Content/SpeakerCard — 자비스 탭 Card 복제(RowTemplate·ToggleTemplate 동봉)
    ///  - SpeakerCard/SliderTemplate — 기타 탭 최소 전송 간격 스크롤바 행 복제(라벨 "Text (TMP)"·"Scrollbar"·"Value")
    /// 행 조립·배선은 런타임(VoiceTabController)이 한다 — 자비스 탭과 같은 원칙.
    /// 선행: JarvisTabBaker(템플릿 원본). 실행: Tools/OpenMascotAI/Bake Voice Speaker Card
    ///
    /// 배치는 손으로 하지 않는다 — Voice/Jarvis 양쪽 Viewport/Content가 같은 VerticalLayoutGroup
    /// (childControlWidth·Height=true, spacing 8) + ContentSizeFitter라서, 마지막 형제로 넣기만 하면
    /// 카드가 맨 아래에 놓이고 콘텐츠 높이도 따라 늘어난다.
    /// </summary>
    public static class VoiceTabBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        /// <summary>카드 오브젝트 이름 — VoiceTabController·SoundTabBaker가 이 이름으로 찾는다.</summary>
        public const string CardName = "SpeakerCard";
        /// <summary>카드 안 슬라이더(스크롤바) 행 템플릿 이름(비활성).</summary>
        public const string SliderTemplateName = "SliderTemplate";
        /// <summary>슬라이더 행의 값 표시 TMP 이름(런타임 경로 계약).</summary>
        public const string ValueName = "Value";
        const string LabelName = "Text (TMP)";       // 스크롤바 행 라벨의 표준 이름(SettingRowLayoutBaker 계약)
        const string ScrollbarName = "Scrollbar";
        const float RowHeight = 50f;
        /// <summary>값 표시("0.55 · 보통")가 들어갈 오른쪽 열 폭(px). 원본(최소 전송 간격 "1초")은 43px라 좁다.</summary>
        const float ValueWidth = 120f;

        /// <summary>
        /// MainScene을 열어 SpeakerCard를 (재)생성하고 슬라이더 템플릿을 만든 뒤 SelfCheck를 거쳐 저장한다.
        /// 자비스 탭 Card나 MinSendInterval 스크롤바가 없으면 예외로 중단.
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Voice Speaker Card")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var settingPanel = FindInScene(scene, "GUI/TotalCanvas/SettingPanel") ?? throw new Exception("GUI/TotalCanvas/SettingPanel 없음");
            var contentArea = settingPanel.Find("ContentArea") ?? throw new Exception("ContentArea 없음");
            var voiceContent = contentArea.Find("Voice/Viewport/Content") ?? throw new Exception("ContentArea/Voice/Viewport/Content 없음");
            var jarvisCard = contentArea.Find("Jarvis/Viewport/Content/Card") ?? throw new Exception("Jarvis/Viewport/Content/Card 없음 — JarvisTabBaker 먼저 실행");

            DestroyIfExists(voiceContent, CardName);

            // 1) 카드 — 자비스 카드 복제(헤더 + 비활성 템플릿 2종만 들어 있다)
            var card = Object.Instantiate(jarvisCard.gameObject, voiceContent);
            card.name = CardName;
            card.transform.SetAsLastSibling();
            UnpackIfInstance(card);
            SetText(card.transform.Find("CardHeader"), "내 목소리만 듣기");
            foreach (Transform child in card.transform.Cast<Transform>().ToArray())
                if (child.name != "CardHeader" && child.name != JarvisTabBaker.RowTemplateName && child.name != JarvisTabBaker.ToggleTemplateName)
                    Object.DestroyImmediate(child.gameObject);   // 자비스 런타임 행이 씬에 남아 있었다면 제거
            ClearPersistentCallsInTree(card.transform);

            // 2) 슬라이더 템플릿 — SideBarManager.Scrollbars[MinSendIntervalScrollbar]의 행을 복제
            var sbm = Object.FindFirstObjectByType<SideBarManager>(FindObjectsInactive.Include) ?? throw new Exception("SideBarManager 없음");
            var srcBar = sbm.Scrollbars[(int)UISettingEnums.ScrollbarEnum.MinSendIntervalScrollbar] ?? throw new Exception("MinSendInterval 스크롤바 없음");
            var srcRow = srcBar.transform.parent ?? throw new Exception("스크롤바 행 없음");
            var slider = Object.Instantiate(srcRow.gameObject, card.transform);
            slider.name = SliderTemplateName;
            UnpackIfInstance(slider);
            var rt = (RectTransform)slider.transform;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, RowHeight);

            var bar = slider.GetComponentInChildren<Scrollbar>(true) ?? throw new Exception("복제 행에 Scrollbar 없음");
            bar.gameObject.name = ScrollbarName;

            // 원본 행의 자식 이름은 기능별 이름(minSendIntervalText/minSendIntervalStatusText)이라 그대로 못 쓴다.
            // 라벨 = 왼쪽 앵커, 값 = 그 나머지. 표준 이름으로 개명해 런타임 경로 계약(Text (TMP)/Value)을 만든다.
            var texts = slider.GetComponentsInChildren<TMP_Text>(true)
                .Where(t => !t.transform.IsChildOf(bar.transform) && t.transform.parent == rt)
                .ToList();
            var label = rt.Find(LabelName)?.GetComponent<TMP_Text>()
                        ?? texts.FirstOrDefault(t => ((RectTransform)t.transform).anchorMin.x < 0.5f)
                        ?? texts.FirstOrDefault()
                        ?? throw new Exception("복제 행에 라벨 TMP 없음 — 행 자식: " + string.Join(", ", ChildNames(rt)));
            label.gameObject.name = LabelName;
            label.text = "엄격도";

            // 값 표시: 라벨·스크롤바 밖의 TMP를 "Value"로. 없으면 라벨을 복제해 오른쪽 끝에 놓는다.
            var value = texts.FirstOrDefault(t => t != label);
            if (value == null)
            {
                value = Object.Instantiate(label.gameObject, rt).GetComponent<TMP_Text>();
                var vrt = (RectTransform)value.transform;
                vrt.anchorMin = new Vector2(1f, 0.5f); vrt.anchorMax = new Vector2(1f, 0.5f); vrt.pivot = new Vector2(1f, 0.5f);
                vrt.sizeDelta = new Vector2(ValueWidth, 34f); vrt.anchoredPosition = new Vector2(-16f, 0f);
            }
            value.gameObject.name = ValueName;
            value.text = "0.45 · 보통";
            value.alignment = TextAlignmentOptions.MidlineRight;
            value.fontSize = UiTheme.FontBody;
            value.textWrappingMode = TextWrappingModes.NoWrap;
            value.overflowMode = TextOverflowModes.Overflow;

            SettingRowLayoutBaker.WidenScrollbarLabel(bar);   // 라벨 열 216px + 스크롤바 왼쪽 끝 밀기
            WidenValueSlot(bar, (RectTransform)value.transform);
            ClearPersistentCallsInTree(rt);
            slider.SetActive(false);

            // 3) 검증 → 저장
            SelfCheck(card.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[VoiceTabBaker] OK — " + PathOf(card.transform) + "\n[VoiceTabBaker] 계층 " + Describe(card.transform));
        }

        /// <summary>
        /// 값 열을 ValueWidth로 넓히고 그만큼 스크롤바 오른쪽 끝을 물린다 — 원본 값 열(43px, "1초")은
        /// "0.55 · 보통"을 담기엔 좁다. 값은 오른쪽 앵커·pivot 1이라 왼쪽으로만 자란다.
        /// </summary>
        static void WidenValueSlot(Scrollbar bar, RectTransform value)
        {
            float delta = ValueWidth - value.sizeDelta.x;
            if (delta <= 0.5f) return;
            value.sizeDelta = new Vector2(ValueWidth, value.sizeDelta.y);
            value.anchoredPosition = new Vector2(value.anchoredPosition.x - delta * (1f - value.pivot.x), value.anchoredPosition.y);
            var srt = (RectTransform)bar.transform;
            if (Mathf.Approximately(srt.anchorMin.x, srt.anchorMax.x))
                srt.anchoredPosition = new Vector2(srt.anchoredPosition.x - delta, srt.anchoredPosition.y);
            else
                srt.offsetMax = new Vector2(srt.offsetMax.x - delta, srt.offsetMax.y);
        }

        /// <summary>
        /// 저장 전 자가 검증 — 템플릿 3종 존재·비활성, SliderTemplate의 Scrollbar/Value/Text (TMP), RowTemplate의 Label/버튼,
        /// 카드 헤더 문구, 영속 onClick/onValueChanged 부재. 어긋나면 예외.
        /// </summary>
        static void SelfCheck(Transform card)
        {
            foreach (var n in new[] { JarvisTabBaker.RowTemplateName, JarvisTabBaker.ToggleTemplateName, SliderTemplateName })
            {
                var t = card.Find(n) ?? throw new Exception("SelfCheck: 템플릿 없음 " + n);
                if (t.gameObject.activeSelf) throw new Exception("SelfCheck: 템플릿은 비활성이어야 한다 " + n);
            }
            var s = card.Find(SliderTemplateName);
            if (s.GetComponentInChildren<Scrollbar>(true) == null) throw new Exception("SelfCheck: SliderTemplate에 Scrollbar 없음");
            if (s.Find(ValueName)?.GetComponent<TMP_Text>() == null) throw new Exception("SelfCheck: SliderTemplate/Value 없음");
            if (s.Find(LabelName)?.GetComponent<TMP_Text>() == null) throw new Exception("SelfCheck: SliderTemplate/Text (TMP) 없음");
            if (card.Find(JarvisTabBaker.RowTemplateName)?.Find(JarvisTabBaker.LabelName)?.GetComponent<TMP_Text>() == null)
                throw new Exception("SelfCheck: RowTemplate/Label 없음");
            if (card.Find(JarvisTabBaker.RowTemplateName)?.Find(JarvisTabBaker.ButtonName)?.GetComponent<Button>() == null)
                throw new Exception("SelfCheck: RowTemplate/ResetButton 없음");
            if (card.Find("CardHeader")?.GetComponent<TMP_Text>()?.text != "내 목소리만 듣기") throw new Exception("SelfCheck: 카드 헤더");
            foreach (var b in card.GetComponentsInChildren<Button>(true))
                if (new SerializedObject(b).FindProperty("m_OnClick.m_PersistentCalls.m_Calls").arraySize != 0)
                    throw new Exception("SelfCheck: 영속 onClick 잔존 " + b.name);
            foreach (var sc in card.GetComponentsInChildren<Scrollbar>(true))
                if (new SerializedObject(sc).FindProperty("m_OnValueChanged.m_PersistentCalls.m_Calls").arraySize != 0)
                    throw new Exception("SelfCheck: 영속 onValueChanged 잔존 " + sc.name);
        }

        /// <summary>베이크 로그용 한 줄 계층 — 재베이크 뒤 구조가 계약대로인지 로그만 보고 확인한다.</summary>
        static string Describe(Transform card)
        {
            var parts = new List<string>();
            foreach (Transform c in card)
                parts.Add(c.name == SliderTemplateName ? c.name + "/{" + string.Join(", ", ChildNames(c)) + "}" : c.name);
            return card.name + "/{" + string.Join(", ", parts) + "}";
        }

        /// <summary>직속 자식 이름 나열(로그·예외 메시지용).</summary>
        static IEnumerable<string> ChildNames(Transform t) => t.Cast<Transform>().Select(c => c.name);

        // ── 유틸 (JarvisTabBaker와 동일 — private static이라 참조할 수 없어 복사) ────────
        /// <summary>"루트이름/자식/경로"를 씬 루트부터 따라가 찾는다. 없으면 null.</summary>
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
        /// <summary>parent 직속 자식 name이 있으면 즉시 파괴한다(멱등 재실행용).</summary>
        static void DestroyIfExists(Transform parent, string name)
        {
            var t = parent.Find(name); if (t != null) Object.DestroyImmediate(t.gameObject);
        }
        /// <summary>복제본이 프리팹 인스턴스 루트면 완전히 언팩한다.</summary>
        static void UnpackIfInstance(GameObject go)
        {
            if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }
        /// <summary>t의 TMP 텍스트를 text로 바꾼다. TMP가 없으면 예외.</summary>
        static void SetText(Transform t, string text)
        {
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            if (tmp == null) throw new Exception("TMP 없음: " + (t != null ? PathOf(t) : "(null)"));
            tmp.text = text;
        }
        /// <summary>서브트리의 Button/Toggle/Scrollbar 영속 콜 제거 — 배선은 런타임 전용.</summary>
        static void ClearPersistentCallsInTree(Transform root)
        {
            foreach (var b in root.GetComponentsInChildren<Button>(true)) ClearCalls(b, "m_OnClick");
            foreach (var t in root.GetComponentsInChildren<Toggle>(true)) ClearCalls(t, "onValueChanged");
            foreach (var s in root.GetComponentsInChildren<Scrollbar>(true)) ClearCalls(s, "m_OnValueChanged");
        }
        /// <summary>컴포넌트 c의 UnityEvent 필드(eventField)에 직렬화된 영속 콜 목록을 비운다.</summary>
        static void ClearCalls(Component c, string eventField)
        {
            var so = new SerializedObject(c);
            var calls = so.FindProperty(eventField + ".m_PersistentCalls.m_Calls");
            if (calls != null && calls.arraySize > 0) { calls.arraySize = 0; so.ApplyModifiedPropertiesWithoutUndo(); }
        }
        /// <summary>로그·예외 메시지용 계층 경로("루트/자식/…").</summary>
        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
    }
}
