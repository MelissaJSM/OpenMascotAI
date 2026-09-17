// ──────────────────────────────────────────────────────────────────────────────
// Editor/Vrma/VrmaCatalogAudit.cs
// 카탈로그 전 클립의 기하 감사 도구 — 익스포터 골격 위에서 60fps로 샘플해 손 변위·두 손 간격·손 속도·최대 본 각도·
// 신체 관통·좌우 활동량을 재고 플래그(PEN/INVISIBLE/MIRROR/HANDGAP/HANDSPEED)를 붙인 보고서를 텍스트로 쓴다.
// 메뉴 Tools/OpenMascotAI/Dev/VRMA 카탈로그 기하 감사, 배치는 -executeMethod OpenMascotAI.Vrma.VrmaCatalogAudit.RunBatch.
// EN: Geometry audit for every catalog clip — samples on the exporter rig at 60fps, measures hand displacement/gap/
//     speed, max bone angle, body penetration and left/right activity, and writes a flagged text report.
//     Menu item or -executeMethod RunBatch for headless runs.
// ──────────────────────────────────────────────────────────────────────────────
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
        /// <summary>메뉴 진입점 — 감사를 돌리고 보고서 경로를 콘솔에 남긴다.</summary>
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
        const float TorsoYMin = 1.02f, TorsoYMax = 1.42f, TorsoRx = 0.13f, TorsoRz = 0.10f;   // 몸통 타원기둥(m)
        static readonly Vector3 HeadCenter = new Vector3(0f, 1.57f, 0.01f);                     // 머리 구 중심(m)
        const float HeadR = 0.075f;                                                            // 머리 구 반경(m)
        const float ThighYMin = 0.48f, ThighYMax = 0.90f, ThighX = 0.09f, ThighR = 0.06f;      // 허벅지 수직 캡슐(m)

        /// <summary>관통 검사 대상 본 — 손목·팔꿈치 위치가 몸통·머리·허벅지 볼륨 안으로 들어가는지 본다.</summary>
        static readonly HumanBodyBones[] Probes =
        {
            HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
            HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm,
        };

        // 좌우 활동량(안식 대비 각도 합) 집계용 본 묶음 — touch/arm·touch/leg의 "왼쪽 기준 저작" 규약 검사.
        static readonly HumanBodyBones[] LeftArmBones =
            { HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm };
        static readonly HumanBodyBones[] RightArmBones =
            { HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm };
        static readonly HumanBodyBones[] LeftLegBones =
            { HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot };
        static readonly HumanBodyBones[] RightLegBones =
            { HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot };

        /// <summary>
        /// 감사 본체. 카탈로그 전 클립을 익스포터 골격에 올려 프레임마다 지표를 모으고, 플래그 요약을 머리에 붙인
        /// 보고서를 파일로 쓴 뒤 그 경로를 돌려준다. 골격 GO는 finally에서 반드시 파괴한다.
        /// </summary>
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
                // 안식 자세 기준값 — 손 변위는 안식 손 위치에서, 본 각도는 안식 localRotation에서 잰다.
                ApplyExportPose(bones, VrmaPose.Rest());
                var restPos = Probes.ToDictionary(b => b, b => bones[b].position);
                var restRot = bones.ToDictionary(kv => kv.Key, kv => kv.Value.localRotation);

                foreach (var e in DefaultMotionCatalog.All)
                {
                    string id = $"{e.Category}/{e.Bucket}/{e.FileName}";
                    var b = e.Build();
                    int frames = b.FrameCount;
                    float dt = 1f / b.Fps;

                    // 클립별 집계 — 각 지표는 최대(또는 최소)값과 그 시각을 함께 기록한다.
                    float maxDispL = 0f, maxDispR = 0f, tDispL = 0f, tDispR = 0f;      // 손목의 안식 대비 최대 변위(m)
                    Vector3 posDispL = default, posDispR = default;                    // 그때의 손목 월드 위치
                    float minHandGap = float.MaxValue, tHandGap = 0f;                  // 두 손목 최소 간격(m)
                    float maxBoneAngle = 0f; HumanBodyBones maxBone = HumanBodyBones.Hips; float tMaxBone = 0f;   // 안식 대비 최대 회전각
                    float maxHips = 0f;                                                // 힙 오프셋 최대 크기(m)
                    float maxHandSpeed = 0f; float tHandSpeed = 0f;                    // 손목 선속도 최대(m/s)
                    float actArmL = 0f, actArmR = 0f, actLegL = 0f, actLegR = 0f;      // 좌우 활동량 누적(도, 프레임 합)
                    var pens = new List<string>();                                     // 관통 상세(최대 6줄)
                    float worstPen = 0f;                                               // 관통 최대 깊이(m)
                    Vector3 prevL = default, prevR = default;                          // 직전 프레임 손목 위치(속도용)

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
                // 타원 정규화 반경 s: 1이 표면. 깊이는 (1−s)에 짧은 쪽 반경을 곱한 보수적 근사(m).
                float s = Mathf.Sqrt(Sq(p.x / TorsoRx) + Sq(p.z / TorsoRz));
                if (s < 1f) { vol = "몸통"; return (1f - s) * Mathf.Min(TorsoRx, TorsoRz); }
            }
            float dHead = Vector3.Distance(p, HeadCenter);
            if (dHead < HeadR) { vol = "머리"; return HeadR - dHead; }
            if (p.y >= ThighYMin && p.y <= ThighYMax)
            {
                // 좌우 허벅지 축(x = ±ThighX, z = 0)까지의 수평 거리로 캡슐 안쪽 판정.
                foreach (float sx in new[] { -1f, 1f })
                {
                    float d = Mathf.Sqrt(Sq(p.x - sx * ThighX) + Sq(p.z));
                    if (d < ThighR) { vol = "허벅지"; return ThighR - d; }
                }
            }
            return 0f;
        }

        /// <summary>제곱.</summary>
        static float Sq(float v) => v * v;
        /// <summary>보고서용 좌표 서식 — x·z는 부호를 항상 붙여 좌우·앞뒤가 한눈에 보이게.</summary>
        static string Fmt(Vector3 v) => $"({v.x:+0.000;-0.000}, {v.y:0.000}, {v.z:+0.000;-0.000})";

        /// <summary>
        /// VrmaExporter.BuildRig(private)를 리플렉션으로 빌려 익스포터와 똑같은 골격을 만든다 —
        /// 테스트 기준선과 같은 골격에서 재야 수치가 비교 가능하다. out 인자는 args[0]로 돌아온다.
        /// </summary>
        static GameObject BuildExportRig(out Dictionary<HumanBodyBones, Transform> bones)
        {
            var mi = typeof(VrmaExporter).GetMethod("BuildRig", BindingFlags.NonPublic | BindingFlags.Static);
            var args = new object[] { null };
            var root = (GameObject)mi.Invoke(null, args);
            bones = (Dictionary<HumanBodyBones, Transform>)args[0];
            return root;
        }

        /// <summary>VrmaExporter.ApplyPose(private)를 리플렉션으로 호출해 포즈를 골격에 적용한다.</summary>
        static void ApplyExportPose(Dictionary<HumanBodyBones, Transform> bones, VrmaPose pose)
        {
            var mi = typeof(VrmaExporter).GetMethod("ApplyPose", BindingFlags.NonPublic | BindingFlags.Static);
            mi.Invoke(null, new object[] { bones, pose });
        }
    }
}
