// ──────────────────────────────────────────────────────────────────────────────
// Editor/VrmShaderIncludeBaker.cs
// ProjectSettings/GraphicsSettings.asset의 Always Included Shaders에 VRM 런타임 로드가 Shader.Find로 찾는 셰이더 3종을 넣는 도구.
// 메뉴 Tools/OpenMascotAI/Bake VRM Shader Includes 또는 -executeMethod ...VrmShaderIncludeBaker.Bake. 멱등(이미 있으면 저장하지 않는다).
// 씬이 아니라 프로젝트 설정 에셋을 SerializedObject로 직접 편집한다.
// EN: Editor tool that appends the MToon10/UniUnlit/Standard shaders to GraphicsSettings' always-included
//     list so runtime VRM loading survives build-time shader stripping. Idempotent; edits the project asset directly.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 런타임 VRM 로드가 Shader.Find로 찾는 셰이더를 GraphicsSettings의 Always Included Shaders에 넣는다(스펙 2026-08-17 §3.1).
    /// UniVRM 셰이더는 Resources에 없어 빌드에서 스트립되기 때문. 멱등 — 이미 있으면 건드리지 않는다.
    /// 헤드리스: -batchmode -quit -executeMethod OpenMascotAI.EditorTools.VrmShaderIncludeBaker.Bake
    /// </summary>
    public static class VrmShaderIncludeBaker
    {
        /// <summary>빌드에 반드시 포함돼야 하는 셰이더 이름(Shader.Find 인자와 동일).</summary>
        public static readonly string[] RequiredShaders = { "VRM10/MToon10", "UniGLTF/UniUnlit", "Standard" };
        const string GraphicsSettingsPath = "ProjectSettings/GraphicsSettings.asset";
        const string ArrayProperty = "m_AlwaysIncludedShaders";

        /// <summary>
        /// 목록에 없는 RequiredShaders만 뒤에 추가하고, 하나라도 추가했을 때만 저장한다. 셰이더를 못 찾으면(패키지 미설치) 예외.
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake VRM Shader Includes")]
        public static void Bake()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(GraphicsSettingsPath);
            if (assets == null || assets.Length == 0) throw new Exception("GraphicsSettings.asset 로드 실패");
            var so = new SerializedObject(assets[0]);
            var arr = so.FindProperty(ArrayProperty) ?? throw new Exception(ArrayProperty + " 없음");

            var present = new HashSet<string>();
            for (int i = 0; i < arr.arraySize; i++)
            {
                var sh = arr.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (sh != null) present.Add(sh.name);
            }
            int added = 0;
            foreach (var name in RequiredShaders)
            {
                if (present.Contains(name)) continue;
                var shader = Shader.Find(name) ?? throw new Exception("셰이더를 찾을 수 없음(패키지 미설치?): " + name);
                arr.InsertArrayElementAtIndex(arr.arraySize);
                arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = shader;
                added++;
            }
            if (added > 0)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
            SelfCheck();
            Debug.Log($"[VrmShaderIncludeBaker] {(added > 0 ? added + "개 추가" : "변경 없음")} — " + string.Join(", ", RequiredShaders));
        }

        /// <summary>에셋을 다시 읽어 RequiredShaders가 전부 들어 있는지 확인한다. 빠진 게 있으면 예외.</summary>
        static void SelfCheck()
        {
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath(GraphicsSettingsPath)[0]);
            var arr = so.FindProperty(ArrayProperty);
            var present = new HashSet<string>();
            for (int i = 0; i < arr.arraySize; i++)
            {
                var sh = arr.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (sh != null) present.Add(sh.name);
            }
            foreach (var name in RequiredShaders)
                if (!present.Contains(name)) throw new Exception("SelfCheck: Always Included에 없음 — " + name);
        }
    }
}
