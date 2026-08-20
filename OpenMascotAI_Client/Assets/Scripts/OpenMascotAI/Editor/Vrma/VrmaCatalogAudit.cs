using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace OpenMascotAI.Vrma
{
    /// <summary>
    /// 임시 감사 도구 — 카탈로그 전 클립을 익스포터 골격(VrmaExporter.BuildRig/ApplyPose) 위에서
    /// 60fps로 샘플링해 기하 보고서를 파일로 쓴다. 각도가 아니라 월드 좌표를 재는 이유는
    /// DefaultMotionCatalogTests 상단 주석과 같다 — 각도만 보면 클립이 거짓말한다.
    /// 출력: 환경변수 VRMA_AUDIT_OUT 경로, 없으면 %TEMP%\vrma_audit_report.txt.
    /// </summary>
    public static class VrmaCatalogAudit
    {
        [MenuItem("Tools/OpenMascotAI/Dev/VRMA 카탈로그 기하 감사")]
        public static void RunFromMenu()
        {
            var path = Run();
            Debug.Log($"[VrmaCatalogAudit] 보고서: {path}");
        }

        /// <summary>-batchmode -executeMethod 용 진입점. 완료 후 에디터를 종료한다.</summary>
        public static void RunBatch()
        {
            int code = 0;
            try { Run(); }
            catch (Exception e) { Debug.LogError(e); code = 1; }
            EditorApplication.Exit(code);
        }

        // ── 몸통 근사 볼륨(익스포터 골격 기준, DefaultMotionCatalogTests의 기준선과 동일 출처) ──
        // 몸통: y 1.02~1.42, 타원 단면 x반경 0.13 / z반경 0.10 (몸통 표면 z≈±0.10)
        // 머리: 중심 (0, 1.57, 0.01), 반경 0.075 (옆머리 표면 x≈±0.067)
        // 허벅지: 축 (±0.09, z 0), y 0.48~0.90, 반경 0.06
        const float TorsoYMin = 1.02f, TorsoYMax = 1.42f, TorsoRx = 0.13f, TorsoRz = 0.10f;
        static readonly Vector3 HeadCenter = new Vector3(0f, 1.57f, 0.01f);
        const float HeadR = 0.075f;
        const float ThighYMin = 0.48f, ThighYMax = 0.90f, ThighX = 0.09f, ThighR = 0.06f;

        static readonly HumanBodyBones[] Probes =
        {
            HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
            HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm,
        };

        static readonly HumanBodyBones[] LeftArmBones =
            { HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm };
        static readonly HumanBodyBones[] RightArmBones =
            { HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm };
        static readonly HumanBodyBones[] LeftLegBones =
            { HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot };
        static readonly HumanBodyBones[] RightLegBones =
            { HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot };

        static string Run()
        {
            var outPath = Environment.GetEnvironmentVariable("VRMA_AUDIT_OUT");
            if (string.IsNullOrEmpty(outPath))
                outPath = Path.Combine(Path.GetTempPath(), "vrma_audit_report.txt");

            var sb = new StringBuilder();
            var flags = new List<string>();
            var root = BuildExportRig(out var bones);
            try
            {
                // 안식 자세 기준값
                ApplyExportPose(bones, VrmaPose.Rest());
                var restPos = Probes.ToDictionary(b => b, b => bones[b].position);
                var restRot = bones.ToDictionary(kv => kv.Key, kv => kv.Value.localRotation);

                foreach (var e in DefaultMotionCatalog.All)
                {
                    string id = $"{e.Category}/{e.Bucket}/{e.FileName}";
                    var b = e.Build();
                    int frames = b.FrameCount;
                    float dt = 1f / b.Fps;

                    float maxDispL = 0f, maxDispR = 0f, tDispL = 0f, tDispR = 0f;
                    Vector3 posDispL = default, posDispR = default;
                    float minHandGap = float.MaxValue, tHandGap = 0f;
                    float maxBoneAngle = 0f; HumanBodyBones maxBone = HumanBodyBones.Hips; float tMaxBone = 0f;
                    float maxHips = 0f;
                    float maxHandSpeed = 0f; float tHandSpeed = 0f;
                    float actArmL = 0f, actArmR = 0f, actLegL = 0f, actLegR = 0f;
                    var pens = new List<string>();
                    float worstPen = 0f;
                    Vector3 prevL = default, prevR = default;

                    for (int f = 0; f < frames; f++)
                    {
                        float t = f * dt;
                        var pose = b.SampleAt(t);
                        ApplyExportPose(bones, pose);

                        var pl = bones[HumanBodyBones.LeftHand].position;
                        var pr = bones[HumanBodyBones.RightHand].position;

                        float dl = Vector3.Distance(pl, restPos[HumanBodyBones.LeftHand]);
                        float dr = Vector3.Distance(pr, restPos[HumanBodyBones.RightHand]);
                        if (dl > maxDispL) { maxDispL = dl; tDispL = t; posDispL = pl; }
                        if (dr > maxDispR) { maxDispR = dr; tDispR = t; posDispR = pr; }

                        float gap = Vector3.Distance(pl, pr);
                        if (gap < minHandGap) { minHandGap = gap; tHandGap = t; }

                        if (f > 0)
                        {
                            float sp = Mathf.Max(Vector3.Distance(pl, prevL), Vector3.Distance(pr, prevR)) / dt;
                            if (sp > maxHandSpeed) { maxHandSpeed = sp; tHandSpeed = t; }
                        }
                        prevL = pl; prevR = pr;

                        if (pose.HipsOffset.magnitude > maxHips) maxHips = pose.HipsOffset.magnitude;

                        foreach (var kv in bones)
                        {
                            float a = Quaternion.Angle(kv.Value.localRotation, restRot[kv.Key]);
                            if (a > maxBoneAngle) { maxBoneAngle = a; maxBone = kv.Key; tMaxBone = t; }
                        }
                        foreach (var bn in LeftArmBones) actArmL += Quaternion.Angle(bones[bn].localRotation, restRot[bn]);
                        foreach (var bn in RightArmBones) actArmR += Quaternion.Angle(bones[bn].localRotation, restRot[bn]);
                        foreach (var bn in LeftLegBones) actLegL += Quaternion.Angle(bones[bn].localRotation, restRot[bn]);
                        foreach (var bn in RightLegBones) actLegR += Quaternion.Angle(bones[bn].localRotation, restRot[bn]);

                        foreach (var probe in Probes)
                        {
                            var p = bones[probe].position;
                            float depth = PenetrationDepth(p, out var vol);
                            if (depth > 0.005f)
                            {
                                if (depth > worstPen) worstPen = depth;
                                if (pens.Count < 6)
                                    pens.Add($"    PEN {probe} t={t:0.00}s {vol} 깊이 {depth * 100:0.0}cm @ {Fmt(p)}");
                            }
                        }
                    }

                    sb.AppendLine($"== {id}  ({b.Length:0.00}s, {frames}f, 최대각속도 {b.MaxAngularSpeedDegPerSec():0.0}도/초)");
                    sb.AppendLine($"   왼손 최대변위 {maxDispL:0.000}m @t={tDispL:0.00} {Fmt(posDispL)} / 오른손 {maxDispR:0.000}m @t={tDispR:0.00} {Fmt(posDispR)}");
                    sb.AppendLine($"   두손 최소간격 {minHandGap:0.000}m @t={tHandGap:0.00} / 최대손속도 {maxHandSpeed:0.00}m/s @t={tHandSpeed:0.00}");
                    sb.AppendLine($"   최대 본 각도 {maxBoneAngle:0.0}° ({maxBone} @t={tMaxBone:0.00}) / 힙오프셋 최대 {maxHips * 100:0.0}cm");
                    sb.AppendLine($"   팔 활동 L{actArmL / frames:0.0} R{actArmR / frames:0.0} / 다리 활동 L{actLegL / frames:0.0} R{actLegR / frames:0.0} (평균 도/프레임합)");
                    foreach (var p in pens) sb.AppendLine(p);

                    // ── 플래그 ──
                    if (worstPen > 0.005f)
                        flags.Add($"[PEN] {id}: 신체 관통 최대 {worstPen * 100:0.0}cm");
                    if (maxBoneAngle < 6f && maxDispL < 0.03f && maxDispR < 0.03f && maxHips < 0.008f)
                        flags.Add($"[INVISIBLE] {id}: 최대 본 각도 {maxBoneAngle:0.0}°·손 변위 {Mathf.Max(maxDispL, maxDispR):0.000}m — 화면에서 안 보일 수 있음");
                    if (e.Category == "touch" && e.Bucket == "arm" && actArmR > actArmL)
                        flags.Add($"[MIRROR] {id}: 오른팔 활동({actArmR / frames:0.0})이 왼팔({actArmL / frames:0.0})보다 큼 — 왼쪽 기준 저작 규약 위반");
                    if (e.Category == "touch" && e.Bucket == "leg" && actLegR > actLegL)
                        flags.Add($"[MIRROR] {id}: 오른다리 활동({actLegR / frames:0.0})이 왼다리({actLegL / frames:0.0})보다 큼 — 왼쪽 기준 저작 규약 위반");
                    if (minHandGap < 0.04f)
                        flags.Add($"[HANDGAP] {id}: 두 손 간격 {minHandGap:0.000}m @t={tHandGap:0.00} — 손 메시가 겹칠 수 있음");
                    if (maxHandSpeed > 3.0f)
                        flags.Add($"[HANDSPEED] {id}: 손 선속도 {maxHandSpeed:0.0}m/s @t={tHandSpeed:0.00}");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }

            var head = new StringBuilder();
            head.AppendLine($"VRMA 카탈로그 기하 감사 — 클립 {DefaultMotionCatalog.All.Count}개");
            head.AppendLine(flags.Count == 0 ? "플래그 없음" : $"플래그 {flags.Count}건:");
            foreach (var f in flags) head.AppendLine("  " + f);
            head.AppendLine(new string('─', 70));

            File.WriteAllText(outPath, head.ToString() + sb, Encoding.UTF8);
            return outPath;
        }

        /// <summary>점이 몸통 타원기둥·머리 구·허벅지 캡슐 안이면 관통 깊이(m), 아니면 0.</summary>
        static float PenetrationDepth(Vector3 p, out string vol)
        {
            vol = "";
            if (p.y >= TorsoYMin && p.y <= TorsoYMax)
            {
                float s = Mathf.Sqrt(Sq(p.x / TorsoRx) + Sq(p.z / TorsoRz));
                if (s < 1f) { vol = "몸통"; return (1f - s) * Mathf.Min(TorsoRx, TorsoRz); }
            }
            float dHead = Vector3.Distance(p, HeadCenter);
            if (dHead < HeadR) { vol = "머리"; return HeadR - dHead; }
            if (p.y >= ThighYMin && p.y <= ThighYMax)
            {
                foreach (float sx in new[] { -1f, 1f })
                {
                    float d = Mathf.Sqrt(Sq(p.x - sx * ThighX) + Sq(p.z));
                    if (d < ThighR) { vol = "허벅지"; return ThighR - d; }
                }
            }
            return 0f;
        }

        static float Sq(float v) => v * v;
        static string Fmt(Vector3 v) => $"({v.x:+0.000;-0.000}, {v.y:0.000}, {v.z:+0.000;-0.000})";

        static GameObject BuildExportRig(out Dictionary<HumanBodyBones, Transform> bones)
        {
            var mi = typeof(VrmaExporter).GetMethod("BuildRig", BindingFlags.NonPublic | BindingFlags.Static);
            var args = new object[] { null };
            var root = (GameObject)mi.Invoke(null, args);
            bones = (Dictionary<HumanBodyBones, Transform>)args[0];
            return root;
        }

        static void ApplyExportPose(Dictionary<HumanBodyBones, Transform> bones, VrmaPose pose)
        {
            var mi = typeof(VrmaExporter).GetMethod("ApplyPose", BindingFlags.NonPublic | BindingFlags.Static);
            mi.Invoke(null, new object[] { bones, pose });
        }
    }
}
