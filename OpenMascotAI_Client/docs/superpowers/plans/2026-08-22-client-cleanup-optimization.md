# 클라이언트 정리·최적화 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 스펙 `docs/superpowers/specs/2026-08-22-client-cleanup-optimization-design.md` 구현 — 죽은 코드·일회성 에디터 도구 제거, `Status/` 해체, 대형 파일 분할(순수 로직은 asmdef로 빼 테스트), 실측 기반 성능(유휴·캡처·기동/로드) 개선.

**Architecture:** Phase 1(동작 불변: 삭제 → 재배치 → 분할 → 빌드 스모크) → Phase 2(디버그 탭 "측정 모드"로 기준선 실측 → 항목별 개선 → 재측정). Unity MonoBehaviour 분할은 `partial class`(클래스명·GUID·직렬화 필드 불변), 순수 로직은 기존/신규 asmdef로 옮겨 EditMode 테스트. 검증은 배치 컴파일(error CS 0)·EditMode 테스트(기준선 849/850)·태스크별 PlayMode 수동 체크리스트.

**Tech Stack:** Unity 6000.3.5f2(C#, uGUI·TMP·Input System, Live2D Cubism, UniVRM, ONNX Runtime Unity), NUnit EditMode, PowerShell/Bash 배치 실행

---

## 공통 규칙 (모든 태스크)

- 작업 디렉터리: `OpenMascotAI_Client/` (리포 루트 `OpenMascotAI/`의 하위). 모든 경로는 이 디렉터리 기준. Unity 프로젝트 경로(Windows 표기) `C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client`.
- **Unity 실행 중 금지**: 배치 명령 전 `tasklist | findstr Unity.exe`로 에디터가 이 프로젝트를 열고 있지 않은지 확인(열려 있으면 배치가 "already open"으로 실패). 에디터가 떠 있으면 사용자에게 닫아 달라고 보고 후 대기.
- 배치 컴파일(아래 `COMPILE`):
  ```bash
  UNITY="/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe"; PROJ='C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client'; LOG="$(cygpath -w "$SCR")\\compile.log"
  "$UNITY" -batchmode -quit -projectPath "$PROJ" -logFile "$LOG"; echo "exit=$?"; grep -c "error CS" "$SCR/compile.log"
  ```
  Expected: `exit=0`, `error CS` 0. (`SCR`은 scratchpad 경로 변수.)
- EditMode 테스트(아래 `TESTS`):
  ```bash
  "$UNITY" -batchmode -projectPath "$PROJ" -runTests -testPlatform EditMode -testResults "$(cygpath -w "$SCR")\\tests.xml" -logFile "$(cygpath -w "$SCR")\\tests.log"
  python - "$SCR/tests.xml" <<'EOF'
  import sys,xml.etree.ElementTree as ET; from collections import Counter
  r=ET.parse(sys.argv[1]).getroot(); c=Counter(t.get('result') for t in r.iter('test-case')); print(c)
  for t in r.iter('test-case'):
      if t.get('result')=='Failed': print('FAIL', t.get('fullname'))
  EOF
  ```
  **기준선: 850건 중 849 Passed, Failed 1 = `Microsoft.ML.OnnxRuntime.Unity.Tests.OrtUnityEnvTest.GetOrtLibPathExists`(서드파티, 기존).** Phase 1은 이 수치 고정(테스트 파일 이동만 허용), Phase 2는 Passed 증가만. (exit code는 실패가 있으면 2 — 기준선 실패 1건 때문에 항상 2이므로 XML 집계로 판정.)
- 동작 불변(Phase 1): WS/HTTP 프로토콜·설정 키·씬/프리팹 직렬화 참조 불변. MonoBehaviour 분할 후 `git diff --stat Assets/Scenes Assets/Prefabs Assets/Resources` → 0 (씬/프리팹이 바뀌면 안 됨; 에디터를 열어 저장하지 않는 한 바뀌지 않는다).
- 새 파일은 `.meta`가 필요 — **배치 컴파일이 생성한다**(COMPILE 1회 후 `git add`에 .meta 포함). 이동은 `git mv` + 같은 이름의 `.meta`도 함께 `git mv`(GUID 보존 — 씬 참조 유지의 핵심).
- 건드리지 않는 것: `Packages/`, `CharacterPacks/`, `Builds/`, `Assets/StreamingAssets/`, `Assets/Live2D`, `Assets/TextMesh Pro`, `Assets/Fonts`, `Assets/Plugins`, 설정 키/`LegacyMigration`.
- `git add`는 명시 경로만(`OpenMascotAI_Client/` 내부). 커밋 관례 `refactor(client):`/`perf(client):`/`chore(client):`/`test(client):`/`docs(client):`, `main` 직접. 말미 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`.
- 새 C# 파일 헤더 관례(기존 파일 상단과 동일): 파일 첫 줄 `// Assets/Scripts/OpenMascotAI/<path>.cs` 형식의 경로 주석이 있으면 따르고, 없으면 `/// <summary>` 클래스 설명만. (정찰: 대부분 `namespace` + `/// <summary>`. 경로 주석 강제하지 않음.)
- PlayMode 수동 확인: 태스크에 "수동 확인" 항목이 있으면 Unity 에디터에서 Play → 항목 수행 → 콘솔 에러 0 확인. 서브에이전트가 에디터를 띄울 수 없으면 **체크리스트를 보고에 남기고 사용자 확인 대기 항목으로 표시**(커밋은 진행).

---

## 파일 구조 (완료 후, 변화분만)

```
Assets/Scripts/OpenMascotAI/
  Server/     ServerClient.cs(+ .Transport.cs .Protocol.cs .LogRpc.cs .Media.cs .Observe.cs)
              SettingController.cs(+ .Tabs.cs .Voice.cs .ServerTab.cs)
              ServerStatus.cs DownloadInfo.cs(DTO) LogData.cs            ← Status/
              Protocol/ OpenMascotAI.Server.Protocol.asmdef WsOpParser.cs ServerUrls.cs   (noEngine, 테스트)
  GUI/        UiRuntimeBootstrap.cs(+ .Windows.cs .Tabs.cs .Tray.cs .Utils.cs)
              LogController.cs(+ .Rows.cs .Feedback.cs) LockController.cs(+ .Panels.cs)
              LogID.cs UISettingEnums.cs                                   ← Status/
  Live2D/     ActionManager.cs                                              ← Status/
  Settings/   LockPasswordHasher.cs                                          (asmdef, 테스트)
  Characters/ CharacterLoader.cs(+ .Wire.cs .Assets.cs .Emotion.cs) LoadedCharacter.cs Live2DOwnedParameters.cs
  Editor/     CharacterUiBaker.cs(+ .Widgets.cs .Prefabs.cs .SelfCheck.cs)  [삭제: CharacterSceneMigrator LegacySkinBaker CharacterLoaderCompare]
  Diagnostics/ DebugTabModel.cs(+ PerfProbe 포맷) PerfProbe.cs(순수: 누적기)
  GUI/SettingsUi/DebugTabController.cs(측정 모드 UI) Editor/DebugTabBaker.cs(위젯)
Assets/Tests/EditMode/ Server/OpenMascotAI.Server.Protocol.Tests.asmdef + WsOpParserTests ServerUrlsTests
                       Settings/LockPasswordHasherTests.cs  Characters/Live2DOwnedParametersTests.cs  Diagnostics/PerfProbeTests.cs
CLAUDE.md (신설)  README.md(구조 절)
```

---

# Phase 0 — 기준선

### Task 0: 기준선 커밋·측정

**Files:** Commit `Assets/Scenes/MainScene.unity`, `README.md` (미커밋 About 링크·README 개편)

- [ ] **Step 1:** `git status --short -- .` → ` M Assets/Scenes/MainScene.unity`, ` M README.md` 두 개만(다른 게 있으면 보고).
- [ ] **Step 2:** 커밋
```bash
git add Assets/Scenes/MainScene.unity README.md
git commit -m "docs(client): README 전면 개편·About 탭 외부 라이브러리 링크 갱신 (정리 작업 전 기준선)

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```
- [ ] **Step 3:** `TESTS` → `Passed 849 / Failed 1(OrtUnityEnvTest)` 재확인(이미 2026-08-22 실측됨; 생략 가능). `COMPILE` → error CS 0.
- [ ] **Step 4:** 루트 생성물 정리(디스크만, gitignore): `rm -f ProjectLucia*.csproj ProjectLucia.sln ProjectLucia.sln.DotSettings* ProjectLucia_merged.sln replay_pid26960.log` — 커밋 없음, 보고만.

---

# Phase 1-A — 삭제

### Task 1: 일회성 에디터 도구 3종 + 미참조 타입 2종 삭제

**Files:**
- Delete: `Assets/Scripts/OpenMascotAI/Editor/CharacterSceneMigrator.cs(+.meta)`, `Editor/LegacySkinBaker.cs(+.meta)`, `Editor/CharacterLoaderCompare.cs(+.meta)`
- Modify: `Assets/Scripts/OpenMascotAI/Status/DownloadInfo.cs` (`GpuData` 클래스 제거), `Status/UISettingEnums.cs` (`Live2DEnums` 제거)

- [ ] **Step 1: 참조 0 재확인**
```bash
grep -rn "CharacterSceneMigrator\|LegacySkinBaker\|CharacterLoaderCompare" Assets --include=*.cs --include=*.asmdef | grep -v "^Assets/Scripts/OpenMascotAI/Editor/\(CharacterSceneMigrator\|LegacySkinBaker\|CharacterLoaderCompare\)"
grep -rn "\bGpuData\b\|\bLive2DEnums\b" Assets --include=*.cs --include=*.unity --include=*.prefab --include=*.asset | grep -v "Status/DownloadInfo.cs\|Status/UISettingEnums.cs"
```
Expected: 둘 다 없음. (있으면 보고 후 해당 항목 제외.)
- [ ] **Step 2:** `git rm -q` 3개 .cs + .meta. `DownloadInfo.cs`에서 `GpuData` 클래스 블록 삭제, `UISettingEnums.cs`에서 `Live2DEnums` 블록 삭제(정확한 블록은 파일을 열어 확인; 남는 타입·`using`은 그대로).
- [ ] **Step 3:** `COMPILE` error 0 → `TESTS` 849/1.
- [ ] **Step 4:** 문서: `docs/superpowers/plans/2026-08-15-live2d-character-swap-core.md`, `2026-08-20-openmascotai-rename.md`는 과거 기록이라 수정 안 함(스펙은 이번 spec이 삭제를 명시).
- [ ] **Step 5:** 커밋 `chore(client): 일회성 에디터 도구(CharacterSceneMigrator·LegacySkinBaker·CharacterLoaderCompare)와 미참조 타입(GpuData·Live2DEnums) 삭제`.

### Task 2: 미참조 스크립트 탐지·삭제 + Missing Script 스캔

**Files:** 탐지 결과에 따라 결정. Create(임시, scratchpad 아님 — 에디터 스크립트는 프로젝트 안에 있어야 실행됨): `Assets/Scripts/OpenMascotAI/Editor/SceneMissingScriptScan.cs` (실행 후 유지할지 결정: 유지 — 베이커 관례와 같은 `Tools/OpenMascotAI/Scan Missing Scripts` 메뉴, 재사용 가치 있음)

- [ ] **Step 1: 공개 타입 참조 교차 검사 스크립트** `<scratchpad>/find_dead_cs.py`:
```python
# 각 .cs의 최상위 타입명을 뽑아 (a) 다른 .cs에서 이름 참조, (b) .unity/.prefab/.asset에서 스크립트 GUID 참조 둘 다 0이면 후보
import os, re, sys
ROOT="Assets"; SRC=os.path.join(ROOT,"Scripts","OpenMascotAI")
typ=re.compile(r'^\s*(?:public|internal|sealed|static|abstract|partial|\s)*\s*(?:class|struct|enum|interface)\s+([A-Za-z_][A-Za-z0-9_]*)', re.M)
cs={}; 
for d,_,fs in os.walk(SRC):
    for f in fs:
        if f.endswith(".cs"):
            p=os.path.join(d,f); cs[p]=open(p,encoding="utf-8-sig").read()
guid={}
for p in cs:
    m=open(p+".meta",encoding="utf-8").read(); g=re.search(r"guid: ([0-9a-f]{32})",m); guid[p]=g.group(1) if g else None
assets=[]
for d,_,fs in os.walk(ROOT):
    for f in fs:
        if f.endswith((".unity",".prefab",".asset")): assets.append(open(os.path.join(d,f),encoding="utf-8",errors="ignore").read())
blob="\n".join(assets)
for p,src in cs.items():
    names=set(typ.findall(src))
    if not names: continue
    others="\n".join(s for q,s in cs.items() if q!=p)
    code_ref=any(re.search(rf"\b{n}\b",others) for n in names)
    asset_ref=guid[p] and (guid[p] in blob)
    if not code_ref and not asset_ref:
        print("CANDIDATE", p, sorted(names))
```
Run: `python <scratchpad>/find_dead_cs.py`. 각 CANDIDATE에 대해 수동 확인: 리플렉션/문자열 참조(`grep -rn "\"TypeName\""`), `[MenuItem]`(에디터 도구는 메뉴로 살아 있음 — 삭제 대상 아님), `[RuntimeInitializeOnLoadMethod]`, asmdef 테스트 참조. **확실한 것만** 삭제 목록에.
- [ ] **Step 2: Missing Script 스캔 에디터 스크립트**
```csharp
// Assets/Scripts/OpenMascotAI/Editor/SceneMissingScriptScan.cs
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OpenMascotAI.EditorTools
{
    /// <summary>씬·프리팹의 Missing Script를 찾아 로그로 보고한다(삭제는 -removeMissing 인자 또는 메뉴 2번째 항목).</summary>
    public static class SceneMissingScriptScan
    {
        [MenuItem("Tools/OpenMascotAI/Scan Missing Scripts")]
        public static void Scan() => Run(remove: false);

        [MenuItem("Tools/OpenMascotAI/Remove Missing Scripts (scenes+prefabs)")]
        public static void Remove() => Run(remove: true);

        static void Run(bool remove)
        {
            int found = 0;
            foreach (var scenePath in new[] { "Assets/Scenes/MainScene.unity", "Assets/Scenes/IntroScene.unity" }
                         .Where(p => System.IO.File.Exists(p)))
            {
                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                foreach (var go in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject))
                {
                    int n = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                    if (n == 0) continue;
                    found += n; Debug.Log($"[MissingScript] {scenePath} :: {GetPath(go)} x{n}");
                    if (remove) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
                }
                if (remove && found > 0) EditorSceneManager.SaveScene(scene);
            }
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs", "Assets/Resources" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var root = PrefabUtility.LoadPrefabContents(path);
                int before = found;
                foreach (var go in root.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject))
                {
                    int n = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
                    if (n == 0) continue;
                    found += n; Debug.Log($"[MissingScript] {path} :: {GetPath(go)} x{n}");
                    if (remove) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
                }
                if (remove && found > before) PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }
            Debug.Log($"[MissingScript] total={found} remove={remove}");
        }

        static string GetPath(GameObject go)
        {
            var s = go.name; var t = go.transform.parent;
            while (t != null) { s = t.name + "/" + s; t = t.parent; }
            return s;
        }
    }
}
```
(씬 파일명은 `ls Assets/Scenes`로 확인해 맞춘다.)
- [ ] **Step 3:** 배치 실행 스캔: `"$UNITY" -batchmode -quit -projectPath "$PROJ" -executeMethod OpenMascotAI.EditorTools.SceneMissingScriptScan.Scan -logFile "$(cygpath -w "$SCR")\\missing.log"` → `grep "\[MissingScript\]" "$SCR/missing.log"`. total>0이면 `…Scan.Remove`로 재실행 후 `git diff --stat Assets/Scenes Assets/Prefabs`로 변경 확인(Missing 제거 외 변경이 없는지 diff 내용 확인 — Unity가 포맷을 바꾸지 않았는지).
- [ ] **Step 4:** Step 1 삭제 목록 `git rm`(+.meta). `COMPILE` 0 → `TESTS` 849/1.
- [ ] **Step 5:** 커밋 `chore(client): 미참조 스크립트 삭제(<목록>) + Missing Script 스캔 도구·정리(<n>건)`. 후보가 0건이면 스캔 도구만 커밋.

---

# Phase 1-B — 재배치

### Task 3: `Status/` 해체

**Files:**
- Move(`git mv` .cs+.meta): `Status/ServerStatus.cs`→`Server/ServerStatus.cs`; `Status/DownloadInfo.cs`→`Server/DownloadInfo.cs`; `Status/ActionManager.cs`→`Live2D/ActionManager.cs`; `Status/UISettingEnums.cs`→`GUI/UISettingEnums.cs`; `Status/LogID.cs`→`GUI/LogID.cs`
- Create: `Server/LogData.cs` (LogID.cs 안의 `[Serializable] class LogData` 분리 — 새 파일이므로 새 GUID; `LogData`는 순수 데이터라 씬 참조 없음 — `grep -c "LogData" Assets/Scenes/*.unity` 0 확인)
- Modify: 위 파일들의 `namespace OpenMascotAI.Status` → 각 폴더 네임스페이스(`OpenMascotAI.Server`/`OpenMascotAI.Live2D`/`OpenMascotAI.GUI`); 참조 파일들의 `using OpenMascotAI.Status;` → 필요한 네임스페이스로(이미 같은 네임스페이스면 제거)

- [ ] **Step 1:** 이동(`git mv` 5쌍). `Status/` 폴더·`Status.meta` 삭제(`git rm Assets/Scripts/OpenMascotAI/Status.meta`).
- [ ] **Step 2:** 네임스페이스 치환: 각 이동 파일의 `namespace OpenMascotAI.Status` 줄을 새 네임스페이스로. `LogID.cs`에서 `LogData` 클래스(+ 그 위 주석)를 잘라 `Server/LogData.cs`(`namespace OpenMascotAI.Server`, `using System;`+`using UnityEngine;`(Serializable만 쓰면 `using System;`))로.
- [ ] **Step 3:** 참조 갱신 스크립트(정찰 기준 참조 파일: ActionManager 11개, LogID 5개, ServerStatus 4개, UISettingEnums 19개, DownloadInfo 2개):
```bash
grep -rl "OpenMascotAI.Status" Assets/Scripts Assets/Tests --include=*.cs
```
각 파일에서 `using OpenMascotAI.Status;` 제거 후 실제로 쓰는 타입에 맞게 `using OpenMascotAI.Server;` / `using OpenMascotAI.GUI;` / `using OpenMascotAI.Live2D;` 추가(이미 있으면 생략). 파일이 이미 그 네임스페이스 안이면 using 불필요. `Status.` 접두 한정 참조(`OpenMascotAI.Status.X`)도 grep해 치환.
- [ ] **Step 4:** `COMPILE` → error 0 (에러가 남으면 메시지의 타입명으로 using 보강). `TESTS` 849/1. `git diff --stat Assets/Scenes Assets/Prefabs` → 0(GUID 보존 확인).
- [ ] **Step 5:** 커밋 `git add -A Assets/Scripts/OpenMascotAI Assets/Tests` / `refactor(client): Status/ 해체 — ServerStatus·DownloadInfo·LogData→Server, ActionManager→Live2D, LogID·UISettingEnums→GUI (네임스페이스 = 폴더)`.

### Task 4: 클라이언트 CLAUDE.md 신설 + README 구조 절

**Files:** Create `CLAUDE.md`; Modify `README.md` 🗂 프로젝트 구조

- [ ] **Step 1:** `CLAUDE.md`(UTF-8, LF):
```
# OpenMascotAI_Client 작업 규칙

1. 네임스페이스 = 폴더. `Assets/Scripts/OpenMascotAI/<Folder>/` 안의 타입은 `OpenMascotAI.<Folder>` 네임스페이스를 쓴다(하위 폴더는 `.Sub`). `Status/` 같은 잡동사니 폴더를 다시 만들지 않는다.
2. asmdef 경계: Audio·Characters·Diagnostics·Intro·Layout·Notifications·Settings·Server.Protocol(순수 로직, EditMode 테스트 대상) / 나머지(GUI·Server·Windows·Capture·Live2D·AudioBridge)는 Assembly-CSharp(MonoBehaviour). 순수 로직(파서·계산·포맷)은 asmdef 쪽에 두고 테스트를 붙인다. 새 asmdef는 순환 위험을 확인한 뒤에만.
3. MonoBehaviour 분할은 `partial class`로 — 클래스명·스크립트 GUID(.meta)·직렬화 필드는 원 파일에 남긴다(씬/프리팹 참조 보존). 파일 이동은 .cs와 .meta를 함께 `git mv`.
4. 검증: 배치 컴파일 `error CS` 0 + EditMode 테스트(기준선 850건 중 849 통과; 실패 1건 `OrtUnityEnvTest.GetOrtLibPathExists`는 서드파티 기존) + 변경 범위의 PlayMode 수동 확인. 에디터가 프로젝트를 열고 있으면 배치 실행이 실패한다.
5. 성능 변경은 디버그 탭 측정 모드(유휴·캡처·기동)로 전후 수치를 남긴다.
```
- [ ] **Step 2:** README 🗂 절의 ` ├─ Settings, Status     설정 서비스 · 열거형/상수` → ` ├─ Settings             설정 서비스(asmdef) · 잠금 비밀번호 해시`; `Server` 줄에 `· 프로토콜 DTO/파서(Protocol/, asmdef)`; `GUI, Layout` 줄은 `GUI(MonoBehaviour)` / `Layout(순수 모델, asmdef)` 구분이 드러나게; `Audio, AudioBridge` 줄에 `(Audio=순수 VAD 파이프라인 asmdef · AudioBridge=마이크/디스패처 MonoBehaviour)`. (Protocol asmdef는 Task 7에서 생기므로 그때 줄을 추가해도 되지만 한 번에 적어도 무방 — 이 태스크 시점엔 "예정" 표기 없이 Task 7 후 커밋에 포함하는 쪽을 택한다: **이 태스크에서는 Status 줄·Audio 줄만 고치고, Server/Protocol 언급은 Task 7 커밋에서 추가**.)
- [ ] **Step 3:** 커밋 `docs(client): CLAUDE.md 신설(네임스페이스=폴더·asmdef 경계·partial 분할·검증 규칙), README 구조 절 갱신`.

---

# Phase 1-C — 대형 파일 분할

공통 절차(각 태스크): 원 파일을 `public partial class`로 바꾸고, 지정 region/메서드를 새 `*.Xxx.cs`로 **잘라내기**(본문·주석 그대로, `using`은 필요한 것만). 원 파일과 새 파일 모두 같은 `namespace`. 새 파일엔 `[SerializeField]`·`[RequireComponent]`·클래스 attribute를 두지 않는다. `COMPILE` 0 → `TESTS` 849/1 → 씬 diff 0 → 커밋.

### Task 5: `LockController` — 비밀번호 해시를 `Settings/LockPasswordHasher.cs`(asmdef, 테스트)로 + `.Panels.cs`

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Settings/LockPasswordHasher.cs`, `Assets/Tests/EditMode/Settings/LockPasswordHasherTests.cs`, `GUI/LockController.Panels.cs`
- Modify: `GUI/LockController.cs` (Security Helpers region 408–505 → 호출로 대체; Panel Control 139–204·UI Helpers 365–406 → Panels.cs)

- [ ] **Step 1: 실패하는 테스트** (`Assets/Tests/EditMode/Settings/LockPasswordHasherTests.cs`; asmdef `OpenMascotAI.Settings.Tests`가 이미 `OpenMascotAI.Settings` 참조)
```csharp
using NUnit.Framework;
using OpenMascotAI.Settings;

public class LockPasswordHasherTests
{
    [Test] public void GenerateSalt_ReturnsDistinctBase64()
    {
        var a = LockPasswordHasher.GenerateSalt(); var b = LockPasswordHasher.GenerateSalt();
        Assert.That(a, Is.Not.Empty); Assert.That(a, Is.Not.EqualTo(b));
        Assert.DoesNotThrow(() => System.Convert.FromBase64String(a));
    }
    [Test] public void ComputeHash_IsDeterministicPerSalt_AndSaltSensitive()
    {
        var salt = LockPasswordHasher.GenerateSalt();
        Assert.That(LockPasswordHasher.ComputeHash("3545", salt), Is.EqualTo(LockPasswordHasher.ComputeHash("3545", salt)));
        Assert.That(LockPasswordHasher.ComputeHash("3545", salt), Is.Not.EqualTo(LockPasswordHasher.ComputeHash("3545", LockPasswordHasher.GenerateSalt())));
    }
    [Test] public void Verify_MatchesOnlyCorrectPassword()
    {
        var salt = LockPasswordHasher.GenerateSalt(); var hash = LockPasswordHasher.ComputeHash("secret", salt);
        Assert.That(LockPasswordHasher.Verify("secret", salt, hash), Is.True);
        Assert.That(LockPasswordHasher.Verify("Secret", salt, hash), Is.False);
        Assert.That(LockPasswordHasher.Verify("", salt, hash), Is.False);
    }
    [Test] public void FixedTimeEquals_HandlesLengthMismatch()
    {
        Assert.That(LockPasswordHasher.FixedTimeEquals("abc", "abcd"), Is.False);
        Assert.That(LockPasswordHasher.FixedTimeEquals("abc", "abc"), Is.True);
    }
    [Test] public void DefaultPassword_IsLegacyValue() => Assert.That(LockPasswordHasher.DefaultPassword, Is.EqualTo("3545"));
}
```
- [ ] **Step 2:** `LockPasswordHasher.cs`: `LockController.cs` 408–505의 `GenerateSalt`/`ComputeHash`/`FixedTimeEquals`(+`DefaultPassword` 상수)를 **그대로** `public static class LockPasswordHasher`(namespace `OpenMascotAI.Settings`, `using System; using System.Security.Cryptography; using System.Text;`)로 옮기고 `Verify(password, salt, expectedHash) => FixedTimeEquals(ComputeHash(password, salt), expectedHash)` 추가. `EnsurePasswordInitialized`/`SavePassword`/`VerifyPassword`(SettingsService 의존)는 LockController에 남기되 내부 호출을 `LockPasswordHasher.*`로. 원본 메서드 본문이 테스트 가정과 다르면(예: salt 포맷) 테스트를 원본 동작에 맞춘다 — **동작 불변이 우선**.
- [ ] **Step 3:** `LockController.Panels.cs`에 Panel Control(139–204)·UI Helpers(365–406) 이동. `LockController.cs`를 `public partial class`로.
- [ ] **Step 4:** `COMPILE` 0 → `TESTS` → Passed **854**(849+5) / Failed 1. 씬 diff 0.
- [ ] **Step 5:** 커밋 `refactor(client): LockController 분할 — 비밀번호 해시를 Settings/LockPasswordHasher(asmdef, 테스트 5)로, 패널/UI 헬퍼를 partial로`.
- 수동 확인: 잠금 탭에서 잠금 → 비밀번호 입력 해제, 비밀번호 변경 탭 저장 → 재잠금 해제.

### Task 6: `LogController` 분할 (`.Rows.cs`, `.Feedback.cs`)

**Files:** Modify `GUI/LogController.cs` → partial; Create `GUI/LogController.Rows.cs`(CreatePrefabsRoutine/CreateSingleLogItem/ChatFont 293–390 + Profiles 188–231), `GUI/LogController.Feedback.cs`(Feedback/Delete 397–555)
- [ ] Step 1 잘라내기 → Step 2 `COMPILE`·`TESTS`(849/1)·씬 diff 0 → Step 3 커밋 `refactor(client): LogController partial 분할 — 행 생성/프로필·피드백/삭제`.
- 수동 확인: 로그창 열기·스크롤·우클릭 피드백·삭제 1회.

### Task 7: `ServerClient` 분할 + `Server/Protocol` asmdef(WsOpParser·ServerUrls, 테스트)

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Server/Protocol/OpenMascotAI.Server.Protocol.asmdef`, `Server/Protocol/WsOpParser.cs`, `Server/Protocol/ServerUrls.cs`, `Assets/Tests/EditMode/Server/OpenMascotAI.Server.Protocol.Tests.asmdef`, `Assets/Tests/EditMode/Server/WsOpParserTests.cs`, `Assets/Tests/EditMode/Server/ServerUrlsTests.cs`, `Server/ServerClient.Transport.cs`, `.Protocol.cs`, `.LogRpc.cs`, `.Media.cs`, `.Observe.cs`
- Modify: `Server/ServerClient.cs`

- [ ] **Step 1: asmdef 2개**
`Server/Protocol/OpenMascotAI.Server.Protocol.asmdef`:
```json
{ "name": "OpenMascotAI.Server.Protocol", "rootNamespace": "OpenMascotAI.Server.Protocol", "references": [], "includePlatforms": [], "excludePlatforms": [], "allowUnsafeCode": false, "overrideReferences": false, "precompiledReferences": [], "autoReferenced": true, "defineConstraints": [], "versionDefines": [], "noEngineReferences": true }
```
`Assets/Tests/EditMode/Server/OpenMascotAI.Server.Protocol.Tests.asmdef` (기존 `Settings/OpenMascotAI.Settings.Tests.asmdef`를 복사해 `name`/`references`만 변경):
```json
{ "name": "OpenMascotAI.Server.Protocol.Tests", "rootNamespace": "", "references": ["UnityEngine.TestRunner", "UnityEditor.TestRunner", "OpenMascotAI.Server.Protocol"], "includePlatforms": ["Editor"], "excludePlatforms": [], "allowUnsafeCode": false, "overrideReferences": true, "precompiledReferences": ["nunit.framework.dll"], "autoReferenced": false, "defineConstraints": ["UNITY_INCLUDE_TESTS"], "versionDefines": [], "noEngineReferences": false }
```
- [ ] **Step 2: 실패하는 테스트**
`WsOpParserTests.cs`:
```csharp
using NUnit.Framework;
using OpenMascotAI.Server.Protocol;
public class WsOpParserTests
{
    [Test] public void QuickOp_ReadsOpField() => Assert.That(WsOpParser.QuickOp("{\"op\":\"chat_result\",\"x\":1}"), Is.EqualTo("chat_result"));
    [Test] public void QuickOp_ReturnsEmptyWhenMissing() => Assert.That(WsOpParser.QuickOp("{\"x\":1}"), Is.EqualTo(""));
    [Test] public void QuickRequestId_ReadsTopLevelRequestId() => Assert.That(WsOpParser.QuickRequestId("{\"op\":\"log_query_result\",\"request_id\":\"r1\"}"), Is.EqualTo("r1"));
    [Test] public void QuickRequestId_EmptyWhenAbsent() => Assert.That(WsOpParser.QuickRequestId("{\"op\":\"pong\"}"), Is.EqualTo(""));
}
```
`ServerUrlsTests.cs`:
```csharp
using NUnit.Framework;
using OpenMascotAI.Server.Protocol;
public class ServerUrlsTests
{
    [Test] public void Build_FromIpPort_ProducesAllEndpoints()
    {
        var u = ServerUrls.Build("127.0.0.1", 3545, "cid");
        Assert.That(u.Ws, Is.EqualTo("ws://127.0.0.1:3545/ws?client_id=cid"));
        Assert.That(u.AudioBase, Is.EqualTo("http://127.0.0.1:3546/audio/"));
        Assert.That(u.Restart, Is.EqualTo("http://127.0.0.1:3545/restart"));
        Assert.That(u.Health, Is.EqualTo("http://127.0.0.1:3545/health"));
        Assert.That(u.UploadImage, Is.EqualTo("http://127.0.0.1:3545/upload/image"));
        Assert.That(u.Asr, Is.EqualTo("http://127.0.0.1:3545/asr"));
        Assert.That(u.AsrStatus, Is.EqualTo("http://127.0.0.1:3545/asr/status"));
    }
}
```
**주의**: 실제 URL 형식은 `ServerClient.BuildUrlsFromSettings`(L230–257)를 읽고 그대로 옮긴다 — 오디오가 `port+1`인지, 경로에 슬래시가 어디 붙는지 등을 테스트 기대값에 **원본대로** 반영한다(위 값은 정찰 기준 추정; 틀리면 테스트를 원본에 맞춘다).
- [ ] **Step 3: 구현** — `WsOpParser`(static `QuickOp`/`QuickRequestId` — ServerClient L1209~ 의 정규식 본문 그대로), `ServerUrls`(`readonly struct`/`sealed class`로 7개 필드 + `static Build(ip, port, clientId)` — `BuildUrlsFromSettings` 본문의 문자열 조립 그대로). `ServerClient.BuildUrlsFromSettings`는 `var u = ServerUrls.Build(...)` 후 기존 필드에 대입, `HandleIncoming`은 `WsOpParser.QuickOp(...)` 호출.
- [ ] **Step 4: partial 분할** — `.Transport.cs`(797–1087 + SendJson/IsOpen), `.Protocol.cs`(HandleIncoming/On*Result 1089–1207), `.LogRpc.cs`(584–741), `.Media.cs`(DownloadAndPlayAudio/WaitForAudioEnd/HandleResponseCompletion/CalculateReadingDuration/WaitForTextRead + ASR 530–582), `.Observe.cs`(259–416). 원 파일: 필드·Lifecycle·Initialization·Public API·Private Helpers·나머지 Utils(IsIntroScene/SetLive2DIdle/Set*Status/PostRestart).
- [ ] **Step 5:** `COMPILE` 0(asmdef 추가로 Assembly-CSharp이 `OpenMascotAI.Server.Protocol`을 자동 참조 — `autoReferenced:true`) → `TESTS` Passed **859**(854+5) / Failed 1. 씬 diff 0.
- [ ] **Step 6:** README Server 줄에 `· 프로토콜 DTO/파서(Protocol/, asmdef)` 추가. 커밋 `refactor(client): ServerClient partial 분할(Transport/Protocol/LogRpc/Media/Observe) + Server/Protocol asmdef(WsOpParser·ServerUrls, 테스트 5)`.
- 수동 확인: 서버 연결 → 채팅 1회(음성 재생) → 관찰 1틱 → 로그창 조회.

### Task 8: `SettingController` 분할 (`.Tabs.cs`, `.Voice.cs`, `.ServerTab.cs`)

**Files:** Modify `Server/SettingController.cs` → partial; Create 3개(정찰 줄 범위: Tabs 423–512+TabInteractable 543, Voice RealTalk 655+Pause/Resume/VoiceRecordChecking 576–613, ServerTab MySqlApplySettings/ServerSettingApply/ServerLlmSettingApply 693–726 + OnClickMyIP/CoFetchPublicIp 614–645 + SendMonitoringRequest/OnStopServerStatus 516/683)
- [ ] 잘라내기 → `COMPILE`·`TESTS`(859/1)·씬 diff 0 → 커밋 `refactor(client): SettingController partial 분할 — 탭 제어/음성/서버 탭`.
- 수동 확인: 설정창 열기 → 각 탭 전환 → 서버 탭 내 IP 확인 → 적용/취소.

### Task 9: `UiRuntimeBootstrap` 분할 (static partial)

**Files:** Modify `GUI/UiRuntimeBootstrap.cs` → `public static partial class`; Create `.Windows.cs`(AttachWindow/WireResizeGrip/WirePopupCloses/WireDialogClose/PreAttachCanvasGroup/GetOrAddCanvasGroup), `.Tabs.cs`(WireNavRail/InvokeTab/OpenTab/BuildGuideTab/WireResetTab/WireUpdateTab/WireDebugTab/WireLockTab/WirePasswordTab/WireCaptureToggle/WireBirthDate), `.Tray.cs`(InstallTray/QuitNow/NormalizeIconFadeValue), `.Utils.cs`(FindRect/FindByName/FindFontIn/PanelGo)
- [ ] 잘라내기(`Install`·`AlertIfBootLoadFails`·`ShowBootLoadFailedAlert`·`WireLogWindow`·`WireGuideButton`은 원 파일) → `COMPILE`·`TESTS`(859/1) → 커밋 `refactor(client): UiRuntimeBootstrap partial 분할 — Windows/Tabs/Tray/Utils`.
- 수동 확인: 앱 기동 → 트레이 메뉴 → 설정창 각 탭 → 로그창 → 가이드.

### Task 10: `CharacterLoader` 분할 + `Live2DOwnedParameters`(테스트)

**Files:** Create `Characters/LoadedCharacter.cs`(`LoaderContext`+`LoadedCharacter` 24–118), `Characters/Live2DOwnedParameters.cs`(`LookOwnedParameterIds`/`Mouth…`/`Blink…`/`Harmonic…`/`RuntimeOwnedParameterIds` — 정적 집합; CharacterLoader가 `Live2DOwnedParameters.X`로 참조하되 기존 공개 API 이름은 `CharacterLoader.X => Live2DOwnedParameters.X`로 **유지**), `CharacterLoader.Wire.cs`(332–467), `CharacterLoader.Assets.cs`(294–331), `CharacterLoader.Emotion.cs`(573–627), `Assets/Tests/EditMode/Characters/Live2DOwnedParametersTests.cs`
- [ ] **Step 1 테스트**:
```csharp
using NUnit.Framework;
using OpenMascotAI.Characters;
public class Live2DOwnedParametersTests
{
    [Test] public void RuntimeOwned_IsUnionOfGroups()
    {
        foreach (var id in Live2DOwnedParameters.LookOwnedParameterIds) Assert.That(Live2DOwnedParameters.RuntimeOwnedParameterIds, Does.Contain(id));
        foreach (var id in Live2DOwnedParameters.MouthOwnedParameterIds) Assert.That(Live2DOwnedParameters.RuntimeOwnedParameterIds, Does.Contain(id));
        foreach (var id in Live2DOwnedParameters.BlinkOwnedParameterIds) Assert.That(Live2DOwnedParameters.RuntimeOwnedParameterIds, Does.Contain(id));
        foreach (var id in Live2DOwnedParameters.HarmonicOwnedParameterIds) Assert.That(Live2DOwnedParameters.RuntimeOwnedParameterIds, Does.Contain(id));
    }
    [Test] public void Groups_AreDisjoint()
    {
        Assert.That(Live2DOwnedParameters.LookOwnedParameterIds, Is.Not.SupersetOf(Live2DOwnedParameters.MouthOwnedParameterIds));
        foreach (var id in Live2DOwnedParameters.MouthOwnedParameterIds) Assert.That(Live2DOwnedParameters.BlinkOwnedParameterIds, Does.Not.Contain(id));
    }
    [Test] public void CharacterLoader_Aliases_PointToSameSets()
        => Assert.That(CharacterLoader.RuntimeOwnedParameterIds, Is.SameAs(Live2DOwnedParameters.RuntimeOwnedParameterIds));
}
```
(실제 집합 정의를 읽고 `RuntimeOwned`가 합집합인지 확인 — 아니면 테스트를 실제 불변식에 맞춘다.)
- [ ] Step 2 구현·분할 → `COMPILE`·`TESTS` Passed **862**(859+3) → 커밋 `refactor(client): CharacterLoader 분할 — LoadedCharacter/Live2DOwnedParameters(테스트 3)/Wire/Assets/Emotion`.
- 수동 확인: Live2D 캐릭터 로드·교체(팩 2종), 표정/모션 재생, VRM 캐릭터 교체.

### Task 11: `CharacterUiBaker` 분할 (Editor)

**Files:** `Editor/CharacterUiBaker.cs` → partial + `.Widgets.cs`(444–766), `.Prefabs.cs`(613–696), `.SelfCheck.cs`(767–894)
- [ ] 잘라내기 → `COMPILE` 0 → 배치로 베이커 실행해 결과 무변경 확인: `"$UNITY" -batchmode -quit -projectPath "$PROJ" -executeMethod OpenMascotAI.EditorTools.CharacterUiBaker.Bake -logFile …` 후 `git status --short Assets/Scenes Assets/Prefabs` → 베이크가 멱등이면 변경 0(변경이 있으면 diff를 보고: 분할 전 커밋에서 같은 베이크를 돌려 동일 diff가 나는지 비교 — 베이커 자체의 비멱등성이면 정상). → 커밋 `refactor(client): CharacterUiBaker partial 분할 — Widgets/Prefabs/SelfCheck`.

### Task 12: Phase 1 릴리스 빌드 스모크

**Files:** 없음(검증). 에디터 GUI 빌드가 관례(BuildPipeline 스크립트 없음).
- [ ] **Step 1:** 빌드 스크립트가 없으므로 배치 빌드용 최소 에디터 메서드 추가(유지 가치 있음): `Editor/PlayerBuild.cs`
```csharp
using UnityEditor;
using UnityEngine;
namespace OpenMascotAI.EditorTools
{
    /// <summary>배치 빌드 진입점: -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 [-buildDir <dir>]</summary>
    public static class PlayerBuild
    {
        [MenuItem("Tools/OpenMascotAI/Build Player (Win64)")]
        public static void Win64()
        {
            string dir = "Builds"; var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-buildDir") dir = args[i + 1];
            var scenes = System.Array.ConvertAll(EditorBuildSettings.scenes, s => s.path);
            var r = BuildPipeline.BuildPlayer(scenes, System.IO.Path.Combine(dir, "OpenMascotAI.exe"), BuildTarget.StandaloneWindows64, BuildOptions.None);
            Debug.Log($"[PlayerBuild] {r.summary.result} errors={r.summary.totalErrors} size={r.summary.totalSize}");
            if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
```
- [ ] **Step 2:** `"$UNITY" -batchmode -quit -projectPath "$PROJ" -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir "<scratchpad>\\build-smoke" -logFile …` → `[PlayerBuild] Succeeded`. (IL2CPP 빌드는 10분+ 걸릴 수 있음 — timeout 넉넉히.) `Builds/`는 건드리지 않는다(scratchpad로 빌드).
- [ ] **Step 3:** 빌드 스모크(사용자 확인 항목으로 보고 가능): 서버 기동 상태에서 `build-smoke/OpenMascotAI.exe` 실행 → 인트로 통과 → 캐릭터 표시 → 채팅 1회 → 설정 저장 → 종료. 스트리핑 관련 예외(`Player.log`의 `MissingMethodException`/`TypeLoadException`) 0.
- [ ] **Step 4:** 커밋 `chore(client): 배치 빌드 진입점 PlayerBuild.Win64 추가` (스모크 결과는 보고).

---

# Phase 2 — 성능

### Task 13: 측정 인프라 — `PerfProbe`(순수, 테스트) + 디버그 탭 측정 모드

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/Diagnostics/PerfProbe.cs`, `Assets/Tests/EditMode/Diagnostics/PerfProbeTests.cs`
- Modify: `Diagnostics/DebugTabModel.cs`(포맷 함수), `GUI/SettingsUi/DebugTabController.cs`(측정 모드 시작/정지/복사), `Editor/DebugTabBaker.cs`(버튼·텍스트 위젯), `Windows/DesktopObserver.cs`(캡처 단계 타이밍을 `PerfProbe.Capture`에 보고), `Intro/IntroFlowController.cs`+`Characters/CharacterHost.cs`+`Characters/CharacterLoader.cs`(기동·로드 단계 타임스탬프 보고)

- [ ] **Step 1: 실패하는 테스트**
```csharp
using NUnit.Framework;
using OpenMascotAI.Diagnostics;
public class PerfProbeTests
{
    [Test] public void IdleWindow_AveragesFrameAndAlloc()
    {
        var w = new PerfProbe.IdleWindow();
        w.AddFrame(frameMs: 10, allocBytes: 0); w.AddFrame(20, 1024); w.AddFrame(30, 0);
        Assert.That(w.Frames, Is.EqualTo(3)); Assert.That(w.AvgFrameMs, Is.EqualTo(20).Within(0.001));
        Assert.That(w.MaxFrameMs, Is.EqualTo(30)); Assert.That(w.AllocBytesPerFrame, Is.EqualTo(1024.0/3).Within(0.001));
        Assert.That(w.FramesWithAlloc, Is.EqualTo(1));
    }
    [Test] public void CpuPercent_FromProcessorTimeDelta()
        => Assert.That(PerfProbe.CpuPercent(cpuMsDelta: 500, wallMsDelta: 1000, processorCount: 8), Is.EqualTo(6.25).Within(0.001));
    [Test] public void Stages_RecordOrderedDurations()
    {
        var s = new PerfProbe.StageTimeline("startup"); s.Mark("intro", 100); s.Mark("health", 350); s.Mark("main", 900);
        Assert.That(s.Render(), Is.EqualTo("startup: intro +100ms | health +250ms | main +550ms | total 900ms"));
    }
    [Test] public void CaptureSample_RendersStages()
    {
        var c = new PerfProbe.CaptureSample { GrabMs = 12.5, ConvertMs = 3.2, EncodeMs = 4.1, UploadMs = 30, MainThreadMs = 7.3, Bytes = 12345, AllocBytes = 16777216 };
        Assert.That(PerfProbe.RenderCapture(c), Is.EqualTo("capture: grab 12.5ms · convert 3.2ms · encode 4.1ms · upload 30.0ms · main-thread 7.3ms · jpeg 12.1KB · alloc 16.0MB"));
    }
}
```
- [ ] **Step 2: `PerfProbe.cs`**(namespace `OpenMascotAI.Diagnostics`, 엔진 비의존)
```csharp
using System;
using System.Collections.Generic;
using System.Text;

namespace OpenMascotAI.Diagnostics
{
    /// <summary>성능 측정 누적기 — 디버그 탭 측정 모드가 채우고 렌더한다. 엔진 비의존(EditMode 테스트).</summary>
    public static class PerfProbe
    {
        public sealed class IdleWindow
        {
            public int Frames { get; private set; }
            public double SumFrameMs { get; private set; }
            public double MaxFrameMs { get; private set; }
            public long SumAllocBytes { get; private set; }
            public int FramesWithAlloc { get; private set; }
            public double AvgFrameMs => Frames == 0 ? 0 : SumFrameMs / Frames;
            public double AllocBytesPerFrame => Frames == 0 ? 0 : (double)SumAllocBytes / Frames;
            public void AddFrame(double frameMs, long allocBytes)
            { Frames++; SumFrameMs += frameMs; if (frameMs > MaxFrameMs) MaxFrameMs = frameMs; if (allocBytes > 0) { SumAllocBytes += allocBytes; FramesWithAlloc++; } }
            public void Reset() { Frames = 0; SumFrameMs = 0; MaxFrameMs = 0; SumAllocBytes = 0; FramesWithAlloc = 0; }
        }

        public static double CpuPercent(double cpuMsDelta, double wallMsDelta, int processorCount)
            => wallMsDelta <= 0 || processorCount <= 0 ? 0 : 100.0 * cpuMsDelta / (wallMsDelta * processorCount);

        public sealed class StageTimeline
        {
            readonly string _name; readonly List<(string label, double atMs)> _marks = new();
            public StageTimeline(string name) { _name = name; }
            public void Mark(string label, double atMs) => _marks.Add((label, atMs));
            public string Render()
            {
                var sb = new StringBuilder(_name).Append(": "); double prev = 0;
                for (int i = 0; i < _marks.Count; i++)
                { if (i > 0) sb.Append(" | "); sb.Append(_marks[i].label).Append(" +").Append((_marks[i].atMs - prev).ToString("0")).Append("ms"); prev = _marks[i].atMs; }
                sb.Append(" | total ").Append(prev.ToString("0")).Append("ms");
                return sb.ToString();
            }
        }

        public sealed class CaptureSample
        { public double GrabMs, ConvertMs, EncodeMs, UploadMs, MainThreadMs; public long Bytes, AllocBytes; }

        public static string RenderCapture(CaptureSample c)
            => $"capture: grab {c.GrabMs:0.0}ms · convert {c.ConvertMs:0.0}ms · encode {c.EncodeMs:0.0}ms · upload {c.UploadMs:0.0}ms · main-thread {c.MainThreadMs:0.0}ms · jpeg {c.Bytes / 1024.0:0.0}KB · alloc {c.AllocBytes / 1048576.0:0.0}MB";

        public static string RenderIdle(IdleWindow w, double cpuPercent, double seconds)
            => $"idle {seconds:0}s: cpu {cpuPercent:0.0}% · frame avg {w.AvgFrameMs:0.00}ms max {w.MaxFrameMs:0.0}ms · alloc {w.AllocBytesPerFrame:0}B/frame ({w.FramesWithAlloc}/{w.Frames} frames)";

        // 런타임이 채우는 공유 슬롯 (DesktopObserver·IntroFlow·CharacterHost가 쓴다)
        public static readonly StageTimeline Startup = new("startup");
        public static StageTimeline LastCharacterLoad;
        public static CaptureSample LastCapture;
        public static event Action<string> Logged;
        public static void Log(string line) => Logged?.Invoke(line);
    }
}
```
- [ ] **Step 3: 디버그 탭 측정 모드** — `DebugTabController`에 버튼 2개(`측정 시작/정지`, `측정 결과 복사`) + 텍스트 1개. 시작 시 코루틴: 매 프레임 `IdleWindow.AddFrame(Time.unscaledDeltaTime*1000, allocDelta)`(`allocDelta = System.GC.GetAllocatedBytesForCurrentThread()` 델타 — IL2CPP에서 지원되지 않으면 `Profiler.GetMonoUsedSizeLong()` 증가분의 양수만 근사), 1초마다 `Process.GetCurrentProcess().TotalProcessorTime` 델타로 CPU %, 60초 후 자동 정지. 결과: `PerfProbe.RenderIdle(...)` + `PerfProbe.Startup.Render()` + `LastCharacterLoad?.Render()` + `LastCapture` 렌더 + 관찰 on/off 상태를 `DebugLog.Verbose`로 남기고 텍스트에 표시; 복사 버튼은 그 블록을 `GUIUtility.systemCopyBuffer`로. `DebugTabBaker`에 위젯 추가(기존 `_copy` 버튼 행과 같은 스타일, `Bind()` 결손 검사에 추가). `Tools/OpenMascotAI/Bake Debug Tab`을 배치로 실행해 씬에 굽는다(씬 diff는 이 태스크에서 의도된 변경).
- [ ] **Step 4: 계측 삽입** — `IntroFlowController.Run()` 각 단계 전환에 `PerfProbe.Startup.Mark("<step>", Time.realtimeSinceStartup*1000)`; `CharacterHost.Initialize`/`SwitchTo*` 시작·끝에 `PerfProbe.LastCharacterLoad = new StageTimeline($"load {id}")` + 단계 Mark(manifest/moc/textures/motions/wire 등 CharacterLoader.LoadSteps의 경계에서 — 정적 `PerfProbe.LastCharacterLoad?.Mark`); `DesktopObserver.CaptureAndSend` 경로에 Stopwatch로 grab/convert/encode/main-thread, `ServerClient.ProcessObserveRoutine` 업로드 시간 → `PerfProbe.LastCapture` 갱신 + `PerfProbe.Log(RenderCapture)`.
- [ ] **Step 5:** `COMPILE`·`TESTS` Passed **866**(862+4). 커밋 `perf(client): 측정 인프라 — PerfProbe(순수, 테스트 4)·디버그 탭 측정 모드(유휴 60s CPU/프레임/GC, 기동·캐릭터 로드 단계, 캡처 1회 분해)`.

### Task 14: 기준선 실측 (빌드)

- [ ] Task 12의 `PlayerBuild.Win64`로 scratchpad 빌드 → 실행 → 디버그 탭 측정 모드로 (a) 유휴 60s(관찰 off), (b) 유휴 60s(관찰 on, 주기 기본 5s), (c) 캡처 1회 분해 3샘플, (d) 기동 타임라인, (e) 캐릭터 로드(Live2D 기본 팩, VRM 팩 각 1회) 수치를 복사 → `docs/superpowers/specs/2026-08-22-client-cleanup-optimization-design.md`에 "기준선 실측" 절로 기록. 이 태스크는 사용자 PC에서 GUI 조작이 필요하므로 **사용자 협조 항목**(서브에이전트는 빌드 생성·체크리스트까지; 수치 입력은 사용자 또는 에디터 PlayMode에서 대행 — PlayMode 수치는 "에디터" 표기).
- [ ] 커밋 `docs(client): 성능 기준선 실측(유휴·캡처·기동·로드)`.

### Task 15: 유휴 비용 개선

**Files:** `GUI/SatelliteLayoutEngine.cs`, `Server/SettingController.cs`(Update 제거), `GUI/InputHandler.cs`(LateUpdate IME 대입 조건화), `AudioBridge/MicrophoneRecord.cs`(float[] 재사용), `GUI/ClickThroughController.cs`(마우스 이동 없으면 스킵), `GUI/SettingsUi/GraphicsApplier.cs`+`SettingsBindingInstaller.cs`(부팅 시 저장된 그래픽 설정 복원), 해당 EditMode 테스트(Layout asmdef에 `SatelliteLayoutEngine` 순수 부분이 있으면)

- [ ] **15-1 `SatelliteLayoutEngine.LateUpdate` dirty 플래그**: 입력(바운즈 `ScreenRect`, 활성 아이콘 집합, 화면 크기, 캐릭터 스케일)을 필드에 캐시하고 **변했을 때만** `BoundsProvider.Recalculate()`→Solve→Apply. `BoundsProvider.Recalculate()` 자체는 Renderer 순회라 비싸므로 "캐릭터 transform/scale 변경 이벤트 또는 0.1s 타이머"로 재계산. 관련 순수 로직(`SatelliteLayoutSolver`)은 Layout asmdef에 있으므로 "같은 입력 → 같은 출력" 테스트 1개 추가(입력 구조체 동등 비교 헬퍼 `LayoutInput.Equals`).
- [ ] **15-2 `SettingController.Update`** — `_panelManager?.DataDownLoadLock(true)` 매 프레임 호출 제거. 의도 조사: `DataDownLoadLock`의 구현과 호출처(`grep -rn "DataDownLoadLock" Assets/Scripts`)를 읽어, 다운로드 중 UI 잠금이 목적이면 다운로드 시작/종료 이벤트에서 1회 호출로 바꾼다. 동작이 바뀔 수 있으니 **수동 확인 항목**: 모델 다운로드 중 설정창 잠금 유지.
- [ ] **15-3 `InputHandler.LateUpdate`** — `Input.imeCompositionMode`를 마지막 값과 다를 때만 대입.
- [ ] **15-4 `MicrophoneRecord.Update`** — `new float[newSamples]`를 최대 길이 버퍼 1개 재사용(`_scratch`)로; 소비자(`VoicePipelineWorker`/`StreamingSampleMic`)가 배열을 보관하지 않는지 확인(보관하면 복사본 유지).
- [ ] **15-5 `ClickThroughController.Update`** — `Input.mousePosition`이 직전과 같고 창 상태가 같으면 히트 테스트 스킵(캐릭터가 움직이는 경우를 위해 0.1s마다 1회는 강제 재평가).
- [ ] **15-6 부팅 시 그래픽 설정 복원(버그+성능)** — `SettingsBindingInstaller`(또는 `GameManager` 기동 경로)에서 `GraphicsApplier.Apply(SettingsService.Current.graphics)` 1회 호출. vSync/targetFrameRate/품질 프리셋이 저장값으로 복원되는지 수동 확인. (이 변경은 "기동 직후 프로젝트 기본값" 동작을 바꾸는 의도된 버그 수정 — 커밋 메시지에 명시.)
- [ ] `COMPILE`·`TESTS`(증가만) → 항목별 커밋(`perf(client): SatelliteLayoutEngine dirty 플래그 — 입력 불변 프레임 재계산 생략`, `fix(client): SettingController.Update의 매 프레임 DataDownLoadLock 호출 제거`, `perf(client): MicrophoneRecord 샘플 버퍼 재사용(GC 0)`, `fix(client): 부팅 시 저장된 그래픽 설정(vSync·프레임 제한·품질) 복원`, …) → 빌드 재측정 → 수치 기록.

### Task 16: 관찰/캡처 파이프라인 개선

**Files:** `Capture/DesktopCapture.cs`, `Windows/DesktopObserver.cs`, (필요 시) `Server/ServerClient.Observe.cs`

- [ ] **16-1 전화면 `Color32[]` 변환 제거** — `DesktopObserver.cs:169` `rawPixels` 생성과 `:230` `resultPixels` 계산을 **`rgba` byte 배열에서 직접 nearest-neighbor 샘플링**으로 대체(워커 스레드, 출력은 `byte[targetW*targetH*4]` 또는 `Color32[]` 저해상 1개만). `bgrx→rgba` 변환(`DesktopCapture.cs:253–276`)도 샘플링과 합쳐 저해상 픽셀만 변환(BGRX에서 읽어 RGBA로 쓰기 — 상하 반전(bottom-up) 처리 유지).
- [ ] **16-2 버퍼 재사용** — `bgrx`(화면 해상도 고정)와 저해상 출력 버퍼를 인스턴스 필드로 재사용(해상도 변경 시 재할당).
- [ ] **16-3 JPEG 인코딩 워커 이전** — `Texture2D.EncodeToJPG` 대신 `ImageConversion.EncodeArrayToJPG(byte[] rgba, GraphicsFormat.R8G8B8A8_UNorm, w, h, rowBytes:0, quality:75)`를 워커 스레드(`Task.Run`)에서 호출(Unity 2021+ 스레드 안전 API). 메인 스레드는 업로드 코루틴만. `Texture2D` 생성/Destroy 제거.
- [ ] **16-4** 측정 모드 재측정 → 캡처 1회 alloc(기대: 25MB→<1MB 수준), main-thread ms(기대: <1프레임). 이미지 바이트·서버 수신 정상(관찰 결과 도착) 확인.
- [ ] 커밋 `perf(client): 관찰 캡처 — 전화면 Color32 변환 제거·버퍼 재사용·JPEG 인코딩 워커 이전 (캡처당 alloc 25MB→<1MB, 메인스레드 스파이크 제거)`.

### Task 17: 기동·캐릭터 로드 개선

**Files:** `Intro/IntroFlowController.cs`, `Characters/CharacterLoader.cs`(+Assets.cs), `Characters/CharacterTextureLoader.cs`, `GUI/InputHandler.cs`·`Server/SettingController.cs`(`Resources.UnloadUnusedAssets` 호출), `Intro/Model/*`(순수 단계 로직이 있으면 테스트)

- [ ] **17-1 인트로 병렬화** — UpdateCheck(3)와 ServerHealth(4)를 동시에 시작해 둘 다 끝날 때까지 대기(코루틴 2개 + 완료 플래그, 또는 `UnityWebRequest`를 먼저 `SendWebRequest()` 해두고 나중에 await). VadEnsure의 `ComputeSha1`을 `Task.Run`으로(결과는 메인에서 소비). 실패 처리·표시 문구·순서 의존(설정 로드가 먼저)은 유지. Intro asmdef의 순수 모델 테스트가 있으면 "단계 결과 합성" 로직을 테스트.
- [ ] **17-2 로더 동기 I/O** — `CharacterLoader.Assets.cs`의 `File.ReadAllBytes`(moc3·텍스처)를 사전 `Task.Run`으로 워커에서 읽어 두고 메인에서 `LoadImage`만(이미 텍스처마다 `yield return null`로 프레임 분산됨 — I/O만 워커로). `CharacterTextureLoader.DilateAlpha`(GetPixels32/SetPixels32)는 필요 시에만(알파 팽창 옵션이 꺼진 팩은 건너뜀 — 현재도 그런지 확인).
- [ ] **17-3 `Resources.UnloadUnusedAssets()` in OnDestroy ×2** — 씬 전환 시 2회 중복 호출 → `GameManager`(또는 씬 전환 담당) 1곳에서 1회로 통합. 메모리 영향 측정(피크 메모리 증가 없음 확인).
- [ ] **17-4** 재측정(기동 타임라인·Live2D/VRM 로드·피크 메모리) → 커밋들(`perf(client): 인트로 업데이트 확인·헬스 체크 병렬화, VAD SHA1 워커 이전`, `perf(client): 캐릭터 로더 파일 I/O 워커 이전`, `perf(client): 씬 전환 UnloadUnusedAssets 중복 제거`).

### Task 18: 결과 기록·문서·메모리

- [ ] 스펙에 "구현 결과" 절(커밋 범위·테스트 수 849→최종·전후 실측 표·편차), README(필요 시), `docs/superpowers/plans/…` 드리프트 메모, 메모리(`client-cleanup-2026-08-22.md` 신설 + MEMORY.md 인덱스; 다음 단계 = 클라 에셋 정리) 갱신. 커밋 `docs(client): 정리·최적화 결과 기록`.

---

## 자체 점검

- 스펙 커버리지: 1-A(Task 1·2), 1-B(Task 3·4), 1-C(Task 5~11; ttsfilter 같은 JS 항목 없음, `DefaultMotionCatalog` 분할 안 함 명시), 빌드 스모크(12), Phase 2 측정 인프라(13)·기준선(14)·유휴(15)·캡처(16)·기동/로드(17)·기록(18). 누락 없음.
- 테스트 수 추적: 849 → Task 5 +5=854 → Task 7 +5=859 → Task 10 +3=862 → Task 13 +4=866 → Task 15 (+1~) → 이후 증가만. (Task 1·2 삭제는 테스트 파일을 건드리지 않으므로 불변.)
- 이름 일관성: `LockPasswordHasher.{GenerateSalt,ComputeHash,FixedTimeEquals,Verify,DefaultPassword}`, `WsOpParser.{QuickOp,QuickRequestId}`, `ServerUrls.Build(ip,port,clientId)`+필드 `{Ws,AudioBase,Restart,Health,UploadImage,Asr,AsrStatus}`, `Live2DOwnedParameters.*OwnedParameterIds`, `PerfProbe.{IdleWindow,CpuPercent,StageTimeline,CaptureSample,RenderCapture,RenderIdle,Startup,LastCharacterLoad,LastCapture,Log}`, `PlayerBuild.Win64`, `SceneMissingScriptScan.{Scan,Remove}` — 태스크 간 동일.
- 알려진 불확실성(플랜에 "원본대로" 지시로 흡수): ServerUrls 정확한 URL 포맷, LockPasswordHasher salt/hash 포맷, Live2DOwnedParameters 합집합 불변식, `DataDownLoadLock` 의도, `GC.GetAllocatedBytesForCurrentThread` IL2CPP 지원 여부.

---

## 실행 결과 메모 (2026-08-22, 서브에이전트 주도 실행 — 체크박스 대신 여기 기록)

전 태스크 완료(Task 14 기준선 실측은 사용자 협조 항목으로 이월), 최종 EditMode 898/899. 커밋: T0 d88a3a2 · T1 40df11b · T2 55a370b · T3 a983faa/4b0df46 · T4 273f1c0 · T5 f6579d8/8a31fca · T6 a967ee7 · T7 0bf8b12/d2d1018 · T8 069999c · T9 75506af/1cb822e · T10 c1bb92a/fa28c7a · T11 536d37a · T12 d767bbc(+63093c2 스모크 결함 수정) · T13 52b4508/13d1b64/02710b2 · T15 5506c86/732b771/225f4dc/e3e4a2c/b725bb0(+95b89b8) · T16 036d7eb(+f0a341a) · T17 2f62c9b/10171cc/671d8e2(+16377d2/69adb81) · 후속 5e0533b · T18 (이 커밋).

드리프트: T2 후보 7건 중 삭제 1건(`CaptureUseExample`), 나머지는 메뉴/빌드 훅 · T3 TMP 예제 3파일 미사용 using 제거(정찰 누락) · T5 해시 API는 byte[] 기반이라 테스트를 원본 시그니처에 맞춤, KAT 추가 · T7 `ServerUrls.Build(ip, port:string, clientId)`·QuickOp는 null 반환 · T10 `*OwnedParameterIds`는 메서드(컬렉션 아님) — 테스트 재작성, `RuntimeOwned = Blink ∪ Harmonic` · T11 베이커 비멱등(Destroy→재생성 fileID) 확인 후 씬 변경 되돌림 · T12 인트로 URI 결함 발견·수정 · T13 포맷 함수는 PerfProbe에, `CaptureSample_RendersStages` 기대 문자열은 `encode@main` 접미 형식으로 변경 · T15-6 변경 없음(이미 적용) · T16 sRGB 포맷·메인 폴백·백오프 추가 · T17 윈도 3·PrefetchSlot.Discard · T14 실측은 빌드(`build-after`) 준비 후 사용자 협조로.

