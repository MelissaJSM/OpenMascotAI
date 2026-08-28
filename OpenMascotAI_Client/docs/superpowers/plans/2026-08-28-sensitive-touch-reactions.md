# 민감 부위 터치 반응 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 3D(VRM)·Live2D 캐릭터의 가슴·아래 부위 클릭 시 단계적(창피→가림→화냄) 전용 반응(모션+표정)을 추가한다.

**Architecture:** 기존 터치 파이프라인(파츠 ID → 그룹 → 버킷 → 클립)을 그대로 확장한다. `VrmBoneGroups`에 Chest/LowerBody 그룹·콜라이더·우선순위를 추가하고, 순수 상태기계 `TouchEscalation`이 단계를 결정하며, `EmotialController.PlayTouch`가 단계별 클립(파일명 `s0_/s1_/s2_` 접두사)과 표정 오버라이드를 적용한다. Live2D는 매핑 폴백으로 `CubismMotionDriver`의 절차 반응(파라미터 감쇠 진동+홍조)을 쓴다.

**Tech Stack:** Unity 6.3(6000.3.5f2), NUnit EditMode, UniVRM10, Live2D Cubism SDK. 스펙: `docs/superpowers/specs/2026-08-28-sensitive-touch-reactions-design.md`

**검증 명령(공통):**
```powershell
# 에디터가 닫혀 있어야 한다. <FILTER>를 픽스처/테스트 이름으로 바꿔 실행.
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client" -runTests -testPlatform EditMode -testFilter "<FILTER>" -testResults "<scratch>\r.xml" -logFile "<scratch>\r.log"
# exit 0 = 전부 통과, 2 = 실패 있음. 결과는 r.xml의 //test-case[@result] 파싱.
```

**파일 지도:**
- 수정: `Assets/Scripts/OpenMascotAI/Characters/Vrm/VrmBoneGroups.cs` (토큰·폴더·우선순위·콜라이더)
- 수정: `Assets/Scripts/OpenMascotAI/Characters/Vrm/VrmHitColliders.cs` (UpperChest 폴백)
- 수정: `Assets/Scripts/OpenMascotAI/Live2D/CharacterHitService.cs` (우선 판정)
- 수정: `Assets/Scripts/OpenMascotAI/Characters/Vrm/Motion/DefaultVrmaScan.cs` (어휘+단계 파싱)
- 수정: `Assets/Scripts/OpenMascotAI/Characters/Vrm/Motion/VrmMotionSet.cs` (단계 픽)
- 생성: `Assets/Scripts/OpenMascotAI/Characters/TouchEscalation.cs` (상태기계)
- 생성: `Assets/Scripts/OpenMascotAI/Characters/ProceduralTouchReaction.cs` (절차 반응 샘플러)
- 수정: `Assets/Scripts/OpenMascotAI/Characters/Vrm/VrmSyntheticExpressions.cs` (oma:shy)
- 수정: `Assets/Scripts/OpenMascotAI/Characters/Motion/CubismMotionDriver.cs` (절차 반응 구동)
- 수정: `Assets/Scripts/OpenMascotAI/Characters/CharacterManifest.cs` (Normalize 그룹 보강)
- 수정: `Assets/Scripts/OpenMascotAI/Live2D/EmotialController.cs` (단계 픽+표정 오버라이드)
- 수정: `Assets/Scripts/OpenMascotAI/Editor/Vrma/DefaultMotionCatalog.cs` (신규 클립 6개)
- 테스트: `Assets/Tests/EditMode/Characters/SensitiveTouchTests.cs` (신규), `DefaultMotionCatalogTests.cs` (타깃 박스 추가)

---

### Task 1: VrmBoneGroups 확장 (토큰·폴더·우선순위·콜라이더 스펙)

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Characters/Vrm/VrmBoneGroups.cs`
- Create: `Assets/Tests/EditMode/Characters/SensitiveTouchTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Characters/SensitiveTouchTests.cs` 생성:

```csharp
using NUnit.Framework;
using OpenMascotAI.Characters.Vrm;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>민감 부위 터치(스펙 2026-08-28) — 그룹 어휘·우선순위·에스컬레이션·단계 픽 계약.</summary>
    public class SensitiveTouchTests
    {
        [Test]
        public void BoneGroups_HaveSensitiveTokensAndFolders()
        {
            Assert.Contains(VrmBoneGroups.Chest, VrmBoneGroups.All);
            Assert.Contains(VrmBoneGroups.LowerBody, VrmBoneGroups.All);
            Assert.AreEqual("chest", VrmBoneGroups.TouchFolderOf(VrmBoneGroups.Chest));
            Assert.AreEqual("lower", VrmBoneGroups.TouchFolderOf(VrmBoneGroups.LowerBody));
            Assert.IsTrue(VrmBoneGroups.IsSensitiveFolder("chest"));
            Assert.IsTrue(VrmBoneGroups.IsSensitiveFolder("lower"));
            Assert.IsFalse(VrmBoneGroups.IsSensitiveFolder("body"));
            // 민감 클립은 중앙 저작 — 미러링 대상이 아니다
            Assert.IsFalse(VrmBoneGroups.ShouldMirrorTouch("chest", "RightArm"));
            Assert.IsFalse(VrmBoneGroups.ShouldMirrorTouch("lower", "RightLeg"));
        }

        [Test]
        public void HitPriority_SensitiveBeatsBodyEvenWhenFarther()
        {
            // 세부(민감) 콜라이더는 몸통 캡슐 안에 겹쳐 있다 — 거리가 조금 멀어도 세부가 이겨야 한다
            Assert.IsTrue(VrmBoneGroups.HitBeats(VrmBoneGroups.Chest, 1.02f, VrmBoneGroups.Body, 1.00f));
            Assert.IsFalse(VrmBoneGroups.HitBeats(VrmBoneGroups.Body, 1.00f, VrmBoneGroups.Chest, 1.02f));
            // 같은 우선순위끼리는 가까운 쪽
            Assert.IsTrue(VrmBoneGroups.HitBeats(VrmBoneGroups.Head, 0.9f, VrmBoneGroups.Body, 1.0f));
            Assert.IsFalse(VrmBoneGroups.HitBeats(VrmBoneGroups.Body, 1.1f, VrmBoneGroups.Head, 0.9f));
            // 첫 히트(비교 대상 없음)
            Assert.IsTrue(VrmBoneGroups.HitBeats(VrmBoneGroups.Body, 1.0f, null, float.MaxValue));
        }

        [Test]
        public void ColliderSpecs_ContainChestAndLowerBodySpheres()
        {
            bool chest = false, lower = false;
            foreach (var s in VrmBoneGroups.Colliders)
            {
                if (s.Group == VrmBoneGroups.Chest && s.To == HumanBodyBones.LastBone) chest = true;
                if (s.Group == VrmBoneGroups.LowerBody && s.From == HumanBodyBones.Hips && s.To == HumanBodyBones.LastBone) lower = true;
            }
            Assert.IsTrue(chest, "Chest 구 콜라이더 스펙 없음");
            Assert.IsTrue(lower, "LowerBody 구 콜라이더 스펙 없음");
        }
    }
}
```

- [ ] **Step 2: 실패 확인**

Run: 검증 명령, FILTER=`OpenMascotAI.Characters.Tests.SensitiveTouchTests`
Expected: 컴파일 실패(`Chest` 미정의 — error CS0117). 컴파일 에러도 RED로 간주.

- [ ] **Step 3: VrmBoneGroups 구현**

`VrmBoneGroups.cs` 수정 — 토큰 줄과 `All`을 교체:

```csharp
        public const string Head = "Head", Body = "Body", LeftArm = "LeftArm", RightArm = "RightArm", LeftLeg = "LeftLeg", RightLeg = "RightLeg";
        /// <summary>민감 부위 그룹(스펙 2026-08-28). 몸통 캡슐과 겹치므로 히트 우선순위(HitBeats)가 세부를 우선한다.</summary>
        public const string Chest = "Chest", LowerBody = "LowerBody";
        public static readonly string[] All = { Head, Body, LeftArm, RightArm, LeftLeg, RightLeg, Chest, LowerBody };
```

`TouchFolderOf` 위에 폴더 상수 추가·분기 확장:

```csharp
        public const string TouchHead = "head", TouchBody = "body", TouchArm = "arm", TouchLeg = "leg", TouchGeneral = "general";
        public const string TouchChest = "chest", TouchLower = "lower";

        public static string TouchFolderOf(string group)
        {
            if (group == Head) return TouchHead;
            if (group == Body) return TouchBody;
            if (group == Chest) return TouchChest;
            if (group == LowerBody) return TouchLower;
            if (group == LeftArm || group == RightArm) return TouchArm;
            if (group == LeftLeg || group == RightLeg) return TouchLeg;
            return TouchGeneral;
        }

        /// <summary>민감 폴더인가 — 에스컬레이션·표정 오버라이드 적용 대상(스펙 2026-08-28 §3).</summary>
        public static bool IsSensitiveFolder(string folder) => folder == TouchChest || folder == TouchLower;

        /// <summary>히트 후보 비교: 민감 그룹(우선순위 1)이 일반(0)을 이긴다. 같은 우선순위면 가까운 쪽.
        /// 민감 구는 몸통 캡슐 '안'에 있어 표면 거리로는 캡슐이 항상 먼저 맞기 때문에 거리만으로는 세부를 못 고른다.</summary>
        public static bool HitBeats(string group, float distance, string bestGroup, float bestDistance)
        {
            int p = IsSensitiveFolder(TouchFolderOf(group)) ? 1 : 0;
            int bp = bestGroup != null && IsSensitiveFolder(TouchFolderOf(bestGroup)) ? 1 : 0;
            if (p != bp) return p > bp;
            return distance < bestDistance;
        }
```

`Colliders` 배열 끝에 두 스펙 추가(구: To=LastBone. SphereOffset은 바인드 시점 월드축 — VRM 정면 +Z):

```csharp
            new ColliderSpec(Chest, HumanBodyBones.UpperChest, HumanBodyBones.LastBone, 0.09f, new Vector3(0f, 0.03f, 0.07f)),   // 가슴: UpperChest(없으면 Build가 Chest로 폴백) 앞쪽 구
            new ColliderSpec(LowerBody, HumanBodyBones.Hips, HumanBodyBones.LastBone, 0.07f, new Vector3(0f, -0.06f, 0.05f)),    // 아래: 힙 앞·아래 구
```

`VrmHitColliders.Build`의 `from == null` 처리에 폴백 추가 — 기존:

```csharp
                var from = Bone(vrm, spec.From);
                if (from == null) continue;
```

를 다음으로 교체:

```csharp
                var from = Bone(vrm, spec.From);
                if (from == null && spec.From == HumanBodyBones.UpperChest) from = Bone(vrm, HumanBodyBones.Chest);   // UpperChest 없는 모델
                if (from == null) continue;
```

- [ ] **Step 4: 통과 확인**

Run: FILTER=`OpenMascotAI.Characters.Tests.SensitiveTouchTests`
Expected: PASS (3/3)

- [ ] **Step 5: 기존 회귀 확인** — `TouchFolderOf`/`All` 확장이 기존 계약을 깨지 않는지.

Run: FILTER=`OpenMascotAI.Characters.Tests` (Characters 테스트 전체)
Expected: 기존 전부 PASS

- [ ] **Step 6: Commit**

```powershell
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Vrm/VrmBoneGroups.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Vrm/VrmHitColliders.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/SensitiveTouchTests.cs
git commit -m "feat(client): 민감 부위 그룹 Chest/LowerBody — 토큰·콜라이더·히트 우선순위"
```
(커밋 메시지 끝에 프로젝트 규약대로 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>` 트레일러를 붙인다 — 이후 모든 커밋 동일.)

---

### Task 2: CharacterHitService 우선 판정

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Live2D/CharacterHitService.cs` (TryHitVrm, 110행 부근)

순수 비교 로직은 Task 1의 `HitBeats`로 이미 테스트됐다. 여기는 배선만 바꾼다(MonoBehaviour+Physics라 EditMode 테스트 불가 — PlayMode 체크리스트로 실측).

- [ ] **Step 1: TryHitVrm의 최근접 선택을 HitBeats로 교체**

기존:

```csharp
                float best = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    var zone = _physHits[i].collider != null ? _physHits[i].collider.GetComponent<VrmHitZone>() : null;
                    if (zone == null || !zone.transform.IsChildOf(_character.Root.transform)) continue;
                    if (_physHits[i].distance < best) { best = _physHits[i].distance; partId = zone.Group; result = true; }
                }
```

교체:

```csharp
                float best = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    var zone = _physHits[i].collider != null ? _physHits[i].collider.GetComponent<VrmHitZone>() : null;
                    if (zone == null || !zone.transform.IsChildOf(_character.Root.transform)) continue;
                    // 민감 구(가슴/아래)는 몸통 캡슐 안에 겹쳐 있어 거리만으로는 캡슐이 항상 이긴다 — 우선순위 비교(VrmBoneGroups.HitBeats)
                    if (VrmHitZoneBeats(zone.Group, _physHits[i].distance, partId, best)) { best = _physHits[i].distance; partId = zone.Group; result = true; }
                }
```

같은 클래스에 헬퍼 추가(using 절약용 — `OpenMascotAI.Characters.Vrm`은 이미 using에 있다):

```csharp
        static bool VrmHitZoneBeats(string group, float distance, string bestGroup, float bestDistance)
            => Characters.Vrm.VrmBoneGroups.HitBeats(group, distance, bestGroup, bestDistance);
```

- [ ] **Step 2: 컴파일 확인**

Run: FILTER=`OpenMascotAI.Characters.Tests.SensitiveTouchTests` (테스트 러너 실행 = 전체 컴파일 포함)
Expected: PASS·`error CS` 0

- [ ] **Step 3: Commit**

```powershell
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Live2D/CharacterHitService.cs
git commit -m "feat(client): 3D 히트 판정에 민감 구 우선순위 적용"
```

---

### Task 3: TouchEscalation 상태기계

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Characters/TouchEscalation.cs`
- Test: `Assets/Tests/EditMode/Characters/SensitiveTouchTests.cs` (추가)

- [ ] **Step 1: 실패하는 테스트 추가**

`SensitiveTouchTests`에 추가:

```csharp
        [Test]
        public void Escalation_StagesRiseAndClampAndReset()
        {
            var e = new TouchEscalation();
            Assert.AreEqual(0, e.OnTouch("chest", 100f));   // 첫 터치
            Assert.AreEqual(1, e.OnTouch("chest", 103f));   // 10초 내 반복
            Assert.AreEqual(2, e.OnTouch("chest", 106f));
            Assert.AreEqual(2, e.OnTouch("chest", 109f));   // 상한 유지
            Assert.AreEqual(0, e.OnTouch("chest", 120f));   // 마지막(109) + 10초 초과 → 리셋
        }

        [Test]
        public void Escalation_GroupsAreIndependentAndClearable()
        {
            var e = new TouchEscalation();
            e.OnTouch("chest", 100f);
            Assert.AreEqual(0, e.OnTouch("lower", 101f), "그룹별 독립 카운트");
            Assert.AreEqual(1, e.OnTouch("chest", 102f));
            e.Clear();
            Assert.AreEqual(0, e.OnTouch("chest", 103f), "Clear 후 처음부터");
        }
```

- [ ] **Step 2: 실패 확인**

Run: FILTER=`OpenMascotAI.Characters.Tests.SensitiveTouchTests`
Expected: 컴파일 실패(TouchEscalation 미정의)

- [ ] **Step 3: 구현**

`Assets/Scripts/OpenMascotAI/Characters/TouchEscalation.cs` 생성:

```csharp
using System.Collections.Generic;

namespace OpenMascotAI.Characters
{
    /// <summary>
    /// 민감 부위 반복 터치의 단계(0 창피 → 1 가림 → 2 화냄)를 결정하는 순수 상태기계(스펙 2026-08-28 §3).
    /// 시각(now)은 호출자 주입 — 단위 테스트 가능. 캐릭터 교체 시 소비자가 Clear를 호출한다.
    /// </summary>
    public sealed class TouchEscalation
    {
        public const float ResetSeconds = 10f;
        public const int MaxStage = 2;

        readonly Dictionary<string, (float last, int count)> _state = new Dictionary<string, (float, int)>();

        /// <summary>터치 1회 기록 후 단계(0..MaxStage) 반환. 직전 터치에서 ResetSeconds가 지났으면 처음부터.</summary>
        public int OnTouch(string group, float now)
        {
            int count = _state.TryGetValue(group, out var s) && now - s.last <= ResetSeconds ? s.count + 1 : 1;
            _state[group] = (now, count);
            int stage = count - 1;
            return stage > MaxStage ? MaxStage : stage;
        }

        public void Clear() => _state.Clear();
    }
}
```

- [ ] **Step 4: 통과 확인**

Run: FILTER=`OpenMascotAI.Characters.Tests.SensitiveTouchTests`
Expected: PASS (5/5)

- [ ] **Step 5: Commit**

```powershell
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/TouchEscalation.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/SensitiveTouchTests.cs
git commit -m "feat(client): 터치 에스컬레이션 상태기계 — 10초 내 반복 시 0→1→2단계"
```

---

### Task 4: 단계 어휘·단계별 클립 픽 (DefaultVrmaScan + VrmMotionSet)

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Characters/Vrm/Motion/DefaultVrmaScan.cs`
- Modify: `Assets/Scripts/OpenMascotAI/Characters/Vrm/Motion/VrmMotionSet.cs`
- Test: `Assets/Tests/EditMode/Characters/SensitiveTouchTests.cs` (추가)

- [ ] **Step 1: 실패하는 테스트 추가**

```csharp
        sealed class FakeClip : OpenMascotAI.Characters.Vrm.Motion.IVrmMotionClip
        {
            public string Name { get; set; } = "";
            public float Length => 1f; public float FadeInTime => 0.5f; public float FadeOutTime => 0.5f;
        }

        [Test]
        public void Scan_ParsesStagePrefixAndKnowsSensitiveParts()
        {
            var scan = typeof(OpenMascotAI.Characters.Vrm.Motion.DefaultVrmaScan);
            Assert.Contains("chest", OpenMascotAI.Characters.Vrm.Motion.DefaultVrmaScan.Parts);
            Assert.Contains("lower", OpenMascotAI.Characters.Vrm.Motion.DefaultVrmaScan.Parts);
            Assert.AreEqual(0, OpenMascotAI.Characters.Vrm.Motion.DefaultVrmaScan.StageOfName("s0_cover_flinch.vrma"));
            Assert.AreEqual(2, OpenMascotAI.Characters.Vrm.Motion.DefaultVrmaScan.StageOfName("s2_swat_angry.vrma"));
            Assert.AreEqual(-1, OpenMascotAI.Characters.Vrm.Motion.DefaultVrmaScan.StageOfName("wave.vrma"), "접두사 없음 = 전 단계 공용");
            Assert.AreEqual(-1, OpenMascotAI.Characters.Vrm.Motion.DefaultVrmaScan.StageOfName("s9_x.vrma"), "정의 밖 단계는 공용 취급");
        }

        [Test]
        public void PickStaged_PrefersStageThenCommonThenAll()
        {
            var set = new OpenMascotAI.Characters.Vrm.Motion.VrmMotionSet();
            var s0 = new FakeClip { Name = "s0_a.vrma" };
            var s2 = new FakeClip { Name = "s2_b.vrma" };
            var common = new FakeClip { Name = "plain.vrma" };
            var pool = new System.Collections.Generic.List<OpenMascotAI.Characters.Vrm.Motion.IVrmMotionClip> { s0, s2, common };
            Assert.AreSame(s0, set.PickStaged(pool, 0, () => 0, null));
            Assert.AreSame(s2, set.PickStaged(pool, 2, () => 0, null));
            // 단계 1 클립이 없다 → 공용(접두사 없음)으로
            Assert.AreSame(common, set.PickStaged(pool, 1, () => 0, null));
            // 공용도 없다 → 전체에서
            var onlyStaged = new System.Collections.Generic.List<OpenMascotAI.Characters.Vrm.Motion.IVrmMotionClip> { s0, s2 };
            Assert.IsNotNull(set.PickStaged(onlyStaged, 1, () => 0, null));
        }
```

- [ ] **Step 2: 실패 확인**

Run: FILTER=`OpenMascotAI.Characters.Tests.SensitiveTouchTests`
Expected: 컴파일 실패(StageOfName/PickStaged 미정의)

- [ ] **Step 3: 구현**

`DefaultVrmaScan.cs` — `Parts` 교체 + 메서드 추가:

```csharp
        public static readonly string[] Parts = { "head", "body", "arm", "leg", "general", "chest", "lower" };

        /// <summary>파일명 단계 접두사(s0_/s1_/s2_) 파싱. 없거나 정의 밖(0..2 아님)이면 -1 = 전 단계 공용.
        /// 폴더 어휘와 같은 파일에 두는 이유는 MoodBucketOf와 동일 — 한쪽만 고쳐 어긋나지 않게.</summary>
        public static int StageOfName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName) || fileName.Length < 3) return -1;
            if ((fileName[0] | 0x20) != 's' || fileName[2] != '_') return -1;
            int d = fileName[1] - '0';
            return d >= 0 && d <= 2 ? d : -1;
        }
```

`VrmMotionSet.cs` — `Pick` 아래에 추가:

```csharp
        /// <summary>
        /// 단계별 픽(스펙 2026-08-28 §4): 해당 단계(sN_ 접두사) 후보 → 없으면 공용(접두사 없음) → 그것도 없으면 전체.
        /// 사용자 매니페스트 클립엔 단계 개념이 없으므로 이 메서드는 기본 세트 버킷에만 쓴다.
        /// </summary>
        public IVrmMotionClip PickStaged(List<IVrmMotionClip> pool, int stage, Func<int> randIndex, IVrmMotionClip exclude)
        {
            if (pool == null || pool.Count == 0) return null;
            var staged = new List<IVrmMotionClip>();
            var common = new List<IVrmMotionClip>();
            foreach (var c in pool)
            {
                int s = DefaultVrmaScan.StageOfName(c.Name);
                if (s == stage) staged.Add(c);
                else if (s < 0) common.Add(c);
            }
            var candidates = staged.Count > 0 ? staged : common.Count > 0 ? common : pool;
            return Pick(null, candidates, randIndex, exclude);
        }
```

- [ ] **Step 4: 통과 확인**

Run: FILTER=`OpenMascotAI.Characters.Tests.SensitiveTouchTests`
Expected: PASS (7/7)

- [ ] **Step 5: Commit**

```powershell
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Vrm/Motion/DefaultVrmaScan.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Vrm/Motion/VrmMotionSet.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/SensitiveTouchTests.cs
git commit -m "feat(client): 기본 세트 chest/lower 버킷 + 단계 접두사(sN_) 픽"
```

---

### Task 5: 합성 표정 oma:shy + 절차 반응 샘플러

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Characters/Vrm/VrmSyntheticExpressions.cs`
- Create: `Assets/Scripts/OpenMascotAI/Characters/ProceduralTouchReaction.cs`
- Test: `Assets/Tests/EditMode/Characters/SensitiveTouchTests.cs` (추가)

- [ ] **Step 1: 실패하는 테스트 추가**

```csharp
        [Test]
        public void ShySynthetic_HasRecipeAndUsability()
        {
            Assert.IsTrue(OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.TryGetRecipe(
                OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.ShyKey, out var recipe));
            Assert.Greater(recipe.Length, 0);
            Assert.IsTrue(OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.IsUsable(
                OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.ShyKey, k => k == "surprised"));
            // 기존 로딩 합성 회귀 없음
            Assert.IsTrue(OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.TryGetRecipe(
                OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.LoadingKey, out _));
        }

        [Test]
        public void ProceduralReaction_DampsToZeroAndFadesCheek()
        {
            var r = new ProceduralTouchReaction();
            r.Start(stage: 0, now: 10f);
            Assert.IsTrue(r.IsActive(10.1f));
            var early = r.Sample(10.1f);
            Assert.Greater(early.Cheek, 0.5f, "홍조는 빠르게 올라온다");
            Assert.AreNotEqual(0f, early.BodyX, "몸 비틀림 진동");
            var end = r.Sample(10f + ProceduralTouchReaction.Duration);
            Assert.AreEqual(0f, end.Cheek, 0.05f, "끝에서 홍조 소거");
            Assert.AreEqual(0f, end.BodyX, 0.5f, "끝에서 진동 감쇠");
            Assert.IsFalse(r.IsActive(10f + ProceduralTouchReaction.Duration + 0.01f));
            // 2단계는 진폭이 크다
            r.Start(2, 20f);
            Assert.Greater(Mathf.Abs(r.Sample(20.1f).AngleX), Mathf.Abs(early.AngleX));
        }
```

- [ ] **Step 2: 실패 확인** — FILTER 동일, 컴파일 실패 예상.

- [ ] **Step 3: 구현**

`VrmSyntheticExpressions.cs` — LoadingRecipe 아래 추가, `TryGetRecipe`/`IsSynthetic` 확장:

```csharp
        /// <summary>창피(수줍음) 얼굴 — 민감 부위 터치 반응(스펙 2026-08-28 §5). VRM 표준 프리셋만 조합.</summary>
        public const string ShyKey = "oma:shy";
        public static readonly (string key, float weight)[] ShyRecipe =
        {
            ("surprised", 0.4f), ("sad", 0.3f), ("lookDown", 0.3f),
        };

        public static bool IsSynthetic(string key)
            => string.Equals(key, LoadingKey, StringComparison.Ordinal) || string.Equals(key, ShyKey, StringComparison.Ordinal);

        public static bool TryGetRecipe(string key, out (string key, float weight)[] recipe)
        {
            if (string.Equals(key, LoadingKey, StringComparison.Ordinal)) { recipe = LoadingRecipe; return true; }
            if (string.Equals(key, ShyKey, StringComparison.Ordinal)) { recipe = ShyRecipe; return true; }
            recipe = null; return false;
        }
```

`Assets/Scripts/OpenMascotAI/Characters/ProceduralTouchReaction.cs` 생성:

```csharp
using System;

namespace OpenMascotAI.Characters
{
    /// <summary>
    /// Live2D 절차 터치 반응(스펙 2026-08-28 §6): 매핑된 그룹 모션이 없을 때의 폴백.
    /// 몸/머리 비틀기 감쇠 진동 + 홍조(ParamCheek) 엔벨로프를 시각 함수로 샘플링한다 — 순수·테스트 가능.
    /// 소비자(CubismMotionDriver)가 매 프레임 Sample을 현재 파라미터 값에 더한다.
    /// </summary>
    public sealed class ProceduralTouchReaction
    {
        public const float Duration = 1.4f;      // 초 — 진동·홍조 공통 수명
        const float Freq = 3.2f;                 // Hz — 움찔거림 주기
        const float CheekRise = 0.15f;           // 초 — 홍조 도달
        const float CheekFall = 0.4f;            // 초 — 끝나기 전 소거 구간

        public readonly struct Offsets
        {
            public readonly float BodyX, BodyZ, AngleX, AngleZ, Cheek;
            public Offsets(float bodyX, float bodyZ, float angleX, float angleZ, float cheek)
            { BodyX = bodyX; BodyZ = bodyZ; AngleX = angleX; AngleZ = angleZ; Cheek = cheek; }
        }

        float _start = float.NegativeInfinity;
        int _stage;

        public void Start(int stage, float now) { _stage = stage < 0 ? 0 : stage > 2 ? 2 : stage; _start = now; }
        public void Stop() => _start = float.NegativeInfinity;
        public bool IsActive(float now) => now - _start >= 0f && now - _start <= Duration;

        public Offsets Sample(float now)
        {
            float t = now - _start;
            if (t < 0f || t > Duration) return default;
            float amp = _stage == 0 ? 0.8f : _stage == 1 ? 1.0f : 1.5f;
            float osc = amp * (float)(Math.Exp(-3.0 * t / Duration) * Math.Sin(2.0 * Math.PI * Freq * t));
            // 2단계: 홱 돌아서는 바이어스(빠르게 소멸) — 화난 몸짓
            float bias = _stage == 2 ? -15f * (float)Math.Exp(-4.0 * t / Duration) : 0f;
            float cheekLevel = _stage == 2 ? 0.3f : 1f;   // 화날 땐 홍조보단 몸짓
            float rise = t < CheekRise ? t / CheekRise : 1f;
            float fall = t > Duration - CheekFall ? (Duration - t) / CheekFall : 1f;
            return new Offsets(8f * osc, 4f * osc, 10f * osc + bias, 6f * osc, cheekLevel * rise * (fall < 0f ? 0f : fall));
        }
    }
}
```

- [ ] **Step 4: 통과 확인** — FILTER 동일, PASS (9/9)

- [ ] **Step 5: Commit**

```powershell
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Vrm/VrmSyntheticExpressions.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/ProceduralTouchReaction.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/SensitiveTouchTests.cs
git commit -m "feat(client): oma:shy 합성 표정 + Live2D 절차 터치 반응 샘플러"
```

---

### Task 6: CubismMotionDriver 절차 반응 구동

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Characters/Motion/CubismMotionDriver.cs`

순수 샘플러는 Task 5에서 테스트됨 — 여기는 배선(파라미터 가감)만. PlayMode 실측으로 확인.

- [ ] **Step 1: 필드·API·구동 추가**

`CubismMotionDriver`에 추가:

```csharp
        /// <summary>민감 부위 절차 반응(스펙 2026-08-28 §6). 진동은 twist=true일 때만, 홍조는 항상.</summary>
        readonly ProceduralTouchReaction _touch = new ProceduralTouchReaction();
        bool _touchTwist;

        public void StartTouchReaction(int stage, bool twist) { _touch.Start(stage, Time.time); _touchTwist = twist; }
```

`Unbind()`에 `_touch.Stop();` 한 줄 추가.

`OnLateUpdate()` 끝(Player.Update 다음)에 추가:

```csharp
            if (_touch.IsActive(Time.time))
            {
                var o = _touch.Sample(Time.time);
                if (_touchTwist)
                {
                    AddParam("ParamBodyAngleX", o.BodyX); AddParam("ParamBodyAngleZ", o.BodyZ);
                    AddParam("ParamAngleX", o.AngleX); AddParam("ParamAngleZ", o.AngleZ);
                }
                // 홍조는 덮어쓰기(모션과 합산하면 1을 넘는다) — 파라미터가 없는 모델은 조용히 생략
                SetParameter("ParamCheek", o.Cheek);
            }
```

같은 클래스에 헬퍼:

```csharp
        void AddParam(string id, float delta)
        { if (_params != null && _params.TryGetValue(id, out var p)) p.Value += delta; }
```

- [ ] **Step 2: 컴파일 확인** — FILTER=`OpenMascotAI.Characters.Tests.SensitiveTouchTests`, PASS·error CS 0

- [ ] **Step 3: Commit**

```powershell
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Motion/CubismMotionDriver.cs
git commit -m "feat(client): CubismMotionDriver에 절차 터치 반응 구동(비틀림+홍조)"
```

---

### Task 7: 매니페스트 Normalize 보강 (전 캐릭터에 민감 그룹 노출)

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Characters/CharacterManifest.cs` (Normalize)
- Test: `Assets/Tests/EditMode/Characters/SensitiveTouchTests.cs` (추가)

- [ ] **Step 1: 실패하는 테스트 추가**

```csharp
        [Test]
        public void Manifest_NormalizeAppendsSensitiveGroups()
        {
            var m = CharacterManifest.FromJson("{\"schemaVersion\":2,\"displayName\":\"t\"}");
            bool chest = false, lower = false;
            foreach (var g in m.partGroups)
            {
                if (g.name == VrmBoneGroups.Chest) { chest = true; Assert.Contains(VrmBoneGroups.Chest, g.bones); }
                if (g.name == VrmBoneGroups.LowerBody) lower = true;
            }
            Assert.IsTrue(chest && lower, "기존 매니페스트에도 민감 그룹이 보충돼야 매핑 UI에 노출된다");
            // 이미 있으면 중복 추가하지 않는다
            var again = CharacterManifest.FromJson(m.ToJson());
            int count = 0;
            foreach (var g in again.partGroups) if (g.name == VrmBoneGroups.Chest) count++;
            Assert.AreEqual(1, count);
        }
```

(참고: `FromJson`/`ToJson`의 실제 시그니처는 `CharacterManifest.cs`에서 확인 — `ToJson`이 없으면 `JsonUtility.ToJson(m)`으로 대체.)

- [ ] **Step 2: 실패 확인** — FILTER 동일, FAIL(그룹 없음) 예상.

- [ ] **Step 3: Normalize 끝에 보충 로직 추가**

`Normalize()` 마지막(emotionImages 정리 뒤)에:

```csharp
            // 민감 부위 그룹(스펙 2026-08-28)은 항상 존재해야 매핑 UI에 노출되고 3D 그룹 토큰 매칭이 된다.
            // 기존 캐릭터(구 매니페스트)도 로드 시 여기서 보충된다. Live2D는 drawableIdPrefixes를 비워 두고 사용자가 매핑한다.
            foreach (var token in new[] { Vrm.VrmBoneGroups.Chest, Vrm.VrmBoneGroups.LowerBody })
            {
                bool exists = false;
                foreach (var g in partGroups) if (g != null && g.name == token) { exists = true; break; }
                if (exists) continue;
                var list = new List<PartGroup>(partGroups)
                { new PartGroup { name = token, bones = new[] { token }, motions = new string[0], drawableIdPrefixes = new string[0] } };
                partGroups = list.ToArray();
            }
```

(파일 상단에 `using System.Collections.Generic;`·`using OpenMascotAI.Characters.Vrm;`가 없으면 추가하거나 전체 경로로 쓴다.)

- [ ] **Step 4: 통과 확인** — FILTER 동일 PASS + FILTER=`OpenMascotAI.Characters.Tests`로 기존 매니페스트 테스트 회귀 없음 확인.

- [ ] **Step 5: Commit**

```powershell
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterManifest.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/SensitiveTouchTests.cs
git commit -m "feat(client): 매니페스트 Normalize가 민감 그룹(Chest/LowerBody)을 보충"
```

---

### Task 8: EmotialController 연동 (단계 픽 + 표정 오버라이드 + 2D 분기)

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Live2D/EmotialController.cs`

MonoBehaviour 파사드라 EditMode 테스트 불가 — 판단 로직은 전부 Task 1~5의 순수 계층에 있고 여기는 배선만. PlayMode 체크리스트로 실측.

- [ ] **Step 1: 필드 추가**

`_lastTouchClip` 근처에:

```csharp
        readonly OpenMascotAI.Characters.TouchEscalation _escalation = new OpenMascotAI.Characters.TouchEscalation();
        /// <summary>민감 반응 표정 오버라이드 전의 키(VRM). null = 오버라이드 없음.</summary>
        string _touchExprRestore;
```

`Bind(...)`의 상태 리셋 줄에 `_escalation.Clear(); _touchExprRestore = null;` 추가.

- [ ] **Step 2: PlayTouch 확장**

`PlayTouch(string partId)`를 다음으로 교체:

```csharp
        public void PlayTouch(string partId)
        {
            if (SuppressTouch) return;
            if (!IsReady) return;
            var group = FindPartGroup(partId);
            // 민감 부위 판정: 3D는 그룹 토큰, 2D는 매핑된 그룹 이름이 토큰이다(매니페스트 Normalize가 보장)
            string folder = _character.Kind == CharacterKind.Vrm
                ? TouchFolderFor(partId)
                : OpenMascotAI.Characters.Vrm.VrmBoneGroups.TouchFolderOf(group != null ? group.name : null);
            bool sensitive = OpenMascotAI.Characters.Vrm.VrmBoneGroups.IsSensitiveFolder(folder);
            int stage = sensitive ? _escalation.OnTouch(folder, Time.time) : 0;

            if (_character.Kind == CharacterKind.Vrm)
            {
                var set = _character.VrmMotions; var m = _character.Manifest;
                IVrmMotionClip vclip = null; string vsource = null;
                if (set != null)
                {
                    // 민감: 매니페스트 목록 우선(단계 없음) → 기본 버킷에서 단계 픽 → 이하 기존 폴백
                    if (sensitive && (group == null || group.motions == null || group.motions.Length == 0)
                        && set.DefaultTouchByPart.TryGetValue(folder, out var pool) && pool.Count > 0)
                    { vclip = set.PickStaged(pool, stage, Rand, _lastTouchClip); vsource = folder; }
                    if (vclip == null)
                        vclip = set.PickBucket(group != null ? group.motions : m?.touchMotions,
                                               set.DefaultTouchByPart, folder,
                                               OpenMascotAI.Characters.Vrm.VrmBoneGroups.TouchGeneral,
                                               set.DefaultTouch, Rand, _lastTouchClip, out vsource);
                }
                if (vclip != null) { _lastTouchClip = vclip; _character.VrmDriver.PlayMotion(vclip, VrmMotionPriority.Force, false, VariedSpeed(), VariedAmplitude(), ShouldMirror(vsource, partId)); }
                else _character.VrmDriver.PlayTouchReaction();   // 모션 전무 → 끄덕
                if (sensitive) ApplySensitiveExpression(stage);
                return;
            }

            var clip = group != null ? PickRandom(group.motions) : null;
            if (clip != null) PlayMotion(clip);
            else if (!sensitive) PlayMotion();   // 미매핑 파츠/그룹 모션 없음 → 전신 랜덤(기존 폴백)
            // 민감: 모션이 있으면 홍조만, 없으면 절차 반응(비틀림+홍조) — 전신 랜덤 폴백은 반응 취지에 안 맞아 쓰지 않는다
            if (sensitive) _character.Driver.StartTouchReaction(stage, twist: clip == null);
        }
```

- [ ] **Step 3: 표정 오버라이드·복귀 추가**

클래스에 추가:

```csharp
        /// <summary>민감 반응 표정(스펙 §5): 0·1단계 창피(oma:shy), 2단계 angry 슬롯(없으면 shy).
        /// 모션 종료(MotionEnded) 시 원래 키로 복귀 — 구독은 오버라이드 중에만 유지한다.</summary>
        void ApplySensitiveExpression(int stage)
        {
            var d = _character.VrmDriver;
            var angry = _character.Manifest != null ? _character.Manifest.ExpressionFor(EmotionSlots.Angry) : "";
            var key = stage >= 2 && !string.IsNullOrEmpty(angry) ? angry : OpenMascotAI.Characters.Vrm.VrmSyntheticExpressions.ShyKey;
            if (_touchExprRestore == null)   // 연타 중엔 최초의 원래 키만 기억
            {
                _touchExprRestore = d.CurrentEmotionKey ?? "";
                d.MotionEnded += RestoreTouchExpression;
            }
            d.SetEmotionKey(key);
        }

        void RestoreTouchExpression(IVrmMotionClip _)
        {
            if (_touchExprRestore == null) return;
            if (IsReady && _character.Kind == CharacterKind.Vrm)
            {
                _character.VrmDriver.SetEmotionKey(_touchExprRestore);
                _character.VrmDriver.MotionEnded -= RestoreTouchExpression;
            }
            _touchExprRestore = null;
        }
```

`Bind`에서 재바인드 시 이전 드라이버 구독이 남지 않게 — Bind 시작부에 (문제: 이전 캐릭터 참조는 이미 교체됨. CharacterHost.Adopt가 이전 VrmDriver를 파괴하므로 구독은 함께 사라진다 — `_touchExprRestore = null`만으로 충분).

- [ ] **Step 4: 컴파일 확인** — FILTER=`OpenMascotAI.Characters.Tests.SensitiveTouchTests`, PASS·error CS 0.
  (`ExpressionFor` 시그니처가 다르면 `CharacterManifest.cs`에서 실제 이름을 확인해 맞춘다 — `UpdateLive2DExpression`이 이미 `m.ExpressionFor(slot)`을 쓰고 있으니 그대로면 된다.)

- [ ] **Step 5: Commit**

```powershell
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Live2D/EmotialController.cs
git commit -m "feat(client): 민감 터치 반응 배선 — 단계 픽·표정 오버라이드·2D 절차 폴백"
```

---

### Task 9: 신규 VRMA 6개 저작 (touch/chest·touch/lower)

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Editor/Vrma/DefaultMotionCatalog.cs`
- Test: `Assets/Tests/EditMode/Characters/DefaultMotionCatalogTests.cs` (타깃 박스 추가)

저작 제약(기존 계약, 전부 자동 검사됨): 안식 자세 시작·종료 / 각속도 상한 / 팔 중앙선은 yaw 필수 / 발 고정(`AllClips_DoNotParkSideways` — 지속 골반 roll엔 양쪽 허벅지 카운터 roll).

- [ ] **Step 1: 실패하는 테스트 추가 (손목 타깃 박스 + 등록 확인)**

`DefaultMotionCatalogTests.cs`에 추가(기존 `WorldPos`/`BuildExportRig` 헬퍼 재사용):

```csharp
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
                    Assert.IsTrue(w.y is >= 1.00f and <= 1.40f, $"cover_flinch {bone} y={w.y:F3}");
                    Assert.IsTrue(w.z is >= 0.00f and <= 0.25f, $"cover_flinch {bone} z={w.z:F3}");
                }
                // 아래 가림(s0_hands_guard, 홀드 1.0s): 두 손목이 골반 앞(|x|≤0.15, y 0.70~1.00, z 0.00~0.22)
                foreach (var bone in new[] { HumanBodyBones.LeftHand, HumanBodyBones.RightHand })
                {
                    var w = WorldPos(bones, "s0_hands_guard", 1.0f, bone);
                    Assert.LessOrEqual(Mathf.Abs(w.x), 0.15f, $"hands_guard {bone} x={w.x:F3}");
                    Assert.IsTrue(w.y is >= 0.70f and <= 1.00f, $"hands_guard {bone} y={w.y:F3}");
                    Assert.IsTrue(w.z is >= 0.00f and <= 0.22f, $"hands_guard {bone} z={w.z:F3}");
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
```

- [ ] **Step 2: 실패 확인** — FILTER=`OpenMascotAI.Characters.Tests.DefaultMotionCatalogTests`, FAIL(클립 없음) 예상.

- [ ] **Step 3: 카탈로그 등록 + 빌더 6개 구현**

`Entries` 목록에 추가:

```csharp
            new Entry("touch", "chest", "s0_cover_flinch", BuildChestCoverFlinch),
            new Entry("touch", "chest", "s1_shrink_back", BuildChestShrinkBack),
            new Entry("touch", "chest", "s2_swat_angry", BuildChestSwatAngry),
            new Entry("touch", "lower", "s0_hands_guard", BuildLowerHandsGuard),
            new Entry("touch", "lower", "s1_crouch_shy", BuildLowerCrouchShy),
            new Entry("touch", "lower", "s2_stomp_angry", BuildLowerStompAngry),
```

팔 목표 표에 추가(HugL/HugR = 기존 자기 포옹 목표 재사용 — 가슴 가림과 같은 실루엣):

```csharp
        // 아래 가림 — 두 손목이 골반 앞 중앙으로 내려온다. 매달린 팔에서 yaw가 손을 중앙선으로 보낸다(상단 함정 주석 참조).
        // 초기값은 TogetherL/R(가슴 앞 중앙)에서 팔을 편 방향으로 낮춘 추정치 — SensitiveClips_HandsLandOnTargets가
        // 실측을 강제하므로, 실패 메시지의 실제 좌표를 보고 yaw·roll을 ±5° 단위로 조정해 박스에 넣는다.
        static readonly ArmTarget GuardL = new ArmTarget(new Vector3(8f, 0f, -6f), new Vector3(18f, 143f, 55f), -55f);
        static readonly ArmTarget GuardR = new ArmTarget(new Vector3(8f, 0f, 6f), new Vector3(18f, -143f, -55f), 55f);
```

빌더 6개(카탈로그 파일 touch 섹션에 추가). **공통 규칙**: 지속 골반 roll에는 양쪽 `UpperLeg roll: -골반roll` 카운터, 지속 골반 x는 ±0.008 이하.

```csharp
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
                    .Set(HumanBodyBones.LeftUpperLeg, roll: 6f)     // 안쪽 모음(왼다리 +roll = 안쪽)
                    .Set(HumanBodyBones.RightUpperLeg, roll: -6f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 5f)
                    .Set(HumanBodyBones.RightLowerLeg, pitch: 5f))
                .Key(1.5f, p => Arms(p, GuardL, GuardR, 1.01f) // 홀드
                    .Set(HumanBodyBones.Spine, pitch: 13f)
                    .Set(HumanBodyBones.Chest, pitch: 6f)
                    .Set(HumanBodyBones.Neck, pitch: 4f)
                    .Set(HumanBodyBones.Head, pitch: 13f, yaw: -7f, roll: 3f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: 6f)
                    .Set(HumanBodyBones.RightUpperLeg, roll: -6f)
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
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -14f, roll: 5f)
                    .Set(HumanBodyBones.RightUpperLeg, pitch: -14f, roll: -5f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 20f)
                    .Set(HumanBodyBones.RightLowerLeg, pitch: 20f)
                    .Set(HumanBodyBones.LeftFoot, pitch: 8f)
                    .Set(HumanBodyBones.RightFoot, pitch: 8f)
                    .Set(HumanBodyBones.Hips, yaw: -6f))
                .Key(1.8f, p => Arms(p, GuardL, GuardR, 1f)    // 조금 풀림
                    .Set(HumanBodyBones.Spine, pitch: 13f)
                    .Set(HumanBodyBones.Chest, pitch: 6f, yaw: -4f)
                    .Set(HumanBodyBones.Head, pitch: 12f, yaw: -8f, roll: -3f)
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -9f, roll: 4f)
                    .Set(HumanBodyBones.RightUpperLeg, pitch: -9f, roll: -4f)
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
                    .Set(HumanBodyBones.LeftUpperLeg, pitch: -18f)
                    .Set(HumanBodyBones.LeftLowerLeg, pitch: 30f)
                    .Set(HumanBodyBones.LeftFoot, pitch: 12f)
                    .Set(HumanBodyBones.Hips, roll: 3f)
                    .Set(HumanBodyBones.LeftUpperLeg, roll: -3f)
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
                .Key(1.2f, p => p    // 팔짱 대신 허리 손 — 위팔을 뒤로 벌리고 팔꿈치 접음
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
```

- [ ] **Step 4: 반복 통과시키기**

Run: FILTER=`OpenMascotAI.Characters.Tests.DefaultMotionCatalogTests`
Expected: 처음엔 `SensitiveClips_HandsLandOnGuardedRegions`가 실패할 수 있다(GuardL/R은 추정 초기값).
실패 메시지의 **실제 손목 좌표**를 보고 GuardL/GuardR의 yaw·roll을 ±5° 단위로 조정해 박스 안에 넣는다
(x가 크면 yaw를 키우고, y가 높으면 roll을 줄인다 — 카탈로그 상단 "팔 목표 자세 표" 주석의 기하 규칙 참조).
`EveryEntry_StaysUnderSpringBoneSafeSpeed`가 실패하면 해당 구간 키 간격을 0.05s씩 늘린다.
전부 PASS까지 반복 — 각도 튜닝 외 구조 변경 금지.

- [ ] **Step 5: Commit**

```powershell
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/Vrma/DefaultMotionCatalog.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/DefaultMotionCatalogTests.cs
git commit -m "feat(client): 민감 반응 VRMA 6개 — touch/chest·touch/lower, 단계 접두사"
```

---

### Task 10: 통합 검증·VRMA 생성·마무리

- [ ] **Step 1: 전체 EditMode 테스트**

Run: 검증 명령에서 `-testFilter` 제거(전체 실행)
Expected: 기준선 동일(유일한 기존 실패 = `OrtUnityEnvTest.GetOrtLibPathExists` 서드파티)

- [ ] **Step 2: VRMA 재생성 (기본 세트에 신규 6개 포함)**

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -quit -projectPath "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client" -executeMethod OpenMascotAI.Vrma.DefaultMotionCatalog.GenerateAll -logFile "<scratch>\gen.log"
```
Expected: 로그에 `[DefaultMotionCatalog] 52개 생성` (46+6), 각속도 경고 0.

- [ ] **Step 3: 배치 빌드 확인**

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -quit -projectPath "...\OpenMascotAI_Client" -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir "<scratch>\build" -logFile "<scratch>\build.log"
```
Expected: 빌드 성공, error CS 0.

- [ ] **Step 4: PlayMode 실측 체크리스트(사용자 협조)** — 스펙 §8 그대로:
  1. 3D 가슴/아래 클릭 → 전용 반응+창피 표정, 다른 몸통 부위는 기존 반응
  2. 연속 클릭 0→1→2단계, 10초 후 리셋
  3. 반응 종료 후 표정 복귀
  4. Live2D 미매핑 모델 → 기존 몸통 반응(회귀 없음); 매핑 후 → 반응+홍조; 그룹 모션 없음 → 절차 반응
  5. 매핑 UI에 Chest/LowerBody 그룹 노출

- [ ] **Step 5: 최종 커밋** (남은 변경 정리 후)

```powershell
git status --short   # 계획 밖 파일이 섞이지 않았는지 확인 후 커밋
```

---

## 자기 검토 결과

- 스펙 §2(판정) → Task 1·2·7 / §3(에스컬레이션) → Task 3 / §4(모션·단계 접두사) → Task 4·9 / §5(표정) → Task 5·8 / §6(절차 폴백) → Task 5·6·8 / §7(테스트) → 각 Task Step 1 / §8(실측) → Task 10.
- 타입 일관성: `HitBeats`·`IsSensitiveFolder`·`StageOfName`·`PickStaged`·`OnTouch`·`StartTouchReaction(stage, twist)`·`ShyKey` — 정의 Task와 사용 Task 시그니처 일치 확인.
- 주의: `CharacterManifest.FromJson`/`ToJson`·`ExpressionFor` 시그니처는 실행 시 실제 파일에서 확인(Task 7 Step 1·Task 8 Step 4에 명시). `PartGroup`에 `bones` 필드가 있음은 Normalize 코드(240행)로 확인됨.
