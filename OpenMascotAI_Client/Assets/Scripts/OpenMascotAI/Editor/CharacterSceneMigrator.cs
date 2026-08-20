using System.Collections.Generic;
using OpenMascotAI.GUI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using CubismModel = Live2D.Cubism.Core.CubismModel;

namespace OpenMascotAI.EditorTools
{
    /// <summary>MainScene 1회 마이그레이션 — 멜리사3 prefab 인스턴스 제거, GameManager.live2DParent 배선.
    /// (에디터 씬 = 실제 앱 원칙: 구조 변경은 에디터에서 1회 수행하고 씬을 커밋한다.)</summary>
    public static class CharacterSceneMigrator
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string LegacyAssetsPath = "Assets/Characters";

        [MenuItem("Tools/OpenMascotAI/Migrate MainScene To Runtime Character")]
        public static void Migrate()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var gm = Object.FindFirstObjectByType<GameManager>();
            if (gm == null) throw new System.Exception("GameManager 없음");

            var parent = FindAnchor();
            if (parent == null) throw new System.Exception("'Live2D Character' 앵커 없음");

            // 1) 앵커 아래 prefab 인스턴스(구 멜리사3) 전부 제거
            int removed = 0;
            var removedNames = new List<string>();
            for (int i = parent.transform.childCount - 1; i >= 0; i--)
            {
                var child = parent.transform.GetChild(i).gameObject;
                if (child.GetComponent<CubismModel>() != null)
                {
                    if (PrefabUtility.IsPartOfPrefabInstance(child))
                        PrefabUtility.UnpackPrefabInstance(child, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    removedNames.Add(child.name);
                    Object.DestroyImmediate(child);
                    removed++;
                }
            }

            // 2) GameManager.live2DParent 배선(구 live2DGameObject 필드는 스크립트에서 이미 제거됨)
            var so = new SerializedObject(gm);
            var prop = so.FindProperty("live2DParent");
            if (prop == null) throw new System.Exception("GameManager.live2DParent 필드 없음 — Task 17 먼저");
            prop.objectReferenceValue = parent.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[CharacterSceneMigrator] 완료 — 제거 {removed}개({string.Join(", ", removedNames)}), " +
                      $"live2DParent = {parent.name}, 남은 자식 {parent.transform.childCount}개");
        }

        [MenuItem("Tools/OpenMascotAI/Migrate MainScene And Delete Legacy Character Assets")]
        public static void MigrateAndDeleteLegacyAssets()
        {
            Migrate();

            if (!AssetDatabase.IsValidFolder(LegacyAssetsPath))
            {
                Debug.Log($"[CharacterSceneMigrator] 구 에셋 폴더 없음(이미 삭제됨) — {LegacyAssetsPath}");
                return;
            }

            bool deleted = AssetDatabase.DeleteAsset(LegacyAssetsPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log(deleted
                ? $"[CharacterSceneMigrator] 구 에셋 삭제 완료 — {LegacyAssetsPath}"
                : $"[CharacterSceneMigrator] 구 에셋 삭제 실패 — {LegacyAssetsPath}");
        }

        /// <summary>비활성 오브젝트도 찾도록 씬 루트를 직접 순회한다(GameObject.Find는 활성만 찾음).</summary>
        static GameObject FindAnchor()
        {
            var direct = GameObject.Find("Live2D Character");
            if (direct != null) return direct;

            var scene = EditorSceneManager.GetActiveScene();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Live2D Character") return t.gameObject;
                }
            }
            return null;
        }
    }
}
