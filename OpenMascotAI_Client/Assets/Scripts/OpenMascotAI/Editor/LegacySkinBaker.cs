using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.Layout;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 구버전 디자인 잔해 정리 베이크(멱등) — 2026-08-20 전수 조사 결과(스킨 베이크가 닿지 않던 세 갈래).
    ///  ① 캡처 갤러리: `TotalCanvas/CapturePanel`(빌트인 UISprite 회색)과 런타임 Instantiate되는 `CapturePrefab`
    ///     (빌트인 흰 버튼 + 진회색 "X")을 다크(RoundedWindow/RoundedControl + UiTheme)로.
    ///  ② 로그 창 안 모달 `LogPanel/{AllDeleteAlert,FeedbackAlert}`: 08-11 1차 다크화의 Surface 팔레트·불투명 루트를
    ///     표준 팝업(`Dimmers/AlartDimmerReset`)의 외관(RoundedWindow 패널·헤더 띠·반투명 딤)으로 통일(크기는 유지).
    ///  ③ 프리팹 원본(`AlartDimmer Variant`·`DownLoad`·`SettingInput`·`DropDown`)은 구 스킨이고 씬 인스턴스만 오버라이드로
    ///     가려져 있어 **새 인스턴스를 만들 때마다 구 디자인이 되살아났다**(CharacterAlert 사례). 대표 씬 인스턴스의 외관을
    ///     프리팹 에셋에 써 넣어 기본값을 다크로 만든다 — 오버라이드와 같은 값이라 기존 인스턴스 외관은 변하지 않는다.
    /// </summary>
    public static class LegacySkinBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string ControlSpritePath = "Assets/UI/Baked/RoundedControl.png";
        const string WindowSpritePath = "Assets/UI/Baked/RoundedWindow.png";
        const string CapturePrefabPath = "Assets/Prefabs/Capture/CapturePrefab.prefab";

        /// <summary>프리팹 원본 ← 대표 씬 인스턴스(이름). 인스턴스는 제거된 자식이 없는 "온전한" 것을 고른다.</summary>
        static readonly (string prefab, string instanceName)[] PrefabOriginals =
        {
            ("Assets/Prefabs/AlartDimmer Variant.prefab", "AlartDimmerReset"),
            ("Assets/Prefabs/DownLoad.prefab", "VadToggle"),
            ("Assets/Prefabs/SettingInput.prefab", "UserName"),
            ("Assets/Prefabs/UiObject/DropDown.prefab", "UserGender"),
        };

        /// <summary>구 스킨 스프라이트 이름 — 베이크 후 위 프리팹 원본 어디에도 남아 있으면 안 된다.</summary>
        static readonly string[] LegacySpriteNames =
        { "Button", "cancel_button", "panel_alert", "panel_alert_head", "dropdown_background", "dropdown_content", "dropdown_hover", "dropdown_disable", "input_normal", "end", "button_send" };

        /// <summary>ControlSkinBaker.DarkStandard와 같은 값(씬 버튼 31개 실측 팔레트).</summary>
        static ColorBlock DarkStandard => new ColorBlock
        {
            normalColor = new Color(0.92f, 0.92f, 0.92f, 1f), highlightedColor = Color.white,
            pressedColor = new Color(0.78f, 0.78f, 0.85f, 1f), selectedColor = new Color(0.92f, 0.92f, 0.92f, 1f),
            disabledColor = new Color(1f, 1f, 1f, 0.4f), colorMultiplier = 1f, fadeDuration = 0.1f,
        };

        [MenuItem("Tools/OpenMascotAI/Bake Legacy Skin Remnants")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var control = AssetDatabase.LoadAssetAtPath<Sprite>(ControlSpritePath) ?? throw new Exception("스프라이트 없음: " + ControlSpritePath);
            var window = AssetDatabase.LoadAssetAtPath<Sprite>(WindowSpritePath) ?? throw new Exception("스프라이트 없음: " + WindowSpritePath);
            var totalCanvas = FindInScene("GUI")?.Find("TotalCanvas") ?? throw new Exception("GUI/TotalCanvas 없음");

            // ① 캡처 갤러리
            var capturePanel = totalCanvas.Find("CapturePanel") ?? throw new Exception("TotalCanvas/CapturePanel 없음");
            BakeCapturePanel(capturePanel, window);
            BakeCapturePrefab(control);
            // 큰 미리보기(씬 루트 CaptureBigView): 흰 반투명 딤 + 빌트인 흰 100px 버튼 "X" → 표준 딤 + 다크 컨트롤.
            var bigView = FindInScene("CaptureBigView") ?? throw new Exception("CaptureBigView 없음");
            BakeCaptureBigView(bigView, control);

            // ② 로그 창 모달 — 외관만 복사(크기·위치는 창 안 배치 그대로)
            var darkSrc = totalCanvas.Find("Dimmers/AlartDimmerReset") ?? throw new Exception("Dimmers/AlartDimmerReset 없음");
            var logPanel = totalCanvas.Find("LogPanel") ?? throw new Exception("TotalCanvas/LogPanel 없음");
            foreach (var n in new[] { "AllDeleteAlert", "FeedbackAlert" })
            {
                var modal = logPanel.Find(n) ?? throw new Exception("LogPanel/" + n + " 없음");
                CharacterUiBaker.CopyPopupSkin(darkSrc, modal, copyRects: false);
            }

            // ③ 프리팹 원본 다크 기본값 — 대표 인스턴스의 외관을 에셋에 기록
            foreach (var (prefab, instanceName) in PrefabOriginals)
            {
                var inst = FindPrefabInstance(prefab, instanceName) ?? throw new Exception("대표 인스턴스 없음: " + instanceName + " (" + prefab + ")");
                DarkenPrefabFromInstance(prefab, inst);
            }

            SelfCheck(totalCanvas, control, window);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[LegacySkinBaker] 완료 — CapturePanel / CapturePrefab / LogPanel 모달 2 / 프리팹 원본 4");
        }

        // ── ① 캡처 갤러리 ────────────────────────────────────────────────
        static void BakeCapturePanel(Transform panel, Sprite window)
        {
            var img = panel.GetComponent<Image>();
            if (img != null)
            {
                // 투명 데스크톱 위에 떠 있는 띠 — 창과 같은 둥근 다크 배경, 살짝 비치게.
                img.sprite = window; img.type = Image.Type.Sliced;
                img.color = new Color(UiTheme.Background.r, UiTheme.Background.g, UiTheme.Background.b, 0.94f);
            }
            // 큰 미리보기 닫기 버튼 등 하위 컨트롤은 공통 스킨 규칙으로.
            ControlSkinBaker.NormalizeTree(panel);
        }

        static void BakeCaptureBigView(Transform bigView, Sprite control)
        {
            var dim = bigView.GetComponent<Image>();
            if (dim != null) { dim.sprite = null; dim.color = new Color(0f, 0f, 0f, 0.55f); }   // 표준 팝업 딤과 같은 값
            var exit = bigView.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "BigViewExitButton")
                       ?? throw new Exception("CaptureBigView/…/BigViewExitButton 없음");
            var img = exit.GetComponent<Image>();
            if (img != null) { img.sprite = control; img.type = Image.Type.Sliced; img.color = UiTheme.Surface; }
            exit.transition = Selectable.Transition.ColorTint; exit.colors = DarkStandard; exit.spriteState = new SpriteState();
            foreach (var t in exit.GetComponentsInChildren<TMP_Text>(true)) t.color = UiTheme.TextPrimary;
        }

        static void BakeCapturePrefab(Sprite control)
        {
            var root = PrefabUtility.LoadPrefabContents(CapturePrefabPath);
            try
            {
                var btn = root.transform.Find("Button") ?? throw new Exception("CapturePrefab/Button 없음");
                var img = btn.GetComponent<Image>();
                if (img != null) { img.sprite = control; img.type = Image.Type.Sliced; img.color = UiTheme.Surface; }
                var b = btn.GetComponent<Button>();
                if (b != null) { b.transition = Selectable.Transition.ColorTint; b.colors = DarkStandard; b.spriteState = new SpriteState(); }
                foreach (var t in btn.GetComponentsInChildren<TMP_Text>(true)) t.color = UiTheme.TextPrimary;
                PrefabUtility.SaveAsPrefabAsset(root, CapturePrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // ── ③ 프리팹 원본 ←  대표 인스턴스 ──────────────────────────────────
        static Transform FindPrefabInstance(string prefabPath, string instanceName)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) ?? throw new Exception("프리팹 없음: " + prefabPath);
            var candidates = new List<Transform>();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!PrefabUtility.IsPartOfPrefabInstance(t.gameObject)) continue;
                // 설정 행(VadToggle·UserName·UserGender)은 탭 프리팹 인스턴스 안에 중첩된 인스턴스다 — Outermost가 아니라 Nearest 루트로 본다.
                if (PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject) != t.gameObject) continue;
                if (PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject) == asset) candidates.Add(t);
            }
            // 이름이 맞는 인스턴스를 우선하되(인스턴스 루트 이름이 자식 이름과 다를 수 있다), 없으면 같은 프리팹의 아무 인스턴스 —
            // 스킨 오버라이드는 ControlSkinBaker가 모든 인스턴스에 같은 규칙으로 넣었으므로 대표성은 같다.
            var pick = candidates.FirstOrDefault(c => c.name == instanceName) ?? candidates.FirstOrDefault();
            if (pick != null) Debug.Log("[LegacySkinBaker] " + System.IO.Path.GetFileName(prefabPath) + " ← 대표 인스턴스 " + pick.name + " (후보 " + candidates.Count + ")");
            return pick;
        }

        /// <summary>
        /// 프리팹 에셋의 같은 경로 노드에 인스턴스의 외관(Image 스프라이트·색·타입, TMP 색·폰트, Selectable 전환·색)을 기록한다.
        /// 텍스트 내용·크기·위치·활성 상태는 건드리지 않는다(인스턴스마다 다르다).
        /// </summary>
        static void DarkenPrefabFromInstance(string prefabPath, Transform instance)
        {
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                foreach (var p in root.GetComponentsInChildren<Transform>(true))
                {
                    var rel = CharacterUiBaker.RelPath(root.transform, p);
                    var s = rel.Length == 0 ? instance : instance.Find(rel);
                    if (s == null) continue;
                    var si = s.GetComponent<Image>(); var pi = p.GetComponent<Image>();
                    if (si != null && pi != null) { pi.sprite = si.sprite; pi.color = si.color; pi.type = si.type; pi.fillCenter = si.fillCenter; pi.pixelsPerUnitMultiplier = si.pixelsPerUnitMultiplier; }
                    var st = s.GetComponent<TMP_Text>(); var pt = p.GetComponent<TMP_Text>();
                    if (st != null && pt != null) { pt.color = st.color; pt.font = st.font; }
                    var ss = s.GetComponent<Selectable>(); var ps = p.GetComponent<Selectable>();
                    if (ss != null && ps != null) { ps.transition = ss.transition; ps.colors = ss.colors; ps.spriteState = ss.spriteState; }
                }
                // 대표 인스턴스에서 제거된 자식(예: SettingInput의 Button — UserName 인스턴스는 버튼을 뗐다)은 위 복사가 못 닿는다 →
                // 구 스킨 스프라이트를 쓰는 노드는 ControlSkinBaker와 같은 규칙으로 직접 다크화한다.
                NormalizeLegacyLeftovers(root.transform);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void NormalizeLegacyLeftovers(Transform root)
        {
            var control = AssetDatabase.LoadAssetAtPath<Sprite>(ControlSpritePath);
            var window = AssetDatabase.LoadAssetAtPath<Sprite>(WindowSpritePath);
            foreach (var img in root.GetComponentsInChildren<Image>(true))
            {
                var n = img.sprite != null ? img.sprite.name : "";
                if (n == "panel_alert") { img.sprite = window; img.type = Image.Type.Sliced; img.color = UiTheme.Background; }
                else if (n == "panel_alert_head") { img.sprite = window; img.type = Image.Type.Sliced; img.color = UiTheme.TitleBar; }
                else if (Array.IndexOf(LegacySpriteNames, n) >= 0) { img.sprite = control; img.type = Image.Type.Sliced; img.color = UiTheme.Surface; }
                else continue;
                // 배경이 다크가 됐으니 그 위 어두운 라벨은 밝힌다(구 스킨은 분홍·흰 배경 + 어두운 글자).
                foreach (var t in img.GetComponentsInChildren<TMP_Text>(true))
                    if (t.color.maxColorComponent < 0.5f) t.color = UiTheme.TextPrimary;
            }
            foreach (var sel in root.GetComponentsInChildren<Selectable>(true))
                if (sel.transition == Selectable.Transition.SpriteSwap)
                { sel.transition = Selectable.Transition.ColorTint; sel.colors = DarkStandard; sel.spriteState = new SpriteState(); }
        }

        // ── 검사 ────────────────────────────────────────────────────────
        static void SelfCheck(Transform totalCanvas, Sprite control, Sprite window)
        {
            var panelImg = totalCanvas.Find("CapturePanel")?.GetComponent<Image>() ?? throw new Exception("SelfCheck: CapturePanel Image 없음");
            if (panelImg.sprite != window) throw new Exception("SelfCheck: CapturePanel 배경이 RoundedWindow가 아님");

            var cap = AssetDatabase.LoadAssetAtPath<GameObject>(CapturePrefabPath) ?? throw new Exception("SelfCheck: CapturePrefab 없음");
            var capBtn = cap.transform.Find("Button") ?? throw new Exception("SelfCheck: CapturePrefab/Button 없음");
            if (capBtn.GetComponent<Image>()?.sprite != control) throw new Exception("SelfCheck: CapturePrefab/Button 배경이 RoundedControl이 아님");
            var capTxt = capBtn.GetComponentInChildren<TMP_Text>(true);
            if (capTxt != null && capTxt.color.r < 0.8f) throw new Exception("SelfCheck: CapturePrefab X 글자가 어둡다(다크 배경에 묻힌다)");

            var bigExit = FindInScene("CaptureBigView")?.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == "BigViewExitButton")
                          ?? throw new Exception("SelfCheck: CaptureBigView/BigViewExitButton 없음");
            if (bigExit.GetComponent<Image>()?.sprite != control) throw new Exception("SelfCheck: BigViewExitButton 배경이 RoundedControl이 아님");
            if (bigExit.transition == Selectable.Transition.SpriteSwap) throw new Exception("SelfCheck: BigViewExitButton SpriteSwap 잔존");

            var darkSrc = totalCanvas.Find("Dimmers/AlartDimmerReset");
            var srcAlert = darkSrc.Find("Alert").GetComponent<Image>();
            foreach (var n in new[] { "AllDeleteAlert", "FeedbackAlert" })
            {
                var m = totalCanvas.Find("LogPanel/" + n) ?? throw new Exception("SelfCheck: LogPanel/" + n + " 없음");
                var a = m.Find("Alert")?.GetComponent<Image>() ?? throw new Exception("SelfCheck: " + n + "/Alert Image 없음");
                if (a.sprite != srcAlert.sprite || ColorDiffers(a.color, srcAlert.color)) throw new Exception("SelfCheck: " + n + "/Alert 외관이 표준 팝업과 다름");
                var r = m.GetComponent<Image>(); var sr = darkSrc.GetComponent<Image>();
                if (r != null && sr != null && (r.sprite != sr.sprite || ColorDiffers(r.color, sr.color))) throw new Exception("SelfCheck: " + n + " 딤 외관이 표준 팝업과 다름");
            }

            foreach (var (prefab, _) in PrefabOriginals)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(prefab) ?? throw new Exception("SelfCheck: 프리팹 없음 " + prefab);
                foreach (var img in go.GetComponentsInChildren<Image>(true))
                    if (img.sprite != null && Array.IndexOf(LegacySpriteNames, img.sprite.name) >= 0)
                        throw new Exception("SelfCheck: 프리팹 원본에 구 스킨 스프라이트 잔존: " + prefab + " / " + img.name + " / " + img.sprite.name);
                foreach (var sel in go.GetComponentsInChildren<Selectable>(true))
                    if (sel.transition == Selectable.Transition.SpriteSwap)
                        throw new Exception("SelfCheck: 프리팹 원본에 SpriteSwap 잔존: " + prefab + " / " + sel.name);
            }
        }

        static bool ColorDiffers(Color a, Color b)
            => Mathf.Abs(a.r - b.r) > 0.01f || Mathf.Abs(a.g - b.g) > 0.01f || Mathf.Abs(a.b - b.b) > 0.01f || Mathf.Abs(a.a - b.a) > 0.01f;

        static Transform FindInScene(string rootName)
        {
            foreach (var r in SceneManager_GetRoots()) if (r.name == rootName) return r.transform;
            return null;
        }

        static IEnumerable<GameObject> SceneManager_GetRoots()
            => UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
    }
}
