using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using OpenMascotAI.Characters.Vrm.Motion;
using OpenMascotAI.Vrma;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>
    /// 기본 VRMA 카탈로그의 계약 검사. CharacterPacks/DefaultVrma는 git 미추적 생성물이라
    /// 여기서 검사하는 건 파일이 아니라 "클립을 만드는 정의"다 — 생성 전에 깨진 정의를 잡는다.
    /// </summary>
    public class DefaultMotionCatalogTests
    {
        /// <summary>안식 자세 판정 허용 오차(도). 노이즈 엔벨로프가 양 끝에서 정확히 0이라 실제 오차는 0에 가깝다.</summary>
        const float RestToleranceDeg = 0.5f;

        static string Id(DefaultMotionCatalog.Entry e) => $"{e.Category}/{e.Bucket}/{e.FileName}";

        [Test]
        public void All_IsNotEmpty()
        {
            Assert.Greater(DefaultMotionCatalog.All.Count, 0, "카탈로그가 비면 GenerateAll이 아무것도 만들지 않는다");
        }

        [Test]
        public void EveryEntry_StartsAndEndsAtRestPose()
        {
            var rest = VrmaPose.Rest();
            var bad = new List<string>();
            foreach (var e in DefaultMotionCatalog.All)
            {
                var b = e.Build();
                foreach (var t in new[] { 0f, b.Length })
                {
                    var s = b.SampleAt(t);
                    // 표본과 안식 자세 양쪽의 본을 모두 훑는다 — 한쪽에만 있는 본도 상대는 0으로 비교된다.
                    var bones = new HashSet<HumanBodyBones>(s.Rotations.Select(kv => kv.Key));
                    bones.UnionWith(rest.Rotations.Select(kv => kv.Key));
                    foreach (var bone in bones)
                    {
                        float d = Quaternion.Angle(
                            Quaternion.Euler(s.Get(bone)),
                            Quaternion.Euler(rest.Get(bone)));
                        if (d > RestToleranceDeg)
                            bad.Add($"{Id(e)} t={t:0.000}s {bone} {d:0.000}°");
                    }
                    if (s.HipsOffset.magnitude > 1e-3f)
                        bad.Add($"{Id(e)} t={t:0.000}s HipsOffset={s.HipsOffset}");
                }
            }
            Assert.IsEmpty(bad, "클립은 안식 자세에서 시작해 안식 자세로 끝나야 한다(스펙 §4.3):\n" + string.Join("\n", bad));
        }

        [Test]
        public void EveryEntry_StaysUnderSpringBoneSafeSpeed()
        {
            var bad = new List<string>();
            foreach (var e in DefaultMotionCatalog.All)
            {
                float v = e.Build().MaxAngularSpeedDegPerSec();
                if (v > VrmaBuilder.SpringBoneSafeDegPerSec)
                    bad.Add($"{Id(e)} {v:0.00}도/초");
            }
            Assert.IsEmpty(bad, $"각속도 {VrmaBuilder.SpringBoneSafeDegPerSec}도/초 초과 — 스프링본이 튄다:\n" + string.Join("\n", bad));
        }

        [Test]
        public void EveryEntry_UsesKnownCategoryAndBucket()
        {
            var bad = new List<string>();
            foreach (var e in DefaultMotionCatalog.All)
            {
                // idle/react는 감정 폴더(Moods), touch는 부위 폴더(Parts)를 쓴다 — DefaultVrmaScan이 그 어휘로만 스캔한다.
                string[] valid;
                if (e.Category == "idle" || e.Category == "react") valid = DefaultVrmaScan.Moods;
                else if (e.Category == "touch") valid = DefaultVrmaScan.Parts;
                else { bad.Add($"{Id(e)} 알 수 없는 카테고리 '{e.Category}'"); continue; }

                if (!valid.Contains(e.Bucket))
                    bad.Add($"{Id(e)} 알 수 없는 버킷 '{e.Bucket}' (허용: {string.Join(",", valid)})");
            }
            Assert.IsEmpty(bad, "스캔이 무시할 폴더로 생성하면 클립이 조용히 사라진다:\n" + string.Join("\n", bad));
        }

        [Test]
        public void Entries_HaveNoDuplicatePaths()
        {
            var dup = DefaultMotionCatalog.All
                .GroupBy(Id)
                .Where(g => g.Count() > 1)
                .Select(g => $"{g.Key} ×{g.Count()}")
                .ToList();
            Assert.IsEmpty(dup, "같은 경로를 두 항목이 쓰면 뒤엣것이 앞엣것을 덮어쓴다:\n" + string.Join("\n", dup));
        }

        /// <summary>
        /// wave는 카탈로그에서 상한에 가장 가까운 클립(387.4/420 = 92%)이다. 타이밍·진폭을 건드리면
        /// 조용히 상한을 넘길 수 있으므로 현재 값을 못 박는다 — 값이 바뀌면 의도한 변경인지 확인하고
        /// 여기 기준값을 갱신할 것. (참값 쿼터니언 각속도 기준, 2026-08-19 실측.)
        /// </summary>
        [Test]
        public void Wave_AngularSpeedStaysPinnedNearCeiling()
        {
            var wave = DefaultMotionCatalog.All.Single(e => e.FileName == "wave");
            float v = wave.Build().MaxAngularSpeedDegPerSec();
            Assert.AreEqual(375.057f, v, 2f,
                $"wave 최대 각속도가 실측 기준(375.057도/초)에서 벗어났다: {v:0.000}도/초. " +
                $"상한은 {VrmaBuilder.SpringBoneSafeDegPerSec}도/초다 — 카탈로그에서 여전히 가장 빠르다. " +
                "위팔 roll을 40 → 65로 올리면서 올리는·내리는 구간을 각각 0.15초씩 늘려 맞춘 값이라, " +
                "타이밍을 되돌리면 상한을 넘는다(0.35/0.30초 그대로면 422.7도/초).");
            Assert.Less(v, VrmaBuilder.SpringBoneSafeDegPerSec, "wave가 스프링본 안전 상한을 넘었다");
        }
        // ───────────────────────────────── 손이 실제로 가는 자리
        //
        // 이 파일의 나머지 검사는 전부 "각도"만 본다 — 안식 자세 끝점, 각속도, 폴더 이름.
        // 그래서 손이 어디로 가는지는 아무도 보지 않았고, 여덟 클립이 "안는다·팔짱·얼굴에 손"이라고
        // 주석에 적어 놓고 실제로는 팔을 양옆으로 벌린 채 있어도 초록불이었다(손이 어깨 바깥
        // 0.4~0.6 m). 아래 두 검사는 익스포터 골격(VrmaExporter.BuildRig/ApplyPose)을 그대로 세워
        // 손목·팔꿈치 월드 좌표를 재고, 그 값이 주석이 말하는 자리인지 확인한다.
        //
        // 리플렉션을 쓰는 이유: BuildRig/ApplyPose는 private이고, 이 검사가 봐야 하는 건 "테스트가
        // 다시 유도한 기하"가 아니라 "익스포터가 실제로 쓰는 기하"다. 다시 유도하면 같은 착각을
        // 두 번 하게 된다. 두 어셈블리 모두 Editor 전용이고 테스트 asmdef가 OpenMascotAI.Vrma.Authoring를
        // 참조하므로 여기서 그대로 세울 수 있다.

        /// <summary>손목 위치 허용 오차(미터). 되돌림은 0.3~0.55 m씩 어긋나므로 이 값이면 확실히 잡는다.</summary>
        const float PlacementToleranceM = 0.05f;

        /// <summary>(클립 파일명, 시각, 본, 기대 월드 위치) — 기대값은 실측이고 각 클립 주석에도 같은 수가 적혀 있다.</summary>
        static readonly (string clip, float t, HumanBodyBones bone, Vector3 want)[] Placements =
        {
            // 등 뒤에서 만나는 두 손(옛 값은 몸 앞 z +0.22에 0.87 m 벌어져 있었다)
            ("hands_behind", 2.35f, HumanBodyBones.LeftHand, new Vector3(-0.068f, 1.056f, -0.160f)),
            ("hands_behind", 2.35f, HumanBodyBones.RightHand, new Vector3(0.066f, 1.059f, -0.170f)),
            // 팔짱 — 손목이 반대쪽으로 넘어간다
            ("arms_cross", 1.75f, HumanBodyBones.LeftHand, new Vector3(0.045f, 1.250f, 0.157f)),
            ("arms_cross", 1.75f, HumanBodyBones.RightHand, new Vector3(-0.040f, 1.194f, 0.137f)),
            ("arms_folded_idle", 3.20f, HumanBodyBones.LeftHand, new Vector3(0.029f, 1.245f, 0.164f)),
            ("arms_folded_idle", 3.20f, HumanBodyBones.RightHand, new Vector3(-0.050f, 1.191f, 0.143f)),
            // 자기 포옹 — 두 손목이 반대쪽 갈비뼈 위로
            ("self_hug", 2.75f, HumanBodyBones.LeftHand, new Vector3(0.068f, 1.298f, 0.180f)),
            ("self_hug", 2.75f, HumanBodyBones.RightHand, new Vector3(-0.069f, 1.354f, 0.144f)),
            // 가슴 앞에서 모이는 두 손
            ("hands_together", 1.65f, HumanBodyBones.LeftHand, new Vector3(-0.048f, 1.231f, 0.188f)),
            ("hands_together", 1.65f, HumanBodyBones.RightHand, new Vector3(0.054f, 1.233f, 0.190f)),
            // 얼굴 접촉 — 턱 아래·입가
            ("chin_touch", 3.00f, HumanBodyBones.RightHand, new Vector3(0.055f, 1.403f, 0.115f)),
            ("yawn", 1.70f, HumanBodyBones.RightHand, new Vector3(0.047f, 1.472f, 0.002f)),
            // 옆머리 — 손목과 들린 팔꿈치를 함께 잡는다(옛 값은 머리 위 y 1.766)
            ("hair_fix", 1.55f, HumanBodyBones.LeftHand, new Vector3(-0.110f, 1.572f, 0.010f)),
            ("hair_fix", 1.55f, HumanBodyBones.LeftLowerArm, new Vector3(-0.347f, 1.581f, 0.043f)),
            // 손 흔들기 — 실루엣이 관건이라 팔꿈치도 잡는다(옛 값은 팔꿈치 1.567 = 어깨 위 0.167뿐)
            ("wave", 1.75f, HumanBodyBones.RightHand, new Vector3(0.218f, 1.895f, 0.000f)),
            ("wave", 1.75f, HumanBodyBones.RightLowerArm, new Vector3(0.244f, 1.656f, 0.000f)),
            // 팔 흔들기 — 옛 값은 손목 y 1.220(안식 0.940과 머리 1.500의 정확히 중간 = 허리 높이)
            ("arm_wave", 1.25f, HumanBodyBones.LeftHand, new Vector3(-0.459f, 1.812f, 0.013f)),
            ("arm_wave", 1.25f, HumanBodyBones.LeftLowerArm, new Vector3(-0.334f, 1.608f, 0.001f)),
            // 뿌리치기 — 손이 등 쪽으로 빠진다(옛 값은 매달린 팔 pitch 부호가 뒤집혀 몸 앞 z +0.23으로 나와 있었다)
            ("pull_away", 0.75f, HumanBodyBones.LeftHand, new Vector3(-0.433f, 1.013f, -0.040f)),
            // 손 잡기 — 손이 잡아주는 사람 쪽(앞)으로 이끌린다(옛 값은 등 뒤 z −0.08)
            ("hold_hand", 1.60f, HumanBodyBones.LeftHand, new Vector3(-0.554f, 1.186f, 0.043f)),
            // 민감 반응 — 가슴 가림(자기 포옹 팔)·아래 가림(2026-08-28 실측)
            ("s0_cover_flinch", 1.0f, HumanBodyBones.LeftHand, new Vector3(0.033f, 1.309f, 0.195f)),
            ("s0_cover_flinch", 1.0f, HumanBodyBones.RightHand, new Vector3(-0.095f, 1.366f, 0.126f)),
            ("s0_hands_guard", 1.0f, HumanBodyBones.LeftHand, new Vector3(-0.096f, 0.929f, 0.036f)),
            ("s0_hands_guard", 1.0f, HumanBodyBones.RightHand, new Vector3(0.092f, 0.927f, 0.035f)),
        };

        [Test]
        public void HandTargets_LandWhereTheDocSays()
        {
            var bad = new List<string>();
            var root = BuildExportRig(out var bones);
            try
            {
                foreach (var (clip, t, bone, want) in Placements)
                {
                    var got = WorldPos(bones, clip, t, bone);
                    float d = Vector3.Distance(got, want);
                    if (d > PlacementToleranceM)
                        bad.Add($"{clip} t={t:0.00}s {bone}: {Fmt(got)} (기대 {Fmt(want)}, 어긋남 {d:0.000} m)");
                }
            }
            finally { Object.DestroyImmediate(root); }

            Assert.IsEmpty(bad,
                "손목·팔꿈치가 주석이 말하는 자리에 있지 않다. 각도만 보고 고치지 말 것 — " +
                "이 수들은 익스포터 골격 위에서 실측한 값이고, 클립 주석에도 같은 수가 적혀 있다:\n"
                + string.Join("\n", bad));
        }

        /// <summary>
        /// 위치 표가 "그 순간의 숫자"라면 이 검사는 "그 자세가 뜻하는 것"을 본다 —
        /// 중앙선을 넘는가, 등 뒤인가, 팔꿈치가 어깨 위인가. 표를 통째로 갈아 끼우는 되돌림도 여기서 걸린다.
        /// 기준선: 어깨 y=1.40, 머리 본 y=1.50, 안식 손목 y=0.940·x=±0.348, 몸통 표면 z≈±0.10.
        /// </summary>
        [Test]
        public void MidlineAndSilhouette_MatchTheStatedIntent()
        {
            var bad = new List<string>();
            var root = BuildExportRig(out var bones);
            try
            {
                // 반대쪽으로 넘어가야 하는 자세: 왼손은 +x, 오른손은 −x로 간다.
                foreach (var (clip, t) in new[] { ("arms_cross", 1.75f), ("arms_folded_idle", 3.20f), ("self_hug", 2.75f) })
                {
                    var l = WorldPos(bones, clip, t, HumanBodyBones.LeftHand);
                    var r = WorldPos(bones, clip, t, HumanBodyBones.RightHand);
                    if (l.x <= 0f) bad.Add($"{clip}: 왼손이 중앙선을 넘지 못했다(x={l.x:0.000})");
                    if (r.x >= 0f) bad.Add($"{clip}: 오른손이 중앙선을 넘지 못했다(x={r.x:0.000})");
                }

                // 가슴 앞에서 만나는 두 손 — 0.15 m 안으로 모여야 한다(옛 값은 1.19 m 벌어져 있었다).
                {
                    var l = WorldPos(bones, "hands_together", 1.65f, HumanBodyBones.LeftHand);
                    var r = WorldPos(bones, "hands_together", 1.65f, HumanBodyBones.RightHand);
                    float gap = Vector3.Distance(l, r);
                    if (gap > 0.15f) bad.Add($"hands_together: 두 손 간격 {gap:0.000} m — 만나지 않는다");
                    if (l.z < 0.12f || r.z < 0.12f) bad.Add($"hands_together: 손이 가슴 앞이 아니다(z {l.z:0.000}/{r.z:0.000})");
                }

                // 등 뒤 — 몸통 뒷면(z≈−0.10)보다 뒤에 있고 서로 가까워야 한다.
                {
                    var l = WorldPos(bones, "hands_behind", 2.35f, HumanBodyBones.LeftHand);
                    var r = WorldPos(bones, "hands_behind", 2.35f, HumanBodyBones.RightHand);
                    if (l.z > -0.12f || r.z > -0.12f) bad.Add($"hands_behind: 손이 등 뒤가 아니다(z {l.z:0.000}/{r.z:0.000})");
                    float gap = Vector3.Distance(l, r);
                    if (gap > 0.25f) bad.Add($"hands_behind: 두 손 간격 {gap:0.000} m — 등 뒤에서 만나지 않는다");
                }

                // 얼굴 접촉 — 머리 본 기준 수평 0.15 m 안, 턱 높이(y≥1.38) 위.
                foreach (var (clip, t) in new[] { ("chin_touch", 3.00f), ("yawn", 1.70f) })
                {
                    var h = WorldPos(bones, clip, t, HumanBodyBones.RightHand);
                    var head = WorldPos(bones, clip, t, HumanBodyBones.Head);
                    float flat = new Vector2(h.x - head.x, h.z - head.z).magnitude;
                    if (flat > 0.15f) bad.Add($"{clip}: 손이 얼굴에서 수평으로 {flat:0.000} m 떨어져 있다");
                    if (h.y < 1.38f) bad.Add($"{clip}: 손이 턱보다 한참 아래다(y={h.y:0.000})");
                }

                // 옆머리 — 머리 옆(위가 아니라)이어야 한다.
                {
                    var h = WorldPos(bones, "hair_fix", 1.55f, HumanBodyBones.LeftHand);
                    if (h.y > 1.62f) bad.Add($"hair_fix: 손이 머리 위로 지나간다(y={h.y:0.000})");
                    if (h.x < -0.20f) bad.Add($"hair_fix: 손이 머리에서 너무 멀다(x={h.x:0.000})");
                }

                // 뿌리치기 — 손이 만진 사람 쪽(앞)이 아니라 등 쪽으로 빠져야 "뿌리치기"다.
                // 매달린 팔은 pitch 양수가 뒤다 — 부호가 뒤집히면 손을 내미는 반대 동작이 된다.
                {
                    var h = WorldPos(bones, "pull_away", 0.75f, HumanBodyBones.LeftHand);
                    if (h.z > -0.03f) bad.Add($"pull_away: 손이 뒤로 빠지지 않았다(z={h.z:0.000})");
                }

                // 손 잡기 — 잡아주는 사람은 몸 앞에 있으므로 손이 앞으로 이끌려야 한다.
                {
                    var h = WorldPos(bones, "hold_hand", 1.60f, HumanBodyBones.LeftHand);
                    if (h.z < 0.02f) bad.Add($"hold_hand: 손이 앞으로 이끌리지 않았다(z={h.z:0.000})");
                }

                // 손 흔들기 두 종 — 팔꿈치가 어깨(y=1.40)보다 0.18 m 이상 높고 손이 머리보다 위.
                foreach (var (clip, t, hand, elbow) in new[]
                {
                    ("wave", 1.75f, HumanBodyBones.RightHand, HumanBodyBones.RightLowerArm),
                    ("arm_wave", 1.25f, HumanBodyBones.LeftHand, HumanBodyBones.LeftLowerArm),
                })
                {
                    var h = WorldPos(bones, clip, t, hand);
                    var e = WorldPos(bones, clip, t, elbow);
                    if (e.y - 1.40f < 0.18f) bad.Add($"{clip}: 팔꿈치가 어깨 위 {e.y - 1.40f:0.000} m뿐이다 — 반쯤 든 어깨로 읽힌다");
                    if (h.y < 1.70f) bad.Add($"{clip}: 손이 머리 높이까지 오지 않는다(y={h.y:0.000})");
                }
            }
            finally { Object.DestroyImmediate(root); }

            Assert.IsEmpty(bad, "자세가 주석이 말하는 뜻과 다르다:\n" + string.Join("\n", bad));
        }

        // ───────────────────────────────── T포즈 실루엣 금지
        //
        // 위의 검사들은 전부 "각도"이거나 "특정 클립의 특정 손 좌표"다. 그래서 show_arm은
        // 위팔 roll 10→8·아래팔 roll 2→0이라는 멀쩡해 보이는 오일러 값으로 0.93초 동안
        // 바인드 T포즈와 2° 안쪽인 자세를 유지하면서도 전 검사를 통과했다(2026-08-19 사용자 제보,
        // RadDollV3_VRM 실측 위팔 고도 −0.3°·팔꿈치 굽힘 0.4° vs 바인드 T포즈 +0.3°/0.3°).
        //
        // 그래서 여기서는 오일러 값을 보지 않는다. 익스포터 골격에 포즈를 얹어 만들어진 기하에서
        // (1) 위팔이 수평에 얼마나 가까운가(고도)와 (2) 팔꿈치가 얼마나 접혔는가(굽힘)를 재고,
        // 둘 다 작은 상태로 몇 프레임 이상 머무는 클립을 잡는다. 지나가는 건 허용한다 —
        // 팔을 올렸다 내리는 클립은 반드시 수평을 통과하기 때문이다.

        /// <summary>이보다 수평에 가까우면 "옆으로 뻗은"(도). 바인드 T포즈가 0°다.</summary>
        const float TPoseElevationDeg = 10f;
        /// <summary>이보다 덜 접히면 "곧게 편"(도). 안식 자세의 팔꿈치가 12°다.</summary>
        const float TPoseBendDeg = 5f;
        /// <summary>
        /// 두 조건이 동시에 참인 채로 <b>연속</b> 허용되는 최대 프레임 수(60fps = 1/6초).
        /// 통과는 허용하고 체류만 잡기 위한 값이다 — 팔을 어깨 위로 올리는 클립은 반드시 수평을 지난다.
        /// 실측(2026-08-20, 익스포터 골격): 정당한 통과의 최대는 wave·arm_wave의 6프레임(0.1초, 팔이
        /// 올라가고 내려오며 수평을 가로지르는 구간)이고, 옛 show_arm 결함은 56프레임(0.93초)이었다.
        /// 10은 그 사이에 있어 양쪽 모두에 여유가 있다.
        /// </summary>
        const int TPoseMaxFrames = 10;

        [Test]
        public void NoClip_HoldsANearTPoseSilhouette()
        {
            var bad = new List<string>();
            var seen = new List<string>();
            var root = BuildExportRig(out var bones);
            try
            {
                foreach (var e in DefaultMotionCatalog.All)
                {
                    var b = e.Build();
                    int frames = b.FrameCount;
                    int runL = 0, runR = 0, maxL = 0, maxR = 0, totalL = 0, totalR = 0;
                    for (int f = 0; f < frames; f++)
                    {
                        ApplyExportPose(bones, b.SampleAt(f / (float)b.Fps));
                        runL = IsNearTPose(bones, false) ? runL + 1 : 0;
                        runR = IsNearTPose(bones, true) ? runR + 1 : 0;
                        if (runL > maxL) maxL = runL;
                        if (runR > maxR) maxR = runR;
                        if (runL > 0) totalL++;
                        if (runR > 0) totalR++;
                    }
                    int worst = Mathf.Max(maxL, maxR);
                    if (worst > 0) seen.Add($"{Id(e)} 왼팔 {maxL}f(합 {totalL})·오른팔 {maxR}f(합 {totalR})");
                    if (worst > TPoseMaxFrames)
                        bad.Add($"{Id(e)}: 연속 왼팔 {maxL}프레임·오른팔 {maxR}프레임 " +
                                $"(전체 {frames}프레임 중, 허용 {TPoseMaxFrames})");
                }
            }
            finally { Object.DestroyImmediate(root); }

            Assert.IsEmpty(bad,
                $"팔이 수평(고도 |{TPoseElevationDeg}°| 미만)에서 곧게 편 채(팔꿈치 {TPoseBendDeg}° 미만) " +
                "머무는 클립이 있다 — 화면에서는 T포즈로 보인다. 오일러 값이 그럴듯해 보여도 " +
                "실제 기하는 그렇지 않을 수 있으니 각도를 눈으로 보고 판단하지 말 것:\n"
                + string.Join("\n", bad)
                + "\n(참고) 조건에 한 프레임이라도 걸린 클립(연속 최대): " + string.Join(", ", seen));
        }

        /// <summary>익스포터 골격에 이미 얹힌 포즈에서 한쪽 팔이 "수평 + 곧게 폄"인가.</summary>
        static bool IsNearTPose(Dictionary<HumanBodyBones, Transform> bones, bool right)
        {
            var shoulder = bones[right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm].position;
            var elbow = bones[right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm].position;
            var hand = bones[right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand].position;

            var upper = elbow - shoulder;
            if (upper.sqrMagnitude < 1e-8f) return false;
            float elevation = Mathf.Asin(Mathf.Clamp(upper.y / upper.magnitude, -1f, 1f)) * Mathf.Rad2Deg;
            float bend = Vector3.Angle(upper, hand - elbow);
            return Mathf.Abs(elevation) < TPoseElevationDeg && bend < TPoseBendDeg;
        }

        /// <summary>대기(loading) 클립의 발 이동 상한(m) — 세계 좌표 실측 기준.</summary>
        const float LoadingFootSwayX = 0.13f, LoadingFootSwayZ = 0.04f;

        /// <summary>
        /// 대기 클립은 발이 공중에서 흔들리면 안 된다.
        ///
        /// 서버 응답을 기다리는 동안 **루프로 계속** 도는 클립이라(VrmMotionScheduler, loop=true)
        /// idle보다 차분해야 한다. 각도가 아니라 발의 월드 좌표를 재는 이유는 위 손목 검사와 같다 —
        /// 다리 각도만 보면 클립이 거짓말한다.
        ///
        /// 회귀 방어(2026-08-26): sway_wait이 허벅지와 정강이를 **반대쪽 다리끼리** 짝지어
        /// (LeftUpperLeg + RightLowerLeg) 어느 쪽도 무릎 보정을 못 받았다. 발 앞뒤 이동이
        /// 0.088 m로 같은 동작을 하는 light_step(0.034)의 2.6배였다. 골반 roll·이동도 커서
        /// 좌우로 0.22 m를 쓸었다.
        /// </summary>
        [Test]
        public void LoadingClips_KeepFeetPlanted()
        {
            var rig = BuildExportRig(out var bones);
            try
            {
                var bad = new List<string>();
                foreach (var e in DefaultMotionCatalog.All.Where(x => x.Bucket == "loading"))
                {
                    var b = e.Build();
                    foreach (var foot in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
                    {
                        float minX = float.MaxValue, maxX = float.MinValue;
                        float minZ = float.MaxValue, maxZ = float.MinValue;
                        for (int i = 0; i <= 60; i++)
                        {
                            ApplyExportPose(bones, b.SampleAt(b.Length * i / 60f));
                            var pos = bones[foot].position;
                            minX = Mathf.Min(minX, pos.x); maxX = Mathf.Max(maxX, pos.x);
                            minZ = Mathf.Min(minZ, pos.z); maxZ = Mathf.Max(maxZ, pos.z);
                        }
                        float spanX = maxX - minX, spanZ = maxZ - minZ;
                        if (spanX > LoadingFootSwayX)
                            bad.Add($"{Id(e)} {foot} 좌우 {spanX:F3} m > {LoadingFootSwayX:F2}");
                        if (spanZ > LoadingFootSwayZ)
                            bad.Add($"{Id(e)} {foot} 앞뒤 {spanZ:F3} m > {LoadingFootSwayZ:F2} " +
                                    "(허벅지·정강이를 같은 쪽끼리 짝지었는지 확인 — 엇갈리면 무릎 보정이 안 된다)");
                    }
                }
                Assert.IsEmpty(bad, "대기 중 발이 뜬다 — " + string.Join(" / ", bad));
            }
            finally { Object.DestroyImmediate(rig); }
        }

        /// <summary>전 클립 공통, 발 X 변위(안식 자세 기준)의 시간 평균 상한(m).</summary>
        const float SustainedFootShiftX = 0.010f;

        /// <summary>
        /// 어떤 클립도 캐릭터를 옆으로 끌고 가서 세워 두면 안 된다.
        ///
        /// 풋 IK가 없어 골반 X 오프셋·roll이 그대로 발의 좌우 이동이 된다. 좌우 왕복(sway·light_step)은
        /// 생동감이라 순간 이동폭을 재면 억울하게 걸리므로, **시간 평균**을 잰다 — 왕복은 평균이 0에
        /// 가깝고, 한쪽 오프셋을 클립 내내 유지하는 클립(think_tilt·weight_off류)만 걸린다.
        /// 그 클립이 재생되는 동안 캐릭터 전체가 옆으로 밀려나 있다가 끝나야 돌아온다는 뜻이기 때문이다
        /// (2026-08-28 제보: "재생 중 왼쪽으로 살짝 이동했다가 끝나면 원위치").
        /// 체중이 실린 "기울기" 인상은 골반 roll·yaw 회전이 만들므로 위치 오프셋을 줄여도 남는다.
        /// </summary>
        [Test]
        public void AllClips_DoNotParkSideways()
        {
            var rig = BuildExportRig(out var bones);
            try
            {
                var bad = new List<string>();
                foreach (var e in DefaultMotionCatalog.All)
                {
                    var b = e.Build();
                    foreach (var foot in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
                    {
                        ApplyExportPose(bones, b.SampleAt(0f));   // t=0 = 안식 자세(EveryEntry_StartsAndEndsAtRestPose가 보장)
                        float restX = bones[foot].position.x;
                        float sum = 0f;
                        const int samples = 60;
                        for (int i = 0; i <= samples; i++)
                        {
                            ApplyExportPose(bones, b.SampleAt(b.Length * i / samples));
                            sum += bones[foot].position.x - restX;
                        }
                        float mean = sum / (samples + 1);
                        if (Mathf.Abs(mean) > SustainedFootShiftX)
                            bad.Add($"{Id(e)} {foot} 평균 좌우 이동 {mean:+0.000;-0.000} m > ±{SustainedFootShiftX:F3}");
                    }
                }
                Assert.IsEmpty(bad, "클립이 캐릭터를 옆으로 세워 둔다 — 지속 골반 X 오프셋(또는 편측 roll)을 줄일 것:\n" + string.Join("\n", bad));
            }
            finally { Object.DestroyImmediate(rig); }
        }

        /// <summary>전 클립 공통, 발 X 변위(안식 자세 기준)의 순간 상한(m).</summary>
        const float TransientFootShiftX = 0.020f;

        /// <summary>
        /// 왕복형 체중 이동도 발을 옆으로 몇 cm씩 끌면 안 된다.
        ///
        /// AllClips_DoNotParkSideways는 시간 평균만 재서 좌우 왕복(sway·light_step·sway_wait류)을
        /// 통과시켰는데, 그 클립들은 순간적으로 골반 roll 4~6°가 발을 한쪽으로 4~10cm씩 끌었다 —
        /// 화면에서는 "캐릭터가 왼쪽으로 살짝 이동했다가 원위치"로 보인다(2026-08-28 2차 제보:
        /// 평균 상한 도입 후에도 대기 모션에서 재현). 순간 |Δx|를 상한으로 잡아 왕복형까지 막는다.
        /// 체중 이동 인상은 골반 roll(+양쪽 허벅지 카운터 roll로 발 고정)·척추 기울기가 만든다.
        /// </summary>
        [Test]
        public void AllClips_KeepFeetNearHome()
        {
            var rig = BuildExportRig(out var bones);
            try
            {
                var bad = new List<string>();
                foreach (var e in DefaultMotionCatalog.All)
                {
                    var b = e.Build();
                    foreach (var foot in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
                    {
                        ApplyExportPose(bones, b.SampleAt(0f));
                        float restX = bones[foot].position.x;
                        float worst = 0f; float worstT = 0f;
                        const int samples = 60;
                        for (int i = 0; i <= samples; i++)
                        {
                            float t = b.Length * i / samples;
                            ApplyExportPose(bones, b.SampleAt(t));
                            float dx = bones[foot].position.x - restX;
                            if (Mathf.Abs(dx) > Mathf.Abs(worst)) { worst = dx; worstT = t; }
                        }
                        if (Mathf.Abs(worst) > TransientFootShiftX)
                            bad.Add($"{Id(e)} {foot} 순간 좌우 이동 {worst:+0.000;-0.000} m (t={worstT:0.00}s) > ±{TransientFootShiftX:F3}");
                    }
                }
                Assert.IsEmpty(bad, "발이 옆으로 쓸린다 — 골반 roll엔 양쪽 허벅지 카운터 roll, X 오프셋은 ±0.012 이하로:\n" + string.Join("\n", bad));
            }
            finally { Object.DestroyImmediate(rig); }
        }

        /// <summary>민감 반응 클립(스펙 2026-08-28 §4)의 손 위치 계약 — 각도가 아니라 월드 좌표를 잰다(HandTargets와 같은 이유).</summary>
        [Test]
        public void SensitiveClips_HandsLandOnGuardedRegions()
        {
            var rig = BuildExportRig(out var bones);
            try
            {
                // 가슴 가림(s0_cover_flinch, 홀드 1.0s): 두 손목이 가슴 앞 영역(|x|≤0.20, y 1.00~1.40, z 0.00~0.25)
                foreach (var bone in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                {
                    var w = WorldPos(bones, "s0_cover_flinch", 1.0f, bone);
                    Assert.LessOrEqual(Mathf.Abs(w.x), 0.20f, $"cover_flinch {bone} x={w.x:F3}");
                    Assert.IsTrue(w.y >= 1.00f && w.y <= 1.40f, $"cover_flinch {bone} y={w.y:F3}");
                    Assert.IsTrue(w.z >= 0.00f && w.z <= 0.25f, $"cover_flinch {bone} z={w.z:F3}");
                }
                // 아래 가림(s0_hands_guard, 홀드 1.0s): 두 손목이 골반 앞(|x|≤0.15, y 0.70~1.00, z 0.00~0.22)
                foreach (var bone in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                {
                    var w = WorldPos(bones, "s0_hands_guard", 1.0f, bone);
                    Assert.LessOrEqual(Mathf.Abs(w.x), 0.15f, $"hands_guard {bone} x={w.x:F3}");
                    Assert.IsTrue(w.y >= 0.70f && w.y <= 1.00f, $"hands_guard {bone} y={w.y:F3}");
                    Assert.IsTrue(w.z >= 0.00f && w.z <= 0.22f, $"hands_guard {bone} z={w.z:F3}");
                }
            }
            finally { Object.DestroyImmediate(rig); }
        }

        [Test]
        public void SensitiveClips_AreRegisteredWithStagePrefixes()
        {
            string[] expected = { "s0_cover_flinch", "s1_shrink_back", "s2_swat_angry", "s0_hands_guard", "s1_crouch_shy", "s2_stomp_angry" };
            foreach (var name in expected)
                Assert.IsTrue(DefaultMotionCatalog.All.Any(e => e.FileName == name && (e.Bucket == "chest" || e.Bucket == "lower")),
                    $"카탈로그에 {name} 없음");
        }

        static string Fmt(Vector3 v) => $"({v.x:+0.000;-0.000}, {v.y:0.000}, {v.z:+0.000;-0.000})";

        /// <summary>클립을 t에서 샘플해 골격에 얹고 본의 월드 위치를 읽는다.</summary>
        static Vector3 WorldPos(Dictionary<HumanBodyBones, Transform> bones, string clip, float t, HumanBodyBones bone)
        {
            var entry = DefaultMotionCatalog.All.Single(e => e.FileName == clip);
            ApplyExportPose(bones, entry.Build().SampleAt(t));
            return bones[bone].position;
        }

        /// <summary>익스포터가 쓰는 바로 그 T포즈 골격을 세운다(private이라 리플렉션).</summary>
        static GameObject BuildExportRig(out Dictionary<HumanBodyBones, Transform> bones)
        {
            var mi = typeof(VrmaExporter).GetMethod("BuildRig", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.NotNull(mi, "VrmaExporter.BuildRig가 없다 — 이름이 바뀌었다면 이 검사도 함께 고칠 것");
            var args = new object[] { null };
            var root = (GameObject)mi.Invoke(null, args);
            bones = (Dictionary<HumanBodyBones, Transform>)args[0];
            return root;
        }

        /// <summary>익스포터가 프레임마다 하는 것과 같은 방식으로 포즈를 골격에 얹는다(private이라 리플렉션).</summary>
        static void ApplyExportPose(Dictionary<HumanBodyBones, Transform> bones, VrmaPose pose)
        {
            var mi = typeof(VrmaExporter).GetMethod("ApplyPose", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.NotNull(mi, "VrmaExporter.ApplyPose가 없다 — 이름이 바뀌었다면 이 검사도 함께 고칠 것");
            mi.Invoke(null, new object[] { bones, pose });
        }
    }
}
