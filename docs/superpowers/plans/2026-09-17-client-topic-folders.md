# 클라이언트 주제 폴더 재배치·중복 제거·큰 파일 분할 — 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 스펙 `docs/superpowers/specs/2026-09-17-client-topic-folders-design.md` — GUI/Server/Windows 폴더를 주제별로 나누고, Win32 interop 중복을 새 `Native` asmdef로 통합하며, MySQL 잔재·미사용 코드를 지우고, 400~700줄 파일과 100줄 넘는 메서드를 partial/단계 분할한다. 동작 변경 0.

**Architecture:** 파일 이동은 `.cs`+`.meta`를 `git mv`(GUID 보존 → 씬·프리팹 참조 유지) + 네임스페이스를 폴더에 맞게 변경 + 참조 파일에 `using` 추가. MonoBehaviour 분할은 `partial class`(클래스명·GUID·직렬화 필드는 원 파일). 매 태스크 배치 EditMode(컴파일 `error CS` 0 + 기준선) + 씬 깨진 스크립트 스캔이 게이트.

**Tech Stack:** Unity 6000.3.5f2(배치 모드), C#, EditMode(NUnit), Python 3(이동·using 보조 스크립트, 스크래치패드).

**공통 명령** (Git Bash):
- `UNITY="C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe"`, `REPO=/c/Users/RPIO_DEV_EX/Documents/GitHub/OpenMascotAI`, `CLIENT="$REPO/OpenMascotAI_Client"`, `SCR="$CLIENT/Assets/Scripts/OpenMascotAI"`, `SCRATCH="C:/Users/RPIO_D~1/AppData/Local/Temp/claude/C--Users-RPIO-DEV-EX-Documents-GitHub-OpenMascotAI/2dd89b57-7169-4209-b522-2d9612f39547/scratchpad"`.
- **게이트(EditMode)**: `"$UNITY" -batchmode -projectPath "$CLIENT" -runTests -testPlatform EditMode -testResults "$SCRATCH/em.xml" -logFile "$SCRATCH/em.log"` (**`-quit` 금지**, 한 번에 Unity 하나, 3~6분). 확인: `grep -c "error CS" "$SCRATCH/em.log"` → 0, `grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' "$SCRATCH/em.xml" | head -1` → 기준선 `total="2054" passed="2053" failed="1"`(실패 1건은 `OrtUnityEnvTest.GetOrtLibPathExists` — 서드파티). 삭제/추가한 테스트만큼 total이 바뀐다(태스크마다 기대값 명시). **후기 정정(2026-09-17, Task 9)**: 집필 당시 기준선 2054는 Task 1 착수 전 별도 드리프트(추정 2027)를 반영하지 못한 값이었다. Task 2에서 `AudioResamplerTests`(6건, `[Test]` 6개) 삭제 이후 나머지 태스크는 순증감 없이 이동·분할만 했고, Task 9에서 실측한 최종 EditMode 기준선은 `total="2021" passed="2020" failed="1"`(실패 1건은 여전히 `OrtUnityEnvTest`)이다.
- **씬 스캔**: `"$UNITY" -batchmode -quit -projectPath "$CLIENT" -executeMethod OpenMascotAI.EditorTools.SceneMissingScriptScan.Scan -logFile "$SCRATCH/scan.log"` → 로그에서 스캔 결과 줄 확인(missing 0). 클래스의 네임스페이스는 `grep -n "^namespace" "$SCR/Editor/SceneMissingScriptScan.cs"`로 먼저 확인해 `-executeMethod` 인자를 맞춘다.
- **빌드**(단계 끝): `"$UNITY" -batchmode -quit -projectPath "$CLIENT" -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir "$SCRATCH/build-client" -logFile "$SCRATCH/build.log"` → `[PlayerBuild] Succeeded`.
- 컴파일 오류가 나면 `grep "error CS" "$SCRATCH/em.log" | sort -u | head -40`로 목록을 보고 고친다(대부분 `using` 누락 = CS0246/CS0103).
- 커밋 메시지는 한국어, 끝에 두 줄:
  `Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>`
  `Claude-Session: https://claude.ai/code/session_01NLQ4oT5SdbTtQkJqopncSC`

**이동 보조 스크립트** `$SCRATCH/move_cs.py` (Task 1에서 만들어 이후 재사용):

```python
"""python move_cs.py <ScriptsRoot> <DestFolderRel> <NewNamespace> <file1.cs> [file2.cs ...]
각 파일(+.meta)을 git mv로 옮기고, 파일의 `namespace X` 줄을 NewNamespace로 바꾸고, 저장소의 다른 .cs(Assets/Scripts, Assets/Tests, Assets/Editor 등 Assets 전체)에서
옮긴 파일의 최상위 타입 이름을 참조하는데 새 네임스페이스 using이 없는 파일에 `using <NewNamespace>;`를 추가한다.
같은 네임스페이스 안(폴더)에 있던 파일들은 서로 using 없이 참조했으므로, 옮기고 남은 쪽/옮긴 쪽 양방향으로 using을 보강한다."""
import os, re, subprocess, sys
root, dest, ns = sys.argv[1], sys.argv[2], sys.argv[3]
files = sys.argv[4:]
assets = os.path.abspath(os.path.join(root, "..", ".."))   # Assets/
os.makedirs(os.path.join(root, dest), exist_ok=True)
type_re = re.compile(r"^\s*(?:public|internal|static|sealed|abstract|partial|readonly|\s)*\s*(?:class|struct|enum|interface|record)\s+([A-Za-z_]\w*)", re.M)
moved_types, old_ns = set(), None
for f in files:
    src = os.path.join(root, f); dst = os.path.join(root, dest, os.path.basename(f))
    text = open(src, encoding="utf-8-sig").read()
    m = re.search(r"^namespace\s+([\w.]+)", text, re.M)
    if m: old_ns = m.group(1)
    for t in type_re.findall(text): moved_types.add(t)
    subprocess.check_call(["git", "mv", src, dst]); subprocess.check_call(["git", "mv", src + ".meta", dst + ".meta"])
    text = re.sub(r"^namespace\s+[\w.]+", "namespace " + ns, text, count=1, flags=re.M)
    open(dst, "w", encoding="utf-8", newline="").write(text)
print("moved:", files, "types:", sorted(moved_types), "old ns:", old_ns)

def add_using(path, namespace):
    text = open(path, encoding="utf-8-sig").read()
    if re.search(r"^using\s+" + re.escape(namespace) + r"\s*;", text, re.M): return False
    m = re.search(r"^namespace\s+" + re.escape(namespace) + r"\b", text, re.M)
    if m: return False   # 같은 네임스페이스 안
    usings = list(re.finditer(r"^using\s+[\w.]+(\s*=\s*[\w.]+)?\s*;\s*$", text, re.M))
    if usings:
        pos = usings[-1].end(); text = text[:pos] + "\nusing " + namespace + ";" + text[pos:]
    else:
        text = "using " + namespace + ";\n" + text
    open(path, "w", encoding="utf-8", newline="").write(text); return True

word = re.compile(r"\b(" + "|".join(map(re.escape, sorted(moved_types))) + r")\b") if moved_types else None
touched = 0
for dp, dn, fn in os.walk(assets):
    if any(x in dp for x in ("Live2D", "ThirdParty", "Plugins", "UniVRM", "VRM")): continue
    for f in fn:
        if not f.endswith(".cs"): continue
        p = os.path.join(dp, f)
        if os.path.abspath(p) in [os.path.abspath(os.path.join(root, dest, os.path.basename(x))) for x in files]:
            # 옮긴 파일 자신: 옛 네임스페이스의 형제를 참조하면 옛 using 필요
            if old_ns and add_using(p, old_ns): touched += 1
            continue
        t = open(p, encoding="utf-8-sig").read()
        if word and word.search(t) and add_using(p, ns): touched += 1
print("using added in", touched, "files")
```

과잉 `using`은 C#에서 무해하다(경고도 없음). 옮긴 파일에 옛 네임스페이스 using을 넣었는데 실제로 안 쓰면 그대로 둬도 되지만, 컴파일 시 CS0246이 나오면 부족한 쪽을 손으로 보탠다. **주의**: `$SCR/Editor/**`·`Assets/Tests/**`의 참조도 이 스크립트가 함께 고친다.

---

### Task 1: `OpenMascotAI.Native` asmdef — Win32 interop 통합

**Files:**
- Create: `$SCR/Native/OpenMascotAI.Native.asmdef`, `$SCRATCH/move_cs.py`
- Move: `Jarvis/Tools/Native/{Win32.cs, Win32Process.cs, CoreAudio.cs}` → `Native/` (네임스페이스 `OpenMascotAI.Native`)
- Modify: `Jarvis/OpenMascotAI.Jarvis.asmdef`(참조 추가), `Native/Win32Process.cs`(Windows 쪽 고유 멤버 흡수), `Windows/ForegroundProbe.cs`, `Windows/UpdateApplyBootstrap.cs`, `Intro/UpdateChecker.cs`(Native 사용), `Windows/MonitorInterop.cs`(`MonitorInfo`→`MONITORINFO`, `MonitorInfoEx`→`MONITORINFOEX`), `Windows/WorkAreaProvider.cs`(`Rect32` 중복 제거)
- Delete: `Windows/Win32Process.cs`(+.meta)
- Tests: `Assets/Tests/EditMode/Jarvis/*.asmdef`가 Native 타입을 쓰면 참조 추가

- [x] **Step 1: 스크립트 작성** — 위 `move_cs.py`를 `$SCRATCH`에 저장.

- [x] **Step 2: asmdef 생성**

```json
{
    "name": "OpenMascotAI.Native",
    "rootNamespace": "OpenMascotAI.Native",
    "references": [],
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
먼저 `grep -n "unsafe" "$SCR/Jarvis/Tools/Native/"*.cs`로 unsafe 사용 여부를 보고 있으면 `allowUnsafeCode: true`.

- [x] **Step 3: 이동** — `cd "$SCR" && python "$SCRATCH/move_cs.py" "$SCR" Native OpenMascotAI.Native Jarvis/Tools/Native/Win32.cs Jarvis/Tools/Native/Win32Process.cs Jarvis/Tools/Native/CoreAudio.cs`. `Jarvis/Tools/Native/` 폴더와 `.meta`가 비면 `git rm`. `Jarvis/OpenMascotAI.Jarvis.asmdef`의 `references`에 `"OpenMascotAI.Native"` 추가.

- [x] **Step 4: Windows/Win32Process 통합** — 두 파일을 나란히 읽고, Windows 쪽 고유 P/Invoke(`GetExitCodeProcess`·`ExitProcess`·A판 `QueryFullProcessImageName`·`uint GetCurrentProcessId`)와 그 위의 공개 헬퍼 메서드를 `Native/Win32Process.cs`로 옮긴다. `QueryFullProcessImageName`은 W판 하나로(호출부가 A판 문자열을 기대하면 W판으로 바꿔도 결과 동일 — `StringBuilder` 마샬링 확인). `GetCurrentProcessId` 반환형은 호출부(`grep -rn "GetCurrentProcessId" "$SCR"`)에 맞춰 하나로 통일하고 캐스트 정리. 호출부 3파일이 `OpenMascotAI.Native`를 using하게 하고 `Windows/Win32Process.cs`(+.meta)를 `git rm`. 이름 충돌: 두 클래스가 모두 `Win32Process`였으므로 Windows 쪽 호출부는 using만 바꾸면 된다.

- [x] **Step 5: MonitorInfo/Rect32 정리** — `Windows/MonitorInterop.cs`의 `struct MonitorInfo`→`MONITORINFO`, `MonitorInfoEx`→`MONITORINFOEX`(참조 갱신; `Marshal.SizeOf` 인자 포함). `Rect32`는 `MonitorInterop.cs`와 `WorkAreaProvider.cs` 중 한 곳(파일 내부 private struct라면 각자 두어도 컴파일은 되지만 스펙대로 하나로) — 두 정의가 같은 필드면 `Windows/Display/`로 갈 `MonitorInterop.cs`의 것을 `internal`로 두고 다른 쪽을 지운다.

- [x] **Step 6: 게이트** — EditMode: `error CS` 0, `total="2054" passed="2053"`. 씬 스캔 missing 0.

- [x] **Step 7: 커밋** — `refactor(client): Native asmdef 신설 — Win32/Win32Process/CoreAudio 통합, Windows 쪽 Win32Process 중복 제거`.

---

### Task 2: `Server/` 정리 — 잔재 삭제·개명·Downloads·설정 UI 이동

**Files:**
- Modify/rename: `Server/ServerStatus.cs`→`Server/WirePayloads.cs`(미사용 5타입 삭제·`System.Data` 제거), `Server/MySQLManager.cs`→`Server/LogRpcClient.cs`(클래스 개명), `GUI/GameManager.cs`(필드 `[FormerlySerializedAs("mySQLManager")] private LogRpcClient logRpcClient;`, 프로퍼티 `LogRpcClient`, 옛 프로퍼티 `MySQLManager` 삭제), `GUI/LogController.cs`(필드·호출)
- Move: `Server/{AudioModelDownloader,FileDownloadService,DownloadInfo}.cs` → `Server/Downloads/`(`OpenMascotAI.Server.Downloads`); `Server/{SettingController,SettingController.ServerTab,SettingController.Tabs,SettingController.Voice,SaveController}.cs` → `GUI/SettingsUi/`(`OpenMascotAI.GUI.SettingsUi`)
- Delete: `Audio/AudioResampler.cs`(+.meta), `Tests/EditMode/AudioResamplerTests.cs`(+.meta)

- [x] **Step 1: WirePayloads** — `git mv Server/ServerStatus.cs Server/WirePayloads.cs`(+.meta). 파일 안에서 `RequestData`·`ServerResponse`·`ServerStatus`·`MonitoringResponse`·`MysqlStatusInfo` 클래스 블록 삭제(각 정의 앞뒤 주석 포함), `using System.Data;` 삭제. 삭제 전 `grep -rnw "MonitoringResponse\|MysqlStatusInfo\|RequestData\|ServerResponse" "$CLIENT/Assets" --include=*.cs | grep -v WirePayloads.cs` → 0 재확인. **파일명≠클래스명**이지만 MonoBehaviour가 없는 파일이라 Unity는 상관없다.

- [x] **Step 2: LogRpcClient** — `git mv Server/MySQLManager.cs Server/LogRpcClient.cs`(+.meta), 클래스명 `LogRpcClient`로, 주석의 "클래스명은 씬 참조 보존용 잔재" 문장을 "옛 이름 MySQLManager — .meta GUID를 유지해 개명(2026-09-17)"로. `GameManager.cs`: `using UnityEngine.Serialization;` 추가, 필드 `[SerializeField, FormerlySerializedAs("mySQLManager")] private LogRpcClient logRpcClient;`, `public LogRpcClient LogRpcClient => logRpcClient;`. `LogController.cs`(및 partial)에서 `MySQLManager`→`LogRpcClient`, `_mySQLManager`→`_logRpc`. 다른 참조: `grep -rn "MySQLManager\|mySQLManager" "$CLIENT/Assets" --include=*.cs --include=*.unity --include=*.prefab` → 씬 YAML에는 컴포넌트가 GUID로 들어 있고 필드명 `mySQLManager`는 GameManager 직렬화 데이터에 남는다(FormerlySerializedAs가 읽는다). 씬 파일은 손대지 않는다.

- [x] **Step 3: Downloads·SettingsUi 이동** — `python "$SCRATCH/move_cs.py" "$SCR" Server/Downloads OpenMascotAI.Server.Downloads Server/AudioModelDownloader.cs Server/FileDownloadService.cs Server/DownloadInfo.cs` 그리고 `python "$SCRATCH/move_cs.py" "$SCR" GUI/SettingsUi OpenMascotAI.GUI.SettingsUi Server/SettingController.cs Server/SettingController.ServerTab.cs Server/SettingController.Tabs.cs Server/SettingController.Voice.cs Server/SaveController.cs`. `Editor/*Baker.cs`가 `SettingController`를 참조하면 스크립트가 using을 넣는다.

- [x] **Step 4: AudioResampler 삭제** — `git rm Audio/AudioResampler.cs Audio/AudioResampler.cs.meta "$CLIENT/Assets/Tests/EditMode/AudioResamplerTests.cs" "$CLIENT/Assets/Tests/EditMode/AudioResamplerTests.cs.meta"`. 삭제 전 `grep -rnw AudioResampler "$CLIENT/Assets" --include=*.cs | grep -v "AudioResampler\(Tests\)\?.cs"` → 0.

- [x] **Step 5: 게이트** — EditMode: `error CS` 0, total은 `AudioResamplerTests`의 테스트 수만큼 줄어든다(`grep -c "\[Test" AudioResamplerTests.cs`를 삭제 전에 세어 기대값 기록: `2054 - N`). 씬 스캔 missing 0(개명한 두 MonoBehaviour의 GUID가 그대로라 0이어야 한다 — 0이 아니면 즉시 중단·보고).

- [x] **Step 6: 커밋** — `refactor(client): Server 폴더 정리 — MySQL 잔재 삭제·LogRpcClient 개명·Downloads/·설정 UI를 GUI/SettingsUi로`.

---

### Task 3: `GUI/` 하위 폴더 분류

**Files:** 스펙 §2.1 표 그대로 7개 폴더. 각 폴더마다 `move_cs.py` 1회.

- [x] **Step 1: 이동(7회)** — 예: `python "$SCRATCH/move_cs.py" "$SCR" GUI/Bootstrap OpenMascotAI.GUI.Bootstrap GUI/UiRuntimeBootstrap.cs GUI/UiRuntimeBootstrap.Jarvis.cs GUI/UiRuntimeBootstrap.Tabs.cs GUI/UiRuntimeBootstrap.Tray.cs GUI/UiRuntimeBootstrap.Utils.cs GUI/UiRuntimeBootstrap.Voice.cs GUI/UiRuntimeBootstrap.Windows.cs` — partial 파일은 **반드시 한 번에 같은 폴더로**(네임스페이스가 갈리면 partial이 두 클래스가 된다). Log(6)·Guide(3)·Window(7)·Widgets(13)·Satellite(2)·Lock(3) 순으로.

- [x] **Step 2: 컴파일·using 보정** — EditMode 실행 → `error CS` 목록 → 누락 using 추가(대개 GUI 루트 파일이 하위 폴더 타입을 쓰는 경우와 하위 폴더끼리). `Editor/*Baker.cs`·`Tests/EditMode/**`도 포함. 반복해 0으로.

- [x] **Step 3: 게이트** — EditMode 기준선(Task 2의 기대 total), 씬 스캔 missing 0.

- [x] **Step 4: 커밋** — `refactor(client): GUI를 Bootstrap·Log·Guide·Window·Widgets·Satellite·Lock 하위 폴더로 분류(네임스페이스 = 폴더)`.

---

### Task 4: `Windows/` 하위 폴더 분류

- [x] **Step 1: 이동(6회)** — 스펙 §2.3 표대로 Tray(1)·Process(6)·Display(5)·Watchers(5)·Audio(1)·Shell(1). 네임스페이스 `OpenMascotAI.Windows.<Sub>`.
- [x] **Step 2: 컴파일·using 보정·게이트·씬 스캔** (Task 3과 동일).
- [x] **Step 3: 커밋** — `refactor(client): Windows를 Tray·Process·Display·Watchers·Audio·Shell로 분류`.

---

### Task 5: 테스트 폴더·문서

**Files:**
- Move: `Tests/EditMode/{MicRingBlocksTests,RollingBufferTests,SampleSessionTests,StreamingVadTests,TestToneTests,TranscriptFilterTests,VoicePipelineTests,WavEncoderTests,WaveformStripTests,FakeVadModel}.cs` + `OpenMascotAI.Audio.Tests.asmdef` → `Tests/EditMode/Audio/`; `{NotificationModeTests,PopupPresenceTrackerTests,SelfToastFilterTests}.cs` → `Tests/EditMode/Notifications/` + 새 asmdef `OpenMascotAI.Notifications.Tests.asmdef`(Audio.Tests와 같은 형식, references에 `OpenMascotAI.Notifications`만). `SmokeTests.cs`는 루트에 두되 어떤 asmdef에 속하는지 확인(Audio.Tests가 루트 asmdef라면 SmokeTests가 asmdef 없는 루트에 남아 컴파일 대상에서 빠질 수 있다 — 그 경우 `Audio/`로 같이 옮기거나 루트 전용 asmdef를 둔다; `--co` 대신 EditMode total로 확인).
- Modify: `OpenMascotAI_Client/CLAUDE.md`(1번 asmdef 루트 예외, 2번 목록에 Native, 폴더 개요), `OpenMascotAI_Client/README.md` 폴더 트리

- [x] **Step 1: 이동** — `git mv` + `.meta`. `FakeVadModel`이 Notifications 테스트에서 쓰이면 위치를 그에 맞춘다.
- [x] **Step 2: 게이트** — EditMode total이 Task 2 기대값과 같은지(테스트가 빠지면 asmdef 소속 문제).
- [x] **Step 3: 문서** — CLAUDE.md 1번 끝에 "asmdef 루트 폴더(예: `Intro/Model/`) 아래는 asmdef의 rootNamespace를 따른다." 추가, 2번 순수 목록에 `Native` 추가, 폴더 개요에 GUI/Windows 하위 폴더·Server/Downloads·Native 반영. README 폴더 트리 갱신.
- [x] **Step 4: 커밋** — `refactor(client): EditMode 테스트를 Audio/Notifications 폴더로·CLAUDE.md/README 구조 갱신`.

---

### Task 6: 큰 MonoBehaviour partial 분할 (1) — UiRuntimeBootstrap.Install·JarvisHost·CharacterMappingController

**Files:**
- Modify: `GUI/Bootstrap/UiRuntimeBootstrap*.cs`
- Create(partial): `JarvisHost/JarvisHost.Confirm.cs`, `JarvisHost/JarvisHost.Pump.cs`, `JarvisHost/JarvisHost.Tools.cs`; `GUI/CharacterUi/CharacterMappingController.<Section>.cs` 2~3개

- [x] **Step 1: `Install()` 433줄** — 본문을 읽어 구간(탭 설치·트레이·음성·창·자비스·기타)을 표시하고, 각 구간을 같은 이름의 기존 partial 파일(`.Tabs/.Tray/.Voice/.Windows/.Jarvis`)의 `void InstallXxx()`로 옮긴다(이미 그 partial에 관련 헬퍼가 있음). 구간이 지역 변수를 공유하면 필드로 올리지 말고 인자로 넘긴다(3개 이하). `Install()` 본문은 호출 순서 나열만 남긴다(순서 불변). 구간 사이에 조건문이 걸쳐 있으면 그 조건을 헬퍼 안으로 통째로 옮긴다. 실제로는 지역변수 26개가 전 구간에 쓰여 인자 전달이 불가 → `InstallContext`(`.Core.cs`) 채택.
- [x] **Step 2: JarvisHost 708줄** — `#region`·주석 구획을 기준으로 확인 패널/대기(`.Confirm.cs`), `PumpPending`과 큐 처리(`.Pump.cs`), 도구 실행·결과 전송(`.Tools.cs`)로 메서드를 옮긴다. 필드·`[SerializeField]`·Unity 이벤트 메서드(`Awake/Update/OnDestroy`)는 원 파일. `PumpPending`은 실측 9줄(스펙의 131줄 추정과 다름) — tool_request 파이프라인 전체를 `.Pump.cs`로 옮겼다.
- [x] **Step 3: CharacterMappingController 694줄** — 창의 섹션(예: 표정 매핑·모션 체크리스트·민감 부위·저장/불러오기)을 기준으로 partial 2~3개. 필드는 원 파일.
- [x] **Step 4: 게이트** — EditMode 기준선, 씬 스캔 0(클래스명·GUID 불변이라 0).
- [x] **Step 5: 커밋** — `refactor(client): UiRuntimeBootstrap.Install 구간 분할·JarvisHost/CharacterMappingController partial 분할`.

---

### Task 7: 큰 파일 partial 분할 (2) — FileIndex·EmotialController·VoiceTabController·StreamingSampleMic

- [x] **Step 1: `Jarvis/Tools/FileIndex.cs` 678줄(순수, asmdef)** — `FileIndex.Scan.cs`(색인 구축·파일 열거·감시)·`FileIndex.Query.cs`(검색·랭킹). 테스트 `Tests/EditMode/Jarvis/*FileIndex*` 통과 유지.
- [x] **Step 2: `Live2D/EmotialController.cs` 525줄** — `.Expression.cs`(`UpdateLive2DExpression`·mood·터치 오버라이드)·`.Card.cs`(`SyncEmotionCard`·`ClearEmotionCard`·말풍선 이미지)·`.Loading.cs`(로딩 루프·`Update`). 필드·`Awake/Start/OnDestroy`·`[SerializeField]`는 원 파일. `Update()`는 로딩 루프와 카드 동기화를 둘 다 부르므로 원 파일에 두고 호출만 한다.
- [x] **Step 3: `GUI/SettingsUi/VoiceTabController.cs` 494줄** — 마이크/화자 검증/출력 등 섹션별 partial 2~3개.
- [x] **Step 4: `AudioBridge/StreamingSampleMic.cs` 488줄** — `.Capture.cs`(마이크 장치·버퍼)·`.Pipeline.cs`(VAD·전송·Suppress).
- [x] **Step 5: 게이트·커밋** — `refactor(client): FileIndex·EmotialController·VoiceTabController·StreamingSampleMic partial 분할`.

---

### Task 8: 긴 메서드 단계 분할

- [x] **Step 1: 대상 확인** — 스펙 §4 마지막 행의 9개 메서드를 열어 표 데이터인지 로직인지 판단(표면 제외·보고). 로직인 것만: `SettingsBindingInstaller.Install`·`DesktopObserver.ResolveCaptureRegion`·`CharacterManifest.Normalize`·`SatelliteLayoutSolver.PlaceSpeechCluster`·`CharacterLibrary.Load`·`InputHandler.LateUpdate`·`JarvisTabController.BuildRows`·`CharacterLoader.Wire`·`InputHandler.CheckConditions`.
- [x] **Step 2: 분할** — 각 메서드를 단계 헬퍼 3~6개로(단계 간 값 3개 이하, 조기 return은 bool/Optional로 번역, 로그·순서 불변). 순수 asmdef 쪽(`CharacterManifest`·`SatelliteLayoutSolver`·`CharacterLibrary`)은 기존 EditMode 테스트가 잠근다; MonoBehaviour 쪽은 컴파일+씬 스캔.
- [x] **Step 3: 게이트·커밋** — `refactor(client): 긴 메서드 9개 단계 분할`. 표 데이터로 판정해 제외한 것은 커밋 메시지에 적는다.

---

### Task 9: 마무리 — 빌드·i18n·스펙 상태

- [x] **Step 1: 전체 게이트** — EditMode 기준선(기대 total 기록), 씬 스캔 0, Win64 빌드 `[PlayerBuild] Succeeded`, 저장소 루트 `/c/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe -m pytest scripts/i18n -q` 통과.
- [x] **Step 2: 잔재 검색** — `grep -rn "MySQLManager\|Jarvis.Tools.Native\|OpenMascotAI.Server.SettingController" "$CLIENT/Assets" --include=*.cs` → 0. `find "$SCR" -name '*.cs' | xargs -I{} sh -c 'ns=$(grep -m1 -oE "^namespace [A-Za-z0-9_.]+" {} | cut -d" " -f2); d=$(dirname {} | sed "s#$SCR/##; s#/#.#g"); [ "$ns" != "OpenMascotAI.$d" ] && echo "{} $ns"'` → Intro/Model(asmdef 루트 예외)·Editor·ThirdParty 외 0.
- [x] **Step 3: 스펙 상태 줄** — `- 상태: 구현 완료(2026-09-17) — EditMode N/N+1·씬 스캔 0·Win64 빌드·i18n OK. 사용자 수동 §6-4 대기.` 계획 체크박스 `[x]`. 커밋 `docs(client): 3차 정리 2단계 완료`.
