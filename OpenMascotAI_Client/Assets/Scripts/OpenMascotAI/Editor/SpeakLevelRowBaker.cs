using System;
using System.Linq;
using OpenMascotAI.GUI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 설정창 '발화 적극성' 드롭다운 카드 베이크(1회, 멱등). 기타 탭의 RealtimePixel 카드
    /// (CardHeader + 드롭다운 + 스크롤바)를 같은 콘텐츠 안에 복제해 스크롤바를 떼고 헤더·라벨을 바꾼 뒤
    /// 콘텐츠 맨 아래에 붙이고 DropdownManager.dropdowns[18]에 등록한다(스펙 2026-09-08 speak-level §4).
    /// 옵션(조용히/보통/적극적)은 여기서 굽고, 값 배선은 런타임(SettingsBindingInstaller).
    /// 복제·배치 유틸은 TargetMonitorRowBaker의 internal 헬퍼를 그대로 쓴다.
    /// </summary>
    public static class SpeakLevelRowBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        public const string CardName = "SpeakLevelCard";
        const string HeaderText = "발화 적극성";
        const string RowLabelText = "말 거는 정도";
        static readonly string[] Options = { "조용히", "보통", "적극적" };
        const int SrcDropdownIndex = 11;   // UISettingEnums.DropDownEnum.RealtimePixel
        const int DropdownIndex = 18;      // UISettingEnums.DropDownEnum.SpeakLevel
        const float CardGap = 16f;
        const float BottomPad = 16f;

        [MenuItem("Tools/OpenMascotAI/Bake Speak Level Row")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var dm = Object.FindFirstObjectByType<DropdownManager>(FindObjectsInactive.Include)
                     ?? throw new Exception("DropdownManager 없음");
            var srcDd = dm.Dropdowns.Count > SrcDropdownIndex ? dm.Dropdowns[SrcDropdownIndex] : null;
            if (srcDd == null) throw new Exception($"dropdowns[{SrcDropdownIndex}](RealtimePixel) 없음");
            var srcRow = (RectTransform)srcDd.transform.parent;
            var srcCard = (RectTransform)srcRow.parent;
            if (srcCard.Find("CardHeader") == null)
                throw new Exception("복제 원본이 카드 구조가 아님: " + TargetMonitorRowBaker.PathOf(srcCard));
            var content = (RectTransform)srcCard.parent;

            // 멱등 — 기존 산출물 제거 후 콘텐츠 높이 되감기
            var old = content.Find(CardName);
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
                float fit = 0f;
                foreach (RectTransform sibling in content)
                {
                    float bottom = -(sibling.anchoredPosition.y - sibling.sizeDelta.y * sibling.pivot.y);
                    if (bottom > fit) fit = bottom;
                }
                if (fit > 0f && content.sizeDelta.y > fit + BottomPad)
                {
                    content.sizeDelta = new Vector2(content.sizeDelta.x, fit + BottomPad);
                    TargetMonitorRowBaker.MarkChanged(content);
                }
            }

            // 1) 복제 → 스크롤바 행 제거 → 헤더·라벨 교체
            var card = (RectTransform)Object.Instantiate(srcCard.gameObject, content).transform;
            card.gameObject.name = CardName;
            TargetMonitorRowBaker.UnpackIfInstance(card.gameObject);
            var dd = card.GetComponentInChildren<TMP_Dropdown>(true) ?? throw new Exception("복제 카드에 드롭다운 없음");
            var ddRow = TargetMonitorRowBaker.CardChildOf(card, dd.transform);
            ddRow.name = "SpeakLevel";
            foreach (var t in ddRow.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("RealtimePixel", StringComparison.Ordinal))
                    t.name = "SpeakLevel" + t.name.Substring("RealtimePixel".Length);
            TargetMonitorRowBaker.SetText(TargetMonitorRowBaker.RowLabelOf(ddRow, dd), RowLabelText);
            var scrollbar = card.GetComponentsInChildren<Scrollbar>(true)
                                .FirstOrDefault(s => !s.transform.IsChildOf(ddRow))
                            ?? throw new Exception("복제 카드에 스크롤바 행 없음(구조 변화?)");
            Object.DestroyImmediate(TargetMonitorRowBaker.CardChildOf(card, scrollbar.transform).gameObject);
            TargetMonitorRowBaker.SetText(card.Find("CardHeader"), HeaderText);
            TargetMonitorRowBaker.ClearPersistentCalls(card);

            // 2) 높이 축소
            float newHeight = TargetMonitorRowBaker.LowestChildBottom(card) + BottomPad;
            card.sizeDelta = new Vector2(card.sizeDelta.x, newHeight);

            // 3) 같은 콘텐츠 맨 아래 배치
            float minBottom = 0f;
            foreach (RectTransform sibling in content)
            {
                if (sibling == card) continue;
                float bottom = sibling.anchoredPosition.y - sibling.sizeDelta.y * sibling.pivot.y;
                if (bottom < minBottom) minBottom = bottom;
            }
            card.anchoredPosition = new Vector2(srcCard.anchoredPosition.x, minBottom - CardGap - newHeight * 0.5f);

            // 4) 콘텐츠 높이 확장
            float needed = -(card.anchoredPosition.y - newHeight * 0.5f) + BottomPad;
            if (content.sizeDelta.y < needed)
            {
                content.sizeDelta = new Vector2(content.sizeDelta.x, needed);
                TargetMonitorRowBaker.MarkChanged(content);
            }

            // 5) 드롭다운 정규화 + 옵션(인덱스 = 저장값, SpeakLevelModel과 순서 일치)
            SettingRowLayoutBaker.Normalize(dd);
            dd.ClearOptions();
            foreach (var o in Options) dd.options.Add(new TMP_Dropdown.OptionData(o));
            dd.value = 1;
            dd.RefreshShownValue();

            // 6) dropdowns[18] 등록
            TargetMonitorRowBaker.SetListElement(dm, "dropdowns", DropdownIndex, dd);

            // 7) 검증 → 저장
            SelfCheck(dm, content, card, dd);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[SpeakLevelRowBaker] OK — " + TargetMonitorRowBaker.PathOf(card));
        }

        static void SelfCheck(DropdownManager dm, RectTransform content, RectTransform card, TMP_Dropdown dd)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            var so = new SerializedObject(dm);
            var list = so.FindProperty("dropdowns");
            Must(list.arraySize >= DropdownIndex + 1, $"dropdowns 길이 {list.arraySize} (기대 ≥ {DropdownIndex + 1})");
            Must(list.GetArrayElementAtIndex(DropdownIndex).objectReferenceValue == dd, "dropdowns[18]이 새 드롭다운이 아님");
            Must(list.GetArrayElementAtIndex(SrcDropdownIndex).objectReferenceValue != null, "원본 dropdowns[11]이 사라짐");
            Must(list.GetArrayElementAtIndex(17).objectReferenceValue != null, "dropdowns[17](TargetMonitor)이 사라짐");
            Must(card.parent == content, "카드가 기타 탭 콘텐츠에 있지 않음");
            Must(card.Find("CardHeader").GetComponent<TMP_Text>().text == HeaderText, "카드 헤더 텍스트");
            var ddRow = TargetMonitorRowBaker.CardChildOf(card, dd.transform);
            Must(TargetMonitorRowBaker.RowLabelOf(ddRow, dd).GetComponent<TMP_Text>().text == RowLabelText, "행 라벨 텍스트");
            Must(card.GetComponentsInChildren<Scrollbar>(true).All(s => s.transform.IsChildOf(ddRow)), "스크롤바 행이 남아 있음");
            Must(card.sizeDelta.y >= TargetMonitorRowBaker.LowestChildBottom(card), "자식이 카드 높이를 벗어남");
            Must(new SerializedObject(dd).FindProperty("m_OnValueChanged.m_PersistentCalls.m_Calls").arraySize == 0, "영속 onValueChanged 잔존");
            Must(dd.options.Count == Options.Length && dd.options[0].text == "조용히" && dd.options[2].text == "적극적", "옵션 3개");
            var srcRow = dm.Dropdowns[SrcDropdownIndex].transform.parent;
            var srcCard = (RectTransform)srcRow.parent;
            Must(srcCard.GetComponentsInChildren<Scrollbar>(true).Any(s => !s.transform.IsChildOf(srcRow)), "원본 카드의 스크롤바 행이 사라짐");
            float cardBottom = -(card.anchoredPosition.y - card.sizeDelta.y * 0.5f);
            Must(content.sizeDelta.y + 0.5f >= cardBottom, "콘텐츠 높이가 새 카드보다 짧음");
        }
    }
}
