using System;
using System.Linq;
using OpenMascotAI.AudioBridge;
using OpenMascotAI.GUI;
using OpenMascotAI.Layout;
using OpenMascotAI.Server;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using OpenMascotAI.GUI.SettingsUi;

using OpenMascotAI.GUI.Widgets;
namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 설정창 '사운드' 탭 베이크(1회, 멱등) — 스펙 2026-09-14 sound-settings §4-5.
    ///  - NavRail/NavButtons/Nav_사운드 (Nav_초기화 복제)
    ///  - ContentArea/Sound (Reset 페이지 복제) → Viewport/Content = [OutputCard, MicCard]
    ///    · OutputCard: 헤더 "스피커" + 비활성 템플릿 3종(RowTemplate·SliderTemplate은 음성 SpeakerCard에서, DropdownTemplate은 마이크 행 복제)
    ///    · MicCard: 음성 탭의 "마이크 설정" 카드를 **이동**(복제 아님 — DropdownManager.dropdowns[9]·MicrophoneRecord.microphoneDropdown 참조 보존), 헤더 "마이크"
    ///  - PanelManager.tabs · SettingController.tabButtons · NavRailSelection.Markers 등록 → SettingTabOrderBaker.Apply
    /// 행 조립·배선은 런타임(SoundTabController). 선행: JarvisTabBaker·VoiceTabBaker.
    ///
    /// 템플릿은 Jarvis Card → Voice SpeakerCard → Sound OutputCard 순으로 복제된 사본이라,
    /// JarvisTabBaker·VoiceTabBaker로 행 템플릿 모양을 바꾸면 그 순서대로 재베이크한 뒤
    /// SoundTabBaker도 다시 실행해야 한다.
    /// </summary>
    public static class SoundTabBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        public const string NavName = "Nav_사운드";
        public const string PageName = "Sound";
        public const string OutputCardName = "OutputCard";
        public const string MicCardName = "MicCard";
        public const string DropdownTemplateName = "DropdownTemplate";
        const string OutputHeader = "스피커", MicHeader = "마이크", NavLabel = "사운드";
        const int TabIndex = 4;          // UISettingEnums.TabsEnum.Sound
        const int MicDropdownIndex = 9;  // UISettingEnums.DropDownEnum.MicDevice
        const float RowHeight = 50f;     // JarvisTabBaker.RowTemplate·VoiceTabBaker.SliderTemplate과 동일

        [MenuItem("Tools/OpenMascotAI/Bake Sound Tab")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var settingPanel = FindInScene(scene, "GUI/TotalCanvas/SettingPanel") ?? throw new Exception("GUI/TotalCanvas/SettingPanel 없음");
            var navRail = settingPanel.Find("NavRail") ?? throw new Exception("NavRail 없음");
            var navButtons = navRail.Find("NavButtons") ?? throw new Exception("NavButtons 없음");
            var contentArea = settingPanel.Find("ContentArea") ?? throw new Exception("ContentArea 없음");
            var voicePage = contentArea.Find("Voice") ?? throw new Exception("ContentArea/Voice 없음");
            var voiceContent = voicePage.Find("Viewport/Content") ?? throw new Exception("ContentArea/Voice/Viewport/Content 없음");
            var speakerCard = voiceContent.Find(VoiceTabBaker.CardName) ?? throw new Exception("음성 탭 SpeakerCard 없음 — VoiceTabBaker 먼저 실행");

            var dm = Object.FindFirstObjectByType<DropdownManager>(FindObjectsInactive.Include) ?? throw new Exception("DropdownManager 없음");
            var micDd = dm.Dropdowns.Count > MicDropdownIndex ? dm.Dropdowns[MicDropdownIndex] : null;
            if (micDd == null) throw new Exception($"dropdowns[{MicDropdownIndex}](MicDevice) 없음");
            var micRow = micDd.transform.parent ?? throw new Exception("마이크 드롭다운 행 없음");
            var micCard = micRow.parent ?? throw new Exception("마이크 카드 없음");
            if (micCard.Find("CardHeader") == null)
                throw new Exception("마이크 행의 부모가 카드 구조가 아님: " + TargetMonitorRowBaker.PathOf(micCard));

            // 멱등 — 이전 베이크의 페이지를 지우기 전에 마이크 카드를 음성 페이지로 대피시킨다(페이지와 함께 파괴되면 씬 참조가 끊긴다).
            var oldPage = contentArea.Find(PageName);
            if (oldPage != null && micCard.IsChildOf(oldPage)) micCard.SetParent(voiceContent, false);
            DestroyIfExists(navButtons, NavName);
            DestroyIfExists(contentArea, PageName);

            // 1) Nav — Nav_초기화 복제
            var navSrc = navButtons.Find("Nav_초기화") ?? throw new Exception("Nav_초기화 없음(복제 원본)");
            var nav = Object.Instantiate(navSrc.gameObject, navButtons);
            nav.name = NavName;
            TargetMonitorRowBaker.UnpackIfInstance(nav);
            TargetMonitorRowBaker.SetText(nav.transform.Find("Label"), NavLabel);
            var selected = nav.transform.Find("Selected")?.gameObject ?? throw new Exception("Nav 마커(Selected) 없음");
            selected.SetActive(false);
            TargetMonitorRowBaker.ClearPersistentCalls(nav.transform);

            // 2) 페이지 — Reset 복제, Content에는 Card 하나만 남긴다
            var pageSrc = contentArea.Find("Reset") ?? throw new Exception("ContentArea/Reset 없음(복제 원본)");
            var page = Object.Instantiate(pageSrc.gameObject, contentArea);
            page.name = PageName;
            page.SetActive(false);
            TargetMonitorRowBaker.UnpackIfInstance(page);
            var pageContent = page.transform.Find("Viewport/Content") ?? throw new Exception("Sound/Viewport/Content 없음");
            for (int i = pageContent.childCount - 1; i >= 0; i--)
                if (pageContent.GetChild(i).name != "Card") Object.DestroyImmediate(pageContent.GetChild(i).gameObject);
            var card = pageContent.Find("Card") ?? throw new Exception("Sound/Viewport/Content/Card 없음");
            card.name = OutputCardName;
            TargetMonitorRowBaker.SetText(card.Find("CardHeader"), OutputHeader);
            foreach (Transform child in card.Cast<Transform>().ToArray())
                if (child.name != "CardHeader") Object.DestroyImmediate(child.gameObject);

            // 2-1) 템플릿
            CopyTemplate(speakerCard, card, JarvisTabBaker.RowTemplateName);
            CopyTemplate(speakerCard, card, VoiceTabBaker.SliderTemplateName);
            var ddTemplate = Object.Instantiate(micRow.gameObject, card).transform;
            ddTemplate.name = DropdownTemplateName;
            TargetMonitorRowBaker.UnpackIfInstance(ddTemplate.gameObject);
            var ddRt = (RectTransform)ddTemplate;
            Debug.Log("[SoundTabBaker] 마이크 행 원본 높이(sizeDelta.y) = " + ddRt.sizeDelta.y);
            ddRt.sizeDelta = new Vector2(ddRt.sizeDelta.x, RowHeight);
            var tdd = ddTemplate.GetComponentInChildren<TMP_Dropdown>(true) ?? throw new Exception("DropdownTemplate에 드롭다운 없음");
            var label = TargetMonitorRowBaker.RowLabelOf(ddTemplate, tdd);
            label.name = JarvisTabBaker.LabelName;   // TemplateRowFactory.LabelOf 경로 계약
            TargetMonitorRowBaker.SetText(label, "출력 장치");
            TargetMonitorRowBaker.ClearPersistentCalls(ddTemplate);
            tdd.ClearOptions();
            tdd.options.Add(new TMP_Dropdown.OptionData(OutputDeviceModel.DefaultLabel));
            tdd.value = 0;
            tdd.RefreshShownValue();
            SettingRowLayoutBaker.Normalize(tdd);
            ddTemplate.gameObject.SetActive(false);

            // 3) 마이크 카드 이동
            micCard.SetParent(pageContent, false);
            micCard.SetAsLastSibling();
            micCard.name = MicCardName;
            TargetMonitorRowBaker.SetText(micCard.Find("CardHeader"), MicHeader);
            TargetMonitorRowBaker.MarkChanged(micCard);

            // 4) 직렬화 목록 — 자리만 확보, 최종 배열은 SettingTabOrderBaker.Apply가 순서대로 다시 쓴다
            var selection = navRail.GetComponent<NavRailSelection>() ?? throw new Exception("NavRailSelection 없음");
            var markers = selection.Markers.ToList();
            while (markers.Count < SettingTabOrderBaker.TabCount) markers.Add(null);
            markers[TabIndex] = selected;
            selection.Markers = markers.ToArray();
            EditorUtility.SetDirty(selection);
            var pm = Object.FindFirstObjectByType<PanelManager>(FindObjectsInactive.Include) ?? throw new Exception("PanelManager 없음");
            TargetMonitorRowBaker.SetListElement(pm, "tabs", TabIndex, page);
            var sc = Object.FindFirstObjectByType<SettingController>(FindObjectsInactive.Include) ?? throw new Exception("SettingController 없음");
            TargetMonitorRowBaker.SetListElement(sc, "tabButtons", TabIndex, nav.GetComponent<Button>());

            SettingTabOrderBaker.Apply(settingPanel);

            // 5) 검증 → 저장
            SelfCheck(navButtons, contentArea, nav, page, voicePage, dm, micDd);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[SoundTabBaker] OK — " + TargetMonitorRowBaker.PathOf(page.transform)
                      + " {" + string.Join(", ", pageContent.Cast<Transform>().Select(c => c.name + "/[" + string.Join(", ", c.Cast<Transform>().Select(g => g.name)) + "]")) + "}");
        }

        static void CopyTemplate(Transform fromCard, Transform toCard, string name)
        {
            var src = fromCard.Find(name) ?? throw new Exception($"{fromCard.name}/{name} 없음");
            var go = Object.Instantiate(src.gameObject, toCard);
            go.name = name;
            go.SetActive(false);
        }

        static void SelfCheck(Transform navButtons, Transform contentArea, GameObject nav, GameObject page,
            Transform voicePage, DropdownManager dm, TMP_Dropdown micDd)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            Must(SettingTabOrderBaker.TabIndexOfNav(NavName) == TabIndex, "TabIndex가 순서 정본과 다르다");
            Must(SettingTabOrderBaker.TabPositionOfNav(navButtons, NavName) == TabIndex, $"Nav_사운드가 {TabIndex}번째 탭이 아님");
            Must(nav.transform.Find("Label").GetComponent<TMP_Text>().text == NavLabel, "Nav 라벨");
            Must(nav.GetComponent<Button>().colors.normalColor.a < 0.01f, "Nav 버튼 normal 알파가 0이 아님(고스트 스킨 손실)");
            Must(contentArea.GetChild(TabIndex).name == PageName, $"Sound 페이지가 {TabIndex}번째가 아님");
            Must(!page.activeSelf, "페이지는 기본 비활성");
            var sr = page.GetComponent<ScrollRect>();
            Must(sr != null && sr.content != null && sr.viewport != null && sr.content.IsChildOf(page.transform) && sr.viewport.IsChildOf(page.transform),
                "ScrollRect 참조가 복제 페이지 밖");

            var content = page.transform.Find("Viewport/Content");
            Must(content.childCount == 2 && content.GetChild(0).name == OutputCardName && content.GetChild(1).name == MicCardName,
                "페이지 카드 구성은 [OutputCard, MicCard]");
            var card = content.GetChild(0);
            foreach (var n in new[] { JarvisTabBaker.RowTemplateName, VoiceTabBaker.SliderTemplateName, DropdownTemplateName })
            {
                var t = card.Find(n);
                Must(t != null && !t.gameObject.activeSelf, n + " 템플릿 없음 또는 활성");
                var rt = (RectTransform)t;
                Must(Mathf.Approximately(rt.sizeDelta.y, RowHeight), n + " 행 높이가 " + RowHeight + "px가 아님(" + rt.sizeDelta.y + ")");
            }
            var template = card.Find(DropdownTemplateName);
            var tdd = template.GetComponentInChildren<TMP_Dropdown>(true);
            Must(tdd != null && tdd != micDd, "DropdownTemplate 드롭다운");
            Must(template.Find(JarvisTabBaker.LabelName)?.GetComponent<TMP_Text>() != null, "DropdownTemplate/Label");

            // OutputCard(복제 템플릿) 밑에는 영속 이벤트가 전혀 없어야 한다 — 배선은 전부 런타임(SoundTabController).
            // MicCard는 대상에서 제외한다 — 이동해 온 마이크 드롭다운이 씬 영속 콜(DropdownManager.SetMicDevice)을
            // 정당하게 유지할 수 있다.
            foreach (var b in card.GetComponentsInChildren<Button>(true))
                Must(new SerializedObject(b).FindProperty("m_OnClick.m_PersistentCalls.m_Calls").arraySize == 0, "OutputCard 영속 onClick 잔존: " + b.name);
            foreach (var tg in card.GetComponentsInChildren<Toggle>(true))
                Must(new SerializedObject(tg).FindProperty("onValueChanged.m_PersistentCalls.m_Calls").arraySize == 0, "OutputCard 영속 onValueChanged 잔존: " + tg.name);
            foreach (var scb in card.GetComponentsInChildren<Scrollbar>(true))
                Must(new SerializedObject(scb).FindProperty("m_OnValueChanged.m_PersistentCalls.m_Calls").arraySize == 0, "OutputCard 영속 onValueChanged 잔존: " + scb.name);
            foreach (var d in card.GetComponentsInChildren<TMP_Dropdown>(true))
                Must(new SerializedObject(d).FindProperty("m_OnValueChanged.m_PersistentCalls.m_Calls").arraySize == 0, "OutputCard 영속 onValueChanged 잔존: " + d.name);

            Must(dm.Dropdowns[MicDropdownIndex] == micDd && micDd.transform.IsChildOf(page.transform), "마이크 드롭다운이 사운드 탭에 없음");
            Must(!micDd.transform.IsChildOf(voicePage), "음성 탭에 마이크 드롭다운 잔존");
            var mic = Object.FindFirstObjectByType<MicrophoneRecord>(FindObjectsInactive.Include);
            Must(mic != null && mic.microphoneDropdown == micDd, "MicrophoneRecord.microphoneDropdown 참조 끊김");
            Must(voicePage.Find("Viewport/Content/" + VoiceTabBaker.CardName) != null, "음성 탭 SpeakerCard 훼손");
        }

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

        static void DestroyIfExists(Transform parent, string name)
        {
            var t = parent.Find(name);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }
    }
}
