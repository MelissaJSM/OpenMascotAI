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

        [MenuItem("Tools/OpenMascotAI/Scan Missing Scripts")]
        public static void Scan() => Run(remove: false);

        [MenuItem("Tools/OpenMascotAI/Remove Missing Scripts (scenes+prefabs)")]
        public static void Remove() => Run(remove: true);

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

        static string GetPath(GameObject go)
        {
            var s = go.name;
            var t = go.transform.parent;
            while (t != null) { s = t.name + "/" + s; t = t.parent; }
            return s;
        }
    }
}
