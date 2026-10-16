// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/TargetMonitorRowBaker.cs
// MainScene 설정창 그래픽 탭 맨 아래에 '표시 모니터' 드롭다운 카드(TargetMonitorCard)를 굽고 DropdownManager.dropdowns[17]에 등록하는 베이커.
// 메뉴 Tools/OpenMascotAI/Bake Target Monitor Row 또는 -executeMethod ...TargetMonitorRowBaker.Bake. 멱등(원본·목적지 양쪽에서 기존 카드 제거 후 재생성).
// internal 유틸(RowLabelOf·CardChildOf·LowestChildBottom·SetText·ClearPersistentCalls·SetListElement·UnpackIfInstance·MarkChanged·PathOf)은
// SpeakLevelRowBaker·RealTalkLookupRowBaker·SoundTabBaker 등 다른 베이커가 공용으로 쓴다.
// EN: Scene baker that clones the Etc tab's RealtimePixel dropdown card into the Graphics tab as the
//     "target monitor" selector and registers dropdowns[17]. Idempotent. Also the home of the shared
//     internal baker helpers (row label lookup, persistent-call stripping, serialized list writes).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Linq;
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
    /// 설정창 '표시 모니터' 드롭다운 카드 베이크(1회, 멱등). 기타 탭의 RealtimePixel 카드
    /// (CardHeader + 드롭다운 + 스크롤바)를 복제해 스크롤바를 떼고 헤더를 바꾼 뒤
    /// 그래픽 탭(dropdowns[0] Preset 카드가 속한 콘텐츠) 맨 아래에 배치하고
    /// DropdownManager.dropdowns[17]에 등록한다(사용자 피드백: 표시 모니터는 그래픽 소속).
    /// 옵션·onValueChanged 배선은 전부 런타임(SettingsBindingInstaller) — 5차 베이크 원칙.
    /// </summary>
    public static class TargetMonitorRowBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        /// <summary>구워지는 카드 오브젝트 이름(그래픽 탭 Content 아래).</summary>
        public const string CardName = "TargetMonitorCard";
        const string HeaderText = "표시 모니터";
        const string RowLabelText = "모니터 선택";
        const int SrcDropdownIndex = 11;   // UISettingEnums.DropDownEnum.RealtimePixel
        const int DestDropdownIndex = 0;   // UISettingEnums.DropDownEnum.Preset — 그래픽 탭 위치 기준
        const int DropdownIndex = 17;      // UISettingEnums.DropDownEnum.TargetMonitor
        const float CardGap = 16f;
        const float BottomPad = 16f;

        /// <summary>
        /// MainScene을 열어 기타 탭 RealtimePixel 카드를 그래픽 탭 콘텐츠 맨 아래로 복제·정리하고 dropdowns[17]에 등록한 뒤
        /// SelfCheck를 거쳐 저장한다. 원본·목적지 카드 구조가 어긋나면 예외로 중단.
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Target Monitor Row")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var dm = Object.FindFirstObjectByType<DropdownManager>(FindObjectsInactive.Include)
                     ?? throw new Exception("DropdownManager 없음");
            var srcDd = dm.Dropdowns.Count > SrcDropdownIndex ? dm.Dropdowns[SrcDropdownIndex] : null;
            if (srcDd == null) throw new Exception($"dropdowns[{SrcDropdownIndex}](RealtimePixel) 없음");
            // 씬 실측: TMP_Dropdown은 DropDown.prefab 행(라벨+메뉴, "RealtimePixel")의 자식
            // "…DropDownMenu"에 붙어 있다 — 카드는 행의 부모다.
            var srcRow = (RectTransform)srcDd.transform.parent;
            var srcCard = (RectTransform)srcRow.parent;
            if (srcCard.Find("CardHeader") == null)
                throw new Exception($"복제 원본이 카드 구조가 아님: {PathOf(srcCard)}");
            var srcContent = (RectTransform)srcCard.parent;

            // 목적지: 그래픽 탭 콘텐츠 — dropdowns[0](Preset) 행의 부모 카드가 속한 콘텐츠.
            // 씬 실측: 그래픽 카드도 CardHeader + DropDown.prefab 행의 동일 구조다.
            var destDd = dm.Dropdowns.Count > DestDropdownIndex ? dm.Dropdowns[DestDropdownIndex] : null;
            if (destDd == null) throw new Exception($"dropdowns[{DestDropdownIndex}](Preset) 없음");
            var destCard = (RectTransform)destDd.transform.parent.parent;
            if (destCard.Find("CardHeader") == null)
                throw new Exception($"목적지 기준이 카드 구조가 아님: {PathOf(destCard)}");
            var destContent = (RectTransform)destCard.parent;
            if (destContent == srcContent)
                throw new Exception("목적지 콘텐츠가 원본(기타 탭)과 동일 — 씬 구조 확인 필요");

            // 멱등 — 재실행·탭 이동 시 기존 산출물을 원본(기타)·목적지 양쪽에서 제거.
            // 이전 베이크가 늘린 콘텐츠 높이는 남은 자식 극점 기준으로 되감는다(빈 스크롤 방지).
            foreach (var c in new[] { srcContent, destContent })
            {
                var old = c.Find(CardName);
                if (old == null) continue;
                Object.DestroyImmediate(old.gameObject);
                float fit = 0f;
                foreach (RectTransform sibling in c)
                {
                    float bottom = -(sibling.anchoredPosition.y - sibling.sizeDelta.y * sibling.pivot.y);
                    if (bottom > fit) fit = bottom;
                }
                if (fit > 0f && c.sizeDelta.y > fit + BottomPad)
                {
                    c.sizeDelta = new Vector2(c.sizeDelta.x, fit + BottomPad);
                    MarkChanged(c);
                }
            }

            // 1) 카드 복제 → 스크롤바 행 제거 → 헤더 교체
            var card = (RectTransform)Object.Instantiate(srcCard.gameObject, destContent).transform;
            card.gameObject.name = CardName;
            UnpackIfInstance(card.gameObject);
            var dd = card.GetComponentInChildren<TMP_Dropdown>(true)
                     ?? throw new Exception("복제 카드에 드롭다운 없음");
            var ddRow = CardChildOf(card, dd.transform);
            ddRow.name = "TargetMonitor";   // 복제 잔재 이름("RealtimePixel") 중복 방지
            foreach (var t in ddRow.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("RealtimePixel", StringComparison.Ordinal))
                    t.name = "TargetMonitor" + t.name.Substring("RealtimePixel".Length);
            // 행 라벨 교체 — 복제 원본 문구("분석 해상도")가 남지 않게. 드롭다운 서브트리
            // (캡션 Label·팝업 항목) 밖에 있는 행 직속 라벨 TMP가 대상이다.
            SetText(RowLabelOf(ddRow, dd), RowLabelText);
            // 드롭다운 팝업(Template)도 스크롤바를 갖고 있다 — 드롭다운 행 밖의 스크롤바
            // (SideBar 인스턴스 = MinSendInterval 행)만 통째로 제거
            var scrollbar = card.GetComponentsInChildren<Scrollbar>(true)
                                .FirstOrDefault(s => !s.transform.IsChildOf(ddRow))
                            ?? throw new Exception("복제 카드에 스크롤바 행 없음(구조 변화?)");
            Object.DestroyImmediate(CardChildOf(card, scrollbar.transform).gameObject);
            SetText(card.Find("CardHeader"), HeaderText);
            ClearPersistentCalls(card);

            // 2) 높이 축소 — 남은 자식(헤더·드롭다운 행)의 최하단 + 여백
            float newHeight = LowestChildBottom(card) + BottomPad;
            card.sizeDelta = new Vector2(card.sizeDelta.x, newHeight);

            // 3) 목적지 콘텐츠 맨 아래 배치 (카드 절대 배치·pivot 0.5/0.5·top-left 앵커 규약)
            float minBottom = 0f;   // 콘텐츠 상단 기준 아래 방향(음수)
            foreach (RectTransform sibling in destContent)
            {
                if (sibling == card) continue;
                float bottom = sibling.anchoredPosition.y - sibling.sizeDelta.y * sibling.pivot.y;
                if (bottom < minBottom) minBottom = bottom;
            }
            card.anchoredPosition = new Vector2(destCard.anchoredPosition.x,
                minBottom - CardGap - newHeight * 0.5f);

            // 4) 목적지 콘텐츠 높이 확장 (스크롤 범위)
            float needed = -(card.anchoredPosition.y - newHeight * 0.5f) + BottomPad;
            if (destContent.sizeDelta.y < needed)
            {
                destContent.sizeDelta = new Vector2(destContent.sizeDelta.x, needed);
                MarkChanged(destContent);
            }

            // 5) 드롭다운 정규화(폭 스트레치·줄바꿈 차단) + 자리표시 옵션
            SettingRowLayoutBaker.Normalize(dd);
            dd.ClearOptions();
            dd.options.Add(new TMP_Dropdown.OptionData("기본 (주 모니터)"));
            dd.RefreshShownValue();

            // 6) 직렬화 목록 등록 — dropdowns[17]
            SetListElement(dm, "dropdowns", DropdownIndex, dd);

            // 7) 검증 → 저장
            SelfCheck(dm, srcContent, destContent, card, dd);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[TargetMonitorRowBaker] OK — " + PathOf(card));
        }

        // ── 유틸 ────────────────────────────────────────────────────────────────
        /// <summary>드롭다운 행의 라벨 TMP — 드롭다운(메뉴) 서브트리 밖에 있는 첫 TMP_Text.</summary>
        internal static Transform RowLabelOf(Transform ddRow, TMP_Dropdown dd)
        {
            var label = ddRow.GetComponentsInChildren<TMP_Text>(true)
                             .FirstOrDefault(t => !t.transform.IsChildOf(dd.transform))
                        ?? throw new Exception("드롭다운 행 라벨 TMP 없음: " + PathOf(ddRow));
            return label.transform;
        }

        /// <summary>서브 노드 t를 담고 있는 card 직계 자식.</summary>
        internal static Transform CardChildOf(Transform card, Transform t)
        {
            while (t.parent != card) t = t.parent ?? throw new Exception("card 바깥 노드: " + PathOf(t));
            return t;
        }

        /// <summary>카드 상단 기준 자식 최하단(양수 px). 자식은 top 앵커·절대 배치 규약.</summary>
        internal static float LowestChildBottom(RectTransform card)
        {
            float lowest = 0f;
            foreach (RectTransform child in card)
            {
                float bottom = -(child.anchoredPosition.y - child.sizeDelta.y * child.pivot.y);
                if (bottom > lowest) lowest = bottom;
            }
            if (lowest <= 0f) throw new Exception("카드 자식 배치 계산 실패(앵커 규약 변화?)");
            return lowest;
        }

        /// <summary>t의 TMP 텍스트를 text로 바꾼다. TMP가 없으면 예외.</summary>
        internal static void SetText(Transform t, string text)
        {
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            if (tmp == null) throw new Exception("TMP 없음: " + (t != null ? PathOf(t) : "(null)"));
            tmp.text = text;
        }

        /// <summary>복제 서브트리의 영속 이벤트 제거 — 배선은 런타임 전용(원본 드롭다운의
        /// 씬 onValueChanged(SetRealtimePixel)가 딸려 오는 것을 끊는다).</summary>
        internal static void ClearPersistentCalls(Transform root)
        {
            foreach (var d in root.GetComponentsInChildren<TMP_Dropdown>(true)) Clear(d, "m_OnValueChanged");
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
        internal static void SetListElement(Component target, string listField, int index, Object value)
        {
            var so = new SerializedObject(target);
            var list = so.FindProperty(listField) ?? throw new Exception(target.GetType().Name + "." + listField + " 없음");
            if (list.arraySize < index + 1) list.arraySize = index + 1;
            list.GetArrayElementAtIndex(index).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>복제본이 프리팹 인스턴스 루트면 완전히 언팩한다(이름·문구 변경이 오버라이드로만 남지 않도록).</summary>
        internal static void UnpackIfInstance(GameObject go)
        {
            if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }

        /// <summary>변경을 dirty로 표시하고, 프리팹 인스턴스 안이면 오버라이드로 기록한다(안 하면 씬 저장에서 사라진다).</summary>
        internal static void MarkChanged(Component c)
        {
            EditorUtility.SetDirty(c);
            if (PrefabUtility.IsPartOfPrefabInstance(c))
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }

        /// <summary>로그·예외 메시지용 계층 경로("루트/자식/…").</summary>
        internal static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        // ── 검증 ────────────────────────────────────────────────────────────────
        /// <summary>
        /// 저장 전 자가 검증 — dropdowns 등록·원본/기준 드롭다운 보존, 카드가 그래픽 탭에만 있는지, 헤더/라벨 문구,
        /// 행 밖 스크롤바 제거, 카드 높이, 영속 이벤트 부재, 원본 카드 무결성, 콘텐츠 높이, 자리표시 옵션. 어긋나면 예외.
        /// </summary>
        static void SelfCheck(DropdownManager dm, RectTransform srcContent, RectTransform destContent,
            RectTransform card, TMP_Dropdown dd)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            var so = new SerializedObject(dm);
            var list = so.FindProperty("dropdowns");
            Must(list.arraySize >= DropdownIndex + 1, $"dropdowns 길이 {list.arraySize} (기대 ≥ {DropdownIndex + 1})");
            Must(list.GetArrayElementAtIndex(DropdownIndex).objectReferenceValue == dd, "dropdowns[17]이 새 드롭다운이 아님");
            Must(list.GetArrayElementAtIndex(SrcDropdownIndex).objectReferenceValue != null, "원본 dropdowns[11]이 사라짐");
            // 탭 소속 — 카드는 그래픽 탭(destContent)에만 있어야 한다(사용자 피드백)
            Must(card.parent == destContent, "카드가 목적지(그래픽 탭) 콘텐츠에 있지 않음");
            Must(srcContent.Find(CardName) == null, "기타 탭 콘텐츠에 " + CardName + " 잔존");
            // 목적지 기준 카드(dropdowns[0] Preset) 무결성
            var destDd = (TMP_Dropdown)list.GetArrayElementAtIndex(DestDropdownIndex).objectReferenceValue;
            Must(destDd != null, "기준 dropdowns[0](Preset)이 사라짐");
            Must(destDd.transform.parent.parent.Find("CardHeader") != null,
                "기준 그래픽 카드(CardHeader) 구조 훼손");
            Must(card.Find("CardHeader").GetComponent<TMP_Text>().text == HeaderText, "카드 헤더 텍스트");
            // 드롭다운 팝업(Template) 자체 스크롤바는 남는 게 정상 — 행 밖 스크롤바만 금지
            var ddRow = CardChildOf(card, dd.transform);
            Must(RowLabelOf(ddRow, dd).GetComponent<TMP_Text>().text == RowLabelText, "행 라벨 텍스트");
            Must(card.GetComponentsInChildren<Scrollbar>(true).All(s => s.transform.IsChildOf(ddRow)),
                "스크롤바 행(SideBar)이 남아 있음");
            Must(card.sizeDelta.y >= LowestChildBottom(card), "자식이 카드 높이를 벗어남");
            Must(new SerializedObject(dd).FindProperty("m_OnValueChanged.m_PersistentCalls.m_Calls").arraySize == 0,
                "영속 onValueChanged 잔존");
            // 원본 카드 무결성 — 복제·제거가 원본을 건드리지 않았는지
            var srcRow = dm.Dropdowns[SrcDropdownIndex].transform.parent;
            var srcCard = (RectTransform)srcRow.parent;
            Must(srcCard.GetComponentsInChildren<Scrollbar>(true).Any(s => !s.transform.IsChildOf(srcRow)),
                "원본 카드의 스크롤바 행(SideBar)이 사라짐");
            // 목적지 콘텐츠가 새 카드를 다 담는지
            float cardBottom = -(card.anchoredPosition.y - card.sizeDelta.y * 0.5f);
            Must(destContent.sizeDelta.y + 0.5f >= cardBottom, "콘텐츠 높이가 새 카드보다 짧음");
            Must(dd.options.Count >= 1, "자리표시 옵션 없음");
        }
    }
}
