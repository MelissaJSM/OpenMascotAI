# Live2D 감정·모션 자동 생성 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 캐릭터 매핑 창의 "자동 생성" 버튼 — 선택된 Live2D 모델의 파라미터만으로 감정 exp3 4종·대기 motion3 3종·터치 motion3 2종을 model3.json 옆에 합성하고 빈 슬롯에 연결한다.

**Architecture:** 순수 계산부(역할 해석 `Live2DParamResolver` → 커브 저작 `Live2DCurveWriter` → 카탈로그 `Live2DMotionCatalog` → 연결 `Live2DAutoSet.Apply`)를 `OpenMascotAI.Characters` 어셈블리의 `AutoGen/`에 격리하고, IO(`WriteAll`)와 UI(버튼)만 밖에 둔다. JSON은 SDK DTO(`CubismExp3Json`/`CubismMotion3Json`)를 직접 만들어 `JsonUtility.ToJson`으로 직렬화한다 — 소비자(`LoadFrom`)도 JsonUtility라 스키마가 어긋날 수 없다.

**Tech Stack:** Unity 6000.3.5f2, Live2D Cubism SDK(프로젝트 동봉), NUnit EditMode. 스펙: `docs/superpowers/specs/2026-08-20-live2d-auto-motion-design.md`

---

## 공통 실행 규칙 (모든 태스크)

- 작업 루트: `C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client` (git 루트는 한 단계 위 `OpenMascotAI`, 브랜치 main)
- **Unity 배치 실행 전 반드시 Unity.exe 프로세스가 없는지 확인**(`Get-Process Unity`). 열려 있으면 사용자에게 닫아 달라고 요청하고 BLOCKED.
- **`-runTests`에 `-quit` 금지**(테스트가 돌기 전에 종료된다). PowerShell에서 `& Unity.exe`는 기다리지 않는다 — 반드시 `Start-Process -Wait` 사용.
- 테스트 실행(이하 "테스트 실행 명령"이라 부른다):

```powershell
Remove-Item "$env:TEMP\l2dgen-tests.xml" -ErrorAction SilentlyContinue
Start-Process -FilePath "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -ArgumentList @(
  '-batchmode','-projectPath','C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client',
  '-runTests','-testPlatform','EditMode','-testFilter','OpenMascotAI.Characters.Tests',
  '-testResults',"$env:TEMP\l2dgen-tests.xml",'-logFile',"$env:TEMP\l2dgen-tests.log") -Wait -NoNewWindow
[xml]$r = Get-Content "$env:TEMP\l2dgen-tests.xml"
"total=$($r.'test-run'.total) passed=$($r.'test-run'.passed) failed=$($r.'test-run'.failed) skipped=$($r.'test-run'.skipped)"
$r.SelectNodes("//test-case[@result='Failed']") | ForEach-Object { $_.fullname; $_.failure.message.'#cdata-section' }
```

- 기준선(2026-08-20 현재): Characters 필터 311 통과, skipped 0. **skipped가 0이 아니면 실패로 취급**(파일 누락 자기-무시 함정).
- 커밋은 git 루트에서: `git -C "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI" add/commit`. 메시지 끝에 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`.
- 새 `.cs` 파일을 만들면 Unity가 `.meta`를 생성한다 — 커밋에 `.meta`도 포함할 것(첫 배치 실행 후 생긴다).

**참고용 기존 코드(수정 전 읽어 볼 것):**
- 역할 모델: `Assets/Scripts/OpenMascotAI/Characters/CharacterAutoMapper.cs` (Rebase·빈 매니페스트 규약)
- 소비자: `Assets/Scripts/OpenMascotAI/Characters/Motion/MotionClipData.cs` (`FromMotion3Json`)
- SDK DTO: `Assets/Live2D/Cubism/Framework/Json/CubismMotion3Json.cs`(Meta 필드·SerializableCurve), `CubismExp3Json.cs`, `CubismDisplayInfo3Json.cs`
- UI: `Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs` (OnAutoMap 패턴, line 318~)
- 베이커: `Assets/Scripts/OpenMascotAI/Editor/CharacterUiBaker.cs` line 190~196 (Actions 버튼 행)

---

### Task 1: Live2DParamResolver — 표준 ID 해석

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DParamResolver.cs`
- Test: `Assets/Tests/EditMode/Characters/Live2DParamResolverTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

```csharp
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Characters.AutoGen;

namespace OpenMascotAI.Characters.Tests
{
    public class Live2DParamResolverTests
    {
        internal static Live2DParamDescriptor P(string id, float min = -30f, float max = 30f, float def = 0f, string name = "")
            => new Live2DParamDescriptor { Id = id, Min = min, Max = max, Default = def, DisplayName = name };

        /// <summary>표준 전체 세트 — 카탈로그 테스트도 재사용한다.</summary>
        internal static List<Live2DParamDescriptor> StandardSet() => new List<Live2DParamDescriptor>
        {
            P("ParamAngleX"), P("ParamAngleY"), P("ParamAngleZ"),
            P("ParamBodyAngleX", -10f, 10f), P("ParamBodyAngleY", -10f, 10f), P("ParamBodyAngleZ", -10f, 10f),
            P("ParamEyeBallX", -1f, 1f), P("ParamEyeBallY", -1f, 1f),
            P("ParamEyeLSmile", 0f, 1f), P("ParamEyeRSmile", 0f, 1f),
            P("ParamBrowLY", -1f, 1f), P("ParamBrowRY", -1f, 1f),
            P("ParamBrowLForm", -1f, 1f), P("ParamBrowRForm", -1f, 1f),
            P("ParamBrowLAngle", -1f, 1f), P("ParamBrowRAngle", -1f, 1f),
            P("ParamMouthForm", -1f, 1f), P("ParamCheek", 0f, 1f), P("ParamBreath", 0f, 1f),
        };

        internal static readonly string[] LookOwned =
            { "ParamAngleX", "ParamAngleY", "ParamBodyAngleX", "ParamBodyAngleY", "ParamBodyAngleZ", "ParamEyeBallX", "ParamEyeBallY" };

        [Test]
        public void Resolve_StandardIds_MapsEveryRole()
        {
            var map = Live2DParamResolver.Resolve(StandardSet(), new string[0], LookOwned);
            foreach (Live2DRole role in System.Enum.GetValues(typeof(Live2DRole)))
                Assert.IsTrue(map.Has(role), role + " 미해석");
            Assert.AreEqual("ParamAngleZ", map.Roles[Live2DRole.HeadZ].Id);
            Assert.AreEqual("ParamBodyAngleX", map.Roles[Live2DRole.BodyX].Id);   // HeadX가 선점하지 않아야 한다
        }

        [Test]
        public void Resolve_LegacyUnderscoreIds_MapAsStandard()
        {
            var ps = new List<Live2DParamDescriptor> { P("PARAM_ANGLE_Z"), P("PARAM_MOUTH_FORM", -1f, 1f) };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            Assert.AreEqual("PARAM_ANGLE_Z", map.Roles[Live2DRole.HeadZ].Id);
            Assert.AreEqual("PARAM_MOUTH_FORM", map.Roles[Live2DRole.MouthForm].Id);
        }

        [Test]
        public void Resolve_BannedIds_AreNeverUsed()
        {
            var map = Live2DParamResolver.Resolve(StandardSet(), new[] { "ParamCheek", "ParamBreath" }, new string[0]);
            Assert.IsFalse(map.Has(Live2DRole.Cheek));
            Assert.IsFalse(map.Has(Live2DRole.Breath));
        }

        [Test]
        public void Resolve_LookOwnedIds_MarkExpressionForbidden()
        {
            var map = Live2DParamResolver.Resolve(StandardSet(), new string[0], LookOwned);
            Assert.IsTrue(map.ExpressionForbidden.Contains(Live2DRole.HeadX));
            Assert.IsTrue(map.ExpressionForbidden.Contains(Live2DRole.EyeBallY));
            Assert.IsFalse(map.ExpressionForbidden.Contains(Live2DRole.HeadZ));   // AngleZ는 시선 비소유
            Assert.IsFalse(map.ExpressionForbidden.Contains(Live2DRole.MouthForm));
        }

        [Test]
        public void Resolve_EachParamClaimedOnce()
        {
            var map = Live2DParamResolver.Resolve(StandardSet(), new string[0], new string[0]);
            var ids = map.Roles.Values.Select(p => p.Id).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count(), "한 파라미터가 두 역할에 배정됐다");
        }

        [Test]
        public void Resolve_NothingMatches_EmptyMap()
        {
            var ps = new List<Live2DParamDescriptor> { P("Param1"), P("Param2") };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            Assert.AreEqual(0, map.Roles.Count);
        }
    }
}
```

- [ ] **Step 2: 구현 파일 뼈대 없이 테스트 실행 → 컴파일 실패 확인**

테스트 실행 명령 실행. Expected: 로그에 `Live2DParamDescriptor` 없음 컴파일 오류(또는 결과 xml 미생성). 이 확인은 생략 가능 — Step 3과 묶어 한 번만 돌려도 된다(Unity 배치 1회 ≈ 2분이므로).

- [ ] **Step 3: 구현**

`Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DParamResolver.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenMascotAI.Characters.AutoGen
{
    /// <summary>생성기가 아는 파라미터 역할(스펙 §6). 모델의 실제 ID는 Live2DParamResolver가 찾는다.</summary>
    public enum Live2DRole
    {
        BodyX, BodyY, BodyZ,      // 몸 회전 — Body가 Head보다 앞이어야 이름 힌트에서 "bodyanglex"가 "anglex"보다 먼저 선점한다
        HeadX, HeadY, HeadZ,      // 머리 회전(X/Y는 통상 시선 소유, Z는 자유 = 생존 채널)
        EyeBallX, EyeBallY,       // 눈동자(통상 시선 소유)
        EyeSmileL, EyeSmileR,
        BrowLY, BrowRY, BrowLForm, BrowRForm, BrowLAngle, BrowRAngle,
        MouthForm, Cheek, Breath,
    }

    /// <summary>모델 파라미터 1개의 요약(순수 데이터) — CubismModel.Parameters + cdi3 표시 이름.</summary>
    public struct Live2DParamDescriptor
    {
        public string Id;
        public float Min;
        public float Max;
        public float Default;
        /// <summary>cdi3 표시 이름 — 없으면 빈 문자열.</summary>
        public string DisplayName;
    }

    /// <summary>해석 결과. ExpressionForbidden = 시선 소유 역할(표정에서 생략, 모션은 허용 — 스펙 §4).</summary>
    public sealed class Live2DRoleMap
    {
        public readonly Dictionary<Live2DRole, Live2DParamDescriptor> Roles = new Dictionary<Live2DRole, Live2DParamDescriptor>();
        public readonly HashSet<Live2DRole> ExpressionForbidden = new HashSet<Live2DRole>();
        public bool Has(Live2DRole r) => Roles.ContainsKey(r);
    }

    /// <summary>
    /// 파라미터 → 역할 해석(스펙 §6). 순수·결정적. 순서: 표준 ID 정확 일치 → cdi3 이름/ID 부분 일치 → 실패.
    /// 한 파라미터는 한 역할에만 배정된다(선점). bannedIds(눈깜빡임·립싱크)는 어디에도 쓰지 않는다.
    /// </summary>
    public static class Live2DParamResolver
    {
        // Cubism 표준 파라미터 ID. Norm()이 대소문자·공백·밑줄·하이픈을 지우므로 구형 PARAM_ANGLE_X 표기도 같은 키가 된다.
        static readonly (Live2DRole role, string std)[] Standard =
        {
            (Live2DRole.BodyX, "ParamBodyAngleX"), (Live2DRole.BodyY, "ParamBodyAngleY"), (Live2DRole.BodyZ, "ParamBodyAngleZ"),
            (Live2DRole.HeadX, "ParamAngleX"), (Live2DRole.HeadY, "ParamAngleY"), (Live2DRole.HeadZ, "ParamAngleZ"),
            (Live2DRole.EyeBallX, "ParamEyeBallX"), (Live2DRole.EyeBallY, "ParamEyeBallY"),
            (Live2DRole.EyeSmileL, "ParamEyeLSmile"), (Live2DRole.EyeSmileR, "ParamEyeRSmile"),
            (Live2DRole.BrowLY, "ParamBrowLY"), (Live2DRole.BrowRY, "ParamBrowRY"),
            (Live2DRole.BrowLForm, "ParamBrowLForm"), (Live2DRole.BrowRForm, "ParamBrowRForm"),
            (Live2DRole.BrowLAngle, "ParamBrowLAngle"), (Live2DRole.BrowRAngle, "ParamBrowRAngle"),
            (Live2DRole.MouthForm, "ParamMouthForm"), (Live2DRole.Cheek, "ParamCheek"), (Live2DRole.Breath, "ParamBreath"),
        };

        // cdi3 표시 이름/ID 부분 일치 힌트(정규화 후 Contains). 표 순서 = 선점 순서 — Body*가 Head*보다 먼저다.
        static readonly (Live2DRole role, string[] kws)[] NameHints =
        {
            (Live2DRole.BodyX, new[] { "bodyanglex", "bodyx", "몸좌우", "몸통좌우", "体の回転x", "体x" }),
            (Live2DRole.BodyY, new[] { "bodyangley", "bodyy", "몸상하", "몸통상하", "体の回転y", "体y" }),
            (Live2DRole.BodyZ, new[] { "bodyanglez", "bodyz", "몸기울", "몸통기울", "体の回転z", "体z" }),
            (Live2DRole.HeadX, new[] { "anglex", "머리좌우", "얼굴좌우", "顔の回転x", "角度x" }),
            (Live2DRole.HeadY, new[] { "angley", "머리상하", "얼굴상하", "顔の回転y", "角度y" }),
            (Live2DRole.HeadZ, new[] { "anglez", "머리기울", "갸웃", "顔の回転z", "角度z" }),
            (Live2DRole.EyeBallX, new[] { "eyeballx", "눈동자좌우", "눈동자x", "目玉x", "瞳x" }),
            (Live2DRole.EyeBallY, new[] { "eyebally", "눈동자상하", "눈동자y", "目玉y", "瞳y" }),
            (Live2DRole.EyeSmileL, new[] { "eyelsmile", "왼눈웃음", "左目笑" }),
            (Live2DRole.EyeSmileR, new[] { "eyersmile", "오른눈웃음", "右目笑" }),
            (Live2DRole.BrowLY, new[] { "browly", "왼눈썹높이", "左眉上下" }),
            (Live2DRole.BrowRY, new[] { "browry", "오른눈썹높이", "右眉上下" }),
            (Live2DRole.BrowLForm, new[] { "browlform", "왼눈썹형태", "左眉変形" }),
            (Live2DRole.BrowRForm, new[] { "browrform", "오른눈썹형태", "右眉変形" }),
            (Live2DRole.BrowLAngle, new[] { "browlangle", "왼눈썹각도", "左眉角度" }),
            (Live2DRole.BrowRAngle, new[] { "browrangle", "오른눈썹각도", "右眉角度" }),
            (Live2DRole.MouthForm, new[] { "mouthform", "입꼬리", "입모양", "口変形" }),
            (Live2DRole.Cheek, new[] { "cheek", "홍조", "照れ", "頬" }),
            (Live2DRole.Breath, new[] { "breath", "호흡", "呼吸" }),
        };

        public static Live2DRoleMap Resolve(IReadOnlyList<Live2DParamDescriptor> parameters,
            IEnumerable<string> bannedIds, IEnumerable<string> lookOwnedIds)
        {
            var map = new Live2DRoleMap();
            var ps = (parameters ?? new List<Live2DParamDescriptor>()).Where(p => !string.IsNullOrEmpty(p.Id)).ToList();
            var banned = new HashSet<string>((bannedIds ?? Enumerable.Empty<string>()).Select(Norm));
            var used = new HashSet<string>(StringComparer.Ordinal);

            // 1) 표준 ID 정확 일치("param" 접두사 유무 허용)
            foreach (var (role, std) in Standard)
            {
                var key = Norm(std); var keyBare = StripParam(key);
                foreach (var p in ps)
                {
                    if (used.Contains(p.Id) || banned.Contains(Norm(p.Id))) continue;
                    var n = Norm(p.Id);
                    if (n == key || StripParam(n) == keyBare) { map.Roles[role] = p; used.Add(p.Id); break; }
                }
            }

            // 2) cdi3 이름/ID 부분 일치 — 표준으로 못 찾은 역할만
            foreach (var (role, kws) in NameHints)
            {
                if (map.Roles.ContainsKey(role)) continue;
                foreach (var p in ps)
                {
                    if (used.Contains(p.Id) || banned.Contains(Norm(p.Id))) continue;
                    var hay = Norm(p.DisplayName) + "|" + Norm(p.Id);
                    if (kws.Any(k => hay.Contains(k))) { map.Roles[role] = p; used.Add(p.Id); break; }
                }
            }

            // 3) 시선 소유 역할 표시(표정 금지 — 스펙 §4)
            var look = new HashSet<string>((lookOwnedIds ?? Enumerable.Empty<string>()).Select(Norm));
            foreach (var kv in map.Roles)
                if (look.Contains(Norm(kv.Value.Id))) map.ExpressionForbidden.Add(kv.Key);
            return map;
        }

        /// <summary>소문자 + 공백/밑줄/하이픈 제거 — CJK는 그대로 남는다.</summary>
        internal static string Norm(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new System.Text.StringBuilder(s.Length);
            foreach (var ch in s)
            {
                if (ch == ' ' || ch == '_' || ch == '-' || ch == '\t') continue;
                sb.Append(char.ToLowerInvariant(ch));
            }
            return sb.ToString();
        }

        static string StripParam(string norm)
            => norm.StartsWith("param", StringComparison.Ordinal) ? norm.Substring(5) : norm;
    }
}
```

- [ ] **Step 4: 테스트 실행 → 통과 확인**

테스트 실행 명령. Expected: `failed=0 skipped=0`, total은 기준선 311 + 6 = 317.

- [ ] **Step 5: 커밋**

```powershell
git -C "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI" add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/AutoGen OpenMascotAI_Client/Assets/Tests/EditMode/Characters/Live2DParamResolverTests.cs*
git -C "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI" commit -m @'
feat(client): add Live2D parameter role resolver for auto motion generation

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
'@
```

---

### Task 2: Live2DParamResolver — cdi3 이름 휴리스틱 검증 보강

Task 1 구현에 NameHints가 이미 들어 있다 — 이 태스크는 휴리스틱 전용 테스트를 추가해 계약을 고정한다.

**Files:**
- Modify: `Assets/Tests/EditMode/Characters/Live2DParamResolverTests.cs`

- [ ] **Step 1: 휴리스틱 테스트 추가**

`Live2DParamResolverTests` 클래스 안에 추가:

```csharp
        [Test]
        public void Resolve_Cdi3Names_FallbackMatchesNonStandardIds()
        {
            var ps = new List<Live2DParamDescriptor>
            {
                P("Param1", name: "머리 좌우"), P("Param2", name: "머리 기울이기"),
                P("Param3", -10f, 10f, name: "体の回転X"), P("Param4", -1f, 1f, name: "口変形"),
                P("Param5", 0f, 1f, name: "頬染め"), P("Param6", 0f, 1f, name: "呼吸"),
            };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            Assert.AreEqual("Param1", map.Roles[Live2DRole.HeadX].Id);
            Assert.AreEqual("Param2", map.Roles[Live2DRole.HeadZ].Id);
            Assert.AreEqual("Param3", map.Roles[Live2DRole.BodyX].Id);
            Assert.AreEqual("Param4", map.Roles[Live2DRole.MouthForm].Id);
            Assert.AreEqual("Param5", map.Roles[Live2DRole.Cheek].Id);
            Assert.AreEqual("Param6", map.Roles[Live2DRole.Breath].Id);
        }

        [Test]
        public void Resolve_BodyClaimsBeforeHead_OnIdContains()
        {
            // 비표준 접두사 ID "MyBodyAngleX"는 "anglex"도 포함한다 — Body가 먼저 선점해야 HeadX로 오배정되지 않는다.
            var ps = new List<Live2DParamDescriptor> { P("MyBodyAngleX", -10f, 10f) };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            Assert.AreEqual("MyBodyAngleX", map.Roles[Live2DRole.BodyX].Id);
            Assert.IsFalse(map.Has(Live2DRole.HeadX));
        }

        [Test]
        public void Resolve_StandardWinsOverName()
        {
            // 표준 ID가 있으면 이름이 다른 역할을 가리켜도 표준이 이긴다(1단계가 먼저 선점).
            var ps = new List<Live2DParamDescriptor> { P("ParamAngleZ", name: "머리 좌우") };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            Assert.AreEqual("ParamAngleZ", map.Roles[Live2DRole.HeadZ].Id);
            Assert.IsFalse(map.Has(Live2DRole.HeadX));
        }
```

- [ ] **Step 2: 테스트 실행 → 통과 확인**

테스트 실행 명령. Expected: `failed=0 skipped=0`, total 320.

- [ ] **Step 3: 커밋**

```powershell
git -C "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI" add OpenMascotAI_Client/Assets/Tests/EditMode/Characters/Live2DParamResolverTests.cs
git -C "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI" commit -m @'
test(client): pin cdi3 name heuristic contract for Live2D role resolver

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
'@
```

---

### Task 3: Live2DCurveWriter — 진폭·세그먼트·JSON 저작

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DCurveWriter.cs`
- Test: `Assets/Tests/EditMode/Characters/Live2DCurveWriterTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

```csharp
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Characters.AutoGen;
using OpenMascotAI.Characters.Motion;
using Live2D.Cubism.Framework.Json;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    public class Live2DCurveWriterTests
    {
        static readonly Live2DParamDescriptor Angle = new Live2DParamDescriptor { Id = "ParamAngleZ", Min = -30f, Max = 30f, Default = 0f };
        static readonly Live2DParamDescriptor Breath = new Live2DParamDescriptor { Id = "ParamBreath", Min = 0f, Max = 1f, Default = 0f };
        static readonly Live2DParamDescriptor Skew = new Live2DParamDescriptor { Id = "P", Min = -1f, Max = 3f, Default = 1f };

        [Test]
        public void Level_MapsFractionToRange()
        {
            Assert.AreEqual(30f, Live2DCurveWriter.Level(Angle, 1f), 1e-4f);
            Assert.AreEqual(-30f, Live2DCurveWriter.Level(Angle, -1f), 1e-4f);
            Assert.AreEqual(0f, Live2DCurveWriter.Level(Angle, 0f), 1e-4f);
            Assert.AreEqual(15f, Live2DCurveWriter.Level(Angle, 0.5f), 1e-4f);
            // 비대칭 범위: Default 중심으로 위/아래가 따로 스케일된다
            Assert.AreEqual(3f, Live2DCurveWriter.Level(Skew, 1f), 1e-4f);
            Assert.AreEqual(-1f, Live2DCurveWriter.Level(Skew, -1f), 1e-4f);
            Assert.AreEqual(2f, Live2DCurveWriter.Level(Skew, 0.5f), 1e-4f);
            // 0..1 파라미터에서 음수 f는 Default(0) 아래로 못 내려간다(클램프)
            Assert.AreEqual(0f, Live2DCurveWriter.Level(Breath, -0.5f), 1e-4f);
        }

        [Test]
        public void MotionJson_RoundtripsThroughMotionClipData()
        {
            var keys = new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 10f), new Vector2(2f, 0f) };
            var seg = Live2DCurveWriter.ToSegments(keys, -30f, 30f);
            var json = Live2DCurveWriter.MotionJson(2f, true, 1f, new List<(string, float[])> { ("ParamAngleZ", seg) });
            var clip = MotionClipData.FromMotion3Json(json, "t");
            Assert.NotNull(clip, "소비자 파서가 못 읽는다");
            Assert.AreEqual(2f, clip.Length, 1e-3f);
            Assert.IsTrue(clip.Loop);
            Assert.AreEqual(1, clip.CurveCount);
            Assert.AreEqual(MotionCurveKind.Parameter, clip.Kinds[0]);
            Assert.AreEqual(10f, clip.Curves[0].Evaluate(1f), 0.2f);
            Assert.AreEqual(0f, clip.Curves[0].Evaluate(0f), 1e-3f);
            Assert.AreEqual(0f, clip.Curves[0].Evaluate(2f), 1e-3f);
        }

        [Test]
        public void ToSegments_ControlPointsStayInRange()
        {
            // 급한 꺾임에서 Catmull-Rom 제어점이 범위를 넘을 수 있다 — 클램프로 커브 전체가 범위 안이어야 한다.
            var keys = new List<Vector2> { new Vector2(0f, 0f), new Vector2(0.2f, 30f), new Vector2(0.4f, -30f), new Vector2(1f, 0f) };
            var seg = Live2DCurveWriter.ToSegments(keys, -30f, 30f);
            var json = Live2DCurveWriter.MotionJson(1f, false, 0.3f, new List<(string, float[])> { ("ParamAngleZ", seg) });
            var clip = MotionClipData.FromMotion3Json(json, "t");
            for (int i = 0; i <= 60; i++)
            {
                float v = clip.Curves[0].Evaluate(i / 60f);
                Assert.That(v, Is.InRange(-30.001f, 30.001f), $"t={i / 60f:0.00}에서 범위 이탈: {v}");
            }
        }

        [Test]
        public void ExpressionJson_RoundtripsThroughSdkParser()
        {
            var json = Live2DCurveWriter.ExpressionJson(new List<(string, float)> { ("ParamMouthForm", 1f), ("ParamCheek", 0.8f) });
            var e = CubismExp3Json.LoadFrom(json);
            Assert.NotNull(e);
            Assert.AreEqual("Live2D Expression", e.Type);
            Assert.AreEqual(2, e.Parameters.Length);
            Assert.IsTrue(e.Parameters.All(p => p.Blend == "Add"));
            Assert.AreEqual("ParamMouthForm", e.Parameters[0].Id);
            Assert.AreEqual(1f, e.Parameters[0].Value, 1e-4f);
        }

        [Test]
        public void MotionJson_MetaCountsMatchCurves()
        {
            var keys = new List<Vector2> { new Vector2(0f, 0f), new Vector2(1f, 5f), new Vector2(2f, 0f) };
            var seg = Live2DCurveWriter.ToSegments(keys, -30f, 30f);
            var json = Live2DCurveWriter.MotionJson(2f, false, 0.3f, new List<(string, float[])> { ("A", seg), ("B", seg) });
            var m = CubismMotion3Json.LoadFrom(json);
            Assert.AreEqual(2, m.Meta.CurveCount);
            Assert.AreEqual(4, m.Meta.TotalSegmentCount);      // 커브당 (키 3 − 1) = 2
            Assert.AreEqual(14, m.Meta.TotalPointCount);       // 커브당 1 + 2×3 = 7
            Assert.IsTrue(m.Meta.AreBeziersRestricted);
        }
    }
}
```

- [ ] **Step 2: 구현**

`Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DCurveWriter.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using Live2D.Cubism.Framework.Json;
using UnityEngine;

namespace OpenMascotAI.Characters.AutoGen
{
    /// <summary>
    /// exp3/motion3 JSON 저작 도우미(순수). SDK DTO(CubismExp3Json/CubismMotion3Json)를 직접 만들어
    /// JsonUtility.ToJson으로 직렬화한다 — 소비자(LoadFrom)도 JsonUtility라 스키마가 어긋날 수 없다.
    /// </summary>
    public static class Live2DCurveWriter
    {
        public const float Fps = 30f;

        /// <summary>
        /// Default 중심 범위 비율 f(−1..+1) → 실제 파라미터 값. f=+1이면 Max, f=−1이면 Min, 0이면 Default.
        /// 진폭을 절대값이 아니라 모델 범위 비율로 정해 "안 보이는 모션"을 원천 차단한다(스펙 §5). 항상 클램프.
        /// </summary>
        public static float Level(Live2DParamDescriptor p, float f)
        {
            float v = f >= 0f ? p.Default + f * (p.Max - p.Default) : p.Default + f * (p.Default - p.Min);
            return Mathf.Clamp(v, p.Min, p.Max);
        }

        /// <summary>
        /// (시각, 값) 키 목록(오름차순, 2개 이상) → motion3 Segments 배열.
        /// Catmull-Rom 접선의 제한 베지어(식별자 1)로 만들고, 제어점 값도 [min,max]로 클램프한다 —
        /// 베지어는 제어점 볼록포 안에 있으므로 커브 전체가 범위를 벗어나지 않는다.
        /// </summary>
        public static float[] ToSegments(IReadOnlyList<Vector2> keys, float min, float max)
        {
            if (keys == null || keys.Count < 2) throw new ArgumentException("키가 2개 이상이어야 한다");
            var s = new List<float> { keys[0].x, Mathf.Clamp(keys[0].y, min, max) };
            for (int i = 1; i < keys.Count; i++)
            {
                var p0 = keys[Mathf.Max(0, i - 2)];
                var p1 = keys[i - 1];
                var p2 = keys[i];
                var p3 = keys[Mathf.Min(keys.Count - 1, i + 1)];
                float dt = p2.x - p1.x;
                if (dt <= 0f) throw new ArgumentException("키 시각은 오름차순이어야 한다");
                float m1 = (p2.y - p0.y) / Mathf.Max(1e-4f, p2.x - p0.x);
                float m2 = (p3.y - p1.y) / Mathf.Max(1e-4f, p3.x - p1.x);
                s.Add(1f);   // 베지어 세그먼트 식별자
                s.Add(p1.x + dt / 3f); s.Add(Mathf.Clamp(p1.y + m1 * dt / 3f, min, max));
                s.Add(p2.x - dt / 3f); s.Add(Mathf.Clamp(p2.y - m2 * dt / 3f, min, max));
                s.Add(p2.x); s.Add(Mathf.Clamp(p2.y, min, max));
            }
            return s.ToArray();
        }

        /// <summary>motion3.json 본문. 커브별 페이드는 미지정(-1) — Meta 페이드만 쓴다.</summary>
        public static string MotionJson(float duration, bool loop, float fade, IReadOnlyList<(string id, float[] segments)> curves)
        {
            int totalSegments = 0, totalPoints = 0;
            var arr = new CubismMotion3Json.SerializableCurve[curves.Count];
            for (int i = 0; i < curves.Count; i++)
            {
                var (id, seg) = curves[i];
                int segCount = (seg.Length - 2) / 7;   // 베지어만 쓰므로 세그먼트당 7값(식별자1 + 점3×2)
                totalSegments += segCount;
                totalPoints += 1 + segCount * 3;
                arr[i] = new CubismMotion3Json.SerializableCurve
                { Target = "Parameter", Id = id, Segments = seg, FadeInTime = -1f, FadeOutTime = -1f };
            }
            var m = new CubismMotion3Json
            {
                Version = 3,
                Meta = new CubismMotion3Json.SerializableMeta
                {
                    Duration = duration, Fps = Fps, Loop = loop, AreBeziersRestricted = true,
                    CurveCount = curves.Count, TotalSegmentCount = totalSegments, TotalPointCount = totalPoints,
                    UserDataCount = 0, TotalUserDataSize = 0, FadeInTime = fade, FadeOutTime = fade,
                },
                Curves = arr,
                UserData = new CubismMotion3Json.SerializableUserData[0],
            };
            return JsonUtility.ToJson(m);
        }

        /// <summary>exp3.json 본문 — 전부 Add 블렌드(값 = 목표 − Default 델타, 스펙 §5), 페이드 0.5초.</summary>
        public static string ExpressionJson(IReadOnlyList<(string id, float addValue)> parameters)
        {
            var e = new CubismExp3Json
            {
                Type = "Live2D Expression",
                FadeInTime = 0.5f,
                FadeOutTime = 0.5f,
                Parameters = parameters
                    .Select(p => new CubismExp3Json.SerializableExpressionParameter { Id = p.id, Value = p.addValue, Blend = "Add" })
                    .ToArray(),
            };
            return JsonUtility.ToJson(e);
        }
    }
}
```

주의: `SerializableMeta`/`SerializableCurve`/`SerializableUserData`의 정확한 필드·형(struct/class)은
`Assets/Live2D/Cubism/Framework/Json/CubismMotion3Json.cs`를 열어 확인하고 맞출 것(FadeInTime/FadeOutTime 필드는 Meta·Curve 양쪽에 실존 — LoadFrom이 -1로 초기화 후 덮어쓴다).

- [ ] **Step 3: 테스트 실행 → 통과 확인**

테스트 실행 명령. Expected: `failed=0 skipped=0`, total 325.

- [ ] **Step 4: 커밋**

```powershell
git -C "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI" add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/AutoGen OpenMascotAI_Client/Assets/Tests/EditMode/Characters/Live2DCurveWriterTests.cs*
git -C "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI" commit -m @'
feat(client): add Live2D exp3/motion3 curve writer with SDK DTO roundtrip

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
'@
```

---

### Task 4: Live2DMotionCatalog — 기본기 세트

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DMotionCatalog.cs`
- Test: `Assets/Tests/EditMode/Characters/Live2DMotionCatalogTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

```csharp
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Characters.AutoGen;
using OpenMascotAI.Characters.Motion;
using Live2D.Cubism.Framework.Json;

namespace OpenMascotAI.Characters.Tests
{
    public class Live2DMotionCatalogTests
    {
        static Live2DRoleMap FullMap()
            => Live2DParamResolver.Resolve(Live2DParamResolverTests.StandardSet(), new string[0], Live2DParamResolverTests.LookOwned);

        static Live2DAutoSetResult BuildAll()
            => Live2DMotionCatalog.Build(FullMap(), EmotionSlots.All, needIdle: true, needTouch: true);

        [Test]
        public void Build_FullModel_GeneratesWholeBasicSet()
        {
            var r = BuildAll();
            Assert.AreEqual(4, r.Expressions.Count);
            Assert.AreEqual(3, r.Idle.Count);
            Assert.AreEqual(2, r.Touch.Count);
            Assert.IsTrue(r.Expressions.All(x => x.fileName.StartsWith("oma_") && x.fileName.EndsWith(".exp3.json")));
            Assert.IsTrue(r.Idle.Concat(r.Touch).All(x => x.fileName.StartsWith("oma_") && x.fileName.EndsWith(".motion3.json")));
        }

        [Test]
        public void Expressions_RoundtripAndUseOnlyAllowedParams()
        {
            var map = FullMap();
            foreach (var (slot, fileName, json) in BuildAll().Expressions)
            {
                var e = CubismExp3Json.LoadFrom(json);
                Assert.NotNull(e, fileName);
                Assert.Greater(e.Parameters.Length, 0, fileName);
                foreach (var p in e.Parameters)
                {
                    Assert.AreEqual("Add", p.Blend, fileName);
                    // 시선 소유·깜빡임·립싱크 파라미터는 표정에 못 들어온다(스펙 §4)
                    Assert.IsFalse(Live2DParamResolverTests.LookOwned.Contains(p.Id), $"{fileName}: 시선 소유 {p.Id}");
                    Assert.AreNotEqual("ParamEyeLOpen", p.Id, fileName);
                    Assert.AreNotEqual("ParamMouthOpenY", p.Id, fileName);
                }
            }
        }

        [Test]
        public void Motions_RoundtripThroughMotionClipData()
        {
            foreach (var (fileName, json) in BuildAll().Idle.Concat(BuildAll().Touch))
            {
                var clip = MotionClipData.FromMotion3Json(json, fileName);
                Assert.NotNull(clip, fileName);
                Assert.Greater(clip.Length, 0f, fileName);
                Assert.Greater(clip.CurveCount, 0, fileName);
                Assert.IsTrue(clip.Kinds.All(k => k == MotionCurveKind.Parameter), fileName);
            }
        }

        [Test]
        public void IdleClips_LoopWithSeamlessEnds()
        {
            foreach (var (fileName, json) in BuildAll().Idle)
            {
                var clip = MotionClipData.FromMotion3Json(json, fileName);
                Assert.IsTrue(clip.Loop, fileName);
                for (int c = 0; c < clip.CurveCount; c++)
                    Assert.AreEqual(clip.Curves[c].Evaluate(0f), clip.Curves[c].Evaluate(clip.Length), 1e-3f,
                        $"{fileName} {clip.Ids[c]}: 루프 이음매가 어긋난다");
            }
        }

        [Test]
        public void TouchClips_DoNotLoop_AndReturnToStart()
        {
            foreach (var (fileName, json) in BuildAll().Touch)
            {
                var clip = MotionClipData.FromMotion3Json(json, fileName);
                Assert.IsFalse(clip.Loop, fileName);
                for (int c = 0; c < clip.CurveCount; c++)
                    Assert.AreEqual(clip.Curves[c].Evaluate(0f), clip.Curves[c].Evaluate(clip.Length), 1e-3f,
                        $"{fileName} {clip.Ids[c]}: 시작·끝이 다르면 재생 후 자세가 튄다");
            }
        }

        [Test]
        public void Motions_AllCurveValuesStayInParameterRange()
        {
            var map = FullMap();
            var byId = map.Roles.Values.ToDictionary(p => p.Id, p => p);
            foreach (var (fileName, json) in BuildAll().Idle.Concat(BuildAll().Touch))
            {
                var clip = MotionClipData.FromMotion3Json(json, fileName);
                for (int c = 0; c < clip.CurveCount; c++)
                {
                    var p = byId[clip.Ids[c]];   // 커브 ID는 반드시 해석된 파라미터 중 하나(아니면 여기서 KeyNotFound로 실패)
                    for (int i = 0; i <= 60; i++)
                    {
                        float v = clip.Curves[c].Evaluate(clip.Length * i / 60f);
                        Assert.That(v, Is.InRange(p.Min - 1e-3f, p.Max + 1e-3f), $"{fileName} {p.Id} t={clip.Length * i / 60f:0.00}: {v}");
                    }
                }
            }
        }

        [Test]
        public void IdleClips_KeepASurvivalChannel()
        {
            // 시선이 켜져 있어도 살아 보여야 한다 — 대기 클립마다 시선 비소유 커브가 1개 이상(스펙 §4).
            foreach (var (fileName, json) in BuildAll().Idle)
            {
                var clip = MotionClipData.FromMotion3Json(json, fileName);
                Assert.IsTrue(clip.Ids.Any(id => !Live2DParamResolverTests.LookOwned.Contains(id)),
                    fileName + ": 모든 커브가 시선 소유 — 시선이 켜지면 죽은 클립이 된다");
            }
        }

        [Test]
        public void Build_OnlyRequestedSlots()
        {
            var r = Live2DMotionCatalog.Build(FullMap(), new[] { EmotionSlots.Sad }, needIdle: false, needTouch: true);
            Assert.AreEqual(1, r.Expressions.Count);
            Assert.AreEqual(EmotionSlots.Sad, r.Expressions[0].slot);
            Assert.AreEqual(0, r.Idle.Count);
            Assert.AreEqual(2, r.Touch.Count);
        }

        [Test]
        public void Build_PoorModel_SkipsEmptyClipsWithNotes()
        {
            // 머리 기울임(HeadZ)만 있는 모델: 표정은 전부 건너뛰고, 모션은 HeadZ 커브가 있는 것만 생성된다.
            var ps = new List<Live2DParamDescriptor> { Live2DParamResolverTests.P("ParamAngleZ") };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            var r = Live2DMotionCatalog.Build(map, EmotionSlots.All, needIdle: true, needTouch: true);
            Assert.AreEqual(0, r.Expressions.Count);
            Assert.Greater(r.Notes.Count, 0);
            foreach (var (fileName, json) in r.Idle.Concat(r.Touch))
                Assert.Greater(MotionClipData.FromMotion3Json(json, fileName).CurveCount, 0, fileName);
        }

        [Test]
        public void Build_NothingResolved_EmptyResult()
        {
            var map = Live2DParamResolver.Resolve(new List<Live2DParamDescriptor>(), new string[0], new string[0]);
            var r = Live2DMotionCatalog.Build(map, EmotionSlots.All, needIdle: true, needTouch: true);
            Assert.IsTrue(r.IsEmpty);
            Assert.Greater(r.Notes.Count, 0);
        }

        [Test]
        public void Build_Deterministic()
        {
            var a = BuildAll(); var b = BuildAll();
            CollectionAssert.AreEqual(a.Expressions.Select(x => x.json).ToList(), b.Expressions.Select(x => x.json).ToList());
            CollectionAssert.AreEqual(a.Idle.Select(x => x.json).ToList(), b.Idle.Select(x => x.json).ToList());
            CollectionAssert.AreEqual(a.Touch.Select(x => x.json).ToList(), b.Touch.Select(x => x.json).ToList());
        }
    }
}
```

- [ ] **Step 2: 구현**

`Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DMotionCatalog.cs`:

```csharp
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OpenMascotAI.Characters.AutoGen
{
    /// <summary>생성 결과 — 파일명(확장자 포함)과 JSON 본문. 경로 결합·기록은 호출자 몫(순수 유지).</summary>
    public sealed class Live2DAutoSetResult
    {
        public readonly List<(string slot, string fileName, string json)> Expressions = new List<(string, string, string)>();
        public readonly List<(string fileName, string json)> Idle = new List<(string, string)>();
        public readonly List<(string fileName, string json)> Touch = new List<(string, string)>();
        /// <summary>건너뜀·요약 — 진단 카드에 그대로 붙인다.</summary>
        public readonly List<string> Notes = new List<string>();
        public bool IsEmpty => Expressions.Count == 0 && Idle.Count == 0 && Touch.Count == 0;
    }

    /// <summary>
    /// 기본기 세트 카탈로그(스펙 §5). 역할이 해석된 파라미터만 쓰고, 커브가 하나도 안 남는 클립은
    /// 생성하지 않는다. 난수·시각을 쓰지 않아 같은 입력이면 같은 출력(결정적).
    /// 키 값은 전부 범위 비율 f(−1..+1, Live2DCurveWriter.Level 규약)이고, 루프 클립은 시작=끝이다.
    /// VRMA 실측 교훈 적용: 진동은 극값 사이 영점 교차 키, 부위별 극값 시각 어긋냄, 반동은 0.25초 이상.
    /// </summary>
    public static class Live2DMotionCatalog
    {
        public const string FilePrefix = "oma_";

        static readonly (string slot, string fileName, (Live2DRole role, float f)[] parts)[] ExpressionRecipes =
        {
            (EmotionSlots.Happy, "oma_happy.exp3.json", new[]
            { (Live2DRole.EyeSmileL, 1f), (Live2DRole.EyeSmileR, 1f), (Live2DRole.MouthForm, 1f),
              (Live2DRole.Cheek, 1f), (Live2DRole.BrowLY, 0.3f), (Live2DRole.BrowRY, 0.3f) }),
            (EmotionSlots.Sad, "oma_sad.exp3.json", new[]
            { (Live2DRole.BrowLY, -0.7f), (Live2DRole.BrowRY, -0.7f), (Live2DRole.BrowLForm, -0.6f),
              (Live2DRole.BrowRForm, -0.6f), (Live2DRole.MouthForm, -1f) }),
            (EmotionSlots.Angry, "oma_angry.exp3.json", new[]
            { (Live2DRole.BrowLAngle, -0.8f), (Live2DRole.BrowRAngle, -0.8f), (Live2DRole.BrowLY, -0.4f),
              (Live2DRole.BrowRY, -0.4f), (Live2DRole.MouthForm, -0.7f) }),
            (EmotionSlots.Loading, "oma_loading.exp3.json", new[]
            { (Live2DRole.BrowLY, 0.5f), (Live2DRole.BrowRY, -0.2f), (Live2DRole.MouthForm, -0.2f) }),
        };

        public static Live2DAutoSetResult Build(Live2DRoleMap map, IReadOnlyCollection<string> emptyEmotionSlots,
            bool needIdle, bool needTouch)
        {
            var r = new Live2DAutoSetResult();

            foreach (var (slot, fileName, parts) in ExpressionRecipes)
            {
                if (!emptyEmotionSlots.Contains(slot)) continue;
                var ps = new List<(string, float)>();
                foreach (var (role, f) in parts)
                {
                    if (!map.Roles.TryGetValue(role, out var p) || map.ExpressionForbidden.Contains(role)) continue;
                    float add = Live2DCurveWriter.Level(p, f) - p.Default;   // Add 블렌드용 델타
                    if (Mathf.Abs(add) > 1e-4f) ps.Add((p.Id, add));
                }
                if (ps.Count == 0) { r.Notes.Add(slot + " 표정: 쓸 파라미터 없음 → 건너뜀"); continue; }
                r.Expressions.Add((slot, fileName, Live2DCurveWriter.ExpressionJson(ps)));
            }

            if (needIdle)
            {
                AddClip(r.Idle, r.Notes, "oma_idle_breath.motion3.json", 5.0f, true, 1.0f, BreathCurves(map));
                AddClip(r.Idle, r.Notes, "oma_idle_sway.motion3.json", 6.0f, true, 1.0f, SwayCurves(map));
                AddClip(r.Idle, r.Notes, "oma_idle_look.motion3.json", 5.5f, true, 1.0f, LookCurves(map));
            }
            if (needTouch)
            {
                AddClip(r.Touch, r.Notes, "oma_touch_startle.motion3.json", 1.6f, false, 0.3f, StartleCurves(map));
                AddClip(r.Touch, r.Notes, "oma_touch_happy.motion3.json", 1.8f, false, 0.3f, TouchHappyCurves(map));
            }
            return r;
        }

        static void AddClip(List<(string, string)> into, List<string> notes, string fileName,
            float duration, bool loop, float fade, List<(string id, float[] seg)> curves)
        {
            if (curves.Count == 0) { notes.Add(fileName + ": 쓸 파라미터 없음 → 건너뜀"); return; }
            into.Add((fileName, Live2DCurveWriter.MotionJson(duration, loop, fade, curves)));
        }

        /// <summary>역할이 있으면 키(t, f)를 실제 값 커브로 바꿔 담는다. 없으면 조용히 생략.</summary>
        static void Add(List<(string id, float[] seg)> curves, Live2DRoleMap map, Live2DRole role,
            params (float t, float f)[] keys)
        {
            if (!map.Roles.TryGetValue(role, out var p)) return;
            var pts = keys.Select(k => new Vector2(k.t, Live2DCurveWriter.Level(p, k.f))).ToList();
            curves.Add((p.Id, Live2DCurveWriter.ToSegments(pts, p.Min, p.Max)));
        }

        // ── 클립 정의 ──────────────────────────────────────────────────────

        /// <summary>호흡 대기 — Breath가 주역(전 범위), 몸·머리는 미세. 생존 채널: Breath·HeadZ.</summary>
        static List<(string id, float[] seg)> BreathCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.Breath, (0f, 0f), (1.2f, 1f), (2.5f, 0.1f), (3.7f, 0.95f), (5f, 0f));
            Add(c, m, Live2DRole.BodyX, (0f, 0f), (1.5f, 0.06f), (2.6f, 0f), (3.8f, -0.05f), (5f, 0f));
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (1f, 0.06f), (2.2f, -0.03f), (3.3f, 0.05f), (4.2f, -0.04f), (5f, 0f));
            return c;
        }

        /// <summary>좌우 스웨이 — 몸이 주역, 머리 X는 반대(카운터), 머리 Z는 다른 주기. 생존 채널: HeadZ.</summary>
        static List<(string id, float[] seg)> SwayCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyX, (0f, 0f), (1.3f, 0.35f), (3f, 0f), (4.4f, -0.32f), (6f, 0f));
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (1.5f, 0.18f), (3.1f, 0f), (4.6f, -0.16f), (6f, 0f));
            Add(c, m, Live2DRole.HeadX, (0f, 0f), (1.6f, -0.14f), (3.2f, 0f), (4.7f, 0.12f), (6f, 0f));
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (0.9f, 0.22f), (2.1f, 0f), (3.4f, -0.2f), (4.8f, 0.08f), (6f, 0f));
            return c;
        }

        /// <summary>둘러보기 — 눈이 먼저, 머리가 따라간다. 좌우 진폭을 어긋내 기계적 대칭을 피한다. 생존 채널: HeadZ.</summary>
        static List<(string id, float[] seg)> LookCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.EyeBallX, (0f, 0f), (0.7f, 0.55f), (1.9f, 0.5f), (2.6f, 0f), (3.4f, -0.45f), (4.4f, -0.4f), (5.5f, 0f));
            Add(c, m, Live2DRole.HeadX, (0f, 0f), (1f, 0.45f), (2f, 0.42f), (2.8f, 0f), (3.7f, -0.4f), (4.6f, -0.35f), (5.5f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (1.2f, -0.08f), (2.6f, 0f), (3.9f, 0.06f), (5.5f, 0f));
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (1.4f, 0.15f), (2.8f, 0f), (4.1f, -0.12f), (5.5f, 0f));
            return c;
        }

        /// <summary>움찔 — 0.28초 반동(스프링 안전 하한 0.25초 위) 후 오버슈트를 지나 진정.</summary>
        static List<(string id, float[] seg)> StartleCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.BodyX, (0f, 0f), (0.28f, -0.5f), (0.7f, -0.35f), (1.1f, 0.08f), (1.6f, 0f));
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.28f, 0.3f), (0.75f, 0.2f), (1.15f, -0.05f), (1.6f, 0f));
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (0.26f, -0.4f), (0.7f, -0.28f), (1.1f, 0.06f), (1.6f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.28f, 0.35f), (0.7f, 0.22f), (1.15f, -0.05f), (1.6f, 0f));
            return c;
        }

        /// <summary>기쁨 터치 — 끄덕 2박(사이 영점 교차 키) + 웃음이 잠깐 왔다 간다.</summary>
        static List<(string id, float[] seg)> TouchHappyCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.25f, -0.45f), (0.45f, 0f), (0.62f, 0.1f), (0.8f, 0f), (1f, -0.35f), (1.2f, 0f), (1.5f, 0.05f), (1.8f, 0f));
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (0.5f, 0.18f), (1.1f, 0.15f), (1.8f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.35f, 0.9f), (1.3f, 0.85f), (1.8f, 0f));
            Add(c, m, Live2DRole.EyeSmileL, (0f, 0f), (0.35f, 1f), (1.3f, 1f), (1.8f, 0f));
            Add(c, m, Live2DRole.EyeSmileR, (0f, 0f), (0.35f, 1f), (1.3f, 1f), (1.8f, 0f));
            Add(c, m, Live2DRole.Cheek, (0f, 0f), (0.4f, 0.8f), (1.3f, 0.8f), (1.8f, 0f));
            return c;
        }
    }
}
```

- [ ] **Step 3: 테스트 실행 → 통과 확인**

테스트 실행 명령. Expected: `failed=0 skipped=0`, total 336.

주의: `IdleClips_LoopWithSeamlessEnds`가 1e-3 오차로 실패하면 원인은 `MotionClipData`의
`ConvertCurveSegmentsToKeyframes` 변환 오차가 아니라 키 정의의 시작≠끝이다 — 카탈로그 키를 고치지
허용 오차를 늘리지 말 것.

- [ ] **Step 4: 커밋**

```powershell
git -C "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI" add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/AutoGen OpenMascotAI_Client/Assets/Tests/EditMode/Characters/Live2DMotionCatalogTests.cs*
git -C "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI" commit -m @'
feat(client): add Live2D basic motion/expression catalog (4 exp + 3 idle + 2 touch)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
'@
```

---

### Task 5: Live2DAutoSet — cdi3 파싱·매핑 연결·파일 기록

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DAutoSet.cs`
- Test: `Assets/Tests/EditMode/Characters/Live2DAutoSetTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

```csharp
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Characters.AutoGen;

namespace OpenMascotAI.Characters.Tests
{
    public class Live2DAutoSetTests
    {
        [Test]
        public void DisplayNamesFromJson_ParsesCdi3()
        {
            const string cdi3 = @"{""Version"":3,""Parameters"":[
                {""Id"":""Param1"",""GroupId"":"""",""Name"":""머리 좌우""},
                {""Id"":""Param2"",""GroupId"":"""",""Name"":""呼吸""}]}";
            var d = Live2DAutoSet.DisplayNamesFromJson(cdi3);
            Assert.AreEqual("머리 좌우", d["Param1"]);
            Assert.AreEqual("呼吸", d["Param2"]);
        }

        [Test]
        public void DisplayNamesFromJson_GarbageOrEmpty_ReturnsEmpty()
        {
            Assert.AreEqual(0, Live2DAutoSet.DisplayNamesFromJson(null).Count);
            Assert.AreEqual(0, Live2DAutoSet.DisplayNamesFromJson("").Count);
            Assert.AreEqual(0, Live2DAutoSet.DisplayNamesFromJson("not json at all").Count);
        }

        static Live2DAutoSetResult SampleResult()
        {
            var r = new Live2DAutoSetResult();
            r.Expressions.Add((EmotionSlots.Happy, "oma_happy.exp3.json", "{}"));
            r.Expressions.Add((EmotionSlots.Sad, "oma_sad.exp3.json", "{}"));
            r.Idle.Add(("oma_idle_breath.motion3.json", "{}"));
            r.Touch.Add(("oma_touch_startle.motion3.json", "{}"));
            return r;
        }

        [Test]
        public void Apply_FillsOnlyEmptySlots()
        {
            var m = new CharacterManifest();
            m.SetExpression(EmotionSlots.Happy, "artist/original.exp3.json");   // 원작자 자산 — 건드리면 안 된다
            m.idleMotions = new[] { "artist/idle.motion3.json" };
            var summary = Live2DAutoSet.Apply(m, SampleResult(), "");
            Assert.AreEqual("artist/original.exp3.json", m.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("oma_sad.exp3.json", m.ExpressionFor(EmotionSlots.Sad));
            CollectionAssert.AreEqual(new[] { "artist/idle.motion3.json" }, m.idleMotions);
            CollectionAssert.AreEqual(new[] { "oma_touch_startle.motion3.json" }, m.touchMotions);
            Assert.Greater(summary.Count, 0);
        }

        [Test]
        public void Apply_PrefixesModel3BaseDir()
        {
            var m = new CharacterManifest();
            Live2DAutoSet.Apply(m, SampleResult(), "live2d/");
            Assert.AreEqual("live2d/oma_happy.exp3.json", m.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("live2d/oma_idle_breath.motion3.json", m.idleMotions[0]);
        }

        [Test]
        public void WriteAll_WritesValidFiles_PrunesInvalid()
        {
            var dir = Path.Combine(Path.GetTempPath(), "oma_autoset_test_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                // 유효한 표정 1 + 무효(빈 JSON) 표정 1 + 유효 모션 1 + 무효 모션 1
                var valid = Live2DCurveWriter.ExpressionJson(new List<(string, float)> { ("ParamMouthForm", 1f) });
                var seg = Live2DCurveWriter.ToSegments(new List<UnityEngine.Vector2>
                    { new UnityEngine.Vector2(0f, 0f), new UnityEngine.Vector2(1f, 5f), new UnityEngine.Vector2(2f, 0f) }, -30f, 30f);
                var validMotion = Live2DCurveWriter.MotionJson(2f, true, 1f, new List<(string, float[])> { ("ParamAngleZ", seg) });

                var r = new Live2DAutoSetResult();
                r.Expressions.Add((EmotionSlots.Happy, "oma_happy.exp3.json", valid));
                r.Expressions.Add((EmotionSlots.Sad, "oma_sad.exp3.json", "{}"));
                r.Idle.Add(("oma_idle_breath.motion3.json", validMotion));
                r.Idle.Add(("oma_idle_sway.motion3.json", "broken"));

                Live2DAutoSet.WriteAll(dir, r);

                Assert.IsTrue(File.Exists(Path.Combine(dir, "oma_happy.exp3.json")));
                Assert.IsTrue(File.Exists(Path.Combine(dir, "oma_idle_breath.motion3.json")));
                Assert.IsFalse(File.Exists(Path.Combine(dir, "oma_sad.exp3.json")), "무효 표정이 기록됐다");
                Assert.IsFalse(File.Exists(Path.Combine(dir, "oma_idle_sway.motion3.json")), "무효 모션이 기록됐다");
                // 무효 항목은 결과에서도 빠져 매핑에 연결되지 않는다
                Assert.AreEqual(1, r.Expressions.Count);
                Assert.AreEqual(1, r.Idle.Count);
                Assert.AreEqual(2, r.Notes.Count);
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
```

- [ ] **Step 2: 구현**

`Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DAutoSet.cs`:

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Live2D.Cubism.Framework.Json;
using OpenMascotAI.Characters.Motion;

namespace OpenMascotAI.Characters.AutoGen
{
    /// <summary>생성 세트의 연결(순수)·기록(IO). 카탈로그와 UI 사이의 접착부.</summary>
    public static class Live2DAutoSet
    {
        /// <summary>cdi3.json 본문 → 파라미터 Id→표시 이름. 손상·비어 있음이면 빈 사전(휴리스틱 단계만 건너뛴다 — 스펙 §9).</summary>
        public static Dictionary<string, string> DisplayNamesFromJson(string cdi3Json)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrWhiteSpace(cdi3Json)) return d;
            CubismDisplayInfo3Json c;
            try { c = CubismDisplayInfo3Json.LoadFrom(cdi3Json); }
            catch (Exception) { return d; }
            if (c?.Parameters == null) return d;
            foreach (var p in c.Parameters)
                if (!string.IsNullOrEmpty(p.Id) && !d.ContainsKey(p.Id)) d[p.Id] = p.Name ?? "";
            return d;
        }

        /// <summary>
        /// 생성 결과를 매니페스트의 "빈 곳"에만 연결한다(스펙 §2 — 원작자 자산 우선).
        /// model3BaseDir는 캐릭터 루트 기준 model3 폴더("" 또는 "sub/") — CharacterAutoMapper.Build의 Rebase와 같은 규약.
        /// 반환: 진단용 연결 요약 줄들.
        /// </summary>
        public static List<string> Apply(CharacterManifest m, Live2DAutoSetResult r, string model3BaseDir)
        {
            var summary = new List<string>();
            foreach (var (slot, fileName, _) in r.Expressions)
                if (string.IsNullOrEmpty(m.ExpressionFor(slot)))
                {
                    m.SetExpression(slot, model3BaseDir + fileName);
                    summary.Add("표정 " + slot + " ← " + fileName);
                }
            if (m.idleMotions.Length == 0 && r.Idle.Count > 0)
            {
                m.idleMotions = r.Idle.Select(x => model3BaseDir + x.fileName).ToArray();
                summary.Add("대기 모션 " + r.Idle.Count + "개 연결");
            }
            if (m.touchMotions.Length == 0 && r.Touch.Count > 0)
            {
                m.touchMotions = r.Touch.Select(x => model3BaseDir + x.fileName).ToArray();
                summary.Add("터치 모션 " + r.Touch.Count + "개 연결");
            }
            return summary;
        }

        /// <summary>
        /// model3 폴더(절대경로)에 기록. 쓰기 전에 소비자 파서로 라운드트립 검증하고,
        /// 실패(검증·IO)한 항목은 결과에서 제거해 매핑에 연결되지 않게 한다(스펙 §9 방어선). 부분 성공 허용.
        /// </summary>
        public static void WriteAll(string model3DirAbs, Live2DAutoSetResult r)
        {
            for (int i = r.Expressions.Count - 1; i >= 0; i--)
            {
                var x = r.Expressions[i];
                if (!SelfCheckExpression(x.json)) { r.Notes.Add(x.fileName + ": 자체 검증 실패 → 기록 안 함"); r.Expressions.RemoveAt(i); continue; }
                if (!TryWrite(model3DirAbs, x.fileName, x.json, r.Notes)) r.Expressions.RemoveAt(i);
            }
            PruneAndWrite(r.Idle, model3DirAbs, r.Notes);
            PruneAndWrite(r.Touch, model3DirAbs, r.Notes);
        }

        static void PruneAndWrite(List<(string fileName, string json)> list, string dir, List<string> notes)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var x = list[i];
                if (!SelfCheckMotion(x.json, x.fileName)) { notes.Add(x.fileName + ": 자체 검증 실패 → 기록 안 함"); list.RemoveAt(i); continue; }
                if (!TryWrite(dir, x.fileName, x.json, notes)) list.RemoveAt(i);
            }
        }

        static bool SelfCheckExpression(string json)
        {
            var e = CubismExp3Json.LoadFrom(json);
            return e?.Parameters != null && e.Parameters.Length > 0;
        }

        static bool SelfCheckMotion(string json, string name)
        {
            var clip = MotionClipData.FromMotion3Json(json, name);
            return clip != null && clip.CurveCount > 0;
        }

        static bool TryWrite(string dir, string fileName, string json, List<string> notes)
        {
            try { File.WriteAllText(Path.Combine(dir, fileName), json); return true; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            { notes.Add(fileName + ": 쓰기 실패(" + e.GetType().Name + ") → 건너뜀"); return false; }
        }
    }
}
```

주의: `"{}"`는 `CubismExp3Json.LoadFrom`에서 null이 아니라 Parameters=null 객체가 되므로
`SelfCheckExpression`이 Parameters null/0 검사를 해야 무효로 걸러진다(테스트가 지킨다).

- [ ] **Step 3: 테스트 실행 → 통과 확인**

테스트 실행 명령. Expected: `failed=0 skipped=0`, total 341.

- [ ] **Step 4: 커밋**

```powershell
git -C "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI" add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/AutoGen OpenMascotAI_Client/Assets/Tests/EditMode/Characters/Live2DAutoSetTests.cs*
git -C "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI" commit -m @'
feat(client): add Live2D auto set apply/write with roundtrip self-check

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
'@
```

---

### Task 6: CharacterLoader.LookOwnedParameterIds 공개

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.cs` (AutoLook 표 바로 아래, line ~137)
- Test: `Assets/Tests/EditMode/Characters/Live2DAutoSetTests.cs`에 추가

- [ ] **Step 1: 실패하는 테스트 추가**

`Live2DAutoSetTests` 클래스 안에:

```csharp
        [Test]
        public void LookOwnedParameterIds_DefaultIsAutoLookSeven()
        {
            var ids = CharacterLoader.LookOwnedParameterIds(new CharacterManifest()).ToList();
            CollectionAssert.AreEquivalent(new[]
            { "ParamAngleX", "ParamAngleY", "ParamBodyAngleX", "ParamBodyAngleY", "ParamBodyAngleZ", "ParamEyeBallX", "ParamEyeBallY" }, ids);
        }

        [Test]
        public void LookOwnedParameterIds_ManifestOverrides()
        {
            var m = new CharacterManifest { hasLookParameters = true, lookParameters = new[] { new LookParameterSpec { id = "MyHead" } } };
            CollectionAssert.AreEqual(new[] { "MyHead" }, CharacterLoader.LookOwnedParameterIds(m).ToList());
        }
```

- [ ] **Step 2: 구현**

`CharacterLoader.cs`의 `AutoLook` 배열 선언(line 131~136) 바로 아래에 추가:

```csharp
        /// <summary>
        /// 시선 시스템이 소유한(매 프레임 Override로 덮어쓰는) 파라미터 ID들 — 자동 생성기가 표정에서
        /// 이 파라미터들을 피한다(스펙 2026-08-20 §4). 매니페스트 지정이 있으면 그 목록, 없으면 AutoLook 기본 7종.
        /// </summary>
        public static IEnumerable<string> LookOwnedParameterIds(CharacterManifest m)
            => (m != null && m.hasLookParameters)
                ? m.lookParameters.Select(s => s.id)
                : AutoLook.Select(a => a.id);
```

(`using System.Linq;`·`using System.Collections.Generic;`는 파일 상단에 이미 있는지 확인하고 없으면 추가.)

- [ ] **Step 3: 테스트 실행 → 통과 확인**

테스트 실행 명령. Expected: `failed=0 skipped=0`, total 343.

- [ ] **Step 4: 커밋**

```powershell
git -C "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI" add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterLoader.cs OpenMascotAI_Client/Assets/Tests/EditMode/Characters/Live2DAutoSetTests.cs
git -C "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI" commit -m @'
feat(client): expose look-owned parameter ids from CharacterLoader

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
'@
```

---

### Task 7: 매핑 창 "자동 생성" 버튼 — 컨트롤러 + 베이커

UI 배선은 EditMode 테스트가 닿지 않는다(씬·MonoBehaviour) — 로직은 전부 Task 1~6의 순수부에 있고,
여기는 접착 코드만이다. 컴파일 통과 + Task 8의 재베이크·수동 스모크로 검증한다.

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs`
- Modify: `Assets/Scripts/OpenMascotAI/Editor/CharacterUiBaker.cs:195` (Actions 버튼 행)

- [ ] **Step 1: 베이커에 버튼 추가**

`CharacterUiBaker.cs` line 195의 `NewButton("RescanButton", actions, "다시 스캔");` **앞**에 한 줄 추가
(childAlignment가 MiddleRight라 먼저 만든 버튼이 왼쪽에 온다):

```csharp
            NewButton("GenerateButton", actions, "자동 생성");
```

- [ ] **Step 2: 컨트롤러 배선**

`CharacterMappingController.cs` 수정 4곳:

(a) 필드 추가 — `_confirmCard` 선언(line 27) 근처에:

```csharp
        Button _generateBtn;
```

(b) 상수 추가 — `AutoMapDoneLabel`(line 35) 아래에:

```csharp
        /// <summary>자동 생성 직후 1회만 진단 맨 앞에 붙는 요약 — 다음 Populate에서 사라진다.</summary>
        const string AutoGenDoneLabel = "자동 생성 완료.";
```

(c) `Bind`의 `if (!_wired)` 블록 안, `Actions/RescanButton` 배선(line 63) 근처에:

```csharp
                _generateBtn = transform.Find("Actions/GenerateButton")?.GetComponent<Button>();
                if (_generateBtn != null) _generateBtn.onClick.AddListener(OnGenerate);
```

(d) `Populate()`의 `if (C == null || M == null) return;` 바로 아래에:

```csharp
            // 자동 생성은 Live2D 전용(스펙 §8) — VRM은 DefaultVrma 기본 세트가 이미 있다.
            if (_generateBtn != null) _generateBtn.interactable = M.Kind != CharacterKind.Vrm;
```

(e) `OnAutoMap()`(line 318~) 아래에 메서드 추가:

```csharp
        /// <summary>
        /// 자동 생성(스펙 2026-08-20) — 로드된 모델의 파라미터만으로 기본기 세트를 model3 옆에 합성하고
        /// 빈 슬롯에만 연결한다. oma_* 파일만 덮어쓰므로 원작자 자산은 건드리지 않는다(확인 카드 불필요).
        /// </summary>
        void OnGenerate()
        {
            if (C == null || M == null || M.Kind == CharacterKind.Vrm) return;
            if (C.Model == null) { CharacterAlert.Show("자동 생성", "모델이 로드되지 않았습니다."); return; }
            var info = Model3Reader.FromFile(Path.Combine(C.Entry.Dir, M.model3));
            if (info == null) { CharacterAlert.Show("자동 생성", "model3.json을 읽을 수 없습니다: " + M.model3); return; }

            var empty = EmotionSlots.All.Where(s => string.IsNullOrEmpty(M.ExpressionFor(s))).ToList();
            bool needIdle = M.idleMotions.Length == 0, needTouch = M.touchMotions.Length == 0;
            if (empty.Count == 0 && !needIdle && !needTouch)
            { CharacterAlert.Show("자동 생성", "빈 슬롯이 없습니다 — 생성할 것이 없습니다."); return; }

            // 경로 규약: 매니페스트 경로는 캐릭터 루트 기준 — model3 폴더 접두사(CharacterAutoMapper.Rebase와 동일)
            var m3 = CharacterPaths.NormalizeRelative(M.model3);
            var baseDir = m3.Contains("/") ? m3.Substring(0, m3.LastIndexOf('/') + 1) : "";
            var model3DirAbs = Path.GetDirectoryName(Path.Combine(C.Entry.Dir, m3.Replace('/', Path.DirectorySeparatorChar)));

            // cdi3 표시 이름 — 보조 힌트라 못 읽어도 표준 ID 단계는 그대로 간다(스펙 §9)
            var names = new Dictionary<string, string>();
            if (!string.IsNullOrEmpty(info.DisplayInfo))
            {
                try { names = OpenMascotAI.Characters.AutoGen.Live2DAutoSet.DisplayNamesFromJson(File.ReadAllText(Path.Combine(model3DirAbs, info.DisplayInfo))); }
                catch (System.Exception) { }
            }

            var descs = new List<OpenMascotAI.Characters.AutoGen.Live2DParamDescriptor>();
            foreach (var p in C.Model.Parameters)
                descs.Add(new OpenMascotAI.Characters.AutoGen.Live2DParamDescriptor
                { Id = p.Id, Min = p.MinimumValue, Max = p.MaximumValue, Default = p.DefaultValue, DisplayName = names.TryGetValue(p.Id, out var n) ? n : "" });

            var banned = info.EyeBlinkIds.Concat(info.LipSyncIds)
                .Concat(new[] { "ParamEyeLOpen", "ParamEyeROpen", "ParamMouthOpenY" })   // 그룹 미선언 모델 방어
                .Concat(M.hasHarmonicParameters ? M.harmonicParameters : new[] { "ParamBreath" });   // 하모닉 소유(스펙 §4)
            var map = OpenMascotAI.Characters.AutoGen.Live2DParamResolver.Resolve(descs, banned, CharacterLoader.LookOwnedParameterIds(M));

            var result = OpenMascotAI.Characters.AutoGen.Live2DMotionCatalog.Build(map, empty, needIdle, needTouch);
            bool nothingBuilt = result.IsEmpty;   // 기록 전에 잡는다 — WriteAll이 실패 항목을 지우면 원인을 구분할 수 없다
            int written = OpenMascotAI.Characters.AutoGen.Live2DAutoSet.WriteAll(model3DirAbs, result);
            if (written == 0)
            {
                CharacterAlert.Show("자동 생성", (nothingBuilt
                    ? "표준/cdi3 어느 쪽으로도 쓸 파라미터를 찾지 못했습니다."
                    : "생성물을 폴더에 기록하지 못했습니다(권한·잠금 확인).")
                    + "\n" + string.Join("\n", result.Notes));
                return;
            }

            var wired = OpenMascotAI.Characters.AutoGen.Live2DAutoSet.Apply(M, result, baseDir);
            SaveManifest();
            // 표정 재빌드 진단을 모션 재빌드가 지우지 않게 clearDiagnostics:false(OnAutoMap과 동일)
            CharacterLoader.RebuildExpressions(C);
            CharacterLoader.RebuildMotions(C, clearDiagnostics: false);
            Populate();
            if (_diag != null)
                _diag.text = AutoGenDoneLabel + " 표정 " + result.Expressions.Count + "·대기 " + result.Idle.Count + "·터치 " + result.Touch.Count
                    + (wired.Count > 0 ? "\n" + string.Join("\n", wired) : "")
                    + (result.Notes.Count > 0 ? "\n" + string.Join("\n", result.Notes) : "")
                    + "\n" + _diag.text;
        }
```

(`using OpenMascotAI.Characters.AutoGen;`을 추가하고 전체 이름을 줄여도 된다 — 단, 파일 상단
using에 이미 `OpenMascotAI.Characters`가 있으므로 충돌 없이 짧아진다면 그쪽을 택할 것.)

- [ ] **Step 3: 컴파일 확인을 겸해 테스트 실행**

테스트 실행 명령. Expected: `failed=0 skipped=0`, total 343 유지(새 테스트 없음 — 컴파일 오류만 잡는다).

- [ ] **Step 4: 커밋**

```powershell
git -C "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI" add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/CharacterUi/CharacterMappingController.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/CharacterUiBaker.cs
git -C "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI" commit -m @'
feat(client): wire auto-generate button into character mapping window

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
'@
```

---

### Task 8: 씬 재베이크 + 전체 검증

**Files:**
- Modify(재생성): 메인 씬(베이커가 연다·저장한다) — 수동 편집 금지, 베이커만 실행

- [ ] **Step 1: 재베이크(배치)**

```powershell
Start-Process -FilePath "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -ArgumentList @(
  '-batchmode','-quit','-projectPath','C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client',
  '-executeMethod','OpenMascotAI.EditorTools.CharacterUiBaker.Bake',
  '-logFile',"$env:TEMP\l2dgen-bake.log") -Wait -NoNewWindow
Select-String -Path "$env:TEMP\l2dgen-bake.log" -Pattern "Exception|error CS" | Select-Object -First 5
```

Expected: 예외 없음. 씬 파일에 GenerateButton이 생겼는지 확인:

```powershell
git -C "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI" diff --stat
Select-String -Path (git -C "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI" diff --name-only | Where-Object { $_ -like "*.unity" } | ForEach-Object { "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\$_" }) -Pattern "GenerateButton" -SimpleMatch | Select-Object -First 2
```

Expected: 씬 diff에 `GenerateButton` 존재. 베이커는 자체 다크 스킨 정합 패스를 갖고 있어(CharacterUiBaker.cs line 213 주석) 새 버튼 색은 자동으로 맞춰진다 — ControlSkinOriginals 수정 불필요.

- [ ] **Step 2: 전체 EditMode 스위트 실행**

테스트 실행 명령에서 `-testFilter`를
`'OpenMascotAI.Layout.Tests|OpenMascotAI.Settings.Tests|OpenMascotAI.Characters.Tests|OpenMascotAI.Audio.Tests|OpenMascotAI.Intro.Tests'`
로 바꿔 실행. Expected: `failed=0 skipped=0`, total = 기존 전체(개명 검증 기준 610) + 신규 32 = 642.
(기준 총계가 다르면 실측 총계를 기록하되 failed/skipped 0을 확인.)

- [ ] **Step 3: 커밋(씬 포함)**

```powershell
git -C "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI" add -A OpenMascotAI_Client/Assets
git -C "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI" status --short   # oma_* 등 의도치 않은 파일이 없는지 눈으로 확인
git -C "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI" commit -m @'
feat(client): bake auto-generate button into character mapping scene

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
'@
```

- [ ] **Step 4: 수동 스모크 목록을 사용자에게 전달(구현 종료 보고에 포함)**

1. 앱 실행 → Live2D 캐릭터 선택 → 매핑 창에 "자동 생성" 버튼 표시·활성
2. VRM 캐릭터로 전환 → 버튼 비활성
3. 표정/모션이 빈 Live2D 캐릭터에서 버튼 클릭 → model3 폴더에 `oma_*` 7파일 생성, 슬롯 자동 연결, 진단 요약 표시
4. 생성된 대기 모션 재생(스웨이·호흡이 보이는가, 시선 켠 채로도 갸웃·호흡이 남는가)
5. 터치 → `oma_touch_*` 재생, 감정 전환 → `oma_happy` 등 표정 적용
6. 버튼 재클릭 → "빈 슬롯이 없습니다" 알림(생성물이 이미 연결됨)
7. 원작자 자산이 일부 있는 모델에서 → 찬 슬롯 유지·빈 슬롯만 채워지는지
8. 표준 ID가 아닌 모델(있다면)에서 → 진단의 건너뜀 요약 확인

---

## 계획 자체 검토 기록

- 스펙 §4(소유권): Task 4 `Expressions_RoundtripAndUseOnlyAllowedParams`·`IdleClips_KeepASurvivalChannel`, Task 7 banned 목록이 구현.
- 스펙 §5(세트·진폭·클램프): Task 3 `Level`/`ToSegments` + Task 4 카탈로그·범위 테스트.
- 스펙 §6(해석 순서): Task 1·2. §7(구성): Task 1~6 파일 구조. §8(UI): Task 7·8. §9(오류): Task 5 WriteAll·Task 7 알림. §10(테스트): 각 태스크 매핑. §2 빈 슬롯 정책: Task 5 `Apply_FillsOnlyEmptySlots` + Task 7 empty 수집.
- 총 신규 테스트 32개(6+3+5+11+5+2), 최종 Characters 343 예상 — 실측이 다르면 숫자만 갱신하고 failed/skipped 0을 기준으로 삼을 것.
