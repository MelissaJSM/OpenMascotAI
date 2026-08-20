# VRM 3D 아바타 2A — 코어(패키지·로더·드라이버·표정/시선/립싱크/터치) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `Characters/<id>/*.vrm`를 Live2D 캐릭터와 같은 라이브러리·호스트로 로드해 화면에 세우고, 감정 4슬롯 표정·깜빡임·립싱크·시선(눈+머리)·절차적 안식자세/호흡·본 그룹 터치·조명·시야각 기울기까지 동작시킨다. `.vrma` 모션 재생(2B)과 설정 UI 통합(2C)은 후속 계획.

**Architecture:** UniVRM(`com.vrmc.gltf`+`com.vrmc.vrm` v0.131.2)을 UPM으로 넣고 `ProjectLucia.Characters` asm이 참조한다. 매니페스트 v2에 `type/vrm/partGroups[].bones`가 붙고, `CharacterLibrary`가 폴더의 `.vrm`을 캐릭터로 인식·가져오기(.vrm+.vrma만 복사)·자동 매핑(`VrmInfoReader`가 GLB JSON만 읽어 표정 키·메타를 뽑음)한다. `VrmCharacterLoader`가 `Vrm10.LoadPathAsync`로 인스턴스를 만들어 `Root/TiltPivot/<Vrm10Instance>` 계층에 세우고(카메라 쪽을 보게 180° 판정), 본 캡슐 콜라이더(`VrmHitZone`)·Directional Light를 붙인 뒤 `VrmDriver`(MonoBehaviour)가 매 LateUpdate에 [절차적 포즈 → 머리 조준 → 표정/깜빡임/립싱크 가중치 → `Runtime.Process()`]를 돈다. 소비자(`CharacterHitService`·`EmotialController`·`CharacterBoundsUtil`·부트스트랩)는 `LoadedCharacter.Kind`로 분기한다.

**Tech Stack:** Unity 6000.3.5f2 Built-in RP, UniVRM v0.131.2(VRM 1.0 API + 0.x 마이그레이션), NUnit EditMode(`ProjectLucia.Characters.Tests`), Cubism SDK 5-r.3(Live2D 경로 무변경)

**스펙:** `docs/superpowers/specs/2026-08-17-vrm-avatar-and-camera-meters-design.md` §3·§4(모션 제외)·§6

---

**작업 규칙(캐릭터 교체 1~3부·카메라 미터와 동일)** — 브랜치 `vrm-avatar`(master `bfa262c0` 기준, 이미 생성됨). 리포 루트는 홈 디렉터리: `cd C:/Users/USERNAME/Documents/GitHub/ProjectLucia` 후 **파일 단위 상대 경로로만 `git add`**(디렉터리 add 금지), `git status`는 경로 한정, commit은 타임아웃 5분 후 `git log --oneline -1`로 확인. 새 `.cs`는 Unity가 만든 `.meta`를 함께 add. 작업 트리의 사용자 미커밋 수정 3건(`GUI/FadeControllerUser.cs`·`GUI/IconVisibilityController.cs`·`GUI/SatelliteLayoutEngine.cs`)은 **건드리지도, add 하지도 않는다**. 테스트: **Unity 에디터가 열려 있으면 닫지 말고 BLOCKED 보고**. `& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath "C:\Users\USERNAME\Documents\GitHub\ProjectLucia" -runTests -testPlatform EditMode -testFilter "ProjectLucia.Characters.Tests" -testResults "$env:TEMP\lucia-tests.xml" -logFile "$env:TEMP\lucia-tests.log"`(**`-quit` 금지**), `while (Get-Process Unity -ErrorAction SilentlyContinue) { Start-Sleep 5 }` 후 XML의 `<test-run ... total= passed= failed=`를 읽는다. 컴파일만: `-batchmode -nographics -quit -projectPath ... -logFile "$env:TEMP\lucia-compile.log"` 후 `error CS` 검색. 커밋 메시지 `feat(client)/fix(client)/refactor(client)/docs(client)` + 마지막 줄 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`. **기준선(2026-08-17)**: Layout|Settings|Characters 352/352, Characters 단독 155.

**UniVRM API(2026-08-17 v0.131.2 소스 실측 — 이 이름을 쓴다)**
- `UniVRM10.Vrm10.LoadPathAsync(string path, bool canLoadVrm0X = true, ControlRigGenerationOption = Generate, bool showMeshes = true, IAwaitCaller awaitCaller = null, …)` → `Task<Vrm10Instance>`. 0.x는 자동 마이그레이션(표정 joy→happy, sorrow→sad, fun→relaxed, a/i/u/e/o→aa/ih/ou/ee/oh, blink_l/r→blinkLeft/Right, lookup…→lookUp…, presetName "unknown"은 name으로 재해석, 그 외 custom).
- `UniGLTF.ImmediateCaller`(동기, 테스트) / `UniGLTF.RuntimeOnlyAwaitCaller()`(런타임 프레임 분산). `UniGLTF.RuntimeGltfInstance`(인스턴스 GO 컴포넌트): `.ShowMeshes()`, `.EnableUpdateWhenOffscreen()`, `.Dispose()`(GO+리소스 파괴; GO 파괴 시 `OnDestroy`도 리소스 파괴).
- `Vrm10Instance`: `.UpdateType = Vrm10Instance.UpdateTypes.None`, `.Runtime`(`Vrm10Runtime`: `.Process()` — 순서 VrmAnimation→ControlRig→Constraints→LookAt→Expression→SpringBone), `.LookAtTargetType = VRM10ObjectLookAt.LookAtTargetTypes.SpecifiedTransform`, `.LookAtTarget`(Transform), `.Humanoid.GetBoneTransform(HumanBodyBones)`(실제 본), `.SpringBone.Springs`(리스트), `.Vrm.Meta`(`VRM10ObjectMeta`: `Name`, `Authors`, `Redistribution`…; 0.x는 비어 있을 수 있음).
- `Vrm10Runtime.Expression`(`Vrm10RuntimeExpression`): `.ExpressionKeys`(IReadOnlyList<ExpressionKey>), `.SetWeight(ExpressionKey, float)`, `.GetWeight`. `ExpressionKey`: `.Name`, `.Preset`(`ExpressionPreset` enum: custom, happy, angry, sad, relaxed, surprised, aa, ih, ou, ee, oh, blink, blinkLeft, blinkRight, lookUp, lookDown, lookLeft, lookRight, neutral), `ExpressionKey.CreateFromPreset(preset)`, `ExpressionKey.CreateCustom(name)`.
- `Vrm10Runtime.ControlRig`(`Vrm10RuntimeControlRig`): `.GetBoneTransform(HumanBodyBones)` → **컨트롤 본**(정규화: localRotation identity = T포즈, 축은 모델 루트 공간과 정렬). 여기에 localRotation을 쓰면 `Process()`가 실제 본에 반영한다. `((INormalizedPoseApplicable)ControlRig).SetRawHipsPosition(Vector3 rootSpace)`, `((ITPoseProvider)ControlRig).GetWorldTransform(bone)?.Translation`(T포즈 루트 공간 위치).
- 셰이더 이름: `"VRM10/MToon10"`, `"UniGLTF/UniUnlit"`, PBR 폴백 `"Standard"` — Resources에 없으므로 **Always Included Shaders에 넣어야 빌드에서 로드된다**.
- asmdef 이름: `VRM10`, `UniGLTF`, `UniGLTF.Utils`, `UniHumanoid`. UniJSON은 `UniGLTF` asm 안(`UniJSON.JsonParser.Parse(string)` → `JsonNode`: `["key"]`, `.TryGet(key, out JsonNode)`, `.ArrayItems()`, `.ObjectItems()`(KeyValuePair<JsonNode,JsonNode>), `.GetString()`, `.GetInt32()`, `.IsArray()`, `.IsMap()`).

**파일 구조**

| 파일 | 역할 |
|---|---|
| Modify `Packages/manifest.json`(+`packages-lock.json`) | UniVRM 2패키지 |
| Modify `Assets/Scripts/ProjectLucia/Characters/ProjectLucia.Characters.asmdef`, `Assets/Tests/EditMode/Characters/ProjectLucia.Characters.Tests.asmdef` | `VRM10`·`UniGLTF`·`UniGLTF.Utils`·`UniHumanoid` 참조 |
| Create `Assets/Scripts/ProjectLucia/Editor/VrmShaderIncludeBaker.cs` (+ Modify `ProjectSettings/GraphicsSettings.asset`) | Always Included Shaders에 MToon10/UniUnlit/Standard 추가(멱등) |
| Create `Assets/Scripts/ProjectLucia/Characters/Vrm/VrmInfo.cs` | GLB 헤더+JSON만 읽어 VRM 버전·표정 키(1.0 이름으로 정규화)·메타·본/스프링 수 |
| Modify `Characters/CharacterManifest.cs` | schema 2: `type`, `vrm`, `PartGroup.bones`, `Kind`, Validate 분기 |
| Create `Characters/Vrm/VrmBoneGroups.cs` | 터치 6그룹 정의(토큰↔본, 캡슐 스펙) |
| Modify `Characters/CharacterAutoMapper.cs` | `BuildVrm` |
| Modify `Characters/CharacterLibrary.cs`, `Characters/CharacterHost.cs` | 종류 판별·`.vrm` 가져오기(.vrm+.vrma 복사)·비동기 부팅 |
| Create `Characters/Vrm/{ExpressionFader,BlinkTimer,LipSyncLevel,HeadAim,BreathingLayer}.cs` | 드라이버 순수 부품 |
| Create `Characters/Vrm/{VrmHitZone,VrmHitColliders,VrmSceneLight,VrmCharacterLoader,VrmDriver}.cs` | 로더·콜라이더·조명·드라이버 |
| Modify `Characters/CharacterLoader.cs` | `LoadedCharacter.Kind/Vrm/VrmDriver/TiltPivot`, `LoadAsync` 분기, Dispose |
| Modify `Live2D/{CharacterHitService,CharacterDragController,CharacterBoundsUtil,CharacterScaleController,EmotialController}.cs`, `GUI/UiRuntimeBootstrap.cs`, `GUI/CharacterUi/{CharacterMappingController,CharacterCardController}.cs` | 소비자 분기·배선·가져오기 필터 |
| Tests `Assets/Tests/EditMode/Characters/{VrmInfoTests,VrmManifestTests,VrmAutoMapperTests,VrmLibraryTests,VrmDriverPartsTests,VrmLoaderTests}.cs` | 순수 테스트 + RadDoll 조건부 로드 테스트 |

**테스트 자산**: `<프로젝트>/CharacterPacks/RadDoll/RadDollV3_VRM.vrm`(VRM 0.0, 45MB, 표정 17·본 29·SpringBone 5그룹·MToon 10) — 재배포 금지 라이선스, 커밋·동봉 금지, 배포 전 삭제. 테스트는 파일 없으면 `Assert.Ignore`.

---

### Task 1: UniVRM 도입 + asmdef 참조 + Always Included Shaders

**Files:**
- Modify: `Packages/manifest.json`, `Packages/packages-lock.json`(Unity가 갱신)
- Modify: `Assets/Scripts/ProjectLucia/Characters/ProjectLucia.Characters.asmdef`, `Assets/Tests/EditMode/Characters/ProjectLucia.Characters.Tests.asmdef`
- Create: `Assets/Scripts/ProjectLucia/Editor/VrmShaderIncludeBaker.cs`
- Modify(산출물): `ProjectSettings/GraphicsSettings.asset`

- [ ] **Step 1: manifest.json에 패키지 추가**

`Packages/manifest.json`의 `"dependencies"` 안, `"com.kyub.emojisearch"` 줄 앞에 추가(알파벳 순 유지):
```json
    "com.vrmc.gltf": "https://github.com/vrm-c/UniVRM.git?path=/Packages/UniGLTF#v0.131.2",
    "com.vrmc.vrm": "https://github.com/vrm-c/UniVRM.git?path=/Packages/VRM10#v0.131.2",
```
(`com.vrmc.vrm`은 `com.unity.timeline`(있음 1.8.10)과 `com.vrmc.gltf`에 의존. `com.vrmc.gltf`는 `com.unity.mathematics`·`com.unity.test-framework`에 의존 — 이미 있음.)

- [ ] **Step 2: asmdef 참조 추가**

`ProjectLucia.Characters.asmdef`의 `"references"`를 `[ "Live2D.Cubism", "ProjectLucia.Settings", "VRM10", "UniGLTF", "UniGLTF.Utils", "UniHumanoid" ]`로. `ProjectLucia.Characters.Tests.asmdef`의 `"references"`에도 `"VRM10", "UniGLTF", "UniGLTF.Utils", "UniHumanoid"` 추가(기존 5개 유지).

- [ ] **Step 3: 컴파일(패키지 해석) 확인**

Run: 컴파일 명령 → 로그에서 `error CS` 없음, `Select-String -Path "$env:TEMP\lucia-compile.log" -Pattern "com.vrmc|UniVRM|Cannot resolve|git"` 로 패키지 해석 오류 없는지 확인. `Packages/packages-lock.json`에 `com.vrmc.gltf`/`com.vrmc.vrm` 항목이 생겼는지 `Select-String -Path Packages/packages-lock.json -Pattern "com.vrmc"`.
Expected: 오류 없음, lock에 2항목. **실패(네트워크·git 없음)면 BLOCKED 보고** — 폴백은 사람이 UniVRM `.unitypackage`를 넣는 것(스펙 §7).

- [ ] **Step 4: 셰이더 포함 베이커 작성**

`Assets/Scripts/ProjectLucia/Editor/VrmShaderIncludeBaker.cs`:
```csharp
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ProjectLucia.EditorTools
{
    /// <summary>
    /// 런타임 VRM 로드가 Shader.Find로 찾는 셰이더를 GraphicsSettings의 Always Included Shaders에 넣는다(스펙 2026-08-17 §3.1).
    /// UniVRM 셰이더는 Resources에 없어 빌드에서 스트립되기 때문. 멱등 — 이미 있으면 건드리지 않는다.
    /// 헤드리스: -batchmode -quit -executeMethod ProjectLucia.EditorTools.VrmShaderIncludeBaker.Bake
    /// </summary>
    public static class VrmShaderIncludeBaker
    {
        public static readonly string[] RequiredShaders = { "VRM10/MToon10", "UniGLTF/UniUnlit", "Standard" };
        const string GraphicsSettingsPath = "ProjectSettings/GraphicsSettings.asset";
        const string ArrayProperty = "m_AlwaysIncludedShaders";

        [MenuItem("Tools/Lucia/Bake VRM Shader Includes")]
        public static void Bake()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath(GraphicsSettingsPath);
            if (assets == null || assets.Length == 0) throw new Exception("GraphicsSettings.asset 로드 실패");
            var so = new SerializedObject(assets[0]);
            var arr = so.FindProperty(ArrayProperty) ?? throw new Exception(ArrayProperty + " 없음");

            var present = new HashSet<string>();
            for (int i = 0; i < arr.arraySize; i++)
            {
                var sh = arr.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (sh != null) present.Add(sh.name);
            }
            int added = 0;
            foreach (var name in RequiredShaders)
            {
                if (present.Contains(name)) continue;
                var shader = Shader.Find(name) ?? throw new Exception("셰이더를 찾을 수 없음(패키지 미설치?): " + name);
                arr.InsertArrayElementAtIndex(arr.arraySize);
                arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = shader;
                added++;
            }
            if (added > 0)
            {
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
            SelfCheck();
            Debug.Log($"[VrmShaderIncludeBaker] {(added > 0 ? added + "개 추가" : "변경 없음")} — " + string.Join(", ", RequiredShaders));
        }

        static void SelfCheck()
        {
            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath(GraphicsSettingsPath)[0]);
            var arr = so.FindProperty(ArrayProperty);
            var present = new HashSet<string>();
            for (int i = 0; i < arr.arraySize; i++)
            {
                var sh = arr.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                if (sh != null) present.Add(sh.name);
            }
            foreach (var name in RequiredShaders)
                if (!present.Contains(name)) throw new Exception("SelfCheck: Always Included에 없음 — " + name);
        }
    }
}
```

- [ ] **Step 5: 베이커 실행 + 멱등 확인**

Run: `& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -quit -projectPath "C:\Users\USERNAME\Documents\GitHub\ProjectLucia" -executeMethod ProjectLucia.EditorTools.VrmShaderIncludeBaker.Bake -logFile "$env:TEMP\lucia-bake.log"` → 대기 → `Select-String -Path "$env:TEMP\lucia-bake.log" -Pattern "VrmShaderIncludeBaker|Exception|error CS"`
Expected: `3개 추가`(Standard가 이미 있으면 2개). 재실행 → `변경 없음`. `git diff --stat -- ProjectSettings/GraphicsSettings.asset` 로 `m_AlwaysIncludedShaders` 항목만 늘었는지 확인.

- [ ] **Step 6: 커밋**

```bash
git add Packages/manifest.json Packages/packages-lock.json Assets/Scripts/ProjectLucia/Characters/ProjectLucia.Characters.asmdef Assets/Tests/EditMode/Characters/ProjectLucia.Characters.Tests.asmdef Assets/Scripts/ProjectLucia/Editor/VrmShaderIncludeBaker.cs Assets/Scripts/ProjectLucia/Editor/VrmShaderIncludeBaker.cs.meta ProjectSettings/GraphicsSettings.asset
git commit -m "feat(client): UniVRM v0.131.2 도입 — UPM 2패키지·Characters asm 참조·MToon10/UniUnlit/Standard Always Included

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 2: `VrmInfo` — GLB 헤더+JSON 리더(표정 키 정규화·메타)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Characters/Vrm/VrmInfo.cs`
- Test: `Assets/Tests/EditMode/Characters/VrmInfoTests.cs`

- [ ] **Step 1: 실패 테스트**

`Assets/Tests/EditMode/Characters/VrmInfoTests.cs`:
```csharp
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using ProjectLucia.Characters.Vrm;

namespace ProjectLucia.Characters.Tests
{
    public static class RadDollPack
    {
        public static string Path => System.IO.Path.Combine(LuciaPack.PackRoot, "RadDoll", "RadDollV3_VRM.vrm");
        public static void RequireOrIgnore()
        {
            if (!File.Exists(Path)) Assert.Ignore("CharacterPacks/RadDoll/RadDollV3_VRM.vrm 없음(테스트 전용 자산) — 건너뜀");
        }
    }

    /// <summary>테스트용 최소 GLB — JSON 청크만 있는 컨테이너(바이너리 청크 없음).</summary>
    public static class GlbBuilder
    {
        public static byte[] FromJson(string json)
        {
            var body = Encoding.UTF8.GetBytes(json);
            int pad = (4 - body.Length % 4) % 4;
            var chunk = new byte[body.Length + pad];
            System.Array.Copy(body, chunk, body.Length);
            for (int i = body.Length; i < chunk.Length; i++) chunk[i] = 0x20;   // 스펙: JSON 청크 패딩은 공백
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            w.Write(0x46546C67u);              // "glTF"
            w.Write(2u);
            w.Write((uint)(12 + 8 + chunk.Length));
            w.Write((uint)chunk.Length);
            w.Write(0x4E4F534Au);              // "JSON"
            w.Write(chunk);
            w.Flush();
            return ms.ToArray();
        }
    }

    public class VrmInfoTests
    {
        [Test]
        public void Vrm0_ReadsPresetsNormalizedTo10Names_AndCustom()
        {
            var json = "{\"asset\":{\"version\":\"2.0\"},\"extensionsUsed\":[\"VRM\"],\"extensions\":{\"VRM\":{" +
                       "\"specVersion\":\"0.0\",\"meta\":{\"title\":\"Doll\",\"author\":\"A\",\"licenseName\":\"Redistribution_Prohibited\"}," +
                       "\"humanoid\":{\"humanBones\":[{\"bone\":\"hips\"},{\"bone\":\"head\"}]}," +
                       "\"blendShapeMaster\":{\"blendShapeGroups\":[{\"name\":\"Joy\",\"presetName\":\"joy\"},{\"name\":\"A\",\"presetName\":\"a\"}," +
                       "{\"name\":\"Blink_L\",\"presetName\":\"blink_l\"},{\"name\":\"Wink\",\"presetName\":\"unknown\"},{\"name\":\"Fun\",\"presetName\":\"unknown\"}]}," +
                       "\"secondaryAnimation\":{\"boneGroups\":[{},{}]}}}}";
            var info = VrmInfo.FromBytes(GlbBuilder.FromJson(json));
            Assert.IsNotNull(info);
            Assert.IsTrue(info.IsVrm0);
            Assert.AreEqual("Doll", info.Title);
            Assert.AreEqual("A", info.Author);
            Assert.AreEqual(2, info.HumanBoneCount);
            Assert.AreEqual(2, info.SpringBoneGroupCount);
            CollectionAssert.AreEquivalent(new[] { "happy", "aa", "blinkLeft", "Wink", "relaxed" }, info.ExpressionKeys);
            Assert.IsTrue(info.HasExpression("happy")); Assert.IsFalse(info.HasExpression("sad"));
        }

        [Test]
        public void Vrm1_ReadsPresetObjectKeys_AndCustomNames()
        {
            var json = "{\"asset\":{\"version\":\"2.0\"},\"extensionsUsed\":[\"VRMC_vrm\"],\"extensions\":{\"VRMC_vrm\":{" +
                       "\"specVersion\":\"1.0\",\"meta\":{\"name\":\"One\",\"authors\":[\"X\",\"Y\"]}," +
                       "\"humanoid\":{\"humanBones\":{\"hips\":{\"node\":1},\"spine\":{\"node\":2},\"head\":{\"node\":3}}}," +
                       "\"expressions\":{\"preset\":{\"happy\":{},\"blink\":{}},\"custom\":{\"Wink\":{}}}}," +
                       "\"VRMC_springBone\":{\"springs\":[{},{},{}]}}}";
            var info = VrmInfo.FromBytes(GlbBuilder.FromJson(json));
            Assert.IsFalse(info.IsVrm0);
            Assert.AreEqual("One", info.Title);
            Assert.AreEqual("X", info.Author);
            Assert.AreEqual(3, info.HumanBoneCount);
            Assert.AreEqual(3, info.SpringBoneGroupCount);
            CollectionAssert.AreEquivalent(new[] { "happy", "blink", "Wink" }, info.ExpressionKeys);
        }

        [Test]
        public void NotVrm_ReturnsNull()
        {
            Assert.IsNull(VrmInfo.FromBytes(GlbBuilder.FromJson("{\"asset\":{\"version\":\"2.0\"}}")));   // VRM 확장 없음
            Assert.IsNull(VrmInfo.FromBytes(new byte[] { 1, 2, 3 }));                                       // 헤더 아님
            Assert.IsNull(VrmInfo.FromBytes(null));
        }

        [Test]
        public void RadDoll_IfPresent_ReadsSeventeenKeys()
        {
            RadDollPack.RequireOrIgnore();
            var info = VrmInfo.FromFile(RadDollPack.Path);
            Assert.IsNotNull(info);
            Assert.IsTrue(info.IsVrm0);
            Assert.AreEqual("RadDollV3", info.Title);
            Assert.AreEqual(17, info.ExpressionKeys.Count);
            Assert.IsTrue(info.HasExpression("happy") && info.HasExpression("sad") && info.HasExpression("angry") && info.HasExpression("relaxed"));
            Assert.AreEqual(29, info.HumanBoneCount);
            Assert.AreEqual(5, info.SpringBoneGroupCount);
        }
    }
}
```

- [ ] **Step 2: 실패 확인** — 테스트 명령(필터 `ProjectLucia.Characters.Tests.VrmInfoTests`) → 컴파일 오류(`VrmInfo` 없음).

- [ ] **Step 3: 구현**

`Assets/Scripts/ProjectLucia/Characters/Vrm/VrmInfo.cs`:
```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UniJSON;

namespace ProjectLucia.Characters.Vrm
{
    /// <summary>
    /// .vrm(GLB)의 헤더+JSON 청크만 읽어 자동 매핑·진단에 필요한 최소 정보를 뽑는다(스펙 2026-08-17 §3.2).
    /// 45MB 파일도 JSON 청크(수백 KB)만 읽는다. 표정 키는 VRM 1.0 이름으로 정규화(0.x 마이그레이션 규칙과 동일).
    /// </summary>
    public sealed class VrmInfo
    {
        public bool IsVrm0;
        public string Title = "";
        public string Author = "";
        public int HumanBoneCount;
        public int SpringBoneGroupCount;
        /// <summary>1.0 프리셋 이름(happy, aa, blinkLeft…) 또는 커스텀 이름. 중복 제거, 등장 순서.</summary>
        public readonly List<string> ExpressionKeys = new List<string>();

        public bool HasExpression(string key)
        {
            foreach (var k in ExpressionKeys) if (string.Equals(k, key, StringComparison.Ordinal)) return true;
            return false;
        }

        // 0.x presetName → 1.0 이름(UniVRM MigrationVrmExpression.ToPreset과 동일 표)
        static readonly Dictionary<string, string> Vrm0PresetTo10 = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "neutral", "neutral" }, { "a", "aa" }, { "i", "ih" }, { "u", "ou" }, { "e", "ee" }, { "o", "oh" },
            { "blink", "blink" }, { "blink_l", "blinkLeft" }, { "blink_r", "blinkRight" },
            { "joy", "happy" }, { "angry", "angry" }, { "sorrow", "sad" }, { "fun", "relaxed" }, { "surprised", "surprised" },
            { "lookup", "lookUp" }, { "lookdown", "lookDown" }, { "lookleft", "lookLeft" }, { "lookright", "lookRight" },
        };

        public static VrmInfo FromFile(string path)
        {
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var br = new BinaryReader(fs);
                if (fs.Length < 20) return null;
                var header = br.ReadBytes(12);
                if (!IsGlbHeader(header)) return null;
                uint chunkLen = br.ReadUInt32();
                uint chunkType = br.ReadUInt32();
                if (chunkType != 0x4E4F534Au || chunkLen > fs.Length - 20) return null;   // "JSON"
                var json = br.ReadBytes((int)chunkLen);
                return FromJsonText(Encoding.UTF8.GetString(json));
            }
            catch { return null; }
        }

        public static VrmInfo FromBytes(byte[] glb)
        {
            if (glb == null || glb.Length < 20) return null;
            if (!IsGlbHeader(glb)) return null;
            uint chunkLen = BitConverter.ToUInt32(glb, 12);
            uint chunkType = BitConverter.ToUInt32(glb, 16);
            if (chunkType != 0x4E4F534Au || chunkLen > glb.Length - 20) return null;
            return FromJsonText(Encoding.UTF8.GetString(glb, 20, (int)chunkLen));
        }

        static bool IsGlbHeader(byte[] b) => b.Length >= 12 && b[0] == (byte)'g' && b[1] == (byte)'l' && b[2] == (byte)'T' && b[3] == (byte)'F';

        public static VrmInfo FromJsonText(string json)
        {
            JsonNode root;
            try { root = JsonParser.Parse(json); } catch { return null; }
            if (!root.TryGet("extensions", out var ext)) return null;
            if (ext.TryGet("VRMC_vrm", out var vrm1)) return ReadVrm1(vrm1, ext);
            if (ext.TryGet("VRM", out var vrm0)) return ReadVrm0(vrm0);
            return null;
        }

        static VrmInfo ReadVrm0(JsonNode vrm)
        {
            var info = new VrmInfo { IsVrm0 = true };
            if (vrm.TryGet("meta", out var meta))
            {
                info.Title = Str(meta, "title");
                info.Author = Str(meta, "author");
            }
            if (vrm.TryGet("humanoid", out var hum) && hum.TryGet("humanBones", out var bones) && bones.IsArray())
                info.HumanBoneCount = Count(bones);
            if (vrm.TryGet("blendShapeMaster", out var bsm) && bsm.TryGet("blendShapeGroups", out var groups) && groups.IsArray())
            {
                foreach (var g in groups.ArrayItems())
                {
                    var name = Str(g, "name");
                    var preset = Str(g, "presetName").ToLowerInvariant();
                    if (preset == "unknown" || preset.Length == 0) preset = name.ToLowerInvariant();   // 0.x 특수 규칙: unknown이면 name을 프리셋으로 재해석
                    var key = Vrm0PresetTo10.TryGetValue(preset, out var mapped) ? mapped : name;      // 프리셋 아님 → 커스텀(원래 이름)
                    if (!string.IsNullOrEmpty(key) && !info.HasExpression(key)) info.ExpressionKeys.Add(key);
                }
            }
            if (vrm.TryGet("secondaryAnimation", out var sa) && sa.TryGet("boneGroups", out var bg) && bg.IsArray())
                info.SpringBoneGroupCount = Count(bg);
            return info;
        }

        static VrmInfo ReadVrm1(JsonNode vrm, JsonNode ext)
        {
            var info = new VrmInfo { IsVrm0 = false };
            if (vrm.TryGet("meta", out var meta))
            {
                info.Title = Str(meta, "name");
                if (meta.TryGet("authors", out var authors) && authors.IsArray())
                    foreach (var a in authors.ArrayItems()) { info.Author = a.GetString(); break; }
            }
            if (vrm.TryGet("humanoid", out var hum) && hum.TryGet("humanBones", out var bones) && bones.IsMap())
                info.HumanBoneCount = Count(bones);
            if (vrm.TryGet("expressions", out var ex))
            {
                if (ex.TryGet("preset", out var preset) && preset.IsMap())
                    foreach (var kv in preset.ObjectItems()) { var k = kv.Key.GetString(); if (!info.HasExpression(k)) info.ExpressionKeys.Add(k); }
                if (ex.TryGet("custom", out var custom) && custom.IsMap())
                    foreach (var kv in custom.ObjectItems()) { var k = kv.Key.GetString(); if (!info.HasExpression(k)) info.ExpressionKeys.Add(k); }
            }
            if (ext.TryGet("VRMC_springBone", out var sb) && sb.TryGet("springs", out var springs) && springs.IsArray())
                info.SpringBoneGroupCount = Count(springs);
            return info;
        }

        static string Str(JsonNode n, string key) => n.TryGet(key, out var v) && v.IsString() ? v.GetString() ?? "" : "";
        static int Count(JsonNode n)
        {
            int c = 0;
            if (n.IsArray()) foreach (var _ in n.ArrayItems()) c++;
            else if (n.IsMap()) foreach (var _ in n.ObjectItems()) c++;
            return c;
        }
    }
}
```
UniJSON API 이름(`IsArray/IsMap/IsString/TryGet/ArrayItems/ObjectItems/GetString`)이 컴파일 오류를 내면 `Library/PackageCache/com.vrmc.gltf@*/Runtime/UniJSON/`의 `JsonNode.cs`·`ListTreeNode*.cs`에서 실제 이름을 찾아 맞춘다(의미는 유지). 결과와 대체한 이름을 보고에 적는다.

- [ ] **Step 4: 통과 확인** — 필터 `ProjectLucia.Characters.Tests.VrmInfoTests` → 4건 passed(RadDoll 없으면 1건 Ignored).

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Characters/Vrm/VrmInfo.cs Assets/Scripts/ProjectLucia/Characters/Vrm/VrmInfo.cs.meta Assets/Scripts/ProjectLucia/Characters/Vrm.meta Assets/Tests/EditMode/Characters/VrmInfoTests.cs Assets/Tests/EditMode/Characters/VrmInfoTests.cs.meta
git commit -m "feat(client): VrmInfo — .vrm GLB JSON 리더(표정 키 1.0 정규화·메타·본/스프링 수)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 3: 매니페스트 v2 — `type`/`vrm`/`bones`/`Kind`

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Characters/CharacterManifest.cs`
- Test: `Assets/Tests/EditMode/Characters/VrmManifestTests.cs`

- [ ] **Step 1: 실패 테스트**

`Assets/Tests/EditMode/Characters/VrmManifestTests.cs`:
```csharp
using NUnit.Framework;

namespace ProjectLucia.Characters.Tests
{
    public class VrmManifestTests
    {
        [Test]
        public void Defaults_SchemaV2_TypeEmptyMeansLive2D()
        {
            var m = new CharacterManifest();
            Assert.AreEqual(2, CharacterManifest.CurrentSchemaVersion);
            Assert.AreEqual(2, m.schemaVersion);
            Assert.AreEqual("", m.type);
            Assert.AreEqual(CharacterKind.Live2D, m.Kind);
        }

        [Test]
        public void V1Json_WithoutType_IsLive2D_AndRoundTripsVrmFields()
        {
            var v1 = CharacterManifest.FromJson("{\"schemaVersion\":1,\"displayName\":\"L\",\"model3\":\"a.model3.json\"}");
            Assert.AreEqual(CharacterKind.Live2D, v1.Kind);
            Assert.AreEqual("", v1.vrm);

            var m = new CharacterManifest { displayName = "D", vrm = "doll.vrm" };
            m.Kind = CharacterKind.Vrm;
            m.SetExpression(EmotionSlots.Happy, "happy");
            m.partGroups = new[] { new PartGroup { name = "Head", bones = new[] { "Head" } } };
            var back = CharacterManifest.FromJson(m.ToJson());
            Assert.AreEqual(CharacterKind.Vrm, back.Kind);
            Assert.AreEqual("Vrm", back.type);
            Assert.AreEqual("doll.vrm", back.vrm);
            Assert.AreEqual("happy", back.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("Head", back.partGroups[0].bones[0]);
            Assert.AreEqual(0, back.partGroups[0].drawableIdPrefixes.Length);   // null 배열 정규화
        }

        [Test]
        public void Kind_ParsesCaseInsensitive_UnknownFallsBackToLive2D()
        {
            Assert.AreEqual(CharacterKind.Vrm, CharacterManifest.FromJson("{\"type\":\"vrm\"}").Kind);
            Assert.AreEqual(CharacterKind.Live2D, CharacterManifest.FromJson("{\"type\":\"live2d\"}").Kind);
            Assert.AreEqual(CharacterKind.Live2D, CharacterManifest.FromJson("{\"type\":\"gltf\"}").Kind);
        }

        [Test]
        public void Validate_Vrm_RequiresVrmFile_DoesNotFileCheckExpressionKeys_FiltersVrma()
        {
            var m = new CharacterManifest { vrm = "doll.vrm", idleMotions = new[] { "idle.vrma", "missing.vrma" } };
            m.Kind = CharacterKind.Vrm;
            m.SetExpression(EmotionSlots.Happy, "happy");   // 파일이 아니라 키 — 존재 검사 대상 아님
            var r = m.Validate(f => f == "doll.vrm" || f == "idle.vrma");
            Assert.IsFalse(r.Fatal);
            Assert.AreEqual("happy", m.ExpressionFor(EmotionSlots.Happy));
            CollectionAssert.AreEqual(new[] { "idle.vrma" }, m.idleMotions);
            Assert.AreEqual(1, r.Warnings.Count);

            var missing = new CharacterManifest { vrm = "gone.vrm" };
            missing.Kind = CharacterKind.Vrm;
            Assert.IsTrue(missing.Validate(f => false).Fatal);
        }

        [Test]
        public void Validate_Live2D_UnchangedBehaviour()
        {
            var m = new CharacterManifest { model3 = "a.model3.json" };
            m.SetExpression(EmotionSlots.Happy, "h.exp3.json");
            var r = m.Validate(f => f == "a.model3.json");
            Assert.IsFalse(r.Fatal);
            Assert.AreEqual("", m.ExpressionFor(EmotionSlots.Happy));   // 파일 없음 → 비움(기존 규칙)
        }
    }
}
```

- [ ] **Step 2: 실패 확인** — 필터 `ProjectLucia.Characters.Tests.VrmManifestTests` → 컴파일 오류(`CharacterKind`/`type`/`vrm`/`bones` 없음).

- [ ] **Step 3: 구현**

`CharacterManifest.cs`에서:
(a) `public enum TextureQuality { … }` 바로 아래에 추가:
```csharp
    /// <summary>캐릭터 종류(스펙 2026-08-17 §3.2). 매니페스트 `type` 문자열 ↔ enum.</summary>
    public enum CharacterKind { Live2D, Vrm }
```
(b) `PartGroup`에 필드 추가(`drawableIdPrefixes` 다음 줄):
```csharp
        /// <summary>VRM 전용 — 터치 본 그룹 토큰(VrmBoneGroups.All: Head/Body/LeftArm/RightArm/LeftLeg/RightLeg). Live2D는 비움.</summary>
        public string[] bones = new string[0];
```
(c) `CurrentSchemaVersion = 1` → `2`. `public string model3 = "";` 다음 줄에 추가:
```csharp
        /// <summary>"Live2D" | "Vrm". 비어 있으면 Live2D(schema 1 파일 호환). 코드는 Kind로 읽는다.</summary>
        public string type = "";
        /// <summary>VRM 전용 — 캐릭터 폴더 기준 .vrm 파일명. Live2D는 비움. VRM에서는 expressions[].file이 파일이 아니라 VRM 표정 키(happy/sad/…/커스텀 이름)다.</summary>
        public string vrm = "";
```
(d) `TextureQuality` 속성 다음에 추가:
```csharp
        public CharacterKind Kind
        {
            get => string.Equals(type, "Vrm", StringComparison.OrdinalIgnoreCase) ? CharacterKind.Vrm : CharacterKind.Live2D;
            set => type = value == CharacterKind.Vrm ? "Vrm" : "Live2D";
        }
```
(e) `Validate` 본문의 첫 줄(`if (string.IsNullOrEmpty(model3) || !fileExists(model3)) …`)을 다음으로 교체:
```csharp
            if (Kind == CharacterKind.Vrm)
            {
                if (string.IsNullOrEmpty(vrm) || !fileExists(vrm)) { r.Fatal = true; r.Warnings.Add($"vrm 없음: '{vrm}'"); return r; }
                // 표정은 파일이 아니라 VRM 표정 키 — 존재 검사는 로드 시 드라이버가 진단으로 남긴다.
            }
            else
            {
                if (string.IsNullOrEmpty(model3) || !fileExists(model3)) { r.Fatal = true; r.Warnings.Add($"model3 없음: '{model3}'"); return r; }
                foreach (var e in expressions)
                    if (!string.IsNullOrEmpty(e.file) && !fileExists(e.file)) { r.Warnings.Add($"표정 파일 없음({e.slot}): {e.file}"); e.file = ""; }
            }
```
그리고 원래 그 다음에 있던 `foreach (var e in expressions) …` 표정 파일 검사 줄은 삭제(위 else로 옮겨졌다). 감정 이미지·idle/touch/partGroups 필터 줄은 그대로.
(f) `Normalize()`(FromJson 말미) 안의 partGroups 정규화 루프에 `if (g.bones == null) g.bones = new string[0];`를 `drawableIdPrefixes` null 처리 옆에 추가(루프가 없으면 `foreach (var g in partGroups) { … }`를 만든다). `type`/`vrm`이 null이면 `""`로.

- [ ] **Step 4: 통과 확인** — 필터 `ProjectLucia.Characters.Tests` 전체 → failed=0(기존 매니페스트 테스트 포함).

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Characters/CharacterManifest.cs Assets/Tests/EditMode/Characters/VrmManifestTests.cs Assets/Tests/EditMode/Characters/VrmManifestTests.cs.meta
git commit -m "feat(client): 매니페스트 v2 — type/vrm/partGroups.bones·Kind·VRM Validate 분기

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 4: `VrmBoneGroups` + `CharacterAutoMapper.BuildVrm`

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Characters/Vrm/VrmBoneGroups.cs`
- Modify: `Assets/Scripts/ProjectLucia/Characters/CharacterAutoMapper.cs`
- Test: `Assets/Tests/EditMode/Characters/VrmAutoMapperTests.cs`

- [ ] **Step 1: 실패 테스트**

`Assets/Tests/EditMode/Characters/VrmAutoMapperTests.cs`:
```csharp
using System.Linq;
using NUnit.Framework;
using ProjectLucia.Characters.Vrm;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
{
    public class VrmAutoMapperTests
    {
        static VrmInfo Info(params string[] keys)
        {
            var i = new VrmInfo { Title = "T" };
            i.ExpressionKeys.AddRange(keys);
            return i;
        }

        [Test]
        public void BoneGroups_SixTokens_CoverExpectedBones()
        {
            CollectionAssert.AreEqual(new[] { "Head", "Body", "LeftArm", "RightArm", "LeftLeg", "RightLeg" }, VrmBoneGroups.All);
            Assert.AreEqual("Head", VrmBoneGroups.GroupOf(HumanBodyBones.Head));
            Assert.AreEqual("Head", VrmBoneGroups.GroupOf(HumanBodyBones.Neck));
            Assert.AreEqual("Body", VrmBoneGroups.GroupOf(HumanBodyBones.Chest));
            Assert.AreEqual("LeftArm", VrmBoneGroups.GroupOf(HumanBodyBones.LeftHand));
            Assert.AreEqual("RightLeg", VrmBoneGroups.GroupOf(HumanBodyBones.RightFoot));
            Assert.IsNull(VrmBoneGroups.GroupOf(HumanBodyBones.LeftEye));
        }

        [Test]
        public void BuildVrm_MapsPresetSlots_LoadingEmpty_SixGroups()
        {
            var m = CharacterAutoMapper.BuildVrm(Info("happy", "angry", "sad", "relaxed", "aa", "blink"), "doll.vrm", new[] { "doll.vrm" }, "Doll");
            Assert.AreEqual(CharacterKind.Vrm, m.Kind);
            Assert.AreEqual("doll.vrm", m.vrm);
            Assert.AreEqual("", m.model3);
            Assert.AreEqual("Doll", m.displayName);
            Assert.AreEqual("happy", m.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("sad", m.ExpressionFor(EmotionSlots.Sad));
            Assert.AreEqual("angry", m.ExpressionFor(EmotionSlots.Angry));
            Assert.AreEqual("", m.ExpressionFor(EmotionSlots.Loading));
            Assert.AreEqual(6, m.partGroups.Length);
            Assert.AreEqual("Head", m.partGroups[0].name);
            CollectionAssert.AreEqual(new[] { "Head" }, m.partGroups[0].bones);
            Assert.IsTrue(m.partGroups.All(g => g.motions.Length == 0 && g.drawableIdPrefixes.Length == 0));
            Assert.AreEqual(0, m.idleMotions.Length); Assert.AreEqual(0, m.touchMotions.Length);
        }

        [Test]
        public void BuildVrm_MissingPreset_LeavesSlotEmpty()
        {
            var m = CharacterAutoMapper.BuildVrm(Info("happy"), "d.vrm", new[] { "d.vrm" }, "D");
            Assert.AreEqual("happy", m.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("", m.ExpressionFor(EmotionSlots.Sad));
        }

        [Test]
        public void BuildVrm_ClassifiesVrmaByFileName()
        {
            var files = new[] { "d.vrm", "idle_01.vrma", "Wait2.vrma", "tap_head.vrma", "터치.vrma", "dance.vrma", "readme.txt" };
            var m = CharacterAutoMapper.BuildVrm(Info(), "d.vrm", files, "D");
            CollectionAssert.AreEquivalent(new[] { "idle_01.vrma", "Wait2.vrma", "dance.vrma" }, m.idleMotions);   // 그 외 → idle
            CollectionAssert.AreEquivalent(new[] { "tap_head.vrma", "터치.vrma" }, m.touchMotions);
        }

        [Test]
        public void BuildVrm_NullInfo_StillProducesValidManifest()
        {
            var m = CharacterAutoMapper.BuildVrm(null, "d.vrm", null, "");
            Assert.AreEqual(CharacterKind.Vrm, m.Kind);
            Assert.AreEqual(6, m.partGroups.Length);
        }
    }
}
```

- [ ] **Step 2: 실패 확인** — 필터 `ProjectLucia.Characters.Tests.VrmAutoMapperTests` → 컴파일 오류.

- [ ] **Step 3: 구현 — VrmBoneGroups**

`Assets/Scripts/ProjectLucia/Characters/Vrm/VrmBoneGroups.cs`:
```csharp
using System.Collections.Generic;
using UnityEngine;

namespace ProjectLucia.Characters.Vrm
{
    /// <summary>
    /// 3D 터치 파츠 그룹 6개(스펙 2026-08-17 §3.2). 토큰은 매니페스트 partGroups[].bones와 히트 판정(VrmHitZone.Group)이 공유한다.
    /// 캡슐/구 콜라이더 스펙(반지름은 키 1.6m 기준 — 로더가 모델 키 비율로 곱한다).
    /// </summary>
    public static class VrmBoneGroups
    {
        public const string Head = "Head", Body = "Body", LeftArm = "LeftArm", RightArm = "RightArm", LeftLeg = "LeftLeg", RightLeg = "RightLeg";
        public static readonly string[] All = { Head, Body, LeftArm, RightArm, LeftLeg, RightLeg };

        static readonly Dictionary<HumanBodyBones, string> BoneToGroup = new Dictionary<HumanBodyBones, string>
        {
            { HumanBodyBones.Head, Head }, { HumanBodyBones.Neck, Head },
            { HumanBodyBones.Hips, Body }, { HumanBodyBones.Spine, Body }, { HumanBodyBones.Chest, Body }, { HumanBodyBones.UpperChest, Body },
            { HumanBodyBones.LeftShoulder, LeftArm }, { HumanBodyBones.LeftUpperArm, LeftArm }, { HumanBodyBones.LeftLowerArm, LeftArm }, { HumanBodyBones.LeftHand, LeftArm },
            { HumanBodyBones.RightShoulder, RightArm }, { HumanBodyBones.RightUpperArm, RightArm }, { HumanBodyBones.RightLowerArm, RightArm }, { HumanBodyBones.RightHand, RightArm },
            { HumanBodyBones.LeftUpperLeg, LeftLeg }, { HumanBodyBones.LeftLowerLeg, LeftLeg }, { HumanBodyBones.LeftFoot, LeftLeg },
            { HumanBodyBones.RightUpperLeg, RightLeg }, { HumanBodyBones.RightLowerLeg, RightLeg }, { HumanBodyBones.RightFoot, RightLeg },
        };

        public static string GroupOf(HumanBodyBones bone) => BoneToGroup.TryGetValue(bone, out var g) ? g : null;

        /// <summary>콜라이더 정의: From→To 본 사이 캡슐(To가 없으면 From 위치의 구). Radius는 키 1.6m 기준.</summary>
        public readonly struct ColliderSpec
        {
            public readonly string Group; public readonly HumanBodyBones From; public readonly HumanBodyBones To; public readonly float Radius; public readonly Vector3 SphereOffset;
            public ColliderSpec(string group, HumanBodyBones from, HumanBodyBones to, float radius, Vector3 sphereOffset = default)
            { Group = group; From = from; To = to; Radius = radius; SphereOffset = sphereOffset; }
        }

        public static readonly ColliderSpec[] Colliders =
        {
            new ColliderSpec(Head, HumanBodyBones.Head, HumanBodyBones.LastBone, 0.11f, new Vector3(0f, 0.08f, 0f)),   // 머리: 구
            new ColliderSpec(Body, HumanBodyBones.Hips, HumanBodyBones.Neck, 0.13f),                                     // 몸통: 힙→목(목 없으면 머리)
            new ColliderSpec(LeftArm, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftHand, 0.05f),
            new ColliderSpec(RightArm, HumanBodyBones.RightUpperArm, HumanBodyBones.RightHand, 0.05f),
            new ColliderSpec(LeftLeg, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftFoot, 0.08f),
            new ColliderSpec(RightLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightFoot, 0.08f),
        };
    }
}
```

- [ ] **Step 4: 구현 — AutoMapper.BuildVrm**

`CharacterAutoMapper.cs`에 `using ProjectLucia.Characters.Vrm;` 추가, 클래스 안 `Build(...)` 뒤에 추가:
```csharp
        /// <summary>VRM 프리셋 슬롯 대응(스펙 2026-08-17 §3.2): Happy→happy, Sad→sad, Angry→angry, Loading→없음.</summary>
        static readonly Dictionary<string, string> VrmSlotPreset = new Dictionary<string, string>
        {
            { EmotionSlots.Happy, "happy" }, { EmotionSlots.Sad, "sad" }, { EmotionSlots.Angry, "angry" },
        };
        static readonly string[] VrmaIdleKeywords = { "idle", "wait", "대기" };
        static readonly string[] VrmaTouchKeywords = { "tap", "touch", "터치" };

        /// <summary>
        /// .vrm 자동 매핑 — 표정은 프리셋 키(있을 때만), 모션은 폴더의 .vrma 파일명 휴리스틱(touch 키워드 → touch, 그 외 idle),
        /// 파츠 그룹은 VrmBoneGroups 6개 고정(그룹 모션 비움 → 터치 전체 랜덤 폴백).
        /// </summary>
        public static CharacterManifest BuildVrm(VrmInfo info, string vrmRelativePath, IEnumerable<string> folderFilesRelative, string displayName)
        {
            info = info ?? new VrmInfo();
            var files = (folderFilesRelative ?? Array.Empty<string>()).Select(CharacterPaths.NormalizeRelative)
                .Where(f => !string.IsNullOrEmpty(f)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f, StringComparer.Ordinal).ToList();

            var m = new CharacterManifest { displayName = displayName ?? "", vrm = CharacterPaths.NormalizeRelative(vrmRelativePath) };
            m.Kind = CharacterKind.Vrm;

            foreach (var slot in EmotionSlots.All)
                m.SetExpression(slot, VrmSlotPreset.TryGetValue(slot, out var preset) && info.HasExpression(preset) ? preset : "");

            var idle = new List<string>(); var touch = new List<string>();
            foreach (var f in files.Where(f => f.EndsWith(".vrma", StringComparison.OrdinalIgnoreCase)))
            {
                var name = Path.GetFileNameWithoutExtension(f).ToLowerInvariant();
                if (VrmaTouchKeywords.Any(k => name.Contains(k))) touch.Add(f);
                else idle.Add(f);   // idle 키워드 포함 여부와 무관하게 터치가 아니면 대기(스펙 §4.6)
            }
            m.idleMotions = idle.ToArray();
            m.touchMotions = touch.ToArray();

            m.partGroups = VrmBoneGroups.All.Select(g => new PartGroup { name = g, bones = new[] { g }, motions = new string[0], drawableIdPrefixes = new string[0] }).ToArray();
            return m;
        }
```
(`using System.IO;`가 없으면 추가. `VrmaIdleKeywords`는 문서화 목적 — 미사용 경고가 나면 제거해도 된다.)

- [ ] **Step 5: 통과 확인** — 필터 `ProjectLucia.Characters.Tests` → failed=0.

- [ ] **Step 6: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Characters/Vrm/VrmBoneGroups.cs Assets/Scripts/ProjectLucia/Characters/Vrm/VrmBoneGroups.cs.meta Assets/Scripts/ProjectLucia/Characters/CharacterAutoMapper.cs Assets/Tests/EditMode/Characters/VrmAutoMapperTests.cs Assets/Tests/EditMode/Characters/VrmAutoMapperTests.cs.meta
git commit -m "feat(client): VRM 자동 매핑 — 프리셋 4슬롯·.vrma 휴리스틱·본 그룹 6개(VrmBoneGroups)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 5: 라이브러리 — 종류 판별·`.vrm` 가져오기·비동기 부팅

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Characters/CharacterLibrary.cs`
- Modify: `Assets/Scripts/ProjectLucia/Characters/CharacterHost.cs`
- Test: `Assets/Tests/EditMode/Characters/VrmLibraryTests.cs`

- [ ] **Step 1: 실패 테스트**

`Assets/Tests/EditMode/Characters/VrmLibraryTests.cs`(기존 `CharacterLibraryTests`의 임시 폴더 패턴):
```csharp
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace ProjectLucia.Characters.Tests
{
    public class VrmLibraryTests
    {
        string _root, _runtime, _pack, _src;
        CharacterLibrary _lib;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "lucia-vrmlib-" + System.Guid.NewGuid().ToString("N"));
            _runtime = Path.Combine(_root, "Characters"); _pack = Path.Combine(_root, "CharacterPacks"); _src = Path.Combine(_root, "src");
            Directory.CreateDirectory(_runtime); Directory.CreateDirectory(_pack); Directory.CreateDirectory(_src);
            _lib = new CharacterLibrary(_runtime, _pack);
        }

        [TearDown]
        public void TearDown() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        static readonly string MinimalVrm0Json = "{\"asset\":{\"version\":\"2.0\"},\"extensions\":{\"VRM\":{\"meta\":{\"title\":\"Doll\"},\"blendShapeMaster\":{\"blendShapeGroups\":[{\"name\":\"Joy\",\"presetName\":\"joy\"}]}}}}";
        static void WriteVrm(string path) => File.WriteAllBytes(path, GlbBuilder.FromJson(MinimalVrm0Json));

        [Test]
        public void Scan_FolderWithVrm_IsVrmCharacter_AutoMapped()
        {
            var dir = Path.Combine(_runtime, "Doll"); Directory.CreateDirectory(dir);
            WriteVrm(Path.Combine(dir, "doll.vrm"));
            File.WriteAllText(Path.Combine(dir, "idle.vrma"), "x");
            var e = _lib.Get("Doll");
            Assert.IsNotNull(e);
            Assert.AreEqual(CharacterKind.Vrm, e.Manifest.Kind);
            Assert.AreEqual("doll.vrm", e.Manifest.vrm);
            Assert.AreEqual("happy", e.Manifest.ExpressionFor(EmotionSlots.Happy));
            CollectionAssert.AreEqual(new[] { "idle.vrma" }, e.Manifest.idleMotions);
            Assert.IsTrue(File.Exists(Path.Combine(dir, CharacterManifest.FileName)));
        }

        [Test]
        public void Scan_FolderWithBothModel3AndVrm_IsRejected()
        {
            var dir = Path.Combine(_runtime, "Both"); Directory.CreateDirectory(dir);
            WriteVrm(Path.Combine(dir, "a.vrm"));
            File.WriteAllText(Path.Combine(dir, "b.model3.json"), "{}");
            Assert.IsNull(_lib.Get("Both"));
            Assert.IsFalse(_lib.Scan().Any(x => x.Id == "Both"));
        }

        [Test]
        public void ValidateImport_Vrm_PlansVrmPlusVrmaOnly_IdFromFileStem()
        {
            var vrm = Path.Combine(_src, "My Doll.vrm"); WriteVrm(vrm);
            File.WriteAllText(Path.Combine(_src, "wave.vrma"), "x");
            File.WriteAllText(Path.Combine(_src, "note.txt"), "x");
            Assert.IsTrue(_lib.ValidateImport(vrm, out var plan, out var err), err);
            Assert.AreEqual(CharacterKind.Vrm, plan.Kind);
            Assert.AreEqual("My Doll", plan.Id);
            Assert.AreEqual(Path.Combine(_runtime, "My Doll"), plan.DestinationDir);
            CollectionAssert.AreEquivalent(new[] { "My Doll.vrm", "wave.vrma" }, plan.Files);
        }

        [Test]
        public void ValidateImport_Vrm_RejectsNonVrmContainer()
        {
            var bad = Path.Combine(_src, "bad.vrm"); File.WriteAllBytes(bad, new byte[] { 1, 2, 3, 4 });
            Assert.IsFalse(_lib.ValidateImport(bad, out _, out var err));
            StringAssert.Contains("VRM", err);
        }

        [Test]
        public void Import_Vrm_CopiesOnlyPlannedFiles_AndLoads()
        {
            var vrm = Path.Combine(_src, "Doll.vrm"); WriteVrm(vrm);
            File.WriteAllText(Path.Combine(_src, "wave.vrma"), "x");
            File.WriteAllText(Path.Combine(_src, "note.txt"), "x");
            var r = _lib.Import(vrm);
            Assert.IsTrue(r.Success, r.Error);
            var dst = Path.Combine(_runtime, "Doll");
            Assert.IsTrue(File.Exists(Path.Combine(dst, "Doll.vrm")));
            Assert.IsTrue(File.Exists(Path.Combine(dst, "wave.vrma")));
            Assert.IsFalse(File.Exists(Path.Combine(dst, "note.txt")));
            Assert.AreEqual(CharacterKind.Vrm, r.Entry.Manifest.Kind);
            Assert.AreEqual("Doll", r.Entry.Manifest.displayName);
        }

        [Test]
        public void ValidateImport_Live2D_StillWorks_KindLive2D()
        {
            // 기존 Live2D 경로 회귀 — model3 자기완결 검사까지는 CharacterLibraryTests가 덮는다. 여기선 Kind만.
            var dir = Path.Combine(_src, "L"); Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "l.model3.json"), "{\"FileReferences\":{\"Moc\":\"l.moc3\",\"Textures\":[]}}");
            File.WriteAllText(Path.Combine(dir, "l.moc3"), "x");
            Assert.IsTrue(_lib.ValidateImport(Path.Combine(dir, "l.model3.json"), out var plan, out var err), err);
            Assert.AreEqual(CharacterKind.Live2D, plan.Kind);
        }
    }
}
```

- [ ] **Step 2: 실패 확인** — 필터 `ProjectLucia.Characters.Tests.VrmLibraryTests` → 컴파일 오류(`plan.Kind`, `plan.Files`).

- [ ] **Step 3: 구현 — CharacterLibrary**

(a) `ImportPlan`에 필드 추가:
```csharp
        public CharacterKind Kind = CharacterKind.Live2D;
        /// <summary>VRM 전용 — SourceDir 기준 복사할 파일명 목록(.vrm + 같은 폴더의 *.vrma). Live2D는 폴더 통째(CopyDirectory).</summary>
        public string[] Files = new string[0];
```
(b) `Load(id, dir)`: 두 군데의 `var model3 = FindModel3(dir); if (model3 == null) return null; … manifest = AutoMap(dir, model3);` 패턴을 종류 판별 헬퍼로 바꾼다. 클래스에 추가:
```csharp
        /// <summary>폴더의 캐릭터 종류 판별: .model3.json → Live2D, .vrm → Vrm, 둘 다 → 충돌(null + 경고), 둘 다 없음 → null.</summary>
        static bool TryDetect(string dir, out CharacterKind kind, out string mainRel, out string warning)
        {
            kind = CharacterKind.Live2D; mainRel = null; warning = null;
            var model3 = FindModel3(dir);
            var vrm = FindVrm(dir);
            if (model3 != null && vrm != null) { warning = "model3.json과 .vrm이 한 폴더에 함께 있어 캐릭터로 인식하지 않습니다: " + dir; return false; }
            if (vrm != null) { kind = CharacterKind.Vrm; mainRel = vrm; return true; }
            if (model3 != null) { kind = CharacterKind.Live2D; mainRel = model3; return true; }
            return false;
        }

        static string FindVrm(string dir)
        {
            var files = Directory.GetFiles(dir, "*.vrm", SearchOption.TopDirectoryOnly).OrderBy(f => f, StringComparer.Ordinal).ToArray();
            return files.Length == 0 ? null : CharacterPaths.NormalizeRelative(Path.GetFileName(files[0]));
        }

        static CharacterManifest AutoMapAny(string dir, CharacterKind kind, string mainRel)
        {
            if (kind == CharacterKind.Vrm)
            {
                var info = Vrm.VrmInfo.FromFile(Path.Combine(dir, mainRel));
                return CharacterAutoMapper.BuildVrm(info, mainRel, RelativeFiles(dir), Path.GetFileNameWithoutExtension(mainRel));
            }
            return AutoMap(dir, mainRel);
        }
```
`Load`의 매니페스트 없음/손상 분기와 `v.Fatal` 분기 둘 다:
```csharp
                if (!TryDetect(dir, out var kind, out var mainRel, out var warn)) { if (warn != null) Debug.LogWarning("[CharacterLibrary] " + warn); return null; }
                …
                manifest = AutoMapAny(dir, kind, mainRel);
```
로 교체(Fatal 분기의 경고 문구는 "주 파일 참조가 깨져 자동 매핑으로 재생성"으로).
(c) `ValidateImport(string path, …)`: 맨 앞 `.model3.json` 확장자 검사 전에 분기 추가:
```csharp
            if (!string.IsNullOrEmpty(path) && path.EndsWith(".vrm", StringComparison.OrdinalIgnoreCase))
                return ValidateVrmImport(path, out plan, out error);
```
그리고 메서드 추가:
```csharp
        /// <summary>.vrm 가져오기 계획(스펙 2026-08-17 §3.2): 그 파일 + 같은 폴더의 *.vrma만, id = 파일 줄기.</summary>
        bool ValidateVrmImport(string vrmPath, out ImportPlan plan, out string error)
        {
            plan = null; error = "";
            if (!File.Exists(vrmPath)) { error = ".vrm 파일이 없습니다: " + vrmPath; return false; }
            var srcDir = Path.GetDirectoryName(Path.GetFullPath(vrmPath));
            if (CharacterPaths.IsInside(RuntimeRoot, srcDir)) { error = "이미 캐릭터 폴더 안에 있는 모델입니다."; return false; }
            if (Vrm.VrmInfo.FromFile(vrmPath) == null) { error = "VRM 파일이 아니거나 읽을 수 없습니다(VRM 0.x/1.0 GLB만 지원): " + Path.GetFileName(vrmPath); return false; }

            var files = new List<string> { Path.GetFileName(vrmPath) };
            files.AddRange(Directory.GetFiles(srcDir, "*.vrma", SearchOption.TopDirectoryOnly).Select(Path.GetFileName).OrderBy(f => f, StringComparer.Ordinal));

            var baseName = CharacterPaths.SafeFolderName(Path.GetFileNameWithoutExtension(vrmPath));
            var id = baseName; int n = 2;
            while (Directory.Exists(DirOf(id))) id = baseName + "_" + n++;
            var dst = DirOf(id);
            if (!CharacterPaths.IsInside(RuntimeRoot, dst)) { error = "대상 경로가 캐릭터 폴더 밖입니다."; return false; }
            plan = new ImportPlan { Kind = CharacterKind.Vrm, Model3Path = vrmPath, SourceDir = srcDir, Id = id, DestinationDir = dst, Files = files.ToArray() };
            return true;
        }

        /// <summary>계획된 파일만 복사(VRM). progress(done,total)는 파일 단위.</summary>
        public static void CopyFiles(string srcDir, string[] files, string dst, Action<int, int> progress = null)
        {
            Directory.CreateDirectory(dst);
            int total = files.Length, done = 0;
            progress?.Invoke(0, total);
            foreach (var f in files)
            {
                File.Copy(Path.Combine(srcDir, f), Path.Combine(dst, f), true);
                done++; progress?.Invoke(done, total);
            }
        }
```
(`Model3Path` 필드는 VRM에서도 "주 파일 경로"로 재사용 — 필드명 변경은 하지 않는다(호출부 최소 변경). 주석 한 줄로 명시.)
(d) `Import(string path)`(동기 편의 메서드)의 복사 줄을 `if (plan.Kind == CharacterKind.Vrm) CopyFiles(plan.SourceDir, plan.Files, plan.DestinationDir); else CopyDirectory(plan.SourceDir, plan.DestinationDir);`로.
(e) `FinishImport`: `var manifest = …Build(...)` 줄을
```csharp
                var mainRel = CharacterPaths.NormalizeRelative(Path.GetFileName(plan.Model3Path));
                var manifest = plan.Kind == CharacterKind.Vrm
                    ? CharacterAutoMapper.BuildVrm(Vrm.VrmInfo.FromFile(plan.Model3Path), mainRel, RelativeFiles(plan.DestinationDir), Path.GetFileNameWithoutExtension(plan.Model3Path))
                    : CharacterAutoMapper.Build(plan.Info, mainRel, RelativeFiles(plan.DestinationDir), Stem(Path.GetFileName(plan.Model3Path)));
```
로.

- [ ] **Step 4: 구현 — CharacterHost**

(a) `ImportRoutine`의 `Task.Run(() => CharacterLibrary.CopyDirectory(...))`를
```csharp
            var task = plan.Kind == CharacterKind.Vrm
                ? Task.Run(() => CharacterLibrary.CopyFiles(plan.SourceDir, plan.Files, plan.DestinationDir, (d, t) => { _copyDone = d; _copyTotal = t; }))
                : Task.Run(() => CharacterLibrary.CopyDirectory(plan.SourceDir, plan.DestinationDir, (d, t) => { _copyDone = d; _copyTotal = t; }));
```
로. `ImportAsync(string model3Path, …)`의 매개변수 이름은 그대로(주석에 ".vrm도 받는다").
(b) `Initialize`: `if (!SwitchToSync(wanted, out var loadErr))` 블록 앞에 VRM 비동기 분기 추가:
```csharp
            var wantedEntry = Library.Get(wanted);
            if (wantedEntry != null && wantedEntry.Manifest != null && wantedEntry.Manifest.Kind == CharacterKind.Vrm)
            {
                // VRM은 비동기 로드만 가능(스펙 2026-08-17 §3.3): 로드 완료까지 캐릭터 없이 UI만 뜬다. 실패하면 기본 캐릭터로 폴백.
                SwitchTo(wanted, (ok, err) =>
                {
                    if (ok) return;
                    Debug.LogWarning($"[CharacterHost] '{wanted}' VRM 로드 실패({err}) → 기본 캐릭터로 폴백");
                    if (!SwitchToSync(CharacterPaths.DefaultId, out var fbErr) && Current == null)
                        Debug.LogError("[CharacterHost] 기본 캐릭터 로드 실패 — 캐릭터 없이 기동: " + fbErr);
                });
                return;
            }
```

- [ ] **Step 5: 통과 확인** — 필터 `ProjectLucia.Characters.Tests` → failed=0(기존 `CharacterLibraryTests`·`CharacterHostTests` 포함).

- [ ] **Step 6: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Characters/CharacterLibrary.cs Assets/Scripts/ProjectLucia/Characters/CharacterHost.cs Assets/Tests/EditMode/Characters/VrmLibraryTests.cs Assets/Tests/EditMode/Characters/VrmLibraryTests.cs.meta
git commit -m "feat(client): 캐릭터 라이브러리 VRM — 폴더 종류 판별·.vrm 가져오기(.vrm+.vrma만)·VRM 비동기 부팅

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 6: VrmDriver 순수 부품 — 표정 페이드·깜빡임·립싱크·머리 조준·호흡

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Characters/Vrm/ExpressionFader.cs`, `BlinkTimer.cs`, `LipSyncLevel.cs`, `HeadAim.cs`, `BreathingLayer.cs`
- Test: `Assets/Tests/EditMode/Characters/VrmDriverPartsTests.cs`

- [ ] **Step 1: 실패 테스트**

`Assets/Tests/EditMode/Characters/VrmDriverPartsTests.cs`:
```csharp
using NUnit.Framework;
using ProjectLucia.Characters.Vrm;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
{
    public class VrmDriverPartsTests
    {
        [Test]
        public void ExpressionFader_CrossFadesOver03s_AndClears()
        {
            var f = new ExpressionFader();
            f.SetTarget("happy");
            f.Step(0.15f);
            Assert.AreEqual("happy", f.Current); Assert.AreEqual(0.5f, f.CurrentWeight, 1e-4f);
            f.Step(0.3f);
            Assert.AreEqual(1f, f.CurrentWeight, 1e-4f);
            f.SetTarget("sad");                                   // 이전 happy는 1→0
            Assert.AreEqual("happy", f.Previous); Assert.AreEqual(1f, f.PreviousWeight, 1e-4f); Assert.AreEqual(0f, f.CurrentWeight);
            f.Step(0.15f);
            Assert.AreEqual(0.5f, f.PreviousWeight, 1e-4f); Assert.AreEqual(0.5f, f.CurrentWeight, 1e-4f);
            f.Step(0.2f);
            Assert.AreEqual("", f.Previous);                       // 다 빠지면 비운다
            f.SetTarget("");                                       // 해제
            f.Step(0.3f);
            Assert.AreEqual("", f.Current); Assert.AreEqual(0f, f.PreviousWeight, 1e-4f);
            f.SetTarget("sad"); f.SetTarget("sad");                // 같은 키 재지정은 무시(리셋 안 함)
            f.Step(0.3f); Assert.AreEqual(1f, f.CurrentWeight, 1e-4f);
        }

        [Test]
        public void BlinkTimer_ClosesThenOpens_WithDeterministicRandom()
        {
            var b = new BlinkTimer(() => 0.5f);                    // 편차 0 → 간격 = 평균 2.5s
            float w = 0f;
            for (float t = 0; t < 2.4f; t += 0.1f) w = b.Step(0.1f);
            Assert.AreEqual(0f, w, 1e-4f);
            b.Step(0.1f);                                          // 2.5s 도달 → 감기 시작
            var closing = b.Step(0.03f);
            Assert.Greater(closing, 0.3f);                         // 감기 0.06s 중 절반
            var closed = b.Step(0.03f);
            Assert.AreEqual(1f, closed, 1e-3f);
            var opening = b.Step(0.05f);                           // 뜨기 0.1s 중 절반
            Assert.AreEqual(0.5f, opening, 0.05f);
            var open = b.Step(0.06f);
            Assert.AreEqual(0f, open, 1e-3f);
        }

        [Test]
        public void LipSyncLevel_ScalesByGain_ClampsAndSmooths()
        {
            var l = new LipSyncLevel();
            Assert.AreEqual(0f, l.Value);
            l.Update(0.25f, 10f);                                  // rms 0.25 × Gain 2 = 0.5, 큰 dt → 거의 수렴
            Assert.AreEqual(0.5f, l.Value, 0.02f);
            l.Update(5f, 10f);
            Assert.AreEqual(1f, l.Value, 0.02f);                   // 클램프
            l.Update(0f, 0.01f);
            Assert.Greater(l.Value, 0.5f);                         // 짧은 dt → 천천히 내려감
        }

        [Test]
        public void HeadAim_ClampsAndDamps_NodAddsPitch()
        {
            var a = new HeadAim();
            // 정면 2m 앞, 오른쪽 5m(=68°) → 요 30° 클램프
            a.Update(new Vector3(5f, 0f, 2f), 10f);                // 큰 dt → 수렴
            Assert.AreEqual(30f, a.Yaw, 0.5f);
            Assert.AreEqual(0f, a.Pitch, 0.5f);
            a.Update(new Vector3(0f, 10f, 2f), 10f);               // 위 → 피치 +20 클램프(위를 보면 양수)
            Assert.AreEqual(20f, a.Pitch, 0.5f);
            a.Update(Vector3.zero, 10f);                            // 타깃 없음/정면 → 0
            a.SetEnabled(false); a.Update(new Vector3(5f, 0f, 2f), 10f);
            Assert.AreEqual(0f, a.Yaw, 0.5f);                      // 끄면 정면
            a.SetEnabled(true);
            a.Update(new Vector3(5f, 0f, 2f), 0.016f);
            Assert.Less(a.Yaw, 15f);                               // 한 프레임엔 절반도 못 감(댐핑)
            a.TriggerNod();
            a.Update(Vector3.zero, 0.2f);                          // 끄덕 0.4s 중 정점
            Assert.Less(a.NodPitch, -8f);
            a.Update(Vector3.zero, 0.3f);
            Assert.AreEqual(0f, a.NodPitch, 1e-3f);                // 끝나면 0
        }

        [Test]
        public void BreathingLayer_IsPeriodicAndSmall()
        {
            var b = new BreathingLayer();
            var s0 = b.Sample(0f); var s1 = b.Sample(1f); var s2 = b.Sample(4f);   // 0.25Hz → 4s 주기
            Assert.AreEqual(s0.ChestPitchDeg, s2.ChestPitchDeg, 1e-3f);
            Assert.AreEqual(1f, s1.ChestPitchDeg, 1e-3f);           // sin(2π·0.25·1)=1 → 진폭 1°
            Assert.LessOrEqual(Mathf.Abs(s1.HipsBobMeters), 0.005f + 1e-6f);
            Assert.LessOrEqual(Mathf.Abs(b.Sample(2.7f).HipsYawDeg), 1.5f + 1e-6f);
        }
    }
}
```

- [ ] **Step 2: 실패 확인** — 필터 `ProjectLucia.Characters.Tests.VrmDriverPartsTests` → 컴파일 오류.

- [ ] **Step 3: 구현(5파일)**

`ExpressionFader.cs`:
```csharp
using UnityEngine;

namespace ProjectLucia.Characters.Vrm
{
    /// <summary>감정 표정 크로스페이드(스펙 2026-08-17 §4.1): 이전 1→0, 새 표정 0→1을 0.3초에. 키는 VRM 표정 키 문자열, "" = 없음.</summary>
    public sealed class ExpressionFader
    {
        public const float FadeSeconds = 0.3f;
        public string Current { get; private set; } = "";
        public float CurrentWeight { get; private set; }
        public string Previous { get; private set; } = "";
        public float PreviousWeight { get; private set; }

        public void SetTarget(string key)
        {
            key = key ?? "";
            if (key == Current) return;
            if (!string.IsNullOrEmpty(Current)) { Previous = Current; PreviousWeight = CurrentWeight; }
            Current = key; CurrentWeight = 0f;
        }

        public void Step(float dt)
        {
            float d = dt / FadeSeconds;
            if (!string.IsNullOrEmpty(Current)) CurrentWeight = Mathf.Min(1f, CurrentWeight + d);
            if (!string.IsNullOrEmpty(Previous))
            {
                PreviousWeight = Mathf.Max(0f, PreviousWeight - d);
                if (PreviousWeight <= 0f) Previous = "";
            }
        }
    }
}
```
`BlinkTimer.cs`:
```csharp
using System;
using UnityEngine;

namespace ProjectLucia.Characters.Vrm
{
    /// <summary>절차적 깜빡임(스펙 §4.3): 간격 평균 2.5s·편차 ±2s(Cubism AutoEyeBlink 계승), 감기 0.06s·뜨기 0.1s. Step은 blink 가중치(0~1)를 돌려준다.</summary>
    public sealed class BlinkTimer
    {
        public const float MeanSeconds = 2.5f, MaxDeviation = 2f, MinInterval = 0.5f, CloseSeconds = 0.06f, OpenSeconds = 0.1f;
        readonly Func<float> _rand01;
        float _untilNext, _phaseT; int _phase;   // 0 대기, 1 감기, 2 뜨기

        public BlinkTimer(Func<float> rand01 = null) { _rand01 = rand01 ?? (() => UnityEngine.Random.value); _untilNext = NextInterval(); }

        float NextInterval() => Mathf.Max(MinInterval, MeanSeconds + (_rand01() * 2f - 1f) * MaxDeviation);

        public float Step(float dt)
        {
            switch (_phase)
            {
                case 0:
                    _untilNext -= dt;
                    if (_untilNext > 0f) return 0f;
                    _phase = 1; _phaseT = 0f; return 0f;
                case 1:
                    _phaseT += dt;
                    if (_phaseT < CloseSeconds) return _phaseT / CloseSeconds;
                    _phase = 2; _phaseT = 0f; return 1f;
                default:
                    _phaseT += dt;
                    if (_phaseT < OpenSeconds) return 1f - _phaseT / OpenSeconds;
                    _phase = 0; _untilNext = NextInterval(); return 0f;
            }
        }
    }
}
```
`LipSyncLevel.cs`:
```csharp
using UnityEngine;

namespace ProjectLucia.Characters.Vrm
{
    /// <summary>오디오 RMS → aa 가중치(스펙 §4.2). Cubism CubismAudioMouthInput 계승: Gain 2, 평활 시간 0.05s(프레임 무관).</summary>
    public sealed class LipSyncLevel
    {
        public const float Gain = 2f, SmoothSeconds = 0.05f;
        public float Value { get; private set; }

        public void Update(float rms, float dt)
        {
            float target = Mathf.Clamp01(rms * Gain);
            float k = 1f - Mathf.Exp(-Mathf.Max(0f, dt) / SmoothSeconds);
            Value = Mathf.Lerp(Value, target, k);
        }

        public void Reset() => Value = 0f;
    }
}
```
`HeadAim.cs`:
```csharp
using UnityEngine;

namespace ProjectLucia.Characters.Vrm
{
    /// <summary>
    /// 머리·목 절차적 조준(스펙 §4.4, Live2D ParamAngleX/Y 대응). 입력은 "머리 위치 기준·모델 정면 +Z" 로컬 좌표.
    /// 요 ±30°·피치 ±20°(위 = 양수), 댐핑 0.15/프레임(60fps 기준·dt 정규화). 끄덕(터치 폴백): 0.4s 동안 -12°·sin.
    /// </summary>
    public sealed class HeadAim
    {
        public const float MaxYaw = 30f, MaxPitch = 20f, Damping = 0.15f, NodSeconds = 0.4f, NodDepthDeg = -12f;
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public float NodPitch { get; private set; }
        bool _enabled = true; float _nodT = -1f;

        public void SetEnabled(bool on) => _enabled = on;
        public void TriggerNod() => _nodT = 0f;

        /// <param name="localTarget">머리 기준 로컬 타깃(모델이 +Z를 본다). zero면 정면.</param>
        public void Update(Vector3 localTarget, float dt)
        {
            float goalYaw = 0f, goalPitch = 0f;
            if (_enabled && localTarget.sqrMagnitude > 1e-6f)
            {
                float horiz = Mathf.Sqrt(localTarget.x * localTarget.x + localTarget.z * localTarget.z);
                goalYaw = Mathf.Clamp(Mathf.Atan2(localTarget.x, Mathf.Max(1e-4f, localTarget.z)) * Mathf.Rad2Deg, -MaxYaw, MaxYaw);
                goalPitch = Mathf.Clamp(Mathf.Atan2(localTarget.y, Mathf.Max(1e-4f, horiz)) * Mathf.Rad2Deg, -MaxPitch, MaxPitch);
            }
            float k = 1f - Mathf.Pow(1f - Damping, Mathf.Max(0f, dt) * 60f);
            Yaw = Mathf.Lerp(Yaw, goalYaw, k);
            Pitch = Mathf.Lerp(Pitch, goalPitch, k);

            if (_nodT >= 0f)
            {
                _nodT += dt;
                if (_nodT >= NodSeconds) { _nodT = -1f; NodPitch = 0f; }
                else NodPitch = NodDepthDeg * Mathf.Sin(Mathf.PI * _nodT / NodSeconds);
            }
        }
    }
}
```
`BreathingLayer.cs`:
```csharp
using UnityEngine;

namespace ProjectLucia.Characters.Vrm
{
    /// <summary>절차적 호흡·체중 이동(스펙 §4.6): 가슴 ±1°(0.25Hz), 힙 상하 5mm, 힙 요 ±1.5°/롤 ±1° 저주파.</summary>
    public sealed class BreathingLayer
    {
        public const float BreathHz = 0.25f, ChestAmpDeg = 1f, HipsBobAmp = 0.005f, SwayYawAmp = 1.5f, SwayRollAmp = 1f, SwayHz = 0.07f;

        public readonly struct Sampled
        {
            public readonly float ChestPitchDeg, HipsBobMeters, HipsYawDeg, HipsRollDeg;
            public Sampled(float c, float b, float y, float r) { ChestPitchDeg = c; HipsBobMeters = b; HipsYawDeg = y; HipsRollDeg = r; }
        }

        public Sampled Sample(float time)
        {
            float w = 2f * Mathf.PI * BreathHz * time;
            float breath = Mathf.Sin(w);
            float sway = 2f * Mathf.PI * SwayHz * time;
            return new Sampled(ChestAmpDeg * breath, HipsBobAmp * breath, SwayYawAmp * Mathf.Sin(sway), SwayRollAmp * Mathf.Sin(sway * 0.7f + 1f));
        }
    }
}
```

- [ ] **Step 4: 통과 확인** — 필터 `ProjectLucia.Characters.Tests.VrmDriverPartsTests` → 5건 passed. 실패하면 상수/허용오차가 아니라 논리를 의심(테스트 기대치는 구현 상수에서 계산한 값).

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Characters/Vrm/ExpressionFader.cs Assets/Scripts/ProjectLucia/Characters/Vrm/ExpressionFader.cs.meta Assets/Scripts/ProjectLucia/Characters/Vrm/BlinkTimer.cs Assets/Scripts/ProjectLucia/Characters/Vrm/BlinkTimer.cs.meta Assets/Scripts/ProjectLucia/Characters/Vrm/LipSyncLevel.cs Assets/Scripts/ProjectLucia/Characters/Vrm/LipSyncLevel.cs.meta Assets/Scripts/ProjectLucia/Characters/Vrm/HeadAim.cs Assets/Scripts/ProjectLucia/Characters/Vrm/HeadAim.cs.meta Assets/Scripts/ProjectLucia/Characters/Vrm/BreathingLayer.cs Assets/Scripts/ProjectLucia/Characters/Vrm/BreathingLayer.cs.meta Assets/Tests/EditMode/Characters/VrmDriverPartsTests.cs Assets/Tests/EditMode/Characters/VrmDriverPartsTests.cs.meta
git commit -m "feat(client): VrmDriver 순수 부품 — 표정 페이드·깜빡임·립싱크·머리 조준·호흡

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 7: `VrmDriver` — LateUpdate 파이프라인

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Characters/Vrm/VrmDriver.cs`

MonoBehaviour라 테스트는 Task 8의 조건부 로드 테스트가 덮는다. 여기서는 컴파일까지.

- [ ] **Step 1: 구현**

`Assets/Scripts/ProjectLucia/Characters/Vrm/VrmDriver.cs`:
```csharp
using System;
using System.Collections.Generic;
using Live2D.Cubism.Framework.LookAt;
using ProjectLucia.Settings;
using UniVRM10;
using UnityEngine;

namespace ProjectLucia.Characters.Vrm
{
    /// <summary>
    /// VRM 캐릭터 드라이버(스펙 2026-08-17 §4). 인스턴스 루트에 붙어 매 LateUpdate에
    /// [절차적 포즈(안식 자세·호흡·체중 이동) → 머리·목 조준 → 표정/깜빡임/립싱크 가중치 → Vrm10Runtime.Process()] 순으로 돈다.
    /// Vrm10Instance.UpdateType은 None이어야 한다(로더가 설정) — 여기서만 Process를 부른다.
    /// 컨트롤 본(Runtime.ControlRig)은 정규화 공간: localRotation identity = T포즈, 축은 모델 루트와 정렬(모델 정면 +Z).
    /// </summary>
    public sealed class VrmDriver : MonoBehaviour
    {
        // 안식 자세(T포즈 → 팔 내림). 왼팔은 -X로 뻗어 있으므로 +Z 회전이 아래, 오른팔은 -Z 회전이 아래.
        public const float RestUpperArmDeg = 62f, RestLowerArmDeg = 12f;
        public const float HeadShare = 0.7f, NeckShare = 0.3f;
        const int SampleCount = 256;

        Vrm10Instance _vrm;
        Transform _tilt;
        ICubismLookTarget _lookTarget;
        AudioSource _audio;
        Transform _lookProxy;
        Light _light;

        readonly ExpressionFader _fader = new ExpressionFader();
        readonly BlinkTimer _blink = new BlinkTimer();
        readonly LipSyncLevel _lip = new LipSyncLevel();
        readonly HeadAim _aim = new HeadAim();
        readonly BreathingLayer _breath = new BreathingLayer();
        readonly float[] _samples = new float[SampleCount];
        readonly Dictionary<string, ExpressionKey> _keyCache = new Dictionary<string, ExpressionKey>(StringComparer.Ordinal);
        readonly HashSet<ExpressionKey> _touched = new HashSet<ExpressionKey>();
        readonly List<string> _diagnostics = new List<string>();
        float _t;
        bool _bound;

        public IReadOnlyList<string> Diagnostics => _diagnostics;
        public string CurrentEmotionKey => _fader.Current;
        public bool IsBound => _bound && _vrm != null;

        /// <summary>로더가 호출. tiltPivot = Root/TiltPivot(시야각 기울기), lookTarget = 씬 CubismLookTarget(마우스 월드 좌표), light = 로더가 만든 Directional Light.</summary>
        public void Bind(Vrm10Instance vrm, Transform tiltPivot, ICubismLookTarget lookTarget, AudioSource audio, Light light)
        {
            _vrm = vrm; _tilt = tiltPivot; _lookTarget = lookTarget; _audio = audio; _light = light;
            _vrm.UpdateType = Vrm10Instance.UpdateTypes.None;
            _lookProxy = new GameObject("VrmLookTarget").transform;
            _lookProxy.SetParent(transform, false);
            _vrm.LookAtTargetType = VRM10ObjectLookAt.LookAtTargetTypes.SpecifiedTransform;
            _vrm.LookAtTarget = _lookProxy;
            _keyCache.Clear();
            foreach (var k in _vrm.Runtime.Expression.ExpressionKeys) _keyCache[k.Name] = k;
            _bound = true;
        }

        public void Unbind()
        {
            _bound = false;
            if (_lookProxy != null) { if (Application.isPlaying) Destroy(_lookProxy.gameObject); else DestroyImmediate(_lookProxy.gameObject); }
            _lookProxy = null; _vrm = null;
        }

        // ── 외부 API ─────────────────────────────────────────────────────
        /// <summary>감정 슬롯 표정 키(매니페스트 expressions[].file). "" = 표정 없음. 없는 키는 진단 1회 + 무시.</summary>
        public void SetEmotionKey(string key)
        {
            key = key ?? "";
            if (key.Length > 0 && !_keyCache.ContainsKey(key))
            {
                var d = "표정 키 없음: " + key;
                if (!_diagnostics.Contains(d)) _diagnostics.Add(d);
                key = "";
            }
            _fader.SetTarget(key);
        }
        public void ClearEmotion() => _fader.SetTarget("");
        /// <summary>터치 폴백 반응(모션 없을 때): 머리 끄덕 0.4s.</summary>
        public void PlayTouchReaction() => _aim.TriggerNod();
        /// <summary>시야각(도, -15~15): 루트를 바운즈 중심 기준 X축으로 기울인다(스펙 §4.7). 양수 = 위에서 보는 느낌(상체가 뒤로).</summary>
        public void SetTilt(float pitchDeg) { if (_tilt != null) _tilt.localRotation = Quaternion.Euler(-Mathf.Clamp(pitchDeg, -15f, 15f), 0f, 0f); }
        public void SetLightIntensity(float v) { if (_light != null) _light.intensity = Mathf.Clamp(v, 0.2f, 2f); }

        // ── 파이프라인 ─────────────────────────────────────────────────
        void LateUpdate()
        {
            if (!IsBound) return;
            float dt = Time.deltaTime; _t += dt;
            var rig = _vrm.Runtime.ControlRig;
            if (rig == null) { _vrm.Runtime.Process(); return; }

            ApplyRestAndBreathing(rig);
            ApplyHeadAim(rig, dt);
            ApplyExpressions(dt);
            _vrm.Runtime.Process();
        }

        void ApplyRestAndBreathing(Vrm10RuntimeControlRig rig)
        {
            var s = _breath.Sample(_t);
            Set(rig, HumanBodyBones.LeftUpperArm, Quaternion.Euler(0f, 0f, RestUpperArmDeg));
            Set(rig, HumanBodyBones.LeftLowerArm, Quaternion.Euler(0f, 0f, RestLowerArmDeg));
            Set(rig, HumanBodyBones.RightUpperArm, Quaternion.Euler(0f, 0f, -RestUpperArmDeg));
            Set(rig, HumanBodyBones.RightLowerArm, Quaternion.Euler(0f, 0f, -RestLowerArmDeg));
            var chest = rig.GetBoneTransform(HumanBodyBones.UpperChest) != null ? HumanBodyBones.UpperChest : HumanBodyBones.Chest;
            Set(rig, chest, Quaternion.Euler(s.ChestPitchDeg, 0f, 0f));
            Set(rig, HumanBodyBones.Hips, Quaternion.Euler(0f, s.HipsYawDeg, s.HipsRollDeg));
            var tpose = (ITPoseProvider)rig;
            var hips = tpose.GetWorldTransform(HumanBodyBones.Hips);
            if (hips.HasValue) ((INormalizedPoseApplicable)rig).SetRawHipsPosition(hips.Value.Translation + new Vector3(0f, s.HipsBobMeters, 0f));
        }

        void ApplyHeadAim(Vrm10RuntimeControlRig rig, float dt)
        {
            var settings = SettingsService.Current;
            bool enabled = (settings == null || settings.character.lookTarget) && _lookTarget != null && _lookTarget.IsActive();
            _aim.SetEnabled(enabled);
            var head = _vrm.Humanoid != null ? _vrm.Humanoid.GetBoneTransform(HumanBodyBones.Head) : null;
            Vector3 local = Vector3.zero;
            if (enabled && head != null)
            {
                var world = _lookTarget.GetPosition();
                _lookProxy.position = world;
                // 머리 기준 로컬(모델 정면 +Z): 인스턴스 트랜스폼 축을 쓰되 원점만 머리로.
                local = _vrm.transform.InverseTransformDirection(world - head.position);
            }
            else if (head != null)
            {
                _lookProxy.position = head.position + _vrm.transform.forward * 5f;   // 정면 5m
            }
            _aim.Update(local, dt);
            float pitch = _aim.Pitch + _aim.NodPitch;
            // 컨트롤 본: X 양수 = 아래를 봄 → 위(양수 pitch)를 보려면 -pitch
            Set(rig, HumanBodyBones.Neck, Quaternion.Euler(-pitch * NeckShare, _aim.Yaw * NeckShare, 0f));
            Set(rig, HumanBodyBones.Head, Quaternion.Euler(-pitch * HeadShare, _aim.Yaw * HeadShare, 0f));
        }

        void ApplyExpressions(float dt)
        {
            var ex = _vrm.Runtime.Expression;
            _fader.Step(dt);
            var live = new HashSet<ExpressionKey>();
            if (_fader.Current.Length > 0 && _keyCache.TryGetValue(_fader.Current, out var cur)) { ex.SetWeight(cur, _fader.CurrentWeight); live.Add(cur); }
            if (_fader.Previous.Length > 0 && _keyCache.TryGetValue(_fader.Previous, out var prev)) { ex.SetWeight(prev, _fader.PreviousWeight); live.Add(prev); }
            foreach (var k in _touched) if (!live.Contains(k)) ex.SetWeight(k, 0f);
            _touched.Clear(); foreach (var k in live) _touched.Add(k);

            if (_keyCache.TryGetValue("blink", out var blink)) ex.SetWeight(blink, _blink.Step(dt));

            float rms = 0f;
            if (_audio != null && _audio.isPlaying)
            {
                _audio.GetOutputData(_samples, 0);
                double sum = 0; for (int i = 0; i < _samples.Length; i++) sum += _samples[i] * _samples[i];
                rms = (float)Math.Sqrt(sum / _samples.Length);
            }
            _lip.Update(rms, dt);
            if (_keyCache.TryGetValue("aa", out var aa)) ex.SetWeight(aa, _lip.Value);
        }

        static void Set(Vrm10RuntimeControlRig rig, HumanBodyBones bone, Quaternion q)
        {
            var t = rig.GetBoneTransform(bone);
            if (t != null) t.localRotation = q;
        }

        void OnDestroy() => Unbind();
    }
}
```
주의: `ITPoseProvider.GetWorldTransform`가 돌려주는 `EuclideanTransform`은 `UniGLTF.Utils` 네임스페이스(`.Translation` 필드) — using이 필요하면 `using UniGLTF.Utils;` 추가.

- [ ] **Step 2: 컴파일 확인** — 컴파일 명령 → `error CS` 없음. API 이름 오류가 나면 `Library/PackageCache/com.vrmc.vrm@*/Runtime/…`의 실제 소스에서 이름을 확인해 맞추고 보고에 적는다(의미 유지).

- [ ] **Step 3: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Characters/Vrm/VrmDriver.cs Assets/Scripts/ProjectLucia/Characters/Vrm/VrmDriver.cs.meta
git commit -m "feat(client): VrmDriver — 안식자세/호흡·머리 조준·표정 페이드·깜빡임·립싱크·Runtime.Process 파이프라인

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 8: `VrmCharacterLoader` + 콜라이더 + 조명 + `LoadedCharacter` 확장 + 조건부 로드 테스트

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Characters/Vrm/VrmHitZone.cs`, `VrmHitColliders.cs`, `VrmSceneLight.cs`, `VrmCharacterLoader.cs`
- Modify: `Assets/Scripts/ProjectLucia/Characters/CharacterLoader.cs`(`LoadedCharacter`·`TryLoadSync`·`LoadAsync`)
- Test: `Assets/Tests/EditMode/Characters/VrmLoaderTests.cs`

- [ ] **Step 1: 실패 테스트**

`Assets/Tests/EditMode/Characters/VrmLoaderTests.cs`:
```csharp
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using ProjectLucia.Characters.Vrm;
using UnityEngine;
using UnityEngine.TestTools;

namespace ProjectLucia.Characters.Tests
{
    public class VrmLoaderTests
    {
        string _runtime; GameObject _parent; LoadedCharacter _loaded;

        [SetUp]
        public void SetUp()
        {
            RadDollPack.RequireOrIgnore();
            _runtime = Path.Combine(Path.GetTempPath(), "lucia-vrmload-" + System.Guid.NewGuid().ToString("N"));
            var dir = Path.Combine(_runtime, "RadDoll"); Directory.CreateDirectory(dir);
            File.Copy(RadDollPack.Path, Path.Combine(dir, "RadDollV3_VRM.vrm"));
            _parent = new GameObject("Live2D Character");
        }

        [TearDown]
        public void TearDown()
        {
            _loaded?.Dispose();
            VrmSceneLight.RestoreAmbient();
            if (_parent != null) Object.DestroyImmediate(_parent);
            if (Directory.Exists(_runtime)) Directory.Delete(_runtime, true);
        }

        [UnityTest]
        public IEnumerator RadDoll_Loads_WithExpressionsCollidersLight_AndDisposes()
        {
            var lib = new CharacterLibrary(_runtime, LuciaPack.PackRoot);
            var entry = lib.Get("RadDoll");
            Assert.IsNotNull(entry);
            Assert.AreEqual(CharacterKind.Vrm, entry.Manifest.Kind);
            var ctx = new LoaderContext { Parent = _parent.transform, AudioInput = null, LookTarget = null, LookCenter = null, SortingOrder = 22 };

            LoadedCharacter c = null; string err = "";
            yield return VrmCharacterLoader.LoadAsync(entry, ctx, (r, e) => { c = r; err = e; }, immediate: true);
            Assert.IsNotNull(c, err);
            _loaded = c;

            Assert.AreEqual(CharacterKind.Vrm, c.Kind);
            Assert.IsNotNull(c.Root); Assert.IsNotNull(c.Vrm); Assert.IsNotNull(c.VrmDriver); Assert.IsNotNull(c.TiltPivot);
            Assert.AreSame(_parent.transform, c.Root.transform.parent);
            Assert.AreEqual(1f, c.BaseScale);
            Assert.AreEqual(Vector3.one, c.Root.transform.localScale);
            Assert.AreEqual(UniVRM10.Vrm10Instance.UpdateTypes.None, c.Vrm.UpdateType);
            Assert.GreaterOrEqual(c.Vrm.Runtime.Expression.ExpressionKeys.Count, 17);
            Assert.IsTrue(c.Vrm.Runtime.Expression.ExpressionKeys.Any(k => k.Name == "happy"));
            // 정면 판정: 로드 후 모델이 카메라(-Z) 쪽을 본다 = 오른팔이 왼팔보다 -X 쪽(캐릭터가 -Z를 보면 오른손은 -X)
            var l = c.Vrm.Humanoid.GetBoneTransform(HumanBodyBones.LeftUpperArm).position.x;
            var r = c.Vrm.Humanoid.GetBoneTransform(HumanBodyBones.RightUpperArm).position.x;
            Assert.Less(r, l, "모델이 -Z(카메라)를 향해야 한다");
            // 콜라이더 6그룹
            var zones = c.Root.GetComponentsInChildren<VrmHitZone>(true);
            CollectionAssert.AreEquivalent(VrmBoneGroups.All, zones.Select(z => z.Group).Distinct());
            // 조명
            Assert.IsNotNull(c.Light); Assert.AreEqual(LightType.Directional, c.Light.GetComponent<Light>().type);
            Assert.IsTrue(c.Diagnostics.Any(d => d.Contains("VRM")));
            // Dispose → 루트/조명 사라짐(에디터: 즉시)
            c.Dispose(); _loaded = null;
            Assert.IsTrue(c.Root == null && c.Vrm == null);
            Assert.AreEqual(0, _parent.transform.childCount);
        }
    }
}
```

- [ ] **Step 2: 실패 확인** — 필터 `ProjectLucia.Characters.Tests.VrmLoaderTests` → 컴파일 오류.

- [ ] **Step 3: 구현 — VrmHitZone / VrmHitColliders / VrmSceneLight**

`VrmHitZone.cs`:
```csharp
using UnityEngine;

namespace ProjectLucia.Characters.Vrm
{
    /// <summary>본 콜라이더에 붙는 태그 — 히트 판정이 그룹 토큰(VrmBoneGroups)을 읽는다.</summary>
    public sealed class VrmHitZone : MonoBehaviour { public string Group = ""; }
}
```
`VrmHitColliders.cs`:
```csharp
using System.Collections.Generic;
using UniVRM10;
using UnityEngine;

namespace ProjectLucia.Characters.Vrm
{
    /// <summary>Humanoid 본에 캡슐/구 콜라이더를 자동 생성(스펙 §4.5). 실제 본의 자식 GO라 포즈를 따라간다. 반지름은 키 1.6m 비율.</summary>
    public static class VrmHitColliders
    {
        public const float ReferenceHeight = 1.6f;

        public static List<GameObject> Build(Vrm10Instance vrm, float modelHeight)
        {
            var made = new List<GameObject>();
            float hs = Mathf.Clamp(modelHeight / ReferenceHeight, 0.3f, 3f);
            foreach (var spec in VrmBoneGroups.Colliders)
            {
                var from = Bone(vrm, spec.From);
                if (from == null) continue;
                var to = spec.To == HumanBodyBones.LastBone ? null : Bone(vrm, spec.To);
                if (spec.To == HumanBodyBones.Neck && to == null) to = Bone(vrm, HumanBodyBones.Head);   // 목 없는 모델
                var go = new GameObject("Hit_" + spec.Group);
                go.transform.SetParent(from, false);
                go.AddComponent<VrmHitZone>().Group = spec.Group;
                float r = spec.Radius * hs;
                if (to == null)
                {
                    go.transform.rotation = Quaternion.identity;
                    var s = go.AddComponent<SphereCollider>();
                    s.radius = r; s.center = spec.SphereOffset * hs;   // 월드 축 기준 오프셋(바인드 시점)
                }
                else
                {
                    var d = to.position - from.position;
                    float len = d.magnitude;
                    go.transform.position = from.position;
                    go.transform.rotation = len > 1e-4f ? Quaternion.LookRotation(d) : Quaternion.identity;
                    var c = go.AddComponent<CapsuleCollider>();
                    c.direction = 2; c.radius = r; c.height = len + 2f * r; c.center = new Vector3(0f, 0f, len * 0.5f);
                }
                made.Add(go);
            }
            return made;
        }

        static Transform Bone(Vrm10Instance vrm, HumanBodyBones b) => vrm.Humanoid != null ? vrm.Humanoid.GetBoneTransform(b) : null;
    }
}
```
`VrmSceneLight.cs`:
```csharp
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectLucia.Characters.Vrm
{
    /// <summary>3D 캐릭터용 조명(스펙 §3.3): Directional Light(그림자 없음, 카메라 쪽 위에서 비춤) + 평면 앰비언트. 2D로 돌아가면 복원.</summary>
    public static class VrmSceneLight
    {
        public static readonly Color AmbientColor = new Color(0.55f, 0.55f, 0.6f);
        static bool s_saved; static AmbientMode s_prevMode; static Color s_prevAmbient;

        public static GameObject Create(Transform parent, float intensity)
        {
            var go = new GameObject("VrmLight");
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(30f, 20f, 0f);   // 빛이 +Z(캐릭터 정면→뒤)로 진행, 약간 위·옆에서
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional; l.shadows = LightShadows.None; l.intensity = Mathf.Clamp(intensity, 0.2f, 2f); l.color = Color.white;
            ApplyAmbient();
            return go;
        }

        public static void ApplyAmbient()
        {
            if (!s_saved) { s_prevMode = RenderSettings.ambientMode; s_prevAmbient = RenderSettings.ambientLight; s_saved = true; }
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = AmbientColor;
        }

        public static void RestoreAmbient()
        {
            if (!s_saved) return;
            RenderSettings.ambientMode = s_prevMode; RenderSettings.ambientLight = s_prevAmbient; s_saved = false;
        }
    }
}
```

- [ ] **Step 4: 구현 — LoadedCharacter 확장(CharacterLoader.cs)**

`LoadedCharacter` 클래스에 필드 추가(`public float BaseScale = 1f;` 위):
```csharp
        public CharacterKind Kind = CharacterKind.Live2D;
        // ── VRM 전용(스펙 2026-08-17 §3.3) — Live2D는 null ──
        public UniVRM10.Vrm10Instance Vrm;
        public ProjectLucia.Characters.Vrm.VrmDriver VrmDriver;   // 필드 `Vrm`과 네임스페이스 `Vrm`이 겹치므로 식(expression) 문맥에선 항상 전체 이름을 쓴다
        /// <summary>Root/TiltPivot/[Vrm10Instance] — 시야각 기울기 축(바운즈 중심).</summary>
        public Transform TiltPivot;
        public GameObject Light;
```
`Dispose()`를 다음으로 교체:
```csharp
        public void Dispose()
        {
            // 파괴 전에 모션/드라이버를 먼저 멈춘다 — 사라진 파라미터를 만지지 않도록.
            if (Driver != null) Driver.Unbind();
            if (VrmDriver != null) VrmDriver.Unbind();
            if (Kind == CharacterKind.Vrm) ProjectLucia.Characters.Vrm.VrmSceneLight.RestoreAmbient();   // `Vrm.`은 필드로 해석되므로 전체 이름
            // VRM: Root 파괴가 RuntimeGltfInstance.OnDestroy를 불러 텍스처·메시·재질을 회수한다(UniVRM v0.131.2 실측).
            if (Root != null) SafeDestroy(Root);
            if (Light != null) SafeDestroy(Light);
            foreach (var o in Owned) if (o != null) SafeDestroy(o);
            Owned.Clear();
            EmotionImages.Clear();
            Root = null; Model = null; Driver = null; Expression = null; ExpressionList = null;
            Vrm = null; VrmDriver = null; TiltPivot = null; Light = null;
        }
```
`TryLoadSync` 시작부에 추가:
```csharp
            if (entry?.Manifest != null && entry.Manifest.Kind == CharacterKind.Vrm) { result = null; error = "VRM 캐릭터는 비동기 로드만 지원합니다."; return false; }
```
`LoadAsync(entry, ctx, done)` 시작부에 추가:
```csharp
            if (entry?.Manifest != null && entry.Manifest.Kind == CharacterKind.Vrm) { yield return ProjectLucia.Characters.Vrm.VrmCharacterLoader.LoadAsync(entry, ctx, done); yield break; }
```
(`LoadedCharacter.Vrm` 필드와 하위 네임스페이스 `Vrm`이 같은 이름이라, 식 문맥에서는 항상 `ProjectLucia.Characters.Vrm.…` 전체 이름을 쓴다. 타입 문맥(`Vrm.VrmDriver`)은 네임스페이스로 풀리지만 혼동을 피해 전체 이름 권장.)

- [ ] **Step 5: 구현 — VrmCharacterLoader**

`Assets/Scripts/ProjectLucia/Characters/Vrm/VrmCharacterLoader.cs`:
```csharp
using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using Live2D.Cubism.Framework.LookAt;
using ProjectLucia.Settings;
using UniGLTF;
using UniVRM10;
using UnityEngine;

namespace ProjectLucia.Characters.Vrm
{
    /// <summary>
    /// .vrm → Vrm10Instance 런타임 로드(스펙 2026-08-17 §3.3). 계층: ctx.Parent / Root(id) / TiltPivot / [Vrm10Instance].
    /// 모델이 카메라(-Z)를 보도록 정면을 판정해 180° 돌리고, 본 콜라이더·조명·VrmDriver를 붙인다. BaseScale = 1(실측 키).
    /// </summary>
    public static class VrmCharacterLoader
    {
        /// <param name="immediate">true = ImmediateCaller(동기, 에디터 테스트). false = RuntimeOnlyAwaitCaller(프레임 분산).</param>
        public static IEnumerator LoadAsync(CharacterEntry entry, LoaderContext ctx, Action<LoadedCharacter, string> done, bool immediate = false)
        {
            var m = entry?.Manifest;
            if (m == null || m.Kind != CharacterKind.Vrm || string.IsNullOrEmpty(m.vrm)) { done(null, "VRM 매니페스트가 아닙니다."); yield break; }
            var path = Path.Combine(entry.Dir, m.vrm);
            if (!File.Exists(path)) { done(null, ".vrm 파일이 없습니다: " + m.vrm); yield break; }

            Task<Vrm10Instance> task;
            try
            {
                task = Vrm10.LoadPathAsync(path, canLoadVrm0X: true, showMeshes: false,
                    awaitCaller: immediate ? (IAwaitCaller)new ImmediateCaller() : new RuntimeOnlyAwaitCaller());
            }
            catch (Exception e) { done(null, "VRM 로드 시작 실패: " + e.Message); yield break; }
            while (!task.IsCompleted) yield return null;
            if (task.IsFaulted || task.Result == null)
            {
                var msg = task.Exception != null ? task.Exception.GetBaseException().Message : "알 수 없는 오류";
                done(null, "VRM 로드 실패: " + msg); yield break;
            }

            var vrm = task.Result;
            var c = new LoadedCharacter { Id = entry.Id, Entry = entry, Kind = CharacterKind.Vrm, Vrm = vrm, BaseScale = 1f };
            try
            {
                Assemble(c, vrm, ctx);
            }
            catch (Exception e)
            {
                c.Dispose();
                var gltf = vrm != null ? vrm.GetComponent<RuntimeGltfInstance>() : null;
                if (gltf != null) gltf.Dispose();
                done(null, "VRM 배선 실패: " + e.Message); yield break;
            }
            done(c, "");
        }

        static void Assemble(LoadedCharacter c, Vrm10Instance vrm, LoaderContext ctx)
        {
            // 계층: Root / TiltPivot / vrm
            var root = new GameObject(c.Id);
            if (ctx.Parent != null) { root.transform.SetParent(ctx.Parent, false); root.layer = ctx.Parent.gameObject.layer; }
            root.transform.localPosition = Vector3.zero; root.transform.localRotation = Quaternion.identity; root.transform.localScale = Vector3.one;
            var tilt = new GameObject("TiltPivot").transform;
            tilt.SetParent(root.transform, false);
            vrm.transform.SetParent(tilt, false);
            vrm.transform.localPosition = Vector3.zero; vrm.transform.localRotation = Quaternion.identity; vrm.transform.localScale = Vector3.one;
            c.Root = root; c.TiltPivot = tilt;

            // 정면 판정: 카메라는 -Z에서 +Z를 본다 → 모델은 -Z를 봐야 한다. Unity에서 +Z를 보는 캐릭터의 오른손은 +X.
            var lArm = vrm.Humanoid != null ? vrm.Humanoid.GetBoneTransform(HumanBodyBones.LeftUpperArm) : null;
            var rArm = vrm.Humanoid != null ? vrm.Humanoid.GetBoneTransform(HumanBodyBones.RightUpperArm) : null;
            bool facesPlusZ = lArm != null && rArm != null && rArm.position.x > lArm.position.x;
            if (facesPlusZ) vrm.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            c.Diagnostics.Add(facesPlusZ ? "VRM 정면 +Z → 180° 회전(카메라 방향)" : "VRM 정면 -Z(그대로)");

            // 키(m): 머리 본 높이 + 0.15 근사 → 틸트 피벗을 바운즈 중심(키/2)으로
            var head = vrm.Humanoid != null ? vrm.Humanoid.GetBoneTransform(HumanBodyBones.Head) : null;
            float height = head != null ? Mathf.Max(0.5f, head.position.y - root.transform.position.y + 0.15f) : 1.6f;
            tilt.localPosition = new Vector3(0f, height * 0.5f, 0f);
            vrm.transform.localPosition = new Vector3(0f, -height * 0.5f, 0f);

            // 메시 표시·오프스크린 바운즈 갱신
            var gltf = vrm.GetComponent<RuntimeGltfInstance>();
            if (gltf != null) { gltf.ShowMeshes(); gltf.EnableUpdateWhenOffscreen(); }

            // 콜라이더·조명·드라이버
            VrmHitColliders.Build(vrm, height);
            // 에디터 테스트에선 SettingsService가 초기화되지 않았을 수 있다 — 기본값으로.
            var settings = SettingsService.Current;
            var state = settings != null ? settings.CharacterState(c.Id) : new CharacterState();
            c.Light = VrmSceneLight.Create(ctx.Parent != null ? ctx.Parent : root.transform, state.lightIntensity);
            var driver = vrm.gameObject.AddComponent<VrmDriver>();
            driver.Bind(vrm, tilt, ctx.LookTarget as ICubismLookTarget, ctx.AudioInput, c.Light.GetComponent<Light>());
            driver.SetTilt(state.cameraPitch);
            c.VrmDriver = driver;

            // 진단
            int springs = vrm.SpringBone != null && vrm.SpringBone.Springs != null ? vrm.SpringBone.Springs.Count : 0;
            int bones = 0; foreach (HumanBodyBones b in Enum.GetValues(typeof(HumanBodyBones))) if (b != HumanBodyBones.LastBone && vrm.Humanoid != null && vrm.Humanoid.GetBoneTransform(b) != null) bones++;
            var meta = vrm.Vrm != null ? vrm.Vrm.Meta : null;
            c.Diagnostics.Add($"VRM 표정 {vrm.Runtime.Expression.ExpressionKeys.Count}·Humanoid 본 {bones}·SpringBone {springs}그룹·키 {height:F2}m" + (meta != null && !string.IsNullOrEmpty(meta.Name) ? $"·메타 '{meta.Name}'" : ""));
            foreach (var slot in EmotionSlots.All)
            {
                var key = c.Manifest.ExpressionFor(slot);
                if (key.Length > 0 && !HasKey(vrm, key)) c.Diagnostics.Add($"표정 키 없음({slot}): {key}");
            }
            c.Diagnostics.Add("BaseScale 1 (VRM 실측 키)");
        }

        static bool HasKey(Vrm10Instance vrm, string key)
        {
            foreach (var k in vrm.Runtime.Expression.ExpressionKeys) if (k.Name == key) return true;
            return false;
        }
    }
}
```
`LoaderContext.LookTarget`은 `UnityEngine.Object`(CubismLookTarget) — `as ICubismLookTarget` 캐스트가 컴파일되지 않으면 `(ctx.LookTarget as Component) is ICubismLookTarget lt ? lt : null`로.

- [ ] **Step 6: 통과 확인** — 필터 `ProjectLucia.Characters.Tests.VrmLoaderTests` → 1건 passed(RadDoll 없으면 Ignored — 이 경우 최소한 컴파일 통과와 다른 테스트 무회귀를 확인하고 "RadDoll 부재로 로드 테스트 미실행"을 보고). 정면 판정 단언이 실패하면 **판정 부호를 뒤집지 말고** 실패 값을 보고(사람이 화면으로 확인 후 결정).

- [ ] **Step 7: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Characters/Vrm/VrmHitZone.cs Assets/Scripts/ProjectLucia/Characters/Vrm/VrmHitZone.cs.meta Assets/Scripts/ProjectLucia/Characters/Vrm/VrmHitColliders.cs Assets/Scripts/ProjectLucia/Characters/Vrm/VrmHitColliders.cs.meta Assets/Scripts/ProjectLucia/Characters/Vrm/VrmSceneLight.cs Assets/Scripts/ProjectLucia/Characters/Vrm/VrmSceneLight.cs.meta Assets/Scripts/ProjectLucia/Characters/Vrm/VrmCharacterLoader.cs Assets/Scripts/ProjectLucia/Characters/Vrm/VrmCharacterLoader.cs.meta Assets/Scripts/ProjectLucia/Characters/CharacterLoader.cs Assets/Tests/EditMode/Characters/VrmLoaderTests.cs Assets/Tests/EditMode/Characters/VrmLoaderTests.cs.meta
git commit -m "feat(client): VrmCharacterLoader — Vrm10 로드·정면 판정·틸트 피벗·본 콜라이더·조명·드라이버 배선 + LoadedCharacter Kind

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 9: 소비자 배선 — 히트/드래그/바운즈/배율/표정/부트스트랩/UI 최소 분기

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Live2D/CharacterHitService.cs`, `CharacterDragController.cs`, `CharacterBoundsUtil.cs`, `CharacterScaleController.cs`, `EmotialController.cs`
- Modify: `Assets/Scripts/ProjectLucia/GUI/UiRuntimeBootstrap.cs`, `GUI/CharacterUi/CharacterMappingController.cs`, `GUI/CharacterUi/CharacterCardController.cs`

전부 Assembly-CSharp — 컴파일 확인 + 스모크. 각 편집은 "현재 코드 → 바꿀 코드"로 적는다; 원문이 다르면 NEEDS_CONTEXT.

- [ ] **Step 1: CharacterHitService — 종류 분기, 파츠 ID 문자열**

`using ProjectLucia.Characters; using ProjectLucia.Characters.Vrm;` 추가. 필드에 `LoadedCharacter _character; readonly RaycastHit[] _physHits = new RaycastHit[16];` 추가. `public void Bind(GameObject model, Camera cam)`을 다음 두 메서드로 교체(기존 본문은 `BindLive2D`로 이동):
```csharp
        /// <summary>현재 캐릭터에 바인드 — 종류별 판정기(2D: CubismRaycaster+삼각형, 3D: 본 콜라이더 Physics.Raycast).</summary>
        public void Bind(LoadedCharacter character, Camera cam)
        {
            _character = character;
            _cam = cam;
            _cachedFrame = -1; _cachedPartId = null; _cachedDrawable = null;
            _meshCache.Clear(); _raycaster = null;
            if (character != null && character.Kind == CharacterKind.Live2D) BindLive2D(character.Root);
        }

        void BindLive2D(GameObject model)
        {
            … (기존 Bind 본문에서 `_cam = cam; _meshCache.Clear(); _cachedFrame = -1; _cachedDrawable = null;` 네 줄을 뺀 나머지 그대로) …
        }
```
`TryHit(Vector2 screenPos, out CubismDrawable drawable)`은 유지하되 내부 캐시 필드에 `string _cachedPartId;`를 더하고, 새 공개 메서드를 추가:
```csharp
        /// <summary>파츠 ID: 2D = 드로어블 이름, 3D = 본 그룹 토큰(VrmBoneGroups). 없으면 null. 반환값 = 캐릭터 위 여부.</summary>
        public bool TryHitPart(Vector2 screenPos, out string partId)
        {
            if (_character != null && _character.Kind == CharacterKind.Vrm) return TryHitVrm(screenPos, out partId);
            var ok = TryHit(screenPos, out var d);
            partId = d != null ? d.name : null;
            return ok;
        }

        bool TryHitVrm(Vector2 screenPos, out string partId)
        {
            if (Time.frameCount == _cachedFrame && (screenPos - _cachedPos).sqrMagnitude < 1f) { partId = _cachedPartId; return _cachedResult; }
            partId = null; bool result = false;
            if (_cam != null && _character != null && _character.Root != null)
            {
                var ray = _cam.ScreenPointToRay(screenPos);
                int n = Physics.RaycastNonAlloc(ray, _physHits, 100f);
                float best = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    var zone = _physHits[i].collider != null ? _physHits[i].collider.GetComponent<VrmHitZone>() : null;
                    if (zone == null || !zone.transform.IsChildOf(_character.Root.transform)) continue;
                    if (_physHits[i].distance < best) { best = _physHits[i].distance; partId = zone.Group; result = true; }
                }
            }
            _cachedFrame = Time.frameCount; _cachedPos = screenPos; _cachedResult = result; _cachedPartId = partId; _cachedDrawable = null;
            return result;
        }
```
그리고 `IsPointOnCharacter`를 `=> TryHitPart(screenPos, out _);`로.

- [ ] **Step 2: CharacterDragController — 클릭 이벤트를 파츠 ID로**

`public event System.Action<CubismDrawable> CharacterClicked;` → `public event System.Action<string> CharacterClicked;   // 파츠 ID: 2D 드로어블 이름 / 3D 본 그룹 토큰`. 클릭 처리:
```csharp
                    CubismDrawable drawable = null;
                    if (HitService != null) HitService.TryHit(Input.mousePosition, out drawable);
                    CharacterClicked?.Invoke(drawable);
```
→
```csharp
                    string partId = null;
                    if (HitService != null) HitService.TryHitPart(Input.mousePosition, out partId);
                    CharacterClicked?.Invoke(partId);
```
(`using Live2D.Cubism.Core;`가 이제 불필요하면 제거.)

- [ ] **Step 3: CharacterBoundsUtil — Renderer 일반화**

`CalculateWorldBounds`를 다음으로 교체:
```csharp
        public static Bounds CalculateWorldBounds(GameObject characterRoot)
        {
            // 2D(CubismDrawable의 MeshRenderer)·3D(SkinnedMeshRenderer) 공통 — 렌더러 합집합.
            var renderers = characterRoot.GetComponentsInChildren<Renderer>();
            bool has = false; var bounds = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var r in renderers)
            {
                if (r == null || !r.enabled) continue;
                if (!has) { bounds = r.bounds; has = true; } else bounds.Encapsulate(r.bounds);
            }
            if (!has && S.Current.misc.debug) Debug.LogError("No enabled Renderer found under character root.");
            return bounds;
        }
```
(`using Live2D.Cubism.Core;` 제거 가능하면 제거.)

- [ ] **Step 4: CharacterScaleController — z도 균일 배율**

`Model.localScale = new Vector3(_baseScale.x * newFactor, _baseScale.y * newFactor, _baseScale.z);` → `Model.localScale = new Vector3(_baseScale.x * newFactor, _baseScale.y * newFactor, _baseScale.z * newFactor);   // 3D는 z도 함께(원근 왜곡 방지); 2D는 z 무관`.

- [ ] **Step 5: UiRuntimeBootstrap — Bind 시그니처·균일 baseScale·파츠 ID**

- `hit.Bind(gm.Live2DGameObject, cam);` → `hit.Bind(gm.CharacterHost != null ? gm.CharacterHost.Current : null, cam);`
- `drag.CharacterClicked += drawable => { … emotial.PlayTouch(drawable != null ? drawable.name : null); };` → 람다 매개변수를 `partId`로, 호출을 `emotial.PlayTouch(partId);`로.
- `new Vector3(charHost.Current.BaseScale, charHost.Current.BaseScale, 1f)` → `Vector3.one * charHost.Current.BaseScale` (초기 바인드), 재바인드의 `new Vector3(next.BaseScale, next.BaseScale, 1f)` → `Vector3.one * next.BaseScale`.
- 재바인드 람다의 `hit.Bind(root, cam);` → `hit.Bind(next, cam);`

- [ ] **Step 6: EmotialController — VRM 분기**

`using ProjectLucia.Characters.Vrm;` 추가(필요 시). `IsReady`를
```csharp
        public bool IsReady => _character != null && _character.Root != null &&
                               (_character.Kind == CharacterKind.Vrm
                                   ? _character.VrmDriver != null && _character.VrmDriver.IsBound
                                   : _character.Driver != null && _character.Expression != null);
```
로. `PlayTouch(string partId)`: `if (!IsReady) return;` 다음에
```csharp
            if (_character.Kind == CharacterKind.Vrm) { _character.VrmDriver.PlayTouchReaction(); return; }   // 2B에서 그룹 .vrma 모션으로 확장
```
`FindPartGroup(string id)`: 루프 안 접두사 매칭 앞에 `if (g.bones != null && System.Array.IndexOf(g.bones, id) >= 0) return g;` 추가(3D 토큰 매칭 — 2B가 그룹 모션에 쓴다). `RandomIdleMotion`·`PlayMotion(MotionClipData…)`·`StopMotion`: 시작부에 `if (_character != null && _character.Kind == CharacterKind.Vrm) return;   // 2B` 추가(`PlayMotion()` 무인자 오버로드도 같은 가드). `UpdateLive2DExpression`: `int index = -1; …; _character.Expression.CurrentExpressionIndex = index;` 블록을
```csharp
            var slot = !string.IsNullOrEmpty(emotion) && EmotionToSlot.TryGetValue(emotion, out var s0) ? s0 : null;
            if (_character.Kind == CharacterKind.Vrm)
                _character.VrmDriver.SetEmotionKey(slot != null ? _character.Manifest.ExpressionFor(slot) : "");
            else
            {
                int index = -1;
                if (slot != null && _character.SlotToIndex.TryGetValue(slot, out var i)) index = i;
                _character.Expression.CurrentExpressionIndex = index;   // -1 = 표정 없음(구 Live2DList.Idle)
            }
```
로(기존 `EmotionToSlot` 사전 그대로 사용). `ClearExpression`: `if (IsReady) { if (_character.Kind == CharacterKind.Vrm) _character.VrmDriver.ClearEmotion(); else _character.Expression.CurrentExpressionIndex = -1; }`.

- [ ] **Step 7: CharacterMappingController·CharacterCardController 최소 분기**

- `CharacterMappingController.OnCharacterClicked(CubismDrawable drawable)` → `OnCharacterClicked(string partId)`; 본문 `drawable == null` → `string.IsNullOrEmpty(partId)`, `g.drawableIdPrefixes = CharacterUiModel.ToggleInList(g.drawableIdPrefixes, drawable.name, true);` → `if (M.Kind == CharacterKind.Vrm) g.bones = CharacterUiModel.ToggleInList(g.bones, partId, true); else g.drawableIdPrefixes = CharacterUiModel.ToggleInList(g.drawableIdPrefixes, partId, true);`
- 같은 파일 `OnAutoMap()`을 다음으로 교체(현재 본문: `Model3Reader.FromFile` → `Build` → 품질/감정 이미지 보존 → `SaveManifest` → `RebuildExpressions/RebuildMotions` → `Populate` → 상태줄):
```csharp
        void OnAutoMap()
        {
            _confirmCard?.SetActive(false);
            if (C == null || M == null) return;
            CharacterManifest fresh;
            if (M.Kind == CharacterKind.Vrm)
            {
                var vinfo = ProjectLucia.Characters.Vrm.VrmInfo.FromFile(Path.Combine(C.Entry.Dir, M.vrm));
                if (vinfo == null) { CharacterAlert.Show("자동 매핑", ".vrm을 읽을 수 없습니다: " + M.vrm); return; }
                fresh = CharacterAutoMapper.BuildVrm(vinfo, M.vrm, CharacterLibrary.RelativeFiles(C.Entry.Dir), M.displayName);
            }
            else
            {
                var info = Model3Reader.FromFile(Path.Combine(C.Entry.Dir, M.model3));
                // model3를 못 읽으면 Build가 빈 Model3Info로 진행해 매핑을 통째로 날린다 — 여기서 멈춘다.
                if (info == null) { CharacterAlert.Show("자동 매핑", "model3.json을 읽을 수 없습니다: " + M.model3); return; }
                fresh = CharacterAutoMapper.Build(info, M.model3, CharacterLibrary.RelativeFiles(C.Entry.Dir), M.displayName);
            }
            fresh.TextureQuality = M.TextureQuality;   // 품질은 매핑이 아니므로 보존
            // 감정 이미지(말풍선·채팅 프로필)도 표정/모션 매핑이 아니다 — 자동 매핑이 지우면 파일만 고아가 되고 다음 기동에 폴백으로 바뀐다.
            foreach (var slot in EmotionImageSlots.All) fresh.SetEmotionImage(slot, M.EmotionImageFor(slot));
            C.Entry.Manifest = fresh;
            SaveManifest();
            if (M.Kind != CharacterKind.Vrm)
            {
                // 표정 재빌드 진단을 모션 재빌드가 지우지 않게 clearDiagnostics:false —
                // 두 섹션의 진단을 한 목록에 모아 보여줘야 자동 매핑 결과를 한눈에 확인할 수 있다.
                CharacterLoader.RebuildExpressions(C);
                CharacterLoader.RebuildMotions(C, clearDiagnostics: false);
            }
            // (VRM은 표정이 키 매핑이라 즉시 반영 — 다음 감정 요청부터 새 키를 쓴다. 모션 재빌드는 2B.)
            Populate();
            // 되돌림은 눈에 보이는 변화가 적어(드롭다운이 조용히 바뀔 뿐) 성공 표시가 필요하다.
            if (_diag != null) _diag.text = AutoMapDoneLabel + "
" + _diag.text;
        }
```
- `CharacterCardController` 가져오기 대화상자: `WindowsFileBrowser.ShowDialog("Live2D 모델 선택", "Live2D 모델 (*.model3.json)|*.model3.json", "json", null, owner)` → `WindowsFileBrowser.ShowDialog("캐릭터 모델 선택", "캐릭터 모델 (*.model3.json;*.vrm)|*.model3.json;*.vrm|Live2D (*.model3.json)|*.model3.json|VRM (*.vrm)|*.vrm", "json", null, owner)`.

- [ ] **Step 8: 컴파일 확인** — 컴파일 명령 → `error CS` 없음. 그 다음 전체 테스트(필터 `ProjectLucia.Layout.Tests|ProjectLucia.Settings.Tests|ProjectLucia.Characters.Tests`) → failed=0.

- [ ] **Step 9: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Live2D/CharacterHitService.cs Assets/Scripts/ProjectLucia/Live2D/CharacterDragController.cs Assets/Scripts/ProjectLucia/Live2D/CharacterBoundsUtil.cs Assets/Scripts/ProjectLucia/Live2D/CharacterScaleController.cs Assets/Scripts/ProjectLucia/Live2D/EmotialController.cs Assets/Scripts/ProjectLucia/GUI/UiRuntimeBootstrap.cs Assets/Scripts/ProjectLucia/GUI/CharacterUi/CharacterMappingController.cs Assets/Scripts/ProjectLucia/GUI/CharacterUi/CharacterCardController.cs
git commit -m "feat(client): VRM 소비자 배선 — 히트/드래그 파츠 ID·바운즈 Renderer 일반화·배율 z 균일·EmotialController 분기·가져오기 필터 .vrm

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

---

### Task 10: 검증 기록

**Files:** Modify `docs/superpowers/plans/2026-08-17-vrm-avatar-core.md`(하단 "검증 기록")

- [ ] **Step 1: 전체 테스트 재확인** — 3필터 → total/passed 실측(기준선 352 + 신규 ≈ 5+5+5+6+5+1 = 27 → 예상 379, RadDoll 없으면 Ignored 2).
- [ ] **Step 2: 검증 기록 작성** — 커밋 SHA 목록·테스트 숫자·API 이름 대체가 있었으면 목록·미결 스모크.
- [ ] **Step 3: 커밋** — `docs(client): VRM 2A 코어 계획 검증 기록`.

---

## 수동 스모크(사람) — 2A 범위

1. `Characters/RadDoll/RadDollV3_VRM.vrm`을 exe 옆(에디터는 프로젝트 루트) `Characters/RadDoll/`에 **복사**해 두고 기동 → 설정 > Live2D 탭 캐릭터 목록에 `RadDoll`이 보이고 선택 시 로드(1~2초) → 캐릭터가 **정면(얼굴)이 보이게** 서 있음, **팔 내린 자세(위로 올라가면 결함)**, 호흡·미세 흔들림, 조명 정상(MToon 음영·분홍 재질 없음), 크기는 RadDoll 키 1.17m/가시 2.31m ≈ 화면 높이 **~50%**, 저장 위치 없을 때 **몸 중심**이 화면 중앙(발이 중앙선에 오면 결함).
2. 감정: 채팅/서버 응답으로 Happy/Sad/Angry 표정 전환(0.3s 페이드), Loading은 표정 없음. 깜빡임 2~4초 간격. TTS 재생 시 입(aa) 움직임.
3. 시선: 마우스가 얼굴 근처면 **비례해서 서서히** 눈+머리가 따라옴(얼굴 밖으로 조금만 나가도 ±30° 끝까지 튀면 결함), 화면 끝에서 최대각(요 ±30/피치 ±20). 눈 흰자 편위도 자연스러운지. 설정에서 시선 끄기·설정창/잠금 열림 → 정면 복귀.
4. 터치: 머리/몸/팔/다리 클릭 → 끄덕 반응(모션은 2B). 클릭스루: 캐릭터 밖 클릭은 통과.
5. 드래그·배율(휠·슬라이더, z 왜곡 없음)·저장/복원·위성 UI 배치.
6. 2D↔3D 왕복 5회 + VRM→VRM(텍스처 품질 드롭다운으로 재로드) 5회: 메모리 증가 없음(작업 관리자), Hierarchy에 `VrmLight` 1개만, 3D→2D 시 조명/앰비언트 원복(2D 색감 동일).
7. `.vrm` 가져오기(설정 카드 [가져오기] → 필터에 .vrm) → `Characters/<파일명>/`에 .vrm(+.vrma)만 복사, 목록 반영, 교체.
8. 기동 시 현재 캐릭터가 RadDoll이면 잠깐 캐릭터 없이 UI만 뜨다 로드됨. 로드 중(1~2초) 채팅 감정이 오면 완료 후 1회 재적용.
9. **Live2D 회귀**(공용화된 히트/바운즈/z배율/EmotialController): 기본 루시아로 파츠 터치·드래그·휠 배율·클릭스루·표정 4종·"위치 초기화" 재확인.
10. 실패 경로: 손상 `.vrm`(사본의 앞 몇 바이트를 깨뜨림) 가져오기 → 거부 알림; 교체 실패 시 이전 캐릭터 유지; currentId가 VRM인데 파일 삭제 후 기동 → 기본 캐릭터 폴백 로그.
11. **플레이어 빌드 1회**로 VRM 로드(Always Included 셰이더·IL2CPP 스트리핑은 에디터에서 검증 불가) — 분홍 재질/"Failed to load" 없음.
- 아직 없는 것(정상): 카드 [3D] 배지·슬라이더 2개·매핑 창의 3D 전용 내용(2C), .vrma 모션(2B).

## 검증 기록

- 2026-08-17 실행(subagent-driven). 브랜치 `vrm-avatar`(master `bfa262c0` 기준).
- 커밋: Task 1 `f53a1a08`(UniVRM v0.131.2 UPM·asmdef·Always Included Shaders — `Packages/manifest.json`·`ProjectSettings/GraphicsSettings.asset`은 이 커밋에서 최초 추적, `packages-lock.json`은 미추적 유지) · Task 2 `6052f905`(VrmInfo — UniJSON 이름 대체 없음, 손상 JSON 방어 try/catch·TryGetMap 추가) · Task 3 `041158e3`(매니페스트 v2) · Task 4 `32a6610c`(BuildVrm·VrmBoneGroups) · Task 5 `ea888337`(라이브러리·가져오기·비동기 부팅) · Task 6 `b342241f`(드라이버 부품 5) · Task 7 `169fd9c2`(VrmDriver) · Task 8 `df7b9595`(로더·콜라이더·조명 — VrmDriver BlinkTimer 생성자 Random.value 예외 수정 포함) + `98dc21f4`(VrmSceneLight 앰비언트 참조 카운트: 교체 순서 "새 로드→옛 Dispose"에서 새 캐릭터 앰비언트 유지) + `7e720071`(컨트롤 릭 기준 프레임: 180° 회전 전 `vrm.Runtime` 선생성·비플레이 에디터 ImmediateCaller 폴백) · Task 9 `33bc26b1`(소비자 배선).
- 테스트: 기준선 352/352 → 최종 3필터 **379/379**, failed 0(Characters 단독 182). RadDoll 존재로 조건부 테스트(VrmInfo 17키·VrmLoaderTests) 실행됨 — Ignored 0.
- RadDoll EditMode 실로드 진단: `VRM 정면 +Z → 180° 회전(카메라 방향)` / `VRM 표정 18·Humanoid 본 29·SpringBone 53그룹·키 1.17m·메타 'RadDollV3'` / 콜라이더 6그룹 / Dispose 후 자식 0.
- 리뷰: Task 1·3·4·6·7은 diff가 계획 원문과 동일해 컨트롤러 직접 대조, Task 2·5·8·9는 스펙+품질 리뷰 승인(Task 8 Important 1건 = 컨트롤 릭 프레임 → 반영). 이월 메모: `CharacterMappingController.SaveAndRebuildMotions`는 VRM에서 `.vrma`를 motion3로 파싱 시도(무해 진단) → 2B에서 Kind 분기; 히트 콜라이더는 Default 레이어(VrmHitZone+IsChildOf로 필터); Physics 자동 동기화 꺼짐(m_AutoSyncTransforms 0)이라 콜라이더 위치가 최대 1 물리 스텝 지연 — 체감 없으면 무시.
- 최종 리뷰(전체 브랜치, `e4554196`): Critical 0, Important 2 → `ed524a98`에서 반영(① VRM 시선 타깃 깊이 0 포화 → 마우스 평면 점과 카메라 중간(LookMix 0.5) ② 발 피벗 중앙 배치 → `LoadedCharacter.PlacementOffsetLocal`/`RootPositionFor`로 바운즈 중심 기준 배치·복구·초기화). Minor 이월: `facesPlusZ=false` 분기(사장 경로)의 거울상 위험, `Standard` Always Included 변형 폭증(빌드 시간), 매핑 창 VRM 표정 드롭다운 "(없음)" 표시(2C), 극단 폴백 실패 시 카드 busy 잔존.
- 2026-08-18 사용자 1차 스모크(빌드) 반영 `99457f11`: 밝음→앰비언트 0.32, 얼굴만 따라옴→상체 요 15% 추가, 화면 끝 몸 방향→(시청자 자동 요 시도), 위성 UI 흔들림→3D 고정 바운즈(`CharacterScreenBoundsProvider.StablePose`, 바인드+3프레임 캡처), 키/중심을 렌더러 바운즈로(RadDoll 실측 키 1.27m·중심 0.637). 이어서 사용자 결정으로 **자동 시청자 요 제거 → `CharacterState.cameraYaw`(±45°) 설정값 + `VrmDriver.SetYaw`**(2C: 슬라이더 3개 — 조명·상하·좌우; 회전/배율 변경 시 `CharacterScreenBoundsProvider.RecaptureStable()` 호출 필요).
- 2026-08-18 사용자 2차 보고 반영: VRM 비동기 부팅 시 "캐릭터를 불러오지 못했습니다" 오탐 알림(IsLoading 미고려) 수리 + 캐릭터 카드 3D 슬라이더 3행(조명·상하·좌우, `CharacterUiBaker` 재베이크·`CharacterCardController` 즉시 반영·0.5s 디바운스 저장·회전 시 `RecaptureStable`) `c33e6f48` — 2C의 슬라이더 항목 선행 완료.
- 2026-08-18 사용자 빌드 스모크 2라운드 통과(밝기·시선·화면 끝 정면·위성 UI·3D 부팅·슬라이더 3개) → master 병합. 남은 항목(플레이어 빌드 셰이더 확인·손상 파일 경로)은 2B/2C 스모크와 함께. 특히 ① 정면·팔 내림·머리 조준 방향(컨트롤 릭 프레임 수정은 플레이 모드 전용 경로라 EditMode로 못 잡음) ② 키 1.17m 기준 틸트 피벗·콜라이더 크기 ③ 2D↔3D 왕복 앰비언트/메모리.
- 2026-08-18 A+C: 빌보드 요 복원(+cameraYaw 오프셋)·FOV 20/거리 6.5488(2D 픽셀 불변, CameraRig 재베이크)·시선 화면 오프셋 기반 `fa3e3dfd`; 스모크: 화면 끝에서 정면 유지, Live2D 픽셀 동일(스크린샷 비교), 시선 비례.
