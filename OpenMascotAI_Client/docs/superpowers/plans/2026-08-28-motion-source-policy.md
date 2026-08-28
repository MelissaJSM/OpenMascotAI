# 모션 출처 정책(드롭다운) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 캐릭터별 "모션 출처" 드롭다운(원작자 우선/프로그램 모션만/둘 다 섞기)을 매핑 창에 추가한다(2D·3D 공통).

**Architecture:** 매니페스트에 `motionSource` 문자열 + `MotionSourcePolicy` enum 접근자를 두고, 3D는 `VrmMotionSet.PickBucket`의 정책 오버로드(Builtin=매니페스트 목록 건너뜀, Mixed=합산 풀), 2D는 `Live2DAutoSet.IsOwnFile` 기반 목록 필터로 반영한다. UI는 기존 베이커 위젯(`AddDropdownRow`)과 매핑 컨트롤러의 표정 슬롯 드롭다운 바인딩 패턴을 재사용한다.

**Tech Stack:** Unity 6.3(6000.3.5f2), NUnit EditMode. 스펙: `docs/superpowers/specs/2026-08-28-motion-source-policy-design.md`

**검증 명령(공통):** 에디터가 닫혀 있어야 한다.
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client" -runTests -testPlatform EditMode -testFilter "<FILTER>" -testResults "<scratch>\r.xml" -logFile "<scratch>\r.log"
# exit 0 = 통과, 2 = 실패. 결과는 r.xml의 //test-case 파싱. 컴파일 실패는 로그에서 "error CS".
```

**파일 지도:**
- 생성: `Assets/Scripts/OpenMascotAI/Characters/MotionSourcePolicy.cs` (enum)
- 수정: `Assets/Scripts/OpenMascotAI/Characters/CharacterManifest.cs` (필드+접근자)
- 수정: `Assets/Scripts/OpenMascotAI/Characters/Vrm/Motion/VrmMotionSet.cs` (정책 픽)
- 수정: `Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DAutoSet.cs` (목록 필터)
- 수정: `Assets/Scripts/OpenMascotAI/Live2D/EmotialController.cs` (배선)
- 수정: `Assets/Scripts/OpenMascotAI/Editor/CharacterUiBaker.Widgets.cs` 또는 `CharacterUiBaker.Prefabs.cs` (드롭다운 행 — 실제 카드 구성 파일은 실행 시 확인)
- 수정: `Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` (바인딩·저장·안내)
- 수정: `Assets/Scenes/MainScene.unity` (베이커 재실행 산출)
- 테스트: `Assets/Tests/EditMode/Characters/MotionSourcePolicyTests.cs` (신규)

---

### Task 1: MotionSourcePolicy enum + 매니페스트 필드

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Characters/MotionSourcePolicy.cs`
- Modify: `Assets/Scripts/OpenMascotAI/Characters/CharacterManifest.cs`
- Create: `Assets/Tests/EditMode/Characters/MotionSourcePolicyTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성** — `MotionSourcePolicyTests.cs` 생성:

```csharp
using NUnit.Framework;
using OpenMascotAI.Characters;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>모션 출처 정책(스펙 2026-08-28 모션 출처) — 직렬화·보정·선택 규칙 계약.</summary>
    public class MotionSourcePolicyTests
    {
        [Test]
        public void Manifest_MotionSource_RoundTripsAndDefaultsToAuthor()
        {
            var m = CharacterManifest.FromJson("{\"schemaVersion\":2}");
            Assert.AreEqual(MotionSourcePolicy.Author, m.MotionSource, "미지정 = Author(기존 캐릭터 호환)");
            m.MotionSource = MotionSourcePolicy.Builtin;
            var again = CharacterManifest.FromJson(UnityEngine.JsonUtility.ToJson(m));
            Assert.AreEqual(MotionSourcePolicy.Builtin, again.MotionSource);
            // 알 수 없는 값은 Author로 보정
            var junk = CharacterManifest.FromJson("{\"schemaVersion\":2,\"motionSource\":\"banana\"}");
            Assert.AreEqual(MotionSourcePolicy.Author, junk.MotionSource);
        }
    }
}
```

- [ ] **Step 2: 실패 확인** — FILTER=`OpenMascotAI.Characters.Tests.MotionSourcePolicyTests`. 컴파일 실패(enum/속성 미정의) = RED.

- [ ] **Step 3: 구현**

`MotionSourcePolicy.cs` 생성:

```csharp
namespace OpenMascotAI.Characters
{
    /// <summary>캐릭터별 모션 출처 정책(스펙 2026-08-28 모션 출처 §1). 매니페스트 motionSource로 직렬화.
    /// Author = 원작자 우선(현행: 원작자 목록 있으면 그것, 없으면 내장 폴백), Builtin = 내장만, Mixed = 합산.</summary>
    public enum MotionSourcePolicy { Author, Builtin, Mixed }
}
```

`CharacterManifest.cs` — `type` 필드 근처에 필드 추가, `Kind` 속성 패턴(114-118행)을 그대로 따라 접근자 추가:

```csharp
        /// <summary>모션 출처 정책: "author"(기본)/"builtin"/"mixed". 비어 있거나 알 수 없으면 Author — 코드는 MotionSource로 읽는다.</summary>
        public string motionSource = "";
```

```csharp
        public MotionSourcePolicy MotionSource
        {
            get => string.Equals(motionSource, "builtin", StringComparison.OrdinalIgnoreCase) ? MotionSourcePolicy.Builtin
                 : string.Equals(motionSource, "mixed", StringComparison.OrdinalIgnoreCase) ? MotionSourcePolicy.Mixed
                 : MotionSourcePolicy.Author;
            set => motionSource = value == MotionSourcePolicy.Builtin ? "builtin" : value == MotionSourcePolicy.Mixed ? "mixed" : "author";
        }
```

`Normalize()`의 `if (type == null) type = "";` 옆에 `if (motionSource == null) motionSource = "";` 추가.

- [ ] **Step 4: 통과 확인** — 1/1 PASS.
- [ ] **Step 5: Commit** — `git add` 세 파일(+ 신규 `.cs.meta` 2개), 메시지 `feat(client): 매니페스트 모션 출처 정책 필드(author/builtin/mixed)` + 트레일러(`Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>` — 이후 커밋 동일).

---

### Task 2: VrmMotionSet 정책 픽 (3D)

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Characters/Vrm/Motion/VrmMotionSet.cs`
- Modify(테스트 추가): `MotionSourcePolicyTests.cs`

- [ ] **Step 1: 실패하는 테스트 추가** — SensitiveTouchTests의 `FakeClip`과 같은 패턴(파일 내 중복 정의):

```csharp
        sealed class FakeClip : OpenMascotAI.Characters.Vrm.Motion.IVrmMotionClip
        {
            public string Name { get; set; } = "";
            public float Length => 1f; public float FadeInTime => 0.5f; public float FadeOutTime => 0.5f;
        }

        [Test]
        public void PickBucket_Builtin_SkipsManifestList()
        {
            var set = new OpenMascotAI.Characters.Vrm.Motion.VrmMotionSet();
            var authorClip = new FakeClip { Name = "author.vrma" };
            var bucketClip = new FakeClip { Name = "bucket.vrma" };
            set.Clips["author.vrma"] = authorClip;
            var byBucket = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<OpenMascotAI.Characters.Vrm.Motion.IVrmMotionClip>>
            { ["body"] = new() { bucketClip } };
            // Author: 매니페스트 목록 우선
            var a = set.PickBucket(new[] { "author.vrma" }, byBucket, "body", "general", null, () => 0, null,
                                   OpenMascotAI.Characters.MotionSourcePolicy.Author, out var srcA);
            Assert.AreSame(authorClip, a); Assert.AreEqual(OpenMascotAI.Characters.Vrm.Motion.VrmMotionSet.SourceManifest, srcA);
            // Builtin: 목록 무시 → 버킷
            var b = set.PickBucket(new[] { "author.vrma" }, byBucket, "body", "general", null, () => 0, null,
                                   OpenMascotAI.Characters.MotionSourcePolicy.Builtin, out var srcB);
            Assert.AreSame(bucketClip, b); Assert.AreEqual("body", srcB);
        }

        [Test]
        public void PickBucket_Mixed_PoolsBothAndReportsSource()
        {
            var set = new OpenMascotAI.Characters.Vrm.Motion.VrmMotionSet();
            var authorClip = new FakeClip { Name = "author.vrma" };
            var bucketClip = new FakeClip { Name = "bucket.vrma" };
            set.Clips["author.vrma"] = authorClip;
            var byBucket = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<OpenMascotAI.Characters.Vrm.Motion.IVrmMotionClip>>
            { ["body"] = new() { bucketClip } };
            // randIndex 0 → 합산 풀의 첫 후보(매니페스트 쪽), 1 → 버킷 쪽. Pick의 나머지 연산 규약과 동일.
            var m0 = set.PickBucket(new[] { "author.vrma" }, byBucket, "body", "general", null, () => 0, null,
                                    OpenMascotAI.Characters.MotionSourcePolicy.Mixed, out var src0);
            var m1 = set.PickBucket(new[] { "author.vrma" }, byBucket, "body", "general", null, () => 1, null,
                                    OpenMascotAI.Characters.MotionSourcePolicy.Mixed, out var src1);
            Assert.AreSame(authorClip, m0); Assert.AreEqual(OpenMascotAI.Characters.Vrm.Motion.VrmMotionSet.SourceManifest, src0);
            Assert.AreSame(bucketClip, m1); Assert.AreEqual("body", src1);
            // 매니페스트 후보가 없으면 Mixed는 기존 체인과 동일
            var m2 = set.PickBucket(null, byBucket, "body", "general", null, () => 0, null,
                                    OpenMascotAI.Characters.MotionSourcePolicy.Mixed, out var src2);
            Assert.AreSame(bucketClip, m2); Assert.AreEqual("body", src2);
        }
```

- [ ] **Step 2: 실패 확인** — 컴파일 실패(정책 오버로드 미정의) = RED.

- [ ] **Step 3: 구현** — `VrmMotionSet.cs`의 기존 `PickBucket`(out source 버전) 위에 정책 오버로드 추가. 기존 시그니처 2종은 **변경 금지**(기존 호출부·테스트 호환) — 내부적으로 Author 정책 위임으로 재구성해도 되고 그대로 둬도 된다(중복 최소 쪽 선택):

```csharp
        /// <summary>정책 반영 픽(스펙 2026-08-28 모션 출처 §3): Author=기존 체인, Builtin=매니페스트 목록 건너뜀,
        /// Mixed=매니페스트 후보+요청 버킷 후보 합산(합산 픽이 매니페스트 클립이면 source=SourceManifest).
        /// Mixed에서 합산 풀이 비면 기존 체인(폴백 버킷→평탄)으로 계속 흘러간다.</summary>
        public IVrmMotionClip PickBucket(string[] files, Dictionary<string, List<IVrmMotionClip>> byBucket,
                                         string bucket, string fallbackBucket, List<IVrmMotionClip> flatDefaults,
                                         Func<int> randIndex, IVrmMotionClip exclude,
                                         OpenMascotAI.Characters.MotionSourcePolicy policy, out string source)
        {
            if (policy == OpenMascotAI.Characters.MotionSourcePolicy.Builtin)
                return PickBucket(null, byBucket, bucket, fallbackBucket, flatDefaults, randIndex, exclude, out source);
            if (policy == OpenMascotAI.Characters.MotionSourcePolicy.Mixed)
            {
                var manifest = new List<IVrmMotionClip>();
                if (files != null) foreach (var f in files) if (!string.IsNullOrEmpty(f) && Clips.TryGetValue(f, out var c)) manifest.Add(c);
                var pooled = new List<IVrmMotionClip>(manifest);
                if (byBucket != null && !string.IsNullOrEmpty(bucket) && byBucket.TryGetValue(bucket, out var bp)) pooled.AddRange(bp);
                if (pooled.Count > 0)
                {
                    var picked = Pick(null, pooled, randIndex, exclude);
                    if (picked != null) { source = manifest.Contains(picked) ? SourceManifest : bucket; return picked; }
                }
                // 합산 풀이 비었거나 못 골랐다 → 기존 체인(매니페스트 없이)으로 폴백
                return PickBucket(null, byBucket, bucket, fallbackBucket, flatDefaults, randIndex, exclude, out source);
            }
            return PickBucket(files, byBucket, bucket, fallbackBucket, flatDefaults, randIndex, exclude, out source);
        }
```

- [ ] **Step 4: 통과 확인** — MotionSourcePolicyTests 3/3 + FILTER `OpenMascotAI.Characters.Tests`로 기존 회귀 0 확인.
- [ ] **Step 5: Commit** — `feat(client): VrmMotionSet 정책 픽 — Builtin 건너뜀·Mixed 합산` + 트레일러.

---

### Task 3: Live2D 목록 필터

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DAutoSet.cs`
- Modify(테스트 추가): `MotionSourcePolicyTests.cs`

- [ ] **Step 1: 실패하는 테스트 추가**

```csharp
        [Test]
        public void Live2D_FilterBySource_KeepsOnlyGeneratedForBuiltin()
        {
            var files = new[] { "motion1.motion3.json", "oma_idle_sway.motion3.json" };
            var builtin = OpenMascotAI.Characters.AutoGen.Live2DAutoSet.FilterBySource(files, MotionSourcePolicy.Builtin);
            CollectionAssert.AreEqual(new[] { "oma_idle_sway.motion3.json" }, builtin);
            // Author/Mixed는 그대로(2D는 목록에 이미 생성물이 공존 — 스펙 §3의 문서화된 한계)
            CollectionAssert.AreEqual(files, OpenMascotAI.Characters.AutoGen.Live2DAutoSet.FilterBySource(files, MotionSourcePolicy.Author));
            CollectionAssert.AreEqual(files, OpenMascotAI.Characters.AutoGen.Live2DAutoSet.FilterBySource(files, MotionSourcePolicy.Mixed));
            Assert.IsNull(OpenMascotAI.Characters.AutoGen.Live2DAutoSet.FilterBySource(null, MotionSourcePolicy.Builtin));
        }
```

(참고: `Live2DAutoSet`의 실제 네임스페이스를 파일에서 확인해 using/전체 경로를 맞춰라 — 폴더 규약상 `OpenMascotAI.Characters.AutoGen`이다.)

- [ ] **Step 2: 실패 확인** — 컴파일 실패 = RED.

- [ ] **Step 3: 구현** — `Live2DAutoSet`에 추가(기존 `IsOwnFile` 재사용):

```csharp
        /// <summary>모션 출처 정책에 따른 목록 필터(스펙 2026-08-28 모션 출처 §3). Builtin = 자동 생성물(oma_*)만.
        /// Author/Mixed는 그대로 — 2D 목록엔 원작자·생성물이 이미 공존하므로 둘의 동작이 같다(문서화된 한계).</summary>
        public static string[] FilterBySource(string[] files, MotionSourcePolicy policy)
        {
            if (files == null || policy != MotionSourcePolicy.Builtin) return files;
            return files.Where(IsOwnFile).ToArray();
        }
```

- [ ] **Step 4: 통과 확인** — 4/4 PASS.
- [ ] **Step 5: Commit** — `feat(client): Live2D 모션 목록 정책 필터 — Builtin은 oma_*만` + 트레일러.

---

### Task 4: EmotialController 배선

**Files:** Modify: `Assets/Scripts/OpenMascotAI/Live2D/EmotialController.cs`

순수 규칙은 Task 1~3에서 테스트됨 — 여기는 배선만(컴파일 확인, PlayMode 실측 별도).

- [ ] **Step 1: 정책 조회 헬퍼 추가**

```csharp
        /// <summary>현재 캐릭터의 모션 출처 정책. 매니페스트 없음 = Author(현행 동작).</summary>
        OpenMascotAI.Characters.MotionSourcePolicy MotionPolicy
            => _character?.Manifest != null ? _character.Manifest.MotionSource : OpenMascotAI.Characters.MotionSourcePolicy.Author;
```

- [ ] **Step 2: VRM 픽 호출에 정책 전달**
  - `RandomIdleMotion`의 `set?.PickBucket(...)` 호출과 `PlayTouch`의 `set.PickBucket(...)` 호출에 `MotionPolicy` 인자를 추가(Task 2 오버로드, out vsource 앞).
  - `PlayTouch`의 민감 분기 조건 `sensitive && (group == null || group.motions == null || group.motions.Length == 0)`을
    `sensitive && (MotionPolicy == OpenMascotAI.Characters.MotionSourcePolicy.Builtin || group == null || group.motions == null || group.motions.Length == 0)`으로 확장
    — Builtin이면 매니페스트 그룹 모션이 있어도 단계 픽(내장)으로 간다(스펙 §3). Mixed/Author는 현행 유지.

- [ ] **Step 3: 2D 픽에 필터 적용** — `PlayTouch` 2D 분기와 `PlayMotion()`(전신 랜덤)·`RandomIdleMotion` 2D 경로의 `PickRandom(files)` 인자를 `PickRandom(OpenMascotAI.Characters.AutoGen.Live2DAutoSet.FilterBySource(files, MotionPolicy))`로 감싼다. Builtin + 후보 0이면 기존 "모션 없음" 폴백(절차 반응/무동작)이 그대로 동작한다 — 추가 분기 불필요.

- [ ] **Step 4: 컴파일 확인** — FILTER=`OpenMascotAI.Characters.Tests.MotionSourcePolicyTests`, exit 0·`error CS` 0.
- [ ] **Step 5: Commit** — `feat(client): 모션 출처 정책 배선 — 3D 픽·2D 필터·민감 분기` + 트레일러.

---

### Task 5: 매핑 창 드롭다운 UI

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Editor/CharacterUiBaker.Widgets.cs`(또는 카드 구성이 있는 파트 — Step 1에서 확인)
- Modify: `Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs`
- Modify: `Assets/Scenes/MainScene.unity` (베이커 산출)

- [ ] **Step 1: 기존 패턴 정찰(필수 선행)** — 다음을 읽고 정확한 삽입 지점을 정한다:
  - `CharacterUiBaker.Widgets.cs`의 `AddDropdownRow(card, templateDropdownRow, name, label, options, labelSize)` 사용례(표정 카드 `Expr_<slot>` 행 생성부)와 카드 생성 순서 — 매핑 창에서 표정 카드 위/아래 어디에 둘지 그 구조를 따른다.
  - `CharacterMappingController.cs`의 표정 슬롯 드롭다운 바인딩(31행 `_exprDd`, 79행 `_content.Find("ExpressionCard/Expr_" + slot)` 패턴)과 **매니페스트 저장 호출부**(표정 변경 시 어떤 메서드로 저장하는지) — 동일 경로 재사용.

- [ ] **Step 2: 베이커에 행 추가** — 정찰로 확인한 카드 구성부에 1행 추가(정확한 부모 카드는 Step 1 결과를 따르되, 이름은 고정):

```csharp
            AddDropdownRow(card, templateDropdownRow, "MotionSourceRow", "모션 출처",
                new[] { "원작자 우선(기본)", "프로그램 모션만", "둘 다 섞기" });
```

(옵션 순서는 `MotionSourcePolicy` enum 순서(Author=0/Builtin=1/Mixed=2)와 반드시 일치 — 드롭다운 value를 enum으로 캐스팅한다.)

- [ ] **Step 3: 컨트롤러 바인딩** — `CharacterMappingController`에 표정 드롭다운과 같은 패턴으로:
  - 열기/캐릭터 전환 시: `dd.SetValueWithoutNotify((int)manifest.MotionSource)`
  - `onValueChanged`: `manifest.MotionSource = (MotionSourcePolicy)value;` + 기존 표정 저장 경로와 동일한 저장 호출
  - Builtin 선택 && 2D && `!Live2DAutoSet.HasOwnFiles(<매니페스트 모션 목록 합집합>)` → 기존 안내 문구 영역(만들기 버튼 근처)에 "자동 생성 세트를 먼저 만드세요 — 만들기 버튼" 표시(기존 안내 표시 방식 재사용, 새 UI 요소 발명 금지)

- [ ] **Step 4: 베이커 재실행** — `CharacterUiBaker`의 메뉴/executeMethod 진입점을 파일에서 확인해 배치로 실행하고, 씬 diff에 `MotionSourceRow`가 생겼는지 확인:

```powershell
git diff --stat OpenMascotAI_Client/Assets/Scenes/MainScene.unity
```

- [ ] **Step 5: 컴파일 확인** — 임의 EditMode 필터 실행으로 전체 컴파일 exit 0.
- [ ] **Step 6: Commit** — 씬 포함, `feat(client): 매핑 창 모션 출처 드롭다운 + 2D 내장 세트 안내` + 트레일러.

---

### Task 6: 통합 검증

- [ ] **Step 1:** 전체 EditMode(필터 없음) — 기준선 동일(유일 실패 = `OrtUnityEnvTest.GetOrtLibPathExists`).
- [ ] **Step 2:** 배치 빌드(`-executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir <scratch>\build`) — exit 0, `error CS` 0.
- [ ] **Step 3:** PlayMode 실측(사용자) — 스펙 §6 체크리스트:
  1. 페코라(외부 대기 클립 재추가 후) Builtin → 기본 대기 46종 / Author 복귀 → 외부 클립
  2. Mixed → 둘 다 섞임(3D)
  3. Live2D: Builtin + 자동 생성 세트 있음 → oma_*만, 없음 → 안내 표시·기존 폴백
  4. 기존 캐릭터(미변경) 동작 변화 없음

---

## 자기 검토 결과

- 스펙 §1(3모드·기본 Author) → Task 1 / §2(직렬화) → Task 1 / §3 3D → Task 2·4, 2D → Task 3·4, 민감 픽 → Task 4 Step 2 / §4(UI) → Task 5 / §5(테스트) → 각 Step 1 / §6(실측) → Task 6.
- 타입 일관성: `MotionSourcePolicy`(Author/Builtin/Mixed)·`MotionSource` 속성·`PickBucket` 정책 오버로드·`FilterBySource`·`MotionPolicy` 헬퍼 — 정의 태스크와 사용 태스크 시그니처 일치 확인. 드롭다운 옵션 순서=enum 순서 명시.
- 미확정 지점은 Task 5 Step 1의 정찰로 해소하도록 명시(카드 배치·저장 호출부·베이커 진입점) — 코드가 아니라 기존 패턴 위치라 실행 시 확인이 맞다.
- 주의: `VrmMotionSet.Clips`가 public 딕셔너리라 테스트에서 직접 주입 가능(기존 `PickStaged` 테스트와 동일 접근) — 확인됨.
