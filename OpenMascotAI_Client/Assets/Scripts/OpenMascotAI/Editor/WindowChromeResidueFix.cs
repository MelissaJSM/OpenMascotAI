using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 창 크롬 아래 남은 구 라이트 스킨 잔재 제거(2026-08-22 빌드 실측): 설정·로그·매핑 창의 루트 Image(흰 screen.png)와
    /// 자식 Outline(흰 UISprite)이 켜진 채 ChromeBg 밑에 깔려 있어, 알파 1에선 가려져 안 보이지만 WindowAnimator 페이드 중에는
    /// 비쳐 나와 창 영역이 밝은 베일/흰색으로 번쩍였다. 루트 Image는 알파 0으로(레이캐스트 대상은 유지 — DraggableWindow의
    /// 이벤트 수신 경로), Outline은 비활성. 프리팹 원본(SidePanel.prefab)은 알림 다이얼로그 변형이 배경으로 쓰므로 건드리지 않는다.
    /// 헤드리스: -batchmode -quit -executeMethod OpenMascotAI.EditorTools.WindowChromeResidueFix.Apply
    /// </summary>
    public static class WindowChromeResidueFix
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        static readonly string[] Windows = { "SettingPanel", "LogPanel", "CharacterMappingPanel" };

        [MenuItem("Tools/OpenMascotAI/Fix Window Chrome Residue (white root/Outline)")]
        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var canvas = GameObject.Find("GUI/TotalCanvas")?.transform ?? GameObject.Find("TotalCanvas")?.transform;
            if (canvas == null) { Debug.LogError("[WindowChromeResidueFix] TotalCanvas 없음"); if (Application.isBatchMode) EditorApplication.Exit(1); return; }
            int changed = 0;
            foreach (var name in Windows)
            {
                var win = canvas.Find(name);
                if (win == null) { Debug.LogWarning("[WindowChromeResidueFix] " + name + " 없음"); continue; }
                var img = win.GetComponent<Image>();
                if (img != null && img.color.a > 0f)
                {
                    var c = img.color; c.a = 0f; img.color = c; changed++;
                    // 프리팹 인스턴스(설정·로그)는 프로퍼티 대입만으론 오버라이드가 기록되지 않는다 — 명시적으로 기록.
                    PrefabUtility.RecordPrefabInstancePropertyModifications(img); EditorUtility.SetDirty(img);
                    Debug.Log("[WindowChromeResidueFix] " + name + " 루트 Image 알파 0 (sprite=" + (img.sprite ? img.sprite.name : "none") + ", raycast 유지=" + img.raycastTarget + ")");
                }
                var outline = win.Find("Outline");
                if (outline != null && outline.gameObject.activeSelf)
                {
                    outline.gameObject.SetActive(false); changed++;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(outline.gameObject); EditorUtility.SetDirty(outline.gameObject);
                    Debug.Log("[WindowChromeResidueFix] " + name + "/Outline 비활성");
                }
            }
            changed += FixGhostButtonSelectedColor();
            if (changed > 0) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
            Debug.Log("[WindowChromeResidueFix] 변경 " + changed + "건");
        }

        /// <summary>
        /// 고스트 버튼(normal 틴트 알파 0 — 창 ✕·NavRail 탭·팝업 ✕)의 Selected 색이 기본값(0.96,0.96,0.96,1)이면 normal과 같게 맞춘다
        /// (2026-08-22 빌드 실측): 클릭하면 EventSystem 선택 상태가 되어 흰 스프라이트가 거의 불투명 흰색으로 드러난다 — 창 ✕는
        /// 클릭 직후 Hide가 시작되므로 닫힘 페이드 내내 흰 상자가 보이고, 선택이 남아 있으면 다음 OnEnable에서도 Selected로 복원된다.
        /// </summary>
        static int FixGhostButtonSelectedColor()
        {
            int n = 0;
            foreach (var sel in Resources.FindObjectsOfTypeAll<Selectable>())
            {
                if (sel == null || !sel.gameObject.scene.IsValid() || EditorUtility.IsPersistent(sel)) continue;   // 씬 객체만(프리팹 에셋 제외)
                if (sel.transition != Selectable.Transition.ColorTint) continue;
                var c = sel.colors;
                if (c.normalColor.a > 0.001f || c.selectedColor.a <= 0.001f) continue;
                c.selectedColor = c.normalColor;
                sel.colors = c;
                PrefabUtility.RecordPrefabInstancePropertyModifications(sel); EditorUtility.SetDirty(sel);
                n++;
                Debug.Log("[WindowChromeResidueFix] 고스트 버튼 Selected→Normal: " + Path(sel.transform));
            }
            return n;
        }

        static string Path(Transform t) { var s = t.name; while (t.parent != null) { t = t.parent; s = t.name + "/" + s; } return s; }
    }
}
