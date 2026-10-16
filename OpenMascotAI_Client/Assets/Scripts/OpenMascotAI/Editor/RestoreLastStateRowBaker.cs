// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
//    새로 만들며 합친 행이 사라진다. 꼭 돌렸다면 SettingsLayoutBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것). 보관용.
// Editor/RestoreLastStateRowBaker.cs
// MainScene 설정창 기타 탭에 '마이크·리얼톡 복원' 토글 카드(RestoreLastStateCard/IsRestoreLastState — "시작할 때 마지막 상태로 켜기", D27/F6)를
// '윈도우 시작' 카드(StartupCard) 바로 아래에 끼워 넣고 ToggleManager.toggles[16]에 등록하는 베이커.
// 메뉴 Tools/OpenMascotAI/Bake Restore Last State Row 또는 -executeMethod ...RestoreLastStateRowBaker.Bake.
// 멱등: 기존 카드를 지우고 아래 형제를 되밀어 올린 뒤 다시 삽입한다. 카드는 RealTalkLookupRowBaker와 같은 방식으로 IsCaptureVisible 카드를 복제한다.
// 좌표 유틸은 SpeakLevelRowBaker, 텍스트·목록 유틸은 TargetMonitorRowBaker 것을 빌려 쓴다. 런타임 배선은 SettingsBindingInstaller.
// EN: Scene baker that clones the IsCaptureVisible toggle card, relabels it as the "restore mic / RealTalk on startup"
//     toggle, inserts it right below StartupCard in the Etc tab and registers ToggleManager.toggles[16].
//     Idempotent (removes and re-inserts); runtime wiring lives in SettingsBindingInstaller.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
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
    /// 설정창 기타 탭 '마이크·리얼톡 복원' 토글 카드 베이크(1회, 멱등, 스펙 2026-09-29 D27/F6).
    /// IsCaptureVisible 토글 카드(CardHeader + 토글 행 1개)를 통째로 복제해 헤더·라벨만 바꾸고, '윈도우 시작'(StartupCard) 바로 아래에
    /// 끼워 넣은 뒤(아래 형제는 카드 높이 + 간격만큼 밀어 내림) ToggleManager.toggles[16]에 등록한다. onValueChanged 배선은 런타임 전용.
    /// </summary>
    public static class RestoreLastStateRowBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        /// <summary>구워지는 카드 오브젝트 이름(기타 탭 Content 아래).</summary>
        public const string CardName = "RestoreLastStateCard";
        /// <summary>카드 안 토글 행 오브젝트 이름 — 런타임 배선·테스트가 이 이름으로 찾는다.</summary>
        public const string ToggleName = "IsRestoreLastState";
        const string HeaderText = "마이크·리얼톡 복원";
        const string RowLabelText = "시작할 때 마지막 상태로 켜기";
        const string SrcRowName = "IsCaptureVisible";
        const int SrcToggleIndex = 12;      // UISettingEnums.TogglesEnum.IsCaptureVisible
        const int StartupToggleIndex = 14;  // UISettingEnums.TogglesEnum.IsLaunchOnStartup — 앵커 카드(StartupCard)의 토글
        const int LookupToggleIndex = 15;   // UISettingEnums.TogglesEnum.IsRealTalkLookup — 보존 확인용
        const int ToggleIndex = 16;         // UISettingEnums.TogglesEnum.IsRestoreLastState
        const float CardGap = 16f;
        /// <summary>배치 판정 여유(px) — 부동소수 오차·수동 편집 미세 오차 흡수.</summary>
        const float Eps = 0.5f;

        /// <summary>
        /// MainScene을 열어 카드를 (재)삽입하고 toggles[16]에 등록한 뒤 SelfCheck를 거쳐 저장한다.
        /// 원본 카드·앵커 카드(StartupCard)가 없으면 예외로 중단하며, 그때는 씬을 저장하지 않는다.
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Restore Last State Row")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            var tm = Object.FindFirstObjectByType<ToggleManager>(FindObjectsInactive.Include)
                     ?? throw new Exception("ToggleManager 없음");
            var srcToggle = tm.Toggles.Count > SrcToggleIndex ? tm.Toggles[SrcToggleIndex] : null;
            if (srcToggle == null) throw new Exception($"toggles[{SrcToggleIndex}]({SrcRowName}) 없음");
            var srcRow = (RectTransform)srcToggle.transform;
            var srcCard = (RectTransform)srcRow.parent;
            if (srcCard.Find("CardHeader") == null)
                throw new Exception("복제 원본이 카드 구조가 아님: " + TargetMonitorRowBaker.PathOf(srcCard));
            var content = (RectTransform)srcCard.parent;
            if (!TargetMonitorRowBaker.PathOf(content).Contains("/Etc/"))
                throw new Exception("원본 카드가 기타 탭 콘텐츠에 있지 않음: " + TargetMonitorRowBaker.PathOf(content));

            // 멱등 — 기존 산출물 제거 후 그 아래 형제를 같은 양만큼 되밀어 올리고 콘텐츠 높이 되감기.
            var old = content.Find(CardName) as RectTransform;
            if (old != null)
            {
                float oldShift = old.sizeDelta.y + CardGap;
                float pushLine = SpeakLevelRowBaker.TopOf(old) - CardGap;   // 삽입 때 기준선(= 앵커 카드 bottom)과 동일
                foreach (RectTransform sibling in content)
                {
                    if (sibling == old) continue;
                    if (SpeakLevelRowBaker.TopOf(sibling) > pushLine - Eps)
                        SpeakLevelRowBaker.ShiftDown(sibling, -oldShift);
                }
                Object.DestroyImmediate(old.gameObject);
                SpeakLevelRowBaker.RefitContent(content, shrink: true);
            }

            // 앵커('윈도우 시작' 카드)는 되밀기가 끝난 뒤의 좌표로 잡는다.
            var anchorCard = content.Find(StartupRowBaker.CardName) as RectTransform
                             ?? throw new Exception($"{StartupRowBaker.CardName} 없음 — StartupRowBaker 먼저");

            // 1) 카드 통째 복제(헤더 + 토글 행 1개 — 구조·높이 그대로) → 이름·문구 교체
            var card = (RectTransform)Object.Instantiate(srcCard.gameObject, content).transform;
            card.gameObject.name = CardName;
            TargetMonitorRowBaker.UnpackIfInstance(card.gameObject);
            var row = (RectTransform)(card.Find(SrcRowName)
                      ?? throw new Exception($"복제 카드에 {SrcRowName} 행 없음"));
            row.name = ToggleName;
            TargetMonitorRowBaker.SetText(card.Find("CardHeader"), HeaderText);
            TargetMonitorRowBaker.SetText(row.Find("Text (TMP)"), RowLabelText);
            ClearToggleCalls(card);

            // 2) 앵커 바로 아래에 끼워 넣기 — 그보다 아래 형제는 카드 높이 + 간격만큼 밀어 내림
            float anchorBottom = SpeakLevelRowBaker.BottomOf(anchorCard);
            float shift = card.sizeDelta.y + CardGap;
            foreach (RectTransform sibling in content)
            {
                if (sibling == card || sibling == anchorCard) continue;
                if (SpeakLevelRowBaker.TopOf(sibling) > anchorBottom - Eps)
                    SpeakLevelRowBaker.ShiftDown(sibling, shift);
            }
            SpeakLevelRowBaker.SetTop(card, anchorCard.anchoredPosition.x, anchorBottom + CardGap);

            // 3) 콘텐츠 높이 확장 — 밀린 뒤의 최하단 기준
            SpeakLevelRowBaker.RefitContent(content, shrink: false);

            // 4) 직렬화 목록 등록 — toggles[16]
            var toggle = row.GetComponent<Toggle>() ?? throw new Exception("복제 행에 Toggle 없음");
            toggle.SetIsOnWithoutNotify(false);   // 기본 꺼짐 — 런타임 LoadAll이 저장값으로 맞추지만 씬 값도 기본과 같게
            TargetMonitorRowBaker.SetListElement(tm, "toggles", ToggleIndex, toggle);

            // 5) 검증 → 저장
            Debug.Log("[RestoreLastStateRowBaker] 기타 탭 카드 순서\n" + SpeakLevelRowBaker.DumpOrder(content));
            SelfCheck(tm, content, anchorCard, card, row, toggle);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[RestoreLastStateRowBaker] OK — " + TargetMonitorRowBaker.PathOf(card));
        }

        /// <summary>복제 서브트리의 영속 이벤트 제거 — 배선은 런타임 전용(원본 토글의 씬 onValueChanged가 딸려 오는 것을 끊는다).</summary>
        static void ClearToggleCalls(Transform root)
        {
            foreach (var t in root.GetComponentsInChildren<Toggle>(true)) Clear(t, "onValueChanged");
            foreach (var b in root.GetComponentsInChildren<Button>(true)) Clear(b, "m_OnClick");
        }

        /// <summary>컴포넌트 c의 UnityEvent 필드(eventField)에 직렬화된 영속 콜 목록을 비운다. 없거나 이미 비어 있으면 아무것도 안 한다.</summary>
        static void Clear(Component c, string eventField)
        {
            var so = new SerializedObject(c);
            var calls = so.FindProperty(eventField + ".m_PersistentCalls.m_Calls");
            if (calls != null && calls.arraySize > 0) { calls.arraySize = 0; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        // ── 검증 ────────────────────────────────────────────────────────────────
        /// <summary>
        /// 저장 전 자가 검증 — toggles 목록 등록(앞 번호 보존), 원본 카드 무결성, 문구, ToggleSwitchVisual 참조 재매핑, 영속 이벤트 부재,
        /// 앵커 바로 아래 배치·카드 겹침 없음·콘텐츠 높이를 확인하고 하나라도 어긋나면 예외를 던진다.
        /// </summary>
        static void SelfCheck(ToggleManager tm, RectTransform content, RectTransform anchorCard,
            RectTransform card, RectTransform row, Toggle toggle)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }

            var so = new SerializedObject(tm);
            var list = so.FindProperty("toggles");
            Must(list.arraySize >= ToggleIndex + 1, $"toggles 길이 {list.arraySize} (기대 ≥ {ToggleIndex + 1})");
            Must(list.GetArrayElementAtIndex(ToggleIndex).objectReferenceValue == toggle,
                $"toggles[{ToggleIndex}]이 새 토글이 아님");
            var srcToggle = (Toggle)list.GetArrayElementAtIndex(SrcToggleIndex).objectReferenceValue;
            Must(srcToggle != null, $"원본 toggles[{SrcToggleIndex}]이 사라짐");
            Must(srcToggle != toggle, "원본과 새 토글이 동일 참조");
            Must(list.GetArrayElementAtIndex(StartupToggleIndex).objectReferenceValue != null,
                $"toggles[{StartupToggleIndex}](IsLaunchOnStartup)이 사라짐");
            Must(list.GetArrayElementAtIndex(LookupToggleIndex).objectReferenceValue != null,
                $"toggles[{LookupToggleIndex}](IsRealTalkLookup)이 사라짐");

            // 원본 카드 무결성 — 복제·제거가 원본을 건드리지 않았는지
            var srcCard = srcToggle.transform.parent;
            Must(srcCard.Find("CardHeader") != null, "원본 카드(CardHeader) 구조 훼손");
            Must(srcCard.Find(SrcRowName) == srcToggle.transform, $"원본 카드의 {SrcRowName} 행이 사라짐");

            Must(card.parent == content, "카드가 기타 탭 콘텐츠에 있지 않음");
            Must(card.Find("CardHeader").GetComponent<TMP_Text>().text == HeaderText, "카드 헤더 텍스트");
            Must(row.Find("Text (TMP)").GetComponent<TMP_Text>().text == RowLabelText, "행 라벨 텍스트");
            Must(!toggle.isOn, "기본 꺼짐이어야 한다");

            // ToggleSwitchVisual 참조가 복제 행 안으로 재매핑됐는지 (StartupRowBaker와 동일 검증)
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

            // 배치 — 앵커('윈도우 시작') '바로 아래'. 순서·겹침 판정은 카드(CardHeader 보유)만 대상으로 한다.
            List<RectTransform> cards = content.Cast<RectTransform>()
                .Where(SpeakLevelRowBaker.IsCard).OrderBy(SpeakLevelRowBaker.TopOf).ToList();
            float anchorBottom = SpeakLevelRowBaker.BottomOf(anchorCard), cardTop = SpeakLevelRowBaker.TopOf(card);
            Must(cardTop > anchorBottom - Eps, "새 카드가 앵커 카드 위에 있음");
            foreach (var sibling in cards)
            {
                if (sibling == card || sibling == anchorCard) continue;
                Must(!(SpeakLevelRowBaker.TopOf(sibling) > anchorBottom + Eps
                       && SpeakLevelRowBaker.TopOf(sibling) < cardTop - Eps),
                    $"앵커와 새 카드 사이에 다른 카드가 있음: {sibling.name}");
            }
            // 겹침 없음 — 카드 쌍의 [top, bottom] 구간 비교
            for (int i = 1; i < cards.Count; i++)
                Must(SpeakLevelRowBaker.TopOf(cards[i]) >= SpeakLevelRowBaker.BottomOf(cards[i - 1]) - Eps,
                    $"카드가 겹침: {cards[i - 1].name} ↔ {cards[i].name}");
            Must(content.sizeDelta.y + Eps >= SpeakLevelRowBaker.BottomOf(card), "콘텐츠 높이가 새 카드보다 짧음");
            Must(content.sizeDelta.y + Eps >= cards.Max(SpeakLevelRowBaker.BottomOf), "콘텐츠 높이가 밀린 카드보다 짧음");
        }
    }
}
