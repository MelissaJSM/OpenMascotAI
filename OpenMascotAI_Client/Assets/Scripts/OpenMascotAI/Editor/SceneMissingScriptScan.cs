// ──────────────────────────────────────────────────────────────────────────────
// Editor/SceneMissingScriptScan.cs
// 씬(MainScene·IntroScene)과 프리팹(Prefabs·Resources)의 Missing Script 컴포넌트를 찾아 보고·삭제하는 정리 도구.
// 메뉴 Tools/OpenMascotAI/Scan Missing Scripts(보고만)·Remove Missing Scripts(삭제)·Remove Orphan Root(빈 루트 삭제),
// 배치는 -executeMethod ...SceneMissingScriptScan.{Scan|Remove|RemoveOrphanRoot}. Scan은 읽기 전용, Remove 계열은 지울 게 없으면 저장하지 않으므로 멱등.
// EN: Editor cleanup tool that scans scenes and prefab folders for missing-script components, logs each hit
//     and optionally removes them; RemoveOrphanRoot deletes an empty named root object in MainScene.
//     Menu items or -executeMethod; removal variants save only when something changed.
// ──────────────────────────────────────────────────────────────────────────────
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 씬·프리팹의 Missing Script를 찾아 로그로 보고한다(삭제는 메뉴 2번째 항목/Remove).
    /// 헤드리스: -batchmode -quit -executeMethod OpenMascotAI.EditorTools.SceneMissingScriptScan.Scan
    /// </summary>
    public static class SceneMissingScriptScan
    {
        static readonly string[] ScenePaths = { "Assets/Scenes/MainScene.unity", "Assets/Scenes/IntroScene.unity" };
        static readonly string[] PrefabFolders = { "Assets/Prefabs", "Assets/Resources" };

        /// <summary>Missing Script를 찾아 로그로만 보고한다(아무것도 저장하지 않는다).</summary>
        [MenuItem("Tools/OpenMascotAI/Scan Missing Scripts")]
        public static void Scan() => Run(remove: false);

        /// <summary>Missing Script를 찾아 제거하고, 변경된 씬·프리팹만 저장한다.</summary>
        [MenuItem("Tools/OpenMascotAI/Remove Missing Scripts (scenes+prefabs)")]
        public static void Remove() => Run(remove: true);

        /// <summary>MainScene 루트의 고아 GameObject(컴포넌트가 Transform/RectTransform·CanvasRenderer뿐이고 자식 0)를 이름으로 지운다.
        /// 헤드리스: -executeMethod OpenMascotAI.EditorTools.SceneMissingScriptScan.RemoveOrphanRoot -orphanName dump</summary>
        [MenuItem("Tools/OpenMascotAI/Remove Orphan Root (-orphanName)")]
        public static void RemoveOrphanRoot()
        {
            string name = "dump"; var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-orphanName") name = args[i + 1];
            var scene = EditorSceneManager.OpenScene(ScenePaths[0], OpenSceneMode.Single);
            int removed = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != name || root.transform.childCount != 0) continue;
                var comps = root.GetComponents<Component>();
                bool trivial = comps.All(c => c is Transform || c is CanvasRenderer);
                if (!trivial) { Debug.LogWarning($"[OrphanRoot] '{name}'에 다른 컴포넌트가 있어 건너뜀: {string.Join(",", comps.Select(c => c.GetType().Name))}"); continue; }
                Object.DestroyImmediate(root); removed++;
            }
            if (removed > 0) EditorSceneManager.SaveScene(scene);
            Debug.Log($"[OrphanRoot] name={name} removed={removed}");
        }

        /// <summary>
        /// 실제 스캔 본체. ScenePaths의 씬을 차례로 열어 모든 GameObject(비활성 포함)를 훑고, 이어서 PrefabFolders의
        /// 프리팹을 LoadPrefabContents로 열어 같은 검사를 한다. remove=true면 제거 뒤 해당 씬/프리팹을 저장한다.
        /// </summary>
        static void Run(bool remove)
        {
            int found = 0;
            foreach (var scenePath in ScenePaths.Where(p => System.IO.File.Exists(p)))
            {
                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                int before = found;
                foreach (var go in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject))
                {
                    int n = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                    if (n == 0) continue;
                    found += n;
                    Debug.Log($"[MissingScript] {scenePath} :: {GetPath(go)} x{n}");
                    if (remove) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
                }
                if (remove && found > before) EditorSceneManager.SaveScene(scene);
            }

            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", PrefabFolders.Where(AssetDatabase.IsValidFolder).ToArray()))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var root = PrefabUtility.LoadPrefabContents(path);
                int before = found;
                foreach (var go in root.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject))
                {
                    int n = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                    if (n == 0) continue;
                    found += n;
                    Debug.Log($"[MissingScript] {path} :: {GetPath(go)} x{n}");
                    if (remove) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
                }
                if (remove && found > before) PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }

            Debug.Log($"[MissingScript] total={found} remove={remove}");
        }

        /// <summary>로그용 계층 경로("루트/자식/…").</summary>
        static string GetPath(GameObject go)
        {
            var s = go.name;
            var t = go.transform.parent;
            while (t != null) { s = t.name + "/" + s; t = t.parent; }
            return s;
        }
    }
}
