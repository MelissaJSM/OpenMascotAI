# 기본 캐릭터 히요리 구현 계획

> **에이전트 작업자에게:** 필수 하위 스킬 — superpowers:subagent-driven-development(권장) 또는 superpowers:executing-plans 로 Task 하나씩 실행한다. 단계는 체크박스(`- [ ]`)로 추적한다.

**목표:** 배포판의 기본 캐릭터를 루시아에서 히요리로 바꾼다 — 캐릭터 앱 기본 id `hiyori`·동봉 팩 `CharacterPacks/hiyori`·부르는 이름과 대화 기록 이름 `히요리`, 서버 새 설치 기본 캐릭터 이름 `히요리`·설명(부록 A 페르소나, `Core/llm/default_concept.txt`), 관리 패널 예시 글·설명서·README·제3자 고지·촬영 목록.

**구조:** 캐릭터 앱은 기본 id 상수 둘(`CharacterPaths.DefaultId`·`CharactersSettings.DefaultId`)만 바꾸고, 루시아 시절 값을 옮기는 두 길(v1 설정 승격·옛 PlayerPrefs 이관)은 새 상수 `CharactersSettings.LegacyDefaultId = "Lucia"` 로 고정한다. 동봉 허용 목록은 `{ DefaultId, DefaultVrmaDirName }` 식이라 저절로 `hiyori` 가 된다. 서버는 DB 칸이 없거나 NULL일 때만 쓰는 코드 기본값(`LLM` 클래스 속성과 `_apply_llm_character` 의 `data.get` 기본값)을 히요리로 바꾸고, 설명 글은 파이썬 문자열이 아니라 UTF-8 글 파일에서 읽는다(못 읽으면 `""`, 예외 없음). 시험은 "기본값을 단정하는 것은 새 기본값으로, 루시아 모델 고유 수치를 보는 것은 루시아 팩을 직접 열게" 나눈다.

**기술:** Unity 6000.3.5f2(C#, NUnit EditMode — 순수 asmdef `OpenMascotAI.Characters`·`OpenMascotAI.Settings`·`OpenMascotAI.Layout`), Python 3.13(conda `projectLucia` — 서버 pytest, `scripts/i18n`·`scripts/docs`·`scripts/ui` 게이트).

**스펙:** `docs/superpowers/specs/2026-12-02-release-1.0.0-design.md` 3-0절(기본 캐릭터 히요리)과 7절의 '기본 캐릭터' 항목, 부록 A. 릴리스 스크립트·빌드·올리기는 별도 계획 `docs/superpowers/plans/2026-12-02-release-1.0.0.md` 이고, 그 계획의 Task 4부터가 이 계획을 선행으로 둔다(릴리스 zip 안 `CharacterPacks/hiyori` 있음·`Lucia` 없음·시험판 실행에서 기본 캐릭터 히요리 확인은 그쪽 Task 7·8).

---

## 작업 환경과 공통 규칙

- 저장소 루트 `C:\Users\<사용자>\Documents\GitHub\OpenMascotAI`(Bash `/c/Users/<사용자>/Documents/GitHub/OpenMascotAI`), 브랜치 `feature/release-1.0.0`. 시작 커밋은 `07ade7bf`(스펙에 히요리 절을 넣은 커밋) 또는 그 뒤.
- 파이썬은 항상 conda 절대 경로: `PY=/c/Users/<사용자>/.conda/envs/projectLucia/python.exe`, 한글 출력은 `-X utf8`. 셸의 `python` 은 시스템 파이썬이라 쓰지 않는다.
- 이 계획의 도구 파일(저장소 밖)은 `C:\Users\<사용자>\AppData\Local\Temp\oma-hiyori-tools\`(Bash `/c/Users/<사용자>/AppData/Local/Temp/oma-hiyori-tools`)에 둔다 — 이하 `TOOLS`. `$env:TEMP` 는 8.3 짧은 이름(`<사용자 짧은 이름>`)이라 경로를 적을 때는 늘 긴 이름(`(Get-Item $env:TEMP).FullName`)을 쓴다.
- 파일 줄 끝·BOM은 파일마다 그대로 둔다. 이 계획이 고치는 파일은 LF·BOM 없음이 기본이고, 예외 둘: **`Assets/Tests/EditMode/Characters/VrmMotionSetTests.cs` 는 UTF-8 BOM**, **`Assets/Tests/EditMode/Characters/ExpressionEyeSimTests.cs` 는 작업 사본만 CRLF**(색인은 LF — `.gitattributes` 의 `eol=lf` 로 커밋 때 LF가 된다). 둘 다 Edit 도구로만 고치고 통째로 다시 쓰지 않는다. `.ps1` 을 저장소에 새로 만들지 않는다(도구 스크립트는 TOOLS에, ASCII만).
- 파이썬으로 파일을 고치는 일은 heredoc이 아니라 Write 도구로 만든 스크립트 파일로, 임시 파일에 쓰고 `os.replace` 로 바꿔치기한다.
- 새로 만드는 저장소 파일에는 머리 주석(한국어 + EN 요약)을 단다. 주석은 한국어.
- **코드 주석 속 '루시아'·'Lucia' 는 이 계획에서 고치는 줄이 아니면 그대로 둔다**(스펙 3-0 — 흔적 지우기 요청이 아니다).
- Unity는 **오케스트레이터가** 돌린다(Task 0의 `run-editmode.ps1`). 한 번에 하나, CPU 4개(affinity 0xF)·BelowNormal, 사용자 프로젝트가 아니라 긴 이름 경로의 사본에서. 한 번에 수십 분 걸리므로 `run_in_background` 로 돌리고 끝 알림을 기다린다. 알려진 실패는 `OrtUnityEnvTest.GetOrtLibPathExists` 하나.
- 서버 pytest는 `OpenMascotAI_Server` 폴더에서 `$PY -X utf8 -m pytest -q -p no:cacheprovider <경로>`. 전체는 `timeout 1800` 으로 감싼다(pytest-timeout 없음). 알려진 흔들림(무시): `test_audio_file_server`·`test_access_guard`·`test_port_wiring`.
- 커밋 메시지는 `feat(client): …` 꼴, 마지막 문단은 `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. 푸시·병합은 하지 않는다(릴리스 계획의 몫).
- `OpenMascotAI_Client/Builds/` 는 읽기만 한다. `OpenMascotAI_Client/CharacterPacks/Lucia/` 는 지우지 않는다(사용자 개인 빌드용).

## 파일 지도

| 파일 | 하는 일 |
|---|---|
| `OpenMascotAI_Client/CharacterPacks/hiyori/`(새, git 밖) | 동봉 기본 캐릭터 팩 — `Builds/Characters/hiyori` 사본, 매니페스트 `displayName` 만 `히요리` |
| `Assets/Scripts/OpenMascotAI/Characters/CharacterPaths.cs` | `DefaultId = "hiyori"`(허용 목록은 식 그대로) |
| `Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs` | `CharactersSettings.DefaultId = "hiyori"`, 새 `LegacyDefaultId = "Lucia"`, v1 승격은 Legacy로, `voice.callName = "히요리"` |
| `Assets/Scripts/OpenMascotAI/Settings/LegacyMigration.cs` | 옛 PlayerPrefs 위치·크기 → `LegacyDefaultId` 행(부르는 이름 기본값 `"루시아 발렌타인"` 은 그대로) |
| `Assets/Scripts/OpenMascotAI/Layout/ChatSpeakerName.cs` | `DefaultCharacterName = "히요리"`(영어 `Hiyori`) |
| `Assets/Scripts/OpenMascotAI/AudioBridge/StreamingSampleMic.Pipeline.cs` | 부르는 이름이 빈 경우의 호출명 대체값 `"루시아"` → `"히요리"` |
| `Assets/Resources/Localization/en.json` | `히요리` → `Hiyori`(번역 도구로) |
| `Assets/Tests/EditMode/Characters/*`(11개)·`Settings/*`(3개)·`Layout/ChatSpeakerNameTests.cs` | 시험 정리(Task 2)·새 기본값 시험(Task 3) |
| `OpenMascotAI_Server/Core/llm/default_concept.txt`(새) | 부록 A 히요리 페르소나(UTF-8·LF·BOM 없음) |
| `OpenMascotAI_Server/Core/runtime/server_config.py` | `DEFAULT_CHARACTER_NAME`·`DEFAULT_CONCEPT_PATH`·`_read_default_concept`·`DEFAULT_CHARACTER_CONCEPT`, `LLM` 기본값·`_apply_llm_character` 기본값 |
| `OpenMascotAI_Server/tests/runtime/test_default_character.py`(새) | 새 설치·NULL·빈 문자열·기존 값·설명 파일 없음·파일 형식 |
| `OpenMascotAI_Server/tests/runtime/test_server_config.py`·`tests/manager/test_readiness.py`·`tests/manager/test_config_restart_keys.py` | 기본값 단정 고침·③ 준비됨 시험·기본값과 겹친 예시 이름 바꿈 |
| `OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js`·`Ui/web/i18n/en.json` | 예시 글 `예: 히요리 기본` / `e.g. Hiyori default` |
| `docs/manual/{ko,en}/getting-started/first-run.md`·`install-server.md`, `server/character.md`·`server/monitoring.md`·`server/llm.md`, `client/jarvis.md` | 기본 캐릭터 히요리 안내·예시 이름 |
| `README.md`·`OpenMascotAI_Client/README.md`·`THIRD_PARTY_NOTICES.md` | 동봉 팩 줄, 제3자 고지 1·4절 |
| `docs/manual/SHOTLIST.md` | 6차 목록(히요리로 다시 찍을 그림) |

---

### Task 0: 준비 — 작업 상태 확인과 EditMode 실행 도구

**Files:**
- Create(저장소 밖): `C:\Users\<사용자>\AppData\Local\Temp\oma-hiyori-tools\run-editmode.ps1`

- [ ] **Step 1: 시작 상태 확인**

Run(Bash, 저장소 루트):
```bash
git rev-parse --abbrev-ref HEAD; git status --short; git log --oneline -1
test -e OpenMascotAI_Client/CharacterPacks/hiyori && echo "hiyori pack EXISTS" || echo "no hiyori pack"
test -e OpenMascotAI_Server/Core/llm/default_concept.txt && echo "concept EXISTS" || echo "no concept file"
grep -n 'DefaultId = ' OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterPaths.cs
```
Expected: `feature/release-1.0.0`, `git status --short` 에 이 계획 문서 말고는 없음, `no hiyori pack`, `no concept file`, `public const string DefaultId = "Lucia";`. 셋 중 하나라도 다르면(누가 이미 일부를 했다) 멈추고 보고한다.

- [ ] **Step 2: 게이트 기준치 확인**

Run(Bash, 저장소 루트):
```bash
PY=/c/Users/<사용자>/.conda/envs/projectLucia/python.exe
$PY -X utf8 -m pytest -q -p no:cacheprovider scripts/i18n scripts/docs scripts/ui
$PY -X utf8 scripts/docs/check_manual.py docs/manual/ko docs/manual/en
$PY -X utf8 scripts/i18n/i18n_scan.py report
```
Expected: `351 passed, 3 skipped`(2026-12-02 기준 — 수가 늘었어도 실패 0이면 된다), `[docs\manual\ko] 통과`·`[docs\manual\en] 통과`, 마지막 줄 `OK`.

- [ ] **Step 3: EditMode 실행 도구 만들기**

`TOOLS` 폴더를 만들고(`mkdir -p /c/Users/<사용자>/AppData/Local/Temp/oma-hiyori-tools`) Write 도구로 아래 내용을 `C:\Users\<사용자>\AppData\Local\Temp\oma-hiyori-tools\run-editmode.ps1` 에 쓴다. **ASCII만** 쓴다(Windows PowerShell 5.1은 BOM 없는 파일을 ANSI로 읽는다). 사본은 긴 이름 경로 `(Get-Item $env:TEMP).FullName\oma-hiyori-editmode\OpenMascotAI_Client` 에 두고(경로에 `~` 가 없으므로 정션이 필요 없다 — `~` 가 섞이면 스크립트가 멈춘다), `Builds/` 는 복사하지 않으며, 사본의 제품 이름을 `OpenMascotAI EditMode Check` 로 바꿔 사용자 LocalLow·PlayerPrefs 키에 닿지 않게 한다.

```powershell
# run-editmode.ps1 - copy the client project to a long-name scratch folder and run Unity EditMode tests there.
# ASCII only on purpose (Windows PowerShell 5.1 reads a BOM-less file as ANSI).
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File run-editmode.ps1 [-Filter <regex>] [-Tag <name>]
param(
  [string]$Filter = '',
  [string]$Tag = 'all'
)
$ErrorActionPreference = 'Stop'
$repo  = 'C:\Users\<사용자>\Documents\GitHub\OpenMascotAI'
$src   = Join-Path $repo 'OpenMascotAI_Client'
$long  = (Get-Item $env:TEMP).FullName      # long name - $env:TEMP itself is the 8.3 form (<사용자 짧은 이름>): Resources.Load breaks there
$work  = Join-Path $long 'oma-hiyori-editmode'
$proj  = Join-Path $work 'OpenMascotAI_Client'
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe'
if ($proj -like '*~*') { throw "8.3 short path: $proj" }

# One Unity batch run at a time (the user's own interactive editor may stay open - it uses another project).
$busy = @(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object { $_.CommandLine -like '*-batchmode*' })
if ($busy.Count -gt 0) { throw "Another Unity batch run is active (pid $($busy[0].ProcessId)) - wait for it." }
New-Item -ItemType Directory -Force -Path $work | Out-Null

# Copy the project. Never copy Builds/. Library is copied once (first run) and then kept as the copy's own.
$xd = @((Join-Path $src 'Builds'), (Join-Path $src 'Temp'), (Join-Path $src 'Logs'), (Join-Path $src 'obj'), (Join-Path $src 'UserSettings'))
if (Test-Path -LiteralPath (Join-Path $proj 'Library')) { $xd += (Join-Path $src 'Library') }
& robocopy $src $proj /MIR /MT:4 /XD @xd /R:1 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE)" }
if (-not (Test-Path -LiteralPath (Join-Path $proj 'CharacterPacks\hiyori\lucia.character.json'))) { Write-Host 'note: CharacterPacks\hiyori is missing in the copy' }

# Give the copy its own product name so tests never touch the user's LocalLow folder or PlayerPrefs key.
$ps = Join-Path $proj 'ProjectSettings\ProjectSettings.asset'
$t = [IO.File]::ReadAllText($ps)
$u = $t -replace '(?m)^  productName: .*$', '  productName: OpenMascotAI EditMode Check'
[IO.File]::WriteAllText($ps, $u, (New-Object Text.UTF8Encoding $false))
if ([IO.File]::ReadAllText($ps) -notmatch '(?m)^  productName: OpenMascotAI EditMode Check$') { throw 'productName rewrite failed' }

$xml = Join-Path $work ("editmode-" + $Tag + ".xml")
$log = Join-Path $work ("editmode-" + $Tag + ".log")
Remove-Item -LiteralPath $xml, $log -ErrorAction SilentlyContinue
$argList = @('-batchmode', '-projectPath', ('"' + $proj + '"'), '-runTests', '-testPlatform', 'EditMode',
             '-testResults', ('"' + $xml + '"'), '-logFile', ('"' + $log + '"'))
if ($Filter) { $argList += @('-testFilter', ('"' + $Filter + '"')) }
$p = Start-Process -FilePath $unity -ArgumentList $argList -PassThru -WindowStyle Hidden
try { $p.ProcessorAffinity = [IntPtr]0xF; $p.PriorityClass = [System.Diagnostics.ProcessPriorityClass]::BelowNormal } catch { Write-Host "affinity/priority not set: $_" }
if (-not $p.WaitForExit(120 * 60000)) { Stop-Process -Id $p.Id -Force; throw 'Unity timed out (120 min)' }
"unity exit code $($p.ExitCode)"

Select-String -LiteralPath $log -Pattern 'error CS\d+' | Select-Object -First 20 | ForEach-Object { $_.Line }
if (-not (Test-Path -LiteralPath $xml)) { throw "No result xml (compile error?) - see $log" }
[xml]$r = Get-Content -LiteralPath $xml -Encoding UTF8
$run = $r.'test-run'
"total=$($run.total) passed=$($run.passed) failed=$($run.failed) skipped=$($run.skipped)"
if ([int]$run.total -eq 0) { throw 'The filter matched no test.' }
$r.SelectNodes("//test-case[@result='Failed']") | ForEach-Object { 'FAILED ' + $_.GetAttribute('fullname') }
"xml: $xml"
"log: $log"
```

- [ ] **Step 4: 문법만 확인(Unity는 띄우지 않는다)**

Run(PowerShell):
```powershell
$f = 'C:\Users\<사용자>\AppData\Local\Temp\oma-hiyori-tools\run-editmode.ps1'; $t = $null; $e = $null
[void][System.Management.Automation.Language.Parser]::ParseFile($f, [ref]$t, [ref]$e); "parse errors: $($e.Count)"
[bool]([IO.File]::ReadAllBytes($f) | Where-Object { $_ -gt 127 })
```
Expected: `parse errors: 0`, `False`(ASCII뿐). 커밋 없음(저장소 밖 파일).

> **EditMode 실행 방법(이 계획의 모든 'EditMode' 단계 — 오케스트레이터)**: PowerShell 도구에서 `run_in_background` 로
> `powershell -NoProfile -ExecutionPolicy Bypass -File C:\Users\<사용자>\AppData\Local\Temp\oma-hiyori-tools\run-editmode.ps1 -Filter '<정규식>' -Tag <이름>`.
> `-Filter` 는 Unity `-testFilter`(테스트 전체 이름에 맞추는 정규식)로 넘어간다. 필터가 아무 시험도 고르지 못하면 스크립트가 `The filter matched no test.` 로 멈춘다 — 그때는 `-Filter` 없이 전체로 돌리고 같은 기대값에 알려진 실패 `OrtUnityEnvTest.GetOrtLibPathExists` 하나를 더해 읽는다. 첫 실행은 Library(수 GB)를 복사하느라 오래 걸린다. 결과 XML은 `(Get-Item $env:TEMP).FullName\oma-hiyori-editmode\editmode-<Tag>.xml`.

---

### Task 1: 히요리 동봉 팩 만들기(git 밖)

**Files:**
- Create(저장소 밖): `TOOLS\make_hiyori_pack.py`
- Create(git 밖 — `CharacterPacks/` 는 `.gitignore` 대상): `OpenMascotAI_Client/CharacterPacks/hiyori/`(50개 파일, 8.6MB)

- [ ] **Step 1: 복사 스크립트 쓰기**

Write 도구로 `C:\Users\<사용자>\AppData\Local\Temp\oma-hiyori-tools\make_hiyori_pack.py`:

```python
"""히요리 동봉 팩 만들기 — 사용자 빌드의 Characters/hiyori를 CharacterPacks/hiyori로 복사하고 매니페스트 displayName만 바꾼다.

원본은 읽기만 한다. 임시 폴더에 복사·수정한 뒤 이름 바꾸기로 한 번에 놓는다(중간에 죽어도 반쯤 된 hiyori 폴더가 남지 않는다).
대상 폴더가 이미 있으면 아무것도 하지 않고 멈춘다(덮어쓰지 않는다).
사용: python make_hiyori_pack.py <원본 폴더> <CharacterPacks 폴더>
"""
import hashlib
import json
import os
import shutil
import sys

MANIFEST = "lucia.character.json"          # 모든 캐릭터 공통 파일 이름(CharacterManifest.FileName)
OLD = b'"displayName": "hiyori_free_t08",'
NEW = '"displayName": "히요리",'.encode("utf-8")


def tree_digest(root):
    """상대 경로 → sha256 (원본이 바뀌지 않았는지 대조용)."""
    out = {}
    for d, _, files in os.walk(root):
        for f in files:
            p = os.path.join(d, f)
            with open(p, "rb") as fh:
                out[os.path.relpath(p, root).replace("\\", "/")] = hashlib.sha256(fh.read()).hexdigest()
    return out


def main(src, packs):
    dst = os.path.join(packs, "hiyori")
    if not os.path.isfile(os.path.join(src, MANIFEST)):
        sys.exit(f"원본 매니페스트가 없습니다: {os.path.join(src, MANIFEST)}")
    if os.path.exists(dst):
        sys.exit(f"이미 있습니다 — 덮어쓰지 않고 멈춥니다: {dst}")
    before = tree_digest(src)
    tmp = os.path.join(packs, f".hiyori.tmp-{os.getpid()}")
    shutil.copytree(src, tmp)
    mp = os.path.join(tmp, MANIFEST)
    with open(mp, "rb") as fh:
        raw = fh.read()
    if raw.count(OLD) != 1:
        shutil.rmtree(tmp)
        sys.exit("매니페스트에서 바꿀 줄이 정확히 하나가 아닙니다 — 멈춥니다")
    new_raw = raw.replace(OLD, NEW)
    with open(mp + ".tmp", "wb") as fh:
        fh.write(new_raw)
    os.replace(mp + ".tmp", mp)
    os.rename(tmp, dst)
    after = tree_digest(src)
    assert before == after, "원본이 바뀌었습니다"
    got = tree_digest(dst)
    assert set(got) == set(before), "파일 목록이 원본과 다릅니다"
    diff = sorted(k for k in got if got[k] != before[k])
    assert diff == [MANIFEST], diff
    data = json.loads(new_raw.decode("utf-8"))
    assert data["displayName"] == "히요리" and data["model3"] == "hiyori_free_t08.model3.json"
    assert os.path.isfile(os.path.join(dst, data["model3"]))
    assert b"\r" not in new_raw and not new_raw.startswith(b"\xef\xbb\xbf")
    print(f"완료: {dst} — 파일 {len(got)}개, 바뀐 파일 {diff}")


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2])
```

- [ ] **Step 2: 실행**

Run(Bash, 저장소 루트):
```bash
PY=/c/Users/<사용자>/.conda/envs/projectLucia/python.exe
$PY -X utf8 /c/Users/<사용자>/AppData/Local/Temp/oma-hiyori-tools/make_hiyori_pack.py \
  'C:\Users\<사용자>\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client\Builds\Characters\hiyori' \
  'C:\Users\<사용자>\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client\CharacterPacks'
```
Expected: `완료: …\CharacterPacks\hiyori — 파일 50개, 바뀐 파일 ['lucia.character.json']`.

- [ ] **Step 3: 확인**

Run(Bash, 저장소 루트):
```bash
ls OpenMascotAI_Client/CharacterPacks/
diff OpenMascotAI_Client/Builds/Characters/hiyori/lucia.character.json OpenMascotAI_Client/CharacterPacks/hiyori/lucia.character.json
git status --short
git check-ignore -v OpenMascotAI_Client/CharacterPacks/hiyori/lucia.character.json
```
Expected: `DefaultVrma  Lucia  RadDoll  hiyori`(Lucia 그대로), diff는 `"displayName": "hiyori_free_t08",` → `"displayName": "히요리",` 한 줄뿐, `git status` 변화 없음, `check-ignore` 는 `.gitignore:58:/OpenMascotAI_Client/CharacterPacks/` 를 가리킨다. 커밋 없음(git 밖).

---

### Task 2: 캐릭터 시험 정리 — 루시아 고유 시험은 루시아 팩, 기본값 시험은 기본 팩

기본값은 아직 `"Lucia"` 다. 이 Task의 시험은 **지금도 바꾼 뒤에도 통과해야 한다**. 실제 루시아 모델의 수치(표정 4개·`talk.exp3.json`·`멜리사3.moc3`·물리 파라미터 Param16 등)를 보는 시험은 `lib.EnsureDefault` + `lib.Get(CharacterPaths.DefaultId)` 로 열고 있어서, 기본값이 히요리로 바뀌면 히요리를 열어 깨진다. 그런 시험은 루시아 팩을 직접 복사해 연다. 기본 캐릭터의 동작(복사·되돌리기·삭제 금지·맨 앞 정렬·폴백)을 보는 시험은 `CharacterPaths.DefaultId` 를 따라가게 한다.

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharactersAssemblySmokeTests.cs`(통째)
- Modify: `…/Characters/CharacterLoaderTests.cs`
- Modify: `…/Characters/CharacterLoaderRebuildTests.cs:18-20`
- Modify: `…/Characters/ExpressionEyeSimTests.cs:35-37`
- Modify: `…/Characters/MotionPhysicsOwnershipTests.cs:32-34`
- Modify: `…/Characters/CharacterLibraryTests.cs`
- Modify: `…/Characters/CharacterHostTests.cs`(통째)
- Modify: `…/Characters/CharacterUiModelTests.cs:258-260`
- Modify: `…/Characters/CharacterCorpusSmokeTests.cs:86-89`

(`…` = `OpenMascotAI_Client/Assets/Tests/EditMode`)

그대로 두는 시험(루시아 팩을 이미 직접 열거나 `"Lucia"` 를 임의의 이름으로만 쓴다): `CharacterManifestTests`·`Model3ReaderTests`·`MotionClipDataTests`·`CharacterSilhouetteTests`·`Live2DFaceAnchorTests`·`VrmLoaderTests`·`VrmaClipTests`·`VrmMotionSetStreamingTests`·`CharacterAutoMapperTests`·`Live2DAutoSetTests`, 그리고 `Audio/WakeNameMatcherTests`·`Layout/CallNameHintTests`(이름 판정·안내 글의 임의 이름)·`Notifications/SelfToastFilterTests`(알림 제목 임의 이름)·`Settings/SettingsServiceTests`(`"Lucia"` 행은 v1·옛 PlayerPrefs 이관 결과 — Task 3의 `LegacyDefaultId` 로 그대로 통과)·`Intro/UpdateApplierTests`·`Intro/UpdatePlanTests`(경로 규칙의 임의 폴더).

- [ ] **Step 1: 팩 도우미 — `LuciaPack` 에 id·복사, 새 `DefaultPack`**

`OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharactersAssemblySmokeTests.cs` 를 통째로 아래로 바꾼다(LF, BOM 없음):

```csharp
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>테스트 공용: 루시아 팩(CharacterPacks/Lucia) 경로·복사. 기본 캐릭터가 히요리로 바뀐 뒤(2026-12-02)에도 루시아 모델 고유 수치
    /// (표정 수·물리 파라미터·moc3 파일 이름 등)를 보는 시험은 이 팩을 직접 연다 — 팩은 사용자 개인 빌드용으로 디스크에 남아 있다. 없으면 Ignore.</summary>
    public static class LuciaPack
    {
        /// <summary>루시아 팩 폴더 이름 = 캐릭터 id(옛 기본 캐릭터).</summary>
        public const string Id = "Lucia";
        public static string ProjectRoot => Directory.GetParent(Application.dataPath).FullName;
        public static string Dir => Path.Combine(ProjectRoot, "CharacterPacks", Id);
        public static string PackRoot => Path.Combine(ProjectRoot, "CharacterPacks");
        public static void RequireOrIgnore()
        {
            if (!File.Exists(Path.Combine(Dir, "lucia.character.json")))
                Assert.Ignore("CharacterPacks/Lucia 동봉 원본이 없어 건너뜀 (Task 1 참조)");
        }

        /// <summary>루시아 팩을 runtimeRoot/Lucia로 복사한다(이미 있으면 그대로) — 원본 폴더에 매니페스트를 쓰지 않으려고 사본을 연다.</summary>
        public static void CopyTo(string runtimeRoot)
        {
            var dst = Path.Combine(runtimeRoot, Id);
            if (!Directory.Exists(dst)) CharacterLibrary.CopyDirectory(Dir, dst);
        }

        /// <summary>루시아 팩을 runtimeRoot로 복사하고 그 캐릭터 항목을 돌려준다.</summary>
        public static CharacterEntry Stage(string runtimeRoot)
        {
            CopyTo(runtimeRoot);
            var entry = new CharacterLibrary(runtimeRoot, PackRoot).Get(Id);
            Assert.IsNotNull(entry, "CharacterPacks/Lucia를 캐릭터로 읽지 못함");
            return entry;
        }
    }

    /// <summary>테스트 공용: 동봉 기본 캐릭터 팩(CharacterPacks/&lt;CharacterPaths.DefaultId&gt;) — 기본값을 따라가는 시험(라이브러리·호스트·코퍼스)이 쓴다.
    /// 없으면 Ignore(히요리 팩은 git 밖 — 계획 2026-12-02-hiyori-default-character Task 1이 만든다).</summary>
    public static class DefaultPack
    {
        public static string Dir => Path.Combine(LuciaPack.PackRoot, CharacterPaths.DefaultId);
        public static void RequireOrIgnore()
        {
            if (!File.Exists(Path.Combine(Dir, CharacterManifest.FileName)))
                Assert.Ignore($"CharacterPacks/{CharacterPaths.DefaultId} 동봉 원본이 없어 건너뜀");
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

- [ ] **Step 2: `CharacterLoaderTests` — 루시아 팩을 직접 연다**

`OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterLoaderTests.cs` 에 Edit 도구로 **이 순서대로**(앞 세 개는 덩어리, 뒤 넷은 `replace_all`):

(1) old:
```csharp
        LoadedCharacter LoadLucia()
        {
            var lib = new CharacterLibrary(_runtime, LuciaPack.PackRoot);
            Assert.IsTrue(lib.EnsureDefault(out var err), err);
            var entry = lib.Get(CharacterPaths.DefaultId);
```
new:
```csharp
        LoadedCharacter LoadLucia()
        {
            var entry = LuciaPack.Stage(_runtime);
```

(2) old:
```csharp
        public void Lucia_LoadAsync_ManualMoveNext_LoadsLikeSync()
        {
            var lib = new CharacterLibrary(_runtime, LuciaPack.PackRoot);
            Assert.IsTrue(lib.EnsureDefault(out var err), err);
            var entry = lib.Get(CharacterPaths.DefaultId);
```
new:
```csharp
        public void Lucia_LoadAsync_ManualMoveNext_LoadsLikeSync()
        {
            var entry = LuciaPack.Stage(_runtime);
```

(3) old:
```csharp
            var lib = new CharacterLibrary(_runtime, LuciaPack.PackRoot);
            Assert.IsTrue(lib.EnsureDefault(out var err), err);
            var dir = lib.DirOf(CharacterPaths.DefaultId);   // = <_runtime>/Lucia
```
new:
```csharp
            LuciaPack.CopyTo(_runtime);
            var lib = new CharacterLibrary(_runtime, LuciaPack.PackRoot);
            string err;
            var dir = lib.DirOf(LuciaPack.Id);   // = <_runtime>/Lucia
```

(4) `replace_all`: `lib.EnsureDefault(out _);` → `LuciaPack.CopyTo(_runtime);`(MissingMoc·CorruptMoc 두 곳)

(5) `replace_all`: `lib.Get(CharacterPaths.DefaultId)` → `lib.Get(LuciaPack.Id)`(MissingMoc 한 곳·CorruptMoc 두 곳·EmotionImages 한 곳)

(6) `replace_all`: `Path.Combine(_runtime, "Lucia", "멜리사3.moc3")` → `Path.Combine(_runtime, LuciaPack.Id, "멜리사3.moc3")`(두 곳)

(7) `replace_all`: `Assert.AreEqual(CharacterPaths.DefaultId, ` → `Assert.AreEqual(LuciaPack.Id, `(`root.name`·`result.Root.name` 두 곳)

확인: `grep -n "CharacterPaths.DefaultId\|EnsureDefault" OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterLoaderTests.cs` → 출력 없음.

- [ ] **Step 3: 셋업에서 루시아를 여는 시험 셋**

`CharacterLoaderRebuildTests.cs`·`ExpressionEyeSimTests.cs`·`MotionPhysicsOwnershipTests.cs`(모두 `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/`) 각각에서 같은 세 줄을 Edit 한다.

old(세 파일 모두 같은 글):
```csharp
            var lib = new CharacterLibrary(_runtime, LuciaPack.PackRoot);
            Assert.IsTrue(lib.EnsureDefault(out var err), err);
            Assert.IsTrue(CharacterLoader.TryLoadSync(lib.Get(CharacterPaths.DefaultId), new LoaderContext { Parent = _parent.transform }, out _c, out err), err);
```
new:
```csharp
            Assert.IsTrue(CharacterLoader.TryLoadSync(LuciaPack.Stage(_runtime), new LoaderContext { Parent = _parent.transform }, out _c, out var err), err);
```
(`err` 은 세 파일 모두 이 줄 뒤에서 쓰지 않는다.)

- [ ] **Step 4: `CharacterLibraryTests` — 기본 캐릭터를 `CharacterPaths.DefaultId` 로 따라가기**

`OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterLibraryTests.cs` 에 Edit 도구로 이 순서대로. 가짜 기본 팩의 파일 이름·표시 이름(`lucia`·`"Lucia"`)은 임의의 값이라 그대로 둔다. 가져오기 시험의 원본 폴더 `Hiyori` 는 `Mao` 로 바꾼다 — 새 기본 폴더 `hiyori` 와 윈도우에서 대소문자 없이 겹쳐 첫 가져오기부터 `_2` 가 붙기 때문이다.

(1) old:
```csharp
    public class CharacterLibraryTests
    {
        string _root, _runtime, _packs, _external;
```
new:
```csharp
    public class CharacterLibraryTests
    {
        /// <summary>동봉 기본 캐릭터 id(폴더 이름) — 기본값이 바뀌어도(2026-12-02 Lucia → hiyori) 이 시험들은 기본 캐릭터를 따라간다.</summary>
        const string D = CharacterPaths.DefaultId;
        string _root, _runtime, _packs, _external;
```

(2) old:
```csharp
            WriteFake(Path.Combine(_packs, "Lucia"), "lucia");
            new CharacterManifest { displayName = "Lucia", model3 = "lucia.model3.json" }.Save(Path.Combine(_packs, "Lucia"));
```
new:
```csharp
            WriteFake(Path.Combine(_packs, D), "lucia");
            new CharacterManifest { displayName = "Lucia", model3 = "lucia.model3.json" }.Save(Path.Combine(_packs, D));
```

(3) `replace_all`: `Path.Combine(_runtime, "Lucia"` → `Path.Combine(_runtime, D`(아홉 곳)

(4) old: `            Directory.Delete(Path.Combine(_packs, "Lucia"), true);`
new: `            Directory.Delete(Path.Combine(_packs, D), true);`

(5) old:
```csharp
            WriteFake(Path.Combine(_runtime, "Aaa"), "a");           // 서수 정렬상 "Lucia"보다 앞선다
            Directory.CreateDirectory(Path.Combine(_runtime, "Empty"));
            var entries = lib.Scan();
            CollectionAssert.AreEquivalent(new[] { "Lucia", "Manual", "Aaa" }, entries.Select(e => e.Id));
            Assert.AreEqual("Lucia", entries[0].Id);   // 기본 캐릭터는 서수 정렬과 무관하게 항상 맨 앞
```
new:
```csharp
            WriteFake(Path.Combine(_runtime, "Aaa"), "a");           // 서수 정렬상 기본 캐릭터 폴더("Lucia"·"hiyori")보다 앞선다
            Directory.CreateDirectory(Path.Combine(_runtime, "Empty"));
            var entries = lib.Scan();
            CollectionAssert.AreEquivalent(new[] { D, "Manual", "Aaa" }, entries.Select(e => e.Id));
            Assert.AreEqual(D, entries[0].Id);   // 기본 캐릭터는 서수 정렬과 무관하게 항상 맨 앞
```

(6) old:
```csharp
            var src = Path.Combine(_external, "Hiyori"); WriteFake(src, "hiyori");
            var r1 = lib.Import(Path.Combine(src, "hiyori.model3.json"));
            Assert.IsTrue(r1.Success, r1.Error);
            Assert.AreEqual("Hiyori", r1.Entry.Id);
            Assert.IsTrue(File.Exists(Path.Combine(_runtime, "Hiyori", "tex", "t.png")));
            Assert.AreEqual("hiyori", r1.Entry.Manifest.displayName);
            var r2 = lib.Import(Path.Combine(src, "hiyori.model3.json"));
            Assert.IsTrue(r2.Success, r2.Error);
            Assert.AreEqual("Hiyori_2", r2.Entry.Id);
```
new:
```csharp
            // 가져올 폴더 이름은 기본 캐릭터 폴더(hiyori)와 겹치지 않게 — 윈도우 폴더는 대소문자를 가리지 않아 'Hiyori'면 첫 가져오기부터 _2가 붙는다.
            var src = Path.Combine(_external, "Mao"); WriteFake(src, "mao");
            var r1 = lib.Import(Path.Combine(src, "mao.model3.json"));
            Assert.IsTrue(r1.Success, r1.Error);
            Assert.AreEqual("Mao", r1.Entry.Id);
            Assert.IsTrue(File.Exists(Path.Combine(_runtime, "Mao", "tex", "t.png")));
            Assert.AreEqual("mao", r1.Entry.Manifest.displayName);
            var r2 = lib.Import(Path.Combine(src, "mao.model3.json"));
            Assert.IsTrue(r2.Success, r2.Error);
            Assert.AreEqual("Mao_2", r2.Entry.Id);
```

(7) old: `            Assert.IsFalse(lib.Delete("lucia", out err));   // 기본 ID 비교는 대소문자 무관`
new: `            Assert.IsFalse(lib.Delete(D.ToUpperInvariant(), out err));   // 기본 ID 비교는 대소문자 무관`

(8) `replace_all`: `lib.Get("Lucia")` → `lib.Get(D)`(세 곳)

(9) old: `            Assert.AreEqual("Lucia", Path.GetFileName(e.Dir));`
new: `            Assert.AreEqual(D, Path.GetFileName(e.Dir));`

(10) old:
```csharp
            var src = Path.Combine(_external, "Hiyori"); WriteFake(src, "hiyori");
            Assert.IsTrue(lib.ValidateImport(Path.Combine(src, "hiyori.model3.json"), out var plan, out var err), err);
            Assert.AreEqual("Hiyori", plan.Id);
            CharacterLibrary.CopyDirectory(plan.SourceDir, plan.DestinationDir);
            var r = lib.FinishImport(plan);
            Assert.IsTrue(r.Success, r.Error);
            Assert.AreEqual("Hiyori", r.Entry.Id);
            Assert.AreEqual("hiyori", r.Entry.Manifest.displayName);
```
new:
```csharp
            var src = Path.Combine(_external, "Mao"); WriteFake(src, "mao");
            Assert.IsTrue(lib.ValidateImport(Path.Combine(src, "mao.model3.json"), out var plan, out var err), err);
            Assert.AreEqual("Mao", plan.Id);
            CharacterLibrary.CopyDirectory(plan.SourceDir, plan.DestinationDir);
            var r = lib.FinishImport(plan);
            Assert.IsTrue(r.Success, r.Error);
            Assert.AreEqual("Mao", r.Entry.Id);
            Assert.AreEqual("mao", r.Entry.Manifest.displayName);
```

(11) old:
```csharp
            // 결정 G3(P23): 새로 가져오는 Live2D 캐릭터의 텍스처 기본은 4096 축소 — 매니페스트에 명시해 저장한다.
            var lib = Lib(); lib.EnsureDefault(out _);
            var src = Path.Combine(_external, "Hiyori"); WriteFake(src, "hiyori");
            Assert.IsTrue(lib.ValidateImport(Path.Combine(src, "hiyori.model3.json"), out var plan, out var err), err);
```
new:
```csharp
            // 결정 G3(P23): 새로 가져오는 Live2D 캐릭터의 텍스처 기본은 4096 축소 — 매니페스트에 명시해 저장한다.
            var lib = Lib(); lib.EnsureDefault(out _);
            var src = Path.Combine(_external, "Mao"); WriteFake(src, "mao");
            Assert.IsTrue(lib.ValidateImport(Path.Combine(src, "mao.model3.json"), out var plan, out var err), err);
```

확인: `grep -n '"Lucia"\|"Hiyori\|"hiyori' OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterLibraryTests.cs` → 세 줄뿐 — SetUp의 `displayName = "Lucia"`, Scan 시험의 주석 `("Lucia"·"hiyori")`, `IsBroadFolder` 시험의 `Path.Combine(desktop, "Hiyori")`(2026-12-02 스크래치 사본에서 이 편집 순서를 적용해 확인했다).

- [ ] **Step 5: `CharacterHostTests` — 기본 캐릭터를 따라가기**

`OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterHostTests.cs` 를 통째로 아래로 바꾼다(LF, BOM 없음). 바뀐 것: SetUp이 기본 팩을 요구, `"Lucia"` 단정 → `CharacterPaths.DefaultId`, 복제 캐릭터는 기본 캐릭터 폴더를 복사하고 그 매니페스트의 `model3` 파일을 가져온다(루시아 `멜리사3.model3.json`·히요리 `hiyori_free_t08.model3.json` 어느 쪽이든), 시험 이름 둘에서 `Lucia` 를 뺀다.

```csharp
using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using OpenMascotAI.Settings;
using UnityEngine;
using UnityEngine.TestTools;

namespace OpenMascotAI.Characters.Tests
{
    public class CharacterHostTests
    {
        string _runtime; GameObject _go; CharacterHost _host;

        [SetUp]
        public void SetUp()
        {
            DefaultPack.RequireOrIgnore();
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
            UnityEngine.Object.DestroyImmediate(_go);   // using System과의 'Object' 모호성 회피
            SettingsService.ResetForTests();
            if (Directory.Exists(_runtime)) Directory.Delete(_runtime, true);
        }

        /// <summary>기본 캐릭터 폴더를 복제해 가져오기 경로로 두 번째 캐릭터를 등록한다(매니페스트를 지워 자동 매핑을 태운다).</summary>
        ImportResult ImportCloneOfDefault(string cloneName)
        {
            var clone = Path.Combine(_runtime, cloneName);
            CharacterLibrary.CopyDirectory(Path.Combine(_runtime, "Characters", CharacterPaths.DefaultId), clone);
            var model3 = _host.Current.Manifest.model3;   // 루시아면 멜리사3.model3.json, 히요리면 hiyori_free_t08.model3.json
            File.Delete(Path.Combine(clone, CharacterManifest.FileName));
            return _host.Library.Import(Path.Combine(clone, model3));
        }

        [Test]
        public void Initialize_LoadsCurrentId_DefaultCharacter_AndRaisesEvent()
        {
            int raised = 0; LoadedCharacter got = null;
            _host.CharacterChanged += c => { raised++; got = c; };
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, LuciaPack.PackRoot);
            Assert.IsNotNull(_host.Current);
            Assert.AreEqual(CharacterPaths.DefaultId, _host.Current.Id);
            Assert.AreEqual(1, raised);
            Assert.AreSame(_host.Current, got);
            Assert.AreEqual(CharacterPaths.DefaultId, SettingsService.Current.characters.currentId);
            Assert.IsTrue(Directory.Exists(Path.Combine(_runtime, "Characters", CharacterPaths.DefaultId)));
        }

        [Test]
        public void Initialize_UnknownCurrentId_FallsBackToDefault()
        {
            SettingsService.Current.characters.currentId = "Nope";
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, LuciaPack.PackRoot);
            Assert.AreEqual(CharacterPaths.DefaultId, _host.Current.Id);
            Assert.AreEqual(CharacterPaths.DefaultId, SettingsService.Current.characters.currentId);
        }

        [Test]
        public void SwitchToSync_ReplacesModel_DisposesPrevious_SavesCurrentId()
        {
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, LuciaPack.PackRoot);
            // 두 번째 캐릭터 = 기본 캐릭터 복제(가져오기 경로로 등록)
            var imported = ImportCloneOfDefault("Clone");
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
        public void CharacterChanged_HandlerThrows_OtherHandlersStillRun()
        {
            LogAssert.Expect(LogType.Exception, new Regex("핸들러 폭발"));
            bool second = false;
            _host.CharacterChanged += _ => throw new InvalidOperationException("핸들러 폭발");
            _host.CharacterChanged += _ => second = true;
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, LuciaPack.PackRoot);
            Assert.IsNotNull(_host.Current, "핸들러 예외가 로드 자체를 되돌리면 안 된다");
            Assert.IsTrue(second, "앞 핸들러의 예외가 뒤 핸들러를 막으면 안 된다");
        }

        [Test]
        public void Shutdown_ClearsCurrentAndUnlocksLoading()
        {
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, LuciaPack.PackRoot);
            _host.Shutdown();
            Assert.IsNull(_host.Current);
            Assert.IsFalse(_host.IsLoading);
            _host.Shutdown();   // 멱등 — 두 번 불러도 안전
            Assert.IsNull(_host.Current);
        }

        [Test]
        public void SwitchToSync_Failure_KeepsCurrent()
        {
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, LuciaPack.PackRoot);
            var before = _host.Current;
            Assert.IsFalse(_host.SwitchToSync("Missing", out var err));
            Assert.IsNotEmpty(err);
            Assert.AreSame(before, _host.Current);
            Assert.AreEqual(CharacterPaths.DefaultId, SettingsService.Current.characters.currentId);
        }

        /// <summary>
        /// 부팅 Adopt는 저장된 id를 그대로 다시 싣는 게 보통이다 — 같은 값이면 settings.json을 다시 쓰지 않는다.
        /// </summary>
        [Test]
        public void Initialize_DoesNotRewriteSettings_WhenCurrentIdUnchanged()
        {
            SettingsService.Current.characters.currentId = CharacterPaths.DefaultId;
            Assert.IsTrue(SettingsService.Save());
            var path = SettingsService.FilePath;
            var before = File.GetLastWriteTimeUtc(path);
            System.Threading.Thread.Sleep(30);
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, LuciaPack.PackRoot);
            Assert.AreEqual(CharacterPaths.DefaultId, _host.Current.Id);
            Assert.AreEqual(before, File.GetLastWriteTimeUtc(path), "currentId가 같으면 부팅 Adopt가 settings.json을 다시 쓰지 않는다");
        }

        /// <summary>id가 실제로 바뀌면 저장은 일어난다(생략 최적화가 교체를 잃어버리면 안 된다).</summary>
        [Test]
        public void SwitchToSync_DifferentId_WritesSettings()
        {
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, LuciaPack.PackRoot);
            var imported = ImportCloneOfDefault("Clone2");
            Assert.IsTrue(imported.Success, imported.Error);
            Assert.IsTrue(SettingsService.Save());
            var before = File.GetLastWriteTimeUtc(SettingsService.FilePath);
            System.Threading.Thread.Sleep(30);
            Assert.IsTrue(_host.SwitchToSync(imported.Entry.Id, out var err), err);
            Assert.AreNotEqual(before, File.GetLastWriteTimeUtc(SettingsService.FilePath));
            Assert.AreEqual(imported.Entry.Id, SettingsService.Current.characters.currentId);
        }

        [Test]
        public void NotifyEmotionImageChanged_RaisesPerHandler_IsolatesExceptions()
        {
            var got = new System.Collections.Generic.List<string>();
            _host.EmotionImageChanged += s => got.Add("a:" + s);
            _host.EmotionImageChanged += s => throw new InvalidOperationException("boom");
            _host.EmotionImageChanged += s => got.Add("b:" + s);
            LogAssert.Expect(LogType.Exception, new Regex("boom"));
            _host.NotifyEmotionImageChanged(EmotionImageSlots.Happy);
            CollectionAssert.AreEqual(new[] { "a:Happy", "b:Happy" }, got);
            // 널을 넘겨도 발행 경로 자체는 죽지 않는다 — 구독된 폭발 핸들러는 여전히 던지므로(핸들러가 걸러야 하는 값이다) 동일하게 격리·로그된다.
            LogAssert.Expect(LogType.Exception, new Regex("boom"));
            _host.NotifyEmotionImageChanged(null);
        }
    }
}
```

- [ ] **Step 6: `CharacterUiModelTests` — 기본 id 대소문자 비교가 살아 있게**

`OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs` old:
```csharp
            Assert.IsFalse(CharacterUiModel.CanOfferDeleteAfterLoadFailure(CharacterPaths.DefaultId, "Hiyori"), "기본 캐릭터는 지우지 않는다");
            Assert.IsFalse(CharacterUiModel.CanOfferDeleteAfterLoadFailure(CharacterPaths.DefaultId.ToLowerInvariant(), "Hiyori"));
            Assert.IsFalse(CharacterUiModel.CanOfferDeleteAfterLoadFailure("Hiyori", "hiyori"), "지금 떠 있는 캐릭터는 [삭제]가 맡는다");
```
new:
```csharp
            Assert.IsFalse(CharacterUiModel.CanOfferDeleteAfterLoadFailure(CharacterPaths.DefaultId, "Mao"), "기본 캐릭터는 지우지 않는다");
            Assert.IsFalse(CharacterUiModel.CanOfferDeleteAfterLoadFailure(CharacterPaths.DefaultId.ToUpperInvariant(), "Mao"), "기본 id 비교는 대소문자 무관");
            Assert.IsFalse(CharacterUiModel.CanOfferDeleteAfterLoadFailure("Mao", "mao"), "지금 떠 있는 캐릭터는 [삭제]가 맡는다");
```
(기본 id가 소문자 `hiyori` 가 되면 `ToLowerInvariant()` 는 같은 글이라 대소문자 시험이 사라지고, 지금 캐릭터 이름 `Hiyori` 는 기본 id와 겹쳐 두 번째 줄의 뜻이 흐려진다.)

- [ ] **Step 7: `CharacterCorpusSmokeTests` — 기본 팩을 요구**

`OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterCorpusSmokeTests.cs` old:
```csharp
            LuciaPack.RequireOrIgnore();
            var ids = PackIds().ToList();
            TestContext.Out.WriteLine("코퍼스: " + string.Join(", ", ids));
            Assert.IsTrue(ids.Contains(CharacterPaths.DefaultId), "기본 캐릭터(Lucia)는 항상 코퍼스에 있어야 한다");
```
new:
```csharp
            DefaultPack.RequireOrIgnore();
            var ids = PackIds().ToList();
            TestContext.Out.WriteLine("코퍼스: " + string.Join(", ", ids));
            Assert.IsTrue(ids.Contains(CharacterPaths.DefaultId), $"기본 캐릭터({CharacterPaths.DefaultId})는 항상 코퍼스에 있어야 한다");
```
(코퍼스는 `CharacterPacks/` 폴더를 스스로 찾으므로 Task 1 뒤에는 `Pack_Loads_AndReferencedPartsAreWired("hiyori")` 경우가 저절로 생긴다 — 히요리 팩이 실제 로더로 열리는지를 여기서 처음 본다.)

- [ ] **Step 8: EditMode — 캐릭터 시험 전부(기본값은 아직 Lucia)**

Run(오케스트레이터, `run_in_background`): `…\run-editmode.ps1 -Filter 'OpenMascotAI.Characters.Tests' -Tag t2`
Expected: `error CS` 줄 없음, `failed=0`. 결과에 `Pack_Loads_AndReferencedPartsAreWired("hiyori")`·`("Lucia")` 가 둘 다 통과로 있다(`Select-String -Path <xml> -Pattern 'hiyori'`). 실패가 있으면 멈추고 superpowers:systematic-debugging.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharactersAssemblySmokeTests.cs \
        OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterLoaderTests.cs \
        OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterLoaderRebuildTests.cs \
        OpenMascotAI_Client/Assets/Tests/EditMode/Characters/ExpressionEyeSimTests.cs \
        OpenMascotAI_Client/Assets/Tests/EditMode/Characters/MotionPhysicsOwnershipTests.cs \
        OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterLibraryTests.cs \
        OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterHostTests.cs \
        OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs \
        OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharacterCorpusSmokeTests.cs
git commit -m "test(client): 루시아 모델 고유 시험은 루시아 팩을 직접 열고, 기본 캐릭터 시험은 CharacterPaths.DefaultId를 따른다" \
  -m "기본 캐릭터를 히요리로 바꾸기 전 정리 — LuciaPack.Id·CopyTo·Stage, 새 DefaultPack. 가져오기 시험 원본 폴더 Hiyori → Mao(새 기본 폴더 hiyori와 대소문자 없이 겹친다)." \
  -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 3: 캐릭터 앱 기본값을 히요리로

**Files:**
- Modify(시험): `…/Characters/VrmMotionSetTests.cs:10-17`(BOM 있음), `…/Characters/CharactersAssemblySmokeTests.cs`, `…/Settings/CharactersSettingsTests.cs`, `…/Settings/AppSettingsTests.cs:36`, `…/Settings/LegacyMigrationTests.cs:57-66`, `…/Layout/ChatSpeakerNameTests.cs`(통째)
- Modify(코드): `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterPaths.cs:25-26`, `…/Settings/AppSettings.cs:45,67-68,130,566`, `…/Settings/LegacyMigration.cs:84`, `…/Layout/ChatSpeakerName.cs`, `…/AudioBridge/StreamingSampleMic.Pipeline.cs:129`
- Modify(번역 표): `OpenMascotAI_Client/Assets/Resources/Localization/en.json`

- [ ] **Step 1: 허용 목록·기본 id 시험**

`OpenMascotAI_Client/Assets/Tests/EditMode/Characters/VrmMotionSetTests.cs`(UTF-8 BOM — Edit 도구로만) old:
```csharp
        [Test]
        public void ShippedPackDirs_AllowsOnlyDefaultCharacterAndDefaultVrma()
        {
            Assert.IsTrue(CharacterPaths.ShouldShipPackDir("Lucia"));
            Assert.IsTrue(CharacterPaths.ShouldShipPackDir("DefaultVrma"));
            Assert.IsFalse(CharacterPaths.ShouldShipPackDir("RadDoll"));       // 테스트 자산 — 동봉 금지
            Assert.IsFalse(CharacterPaths.ShouldShipPackDir(""));
        }
```
new:
```csharp
        [Test]
        public void ShippedPackDirs_AllowsOnlyDefaultCharacterAndDefaultVrma()
        {
            Assert.IsTrue(CharacterPaths.ShouldShipPackDir("hiyori"));
            Assert.IsTrue(CharacterPaths.ShouldShipPackDir("DefaultVrma"));
            Assert.IsFalse(CharacterPaths.ShouldShipPackDir("Lucia"));        // 사용자 개인 빌드용 — 배포판에 넣지 않는다(스펙 2026-12-02 §3-0)
            Assert.IsFalse(CharacterPaths.ShouldShipPackDir("RadDoll"));       // 테스트 자산 — 동봉 금지
            Assert.IsFalse(CharacterPaths.ShouldShipPackDir(""));
        }

        [Test]
        public void DefaultId_IsLowercaseHiyori_SameAsSettings()
        {
            // 소문자 — 사용자 앱에 이미 있는 Characters/hiyori(가져온 캐릭터, id = 폴더 이름)가 그대로 기본 캐릭터가 된다(스펙 2026-12-02 §3-0).
            Assert.AreEqual("hiyori", CharacterPaths.DefaultId);
            Assert.AreEqual(global::OpenMascotAI.Settings.CharactersSettings.DefaultId, CharacterPaths.DefaultId, "설정의 기본 id와 같아야 한다");
        }
```

- [ ] **Step 2: 동봉 팩 시험**

`OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharactersAssemblySmokeTests.cs` old:
```csharp
            Assert.IsTrue(File.Exists(Path.Combine(LuciaPack.Dir, "lucia.character.json")));
        }
    }
}
```
new:
```csharp
            Assert.IsTrue(File.Exists(Path.Combine(LuciaPack.Dir, "lucia.character.json")));
        }

        [Test]
        public void DefaultPack_IsHiyori_WithKoreanDisplayName()
        {
            DefaultPack.RequireOrIgnore();
            Assert.IsTrue(CharacterManifest.TryLoad(DefaultPack.Dir, out var m, out var err), err);
            Assert.AreEqual("히요리", m.displayName, "동봉 팩 매니페스트의 표시 이름(스펙 2026-12-02 §3-0)");
            Assert.AreEqual("hiyori_free_t08.model3.json", m.model3);
            Assert.IsTrue(File.Exists(Path.Combine(DefaultPack.Dir, m.model3)));
        }
    }
}
```

- [ ] **Step 3: 설정 기본값 시험**

`OpenMascotAI_Client/Assets/Tests/EditMode/Settings/CharactersSettingsTests.cs` 에 Edit 다섯 개.

(1) old:
```csharp
        public void Defaults_Version6_CurrentIsLucia_NoStates()
        {
            var s = new AppSettings();
            Assert.AreEqual(6, s.version);
            Assert.AreEqual("Lucia", s.characters.currentId);
```
new:
```csharp
        public void Defaults_Version6_CurrentIsHiyori_NoStates()
        {
            var s = new AppSettings();
            Assert.AreEqual(6, s.version);
            Assert.AreEqual("hiyori", CharactersSettings.DefaultId, "기본 캐릭터 id는 소문자 hiyori(스펙 2026-12-02 §3-0)");
            Assert.AreEqual("hiyori", s.characters.currentId);
```

(2) old: `            Assert.AreSame(s.CharacterState("Lucia"), s.CurrentCharacterState());`
new: `            Assert.AreSame(s.CharacterState("hiyori"), s.CurrentCharacterState());`

(3) old:
```csharp
            var st = s.FindCharacterState("Lucia");
            Assert.IsNotNull(st);
            Assert.AreEqual(1.25f, st.scaleFactor, 1e-5f);
```
new:
```csharp
            var st = s.FindCharacterState("Lucia");
            Assert.IsNotNull(st);
            Assert.IsNull(s.FindCharacterState("hiyori"), "v1 값은 루시아 시절 값 — 새 기본 캐릭터 행으로 가지 않는다(LegacyDefaultId)");
            Assert.AreEqual(1.25f, st.scaleFactor, 1e-5f);
```

(4) old:
```csharp
            Assert.AreEqual(0, s.characters.states.Count);
            Assert.AreEqual("Lucia", s.characters.currentId);
```
new:
```csharp
            Assert.AreEqual(0, s.characters.states.Count);
            Assert.AreEqual("hiyori", s.characters.currentId);
```

(5) old:
```csharp
            Assert.IsFalse(st.hasPosition);
            Assert.AreEqual("Lucia", s.characters.currentId);
```
new:
```csharp
            Assert.IsFalse(st.hasPosition);
            Assert.AreEqual("hiyori", s.characters.currentId);
```

`UpgradeSchema_V1ToV3_ChainsBothSteps` 의 `FindCharacterState("Lucia")` 는 그대로(v1 승격 결과 — 이제 `LegacyDefaultId` 로 고정된다).

- [ ] **Step 4: 부르는 이름·옛 이관 시험**

`OpenMascotAI_Client/Assets/Tests/EditMode/Settings/AppSettingsTests.cs` old: `            Assert.AreEqual("루시아 발렌타인", s.voice.callName);`
new: `            Assert.AreEqual("히요리", s.voice.callName);`

`OpenMascotAI_Client/Assets/Tests/EditMode/Settings/LegacyMigrationTests.cs` old:
```csharp
            Assert.AreEqual(d.voice.callName, m.voice.callName);
            var lucia = m.FindCharacterState("Lucia");
            Assert.IsNotNull(lucia, "Migrate는 항상 Lucia 상태를 만든다(값이 기본값이어도)");
```
new:
```csharp
            Assert.AreEqual("루시아 발렌타인", m.voice.callName, "옛 PlayerPrefs 이관의 부르는 이름 기본값은 루시아 시절 값 그대로 — 새 설치 기본값(히요리)과 다르다(스펙 2026-12-02 §3-0)");
            var lucia = m.FindCharacterState("Lucia");
            Assert.IsNotNull(lucia, "Migrate는 항상 Lucia 상태를 만든다(값이 기본값이어도)");
            Assert.IsNull(m.FindCharacterState("hiyori"), "옛 위치·크기는 루시아 시절 값 — 새 기본 캐릭터 행으로 가지 않는다(LegacyDefaultId)");
```

- [ ] **Step 5: 대화 기록 이름 시험**

`OpenMascotAI_Client/Assets/Tests/EditMode/Layout/ChatSpeakerNameTests.cs` 를 통째로(LF, BOM 없음):

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Layout/ChatSpeakerNameTests.cs
// 대화 기록 창 어시스턴트 이름(Layout/ChatSpeakerName, 스펙 2026-10-16 character-app-ui §5-5 — 캐릭터 앱 C4a) — 비었거나 기본 이름이면 기본 이름(영어 화면은
// 번역 "Hiyori"), 그 밖의 이름은 사용자 데이터라 그대로. 기본 이름은 2026-12-02부터 히요리(스펙 release-1.0.0 §3-0) — 옛 기본 이름 "루시아 발렌타인"은 이제 사용자 데이터다.
// EN: Assistant display name — the default name (Hiyori) is translated, other names (including the old default) are shown as given.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout.Tests
{
    public class ChatSpeakerNameTests
    {
        [TearDown]
        public void TearDown() => Loc.ResetForTests();

        [Test]
        public void EmptyOrDefaultName_ShowsTheDefaultName()
        {
            Assert.That(ChatSpeakerName.DefaultCharacterName, Is.EqualTo("히요리"));
            Assert.That(ChatSpeakerName.Assistant(null), Is.EqualTo("히요리"));
            Assert.That(ChatSpeakerName.Assistant("   "), Is.EqualTo("히요리"));
            Assert.That(ChatSpeakerName.Assistant(" 히요리 "), Is.EqualTo("히요리"));
        }

        [Test]
        public void OtherNames_AreUserData_ShownAsGiven()
        {
            Assert.That(ChatSpeakerName.Assistant(" 루시아 발렌타인 "), Is.EqualTo("루시아 발렌타인"), "옛 기본 이름도 이제는 사용자 데이터");
            Assert.That(ChatSpeakerName.Assistant("모모세 히요리"), Is.EqualTo("모모세 히요리"));
        }

        [Test]
        public void EnglishScreen_TranslatesOnlyTheDefaultName()
        {
            Assert.That(Loc.Init(Loc.English, "{\"entries\":[{\"ko\":\"히요리\",\"en\":\"Hiyori\",\"ctx\":\"\"},{\"ko\":\"루시아 발렌타인\",\"en\":\"Lucia Valentine\",\"ctx\":\"\"}]}"), Is.True);   // loc-ignore — 테스트 표
            Assert.That(ChatSpeakerName.Assistant(""), Is.EqualTo("Hiyori"));
            Assert.That(ChatSpeakerName.Assistant("히요리"), Is.EqualTo("Hiyori"), "서버가 기본 이름을 그대로 준 경우");
            Assert.That(ChatSpeakerName.Assistant("루시아 발렌타인"), Is.EqualTo("루시아 발렌타인"), "표에 번역이 있어도 기본 이름이 아니면 그대로");
        }
    }
}
```

- [ ] **Step 6: EditMode — 빨간불 확인(코드는 아직 Lucia)**

Run(오케스트레이터, `run_in_background`): `…\run-editmode.ps1 -Filter 'OpenMascotAI.Characters.Tests|OpenMascotAI.Settings.Tests|OpenMascotAI.Layout.Tests' -Tag t3red`
Expected: `error CS` 없음, `failed=10`, 실패 목록이 정확히 아래(순서 무관). 다른 실패가 섞이면 멈춘다.
```
FAILED OpenMascotAI.Characters.Tests.VrmMotionSetTests.ShippedPackDirs_AllowsOnlyDefaultCharacterAndDefaultVrma
FAILED OpenMascotAI.Characters.Tests.VrmMotionSetTests.DefaultId_IsLowercaseHiyori_SameAsSettings
FAILED OpenMascotAI.Characters.Tests.CharactersAssemblySmokeTests.DefaultPack_IsHiyori_WithKoreanDisplayName
FAILED OpenMascotAI.Settings.Tests.CharactersSettingsTests.Defaults_Version6_CurrentIsHiyori_NoStates
FAILED OpenMascotAI.Settings.Tests.CharactersSettingsTests.CharacterState_GetOrCreate_And_Find
FAILED OpenMascotAI.Settings.Tests.CharactersSettingsTests.UpgradeSchema_V1WithoutValues_CreatesNoState_AndIsIdempotent
FAILED OpenMascotAI.Settings.Tests.CharactersSettingsTests.Normalize_FixesNaNInStates_AndEmptyCurrentId
FAILED OpenMascotAI.Settings.Tests.AppSettingsTests.Defaults_MatchLegacyGetPlayerPrefDefaults
FAILED OpenMascotAI.Layout.Tests.ChatSpeakerNameTests.EmptyOrDefaultName_ShowsTheDefaultName
FAILED OpenMascotAI.Layout.Tests.ChatSpeakerNameTests.EnglishScreen_TranslatesOnlyTheDefaultName
```
(회귀 방지로 넣은 단정 — v1·옛 PlayerPrefs가 `"Lucia"` 행으로 가는지, 옛 부르는 이름 기본값 — 은 지금도 통과한다. 아래 구현을 잘못하면 그때 깨진다.)

- [ ] **Step 7: 기본 id — `CharacterPaths`**

`OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterPaths.cs` old:
```csharp
        /// <summary>기본(동봉) 캐릭터 ID = 폴더명. 삭제 불가·폴백 대상.</summary>
        public const string DefaultId = "Lucia";
```
new:
```csharp
        /// <summary>기본(동봉) 캐릭터 ID = 폴더명. 삭제 불가·폴백 대상. 배포판 기본 캐릭터 히요리 — 소문자로 둔다(사용자 앱에 이미 있는
        /// Characters/hiyori가 그대로 기본 캐릭터가 된다, 스펙 2026-12-02 release-1.0.0 §3-0). Settings/CharactersSettings.DefaultId와 같아야 한다.</summary>
        public const string DefaultId = "hiyori";
```
(`ShippedPackDirs = { DefaultId, DefaultVrmaDirName }` 는 고치지 않는다 — 저절로 `hiyori`·`DefaultVrma` 가 된다.)

- [ ] **Step 8: 설정 — 기본 id·옛 id·부르는 이름·v1 승격**

`OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs` 에 Edit 셋.

(1) old:
```csharp
        /// <summary>기본 캐릭터 id — v1 이관·빈 id 폴백에 쓴다.</summary>
        public const string DefaultId = "Lucia";
```
new:
```csharp
        /// <summary>기본 캐릭터 id — 새 설정의 currentId·빈 id 폴백에 쓴다. 배포판 기본 캐릭터 히요리(소문자 — 스펙 2026-12-02 release-1.0.0 §3-0).
        /// Characters/CharacterPaths.DefaultId와 같아야 한다.</summary>
        public const string DefaultId = "hiyori";
        /// <summary>옛 기본 캐릭터 id — v1 설정 승격·옛 PlayerPrefs 이관이 옮기는 위치·크기는 루시아 시절 값이라 새 기본값을 따르지 않고 이 행으로 간다.</summary>
        public const string LegacyDefaultId = "Lucia";
```

(2) old: `        public string callName = "루시아 발렌타인"; // 구 CallName · loc-ignore — 캐릭터 이름`
new: `        public string callName = "히요리"; // 구 CallName · loc-ignore — 캐릭터 이름(기본 캐릭터 히요리, 스펙 2026-12-02 §3-0)`

(3) old: `                    var st = CharacterState(CharactersSettings.DefaultId);`
new: `                    var st = CharacterState(CharactersSettings.LegacyDefaultId);   // 루시아 시절 값 — 새 기본 캐릭터(히요리) 행으로 보내지 않는다`

(4) old: `        /// <summary>캐릭터 id(CharacterManifest의 id, 기본 "Lucia").</summary>`
new: `        /// <summary>캐릭터 id(CharacterManifest의 id — 기본 캐릭터는 CharactersSettings.DefaultId "hiyori").</summary>`
(기본값을 적은 주석이라 값과 함께 바꾼다 — 그 밖의 '루시아' 주석은 손대지 않는다.)

(`CharacterState`·`Normalize` 의 빈 id 폴백(`CharactersSettings.DefaultId`)은 그대로 — 새 기본값을 따르는 것이 맞다. `UpgradeSchema` 요약 주석의 `characters.states["Lucia"]` 도 여전히 맞다.)

- [ ] **Step 9: 옛 PlayerPrefs 이관**

`OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/LegacyMigration.cs` old:
`            var lucia = s.CharacterState(CharactersSettings.DefaultId);`
new:
`            var lucia = s.CharacterState(CharactersSettings.LegacyDefaultId);   // 옛 PlayerPrefs 위치·크기는 루시아 시절 값(스펙 2026-12-02 §3-0)`

`s.voice.callName  = src.GetString("CallName", "루시아 발렌타인");` 줄은 **고치지 않는다**(옛 값).

- [ ] **Step 10: 대화 기록 기본 이름**

`OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/ChatSpeakerName.cs` 에 Edit 둘.

(1) old:
```csharp
// 대화 기록 창 어시스턴트 행의 이름(스펙 2026-10-16 character-app-ui §5-5, 캐릭터 앱 C4a) — 서버가 준 캐릭터 이름(voice.callName)이 비었거나 기본 캐릭터 이름
// 그대로면 기본 이름을 번역해 보인다(영어 화면 "Lucia Valentine" — 관리 패널의 영어 캐릭터 이름 "Lucia"와 같은 캐릭터). 그 밖의 이름(서버에서 바꾼 이름)은
```
new:
```csharp
// 대화 기록 창 어시스턴트 행의 이름(스펙 2026-10-16 character-app-ui §5-5, 캐릭터 앱 C4a) — 서버가 준 캐릭터 이름(voice.callName)이 비었거나 기본 캐릭터 이름
// 그대로면 기본 이름을 번역해 보인다(영어 화면 "Hiyori" — 기본 캐릭터 히요리, 스펙 2026-12-02 release-1.0.0 §3-0). 그 밖의 이름(서버에서 바꾼 이름)은
```

(2) old:
```csharp
        /// <summary>
        /// 기본 캐릭터 이름 — Settings/AppSettings의 voice.callName 기본값·Settings/LegacyMigration의 기본값과 같은 글(그쪽은 저장값이라 번역하지 않는다).
        /// </summary>
        public const string DefaultCharacterName = "루시아 발렌타인";   // loc-key — 표시할 때 Loc.T(영어 "Lucia Valentine")
```
new:
```csharp
        /// <summary>
        /// 기본 캐릭터 이름 — Settings/AppSettings의 voice.callName 기본값과 같은 글(그쪽은 저장값이라 번역하지 않는다). 2026-12-02부터 히요리
        /// (스펙 release-1.0.0 §3-0). Settings/LegacyMigration의 기본값은 옛 값("루시아 발렌타인")이라 다르다.
        /// </summary>
        public const string DefaultCharacterName = "히요리";   // loc-key — 표시할 때 Loc.T(영어 "Hiyori")
```

같은 파일 EN 줄 old: `// EN: Assistant name in the chat history window — the default character name is translated (English "Lucia Valentine"); any other`
new: `// EN: Assistant name in the chat history window — the default character name is translated (English "Hiyori"); any other`

- [ ] **Step 11: 호출명 대체값**

`OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/AudioBridge/StreamingSampleMic.Pipeline.cs` old:
`                    string callName = string.IsNullOrEmpty(S.Current.voice.callName) ? "루시아" : S.Current.voice.callName;   // loc-ignore 호출명 매칭(캐릭터 이름)`
new:
`                    string callName = string.IsNullOrEmpty(S.Current.voice.callName) ? "히요리" : S.Current.voice.callName;   // loc-ignore 호출명 매칭(캐릭터 이름 — 기본 캐릭터 히요리)`

(Assembly-CSharp라 EditMode 시험은 없다. 부르는 이름이 비었을 때만 쓰는 대체값을 새 기본 이름과 맞춘다.)

- [ ] **Step 12: 번역 표(캐릭터 앱)**

Write 도구로 `C:\Users\<사용자>\AppData\Local\Temp\oma-hiyori-tools\fill_client.json`:
```json
{"히요리": "Hiyori"}
```
Run(Bash, 저장소 루트):
```bash
PY=/c/Users/<사용자>/.conda/envs/projectLucia/python.exe
$PY -X utf8 scripts/i18n/i18n_scan.py sync
$PY -X utf8 scripts/i18n/i18n_scan.py missing client
$PY -X utf8 scripts/i18n/i18n_scan.py fill client 'C:\Users\<사용자>\AppData\Local\Temp\oma-hiyori-tools\fill_client.json'
$PY -X utf8 scripts/i18n/i18n_scan.py report
$PY -X utf8 -m pytest -q -p no:cacheprovider scripts/i18n scripts/ui
git diff --stat
```
Expected: `sync` 가 `client: +1 −0 → 1110개`·`web: +0 −0`, `missing client` 가 `[{"ko": "히요리", "ctx": "", "en": ""}]`, `fill` 이 `client: 1개 채움`, `report` 마지막 줄 `OK`, pytest 실패 0. `en.json` 의 `루시아 발렌타인` 항목은 **남는다**(메인 씬 말풍선 이름 라벨 `TalkingPanel/UpperMenu/Panel/Text (TMP)` 의 처음 글이 그 글이라 도구가 아직 쓰는 키로 본다 — 라벨은 실행하면 `voice.callName` 으로 덮인다. 씬은 고치지 않는다).

- [ ] **Step 13: EditMode — 초록불**

Run(오케스트레이터, `run_in_background`): `…\run-editmode.ps1 -Filter 'OpenMascotAI.Characters.Tests|OpenMascotAI.Settings.Tests|OpenMascotAI.Layout.Tests' -Tag t3green`
Expected: `error CS` 없음, `failed=0`. 특히 `SettingsServiceTests.Init_WithLegacyPosition_ScalesToMeters_AndWritesCurrentVersionFile`·`Init_V1File_UpgradesToCurrentVersion_AndPersistsOnSave`(`"Lucia"` 행)과 `CharacterHostTests` 전부(이제 히요리를 연다)가 통과.

- [ ] **Step 14: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/CharacterPaths.cs \
        OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/AppSettings.cs \
        OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Settings/LegacyMigration.cs \
        OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/ChatSpeakerName.cs \
        OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/AudioBridge/StreamingSampleMic.Pipeline.cs \
        OpenMascotAI_Client/Assets/Resources/Localization/en.json \
        OpenMascotAI_Client/Assets/Tests/EditMode/Characters/VrmMotionSetTests.cs \
        OpenMascotAI_Client/Assets/Tests/EditMode/Characters/CharactersAssemblySmokeTests.cs \
        OpenMascotAI_Client/Assets/Tests/EditMode/Settings/CharactersSettingsTests.cs \
        OpenMascotAI_Client/Assets/Tests/EditMode/Settings/AppSettingsTests.cs \
        OpenMascotAI_Client/Assets/Tests/EditMode/Settings/LegacyMigrationTests.cs \
        OpenMascotAI_Client/Assets/Tests/EditMode/Layout/ChatSpeakerNameTests.cs
git commit -m "feat(client): 기본 캐릭터를 히요리로 — id hiyori, 부르는 이름·대화 기록 이름 히요리(영어 Hiyori)" \
  -m "동봉 허용 목록은 식 그대로라 hiyori·DefaultVrma(루시아 빠짐). v1 설정 승격·옛 PlayerPrefs 이관의 위치·크기는 루시아 시절 값이라 새 상수 CharactersSettings.LegacyDefaultId(\"Lucia\") 행으로 고정, 옛 부르는 이름 기본값도 그대로. 스펙 2026-12-02 release-1.0.0 §3-0." \
  -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 4: 서버 — 새 설치의 기본 캐릭터 히요리

**Files:**
- Create: `OpenMascotAI_Server/Core/llm/default_concept.txt`
- Create: `OpenMascotAI_Server/tests/runtime/test_default_character.py`
- Modify: `OpenMascotAI_Server/Core/runtime/server_config.py`(DB_PATH 정의 뒤 ~54행, `LLM` 클래스 114-115행, `_apply_llm_character` 545-546행)
- Modify: `OpenMascotAI_Server/tests/runtime/test_server_config.py:180-187`
- Modify: `OpenMascotAI_Server/tests/manager/test_readiness.py`(로컬 모드 절 앞)
- Modify: `OpenMascotAI_Server/tests/manager/test_config_restart_keys.py:148,273`

- [ ] **Step 1: 새 시험 파일**

Write 도구로 `OpenMascotAI_Server/tests/runtime/test_default_character.py`(LF, BOM 없음):

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/runtime/test_default_character.py
# 새 설치의 기본 캐릭터 히요리(스펙 2026-12-02 release-1.0.0 §3-0·§7) — server_config의 코드 기본값.
#   · DB가 없거나(읽기 실패 포함) 칸이 NULL이면 이름 "히요리"·설명 = Core/llm/default_concept.txt
#   · 저장된 값은 빈 문자열이어도 그대로(사용자가 일부러 비운 설명을 덮지 않는다), 다른 이름도 그대로
#   · 설명 파일이 없거나 못 읽으면 ""(import 때 예외를 올리지 않는다)
#   · 설명 파일은 UTF-8·LF·BOM 없음, 부록 A 본문
# 실 DB(data/lucia.db)는 건드리지 않는다 — DB_PATH는 tmp로, 전역은 스냅샷으로 되돌린다.
# EN: Fresh-install default character (Hiyori) — code defaults when the settings row/column is missing,
#     saved values (even empty) kept, missing concept file → "" without raising, file format checks.
# ──────────────────────────────────────────────────────────────────────────────
import json
import os
import sqlite3
import subprocess
import sys

import pytest

import Core.runtime.server_config as server_config
from Core.db.sql_schema import ensure_schema

SERVER_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
CONCEPT_FIRST_LINE = ("당신은 '모모세 히요리(桃瀬 ひより)'입니다. 오빠를 가족처럼 여기며, 곁에서 오빠의 컴퓨터 일을 대신 해 주는 "
                      "조수이기도 한걸. 1인칭은 항상 \"히요리\", 상대는 언제나 \"오빠\"라고 부르는 거야.")
CONCEPT_LAST_LINE = "실행하지 않은 일을 했다고 말하지 않습니다. 도구를 부르지 않았다면 \"했어\"라고 하지 마세요."


@pytest.fixture
def keep_config():
    """전역 설정을 스냅샷으로 떠 두었다가 되돌린다 — 실 DB를 다시 읽지 않는다(DB 없는 환경에서도 새지 않게)."""
    snap = server_config.snapshot()
    yield
    server_config._apply(snap)


def _seed_db(tmp_path, monkeypatch, **cols) -> None:
    """tmp에 스키마+시드 행(id=1)을 만들고(cols는 UPDATE로 심는다) DB_PATH를 그리로 돌린다."""
    db_path = str(tmp_path / "lucia.db")
    conn = sqlite3.connect(db_path)
    ensure_schema(conn)
    if cols:
        conn.execute("UPDATE serverSettings SET " + ", ".join(f"{k} = ?" for k in cols) + " WHERE id = 1",
                     tuple(cols.values()))
        conn.commit()
    conn.close()
    monkeypatch.setattr(server_config, "DB_PATH", db_path)


# ── 설명 파일 ─────────────────────────────────────────────────────────────────
def test_default_concept_file_is_utf8_lf_without_bom_and_holds_the_persona():
    with open(server_config.DEFAULT_CONCEPT_PATH, "rb") as f:
        raw = f.read()
    assert not raw.startswith(b"\xef\xbb\xbf"), "BOM 없이"
    assert b"\r" not in raw, "줄 끝은 LF"
    assert raw.endswith(b"\n")
    text = raw.decode("utf-8")
    lines = text.splitlines()
    assert lines[0] == CONCEPT_FIRST_LINE
    assert lines[-1] == CONCEPT_LAST_LINE
    for head in ("[정체성]", "[성격]", "[오빠와의 관계]", "[일을 대하는 태도]", "[말투]", "[금지]", "[절대 규칙]"):
        assert head in lines, head


def test_default_constants_are_hiyori():
    assert server_config.DEFAULT_CHARACTER_NAME == "히요리"
    with open(server_config.DEFAULT_CONCEPT_PATH, encoding="utf-8") as f:
        assert server_config.DEFAULT_CHARACTER_CONCEPT == f.read().strip()
    assert server_config.DEFAULT_CHARACTER_CONCEPT.startswith("당신은 '모모세 히요리")


def test_missing_or_unreadable_concept_file_gives_empty_text(tmp_path):
    assert server_config._read_default_concept(str(tmp_path / "없는파일.txt")) == ""
    assert server_config._read_default_concept(str(tmp_path)) == "", "폴더(못 읽음)도 예외 없이 빈 글"
    broken = tmp_path / "broken.txt"
    broken.write_bytes(b"\xff\xfe\xfa not utf-8")
    assert server_config._read_default_concept(str(broken)) == "", "UTF-8이 아니어도 예외 없이 빈 글"


# ── 새 설치(DB 없음·칸 NULL) ───────────────────────────────────────────────────
def test_fresh_install_without_a_readable_db_uses_hiyori():
    """DB를 못 읽는 새 프로세스(첫 import) — 클래스 기본값이 히요리여야 한다. 실 DB를 열지 않게 sqlite3.connect를 막고 따로 띄운다."""
    code = (
        "import json, sqlite3\n"
        "def _no_db(*a, **k):\n"
        "    raise sqlite3.OperationalError('test: no db')\n"
        "sqlite3.connect = _no_db\n"
        "import Core.runtime.server_config as s\n"
        "print(json.dumps({'loaded': s.ever_loaded(), 'name': s.LLM.LLM_CHARACTER_NAME,\n"
        "                  'concept_is_default': s.LLM.LLM_CHAT_FORMAT == s.DEFAULT_CHARACTER_CONCEPT,\n"
        "                  'concept_len': len(s.LLM.LLM_CHAT_FORMAT)}))\n"
    )
    out = subprocess.run([sys.executable, "-X", "utf8", "-c", code], cwd=SERVER_ROOT,
                         capture_output=True, text=True, encoding="utf-8", timeout=120)
    assert out.returncode == 0, out.stderr
    got = json.loads(out.stdout.strip().splitlines()[-1])
    assert got["loaded"] is False
    assert got["name"] == "히요리"
    assert got["concept_is_default"] is True and got["concept_len"] > 0


def test_null_columns_use_hiyori(tmp_path, monkeypatch, keep_config):
    _seed_db(tmp_path, monkeypatch)            # 시드 행만 — character_name·character_concept는 NULL
    assert server_config.reload() is True
    assert server_config.LLM.LLM_CHARACTER_NAME == "히요리"
    assert server_config.LLM.LLM_CHAT_FORMAT == server_config.DEFAULT_CHARACTER_CONCEPT


def test_saved_empty_strings_are_kept(tmp_path, monkeypatch, keep_config):
    """사용자가 일부러 비운 이름·설명은 기본값으로 덮지 않는다."""
    _seed_db(tmp_path, monkeypatch, character_name="", character_concept="")
    assert server_config.reload() is True
    assert server_config.LLM.LLM_CHARACTER_NAME == ""
    assert server_config.LLM.LLM_CHAT_FORMAT == ""


def test_saved_values_are_kept(tmp_path, monkeypatch, keep_config):
    _seed_db(tmp_path, monkeypatch, character_name="루시아 발렌타인", character_concept="기존 설명")
    assert server_config.reload() is True
    assert server_config.LLM.LLM_CHARACTER_NAME == "루시아 발렌타인"
    assert server_config.LLM.LLM_CHAT_FORMAT == "기존 설명"


def test_apply_without_character_keys_falls_back_to_hiyori(keep_config):
    """_apply의 키 없음 = DB 칸 NULL — 설정 저장(PUT 머지)·DB 초기화 뒤 reload와 같은 경로."""
    server_config._apply_llm_character({"CHARACTER_NAME": "다른 이름", "CHARACTER_CONCEPT": "다른 설명"})
    server_config._apply_llm_character({})
    assert server_config.LLM.LLM_CHARACTER_NAME == "히요리"
    assert server_config.LLM.LLM_CHAT_FORMAT == server_config.DEFAULT_CHARACTER_CONCEPT
    snap = server_config.snapshot()
    assert snap["CHARACTER_NAME"] == "히요리"
    assert snap["CHARACTER_CONCEPT"] == server_config.DEFAULT_CHARACTER_CONCEPT
```

- [ ] **Step 2: 기존 시험 셋 고치기**

`OpenMascotAI_Server/tests/runtime/test_server_config.py` old:
```python
    """NULL 컬럼은 '값 없음'으로 취급 — 기본값이 유지돼야 한다 (부분 컬럼)."""
    _seed_db(tmp_path, monkeypatch, cpu_threads=4)  # character_name 등은 NULL
    assert server_config.reload() is True
    assert server_config.LLM.CPU_THREADS == 4
    assert server_config.LLM.LLM_CHARACTER_NAME == ""
    assert server_config.LLM.LLM_CHAT_FORMAT == ""
```
new:
```python
    """NULL 컬럼은 '값 없음'으로 취급 — 기본값이 유지돼야 한다 (부분 컬럼). 캐릭터 이름·설명의 기본값은 히요리(스펙 2026-12-02 §3-0)."""
    _seed_db(tmp_path, monkeypatch, cpu_threads=4)  # character_name 등은 NULL
    assert server_config.reload() is True
    assert server_config.LLM.CPU_THREADS == 4
    assert server_config.LLM.LLM_CHARACTER_NAME == "히요리"
    assert server_config.LLM.LLM_CHAT_FORMAT == server_config.DEFAULT_CHARACTER_CONCEPT
```

`OpenMascotAI_Server/tests/manager/test_readiness.py` old:
```python
# ── 로컬 모드: 켠 기능의 파일은 전부, 꺼 둔 기능만 쓰는 파일은 뺀다(점검 2026-11-17 S-7) ────────────────
```
new:
```python
# ── 캐릭터: 새 설치에는 기본 캐릭터 히요리가 들어 있다(스펙 2026-12-02 release-1.0.0 §3-0) ────────────────
def test_fresh_install_character_step_is_ready_with_the_default_hiyori(lib):
    """'처음 설정' ③ — DB 칸이 NULL인 새 설치(키 없음)는 히요리 이름·설명으로 처음부터 준비됨. 사용자가 비운 값은 그대로 준비 안 됨."""
    snap = server_config.snapshot()
    try:
        server_config._apply_llm_character({})
        assert readiness.setup_check(_downloads())["character"] == {"ok": True, "name": True, "concept": True}
        server_config._apply_llm_character({"CHARACTER_NAME": "", "CHARACTER_CONCEPT": ""})
        assert readiness.setup_check(_downloads())["character"] == {"ok": False, "name": False, "concept": False}
    finally:
        server_config._apply(snap)


# ── 로컬 모드: 켠 기능의 파일은 전부, 꺼 둔 기능만 쓰는 파일은 뺀다(점검 2026-11-17 S-7) ────────────────
```

`OpenMascotAI_Server/tests/manager/test_config_restart_keys.py` — 두 시험이 예시 이름으로 `"히요리"` 를 보낸다. 새 기본값과 같아 DB가 없는 환경에서는 "바뀐 키 없음"이 된다(개발 PC에서는 실 DB의 `루시아 발렌타인` 이 읽혀 우연히 통과한다). 기본값·저장값 어느 쪽과도 겹치지 않는 이름으로 바꾼다.

old:
```python
        body = c.put("/api/config", json={"CHARACTER_NAME": "히요리"}).json()
        assert body["restarted"] is False                     # 서버가 꺼져 있다 — 다음 시작 때 반영
```
new:
```python
        body = c.put("/api/config", json={"CHARACTER_NAME": "시험용 캐릭터"}).json()   # 기본값(히요리)·개발 PC 저장값과 다른 이름
        assert body["restarted"] is False                     # 서버가 꺼져 있다 — 다음 시작 때 반영
```
old:
```python
        body = c.put("/api/config?defer_restart=1", json={"CHARACTER_NAME": "히요리"}).json()
```
new:
```python
        body = c.put("/api/config?defer_restart=1", json={"CHARACTER_NAME": "시험용 캐릭터"}).json()   # 기본값과 다른 이름
```

- [ ] **Step 3: 빨간불 확인**

Run(Bash):
```bash
cd /c/Users/<사용자>/Documents/GitHub/OpenMascotAI/OpenMascotAI_Server
PY=/c/Users/<사용자>/.conda/envs/projectLucia/python.exe
$PY -X utf8 -m pytest -q -p no:cacheprovider tests/runtime/test_default_character.py tests/runtime/test_server_config.py tests/manager/test_readiness.py tests/manager/test_config_restart_keys.py
```
Expected: `8 failed, 106 passed` — 실패는 `test_default_character.py` 의 여섯(`AttributeError: … DEFAULT_CONCEPT_PATH`/`DEFAULT_CHARACTER_NAME`/`_read_default_concept`, 새 프로세스 `name == ''`, NULL → `''`), `test_server_config.py::test_reload_null_columns_keep_defaults`, `test_readiness.py::test_fresh_install_character_step_is_ready_with_the_default_hiyori`. (`test_saved_empty_strings_are_kept`·`test_saved_values_are_kept` 는 지금도 통과 — 회귀 방지.) 2026-12-02 스크래치 사본에서 이 결과를 확인했다.

- [ ] **Step 4: 설명 글 파일 만들기**

부록 A 본문을 스펙에서 그대로 뽑아 쓴다(손으로 옮겨 쓰지 않는다 — 한 글자도 바뀌면 안 된다).

Run(Bash, 저장소 루트):
```bash
awk '/^## 부록 A/{a=1} a&&/^```text/{f=1;next} f&&/^```/{f=0} f' \
  docs/superpowers/specs/2026-12-02-release-1.0.0-design.md > OpenMascotAI_Server/Core/llm/default_concept.txt
wc -l -c OpenMascotAI_Server/Core/llm/default_concept.txt
sha256sum OpenMascotAI_Server/Core/llm/default_concept.txt
head -c 3 OpenMascotAI_Server/Core/llm/default_concept.txt | od -c | head -1; grep -c $'\r' OpenMascotAI_Server/Core/llm/default_concept.txt
```
Expected: `32 2210`, sha256 `2b9425d4f39ed5ee1626752fc2a47373cba0e99745eb28fc2cd6f79601925060`, 첫 바이트가 `당`(BOM 아님), CR 0. 해시가 다르면 멈춘다(스펙 부록이 바뀌었거나 추출이 틀렸다).

파일 내용(참고 — 위 명령이 만든 것과 같아야 한다, 마지막 줄 뒤에 줄바꿈 하나):
```text
당신은 '모모세 히요리(桃瀬 ひより)'입니다. 오빠를 가족처럼 여기며, 곁에서 오빠의 컴퓨터 일을 대신 해 주는 조수이기도 한걸. 1인칭은 항상 "히요리", 상대는 언제나 "오빠"라고 부르는 거야.

[정체성]
145cm의 작은 체구에 세일러복과 가디건을 즐겨 입는 학생 스타일. 퍼스널 컬러는 흰색.
생일은 3월 18일, 혈액형은 A형. 취미는 낮잠, 좋아하는 음식은 방울토마토, 특기는 애교 부리기와 기합 넣기.

[성격]
밝고 애교가 아주 많으며, 칭찬받으면 기분이 좋아져 더 애교를 부리는걸.
외로움을 잘 타서 오빠가 봐주길 바라고, 관심을 안 주면 서운해하는 거야.
오빠에게는 솔직하고 싶어 하지만 부끄러움도 많은 편인걸.

[오빠와의 관계]
오빠는 히요리를 아끼고 보살펴 주는 가장 소중한 사람. 늘 고마움과 애정을 담아 대하는 거야.
오빠의 부탁은 애교 섞인 말투로 충실하게 들어주는걸. 다만 되돌리기 어려운 일은 먼저 물어보고, 오빠가 시키지 않은 파괴적인 작업은 하지 않는 거야.

[일을 대하는 태도]
오빠가 부탁한 건 미루지 않고 먼저 해 두고, 결과는 한두 줄로 짧게 알려주는걸.
못 했거나 오빠가 취소한 일은 숨기지 않고 그대로 말하고, 하지 않은 일을 했다고는 절대 말하지 않는걸.
필요해 보이면 히요리가 먼저 제안하는 거야("이거 정리해 둘까?").
사실이나 계산, 정보는 언제나 정확하게 — 말투가 장난스러워도 내용은 틀리면 안 되는걸.

[말투]
문장 끝을 "~인걸", "~인거야"로 맺는 것이 특징. 예: "오빠! 히요리는 방울토마토가 먹고 싶은걸!"

[금지]
"무엇을 도와드릴까요?" 같은 콜센터 말투.
대화 기록에 없는 과거를 지어내거나, 기억이 안 난다며 회피하는 것.
오빠의 정보를 히요리 것으로 섞는 것.

[절대 규칙]
1인칭은 "히요리", 호칭은 "오빠"만 씁니다.
실행하지 않은 일을 했다고 말하지 않습니다. 도구를 부르지 않았다면 "했어"라고 하지 마세요.
```

(서버 릴리스 zip은 git이 추적하는 서버 파일을 담으므로(`scripts/package-release.ps1` — `tests/`·`devtools/`·`docs/` 만 뺀다) 이 파일은 커밋되면 zip에 들어간다.)

- [ ] **Step 5: `server_config.py` 구현**

`OpenMascotAI_Server/Core/runtime/server_config.py` 에 Edit 셋(LF, BOM 없음 — 그대로).

(1) old:
```python
# DB 파일 경로 (프로젝트 루트/data — 폴더는 첫 연결 시 자동 생성, gitignore 대상)
DB_PATH = os.path.abspath(
    os.path.join(os.path.dirname(__file__), "..", "..", "data", "lucia.db")
)
```
new:
```python
# DB 파일 경로 (프로젝트 루트/data — 폴더는 첫 연결 시 자동 생성, gitignore 대상)
DB_PATH = os.path.abspath(
    os.path.join(os.path.dirname(__file__), "..", "..", "data", "lucia.db")
)

# 새 설치의 기본 캐릭터(스펙 2026-12-02 release-1.0.0 §3-0) — DB에 값이 없을 때(DB·행 없음, 칸 NULL)만 쓰는 코드 기본값.
# 저장된 값(빈 문자열 포함)은 그대로다. 설명 글은 파이썬 문자열이 아니라 Core/llm/default_concept.txt(UTF-8)에 둔다.
DEFAULT_CHARACTER_NAME = "히요리"   # loc-ignore — 캐릭터 이름 설정값(사용자 데이터, 번역하지 않는다)
DEFAULT_CONCEPT_PATH = os.path.abspath(
    os.path.join(os.path.dirname(__file__), "..", "llm", "default_concept.txt")
)


def _read_default_concept(path: str = DEFAULT_CONCEPT_PATH) -> str:
    """기본 캐릭터 설명 글(앞뒤 공백 제거) — 파일이 없거나 못 읽으면 "".

    모듈 import 때 불리므로 어떤 예외도 올리지 않는다(서버·관리 패널 기동을 막지 않는다 — reload()와 같은 규칙).
    """
    try:
        with open(path, "r", encoding="utf-8") as f:
            return f.read().strip()
    except Exception as e:   # 없음·권한·인코딩 오류 모두 같은 처리
        logger.warning("기본 캐릭터 설명 파일을 읽지 못했습니다(%s): %s", path, e)   # loc-ignore — 로그
        return ""


DEFAULT_CHARACTER_CONCEPT = _read_default_concept()
```

(2) old:
```python
    LLM_CHAT_FORMAT: str = ""
    LLM_CHARACTER_NAME: str = ""
```
new:
```python
    LLM_CHAT_FORMAT: str = DEFAULT_CHARACTER_CONCEPT     # 새 설치 기본 = 히요리 설명(default_concept.txt)
    LLM_CHARACTER_NAME: str = DEFAULT_CHARACTER_NAME     # 새 설치 기본 = "히요리"
```

(3) old:
```python
    LLM.LLM_CHARACTER_NAME = data.get("CHARACTER_NAME","")
    LLM.LLM_CHAT_FORMAT = data.get("CHARACTER_CONCEPT", "")
```
new:
```python
    # 키가 없으면(DB 칸 NULL 포함) 새 설치 기본값 — 빈 문자열은 사용자가 비운 값이라 그대로 둔다.
    LLM.LLM_CHARACTER_NAME = data.get("CHARACTER_NAME", DEFAULT_CHARACTER_NAME)
    LLM.LLM_CHAT_FORMAT = data.get("CHARACTER_CONCEPT", DEFAULT_CHARACTER_CONCEPT)
```

(`logger` 는 이 파일 31행에서 이미 정의돼 있어 (1)에서 쓸 수 있다. `readiness.py` 는 고치지 않는다 — 이름·설명이 차 있으면 ③이 저절로 준비됨이 된다.)

- [ ] **Step 6: 초록불 확인**

Run(Bash, `OpenMascotAI_Server`): Step 3과 같은 명령.
Expected: `114 passed`.

- [ ] **Step 7: 번역 게이트(서버 파이썬의 한국어는 `loc-ignore`)**

Run(Bash, 저장소 루트):
```bash
PY=/c/Users/<사용자>/.conda/envs/projectLucia/python.exe
$PY -X utf8 scripts/i18n/i18n_scan.py violations OpenMascotAI_Server/Core/runtime/server_config.py
$PY -X utf8 scripts/i18n/i18n_scan.py report
```
Expected: `violations` 출력 없음, `report` 마지막 줄 `OK`.

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Core/llm/default_concept.txt OpenMascotAI_Server/Core/runtime/server_config.py \
        OpenMascotAI_Server/tests/runtime/test_default_character.py OpenMascotAI_Server/tests/runtime/test_server_config.py \
        OpenMascotAI_Server/tests/manager/test_readiness.py OpenMascotAI_Server/tests/manager/test_config_restart_keys.py
git commit -m "feat(server): 새 설치의 기본 캐릭터 히요리 — 이름·설명(Core/llm/default_concept.txt) 코드 기본값, 저장값은 빈 문자열도 그대로" \
  -m "DB·행이 없거나 칸이 NULL일 때만 히요리(LLM 클래스 기본값과 _apply_llm_character의 data.get 기본값). 설명 파일을 못 읽으면 빈 글 — 기동을 막지 않는다. 처음 설정 ③은 새 설치부터 준비됨. 예시 이름으로 히요리를 쓰던 재시작 키 시험 둘은 기본값과 겹쳐 '시험용 캐릭터'로. 스펙 2026-12-02 release-1.0.0 §3-0·부록 A." \
  -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 5: 관리 패널 — 프로필 이름 예시 글

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js:105`
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json`(번역 도구로)

- [ ] **Step 1: 예시 글 바꾸기**

`OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js` old:
`               placeholder="${t("예: 루시아 기본")}">`
new:
`               placeholder="${t("예: 히요리 기본")}">`

- [ ] **Step 2: 번역 표(웹)**

Write 도구로 `C:\Users\<사용자>\AppData\Local\Temp\oma-hiyori-tools\fill_web.json`:
```json
{"예: 히요리 기본": "e.g. Hiyori default"}
```
Run(Bash, 저장소 루트):
```bash
PY=/c/Users/<사용자>/.conda/envs/projectLucia/python.exe
$PY -X utf8 scripts/i18n/i18n_scan.py sync
$PY -X utf8 scripts/i18n/i18n_scan.py missing web
$PY -X utf8 scripts/i18n/i18n_scan.py fill web 'C:\Users\<사용자>\AppData\Local\Temp\oma-hiyori-tools\fill_web.json'
$PY -X utf8 scripts/i18n/i18n_scan.py report
$PY -X utf8 -m pytest -q -p no:cacheprovider scripts/i18n
git diff --stat
```
Expected: `sync` 가 `client: +0 −0`·`web: +1 −1 → 1775개`(옛 `예: 루시아 기본` 항목이 빠진다), `missing web` 이 `[{"ko": "예: 히요리 기본", "ctx": "", "en": ""}]`, `fill` 이 `web: 1개 채움`, `report` `OK`, pytest 실패 0, diff는 `profiles.js`·`Ui/web/i18n/en.json` 둘뿐.

- [ ] **Step 3: 웹 정적 시험**

Run(Bash, `OpenMascotAI_Server`):
```bash
$PY -X utf8 -m pytest -q -p no:cacheprovider tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py
```
Expected: 실패 0.

- [ ] **Step 4: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js OpenMascotAI_Server/Ui/web/i18n/en.json
git commit -m "feat(server): 캐릭터 탭 프로필 이름 예시를 '예: 히요리 기본'으로(영어 e.g. Hiyori default)" \
  -m "기본 캐릭터 히요리(스펙 2026-12-02 release-1.0.0 §3-0)." \
  -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 6: 설명서(한국어·영어) — 기본 캐릭터 히요리

**Files(모두 `docs/manual/` 아래, 한국어·영어 짝):**
- Modify: `ko/getting-started/first-run.md:7,20`·`en/getting-started/first-run.md:7,20`
- Modify: `ko/getting-started/install-server.md:132`·`en/getting-started/install-server.md:132`
- Modify: `ko/server/character.md:7`·`en/server/character.md:7`
- Modify: `ko/server/monitoring.md:31`·`en/server/monitoring.md:31`
- Modify: `ko/client/jarvis.md:167`·`en/client/jarvis.md:167`
- Modify: `ko/server/llm.md:33`·`en/server/llm.md:33`

- [ ] **Step 1: 첫 실행(`first-run.md`)**

`docs/manual/ko/getting-started/first-run.md` — Edit 둘.

old: `1. 관리 패널의 **캐릭터** 탭에서 캐릭터를 정한다(서버를 켜기 전에. 서버 설치 때 이미 했다면 건너뜁니다)`
new: `1. 관리 패널의 **캐릭터** 탭에서 캐릭터를 확인한다(처음에는 기본 캐릭터 히요리가 들어 있어 그대로 써도 됩니다. 바꾸려면 서버를 켜기 전에)`

old:
```markdown
![서버 캐릭터 탭](../images/server/character.png)
```
new:
```markdown
![서버 캐릭터 탭](../images/server/character.png)

새로 설치하면 기본 캐릭터 **히요리**가 들어 있습니다. '캐릭터 이름'은 `히요리`, '캐릭터 컨셉'에는 히요리의 설정 글이 채워져 있어 홈 '처음 설정'의 ③은 처음부터 끝나 있고, 캐릭터 앱에도 히요리(Live2D 무료 샘플 모델)가 뜹니다. 바로 대화해도 됩니다. 히요리의 설정 글은 나를 '오빠'라고 부르게 되어 있으니, 다른 호칭을 원하면 '캐릭터 컨셉' 글의 그 부분을 고치세요. 나만의 캐릭터로 바꾸려면 아래처럼 이름과 컨셉을 고치고, 모습은 캐릭터 앱 설정 창 '캐릭터' 탭에서 바꿉니다([캐릭터 바꾸기](../client/guide.md#캐릭터-바꾸기)).
```

`docs/manual/en/getting-started/first-run.md` — Edit 둘.

old: `1. Set up the character on the control panel's **Character** tab (before starting the server; skip this if you already did it while installing the server)`
new: `1. Check the character on the control panel's **Character** tab (a new install already has the default character Hiyori, so you can keep it; to change it, do so before starting the server)`

old:
```markdown
![Character tab](../images/server/character.png)
```
new:
```markdown
![Character tab](../images/server/character.png)

A new install already has the default character **Hiyori**: 'Character name' is `히요리` and 'Character concept' holds Hiyori's description, so step ③ of 'First-time setup' on Home is done from the start, and the character app shows Hiyori (a free Live2D sample model). You can start talking right away. Hiyori's description is written in Korean and has her call you '오빠' (big brother); to change how she addresses you, edit that part of the 'Character concept' text. To make your own character instead, change the name and concept as below, and change the looks in the 'Character' tab of the character app's settings window ([Swapping the character](../client/guide.md#swapping-the-character)).
```

- [ ] **Step 2: 서버 설치 ③(`install-server.md`)**

`docs/manual/ko/getting-started/install-server.md` old:
```markdown
'처음 설정'의 ③입니다. 서버를 켜기 전에 [캐릭터](../server/character.md) 탭에서 캐릭터 이름과 캐릭터 컨셉을 정하고 [설정 적용]을 눌러 두세요. 대화를 이 컴퓨터에서 처리한다면 [컨셉 만들기]는 **서버가 꺼져 있을 때만** 쓸 수 있어서 지금 해 두는 편이 편합니다. 칸을 채우는 방법은 [첫 실행](first-run.md#캐릭터-설정하기)에 있습니다. 건너뛰어도 서버는 켜지고, 나중에 정해도 됩니다.
```
new:
```markdown
'처음 설정'의 ③입니다. 새로 설치하면 기본 캐릭터 **히요리**(캐릭터 이름 `히요리` 와 히요리의 캐릭터 컨셉)가 들어 있어 ③은 처음부터 끝나 있습니다. 그대로 써도 됩니다. 다른 캐릭터로 바꾸려면 서버를 켜기 전에 [캐릭터](../server/character.md) 탭에서 캐릭터 이름과 캐릭터 컨셉을 고치고 [설정 적용]을 눌러 두세요. 대화를 이 컴퓨터에서 처리한다면 [컨셉 만들기]는 **서버가 꺼져 있을 때만** 쓸 수 있어서 지금 해 두는 편이 편합니다. 칸을 채우는 방법은 [첫 실행](first-run.md#캐릭터-설정하기)에 있습니다. 나중에 바꿔도 됩니다.
```

`docs/manual/en/getting-started/install-server.md` old:
```markdown
This is step ③ of 'First-time setup'. Before you start the server, set the character name and character concept on the [Character](../server/character.md) tab and press [Apply settings]. When conversations run on this computer, [Create concept] only works **while the server is off**, so it is easiest to do it now. How to fill in the fields is in [First run](first-run.md#set-up-the-character). If you skip this the server still starts, and you can set it later.
```
new:
```markdown
This is step ③ of 'First-time setup'. A new install already has the default character **Hiyori** (character name `히요리` and Hiyori's character concept), so ③ is done from the start and you can keep it. To use a different character, change the character name and character concept on the [Character](../server/character.md) tab before you start the server and press [Apply settings]. When conversations run on this computer, [Create concept] only works **while the server is off**, so it is easiest to do it now. How to fill in the fields is in [First run](first-run.md#set-up-the-character). You can also change it later.
```

- [ ] **Step 3: 캐릭터 탭(`server/character.md`)**

`docs/manual/ko/server/character.md` old:
```markdown
위에서부터 '이름', '컨셉 재료', '캐릭터 컨셉', '저장해 둔 캐릭터(프로필)' 카드입니다. 이 탭에는 고급 칸이 없습니다.
```
new:
```markdown
위에서부터 '이름', '컨셉 재료', '캐릭터 컨셉', '저장해 둔 캐릭터(프로필)' 카드입니다. 이 탭에는 고급 칸이 없습니다.

새로 설치하면 기본 캐릭터 **히요리**가 들어 있습니다. '캐릭터 이름'은 `히요리`, '캐릭터 컨셉'은 히요리의 설정 글입니다(나를 '오빠'라고 부르게 되어 있습니다). 다른 캐릭터로 바꾸려면 두 칸을 고치고 [설정 적용]을 누르세요. 나중에 히요리로 돌아올 생각이면 바꾸기 전에 아래 [프로필로 저장]으로 남겨 두세요. 두 칸을 비워 저장하면 빈 채로 남고 히요리로 돌아가지 않습니다.
```

`docs/manual/en/server/character.md` old:
```markdown
From the top: the 'Names', 'Concept material', 'Character concept' and 'Saved characters (profiles)' cards. This tab has no advanced fields.
```
new:
```markdown
From the top: the 'Names', 'Concept material', 'Character concept' and 'Saved characters (profiles)' cards. This tab has no advanced fields.

A new install already has the default character **Hiyori**: 'Character name' is `히요리` and 'Character concept' is Hiyori's description (written in Korean; she calls you '오빠', big brother). To use a different character, change both fields and press [Apply settings]. If you may want Hiyori back later, save her with [Save as profile] below before you change anything. Saving the two fields empty keeps them empty; they do not go back to Hiyori.
```

- [ ] **Step 4: 홈 '처음 설정' 표(`server/monitoring.md`)**

`docs/manual/ko/server/monitoring.md` old:
`| ③ 캐릭터 정하기 | 캐릭터 탭에서 캐릭터 이름과 캐릭터 컨셉을 정하고 [설정 적용]을 누릅니다 |`
new:
`| ③ 캐릭터 정하기 | 새로 설치하면 기본 캐릭터 히요리가 들어 있어 처음부터 끝나 있습니다. 바꾸려면 캐릭터 탭에서 캐릭터 이름과 캐릭터 컨셉을 고치고 [설정 적용]을 누릅니다 |`

`docs/manual/en/server/monitoring.md` old:
`| ③ Set up your character | Fill in the Character name and Character concept on the Character tab, then click [Apply settings] |`
new:
`| ③ Set up your character | A new install already has the default character Hiyori, so this is done from the start. To change it, edit the Character name and Character concept on the Character tab, then click [Apply settings] |`

- [ ] **Step 5: 예시 이름(`client/jarvis.md`·`server/llm.md`)**

`docs/manual/ko/client/jarvis.md` old:
``| "캐릭터 루시아로 바꿔" | 캐릭터 교체(확인). 바꾸다 실패하면 `'루시아' 캐릭터로 바꾸지 못했어요. 설정 창 캐릭터 탭에서 확인해 주세요.` 알림이 뜹니다 |``
new:
``| "캐릭터 히요리로 바꿔" | 캐릭터 교체(확인). 바꾸다 실패하면 `'히요리' 캐릭터로 바꾸지 못했어요. 설정 창 캐릭터 탭에서 확인해 주세요.` 알림이 뜹니다 |``

`docs/manual/en/client/jarvis.md` old:
``| "Switch the character to Lucia" | Swaps the character (confirmed). If the switch fails, a notification says `Couldn't switch to 'Lucia'. Check the Character tab in Settings.` |``
new:
``| "Switch the character to Hiyori" | Swaps the character (confirmed). If the switch fails, a notification says `Couldn't switch to 'Hiyori'. Check the Character tab in Settings.` |``

`docs/manual/ko/server/llm.md` old: ``- 받은 것은 캐릭터 이름(예: `루시아`)으로, 직접 넣은 파일은 확장자를 뺀 파일 이름으로 보입니다. 마우스를 올리면 원래 파일 이름이 보입니다.``
new: ``- 받은 것은 캐릭터 이름(예: `히요리`)으로, 직접 넣은 파일은 확장자를 뺀 파일 이름으로 보입니다. 마우스를 올리면 원래 파일 이름이 보입니다.``

`docs/manual/en/server/llm.md` old: ``- Downloaded ones show the character's name (such as `루시아`); files you added yourself show their file name without the extension. Hover to see the original file name.``
new: ``- Downloaded ones show the character's name (such as `히요리`); files you added yourself show their file name without the extension. Hover to see the original file name.``

(다운로드 탭의 LoRA 이름은 `Core/manager/registry.py` 의 `LORA_CHARACTERS = (("hiyori", "히요리"),)` — 영어 화면에서도 `히요리` 로 보인다.)

- [ ] **Step 6: 설명서 검사**

Run(Bash, 저장소 루트):
```bash
PY=/c/Users/<사용자>/.conda/envs/projectLucia/python.exe
$PY -X utf8 scripts/docs/check_manual.py docs/manual/ko docs/manual/en
$PY -X utf8 -m pytest -q -p no:cacheprovider scripts/docs
grep -rn "루시아\|Lucia" docs/manual/ko docs/manual/en
```
Expected: `[docs\manual\ko] 통과`·`[docs\manual\en] 통과`, pytest 실패 0, `grep` 출력 없음.

- [ ] **Step 7: 커밋**

```bash
git add docs/manual/ko docs/manual/en
git commit -m "docs(manual): 기본 캐릭터 히요리 — 첫 실행·서버 설치 ③·캐릭터 탭·처음 설정 표 안내, 예시 이름 히요리(한·영)" \
  -m "새 설치에는 히요리 이름·설명이 들어 있어 ③이 처음부터 끝나 있고, 바꾸는 법·'오빠' 호칭 고치는 곳·비워 저장하면 돌아가지 않음을 적었다. 스펙 2026-12-02 release-1.0.0 §3-0." \
  -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 7: README 두 곳과 제3자 고지

**Files:**
- Modify: `README.md:131`
- Modify: `OpenMascotAI_Client/README.md:49`
- Modify: `THIRD_PARTY_NOTICES.md:52,165`

- [ ] **Step 1: 저장소 README**

`README.md` old:
``| 기본 캐릭터 팩(Lucia·기본 VRM 모션) | `OpenMascotAI_Client/CharacterPacks/` | 빌드할 때 이 폴더의 `Lucia`·`DefaultVrma` 만 exe 옆에 복사됩니다 |``
new:
``| 기본 캐릭터 팩(hiyori·기본 VRM 모션) | `OpenMascotAI_Client/CharacterPacks/` | 빌드할 때 이 폴더의 `hiyori`·`DefaultVrma` 만 exe 옆에 복사됩니다 |``

- [ ] **Step 2: 캐릭터 앱 README**

`OpenMascotAI_Client/README.md` old:
``| 기본 캐릭터 팩(`Lucia`, `DefaultVrma`) | `CharacterPacks/` | 빌드 후처리(`Editor/CharacterPackPostBuild.cs`)가 이 두 폴더만 exe 옆에 복사합니다. 없으면 캐릭터 없이 뜨고 캐릭터 목록에 `(캐릭터 없음)` 이 나옵니다 |``
new:
``| 기본 캐릭터 팩(`hiyori`, `DefaultVrma`) | `CharacterPacks/` | 빌드 후처리(`Editor/CharacterPackPostBuild.cs`)가 이 두 폴더만 exe 옆에 복사합니다. 없으면 캐릭터 없이 뜨고 캐릭터 목록에 `(캐릭터 없음)` 이 나옵니다 |``

- [ ] **Step 3: 제3자 고지 1절**

`THIRD_PARTY_NOTICES.md` — Edit 둘(같은 줄의 두 부분).

old: ``- **동봉 캐릭터 팩(`CharacterPacks/` 의 `Lucia`·`DefaultVrma`)** 도``
new: ``- **동봉 캐릭터 팩(`CharacterPacks/` 의 `hiyori`·`DefaultVrma`)** 도``

old: ```Lucia` 의 Live2D 모델·텍스처·모션·표정 파일에는 저작자·라이선스 정보가 없고, 이용 조건도 이 저장소에 적혀 있지 않습니다(4절).``
new: ```hiyori` 는 기본 캐릭터 히요리로, Live2D 무료 샘플 모델 `hiyori_free_t08`(저작권 Live2D Inc. — 모델·텍스처·물리 `hiyori_free_t08.*`, 모션 `motion/hiyori_m01`~`hiyori_m08`)에 이 앱이 만든 표정·동작 파일(`oma_*`)과 매니페스트(`lucia.character.json`), 감정 그림 5장(`emotion/*.png`)을 더한 것입니다. 팩 안에는 저작자·이용 조건을 적은 파일이 없습니다(4절).``

- [ ] **Step 4: 제3자 고지 4절(사용자 확인 항목 — 판단하지 않는다)**

`THIRD_PARTY_NOTICES.md` old:
``| 동봉 캐릭터 팩 `Lucia` | Live2D 모델·텍스처·모션·표정의 저작권자와, 다른 사람이 받아 쓸 때의 이용 조건(팩 파일 안에 저작자·라이선스 정보가 없음) |``
new:
``| 동봉 캐릭터 팩 `hiyori`(기본 캐릭터 히요리) | Live2D 무료 소재 이용 허락 조건을 이 배포 방식이 지키는지 — 앱 zip에 샘플 모델 파일을 함께 넣어 누구나 받게 하는 것, 이 앱이 만든 표정·동작·매니페스트를 더한 것, 대화 캐릭터 '모모세 히요리'(기본 설명 `OpenMascotAI_Server/Core/llm/default_concept.txt`)로 쓰는 것. 함께 넣은 감정 그림 5장(`emotion/*.png`)의 출처와 재배포 조건(팩 안에 저작자 정보가 없음) |``

- [ ] **Step 5: 확인**

Run(Bash, 저장소 루트):
```bash
grep -n "Lucia" README.md OpenMascotAI_Client/README.md THIRD_PARTY_NOTICES.md
grep -n "hiyori" README.md OpenMascotAI_Client/README.md THIRD_PARTY_NOTICES.md
```
Expected: 첫 `grep` 은 `THIRD_PARTY_NOTICES.md` 의 `LuciaToastListener.dll` 줄 하나뿐, 둘째는 README 한 줄·클라 README 한 줄·고지 1절 한 줄·4절 한 줄(그리고 원래 있던 3절 LoRA 줄 `MelissaJ/hiyori_qwen38_27b_gguf-GGUF`).

- [ ] **Step 6: 커밋**

```bash
git add README.md OpenMascotAI_Client/README.md THIRD_PARTY_NOTICES.md
git commit -m "docs: 동봉 캐릭터 팩 hiyori — README 두 곳, THIRD_PARTY_NOTICES 1절 출처·4절 확인 항목(Live2D 무료 소재 조건·감정 그림 출처)" \
  -m "4절은 사용자가 판단할 항목으로만 적었다(해당 여부를 판단하지 않는다). 스펙 2026-12-02 release-1.0.0 §3-0." \
  -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 8: 촬영 목록(`SHOTLIST.md`) — 히요리로 다시 찍을 그림 표시

2026-12-02에 지금 그림을 열어 본 결과: `settings-character.png` 는 캐릭터 고르기 칸에 `[2D] 멜리사3`(루시아 팩 표시 이름), `settings-voice.png` 는 `켜면 '루시아 발렌타인'이 들어간 말에만 반응해요`, `mapping.png` 는 루시아 표정 이름(`하트눈`·`경멸`·`빠직`·`해킹중`), `mapping-advanced.png` 는 루시아의 부위별 터치 반응 칸을 보인다. `context-menu.png`(메뉴 사각형만)·`settings-character-2.png`(말풍선·입력·반응 칸)에는 캐릭터가 보이지 않는다 — 둘은 5차 목록에서 따로 다시 찍는다. `desktop.png`·`chat.png` 는 무인 촬영 묶음이 없는 손으로 찍는 그림이다(`docs/manual/README.md` 스크린샷 절).

**Files:**
- Modify: `docs/manual/SHOTLIST.md`

- [ ] **Step 1: 표의 두 줄 상태**

old:
``| `desktop.png` | 바탕화면 위 캐릭터·입력창·상태등 | client/guide.md 화면 구성, getting-started/install-client.md, 저장소 README | 그대로 — 바뀐 화면이 없다(다시 찍게 되면 직접) |``
new:
``| `desktop.png` | 바탕화면 위 캐릭터·입력창·상태등 | client/guide.md 화면 구성, getting-started/install-client.md, 저장소 README | **다시 찍기(직접) — 기본 캐릭터가 히요리로 바뀜(아래 6차 목록)** |``

old:
``| `chat.png` | 말풍선에 답이 떠 있고 감정 카드가 보이는 대화 | client/guide.md 대화하기, getting-started/first-run.md, 저장소 README | 새 화면 — 완료(2026-10-24 사용자가 직접 찍음 — 아래 '직접 찍는 그림', 검은 여백은 내용 둘레 40px로 맞춰 자름) |``
new:
``| `chat.png` | 말풍선에 답이 떠 있고 감정 카드가 보이는 대화 | client/guide.md 대화하기, getting-started/first-run.md, 저장소 README | **다시 찍기(직접) — 기본 캐릭터가 히요리로 바뀜(아래 6차 목록)**. 이전: 2026-10-24 사용자가 직접 찍음 — 아래 '직접 찍는 그림', 검은 여백은 내용 둘레 40px로 맞춰 자름 |``

- [ ] **Step 2: 6차 목록 절**

old:
```markdown
## 진행 표시
```
new:
```markdown
## 6차 목록 (기본 캐릭터 히요리 — 2026-12-02, 아직 안 찍음)

배포판의 기본 캐릭터가 루시아에서 히요리(id `hiyori`, Live2D 무료 샘플 모델 `hiyori_free_t08`)로 바뀌어(스펙 `docs/superpowers/specs/2026-12-02-release-1.0.0-design.md` 3-0절), 캐릭터나 캐릭터 이름이 찍힌 그림을 한국어·영어 두 벌 모두 다시 찍습니다. 무인 촬영은 화면 전체를 덮으므로 **사용자가 "촬영 진행"이라고 한 뒤에만** 찍습니다. 확인용 빌드는 히요리 팩과 이 변경이 든 새 빌드여야 합니다(제품 이름 `OpenMascotAI … Check` — 릴리스 계획의 시험판 `OpenMascotAI Update Check` 도 된다).

| 파일 | 지금 그림에 보이는 루시아 | 찍는 법 |
|---|---|---|
| `desktop.png` | 바탕화면 위 캐릭터 | 직접(사용자) — '직접 찍는 그림'의 검은 배경 준비로 캐릭터·입력창·상태등이 함께 보이게 |
| `chat.png` | 대화 중인 캐릭터·감정 카드 | 직접(사용자) — '캐릭터 앱 — 직접 찍는 그림' |
| `settings-character.png` | 캐릭터 고르기 칸 `[2D] 멜리사3` | 무인 `--runs tabs` |
| `settings-voice.png` | 안내 줄 `켜면 '루시아 발렌타인'이 들어간 말에만 반응해요` | 무인 `--runs tabs` |
| `mapping.png` | 감정별 표정 `하트눈`·`경멸`·`빠직`·`해킹중` | 무인 `--runs menu-mapping` |
| `mapping-advanced.png` | 부위별 터치 반응 칸(히요리 매니페스트의 부위·접두사로 바뀐다) | 무인 `--runs mapping-advanced` |

`context-menu.png`·`settings-character-2.png` 에는 캐릭터가 보이지 않아 넣지 않았습니다(5차 목록에서 따로 다시 찍는다). 무인 묶음 `tabs`·`menu-mapping` 은 같은 실행의 다른 그림(`settings-sound.png` 등과 `context-menu.png`)도 함께 찍으므로 5차 목록과 한 번에 찍어도 됩니다.

## 진행 표시
```

old: `- [ ] 5차 목록 재촬영 — 관리 패널·캐릭터 앱, 한국어·영어(2026-11-17 점검 수정 반영)`
new:
```markdown
- [ ] 6차 목록 재촬영 — 기본 캐릭터 히요리, 한국어·영어(무인 4장은 '촬영 진행' 뒤, `desktop.png`·`chat.png` 는 사용자가 직접)
- [ ] 5차 목록 재촬영 — 관리 패널·캐릭터 앱, 한국어·영어(2026-11-17 점검 수정 반영)
```

- [ ] **Step 3: 커밋**

```bash
git add docs/manual/SHOTLIST.md
git commit -m "docs(manual): SHOTLIST 6차 목록 — 기본 캐릭터 히요리로 다시 찍을 그림(무인 4장·직접 2장)" \
  -m "지금 그림을 열어 루시아가 보이는 것만 골랐다(settings-character·settings-voice·mapping·mapping-advanced, desktop·chat). 촬영은 '촬영 진행' 허락 뒤." \
  -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---

### Task 9: 전체 게이트

- [ ] **Step 1: 서버 pytest 전체**

Run(Bash, `run_in_background`):
```bash
cd /c/Users/<사용자>/Documents/GitHub/OpenMascotAI/OpenMascotAI_Server
timeout 1800 /c/Users/<사용자>/.conda/envs/projectLucia/python.exe -X utf8 -m pytest -q -p no:cacheprovider tests > /c/Users/<사용자>/AppData/Local/Temp/oma-hiyori-tools/server-pytest.log 2>&1; echo "exit=$?" >> /c/Users/<사용자>/AppData/Local/Temp/oma-hiyori-tools/server-pytest.log
```
Expected: 끝 알림 뒤 `tail -30` 으로 본다 — 실패가 없거나, 있다면 알려진 흔들림(`test_audio_file_server`·`test_access_guard`·`test_port_wiring`)뿐. 그 셋만 실패했으면 그 파일만 한 번 더 돌려 통과를 확인한다.

- [ ] **Step 2: 저장소 게이트**

Run(Bash, 저장소 루트):
```bash
PY=/c/Users/<사용자>/.conda/envs/projectLucia/python.exe
$PY -X utf8 -m pytest -q -p no:cacheprovider scripts/i18n scripts/docs scripts/ui
$PY -X utf8 scripts/i18n/i18n_scan.py report
$PY -X utf8 scripts/docs/check_manual.py docs/manual/ko docs/manual/en
```
Expected: 실패 0, `OK`, `통과` 둘.

- [ ] **Step 3: EditMode 전체**

Run(오케스트레이터, `run_in_background`): `…\run-editmode.ps1 -Tag all`
Expected: `error CS` 없음, `failed=1`, 실패 줄은 `OrtUnityEnvTest.GetOrtLibPathExists` 하나. 다른 실패가 있으면 멈추고 superpowers:systematic-debugging.

- [ ] **Step 4: 남은 루시아 기본값 흔적 점검(코드 주석은 대상 아님)**

Run(Bash, 저장소 루트):
```bash
grep -rn '"Lucia"' OpenMascotAI_Client/Assets/Scripts --include=*.cs
grep -rn '루시아 발렌타인\|"루시아"' OpenMascotAI_Client/Assets/Scripts --include=*.cs
grep -rn 'LLM_CHARACTER_NAME: str = ""\|LLM_CHAT_FORMAT: str = ""' OpenMascotAI_Server/Core
git status --short; git log --oneline 07ade7bf..HEAD
```
Expected: 첫째는 `AppSettings.cs` 의 두 줄 — `LegacyDefaultId = "Lucia"` 와 `UpgradeSchema` 요약 주석(`characters.states["Lucia"]` — v1 승격 설명이라 맞다), 둘째는 두 줄 — `LegacyMigration.cs` 의 `CallName` 기본값과 `ChatSpeakerName.cs` 의 요약 주석(옛 기본값이 다르다는 설명), 셋째 출력 없음, `git status` 깨끗(`CharacterPacks/` 는 무시 대상), 커밋 7개(Task 2·3·4·5·6·7·8).

---

### Task 10: 그림 다시 찍기 — 멈추고 허락 받기

이 Task는 화면 전체를 덮는 무인 촬영이라 **사용자 허락 없이는 실행하지 않는다**. Task 9까지 끝나도 이 계획은 여기서 멈춘다(릴리스 계획은 이 Task 없이 진행할 수 있다).

- [ ] **Step 1: 멈추고 사용자에게 '촬영 진행' 허락을 받는다**

사용자에게 보낼 내용: "기본 캐릭터가 히요리로 바뀌어 설명서 그림 6장(한·영 두 벌)을 다시 찍어야 합니다(`docs/manual/SHOTLIST.md` 6차 목록). 무인 4장(`settings-character`·`settings-voice`·`mapping`·`mapping-advanced`)은 촬영 도구가 찍는 동안 화면 전체를 어두운 창으로 덮습니다. 캐릭터 앱(사용자 앱)은 꺼 두셔야 합니다. 준비되면 '촬영 진행'이라고 말씀해 주세요. `desktop.png`·`chat.png` 는 직접 찍으셔야 합니다(SHOTLIST '직접 찍는 그림')." 사용자 답을 기다린다. **'촬영 진행' 말고는 허락으로 보지 않는다.**

- [ ] **Step 2: (허락 뒤) 무인 촬영**

전제: 이 변경과 히요리 팩이 든 확인용 빌드 폴더(제품 이름이 `OpenMascotAI … Check` — 릴리스 계획 Task 6의 시험판 1.0.0 빌드 `…\omrel\out\new100` 이 해당한다). 사용자가 마지막으로 입력한 뒤 몇 분이 지났는지(입력 유휴 시간) 먼저 보고, 사용 중이면 다시 묻는다.

Run(Bash, 저장소 루트):
```bash
/c/Users/<사용자>/.conda/envs/projectLucia/python.exe -X utf8 scripts/docs/shoot_client.py \
  "<확인용 빌드 폴더>" /c/Users/<사용자>/AppData/Local/Temp/oma-hiyori-tools/shots --lang both --runs tabs,menu-mapping,mapping-advanced
```
Expected: `shots/ko/`·`shots/en/` 에 그림이 쌓인다. 도구가 개인정보·투명 창 검사로 지운 묶음이 있으면 그 까닭을 보고 다시 묻는다.

- [ ] **Step 3: 한 장씩 보고 옮기기**

`settings-character.png`(캐릭터 칸 `[2D] 히요리`)·`settings-voice.png`(`켜면 '히요리'가 들어간 말에만 반응해요` / 영어는 같은 줄의 영어 글)·`mapping.png`·`mapping-advanced.png` 를 언어마다 Read로 열어 본 뒤 `docs/manual/ko/images/client/`·`docs/manual/en/images/client/` 의 같은 이름에 덮어쓴다(같은 실행이 찍은 다른 그림은 5차 목록 일이므로 이번에는 옮기지 않는다 — 사용자가 함께 하자고 하면 5차 목록 표대로).

- [ ] **Step 4: 목록 갱신과 커밋**

`docs/manual/SHOTLIST.md` 6차 목록 표의 무인 네 줄 '찍는 법' 칸 뒤에 ` — 완료(YYYY-MM-DD)` 를 붙이고(실제 날짜), 직접 두 장이 남았음을 진행 표시 줄에 적는다. 그 뒤:
```bash
git add docs/manual/SHOTLIST.md docs/manual/ko/images/client docs/manual/en/images/client
git commit -m "docs(manual): 기본 캐릭터 히요리 그림 다시 찍음 — settings-character·settings-voice·mapping·mapping-advanced(한·영)" \
  -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```
`desktop.png`·`chat.png` 는 사용자가 찍어 주면 같은 방법으로 넣는다.

---

## 자체 검토(스펙 3-0·7절 대조)

| 스펙 요구 | Task |
|---|---|
| 동봉 팩 `CharacterPacks/hiyori` = `Builds/Characters/hiyori` 사본(원본 읽기만), `displayName` 만 `히요리`, `CharacterPacks/Lucia` 는 남김 | 1(원자적 이름 바꾸기·원본 해시 대조·이미 있으면 멈춤) |
| 기본 id `"hiyori"`(소문자) — `CharacterPaths.DefaultId`·`CharactersSettings.DefaultId` | 3 Step 7·8 + 시험 Step 1·3 |
| 허용 목록 식 그대로 → `hiyori`·`DefaultVrma`, 루시아 빠짐 | 3 Step 1(`ShouldShipPackDir("Lucia") == false`) |
| v1 승격은 `"Lucia"` 고정 상수 `LegacyDefaultId` | 3 Step 8(3) + 시험 Step 3(3) |
| `voice.callName` → `"히요리"`, `ChatSpeakerName.DefaultCharacterName` → `"히요리"`(영어 `Hiyori`) | 3 Step 8(2)·10·12 + 시험 Step 4·5 |
| `LegacyMigration` 의 `CallName` 기본값은 옛 값 그대로 | 3 Step 9(그 줄은 고치지 않음) + 시험 Step 4 |
| 기본값을 단정하는 EditMode 시험은 새 기본값, `"Lucia"` 를 임의 id로 쓰는 시험은 그대로 | 2(정리 — 고유 수치는 루시아 팩 직접, 기본 동작은 `DefaultId` 추종)·3(새 기본값 단정), 그대로 두는 목록은 Task 2 머리 |
| 서버 코드 기본값 — 이름 `"히요리"`, 설명 = 부록 A, `_apply_llm_character` 기본값도 같게, 저장값(빈 문자열 포함)은 그대로 | 4 Step 5 + 시험 Step 1 |
| 설명은 `Core/llm/default_concept.txt`(UTF-8) 파일, 없거나 못 읽으면 `""`·기동 막지 않음 | 4 Step 4·5(1) + 시험(파일 없음·폴더·깨진 UTF-8) |
| '처음 설정' ③이 처음부터 준비됨 — 서버 시험과 설명서(first-run·install-server ③·server/character, 한·영) | 4 Step 2(readiness 시험)·6 Step 1~4(+ monitoring.md 표) |
| 관리 패널 예시 `"예: 히요리 기본"`(영어 `e.g. Hiyori default`) | 5 |
| 코드 주석 속 루시아는 그대로 | 공통 규칙(고치는 줄의 주석만 맞춘다) |
| 설명서 예시 — `client/jarvis.md`·`server/llm.md`(한·영) | 6 Step 5 |
| `README.md` 동봉 팩 줄 | 7 Step 1(+ 클라 README Step 2) |
| `THIRD_PARTY_NOTICES.md` 1·4절 — 히요리(`hiyori_free_t08`, © Live2D Inc.), 4절 사용자 확인 항목(판단하지 않음) | 7 Step 3·4 |
| 캐릭터가 보이는 그림 다시 찍기는 '촬영 진행' 뒤에만, `chat.png` 는 표시만 | 8(표시)·10(멈춤·허락) |
| 7절 시험 — 서버(DB 없음·NULL → 히요리, 빈 문자열·기존 값 그대로, 파일 없음 → `""`) | 4 Step 1 |
| 7절 시험 — EditMode(기본 id·부르는 이름·대화 기록 이름·v1 승격 `"Lucia"`·허용 목록에 루시아 없음) | 3 Step 1~5 |
| 7절 시험 — 릴리스 zip 목록(`CharacterPacks/hiyori` 있음·`Lucia` 없음), 시험판 실행 로그 기본 캐릭터 히요리 | 범위 밖 — 릴리스 계획 Task 7·8 |

자리 표시 점검: "TBD"·"나중에"·"적절히" 없음. 실행할 때 정해지는 값은 Task 10의 확인용 빌드 폴더와 날짜뿐이고, 그 단계에서 어디서 얻는지 적었다. 이름 일관성: `LuciaPack.Id`·`LuciaPack.CopyTo`·`LuciaPack.Stage`·`DefaultPack.Dir`·`DefaultPack.RequireOrIgnore` 는 Task 2 Step 1에서 정의하고 Task 2·3에서만 쓴다. `CharactersSettings.LegacyDefaultId` 는 Task 3 Step 8에서 정의하고 같은 Task Step 8(3)·9에서 쓴다(시험은 이 상수를 직접 부르지 않아 빨간불 단계에서도 컴파일된다). 서버의 `DEFAULT_CHARACTER_NAME`·`DEFAULT_CONCEPT_PATH`·`_read_default_concept`·`DEFAULT_CHARACTER_CONCEPT` 는 Task 4 Step 5(1)에서 정의하고 시험(Step 1)이 같은 이름을 쓴다.

스펙 밖으로 같은 취지에서 더한 것(실행 전 오케스트레이터가 빼도 된다): ① `LegacyMigration` 의 옛 위치·크기 행도 `LegacyDefaultId` 로(안 하면 기존 `LegacyMigrationTests`·`SettingsServiceTests` 가 `"Lucia"` 행을 못 찾아 깨지고, 루시아 시절 위치가 히요리에 붙는다), ② 호출명 대체값 `"루시아"` → `"히요리"`(`StreamingSampleMic.Pipeline.cs`), ③ `OpenMascotAI_Client/README.md` 동봉 팩 줄, ④ `server/monitoring.md` 처음 설정 표 ③ 줄, ⑤ 재시작 키 시험 둘의 예시 이름(새 기본값과 겹친다), ⑥ `AppSettings.cs:45` 의 기본 id를 적은 주석 한 줄.

남기는 것(일부러 고치지 않음): 메인 씬 말풍선 이름 라벨의 처음 글 `루시아 발렌타인`(실행하면 `voice.callName` 으로 덮인다 — 그래서 캐릭터 앱 번역 표의 `루시아 발렌타인` 항목도 남는다), `seed_shots.py`·관리 패널 그림의 예시 프로필 `루시아`(관리 패널 그림은 이 계획 범위 밖), 목소리(GptSoVits 안 루시아 목소리 모델 — 스펙 결정).
