// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(캐릭터 앱 C2 — 11탭·카드 옮기기, 스펙 2026-10-16 character-app-ui §2-5) 뒤 재실행 금지 — 새 이름을 옛 글자·옛 구조로 되돌린다
//    (옛 탭 번호·없어진 Sound·Password·Reset 페이지·옛 글자를 전제로 한다). 꼭 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다(실패하면 씬을 되돌릴 것).
// Editor/WindowScaleRowBaker.cs
// MainScene 설정창 기타 탭에 '창 배율' 카드(드롭다운 행 1개, DropdownManager.dropdowns[21] — 보고서 C15)를 굽는 증분 베이커.
// '언어 (Language)' 카드(LanguageRowBaker)를 복제해 바로 뒤에 끼우고(탭 본문은 세로 레이아웃이라 형제 순서 = 화면 순서, 순서 정본 SettingsWordingBaker.EtcAddedOrder),
// 머리·행 라벨을 바꾸고 옵션·영속 이벤트를 비운다. 옵션(100%·125%·150%)과 배선은 런타임(SettingsBindingInstaller.InstallWindowScaleBinding) — 씬에는 옵션을 굽지 않는다.
// 메뉴 Tools/OpenMascotAI/Bake Window Scale Row 또는 -executeMethod OpenMascotAI.EditorTools.WindowScaleRowBaker.Bake(저장)·Verify(저장 없이 검사)·
// VerifyWithNeighbors(기타 탭을 함께 굽는 베이커들의 검사까지)·Dump(구조 로그). 멱등(있으면 재사용해 값만 맞춘다). 씬만 저장한다 — 동적 폰트 아틀라스
// (Assets/Fonts, git 제외 사용자 파일)를 저장하지 않으려고 AssetDatabase.SaveAssets는 부르지 않는다.
// EN: Incremental scene baker for the Etc-tab "window scale" card (dropdowns[21], report C15): clones the Language card, inserts it right after
//     it, relabels it and clears baked options/persistent events. Options and wiring are runtime. Bake saves the scene only; Verify checks.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Linq;
using System.Text;
using OpenMascotAI.GUI;
using OpenMascotAI.GUI.Widgets;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>기타 탭 '창 배율' 드롭다운 카드(C15) 베이크(증분·멱등) + 저장 없는 검증 + 구조 덤프.</summary>
    public static class WindowScaleRowBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        /// <summary>기타 탭 본문.</summary>
        const string EtcContentPath = "GUI/TotalCanvas/SettingPanel/ContentArea/Etc/Viewport/Content";
        /// <summary>구워지는 카드 이름 — SettingsWordingBaker.EtcAddedOrder의 마지막 카드.</summary>
        public const string CardName = "WindowScaleCard";
        /// <summary>카드 머리(번역 키).</summary>
        public const string HeaderText = "창 배율";   // loc-key
        /// <summary>행 라벨(번역 키) — 무엇이 커지는지(캐릭터·말풍선은 그대로).</summary>
        public const string RowLabelText = "설정·로그·매핑 창과 우클릭 메뉴";   // loc-key
        /// <summary>복제 원본 카드(언어) — 이 카드 바로 뒤에 끼운다.</summary>
        const string SourceCardName = LanguageRowBaker.CardName;
        /// <summary>DropdownManager.dropdowns 자리 — UISettingEnums.DropDownEnum.WindowScale.</summary>
        const int DropdownIndex = (int)UISettingEnums.DropDownEnum.WindowScale;
        /// <summary>원본(언어) 드롭다운 자리 — 훼손 검사용.</summary>
        const int LanguageDropdownIndex = (int)UISettingEnums.DropDownEnum.UiLanguage;
        /// <summary>복제 행 안 오브젝트 이름 접두(언어 카드 → 창 배율 카드).</summary>
        const string SourcePrefix = "UiLanguage", TargetPrefix = "WindowScale";

        // ── 행 치수(px) — 카드 안 행 폭 686(카드 710 − 좌우 여백 12). 선택지가 "150%"처럼 짧아 드롭다운을 좁히고 라벨을 넓힌다
        //    (언어 행은 라벨 200 + 드롭다운 446 — 그대로 두면 라벨 "설정·로그·매핑 창과 우클릭 메뉴"가 줄바꿈되고 영어는 넘친다).
        const float RowWidth = 686f, LabelLeft = 16f, RightInset = 16f, Gap = 8f;
        /// <summary>드롭다운 폭.</summary>
        public const float DropdownWidth = 200f;
        /// <summary>라벨 폭 = 행 폭 − 왼쪽 여백 − 드롭다운 − 간격 − 오른쪽 여백(446).</summary>
        public const float LabelWidth = RowWidth - LabelLeft - DropdownWidth - Gap - RightInset;

        /// <summary>카드를 굽고 SelfCheck 뒤 씬을 저장한다. 원본·대상 경로가 없으면 예외(저장하지 않는다).</summary>
        [MenuItem("Tools/OpenMascotAI/Bake Window Scale Row")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var etc = FindInScene(scene, EtcContentPath) ?? throw new Exception(EtcContentPath + " 없음");
            var dm = Object.FindFirstObjectByType<DropdownManager>(FindObjectsInactive.Include) ?? throw new Exception("DropdownManager 없음");
            var src = etc.Find(SourceCardName) as RectTransform ?? throw new Exception(SourceCardName + " 없음 — LanguageRowBaker 먼저");

            var card = etc.Find(CardName) as RectTransform;
            if (card == null)
            {
                var go = Object.Instantiate(src.gameObject, etc);
                go.name = CardName;
                TargetMonitorRowBaker.UnpackIfInstance(go);
                card = (RectTransform)go.transform;
                foreach (var t in card.GetComponentsInChildren<Transform>(true))
                    if (t.name.StartsWith(SourcePrefix, StringComparison.Ordinal))
                        t.name = TargetPrefix + t.name.Substring(SourcePrefix.Length);
            }
            card.SetSiblingIndex(src.GetSiblingIndex() + 1);   // 언어 바로 뒤(EtcAddedOrder의 끝)
            MarkChanged(etc);

            SetText(card.Find("CardHeader"), HeaderText);
            var dd = card.GetComponentInChildren<TMP_Dropdown>(true) ?? throw new Exception(CardName + "에 드롭다운 없음");
            var row = TargetMonitorRowBaker.CardChildOf(card, dd.transform);
            var label = TargetMonitorRowBaker.RowLabelOf(row, dd) as RectTransform ?? throw new Exception("행 라벨 RectTransform 없음");
            SetText(label, RowLabelText);
            PlaceRow(label, (RectTransform)dd.transform);
            dd.ClearOptions();
            dd.RefreshShownValue();
            MarkChanged(dd);
            TargetMonitorRowBaker.ClearPersistentCalls(card);
            TargetMonitorRowBaker.SetListElement(dm, "dropdowns", DropdownIndex, dd);

            SelfCheck(etc, dm);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            Debug.Log("[WindowScaleRowBaker] OK — " + TargetMonitorRowBaker.PathOf(card) + "\n" + DumpCard(card, dd) + "\n" + DumpOrder(etc));
        }

        /// <summary>검증만(씬 저장 없음).</summary>
        [MenuItem("Tools/OpenMascotAI/Verify Window Scale Row")]
        public static void Verify()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var etc = FindInScene(scene, EtcContentPath) ?? throw new Exception(EtcContentPath + " 없음");
            var dm = Object.FindFirstObjectByType<DropdownManager>(FindObjectsInactive.Include) ?? throw new Exception("DropdownManager 없음");
            SelfCheck(etc, dm);
            Debug.Log("[WindowScaleRowBaker] VERIFY OK\n" + DumpOrder(etc));
        }

        /// <summary>이 베이커와 기타 탭을 함께 굽는 베이커들(카드 순서 SettingsWordingBaker, K9 카드 QuietHotkeyUiBaker, 하루 첫 인사 ServerFeatureUiBaker)의 저장 없는 검증을 한 번에.</summary>
        public static void VerifyWithNeighbors()
        {
            Verify();
            SettingsWordingBaker.Verify();
            QuietHotkeyUiBaker.Verify();
            ServerFeatureUiBaker.Verify();
            Debug.Log("[WindowScaleRowBaker] VERIFY WITH NEIGHBORS OK");
        }

        /// <summary>구조 덤프(저장 없음) — 원본(언어) 카드와 구운 카드의 행 배치·글자 크기·기타 탭 카드 순서.</summary>
        public static void Dump()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var etc = FindInScene(scene, EtcContentPath) ?? throw new Exception(EtcContentPath + " 없음");
            var sb = new StringBuilder();
            foreach (var name in new[] { SourceCardName, CardName })
            {
                var card = etc.Find(name) as RectTransform;
                if (card == null) { sb.AppendLine(name + ": (없음)"); continue; }
                var dd = card.GetComponentInChildren<TMP_Dropdown>(true);
                sb.AppendLine(DumpCard(card, dd));
            }
            var vlg = etc.GetComponent<VerticalLayoutGroup>();
            sb.AppendLine("Etc content VLG=" + (vlg != null) + " size=" + ((RectTransform)etc).sizeDelta);
            sb.AppendLine(DumpOrder(etc));
            Debug.Log("[WindowScaleRowBaker] DUMP\n" + sb);
        }

        /// <summary>
        /// 라벨(왼쪽, 폭 LabelWidth)·드롭다운(오른쪽 끝, 폭 DropdownWidth) 배치 — 라벨은 왼쪽 앵커(가로 고정), 드롭다운은 언어 행처럼 가로 늘림 앵커라
        /// 행 폭 기준으로 왼쪽 끝 좌표를 맞춘다(anchoredPosition = 왼쪽 끝 + sizeDelta × pivot). 세로는 그대로.
        /// </summary>
        static void PlaceRow(RectTransform label, RectTransform dropdown)
        {
            label.sizeDelta = new Vector2(LabelWidth, label.sizeDelta.y);
            label.anchoredPosition = new Vector2(LabelLeft + LabelWidth * label.pivot.x, label.anchoredPosition.y);
            MarkChanged(label);
            float left = RowWidth - RightInset - DropdownWidth;
            if (Mathf.Approximately(dropdown.anchorMin.x, 0f) && Mathf.Approximately(dropdown.anchorMax.x, 1f))
            {
                var sx = DropdownWidth - RowWidth;   // 늘림 앵커: 폭 = 행 폭 + sizeDelta.x
                dropdown.sizeDelta = new Vector2(sx, dropdown.sizeDelta.y);
                dropdown.anchoredPosition = new Vector2(left + sx * dropdown.pivot.x, dropdown.anchoredPosition.y);
            }
            else throw new Exception("드롭다운 앵커가 언어 행과 다름(가로 늘림 아님) — 배치 규약 확인 필요");
            MarkChanged(dropdown);
        }

        /// <summary>행 안 라벨·드롭다운의 실제 가로 구간(행 기준 px, 왼쪽 끝·오른쪽 끝) — SelfCheck용.</summary>
        static (float left, float right) Span(RectTransform rt)
        {
            float parentW = RowWidth;
            float left = rt.anchorMin.x * parentW + rt.anchoredPosition.x - rt.sizeDelta.x * rt.pivot.x;
            float width = (rt.anchorMax.x - rt.anchorMin.x) * parentW + rt.sizeDelta.x;
            return (left, left + width);
        }

        // ── 검증 ────────────────────────────────────────────────────────────

        /// <summary>
        /// 베이크 결과 검증 — 카드가 기타 탭 본문의 언어 카드 바로 뒤에 있고, 머리·라벨 문구가 맞고, dropdowns[21]이 이 카드의 드롭다운이며 dropdowns[20](언어)은 그대로,
        /// 씬에 옵션이 구워지지 않았고, 영속 onValueChanged가 없고, 글자 크기가 원본 카드와 같다(토큰 — SceneFontScaleTests). 어긋나면 예외.
        /// </summary>
        static void SelfCheck(Transform etc, DropdownManager dm)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            var card = etc.Find(CardName) as RectTransform;
            Must(card != null, CardName + " 없음");
            var src = etc.Find(SourceCardName);
            Must(src != null, SourceCardName + " 없음");
            Must(card.GetSiblingIndex() == src.GetSiblingIndex() + 1, "언어 카드 바로 뒤가 아님");
            Must(TextOf(card.Find("CardHeader")) == HeaderText, "카드 머리 문구");
            var dd = card.GetComponentInChildren<TMP_Dropdown>(true);
            Must(dd != null, "드롭다운 없음");
            var row = TargetMonitorRowBaker.CardChildOf(card, dd.transform);
            Must(TextOf(TargetMonitorRowBaker.RowLabelOf(row, dd)) == RowLabelText, "행 라벨 문구");
            var (labelLeft, labelRight) = Span((RectTransform)TargetMonitorRowBaker.RowLabelOf(row, dd));
            var (ddLeft, ddRight) = Span((RectTransform)dd.transform);
            Must(Mathf.Abs(labelLeft - LabelLeft) < 0.5f && Mathf.Abs(labelRight - (LabelLeft + LabelWidth)) < 0.5f, $"라벨 구간 {labelLeft}~{labelRight}");
            Must(Mathf.Abs(ddRight - (RowWidth - RightInset)) < 0.5f && Mathf.Abs(ddRight - ddLeft - DropdownWidth) < 0.5f, $"드롭다운 구간 {ddLeft}~{ddRight}");
            Must(ddLeft >= labelRight, "라벨과 드롭다운이 겹침");
            var list = new SerializedObject(dm).FindProperty("dropdowns");
            Must(list.arraySize >= DropdownIndex + 1, $"dropdowns 길이 {list.arraySize} (기대 ≥ {DropdownIndex + 1})");
            Must(list.GetArrayElementAtIndex(DropdownIndex).objectReferenceValue == dd, $"dropdowns[{DropdownIndex}]이 이 카드의 드롭다운이 아님");
            var lang = list.GetArrayElementAtIndex(LanguageDropdownIndex).objectReferenceValue as TMP_Dropdown;
            Must(lang != null && lang != dd && lang.transform.IsChildOf(src), $"언어 dropdowns[{LanguageDropdownIndex}] 훼손");
            Must(dd.options.Count == 0, "씬에 옵션이 구워짐(옵션은 런타임)");
            Must(new SerializedObject(dd).FindProperty("m_OnValueChanged.m_PersistentCalls.m_Calls").arraySize == 0, "영속 onValueChanged 잔존");
            Must(card.GetComponentsInChildren<Transform>(true).All(t => !t.name.StartsWith(SourcePrefix, StringComparison.Ordinal)), "언어 카드 이름이 남은 오브젝트가 있음");
            var srcSizes = src.GetComponentsInChildren<TMP_Text>(true).Select(t => t.fontSize).OrderBy(x => x).ToArray();
            var sizes = card.GetComponentsInChildren<TMP_Text>(true).Select(t => t.fontSize).OrderBy(x => x).ToArray();
            Must(srcSizes.SequenceEqual(sizes), "글자 크기가 원본 카드와 다름");
            Must(card.gameObject.activeSelf, "카드가 꺼져 있음");
        }

        // ── 덤프·유틸 ─────────────────────────────────────────────────────────

        /// <summary>카드 한 장의 크기·행·라벨·드롭다운 배치.</summary>
        static string DumpCard(RectTransform card, TMP_Dropdown dd)
        {
            var sb = new StringBuilder();
            sb.Append(card.name).Append(" size=").Append(card.sizeDelta).Append(" sibling=").Append(card.GetSiblingIndex()).AppendLine();
            foreach (RectTransform child in card)
            {
                sb.Append("  ").Append(child.name).Append(" pos=").Append(child.anchoredPosition).Append(" size=").Append(child.sizeDelta);
                var tmp = child.GetComponent<TMP_Text>();
                if (tmp != null) sb.Append(" text='").Append(tmp.text).Append("' font=").Append(tmp.fontSize);
                sb.AppendLine();
                foreach (RectTransform g in child)
                {
                    sb.Append("    ").Append(g.name).Append(" pos=").Append(g.anchoredPosition).Append(" size=").Append(g.sizeDelta)
                      .Append(" anchor=").Append(g.anchorMin).Append("-").Append(g.anchorMax);
                    var t2 = g.GetComponent<TMP_Text>();
                    if (t2 != null) sb.Append(" text='").Append(t2.text).Append("' font=").Append(t2.fontSize).Append(" wrap=").Append(t2.textWrappingMode);
                    if (g.GetComponent<TMP_Dropdown>() != null) sb.Append(" [dropdown]");
                    sb.AppendLine();
                }
            }
            if (dd != null) sb.Append("  dropdown=").Append(TargetMonitorRowBaker.PathOf(dd.transform)).Append(" options=").Append(dd.options.Count);
            return sb.ToString();
        }

        /// <summary>기타 탭 본문 카드 순서(형제 순서 = 화면 순서).</summary>
        static string DumpOrder(Transform etc)
        {
            var sb = new StringBuilder();
            foreach (Transform c in etc) sb.Append(c.GetSiblingIndex()).Append(": ").Append(c.name).Append(c.gameObject.activeSelf ? "" : " (off)").AppendLine();
            return sb.ToString();
        }

        /// <summary>t의 TMP 문구를 바꾸고 dirty로 표시한다(없으면 예외).</summary>
        static void SetText(Transform t, string text)
        {
            TargetMonitorRowBaker.SetText(t, text);
            MarkChanged(t.GetComponent<TMP_Text>());
        }

        /// <summary>t의 TMP 문구(없으면 null).</summary>
        static string TextOf(Transform t)
        {
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            return tmp != null ? tmp.text : null;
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
            if (c == null) return;
            EditorUtility.SetDirty(c);
            if (PrefabUtility.IsPartOfPrefabInstance(c))
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }
    }
}
