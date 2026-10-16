// ──────────────────────────────────────────────────────────────────────────────
// ⚠️ 2026-10 탭 재구성(스펙 2026-10-16 character-app-ui §2-5) 뒤에 이 베이커를 돌렸다면 SettingsLayoutBaker → SettingTabOrderBaker를 한 번 더 돌린다 —
//    외관을 맞추며 '설정 초기화' 빨간 카드의 위험색 글자를 밝은 기본 글자로 되돌릴 수 있다.
// Editor/ControlSkinBaker.cs
// MainScene·IntroScene의 모든 Selectable(드롭다운·버튼·입력칸)을 다크 스킨 규약(ColorTint + RoundedControl 배경 + 밝은 라벨)으로 맞추는 에디터 베이커.
// 팝업 ✕(GhostClose)·NavRail 탭(GhostNav)은 규칙, 그 밖은 ControlSkinOriginals 스냅숏 또는 DarkStandard. 레거시 Head/Exit 중복 ✕는 삭제.
// 실행: 메뉴 Tools/OpenMascotAI/Bake Control Skin 또는 -executeMethod OpenMascotAI.EditorTools.ControlSkinBaker.Bake. 멱등(바뀐 게 없으면 저장 안 함).
// 다른 베이커는 프리팹에서 복제한 UI에 NormalizeTree/Normalize를 직접 불러 순서 의존을 없앤다(AlertSkinBaker·CharacterUiBaker 등).
// EN: Editor baker that normalizes every Selectable in both scenes to the dark skin (ColorTint, RoundedControl background,
//     light labels), applies ghost rules for close/nav buttons, deletes duplicate legacy close buttons and self-checks contrast.
//     Menu item or -executeMethod ...ControlSkinBaker.Bake; other bakers call NormalizeTree on prefab-cloned UI.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 컨트롤 배경 스킨 통일 베이크(멱등).
    ///
    /// 1차: 씬의 Selectable 중 드롭다운만 SpriteSwap 이었고, 상태가 바뀌면 배경이 구 스킨
    /// (`dropdown_hover`·`dropdown_disable`, 모서리 24px + 외곽선)으로 통째로 갈아끼워졌다.
    /// 다크 스킨의 `RoundedControl`은 모서리 7px이라 모양이 눈에 띄게 튀고,
    /// 그래픽 탭은 프리셋이 "사용자 지정"이 아닐 때 드롭다운 7개를 비활성으로 만들기 때문에
    /// 한 화면에 두 가지 배경이 섞여 보였다(2026-08-19 제보).
    ///
    /// 2차(같은 날): 버튼·입력칸까지 확장.
    ///  · 팝업 확인/취소 6개가 구 스킨(`Button` 분홍, `cancel_button` 흰색)이었다 →
    ///    이미 전환된 형제들과 같은 `RoundedControl` + 다크로 맞춘다.
    ///  · `DialogClose` 8개가 **흰 배경 + 거의 흰 글자 "X"** 라 ✕가 보이지 않았다(베이크 누락) →
    ///    배경을 다크로 고친다. 레거시 ✕를 지우려면 이게 먼저 고쳐져 있어야 한다.
    ///  · 레거시 `Alert/Head/Exit` 5개는 같은 팝업에 `Alert/DialogClose` 가 이미 있는 중복이다 → 삭제.
    ///    (`TalkingPanel/UpperMenu/Exit` 은 짝이 없는 현역이라 삭제 대상이 아니다.)
    ///  · 아이콘 버튼(`end`·`button_send`)은 그림 자체가 분홍 배경이라 틴트로는 못 고친다 →
    ///    배경을 `RoundedControl` + 다크로 갈고 글리프를 자식 TMP 로 얹는다.
    ///
    /// ColorTint 는 스프라이트를 건드리지 않으므로 어떤 상태에서도 배경이 사라지거나 바뀌지 않는다.
    /// </summary>
    public static class ControlSkinBaker
    {
        const string ControlSpritePath = "Assets/UI/Baked/RoundedControl.png";
        /// <summary>다크 컨트롤 배경색. 이미 전환된 ok/cancel·드롭다운이 쓰는 값이다.</summary>
        static readonly Color DarkControl = new Color(0.15f, 0.16f, 0.22f, 1f);
        /// <summary>다크 배경 위 전경색. DialogClose 의 "X" 글자색과 같은 값이다.</summary>
        static readonly Color Foreground = new Color(0.91f, 0.92f, 0.95f, 1f);
        /// <summary>구 스킨 채움 버튼 스프라이트 — 배경만 갈면 된다.</summary>
        static readonly string[] LegacyFilled = { "Button", "cancel_button" };
        /// <summary>구 스킨 아이콘 버튼 — 그림에 분홍 배경이 박혀 있어 배경을 갈고 글리프를 얹는다.</summary>
        static readonly (string sprite, string glyph, float size)[] LegacyIcon =
        {
            ("end", "X", 16f),
            ("button_send", "▶", 20f),
        };

        /// <summary>베이크 대상 씬. 없는 씬은 건너뛴다.</summary>
        static readonly string[] ScenePaths =
        {
            "Assets/Scenes/MainScene.unity",
            "Assets/Scenes/IntroScene.unity",
        };

        /// <summary>
        /// 이 프로젝트가 실제로 쓰는 불투명 컨트롤 팔레트(씬 실측 — 버튼 31개가 이 값이다).
        /// `normal` 을 0.92로 낮춰 두었기 때문에 `highlighted` 1.00 이 **밝아지는** 호버가 된다 —
        /// 캔버스 렌더러 색이 0~1로 잘려 곱셈만으로는 못 밝히는 문제를 이렇게 풀어 놓았다.
        ///
        /// 스킨 통일 이전부터 ColorTint 이던 컨트롤은 이 값이 아니라 **자기 원래 값**으로 되돌린다
        /// (`ControlSkinOriginals`). NavRail 탭과 팝업 ✕처럼 `normal` 알파가 0인 고스트 버튼을
        /// 불투명하게 덮으면 흰 상자가 나타나기 때문이다(2026-08-19 실측 후 회수).
        /// </summary>
        static ColorBlock DarkStandard => new ColorBlock
        {
            normalColor      = new Color(0.92f, 0.92f, 0.92f, 1.00f),
            highlightedColor = new Color(1.00f, 1.00f, 1.00f, 1.00f),
            pressedColor     = new Color(0.78f, 0.78f, 0.85f, 1.00f),
            selectedColor    = new Color(0.92f, 0.92f, 0.92f, 1.00f),
            disabledColor    = new Color(1.00f, 1.00f, 1.00f, 0.40f),
            colorMultiplier  = 1f,
            fadeDuration     = 0.1f,
        };

        /// <summary>
        /// 팝업 ✕(DialogClose)의 틴트 — 평상시 완전히 투명하고 호버에서 빨갛게 뜨는 고스트 버튼.
        ///
        /// 인스턴스별 스냅숏(ControlSkinOriginals)에서 가져오면 로그창의 두 개만 옛 불투명 값으로
        /// 남는다(9개 중 7개는 이미 이 값이다) — 같은 ✕가 팝업마다 다르게 보이던 원인이라
        /// 규칙으로 승격시킨다. 값은 Dimmers 팝업들이 쓰던 것 그대로다.
        /// </summary>
        static ColorBlock GhostClose => new ColorBlock
        {
            normalColor      = new Color(1.00f, 1.00f, 1.00f, 0.00f),
            highlightedColor = new Color(1.00f, 0.37f, 0.34f, 0.85f),
            pressedColor     = new Color(0.80f, 0.30f, 0.27f, 0.95f),
            selectedColor    = new Color(0.96f, 0.96f, 0.96f, 1.00f),
            disabledColor    = new Color(0.78f, 0.78f, 0.78f, 0.50f),
            colorMultiplier  = 1f,
            fadeDuration     = 0.1f,
        };

        /// <summary>
        /// NavRail 탭 버튼의 틴트 — 평상시 완전히 투명하고 호버에서 살짝 밝아지는 고스트 버튼.
        /// 선택 표시는 배경이 아니라 Selected/AccentBar가 담당하는 설계다.
        ///
        /// ✕와 같은 이유로 규칙이다: 스냅숏(2026-08-19)에는 그 시점의 탭 12개만 있어서
        /// 그 뒤에 생긴 탭(자비스)이 기본값 DarkStandard로 칠해져 혼자 불투명해졌다
        /// (2026-08-26 제보). 앞으로 탭을 더 만들어도 여기서 자동으로 맞는다.
        /// </summary>
        static ColorBlock GhostNav => new ColorBlock
        {
            normalColor      = new Color(1.00f, 1.00f, 1.00f, 0.00f),
            highlightedColor = new Color(1.00f, 1.00f, 1.00f, 0.06f),
            pressedColor     = new Color(1.00f, 1.00f, 1.00f, 0.12f),
            selectedColor    = new Color(1.00f, 1.00f, 1.00f, 0.00f),
            disabledColor    = new Color(1.00f, 1.00f, 1.00f, 0.00f),
            colorMultiplier  = 1f,
            fadeDuration     = 0.1f,
        };

        /// <summary>NavRail/NavButtons 바로 아래의 탭 버튼인가.</summary>
        static bool IsNavRailTab(Transform t)
        {
            var parent = t.parent;
            return parent != null && parent.name == "NavButtons"
                && parent.parent != null && parent.parent.name == "NavRail";
        }

        /// <summary>
        /// 이 컨트롤이 가져야 할 ColorBlock. 팝업 ✕와 NavRail 탭은 규칙,
        /// 원래 ColorTint 였으면 그 값 그대로, 아니면 표준.
        /// </summary>
        static ColorBlock WantedFor(Selectable s)
        {
            // ✕는 스냅숏보다 규칙이 먼저다 — 스냅숏에는 로그창 둘만 옛 불투명 값이라
            // 여기서 걸러 주지 않으면 매 베이크마다 불투명으로 썼다가 되돌리는 헛일을 한다.
            if (s.name == "DialogClose") return GhostClose;
            if (IsNavRailTab(s.transform)) return GhostNav;

            var key = SnapshotPath(s.transform);
            if (!ControlSkinOriginals.WasSpriteSwap.Contains(key)
                && ControlSkinOriginals.Blocks.TryGetValue(key, out var original))
                return original;
            return DarkStandard;
        }

        /// <summary>스냅숏이 쓴 경로 표기 — `Content`/`TotalCanvas` 위로는 올라가지 않는다.</summary>
        static string SnapshotPath(Transform t)
        {
            var s = t.name;
            for (var p = t.parent; p != null && p.name != "Content" && p.name != "TotalCanvas"; p = p.parent)
                s = p.name + "/" + s;
            return s;
        }

        /// <summary>
        /// 진입점. 씬마다 열어 드롭다운 → DialogClose → 그 밖 버튼 → 입력칸 → 라벨 대비 → 중복 ✕ 삭제 순으로 정규화하고,
        /// SelfCheck 통과 후 바뀐 것이 있을 때만 저장한다. 결과는 씬별 개수 리포트로 로그. 실패 시 예외로 중단(해당 씬 저장 안 함).
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Control Skin")]
        public static void Bake()
        {
            var report = new List<string>();

            foreach (var scenePath in ScenePaths)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null) { report.Add($"{scenePath}: 씬 없음 — 건너뜀"); continue; }

                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                int dropdowns = 0, closes = 0, buttons = 0, inputs = 0;

                foreach (var dd in Object.FindObjectsByType<TMP_Dropdown>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (Normalize(dd)) dropdowns++;

                // 배경이 흰색으로 남아 ✕가 보이지 않던 걸 먼저 고친다 — 레거시 ✕ 삭제의 전제다.
                foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (b.name == "DialogClose" && FixDialogClose(b)) closes++;

                foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (b.name != "DialogClose" && NormalizeButton(b)) buttons++;

                foreach (var f in Object.FindObjectsByType<TMP_InputField>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (NormalizeSelectable(f)) inputs++;

                // 다크 배경이 된 컨트롤의 어두운 라벨을 올린다. 구 스킨은 분홍·흰 배경이라
                // 라벨이 어두웠고, 배경만 갈면 다크 위 검은 글자로 묻힌다.
                // 스프라이트 이력이 아니라 현재 배경색을 기준으로 판단해야 이미 바뀐 것도 치유된다.
                int labels = 0;
                foreach (var sel in Object.FindObjectsByType<Selectable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var bg = sel.targetGraphic as Image;
                    if (bg != null && bg.color == DarkControl && LightenLabels(sel.transform)) labels++;
                }

                int deleted = DeleteDuplicateExits();

                SelfCheck(scenePath);

                int changed = dropdowns + closes + buttons + inputs + labels + deleted;
                if (changed > 0)
                {
                    EditorSceneManager.MarkAllScenesDirty();
                    EditorSceneManager.SaveOpenScenes();
                }
                report.Add($"{scenePath}: 드롭다운 {dropdowns} / DialogClose {closes} / 버튼 {buttons} / 입력칸 {inputs} / 라벨대비 {labels} / 중복✕삭제 {deleted}");
            }

            Debug.Log("[ControlSkinBaker] " + string.Join("\n[ControlSkinBaker] ", report));
        }

        /// <summary>드롭다운 하나를 규칙에 맞게 정규화한다. 다른 베이커가 새 드롭다운을 만든 직후 부른다.</summary>
        public static bool Normalize(TMP_Dropdown dd) => NormalizeSelectable(dd);

        /// <summary>
        /// 서브트리의 모든 컨트롤을 정규화한다. **프리팹에서 복제한 UI에 반드시 부를 것** —
        /// 프리팹은 씬과 달리 이 베이크를 받지 않아 구 스킨을 그대로 들고 있고,
        /// 복제하면 씬에 구 스킨이 되살아난다(2026-08-19 실측: CharacterAlert의 확인/취소 2개).
        /// </summary>
        public static void NormalizeTree(Transform root)
        {
            if (root == null) return;

            foreach (var b in root.GetComponentsInChildren<Button>(true))
                if (b.name == "DialogClose") FixDialogClose(b); else NormalizeButton(b);
            foreach (var dd in root.GetComponentsInChildren<TMP_Dropdown>(true)) NormalizeSelectable(dd);
            foreach (var f in root.GetComponentsInChildren<TMP_InputField>(true)) NormalizeSelectable(f);

            // 다크 배경이 된 컨트롤의 어두운 글자를 올린다(배경만 갈면 묻힌다).
            foreach (var sel in root.GetComponentsInChildren<Selectable>(true))
            {
                var bg = sel.targetGraphic as Image;
                if (bg != null && bg.color == DarkControl) LightenLabels(sel.transform);
            }
        }

        /// <summary>Selectable 하나를 ColorTint 로 맞추고 구 스킨 스왑 참조를 비운다.</summary>
        public static bool NormalizeSelectable(Selectable s)
        {
            if (s == null) return false;

            var wanted = WantedFor(s);
            bool needsTransition = s.transition != Selectable.Transition.ColorTint;
            bool needsColors = !Same(s.colors, wanted);
            // ColorTint 에서는 쓰이지 않는 구 스킨 참조다. 남겨 두면 되돌릴 때 다시 튄다.
            var st = s.spriteState;
            bool needsSprites = st.highlightedSprite != null || st.pressedSprite != null
                             || st.selectedSprite != null || st.disabledSprite != null;

            if (!needsTransition && !needsColors && !needsSprites) return false;

            s.transition = Selectable.Transition.ColorTint;
            s.colors = wanted;
            s.spriteState = default;
            Mark(s);
            return true;
        }

        /// <summary>
        /// `DialogClose` 배경이 흰색(1,1,1)이라 거의 흰 "X" 글자가 묻혀 보이지 않았다.
        /// 글자색이 이 프로젝트 표준 전경색인 것으로 보아 배경 다크 지정이 빠진 베이크 누락이다.
        /// </summary>
        static bool FixDialogClose(Button b)
        {
            bool changed = NormalizeSelectable(b);

            var img = b.targetGraphic as Image;
            if (img != null && img.color != DarkControl)
            {
                img.color = DarkControl;
                Mark(img);
                changed = true;
            }

            foreach (var t in b.GetComponentsInChildren<TMP_Text>(true))
                if (t.color != Foreground) { t.color = Foreground; Mark(t); changed = true; }

            return changed;
        }

        /// <summary>구 스킨 버튼을 다크로 갈아입힌다. 채움 버튼은 배경만, 아이콘 버튼은 글리프까지.</summary>
        static bool NormalizeButton(Button b)
        {
            bool changed = NormalizeSelectable(b);

            var img = b.targetGraphic as Image;
            var spriteName = img != null && img.sprite != null ? img.sprite.name : null;
            if (spriteName == null) return changed;

            if (Array.IndexOf(LegacyFilled, spriteName) >= 0)
            {
                ApplyDarkBackground(img);
                return true;
            }

            foreach (var icon in LegacyIcon)
            {
                if (spriteName != icon.sprite) continue;
                ApplyDarkBackground(img);
                AddGlyph(b.transform, icon.glyph, icon.size);
                return true;
            }

            return changed;
        }

        /// <summary>배경 이미지를 RoundedControl(Sliced) + DarkControl 색으로 바꾼다. 스프라이트 에셋이 없으면 예외.</summary>
        static void ApplyDarkBackground(Image img)
        {
            var control = AssetDatabase.LoadAssetAtPath<Sprite>(ControlSpritePath)
                          ?? throw new Exception("스프라이트 없음: " + ControlSpritePath);
            img.sprite = control;
            img.type = Image.Type.Sliced;
            img.color = DarkControl;
            Mark(img);
        }

        /// <summary>아이콘 버튼의 그림 대신 쓸 글리프를 자식 TMP 로 얹는다(멱등).</summary>
        static void AddGlyph(Transform button, string glyph, float size)
        {
            var existing = button.Find("Glyph");
            TMP_Text tmp;
            if (existing != null) tmp = existing.GetComponent<TMP_Text>();
            else
            {
                var go = new GameObject("Glyph", typeof(RectTransform));
                go.transform.SetParent(button, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                tmp = go.AddComponent<TextMeshProUGUI>();
                tmp.raycastTarget = false;   // 클릭은 버튼이 받는다
            }
            if (tmp == null) return;

            // 폰트는 같은 씬의 DialogClose "X" 에서 빌려온다 — 프로젝트가 실제로 쓰는 폰트다.
            // 새로 만든 TextMeshProUGUI 에는 Unity 가 기본 폰트(LiberationSans)를 자동으로 넣으므로
            // null 검사로 가드하면 안 된다. 항상 덮어써야 프로젝트 폰트가 붙는다.
            var donor = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(x => x.name == "DialogClose")
                .Select(x => x.GetComponentInChildren<TMP_Text>(true))
                .FirstOrDefault(x => x != null && x.font != null);
            if (donor != null && tmp.font != donor.font) tmp.font = donor.font;

            tmp.text = glyph;
            tmp.fontSize = size;
            tmp.color = Foreground;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Overflow;
            Mark(tmp);
        }

        /// <summary>
        /// 같은 팝업에 `Alert/DialogClose` 가 있는 레거시 `Alert/Head/Exit` 를 지운다.
        /// 짝이 없는 ✕(TalkingPanel 의 응답 중지 버튼)는 대상이 아니다.
        /// </summary>
        static int DeleteDuplicateExits()
        {
            var doomed = new List<GameObject>();
            foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (b.name != "Exit") continue;
                var head = b.transform.parent;
                if (head == null || head.name != "Head") continue;
                var alert = head.parent;
                if (alert == null || alert.Find("DialogClose") == null) continue;
                doomed.Add(b.gameObject);
            }
            foreach (var go in doomed)
            {
                Debug.Log($"[ControlSkinBaker] 중복 ✕ 삭제: {Path(go.transform)}");
                Object.DestroyImmediate(go);
            }
            return doomed.Count;
        }

        /// <summary>다크 배경 컨트롤의 어두운 글자를 전경색으로 올린다. 이미 밝으면 건드리지 않는다.</summary>
        static bool LightenLabels(Transform root)
        {
            bool changed = false;
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (string.IsNullOrEmpty(t.text)) continue;
                var lum = 0.2126f * t.color.r + 0.7152f * t.color.g + 0.0722f * t.color.b;
                if (lum >= 0.5f) continue;
                t.color = Foreground;
                Mark(t);
                changed = true;
            }
            return changed;
        }

        /// <summary>ColorBlock 값 비교(다섯 색 + 배율·페이드). 멱등 판정에 쓴다.</summary>
        static bool Same(ColorBlock a, ColorBlock b)
            => a.normalColor == b.normalColor && a.highlightedColor == b.highlightedColor
            && a.pressedColor == b.pressedColor && a.selectedColor == b.selectedColor
            && a.disabledColor == b.disabledColor
            && Mathf.Approximately(a.colorMultiplier, b.colorMultiplier)
            && Mathf.Approximately(a.fadeDuration, b.fadeDuration);

        /// <summary>SetDirty + 프리팹 인스턴스면 오버라이드 기록(Record 없이는 씬에 저장되지 않는다).</summary>
        static void Mark(Component c)
        {
            EditorUtility.SetDirty(c);
            if (PrefabUtility.IsPartOfPrefabInstance(c))
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }

        /// <summary>
        /// 열린 씬 전체를 검증 — 모든 드롭다운/버튼/입력칸이 ColorTint이고 구 스킨 스프라이트 참조·구 스킨 배경이 없는지,
        /// 다크 배경 위 글자 휘도가 0.5 이상인지, Glyph 문자가 폰트(원본 .ttf)에 있는지. 실패 시 예외.
        /// </summary>
        static void SelfCheck(string scenePath)
        {
            foreach (var s in Object.FindObjectsByType<Selectable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!(s is TMP_Dropdown) && !(s is Button) && !(s is TMP_InputField)) continue;
                var path = Path(s.transform);

                if (s.transition != Selectable.Transition.ColorTint)
                    throw new Exception($"SelfCheck: {scenePath} {path} 가 ColorTint 가 아님 → 상태가 바뀌면 배경이 구 스킨으로 갈아끼워진다");

                var st = s.spriteState;
                if (st.highlightedSprite != null || st.pressedSprite != null || st.selectedSprite != null || st.disabledSprite != null)
                    throw new Exception($"SelfCheck: {scenePath} {path} 에 구 스킨 스프라이트 참조가 남아 있다");

                var img = s.targetGraphic as Image;
                if (img == null || img.sprite == null) continue;

                if (Array.IndexOf(LegacyFilled, img.sprite.name) >= 0 || LegacyIcon.Any(i => i.sprite == img.sprite.name))
                    throw new Exception($"SelfCheck: {scenePath} {path} 가 아직 구 스킨 '{img.sprite.name}' 을 쓴다");
            }

            // 다크 배경 위에 어두운 글자가 남으면 사실상 보이지 않는다.
            // DialogClose(흰 배경 + 흰 글자)와 ok/cancel(다크 배경 + 검은 글자)이 실제로 이렇게 났다.
            foreach (var sel in Object.FindObjectsByType<Selectable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var bg = sel.targetGraphic as Image;
                if (bg == null || bg.color != DarkControl) continue;
                foreach (var t in sel.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (string.IsNullOrEmpty(t.text)) continue;
                    var lum = 0.2126f * t.color.r + 0.7152f * t.color.g + 0.0722f * t.color.b;
                    if (lum < 0.5f)
                        throw new Exception($"SelfCheck: {scenePath} {Path(t.transform)} 의 글자가 다크 배경 위에서 너무 어둡다 " +
                                            $"(휘도 {lum:F2}) → 배경에 묻혀 보이지 않는다");
                }
            }

            // 글리프가 폰트에 없으면 두부(□)로 그려진다 — 조용히 넘기면 실앱에서야 드러난다.
            foreach (var t in Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name != "Glyph" || t.font == null) continue;
                foreach (var ch in t.text)
                    if (!FontHas(t.font, ch))
                        throw new Exception($"SelfCheck: {scenePath} {Path(t.transform)} 의 글리프 '{ch}'(U+{(int)ch:X4}) 가 폰트 " +
                                            $"'{t.font.name}' 에 없다 → 두부로 그려진다");
            }
        }

        /// <summary>
        /// 폰트가 글자를 그릴 수 있는지 확인한다.
        /// 이 프로젝트의 폰트 에셋은 Dynamic 이라 문자 테이블이 비어 있다 — `TMP_FontAsset.HasCharacter`는
        /// 아직 굽지 않은 글자에 대해 ASCII 조차 false 를 돌려준다. 원본 .ttf 에 직접 물어야 한다.
        /// </summary>
        static bool FontHas(TMP_FontAsset font, char ch)
        {
            if (font == null) return false;
            if (font.sourceFontFile != null) return font.sourceFontFile.HasCharacter(ch);
            return font.HasCharacter(ch);   // 정적 에셋(기본 폰트 등)은 테이블이 곧 답이다
        }

        /// <summary>씬 루트부터의 전체 경로(로그·예외 메시지용). SnapshotPath와 달리 끝까지 올라간다.</summary>
        static string Path(Transform t)
        {
            var s = t.name;
            for (var p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
            return s;
        }
    }
}
