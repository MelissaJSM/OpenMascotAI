# Live2D 캐릭터 교체 시스템 — 1부: 엔진·로더·인계 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 스펙 `docs/superpowers/specs/2026-08-15-live2d-character-swap-design.md`의 1~3단계 — 매니페스트·자동 매핑·자체 모션 엔진·런타임 로더·`CharacterHost`를 만들고, 기본 캐릭터(멜리사3)를 씬 prefab에서 런타임 로드 파이프라인으로 인계한다. (4~5단계 설정 UI·매핑 패널·가져오기 UX는 **2부 계획**에서 다룬다 — 이 1부가 끝나야 UI가 붙을 API가 확정된다.)

**Architecture:** 새 asmdef `ProjectLucia.Characters`(Live2D.Cubism·ProjectLucia.Settings만 참조)에 순수 로직(매니페스트·매퍼·`MotionPlayer`)과 MonoBehaviour(`CubismMotionDriver`·`CharacterHost`)를 둔다. Assembly-CSharp(`GameManager`·`EmotialController`·`UiRuntimeBootstrap`·`SaveController`·`CharacterScaleController`)는 `CharacterHost.Current`를 소비하고 `CharacterChanged`에 재바인드한다. 기본 캐릭터 원본은 `<프로젝트>/CharacterPacks/Lucia/`(Assets 밖)에서 첫 기동 시 `<실행 폴더>/Characters/Lucia/`로 복사된다.

**Tech Stack:** Unity(현 프로젝트 버전), Cubism SDK for Unity 5-r.3(`CubismModel3Json.LoadAtPath/ToModel`, `CubismMotion3Json`, `CubismExp3Json`, `CubismFadeMath`), NUnit EditMode 테스트, JsonUtility.

**작업 규칙(전 태스크 공통)**
- 리포 루트는 홈 디렉터리(`C:\Users\USERNAME`)다. 모든 `git add`는 `Documents/GitHub/ProjectLucia/...` 상대 경로로, `cd C:/Users/USERNAME/Documents/GitHub/ProjectLucia` 후 `git add <상대경로>`로 실행한다. `git status`는 리포가 커서 느리다 — `git status --short .`처럼 경로를 한정한다.
- 테스트 실행: Unity Test Runner(EditMode). CLI 예: `"C:\Program Files\Unity\Hub\Editor\<버전>\Editor\Unity.exe" -batchmode -projectPath "C:\Users\USERNAME\Documents\GitHub\ProjectLucia" -runTests -testPlatform EditMode -testResults "%TEMP%\lucia-tests.xml" -quit` (Unity 에디터가 이미 열려 있으면 실패하므로 그때는 에디터 Test Runner 창에서 실행). 결과 XML의 `result="Passed"`/`Failed` 카운트로 판정.
- 커밋 메시지 형식은 최근 로그와 같게 `feat(client): …`/`test(client): …`/`refactor(client): …` + 본문 마지막 줄 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`.
- Live2D 에셋(`Assets/Live2D`, `Assets/Characters`, PNG/moc3)은 이 리포에서 추적하지 않는 관례다. `CharacterPacks/`도 추적하지 않는다(코드·씬·문서만 커밋). 사용자가 원하면 나중에 추가.
- 한 태스크 안에서 "테스트 실패 확인 → 구현 → 통과 확인 → 커밋" 순서를 지킨다.

---

## 파일 구조

| 경로 | 책임 |
|---|---|
| `CharacterPacks/Lucia/` (프로젝트 루트, Assets 밖) | 기본 캐릭터 원본 + 수기 `lucia.character.json` |
| `Assets/Scripts/ProjectLucia/Characters/ProjectLucia.Characters.asmdef` | 새 어셈블리 |
| `…/Characters/CharacterManifest.cs` | 매니페스트 데이터·직렬화·검증·슬롯 상수 |
| `…/Characters/CharacterPaths.cs` | 실행 폴더/`Characters`/`CharacterPacks` 경로, 경로 안전 검사 |
| `…/Characters/Model3Info.cs` | model3.json 요약(표정·모션 그룹·HitAreas·Groups) + `Model3Reader` |
| `…/Characters/CharacterAutoMapper.cs` | 자동 매핑(순수) |
| `…/Characters/CharacterLibrary.cs` | 스캔·기본 캐릭터 보장/복원·가져오기·삭제 |
| `…/Characters/Motion/MotionClipData.cs` | motion3 → 커브 데이터 |
| `…/Characters/Motion/MotionPlayer.cs` | 우선순위·페이드·블렌딩 상태 기계(순수) + `IMotionTarget` |
| `…/Characters/Motion/CubismMotionDriver.cs` | `ICubismUpdatable`(order 100) — 모델에 값 기록 |
| `…/Characters/CharacterTextureLoader.cs` | PNG 디코드 + 품질 정책 |
| `…/Characters/CharacterLoader.cs` | 모델 생성·컴포넌트 배선·표정/모션 빌드·크기 정규화 (`LoadedCharacter`, `LoaderContext`) |
| `…/Characters/CharacterHost.cs` | 현재 캐릭터 소유·기동 로드·교체 코루틴·이벤트 |
| `Assets/Scripts/ProjectLucia/Settings/AppSettings.cs` | `characters` 섹션·v2 승격·캐릭터별 상태 API |
| `Assets/Scripts/ProjectLucia/Settings/SettingsService.cs` | `UpgradeSchema` 호출·이월 필드 교체 |
| `Assets/Scripts/ProjectLucia/Live2D/EmotialController.cs` | 매니페스트 슬롯 기반 표정·모션 API로 개편 |
| `Assets/Scripts/ProjectLucia/GUI/GameManager.cs` | `CharacterHost` 생성·`Live2DGameObject` 프록시 |
| `Assets/Scripts/ProjectLucia/GUI/UiRuntimeBootstrap.cs` | 소비자 초기 바인드 + `CharacterChanged` 재바인드 |
| `Assets/Scripts/ProjectLucia/Server/SaveController.cs`, `Live2D/CharacterScaleController.cs` | 캐릭터별 상태 읽기/쓰기 |
| `Assets/Scripts/ProjectLucia/Server/ServerClient.cs` | `ClearExpression()` 사용 |
| `Assets/Scripts/ProjectLucia/Status/UISettingEnums.cs` | `Live2DList` 삭제 |
| `Assets/Scripts/ProjectLucia/Editor/CharacterSceneMigrator.cs` | 씬 1회 마이그레이션(prefab 인스턴스 제거·부모 참조) |
| `Assets/Scripts/ProjectLucia/Editor/CharacterPackPostBuild.cs` | 빌드 후 `CharacterPacks` 복사 |
| `Assets/Scripts/ProjectLucia/Editor/CharacterLoaderCompare.cs` | 2단계 나란히 비교 메뉴 |
| `Assets/Tests/EditMode/Characters/*` | 테스트(asmdef 포함) |
| 삭제: `Live2D/CharacterProfile.cs`, `Assets/Characters/` 전체(에디터 임포트 산물) | 3단계 |

---

## 1단계 — 엔진·데이터 코어

### Task 1: 기본 캐릭터 원본 동봉(`CharacterPacks/Lucia`) + 수기 매니페스트

**Files:**
- Create: `CharacterPacks/Lucia/` (프로젝트 루트 = `C:\Users\USERNAME\Documents\GitHub\ProjectLucia\CharacterPacks\Lucia`)
- Create: `CharacterPacks/Lucia/lucia.character.json`
- Modify: `.gitignore` (프로젝트 루트) — 런타임 작업 폴더 `/Characters/` 무시

- [ ] **Step 1: 원본 파일 복사(에디터 임포트 산물은 제외)**

Git Bash에서:
```bash
cd "C:/Users/USERNAME/Documents/GitHub/ProjectLucia"
mkdir -p "CharacterPacks/Lucia/멜리사3.8192"
cp "Assets/Characters/Lucia/멜리사3.model3.json" "Assets/Characters/Lucia/멜리사3.moc3" "Assets/Characters/Lucia/멜리사3.physics3.json" "Assets/Characters/Lucia/멜리사3.cdi3.json" CharacterPacks/Lucia/
cp "Assets/Characters/Lucia/멜리사3.8192/texture_00.png" "CharacterPacks/Lucia/멜리사3.8192/"
cp Assets/Characters/Lucia/*.motion3.json Assets/Characters/Lucia/*.exp3.json CharacterPacks/Lucia/
ls -R CharacterPacks/Lucia
```
Expected: `멜리사3.model3.json`, `.moc3`, `.physics3.json`, `.cdi3.json`, `멜리사3.8192/texture_00.png`, `motion1..7.motion3.json`, `돌아가기.motion3.json`, `해킹중.motion3.json`, `경멸/빠직/하트눈/해킹중/talk.exp3.json` (총 json 15 + moc3 1 + png 1). `.meta`·`.anim`·`.fade.asset`·`.exp3.asset`·`.prefab`·`.controller`·`.vtube.json`·`items_pinned_to_model.json`·`tap_motion.json`은 복사하지 않는다.

- [ ] **Step 2: 수기 매니페스트 작성** — 현재 씬과 동일한 매핑(스펙 §1.1·§3.1). `CharacterPacks/Lucia/lucia.character.json` (UTF-8, BOM 없음):

```json
{
  "schemaVersion": 1,
  "displayName": "멜리사3",
  "model3": "멜리사3.model3.json",
  "textureQuality": "Original",
  "expressions": [
    { "slot": "Happy",   "file": "하트눈.exp3.json" },
    { "slot": "Sad",     "file": "경멸.exp3.json" },
    { "slot": "Angry",   "file": "빠직.exp3.json" },
    { "slot": "Loading", "file": "해킹중.exp3.json" }
  ],
  "idleMotions":  ["motion1.motion3.json", "motion2.motion3.json", "motion3.motion3.json", "motion7.motion3.json"],
  "touchMotions": ["motion1.motion3.json", "motion4.motion3.json", "motion5.motion3.json", "motion6.motion3.json"],
  "partGroups": [],
  "hasLookParameters": true,
  "lookParameters": [
    { "id": "ParamAngleX",      "axis": "X", "factor": 30 },
    { "id": "ParamAngleY",      "axis": "Y", "factor": 30 },
    { "id": "ParamBodyAngleX",  "axis": "X", "factor": 10 },
    { "id": "ParamBodyAngleY",  "axis": "Y", "factor": 10 },
    { "id": "ParamBodyAngleZ",  "axis": "X", "factor": 10 },
    { "id": "ParamBodyAngleX2", "axis": "X", "factor": 10 },
    { "id": "ParamBodyAngleX3", "axis": "X", "factor": 10 },
    { "id": "ParamBodyAngleZ2", "axis": "X", "factor": 10 },
    { "id": "ParamEyeBallX",    "axis": "X", "factor": 1 },
    { "id": "ParamEyeBallY",    "axis": "Y", "factor": 1 }
  ],
  "hasMouthParameters": true,
  "mouthParameters": ["ParamMouthOpenY"],
  "hasHarmonicParameters": true,
  "harmonicParameters": []
}
```
(JsonUtility는 "필드 없음"을 표현하지 못하므로 스펙의 "선택 필드 존재 여부"는 `has*` 불리언으로 표현한다.)

- [ ] **Step 3: 런타임 작업 폴더 gitignore**

`C:\Users\USERNAME\Documents\GitHub\ProjectLucia\.gitignore` 끝에 추가:
```
# Live2D 캐릭터 런타임 작업 폴더 (CharacterPacks에서 첫 기동 시 복사됨)
/Characters/
```

- [ ] **Step 4: 커밋**
```bash
cd "C:/Users/USERNAME/Documents/GitHub/ProjectLucia"
git add .gitignore
git commit -m "chore(client): 캐릭터 런타임 폴더 gitignore — CharacterPacks/Lucia 동봉 원본은 비추적

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

### Task 2: 어셈블리·테스트 어셈블리 골격

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Characters/ProjectLucia.Characters.asmdef`
- Create: `Assets/Tests/EditMode/Characters/ProjectLucia.Characters.Tests.asmdef`
- Create: `Assets/Tests/EditMode/Characters/CharactersAssemblySmokeTests.cs`

- [ ] **Step 1: 런타임 asmdef**

`Assets/Scripts/ProjectLucia/Characters/ProjectLucia.Characters.asmdef`:
```json
{
    "name": "ProjectLucia.Characters",
    "rootNamespace": "ProjectLucia.Characters",
    "references": [
        "Live2D.Cubism",
        "ProjectLucia.Settings"
    ],
    "includePlatforms": [],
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

- [ ] **Step 2: 테스트 asmdef**

`Assets/Tests/EditMode/Characters/ProjectLucia.Characters.Tests.asmdef`:
```json
{
    "name": "ProjectLucia.Characters.Tests",
    "rootNamespace": "ProjectLucia.Characters.Tests",
    "references": [
        "UnityEngine.TestRunner",
        "UnityEditor.TestRunner",
        "ProjectLucia.Characters",
        "ProjectLucia.Settings",
        "Live2D.Cubism"
    ],
    "includePlatforms": [ "Editor" ],
    "excludePlatforms": [],
    "allowUnsafeCode": false,
    "overrideReferences": true,
    "precompiledReferences": [ "nunit.framework.dll" ],
    "autoReferenced": false,
    "defineConstraints": [ "UNITY_INCLUDE_TESTS" ],
    "versionDefines": [],
    "noEngineReferences": false
}
```

- [ ] **Step 3: 스모크 테스트 + 공용 픽스처 경로 헬퍼**

`Assets/Tests/EditMode/Characters/CharactersAssemblySmokeTests.cs`:
```csharp
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
{
    /// <summary>테스트 공용: 동봉 원본(CharacterPacks/Lucia) 경로. 없으면 해당 테스트는 Ignore.</summary>
    public static class LuciaPack
    {
        public static string ProjectRoot => Directory.GetParent(Application.dataPath).FullName;
        public static string Dir => Path.Combine(ProjectRoot, "CharacterPacks", "Lucia");
        public static string PackRoot => Path.Combine(ProjectRoot, "CharacterPacks");
        public static void RequireOrIgnore()
        {
            if (!File.Exists(Path.Combine(Dir, "멜리사3.model3.json")))
                Assert.Ignore("CharacterPacks/Lucia 동봉 원본이 없어 건너뜀 (Task 1 참조)");
        }
    }

    public class CharactersAssemblySmokeTests
    {
        [Test]
        public void Assembly_Compiles_AndLuciaPackExists()
        {
            LuciaPack.RequireOrIgnore();
            Assert.IsTrue(File.Exists(Path.Combine(LuciaPack.Dir, "lucia.character.json")));
        }
    }
}
```

- [ ] **Step 4: 테스트 실행 → PASS 확인, 커밋**
```bash
cd "C:/Users/USERNAME/Documents/GitHub/ProjectLucia"
git add Assets/Scripts/ProjectLucia/Characters/ProjectLucia.Characters.asmdef Assets/Tests/EditMode/Characters/ProjectLucia.Characters.Tests.asmdef Assets/Tests/EditMode/Characters/CharactersAssemblySmokeTests.cs
git add Assets/Scripts/ProjectLucia/Characters/ProjectLucia.Characters.asmdef.meta Assets/Tests/EditMode/Characters/ProjectLucia.Characters.Tests.asmdef.meta Assets/Tests/EditMode/Characters/CharactersAssemblySmokeTests.cs.meta Assets/Scripts/ProjectLucia/Characters.meta Assets/Tests/EditMode/Characters.meta
git commit -m "chore(client): ProjectLucia.Characters 어셈블리·테스트 골격

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```
(`.meta`는 Unity가 생성한 뒤 add — 이후 태스크도 새 파일마다 `.meta`를 함께 add한다. 이하 명령에서는 생략 표기하지만 반드시 포함.)

### Task 3: `CharacterManifest` — 데이터·직렬화·검증

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Characters/CharacterManifest.cs`
- Test: `Assets/Tests/EditMode/Characters/CharacterManifestTests.cs`

- [ ] **Step 1: 실패 테스트 작성**

```csharp
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

namespace ProjectLucia.Characters.Tests
{
    public class CharacterManifestTests
    {
        [Test]
        public void Defaults_HaveFourSlots_AndNoOptionalOverrides()
        {
            var m = new CharacterManifest();
            Assert.AreEqual(CharacterManifest.CurrentSchemaVersion, m.schemaVersion);
            Assert.AreEqual(4, m.expressions.Length);
            CollectionAssert.AreEqual(EmotionSlots.All, System.Array.ConvertAll(m.expressions, e => e.slot));
            Assert.IsFalse(m.hasLookParameters);
            Assert.IsFalse(m.hasMouthParameters);
            Assert.IsFalse(m.hasHarmonicParameters);
            Assert.AreEqual(TextureQuality.Original, m.TextureQuality);
        }

        [Test]
        public void Json_RoundTrips()
        {
            var m = new CharacterManifest { displayName = "A", model3 = "a.model3.json" };
            m.SetExpression(EmotionSlots.Happy, "h.exp3.json");
            m.idleMotions = new[] { "i.motion3.json" };
            m.partGroups = new[] { new PartGroup { name = "Head", drawableIdPrefixes = new[] { "ArtMesh1" }, motions = new[] { "t.motion3.json" } } };
            var back = CharacterManifest.FromJson(m.ToJson());
            Assert.AreEqual("A", back.displayName);
            Assert.AreEqual("h.exp3.json", back.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("", back.ExpressionFor(EmotionSlots.Sad));
            Assert.AreEqual("Head", back.partGroups[0].name);
        }

        [Test]
        public void TextureQuality_ParsesUnknownAsOriginal()
        {
            var m = new CharacterManifest { textureQuality = "Down2048" };
            Assert.AreEqual(TextureQuality.Down2048, m.TextureQuality);
            m.textureQuality = "garbage";
            Assert.AreEqual(TextureQuality.Original, m.TextureQuality);
        }

        [Test]
        public void AllMotionFiles_UnionsIdleTouchAndGroups_Distinct()
        {
            var m = new CharacterManifest
            {
                idleMotions = new[] { "a.motion3.json", "b.motion3.json" },
                touchMotions = new[] { "b.motion3.json", "c.motion3.json" },
                partGroups = new[] { new PartGroup { motions = new[] { "c.motion3.json", "d.motion3.json" } } }
            };
            CollectionAssert.AreEquivalent(new[] { "a.motion3.json", "b.motion3.json", "c.motion3.json", "d.motion3.json" }, m.AllMotionFiles());
        }

        [Test]
        public void Validate_RemovesMissingReferences_ButKeepsGoing()
        {
            var m = new CharacterManifest { model3 = "m.model3.json" };
            m.SetExpression(EmotionSlots.Happy, "gone.exp3.json");
            m.SetExpression(EmotionSlots.Sad, "ok.exp3.json");
            m.idleMotions = new[] { "ok.motion3.json", "gone.motion3.json" };
            m.partGroups = new[] { new PartGroup { name = "g", motions = new[] { "gone.motion3.json" } } };
            var exists = new HashSet<string> { "m.model3.json", "ok.exp3.json", "ok.motion3.json" };
            var r = m.Validate(f => exists.Contains(f));
            Assert.IsFalse(r.Fatal);
            Assert.AreEqual("", m.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("ok.exp3.json", m.ExpressionFor(EmotionSlots.Sad));
            CollectionAssert.AreEqual(new[] { "ok.motion3.json" }, m.idleMotions);
            Assert.AreEqual(0, m.partGroups[0].motions.Length);
            Assert.AreEqual(3, r.Warnings.Count);
        }

        [Test]
        public void Validate_FatalWhenModel3Missing()
        {
            var m = new CharacterManifest { model3 = "m.model3.json" };
            var r = m.Validate(f => false);
            Assert.IsTrue(r.Fatal);
        }

        [Test]
        public void SaveAndTryLoad_UsesFixedFileName()
        {
            var dir = Path.Combine(Path.GetTempPath(), "lucia-manifest-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                new CharacterManifest { displayName = "X" }.Save(dir);
                Assert.IsTrue(File.Exists(Path.Combine(dir, CharacterManifest.FileName)));
                Assert.IsTrue(CharacterManifest.TryLoad(dir, out var m, out var err), err);
                Assert.AreEqual("X", m.displayName);
                File.WriteAllText(Path.Combine(dir, CharacterManifest.FileName), "{ not json");
                Assert.IsFalse(CharacterManifest.TryLoad(dir, out _, out err));
                Assert.IsNotEmpty(err);
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
```

- [ ] **Step 2: 실행 → 컴파일 실패(타입 없음) 확인**

- [ ] **Step 3: 구현**

`Assets/Scripts/ProjectLucia/Characters/CharacterManifest.cs`:
```csharp
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ProjectLucia.Characters
{
    /// <summary>앱 감정 슬롯 — EmotialController.EmotionMap의 값 집합과 1:1.</summary>
    public static class EmotionSlots
    {
        public const string Happy = "Happy";
        public const string Sad = "Sad";
        public const string Angry = "Angry";
        public const string Loading = "Loading";
        public static readonly string[] All = { Happy, Sad, Angry, Loading };
    }

    public enum TextureQuality { Original, CompressedBC3, Down4096, Down2048 }

    [Serializable] public class ExpressionSlot { public string slot = ""; public string file = ""; }

    [Serializable]
    public class PartGroup
    {
        public string name = "";
        public string[] drawableIdPrefixes = new string[0];
        public string[] motions = new string[0];
    }

    [Serializable]
    public class LookParameterSpec { public string id = ""; public string axis = "X"; public float factor = 1f; }

    public sealed class ManifestValidation
    {
        public bool Fatal;
        public readonly List<string> Warnings = new List<string>();
    }

    /// <summary>
    /// lucia.character.json — 캐릭터 폴더의 매핑 원본(스펙 §3.1). 경로는 캐릭터 폴더 기준 상대·'/' 구분자.
    /// JsonUtility 제약: public 필드·배열만, "필드 없음"은 has* 플래그로 표현.
    /// </summary>
    [Serializable]
    public class CharacterManifest
    {
        public const string FileName = "lucia.character.json";
        public const int CurrentSchemaVersion = 1;

        public int schemaVersion = CurrentSchemaVersion;
        public string displayName = "";
        public string model3 = "";
        public string textureQuality = "Original";
        public ExpressionSlot[] expressions = DefaultSlots();
        public string[] idleMotions = new string[0];
        public string[] touchMotions = new string[0];
        public PartGroup[] partGroups = new PartGroup[0];

        // 선택 필드(존재하면 — 빈 배열 포함 — 자동 배선을 대체, 스펙 §3.1/§4.3)
        public bool hasLookParameters;
        public LookParameterSpec[] lookParameters = new LookParameterSpec[0];
        public bool hasMouthParameters;
        public string[] mouthParameters = new string[0];
        public bool hasHarmonicParameters;
        public string[] harmonicParameters = new string[0];

        public static ExpressionSlot[] DefaultSlots()
        {
            var arr = new ExpressionSlot[EmotionSlots.All.Length];
            for (int i = 0; i < arr.Length; i++) arr[i] = new ExpressionSlot { slot = EmotionSlots.All[i], file = "" };
            return arr;
        }

        public TextureQuality TextureQuality
        {
            get => Enum.TryParse(textureQuality, true, out TextureQuality q) ? q : TextureQuality.Original;
            set => textureQuality = value.ToString();
        }

        public string ExpressionFor(string slot)
        {
            foreach (var e in expressions) if (e.slot == slot) return e.file ?? "";
            return "";
        }

        public void SetExpression(string slot, string file)
        {
            foreach (var e in expressions) if (e.slot == slot) { e.file = file ?? ""; return; }
            var list = new List<ExpressionSlot>(expressions) { new ExpressionSlot { slot = slot, file = file ?? "" } };
            expressions = list.ToArray();
        }

        /// <summary>대기·터치·파츠 그룹이 참조하는 모션 파일 합집합(중복 제거, 순서 = 최초 등장).</summary>
        public List<string> AllMotionFiles()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var result = new List<string>();
            void Add(IEnumerable<string> files) { if (files == null) return; foreach (var f in files) if (!string.IsNullOrEmpty(f) && seen.Add(f)) result.Add(f); }
            Add(idleMotions); Add(touchMotions);
            if (partGroups != null) foreach (var g in partGroups) Add(g.motions);
            return result;
        }

        /// <summary>참조 파일 부재 → 항목 제거 + 경고(스펙 §3.2 검증). model3 부재는 치명.</summary>
        public ManifestValidation Validate(Func<string, bool> fileExists)
        {
            var r = new ManifestValidation();
            if (string.IsNullOrEmpty(model3) || !fileExists(model3)) { r.Fatal = true; r.Warnings.Add($"model3 없음: '{model3}'"); return r; }
            foreach (var e in expressions)
                if (!string.IsNullOrEmpty(e.file) && !fileExists(e.file)) { r.Warnings.Add($"표정 파일 없음({e.slot}): {e.file}"); e.file = ""; }
            idleMotions = Filter(idleMotions, fileExists, r, "대기 모션");
            touchMotions = Filter(touchMotions, fileExists, r, "터치 모션");
            if (partGroups != null)
                foreach (var g in partGroups) g.motions = Filter(g.motions, fileExists, r, $"파츠 '{g.name}' 모션");
            return r;
        }

        static string[] Filter(string[] files, Func<string, bool> exists, ManifestValidation r, string label)
        {
            if (files == null) return new string[0];
            var kept = new List<string>();
            foreach (var f in files)
            {
                if (string.IsNullOrEmpty(f)) continue;
                if (exists(f)) kept.Add(f); else r.Warnings.Add($"{label} 파일 없음: {f}");
            }
            return kept.ToArray();
        }

        public string ToJson() => JsonUtility.ToJson(this, true);
        public static CharacterManifest FromJson(string json) => JsonUtility.FromJson<CharacterManifest>(json);

        public void Save(string characterDir)
        {
            Directory.CreateDirectory(characterDir);
            File.WriteAllText(Path.Combine(characterDir, FileName), ToJson(), new System.Text.UTF8Encoding(false));
        }

        public static bool TryLoad(string characterDir, out CharacterManifest manifest, out string error)
        {
            manifest = null; error = "";
            var path = Path.Combine(characterDir, FileName);
            if (!File.Exists(path)) { error = "매니페스트 없음: " + path; return false; }
            try
            {
                manifest = FromJson(File.ReadAllText(path));
                if (manifest == null) { error = "매니페스트 파싱 실패: " + path; return false; }
                if (manifest.expressions == null || manifest.expressions.Length == 0) manifest.expressions = DefaultSlots();
                return true;
            }
            catch (Exception e) { error = "매니페스트 파싱 실패: " + e.Message; manifest = null; return false; }
        }
    }
}
```

- [ ] **Step 4: 실행 → PASS 확인, 커밋**
```bash
git add Assets/Scripts/ProjectLucia/Characters/CharacterManifest.cs Assets/Tests/EditMode/Characters/CharacterManifestTests.cs
git commit -m "feat(client): CharacterManifest — lucia.character.json 데이터·검증·직렬화

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

### Task 4: `CharacterPaths` — 경로 규칙·안전 검사

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Characters/CharacterPaths.cs`
- Test: `Assets/Tests/EditMode/Characters/CharacterPathsTests.cs`

- [ ] **Step 1: 실패 테스트**

```csharp
using System.IO;
using NUnit.Framework;

namespace ProjectLucia.Characters.Tests
{
    public class CharacterPathsTests
    {
        [Test]
        public void IsInside_RejectsEscapes_AndSiblingPrefix()
        {
            var root = Path.Combine(Path.GetTempPath(), "lucia-root");
            Assert.IsTrue(CharacterPaths.IsInside(root, Path.Combine(root, "A", "m.json")));
            Assert.IsFalse(CharacterPaths.IsInside(root, Path.Combine(root, "..", "x")));
            Assert.IsFalse(CharacterPaths.IsInside(root, root + "2"));       // "lucia-root2" 는 밖
            Assert.IsTrue(CharacterPaths.IsInside(root, root));               // 루트 자체는 안
        }

        [Test]
        public void NormalizeRelative_UsesForwardSlash_NoLeading()
        {
            Assert.AreEqual("a/b.json", CharacterPaths.NormalizeRelative("\\a\\b.json"));
            Assert.AreEqual("a/b.json", CharacterPaths.NormalizeRelative("./a/b.json"));
        }

        [Test]
        public void SafeFolderName_ReplacesInvalidChars_KeepsKorean()
        {
            Assert.AreEqual("멜리사3", CharacterPaths.SafeFolderName("멜리사3"));
            Assert.AreEqual("a_b_c", CharacterPaths.SafeFolderName("a:b?c"));
            Assert.AreEqual("Character", CharacterPaths.SafeFolderName("   "));
        }

        [Test]
        public void Roots_DeriveFromPortableRoot()
        {
            Assert.AreEqual(Path.Combine("P", "Characters"), CharacterPaths.RuntimeRoot("P"));
            Assert.AreEqual(Path.Combine("P", "CharacterPacks"), CharacterPaths.PackRoot("P"));
        }
    }
}
```

- [ ] **Step 2: 실행 → 실패 확인**

- [ ] **Step 3: 구현**

```csharp
using System;
using System.IO;
using UnityEngine;

namespace ProjectLucia.Characters
{
    /// <summary>
    /// 캐릭터 폴더 경로 규칙. 실행 폴더(플레이어: exe 옆, 에디터: 프로젝트 루트) 아래
    /// Characters/(런타임 작업)·CharacterPacks/(동봉 원본). SettingsPaths와 같은 포터블 규칙.
    /// </summary>
    public static class CharacterPaths
    {
        public const string RuntimeDirName = "Characters";
        public const string PackDirName = "CharacterPacks";
        public const string DefaultId = "Lucia";

        public static string PortableRoot()
        {
            var parent = Directory.GetParent(Application.dataPath)?.FullName;
            if (parent != null && CanWrite(parent)) return parent;
            return Application.persistentDataPath;
        }

        /// <summary>동봉 원본은 쓰기 권한과 무관하게 항상 실행 폴더 옆.</summary>
        public static string PackRootDefault()
            => PackRoot(Directory.GetParent(Application.dataPath)?.FullName ?? Application.persistentDataPath);

        public static string RuntimeRoot(string portableRoot) => Path.Combine(portableRoot, RuntimeDirName);
        public static string PackRoot(string portableRoot) => Path.Combine(portableRoot, PackDirName);

        /// <summary>candidate가 root 안(루트 자체 포함)인지 — 정규화된 전체 경로 + 구분자 경계 검사.</summary>
        public static bool IsInside(string root, string candidate)
        {
            var r = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var c = Path.GetFullPath(candidate).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (string.Equals(r, c, StringComparison.OrdinalIgnoreCase)) return true;
            return c.StartsWith(r + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }

        public static string NormalizeRelative(string rel)
        {
            if (string.IsNullOrEmpty(rel)) return "";
            var s = rel.Replace('\\', '/');
            while (s.StartsWith("./")) s = s.Substring(2);
            return s.TrimStart('/');
        }

        public static string SafeFolderName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Character";
            var invalid = Path.GetInvalidFileNameChars();
            var chars = name.Trim().ToCharArray();
            for (int i = 0; i < chars.Length; i++)
                if (Array.IndexOf(invalid, chars[i]) >= 0) chars[i] = '_';
            var s = new string(chars).Trim();
            return s.Length == 0 ? "Character" : s;
        }

        static bool CanWrite(string dir)
        {
            try
            {
                var probe = Path.Combine(dir, ".lucia-characters-write-probe");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return true;
            }
            catch (Exception) { return false; }
        }
    }
}
```

- [ ] **Step 4: 실행 → PASS, 커밋**
```bash
git add Assets/Scripts/ProjectLucia/Characters/CharacterPaths.cs Assets/Tests/EditMode/Characters/CharacterPathsTests.cs
git commit -m "feat(client): CharacterPaths — 캐릭터 폴더 경로 규칙·탈출 차단

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

### Task 5: `Model3Info` + `Model3Reader` — model3.json 요약(SDK 파서 재사용)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Characters/Model3Info.cs`
- Test: `Assets/Tests/EditMode/Characters/Model3ReaderTests.cs`

- [ ] **Step 1: 실패 테스트**

```csharp
using System.IO;
using NUnit.Framework;

namespace ProjectLucia.Characters.Tests
{
    public class Model3ReaderTests
    {
        public const string StandardJson = @"{
  ""Version"": 3,
  ""FileReferences"": {
    ""Moc"": ""Hiyori.moc3"",
    ""Textures"": [""Hiyori.2048/texture_00.png"", ""Hiyori.2048/texture_01.png""],
    ""Physics"": ""Hiyori.physics3.json"",
    ""DisplayInfo"": ""Hiyori.cdi3.json"",
    ""Expressions"": [ { ""Name"": ""smile"", ""File"": ""expressions/smile.exp3.json"" }, { ""Name"": ""angry"", ""File"": ""expressions/angry.exp3.json"" } ],
    ""Motions"": {
      ""Idle"": [ { ""File"": ""motions/idle_01.motion3.json"" }, { ""File"": ""motions/idle_02.motion3.json"" } ],
      ""TapBody"": [ { ""File"": ""motions/tap_01.motion3.json"" } ],
      ""Tap@Head"": [ { ""File"": ""motions/head_01.motion3.json"" } ]
    }
  },
  ""Groups"": [
    { ""Target"": ""Parameter"", ""Name"": ""LipSync"", ""Ids"": [""ParamMouthOpenY""] },
    { ""Target"": ""Parameter"", ""Name"": ""EyeBlink"", ""Ids"": [""ParamEyeLOpen"", ""ParamEyeROpen""] }
  ],
  ""HitAreas"": [ { ""Name"": ""Head"", ""Id"": ""HitAreaHead"" }, { ""Name"": ""Body"", ""Id"": ""HitAreaBody"" } ]
}";

        [Test]
        public void FromJson_ReadsStandardModel3()
        {
            var info = Model3Reader.FromJson(StandardJson);
            Assert.AreEqual("Hiyori.moc3", info.Moc);
            Assert.AreEqual(2, info.Textures.Length);
            Assert.AreEqual(2, info.Expressions.Count);
            Assert.AreEqual("smile", info.Expressions[0].Name);
            Assert.AreEqual("expressions/smile.exp3.json", info.Expressions[0].File);
            Assert.AreEqual(3, info.MotionGroups.Count);
            Assert.AreEqual("Idle", info.MotionGroups[0].Name);
            CollectionAssert.AreEqual(new[] { "motions/idle_01.motion3.json", "motions/idle_02.motion3.json" }, info.MotionGroups[0].Files);
            Assert.AreEqual("Tap@Head", info.MotionGroups[2].Name);
            Assert.AreEqual(2, info.HitAreas.Count);
            Assert.AreEqual("HitAreaHead", info.HitAreas[0].Id);
            CollectionAssert.AreEqual(new[] { "ParamMouthOpenY" }, info.LipSyncIds);
            CollectionAssert.AreEqual(new[] { "ParamEyeLOpen", "ParamEyeROpen" }, info.EyeBlinkIds);
        }

        [Test]
        public void FromJson_LuciaStyle_NoMotionsNoExpressions_GivesEmptyLists()
        {
            LuciaPack.RequireOrIgnore();
            var info = Model3Reader.FromFile(Path.Combine(LuciaPack.Dir, "멜리사3.model3.json"));
            Assert.AreEqual("멜리사3.moc3", info.Moc);
            Assert.AreEqual(0, info.Expressions.Count);
            Assert.AreEqual(0, info.MotionGroups.Count);
            Assert.AreEqual(0, info.HitAreas.Count);
            Assert.AreEqual(0, info.LipSyncIds.Length);
            CollectionAssert.AreEqual(new[] { "ParamEyeLOpen", "ParamEyeROpen" }, info.EyeBlinkIds);
        }

        [Test]
        public void FromJson_Garbage_ReturnsNull()
        {
            Assert.IsNull(Model3Reader.FromJson("{ nope"));
            Assert.IsNull(Model3Reader.FromJson(""));
        }
    }
}
```

- [ ] **Step 2: 실행 → 실패 확인**

- [ ] **Step 3: 구현**

`Assets/Scripts/ProjectLucia/Characters/Model3Info.cs`:
```csharp
using System;
using System.Collections.Generic;
using System.IO;
using Live2D.Cubism.Framework.Json;

namespace ProjectLucia.Characters
{
    /// <summary>model3.json에서 매핑·배선에 필요한 항목만 뽑은 요약(순수 데이터).</summary>
    public sealed class Model3Info
    {
        public sealed class Expression { public string Name = ""; public string File = ""; }
        public sealed class MotionGroup { public string Name = ""; public List<string> Files = new List<string>(); }
        public sealed class HitArea { public string Name = ""; public string Id = ""; }

        public string Moc = "";
        public string[] Textures = new string[0];
        public string Physics = "";
        public string DisplayInfo = "";
        public List<Expression> Expressions = new List<Expression>();
        public List<MotionGroup> MotionGroups = new List<MotionGroup>();
        public List<HitArea> HitAreas = new List<HitArea>();
        public string[] LipSyncIds = new string[0];
        public string[] EyeBlinkIds = new string[0];
    }

    /// <summary>SDK CubismModel3Json 파서를 그대로 써서(모션 그룹 사전 포함) Model3Info를 만든다.</summary>
    public static class Model3Reader
    {
        public static Model3Info FromFile(string model3Path)
        {
            if (!File.Exists(model3Path)) return null;
            return FromJson(File.ReadAllText(model3Path));
        }

        public static Model3Info FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            CubismModel3Json m;
            try
            {
                // LoadAtPath는 로더에 문자열을 요청한다 — 경로와 무관하게 json 본문을 돌려주면 메모리 파싱이 된다.
                m = CubismModel3Json.LoadAtPath("memory.model3.json",
                    (type, path) => type == typeof(string) ? json : null);
            }
            catch (Exception) { return null; }
            if (m == null) return null;
            // JsonUtility는 비정형 텍스트에서 예외 대신 빈 객체를 줄 수 있다 — Moc·Textures 둘 다 없으면 무효.
            if (string.IsNullOrEmpty(m.FileReferences.Moc) && (m.FileReferences.Textures == null || m.FileReferences.Textures.Length == 0))
                return null;

            var info = new Model3Info
            {
                Moc = m.FileReferences.Moc ?? "",
                Textures = m.FileReferences.Textures ?? new string[0],
                Physics = m.FileReferences.Physics ?? "",
                DisplayInfo = m.FileReferences.DisplayInfo ?? "",
            };
            if (m.FileReferences.Expressions != null)
                foreach (var e in m.FileReferences.Expressions)
                    if (!string.IsNullOrEmpty(e.File))
                        info.Expressions.Add(new Model3Info.Expression { Name = e.Name ?? "", File = CharacterPaths.NormalizeRelative(e.File) });
            var groups = m.FileReferences.Motions.GroupNames;
            var motions = m.FileReferences.Motions.Motions;
            if (groups != null && motions != null)
                for (int g = 0; g < groups.Length && g < motions.Length; g++)
                {
                    var mg = new Model3Info.MotionGroup { Name = groups[g] ?? "" };
                    if (motions[g] != null)
                        foreach (var mo in motions[g])
                            if (!string.IsNullOrEmpty(mo.File)) mg.Files.Add(CharacterPaths.NormalizeRelative(mo.File));
                    info.MotionGroups.Add(mg);
                }
            if (m.HitAreas != null)
                foreach (var h in m.HitAreas)
                    if (!string.IsNullOrEmpty(h.Id)) info.HitAreas.Add(new Model3Info.HitArea { Name = h.Name ?? h.Id, Id = h.Id });
            if (m.Groups != null)
                foreach (var grp in m.Groups)
                {
                    if (grp.Target != "Parameter" || grp.Ids == null) continue;
                    if (grp.Name == "LipSync") info.LipSyncIds = grp.Ids;
                    else if (grp.Name == "EyeBlink") info.EyeBlinkIds = grp.Ids;
                }
            return info;
        }
    }
}
```

- [ ] **Step 4: 실행 → PASS, 커밋**
```bash
git add Assets/Scripts/ProjectLucia/Characters/Model3Info.cs Assets/Tests/EditMode/Characters/Model3ReaderTests.cs
git commit -m "feat(client): Model3Reader — SDK 파서로 model3.json 표정·모션 그룹·HitAreas 요약

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

### Task 6: `CharacterAutoMapper` — 자동 매핑(스펙 §3.2)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Characters/CharacterAutoMapper.cs`
- Test: `Assets/Tests/EditMode/Characters/CharacterAutoMapperTests.cs`

- [ ] **Step 1: 실패 테스트(3픽스처)**

```csharp
using NUnit.Framework;

namespace ProjectLucia.Characters.Tests
{
    public class CharacterAutoMapperTests
    {
        static Model3Info Standard() => Model3Reader.FromJson(Model3ReaderTests.StandardJson);

        [Test]
        public void Standard_UsesModel3Groups_HitAreas_AndNameHeuristics()
        {
            var files = new[] { "Hiyori.model3.json", "expressions/smile.exp3.json", "expressions/angry.exp3.json",
                "motions/idle_01.motion3.json", "motions/idle_02.motion3.json", "motions/tap_01.motion3.json", "motions/head_01.motion3.json" };
            var m = CharacterAutoMapper.Build(Standard(), "Hiyori.model3.json", files, "Hiyori");
            Assert.AreEqual("Hiyori", m.displayName);
            Assert.AreEqual("expressions/smile.exp3.json", m.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("expressions/angry.exp3.json", m.ExpressionFor(EmotionSlots.Angry));
            Assert.AreEqual("", m.ExpressionFor(EmotionSlots.Sad));
            Assert.AreEqual("", m.ExpressionFor(EmotionSlots.Loading));
            CollectionAssert.AreEqual(new[] { "motions/idle_01.motion3.json", "motions/idle_02.motion3.json" }, m.idleMotions);
            CollectionAssert.AreEquivalent(new[] { "motions/tap_01.motion3.json", "motions/head_01.motion3.json" }, m.touchMotions);
            Assert.AreEqual(2, m.partGroups.Length);
            Assert.AreEqual("Head", m.partGroups[0].name);
            CollectionAssert.AreEqual(new[] { "HitAreaHead" }, m.partGroups[0].drawableIdPrefixes);
            CollectionAssert.AreEqual(new[] { "motions/head_01.motion3.json" }, m.partGroups[0].motions);
            Assert.AreEqual("Body", m.partGroups[1].name);
            CollectionAssert.AreEqual(new[] { "motions/tap_01.motion3.json" }, m.partGroups[1].motions);   // "TapBody" = Tap+Name 규칙
            Assert.IsFalse(m.hasLookParameters);                    // 자동 매핑은 파라미터 재정의를 만들지 않는다
        }

        [Test]
        public void LuciaStyle_NoModel3Entries_ScansFolder_AndMatchesKoreanNames()
        {
            var info = new Model3Info { Moc = "m.moc3", EyeBlinkIds = new[] { "ParamEyeLOpen" } };
            var files = new[] { "m.model3.json", "하트눈.exp3.json", "경멸.exp3.json", "빠직.exp3.json", "해킹중.exp3.json", "talk.exp3.json",
                "motion2.motion3.json", "motion1.motion3.json", "돌아가기.motion3.json" };
            var m = CharacterAutoMapper.Build(info, "m.model3.json", files, "멜리사3");
            Assert.AreEqual("하트눈.exp3.json", m.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("경멸.exp3.json", m.ExpressionFor(EmotionSlots.Sad));
            Assert.AreEqual("빠직.exp3.json", m.ExpressionFor(EmotionSlots.Angry));
            Assert.AreEqual("해킹중.exp3.json", m.ExpressionFor(EmotionSlots.Loading));
            // 그룹도 키워드도 없음 → 전체 모션이 대기, 터치 = 대기와 동일. 정렬은 서수(결정적).
            CollectionAssert.AreEqual(new[] { "motion1.motion3.json", "motion2.motion3.json", "돌아가기.motion3.json" }, m.idleMotions);
            CollectionAssert.AreEqual(m.idleMotions, m.touchMotions);
            Assert.AreEqual(0, m.partGroups.Length);
        }

        [Test]
        public void Irregular_NoKeywords_LeavesSlotsEmpty_AllMotionsIdle()
        {
            var info = new Model3Info { Moc = "m.moc3" };
            var files = new[] { "m.model3.json", "exp_a.exp3.json", "exp_b.exp3.json", "mtn_1.motion3.json" };
            var m = CharacterAutoMapper.Build(info, "m.model3.json", files, "X");
            foreach (var slot in EmotionSlots.All) Assert.AreEqual("", m.ExpressionFor(slot), slot);
            CollectionAssert.AreEqual(new[] { "mtn_1.motion3.json" }, m.idleMotions);
            CollectionAssert.AreEqual(new[] { "mtn_1.motion3.json" }, m.touchMotions);
        }

        [Test]
        public void OneFile_ClaimedByOneSlotOnly_InSlotOrder()
        {
            var info = new Model3Info { Moc = "m.moc3" };
            var files = new[] { "m.model3.json", "happy_sad.exp3.json" };   // Happy 선점 → Sad 비어야
            var m = CharacterAutoMapper.Build(info, "m.model3.json", files, "X");
            Assert.AreEqual("happy_sad.exp3.json", m.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("", m.ExpressionFor(EmotionSlots.Sad));
        }

        [Test]
        public void FilenameKeywords_SplitIdleAndTouch_WhenNoGroups()
        {
            var info = new Model3Info { Moc = "m.moc3" };
            var files = new[] { "m.model3.json", "idle_a.motion3.json", "tap_b.motion3.json", "other.motion3.json" };
            var m = CharacterAutoMapper.Build(info, "m.model3.json", files, "X");
            CollectionAssert.AreEqual(new[] { "idle_a.motion3.json" }, m.idleMotions);
            CollectionAssert.AreEqual(new[] { "tap_b.motion3.json" }, m.touchMotions);
        }
    }
}
```

- [ ] **Step 2: 실행 → 실패 확인**

- [ ] **Step 3: 구현**

```csharp
using System;
using System.Collections.Generic;
using System.Linq;

namespace ProjectLucia.Characters
{
    /// <summary>
    /// 초기 매니페스트 자동 생성(스펙 §3.2). 순수·결정적: 같은 입력이면 같은 출력.
    /// 후보 = model3 항목 ∪ 폴더 스캔(*.exp3.json / *.motion3.json), 서수 정렬.
    /// </summary>
    public static class CharacterAutoMapper
    {
        static readonly Dictionary<string, string[]> SlotKeywords = new Dictionary<string, string[]>
        {
            { EmotionSlots.Happy,   new[] { "happy", "smile", "joy", "love", "heart", "기쁨", "웃음", "하트", "행복" } },
            { EmotionSlots.Sad,     new[] { "sad", "cry", "tear", "슬픔", "울", "경멸", "우울" } },
            { EmotionSlots.Angry,   new[] { "angry", "anger", "mad", "rage", "화", "분노", "빠직" } },
            { EmotionSlots.Loading, new[] { "loading", "think", "wait", "busy", "hack", "생각", "로딩", "해킹", "대기" } },
        };
        static readonly string[] IdleFileKeywords = { "idle", "wait", "breath", "대기", "기본" };
        static readonly string[] TouchFileKeywords = { "tap", "touch", "click", "터치", "반응" };
        static readonly string[] TouchGroupPrefixes = { "tap", "touch", "flick", "pinch" };

        public static CharacterManifest Build(Model3Info info, string model3RelativePath, IEnumerable<string> folderFilesRelative, string displayName)
        {
            info = info ?? new Model3Info();
            var files = (folderFilesRelative ?? Array.Empty<string>()).Select(CharacterPaths.NormalizeRelative)
                .Where(f => !string.IsNullOrEmpty(f)).Distinct(StringComparer.Ordinal).OrderBy(f => f, StringComparer.Ordinal).ToList();

            var m = new CharacterManifest
            {
                displayName = displayName ?? "",
                model3 = CharacterPaths.NormalizeRelative(model3RelativePath),
            };

            // 1) 후보 수집
            var expCandidates = new List<(string name, string file)>();
            foreach (var e in info.Expressions) expCandidates.Add((e.Name, e.File));
            foreach (var f in files.Where(f => f.EndsWith(".exp3.json", StringComparison.OrdinalIgnoreCase)))
                if (!expCandidates.Any(c => c.file == f)) expCandidates.Add(("", f));

            var motionCandidates = new List<string>();
            foreach (var g in info.MotionGroups) foreach (var f in g.Files) if (!motionCandidates.Contains(f)) motionCandidates.Add(f);
            foreach (var f in files.Where(f => f.EndsWith(".motion3.json", StringComparison.OrdinalIgnoreCase)))
                if (!motionCandidates.Contains(f)) motionCandidates.Add(f);

            // 2) 표정 슬롯 — 슬롯 순서대로, 파일은 한 슬롯에만(선점)
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var slot in EmotionSlots.All)
            {
                var kws = SlotKeywords[slot];
                foreach (var c in expCandidates)
                {
                    if (used.Contains(c.file)) continue;
                    var key = (Stem(c.file) + " " + (c.name ?? "")).ToLowerInvariant();
                    if (kws.Any(k => key.Contains(k))) { m.SetExpression(slot, c.file); used.Add(c.file); break; }
                }
            }

            // 3) 대기 모션
            var idleGroup = info.MotionGroups.FirstOrDefault(g => string.Equals(g.Name, "Idle", StringComparison.OrdinalIgnoreCase));
            List<string> idle;
            if (idleGroup != null && idleGroup.Files.Count > 0) idle = new List<string>(idleGroup.Files);
            else
            {
                idle = motionCandidates.Where(f => HasKeyword(f, IdleFileKeywords)).ToList();
                if (idle.Count == 0) idle = new List<string>(motionCandidates);
            }

            // 4) 터치 모션
            var touch = new List<string>();
            foreach (var g in info.MotionGroups)
                if (TouchGroupPrefixes.Any(p => g.Name.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                    foreach (var f in g.Files) if (!touch.Contains(f)) touch.Add(f);
            if (touch.Count == 0)
            {
                touch = motionCandidates.Where(f => HasKeyword(f, TouchFileKeywords)).ToList();
                if (touch.Count == 0) touch = new List<string>(idle);
            }
            m.idleMotions = idle.ToArray();
            m.touchMotions = touch.ToArray();

            // 5) 파츠 그룹 — HitAreas 기준, Tap@Name/TapName/TouchName 그룹 매칭
            var groups = new List<PartGroup>();
            foreach (var h in info.HitAreas)
            {
                var pg = new PartGroup { name = h.Name, drawableIdPrefixes = new[] { h.Id } };
                var motions = new List<string>();
                foreach (var g in info.MotionGroups)
                {
                    var n = g.Name;
                    if (n.Equals("Tap@" + h.Name, StringComparison.OrdinalIgnoreCase)
                        || n.Equals("Tap" + h.Name, StringComparison.OrdinalIgnoreCase)
                        || n.Equals("Touch" + h.Name, StringComparison.OrdinalIgnoreCase))
                        foreach (var f in g.Files) if (!motions.Contains(f)) motions.Add(f);
                }
                pg.motions = motions.ToArray();
                groups.Add(pg);
            }
            m.partGroups = groups.ToArray();
            return m;
        }

        static string Stem(string relPath)
        {
            var name = relPath;
            int slash = name.LastIndexOf('/');
            if (slash >= 0) name = name.Substring(slash + 1);
            foreach (var ext in new[] { ".exp3.json", ".motion3.json" })
                if (name.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) return name.Substring(0, name.Length - ext.Length);
            return name;
        }

        static bool HasKeyword(string relPath, string[] keywords)
        {
            var key = Stem(relPath).ToLowerInvariant();
            return keywords.Any(k => key.Contains(k));
        }
    }
}
```

- [ ] **Step 4: 실행 → PASS, 커밋**
```bash
git add Assets/Scripts/ProjectLucia/Characters/CharacterAutoMapper.cs Assets/Tests/EditMode/Characters/CharacterAutoMapperTests.cs
git commit -m "feat(client): CharacterAutoMapper — model3 그룹·폴더 스캔·이름 휴리스틱 자동 매핑

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

### Task 7: `MotionClipData` — motion3.json → 커브 데이터

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Characters/Motion/MotionClipData.cs`
- Test: `Assets/Tests/EditMode/Characters/MotionClipDataTests.cs`

- [ ] **Step 1: 실패 테스트**

```csharp
using System.IO;
using NUnit.Framework;
using ProjectLucia.Characters.Motion;

namespace ProjectLucia.Characters.Tests
{
    public class MotionClipDataTests
    {
        public const string TinyMotion = @"{
  ""Version"": 3,
  ""Meta"": { ""Duration"": 2.0, ""Fps"": 30.0, ""Loop"": true, ""AreBeziersRestricted"": true, ""CurveCount"": 4, ""TotalSegmentCount"": 4, ""TotalPointCount"": 8, ""UserDataCount"": 0, ""TotalUserDataSize"": 0 },
  ""Curves"": [
    { ""Target"": ""Parameter"",   ""Id"": ""ParamAngleX"", ""Segments"": [0, 0, 0, 2, 1] },
    { ""Target"": ""PartOpacity"", ""Id"": ""PartArm"",     ""Segments"": [0, 1, 0, 2, 0], ""FadeInTime"": 0.5 },
    { ""Target"": ""Model"",       ""Id"": ""Opacity"",     ""Segments"": [0, 1, 0, 2, 1] },
    { ""Target"": ""Model"",       ""Id"": ""EyeBlink"",    ""Segments"": [0, 1, 0, 2, 1] }
  ]
}";

        [Test]
        public void FromMotion3Json_ParsesMetaCurvesAndKinds()
        {
            var clip = MotionClipData.FromMotion3Json(TinyMotion, "tiny");
            Assert.AreEqual("tiny", clip.Name);
            Assert.AreEqual(2f, clip.Length, 1e-5f);
            Assert.IsTrue(clip.Loop);
            Assert.AreEqual(1f, clip.FadeInTime, 1e-5f);    // Meta 미지정 → SDK 기본 1.0
            Assert.AreEqual(1f, clip.FadeOutTime, 1e-5f);
            Assert.AreEqual(4, clip.CurveCount);
            Assert.AreEqual(MotionCurveKind.Parameter, clip.Kinds[0]);
            Assert.AreEqual(MotionCurveKind.PartOpacity, clip.Kinds[1]);
            Assert.AreEqual(MotionCurveKind.ModelOpacity, clip.Kinds[2]);
            Assert.AreEqual(MotionCurveKind.Ignored, clip.Kinds[3]);   // EyeBlink는 무시(스펙 §5.1)
            Assert.AreEqual(0.5f, clip.Curves[0].Evaluate(1f), 1e-4f);  // 선형 0→1
            Assert.AreEqual(-1f, clip.FadeIns[0]);
            Assert.AreEqual(0.5f, clip.FadeIns[1], 1e-5f);
            Assert.AreEqual(-1f, clip.FadeOuts[1]);
        }

        [Test]
        public void FromMotion3Json_Garbage_ReturnsNull()
        {
            Assert.IsNull(MotionClipData.FromMotion3Json("", "x"));
        }

        [Test]
        public void Lucia_Motion1_MatchesImportedFadeAsset()
        {
            LuciaPack.RequireOrIgnore();
            var clip = MotionClipData.FromMotion3Json(File.ReadAllText(Path.Combine(LuciaPack.Dir, "motion1.motion3.json")), "motion1");
            Assert.AreEqual(6.07f, clip.Length, 1e-3f);          // motion1.fade.asset MotionLength: 6.07
            Assert.AreEqual(1f, clip.FadeInTime, 1e-5f);         // FadeInTime: 1
            Assert.AreEqual(1f, clip.FadeOutTime, 1e-5f);        // FadeOutTime: 1
            Assert.IsTrue(clip.Loop);
            Assert.Greater(clip.CurveCount, 100);
        }
    }
}
```

- [ ] **Step 2: 실행 → 실패 확인**

- [ ] **Step 3: 구현**

`Assets/Scripts/ProjectLucia/Characters/Motion/MotionClipData.cs`:
```csharp
using Live2D.Cubism.Framework.Json;
using UnityEngine;

namespace ProjectLucia.Characters.Motion
{
    public enum MotionCurveKind { Parameter, PartOpacity, ModelOpacity, Ignored }

    /// <summary>
    /// motion3.json 1개의 재생 데이터. AnimationClip을 만들지 않는다(빌드에서 legacy 강제 → Playables 불가).
    /// 커브 변환은 SDK CubismMotion3Json.ConvertCurveSegmentsToKeyframes 그대로 — 임포터가 만든 .fade.asset과 동일 값.
    /// Model/EyeBlink·Model/LipSync는 현재 앱에서도 AutoEyeBlinkInput/AudioMouthInput의 LateUpdate가 덮어써 무효 → Ignored.
    /// </summary>
    public sealed class MotionClipData
    {
        public string Name = "";
        public float Length;          // Meta.Duration
        public bool Loop;             // Meta.Loop
        public float FadeInTime = 1f; // Meta 미지정(-1) → 1.0 (SDK CubismFadeMotionData.CreateInstance와 동일)
        public float FadeOutTime = 1f;
        public string[] Ids = new string[0];
        public MotionCurveKind[] Kinds = new MotionCurveKind[0];
        public AnimationCurve[] Curves = new AnimationCurve[0];
        public float[] FadeIns = new float[0];   // 커브별 페이드(-1 = 미지정)
        public float[] FadeOuts = new float[0];

        public int CurveCount => Ids.Length;

        public static MotionClipData FromMotion3Json(string json, string name)
        {
            CubismMotion3Json m;
            try { m = CubismMotion3Json.LoadFrom(json); }
            catch (System.Exception) { return null; }
            if (m == null || m.Curves == null) return null;

            var clip = new MotionClipData
            {
                Name = name ?? "",
                Length = m.Meta.Duration,
                Loop = m.Meta.Loop,
                FadeInTime = m.Meta.FadeInTime < 0f ? 1f : m.Meta.FadeInTime,
                FadeOutTime = m.Meta.FadeOutTime < 0f ? 1f : m.Meta.FadeOutTime,
                Ids = new string[m.Curves.Length],
                Kinds = new MotionCurveKind[m.Curves.Length],
                Curves = new AnimationCurve[m.Curves.Length],
                FadeIns = new float[m.Curves.Length],
                FadeOuts = new float[m.Curves.Length],
            };
            for (int i = 0; i < m.Curves.Length; i++)
            {
                var c = m.Curves[i];
                clip.Ids[i] = c.Id ?? "";
                clip.Kinds[i] = c.Target == "Parameter" ? MotionCurveKind.Parameter
                    : c.Target == "PartOpacity" ? MotionCurveKind.PartOpacity
                    : (c.Target == "Model" && c.Id == "Opacity") ? MotionCurveKind.ModelOpacity
                    : MotionCurveKind.Ignored;
                clip.Curves[i] = new AnimationCurve(CubismMotion3Json.ConvertCurveSegmentsToKeyframes(c.Segments ?? new float[0]));
                clip.FadeIns[i] = c.FadeInTime < 0f ? -1f : c.FadeInTime;
                clip.FadeOuts[i] = c.FadeOutTime < 0f ? -1f : c.FadeOutTime;
            }
            return clip;
        }
    }
}
```

- [ ] **Step 4: 실행 → PASS, 커밋**
```bash
git add Assets/Scripts/ProjectLucia/Characters/Motion/MotionClipData.cs Assets/Tests/EditMode/Characters/MotionClipDataTests.cs
git commit -m "feat(client): MotionClipData — motion3.json 커브·페이드 메타 파싱(SDK 변환기 재사용)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

### Task 8: `MotionPlayer` — 우선순위·페이드·블렌딩 상태 기계(순수)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Characters/Motion/MotionPlayer.cs`
- Test: `Assets/Tests/EditMode/Characters/MotionPlayerTests.cs`

의미론(스펙 §5.2, SDK `CubismMotionLayer`+`CubismFadeController` 판독 결과): 큐에 2개 이상이고 최신 항목이 페이드인 중일 때만 가중 블렌딩, 그 외엔 최신 항목의 커브 원값을 그대로 기록(마지막 프레임 유지). 페이드 가중치는 `CubismFadeMath.GetEasingSine`.

- [ ] **Step 1: 실패 테스트**

```csharp
using System.Collections.Generic;
using NUnit.Framework;
using ProjectLucia.Characters.Motion;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
{
    public class MotionPlayerTests
    {
        sealed class FakeTarget : IMotionTarget
        {
            public readonly Dictionary<string, float> Params = new Dictionary<string, float>();
            public readonly Dictionary<string, float> Parts = new Dictionary<string, float>();
            public float ModelOpacity { get; set; } = 1f;
            public bool TryGetParameter(string id, out float v) => Params.TryGetValue(id, out v);
            public void SetParameter(string id, float v) => Params[id] = v;
            public bool TryGetPartOpacity(string id, out float v) => Parts.TryGetValue(id, out v);
            public void SetPartOpacity(string id, float v) => Parts[id] = v;
        }

        /// <summary>파라미터 1개(선형 0→1, 길이 2s)·파츠 1개(상수 c)·모델 불투명도(상수 c) 클립.</summary>
        static MotionClipData Clip(string name, float length, float constant, bool loop = false, float fadeIn = 1f, float fadeOut = 1f, float paramFadeIn = -1f)
        {
            return new MotionClipData
            {
                Name = name, Length = length, Loop = loop, FadeInTime = fadeIn, FadeOutTime = fadeOut,
                Ids = new[] { "P", "PartA", "Opacity" },
                Kinds = new[] { MotionCurveKind.Parameter, MotionCurveKind.PartOpacity, MotionCurveKind.ModelOpacity },
                Curves = new[] { AnimationCurve.Linear(0f, 0f, length, 1f), AnimationCurve.Constant(0f, length, constant), AnimationCurve.Constant(0f, length, constant) },
                FadeIns = new[] { paramFadeIn, -1f, -1f },
                FadeOuts = new[] { -1f, -1f, -1f },
            };
        }

        static FakeTarget Target() { var t = new FakeTarget(); t.Params["P"] = 0f; t.Parts["PartA"] = 0f; return t; }

        [Test]
        public void Play_RefusesLowerOrEqualPriority_ForceAlwaysWins()
        {
            var p = new MotionPlayer();
            Assert.IsTrue(p.Play(Clip("a", 2f, 0f), MotionPriority.Normal, false, 1f, 0f));
            Assert.IsFalse(p.Play(Clip("b", 2f, 0f), MotionPriority.Idle, false, 1f, 0.1f));
            Assert.IsFalse(p.Play(Clip("c", 2f, 0f), MotionPriority.Normal, false, 1f, 0.1f));
            Assert.IsTrue(p.Play(Clip("d", 2f, 0f), MotionPriority.Force, false, 1f, 0.1f));
            Assert.AreEqual((int)MotionPriority.Force, p.CurrentPriority);
            Assert.IsFalse(p.Play(null, MotionPriority.Force, false, 1f, 0.2f));
        }

        [Test]
        public void SingleMotion_WritesRawCurveValue_NoFadeIn()
        {
            var p = new MotionPlayer(); var t = Target();
            p.Play(Clip("a", 2f, 0.7f), MotionPriority.Force, false, 1f, 10f);
            p.Update(10.5f, t);
            Assert.AreEqual(0.25f, t.Params["P"], 1e-4f);        // 선형 0→1 @0.5/2 — 페이드인 없이 원값
            Assert.AreEqual(0.7f, t.Parts["PartA"], 1e-4f);
            Assert.AreEqual(0.7f, t.ModelOpacity, 1e-4f);
        }

        [Test]
        public void NonLoop_HoldsLastFrame_FiresEndedOnce_ResetsPriority()
        {
            var p = new MotionPlayer(); var t = Target(); int ended = 0; p.MotionEnded += _ => ended++;
            p.Play(Clip("a", 2f, 0f), MotionPriority.Force, false, 1f, 0f);
            p.Update(3f, t); p.Update(4f, t);
            Assert.AreEqual(1f, t.Params["P"], 1e-4f);            // 마지막 프레임 유지
            Assert.AreEqual(1, ended);
            Assert.AreEqual(0, p.CurrentPriority);
            Assert.IsTrue(p.Play(Clip("b", 2f, 0f), MotionPriority.Idle, false, 1f, 4f));   // 종료 후엔 Idle도 수락
        }

        [Test]
        public void Loop_WrapsCurveTime()
        {
            var p = new MotionPlayer(); var t = Target();
            p.Play(Clip("a", 2f, 0f, loop: true), MotionPriority.Force, true, 1f, 0f);
            p.Update(2.5f, t);
            Assert.AreEqual(0.25f, t.Params["P"], 1e-4f);
            p.Update(100f, t);
            Assert.AreEqual((int)MotionPriority.Force, p.CurrentPriority);   // 루프는 끝나지 않는다 → priority 유지
        }

        [Test]
        public void Speed_ScalesCurveTime_AndEndTime()
        {
            var p = new MotionPlayer(); var t = Target();
            p.Play(Clip("a", 2f, 0f), MotionPriority.Force, false, 2f, 0f);
            p.Update(0.5f, t);
            Assert.AreEqual(0.5f, t.Params["P"], 1e-4f);          // t = 0.5×2 = 1.0 → 0.5
            Assert.AreEqual(1f, p.Queue[0].EndTime, 1e-4f);      // 2/2
        }

        [Test]
        public void Interrupt_BlendsPreviousOutAndNewIn_WithEasingSine()
        {
            var p = new MotionPlayer(); var t = Target();
            var a = Clip("a", 2f, 0f); var b = Clip("b", 2f, 1f);
            // A: 파츠 상수 0, B: 파츠 상수 1. t=0 A 시작, t=1 B 시작 → A.EndTime = min(2, 1+1) = 2
            p.Play(a, MotionPriority.Force, false, 1f, 0f);
            p.Update(0.5f, t);
            p.Play(b, MotionPriority.Force, false, 1f, 1f);
            Assert.AreEqual(2f, p.Queue[0].EndTime, 1e-4f);
            p.Update(1.5f, t);
            // A: fadeIn=sine(1.5/1→clamp1)=1, fadeOut=sine((2-1.5)/1)=0.5 → wA=0.5 → part = 0 + (0-0)*0.5 = 0
            // B: fadeIn=sine(0.5)=0.5, fadeOut=sine((3-1.5)/1→1)=1 → wB=0.5 → part = 0 + (1-0)*0.5 = 0.5
            Assert.AreEqual(0.5f, t.Parts["PartA"], 1e-4f);
            Assert.AreEqual(2, p.Queue.Count);
        }

        [Test]
        public void AfterFadeIn_PreviousRemoved_AndRawWritesResume()
        {
            var p = new MotionPlayer(); var t = Target();
            p.Play(Clip("a", 2f, 0f), MotionPriority.Force, false, 1f, 0f);
            p.Play(Clip("b", 2f, 1f), MotionPriority.Force, false, 1f, 1f);
            p.Update(2.5f, t);   // B elapsed 1.5 > FadeIn 1 → 비페이드; A.EndTime 2 < 2.5 → 제거
            Assert.AreEqual(1, p.Queue.Count);
            Assert.AreEqual("b", p.Queue[0].Clip.Name);
            Assert.AreEqual(1f, t.Parts["PartA"], 1e-4f);
        }

        [Test]
        public void PerCurveFadeIn_KeepsFadingLonger_AndUsesOwnWeight()
        {
            var p = new MotionPlayer(); var t = Target();
            p.Play(Clip("a", 2f, 0f), MotionPriority.Force, false, 1f, 0f);
            p.Play(Clip("b", 4f, 1f, fadeIn: 0.5f, paramFadeIn: 2f), MotionPriority.Force, false, 1f, 1f);
            // t=2.0: B elapsed 1.0 > FadeIn 0.5 이지만 파라미터 P의 fadeIn 2s 조건(elapsed<=2)으로 여전히 페이드 상태
            p.Update(2f, t);
            Assert.AreEqual(2, p.Queue.Count);
            // P(선형): A(끝값 1, elapsed 2 → curve 1, wA: fadeIn 1 × fadeOut sine((2-2)/1)=0 → 0) → P stays 0
            //          B: 커브별 fadeIn: sine(1.0/2)=0.5, fadeOut 없음(-1→모션 fadeOut 가중치=sine((5-2)/1→1)=1) → 0 + (0.25-0)*0.5 = 0.125
            Assert.AreEqual(0.125f, t.Params["P"], 1e-4f);
        }

        [Test]
        public void StopAll_ClearsQueue_AndPriority()
        {
            var p = new MotionPlayer(); var t = Target();
            p.Play(Clip("a", 2f, 0.3f), MotionPriority.Force, false, 1f, 0f);
            p.Update(0.5f, t);
            p.StopAll();
            Assert.AreEqual(0, p.Queue.Count);
            Assert.AreEqual(0, p.CurrentPriority);
            p.Update(1f, t);
            Assert.AreEqual(0.3f, t.Parts["PartA"], 1e-4f);      // 아무도 쓰지 않음 → 값 유지
        }

        [Test]
        public void UnknownIds_AreSkipped()
        {
            var p = new MotionPlayer(); var t = new FakeTarget();  // "P"/"PartA" 없음
            p.Play(Clip("a", 2f, 0.3f), MotionPriority.Force, false, 1f, 0f);
            p.Update(0.5f, t);
            Assert.IsFalse(t.Params.ContainsKey("P"));
            Assert.AreEqual(0.3f, t.ModelOpacity, 1e-4f);
        }
    }
}
```

- [ ] **Step 2: 실행 → 실패 확인**

- [ ] **Step 3: 구현**

`Assets/Scripts/ProjectLucia/Characters/Motion/MotionPlayer.cs`:
```csharp
using System;
using System.Collections.Generic;
using Live2D.Cubism.Framework.MotionFade;
using UnityEngine;

namespace ProjectLucia.Characters.Motion
{
    /// <summary>MotionPlayer가 값을 읽고 쓰는 대상. 미지 ID는 TryGet=false → 건너뜀.</summary>
    public interface IMotionTarget
    {
        bool TryGetParameter(string id, out float value);
        void SetParameter(string id, float value);
        bool TryGetPartOpacity(string id, out float value);
        void SetPartOpacity(string id, float value);
        float ModelOpacity { get; set; }
    }

    /// <summary>SDK CubismMotionPriority와 동일 값(None 0 / Idle 1 / Normal 2 / Force 3).</summary>
    public enum MotionPriority { None = 0, Idle = 1, Normal = 2, Force = 3 }

    /// <summary>
    /// SDK CubismMotionLayer(큐·EndTime·우선순위) + CubismFadeController.UpdateFade(가중 블렌딩)를
    /// Playables 없이 재현한 순수 상태 기계(스펙 §5.2). 시각(now)은 호출자가 주입 — 단위 테스트 가능.
    /// </summary>
    public sealed class MotionPlayer
    {
        public sealed class Playing
        {
            public MotionClipData Clip;
            public float StartTime;
            public float EndTime;   // <0 = 무한(루프)
            public float Speed = 1f;
            public bool Loop;
        }

        readonly List<Playing> _queue = new List<Playing>();
        bool _finished;

        public IReadOnlyList<Playing> Queue => _queue;
        public int CurrentPriority { get; private set; }
        public bool IsPlaying => _queue.Count > 0 && !_finished;
        public event Action<MotionClipData> MotionEnded;

        public bool Play(MotionClipData clip, MotionPriority priority, bool loop, float speed, float now)
        {
            if (clip == null) return false;
            int p = (int)priority;
            // SDK CubismMotionController.PlayAnimation: 현재 우선순위 이하이면 거부, Force는 항상 통과
            if (CurrentPriority >= p && priority != MotionPriority.Force) return false;
            if (speed <= 0f) speed = 1f;

            if (_queue.Count > 0)
            {
                // SDK CubismMotionLayer.PlayAnimation: 직전 항목의 종료를 페이드아웃 길이만큼으로 당긴다
                var prev = _queue[_queue.Count - 1];
                float newEnd = now + prev.Clip.FadeOutTime;
                if (prev.EndTime < 0f || newEnd < prev.EndTime) prev.EndTime = newEnd;
                if (prev.Loop && prev.Clip.Length > 0f)
                    while (prev.StartTime + prev.Clip.Length < now) prev.StartTime += prev.Clip.Length;
            }

            _queue.Add(new Playing
            {
                Clip = clip, StartTime = now, Speed = speed, Loop = loop,
                EndTime = loop ? -1f : now + clip.Length / speed,
            });
            CurrentPriority = p;
            _finished = false;
            return true;
        }

        /// <summary>SDK StopAllAnimation과 동일 — 즉시 정지, 페이드 없음, 값은 그대로 남는다.</summary>
        public void StopAll()
        {
            _queue.Clear();
            CurrentPriority = 0;
            _finished = false;
        }

        public void Update(float now, IMotionTarget target)
        {
            if (_queue.Count == 0 || target == null) return;
            var latest = _queue[_queue.Count - 1];
            float latestElapsed = now - latest.StartTime;
            bool fading = _queue.Count > 1 && IsFadingIn(latest, latestElapsed);

            if (!fading)
            {
                // SDK CubismFadeController: 비페이드 시 종료된 이전 항목 제거 → Animator(여기선 원값 기록)가 최신만 구동
                for (int j = _queue.Count - 2; j >= 0; j--)
                    if (now > _queue[j].EndTime) _queue.RemoveAt(j);
                WriteRaw(latest, latestElapsed, target);
                if (!latest.Loop && !_finished && now > latest.EndTime)
                {
                    _finished = true;
                    CurrentPriority = 0;                 // SDK OnAnimationEnd: 우선순위 리셋
                    MotionEnded?.Invoke(latest.Clip);
                }
                return;
            }

            // 페이드: 큐 순서대로 가중 블렌딩(SDK UpdateFade와 동일 수식)
            for (int i = 0; i < _queue.Count; i++)
            {
                var e = _queue[i];
                float elapsed = now - e.StartTime;
                float fadeIn = e.Clip.FadeInTime <= 0f ? 1f : CubismFadeMath.GetEasingSine(elapsed / e.Clip.FadeInTime);
                float fadeOut = (e.EndTime < 0f || e.Clip.FadeOutTime <= 0f) ? 1f
                    : CubismFadeMath.GetEasingSine((e.EndTime - now) / e.Clip.FadeOutTime);
                float endTime = e.EndTime - elapsed;      // SDK가 커브별 페이드아웃에 넘기는 값 그대로
                WriteBlended(e, elapsed, endTime, fadeIn, fadeOut, fadeIn * fadeOut, target);
            }
        }

        static bool IsFadingIn(Playing latest, float elapsed)
        {
            if (elapsed <= latest.Clip.FadeInTime) return true;
            var f = latest.Clip.FadeIns;
            for (int i = 0; i < f.Length; i++) if (f[i] >= 0f && elapsed <= f[i]) return true;
            return false;
        }

        static float CurveTime(Playing e, float elapsed)
        {
            float t = elapsed * e.Speed;
            if (e.Loop && e.Clip.Length > 0f) t %= e.Clip.Length;
            return t;   // 비루프는 AnimationCurve가 끝값을 clamp — 마지막 프레임 유지
        }

        static void WriteRaw(Playing e, float elapsed, IMotionTarget target)
        {
            float t = CurveTime(e, elapsed);
            var c = e.Clip;
            for (int i = 0; i < c.CurveCount; i++)
            {
                if (c.Kinds[i] == MotionCurveKind.Ignored) continue;
                float v = c.Curves[i].Evaluate(t);
                Write(target, c.Kinds[i], c.Ids[i], v);
            }
        }

        static void WriteBlended(Playing e, float elapsed, float endTime, float fadeIn, float fadeOut, float motionWeight, IMotionTarget target)
        {
            float t = CurveTime(e, elapsed);
            var c = e.Clip;
            for (int i = 0; i < c.CurveCount; i++)
            {
                if (c.Kinds[i] == MotionCurveKind.Ignored) continue;
                if (!Read(target, c.Kinds[i], c.Ids[i], out float current)) continue;
                float value = Evaluate(c.Curves[i], t, elapsed, endTime, fadeIn, fadeOut, c.FadeIns[i], c.FadeOuts[i], motionWeight, current);
                Write(target, c.Kinds[i], c.Ids[i], value);
            }
        }

        /// <summary>SDK CubismFadeController.Evaluate 이식(커브 시각만 t로 분리).</summary>
        static float Evaluate(AnimationCurve curve, float t, float elapsedTime, float endTime,
            float fadeInWeight, float fadeOutWeight, float parameterFadeInTime, float parameterFadeOutTime,
            float motionWeight, float currentValue)
        {
            if (curve.length <= 0) return currentValue;
            if (parameterFadeInTime < 0f && parameterFadeOutTime < 0f)
                return currentValue + (curve.Evaluate(t) - currentValue) * motionWeight;
            float fin = parameterFadeInTime < 0f ? fadeInWeight
                : (parameterFadeInTime < float.Epsilon ? 1f : CubismFadeMath.GetEasingSine(elapsedTime / parameterFadeInTime));
            float fout = parameterFadeOutTime < 0f ? fadeOutWeight
                : (parameterFadeOutTime < float.Epsilon ? 1f : CubismFadeMath.GetEasingSine(endTime / parameterFadeOutTime));
            return currentValue + (curve.Evaluate(t) - currentValue) * (fin * fout);
        }

        static bool Read(IMotionTarget target, MotionCurveKind kind, string id, out float value)
        {
            switch (kind)
            {
                case MotionCurveKind.Parameter: return target.TryGetParameter(id, out value);
                case MotionCurveKind.PartOpacity: return target.TryGetPartOpacity(id, out value);
                case MotionCurveKind.ModelOpacity: value = target.ModelOpacity; return true;
                default: value = 0f; return false;
            }
        }

        static void Write(IMotionTarget target, MotionCurveKind kind, string id, float value)
        {
            switch (kind)
            {
                case MotionCurveKind.Parameter: if (target.TryGetParameter(id, out _)) target.SetParameter(id, value); break;
                case MotionCurveKind.PartOpacity: if (target.TryGetPartOpacity(id, out _)) target.SetPartOpacity(id, value); break;
                case MotionCurveKind.ModelOpacity: target.ModelOpacity = value; break;
            }
        }
    }
}
```

- [ ] **Step 4: 실행 → PASS, 커밋**
```bash
git add Assets/Scripts/ProjectLucia/Characters/Motion/MotionPlayer.cs Assets/Tests/EditMode/Characters/MotionPlayerTests.cs
git commit -m "feat(client): MotionPlayer — SDK 모션 레이어·페이드 의미론을 Playables 없이 재현한 순수 엔진

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

### Task 9: `CharacterLibrary` — 스캔·기본 캐릭터 보장/복원·가져오기·삭제

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Characters/CharacterLibrary.cs`
- Test: `Assets/Tests/EditMode/Characters/CharacterLibraryTests.cs`

- [ ] **Step 1: 실패 테스트**

```csharp
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace ProjectLucia.Characters.Tests
{
    public class CharacterLibraryTests
    {
        string _root, _runtime, _packs, _external;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "lucia-lib-" + System.Guid.NewGuid().ToString("N"));
            _runtime = Path.Combine(_root, "Characters");
            _packs = Path.Combine(_root, "CharacterPacks");
            _external = Path.Combine(_root, "Downloads");
            Directory.CreateDirectory(_runtime); Directory.CreateDirectory(_packs); Directory.CreateDirectory(_external);
            // 동봉 기본 캐릭터(가짜: 파싱만 되면 된다)
            WriteFake(Path.Combine(_packs, "Lucia"), "lucia");
            new CharacterManifest { displayName = "Lucia", model3 = "lucia.model3.json" }.Save(Path.Combine(_packs, "Lucia"));
        }

        [TearDown]
        public void TearDown() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        static void WriteFake(string dir, string stem)
        {
            Directory.CreateDirectory(Path.Combine(dir, "tex"));
            File.WriteAllText(Path.Combine(dir, stem + ".model3.json"),
                "{\"Version\":3,\"FileReferences\":{\"Moc\":\"" + stem + ".moc3\",\"Textures\":[\"tex/t.png\"],\"Motions\":{\"Idle\":[{\"File\":\"idle.motion3.json\"}]}},\"Groups\":[]}");
            File.WriteAllBytes(Path.Combine(dir, stem + ".moc3"), new byte[] { 1, 2, 3 });
            File.WriteAllBytes(Path.Combine(dir, "tex", "t.png"), new byte[] { 1 });
            File.WriteAllText(Path.Combine(dir, "idle.motion3.json"), "{}");
            File.WriteAllText(Path.Combine(dir, "happy.exp3.json"), "{}");
        }

        CharacterLibrary Lib() => new CharacterLibrary(_runtime, _packs);

        [Test]
        public void EnsureDefault_CopiesPack_OnceOnly()
        {
            var lib = Lib();
            Assert.IsTrue(lib.EnsureDefault(out var err), err);
            Assert.IsTrue(File.Exists(Path.Combine(_runtime, "Lucia", "lucia.model3.json")));
            File.WriteAllText(Path.Combine(_runtime, "Lucia", "marker.txt"), "x");
            Assert.IsTrue(lib.EnsureDefault(out err));
            Assert.IsTrue(File.Exists(Path.Combine(_runtime, "Lucia", "marker.txt")));   // 이미 있으면 건드리지 않음
        }

        [Test]
        public void RestoreDefault_OverwritesRuntimeCopy()
        {
            var lib = Lib(); lib.EnsureDefault(out _);
            File.WriteAllText(Path.Combine(_runtime, "Lucia", "marker.txt"), "x");
            Assert.IsTrue(lib.RestoreDefault(out var err), err);
            Assert.IsFalse(File.Exists(Path.Combine(_runtime, "Lucia", "marker.txt")));
            Assert.IsTrue(File.Exists(Path.Combine(_runtime, "Lucia", CharacterManifest.FileName)));
        }

        [Test]
        public void Scan_ListsFolders_AutoCreatesManifestWhenMissing_SkipsJunk()
        {
            var lib = Lib(); lib.EnsureDefault(out _);
            WriteFake(Path.Combine(_runtime, "Manual"), "m");        // 매니페스트 없이 수동 배치
            Directory.CreateDirectory(Path.Combine(_runtime, "Empty"));
            var entries = lib.Scan();
            CollectionAssert.AreEquivalent(new[] { "Lucia", "Manual" }, entries.Select(e => e.Id));
            var manual = entries.First(e => e.Id == "Manual");
            Assert.AreEqual("m.model3.json", manual.Manifest.model3);
            Assert.IsTrue(File.Exists(Path.Combine(_runtime, "Manual", CharacterManifest.FileName)));
            CollectionAssert.AreEqual(new[] { "idle.motion3.json" }, manual.Manifest.idleMotions);
            Assert.AreEqual("happy.exp3.json", manual.Manifest.ExpressionFor(EmotionSlots.Happy));
        }

        [Test]
        public void Import_CopiesFolder_Automaps_AndSuffixesOnConflict()
        {
            var lib = Lib(); lib.EnsureDefault(out _);
            var src = Path.Combine(_external, "Hiyori"); WriteFake(src, "hiyori");
            var r1 = lib.Import(Path.Combine(src, "hiyori.model3.json"));
            Assert.IsTrue(r1.Success, r1.Error);
            Assert.AreEqual("Hiyori", r1.Entry.Id);
            Assert.IsTrue(File.Exists(Path.Combine(_runtime, "Hiyori", "tex", "t.png")));
            Assert.AreEqual("hiyori", r1.Entry.Manifest.displayName);
            var r2 = lib.Import(Path.Combine(src, "hiyori.model3.json"));
            Assert.IsTrue(r2.Success, r2.Error);
            Assert.AreEqual("Hiyori_2", r2.Entry.Id);
        }

        [Test]
        public void Import_RejectsMissingMoc_AndLeavesNoResidue()
        {
            var lib = Lib();
            var src = Path.Combine(_external, "Broken"); WriteFake(src, "b");
            File.Delete(Path.Combine(src, "b.moc3"));
            var r = lib.Import(Path.Combine(src, "b.model3.json"));
            Assert.IsFalse(r.Success);
            StringAssert.Contains("moc3", r.Error);
            Assert.IsFalse(Directory.Exists(Path.Combine(_runtime, "Broken")));
        }

        [Test]
        public void Import_RejectsSourceInsideRuntimeRoot()
        {
            var lib = Lib(); lib.EnsureDefault(out _);
            var r = lib.Import(Path.Combine(_runtime, "Lucia", "lucia.model3.json"));
            Assert.IsFalse(r.Success);
        }

        [Test]
        public void Delete_RefusesDefault_AndOutsideRoot_DeletesOthers()
        {
            var lib = Lib(); lib.EnsureDefault(out _);
            WriteFake(Path.Combine(_runtime, "Gone"), "g");
            Assert.IsFalse(lib.Delete(CharacterPaths.DefaultId, out var err)); Assert.IsNotEmpty(err);
            Assert.IsFalse(lib.Delete("..", out err));
            Assert.IsTrue(lib.Delete("Gone", out err), err);
            Assert.IsFalse(Directory.Exists(Path.Combine(_runtime, "Gone")));
        }

        [Test]
        public void Get_ReturnsEntry_WithRelativeFileList()
        {
            var lib = Lib(); lib.EnsureDefault(out _);
            var e = lib.Get("Lucia");
            Assert.IsNotNull(e);
            Assert.IsTrue(CharacterPaths.IsInside(_runtime, e.Dir));
            Assert.AreEqual("Lucia", Path.GetFileName(e.Dir));
            CollectionAssert.Contains(CharacterLibrary.RelativeFiles(e.Dir).ToList(), "tex/t.png");
            Assert.IsNull(lib.Get("Nope"));
        }
    }
}
```

- [ ] **Step 2: 실행 → 실패 확인**

- [ ] **Step 3: 구현**

`Assets/Scripts/ProjectLucia/Characters/CharacterLibrary.cs`:
```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ProjectLucia.Characters
{
    public sealed class CharacterEntry
    {
        public string Id = "";
        public string Dir = "";
        public CharacterManifest Manifest;
        public readonly List<string> Warnings = new List<string>();
        public string DisplayName => string.IsNullOrEmpty(Manifest?.displayName) ? Id : Manifest.displayName;
        public bool IsDefault => Id == CharacterPaths.DefaultId;
    }

    public sealed class ImportResult
    {
        public bool Success;
        public string Error = "";
        public CharacterEntry Entry;
        public static ImportResult Fail(string e) => new ImportResult { Success = false, Error = e };
    }

    /// <summary>
    /// Characters/(런타임)·CharacterPacks/(동봉 원본) 폴더 관리(스펙 §6). 폴더명 = 캐릭터 ID.
    /// 파일 조작은 항상 RuntimeRoot 안에서만 — 경로 탈출은 CharacterPaths.IsInside로 차단.
    /// </summary>
    public sealed class CharacterLibrary
    {
        public string RuntimeRoot { get; }
        public string PackRoot { get; }

        public CharacterLibrary(string runtimeRoot, string packRoot)
        {
            RuntimeRoot = Path.GetFullPath(runtimeRoot);
            PackRoot = Path.GetFullPath(packRoot);
        }

        public static CharacterLibrary CreateDefault()
        {
            var portable = CharacterPaths.PortableRoot();
            return new CharacterLibrary(CharacterPaths.RuntimeRoot(portable), CharacterPaths.PackRootDefault());
        }

        public string DirOf(string id) => Path.Combine(RuntimeRoot, id);

        // ── 기본 캐릭터 ─────────────────────────────────────────────────────
        public bool EnsureDefault(out string error)
        {
            error = "";
            var dst = DirOf(CharacterPaths.DefaultId);
            if (Directory.Exists(dst)) return true;
            return CopyPack(dst, out error);
        }

        public bool RestoreDefault(out string error)
        {
            error = "";
            var dst = DirOf(CharacterPaths.DefaultId);
            try { if (Directory.Exists(dst)) Directory.Delete(dst, true); }
            catch (Exception e) { error = "기본 캐릭터 폴더 삭제 실패: " + e.Message; return false; }
            return CopyPack(dst, out error);
        }

        bool CopyPack(string dst, out string error)
        {
            error = "";
            var src = Path.Combine(PackRoot, CharacterPaths.DefaultId);
            if (!Directory.Exists(src)) { error = "동봉 원본 없음: " + src; return false; }
            try { CopyDirectory(src, dst); return true; }
            catch (Exception e) { error = "기본 캐릭터 복사 실패: " + e.Message; return false; }
        }

        // ── 조회 ────────────────────────────────────────────────────────────
        public List<CharacterEntry> Scan()
        {
            var list = new List<CharacterEntry>();
            if (!Directory.Exists(RuntimeRoot)) return list;
            foreach (var dir in Directory.GetDirectories(RuntimeRoot).OrderBy(d => d, StringComparer.Ordinal))
            {
                var e = Load(Path.GetFileName(dir), dir);
                if (e != null) list.Add(e);
            }
            // 기본 캐릭터를 맨 앞으로
            var def = list.FirstOrDefault(x => x.IsDefault);
            if (def != null) { list.Remove(def); list.Insert(0, def); }
            return list;
        }

        public CharacterEntry Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var dir = DirOf(id);
            if (!CharacterPaths.IsInside(RuntimeRoot, dir) || !Directory.Exists(dir)) return null;
            return Load(id, dir);
        }

        /// <summary>매니페스트가 없으면 자동 매핑으로 생성(수동 배치 폴더). model3가 없으면 캐릭터가 아니다 → null.</summary>
        CharacterEntry Load(string id, string dir)
        {
            var entry = new CharacterEntry { Id = id, Dir = dir };
            if (!CharacterManifest.TryLoad(dir, out var manifest, out var err))
            {
                var model3 = FindModel3(dir);
                if (model3 == null) return null;
                if (File.Exists(Path.Combine(dir, CharacterManifest.FileName))) entry.Warnings.Add("매니페스트 손상 → 자동 매핑으로 재생성: " + err);
                manifest = AutoMap(dir, model3);
                manifest.Save(dir);
            }
            var v = manifest.Validate(rel => File.Exists(Path.Combine(dir, rel)));
            entry.Warnings.AddRange(v.Warnings);
            if (v.Fatal)
            {
                // 매니페스트의 model3가 사라졌다 — 폴더에 다른 model3가 있으면 재매핑, 없으면 캐릭터가 아니다
                var model3 = FindModel3(dir);
                if (model3 == null) return null;
                manifest = AutoMap(dir, model3);
                manifest.Save(dir);
                entry.Warnings.Add("model3 참조가 깨져 자동 매핑으로 재생성");
            }
            entry.Manifest = manifest;
            return entry;
        }

        static string FindModel3(string dir)
        {
            var files = Directory.GetFiles(dir, "*.model3.json", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).ToArray();
            return files.Length == 0 ? null : CharacterPaths.NormalizeRelative(files[0].Substring(dir.Length + 1));
        }

        static CharacterManifest AutoMap(string dir, string model3Rel)
        {
            var info = Model3Reader.FromFile(Path.Combine(dir, model3Rel));
            var stem = Path.GetFileName(model3Rel);
            stem = stem.Substring(0, stem.Length - ".model3.json".Length);
            return CharacterAutoMapper.Build(info, model3Rel, RelativeFiles(dir), stem);
        }

        public static IEnumerable<string> RelativeFiles(string dir)
        {
            var full = Path.GetFullPath(dir);
            return Directory.GetFiles(full, "*", SearchOption.AllDirectories)
                .Select(f => CharacterPaths.NormalizeRelative(f.Substring(full.Length + 1)));
        }

        // ── 가져오기 / 삭제 ──────────────────────────────────────────────────
        public ImportResult Import(string model3Path)
        {
            if (string.IsNullOrEmpty(model3Path) || !File.Exists(model3Path)) return ImportResult.Fail("model3.json 파일이 없습니다: " + model3Path);
            if (!model3Path.EndsWith(".model3.json", StringComparison.OrdinalIgnoreCase)) return ImportResult.Fail("*.model3.json 파일을 선택하세요.");
            var srcDir = Path.GetDirectoryName(Path.GetFullPath(model3Path));
            if (CharacterPaths.IsInside(RuntimeRoot, srcDir)) return ImportResult.Fail("이미 캐릭터 폴더 안에 있는 모델입니다.");

            var info = Model3Reader.FromFile(model3Path);
            if (info == null) return ImportResult.Fail("model3.json을 해석할 수 없습니다.");
            if (string.IsNullOrEmpty(info.Moc) || !File.Exists(Path.Combine(srcDir, info.Moc))) return ImportResult.Fail("moc3 파일이 없습니다: " + info.Moc);
            foreach (var t in info.Textures)
                if (!File.Exists(Path.Combine(srcDir, t))) return ImportResult.Fail("텍스처 파일이 없습니다: " + t);

            var baseName = CharacterPaths.SafeFolderName(Path.GetFileName(srcDir));
            var id = baseName; int n = 2;
            while (Directory.Exists(DirOf(id))) id = baseName + "_" + n++;
            var dst = DirOf(id);
            if (!CharacterPaths.IsInside(RuntimeRoot, dst)) return ImportResult.Fail("대상 경로가 캐릭터 폴더 밖입니다.");

            try
            {
                CopyDirectory(srcDir, dst);
                var model3Rel = CharacterPaths.NormalizeRelative(Path.GetFileName(model3Path));
                var manifest = CharacterAutoMapper.Build(info, model3Rel, RelativeFiles(dst),
                    Path.GetFileName(model3Path).Replace(".model3.json", ""));
                manifest.Save(dst);
                var entry = Load(id, dst);
                if (entry == null) throw new IOException("복사 후 로드 실패");
                return new ImportResult { Success = true, Entry = entry };
            }
            catch (Exception e)
            {
                try { if (Directory.Exists(dst)) Directory.Delete(dst, true); } catch (Exception) { }
                return ImportResult.Fail("가져오기 실패: " + e.Message);
            }
        }

        public bool Delete(string id, out string error)
        {
            error = "";
            if (string.IsNullOrEmpty(id) || id == CharacterPaths.DefaultId) { error = "기본 캐릭터는 삭제할 수 없습니다."; return false; }
            var dir = DirOf(id);
            if (!CharacterPaths.IsInside(RuntimeRoot, dir) || Path.GetFullPath(dir) == RuntimeRoot) { error = "잘못된 캐릭터 ID: " + id; return false; }
            if (!Directory.Exists(dir)) { error = "폴더 없음: " + dir; return false; }
            try { Directory.Delete(dir, true); return true; }
            catch (Exception e) { error = "삭제 실패: " + e.Message; return false; }
        }

        public static void CopyDirectory(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (var file in Directory.GetFiles(src))
                File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), true);
            foreach (var sub in Directory.GetDirectories(src))
                CopyDirectory(sub, Path.Combine(dst, Path.GetFileName(sub)));
        }
    }
}
```

- [ ] **Step 4: 실행 → PASS, 커밋**
```bash
git add Assets/Scripts/ProjectLucia/Characters/CharacterLibrary.cs Assets/Tests/EditMode/Characters/CharacterLibraryTests.cs
git commit -m "feat(client): CharacterLibrary — 캐릭터 폴더 스캔·기본 보장/복원·가져오기·삭제

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

## 2단계 — 로더

### Task 10: settings.json v2 — `characters` 섹션·캐릭터별 상태·v1 승격

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Settings/AppSettings.cs`
- Modify: `Assets/Scripts/ProjectLucia/Settings/SettingsService.cs` (`Init`의 `UpgradeSchema` 호출, `CarryOverExternalFields`)
- Modify: `Assets/Scripts/ProjectLucia/Settings/LegacyMigration.cs` (`Migrate`가 v2 객체를 만들므로 배율·위치를 곧바로 Lucia 상태에 기록)
- Modify: `Assets/Tests/EditMode/Settings/AppSettingsTests.cs:43` (`version` 1→2)
- Test: `Assets/Tests/EditMode/Settings/CharactersSettingsTests.cs`

- [ ] **Step 1: 실패 테스트**

`Assets/Tests/EditMode/Settings/CharactersSettingsTests.cs`:
```csharp
using NUnit.Framework;
using ProjectLucia.Settings;
using UnityEngine;

namespace ProjectLucia.Settings.Tests
{
    public class CharactersSettingsTests
    {
        [Test]
        public void Defaults_Version2_CurrentIsLucia_NoStates()
        {
            var s = new AppSettings();
            Assert.AreEqual(2, s.version);
            Assert.AreEqual("Lucia", s.characters.currentId);
            Assert.AreEqual(0, s.characters.states.Count);
        }

        [Test]
        public void CharacterState_GetOrCreate_And_Find()
        {
            var s = new AppSettings();
            Assert.IsNull(s.FindCharacterState("A"));
            var st = s.CharacterState("A");
            st.scaleFactor = 1.5f;
            Assert.AreSame(st, s.CharacterState("A"));
            Assert.AreEqual(1.5f, s.FindCharacterState("A").scaleFactor);
            Assert.AreSame(s.CharacterState("Lucia"), s.CurrentCharacterState());
        }

        [Test]
        public void UpgradeSchema_MovesV1CharacterFields_IntoLuciaState()
        {
            var json = "{\"version\":1,\"character\":{\"scaleFactor\":1.25,\"hasPosition\":true,\"posX\":10,\"posY\":-5,\"posZ\":0}}";
            var s = JsonUtility.FromJson<AppSettings>(json);
            s.UpgradeSchema();
            Assert.AreEqual(2, s.version);
            var st = s.FindCharacterState("Lucia");
            Assert.IsNotNull(st);
            Assert.AreEqual(1.25f, st.scaleFactor, 1e-5f);
            Assert.IsTrue(st.hasPosition);
            Assert.AreEqual(10f, st.posX); Assert.AreEqual(-5f, st.posY);
            // 이관 후 v1 필드는 센티널로
            Assert.AreEqual(0f, s.character.scaleFactor);
            Assert.IsFalse(s.character.hasPosition);
        }

        [Test]
        public void UpgradeSchema_V1WithoutValues_CreatesNoState_AndIsIdempotent()
        {
            var s = JsonUtility.FromJson<AppSettings>("{\"version\":1}");
            s.UpgradeSchema(); s.UpgradeSchema();
            Assert.AreEqual(2, s.version);
            Assert.AreEqual(0, s.characters.states.Count);
            Assert.AreEqual("Lucia", s.characters.currentId);
        }

        [Test]
        public void Normalize_FixesNaNInStates_AndEmptyCurrentId()
        {
            var s = new AppSettings();
            var st = s.CharacterState("X");
            st.scaleFactor = float.NaN; st.hasPosition = true; st.posX = float.NaN;
            s.characters.currentId = "";
            s.Normalize();
            Assert.AreEqual(0f, st.scaleFactor);
            Assert.IsFalse(st.hasPosition);
            Assert.AreEqual("Lucia", s.characters.currentId);
        }

        [Test]
        public void CarryOver_BringsCharactersSectionByReference()
        {
            var cur = new AppSettings(); cur.characters.currentId = "B"; cur.CharacterState("B").scaleFactor = 2f;
            var draft = SettingsService.Clone(cur); draft.characters.currentId = "stale";
            SettingsService.CarryOverExternalFields(cur, draft);
            Assert.AreSame(cur.characters, draft.characters);
            Assert.AreEqual("B", draft.characters.currentId);
        }
    }
}
```
그리고 `AppSettingsTests.cs:43`의 `Assert.AreEqual(1, s.version);` → `Assert.AreEqual(2, s.version);`.

- [ ] **Step 2: 실행 → 실패 확인**

- [ ] **Step 3: 구현**

`AppSettings.cs` — `CharacterSettings` 위에 주석 보강, 새 클래스 추가, `AppSettings`에 필드·메서드 추가:

```csharp
    // CharacterSettings 안의 scaleFactor/hasPosition/posX/Y/Z 4줄 위에 주석 추가:
        // ── v1 이관용(읽기 전용) ── v2부터 캐릭터별 상태(AppSettings.characters.states)가 원본.
        // 필드는 JsonUtility가 구 파일을 읽어 UpgradeSchema로 옮기기 위해서만 남긴다. 런타임 코드는 쓰지 않는다.
        public float scaleFactor = 0f;
        public bool hasPosition = false;
        public float posX, posY, posZ;

    [Serializable]
    public class CharacterState
    {
        public string id = "";
        public float scaleFactor = 0f;      // 0 = 미설정 센티널(구 규약 유지)
        public bool hasPosition = false;
        public float posX, posY, posZ;
    }

    [Serializable]
    public class CharactersSettings
    {
        public const string DefaultId = "Lucia";
        public string currentId = DefaultId;
        public List<CharacterState> states = new List<CharacterState>();
    }
```
`AppSettings` 클래스:
```csharp
        public const int CurrentVersion = 2;
        public int version = CurrentVersion;
        // ... 기존 필드 ...
        public CharactersSettings characters = new CharactersSettings();

        public CharacterState FindCharacterState(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < characters.states.Count; i++)
                if (characters.states[i].id == id) return characters.states[i];
            return null;
        }

        /// <summary>id의 캐릭터별 상태를 찾거나 만든다(쓰기 경로).</summary>
        public CharacterState CharacterState(string id)
        {
            var found = FindCharacterState(id);
            if (found != null) return found;
            var st = new CharacterState { id = id };
            characters.states.Add(st);
            return st;
        }

        public CharacterState CurrentCharacterState() => CharacterState(characters.currentId);

        /// <summary>구 스키마 승격(멱등). v1: character.scaleFactor/pos* → characters.states["Lucia"].</summary>
        public void UpgradeSchema()
        {
            if (characters == null) characters = new CharactersSettings();
            if (version < 2)
            {
                if (character.scaleFactor != 0f || character.hasPosition)
                {
                    var st = CharacterState(CharactersSettings.DefaultId);
                    st.scaleFactor = character.scaleFactor;
                    st.hasPosition = character.hasPosition;
                    st.posX = character.posX; st.posY = character.posY; st.posZ = character.posZ;
                }
                character.scaleFactor = 0f; character.hasPosition = false;
                character.posX = character.posY = character.posZ = 0f;
                version = 2;
            }
        }
```
`Normalize()`에 추가(기존 `character.*` NaN 처리 아래):
```csharp
            if (characters == null) characters = new CharactersSettings();
            if (string.IsNullOrEmpty(characters.currentId)) characters.currentId = CharactersSettings.DefaultId;
            foreach (var st in characters.states)
            {
                if (float.IsNaN(st.scaleFactor)) st.scaleFactor = 0f;
                if (float.IsNaN(st.posX) || float.IsNaN(st.posY) || float.IsNaN(st.posZ)) st.hasPosition = false;
            }
```
`LegacyMigration.Migrate`: `new AppSettings()`는 이미 v2이므로 `s.character.scaleFactor = …`·`hasPosition/posX..` 6줄을 아래로 교체(v1 필드에 쓰면 UpgradeSchema가 옮기지 않는다):
```csharp
            var lucia = s.CharacterState(CharactersSettings.DefaultId);
            lucia.scaleFactor = src.GetFloat("Live2DScaleFactor", 0f);
            if (src.HasKey("Live2D_X") && src.HasKey("Live2D_Y") && src.HasKey("Live2D_Z"))
            {
                lucia.hasPosition = true;
                lucia.posX = src.GetFloat("Live2D_X", 0f);
                lucia.posY = src.GetFloat("Live2D_Y", 0f);
                lucia.posZ = src.GetFloat("Live2D_Z", 0f);
            }
```
(기존 `LegacyMigrationTests`가 `s.character.scaleFactor`를 단언하면 `s.FindCharacterState("Lucia").scaleFactor`로 바꾼다.)

`SettingsService.Init`: `loaded.Normalize();` 바로 앞에 `loaded.UpgradeSchema();` 추가(마이그레이션 산출물도 v1 형태이므로 동일 경로로 승격된다). `CarryOverExternalFields`의 캐릭터 5줄을 아래 1줄로 교체:
```csharp
            draft.characters = cur.characters;   // 캐릭터별 위치·배율·현재 캐릭터 — 참조 이월(창 목록과 동일 규약)
```

- [ ] **Step 4: 실행 → 전 Settings 테스트 PASS, 커밋**
```bash
git add Assets/Scripts/ProjectLucia/Settings/AppSettings.cs Assets/Scripts/ProjectLucia/Settings/SettingsService.cs Assets/Scripts/ProjectLucia/Settings/LegacyMigration.cs Assets/Tests/EditMode/Settings/
git commit -m "feat(client): settings v2 — characters 섹션·캐릭터별 위치/배율 상태·v1 승격

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

### Task 11: `CharacterTextureLoader` — PNG 디코드 + 품질 정책

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Characters/CharacterTextureLoader.cs`
- Test: `Assets/Tests/EditMode/Characters/CharacterTextureLoaderTests.cs`

- [ ] **Step 1: 실패 테스트**

```csharp
using NUnit.Framework;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
{
    public class CharacterTextureLoaderTests
    {
        static byte[] Png(int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32((byte)(i % 255), 10, 20, 255);
            t.SetPixels32(px); t.Apply();
            var bytes = t.EncodeToPNG();
            Object.DestroyImmediate(t);
            return bytes;
        }

        [Test]
        public void Original_KeepsSize_Mipmaps_ClampTrilinear()
        {
            var tex = CharacterTextureLoader.Load(Png(64), TextureQuality.Original, out var diag);
            Assert.IsNotNull(tex);
            Assert.AreEqual(64, tex.width);
            Assert.Greater(tex.mipmapCount, 1);
            Assert.AreEqual(TextureWrapMode.Clamp, tex.wrapMode);
            Assert.AreEqual(FilterMode.Trilinear, tex.filterMode);
            StringAssert.Contains("64", diag);
            Object.DestroyImmediate(tex);
        }

        [Test]
        public void Down2048_DownscalesOnlyWhenLarger()
        {
            var big = CharacterTextureLoader.Load(Png(4096), TextureQuality.Down2048, out _);
            Assert.AreEqual(2048, big.width);
            var small = CharacterTextureLoader.Load(Png(64), TextureQuality.Down2048, out _);
            Assert.AreEqual(64, small.width);
            Object.DestroyImmediate(big); Object.DestroyImmediate(small);
        }

        [Test]
        public void CompressedBC3_ProducesDxt5()
        {
            var tex = CharacterTextureLoader.Load(Png(64), TextureQuality.CompressedBC3, out _);
            Assert.AreEqual(TextureFormat.DXT5, tex.format);
            Object.DestroyImmediate(tex);
        }

        [Test]
        public void Garbage_ReturnsNull()
        {
            Assert.IsNull(CharacterTextureLoader.Load(new byte[] { 1, 2, 3 }, TextureQuality.Original, out var diag));
            Assert.IsNotEmpty(diag);
        }
    }
}
```

- [ ] **Step 2: 실행 → 실패 확인**

- [ ] **Step 3: 구현**

```csharp
using UnityEngine;

namespace ProjectLucia.Characters
{
    /// <summary>PNG 바이트 → Texture2D(스펙 §4.1-2). Original/BC3/축소 정책, Clamp·Trilinear·aniso 4.</summary>
    public static class CharacterTextureLoader
    {
        public static Texture2D Load(byte[] png, TextureQuality quality, out string diagnostics)
        {
            diagnostics = "";
            if (png == null || png.Length == 0) { diagnostics = "텍스처 데이터 없음"; return null; }
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (!tex.LoadImage(png, false)) { Object.DestroyImmediate(tex); diagnostics = "PNG 디코드 실패"; return null; }
            int srcW = tex.width, srcH = tex.height;

            int maxSize = quality == TextureQuality.Down4096 ? 4096 : quality == TextureQuality.Down2048 ? 2048 : 0;
            if (maxSize > 0 && (tex.width > maxSize || tex.height > maxSize))
            {
                var scaled = Downscale(tex, maxSize);
                Object.DestroyImmediate(tex);
                tex = scaled;
            }
            if (quality == TextureQuality.CompressedBC3)
            {
                tex.Compress(true);   // RGBA → DXT5(BC3)
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            tex.Apply(quality != TextureQuality.CompressedBC3, true);    // 밉맵 갱신(압축본은 Compress가 이미 처리) + CPU 사본 해제
            diagnostics = $"{srcW}x{srcH} → {tex.width}x{tex.height} {tex.format} ({quality}) ≈{EstimateBytes(tex) / (1024 * 1024)}MB";
            return tex;
        }

        static Texture2D Downscale(Texture2D src, int maxSize)
        {
            float k = Mathf.Min((float)maxSize / src.width, (float)maxSize / src.height);
            int w = Mathf.Max(1, Mathf.RoundToInt(src.width * k)), h = Mathf.Max(1, Mathf.RoundToInt(src.height * k));
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            Graphics.Blit(src, rt);
            RenderTexture.active = rt;
            var dst = new Texture2D(w, h, TextureFormat.RGBA32, true);
            dst.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            return dst;
        }

        /// <summary>VRAM 추정(밉맵 포함 ×4/3). 진단 표시용.</summary>
        public static long EstimateBytes(Texture2D t)
        {
            long bpp = t.format == TextureFormat.DXT5 ? 1 : 4;   // DXT5 = 1 byte/px
            return t.width * (long)t.height * bpp * 4 / 3;
        }
    }
}
```

- [ ] **Step 4: 실행 → PASS, 커밋**
```bash
git add Assets/Scripts/ProjectLucia/Characters/CharacterTextureLoader.cs Assets/Tests/EditMode/Characters/CharacterTextureLoaderTests.cs
git commit -m "feat(client): CharacterTextureLoader — PNG 디코드·품질 정책(원본/BC3/축소)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

### Task 12: `CubismMotionDriver` — 모델에 값 기록하는 `ICubismUpdatable`

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Characters/Motion/CubismMotionDriver.cs`
- Test: `Assets/Tests/EditMode/Characters/CubismMotionDriverTests.cs`

- [ ] **Step 1: 실패 테스트** (모델 없이 IMotionTarget 계약 + 실행 순서만 검증; 실 모델 결선은 Task 13 스모크가 확인)

```csharp
using Live2D.Cubism.Framework;
using NUnit.Framework;
using ProjectLucia.Characters.Motion;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
{
    public class CubismMotionDriverTests
    {
        [Test]
        public void ExecutionOrder_IsFadeControllerSlot_AndUnboundIsSafe()
        {
            var go = new GameObject("drv");
            try
            {
                var d = go.AddComponent<CubismMotionDriver>();
                Assert.AreEqual(CubismUpdateExecutionOrder.CubismFadeController, d.ExecutionOrder);
                Assert.IsFalse(d.NeedsUpdateOnEditing);
                Assert.IsFalse(d.TryGetParameter("X", out _));
                Assert.DoesNotThrow(() => d.OnLateUpdate());   // Bind 전 호출도 안전
                Assert.AreEqual(1f, d.ModelOpacity);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
```

- [ ] **Step 2: 실행 → 실패 확인**

- [ ] **Step 3: 구현**

```csharp
using System.Collections.Generic;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework;
using Live2D.Cubism.Rendering;
using UnityEngine;

namespace ProjectLucia.Characters.Motion
{
    /// <summary>
    /// 기존 CubismFadeController 자리(실행 순서 100)에서 MotionPlayer를 구동해 파라미터·파츠·모델 불투명도에
    /// 기록한다(스펙 §5.3). 기준선 복원은 CubismModel이 매 프레임 이미 하므로 여기서는 값 기록만.
    /// </summary>
    public sealed class CubismMotionDriver : MonoBehaviour, ICubismUpdatable, IMotionTarget
    {
        public MotionPlayer Player { get; } = new MotionPlayer();

        Dictionary<string, CubismParameter> _params;
        Dictionary<string, CubismPart> _parts;
        CubismRenderController _render;

        public int ExecutionOrder => CubismUpdateExecutionOrder.CubismFadeController;
        public bool NeedsUpdateOnEditing => false;
        public bool HasUpdateController { get; set; }
        public bool IsBound => _params != null;

        public void Bind(CubismModel model)
        {
            _params = new Dictionary<string, CubismParameter>();
            _parts = new Dictionary<string, CubismPart>();
            if (model != null)
            {
                foreach (var p in model.Parameters) if (p != null && !_params.ContainsKey(p.Id)) _params.Add(p.Id, p);
                foreach (var p in model.Parts) if (p != null && !_parts.ContainsKey(p.Id)) _parts.Add(p.Id, p);
                _render = model.GetComponent<CubismRenderController>();
            }
            HasUpdateController = GetComponent<CubismUpdateController>() != null;
        }

        public void OnLateUpdate()
        {
            if (_params == null) return;
            Player.Update(Time.time, this);
        }

        // SDK 컨트롤러와 같은 규약: UpdateController가 없을 때만 자체 LateUpdate로 구동
        void LateUpdate() { if (!HasUpdateController) OnLateUpdate(); }

        // ── IMotionTarget ──
        public bool TryGetParameter(string id, out float value)
        {
            if (_params != null && _params.TryGetValue(id, out var p)) { value = p.Value; return true; }
            value = 0f; return false;
        }
        public void SetParameter(string id, float value) { if (_params != null && _params.TryGetValue(id, out var p)) p.Value = value; }
        public bool TryGetPartOpacity(string id, out float value)
        {
            if (_parts != null && _parts.TryGetValue(id, out var p)) { value = p.Opacity; return true; }
            value = 0f; return false;
        }
        public void SetPartOpacity(string id, float value) { if (_parts != null && _parts.TryGetValue(id, out var p)) p.Opacity = value; }
        public float ModelOpacity
        {
            get => _render != null ? _render.Opacity : 1f;
            set { if (_render != null) _render.Opacity = value; }
        }
    }
}
```

- [ ] **Step 4: 실행 → PASS, 커밋**
```bash
git add Assets/Scripts/ProjectLucia/Characters/Motion/CubismMotionDriver.cs Assets/Tests/EditMode/Characters/CubismMotionDriverTests.cs
git commit -m "feat(client): CubismMotionDriver — 실행 순서 100에서 MotionPlayer를 모델에 결선

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

### Task 13: `CharacterLoader` — 모델 생성·컴포넌트 배선·표정/모션·크기 정규화 + 실물 스모크

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Characters/CharacterLoader.cs`
- Test: `Assets/Tests/EditMode/Characters/CharacterLoaderTests.cs`

- [ ] **Step 1: 실패 테스트(멜리사3 실물)**

```csharp
using System.IO;
using System.Linq;
using Live2D.Cubism.Framework;
using Live2D.Cubism.Framework.HarmonicMotion;
using Live2D.Cubism.Framework.LookAt;
using Live2D.Cubism.Framework.MotionFade;
using Live2D.Cubism.Framework.MouthMovement;
using Live2D.Cubism.Framework.Raycasting;
using Live2D.Cubism.Rendering;
using NUnit.Framework;
using ProjectLucia.Characters.Motion;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
{
    public class CharacterLoaderTests
    {
        string _runtime; GameObject _parent; LoadedCharacter _loaded;

        [SetUp]
        public void SetUp()
        {
            LuciaPack.RequireOrIgnore();
            _runtime = Path.Combine(Path.GetTempPath(), "lucia-loader-" + System.Guid.NewGuid().ToString("N"));
            _parent = new GameObject("Live2D Character");
        }

        [TearDown]
        public void TearDown()
        {
            _loaded?.Dispose();
            if (_parent != null) Object.DestroyImmediate(_parent);
            if (Directory.Exists(_runtime)) Directory.Delete(_runtime, true);
        }

        LoadedCharacter LoadLucia()
        {
            var lib = new CharacterLibrary(_runtime, LuciaPack.PackRoot);
            Assert.IsTrue(lib.EnsureDefault(out var err), err);
            var entry = lib.Get(CharacterPaths.DefaultId);
            var ctx = new LoaderContext { Parent = _parent.transform, AudioInput = null, LookTarget = null, SortingOrder = 22 };
            Assert.IsTrue(CharacterLoader.TryLoadSync(entry, ctx, out _loaded, out var loadErr), loadErr);
            return _loaded;
        }

        [Test]
        public void Lucia_LoadsWithSceneEquivalentWiring()
        {
            var c = LoadLucia();
            var root = c.Root;
            Assert.AreEqual(_parent.transform, root.transform.parent);
            Assert.AreEqual(CharacterPaths.DefaultId, root.name);
            Assert.IsNotNull(c.Model);
            Assert.Greater(c.Model.Drawables.Length, 100);
            // 렌더 설정(씬 실측)
            var render = root.GetComponent<CubismRenderController>();
            Assert.AreEqual(CubismSortingMode.BackToFrontOrder, render.SortingMode);
            Assert.AreEqual(22, render.SortingOrder);
            // Playables 경로 제거
            Assert.IsNull(root.GetComponent<CubismFadeController>());
            Assert.IsNull(root.GetComponent<Animator>());
            Assert.IsNotNull(root.GetComponent<CubismUpdateController>());
            Assert.IsNotNull(root.GetComponent<CubismParameterStore>());
            // 드라이버
            Assert.IsNotNull(c.Driver); Assert.IsTrue(c.Driver.IsBound); Assert.IsTrue(c.Driver.HasUpdateController);
            // 레이캐스트: 전 드로어블
            Assert.IsNotNull(root.GetComponent<CubismRaycaster>());
            Assert.AreEqual(c.Model.Drawables.Length, root.GetComponentsInChildren<CubismRaycastable>().Length);
            // 표정 4(슬롯 순서) + 인덱스 매핑
            Assert.AreEqual(4, c.ExpressionList.CubismExpressionObjects.Length);
            Assert.AreEqual(0, c.SlotToIndex[EmotionSlots.Happy]);
            Assert.AreEqual(3, c.SlotToIndex[EmotionSlots.Loading]);
            Assert.AreSame(c.ExpressionList, c.Expression.ExpressionsList);
            // 모션 7종(idle 1/2/3/7 ∪ touch 1/4/5/6)
            Assert.AreEqual(7, c.Motions.Count);
            Assert.IsTrue(c.Motions.ContainsKey("motion1.motion3.json"));
            // 시선 10 / 입 1 / 호흡 0 (매니페스트 재정의)
            Assert.AreEqual(10, root.GetComponentsInChildren<CubismLookParameter>().Length);
            var look = root.GetComponent<CubismLookController>();
            Assert.AreEqual(0.15f, look.Damping, 1e-5f);
            Assert.AreEqual(root.transform, look.Center);
            var mouthParams = root.GetComponentsInChildren<CubismMouthParameter>();
            Assert.AreEqual(1, mouthParams.Length);
            Assert.AreEqual("ParamMouthOpenY", mouthParams[0].name);
            Assert.IsNull(root.GetComponent<CubismAudioMouthInput>());   // ctx.AudioInput null → 미부착 + 진단
            Assert.AreEqual(0, root.GetComponentsInChildren<CubismHarmonicMotionParameter>().Length);
            Assert.IsNotNull(root.GetComponent<CubismAutoEyeBlinkInput>());
            Assert.AreEqual(2, root.GetComponentsInChildren<CubismEyeBlinkParameter>().Length);
            // 크기 정규화: 기준값 = 멜리사3 → BaseScale 1
            Assert.AreEqual(1f, c.BaseScale, 1e-3f);
            Assert.AreEqual(1f, root.transform.localScale.x, 1e-3f);
            // 진단: AudioInput 없음 경고 1건 이상, 치명 없음
            Assert.IsTrue(c.Diagnostics.Any(d => d.Contains("AudioSource")));
        }

        [Test]
        public void MissingMoc_FailsWithoutCreatingObjects()
        {
            var lib = new CharacterLibrary(_runtime, LuciaPack.PackRoot);
            lib.EnsureDefault(out _);
            File.Delete(Path.Combine(_runtime, "Lucia", "멜리사3.moc3"));
            var entry = lib.Get(CharacterPaths.DefaultId);
            var ok = CharacterLoader.TryLoadSync(entry, new LoaderContext { Parent = _parent.transform }, out _loaded, out var err);
            Assert.IsFalse(ok);
            StringAssert.Contains("moc3", err);
            Assert.AreEqual(0, _parent.transform.childCount);
        }
    }
}
```

- [ ] **Step 2: 실행 → 실패 확인**

- [ ] **Step 3: 구현**

`Assets/Scripts/ProjectLucia/Characters/CharacterLoader.cs`:
```csharp
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework;
using Live2D.Cubism.Framework.Expression;
using Live2D.Cubism.Framework.HarmonicMotion;
using Live2D.Cubism.Framework.Json;
using Live2D.Cubism.Framework.LookAt;
using Live2D.Cubism.Framework.MotionFade;
using Live2D.Cubism.Framework.MouthMovement;
using Live2D.Cubism.Framework.Raycasting;
using Live2D.Cubism.Rendering;
using Live2D.Cubism.Rendering.Masking;
using ProjectLucia.Characters.Motion;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectLucia.Characters
{
    /// <summary>로더가 씬에서 받아야 하는 참조.</summary>
    public sealed class LoaderContext
    {
        public Transform Parent;                 // "Live2D Character" (씬 루트 RectTransform)
        public AudioSource AudioInput;           // GameManager.AudioSource — 립싱크
        public Object LookTarget;                // 씬 CubismLookTarget(ICubismLookTarget) 컴포넌트
        public int SortingOrder = 22;            // 씬 실측
    }

    /// <summary>로드된 캐릭터 1개 — 파괴 책임 포함.</summary>
    public sealed class LoadedCharacter
    {
        public string Id = "";
        public CharacterEntry Entry;
        public GameObject Root;
        public CubismModel Model;
        public CubismMotionDriver Driver;
        public CubismExpressionController Expression;
        public CubismExpressionList ExpressionList;
        public readonly Dictionary<string, int> SlotToIndex = new Dictionary<string, int>();
        public readonly Dictionary<string, MotionClipData> Motions = new Dictionary<string, MotionClipData>(StringComparer.Ordinal);
        public float BaseScale = 1f;
        public readonly List<string> Diagnostics = new List<string>();
        internal readonly List<Object> Owned = new List<Object>();   // 텍스처·마스크·SO·moc

        public CharacterManifest Manifest => Entry?.Manifest;

        public void Dispose()
        {
            if (Root != null) SafeDestroy(Root);
            foreach (var o in Owned) if (o != null) SafeDestroy(o);
            Owned.Clear();
            Root = null; Model = null; Driver = null; Expression = null; ExpressionList = null;
        }

        static void SafeDestroy(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }
    }

    /// <summary>스펙 §4 — model3 → CubismModel 런타임 생성 + 씬과 동일한 부가 배선.</summary>
    public static class CharacterLoader
    {
        /// <summary>
        /// 멜리사3의 CanvasInformation(CanvasHeight/PixelsPerUnit) 실측값. 이 값이면 멜리사3 BaseScale=1(=현 씬 크기).
        /// Task 13 Step 4에서 실측해 채운다.
        /// </summary>
        public const float ReferenceCanvasHeightUnits = 0f; // ← Step 4에서 실측값으로 교체

        static readonly (string id, CubismLookAxis axis, float factor)[] AutoLook =
        {
            ("ParamAngleX", CubismLookAxis.X, 30f), ("ParamAngleY", CubismLookAxis.Y, 30f),
            ("ParamBodyAngleX", CubismLookAxis.X, 10f), ("ParamBodyAngleY", CubismLookAxis.Y, 10f), ("ParamBodyAngleZ", CubismLookAxis.X, 10f),
            ("ParamEyeBallX", CubismLookAxis.X, 1f), ("ParamEyeBallY", CubismLookAxis.Y, 1f),
        };

        public static bool TryLoadSync(CharacterEntry entry, LoaderContext ctx, out LoadedCharacter result, out string error)
        {
            LoadedCharacter r = null; string e = null;
            var steps = LoadSteps(entry, ctx, (rr, ee) => { r = rr; e = ee; });
            while (steps.MoveNext()) { }
            result = r; error = e ?? "";
            return r != null;
        }

        /// <summary>코루틴용 — 텍스처 1장/프레임으로 분할. 완료 시 done(loaded 또는 null, error).</summary>
        public static IEnumerator LoadAsync(CharacterEntry entry, LoaderContext ctx, Action<LoadedCharacter, string> done)
            => LoadSteps(entry, ctx, done);

        static IEnumerator LoadSteps(CharacterEntry entry, LoaderContext ctx, Action<LoadedCharacter, string> done)
        {
            if (entry == null || entry.Manifest == null) { done(null, "캐릭터 항목이 비어 있음"); yield break; }
            ctx = ctx ?? new LoaderContext();
            var manifest = entry.Manifest;
            var dir = entry.Dir;
            var model3Path = Path.Combine(dir, manifest.model3);
            if (!File.Exists(model3Path)) { done(null, "model3 없음: " + model3Path); yield break; }

            var info = Model3Reader.FromFile(model3Path);
            if (info == null) { done(null, "model3 해석 실패: " + model3Path); yield break; }
            var mocPath = Path.Combine(dir, info.Moc);
            if (string.IsNullOrEmpty(info.Moc) || !File.Exists(mocPath)) { done(null, "moc3 없음: " + info.Moc); yield break; }
            foreach (var t in info.Textures)
                if (!File.Exists(Path.Combine(dir, t))) { done(null, "텍스처 없음: " + t); yield break; }

            var loaded = new LoadedCharacter { Id = entry.Id, Entry = entry };
            loaded.Diagnostics.AddRange(entry.Warnings);

            // 1) 텍스처(프레임 분할)
            var textures = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in info.Textures)
            {
                var full = Path.GetFullPath(Path.Combine(dir, t));
                var tex = CharacterTextureLoader.Load(File.ReadAllBytes(full), manifest.TextureQuality, out var diag);
                if (tex == null) { loaded.Dispose(); done(null, "텍스처 디코드 실패: " + t + " (" + diag + ")"); yield break; }
                tex.name = Path.GetFileName(t);
                textures[full] = tex;
                loaded.Owned.Add(tex);
                loaded.Diagnostics.Add("텍스처 " + t + ": " + diag);
                yield return null;
            }

            // 2) 모델
            GameObject root;
            CubismModel model;
            try
            {
                var json = CubismModel3Json.LoadAtPath(model3Path, (type, path) => LoadAsset(type, path, textures, loaded));
                if (json == null) throw new IOException("model3 파싱 실패");
                model = json.ToModel(CubismBuiltinPickers.MaterialPicker, CubismBuiltinPickers.TexturePicker, true);
                if (model == null) throw new IOException("ToModel 실패(moc 손상?)");
                root = model.gameObject;
            }
            catch (Exception ex) { loaded.Dispose(); done(null, "모델 생성 실패: " + ex.Message); yield break; }

            loaded.Root = root; loaded.Model = model;
            root.name = entry.Id;
            if (ctx.Parent != null) { root.transform.SetParent(ctx.Parent, false); root.layer = ctx.Parent.gameObject.layer; foreach (var tr in root.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = root.layer; }
            root.transform.localPosition = Vector3.zero;

            try
            {
                Wire(loaded, info, manifest, ctx);
                BuildExpressions(loaded, dir, manifest);
                BuildMotions(loaded, dir, manifest);
                Normalize(loaded);
                var upd = root.GetComponent<CubismUpdateController>();
                if (upd != null) upd.Refresh();
                model.ForceUpdateNow();
            }
            catch (Exception ex) { loaded.Dispose(); done(null, "배선 실패: " + ex.Message); yield break; }

            done(loaded, "");
        }

        static object LoadAsset(Type type, string path, Dictionary<string, Texture2D> textures, LoadedCharacter loaded)
        {
            var full = Path.GetFullPath(path);
            if (type == typeof(string)) return File.Exists(full) ? File.ReadAllText(full) : null;
            if (type == typeof(byte[])) return File.Exists(full) ? File.ReadAllBytes(full) : null;
            if (type == typeof(Texture2D)) return textures.TryGetValue(full, out var t) ? t : null;
            return null;
        }

        static void Wire(LoadedCharacter c, Model3Info info, CharacterManifest m, LoaderContext ctx)
        {
            var root = c.Root; var model = c.Model;

            // Playables 경로 제거(스펙 §4.1-3)
            var fade = root.GetComponent<CubismFadeController>(); if (fade != null) Object.DestroyImmediate(fade);
            var animator = root.GetComponent<Animator>(); if (animator != null) Object.DestroyImmediate(animator);

            // moc 소유(언로드 시 파괴)
            if (model.Moc != null) c.Owned.Add(model.Moc);

            // 렌더
            var render = root.GetComponent<CubismRenderController>();
            render.SortingMode = CubismSortingMode.BackToFrontOrder;
            render.SortingOrder = ctx.SortingOrder;
            render.Opacity = 1f;

            // 마스크 텍스처(씬 에셋과 동일 값)
            var mask = root.GetComponent<CubismMaskController>();
            if (mask != null)
            {
                var mt = ScriptableObject.CreateInstance<CubismMaskTexture>();
                mt.Size = 1024; mt.Subdivisions = 3;
                mask.MaskTexture = mt;
                c.Owned.Add(mt);
            }

            // 레이캐스트: 전 드로어블
            foreach (var d in model.Drawables)
                if (d.GetComponent<CubismRaycastable>() == null)
                    d.gameObject.AddComponent<CubismRaycastable>().Precision = CubismRaycastablePrecision.BoundingBox;
            if (root.GetComponent<CubismRaycaster>() == null) root.AddComponent<CubismRaycaster>();

            var paramById = new Dictionary<string, CubismParameter>();
            foreach (var p in model.Parameters) if (!paramById.ContainsKey(p.Id)) paramById[p.Id] = p;

            // 눈깜빡임
            if (root.GetComponent<CubismEyeBlinkController>() == null) root.AddComponent<CubismEyeBlinkController>();
            if (root.GetComponentsInChildren<CubismEyeBlinkParameter>().Length == 0)
                foreach (var id in new[] { "ParamEyeLOpen", "ParamEyeROpen" })
                    if (paramById.TryGetValue(id, out var p)) p.gameObject.AddComponent<CubismEyeBlinkParameter>();
            if (root.GetComponentsInChildren<CubismEyeBlinkParameter>().Length == 0) c.Diagnostics.Add("눈깜빡임 파라미터 없음");
            var blink = root.AddComponent<CubismAutoEyeBlinkInput>();
            blink.Mean = 2.5f; blink.MaximumDeviation = 2f; blink.Timescale = 20f;

            // 립싱크
            var mouthIds = m.hasMouthParameters ? m.mouthParameters
                : (info.LipSyncIds != null && info.LipSyncIds.Length > 0 ? info.LipSyncIds : new[] { "ParamMouthOpenY" });
            foreach (var id in mouthIds)
                if (paramById.TryGetValue(id, out var p) && p.GetComponent<CubismMouthParameter>() == null)
                    p.gameObject.AddComponent<CubismMouthParameter>();
            var mouth = root.GetComponent<CubismMouthController>() ?? root.AddComponent<CubismMouthController>();
            mouth.BlendMode = CubismParameterBlendMode.Multiply; mouth.MouthOpening = 1f;
            if (root.GetComponentsInChildren<CubismMouthParameter>().Length == 0) c.Diagnostics.Add("립싱크 파라미터 없음");
            if (ctx.AudioInput != null)
            {
                var ami = root.AddComponent<CubismAudioMouthInput>();
                ami.AudioInput = ctx.AudioInput; ami.SamplingQuality = CubismAudioSamplingQuality.High; ami.Gain = 2f; ami.Smoothing = 0.2f;
            }
            else c.Diagnostics.Add("AudioSource 없음 → 립싱크 입력 미부착");

            // 시선
            var look = root.AddComponent<CubismLookController>();
            look.BlendMode = CubismParameterBlendMode.Override; look.Center = root.transform; look.Damping = 0.15f;
            if (ctx.LookTarget != null) look.Target = ctx.LookTarget; else c.Diagnostics.Add("CubismLookTarget 없음 → 시선 추적 비활성");
            int lookCount = 0;
            if (m.hasLookParameters)
            {
                foreach (var spec in m.lookParameters)
                    if (paramById.TryGetValue(spec.id, out var p))
                    {
                        var lp = p.gameObject.AddComponent<CubismLookParameter>();
                        lp.Axis = string.Equals(spec.axis, "Y", StringComparison.OrdinalIgnoreCase) ? CubismLookAxis.Y
                            : string.Equals(spec.axis, "Z", StringComparison.OrdinalIgnoreCase) ? CubismLookAxis.Z : CubismLookAxis.X;
                        lp.Factor = spec.factor; lookCount++;
                    }
                    else c.Diagnostics.Add("시선 파라미터 없음(매니페스트): " + spec.id);
            }
            else
                foreach (var (id, axis, factor) in AutoLook)
                    if (paramById.TryGetValue(id, out var p)) { var lp = p.gameObject.AddComponent<CubismLookParameter>(); lp.Axis = axis; lp.Factor = factor; lookCount++; }
            c.Diagnostics.Add("시선 파라미터 " + lookCount + "개");

            // 호흡
            var harmonic = root.AddComponent<CubismHarmonicMotionController>();
            harmonic.BlendMode = CubismParameterBlendMode.Additive; harmonic.ChannelTimescales = new[] { 1f };
            var breathIds = m.hasHarmonicParameters ? m.harmonicParameters : new[] { "ParamBreath" };
            int breathCount = 0;
            foreach (var id in breathIds)
                if (paramById.TryGetValue(id, out var p)) { p.gameObject.AddComponent<CubismHarmonicMotionParameter>(); breathCount++; }
            c.Diagnostics.Add("호흡 파라미터 " + breathCount + "개");

            // 표정 컨트롤러(ToModel OW=true가 부착) 확보
            c.Expression = root.GetComponent<CubismExpressionController>() ?? root.AddComponent<CubismExpressionController>();

            // 모션 드라이버
            c.Driver = root.AddComponent<CubismMotionDriver>();
            c.Driver.Bind(model);
        }

        static void BuildExpressions(LoadedCharacter c, string dir, CharacterManifest m)
        {
            var list = ScriptableObject.CreateInstance<CubismExpressionList>();
            var objs = new List<CubismExpressionData>();
            foreach (var slot in EmotionSlots.All)
            {
                var file = m.ExpressionFor(slot);
                if (string.IsNullOrEmpty(file)) continue;
                var path = Path.Combine(dir, file);
                if (!File.Exists(path)) { c.Diagnostics.Add("표정 파일 없음: " + file); continue; }
                var json = CubismExp3Json.LoadFrom(File.ReadAllText(path));
                if (json == null) { c.Diagnostics.Add("표정 파싱 실패: " + file); continue; }
                var data = CubismExpressionData.CreateInstance(json);
                data.name = file;
                c.Owned.Add(data);
                c.SlotToIndex[slot] = objs.Count;
                objs.Add(data);
            }
            list.CubismExpressionObjects = objs.ToArray();
            c.Owned.Add(list);
            c.ExpressionList = list;
            c.Expression.ExpressionsList = list;
            c.Expression.CurrentExpressionIndex = -1;
        }

        static void BuildMotions(LoadedCharacter c, string dir, CharacterManifest m)
        {
            foreach (var file in m.AllMotionFiles())
            {
                var path = Path.Combine(dir, file);
                if (!File.Exists(path)) { c.Diagnostics.Add("모션 파일 없음: " + file); continue; }
                var clip = MotionClipData.FromMotion3Json(File.ReadAllText(path), file);
                if (clip == null) { c.Diagnostics.Add("모션 파싱 실패: " + file); continue; }
                c.Motions[file] = clip;
            }
        }

        static void Normalize(LoadedCharacter c)
        {
            var ci = c.Model.CanvasInformation;
            float units = ci.PixelsPerUnit > 0f ? ci.CanvasHeight / ci.PixelsPerUnit : 0f;
            c.BaseScale = (units > 0f && ReferenceCanvasHeightUnits > 0f) ? ReferenceCanvasHeightUnits / units : 1f;
            c.Root.transform.localScale = new Vector3(c.BaseScale, c.BaseScale, 1f);
            c.Diagnostics.Add($"캔버스 {ci.CanvasWidth}x{ci.CanvasHeight}px, {ci.PixelsPerUnit}px/unit → BaseScale {c.BaseScale:F4}");
        }
    }
}
```

- [ ] **Step 4: 기준 높이 실측 → 상수 확정**

테스트를 한 번 실행하면 `Lucia_LoadsWithSceneEquivalentWiring`이 `BaseScale` 단언에서 실패하며(상수 0 → BaseScale 1이 되므로 실제로는 통과할 수 있다 — 그래도 실측을 반드시 수행), 아래 임시 테스트를 추가해 값을 로그로 얻는다:
```csharp
        [Test]
        public void PrintLuciaCanvasUnits()
        {
            var c = LoadLucia();
            var ci = c.Model.CanvasInformation;
            UnityEngine.Debug.Log($"[REF] Lucia CanvasHeight/PixelsPerUnit = {ci.CanvasHeight / ci.PixelsPerUnit:R}");
        }
```
로그의 `[REF]` 값을 `CharacterLoader.ReferenceCanvasHeightUnits`에 리터럴로 기록(예: `= 5.4f;` — 실측값으로 교체, 주석에 "2026-08-xx 멜리사3 실측"). 이후 임시 테스트는 삭제한다. 확정 후 `Lucia_LoadsWithSceneEquivalentWiring`의 `BaseScale == 1` 단언이 유의미해진다.

- [ ] **Step 5: 실행 → PASS, 커밋**
```bash
git add Assets/Scripts/ProjectLucia/Characters/CharacterLoader.cs Assets/Tests/EditMode/Characters/CharacterLoaderTests.cs
git commit -m "feat(client): CharacterLoader — model3 런타임 생성·씬 동등 배선·표정/모션·크기 정규화(멜리사3 실물 스모크)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

### Task 14: `CharacterHost` — 현재 캐릭터 소유·기동 로드·교체 코루틴·이벤트

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Characters/CharacterHost.cs`
- Test: `Assets/Tests/EditMode/Characters/CharacterHostTests.cs`

- [ ] **Step 1: 실패 테스트**

```csharp
using System.IO;
using NUnit.Framework;
using ProjectLucia.Settings;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
{
    public class CharacterHostTests
    {
        string _runtime; GameObject _go; CharacterHost _host;

        [SetUp]
        public void SetUp()
        {
            LuciaPack.RequireOrIgnore();
            _runtime = Path.Combine(Path.GetTempPath(), "lucia-host-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_runtime);
            SettingsService.ResetForTests();
            SettingsService.Init(Path.Combine(_runtime, "settings.json"), null);
            _go = new GameObject("host");
            _host = _go.AddComponent<CharacterHost>();
        }

        [TearDown]
        public void TearDown()
        {
            _host.Shutdown();
            Object.DestroyImmediate(_go);
            SettingsService.ResetForTests();
            if (Directory.Exists(_runtime)) Directory.Delete(_runtime, true);
        }

        [Test]
        public void Initialize_LoadsCurrentId_DefaultLucia_AndRaisesEvent()
        {
            int raised = 0; LoadedCharacter got = null;
            _host.CharacterChanged += c => { raised++; got = c; };
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, LuciaPack.PackRoot);
            Assert.IsNotNull(_host.Current);
            Assert.AreEqual("Lucia", _host.Current.Id);
            Assert.AreEqual(1, raised);
            Assert.AreSame(_host.Current, got);
            Assert.AreEqual("Lucia", SettingsService.Current.characters.currentId);
            Assert.IsTrue(Directory.Exists(Path.Combine(_runtime, "Characters", "Lucia")));
        }

        [Test]
        public void Initialize_UnknownCurrentId_FallsBackToLucia()
        {
            SettingsService.Current.characters.currentId = "Nope";
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, LuciaPack.PackRoot);
            Assert.AreEqual("Lucia", _host.Current.Id);
            Assert.AreEqual("Lucia", SettingsService.Current.characters.currentId);
        }

        [Test]
        public void SwitchToSync_ReplacesModel_DisposesPrevious_SavesCurrentId()
        {
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, LuciaPack.PackRoot);
            // 두 번째 캐릭터 = Lucia 복제(가져오기 경로로 등록)
            var clone = Path.Combine(_runtime, "Clone"); CharacterLibrary.CopyDirectory(Path.Combine(_runtime, "Characters", "Lucia"), clone);
            File.Delete(Path.Combine(clone, CharacterManifest.FileName));
            var imported = _host.Library.Import(Path.Combine(clone, "멜리사3.model3.json"));
            Assert.IsTrue(imported.Success, imported.Error);
            var prevRoot = _host.Current.Root;
            int raised = 0; _host.CharacterChanged += _ => raised++;
            Assert.IsTrue(_host.SwitchToSync(imported.Entry.Id, out var err), err);
            Assert.AreEqual(imported.Entry.Id, _host.Current.Id);
            Assert.AreEqual(1, raised);
            Assert.IsTrue(prevRoot == null);   // 파괴됨(Unity null)
            Assert.AreEqual(imported.Entry.Id, SettingsService.Current.characters.currentId);
        }

        [Test]
        public void SwitchToSync_Failure_KeepsCurrent()
        {
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, LuciaPack.PackRoot);
            var before = _host.Current;
            Assert.IsFalse(_host.SwitchToSync("Missing", out var err));
            Assert.IsNotEmpty(err);
            Assert.AreSame(before, _host.Current);
            Assert.AreEqual("Lucia", SettingsService.Current.characters.currentId);
        }
    }
}
```

- [ ] **Step 2: 실행 → 실패 확인**

- [ ] **Step 3: 구현**

```csharp
using System;
using System.Collections;
using ProjectLucia.Settings;
using UnityEngine;

namespace ProjectLucia.Characters
{
    /// <summary>
    /// 현재 캐릭터의 소유자(스펙 §6.3). GameManager GO에 붙어 기동 시 동기 로드, 교체는 코루틴.
    /// 새 캐릭터 로드 성공 후에만 이전을 파괴하고 CharacterChanged(next)를 발행한다.
    /// </summary>
    public sealed class CharacterHost : MonoBehaviour
    {
        public CharacterLibrary Library { get; private set; }
        public LoadedCharacter Current { get; private set; }
        public LoaderContext Context { get; private set; }
        public bool IsLoading { get; private set; }

        /// <summary>새 캐릭터가 준비된 뒤(이전은 이미 파괴됨) 발행. 소비자는 여기서 재바인드한다.</summary>
        public event Action<LoadedCharacter> CharacterChanged;

        /// <summary>기동 경로: 라이브러리 준비 → 기본 캐릭터 보장 → currentId 로드(실패 시 Lucia 폴백).</summary>
        public void Initialize(LoaderContext ctx, string portableRoot = null, string packRoot = null)
        {
            Context = ctx ?? new LoaderContext();
            var portable = portableRoot ?? CharacterPaths.PortableRoot();
            Library = new CharacterLibrary(CharacterPaths.RuntimeRoot(portable), packRoot ?? CharacterPaths.PackRootDefault());
            SettingsService.EnsureInitialized();
            if (!Library.EnsureDefault(out var err)) Debug.LogError("[CharacterHost] 기본 캐릭터 준비 실패: " + err);

            var wanted = SettingsService.Current.characters.currentId;
            if (string.IsNullOrEmpty(wanted)) wanted = CharacterPaths.DefaultId;
            if (!SwitchToSync(wanted, out var loadErr))
            {
                Debug.LogWarning($"[CharacterHost] '{wanted}' 로드 실패({loadErr}) → 기본 캐릭터로 폴백");
                if (wanted != CharacterPaths.DefaultId && !SwitchToSync(CharacterPaths.DefaultId, out loadErr))
                    Debug.LogError("[CharacterHost] 기본 캐릭터 로드 실패 — 캐릭터 없이 기동: " + loadErr);
            }
        }

        /// <summary>동기 교체(기동·테스트·에디터). 실패 시 현재 유지.</summary>
        public bool SwitchToSync(string id, out string error)
        {
            error = "";
            if (IsLoading) { error = "이미 로드 중"; return false; }
            var entry = Library?.Get(id);
            if (entry == null) { error = "캐릭터 없음: " + id; return false; }
            IsLoading = true;
            try
            {
                if (!CharacterLoader.TryLoadSync(entry, Context, out var next, out error)) return false;
                Adopt(next);
                return true;
            }
            finally { IsLoading = false; }
        }

        /// <summary>비동기 교체(설정창). done(success, error).</summary>
        public void SwitchTo(string id, Action<bool, string> done)
        {
            if (IsLoading) { done?.Invoke(false, "이미 로드 중"); return; }
            var entry = Library?.Get(id);
            if (entry == null) { done?.Invoke(false, "캐릭터 없음: " + id); return; }
            StartCoroutine(SwitchRoutine(entry, done));
        }

        /// <summary>현재 캐릭터 재로드(텍스처 품질 변경 등).</summary>
        public void ReloadCurrent(Action<bool, string> done)
        {
            if (Current == null) { done?.Invoke(false, "현재 캐릭터 없음"); return; }
            SwitchTo(Current.Id, done);
        }

        IEnumerator SwitchRoutine(CharacterEntry entry, Action<bool, string> done)
        {
            IsLoading = true;
            LoadedCharacter next = null; string err = "";
            yield return CharacterLoader.LoadAsync(entry, Context, (c, e) => { next = c; err = e; });
            IsLoading = false;
            if (next == null) { done?.Invoke(false, err); yield break; }
            Adopt(next);
            done?.Invoke(true, "");
        }

        void Adopt(LoadedCharacter next)
        {
            var prev = Current;
            if (prev != null)
            {
                prev.Driver?.Player.StopAll();
                prev.Dispose();
            }
            Current = next;
            SettingsService.EnsureInitialized();
            SettingsService.Current.characters.currentId = next.Id;
            SettingsService.Save();
            foreach (var d in next.Diagnostics) Debug.Log($"[CharacterHost:{next.Id}] {d}");
            CharacterChanged?.Invoke(next);
        }

        /// <summary>종료·테스트 정리 — 현재 캐릭터 파괴.</summary>
        public void Shutdown()
        {
            Current?.Dispose();
            Current = null;
        }

        void OnDestroy() => Shutdown();
    }
}
```

- [ ] **Step 4: 실행 → PASS, 커밋**
```bash
git add Assets/Scripts/ProjectLucia/Characters/CharacterHost.cs Assets/Tests/EditMode/Characters/CharacterHostTests.cs
git commit -m "feat(client): CharacterHost — 기동 동기 로드·교체 코루틴·폴백·CharacterChanged

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

### Task 15: 나란히 비교 — 에디터 메뉴로 로더 멜리사3를 씬 멜리사3 옆에 생성(2단계 게이트)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Editor/CharacterLoaderCompare.cs`

이 단계에서 씬 prefab은 아직 살아 있다. 플레이 모드에서 로더가 만든 멜리사3를 옆에 세워 크기·정렬·표정·모션이 같은지 육안+수치로 확인한다.

- [ ] **Step 1: 메뉴 구현**

```csharp
using System.IO;
using System.Linq;
using Live2D.Cubism.Core;
using ProjectLucia.Characters;
using ProjectLucia.Characters.Motion;
using ProjectLucia.GUI;
using ProjectLucia.Live2D;
using UnityEditor;
using UnityEngine;

namespace ProjectLucia.EditorTools
{
    /// <summary>2단계 검증 도구 — 플레이 모드에서만. 로더 멜리사3를 씬 멜리사3의 오른쪽에 세우고 수치를 로그.</summary>
    public static class CharacterLoaderCompare
    {
        static LoadedCharacter s_loaded;

        [MenuItem("Tools/Lucia/Character Loader Compare/Spawn Runtime Lucia (Play Mode)")]
        public static void Spawn()
        {
            if (!Application.isPlaying) { Debug.LogWarning("플레이 모드에서 실행하세요."); return; }
            var gm = GameManager.Instance;
            var sceneModel = gm != null ? gm.Live2DGameObject : null;
            var parent = sceneModel != null ? sceneModel.transform.parent : null;
            var lib = CharacterLibrary.CreateDefault();
            if (!lib.EnsureDefault(out var err)) { Debug.LogError(err); return; }
            var entry = lib.Get(CharacterPaths.DefaultId);
            var ctx = new LoaderContext
            {
                Parent = parent,
                AudioInput = gm != null ? gm.AudioSource : null,
                LookTarget = Object.FindFirstObjectByType<CubismLookTarget>(),
                SortingOrder = 22,
            };
            if (!CharacterLoader.TryLoadSync(entry, ctx, out s_loaded, out err)) { Debug.LogError("로드 실패: " + err); return; }
            if (sceneModel != null)
            {
                var b = CharacterBoundsUtil.CalculateWorldBounds(sceneModel);
                s_loaded.Root.transform.position = sceneModel.transform.position + Vector3.right * b.size.x * 1.05f;
                var a = sceneModel.GetComponent<CubismModel>();
                Debug.Log($"[Compare] 씬 드로어블 {a.Drawables.Length} / 로더 {s_loaded.Model.Drawables.Length}; 씬 스케일 {sceneModel.transform.localScale.x} / 로더 {s_loaded.Root.transform.localScale.x}; 씬 파라미터 {a.Parameters.Length} / 로더 {s_loaded.Model.Parameters.Length}");
                var lb = CharacterBoundsUtil.CalculateWorldBounds(s_loaded.Root);
                Debug.Log($"[Compare] 월드 높이 씬 {b.size.y:F4} / 로더 {lb.size.y:F4} (차이 {(lb.size.y - b.size.y):F4})");
            }
            foreach (var d in s_loaded.Diagnostics) Debug.Log("[Compare] " + d);
        }

        [MenuItem("Tools/Lucia/Character Loader Compare/Play Touch Motion (Runtime Lucia)")]
        public static void PlayTouch()
        {
            if (s_loaded == null) { Debug.LogWarning("먼저 Spawn"); return; }
            var files = s_loaded.Manifest.touchMotions;
            var clip = s_loaded.Motions[files[Random.Range(0, files.Length)]];
            s_loaded.Driver.Player.Play(clip, MotionPriority.Force, false, 1f, Time.time);
            Debug.Log("[Compare] 재생: " + clip.Name);
        }

        [MenuItem("Tools/Lucia/Character Loader Compare/Cycle Expression (Runtime Lucia)")]
        public static void CycleExpression()
        {
            if (s_loaded == null) { Debug.LogWarning("먼저 Spawn"); return; }
            int n = s_loaded.ExpressionList.CubismExpressionObjects.Length;
            int next = (s_loaded.Expression.CurrentExpressionIndex + 2) % (n + 1) - 1;   // -1,0,1,2,3 순환
            s_loaded.Expression.CurrentExpressionIndex = next;
            Debug.Log("[Compare] 표정 인덱스 " + next);
        }

        [MenuItem("Tools/Lucia/Character Loader Compare/Despawn")]
        public static void Despawn() { s_loaded?.Dispose(); s_loaded = null; }
    }
}
```
`CharacterBoundsUtil.CalculateWorldBounds`는 아직 없다 — `Assets/Scripts/ProjectLucia/Live2D/CharacterBoundsUtil.cs`의 `static Bounds CalculateBounds(GameObject)`를 `public static Bounds CalculateWorldBounds(GameObject live2dObject)`로 공개·개명하고 `CalculateBoundsCenter`가 그것을 호출하도록 한 줄 수정한다(동작 불변).

- [ ] **Step 2: 실기동 비교(수동)** — 에디터 플레이 → 메뉴 Spawn → 확인 항목:
  1. 두 모델의 월드 높이 차이 로그가 0.001 이내(아니면 `ReferenceCanvasHeightUnits` 재확인).
  2. 정렬: 로더 모델이 씬 모델과 같은 레이어에서 그려지고 마스크(눈·입 클리핑) 정상.
  3. Play Touch Motion → 모션이 재생되고 끝난 뒤 마지막 포즈 유지, 두 번 연타 시 1초 크로스페이드.
  4. Cycle Expression → 하트눈/경멸/빠직/해킹중 순으로 씬 모델과 동일 표정.
  5. 마우스 시선 추적·눈깜빡임이 로더 모델에서도 동작(립싱크는 TTS 재생 시).
  결과를 `docs/superpowers/plans/2026-08-15-live2d-character-swap-core.md` 하단 "검증 기록"에 한 줄씩 기록한다.

- [ ] **Step 3: 커밋**
```bash
git add Assets/Scripts/ProjectLucia/Editor/CharacterLoaderCompare.cs Assets/Scripts/ProjectLucia/Live2D/CharacterBoundsUtil.cs docs/superpowers/plans/2026-08-15-live2d-character-swap-core.md
git commit -m "chore(client): 로더 멜리사3 나란히 비교 에디터 메뉴 + 2단계 검증 기록

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

## 3단계 — 인계 전환(씬 prefab → 런타임 파이프라인)

이 단계는 순서가 중요하다: **Task 16·17(코드) → Task 18(씬 마이그레이션 + 구 에셋 삭제)**. Task 17까지 적용한 상태에서는 씬의 prefab 인스턴스와 런타임 로드 모델이 잠깐 공존한다(둘 다 표시됨) — Task 18에서 해소된다. Task 16~18은 한 세션에 연속으로 수행한다.

### Task 16: `EmotialController` 개편 — 매니페스트 슬롯 기반 API

**Files:**
- Modify(전면 교체): `Assets/Scripts/ProjectLucia/Live2D/EmotialController.cs`
- Modify: `Assets/Scripts/ProjectLucia/Status/UISettingEnums.cs` — `Live2DEnums.Live2DList` enum 삭제(`SpriteEnum`·`ThinkBalloonEnum`은 유지)

- [ ] **Step 1: 새 EmotialController 작성** (인스펙터 배열·리플렉션·`Live2DList` 제거; 공개 API: `PlayMotion(MotionClipData, …)`, `PlayMotion()`(터치 랜덤), `PlayTouch(drawableId)`, `RandomIdleMotion()`, `StopMotion()`, `UpdateLive2DExpression(string)`, `ClearExpression()`, `ThinkBalloonImage`)

```csharp
using System;
using System.Collections.Generic;
using ProjectLucia.Characters;
using ProjectLucia.Characters.Motion;
using ProjectLucia.GUI;
using ProjectLucia.Status;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;
using S = ProjectLucia.Settings.SettingsService;

namespace ProjectLucia.Live2D
{
    /// <summary>
    /// Live2D 표정·모션 파사드(캐릭터 교체 대응). 현재 캐릭터(LoadedCharacter)의 매니페스트 슬롯과
    /// MotionEngine을 소비한다. CharacterHost.CharacterChanged에서 재바인드.
    /// </summary>
    public class EmotialController : MonoBehaviour
    {
        [Tooltip("캐릭터 이모션 이미지 설정")] [SerializeField]
        private Image thinkBalloonImage;
        public Image ThinkBalloonImage { get => thinkBalloonImage; set => thinkBalloonImage = value; }

        /// <summary>SDK 우선순위와 동일 값. 기존 호출부 호환용 — 내부에서 MotionPriority로 변환.</summary>
        public enum EmotePriority { None = 0, Idle = 1, Normal = 2, Force = 3 }

        // 감정 문자열 → 매니페스트 슬롯(null = 표정 없음/Idle). 구 EmotionMap과 동일 대응.
        static readonly Dictionary<string, string> EmotionToSlot = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Angry", EmotionSlots.Angry }, { "Fear", EmotionSlots.Sad }, { "Sad", EmotionSlots.Sad },
            { "Happy", EmotionSlots.Happy }, { "Tender", EmotionSlots.Happy }, { "Loading", EmotionSlots.Loading },
            { "Idle", null }, { "Neutral", null },
        };

        static readonly Dictionary<string, int> EmotionMapBalloon = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "Angry", (int)Live2DEnums.ThinkBalloonEnum.angry }, { "Fear", (int)Live2DEnums.ThinkBalloonEnum.sad },
            { "Sad", (int)Live2DEnums.ThinkBalloonEnum.sad }, { "Happy", (int)Live2DEnums.ThinkBalloonEnum.happy },
            { "Tender", (int)Live2DEnums.ThinkBalloonEnum.happy }, { "Loading", (int)Live2DEnums.ThinkBalloonEnum.loading },
            { "Idle", (int)Live2DEnums.ThinkBalloonEnum.idle }, { "Neutral", (int)Live2DEnums.ThinkBalloonEnum.idle },
        };

        private GameManager _gameManager;
        private PanelManager _panelManager;
        private LogController _logController;
        private CharacterHost _host;
        private LoadedCharacter _character;
        private string _pendingEmotion;   // 로드 중 도착한 마지막 감정 — 교체 완료 후 1회 재적용

        public bool IsReady => _character != null && _character.Root != null && _character.Driver != null;

        private void Awake()
        {
            _gameManager = GameManager.Instance;
            _panelManager = _gameManager != null ? _gameManager.PanelManager : null;
            _logController = _gameManager != null ? _gameManager.LogController : null;
        }

        private void Start()
        {
            _host = _gameManager != null ? _gameManager.CharacterHost : null;
            if (_host == null) { if (S.Current.misc.debug) Debug.LogError("[EmotialController] CharacterHost 없음"); return; }
            _host.CharacterChanged += Bind;
            Bind(_host.Current);
        }

        private void OnDestroy() { if (_host != null) _host.CharacterChanged -= Bind; }

        public void Bind(LoadedCharacter character)
        {
            _character = character;
            if (_pendingEmotion != null && IsReady) { var e = _pendingEmotion; _pendingEmotion = null; UpdateLive2DExpression(e); }
        }

        // ── 모션 ─────────────────────────────────────────────────────────
        public void PlayMotion(MotionClipData clip, EmotePriority priority = EmotePriority.Force, bool loop = false, float speed = 1f)
        {
            if (!IsReady) { if (S.Current.misc.debug) Debug.LogWarning("[EmotialController] 캐릭터 미준비 — 모션 무시"); return; }
            if (clip == null) { if (S.Current.misc.debug) Debug.LogWarning("[EmotialController] 재생할 클립이 null"); return; }
            _character.Driver.Player.Play(clip, (MotionPriority)(int)priority, loop, Mathf.Max(0.01f, speed), Time.time);
        }

        /// <summary>터치 전체 랜덤(전신). 파츠 미매핑 폴백 경로.</summary>
        public void PlayMotion() => PlayMotion(PickRandom(_character?.Manifest?.touchMotions));

        /// <summary>파츠별 터치: 드로어블 ID → 매니페스트 파츠 그룹 → 그룹 모션 랜덤 → 없으면 터치 전체 랜덤.</summary>
        public void PlayTouch(string drawableId)
        {
            if (!IsReady) return;
            var group = FindPartGroup(drawableId);
            var clip = group != null ? PickRandom(group.motions) : null;
            if (clip != null) PlayMotion(clip);
            else PlayMotion();   // 미매핑 파츠/그룹 모션 없음 → 전신 랜덤(구 CharacterProfile 폴백과 동일)
        }

        /// <summary>접두사 중복 시 먼저 정의된 그룹 우선(구 CharacterProfile.FindGroup 규약 계승).</summary>
        PartGroup FindPartGroup(string drawableId)
        {
            var m = _character?.Manifest;
            if (m?.partGroups == null || string.IsNullOrEmpty(drawableId)) return null;
            foreach (var g in m.partGroups)
            {
                if (g.drawableIdPrefixes == null) continue;
                foreach (var prefix in g.drawableIdPrefixes)
                    if (!string.IsNullOrEmpty(prefix) && drawableId.StartsWith(prefix, StringComparison.Ordinal)) return g;
            }
            return null;
        }

        public void RandomIdleMotion()
        {
            var clip = PickRandom(_character?.Manifest?.idleMotions);
            if (clip == null) { if (S.Current.misc.debug) Debug.LogWarning("[EmotialController] 대기 모션 없음"); return; }
            PlayMotion(clip);
        }

        public void StopMotion() { if (IsReady) _character.Driver.Player.StopAll(); }

        MotionClipData PickRandom(string[] files)
        {
            if (!IsReady || files == null || files.Length == 0) return null;
            // 로드된 것만 후보(파일 누락분 제외)
            var loaded = new List<MotionClipData>(files.Length);
            foreach (var f in files) if (_character.Motions.TryGetValue(f, out var c)) loaded.Add(c);
            return loaded.Count == 0 ? null : loaded[Random.Range(0, loaded.Count)];
        }

        // ── 표정 ─────────────────────────────────────────────────────────
        public void UpdateLive2DExpression(string emotion)
        {
            if (S.Current.misc.debug) Debug.Log($"감정 결과 : {emotion}");
            if (!IsReady) { _pendingEmotion = emotion; return; }

            int index = -1;
            if (!string.IsNullOrEmpty(emotion) && EmotionToSlot.TryGetValue(emotion, out var slot) && slot != null
                && _character.SlotToIndex.TryGetValue(slot, out var i)) index = i;
            _character.Expression.CurrentExpressionIndex = index;   // -1 = 표정 없음(구 Live2DList.Idle)

            if (string.IsNullOrEmpty(emotion) || !S.Current.character.thinkBalloon || _panelManager == null) return;
            if (!EmotionMapBalloon.TryGetValue(emotion, out int balloonIndex))
            {
                balloonIndex = (int)Live2DEnums.ThinkBalloonEnum.idle;
                if (S.Current.misc.debug) Debug.LogWarning($"[EmotialController] 매핑되지 않은 풍선 감정 '{emotion}' → idle");
            }
            bool blocked = _panelManager.Panels[(int)UISettingEnums.PanelsEnum.SettingPanel].activeSelf
                        || _panelManager.Panels[(int)UISettingEnums.PanelsEnum.LOGPanel].activeSelf;
            var think = _panelManager.Panels[(int)UISettingEnums.PanelsEnum.ThinkPanel];
            if (!blocked)
            {
                think.SetActive(true);
                if (thinkBalloonImage != null && _logController != null) thinkBalloonImage.sprite = _logController.EmotionSprite[balloonIndex];
            }
            else think.SetActive(false);
        }

        /// <summary>표정 해제(구 ServerClient.SetLive2DIdle의 직접 접근 대체).</summary>
        public void ClearExpression()
        {
            _pendingEmotion = null;
            if (IsReady) _character.Expression.CurrentExpressionIndex = -1;
        }
    }
}
```
`UISettingEnums.cs`에서 `Live2DList` enum 블록(`Idle = -1 … Angry = 3`) 삭제.

- [ ] **Step 2: 호출부 컴파일 수정**
  - `Assets/Scripts/ProjectLucia/Server/ServerClient.cs:1359-1363` `SetLive2DIdle()` 본문을 `GameManager.Instance?.EmotialController?.ClearExpression();`로 교체, 불필요해진 `using Live2D.Cubism.Framework.Expression;` 제거(다른 사용처 없으면).
  - `UiRuntimeBootstrap.cs:166-185` 터치 구독 블록을 아래로 교체(`CharacterProfile` 로드 제거):
```csharp
            // 파츠 매핑 터치 — 히트 드로어블 ID를 현재 캐릭터 매니페스트 파츠 그룹에 매칭(EmotialController.PlayTouch).
            // (게이트: 터치 모션 설정 토글 + 잠금 화면.)
            drag.CharacterClicked += drawable =>
            {
                if (!S.Current.character.touchMotion) return;
                if (lockPanelGo != null && lockPanelGo.activeSelf) return;
                var emotial = gm.EmotialController != null
                    ? gm.EmotialController : Object.FindFirstObjectByType<EmotialController>();
                if (emotial == null) return;
                emotial.PlayTouch(drawable != null ? drawable.name : null);
            };
```
  - `Assets/Scripts/ProjectLucia/Live2D/CharacterProfile.cs` 삭제(+ `.meta`).

- [ ] **Step 3: 컴파일 확인(에디터 콘솔 오류 0) — 이 시점엔 `GameManager.CharacterHost`가 없어 실패한다. Task 17과 함께 컴파일을 맞춘 뒤 커밋한다(커밋은 Task 17 끝에서 한 번).**

### Task 17: `GameManager`·`UiRuntimeBootstrap`·`SaveController`·`CharacterScaleController` 인계

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/GUI/GameManager.cs`
- Modify: `Assets/Scripts/ProjectLucia/GUI/UiRuntimeBootstrap.cs`
- Modify: `Assets/Scripts/ProjectLucia/Server/SaveController.cs:186-248`
- Modify: `Assets/Scripts/ProjectLucia/Live2D/CharacterScaleController.cs:60-125`

- [ ] **Step 1: GameManager**

필드 교체:
```csharp
        // 구 live2DGameObject(씬 prefab 인스턴스 직참조)는 캐릭터 교체 시스템에서 제거 —
        // 모델은 CharacterHost가 런타임에 만든다. 씬에는 부모 앵커("Live2D Character")만 남는다.
        [Tooltip("런타임 로드 캐릭터의 부모(씬 'Live2D Character')")]
        [SerializeField] private Transform live2DParent;
        public Transform Live2DParent => live2DParent;
        public ProjectLucia.Characters.CharacterHost CharacterHost { get; private set; }
        /// <summary>현재 캐릭터 루트(교체 시 바뀐다). 소비자는 매 호출 읽거나 CharacterHost.CharacterChanged를 구독.</summary>
        public GameObject Live2DGameObject => CharacterHost != null && CharacterHost.Current != null ? CharacterHost.Current.Root : null;
```
`Live2DOriginalScale` 프로퍼티와 `Start()`의 캡처 2줄 삭제. `Awake()` 싱글톤 확정 직후(`Instance = this;` 다음)에 추가:
```csharp
            // 캐릭터 런타임 로드(동기) — 다른 컴포넌트의 Start보다 앞서야 EmotialController/부트스트랩이 모델을 본다.
            CharacterHost = gameObject.AddComponent<ProjectLucia.Characters.CharacterHost>();
            CharacterHost.Initialize(new ProjectLucia.Characters.LoaderContext
            {
                Parent = live2DParent,
                AudioInput = audioSource,
                LookTarget = FindFirstObjectByType<CubismLookTarget>(),
                SortingOrder = 22,
            });
```
(`using ProjectLucia.Live2D;`는 이미 있다.)

- [ ] **Step 2: UiRuntimeBootstrap — 초기 바인드 유지 + 재바인드**

`baseScale` 계산(약 195-205행)을 교체:
```csharp
            var host = gm.CharacterHost;
            var baseScale = host != null && host.Current != null
                ? new Vector3(host.Current.BaseScale, host.Current.BaseScale, 1f) : Vector3.one;
```
그리고 §5(컨텍스트 메뉴) 앞, `sideBar` 동기화 블록 다음에 재바인드 구독을 추가:
```csharp
            // ── 캐릭터 교체 재바인드 ─────────────────────────────────────────
            // 초기 바인드는 위에서 끝났다. 교체 시 새 루트로 바운드·히트·드래그·스케일을 다시 묶고
            // 캐릭터별 위치·배율을 복원한다(스펙 §6.3).
            if (host != null)
                host.CharacterChanged += next =>
                {
                    var root = next != null ? next.Root : null;
                    bounds.Bind(root, cam);
                    hit.Bind(root, cam);
                    drag.Model = root != null ? root.transform : null;
                    bounds.Recalculate();
                    if (root != null)
                    {
                        scaleCtrl.Bind(root.transform, new Vector3(next.BaseScale, next.BaseScale, 1f), bounds.WorldBounds);
                        if (sideBar != null) sideBar.SyncSliderFromFactor(scaleCtrl.Factor);
                        gm.SaveController.LoadLive2DLocation();
                    }
                };
```

- [ ] **Step 3: SaveController — 캐릭터별 상태**

`SaveLive2DLocation`의 `var ch = …Current.character;` → `var ch = ProjectLucia.Settings.SettingsService.Current.CurrentCharacterState();`. `LoadLive2DLocation`도 동일 치환 + 맨 앞에 가드:
```csharp
            if (_gameManager.Live2DGameObject == null) return;   // 캐릭터 없이 기동(로드 실패)
```

- [ ] **Step 4: CharacterScaleController — 캐릭터별 상태**

`Current.character.scaleFactor` 3곳(`ApplyFromSavedState`·`LoadFactor`·`ApplyFactor`)을 `Current.CurrentCharacterState().scaleFactor`로 치환. 클래스 요약 주석의 "Current.character.scaleFactor" 문구도 갱신.

- [ ] **Step 5: 컴파일 확인 → 전 테스트 실행(PASS) → 커밋**
```bash
git add Assets/Scripts/ProjectLucia/Live2D/EmotialController.cs Assets/Scripts/ProjectLucia/Status/UISettingEnums.cs Assets/Scripts/ProjectLucia/Server/ServerClient.cs Assets/Scripts/ProjectLucia/GUI/UiRuntimeBootstrap.cs Assets/Scripts/ProjectLucia/GUI/GameManager.cs Assets/Scripts/ProjectLucia/Server/SaveController.cs Assets/Scripts/ProjectLucia/Live2D/CharacterScaleController.cs
git rm -q Assets/Scripts/ProjectLucia/Live2D/CharacterProfile.cs Assets/Scripts/ProjectLucia/Live2D/CharacterProfile.cs.meta
git commit -m "refactor(client): 캐릭터 인계 — EmotialController 슬롯 API, GameManager CharacterHost, 소비자 재바인드·캐릭터별 상태

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

### Task 18: 씬 마이그레이션 — prefab 인스턴스 제거·부모 참조·구 에셋 삭제

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Editor/CharacterSceneMigrator.cs`
- Modify(에디터 실행으로): `Assets/Scenes/MainScene.unity`
- Delete: `Assets/Characters/` 전체(에디터 임포트 산물 — 원본은 Task 1에서 `CharacterPacks/Lucia`로 복사됨)

- [ ] **Step 1: 마이그레이터 작성**

```csharp
using ProjectLucia.GUI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectLucia.EditorTools
{
    /// <summary>MainScene 1회 마이그레이션 — 멜리사3 prefab 인스턴스 제거, GameManager.live2DParent 배선.
    /// (에디터 씬 = 실제 앱 원칙: 구조 변경은 에디터에서 1회 수행하고 씬을 커밋한다.)</summary>
    public static class CharacterSceneMigrator
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";

        [MenuItem("Tools/Lucia/Migrate MainScene To Runtime Character")]
        public static void Migrate()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var gm = Object.FindFirstObjectByType<GameManager>();
            if (gm == null) throw new System.Exception("GameManager 없음");
            var parent = GameObject.Find("Live2D Character");
            if (parent == null) throw new System.Exception("'Live2D Character' 앵커 없음");

            // 1) 앵커 아래 prefab 인스턴스(구 멜리사3) 전부 제거
            int removed = 0;
            for (int i = parent.transform.childCount - 1; i >= 0; i--)
            {
                var child = parent.transform.GetChild(i).gameObject;
                if (child.GetComponent<Live2D.Cubism.Core.CubismModel>() != null)
                {
                    if (PrefabUtility.IsPartOfPrefabInstance(child)) PrefabUtility.UnpackPrefabInstance(child, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    Object.DestroyImmediate(child); removed++;
                }
            }
            // 2) GameManager.live2DParent 배선(구 live2DGameObject 필드는 스크립트에서 이미 제거됨)
            var so = new SerializedObject(gm);
            var prop = so.FindProperty("live2DParent");
            if (prop == null) throw new System.Exception("GameManager.live2DParent 필드 없음 — Task 17 먼저");
            prop.objectReferenceValue = parent.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[CharacterSceneMigrator] 완료 — 제거 {removed}개, live2DParent = {parent.name}");
        }
    }
}
```

- [ ] **Step 2: 실행** — 에디터 메뉴 `Tools/Lucia/Migrate MainScene To Runtime Character` → 콘솔 "완료 — 제거 1개". `git diff --stat Assets/Scenes/MainScene.unity`로 대량 삭제(-) 확인.

- [ ] **Step 3: 구 에셋 삭제** — 에디터에서 `Assets/Characters` 폴더를 Project 창에서 삭제(또는 `AssetDatabase.DeleteAsset("Assets/Characters")`). 삭제 전 `CharacterPacks/Lucia`에 Task 1 파일이 모두 있는지 재확인. Cubism 딜리터가 관련 생성물을 함께 정리한다. 이 폴더는 git 비추적이라 커밋 대상 아님(`.meta`도 비추적).

- [ ] **Step 4: 실기동 스모크(에디터 플레이)** — 체크리스트, 결과를 계획서 하단 "검증 기록"에 기록:
  1. 기동 시 멜리사3가 이전과 같은 위치·크기로 표시(초기 위치 저장값이 Lucia 상태로 이관됨).
  2. 실루엣 클릭 → 터치 모션, 빈 영역 클릭스루, 드래그 이동·재기동 후 복원, Ctrl+휠 배율·슬라이더 동기.
  3. 서버 응답 감정 → 표정 4종·말풍선; 설정창 열기 → 모션 정지·해킹중 안내 표정.
  4. 대기 모션 타이머(설정 1분 고정) → 재생.
  5. 마우스 시선 추적·눈깜빡임·TTS 립싱크.
  6. 콘솔에 `[CharacterHost:Lucia] 시선 파라미터 10개 / 호흡 파라미터 0개 / BaseScale 1.0000` 로그.
  7. `Characters/Lucia/`가 프로젝트 루트에 생성됐고 `.gitignore`로 비추적.

- [ ] **Step 5: 커밋(씬 + 마이그레이터)**
```bash
git add Assets/Scripts/ProjectLucia/Editor/CharacterSceneMigrator.cs Assets/Scenes/MainScene.unity docs/superpowers/plans/2026-08-15-live2d-character-swap-core.md
git commit -m "refactor(client): MainScene 캐릭터 prefab 인스턴스 제거 — 런타임 로더로 인계(마이그레이터 1회 실행)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

### Task 19: 빌드 후 `CharacterPacks` 복사 훅

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Editor/CharacterPackPostBuild.cs`

- [ ] **Step 1: 구현**

```csharp
using System.IO;
using ProjectLucia.Characters;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ProjectLucia.EditorTools
{
    /// <summary>빌드 후 <프로젝트>/CharacterPacks → <빌드 exe 폴더>/CharacterPacks 복사(스펙 §2).
    /// 런타임 CharacterLibrary.EnsureDefault가 여기서 Characters/Lucia로 첫 복사한다.</summary>
    public sealed class CharacterPackPostBuild : IPostprocessBuildWithReport
    {
        public int callbackOrder => 100;

        public void OnPostprocessBuild(BuildReport report)
        {
            var exeDir = Path.GetDirectoryName(report.summary.outputPath);
            if (string.IsNullOrEmpty(exeDir)) return;
            var src = Path.Combine(Directory.GetParent(Application.dataPath).FullName, CharacterPaths.PackDirName);
            if (!Directory.Exists(src)) { Debug.LogWarning("[CharacterPackPostBuild] CharacterPacks 없음 — 기본 캐릭터가 동봉되지 않음: " + src); return; }
            var dst = Path.Combine(exeDir, CharacterPaths.PackDirName);
            if (Directory.Exists(dst)) Directory.Delete(dst, true);
            CharacterLibrary.CopyDirectory(src, dst);
            Debug.Log("[CharacterPackPostBuild] CharacterPacks 복사 완료 → " + dst);
        }
    }
}
```

- [ ] **Step 2: 실빌드 1회(Windows x64) → 빌드 폴더에 `CharacterPacks/Lucia`가 있고, exe 실행 시 `Characters/Lucia`가 생성되며 멜리사3가 뜨는지 확인. 결과를 검증 기록에 추가.**

- [ ] **Step 3: 커밋**
```bash
git add Assets/Scripts/ProjectLucia/Editor/CharacterPackPostBuild.cs
git commit -m "chore(client): 빌드 후 CharacterPacks 복사 훅 — 기본 캐릭터 동봉

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

### Task 20: 마무리 — 전체 테스트·스펙/메모리 갱신·2부 진입

- [ ] **Step 1: 전체 EditMode 테스트 실행 → 실패 0 확인(개수 기록).**
- [ ] **Step 2: 스펙 갱신** — `docs/superpowers/specs/2026-08-15-live2d-character-swap-design.md`에 실측 확정값 반영: `ReferenceCanvasHeightUnits` 값, 검증 기록 요약(§7.2 1~3단계 완료 표시). `has*` 플래그 규약을 §3.1에 한 줄 명시.
- [ ] **Step 3: 커밋**
```bash
git add docs/superpowers/specs/2026-08-15-live2d-character-swap-design.md docs/superpowers/plans/2026-08-15-live2d-character-swap-core.md
git commit -m "docs(client): 캐릭터 교체 1부(엔진·로더·인계) 완료 기록 — 실측 상수·검증 결과

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```
- [ ] **Step 4: 2부 계획 작성 착수** — 설정 UI 캐릭터 블록·매핑 패널·가져오기 UX·"캐릭터에서 고르기"·텍스처 품질 재로드(스펙 §6.2, 7.2의 4~5단계). 이 1부에서 확정된 API: `CharacterHost.Library/Current/SwitchTo/ReloadCurrent/CharacterChanged`, `CharacterLibrary.Scan/Import/Delete/RestoreDefault`, `CharacterManifest.Save`, `EmotialController.PlayMotion(MotionClipData)/UpdateLive2DExpression`, `LoadedCharacter.Diagnostics/Motions/SlotToIndex`.

---

## 검증 기록

(Task 15·18·19 실행 시 아래에 날짜·항목·결과를 한 줄씩 추가)

- 2026-08-15 Task 1~19 자동 구현 완료(서브에이전트 주도, 태스크별 스펙·품질 리뷰 통과). 커밋: 2c52a60b(Task1) e228c3a6(2) 686deb08+664c22ff(3) b21e445b+a8d7b158(4) 13057f00(5) 3b81ccd7(6) 4f6cf03d+84b1b9aa(7) 912746d5+97c4effb(8) e7822810+759f9239(9) 57d3f658(10) 17563cbd(11) 777deab9(12) b16c6c65+24548125(13) 73b48f5c+44bd3506(14) fb74a603(15 코드) c4fba338+baee00ea(16·17) 3085a93f(18) 971a8d6f(19).
- 2026-08-15 Task 13: 멜리사3 캔버스 실측 1.414465 → 최종 리뷰가 구 씬 prefab 루트 스케일 1000 오버라이드를 발견해 `ReferenceCanvasHeightUnits = 1414.465`(BaseScale 1000)로 정정(EditMode 실물 로드 스모크 PASS: 룩 10·입 1·호흡 0·눈 2·레이캐스터블=드로어블·표정 4·모션 7). 리뷰로 씬 오버라이드 `UseLegacyBlendCalculation=1`을 로더에 반영.
- 2026-08-15 Task 17: 전체 EditMode 353 중 352 통과(실패 1 = 기존 `OrtUnityEnvTest.GetOrtLibPathExists`, 무관).
- 2026-08-15 Task 18: 마이그레이터 헤드리스 실행 — MainScene 106611→66749줄, prefab guid 참조 1809→0, 비프리팹 오브젝트 손실 0, `Assets/Characters` 삭제(백업: 스크래치패드 `Assets_Characters_backup`, 106파일). 플랜 코드의 `Live2D.Cubism.Core.CubismModel`은 `ProjectLucia.EditorTools` 안에서 `ProjectLucia.Live2D`로 해석되므로 별칭 using이 필요(수정됨).
- 2026-08-15 최종 통합 리뷰(8개 흐름 추적): 치명 1건(스케일 1000 누락 → 정정, 79/79), 중요 2건(비교 도구는 픽셀 높이 로그로 재구성; 기동 실패 팝업은 2부 UI로 이월).
- 2026-08-16 3부(마무리) 완료 — 이월 항목·리뷰 지적은 `2026-08-16-live2d-character-swap-finish.md` 검증 기록 참조(2fcbe576~099692e0, 전체 EditMode 387/386).
- **수동 검증 대기(사람)**: Task 15 Step 2(플레이 모드 비교 — 씬 prefab은 이미 제거됐으므로 `Builds/LuciaProject.exe`(구 빌드)와 에디터 플레이를 나란히 비교), Task 18 Step 4 체크리스트 7항목, Task 19 Step 2 실빌드.
