// ──────────────────────────────────────────────────────────────────────────────
// Editor/Vrma/DefaultMotionCatalog.cs
// 앱 동봉 기본 VRMA 클립 52종(idle 감정별·touch 부위별·react)의 절차적 정의표 — 각 Build*가 VrmaBuilder로 키프레임을
// 찍고, GenerateAll(메뉴 Tools/OpenMascotAI/Dev/기본 VRMA 생성 또는 -executeMethod)이 CharacterPacks/DefaultVrma/<category>/<bucket>/
// <name>.vrma로 내보낸다. 보정 규약: 골반 roll에는 허벅지 카운터 roll(발 고정), 중앙선을 넘는 팔은 yaw 필수(ArmTarget 표),
// 첫·끝 키는 안식 자세, 극값 사이 영교차 키로 접선 가드 무력화 방지, 각속도 420도/초 이하(스프링본).
// DefaultMotionCatalogTests가 손 목표 좌표·발 고정·각속도를 지키고, VrmaCatalogAudit가 기하 보고서를 만든다.
// EN: Procedural definition table for the 52 bundled VRMA clips (idle by emotion, touch by body part, react).
//     Each Build* authors keyframes with VrmaBuilder; GenerateAll (menu or -executeMethod) exports them under
//     CharacterPacks/DefaultVrma. Conventions: thigh counter-roll keeps feet planted, yaw is mandatory to cross the
//     midline (ArmTarget table), rest pose at both ends, zero-crossing keys between extremes, <=420 deg/s.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.IO;
using OpenMascotAI.Characters;
using OpenMascotAI.Characters.Vrm;
using UnityEditor;
using UnityEngine;

namespace OpenMascotAI.Vrma
{
    /// <summary>
    /// 앱 동봉 기본 .vrma 세트의 정의 목록(스펙 §5). CharacterPacks/DefaultVrma는 git 미추적 생성물이라
    /// 이 코드가 유일한 출처다 — 클립을 잃어버리면 여기서 다시 만든다.
    /// 헤드리스: -executeMethod OpenMascotAI.Vrma.DefaultMotionCatalog.GenerateAll
    /// </summary>
    public static class DefaultMotionCatalog
    {
        /// <summary>클립 하나의 정의 — 어느 폴더에 어떤 이름으로, 어떻게 만들지.</summary>
        public readonly struct Entry
        {
            /// <summary>상위 폴더 — "idle" / "touch" / "react". 런타임 DefaultVrmaScan이 이 폴더 구조를 키로 읽어 VrmMotionSet이 고른다.</summary>
            public readonly string Category;   // "idle" / "touch" / "react"
            /// <summary>하위 폴더 — 감정(neutral/happy/sad/angry/loading) 또는 부위(head/body/arm/leg/chest/lower/general).</summary>
            public readonly string Bucket;     // 감정 또는 부위 폴더명
            /// <summary>파일명(확장자 없음). 익스포트 시 ".vrma"가 붙는다.</summary>
            public readonly string FileName;   // 확장자 없음
            /// <summary>클립 저작 함수. 부를 때마다 새 VrmaBuilder를 만든다(테스트·감사·생성이 각자 독립 인스턴스를 얻는다).</summary>
            public readonly Func<VrmaBuilder> Build;

            /// <summary>정의 한 줄 — Entries 표에서만 만든다.</summary>
            public Entry(string category, string bucket, string fileName, Func<VrmaBuilder> build)
            { Category = category; Bucket = bucket; FileName = fileName; Build = build; }
        }

        /// <summary>카탈로그 전체(읽기 전용). 테스트와 VrmaCatalogAudit가 순회한다.</summary>
        public static IReadOnlyList<Entry> All => Entries;

        /// <summary>클립 정의표 — 순서는 생성 로그 순서일 뿐이며 (Category, Bucket, FileName)이 유일해야 한다(테스트가 중복을 잡는다).</summary>
        static readonly List<Entry> Entries = new List<Entry>
        {
            new Entry("idle", "neutral", "sway", BuildSway),
            new Entry("idle", "neutral", "stretch", BuildStretch),
            new Entry("idle", "neutral", "look_around", BuildIdleLookAround),
            new Entry("idle", "neutral", "neck_roll", BuildIdleNeckRoll),
            new Entry("idle", "neutral", "hair_fix", BuildIdleHairFix),
            new Entry("idle", "neutral", "yawn", BuildIdleYawn),
            new Entry("idle", "happy", "light_step", BuildHappyLightStep),
            new Entry("idle", "happy", "body_sway", BuildHappyBodySway),
            new Entry("idle", "happy", "hands_behind", BuildHappyHandsBehind),
            new Entry("idle", "happy", "hum_nod", BuildHappyHumNod),
            new Entry("idle", "sad", "shoulder_droop", BuildSadShoulderDroop),
            new Entry("idle", "sad", "head_low", BuildSadHeadLow),
            new Entry("idle", "sad", "sigh", BuildSadSigh),
            new Entry("idle", "sad", "self_hug", BuildSadSelfHug),
            new Entry("idle", "angry", "arms_folded_idle", BuildAngryArmsFoldedIdle),
            new Entry("idle", "angry", "foot_tap", BuildAngryFootTap),
            new Entry("idle", "angry", "turn_away", BuildAngryTurnAway),
            new Entry("idle", "angry", "huff", BuildAngryHuff),
            new Entry("touch", "general", "wave", BuildWave),
            new Entry("touch", "general", "bow", BuildBow),
            new Entry("react", "loading", "think_tilt", BuildThinkTilt),
            new Entry("react", "loading", "sway_wait", BuildSwayWait),
            new Entry("react", "loading", "chin_touch", BuildChinTouch),
            new Entry("touch", "head", "lean_into", BuildHeadLeanInto),
            new Entry("touch", "head", "flinch", BuildHeadFlinch),
            new Entry("touch", "head", "headpat", BuildHeadPat),
            new Entry("touch", "head", "shy_turn", BuildHeadShyTurn),
            new Entry("touch", "body", "tickle_twist", BuildBodyTickleTwist),
            new Entry("touch", "body", "step_back", BuildBodyStepBack),
            new Entry("touch", "body", "wave_off", BuildBodyWaveOff),
            new Entry("touch", "body", "startle", BuildBodyStartle),
            new Entry("touch", "arm", "pull_away", BuildArmPullAway),
            new Entry("touch", "arm", "hold_hand", BuildArmHoldHand),
            new Entry("touch", "arm", "arm_wave", BuildArmWave),
            new Entry("touch", "arm", "show_arm", BuildArmShow),
            new Entry("touch", "leg", "knee_fold", BuildLegKneeFold),
            new Entry("touch", "leg", "weight_off", BuildLegWeightOff),
            new Entry("touch", "leg", "look_down", BuildLegLookDown),
            new Entry("touch", "general", "nod", BuildGeneralNod),
            new Entry("touch", "general", "head_tilt", BuildGeneralHeadTilt),
            new Entry("react", "happy", "bounce_joy", BuildHappyBounce),
            new Entry("react", "happy", "hands_together", BuildHappyHandsTogether),
            new Entry("react", "sad", "head_drop", BuildSadHeadDrop),
            new Entry("react", "sad", "shoulders_sag", BuildSadShouldersSag),
            new Entry("react", "angry", "arms_cross", BuildAngryArmsCross),
            new Entry("react", "angry", "foot_stomp", BuildAngryFootStomp),
            new Entry("touch", "chest", "s0_cover_flinch", BuildChestCoverFlinch),
            new Entry("touch", "chest", "s1_shrink_back", BuildChestShrinkBack),
            new Entry("touch", "chest", "s2_swat_angry", BuildChestSwatAngry),
            new Entry("touch", "lower", "s0_hands_guard", BuildLowerHandsGuard),
            new Entry("touch", "lower", "s1_crouch_shy", BuildLowerCrouchShy),
            new Entry("touch", "lower", "s2_stomp_angry", BuildLowerStompAngry),
        };

        /// <summary>
        /// 카탈로그 전 클립을 CharacterPacks/DefaultVrma/&lt;category&gt;/&lt;bucket&gt;/&lt;name&gt;.vrma로 내보낸다(기존 파일 덮어씀).
        /// 메뉴와 -batchmode -executeMethod 양쪽 진입점. 각속도가 SpringBoneSafeDegPerSec를 넘는 클립은 경고만 내고 그대로 쓴다 —
        /// 막는 쪽은 테스트다.
        /// </summary>
        [MenuItem("Tools/OpenMascotAI/Dev/기본 VRMA 생성(DefaultVrma)")]
        public static void GenerateAll()
        {
            var packRoot = CharacterPaths.PackRootDefault();
            var log = new List<string>();
            foreach (var e in Entries)
            {
                var dir = Path.Combine(packRoot, CharacterPaths.DefaultVrmaDirName, e.Category, e.Bucket);
                var path = Path.Combine(dir, e.FileName + ".vrma");
                var builder = e.Build();
                if (builder.MaxAngularSpeedDegPerSec() > VrmaBuilder.SpringBoneSafeDegPerSec)
                    Debug.LogWarning($"[DefaultMotionCatalog] {e.Category}/{e.Bucket}/{e.FileName} 각속도 상한 초과 — 스프링본이 튈 수 있다");
                log.Add(VrmaExporter.Write(builder, path));
            }
            Debug.Log($"[DefaultMotionCatalog] {Entries.Count}개 생성:\n" + string.Join("\n", log));
        }

        // ──────────────────────────────────────────── 팔 목표 자세 표(중앙선을 넘는 자세는 반드시 yaw를 쓴다)
        //
        // Unity의 Quaternion.Euler(p, y, r) = Ry·Rx·Rz다. yaw를 0으로 두면 ±X로 뻗은 팔의 방향이
        // (cos r, sin r·cos p, sin r·sin p)가 되어 손의 좌우 성분이 roll 하나로 정해진다 —
        // pitch는 이미 벌어진 팔을 앞뒤로 훑을 뿐이라 손이 몸 중앙선을 넘을 수 없다. 팔짱·가슴 앞
        // 모으기·자기 포옹·뒷짐·얼굴 접촉처럼 손이 중앙선 근처로 가야 하는 자세가 전부 이 함정에
        // 빠져 손이 어깨 바깥 0.4~0.6 m에 머물러 있었다. yaw는 마지막에 곱해지는 Ry라 팔 전체를
        // 수직축 둘레로 도는 수평 스윙이고, 팔꿈치가 접히는 평면까지 함께 돌려 아래팔이 몸 앞을
        // 가로지르게 만든다 — 중앙선을 넘으려면 yaw가 필수다.
        //
        // 두 번째 함정: 매달린 팔(방향 y성분 음수)에서는 pitch 양수가 뒤, 음수가 앞이다
        // (z = −sin r·sin p). 옛 hands_behind가 pitch −20으로 "뒤"를 의도했다가 손이 몸 앞
        // (z +0.22)으로 나온 원인이 이것이다.
        //
        // 아래 값은 익스포터 골격(VrmaExporter.Skeleton) 위에서 손목·팔꿈치 월드 위치를 목표로
        // 수치 역기구학으로 풀고 클립 전체를 다시 샘플해 확인한 것이다. 클립별 실측 좌표는 각
        // 함수 주석에 적어 뒀고, DefaultMotionCatalogTests.HandTargets_LandWhereTheDocSays가 지킨다.
        // 값을 손대면 그 테스트가 먼저 깨진다 — 각도만 보고 "그럴듯하다"고 판단하지 말 것.

        /// <summary>팔 한쪽의 목표 각도(어깨·위팔 오일러 도, 아래팔 roll 도).</summary>
        readonly struct ArmTarget
        {
            /// <summary>어깨·위팔의 목표 오일러(pitch, yaw, roll) 도. 위팔 roll은 안식 ±62°에서 보간된다.</summary>
            public readonly Vector3 Shoulder, Upper;
            /// <summary>아래팔 roll 목표(도) — 팔꿈치 굽힘. 안식 ±RestLowerArmDeg에서 보간된다.</summary>
            public readonly float LowerRoll;
            /// <summary>표 한 줄 — 값은 수치 역기구학으로 푼 실측치라 손으로 고치지 말 것(상단 주석).</summary>
            public ArmTarget(Vector3 shoulder, Vector3 upper, float lowerRoll)
            { Shoulder = shoulder; Upper = upper; LowerRoll = lowerRoll; }
        }

        /// <summary>
        /// 안식 자세 → 목표를 f만큼 각도 보간해 한쪽 팔(어깨·위팔·아래팔)에 얹는다. f=0이면 안식 자세,
        /// f=1이면 목표. LerpUnclamped라 홀드에서 살짝 더 조이는 f=1.01 같은 값도 그대로 쓸 수 있다.
        /// </summary>
        static VrmaPose Arm(VrmaPose p, bool right, ArmTarget t, float f)
        {
            float s = right ? -1f : 1f;   // 안식 roll 부호 — 오른팔은 +X로 뻗어 있어 VrmDriver 상수의 부호가 반대(VrmaPose.Rest 참조)
            // 어깨·위팔 pitch/yaw는 안식이 0이라 단순 비례, roll 두 개만 안식값에서 목표까지 보간한다.
            return p
                .Set(right ? HumanBodyBones.RightShoulder : HumanBodyBones.LeftShoulder,
                    t.Shoulder.x * f, t.Shoulder.y * f, t.Shoulder.z * f)
                .Set(right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm,
                    t.Upper.x * f, t.Upper.y * f,
                    Mathf.LerpUnclamped(s * VrmDriver.RestUpperArmDeg, t.Upper.z, f))
                .Set(right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm,
                    0f, 0f, Mathf.LerpUnclamped(s * VrmDriver.RestLowerArmDeg, t.LowerRoll, f));
        }

        /// <summary>양팔 동시. 좌우는 대칭이 아니라 각각 따로 푼 값이라 표를 두 개 넘긴다.</summary>
        static VrmaPose Arms(VrmaPose p, ArmTarget left, ArmTarget right, float f)
            => Arm(Arm(p, false, left, f), true, right, f);

        // 팔짱 — 손목이 반대쪽으로 넘어가 두 아래팔이 가슴 아래에서 겹친다(왼팔이 앞·위).
        static readonly ArmTarget CrossL = new ArmTarget(new Vector3(8f, 0f, -9f), new Vector3(27f, 155f, 71f), -95f);
        static readonly ArmTarget CrossR = new ArmTarget(new Vector3(8f, 0f, 8f), new Vector3(23f, -155f, -84f), 96f);
        // 자기 포옹 — 팔꿈치를 앞으로 말고 손목이 반대쪽 갈비뼈 높이로 올라간다(오른손이 더 위).
        static readonly ArmTarget HugL = new ArmTarget(new Vector3(8f, 0f, -9f), new Vector3(50f, 155f, 60f), -115f);
        static readonly ArmTarget HugR = new ArmTarget(new Vector3(8f, 0f, 9f), new Vector3(57f, -155f, -50f), 122f);
        // 두 손 모으기 — 두 손목이 가슴 앞 중앙에서 0.10 m 안으로 모인다.
        static readonly ArmTarget TogetherL = new ArmTarget(new Vector3(8f, 0f, -9f), new Vector3(35f, 143f, 87f), -117f);
        static readonly ArmTarget TogetherR = new ArmTarget(new Vector3(8f, 0f, 9f), new Vector3(35f, -143f, -87f), 117f);
        // 뒷짐 — yaw 부호가 반대다(앞이 아니라 뒤로 스윙). 어깨는 뒤로 당긴다(pitch 음수).
        static readonly ArmTarget BehindL = new ArmTarget(new Vector3(-8f, 0f, -9f), new Vector3(-20f, -147f, 90f), -77f);
        static readonly ArmTarget BehindR = new ArmTarget(new Vector3(-8f, 0f, 9f), new Vector3(-20f, 147f, -90f), 77f);
        // 턱에 손 — 팔꿈치를 앞·아래로 내리고 손목을 턱 바로 아래 정면으로.
        static readonly ArmTarget ChinR = new ArmTarget(new Vector3(8f, 0f, 2f), new Vector3(31f, -125f, -57f), 143f);
        // 머리 매만지기 — 옆머리는 중앙선 바깥이라 yaw가 12°로 작다. 팔꿈치 굽힘이 대부분을 만든다.
        static readonly ArmTarget HairL = new ArmTarget(new Vector3(-6f, 0f, -6f), new Vector3(14f, 12f, -35f), -143f);
        static readonly ArmTarget HairSweepL = new ArmTarget(new Vector3(-6f, 0f, -6f), new Vector3(24f, 16f, -32f), -148f);
        // 하품 — 젖혀진 머리의 입가로.
        static readonly ArmTarget YawnR = new ArmTarget(new Vector3(8f, 0f, 2f), new Vector3(25f, -125f, -36f), 143f);
        // 아래 가림 — 두 손목이 골반 앞 중앙으로 내려온다. 매달린 팔에서 yaw가 손을 중앙선으로 보낸다(상단 함정 주석 참조).
        // 초기 추정치(위팔 roll 55/-55, LowerRoll ∓55)는 손목이 1.065 m로 가슴 쪽에 남아
        // SensitiveClips_HandsLandOnGuardedRegions(y 상한 1.00)에 걸렸다 — 위팔 roll 크기를 62(완전 안식)
        // 너머 85까지 늘리고(팔이 더 늘어져 내려간다) 위팔 pitch를 18→6, LowerRoll을 ∓55→∓35로 줄여(팔꿈치를 편다)
        // 낮췄다. 실측(s0_hands_guard, t=1.0s): L=(-0.096, 0.929, 0.036), R=(0.092, 0.927, 0.035) — 목표 박스
        // (|x|≤0.15, y 0.70~1.00, z 0.00~0.22) 안.
        static readonly ArmTarget GuardL = new ArmTarget(new Vector3(8f, 0f, -6f), new Vector3(6f, 143f, 85f), -35f);
        static readonly ArmTarget GuardR = new ArmTarget(new Vector3(8f, 0f, 6f), new Vector3(6f, -143f, -85f), 35f);

        // ──────────────────────────────────────────── idle/neutral

        /// <summary>체중 이동 — 골반이 먼저 돌고 가슴·머리가 뒤따른다(팔로우스루). 기존 sway를 스플라인·지연으로 다시 만든 것.</summary>
        static VrmaBuilder BuildSway()
            => new VrmaBuilder("sway", 4.4f)
                .Key(0f, p => { })
                .Key(1.1f, p => p
                    .Set(HumanBodyBones.Hips, yaw: 5.5f, roll: 2.3f)
                    .Set(HumanBodyBones.Spine, pitch: 3f)
                    .Set(HumanBodyBones.Chest, yaw: -6f)
                    .Set(HumanBodyBones.Head, yaw: 12f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 8f)     // roll은 Rest()의 62°가 유지된다(Set은 병합)
                    .Set(HumanBodyBones.RightUpperArm, pitch: -8f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: -2.3f)     // 골반 roll 카운터 — 발 고정
                    .Set(HumanBodyBones.RightUpperLeg, roll: -2.3f)
                    .Hips(x: 0.0062f, z: 0f))
                .Key(2.2f, p => { })
                .Key(3.3f, p => p
                    .Set(HumanBodyBones.Hips, yaw: -5.5f, roll: -2.3f)
                    .Set(HumanBodyBones.Spine, pitch: -3f)
                    .Set(HumanBodyBones.Chest, yaw: 6f)
                    .Set(HumanBodyBones.Head, yaw: -12f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: -8f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 8f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: 2.3f)
                    .Set(HumanBodyBones.RightUpperLeg, roll: 2.3f)
                    .Hips(x: -0.0062f, z: 0f))
                .Key(4.4f, p => { })
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.16f)
                .Lag(HumanBodyBones.LeftHand, 0.20f)
                .Lag(HumanBodyBones.RightHand, 0.20f)
                .Noise(ampDeg: 0.6f, freq: 1.4f, seed: 11);

        /// <summary>기지개 — 팔을 머리 위로. 왼팔은 −X로 뻗어 있어 roll −70°가 위, 오른팔은 +70°.</summary>
        static VrmaBuilder BuildStretch()
            => new VrmaBuilder("stretch", 3.4f)
                .Key(0f, p => { })
                .Key(0.9f, p => p
                    .Set(HumanBodyBones.LeftUpperArm, roll: -70f)
                    .Set(HumanBodyBones.LeftLowerArm, roll: 5f)
                    .Set(HumanBodyBones.RightUpperArm, roll: 70f)
                    .Set(HumanBodyBones.RightLowerArm, roll: -5f)
                    .Set(HumanBodyBones.Spine, pitch: -8f)
                    .Set(HumanBodyBones.Head, pitch: -15f))
                .Key(1.8f, p => p
                    .Set(HumanBodyBones.LeftUpperArm, roll: -70f)
                    .Set(HumanBodyBones.LeftLowerArm, roll: 5f)
                    .Set(HumanBodyBones.RightUpperArm, roll: 70f)
                    .Set(HumanBodyBones.RightLowerArm, roll: -5f)
                    .Set(HumanBodyBones.Spine, pitch: -8f, roll: 6f)
                    .Set(HumanBodyBones.Head, pitch: -15f, roll: -3f))
                .Key(2.6f, p => p
                    .Set(HumanBodyBones.LeftUpperArm, roll: -70f)
                    .Set(HumanBodyBones.LeftLowerArm, roll: 5f)
                    .Set(HumanBodyBones.RightUpperArm, roll: 70f)
                    .Set(HumanBodyBones.RightLowerArm, roll: -5f)
                    .Set(HumanBodyBones.Spine, pitch: -8f, roll: -6f)
                    .Set(HumanBodyBones.Head, pitch: -15f, roll: 3f))
                .Key(3.4f, p => { })
                .Lag(HumanBodyBones.LeftLowerArm, 0.10f)
                .Lag(HumanBodyBones.RightLowerArm, 0.10f)
                .Lag(HumanBodyBones.Head, 0.14f)
                .Noise(ampDeg: 0.5f, freq: 1.8f, seed: 23);

        /// <summary>
        /// 두리번거리기 — 한쪽을 보고 잠깐 머문 뒤 정면을 지나 반대쪽을 보고 돌아온다.
        /// 가운데를 지나는 두 지점(2.5초·4.5초)은 안식 자세 키로 명시했다 — 극값만 찍으면 접선 가드가
        /// 0으로 만들어 정면 통과가 매번 멈춘다. 가슴은 조금, 골반은 아주 조금만 따라간다.
        /// </summary>
        static VrmaBuilder BuildIdleLookAround()
            => new VrmaBuilder("look_around", 5.0f)
                .Key(0f, p => { })
                .Key(1.0f, p => p   // 오른쪽을 본다(yaw 양수 = 오른쪽)
                    .Set(HumanBodyBones.Head, pitch: -2f, yaw: 20f, roll: 2f)
                    .Set(HumanBodyBones.Neck, yaw: 8f, roll: 1f)
                    .Set(HumanBodyBones.Chest, yaw: 5f)
                    .Set(HumanBodyBones.Spine, yaw: 2f)
                    .Set(HumanBodyBones.Hips, yaw: 2f)
                    .Hips(x: 0.008f, z: 0f))
                .Key(1.7f, p => p   // 머문다 — 아주 조금 더 밀어 넣어 완전 정지를 피한다
                    .Set(HumanBodyBones.Head, pitch: -1f, yaw: 22f, roll: 3f)
                    .Set(HumanBodyBones.Neck, yaw: 9f, roll: 1f)
                    .Set(HumanBodyBones.Chest, yaw: 5f)
                    .Set(HumanBodyBones.Spine, yaw: 2f)
                    .Set(HumanBodyBones.Hips, yaw: 2f)
                    .Hips(x: 0.008f, z: 0f))
                .Key(2.5f, p => { })   // 정면 통과 — 영교차 키
                .Key(3.3f, p => p   // 왼쪽을 본다 — 오른쪽보다 조금 얕아 좌우가 기계적으로 대칭이 되지 않는다
                    .Set(HumanBodyBones.Head, pitch: -2f, yaw: -18f, roll: -2f)
                    .Set(HumanBodyBones.Neck, yaw: -7f, roll: -1f)
                    .Set(HumanBodyBones.Chest, yaw: -4f)
                    .Set(HumanBodyBones.Spine, yaw: -2f)
                    .Set(HumanBodyBones.Hips, yaw: -2f)
                    .Hips(x: -0.007f, z: 0f))
                .Key(3.95f, p => p   // 머문다
                    .Set(HumanBodyBones.Head, pitch: -1f, yaw: -20f, roll: -3f)
                    .Set(HumanBodyBones.Neck, yaw: -8f, roll: -1f)
                    .Set(HumanBodyBones.Chest, yaw: -4f)
                    .Set(HumanBodyBones.Spine, yaw: -2f)
                    .Set(HumanBodyBones.Hips, yaw: -2f)
                    .Hips(x: -0.007f, z: 0f))
                .Key(4.5f, p => { })   // 정면 통과 — 영교차 키
                .Key(4.75f, p => p   // 아주 작은 여진 — 마지막 0.5초가 죽지 않게
                    .Set(HumanBodyBones.Head, yaw: 4f)
                    .Set(HumanBodyBones.Neck, yaw: 2f))
                .Key(5.0f, p => { })
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.16f)
                .Noise(ampDeg: 0.5f, freq: 1.16f, seed: 601);

        /// <summary>
        /// 목 돌리기 — 한쪽으로 기울였다가 앞을 지나 반대쪽으로, 그리고 뒤로 살짝 넘겨 돌아온다.
        /// roll과 pitch의 극값 시각을 일부러 어긋냈다(roll 극값 0.70·2.30, pitch 극값 1.50·2.90) —
        /// 같은 시각에 둘 다 극값이면 접선 가드가 양쪽을 0으로 만들어 경첩처럼 딱 멈춘다.
        /// 항상 한 축은 움직이는 중이라 궤적이 원호로 읽힌다.
        /// </summary>
        static VrmaBuilder BuildIdleNeckRoll()
            => new VrmaBuilder("neck_roll", 4.0f)
                .Key(0f, p => { })
                .Key(0.70f, p => p   // roll 극값 — pitch는 아직 올라가는 중
                    .Set(HumanBodyBones.Head, pitch: 2f, yaw: -3f, roll: 16f)
                    .Set(HumanBodyBones.Neck, pitch: 1f, yaw: -1f, roll: 7f)
                    .Set(HumanBodyBones.Chest, roll: 2f))
                .Key(1.50f, p => p   // roll 영교차(빠르게 통과) + pitch 극값(앞으로 최대)
                    .Set(HumanBodyBones.Head, pitch: 13f, yaw: 0f, roll: 0f)
                    .Set(HumanBodyBones.Neck, pitch: 5f, yaw: 0f, roll: 0f)
                    .Set(HumanBodyBones.Chest, pitch: 3f, roll: 0f))
                .Key(2.30f, p => p   // 반대쪽 roll 극값 — pitch는 내려가는 중
                    .Set(HumanBodyBones.Head, pitch: 4f, yaw: 3f, roll: -16f)
                    .Set(HumanBodyBones.Neck, pitch: 2f, yaw: 1f, roll: -7f)
                    .Set(HumanBodyBones.Chest, pitch: 1f, roll: -2f))
                .Key(2.90f, p => p   // pitch 극값(뒤로 살짝) — roll은 돌아오는 중
                    .Set(HumanBodyBones.Head, pitch: -4f, yaw: 2f, roll: -9f)
                    .Set(HumanBodyBones.Neck, pitch: -2f, yaw: 1f, roll: -4f)
                    .Set(HumanBodyBones.Chest, pitch: 0f, roll: -1f))
                .Key(3.25f, p => p   // roll 영교차 — pitch는 아직 0으로 올라오는 중
                    .Set(HumanBodyBones.Head, pitch: -2f, yaw: 1f, roll: 0f)
                    .Set(HumanBodyBones.Neck, pitch: -1f, yaw: 0f, roll: 0f))
                .Key(4.0f, p => { })
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.16f)
                .Noise(ampDeg: 0.5f, freq: 1.44f, seed: 602);

        /// <summary>
        /// 머리 매만지기 — 왼손이 왼쪽 옆머리에 닿는다. 실측 t=1.55초: 왼 손목 (−0.110, 1.572, +0.010),
        /// 왼 팔꿈치 (−0.347, 1.581, +0.043). 옆머리 표면(≈ −0.067, 1.571, −0.009) 바로 바깥이고
        /// 팔꿈치가 어깨보다 0.18 m 높이 들려 "머리 옆으로 손을 올린" 실루엣이 난다.
        /// 옛 값은 손이 머리 위(y 1.766)를 지나갔다 — 위팔 roll만으로 올렸기 때문이다.
        /// 2.00·2.80초의 쓸어내림 키가 손목을 옆머리를 따라 3.5 cm 내린다(실측 y 1.572 → 1.537).
        /// 옆머리는 중앙선 바깥이라 yaw는 12°로 작고, 팔꿈치 굽힘(−143°)이 자세의 대부분을 만든다.
        /// 오른팔·다리는 안식 자세 그대로 둔다.
        /// </summary>
        static VrmaBuilder BuildIdleHairFix()
            => new VrmaBuilder("hair_fix", 4.5f)
                .Key(0f, p => { })
                .Key(0.60f, p => Arm(p, false, HairL, 0.45f)    // 올리기 시작 — 팔꿈치가 먼저 뜬다
                    .Set(HumanBodyBones.Head, roll: -2f))
                .Key(1.55f, p => Arm(p, false, HairL, 1f)       // 손이 옆머리에 닿는다
                    .Set(HumanBodyBones.Head, pitch: 2f, yaw: -5f, roll: -8f)
                    .Set(HumanBodyBones.Neck, yaw: -2f, roll: -3f)
                    .Set(HumanBodyBones.Chest, yaw: -3f))
                .Key(2.00f, p => Arm(p, false, HairSweepL, 1f)  // 쓸어내림 1
                    .Set(HumanBodyBones.Head, pitch: 3f, yaw: -5f, roll: -9f)
                    .Set(HumanBodyBones.Neck, yaw: -2f, roll: -3f)
                    .Set(HumanBodyBones.Chest, yaw: -3f))
                .Key(2.40f, p => Arm(p, false, HairL, 1f)       // 되돌림 — 손이 다시 올라온다
                    .Set(HumanBodyBones.Head, pitch: 2f, yaw: -4f, roll: -7f)
                    .Set(HumanBodyBones.Neck, yaw: -2f, roll: -3f)
                    .Set(HumanBodyBones.Chest, yaw: -3f))
                .Key(2.80f, p => Arm(p, false, HairSweepL, 1f)  // 쓸어내림 2
                    .Set(HumanBodyBones.Head, pitch: 3f, yaw: -5f, roll: -9f)
                    .Set(HumanBodyBones.Neck, yaw: -2f, roll: -3f)
                    .Set(HumanBodyBones.Chest, yaw: -3f))
                .Key(3.30f, p => Arm(p, false, HairL, 0.62f)    // 내리기 시작 — 팔이 떨어진다
                    .Set(HumanBodyBones.Head, pitch: 2f, yaw: -3f, roll: -5f)
                    .Set(HumanBodyBones.Neck, yaw: -1f, roll: -2f)
                    .Set(HumanBodyBones.Chest, yaw: -2f))
                .Key(3.90f, p => Arm(p, false, HairL, 0.26f)
                    .Set(HumanBodyBones.Head, pitch: 1f, yaw: -1f, roll: -2f))
                .Key(4.5f, p => { })
                .Lag(HumanBodyBones.LeftLowerArm, 0.06f)
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.15f)
                .Lag(HumanBodyBones.LeftHand, 0.18f)
                .Noise(ampDeg: 0.5f, freq: 1.28f, seed: 603);

        /// <summary>
        /// 하품 — 척추가 펴지며(pitch 음수 = 뒤로) 고개가 뒤로 넘어가고 오른손이 입가로 올라온다.
        /// 실측 t=1.70초: 오른 손목 (+0.047, 1.472, +0.002). 젖혀진 머리의 입(≈ 0, 1.569, −0.105)
        /// 바로 아래·앞이라 손이 입을 가리는 모양이 된다(손가락 본이 없어 손목까지만 잡는다).
        /// 옛 값은 손목이 (+0.565, 1.444, −0.100)으로 어깨 바깥에 머물렀다 — roll·pitch만으로는
        /// 손의 좌우 성분을 바꿀 수 없어 입가에 닿을 방법이 아예 없었다. 위팔 yaw −125°가 그 몫을 한다.
        /// 1.70~2.25초 약 0.55초 홀드로 하품이 읽히게 한 뒤, 3.75초에 안식 자세보다 조금 아래로 늘어졌다가
        /// (졸린 뒤끝) 안식 자세로 돌아온다.
        /// </summary>
        static VrmaBuilder BuildIdleYawn()
            => new VrmaBuilder("yawn", 4.5f)
                .Key(0f, p => { })
                .Key(0.90f, p => Arm(p, true, YawnR, 0.45f)   // 들이쉬기 시작 — 고개가 먼저 뒤로 간다
                    .Set(HumanBodyBones.Spine, pitch: -3f)
                    .Set(HumanBodyBones.Chest, pitch: -2f)
                    .Set(HumanBodyBones.Neck, pitch: -4f)
                    .Set(HumanBodyBones.Head, pitch: -8f))
                .Key(1.70f, p => Arm(p, true, YawnR, 1f)      // 하품 정점 — 손이 입가에 온다
                    .Set(HumanBodyBones.Spine, pitch: -7f)
                    .Set(HumanBodyBones.Chest, pitch: -5f)
                    .Set(HumanBodyBones.Neck, pitch: -8f)
                    .Set(HumanBodyBones.Head, pitch: -18f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -3f)
                    .Set(HumanBodyBones.Hips, pitch: -2f)
                    .Hips(x: 0f, z: -0.012f))
                .Key(2.25f, p => Arm(p, true, YawnR, 1f)      // 홀드 — 아주 조금 더 파고든다
                    .Set(HumanBodyBones.Spine, pitch: -7f)
                    .Set(HumanBodyBones.Chest, pitch: -5f)
                    .Set(HumanBodyBones.Neck, pitch: -9f)
                    .Set(HumanBodyBones.Head, pitch: -19f, yaw: 2f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -3f)
                    .Set(HumanBodyBones.Hips, pitch: -2f)
                    .Hips(x: 0f, z: -0.012f))
                .Key(3.15f, p => Arm(p, true, YawnR, 0.40f)   // 풀림 — 팔이 먼저 내려온다
                    .Set(HumanBodyBones.Spine, pitch: 1f)
                    .Set(HumanBodyBones.Chest, pitch: 1f)
                    .Set(HumanBodyBones.Neck, pitch: 1f)
                    .Set(HumanBodyBones.Head, pitch: 4f)
                    .Hips(x: 0f, z: -0.004f))
                .Key(3.75f, p => p   // 안식 자세보다 조금 아래로 늘어진다 — 졸린 뒤끝
                    .Set(HumanBodyBones.Spine, pitch: 4f)
                    .Set(HumanBodyBones.Chest, pitch: 5f)
                    .Set(HumanBodyBones.Neck, pitch: 3f)
                    .Set(HumanBodyBones.Head, pitch: 9f)
                    .Set(HumanBodyBones.LeftShoulder, roll: 3f)
                    .Set(HumanBodyBones.RightShoulder, roll: -3f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 3f, roll: 64f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 3f, roll: -64f)
                    .Set(HumanBodyBones.RightLowerArm, roll: -10f)
                    .Set(HumanBodyBones.Hips, pitch: 2f))
                .Key(4.5f, p => { })
                .Lag(HumanBodyBones.RightLowerArm, 0.06f)
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.16f)
                .Lag(HumanBodyBones.RightHand, 0.19f)
                .Noise(ampDeg: 0.5f, freq: 1.28f, seed: 604);

        // ──────────────────────────────────────────── idle/happy
        // 기분 좋을 때의 대기 동작. touch 반응보다 길고 느리다 — 런타임이 별도 레이어로 호흡·체중
        // 이동을 계속 얹으므로, 이 클립들은 "살아 있음"을 처음부터 만들 필요 없이 가끔 찍는 문장부호다.

        /// <summary>
        /// 가벼운 스텝 — 좌우 체중 이동 네 번(두 왕복)에 고개 끄덕임을 얹는다. sway보다 주기가 절반이라
        /// 활기차지만 진폭은 idle 범위를 지킨다. 골반 극값(0.55·1.65·2.75·3.85)과 머리 yaw 극값
        /// (1.10·2.20·3.30)이 1/4주기 어긋나 있어 둘이 같이 멈추는 순간이 없다.
        /// 머리 pitch는 골반의 두 배 주기로 흔들려, 골반 영교차마다 pitch가 단조 통과한다.
        /// </summary>
        static VrmaBuilder BuildHappyLightStep()
            => new VrmaBuilder("light_step", 4.5f)
                .Key(0f, p => { })
                .Key(0.55f, p => p   // 오른쪽으로 체중 — 왼 무릎이 접힌다
                    .Set(HumanBodyBones.Hips, yaw: 4.5f, roll: 4.5f)
                    .Set(HumanBodyBones.Spine, roll: -2f)
                    .Set(HumanBodyBones.Chest, yaw: -3f, roll: -3f)
                    .Set(HumanBodyBones.Neck, pitch: 2f, yaw: 1f)
                    .Set(HumanBodyBones.Head, pitch: 7f, yaw: 4f, roll: -2f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 7f)
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -3f, roll: -4.5f)  // 골반 roll 카운터 — 발 고정
                    .Set(HumanBodyBones.RightUpperLeg, roll: -4.5f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 5f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: -5f)
                    .Hips(x: 0.009f, z: 0f))
                .Key(1.10f, p => p   // 골반 영교차 — 머리 yaw는 여기서 극값
                    .Set(HumanBodyBones.Hips, yaw: 0f, roll: 0f)
                    .Set(HumanBodyBones.Spine, roll: 0f)
                    .Set(HumanBodyBones.Chest, yaw: 0f, roll: 0f)
                    .Set(HumanBodyBones.Neck, pitch: 0f, yaw: 4f)
                    .Set(HumanBodyBones.Head, pitch: 1f, yaw: 9f, roll: 0f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 0f)
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: 0f)
                    .Hips(x: 0f, z: 0f))
                .Key(1.65f, p => p   // 왼쪽으로 체중 — 오른 무릎이 접힌다
                    .Set(HumanBodyBones.Hips, yaw: -4.5f, roll: -4.5f)
                    .Set(HumanBodyBones.Spine, roll: 2f)
                    .Set(HumanBodyBones.Chest, yaw: 3f, roll: 3f)
                    .Set(HumanBodyBones.Neck, pitch: -1f, yaw: 0f)
                    .Set(HumanBodyBones.Head, pitch: -5f, yaw: 0f, roll: 2f)
                    .Set(HumanBodyBones.RightLowerLeg, pitch: 7f)
                    .Set(HumanBodyBones.RightUpperLeg, pitch: -3f, roll: 4.5f)  // 골반 roll 카운터 — 발 고정
                    .Set(HumanBodyBones.LeftUpperLeg, roll: 4.5f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: -5f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 5f)
                    .Hips(x: -0.009f, z: 0f))
                .Key(2.20f, p => p   // 골반 영교차 — 머리 yaw 반대쪽 극값
                    .Set(HumanBodyBones.Hips, yaw: 0f, roll: 0f)
                    .Set(HumanBodyBones.Spine, roll: 0f)
                    .Set(HumanBodyBones.Chest, yaw: 0f, roll: 0f)
                    .Set(HumanBodyBones.Neck, pitch: 0f, yaw: -4f)
                    .Set(HumanBodyBones.Head, pitch: 0f, yaw: -9f, roll: 0f)
                    .Set(HumanBodyBones.RightLowerLeg, pitch: 0f)
                    .Set(HumanBodyBones.RightUpperLeg, pitch: 0f)
                    .Hips(x: 0f, z: 0f))
                .Key(2.75f, p => p   // 오른쪽 2회차
                    .Set(HumanBodyBones.Hips, yaw: 4.5f, roll: 4.5f)
                    .Set(HumanBodyBones.Spine, roll: -2f)
                    .Set(HumanBodyBones.Chest, yaw: -3f, roll: -3f)
                    .Set(HumanBodyBones.Neck, pitch: 2f, yaw: 0f)
                    .Set(HumanBodyBones.Head, pitch: 6f, yaw: 0f, roll: -2f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 7f)
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -3f, roll: -4.5f)  // 골반 roll 카운터 — 발 고정
                    .Set(HumanBodyBones.RightUpperLeg, roll: -4.5f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 5f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: -5f)
                    .Hips(x: 0.009f, z: 0f))
                .Key(3.30f, p => p   // 골반 영교차 — 머리 yaw 극값
                    .Set(HumanBodyBones.Hips, yaw: 0f, roll: 0f)
                    .Set(HumanBodyBones.Spine, roll: 0f)
                    .Set(HumanBodyBones.Chest, yaw: 0f, roll: 0f)
                    .Set(HumanBodyBones.Neck, pitch: 0f, yaw: 3f)
                    .Set(HumanBodyBones.Head, pitch: 1f, yaw: 8f, roll: 0f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 0f)
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: 0f)
                    .Hips(x: 0f, z: 0f))
                .Key(3.85f, p => p   // 왼쪽 2회차 — 마지막이라 얕다
                    .Set(HumanBodyBones.Hips, yaw: -3f, roll: -3f)
                    .Set(HumanBodyBones.Spine, roll: 1f)
                    .Set(HumanBodyBones.Chest, yaw: 2f, roll: 2f)
                    .Set(HumanBodyBones.Neck, pitch: -1f, yaw: 1f)
                    .Set(HumanBodyBones.Head, pitch: -4f, yaw: 2f, roll: 1f)
                    .Set(HumanBodyBones.RightLowerLeg, pitch: 5f)
                    .Set(HumanBodyBones.RightUpperLeg, pitch: -2f, roll: 3f)  // 골반 roll 카운터 — 발 고정
                    .Set(HumanBodyBones.LeftUpperLeg, roll: 3f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: -3f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 3f)
                    .Hips(x: -0.006f, z: 0f))
                .Key(4.20f, p => p   // 잔여 — 두 채널 모두 0을 향해 단조 복귀
                    .Set(HumanBodyBones.Hips, yaw: -1.5f, roll: -1.5f)
                    .Set(HumanBodyBones.Chest, yaw: 1f, roll: 1f)
                    .Set(HumanBodyBones.Head, pitch: -1f, yaw: -2f)
                    .Set(HumanBodyBones.RightLowerLeg, pitch: 2f)
                    .Set(HumanBodyBones.RightUpperLeg, roll: 1.5f)  // 골반 roll 카운터 — 발 고정
                    .Set(HumanBodyBones.LeftUpperLeg, roll: 1.5f)
                    .Hips(x: -0.0024f, z: 0f))
                .Key(4.5f, p => { })
                .Lag(HumanBodyBones.Chest, 0.07f)
                .Lag(HumanBodyBones.Neck, 0.10f)
                .Lag(HumanBodyBones.Head, 0.14f)
                .Lag(HumanBodyBones.LeftHand, 0.18f)
                .Lag(HumanBodyBones.RightHand, 0.18f)
                .Noise(ampDeg: 0.5f, freq: 1.28f, seed: 605);

        /// <summary>
        /// 흐뭇한 흔들림 — idle/neutral/sway와 같은 가족이지만 셋을 바꿨다.
        /// (1) 머리가 앞선다: sway는 Lag로 머리를 뒤처지게 했지만 여기선 머리 극값을 골반보다 0.5초
        ///     앞선 시각에 찍고 Head·Neck에 Lag를 걸지 않는다 — 머리가 먼저 가고 몸이 따라온다.
        /// (2) 가슴이 주역이다: sway의 카운터 로테이션(가슴 −6)을 뒤집어 가슴이 머리와 같은 쪽으로
        ///     14°까지 돌아, 상체 전체가 한 덩어리로 실린다.
        /// (3) 리듬이 비대칭이다: 오른쪽·왼쪽 뒤에 얕은 세 번째 반박자를 붙여 메트로놈이 되지 않게 했다.
        /// </summary>
        static VrmaBuilder BuildHappyBodySway()
            => new VrmaBuilder("body_sway", 5.0f)
                .Key(0f, p => { })
                .Key(0.80f, p => p   // 머리·가슴이 먼저 오른쪽에 도착한다
                    .Set(HumanBodyBones.Head, pitch: -3f, yaw: 15f, roll: -7f)
                    .Set(HumanBodyBones.Neck, yaw: 6f, roll: -3f)
                    .Set(HumanBodyBones.Chest, yaw: 12f, roll: -4f)
                    .Set(HumanBodyBones.Spine, yaw: 4f, roll: -2f)
                    .Set(HumanBodyBones.Hips, yaw: 3f, roll: 2f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -2f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 4f, roll: 63f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: -4f, roll: -61f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: -2f)   // 골반 roll 카운터 — 발 고정
                    .Set(HumanBodyBones.RightUpperLeg, roll: -2f)
                    .Hips(x: 0.0041f, z: 0f))
                .Key(1.30f, p => p   // 0.5초 뒤 골반이 도착 — 머리는 벌써 되돌아오는 중
                    .Set(HumanBodyBones.Head, pitch: -2f, yaw: 13f, roll: -8f)
                    .Set(HumanBodyBones.Neck, yaw: 5f, roll: -3f)
                    .Set(HumanBodyBones.Chest, yaw: 13f, roll: -5f)
                    .Set(HumanBodyBones.Spine, yaw: 6f, roll: -3f)
                    .Set(HumanBodyBones.Hips, yaw: 8f, roll: 5f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -2f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 9f, roll: 64f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: -9f, roll: -60f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: -5f)   // 골반 roll 카운터 — 발 고정
                    .Set(HumanBodyBones.RightUpperLeg, roll: -5f)
                    .Hips(x: 0.012f, z: 0f))
                .Key(1.95f, p => p   // 골반이 가운데를 지날 때 머리는 이미 왼쪽으로 넘어가 있다
                    .Set(HumanBodyBones.Head, pitch: -1f, yaw: -5f, roll: 2f)
                    .Set(HumanBodyBones.Neck, yaw: -2f, roll: 1f)
                    .Set(HumanBodyBones.Chest, yaw: -3f, roll: 1f)
                    .Set(HumanBodyBones.Spine, yaw: 0f, roll: 0f)
                    .Set(HumanBodyBones.Hips, yaw: 0f, roll: 0f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 0f, roll: 62f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 0f, roll: -62f)
                    .Hips(x: 0f, z: 0f))
                .Key(2.55f, p => p   // 머리가 왼쪽 끝에 도착
                    .Set(HumanBodyBones.Head, pitch: -3f, yaw: -16f, roll: 7f)
                    .Set(HumanBodyBones.Neck, yaw: -7f, roll: 3f)
                    .Set(HumanBodyBones.Chest, yaw: -13f, roll: 4f)
                    .Set(HumanBodyBones.Spine, yaw: -4f, roll: 2f)
                    .Set(HumanBodyBones.Hips, yaw: -3f, roll: -2f)
                    .Set(HumanBodyBones.RightShoulder, roll: 2f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: -4f, roll: 61f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 4f, roll: -63f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: 2f)   // 골반 roll 카운터 — 발 고정
                    .Set(HumanBodyBones.RightUpperLeg, roll: 2f)
                    .Hips(x: -0.0041f, z: 0f))
                .Key(3.05f, p => p   // 골반이 뒤늦게 왼쪽 끝에 도착
                    .Set(HumanBodyBones.Head, pitch: -2f, yaw: -14f, roll: 8f)
                    .Set(HumanBodyBones.Neck, yaw: -6f, roll: 3f)
                    .Set(HumanBodyBones.Chest, yaw: -14f, roll: 5f)
                    .Set(HumanBodyBones.Spine, yaw: -6f, roll: 3f)
                    .Set(HumanBodyBones.Hips, yaw: -8f, roll: -5f)
                    .Set(HumanBodyBones.RightShoulder, roll: 2f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: -9f, roll: 60f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 9f, roll: -64f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: 5f)   // 골반 roll 카운터 — 발 고정
                    .Set(HumanBodyBones.RightUpperLeg, roll: 5f)
                    .Hips(x: -0.012f, z: 0f))
                .Key(3.75f, p => p   // 세 번째 반박자 — 머리는 벌써 정점, 골반은 가운데 통과
                    .Set(HumanBodyBones.Head, pitch: -2f, yaw: 10f, roll: -4f)
                    .Set(HumanBodyBones.Neck, yaw: 4f, roll: -2f)
                    .Set(HumanBodyBones.Chest, yaw: 6f, roll: -2f)
                    .Set(HumanBodyBones.Spine, yaw: 2f, roll: 0f)
                    .Set(HumanBodyBones.Hips, yaw: 0f, roll: 0f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 0f, roll: 62f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 0f, roll: -62f)
                    .Hips(x: 0f, z: 0f))
                .Key(4.30f, p => p   // 골반만 얕게 따라 나갔다가 함께 잦아든다
                    .Set(HumanBodyBones.Head, pitch: -1f, yaw: 5f, roll: -2f)
                    .Set(HumanBodyBones.Neck, yaw: 2f, roll: -1f)
                    .Set(HumanBodyBones.Chest, yaw: 4f, roll: -1f)
                    .Set(HumanBodyBones.Spine, yaw: 2f)
                    .Set(HumanBodyBones.Hips, yaw: 4f, roll: 2f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 3f, roll: 63f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: -3f, roll: -61f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: -2f)   // 골반 roll 카운터 — 발 고정
                    .Set(HumanBodyBones.RightUpperLeg, roll: -2f)
                    .Hips(x: 0.0055f, z: 0f))
                .Key(5.0f, p => { })
                .Lag(HumanBodyBones.Chest, 0.06f)   // 머리가 앞서는 게 요점이라 Neck·Head에는 Lag를 걸지 않는다
                .Lag(HumanBodyBones.LeftHand, 0.18f)
                .Lag(HumanBodyBones.RightHand, 0.18f)
                .Noise(ampDeg: 0.5f, freq: 1.16f, seed: 606);

        /// <summary>
        /// 뒷짐 — 양 위팔이 뒤로 스윙(yaw ∓147°)하고 아래팔이 접혀 두 손이 허리 뒤에서 만난다.
        /// 실측 t=2.35초: 왼 손목 (−0.068, 1.056, −0.160), 오른 손목 (+0.066, 1.059, −0.170).
        /// 등 표면(z ≈ −0.10) 뒤 6~7 cm, 두 손 간격 0.134 m — 실제로 등 뒤에서 만난다.
        /// 옛 값은 (±0.43, 1.11, +0.22)로 손이 몸 "앞"에 0.87 m 벌어져 있었다: 매달린 팔에서
        /// pitch 음수는 뒤가 아니라 앞이고(z = −sin r·sin p), yaw가 없어 좌우로 좁힐 수도 없었다.
        /// 클립의 대부분(1.1~3.5초)을 그 자세로 버티되 그동안 고개만 좌우로 한 번 훑고(2.35초 영교차 키),
        /// 4.1초부터 푼다. 뒤로 크게 도는 만큼 예전보다 0.3초 긴 4.8초로 잡아 각속도를 낮췄다(실측 187.8도/초).
        /// </summary>
        static VrmaBuilder BuildHappyHandsBehind()
            => new VrmaBuilder("hands_behind", 4.8f)
                .Key(0f, p => { })
                .Key(0.50f, p => Arms(p, BehindL, BehindR, 0.45f)   // 뒤로 도는 중
                    .Set(HumanBodyBones.Chest, pitch: -4f)
                    .Set(HumanBodyBones.Spine, pitch: -3f)
                    .Set(HumanBodyBones.Neck, pitch: -2f)
                    .Set(HumanBodyBones.Head, pitch: -2f))
                .Key(1.10f, p => Arms(p, BehindL, BehindR, 1f)      // 뒷짐 완성
                    .Set(HumanBodyBones.Chest, pitch: -4f)
                    .Set(HumanBodyBones.Spine, pitch: -3f)
                    .Set(HumanBodyBones.Neck, pitch: -2f)
                    .Set(HumanBodyBones.Head, pitch: -5f))
                .Key(1.90f, p => Arms(p, BehindL, BehindR, 1f)      // 자세 유지, 고개만 오른쪽을 훑는다
                    .Set(HumanBodyBones.Chest, pitch: -4f, yaw: 4f)
                    .Set(HumanBodyBones.Spine, pitch: -3f, yaw: 2f)
                    .Set(HumanBodyBones.Neck, pitch: -2f, yaw: 3f)
                    .Set(HumanBodyBones.Head, pitch: -6f, yaw: 6f, roll: -4f)
                    .Set(HumanBodyBones.Hips, yaw: 2f)
                    .Hips(x: 0.012f, z: 0f))
                .Key(2.35f, p => Arms(p, BehindL, BehindR, 1f)      // 정면 통과 — 영교차 키
                    .Set(HumanBodyBones.Chest, pitch: -4f, yaw: 0f)
                    .Set(HumanBodyBones.Spine, pitch: -3f, yaw: 0f)
                    .Set(HumanBodyBones.Neck, pitch: -2f, yaw: 0f)
                    .Set(HumanBodyBones.Head, pitch: -7f, yaw: 0f, roll: 0f)
                    .Set(HumanBodyBones.Hips, yaw: 0f)
                    .Hips(x: 0f, z: 0f))
                .Key(2.80f, p => Arms(p, BehindL, BehindR, 1f)      // 왼쪽을 훑는다
                    .Set(HumanBodyBones.Chest, pitch: -4f, yaw: -4f)
                    .Set(HumanBodyBones.Spine, pitch: -3f, yaw: -2f)
                    .Set(HumanBodyBones.Neck, pitch: -2f, yaw: -3f)
                    .Set(HumanBodyBones.Head, pitch: -6f, yaw: -6f, roll: 4f)
                    .Set(HumanBodyBones.Hips, yaw: -2f)
                    .Hips(x: -0.012f, z: 0f))
                .Key(3.50f, p => Arms(p, BehindL, BehindR, 1f)      // 정면으로 — 팔은 아직 뒷짐
                    .Set(HumanBodyBones.Chest, pitch: -4f)
                    .Set(HumanBodyBones.Spine, pitch: -3f)
                    .Set(HumanBodyBones.Neck, pitch: -2f)
                    .Set(HumanBodyBones.Head, pitch: -5f))
                .Key(4.10f, p => Arms(p, BehindL, BehindR, 0.42f)   // 푸는 중
                    .Set(HumanBodyBones.Chest, pitch: -4f)
                    .Set(HumanBodyBones.Spine, pitch: -3f)
                    .Set(HumanBodyBones.Neck, pitch: -2f)
                    .Set(HumanBodyBones.Head, pitch: -2f))
                .Key(4.8f, p => { })
                .Lag(HumanBodyBones.LeftLowerArm, 0.06f)
                .Lag(HumanBodyBones.RightLowerArm, 0.06f)
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.16f)
                .Lag(HumanBodyBones.LeftHand, 0.19f)
                .Lag(HumanBodyBones.RightHand, 0.19f)
                .Noise(ampDeg: 0.5f, freq: 1.28f, seed: 607);

        /// <summary>
        /// 콧노래 — 작은 끄덕임 세 박(nod)과 그 아래 다른 주기의 좌우 흔들림(sway)을 겹친다.
        /// 두 채널의 극값·영교차 시각이 겹치지 않게 배치했다: nod 극값 0.35·0.85·1.35·1.88·2.42·3.00,
        /// sway 극값 0.62·1.60·2.70 — sway가 극값일 때 nod는 0을 지나는 중이고 그 반대도 마찬가지라
        /// 어느 순간에도 머리 전체가 멈추지 않는다. 값을 배열로 두는 편이 이 위상 관계를 읽기 쉽다.
        /// </summary>
        static VrmaBuilder BuildHappyHumNod()
        {
            //                        0     1      2      3      4      5      6      7      8      9     10     11     12     13
            float[] t    = {   0f, 0.35f, 0.62f, 0.85f, 1.10f, 1.35f, 1.60f, 1.88f, 2.15f, 2.42f, 2.70f, 3.00f, 3.35f, 4.00f };
            float[] nod  = {   0f,    7f,    0f,   -3f,    0f,    7f,    0f,   -3f,    0f,    7f,    0f,   -3f,   -1f,    0f };
            float[] sway = {   0f,    3f,    8f,    5f,    0f,   -5f,   -8f,   -5f,    0f,    5f,    8f,    4f,   -2f,    0f };

            var b = new VrmaBuilder("hum_nod", 4.0f);
            for (int i = 0; i < t.Length; i++)
            {
                // 첫·끝 키는 반드시 빈 편집(안식 자세) — 런타임이 클립 끝에서 안식 자세로 페이드한다.
                if (i == 0 || i == t.Length - 1) { b.Key(t[i], p => { }); continue; }
                float n = nod[i], s = sway[i];
                b.Key(t[i], p => p
                    .Set(HumanBodyBones.Head, pitch: n, yaw: 0.8f * s, roll: -0.38f * s)
                    .Set(HumanBodyBones.Neck, pitch: 0.35f * n, yaw: 0.35f * s, roll: -0.15f * s)
                    .Set(HumanBodyBones.Chest, yaw: 0.5f * s, roll: -0.2f * s)
                    .Set(HumanBodyBones.Spine, yaw: 0.25f * s)
                    .Set(HumanBodyBones.Hips, yaw: 0.75f * s, roll: 0.38f * s)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: -0.38f * s)    // 골반 roll 카운터 — 발 고정
                    .Set(HumanBodyBones.RightUpperLeg, roll: -0.38f * s)
                    .Hips(x: 0.0015f * s, z: 0f));
            }
            return b
                .Lag(HumanBodyBones.Chest, 0.07f)
                .Lag(HumanBodyBones.Head, 0.09f)   // 아주 작게만 — 크게 걸면 위에서 맞춘 위상이 흐트러진다
                .Lag(HumanBodyBones.LeftHand, 0.16f)
                .Lag(HumanBodyBones.RightHand, 0.16f)
                .Noise(ampDeg: 0.5f, freq: 1.44f, seed: 608);
        }

        // ──────────────────────────────────────────── idle/sad
        // 가라앉은 대기 동작. 전부 느리고 작다 — 날카로운 구간이 하나도 없어야 "무겁다"로 읽힌다.
        // shoulder_droop과 head_low는 둘 다 "낮고 슬픈" 자세지만 무게를 지는 관절이 다르다:
        // 앞엣것은 어깨·척추가 전부를 지고 머리 yaw는 아예 0이며, 뒤엣것은 어깨·척추를 건드리지
        // 않고 머리 하나가 계속 좌우로 흔들린다. 같은 감정을 다른 관절이 연기한다.

        /// <summary>
        /// 어깨 처짐(대기) — react/sad/shoulders_sag의 긴 버전이되 회복 비대칭이 요점이다.
        /// 0.65초에 깊이의 75%까지 떨어지고(빠름), 3.40초부터 1.6초에 걸쳐 올라온다(2.5배 느림).
        /// 어깨 droop은 왼쪽 roll 양수·오른쪽 음수(안식 자세의 반대 부호)이며 좌우를 1°쯤 어긋내
        /// 기계적 대칭을 피했다. 머리는 pitch·roll만 쓰고 yaw는 0으로 뒀다 — 좌우 드리프트는 head_low의 몫이다.
        /// </summary>
        static VrmaBuilder BuildSadShoulderDroop()
            => new VrmaBuilder("shoulder_droop", 5.0f)
                .Key(0f, p => { })
                .Key(0.65f, p => p   // 무너짐 — 이 클립에서 가장 빠른 구간(그래도 30도/초 수준)
                    .Set(HumanBodyBones.LeftShoulder, roll: 9f)
                    .Set(HumanBodyBones.RightShoulder, roll: -8f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 4f, roll: 64f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 4f, roll: -64f)
                    .Set(HumanBodyBones.Spine, pitch: 6f)
                    .Set(HumanBodyBones.Chest, pitch: 5f, yaw: -1f)
                    .Set(HumanBodyBones.Neck, pitch: 3f)
                    .Set(HumanBodyBones.Head, pitch: 13f, roll: -1f)
                    .Set(HumanBodyBones.Hips, pitch: 2f)
                    .Hips(x: 0f, z: -0.008f))
                .Key(1.35f, p => p   // 무게가 도착
                    .Set(HumanBodyBones.LeftShoulder, roll: 11.5f)
                    .Set(HumanBodyBones.RightShoulder, roll: -10.5f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 6f, roll: 66f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 6f, roll: -66f)
                    .Set(HumanBodyBones.Spine, pitch: 8f)
                    .Set(HumanBodyBones.Chest, pitch: 7f, yaw: -2f)
                    .Set(HumanBodyBones.Neck, pitch: 4.5f)
                    .Set(HumanBodyBones.Head, pitch: 16f, roll: -2f)
                    .Set(HumanBodyBones.Hips, pitch: 3f)
                    .Hips(x: 0f, z: -0.012f))
                .Key(2.40f, p => p   // 홀드 — 숨 한 번만큼 더 내려앉는다
                    .Set(HumanBodyBones.LeftShoulder, roll: 12f)
                    .Set(HumanBodyBones.RightShoulder, roll: -11f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 6f, roll: 66f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 6f, roll: -66f)
                    .Set(HumanBodyBones.Spine, pitch: 8.5f)
                    .Set(HumanBodyBones.Chest, pitch: 7.5f, yaw: -2.5f)
                    .Set(HumanBodyBones.Neck, pitch: 5f)
                    .Set(HumanBodyBones.Head, pitch: 17f, roll: -2.5f)
                    .Set(HumanBodyBones.Hips, pitch: 3f)
                    .Hips(x: 0f, z: -0.012f))
                .Key(3.40f, p => p   // 가장 깊은 지점 — 여기부터가 회복 구간이다
                    .Set(HumanBodyBones.LeftShoulder, roll: 12.5f)
                    .Set(HumanBodyBones.RightShoulder, roll: -11.5f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 6.5f, roll: 66.5f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 6.5f, roll: -66.5f)
                    .Set(HumanBodyBones.Spine, pitch: 9f)
                    .Set(HumanBodyBones.Chest, pitch: 8f, yaw: -2f)
                    .Set(HumanBodyBones.Neck, pitch: 5.5f)
                    .Set(HumanBodyBones.Head, pitch: 17.5f, roll: -3f)
                    .Set(HumanBodyBones.Hips, pitch: 3f)
                    .Hips(x: 0f, z: -0.013f))
                .Key(4.15f, p => p   // 조금만 들린다 — 아직 절반쯤 숙인 채
                    .Set(HumanBodyBones.LeftShoulder, roll: 6f)
                    .Set(HumanBodyBones.RightShoulder, roll: -5.5f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 3.5f, roll: 64f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 3.5f, roll: -64f)
                    .Set(HumanBodyBones.Spine, pitch: 5f)
                    .Set(HumanBodyBones.Chest, pitch: 4.5f, yaw: -1f)
                    .Set(HumanBodyBones.Neck, pitch: 3f)
                    .Set(HumanBodyBones.Head, pitch: 9f, roll: -1.5f)
                    .Set(HumanBodyBones.Hips, pitch: 2f)
                    .Hips(x: 0f, z: -0.008f))
                .Key(4.65f, p => p
                    .Set(HumanBodyBones.LeftShoulder, roll: 2.5f)
                    .Set(HumanBodyBones.RightShoulder, roll: -2f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 1.5f, roll: 63f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 1.5f, roll: -63f)
                    .Set(HumanBodyBones.Spine, pitch: 2f)
                    .Set(HumanBodyBones.Chest, pitch: 2f)
                    .Set(HumanBodyBones.Neck, pitch: 1f)
                    .Set(HumanBodyBones.Head, pitch: 4f, roll: -0.5f)
                    .Set(HumanBodyBones.Hips, pitch: 1f)
                    .Hips(x: 0f, z: -0.003f))
                .Key(5.0f, p => { })
                .Lag(HumanBodyBones.Chest, 0.09f)
                .Lag(HumanBodyBones.Neck, 0.13f)
                .Lag(HumanBodyBones.Head, 0.18f)
                .Lag(HumanBodyBones.LeftHand, 0.20f)
                .Lag(HumanBodyBones.RightHand, 0.20f)
                .Noise(ampDeg: 0.5f, freq: 1.15f, seed: 701);

        /// <summary>
        /// 고개 떨구고 있기 — 카탈로그에서 움직이는 본이 가장 적은 클립(머리·목·가슴뿐. 어깨·척추·팔·골반은
        /// 손대지 않는다). 머리는 0.70초에 이미 내려가 있고 클립 내내 올라오지 않은 채 yaw로 몇 도씩만
        /// 좌우로 흐른다. yaw와 roll의 극값·영교차 시각을 완전히 엇갈리게 배치했다:
        /// yaw 극값 1.30·2.40·3.55 = roll 영교차, roll 극값 1.80·3.00 = yaw 영교차.
        /// 그래서 둘 중 하나는 항상 움직이는 중이고, 표류가 매 반환점에서 멈추지 않는다.
        /// 4.05초에야 비로소 들기 시작한다.
        /// </summary>
        static VrmaBuilder BuildSadHeadLow()
            => new VrmaBuilder("head_low", 4.5f)
                .Key(0f, p => { })
                .Key(0.70f, p => p   // 이미 다 내려와 있다 — 여기가 이 클립의 시작 자세다
                    .Set(HumanBodyBones.Head, pitch: 17f, yaw: -2f, roll: -1f)
                    .Set(HumanBodyBones.Neck, pitch: 6f, yaw: -0.7f)
                    .Set(HumanBodyBones.Chest, pitch: 2f))
                .Key(1.30f, p => p   // yaw 극값(왼쪽) — roll은 0을 통과하는 중
                    .Set(HumanBodyBones.Head, pitch: 18f, yaw: -6f, roll: 0f)
                    .Set(HumanBodyBones.Neck, pitch: 7f, yaw: -2f)
                    .Set(HumanBodyBones.Chest, pitch: 3f))
                .Key(1.80f, p => p   // yaw 영교차 — roll이 극값
                    .Set(HumanBodyBones.Head, pitch: 18.4f, yaw: 0f, roll: 3f)
                    .Set(HumanBodyBones.Neck, pitch: 7.2f, yaw: 0f)
                    .Set(HumanBodyBones.Chest, pitch: 3f))
                .Key(2.40f, p => p   // yaw 극값(오른쪽) — roll 영교차
                    .Set(HumanBodyBones.Head, pitch: 18.7f, yaw: 5f, roll: 0f)
                    .Set(HumanBodyBones.Neck, pitch: 7.4f, yaw: 1.8f)
                    .Set(HumanBodyBones.Chest, pitch: 3f))
                .Key(3.00f, p => p   // yaw 영교차 — roll 반대쪽 극값
                    .Set(HumanBodyBones.Head, pitch: 19f, yaw: 0f, roll: -3f)
                    .Set(HumanBodyBones.Neck, pitch: 7.5f, yaw: 0f)
                    .Set(HumanBodyBones.Chest, pitch: 3f))
                .Key(3.55f, p => p   // yaw 극값 — roll 영교차. 여기까지 pitch는 한 번도 줄지 않았다
                    .Set(HumanBodyBones.Head, pitch: 18.6f, yaw: -4f, roll: 0f)
                    .Set(HumanBodyBones.Neck, pitch: 7.3f, yaw: -1.4f)
                    .Set(HumanBodyBones.Chest, pitch: 3f))
                .Key(4.05f, p => p   // 이제서야 든다
                    .Set(HumanBodyBones.Head, pitch: 11f, yaw: -1f, roll: 1f)
                    .Set(HumanBodyBones.Neck, pitch: 4f, yaw: -0.4f)
                    .Set(HumanBodyBones.Chest, pitch: 2f))
                .Key(4.5f, p => { })
                .Lag(HumanBodyBones.Neck, 0.10f)
                .Lag(HumanBodyBones.Head, 0.14f)   // 가슴·손에는 지연을 걸지 않는다 — 여분 구간만 늘고 볼 게 없다
                .Noise(ampDeg: 0.5f, freq: 1.29f, seed: 702);

        /// <summary>
        /// 한숨 — 흡기 1.2초(가슴이 열리고 척추가 펴지며 어깨가 올라간다), 호기 0.4초(전부 함께 무너진다).
        /// 3배 비대칭이 이 클립의 전부라, 값 대부분을 호흡 신호 br 하나에서 파생시켰다(br 음수 = 들이쉼).
        /// 머리 pitch만 별도 배열이다 — 호기에서 가슴보다 크게 떨어져야 "털썩"으로 읽힌다.
        /// 어깨 roll은 왼쪽이 br과 같은 부호(음수 = 올림), 오른쪽이 반대다.
        /// </summary>
        static VrmaBuilder BuildSadSigh()
        {
            //                     0      1      2      3      4      5      6      7      8
            float[] t  = {  0f, 0.55f, 1.20f, 1.60f, 2.10f, 2.95f, 3.70f, 4.15f, 4.50f };
            float[] br = {  0f,   -4f,   -9f,   10f,   11f, 10.5f,    5f,    2f,    0f };  // 가슴 pitch(음수 = 흡기)
            float[] hp = {  0f,   -2f,   -7f,   15f,   17f, 16.5f,    8f,    3f,    0f };  // 머리 pitch
            float[] hy = {  0f,    0f,    0f,    0f,    0f,   -3f,   -1f,    0f,    0f };  // 바닥에서만 아주 조금 돌아간다

            var b = new VrmaBuilder("sigh", 4.5f);
            for (int i = 0; i < t.Length; i++)
            {
                // 첫·끝 키는 반드시 빈 편집(안식 자세) — 런타임이 클립 끝에서 안식 자세로 페이드한다.
                if (i == 0 || i == t.Length - 1) { b.Key(t[i], p => { }); continue; }
                float c = br[i], h = hp[i], y = hy[i];
                b.Key(t[i], p => p
                    .Set(HumanBodyBones.Chest, pitch: c, yaw: 0.35f * y)
                    .Set(HumanBodyBones.Spine, pitch: 0.72f * c)
                    .Set(HumanBodyBones.Neck, pitch: 0.5f * c, yaw: 0.4f * y)
                    .Set(HumanBodyBones.Head, pitch: h, yaw: y, roll: -0.6f * y)
                    .Set(HumanBodyBones.LeftShoulder, pitch: 0.25f * c, roll: 0.8f * c)
                    .Set(HumanBodyBones.RightShoulder, pitch: 0.25f * c, roll: -0.8f * c)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 0.6f * c, roll: 62f + 0.4f * c)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 0.6f * c, roll: -62f - 0.4f * c)
                    .Set(HumanBodyBones.Hips, pitch: 0.22f * c)
                    .Hips(x: 0f, z: -0.0011f * c));
            }
            return b
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.16f)
                .Lag(HumanBodyBones.LeftHand, 0.19f)
                .Lag(HumanBodyBones.RightHand, 0.19f)
                .Noise(ampDeg: 0.5f, freq: 1.28f, seed: 703);
        }

        /// <summary>
        /// 자기 포옹 — 두 팔이 몸통을 감아 손목이 반대쪽 갈비뼈 위로 넘어간다.
        /// 실측 t=2.75초: 왼 손목 (+0.068, 1.298, +0.180), 오른 손목 (−0.069, 1.354, +0.144).
        /// 둘 다 중앙선을 6~7 cm 넘고, 오른손이 5 cm 위·왼손이 3 cm 앞이라 서로 뚫지 않는다.
        /// 팔꿈치는 앞으로 말려(왼 (−0.13, 1.15, +0.21) 부근) 감싸는 실루엣을 만든다.
        /// 옛 값은 (+0.43, 1.46, +0.20)/(−0.46, 1.43, +0.22) — 팔이 양옆으로 벌어진 채였다.
        /// 감김량 k 하나로 팔·어깨·척추를 전부 파생시키고 머리 좌우 드리프트 hy만 따로 뒀다 —
        /// k가 멎는 홀드 구간(1.50~3.40초)에서 hy는 영교차라 가장 빠르고, hy의 극값(2.20·3.40)에서는 k가 움직인다.
        /// </summary>
        static VrmaBuilder BuildSadSelfHug()
        {
            //                    0      1      2      3      4      5      6      7      8      9     10
            float[] t  = { 0f, 0.60f, 1.10f, 1.50f, 2.20f, 2.75f, 3.40f, 3.85f, 4.30f, 4.70f, 5.00f };
            float[] k  = { 0f, 0.42f, 0.78f, 1.00f, 1.00f, 1.00f, 1.00f, 0.74f, 0.47f, 0.22f,    0f };  // 감김량
            float[] hy = { 0f,    1f,    2f,    3f,    4f,    0f,   -3f, -1.5f,    0f,    0f,    0f };  // 머리 yaw 드리프트

            var b = new VrmaBuilder("self_hug", 5.0f);
            for (int i = 0; i < t.Length; i++)
            {
                if (i == 0 || i == t.Length - 1) { b.Key(t[i], p => { }); continue; }
                float w = k[i], y = hy[i];
                b.Key(t[i], p => Arms(p, HugL, HugR, w)
                    .Set(HumanBodyBones.Spine, pitch: 5.5f * w)
                    .Set(HumanBodyBones.Chest, pitch: 8.5f * w, yaw: 0.5f * y)
                    .Set(HumanBodyBones.Neck, pitch: 4f * w, yaw: 0.35f * y)
                    .Set(HumanBodyBones.Head, pitch: 14f * w, yaw: y, roll: 4.5f * w)
                    .Set(HumanBodyBones.Hips, pitch: 2f * w)
                    .Hips(x: 0f, z: -0.010f * w));
            }
            return b
                .Lag(HumanBodyBones.LeftLowerArm, 0.07f)
                .Lag(HumanBodyBones.RightLowerArm, 0.07f)
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.16f)
                .Lag(HumanBodyBones.LeftHand, 0.19f)
                .Lag(HumanBodyBones.RightHand, 0.19f)
                .Noise(ampDeg: 0.5f, freq: 1.16f, seed: 704);
        }

        // ──────────────────────────────────────────── idle/angry
        // 긴장한 대기 동작. 자세를 오래 붙들고 있다가 짧게 툭 찌른다 — 홀드가 길수록 punctuation이 산다.

        /// <summary>
        /// 팔짱 끼고 있기 — react/angry/arms_cross와 같은 팔 기하(CrossL·CrossR)를 f=1에서 그대로 쓴다.
        /// 실측 t=3.20초: 왼 손목 (+0.029, 1.245, +0.164), 오른 손목 (−0.050, 1.191, +0.143) —
        /// 둘 다 반대쪽으로 넘어가 두 아래팔이 가슴 아래에서 겹친다(왼팔이 5 cm 위·2 cm 앞이라 관통하지 않는다).
        /// 옛 값은 (+0.44, 1.54, +0.10)/(−0.49, 1.52, −0.08)로 팔이 어깨 위·바깥에서 만나지도 않았다.
        /// 클립의 절반(1.30~3.60초)을 그 자세로 버티면서, 팔을 풀지 않는 잔짓 두 개만 얹는다 —
        /// 체중 이동(w: 오른쪽 → 2.30초 영교차 → 왼쪽)과 고개 돌리기(hy: 3.20초에 −17°).
        /// w의 영교차 키는 좌우 시컨트 부호가 같아 접선이 살아 있으므로 무게가 가운데서 멈추지 않는다.
        /// </summary>
        static VrmaBuilder BuildAngryArmsFoldedIdle()
        {
            //                    0      1      2      3      4      5      6       7       8      9     10     11
            float[] t  = { 0f, 0.45f, 0.90f, 1.30f, 1.90f, 2.30f, 2.70f,  3.20f,  3.60f, 4.05f, 4.55f, 5.00f };
            float[] f  = { 0f, 0.32f, 0.68f, 1.00f, 1.01f, 1.00f, 1.01f,  1.00f,  0.97f, 0.62f, 0.26f,    0f };  // 팔짱 정도
            float[] w  = { 0f, 0.10f, 0.45f, 0.95f, 1.00f,    0f, -1.1f, -0.85f, -0.35f, -0.1f,    0f,    0f };  // 체중(+ = 오른쪽)
            float[] hy = { 0f,   -2f,   -4f,   -5f,   -5f, -4.5f,   -5f,   -17f,    -7f,   -4f, -1.5f,    0f };  // 고개 yaw

            var b = new VrmaBuilder("arms_folded_idle", 5.0f);
            for (int i = 0; i < t.Length; i++)
            {
                if (i == 0 || i == t.Length - 1) { b.Key(t[i], p => { }); continue; }
                float a = f[i], v = w[i], y = hy[i];
                float leftLeg = Mathf.Max(0f, v), rightLeg = Mathf.Max(0f, -v);   // 실린 쪽 반대 무릎이 접힌다
                b.Key(t[i], p => Arms(p, CrossL, CrossR, a)
                    .Set(HumanBodyBones.Spine, pitch: -2f * a, yaw: 0.18f * y, roll: -0.9f * v)
                    .Set(HumanBodyBones.Chest, pitch: -4f * a, yaw: 0.45f * y, roll: -1.1f * v)
                    .Set(HumanBodyBones.Neck, pitch: -3f * a, yaw: 0.42f * y)
                    .Set(HumanBodyBones.Head, pitch: -6f * a, yaw: y, roll: -0.22f * y)
                    .Set(HumanBodyBones.Hips, yaw: 1.1f * v, roll: 2.0f * v)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 2.6f * leftLeg)
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -1.0f * leftLeg, roll: -2.0f * v)   // 골반 roll 카운터 — 발 고정
                    .Set(HumanBodyBones.RightLowerLeg, pitch: 2.6f * rightLeg)
                    .Set(HumanBodyBones.RightUpperLeg, pitch: -1.0f * rightLeg, roll: -2.0f * v)
                    .Hips(x: 0.0090f * v, z: 0f));
            }
            return b
                .Lag(HumanBodyBones.LeftLowerArm, 0.07f)
                .Lag(HumanBodyBones.RightLowerArm, 0.07f)
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.16f)
                .Lag(HumanBodyBones.LeftHand, 0.19f)
                .Lag(HumanBodyBones.RightHand, 0.19f)
                .Noise(ampDeg: 0.5f, freq: 1.16f, seed: 705);
        }

        /// <summary>
        /// 발 까딱거리기 — 오른다리에 체중을 싣고 왼발로 네 번 톡톡. 한 박(0.62초)은
        /// 접지 → 0.36초 올림 → 0.12초 급강하 중간 키 → 0.14초 접지로, 올릴 때보다 내릴 때가 빠르다.
        /// 급강하 중간 키(0.98·1.60·2.22·2.84)가 없으면 무릎이 위·아래 극값에서만 키를 갖게 되어
        /// 접선 가드가 양끝을 0으로 만들고 박자 전체가 SmoothStep이 된다 — 그러면 "까딱"이 아니라 "흔들"이다.
        /// 골반은 두 박에 한 번 흔들리되(주기 1.24초) 극값을 그 급강하 키에 맞췄다:
        /// 무릎이 멈추는 순간(꼭대기·접지)마다 골반은 단조 통과 중이라 몸 전체가 같이 굳는 프레임이 없다.
        /// 고개는 박자와 무관한 한 번의 느린 외면(0 → −18° → 0)이라 리듬과 섞이지 않는다.
        /// 팔은 안식 자세 그대로 둔다 — 짜증은 다리와 목이 낸다.
        /// </summary>
        static VrmaBuilder BuildAngryFootTap()
        {
            //                      0      1      2      3      4      5      6      7      8      9     10     11     12     13     14     15     16
            float[] t    = { 0f, 0.50f, 0.86f, 0.98f, 1.12f, 1.48f, 1.60f, 1.74f, 2.10f, 2.22f, 2.36f, 2.72f, 2.84f, 2.98f, 3.35f, 3.70f, 4.00f };
            float[] knee = { 0f,    2f,   20f,   11f,    2f,   20f,   11f,    2f,   19f,   10f,    2f,   21f,   11f,    2f,    1f,  0.4f,    0f };
            float[] hip  = { 0f,  3.0f,  3.7f,  4.3f,  3.7f,  2.4f,  1.9f,  2.4f,  3.7f,  4.3f,  3.7f,  2.4f,  1.9f,  2.6f,  2.9f,  1.0f,    0f };
            float[] hy   = { 0f, -5.5f, -9.5f,-10.8f,-12.0f,-15.0f,-15.8f,-16.5f,-18.0f,-18.3f,-17.8f,-15.0f,-13.5f,-12.0f, -7.5f, -3.0f,    0f };

            var b = new VrmaBuilder("foot_tap", 4.0f);
            for (int i = 0; i < t.Length; i++)
            {
                if (i == 0 || i == t.Length - 1) { b.Key(t[i], p => { }); continue; }
                float kn = knee[i], hp = hip[i], y = hy[i];
                b.Key(t[i], p => p
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: kn)
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -0.10f * kn, roll: -hp)   // 카운터 roll — 골반이 기울어도 다리는 수직(발 고정)
                    .Set(HumanBodyBones.LeftFoot, pitch: 0.5f * kn)
                    .Set(HumanBodyBones.RightUpperLeg, roll: -hp)
                    .Set(HumanBodyBones.Hips, yaw: -0.4f * hp, roll: hp)
                    .Set(HumanBodyBones.Spine, roll: -0.45f * hp)
                    .Set(HumanBodyBones.Chest, yaw: 0.28f * y, roll: -0.5f * hp)
                    .Set(HumanBodyBones.Neck, yaw: 0.4f * y)
                    .Set(HumanBodyBones.Head, pitch: 0.25f * y, yaw: y, roll: -0.26f * y)
                    .Hips(x: 0.0015f * hp, z: 0f));
            }
            return b
                .Lag(HumanBodyBones.Chest, 0.07f)
                .Lag(HumanBodyBones.Neck, 0.10f)
                .Lag(HumanBodyBones.Head, 0.14f)   // 다리에는 지연을 걸지 않는다 — 박자가 밀리면 리듬이 죽는다
                .Noise(ampDeg: 0.5f, freq: 1.45f, seed: 706);
        }

        /// <summary>
        /// 홱 돌아서기 — 이 클립의 요점은 오직 비대칭이다. 0.22초 반동(반대쪽으로 3°) 뒤 0.53초 만에
        /// 상체·머리가 합쳐 65° 돌아가고(≈70도/초), 1.6초를 그 자세로 버티다가, 2.3초에 걸쳐
        /// 마지못해 돌아온다(≈16도/초). 나가는 속도가 돌아오는 속도의 4배 이상이다.
        /// 돌아가는 도중(0.48초)에 중간 키를 둬 좌우 시컨트 부호를 같게 만들었다 —
        /// 반동과 도착만 찍으면 그 구간이 SmoothStep이 되어 "홱"이 사라진다.
        /// 전 채널을 turn 하나에서 비례로 뽑고, 시간차는 지연으로만 만든다:
        /// 골반·척추(지연 0) → 가슴(0.07) → 목(0.11) → 머리(0.15) 순으로 도착한다.
        /// </summary>
        static VrmaBuilder BuildAngryTurnAway()
        {
            //                       0      1      2      3      4      5      6      7      8      9     10     11
            float[] t    = {  0f, 0.22f, 0.48f, 0.75f, 0.95f, 1.55f, 2.20f, 2.80f, 3.35f, 3.85f, 4.20f, 4.50f };
            float[] turn = {  0f,    3f,  -13f,  -26f,  -28f,-27.5f,-28.5f,  -26f,-20.5f,-13.5f,   -7f,    0f };  // 머리 yaw = 회전 신호

            var b = new VrmaBuilder("turn_away", 4.5f);
            for (int i = 0; i < t.Length; i++)
            {
                if (i == 0 || i == t.Length - 1) { b.Key(t[i], p => { }); continue; }
                float u = turn[i];
                b.Key(t[i], p => p
                    .Set(HumanBodyBones.Hips, yaw: 0.29f * u, roll: 0.105f * u)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: -0.105f * u)   // 카운터 roll — 골반 roll이 발을 옆으로 끌지 않게(발 고정)
                    .Set(HumanBodyBones.RightUpperLeg, roll: -0.105f * u)
                    .Set(HumanBodyBones.Spine, yaw: 0.27f * u, roll: -0.065f * u)
                    .Set(HumanBodyBones.Chest, yaw: 0.38f * u, roll: -0.05f * u)
                    .Set(HumanBodyBones.Neck, pitch: 0.10f * u, yaw: 0.31f * u)
                    .Set(HumanBodyBones.Head, pitch: 0.22f * u, yaw: u, roll: -0.19f * u)
                    .Set(HumanBodyBones.LeftShoulder, pitch: 0.16f * u, roll: 0.08f * u)
                    .Set(HumanBodyBones.RightShoulder, pitch: -0.14f * u, roll: -0.08f * u)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 0.25f * u, roll: 62f + 0.07f * u)
                    .Set(HumanBodyBones.RightUpperArm, pitch: -0.25f * u, roll: -62f + 0.05f * u)
                    .Hips(x: 0.0001f * u, z: 0f));
            }
            return b
                .Lag(HumanBodyBones.Chest, 0.07f)
                .Lag(HumanBodyBones.Neck, 0.11f)
                .Lag(HumanBodyBones.Head, 0.15f)
                .Lag(HumanBodyBones.LeftHand, 0.19f)
                .Lag(HumanBodyBones.RightHand, 0.19f)
                .Noise(ampDeg: 0.5f, freq: 1.28f, seed: 707);
        }

        /// <summary>
        /// 씩씩거리기 — 흡기 0.95초에 가슴이 부풀고 어깨가 올라간 뒤 0.25초 만에 툭 떨어진다. 두 번 하되
        /// 두 번째는 60% 크기다. 두 씩 사이(1.55초)와 끝(2.50초)에 br·hp가 정확히 0인 영교차 키를 뒀다 —
        /// 부푼 상태와 꺼진 상태만 찍으면 모든 내부 키가 극값이라 접선 가드가 전부 0으로 만들고,
        /// 두 씩이 각각 별개의 느린 SmoothStep으로 뭉개진다.
        /// 머리 yaw는 br과 위상을 어긋냈다: 극값이 1.55초(br의 영교차)라 br이 가장 빠를 때 머리가 멈추고,
        /// br이 멈추는 극값(0.95·1.20)에서는 머리 yaw가 단조 통과 중이다.
        /// 어깨는 지연 0.04초로 가슴(0.08초)보다 살짝 앞서 부풀기·꺼짐의 정점이 같은 프레임에 겹치지 않는다.
        /// </summary>
        static VrmaBuilder BuildAngryHuff()
        {
            //                      0      1      2      3      4      5      6      7      8      9     10     11
            float[] t  = {  0f, 0.55f, 0.95f, 1.20f, 1.55f, 1.95f, 2.18f, 2.50f, 2.85f, 3.30f, 3.65f, 4.00f };
            float[] br = {  0f,   -4f,   -8f,    7f,    0f,   -5f,  4.5f,    0f, -1.5f,  1.2f,  0.3f,    0f };  // 호흡(음수 = 부풂)
            float[] hp = {  0f,   -2f,   -6f,    8f,    0f,   -4f,  5.5f,    0f, -1.5f,  1.5f,  0.4f,    0f };  // 머리 pitch(꺾임이 더 크다)
            float[] hy = {  0f, -0.5f, -1.5f,   -3f, -4.5f, -3.2f, -2.2f, -1.2f, -0.5f,  0.4f, 0.15f,    0f };  // 머리 yaw(위상 어긋냄)

            var b = new VrmaBuilder("huff", 4.0f);
            for (int i = 0; i < t.Length; i++)
            {
                if (i == 0 || i == t.Length - 1) { b.Key(t[i], p => { }); continue; }
                float c = br[i], h = hp[i], y = hy[i];
                b.Key(t[i], p => p
                    .Set(HumanBodyBones.Chest, pitch: c)
                    .Set(HumanBodyBones.Spine, pitch: 0.6f * c)
                    .Set(HumanBodyBones.Neck, pitch: 0.45f * c)
                    .Set(HumanBodyBones.Head, pitch: h, yaw: y, roll: -0.25f * y)
                    .Set(HumanBodyBones.LeftShoulder, pitch: 0.4f * c, roll: 0.8f * c)
                    .Set(HumanBodyBones.RightShoulder, pitch: 0.4f * c, roll: -0.8f * c)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 0.5f * c, roll: 62f + 0.5f * c)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 0.5f * c, roll: -62f - 0.5f * c)
                    .Set(HumanBodyBones.Hips, pitch: 0.25f * c)
                    .Hips(x: 0f, z: -0.0011f * c));
            }
            return b
                .Lag(HumanBodyBones.LeftShoulder, 0.04f)
                .Lag(HumanBodyBones.RightShoulder, 0.04f)
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.11f)
                .Lag(HumanBodyBones.Head, 0.15f)
                .Lag(HumanBodyBones.LeftHand, 0.18f)
                .Lag(HumanBodyBones.RightHand, 0.18f)
                .Noise(ampDeg: 0.5f, freq: 1.44f, seed: 708);
        }

        // ──────────────────────────────────────────── touch/general

        /// <summary>
        /// 손 흔들기 — 오른팔을 머리 위로 올리고 아래팔을 좌우로 흔든다.
        /// 실측 t=1.75초: 오른 손목 (+0.218, 1.895, 0.000), 오른 팔꿈치 (+0.244, 1.656, 0.000) —
        /// 팔꿈치가 어깨보다 0.256 m 높아 "팔꿈치가 들린" 실루엣이 난다.
        /// 옛 값(up 40)은 손목 1.806에 팔꿈치 1.567(어깨 위 0.167)뿐이라 어깨만 반쯤 든 채
        /// 아래팔이 꼿꼿이 선 모양으로 읽혔다. 위팔 roll을 40 → 65로 올린 대신,
        /// 올리는 구간을 0.35 → 0.50초로, 내리는 구간을 0.30 → 0.45초로 늘려 각속도를 상한 아래로 눌렀다
        /// (실측 375.06도/초 / 상한 420 — 카탈로그에서 여전히 가장 빠르다).
        /// </summary>
        static VrmaBuilder BuildWave()
        {
            const float up = 65f, low = 25f;   // 오른 위팔 roll(+가 위)·아래팔 roll 기준 자세 — 흔들림은 low ± 22°
            var b = new VrmaBuilder("wave", 2.2f)
                .Key(0f, p => { })
                .Key(0.50f, p => p
                    .Set(HumanBodyBones.RightUpperArm, roll: up)
                    .Set(HumanBodyBones.RightLowerArm, roll: low)
                    .Set(HumanBodyBones.RightShoulder, roll: 6f)
                    .Set(HumanBodyBones.Head, yaw: 8f));
            // 0.50~1.75s 사이 4회 흔들기 — 키를 직접 찍어야 스플라인이 부드러운 왕복을 만든다.
            for (int i = 0; i < 4; i++)
            {
                float t = 0.50f + 0.3f * i;            // 박 시작(0.3초 주기), 극값은 그 0.15초 뒤
                float sign = i % 2 == 0 ? 1f : -1f;    // 박마다 아래팔 roll을 반대쪽으로
                b.Key(t + 0.15f, p => p
                    .Set(HumanBodyBones.RightUpperArm, roll: up)
                    .Set(HumanBodyBones.RightLowerArm, roll: low + 22f * sign)
                    .Set(HumanBodyBones.RightShoulder, roll: 6f)
                    .Set(HumanBodyBones.Head, yaw: 8f));
            }
            return b
                .Key(1.75f, p => p
                    .Set(HumanBodyBones.RightUpperArm, roll: up)
                    .Set(HumanBodyBones.RightLowerArm, roll: low)
                    .Set(HumanBodyBones.RightShoulder, roll: 6f)
                    .Set(HumanBodyBones.Head, yaw: 8f))
                .Key(2.2f, p => { })
                .Lag(HumanBodyBones.RightHand, 0.09f)
                .Lag(HumanBodyBones.Head, 0.12f)
                .Noise(ampDeg: 0.4f, freq: 3.0f, seed: 31);
        }

        /// <summary>인사 — 척추가 먼저 숙고 가슴·머리가 뒤따른다.</summary>
        static VrmaBuilder BuildBow()
            => new VrmaBuilder("bow", 1.8f)
                .Key(0f, p => { })
                .Key(0.6f, p => p
                    .Set(HumanBodyBones.Spine, pitch: 30f)
                    .Set(HumanBodyBones.Chest, pitch: 15f)
                    .Set(HumanBodyBones.Head, pitch: 9f))
                .Key(0.95f, p => p
                    .Set(HumanBodyBones.Spine, pitch: 30f)
                    .Set(HumanBodyBones.Chest, pitch: 15f)
                    .Set(HumanBodyBones.Head, pitch: 9f))
                .Key(1.8f, p => { })
                .Lag(HumanBodyBones.Chest, 0.07f)
                .Lag(HumanBodyBones.Neck, 0.11f)
                .Lag(HumanBodyBones.Head, 0.15f)
                .Noise(ampDeg: 0.4f, freq: 3.3f, seed: 43);

        // ──────────────────────────────────────────── react/loading
        // 서버 응답을 기다리는 동안 루프로 돈다(스펙 §7 예외). 한 클립이 여러 번 반복되므로
        // 길고 beat가 여러 개다. 시작·끝이 안식 자세라 루프 이음매가 매끄럽다.

        /// <summary>생각하며 고개 갸웃 — 시선을 위로 두고 천천히 각도를 바꾼다. 팔은 안식 자세 유지.</summary>
        static VrmaBuilder BuildThinkTilt()
            => new VrmaBuilder("think_tilt", 6.0f)
                .Key(0f, p => { })
                .Key(1.3f, p => p
                    .Set(HumanBodyBones.Head, pitch: -6f, yaw: 14f, roll: 10f)
                    .Set(HumanBodyBones.Neck, yaw: 6f, roll: 4f)
                    .Set(HumanBodyBones.Chest, yaw: 5f)
                    .Set(HumanBodyBones.Hips, yaw: 3f, roll: 2f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: -2f)    // 카운터 roll — 발 고정(로딩 중 루프라 지속 이동이 그대로 보인다)
                    .Set(HumanBodyBones.RightUpperLeg, roll: -2f)
                    .Hips(x: 0.004f, z: 0f))
                .Key(2.8f, p => p
                    .Set(HumanBodyBones.Head, pitch: -4f, yaw: 10f, roll: 12f)
                    .Set(HumanBodyBones.Neck, yaw: 5f, roll: 4f)
                    .Set(HumanBodyBones.Chest, yaw: 4f)
                    .Set(HumanBodyBones.Hips, yaw: 3f, roll: 2f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: -2f)
                    .Set(HumanBodyBones.RightUpperLeg, roll: -2f)
                    .Hips(x: 0.005f, z: 0f))
                .Key(4.2f, p => p
                    .Set(HumanBodyBones.Head, pitch: -7f, yaw: 16f, roll: 8f)
                    .Set(HumanBodyBones.Neck, yaw: 7f, roll: 3f)
                    .Set(HumanBodyBones.Chest, yaw: 5f)
                    .Set(HumanBodyBones.Hips, yaw: 2f, roll: 1f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: -1f)
                    .Set(HumanBodyBones.RightUpperLeg, roll: -1f)
                    .Hips(x: 0.004f, z: 0f))
                .Key(5.2f, p => p
                    .Set(HumanBodyBones.Head, pitch: -2f, yaw: 6f, roll: 3f)
                    .Set(HumanBodyBones.Neck, yaw: 2f))
                .Key(6.0f, p => { })
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.17f)
                .Noise(ampDeg: 0.5f, freq: 1.0f, seed: 201);

        /// <summary>
        /// 체중을 좌우로 옮기며 기다림 — 중간에 안식 자세를 지나가므로(영점 교차) 전환에서 속도가 살아난다.
        ///
        /// 다리는 light_step과 같은 규약이다: 체중이 실린 반대쪽 무릎이 접히고, **같은 다리의**
        /// 허벅지(pitch −3)와 정강이(pitch +7)가 짝을 이뤄 발을 제자리에 남긴다.
        /// 예전에는 허벅지와 정강이를 반대쪽 다리끼리 짝지어(LeftUpperLeg + RightLowerLeg) 어느
        /// 쪽도 무릎 보정을 못 받았고, 발이 앞뒤로 0.088 m 휘둘렸다(2026-08-26 제보).
        ///
        /// 골반 진폭도 줄였다(roll 5→2.5, yaw 8→5, 이동 0.03→0.012). 이 클립은 서버 응답을 기다리는 내내
        /// **루프로 돌기 때문에** idle보다 차분해야 한다 — IK가 없어 골반이 기운 만큼 발이
        /// 옆으로 쓸리므로, roll이 곧 발의 좌우 이동이다.
        /// 상한은 DefaultMotionCatalogTests.LoadingClips_KeepFeetPlanted가 지킨다.
        /// </summary>
        static VrmaBuilder BuildSwayWait()
            => new VrmaBuilder("sway_wait", 5.5f)
                .Key(0f, p => { })
                .Key(1.2f, p => p   // 왼쪽으로 체중 — 오른 무릎이 접힌다
                    .Set(HumanBodyBones.Hips, yaw: -2.7f, roll: -1.4f)
                    .Set(HumanBodyBones.Spine, roll: 2f)
                    .Set(HumanBodyBones.Chest, yaw: 4f, roll: 2f)
                    .Set(HumanBodyBones.Head, yaw: 8f, roll: -3f)
                    .Set(HumanBodyBones.RightUpperLeg, pitch: -3f, roll: 1.4f)   // 골반 roll 카운터 — 발 고정
                    .Set(HumanBodyBones.LeftUpperLeg, roll: 1.4f)
                    .Set(HumanBodyBones.RightLowerLeg, pitch: 7f)
                    .Hips(x: -0.0062f, z: 0f))
                .Key(2.4f, p => { })   // 영점 교차 키 — 극값만 찍으면 이 구간이 SmoothStep과 같아져 뻣뻣해진다
                .Key(3.6f, p => p   // 오른쪽으로 체중 — 왼 무릎이 접힌다
                    .Set(HumanBodyBones.Hips, yaw: 2.7f, roll: 1.4f)
                    .Set(HumanBodyBones.Spine, roll: -2f)
                    .Set(HumanBodyBones.Chest, yaw: -4f, roll: -2f)
                    .Set(HumanBodyBones.Head, yaw: -8f, roll: 3f)
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -3f, roll: -1.4f)   // 골반 roll 카운터 — 발 고정
                    .Set(HumanBodyBones.RightUpperLeg, roll: -1.4f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 7f)
                    .Hips(x: 0.0062f, z: 0f))
                .Key(5.5f, p => { })
                .Lag(HumanBodyBones.Chest, 0.09f)
                .Lag(HumanBodyBones.Neck, 0.13f)
                .Lag(HumanBodyBones.Head, 0.18f)
                .Noise(ampDeg: 0.5f, freq: 1.1f, seed: 202);

        /// <summary>
        /// 턱에 손 — 오른 손목이 턱 바로 아래 정면으로 온다.
        /// 실측 t=3.00초: 오른 손목 (+0.055, 1.403, +0.115), 오른 팔꿈치 (+0.163, 1.195, +0.165).
        /// 턱(≈ −0.017, 1.472, +0.070)의 6~7 cm 아래·앞이라, 손가락 본이 있었다면 그 끝이 턱에 닿는 자리다
        /// (익스포터 스켈레톤에 손가락이 없어 여기서 잡을 수 있는 건 손목까지다).
        /// 옛 값은 (+0.534, 1.369, +0.032) — 어깨 바깥 0.53 m에 턱보다 10 cm 낮았다.
        /// 손을 얼굴 앞으로 보내는 건 전적으로 위팔 yaw(−125°)의 몫이다.
        /// </summary>
        static VrmaBuilder BuildChinTouch()
            => new VrmaBuilder("chin_touch", 6.5f)
                .Key(0f, p => { })
                .Key(1.4f, p => Arm(p, true, ChinR, 1f)
                    .Set(HumanBodyBones.Head, pitch: 4f, yaw: -6f, roll: -5f)
                    .Set(HumanBodyBones.Chest, yaw: -3f))
                .Key(3.0f, p => Arm(p, true, ChinR, 1.02f)
                    .Set(HumanBodyBones.Head, pitch: 6f, yaw: -9f, roll: -3f)
                    .Set(HumanBodyBones.Chest, yaw: -4f))
                .Key(4.6f, p => Arm(p, true, ChinR, 0.98f)
                    .Set(HumanBodyBones.Head, pitch: 3f, yaw: -4f, roll: -6f)
                    .Set(HumanBodyBones.Chest, yaw: -2f))
                .Key(5.6f, p => Arm(p, true, ChinR, 0.42f)
                    .Set(HumanBodyBones.Head, pitch: 1f, yaw: -2f))
                .Key(6.5f, p => { })
                .Lag(HumanBodyBones.RightLowerArm, 0.08f)
                .Lag(HumanBodyBones.RightHand, 0.14f)
                .Lag(HumanBodyBones.Head, 0.15f)
                .Noise(ampDeg: 0.5f, freq: 0.9f, seed: 203);

        // ──────────────────────────────────────────── touch/head
        // 머리·얼굴을 만졌을 때의 반응. 어깨 roll 부호는 팔과 같은 규약을 따른다 —
        // 오른쪽은 양수가 올림, 왼쪽은 음수가 올림.

        /// <summary>
        /// 쓰다듬는 손 쪽으로 기대기 — 좋아하는 반응. 머리가 손 쪽으로 기울어 그대로 머무르고,
        /// 오른 어깨가 살짝 올라가며 가슴이 조금 따라간다. 느리고 부드럽게(0.9초에 걸쳐 도달).
        /// </summary>
        static VrmaBuilder BuildHeadLeanInto()
            => new VrmaBuilder("lean_into", 2.2f)
                .Key(0f, p => { })
                .Key(0.9f, p => p
                    .Set(HumanBodyBones.Head, pitch: 4f, yaw: 9f, roll: 15f)
                    .Set(HumanBodyBones.Neck, pitch: 1f, yaw: 4f, roll: 7f)
                    .Set(HumanBodyBones.Chest, yaw: 5f, roll: 3f)
                    .Set(HumanBodyBones.Spine, roll: 2f)
                    .Set(HumanBodyBones.RightShoulder, roll: 7f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 4f)   // roll은 Rest()의 −62°가 유지된다
                    .Set(HumanBodyBones.Hips, roll: 2f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: -2f)    // 카운터 roll — 골반 roll이 발을 옆으로 끌지 않게
                    .Set(HumanBodyBones.RightUpperLeg, roll: -2f))
                .Key(1.5f, p => p   // 기댄 채로 아주 조금 더 눌러 앉는다 — 완전 정지보다 살아 보인다
                    .Set(HumanBodyBones.Head, pitch: 5f, yaw: 10f, roll: 17f)
                    .Set(HumanBodyBones.Neck, pitch: 1f, yaw: 4f, roll: 7f)
                    .Set(HumanBodyBones.Chest, yaw: 5f, roll: 4f)
                    .Set(HumanBodyBones.Spine, roll: 2f)
                    .Set(HumanBodyBones.RightShoulder, roll: 6f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 3f)
                    .Set(HumanBodyBones.Hips, roll: 2f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: -2f)
                    .Set(HumanBodyBones.RightUpperLeg, roll: -2f))
                .Key(2.2f, p => { })
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.16f)
                .Lag(HumanBodyBones.RightHand, 0.18f)
                .Noise(ampDeg: 0.5f, freq: 2.5f, seed: 301);

        /// <summary>
        /// 움찔 — 2단 구성: 0.28초에 빠르게 웅크리고(고개 숙여 돌리기 + 양 어깨 올림 + 가슴 앞으로),
        /// 남은 1.3초 동안 천천히 풀린다. 빠른 구간도 0.25초를 넘겨 스프링본이 튀지 않게 한다.
        /// </summary>
        static VrmaBuilder BuildHeadFlinch()
            => new VrmaBuilder("flinch", 1.6f)
                .Key(0f, p => { })
                .Key(0.28f, p => p
                    .Set(HumanBodyBones.Head, pitch: 14f, yaw: -18f, roll: -6f)
                    .Set(HumanBodyBones.Neck, pitch: 6f, yaw: -8f)
                    .Set(HumanBodyBones.Chest, pitch: 8f, yaw: -5f)
                    .Set(HumanBodyBones.Spine, pitch: 5f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -11f)
                    .Set(HumanBodyBones.RightShoulder, roll: 11f)
                    .Set(HumanBodyBones.LeftUpperArm, roll: 67f)     // 팔을 몸쪽으로 5° 조인다
                    .Set(HumanBodyBones.RightUpperArm, roll: -67f)
                    .Set(HumanBodyBones.Hips, pitch: 3f))
                .Key(0.62f, p => p
                    .Set(HumanBodyBones.Head, pitch: 9f, yaw: -12f, roll: -4f)
                    .Set(HumanBodyBones.Neck, pitch: 4f, yaw: -5f)
                    .Set(HumanBodyBones.Chest, pitch: 5f, yaw: -3f)
                    .Set(HumanBodyBones.Spine, pitch: 3f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -7f)
                    .Set(HumanBodyBones.RightShoulder, roll: 7f)
                    .Set(HumanBodyBones.LeftUpperArm, roll: 65f)
                    .Set(HumanBodyBones.RightUpperArm, roll: -65f)
                    .Set(HumanBodyBones.Hips, pitch: 2f))
                .Key(1.05f, p => p
                    .Set(HumanBodyBones.Head, pitch: 4f, yaw: -5f, roll: -2f)
                    .Set(HumanBodyBones.Neck, pitch: 2f, yaw: -2f)
                    .Set(HumanBodyBones.Chest, pitch: 2f, yaw: -1f)
                    .Set(HumanBodyBones.Spine, pitch: 1f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -3f)
                    .Set(HumanBodyBones.RightShoulder, roll: 3f))
                .Key(1.6f, p => { })
                .Lag(HumanBodyBones.Chest, 0.07f)
                .Lag(HumanBodyBones.Neck, 0.11f)
                .Lag(HumanBodyBones.Head, 0.15f)
                .Lag(HumanBodyBones.LeftHand, 0.18f)
                .Lag(HumanBodyBones.RightHand, 0.18f)
                .Noise(ampDeg: 0.5f, freq: 3.4f, seed: 302);

        /// <summary>
        /// 머리 쓰다듬 — 눌리고 튕겨 오르기를 두 번. 진폭이 작아(아래 8°, 위 2°) 리듬이 생명이라
        /// 극값 사이마다 영교차 키를 넣는다(극값만 찍으면 접선 가드가 0으로 만들어 매 반환점에서 멈춘다).
        /// 가슴·어깨는 쓰다듬는 동안 살짝 내려앉은 채 유지되다가 끝에서 함께 풀린다.
        /// </summary>
        static VrmaBuilder BuildHeadPat()
            => new VrmaBuilder("headpat", 2.4f)
                .Key(0f, p => { })
                .Key(0.30f, p => p   // 1타 — 눌림
                    .Set(HumanBodyBones.Head, pitch: 8f, roll: 2f)
                    .Set(HumanBodyBones.Neck, pitch: 3f)
                    .Set(HumanBodyBones.Chest, pitch: 2f)
                    .Set(HumanBodyBones.Spine, pitch: 1.5f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -3f)
                    .Set(HumanBodyBones.RightShoulder, roll: 3f))
                .Key(0.55f, p => p   // 영교차 — 머리만 0을 지나고 몸통 홀드는 유지
                    .Set(HumanBodyBones.Head, pitch: 0f, roll: 1f)
                    .Set(HumanBodyBones.Neck, pitch: 0f)
                    .Set(HumanBodyBones.Chest, pitch: 2f)
                    .Set(HumanBodyBones.Spine, pitch: 1.5f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -3f)
                    .Set(HumanBodyBones.RightShoulder, roll: 3f))
                .Key(0.78f, p => p   // 되튐
                    .Set(HumanBodyBones.Head, pitch: -2f, roll: 0f)
                    .Set(HumanBodyBones.Neck, pitch: -1f)
                    .Set(HumanBodyBones.Chest, pitch: 2f)
                    .Set(HumanBodyBones.Spine, pitch: 1.5f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -3f)
                    .Set(HumanBodyBones.RightShoulder, roll: 3f))
                .Key(1.00f, p => p   // 영교차
                    .Set(HumanBodyBones.Head, pitch: 0f, roll: 1f)
                    .Set(HumanBodyBones.Neck, pitch: 0f)
                    .Set(HumanBodyBones.Chest, pitch: 2f)
                    .Set(HumanBodyBones.Spine, pitch: 1.5f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -3f)
                    .Set(HumanBodyBones.RightShoulder, roll: 3f))
                .Key(1.28f, p => p   // 2타 — 눌림
                    .Set(HumanBodyBones.Head, pitch: 8f, roll: 2f)
                    .Set(HumanBodyBones.Neck, pitch: 3f)
                    .Set(HumanBodyBones.Chest, pitch: 2f)
                    .Set(HumanBodyBones.Spine, pitch: 1.5f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -3f)
                    .Set(HumanBodyBones.RightShoulder, roll: 3f))
                .Key(1.53f, p => p   // 영교차
                    .Set(HumanBodyBones.Head, pitch: 0f, roll: 1f)
                    .Set(HumanBodyBones.Neck, pitch: 0f)
                    .Set(HumanBodyBones.Chest, pitch: 2f)
                    .Set(HumanBodyBones.Spine, pitch: 1.5f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -3f)
                    .Set(HumanBodyBones.RightShoulder, roll: 3f))
                .Key(1.76f, p => p   // 되튐
                    .Set(HumanBodyBones.Head, pitch: -2f, roll: 0f)
                    .Set(HumanBodyBones.Neck, pitch: -1f)
                    .Set(HumanBodyBones.Chest, pitch: 1.5f)
                    .Set(HumanBodyBones.Spine, pitch: 1f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -2f)
                    .Set(HumanBodyBones.RightShoulder, roll: 2f))
                .Key(1.98f, p => p   // 영교차 후 정리 구간으로
                    .Set(HumanBodyBones.Head, pitch: 0f, roll: 0.5f)
                    .Set(HumanBodyBones.Chest, pitch: 1f)
                    .Set(HumanBodyBones.Spine, pitch: 0.5f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -1f)
                    .Set(HumanBodyBones.RightShoulder, roll: 1f))
                .Key(2.4f, p => { })
                .Lag(HumanBodyBones.Chest, 0.07f)
                .Lag(HumanBodyBones.Neck, 0.10f)
                .Lag(HumanBodyBones.Head, 0.14f)
                .Lag(HumanBodyBones.RightHand, 0.18f)
                .Noise(ampDeg: 0.45f, freq: 2.3f, seed: 303);

        /// <summary>
        /// 부끄러워 고개 돌리기 — 머리가 −yaw로 25° 돌며 살짝 숙고, 가슴·골반이 조금 따라간다.
        /// 0.8초 홀드로 "쑥스러움"을 읽히게 한 뒤 2.1초에 절반쯤 돌아왔다가 안식 자세로.
        /// </summary>
        static VrmaBuilder BuildHeadShyTurn()
            => new VrmaBuilder("shy_turn", 2.6f)
                .Key(0f, p => { })
                .Key(0.7f, p => p
                    .Set(HumanBodyBones.Head, pitch: 8f, yaw: -25f, roll: 6f)
                    .Set(HumanBodyBones.Neck, pitch: 3f, yaw: -10f)
                    .Set(HumanBodyBones.Chest, yaw: -9f, roll: 2f)
                    .Set(HumanBodyBones.Spine, yaw: -4f)
                    .Set(HumanBodyBones.RightShoulder, roll: 5f)
                    .Set(HumanBodyBones.Hips, yaw: -5f)
                    .Hips(x: -0.008f, z: 0f))
                .Key(1.5f, p => p   // 홀드 — 아주 조금 더 파고든다
                    .Set(HumanBodyBones.Head, pitch: 9f, yaw: -27f, roll: 7f)
                    .Set(HumanBodyBones.Neck, pitch: 3f, yaw: -11f)
                    .Set(HumanBodyBones.Chest, yaw: -10f, roll: 2f)
                    .Set(HumanBodyBones.Spine, yaw: -4f)
                    .Set(HumanBodyBones.RightShoulder, roll: 5f)
                    .Set(HumanBodyBones.Hips, yaw: -5f)
                    .Hips(x: -0.008f, z: 0f))
                .Key(2.1f, p => p   // 반쯤 돌아옴
                    .Set(HumanBodyBones.Head, pitch: 4f, yaw: -10f, roll: 3f)
                    .Set(HumanBodyBones.Neck, pitch: 1f, yaw: -4f)
                    .Set(HumanBodyBones.Chest, yaw: -4f)
                    .Set(HumanBodyBones.Spine, yaw: -2f)
                    .Set(HumanBodyBones.RightShoulder, roll: 2f)
                    .Set(HumanBodyBones.Hips, yaw: -2f)
                    .Hips(x: -0.003f, z: 0f))
                .Key(2.6f, p => { })
                .Lag(HumanBodyBones.Chest, 0.09f)
                .Lag(HumanBodyBones.Neck, 0.13f)
                .Lag(HumanBodyBones.Head, 0.17f)
                .Lag(HumanBodyBones.LeftHand, 0.19f)
                .Lag(HumanBodyBones.RightHand, 0.19f)
                .Noise(ampDeg: 0.5f, freq: 2.15f, seed: 304);

        // ──────────────────────────────────────────── touch/body
        // 몸통을 만졌을 때의 반응.

        /// <summary>
        /// 간지럼 — 몸통이 비틀리며 꿈틀. 척추와 가슴이 서로 반대로 돌아(카운터 로테이션) 비틀림이
        /// 읽히게 하고, 어깨는 올라간 채 머리는 숙인다. 꿈틀 2박이고 사이마다 영교차 키를 둔다 —
        /// 다만 어깨·머리 pitch는 교차 키에서도 유지해, 몸만 지나가고 반응은 계속되게 한다.
        /// </summary>
        static VrmaBuilder BuildBodyTickleTwist()
            => new VrmaBuilder("tickle_twist", 2.4f)
                .Key(0f, p => { })
                .Key(0.35f, p => p   // 1박
                    .Set(HumanBodyBones.Spine, yaw: 12f, roll: -5f)
                    .Set(HumanBodyBones.Chest, yaw: -14f, roll: 4f)
                    .Set(HumanBodyBones.Neck, pitch: 4f, yaw: -5f)
                    .Set(HumanBodyBones.Head, pitch: 10f, yaw: -10f, roll: -5f)
                    .Set(HumanBodyBones.Hips, yaw: 6f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -9f)
                    .Set(HumanBodyBones.RightShoulder, roll: 9f)
                    .Hips(x: 0.012f, z: 0f))
                .Key(0.85f, p => p   // 영교차 — 비틀림만 0을 지나고 웅크림은 유지
                    .Set(HumanBodyBones.Spine, yaw: 0f, roll: 0f)
                    .Set(HumanBodyBones.Chest, yaw: 0f, roll: 0f)
                    .Set(HumanBodyBones.Neck, pitch: 4f, yaw: 0f)
                    .Set(HumanBodyBones.Head, pitch: 9f, yaw: 0f, roll: 0f)
                    .Set(HumanBodyBones.Hips, yaw: 0f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -8f)
                    .Set(HumanBodyBones.RightShoulder, roll: 8f)
                    .Hips(x: 0f, z: 0f))
                .Key(1.35f, p => p   // 2박 — 반대쪽
                    .Set(HumanBodyBones.Spine, yaw: -12f, roll: 5f)
                    .Set(HumanBodyBones.Chest, yaw: 14f, roll: -4f)
                    .Set(HumanBodyBones.Neck, pitch: 4f, yaw: 5f)
                    .Set(HumanBodyBones.Head, pitch: 10f, yaw: 10f, roll: 5f)
                    .Set(HumanBodyBones.Hips, yaw: -6f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -9f)
                    .Set(HumanBodyBones.RightShoulder, roll: 9f)
                    .Hips(x: -0.012f, z: 0f))
                .Key(1.85f, p => p   // 영교차 + 진정 시작
                    .Set(HumanBodyBones.Spine, yaw: 0f, roll: 0f)
                    .Set(HumanBodyBones.Chest, yaw: 0f, roll: 0f)
                    .Set(HumanBodyBones.Neck, pitch: 2f, yaw: 0f)
                    .Set(HumanBodyBones.Head, pitch: 5f, yaw: 0f, roll: 0f)
                    .Set(HumanBodyBones.Hips, yaw: 0f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -4f)
                    .Set(HumanBodyBones.RightShoulder, roll: 4f)
                    .Hips(x: 0f, z: 0f))
                .Key(2.4f, p => { })
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.16f)
                .Lag(HumanBodyBones.LeftHand, 0.20f)
                .Lag(HumanBodyBones.RightHand, 0.20f)
                .Noise(ampDeg: 0.55f, freq: 2.3f, seed: 305);

        /// <summary>
        /// 한 발 물러서기 — 골반이 뒤(−z)로 4cm 빠지고 상체가 뒤로 젖혀지며 머리도 당겨진다.
        /// 무릎을 살짝 굽혀 체중이 실린 걸 보이고, 끝에서 중립을 조금 지나 앞으로 회복했다가 안식 자세로.
        /// </summary>
        static VrmaBuilder BuildBodyStepBack()
            => new VrmaBuilder("step_back", 2.0f)
                .Key(0f, p => { })
                .Key(0.35f, p => p
                    .Set(HumanBodyBones.Hips, pitch: -6f)
                    .Set(HumanBodyBones.Spine, pitch: -8f)
                    .Set(HumanBodyBones.Chest, pitch: -6f)
                    .Set(HumanBodyBones.Neck, pitch: -2f)
                    .Set(HumanBodyBones.Head, pitch: -4f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -5f)
                    .Set(HumanBodyBones.RightShoulder, roll: 5f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: -5f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: -5f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 4f)
                    .Set(HumanBodyBones.RightLowerLeg, pitch: 4f)
                    .Hips(x: 0f, z: -0.04f))
                .Key(0.75f, p => p   // 뒤로 뺀 채 잠깐 버틴다
                    .Set(HumanBodyBones.Hips, pitch: -6f)
                    .Set(HumanBodyBones.Spine, pitch: -9f)
                    .Set(HumanBodyBones.Chest, pitch: -6f)
                    .Set(HumanBodyBones.Neck, pitch: -2f)
                    .Set(HumanBodyBones.Head, pitch: -5f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -5f)
                    .Set(HumanBodyBones.RightShoulder, roll: 5f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: -4f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: -4f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 4f)
                    .Set(HumanBodyBones.RightLowerLeg, pitch: 4f)
                    .Hips(x: 0f, z: -0.042f))
                .Key(1.35f, p => p   // 중립을 조금 지나 앞으로 회복
                    .Set(HumanBodyBones.Hips, pitch: 2f)
                    .Set(HumanBodyBones.Spine, pitch: 3f)
                    .Set(HumanBodyBones.Chest, pitch: 2f)
                    .Set(HumanBodyBones.Neck, pitch: 1f)
                    .Set(HumanBodyBones.Head, pitch: 2f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 1f)
                    .Set(HumanBodyBones.RightLowerLeg, pitch: 1f)
                    .Hips(x: 0f, z: 0.012f))
                .Key(2.0f, p => { })
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.16f)
                .Lag(HumanBodyBones.LeftHand, 0.18f)
                .Lag(HumanBodyBones.RightHand, 0.18f)
                .Noise(ampDeg: 0.5f, freq: 2.75f, seed: 306);

        /// <summary>
        /// 웃어 넘기며 손사래 — 오른팔을 골반 옆으로 조금만 들고(upper roll −62→−30, 즉 32° 올림)
        /// 아래팔을 25° 기준 ±20°로 두 번 흔든다. 흔들기는 리듬이라 극값 사이마다 영교차 키를 두고,
        /// 고개 젓기는 아래팔 극값 시각에 영교차가 오도록 어긋나게 배치해 둘이 같이 멈추지 않게 한다.
        /// </summary>
        static VrmaBuilder BuildBodyWaveOff()
        {
            const float up = -30f, low = 25f;   // 손사래 기준 자세(어깨 높이까지 올리지 않는다)
            return new VrmaBuilder("wave_off", 2.6f)
                .Key(0f, p => { })
                .Key(0.35f, p => p
                    .Set(HumanBodyBones.RightUpperArm, pitch: -8f, roll: up)
                    .Set(HumanBodyBones.RightLowerArm, roll: low)
                    .Set(HumanBodyBones.RightShoulder, roll: 4f)
                    .Set(HumanBodyBones.Chest, yaw: 4f, roll: -2f)
                    .Set(HumanBodyBones.Spine, yaw: 2f)
                    .Set(HumanBodyBones.Head, yaw: 6f, roll: -2f)
                    .Hips(x: 0.012f, z: 0f))
                .Key(0.55f, p => p
                    .Set(HumanBodyBones.RightUpperArm, pitch: -8f, roll: up)
                    .Set(HumanBodyBones.RightLowerArm, roll: low + 20f)
                    .Set(HumanBodyBones.RightShoulder, roll: 4f)
                    .Set(HumanBodyBones.Chest, yaw: 4f, roll: -2f)
                    .Set(HumanBodyBones.Spine, yaw: 2f)
                    .Set(HumanBodyBones.Head, yaw: 3f, roll: -2f)
                    .Hips(x: 0.012f, z: 0f))
                .Key(0.75f, p => p   // 아래팔 영교차 / 고개는 극값
                    .Set(HumanBodyBones.RightUpperArm, pitch: -8f, roll: up)
                    .Set(HumanBodyBones.RightLowerArm, roll: low)
                    .Set(HumanBodyBones.RightShoulder, roll: 4f)
                    .Set(HumanBodyBones.Chest, yaw: 4f, roll: -2f)
                    .Set(HumanBodyBones.Spine, yaw: 2f)
                    .Set(HumanBodyBones.Head, yaw: 0f, roll: -2f)
                    .Hips(x: 0.012f, z: 0f))
                .Key(0.95f, p => p
                    .Set(HumanBodyBones.RightUpperArm, pitch: -8f, roll: up)
                    .Set(HumanBodyBones.RightLowerArm, roll: low - 20f)
                    .Set(HumanBodyBones.RightShoulder, roll: 4f)
                    .Set(HumanBodyBones.Chest, yaw: 4f, roll: -2f)
                    .Set(HumanBodyBones.Spine, yaw: 2f)
                    .Set(HumanBodyBones.Head, yaw: -3f, roll: -2f)
                    .Hips(x: 0.012f, z: 0f))
                .Key(1.15f, p => p   // 아래팔 영교차
                    .Set(HumanBodyBones.RightUpperArm, pitch: -8f, roll: up)
                    .Set(HumanBodyBones.RightLowerArm, roll: low)
                    .Set(HumanBodyBones.RightShoulder, roll: 4f)
                    .Set(HumanBodyBones.Chest, yaw: 4f, roll: -2f)
                    .Set(HumanBodyBones.Spine, yaw: 2f)
                    .Set(HumanBodyBones.Head, yaw: -6f, roll: -2f)
                    .Hips(x: 0.012f, z: 0f))
                .Key(1.35f, p => p
                    .Set(HumanBodyBones.RightUpperArm, pitch: -8f, roll: up)
                    .Set(HumanBodyBones.RightLowerArm, roll: low + 20f)
                    .Set(HumanBodyBones.RightShoulder, roll: 4f)
                    .Set(HumanBodyBones.Chest, yaw: 4f, roll: -2f)
                    .Set(HumanBodyBones.Spine, yaw: 2f)
                    .Set(HumanBodyBones.Head, yaw: -3f, roll: -2f)
                    .Hips(x: 0.012f, z: 0f))
                .Key(1.55f, p => p   // 아래팔 영교차 / 고개도 영교차
                    .Set(HumanBodyBones.RightUpperArm, pitch: -8f, roll: up)
                    .Set(HumanBodyBones.RightLowerArm, roll: low)
                    .Set(HumanBodyBones.RightShoulder, roll: 4f)
                    .Set(HumanBodyBones.Chest, yaw: 4f, roll: -2f)
                    .Set(HumanBodyBones.Spine, yaw: 2f)
                    .Set(HumanBodyBones.Head, yaw: 0f, roll: -2f)
                    .Hips(x: 0.012f, z: 0f))
                .Key(1.75f, p => p
                    .Set(HumanBodyBones.RightUpperArm, pitch: -8f, roll: up)
                    .Set(HumanBodyBones.RightLowerArm, roll: low - 20f)
                    .Set(HumanBodyBones.RightShoulder, roll: 4f)
                    .Set(HumanBodyBones.Chest, yaw: 4f, roll: -2f)
                    .Set(HumanBodyBones.Spine, yaw: 2f)
                    .Set(HumanBodyBones.Head, yaw: 3f, roll: -2f)
                    .Hips(x: 0.012f, z: 0f))
                .Key(1.95f, p => p   // 아래팔 영교차 / 고개 극값
                    .Set(HumanBodyBones.RightUpperArm, pitch: -8f, roll: up)
                    .Set(HumanBodyBones.RightLowerArm, roll: low)
                    .Set(HumanBodyBones.RightShoulder, roll: 4f)
                    .Set(HumanBodyBones.Chest, yaw: 3f, roll: -1f)
                    .Set(HumanBodyBones.Spine, yaw: 2f)
                    .Set(HumanBodyBones.Head, yaw: 6f, roll: -1f)
                    .Hips(x: 0.010f, z: 0f))
                .Key(2.2f, p => p   // 팔을 내리기 시작
                    .Set(HumanBodyBones.RightUpperArm, pitch: -4f, roll: -46f)
                    .Set(HumanBodyBones.RightLowerArm, roll: 5f)
                    .Set(HumanBodyBones.RightShoulder, roll: 2f)
                    .Set(HumanBodyBones.Chest, yaw: 1f)
                    .Set(HumanBodyBones.Head, yaw: 3f))
                .Key(2.6f, p => { })
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.RightLowerArm, 0.07f)
                .Lag(HumanBodyBones.Head, 0.12f)
                .Lag(HumanBodyBones.RightHand, 0.14f)
                .Noise(ampDeg: 0.45f, freq: 2.2f, seed: 307);
        }

        /// <summary>
        /// 깜짝 놀람 — 0.25초에 날카롭게 반동(양 어깨 올림, 가슴 뒤로, 고개 뒤로·위로).
        /// 그다음 약 1초에 걸쳐 가라앉는데, 중립을 조금 지나쳤다가(오버슈트) 안식 자세로 수렴한다.
        /// </summary>
        static VrmaBuilder BuildBodyStartle()
            => new VrmaBuilder("startle", 1.8f)
                .Key(0f, p => { })
                .Key(0.25f, p => p   // 반동 정점 — 0.25초 미만으로 줄이면 각속도 상한에 붙는다
                    .Set(HumanBodyBones.Head, pitch: -18f, roll: 3f)
                    .Set(HumanBodyBones.Neck, pitch: -8f)
                    .Set(HumanBodyBones.Chest, pitch: -11f)
                    .Set(HumanBodyBones.Spine, pitch: -7f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -14f)
                    .Set(HumanBodyBones.RightShoulder, roll: 14f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: -8f, roll: 52f)   // 팔이 살짝 벌어진다
                    .Set(HumanBodyBones.RightUpperArm, pitch: -8f, roll: -52f)
                    .Set(HumanBodyBones.Hips, pitch: -3f)
                    .Hips(x: 0f, z: -0.02f))
                .Key(0.5f, p => p   // 정점 유지 — 놀란 상태가 한 박 읽힌다
                    .Set(HumanBodyBones.Head, pitch: -16f, roll: 2f)
                    .Set(HumanBodyBones.Neck, pitch: -7f)
                    .Set(HumanBodyBones.Chest, pitch: -10f)
                    .Set(HumanBodyBones.Spine, pitch: -6f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -13f)
                    .Set(HumanBodyBones.RightShoulder, roll: 13f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: -7f, roll: 53f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: -7f, roll: -53f)
                    .Set(HumanBodyBones.Hips, pitch: -3f)
                    .Hips(x: 0f, z: -0.02f))
                .Key(1.05f, p => p   // 중립을 조금 지나친 오버슈트
                    .Set(HumanBodyBones.Head, pitch: 4f, roll: 0f)
                    .Set(HumanBodyBones.Neck, pitch: 2f)
                    .Set(HumanBodyBones.Chest, pitch: 3f)
                    .Set(HumanBodyBones.Spine, pitch: 2f)
                    .Set(HumanBodyBones.LeftShoulder, roll: 2f)
                    .Set(HumanBodyBones.RightShoulder, roll: -2f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 2f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 2f)
                    .Set(HumanBodyBones.Hips, pitch: 1f)
                    .Hips(x: 0f, z: 0.008f))
                .Key(1.45f, p => p
                    .Set(HumanBodyBones.Head, pitch: 1f)
                    .Set(HumanBodyBones.Neck, pitch: 0.5f)
                    .Set(HumanBodyBones.Chest, pitch: 1f)
                    .Set(HumanBodyBones.Spine, pitch: 0.5f)
                    .Set(HumanBodyBones.LeftShoulder, roll: 0.5f)
                    .Set(HumanBodyBones.RightShoulder, roll: -0.5f))
                .Key(1.8f, p => { })
                .Lag(HumanBodyBones.Chest, 0.07f)
                .Lag(HumanBodyBones.Neck, 0.11f)
                .Lag(HumanBodyBones.Head, 0.15f)
                .Lag(HumanBodyBones.LeftHand, 0.18f)
                .Lag(HumanBodyBones.RightHand, 0.18f)
                .Noise(ampDeg: 0.5f, freq: 3.0f, seed: 308);

        // ──────────────────────────────────────────── touch/arm
        // 팔을 만졌을 때의 반응. 좌우 공용이라 런타임이 오른팔 접촉 시 좌우를 뒤집어 재생한다 —
        // 그래서 전부 "왼팔을 만졌다"를 기준으로 저작한다(오른쪽 기준으로 쓰면 양쪽 다 뒤집힌다).
        // 팔 roll 규약: 왼쪽은 +62가 내린 상태, 값이 줄수록 올림(0이 수평, 음수가 머리 위).
        // 아래팔도 같은 축이라 왼쪽 아래팔은 +12에서 값이 줄수록 팔꿈치가 접힌다.
        // yaw 규약: 캐릭터가 +Z를 보고 왼팔이 −X에 있으므로 yaw 양수 = 오른쪽으로 돌기.

        /// <summary>
        /// 뿌리치기 — 만진 왼팔을 몸쪽(roll +62→+71)으로 조이며 뒤로(pitch +24~26) 빼고, 팔꿈치를 접어
        /// 손을 거둔다. 매달린 팔은 pitch "양수"가 뒤다(위 표 주석: z = −sin r·sin p) — 옛 값 −14는
        /// 뒤로 뺀다고 적어 놓고 손을 몸 앞 z +0.23까지 내밀어, 뿌리치기가 아니라 만진 쪽으로
        /// 손을 내미는 모양이었다(2026-08-20 전수 기하 감사에서 발견).
        /// pitch가 24~26°로 큰 이유: 상체가 만진 쪽 반대(yaw 합계 ≈ +20°)로 돌면서 왼어깨·팔을
        /// 앞으로 밀어내므로, 그걸 이기고 손이 몸 뒤에 남으려면 팔 자체는 더 크게 젖혀야 한다.
        /// 실측 t=0.75초: 왼 손목 (−0.433, 1.013, −0.040) — 안식(z 0)보다 뒤로 빠진다.
        /// 머리는 먼저 왼팔을 내려다봤다가 1.25초에 정면으로 돌아온다.
        /// </summary>
        static VrmaBuilder BuildArmPullAway()
            => new VrmaBuilder("pull_away", 1.9f)
                .Key(0f, p => { })
                .Key(0.35f, p => p   // 빠르게 거둬들임 — 0.25초를 넘겨 스프링본이 튀지 않게 한다
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 26f, roll: 71f)
                    .Set(HumanBodyBones.LeftLowerArm, roll: -14f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -7f)
                    .Set(HumanBodyBones.Spine, yaw: 6f)
                    .Set(HumanBodyBones.Chest, yaw: 9f, roll: 2f)
                    .Set(HumanBodyBones.Neck, pitch: 4f, yaw: -5f)
                    .Set(HumanBodyBones.Head, pitch: 10f, yaw: -12f, roll: -4f)
                    .Set(HumanBodyBones.Hips, yaw: 5f)
                    .Hips(x: 0.018f, z: -0.012f))
                .Key(0.75f, p => p   // 거둔 채로 한 박 — 시선은 아직 팔에 머문다
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 24f, roll: 70f)
                    .Set(HumanBodyBones.LeftLowerArm, roll: -12f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -6f)
                    .Set(HumanBodyBones.Spine, yaw: 6f)
                    .Set(HumanBodyBones.Chest, yaw: 9f, roll: 2f)
                    .Set(HumanBodyBones.Neck, pitch: 4f, yaw: -5f)
                    .Set(HumanBodyBones.Head, pitch: 11f, yaw: -13f, roll: -4f)
                    .Set(HumanBodyBones.Hips, yaw: 5f)
                    .Hips(x: 0.018f, z: -0.012f))
                .Key(1.25f, p => p   // 시선만 먼저 정면으로, 팔은 아직 반쯤 거둔 채
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 10f, roll: 66f)
                    .Set(HumanBodyBones.LeftLowerArm, roll: 1f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -3f)
                    .Set(HumanBodyBones.Spine, yaw: 3f)
                    .Set(HumanBodyBones.Chest, yaw: 4f)
                    .Set(HumanBodyBones.Neck, pitch: 1f, yaw: -2f)
                    .Set(HumanBodyBones.Head, pitch: 3f, yaw: -3f)
                    .Set(HumanBodyBones.Hips, yaw: 2f)
                    .Hips(x: 0.008f, z: -0.005f))
                .Key(1.9f, p => { })
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.16f)
                .Lag(HumanBodyBones.LeftHand, 0.18f)
                .Noise(ampDeg: 0.5f, freq: 2.9f, seed: 401);

        /// <summary>
        /// 손 잡기 — 좋아하는 반응. 왼 아래팔이 이끌리듯 조금 올라오고(roll +12→−25) 위팔도 살짝
        /// 벌어지며, 머리가 그 손 쪽으로 내려다보며 기운다(왼쪽 = roll 음수). 0.8초 홀드 뒤 놓아준다.
        /// 잡아주는 사람은 몸 앞에 있으므로 손은 앞으로 이끌린다 — 매달린 팔은 pitch "음수"가 앞이다
        /// (위 표 주석). 옛 값 +6은 손을 등 뒤 z −0.08로 빼, 잡힌 손을 뒤로 빼며 저항하는 모양이었다
        /// (2026-08-20 전수 기하 감사에서 발견). pitch −15~−16인 이유: 가슴 yaw −5가 왼팔을 뒤로
        /// 당기므로 그걸 이기고 앞으로 나오려면 팔 자체를 더 기울여야 한다.
        /// 실측 t=1.60초: 왼 손목 (−0.554, 1.186, +0.043) — 안식(z 0)보다 앞으로 이끌린다.
        /// </summary>
        static VrmaBuilder BuildArmHoldHand()
            => new VrmaBuilder("hold_hand", 2.6f)
                .Key(0f, p => { })
                .Key(0.8f, p => p
                    .Set(HumanBodyBones.LeftUpperArm, pitch: -15f, roll: 54f)
                    .Set(HumanBodyBones.LeftLowerArm, roll: -22f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -3f)
                    .Set(HumanBodyBones.Spine, roll: -2f)
                    .Set(HumanBodyBones.Chest, yaw: -4f, roll: -3f)
                    .Set(HumanBodyBones.Neck, pitch: 5f, yaw: -4f, roll: -4f)
                    .Set(HumanBodyBones.Head, pitch: 12f, yaw: -10f, roll: -8f)
                    .Set(HumanBodyBones.Hips, roll: -2f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: 2f)    // 카운터 roll — 골반 roll이 발을 옆으로 끌지 않게
                    .Set(HumanBodyBones.RightUpperLeg, roll: 2f)
                    .Hips(x: -0.005f, z: 0f))
                .Key(1.6f, p => p   // 홀드 — 아주 조금 더 기댄다(완전 정지보다 살아 보인다)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: -16f, roll: 53f)
                    .Set(HumanBodyBones.LeftLowerArm, roll: -25f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -3f)
                    .Set(HumanBodyBones.Spine, roll: -2f)
                    .Set(HumanBodyBones.Chest, yaw: -5f, roll: -3f)
                    .Set(HumanBodyBones.Neck, pitch: 5f, yaw: -4f, roll: -4f)
                    .Set(HumanBodyBones.Head, pitch: 13f, yaw: -11f, roll: -9f)
                    .Set(HumanBodyBones.Hips, roll: -2f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: 2f)
                    .Set(HumanBodyBones.RightUpperLeg, roll: 2f)
                    .Hips(x: -0.005f, z: 0f))
                .Key(2.1f, p => p   // 놓아주기 시작
                    .Set(HumanBodyBones.LeftUpperArm, pitch: -7f, roll: 58f)
                    .Set(HumanBodyBones.LeftLowerArm, roll: -8f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -1f)
                    .Set(HumanBodyBones.Chest, yaw: -2f, roll: -1f)
                    .Set(HumanBodyBones.Neck, pitch: 2f, yaw: -1f, roll: -1f)
                    .Set(HumanBodyBones.Head, pitch: 5f, yaw: -4f, roll: -3f)
                    .Hips(x: -0.002f, z: 0f))
                .Key(2.6f, p => { })
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.16f)
                .Lag(HumanBodyBones.LeftHand, 0.19f)
                .Noise(ampDeg: 0.5f, freq: 2.15f, seed: 402);

        /// <summary>
        /// 팔 흔들기 — 왼팔을 머리 높이까지 올리고(위팔 roll 62 → −40, 왼쪽은 줄수록 올림)
        /// 팔꿈치를 든 채 왼 아래팔을 −28° 기준 ±20°로 두 번 왕복시킨다.
        /// 실측: 왼 팔꿈치 (−0.334, 1.608, +0.001) — 어깨보다 0.20 m 높다. 왼 손목은 흔들림에 따라
        /// t=0.85초 (−0.325, 1.846, +0.019) ↔ t=1.25초 (−0.459, 1.812, +0.013)로 0.13 m 좌우로 훑는다.
        /// 옛 값은 위팔 roll 48(안식 62에서 14° 올림)이라 손목이 y 1.220 — 안식(0.940)과 머리(1.500)의
        /// 정확히 중간, 즉 허리 높이에서 흔들었다. touch/general/wave와 같은 실루엣을 내되 왼팔이고
        /// 조금 작다. touch/arm 클립이라 반드시 왼쪽으로 저작한다(오른팔 접촉 시 런타임 VrmBoneMirror가 미러링).
        /// 왕복은 리듬이라 극값 사이마다 영교차 키를 넣고, 고개 yaw는 절반 주기로 돌려 고개의 극값이
        /// 아래팔의 영교차 시각(0.65·1.45·2.25초)에 오게 어긋냈다 — 둘이 같은 순간에 멈추지 않는다.
        /// 팔을 훨씬 높이 드는 만큼 길이를 2.4 → 2.9초로 늘렸다(실측 259.9도/초 / 상한 420).
        /// </summary>
        static VrmaBuilder BuildArmWave()
        {
            const float up = -40f, low = -28f;   // 흔들기 기준 자세 — 팔꿈치가 어깨 위로 올라온다
            // 기준 자세와 몸통 홀드는 매 키에서 같다. 아래팔 roll과 고개 yaw만 박마다 바뀐다.
            VrmaBuilder Beat(VrmaBuilder b, float t, float fore, float headYaw) => b
                .Key(t, p => p
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 5f, roll: up)
                    .Set(HumanBodyBones.LeftLowerArm, roll: fore)
                    .Set(HumanBodyBones.LeftShoulder, roll: -6f)
                    .Set(HumanBodyBones.Chest, yaw: -3f, roll: -1f)
                    .Set(HumanBodyBones.Spine, roll: -1f)
                    .Set(HumanBodyBones.Neck, yaw: headYaw * 0.4f, roll: -3f)
                    .Set(HumanBodyBones.Head, pitch: 5f, yaw: headYaw, roll: -8f)
                    .Hips(x: -0.008f, z: 0f));

            var b0 = new VrmaBuilder("arm_wave", 2.9f).Key(0f, p => { });
            Beat(b0, 0.65f, low, 0f);          // 아래팔 영교차 / 고개 극값(위)
            Beat(b0, 0.85f, low - 20f, -3f);   // 아래팔 극값(올림)
            Beat(b0, 1.05f, low, -6f);         // 아래팔 영교차 / 고개 중간
            Beat(b0, 1.25f, low + 20f, -9f);   // 아래팔 극값(내림)
            Beat(b0, 1.45f, low, -12f);        // 아래팔 영교차 / 고개 극값(아래)
            Beat(b0, 1.65f, low - 20f, -9f);
            Beat(b0, 1.85f, low, -6f);
            Beat(b0, 2.05f, low + 20f, -3f);
            Beat(b0, 2.25f, low, 0f);
            return b0
                .Key(2.55f, p => p   // 팔을 내리기 시작
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 3f, roll: 18f)
                    .Set(HumanBodyBones.LeftLowerArm, roll: -14f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -2f)
                    .Set(HumanBodyBones.Chest, yaw: -1f)
                    .Set(HumanBodyBones.Head, pitch: 2f, roll: -3f))
                .Key(2.9f, p => { })
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.LeftLowerArm, 0.06f)
                .Lag(HumanBodyBones.Head, 0.12f)
                .Lag(HumanBodyBones.LeftHand, 0.15f)
                .Noise(ampDeg: 0.45f, freq: 2.35f, seed: 403);
        }

        /// <summary>
        /// 팔 보여주기 — 만진 왼팔을 몸 앞으로 돌려 팔꿈치를 접어 들어 보이고, 고개를 숙여 그 손을 내려다본다.
        ///
        /// 2026-08-20 재저작. 옛 값(위팔 roll 10→8·아래팔 roll 2→0)은 roll 0이 수평이고 아래팔 roll 0이
        /// 위팔과 정확히 일직선이라, 실측상 팔을 곧게 옆으로 뻗은 채 0.93초를 머무는 <b>사실상 T포즈</b>였다
        /// (RadDollV3_VRM 실측: 위팔 고도 −0.3°·팔꿈치 굽힘 0.4°, 이 모델의 바인드 T포즈 +0.3°/0.3°와 0.6°/0.1° 차이).
        ///
        /// 새 값의 실측(같은 모델·같은 런타임 경로, 홀드 t=1.35):
        ///   위팔 고도 −43°(수평 아래) · 팔꿈치 굽힘 40° · 손이 어깨보다 0.12 m 아래 · 몸 앞으로 0.20 m.
        /// 즉 옆으로 뻗은 직선 실루엣이 아니라, 팔이 아래·앞으로 내려가고 팔꿈치가 또렷이 접힌 자세다.
        /// yaw가 핵심이다 — yaw 0에서는 pitch가 팔을 앞뒤로 훑을 뿐이라 손이 몸 앞으로 오지 못한다(위 표 주석).
        /// 왼팔 기준 저작(오른쪽 접촉은 런타임 VrmBoneMirror가 뒤집는다).
        /// </summary>
        static VrmaBuilder BuildArmShow()
            => new VrmaBuilder("show_arm", 2.3f)
                .Key(0f, p => { })
                .Key(0.70f, p => p   // 팔을 앞으로 돌려 접어 든다
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 0f, yaw: 45f, roll: 48f)
                    .Set(HumanBodyBones.LeftLowerArm, roll: -40f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -6f)
                    .Set(HumanBodyBones.Spine, yaw: -3f)
                    .Set(HumanBodyBones.Chest, yaw: -7f, roll: -2f)
                    .Set(HumanBodyBones.Neck, pitch: 5f, yaw: -8f)
                    .Set(HumanBodyBones.Head, pitch: 12f, yaw: -20f, roll: -4f)
                    .Set(HumanBodyBones.Hips, yaw: -3f)
                    .Hips(x: -0.010f, z: 0f))
                .Key(1.35f, p => p   // 홀드 — 손을 조금 더 몸 앞으로 당기고 시선이 손끝까지 간다
                    .Set(HumanBodyBones.LeftUpperArm, pitch: -6f, yaw: 50f, roll: 48f)
                    .Set(HumanBodyBones.LeftLowerArm, roll: -44f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -6f)
                    .Set(HumanBodyBones.Spine, yaw: -3f)
                    .Set(HumanBodyBones.Chest, yaw: -8f, roll: -2f)
                    .Set(HumanBodyBones.Neck, pitch: 6f, yaw: -9f)
                    .Set(HumanBodyBones.Head, pitch: 14f, yaw: -22f, roll: -5f)
                    .Set(HumanBodyBones.Hips, yaw: -3f)
                    .Hips(x: -0.010f, z: 0f))
                .Key(1.85f, p => p   // 팔을 풀며 내리는 중 — 시선이 먼저 정면으로 돌아온다
                    .Set(HumanBodyBones.LeftUpperArm, pitch: -2f, yaw: 20f, roll: 55f)
                    .Set(HumanBodyBones.LeftLowerArm, roll: -14f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -2f)
                    .Set(HumanBodyBones.Chest, yaw: -3f)
                    .Set(HumanBodyBones.Neck, pitch: 2f, yaw: -3f)
                    .Set(HumanBodyBones.Head, pitch: 5f, yaw: -8f, roll: -2f)
                    .Set(HumanBodyBones.Hips, yaw: -1f)
                    .Hips(x: -0.004f, z: 0f))
                .Key(2.3f, p => { })
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.16f)
                .Lag(HumanBodyBones.LeftHand, 0.19f)
                .Noise(ampDeg: 0.5f, freq: 2.51f, seed: 404);

        // ──────────────────────────────────────────── touch/leg
        // 다리를 만졌을 때의 반응. 팔과 마찬가지로 좌우 공용이라 "왼다리를 만졌다" 기준으로 저작한다.
        // 다리 규약: LowerLeg pitch 양수 = 무릎 굽힘(step_back에서 확인), UpperLeg roll 음수 = 왼다리가
        // 바깥(−X)으로 벌어짐(팔과 같은 축 규약). 힙 상하 이동은 없으므로(HipsOffset.y 고정 0)
        // 주저앉기·발 들기가 아니라 무릎·골반 회전으로만 체중 이동을 읽힌다.

        /// <summary>
        /// 다리 접기 — 만진 왼 무릎을 굽혀 발을 뒤로 거두고(LowerLeg pitch 30), 허벅지는 조금 뒤로·밖으로.
        /// 체중은 골반이 오른쪽으로(+x, roll 양수) 옮겨 받고 척추·가슴이 반대로 기울어 균형을 잡는다.
        /// 머리는 그 다리를 내려다본다.
        /// </summary>
        static VrmaBuilder BuildLegKneeFold()
            => new VrmaBuilder("knee_fold", 2.2f)
                .Key(0f, p => { })
                .Key(0.6f, p => p
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 28f)
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -8f, roll: -6f)
                    .Set(HumanBodyBones.LeftFoot, pitch: 14f)
                    .Set(HumanBodyBones.RightUpperLeg, roll: -5f)   // 디딤발 카운터 roll — 골반 roll이 디딤발을 옆으로 끌지 않게
                    .Set(HumanBodyBones.Hips, yaw: -3f, roll: 5f)
                    .Set(HumanBodyBones.Spine, roll: -3f)
                    .Set(HumanBodyBones.Chest, yaw: 3f, roll: -4f)
                    .Set(HumanBodyBones.Neck, pitch: 6f, yaw: -4f)
                    .Set(HumanBodyBones.Head, pitch: 14f, yaw: -10f, roll: -3f)
                    .Hips(x: 0.008f, z: 0f))
                .Key(1.2f, p => p   // 홀드 — 아주 조금 더 접는다
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 30f)
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -9f, roll: -7f)
                    .Set(HumanBodyBones.LeftFoot, pitch: 15f)
                    .Set(HumanBodyBones.RightUpperLeg, roll: -5f)
                    .Set(HumanBodyBones.Hips, yaw: -3f, roll: 5f)
                    .Set(HumanBodyBones.Spine, roll: -3f)
                    .Set(HumanBodyBones.Chest, yaw: 3f, roll: -4f)
                    .Set(HumanBodyBones.Neck, pitch: 6f, yaw: -4f)
                    .Set(HumanBodyBones.Head, pitch: 15f, yaw: -11f, roll: -3f)
                    .Hips(x: 0.009f, z: 0f))
                .Key(1.7f, p => p   // 발을 다시 내려놓는 중
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 12f)
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -4f, roll: -3f)
                    .Set(HumanBodyBones.LeftFoot, pitch: 6f)
                    .Set(HumanBodyBones.RightUpperLeg, roll: -2f)
                    .Set(HumanBodyBones.Hips, yaw: -1f, roll: 2f)
                    .Set(HumanBodyBones.Spine, roll: -1f)
                    .Set(HumanBodyBones.Chest, yaw: 1f, roll: -1f)
                    .Set(HumanBodyBones.Neck, pitch: 2f, yaw: -1f)
                    .Set(HumanBodyBones.Head, pitch: 5f, yaw: -4f)
                    .Hips(x: 0.004f, z: 0f))
                .Key(2.2f, p => { })
                .Lag(HumanBodyBones.LeftFoot, 0.07f)
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.16f)
                .Noise(ampDeg: 0.5f, freq: 2.54f, seed: 405);

        /// <summary>
        /// 체중 옮기기 — 만진 왼다리에서 체중을 빼 골반을 오른쪽으로 1.2cm 밀고(Hips x 양수), 왼 허벅지는
        /// 바깥으로 벌린다. 상체는 반대(왼쪽, roll 음수)로 기울어 무게중심을 맞추고 머리도 같이 기운다.
        /// 디딤발(오른다리)에는 골반 roll의 카운터 roll을 줘 발이 옆으로 쓸리지 않게 한다
        /// (2026-08-28 제보: 지속 골반 오프셋 클립이 캐릭터를 옆으로 밀어냈다 — AllClips_DoNotParkSideways).
        /// </summary>
        static VrmaBuilder BuildLegWeightOff()
            => new VrmaBuilder("weight_off", 2.0f)
                .Key(0f, p => { })
                .Key(0.55f, p => p
                    .Set(HumanBodyBones.Hips, yaw: -2f, roll: 6f)
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -3f, roll: -7f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 6f)
                    .Set(HumanBodyBones.RightUpperLeg, roll: -6f)
                    .Set(HumanBodyBones.RightLowerLeg, pitch: 2f)
                    .Set(HumanBodyBones.Spine, roll: -5f)
                    .Set(HumanBodyBones.Chest, yaw: 2f, roll: -6f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -2f)
                    .Set(HumanBodyBones.Neck, yaw: -2f, roll: -3f)
                    .Set(HumanBodyBones.Head, pitch: 3f, yaw: -6f, roll: -7f)
                    .Hips(x: 0.012f, z: 0f))
                .Key(1.15f, p => p   // 홀드 — 조금 더 밀어낸다
                    .Set(HumanBodyBones.Hips, yaw: -2f, roll: 6f)
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -3f, roll: -8f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 7f)
                    .Set(HumanBodyBones.RightUpperLeg, roll: -6f)
                    .Set(HumanBodyBones.RightLowerLeg, pitch: 2f)
                    .Set(HumanBodyBones.Spine, roll: -5f)
                    .Set(HumanBodyBones.Chest, yaw: 2f, roll: -7f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -2f)
                    .Set(HumanBodyBones.Neck, yaw: -2f, roll: -3f)
                    .Set(HumanBodyBones.Head, pitch: 4f, yaw: -7f, roll: -8f)
                    .Hips(x: 0.013f, z: 0f))
                .Key(1.6f, p => p   // 체중을 되돌리는 중
                    .Set(HumanBodyBones.Hips, roll: 2f)
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -1f, roll: -3f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 2f)
                    .Set(HumanBodyBones.RightUpperLeg, roll: -2f)
                    .Set(HumanBodyBones.Spine, roll: -2f)
                    .Set(HumanBodyBones.Chest, roll: -2f)
                    .Set(HumanBodyBones.Neck, roll: -1f)
                    .Set(HumanBodyBones.Head, pitch: 1f, yaw: -2f, roll: -3f)
                    .Hips(x: 0.005f, z: 0f))
                .Key(2.0f, p => { })
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.17f)
                .Noise(ampDeg: 0.5f, freq: 2.76f, seed: 406);

        /// <summary>
        /// 다리 내려다보기 — 궁금해서 척추를 앞으로 굽혀(Spine pitch 22, 인사의 30보다 얕게) 왼다리 쪽을
        /// 본다. 골반은 균형을 위해 1cm 남짓 뒤로 빠지고 팔도 조금 앞으로 딸려온다. 0.65초 홀드 뒤 편다.
        /// </summary>
        static VrmaBuilder BuildLegLookDown()
            => new VrmaBuilder("look_down", 2.4f)
                .Key(0f, p => { })
                .Key(0.7f, p => p
                    .Set(HumanBodyBones.Spine, pitch: 20f, yaw: -4f)
                    .Set(HumanBodyBones.Chest, pitch: 10f, yaw: -3f)
                    .Set(HumanBodyBones.Neck, pitch: 5f, yaw: -3f)
                    .Set(HumanBodyBones.Head, pitch: 16f, yaw: -8f, roll: -3f)
                    .Set(HumanBodyBones.Hips, pitch: 4f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 6f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 6f)
                    .Hips(x: 0f, z: -0.012f))
                .Key(1.35f, p => p   // 홀드 — 조금 더 들여다본다
                    .Set(HumanBodyBones.Spine, pitch: 22f, yaw: -5f)
                    .Set(HumanBodyBones.Chest, pitch: 11f, yaw: -4f)
                    .Set(HumanBodyBones.Neck, pitch: 5f, yaw: -4f)
                    .Set(HumanBodyBones.Head, pitch: 18f, yaw: -10f, roll: -4f)
                    .Set(HumanBodyBones.Hips, pitch: 4f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 7f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 7f)
                    .Hips(x: 0f, z: -0.013f))
                .Key(1.9f, p => p   // 펴는 중
                    .Set(HumanBodyBones.Spine, pitch: 8f, yaw: -2f)
                    .Set(HumanBodyBones.Chest, pitch: 4f, yaw: -1f)
                    .Set(HumanBodyBones.Neck, pitch: 2f, yaw: -1f)
                    .Set(HumanBodyBones.Head, pitch: 6f, yaw: -3f, roll: -1f)
                    .Set(HumanBodyBones.Hips, pitch: 1f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 2f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 2f)
                    .Hips(x: 0f, z: -0.005f))
                .Key(2.4f, p => { })
                .Lag(HumanBodyBones.Chest, 0.09f)
                .Lag(HumanBodyBones.Neck, 0.13f)
                .Lag(HumanBodyBones.Head, 0.18f)
                .Noise(ampDeg: 0.5f, freq: 2.33f, seed: 407);

        // ──────────────────────────────────────────── touch/general (추가)
        // 부위를 특정하지 않은 접촉의 전신 반응 — 좌우 미러링 대상이 아니다.

        /// <summary>
        /// 끄덕임 — 알아들었다는 반응. 고개를 두 번 확실히 끄덕이고 첫 박에만 가슴이 조금 따라간다.
        /// 리듬이라 극값 사이마다 영교차 키가 필수다(극값만 찍으면 접선 가드가 0으로 만들어 매 반환점에서 멈춘다).
        /// </summary>
        static VrmaBuilder BuildGeneralNod()
            => new VrmaBuilder("nod", 1.6f)
                .Key(0f, p => { })
                .Key(0.28f, p => p   // 1타 — 숙임(pitch 양수 = 아래)
                    .Set(HumanBodyBones.Head, pitch: 16f)
                    .Set(HumanBodyBones.Neck, pitch: 6f)
                    .Set(HumanBodyBones.Chest, pitch: 4f)
                    .Set(HumanBodyBones.Spine, pitch: 2f))
                .Key(0.48f, p => p   // 영교차 — 고개만 0을 지나고 몸통 홀드는 유지
                    .Set(HumanBodyBones.Head, pitch: 0f)
                    .Set(HumanBodyBones.Neck, pitch: 0f)
                    .Set(HumanBodyBones.Chest, pitch: 4f)
                    .Set(HumanBodyBones.Spine, pitch: 2f))
                .Key(0.66f, p => p   // 되올림
                    .Set(HumanBodyBones.Head, pitch: -4f)
                    .Set(HumanBodyBones.Neck, pitch: -2f)
                    .Set(HumanBodyBones.Chest, pitch: 3f)
                    .Set(HumanBodyBones.Spine, pitch: 1.5f))
                .Key(0.84f, p => p   // 영교차
                    .Set(HumanBodyBones.Head, pitch: 0f)
                    .Set(HumanBodyBones.Neck, pitch: 0f)
                    .Set(HumanBodyBones.Chest, pitch: 2f)
                    .Set(HumanBodyBones.Spine, pitch: 1f))
                .Key(1.05f, p => p   // 2타 — 첫 박보다 얕게(반복이 기계적으로 보이지 않게)
                    .Set(HumanBodyBones.Head, pitch: 13f)
                    .Set(HumanBodyBones.Neck, pitch: 5f)
                    .Set(HumanBodyBones.Chest, pitch: 1.5f)
                    .Set(HumanBodyBones.Spine, pitch: 0.8f))
                .Key(1.24f, p => p   // 영교차
                    .Set(HumanBodyBones.Head, pitch: 0f)
                    .Set(HumanBodyBones.Neck, pitch: 0f)
                    .Set(HumanBodyBones.Chest, pitch: 1f)
                    .Set(HumanBodyBones.Spine, pitch: 0.5f))
                .Key(1.4f, p => p   // 되올림 후 정리 구간으로
                    .Set(HumanBodyBones.Head, pitch: -3f)
                    .Set(HumanBodyBones.Neck, pitch: -1f)
                    .Set(HumanBodyBones.Chest, pitch: 0.5f))
                .Key(1.6f, p => { })
                .Lag(HumanBodyBones.Chest, 0.07f)
                .Lag(HumanBodyBones.Neck, 0.10f)
                .Lag(HumanBodyBones.Head, 0.14f)
                .Noise(ampDeg: 0.45f, freq: 3.45f, seed: 408);

        /// <summary>
        /// 갸웃 — 궁금할 때. 고개가 한쪽(오른쪽, roll 양수)으로 20° 기울며 yaw도 조금 따라 돌고,
        /// 가슴이 살짝 동조한다. 0.65초 홀드 뒤 되돌아온다. think_tilt와 달리 짧은 단발 반응이다.
        /// </summary>
        static VrmaBuilder BuildGeneralHeadTilt()
            => new VrmaBuilder("head_tilt", 2.0f)
                .Key(0f, p => { })
                .Key(0.65f, p => p
                    .Set(HumanBodyBones.Head, pitch: -3f, yaw: 8f, roll: 18f)
                    .Set(HumanBodyBones.Neck, pitch: -1f, yaw: 4f, roll: 8f)
                    .Set(HumanBodyBones.Chest, yaw: 4f, roll: 3f)
                    .Set(HumanBodyBones.Spine, roll: 2f)
                    .Set(HumanBodyBones.Hips, roll: 1f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: -1f)    // 카운터 roll — 골반 roll이 발을 옆으로 끌지 않게
                    .Set(HumanBodyBones.RightUpperLeg, roll: -1f)
                    .Hips(x: 0.004f, z: 0f))
                .Key(1.3f, p => p   // 홀드 — 조금 더 갸웃
                    .Set(HumanBodyBones.Head, pitch: -4f, yaw: 9f, roll: 20f)
                    .Set(HumanBodyBones.Neck, pitch: -1f, yaw: 4f, roll: 9f)
                    .Set(HumanBodyBones.Chest, yaw: 4f, roll: 4f)
                    .Set(HumanBodyBones.Spine, roll: 2f)
                    .Set(HumanBodyBones.Hips, roll: 1f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: -1f)
                    .Set(HumanBodyBones.RightUpperLeg, roll: -1f)
                    .Hips(x: 0.004f, z: 0f))
                .Key(1.65f, p => p   // 반쯤 돌아옴
                    .Set(HumanBodyBones.Head, pitch: -1f, yaw: 3f, roll: 7f)
                    .Set(HumanBodyBones.Neck, yaw: 1f, roll: 3f)
                    .Set(HumanBodyBones.Chest, yaw: 1f, roll: 1f)
                    .Hips(x: 0.002f, z: 0f))
                .Key(2.0f, p => { })
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.17f)
                .Noise(ampDeg: 0.5f, freq: 2.76f, seed: 409);

        // ──────────────────────────────────────────── touch/chest·touch/lower
        // 민감 부위 접촉 반응(스펙 2026-08-28 §4). 단계 접두사(s0/s1/s2)로 강도를 나눈다 —
        // s0 가림/움찔, s1 물러남/움츠림, s2 화내며 쳐냄/구름. SensitiveClips_HandsLandOnGuardedRegions가
        // s0 두 클립의 홀드 손 위치(t=1.0s)를 강제한다.

        /// <summary>가슴 가림+움찔(0단계) — 자기 포옹 팔(HugL/HugR)로 가슴을 가리고 몸을 움츠리며 반쯤 돌아선다.</summary>
        static VrmaBuilder BuildChestCoverFlinch()
            => new VrmaBuilder("s0_cover_flinch", 2.2f)
                .Key(0f, p => { })
                .Key(0.35f, p => Arms(p, HugL, HugR, 0.6f)     // 팔이 급히 올라온다
                    .Set(HumanBodyBones.Spine, pitch: 6f)
                    .Set(HumanBodyBones.Chest, pitch: 5f, yaw: -6f)
                    .Set(HumanBodyBones.Head, pitch: 8f, yaw: -8f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -5f)
                    .Set(HumanBodyBones.RightShoulder, roll: 5f))
                .Key(1.0f, p => Arms(p, HugL, HugR, 1f)        // 가림 완성 — 홀드
                    .Set(HumanBodyBones.Spine, pitch: 8f)
                    .Set(HumanBodyBones.Chest, pitch: 6f, yaw: -10f)
                    .Set(HumanBodyBones.Neck, pitch: 4f, yaw: -4f)
                    .Set(HumanBodyBones.Head, pitch: 10f, yaw: -12f, roll: 4f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -6f)
                    .Set(HumanBodyBones.RightShoulder, roll: 6f)
                    .Set(HumanBodyBones.Hips, yaw: -4f))
                .Key(1.5f, p => Arms(p, HugL, HugR, 1f)        // 미세 유지 — 완전 정지 방지
                    .Set(HumanBodyBones.Spine, pitch: 8f)
                    .Set(HumanBodyBones.Chest, pitch: 6f, yaw: -11f)
                    .Set(HumanBodyBones.Neck, pitch: 4f, yaw: -4f)
                    .Set(HumanBodyBones.Head, pitch: 11f, yaw: -13f, roll: 5f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -6f)
                    .Set(HumanBodyBones.RightShoulder, roll: 6f)
                    .Set(HumanBodyBones.Hips, yaw: -4f))
                .Key(2.2f, p => { })
                .Lag(HumanBodyBones.LeftLowerArm, 0.05f).Lag(HumanBodyBones.RightLowerArm, 0.05f)
                .Lag(HumanBodyBones.Chest, 0.08f).Lag(HumanBodyBones.Neck, 0.12f).Lag(HumanBodyBones.Head, 0.15f)
                .Lag(HumanBodyBones.LeftHand, 0.18f).Lag(HumanBodyBones.RightHand, 0.18f)
                .Noise(ampDeg: 0.5f, freq: 2.3f, seed: 801);

        /// <summary>가린 채 움츠러들며 물러남(1단계) — cover와 같은 팔, 몸이 더 접히고 반 발 뒤로(z 음수 = 뒤).</summary>
        static VrmaBuilder BuildChestShrinkBack()
            => new VrmaBuilder("s1_shrink_back", 2.4f)
                .Key(0f, p => { })
                .Key(0.4f, p => Arms(p, HugL, HugR, 0.7f)
                    .Set(HumanBodyBones.Spine, pitch: 10f)
                    .Set(HumanBodyBones.Chest, pitch: 8f)
                    .Set(HumanBodyBones.Head, pitch: 12f, yaw: -6f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -8f)
                    .Set(HumanBodyBones.RightShoulder, roll: 8f)
                    .Hips(x: 0f, z: -0.02f))
                .Key(1.1f, p => Arms(p, HugL, HugR, 1.01f)     // 꽉 안음 + 뒤로 물러남 홀드
                    .Set(HumanBodyBones.Spine, pitch: 13f)
                    .Set(HumanBodyBones.Chest, pitch: 9f, yaw: -8f)
                    .Set(HumanBodyBones.Neck, pitch: 5f)
                    .Set(HumanBodyBones.Head, pitch: 14f, yaw: -10f, roll: -4f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -9f)
                    .Set(HumanBodyBones.RightShoulder, roll: 9f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 8f)
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -4f)
                    .Hips(x: 0f, z: -0.035f))
                .Key(1.7f, p => Arms(p, HugL, HugR, 1f)
                    .Set(HumanBodyBones.Spine, pitch: 12f)
                    .Set(HumanBodyBones.Chest, pitch: 9f, yaw: -7f)
                    .Set(HumanBodyBones.Neck, pitch: 5f)
                    .Set(HumanBodyBones.Head, pitch: 13f, yaw: -9f, roll: -3f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -8f)
                    .Set(HumanBodyBones.RightShoulder, roll: 8f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 6f)
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -3f)
                    .Hips(x: 0f, z: -0.028f))
                .Key(2.4f, p => { })
                .Lag(HumanBodyBones.LeftLowerArm, 0.05f).Lag(HumanBodyBones.RightLowerArm, 0.05f)
                .Lag(HumanBodyBones.Chest, 0.08f).Lag(HumanBodyBones.Neck, 0.12f).Lag(HumanBodyBones.Head, 0.15f)
                .Noise(ampDeg: 0.5f, freq: 2.1f, seed: 802);

        /// <summary>화내며 쳐내기(2단계) — 오른팔이 바깥으로 홱 쓸고(쳐냄) 고개를 돌리며 발을 구른다. wave_off보다 크고 날카롭다.</summary>
        static VrmaBuilder BuildChestSwatAngry()
            => new VrmaBuilder("s2_swat_angry", 2.2f)
                .Key(0f, p => { })
                .Key(0.30f, p => p   // 예비 동작 — 팔을 안으로
                    .Set(HumanBodyBones.RightUpperArm, pitch: -10f, roll: -35f)
                    .Set(HumanBodyBones.RightLowerArm, roll: 40f)
                    .Set(HumanBodyBones.Chest, yaw: 6f)
                    .Set(HumanBodyBones.Head, pitch: 4f, yaw: 6f))
                .Key(0.62f, p => p   // 쳐냄 — 바깥으로 스윙(0.32s — 각속도 상한 고려해 0.25s 이상)
                    .Set(HumanBodyBones.RightUpperArm, pitch: -14f, roll: -55f)
                    .Set(HumanBodyBones.RightLowerArm, roll: 8f)
                    .Set(HumanBodyBones.RightShoulder, roll: 6f)
                    .Set(HumanBodyBones.Chest, yaw: -8f)
                    .Set(HumanBodyBones.Spine, yaw: -4f)
                    .Set(HumanBodyBones.Head, pitch: -4f, yaw: -14f, roll: 4f))
                .Key(1.05f, p => p   // 발 구름 + 노려봄
                    .Set(HumanBodyBones.RightUpperArm, pitch: -6f, roll: -50f)
                    .Set(HumanBodyBones.RightLowerArm, roll: 12f)
                    .Set(HumanBodyBones.Chest, yaw: -6f, pitch: -3f)
                    .Set(HumanBodyBones.Spine, yaw: -3f)
                    .Set(HumanBodyBones.Neck, pitch: -2f, yaw: -5f)
                    .Set(HumanBodyBones.Head, pitch: -6f, yaw: -12f, roll: 3f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 18f)
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -6f)
                    .Set(HumanBodyBones.LeftFoot, pitch: 9f))
                .Key(1.35f, p => p   // 쿵 — 무릎 복귀
                    .Set(HumanBodyBones.RightUpperArm, roll: -48f)
                    .Set(HumanBodyBones.Chest, yaw: -5f)
                    .Set(HumanBodyBones.Head, pitch: -3f, yaw: -10f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 2f)
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -1f))
                .Key(2.2f, p => { })
                .Lag(HumanBodyBones.RightLowerArm, 0.06f)
                .Lag(HumanBodyBones.Chest, 0.07f).Lag(HumanBodyBones.Neck, 0.10f).Lag(HumanBodyBones.Head, 0.14f)
                .Lag(HumanBodyBones.RightHand, 0.16f)
                .Noise(ampDeg: 0.5f, freq: 2.5f, seed: 803);

        /// <summary>아래 가림(0단계) — 두 손이 골반 앞 중앙으로 내려오고 무릎이 모이며 상체가 앞으로 숙는다.</summary>
        static VrmaBuilder BuildLowerHandsGuard()
            => new VrmaBuilder("s0_hands_guard", 2.2f)
                .Key(0f, p => { })
                .Key(0.35f, p => Arms(p, GuardL, GuardR, 0.6f)
                    .Set(HumanBodyBones.Spine, pitch: 8f)
                    .Set(HumanBodyBones.Head, pitch: 10f))
                .Key(1.0f, p => Arms(p, GuardL, GuardR, 1f)    // 가림 완성 — 무릎 안쪽으로
                    .Set(HumanBodyBones.Spine, pitch: 12f)
                    .Set(HumanBodyBones.Chest, pitch: 6f)
                    .Set(HumanBodyBones.Neck, pitch: 4f)
                    .Set(HumanBodyBones.Head, pitch: 12f, yaw: -6f, roll: 3f)
                    // 무릎 안쪽 모음은 UpperLeg roll로 표현하려 했으나(±6°) AllClips_DoNotParkSideways가
                    // 지속 발 좌우 이동 0.045/0.043m로 걸렸다(2026-08-28 튠 1회차) — roll 없이 무릎 굽힘(pitch)만으로 암시한다.
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 5f)
                    .Set(HumanBodyBones.RightLowerLeg, pitch: 5f))
                .Key(1.5f, p => Arms(p, GuardL, GuardR, 1.01f) // 홀드
                    .Set(HumanBodyBones.Spine, pitch: 13f)
                    .Set(HumanBodyBones.Chest, pitch: 6f)
                    .Set(HumanBodyBones.Neck, pitch: 4f)
                    .Set(HumanBodyBones.Head, pitch: 13f, yaw: -7f, roll: 3f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 5f)
                    .Set(HumanBodyBones.RightLowerLeg, pitch: 5f))
                .Key(2.2f, p => { })
                .Lag(HumanBodyBones.LeftLowerArm, 0.05f).Lag(HumanBodyBones.RightLowerArm, 0.05f)
                .Lag(HumanBodyBones.Chest, 0.08f).Lag(HumanBodyBones.Neck, 0.12f).Lag(HumanBodyBones.Head, 0.15f)
                .Lag(HumanBodyBones.LeftHand, 0.17f).Lag(HumanBodyBones.RightHand, 0.17f)
                .Noise(ampDeg: 0.5f, freq: 2.3f, seed: 804);

        /// <summary>주저앉듯 움츠림(1단계) — guard 자세에서 무릎을 굽혀 낮아지고(웅크림) 몸을 옆으로 뺀다.</summary>
        static VrmaBuilder BuildLowerCrouchShy()
            => new VrmaBuilder("s1_crouch_shy", 2.4f)
                .Key(0f, p => { })
                .Key(0.4f, p => Arms(p, GuardL, GuardR, 0.7f)
                    .Set(HumanBodyBones.Spine, pitch: 12f)
                    .Set(HumanBodyBones.Head, pitch: 12f, yaw: -8f))
                .Key(1.1f, p => Arms(p, GuardL, GuardR, 1f)    // 웅크림 최대 — 무릎 굽힘(힙 y는 못 내리므로 다리로만 암시)
                    .Set(HumanBodyBones.Spine, pitch: 16f)
                    .Set(HumanBodyBones.Chest, pitch: 8f, yaw: -6f)
                    .Set(HumanBodyBones.Neck, pitch: 5f)
                    .Set(HumanBodyBones.Head, pitch: 15f, yaw: -10f, roll: -4f)
                    // UpperLeg roll(±5°)도 hands_guard와 같은 이유로 뺐다 — 웅크림은 pitch(무릎 굽힘)만으로 암시한다.
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -14f)
                    .Set(HumanBodyBones.RightUpperLeg, pitch: -14f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 20f)
                    .Set(HumanBodyBones.RightLowerLeg, pitch: 20f)
                    .Set(HumanBodyBones.LeftFoot, pitch: 8f)
                    .Set(HumanBodyBones.RightFoot, pitch: 8f)
                    .Set(HumanBodyBones.Hips, yaw: -6f))
                .Key(1.8f, p => Arms(p, GuardL, GuardR, 1f)    // 조금 풀림
                    .Set(HumanBodyBones.Spine, pitch: 13f)
                    .Set(HumanBodyBones.Chest, pitch: 6f, yaw: -4f)
                    .Set(HumanBodyBones.Head, pitch: 12f, yaw: -8f, roll: -3f)
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -9f)
                    .Set(HumanBodyBones.RightUpperLeg, pitch: -9f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 13f)
                    .Set(HumanBodyBones.RightLowerLeg, pitch: 13f)
                    .Set(HumanBodyBones.Hips, yaw: -4f))
                .Key(2.4f, p => { })
                .Lag(HumanBodyBones.LeftLowerArm, 0.05f).Lag(HumanBodyBones.RightLowerArm, 0.05f)
                .Lag(HumanBodyBones.Chest, 0.08f).Lag(HumanBodyBones.Neck, 0.12f).Lag(HumanBodyBones.Head, 0.15f)
                .Noise(ampDeg: 0.5f, freq: 2.1f, seed: 805);

        /// <summary>발 구르며 화냄(2단계) — foot_stomp 계열이되 두 손을 허리로, 고개를 홱 돌린다.</summary>
        static VrmaBuilder BuildLowerStompAngry()
            => new VrmaBuilder("s2_stomp_angry", 2.4f)
                .Key(0f, p => { })
                .Key(0.35f, p => p   // 무릎 올림 + 고개 돌리기 시작
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -18f, roll: -3f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 30f)
                    .Set(HumanBodyBones.LeftFoot, pitch: 12f)
                    .Set(HumanBodyBones.Hips, roll: 3f)
                    .Set(HumanBodyBones.RightUpperLeg, roll: -3f)
                    .Set(HumanBodyBones.Chest, yaw: 5f)
                    .Set(HumanBodyBones.Head, pitch: 4f, yaw: 8f))
                .Key(0.63f, p => p   // 내리꽂음(0.28s)
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: 0f, roll: -1f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 2f)
                    .Set(HumanBodyBones.LeftFoot, pitch: 0f)
                    .Set(HumanBodyBones.Hips, roll: 1f)
                    .Set(HumanBodyBones.RightUpperLeg, roll: -1f)
                    .Set(HumanBodyBones.Chest, pitch: -4f, yaw: -6f)
                    .Set(HumanBodyBones.Neck, pitch: -2f)
                    .Set(HumanBodyBones.Head, pitch: -6f, yaw: -12f, roll: 3f))
                .Key(1.2f, p => p    // 허리 손 — 위팔을 뒤로 벌리고 팔꿈치 접음
                    .Set(HumanBodyBones.LeftUpperArm, pitch: -12f, roll: 48f)
                    .Set(HumanBodyBones.LeftLowerArm, roll: -70f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: -12f, roll: -48f)
                    .Set(HumanBodyBones.RightLowerArm, roll: 70f)
                    .Set(HumanBodyBones.Chest, pitch: -5f, yaw: -5f)
                    .Set(HumanBodyBones.Neck, pitch: -2f)
                    .Set(HumanBodyBones.Head, pitch: -7f, yaw: -10f, roll: 3f))
                .Key(1.8f, p => p    // 홀드 — 노려봄 유지
                    .Set(HumanBodyBones.LeftUpperArm, pitch: -12f, roll: 48f)
                    .Set(HumanBodyBones.LeftLowerArm, roll: -70f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: -12f, roll: -48f)
                    .Set(HumanBodyBones.RightLowerArm, roll: 70f)
                    .Set(HumanBodyBones.Chest, pitch: -4f, yaw: -5f)
                    .Set(HumanBodyBones.Head, pitch: -6f, yaw: -11f, roll: 3f))
                .Key(2.4f, p => { })
                .Lag(HumanBodyBones.LeftFoot, 0.06f)
                .Lag(HumanBodyBones.Chest, 0.07f).Lag(HumanBodyBones.Neck, 0.10f).Lag(HumanBodyBones.Head, 0.14f)
                .Lag(HumanBodyBones.LeftHand, 0.17f).Lag(HumanBodyBones.RightHand, 0.17f)
                .Noise(ampDeg: 0.5f, freq: 2.4f, seed: 806);

        // ──────────────────────────────────────────── react/happy·sad·angry
        // 감정이 바뀌는 순간 한 번만 재생되는 전환 반응(loading과 달리 루프가 아니다). 서버 응답마다
        // 나오는 셈이라 앱에서 가장 자주 보이는 클립들이므로, 짧고 또렷하되 질리지 않게 저작한다.
        // 미러링 대상이 아니라 좌우 비대칭도 허용된다.
        // 공통 제약: 힙은 수평만 움직인다(HipsOffset.y 고정 0) — 뛰거나 솟는 연출은 불가능하니
        // 높이 변화는 척추 신전·어깨 들기·무릎으로만 암시한다.

        /// <summary>
        /// 기쁨의 들썩임 — 위로 두 박. 척추를 펴고(pitch 음수 = 뒤로 젖힘) 양 어깨를 올리고 고개를 들며
        /// 팔이 조금 벌어진다. 박 사이에는 반대 방향으로 살짝 가라앉는 정착 구간을 두고, 그 사이마다
        /// 영교차 키(안식 자세 통과)를 넣는다 — 극값만 찍으면 접선 가드가 0으로 만들어 매 반환점에서 멈춘다.
        /// 2박은 1박보다 얕게 해 반복이 기계적으로 보이지 않게 한다.
        /// </summary>
        static VrmaBuilder BuildHappyBounce()
            => new VrmaBuilder("bounce_joy", 2.0f)
                .Key(0f, p => { })
                .Key(0.28f, p => p   // 1박 — 정점(펴짐)
                    .Set(HumanBodyBones.Spine, pitch: -7f)
                    .Set(HumanBodyBones.Chest, pitch: -5f)
                    .Set(HumanBodyBones.Neck, pitch: -4f)
                    .Set(HumanBodyBones.Head, pitch: -14f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -9f)
                    .Set(HumanBodyBones.RightShoulder, roll: 9f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: -5f, roll: 48f)   // 왼팔은 roll이 줄수록 올림
                    .Set(HumanBodyBones.RightUpperArm, pitch: -5f, roll: -48f)
                    .Set(HumanBodyBones.LeftLowerArm, roll: 4f)
                    .Set(HumanBodyBones.RightLowerArm, roll: -4f)
                    .Set(HumanBodyBones.Hips, pitch: -2f))
                .Key(0.50f, p => { })   // 영교차 — 안식 자세를 그대로 지나간다
                .Key(0.70f, p => p   // 정착 — 반대쪽으로 살짝 내려앉는다
                    .Set(HumanBodyBones.Spine, pitch: 3f)
                    .Set(HumanBodyBones.Chest, pitch: 2f)
                    .Set(HumanBodyBones.Neck, pitch: 1f)
                    .Set(HumanBodyBones.Head, pitch: 5f)
                    .Set(HumanBodyBones.LeftShoulder, roll: 3f)
                    .Set(HumanBodyBones.RightShoulder, roll: -3f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 2f, roll: 65f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 2f, roll: -65f)
                    .Set(HumanBodyBones.LeftLowerArm, roll: 14f)
                    .Set(HumanBodyBones.RightLowerArm, roll: -14f)
                    .Set(HumanBodyBones.Hips, pitch: 1f))
                .Key(0.92f, p => { })   // 영교차
                .Key(1.18f, p => p   // 2박 — 1박보다 얕게
                    .Set(HumanBodyBones.Spine, pitch: -6f)
                    .Set(HumanBodyBones.Chest, pitch: -4f)
                    .Set(HumanBodyBones.Neck, pitch: -3f)
                    .Set(HumanBodyBones.Head, pitch: -11f, roll: 2f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -8f)
                    .Set(HumanBodyBones.RightShoulder, roll: 8f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: -4f, roll: 50f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: -4f, roll: -50f)
                    .Set(HumanBodyBones.LeftLowerArm, roll: 5f)
                    .Set(HumanBodyBones.RightLowerArm, roll: -5f)
                    .Set(HumanBodyBones.Hips, pitch: -2f))
                .Key(1.42f, p => { })   // 영교차
                .Key(1.62f, p => p   // 마지막 잔여 정착 — 여기서부터 안식 자세로 잦아든다
                    .Set(HumanBodyBones.Spine, pitch: 2f)
                    .Set(HumanBodyBones.Chest, pitch: 1.5f)
                    .Set(HumanBodyBones.Head, pitch: 3f)
                    .Set(HumanBodyBones.LeftShoulder, roll: 2f)
                    .Set(HumanBodyBones.RightShoulder, roll: -2f)
                    .Set(HumanBodyBones.LeftUpperArm, roll: 64f)
                    .Set(HumanBodyBones.RightUpperArm, roll: -64f))
                .Key(2.0f, p => { })
                .Lag(HumanBodyBones.Chest, 0.07f)
                .Lag(HumanBodyBones.Neck, 0.11f)
                .Lag(HumanBodyBones.Head, 0.15f)
                .Lag(HumanBodyBones.LeftHand, 0.18f)
                .Lag(HumanBodyBones.RightHand, 0.18f)
                .Noise(ampDeg: 0.5f, freq: 2.75f, seed: 501);

        /// <summary>
        /// 두 손 모으기 — 흐뭇할 때. 양 위팔이 앞으로 스윙(yaw ±143°)하고 아래팔이 강하게 접혀
        /// 두 손이 가슴 앞 중앙에서 만난다.
        /// 실측 t=1.65초: 왼 손목 (−0.048, 1.231, +0.188), 오른 손목 (+0.054, 1.233, +0.190) —
        /// 간격 0.102 m, 가슴 표면(z ≈ +0.10) 앞 9 cm. 좌우를 완전히 겹치지 않게 0.10 m 띄웠다.
        /// 옛 값은 (±0.59, 1.34, −0.02)로 1.19 m 벌어진 채 몸보다 뒤에 있었다 — roll·pitch만으로는
        /// 손의 좌우 성분이 roll 하나로 정해져 아무리 접어도 가운데로 모을 수 없다.
        /// 0.6초 홀드 뒤 풀린다. 아래팔에 0.06초 지연을 줘 손이 팔을 뒤따라 모인다.
        /// </summary>
        static VrmaBuilder BuildHappyHandsTogether()
            => new VrmaBuilder("hands_together", 2.6f)
                .Key(0f, p => { })
                .Key(0.60f, p => Arms(p, TogetherL, TogetherR, 0.5f)   // 모으는 중
                    .Set(HumanBodyBones.Chest, pitch: 2f)
                    .Set(HumanBodyBones.Head, pitch: 2f, roll: 5f))
                .Key(1.05f, p => Arms(p, TogetherL, TogetherR, 1f)     // 손이 만난다
                    .Set(HumanBodyBones.Spine, pitch: 2f)
                    .Set(HumanBodyBones.Chest, pitch: 5f)
                    .Set(HumanBodyBones.Neck, pitch: 2f, roll: 4f)
                    .Set(HumanBodyBones.Head, pitch: 7f, yaw: 3f, roll: 11f))
                .Key(1.65f, p => Arms(p, TogetherL, TogetherR, 1f)     // 홀드 — 고개만 조금 더 기운다
                    .Set(HumanBodyBones.Spine, pitch: 2f)
                    .Set(HumanBodyBones.Chest, pitch: 6f)
                    .Set(HumanBodyBones.Neck, pitch: 2f, roll: 4f)
                    .Set(HumanBodyBones.Head, pitch: 9f, yaw: 4f, roll: 13f))
                .Key(2.15f, p => Arms(p, TogetherL, TogetherR, 0.45f)  // 푸는 중
                    .Set(HumanBodyBones.Chest, pitch: 2f)
                    .Set(HumanBodyBones.Head, pitch: 3f, yaw: 1f, roll: 5f))
                .Key(2.6f, p => { })
                .Lag(HumanBodyBones.LeftLowerArm, 0.06f)
                .Lag(HumanBodyBones.RightLowerArm, 0.06f)
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.16f)
                .Lag(HumanBodyBones.LeftHand, 0.19f)
                .Lag(HumanBodyBones.RightHand, 0.19f)
                .Noise(ampDeg: 0.5f, freq: 2.32f, seed: 502);

        /// <summary>
        /// 고개 떨구기 — 실망. 0.3초에 머리·가슴이 앞으로 무너지고(척추도 조금 굽는다) 어깨가 안으로
        /// 말리며 팔이 몸쪽·앞으로 붙는다. 떨어질 때가 빠르고 올라올 때가 느린 비대칭 아크다 —
        /// 0.6초에 무게가 도착해 아주 조금 더 가라앉은 뒤, 남은 1.6초에 걸쳐 천천히 든다.
        /// </summary>
        static VrmaBuilder BuildSadHeadDrop()
            => new VrmaBuilder("head_drop", 2.2f)
                .Key(0f, p => { })
                .Key(0.30f, p => p   // 무너짐 — 빠른 구간
                    .Set(HumanBodyBones.Head, pitch: 22f, yaw: -3f, roll: 2f)
                    .Set(HumanBodyBones.Neck, pitch: 9f)
                    .Set(HumanBodyBones.Chest, pitch: 13f, yaw: -2f)
                    .Set(HumanBodyBones.Spine, pitch: 8f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -5f)   // 어깨가 말려 올라온다
                    .Set(HumanBodyBones.RightShoulder, roll: 5f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 7f, roll: 65f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 7f, roll: -65f)
                    .Set(HumanBodyBones.Hips, pitch: 3f)
                    .Hips(x: 0f, z: -0.010f))
                .Key(0.60f, p => p   // 무게가 도착 — 아주 조금 더 가라앉는다(이즈아웃)
                    .Set(HumanBodyBones.Head, pitch: 24f, yaw: -4f, roll: 2f)
                    .Set(HumanBodyBones.Neck, pitch: 10f)
                    .Set(HumanBodyBones.Chest, pitch: 14f, yaw: -2f)
                    .Set(HumanBodyBones.Spine, pitch: 9f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -6f)
                    .Set(HumanBodyBones.RightShoulder, roll: 6f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 8f, roll: 66f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 8f, roll: -66f)
                    .Set(HumanBodyBones.Hips, pitch: 3f)
                    .Hips(x: 0f, z: -0.012f))
                .Key(1.25f, p => p   // 느린 회복 시작 — 아직 대부분 숙인 채
                    .Set(HumanBodyBones.Head, pitch: 17f, yaw: -3f, roll: 1f)
                    .Set(HumanBodyBones.Neck, pitch: 7f)
                    .Set(HumanBodyBones.Chest, pitch: 10f, yaw: -1f)
                    .Set(HumanBodyBones.Spine, pitch: 6f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -4f)
                    .Set(HumanBodyBones.RightShoulder, roll: 4f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 5f, roll: 65f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 5f, roll: -65f)
                    .Set(HumanBodyBones.Hips, pitch: 2f)
                    .Hips(x: 0f, z: -0.008f))
                .Key(1.80f, p => p   // 절반쯤 올라옴
                    .Set(HumanBodyBones.Head, pitch: 7f, yaw: -1f)
                    .Set(HumanBodyBones.Neck, pitch: 3f)
                    .Set(HumanBodyBones.Chest, pitch: 4f)
                    .Set(HumanBodyBones.Spine, pitch: 2f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -2f)
                    .Set(HumanBodyBones.RightShoulder, roll: 2f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 2f, roll: 63f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 2f, roll: -63f)
                    .Set(HumanBodyBones.Hips, pitch: 1f)
                    .Hips(x: 0f, z: -0.003f))
                .Key(2.2f, p => { })
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.17f)
                .Lag(HumanBodyBones.LeftHand, 0.19f)
                .Lag(HumanBodyBones.RightHand, 0.19f)
                .Noise(ampDeg: 0.5f, freq: 2.51f, seed: 503);

        /// <summary>
        /// 어깨 처짐 — 풀이 죽음. 전부 느리고 작다(최대 각속도가 카탈로그에서 가장 낮은 축에 든다).
        /// 양 어깨가 내려가고(왼 roll 양수 = 내림) 척추가 조금 앞으로 굽으며, 고개는 숙이면서
        /// 몇 도쯤 옆으로 돌아간다. 날카로운 구간이 없어야 "무겁다"로 읽힌다.
        /// </summary>
        static VrmaBuilder BuildSadShouldersSag()
            => new VrmaBuilder("shoulders_sag", 2.6f)
                .Key(0f, p => { })
                .Key(0.90f, p => p
                    .Set(HumanBodyBones.LeftShoulder, roll: 7f)     // 왼쪽은 roll 양수가 내림
                    .Set(HumanBodyBones.RightShoulder, roll: -7f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 3f, roll: 64f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 3f, roll: -64f)
                    .Set(HumanBodyBones.Spine, pitch: 6f)
                    .Set(HumanBodyBones.Chest, pitch: 5f, yaw: -2f)
                    .Set(HumanBodyBones.Neck, pitch: 4f, yaw: -3f)
                    .Set(HumanBodyBones.Head, pitch: 11f, yaw: -7f, roll: -2f)
                    .Set(HumanBodyBones.Hips, pitch: 2f)
                    .Hips(x: 0f, z: -0.008f))
                .Key(1.75f, p => p   // 홀드 — 조금 더 무겁게 내려앉는다
                    .Set(HumanBodyBones.LeftShoulder, roll: 8f)
                    .Set(HumanBodyBones.RightShoulder, roll: -8f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 4f, roll: 65f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 4f, roll: -65f)
                    .Set(HumanBodyBones.Spine, pitch: 7f)
                    .Set(HumanBodyBones.Chest, pitch: 6f, yaw: -3f)
                    .Set(HumanBodyBones.Neck, pitch: 4f, yaw: -4f)
                    .Set(HumanBodyBones.Head, pitch: 13f, yaw: -9f, roll: -3f)
                    .Set(HumanBodyBones.Hips, pitch: 2f)
                    .Hips(x: 0f, z: -0.010f))
                .Key(2.20f, p => p   // 아주 천천히 들기 시작
                    .Set(HumanBodyBones.LeftShoulder, roll: 4f)
                    .Set(HumanBodyBones.RightShoulder, roll: -4f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 2f, roll: 63f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 2f, roll: -63f)
                    .Set(HumanBodyBones.Spine, pitch: 3f)
                    .Set(HumanBodyBones.Chest, pitch: 3f, yaw: -1f)
                    .Set(HumanBodyBones.Neck, pitch: 2f, yaw: -2f)
                    .Set(HumanBodyBones.Head, pitch: 6f, yaw: -4f, roll: -1f)
                    .Set(HumanBodyBones.Hips, pitch: 1f)
                    .Hips(x: 0f, z: -0.004f))
                .Key(2.6f, p => { })
                .Lag(HumanBodyBones.Chest, 0.09f)
                .Lag(HumanBodyBones.Neck, 0.13f)
                .Lag(HumanBodyBones.Head, 0.18f)
                .Lag(HumanBodyBones.LeftHand, 0.20f)
                .Lag(HumanBodyBones.RightHand, 0.20f)
                .Noise(ampDeg: 0.45f, freq: 2.14f, seed: 504);

        /// <summary>
        /// 팔짱 — 못마땅함. 양 위팔이 앞으로 스윙(yaw ±155°)하고 아래팔이 강하게 접혀
        /// 두 손목이 반대쪽으로 넘어가고 두 아래팔이 가슴 아래에서 겹친다.
        /// 실측 t=1.75초: 왼 손목 (+0.045, 1.250, +0.157), 오른 손목 (−0.040, 1.194, +0.137);
        /// 왼 팔꿈치 (−0.171, 1.184, +0.075), 오른 팔꿈치 (+0.198, 1.188, +0.105).
        /// 왼팔이 5 cm 위·2 cm 앞이라 두 아래팔이 서로 뚫지 않는다(왼팔이 앞).
        /// 옛 값은 (+0.43, 1.56, +0.09)/(−0.50, 1.51, −0.06) — 어깨보다 위, 몸 바깥에서 겹치지도 않았다.
        /// 팔꿈치는 이 골격의 아래팔 길이(0.24 m)만큼만 뻗으므로 손목이 닿는 한계가 중앙선을 조금 넘는
        /// 지점이다. "반대쪽 팔꿈치까지" 가지는 못한다 — 실제로 가는 곳을 그대로 적어 둔다.
        /// 턱은 들리고(Head pitch 음수) 고개·가슴이 옆으로 돌아간다. 0.7초 홀드 뒤 팔부터 풀린다.
        /// 크게 도는 만큼 길이를 2.4 → 2.6초로 늘렸다(실측 231.5도/초 / 상한 420).
        /// </summary>
        static VrmaBuilder BuildAngryArmsCross()
            => new VrmaBuilder("arms_cross", 2.6f)
                .Key(0f, p => { })
                .Key(0.55f, p => Arms(p, CrossL, CrossR, 0.5f)    // 위팔이 먼저 들어오고 아래팔은 접히기 시작
                    .Set(HumanBodyBones.Chest, yaw: -2f)
                    .Set(HumanBodyBones.Head, pitch: -3f, yaw: -6f))
                .Key(1.05f, p => Arms(p, CrossL, CrossR, 1f)      // 팔짱 완성
                    .Set(HumanBodyBones.Spine, pitch: -2f, yaw: -3f)
                    .Set(HumanBodyBones.Chest, pitch: -4f, yaw: -6f)
                    .Set(HumanBodyBones.Neck, pitch: -3f, yaw: -6f)
                    .Set(HumanBodyBones.Head, pitch: -8f, yaw: -15f, roll: 4f)
                    .Set(HumanBodyBones.Hips, roll: 2f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: -2f)    // 카운터 roll — 골반 roll이 발을 옆으로 끌지 않게
                    .Set(HumanBodyBones.RightUpperLeg, roll: -2f)
                    .Hips(x: 0.005f, z: 0f))
                .Key(1.75f, p => Arms(p, CrossL, CrossR, 1.01f)   // 홀드 — 아주 조금 더 조인다
                    .Set(HumanBodyBones.Spine, pitch: -2f, yaw: -3f)
                    .Set(HumanBodyBones.Chest, pitch: -5f, yaw: -7f)
                    .Set(HumanBodyBones.Neck, pitch: -3f, yaw: -7f)
                    .Set(HumanBodyBones.Head, pitch: -9f, yaw: -17f, roll: 5f)
                    .Set(HumanBodyBones.Hips, roll: 2f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: -2f)
                    .Set(HumanBodyBones.RightUpperLeg, roll: -2f)
                    .Hips(x: 0.005f, z: 0f))
                .Key(2.25f, p => Arms(p, CrossL, CrossR, 0.45f)   // 팔부터 푼다 — 시선은 아직 돌아간 채
                    .Set(HumanBodyBones.Chest, pitch: -2f, yaw: -3f)
                    .Set(HumanBodyBones.Neck, yaw: -3f)
                    .Set(HumanBodyBones.Head, pitch: -4f, yaw: -7f, roll: 2f)
                    .Hips(x: 0.002f, z: 0f))
                .Key(2.6f, p => { })
                .Lag(HumanBodyBones.LeftLowerArm, 0.07f)
                .Lag(HumanBodyBones.RightLowerArm, 0.07f)
                .Lag(HumanBodyBones.Chest, 0.08f)
                .Lag(HumanBodyBones.Neck, 0.12f)
                .Lag(HumanBodyBones.Head, 0.16f)
                .Lag(HumanBodyBones.LeftHand, 0.19f)
                .Lag(HumanBodyBones.RightHand, 0.19f)
                .Noise(ampDeg: 0.5f, freq: 2.32f, seed: 505);

        /// <summary>
        /// 발 구르기 — 짜증. 왼 무릎을 접어 올렸다가(LowerLeg pitch 34) 0.28초에 걸쳐 내리꽂는다.
        /// 힙은 위로 못 움직이므로(HipsOffset.y 고정 0) "충격"은 무릎의 복귀 + 접지 직후 가슴·머리의
        /// 짧은 젖힘 + 골반 roll 반전으로만 판다. 체중은 들 때 오른쪽(Hips x 양수)으로 갔다가
        /// 구르는 순간 왼쪽으로 넘어온다.
        /// </summary>
        static VrmaBuilder BuildAngryFootStomp()
            => new VrmaBuilder("foot_stomp", 1.8f)
                .Key(0f, p => { })
                .Key(0.32f, p => p   // 무릎 들기 — 체중은 오른다리로
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: 14f, roll: -3f)   // 골반 roll 카운터 — 발 고정
                    .Set(HumanBodyBones.RightUpperLeg, roll: -3f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 34f)
                    .Set(HumanBodyBones.LeftFoot, pitch: 10f)
                    .Set(HumanBodyBones.Hips, yaw: -2f, roll: 3f)
                    .Set(HumanBodyBones.Spine, roll: -3f)
                    .Set(HumanBodyBones.Chest, yaw: 2f, roll: -4f)
                    .Set(HumanBodyBones.Neck, pitch: -2f)
                    .Set(HumanBodyBones.Head, pitch: -5f, roll: -3f)
                    .Hips(x: 0.009f, z: 0f))
                .Key(0.58f, p => p   // 접지 — 무릎이 펴지고 골반 roll이 뒤집힌다
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -2f, roll: 2f)   // 골반 roll 카운터 — 발 고정
                    .Set(HumanBodyBones.RightUpperLeg, roll: 2f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 4f)
                    .Set(HumanBodyBones.LeftFoot, pitch: 0f)
                    .Set(HumanBodyBones.Hips, pitch: 2f, yaw: 0f, roll: -2f)
                    .Set(HumanBodyBones.Spine, pitch: 3f, roll: 1f)
                    .Set(HumanBodyBones.Chest, pitch: 4f, roll: 2f)
                    .Set(HumanBodyBones.Neck, pitch: 1f)
                    .Set(HumanBodyBones.Head, pitch: 2f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -4f)
                    .Set(HumanBodyBones.RightShoulder, roll: 4f)
                    .Hips(x: -0.0036f, z: 0f))
                .Key(0.74f, p => p   // 충격 흡수 — 가슴이 눌리고 고개가 짧게 떨어진다
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -1f, roll: 2f)   // 골반 roll 카운터 — 발 고정
                    .Set(HumanBodyBones.RightUpperLeg, roll: 2f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 8f)
                    .Set(HumanBodyBones.LeftFoot, pitch: 2f)
                    .Set(HumanBodyBones.Hips, pitch: 3f, roll: -2f)
                    .Set(HumanBodyBones.Spine, pitch: 4f)
                    .Set(HumanBodyBones.Chest, pitch: 7f)
                    .Set(HumanBodyBones.Neck, pitch: 4f)
                    .Set(HumanBodyBones.Head, pitch: 14f, yaw: 2f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -6f)
                    .Set(HumanBodyBones.RightShoulder, roll: 6f)
                    .Hips(x: -0.0048f, z: 0f))
                .Key(1.10f, p => p   // 되튐 — 중립을 조금 지나친다
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 3f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: -1f)   // 골반 roll 카운터 — 발 고정
                    .Set(HumanBodyBones.RightUpperLeg, roll: -1f)
                    .Set(HumanBodyBones.Hips, pitch: -1f, roll: 1f)
                    .Set(HumanBodyBones.Spine, pitch: -1f)
                    .Set(HumanBodyBones.Chest, pitch: -2f)
                    .Set(HumanBodyBones.Neck, pitch: -1f)
                    .Set(HumanBodyBones.Head, pitch: -4f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -2f)
                    .Set(HumanBodyBones.RightShoulder, roll: 2f)
                    .Hips(x: -0.0024f, z: 0f))
                .Key(1.45f, p => p   // 잔여
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 1f)
                    .Set(HumanBodyBones.Chest, pitch: 1f)
                    .Set(HumanBodyBones.Head, pitch: 1f)
                    .Hips(x: -0.0006f, z: 0f))
                .Key(1.8f, p => { })
                .Lag(HumanBodyBones.LeftFoot, 0.06f)
                .Lag(HumanBodyBones.Chest, 0.07f)
                .Lag(HumanBodyBones.Neck, 0.10f)
                .Lag(HumanBodyBones.Head, 0.12f)
                .Lag(HumanBodyBones.LeftHand, 0.16f)
                .Lag(HumanBodyBones.RightHand, 0.16f)
                .Noise(ampDeg: 0.5f, freq: 3.06f, seed: 506);
    }
}
