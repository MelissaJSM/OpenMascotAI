// ──────────────────────────────────────────────────────────────────────────────
// Editor/StatusLightsBaker.cs
// MainScene StatusPanel의 표시등 5개(리얼톡·VAD·생각·서버·자비스)에 StatusIconBaker가 구운 스프라이트를 배선하고
// 자비스 표시등을 신설·정렬한 뒤 StatusLights 컴포넌트에 Image 참조를 채우는 베이커.
// 메뉴 Tools/OpenMascotAI/Bake Status Lights 또는 -executeMethod ...StatusLightsBaker.Bake. 멱등(있으면 재사용, 같으면 안 바꿈).
// 선행 = StatusIconBaker(아이콘 PNG). 런타임 색 구동은 StatusLights, 화면 배치는 StatusDock.
// EN: Scene baker that assigns the baked status glyphs to the five status-light Images (creating the
//     Jarvis light by cloning WSDetector), resets their start color to Off, widens StatusPanel and
//     wires StatusLights. Idempotent; requires StatusIconBaker output.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using OpenMascotAI.GUI;
using OpenMascotAI.Layout;
using Object = UnityEngine.Object;

using OpenMascotAI.GUI.Widgets;
namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 상태등 베이크(멱등) — 아이콘 교체 + 자비스 표시등 신설 + 색 구동 배선.
    ///
    /// 표시등은 StatusPanel의 자식들이고 배치는 StatusDock이 자식 수에 맞춰 계산하므로,
    /// 자식을 하나 더 넣으면 가로 나열이 알아서 다섯 칸이 된다.
    ///
    /// 아이콘은 StatusIconBaker가 그려 둔 도형(흰색 알파)을 쓰고, 상태는 색으로만 구분한다 —
    /// 색을 쓰는 주체는 StatusLights 하나다(예전엔 네 컴포넌트가 각자 스프라이트를 갈아끼웠다).
    /// 그래서 이 베이커는 옛 구동 코드가 남겨 둔 스프라이트 참조를 새 도형으로 덮어써야 한다.
    /// </summary>
    public static class StatusLightsBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string PanelName = "StatusPanel";
        const string IconDir = "Assets/UI/Baked/Status";
        /// <summary>자비스 표시등 오브젝트 이름(StatusPanel 마지막 자식).</summary>
        public const string JarvisLightName = "JarvisDetector";

        /// <summary>표시등 이름 → 아이콘 파일. 순서가 곧 화면 왼쪽→오른쪽 순서다.</summary>
        static readonly (string Light, string Icon)[] Lights =
        {
            ("RealDetector", "status_realtalk"),
            ("VADDetector", "status_vad"),
            ("ThinkDetector", "status_think"),
            ("WSDetector", "status_server"),
            (JarvisLightName, "status_jarvis"),
        };

        /// <summary>
        /// MainScene을 열어 자비스 표시등 확보 → 표시등 순서·스프라이트·꺼짐 색 → StatusLights 배선 → 패널 폭 → SelfCheck → 저장.
        /// 아이콘 PNG가 없으면 예외로 중단(StatusIconBaker 먼저).
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Status Lights")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var panel = FindInScene(scene, PanelName) ?? throw new Exception(PanelName + " 없음");

            // 자비스 표시등이 없으면 기존 표시등을 복제해 만든다 — 크기·앵커·CanvasGroup을
            // 그대로 물려받아야 StatusDock의 배치 전제(pivot/anchor (0,0))가 유지된다.
            var jarvis = panel.Find(JarvisLightName);
            if (jarvis == null)
            {
                var src = panel.Find("WSDetector") ?? throw new Exception("복제 원본(WSDetector) 없음");
                var go = Object.Instantiate(src.gameObject, panel);
                go.name = JarvisLightName;
                jarvis = go.transform;
            }
            jarvis.SetAsLastSibling();

            var images = new Image[Lights.Length];
            for (int i = 0; i < Lights.Length; i++)
            {
                var t = panel.Find(Lights[i].Light) ?? throw new Exception(PanelName + "/" + Lights[i].Light + " 없음");
                t.SetSiblingIndex(i);
                var img = t.GetComponent<Image>() ?? throw new Exception(Lights[i].Light + "에 Image 없음");
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{IconDir}/{Lights[i].Icon}.png")
                             ?? throw new Exception($"아이콘 없음: {Lights[i].Icon} — StatusIconBaker를 먼저 실행하라");
                if (img.sprite != sprite) { img.sprite = sprite; MarkChanged(img); }
                // 시작 색은 꺼짐 — 첫 LateUpdate 전에 흰 사각형이 번쩍이지 않게.
                var off = StatusLightPalette.For(StatusLightState.Off);
                if (img.color != off) { img.color = off; MarkChanged(img); }
                images[i] = img;
            }

            var host = panel.GetComponent<StatusLights>() ?? panel.gameObject.AddComponent<StatusLights>();
            host.RealTalk = images[0]; host.Vad = images[1]; host.Think = images[2];
            host.Server = images[3]; host.Jarvis = images[4];
            MarkChanged(host);

            // 표시등이 늘었으니 패널 폭도 늘려 둔다(StatusDock이 화면 배치를 하지만,
            // 에디터에서 보이는 패널 자체가 잘려 있으면 다음 사람이 헷갈린다).
            var prt = (RectTransform)panel;
            var cell = ((RectTransform)panel.GetChild(0)).rect.size;
            float wanted = Lights.Length * cell.x + (Lights.Length - 1) * UiTheme.DockSpacing;
            if (!Mathf.Approximately(prt.sizeDelta.x, wanted))
            {
                prt.sizeDelta = new Vector2(wanted, prt.sizeDelta.y);
                MarkChanged(prt);
            }

            SelfCheck(panel, host);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log($"[StatusLightsBaker] OK — 표시등 {Lights.Length}개 (자비스 포함), 색 구동은 StatusLights");
        }

        /// <summary>
        /// 저장 전 자가 검증 — 자식 수·순서·아이콘 이름·시작 색, StatusDock 전제(pivot/anchor 0,0), StatusLights 5필드 배선,
        /// 아이콘 5개가 서로 다른지. 어긋나면 예외.
        /// </summary>
        static void SelfCheck(Transform panel, StatusLights host)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }

            Must(panel.childCount == Lights.Length,
                $"StatusPanel 자식이 {panel.childCount}개 (기대 {Lights.Length}) — StatusDock이 그만큼 배치한다");

            var off = StatusLightPalette.For(StatusLightState.Off);
            for (int i = 0; i < Lights.Length; i++)
            {
                var t = panel.GetChild(i);
                Must(t.name == Lights[i].Light, $"{i}번 표시등이 {t.name} (기대 {Lights[i].Light})");
                var img = t.GetComponent<Image>();
                Must(img != null && img.sprite != null, $"{t.name}: 아이콘이 비었다");
                Must(img.sprite.name == Lights[i].Icon, $"{t.name}: 아이콘이 {img.sprite.name} (기대 {Lights[i].Icon})");
                Must(img.color == off, $"{t.name}: 시작 색이 꺼짐이 아니다");

                var rt = (RectTransform)t;
                Must(rt.pivot == Vector2.zero && rt.anchorMin == Vector2.zero && rt.anchorMax == Vector2.zero,
                    $"{t.name}: pivot/anchor가 (0,0)이 아니다 — StatusDock의 배치 전제가 깨진다");
            }

            foreach (var (name, img) in new[]
                     {
                         ("RealTalk", host.RealTalk), ("Vad", host.Vad), ("Think", host.Think),
                         ("Server", host.Server), ("Jarvis", host.Jarvis),
                     })
            {
                Must(img != null, $"StatusLights.{name} 미배선");
                Must(img.transform.parent == panel, $"StatusLights.{name}이 StatusPanel 밖을 가리킨다");
            }

            // 아이콘 다섯이 서로 달라야 한다 — 같은 도형이 두 자리에 들어가면 상태를 못 읽는다.
            for (int i = 0; i < Lights.Length; i++)
            for (int j = i + 1; j < Lights.Length; j++)
                Must(panel.GetChild(i).GetComponent<Image>().sprite
                     != panel.GetChild(j).GetComponent<Image>().sprite,
                    $"{Lights[i].Light}와 {Lights[j].Light}가 같은 아이콘을 쓴다");
        }

        /// <summary>씬 전체(비활성 포함)에서 이름이 name인 첫 트랜스폼. 없으면 null.</summary>
        static Transform FindInScene(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t;
            return null;
        }

        /// <summary>변경을 dirty로 표시하고, 프리팹 인스턴스 안의 컴포넌트면 오버라이드로 기록한다.</summary>
        static void MarkChanged(Object o)
        {
            EditorUtility.SetDirty(o);
            if (o is Component c && PrefabUtility.IsPartOfPrefabInstance(c))
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }
    }
}
