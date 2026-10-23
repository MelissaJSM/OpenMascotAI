// ──────────────────────────────────────────────────────────────────────────────
// Editor/SettingsLayoutBaker.cs
// 설정 창 카드를 SettingsLayoutSpec(스펙 2026-10-07 settings-tab-reorder §2, 2026-10 탭 재구성 — 스펙 2026-10-16 character-app-ui §2-5) 순서로 다시
// 쌓는 베이커 — 탭 합치기(카드를 새 페이지로 옮기고 빈 옛 페이지 Sound·Password·Reset 삭제), 카드 이름 부여, 행 이동(그래픽 탭의 입력창 표시 →
// 캐릭터 탭 말풍선·입력 카드 등), 없앤 행 삭제(위젯 배열 자리는 결번 null), 드롭다운 옵션 문구, 재부팅 카드 분리, 씬 글자 바꾸기(배지·창 제목),
// '설정 초기화' 빨간 카드(머리·버튼 위험색, 위 간격), 프리팹 글자 바꾸기(PrefabTexts — 프리팹 에셋을 열어 고친 뒤 저장, 씬을 열지 않는 BakePrefabTexts도 있다),
// 캐릭터 탭 3D 보기 카드 나누기(말풍선·입력 카드 복제 + 3D 행 옮기기)·행 안 버튼 옮기기(ButtonMoves — [표정·모션 설정])·캐릭터·그래픽 탭 글자(캐릭터 앱 C4a),
// 글 칸 너비(LabelWidths — 새 이름이 옛 칸에 한 줄로 들어가지 않는 자리, 캐릭터 앱 C4c),
// 빈 카드 삭제, 머리글 교체, 행·카드 순서 정렬(기본 카드의 고급 줄은 맨 아래), SelfCheck, 저장. 메인 씬을 저장한 뒤 시작 화면 씬(IntroScene)을 더해 열어 그 씬의
// 자리 글(IntroTexts — 캐릭터 앱 C9)만 바꾸고 저장한 뒤 닫는다(씬을 통째로 다시 만드는 옛 IntroSceneBaker는 돌리지 않는다).
// Content·카드가 VerticalLayoutGroup이라 순서는 형제 순서가 전부다(좌표 계산 없음). 멱등 — 이미 적용된 씬에 다시 돌려도 결과가 같다.
// 실행 순서: 이 베이커 → Editor/SettingTabOrderBaker(없앤 탭의 나브 버튼·11탭 순서·탭 이름). 둘 다 SelfCheck를 통과해야 저장한다.
// ⚠️ 이 베이커 뒤에 옛 행·탭 베이커(RestoreLastStateRowBaker·SpeakLevelRowBaker·RealTalkLookupRowBaker·SoundTabBaker·ResetTabBaker·
//    SettingsSaveUiBaker·CharacterUiBaker 등 — 머리 주석에 '재실행 금지')를 다시 돌리면 합친 카드·없앤 탭·옛 글자가 되살아난다 — 돌렸다면 이 베이커와
//    SettingTabOrderBaker를 한 번 더 돌린다. 외관만 맞추는 베이커(ControlSkinBaker 등)를 돌렸을 때도 빨간 카드 글자색을 되돌리므로 같다.
// 실행: 메뉴 Tools/OpenMascotAI/Bake Settings Layout 또는 배치 -executeMethod OpenMascotAI.EditorTools.SettingsLayoutBaker.Bake
//       (프리팹 글자만: Tools/OpenMascotAI/Bake Prefab Texts 또는 -executeMethod OpenMascotAI.EditorTools.SettingsLayoutBaker.BakePrefabTexts — 씬을 열지 않는다)
// EN: Re-stacks the settings cards to SettingsLayoutSpec (merge tabs by moving cards and deleting the emptied pages, rename, move rows
//     across cards/tabs, split the reboot card, replace scene texts, widen label boxes, style the red reset card, drop emptied cards, retitle headers,
//     order siblings), self-checks and saves MainScene, then opens IntroScene additively to replace its placeholder texts.
//     Idempotent. Run SettingTabOrderBaker right after it.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.GUI;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.GUI.Window;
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
        /// <summary>시작 화면 씬 — 자리 글(SettingsLayoutSpec.IntroTexts)만 바꾼다(캐릭터 앱 C9).</summary>
        const string IntroScenePath = "Assets/Scenes/IntroScene.unity";
        const string HeaderName = "CardHeader";
        /// <summary>'설정 초기화' 카드의 [초기화] 버튼 경로(카드 기준 — 옛 ResetTabBaker가 구운 구조).</summary>
        const string ResetButtonPath = "ResetRow/ResetButton";

        // 이름이 "Card"로 겹치던 카드의 아이디 ← 그 카드만 가진 자식 행(서명). 이미 이름이 붙어 있으면 그대로 쓴다.
        // 소리·마이크(Voice)의 두 "Card"는 2026-10 탭 재구성에서 이름을 붙였다(이름 부르면 대답 CallCard·말 시작·끝 감지 파일 VadCard).
        static readonly (string page, string id, string signatureRow)[] CardSignatures =
        {
            ("Menu", "SizeCard", "L2dSize"), ("Menu", "BubbleInputCard", "BubbleText"), ("Menu", "ReactionCard", "IsMouseChaser"),
            ("Graphic", "PresetCard", "Preset"), ("Graphic", "FrameRateCard", "Vsync"), ("Graphic", "AntiAliasingCard", "Anti"),
            ("Graphic", "GraphicsEtcCard", "AnisotropicFiltering"),
            ("Voice", "CallCard", "CallNow"), ("Voice", "VadCard", "VadDownLoad"),
            ("Monitoring", "StatusCard", "Status"), ("Monitoring", "ConnectionCard", "ServerApply"),
            ("Etc", "RealTalkCard", "RealtimePixel"), ("Etc", "EmotionAnalysisCard", "Emotion"),
        };

        // 행 이동: (행 이름, 출발 페이지, 도착 페이지, 도착 카드). 행은 출발 페이지 어느 카드에 있어도 이름으로 찾는다.
        static readonly (string row, string fromPage, string toPage, string toCard)[] RowMoves =
        {
            // 캐릭터 탭 3D 행 → 3D 보기 카드(캐릭터 앱 C4a — 카드는 바로 앞 1-1)가 만든다)
            ("LightIntensity", "Menu", "Menu", SettingsLayoutSpec.CharacterViewCardId),
            ("CameraPitch", "Menu", "Menu", SettingsLayoutSpec.CharacterViewCardId),
            ("CameraYaw", "Menu", "Menu", SettingsLayoutSpec.CharacterViewCardId),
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
            var canvas = FindTotalCanvas(area);
            var widgets = WidgetSnapshot.Take();   // 카드를 옮기기 전 — 옮기다 위젯 참조를 잃었는지 SelfCheck가 본다

            // 0-1) 탭 합치기(2026-10 탭 재구성, 스펙 SettingsLayoutSpec.CardMoves·RetiredPages) — 카드를 새 페이지로 옮기고(이미 옮겼으면 건너뜀) 빈 옛 페이지를
            //      지운다. 옛 페이지의 나브 버튼은 SettingTabOrderBaker가 지운다(이 베이커 다음에 돌린다).
            MoveCards(area);
            RemoveRetiredPages(area);

            var pages = SettingsLayoutSpec.PageIds.ToDictionary(p => p, p => ContentOf(area, p));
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

            // 1-1) 캐릭터 탭 3D 보기 카드(캐릭터 앱 C4a — 스펙 §2-5 카드 나누기). 3D 행은 아래 행 이동이 옮겨 온다
            EnsureCharacterViewCard(pages["Menu"]);

            // 2) 행 이동(이미 도착 카드에 있으면 건너뜀)
            foreach (var (row, fromPage, toPage, toCard) in RowMoves)
            {
                var target = CardById(pages[toPage], toCard) ?? throw new Exception($"{toPage}: 도착 카드 없음 — {toCard}");
                var r = RowNamed(pages[fromPage], row) ?? RowNamed(pages[toPage], row)
                        ?? throw new Exception($"{fromPage}: 행 없음 — {row}");
                if (r.parent != target) { r.SetParent(target, false); MarkDirty(r); }
            }

            // 2-0) 행 안 버튼 옮기기(스펙 ButtonMoves — [표정·모션 설정]을 [캐릭터 가져오기]·[삭제] 줄로, 캐릭터 앱 C4a)
            MoveButtons(pages);

            // 2-1) 드롭다운 옵션 문구(스펙 DropdownOptions — 인덱스가 저장값). 옵션을 바꾸면 TMP_Dropdown이 보이는 글(caption)도 지금 값의 새 글로 바꾼다 —
            //      프리팹 인스턴스 안의 드롭다운은 그 글의 덮어쓰기도 남겨야 저장된다(C4a)
            foreach (var kv in SettingsLayoutSpec.DropdownOptions)
            {
                var dd = DropdownOfRow(pages, kv.Key);
                if (dd.options.Select(o => o.text).SequenceEqual(kv.Value)) continue;
                dd.options = kv.Value.Select(t => new TMP_Dropdown.OptionData(t)).ToList();
                MarkDirty(dd);
                if (dd.captionText != null) MarkDirty(dd.captionText);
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

            // 3-2) 씬 글자 바꾸기(스펙 SceneTexts — 이 단계는 '즉시 적용' 배지 → '바로 저장'). 옛 글자도 새 글자도 아니면 멈춘다(엉뚱한 글을 덮지 않게).
            foreach (var (path, oldText, newText) in SettingsLayoutSpec.SceneTexts)
            {
                var tmp = TextAt(canvas, path, oldText, newText);
                if (tmp.text.Trim() != newText) { tmp.text = newText; MarkDirty(tmp); }
            }

            // 3-2b) 글 칸 너비(스펙 LabelWidths — 새 이름이 옛 칸에 한 줄로 들어가지 않는 자리, 캐릭터 앱 C4c). 그 TMP의 RectTransform 가로만 바꾼다(멱등)
            foreach (var (path, width) in SettingsLayoutSpec.LabelWidths)
            {
                var rect = canvas.Find(path) as RectTransform ?? throw new Exception("너비를 바꿀 글 칸 없음 — " + path);
                if (!Mathf.Approximately(rect.sizeDelta.x, width)) { rect.sizeDelta = new Vector2(width, rect.sizeDelta.y); MarkDirty(rect); }
            }

            // 3-3) 창 제목(스펙 WindowTitles — 로그 → 대화 기록, 캐릭터 매핑 → 표정·모션 설정): 제목 글자와 크롬의 Title 값
            foreach (var (window, oldTitle, newTitle) in SettingsLayoutSpec.WindowTitles)
            {
                var tmp = TextAt(canvas, window + "/ChromeTitleBar/Title", oldTitle, newTitle);
                if (tmp.text.Trim() != newTitle) { tmp.text = newTitle; MarkDirty(tmp); }
                var chrome = canvas.Find(window)?.GetComponent<WindowChrome>() ?? throw new Exception(window + ": WindowChrome 없음");
                if (chrome.Title != newTitle) { chrome.Title = newTitle; MarkDirty(chrome); }
            }

            // 3-4) '설정 초기화' 빨간 카드(스펙 §2-5) — 머리·[초기화] 글자를 위험색으로, 위 카드와 떨어지게 간격 줄(ResetGap)을 둔다(자리는 아래 7)이 정한다)
            StyleResetCard(pages[SettingsLayoutSpec.ResetPage]);

            // 3-5) 프리팹 글자(스펙 PrefabTexts — 알림 팝업 프리팹의 본문 기본 글). 프리팹 에셋을 사본으로 열어 고친 뒤 저장한다(씬의 인스턴스는 덮어쓰거나 지운 그대로)
            ApplyPrefabTexts();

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
                // 카드가 아닌 자식(비활성 *Title 잔재)은 카드 뒤로 — 레이아웃은 비활성을 무시하므로 보이는 변화는 없다. '설정 초기화' 앞 간격 줄은 따로(아래)
                int tail = spec.Count;
                foreach (var t in content.Cast<Transform>().Where(t => !IsCard(t) && t.name != SettingsLayoutSpec.ResetGapName).ToArray())
                    t.SetSiblingIndex(tail++);
                var gap = content.Find(SettingsLayoutSpec.ResetGapName);
                if (gap != null)
                {
                    // 간격 줄을 '설정 초기화' 카드 바로 앞에 — 앞에서 빼면 카드 자리가 하나 당겨진다
                    int at = CardById(content, SettingsLayoutSpec.ResetCardId).GetSiblingIndex();
                    gap.SetSiblingIndex(gap.GetSiblingIndex() < at ? at - 1 : at);
                }
            }

            SelfCheck(area, canvas, pages, widgets, retired);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            ApplyIntroTexts();   // 시작 화면 씬의 자리 글(캐릭터 앱 C9) — 메인 씬을 저장한 뒤에(실패하면 예외 — 메인 씬은 이미 저장됐다)
            Debug.Log("[SettingsLayoutBaker] OK — " + string.Join(" | ",
                SettingsLayoutSpec.PageIds.Select(p => p + ": " + string.Join(" → ", Cards(pages[p]).Select(c => c.name)))));
        }

        /// <summary>
        /// 시작 화면 씬 글자(SettingsLayoutSpec.IntroTexts, 캐릭터 앱 C9) — 시작 화면 씬을 더해 열어(Additive) Canvas 아래 자리 글을 바꾸고, 바뀐 것이 있으면 저장한 뒤
        /// 닫는다. 지금 글이 옛 글자도 새 글자도 아니면 예외(씬 드리프트 — 저장하지 않는다), 이미 새 글자면 저장하지 않는다(멱등). 끝에 같은 씬에서 새 글자인지 본다.
        /// </summary>
        static void ApplyIntroTexts()
        {
            var intro = EditorSceneManager.OpenScene(IntroScenePath, OpenSceneMode.Additive);
            try
            {
                Transform canvas = null;
                foreach (var root in intro.GetRootGameObjects())
                    if (root.name == "Canvas") canvas = root.transform;
                if (canvas == null) throw new Exception("시작 화면 씬에 Canvas 없음 — " + IntroScenePath);
                int changed = 0;
                foreach (var (path, from, to) in SettingsLayoutSpec.IntroTexts)
                {
                    var tmp = TextAt(canvas, path, from, to);
                    if (tmp.text.Trim() == to) continue;
                    tmp.text = to;
                    MarkDirty(tmp);
                    changed++;
                    Debug.Log($"[SettingsLayoutBaker] 시작 화면 글자: {path} «{from}» → «{to}»");
                }
                if (changed > 0)
                {
                    EditorSceneManager.MarkSceneDirty(intro);
                    if (!EditorSceneManager.SaveScene(intro)) throw new Exception("시작 화면 씬 저장 실패");
                }
                foreach (var (path, _, to) in SettingsLayoutSpec.IntroTexts)
                    if (TextAt(canvas, path, to, to).text.Trim() != to) throw new Exception($"SelfCheck 실패: 시작 화면 {path} 글 ≠ «{to}»");
                Debug.Log("[SettingsLayoutBaker] 시작 화면 글자 " + SettingsLayoutSpec.IntroTexts.Count + "곳 — OK(이번에 바꾼 곳 " + changed + ")");
            }
            finally { EditorSceneManager.CloseScene(intro, true); }
        }

        /// <summary>
        /// 프리팹 글자만(스펙 PrefabTexts, 캐릭터 앱 C3) — 씬을 열지 않는다. Bake도 같은 단계(3-5)를 지나므로 표에 줄이 늘면 어느 쪽을 돌려도 된다. 멱등.
        /// 배치: -executeMethod OpenMascotAI.EditorTools.SettingsLayoutBaker.BakePrefabTexts
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Prefab Texts")]
        public static void BakePrefabTexts()
        {
            ApplyPrefabTexts();
            CheckPrefabTexts();
            AssetDatabase.SaveAssets();
            Debug.Log("[SettingsLayoutBaker] 프리팹 글자 " + SettingsLayoutSpec.PrefabTexts.Count + "곳 — OK");
        }

        /// <summary>
        /// 프리팹 글자 바꾸기(스펙 PrefabTexts) — 프리팹 에셋은 사본(LoadPrefabContents)을 열어 고친 뒤 저장한다(CaptureViewBaker와 같은 길). 지금 글이 옛 글자도
        /// 새 글자도 아니면 예외(엉뚱한 글을 덮지 않게), 이미 새 글자면 저장하지 않는다(멱등).
        /// </summary>
        static void ApplyPrefabTexts()
        {
            foreach (var (prefab, path, from, to) in SettingsLayoutSpec.PrefabTexts)
            {
                var root = PrefabUtility.LoadPrefabContents(prefab) ?? throw new Exception("프리팹을 열 수 없다 — " + prefab);
                try
                {
                    var tmp = PrefabText(root, prefab, path, from, to);
                    if (tmp.text.Trim() == to) continue;
                    tmp.text = to;
                    PrefabUtility.SaveAsPrefabAsset(root, prefab, out bool saved);
                    if (!saved) throw new Exception("프리팹 저장 실패 — " + prefab);
                    Debug.Log($"[SettingsLayoutBaker] 프리팹 글자: {prefab} {path} «{from}» → «{to}»");
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }

        /// <summary>프리팹 안 path의 TMP — 지금 글이 from(옛)·to(새, 재실행)가 아니면 예외(드리프트).</summary>
        static TMP_Text PrefabText(GameObject root, string prefab, string path, string from, string to)
        {
            var t = root.transform.Find(path) ?? throw new Exception($"{prefab}: 글자 바꿀 오브젝트 없음 — {path}");
            var tmp = t.GetComponent<TMP_Text>() ?? throw new Exception($"{prefab}: TMP 없음 — {path}");
            var now = tmp.text.Trim();
            if (now != from && now != to) throw new Exception($"{prefab} {path}: 글이 «{now}» — 옛 «{from}»도 새 «{to}»도 아니다(드리프트)");
            return tmp;
        }

        /// <summary>저장된 프리팹 에셋의 글이 새 글자인가 — 다시 열어서 본다(SelfCheck·BakePrefabTexts). 아니면 예외.</summary>
        static void CheckPrefabTexts()
        {
            foreach (var (prefab, path, _, to) in SettingsLayoutSpec.PrefabTexts)
            {
                var root = PrefabUtility.LoadPrefabContents(prefab) ?? throw new Exception("프리팹을 열 수 없다 — " + prefab);
                try
                {
                    if (PrefabText(root, prefab, path, to, to).text.Trim() != to)
                        throw new Exception($"SelfCheck 실패: {prefab} {path} 글 ≠ «{to}»");
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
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

        /// <summary>ContentArea가 든 캔버스(GUI/TotalCanvas — ContentArea → SettingPanel → TotalCanvas). 씬 글자 바꾸기 경로의 기준.</summary>
        static Transform FindTotalCanvas(Transform area)
        {
            var canvas = area.parent != null ? area.parent.parent : null;
            if (canvas == null || canvas.name != "TotalCanvas") throw new Exception("TotalCanvas 식별 실패 — ContentArea/SettingPanel 구조가 다르다");
            return canvas;
        }

        /// <summary>
        /// 탭 합치기 — SettingsLayoutSpec.CardMoves대로 카드를 새 페이지로 옮기고 이름을 붙인다. 새 자리에 이미 그 이름의 카드가 있으면 건너뛴다(재실행).
        /// 옮기는 카드는 모두 씬 오브젝트(옛 페이지의 더한 오브젝트·평범한 오브젝트)라 프리팹 인스턴스 페이지(소리·마이크·일반)로 들어가면 '더한 오브젝트'가 된다.
        /// </summary>
        static void MoveCards(Transform area)
        {
            foreach (var (fromPage, cardName, toPage, newId) in SettingsLayoutSpec.CardMoves)
            {
                var to = ContentOf(area, toPage);
                if (CardById(to, newId) != null) continue;
                var from = area.Find(fromPage + "/Viewport/Content") ?? throw new Exception($"{fromPage}: 페이지 없음 — {cardName}을 옮길 수 없다");
                var card = CardById(from, cardName) ?? throw new Exception($"{fromPage}: 카드 없음 — {cardName}. 실제: {Describe(from)}");
                var root = PrefabUtility.GetOutermostPrefabInstanceRoot(card.gameObject);
                if (root != null && root != card.gameObject) throw new Exception($"{fromPage}/{cardName}이 프리팹 인스턴스({root.name}) 안에 있어 옮길 수 없다");
                card.SetParent(to, false);
                card.name = newId;
                MarkDirty(card);
                Debug.Log($"[SettingsLayoutBaker] 카드 옮김: {fromPage}/{cardName} → {toPage}/{newId}");
            }
        }

        /// <summary>카드를 다 옮긴 옛 페이지(SettingsLayoutSpec.RetiredPages)를 지운다 — 카드가 남아 있으면 예외(지우면 그 카드가 사라진다). 재실행이면 이미 없다.</summary>
        static void RemoveRetiredPages(Transform area)
        {
            foreach (var name in SettingsLayoutSpec.RetiredPages)
            {
                var page = area.Find(name);
                if (page == null) continue;
                var content = page.Find("Viewport/Content");
                var left = content != null ? Cards(content).Select(c => c.name).ToArray() : Array.Empty<string>();
                if (left.Length > 0) throw new Exception($"없앨 페이지 {name}에 카드가 남아 있다: {string.Join(",", left)}");
                if (PrefabUtility.IsPartOfPrefabInstance(page.gameObject)) throw new Exception($"없앨 페이지 {name}이 프리팹 인스턴스다 — 지우는 대신 확인 필요");
                Debug.Log($"[SettingsLayoutBaker] 없앤 페이지 삭제: {name}");
                Object.DestroyImmediate(page.gameObject);
            }
        }

        /// <summary>path(GUI/TotalCanvas 기준)의 TMP(그 오브젝트 또는 첫 자식) — 지금 글이 from(옛) 또는 to(새, 재실행)가 아니면 예외(씬 드리프트).</summary>
        static TMP_Text TextAt(Transform canvas, string path, string from, string to)
        {
            var t = canvas.Find(path) ?? throw new Exception("글자 바꿀 오브젝트 없음 — " + path);
            var tmp = t.GetComponent<TMP_Text>() ?? t.GetComponentInChildren<TMP_Text>(true) ?? throw new Exception("TMP 없음 — " + path);
            var now = tmp.text.Trim();
            if (now != from && now != to) throw new Exception($"{path}: 글이 «{now}» — 옛 «{from}»도 새 «{to}»도 아니다(씬 드리프트)");
            return tmp;
        }

        /// <summary>'설정 초기화' 카드 — 머리·[초기화] 글자를 위험색(UiTheme.Danger)으로, 카드 앞에 간격 줄(ResetGap, LayoutElement 높이 ResetGapHeight)을 둔다(멱등).</summary>
        static void StyleResetCard(RectTransform content)
        {
            var card = CardById(content, SettingsLayoutSpec.ResetCardId) ?? throw new Exception($"{SettingsLayoutSpec.ResetPage}: 설정 초기화 카드 없음");
            var danger = OpenMascotAI.Layout.UiTheme.Danger;
            SetColor(card.Find(HeaderName).GetComponent<TMP_Text>() ?? throw new Exception("설정 초기화 카드 CardHeader TMP 없음"), danger);
            var buttonLabel = card.Find(ResetButtonPath)?.GetComponentInChildren<TMP_Text>(true) ?? throw new Exception("설정 초기화 카드 [초기화] 글자 없음");
            SetColor(buttonLabel, danger);
            var gap = content.Find(SettingsLayoutSpec.ResetGapName);
            if (gap == null)
            {
                gap = new GameObject(SettingsLayoutSpec.ResetGapName, typeof(RectTransform)).transform;
                gap.SetParent(content, false);
                Debug.Log("[SettingsLayoutBaker] 설정 초기화 카드 앞 간격 줄을 만들었다");
            }
            var le = gap.GetComponent<LayoutElement>() ?? gap.gameObject.AddComponent<LayoutElement>();
            if (!Mathf.Approximately(le.minHeight, SettingsLayoutSpec.ResetGapHeight) || !Mathf.Approximately(le.preferredHeight, SettingsLayoutSpec.ResetGapHeight))
            {
                le.minHeight = SettingsLayoutSpec.ResetGapHeight;
                le.preferredHeight = SettingsLayoutSpec.ResetGapHeight;
                MarkDirty(le);
            }
        }

        /// <summary>글자색을 바꾼다(같으면 그대로 — 멱등).</summary>
        static void SetColor(TMP_Text t, Color c)
        {
            if (t.color == c) return;
            t.color = c;
            MarkDirty(t);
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

        /// <summary>
        /// 캐릭터 탭 3D 보기 카드(캐릭터 앱 C4a — 스펙 §2-5 카드 나누기) — 없으면 말풍선·입력 카드(머리에 '바로 저장' 배지가 없는 카드 — 3D 보기는 [확인]·[취소]를
        /// 따른다)를 복제해 CardHeader만 남기고 이름을 붙인다(재부팅 카드와 같은 길). 3D 행(조명·각도)은 행 이동(RowMoves)이 캐릭터 카드에서 옮겨 오고, 머리글은
        /// 스펙 Card 머리글(5)이 바꾼다. 재실행이면 이미 있어 건너뛴다.
        /// </summary>
        static void EnsureCharacterViewCard(RectTransform menuContent)
        {
            if (CardById(menuContent, SettingsLayoutSpec.CharacterViewCardId) != null) return;
            var source = CardById(menuContent, "BubbleInputCard") ?? throw new Exception("Menu: BubbleInputCard 없음 — 3D 보기 카드를 만들 원본이 없다");
            var clone = Object.Instantiate(source.gameObject, menuContent).transform;
            clone.name = SettingsLayoutSpec.CharacterViewCardId;
            if (PrefabUtility.IsAnyPrefabInstanceRoot(clone.gameObject))
                PrefabUtility.UnpackPrefabInstance(clone.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var child in clone.Cast<Transform>().Where(c => c.name != HeaderName).ToArray())
                Object.DestroyImmediate(child.gameObject);
            MarkDirty(clone);
            Debug.Log("[SettingsLayoutBaker] 3D 보기 카드를 만들었다(말풍선·입력 카드 복제 — 머리만 남김)");
        }

        /// <summary>
        /// 행 안 버튼 옮기기(스펙 SettingsLayoutSpec.ButtonMoves — 캐릭터 앱 C4a): 출발 행("카드/행")의 버튼을 도착 행 맨 끝으로 옮긴다(이미 도착 행에 있으면 건너뜀 — 멱등).
        /// 두 행 모두 버튼이 줄 폭을 고르게 나누는 가로 레이아웃(CharacterUiBaker의 버튼 줄)이라 폭은 저절로 다시 나뉜다.
        /// </summary>
        static void MoveButtons(Dictionary<string, RectTransform> pages)
        {
            foreach (var (page, fromRow, button, toRow) in SettingsLayoutSpec.ButtonMoves)
            {
                var content = pages[page];
                var to = content.Find(toRow) ?? throw new Exception($"{page}: 도착 행 없음 — {toRow}");
                if (to.Find(button) != null) continue;
                var from = content.Find(fromRow) ?? throw new Exception($"{page}: 출발 행 없음 — {fromRow}");
                var b = from.Find(button) ?? throw new Exception($"{page}/{fromRow}: 버튼 없음 — {button}");
                b.SetParent(to, false);
                b.SetAsLastSibling();
                MarkDirty(b);
                Debug.Log($"[SettingsLayoutBaker] 버튼 옮김: {page}/{fromRow}/{button} → {toRow}");
            }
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

        /// <summary>저장 전 검증 — 카드 순서·행 순서·머리글·없어진 머리글·없앤 행·드롭다운 옵션·위젯 배열 null·옮긴 위젯의 소속 카드, 탭 합치기(옛 페이지 없음·
        /// 옮긴 카드)·씬 글자·창 제목·빨간 '설정 초기화' 카드·3D 보기 카드와 옮긴 버튼(C4a). 어긋나면 예외. retired = 이번 실행에 없앤 행 때문에 비운 위젯 자리 수(그만큼만 null이 늘어도 된다).</summary>
        static void SelfCheck(Transform area, Transform canvas, Dictionary<string, RectTransform> pages, WidgetSnapshot before, (int toggles, int dropdowns) retired)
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

            // 탭 합치기(2026-10 탭 재구성) — 옛 페이지가 없고, 옮긴 카드가 새 자리에 있고, 마이크 드롭다운(dropdowns[9])이 소리·마이크 탭의 마이크 카드에 있다
            foreach (var name in SettingsLayoutSpec.RetiredPages)
                Must(area.Find(name) == null, $"없앤 페이지가 남아 있다 — {name}");
            foreach (var (_, _, toPage, newId) in SettingsLayoutSpec.CardMoves)
                Must(CardById(pages[toPage], newId) != null, $"{toPage}: 옮긴 카드 없음 — {newId}");
            var mic = CardOfWidget(dm.Dropdowns[(int)UISettingEnums.DropDownEnum.MicDevice]);
            Must(mic != null && mic.name == "MicCard" && mic.parent == pages["Voice"], "마이크 드롭다운이 소리·마이크 탭 MicCard에 없다");

            // 씬 글자·창 제목
            foreach (var (path, _, to) in SettingsLayoutSpec.SceneTexts)
                Must(TextAt(canvas, path, to, to).text.Trim() == to, $"{path} 글 ≠ «{to}»");
            foreach (var (path, width) in SettingsLayoutSpec.LabelWidths)
                Must(canvas.Find(path) is RectTransform rect && Mathf.Approximately(rect.sizeDelta.x, width), $"{path} 너비 ≠ {width}");
            foreach (var (window, _, to) in SettingsLayoutSpec.WindowTitles)
            {
                Must(TextAt(canvas, window + "/ChromeTitleBar/Title", to, to).text.Trim() == to, $"{window} 제목 ≠ «{to}»");
                Must(canvas.Find(window).GetComponent<WindowChrome>().Title == to, $"{window} WindowChrome.Title ≠ «{to}»");
            }

            // 빨간 '설정 초기화' 카드 — 머리·[초기화] 글자 위험색, 바로 앞 간격 줄
            var etc = pages[SettingsLayoutSpec.ResetPage];
            var resetCard = CardById(etc, SettingsLayoutSpec.ResetCardId);
            var danger = OpenMascotAI.Layout.UiTheme.Danger;
            Must(resetCard.Find(HeaderName).GetComponent<TMP_Text>().color == danger, "설정 초기화 카드 머리가 위험색이 아니다");
            Must(resetCard.Find(ResetButtonPath).GetComponentInChildren<TMP_Text>(true).color == danger, "설정 초기화 [초기화] 글자가 위험색이 아니다");
            var gap = etc.Find(SettingsLayoutSpec.ResetGapName);
            Must(gap != null && gap.GetSiblingIndex() == resetCard.GetSiblingIndex() - 1, "설정 초기화 카드 바로 앞에 간격 줄(ResetGap)이 없다");
            Must(Mathf.Approximately(gap.GetComponent<LayoutElement>().preferredHeight, SettingsLayoutSpec.ResetGapHeight), "간격 줄 높이가 스펙과 다르다");

            // 캐릭터 탭 구조(캐릭터 앱 C4a) — 옮긴 버튼이 도착 행에만 있고, 3D 보기 카드의 행마다 슬라이더·[처음으로]가 있으며(GUI/CharacterUi/CharacterCardController가
            // 이름으로 찾는다) 그 카드 머리에 '바로 저장' 배지가 없다([확인]·[취소]를 따른다)
            foreach (var (page, fromRow, button, toRow) in SettingsLayoutSpec.ButtonMoves)
            {
                Must(pages[page].Find(toRow + "/" + button) != null, $"{page}/{toRow}에 {button}이 없다");
                Must(pages[page].Find(fromRow + "/" + button) == null, $"{page}/{fromRow}에 {button}이 남아 있다");
            }
            var view = CardById(pages["Menu"], SettingsLayoutSpec.CharacterViewCardId);
            Must(view != null, "Menu에 3D 보기 카드(" + SettingsLayoutSpec.CharacterViewCardId + ")가 없다");
            foreach (var row in new[] { "LightIntensity", "CameraPitch", "CameraYaw" })
                Must(view.Find(row)?.GetComponentInChildren<Scrollbar>(true) != null && view.Find(row + "/ResetButton") != null,
                     $"3D 보기 카드 {row}에 슬라이더·[처음으로]가 없다");
            Must(view.Find(HeaderName + "/ImmediateBadge") == null, "3D 보기 카드 머리에 '바로 저장' 배지가 있다");

            // 프리팹 글자(스펙 PrefabTexts) — 저장된 에셋을 다시 열어 본다
            CheckPrefabTexts();
            Debug.Log("[SettingsLayoutBaker] SelfCheck 통과 — 탭 합치기·씬 글자 " + SettingsLayoutSpec.SceneTexts.Count + "곳·창 제목 "
                      + SettingsLayoutSpec.WindowTitles.Count + "곳·설정 초기화 카드·3D 보기 카드·버튼 옮기기 " + SettingsLayoutSpec.ButtonMoves.Count
                      + "곳·글 칸 너비 " + SettingsLayoutSpec.LabelWidths.Count
                      + "곳·프리팹 글자 " + SettingsLayoutSpec.PrefabTexts.Count + "곳");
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
