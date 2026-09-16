using System;
using OpenMascotAI.GUI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

using OpenMascotAI.GUI.Widgets;
namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 설정창 기타 탭 '언어 (Language)' 드롭다운 카드 베이크(1회, 멱등) — 스펙 2026-09-15 ui-i18n §4-4.
    /// 그래픽 탭의 TargetMonitorCard(CardHeader + 드롭다운 행 1개)를 복제해 기타 탭 콘텐츠 맨 아래(윈도우 시작 카드 아래)에
    /// 배치하고 DropdownManager.dropdowns[20]에 등록한다. 옵션(한국어/English)·배선은 런타임(SettingsBindingInstaller) —
    /// 씬에는 옵션을 굽지 않는다(구우면 추출기가 "한국어"를 번역 키로 잡는다).
    /// 헤더는 두 언어를 병기해 모르는 언어로 바꿔도 되돌리는 카드를 찾을 수 있게 한다.
    /// </summary>
    public static class LanguageRowBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        public const string CardName = "LanguageCard";
        const string HeaderText = "언어 (Language)";
        const string RowLabelText = "표시 언어";
        const int SrcDropdownIndex = 17;          // UISettingEnums.DropDownEnum.TargetMonitor
        const int StartupToggleIndex = 14;        // UISettingEnums.TogglesEnum.IsLaunchOnStartup
        const int DropdownIndex = 20;             // UISettingEnums.DropDownEnum.UiLanguage
        const float CardGap = 16f;
        const float BottomPad = 16f;

        [MenuItem("Tools/OpenMascotAI/Bake Language Row")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var dm = Object.FindFirstObjectByType<DropdownManager>(FindObjectsInactive.Include)
                     ?? throw new Exception("DropdownManager 없음");
            var tm = Object.FindFirstObjectByType<ToggleManager>(FindObjectsInactive.Include)
                     ?? throw new Exception("ToggleManager 없음");

            var srcDd = dm.Dropdowns.Count > SrcDropdownIndex ? dm.Dropdowns[SrcDropdownIndex] : null;
            if (srcDd == null) throw new Exception($"dropdowns[{SrcDropdownIndex}](TargetMonitor) 없음");
            var srcCard = AncestorNamed(srcDd.transform, TargetMonitorRowBaker.CardName)
                          ?? throw new Exception("TargetMonitorCard 없음 — TargetMonitorRowBaker 먼저");

            var startupToggle = tm.Toggles.Count > StartupToggleIndex ? tm.Toggles[StartupToggleIndex] : null;
            if (startupToggle == null) throw new Exception($"toggles[{StartupToggleIndex}](IsLaunchOnStartup) 없음");
            var startupCard = AncestorNamed(startupToggle.transform, StartupRowBaker.CardName)
                              ?? throw new Exception("StartupCard 없음 — StartupRowBaker 먼저");
            var content = (RectTransform)startupCard.parent;
            if (!TargetMonitorRowBaker.PathOf(content).Contains("/Etc/"))
                throw new Exception("윈도우 시작 카드가 기타 탭 콘텐츠에 있지 않음: " + TargetMonitorRowBaker.PathOf(content));

            // 멱등 — 기존 산출물 제거 + 이전 베이크가 늘린 콘텐츠 높이 되감기
            var old = content.Find(CardName);
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
                float fit = 0f;
                foreach (RectTransform sibling in content)
                    fit = Mathf.Max(fit, SpeakLevelRowBaker.BottomOf(sibling));
                if (fit > 0f && content.sizeDelta.y > fit + BottomPad)
                {
                    content.sizeDelta = new Vector2(content.sizeDelta.x, fit + BottomPad);
                    TargetMonitorRowBaker.MarkChanged(content);
                }
            }

            // 1) 카드 복제 → 이름·문구 교체, 옵션 비움
            var card = (RectTransform)Object.Instantiate(srcCard.gameObject, content).transform;
            card.gameObject.name = CardName;
            TargetMonitorRowBaker.UnpackIfInstance(card.gameObject);
            var dd = card.GetComponentInChildren<TMP_Dropdown>(true) ?? throw new Exception("복제 카드에 드롭다운 없음");
            var ddRow = TargetMonitorRowBaker.CardChildOf(card, dd.transform);
            foreach (var t in ddRow.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("TargetMonitor", StringComparison.Ordinal))
                    t.name = "UiLanguage" + t.name.Substring("TargetMonitor".Length);
            TargetMonitorRowBaker.SetText(TargetMonitorRowBaker.RowLabelOf(ddRow, dd), RowLabelText);
            TargetMonitorRowBaker.SetText(card.Find("CardHeader"), HeaderText);
            TargetMonitorRowBaker.ClearPersistentCalls(card);
            dd.ClearOptions();
            dd.RefreshShownValue();

            // 2) 콘텐츠 맨 아래 배치 (카드 절대 배치·pivot 0.5/0.5·top-left 앵커 규약)
            float minBottom = 0f;
            foreach (RectTransform sibling in content)
            {
                if (sibling == card) continue;
                float bottom = sibling.anchoredPosition.y - sibling.sizeDelta.y * sibling.pivot.y;
                if (bottom < minBottom) minBottom = bottom;
            }
            card.anchoredPosition = new Vector2(((RectTransform)startupCard).anchoredPosition.x,
                minBottom - CardGap - card.sizeDelta.y * 0.5f);

            // 3) 콘텐츠 높이 확장
            float needed = -(card.anchoredPosition.y - card.sizeDelta.y * 0.5f) + BottomPad;
            if (content.sizeDelta.y < needed)
            {
                content.sizeDelta = new Vector2(content.sizeDelta.x, needed);
                TargetMonitorRowBaker.MarkChanged(content);
            }

            // 4) 직렬화 목록 등록 — dropdowns[20]
            TargetMonitorRowBaker.SetListElement(dm, "dropdowns", DropdownIndex, dd);

            // 5) 검증 → 저장
            SelfCheck(dm, content, card, dd);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[LanguageRowBaker] OK — " + TargetMonitorRowBaker.PathOf(card));
        }

        static Transform AncestorNamed(Transform t, string name)
        {
            while (t != null && t.name != name) t = t.parent;
            return t;
        }

        static void SelfCheck(DropdownManager dm, RectTransform content, RectTransform card, TMP_Dropdown dd)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            var list = new SerializedObject(dm).FindProperty("dropdowns");
            Must(list.arraySize >= DropdownIndex + 1, $"dropdowns 길이 {list.arraySize} (기대 ≥ {DropdownIndex + 1})");
            Must(list.GetArrayElementAtIndex(DropdownIndex).objectReferenceValue == dd, $"dropdowns[{DropdownIndex}]이 새 드롭다운이 아님");
            var src = list.GetArrayElementAtIndex(SrcDropdownIndex).objectReferenceValue as TMP_Dropdown;
            Must(src != null && src != dd, $"원본 dropdowns[{SrcDropdownIndex}] 훼손");
            Must(card.parent == content, "카드가 기타 탭 콘텐츠에 있지 않음");
            Must(card.Find("CardHeader").GetComponent<TMP_Text>().text == HeaderText, "카드 헤더 텍스트");
            Must(dd.options.Count == 0, "씬에 옵션이 구워짐");
            Must(new SerializedObject(dd).FindProperty("m_OnValueChanged.m_PersistentCalls.m_Calls").arraySize == 0,
                "영속 onValueChanged 잔존");
            float cardBottom = -(card.anchoredPosition.y - card.sizeDelta.y * 0.5f);
            Must(content.sizeDelta.y + 0.5f >= cardBottom, "콘텐츠 높이가 새 카드보다 짧음");
        }
    }
}
