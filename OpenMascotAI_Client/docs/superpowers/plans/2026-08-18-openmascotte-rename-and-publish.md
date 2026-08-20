# OpenMascotte 정식 명칭 전환 + GitHub 공개 준비 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 가칭 "ProjectLucia"를 정식 명칭 **OpenMascotte**로 전면 개명하고, 클라이언트(Unity)+서버(Python) 모노리포를 **새 git 저장소**로 만들어 사용자가 원할 때 `git push` 한 번으로 공개할 수 있는 상태를 만든다. (실제 GitHub 업로드는 사용자가 직접.)

**Architecture:** 홈 디렉터리 리포(무관한 CoTras 프로젝트)에서 분리해 `Documents/GitHub/OpenMascotte/`에 새 저장소를 만든다. 작업 트리를 **복사**(원본은 백업으로 보존)하면서 대용량·라이선스 자산을 제외하고, 복사본에서 개명(namespace·asmdef·폴더·표시명)을 수행한다. 히스토리는 가져오지 않고 초기 커밋 1개로 시작한다. 검증은 새 경로에서 Unity EditMode 399 테스트 + 서버 pytest.

**Tech Stack:** Unity 6000.3.5f2(Built-in RP, UniVRM, Cubism SDK), Python 서버(FastAPI+pywebview, llama.cpp, GptSoVits, ONNX), git

**결정 사항(2026-08-18 사용자 확정):** ① 전체 개명(코드 네임스페이스·asmdef·폴더·메뉴까지) ② 히스토리 이식 없이 새 출발(커밋 1개) ③ `docs/superpowers` 설계·계획 문서 공개 ④ 인트로 브랜드 타이틀도 앱명으로 교체(캐릭터 이름 "루시아"는 캐릭터로 유지) ⑤ 클라+서버 모노리포 ⑥ 라이선스 자산 최종 정리는 사용자가 나중에(이 계획은 초안 제외 목록과 체크리스트까지)

---

**작업 규칙** — 이 작업은 **새 폴더에서** 진행한다.
- 원본(`Documents/GitHub/ProjectLucia`, `Documents/GitHub/Lucia_backup`)은 **읽기 전용**으로 취급한다. 수정·삭제 금지(백업 겸 폴백).
- 새 저장소 경로: `C:/Users/USERNAME/Documents/GitHub/OpenMascotte`
- 홈 디렉터리는 다른 프로젝트(CoTras)의 git 리포다. 새 폴더는 **자체 `.git`을 가지며 홈 리포에는 절대 add 하지 않는다**(Task 5에서 홈 리포 `.gitignore`에 제외 항목 추가).
- Unity 실행 전 `Get-CimInstance Win32_Process -Filter "Name='Unity.exe'"`로 **해당 프로젝트 경로를 연 에디터가 없는지** 확인(있으면 BLOCKED 보고). 새 경로 첫 실행은 에셋 임포트로 **10~40분** 걸릴 수 있으니 타임아웃 600000ms + 프로세스 종료 폴링으로 대기.
- 새 리포에서의 테스트: `& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath "C:\Users\USERNAME\Documents\GitHub\OpenMascotte\client" -runTests -testPlatform EditMode -testFilter "OpenMascotte.Layout.Tests|OpenMascotte.Settings.Tests|OpenMascotte.Characters.Tests" -testResults "$env:TEMP\om-tests-N.xml" -logFile "$env:TEMP\om-tests-N.log"`(**`-quit` 금지**) → 종료 대기 → `<test-run` 줄.
- 서버 테스트: `cd server && python -m pytest -q`(venv 없이 시스템 파이썬이면 의존성 부족으로 실패할 수 있음 — 그 경우 원본 폴더의 `venv/Scripts/python.exe`를 절대 경로로 사용해 새 경로에서 실행하고, 결과와 사용한 인터프리터를 보고).
- **기준선(2026-08-18 원본 기준)**: 클라 3필터 399/399. 서버는 실측해 기록(메모리상 800+).
- 새 리포 커밋 메시지는 영문 Conventional Commits(공개 리포 관례) + 마지막 줄 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`.

**개명 매핑(전역 규칙)**

| 대상 | 전 | 후 |
|---|---|---|
| C# 네임스페이스·식별자 | `ProjectLucia` | `OpenMascotte` |
| 스크립트 폴더 | `Assets/Scripts/ProjectLucia/` | `Assets/Scripts/OpenMascotte/` |
| asmdef 파일명·`name`·`rootNamespace`·`references` | `ProjectLucia.*` | `OpenMascotte.*` |
| Unity 메뉴 | `MenuItem("ProjectLucia/…")`, `CreateAssetMenu(menuName = "ProjectLucia/…")` | `OpenMascotte/…` |
| HTTP User-Agent | `ProjectLucia/1.0` | `OpenMascotte/1.0` |
| productName | `LuciaProject` | `OpenMascotte` |
| applicationIdentifier | `com.DefaultCompany.3D-Project` | `com.melissaindustry.openmascotte` |
| companyName | `MelissaIndustry` | (유지) |
| 씬 표시 문자열 | MainScene `Title`="ProjectLucia", IntroScene `BrandTitle`="LUCIA" | "OpenMascotte" |
| 서버 진입점 | `lucia_manager.py` | `openmascotte.py` |
| 서버 UI/로그 표시 문자열 | "Project Lucia"/"Lucia"(제품 지칭) | "OpenMascotte" |
| **예외(바꾸지 않음)** | 캐릭터 이름 `Lucia`/`루시아`(캐릭터 폴더 id·기본 캐릭터), `docs/**` 과거 기록 본문, 외부 리포 URL `MelissaJSM/ProjectLucia_Finetuning_Server`, 저작권자 표기 | — |

**복사 제외(초안 — 새 `.gitignore`에도 동일 반영)**

| 경로 | 용량 | 이유 |
|---|---|---|
| `client/Library`, `Temp`, `obj`, `Logs`, `UserSettings`, `Builds`, `.vs`, `*.csproj`, `*.sln*` | — | 빌드 산출물(기존 .gitignore 규칙) |
| `client/Assets/Fonts` | 410M | 서드파티 폰트(DNF BitBit·Galmuri 등) 재배포 라이선스 확인 필요 |
| `client/Assets/StreamingAssets/Keyword` | 131M | ONNX 모델 — 앱 내 다운로더가 받음 |
| `client/Assets/Live2D` | 48M | Cubism SDK — 재배포 금지, 사용자가 직접 설치 |
| `client/Packages/com.github.asus4.onnxruntime*` | 410M | UPM 스코프드 레지스트리에서 해결됨(manifest.json에 이미 선언) |
| `CharacterPacks/` | — | 캐릭터 모델(멜리사3·RadDoll) 라이선스 |
| `server/venv`, `Lib`, `Models`, `data`, `audio_files`, `temp_images`, `__pycache__`, `config.json*`, `*.migrated` | 44G+ | 런타임 산출물·모델·비밀 |

---

### Task 1: 새 저장소 스캐폴딩(복사·정리)

**Files:** Create `Documents/GitHub/OpenMascotte/{client,server,.gitignore,.gitattributes,LICENSE}`

- [ ] **Step 1: 대상 폴더 생성 + 클라이언트 복사**

PowerShell(robocopy는 대용량에 안정적; `/XD`=폴더 제외, `/XF`=파일 제외):
```powershell
$src = "C:\Users\USERNAME\Documents\GitHub\ProjectLucia"
$dst = "C:\Users\USERNAME\Documents\GitHub\OpenMascotte\client"
New-Item -ItemType Directory -Force $dst | Out-Null
robocopy $src $dst /E /NFL /NDL /NJH /NJS `
  /XD Library Temp obj Logs UserSettings Builds .vs .idea CharacterPacks Fonts Keyword Live2D `
      "$src\Packages\com.github.asus4.onnxruntime" "$src\Packages\com.github.asus4.onnxruntime-extensions" "$src\Packages\com.github.asus4.onnxruntime.unity" `
  /XF *.csproj *.sln *.sln.DotSettings* replay_pid*.log
```
주의: `/XD Fonts Keyword Live2D`는 이름 기반이라 하위 어디든 제외된다(의도대로: `Assets/Fonts`, `Assets/StreamingAssets/Keyword`, `Assets/Live2D`). `.git` 폴더는 원본 클라에 없으므로(홈 리포가 루트) 복사 대상 아님 — 그래도 `/XD .git` 추가해도 무해.
복사 후 확인: `du -sh <dst>` 가 **150MB 이하**, `<dst>/Assets/Scripts`·`Assets/Tests`·`ProjectSettings`(파일 20개 이상)·`Packages/manifest.json`·`packages-lock.json` 존재.

- [ ] **Step 2: 서버 복사**

```powershell
$ssrc = "C:\Users\USERNAME\Documents\GitHub\Lucia_backup"
$sdst = "C:\Users\USERNAME\Documents\GitHub\OpenMascotte\server"
robocopy $ssrc $sdst /E /NFL /NDL /NJH /NJS `
  /XD venv Lib Models data audio_files temp_images __pycache__ .pytest_cache .idea `
  /XF config.json config.json.migrated config_hiyori.json mysqldata.sql *.pyc
```
확인: `server/Core`·`Ui`·`tests`·`docs`·`requirements.txt`·`setup.bat`·`setup.sh`·`lucia_manager.py` 존재, 용량 50MB 이하. **`config*.json`이 복사되지 않았는지 반드시 확인**(비밀).

- [ ] **Step 3: 루트 파일 생성**

`LICENSE`: 원본 클라의 MIT 라이선스를 그대로 복사(저작권자 `MelissaJSM` 유지).

`.gitattributes`:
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
*.unity text eol=lf
*.prefab text eol=lf
*.asset text eol=lf
*.meta text eol=lf
```

`.gitignore`(Unity + Python 통합 — 위 "복사 제외" 표와 일치):
```gitignore
# ── Unity (client) ──────────────────────────────────────────────
client/[Ll]ibrary/
client/[Tt]emp/
client/[Oo]bj/
client/[Bb]uild/
client/[Bb]uilds/
client/[Ll]ogs/
client/[Uu]ser[Ss]ettings/
client/[Mm]emoryCaptures/
client/[Rr]ecordings/
client/.vs/
client/.idea/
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

# ── 서드파티·대용량 자산(재배포 제한 또는 앱 내 다운로드) ──────────
# 설치 방법은 README 참고
client/Assets/Live2D/
client/Assets/Fonts/
client/Assets/StreamingAssets/Keyword/
client/Packages/com.github.asus4.onnxruntime/
client/Packages/com.github.asus4.onnxruntime-extensions/
client/Packages/com.github.asus4.onnxruntime.unity/
CharacterPacks/
client/CharacterPacks/
Characters/
client/Characters/

# ── Python (server) ─────────────────────────────────────────────
__pycache__/
*.py[cod]
.pytest_cache/
server/venv/
server/.venv/
server/Lib/
server/Models/
server/data/
server/audio_files/
server/temp_images/
server/config.json
server/config*.json
server/*.migrated
server/mysqldata.sql

# ── 공통 ────────────────────────────────────────────────────────
.DS_Store
Thumbs.db
*.log
.superpowers/
```

- [ ] **Step 4: 비밀·개인정보 스캔**

새 폴더 전체에서:
```bash
grep -rniE "(api[_-]?key|secret|password|passwd|token)\s*[:=]\s*['\"][^'\"]{6,}" --include=*.py --include=*.cs --include=*.js --include=*.json --include=*.md . | grep -viE "(placeholder|example|your_|dummy|test|xxx)" | head -20
grep -rn "C:\\\\Users\\\\USERNAME" --include=*.py --include=*.cs --include=*.js --include=*.json . | grep -v "/docs/" | head -20
```
Expected: 비밀 0건. 절대 경로는 **docs 외 코드에서 0건**이어야 한다(있으면 상대 경로로 고치고 보고). `jsm930602@gmail.com`·`github.com/MelissaJSM`는 About 탭의 의도된 저자 정보 — 유지.

- [ ] **Step 5: 보고(커밋 없음)** — 용량, 복사 파일 수, 스캔 결과. (git init은 Task 5)

---

### Task 2: 클라이언트 전체 개명

**Files:** `OpenMascotte/client/**`

- [ ] **Step 1: 스크립트 폴더 이동**

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotte/client"
mv Assets/Scripts/ProjectLucia Assets/Scripts/OpenMascotte
mv Assets/Scripts/ProjectLucia.meta Assets/Scripts/OpenMascotte.meta   # 폴더 .meta(GUID 유지)
```

- [ ] **Step 2: asmdef 파일명·내용 치환**

```bash
# 파일명
for f in $(find Assets -name "ProjectLucia.*.asmdef*"); do mv "$f" "$(echo $f | sed 's/ProjectLucia\./OpenMascotte./')"; done
# 내용(name·rootNamespace·references)
find Assets -name "*.asmdef" -print0 | xargs -0 sed -i 's/ProjectLucia/OpenMascotte/g'
```
확인: `grep -rl ProjectLucia Assets --include=*.asmdef` 가 빈 결과. asmdef 11개(소스 6·테스트 5)가 모두 `OpenMascotte.*`.

- [ ] **Step 3: C# 전체 치환**

```bash
find Assets -name "*.cs" -print0 | xargs -0 sed -i 's/ProjectLucia/OpenMascotte/g'
grep -rn "ProjectLucia" Assets --include=*.cs | head   # 0건이어야 한다
```
(네임스페이스·using·전체 이름 참조·`MenuItem`·`CreateAssetMenu`·User-Agent 문자열이 한 번에 처리된다. 문자열 리터럴 중 **캐릭터 이름 "Lucia"**(`CharacterPaths.DefaultId = "Lucia"`)는 `ProjectLucia`가 아니므로 영향 없음 — 치환 후 `grep -n 'DefaultId' Assets/Scripts/OpenMascotte/Characters/CharacterPaths.cs`로 `"Lucia"` 유지 확인.)

- [ ] **Step 4: ProjectSettings·씬 표시명**

`ProjectSettings/ProjectSettings.asset`:
```bash
sed -i 's/^  productName: LuciaProject$/  productName: OpenMascotte/' ProjectSettings/ProjectSettings.asset
sed -i 's|Standalone: com.DefaultCompany.3D-Project|Standalone: com.melissaindustry.openmascotte|' ProjectSettings/ProjectSettings.asset
```
씬 텍스트(정확히 이 두 줄만):
```bash
python - <<'EOF'
import re
for path, old, new in [("Assets/Scenes/MainScene.unity", "m_text: ProjectLucia", "m_text: OpenMascotte"),
                       ("Assets/Scenes/IntroScene.unity", "m_text: LUCIA", "m_text: OpenMascotte")]:
    s = open(path, encoding="utf-8").read()
    assert s.count(old) == 1, (path, s.count(old))
    open(path, "w", encoding="utf-8", newline="").write(s.replace(old, new))
    print("ok", path)
EOF
```
인트로 `BrandTitle`은 글자 수가 5→12로 늘어난다 — 해당 TMP의 `m_enableAutoSizing`이 1인지 확인하고, 0이면 `m_fontSize`를 0.45배로 줄이거나 자동 크기를 켠다(스모크에서 잘림 확인 필수, 값 변경 시 보고).

- [ ] **Step 5: 남은 문자열 확인**

```bash
grep -rn "ProjectLucia\|LuciaProject" --include=*.cs --include=*.asmdef --include=*.asset --include=*.unity --include=*.json . | grep -v "^./docs/" | head
```
Expected: 0건(문서 제외). 남으면 판단해 처리하고 보고.

- [ ] **Step 6: 컴파일 + 테스트**

Unity 첫 임포트(오래 걸림) → `error CS` 0 → 3필터 테스트 `OpenMascotte.Layout.Tests|OpenMascotte.Settings.Tests|OpenMascotte.Characters.Tests` → **399/399**.
- 테스트 필터가 새 asmdef 이름과 맞는지 확인(구 이름으로 필터하면 0건 실행되는데 그것도 "성공"으로 보이니 **total=399를 반드시 확인**).
- `CharacterPacks`가 제외되어 `LuciaPack.RequireOrIgnore()` 조건부 테스트가 Ignore될 수 있다 — Ignored 개수와 어떤 테스트인지 보고(정상). 원본 `CharacterPacks/Lucia`를 새 경로에 **복사해서** 실행하면 동일 399가 나오는지도 확인(복사본은 .gitignore로 커밋되지 않는다).

- [ ] **Step 7: 보고** — 치환 파일 수, 테스트 결과(total/passed/ignored), 씬 폰트 조정 여부.

---

### Task 3: 서버 개명

**Files:** `OpenMascotte/server/**`

- [ ] **Step 1: 현황 파악** — `grep -rn "Lucia" --include=*.py --include=*.js --include=*.html --include=*.css --include=*.bat --include=*.sh --include=*.md . | grep -v "^./docs/" | head -40` 로 **제품 지칭**과 **캐릭터 지칭**을 구분해 목록화(보고에 포함).

- [ ] **Step 2: 진입점 파일명 변경**

```bash
git -C . 2>/dev/null; mv lucia_manager.py openmascotte.py
grep -rn "lucia_manager" --include=*.py --include=*.bat --include=*.sh --include=*.md --include=*.ini . | grep -v "^./docs/"
```
찾은 참조를 모두 `openmascotte`로 갱신(`setup.bat`·`setup.sh`·`pytest.ini`·`README.md`·`CLAUDE.md`·테스트 import 등). `python lucia_manager.py` 형태의 실행 명령도 함께.

- [ ] **Step 3: 제품 지칭 문자열 치환** — 코드·UI·설정 표시 문자열의 "Project Lucia"/"ProjectLucia"/제품 의미의 "Lucia" → "OpenMascotte". **캐릭터 이름·캐릭터 폴더 id·config 키·DB 테이블/컬럼·기존 사용자 데이터 경로는 건드리지 않는다**(호환성). 애매하면 바꾸지 말고 보고.

- [ ] **Step 4: 테스트** — `python -m pytest -q`(또는 원본 venv 파이썬). 기준선과 동일한 통과 수인지 확인. 실패가 의존성 부재 때문이면 그 사실을 보고(개명과 무관함을 근거와 함께).

- [ ] **Step 5: 보고** — 변경 목록, 테스트 결과, 판단 보류한 항목.

---

### Task 4: 공개 문서 작성

**Files:** Create `OpenMascotte/README.md`, `README.ko.md`, `docs/ARCHITECTURE.md`, `PUBLISH_CHECKLIST.md`

- [ ] **Step 1: `README.md`(영문)** — 아래 구성으로 작성(내용은 실제 코드/기능에서 확인해 채운다):
  - 헤더: `# OpenMascotte` + 태그라인 `Your lucky charm on the desktop — a local-LLM desktop companion with Live2D & VRM avatars.`
  - 어원 한 줄: *mascotte (French) — a lucky charm; here, the one that lives on your desktop.*
  - 배지 자리(빌드/라이선스), 스크린샷/GIF 자리(`docs/images/` 플레이스홀더 경로만, 이미지는 사용자가 추가)
  - Features: Live2D + VRM(0.x/1.0) 아바타 런타임 교체, 표정·립싱크·시선·터치 반응·`.vrma` 모션, 로컬 LLM(llama.cpp), TTS(GptSoVits), ASR(Qwen3), 감정 분류·RAG 기억(SQLite), 데스크톱 오버레이(투명 창·클릭스루·캡처 제외), 알림/모니터링
  - Requirements: Windows 10 2004+, Unity 6000.3.5f2(빌드 시), Python 3.10+, NVIDIA/AMD GPU 권장
  - Quick start: ① 서버 `setup.bat` → 실행 ② 클라 빌드 또는 릴리스 실행 ③ 필수 파일 탭에서 모델 다운로드 ④ 캐릭터 넣기(`.model3.json` / `.vrm`)
  - **Third-party assets not included**: Live2D Cubism SDK, 폰트, ONNX 모델, 캐릭터 팩 — 각각 어디서 받아 어디에 두는지 표로
  - Repository layout(client/server/docs)
  - Development: 테스트 실행 명령(Unity EditMode·pytest), 개발 문서 위치(`docs/superpowers/**` — 설계·계획 기록)
  - License(MIT) + 서드파티 라이선스 주의 + Credits
- [ ] **Step 2: `README.ko.md`** — 같은 내용의 한글판. 상단에 상호 링크(`English | 한국어`).
- [ ] **Step 3: `docs/ARCHITECTURE.md`** — 클라(Unity: GameManager·CharacterHost·Live2D/VRM 로더·설정 시스템)와 서버(FastAPI·llama-server·TTS·ASR·SQLite)의 관계, 데이터 흐름(음성→ASR→LLM→감정→TTS→표정/모션), 폴더 맵, 확장 지점(캐릭터·모션·감정 이미지).
- [ ] **Step 4: `PUBLISH_CHECKLIST.md`** — 사용자가 공개 직전 확인할 목록:
  - [ ] 서드파티 자산 라이선스 최종 판단(폰트 재배포 가부, Live2D SDK, 캐릭터 모델)
  - [ ] `CharacterPacks/RadDoll` 등 테스트 자산 폴더 삭제 확인
  - [ ] 스크린샷/데모 GIF 추가, 리포 설명·토픽(`ai-companion`, `desktop-mascot`, `live2d`, `vrm`, `local-llm`, `unity`) 설정
  - [ ] GitHub 리포 생성 후 명령: `git remote add origin https://github.com/<user>/OpenMascotte.git && git branch -M main && git push -u origin main`
  - [ ] 릴리스 아티팩트(빌드 zip) 첨부 여부, 이슈 템플릿·CONTRIBUTING 필요 여부
- [ ] **Step 5: 보고** — 생성 파일 목록과 각 문서에서 사용자가 채워야 할 자리(TODO) 목록.

---

### Task 5: 최종 검증 · git init · 초기 커밋

- [ ] **Step 1: 최종 스캔** — Task 1 Step 4의 비밀/경로 스캔 재실행 + 새로 생긴 문서 포함. `du -sh` 로 전체 용량(목표 200MB 이하).
- [ ] **Step 2: git init·무시 규칙 검증**

```bash
cd "C:/Users/USERNAME/Documents/GitHub/OpenMascotte"
git init -b main
git add -A
git status --short | wc -l          # 스테이징된 파일 수
git status --ignored --short | grep '^!!' | head -20   # 무시된 항목이 의도대로인지
```
확인: `client/Library`·`server/venv`·`config*.json`·대용량 자산이 **스테이징에 없어야** 한다. `git ls-files | wc -l`과 `git count-objects -vH`(size-pack)로 규모 보고.

- [ ] **Step 3: 초기 커밋**

```bash
git commit -m "feat: initial public release of OpenMascotte

Local-LLM desktop companion with Live2D and VRM avatars.
Renamed from the working title ProjectLucia; client (Unity) and server (Python) in one repository.

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
git log --oneline -1
```

- [ ] **Step 4: 홈 리포 오염 방지** — 홈 리포(`C:/Users/USERNAME`) `.gitignore`에 `/Documents/GitHub/OpenMascotte/` 한 줄 추가하고 홈 리포에 커밋(`chore: ignore new OpenMascotte repository`). 그 뒤 `git -C "C:/Users/USERNAME" status --short | head`로 새 폴더가 나타나지 않는지 확인.

- [ ] **Step 5: 클론 시뮬레이션(선택, 권장)** — `git clone <new repo> "$env:TEMP\om-clone"` 후 `ProjectSettings/ProjectVersion.txt`·`Packages/manifest.json`·`server/requirements.txt` 존재 확인, 용량 확인. 실제 Unity 열기는 사용자 몫(README에 서드파티 자산 설치 안내가 있으므로).

- [ ] **Step 6: 보고** — 커밋 SHA, 파일 수, 리포 용량, 남은 사용자 작업(PUBLISH_CHECKLIST 요약).

---

## 수동 확인(사람)

1. 새 클라 프로젝트를 Unity Hub에 추가해 열고 **빌드 1회** → 실행: 창 제목·인트로 타이틀이 `OpenMascotte`, 기존 기능(캐릭터 로드·채팅·설정) 정상. 인트로 타이틀 글자 잘림 없는지.
2. `settings.json` 등 사용자 데이터가 **기존 위치와 호환**되는지(productName이 바뀌어도 이 앱은 exe 옆 포터블 경로를 쓰므로 영향 없어야 함 — 실제로 확인).
3. 서버 실행(`python openmascotte.py`) → UI 타이틀 `OpenMascotte`, 클라와 연결 정상.
4. 새 리포를 임시 폴더에 클론 → README의 설치 안내대로 Live2D SDK·폰트·모델을 넣었을 때 실제로 열리는지(공개 후 첫 사용자 경험 리허설).

## 검증 기록

- 2026-08-18 실행(subagent-driven + 컨트롤러 직접). 새 저장소 `Documents/GitHub/OpenMascotte`, 초기 커밋 **`28204aa`**(파일 1,603개, 클론 용량 **77MB**).
- Task 1(스캐폴딩): client 72MB·server 3.5MB 복사, 비밀 0건, 제외 목록 전부 반영. **결함 1건 — robocopy `/XD Live2D Fonts`가 이름 기반이라 하위 동명 폴더까지 제외**해 우리 소스 `Assets/Scripts/**/Live2D/`(7개 .cs)와 TMP 기본 폰트가 유실됨 → Task 2에서 발견·복원. **교훈: robocopy 제외는 전체 경로로 지정할 것.**
- Task 2(클라 개명): 폴더·asmdef 11개(파일명+내용)·C# 236파일 치환. **계획에 없던 필수 추가 — 씬/프리팹/에셋의 직렬화 타입명 `m_TargetAssemblyTypeName`·`m_EditorClassIdentifier` 132곳**(13파일: MainScene 110·IntroScene 3·프리팹 4·프리셋 7). 이걸 놓치면 UnityEvent(버튼·토글) 배선이 전부 끊긴다. IntroScene `BrandTitle`은 자동 크기 ON + `fontSizeMax` 72→64로 클램프. 컴파일 error CS 0, **EditMode 399/399**.
  - 참고 실측: `CharacterPacks` 없이 클론하면 `CharacterHostTests` **9건 실패·20건 Ignore** → README 개발 섹션에 명시함.
- Task 3(서버 개명): 진입점 `lucia_manager.py`→`openmascotte.py`(+테스트 파일·참조), 제품 지칭 17건 치환, 창 아이콘 `lucia.ico`→`openmascotte.ico`. **캐릭터 이름·`data/lucia.db`·백업 파일 접두사·외부 URL은 호환성 때문에 유지.** pytest **793 passed / 5 failed** — 개명 전과 동일(실패는 제외된 `Lib/GptSoVits` 탓, 개명 무관).
- Task 4(문서): `README.md`(영문)·`README.ko.md`·`docs/ARCHITECTURE.md`·`PUBLISH_CHECKLIST.md` 신설.
- Task 5(검증·커밋): `.gitignore` 보강(고아 `.meta` 3종·`NativePlugins` 중간 산출물), 스테이징에 Library/venv/config/모델/대용량 자산 **0건**, 우리 소스 `Scripts/OpenMascotte/Live2D/*` 포함 확인, 초기 커밋 1개. 홈 리포(CoTras) `.gitignore`에 새 저장소 제외 추가(`cede9b22`). 클론 시뮬레이션에서 필수 파일 11종·개명 결과·`ProjectLucia` 잔재 0건(문서 제외) 확인.
- 미결(사용자): `PUBLISH_CHECKLIST.md` — 서드파티 자산 라이선스 최종 판단, 스크린샷/토픽, `git remote add` + `push`. 수동 스모크 4항목(빌드 후 인트로 타이틀 잘림·설정 호환·서버 연결·클론 리허설).
