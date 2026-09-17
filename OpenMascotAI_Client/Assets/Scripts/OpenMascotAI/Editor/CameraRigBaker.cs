// ──────────────────────────────────────────────────────────────────────────────
// Editor/CameraRigBaker.cs
// MainScene의 MainCamera 태그 카메라를 Layout/CameraRig 상수(거리·FOV·near/far, 원근)로 굽는 에디터 베이커.
// 실행: 메뉴 Tools/OpenMascotAI/Bake Camera Rig 또는 -batchmode -executeMethod OpenMascotAI.EditorTools.CameraRigBaker.Bake.
// 멱등 — 값이 이미 같으면 씬을 저장하지 않는다. 런타임 카메라 계산(CameraRig)과 짝.
// EN: Editor baker that pins the MainScene camera to the CameraRig constants (distance, FOV, clip planes, perspective).
//     Menu item or -executeMethod ...CameraRigBaker.Bake; idempotent — saves the scene only when something changed.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Layout;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OpenMascotAI.EditorTools
{
    /// <summary>
    /// MainScene Main Camera를 CameraRig 상수로 굽는다(스펙 2026-08-17 §2). 멱등 — 값이 같으면 씬을 건드리지 않는다.
    /// 헤드리스: -batchmode -quit -executeMethod OpenMascotAI.EditorTools.CameraRigBaker.Bake
    /// </summary>
    public static class CameraRigBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";

        /// <summary>
        /// 진입점. 카메라 위치(0,0,-Distance)·회전 항등·원근·FOV·near/far를 CameraRig 값과 비교해 다른 것만 고치고,
        /// SelfCheck 통과 후 변경이 있을 때만 씬을 저장한다. MainCamera 태그 카메라가 없으면 예외.
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Bake Camera Rig")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var cam = FindMainCamera() ?? throw new Exception("MainCamera 태그 카메라 없음");

            bool changed = false;
            var t = cam.transform;
            var wantPos = new Vector3(0f, 0f, -CameraRig.Distance);
            if (t.position != wantPos) { t.position = wantPos; changed = true; }
            if (t.rotation != Quaternion.identity) { t.rotation = Quaternion.identity; changed = true; }
            if (cam.orthographic) { cam.orthographic = false; changed = true; }
            if (!Mathf.Approximately(cam.fieldOfView, CameraRig.FieldOfView)) { cam.fieldOfView = CameraRig.FieldOfView; changed = true; }
            if (!Mathf.Approximately(cam.nearClipPlane, CameraRig.NearClip)) { cam.nearClipPlane = CameraRig.NearClip; changed = true; }
            if (!Mathf.Approximately(cam.farClipPlane, CameraRig.FarClip)) { cam.farClipPlane = CameraRig.FarClip; changed = true; }

            SelfCheck(cam);
            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
                AssetDatabase.SaveAssets();
            }
            Debug.Log($"[CameraRigBaker] {(changed ? "갱신" : "변경 없음")} — pos {t.position}, fov {cam.fieldOfView}, near {cam.nearClipPlane}, far {cam.farClipPlane}");
        }

        /// <summary>열린 씬에서 MainCamera 태그가 붙고 Camera 컴포넌트가 있는 첫 오브젝트. 없으면 null.</summary>
        static Camera FindMainCamera()
        {
            foreach (var go in GameObject.FindGameObjectsWithTag("MainCamera"))
            {
                var c = go.GetComponent<Camera>();
                if (c != null) return c;
            }
            return null;
        }

        /// <summary>
        /// 굽힌 카메라가 런타임 전제를 만족하는지 검증 — 원근·z=-Distance·x/y=0·부모 없음(CubismLookController가
        /// Center.localPosition을 쓰므로 루트여야 한다)·캐릭터 평면(z=0)이 near/far 사이. 실패 시 예외.
        /// </summary>
        static void SelfCheck(Camera cam)
        {
            if (cam.orthographic) throw new Exception("SelfCheck: 원근 카메라여야 한다");
            if (Mathf.Abs(cam.transform.position.z + CameraRig.Distance) > 1e-4f) throw new Exception("SelfCheck: 카메라 z ≠ -Distance");
            if (Mathf.Abs(cam.transform.position.x) > 1e-4f || Mathf.Abs(cam.transform.position.y) > 1e-4f)
                throw new Exception("SelfCheck: 카메라 x/y가 0이 아니다(CubismLookController Center 전제)");
            if (cam.transform.parent != null)
                throw new Exception("SelfCheck: 카메라에 부모가 있다 — CubismLookController는 Center.localPosition을 쓰므로 루트 레벨이어야 한다");
            if (cam.nearClipPlane >= CameraRig.Distance) throw new Exception("SelfCheck: near가 캐릭터 평면보다 멀다");
            if (cam.farClipPlane <= CameraRig.Distance) throw new Exception("SelfCheck: far가 캐릭터 평면보다 가깝다");
        }
    }
}
