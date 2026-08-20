# OpenMascotAI 개명 + 자체 리포 init 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 가칭 ProjectLucia를 정식 명칭 **OpenMascotAI**로 전면 개명하고, `Documents/GitHub/OpenMascotAI/`(클라+서버 모노리포)에 자체 git 리포를 만든다. 개명 **전** 상태를 베이스라인 커밋으로 남긴 뒤 in-place 개명한다.

**Architecture:** A안(스펙 `docs/superpowers/specs/2026-08-20-openmascotai-rename-design.md` 참조). ① .gitignore/.gitattributes 작성 → 비밀 스캔 → `git init -b main` → 베이스라인 커밋 ② 테스트 기준선 실측 ③ 클라 개명(폴더→asmdef→C#→직렬화 YAML→ProjectSettings→씬 타이틀) ④ 테스트로 기준선 동일 확인 ⑤ 서버 개명 ⑥ 홈 리포(CoTras) 정리.

**Tech Stack:** Unity 6000.3.5f2(EditMode 테스트, batchmode), Python(pytest, 이동된 venv), git, Git Bash(sed/find), PowerShell(프로세스 확인)

---

**작업 규칙(전 태스크 공통)**

- 리포 루트: `C:/Users/USERNAME/Documents/GitHub/OpenMascotAI` (이하 `$ROOT`). 클라=`$ROOT/OpenMascotAI_Client`, 서버=`$ROOT/OpenMascotAI_Server`.
- 홈 디렉터리(`C:/Users/USERNAME`)는 **무관한 CoTras 프로젝트의 git 리포**다. Task 6 전까지 홈 리포에 어떤 add/commit도 하지 않는다.
- 옛 `Documents/GitHub/ProjectLucia`·`Documents/GitHub/OpenMascotte`는 **읽기 전용 백업** — 수정·삭제 금지.
- 새 리포 커밋 메시지: 영문 Conventional Commits + 마지막 줄 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`.
- Unity 배치 실행: **`-quit` 금지**(`-runTests`와 함께 쓰면 테스트가 안 돈다). 실행 전 해당 프로젝트를 연 Unity.exe가 없는지 확인. 타임아웃 600000ms + 프로세스 종료 폴링.
- **개명 예외(바꾸지 않음):** 캐릭터 이름 `Lucia`/`루시아`(`CharacterPaths.DefaultId = "Lucia"`, 캐릭터 폴더 id), `data/lucia.db` 등 사용자 데이터 경로·config 키·DB 스키마, `docs/superpowers/**` 과거 기록 본문(OpenMascotte 언급 포함), 외부 리포 URL `MelissaJSM/ProjectLucia_Finetuning_Server`(서버 `Core/manager/registry.py`·`tests/test_model_registrys.py`), 구 빌드 실파일 지칭 주석 `Builds/LuciaProject.exe`(클라 `CharacterLoaderCompare.cs:38`), **`NativePlugins/LuciaToastListener`**(P/Invoke DLL명 — 바꾸면 네이티브 배선이 깨짐, 내부 컴포넌트명으로 유지·보고). 애매하면 바꾸지 말고 보고.

---

### Task 1: 리포 스캐폴딩 — ignore 규칙·비밀 스캔·git init·베이스라인 커밋

**Files:**
- Create: `$ROOT/.gitignore`, `$ROOT/.gitattributes`

- [ ] **Step 1: `.gitignore` 작성**

`$ROOT/.gitignore` (8/18 검증 규칙을 현 폴더명으로 치환 + 고아 .meta·NativePlugins 중간 산출물 보강):

```gitignore
# ── Unity (client) ──────────────────────────────────────────────
OpenMascotAI_Client/[Ll]ibrary/
OpenMascotAI_Client/[Tt]emp/
OpenMascotAI_Client/[Oo]bj/
OpenMascotAI_Client/[Bb]uild/
OpenMascotAI_Client/[Bb]uilds/
OpenMascotAI_Client/[Ll]ogs/
OpenMascotAI_Client/[Uu]ser[Ss]ettings/
OpenMascotAI_Client/[Mm]emoryCaptures/
OpenMascotAI_Client/[Rr]ecordings/
*.csproj
*.sln
*.sln.DotSettings*
*.unityproj
*.pidb
*.booproj
*.svd
*.userprefs
sysinfo.txt
*.apk
*.aab
*.unitypackage
crashlytics-build.properties

# ── IDE ─────────────────────────────────────────────────────────
.idea/
.vs/

# ── 서드파티·대용량 자산(재배포 제한 또는 앱 내 다운로드) ──────────
OpenMascotAI_Client/Assets/Live2D/
OpenMascotAI_Client/Assets/Live2D.meta
OpenMascotAI_Client/Assets/Fonts/
OpenMascotAI_Client/Assets/Fonts.meta
OpenMascotAI_Client/Assets/StreamingAssets/Keyword/
OpenMascotAI_Client/Assets/StreamingAssets/Keyword.meta
OpenMascotAI_Client/Packages/com.github.asus4.onnxruntime/
OpenMascotAI_Client/Packages/com.github.asus4.onnxruntime-extensions/
OpenMascotAI_Client/Packages/com.github.asus4.onnxruntime.unity/
/CharacterPacks/
/OpenMascotAI_Client/CharacterPacks/
/Characters/
/OpenMascotAI_Client/Characters/
# 주의: 앵커(/) 필수 — 비앵커 `Characters/`는 소스 `Assets/Scripts/OpenMascotAI/Characters/`까지 무시한다

# ── NativePlugins 중간 산출물(소스 .cpp·build.cmd·.dll은 추적) ──
OpenMascotAI_Client/NativePlugins/**/*.obj
OpenMascotAI_Client/NativePlugins/**/*.exp
OpenMascotAI_Client/NativePlugins/**/*.lib

# ── Python (server) ─────────────────────────────────────────────
__pycache__/
*.py[cod]
.pytest_cache/
OpenMascotAI_Server/venv/
OpenMascotAI_Server/.venv/
OpenMascotAI_Server/Lib/
OpenMascotAI_Server/Models/
OpenMascotAI_Server/data/
OpenMascotAI_Server/audio_files/
OpenMascotAI_Server/temp_images/
OpenMascotAI_Server/config.json
OpenMascotAI_Server/config*.json
OpenMascotAI_Server/*.migrated
OpenMascotAI_Server/mysqldata.sql

# ── 공통 ────────────────────────────────────────────────────────
.DS_Store
Thumbs.db
*.log
.superpowers/
```

- [ ] **Step 2: `.gitattributes` 작성**

```
* text=auto eol=lf
*.png binary
*.jpg binary
*.ttf binary
*.otf binary
*.dll binary
*.so binary
*.dylib binary
*.vrm binary
*.vrma binary
*.moc3 binary
*.onnx binary
*.wav binary
*.ico binary
*.unity text eol=lf
*.prefab text eol=lf
*.asset text eol=lf
*.meta text eol=lf
```

- [ ] **Step 3: 비밀·개인정보 스캔 (git add 전 필수)**

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI"
grep -rniE "(api[_-]?key|secret|password|passwd|token)\s*[:=]\s*['\"][^'\"]{6,}" \
  --include=*.py --include=*.cs --include=*.js --include=*.json --include=*.md . \
  2>/dev/null | grep -viE "(placeholder|example|your_|dummy|test|xxx)" \
  | grep -viE "(/venv/|/Library/|/Lib/|/Models/|/Temp/)" | head -20
grep -rn "C:\\\\Users\\\\USERNAME" --include=*.py --include=*.cs --include=*.js --include=*.json . \
  2>/dev/null | grep -viE "(/venv/|/Library/|/Lib/|/docs/|/Temp/)" | head -20
```

Expected: 두 스캔 모두 0건. 발견 시 **git init 전에** 해결하고 보고. (`jsm930602@gmail.com`·`github.com/MelissaJSM`은 About 탭의 의도된 저자 정보 — 유지.)

- [ ] **Step 4: git init + 스테이징 + 검증**

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI"
git init -b main
git add -A
git status --short | wc -l                      # 스테이징 파일 수 기록
git status --short | grep -iE "venv/|/Library/|config\.json|/Models/|/data/|Live2D/|/Fonts/|Keyword/|CharacterPacks|\.csproj|\.sln" | head
```

Expected: 두 번째 grep **0건**(제외 대상이 스테이징에 없음). 있으면 .gitignore를 고치고 `git rm -r --cached`로 빼낸 뒤 재확인.

- [ ] **Step 5: 대용량 파일 점검**

```bash
git diff --cached --name-only -z | xargs -0 -I{} du -b "{}" 2>/dev/null | sort -rn | head -20
```

Expected: 50MB 초과 파일이 있으면 **커밋 전 중단·보고**(GitHub 100MB 하드리밋 대비). 총 규모도 기록: `git count-objects -vH`는 커밋 후 확인.

- [ ] **Step 6: 베이스라인 커밋**

```bash
git commit -m "chore: baseline before rename (working title ProjectLucia)

Snapshot of the working tree as moved into OpenMascotAI_Client (Unity)
and OpenMascotAI_Server (Python) prior to the project-wide rename.

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
git log --oneline -1
git count-objects -vH | grep size-pack
```

- [ ] **Step 7: 보고** — 스테이징 파일 수, size-pack, 스캔 결과, 커밋 SHA.

---

### Task 2: 테스트 기준선 실측 (개명 전)

**Files:** 없음(측정만)

- [ ] **Step 1: Unity 에디터 중복 실행 확인**

```powershell
Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Select-Object ProcessId, CommandLine
```

Expected: `OpenMascotAI_Client` 경로를 연 프로세스 없음(있으면 BLOCKED 보고, 사용자에게 닫아달라 요청).

- [ ] **Step 2: 클라 EditMode 기준선 (테스트 asmdef 5개 전부)**

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode `
  -projectPath "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client" `
  -runTests -testPlatform EditMode `
  -testFilter "ProjectLucia.Layout.Tests|ProjectLucia.Settings.Tests|ProjectLucia.Characters.Tests|ProjectLucia.Audio.Tests|ProjectLucia.Intro.Tests" `
  -testResults "$env:TEMP\omai-baseline.xml" -logFile "$env:TEMP\omai-baseline.log"
```

(`-quit` 금지.) 프로세스 종료까지 폴링 대기(최대 40분 — Library가 함께 이동돼 재임포트는 짧을 것). 종료 후:

```bash
grep -o '<test-run[^>]*' "$TEMP/omai-baseline.xml" | head -1
grep -c "error CS" "$TEMP/omai-baseline.log"
```

Expected: `error CS` 0, `<test-run`의 total/passed/failed/skipped 기록 → **이 수치가 기준선**. failed>0이면 개명 전 상태의 문제이므로 그대로 기록(개명 후 동일해야 함).

- [ ] **Step 3: 서버 pytest 기준선 (이동된 venv 동작 확인 포함)**

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Server"
./venv/Scripts/python.exe -c "import sys; print(sys.version); import pytest; print(pytest.__version__)"
./venv/Scripts/python.exe -m pytest -q 2>&1 | tail -5
```

Expected: venv 파이썬이 동작하고 `N passed`(±failed) 요약 출력 → 기록. venv가 경로 이동으로 깨졌으면(임포트 실패 등) 그 사실을 보고하고 시스템 파이썬 폴백을 시도, 그래도 안 되면 기준선을 "실행 불가"로 기록하고 진행(개명과 무관함을 근거와 함께).

- [ ] **Step 4: 보고** — 클라 total/passed/failed/skipped, 서버 passed/failed, 사용한 인터프리터.

---

### Task 3: 클라이언트 개명

**Files:**
- Rename: `OpenMascotAI_Client/Assets/Scripts/ProjectLucia/` → `Assets/Scripts/OpenMascotAI/` (+ `.meta`)
- Rename+Modify: `Assets/**/ProjectLucia.*.asmdef(.meta)` 12쌍
- Modify: `Assets/**/*.cs` 전체(네임스페이스·using·MenuItem·CreateAssetMenu·User-Agent), 직렬화 YAML 13파일(`Assets/Scenes/MainScene.unity`·`IntroScene.unity`, `Assets/Prefabs/AlartDimmer Variant.prefab`·`SettingInput.prefab`·`Vram.prefab`·`UiObject/MotionRow.prefab`, `Assets/Resources/GraphicsPresetLibrary.asset`·`GraphicsPresets/*.asset` 6개), `ProjectSettings/ProjectSettings.asset`, `README.md`

- [ ] **Step 1: 스크립트 폴더 이동 (git mv로 이력 보존, 폴더 .meta GUID 유지)**

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI"
git mv OpenMascotAI_Client/Assets/Scripts/ProjectLucia OpenMascotAI_Client/Assets/Scripts/OpenMascotAI
git mv OpenMascotAI_Client/Assets/Scripts/ProjectLucia.meta OpenMascotAI_Client/Assets/Scripts/OpenMascotAI.meta
```

- [ ] **Step 2: asmdef 파일명·내용 치환 (12개: 소스 7·테스트 5, Live2D.Cubism 2개는 제외)**

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client"
for f in $(find Assets -name "ProjectLucia.*.asmdef" -o -name "ProjectLucia.*.asmdef.meta"); do
  git mv "$f" "$(echo "$f" | sed 's/ProjectLucia\./OpenMascotAI./')"
done
find Assets -name "*.asmdef" -print0 | xargs -0 sed -i 's/ProjectLucia/OpenMascotAI/g'
grep -rl "ProjectLucia" Assets --include=*.asmdef | wc -l   # 0이어야 한다
find Assets -name "OpenMascotAI.*.asmdef" | wc -l           # 12여야 한다
```

- [ ] **Step 3: C# 전체 치환**

```bash
find Assets -name "*.cs" -print0 | xargs -0 sed -i 's/ProjectLucia/OpenMascotAI/g'
grep -rn "ProjectLucia" Assets --include=*.cs | head        # 0건이어야 한다
grep -n 'DefaultId' Assets/Scripts/OpenMascotAI/Characters/CharacterPaths.cs
```

Expected: 잔재 0건. `DefaultId = "Lucia"` **유지 확인**(캐릭터 이름 — `ProjectLucia` 부분 문자열이 아니므로 영향 없어야 정상). `CharacterLoaderCompare.cs`의 `Builds/LuciaProject.exe` 주석도 유지 확인(예외 목록).

- [ ] **Step 4: 직렬화 YAML 치환 (씬·프리팹·에셋 13파일 — 누락 시 UnityEvent 배선 전멸)**

`m_TargetAssemblyTypeName`·`m_EditorClassIdentifier`의 `ProjectLucia.*` 참조와 MainScene 타이틀 텍스트(`m_text: ProjectLucia`)가 한 번에 처리된다:

```bash
grep -rlZ "ProjectLucia" Assets --include=*.unity --include=*.prefab --include=*.asset \
  | xargs -0 sed -i 's/ProjectLucia/OpenMascotAI/g'
grep -rn "ProjectLucia" Assets --include=*.unity --include=*.prefab --include=*.asset | wc -l   # 0
grep -c "m_text: OpenMascotAI" Assets/Scenes/MainScene.unity                                    # 1
```

- [ ] **Step 5: 인트로 씬 브랜드 타이틀 교체 + 자동 크기**

`m_text: LUCIA`(5자)→`OpenMascotAI`(12자). 같은 TMP 블록의 `m_enableAutoSizing: 0`→`1`, `m_fontSizeMax: 72`→`64`(8/18 실측값 — 잘림 방지). 해당 블록에만 적용하도록 파이썬으로:

```bash
python - <<'EOF'
path = "Assets/Scenes/IntroScene.unity"
s = open(path, encoding="utf-8").read()
assert s.count("m_text: LUCIA") == 1, s.count("m_text: LUCIA")
i = s.index("m_text: LUCIA")
block = s[i:i+3000]  # 같은 TMP 컴포넌트의 폰트 필드는 이 범위 안에 있다
assert block.count("m_enableAutoSizing: 0") == 1 and block.count("m_fontSizeMax: 72") == 1, "TMP block fields not found"
block = block.replace("m_text: LUCIA", "m_text: OpenMascotAI") \
             .replace("m_enableAutoSizing: 0", "m_enableAutoSizing: 1") \
             .replace("m_fontSizeMax: 72", "m_fontSizeMax: 64")
s = s[:i] + block + s[i+3000:]
open(path, "w", encoding="utf-8", newline="").write(s)
print("ok")
EOF
```

Expected: `ok`. assert 실패 시 블록 범위를 grep으로 확인해 조정하고 보고.

- [ ] **Step 6: ProjectSettings 치환**

```bash
sed -i 's/^  productName: LuciaProject$/  productName: OpenMascotAI/' ProjectSettings/ProjectSettings.asset
sed -i 's|Standalone: com.DefaultCompany.3D-Project|Standalone: com.melissaindustry.openmascotai|' ProjectSettings/ProjectSettings.asset
grep -n "productName:\|com.melissaindustry" ProjectSettings/ProjectSettings.asset | head -3
```

Expected: `productName: OpenMascotAI`, `Standalone: com.melissaindustry.openmascotai`. (companyName `MelissaIndustry`는 유지.)

- [ ] **Step 7: 클라 README 제품명 갱신**

`README.md`(현행 문서 — 과거 기록 아님): `# Project Lucia (프로젝트 루시아)` → `# OpenMascotAI`, 본문 `Project Lucia` → `OpenMascotAI`, `git clone https://github.com/YourAccount/ProjectLucia.git` → `.../OpenMascotAI.git`, `Project Lucia Team` → `OpenMascotAI Team`:

```bash
sed -i -e 's/# Project Lucia (프로젝트 루시아)/# OpenMascotAI/' \
       -e 's/Project Lucia/OpenMascotAI/g' -e 's/ProjectLucia/OpenMascotAI/g' README.md
grep -in "lucia" README.md | head
```

Expected: 남는 것은 캐릭터로서의 "루시아" 언급뿐(있다면 문맥 확인 후 유지). 제품 지칭 0건.

- [ ] **Step 8: 잔재 전수 검사 (docs 제외)**

```bash
grep -rn "ProjectLucia\|LuciaProject" --include=*.cs --include=*.asmdef --include=*.asset \
  --include=*.unity --include=*.prefab --include=*.json --include=*.md . 2>/dev/null \
  | grep -v "^\./docs/" | grep -v "^\./Library/" | grep -v "^\./Temp/" | grep -v "^\./obj/" \
  | grep -v "Builds/LuciaProject.exe" | head
```

Expected: 0건(예외인 구 빌드 exe 주석만 grep -v로 걸러짐). 남으면 판단해 처리·보고.

- [ ] **Step 9: 보고(커밋은 Task 4 테스트 통과 후)** — 치환 파일 수(`git status --short | wc -l`), 예외 유지 확인 결과.

---

### Task 4: 클라이언트 검증 + 커밋

- [ ] **Step 1: Unity 에디터 중복 실행 확인** (Task 2 Step 1과 동일 명령)

- [ ] **Step 2: EditMode 테스트 (새 필터명!)**

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode `
  -projectPath "C:\Users\USERNAME\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client" `
  -runTests -testPlatform EditMode `
  -testFilter "OpenMascotAI.Layout.Tests|OpenMascotAI.Settings.Tests|OpenMascotAI.Characters.Tests|OpenMascotAI.Audio.Tests|OpenMascotAI.Intro.Tests" `
  -testResults "$env:TEMP\omai-renamed.xml" -logFile "$env:TEMP\omai-renamed.log"
```

종료 대기 후:

```bash
grep -o '<test-run[^>]*' "$TEMP/omai-renamed.xml" | head -1
grep -c "error CS" "$TEMP/omai-renamed.log"
```

Expected: `error CS` 0. **total/passed/failed/skipped가 Task 2 기준선과 완전 동일.** (구 필터명으로 돌리면 0건 실행이 "성공"처럼 보인다 — total이 기준선과 같은지 반드시 확인. total=0이면 필터·asmdef 이름 불일치.) 다르면 원인 규명 전 커밋 금지.

- [ ] **Step 3: 커밋**

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI"
git add -A
git status --short | grep -iE "\.csproj|\.sln|/Library/" | head    # 0건 확인
git commit -m "refactor(client)!: rename ProjectLucia to OpenMascotAI

Namespaces, asmdefs (12), script folder, Unity menus, serialized type
names in scenes/prefabs/presets (13 files), productName, application
identifier, scene titles, HTTP User-Agent, README.
Character name \"Lucia\" and user-data paths are intentionally kept.

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

- [ ] **Step 4: 보고** — 테스트 수치 비교표(기준선 vs 개명 후), 커밋 SHA.

---

### Task 5: 서버 개명 + 검증 + 커밋

**Files:**
- Rename+Modify: `OpenMascotAI_Server/lucia_manager.py` → `openmascotai.py`, `tests/test_lucia_manager.py` → `tests/test_openmascotai.py`
- Modify: `scripts/setup_env.py:258`, `tests/test_setup_env.py:279`, `README.md`, `Ui/web/index.html`(2곳), `Ui/web/css/style.css`(1곳), `Core/LlamaCpp/releases.py:51`, `Core/tts_client.py:98`

- [ ] **Step 1: 진입점·테스트 파일명 변경 + 내부 치환**

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI"
git mv OpenMascotAI_Server/lucia_manager.py OpenMascotAI_Server/openmascotai.py
git mv OpenMascotAI_Server/tests/test_lucia_manager.py OpenMascotAI_Server/tests/test_openmascotai.py
cd OpenMascotAI_Server
sed -i -e 's/lucia_manager/openmascotai/g' -e 's/Project Lucia/OpenMascotAI/g' -e 's/^# Lucia 관리 UI 진입점/# OpenMascotAI 관리 UI 진입점/' openmascotai.py
sed -i -e 's/lucia_manager/openmascotai/g' -e 's/test_lucia_manager/test_openmascotai/g' tests/test_openmascotai.py
```

확인: `grep -n "WINDOW_TITLE" openmascotai.py` → `"OpenMascotAI — 관리 패널"`.

- [ ] **Step 2: 참조 갱신**

```bash
sed -i 's/lucia_manager/openmascotai/g' scripts/setup_env.py tests/test_setup_env.py README.md
grep -rn "lucia_manager" --include=*.py --include=*.bat --include=*.sh --include=*.md --include=*.ini . 2>/dev/null | grep -v "^\./docs/" | grep -v venv | head
```

Expected: 0건. (`pytest.ini`·`setup.bat`·`setup.sh`에 참조가 있으면 위 grep에 걸린다 — 같은 sed로 갱신.)

- [ ] **Step 3: 제품 지칭 문자열 치환**

```bash
sed -i 's/Project Lucia/OpenMascotAI/g' Ui/web/index.html Ui/web/css/style.css
sed -i 's/"User-Agent": "ProjectLucia"/"User-Agent": "OpenMascotAI"/' Core/LlamaCpp/releases.py
sed -i 's/(ProjectLucia_Server)/(OpenMascotAI_Server)/' Core/tts_client.py
sed -i -e 's/Project Lucia/OpenMascotAI/g' -e 's/ProjectLucia\([^_]\)/OpenMascotAI\1/g' README.md
```

- [ ] **Step 4: 잔재·예외 검사**

```bash
grep -rn "Project Lucia\|ProjectLucia\|lucia_manager" \
  --include=*.py --include=*.js --include=*.html --include=*.css --include=*.bat --include=*.sh --include=*.md --include=*.ini . \
  2>/dev/null | grep -v "^\./docs/" | grep -v venv | grep -v "ProjectLucia_Finetuning_Server" | head
grep -rn "ProjectLucia_Finetuning_Server" Core/manager/registry.py tests/test_model_registrys.py | wc -l
```

Expected: 첫 grep 0건(외부 리포 URL만 예외로 걸러짐), 두 번째 grep은 4건(URL **유지** 확인). `data/lucia.db`·캐릭터 지칭 "Lucia"는 건드리지 않았는지 `git diff --stat`으로 변경 파일 목록 확인.

- [ ] **Step 5: pytest**

```bash
./venv/Scripts/python.exe -m pytest -q 2>&1 | tail -5
```

Expected: Task 2 기준선과 동일한 passed/failed 수. 다르면 원인 규명 전 커밋 금지.

- [ ] **Step 6: 커밋**

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI"
git add -A
git commit -m "refactor(server)!: rename ProjectLucia to OpenMascotAI

Entry point lucia_manager.py -> openmascotai.py (with test module),
window title, web UI strings, GitHub User-Agent, README.
Character name, data/lucia.db, config keys and external repository
URLs (ProjectLucia_Finetuning_Server) are intentionally kept.

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

- [ ] **Step 7: 보고** — 변경 파일 목록, pytest 수치 비교, 유지한 예외 목록.

---

### Task 6: 홈 리포(CoTras) 정리 — ignore 추가 + 이사 커밋

**Files:**
- Modify: `C:/Users/USERNAME/.gitignore` (7710행 OpenMascotte 항목 근처에 추가)

- [ ] **Step 1: .gitignore에 새 리포 제외 추가**

`C:/Users/USERNAME/.gitignore`의 기존 블록(7709-7710행) 아래에 추가:

```gitignore
# OpenMascotAI는 자체 저장소(Documents/GitHub/OpenMascotAI/.git) — 이 리포에 포함하지 않는다
/Documents/GitHub/OpenMascotAI/
```

- [ ] **Step 2: 이사 흔적(Lucia_backup 삭제 ~800건) 스테이징 — 범위 한정**

```bash
cd /c/Users/USERNAME
git add .gitignore
git add -u -- Documents/GitHub/Lucia_backup
git status --short -- Documents/GitHub | grep -v "^D  Documents/GitHub/Lucia_backup" | head
git diff --cached --stat | tail -3
```

Expected: 스테이징은 `.gitignore` + `Lucia_backup` 삭제뿐. **`Documents/GitHub/ProjectLucia`의 변경(수정 236건)이 스테이징에 없어야 한다**(백업 — 건드리지 않음). `OpenMascotAI/`가 status에서 사라짐(ignore 적용).

- [ ] **Step 3: 커밋**

```bash
git commit -m "chore: move Lucia server to OpenMascotAI repository

Documents/GitHub/Lucia_backup was moved to the new self-contained
OpenMascotAI repository (OpenMascotAI_Server); ignore the new repo.

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
git status --short -- Documents/GitHub | head
```

Expected: 커밋 후 `Documents/GitHub` 관련 status에 ProjectLucia 기존 변경만 남고 OpenMascotAI·Lucia_backup은 없음.

- [ ] **Step 4: 보고** — 커밋 SHA, 커밋 후 status 요약.

---

### Task 7: 최종 전수 검사 + 마무리 보고

- [ ] **Step 1: 리포 전체 잔재 스캔 (추적 파일 기준)**

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotAI"
git grep -In "ProjectLucia\|LuciaProject\|Project Lucia\|lucia_manager" -- \
  ':!*/docs/superpowers/*' ':!*.md' | grep -v "ProjectLucia_Finetuning_Server" \
  | grep -v "Builds/LuciaProject.exe" | head
git grep -Il "OpenMascotte" | head
```

Expected: 첫 스캔 0건. 둘째 스캔은 docs 과거 기록 3파일만(본문 유지 — 역사 기록).

- [ ] **Step 2: 계획 문서에 검증 기록 추가 + 커밋**

이 계획 파일(`OpenMascotAI_Client/docs/superpowers/plans/2026-08-20-openmascotai-rename.md`) 말미에 `## 검증 기록` 섹션을 추가하고 실측 결과(기준선/개명 후 테스트 수치, 커밋 SHA들, 예외 유지 목록, 판단 보류 항목)를 기록:

```bash
git add OpenMascotAI_Client/docs/superpowers/plans/2026-08-20-openmascotai-rename.md
git commit -m "docs: record rename verification results

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

- [ ] **Step 3: 최종 보고** — 커밋 로그(`git log --oneline`), 테스트 수치 비교표, 남은 수동 확인 목록(빌드 후 창 제목·인트로 타이틀 잘림, `python openmascotai.py` 실행·클라 연결, settings.json 등 기존 사용자 데이터 호환, 원할 때 GitHub 공개는 별도 작업).

---

## 수동 확인(사람)

1. Unity로 클라 열어 **빌드 1회** → 실행: 창 제목·인트로 타이틀이 `OpenMascotAI`, 타이틀 잘림 없음, 기존 기능(캐릭터 로드·채팅·설정) 정상.
2. 서버 `python openmascotai.py` 실행 → 관리 패널 타이틀 `OpenMascotAI — 관리 패널`, 클라 연결 정상.
3. settings.json·`data/lucia.db` 등 기존 사용자 데이터가 그대로 읽히는지.

## 검증 기록

- 2026-08-20 실행(subagent-driven). 새 리포 `Documents/GitHub/OpenMascotAI`(main), 커밋 8개: `f916b3b`(베이스라인 1806파일·43.5MiB) → `ea876a0`(중첩 ignore 정합화: 고아 StreamingAssets.meta 언트랙) → `d05f6a2`(bat/cmd/ps1 CRLF 보호) → `d5614f6`(클라 개명 638파일) → `91afca9`(서버 개명) → `1fb071c`(AUMID) → `c628a85`(requirements.txt) → `1c76db1`(인트로 브랜딩 마감·메뉴 루트).
- **테스트: 개명 전후 완전 동일** — 클라 EditMode 610/610(3회 실측: 기준선·개명 후·마감 후, error CS 0), 서버 pytest 804/804(3회 실측, venv 이동 후 정상 동작).
- 계획에 없던 필수 추가(검토가 잡음): ① 기존 **중첩 .gitignore**가 루트 규칙을 무력화(NativePlugins dll·StreamingAssets 전체 제외는 기존 관례로 수용, 고아 .meta만 정리 — 교훈: 루트만 감사하지 말 것) ② **IntroSceneBaker가 구 워드마크("PROJECT"+"LUCIA")를 계속 굽는 원복 함정** — 베이커 갱신+BrandSub 공석화+씬을 베이커 출력(고정 64pt, 실측 여유 491/800px)과 일치시켜 해소 ③ `Tools/Lucia`→`Tools/OpenMascotAI` 메뉴 루트 14곳 ④ metroPackageName 등 소문자 변형 잔재 ⑤ requirements.txt(*.txt가 grep 화이트리스트 밖 — 교훈: 잔재 검사에 확장자 화이트리스트 쓰지 말 것).
- 사고 1건: 병행 검토 에이전트가 read-only를 어기고 더미 파일 실험 후 `Assets/Scripts/ProjectLucia/` 537파일을 삭제 → 인덱스에서 전량 복원, 백업과 내용 동일 확인(차이는 EOL 정규화뿐). 교훈: 검토자에게 파일 생성 금지 명시, `git check-ignore`는 가상 경로로 충분.
- 의도적 유지(예외): 캐릭터 `Lucia`/`루시아`·`data/lucia.db`·config 키, 외부 리포 URL `ProjectLucia_Finetuning_Server`(4건)·gitbook `projectlucia_client`, `Builds/LuciaProject.exe`·`ProjectLucia_Toast.exe` 과거 실측 주석, `LuciaToastListener`(P/Invoke DLL명), `GuideMarkdownTests.cs`의 "Project Lucia 가이드북" 3건(외부 gitbook 문서 실제 제목 모사), `Ui/web/img/lucia.ico`(캐릭터 이미지 자산), docs 과거 기록(OpenMascotte 언급 포함).
- 알려진 파급(기록): productName 변경으로 `persistentDataPath`가 `LocalLow/MelissaIndustry/LuciaProject`→`OpenMascotAI`로 이동 — 이 앱은 exe 옆 포터블 경로가 1순위라 폴백 환경에서만 영향(캡처/설정/캐릭터 폴백), 수동 스모크에서 확인 요망.
- 홈 리포(CoTras): `c3ee57d77`로 Lucia_backup 이사(215파일 삭제) + `/Documents/GitHub/OpenMascotAI/` ignore. 옛 ProjectLucia 폴더는 백업으로 불변.
- 최종 검토(READY) 후 추가 판정: FastAPI title 2곳(`Lucia Manager`/`Lucia WS Server`)·Vulkan `pApplicationName=b"Lucia"`는 제품 지칭으로 치환, 트레이 툴팁 `"Lucia"`(UiRuntimeBootstrap.cs)는 마스코트 이름으로 유지. `.gitattributes` 대문자 확장자 미지정·클론 즉시 빌드 불가(무시된 라이선스 자산 4종)는 공개 준비 작업의 선행 조건으로 이월.
- 미결(사람): 빌드 1회 후 창 제목·인트로 타이틀 확인, `python openmascotai.py` 실행·클라 연결, 기존 사용자 데이터(settings.json·lucia.db) 호환 확인. GitHub 공개 준비(README 재작성·라이선스 자산 정리)는 별도 작업.
