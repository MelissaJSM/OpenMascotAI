// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
//    새로 만들며 합친 행이 사라진다. 꼭 돌렸다면 SettingsLayoutBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것). 보관용.
// Editor/StartupRowBaker.cs
// MainScene 설정창 기타 탭에 '윈도우 시작' 토글 카드(StartupCard/IsLaunchOnStartup)를 굽고 ToggleManager.toggles[14]에 등록하는 베이커.
// 메뉴 Tools/OpenMascotAI/Bake Startup Row 또는 -executeMethod ...StartupRowBaker.Bake. 멱등(기존 카드 제거·콘텐츠 높이 되감기 후 재생성).
// 유틸은 TargetMonitorRowBaker와 같은 규약의 사본을 자체 보유한다. 런타임 배선은 SettingsBindingInstaller.
// EN: Scene baker that clones the IsCaptureVisible toggle card, relabels it as the "launch on startup"
//     toggle, places it at the bottom of the Etc tab content and registers ToggleManager.toggles[14].
//     Idempotent; wiring is runtime-only.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.GUI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

using OpenMascotAI.GUI.Widgets;
namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 설정창 기타 탭 '윈도우 시작' 카드 베이크(1회, 멱등). IsCaptureVisible 토글 카드
    /// (CardHeader + 토글 행 1개, 기타 탭 콘텐츠 마지막 카드)를 통째로 복제해 헤더·라벨만
    /// 바꾼 뒤 콘텐츠 맨 아래에 배치하고 ToggleManager.toggles[14]에 등록한다.
    /// 실측(2026-08-28): 기타 탭 콘텐츠의 VerticalLayoutGroup/Fitter는 비활성 —
    /// 카드는 절대 배치(pivot 0.5/0.5·top-left 앵커) 규약이라 TargetMonitorRowBaker의
    /// 극점 계산을 그대로 쓴다. onValueChanged 배선은 런타임(SettingsBindingInstaller) 전용.
    /// </summary>
    public static class StartupRowBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        /// <summary>구워지는 카드 오브젝트 이름(기타 탭 Content 아래).</summary>
        public const string CardName = "StartupCard";
        /// <summary>카드 안 토글 행 오브젝트 이름 — 런타임 배선·테스트가 이 이름으로 찾는다.</summary>
        public const string ToggleName = "IsLaunchOnStartup";
        const string HeaderText = "윈도우 시작";
        const string RowLabelText = "시작 시 자동 실행";
        const int SrcToggleIndex = 12;   // UISettingEnums.TogglesEnum.IsCaptureVisible
        const int ToggleIndex = 14;      // UISettingEnums.TogglesEnum.IsLaunchOnStartup
        const float CardGap = 16f;
        const float BottomPad = 16f;

        /// <summary>
        /// MainScene을 열어 카드를 (재)생성해 콘텐츠 맨 아래에 놓고 toggles[14]에 등록한 뒤 SelfCheck를 거쳐 저장한다.
        /// 원본 toggles[12](IsCaptureVisible) 카드가 기타 탭에 없으면 예외로 중단.
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Startup Row")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var tm = Object.FindFirstObjectByType<ToggleManager>(FindObjectsInactive.Include)
                     ?? throw new Exception("ToggleManager 없음");
            var srcToggle = tm.Toggles.Count > SrcToggleIndex ? tm.Toggles[SrcToggleIndex] : null;
            if (srcToggle == null) throw new Exception($"toggles[{SrcToggleIndex}](IsCaptureVisible) 없음");
            var srcRow = (RectTransform)srcToggle.transform;
            var srcCard = (RectTransform)srcRow.parent;
            if (srcCard.Find("CardHeader") == null)
                throw new Exception($"복제 원본이 카드 구조가 아님: {PathOf(srcCard)}");
            var content = (RectTransform)srcCard.parent;
            if (!PathOf(content).Contains("/Etc/"))
                throw new Exception("원본 카드가 기타 탭 콘텐츠에 있지 않음: " + PathOf(content));

            // 멱등 — 재실행 시 기존 산출물 제거 + 이전 베이크가 늘린 콘텐츠 높이 되감기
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
                    MarkChanged(content);
                }
            }

            // 1) 카드 통째 복제(헤더 + 토글 행 1개 — 구조·높이 그대로) → 이름·문구 교체
            var card = (RectTransform)Object.Instantiate(srcCard.gameObject, content).transform;
            card.gameObject.name = CardName;
            UnpackIfInstance(card.gameObject);
            var row = card.Find("IsCaptureVisible")
                      ?? throw new Exception("복제 카드에 IsCaptureVisible 행 없음");
            row.name = ToggleName;
            SetText(card.Find("CardHeader"), HeaderText);
            SetText(row.Find("Text (TMP)"), RowLabelText);
            ClearPersistentCalls(card);

            // 2) 콘텐츠 맨 아래 배치 (카드 절대 배치·pivot 0.5/0.5·top-left 앵커 규약)
            float minBottom = 0f;   // 콘텐츠 상단 기준 아래 방향(음수)
            foreach (RectTransform sibling in content)
            {
                if (sibling == card) continue;
                float bottom = sibling.anchoredPosition.y - sibling.sizeDelta.y * sibling.pivot.y;
                if (bottom < minBottom) minBottom = bottom;
            }
            card.anchoredPosition = new Vector2(srcCard.anchoredPosition.x,
                minBottom - CardGap - card.sizeDelta.y * 0.5f);

            // 3) 콘텐츠 높이 확장 (스크롤 범위)
            float needed = -(card.anchoredPosition.y - card.sizeDelta.y * 0.5f) + BottomPad;
            if (content.sizeDelta.y < needed)
            {
                content.sizeDelta = new Vector2(content.sizeDelta.x, needed);
                MarkChanged(content);
            }

            // 4) 직렬화 목록 등록 — toggles[14]
            var toggle = row.GetComponent<Toggle>() ?? throw new Exception("복제 행에 Toggle 없음");
            SetListElement(tm, "toggles", ToggleIndex, toggle);

            // 5) 검증 → 저장
            SelfCheck(tm, content, card, (RectTransform)row, toggle);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[StartupRowBaker] OK — " + PathOf(card));
        }

        // ── 유틸 (TargetMonitorRowBaker와 동일 규약) ────────────────────────────
        /// <summary>t의 TMP 텍스트를 text로 바꾼다. TMP가 없으면 예외.</summary>
        static void SetText(Transform t, string text)
        {
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            if (tmp == null) throw new Exception("TMP 없음: " + (t != null ? PathOf(t) : "(null)"));
            tmp.text = text;
        }

        /// <summary>복제 서브트리의 영속 이벤트 제거 — 배선은 런타임 전용(원본 토글의
        /// 씬 onValueChanged가 딸려 오는 것을 끊는다).</summary>
        static void ClearPersistentCalls(Transform root)
        {
            foreach (var t in root.GetComponentsInChildren<Toggle>(true)) Clear(t, "onValueChanged");
            foreach (var b in root.GetComponentsInChildren<Button>(true)) Clear(b, "m_OnClick");
        }

        /// <summary>컴포넌트 c의 UnityEvent 필드(eventField)에 직렬화된 영속 콜 목록을 비운다.</summary>
        static void Clear(Component c, string eventField)
        {
            var so = new SerializedObject(c);
            var calls = so.FindProperty(eventField + ".m_PersistentCalls.m_Calls");
            if (calls != null && calls.arraySize > 0) { calls.arraySize = 0; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        /// <summary>직렬화 배열/리스트 필드의 index 자리에 value를 쓴다(짧으면 늘린다). 필드가 없으면 예외.</summary>
        static void SetListElement(Component target, string listField, int index, Object value)
        {
            var so = new SerializedObject(target);
            var list = so.FindProperty(listField) ?? throw new Exception(target.GetType().Name + "." + listField + " 없음");
            if (list.arraySize < index + 1) list.arraySize = index + 1;
            list.GetArrayElementAtIndex(index).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>복제본이 프리팹 인스턴스 루트면 완전히 언팩한다(이름·문구 변경이 오버라이드로만 남지 않도록).</summary>
        static void UnpackIfInstance(GameObject go)
        {
            if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }

        /// <summary>변경을 dirty로 표시하고, 프리팹 인스턴스 안이면 오버라이드로 기록한다.</summary>
        static void MarkChanged(Component c)
        {
            EditorUtility.SetDirty(c);
            if (PrefabUtility.IsPartOfPrefabInstance(c))
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }

        /// <summary>로그용 계층 경로("루트/자식/…").</summary>
        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        // ── 검증 ────────────────────────────────────────────────────────────────
        /// <summary>
        /// 저장 전 자가 검증 — toggles 길이·등록, 원본 토글/카드 보존, 문구, ToggleSwitchVisual 참조 재매핑,
        /// 영속 onValueChanged 부재, 콘텐츠 높이가 새 카드를 담는지. 어긋나면 예외.
        /// </summary>
        static void SelfCheck(ToggleManager tm, RectTransform content, RectTransform card,
            RectTransform row, Toggle toggle)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            var so = new SerializedObject(tm);
            var list = so.FindProperty("toggles");
            Must(list.arraySize == ToggleIndex + 1, $"toggles 길이 {list.arraySize} (기대 {ToggleIndex + 1})");
            Must(list.GetArrayElementAtIndex(ToggleIndex).objectReferenceValue == toggle, $"toggles[{ToggleIndex}]이 새 토글이 아님");
            var srcToggle = (Toggle)list.GetArrayElementAtIndex(SrcToggleIndex).objectReferenceValue;
            Must(srcToggle != null, $"원본 toggles[{SrcToggleIndex}]이 사라짐");
            Must(srcToggle != toggle, "원본과 새 토글이 동일 참조");
            // 원본 카드 무결성 — 복제·제거가 원본을 건드리지 않았는지
            Must(srcToggle.transform.parent.Find("CardHeader") != null, "원본 카드(CardHeader) 구조 훼손");
            Must(card.parent == content, "카드가 기타 탭 콘텐츠에 있지 않음");
            Must(card.Find("CardHeader").GetComponent<TMP_Text>().text == HeaderText, "카드 헤더 텍스트");
            Must(row.Find("Text (TMP)").GetComponent<TMP_Text>().text == RowLabelText, "행 라벨 텍스트");
            // ToggleSwitchVisual 참조가 복제 행 안으로 재매핑됐는지 (UpdateTabBaker와 동일 검증)
            var tv = row.GetComponent<ToggleSwitchVisual>();
            Must(tv != null, "토글 행에 ToggleSwitchVisual 없음");
            var tso = new SerializedObject(tv);
            foreach (var f in new[] { "_toggle", "_track", "_knob" })
            {
                var obj = tso.FindProperty(f)?.objectReferenceValue as Component;
                Must(obj != null && obj.transform.IsChildOf(row), "ToggleSwitchVisual." + f + " 참조가 복제 행 밖을 가리킴");
            }
            Must(new SerializedObject(toggle).FindProperty("onValueChanged.m_PersistentCalls.m_Calls").arraySize == 0,
                "영속 onValueChanged 잔존");
            // 콘텐츠가 새 카드를 다 담는지
            float cardBottom = -(card.anchoredPosition.y - card.sizeDelta.y * 0.5f);
            Must(content.sizeDelta.y + 0.5f >= cardBottom, "콘텐츠 높이가 새 카드보다 짧음");
        }
    }
}
