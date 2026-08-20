using System;
using System.Collections.Generic;
using System.IO;
using UniGLTF;
using UniVRM10;
using UnityEngine;

namespace OpenMascotAI.Vrma
{
    /// <summary>
    /// VrmaBuilder 결과를 .vrma(glb)로 기록. 골격은 T포즈 위치만·회전 identity로 만들어, 프레임마다 넣는
    /// localRotation이 곧 VRMA의 정규화 회전이 되게 한다(UniVRM VrmAnimationExporter는 Inverse(parent.rotation)*node.rotation을
    /// 기록하고 노드를 이름으로 매칭 → 본 GameObject 이름 = HumanBodyBones 이름).
    /// 이 골격·내보내기 경로는 기존 VrmaTestGenerator에서 실기동 검증된 것을 그대로 옮긴 것이다.
    /// </summary>
    public static class VrmaExporter
    {
        /// <summary>T포즈 관절 월드 위치(1.6m 표준 비율, 정면 +Z, 왼쪽 −X). Right*는 x 부호 반전.</summary>
        static readonly (HumanBodyBones bone, Vector3 pos)[] Skeleton =
        {
            (HumanBodyBones.Hips, new Vector3(0f, 0.95f, 0f)),
            (HumanBodyBones.Spine, new Vector3(0f, 1.05f, 0f)),
            (HumanBodyBones.Chest, new Vector3(0f, 1.2f, 0f)),
            (HumanBodyBones.Neck, new Vector3(0f, 1.42f, 0f)),
            (HumanBodyBones.Head, new Vector3(0f, 1.5f, 0f)),
            (HumanBodyBones.LeftShoulder, new Vector3(-0.06f, 1.4f, 0f)),
            (HumanBodyBones.LeftUpperArm, new Vector3(-0.16f, 1.4f, 0f)),
            (HumanBodyBones.LeftLowerArm, new Vector3(-0.42f, 1.4f, 0f)),
            (HumanBodyBones.LeftHand, new Vector3(-0.66f, 1.4f, 0f)),
            (HumanBodyBones.RightShoulder, new Vector3(0.06f, 1.4f, 0f)),
            (HumanBodyBones.RightUpperArm, new Vector3(0.16f, 1.4f, 0f)),
            (HumanBodyBones.RightLowerArm, new Vector3(0.42f, 1.4f, 0f)),
            (HumanBodyBones.RightHand, new Vector3(0.66f, 1.4f, 0f)),
            (HumanBodyBones.LeftUpperLeg, new Vector3(-0.09f, 0.9f, 0f)),
            (HumanBodyBones.LeftLowerLeg, new Vector3(-0.09f, 0.5f, 0f)),
            (HumanBodyBones.LeftFoot, new Vector3(-0.09f, 0.08f, 0.02f)),
            (HumanBodyBones.RightUpperLeg, new Vector3(0.09f, 0.9f, 0f)),
            (HumanBodyBones.RightLowerLeg, new Vector3(0.09f, 0.5f, 0f)),
            (HumanBodyBones.RightFoot, new Vector3(0.09f, 0.08f, 0.02f)),
        };

        /// <summary>클립을 path에 기록하고 사람이 읽을 요약 한 줄을 돌려준다.</summary>
        public static string Write(VrmaBuilder builder, string path)
        {
            var root = BuildRig(out var bones);
            try
            {
                var data = new ExportingGltfData();
                using var ex = new VrmAnimationExporter(data, new GltfExportSettings());   // 생성자가 InverseAxis = X
                ex.Prepare(root);                                                          // 복사본 생성·축 반전(루트에 Renderer 없음)
                ex.Export(v =>
                {
                    v.SetPositionBoneAndParent(bones[HumanBodyBones.Hips], root.transform);
                    foreach (var kv in bones)
                        v.AddRotationBoneAndParent(kv.Key, kv.Value, ParentOf(kv.Key, bones) ?? root.transform);
                    int frames = builder.FrameCount - 1;
                    for (var f = 0; f <= frames; f++)
                    {
                        var t = f / (float)builder.Fps;
                        ApplyPose(bones, builder.SampleAt(t));
                        v.AddFrame(TimeSpan.FromSeconds(t));
                    }
                });
                var bytes = data.ToGlbBytes();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, bytes);
                return $"{path} ({bytes.Length:N0} bytes, {builder.Length:0.00}s, {builder.FrameCount} frames)";
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        /// <summary>T포즈 골격 GO 생성 — 부모 = VRM 규격 부모(골격에 있는 가장 가까운 조상, Hips는 루트), 월드 위치 지정·회전 identity.</summary>
        static GameObject BuildRig(out Dictionary<HumanBodyBones, Transform> bones)
        {
            var root = new GameObject("VrmaExportRig");
            bones = new Dictionary<HumanBodyBones, Transform>();
            foreach (var (bone, _) in Skeleton) bones[bone] = new GameObject(bone.ToString()).transform;
            foreach (var (bone, pos) in Skeleton)
            {
                var t = bones[bone];
                t.SetParent(ParentOf(bone, bones) ?? root.transform, false);
                t.position = pos;
                t.rotation = Quaternion.identity;
            }
            return root;
        }

        /// <summary>VRM 규격 부모 본을 따라 올라가며 골격에 있는 첫 조상 — Hips는 null(루트).</summary>
        static Transform ParentOf(HumanBodyBones bone, Dictionary<HumanBodyBones, Transform> bones)
        {
            var vrm = Vrm10HumanoidBoneSpecification.ConvertFromUnityBone(bone);
            while (vrm != Vrm10HumanoidBones.Hips)
            {
                var parent = Vrm10HumanoidBoneSpecification.GetDefine(vrm).ParentBone;
                if (!parent.HasValue) return null;
                if (bones.TryGetValue(Vrm10HumanoidBoneSpecification.ConvertToUnityBone(parent.Value), out var found)) return found;
                vrm = parent.Value;
            }
            return null;
        }

        static void ApplyPose(Dictionary<HumanBodyBones, Transform> bones, VrmaPose pose)
        {
            foreach (var kv in bones)
            {
                var e = pose.Get(kv.Key);
                kv.Value.localRotation = Quaternion.Euler(e.x, e.y, e.z);
            }
            if (bones.TryGetValue(HumanBodyBones.Hips, out var hips))
                hips.localPosition = new Vector3(0f, 0.95f, 0f) + pose.HipsOffset;
        }
    }
}
