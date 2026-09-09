# 모션 체크리스트 통일 구현 플랜 ("체크된 모션만 재생")

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 매핑 창의 "모션 출처" 드롭다운을 없애고, 대기·터치·반응·파츠 그룹 체크리스트 하나가 재생을 결정하게 한다. 3D 내장 세트는 끈 것만 매니페스트에 기록하고, 기존 캐릭터는 첫 로드에서 옛 정책을 체크 상태로 한 번 변환해 재생 집합이 바뀌지 않게 한다.

**Architecture:** 순수 로직(매니페스트 필드·변환 `MotionChecklistMigration`·내장 키 스캔·합집합 픽 `PickUnion`·목록 후보/프리셋 `CharacterUiModel`)은 `OpenMascotAI.Characters` asmdef에 두고 EditMode 테스트를 붙인다. 로더(2D `CharacterLoader`, 3D `VrmCharacterLoader`)가 변환을 실행·저장하고, `EmotialController`는 정책 분기 없이 합집합 픽만 부른다. 매핑 창은 베이커(`CharacterUiBaker`)로 카드를 교체·추가하고 컨트롤러가 행을 채운다.

**Tech Stack:** Unity 6000.3.5f2(C#, uGUI·TMP, JsonUtility), NUnit EditMode, 배치 컴파일/테스트/빌드/베이커. 작업 디렉터리 `OpenMascotAI_Client/`.

**스펙:** `docs/superpowers/specs/2026-09-09-motion-checklist-design.md`

**검증 공통 명령**(Unity 에디터가 프로젝트를 열고 있으면 실패. Bash 도구로, 동시에 하나만):
```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client
# 배치 컴파일
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath . -logFile build.log; grep -c "error CS" build.log
# EditMode(필터) — -quit 금지
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Characters.Tests.<클래스>" -testResults results.xml -logFile test.log; grep -c "error CS" test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1; grep -o '<test-case[^>]*result="Failed"[^>]*' results.xml | grep -o 'fullname="[^"]*"'
# EditMode 전체
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults results.xml -logFile test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1
# 캐릭터 UI 베이커(씬 재생성)
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath . -executeMethod OpenMascotAI.EditorTools.CharacterUiBaker.Bake -logFile bake.log; grep -c "error CS\|Exception" bake.log
# 플레이어 빌드
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath . -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir Builds -logFile playerbuild.log; grep -c "error CS" playerbuild.log
```
기준선(2026-09-09): EditMode 1604건 중 1603 통과(서드파티 `OrtUnityEnvTest.GetOrtLibPathExists` 1건 기존 실패). 커밋은 리포 루트에서.

**브랜치:** `git checkout -b feature/motion-checklist` (main에서).

**어휘(플랜 전체 공통):**
- 내장 키 = `CharacterPacks/DefaultVrma` 기준 상대 경로, `/` 구분, 예 `idle/happy/sway.vrma`, `touch/chest/s1_shrink_back.vrma`, 루트 직속 파일은 `touch/x.vrma`(폴백 버킷 general).
- 목록 종류 `MotionListKind { Idle, Touch, React, Group }`.
- 2D 자동 생성물 분류 `Live2DAutoSet.OwnFileList(file)` → `Idle`(`oma_idle_`) / `Touch`(`oma_touch_` 단계 토큰 없음) / `React`(`oma_react_`) / `Chest`(`_chest_` 단계 토큰) / `Lower`(`_lower_` 단계 토큰) / `None`.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| Modify `Characters/CharacterManifest.cs` | `builtinDisabled`, `CurrentSchemaVersion = 3`, `FromJson` 버전 키 없음 → 1, `NeedsChecklistMigration` |
| Modify `Characters/Vrm/Motion/DefaultVrmaScan.cs` | `Found.Key`, `ScanKeys(packRoot)` |
| Modify `Characters/Vrm/Motion/VrmMotionSet.cs` | `DefaultKeys`/`DefaultByKey`, `IsEnabled`, `PickUnion`, `PickSensitiveUnion`, 정책 오버로드 삭제 |
| Create `Characters/MotionChecklistMigration.cs` | 옛 정책 → 체크 상태 변환(순수) |
| Modify `Characters/AutoGen/Live2DAutoSet.cs` | `FilterBySource` 삭제, `OwnFileList` 추가 |
| Modify `Characters/Ui/CharacterUiModel.cs` | `MotionListKind`, `SourceOf`, `ListCandidates`, `BuiltinKeysFor`, `ApplyPreset` |
| Modify `Characters/CharacterLoader.cs` | 2D 변환 실행(`TopUpSensitiveClips` 앞) |
| Modify `Characters/Vrm/VrmCharacterLoader.cs` | 3D 변환 실행(모션 세트 로드 앞, `ScanKeys`) |
| Modify `Live2D/EmotialController.cs` | `MotionPolicy` 삭제, 2D 필터 삭제, 3D `PickUnion`/`PickSensitiveUnion`, 3D 반응 목록 참여 |
| Modify `Editor/CharacterUiBaker.cs` + `.SelfCheck.cs` | `MotionSourceCard` → `MotionPresetCard`(힌트+버튼 3), `ReactCard`/`ReactList`, 카드별 `EmptyHint` |
| Modify `GUI/CharacterUi/CharacterMappingController.cs` | 드롭다운·정책 상태·경고 삭제, 프리셋 버튼, 반응 목록, 배지·내장 토글, 빈 목록 경고 |
| Modify `Assets/Scenes/MainScene.unity` | 베이커 재실행 결과 |
| Delete `Assets/Tests/EditMode/Characters/MotionSourcePolicyTests.cs` → Create `MotionChecklistTests.cs` | 변환·합집합 픽·프리셋 테스트 |
| Modify tests: `Live2DAutoSetTests.cs`(FilterBySource 관련 삭제·OwnFileList), `CharacterUiModelTests.cs`, `CharacterManifestTests.cs`, `DefaultVrmaScanTests.cs` | |
| Modify `docs/superpowers/specs/2026-08-28-motion-source-policy-design.md` | 폐기 머리말 |

---

### Task 1: 매니페스트 — `builtinDisabled`·스키마 3·변환 필요 판정

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Characters/CharacterManifest.cs`
- Test: `Assets/Tests/EditMode/Characters/CharacterManifestTests.cs`

- [ ] **Step 1: 실패하는 테스트 추가** (클래스 끝)

```csharp
        [Test]
        public void Schema3_BuiltinDisabled_RoundTrips_AndNormalizes()
        {
            var m = new CharacterManifest { type = "Vrm", vrm = "a.vrm" };
            m.builtinDisabled = new[] { "touch\\chest\\s1_shrink_back.vrma", "idle/happy/sway.vrma", "", null };
            var back = CharacterManifest.FromJson(m.ToJson());
            Assert.AreEqual(CharacterManifest.CurrentSchemaVersion, back.schemaVersion);
            Assert.AreEqual(3, CharacterManifest.CurrentSchemaVersion);
            CollectionAssert.AreEqual(new[] { "touch/chest/s1_shrink_back.vrma", "idle/happy/sway.vrma" }, back.builtinDisabled);   // 정규화·빈 값 제거
            Assert.IsFalse(back.NeedsChecklistMigration);
        }

        [Test]
        public void NeedsChecklistMigration_WhenSchemaBelow3_OrKeyMissing()
        {
            var v2 = CharacterManifest.FromJson("{\"schemaVersion\":2,\"type\":\"Live2D\",\"model3\":\"a.model3.json\",\"motionSource\":\"author\"}");
            Assert.IsTrue(v2.NeedsChecklistMigration);
            var noKey = CharacterManifest.FromJson("{\"type\":\"Live2D\",\"model3\":\"a.model3.json\"}");   // 손으로 쓴 매니페스트
            Assert.AreEqual(1, noKey.schemaVersion);
            Assert.IsTrue(noKey.NeedsChecklistMigration);
            Assert.IsFalse(new CharacterManifest().NeedsChecklistMigration, "새 매니페스트(자동 매핑 결과)는 변환 대상이 아니다");
        }
```

- [ ] **Step 2: 실패 확인** — 필터 `OpenMascotAI.Characters.Tests.CharacterManifestTests` → `error CS` ≥ 1.

- [ ] **Step 3: 구현**

`CharacterManifest.cs`:
- `public const int CurrentSchemaVersion = 3;` 클래스 주석에 `schema 3: builtinDisabled + 모션 체크리스트(2026-09-09) — motionSource는 변환 입력으로만 읽는다` 추가.
- `motionSource` 필드 주석을 "schema 3부터 재생에 쓰지 않는다 — MotionChecklistMigration의 입력"으로 갱신.
- `reactMotions` 아래에 필드 추가:
```csharp
        /// <summary>3D 내장 세트(CharacterPacks/DefaultVrma) 중 <b>끈</b> 클립의 키(폴더 기준 상대 경로, '/' 구분) — 스펙 2026-09-09 모션 체크리스트 §3.
        /// 비어 있으면 전부 켜짐. 새 내장 클립은 자동으로 켜진다. 2D는 항상 빈 배열.</summary>
        public string[] builtinDisabled = new string[0];
```
- 프로퍼티 추가(`MotionSource` 아래):
```csharp
        /// <summary>옛 모션 출처 정책을 체크 상태로 옮겨야 하는가(schema &lt; 3). 변환은 로더가 MotionChecklistMigration으로 한다.</summary>
        public bool NeedsChecklistMigration => schemaVersion < 3;
```
- `FromJson`: `m.Normalize();` 앞에 `if (!HasKey(json, "schemaVersion")) m.schemaVersion = 1;   // 손으로 쓴 매니페스트 — 변환 대상` 추가.
- `Normalize()` 끝에 추가:
```csharp
            // builtinDisabled 정규화(스펙 §3): '/' 구분·빈 값 제거·중복 제거
            {
                var keys = new List<string>();
                foreach (var k in builtinDisabled ?? new string[0])
                {
                    if (string.IsNullOrWhiteSpace(k)) continue;
                    var n = CharacterPaths.NormalizeRelative(k);
                    if (!keys.Contains(n)) keys.Add(n);
                }
                builtinDisabled = keys.ToArray();
            }
```
(`Normalize`의 반환/구조를 읽고 같은 스타일로 넣는다.)

- [ ] **Step 4: 통과 확인** — 같은 필터 `failed="0"`. 기존 `VrmManifestTests`·`Live2DAutoSetTests`도 돌려 스키마 상수 변경에 깨진 게 없는지 확인(`schemaVersion` 리터럴 2를 기대하는 테스트가 있으면 `CurrentSchemaVersion` 참조로 바꾼다).

- [ ] **Step 5: 커밋** `feat(manifest): schema 3 — builtinDisabled(3D 내장 끔 목록)·NeedsChecklistMigration·버전 키 없으면 1 (스펙 모션 체크리스트 §3)`

---

### Task 2: 내장 키 — `DefaultVrmaScan.Found.Key`·`ScanKeys`·`VrmMotionSet.DefaultKeys`

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Characters/Vrm/Motion/DefaultVrmaScan.cs`
- Modify: `Assets/Scripts/OpenMascotAI/Characters/Vrm/Motion/VrmMotionSet.cs` (필드·`LoadBucketsRoutine`·`Dispose`)
- Modify: `Assets/Scripts/OpenMascotAI/Characters/CharacterPaths.cs` (`DefaultVrmaRoot(packRoot)`)
- Test: `Assets/Tests/EditMode/Characters/DefaultVrmaScanTests.cs`

- [ ] **Step 1: 실패하는 테스트 추가**

```csharp
        [Test]
        public void ScanKeys_ListsRelativeKeysUnderDefaultVrma_ForAllThreeFamilies()
        {
            var root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "oma_scan_" + System.Guid.NewGuid().ToString("N"));
            var dv = System.IO.Path.Combine(root, CharacterPaths.DefaultVrmaDirName);
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dv, "idle", "happy"));
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dv, "touch", "chest"));
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dv, "touch", "Unknown"));
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dv, "react", "sad"));
                System.IO.File.WriteAllText(System.IO.Path.Combine(dv, "idle", "happy", "sway.vrma"), "");
                System.IO.File.WriteAllText(System.IO.Path.Combine(dv, "touch", "chest", "s1_shrink_back.vrma"), "");
                System.IO.File.WriteAllText(System.IO.Path.Combine(dv, "touch", "root.vrma"), "");
                System.IO.File.WriteAllText(System.IO.Path.Combine(dv, "touch", "Unknown", "x.vrma"), "");
                System.IO.File.WriteAllText(System.IO.Path.Combine(dv, "react", "sad", "droop.vrma"), "");
                var keys = DefaultVrmaScan.ScanKeys(root, null);
                CollectionAssert.AreEquivalent(new[] { "idle/happy/sway.vrma", "touch/chest/s1_shrink_back.vrma", "touch/root.vrma", "react/sad/droop.vrma" }, keys);
                Assert.IsTrue(keys.All(k => k == CharacterPaths.NormalizeRelative(k)));
            }
            finally { System.IO.Directory.Delete(root, true); }
        }

        [Test]
        public void Scan_FoundCarriesKey_RelativeToDefaultVrmaRoot()
        {
            var root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "oma_scan_" + System.Guid.NewGuid().ToString("N"));
            var dv = System.IO.Path.Combine(root, CharacterPaths.DefaultVrmaDirName);
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dv, "idle", "sad"));
                System.IO.File.WriteAllText(System.IO.Path.Combine(dv, "idle", "sad", "a.vrma"), "");
                var found = DefaultVrmaScan.Scan(CharacterPaths.DefaultVrmaIdleDir(root), DefaultVrmaScan.Moods, "neutral", null, CharacterPaths.DefaultVrmaRoot(root));
                Assert.AreEqual(1, found.Count);
                Assert.AreEqual("idle/sad/a.vrma", found[0].Key);
                Assert.AreEqual("sad", found[0].Bucket);
            }
            finally { System.IO.Directory.Delete(root, true); }
        }
```
(파일 상단에 `using System.Linq;`가 없으면 추가.)

- [ ] **Step 2: 실패 확인** — 필터 `DefaultVrmaScanTests` → `error CS` ≥ 1.

- [ ] **Step 3: 구현**

`CharacterPaths.cs`(`DefaultVrmaIdleDir` 위):
```csharp
        public static string DefaultVrmaRoot(string packRoot) => Path.Combine(packRoot, DefaultVrmaDirName);
```
`DefaultVrmaScan.cs`:
- `Found`에 `public readonly string Key;` 추가, 생성자 `Found(string bucket, string path, string key)`.
- `Scan` 시그니처를 `Scan(string dir, string[] buckets, string fallbackBucket, List<string> diagnostics, string keyRoot = null)`로 확장. `keyRoot`가 null이면 `Key = ""`; 아니면 `Key = KeyOf(keyRoot, f)`.
```csharp
        /// <summary>내장 키(스펙 모션 체크리스트 §3): DefaultVrma 폴더 기준 상대 경로, '/' 구분.</summary>
        public static string KeyOf(string defaultVrmaRoot, string absPath)
        {
            var root = Path.GetFullPath(defaultVrmaRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(absPath);
            var rel = full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full.Substring(root.Length) : Path.GetFileName(full);
            return CharacterPaths.NormalizeRelative(rel);
        }

        /// <summary>내장 세트 키 전체(idle·touch·react) — 클립을 열지 않는다(변환·프리셋·UI 후보용).</summary>
        public static List<string> ScanKeys(string packRoot, List<string> diagnostics)
        {
            var root = CharacterPaths.DefaultVrmaRoot(packRoot);
            var keys = new List<string>();
            foreach (var f in Scan(CharacterPaths.DefaultVrmaIdleDir(packRoot), Moods, "neutral", diagnostics, root)) keys.Add(f.Key);
            foreach (var f in Scan(CharacterPaths.DefaultVrmaTouchDir(packRoot), Parts, "general", diagnostics, root)) keys.Add(f.Key);
            foreach (var f in Scan(CharacterPaths.DefaultVrmaReactDir(packRoot), Moods, "neutral", diagnostics, root)) keys.Add(f.Key);
            return keys;
        }
```
`VrmMotionSet.cs`:
- 필드 추가:
```csharp
        /// <summary>내장 클립 → 키(스펙 모션 체크리스트 §3-1). 매니페스트 builtinDisabled와 대조한다.</summary>
        public readonly Dictionary<IVrmMotionClip, string> DefaultKeys = new Dictionary<IVrmMotionClip, string>();
        public readonly Dictionary<string, IVrmMotionClip> DefaultByKey = new Dictionary<string, IVrmMotionClip>(StringComparer.Ordinal);
```
- `LoadBucketsRoutine`: `DefaultVrmaScan.Scan(dir, buckets, fallbackBucket, diagnostics)` 호출에 `keyRoot` 인자를 넘겨야 한다. `LoadBucketsRoutine`에 `string keyRoot` 파라미터를 추가하고 `LoadRoutine`의 3개 스텝에서 `CharacterPaths.DefaultVrmaRoot(packRoot)`를 넘긴다. 클립 로드 성공 직후 `DefaultKeys[clip] = f.Key; DefaultByKey[f.Key] = clip;`.
- `Dispose`에 `DefaultKeys.Clear(); DefaultByKey.Clear();`.
- 헬퍼:
```csharp
        /// <summary>내장 클립이 켜져 있는가(builtinDisabled에 키가 없음). 매니페스트 클립(키 없음)은 항상 true.</summary>
        public bool IsEnabled(IVrmMotionClip clip, string[] builtinDisabled)
            => clip != null && (!DefaultKeys.TryGetValue(clip, out var key) || builtinDisabled == null || Array.IndexOf(builtinDisabled, key) < 0);
```

- [ ] **Step 4: 통과 확인** — `DefaultVrmaScanTests` + `SensitiveTouchTests`(내장 세트 로드 테스트가 있으면) `failed="0"`, 배치 컴파일 0.

- [ ] **Step 5: 커밋** `feat(vrm): 내장 클립 키(DefaultVrma 상대 경로)·ScanKeys·VrmMotionSet.DefaultKeys/IsEnabled (스펙 §3-1)`

---

### Task 3: `MotionChecklistMigration` — 옛 정책 → 체크 상태(순수)

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Characters/MotionChecklistMigration.cs`
- Modify: `Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DAutoSet.cs` (`OwnFileList` 추가)
- Test: `Assets/Tests/EditMode/Characters/MotionChecklistTests.cs` (신규)

- [ ] **Step 1: 실패하는 테스트 작성** (`MotionChecklistTests.cs` 신규, namespace `OpenMascotAI.Characters.Tests`, usings `System.Linq`, `NUnit.Framework`, `OpenMascotAI.Characters.AutoGen`, `OpenMascotAI.Characters.Vrm`)

```csharp
    public class MotionChecklistTests
    {
        static readonly string[] Keys =
        {
            "idle/neutral/breath.vrma", "idle/happy/sway.vrma",
            "touch/head/pat.vrma", "touch/body/poke.vrma", "touch/general/wave.vrma", "touch/chest/s0_cover_flinch.vrma", "touch/lower/s0_hands_guard.vrma",
            "react/happy/jump.vrma",
        };

        static CharacterManifest Live2D(string policy, string[] idle = null, string[] touch = null, string[] react = null, string[] chest = null)
        {
            var m = new CharacterManifest { type = "Live2D", model3 = "a.model3.json", motionSource = policy, schemaVersion = 2 };
            m.idleMotions = idle ?? new string[0]; m.touchMotions = touch ?? new string[0]; m.reactMotions = react ?? new string[0];
            m.EnsureSensitiveGroups();
            if (chest != null) m.partGroups.First(g => g.name == VrmBoneGroups.Chest).motions = chest;
            return m;
        }

        static CharacterManifest Vrm(string policy, string[] idle = null, string[] touch = null, string[] head = null, string[] chest = null)
        {
            var m = new CharacterManifest { type = "Vrm", vrm = "a.vrm", motionSource = policy, schemaVersion = 2 };
            m.idleMotions = idle ?? new string[0]; m.touchMotions = touch ?? new string[0];
            m.partGroups = VrmBoneGroups.All.Select(t => new PartGroup { name = t, bones = new[] { t }, motions = new string[0] }).ToArray();
            if (head != null) m.partGroups.First(g => g.name == VrmBoneGroups.Head).motions = head;
            if (chest != null) m.partGroups.First(g => g.name == VrmBoneGroups.Chest).motions = chest;
            return m;
        }

        // ── 2D ──
        [Test]
        public void Migrate2D_Author_DropsOwnFilesOnlyWhereAuthorExists()
        {
            var m = Live2D("author", idle: new[] { "m1.motion3.json", "oma_idle_breath.motion3.json" }, touch: new[] { "oma_touch_shy.motion3.json" },
                           react: new[] { "oma_react_happy.motion3.json" }, chest: new[] { "oma_touch_chest_s0_flinch.motion3.json" });
            var summary = MotionChecklistMigration.Apply(m, new string[0]);
            CollectionAssert.AreEqual(new[] { "m1.motion3.json" }, m.idleMotions);                       // 원작자 있음 → oma_ 제거
            CollectionAssert.AreEqual(new[] { "oma_touch_shy.motion3.json" }, m.touchMotions);          // 원작자 없음 → 그대로(폴백이 재생하던 것)
            CollectionAssert.AreEqual(new[] { "oma_react_happy.motion3.json" }, m.reactMotions);
            CollectionAssert.AreEqual(new[] { "oma_touch_chest_s0_flinch.motion3.json" }, m.partGroups.First(g => g.name == VrmBoneGroups.Chest).motions);
            Assert.AreEqual(3, m.schemaVersion); Assert.AreEqual(0, m.builtinDisabled.Length);
            StringAssert.Contains("author", summary);
        }

        [Test]
        public void Migrate2D_Builtin_DropsAuthorFiles()
        {
            var m = Live2D("builtin", idle: new[] { "m1.motion3.json", "oma_idle_breath.motion3.json" }, chest: new[] { "artist/chest.motion3.json", "oma_touch_chest_s0_flinch.motion3.json" });
            MotionChecklistMigration.Apply(m, new string[0]);
            CollectionAssert.AreEqual(new[] { "oma_idle_breath.motion3.json" }, m.idleMotions);
            CollectionAssert.AreEqual(new[] { "oma_touch_chest_s0_flinch.motion3.json" }, m.partGroups.First(g => g.name == VrmBoneGroups.Chest).motions);
        }

        [Test]
        public void Migrate2D_Mixed_LeavesListsAlone()
        {
            var m = Live2D("mixed", idle: new[] { "m1.motion3.json", "oma_idle_breath.motion3.json" });
            MotionChecklistMigration.Apply(m, new string[0]);
            CollectionAssert.AreEqual(new[] { "m1.motion3.json", "oma_idle_breath.motion3.json" }, m.idleMotions);
            Assert.AreEqual(3, m.schemaVersion);
        }

        // ── 3D ──
        [Test]
        public void MigrateVrm_Author_DisablesIdleBuiltins_OnlyWhenAuthorIdleExists()
        {
            var m = Vrm("author", idle: new[] { "my_idle.vrma" });
            MotionChecklistMigration.Apply(m, Keys);
            CollectionAssert.AreEquivalent(new[] { "idle/neutral/breath.vrma", "idle/happy/sway.vrma" }, m.builtinDisabled);
            var none = Vrm("author");
            MotionChecklistMigration.Apply(none, Keys);
            Assert.AreEqual(0, none.builtinDisabled.Length);
        }

        [Test]
        public void MigrateVrm_Author_TouchRule_PreservesOldChain()
        {
            // touchMotions에 원작자 → chest/lower를 뺀 touch/* 전부 끔(옛 체인: 매니페스트 목록이 버킷보다 먼저). 민감은 그룹 기준.
            var m = Vrm("author", touch: new[] { "my_touch.vrma" });
            MotionChecklistMigration.Apply(m, Keys);
            CollectionAssert.AreEquivalent(new[] { "touch/head/pat.vrma", "touch/body/poke.vrma", "touch/general/wave.vrma" }, m.builtinDisabled);
            // Head 그룹에만 원작자 → touch/head/*만 끔
            var head = Vrm("author", head: new[] { "head_only.vrma" });
            MotionChecklistMigration.Apply(head, Keys);
            CollectionAssert.AreEquivalent(new[] { "touch/head/pat.vrma" }, head.builtinDisabled);
            // Chest 그룹에 원작자 → touch/chest/*만 끔
            var chest = Vrm("author", chest: new[] { "chest_custom.vrma" });
            MotionChecklistMigration.Apply(chest, Keys);
            CollectionAssert.AreEquivalent(new[] { "touch/chest/s0_cover_flinch.vrma" }, chest.builtinDisabled);
        }

        [Test]
        public void MigrateVrm_Builtin_ClearsAuthorLists_AndKeepsBuiltinsOn()
        {
            var m = Vrm("builtin", idle: new[] { "my_idle.vrma" }, touch: new[] { "my_touch.vrma" }, head: new[] { "h.vrma" });
            MotionChecklistMigration.Apply(m, Keys);
            Assert.AreEqual(0, m.idleMotions.Length); Assert.AreEqual(0, m.touchMotions.Length);
            Assert.AreEqual(0, m.partGroups.First(g => g.name == VrmBoneGroups.Head).motions.Length);
            Assert.AreEqual(0, m.builtinDisabled.Length);
        }

        [Test]
        public void MigrateVrm_ReactUntouched_AndIdempotent()
        {
            var m = Vrm("author", idle: new[] { "my_idle.vrma" });
            m.reactMotions = new[] { "r.vrma" };
            MotionChecklistMigration.Apply(m, Keys);
            CollectionAssert.AreEqual(new[] { "r.vrma" }, m.reactMotions);
            Assert.IsFalse(m.builtinDisabled.Any(k => k.StartsWith("react/")));
            var snapshot = m.ToJson();
            Assert.AreEqual("", MotionChecklistMigration.Apply(m, Keys), "schema 3이면 아무 것도 안 하고 빈 요약");
            Assert.AreEqual(snapshot, m.ToJson());
        }

        [Test]
        public void OwnFileList_ClassifiesGeneratedNames()
        {
            Assert.AreEqual(Live2DAutoSet.OwnList.Idle, Live2DAutoSet.OwnFileList("live2d/oma_idle_happy_sway.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.OwnList.Touch, Live2DAutoSet.OwnFileList("oma_touch_shy.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.OwnList.React, Live2DAutoSet.OwnFileList("oma_react_loading.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.OwnList.Chest, Live2DAutoSet.OwnFileList("oma_touch_chest_s1_shrink_shake.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.OwnList.Lower, Live2DAutoSet.OwnFileList("oma_touch_lower_s2_stomp_angry.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.OwnList.None, Live2DAutoSet.OwnFileList("artist/poke.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.OwnList.None, Live2DAutoSet.OwnFileList(null));
        }
    }
```

- [ ] **Step 2: 실패 확인** — 필터 `MotionChecklistTests` → `error CS` ≥ 1.

- [ ] **Step 3: `Live2DAutoSet.OwnFileList`** (`IsOwnFile` 아래)
```csharp
        public enum OwnList { None, Idle, Touch, React, Chest, Lower }

        /// <summary>자동 생성물 파일명 규약으로 "어느 목록에 속하는가"를 판정(스펙 모션 체크리스트 어휘). oma_가 아니면 None.
        /// 단계 토큰(_sN_) 파일은 부위 그룹(Chest/Lower) 전용이라 Touch가 아니다.</summary>
        public static OwnList OwnFileList(string relPath)
        {
            if (!IsOwnFile(relPath)) return OwnList.None;
            var n = CharacterPaths.NormalizeRelative(relPath);
            var name = n.Substring(n.LastIndexOf('/') + 1).ToLowerInvariant();
            bool staged = Vrm.Motion.DefaultVrmaScan.StageOfName(name) >= 0;
            if (staged) return name.Contains("_chest_") ? OwnList.Chest : name.Contains("_lower_") ? OwnList.Lower : OwnList.None;
            if (name.StartsWith("oma_idle_")) return OwnList.Idle;
            if (name.StartsWith("oma_touch_")) return OwnList.Touch;
            if (name.StartsWith("oma_react_")) return OwnList.React;
            return OwnList.None;
        }
```

- [ ] **Step 4: `MotionChecklistMigration.cs`**
```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using OpenMascotAI.Characters.AutoGen;
using OpenMascotAI.Characters.Vrm;

namespace OpenMascotAI.Characters
{
    /// <summary>
    /// 옛 모션 출처 정책(author/builtin/mixed, 스펙 2026-08-28)을 체크 상태로 한 번 변환한다(스펙 2026-09-09 모션 체크리스트 §3-2).
    /// 원칙: 변환 전후 재생 집합이 같아야 한다. 순수·멱등(schema 3이면 아무 것도 안 한다). 저장은 호출자(로더) 몫.
    /// </summary>
    public static class MotionChecklistMigration
    {
        /// <summary>builtinKeys = 3D 내장 세트 키 전체(DefaultVrmaScan.ScanKeys), 2D면 빈 목록. 반환 = 진단용 요약(변환 없으면 "").</summary>
        public static string Apply(CharacterManifest m, IReadOnlyCollection<string> builtinKeys)
        {
            if (m == null || !m.NeedsChecklistMigration) return "";
            var policy = m.MotionSource;
            int idle = 0, touch = 0, react = 0, groups = 0, disabled = 0;
            var vrm = m.Kind == CharacterKind.Vrm;
            Func<string, bool> isAuthor = f => vrm ? true : !Live2DAutoSet.IsOwnFile(f);

            string[] Narrow(string[] list, ref int counter, bool keepAuthor)
            {
                if (list == null || list.Length == 0) return list ?? new string[0];
                bool hasAuthor = list.Any(isAuthor);
                string[] kept;
                if (policy == MotionSourcePolicy.Author) kept = hasAuthor ? list.Where(isAuthor).ToArray() : list;
                else if (policy == MotionSourcePolicy.Builtin) kept = list.Where(f => !isAuthor(f)).ToArray();
                else kept = list;
                counter += list.Length - kept.Length;
                return kept;
            }

            m.idleMotions = Narrow(m.idleMotions, ref idle, true);
            m.touchMotions = Narrow(m.touchMotions, ref touch, true);
            if (!vrm) m.reactMotions = Narrow(m.reactMotions, ref react, true);   // 3D 반응 목록은 옛 정책이 안 쓰던 곳 — 건드리지 않는다
            foreach (var g in m.partGroups ?? new PartGroup[0]) if (g != null) g.motions = Narrow(g.motions, ref groups, true);

            if (vrm && policy == MotionSourcePolicy.Author && builtinKeys != null)
            {
                // 위 Narrow는 3D author에선 목록을 바꾸지 않는다(전부 원작자). 여기서 옛 체인 "매니페스트 목록 → 버킷"을 내장 끄기로 보존한다.
                var off = new HashSet<string>(m.builtinDisabled ?? new string[0], StringComparer.Ordinal);
                bool idleAuthor = m.idleMotions.Length > 0, touchAuthor = m.touchMotions.Length > 0;
                bool GroupHas(string token) => (m.partGroups ?? new PartGroup[0]).Any(g => g != null && g.name == token && g.motions != null && g.motions.Length > 0);
                foreach (var key in builtinKeys)
                {
                    if (key.StartsWith("idle/", StringComparison.Ordinal)) { if (idleAuthor) off.Add(key); continue; }
                    if (!key.StartsWith("touch/", StringComparison.Ordinal)) continue;   // react/* 는 끄지 않는다
                    var part = TouchPartOfKey(key);
                    bool disable;
                    if (part == VrmBoneGroups.TouchChest) disable = GroupHas(VrmBoneGroups.Chest);
                    else if (part == VrmBoneGroups.TouchLower) disable = GroupHas(VrmBoneGroups.LowerBody);
                    else disable = touchAuthor || (m.partGroups ?? new PartGroup[0]).Any(g => g != null && VrmBoneGroups.TouchFolderOf(g.name) == part && g.motions != null && g.motions.Length > 0);
                    if (disable) off.Add(key);
                }
                disabled = off.Count - (m.builtinDisabled?.Length ?? 0);
                m.builtinDisabled = off.ToArray();
            }

            m.schemaVersion = CharacterManifest.CurrentSchemaVersion;
            return $"모션 출처({m.motionSource}) → 체크리스트로 변환(대기 {idle}·터치 {touch}·반응 {react}·그룹 {groups}·내장 끔 {disabled})";
        }

        /// <summary>"touch/&lt;part&gt;/x.vrma" → part, 루트 직속 "touch/x.vrma" → general.</summary>
        public static string TouchPartOfKey(string key)
        {
            var parts = key.Split('/');
            return parts.Length >= 3 ? parts[1] : VrmBoneGroups.TouchGeneral;
        }
    }
}
```
(`VrmBoneGroups.TouchChest`/`TouchLower` 상수 이름은 파일에서 확인해 맞춘다 — `IsSensitiveFolder`가 쓰는 이름.)

- [ ] **Step 5: 통과 확인** — `MotionChecklistTests` `failed="0"`.

- [ ] **Step 6: 커밋** `feat(manifest): MotionChecklistMigration — 옛 모션 출처 정책을 체크 상태로 변환(재생 집합 보존), Live2DAutoSet.OwnFileList (스펙 §3-2)`

---

### Task 4: `VrmMotionSet.PickUnion`·`PickSensitiveUnion`, 정책 오버로드 삭제

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Characters/Vrm/Motion/VrmMotionSet.cs`
- Delete: `Assets/Tests/EditMode/Characters/MotionSourcePolicyTests.cs` (+ .meta) — 첫 테스트 `Manifest_MotionSource_RoundTripsAndDefaultsToAuthor`는 `CharacterManifestTests`로 옮긴다(프로퍼티는 남으므로).
- Test: `MotionChecklistTests.cs`에 추가

- [ ] **Step 1: 테스트 추가** (`MotionChecklistTests` 안, `FakeClip`은 옛 파일에서 복사)

```csharp
        sealed class FakeClip : Vrm.Motion.IVrmMotionClip
        {
            public string Name { get; set; } = "";
            public float Length => 1f; public float FadeInTime => 0.5f; public float FadeOutTime => 0.5f;
        }

        static Vrm.Motion.VrmMotionSet SetWith(out FakeClip author, out FakeClip bucketA, out FakeClip bucketB, out FakeClip fallback)
        {
            var set = new Vrm.Motion.VrmMotionSet();
            author = new FakeClip { Name = "author.vrma" }; set.Clips["author.vrma"] = author;
            bucketA = new FakeClip { Name = "a.vrma" }; bucketB = new FakeClip { Name = "b.vrma" }; fallback = new FakeClip { Name = "g.vrma" };
            set.DefaultTouchByPart["body"] = new System.Collections.Generic.List<Vrm.Motion.IVrmMotionClip> { bucketA, bucketB };
            set.DefaultTouchByPart["general"] = new System.Collections.Generic.List<Vrm.Motion.IVrmMotionClip> { fallback };
            set.DefaultKeys[bucketA] = "touch/body/a.vrma"; set.DefaultKeys[bucketB] = "touch/body/b.vrma"; set.DefaultKeys[fallback] = "touch/general/g.vrma";
            return set;
        }

        [Test]
        public void PickUnion_PoolsManifestAndEnabledBucket_ReportsSource()
        {
            var set = SetWith(out var author, out var a, out var b, out _);
            var none = new string[0];
            var p0 = set.PickUnion(new[] { "author.vrma" }, set.DefaultTouchByPart, "body", "general", null, none, () => 0, null, out var s0);
            var p1 = set.PickUnion(new[] { "author.vrma" }, set.DefaultTouchByPart, "body", "general", null, none, () => 1, null, out var s1);
            var p2 = set.PickUnion(new[] { "author.vrma" }, set.DefaultTouchByPart, "body", "general", null, none, () => 2, null, out var s2);
            Assert.AreSame(author, p0); Assert.AreEqual(Vrm.Motion.VrmMotionSet.SourceManifest, s0);
            Assert.AreSame(a, p1); Assert.AreEqual("body", s1);
            Assert.AreSame(b, p2); Assert.AreEqual("body", s2);
        }

        [Test]
        public void PickUnion_RespectsBuiltinDisabled_AndFallsBack()
        {
            var set = SetWith(out _, out var a, out var b, out var fallback);
            var offA = new[] { "touch/body/a.vrma" };
            for (int r = 0; r < 4; r++) Assert.AreSame(b, set.PickUnion(null, set.DefaultTouchByPart, "body", "general", null, offA, () => r, null, out _));
            var offBoth = new[] { "touch/body/a.vrma", "touch/body/b.vrma" };
            Assert.AreSame(fallback, set.PickUnion(null, set.DefaultTouchByPart, "body", "general", null, offBoth, () => 0, null, out var src));
            Assert.AreEqual("general", src);
            var offAll = new[] { "touch/body/a.vrma", "touch/body/b.vrma", "touch/general/g.vrma" };
            Assert.IsNull(set.PickUnion(null, set.DefaultTouchByPart, "body", "general", null, offAll, () => 0, null, out var srcNull));
            Assert.IsNull(srcNull);
        }

        [Test]
        public void PickSensitiveUnion_MixesStagedBuiltinsWithGroupClips_ThenCommon()
        {
            var set = new Vrm.Motion.VrmMotionSet();
            var s1 = new FakeClip { Name = "s1_shrink_back.vrma" }; var s2 = new FakeClip { Name = "s2_swat_angry.vrma" }; var common = new FakeClip { Name = "poke.vrma" };
            var mine = new FakeClip { Name = "mine.vrma" }; set.Clips["mine.vrma"] = mine;
            set.DefaultTouchByPart["chest"] = new System.Collections.Generic.List<Vrm.Motion.IVrmMotionClip> { s1, s2, common };
            set.DefaultKeys[s1] = "touch/chest/s1_shrink_back.vrma"; set.DefaultKeys[s2] = "touch/chest/s2_swat_angry.vrma"; set.DefaultKeys[common] = "touch/chest/poke.vrma";
            var none = new string[0];
            // 단계 1: {s1, mine} 풀
            var picks = new System.Collections.Generic.HashSet<Vrm.Motion.IVrmMotionClip>();
            for (int r = 0; r < 6; r++) picks.Add(set.PickSensitiveUnion(new[] { "mine.vrma" }, "chest", 1, none, () => r, null));
            CollectionAssert.AreEquivalent(new Vrm.Motion.IVrmMotionClip[] { s1, mine }, picks.ToList());
            // 단계 0: 단계 내장 없음, 그룹 클립 있음 → mine만
            Assert.AreSame(mine, set.PickSensitiveUnion(new[] { "mine.vrma" }, "chest", 0, none, () => 3, null));
            // 단계 0, 그룹 없음 → common
            Assert.AreSame(common, set.PickSensitiveUnion(null, "chest", 0, none, () => 0, null));
            // 전부 꺼짐 → null
            Assert.IsNull(set.PickSensitiveUnion(null, "chest", 1, new[] { "touch/chest/s1_shrink_back.vrma", "touch/chest/poke.vrma" }, () => 0, null));
        }
```

- [ ] **Step 2: 실패 확인** — `MotionChecklistTests` → `error CS` ≥ 1.

- [ ] **Step 3: 구현** (`VrmMotionSet.cs`)

정책 오버로드(`PickBucket(..., MotionSourcePolicy policy, out string source)`)와 그 주석을 **삭제**. 아래를 추가:
```csharp
        /// <summary>
        /// 합집합 픽(스펙 2026-09-09 모션 체크리스트 §4-2): 목록의 로드된 클립 ∪ 요청 버킷의 켜진 내장 클립을 한 풀로 섞는다.
        /// 풀이 비면 폴백 버킷의 켜진 내장 → 평탄 목록의 켜진 내장. 전부 비면 null. source = 매니페스트 클립이면 SourceManifest,
        /// 아니면 고른 버킷 이름(미러링 판정 규약은 PickBucket과 같다).
        /// </summary>
        public IVrmMotionClip PickUnion(string[] files, Dictionary<string, List<IVrmMotionClip>> byBucket, string bucket, string fallbackBucket,
                                        List<IVrmMotionClip> flatDefaults, string[] builtinDisabled, Func<int> randIndex, IVrmMotionClip exclude, out string source)
        {
            var manifest = new List<IVrmMotionClip>();
            if (files != null) foreach (var f in files) if (!string.IsNullOrEmpty(f) && Clips.TryGetValue(f, out var c)) manifest.Add(c);
            var pool = new List<IVrmMotionClip>(manifest);
            if (byBucket != null && !string.IsNullOrEmpty(bucket) && byBucket.TryGetValue(bucket, out var bp)) AddEnabled(pool, bp, builtinDisabled);
            if (pool.Count > 0)
            {
                var picked = Pick(null, pool, randIndex, exclude);
                if (picked != null) { source = manifest.Contains(picked) ? SourceManifest : bucket; return picked; }
            }
            if (byBucket != null && !string.IsNullOrEmpty(fallbackBucket) && byBucket.TryGetValue(fallbackBucket, out var fb))
            {
                var fp = new List<IVrmMotionClip>(); AddEnabled(fp, fb, builtinDisabled);
                var picked = Pick(null, fp, randIndex, exclude);
                if (picked != null) { source = fallbackBucket; return picked; }
            }
            if (flatDefaults != null)
            {
                var flat = new List<IVrmMotionClip>(); AddEnabled(flat, flatDefaults, builtinDisabled);
                var picked = Pick(null, flat, randIndex, exclude);
                if (picked != null) { source = SourceFlat; return picked; }
            }
            source = null; return null;
        }

        /// <summary>민감 부위 합집합 픽(스펙 §4-2): 해당 단계의 켜진 내장 ∪ 그룹 목록의 체크 클립 → 비면 단계 없는 켜진 내장(common) → null.</summary>
        public IVrmMotionClip PickSensitiveUnion(string[] groupFiles, string folder, int stage, string[] builtinDisabled, Func<int> randIndex, IVrmMotionClip exclude)
        {
            var pool = new List<IVrmMotionClip>();
            if (groupFiles != null) foreach (var f in groupFiles) if (!string.IsNullOrEmpty(f) && Clips.TryGetValue(f, out var c)) pool.Add(c);
            var common = new List<IVrmMotionClip>();
            if (DefaultTouchByPart.TryGetValue(folder, out var bucket))
                foreach (var c in bucket)
                {
                    if (!IsEnabled(c, builtinDisabled)) continue;
                    int s = DefaultVrmaScan.StageOfName(c.Name);
                    if (s == stage) pool.Add(c); else if (s < 0) common.Add(c);
                }
            var picked = Pick(null, pool, randIndex, exclude);
            return picked ?? Pick(null, common, randIndex, exclude);
        }

        void AddEnabled(List<IVrmMotionClip> into, List<IVrmMotionClip> from, string[] builtinDisabled)
        { foreach (var c in from) if (IsEnabled(c, builtinDisabled)) into.Add(c); }
```
(`Pick(null, emptyList, …)`은 null을 돌려준다 — 기존 구현 확인.) `PickStaged`는 남겨 둔다(다른 호출부가 없으면 삭제해도 좋다 — grep으로 확인).

- [ ] **Step 4: 옛 테스트 정리** — `MotionSourcePolicyTests.cs`의 `Manifest_MotionSource_RoundTripsAndDefaultsToAuthor`를 `CharacterManifestTests.cs`로 옮기고 파일과 `.meta`를 `git rm`. `Live2DAutoSetTests.cs`의 `FilterBySource` 언급 테스트(`Live2D_FilterBySource_MatchesPolicyDisplayContract`는 옛 파일에 있음; `Live2DAutoSetTests.cs:474` 주변 주석)는 Task 5에서 정리.

- [ ] **Step 5: 컴파일은 아직 깨진다**(EmotialController가 정책 오버로드를 부름) — 이 태스크에서 EmotialController의 호출 3곳을 **임시로** 새 API로 바꾼다(Task 7이 최종 정리):
  - 대기(~line 323): `set.PickUnion(_character.Manifest?.idleMotions, set.DefaultIdleByMood, _moodBucket, "neutral", set.DefaultIdle, _character.Manifest?.builtinDisabled, Rand, _lastIdleClip, out _)`.
  - 터치(~line 232-239): 민감이면 `vclip = set.PickSensitiveUnion(group?.motions, folder, stage, m?.builtinDisabled, Rand, _lastTouchClip); vsource = folder;` 아니면 `vclip = set.PickUnion(group != null ? group.motions : m?.touchMotions, set.DefaultTouchByPart, folder, VrmBoneGroups.TouchGeneral, set.DefaultTouch, m?.builtinDisabled, Rand, _lastTouchClip, out vsource);`.
  - `MotionPolicy` 프로퍼티와 `FilterBySource` 호출은 Task 5·7에서.
  배치 컴파일 0, `MotionChecklistTests`·`SensitiveTouchTests` 통과.

- [ ] **Step 6: 커밋** `feat(vrm): VrmMotionSet.PickUnion/PickSensitiveUnion(체크 파일 ∪ 켜진 내장) — 정책 오버로드 삭제, EmotialController 3D 픽 교체 (스펙 §4-2)`

---

### Task 5: 2D — `FilterBySource` 삭제, `CharacterUiModel` 후보·출처·프리셋(순수)

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DAutoSet.cs` (`FilterBySource` 삭제)
- Modify: `Assets/Scripts/OpenMascotAI/Characters/Ui/CharacterUiModel.cs`
- Modify: `Assets/Scripts/OpenMascotAI/Live2D/EmotialController.cs` (`FilterBySource` 호출 4곳 → 목록 그대로, `MotionPolicy` 프로퍼티 삭제)
- Modify: `Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` (`MotionSourceCandidates`의 `FilterBySource` 호출만 임시로 목록 그대로 — Task 9에서 전면 개편)
- Test: `Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs`, `Live2DAutoSetTests.cs`

- [ ] **Step 1: 테스트 추가** (`CharacterUiModelTests` 끝)

```csharp
        static readonly string[] Folder2D =
        {
            "m1.motion3.json", "artist/react_pose.motion3.json", "oma_idle_breath.motion3.json", "oma_touch_shy.motion3.json",
            "oma_react_happy.motion3.json", "oma_touch_chest_s0_flinch.motion3.json", "oma_touch_lower_s1_crouch_shy.motion3.json", "face.exp3.json",
        };
        static readonly string[] Keys3D = { "idle/neutral/breath.vrma", "touch/head/pat.vrma", "touch/chest/s0_cover_flinch.vrma", "touch/lower/s0_hands_guard.vrma", "touch/general/wave.vrma", "react/happy/jump.vrma" };

        [Test]
        public void SourceOf_ClassifiesRows()
        {
            Assert.AreEqual(CharacterUiModel.MotionSource.Builtin, CharacterUiModel.SourceOf("idle/neutral/breath.vrma", isBuiltin: true));
            Assert.AreEqual(CharacterUiModel.MotionSource.Program, CharacterUiModel.SourceOf("live2d/oma_idle_breath.motion3.json", isBuiltin: false));
            Assert.AreEqual(CharacterUiModel.MotionSource.Author, CharacterUiModel.SourceOf("m1.motion3.json", isBuiltin: false));
            Assert.AreEqual("[내장]", CharacterUiModel.SourceBadge(CharacterUiModel.MotionSource.Builtin));
            Assert.AreEqual("[프로그램]", CharacterUiModel.SourceBadge(CharacterUiModel.MotionSource.Program));
            Assert.AreEqual("[원작자]", CharacterUiModel.SourceBadge(CharacterUiModel.MotionSource.Author));
        }

        [Test]
        public void ListCandidates2D_ExcludesStageTokens_FromIdleTouchReact_AndRoutesReactByName()
        {
            CollectionAssert.AreEqual(new[] { "m1.motion3.json", "artist/react_pose.motion3.json", "oma_idle_breath.motion3.json" },
                CharacterUiModel.ListCandidates(CharacterUiModel.MotionListKind.Idle, Folder2D, isVrm: false, groupName: null));
            CollectionAssert.AreEqual(new[] { "m1.motion3.json", "artist/react_pose.motion3.json", "oma_touch_shy.motion3.json" },
                CharacterUiModel.ListCandidates(CharacterUiModel.MotionListKind.Touch, Folder2D, isVrm: false, groupName: null));
            CollectionAssert.AreEqual(new[] { "artist/react_pose.motion3.json", "oma_react_happy.motion3.json" },
                CharacterUiModel.ListCandidates(CharacterUiModel.MotionListKind.React, Folder2D, isVrm: false, groupName: null));
            CollectionAssert.AreEqual(new[] { "m1.motion3.json", "artist/react_pose.motion3.json", "oma_touch_chest_s0_flinch.motion3.json" },
                CharacterUiModel.ListCandidates(CharacterUiModel.MotionListKind.Group, Folder2D, isVrm: false, groupName: "Chest"));
            CollectionAssert.AreEqual(new[] { "m1.motion3.json", "artist/react_pose.motion3.json" },
                CharacterUiModel.ListCandidates(CharacterUiModel.MotionListKind.Group, Folder2D, isVrm: false, groupName: "Head"));
        }

        [Test]
        public void BuiltinKeysFor_SplitsFamilies_AndSensitiveGroups()
        {
            CollectionAssert.AreEqual(new[] { "idle/neutral/breath.vrma" }, CharacterUiModel.BuiltinKeysFor(CharacterUiModel.MotionListKind.Idle, Keys3D, null));
            CollectionAssert.AreEqual(new[] { "touch/head/pat.vrma", "touch/general/wave.vrma" }, CharacterUiModel.BuiltinKeysFor(CharacterUiModel.MotionListKind.Touch, Keys3D, null));
            CollectionAssert.AreEqual(new[] { "react/happy/jump.vrma" }, CharacterUiModel.BuiltinKeysFor(CharacterUiModel.MotionListKind.React, Keys3D, null));
            CollectionAssert.AreEqual(new[] { "touch/chest/s0_cover_flinch.vrma" }, CharacterUiModel.BuiltinKeysFor(CharacterUiModel.MotionListKind.Group, Keys3D, "Chest"));
            CollectionAssert.AreEqual(new[] { "touch/lower/s0_hands_guard.vrma" }, CharacterUiModel.BuiltinKeysFor(CharacterUiModel.MotionListKind.Group, Keys3D, "LowerBody"));
            Assert.AreEqual(0, CharacterUiModel.BuiltinKeysFor(CharacterUiModel.MotionListKind.Group, Keys3D, "Head").Count);
        }

        static CharacterManifest M2D()
        {
            var m = new CharacterManifest { type = "Live2D", model3 = "a.model3.json", idleMotions = new[] { "m1.motion3.json", "oma_idle_breath.motion3.json" }, touchMotions = new[] { "m1.motion3.json" } };
            m.EnsureSensitiveGroups(); return m;
        }

        [Test]
        public void ApplyPreset2D_AuthorFirst_Program_All()
        {
            var a = M2D(); CharacterUiModel.ApplyPreset(a, Folder2D, new string[0], CharacterUiModel.Preset.AuthorFirst);
            CollectionAssert.AreEqual(new[] { "m1.motion3.json" }, a.idleMotions);                 // 원작자 있음 → oma_ 제거
            CollectionAssert.AreEqual(new[] { "m1.motion3.json" }, a.touchMotions);
            var p = M2D(); CharacterUiModel.ApplyPreset(p, Folder2D, new string[0], CharacterUiModel.Preset.Program);
            CollectionAssert.AreEqual(new[] { "oma_idle_breath.motion3.json" }, p.idleMotions);   // 원작자 제거 + 폴더 oma_idle 전부
            CollectionAssert.AreEqual(new[] { "oma_touch_shy.motion3.json" }, p.touchMotions);
            CollectionAssert.AreEqual(new[] { "oma_react_happy.motion3.json" }, p.reactMotions);
            CollectionAssert.AreEqual(new[] { "oma_touch_chest_s0_flinch.motion3.json" }, p.partGroups.First(g => g.name == "Chest").motions);
            var all = M2D(); CharacterUiModel.ApplyPreset(all, Folder2D, new string[0], CharacterUiModel.Preset.All);
            CollectionAssert.AreEquivalent(new[] { "m1.motion3.json", "oma_idle_breath.motion3.json" }, all.idleMotions);   // 원작자 유지 + oma_ 전부
            CollectionAssert.AreEquivalent(new[] { "m1.motion3.json", "oma_touch_shy.motion3.json" }, all.touchMotions);
            CollectionAssert.AreEqual(new[] { "oma_touch_lower_s1_crouch_shy.motion3.json" }, all.partGroups.First(g => g.name == "LowerBody").motions);
        }

        [Test]
        public void ApplyPreset3D_TogglesBuiltinsByRule_AndProgramClearsAuthor()
        {
            var m = new CharacterManifest { type = "Vrm", vrm = "a.vrm", idleMotions = new[] { "my_idle.vrma" }, builtinDisabled = new[] { "react/happy/jump.vrma" } };
            m.partGroups = OpenMascotAI.Characters.Vrm.VrmBoneGroups.All.Select(t => new PartGroup { name = t, bones = new[] { t }, motions = new string[0] }).ToArray();
            CharacterUiModel.ApplyPreset(m, new[] { "my_idle.vrma" }, Keys3D, CharacterUiModel.Preset.AuthorFirst);
            CollectionAssert.AreEquivalent(new[] { "idle/neutral/breath.vrma" }, m.builtinDisabled);   // 처음부터 다시 계산(react 켜짐)
            CollectionAssert.AreEqual(new[] { "my_idle.vrma" }, m.idleMotions);
            CharacterUiModel.ApplyPreset(m, new[] { "my_idle.vrma" }, Keys3D, CharacterUiModel.Preset.Program);
            Assert.AreEqual(0, m.idleMotions.Length); Assert.AreEqual(0, m.builtinDisabled.Length);
            m.builtinDisabled = new[] { "touch/head/pat.vrma" };
            CharacterUiModel.ApplyPreset(m, new[] { "my_idle.vrma" }, Keys3D, CharacterUiModel.Preset.All);
            Assert.AreEqual(0, m.builtinDisabled.Length);
        }
```
`Live2DAutoSetTests.cs`: `FilterBySource`를 부르는 테스트가 있으면 삭제(옛 파일 `MotionSourcePolicyTests`에 있던 `Live2D_FilterBySource_MatchesPolicyDisplayContract`는 Task 4에서 파일째 삭제됨). `FilterIdleByMood` 테스트의 주석에서 "FilterBySource 다음" 문구를 "목록 그대로에" 로 고친다.

- [ ] **Step 2: 실패 확인** — `CharacterUiModelTests` → `error CS` ≥ 1.

- [ ] **Step 3: `CharacterUiModel` 구현** (클래스 안에 추가)
```csharp
        // ── 모션 체크리스트(스펙 2026-09-09) ──
        public enum MotionListKind { Idle, Touch, React, Group }
        public enum MotionSource { Author, Program, Builtin }
        public enum Preset { AuthorFirst, Program, All }

        public static MotionSource SourceOf(string file, bool isBuiltin)
            => isBuiltin ? MotionSource.Builtin : AutoGen.Live2DAutoSet.IsOwnFile(file) ? MotionSource.Program : MotionSource.Author;

        public static string SourceBadge(MotionSource s)
            => s == MotionSource.Builtin ? "[내장]" : s == MotionSource.Program ? "[프로그램]" : "[원작자]";

        /// <summary>목록 종류별 폴더 후보(스펙 §5-2): 2D는 .motion3.json 중 단계 토큰 파일을 대기/터치/반응에서 빼고(민감 그룹 행에만),
        /// 반응은 이름에 "react"가 든 파일만. 3D는 .vrma 전부(반응도 전부 — 원작자가 고른다). 정렬은 Filter()의 Ordinal.</summary>
        public static List<string> ListCandidates(MotionListKind kind, IEnumerable<string> folderFiles, bool isVrm, string groupName)
        {
            var all = isVrm ? VrmaFiles(folderFiles) : MotionFiles(folderFiles);
            if (isVrm) return all;
            bool Staged(string f) => Vrm.Motion.DefaultVrmaScan.StageOfName(f) >= 0;
            switch (kind)
            {
                case MotionListKind.React: return all.Where(f => !Staged(f) && f.IndexOf("react", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                case MotionListKind.Group:
                    var own = groupName == Vrm.VrmBoneGroups.Chest ? AutoGen.Live2DAutoSet.OwnList.Chest
                            : groupName == Vrm.VrmBoneGroups.LowerBody ? AutoGen.Live2DAutoSet.OwnList.Lower : AutoGen.Live2DAutoSet.OwnList.None;
                    return all.Where(f => !Staged(f) || AutoGen.Live2DAutoSet.OwnFileList(f) == own).ToList();
                default: return all.Where(f => !Staged(f)).ToList();
            }
        }

        /// <summary>목록 종류별 3D 내장 키(스펙 §5-2): 대기 idle/*, 터치 touch/* 중 chest·lower 제외, 반응 react/*, 민감 그룹은 자기 부위만.</summary>
        public static List<string> BuiltinKeysFor(MotionListKind kind, IEnumerable<string> builtinKeys, string groupName)
        {
            var keys = (builtinKeys ?? Array.Empty<string>()).Where(k => !string.IsNullOrEmpty(k)).OrderBy(k => k, StringComparer.Ordinal);
            switch (kind)
            {
                case MotionListKind.Idle: return keys.Where(k => k.StartsWith("idle/", StringComparison.Ordinal)).ToList();
                case MotionListKind.React: return keys.Where(k => k.StartsWith("react/", StringComparison.Ordinal)).ToList();
                case MotionListKind.Touch:
                    return keys.Where(k => k.StartsWith("touch/", StringComparison.Ordinal) && !Vrm.VrmBoneGroups.IsSensitiveFolder(MotionChecklistMigration.TouchPartOfKey(k))).ToList();
                default:
                    var folder = Vrm.VrmBoneGroups.TouchFolderOf(groupName);
                    if (!Vrm.VrmBoneGroups.IsSensitiveFolder(folder)) return new List<string>();
                    return keys.Where(k => k.StartsWith("touch/" + folder + "/", StringComparison.Ordinal)).ToList();
            }
        }

        /// <summary>일괄 선택(스펙 §5-3). 원작자 파일 연결은 AuthorFirst/All에서 건드리지 않는다(자동 배정이 정한 것). Program은 원작자를 뺀다.</summary>
        public static void ApplyPreset(CharacterManifest m, IEnumerable<string> folderFiles, IReadOnlyCollection<string> builtinKeys, Preset preset)
        {
            if (m == null) return;
            bool vrm = m.Kind == CharacterKind.Vrm;
            var files = folderFiles?.ToList() ?? new List<string>();
            string[] Own(MotionListKind kind, string groupName) => vrm ? Array.Empty<string>()
                : ListCandidates(kind, files, false, groupName).Where(AutoGen.Live2DAutoSet.IsOwnFile).ToArray();
            string[] Merge(string[] list, MotionListKind kind, string groupName)
            {
                var author = (list ?? Array.Empty<string>()).Where(f => !AutoGen.Live2DAutoSet.IsOwnFile(f)).ToArray();
                var own = Own(kind, groupName);
                switch (preset)
                {
                    case Preset.AuthorFirst: return author.Length > 0 ? author : (list ?? Array.Empty<string>());
                    case Preset.Program: return own;
                    default: return author.Concat(own.Where(o => !Contains(author, o))).ToArray();
                }
            }
            m.idleMotions = Merge(m.idleMotions, MotionListKind.Idle, null);
            m.touchMotions = Merge(m.touchMotions, MotionListKind.Touch, null);
            m.reactMotions = Merge(m.reactMotions, MotionListKind.React, null);
            foreach (var g in m.partGroups ?? Array.Empty<PartGroup>()) if (g != null) g.motions = Merge(g.motions, MotionListKind.Group, g.name);
            if (!vrm) { m.builtinDisabled = Array.Empty<string>(); return; }
            if (preset == Preset.AuthorFirst)
            {
                // §3-2의 3D author 규칙을 처음부터 다시 계산 — 변환기와 같은 코드를 쓴다
                m.builtinDisabled = Array.Empty<string>();
                var probe = new CharacterManifest { type = "Vrm", motionSource = "author", schemaVersion = 2, idleMotions = m.idleMotions, touchMotions = m.touchMotions, reactMotions = m.reactMotions, partGroups = m.partGroups };
                MotionChecklistMigration.Apply(probe, builtinKeys);
                m.builtinDisabled = probe.builtinDisabled;
            }
            else m.builtinDisabled = Array.Empty<string>();
        }
```
(3D `Program`은 `Merge`의 `own`이 빈 배열 → 목록이 비워진다 = 원작자 제거. `probe`는 `partGroups` 배열을 공유하지만 3D author 변환은 목록을 바꾸지 않으므로 안전.)

- [ ] **Step 4: `Live2DAutoSet.FilterBySource` 삭제**, `EmotialController`에서:
  - `MotionPolicy` 프로퍼티(line ~46) 삭제.
  - line ~105: `PlayMotion(PickRandom(_character?.Manifest?.touchMotions));`
  - line ~247: `var files = group != null ? group.motions : null;`
  - line ~331: `var idleFiles = OpenMascotAI.Characters.AutoGen.Live2DAutoSet.FilterIdleByMood(_character?.Manifest?.idleMotions, _moodBucket);`
  - line ~413: `var reactFiles = _character.Manifest?.reactMotions;`
  `CharacterMappingController.MotionSourceCandidates`의 2D 분기: `return (CharacterUiModel.MotionFiles(_files), false);` 로 임시 교체(Task 9에서 전면 개편). 3D 분기의 `MotionSourcePolicy` switch는 임시로 `return (authorFiles, true);`.

- [ ] **Step 5: 통과 확인** — 배치 컴파일 0; `CharacterUiModelTests`·`Live2DAutoSetTests`·`MotionChecklistTests` `failed="0"`.

- [ ] **Step 6: 커밋** `feat(live2d): FilterBySource 삭제·2D 목록 그대로 재생, CharacterUiModel 후보/출처 배지/프리셋 (스펙 §4-1·§5-2·§5-3)`

---

### Task 6: 로더 — 변환 실행·저장·진단 (2D/3D)

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.cs` (`LoadSteps`, `TopUpSensitiveClips` 앞)
- Modify: `Assets/Scripts/OpenMascotAI/Characters/Vrm/VrmCharacterLoader.cs` (`LoadAsync`, `Assemble` 뒤·`RebuildMotionSet` 앞)
- Create: `Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.Checklist.cs` (공용 헬퍼)

- [ ] **Step 1: 공용 헬퍼** (`CharacterLoader.Checklist.cs`, `public static partial class CharacterLoader`)
```csharp
        /// <summary>옛 모션 출처 정책을 체크 상태로 변환하고 저장(스펙 2026-09-09 모션 체크리스트 §3-2). 2D는 빈 키, 3D는 DefaultVrmaScan.ScanKeys.
        /// 저장 실패는 진단에만 — 다음 로드에 다시 변환(멱등).</summary>
        public static void MigrateMotionChecklist(CharacterManifest m, string characterDir, IReadOnlyCollection<string> builtinKeys, List<string> diag)
        {
            if (m == null || !m.NeedsChecklistMigration) return;
            var summary = MotionChecklistMigration.Apply(m, builtinKeys);
            if (string.IsNullOrEmpty(summary)) return;
            bool saved = m.Save(characterDir);
            diag?.Add(summary + (saved ? "" : " — ⚠ 매니페스트 저장 실패(다음 실행에 다시 변환)"));
        }
```
- 2D `LoadSteps`: `var roleMap = ResolveRoleMap(...)` 앞에 `MigrateMotionChecklist(manifest, dir, new string[0], loaded.Diagnostics);`.
- 3D `VrmCharacterLoader.LoadAsync`: `Assemble(c, vrm, ctx)` 성공 직후, 모션 세트 로드(`RebuildMotionSet`/`Routine`) 앞에:
```csharp
            CharacterLoader.MigrateMotionChecklist(m, entry.Dir, Vrm.Motion.DefaultVrmaScan.ScanKeys(CharacterPaths.PackRootDefault(), c.Diagnostics), c.Diagnostics);
```
(`VrmCharacterLoader`의 네임스페이스에서 `CharacterLoader`·`DefaultVrmaScan`·`CharacterPaths` 참조가 되는지 확인해 using을 맞춘다.)

- [ ] **Step 2: 컴파일 + 회귀** — 배치 컴파일 0, `-testFilter "OpenMascotAI.Characters.Tests.*"` 전부 통과.

- [ ] **Step 3: 커밋** `feat(loader): 로드 시 모션 체크리스트 변환 실행·저장·진단(2D 빈 키, 3D ScanKeys) (스펙 §3)`

---

### Task 7: `EmotialController` 정리 — 3D 반응 목록 참여, 잔여 정책 참조 제거

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Live2D/EmotialController.cs`

- [ ] **Step 1: 3D 반응** — `UpdateLive2DExpression` 안 VRM 분기(~line 385):
```csharp
                    var set = _character.VrmMotions;
                    var rclip = set?.PickUnion(_character.Manifest?.reactMotions, set.DefaultReactByMood, mood, null, null,
                                               _character.Manifest?.builtinDisabled, Rand, null, out _);
                    if (rclip != null)
                    {
                        bool loop = mood == "loading";
                        _character.VrmDriver.PlayMotion(rclip, VrmMotionPriority.Normal, loop, VariedSpeed(), VariedAmplitude());
                        if (loop) { _loadingLoopClip = rclip; _loadingReviveAt = 0f; }
                    }
```
(기존 `DefaultReactByMood.TryGetValue(mood, out var pool) && pool.Count > 0` 블록을 대체. loading 되살리기(`_loadingReviveAt`, line ~193)의 `DefaultReactByMood["loading"]` 직접 참조도 `PickUnion(..., "loading", ...)`으로 바꾼다.)
- [ ] **Step 2: 잔여 확인** — `grep -n "MotionPolicy\|MotionSourcePolicy\|FilterBySource" Assets/Scripts/OpenMascotAI/Live2D/EmotialController.cs` → 0건. 주석 중 "정책"을 언급하는 줄을 갱신(2026-09-09 체크리스트).
- [ ] **Step 3: 컴파일 0 + `SensitiveTouchTests`·`MotionChecklistTests` 통과. 커밋** `feat(emotial): 3D 반응 목록도 합집합 픽(체크 파일 ∪ 켜진 내장), 정책 참조 제거 (스펙 §4-2)`

---

### Task 8: 베이커 — 일괄 선택 카드·반응 카드·빈 목록 힌트

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Editor/CharacterUiBaker.cs` (~lines 200-210)
- Modify: `Assets/Scripts/OpenMascotAI/Editor/CharacterUiBaker.SelfCheck.cs` (경로 목록)
- Modify: `Assets/Scenes/MainScene.unity` (베이커 실행 결과)

- [ ] **Step 1: 카드 교체**
```csharp
            // 모션 일괄 선택(스펙 2026-09-09 모션 체크리스트 §5-1) — 옛 MotionSourceCard 자리. 정책이 아니라 체크 상태를 한 번에 바꾸는 버튼.
            var presetCard = MakeHeightDriven(CloneCard(sizeCard, bodyContent, "MotionPresetCard", "모션 일괄 선택"));
            AddHintRow(presetCard, "PresetHint", "체크된 모션만 재생됩니다. 아래 버튼은 대기·터치·반응·파츠 그룹의 체크 상태를 한 번에 바꿉니다.");
            AddButtonRow(presetCard, "PresetActions", 0f, true, ("PresetAuthor", "원작자 우선"), ("PresetProgram", "프로그램만"), ("PresetAll", "전부"));
            var idleCard = MakeHeightDriven(CloneCard(sizeCard, bodyContent, "IdleCard", "대기 모션")); AddHintRow(idleCard, "EmptyHint", ""); AddListContainer(idleCard, "IdleList");
            var touchCard = MakeHeightDriven(CloneCard(sizeCard, bodyContent, "TouchCard", "터치 모션")); AddHintRow(touchCard, "EmptyHint", ""); AddListContainer(touchCard, "TouchList");
            var reactCard = MakeHeightDriven(CloneCard(sizeCard, bodyContent, "ReactCard", "반응 모션")); AddHintRow(reactCard, "EmptyHint", ""); AddListContainer(reactCard, "ReactList");
```
(옛 `motionSourceCard`/`AddDropdownRow("MotionSourceRow"…)` 두 줄 삭제. `EmptyHint` 행은 컨트롤러가 `SetActive`로 켜고 끈다 — 기본은 꺼짐: 베이커에서 `card.Find("EmptyHint").gameObject.SetActive(false)`.)
- SelfCheck 경로 목록: `MotionSourceCard/MotionSourceRow` → `MotionPresetCard/PresetActions/PresetAuthor`, `MotionPresetCard/PresetActions/PresetAll`, `ReactCard/ReactList`, `IdleCard/EmptyHint` 추가.
- 폰트: `AddHintRow`는 `HintFontSize`(UiTheme 토큰) — `SceneFontScaleTests`가 통과하는지 확인.

- [ ] **Step 2: 베이커 실행** (컨트롤러가 아직 옛 경로를 찾아도 실행 자체는 된다)
```bash
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath . -executeMethod OpenMascotAI.EditorTools.CharacterUiBaker.Bake -logFile bake.log; grep -c "error CS\|Exception" bake.log; git -C .. status --short | head
```
Expected: 0, `MainScene.unity` 변경. `-testFilter "OpenMascotAI.*SceneFontScale*"`(정확한 클래스명은 grep) 통과.

- [ ] **Step 3: 커밋** `feat(ui): 캐릭터 매핑 창 — 모션 일괄 선택 카드(힌트+버튼 3)·반응 모션 카드·빈 목록 힌트 베이크 (스펙 §5-1)`

---

### Task 9: 매핑 컨트롤러 — 드롭다운·경고 삭제, 프리셋 버튼, 반응 목록, 배지·내장 토글, 빈 목록 경고

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs`

- [ ] **Step 1: 삭제** — `_motionSourceDd`, `OnMotionSource`, `_needsBuiltinMotionSetup`, `_authorFallbackActive`, `BuiltinMotionSetupHint`, `AuthorFallbackHint`, `MotionSourceCandidates`, `MotionUnion`(다른 사용처가 없으면). `RefreshActionLabels`의 힌트 조합에서 두 경고 제거. `VrmModeHint` 문구를 스펙 §5-4로 갱신.

- [ ] **Step 2: 배선** (`_wired` 블록)
```csharp
                _content.Find("MotionPresetCard/PresetActions/PresetAuthor")?.GetComponent<Button>()?.onClick.AddListener(() => OnPreset(CharacterUiModel.Preset.AuthorFirst));
                _content.Find("MotionPresetCard/PresetActions/PresetProgram")?.GetComponent<Button>()?.onClick.AddListener(() => OnPreset(CharacterUiModel.Preset.Program));
                _content.Find("MotionPresetCard/PresetActions/PresetAll")?.GetComponent<Button>()?.onClick.AddListener(() => OnPreset(CharacterUiModel.Preset.All));
```
`_reactList = _content.Find("ReactCard/ReactList");` 필드 추가. `_emptyHints`: `IdleCard/EmptyHint`, `TouchCard/EmptyHint`, `ReactCard/EmptyHint`의 `TMP_Text`(각 `Find("Text")`).

- [ ] **Step 3: 내장 키·행 채우기**
```csharp
        List<string> BuiltinKeys() => C != null && C.Kind == CharacterKind.Vrm && C.VrmMotions != null ? C.VrmMotions.DefaultByKey.Keys.ToList() : new List<string>();

        void OnPreset(CharacterUiModel.Preset preset)
        {
            if (M == null) return;
            CharacterUiModel.ApplyPreset(M, _files, BuiltinKeys(), preset);
            SaveAndRebuildMotions();
            Populate();
        }

        /// <summary>목록 하나를 채운다(스펙 §5-2): 폴더 후보(원작자→프로그램 순, 배지) + 3D면 그 목록 계열의 내장 행(토글 가능, builtinDisabled 기록).
        /// 체크 0개면 카드의 EmptyHint를 켠다.</summary>
        void FillChecklist(Transform list, TMP_Text emptyHint, CharacterUiModel.MotionListKind kind, string groupName,
                           Func<string[]> get, Action<string[]> set)
        {
            if (list == null) return;
            bool vrm = M.Kind == CharacterKind.Vrm;
            var candidates = CharacterUiModel.ListCandidates(kind, _files, vrm, groupName)
                .OrderBy(f => CharacterUiModel.SourceOf(f, false)).ThenBy(f => f, StringComparer.Ordinal).ToList();
            FillMotionList(list, candidates, get(), (file, on) => { set(CharacterUiModel.ToggleInList(get(), file, on)); SaveAndRebuildMotions(); });
            int checkedCount = get()?.Count(f => CharacterUiModel.Contains(candidates.ToArray(), f)) ?? 0;
            if (vrm)
            {
                foreach (var key in CharacterUiModel.BuiltinKeysFor(kind, BuiltinKeys(), groupName))
                {
                    bool on = Array.IndexOf(M.builtinDisabled ?? new string[0], key) < 0;
                    if (on) checkedCount++;
                    var k = key;
                    AddBuiltinRow(list, key, on, o => { M.builtinDisabled = CharacterUiModel.ToggleInList(M.builtinDisabled, k, !o); SaveManifest(); RefreshEmptyHints(); });
                }
            }
            if (emptyHint != null) { emptyHint.text = "⚠ 체크된 모션이 없어 이 목록은 재생하지 않습니다."; emptyHint.transform.parent.gameObject.SetActive(checkedCount == 0); }
        }
```
- `FillMotionList`의 `builtinPool` 인자·내장 표시 전용 루프를 **삭제**하고, 행 라벨을 `CharacterUiModel.SourceBadge(CharacterUiModel.SourceOf(file, false)) + " " + file`로 바꾼다.
- `AddBuiltinRow(Transform list, string key, bool on, Action<bool> onToggle)`: 행 프리팹 복제, 라벨 `"[내장] " + key`, 토글 `interactable = true` + 리스너, ▶는 `C.VrmMotions.DefaultByKey[key]`를 `C.VrmDriver.PlayMotion`으로.
- `Populate`에서:
```csharp
                FillChecklist(_idleList, _emptyHints["idle"], CharacterUiModel.MotionListKind.Idle, null, () => M.idleMotions, v => M.idleMotions = v);
                FillChecklist(_touchList, _emptyHints["touch"], CharacterUiModel.MotionListKind.Touch, null, () => M.touchMotions, v => M.touchMotions = v);
                FillChecklist(_reactList, _emptyHints["react"], CharacterUiModel.MotionListKind.React, null, () => M.reactMotions, v => M.reactMotions = v);
                FillGroups();
```
- `FillGroups`의 그룹 목록 열기: `FillChecklist(list, null, CharacterUiModel.MotionListKind.Group, g.name, () => g.motions, v => g.motions = v);`.
- `RefreshEmptyHints()`: 세 목록의 체크 수를 다시 세어 힌트만 갱신(내장 토글 시 전체 Populate를 피한다 — 간단히 `Populate()`를 불러도 된다; 성능상 무해하면 `Populate()`로 통일).
- `ClearLists`에 `_reactList` 추가.
- 3D 만들기 버튼 상태 등 기존 로직은 유지.

- [ ] **Step 4: 컴파일 0 + 전체 EditMode**(기준선 유지, 새 테스트 포함) + 베이커 재실행은 불필요(경로만 맞추면 됨).

- [ ] **Step 5: 커밋** `feat(ui): 매핑 창 체크리스트 통일 — 드롭다운·경고 삭제, 프리셋 버튼, 반응 목록, 출처 배지, 내장 행 토글, 빈 목록 경고 (스펙 §5)`

---

### Task 10: 스펙 정리·빌드·실측

**Files:**
- Modify: `docs/superpowers/specs/2026-08-28-motion-source-policy-design.md` (머리말)
- Modify: `docs/superpowers/specs/2026-09-09-live2d-sensitive-touch-design.md` (§8 12항 정정: 단계 토큰 파일은 대기/터치 목록에 보이지 않는다)
- Modify: `docs/superpowers/specs/2026-09-09-motion-checklist-design.md` (구현 완료 머리말)

- [ ] **Step 1: 문서** — 옛 스펙 제목 아래 `> **2026-09-09 폐기** — 모션 체크리스트 통일(`2026-09-09-motion-checklist-design.md`)로 대체. motionSource는 변환 입력으로만 남는다.` 추가. 민감 터치 스펙 §8 12항을 "매핑 창 파츠 그룹 Chest/LowerBody 행에서만 보인다(대기/터치 목록엔 없음)"로 고친다.
- [ ] **Step 2: 전체 EditMode + 플레이어 빌드** — 실패는 서드파티 1건뿐, 빌드 `error CS` 0.
- [ ] **Step 3: 실측 요청**(스펙 §7 PlayMode 8항목) — 사용자에게 전달. 결과 반영 후 스펙 머리말에 구현 완료 기록.
- [ ] **Step 4: 커밋** `docs(spec): 모션 출처 정책 폐기 머리말·민감 터치 §8 정정·체크리스트 구현 완료 기록` → `superpowers:finishing-a-development-branch`.

---

## 자체 검토

- **스펙 커버리지**: §3 데이터 모델(Task 1·2), §3-2 변환(Task 3·6), §4-1(Task 5), §4-2(Task 4·7), §5-1(Task 8), §5-2·5-3·5-4(Task 5·9), §5-5(변경 없음), §6 파일 표(위 표), §7 테스트(각 태스크·Task 10).
- **타입 일관성**: `PickUnion(files, byBucket, bucket, fallbackBucket, flat, builtinDisabled, rand, exclude, out source)`(Task 4) ↔ Task 4 Step 5·Task 7 호출; `PickSensitiveUnion(groupFiles, folder, stage, builtinDisabled, rand, exclude)`; `MotionChecklistMigration.Apply(m, keys) → string`(Task 3) ↔ Task 5 `ApplyPreset`·Task 6; `CharacterUiModel.ListCandidates(kind, files, isVrm, groupName)`·`BuiltinKeysFor(kind, keys, groupName)`·`ApplyPreset(m, files, keys, preset)`(Task 5) ↔ Task 9; `VrmMotionSet.DefaultByKey`(Task 2) ↔ Task 9 `BuiltinKeys()`; `DefaultVrmaScan.ScanKeys(packRoot, diag)`(Task 2) ↔ Task 6.
- **편차 메모**: 3D 프리셋 "전부"는 원작자 목록을 추가하지 않는다(자동 배정 영역) — 스펙 §5-3 표의 "폴더 파일 전부 추가"는 2D oma_에만 적용됨을 Task 10에서 스펙에 명시한다.
