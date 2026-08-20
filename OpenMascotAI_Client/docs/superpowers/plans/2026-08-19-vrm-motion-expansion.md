# VRM 기본 모션 확충 · 부드러움 개선 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** VRM 기본 모션 세트를 4개에서 약 47개로 늘리고, 절차적 생성기를 스플라인·팔로우스루·전신 본 기반으로 재작성해 각진 움직임을 없앤다.

**Architecture:** 에디터 전용 저작 라이브러리(`ProjectLucia.Vrma.Authoring`)를 새 asmdef로 분리해 **순수 계산부(키프레임 보간·지연·노이즈)를 테스트 가능**하게 만들고, Unity 내보내기(`VrmAnimationExporter`)만 그 위에 얹는다. 런타임 쪽은 기본 세트를 `idle/<감정>`·`touch/<부위>`·`react/<감정>` 3계층으로 읽도록 `VrmMotionSet`을 확장하고, 재생 시 변주(직전 클립 제외·속도/진폭 랜덤·미러링)를 얹는다.

**Tech Stack:** Unity 6000.3.5f2, C# (asmdef 분리), UniVRM10(`VrmAnimationExporter`/`VrmAnimationImporter`), NUnit EditMode 테스트

**선행 스펙:** `docs/superpowers/specs/2026-08-19-vrm-motion-expansion-design.md`

---

## ⚠️ 실행 전 필독 — 이 프로젝트의 제약

### 1. git 명령을 실행하지 말 것

이 작업 폴더 `Documents/GitHub/OpenMascotte/ProjectLucia`는 **git 리포가 아니다.** 상위로 올라가면 홈 디렉터리 리포가 잡히지만, 그 리포는 **무관한 다른 프로젝트(CoTras)**이고 `.gitignore`의 `/Documents/GitHub/OpenMascotte/` 한 줄로 이 폴더 전체를 무시한다.

- **`git add` / `git commit` / `git add -f`를 실행하지 말 것.** 무시된 경로라 `git add`는 조용히 아무것도 하지 않고, `-f`를 붙이면 무관한 사설 리포를 오염시킨다.
- 사용자가 2026-08-19에 이 상황을 알고 **"일단 커밋 없이 진행"**을 선택했다. 리포를 임의로 `git init` 하지도 말 것.
- 따라서 이 계획의 각 Task는 커밋 대신 **"테스트 통과 확인"으로 마무리**한다.

### 2. 테스트 실행 방법

Unity 에디터로 이 프로젝트를 **열어둔 채로는 배치모드가 프로젝트 잠금 때문에 실패한다.** 먼저 에디터를 닫는다.

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode `
  -projectPath "C:\Users\USERNAME\Documents\GitHub\OpenMascotte\ProjectLucia" `
  -runTests -testPlatform EditMode -testFilter "ProjectLucia.Characters.Tests" `
  -testResults "$env:TEMP\vrma-tests-1.xml" -logFile "$env:TEMP\vrma-tests-1.log"
```

- **`-quit`를 절대 붙이지 말 것.** `-runTests`와 함께 쓰면 테스트가 실행되기 전에 에디터가 종료되어 결과 파일이 안 나온다(과거 실측 함정).
- 실행 후 프로세스가 끝날 때까지 기다린 뒤 결과 확인:
  ```powershell
  Select-String -Path "$env:TEMP\vrma-tests-1.xml" -Pattern "<test-run" | Select-Object -First 1
  ```
  `result="Passed"` 와 `total=` / `passed=` / `failed="0"` 을 확인한다.
- Task마다 `-testResults`/`-logFile`의 숫자를 올려 이전 결과와 섞이지 않게 한다.
- `CharacterPacks/` 폴더가 없으면 `CharacterHostTests` 9건이 실패한다(기존 알려진 현상, 이 작업과 무관). 현재 폴더에는 존재하므로 정상이다.

### 3. 배치모드 rect·베이크 함정

이 계획은 씬을 건드리지 않는다. 씬 수정이 필요해 보이면 계획을 벗어난 것이니 멈추고 보고할 것.

### 4. 스펙 §9 리스크 중 2건은 조사 결과 해당 없음

계획 작성 중 코드로 확인했다. **다시 조사하거나 대응 코드를 넣지 말 것.**

- **고정 바운즈 컬링 — 해당 없음.** `VrmCharacterLoader.cs:85`가 `gltf.EnableUpdateWhenOffscreen()`을 호출해 스킨 메시 바운즈가 매 프레임 재계산된다. `:90-91`의 바운즈 캡처는 컬링 볼륨이 아니라 키·중심(`centerY`) 계산용 1회 측정이다. 동작이 커져도 캐릭터가 사라지지 않는다.
- **배포 복사 — 이미 재귀적.** `CharacterPackPostBuild`가 쓰는 `CharacterLibrary.CopyTree`(`CharacterLibrary.cs:378-389`)가 하위 폴더를 재귀 복사한다. 새 3계층 폴더 구조도 그대로 `Builds/`에 동봉된다.

---

## 파일 구조

### 새로 만드는 것

| 파일 | 책임 |
|---|---|
| `Assets/Scripts/ProjectLucia/Editor/Vrma/ProjectLucia.Vrma.Authoring.asmdef` | 저작 라이브러리 어셈블리(Editor 전용). 테스트가 참조할 수 있게 하는 것이 목적 |
| `Assets/Scripts/ProjectLucia/Editor/Vrma/VrmaCurve.cs` | 순수 수학 — 비균등 Catmull-Rom(Hermite) 보간, Perlin 노이즈 |
| `Assets/Scripts/ProjectLucia/Editor/Vrma/VrmaPose.cs` | 한 시점의 본별 오일러 회전(도) + 힙 오프셋. 안식 자세 정의 |
| `Assets/Scripts/ProjectLucia/Editor/Vrma/VrmaBuilder.cs` | 키프레임·본별 지연·노이즈 → `SampleAt(t)`. **Unity 의존 없음 = 테스트 가능** |
| `Assets/Scripts/ProjectLucia/Editor/Vrma/VrmaExporter.cs` | 골격 생성 + `VrmAnimationExporter`로 `.vrma` 기록. 기존 `VrmaTestGenerator`에서 이관 |
| `Assets/Scripts/ProjectLucia/Editor/Vrma/VrmaPreviewWindow.cs` | 에디터 창 — 실제 VRM에 클립을 물려 재생·클립 넘기기 |
| `Assets/Scripts/ProjectLucia/Editor/Vrma/DefaultMotionCatalog.cs` | 클립 정의 목록 + 생성 메뉴 항목 |
| `Assets/Scripts/ProjectLucia/Characters/Vrm/Motion/DefaultVrmaScan.cs` | 기본 세트 폴더 스캔 → (버킷, 경로) 목록. 런타임, 파일 로드와 분리 |
| `Assets/Tests/EditMode/Characters/VrmaCurveTests.cs` | `VrmaCurve` 테스트 |
| `Assets/Tests/EditMode/Characters/VrmaBuilderTests.cs` | `VrmaBuilder`·`VrmaPose` 테스트 |
| `Assets/Tests/EditMode/Characters/DefaultVrmaScanTests.cs` | 폴더 스캔·버킷 분류 테스트 |

### 수정하는 것

| 파일 | 변경 |
|---|---|
| `Assets/Tests/EditMode/Characters/ProjectLucia.Characters.Tests.asmdef` | `ProjectLucia.Vrma.Authoring` 참조 추가 |
| `Assets/Scripts/ProjectLucia/Characters/CharacterPaths.cs:26-27` | `DefaultVrmaReactDir` 추가 |
| `Assets/Scripts/ProjectLucia/Characters/Vrm/Motion/VrmMotionSet.cs` | 분류 사전 3개 + `LoadDefaults` 재작성 + `Pick`에 제외 인자 |
| `Assets/Scripts/ProjectLucia/Characters/Vrm/Motion/VrmMotionScheduler.cs` | `Play`에 `amplitude` 인자, 레이어 가중치에 곱 |
| `Assets/Scripts/ProjectLucia/Characters/Vrm/VrmBoneGroups.cs` | `TouchFolderOf(group)` 추가 |
| `Assets/Scripts/ProjectLucia/Characters/Vrm/BreathingLayer.cs` | 비대칭 호흡 곡선, 진폭 상향 |
| `Assets/Scripts/ProjectLucia/Characters/Vrm/VrmDriver.cs` | 모션 가중치 노출 + 호흡 감쇠 |
| `Assets/Scripts/ProjectLucia/Live2D/EmotialController.cs` | 감정 상태 보유·전환 반응·부위 접기·직전 클립 제외·속도 랜덤 |

### 삭제하는 것

| 파일 | 이유 |
|---|---|
| `Assets/Scripts/ProjectLucia/Editor/VrmaTestGenerator.cs` (+ `.meta`) | `VrmaBuilder`+`VrmaExporter`+`DefaultMotionCatalog`로 완전 대체. **`.meta`도 같이 지울 것** — 남기면 Unity가 고아 `.meta` 경고를 낸다 |

---

# 단계 1 — 저작 라이브러리

## Task 1: 저작 어셈블리와 보간 수학

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Editor/Vrma/ProjectLucia.Vrma.Authoring.asmdef`
- Create: `Assets/Scripts/ProjectLucia/Editor/Vrma/VrmaCurve.cs`
- Create: `Assets/Tests/EditMode/Characters/VrmaCurveTests.cs`
- Modify: `Assets/Tests/EditMode/Characters/ProjectLucia.Characters.Tests.asmdef`

**배경:** `Assets/Scripts/ProjectLucia/Editor/`에는 asmdef가 없어 그 안의 코드는 `Assembly-CSharp-Editor`(미리 정의된 어셈블리)로 들어간다. asmdef 기반 테스트 어셈블리는 미리 정의된 어셈블리를 **참조할 수 없다.** 그래서 저작 코드를 하위 폴더 `Editor/Vrma/`에 새 asmdef로 격리해야 테스트가 닿는다. asmdef는 **자기 폴더와 그 아래만** 가져가므로 `Editor/` 직속의 다른 파일들은 영향을 받지 않는다.

- [ ] **Step 1: 저작 asmdef 생성**

`Assets/Scripts/ProjectLucia/Editor/Vrma/ProjectLucia.Vrma.Authoring.asmdef`:

```json
{
    "name": "ProjectLucia.Vrma.Authoring",
    "rootNamespace": "ProjectLucia.Vrma",
    "references": [
        "ProjectLucia.Characters",
        "VRM10",
        "UniGLTF",
        "UniGLTF.Utils",
        "UniHumanoid"
    ],
    "includePlatforms": [
        "Editor"
    ],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": false,
    "precompiledReferences": [],
    "autoReferenced": true,
    "defineConstraints": [],
    "versionDefines": [],
    "noEngineReferences": false
}
```

- [ ] **Step 2: 테스트 asmdef에 참조 추가**

`Assets/Tests/EditMode/Characters/ProjectLucia.Characters.Tests.asmdef`의 `references` 배열에 `"ProjectLucia.Vrma.Authoring"`을 추가한다. 결과:

```json
    "references": [
        "UnityEngine.TestRunner",
        "UnityEditor.TestRunner",
        "ProjectLucia.Characters",
        "ProjectLucia.Settings",
        "ProjectLucia.Vrma.Authoring",
        "Live2D.Cubism",
        "VRM10",
        "UniGLTF",
        "UniGLTF.Utils",
        "UniHumanoid"
    ],
```

- [ ] **Step 3: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Characters/VrmaCurveTests.cs`:

```csharp
using NUnit.Framework;
using ProjectLucia.Vrma;

namespace ProjectLucia.Characters.Tests
{
    public class VrmaCurveTests
    {
        static readonly float[] Times = { 0f, 1f, 2.5f, 4f };
        static readonly float[] Values = { 0f, 10f, -5f, 0f };

        [Test]
        public void Sample_PassesThroughEveryKey()
        {
            for (int i = 0; i < Times.Length; i++)
                Assert.AreEqual(Values[i], VrmaCurve.Sample(Times, Values, Times[i]), 1e-4f, "키 " + i);
        }

        [Test]
        public void Sample_ClampsOutsideRange()
        {
            Assert.AreEqual(Values[0], VrmaCurve.Sample(Times, Values, -3f), 1e-4f);
            Assert.AreEqual(Values[3], VrmaCurve.Sample(Times, Values, 99f), 1e-4f);
        }

        [Test]
        public void Sample_ConstantKeys_StayConstant()
        {
            var v = new[] { 7f, 7f, 7f, 7f };
            for (float t = 0f; t <= 4f; t += 0.13f)
                Assert.AreEqual(7f, VrmaCurve.Sample(Times, v, t), 1e-4f, "t=" + t);
        }

        [Test]
        public void Sample_IsC1Continuous_NoVelocityJumpAcrossKeys()
        {
            // 각 키 양옆의 수치 미분이 비슷해야 한다(직선 보간이면 여기서 급변한다).
            const float h = 1e-3f;
            for (int i = 1; i < Times.Length - 1; i++)
            {
                float t = Times[i];
                float before = (VrmaCurve.Sample(Times, Values, t - h) - VrmaCurve.Sample(Times, Values, t - 2f * h)) / h;
                float after = (VrmaCurve.Sample(Times, Values, t + 2f * h) - VrmaCurve.Sample(Times, Values, t + h)) / h;
                Assert.AreEqual(before, after, 0.5f, "키 " + i + "에서 속도 급변");
            }
        }

        [Test]
        public void Sample_TwoKeys_IsLinear()
        {
            var tt = new[] { 0f, 2f };
            var vv = new[] { 0f, 10f };
            Assert.AreEqual(5f, VrmaCurve.Sample(tt, vv, 1f), 1e-4f);
        }

        [Test]
        public void Noise_IsDeterministicForSameSeed_AndDiffersAcrossSeeds()
        {
            float a1 = VrmaCurve.Noise(seed: 3, t: 1.234f, freq: 0.5f);
            float a2 = VrmaCurve.Noise(seed: 3, t: 1.234f, freq: 0.5f);
            float b = VrmaCurve.Noise(seed: 4, t: 1.234f, freq: 0.5f);
            Assert.AreEqual(a1, a2, 0f, "같은 seed는 같은 값이어야 한다");
            Assert.AreNotEqual(a1, b, "다른 seed는 달라야 한다");
        }

        [Test]
        public void Noise_StaysWithinMinusOneToOne()
        {
            for (float t = 0f; t < 20f; t += 0.07f)
            {
                float n = VrmaCurve.Noise(seed: 11, t: t, freq: 0.35f);
                Assert.GreaterOrEqual(n, -1f, "t=" + t);
                Assert.LessOrEqual(n, 1f, "t=" + t);
            }
        }
    }
}
```

- [ ] **Step 4: 테스트가 실패하는지 확인**

Run: 위 "테스트 실행 방법"의 명령(결과 파일 `vrma-tests-1`)
Expected: 컴파일 실패 — `VrmaCurve`를 찾을 수 없음. 로그(`$env:TEMP\vrma-tests-1.log`)에 `error CS0246` 또는 `The type or namespace name 'VrmaCurve' could not be found`.

- [ ] **Step 5: 최소 구현**

`Assets/Scripts/ProjectLucia/Editor/Vrma/VrmaCurve.cs`:

```csharp
using System.Collections.Generic;
using UnityEngine;

namespace ProjectLucia.Vrma
{
    /// <summary>
    /// 절차적 모션 저작용 순수 수학. Unity 씬·에셋에 의존하지 않아 EditMode 테스트로 전부 검증된다.
    /// 보간은 비균등 키 간격을 지원하는 Catmull-Rom(= 이웃 차분으로 접선을 잡은 3차 Hermite) —
    /// 기존 VrmaTestGenerator의 Mathf.Lerp 직선 보간이 "각져 보인다"는 피드백의 직접 원인이었다(스펙 §1.2).
    /// </summary>
    public static class VrmaCurve
    {
        /// <summary>시간 오름차순 키 사이를 C1 연속으로 보간. 범위 밖은 끝값으로 클램프. 키 1개면 그 값.</summary>
        public static float Sample(IReadOnlyList<float> times, IReadOnlyList<float> values, float t)
        {
            int n = times.Count;
            if (n == 0) return 0f;
            if (n == 1 || t <= times[0]) return values[0];
            if (t >= times[n - 1]) return values[n - 1];

            int i = 0;
            while (i < n - 2 && t >= times[i + 1]) i++;   // t는 [times[i], times[i+1])

            float t0 = times[i], t1 = times[i + 1];
            float dt = t1 - t0;
            if (dt <= 1e-6f) return values[i + 1];
            float s = (t - t0) / dt;

            float m0 = Tangent(times, values, i) * dt;
            float m1 = Tangent(times, values, i + 1) * dt;

            float s2 = s * s, s3 = s2 * s;
            float h00 = 2f * s3 - 3f * s2 + 1f;
            float h10 = s3 - 2f * s2 + s;
            float h01 = -2f * s3 + 3f * s2;
            float h11 = s3 - s2;
            return h00 * values[i] + h10 * m0 + h01 * values[i + 1] + h11 * m1;
        }

        /// <summary>키 i의 접선(단위 시간당). 내부 키는 양옆 중심 차분, 끝 키는 한쪽 할선.</summary>
        static float Tangent(IReadOnlyList<float> times, IReadOnlyList<float> values, int i)
        {
            int n = times.Count;
            if (i <= 0) return Secant(times, values, 0, 1);
            if (i >= n - 1) return Secant(times, values, n - 2, n - 1);
            return Secant(times, values, i - 1, i + 1);
        }

        static float Secant(IReadOnlyList<float> times, IReadOnlyList<float> values, int a, int b)
        {
            float d = times[b] - times[a];
            return d <= 1e-6f ? 0f : (values[b] - values[a]) / d;
        }

        /// <summary>
        /// 결정적 1차원 노이즈, 결과 −1..1. 완전 주기적인 사인파만 쓰면 기계적으로 보이므로
        /// 미세 오프셋을 얹는 용도다(스펙 §4.2). seed를 Perlin 격자의 다른 행으로 삼아 시드별로 다른 궤적을 얻는다.
        /// </summary>
        public static float Noise(int seed, float t, float freq)
            => Mathf.Clamp(Mathf.PerlinNoise(t * freq, seed * 7.31f + 0.5f) * 2f - 1f, -1f, 1f);
    }
}
```

- [ ] **Step 6: 테스트 통과 확인**

Run: 위 명령(결과 파일 `vrma-tests-2`)
Expected: `<test-run ... result="Passed" ... failed="0"`. 새로 추가된 7건이 통과.

### ✅ 실제 구현 결과 (2026-08-19 완료 — 221/221 통과)

코드 품질 검토에서 나온 결함을 반영해 **Step 5의 코드에서 두 가지가 달라졌다.** 뒤 Task는 아래 최종 동작을 전제로 작업할 것.

**① `Noise`는 `Mathf.PerlinNoise`를 쓰지 않는다.** 자체 값-노이즈(정수 격자 + 곱셈-xorshift 해시 + smoothstep 보간)로 교체했다. 시그니처 `Noise(int seed, float t, float freq)`는 그대로다.

교체한 이유: Perlin 격자가 256-주기라 `seed * 7.31f`는 **시드 차이 35마다 같은 셀에 겹쳐** 상관계수 0.956이 나왔다. Task 3이 시드를 `_noiseSeed + (int)bone*3 + axis`(대략 11~270)로 만들므로 **실제로 충돌해 여러 본이 같은 방향으로 함께 떨었을 것**이다. 부수적으로 버전 간 재현성과 진폭 압축(±0.3) 문제도 함께 해결됐다.

**`freq` 선택 규칙**: 클립 길이 동안 격자 셀을 **최소 서너 개** 가로지르게 잡는다(`freq × 클립길이 ≳ 3`). 한두 셀만 가로지르면 그 구간에서 노이즈가 사실상 상수가 되어 미세 변주가 아니라 조용한 자세 이동이 된다. Step 5 예시의 `freq: 0.35`는 4.4초 클립에서 1.5셀뿐이므로 **부족하다 — Task 6·10에서 클립을 만들 때 `freq`를 1.0 안팎으로 올려 잡을 것.**

**② `Tangent`에 Fritsch-Carlson 단조성 가드가 추가됐다.** 내부 키에서 좌우 시컨트의 부호가 다르거나 한쪽이 0이면(`left * right <= 0f`) 접선을 0으로 강제한다.

이유: 중심차분 접선은 저작자가 의도한 **홀드 구간을 부풀린다** — 키 값 `{0,70,70,0}`이 70°가 아니라 78.75°까지 솟았다. 카탈로그의 `stretch`·`bow`가 정확히 이 홀드 패턴을 쓴다.

**카탈로그 저작에 미치는 영향(Task 6·10에서 알고 있어야 함):**
- 값이 같은 키를 연속으로 두면 **진짜 평탄한 홀드**가 된다(의도대로 동작).
- 국소 극값 키에서는 속도가 0이 된다 — 손을 흔들다 방향을 바꾸는 지점이 실제로 속도 0인 것과 같아 물리적으로 옳다.
- 단조 통과 키(예: 좌우 스웨이의 중앙 지점)는 좌우 시컨트 부호가 같아 **가드가 걸리지 않고** 속도를 유지한다. 즉 흐름이 죽지 않는다.
- 이 가드는 "모든 키에서 속도 0"(= per-segment SmoothStep, 포즈마다 딱 멈추는 뻣뻣함)과 **다르다.** 극값과 홀드에서만 0이다.

**③ 그 밖의 변경**: `times.Count != values.Count`면 두 개수를 명시한 `ArgumentException`을 던진다. `1e-6f`는 `const float MinDt`로 추출됐다. `n == 0 → 0f`와 NaN 전파는 의도된 동작으로 문서화됐다.

**④ 테스트가 7건 → 18건이 됐다.** 원래 7건은 per-segment SmoothStep 구현으로 바꿔도 전부 통과해 핵심 산출물을 지키지 못했다. 추가된 것: 단조 데이터셋에서 내부 키 속도 = 중심 시컨트(SmoothStep·Lerp 둘 다 탈락), 홀드 오버슛 없음, 극단 비균등 간격 C1, 퇴화 케이스(키 0·1개, 중복 타임스탬프), 노이즈 비자명성·부호 전환·시드 충돌 회귀, 골든값 2건.

**골든값(노이즈 구현을 바꾸면 깨진다):** `Noise(3, 1.234f, 0.5f) = -0.30067492f`, `Noise(42, 7.5f, 0.35f) = 0.49046934f`

---

## Task 2: 포즈 모델

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Editor/Vrma/VrmaPose.cs`
- Create: `Assets/Tests/EditMode/Characters/VrmaBuilderTests.cs` (이 Task에서 포즈 부분만, Task 3에서 빌더 부분 추가)

**배경:** 기존 생성기는 `Dictionary<HumanBodyBones, Quaternion>`를 직접 다뤄 팔 내림 각도(62°/12°)가 포즈 함수마다 반복됐다. 안식 자세를 한 곳에서 정의하고, 카탈로그가 읽기 쉬운 형태로 본을 지정하게 한다. 안식 자세 각도는 런타임 `VrmDriver.RestUpperArmDeg`/`RestLowerArmDeg`를 **단일 출처로 재사용**한다 — 둘이 어긋나면 클립 끝에서 자세가 튄다.

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Characters/VrmaBuilderTests.cs`:

```csharp
using NUnit.Framework;
using ProjectLucia.Characters.Vrm;
using ProjectLucia.Vrma;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
{
    public class VrmaPoseTests
    {
        [Test]
        public void Rest_MatchesRuntimeRestPose()
        {
            var p = VrmaPose.Rest();
            Assert.AreEqual(VrmDriver.RestUpperArmDeg, p.Get(HumanBodyBones.LeftUpperArm).z, 1e-4f);
            Assert.AreEqual(VrmDriver.RestLowerArmDeg, p.Get(HumanBodyBones.LeftLowerArm).z, 1e-4f);
            Assert.AreEqual(-VrmDriver.RestUpperArmDeg, p.Get(HumanBodyBones.RightUpperArm).z, 1e-4f);
            Assert.AreEqual(-VrmDriver.RestLowerArmDeg, p.Get(HumanBodyBones.RightLowerArm).z, 1e-4f);
            Assert.AreEqual(Vector3.zero, p.Get(HumanBodyBones.Head));
            Assert.AreEqual(Vector3.zero, p.HipsOffset);
        }

        [Test]
        public void Set_OverwritesAndIsChainable()
        {
            var p = VrmaPose.Rest()
                .Set(HumanBodyBones.Head, pitch: -3f, yaw: 12f)
                .Set(HumanBodyBones.LeftUpperArm, roll: -70f);
            Assert.AreEqual(new Vector3(-3f, 12f, 0f), p.Get(HumanBodyBones.Head));
            Assert.AreEqual(-70f, p.Get(HumanBodyBones.LeftUpperArm).z, 1e-4f);
        }

        [Test]
        public void Fingers_CurlsAllThreeJointsOfFiveDigits()
        {
            var p = VrmaPose.Rest().Fingers(right: false, curlDeg: 30f);
            Assert.AreEqual(30f, p.Get(HumanBodyBones.LeftIndexProximal).z, 1e-4f);
            Assert.AreEqual(30f, p.Get(HumanBodyBones.LeftIndexIntermediate).z, 1e-4f);
            Assert.AreEqual(30f, p.Get(HumanBodyBones.LeftLittleDistal).z, 1e-4f);
            Assert.AreEqual(Vector3.zero, p.Get(HumanBodyBones.RightIndexProximal), "반대손은 그대로");
        }

        [Test]
        public void Clone_IsIndependent()
        {
            var a = VrmaPose.Rest().Set(HumanBodyBones.Head, yaw: 10f);
            var b = a.Clone().Set(HumanBodyBones.Head, yaw: -10f);
            Assert.AreEqual(10f, a.Get(HumanBodyBones.Head).y, 1e-4f);
            Assert.AreEqual(-10f, b.Get(HumanBodyBones.Head).y, 1e-4f);
        }
    }
}
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: 위 명령(결과 파일 `vrma-tests-3`)
Expected: 컴파일 실패 — `VrmaPose`를 찾을 수 없음.

- [ ] **Step 3: 최소 구현**

`Assets/Scripts/ProjectLucia/Editor/Vrma/VrmaPose.cs`:

```csharp
using System.Collections.Generic;
using ProjectLucia.Characters.Vrm;
using UnityEngine;

namespace ProjectLucia.Vrma
{
    /// <summary>
    /// 한 시점의 포즈 — 본별 로컬 오일러 회전(도, x=pitch·y=yaw·z=roll)과 힙 수평 오프셋(미터).
    /// 안식 자세는 런타임 VrmDriver의 상수를 그대로 쓴다(어긋나면 클립 끝에서 자세가 튄다 — 스펙 §4.3).
    /// </summary>
    public sealed class VrmaPose
    {
        readonly Dictionary<HumanBodyBones, Vector3> _rot = new Dictionary<HumanBodyBones, Vector3>();

        /// <summary>힙 수평 오프셋(미터). 체중 이동용 — 상하 bob은 런타임 BreathingLayer 담당이라 여기선 y를 쓰지 않는다.</summary>
        public Vector3 HipsOffset;

        public Vector3 Get(HumanBodyBones bone) => _rot.TryGetValue(bone, out var v) ? v : Vector3.zero;

        public IEnumerable<KeyValuePair<HumanBodyBones, Vector3>> Rotations => _rot;

        /// <summary>
        /// 공급된 축만 덮어쓰고 나머지는 현재 값을 유지한다(병합). Rest()가 팔 4본에 roll을 미리 넣어 두므로,
        /// 전체 교체 방식이면 .Set(LeftUpperArm, pitch: 8f)가 roll을 조용히 0으로 만들어 팔이 T포즈로 튄다.
        /// 명시적으로 0을 넣고 싶으면 roll: 0f처럼 그 축을 직접 공급한다.
        /// 세 축을 다 공급하는 위치 인자 호출 Set(bone, x, y, z)는 전체 교체와 같다(VrmaBuilder.SampleAt이 의존).
        /// </summary>
        public VrmaPose Set(HumanBodyBones bone, float? pitch = null, float? yaw = null, float? roll = null)
        {
            var cur = Get(bone);
            _rot[bone] = new Vector3(pitch ?? cur.x, yaw ?? cur.y, roll ?? cur.z);
            return this;
        }

        public VrmaPose Hips(float x, float z)
        {
            HipsOffset = new Vector3(x, 0f, z);
            return this;
        }

        /// <summary>한 손 손가락 15본을 같은 각도로 굽힌다(주먹·가벼운 쥠 표현).</summary>
        public VrmaPose Fingers(bool right, float curlDeg)
        {
            int first = (int)(right ? HumanBodyBones.RightThumbProximal : HumanBodyBones.LeftThumbProximal);
            for (int i = 0; i < 15; i++) Set((HumanBodyBones)(first + i), roll: curlDeg);
            return this;
        }

        public VrmaPose Clone()
        {
            var c = new VrmaPose { HipsOffset = HipsOffset };
            foreach (var kv in _rot) c._rot[kv.Key] = kv.Value;
            return c;
        }

        /// <summary>안식 자세: 팔 4본만 내리고 나머지는 identity.</summary>
        public static VrmaPose Rest()
            => new VrmaPose()
                .Set(HumanBodyBones.LeftUpperArm, roll: VrmDriver.RestUpperArmDeg)
                .Set(HumanBodyBones.LeftLowerArm, roll: VrmDriver.RestLowerArmDeg)
                .Set(HumanBodyBones.RightUpperArm, roll: -VrmDriver.RestUpperArmDeg)
                .Set(HumanBodyBones.RightLowerArm, roll: -VrmDriver.RestLowerArmDeg);
    }
}
```

**주의:** `HumanBodyBones`의 손가락 본은 `LeftThumbProximal`부터 15개가 연속으로 나열되어 있다(Thumb/Index/Middle/Ring/Little × Proximal/Intermediate/Distal). `RightThumbProximal`부터도 같다. Step 1의 테스트가 이 가정을 검증한다.

- [ ] **Step 4: 테스트 통과 확인**

Run: 위 명령(결과 파일 `vrma-tests-4`)
Expected: `result="Passed"`, `failed="0"`. `VrmaPoseTests` 4건 통과.

### ✅ 실제 구현 결과 (2026-08-19 완료 — 231/231 통과)

**`Set`은 병합이다(위 코드 블록이 최종본).** 처음 설계했던 전체 교체 방식은 함정이었다 — `Rest()`가 팔 4본에 roll ±62°/±12°를 미리 넣으므로, `.Set(LeftUpperArm, pitch: 8f)`라고 쓰면 roll이 조용히 0이 되어 **그 키프레임에서 팔이 T포즈로 튄다.** 컴파일 에러도 테스트 실패도 아니고 눈으로만 보이는 결함이라, 카탈로그 43개에 퍼진 뒤 찾으면 비싸다. 초안 4개는 매번 `roll:`을 다시 적어서 우연히 피하고 있었으나, 그 정확성이 저작자의 기억력에만 의존하는 상태였다.

**카탈로그 저작에 미치는 영향:** 팔에 스윙을 줄 때 `roll`을 다시 적지 않아도 된다. 명시적으로 0을 원하면 `roll: 0f`로 그 축을 직접 공급한다.

**테스트 4건 → 7건.** `Rest_MatchesRuntimeRestPose`는 이제 arm 4본의 `Vector3` 전체 일치와 `Rotations.Count() == 4`를 검사한다(안식 자세는 "모든 클립이 여기서 시작·종료한다"는 계약의 기준점이라 드리프트하면 클립 끝에서 자세가 튄다). `Fingers` 테스트는 15본 전부를 순회해 `HumanBodyBones` 연속 배치 가정을 완전히 고정한다. 병합 semantics는 양방향 + 위치 인자 호출까지 3건으로 고정했다.

**`Fingers`는 현재 무동작이다.** Task 4의 내보내기 골격에 본이 19개뿐이고 손가락 본이 없어 결과가 조용히 버려진다. 코드 주석에 명시해 뒀다 — 손가락을 쓰려면 `VrmaExporter.Skeleton`을 먼저 확장할 것.

**`Rotations`는 의도적으로 방어 복사를 하지 않는다.** 이론적 캡슐화 누수지만 `VrmaBuilder.SampleAt`이 샘플링마다 호출하는 경로라, 누수보다 할당이 손해다.

---

## Task 3: 빌더 — 키프레임·지연·노이즈

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Editor/Vrma/VrmaBuilder.cs`
- Modify: `Assets/Tests/EditMode/Characters/VrmaBuilderTests.cs` (클래스 추가)

**핵심 설계 — 지연이 안식 자세 계약을 깨지 않게 하는 법:**

본별 지연(`Lag`)은 본 b를 `t − lag[b]` 시각에서 샘플한다. 그런데 마지막 키가 안식 자세여도, `t = 저작길이`에서 지연된 본은 `저작길이 − lag` 시각을 보므로 안식 자세가 **아니다.** 이러면 "모든 클립은 안식 자세로 시작·종료한다"는 계약(스펙 §4.3)이 깨져 클립 끝에서 자세가 튄다.

해결: **클립 길이를 `저작길이 + 최대지연`으로 늘린다.** 마지막 안식 자세 키가 그 여분 구간 동안 유지되므로, `t = 전체길이`에서는 모든 본이 `≥ 저작길이`를 보게 되어 안식 자세가 된다. 노이즈도 같은 이유로 양 끝에서 0이 되는 엔벨로프 `sin(π·t/전체길이)`를 곱한다(기존 `PoseSway`가 쓰던 방식과 동일).

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Characters/VrmaBuilderTests.cs`의 `VrmaPoseTests` 클래스 **아래에** 다음 클래스를 추가한다:

```csharp
    public class VrmaBuilderTests
    {
        static VrmaBuilder Simple(float length = 2f)
            => new VrmaBuilder("test", length)
                .Key(0f, p => { })
                .Key(length * 0.5f, p => p.Set(HumanBodyBones.Head, yaw: 20f))
                .Key(length, p => { });

        [Test]
        public void StartsAndEndsAtRestPose()
        {
            var b = Simple();
            var rest = VrmaPose.Rest();
            foreach (var bone in new[] { HumanBodyBones.Head, HumanBodyBones.LeftUpperArm, HumanBodyBones.Hips })
            {
                Assert.AreEqual(rest.Get(bone), b.SampleAt(0f).Get(bone), "시작 " + bone);
                AssertVectorClose(rest.Get(bone), b.SampleAt(b.Length).Get(bone), 0.5f, "끝 " + bone);
            }
        }

        [Test]
        public void Length_IncludesMaxLag()
        {
            var b = Simple(2f).Lag(HumanBodyBones.Head, 0.15f).Lag(HumanBodyBones.Chest, 0.08f);
            Assert.AreEqual(2.15f, b.Length, 1e-4f);
        }

        [Test]
        public void Lag_DelaysBoneByItsLagSeconds()
        {
            var noLag = Simple(2f);
            var lagged = Simple(2f).Lag(HumanBodyBones.Head, 0.3f);
            // 지연된 본은 0.3초 앞선 시각의 값과 같아야 한다.
            Assert.AreEqual(noLag.SampleAt(0.7f).Get(HumanBodyBones.Head).y,
                            lagged.SampleAt(1.0f).Get(HumanBodyBones.Head).y, 1e-3f);
        }

        [Test]
        public void Lag_DoesNotAffectUnlaggedBones()
        {
            var lagged = Simple(2f).Lag(HumanBodyBones.Head, 0.3f);
            var plain = Simple(2f);
            Assert.AreEqual(plain.SampleAt(0.8f).Get(HumanBodyBones.LeftUpperArm).z,
                            lagged.SampleAt(0.8f).Get(HumanBodyBones.LeftUpperArm).z, 1e-4f);
        }

        [Test]
        public void Noise_IsDeterministic_AndVanishesAtBothEnds()
        {
            var b = Simple(2f).Noise(ampDeg: 3f, freq: 3.0f, seed: 5);
            Assert.AreEqual(b.SampleAt(0.9f).Get(HumanBodyBones.Head).y,
                            b.SampleAt(0.9f).Get(HumanBodyBones.Head).y, 0f);
            var rest = VrmaPose.Rest();
            AssertVectorClose(rest.Get(HumanBodyBones.Head), b.SampleAt(0f).Get(HumanBodyBones.Head), 1e-3f, "시작");
            AssertVectorClose(rest.Get(HumanBodyBones.Head), b.SampleAt(b.Length).Get(HumanBodyBones.Head), 1e-3f, "끝");
        }

        [Test]
        public void Noise_ActuallyChangesMidClipValues()
        {
            var plain = Simple(2f);
            var noisy = Simple(2f).Noise(ampDeg: 3f, freq: 3.0f, seed: 5);
            Assert.AreNotEqual(plain.SampleAt(1.1f).Get(HumanBodyBones.Head).y,
                               noisy.SampleAt(1.1f).Get(HumanBodyBones.Head).y);
        }

        [Test]
        public void FrameCount_Is60FpsOverFullLength()
        {
            var b = Simple(2f);
            Assert.AreEqual(60, b.Fps);
            Assert.AreEqual(121, b.FrameCount);   // 0..120 프레임 = 2.0초
        }

        [Test]
        public void MaxAngularSpeed_StaysUnderSpringBoneSafeLimit()
        {
            // 급격한 회전은 스프링본(머리카락·꼬리)을 튀게 한다 — 스펙 §9.
            var b = Simple(2f);
            Assert.Less(b.MaxAngularSpeedDegPerSec(), VrmaBuilder.SpringBoneSafeDegPerSec);
        }

        static void AssertVectorClose(Vector3 expected, Vector3 actual, float tol, string label)
        {
            Assert.AreEqual(expected.x, actual.x, tol, label + " x");
            Assert.AreEqual(expected.y, actual.y, tol, label + " y");
            Assert.AreEqual(expected.z, actual.z, tol, label + " z");
        }
    }
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: 위 명령(결과 파일 `vrma-tests-5`)
Expected: 컴파일 실패 — `VrmaBuilder`를 찾을 수 없음.

- [ ] **Step 3: 최소 구현**

`Assets/Scripts/ProjectLucia/Editor/Vrma/VrmaBuilder.cs`:

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

namespace ProjectLucia.Vrma
{
    /// <summary>
    /// 절차적 클립 저작기. 키프레임을 스플라인으로 잇고, 본별 지연(팔로우스루)과 미세 노이즈를 얹는다.
    /// Unity 씬·에셋에 의존하지 않는다 — 내보내기는 VrmaExporter의 몫이라 여기는 전부 테스트 가능하다.
    ///
    /// 길이 규약: Length = 저작 길이 + 최대 지연. 마지막 안식 자세 키가 여분 구간 동안 유지되므로
    /// 지연된 본도 t=Length에서 안식 자세가 된다(스펙 §4.3 계약). 노이즈도 양 끝에서 0이 되는 엔벨로프를 쓴다.
    /// </summary>
    public sealed class VrmaBuilder
    {
        /// <summary>이 값을 넘는 각속도는 스프링본을 튀게 한다(스펙 §9). 카탈로그 전 클립이 테스트로 검사받는다.</summary>
        public const float SpringBoneSafeDegPerSec = 420f;

        public string Name { get; }
        public int Fps { get; }
        /// <summary>저작 길이(마지막 키 시각). 지연 여분은 포함하지 않는다.</summary>
        public float AuthoredLength { get; }
        /// <summary>실제 클립 길이 = 저작 길이 + 최대 지연.</summary>
        public float Length => AuthoredLength + _maxLag;
        public int FrameCount => Mathf.RoundToInt(Length * Fps) + 1;

        readonly List<float> _times = new List<float>();
        readonly List<VrmaPose> _poses = new List<VrmaPose>();
        readonly Dictionary<HumanBodyBones, float> _lag = new Dictionary<HumanBodyBones, float>();
        float _maxLag;
        float _noiseAmp;
        float _noiseFreq;
        int _noiseSeed;

        public VrmaBuilder(string name, float length, int fps = 60)
        {
            Name = name;
            AuthoredLength = length;
            Fps = fps;
        }

        /// <summary>키 추가. 시각 오름차순으로 호출할 것. edit은 안식 자세 사본을 받아 수정한다.</summary>
        public VrmaBuilder Key(float time, Action<VrmaPose> edit)
        {
            var pose = VrmaPose.Rest();
            edit(pose);
            _times.Add(time);
            _poses.Add(pose);
            return this;
        }

        /// <summary>본 하나를 seconds만큼 뒤처지게 한다(팔로우스루). 최대 지연이 클립 길이에 더해진다.</summary>
        public VrmaBuilder Lag(HumanBodyBones bone, float seconds)
        {
            _lag[bone] = seconds;
            if (seconds > _maxLag) _maxLag = seconds;
            return this;
        }

        /// <summary>모든 본에 미세 노이즈를 얹는다. seed 고정 = 결정적.</summary>
        public VrmaBuilder Noise(float ampDeg, float freq, int seed)
        {
            _noiseAmp = ampDeg;
            _noiseFreq = freq;
            _noiseSeed = seed;
            return this;
        }

        /// <summary>시각 t의 포즈. 본별로 t−lag에서 샘플하고 노이즈를 더한다.</summary>
        public VrmaPose SampleAt(float t)
        {
            var result = new VrmaPose();
            if (_times.Count == 0) return VrmaPose.Rest();

            float env = Length > 1e-6f ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / Length)) : 0f;

            foreach (var bone in AllBones())
            {
                float bt = t - (_lag.TryGetValue(bone, out var l) ? l : 0f);
                var v = SampleBone(bone, bt);
                if (_noiseAmp > 0f)
                {
                    float n = _noiseAmp * env;
                    v += new Vector3(
                        n * VrmaCurve.Noise(_noiseSeed + (int)bone * 3, bt, _noiseFreq),
                        n * VrmaCurve.Noise(_noiseSeed + (int)bone * 3 + 1, bt, _noiseFreq),
                        n * VrmaCurve.Noise(_noiseSeed + (int)bone * 3 + 2, bt, _noiseFreq));
                }
                result.Set(bone, v.x, v.y, v.z);
            }

            result.HipsOffset = new Vector3(
                SampleScalar(p => p.HipsOffset.x, t),
                0f,
                SampleScalar(p => p.HipsOffset.z, t));
            return result;
        }

        /// <summary>전 프레임을 훑어 본별 최대 각속도(도/초)를 구한다. 스프링본 안전 검사용.</summary>
        public float MaxAngularSpeedDegPerSec()
        {
            float step = 1f / Fps;
            float worst = 0f;
            var prev = SampleAt(0f);
            for (float t = step; t <= Length + 1e-6f; t += step)
            {
                var cur = SampleAt(t);
                foreach (var bone in AllBones())
                {
                    float d = (cur.Get(bone) - prev.Get(bone)).magnitude / step;
                    if (d > worst) worst = d;
                }
                prev = cur;
            }
            return worst;
        }

        IEnumerable<HumanBodyBones> AllBones()
        {
            var seen = new HashSet<HumanBodyBones>();
            foreach (var pose in _poses)
                foreach (var kv in pose.Rotations)
                    if (seen.Add(kv.Key)) yield return kv.Key;
        }

        Vector3 SampleBone(HumanBodyBones bone, float t)
            => new Vector3(
                SampleScalar(p => p.Get(bone).x, t),
                SampleScalar(p => p.Get(bone).y, t),
                SampleScalar(p => p.Get(bone).z, t));

        readonly List<float> _scratch = new List<float>();

        float SampleScalar(Func<VrmaPose, float> pick, float t)
        {
            _scratch.Clear();
            for (int i = 0; i < _poses.Count; i++) _scratch.Add(pick(_poses[i]));
            return VrmaCurve.Sample(_times, _scratch, t);
        }
    }
}
```

**설명이 필요한 부분:**
- `AllBones()`는 **어느 키에든 등장한 본**만 돌려준다. `VrmaPose.Rest()`가 팔 4본을 항상 넣으므로 안식 자세 본은 언제나 포함된다.
- 노이즈 시드를 `_noiseSeed + (int)bone*3 + 축`으로 갈라 본·축마다 다른 궤적을 준다. 같은 노이즈를 전 본에 쓰면 온몸이 같은 방향으로 떨려 오히려 부자연스럽다.
- `SampleAt`이 `t > Length`로 불려도 `VrmaCurve.Sample`이 끝값으로 클램프하므로 안전하다.

- [ ] **Step 4: 테스트 통과 확인**

Run: 위 명령(결과 파일 `vrma-tests-6`)
Expected: `result="Passed"`, `failed="0"`. `VrmaBuilderTests` 8건 통과.

만약 `FrameCount_Is60FpsOverFullLength`가 실패하면 `Simple()`에 `Lag`가 없어 `Length == 2.0`인지 확인한다(121 = 2.0×60+1).

### ✅ 실제 구현 결과 (2026-08-19 완료 — 257/257, `VrmaBuilderTests` 26건)

핵심 설계(길이 = 저작 + 최대지연, 노이즈 엔벨로프, 지연 시간축)는 **계산으로 검증되어 그대로다.** 검토가 float32로 재현해 확인한 값: `t=Length`의 엔벨로프 잔차는 ampDeg 3에서 2.6e-7°로 62°의 float32 ULP보다 15배 작고, `(A+M)−M` 오차는 1e-4°, 키 시각 상한의 `1e-4` 여유는 실제 최악 드리프트(9.5e-7초)의 105배다. **지연 + 노이즈 조합에서도 안식 자세 계약이 성립함을 실측으로 확인했다.**

Step 3 코드에서 달라진 것 — 뒤 Task는 아래를 전제로 작업할 것.

**① 성능: 키 데이터 캐시.** 샘플링마다 `HashSet`·스크래치 리스트를 할당하던 것을 `Key`가 무효화하는 캐시(`_bones`/`_channels`/`_hipsX`/`_hipsZ`)로 교체했다. 공개 API는 동일하고, `Key`는 이제 `pose.Clone()`을 저장해 캐시 불변식이 관례가 아니라 무조건 성립한다.

**② `MaxAngularSpeedDegPerSec`는 이제 실제 각속도다.** 오일러 델타 크기는 참값과 `[√(1−sin pitch), √(1+sin pitch)]` 배만큼 벌어져(400k 쌍 실측 확인), ±70° 구간에서 **420을 읽은 클립이 실제로는 585 deg/s**일 수 있었다. `Quaternion.Angle(Quaternion.Euler(prev), Quaternion.Euler(cur)) / step`으로 교체 — 비용은 같다.

**측정된 기준값(카탈로그 클립을 판단할 때 참고):** 완만한 클립(머리 요 0→20→0, 2초) **26.65 deg/s**, 위반 클립(머리 요 0→70→0, 0.3초) **616.46 deg/s**. 420은 "70°를 0.21초에" 정도로, 시원한 고갯짓과 홱 젖히는 동작의 경계다.

**③ `FrameCount`는 `CeilToInt(Length·Fps − 1e-4f) + 1`.** `round`를 쓰면 베이크되는 마지막 프레임이 `Length`보다 최대 반 프레임 앞서서, 70°→0 이징에서 **0.588°의 잔차**가 남았다. **Task 4의 내보내기는 프레임 `0..FrameCount-1`을 `f / Fps`에 굽는다** — 마지막 프레임이 `Length`를 살짝 넘을 수 있으나 `SampleAt`이 클램프하므로 안전하다.

**④ 저작 시점 가드가 늘었다.** `Key`는 시각 역행과 `AuthoredLength` 초과를 거부한다(초과 키는 도달하지 않아 클립이 비-안식 자세에서 잘린다). `Lag`는 **음수를 거부한다** — `_maxLag`가 음수를 무시해 `Length`가 보정되지 않으므로 `t=0`이 안식 자세가 아니게 되고(실측 4.64° 어긋남), 루프 클립이면 매 반복마다 278 deg/s 점프가 생긴다. 진짜 예비동작이 필요하면 `Length`에 `|minLag|`까지 더하고 전 샘플을 시프트하는 설계 변경이 필요하다. 생성자는 `fps <= 0`·`length < 0`을 거부한다(`fps <= 0`이면 안전 게이트가 조용히 `0f`를 반환해 무력화된다).

**⑤ `_maxLag`는 현재 지연들의 최댓값**이다(누적 최댓값이 아니라). 그렇지 않으면 `.Lag(b, 0.4f).Lag(b, 0.1f)`가 죽은 안식 꼬리 0.3초를 조용히 붙인다.

**⑥ `HipsOffset`은 지연도 노이즈도 받지 않는다**(계획대로, 원시 `t`에서 샘플). 체중 이동은 회전처럼 팔로우스루하지 않는다 — 카탈로그 저작 시 알고 있을 것.

**⑦ 테스트 8건 → 26건.** 특히 안전 게이트에 **양성 테스트**가 생겼다(`return 0f`여도 통과하던 상태였다). 루프 이음매(`SampleAt(0) ≈ SampleAt(Length)`), 키 없는 본이 클립 중간에 안식 값을 유지하는지, `SampleAt` 이후 `Key` 호출 시 캐시 재구축도 고정했다. `GentleClipDegPerSec`/`SnapClipDegPerSec` 상수는 보간·샘플링을 바꾸면 가장 먼저 깨지도록 의도적으로 박아 둔 것이다.

---

## Task 4: 내보내기 — 기존 검증된 경로 이관

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Editor/Vrma/VrmaExporter.cs`

**배경:** 기존 `VrmaTestGenerator.cs`의 `BuildRig`/`ParentOf`/`Write`는 이미 실기동으로 검증된 코드다. 새로 짜지 말고 **그대로 옮긴다.** 바뀌는 것은 포즈 공급원이 `Func<float, Dictionary<...>>`에서 `VrmaBuilder`로 바뀌는 것, 그리고 힙 오프셋이 추가되는 것뿐이다.

이 Task에는 자동 테스트가 없다. `VrmAnimationExporter`는 실제 Unity `GameObject` 계층과 glTF 직렬화를 요구해 EditMode 단위 테스트로 검증하기에 적절하지 않다. 대신 Task 6에서 실제 파일 생성으로 검증한다.

- [ ] **Step 1: 내보내기 구현**

`Assets/Scripts/ProjectLucia/Editor/Vrma/VrmaExporter.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using UniGLTF;
using UniVRM10;
using UnityEngine;

namespace ProjectLucia.Vrma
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
```

**주의:** 이 골격은 본 19개만 포함한다. `VrmaPose`가 손가락·발가락·UpperChest를 지원해도 **골격에 없으면 내보내지지 않는다.** 카탈로그가 손가락을 쓰려면 `Skeleton` 배열에 손가락 본을 추가해야 한다. Task 10에서 손가락을 쓰는 클립을 만들 때 이 제약을 먼저 처리할 것.

- [ ] **Step 2: 컴파일 확인**

Run: 위 명령(결과 파일 `vrma-tests-7`)
Expected: `result="Passed"`, `failed="0"`. 새 테스트는 없고 컴파일만 통과하면 된다. 로그에 `error CS`가 없어야 한다.

---

## Task 5: 에디터 프리뷰 창

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Editor/Vrma/VrmaPreviewWindow.cs`

**배경:** 스펙 §9의 가장 중요한 리스크 대응이다. 과거 sway 진폭을 ±2°로 잡았다가 "실모델에서 거의 안 보인다"는 피드백을 받았다. **카탈로그를 만들기 전에** 눈으로 확인할 수단이 있어야 한다.

이 창은 씬에 이미 있는 VRM 인스턴스를 찾지 않는다 — 그러면 앱 실행 상태에 의존하게 된다. 대신 **생성된 `.vrma` 파일을 골라 `VrmaClip.LoadSync`로 읽고, 그 자체의 숨은 Humanoid 인스턴스를 씬에 보이게** 해서 재생한다. 실제 캐릭터에 얹힌 모습은 앱을 켜서 확인한다.

- [ ] **Step 1: 창 구현**

`Assets/Scripts/ProjectLucia/Editor/Vrma/VrmaPreviewWindow.cs`:

```csharp
using System.Collections.Generic;
using System.IO;
using ProjectLucia.Characters;
using ProjectLucia.Characters.Vrm.Motion;
using UnityEditor;
using UnityEngine;

namespace ProjectLucia.Vrma
{
    /// <summary>
    /// 생성된 .vrma를 눈으로 확인하는 창(스펙 §9). 카탈로그를 만들기 전에 진폭·속도를 실측하는 것이 목적이다.
    /// 파일을 VrmaClip으로 읽어 그 숨은 Humanoid 인스턴스를 씬 뷰에 띄우고 시간을 흘려 샘플링한다.
    /// </summary>
    public sealed class VrmaPreviewWindow : EditorWindow
    {
        [MenuItem("Tools/Lucia/Dev/VRMA 프리뷰")]
        public static void Open() => GetWindow<VrmaPreviewWindow>("VRMA 프리뷰");

        readonly List<string> _files = new List<string>();
        int _index = -1;
        VrmaClip _clip;
        GameObject _holder;
        float _time;
        bool _playing = true;
        float _speed = 1f;
        double _lastEditorTime;
        string _status = "";

        void OnEnable()
        {
            Refresh();
            _lastEditorTime = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }

        void OnDisable()
        {
            EditorApplication.update -= Tick;
            Unload();
        }

        void Refresh()
        {
            _files.Clear();
            var root = Path.Combine(CharacterPaths.PackRootDefault(), CharacterPaths.DefaultVrmaDirName);
            if (Directory.Exists(root))
                _files.AddRange(Directory.GetFiles(root, "*.vrma", SearchOption.AllDirectories));
            _files.Sort();
            _status = _files.Count == 0 ? "DefaultVrma에 .vrma가 없다 — 먼저 생성 메뉴를 실행할 것" : _files.Count + "개 발견";
        }

        void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            float dt = (float)(now - _lastEditorTime);
            _lastEditorTime = now;
            if (_clip == null || !_playing) return;
            _time += dt * _speed;
            if (_clip.Length > 0f && _time > _clip.Length) _time = 0f;   // 루프 재생
            _clip.Sample(_time);
            Repaint();
            SceneView.RepaintAll();
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField(_status, EditorStyles.miniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("새로고침")) Refresh();
                using (new EditorGUI.DisabledScope(_files.Count == 0))
                {
                    if (GUILayout.Button("◀ 이전")) Load(_index - 1);
                    if (GUILayout.Button("다음 ▶")) Load(_index + 1);
                }
            }

            if (_files.Count > 0)
            {
                var names = new string[_files.Count];
                for (int i = 0; i < _files.Count; i++) names[i] = ShortName(_files[i]);
                int pick = EditorGUILayout.Popup("클립", Mathf.Max(0, _index), names);
                if (pick != _index) Load(pick);
            }

            if (_clip == null) return;

            EditorGUILayout.LabelField("길이", _clip.Length.ToString("0.00") + "s");
            _playing = EditorGUILayout.Toggle("재생", _playing);
            _speed = EditorGUILayout.Slider("속도", _speed, 0.1f, 2f);
            float t = EditorGUILayout.Slider("시각", _time, 0f, Mathf.Max(0.01f, _clip.Length));
            if (!Mathf.Approximately(t, _time))
            {
                _time = t;
                _clip.Sample(_time);
                SceneView.RepaintAll();
            }
        }

        static string ShortName(string path)
        {
            var dir = Path.GetFileName(Path.GetDirectoryName(path));
            return dir + "/" + Path.GetFileNameWithoutExtension(path);
        }

        void Load(int index)
        {
            if (_files.Count == 0) return;
            index = ((index % _files.Count) + _files.Count) % _files.Count;
            Unload();
            _holder = new GameObject("VrmaPreview") { hideFlags = HideFlags.DontSave };
            _clip = VrmaClip.LoadSync(_files[index], _holder.transform, out var err);
            if (_clip == null)
            {
                _status = "로드 실패: " + err;
                Unload();
                return;
            }
            _index = index;
            _time = 0f;
            _status = ShortName(_files[index]);
            Selection.activeGameObject = _holder;
            SceneView.RepaintAll();
        }

        void Unload()
        {
            if (_clip != null) { _clip.Dispose(); _clip = null; }
            if (_holder != null) { DestroyImmediate(_holder); _holder = null; }
        }
    }
}
```

**주의:** `VrmaClip.LoadSync`는 `anim.ShowBoxMan(false)`를 호출해 시각화용 BoxMan을 숨긴다. 프리뷰에서 아무것도 안 보이면 이 때문이다 — 그때는 씬 뷰에서 `VrmaPreview` 하위의 본 Transform을 기즈모로 확인하거나, 이 줄을 임시로 `true`로 바꿔 확인한다.

- [ ] **Step 2: 컴파일 확인 후 수동 확인**

Run: 위 명령(결과 파일 `vrma-tests-8`)
Expected: `result="Passed"`, `failed="0"`, 로그에 `error CS` 없음.

그 뒤 Unity 에디터를 열고 `Tools > Lucia > Dev > VRMA 프리뷰`가 뜨는지, 기존 4개 클립이 목록에 나오는지 확인한다. 이 확인은 **사용자에게 보여주고 넘어간다.**

---

## Task 6: 기존 4개를 새 생성기로 재작성

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Editor/Vrma/DefaultMotionCatalog.cs`
- Delete: `Assets/Scripts/ProjectLucia/Editor/VrmaTestGenerator.cs`
- Delete: `Assets/Scripts/ProjectLucia/Editor/VrmaTestGenerator.cs.meta`

**배경:** 단계 1의 마무리다. 클립 **수는 그대로 4개**고 부드러움만 개선되므로, 이 시점에 앱을 켜서 "전보다 나아졌는가"를 판단할 수 있다. 카탈로그를 늘리기 전에 이 판단을 받는 것이 스펙 §9의 "그룹 단위 확인 사이클"의 첫 회다.

- [ ] **Step 1: 카탈로그 뼈대 + 기존 4개 재작성**

`Assets/Scripts/ProjectLucia/Editor/Vrma/DefaultMotionCatalog.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using ProjectLucia.Characters;
using UnityEditor;
using UnityEngine;

namespace ProjectLucia.Vrma
{
    /// <summary>
    /// 앱 동봉 기본 .vrma 세트의 정의 목록(스펙 §5). CharacterPacks/DefaultVrma는 git 미추적 생성물이라
    /// 이 코드가 유일한 출처다 — 클립을 잃어버리면 여기서 다시 만든다.
    /// 헤드리스: -executeMethod ProjectLucia.Vrma.DefaultMotionCatalog.GenerateAll
    /// </summary>
    public static class DefaultMotionCatalog
    {
        /// <summary>클립 하나의 정의 — 어느 폴더에 어떤 이름으로, 어떻게 만들지.</summary>
        public readonly struct Entry
        {
            public readonly string Category;   // "idle" / "touch" / "react"
            public readonly string Bucket;     // 감정 또는 부위 폴더명
            public readonly string FileName;   // 확장자 없음
            public readonly Func<VrmaBuilder> Build;

            public Entry(string category, string bucket, string fileName, Func<VrmaBuilder> build)
            { Category = category; Bucket = bucket; FileName = fileName; Build = build; }
        }

        public static IReadOnlyList<Entry> All => Entries;

        static readonly List<Entry> Entries = new List<Entry>
        {
            new Entry("idle", "neutral", "sway", BuildSway),
            new Entry("idle", "neutral", "stretch", BuildStretch),
            new Entry("touch", "general", "wave", BuildWave),
            new Entry("touch", "general", "bow", BuildBow),
        };

        [MenuItem("Tools/Lucia/Dev/기본 VRMA 생성(DefaultVrma)")]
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

        // ──────────────────────────────────────────── idle/neutral

        /// <summary>체중 이동 — 골반이 먼저 돌고 가슴·머리가 뒤따른다(팔로우스루). 기존 sway를 스플라인·지연으로 다시 만든 것.</summary>
        static VrmaBuilder BuildSway()
            => new VrmaBuilder("sway", 4.4f)
                .Key(0f, p => { })
                .Key(1.1f, p => p
                    .Set(HumanBodyBones.Hips, yaw: 10f, roll: 4f)
                    .Set(HumanBodyBones.Spine, pitch: 3f)
                    .Set(HumanBodyBones.Chest, yaw: -6f)
                    .Set(HumanBodyBones.Head, yaw: 12f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: 8f)     // roll은 Rest()의 62°가 유지된다(Set은 병합)
                    .Set(HumanBodyBones.RightUpperArm, pitch: -8f)
                    .Hips(x: 0.02f, z: 0f))
                .Key(2.2f, p => { })
                .Key(3.3f, p => p
                    .Set(HumanBodyBones.Hips, yaw: -10f, roll: -4f)
                    .Set(HumanBodyBones.Spine, pitch: -3f)
                    .Set(HumanBodyBones.Chest, yaw: 6f)
                    .Set(HumanBodyBones.Head, yaw: -12f)
                    .Set(HumanBodyBones.LeftUpperArm, pitch: -8f)
                    .Set(HumanBodyBones.RightUpperArm, pitch: 8f)
                    .Hips(x: -0.02f, z: 0f))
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

        // ──────────────────────────────────────────── touch/general

        /// <summary>손 흔들기 — 오른팔을 올리고 아래팔을 좌우로. Unity 좌표에서 RightUpperArm roll 양수 = 올림.</summary>
        static VrmaBuilder BuildWave()
        {
            const float up = 40f, low = 55f;
            var b = new VrmaBuilder("wave", 2.0f)
                .Key(0f, p => { })
                .Key(0.35f, p => p
                    .Set(HumanBodyBones.RightUpperArm, roll: up)
                    .Set(HumanBodyBones.RightLowerArm, roll: low)
                    .Set(HumanBodyBones.Head, yaw: 8f));
            // 0.35~1.55s 사이 4회 흔들기 — 키를 직접 찍어야 스플라인이 부드러운 왕복을 만든다.
            for (int i = 0; i < 4; i++)
            {
                float t = 0.35f + 0.3f * i;
                float sign = i % 2 == 0 ? 1f : -1f;
                b.Key(t + 0.15f, p => p
                    .Set(HumanBodyBones.RightUpperArm, roll: up)
                    .Set(HumanBodyBones.RightLowerArm, roll: low + 22f * sign)
                    .Set(HumanBodyBones.Head, yaw: 8f));
            }
            return b
                .Key(1.6f, p => p
                    .Set(HumanBodyBones.RightUpperArm, roll: up)
                    .Set(HumanBodyBones.RightLowerArm, roll: low)
                    .Set(HumanBodyBones.Head, yaw: 8f))
                .Key(2.0f, p => { })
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
    }
}
```

- [ ] **Step 2: 기존 생성기 삭제**

```powershell
Remove-Item "Assets\Scripts\ProjectLucia\Editor\VrmaTestGenerator.cs" -Confirm:$false
Remove-Item "Assets\Scripts\ProjectLucia\Editor\VrmaTestGenerator.cs.meta" -Confirm:$false
```

`.meta`를 반드시 함께 지운다. 남기면 Unity가 고아 `.meta` 경고를 낸다.

- [ ] **Step 3: 컴파일·기존 테스트 통과 확인**

Run: 위 명령(결과 파일 `vrma-tests-9`)
Expected: `result="Passed"`, `failed="0"`. 로그에 `error CS` 없음.

- [ ] **Step 4: 실제 클립 생성**

Unity 에디터를 열고 `Tools > Lucia > Dev > 기본 VRMA 생성(DefaultVrma)` 실행. 콘솔에 4줄 요약이 나와야 한다.

기대 경로(**폴더가 바뀐 것에 주의** — 기존 `idle/sway.vrma`가 아니라 `idle/neutral/sway.vrma`):
```
CharacterPacks/DefaultVrma/idle/neutral/sway.vrma
CharacterPacks/DefaultVrma/idle/neutral/stretch.vrma
CharacterPacks/DefaultVrma/touch/general/wave.vrma
CharacterPacks/DefaultVrma/touch/general/bow.vrma
```

**이 시점에는 런타임이 아직 하위 폴더를 읽지 못한다**(단계 2에서 구현). 그래서 구 위치의 4개 파일을 **아직 지우지 말 것** — 지우면 앱에서 모션이 사라진다.

- [ ] **Step 5: 눈으로 확인하고 사용자에게 보고**

`Tools > Lucia > Dev > VRMA 프리뷰`로 새 4개를 재생해 본다. 그다음 앱을 켜서 VRM 캐릭터의 대기 모션을 본다(아직 구 위치 파일이 재생된다 — 비교 대상이 된다).

**사용자에게 물을 것:** 새 클립이 기존보다 부드러운가, 진폭이 적당한가. 여기서 나온 피드백이 Task 10 카탈로그 전체의 기준값이 된다. **답을 받기 전에 Task 10으로 넘어가지 말 것.**

**특히 다음 4가지를 짚어서 물을 것** — 각각 이미 알려진 판단 지점이고, 답에 따라 나머지 43개의 저작 방식이 갈린다.

1. **`wave`가 양 끝에서 멈칫하는가.** Task 1의 접선 가드는 국소 극값에서 속도를 0으로 만든다. `wave`와 `headpat`은 극값만 키잉하고 있어 내부 키가 전부 0속도이므로, 그 구간이 SmoothStep과 사실상 같아진다. 실제 손 흔들기도 끝점에서 순간 멈추므로 자연스러울 수 있고, 아니면 답답해 보일 수도 있다. **답답해 보인다고 하면** 두 클립에 영점 교차 키를 끼워 넣는다(`{+22, 0, −22}` 형태) — 그러면 중간에서 속도가 살아난다.
2. **진폭이 보이는가.** 과거 sway ±2°는 "실모델에서 거의 안 보인다"는 피드백을 받았다. 지금 값(골반 요 ±10°, 머리 요 ±12°)이 적당한지, 더 키워야 하는지 확정받는다.
3. **`Lag`(팔로우스루)가 체감되는가.** 골반→가슴→머리→손 순으로 0.08 / 0.16 / 0.20초 뒤처지게 해뒀다. 너무 미미하면 값을 키우고, 흐물거리면 줄인다. 이게 "각짐"의 가장 큰 원인이었으므로 여기서 확실히 잡아야 한다.
4. **노이즈가 지저분하지 않은가.** `ampDeg` 0.4~0.6°는 의도적으로 작다. 떨림이 보이면 과하고, 아무 차이도 못 느끼겠다면 0으로 두고 `Lag`에만 의존하는 편이 낫다.

### ✅ 실제 구현 결과 (2026-08-19 생성 완료 — 257/257 유지, 사용자 확인 대기)

`VrmaTestGenerator.cs`와 `.meta` 삭제 완료. 클립 4개를 헤드리스(`-executeMethod`)로 생성했고 경고·예외 없음. **구 위치 파일 4개는 그대로 둔 상태**라 프리뷰에서 8개가 보이며 신·구 A/B 비교가 가능하다.

| 클립 | 저작 길이 | 실제 길이 | 프레임 | 새 크기 | 구 크기 | 최대 각속도(상한 420) |
|---|---|---|---|---|---|---|
| sway | 4.4s | 4.60s | 277 | 95,872 | 45,948 | 16.62 |
| stretch | 3.4s | 3.54s | 214 | 75,708 | 36,324 | 220.00 |
| wave | 2.0s | 2.12s | 129 | 48,492 | 22,856 | **387.45** |
| bow | 1.8s | 1.95s | 118 | 44,988 | 20,936 | 65.96 |

크기가 2.1배가 된 것은 정상이다 — 구 클립은 30fps, 새 클립은 60fps에 지연 꼬리가 붙는다.

**`wave` 진폭은 완전히 살아 있다(실측).** `RightLowerArm` roll을 노이즈 제외로 재면 극값이 정확히 77.000 / 33.000이고 중간점은 전부 정확히 55.000이다 — 접선 가드는 **진폭을 누르지 않고 접선만 0으로 만든다.** 따라서 사용자가 "끝에서 멈칫한다"고 느낀다면 그건 진폭 문제가 아니라 **속도 프로파일** 문제이고, 해법은 영점 교차 키 추가뿐이다(진폭을 키워봐야 소용없다).

**⚠️ `wave`가 스프링본 상한의 92%(387.45 / 420)를 쓰고 있다.** 넷 중 유일하게 상한과 같은 자릿수다. 이후 스윙을 늘리거나 `up`/`low`를 키우거나 박자를 빠르게 하면 넘는다. Task 10에서 이 값을 고정하는 회귀 테스트를 넣을 것.

**문서 드리프트(무해, 미조치):** `VrmaCurve.cs:10`과 `VrmaExporter.cs:14`의 산문 주석이 이제 존재하지 않는 `VrmaTestGenerator`를 언급한다.

---

# 단계 2 — 폴더 구조와 선택 로직

## Task 7: 기본 세트 폴더 스캔

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Characters/Vrm/Motion/DefaultVrmaScan.cs`
- Create: `Assets/Tests/EditMode/Characters/DefaultVrmaScanTests.cs`

**배경:** 스캔(경로 → 버킷 분류)과 로드(`VrmaClip.LoadSync`)를 분리해야 스캔을 테스트할 수 있다. 합쳐 두면 테스트가 진짜 `.vrma` 파일을 요구하게 된다.

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Characters/DefaultVrmaScanTests.cs`:

```csharp
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ProjectLucia.Characters.Vrm.Motion;

namespace ProjectLucia.Characters.Tests
{
    public class DefaultVrmaScanTests
    {
        string _root;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "vrma-scan-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        void Touch(string relative)
        {
            var path = Path.Combine(_root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, new byte[] { 0 });   // 내용은 무의미 — 스캔은 파일을 열지 않는다
        }

        [Test]
        public void Scan_GroupsFilesByKnownSubfolder()
        {
            Touch(Path.Combine("happy", "a.vrma"));
            Touch(Path.Combine("happy", "b.vrma"));
            Touch(Path.Combine("sad", "c.vrma"));

            var diag = new List<string>();
            var found = DefaultVrmaScan.Scan(_root, DefaultVrmaScan.Moods, "neutral", diag);

            Assert.AreEqual(3, found.Count);
            Assert.AreEqual(2, found.FindAll(f => f.Bucket == "happy").Count);
            Assert.AreEqual(1, found.FindAll(f => f.Bucket == "sad").Count);
        }

        [Test]
        public void Scan_TreatsLooseFilesAsFallbackBucket()
        {
            Touch("legacy.vrma");
            var diag = new List<string>();
            var found = DefaultVrmaScan.Scan(_root, DefaultVrmaScan.Moods, "neutral", diag);
            Assert.AreEqual(1, found.Count);
            Assert.AreEqual("neutral", found[0].Bucket, "하위 폴더 밖 파일은 폴백 버킷으로");
        }

        [Test]
        public void Scan_IgnoresUnknownSubfolder_ButRecordsDiagnostic()
        {
            Touch(Path.Combine("typo", "x.vrma"));
            var diag = new List<string>();
            var found = DefaultVrmaScan.Scan(_root, DefaultVrmaScan.Moods, "neutral", diag);
            Assert.AreEqual(0, found.Count, "알 수 없는 폴더는 무시");
            Assert.AreEqual(1, diag.Count, "조용히 삼키지 말 것");
            StringAssert.Contains("typo", diag[0]);
        }

        [Test]
        public void Scan_IsCaseInsensitiveOnBucketNames()
        {
            Touch(Path.Combine("HAPPY", "a.vrma"));
            var diag = new List<string>();
            var found = DefaultVrmaScan.Scan(_root, DefaultVrmaScan.Moods, "neutral", diag);
            Assert.AreEqual(1, found.Count);
            Assert.AreEqual("happy", found[0].Bucket, "정규화된 소문자 버킷명으로 돌려줄 것");
        }

        [Test]
        public void Scan_MissingRoot_ReturnsEmptyWithoutThrowing()
        {
            var diag = new List<string>();
            var found = DefaultVrmaScan.Scan(Path.Combine(_root, "nope"), DefaultVrmaScan.Moods, "neutral", diag);
            Assert.AreEqual(0, found.Count);
        }

        [Test]
        public void Scan_IgnoresNonVrmaFiles()
        {
            Touch(Path.Combine("happy", "readme.txt"));
            var diag = new List<string>();
            var found = DefaultVrmaScan.Scan(_root, DefaultVrmaScan.Moods, "neutral", diag);
            Assert.AreEqual(0, found.Count);
        }

        [Test]
        public void BucketLists_MatchSpec()
        {
            CollectionAssert.AreEqual(new[] { "neutral", "happy", "sad", "angry", "loading" }, DefaultVrmaScan.Moods);
            CollectionAssert.AreEqual(new[] { "head", "body", "arm", "leg", "general" }, DefaultVrmaScan.Parts);
        }
    }
}
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: 위 명령(결과 파일 `vrma-tests-10`)
Expected: 컴파일 실패 — `DefaultVrmaScan`을 찾을 수 없음.

- [ ] **Step 3: 최소 구현**

`Assets/Scripts/ProjectLucia/Characters/Vrm/Motion/DefaultVrmaScan.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.IO;

namespace ProjectLucia.Characters.Vrm.Motion
{
    /// <summary>
    /// 앱 동봉 기본 세트 폴더를 훑어 (버킷, 파일 경로) 목록을 만든다(스펙 §2.1).
    /// 파일을 열지 않으므로 VrmaClip 로드와 분리해 테스트할 수 있다.
    /// 하위 폴더 밖 직속 .vrma는 폴백 버킷으로 취급 — 기존 파일과 사용자가 직접 넣은 파일이 그대로 동작한다.
    /// </summary>
    public static class DefaultVrmaScan
    {
        public static readonly string[] Moods = { "neutral", "happy", "sad", "angry", "loading" };
        public static readonly string[] Parts = { "head", "body", "arm", "leg", "general" };

        public readonly struct Found
        {
            public readonly string Bucket;
            public readonly string Path;
            public Found(string bucket, string path) { Bucket = bucket; Path = path; }
        }

        /// <summary>dir 아래를 훑는다. buckets에 없는 하위 폴더는 무시하고 diagnostics에 남긴다.</summary>
        public static List<Found> Scan(string dir, string[] buckets, string fallbackBucket, List<string> diagnostics)
        {
            var result = new List<Found>();
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return result;

            foreach (var f in Directory.GetFiles(dir, "*.vrma"))
                result.Add(new Found(fallbackBucket, f));

            foreach (var sub in Directory.GetDirectories(dir))
            {
                var name = Path.GetFileName(sub);
                var bucket = Normalize(name, buckets);
                if (bucket == null)
                {
                    diagnostics?.Add("알 수 없는 기본 모션 폴더 무시: " + name);
                    continue;
                }
                foreach (var f in Directory.GetFiles(sub, "*.vrma"))
                    result.Add(new Found(bucket, f));
            }
            return result;
        }

        /// <summary>대소문자 무시 매칭 후 목록에 정의된 표기(소문자)로 정규화. 없으면 null.</summary>
        static string Normalize(string name, string[] buckets)
        {
            foreach (var b in buckets)
                if (string.Equals(b, name, StringComparison.OrdinalIgnoreCase)) return b;
            return null;
        }
    }
}
```

- [ ] **Step 4: 테스트 통과 확인**

Run: 위 명령(결과 파일 `vrma-tests-11`)
Expected: `result="Passed"`, `failed="0"`. `DefaultVrmaScanTests` 7건 통과.

---

## Task 8: 모션 세트에 분류 사전 얹기

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Characters/CharacterPaths.cs:26-27`
- Modify: `Assets/Scripts/ProjectLucia/Characters/Vrm/Motion/VrmMotionSet.cs`
- Modify: `Assets/Tests/EditMode/Characters/VrmMotionSetTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Characters/VrmMotionSetTests.cs`의 `VrmMotionSetTests` 클래스 **안에** 다음 테스트를 추가한다:

```csharp
        [Test]
        public void DefaultVrmaReactDir_UnderPackRoot()
        {
            var root = System.IO.Path.Combine("X", "CharacterPacks");
            Assert.AreEqual(System.IO.Path.Combine(root, "DefaultVrma", "react"), CharacterPaths.DefaultVrmaReactDir(root));
        }

        [Test]
        public void PickBucket_FallsBackThroughMoodThenNeutralThenFlatList()
        {
            var happy = new FakeClip { Name = "happy" };
            var neutral = new FakeClip { Name = "neutral" };
            var flat = new FakeClip { Name = "flat" };
            var set = new VrmMotionSet();

            set.DefaultIdleByMood["happy"] = new List<IVrmMotionClip> { happy };
            set.DefaultIdleByMood["neutral"] = new List<IVrmMotionClip> { neutral };
            set.DefaultIdle.Add(flat);

            Assert.AreSame(happy, set.PickBucket(null, set.DefaultIdleByMood, "happy", "neutral", set.DefaultIdle, () => 0, null));
            Assert.AreSame(neutral, set.PickBucket(null, set.DefaultIdleByMood, "angry", "neutral", set.DefaultIdle, () => 0, null), "빈 감정 → neutral");

            set.DefaultIdleByMood.Remove("neutral");
            Assert.AreSame(flat, set.PickBucket(null, set.DefaultIdleByMood, "angry", "neutral", set.DefaultIdle, () => 0, null), "neutral도 없으면 전체 목록");
        }

        [Test]
        public void PickBucket_PrefersManifestListOverDefaults()
        {
            var manifest = new FakeClip { Name = "m" };
            var mood = new FakeClip { Name = "mood" };
            var set = new VrmMotionSet();
            set.Clips["m.vrma"] = manifest;
            set.DefaultIdleByMood["happy"] = new List<IVrmMotionClip> { mood };
            Assert.AreSame(manifest, set.PickBucket(new[] { "m.vrma" }, set.DefaultIdleByMood, "happy", "neutral", set.DefaultIdle, () => 0, null));
        }

        [Test]
        public void Pick_ExcludesLastPlayed_WhenOtherCandidatesExist()
        {
            var a = new FakeClip { Name = "a" };
            var b = new FakeClip { Name = "b" };
            var set = new VrmMotionSet();
            set.DefaultIdle.Add(a); set.DefaultIdle.Add(b);
            // 후보 [a,b]에서 a를 빼면 남는 건 b뿐 — 난수와 무관하게 b가 나와야 한다.
            Assert.AreSame(b, set.Pick(null, set.DefaultIdle, () => 0, exclude: a));
            Assert.AreSame(b, set.Pick(null, set.DefaultIdle, () => 1, exclude: a));
        }

        [Test]
        public void Pick_KeepsLastPlayed_WhenItIsTheOnlyCandidate()
        {
            var a = new FakeClip { Name = "a" };
            var set = new VrmMotionSet();
            set.DefaultIdle.Add(a);
            Assert.AreSame(a, set.Pick(null, set.DefaultIdle, () => 0, exclude: a), "후보가 하나뿐이면 반복이라도 재생");
        }
```

파일 상단에 `using System.Collections.Generic;`이 없으면 추가한다.

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: 위 명령(결과 파일 `vrma-tests-12`)
Expected: 컴파일 실패 — `DefaultVrmaReactDir` / `DefaultIdleByMood` / `PickBucket` / `Pick`의 `exclude` 인자를 찾을 수 없음.

- [ ] **Step 3: 경로 상수 추가**

`Assets/Scripts/ProjectLucia/Characters/CharacterPaths.cs`의 `DefaultVrmaTouchDir` 아래에 추가:

```csharp
        public static string DefaultVrmaReactDir(string packRoot) => Path.Combine(packRoot, DefaultVrmaDirName, "react");
```

- [ ] **Step 4: `VrmMotionSet` 재작성**

`Assets/Scripts/ProjectLucia/Characters/Vrm/Motion/VrmMotionSet.cs` 전체를 다음으로 교체:

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ProjectLucia.Characters.Vrm.Motion
{
    /// <summary>
    /// 캐릭터 1개의 모션 세트: 매니페스트가 가리키는 폴더 .vrma(rel → 클립) + 앱 동봉 기본 세트. 소유·폐기 책임 포함.
    /// 기본 세트는 감정별 대기(idle/&lt;감정&gt;)·부위별 터치(touch/&lt;부위&gt;)·감정 전환 반응(react/&lt;감정&gt;)으로 나뉜다(스펙 §2).
    /// DefaultIdle/DefaultTouch는 분류와 무관한 전체 평탄 목록 — 최종 폴백이자 기존 호출부 호환용이다.
    /// </summary>
    public sealed class VrmMotionSet : IDisposable
    {
        public readonly Dictionary<string, IVrmMotionClip> Clips = new Dictionary<string, IVrmMotionClip>(StringComparer.Ordinal);
        public readonly List<IVrmMotionClip> DefaultIdle = new List<IVrmMotionClip>();
        public readonly List<IVrmMotionClip> DefaultTouch = new List<IVrmMotionClip>();
        public readonly Dictionary<string, List<IVrmMotionClip>> DefaultIdleByMood = new Dictionary<string, List<IVrmMotionClip>>(StringComparer.Ordinal);
        public readonly Dictionary<string, List<IVrmMotionClip>> DefaultTouchByPart = new Dictionary<string, List<IVrmMotionClip>>(StringComparer.Ordinal);
        public readonly Dictionary<string, List<IVrmMotionClip>> DefaultReactByMood = new Dictionary<string, List<IVrmMotionClip>>(StringComparer.Ordinal);
        readonly List<VrmaClip> _owned = new List<VrmaClip>();

        /// <summary>
        /// 선택 규칙(스펙 §4.6 + §3): 목록 중 로드된 것 → 없으면 기본 세트 → 없으면 null. rand(count) = 0..count-1.
        /// exclude가 후보에 있고 후보가 2개 이상이면 제외한다(직전 클립 반복 방지 — 스펙 §6).
        /// </summary>
        public IVrmMotionClip Pick(string[] files, List<IVrmMotionClip> defaults, Func<int> randIndex, IVrmMotionClip exclude = null)
        {
            var candidates = new List<IVrmMotionClip>();
            if (files != null) foreach (var f in files) if (!string.IsNullOrEmpty(f) && Clips.TryGetValue(f, out var c)) candidates.Add(c);
            if (candidates.Count == 0 && defaults != null) candidates.AddRange(defaults);
            if (candidates.Count == 0) return null;
            if (exclude != null && candidates.Count > 1) candidates.Remove(exclude);
            if (candidates.Count == 0) return null;
            int i = randIndex != null ? randIndex() : 0;
            if (i < 0 || i >= candidates.Count) i = ((i % candidates.Count) + candidates.Count) % candidates.Count;
            return candidates[i];
        }

        /// <summary>
        /// 버킷 폴백 체인(스펙 §3): 매니페스트 목록 → byBucket[bucket] → byBucket[fallbackBucket] → flatDefaults.
        /// 각 단계에서 후보가 비어 있으면 다음으로 흘러간다 — 폴더가 비어 있어도 항상 무언가 재생된다.
        /// </summary>
        public IVrmMotionClip PickBucket(string[] files, Dictionary<string, List<IVrmMotionClip>> byBucket,
                                         string bucket, string fallbackBucket, List<IVrmMotionClip> flatDefaults,
                                         Func<int> randIndex, IVrmMotionClip exclude)
        {
            var fromManifest = Pick(files, null, randIndex, exclude);
            if (fromManifest != null) return fromManifest;
            if (byBucket != null)
            {
                if (!string.IsNullOrEmpty(bucket) && byBucket.TryGetValue(bucket, out var a) && a.Count > 0)
                    return Pick(null, a, randIndex, exclude);
                if (!string.IsNullOrEmpty(fallbackBucket) && byBucket.TryGetValue(fallbackBucket, out var b) && b.Count > 0)
                    return Pick(null, b, randIndex, exclude);
            }
            return Pick(null, flatDefaults, randIndex, exclude);
        }

        /// <summary>폴더 .vrma(매니페스트 idle/touch/그룹 목록의 합집합)와 기본 세트를 동기 로드. 실패는 diagnostics에.</summary>
        public void Load(string characterDir, IEnumerable<string> relFiles, string packRoot, Transform holder, List<string> diagnostics)
        {
            foreach (var rel in relFiles)
            {
                if (string.IsNullOrEmpty(rel) || Clips.ContainsKey(rel)) continue;
                var path = Path.Combine(characterDir, rel);
                if (!File.Exists(path)) { diagnostics?.Add("모션 파일 없음: " + rel); continue; }
                var clip = VrmaClip.LoadSync(path, holder, out var err);
                if (clip == null) { diagnostics?.Add(err); continue; }
                Clips[rel] = clip; _owned.Add(clip);
            }
            LoadBuckets(CharacterPaths.DefaultVrmaIdleDir(packRoot), DefaultVrmaScan.Moods, "neutral", DefaultIdleByMood, DefaultIdle, holder, diagnostics);
            LoadBuckets(CharacterPaths.DefaultVrmaTouchDir(packRoot), DefaultVrmaScan.Parts, "general", DefaultTouchByPart, DefaultTouch, holder, diagnostics);
            LoadBuckets(CharacterPaths.DefaultVrmaReactDir(packRoot), DefaultVrmaScan.Moods, "neutral", DefaultReactByMood, null, holder, diagnostics);
            diagnostics?.Add($"VRMA 폴더 {Clips.Count}·기본 idle {DefaultIdle.Count}·기본 touch {DefaultTouch.Count}·기본 react {CountAll(DefaultReactByMood)}");
        }

        static int CountAll(Dictionary<string, List<IVrmMotionClip>> byBucket)
        {
            int n = 0;
            foreach (var kv in byBucket) n += kv.Value.Count;
            return n;
        }

        void LoadBuckets(string dir, string[] buckets, string fallbackBucket,
                         Dictionary<string, List<IVrmMotionClip>> into, List<IVrmMotionClip> flat,
                         Transform holder, List<string> diagnostics)
        {
            foreach (var found in DefaultVrmaScan.Scan(dir, buckets, fallbackBucket, diagnostics))
            {
                var clip = VrmaClip.LoadSync(found.Path, holder, out var err);
                if (clip == null) { diagnostics?.Add(err); continue; }
                if (!into.TryGetValue(found.Bucket, out var list)) into[found.Bucket] = list = new List<IVrmMotionClip>();
                list.Add(clip);
                flat?.Add(clip);
                _owned.Add(clip);
            }
        }

        public void Dispose()
        {
            foreach (var c in _owned) c.Dispose();
            _owned.Clear(); Clips.Clear(); DefaultIdle.Clear(); DefaultTouch.Clear();
            DefaultIdleByMood.Clear(); DefaultTouchByPart.Clear(); DefaultReactByMood.Clear();
        }
    }
}
```

- [ ] **Step 5: 테스트 통과 확인**

Run: 위 명령(결과 파일 `vrma-tests-13`)
Expected: `result="Passed"`, `failed="0"`. 기존 `Pick_*` 테스트 2건도 여전히 통과해야 한다(`exclude`가 선택 인자라 기존 호출부는 그대로 컴파일된다).

---

## Task 9: 부위 접기와 감정 배선

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Characters/Vrm/VrmBoneGroups.cs`
- Modify: `Assets/Scripts/ProjectLucia/Live2D/EmotialController.cs`
- Modify: `Assets/Tests/EditMode/Characters/VrmMotionSetTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Characters/VrmMotionSetTests.cs`에 다음 테스트를 추가:

```csharp
        [Test]
        public void TouchFolderOf_FoldsLeftRightIntoOneFolder()
        {
            Assert.AreEqual("head", ProjectLucia.Characters.Vrm.VrmBoneGroups.TouchFolderOf(ProjectLucia.Characters.Vrm.VrmBoneGroups.Head));
            Assert.AreEqual("body", ProjectLucia.Characters.Vrm.VrmBoneGroups.TouchFolderOf(ProjectLucia.Characters.Vrm.VrmBoneGroups.Body));
            Assert.AreEqual("arm", ProjectLucia.Characters.Vrm.VrmBoneGroups.TouchFolderOf(ProjectLucia.Characters.Vrm.VrmBoneGroups.LeftArm));
            Assert.AreEqual("arm", ProjectLucia.Characters.Vrm.VrmBoneGroups.TouchFolderOf(ProjectLucia.Characters.Vrm.VrmBoneGroups.RightArm));
            Assert.AreEqual("leg", ProjectLucia.Characters.Vrm.VrmBoneGroups.TouchFolderOf(ProjectLucia.Characters.Vrm.VrmBoneGroups.LeftLeg));
            Assert.AreEqual("leg", ProjectLucia.Characters.Vrm.VrmBoneGroups.TouchFolderOf(ProjectLucia.Characters.Vrm.VrmBoneGroups.RightLeg));
        }

        [Test]
        public void TouchFolderOf_UnknownOrNull_IsGeneral()
        {
            Assert.AreEqual("general", ProjectLucia.Characters.Vrm.VrmBoneGroups.TouchFolderOf(null));
            Assert.AreEqual("general", ProjectLucia.Characters.Vrm.VrmBoneGroups.TouchFolderOf("Tail"));
        }

        [Test]
        public void TouchFolders_AreAllKnownScanBuckets()
        {
            foreach (var g in ProjectLucia.Characters.Vrm.VrmBoneGroups.All)
                CollectionAssert.Contains(DefaultVrmaScan.Parts, ProjectLucia.Characters.Vrm.VrmBoneGroups.TouchFolderOf(g));
        }
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: 위 명령(결과 파일 `vrma-tests-14`)
Expected: 컴파일 실패 — `TouchFolderOf`를 찾을 수 없음.

- [ ] **Step 3: `VrmBoneGroups`에 폴더 매핑 추가**

`Assets/Scripts/ProjectLucia/Characters/Vrm/VrmBoneGroups.cs`의 `GroupOf` 아래에 추가:

```csharp
        /// <summary>
        /// 터치 그룹 → 기본 세트 폴더명(스펙 §3). 좌우를 하나로 접는다 — 만진 쪽 정보는 미러링이 처리하므로
        /// 클립을 좌우로 두 벌 만들 필요가 없다. 알 수 없는 그룹·null은 general.
        /// </summary>
        public static string TouchFolderOf(string group)
        {
            if (group == Head) return "head";
            if (group == Body) return "body";
            if (group == LeftArm || group == RightArm) return "arm";
            if (group == LeftLeg || group == RightLeg) return "leg";
            return "general";
        }
```

- [ ] **Step 4: 테스트 통과 확인**

Run: 위 명령(결과 파일 `vrma-tests-15`)
Expected: `result="Passed"`, `failed="0"`. 새 테스트 3건 통과.

- [ ] **Step 5: `EmotialController` 배선**

`Assets/Scripts/ProjectLucia/Live2D/EmotialController.cs`를 수정한다.

**(a)** 클래스 필드 영역(`SuppressTouch` 속성 근처)에 추가:

```csharp
        // ── VRM 기본 세트 선택 상태(스펙 §7) ─────────────────────────────
        /// <summary>현재 감정 버킷(neutral/happy/sad/angry/loading). 대기 풀 선택과 전환 반응에 쓴다.</summary>
        string _moodBucket = "neutral";
        IVrmMotionClip _lastIdleClip;
        IVrmMotionClip _lastTouchClip;
        /// <summary>로딩 중 걸어 둔 루프 클립. 감정이 바뀔 때 이걸 먼저 멈춰야 이후 감정 반응이 막히지 않는다.</summary>
        IVrmMotionClip _loadingLoopClip;

        /// <summary>EmotionSlots 값 → 기본 세트 감정 폴더명. 슬롯 없음(Idle/Neutral)은 neutral.</summary>
        static string MoodBucketOf(string slot)
        {
            if (slot == EmotionSlots.Happy) return "happy";
            if (slot == EmotionSlots.Sad) return "sad";
            if (slot == EmotionSlots.Angry) return "angry";
            if (slot == EmotionSlots.Loading) return "loading";
            return "neutral";
        }

        /// <summary>모션마다 재생 속도를 조금씩 흔들어 반복감을 줄인다(스펙 §6).</summary>
        static float VariedSpeed() => Random.Range(0.92f, 1.08f);
```

**(b)** 부위 판정 도우미 2개를 클래스에 추가한다.

`partId`는 VRM에서 히트 존이 넘기는 **그룹 토큰**(`VrmHitZone.Group` — `"Head"`, `"LeftArm"` 등)이다. 다만 매핑 창에서 본 이름이 넘어오는 경로도 있으므로 둘 다 받는다. 그룹 토큰을 **먼저** 확인해야 한다 — `"LeftArm"`은 `HumanBodyBones`에 없어 열거형 파싱에 실패하기 때문이다.

```csharp
        /// <summary>partId → 기본 세트 터치 폴더. 그룹 토큰이면 바로 접고, 아니면 본 이름으로 보고 그룹을 찾는다.</summary>
        static string TouchFolderFor(string partId)
        {
            foreach (var g in ProjectLucia.Characters.Vrm.VrmBoneGroups.All)
                if (string.Equals(g, partId, System.StringComparison.Ordinal))
                    return ProjectLucia.Characters.Vrm.VrmBoneGroups.TouchFolderOf(g);
            return ProjectLucia.Characters.Vrm.VrmBoneGroups.TouchFolderOf(
                ProjectLucia.Characters.Vrm.VrmBoneGroups.GroupOf(BoneOf(partId)));
        }

        /// <summary>본 이름 → HumanBodyBones. 실패하면 LastBone(→ GroupOf가 null → general 폴백).</summary>
        static HumanBodyBones BoneOf(string partId)
        {
            if (string.IsNullOrEmpty(partId)) return HumanBodyBones.LastBone;
            return System.Enum.TryParse(partId, out HumanBodyBones b) ? b : HumanBodyBones.LastBone;
        }
```

`VrmBoneGroups.GroupOf(HumanBodyBones.LastBone)`은 `null`을, `TouchFolderOf(null)`은 `"general"`을 돌려주므로 판정 실패가 안전하게 폴백된다.

**(c)** `PlayTouch(string partId)`의 VRM 분기를 다음으로 교체:

```csharp
            if (_character.Kind == CharacterKind.Vrm)
            {
                var set = _character.VrmMotions; var m = _character.Manifest;
                var vgroup = FindPartGroup(partId);
                IVrmMotionClip vclip = null;
                if (set != null)
                    vclip = set.PickBucket(vgroup != null ? vgroup.motions : m?.touchMotions,
                                           set.DefaultTouchByPart, TouchFolderFor(partId), "general",
                                           set.DefaultTouch, Rand, _lastTouchClip);
                if (vclip != null) { _lastTouchClip = vclip; _character.VrmDriver.PlayMotion(vclip, VrmMotionPriority.Force, false, VariedSpeed()); }
                else _character.VrmDriver.PlayTouchReaction();   // 모션 전무 → 끄덕
                return;
            }
```

**(d)** `RandomIdleMotion()`의 VRM 분기를 다음으로 교체:

```csharp
            if (_character != null && _character.Kind == CharacterKind.Vrm)
            {
                if (!IsReady) return;
                var set = _character.VrmMotions;
                var vclip = set?.PickBucket(_character.Manifest?.idleMotions, set.DefaultIdleByMood,
                                            _moodBucket, "neutral", set.DefaultIdle, Rand, _lastIdleClip);
                if (vclip != null) { _lastIdleClip = vclip; _character.VrmDriver.PlayMotion(vclip, VrmMotionPriority.Idle, false, VariedSpeed()); }
                else if (S.Current.misc.debug) Debug.LogWarning("[EmotialController] VRM 대기 모션 없음");
                return;
            }
```

**(e)** `UpdateLive2DExpression(string emotion)`의 VRM 분기에 전환 반응을 추가. 기존:

```csharp
            if (_character.Kind == CharacterKind.Vrm)
                _character.VrmDriver.SetEmotionKey(slot != null ? _character.Manifest.ExpressionFor(slot) : "");
```

를 다음으로 교체:

```csharp
            if (_character.Kind == CharacterKind.Vrm)
            {
                _character.VrmDriver.SetEmotionKey(slot != null ? _character.Manifest.ExpressionFor(slot) : "");
                var mood = MoodBucketOf(slot);
                if (mood != _moodBucket)
                {
                    _moodBucket = mood;
                    // 로딩 루프를 걸어 뒀다면 먼저 멈춘다 — 안 그러면 CurrentPriority >= p로 이후 모든 감정 반응이 막힌다.
                    if (_loadingLoopClip != null) { _character.VrmDriver.StopAllMotions(); _loadingLoopClip = null; }

                    // 전환 순간 반응(스펙 §7). react 풀이 비어 있으면 재생하지 않는다 — 표정만 바뀐다.
                    var set = _character.VrmMotions;
                    if (set != null && set.DefaultReactByMood.TryGetValue(mood, out var pool) && pool.Count > 0)
                    {
                        var rclip = set.Pick(null, pool, Rand);
                        if (rclip != null)
                        {
                            bool loop = mood == "loading";   // 로딩만 루프 — 아래 설명
                            _character.VrmDriver.PlayMotion(rclip, VrmMotionPriority.Normal, loop, VariedSpeed());
                            if (loop) _loadingLoopClip = rclip;
                        }
                    }
                }
            }
```

**우선순위 실측(스펙 §7):** 터치는 `PlayMotion`의 기본값이 `Force`(3)라 감정 반응(`Normal`, 2)을 덮어쓴다. 대기는 `Idle`(1)이라 감정 반응이 밀어낸다. 재생 중인 감정 반응은 다른 감정 반응으로 교체되지 않는다(`CurrentPriority >= p`에서 거부).

### ⚠️ `loading`만 루프 재생한다 (2026-08-19 사용자 요청 + 실측 근거)

사용자 요청: "로딩 중에 아무것도 안 해서 심심하다."

**실측 근거:** `ActionManager.IdleCharacterAction`의 대기 모션 간격은 **1~60분**이다(`Mathf.Lerp(1, 60, …)`, 분 단위). 로딩 상태는 몇 초짜리이므로 **`idle/loading` 풀은 로딩 중에 뜰 일이 사실상 없다.** 전환 반응 1회도 부족하다 — 10초 기다리는데 2초 갸웃하고 멈춰 서면 여전히 심심하다. 그래서 로딩만 루프로 간다.

- **진입:** `loop: true`로 재생하고 클립을 `_loadingLoopClip`에 기록한다(필드 추가).
- **이탈:** 다른 감정으로 바뀔 때 **먼저 `StopAllMotions()`**. 스케줄러가 같은 `Normal`을 거부하므로, 멈추지 않으면 루프가 이후 모든 감정 반응을 영구히 막는다.
- **루프 이음매:** `loading` 클립도 시작·끝이 안식 자세라 매끄럽다(Task 3의 `LoopSeam_StartAndEndPosesMatch`가 이 성질을 고정한다).
- **`Loading` 감정이 실제로 켜지는 지점(실측):** `ServerClient.cs:439·467·1346`, `ProgramRebooter.cs:110` → `ActionManager.LoadingCharacterAction` → `UpdateLive2DExpression("Loading")`.

**Task 9에서 판단해 보고할 것:** 터치는 `Force`라 로딩 루프를 덮어쓴다(의도대로 — 기다리는 중에도 만지면 반응해야 한다). 그런데 터치 모션이 끝나면 큐가 비어 안식 자세로 돌아가고 **루프는 되살아나지 않는다.** 로딩이 계속되는 동안 루프를 되살릴지 정할 것. 간단한 방법은 `Update`에서 `_moodBucket == "loading" && _loadingLoopClip != null && !VrmDriver.IsMotionPlaying`이면 다시 거는 것이다. 되살린다면 그 조건이 매 프레임 도는 비용과, 터치 직후 바로 루프가 끼어들어 어색하지 않은지도 함께 볼 것.

**부수 효과(알고 있을 것):** 대기 타이머가 분 단위이므로 **감정별 `idle` 풀 교체의 체감 효과도 원래 예상보다 작다.** happy/sad/angry 대기 클립은 그 감정이 몇 분간 유지될 때만 보인다. 이 계획의 범위 밖이지만 대기 간격 설정을 나중에 검토할 가치가 있다.

**(f)** 파일 상단 `using`에 `using ProjectLucia.Characters.Vrm.Motion;`과 `using UnityEngine;`이 이미 있는지 확인하고, `HumanBodyBones` 사용을 위해 `UnityEngine`이 필요하다.

- [ ] **Step 6: 컴파일·전체 테스트 확인**

Run: 위 명령(결과 파일 `vrma-tests-16`)
Expected: `result="Passed"`, `failed="0"`.

- [ ] **Step 7: 구 위치 파일 정리 후 실앱 확인**

Task 6에서 남겨둔 구 위치 파일을 이제 지운다(하위 폴더 버전이 이미 있다):

```powershell
Remove-Item "CharacterPacks\DefaultVrma\idle\sway.vrma","CharacterPacks\DefaultVrma\idle\stretch.vrma","CharacterPacks\DefaultVrma\touch\wave.vrma","CharacterPacks\DefaultVrma\touch\bow.vrma" -Confirm:$false
```

앱을 켜서 VRM 캐릭터의 대기 모션이 나오는지, 부위를 만졌을 때 터치 모션이 나오는지 확인한다. 진단 로그에 `기본 idle 2·기본 touch 2·기본 react 0`이 찍혀야 한다.

**사용자에게 보고하고 다음 단계 진행 여부를 확인할 것.**

---

### ✅ 단계 2 완료 + 로딩 클립 (2026-08-19 — 280/280, skipped 0)

**Task 7~9 완료.** 폴더 스캔·분류 사전·폴백 체인·부위 접기·감정 배선·로딩 루프까지. 구 위치 평탄 파일 4개는 삭제했다.

**검토가 잡은 실제 결함 3건(기록):**
1. **`ClearExpression` 경로 누락** — `ServerClient.SetLive2DIdle:1362`가 `UpdateLive2DExpression`을 우회해 `ClearExpression`을 직접 부른다. 계획의 수정은 이 경로를 안 덮어서, **요청 취소 시 로딩 루프가 영원히 돌며 이후 모든 감정 반응을 영구히 막았을 것**이다. `StopLoadingLoop()` 헬퍼로 뽑아 `Bind`·`ClearExpression`에서도 호출한다.
2. **조용히 죽은 테스트** — 구 파일 삭제 후 `VrmaClipTests.FirstVrma()`가 비재귀 `GetFiles`로 파일을 못 찾아 스스로 `Assert.Ignore` 했다. 결과는 `failed="0" skipped="1"`이라 **대충 보면 초록불인데 실제 `.vrma` 로드 커버리지가 전부 사라진** 상태였다. 재귀 검색으로 수정. **이후 모든 실행에서 `skipped="0"`을 확인할 것.**
3. **`EmotialController`에 `Update()`가 없었다**(계획이 있다고 가정했음). 새로 추가. `MotionEnded` 이벤트를 쓰지 않은 이유: `VrmMotionScheduler.Update`가 **큐에서 제거하기 전에** 이벤트를 부르므로 핸들러의 `PlayMotion`이 재진입한다.

**`Update()`의 불변식:** "로딩 중이고 아무것도 안 돌면 루프가 돌게 한다"(단순히 되살리는 것이 아니라). 터치가 로딩 전환 시점을 가려 루프를 애초에 못 건 경우까지 같은 규칙이 처리한다. 터치 후 **0.6초 간격**을 두고 재개해 터치에 들러붙지 않게 한다. `_noLoadingClips` 캐시로 빈 풀에서 매 0.6초 헛도는 것을 막고 `Bind`에서 리셋한다. 로딩이 아닐 때 비용은 문자열 비교 1회.

**`MoodBucketOf`는 `DefaultVrmaScan`으로 이동.** `EmotialController`는 Assembly-CSharp라 asmdef 테스트가 참조할 수 없다(가시성 문제가 아니다). 터치 쪽 `TouchFolderOf`가 Characters 어셈블리에 있는 선례를 따랐다. 새 테스트는 **변이 검사로 검증**했다 — `"loading"`을 `"loadng"`으로 한 글자 바꾸면 2건이 실패한다.

**남은 구멍(의도적):** `chin_touch`의 팔 각도는 실모델 확인 전 추정값이다.

### 로딩 클립 3개 (`react/loading`)

사용자 요청 "로딩 중 심심하다"에 대한 답. **한 클립이 대기 내내 루프**하므로 길고 beat가 여러 개다.

| 클립 | 길이 | 최대 각속도 | 내용 |
|---|---|---|---|
| `think_tilt` | 6.17s | 18.2 | 시선 위로, 고개 각도 천천히 변화. 팔은 안식 |
| `sway_wait` | 5.68s | 11.1 | 체중 좌우 이동. **중간에 안식 자세 키(영점 교차)** |
| `chin_touch` | 6.65s | 86.6 | 턱에 손. 팔 각도는 추정값 — 조정 1순위 |

`sway_wait`의 중간 키는 필수다. 좌우 극값만 찍으면 접선 가드가 그 구간을 SmoothStep과 동일하게 만들어 뻣뻣해진다.

**`idle/loading`은 만들지 않는다.** 대기 모션은 1~60분 타이머 + 우선순위 `Idle`(1)이라 `Normal`(2)인 로딩 루프가 거부한다 — 절대 재생되지 않는 파일이 된다.

**`DefaultMotionCatalogTests.cs` 신설(6건):** 전 클립의 안식 자세 시작·종료(±0.5°), 각속도 상한, 카테고리/버킷 유효성, 경로 중복 없음, 그리고 **`wave` 각속도 핀(387.445 ± 2.0)** — 상한의 92%를 쓰므로 타이밍·진폭을 건드리면 조용히 넘어가는 대신 테스트가 터진다.

---

# 단계 3 — 카탈로그 생산

## Task 10: 클립 그룹별 생산

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Editor/Vrma/DefaultMotionCatalog.cs`
- Modify: `Assets/Scripts/ProjectLucia/Editor/Vrma/VrmaExporter.cs` (손가락 본이 필요한 경우에만)
- Create: `Assets/Tests/EditMode/Characters/DefaultMotionCatalogTests.cs`

**이 Task는 반복 작업이다.** 스펙 §5의 그룹을 **한 번에 하나씩** 만들고, 그룹마다 프리뷰로 확인한 뒤 사용자에게 보여준다. 47개를 한꺼번에 만들어 놓고 나중에 고치려 하지 말 것 — Task 6의 피드백에서 나온 진폭 기준이 어긋나면 전부 다시 만들어야 한다.

**43개 클립의 키프레임 값을 이 계획에 미리 적지 않는 것은 의도된 것이다.** 절차적 모션의 적정 진폭·타이밍은 실모델에서 보기 전에는 정할 수 없다는 것이 이미 실측된 사실이고(스펙 §1.2), 앞 그룹의 피드백이 다음 그룹의 기준값을 정한다. 아래 Step 3에 `touch/head` 그룹 4개를 **완전한 코드로** 실어 두었다 — 나머지 그룹은 이 구조(키 3~6개 + `Lag` 2~4개 + `Noise` 1개, 각 클립 고유 seed)를 그대로 따르되, 값은 직전 그룹 확인 결과를 반영해 정한다. 구조를 바꿀 필요가 생기면 계획을 벗어난 것이니 멈추고 보고할 것.

**`freq`는 `6 / 클립길이` 안팎으로 잡을 것.** Task 1의 값-노이즈는 `t × freq`의 정수 격자를 쓰므로, 클립 동안 격자를 여러 칸 지나야 실제로 흔들린다. 실측: 4.4초 클립에서 `freq 0.35`(≈2칸)면 시드의 **52%만** 부호를 넘고, 나머지는 노이즈가 상수가 되어 미세 변주가 아니라 **조용한 자세 이동**이 된다. `freq 1.5`(≈6.6칸)면 98%, `freq 3.0`이면 100%다. 예: 2.2초 클립 → `freq: 2.7f`.

**진동은 극값만 찍지 말고 영점 교차도 키로 찍을 것.** Task 1의 접선 가드는 국소 극값에서 속도를 0으로 만든다(방향 전환 지점이므로 물리적으로 옳다). 그런데 진동을 극값만으로 키잉하면(`{10,−10,10,−10}`) **내부 키가 전부 극값이라 전 구간이 SmoothStep과 비트 단위로 같아진다**(실측 최대 차이 0.000004) — 포즈마다 딱 멈추는, 이 작업이 없애려는 바로 그 뻣뻣함이다. 중간값 키를 넣으면(`{10,0,−10,0,10}`) 영점 교차에서 속도가 살아난다(접선 ±20.0). 흔들기·끄덕임처럼 왕복하는 클립은 반드시 중간 키를 넣는다.

**작업 순서(그룹당 1사이클):**
1. `Entries`에 그룹의 항목과 `Build*` 메서드를 추가
2. 테스트 실행 → 계약 테스트(아래 Step 1) 통과 확인
3. `Tools > Lucia > Dev > 기본 VRMA 생성` 실행
4. `Tools > Lucia > Dev > VRMA 프리뷰`로 그 그룹을 눈으로 확인
5. 사용자에게 보여주고 피드백 반영
6. 다음 그룹으로

**그룹 순서:** `idle/neutral`(나머지 4개) → `touch/head` → `touch/body` → `touch/arm` → `touch/leg` → `touch/general`(나머지 2개) → `idle/happy` → `idle/sad` → `idle/angry` → `idle/loading` → `react/*`

- [ ] **Step 1: 카탈로그 전체에 걸리는 계약 테스트 작성(그룹 추가 전에 먼저)**

`Assets/Tests/EditMode/Characters/DefaultMotionCatalogTests.cs`:

```csharp
using NUnit.Framework;
using ProjectLucia.Characters.Vrm.Motion;
using ProjectLucia.Vrma;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
{
    /// <summary>
    /// 카탈로그의 모든 클립이 지켜야 하는 계약. 클립을 추가할 때마다 자동으로 검사 범위에 들어간다.
    /// </summary>
    public class DefaultMotionCatalogTests
    {
        [Test]
        public void EveryClip_StartsAndEndsAtRestPose()
        {
            var rest = VrmaPose.Rest();
            foreach (var e in DefaultMotionCatalog.All)
            {
                var b = e.Build();
                var first = b.SampleAt(0f);
                var last = b.SampleAt(b.Length);
                foreach (var kv in rest.Rotations)
                {
                    AssertClose(kv.Value, first.Get(kv.Key), 0.5f, $"{e.Bucket}/{e.FileName} 시작 {kv.Key}");
                    AssertClose(kv.Value, last.Get(kv.Key), 0.5f, $"{e.Bucket}/{e.FileName} 끝 {kv.Key}");
                }
            }
        }

        [Test]
        public void EveryClip_StaysUnderSpringBoneSafeAngularSpeed()
        {
            foreach (var e in DefaultMotionCatalog.All)
            {
                var b = e.Build();
                Assert.Less(b.MaxAngularSpeedDegPerSec(), VrmaBuilder.SpringBoneSafeDegPerSec,
                            $"{e.Category}/{e.Bucket}/{e.FileName} 각속도 초과 — 스프링본이 튄다");
            }
        }

        [Test]
        public void EveryClip_HasReasonableLength()
        {
            foreach (var e in DefaultMotionCatalog.All)
            {
                var b = e.Build();
                Assert.Greater(b.Length, 0.5f, $"{e.FileName} 너무 짧다");
                Assert.Less(b.Length, 12f, $"{e.FileName} 너무 길다");
            }
        }

        [Test]
        public void EveryEntry_UsesKnownCategoryAndBucket()
        {
            foreach (var e in DefaultMotionCatalog.All)
            {
                if (e.Category == "touch") CollectionAssert.Contains(DefaultVrmaScan.Parts, e.Bucket, e.FileName);
                else if (e.Category == "idle" || e.Category == "react") CollectionAssert.Contains(DefaultVrmaScan.Moods, e.Bucket, e.FileName);
                else Assert.Fail($"알 수 없는 카테고리 {e.Category} ({e.FileName})");
            }
        }

        [Test]
        public void EveryEntry_HasUniquePathWithinItsBucket()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (var e in DefaultMotionCatalog.All)
                Assert.IsTrue(seen.Add($"{e.Category}/{e.Bucket}/{e.FileName}"), $"중복 클립: {e.FileName}");
        }

        static void AssertClose(Vector3 expected, Vector3 actual, float tol, string label)
        {
            Assert.AreEqual(expected.x, actual.x, tol, label + " x");
            Assert.AreEqual(expected.y, actual.y, tol, label + " y");
            Assert.AreEqual(expected.z, actual.z, tol, label + " z");
        }
    }
}
```

- [ ] **Step 2: 계약 테스트가 기존 4개에서 통과하는지 확인**

Run: 위 명령(결과 파일 `vrma-tests-17`)
Expected: `result="Passed"`, `failed="0"`. 5건 통과. **여기서 실패하면 Task 6의 클립 4개가 계약을 어긴 것이니 먼저 고친다.**

- [ ] **Step 3~N: 그룹별 사이클 반복**

각 그룹에 대해 다음을 수행한다. 예시로 `touch/head` 그룹을 완전히 보인다 — 나머지 그룹도 **같은 형태**로 만든다.

`DefaultMotionCatalog.Entries`에 추가:

```csharp
            new Entry("touch", "head", "lean_into", BuildHeadLeanInto),
            new Entry("touch", "head", "flinch", BuildHeadFlinch),
            new Entry("touch", "head", "headpat", BuildHeadPat),
            new Entry("touch", "head", "shy_turn", BuildHeadShyTurn),
```

그리고 `Build*` 메서드를 추가:

```csharp
        // ──────────────────────────────────────────── touch/head

        /// <summary>눈 감고 기대기 — 머리를 만진 쪽으로 기울이고 어깨가 살짝 올라간다.</summary>
        static VrmaBuilder BuildHeadLeanInto()
            => new VrmaBuilder("lean_into", 2.2f)
                .Key(0f, p => { })
                .Key(0.7f, p => p
                    .Set(HumanBodyBones.Head, pitch: 6f, roll: 12f)
                    .Set(HumanBodyBones.Neck, pitch: 3f, roll: 6f)
                    .Set(HumanBodyBones.Chest, roll: 3f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -4f))
                .Key(1.5f, p => p
                    .Set(HumanBodyBones.Head, pitch: 7f, roll: 14f)
                    .Set(HumanBodyBones.Neck, pitch: 3f, roll: 6f)
                    .Set(HumanBodyBones.Chest, roll: 3f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -4f))
                .Key(2.2f, p => { })
                .Lag(HumanBodyBones.Head, 0.13f)
                .Lag(HumanBodyBones.Neck, 0.07f)
                .Noise(ampDeg: 0.5f, freq: 2.7f, seed: 101);

        /// <summary>움찔 — 빠르게 움츠렸다가 천천히 풀린다. 각속도 상한에 걸리지 않게 0.25s 이상으로 잡는다.</summary>
        static VrmaBuilder BuildHeadFlinch()
            => new VrmaBuilder("flinch", 1.6f)
                .Key(0f, p => { })
                .Key(0.28f, p => p
                    .Set(HumanBodyBones.Head, pitch: 14f, yaw: -8f)
                    .Set(HumanBodyBones.Neck, pitch: 7f)
                    .Set(HumanBodyBones.Chest, pitch: 5f)
                    .Set(HumanBodyBones.LeftShoulder, roll: -7f)
                    .Set(HumanBodyBones.RightShoulder, roll: 7f))
                .Key(0.75f, p => p
                    .Set(HumanBodyBones.Head, pitch: 6f, yaw: -3f)
                    .Set(HumanBodyBones.Neck, pitch: 3f))
                .Key(1.6f, p => { })
                .Lag(HumanBodyBones.Head, 0.06f)
                .Noise(ampDeg: 0.4f, freq: 3.8f, seed: 102);

        /// <summary>쓰다듬 받기 — 머리가 위아래로 작게 눌리는 리듬(2회).</summary>
        static VrmaBuilder BuildHeadPat()
            => new VrmaBuilder("headpat", 2.4f)
                .Key(0f, p => { })
                .Key(0.5f, p => p.Set(HumanBodyBones.Head, pitch: 8f).Set(HumanBodyBones.Neck, pitch: 4f))
                .Key(0.95f, p => p.Set(HumanBodyBones.Head, pitch: 2f).Set(HumanBodyBones.Neck, pitch: 1f))
                .Key(1.4f, p => p.Set(HumanBodyBones.Head, pitch: 8f).Set(HumanBodyBones.Neck, pitch: 4f))
                .Key(1.85f, p => p.Set(HumanBodyBones.Head, pitch: 2f).Set(HumanBodyBones.Neck, pitch: 1f))
                .Key(2.4f, p => { })
                .Lag(HumanBodyBones.Head, 0.09f)
                .Noise(ampDeg: 0.5f, freq: 2.5f, seed: 103);

        /// <summary>부끄러워 고개 돌리기 — 요로 돌리며 살짝 숙인다.</summary>
        static VrmaBuilder BuildHeadShyTurn()
            => new VrmaBuilder("shy_turn", 2.6f)
                .Key(0f, p => { })
                .Key(0.8f, p => p
                    .Set(HumanBodyBones.Head, pitch: 9f, yaw: 26f)
                    .Set(HumanBodyBones.Neck, yaw: 10f)
                    .Set(HumanBodyBones.Chest, yaw: 6f)
                    .Set(HumanBodyBones.Hips, yaw: 3f))
                .Key(1.7f, p => p
                    .Set(HumanBodyBones.Head, pitch: 10f, yaw: 24f)
                    .Set(HumanBodyBones.Neck, yaw: 10f)
                    .Set(HumanBodyBones.Chest, yaw: 6f)
                    .Set(HumanBodyBones.Hips, yaw: 3f))
                .Key(2.6f, p => { })
                .Lag(HumanBodyBones.Chest, 0.07f)
                .Lag(HumanBodyBones.Neck, 0.11f)
                .Lag(HumanBodyBones.Head, 0.16f)
                .Noise(ampDeg: 0.5f, freq: 2.3f, seed: 104);
```

그룹을 추가할 때마다:

1. Run: 위 명령(결과 파일 번호를 올려서). Expected: `result="Passed"`, `failed="0"` — 특히 `EveryClip_StartsAndEndsAtRestPose`와 `EveryClip_StaysUnderSpringBoneSafeAngularSpeed`.
2. Unity에서 `Tools > Lucia > Dev > 기본 VRMA 생성` 실행.
3. `Tools > Lucia > Dev > VRMA 프리뷰`에서 그 그룹 클립을 재생.
4. 사용자에게 보고하고 피드백을 받는다.

**손가락을 쓰는 클립을 만들려면 먼저 `VrmaExporter.Skeleton`에 손가락 본을 추가해야 한다.** 골격에 없는 본은 `ApplyPose`가 건드리지 않아 조용히 무시된다. 손가락이 필요해지면 `HumanBodyBones.LeftThumbProximal`부터 15개(및 오른손 15개)를 손 위치 근처의 적당한 좌표로 `Skeleton`에 넣고, `ParentOf`가 VRM 규격 부모를 따라가므로 부모 지정은 자동이다.

- [ ] **Step N+1: 전 그룹 완료 후 최종 확인**

모든 그룹이 끝나면 생성된 파일 수를 센다:

```powershell
(Get-ChildItem "CharacterPacks\DefaultVrma" -Recurse -Filter *.vrma).Count
```

Expected: `DefaultMotionCatalog.All.Count`와 일치.

앱을 켜서 진단 로그의 `기본 idle N·기본 touch N·기본 react N`이 기대치와 맞는지 확인한다.

---

### ✅ 카탈로그 완성 (2026-08-20 — 46개, 280/280 skipped 0)

스펙 §5 목표치를 정확히 채웠다. `DefaultMotionCatalog.cs` 2,433줄.

| 버킷 | 개수 | | 버킷 | 개수 |
|---|---|---|---|---|
| idle/neutral | 6 | | touch/head | 4 |
| idle/happy | 4 | | touch/body | 4 |
| idle/sad | 4 | | touch/arm | 4 |
| idle/angry | 4 | | touch/leg | 3 |
| react/happy·sad·angry | 6 | | touch/general | 4 |
| react/loading | 3 | | **합계** | **46** |

**`idle/loading`은 의도적으로 만들지 않았다** — 대기 타이머 1~60분 + 우선순위 `Idle`(1)이라 `Normal`(2)인 로딩 루프가 거부한다. 절대 재생되지 않는 파일이 된다.

**저작 방식:** 배치별로 에이전트에게 동작 의도 + 실측된 본 방향 사실을 주고 코드를 쓰게 했다. 계약(안식 자세 시작·종료, 각속도 상한, 버킷 유효성, 경로 중복)이 `DefaultMotionCatalogTests`로 전 클립에 자동 적용되므로 잘못 만들면 조용히 통과하지 않고 실패한다.

**각속도 분포:** 최저 `shoulder_droop` 22.6 → 최고 `wave` 387.4(상한 420의 92%). `wave` 외에는 전부 220 이하. 대기 클립은 22~116, 터치 반응은 23~150, 감정 반응은 25~183.

**저작 중 확립된 규약(다음에 클립을 추가할 때 지킬 것):**
- **팔·다리 터치 클립은 전부 왼쪽 기준**으로 만든다. 런타임 미러링이 "왼쪽=그대로, 오른쪽=반전"이므로 오른쪽 기준으로 만들면 양쪽 다 반대로 나온다.
- **수직 이동은 불가능하다.** `HipsOffset.y`는 0 고정(런타임 호흡 레이어가 상하 담당). 점프·폴짝·웅크림은 만들 수 없다 — 무릎·척추 관절로 암시하는 수밖에 없고 약하게 읽힌다. 계획 초안의 "폴짝"을 `weight_off`로 교체한 이유.
- **팔이 몸통 앞에서 겹치는 포즈는 두 팔을 다른 평면에 둔다.** `arms_cross` 실측 기준(위팔 pitch 6° 차, 팔뚝 굽힘 10° 차)이면 뚫지 않는다. `self_hug`·`arms_folded_idle`이 이걸 재사용한다.
- **같은 계열 클립이 복제가 되지 않게 한다.** `body_sway` vs `sway`는 머리가 선행/가슴이 동조/비대칭 리듬 세 가지를 반전해 구분했고, `shoulder_droop` vs `head_low`는 무게를 지는 관절 자체를 다르게 했다.

**미검증(전부 실모델 확인 필요):** 팔이 얼굴·몸통에 접근하는 클립의 기하(`chin_touch`·`hair_fix`·`self_hug`·`arms_cross`·`hands_together`·`wave_off`), 다리 roll·발 pitch 부호(기존 클립에 선례가 없어 추론), `turn_away`의 머리 선행/후행 판단.

---

# 단계 4 — 런타임 변주 레이어

## Task 11: 호흡 곡선 개선

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Characters/Vrm/BreathingLayer.cs`
- Modify: `Assets/Scripts/ProjectLucia/Characters/Vrm/VrmDriver.cs`
- Create: `Assets/Tests/EditMode/Characters/BreathingLayerTests.cs`

**배경:** 호흡 레이어는 이미 존재하며 매 프레임 돈다. 문제는 ⑴ 진폭 ±1°가 과거 "±2°는 실모델에서 안 보인다" 실측과 같은 규모라 보이지 않을 가능성이 높고, ⑵ 대칭 사인파라 실제 호흡(들숨이 빠르고 날숨이 느림)과 다르며, ⑶ 큰 모션 재생 중에도 그대로 얹혀 이중으로 흔들린다는 것이다.

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Characters/BreathingLayerTests.cs`:

```csharp
using NUnit.Framework;
using ProjectLucia.Characters.Vrm;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
{
    public class BreathingLayerTests
    {
        [Test]
        public void BreathCurve_IsContinuousAcrossThePeriod()
        {
            const float h = 1e-4f;
            for (float p = h; p < 1f; p += 0.01f)
                Assert.AreEqual(BreathingLayer.BreathCurve(p - h), BreathingLayer.BreathCurve(p + h), 0.02f, "p=" + p);
            // 주기 경계(1 → 0)도 이어져야 한다.
            Assert.AreEqual(BreathingLayer.BreathCurve(1f - h), BreathingLayer.BreathCurve(0f + h), 0.02f, "주기 경계");
        }

        [Test]
        public void BreathCurve_SpansMinusOneToOne()
        {
            float min = 1f, max = -1f;
            for (float p = 0f; p < 1f; p += 0.001f)
            {
                float v = BreathingLayer.BreathCurve(p);
                if (v < min) min = v;
                if (v > max) max = v;
            }
            Assert.AreEqual(-1f, min, 0.01f);
            Assert.AreEqual(1f, max, 0.01f);
        }

        [Test]
        public void BreathCurve_InhaleIsFasterThanExhale()
        {
            // 들숨(−1→1)이 날숨(1→−1)보다 짧은 시간에 일어나야 한다.
            float peak = 0f;
            float best = -2f;
            for (float p = 0f; p < 1f; p += 0.001f)
            {
                float v = BreathingLayer.BreathCurve(p);
                if (v > best) { best = v; peak = p; }
            }
            Assert.Less(peak, 0.5f, "정점이 주기 전반부에 있어야 들숨이 빠른 것");
            Assert.AreEqual(BreathingLayer.InhaleRatio, peak, 0.02f);
        }

        [Test]
        public void Sample_UsesBreathCurve_ForChestAndBob()
        {
            var layer = new BreathingLayer();
            float t = 1.0f;
            float phase = (t * BreathingLayer.BreathHz) % 1f;
            var s = layer.Sample(t);
            Assert.AreEqual(BreathingLayer.ChestAmpDeg * BreathingLayer.BreathCurve(phase), s.ChestPitchDeg, 1e-4f);
            Assert.AreEqual(BreathingLayer.HipsBobAmp * BreathingLayer.BreathCurve(phase), s.HipsBobMeters, 1e-6f);
        }

        [Test]
        public void Amplitudes_AreVisibleOnRealModels()
        {
            // ±1°는 과거 실측에서 "거의 안 보인다"는 피드백을 받은 규모다(스펙 §1.3).
            Assert.GreaterOrEqual(BreathingLayer.ChestAmpDeg, 2.5f);
            Assert.GreaterOrEqual(BreathingLayer.HipsBobAmp, 0.010f);
        }

        [Test]
        public void MotionDamp_ReducesBreathingWhileMotionPlays()
        {
            Assert.AreEqual(1f, BreathingLayer.ScaleForMotionWeight(0f), 1e-4f, "모션 없으면 그대로");
            Assert.AreEqual(BreathingLayer.MotionDamp, BreathingLayer.ScaleForMotionWeight(1f), 1e-4f, "모션 전개 시 감쇠");
            Assert.Less(BreathingLayer.ScaleForMotionWeight(0.5f), 1f);
            Assert.Greater(BreathingLayer.ScaleForMotionWeight(0.5f), BreathingLayer.MotionDamp);
        }
    }
}
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: 위 명령(결과 파일 `vrma-tests-30`)
Expected: 컴파일 실패 — `BreathCurve` / `InhaleRatio` / `ScaleForMotionWeight` / `MotionDamp`를 찾을 수 없음.

- [ ] **Step 3: `BreathingLayer` 재작성**

`Assets/Scripts/ProjectLucia/Characters/Vrm/BreathingLayer.cs` 전체를 교체:

```csharp
using UnityEngine;

namespace ProjectLucia.Characters.Vrm
{
    /// <summary>
    /// 절차적 호흡·체중 이동(스펙 §4.6, 진폭·곡선은 §6에서 개선). 모션 클립과 무관하게 매 프레임 얹혀
    /// "정지 느낌"을 없애는 층이다 — 클립이 하나도 없어도 캐릭터가 살아 있어 보이게 하는 것이 목적.
    ///
    /// 곡선은 대칭 사인파가 아니라 들숨이 빠르고 날숨이 느린 비대칭 곡선이다(실제 호흡의 리듬).
    /// 진폭은 과거 실측(±1~2°는 실모델에서 거의 안 보임)에 따라 올려 잡았다.
    /// </summary>
    public sealed class BreathingLayer
    {
        public const float BreathHz = 0.25f, ChestAmpDeg = 3f, HipsBobAmp = 0.012f, SwayYawAmp = 2.5f, SwayRollAmp = 1.8f, SwayHz = 0.07f;

        /// <summary>주기 중 들숨이 차지하는 비율. 0.4 = 들숨 40%·날숨 60%.</summary>
        public const float InhaleRatio = 0.4f;

        /// <summary>모션이 완전히 전개됐을 때의 호흡 배율. 0이면 모션 중 호흡이 사라져 오히려 뻣뻣해진다.</summary>
        public const float MotionDamp = 0.35f;

        public readonly struct Sampled
        {
            public readonly float ChestPitchDeg, HipsBobMeters, HipsYawDeg, HipsRollDeg;
            public Sampled(float c, float b, float y, float r) { ChestPitchDeg = c; HipsBobMeters = b; HipsYawDeg = y; HipsRollDeg = r; }
        }

        /// <summary>위상 p∈[0,1) → −1..1. p=0이 날숨 끝(최소), p=InhaleRatio가 들숨 끝(최대). 주기 경계에서 연속.</summary>
        public static float BreathCurve(float p)
        {
            p -= Mathf.Floor(p);
            if (p < InhaleRatio)
                return Mathf.Sin(Mathf.PI * (p / InhaleRatio) - Mathf.PI * 0.5f);   // −1 → 1
            return Mathf.Cos(Mathf.PI * ((p - InhaleRatio) / (1f - InhaleRatio)));   // 1 → −1
        }

        /// <summary>모션 가중치(0..1)에 따른 호흡 배율 — 모션이 클수록 호흡을 줄여 이중 흔들림을 막는다.</summary>
        public static float ScaleForMotionWeight(float motionWeight)
            => Mathf.Lerp(1f, MotionDamp, Mathf.Clamp01(motionWeight));

        public Sampled Sample(float time)
        {
            float breath = BreathCurve(time * BreathHz);
            float sway = 2f * Mathf.PI * SwayHz * time;
            return new Sampled(ChestAmpDeg * breath, HipsBobAmp * breath,
                               SwayYawAmp * Mathf.Sin(sway), SwayRollAmp * Mathf.Sin(sway * 0.7f + 1f));
        }
    }
}
```

- [ ] **Step 4: `VrmDriver`에 모션 가중치 연동**

`Assets/Scripts/ProjectLucia/Characters/Vrm/VrmDriver.cs`:

**(a)** 필드 추가(`_motionHips` 선언 근처):

```csharp
        float _motionWeight;   // 이번 프레임 최대 레이어 가중치 — ApplyBreathing이 호흡을 감쇠하는 데 쓴다
```

**(b)** `ApplyMotions`의 시작 부분을 수정. 기존:

```csharp
            var layers = _motions.Update(Time.time);
            if (layers.Count == 0 || _pairs == null) return;
```

를 다음으로 교체:

```csharp
            var layers = _motions.Update(Time.time);
            _motionWeight = 0f;
            for (int i = 0; i < layers.Count; i++)
                if (layers[i].Weight > _motionWeight) _motionWeight = Mathf.Clamp01(layers[i].Weight);
            if (layers.Count == 0 || _pairs == null) return;
```

**(c)** `ApplyBreathing`의 첫 줄을 수정. 기존:

```csharp
            var s = _breath.Sample(_t);
```

를 다음으로 교체:

```csharp
            var s = _breath.Sample(_t);
            float bs = BreathingLayer.ScaleForMotionWeight(_motionWeight);
```

그리고 이어지는 세 줄에서 진폭에 `bs`를 곱한다:

```csharp
            Mul(rig, chest, Quaternion.Euler(s.ChestPitchDeg * bs, 0f, 0f));
            Mul(rig, HumanBodyBones.Hips, Quaternion.Euler(0f, s.HipsYawDeg * bs, s.HipsRollDeg * bs));
```

그리고 힙 bob:

```csharp
                ((INormalizedPoseApplicable)rig).SetRawHipsPosition(basePos + new Vector3(0f, s.HipsBobMeters * bs, 0f));
```

- [ ] **Step 5: 테스트 통과 확인**

Run: 위 명령(결과 파일 `vrma-tests-31`)
Expected: `result="Passed"`, `failed="0"`. `BreathingLayerTests` 6건 통과.

- [ ] **Step 6: 실앱 확인**

앱을 켜고 **모션이 없는 상태**에서 캐릭터가 숨 쉬는 게 보이는지 확인한다. 이것이 스펙 §6에서 "모든 클립에 공짜로 적용되는 개선"이라고 한 항목이다. 진폭이 과하면 `ChestAmpDeg`를 낮추고, 안 보이면 올린다 — **사용자 눈으로 확정할 것.**

---

## Task 12: 스케줄러 진폭 랜덤화

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Characters/Vrm/Motion/VrmMotionScheduler.cs`
- Modify: `Assets/Scripts/ProjectLucia/Live2D/EmotialController.cs`
- Modify: `Assets/Tests/EditMode/Characters/VrmMotionSchedulerTests.cs`

**원리:** 레이어 가중치를 1보다 낮추면 `VrmDriver.ApplyMotions`가 안식 자세와 `Slerp`하므로 동작이 그만큼 작아진다. 같은 클립도 매번 조금씩 다른 크기로 나온다.

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Characters/VrmMotionSchedulerTests.cs`에 추가:

```csharp
        [Test]
        public void Play_Amplitude_ScalesLayerWeight()
        {
            var s = new VrmMotionScheduler();
            var clip = new FakeClip { Name = "c", Length = 4f, FadeInTime = 0.5f, FadeOutTime = 0.5f };
            s.Play(clip, VrmMotionPriority.Normal, loop: true, speed: 1f, now: 0f, amplitude: 0.5f);
            var layers = s.Update(1f);
            Assert.AreEqual(1, layers.Count);
            Assert.AreEqual(0.5f, layers[0].Weight, 1e-4f, "루프 단일 모션은 가중치 1 × 진폭 0.5");
        }

        [Test]
        public void Play_DefaultAmplitude_IsOne()
        {
            var s = new VrmMotionScheduler();
            var clip = new FakeClip { Name = "c", Length = 4f, FadeInTime = 0.5f, FadeOutTime = 0.5f };
            s.Play(clip, VrmMotionPriority.Normal, loop: true, speed: 1f, now: 0f);
            Assert.AreEqual(1f, s.Update(1f)[0].Weight, 1e-4f);
        }

        [Test]
        public void Play_AmplitudeIsClampedToSaneRange()
        {
            var s = new VrmMotionScheduler();
            var clip = new FakeClip { Name = "c", Length = 4f, FadeInTime = 0.5f, FadeOutTime = 0.5f };
            s.Play(clip, VrmMotionPriority.Normal, loop: true, speed: 1f, now: 0f, amplitude: 5f);
            Assert.AreEqual(1f, s.Update(1f)[0].Weight, 1e-4f, "1을 넘는 진폭은 무의미(안식 자세 너머로 외삽되지 않는다)");
        }
```

`FakeClip`은 `VrmMotionSchedulerTests.cs:6`에 이미 정의되어 있고 프로퍼티명은 `Name`/`Length`/`FadeInTime`/`FadeOutTime`이다(`IVrmMotionClip` 인터페이스와 동일). 위 코드는 그 이름을 그대로 쓴다.

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: 위 명령(결과 파일 `vrma-tests-32`)
Expected: 컴파일 실패 — `Play`에 `amplitude` 인자가 없음.

- [ ] **Step 3: 스케줄러 수정**

`VrmMotionScheduler.cs`:

**(a)** `Playing` 클래스에 필드 추가:

```csharp
            public float Amplitude = 1f;
```

**(b)** `Play` 시그니처와 큐 추가부를 수정:

```csharp
        public bool Play(IVrmMotionClip clip, VrmMotionPriority priority, bool loop, float speed, float now, float amplitude = 1f)
```

그리고 `_queue.Add(...)` 줄을 다음으로 교체:

```csharp
            _queue.Add(new Playing { Clip = clip, StartTime = now, Speed = speed, Loop = loop, Amplitude = Mathf.Clamp01(amplitude), EndTime = loop ? -1f : now + clip.Length / speed });
```

`Mathf`를 쓰려면 파일 상단에 `using UnityEngine;`을 추가한다(현재는 `System`/`System.Collections.Generic`만 있다). 순수 상태 기계라는 성격을 유지하려면 대신 다음 지역 함수를 써도 된다:

```csharp
            float amp = amplitude < 0f ? 0f : amplitude > 1f ? 1f : amplitude;
```

**후자를 택한다** — 이 클래스는 의도적으로 UnityEngine 의존이 없다.

**(c)** `Update`의 레이어 생성 두 곳에 진폭을 곱한다.

단일 레이어 경로:

```csharp
                _layers.Add(new VrmMotionLayer(latest.Clip, ClipTime(latest, latestElapsed), w * latest.Amplitude));
```

블렌딩 경로:

```csharp
                _layers.Add(new VrmMotionLayer(e.Clip, ClipTime(e, elapsed), fadeIn * fadeOut * e.Amplitude));
```

- [ ] **Step 4: `VrmDriver.PlayMotion`에 진폭 전달**

`VrmDriver.cs`:

```csharp
        public bool PlayMotion(IVrmMotionClip clip, VrmMotionPriority priority = VrmMotionPriority.Force, bool loop = false, float speed = 1f, float amplitude = 1f)
            => IsBound && _motions.Play(clip, priority, loop, Mathf.Max(0.01f, speed), Time.time, amplitude);
```

- [ ] **Step 5: `EmotialController`에서 진폭을 흔들어 재생**

`EmotialController.cs`의 `VariedSpeed()` 옆에 추가:

```csharp
        /// <summary>같은 클립도 매번 조금씩 다른 크기로 — 가중치를 낮추면 안식 자세와 블렌딩돼 동작이 작아진다(스펙 §6).</summary>
        static float VariedAmplitude() => Random.Range(0.85f, 1f);
```

그리고 Task 9에서 넣은 `PlayMotion` 호출 세 곳(터치·대기·감정 반응)에 인자를 추가한다:

```csharp
_character.VrmDriver.PlayMotion(vclip, VrmMotionPriority.Force, false, VariedSpeed(), VariedAmplitude());
_character.VrmDriver.PlayMotion(vclip, VrmMotionPriority.Idle, false, VariedSpeed(), VariedAmplitude());
_character.VrmDriver.PlayMotion(rclip, VrmMotionPriority.Normal, false, VariedSpeed(), VariedAmplitude());
```

- [ ] **Step 6: 테스트 통과 확인**

Run: 위 명령(결과 파일 `vrma-tests-33`)
Expected: `result="Passed"`, `failed="0"`.

---

## Task 13: 좌우 미러링

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Characters/Vrm/Motion/VrmaClip.cs`
- Modify: `Assets/Scripts/ProjectLucia/Characters/Vrm/VrmDriver.cs`
- Modify: `Assets/Scripts/ProjectLucia/Live2D/EmotialController.cs`
- Create: `Assets/Tests/EditMode/Characters/VrmBoneMirrorTests.cs`

**배경:** 스펙 §6의 마지막 항목이자 가장 비싼 항목이다. `arm`/`leg` 터치에서 만진 쪽에 맞춰 클립을 좌우 반전해 재생한다. 클립을 좌우 두 벌 만들지 않아도 되는 대신, 포즈 적용 경로에 반전을 끼워 넣어야 한다.

**반전 규칙:** 본은 좌↔우로 바꾸고, 로컬 회전은 x축(pitch)을 유지한 채 y(yaw)·z(roll)의 부호를 뒤집는다. 쿼터니언 `(x,y,z,w)`로는 `(x, −y, −z, w)`가 된다.

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Characters/VrmBoneMirrorTests.cs`:

```csharp
using NUnit.Framework;
using ProjectLucia.Characters.Vrm.Motion;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
{
    public class VrmBoneMirrorTests
    {
        [Test]
        public void MirrorBone_SwapsLeftAndRight()
        {
            Assert.AreEqual(HumanBodyBones.RightUpperArm, VrmBoneMirror.MirrorBone(HumanBodyBones.LeftUpperArm));
            Assert.AreEqual(HumanBodyBones.LeftUpperArm, VrmBoneMirror.MirrorBone(HumanBodyBones.RightUpperArm));
            Assert.AreEqual(HumanBodyBones.RightFoot, VrmBoneMirror.MirrorBone(HumanBodyBones.LeftFoot));
            Assert.AreEqual(HumanBodyBones.RightIndexProximal, VrmBoneMirror.MirrorBone(HumanBodyBones.LeftIndexProximal));
        }

        [Test]
        public void MirrorBone_LeavesCenterBonesAlone()
        {
            Assert.AreEqual(HumanBodyBones.Hips, VrmBoneMirror.MirrorBone(HumanBodyBones.Hips));
            Assert.AreEqual(HumanBodyBones.Head, VrmBoneMirror.MirrorBone(HumanBodyBones.Head));
            Assert.AreEqual(HumanBodyBones.Chest, VrmBoneMirror.MirrorBone(HumanBodyBones.Chest));
        }

        [Test]
        public void MirrorBone_IsItsOwnInverse()
        {
            for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
            {
                var b = (HumanBodyBones)i;
                Assert.AreEqual(b, VrmBoneMirror.MirrorBone(VrmBoneMirror.MirrorBone(b)), b.ToString());
            }
        }

        [Test]
        public void MirrorRotation_FlipsYawAndRoll_KeepsPitch()
        {
            var q = Quaternion.Euler(10f, 20f, 30f);
            var m = VrmBoneMirror.MirrorRotation(q);
            var e = m.eulerAngles;
            Assert.AreEqual(10f, Normalize(e.x), 0.01f);
            Assert.AreEqual(-20f, Normalize(e.y), 0.01f);
            Assert.AreEqual(-30f, Normalize(e.z), 0.01f);
        }

        [Test]
        public void MirrorRotation_IsItsOwnInverse()
        {
            var q = Quaternion.Euler(13f, -47f, 22f);
            var back = VrmBoneMirror.MirrorRotation(VrmBoneMirror.MirrorRotation(q));
            Assert.AreEqual(0f, Quaternion.Angle(q, back), 0.01f);
        }

        static float Normalize(float deg) => deg > 180f ? deg - 360f : deg;
    }
}
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run: 위 명령(결과 파일 `vrma-tests-34`)
Expected: 컴파일 실패 — `VrmBoneMirror`를 찾을 수 없음.

- [ ] **Step 3: 미러 도우미 구현**

`Assets/Scripts/ProjectLucia/Characters/Vrm/Motion/VrmBoneMirror.cs` (신규):

```csharp
using UnityEngine;

namespace ProjectLucia.Characters.Vrm.Motion
{
    /// <summary>
    /// 좌우 반전(스펙 §6). arm/leg 터치에서 만진 쪽에 맞춰 클립을 뒤집어 재생하기 위한 것 —
    /// 덕분에 클립을 좌우 두 벌 만들 필요가 없다.
    /// HumanBodyBones는 좌우 본이 Left*/Right*로 이름만 다르므로 이름 치환으로 짝을 찾는다.
    /// </summary>
    public static class VrmBoneMirror
    {
        static readonly HumanBodyBones[] Pair = BuildPairs();

        static HumanBodyBones[] BuildPairs()
        {
            int n = (int)HumanBodyBones.LastBone;
            var map = new HumanBodyBones[n];
            for (int i = 0; i < n; i++)
            {
                var name = ((HumanBodyBones)i).ToString();
                string other = name.StartsWith("Left") ? "Right" + name.Substring(4)
                             : name.StartsWith("Right") ? "Left" + name.Substring(5)
                             : null;
                map[i] = other != null && System.Enum.TryParse(other, out HumanBodyBones o) ? o : (HumanBodyBones)i;
            }
            return map;
        }

        /// <summary>좌우 짝 본. 중앙 본은 자기 자신. 자기 자신의 역함수다.</summary>
        public static HumanBodyBones MirrorBone(HumanBodyBones bone)
        {
            int i = (int)bone;
            return i >= 0 && i < Pair.Length ? Pair[i] : bone;
        }

        /// <summary>좌우 반전 회전 — pitch(x)는 유지, yaw(y)·roll(z) 부호 반전. 자기 자신의 역함수다.</summary>
        public static Quaternion MirrorRotation(Quaternion q) => new Quaternion(q.x, -q.y, -q.z, q.w);
    }
}
```

- [ ] **Step 4: 테스트 통과 확인**

Run: 위 명령(결과 파일 `vrma-tests-35`)
Expected: `result="Passed"`, `failed="0"`. 5건 통과.

- [ ] **Step 5: 재생 경로에 미러 플래그 연결**

**(a)** `VrmMotionScheduler.Playing`에 필드 추가:

```csharp
            public bool Mirror;
```

`VrmMotionLayer`에도 추가:

```csharp
    public readonly struct VrmMotionLayer
    {
        public readonly IVrmMotionClip Clip; public readonly float Time; public readonly float Weight; public readonly bool Mirror;
        public VrmMotionLayer(IVrmMotionClip clip, float time, float weight, bool mirror = false)
        { Clip = clip; Time = time; Weight = weight; Mirror = mirror; }
    }
```

`Play`에 `bool mirror = false` 인자를 추가해 `Playing`에 넣고, `Update`의 레이어 생성 두 곳에 `latest.Mirror` / `e.Mirror`를 넘긴다.

**(b)** `VrmDriver.ApplyMotions`의 본 적용 루프를 수정. 기존:

```csharp
                foreach (var (bone, parent) in _pairs)
                {
                    var t = rig.GetBoneTransform(bone);
                    if (t == null) continue;
                    if (!clip.TPose.GetWorldTransform(bone).HasValue) continue;
                    var q = clip.Pose.GetNormalizedLocalRotation(bone, parent);
                    t.localRotation = w >= 1f ? q : Quaternion.Slerp(t.localRotation, q, w);
                }
```

를 다음으로 교체:

```csharp
                foreach (var (bone, parent) in _pairs)
                {
                    var t = rig.GetBoneTransform(bone);
                    if (t == null) continue;
                    // 미러 재생이면 반대쪽 본의 회전을 가져와 좌우 반전한다.
                    var src = layer.Mirror ? VrmBoneMirror.MirrorBone(bone) : bone;
                    var srcParent = layer.Mirror ? VrmBoneMirror.MirrorBone(parent) : parent;
                    if (!clip.TPose.GetWorldTransform(src).HasValue) continue;
                    var q = clip.Pose.GetNormalizedLocalRotation(src, srcParent);
                    if (layer.Mirror) q = VrmBoneMirror.MirrorRotation(q);
                    t.localRotation = w >= 1f ? q : Quaternion.Slerp(t.localRotation, q, w);
                }
```

**(c)** `VrmDriver.PlayMotion`에 `bool mirror = false` 인자를 추가해 스케줄러로 넘긴다.

**(d)** `EmotialController.PlayTouch`에서 만진 쪽을 판정해 넘긴다. Task 9의 `TouchFolderFor` 옆에 추가:

```csharp
        /// <summary>오른쪽 부위를 만졌으면 true — 클립은 왼쪽 기준으로 만들고 오른쪽일 때 미러 재생한다.</summary>
        static bool IsRightSide(string partId)
            => !string.IsNullOrEmpty(partId) && partId.StartsWith("Right", System.StringComparison.Ordinal);
```

그리고 터치 재생 줄을 다음으로 바꾼다:

```csharp
                if (vclip != null)
                {
                    _lastTouchClip = vclip;
                    _character.VrmDriver.PlayMotion(vclip, VrmMotionPriority.Force, false, VariedSpeed(), VariedAmplitude(), IsRightSide(partId));
                }
```

**주의:** `partId`가 그룹 토큰(`RightArm`)이든 본 이름(`RightUpperArm`)이든 `Right` 접두사로 판정된다. 중앙 부위(`Head`/`Body`)는 false라 미러되지 않는다 — 의도한 동작이다.

- [ ] **Step 6: 테스트 통과 확인**

Run: 위 명령(결과 파일 `vrma-tests-36`)
Expected: `result="Passed"`, `failed="0"`. 기존 스케줄러 테스트도 전부 통과해야 한다(`mirror`가 선택 인자라 기존 호출부는 그대로).

- [ ] **Step 7: 실앱 확인**

VRM 캐릭터의 **왼팔과 오른팔을 각각** 만져 반응이 좌우 대칭으로 나오는지 확인한다. 팔이 몸을 뚫고 지나가거나 뒤집힌 방향으로 움직이면 `MirrorRotation`의 부호 규칙이 이 모델의 본 방향과 안 맞는 것이니, `(x, −y, −z, w)` 대신 `(−x, y, z, −w)`를 시험해 보고 결과를 기록한다.

---

# 단계 5 — 로드 성능

## Task 14: 로드 시간 측정과 대응

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Characters/Vrm/Motion/VrmMotionSet.cs` (측정 결과에 따라)

**배경:** `LoadBuckets`는 `VrmaClip.LoadSync`를 클립 수만큼 동기 호출한다. 4개에서 47개가 되면 캐릭터 로드가 10배 이상 느려질 수 있다. **먼저 재고, 문제가 아니면 그대로 둔다.**

- [ ] **Step 1: 측정**

`VrmMotionSet.Load`의 마지막 진단 줄에 소요 시간을 넣는다:

```csharp
        public void Load(string characterDir, IEnumerable<string> relFiles, string packRoot, Transform holder, List<string> diagnostics)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            // ... 기존 본문 ...
            diagnostics?.Add($"VRMA 폴더 {Clips.Count}·기본 idle {DefaultIdle.Count}·기본 touch {DefaultTouch.Count}·기본 react {CountAll(DefaultReactByMood)} ({sw.ElapsedMilliseconds}ms)");
        }
```

앱을 켜서 VRM 캐릭터를 로드하고 진단 로그의 ms 값을 기록한다.

- [ ] **Step 2: 판단**

| 측정값 | 조치 |
|---|---|
| 500ms 미만 | **그대로 둔다.** 지연 로드는 복잡도만 늘린다. 이 Task를 여기서 끝낸다 |
| 500ms 이상 | Step 3의 지연 로드로 전환 |

측정값을 사용자에게 보고하고 판단을 확인받는다.

- [ ] **Step 3: (500ms 이상일 때만) 멈추고 보고**

지연 로드는 **이 계획에서 구현하지 않는다.** 스펙 §3의 폴백 체인이 "이미 로드된 클립 중에서 고른다"를 전제하는데, 지연 로드는 "고른 뒤에 로드하고, 로드에 실패하면 그 후보를 빼고 다시 고른다"로 계약 자체가 바뀐다. 이건 새 설계 결정이라 스펙 개정이 먼저다.

측정값이 500ms를 넘으면 **여기서 멈추고** 다음을 사용자에게 보고한다:
- 측정된 로드 시간과 클립 개수
- 지연 로드는 폴백 계약 변경을 수반하므로 별도 스펙·계획이 필요하다는 점
- 임시 대안: 카탈로그에서 클립 수를 줄이거나, 감정 풀을 캐릭터 로드 시가 아니라 첫 감정 전환 시 읽게 하는 것

**측정값이 500ms 미만이면 Step 1의 계측 코드는 그대로 두고**(다음에 클립이 늘 때 다시 재는 데 쓴다) 이 Task를 종료한다.

- [ ] **Step 4: 최종 전체 테스트**

Run: 위 명령(결과 파일 `vrma-tests-40`), `-testFilter`를 지워 전체 EditMode를 돌린다:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode `
  -projectPath "C:\Users\USERNAME\Documents\GitHub\OpenMascotte\ProjectLucia" `
  -runTests -testPlatform EditMode `
  -testResults "$env:TEMP\vrma-tests-40.xml" -logFile "$env:TEMP\vrma-tests-40.log"
```

Expected: `result="Passed"`. 실패가 있다면 `CharacterHostTests` 관련인지 확인한다(기존 알려진 현상).

---

### ✅ 단계 4 완료 + 단계 5 측정 결과 (2026-08-20 — 297/297 skipped 0)

**단계 4(런타임 변주) 완료.** 호흡 비대칭 곡선·진폭 상향(가슴 1°→3°, bob 5→12mm)·모션 중 감쇠, 진폭 랜덤화(0.85~1.0), 좌우 미러링.

**미러링 검증(가정하지 않고 확인함):**
- **힙 위치도 미러링한다.** 회전만 뒤집으면 `weight_off`(골반 +0.035 X + 힙 roll +6 + 척추 −5)에서 **몸은 한쪽으로 기울고 체중은 반대쪽에 실린다.** 절대 위치가 아니라 **리타깃된 오프셋의 X만** negate. Z(전후)·Y는 미러 평면 안이라 그대로.
- **부호 규약 `(x, −y, −z, w)` 검증됨.** 내보내기 골격이 "정면 +Z, 왼쪽 −X"로 좌우가 X만 다르므로 미러 평면은 YZ. **`MirroringTheRestPose_ReproducesTheRestPose`** 테스트가 결정적 — 규약이 틀렸다면 안식 자세 미러링이 자기 자신을 내지 못한다.
- 기존 테스트 1건(`VrmDriverPartsTests.BreathingLayer_IsPeriodicAndSmall`)이 옛 호흡 상수를 하드코딩하고 있어 재작성했다.

### ⚠️ 단계 5 실측 — 로드 700ms, 임계 초과. 지연 로드는 미구현(의도)

| | 측정 |
|---|---|
| 클립 46개 동기 로드 | **~700ms**(정상), 872~890ms(콜드) |
| 클립당 | ~15ms (UniVRM glTF 파싱 + 휴머노이드 계층 생성) |
| 풀별 | idle 18개 250ms / touch 19개 185ms / react 9개 104ms |
| 비교: `.vrm` 본체 파싱 | 1,439ms |

**핵심은 절대값이 아니라 프레임 점유다.** `.vrm` 파싱 1.4초는 `RuntimeOnlyAwaitCaller`로 프레임에 분산돼 앱이 멈추지 않는다. 반면 **`VrmMotionSet.Load`는 `Assemble` 안에서 한 프레임에 전부 돈다 → 700ms 하드 히치.** 캐릭터 로드 ~2.1초 중 유일하게 블로킹하는 구간이다. 부팅 때는 시작 화면에 가려지지만 **설정창에서 캐릭터를 바꿀 때는 눈에 보이는 멈춤**이다.

**완화안(가치 순, 전부 미구현):**
1. **기존 즉시 로드를 프레임 분산** — 계약("이미 로드된 것 중 선택")을 로드 완료 후 그대로 유지하고, `.vrm`이 이미 하는 방식과 같다. 로드 중 무엇을 재생할지만 정하면 된다.
2. **에디터 타임 베이크** — 우리가 생성한 클립이므로 런타임 glTF 파싱은 순수 오버헤드다. 15ms/클립이 0에 수렴하고 계약도 그대로. 가장 큰 이득이나 배포물이 바뀐다.
3. 현재 감정 외 idle 풀 + react 지연 → ~430ms로 임계 아래지만 **이게 지연 로드라 폴백 계약 문제에 그대로 걸린다.**
4. 카탈로그 축소(46→35) → ~535ms, 여전히 초과. 변주 손실 대비 효과 없음.

**진단 줄을 버킷별 내역으로 확장했다.** 오타 난 폴더는 빈 버킷이 되고 증상은 "특정 감정·부위 모션이 안 나옴"뿐이라 추적이 어렵다. 0도 항상 출력한다.
```
VRMA 폴더 0·기본 idle 18(neutral 6/happy 4/sad 4/angry 4/loading 0)·기본 touch 19(head 4/body 4/arm 4/leg 3/general 4)·기본 react 9(neutral 0/happy 2/sad 2/angry 2/loading 3)·로드 724ms
```
이게 즉시 드러낸 두 사실(둘 다 의도): `idle/loading` 비어 있음(neutral로 폴백), `react/neutral` 비어 있음(평상 복귀엔 반응 없음).

---

## 완료 기준

- [ ] `CharacterPacks/DefaultVrma/` 아래 `.vrma` 개수 = `DefaultMotionCatalog.All.Count`
- [ ] 앱 진단 로그에 `기본 idle N·기본 touch N·기본 react N`이 기대치와 일치
- [ ] EditMode 테스트 전체 통과
- [ ] VRM 캐릭터에서 확인: 대기 모션이 반복 없이 다양하게 나온다 / 부위별로 다른 터치 반응이 나온다 / 좌우가 대칭으로 반응한다 / 감정이 바뀔 때 반응 모션이 한 번 나온다 / 모션이 없을 때도 숨 쉬는 게 보인다
- [ ] `VrmaTestGenerator.cs`와 `.meta`가 삭제됐다
- [ ] **git 명령을 한 번도 실행하지 않았다**
