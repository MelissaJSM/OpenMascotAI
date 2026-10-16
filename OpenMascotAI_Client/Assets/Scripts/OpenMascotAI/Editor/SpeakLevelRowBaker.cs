// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// ⚠️ 2026-10-07 설정 탭 재정리(SettingsLayoutBaker) 뒤에는 돌리지 말 것 — 이 베이커가 만들던 카드는 합쳐지거나 자리가 바뀌었고, 다시 돌리면 그 카드를 지우고
//    새로 만들며 합친 행이 사라진다. 꼭 돌렸다면 SettingsLayoutBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것). 보관용.
// Editor/SpeakLevelRowBaker.cs
// MainScene 설정창 기타 탭에 '발화 적극성' 드롭다운 카드(SpeakLevelCard)를 굽고 DropdownManager.dropdowns[18]에 등록하는 베이커.
// 메뉴 Tools/OpenMascotAI/Bake Speak Level Row 또는 -executeMethod ...SpeakLevelRowBaker.Bake. 멱등(기존 카드 제거·되밀기 후 재삽입).
// 기타 탭 콘텐츠는 절대 배치라 여기의 TopOf/BottomOf/ShiftDown/RefitContent 좌표 유틸을 RealTalkLookupRowBaker도 빌려 쓴다.
// EN: Scene baker for the Etc tab's "speak level" dropdown card: clones the RealtimePixel card, drops its
//     scrollbar row, inserts it right below the source card (pushing later siblings down) and registers
//     dropdowns[18]. Idempotent; also hosts the absolute-layout helpers shared with RealTalkLookupRowBaker.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Linq;
using System.Text;
using OpenMascotAI.GUI;
using OpenMascotAI.Settings;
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
    /// 설정창 '발화 적극성' 드롭다운 카드 베이크(1회, 멱등). 기타 탭의 RealtimePixel 카드
    /// (CardHeader + 드롭다운 + 스크롤바)를 같은 콘텐츠 안에 복제해 스크롤바를 떼고 헤더·라벨을 바꾼 뒤
    /// **원본(실시간 대화 설정) 카드 바로 아래**에 끼워 넣고(아래 형제는 그만큼 밀어 내림)
    /// DropdownManager.dropdowns[18]에 등록한다(스펙 2026-09-08 speak-level §4).
    /// 옵션(조용히/보통/적극적/말 안 함)은 여기서 굽고, 값 배선은 런타임(SettingsBindingInstaller).
    /// 복제·배치 유틸은 TargetMonitorRowBaker의 internal 헬퍼를 그대로 쓴다.
    /// </summary>
    public static class SpeakLevelRowBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        /// <summary>구워지는 카드 오브젝트 이름 — RealTalkLookupRowBaker가 이 카드를 앵커로 쓴다.</summary>
        public const string CardName = "SpeakLevelCard";
        const string HeaderText = "발화 적극성";
        const string RowLabelText = "말 거는 정도";
        static readonly string[] Options = { "조용히", "보통", "적극적", "말 안 함" };
        const int SrcDropdownIndex = 11;      // UISettingEnums.DropDownEnum.RealtimePixel
        const int TargetMonitorIndex = 17;    // UISettingEnums.DropDownEnum.TargetMonitor
        const int DropdownIndex = 18;         // UISettingEnums.DropDownEnum.SpeakLevel
        const float CardGap = 16f;
        const float BottomPad = 16f;
        /// <summary>배치 판정 여유(px) — 부동소수 오차·수동 편집 미세 오차 흡수.</summary>
        const float Eps = 0.5f;

        /// <summary>
        /// MainScene을 열어 카드를 (재)삽입하고 옵션을 굽고 dropdowns[18]에 등록한 뒤 SelfCheck를 거쳐 저장한다.
        /// 원본 dropdowns[11](RealtimePixel) 카드가 없으면 예외로 중단.
        /// </summary>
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

            // 멱등 — 기존 산출물 제거 후 그 아래 형제를 같은 양만큼 되밀어 올리고 콘텐츠 높이 되감기.
            // (재실행마다 카드가 한 칸씩 아래로 밀려나거나 빈 틈이 남는 것을 막는다.)
            var old = content.Find(CardName) as RectTransform;
            if (old != null)
            {
                float oldShift = old.sizeDelta.y + CardGap;
                float pushLine = TopOf(old) - CardGap;   // 삽입 때 밀기 기준선(= 원본 카드 bottom)과 동일
                foreach (RectTransform sibling in content)
                {
                    if (sibling == old) continue;
                    if (TopOf(sibling) > pushLine - Eps) ShiftDown(sibling, -oldShift);
                }
                Object.DestroyImmediate(old.gameObject);
                RefitContent(content, shrink: true);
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

            // 3) 원본(실시간 대화 설정) 바로 아래에 끼워 넣기 — 그보다 아래 형제는 카드 높이 + 간격만큼 밀어 내림
            float srcBottom = BottomOf(srcCard);
            float shift = newHeight + CardGap;
            foreach (RectTransform sibling in content)
            {
                if (sibling == card || sibling == srcCard) continue;
                if (TopOf(sibling) > srcBottom - Eps) ShiftDown(sibling, shift);
            }
            SetTop(card, srcCard.anchoredPosition.x, srcBottom + CardGap);

            // 4) 콘텐츠 높이 확장 — 밀린 뒤의 최하단 기준
            RefitContent(content, shrink: false);

            // 5) 드롭다운 정규화 + 옵션(인덱스 = 저장값, SpeakLevelModel과 순서 일치)
            SettingRowLayoutBaker.Normalize(dd);
            dd.ClearOptions();
            foreach (var o in Options) dd.options.Add(new TMP_Dropdown.OptionData(o));
            dd.value = SpeakLevelModel.Default;
            dd.RefreshShownValue();

            // 6) dropdowns[18] 등록
            TargetMonitorRowBaker.SetListElement(dm, "dropdowns", DropdownIndex, dd);

            // 7) 검증 → 저장
            Debug.Log("[SpeakLevelRowBaker] 기타 탭 카드 순서\n" + DumpOrder(content));
            SelfCheck(dm, content, srcCard, card, dd);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[SpeakLevelRowBaker] OK — " + TargetMonitorRowBaker.PathOf(card));
        }

        // ── 배치 유틸 (콘텐츠 상단 기준 양수 px, 아래로 갈수록 커진다) ──────────────
        /// <summary>자식 r의 아래 변 위치(콘텐츠 상단 기준 양수 px). Unity 앵커 y는 위가 양수라 부호를 뒤집는다.</summary>
        internal static float BottomOf(RectTransform r) => -(r.anchoredPosition.y - r.sizeDelta.y * r.pivot.y);
        /// <summary>자식 r의 위 변 위치(콘텐츠 상단 기준 양수 px).</summary>
        internal static float TopOf(RectTransform r) => BottomOf(r) - r.sizeDelta.y;
        /// <summary>콘텐츠 직속 자식 중 카드(설정 항목 상자) — 섹션 라벨(*Title)과 구분.</summary>
        internal static bool IsCard(RectTransform r) => r.Find("CardHeader") != null;

        /// <summary>r을 delta px만큼 아래로 옮긴다(음수면 위로). 프리팹 인스턴스면 오버라이드로 기록.</summary>
        internal static void ShiftDown(RectTransform r, float delta)
        {
            r.anchoredPosition = new Vector2(r.anchoredPosition.x, r.anchoredPosition.y - delta);
            TargetMonitorRowBaker.MarkChanged(r);
        }

        /// <summary>r의 위 변이 콘텐츠 상단에서 top px 아래에 오도록 anchoredPosition을 놓는다(피벗 보정 포함).</summary>
        internal static void SetTop(RectTransform r, float x, float top)
            => r.anchoredPosition = new Vector2(x, -(top + r.sizeDelta.y * (1f - r.pivot.y)));

        /// <summary>콘텐츠 높이를 자식 최하단 + 여백에 맞춘다(shrink=false면 확장만).</summary>
        internal static void RefitContent(RectTransform content, bool shrink)
        {
            float fit = 0f;
            foreach (RectTransform child in content)
                if (BottomOf(child) > fit) fit = BottomOf(child);
            if (fit <= 0f) return;
            float needed = fit + BottomPad;
            if (shrink ? content.sizeDelta.y > needed : content.sizeDelta.y < needed)
            {
                content.sizeDelta = new Vector2(content.sizeDelta.x, needed);
                TargetMonitorRowBaker.MarkChanged(content);
            }
        }

        /// <summary>로그용 — 콘텐츠 자식을 위에서 아래 순으로 [top ~ bottom 이름 [헤더]] 형식으로 나열한다.</summary>
        internal static string DumpOrder(RectTransform content)
        {
            var sb = new StringBuilder();
            foreach (var c in content.Cast<RectTransform>().OrderBy(TopOf))
            {
                var header = c.Find("CardHeader");
                var tmp = header != null ? header.GetComponent<TMP_Text>() : null;
                sb.AppendLine($"  {TopOf(c),8:F1} ~ {BottomOf(c),8:F1}  {c.name}" +
                              (tmp != null ? $"  [{tmp.text}]" : ""));
            }
            sb.AppendLine($"  콘텐츠 높이 {content.sizeDelta.y:F1}");
            return sb.ToString();
        }

        /// <summary>
        /// 저장 전 자가 검증 — dropdowns 등록·원본 보존, 헤더/라벨 문구, 스크롤바 행 제거, 카드 높이, 영속 이벤트 부재,
        /// 옵션 4개, 원본 바로 아래 배치·카드 겹침 없음·콘텐츠 높이. 어긋나면 예외.
        /// </summary>
        static void SelfCheck(DropdownManager dm, RectTransform content, RectTransform srcCard,
            RectTransform card, TMP_Dropdown dd)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            var so = new SerializedObject(dm);
            var list = so.FindProperty("dropdowns");
            Must(list.arraySize >= DropdownIndex + 1, $"dropdowns 길이 {list.arraySize} (기대 ≥ {DropdownIndex + 1})");
            Must(list.GetArrayElementAtIndex(DropdownIndex).objectReferenceValue == dd, "dropdowns[18]이 새 드롭다운이 아님");
            Must(list.GetArrayElementAtIndex(SrcDropdownIndex).objectReferenceValue != null, "원본 dropdowns[11]이 사라짐");
            Must(list.GetArrayElementAtIndex(TargetMonitorIndex).objectReferenceValue != null,
                $"dropdowns[{TargetMonitorIndex}](TargetMonitor)이 사라짐");
            Must(card.parent == content, "카드가 기타 탭 콘텐츠에 있지 않음");
            Must(card.Find("CardHeader").GetComponent<TMP_Text>().text == HeaderText, "카드 헤더 텍스트");
            var ddRow = TargetMonitorRowBaker.CardChildOf(card, dd.transform);
            Must(TargetMonitorRowBaker.RowLabelOf(ddRow, dd).GetComponent<TMP_Text>().text == RowLabelText, "행 라벨 텍스트");
            Must(card.GetComponentsInChildren<Scrollbar>(true).All(s => s.transform.IsChildOf(ddRow)), "스크롤바 행이 남아 있음");
            Must(card.sizeDelta.y >= TargetMonitorRowBaker.LowestChildBottom(card), "자식이 카드 높이를 벗어남");
            Must(new SerializedObject(dd).FindProperty("m_OnValueChanged.m_PersistentCalls.m_Calls").arraySize == 0, "영속 onValueChanged 잔존");
            Must(dd.options.Count == Options.Length && dd.options[0].text == Options[0]
                 && dd.options[2].text == Options[2] && dd.options[3].text == Options[3],
                $"옵션 {Options.Length}개(말 안 함 포함)");
            var srcRow = dm.Dropdowns[SrcDropdownIndex].transform.parent;
            var srcCardCheck = (RectTransform)srcRow.parent;
            Must(srcCardCheck.GetComponentsInChildren<Scrollbar>(true).Any(s => !s.transform.IsChildOf(srcRow)),
                "원본 카드의 스크롤바 행이 사라짐");

            // 배치 — 원본(실시간 대화 설정) '바로 아래'.
            // 콘텐츠에는 카드가 아닌 섹션 라벨(*Title)도 있고 이들은 카드 상단과 겹치도록
            // 배치돼 있다 — 순서·겹침 판정은 카드(CardHeader 보유)만 대상으로 한다.
            var cards = content.Cast<RectTransform>().Where(IsCard).OrderBy(TopOf).ToList();
            float srcBottom = BottomOf(srcCard), cardTop = TopOf(card);
            Must(cardTop > srcBottom - Eps, "새 카드가 원본 카드 위에 있음");
            foreach (var sibling in cards)
            {
                if (sibling == card || sibling == srcCard) continue;
                Must(!(TopOf(sibling) > srcBottom + Eps && TopOf(sibling) < cardTop - Eps),
                    $"원본과 새 카드 사이에 다른 카드가 있음: {sibling.name}");
            }
            // 겹침 없음 — 카드 쌍의 [top, bottom] 구간 비교
            for (int i = 1; i < cards.Count; i++)
                Must(TopOf(cards[i]) >= BottomOf(cards[i - 1]) - Eps,
                    $"카드가 겹침: {cards[i - 1].name} ↔ {cards[i].name}");
            Must(content.sizeDelta.y + Eps >= BottomOf(card), "콘텐츠 높이가 새 카드보다 짧음");
            Must(content.sizeDelta.y + Eps >= cards.Max(BottomOf), "콘텐츠 높이가 밀린 카드보다 짧음");
        }
    }
}
