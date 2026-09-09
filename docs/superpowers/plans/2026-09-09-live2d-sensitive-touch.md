# Live2D 민감 부위 터치 반응 구현 플랜 (기하 자동 판정 · 단계 클립 6종 · 로드 시 보충)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Live2D 캐릭터에서 가슴/아랫부위를 드로어블 이름 없이 자동으로 판정하고, 3D와 같은 어휘의 단계별(s0/s1/s2) 반응 클립 6종을 자동 생성·재생하며, 자동 세트를 이미 만든 캐릭터는 로드 시 6클립만 보충받게 한다.

**Architecture:** 순수 로직(영역 추정 `Live2DSensitiveRegions`, 단계 픽 `PickStagedFile`, 보충 조건 `NeedsSensitiveTopUp`, 클립 카탈로그, 절차 반응 샘플러)은 `OpenMascotAI.Characters` asmdef에 두고 EditMode 테스트를 붙인다. Unity 의존 글루(로더의 얼굴 앵커 탐지·보충, 히트 서비스 토큰 반환, EmotialController 2D 분기, 매핑 창 pick 보정)는 기존 파일에 최소 변경으로 얹는다. 히트 서비스가 `Chest`/`LowerBody` 토큰을 돌려주면 기존 `FindPartGroup`이 `bones` 토큰으로 매칭하므로 그룹 매칭 코드는 손대지 않는다.

**Tech Stack:** Unity 6000.3.5f2(C#, Cubism SDK for Unity), NUnit EditMode, 배치 컴파일/테스트/빌드(CLAUDE.md 규칙 4). 작업 디렉터리 `OpenMascotAI_Client/`.

**스펙:** `docs/superpowers/specs/2026-09-09-live2d-sensitive-touch-design.md`

**검증 공통 명령**(Unity 에디터가 프로젝트를 열고 있으면 실패한다 — 닫고 실행. Bash 도구로 실행해야 Unity가 끝날 때까지 기다린다. Unity 배치는 동시에 하나만):
```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client
# 배치 컴파일 — "error CS" 0건이어야 한다
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath . -logFile build.log; grep -c "error CS" build.log
# EditMode 테스트(-quit 금지) — 필터로 특정 클래스만
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Characters.Tests.<클래스명>" -testResults results.xml -logFile test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1
# EditMode 전체
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults results.xml -logFile test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1
# 실패 테스트 이름 뽑기
grep -o '<test-case[^>]*result="Failed"[^>]*' results.xml | grep -o 'fullname="[^"]*"'
# 플레이어 빌드
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath . -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir Builds -logFile playerbuild.log; grep -c "error CS" playerbuild.log
```
기준선(2026-09-08): EditMode 1572건 중 1571 통과(서드파티 `OrtUnityEnvTest.GetOrtLibPathExists` 1건 기존 실패). 각 태스크의 커밋은 `OpenMascotAI_Client/` 안에서가 아니라 리포 루트(`OpenMascotAI/`)에서 실행한다.

**브랜치:** 시작 전에 `git checkout -b feature/live2d-sensitive-touch` (main에서).

**눈썹 부호 규약(카탈로그 주석, Cubism 표준):** Form −1 = 각진 화남 / +1 = 둥근 곤란, Angle −1 = 화남 / +1 = 곤란. 스펙 §4-1 표의 s1 "BrowForm −0.5"는 이 규약과 어긋난 오기이며, 이 플랜은 **s1 = 곤란(+)**, **s2 = 화남(−)**으로 간다(스펙에 정정 반영).

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| Modify `Assets/Scripts/OpenMascotAI/Characters/Vrm/Motion/DefaultVrmaScan.cs` | `StageOfName`에 basename 처리 + `_sN_` 토큰 인식 |
| Modify `Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DAutoSet.cs` | `PickStagedFile`·`NeedsSensitiveTopUp`·`Apply/Unapply/WriteAll`의 민감 그룹 확장 |
| Create `Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DSensitiveRegions.cs` | 눈·입·모델 바운즈 → 가슴/아래 사각형, 점 분류(순수) |
| Modify `Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DMotionCatalog.cs` | 결과에 `SensitiveChest/SensitiveLower`, `needSensitive`, 6클립 커브, 도리도리 키 헬퍼 |
| Modify `Assets/Scripts/OpenMascotAI/Characters/CharacterManifest.cs` | `HasDrawablePrefixes(groupName)` |
| Modify `Assets/Scripts/OpenMascotAI/Characters/ProceduralTouchReaction.cs` | 정규화 단위 샘플러(도리도리·눈썹·입 채널, 1.8s) |
| Modify `Assets/Scripts/OpenMascotAI/Characters/Motion/CubismMotionDriver.cs` | `BindTouchRoles(Live2DRoleMap)` — 역할 맵 기반 적용 |
| Modify `Assets/Scripts/OpenMascotAI/Characters/LoadedCharacter.cs` | `SensitiveRegions` 필드 |
| Create `Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.Sensitive.cs` | `ResolveRoleMap`(공용)·얼굴 앵커 탐지·영역 추정·로드 시 보충 |
| Modify `Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.cs` | LoadSteps에 위 단계 배선 |
| Modify `Assets/Scripts/OpenMascotAI/Live2D/CharacterHitService.cs` | 히트 월드 좌표 캐시, 영역 토큰 반환 |
| Modify `Assets/Scripts/OpenMascotAI/Live2D/EmotialController.cs` | 2D 민감 분기: 단계 픽·절차 폴백 조건 |
| Modify `Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` | `ResolveRoleMap` 호출로 교체, pick 모드 드로어블 재조회, 진단 줄에 민감 6 |
| Test `Assets/Tests/EditMode/Characters/DefaultVrmaScanTests.cs` | StageOfName 확장 |
| Test `Assets/Tests/EditMode/Characters/Live2DAutoSetTests.cs` | PickStagedFile·NeedsSensitiveTopUp·Apply/Unapply 그룹 |
| Test `Assets/Tests/EditMode/Characters/Live2DSensitiveRegionsTests.cs` (신규) | 영역 추정·분류 |
| Test `Assets/Tests/EditMode/Characters/Live2DMotionCatalogTests.cs` | 6클립·도리도리·홍조·진폭 |
| Test `Assets/Tests/EditMode/Characters/SensitiveTouchTests.cs` | 절차 반응 샘플러 |
| Test `Assets/Tests/EditMode/Characters/CharacterManifestTests.cs`(있으면) 또는 `Live2DAutoSetTests.cs` | `HasDrawablePrefixes` |

---

### Task 1: `StageOfName` — basename·`_sN_` 토큰 확장

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Characters/Vrm/Motion/DefaultVrmaScan.cs:33-39`
- Test: `Assets/Tests/EditMode/Characters/DefaultVrmaScanTests.cs`

- [ ] **Step 1: 실패하는 테스트 추가**

`DefaultVrmaScanTests.cs`의 클래스 안(마지막 테스트 뒤)에 추가:

```csharp
        [Test]
        public void StageOfName_AcceptsLeadingToken_AndEmbedded2DToken()
        {
            // 3D 규약: 파일명이 sN_로 시작. 2D 자동 생성물(스펙 2026-09-09 §4-2): "_sN_" 토큰을 포함(oma_ 접두사가 앞에 온다).
            Assert.AreEqual(0, DefaultVrmaScan.StageOfName("s0_cover_flinch.vrma"));
            Assert.AreEqual(2, DefaultVrmaScan.StageOfName("S2_stomp_angry"));
            Assert.AreEqual(1, DefaultVrmaScan.StageOfName("oma_touch_chest_s1_shrink_shake.motion3.json"));
            Assert.AreEqual(2, DefaultVrmaScan.StageOfName("live2d/oma_touch_lower_s2_stomp_angry.motion3.json"));
            Assert.AreEqual(0, DefaultVrmaScan.StageOfName("sub\\oma_touch_chest_s0_flinch.motion3.json"));
            Assert.AreEqual(-1, DefaultVrmaScan.StageOfName("s3_too_high.vrma"));
            Assert.AreEqual(-1, DefaultVrmaScan.StageOfName("oma_touch_shy.motion3.json"));
            Assert.AreEqual(-1, DefaultVrmaScan.StageOfName("oma_idle_sad_sigh.motion3.json"));   // "_s" 뒤가 숫자가 아님
            Assert.AreEqual(-1, DefaultVrmaScan.StageOfName(""));
            Assert.AreEqual(-1, DefaultVrmaScan.StageOfName(null));
        }

        [Test]
        public void StageOfName_BundledVrmaNamesNeverCarryEmbeddedToken()
        {
            // 동봉 3D 클립은 앞머리 규약만 쓴다 — 이름 어딘가에 "_sN_"이 끼어 있으면 2D 규약과 충돌하므로 여기서 고정한다.
            var root = System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "CharacterPacks", "DefaultVrma");
            Assume.That(System.IO.Directory.Exists(root), "DefaultVrma 폴더 없음");
            foreach (var f in System.IO.Directory.GetFiles(root, "*.vrma", System.IO.SearchOption.AllDirectories))
            {
                var name = System.IO.Path.GetFileName(f);
                int lead = name.Length >= 3 && (name[0] == 's' || name[0] == 'S') && name[2] == '_' && char.IsDigit(name[1]) ? name[1] - '0' : -1;
                Assert.AreEqual(lead, DefaultVrmaScan.StageOfName(name), name + ": 앞머리 규약 결과와 다르다(_sN_ 토큰 오탐)");
            }
        }
```

- [ ] **Step 2: 실패 확인**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Characters.Tests.DefaultVrmaScanTests" -testResults results.xml -logFile test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1
```
Expected: `failed="1"` 이상(`StageOfName_AcceptsLeadingToken_AndEmbedded2DToken`이 `oma_touch_chest_s1_…`에서 −1을 돌려줘 실패).

- [ ] **Step 3: 구현**

`DefaultVrmaScan.cs`의 `StageOfName`을 통째로 교체:

```csharp
        /// <summary>
        /// 파일명에서 단계(0..2)를 읽는다. 3D 규약 = basename이 "sN_"로 시작. 2D 자동 생성물 규약(스펙 2026-09-09 §4-2) =
        /// basename 어딘가에 "_sN_" 토큰(예: oma_touch_chest_s1_shrink_shake). 어느 쪽도 아니면 −1(단계 없음 = 공용).
        /// 경로가 섞여 와도 basename만 본다.
        /// </summary>
        public static int StageOfName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return -1;
            int slash = System.Math.Max(fileName.LastIndexOf('/'), fileName.LastIndexOf('\\'));
            var name = slash >= 0 ? fileName.Substring(slash + 1) : fileName;
            if (name.Length >= 3 && (name[0] == 's' || name[0] == 'S') && name[2] == '_')
            {
                int d = name[1] - '0';
                if (d >= 0 && d <= 2) return d;
            }
            for (int i = 0; i + 3 < name.Length; i++)
            {
                if (name[i] != '_' || (name[i + 1] != 's' && name[i + 1] != 'S') || name[i + 3] != '_') continue;
                int d = name[i + 2] - '0';
                if (d >= 0 && d <= 2) return d;
            }
            return -1;
        }
```

- [ ] **Step 4: 통과 확인**

Step 2 명령 재실행. Expected: `failed="0"`.

- [ ] **Step 5: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Vrm/Motion/DefaultVrmaScan.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/DefaultVrmaScanTests.cs && git commit -q -m "feat(motion): StageOfName — basename 처리·2D 자동 생성물 _sN_ 토큰 인식 (스펙 2026-09-09 §4-2)"
```

---

### Task 2: `Live2DAutoSet.PickStagedFile` — 2D 단계 픽

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DAutoSet.cs` (`FilterIdleByMood` 아래)
- Test: `Assets/Tests/EditMode/Characters/Live2DAutoSetTests.cs`

- [ ] **Step 1: 실패하는 테스트 추가**

`Live2DAutoSetTests.cs` 클래스 끝에 추가:

```csharp
        static readonly string[] StagedPool =
        {
            "oma_touch_chest_s0_flinch.motion3.json", "oma_touch_chest_s1_shrink_shake.motion3.json",
            "oma_touch_chest_s2_swat_angry.motion3.json", "artist/chest_poke.motion3.json",
        };

        [Test]
        public void PickStagedFile_PrefersRequestedStage()
        {
            Assert.AreEqual("oma_touch_chest_s1_shrink_shake.motion3.json", Live2DAutoSet.PickStagedFile(StagedPool, 1, () => 0, null));
            Assert.AreEqual("oma_touch_chest_s2_swat_angry.motion3.json", Live2DAutoSet.PickStagedFile(StagedPool, 2, () => 7, null));
        }

        [Test]
        public void PickStagedFile_FallsBackToUnstaged_ThenToWhole()
        {
            // 요청 단계가 없으면 단계 없는 파일(원작자) → 그것도 없으면 전체(3D VrmMotionSet.PickStaged와 같은 순서).
            var noS2 = new[] { "oma_touch_chest_s0_flinch.motion3.json", "artist/chest_poke.motion3.json" };
            Assert.AreEqual("artist/chest_poke.motion3.json", Live2DAutoSet.PickStagedFile(noS2, 2, () => 0, null));
            var onlyS0 = new[] { "oma_touch_chest_s0_flinch.motion3.json" };
            Assert.AreEqual("oma_touch_chest_s0_flinch.motion3.json", Live2DAutoSet.PickStagedFile(onlyS0, 2, () => 3, null));
        }

        [Test]
        public void PickStagedFile_AvoidsExclude_WhenAlternativeExists()
        {
            var two = new[] { "oma_touch_lower_s1_a.motion3.json", "oma_touch_lower_s1_b.motion3.json" };
            for (int r = 0; r < 5; r++)
                Assert.AreEqual("oma_touch_lower_s1_b.motion3.json", Live2DAutoSet.PickStagedFile(two, 1, () => r, "oma_touch_lower_s1_a.motion3.json"));
            // 대안이 없으면 exclude라도 돌려준다(아무것도 재생 못 함 방지)
            Assert.AreEqual("oma_touch_lower_s1_a.motion3.json", Live2DAutoSet.PickStagedFile(new[] { "oma_touch_lower_s1_a.motion3.json" }, 1, () => 0, "oma_touch_lower_s1_a.motion3.json"));
        }

        [Test]
        public void PickStagedFile_EmptyOrNull_ReturnsNull()
        {
            Assert.IsNull(Live2DAutoSet.PickStagedFile(null, 0, () => 0, null));
            Assert.IsNull(Live2DAutoSet.PickStagedFile(new string[0], 0, () => 0, null));
            Assert.IsNull(Live2DAutoSet.PickStagedFile(new string[] { null, "" }, 0, () => 0, null));
        }
```

- [ ] **Step 2: 실패 확인**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Characters.Tests.Live2DAutoSetTests" -testResults results.xml -logFile test.log; grep -c "error CS" test.log
```
Expected: 컴파일 에러(`PickStagedFile` 없음) → `error CS` 1건 이상.

- [ ] **Step 3: 구현**

`Live2DAutoSet.cs`의 `FilterIdleByMood` 메서드 바로 아래에 추가:

```csharp
        /// <summary>
        /// 2D 민감 부위 단계 픽(스펙 2026-09-09 §4-2) — <see cref="Vrm.Motion.VrmMotionSet.PickStaged"/>와 같은 순서:
        /// 요청 단계(파일명 sN_/_sN_) → 단계 없는 파일(원작자 등) → 전체. 후보가 둘 이상이면 exclude(직전 재생)를 피한다.
        /// rand는 음이 아닌 정수를 주는 함수(EmotialController.Rand) — null이면 첫 후보.
        /// </summary>
        public static string PickStagedFile(string[] files, int stage, Func<int> rand, string exclude)
        {
            if (files == null || files.Length == 0) return null;
            var staged = new List<string>(); var common = new List<string>(); var all = new List<string>();
            foreach (var f in files)
            {
                if (string.IsNullOrEmpty(f)) continue;
                all.Add(f);
                int s = Vrm.Motion.DefaultVrmaScan.StageOfName(f);
                if (s == stage) staged.Add(f); else if (s < 0) common.Add(f);
            }
            var pool = staged.Count > 0 ? staged : common.Count > 0 ? common : all;
            if (pool.Count == 0) return null;
            if (pool.Count > 1 && exclude != null)
            {
                var without = pool.Where(f => !string.Equals(f, exclude, StringComparison.Ordinal)).ToList();
                if (without.Count > 0) pool = without;
            }
            int r = rand != null ? rand() : 0;
            if (r < 0) r = -r;
            return pool[r % pool.Count];
        }
```

- [ ] **Step 4: 통과 확인**

```bash
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Characters.Tests.Live2DAutoSetTests" -testResults results.xml -logFile test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1
```
Expected: `failed="0"`.

- [ ] **Step 5: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DAutoSet.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/Live2DAutoSetTests.cs && git commit -q -m "feat(live2d): PickStagedFile — 2D 민감 부위 단계 픽(단계→무단계→전체, exclude 회피)"
```

---

### Task 3: `Live2DSensitiveRegions` — 영역 추정·분류(순수)

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DSensitiveRegions.cs`
- Test: `Assets/Tests/EditMode/Characters/Live2DSensitiveRegionsTests.cs` (신규)

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Characters/Live2DSensitiveRegionsTests.cs` 생성:

```csharp
using NUnit.Framework;
using OpenMascotAI.Characters.AutoGen;
using OpenMascotAI.Characters.Vrm;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    public class Live2DSensitiveRegionsTests
    {
        // 전신 모델 가정(모델 단위 임의): 눈 중심 y=1.0, 입 중심 y=0.9 → d=0.1, H=0.28, 턱=0.845. 모델 바닥 y=-0.6.
        static readonly Rect Eyes = Rect.MinMaxRect(-0.12f, 0.97f, 0.12f, 1.03f);
        static readonly Rect Mouth = Rect.MinMaxRect(-0.03f, 0.88f, 0.03f, 0.92f);
        static readonly Rect FullBody = Rect.MinMaxRect(-0.5f, -0.6f, 0.5f, 1.3f);

        [Test]
        public void Estimate_FullBody_PutsChestAndLowerBelowChin()
        {
            var r = Live2DSensitiveRegions.Estimate(Eyes, Mouth, FullBody);
            Assert.IsTrue(r.Chest.HasValue, "가슴 영역 없음");
            Assert.IsTrue(r.Lower.HasValue, "아래 영역 없음");
            float d = 0.1f, H = Live2DSensitiveRegions.HeadPerEyeMouth * d, chin = 0.9f - Live2DSensitiveRegions.ChinBelowMouth * d;
            Assert.AreEqual(chin - Live2DSensitiveRegions.ChestTop * H, r.Chest.Value.yMax, 1e-4f);
            Assert.AreEqual(chin - Live2DSensitiveRegions.ChestBottom * H, r.Chest.Value.yMin, 1e-4f);
            Assert.AreEqual(chin - Live2DSensitiveRegions.LowerTop * H, r.Lower.Value.yMax, 1e-4f);
            Assert.AreEqual(chin - Live2DSensitiveRegions.LowerBottom * H, r.Lower.Value.yMin, 1e-4f);
            Assert.AreEqual(0f, r.Chest.Value.center.x, 1e-4f, "얼굴 중심 x를 따른다");
            Assert.Less(r.Lower.Value.yMax, r.Chest.Value.yMin, "두 영역은 겹치지 않는다");
        }

        [Test]
        public void Estimate_HalfBody_HasNoLowerRegion()
        {
            // 반신(허리까지): 모델 바닥이 턱 아래 2.6H에 못 미치면 아래 영역을 만들지 않는다.
            var half = Rect.MinMaxRect(-0.5f, 0.3f, 0.5f, 1.3f);
            var r = Live2DSensitiveRegions.Estimate(Eyes, Mouth, half);
            Assert.IsTrue(r.Chest.HasValue);
            Assert.IsFalse(r.Lower.HasValue);
        }

        [Test]
        public void Estimate_ClampsToModelBounds_AndDropsSlivers()
        {
            // 모델이 가슴 띠 중간에서 끝나면 클램프, 너무 얇게 남으면(0.1H 미만) 버린다.
            float d = 0.1f, H = Live2DSensitiveRegions.HeadPerEyeMouth * d, chin = 0.9f - Live2DSensitiveRegions.ChinBelowMouth * d;
            var cutMid = Rect.MinMaxRect(-0.5f, chin - 0.9f * H, 0.5f, 1.3f);
            var r = Live2DSensitiveRegions.Estimate(Eyes, Mouth, cutMid);
            Assert.IsTrue(r.Chest.HasValue);
            Assert.AreEqual(cutMid.yMin, r.Chest.Value.yMin, 1e-4f);
            var cutTop = Rect.MinMaxRect(-0.5f, chin - 0.45f * H, 0.5f, 1.3f);   // 0.05H만 남음
            Assert.IsFalse(Live2DSensitiveRegions.Estimate(Eyes, Mouth, cutTop).Chest.HasValue);
        }

        [Test]
        public void Estimate_WithoutMouth_UsesEyeHeightFallback()
        {
            var r = Live2DSensitiveRegions.Estimate(Eyes, null, FullBody);
            Assert.IsTrue(r.Chest.HasValue);
            float d = Eyes.height * Live2DSensitiveRegions.MouthlessEyeHeightFactor, H = Live2DSensitiveRegions.HeadPerEyeMouth * d;
            float my = Eyes.center.y - d, chin = my - Live2DSensitiveRegions.ChinBelowMouth * d;
            Assert.AreEqual(chin - Live2DSensitiveRegions.ChestTop * H, r.Chest.Value.yMax, 1e-4f);
        }

        [Test]
        public void Estimate_MouthAboveEyes_YieldsNothing()
        {
            var badMouth = Rect.MinMaxRect(-0.03f, 1.1f, 0.03f, 1.14f);
            var r = Live2DSensitiveRegions.Estimate(Eyes, badMouth, FullBody);
            Assert.IsFalse(r.Chest.HasValue); Assert.IsFalse(r.Lower.HasValue);
            Assert.IsNull(r.Classify(new Vector2(0f, 0.5f), true, true));
        }

        [Test]
        public void Classify_ReturnsTokens_RespectsEnableFlags_AndBoundary()
        {
            var r = Live2DSensitiveRegions.Estimate(Eyes, Mouth, FullBody);
            var chestPt = r.Chest.Value.center; var lowerPt = r.Lower.Value.center;
            Assert.AreEqual(VrmBoneGroups.Chest, r.Classify(chestPt, true, true));
            Assert.AreEqual(VrmBoneGroups.LowerBody, r.Classify(lowerPt, true, true));
            Assert.IsNull(r.Classify(chestPt, false, true), "가슴 비활성(사용자 지정)이면 토큰 없음");
            Assert.IsNull(r.Classify(lowerPt, true, false));
            Assert.IsNull(r.Classify(new Vector2(0f, 1.0f), true, true), "얼굴은 어느 영역도 아님");
            Assert.IsNull(r.Classify(new Vector2(r.Chest.Value.xMax + 0.01f, chestPt.y), true, true), "가로 경계 밖");
        }

        [Test]
        public void Describe_MentionsBothRegionsOrAbsence()
        {
            var full = Live2DSensitiveRegions.Estimate(Eyes, Mouth, FullBody).Describe();
            StringAssert.Contains("가슴", full); StringAssert.Contains("아래", full);
            var none = Live2DSensitiveRegions.Estimate(Eyes, Mouth, Rect.MinMaxRect(-0.5f, 0.3f, 0.5f, 1.3f)).Describe();
            StringAssert.Contains("아래 없음", none);
        }
    }
}
```

- [ ] **Step 2: 실패 확인**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Characters.Tests.Live2DSensitiveRegionsTests" -testResults results.xml -logFile test.log; grep -c "error CS" test.log
```
Expected: `error CS` 1건 이상(타입 없음).

- [ ] **Step 3: 구현**

`Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DSensitiveRegions.cs` 생성(.meta는 Unity가 만든다):

```csharp
using UnityEngine;

namespace OpenMascotAI.Characters.AutoGen
{
    /// <summary>
    /// Live2D 민감 부위(가슴/아래) 자동 영역(스펙 2026-09-09 §3-2) — 눈·입 드로어블 바운즈로 머리 크기를 추정해
    /// 턱 아래 띠 두 개를 모델 좌표 사각형으로 만든다. 순수·결정적. 좌표계는 드로어블 정점(모델 로컬) 단위.
    /// 상수는 초기값이며 동봉 3모델(Lucia·hiyori·LiveroiD) 실측으로 보정한다(보정값도 여기에 반영).
    /// </summary>
    public sealed class Live2DSensitiveRegions
    {
        /// <summary>머리 높이 H = HeadPerEyeMouth × (눈 중심 y − 입 중심 y). 애니메이션 비율에서 눈–입 간격은 머리 높이의 약 1/3.</summary>
        public const float HeadPerEyeMouth = 2.8f;
        /// <summary>턱 = 입 중심 − ChinBelowMouth × d.</summary>
        public const float ChinBelowMouth = 0.55f;
        public const float ChestTop = 0.4f, ChestBottom = 1.3f, ChestHalfWidth = 0.75f;
        public const float LowerTop = 2.3f, LowerBottom = 3.2f, LowerHalfWidth = 0.5f;
        /// <summary>모델 바닥이 턱 아래 이 깊이(×H)까지 내려와야 아래 영역을 만든다(반신 모델 제외).</summary>
        public const float LowerRequiredDepth = 2.6f;
        /// <summary>클램프 후 높이가 이보다(×H) 작으면 버린다.</summary>
        public const float MinHeightFrac = 0.1f;
        /// <summary>입 드로어블을 못 찾았을 때 d = 눈 바운즈 높이 × 이 값.</summary>
        public const float MouthlessEyeHeightFactor = 1.6f;

        public Rect? Chest { get; private set; }
        public Rect? Lower { get; private set; }

        public static Live2DSensitiveRegions Estimate(Rect eyes, Rect? mouth, Rect model)
        {
            var r = new Live2DSensitiveRegions();
            float cx = eyes.center.x, ey = eyes.center.y;
            float d = mouth.HasValue ? ey - mouth.Value.center.y : eyes.height * MouthlessEyeHeightFactor;
            if (d <= 0f) return r;
            float my = mouth.HasValue ? mouth.Value.center.y : ey - d;
            float h = HeadPerEyeMouth * d;
            float chin = my - ChinBelowMouth * d;
            r.Chest = Clamp(Rect.MinMaxRect(cx - ChestHalfWidth * h, chin - ChestBottom * h, cx + ChestHalfWidth * h, chin - ChestTop * h), model, h);
            if (model.yMin <= chin - LowerRequiredDepth * h)
                r.Lower = Clamp(Rect.MinMaxRect(cx - LowerHalfWidth * h, chin - LowerBottom * h, cx + LowerHalfWidth * h, chin - LowerTop * h), model, h);
            return r;
        }

        static Rect? Clamp(Rect rect, Rect model, float h)
        {
            float xMin = Mathf.Max(rect.xMin, model.xMin), xMax = Mathf.Min(rect.xMax, model.xMax);
            float yMin = Mathf.Max(rect.yMin, model.yMin), yMax = Mathf.Min(rect.yMax, model.yMax);
            if (xMax - xMin <= 0f || yMax - yMin < MinHeightFrac * h) return null;
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        /// <summary>점(모델 좌표) → "Chest"/"LowerBody"/null. 사용자가 그룹에 드로어블을 지정했으면 호출자가 그 그룹을 비활성(false)으로 넘긴다.</summary>
        public string Classify(Vector2 p, bool chestEnabled, bool lowerEnabled)
        {
            if (chestEnabled && Chest.HasValue && Chest.Value.Contains(p)) return Vrm.VrmBoneGroups.Chest;
            if (lowerEnabled && Lower.HasValue && Lower.Value.Contains(p)) return Vrm.VrmBoneGroups.LowerBody;
            return null;
        }

        /// <summary>진단 카드용 한 줄.</summary>
        public string Describe()
        {
            string R(Rect? x, string label) => x.HasValue
                ? label + " x[" + x.Value.xMin.ToString("F3") + ".." + x.Value.xMax.ToString("F3") + "] y[" + x.Value.yMin.ToString("F3") + ".." + x.Value.yMax.ToString("F3") + "]"
                : label + " 없음";
            return R(Chest, "가슴") + " / " + R(Lower, "아래");
        }
    }
}
```

- [ ] **Step 4: 통과 확인**

```bash
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Characters.Tests.Live2DSensitiveRegionsTests" -testResults results.xml -logFile test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1
```
Expected: `total="7" passed="7" failed="0"`.

- [ ] **Step 5: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DSensitiveRegions.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DSensitiveRegions.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Characters/Live2DSensitiveRegionsTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/Live2DSensitiveRegionsTests.cs.meta && git commit -q -m "feat(live2d): Live2DSensitiveRegions — 눈·입 바운즈로 가슴/아래 영역 추정·분류(순수, 스펙 §3-2)"
```

---

### Task 4: 카탈로그 — 단계 클립 6종·`needSensitive`·결과 목록

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DMotionCatalog.cs` (결과 클래스 8-18, `Build` 52-53·117-123, 클립 정의 끝)
- Modify: `Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DAutoSet.cs` (`WriteAll` 207-222)
- Test: `Assets/Tests/EditMode/Characters/Live2DMotionCatalogTests.cs`

- [ ] **Step 1: 실패하는 테스트 추가**

`Live2DMotionCatalogTests.cs` 클래스 끝에 추가(기존 `Build_FullModel_GeneratesWholeBasicSet`은 건드리지 않는다 — Idle/Touch/React 수는 그대로다):

```csharp
        // ── 민감 부위 단계 클립 6종(스펙 2026-09-09 §4-1) ──

        static readonly string[] SensitiveNames =
        {
            "oma_touch_chest_s0_flinch.motion3.json", "oma_touch_chest_s1_shrink_shake.motion3.json", "oma_touch_chest_s2_swat_angry.motion3.json",
            "oma_touch_lower_s0_guard.motion3.json", "oma_touch_lower_s1_crouch_shy.motion3.json", "oma_touch_lower_s2_stomp_angry.motion3.json",
        };

        [Test]
        public void Build_FullModel_GeneratesSixSensitiveClips_WithStageTokens()
        {
            var r = BuildAll();
            CollectionAssert.AreEqual(SensitiveNames.Take(3).ToList(), r.SensitiveChest.Select(x => x.fileName).ToList());
            CollectionAssert.AreEqual(SensitiveNames.Skip(3).ToList(), r.SensitiveLower.Select(x => x.fileName).ToList());
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(i, Vrm.Motion.DefaultVrmaScan.StageOfName(r.SensitiveChest[i].fileName), r.SensitiveChest[i].fileName);
                Assert.AreEqual(i, Vrm.Motion.DefaultVrmaScan.StageOfName(r.SensitiveLower[i].fileName), r.SensitiveLower[i].fileName);
            }
            Assert.IsFalse(r.Touch.Any(x => x.fileName.Contains("_chest_") || x.fileName.Contains("_lower_")), "민감 클립은 전신 터치 풀에 들어가면 안 된다");
        }

        [Test]
        public void Build_NeedSensitiveFalse_SkipsThem_AndIsEmptyCountsThem()
        {
            var none = Live2DMotionCatalog.Build(FullMap(), EmotionSlots.All, needIdle: true, needTouch: true, needReact: true, needSensitive: false);
            Assert.AreEqual(0, none.SensitiveChest.Count); Assert.AreEqual(0, none.SensitiveLower.Count);
            // 보충 경로(스펙 §5-2): 민감만 요청 → 다른 목록은 비고 IsEmpty는 false
            var only = Live2DMotionCatalog.Build(FullMap(), new string[0], needIdle: false, needTouch: false, needReact: false, needSensitive: true);
            Assert.AreEqual(0, only.Expressions.Count + only.Idle.Count + only.Touch.Count + only.React.Count);
            Assert.AreEqual(3, only.SensitiveChest.Count); Assert.AreEqual(3, only.SensitiveLower.Count);
            Assert.IsFalse(only.IsEmpty);
        }

        static int SignChanges(MotionClipData clip, string id, Live2DParamDescriptor p)
        {
            int c = System.Array.IndexOf(clip.Ids, id);
            Assert.GreaterOrEqual(c, 0, id + " 커브 없음");
            float half = Mathf.Max(p.Max - p.Default, p.Default - p.Min);
            int changes = 0, last = 0;
            for (int i = 0; i <= 400; i++)
            {
                float v = (clip.Curves[c].Evaluate(clip.Length * i / 400f) - p.Default) / half;
                int s = v > 0.1f ? 1 : v < -0.1f ? -1 : 0;
                if (s != 0 && last != 0 && s != last) changes++;
                if (s != 0) last = s;
            }
            return changes;
        }

        [Test]
        public void SensitiveClips_Stage1And2_ShakeHead()
        {
            // "얼굴 좌우로 흔드는 것조차 없다"(사용자 신고 2026-09-09) — s1은 3회, s2는 4회 도리도리(HeadX 부호 변화 5·7회 이상).
            var map = FullMap(); var headX = map.Roles[Live2DRole.HeadX];
            var r = BuildAll();
            foreach (var list in new[] { r.SensitiveChest, r.SensitiveLower })
            {
                var s1 = MotionClipData.FromMotion3Json(list[1].json, list[1].fileName);
                var s2 = MotionClipData.FromMotion3Json(list[2].json, list[2].fileName);
                Assert.GreaterOrEqual(SignChanges(s1, headX.Id, headX), 5, list[1].fileName + ": 도리도리 부족");
                Assert.GreaterOrEqual(SignChanges(s2, headX.Id, headX), 7, list[2].fileName + ": 도리도리 부족");
            }
        }

        [Test]
        public void SensitiveClips_Stage0And1_Blush_Stage2_DoesNot()
        {
            var map = FullMap(); var cheek = map.Roles[Live2DRole.Cheek].Id;
            var r = BuildAll();
            foreach (var list in new[] { r.SensitiveChest, r.SensitiveLower })
            {
                for (int s = 0; s < 2; s++)
                {
                    var clip = MotionClipData.FromMotion3Json(list[s].json, list[s].fileName);
                    int c = System.Array.IndexOf(clip.Ids, cheek);
                    Assert.GreaterOrEqual(c, 0, list[s].fileName + ": 홍조 없음");
                    Assert.Greater(clip.Curves[c].Evaluate(0.5f), 0.8f, list[s].fileName + ": 홍조가 약하다");
                    Assert.AreEqual(0f, clip.Curves[c].Evaluate(clip.Length), 1e-3f, list[s].fileName + ": 홍조가 안 꺼진다");
                }
                var angry = MotionClipData.FromMotion3Json(list[2].json, list[2].fileName);
                Assert.IsFalse(angry.Ids.Contains(cheek), list[2].fileName + ": 화날 땐 홍조 커브가 없어야 한다");
            }
        }

        [Test]
        public void SensitiveClips_Brows_TroubledOnStage1_AngryOnStage2()
        {
            // 눈썹 부호 규약: Form +1 = 곤란, −1 = 화남(카탈로그 주석·Expressions_FollowCubismBrowConventions).
            var map = FullMap(); var form = map.Roles[Live2DRole.BrowLForm];
            var r = BuildAll();
            foreach (var list in new[] { r.SensitiveChest, r.SensitiveLower })
            {
                var s1 = MotionClipData.FromMotion3Json(list[1].json, list[1].fileName);
                var s2 = MotionClipData.FromMotion3Json(list[2].json, list[2].fileName);
                int i1 = System.Array.IndexOf(s1.Ids, form.Id), i2 = System.Array.IndexOf(s2.Ids, form.Id);
                Assert.Greater(s1.Curves[i1].Evaluate(0.8f), form.Default, list[1].fileName + ": s1 눈썹은 곤란(+)");
                Assert.Less(s2.Curves[i2].Evaluate(0.8f), form.Default, list[2].fileName + ": s2 눈썹은 화남(−)");
            }
        }

        [Test]
        public void SensitiveClips_DoNotLoop_ReturnToStart_AndHaveVisibleAmplitude()
        {
            var map = FullMap(); var byId = map.Roles.Values.ToDictionary(p => p.Id, p => p);
            var r = BuildAll();
            foreach (var (fileName, json) in r.SensitiveChest.Concat(r.SensitiveLower))
            {
                var clip = MotionClipData.FromMotion3Json(json, fileName);
                Assert.NotNull(clip, fileName);
                Assert.IsFalse(clip.Loop, fileName);
                float best = 0f;
                for (int c = 0; c < clip.CurveCount; c++)
                {
                    var p = byId[clip.Ids[c]];
                    Assert.AreEqual(p.Default, clip.Curves[c].Evaluate(clip.Length), 1e-3f, fileName + "/" + clip.Ids[c] + ": 끝에서 기본값으로 안 돌아온다");
                    float half = Mathf.Max(p.Max - p.Default, p.Default - p.Min);
                    for (int i = 0; i <= 60; i++)
                        best = Mathf.Max(best, Mathf.Abs(clip.Curves[c].Evaluate(clip.Length * i / 60f) - p.Default) / half);
                }
                Assert.GreaterOrEqual(best, 0.3f, fileName + ": 진폭이 너무 작다(계약 하한 0.3)");
            }
        }

        [Test]
        public void SensitiveClips_SurviveWithoutHeadX()
        {
            // 머리 X 역할이 없는 모델(도리도리 불가)에서도 몸·얼굴 채널로 6클립이 생성된다.
            var set = Live2DParamResolverTests.StandardSet().Where(p => p.Id != "ParamAngleX").ToList();
            var map = Live2DParamResolver.Resolve(set, new string[0], Live2DParamResolverTests.LookOwned);
            var r = Live2DMotionCatalog.Build(map, EmotionSlots.All, needIdle: false, needTouch: false, needReact: false);
            Assert.AreEqual(3, r.SensitiveChest.Count); Assert.AreEqual(3, r.SensitiveLower.Count);
        }
```

`clip.Loop`가 `MotionClipData`에 없으면 기존 `TouchClips_DoNotLoop_AndReturnToStart`가 루프 여부를 어떻게 검사하는지 보고 같은 방식으로 바꾼다(그 테스트가 쓰는 속성 이름을 그대로 쓴다).

- [ ] **Step 2: 실패 확인**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Characters.Tests.Live2DMotionCatalogTests" -testResults results.xml -logFile test.log; grep -c "error CS" test.log
```
Expected: `error CS` 1건 이상(`SensitiveChest`·`needSensitive` 없음).

- [ ] **Step 3: 결과 클래스·Build 시그니처 확장**

`Live2DMotionCatalog.cs`의 `Live2DAutoSetResult`를 교체:

```csharp
    public sealed class Live2DAutoSetResult
    {
        public readonly List<(string slot, string fileName, string json)> Expressions = new List<(string, string, string)>();
        public readonly List<(string fileName, string json)> Idle = new List<(string, string)>();
        public readonly List<(string fileName, string json)> Touch = new List<(string, string)>();
        /// <summary>감정 전환 반응(2026-08-29 추가) — 비루프 단발, 파일명에 "react_"+mood를 담아 재생 쪽에서 골라낸다.</summary>
        public readonly List<(string fileName, string json)> React = new List<(string, string)>();
        /// <summary>민감 부위 단계 반응(스펙 2026-09-09 §4-1) — Chest/LowerBody 파츠 그룹 motions에만 연결되고 전신 터치 풀에는 들어가지 않는다.
        /// 파일명 "_sN_" 토큰으로 단계를 고른다(Live2DAutoSet.PickStagedFile).</summary>
        public readonly List<(string fileName, string json)> SensitiveChest = new List<(string, string)>();
        public readonly List<(string fileName, string json)> SensitiveLower = new List<(string, string)>();
        /// <summary>건너뜀·요약 — 진단 카드에 그대로 붙인다.</summary>
        public readonly List<string> Notes = new List<string>();
        public bool IsEmpty => Expressions.Count == 0 && Idle.Count == 0 && Touch.Count == 0 && React.Count == 0
                               && SensitiveChest.Count == 0 && SensitiveLower.Count == 0;
    }
```

`Build` 시그니처를 교체:

```csharp
        public static Live2DAutoSetResult Build(Live2DRoleMap map, IReadOnlyCollection<string> emptyEmotionSlots,
            bool needIdle, bool needTouch, bool needReact = true, bool needSensitive = true)
```

`Build` 안 `if (needReact) { … }` 블록 뒤, `return r;` 앞에 추가:

```csharp
            if (needSensitive)
            {
                // 민감 부위 단계 클립(스펙 2026-09-09 §4-1) — 3D touch/chest·touch/lower s0/s1/s2와 같은 어휘. 얼굴(홍조·눈썹·입)을 클립에 내장한다.
                AddClip(r.SensitiveChest, r.Notes, "oma_touch_chest_s0_flinch.motion3.json", 1.6f, false, 0.3f, ChestFlinchCurves(map));
                AddClip(r.SensitiveChest, r.Notes, "oma_touch_chest_s1_shrink_shake.motion3.json", 2.0f, false, 0.3f, ChestShrinkShakeCurves(map));
                AddClip(r.SensitiveChest, r.Notes, "oma_touch_chest_s2_swat_angry.motion3.json", 1.8f, false, 0.3f, ChestSwatAngryCurves(map));
                AddClip(r.SensitiveLower, r.Notes, "oma_touch_lower_s0_guard.motion3.json", 1.6f, false, 0.3f, LowerGuardCurves(map));
                AddClip(r.SensitiveLower, r.Notes, "oma_touch_lower_s1_crouch_shy.motion3.json", 2.0f, false, 0.3f, LowerCrouchShyCurves(map));
                AddClip(r.SensitiveLower, r.Notes, "oma_touch_lower_s2_stomp_angry.motion3.json", 2.0f, false, 0.3f, LowerStompAngryCurves(map));
            }
```

- [ ] **Step 4: 클립 커브 6종 + 도리도리 키 헬퍼 추가**

`Live2DMotionCatalog.cs`의 클립 정의 구역 끝(클래스 닫는 중괄호 앞)에 추가:

```csharp
        // ── 민감 부위 단계 클립(스펙 2026-09-09 §4-1) ──────────────────────────

        /// <summary>도리도리 키: t0 다음 반주기부터 +amp/−amp를 번갈아 cycles회 왕복하고 마지막 반주기에 0으로 돌아온다.
        /// 반주기(period/2)는 0.11초 이상으로 잡는다(단조 보간이라 키가 곧 극값 — 더 짧으면 페이드 0.3s에 묻힌다).</summary>
        static void AppendShake(List<(float t, float f)> keys, float t0, float amp, int cycles, float period)
        {
            float half = period * 0.5f, t = t0, sign = 1f;
            for (int i = 0; i < cycles * 2; i++) { t += half; keys.Add((t, sign * amp)); sign = -sign; }
            keys.Add((t + half, 0f));
        }

        static (float t, float f)[] Shake(float t0, float amp, int cycles, float period, float end, params (float t, float f)[] lead)
        {
            var keys = new List<(float t, float f)>(lead);
            AppendShake(keys, t0, amp, cycles, period);
            if (keys[keys.Count - 1].t < end) keys.Add((end, 0f));
            return keys.ToArray();
        }

        /// <summary>가슴 s0 — 움찔 뒤로: 몸 Z 반동·머리 Y 튐·머리 X 살짝 돌림 + 홍조 빠르게 + 눈웃음 찡그림 + 눈썹 치켜뜸 + 입꼬리 살짝.</summary>
        static List<(string id, float[] seg)> ChestFlinchCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.28f, -0.6f), (0.7f, -0.4f), (1.1f, 0.08f), (1.6f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.25f, 0.5f), (0.6f, 0.3f), (1f, -0.05f), (1.6f, 0f));
            Add(c, m, Live2DRole.HeadX, (0f, 0f), (0.3f, -0.3f), (0.9f, -0.2f), (1.6f, 0f));
            Add(c, m, Live2DRole.Cheek, (0f, 0f), (0.25f, 1f), (1.1f, 1f), (1.6f, 0f));
            Add(c, m, Live2DRole.EyeSmileL, (0f, 0f), (0.3f, 0.6f), (1.1f, 0.55f), (1.6f, 0f));
            Add(c, m, Live2DRole.EyeSmileR, (0f, 0f), (0.3f, 0.6f), (1.1f, 0.55f), (1.6f, 0f));
            Add(c, m, Live2DRole.BrowLY, (0f, 0f), (0.22f, 0.8f), (0.9f, 0.5f), (1.6f, 0f));
            Add(c, m, Live2DRole.BrowRY, (0f, 0f), (0.22f, 0.8f), (0.9f, 0.5f), (1.6f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.3f, -0.4f), (1f, -0.3f), (1.6f, 0f));
            return c;
        }

        /// <summary>가슴 s1 — 움츠림 유지 + 고개 돌린 뒤 도리도리 3회(±0.7, 0.3s 주기) + 홍조 + 곤란 눈썹(+) + 입꼬리 처짐.</summary>
        static List<(string id, float[] seg)> ChestShrinkShakeCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.3f, -0.5f), (1.5f, -0.45f), (2f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.3f, -0.4f), (1.5f, -0.35f), (2f, 0f));
            Add(c, m, Live2DRole.HeadX, Shake(0.55f, 0.7f, 3, 0.3f, 2f, (0f, 0f), (0.3f, -0.6f), (0.55f, -0.6f)));
            Add(c, m, Live2DRole.Cheek, (0f, 0f), (0.25f, 1f), (1.6f, 1f), (2f, 0f));
            Add(c, m, Live2DRole.BrowLForm, (0f, 0f), (0.35f, 0.6f), (1.6f, 0.55f), (2f, 0f));
            Add(c, m, Live2DRole.BrowRForm, (0f, 0f), (0.35f, 0.6f), (1.6f, 0.55f), (2f, 0f));
            Add(c, m, Live2DRole.BrowLAngle, (0f, 0f), (0.35f, 0.5f), (1.6f, 0.45f), (2f, 0f));
            Add(c, m, Live2DRole.BrowRAngle, (0f, 0f), (0.35f, 0.5f), (1.6f, 0.45f), (2f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.35f, -0.5f), (1.6f, -0.45f), (2f, 0f));
            Add(c, m, Live2DRole.EyeSmileL, (0f, 0f), (0.35f, 0.4f), (1.6f, 0.4f), (2f, 0f));
            Add(c, m, Live2DRole.EyeSmileR, (0f, 0f), (0.35f, 0.4f), (1.6f, 0.4f), (2f, 0f));
            return c;
        }

        /// <summary>가슴 s2 — 밀치기: 몸 Z 앞으로 튐·몸 X 흔들림 + 빠른 도리도리 4회(±1.0, 0.22s 주기) + 화난 눈썹(−)·입꼬리 −0.9. 홍조 없음.</summary>
        static List<(string id, float[] seg)> ChestSwatAngryCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.2f, 0.7f), (0.5f, -0.2f), (0.9f, 0.1f), (1.8f, 0f));
            Add(c, m, Live2DRole.BodyX, (0f, 0f), (0.2f, 0.4f), (0.45f, -0.35f), (0.7f, 0.2f), (1.1f, 0f), (1.8f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.2f, -0.3f), (1f, -0.2f), (1.8f, 0f));
            Add(c, m, Live2DRole.HeadX, Shake(0.12f, 1f, 4, 0.22f, 1.8f, (0f, 0f), (0.12f, 0.3f)));
            Add(c, m, Live2DRole.BrowLForm, (0f, 0f), (0.2f, -1f), (1.3f, -0.9f), (1.8f, 0f));
            Add(c, m, Live2DRole.BrowRForm, (0f, 0f), (0.2f, -1f), (1.3f, -0.9f), (1.8f, 0f));
            Add(c, m, Live2DRole.BrowLAngle, (0f, 0f), (0.2f, -0.8f), (1.3f, -0.7f), (1.8f, 0f));
            Add(c, m, Live2DRole.BrowRAngle, (0f, 0f), (0.2f, -0.8f), (1.3f, -0.7f), (1.8f, 0f));
            Add(c, m, Live2DRole.BrowLY, (0f, 0f), (0.2f, -0.6f), (1.3f, -0.5f), (1.8f, 0f));
            Add(c, m, Live2DRole.BrowRY, (0f, 0f), (0.2f, -0.6f), (1.3f, -0.5f), (1.8f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.2f, -0.9f), (1.3f, -0.8f), (1.8f, 0f));
            return c;
        }

        /// <summary>아래 s0 — 웅크림 움찔: 몸 Y 내려앉음·몸 Z 뒤로·머리 숙임 + 홍조 + 눈썹 치켜뜸 + 눈웃음 + 입꼬리 살짝.</summary>
        static List<(string id, float[] seg)> LowerGuardCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyY, (0f, 0f), (0.28f, -0.4f), (0.8f, -0.3f), (1.2f, 0.05f), (1.6f, 0f));
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.28f, -0.4f), (0.8f, -0.25f), (1.6f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.25f, -0.5f), (0.8f, -0.35f), (1.6f, 0f));
            Add(c, m, Live2DRole.Cheek, (0f, 0f), (0.25f, 1f), (1.1f, 1f), (1.6f, 0f));
            Add(c, m, Live2DRole.BrowLY, (0f, 0f), (0.22f, 0.7f), (0.9f, 0.45f), (1.6f, 0f));
            Add(c, m, Live2DRole.BrowRY, (0f, 0f), (0.22f, 0.7f), (0.9f, 0.45f), (1.6f, 0f));
            Add(c, m, Live2DRole.EyeSmileL, (0f, 0f), (0.3f, 0.5f), (1.1f, 0.45f), (1.6f, 0f));
            Add(c, m, Live2DRole.EyeSmileR, (0f, 0f), (0.3f, 0.5f), (1.1f, 0.45f), (1.6f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.3f, -0.3f), (1f, -0.25f), (1.6f, 0f));
            return c;
        }

        /// <summary>아래 s1 — 웅크림 유지·몸 Z 떨림 + 고개 돌린 뒤 도리도리 3회(±0.6) + 홍조 + 곤란 눈썹(+) + 입꼬리 −0.6.</summary>
        static List<(string id, float[] seg)> LowerCrouchShyCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyY, (0f, 0f), (0.3f, -0.7f), (1.6f, -0.65f), (2f, 0f));
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.3f, -0.15f), (0.6f, 0.15f), (0.9f, -0.15f), (1.2f, 0.15f), (1.5f, -0.1f), (2f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.3f, -0.6f), (1.6f, -0.55f), (2f, 0f));
            Add(c, m, Live2DRole.HeadX, Shake(0.55f, 0.6f, 3, 0.3f, 2f, (0f, 0f), (0.3f, -0.5f), (0.55f, -0.5f)));
            Add(c, m, Live2DRole.Cheek, (0f, 0f), (0.25f, 1f), (1.6f, 1f), (2f, 0f));
            Add(c, m, Live2DRole.BrowLForm, (0f, 0f), (0.35f, 0.6f), (1.6f, 0.55f), (2f, 0f));
            Add(c, m, Live2DRole.BrowRForm, (0f, 0f), (0.35f, 0.6f), (1.6f, 0.55f), (2f, 0f));
            Add(c, m, Live2DRole.BrowLAngle, (0f, 0f), (0.35f, 0.5f), (1.6f, 0.45f), (2f, 0f));
            Add(c, m, Live2DRole.BrowRAngle, (0f, 0f), (0.35f, 0.5f), (1.6f, 0.45f), (2f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.35f, -0.6f), (1.6f, -0.55f), (2f, 0f));
            return c;
        }

        /// <summary>아래 s2 — 발구름: 몸 Y 리듬(−0.3 → +0.5 → −0.6 → +0.2)·몸 Z 앞으로 + 빠른 도리도리 4회(±1.0) + 화난 눈썹(−)·입꼬리 −1. 홍조 없음.</summary>
        static List<(string id, float[] seg)> LowerStompAngryCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyY, (0f, 0f), (0.15f, -0.3f), (0.35f, 0.5f), (0.6f, -0.6f), (0.85f, 0.2f), (1.1f, -0.2f), (1.5f, 0f), (2f, 0f));
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.2f, 0.6f), (0.6f, 0.3f), (1.2f, 0.05f), (2f, 0f));
            Add(c, m, Live2DRole.HeadX, Shake(0.12f, 1f, 4, 0.22f, 2f, (0f, 0f), (0.12f, 0.3f)));
            Add(c, m, Live2DRole.BrowLForm, (0f, 0f), (0.2f, -1f), (1.4f, -0.9f), (2f, 0f));
            Add(c, m, Live2DRole.BrowRForm, (0f, 0f), (0.2f, -1f), (1.4f, -0.9f), (2f, 0f));
            Add(c, m, Live2DRole.BrowLAngle, (0f, 0f), (0.2f, -0.8f), (1.4f, -0.7f), (2f, 0f));
            Add(c, m, Live2DRole.BrowRAngle, (0f, 0f), (0.2f, -0.8f), (1.4f, -0.7f), (2f, 0f));
            Add(c, m, Live2DRole.BrowLY, (0f, 0f), (0.2f, -0.7f), (1.4f, -0.6f), (2f, 0f));
            Add(c, m, Live2DRole.BrowRY, (0f, 0f), (0.2f, -0.7f), (1.4f, -0.6f), (2f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.2f, -1f), (1.4f, -0.9f), (2f, 0f));
            return c;
        }
```

`Add`는 `params (float t, float f)[] keys`를 받으므로 `Shake(...)`가 돌려주는 배열을 그대로 넘길 수 있다.

- [ ] **Step 5: `WriteAll`에 두 목록 추가**

`Live2DAutoSet.WriteAll`의 `written += PruneAndWrite(r.React, model3DirAbs, r.Notes);` 아래에 추가:

```csharp
            written += PruneAndWrite(r.SensitiveChest, model3DirAbs, r.Notes);
            written += PruneAndWrite(r.SensitiveLower, model3DirAbs, r.Notes);
```

- [ ] **Step 6: 통과 확인**

```bash
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Characters.Tests.Live2DMotionCatalogTests" -testResults results.xml -logFile test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1; grep -o '<test-case[^>]*result="Failed"[^>]*' results.xml | grep -o 'fullname="[^"]*"'
```
Expected: `failed="0"`. 진폭 계약이나 도리도리 횟수에서 실패하면 해당 커브의 키 값을 위 표 범위 안에서 키운다(도리도리 amp를 줄이지 말 것).

- [ ] **Step 7: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DMotionCatalog.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DAutoSet.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/Live2DMotionCatalogTests.cs && git commit -q -m "feat(live2d): 민감 부위 단계 클립 6종(chest/lower s0·s1·s2, 도리도리·홍조·눈썹 내장) 자동 생성 (스펙 §4-1)"
```

---

### Task 5: `Apply/Unapply` 그룹 연결·`NeedsSensitiveTopUp`·`HasDrawablePrefixes`

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DAutoSet.cs` (`Unapply` 63-80, `Apply` 136-146, 새 메서드)
- Modify: `Assets/Scripts/OpenMascotAI/Characters/CharacterManifest.cs` (`AllMotionFiles` 근처)
- Test: `Assets/Tests/EditMode/Characters/Live2DAutoSetTests.cs`

- [ ] **Step 1: 실패하는 테스트 추가**

`Live2DAutoSetTests.cs` 클래스 끝에 추가:

```csharp
        static CharacterManifest WithSensitiveGroups(string[] chestMotions = null, string[] lowerMotions = null, string[] chestDrawables = null)
        {
            var m = new CharacterManifest();
            m.partGroups = new[]
            {
                new PartGroup { name = Vrm.VrmBoneGroups.Chest, bones = new[] { Vrm.VrmBoneGroups.Chest }, motions = chestMotions ?? new string[0], drawableIdPrefixes = chestDrawables ?? new string[0] },
                new PartGroup { name = Vrm.VrmBoneGroups.LowerBody, bones = new[] { Vrm.VrmBoneGroups.LowerBody }, motions = lowerMotions ?? new string[0] },
            };
            return m;
        }

        static Live2DAutoSetResult SensitiveOnlyResult()
        {
            var r = new Live2DAutoSetResult();
            r.SensitiveChest.Add(("oma_touch_chest_s0_flinch.motion3.json", "{}"));
            r.SensitiveChest.Add(("oma_touch_chest_s1_shrink_shake.motion3.json", "{}"));
            r.SensitiveLower.Add(("oma_touch_lower_s0_guard.motion3.json", "{}"));
            return r;
        }

        [Test]
        public void Apply_WiresSensitiveClipsIntoChestAndLowerGroups_Only()
        {
            var m = WithSensitiveGroups();
            m.touchMotions = new[] { "artist/poke.motion3.json" };
            var summary = Live2DAutoSet.Apply(m, SensitiveOnlyResult(), "live2d/");
            CollectionAssert.AreEqual(new[] { "live2d/oma_touch_chest_s0_flinch.motion3.json", "live2d/oma_touch_chest_s1_shrink_shake.motion3.json" }, m.partGroups[0].motions);
            CollectionAssert.AreEqual(new[] { "live2d/oma_touch_lower_s0_guard.motion3.json" }, m.partGroups[1].motions);
            CollectionAssert.AreEqual(new[] { "artist/poke.motion3.json" }, m.touchMotions);   // 다른 목록은 손대지 않는다(보충 경로)
            Assert.AreEqual(0, m.idleMotions.Length); Assert.AreEqual(0, m.reactMotions.Length);
            Assert.IsTrue(summary.Any(s => s.Contains("가슴")) && summary.Any(s => s.Contains("아래")));
        }

        [Test]
        public void Apply_SensitiveGroup_KeepsAuthorMotions_AndAppends()
        {
            var m = WithSensitiveGroups(chestMotions: new[] { "artist/chest.motion3.json" });
            Live2DAutoSet.Apply(m, SensitiveOnlyResult(), "");
            CollectionAssert.AreEqual(new[] { "artist/chest.motion3.json", "oma_touch_chest_s0_flinch.motion3.json", "oma_touch_chest_s1_shrink_shake.motion3.json" }, m.partGroups[0].motions);
        }

        [Test]
        public void Apply_SensitiveGroup_MissingGroup_NotesAndContinues()
        {
            var m = new CharacterManifest();   // partGroups 비어 있음(Normalize 전)
            var summary = Live2DAutoSet.Apply(m, SensitiveOnlyResult(), "");
            Assert.IsTrue(summary.Any(s => s.Contains("그룹이 없어")));
        }

        [Test]
        public void Unapply_ClearsOwnSensitiveGroupMotions_KeepsAuthor()
        {
            var m = WithSensitiveGroups(
                chestMotions: new[] { "artist/chest.motion3.json", "oma_touch_chest_s0_flinch.motion3.json" },
                lowerMotions: new[] { "live2d/oma_touch_lower_s2_stomp_angry.motion3.json" });
            var summary = Live2DAutoSet.Unapply(m);
            CollectionAssert.AreEqual(new[] { "artist/chest.motion3.json" }, m.partGroups[0].motions);
            Assert.AreEqual(0, m.partGroups[1].motions.Length);
            Assert.IsTrue(summary.Any(s => s.Contains("민감 부위 반응 모션 2개")));
        }

        [Test]
        public void NeedsSensitiveTopUp_RequiresOwnSet_AndMissingGroupClips()
        {
            // 조건(스펙 §5-1): Live2D ∧ (대기/터치/반응에 oma_ 있음) ∧ (Chest 또는 LowerBody에 oma_ 없음)
            var noSet = WithSensitiveGroups(); noSet.touchMotions = new[] { "artist/poke.motion3.json" };
            Assert.IsFalse(Live2DAutoSet.NeedsSensitiveTopUp(noSet), "자동 세트 없음(Lucia) → 보충 안 함");

            var setNoGroups = WithSensitiveGroups(); setNoGroups.touchMotions = new[] { "oma_touch_shy.motion3.json" };
            Assert.IsTrue(Live2DAutoSet.NeedsSensitiveTopUp(setNoGroups));

            var setIdleOnly = WithSensitiveGroups(); setIdleOnly.idleMotions = new[] { "live2d/oma_idle_breath.motion3.json" };
            Assert.IsTrue(Live2DAutoSet.NeedsSensitiveTopUp(setIdleOnly));

            var half = WithSensitiveGroups(chestMotions: new[] { "oma_touch_chest_s0_flinch.motion3.json" });
            half.reactMotions = new[] { "oma_react_happy.motion3.json" };
            Assert.IsTrue(Live2DAutoSet.NeedsSensitiveTopUp(half), "한쪽만 있어도 보충");

            var done = WithSensitiveGroups(chestMotions: new[] { "oma_touch_chest_s0_flinch.motion3.json" }, lowerMotions: new[] { "oma_touch_lower_s0_guard.motion3.json" });
            done.touchMotions = new[] { "oma_touch_shy.motion3.json" };
            Assert.IsFalse(Live2DAutoSet.NeedsSensitiveTopUp(done));

            var authorInGroups = WithSensitiveGroups(chestMotions: new[] { "artist/chest.motion3.json" }, lowerMotions: new[] { "artist/lower.motion3.json" });
            authorInGroups.touchMotions = new[] { "oma_touch_shy.motion3.json" };
            Assert.IsTrue(Live2DAutoSet.NeedsSensitiveTopUp(authorInGroups), "원작자 파일만 있으면 oma_ 없음으로 본다(덧붙임)");

            var vrm = WithSensitiveGroups(); vrm.Kind = CharacterKind.Vrm; vrm.touchMotions = new[] { "oma_touch_shy.motion3.json" };
            Assert.IsFalse(Live2DAutoSet.NeedsSensitiveTopUp(vrm));
            Assert.IsFalse(Live2DAutoSet.NeedsSensitiveTopUp(null));
        }

        [Test]
        public void Manifest_HasDrawablePrefixes_ReflectsUserMapping()
        {
            var m = WithSensitiveGroups(chestDrawables: new[] { "ArtMesh42" });
            Assert.IsTrue(m.HasDrawablePrefixes(Vrm.VrmBoneGroups.Chest));
            Assert.IsFalse(m.HasDrawablePrefixes(Vrm.VrmBoneGroups.LowerBody));
            Assert.IsFalse(m.HasDrawablePrefixes("NoSuchGroup"));
            Assert.IsFalse(new CharacterManifest().HasDrawablePrefixes(Vrm.VrmBoneGroups.Chest));
        }
```

`CharacterManifest.Kind`에 setter가 있다(`set => type = …`). `PartGroup`은 `OpenMascotAI.Characters` 네임스페이스라 테스트 파일 상단 `using OpenMascotAI.Characters;`가 이미 있으면 그대로, 없으면 추가한다.

- [ ] **Step 2: 실패 확인**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Characters.Tests.Live2DAutoSetTests" -testResults results.xml -logFile test.log; grep -c "error CS" test.log
```
Expected: `error CS` 1건 이상.

- [ ] **Step 3: `CharacterManifest.HasDrawablePrefixes` 추가**

`CharacterManifest.cs`의 `AllMotionFiles()` 메서드 바로 위에 추가:

```csharp
        /// <summary>파츠 그룹(이름)에 사용자가 지정한 드로어블 접두사가 하나라도 있는가 — 2D 민감 부위 자동 영역의
        /// 활성 판정(스펙 2026-09-09 §3-3: 지정이 있으면 자동 영역을 끈다). 그룹이 없으면 false.</summary>
        public bool HasDrawablePrefixes(string groupName)
        {
            if (partGroups == null || string.IsNullOrEmpty(groupName)) return false;
            foreach (var g in partGroups)
                if (g != null && g.name == groupName)
                    return g.drawableIdPrefixes != null && g.drawableIdPrefixes.Any(p => !string.IsNullOrEmpty(p));
            return false;
        }
```
(`CharacterManifest.cs`에 `using System.Linq;`가 없으면 추가.)

- [ ] **Step 4: `Apply`·`Unapply`·`NeedsSensitiveTopUp` 구현**

`Live2DAutoSet.Apply`의 `m.reactMotions = WireMotions(...)` 줄 아래에 추가:

```csharp
            WireGroup(m, Vrm.VrmBoneGroups.Chest, r.SensitiveChest, b, "가슴 반응 모션", summary);
            WireGroup(m, Vrm.VrmBoneGroups.LowerBody, r.SensitiveLower, b, "아래 반응 모션", summary);
```

`WireMotions` 메서드 아래에 추가:

```csharp
        /// <summary>민감 부위 단계 클립을 파츠 그룹(Chest/LowerBody) motions에 연결(스펙 2026-09-09 §4-3) — 규칙은 WireMotions와 같다.
        /// 그룹이 없으면(Normalize 전 매니페스트) 요약에 남기고 넘어간다.</summary>
        static void WireGroup(CharacterManifest m, string token, List<(string fileName, string json)> built, string baseDir, string label, List<string> summary)
        {
            if (built.Count == 0) return;
            if (m.partGroups != null)
                foreach (var g in m.partGroups)
                    if (g != null && g.name == token) { g.motions = WireMotions(g.motions, built, baseDir, label, summary); return; }
            summary.Add(label + ": " + token + " 그룹이 없어 연결 못 함");
        }

        static bool IsSensitiveGroup(PartGroup g)
            => g != null && (g.name == Vrm.VrmBoneGroups.Chest || g.name == Vrm.VrmBoneGroups.LowerBody);

        /// <summary>
        /// 로드 시 민감 부위 클립 보충 조건(스펙 2026-09-09 §5-1): Live2D이고, 대기/터치/반응 어느 목록에든 자동 생성물(oma_)이 있고
        /// (= "만들기"를 누른 캐릭터), Chest 또는 LowerBody 그룹 motions에 자동 생성물이 하나도 없다. 삭제 버튼을 누른 뒤에는
        /// 두 번째 조건이 거짓이 되어 다시 보충하지 않는다(만들기를 눌러야 생김).
        /// </summary>
        public static bool NeedsSensitiveTopUp(CharacterManifest m)
        {
            if (m == null || m.Kind == CharacterKind.Vrm) return false;
            if (!HasOwnFiles(m.idleMotions) && !HasOwnFiles(m.touchMotions) && !HasOwnFiles(m.reactMotions)) return false;
            bool chest = false, lower = false;
            if (m.partGroups != null)
                foreach (var g in m.partGroups)
                {
                    if (g == null) continue;
                    if (g.name == Vrm.VrmBoneGroups.Chest) chest = HasOwnFiles(g.motions);
                    else if (g.name == Vrm.VrmBoneGroups.LowerBody) lower = HasOwnFiles(g.motions);
                }
            return !chest || !lower;
        }
```

`Unapply`의 `int idle = RemoveOwn(...)` 줄 뒤(요약 추가 전)에 추가:

```csharp
            int sensitive = 0;
            if (m.partGroups != null)
                foreach (var g in m.partGroups)
                    if (IsSensitiveGroup(g)) sensitive += RemoveOwn(ref g.motions);
```
그리고 `if (react > 0) summary.Add(...)` 줄 아래에:

```csharp
            if (sensitive > 0) summary.Add("민감 부위 반응 모션 " + sensitive + "개 연결 해제");
```

- [ ] **Step 5: 통과 확인**

```bash
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Characters.Tests.Live2DAutoSetTests" -testResults results.xml -logFile test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1
```
Expected: `failed="0"` (기존 `Unapply_ClearsOnlyOwnReferences`의 `summary.Count == 4`도 유지).

- [ ] **Step 6: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DAutoSet.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterManifest.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/Live2DAutoSetTests.cs && git commit -q -m "feat(live2d): 민감 클립을 Chest/LowerBody 그룹에 연결·해제, NeedsSensitiveTopUp 조건, HasDrawablePrefixes (스펙 §4-3·§5-1)"
```

---

### Task 6: 절차 폴백 — 역할 맵 기반·도리도리·얼굴 채널

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Characters/ProceduralTouchReaction.cs` (전체 교체)
- Modify: `Assets/Scripts/OpenMascotAI/Characters/Motion/CubismMotionDriver.cs`
- Test: `Assets/Tests/EditMode/Characters/SensitiveTouchTests.cs:139-156`

- [ ] **Step 1: 기존 테스트를 새 계약으로 교체 + 추가**

`SensitiveTouchTests.cs`의 `ProceduralReaction_DampsToZeroAndFadesCheek`를 아래 세 테스트로 교체:

```csharp
        [Test]
        public void ProceduralReaction_DampsToZeroAndFadesCheek()
        {
            var r = new ProceduralTouchReaction();
            r.Start(stage: 0, now: 10f);
            Assert.IsTrue(r.IsActive(10.1f));
            var early = r.Sample(10.1f);
            Assert.IsTrue(early.CheekActive);
            Assert.Greater(early.Cheek, 0.5f, "홍조는 빠르게 올라온다");
            Assert.AreNotEqual(0f, early.BodyX, "몸 비틀림 진동");
            var end = r.Sample(10f + ProceduralTouchReaction.Duration);
            Assert.AreEqual(0f, end.Cheek, 0.05f, "끝에서 홍조 소거");
            Assert.AreEqual(0f, end.BodyX, 0.05f, "끝에서 진동 감쇠");
            Assert.IsFalse(r.IsActive(10f + ProceduralTouchReaction.Duration + 0.01f));
        }

        static int HeadShakeSignChanges(ProceduralTouchReaction r, float start)
        {
            int changes = 0, last = 0;
            for (int i = 0; i <= 600; i++)
            {
                float v = r.Sample(start + ProceduralTouchReaction.Duration * i / 600f).HeadX;
                int s = v > 0.05f ? 1 : v < -0.05f ? -1 : 0;
                if (s != 0 && last != 0 && s != last) changes++;
                if (s != 0) last = s;
            }
            return changes;
        }

        [Test]
        public void ProceduralReaction_ShakesHead_MoreWithStage()
        {
            // 스펙 2026-09-09 §6: 도리도리 단계 0 = 2회, 1 = 3회, 2 = 4회(부호 변화 3·5·7회 이상), 진폭도 커진다.
            var r = new ProceduralTouchReaction();
            r.Start(0, 0f); int c0 = HeadShakeSignChanges(r, 0f);
            r.Start(1, 100f); int c1 = HeadShakeSignChanges(r, 100f);
            r.Start(2, 200f); int c2 = HeadShakeSignChanges(r, 200f);
            Assert.GreaterOrEqual(c0, 3); Assert.GreaterOrEqual(c1, 5); Assert.GreaterOrEqual(c2, 7);
            Assert.Less(c0, c1); Assert.Less(c1, c2);
            float Peak(int stage, float start) { r.Start(stage, start); float m = 0f; for (int i = 0; i <= 600; i++) m = Mathf.Max(m, Mathf.Abs(r.Sample(start + ProceduralTouchReaction.Duration * i / 600f).HeadX)); return m; }
            Assert.Greater(Peak(2, 300f), Peak(0, 400f));
            Assert.LessOrEqual(Peak(2, 500f), 1f, "정규화 단위(−1..1)를 넘지 않는다");
        }

        [Test]
        public void ProceduralReaction_FaceChannels_TroubledThenAngry_NoBlushWhenAngry()
        {
            var r = new ProceduralTouchReaction();
            r.Start(1, 0f); var shy = r.Sample(0.4f);
            Assert.Greater(shy.Brow, 0f, "1단계 눈썹은 곤란(+)");
            Assert.Less(shy.Mouth, 0f);
            Assert.IsTrue(shy.CheekActive);
            r.Start(2, 10f); var angry = r.Sample(10.4f);
            Assert.Less(angry.Brow, -0.5f, "2단계 눈썹은 화남(−)");
            Assert.Less(angry.Mouth, shy.Mouth, "2단계 입꼬리가 더 내려간다");
            Assert.IsFalse(angry.CheekActive, "2단계는 홍조를 쓰지 않는다");
        }
```

- [ ] **Step 2: 실패 확인**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Characters.Tests.SensitiveTouchTests" -testResults results.xml -logFile test.log; grep -c "error CS" test.log
```
Expected: `error CS` 1건 이상(`CheekActive`·`HeadX`·`Brow` 없음).

- [ ] **Step 3: `ProceduralTouchReaction` 교체**

파일 전체를 다음으로 교체:

```csharp
using System;

namespace OpenMascotAI.Characters
{
    /// <summary>
    /// Live2D 절차 터치 반응(스펙 2026-08-28 §6, 2026-09-09 §6 강화): 매핑된 그룹 클립이 없을 때의 폴백.
    /// 정규화 단위(−1..+1, 홍조 0..1)로 채널을 샘플링하는 순수 함수 — 실제 파라미터 범위 환산은 소비자(CubismMotionDriver)가
    /// 역할 맵으로 한다. 몸/머리 비틀림 감쇠 진동 + 도리도리(머리 X) + 눈썹·입꼬리 + 홍조 엔벨로프.
    /// </summary>
    public sealed class ProceduralTouchReaction
    {
        public const float Duration = 1.8f;      // 초 — 채널 공통 수명
        const float TwistFreq = 3.2f;            // Hz — 움찔거림 주기
        const float ShakeStart = 0.15f;          // 초 — 도리도리 시작
        const float CheekRise = 0.15f;           // 초 — 홍조 도달
        const float CheekFall = 0.4f;            // 초 — 끝나기 전 소거 구간
        const float FaceRise = 0.2f, FaceFall = 0.4f;

        public readonly struct Offsets
        {
            /// <summary>몸 X/Z·머리 X/Z: 덧셈용 정규화 오프셋(−1..+1). Brow(눈썹 모양)·Mouth(입꼬리)도 덧셈. Cheek은 덮어쓰기(0..1), CheekActive=false면 쓰지 않는다.</summary>
            public readonly float BodyX, BodyZ, HeadX, HeadZ, Brow, Mouth, Cheek;
            public readonly bool CheekActive;
            public Offsets(float bodyX, float bodyZ, float headX, float headZ, float brow, float mouth, float cheek, bool cheekActive)
            { BodyX = bodyX; BodyZ = bodyZ; HeadX = headX; HeadZ = headZ; Brow = brow; Mouth = mouth; Cheek = cheek; CheekActive = cheekActive; }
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

            // 비틀림: 감쇠 진동(정규화 진폭 — 몸 0.35/머리 Z 0.25 기준, 단계별 배율)
            float amp = _stage == 0 ? 0.8f : _stage == 1 ? 1.0f : 1.4f;
            float osc = amp * (float)(Math.Exp(-3.0 * t / Duration) * Math.Sin(2.0 * Math.PI * TwistFreq * t));
            if (_stage == 2) osc = -osc;   // 화난 몸짓은 반대 방향으로 홱(2026-08-28 결정 유지)

            // 도리도리: ShakeStart부터 cycles회 순수 사인(부호 변화 = 2×cycles−1), 그 뒤 0
            int cycles = _stage == 0 ? 2 : _stage == 1 ? 3 : 4;
            float freq = _stage == 2 ? 4.5f : 3.5f;
            float shakeAmp = _stage == 0 ? 0.4f : _stage == 1 ? 0.6f : 0.9f;
            float ts = t - ShakeStart;
            float shake = ts >= 0f && ts <= cycles / freq ? shakeAmp * (float)Math.Sin(2.0 * Math.PI * freq * ts) : 0f;

            // 얼굴: 눈썹(0·1단계 곤란 +, 2단계 화남 −)·입꼬리(−), 부드러운 엔벨로프
            float faceEnv = (t < FaceRise ? t / FaceRise : 1f) * (t > Duration - FaceFall ? (Duration - t) / FaceFall : 1f);
            float brow = (_stage == 2 ? -0.8f : 0.4f) * faceEnv;
            float mouth = (_stage == 0 ? -0.3f : _stage == 1 ? -0.5f : -0.9f) * faceEnv;

            // 홍조: 0·1단계만
            bool cheekActive = _stage < 2;
            float rise = t < CheekRise ? t / CheekRise : 1f;
            float fall = t > Duration - CheekFall ? (Duration - t) / CheekFall : 1f;
            float cheek = cheekActive ? rise * fall : 0f;

            return new Offsets(0.35f * osc, 0.2f * osc, shake + 0.15f * osc, 0.25f * osc, brow, mouth, cheek, cheekActive);
        }
    }
}
```

- [ ] **Step 4: `CubismMotionDriver` — 역할 맵 바인드·적용**

`CubismMotionDriver.cs`에서 `using` 아래에 `using OpenMascotAI.Characters.AutoGen;`을 추가하고, 필드·메서드를 다음과 같이 바꾼다.

기존:
```csharp
        readonly ProceduralTouchReaction _touch = new ProceduralTouchReaction();
        bool _touchTwist;

        public void StartTouchReaction(int stage, bool twist) { _touch.Start(stage, Time.time); _touchTwist = twist; }
```
교체:
```csharp
        readonly ProceduralTouchReaction _touch = new ProceduralTouchReaction();
        /// <summary>절차 반응이 쓰는 역할 → 파라미터(스펙 2026-09-09 §6) — 로더가 ResolveRoleMap 결과를 넘긴다. null이면 반응 생략.</summary>
        Dictionary<Live2DRole, Live2DParamDescriptor> _touchRoles;

        public void BindTouchRoles(Live2DRoleMap map) { _touchRoles = map?.Roles; }

        /// <summary>클립이 없을 때의 절차 반응 시작(비틀림·도리도리·얼굴·홍조 전부 — 클립이 있으면 호출하지 않는다).</summary>
        public void StartTouchReaction(int stage) { _touch.Start(stage, Time.time); }
```

`Unbind()`에 `_touchRoles = null;`을 추가.

`OnLateUpdate()`의 `if (_touch.IsActive(Time.time)) { … }` 블록을 교체:

```csharp
            if (_touch.IsActive(Time.time) && _touchRoles != null)
            {
                var o = _touch.Sample(Time.time);
                AddRole(Live2DRole.BodyX, o.BodyX); AddRole(Live2DRole.BodyZ, o.BodyZ);
                AddRole(Live2DRole.HeadX, o.HeadX); AddRole(Live2DRole.HeadZ, o.HeadZ);
                AddRole(Live2DRole.BrowLForm, o.Brow); AddRole(Live2DRole.BrowRForm, o.Brow);
                AddRole(Live2DRole.BrowLAngle, o.Brow); AddRole(Live2DRole.BrowRAngle, o.Brow);
                AddRole(Live2DRole.MouthForm, o.Mouth);
                // 홍조는 덮어쓰기(모션과 합산하면 1을 넘는다) — 2단계는 쓰지 않는다
                if (o.CheekActive) SetRole(Live2DRole.Cheek, o.Cheek);
            }
```

`AddParameter` 메서드를 다음 둘로 교체:

```csharp
        /// <summary>정규화 오프셋(−1..+1)을 파라미터 범위(기본값 기준 반폭)로 환산해 더한다. 역할·파라미터가 없으면 조용히 생략.</summary>
        void AddRole(Live2DRole role, float f)
        {
            if (_params == null || _touchRoles == null || !_touchRoles.TryGetValue(role, out var d) || !_params.TryGetValue(d.Id, out var p)) return;
            p.Value += f >= 0f ? f * (d.Max - d.Default) : f * (d.Default - d.Min);
        }

        void SetRole(Live2DRole role, float f)
        {
            if (_params == null || _touchRoles == null || !_touchRoles.TryGetValue(role, out var d) || !_params.TryGetValue(d.Id, out var p)) return;
            p.Value = Live2DCurveWriter.Level(d, f);
        }
```

- [ ] **Step 5: 컴파일 — `StartTouchReaction(stage, twist:)` 호출부 임시 정리**

`EmotialController.cs:250`의 `if (sensitive) _character.Driver.StartTouchReaction(stage, twist: clip == null);`을 `if (sensitive && clip == null) _character.Driver.StartTouchReaction(stage);`로 바꾼다(Task 9에서 이 분기를 다시 쓴다). 그 밖에 `StartTouchReaction(`을 부르는 곳이 있는지 확인:

```bash
grep -rn "StartTouchReaction(" Assets/Scripts Assets/Tests | grep -v "public void StartTouchReaction"
```
Expected: `EmotialController.cs` 1곳뿐.

- [ ] **Step 6: 통과 확인**

```bash
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Characters.Tests.SensitiveTouchTests" -testResults results.xml -logFile test.log; grep -c "error CS" test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1
```
Expected: `0` 그리고 `failed="0"`.

- [ ] **Step 7: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/ProceduralTouchReaction.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Motion/CubismMotionDriver.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Live2D/EmotialController.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/SensitiveTouchTests.cs && git commit -q -m "feat(live2d): 절차 터치 폴백 — 역할 맵 기반 환산·도리도리·눈썹/입꼬리, 1.8s (스펙 §6)"
```

---

### Task 7: 로더 — `ResolveRoleMap` 공용화·얼굴 앵커 탐지·영역·보충·드라이버 바인드

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.Sensitive.cs`
- Modify: `Assets/Scripts/OpenMascotAI/Characters/LoadedCharacter.cs` (필드 추가)
- Modify: `Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.cs:147-157` (LoadSteps 배선)
- Modify: `Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs:602-624` (역할 맵 구성 교체), `648-650` (진단 줄)

이 태스크는 Unity 씬·모델이 필요해 EditMode 순수 테스트가 없다. 검증은 배치 컴파일 + 전체 EditMode 회귀 + Task 10의 PlayMode.

- [ ] **Step 1: `LoadedCharacter`에 필드 추가**

`LoadedCharacter.cs`의 `public readonly List<string> RebuildDiagnostics = …` 줄 아래에 추가:

```csharp
        /// <summary>2D 민감 부위 자동 영역(스펙 2026-09-09 §3) — 로더가 눈·입 드로어블로 추정. 못 찾으면 null(수동 매핑만).</summary>
        public AutoGen.Live2DSensitiveRegions SensitiveRegions;
```

- [ ] **Step 2: `CharacterLoader.Sensitive.cs` 생성**

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Live2D.Cubism.Core;
using OpenMascotAI.Characters.AutoGen;
using UnityEngine;

namespace OpenMascotAI.Characters
{
    /// <summary>2D 민감 부위(스펙 2026-09-09): 역할 맵 공용 구성, 얼굴 앵커 탐지 → 자동 영역, 로드 시 단계 클립 보충.</summary>
    public static partial class CharacterLoader
    {
        /// <summary>
        /// 자동 생성기용 역할 맵 구성 — 매핑 창 "만들기"와 로더(보충·절차 반응)가 같은 결정을 쓴다(스펙 §5-2).
        /// 파라미터 목록(모델) + cdi3 표시 이름(보조 힌트, 못 읽으면 notes에 남기고 표준 ID 단계만) + 런타임 소유 ID(금지) + 시선 소유 ID.
        /// </summary>
        public static Live2DRoleMap ResolveRoleMap(LoadedCharacter c, Model3Info info, CharacterManifest m, string model3DirAbs, List<string> notes)
        {
            var names = new Dictionary<string, string>();
            if (info != null && !string.IsNullOrEmpty(info.DisplayInfo) && !string.IsNullOrEmpty(model3DirAbs))
            {
                try { names = Live2DAutoSet.DisplayNamesFromJson(File.ReadAllText(Path.Combine(model3DirAbs, info.DisplayInfo))); }
                catch (Exception e) { notes?.Add("cdi3를 읽지 못해 이름 힌트를 건너뜁니다(" + e.GetType().Name + ")"); }
            }
            var descs = new List<Live2DParamDescriptor>();
            if (c?.Model != null)
                foreach (var p in c.Model.Parameters)
                    descs.Add(new Live2DParamDescriptor
                    {
                        Id = p.Id, Min = p.MinimumValue, Max = p.MaximumValue, Default = p.DefaultValue,
                        DisplayName = names.TryGetValue(p.Id, out var n) ? n : "",
                    });
            return Live2DParamResolver.Resolve(descs, RuntimeOwnedParameterIds(m, info), LookOwnedParameterIds(m));
        }

        /// <summary>model3 폴더(절대) — 캐릭터 폴더 안일 때만. 밖이거나 해석 불가면 null(매니페스트는 사용자가 손댈 수 있는 텍스트다).</summary>
        static string Model3DirInside(string characterDir, CharacterManifest m, out string baseDir)
        {
            var m3 = CharacterPaths.NormalizeRelative(m.model3);
            baseDir = m3.Contains("/") ? m3.Substring(0, m3.LastIndexOf('/') + 1) : "";
            try
            {
                var abs = Path.GetDirectoryName(Path.GetFullPath(Path.Combine(characterDir, m3.Replace('/', Path.DirectorySeparatorChar))));
                return !string.IsNullOrEmpty(abs) && CharacterPaths.IsInside(characterDir, abs) ? abs : null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// 로드 시 민감 부위 단계 클립 보충(스펙 §5) — 조건은 <see cref="Live2DAutoSet.NeedsSensitiveTopUp"/>. 6클립만 생성·기록·연결·저장.
        /// BuildMotions 앞에서 불러야 새 파일이 모션 사전에 실린다. 실패는 진단에만 남기고 로드는 계속.
        /// </summary>
        static void TopUpSensitiveClips(LoadedCharacter c, string dir, CharacterManifest m, Live2DRoleMap map, List<string> diag)
        {
            if (!Live2DAutoSet.NeedsSensitiveTopUp(m)) return;
            var model3DirAbs = Model3DirInside(dir, m, out var baseDir);
            if (model3DirAbs == null) { diag.Add("민감 부위 반응 클립 보충 실패: model3 경로가 캐릭터 폴더 밖이거나 해석 불가"); return; }
            var result = Live2DMotionCatalog.Build(map, new string[0], needIdle: false, needTouch: false, needReact: false, needSensitive: true);
            int written = Live2DAutoSet.WriteAll(model3DirAbs, result);
            if (written == 0)
            {
                diag.Add("민감 부위 반응 클립: 쓸 파라미터 없음 → 절차 폴백");
                diag.AddRange(result.Notes);
                return;
            }
            var wired = Live2DAutoSet.Apply(m, result, baseDir);
            bool saved = m.Save(dir);
            diag.Add("민감 부위 반응 클립 " + written + "개 보충(가슴 " + result.SensitiveChest.Count + "·아래 " + result.SensitiveLower.Count + ")"
                     + (saved ? "" : " — ⚠ 매니페스트 저장 실패(다음 실행에 다시 보충)"));
            diag.AddRange(wired);
            diag.AddRange(result.Notes);
        }

        /// <summary>
        /// 얼굴 앵커 탐지 → 자동 영역(스펙 §3-1·§3-2). 눈(깜빡임 파라미터)·입(립싱크 파라미터)을 최소↔최대로 두 번 갱신해
        /// 정점이 움직인 드로어블을 찾는다. 파라미터는 원래 값으로 되돌린다. 마지막 RefreshParameterStore/ForceUpdateNow 앞에서 부른다.
        /// </summary>
        static void EstimateSensitiveRegions(LoadedCharacter c, CharacterManifest m, Model3Info info, List<string> diag)
        {
            var model = c?.Model;
            if (model == null || m == null) return;
            var drawables = model.Drawables;
            if (drawables == null || drawables.Length == 0) return;
            var ci = model.CanvasInformation;
            float canvasH = ci.PixelsPerUnit > 0f ? ci.CanvasHeight / ci.PixelsPerUnit : 1f;
            float eps = canvasH * 0.002f;

            if (!TryProbeMovedBounds(model, drawables, new HashSet<string>(Live2DOwnedParameters.BlinkOwnedParameterIds(info), StringComparer.Ordinal), eps, out var eyes))
            { diag.Add("민감 부위 자동 영역: 눈 드로어블을 찾지 못해 생략 — 매핑 창에서 수동 지정"); return; }
            Rect? mouth = TryProbeMovedBounds(model, drawables, new HashSet<string>(Live2DOwnedParameters.MouthOwnedParameterIds(m, info), StringComparer.Ordinal), eps, out var mr) ? mr : (Rect?)null;

            Rect? all = null;
            foreach (var d in drawables) { var b = BoundsOf(d); if (b.HasValue) all = all.HasValue ? Union(all.Value, b.Value) : b; }
            if (!all.HasValue) return;

            c.SensitiveRegions = Live2DSensitiveRegions.Estimate(eyes, mouth, all.Value);
            diag.Add("민감 부위 자동 영역: " + c.SensitiveRegions.Describe() + (mouth.HasValue ? "" : " (입 미탐지 → 눈 높이 폴백)"));
        }

        /// <summary>ids 파라미터를 전부 최소 → 최대로 흔들었을 때 바운즈가 eps 이상 움직인 드로어블들의 합집합 바운즈. 값은 복원한다.</summary>
        static bool TryProbeMovedBounds(CubismModel model, CubismDrawable[] drawables, HashSet<string> ids, float eps, out Rect bounds)
        {
            bounds = default;
            var ps = model.Parameters.Where(p => p != null && ids.Contains(p.Id)).ToList();
            if (ps.Count == 0) return false;
            var saved = ps.Select(p => p.Value).ToArray();
            try
            {
                foreach (var p in ps) p.Value = p.MinimumValue;
                model.ForceUpdateNow();
                var a = drawables.Select(BoundsOf).ToArray();
                foreach (var p in ps) p.Value = p.MaximumValue;
                model.ForceUpdateNow();
                var b = drawables.Select(BoundsOf).ToArray();
                bool any = false; var acc = new Rect();
                for (int i = 0; i < drawables.Length; i++)
                {
                    if (!a[i].HasValue || !b[i].HasValue) continue;
                    var ra = a[i].Value; var rb = b[i].Value;
                    float moved = Mathf.Max((ra.center - rb.center).magnitude, Mathf.Abs(ra.height - rb.height), Mathf.Abs(ra.width - rb.width));
                    if (moved < eps) continue;
                    var u = Union(ra, rb);
                    acc = any ? Union(acc, u) : u; any = true;
                }
                bounds = acc;
                return any;
            }
            finally
            {
                for (int i = 0; i < ps.Count; i++) ps[i].Value = saved[i];
                model.ForceUpdateNow();
            }
        }

        static Rect? BoundsOf(CubismDrawable d)
        {
            var v = d != null ? d.VertexPositions : null;   // 로드 1회 — 할당 getter여도 된다
            if (v == null || v.Length == 0) return null;
            float xMin = float.MaxValue, xMax = float.MinValue, yMin = float.MaxValue, yMax = float.MinValue;
            foreach (var p in v) { if (p.x < xMin) xMin = p.x; if (p.x > xMax) xMax = p.x; if (p.y < yMin) yMin = p.y; if (p.y > yMax) yMax = p.y; }
            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        static Rect Union(Rect a, Rect b)
            => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
    }
}
```

- [ ] **Step 3: `LoadSteps` 배선**

`CharacterLoader.cs`의 try 블록(현재 `Wire(...)` … `model.ForceUpdateNow();`)을 다음으로 교체:

```csharp
            try
            {
                Wire(loaded, info, manifest, ctx);
                PerfProbe.MarkCharacterLoad("wire");
                BuildExpressions(loaded, dir, manifest, loaded.Diagnostics);
                PerfProbe.MarkCharacterLoad("expressions");
                // 역할 맵(스펙 2026-09-09 §5-2 공용) — 절차 폴백 환산과 보충 생성이 같은 맵을 쓴다
                var roleMap = ResolveRoleMap(loaded, info, manifest, Path.GetDirectoryName(model3Path), loaded.Diagnostics);
                if (loaded.Driver != null) loaded.Driver.BindTouchRoles(roleMap);
                TopUpSensitiveClips(loaded, dir, manifest, roleMap, loaded.Diagnostics);   // BuildMotions 앞 — 새 파일을 사전에 실으려면
                BuildMotions(loaded, dir, manifest, loaded.Diagnostics);
                SuggestSensitiveGroups(loaded, manifest, loaded.Diagnostics);
                EstimateSensitiveRegions(loaded, manifest, info, loaded.Diagnostics);   // 마지막 RefreshParameterStore/ForceUpdateNow 앞
                PerfProbe.MarkCharacterLoad("motions");
                Normalize(loaded);
                var upd = root.GetComponent<CubismUpdateController>();
                if (upd != null) upd.Refresh();
                // ParameterStore 재바인드 — 반드시 ForceUpdateNow 앞.
                // SDK 함정: CubismModel.Revive()는 InstantiateFrom 시점에 딱 한 번 돌면서 RefreshParameterStore()로
                // GetComponent<CubismParameterStore>()를 잡는다. 그런데 CubismModel3Json.ToModel(..., OW:true)은
                // 인스턴스화가 끝난 뒤에야 CubismParameterStore를 붙이고, Revive()는 이미 살아났으면 즉시 되돌아간다
                // → CubismModel._parameterStore가 null로 남고 OnModelUpdate가 RestoreParameters()를 부르지 않는다.
                // 기준선 복원이 없으면 Multiply(눈깜빡임)·Additive(호흡·표정 Add) 블렌드가 매 프레임 누적되어
                // 눈이 감긴 채 굳고 파라미터가 포화된다. SDK가 공개한 RefreshParameterStore()가 정확히 이 용도다.
                model.RefreshParameterStore();
                model.ForceUpdateNow();
            }
```
(기존 주석은 그대로 둔다. `RebuildMotions`는 변경하지 않는다.)

- [ ] **Step 4: 매핑 창 `OnGenerate`를 공용 함수로 교체**

`CharacterMappingController.OnGenerate`에서 아래 블록(`// cdi3 표시 이름은 보조 힌트 …`부터 `var map = Live2DParamResolver.Resolve(...)`까지)을:

```csharp
            // cdi3 표시 이름은 보조 힌트 — 없거나 못 읽어도 표준 ID 단계는 그대로 간다(스펙 §9)
            var names = new Dictionary<string, string>();
            var preNotes = new List<string>();
            if (!string.IsNullOrEmpty(info.DisplayInfo))
            {
                try { names = Live2DAutoSet.DisplayNamesFromJson(File.ReadAllText(Path.Combine(model3DirAbs, info.DisplayInfo))); }
                catch (System.Exception e) { preNotes.Add("cdi3를 읽지 못해 이름 힌트를 건너뜁니다(" + e.GetType().Name + ")"); }
            }

            var descs = new List<Live2DParamDescriptor>();
            foreach (var p in C.Model.Parameters)
                descs.Add(new Live2DParamDescriptor
                {
                    Id = p.Id, Min = p.MinimumValue, Max = p.MaximumValue, Default = p.DefaultValue,
                    DisplayName = names.TryGetValue(p.Id, out var n) ? n : "",
                });

            // 런타임 소유 파라미터는 생성에서 배제한다(스펙 §4) — 목록의 단일 출처는 CharacterLoader다.
            var banned = CharacterLoader.RuntimeOwnedParameterIds(M, info);
            var map = Live2DParamResolver.Resolve(descs, banned, CharacterLoader.LookOwnedParameterIds(M));
```
다음으로 교체:
```csharp
            // 역할 맵 구성은 로더와 공용(스펙 2026-09-09 §5-2) — cdi3 힌트·금지 목록·시선 소유를 같은 함수가 정한다.
            var preNotes = new List<string>();
            var map = CharacterLoader.ResolveRoleMap(C, info, M, model3DirAbs, preNotes);
```

같은 메서드의 성공 진단 줄:
```csharp
                { AutoGenDoneLabel + " 표정 " + result.Expressions.Count + "·대기 " + result.Idle.Count + "·터치 " + result.Touch.Count };
```
을
```csharp
                { AutoGenDoneLabel + " 표정 " + result.Expressions.Count + "·대기 " + result.Idle.Count + "·터치 " + result.Touch.Count
                  + "·민감 " + (result.SensitiveChest.Count + result.SensitiveLower.Count) };
```
으로 바꾼다. 이제 `Live2DParamDescriptor`·`Live2DParamResolver`를 이 파일에서 더 쓰지 않으면 남은 `using`은 그대로 둬도 된다(미사용 using은 에러가 아니다).

- [ ] **Step 5: 컴파일 + 회귀**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath . -logFile build.log; grep -c "error CS" build.log
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults results.xml -logFile test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1
```
Expected: `0`, 그리고 실패는 서드파티 `OrtUnityEnvTest.GetOrtLibPathExists` 1건뿐.

- [ ] **Step 6: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.Sensitive.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.Sensitive.cs.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/LoadedCharacter.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs && git commit -q -m "feat(live2d): 로더 — ResolveRoleMap 공용화, 눈·입 드로어블 탐지로 민감 영역 추정, 로드 시 단계 클립 보충, 드라이버 역할 바인드 (스펙 §3-1·§5)"
```

---

### Task 8: 히트 서비스 — 영역 토큰 반환 + 매핑 창 pick 보정

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Live2D/CharacterHitService.cs` (필드 33-38, `TryHitPart` 93-99, `TryHit` 123-157)
- Modify: `Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs:482-494`

- [ ] **Step 1: 히트 월드 좌표 캐시 + 토큰 분류**

`CharacterHitService.cs` 필드 `CubismDrawable _cachedDrawable;` 아래에 추가:

```csharp
        Vector3 _cachedWorldPos;   // 2D 히트점(월드) — 민감 영역 분류용(스펙 2026-09-09 §3-4)
```

`TryHit`의 히트 성공 지점:
```csharp
                    if (HitTriangles(d, _hits[i].WorldPosition)) // 2차: 삼각형
                    {
                        drawable = d;
                        result = true;
                        break;
                    }
```
을
```csharp
                    if (HitTriangles(d, _hits[i].WorldPosition)) // 2차: 삼각형
                    {
                        drawable = d;
                        _cachedWorldPos = _hits[i].WorldPosition;
                        result = true;
                        break;
                    }
```
으로 바꾼다.

`TryHitPart`를 교체:

```csharp
        /// <summary>파츠 ID: 2D = 드로어블 이름(단, 민감 자동 영역 안이면 "Chest"/"LowerBody" 토큰 — 스펙 2026-09-09 §3-4), 3D = 본 그룹 토큰(VrmBoneGroups). 없으면 null. 반환값 = 캐릭터 위 여부.</summary>
        public bool TryHitPart(Vector2 screenPos, out string partId)
        {
            if (_character != null && _character.Kind == CharacterKind.Vrm) return TryHitVrm(screenPos, out partId);
            var ok = TryHit(screenPos, out var d);
            partId = d != null ? d.name : null;
            if (ok && d != null) partId = ClassifySensitive(d) ?? partId;
            return ok;
        }

        /// <summary>히트점을 모델 좌표로 바꿔 자동 영역에 넣어 본다. 사용자가 드로어블을 지정한 그룹은 자동 영역을 끈다(매니페스트를 매번 본다 —
        /// 매핑 창에서 지정한 직후에도 반영). HitTriangles와 같은 변환(드로어블 transform = 모델 로컬)을 쓴다.</summary>
        string ClassifySensitive(CubismDrawable d)
        {
            var regions = _character?.SensitiveRegions; var m = _character?.Manifest;
            if (regions == null || m == null) return null;
            Vector2 local = d.transform.InverseTransformPoint(_cachedWorldPos);
            return regions.Classify(local, chestEnabled: !m.HasDrawablePrefixes(VrmBoneGroups.Chest), lowerEnabled: !m.HasDrawablePrefixes(VrmBoneGroups.LowerBody));
        }
```

- [ ] **Step 2: 매핑 창 pick 모드가 실제 드로어블을 기록하게**

`CharacterMappingController.OnCharacterClicked`를 교체:

```csharp
        void OnCharacterClicked(string partId)
        {
            if (_pickingGroup < 0 || M == null) return;
            // 2D: 히트 서비스는 민감 자동 영역 안이면 드로어블 이름 대신 Chest/LowerBody 토큰을 준다(스펙 2026-09-09 §3-4).
            // 고르기는 실제 드로어블 이름을 접두사로 기록해야 하므로 같은 프레임 캐시에서 드로어블을 다시 꺼낸다(§3-5).
            if (M.Kind != CharacterKind.Vrm)
            {
                var hit = _drag != null ? _drag.HitService : null;
                partId = hit != null && hit.TryHit(Input.mousePosition, out var d) && d != null ? d.name : null;
            }
            if (string.IsNullOrEmpty(partId)) return;
            if (_pickingGroup < M.partGroups.Length)
            {
                var g = M.partGroups[_pickingGroup];
                if (M.Kind == CharacterKind.Vrm) g.bones = CharacterUiModel.ToggleInList(g.bones, partId, true);
                else g.drawableIdPrefixes = CharacterUiModel.ToggleInList(g.drawableIdPrefixes, partId, true);
                SaveManifest();
            }
            SetPicking(-1);
            Populate();
        }
```
파일에 `using UnityEngine;`이 이미 있는지 확인(`Input` 사용). `_drag`의 타입이 `CharacterDragController`이고 `HitService` 공개 필드가 있음은 `CharacterDragController.cs:19`에서 확인.

- [ ] **Step 3: 컴파일**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath . -logFile build.log; grep -c "error CS" build.log
```
Expected: `0`.

- [ ] **Step 4: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Live2D/CharacterHitService.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs && git commit -q -m "feat(live2d): 히트 서비스가 민감 자동 영역 안이면 Chest/LowerBody 토큰 반환, 매핑 창 고르기는 실제 드로어블 기록 (스펙 §3-4·§3-5)"
```

---

### Task 9: `EmotialController` 2D 민감 분기 — 단계 픽·절차 폴백

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Live2D/EmotialController.cs:86-87` (초기화), `:245-251` (2D 분기), `PickRandom` 근처(헬퍼)

- [ ] **Step 1: 직전 재생 기억 필드 + 초기화**

`IVrmMotionClip _lastTouchClip;` 줄 아래에 추가:
```csharp
        string _lastSensitiveFile;   // 2D 민감 단계 클립 연타 중 같은 파일 반복 회피(스펙 2026-09-09 §4-4)
```
캐릭터 바인드 초기화 줄(`_lastIdleClip = null; _lastTouchClip = null; …`)에 `_lastSensitiveFile = null;`을 추가.

- [ ] **Step 2: 2D 분기 교체**

`PlayTouch`의 2D 분기(현재):
```csharp
            var clip = group != null ? PickRandom(OpenMascotAI.Characters.AutoGen.Live2DAutoSet.FilterBySource(group.motions, MotionPolicy)) : null;
            if (clip != null) PlayMotion(clip);
            else if (!sensitive) PlayMotion();   // 미매핑 파츠/그룹 모션 없음 → 전신 랜덤(기존 폴백)
            // 민감: 모션이 있으면 홍조만, 없으면 절차 반응(비틀림+홍조) — 전신 랜덤 폴백은 반응 취지에 안 맞아 쓰지 않는다
            if (sensitive && clip == null) _character.Driver.StartTouchReaction(stage);
```
을 다음으로 교체:
```csharp
            var files = group != null ? OpenMascotAI.Characters.AutoGen.Live2DAutoSet.FilterBySource(group.motions, MotionPolicy) : null;
            MotionClipData clip = null;
            if (sensitive)
            {
                // 민감(스펙 2026-09-09 §4-4): 로드된 파일 중 단계(s0_/s1_/s2_ 토큰) 픽 → 없으면 절차 폴백. 얼굴(홍조·눈썹)은 클립 안에 있다.
                var file = OpenMascotAI.Characters.AutoGen.Live2DAutoSet.PickStagedFile(LoadedFiles(files), stage, Rand, _lastSensitiveFile);
                if (file != null && _character.Motions.TryGetValue(file, out var staged)) { clip = staged; _lastSensitiveFile = file; }
            }
            else clip = PickRandom(files);
            if (clip != null) PlayMotion(clip);
            else if (!sensitive) PlayMotion();   // 미매핑 파츠/그룹 모션 없음 → 전신 랜덤(기존 폴백)
            // 민감인데 클립이 없음(생성 실패·정책 필터·미보충) → 절차 반응(비틀림+도리도리+얼굴+홍조). 전신 랜덤 폴백은 반응 취지에 안 맞아 쓰지 않는다
            else _character.Driver.StartTouchReaction(stage);
```

`PickRandom` 메서드 바로 위에 헬퍼 추가:
```csharp
        /// <summary>목록 중 모션 사전에 실제로 로드된 파일만(누락 파일이 단계 픽에 뽑혀 무반응이 되지 않게).</summary>
        string[] LoadedFiles(string[] files)
        {
            if (!IsReady || files == null || files.Length == 0) return null;
            var loaded = new List<string>(files.Length);
            foreach (var f in files) if (!string.IsNullOrEmpty(f) && _character.Motions.ContainsKey(f)) loaded.Add(f);
            return loaded.ToArray();
        }
```
`MotionClipData`의 네임스페이스(`OpenMascotAI.Characters.Motion`) using이 이 파일에 이미 있는지 확인(`PlayMotion(MotionClipData clip…)`이 있으므로 있다).

- [ ] **Step 3: 컴파일 + 전체 회귀**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath . -logFile build.log; grep -c "error CS" build.log
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults results.xml -logFile test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1; grep -o '<test-case[^>]*result="Failed"[^>]*' results.xml | grep -o 'fullname="[^"]*"'
```
Expected: `0`, 실패는 `OrtUnityEnvTest.GetOrtLibPathExists`뿐. 총 건수는 기준선 1572 + 이 플랜 신규(Task 1: 2, Task 2: 4, Task 3: 7, Task 4: 7, Task 5: 6, Task 6: +2) = 1600.

- [ ] **Step 4: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Live2D/EmotialController.cs && git commit -q -m "feat(live2d): PlayTouch 2D 민감 분기 — 그룹 클립 단계 픽(로드된 파일만), 없으면 절차 폴백 (스펙 §4-4)"
```

---

### Task 10: 빌드·PlayMode 실측·영역 상수 보정

**Files:**
- Modify(보정 시): `Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DSensitiveRegions.cs` 상수, 같은 테스트 파일의 기대값
- Modify: `docs/superpowers/specs/2026-09-09-live2d-sensitive-touch-design.md` (보정값·실측 결과 머리말)

- [ ] **Step 1: 플레이어 빌드**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath . -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir Builds -logFile playerbuild.log; grep -c "error CS" playerbuild.log; ls -la Builds/OpenMascotAI.exe
```
Expected: `0`, exe 갱신 시각이 지금.

- [ ] **Step 2: 실측 준비 — 사용자에게 요청할 항목**

에이전트는 GUI를 조작할 수 없다. 사용자에게 아래 체크리스트(스펙 §8)를 요청하고 결과를 받는다. 각 항목의 진단은 매핑 창 진단 카드(`민감 부위 자동 영역: 가슴 x[..] y[..] / 아래 …`, `민감 부위 반응 클립 6개 보충`)와 디버그 탭 파츠 표시로 확인한다.

1. hiyori: 가슴 위치 1·2·3회 연타 → 움찔(홍조) / 움츠리며 도리도리(홍조) / 화난 도리도리(홍조 없음). 10초 뒤 다시 1회 → 움찔.
2. hiyori: 아랫부위 3회 → guard / crouch / stomp.
3. LiveroiD: 1·2 반복.
4. 진단 카드에 자동 영역 수치·"보충 6개" 줄, `Builds/Characters/hiyori/lucia.character.json`의 Chest/LowerBody `motions`에 oma_ 3개씩.
5. 머리카락이 덮인 가슴 위치 클릭 → 가슴 반응.
6. 얼굴·팔 클릭 → 기존 일반 터치.
7. 매핑 창 "캐릭터에서 고르기"로 가슴 위치 클릭 → 드로어블 이름(ArtMesh…)이 기록됨. 이후 가슴 클릭은 그 지정을 따름(자동 영역 꺼짐). 지정을 지우면 자동 영역 복귀.
8. Lucia(자동 세트 없음): 가슴 클릭 → 절차 폴백(도리도리·홍조), 보충 없음. "만들기" 후 6클립 생성·재생.
9. 정책 Builtin/Author/Mixed 전환에서 1·8번이 정책대로.
10. 디버그 탭 파츠 표시에 `Chest`/`LowerBody`.

- [ ] **Step 3: 영역 상수 보정(실측에 따라)**

가슴/아래가 실제 위치와 어긋나면 진단 카드의 사각형 수치와 클릭 위치(디버그 탭 파츠 표시로 경계 확인)를 비교해 `Live2DSensitiveRegions`의 상수(`HeadPerEyeMouth`·`ChinBelowMouth`·`ChestTop/Bottom`·`LowerTop/Bottom`·반폭)를 조정한다. 조정하면 Task 3 테스트는 상수를 참조하므로 그대로 통과하지만, `Estimate_ClampsToModelBounds_AndDropsSlivers`의 `0.9f·0.45f` 계수가 새 띠 안에 있는지 확인한다. 조정 후:

```bash
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Characters.Tests.Live2DSensitiveRegionsTests" -testResults results.xml -logFile test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1
```
Expected: `failed="0"`. 스펙 §3-2의 상수 목록도 같은 값으로 고친다.

- [ ] **Step 4: 스펙 머리말에 실측 결과 기록 + 커밋**

스펙 파일 제목 아래에 `> **구현 완료 YYYY-MM-DD** (브랜치 feature/live2d-sensitive-touch, EditMode N/N+1, 빌드 OK, 실측: …)` 한 줄을 추가한다.

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && git add docs/superpowers/specs/2026-09-09-live2d-sensitive-touch-design.md OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DSensitiveRegions.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/Live2DSensitiveRegionsTests.cs && git commit -q -m "docs(spec): Live2D 민감 부위 — 실측 결과·영역 상수 보정 기록"
```

- [ ] **Step 5: 병합**

`superpowers:finishing-a-development-branch` 스킬로 main 병합(ff) 여부를 사용자에게 확인한다.

---

## 자체 검토 결과

- **스펙 커버리지**: §3-1 얼굴 앵커(Task 7), §3-2 영역(Task 3), §3-3 활성 조건(Task 5 `HasDrawablePrefixes` + Task 8 히트 서비스가 매니페스트를 매번 봄 — 스펙의 "로더가 그룹별 활성을 저장"을 "히트 시 판정"으로 구현해 매핑 직후에도 반영), §3-4 토큰(Task 8), §3-5 pick(Task 8), §4-1 6클립(Task 4), §4-2 토큰·픽(Task 1·2), §4-3 연결·해제(Task 5), §4-4 재생(Task 9), §5 보충(Task 5·7), §6 절차(Task 6), §7 파일(위 표), §8 테스트·체크리스트(각 태스크·Task 10).
- **스펙과의 편차**: (1) s1 눈썹 부호 = 곤란(+) (스펙 표 오기 정정). (2) 도리도리 주기 s1 0.3s(≈3.3Hz)·s2 0.22s(≈4.5Hz) — 스펙 "약 3.5/5Hz" 범위 안. (3) 절차 폴백의 눈썹 0·1단계 = 곤란 +0.4(스펙 "−0.3" 오기 정정). 이 편차는 Task 10 Step 4에서 스펙에 반영한다.
- **타입 일관성**: `Live2DAutoSetResult.SensitiveChest/SensitiveLower`(Task 4) ↔ `Apply`·`WriteAll`(Task 4·5) ↔ `TopUpSensitiveClips`(Task 7); `Live2DSensitiveRegions.Classify(Vector2, bool, bool)`(Task 3) ↔ 히트 서비스(Task 8); `CubismMotionDriver.BindTouchRoles(Live2DRoleMap)`·`StartTouchReaction(int)`(Task 6) ↔ 로더(Task 7)·EmotialController(Task 6 Step 5·Task 9); `CharacterManifest.HasDrawablePrefixes(string)`(Task 5) ↔ Task 8; `Live2DAutoSet.PickStagedFile(string[], int, Func<int>, string)`(Task 2) ↔ Task 9(`Rand`는 `static int Rand()` — `Func<int>`로 자동 변환).
