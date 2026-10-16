// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
//    새로 만들며 합친 행이 사라진다. 꼭 돌렸다면 SettingsLayoutBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것). 보관용.
// Editor/CaptureMonitorRowBaker.cs
// 설정창 기타 탭 "실시간 대화 설정" 카드에 '캡처 디스플레이' 드롭다운 행(DropdownManager.dropdowns[19])을 굽는 에디터 베이커.
// 분석 해상도 행을 복제해 카드 맨 아래에 붙이고 카드·콘텐츠 높이를 늘린다. 옵션·배선은 런타임(SettingsBindingInstaller).
// 실행: 메뉴 Tools/OpenMascotAI/Bake Capture Monitor Row 또는 -executeMethod OpenMascotAI.EditorTools.CaptureMonitorRowBaker.Bake. 멱등(기존 행 제거 후 재생성).
// 좌표·리스트 헬퍼는 TargetMonitorRowBaker·SpeakLevelRowBaker의 것을 빌려 쓴다.
// EN: Editor baker that adds the "capture display" dropdown row (dropdowns[19]) to the real-talk settings card in the
//     Etc tab by cloning the analysis-resolution row; options and wiring are runtime. Menu item or -executeMethod
//     ...CaptureMonitorRowBaker.Bake; idempotent (removes the old row, rewinds card height, rebuilds).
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
    /// 설정창 '캡처 디스플레이' 드롭다운 행 베이크(1회, 멱등) — 스펙 2026-09-13 realtalk-capture-monitor §4-4.
    /// 기타 탭 실시간 대화 설정 카드(분석 해상도 드롭다운 행 + 최소 전송 간격 스크롤바 행) **안에서**
    /// 분석 해상도 행을 복제해 최소 전송 간격 행 아래에 같은 행 간격으로 붙이고, 카드가 늘어난 만큼
    /// 아래 형제(발화 적극성 카드 등)를 밀어 내린 뒤 DropdownManager.dropdowns[19]에 등록한다.
    /// 옵션(모니터 목록)·onValueChanged 배선은 런타임(SettingsBindingInstaller) — 여기선 자리표시 1개만.
    /// </summary>
    public static class CaptureMonitorRowBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        /// <summary>구워지는 행 오브젝트 이름 — 재실행 시 이 이름으로 찾아 지우고, 런타임 SettingsBindingInstaller가 dropdowns[19]를 고를 때 같은 이름을 쓴다.</summary>
        public const string RowName = "CaptureMonitor";
        const string RowLabelText = "캡처 디스플레이";
        const string PlaceholderOption = "캐릭터가 있는 화면";   // CaptureMonitorModel.DefaultLabel
        const int SrcDropdownIndex = 11;     // UISettingEnums.DropDownEnum.RealtimePixel
        const int TargetMonitorIndex = 17;   // UISettingEnums.DropDownEnum.TargetMonitor
        const int SpeakLevelIndex = 18;      // UISettingEnums.DropDownEnum.SpeakLevel
        const int DropdownIndex = 19;        // UISettingEnums.DropDownEnum.CaptureMonitor
        /// <summary>좌표 비교 허용 오차(px) — 앵커 계산의 부동소수 잔차를 흡수한다.</summary>
        const float Eps = 0.5f;

        /// <summary>
        /// 진입점. dropdowns[11](분석 해상도) 행을 원본으로 삼아 같은 카드 안에 행을 복제·배치하고, 카드 확장과
        /// 아래 형제 밀어내기·콘텐츠 높이 재조정·드롭다운 정규화·dropdowns[19] 등록까지 한 뒤 SelfCheck 통과 시 씬을 저장한다.
        /// 재실행 시 기존 행을 지우고 카드 높이를 되감아 다시 굽는다(멱등). 실패 시 예외로 중단(저장 안 함).
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Capture Monitor Row")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var dm = Object.FindFirstObjectByType<DropdownManager>(FindObjectsInactive.Include)
                     ?? throw new Exception("DropdownManager 없음");
            var srcDd = dm.Dropdowns.Count > SrcDropdownIndex ? dm.Dropdowns[SrcDropdownIndex] : null;
            if (srcDd == null) throw new Exception($"dropdowns[{SrcDropdownIndex}](RealtimePixel) 없음");
            var srcRow = (RectTransform)srcDd.transform.parent;
            var card = (RectTransform)srcRow.parent;
            if (card.Find("CardHeader") == null)
                throw new Exception("원본이 카드 구조가 아님: " + TargetMonitorRowBaker.PathOf(card));
            var content = (RectTransform)card.parent;

            // 멱등 — 기존 행 제거, 카드 높이·아래 형제 되감기
            var old = card.Find(RowName) as RectTransform;
            if (old != null)
            {
                float pad = card.sizeDelta.y - SpeakLevelRowBaker.BottomOf(old);
                Object.DestroyImmediate(old.gameObject);
                ResizeCardKeepingTop(card, content, TargetMonitorRowBaker.LowestChildBottom(card) + pad);
                SpeakLevelRowBaker.RefitContent(content, shrink: true);
            }

            // 1) 기준 행 — 최소 전송 간격(드롭다운 행 밖 스크롤바가 속한 카드 직계 자식)
            var barScroll = card.GetComponentsInChildren<Scrollbar>(true).FirstOrDefault(s => !s.transform.IsChildOf(srcRow))
                            ?? throw new Exception("카드에 최소 전송 간격 행 없음(구조 변화?)");
            var barRow = (RectTransform)TargetMonitorRowBaker.CardChildOf(card, barScroll.transform);
            float lowest = TargetMonitorRowBaker.LowestChildBottom(card);
            if (Mathf.Abs(SpeakLevelRowBaker.BottomOf(barRow) - lowest) > Eps)
                throw new Exception("최소 전송 간격 행이 카드 맨 아래가 아님 — 배치 규약 확인 필요");
            float spacing = Mathf.Max(0f, SpeakLevelRowBaker.TopOf(barRow) - SpeakLevelRowBaker.BottomOf(srcRow));
            float cardPad = card.sizeDelta.y - lowest;

            // 2) 행 복제 → 이름·라벨 교체 → 영속 이벤트 제거
            var row = (RectTransform)Object.Instantiate(srcRow.gameObject, card).transform;
            TargetMonitorRowBaker.UnpackIfInstance(row.gameObject);
            row.name = RowName;
            foreach (var t in row.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("RealtimePixel", StringComparison.Ordinal))
                    t.name = RowName + t.name.Substring("RealtimePixel".Length);
            var dd = row.GetComponentInChildren<TMP_Dropdown>(true) ?? throw new Exception("복제 행에 드롭다운 없음");
            TargetMonitorRowBaker.SetText(TargetMonitorRowBaker.RowLabelOf(row, dd), RowLabelText);
            TargetMonitorRowBaker.ClearPersistentCalls(row);

            // 3) 배치 — 최소 전송 간격 행 아래, 같은 행 간격
            SpeakLevelRowBaker.SetTop(row, srcRow.anchoredPosition.x, SpeakLevelRowBaker.BottomOf(barRow) + spacing);

            // 4) 카드 확장(상단 고정) + 아래 형제 밀어 내림 + 콘텐츠 높이
            ResizeCardKeepingTop(card, content, TargetMonitorRowBaker.LowestChildBottom(card) + cardPad);
            SpeakLevelRowBaker.RefitContent(content, shrink: false);

            // 5) 드롭다운 정규화 + 자리표시 옵션
            SettingRowLayoutBaker.Normalize(dd);
            dd.ClearOptions();
            dd.options.Add(new TMP_Dropdown.OptionData(PlaceholderOption));
            dd.value = 0;
            dd.RefreshShownValue();

            // 6) dropdowns[19] 등록
            TargetMonitorRowBaker.SetListElement(dm, "dropdowns", DropdownIndex, dd);

            // 7) 검증 → 저장
            Debug.Log("[CaptureMonitorRowBaker] 기타 탭 카드 순서\n" + SpeakLevelRowBaker.DumpOrder(content));
            SelfCheck(dm, content, card, srcRow, barRow, row, dd);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[CaptureMonitorRowBaker] OK — " + TargetMonitorRowBaker.PathOf(row));
        }

        /// <summary>카드 높이를 바꾸되 상단은 고정하고, 원래 카드 아래에 있던 형제를 같은 양만큼 옮긴다.</summary>
        static void ResizeCardKeepingTop(RectTransform card, RectTransform content, float newHeight)
        {
            float top = SpeakLevelRowBaker.TopOf(card);
            float oldBottom = SpeakLevelRowBaker.BottomOf(card);
            float delta = newHeight - card.sizeDelta.y;
            if (Mathf.Abs(delta) < 0.01f) return;
            foreach (RectTransform sibling in content)
            {
                if (sibling == card) continue;
                if (SpeakLevelRowBaker.TopOf(sibling) > oldBottom - Eps) SpeakLevelRowBaker.ShiftDown(sibling, delta);
            }
            card.sizeDelta = new Vector2(card.sizeDelta.x, newHeight);
            SpeakLevelRowBaker.SetTop(card, card.anchoredPosition.x, top);
            TargetMonitorRowBaker.MarkChanged(card);
        }

        /// <summary>
        /// 베이크 결과 검증 — dropdowns 등록(새 19번·기존 11/17/18 보존)·행 위치(카드 안, 중복 없음, 최소 전송 간격 행 아래)·
        /// 라벨·영속 이벤트 제거·자리표시 옵션·원본 행 무손상·기타 탭 카드끼리 겹침 없음·콘텐츠 높이. 실패 시 예외.
        /// </summary>
        static void SelfCheck(DropdownManager dm, RectTransform content, RectTransform card, RectTransform srcRow,
            RectTransform barRow, RectTransform row, TMP_Dropdown dd)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            var list = new SerializedObject(dm).FindProperty("dropdowns");
            Must(list.arraySize >= DropdownIndex + 1, $"dropdowns 길이 {list.arraySize} (기대 ≥ {DropdownIndex + 1})");
            Must(list.GetArrayElementAtIndex(DropdownIndex).objectReferenceValue == dd, "dropdowns[19]가 새 드롭다운이 아님");
            foreach (int i in new[] { SrcDropdownIndex, TargetMonitorIndex, SpeakLevelIndex })
                Must(list.GetArrayElementAtIndex(i).objectReferenceValue != null, $"dropdowns[{i}]이 사라짐");
            Must(dm.Dropdowns[SrcDropdownIndex] != dd, "원본 드롭다운이 복제본으로 바뀜");
            Must(row.parent == card && card.Find(RowName) == row, "새 행이 실시간 대화 설정 카드 안에 있지 않음");
            Must(card.Cast<Transform>().Count(t => t.name == RowName) == 1, "캡처 디스플레이 행 중복");
            Must(TargetMonitorRowBaker.RowLabelOf(row, dd).GetComponent<TMP_Text>().text == RowLabelText, "행 라벨 텍스트");
            Must(SpeakLevelRowBaker.TopOf(row) >= SpeakLevelRowBaker.BottomOf(barRow) - Eps, "새 행이 최소 전송 간격 행과 겹침");
            Must(card.sizeDelta.y + Eps >= TargetMonitorRowBaker.LowestChildBottom(card), "자식이 카드 높이를 벗어남");
            Must(new SerializedObject(dd).FindProperty("m_OnValueChanged.m_PersistentCalls.m_Calls").arraySize == 0, "영속 onValueChanged 잔존");
            Must(dd.options.Count == 1 && dd.options[0].text == PlaceholderOption, "자리표시 옵션");
            Must(srcRow.GetComponentInChildren<TMP_Dropdown>(true) == dm.Dropdowns[SrcDropdownIndex], "원본 분석 해상도 행 훼손");

            var cards = content.Cast<RectTransform>().Where(SpeakLevelRowBaker.IsCard).OrderBy(SpeakLevelRowBaker.TopOf).ToList();
            for (int i = 1; i < cards.Count; i++)
                Must(SpeakLevelRowBaker.TopOf(cards[i]) >= SpeakLevelRowBaker.BottomOf(cards[i - 1]) - Eps,
                    $"카드가 겹침: {cards[i - 1].name} ↔ {cards[i].name}");
            Must(content.sizeDelta.y + Eps >= cards.Max(SpeakLevelRowBaker.BottomOf), "콘텐츠 높이가 카드보다 짧음");
        }
    }
}
