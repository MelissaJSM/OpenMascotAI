using System;
using OpenMascotAI.GUI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 로그창 툴바 배치 베이크(멱등).
    ///
    /// '전체 삭제'는 툴바 **왼쪽 끝**에 붙어 있었다(왼쪽 앵커, 좌 여백 12px). 툴바에 다른
    /// 항목이 없어서 창을 넓히면 버튼만 왼쪽에 덩그러니 남고 오른쪽이 통째로 비었다
    /// (2026-08-26 제보). 파괴적 액션은 오른쪽 끝에 두는 편이 이 앱의 다른 창(설정 행의
    /// 버튼, 대화 상자 하단)과도 결이 맞는다.
    ///
    /// 오른쪽 앵커로 바꾸므로 창을 리사이즈해도 오른쪽 끝에서 같은 여백을 유지한다.
    /// 크기(96×28)와 세로 중앙 정렬은 그대로 둔다.
    /// </summary>
    public static class LogToolbarBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string ButtonPath = "GUI/TotalCanvas/LogPanel/ToolBar/AllDeleteButton";

        /// <summary>툴바 가장자리 여백(px). 옮기기 전 왼쪽 여백과 같은 값이라 시각적 무게가 유지된다.</summary>
        const float EdgeInset = 12f;

        [MenuItem("Tools/OpenMascotAI/Bake Log Toolbar")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var button = FindInScene(scene, ButtonPath) ?? throw new Exception(ButtonPath + " 없음");
            var toolbar = button.parent as RectTransform ?? throw new Exception("ToolBar가 RectTransform이 아님");

            // 레이아웃 그룹이 붙으면 앵커 대신 그쪽이 자리를 정한다 — 조용히 무시되지 않도록 세운다.
            if (toolbar.GetComponent<LayoutGroup>() != null)
                throw new Exception("ToolBar에 LayoutGroup이 생겼다 — 앵커 배치가 무시되므로 이 베이커를 고쳐라");

            var rt = (RectTransform)button;
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-EdgeInset, 0f);
            MarkChanged(rt);

            SelfCheck(rt, toolbar);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log($"[LogToolbarBaker] OK — 전체 삭제 버튼을 오른쪽으로 (여백 {EdgeInset}px, 크기 {rt.sizeDelta})");
        }

        static void SelfCheck(RectTransform button, RectTransform toolbar)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }

            Must(Mathf.Approximately(button.anchorMin.x, 1f) && Mathf.Approximately(button.anchorMax.x, 1f),
                "버튼이 오른쪽 앵커가 아님 — 창을 넓히면 다시 왼쪽에 남는다");
            Must(Mathf.Approximately(button.pivot.x, 1f), "피벗이 오른쪽이 아님 — 여백 계산이 어긋난다");
            Must(Mathf.Approximately(button.anchoredPosition.x, -EdgeInset), $"오른쪽 여백이 {EdgeInset}px가 아님");
            Must(button.sizeDelta.x > 0f && button.sizeDelta.y > 0f, $"버튼 크기가 비정상: {button.sizeDelta}");
            Must(button.GetComponent<Button>() != null, "AllDeleteButton에 Button이 없다");

            // 툴바는 가로 스트레치라 폭이 창을 따라간다 — 최소 창에서도 버튼이 들어가는지 본다.
            // includeInactive: 로그창은 씬에서 꺼진 채 저장돼 있어 기본 탐색으로는 안 잡힌다.
            var window = toolbar.GetComponentInParent<DraggableWindow>(true)
                         ?? throw new Exception("LogPanel에서 DraggableWindow를 못 찾음");
            Must(Mathf.Approximately(toolbar.anchorMin.x, 0f) && Mathf.Approximately(toolbar.anchorMax.x, 1f),
                "ToolBar가 가로 스트레치가 아님 — 오른쪽 앵커가 창을 따라가지 못한다");
            var toolbarAtMin = window.MinSize.x + toolbar.sizeDelta.x;
            Must(EdgeInset + button.sizeDelta.x <= toolbarAtMin,
                $"최소 창에서 버튼이 툴바를 넘는다 (필요 {EdgeInset + button.sizeDelta.x:F0} > 툴바 {toolbarAtMin:F0})");

            // 툴바에 다른 항목이 생기면 오른쪽 배치가 겹칠 수 있다.
            Must(toolbar.childCount == 1,
                $"ToolBar 자식이 {toolbar.childCount}개 — 항목이 늘었으면 나란히 놓을 규칙을 정하고 이 베이커를 고쳐라");
        }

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

        /// <summary>프리팹 인스턴스 안의 변경은 Record를 불러야 씬에 오버라이드로 기록된다.</summary>
        static void MarkChanged(Component c)
        {
            EditorUtility.SetDirty(c);
            if (PrefabUtility.IsPartOfPrefabInstance(c))
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }
    }
}
