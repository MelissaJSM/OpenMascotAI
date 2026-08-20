# 카메라 미터 단위 통일(1단계) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 세계 단위를 미터로 통일한다 — 카메라 z=-2000→-2, Live2D BaseScale 1000→1, settings 스키마 v3(저장 위치 ÷1000 + 3D용 필드 2개) — Live2D의 화면 픽셀 결과는 완전히 동일하게 유지하면서. VRM 코드는 0줄.

**Architecture:** 카메라 거리·클립·FOV의 단일 출처 `ProjectLucia.Layout.CameraRig`(순수 상수) → 씬은 `CameraRigBaker`가 그 상수로 굽고, 코드에서 깊이가 필요한 곳(`SaveController`)은 상수를 읽는다. `CharacterLoader.ReferenceCanvasHeightUnits`를 1/1000로 바꿔 BaseScale 1을 만든다. 저장 위치는 `AppSettings.UpgradeSchema`의 v3 승격에서 ÷1000(레거시 PlayerPrefs 경로는 `Migrate`가 version=2를 찍어 같은 승격을 타게 한다). 시선 타깃 평면은 앵커 GO 대신 캐릭터 루트 z를 쓰고, 비활성 폴백은 루트 위치(정면)로 바꾼다.

**Tech Stack:** Unity 6000.3.5f2, Built-in RP, Cubism SDK 5-r.3, NUnit EditMode(`ProjectLucia.Layout.Tests` / `ProjectLucia.Settings.Tests` / `ProjectLucia.Characters.Tests`)

**스펙:** `docs/superpowers/specs/2026-08-17-vrm-avatar-and-camera-meters-design.md` §2

---

**작업 규칙(캐릭터 교체 1~3부·감정 이미지와 동일)** — 브랜치 `camera-meters`(master `d0463d8a` 기준, 이미 생성됨). 리포 루트는 홈 디렉터리: `cd C:/Users/USERNAME/Documents/GitHub/ProjectLucia` 후 **파일 단위 상대 경로로만 `git add`**(디렉터리 add 금지 — 미추적 .meta 수백 개가 딸려 온다), `git status`는 경로 한정, commit은 타임아웃 5분 후 `git log --oneline -1`로 확인. 새 `.cs`는 Unity가 만든 `.meta`를 함께 add(테스트/베이커 실행 후 생성됨 — 없으면 Unity 배치 1회 실행 후). 작업 트리에 사용자 미커밋 수정 3건(`GUI/FadeControllerUser.cs`·`GUI/IconVisibilityController.cs`·`GUI/SatelliteLayoutEngine.cs`)이 있다 — **건드리지도, add 하지도 않는다**. 테스트: **Unity 에디터가 열려 있으면 닫지 말고 BLOCKED 보고**. `& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath "C:\Users\USERNAME\Documents\GitHub\ProjectLucia" -runTests -testPlatform EditMode -testFilter "ProjectLucia.Layout.Tests|ProjectLucia.Settings.Tests|ProjectLucia.Characters.Tests" -testResults "$env:TEMP\lucia-tests.xml" -logFile "$env:TEMP\lucia-tests.log"`(**`-quit` 금지**), `while (Get-Process Unity -ErrorAction SilentlyContinue) { Start-Sleep 5 }` 후 XML의 `<test-run ... total= passed= failed=`를 읽는다. 특정 테스트만: `-testFilter "ProjectLucia.Settings.Tests.CharactersSettingsTests"`. 컴파일만: `-batchmode -nographics -quit -projectPath ... -logFile "$env:TEMP\lucia-compile.log"` 후 로그에서 `error CS` 검색. 베이커: `-batchmode -quit -executeMethod ProjectLucia.EditorTools.CameraRigBaker.Bake -logFile "$env:TEMP\lucia-bake.log"`. 커밋 메시지 `feat(client)/fix(client)/refactor(client)/docs(client)` + 마지막 줄 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`. 실패 1건 `OrtUnityEnvTest.GetOrtLibPathExists`는 필터 밖 서드파티 — 무시. **기준선은 Task 1 Step 1에서 실측해 아래 "검증 기록"에 적는다.**

**파일 구조(이 계획이 만들거나 고치는 것)**

| 파일 | 역할 |
|---|---|
| Create `Assets/Scripts/ProjectLucia/Layout/CameraRig.cs` | 카메라 거리/클립/FOV 상수·가시 높이 수식·v2→v3 위치 배율(순수 C#) |
| Create `Assets/Tests/EditMode/Layout/CameraRigTests.cs` | 위 상수/수식 테스트 |
| Modify `Assets/Scripts/ProjectLucia/Settings/AppSettings.cs` | `CurrentVersion=3`, `CharacterState.lightIntensity/cameraPitch`, v3 승격(÷1000), Normalize |
| Modify `Assets/Scripts/ProjectLucia/Settings/LegacyMigration.cs` | `Migrate`가 `version=2`를 찍음(PlayerPrefs 위치는 구 단위) |
| Modify `Assets/Tests/EditMode/Settings/{CharactersSettingsTests,AppSettingsTests,SettingsServiceTests,LegacyMigrationTests}.cs` | 버전 단언 3→ 갱신 + v3 승격 테스트 |
| Modify `Assets/Scripts/ProjectLucia/Characters/CharacterLoader.cs` | `ReferenceCanvasHeightUnits = 1.414465f` |
| Modify `Assets/Tests/EditMode/Characters/CharacterLoaderTests.cs` | BaseScale 1 단언 |
| Modify `Assets/Scripts/ProjectLucia/Server/SaveController.cs` | 중앙 배치 깊이 `2000f` → `CameraRig.Distance` |
| Modify `Assets/Scripts/ProjectLucia/Live2D/CubismLookTarget.cs` | 타깃 평면 z = 캐릭터 루트 z, 비활성 폴백 = 루트 위치 |
| Create `Assets/Scripts/ProjectLucia/Editor/CameraRigBaker.cs` | MainScene Main Camera를 `CameraRig` 상수로 굽는 멱등 베이커 + SelfCheck |
| Modify `Assets/Scenes/MainScene.unity` | 베이커 산출물(카메라 4값만) |

---

### Task 1: 기준선 실측 + `CameraRig` 상수(Layout)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Layout/CameraRig.cs`
- Test: `Assets/Tests/EditMode/Layout/CameraRigTests.cs`

- [ ] **Step 1: 기준선 테스트 실행(변경 전)**

Run(PowerShell): 위 규칙의 테스트 명령(필터 `ProjectLucia.Layout.Tests|ProjectLucia.Settings.Tests|ProjectLucia.Characters.Tests`) → 대기 → `Select-String -Path "$env:TEMP\lucia-tests.xml" -Pattern '<test-run ' | Select-Object -First 1`
Expected: `failed="0"`(또는 서드파티 1건만). total/passed 숫자를 이 문서 하단 "검증 기록"에 적는다.

- [ ] **Step 2: 실패 테스트 작성**

`Assets/Tests/EditMode/Layout/CameraRigTests.cs`:
```csharp
using NUnit.Framework;
using ProjectLucia.Layout;

namespace ProjectLucia.Layout.Tests
{
    public class CameraRigTests
    {
        [Test]
        public void Constants_AreMeterScale()
        {
            Assert.AreEqual(2f, CameraRig.Distance);
            Assert.AreEqual(0.01f, CameraRig.NearClip);
            Assert.AreEqual(100f, CameraRig.FarClip);
            Assert.AreEqual(60f, CameraRig.FieldOfView);
            Assert.AreEqual(2000f, CameraRig.LegacyDistance);
        }

        [Test]
        public void LegacyPositionScale_IsDistanceRatio()
        {
            // 구 세계(z=-2000, 루트 스케일 1000) → 새 세계(z=-2, 스케일 1): 저장 위치는 정확히 1/1000
            Assert.AreEqual(0.001f, CameraRig.LegacyPositionScale, 1e-9f);
            Assert.AreEqual(CameraRig.Distance / CameraRig.LegacyDistance, CameraRig.LegacyPositionScale, 1e-9f);
        }

        [Test]
        public void VisibleWorldHeight_MatchesPerspectiveFormula()
        {
            // 화면 높이 = 2·d·tan(fov/2): d=2, fov=60 → 2.3094
            Assert.AreEqual(2.3094f, CameraRig.VisibleWorldHeight(CameraRig.Distance, CameraRig.FieldOfView), 1e-3f);
            // 구 세계와 픽셀 대비 비율이 같다: 2309.4 / 1000 = 2.3094
            Assert.AreEqual(CameraRig.VisibleWorldHeight(2000f, 60f) * CameraRig.LegacyPositionScale,
                            CameraRig.VisibleWorldHeight(CameraRig.Distance, CameraRig.FieldOfView), 1e-4f);
        }
    }
}
```

- [ ] **Step 3: 컴파일 실패 확인**

Run: 테스트 명령(필터 `ProjectLucia.Layout.Tests`)
Expected: 로그에 `error CS0103: The name 'CameraRig' does not exist` (컴파일 실패로 테스트 미실행)

- [ ] **Step 4: 구현**

`Assets/Scripts/ProjectLucia/Layout/CameraRig.cs`:
```csharp
using System;

namespace ProjectLucia.Layout
{
    /// <summary>
    /// 메인 카메라 리그의 단일 출처(스펙 2026-08-17 §2). 세계 단위 = 미터.
    /// 씬 값은 CameraRigBaker가 이 상수로 굽고, 코드에서 깊이가 필요한 곳은 여기서 읽는다.
    /// 구 세계(z=-2000, Live2D 루트 스케일 1000)와 화면 픽셀 결과가 같도록 거리만 1/1000 — FOV는 그대로.
    /// </summary>
    public static class CameraRig
    {
        /// <summary>카메라 → 캐릭터 평면(z=0) 거리(m). 카메라 position.z = -Distance.</summary>
        public const float Distance = 2f;
        public const float NearClip = 0.01f;
        public const float FarClip = 100f;
        public const float FieldOfView = 60f;

        /// <summary>구 씬의 카메라 거리(월드 단위). settings v2 이하의 저장 위치는 이 세계 기준.</summary>
        public const float LegacyDistance = 2000f;
        /// <summary>v2 이하 저장 위치 → v3(m) 배율 = Distance / LegacyDistance.</summary>
        public const float LegacyPositionScale = 0.001f;

        /// <summary>원근 카메라가 거리 d의 평면에서 보는 세로 길이 = 2·d·tan(fov/2).</summary>
        public static float VisibleWorldHeight(float distance, float fovDeg)
            => 2f * distance * (float)Math.Tan(fovDeg * 0.5 * Math.PI / 180.0);
    }
}
```

- [ ] **Step 5: 테스트 통과 확인**

Run: 테스트 명령(필터 `ProjectLucia.Layout.Tests`)
Expected: `CameraRigTests` 3건 passed, Layout 전체 failed=0.

- [ ] **Step 6: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Layout/CameraRig.cs Assets/Scripts/ProjectLucia/Layout/CameraRig.cs.meta Assets/Tests/EditMode/Layout/CameraRigTests.cs Assets/Tests/EditMode/Layout/CameraRigTests.cs.meta
git commit -m "feat(client): CameraRig 상수 — 카메라 거리/클립/FOV·v2→v3 위치 배율 단일 출처

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 2: settings 스키마 v3 — 위치 ÷1000 + `lightIntensity`/`cameraPitch`

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Settings/AppSettings.cs` (L31-37 `CharacterState`, L126 `CurrentVersion`, L186-203 `UpgradeSchema`, L241-249 `Normalize` 상태 루프)
- Modify: `Assets/Scripts/ProjectLucia/Settings/LegacyMigration.cs` (L52-54 `Migrate` 시작부)
- Test: `Assets/Tests/EditMode/Settings/CharactersSettingsTests.cs`, `AppSettingsTests.cs:45`, `SettingsServiceTests.cs:64-79`, `LegacyMigrationTests.cs`

`ProjectLucia.Settings` asmdef는 Layout을 참조하지 않는다 — 배율 상수는 `AppSettings`에 `V2PositionScale = 0.001f`로 두고 주석으로 `CameraRig.LegacyPositionScale`과 짝임을 적는다(두 값이 같은지는 Task 1 테스트 + 여기 테스트가 각각 0.001을 고정한다).

- [ ] **Step 1: 실패 테스트 작성 — CharactersSettingsTests에 추가/수정**

`Assets/Tests/EditMode/Settings/CharactersSettingsTests.cs` 기존 3곳 갱신:
- L10 `Defaults_Version2_CurrentIsLucia_NoStates` → 이름 `Defaults_Version3_CurrentIsLucia_NoStates`, L13 `Assert.AreEqual(2, s.version);` → `Assert.AreEqual(3, s.version);`
- L36 `Assert.AreEqual(2, s.version);` → `Assert.AreEqual(3, s.version);`, L41 `Assert.AreEqual(10f, st.posX); Assert.AreEqual(-5f, st.posY);` → `Assert.AreEqual(0.01f, st.posX, 1e-6f); Assert.AreEqual(-0.005f, st.posY, 1e-6f);   // v1 구 세계 값 → v3 ÷1000`
- L54 `Assert.AreEqual(2, s.version);` → `Assert.AreEqual(3, s.version);`

그리고 아래 테스트를 클래스 끝에 추가:
```csharp
        [Test]
        public void UpgradeSchema_V2ToV3_ScalesSavedPositionsBy0001_OnlyWhenHasPosition()
        {
            var json = "{\"version\":2,\"characters\":{\"currentId\":\"A\",\"states\":[" +
                       "{\"id\":\"A\",\"scaleFactor\":1.5,\"hasPosition\":true,\"posX\":1200,\"posY\":-450,\"posZ\":0}," +
                       "{\"id\":\"B\",\"scaleFactor\":0.8,\"hasPosition\":false,\"posX\":999,\"posY\":999,\"posZ\":999}]}}";
            var s = JsonUtility.FromJson<AppSettings>(json);
            s.UpgradeSchema();
            Assert.AreEqual(3, s.version);
            var a = s.FindCharacterState("A");
            Assert.AreEqual(1.2f, a.posX, 1e-6f);
            Assert.AreEqual(-0.45f, a.posY, 1e-6f);
            Assert.AreEqual(0f, a.posZ, 1e-6f);
            Assert.AreEqual(1.5f, a.scaleFactor, 1e-6f);      // 무단위 배수 — 손대지 않는다
            var b = s.FindCharacterState("B");
            Assert.AreEqual(999f, b.posX);                     // hasPosition=false → 무변화
            Assert.AreEqual(1f, a.lightIntensity); Assert.AreEqual(0f, a.cameraPitch);   // 신규 필드 기본값
        }

        [Test]
        public void UpgradeSchema_V3_IsIdempotent()
        {
            var json = "{\"version\":3,\"characters\":{\"currentId\":\"A\",\"states\":[{\"id\":\"A\",\"hasPosition\":true,\"posX\":1.2,\"posY\":-0.45,\"posZ\":0}]}}";
            var s = JsonUtility.FromJson<AppSettings>(json);
            s.UpgradeSchema(); s.UpgradeSchema();
            Assert.AreEqual(3, s.version);
            Assert.AreEqual(1.2f, s.FindCharacterState("A").posX, 1e-6f);
        }

        [Test]
        public void UpgradeSchema_V1ToV3_ChainsBothSteps()
        {
            var json = "{\"version\":1,\"character\":{\"scaleFactor\":1.25,\"hasPosition\":true,\"posX\":1000,\"posY\":-2000,\"posZ\":0}}";
            var s = JsonUtility.FromJson<AppSettings>(json);
            s.UpgradeSchema();
            Assert.AreEqual(3, s.version);
            var st = s.FindCharacterState("Lucia");
            Assert.AreEqual(1f, st.posX, 1e-6f);
            Assert.AreEqual(-2f, st.posY, 1e-6f);
            Assert.AreEqual(1.25f, st.scaleFactor, 1e-6f);
        }

        [Test]
        public void Normalize_ClampsLightAndPitch_AndFixesNaN()
        {
            var s = new AppSettings();
            var st = s.CharacterState("A");
            st.lightIntensity = 5f; st.cameraPitch = -40f;
            s.Normalize();
            Assert.AreEqual(2f, st.lightIntensity); Assert.AreEqual(-15f, st.cameraPitch);
            st.lightIntensity = float.NaN; st.cameraPitch = float.NaN;
            s.Normalize();
            Assert.AreEqual(1f, st.lightIntensity); Assert.AreEqual(0f, st.cameraPitch);
        }
```

- [ ] **Step 2: 실패 테스트 작성 — LegacyMigrationTests에 추가**

`Assets/Tests/EditMode/Settings/LegacyMigrationTests.cs` 클래스 끝에 추가(기존 L162 `Assert.AreEqual(1f, lucia.posX)`는 `Migrate` 직후 원값 검사라 그대로 둔다):
```csharp
        [Test]
        public void Migrate_StampsVersion2_SoV3UpgradeScalesLegacyWorldPositions()
        {
            var src = new FakeLegacySource();
            src.Data["Live2D_X"] = 1000f; src.Data["Live2D_Y"] = -500f; src.Data["Live2D_Z"] = 0f;
            var m = LegacyMigration.Migrate(src);
            Assert.AreEqual(2, m.version, "PlayerPrefs 위치는 구 세계(z=-2000) 단위 — v2로 찍어 v3 승격(÷1000)을 타야 한다");
            m.UpgradeSchema();
            Assert.AreEqual(3, m.version);
            var lucia = m.FindCharacterState("Lucia");
            Assert.AreEqual(1f, lucia.posX, 1e-6f);
            Assert.AreEqual(-0.5f, lucia.posY, 1e-6f);
        }
```

- [ ] **Step 3: 기존 단언 갱신**

- `Assets/Tests/EditMode/Settings/AppSettingsTests.cs:45` `Assert.AreEqual(2, s.version);` → `Assert.AreEqual(3, s.version);`
- `Assets/Tests/EditMode/Settings/SettingsServiceTests.cs` `Init_V1File_UpgradesToV2_AndPersistsOnSave` → 이름 `Init_V1File_UpgradesToV3_AndPersistsOnSave`, `Assert.AreEqual(2, SettingsService.Current.version)` → `3`, `StringAssert.Contains("\"version\": 2", …)` → `"\"version\": 3"`, 그리고 `Assert.IsTrue(st.hasPosition);` 다음 줄에 `Assert.AreEqual(0.001f, st.posX, 1e-7f);   // v1 posX 1 → v3 ÷1000` 추가.
- 같은 파일에서 `"version\": 2`나 `AreEqual(2, …version)`을 grep해 남은 곳이 있으면 전부 3으로.

- [ ] **Step 4: 실패 확인**

Run: 테스트 명령(필터 `ProjectLucia.Settings.Tests`)
Expected: 컴파일 오류(`lightIntensity` 없음) 또는 신규/갱신 테스트 FAIL.

- [ ] **Step 5: 구현 — AppSettings**

`CharacterState`(L31-37)를 다음으로 교체:
```csharp
    [Serializable]
    public class CharacterState
    {
        public string id = "";
        public float scaleFactor = 0f;      // 0 = 미설정 센티널(구 규약 유지), 무단위 배수
        public bool hasPosition = false;
        public float posX, posY, posZ;      // v3부터 미터(카메라 z=-2 세계). v2 이하는 구 세계(z=-2000) 단위 → UpgradeSchema가 ÷1000
        // ── 3D(VRM) 캐릭터 전용 뷰 설정(스펙 2026-08-17 §3.2). 2D 캐릭터는 읽지 않는다 ──
        public float lightIntensity = 1f;   // Directional Light 강도 0.2~2.0
        public float cameraPitch = 0f;      // 시야각(루트 X축 기울기, 도) -15~15
    }
```
`AppSettings` 상수(L126) 근처:
```csharp
        public const int CurrentVersion = 3;
        /// <summary>v2 이하 저장 위치(구 세계 z=-2000·루트 스케일 1000) → v3 미터 배율. Layout.CameraRig.LegacyPositionScale과 같은 값(0.001).</summary>
        public const float V2PositionScale = 0.001f;
```
`UpgradeSchema`(L186-203)를 다음으로 교체:
```csharp
        /// <summary>구 스키마 승격(멱등). v1: character.scaleFactor/pos* → characters.states["Lucia"]. v2: 저장 위치 ×0.001(미터).</summary>
        public void UpgradeSchema()
        {
            if (characters == null) characters = new CharactersSettings();
            if (version < 2)
            {
#pragma warning disable 618   // v1 필드 읽기/비우기는 이 승격 경로의 존재 이유다
                if (character.scaleFactor != 0f || character.hasPosition)
                {
                    var st = CharacterState(CharactersSettings.DefaultId);
                    st.scaleFactor = character.scaleFactor;
                    st.hasPosition = character.hasPosition;
                    st.posX = character.posX; st.posY = character.posY; st.posZ = character.posZ;
                }
                character.scaleFactor = 0f; character.hasPosition = false;
                character.posX = character.posY = character.posZ = 0f;
#pragma warning restore 618
                version = 2;
            }
            if (version < 3)
            {
                // 카메라 미터 단위 통일(스펙 2026-08-17 §2): 구 세계 위치 → ÷1000. hasPosition=false 행은 값이 무의미 — 손대지 않는다.
                foreach (var st in characters.states)
                {
                    if (!st.hasPosition) continue;
                    st.posX *= V2PositionScale; st.posY *= V2PositionScale; st.posZ *= V2PositionScale;
                }
                version = 3;
            }
        }
```
`Normalize` 끝의 상태 루프(L245-249)를 다음으로 교체:
```csharp
            foreach (var st in characters.states)
            {
                if (float.IsNaN(st.scaleFactor)) st.scaleFactor = 0f;
                if (float.IsNaN(st.posX) || float.IsNaN(st.posY) || float.IsNaN(st.posZ)) st.hasPosition = false;
                st.lightIntensity = float.IsNaN(st.lightIntensity) ? 1f : Mathf.Clamp(st.lightIntensity, 0.2f, 2f);
                st.cameraPitch = float.IsNaN(st.cameraPitch) ? 0f : Mathf.Clamp(st.cameraPitch, -15f, 15f);
            }
```

- [ ] **Step 6: 구현 — LegacyMigration**

`Assets/Scripts/ProjectLucia/Settings/LegacyMigration.cs` `Migrate` 시작부(L52-54):
```csharp
        public static AppSettings Migrate(ILegacySource src)
        {
            var s = new AppSettings();
            // PlayerPrefs의 Live2D_X/Y/Z는 구 세계(카메라 z=-2000) 단위 — v2 스키마 모양으로 채우고 version=2를 찍어
            // 호출자(SettingsService.Init)의 UpgradeSchema가 v3 승격(÷1000)을 적용하게 한다.
            s.version = 2;
```

- [ ] **Step 7: 통과 확인**

Run: 테스트 명령(필터 `ProjectLucia.Settings.Tests`)
Expected: failed=0(신규 5건 포함).

- [ ] **Step 8: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Settings/AppSettings.cs Assets/Scripts/ProjectLucia/Settings/LegacyMigration.cs Assets/Tests/EditMode/Settings/CharactersSettingsTests.cs Assets/Tests/EditMode/Settings/AppSettingsTests.cs Assets/Tests/EditMode/Settings/SettingsServiceTests.cs Assets/Tests/EditMode/Settings/LegacyMigrationTests.cs
git commit -m "feat(client): settings v3 — 캐릭터 저장 위치 미터 승격(÷1000)·lightIntensity/cameraPitch 추가

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 3: Live2D 정규화 기준 1/1000 — BaseScale 1

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Characters/CharacterLoader.cs:79-84`
- Test: `Assets/Tests/EditMode/Characters/CharacterLoaderTests.cs:107-112`

- [ ] **Step 1: 테스트 단언 갱신(먼저 실패하게)**

`CharacterLoaderTests.cs:107-112`를 다음으로 교체:
```csharp
            // 크기 정규화(스펙 2026-08-17 §2): 기준값 = 멜리사3 실측 캔버스 높이(1.414465) 그대로 → BaseScale 1.
            // 구 씬(루트 스케일 1000·카메라 z=-2000)과 화면 픽셀 결과가 같도록 카메라가 z=-2로 함께 옮겨졌다.
            Assert.Greater(CharacterLoader.ReferenceCanvasHeightUnits, 0f);
            Assert.AreEqual(1.414465f, CharacterLoader.ReferenceCanvasHeightUnits, 1e-6f);
            Assert.AreEqual(1f, c.BaseScale, 1e-3f);
            Assert.AreEqual(1f, root.transform.localScale.x, 1e-3f);
            Assert.AreEqual(1f, root.transform.localScale.z, 1e-3f);
            var ci = c.Model.CanvasInformation;
            Assert.AreEqual(1.414465f, ci.CanvasHeight / ci.PixelsPerUnit, 1e-4f);   // 상수의 근거(멜리사3 캔버스 실측)
```

- [ ] **Step 2: 실패 확인**

Run: 테스트 명령(필터 `ProjectLucia.Characters.Tests.CharacterLoaderTests`)
Expected: `Expected: 1.414465f ... But was: 1414.465f` FAIL.

- [ ] **Step 3: 구현**

`CharacterLoader.cs:79-84`를 다음으로 교체:
```csharp
        /// <summary>
        /// 기준 캔버스 높이(월드 단위 = 미터) = 멜리사3 실측 CanvasHeight/PixelsPerUnit(1.414465).
        /// 세계 단위 통일(스펙 2026-08-17 §2): 카메라 z=-2·FOV 60 세계에서 멜리사3 BaseScale=1,
        /// 다른 모델은 같은 화면 높이로 정규화된다. (구 씬은 루트 스케일 1000·카메라 z=-2000 — 픽셀 결과 동일.)
        /// </summary>
        public const float ReferenceCanvasHeightUnits = 1.414465f; // 2026-08-15 멜리사3 실측 (2026-08-17 ×1000 제거)
```

- [ ] **Step 4: 통과 확인**

Run: 테스트 명령(필터 `ProjectLucia.Characters.Tests`)
Expected: failed=0.

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Characters/CharacterLoader.cs Assets/Tests/EditMode/Characters/CharacterLoaderTests.cs
git commit -m "refactor(client): Live2D 정규화 기준 1.414465(미터) — BaseScale 1000→1

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 4: 코드의 깊이 상수·시선 평면 정리

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Server/SaveController.cs:225`
- Modify: `Assets/Scripts/ProjectLucia/Live2D/CubismLookTarget.cs:88-108`

둘 다 Assembly-CSharp(테스트 어셈블리 없음) — 컴파일 확인 + 스모크. `ProjectLucia.Layout`은 autoReferenced라 using만 추가하면 된다.

- [ ] **Step 1: SaveController 깊이 상수 교체**

`SaveController.cs` 상단 using 블록(L2-7: `using ProjectLucia.GUI;` … `using S = …`)에 `using ProjectLucia.Layout;` 한 줄 추가. L225:
```csharp
            Vector3 screenCenter = new Vector3(Screen.width / 2f, Screen.height / 2f, 2000f);
```
→
```csharp
            // 캐릭터 평면(z=0)까지의 카메라 거리 — 씬 카메라와 같은 단일 출처(CameraRig, 스펙 2026-08-17 §2)
            Vector3 screenCenter = new Vector3(Screen.width / 2f, Screen.height / 2f, CameraRig.Distance);
```

- [ ] **Step 2: CubismLookTarget — 폴백·평면 z를 캐릭터 루트 기준으로**

`CubismLookTarget.cs` L88-108 구간을 다음으로 교체(주석 포함):
```csharp
            var root = _gameManager != null ? _gameManager.Live2DGameObject : null;

            // 시선 추적 비활성화 조건 체크
            if (!IsActive())
            {
                // 비활성 시 정면 = 모델 루트 위치. (앵커 GO는 월드 원점 근처 고정이라 세계가 미터 단위가 된 뒤로는
                // 캐릭터가 원점에서 1m만 떨어져도 원점을 쳐다보게 된다 — 구 세계에선 /1000이라 티가 안 났을 뿐.)
                if (root != null) return root.transform.position;
                return live2dCorsor != null ? live2dCorsor.position : transform.position;
            }

            if (_cam == null || live2dCorsor == null)
            {
                return root != null ? root.transform.position : transform.position;
            }

            // 마우스 좌표를 월드 좌표로 변환 (Legacy Input 사용) — 타깃 평면은 캐릭터 루트의 z(없으면 앵커 z)
            float planeZ = root != null ? root.transform.position.z : live2dCorsor.position.z;
            float targetZ = planeZ + planeZOffset;
            Vector3 screenPos = Input.mousePosition;

            // 카메라로부터의 거리 계산
            Vector3 mousePos = new Vector3(screenPos.x, screenPos.y, targetZ - _cam.transform.position.z);
            var worldTarget = _cam.ScreenToWorldPoint(mousePos);
```

- [ ] **Step 3: 컴파일 확인**

Run: `& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -nographics -quit -projectPath "C:\Users\USERNAME\Documents\GitHub\ProjectLucia" -logFile "$env:TEMP\lucia-compile.log"` → 대기 → `Select-String -Path "$env:TEMP\lucia-compile.log" -Pattern "error CS"`
Expected: 매치 없음.

- [ ] **Step 4: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Server/SaveController.cs Assets/Scripts/ProjectLucia/Live2D/CubismLookTarget.cs
git commit -m "refactor(client): 중앙 배치 깊이 CameraRig.Distance·시선 평면/폴백을 캐릭터 루트 기준으로

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 5: `CameraRigBaker` — MainScene 카메라를 상수로 굽기

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Editor/CameraRigBaker.cs`
- Modify(산출물): `Assets/Scenes/MainScene.unity`

실측(2026-08-17): Main Camera GO `Main Camera`(tag MainCamera, fileID 963194225), Camera 컴포넌트 963194227 — near 0.3 / far 3000 / fov 60 / 원근 / clear 2, Transform 963194228 position (0,0,-2000). 씬에는 월드 렌더러·조명 없음, 캔버스 4개 전부 Screen Space Overlay(플레인 거리 무관).

- [ ] **Step 1: 베이커 작성**

`Assets/Scripts/ProjectLucia/Editor/CameraRigBaker.cs`:
```csharp
using System;
using ProjectLucia.Layout;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectLucia.EditorTools
{
    /// <summary>
    /// MainScene Main Camera를 CameraRig 상수로 굽는다(스펙 2026-08-17 §2). 멱등 — 값이 같으면 씬을 건드리지 않는다.
    /// 헤드리스: -batchmode -quit -executeMethod ProjectLucia.EditorTools.CameraRigBaker.Bake
    /// </summary>
    public static class CameraRigBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";

        [MenuItem("Tools/Lucia/Bake Camera Rig")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var cam = FindMainCamera() ?? throw new Exception("MainCamera 태그 카메라 없음");

            bool changed = false;
            var t = cam.transform;
            var wantPos = new Vector3(0f, 0f, -CameraRig.Distance);
            if (t.position != wantPos) { t.position = wantPos; changed = true; }
            if (t.rotation != Quaternion.identity) { t.rotation = Quaternion.identity; changed = true; }
            if (cam.orthographic) { cam.orthographic = false; changed = true; }
            if (!Mathf.Approximately(cam.fieldOfView, CameraRig.FieldOfView)) { cam.fieldOfView = CameraRig.FieldOfView; changed = true; }
            if (!Mathf.Approximately(cam.nearClipPlane, CameraRig.NearClip)) { cam.nearClipPlane = CameraRig.NearClip; changed = true; }
            if (!Mathf.Approximately(cam.farClipPlane, CameraRig.FarClip)) { cam.farClipPlane = CameraRig.FarClip; changed = true; }

            SelfCheck(cam);
            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
                AssetDatabase.SaveAssets();
            }
            Debug.Log($"[CameraRigBaker] {(changed ? "갱신" : "변경 없음")} — pos {t.position}, fov {cam.fieldOfView}, near {cam.nearClipPlane}, far {cam.farClipPlane}");
        }

        static Camera FindMainCamera()
        {
            foreach (var go in GameObject.FindGameObjectsWithTag("MainCamera"))
            {
                var c = go.GetComponent<Camera>();
                if (c != null) return c;
            }
            return null;
        }

        static void SelfCheck(Camera cam)
        {
            if (cam.orthographic) throw new Exception("SelfCheck: 원근 카메라여야 한다");
            if (Mathf.Abs(cam.transform.position.z + CameraRig.Distance) > 1e-4f) throw new Exception("SelfCheck: 카메라 z ≠ -Distance");
            if (Mathf.Abs(cam.transform.position.x) > 1e-4f || Mathf.Abs(cam.transform.position.y) > 1e-4f)
                throw new Exception("SelfCheck: 카메라 x/y가 0이 아니다(CubismLookController Center 전제)");
            if (cam.nearClipPlane >= CameraRig.Distance) throw new Exception("SelfCheck: near가 캐릭터 평면보다 멀다");
            if (cam.farClipPlane <= CameraRig.Distance) throw new Exception("SelfCheck: far가 캐릭터 평면보다 가깝다");
        }
    }
}
```

- [ ] **Step 2: 헤드리스 실행**

Run: `& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -quit -projectPath "C:\Users\USERNAME\Documents\GitHub\ProjectLucia" -executeMethod ProjectLucia.EditorTools.CameraRigBaker.Bake -logFile "$env:TEMP\lucia-bake.log"` → 대기 → `Select-String -Path "$env:TEMP\lucia-bake.log" -Pattern "CameraRigBaker|error CS|Exception"`
Expected: `[CameraRigBaker] 갱신 — pos (0.00, 0.00, -2.00), fov 60, near 0.01, far 100`, 오류 없음.

- [ ] **Step 3: 씬 diff가 카메라 4값뿐인지 확인**

Run(Bash): `cd C:/Users/USERNAME/Documents/GitHub/ProjectLucia && git diff --stat -- Assets/Scenes/MainScene.unity && git diff -- Assets/Scenes/MainScene.unity | grep '^[-+] ' | grep -v '^[-+]\s*$'`
Expected: `near clip plane: 0.3→0.01`, `far clip plane: 3000→100`, `m_LocalPosition: {x: 0, y: 0, z: -2000}→{... z: -2}` 정도의 줄만(카메라 GO 963194227/963194228 블록 안). 다른 오브젝트 줄이 섞여 있으면 중단·보고.

- [ ] **Step 4: 멱등 재실행**

Run: Step 2 명령 다시 → 로그에 `[CameraRigBaker] 변경 없음`, 그리고 `git diff --stat -- Assets/Scenes/MainScene.unity`의 줄 수가 Step 3과 동일(재실행이 diff를 늘리지 않음).

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Editor/CameraRigBaker.cs Assets/Scripts/ProjectLucia/Editor/CameraRigBaker.cs.meta Assets/Scenes/MainScene.unity
git commit -m "feat(client): CameraRigBaker — MainScene 카메라 z=-2·near 0.01·far 100(미터 세계)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 6: 전체 테스트·잔여 상수 감사·문서

**Files:**
- Modify: `docs/superpowers/plans/2026-08-17-camera-meters.md`(이 문서 하단 검증 기록)
- Modify(필요 시): 감사에서 발견된 파일

- [ ] **Step 1: 잔여 월드 단위 상수 감사**

Run(Bash): `cd C:/Users/USERNAME/Documents/GitHub/ProjectLucia && grep -rn "2000f\|1000f\|1414\|2309\|-2000" Assets/Scripts/ProjectLucia --include=*.cs | grep -v "ThirdParty\|DefaultExecutionOrder\|Order(-1000)\|실행 순서\|Milli\|milli\|Sleep\|Delay\|imeout\|ActionManager\|StreamingVad\|WindowsFileBrowser\|BirthDate\|GuideMarkdown\|CameraRig\|// "`
Expected: 매치 없음(주석 제외). 남은 게 있으면 `CameraRig` 상수 참조로 바꾸고 이 Task 커밋에 포함(어떤 파일을 왜 바꿨는지 검증 기록에 적는다). 2026-08-17 사전 실측으로 코드상 후보는 `SaveController.cs:225`(Task 4에서 처리) 하나였고, 드래그(`DragThresholdPx` 4px)·바운즈 안정화(4/6px)·위성 레이아웃·배율(`scaleFactor` 무단위)은 전부 픽셀/투영 기반이라 무변경.

- [ ] **Step 2: 전체 테스트**

Run: 테스트 명령(필터 `ProjectLucia.Layout.Tests|ProjectLucia.Settings.Tests|ProjectLucia.Characters.Tests`)
Expected: failed=0, total = 기준선 + 9(Layout 3 + Settings 5 + Characters 0 + 이름 변경분 0 → 정확한 숫자는 실측).

- [ ] **Step 3: 검증 기록 작성**

이 문서 하단 "검증 기록"에 커밋 SHA·테스트 숫자(기준선/최종)·감사 결과·미결 스모크를 적는다.

- [ ] **Step 4: 커밋**

```bash
git add docs/superpowers/plans/2026-08-17-camera-meters.md
git commit -m "docs(client): 카메라 미터 통일 계획 검증 기록

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

## 수동 스모크(사람) — 스펙 §2.2

빌드 전에 **구 빌드(`Builds/LuciaProject.exe`) 기동 스크린샷을 먼저 찍어 둔다**(비교 기준). 그 다음 새 빌드.

1. 멜리사3 픽셀 높이: 구/신 빌드 같은 해상도·같은 배율(설정 리셋 상태)에서 스크린샷 → 캐릭터 세로 픽셀 ±1px 동일.
2. 드래그: 마우스 따라 1:1 이동, 놓으면 저장(디버그 로그 위치값이 ±2 안쪽 소수 — 예 `0.31 : -0.12 : 0`).
3. 배율: 휠·슬라이더 → 발 위치 고정 확대/축소, 위성 UI 배율 연동.
4. 위성 UI: 말풍선·입력창·아이콘이 캐릭터 옆에 정상 배치, 아이콘 근접 표시.
5. 터치: 파츠 클릭 → 터치 모션. 매핑 창 "캐릭터에서 고르기" 동작.
6. 시선: 마우스 추적 감도가 구 빌드와 체감 동일(화면 끝에서 최대 각). 시선 끄면 정면(캐릭터를 원점에서 멀리 끌어다 놓아도 정면).
7. 저장 위치 복원: 구 빌드에서 캐릭터를 우상단에 두고 종료 → 새 빌드 기동 시 같은 자리(settings.json `"version": 3`, posX/posY가 ÷1000 됨). 설정 리셋 → 중앙 복귀.

추가: 캐릭터 교체(Hiyori 등 다른 Live2D) 후에도 화면 높이 동일·정렬/마스크 정상.

## 검증 기록

- 2026-08-17 실행(subagent-driven). 브랜치 `camera-meters`(master d0463d8a 기준).
- 커밋: Task 1 `deb84b90`(CameraRig) · Task 2 `9a7df24b` + 리뷰 반영 `f313ff86`(settings v3, Init 저장 전 승격 + 결선 테스트) · Task 3 `ea378a63`(BaseScale 1) · Task 4 `15430a69`(깊이 상수·시선 평면) · Task 5 `239648c8`(CameraRigBaker + 씬 3줄) · Task 6 `09f66606`(검증 기록) · 최종 리뷰 Minor 정리(시선 폴백 주석 정정·베이커 부모 단언) 후속 커밋 1건
- 테스트: 기준선 343/343(변경 전) → 최종 352/352, failed 0 (Layout +3, Settings +6). 서드파티 실패 0.
- 씬 diff: `near clip plane 0.3→0.01`, `far clip plane 3000→100`, `Main Camera m_LocalPosition z -2000→-2` — 3줄만. 베이커 멱등 재실행 "변경 없음" 확인.
- 잔여 상수 감사: 코드 매치 1건 `GUI/FrameCounter.cs:64`(`_deltaTime * 1000f` — 초→ms 환산, 월드 단위 무관, 무변경). 월드 단위 깊이/스케일 상수 잔재 없음(`CameraRig.LegacyDistance`·`AppSettings` v3 승격 배율은 의도된 참조). 주석 감사: `Characters/CharacterLoader.cs:303` "캐릭터 배치 좌표(수백 단위)" → "(구 씬 기준 수백 단위)"로 과거형 정정(코드 무변경). 그 외 `CharacterLoader.cs:82·305`, `CubismLookTarget.cs:94`, `AppSettings.cs:36·130`, `LegacyMigration.cs:54`는 이미 "구 씬/구 세계" 과거형으로 서술 — 그대로.
- 리뷰: Task 1·2 스펙/품질 리뷰 승인(Task 2 Minor 2건 반영), Task 3·4·5는 diff가 계획 원문과 동일해 컨트롤러가 직접 대조. 최종 리뷰(전체 브랜치): Critical/Important 0, Minor 6(주석 정확성·SelfCheck 보강 반영, 나머지 기록), 머지 가능 판정.
- 2026-08-17 사용자 실빌드 스모크: 7항목 전부 통과(구/신 빌드 픽셀 높이 동일·위치 복원·드래그·배율·위성 UI·터치·시선) + 다른 Live2D 캐릭터 교체 정상. → master 병합.
