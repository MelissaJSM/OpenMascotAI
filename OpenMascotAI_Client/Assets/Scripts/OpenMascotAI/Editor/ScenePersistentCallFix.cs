// ──────────────────────────────────────────────────────────────────────────────
// Editor/ScenePersistentCallFix.cs
// MainScene 버튼에 잘못 남은 영속 onClick 호출을 지우는 일회성 도구(멱등) — 2026-09-29 점검 R6: 버튼을 복제할 때 딸려 온
// ServerClient.SendRestartingToServer가 초기화·비밀번호 변경·잠금 확인/취소·서버 재부팅 버튼에 붙어 누를 때마다 서버를 재시작했다.
// 메뉴 Tools/OpenMascotAI/Fix Scene Persistent Calls 또는 -executeMethod OpenMascotAI.EditorTools.ScenePersistentCallFix.Run.
// 같은 버튼의 다른 영속 호출은 그대로 둔다. 서버 재부팅 버튼의 동작은 런타임 배선(UiRuntimeBootstrap.WireServerRebootButton — 확인 카드)이 맡는다.
// EN: One-off, idempotent editor tool that removes stray persistent onClick calls to ServerClient.SendRestartingToServer
//     from MainScene buttons (copied along when buttons were duplicated), self-checks and saves the scene.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// 씬 버튼의 영속 "서버 재시작" 호출 제거(R6, 멱등).
    ///
    /// 영속 호출은 런타임 AddListener로 막을 수 없다 — 런타임 배선(UiRuntimeBootstrap.Tabs)이 초기화·잠금·비밀번호 동작을
    /// AddListener로 덧붙였을 뿐이라, 씬에 남은 SendRestartingToServer가 그 동작과 함께 매번 불렸다.
    /// 의도된 '서버 재부팅' 버튼(서버 탭 ForceResetButton)의 호출도 지운다 — 남겨 두면 확인 카드와 상관없이 누르는 즉시
    /// 재시작이 나가므로, 그 버튼은 런타임에서 확인 카드 → [다시 시작]으로만 재시작을 요청하게 옮겼다.
    /// 결과는 EditMode ScenePersistentCallTests가 지킨다(씬·프리팹 전체에 이 호출 0건).
    /// </summary>
    public static class ScenePersistentCallFix
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        /// <summary>지울 영속 호출의 메서드 이름.</summary>
        public const string RestartMethod = "SendRestartingToServer";
        /// <summary>지울 영속 호출의 대상 타입(m_TargetAssemblyTypeName의 앞부분 — 네임스페이스 없는 옛 이름과 새 이름 둘 다).</summary>
        static readonly string[] RestartTargetTypes = { "ServerClient,", "OpenMascotAI.Server.ServerClient," };
        /// <summary>런타임 배선이 찾는 서버 재부팅 버튼 이름 — 호출을 지운 뒤에도 씬에 있어야 한다.</summary>
        const string RebootButtonName = "ForceResetButton";

        /// <summary>
        /// MainScene을 열어 모든 Button(비활성·프리팹 인스턴스 포함)의 onClick 영속 호출 중 ServerClient.SendRestartingToServer만 지우고,
        /// SelfCheck(남은 호출 0건·재부팅 버튼 존재) 뒤 바뀐 것이 있을 때만 저장한다. 지운 버튼 경로를 로그에 남긴다.
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Fix Scene Persistent Calls")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var removed = new List<string>();
            foreach (var button in AllButtons(scene))
            {
                var so = new SerializedObject(button);
                var calls = so.FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
                if (calls == null) continue;
                bool changed = false;
                for (int i = calls.arraySize - 1; i >= 0; i--)
                {
                    if (!IsRestartCall(calls.GetArrayElementAtIndex(i))) continue;
                    calls.DeleteArrayElementAtIndex(i);
                    changed = true;
                }
                if (!changed) continue;
                so.ApplyModifiedPropertiesWithoutUndo();
                MarkChanged(button);
                removed.Add(PathOf(button.transform));
            }

            SelfCheck(scene);
            if (removed.Count > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
                AssetDatabase.SaveAssets();
            }
            Debug.Log($"[ScenePersistentCallFix] OK — {RestartMethod} 영속 호출 {removed.Count}건 제거"
                      + (removed.Count > 0 ? ":\n  " + string.Join("\n  ", removed) : " (이미 깨끗함)"));
        }

        /// <summary>영속 호출 한 건이 ServerClient.SendRestartingToServer인가.</summary>
        static bool IsRestartCall(SerializedProperty call)
        {
            var method = call.FindPropertyRelative("m_MethodName")?.stringValue;
            if (method != RestartMethod) return false;
            var type = call.FindPropertyRelative("m_TargetAssemblyTypeName")?.stringValue ?? "";
            // 대상 타입 문자열이 비어 있는 옛 직렬화도 있다 — 메서드 이름이 같으면 대상 오브젝트의 타입으로 확인한다.
            if (RestartTargetTypes.Any(t => type.StartsWith(t, StringComparison.Ordinal))) return true;
            var target = call.FindPropertyRelative("m_Target")?.objectReferenceValue;
            return target != null && target.GetType().Name == "ServerClient";
        }

        /// <summary>저장 전 자가 검증 — 씬 어느 버튼에도 이 호출이 남지 않았고, 런타임 배선이 찾는 서버 재부팅 버튼은 그대로 있는지.</summary>
        static void SelfCheck(Scene scene)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            var buttons = AllButtons(scene).ToList();
            foreach (var b in buttons)
            {
                var calls = new SerializedObject(b).FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
                if (calls == null) continue;
                for (int i = 0; i < calls.arraySize; i++)
                    Must(!IsRestartCall(calls.GetArrayElementAtIndex(i)), $"{RestartMethod} 영속 호출 잔존: {PathOf(b.transform)}");
            }
            Must(buttons.Count(b => b.name == RebootButtonName) == 1, $"서버 재부팅 버튼({RebootButtonName})이 씬에 정확히 하나가 아님");
        }

        /// <summary>씬 루트 아래 모든 Button(비활성 포함).</summary>
        static IEnumerable<Button> AllButtons(Scene scene)
            => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Button>(true));

        /// <summary>진단용 계층 경로("GUI/TotalCanvas/…").</summary>
        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (; t != null; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        /// <summary>변경을 dirty로 표시하고, 프리팹 인스턴스 안이면 오버라이드로 기록한다(안 하면 씬 저장에서 사라진다).</summary>
        static void MarkChanged(Object c)
        {
            EditorUtility.SetDirty(c);
            if (PrefabUtility.IsPartOfPrefabInstance(c))
                PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }
    }
}
