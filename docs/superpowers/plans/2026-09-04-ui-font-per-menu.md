# 크롬 UI 폰트 메뉴별 재조정 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 작다고 지적된 13pt 묶음(설정 창·매핑 창·컨텍스트 메뉴·툴바)을 15pt로, 로그 창 채팅 행·가이드 문서의 리터럴(10~13)을 UiTheme 토큰(16/15/13)으로 올려 메뉴별 가독성을 맞춘다.

**Architecture:** `UiTheme`가 폰트 단일 출처다. `FontSmall`을 13→15로 올리고 메타 텍스트용 `FontCaption` 13을 신설한다. 런타임 생성 UI(ChatRowBuilder·GuideViewer·GuideDocument)의 리터럴은 토큰 참조로 바꾸고, 씬·프리팹에 구워진 `m_fontSize/m_fontSizeBase: 13`은 스크립트로 15로 일괄 치환한다. 씬·프리팹 폰트가 토큰 집합 밖으로 벗어나지 않게 EditMode 스캔 테스트를 추가한다.

**Tech Stack:** Unity 6000.3.5f2(C#, uGUI·TMP), NUnit EditMode(`OpenMascotAI.Layout.Tests`), Python 3(YAML 텍스트 치환). 스펙: `docs/superpowers/specs/2026-09-04-ui-font-per-menu-design.md`. 작업 디렉터리 `OpenMascotAI_Client/`.

---

## 검증 명령 (공통)

에디터가 프로젝트를 열고 있으면 배치 실행이 실패한다(CLAUDE.md 규칙 4). PowerShell 기준.

```powershell
# 배치 컴파일 — error CS 0 이어야 함
$LOG = "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client/Logs/font_compile.log"
& "C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client" -logFile $LOG; Select-String -Path $LOG -Pattern "error CS" | Select-Object -First 5

# EditMode 테스트 (-quit 금지). 기준선: 실패 1건(OrtUnityEnvTest.GetOrtLibPathExists, 서드파티)만 허용
$XML = "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client/Logs/font_tests.xml"
& "C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client" -runTests -testPlatform EditMode -testResults $XML -logFile "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client/Logs/font_tests.log"
Select-String -Path $XML -Pattern '<test-run ' | ForEach-Object { $_.Line -replace '.*(total="\d+").*(passed="\d+").*(failed="\d+").*','$1 $2 $3' }
Select-String -Path $XML -Pattern 'result="Failed"' | Select-String -Pattern 'test-case' | ForEach-Object { ($_.Line -replace '.*name="([^"]+)".*','$1') } | Select-Object -First 10
```

특정 테스트만 돌릴 때는 `-testFilter "OpenMascotAI.Layout.Tests.UiThemeTests"`를 `-runTests` 뒤에 붙인다.

## 파일 구조

| 파일 | 역할 | 작업 |
|---|---|---|
| `Assets/Scripts/OpenMascotAI/Layout/UiTheme.cs` | 폰트 토큰 단일 출처 | Modify |
| `Assets/Tests/EditMode/Layout/UiThemeTests.cs` | 토큰 위계 단언 | Modify |
| `Assets/Tests/EditMode/Layout/SceneFontScaleTests.cs` | 씬·프리팹 `m_fontSize`가 토큰 집합(+예외) 안에 있는지 스캔 | Create |
| `Assets/Scenes/MainScene.unity` | 구워진 13pt 124건 | 스크립트 치환 |
| `Assets/Prefabs/{Capture/CapturePrefab,SettingInput,UiObject/MotionRow,UiObject/PartGroupRow,UiObject/Silder}.prefab` | 구워진 13pt 7건 | 스크립트 치환 |
| `Assets/Scripts/OpenMascotAI/GUI/ChatRowBuilder.cs` | 로그 창 채팅 행(본문·이름·시각·이름 높이) | Modify |
| `Assets/Scripts/OpenMascotAI/GUI/GuideViewer.cs` | 가이드 본문 2곳·웹 링크 | Modify |
| `Assets/Scripts/OpenMascotAI/GUI/GuideDocument.cs` | 가이드 문단·이미지 캡션 | Modify |
| `Assets/Scripts/OpenMascotAI/Editor/CharacterUiBaker.Widgets.cs` | 버튼 폭 계산 글자당 13→15 | Modify |
| `docs/superpowers/specs/2026-09-04-ui-font-per-menu-design.md` | 결과·실측 항목 기록 | Modify |

ContextMenu·LogToolbarBaker·CharacterUiBaker 상수는 이미 `UiTheme.FontSmall`을 참조하므로 코드 변경 없이 15가 된다.

---

### Task 1: UiTheme 토큰 — FontSmall 15·FontCaption 13

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Layout/UiTheme.cs:31-36`
- Test: `Assets/Tests/EditMode/Layout/UiThemeTests.cs:40-50`

- [ ] **Step 1: 실패하는 테스트로 갱신**

`UiThemeTests.FontScale_IsStrictlyOrdered`를 아래로 교체한다.

```csharp
        [Test]
        public void FontScale_IsStrictlyOrdered()
        {
            // 크롬 UI 폰트 통일(2026-08-31, 2차) — 토큰 간 위계가 무너지면 다시 들쑥날쑥해진다.
            // 2026-09-04 메뉴별 재조정: FontCaption(메타) < FontSmall(조작) < FontMedium(읽기).
            Assert.That(UiTheme.FontCaption, Is.LessThan(UiTheme.FontSmall));
            Assert.That(UiTheme.FontSmall, Is.LessThan(UiTheme.FontMedium));
            Assert.That(UiTheme.FontMedium, Is.LessThan(UiTheme.FontBody));
            Assert.That(UiTheme.FontTitle, Is.EqualTo(UiTheme.FontBody), "타이틀바는 본문과 같은 크기(배경으로 구분)");
            Assert.That(UiTheme.FontBody, Is.LessThan(UiTheme.FontDialog));
            Assert.That(UiTheme.FontDialog, Is.LessThan(UiTheme.FontHeading));
            Assert.That(UiTheme.FontCaption, Is.GreaterThanOrEqualTo(12f), "메타 텍스트 최소 가독 크기");
            // FHD(1920×1080 기준 CanvasScaler)에서 13pt = 13px는 작다는 피드백(2026-09-04) — 조작 텍스트 하한 15.
            Assert.That(UiTheme.FontSmall, Is.GreaterThanOrEqualTo(15f), "조작 텍스트(버튼·헤더·내비) 하한");
            Assert.That(UiTheme.FontHeading, Is.LessThanOrEqualTo(24f), "크롬 상한");
        }
```

- [ ] **Step 2: 실패 확인**

Run(배치 컴파일 명령): `FontCaption` 미정의로 `error CS0117` 1건 이상이 나와야 한다.
Expected: `error CS0117: 'UiTheme' does not contain a definition for 'FontCaption'`

- [ ] **Step 3: UiTheme 구현**

`UiTheme.cs`의 타이포 블록(주석 포함 26~36행)을 아래로 교체한다.

```csharp
        // 타이포 — 크롬 UI 공통 스케일. 예외: 말풍선 응답 텍스트(talkingFontSize 사용자 설정
        // 8~72pt)·자막(SubTitle)·인트로 씬(전체 화면 자체 스케일)·TalkingPanel/TextInput 글리프.
        // 2차 조정(2026-08-31 실측 피드백): 팝업이 저밀도로 보여 다이얼로그 계열을 키우고
        // 타이틀바를 본문과 같은 18로 올려 돋보이게 했다. 드롭다운 캡션은 행 라벨과 같은 크기.
        // 3차 메뉴별 재조정(2026-09-04): FHD에서 13pt 묶음(카드 헤더·인라인 버튼·내비·컨텍스트 메뉴)이
        // 작다는 피드백 — FontSmall 13→15. 채팅 로그·가이드의 리터럴(10~13)도 토큰으로 편입
        // (본문 16 / 이름·시각·캡션 13 = FontCaption 신설). 역할: 16 "읽는 텍스트", 15 "조작 텍스트", 13 "메타".
        public const float FontHeading = 24f; // 다이얼로그·잠금 제목, 구역 제목, 대형 오버레이 글리프
        public const float FontDialog  = 20f; // 다이얼로그 본문·안내문
        public const float FontBody    = 18f; // 행 라벨·값·드롭다운 캡션/항목·본문 안내
        public const float FontTitle   = 18f; // 창 타이틀바·페이지 헤드
        public const float FontMedium  = 16f; // 입력칸·다이얼로그 버튼·채팅 말풍선 본문·밀집 리스트(MotionRow)·로그·보조 설명
        public const float FontSmall   = 15f; // 카드 헤더·인라인 버튼·힌트·내비 레일·닫기 X·컨텍스트 메뉴·툴바·가이드 본문/링크
        public const float FontCaption = 13f; // 보조 메타 — 채팅 이름·시각, 가이드 이미지 캡션
```

- [ ] **Step 4: 통과 확인**

Run: EditMode 명령 + `-testFilter "OpenMascotAI.Layout.Tests.UiThemeTests"`
Expected: `UiThemeTests` 전 항목 passed, failed="0".

- [ ] **Step 5: 커밋**

```powershell
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/UiTheme.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/UiThemeTests.cs
git commit -m "style(client): UiTheme FontSmall 13→15, FontCaption 13 신설 — 메뉴별 폰트 재조정 1/3 (토큰)"
```

---

### Task 2: 씬·프리팹 폰트 스캔 테스트 + 구워진 13 → 15 치환

**Files:**
- Create: `Assets/Tests/EditMode/Layout/SceneFontScaleTests.cs`
- Modify(스크립트 치환): `Assets/Scenes/MainScene.unity`, `Assets/Prefabs/Capture/CapturePrefab.prefab`, `Assets/Prefabs/SettingInput.prefab`, `Assets/Prefabs/UiObject/MotionRow.prefab`, `Assets/Prefabs/UiObject/PartGroupRow.prefab`, `Assets/Prefabs/UiObject/Silder.prefab`

- [ ] **Step 1: 스캔 테스트 작성**

`Assets/Tests/EditMode/Layout/SceneFontScaleTests.cs`:

```csharp
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>씬·프리팹에 구워진 TMP 폰트 크기가 UiTheme 토큰 집합(+문서화된 예외) 안에만 있는지.
    /// 리터럴이 한 번 섞이면 "옆 행과 같은 값"으로 번져 다시 들쑥날쑥해진다(2026-08-31·09-04 피드백).</summary>
    public class SceneFontScaleTests
    {
        static readonly Regex FontSizeLine = new(@"^\s*m_fontSize: ([0-9.]+)\s*$", RegexOptions.Multiline);

        /// <summary>토큰 밖 예외(스펙 "제외"): TextInput 입력창 32, TalkingPanel ResponseText 40(talkingFontSize가 런타임에 덮음).</summary>
        static readonly float[] DocumentedExceptions = { 32f, 40f };

        static IEnumerable<string> TargetFiles()
        {
            yield return Path.Combine(Application.dataPath, "Scenes", "MainScene.unity");
            var prefabs = Path.Combine(Application.dataPath, "Prefabs");
            foreach (var p in Directory.GetFiles(prefabs, "*.prefab", SearchOption.AllDirectories))
                yield return p;
        }

        [Test]
        public void MainSceneAndPrefabs_FontSizesAreThemeTokensOnly()
        {
            var allowed = new HashSet<float>
            {
                UiTheme.FontHeading, UiTheme.FontDialog, UiTheme.FontBody, UiTheme.FontTitle,
                UiTheme.FontMedium, UiTheme.FontSmall, UiTheme.FontCaption,
            };
            foreach (var e in DocumentedExceptions) allowed.Add(e);

            var offenders = new List<string>();
            foreach (var file in TargetFiles())
            {
                var text = File.ReadAllText(file);
                foreach (Match m in FontSizeLine.Matches(text))
                {
                    var size = float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                    if (!allowed.Contains(size))
                        offenders.Add($"{Path.GetFileName(file)}: {size}");
                }
            }
            var summary = offenders.GroupBy(o => o).Select(g => $"{g.Key} ×{g.Count()}").ToArray();
            Assert.That(offenders, Is.Empty, "토큰 밖 폰트 크기:\n" + string.Join("\n", summary));
        }

        [Test]
        public void MainScene_FontSizeBase_PairsWithFontSize()
        {
            // TMP는 m_fontSize/m_fontSizeBase를 쌍으로 직렬화한다 — 한쪽만 바꾸면 에디터가 되돌린다(2026-08-31 교훈).
            var text = File.ReadAllText(Path.Combine(Application.dataPath, "Scenes", "MainScene.unity"));
            var sizes = FontSizeLine.Matches(text).Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            var bases = Regex.Matches(text, @"^\s*m_fontSizeBase: ([0-9.]+)\s*$", RegexOptions.Multiline)
                .Cast<Match>().Select(m => m.Groups[1].Value).ToList();
            Assert.That(bases, Is.EqualTo(sizes), "m_fontSizeBase 열이 m_fontSize 열과 순서·값이 같아야 한다");
        }
    }
}
```

- [ ] **Step 2: 실패 확인**

Run: EditMode 명령 + `-testFilter "OpenMascotAI.Layout.Tests.SceneFontScaleTests"`
Expected: `MainSceneAndPrefabs_FontSizesAreThemeTokensOnly` FAIL, 메시지에 `MainScene.unity: 13 ×124`, `PartGroupRow.prefab: 13 ×3` 등. `MainScene_FontSizeBase_PairsWithFontSize`는 PASS(현재 쌍이 맞음).

- [ ] **Step 3: 치환 스크립트 실행**

스크래치패드에 `patch_font13.py`를 만들어 실행한다(줄 끝 보존을 위해 바이너리 모드).

```python
import re, pathlib
root = pathlib.Path(r"C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client\Assets")
targets = [root/"Scenes/MainScene.unity",
           root/"Prefabs/Capture/CapturePrefab.prefab", root/"Prefabs/SettingInput.prefab",
           root/"Prefabs/UiObject/MotionRow.prefab", root/"Prefabs/UiObject/PartGroupRow.prefab",
           root/"Prefabs/UiObject/Silder.prefab"]
pat = re.compile(rb"^(\s*m_fontSize(?:Base)?: )13(\r?\n)", re.M)
for f in targets:
    data = f.read_bytes()
    new, n = pat.subn(rb"\g<1>15\g<2>", data)
    f.write_bytes(new)
    print(f"{f.name}: {n}")
```

Run: `python <scratchpad>/patch_font13.py`
Expected 출력:
```
MainScene.unity: 248
CapturePrefab.prefab: 2
SettingInput.prefab: 2
MotionRow.prefab: 2
PartGroupRow.prefab: 6
Silder.prefab: 2
```
(m_fontSize + m_fontSizeBase 쌍이라 각 2배.)

- [ ] **Step 4: 분포 재집계**

```powershell
Select-String -Path OpenMascotAI_Client/Assets/Scenes/MainScene.unity -Pattern '^\s*m_fontSize: ([0-9.]+)' | ForEach-Object { $_.Matches[0].Groups[1].Value } | Group-Object | Sort-Object Name | ForEach-Object { "$($_.Name) x$($_.Count)" }
```
Expected: `15 x124`, `16 x25`, `18 x85`, `20 x3`, `24 x3`, `32 x1`, `40 x1`. 13은 0건.

- [ ] **Step 5: 통과 확인**

Run: EditMode 명령 + `-testFilter "OpenMascotAI.Layout.Tests.SceneFontScaleTests"`
Expected: 2건 모두 PASS.

- [ ] **Step 6: 커밋**

```powershell
git add OpenMascotAI_Client/Assets/Tests/EditMode/Layout/SceneFontScaleTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/SceneFontScaleTests.cs.meta OpenMascotAI_Client/Assets/Scenes/MainScene.unity OpenMascotAI_Client/Assets/Prefabs
git commit -m "style(client): 씬·프리팹 구워진 13pt 131건 → 15 + 씬/프리팹 폰트 토큰 스캔 테스트 — 메뉴별 폰트 재조정 2/3"
```

(`.meta`는 Task 1 Step 4의 EditMode 실행이 에디터를 열면서 생성된다. 없으면 배치 컴파일을 한 번 더 돌려 생성한 뒤 add.)

---

### Task 3: 런타임 리터럴 토큰화 (채팅 행·가이드·버튼 폭)

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/GUI/ChatRowBuilder.cs:87,110,124,156`
- Modify: `Assets/Scripts/OpenMascotAI/GUI/GuideViewer.cs:199,268,314`
- Modify: `Assets/Scripts/OpenMascotAI/GUI/GuideDocument.cs:189,315`
- Modify: `Assets/Scripts/OpenMascotAI/Editor/CharacterUiBaker.Widgets.cs:209`

이 파일들은 Assembly-CSharp(MonoBehaviour·에디터)라 EditMode 단위 테스트 대상이 아니다(CLAUDE.md 규칙 2). 검증은 배치 컴파일 + 리터럴 grep 0건 + Task 4 실측.

- [ ] **Step 1: ChatRowBuilder**

87행 `nameTxt.fontSize = 12f;` → `nameTxt.fontSize = UiTheme.FontCaption;`
110행 `tmp.fontSize = 13f;` → `tmp.fontSize = UiTheme.FontMedium; // 말풍선 본문 = "읽는 텍스트"(2026-09-04)`
124행 `timeTmp.fontSize = 10f;` → `timeTmp.fontSize = UiTheme.FontCaption;`
156행 `public const float NameHeight = 16f;` → `public const float NameHeight = 18f; // FontCaption 13pt 한 줄(약 17px) 수용`

- [ ] **Step 2: GuideViewer**

199행·314행 `body.fontSize = 12f;` → `body.fontSize = UiTheme.FontSmall;` (두 곳 모두)
268행 `webLabel.fontSize = 12f;` → `webLabel.fontSize = UiTheme.FontSmall;`

- [ ] **Step 3: GuideDocument**

189행 `cap.fontSize = 11f;` → `cap.fontSize = UiTheme.FontCaption;`
315행 `t.fontSize = 12f;` → `t.fontSize = UiTheme.FontSmall;`

- [ ] **Step 4: CharacterUiBaker.Widgets 버튼 폭**

209행:
```csharp
        /// <summary>라벨 길이 기반 버튼 폭(최소 72) — 손으로 적어 둔 폭이 글자보다 좁아 잘리던 걸 막는다. 글자당 폭 = ButtonFontSize(한글 전각 ≈ 1em).</summary>
        static float ButtonWidth(string label) => Mathf.Max(72f, (label?.Length ?? 0) * ButtonFontSize + 28f);
```

- [ ] **Step 5: 리터럴 잔존 확인**

```powershell
Select-String -Path OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/ChatRowBuilder.cs,OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/GuideViewer.cs,OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/GuideDocument.cs -Pattern 'fontSize = \d'
```
Expected: 출력 없음.

- [ ] **Step 6: 배치 컴파일**

Run: 배치 컴파일 명령
Expected: `error CS` 출력 없음.

- [ ] **Step 7: 커밋**

```powershell
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/ChatRowBuilder.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/GuideViewer.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/GuideDocument.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Editor/CharacterUiBaker.Widgets.cs
git commit -m "style(client): 채팅 로그 행 16/13·가이드 15/13을 UiTheme 토큰으로, 버튼 폭 글자당 15 — 메뉴별 폰트 재조정 3/3"
```

---

### Task 4: 전체 검증·빌드·스펙 갱신

**Files:**
- Modify: `docs/superpowers/specs/2026-09-04-ui-font-per-menu-design.md` (검증 절)

- [ ] **Step 1: EditMode 전체**

Run: EditMode 명령(필터 없음)
Expected: total = 기준선 1548 + 2(신규), failed="1"(`OrtUnityEnvTest.GetOrtLibPathExists`만).

- [ ] **Step 2: 배치 빌드**

```powershell
$LOG = "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client/Logs/font_build.log"
& "C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client" -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client/Build/FontCheck" -logFile $LOG; Select-String -Path $LOG -Pattern "Build succeeded|Build Finished|error CS|Error building" | Select-Object -First 5
```
Expected: 성공 문구, `error CS` 없음.

- [ ] **Step 3: 스펙 검증 절 갱신**

스펙 `## 검증` 아래에 실측 결과 자리를 채운다:

```markdown
## 결과 (2026-09-04)

- 커밋: 토큰(Task 1) · 씬/프리팹 치환 + 스캔 테스트(Task 2) · 런타임 토큰화(Task 3) — 해시는 git log.
- EditMode: <total>/<passed> (기준선 실패 1건 Ort 제외), 신규 `SceneFontScaleTests` 2건 PASS.
- 씬 분포: 15×124 / 16×25 / 18×85 / 20×3 / 24×3 (+예외 32·40). 13은 0건.
- 배치 빌드 OK.
- 실측(사용자): 설정 창 카드 헤더·초기화 버튼(말줄임 없음)·내비 레일, 로그 창 채팅 행·툴바,
  우클릭 컨텍스트 메뉴, 매핑 창 "캐릭터에서 고르기"(잘림 없음), 가이드 본문 — 확인 대기.
```
`<total>/<passed>`는 Step 1 실제 값으로 채운다.

- [ ] **Step 4: 커밋**

```powershell
git add docs/superpowers/specs/2026-09-04-ui-font-per-menu-design.md
git commit -m "docs(spec): 폰트 메뉴별 재조정 검증 결과 기록"
```

- [ ] **Step 5: 사용자 실측 안내**

실측 항목(스펙 검증 절)을 사용자에게 전달한다. 초기화 버튼(55px)·"캐릭터에서 고르기"(145px)가 잘리면 스펙 "레이아웃 영향 검토"의 대안(64px·offsetMax 밀기)을 적용한다.
