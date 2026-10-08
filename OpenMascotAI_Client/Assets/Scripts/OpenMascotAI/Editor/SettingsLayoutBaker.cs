// ──────────────────────────────────────────────────────────────────────────────
// Editor/SettingsLayoutBaker.cs
// 설정 창 카드를 SettingsLayoutSpec(스펙 2026-10-07 settings-tab-reorder §2) 순서로 다시 쌓는 베이커 — 카드 이름 부여, 행 이동(그래픽 탭의
// 입력창 표시 → 캐릭터 탭 말풍선·입력 카드 등), 없앤 행 삭제(위젯 배열 자리는 결번 null), 드롭다운 옵션 문구, 재부팅 카드 분리, 빈 카드 삭제,
// 머리글 교체, 형제 순서 정렬, SelfCheck, 저장.
// Content·카드가 VerticalLayoutGroup이라 순서는 형제 순서가 전부다(좌표 계산 없음). 멱등 — 이미 적용된 씬에 다시 돌려도 결과가 같다.
// ⚠️ 이 베이커 뒤에 옛 행 베이커(RestoreLastStateRowBaker·DailyGreetingRowBaker·SpeakLevelRowBaker·RealTalkLookupRowBaker·CaptureViewBaker 등)를
//    다시 돌리면 합쳐서 없앤 카드가 되살아난다 — 돌렸다면 이 베이커를 한 번 더 돌린다.
// 실행: 메뉴 Tools/OpenMascotAI/Bake Settings Layout 또는 배치 -executeMethod OpenMascotAI.EditorTools.SettingsLayoutBaker.Bake
// EN: Re-stacks the settings cards to SettingsLayoutSpec (rename, move rows across cards/tabs, split the reboot card, drop emptied
//     cards, retitle headers, order siblings), self-checks and saves MainScene. Idempotent.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.GUI;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Settings;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>설정 창 카드 순서·통합 베이커(스펙 2026-10-07). Bake가 진입점, SelfCheck가 저장 게이트.</summary>
    public static class SettingsLayoutBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string HeaderName = "CardHeader";

        // 이름이 "Card"로 겹치던 카드의 아이디 ← 그 카드만 가진 자식 행(서명). 이미 이름이 붙어 있으면 그대로 쓴다.
        static readonly (string page, string id, string signatureRow)[] CardSignatures =
        {
            ("Menu", "SizeCard", "L2dSize"), ("Menu", "BubbleInputCard", "BubbleText"), ("Menu", "ReactionCard", "IsMouseChaser"),
            ("Graphic", "PresetCard", "Preset"), ("Graphic", "FrameRateCard", "Vsync"), ("Graphic", "AntiAliasingCard", "Anti"),
            ("Graphic", "GraphicsEtcCard", "AnisotropicFiltering"),
            ("Monitoring", "StatusCard", "Status"), ("Monitoring", "ConnectionCard", "ServerApply"),
            ("Etc", "RealTalkCard", "RealtimePixel"), ("Etc", "EmotionAnalysisCard", "Emotion"),
        };

        // 행 이동: (행 이름, 출발 페이지, 도착 페이지, 도착 카드). 행은 출발 페이지 어느 카드에 있어도 이름으로 찾는다.
        static readonly (string row, string fromPage, string toPage, string toCard)[] RowMoves =
        {
            ("IconFade", "Graphic", "Menu", "BubbleInputCard"),
            ("IsRestoreLastState", "Etc", "Etc", "StartupCard"),
            ("IsDailyGreeting", "Etc", "Etc", "StartupCard"),
            ("SpeakLevel", "Etc", "Etc", "RealTalkCard"),
            ("IsRealTalkLookup", "Etc", "Etc", "RealTalkCard"),
            ("IsCaptureVisible", "Etc", "Etc", "RealTalkCard"),
            ("AlertNotification", "Etc", "Etc", "NotificationFilterCard"),
        };

        /// <summary>진입점 — 씬을 열어 스펙 순서로 다시 쌓고 SelfCheck를 통과하면 저장한다. 실패는 예외(저장 안 함).</summary>
        [MenuItem("Tools/OpenMascotAI/Bake Settings Layout")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var area = FindContentArea();
            var pages = SettingsLayoutSpec.PageIds.ToDictionary(p => p, p => ContentOf(area, p));
            var widgets = WidgetSnapshot.Take();
            foreach (var kv in pages) Debug.Log($"[SettingsLayoutBaker] 전 {kv.Key}: {Describe(kv.Value)}");

            // 0) 없앤 행 삭제 — 위젯 배열의 그 자리를 먼저 비우고(결번) 행(프리팹 인스턴스면 루트째)을 지운다. 재실행이면 행이 없어 건너뜀.
            var retired = RemoveRetiredRows(pages);

            // 1) 카드 아이디 부여(서명 행으로 식별)
            foreach (var (page, id, sig) in CardSignatures)
            {
                var card = CardById(pages[page], id) ?? CardWithChild(pages[page], sig)
                           ?? throw new Exception($"{page}: 카드 식별 실패 — {id}(행 {sig}). 실제: {Describe(pages[page])}");
                if (card.name != id) { card.name = id; MarkDirty(card); }
            }

            // 2) 행 이동(이미 도착 카드에 있으면 건너뜀)
            foreach (var (row, fromPage, toPage, toCard) in RowMoves)
            {
                var target = CardById(pages[toPage], toCard) ?? throw new Exception($"{toPage}: 도착 카드 없음 — {toCard}");
                var r = RowNamed(pages[fromPage], row) ?? RowNamed(pages[toPage], row)
                        ?? throw new Exception($"{fromPage}: 행 없음 — {row}");
                if (r.parent != target) { r.SetParent(target, false); MarkDirty(r); }
            }

            // 2-1) 드롭다운 옵션 문구(스펙 DropdownOptions — 인덱스가 저장값)
            foreach (var kv in SettingsLayoutSpec.DropdownOptions)
            {
                var dd = DropdownOfRow(pages, kv.Key);
                if (dd.options.Select(o => o.text).SequenceEqual(kv.Value)) continue;
                dd.options = kv.Value.Select(t => new TMP_Dropdown.OptionData(t)).ToList();
                MarkDirty(dd);
            }

            // 3) 재부팅 카드 분리 — 상태 카드를 복제해 머리글만 남기고 ForceReset 행을 옮긴다
            EnsureRebootCard(pages["Monitoring"]);

            // 3-1) 옮기면서 뜻이 모호해지는 행의 라벨 교체(스펙 RowLabels)
            foreach (var kv in SettingsLayoutSpec.RowLabels)
            {
                var row = pages.Values.Select(c => RowNamed(c, kv.Key)).FirstOrDefault(r => r != null)
                          ?? throw new Exception($"라벨을 바꿀 행 없음 — {kv.Key}");
                var label = RowLabelOf(row, kv.Value.From, kv.Value.To);
                if (label.text.Trim() != kv.Value.To) { label.text = kv.Value.To; MarkDirty(label); }
            }

            // 4) 비워진 카드 삭제 — 머리글만 남은 카드(옮긴 행의 출발지). 머리글 문구가 없어질 목록에 있어야 한다(엉뚱한 카드 삭제 방지).
            foreach (var content in pages.Values)
                foreach (var card in Cards(content).ToArray())
                {
                    if (card.Cast<Transform>().Any(c => c.name != HeaderName)) continue;
                    var header = HeaderText(card);
                    if (!SettingsLayoutSpec.RetiredHeaders.Contains(header))
                        throw new Exception($"빈 카드인데 없어질 머리글 목록에 없다: {PathOf(card)} «{header}»");
                    Object.DestroyImmediate(card.gameObject);
                }

            // 5) 머리글 교체 + 6) 행 순서 + 7) 카드 순서
            foreach (var page in SettingsLayoutSpec.PageIds)
            {
                var content = pages[page];
                var spec = SettingsLayoutSpec.CardsOf(page);
                for (int i = 0; i < spec.Count; i++)
                {
                    var card = CardById(content, spec[i].Id) ?? throw new Exception($"{page}: 카드 없음 — {spec[i].Id}");
                    if (spec[i].Header != null && HeaderText(card) != spec[i].Header)
                        SetHeader(card, spec[i].Header);
                    if (spec[i].Rows != null)
                    {
                        card.Find(HeaderName).SetSiblingIndex(0);
                        for (int r = 0; r < spec[i].Rows.Length; r++)
                        {
                            var row = card.Find(spec[i].Rows[r]) ?? throw new Exception($"{spec[i].Id}: 행 없음 — {spec[i].Rows[r]}");
                            row.SetSiblingIndex(r + 1);
                        }
                    }
                    card.SetSiblingIndex(i);
                }
                // 카드가 아닌 자식(비활성 *Title 잔재)은 카드 뒤로 — 레이아웃은 비활성을 무시하므로 보이는 변화는 없다
                int tail = spec.Count;
                foreach (var t in content.Cast<Transform>().Where(t => !IsCard(t)).ToArray())
                    t.SetSiblingIndex(tail++);
            }

            SelfCheck(pages, widgets, retired);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[SettingsLayoutBaker] OK — " + string.Join(" | ",
                SettingsLayoutSpec.PageIds.Select(p => p + ": " + string.Join(" → ", Cards(pages[p]).Select(c => c.name)))));
        }

        // ── 구조 탐색 ──────────────────────────────────────────────────────────
        /// <summary>설정 창의 ContentArea — 자식에 Menu·Etc 페이지를 둔 유일한 오브젝트.</summary>
        static Transform FindContentArea()
        {
            var hits = Resources.FindObjectsOfTypeAll<Transform>()
                .Where(t => t.name == "ContentArea" && t.gameObject.scene.IsValid() && t.Find("Menu") != null && t.Find("Etc") != null)
                .ToArray();
            if (hits.Length != 1) throw new Exception($"ContentArea 식별 실패({hits.Length}개)");
            return hits[0];
        }

        /// <summary>페이지의 카드 목록 컨테이너(Viewport/Content, VerticalLayoutGroup).</summary>
        static RectTransform ContentOf(Transform area, string page)
        {
            var content = area.Find(page + "/Viewport/Content") as RectTransform
                          ?? throw new Exception($"{page}/Viewport/Content 없음");
            if (content.GetComponent<VerticalLayoutGroup>() == null)
                throw new Exception($"{page} Content가 세로 레이아웃이 아님 — 순서=형제 순서 전제가 깨짐");
            return content;
        }

        /// <summary>카드 = CardHeader 자식을 가진 Content 직계 자식.</summary>
        static bool IsCard(Transform t) => t.Find(HeaderName) != null;
        static IEnumerable<Transform> Cards(Transform content) => content.Cast<Transform>().Where(IsCard);
        static Transform CardById(Transform content, string id) => Cards(content).FirstOrDefault(c => c.name == id);
        static Transform CardWithChild(Transform content, string rowName) => Cards(content).FirstOrDefault(c => c.Find(rowName) != null);
        /// <summary>페이지 안 어느 카드에 있든 이름이 row인 행.</summary>
        static Transform RowNamed(Transform content, string row) => Cards(content).Select(c => c.Find(row)).FirstOrDefault(r => r != null);

        static string HeaderText(Transform card) => card.Find(HeaderName)?.GetComponent<TMP_Text>()?.text?.Trim() ?? "";

        /// <summary>행의 라벨 TMP — 문구가 from(옛) 또는 to(새, 재실행)인 TMP_Text. 토글 행은 라벨이 Toggle 아래에 있어 문구로 찾는다.</summary>
        static TMP_Text RowLabelOf(Transform row, string from, string to)
        {
            return row.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.text.Trim() == from || t.text.Trim() == to)
                   ?? throw new Exception($"행 라벨 TMP 없음(«{from}»/«{to}»): " + PathOf(row));
        }

        static void SetHeader(Transform card, string text)
        {
            var tmp = card.Find(HeaderName)?.GetComponent<TMP_Text>() ?? throw new Exception("CardHeader TMP 없음: " + PathOf(card));
            tmp.text = text;
            MarkDirty(tmp);
        }

        /// <summary>서버 탭 재부팅 카드 — 없으면 상태 카드를 복제해 CardHeader만 남기고 ForceReset 행을 옮긴다.</summary>
        static void EnsureRebootCard(RectTransform serverContent)
        {
            if (CardById(serverContent, "RebootCard") != null) return;
            var status = CardById(serverContent, "StatusCard") ?? throw new Exception("Monitoring: StatusCard 없음");
            var forceReset = RowNamed(serverContent, "ForceReset") ?? throw new Exception("Monitoring: ForceReset 행 없음");
            var clone = Object.Instantiate(status.gameObject, serverContent).transform;
            clone.name = "RebootCard";
            if (PrefabUtility.IsAnyPrefabInstanceRoot(clone.gameObject))
                PrefabUtility.UnpackPrefabInstance(clone.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var child in clone.Cast<Transform>().Where(c => c.name != HeaderName).ToArray())
                Object.DestroyImmediate(child.gameObject);
            forceReset.SetParent(clone, false);
            MarkDirty(clone);
        }

        /// <summary>스펙 RetiredRows의 행을 지운다 — 그 행 아래 토글·드롭다운이 차지하던 위젯 배열 자리를 null로 비운 뒤 행을 파괴.
        /// 비운 자리 수(토글, 드롭다운)를 돌려준다(SelfCheck가 null 증가를 그만큼 허용).</summary>
        static (int toggles, int dropdowns) RemoveRetiredRows(Dictionary<string, RectTransform> pages)
        {
            int toggles = 0, dropdowns = 0;
            var tm = Object.FindFirstObjectByType<ToggleManager>(FindObjectsInactive.Include) ?? throw new Exception("ToggleManager 없음");
            var dm = Object.FindFirstObjectByType<DropdownManager>(FindObjectsInactive.Include) ?? throw new Exception("DropdownManager 없음");
            foreach (var name in SettingsLayoutSpec.RetiredRows)
            {
                var row = pages.Values.Select(c => RowNamed(c, name)).FirstOrDefault(r => r != null);
                if (row == null) continue;
                toggles += ClearSlotsUnder(tm, "toggles", row);
                dropdowns += ClearSlotsUnder(dm, "dropdowns", row);
                var victim = PrefabUtility.GetOutermostPrefabInstanceRoot(row.gameObject) ?? row.gameObject;
                if (victim != row.gameObject) throw new Exception($"없앨 행이 다른 프리팹 인스턴스 안에 있다: {PathOf(row)} (루트 {victim.name})");
                Debug.Log($"[SettingsLayoutBaker] 없앤 행 삭제: {PathOf(row)}");
                Object.DestroyImmediate(victim);
            }
            return (toggles, dropdowns);
        }

        /// <summary>owner의 리스트 필드(listField)에서 row 아래 오브젝트를 가리키는 자리를 null로 비운다. 비운 수.</summary>
        static int ClearSlotsUnder(Component owner, string listField, Transform row)
        {
            var so = new SerializedObject(owner);
            var list = so.FindProperty(listField) ?? throw new Exception($"{owner.GetType().Name}.{listField} 없음");
            int cleared = 0;
            for (int i = 0; i < list.arraySize; i++)
            {
                var el = list.GetArrayElementAtIndex(i);
                if (el.objectReferenceValue is Component c && c != null && c.transform.IsChildOf(row))
                {
                    el.objectReferenceValue = null;
                    cleared++;
                }
            }
            if (cleared > 0) so.ApplyModifiedPropertiesWithoutUndo();
            return cleared;
        }

        /// <summary>이름이 row인 행의 TMP_Dropdown(어느 페이지든). 없으면 예외.</summary>
        static TMP_Dropdown DropdownOfRow(Dictionary<string, RectTransform> pages, string row)
        {
            var r = pages.Values.Select(c => RowNamed(c, row)).FirstOrDefault(x => x != null) ?? throw new Exception($"드롭다운 행 없음 — {row}");
            return r.GetComponentInChildren<TMP_Dropdown>(true) ?? throw new Exception($"{row}: TMP_Dropdown 없음");
        }

        static void MarkDirty(Component c)
        {
            EditorUtility.SetDirty(c);
            if (PrefabUtility.IsPartOfPrefabInstance(c)) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }

        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        /// <summary>진단용 — Content의 직계 자식(카드 여부·활성)과 그 자식 이름.</summary>
        static string Describe(Transform content) => string.Join(" | ", content.Cast<Transform>().Select(c =>
            $"{c.name}{(IsCard(c) ? "" : "(카드 아님)")}{(c.gameObject.activeSelf ? "" : "(비활성)")}[{string.Join(",", c.Cast<Transform>().Select(x => x.name))}]"));

        // ── 검증 ────────────────────────────────────────────────────────────────
        /// <summary>위젯 등록 배열의 스냅샷 — 베이크 전후로 null 수가 늘지 않아야 한다(옮기다 참조를 잃었는지).</summary>
        sealed class WidgetSnapshot
        {
            public int Dropdowns, Toggles, Texts, NullDropdowns, NullToggles, NullTexts;

            public static WidgetSnapshot Take()
            {
                var dm = Object.FindFirstObjectByType<DropdownManager>(FindObjectsInactive.Include) ?? throw new Exception("DropdownManager 없음");
                var tm = Object.FindFirstObjectByType<ToggleManager>(FindObjectsInactive.Include) ?? throw new Exception("ToggleManager 없음");
                var tx = Object.FindFirstObjectByType<TextManager>(FindObjectsInactive.Include) ?? throw new Exception("TextManager 없음");
                return new WidgetSnapshot
                {
                    Dropdowns = dm.Dropdowns.Count, NullDropdowns = dm.Dropdowns.Count(d => d == null),
                    Toggles = tm.Toggles.Count, NullToggles = tm.Toggles.Count(t => t == null),
                    Texts = tx.Texts.Count, NullTexts = tx.Texts.Count(t => t == null),
                };
            }
        }

        /// <summary>저장 전 검증 — 카드 순서·행 순서·머리글·없어진 머리글·없앤 행·드롭다운 옵션·위젯 배열 null·옮긴 위젯의 소속 카드. 어긋나면 예외.
        /// retired = 이번 실행에 없앤 행 때문에 비운 위젯 자리 수(그만큼만 null이 늘어도 된다).</summary>
        static void SelfCheck(Dictionary<string, RectTransform> pages, WidgetSnapshot before, (int toggles, int dropdowns) retired)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }

            foreach (var page in SettingsLayoutSpec.PageIds)
            {
                var content = pages[page];
                var spec = SettingsLayoutSpec.CardsOf(page);
                var actual = Cards(content).Select(c => c.name).ToArray();
                Must(actual.SequenceEqual(spec.Select(c => c.Id)), $"{page} 카드 순서: {string.Join(",", actual)}");
                foreach (var c in spec)
                {
                    var card = CardById(content, c.Id);
                    Must(card.GetChild(0).name == HeaderName, $"{c.Id}: 첫 자식이 CardHeader가 아님");
                    if (c.Header != null) Must(HeaderText(card) == c.Header, $"{c.Id} 머리글 «{HeaderText(card)}» ≠ «{c.Header}»");
                    if (c.Rows != null)
                    {
                        var rows = card.Cast<Transform>().Skip(1).Select(t => t.name).ToArray();
                        Must(rows.SequenceEqual(c.Rows), $"{c.Id} 행 순서: {string.Join(",", rows)}");
                    }
                    Must(!SettingsLayoutSpec.RetiredHeaders.Contains(HeaderText(card)), $"{c.Id}: 없어진 머리글이 남음 «{HeaderText(card)}»");
                }
            }

            foreach (var name in SettingsLayoutSpec.RetiredRows)
                Must(pages.Values.All(c => RowNamed(c, name) == null), $"없앤 행이 남아 있다 — {name}");
            foreach (var kv in SettingsLayoutSpec.DropdownOptions)
                Must(DropdownOfRow(pages, kv.Key).options.Select(o => o.text).SequenceEqual(kv.Value), $"{kv.Key} 드롭다운 옵션이 스펙과 다르다");

            var after = WidgetSnapshot.Take();
            Must(after.Dropdowns == before.Dropdowns && after.NullDropdowns <= before.NullDropdowns + retired.dropdowns, "드롭다운 배열이 달라졌다");
            Must(after.Toggles == before.Toggles && after.NullToggles <= before.NullToggles + retired.toggles, "토글 배열이 달라졌다");
            Must(after.Texts == before.Texts && after.NullTexts <= before.NullTexts, "텍스트 배열이 달라졌다");

            // 옮긴 위젯이 바인딩 배열에서 그대로 보이고, 지금 소속 카드가 스펙과 같은가
            var dm = Object.FindFirstObjectByType<DropdownManager>(FindObjectsInactive.Include);
            var tm = Object.FindFirstObjectByType<ToggleManager>(FindObjectsInactive.Include);
            Must(CardOfWidget(dm.Dropdowns[(int)UISettingEnums.DropDownEnum.IconFade])?.name == "BubbleInputCard", "IconFade 드롭다운이 말풍선·입력 카드에 없다");
            Must(CardOfWidget(dm.Dropdowns[(int)UISettingEnums.DropDownEnum.SpeakLevel])?.name == "RealTalkCard", "SpeakLevel 드롭다운이 리얼톡 카드에 없다");
            Must(CardOfWidget(dm.Dropdowns[(int)UISettingEnums.DropDownEnum.Notification])?.name == "NotificationFilterCard", "알림 감지 드롭다운이 알림 카드에 없다");
            Must(tm.Toggles[(int)UISettingEnums.TogglesEnum.IsKeyboard] == null, "결번 toggles[0](구 키보드 입력)이 비어 있지 않다");
            Must(CardOfWidget(tm.Toggles[(int)UISettingEnums.TogglesEnum.IsCaptureVisible])?.name == "RealTalkCard", "IsCaptureVisible 토글이 리얼톡 카드에 없다");
            Must(CardOfWidget(tm.Toggles[(int)UISettingEnums.TogglesEnum.IsLaunchOnStartup])?.name == "StartupCard", "IsLaunchOnStartup 토글이 시작할 때 카드에 없다");
            foreach (var kv in SettingsLayoutSpec.RowLabels)
            {
                var row = pages.Values.Select(c => RowNamed(c, kv.Key)).FirstOrDefault(r => r != null);
                Must(row != null && RowLabelOf(row, kv.Value.From, kv.Value.To).text.Trim() == kv.Value.To, $"{kv.Key} 라벨 ≠ «{kv.Value.To}»");
            }
            var reboot = CardById(pages["Monitoring"], "RebootCard");
            Must(reboot.GetComponentInChildren<Button>(true) != null, "재부팅 카드에 버튼이 없다");
            Must(CardById(pages["Monitoring"], "StatusCard").GetComponentInChildren<Button>(true) == null, "상태 카드에 버튼이 남아 있다");
        }

        /// <summary>위젯이 속한 카드(CardHeader를 가진 조상). 없으면 null.</summary>
        static Transform CardOfWidget(Component w)
        {
            var t = w != null ? w.transform : null;
            while (t != null && !IsCard(t)) t = t.parent;
            return t;
        }
    }
}
