# 설명서 덩어리 3 M3P — 관리 패널 그림(한국어·영어): 탭 그림 14장·3차 목록 장면 9장 다시 찍기, 기기 연결·기록·진단 그림 줄, 옛 음성인식 그림 지우기 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 부모 스펙(`docs/superpowers/specs/2026-10-13-user-centered-ui-design.md`) §8의 3("1·2가 끝난 화면을 기준으로 깃북 한국어·영어와 README 그림을 고친다") 가운데 관리 패널 몫(조정자 나눔 M3P)을 한다. 관리 패널 설명서 글은 이미 새 화면 기준이고(58316aaf 한국어·ef319950 영어·0191b114 이름 맞추기), 그림만 옛 화면이다(2026-09-16 촬영 — 실제 데이터로 찍혀 그때의 캐릭터 컨셉 글까지 보인다). **① 탭 그림** — `docs/manual/SHOTLIST.md` '관리 패널' 표의 14장(사이드바 탭 11장 + 하위 탭·외부 서비스 화면 3장)을 한국어·영어로 다시 찍는다. 새 그림 `devices.png`·`logs.png`는 `server/devices.md`·`server/logs.md`(한·영) 첫 문단 아래에 그림 줄을 넣고, 쓰는 곳이 없는 `asr.png`(한·영)와 그 이름을 쓰던 글(촬영 목록의 줄 둘, 설명서 검사기 테스트의 예시 문자열)을 지운다. **② 3차 목록 장면** 24~32(9장 × 한·영)를 찍어 촬영 목록의 '들어갈 곳'(홈·서버 설치·문제 해결·기기 연결·데이터·캐릭터·목소리·듣기·기억 페이지)에 그림 줄을 넣는다. **③ 촬영 목록** 표의 상태와 진행 표시를 고친다(탭 그림 수는 지금도 '탭 11장 + 3장'으로 맞다). 장면은 지금 촬영 도구가 찍지 못하므로 **촬영 도구를 넓힌다(Task 1)**: `shoot_server.py --shots 이름…`(장면 정의 `SCENES` — 그 카드·창만 자르고, 가림·확인은 탭 그림과 같다), [만들기] 직후 한 번 보이는 새 접속 코드 가림, 밑줄을 '-'로 바꾼 계정명(스크래치 폴더 이름 꼴)이 화면에 보이면 멈추기, 미리 듣기 장면은 응답을 무음 WAV로(TTS 엔진 없이), 촬영 상태 만들기 `seed_shots.py`(언어별 예시 데이터 — 서버의 저장 함수로, 실제 저장소·쓰던 `data/`면 거부)와 `run_manager.py`(기동 점검 없이 포트 3973, `--problem`으로 서버를 켜지 않고 실제 진단 규칙이 만든 진단 하나). **④ 남은 관리 패널 설명서 글** — 후속 메모(`.superpowers/ui-audit/followups.md`)에서 '덩어리 3'인 관리 패널·서버 페이지 항목을 지금 설명서와 하나씩 맞춰 봤더니 모두 이미 고쳐져 있다(항목별 근거 커밋은 끝의 '계획 검증 기록') — 그래서 글을 고치는 Task는 없다. 캐릭터 앱 설명서·그림(M3C — 따로 계획)은 이 계획 밖이다. 끝 기준: 그림 46장(탭 28 + 장면 18)이 들어가고 사람 손 촬영으로 남기는 장면이 없다, 설명서 검사기(`check_manual.py`) 두 언어 통과, `scripts/docs` 테스트 43 → 59, 저장소의 살아 있는 파일에 `asr.png`라는 이름이 없다(옛 계획·스펙 기록 말고), 그림에 개인정보가 없다(촬영 도구의 확인과 한 장씩 본 검토 둘 다).

**Architecture:** 촬영은 실제 저장소가 아니라 스크래치 복사본에서 띄운 관리 서버를 찍는다(촬영 도구의 `target_problem`이 막는다). 복사본은 `git archive HEAD OpenMascotAI_Server scripts/docs`(추적하는 파일만 — 13MB 남짓)를 세 벌로 푼다 — `fresh`(새 설치: `Lib/`·`Models/`를 잇지 않는다 — '처음 설정' 장면), `full_ko`·`full_en`(실제 `Lib/`·`Models/`를 정션으로 잇고 그 언어의 예시 데이터). 세 벌 모두 짧은 정션 `%TEMP%\OpenMascotAI-docs`로 부른다(쓸 때마다 그 복사본으로 다시 잇는다) — 관리 패널이 보이는 경로(진단 묶음 미리보기의 settings.json 등)에 스크래치 폴더 이름(계정명이 '-' 꼴로 들어 있다)이 나오지 않게. 관리 서버는 복사본의 `scripts/docs/run_manager.py`(포트 3973, 기동 점검 없음 — 서버를 켜지 않는다)이고, '문제가 생겼습니다' 장면은 `--problem out_of_memory`로 띄운다(서버의 진단 규칙 `Core/runtime/failure_diagnosis.diagnose`가 지어낸 그래픽카드 메모리 부족 기록 줄을 읽어 만든 진단을 기동 실패처럼 싣는다 — 실제로 [시작]을 누르면 포트 정리가 이 PC에서 도는 실제 서버를 '이전 실행의 잔여물'로 보고 끌 수 있다). 촬영 도구는 실제 저장소의 `scripts/docs/shoot_server.py`를 `uv run --quiet --offline --no-project --with "playwright==1.63.0"`(이 PC의 크로미움 빌드 1243에 맞는 판)으로 돌린다. 탭 그림은 지금 그림처럼 창 그대로(1440×960 CSS, 2배 — 2880×1920 PNG), 장면 그림은 그 칸(여럿이면 모두를 담는 사각형)과 둘레 8px만(2배) 자른다. 찍기 직전에 가리고(`_MASK_JS`) 알려진 개인정보 모양이 남으면 그 장면에서 멈춘다(`find_leaks`) — 그다음 사람 눈 검토(Task 2의 점검표)를 거친 그림만 바이트 그대로(해시 대조) `docs/manual/{ko,en}/images/server/`로 옮긴다.

**Tech Stack:** Python 3.13(conda `ProjectLucia` — pytest, 예시 데이터·관리 서버), uv 0.11 + Playwright 1.63.0(헤드리스 크로미움 1243), PowerShell 5.1(복사본·정션·프로세스), git(archive·rm·commit), 설명서 검사기 `scripts/docs/check_manual.py`, JS 문법 확인은 파이썬 `esprima`(conda `ProjectLucia`에 있다 — 브라우저 없이).

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. **캐릭터 앱 C7·C8을 구현한 커밋 `e1485be4` 또는 그 뒤에서 시작한다**(C9가 먼저 들어와도 된다 — C9는 관리 패널 웹 `OpenMascotAI_Server/Ui/web`도, 이 계획이 고치는 파일도 고치지 않는다). 확인: `Test-Path scripts/docs/seed_shots.py`가 `False`(이 계획을 아직 하지 않았다 — `True`면 누가 이미 한 것이니 멈추고 보고한다)이고 `Test-Path docs/manual/ko/images/server/asr.png`가 `True`. 시작 전에 `git status --short`에 이 문서(아직 커밋하지 않았다면 `?? docs/superpowers/plans/2026-10-23-manual-m3p-control-panel-shots.md`)와 추적하지 않는 `result.json`(있다면) 말고는 없어야 한다(다른 일의 미커밋 변경이 이 계획의 커밋에 섞이지 않게).
- 이 계획이 고치는 파일: `scripts/docs/`의 `shoot_server.py`·`test_shoot_server.py`·`run_manager.py`·`test_check_manual.py`와 새 `seed_shots.py`·`test_seed_shots.py`, `docs/manual/README.md`·`docs/manual/SHOTLIST.md`, `docs/manual/{ko,en}/` 아래 설명서 페이지 열 개씩(`server/monitoring.md`·`devices.md`·`logs.md`·`maintenance.md`·`character.md`·`tts-filter-rag.md`·`memory.md`, `getting-started/install-server.md`, `troubleshooting.md`)과 `images/server/`의 PNG. **관리 패널(`OpenMascotAI_Server/Ui/web`)과 서버 코드(`OpenMascotAI_Server/Core`)는 고치지 않는다.**
- **겹치는 계획(M3C — 캐릭터 앱 설명서·그림, 따로 계획)**: `docs/manual/SHOTLIST.md`(클라이언트 절·4차 목록 클라이언트 표·진행 표시 마지막 줄), `docs/manual/README.md`(스크린샷 절의 클라이언트 문단), `troubleshooting.md`(클라이언트 절)를 M3C도 고칠 수 있다. 이 계획의 블록은 관리 패널 몫의 줄만 바꾼다. 어느 쪽이 먼저 들어오든 각 Task를 시작할 때 '바꾸기 전'을 실제 글에서 다시 확인한다(아래 규칙).
- 이 계획의 모든 '바꾸기 전' 글은 커밋 `e1485be4`의 글에 Task 1부터 차례로 적용하며 그 시점에 파일 안에서 정확히 한 번 나오는 것을 스크립트로 확인했다(끝의 계획 검증 기록). **그 뒤 다른 일(예: M3C)이 같은 파일을 고쳤으면 '바꾸기 전'이 맞지 않을 수 있다 — 실행 전에 각 Task의 '바꾸기 전'을 실제 글에서 한 번 더 확인하고, 맞지 않으면 짐작해 고치지 말고 그 자리의 실제 글을 보고 '바꾸기 전'만 실제 글로 맞춘다(바꾼 뒤의 뜻은 그대로) — 판단이 서지 않으면 멈추고 보고한다.** 같은 파일의 편집은 적힌 순서대로(위에서 아래로) 한다 — 뒤 편집의 '바꾸기 전'은 앞 편집이 끝난 글 기준이다. 새 파일은 처음부터 끝까지 블록 그대로 쓴다.
- **줄끝**: 저장소는 LF(`.gitattributes` `* text=auto eol=lf` — `.ps1`·`.bat`·`.cmd`만 CRLF)이고 이 계획의 블록도 LF다. 이 계획이 고치는 파일은 모두 LF다(`git ls-files --eol <경로>`로 본다 — Git Bash의 `grep`은 CR을 숨긴다). 스크래치 도우미 `m3pshot.ps1`(Task 2 — 커밋하지 않는다)은 Write 도구로 쓴 뒤 BOM만 붙인다(Task 2 Step 2 — Windows PowerShell 5.1이 한글을 바로 읽게).
- 표기: "편집 `경로`" = Edit 도구로 '바꾸기 전'을 '바꾼 뒤'로(여러 줄이면 묶음 전체가 한 번에 맞아야 한다), "새 파일 `경로`" = Write 도구로 그 내용 그대로. 그림 파일은 명령으로만 옮긴다(Copy-Item·`git rm`).
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY` — PowerShell `$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"`)를 `-X utf8`로 — 셸의 `python`은 시스템 파이썬이라 pytest가 없다. pytest에는 늘 `-p no:cacheprovider`. **`-I`는 쓰지 않는다** — `run_manager.py`·`seed_shots.py`는 같은 폴더(`scripts/docs`)의 모듈을 부르는데 `-I`는 스크립트 폴더를 경로에서 뺀다.
- 파일은 Edit·Write 도구로 고친다. **셸 heredoc·PowerShell here-string으로 파일·커밋 메시지를 쓰지 않는다**(이 환경의 셸은 역슬래시를 바꿔 쓴다). 이 환경의 Write/Edit는 역슬래시-u 이스케이프(`\` 뒤 `u`와 16진 넷)를 풀어 저장한 사고가 있었다 — 이 계획의 블록에는 그 꼴이 없다. 파이썬 글의 `\\`·`\n`과 정규식은 그대로 쓴다.
- **무거운 작업은 Task 2(촬영)뿐이고 조정자가 승인한 뒤에만 한다.** 한 번에 하나다 — 다른 에이전트의 Unity·빌드·브라우저 확인이 돌고 있으면 끝날 때까지 기다린다(`Get-Process Unity, chrome-headless-shell, headless_shell -ErrorAction SilentlyContinue`로 본다). 이 PC는 무거운 부하에서 멈춘다(2026-10-22 하루 세 번) — 관리 서버와 촬영 도구를 띄우는 PowerShell 자신을 먼저 **논리 프로세서 4개(`ProcessorAffinity = 0xF`)·낮은 우선순위(`BelowNormal`)**로 묶어 자식(파이썬·uv·크로미움)이 물려받게 한다(도우미 `m3pshot.ps1`이 dot-source될 때 한다). Task 1·3·4·5는 가벼운 일(편집·pytest·검사기·파일 복사)이다.
- **사용자의 실제 관리 패널·서버·데이터는 건드리지 않는다.** 촬영용 관리 서버는 스크래치 포트 3973(실제 관리 패널 3990~4009·서버 3545·3546·3982·3983·4595와 겹치지 않는다 — 계획을 쓸 때 3970~4009에 듣는 프로그램이 없었고 Windows 예약 포트 범위에도 들지 않았다; 실행 때 다시 본다). 실제 `OpenMascotAI_Server/data/`·사용자 앱 설정(LocalLow·HKCU `MelissaIndustry\OpenMascotAI`·Builds 폴더)·Windows 시작 프로그램(HKCU `…\CurrentVersion\Run`)에 쓰지 않는다. 촬영하는 관리 패널에서 **[시작]·'켜는 방법' 두 칸·[폴더 열기]·다운로드·[다시 등록]은 누르지 않는다**(서버를 켜면 포트 정리가 실제 서버를 끌 수 있고, 칸은 시작 프로그램을, [폴더 열기]는 탐색기를, 다운로드는 정션 너머 실제 `Models/`·`Lib/`를 건드린다). 누르는 것은 촬영 도구의 장면 걸음뿐이다(진단 묶음 미리보기 — 저장 안 함, 접속 코드 [만들기] — 복사본의 `data/secrets.json`에만, [미리 듣기] — 응답을 가로챈다).
- **정션 지우기**: 정션(`%TEMP%\OpenMascotAI-docs`, 복사본 안의 `Lib`·`Models`)은 `cmd /c rmdir <정션>`으로만 지운다(링크만 지운다). **정션이 든 폴더에 `Remove-Item -Recurse`를 쓰지 않는다** — PowerShell 5.1은 정션을 따라 들어가 원본(실제 `Lib/`·`Models/` — 수십 GB)을 지울 수 있다. 복사본을 지우는 일은 도우미의 `Remove-DocsCopies`(정션을 먼저 지우고 남지 않았는지 본 뒤)로만 한다(Task 5).
- **PC가 멈췄으면(무엇을 하던 중이든) 다시 켠 뒤**: 그 언어의 복사본(`fresh`·`full_ko`·`full_en` 가운데 그때 쓰던 것)을 `Remove-DocsCopies -Only <이름>`으로 지우고 `New-DocsCopies -Only <이름>`으로 새로 만든 뒤 멈춘 Step을 처음부터 다시 한다(데이터 파일이 반쯤 써졌을 수 있다 — NTFS는 파일 내용을 저널링하지 않는다). 찍어 둔 그림 가운데 그 Step 것은 버리고 다시 찍는다. 실제 저장소는 건드리지 않았으므로 `git status`만 본다.
- **개인정보**: 이 계획과 커밋 글에는 이 PC의 실제 주소·기기 이름·어댑터 이름·스크래치 세션 경로를 쓰지 않는다(예시 주소는 `192.168.0.10`부터, 문서용 IPv6 `2001:db8::`). 스크래치 경로는 `<스크래치>`로 적는다. 그림은 Task 2의 점검표로 한 장씩 본다. 촬영 도구·관리 서버가 콘솔에 찍는 경로는 보고에 옮기지 않는다.
- 커밋 메시지는 한국어라 Write 도구로 `<스크래치>\m3p\msg_tN.txt`(UTF-8)에 쓰고 `git commit -F <그 파일>`로 한다. 메시지 끝 줄 `Co-Authored-By:`의 모델 이름(아래 예시는 `Claude Opus 5.5`)은 구현하는 모델의 이름으로 바꿔 쓴다. `git add`는 각 Task에 적은 파일만. 푸시하지 않는다.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `scripts/docs/shoot_server.py` | 3차 목록 장면 `SCENES`(이름·탭·상태 설명·있어야 할 칸·걸음·자를 칸)와 `--shots`(`select_shots`), 장면 하나 찍기 `shoot_scene`(그 칸만 — `union_box`, 탭 영역 굴리기 `_SCROLL_TO_TOP_JS`), 미리 듣기 응답 `preview_wav`(무음 WAV)·자동 재생 허용, 새 접속 코드 가림(`_MASK_JS` 7번 — `CODE_SAMPLE`), 스크래치 폴더 이름 꼴의 계정명 확인(`account_variants` — 가리지 않고 멈춘다), 기억 예시를 목록 분류 차례로, 기본 주소 `DEFAULT_BASE_URL`(포트 3973) (Task 1) |
| `scripts/docs/seed_shots.py` (새) | 촬영 상태 만들기 — 언어별 예시 데이터(`EXAMPLES`·`FACT_CATEGORIES`)를 서버의 저장 함수로 넣는다, 실제 저장소·쓰던 `data/`면 거부(`refuse_reason`), 대화 모델은 `Models/LLM`의 첫 폴더(`model_settings`), 문제 카드 진단 표 `PROBLEMS` (Task 1) |
| `scripts/docs/run_manager.py` | 문서 촬영용 관리 서버 — 기동 점검 없이(`run_startup_checks=False`), 포트 `DOCS_PORT` 3973, `--problem`(서버를 켜지 않고 진단 하나 — `inject_problem`) (Task 1) |
| `scripts/docs/test_shoot_server.py`·`scripts/docs/test_seed_shots.py` (새) | 장면 목록이 촬영 목록 3차 표와 같은지, 장면 셀렉터가 관리 패널 파일에 있는지, 걸음·자르기·WAV·계정명 꼴, 새 접속 코드 칸 가림; 예시 데이터가 가림 예시·기억 분류 차례·캐릭터 탭 칸·프로필 이름 상한과 맞는지, 진단 표가 그 이름으로 읽히는지, 관리 서버가 조용한지(기동 점검·서버 켜기 없음, 포트) (Task 1) |
| `docs/manual/README.md`·`docs/manual/SHOTLIST.md` | 스크린샷 절(예시 데이터·포트 3973·`--shots`와 장면별 상태 표·[시작] 금지·검토 뒤 옮기기)과 '촬영 전 확인'(새 접속 코드·계정명 꼴·예시 데이터 넣기·[시작] 금지)·3차 목록 안내 (Task 1); '관리 패널' 표 상태·진행 표시 (Task 3); 3차 목록 완료·진행 표시 (Task 4) |
| `docs/manual/{ko,en}/images/server/*.png` | 탭 그림 14장씩(옛 12장 덮어쓰기 + 새 `devices.png`·`logs.png`), `asr.png` 지움 (Task 3); 장면 그림 9장씩(새) (Task 4) |
| `docs/manual/{ko,en}/server/devices.md`·`logs.md`, `scripts/docs/test_check_manual.py` | 새 탭 그림 줄(첫 문단 아래), 검사기 테스트 예시 문자열의 옛 그림 이름 (Task 3) |
| `docs/manual/{ko,en}/server/monitoring.md`·`devices.md`·`maintenance.md`·`character.md`·`tts-filter-rag.md`·`memory.md`, `getting-started/install-server.md`, `troubleshooting.md` | 장면 그림 줄 — 그 절에서 그 화면을 처음 말하는 문단 바로 아래 (Task 4) |
| `<스크래치>\m3pshot\…` (커밋하지 않는다) | 도우미 `m3pshot.ps1`, 복사본 `fresh`·`full_ko`·`full_en`, 찍은 그림 `shots\{ko,en}\{fresh,code,main,problem}` (Task 2 — Task 5에서 지운다) |

---

### 준비: 시작 상태와 기준선

**Files:** 저장소 변경 없음.

- [ ] **Step 1: 시작 상태 확인**

PowerShell(저장소 루트):

```powershell
git rev-parse --short HEAD
git status --short
Test-Path scripts/docs/seed_shots.py, docs/manual/ko/images/server/asr.png, docs/manual/en/images/server/asr.png
git ls-files --eol scripts/docs/shoot_server.py docs/manual/SHOTLIST.md docs/manual/README.md docs/manual/ko/server/monitoring.md
```

Expected: HEAD가 `e1485be4`이거나 그 뒤(그 뒤면 `git log --oneline e1485be4..HEAD -- scripts/docs docs/manual`로 이 계획이 고치는 파일을 누가 고쳤는지 보고, 고쳤으면 그 Task를 시작할 때 '바꾸기 전'을 다시 맞춘다 — 작업 환경), `git status --short`에 이 문서와 `result.json`(있다면) 말고 없음, `Test-Path`가 `False`·`True`·`True`, 네 파일 모두 `i/lf w/lf`.

- [ ] **Step 2: 기준선**

```powershell
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"
& $PY -X utf8 -m pytest scripts/docs -p no:cacheprovider -q
& $PY -X utf8 scripts/docs/check_manual.py docs/manual/ko docs/manual/en
```

Expected: `43 passed`, `[docs\manual\ko] 통과`·`[docs\manual\en] 통과`. 다르면(다른 일이 테스트를 더했다) 그 수를 기준선으로 적고, 아래 Expected의 수는 그만큼 옮겨 읽는다(`failed` 수와 실패하는 테스트 이름이 같으면 된다).

---

### Task 1: 촬영 도구 — 3차 목록 장면(`--shots`), 새 접속 코드 가림, 계정명 '-' 꼴 확인, 무음 WAV 미리 듣기, 촬영 상태 만들기(`seed_shots.py`·`run_manager.py --problem`)

지금 촬영 도구(`scripts/docs/shoot_server.py`)는 사이드바 탭 11장과 `EXTRA_SHOTS` 3장만 찍는다 — 3차 목록 장면은 "직접 찍는 장면"으로 남아 있었고, 자동 가림도 없었다(촬영 목록 3차 안내). 이 Task는 장면 9개를 같은 도구로 찍게 넓힌다. **장면 정의 `SCENES`**(촬영 목록 3차 표의 이름·차례 그대로 — 테스트가 대조한다): 누를 탭, 먼저 만들 상태 설명(`state` — 있어야 할 칸 `needs`가 없으면 그 말로 멈춘다), 걸음(`steps` — `click` 누르기·`wait` 보일 때까지·`center` 굴려서 가운데로), 자를 칸(`crop` — 여럿이면 모두를 담는 사각형, 둘레 `CROP_PAD` 8px). 본문은 탭 영역(`.tab.active`)만 굴러가고 창 밖은 찍히지 않으므로 자를 첫 칸을 탭 영역 위쪽으로 굴린 뒤(`_SCROLL_TO_TOP_JS`) 창 기준 사각형으로 자른다(`union_box` — 칸이 창 밖에 걸치면 잘린 그림 대신 멈춘다). **미리 듣기 장면**은 TTS 엔진이 있어야 하는 응답(`POST /api/tts/preview` — 서버와 목소리가 켜져 있어야 한다)을 브라우저에서 가로채 무음 WAV(`preview_wav`)로 답한다 — 재생기·상태 줄은 실제 화면 그대로이고, 촬영 창만 자동 재생을 허용한다(`--autoplay-policy=no-user-gesture-required`). **가림 두 가지**: [만들기] 직후 한 번 보이는 새 접속 코드(`#mon-token-value` — 글 모양 규칙이 모르는 모양이라 칸째 `CODE_SAMPLE`로, `_MASK_JS` 7번), 밑줄을 '-'로 바꾼 계정명(`account_variants` — 스크래치 폴더 이름 `…-Users-<계정>-Documents-…`의 꼴이라 보이면 스크래치 경로가 그림에 들어온 것 — 가리지 않고 `find_leaks`가 잡아 멈춘다). **어댑터·기기 이름은 낱말 전체로 찾는다**: 촬영 도구는 서버가 알려 준 어댑터·기기 이름이 화면에 남았는지 글자 조각으로 찾았다 — 그 이름이 화면의 다른 낱말(정보 탭의 개발자 표기·저장소 링크 같은 공개 글) 안에 글자 그대로 들어 있으면 그 탭에서 '개인정보가 남아 있다'로 멈춘다. 계획을 쓰며 이 PC에서 실제로 그런 경우를 찾았다(이름은 적지 않는다 — 계획 검증 기록) — 무거운 촬영이 정보 탭에서 멈췄을 것이다. `find_leaks`의 새 `names`(낱말 경계 — 앞뒤가 영문·숫자가 아니어야 한다)로 찾는다. 계정명·컴퓨터 이름(`terms`)은 경로 속에도 들어가므로 지금처럼 글자 그대로 찾는다. **기억 예시**는 목록 분류 차례(취향 → 관계 → 약속·일정)로 바꿔 예시 데이터의 분류 칸과 맞춘다. 기본 주소는 포트 3973(`DEFAULT_BASE_URL` — 예전 3990은 실제 관리 패널의 첫 포트였다).

**촬영 상태 만들기(새 `scripts/docs/seed_shots.py`)**: 스크래치 복사본의 빈 `data/`에 언어별 예시 데이터를 서버 자신의 저장 함수로 넣는다 — 캐릭터(루시아·하루 / Lucia·Haru, 내 이름 지수 / Jamie — 첫째가 지금 설정이라 프로필 목록에서 '사용 중'), 대화 셋(제목은 촬영 도구의 가림 예시 그대로, 방금·어제·사흘 전 — 첫째가 '지금 대화'), 기억 셋(가림 예시 그대로 — 분류 차례), 직접 남기는 기억(가림 예시), 자동 백업 하나(데이터 탭 '가장 최근' 줄), 목소리 켜기, 다른 기기에서 접속 허용(접속 코드 장면), 대화 모델(`Models/LLM`에서 고를 수 있는 첫 폴더 — 대화 모델 탭이 [설정 적용] 때 보내는 꼴). 이 파일이 든 폴더가 git 작업 트리(실제 저장소)이거나 `data/`에 이미 데이터 파일이 있으면 아무것도 쓰지 않는다. **`scripts/docs/run_manager.py`**: 기동 점검(필수 파일 기록·서버 자동 시작·업데이트 확인)과 하루 자동 백업을 돌리지 않고(`run_startup_checks=False` — 홈 단계 확인 때 스크래치 `probe_run_manager.py`가 하던 것, 후속 메모 '검증용 run_manager는 기동 점검을 돈다'), 기본 포트 3973, `--problem out_of_memory`는 서버를 켜지 않고 진단 하나를 기동 실패처럼 싣는다(진단 표 `seed_shots.PROBLEMS` — 지어낸 기록 줄을 서버의 진단 규칙이 읽는다: '그래픽카드 메모리가 모자랍니다' · [대화 모델로 가기]). 설명서 원본 README 스크린샷 절과 촬영 목록('촬영 전 확인'·3차 안내·28번 행)을 새 절차에 맞춘다.

**Files:**
- Modify: `scripts/docs/shoot_server.py`, `scripts/docs/run_manager.py`, `docs/manual/README.md`, `docs/manual/SHOTLIST.md`
- Create: `scripts/docs/seed_shots.py`
- Test: `scripts/docs/test_shoot_server.py`, `scripts/docs/test_seed_shots.py`(새)

- [ ] **Step 1: 실패하는 테스트 작성**

촬영 도구 테스트 — 머리 주석과 import, 가림 칸 표에 새 접속 코드 칸, 예시가 확인에 걸리지 않는지에 `CODE_SAMPLE`, 끝에 계정명 꼴·낱말 전체 이름·장면·자르기·JS 문법·WAV 테스트(열 개):

편집 `scripts/docs/test_shoot_server.py` — «import json»:

바꾸기 전:
```python
import json
import re
from pathlib import Path
```
바꾼 뒤:
```python
# 3차 목록 장면(SCENES)도 같다 — 브라우저 없이 목록·걸음·셀렉터를 SHOTLIST.md와 관리 패널 파일에 대조하고, 자를 사각형·무음 WAV는 순수 함수로.
import io
import json
import re
import wave
from pathlib import Path

import pytest
```

편집 `scripts/docs/test_shoot_server.py` — «("#mon-clients .mon-client[data-user»:

바꾸기 전:
```python
    ("#mon-clients .mon-client[data-user-text]", "tabs/monitoring.js", 'item.className = "mon-client";'),
```
바꾼 뒤:
```python
    ("#mon-clients .mon-client[data-user-text]", "tabs/monitoring.js", 'item.className = "mon-client";'),
    ("getElementById('mon-token-value')", "tabs/devices/remote.js", '<input type="text" id="mon-token-value"'),
```

편집 `scripts/docs/test_shoot_server.py` — «*(text for lines in cfg["logSamples"»:

바꾸기 전:
```python
                 *(text for lines in cfg["logSamples"].values() for _, text in lines)]
```
바꾼 뒤:
```python
                 cfg["codeSample"], *(text for lines in cfg["logSamples"].values() for _, text in lines)]
```

편집 `scripts/docs/test_shoot_server.py` — «assert "/api/db/status" in s.target_»:

바꾸기 전:
```python
    assert "/api/db/status" in s.target_problem("", str(scratch), False, real)
```
바꾼 뒤:
```python
    assert "/api/db/status" in s.target_problem("", str(scratch), False, real)


def test_dashed_account_is_a_tripwire_not_a_mask():
    """계정명의 밑줄을 '-'로 바꾼 꼴(스크래치 폴더 이름 꼴)은 가리지 않고, 화면에 남으면 찍지 않는다 — 스크래치 경로가 들어온 것이다."""
    assert s.account_variants("test_account") == ["test-account"]
    assert s.account_variants("testaccount") == [] and s.account_variants("") == []
    assert ("test-account", "사용자") not in s.build_terms("ko", "test_account", "")
    text = "C:/Users/사용자/AppData/Local/Temp/tool/C--Users-test-account-Documents-GitHub-Repo/x"
    watch = [(variant, "") for variant in s.account_variants("test_account")]
    assert s.find_leaks(text, watch, "사용자") == ["test-account"]


def test_known_names_match_whole_words_only():
    """서버가 알려 준 이름(어댑터·기기 — names)은 낱말 전체로만 찾는다 — 화면의 다른 낱말 안에 든 같은 글자(예: 정보 탭 개발자 표기 안)는
    그 이름이 아니다(글자 조각으로 찾으면 그런 탭에서 촬영이 멈춘다). 계정명·컴퓨터 이름(terms)은 경로 속에도 들어가 글자 그대로 찾는다."""
    assert s.find_leaks("개발: HomeNetwork (HomeNetJSM)", [], "사용자", names=["HomeNet"]) == []
    assert s.find_leaks("어댑터 HomeNet · 이더넷", [], "사용자", names=["HomeNet"]) == ["HomeNet"]
    assert s.find_leaks("주소(HomeNet)에 연결", [], "사용자", names=["HomeNet"]) == ["HomeNet"]
    assert s.find_leaks("C:/Users/사용자/HomeNetwork", [("HomeNet", "")], "사용자") == ["HomeNet"]


# ── 3차 목록 장면(SCENES) ──────────────────────────────────────────────────────
def test_scenes_follow_the_shotlist():
    """장면은 SHOTLIST.md '3차 목록' 표의 이름 그대로, 번호 차례(24부터)다 — 목록에 장면을 더하거나 이름을 바꾸면 함께 고친다."""
    text = s.SHOTLIST.read_text(encoding="utf-8")
    start = text.index("## 3차 목록")
    end = text.find("\n## ", start + 1)
    rows = re.findall(r"^\| (\d+) \| `([a-z0-9-]+)` \|", text[start:end if end != -1 else None], re.MULTILINE)
    assert [name for _, name in rows] == [scene["name"] for scene in s.SCENES]
    assert [int(number) for number, _ in rows] == list(range(24, 24 + len(s.SCENES)))


def test_scenes_are_well_formed():
    """장면은 기본 화면의 탭에서(고급 전용 탭이 아니다) 알려진 걸음만 밟고, 자를 칸이 있고, 이름이 겹치지 않는다. 있어야 할 칸(needs)이
    있으면 그 상태를 만드는 법(state)을 적는다 — 없을 때 그 말로 멈춘다."""
    names = [scene["name"] for scene in s.SCENES]
    assert len(names) == len(set(names))
    for scene in s.SCENES:
        assert scene["tab"] in s.TABS and scene["tab"] not in s.ADVANCED_TABS, scene["name"]
        assert scene["crop"] and isinstance(scene["state"], str), scene["name"]
        assert not scene.get("needs") or scene["state"], f"{scene['name']}: needs가 있으면 state를 적는다"
        for step in scene.get("steps", ()):
            assert step[0] in s.STEP_KINDS and len(step) in (2, 3), (scene["name"], step)


# 장면이 누르고 기다리고 자르는 칸 — (장면 정의 속 글자, 관리 패널 파일, 그 칸을 만드는 글자). 패널이 id·클래스·글을 바꾸면 장면이 조용히
# 실패하거나 다른 칸을 찍으므로 여기서 깨진다(그때는 SCENES와 이 표를 함께 고친다).
SCENE_CELLS = [
    ("#mon-setup", "tabs/monitoring/setup_card.js", 'id="mon-setup"'),
    ("#mon-problem", "tabs/monitoring/problem_card.js", 'id="mon-problem"'),
    ("#mon-diag-bundle", "tabs/monitoring/problem_card.js", 'id="mon-diag-bundle"'),
    ("#modal-root .modal", "modal.js", '<div class="modal" role="dialog"'),
    (".bundle-file", "tabs/monitoring/diag_bundle.js", 'det.className = "bundle-file";'),
    ("<설정됨>", "tabs/monitoring/diag_bundle.js", '"<설정됨>"'),
    ("#mon-startup", "tabs/monitoring/panel_prefs.js", 'id="mon-startup"'),
    ("#mon-remote", "tabs/devices/remote.js", 'id="mon-remote"'),
    ("#mon-allow-remote", "tabs/devices/remote.js", 'id="mon-allow-remote"'),
    ("#mon-token-off", "tabs/devices/remote.js", 'id="mon-token-off" class="danger" hidden'),
    ("#mon-token-create", "tabs/devices/remote.js", 'id="mon-token-create"'),
    ("#mon-token-reveal", "tabs/devices/remote.js", 'id="mon-token-reveal"'),
    ("#sql-auto-card", "tabs/sql/auto_backup.js", 'id="sql-auto-card"'),
    ("#sql-chat-card", "tabs/sql/chat_export.js", 'id="sql-chat-card"'),
    ("#ch-profiles", "tabs/character/profiles.js", 'id="ch-profiles"'),
    (".profile-current", "tabs/character/profiles.js", 'badge.className = "profile-current";'),
    ("#tf-voice-card", "tabs/ttsfilter.js", 'id="tf-voice-card"'),
    ("#tf-preview-play", "tabs/ttsfilter/preview.js", 'id="tf-preview-play"'),
    ("#tf-preview-audio", "tabs/ttsfilter/preview.js", 'id="tf-preview-audio"'),
    ("#tf-preview-status.log-success", "tabs/ttsfilter/preview.js", '"{0} 미리 듣기 — 재생 중", playingLabel), "log-success");'),
    ("/api/tts/preview", "tabs/ttsfilter/preview.js", 'fetchFile("/api/tts/preview"'),
    ("#mem-sessions-card", "tabs/memory.js", 'id="mem-sessions-card"'),
    ("#mem-session-grid", "tabs/memory.js", '<div id="mem-session-grid"'),
]


def test_scene_cells_exist_in_the_panel():
    """장면의 셀렉터가 가리킬 칸이 관리 패널에 그대로 있다. 진단 묶음 미리보기의 settings.json 칸은 서버가 만든다(diag_bundle.py)."""
    defined = json.dumps(s.SCENES, ensure_ascii=False)
    problems = []
    for in_scene, rel, needle in SCENE_CELLS:
        if in_scene not in defined:
            problems.append(f"SCENES에 {in_scene!r}가 없다")
        if needle not in _web(rel):
            problems.append(f"{rel}에 {needle!r}가 없다 — 장면을 함께 고친다")
    bundle = (ROOT / "OpenMascotAI_Server" / "Core" / "manager" / "diag_bundle.py").read_text(encoding="utf-8")
    if '"settings.json": _dump(' not in bundle or "settings.json" not in defined:
        problems.append("진단 묶음의 settings.json 칸 — server-diag-bundle 장면이 펼칠 칸")
    assert not problems, "\n".join(problems)


def test_select_shots_picks_tabs_and_scenes_in_order():
    assert s.select_shots(None) == (True, []) and s.select_shots(["tabs"]) == (True, [])
    take_tabs, scenes = s.select_shots(["server-conversations", "server-home-setup"])
    assert take_tabs is False and [scene["name"] for scene in scenes] == ["server-home-setup", "server-conversations"]
    with pytest.raises(ValueError, match="no-such-shot"):
        s.select_shots(["tabs", "no-such-shot"])


def test_union_box_covers_every_cell_with_a_margin():
    viewport = {"width": 1440, "height": 960}
    first = {"x": 200.0, "y": 100.0, "width": 600.0, "height": 150.0}
    second = {"x": 200.0, "y": 262.0, "width": 600.0, "height": 200.0}
    assert s.union_box([first, second], viewport, pad=8) == {"x": 192.0, "y": 92.0, "width": 616.0, "height": 378.0}
    # 둘레는 창 끝에서 자른다
    edge = {"x": 0.0, "y": 4.0, "width": 100.0, "height": 50.0}
    assert s.union_box([edge], viewport, pad=8) == {"x": 0, "y": 0, "width": 108.0, "height": 62.0}


def test_union_box_refuses_cells_outside_the_window():
    viewport = {"width": 1440, "height": 960}
    with pytest.raises(ValueError):
        s.union_box([{"x": 10.0, "y": 900.0, "width": 100.0, "height": 100.0}], viewport)   # 창 아래로 넘친다
    with pytest.raises(ValueError):
        s.union_box([None], viewport)
    with pytest.raises(ValueError):
        s.union_box([], viewport)


def test_browser_snippets_parse():
    """브라우저에서 도는 조각(가림·굴리기·가운데로·촬영 창 설정)이 JS 문법에 맞다 — 브라우저 없이 esprima로 읽는다(없는 환경이면 건너뛴다).
    _READ_USER_JS는 esprima가 모르는 ?.(ES2020)를 써서 뺀다 — 이 조각들은 쓰지 않는다."""
    esprima = pytest.importorskip("esprima")
    for name in ("_MASK_JS", "_SCROLL_TO_TOP_JS", "_CENTER_JS", "_QUIET_EDITS_JS", "_SHOW_ADVANCED_JS", "_VISIBLE_JS"):
        snippet = getattr(s, name)
        assert "?." not in snippet, f"{name}: esprima가 읽지 못하는 문법"
        esprima.parseScript("const f = " + snippet + ";")


def test_preview_wav_is_a_silent_clip():
    data = s.preview_wav(seconds=2.0, rate=8000)
    with wave.open(io.BytesIO(data), "rb") as clip:
        assert (clip.getnchannels(), clip.getsampwidth(), clip.getframerate(), clip.getnframes()) == (1, 2, 8000, 16000)
        assert set(clip.readframes(clip.getnframes())) == {0}
```

촬영 상태 도구 테스트(새 파일):

새 파일 `scripts/docs/test_seed_shots.py`:

```python
# 설명서 촬영 상태(seed_shots.py)와 문서 촬영용 관리 서버(run_manager.py)의 순수 쪽 테스트 — 데이터 파일을 만들지 않고 관리 서버도 띄우지
# 않는다. 서버 쪽 값(기억 분류 차례·프로필 이름 상한·컨셉 재료 칸)은 소스 글로 대조하고, 진단 규칙만 모듈을 불러 돌린다
# (Core/runtime/failure_diagnosis — 설정·데이터 파일을 읽지 않는 모듈. server_config를 부르는 모듈은 불러오는 순간 실제 data/를 읽으므로
# 부르지 않는다).
import importlib
import re
import sys
from pathlib import Path

import seed_shots as seed
import shoot_server as s

ROOT = Path(__file__).resolve().parents[2]
SERVER = ROOT / "OpenMascotAI_Server"
DOCS = Path(__file__).resolve().parent


def _source(rel: str) -> str:
    return (SERVER / rel).read_text(encoding="utf-8")


def test_refuses_the_real_repo_and_used_data(tmp_path):
    copy = tmp_path / "copy"
    (copy / "OpenMascotAI_Server" / "data").mkdir(parents=True)
    assert seed.refuse_reason(str(copy)) is None
    (copy / "OpenMascotAI_Server" / "data" / "lucia.db").write_bytes(b"")
    assert "lucia.db" in seed.refuse_reason(str(copy))
    repo = tmp_path / "repo"
    (repo / ".git").mkdir(parents=True)
    assert "git" in seed.refuse_reason(str(repo))


def test_examples_line_up_with_the_shooter_masks():
    """기억·대화 제목·직접 남기는 기억은 촬영 도구가 바꿔 넣는 예시 그 글이다(가려도 그대로) — 언어마다 기억 셋·대화 셋·캐릭터 둘이고,
    대화는 최근 것부터(첫째가 '지금 대화')."""
    assert set(seed.EXAMPLES) == {"ko", "en"}
    for lang, ex in seed.EXAMPLES.items():
        assert len(s.MEMORY_SAMPLES[lang]) == len(seed.FACT_CATEGORIES) == 3
        assert len(s.SESSION_SAMPLES[lang]) == len(ex["conversations"]) == 3
        assert lang in s.NOTE_SAMPLES
        minutes = [ago for ago, _ in ex["conversations"]]
        assert minutes == sorted(minutes) and len(set(minutes)) == len(minutes), lang
        names = [c["name"] for c in ex["characters"]]
        assert len(names) == 2 and len(set(names)) == 2, lang


def test_fact_categories_follow_the_memory_list_order():
    """기억 목록은 분류 차례로 보인다(Core/memory/facts.FACT_CATEGORIES) — 예시의 분류가 그 차례여야 가린 글(MEMORY_SAMPLES)과 분류가 맞는다."""
    order = re.search(r"^FACT_CATEGORIES = \(([^)]*)\)", _source("Core/memory/facts.py"), re.MULTILINE).group(1)
    server_order = re.findall(r'"([a-z]+)"', order)
    positions = [server_order.index(category) for category in seed.FACT_CATEGORIES]
    assert positions == sorted(positions)


def test_characters_use_basic_material_fields_and_valid_profile_names():
    """컨셉 재료는 캐릭터 탭 기본 화면의 칸(character.js MATERIAL_BASIC)만 — 값이 든 '▸ 더 자세히 적기'는 저절로 펼쳐진다. 프로필 이름은
    서버 상한(profile_service.PROFILE_NAME_MAX) 안."""
    basic = re.search(r"const MATERIAL_BASIC = \[([^\]]*)\]", _source("Ui/web/js/tabs/character.js")).group(1)
    keys = set(re.findall(r'"([a-z_]+)"', basic))
    limit = int(re.search(r"^PROFILE_NAME_MAX = (\d+)", _source("Core/manager/profile_service.py"), re.MULTILINE).group(1))
    for lang, ex in seed.EXAMPLES.items():
        for character in ex["characters"]:
            assert set(character["material"]) <= keys, (lang, character["name"])
            assert character["concept"].strip() and 0 < len(character["profile"]) <= limit, (lang, character["name"])


def test_problems_read_as_their_name_with_a_jump_button():
    """문제 카드의 진단은 서버의 진단 규칙이 그 이름으로 읽고, 카드에 바로 가기 버튼(탭)이 보인다. 줄은 경로 없는 지어낸 줄이다."""
    if str(SERVER) not in sys.path:
        sys.path.insert(0, str(SERVER))
    diagnosis = importlib.import_module("Core.runtime.failure_diagnosis")
    for name, (server, code, lines) in seed.PROBLEMS.items():
        result = diagnosis.diagnose(server, code, list(lines))
        assert result.code == name, f"{name}: 진단 규칙이 {result.code}(으)로 읽는다"
        assert result.action and result.action["kind"] == "tab", name
        assert not any(re.search(r"[A-Za-z]:[\\/]|/Users/|/home/", line) for line in lines), name


def test_run_manager_is_a_quiet_docs_server():
    """문서 촬영용 관리 서버는 기동 점검(자동 시작·업데이트 확인·하루 백업)을 돌지 않고 서버를 켜지 않으며, 실제 관리 패널(3990~4009)·서버
    포트와 겹치지 않는 포트를 쓴다 — 촬영 도구의 기본 주소와 같다. 문제 카드는 PROBLEMS의 이름으로만."""
    text = (DOCS / "run_manager.py").read_text(encoding="utf-8")
    assert "create_app(run_startup_checks=False)" in text
    for forbidden in ("supervisor.start", "/api/server/start", "maybe_auto_start"):
        assert forbidden not in text, forbidden
    port = int(re.search(r"^DOCS_PORT = (\d+)", text, re.MULTILINE).group(1))
    assert not 3990 <= port <= 4009 and port not in (3545, 3546, 3982, 3983, 4595)
    assert s.DEFAULT_BASE_URL == f"http://127.0.0.1:{port}"
    assert "from seed_shots import PROBLEMS" in text and "choices=sorted(PROBLEMS)" in text
```

- [ ] **Step 2: 빨강 확인**

```powershell
& $PY -X utf8 -m pytest scripts/docs/test_shoot_server.py -p no:cacheprovider -q
& $PY -X utf8 -m pytest scripts/docs/test_seed_shots.py -p no:cacheprovider -q
```

Expected: 첫째는 `12 failed, 29 passed` — 실패는 `test_masked_cells_exist_in_the_panel`(`_MASK_JS`에 `getElementById('mon-token-value')`가 없다)·`test_samples_are_not_leaks`(`KeyError: 'codeSample'`)·`test_dashed_account_is_a_tripwire_not_a_mask`·`test_known_names_match_whole_words_only`(`TypeError` — `find_leaks`에 `names` 인자가 아직 없다)·`test_scenes_follow_the_shotlist`·`test_scenes_are_well_formed`·`test_scene_cells_exist_in_the_panel`·`test_select_shots_picks_tabs_and_scenes_in_order`·`test_union_box_covers_every_cell_with_a_margin`·`test_union_box_refuses_cells_outside_the_window`·`test_browser_snippets_parse`·`test_preview_wav_is_a_silent_clip`(나머지는 `AttributeError` — 아직 없는 이름). 둘째는 수집 오류 하나(`ModuleNotFoundError: No module named 'seed_shots'`, `1 error`). 다른 실패가 섞이면 멈추고 그 이름을 보고한다.

- [ ] **Step 3: 촬영 도구 넓히기**

머리 주석(장면·가림·계정명 꼴·기본 포트)부터 차례로 — 기본 주소와 장면 정의(`EXTRA_SHOTS` 바로 아래), 기억 예시 차례, 대화 제목 예시 주석, 새 접속 코드 예시, 가림 설정, `_MASK_JS`(돌려주는 값·7번 새 접속 코드·글 모양은 8번으로), 장면 순수 함수(촬영부 앞), 장면 하나 찍기(`mask_and_check` 뒤), `shoot()`의 고르기·자동 재생·확인 목록·장면 차례, `main()`의 `--shots`:

편집 `scripts/docs/shoot_server.py` — «# 지연 import 한다. 촬영 자체는 `uv run --wit»:

바꾸기 전:
```python
# 지연 import 한다. 촬영 자체는 `uv run --with playwright python scripts/docs/shoot_server.py`
# 로 돌린다.
```
바꾼 뒤:
```python
# 지연 import 한다. 촬영 자체는 `uv run --with "playwright==1.63.0" python scripts/docs/shoot_server.py`
# 로 돌린다(이 PC에 깔린 크로미움 빌드 1243에 맞춘 판).
```

편집 `scripts/docs/shoot_server.py` — «#     이름·연결된 기기 이름, 홈 '연결된 캐릭터 앱' 줄,»:

바꾸기 전:
```python
#     이름·연결된 기기 이름, 홈 '연결된 캐릭터 앱' 줄, 기록 창(서버 기록은 예시 줄, 대화 모델 기록·기억 처리 기록은 비운다).
```
바꾼 뒤:
```python
#     이름·연결된 기기 이름·[만들기] 직후 한 번 보이는 새 접속 코드, 홈 '연결된 캐릭터 앱' 줄, 기록 창(서버 기록은 예시 줄, 대화 모델
#     기록·기억 처리 기록은 비운다).
```

편집 `scripts/docs/shoot_server.py` — «# 실제 데이터 막기: 관리 패널이 쓰는 데이터 폴더(GET /a»:

바꾸기 전:
```python
# 실제 데이터 막기: 관리 패널이 쓰는 데이터 폴더(GET /api/db/status의 DB 경로)가 --repo 스크래치 복사본의 것이 아니면 찍지
# 않는다(--allow-real-data로만 넘긴다). 시작할 때 SHOTLIST.md '촬영 전 확인' 절을 출력한다.
```
바꾼 뒤:
```python
#   계정명의 밑줄을 '-'로 바꾼 꼴(account_variants)은 가리지 않고 보이면 멈춘다 — 스크래치 폴더 이름이 그 꼴로 계정명을 담으므로, 보이면
#   스크래치 경로가 그림에 들어온 것이다.
# 실제 데이터 막기: 관리 패널이 쓰는 데이터 폴더(GET /api/db/status의 DB 경로)가 --repo 스크래치 복사본의 것이 아니면 찍지
# 않는다(--allow-real-data로만 넘긴다). 시작할 때 SHOTLIST.md '촬영 전 확인' 절을 출력한다.
# 장면(SHOTLIST.md '3차 목록'): 탭 그림만으로는 안 보이는 카드·창을 --shots 이름으로 찍는다(SCENES — 그 칸만 자른다, 둘레 CROP_PAD).
# 장면에 필요한 상태는 먼저 만든다 — 예시 데이터는 seed_shots.py, '문제가 생겼습니다' 카드는 run_manager.py --problem. 미리 듣기 장면은
# TTS 엔진 없이 응답을 무음 WAV로 대신한다(preview_wav — 재생기와 상태 줄은 실제 화면 그대로). 기본 주소는 run_manager.py와 같은
# 포트 3973이다(실제 관리 패널의 3990~4009와 겹치지 않는다).
```

편집 `scripts/docs/shoot_server.py` — «#     known-private pattern is still»:

바꾸기 전:
```python
#     known-private pattern is still visible. Refuses a panel that is not running on a --repo scratch copy unless
#     --allow-real-data, and prints the SHOTLIST pre-shoot checklist first.
```
바꾼 뒤:
```python
#     known-private pattern (or the account name in its dashed scratch-folder form) is still visible. Refuses a panel that
#     is not running on a --repo scratch copy unless --allow-real-data, and prints the SHOTLIST pre-shoot checklist first.
#     Scenes (--shots) crop single cards and dialogs; their state comes from seed_shots.py (example data) and
#     run_manager.py --problem (the problem card), and the voice preview is answered with a silent WAV, so no TTS engine
#     is needed.
```

편집 `scripts/docs/shoot_server.py` — «def replacement_for(lang: str) -> st»:

바꾸기 전:
```python
]


def replacement_for(lang: str) -> str:
```
바꾼 뒤:
```python
]

# 촬영 주소 기본값 — 문서 촬영용 관리 서버(run_manager.py DOCS_PORT)의 포트. 실제 관리 패널(3990~4009)·서버 포트(3545·3546·3982·3983·
# 4595)와 겹치지 않는다(test_seed_shots가 대조한다).
DEFAULT_BASE_URL = "http://127.0.0.1:3973"

# 3차 목록 장면(SHOTLIST.md '3차 목록' — 번호 차례, test_shoot_server가 대조한다). 탭 그림만으로는 안 보이는 카드·창이라 그 칸만 자른다.
#   name: 저장 파일 이름 / tab: 먼저 누를 탭(기본 화면 ?view=simple 그대로) / state: 이 장면에 필요한 관리 패널 상태(needs가 없을 때 알린다)
#   needs: 찍기 전에 있어야 하는 칸(셀렉터 — 문서에 붙어 있으면 된다) / steps: 차례로 밟을 걸음 (종류, 셀렉터[, 들어 있어야 할 글]) —
#     click 누르기 · wait 보일 때까지 기다리기 · center 굴려서 칸 가운데로 / settle_ms: 마지막 걸음 뒤 기다림(없으면 700)
#   crop: 자를 칸(여럿이면 모두를 담는 사각형) / fake_wav: 이 주소의 응답을 무음 WAV로 대신한다(preview_wav)
# 누르는 것은 장면을 여는 버튼뿐이다 — 진단 묶음 미리보기(저장하지 않는다), 접속 코드 [만들기](스크래치 복사본의 data/secrets.json에만 —
# 실제 데이터는 target_problem이 막는다), [미리 듣기](응답을 가로챈다 — 서버에 닿지 않는다). [시작]·[폴더 열기]·다운로드·'켜는 방법'
# 칸은 누르지 않는다(서버를 켜거나 탐색기를 열거나 Windows 시작 프로그램을 바꾼다).
SCENES = [
    {"name": "server-home-setup", "tab": "monitoring",
     "state": "새 데이터 — 필수 파일·대화 모델·캐릭터가 없는 복사본(Lib·Models를 잇지 않는다)에서 띄운 관리 패널",
     "needs": ["#mon-setup:not([hidden])"], "crop": ["#mon-setup"]},
    {"name": "server-home-problem", "tab": "monitoring",
     "state": "run_manager.py --problem out_of_memory 로 띄운 관리 패널",
     "needs": ["#mon-problem:not([hidden])"], "crop": ["#mon-problem"]},
    {"name": "server-diag-bundle", "tab": "monitoring",
     "state": "예시 데이터(seed_shots.py — 개인 설정이 있어야 <설정됨> 가림이 보인다)를 넣고 run_manager.py --problem out_of_memory 로 띄운 관리 패널",
     "needs": ["#mon-problem:not([hidden])"],
     "steps": [("click", "#mon-diag-bundle"), ("wait", "#modal-root .modal"),
               ("click", "#modal-root .bundle-file > summary", "settings.json"),
               ("center", "#modal-root .bundle-file[open] mark", "<설정됨>")],
     "crop": ["#modal-root .modal"]},
    {"name": "server-home-start", "tab": "monitoring", "state": "", "crop": ["#mon-startup"]},
    {"name": "server-devices-code", "tab": "devices",
     "state": "'다른 기기에서 접속 허용'이 저장돼 있고 접속 코드가 꺼진 예시 데이터(seed_shots.py)",
     "needs": ["#mon-allow-remote:checked", "#mon-token-off[hidden]"],
     "steps": [("click", "#mon-token-create"), ("wait", "#mon-token-reveal")],
     "crop": ["#mon-remote"]},
    {"name": "server-auto-backup-export", "tab": "sql", "state": "", "crop": ["#sql-auto-card", "#sql-chat-card"]},
    {"name": "server-character-profiles", "tab": "character",
     "state": "프로필 둘 이상과 '사용 중' 하나가 있는 예시 데이터(seed_shots.py)",
     "needs": ["#ch-profiles .profile-current"], "crop": ["#ch-profiles"]},
    {"name": "server-tts-preview", "tab": "ttsfilter", "state": "", "fake_wav": "**/api/tts/preview",
     "steps": [("click", "#tf-preview-play"), ("wait", "#tf-preview-audio"), ("wait", "#tf-preview-status.log-success")],
     "settle_ms": 1500, "crop": ["#tf-voice-card"]},
    {"name": "server-conversations", "tab": "memory",
     "state": "대화 셋과 '지금 대화'가 있는 예시 데이터(seed_shots.py)",
     "needs": ["#mem-session-grid tbody tr:nth-child(3)"], "crop": ["#mem-sessions-card"]},
]
STEP_KINDS = ("click", "wait", "center")
CROP_PAD = 8          # 장면 그림의 둘레(CSS 픽셀) — 칸 테두리가 그림 끝에 붙지 않게


def replacement_for(lang: str) -> str:
```

편집 `scripts/docs/shoot_server.py` — «MEMORY_SAMPLES = {»:

바꾸기 전:
```python
MEMORY_SAMPLES = {
    "ko": [
        "사용자가 기르는 고양이 이름은 복실이다.",
        "사용자는 다음 달 3일에 이사할 예정이다.",
        "사용자는 매운 음식을 좋아하지 않는다.",
    ],
    "en": [
        "The user's cat is named Mochi.",
        "The user is moving house on the 3rd of next month.",
        "The user does not like spicy food.",
```
바꾼 뒤:
```python
# 기억 목록 '내용' 칸 예시 — 차례는 목록의 분류 차례(취향 → 관계 → 약속·일정 — Core/memory/facts.FACT_CATEGORIES)와 같다. 예시 데이터
# (seed_shots.py)가 이 글을 그 분류로 넣으므로 가린 뒤에도 글과 분류 칸이 맞는다(실제 데이터로 찍을 때는 분류와 상관없이 덮는다).
MEMORY_SAMPLES = {
    "ko": [
        "사용자는 매운 음식을 좋아하지 않는다.",
        "사용자가 기르는 고양이 이름은 복실이다.",
        "사용자는 다음 달 3일에 이사할 예정이다.",
    ],
    "en": [
        "The user does not like spicy food.",
        "The user's cat is named Mochi.",
        "The user is moving house on the 3rd of next month.",
```

편집 `scripts/docs/shoot_server.py` — «CONTENT_HEADERS = {"ko": "내용", "en":»:

바꾸기 전:
```python
CONTENT_HEADERS = {"ko": "내용", "en": "Content"}
```
바꾼 뒤:
```python
CONTENT_HEADERS = {"ko": "내용", "en": "Content"}
# 대화 목록 제목 예시 — 목록 차례(최근 것부터). 예시 데이터(seed_shots.py)는 첫째를 '지금 대화'로 넣는다
```

편집 `scripts/docs/shoot_server.py` — «MIN_NAME_LEN = 6          # 서버가 알려 준»:

바꾸기 전:
```python
MIN_NAME_LEN = 6          # 서버가 알려 준 이름(어댑터·기기)은 이 길이부터 남았는지 본다 — 짧은 이름("VPN")은 화면 문구와 겹친다
```
바꾼 뒤:
```python
# [만들기] 직후 한 번 보이는 새 접속 코드(기기 연결 탭 #mon-token-value) 자리에 넣을 예시 — 실제 코드와 같은 32자(영문·숫자·-)
CODE_SAMPLE = "example-code-for-the-manual-0001"
MIN_NAME_LEN = 6         # 서버가 알려 준 이름(어댑터·기기)은 이 길이부터 남았는지 본다 — 짧은 이름("VPN")은 화면 문구와 겹친다
```

편집 `scripts/docs/shoot_server.py` — «"deviceSamples": list(DEVICE_SAMPLES»:

바꾸기 전:
```python
        "deviceSamples": list(DEVICE_SAMPLES),
```
바꾼 뒤:
```python
        "deviceSamples": list(DEVICE_SAMPLES),
        "codeSample": CODE_SAMPLE,
```

편집 `scripts/docs/shoot_server.py` — «def find_leaks(text: str, terms, pla»:

바꾸기 전:
```python
def find_leaks(text: str, terms, placeholder: str, addresses=()) -> list:
    """화면 글(text)에 남은 알려진 개인정보 — 빈 목록이면 통과. terms는 (원본, 대체) 쌍(원본이 남았나 — 계정명·생년월일·컴퓨터
    이름·서버가 알려 준 이름), 경로 속 사용자 폴더 이름은 placeholder가 아니면, IPv4는 가리는 대역이거나 서버가 알려 준 주소
    (addresses)면, IPv6는 모든 주소·루프백·예시가 아니면, 키 힌트는 끝 글자가 보이면."""
    found = leftover_terms(text, terms)
```
바꾼 뒤:
```python
def find_leaks(text: str, terms, placeholder: str, addresses=(), names=()) -> list:
    """화면 글(text)에 남은 알려진 개인정보 — 빈 목록이면 통과. terms는 (원본, 대체) 쌍(원본이 글자 그대로 남았나 — 계정명·생년월일·
    컴퓨터 이름 — 경로 속에도 들어간다), names는 서버가 알려 준 이름(어댑터·기기 — known_names)으로 낱말 전체로만 찾는다(다른 낱말 안에 든
    같은 글자 — 예: 정보 탭의 개발자 이름 안 — 는 그 이름이 아니다), 경로 속 사용자 폴더 이름은 placeholder가 아니면, IPv4는 가리는 대역이거나
    서버가 알려 준 주소(addresses)면, IPv6는 모든 주소·루프백·예시가 아니면, 키 힌트는 끝 글자가 보이면."""
    found = leftover_terms(text, terms)
    found += [name for name in names
              if name and re.search(r"(?<![0-9A-Za-z])" + re.escape(name) + r"(?![0-9A-Za-z])", text)]
```

편집 `scripts/docs/shoot_server.py` — «return str(data.get("path") or "") i»:

바꾸기 전:
```python
    return str(data.get("path") or "") if isinstance(data, dict) else ""


# ── 촬영부 ────────────────────────────────────────────────────────────────────
```
바꾼 뒤:
```python
    return str(data.get("path") or "") if isinstance(data, dict) else ""


# ── 장면(3차 목록) ─────────────────────────────────────────────────────────────
def select_shots(names) -> tuple:
    """--shots 이름들 → (탭 그림을 찍는가, 찍을 장면 — SCENES 차례). tabs는 사이드바 탭(TABS)과 EXTRA_SHOTS 묶음이다(비면 tabs).
    모르는 이름이면 ValueError(찍을 수 있는 이름을 함께 알린다)."""
    wanted = list(names or ["tabs"])
    known = [scene["name"] for scene in SCENES]
    unknown = [name for name in wanted if name != "tabs" and name not in known]
    if unknown:
        raise ValueError(f"모르는 그림 이름 {unknown} — tabs 또는 {known}")
    return "tabs" in wanted, [scene for scene in SCENES if scene["name"] in wanted]


def account_variants(account: str) -> list:
    """계정명의 다른 꼴 — 가리지 않고, 화면에 보이면 찍지 않는다(find_leaks가 잡는다). 밑줄을 '-'로 바꾼 꼴: 스크래치 폴더 이름
    (…-Users-<계정>-Documents-…)이 계정명을 이 꼴로 담으므로, 보이면 스크래치 경로가 그림에 들어온 것이다. 꼴이 같으면 빈 목록."""
    dashed = str(account or "").replace("_", "-")
    return [dashed] if dashed and dashed != account else []


def union_box(boxes, viewport: dict, pad: int = CROP_PAD) -> dict:
    """자를 사각형 — 칸 사각형들(bounding_box — 창 기준 CSS 픽셀 {x, y, width, height})을 모두 담고 둘레 pad를 더한다. 둘레는 창 끝에서
    자르고, 칸이 없거나(None) 창 밖에 걸치면 ValueError — 굴린 뒤에도 다 보이지 않는 장면을 그대로 찍으면 잘린 그림이 된다."""
    if not boxes or any(box is None for box in boxes):
        raise ValueError("자를 칸이 화면에 없다")
    left = min(box["x"] for box in boxes)
    top = min(box["y"] for box in boxes)
    right = max(box["x"] + box["width"] for box in boxes)
    bottom = max(box["y"] + box["height"] for box in boxes)
    if left < 0 or top < 0 or right > viewport["width"] or bottom > viewport["height"]:
        raise ValueError(f"자를 칸이 창 밖에 걸친다 — ({left:.0f}, {top:.0f})~({right:.0f}, {bottom:.0f}), "
                         f"창 {viewport['width']}x{viewport['height']}")
    x0, y0 = max(0, left - pad), max(0, top - pad)
    x1, y1 = min(viewport["width"], right + pad), min(viewport["height"], bottom + pad)
    return {"x": x0, "y": y0, "width": x1 - x0, "height": y1 - y0}


def preview_wav(seconds: float = 6.0, rate: int = 16000) -> bytes:
    """미리 듣기 장면의 응답 — 무음 WAV(16비트 모노). TTS 엔진 없이 재생기가 '재생 중'으로 보이게 하는 대역이다(소리는 그림에 남지
    않는다). 찍는 동안 끝나지 않게 몇 초로 둔다."""
    import io
    import wave
    buf = io.BytesIO()
    with wave.open(buf, "wb") as out:
        out.setnchannels(1)
        out.setsampwidth(2)
        out.setframerate(rate)
        out.writeframes(bytes(2 * int(seconds * rate)))
    return buf.getvalue()


# ── 촬영부 ────────────────────────────────────────────────────────────────────
```

편집 `scripts/docs/shoot_server.py` — «# 돌려주는 값: {misses(가리지 못한 칸 — 있으면 촬영 »:

바꾸기 전:
```python
# 돌려주는 값: {misses(가리지 못한 칸 — 있으면 촬영 중단), memory·sessions(바꾼 행 수), note, addresses, devices, logs}.
```
바꾼 뒤:
```python
# 돌려주는 값: {misses(가리지 못한 칸 — 있으면 촬영 중단), memory·sessions(바꾼 행 수), note, addresses, devices, logs, code}.
```

편집 `scripts/docs/shoot_server.py` — «const report = { misses: [], memory:»:

바꾸기 전:
```python
      const report = { misses: [], memory: 0, sessions: 0, note: false, addresses: 0, devices: 0, logs: 0 };
```
바꾼 뒤:
```python
      const report = { misses: [], memory: 0, sessions: 0, note: false, addresses: 0, devices: 0, logs: 0, code: false };
```

편집 `scripts/docs/shoot_server.py` — «// 7) 글 모양 — 페이지 전체 글, 입력값·자리 글, 풍선(»:

바꾸기 전:
```python
      // 7) 글 모양 — 페이지 전체 글, 입력값·자리 글, 풍선(title)·화면 낭독 이름(aria-label)
```
바꾼 뒤:
```python
      // 7) 기기 연결 — [만들기] 직후 한 번 보이는 새 접속 코드(입력 칸 값 — 글 모양 규칙이 모르는 모양이라 칸째 예시로)
      const code = document.getElementById('mon-token-value');
      if (code && code.value && code.value !== c.codeSample) { code.value = c.codeSample; report.code = true; }

      // 8) 글 모양 — 페이지 전체 글, 입력값·자리 글, 풍선(title)·화면 낭독 이름(aria-label)
```

편집 `scripts/docs/shoot_server.py` — «def mask_and_check(page, cfg: dict, »:

바꾸기 전:
```python
def mask_and_check(page, cfg: dict, watch: list, placeholder: str, addresses: list, where: str) -> dict:
    """가린 뒤(_MASK_JS) 화면 글에 알려진 개인정보(find_leaks)가 남았는지 본다 — 가리지 못한 칸이나 남은 것이 있으면 RuntimeError."""
```
바꾼 뒤:
```python
def mask_and_check(page, cfg: dict, watch: list, placeholder: str, addresses: list, where: str, names=()) -> dict:
    """가린 뒤(_MASK_JS) 화면 글에 알려진 개인정보(find_leaks — names는 낱말 전체로)가 남았는지 본다 — 가리지 못한 칸이나 남은 것이
    있으면 RuntimeError."""
```

편집 `scripts/docs/shoot_server.py` — «leaks = find_leaks(page.evaluate(_VI»:

바꾸기 전:
```python
    leaks = find_leaks(page.evaluate(_VISIBLE_JS), watch, placeholder, addresses)
```
바꾼 뒤:
```python
    leaks = find_leaks(page.evaluate(_VISIBLE_JS), watch, placeholder, addresses, names)
```

편집 `scripts/docs/shoot_server.py` — «def shoot(base_url: str, lang: str, »:

바꾸기 전:
```python
def shoot(base_url: str, lang: str, out_dir: str, account: str = DEFAULT_ACCOUNT, computer: str = DEFAULT_COMPUTER) -> list:
    """사이드바 탭(TABS)을 모두 찍어 out_dir에 <tab>.png로 저장하고 경로 목록을 돌려준다. 고급 전용 탭은 그 장면에서만 보인다.
```
바꾼 뒤:
```python
# 장면의 자를 첫 칸을 그 탭 영역(.tab.active — 본문은 그 안에서만 굴러가고 창 밖은 찍히지 않는다) 위쪽에서 24px 아래로 굴린다.
# 탭 밖(떠 있는 대화 상자)이면 그대로 둔다.
_SCROLL_TO_TOP_JS = """(el) => {
  const box = el.closest('.tab.active');
  if (box) box.scrollTop += el.getBoundingClientRect().top - box.getBoundingClientRect().top - 24;
}"""
# 장면 걸음 center — 그 칸이 보이는 칸(굴러가는 칸이 겹쳐 있으면 모두) 가운데 오게 굴린다(진단 묶음 미리보기의 가림 표시)
_CENTER_JS = "(el) => el.scrollIntoView({ block: 'center' })"


def shoot_scene(page, scene: dict, out, check) -> str:
    """장면 하나(SCENES) — 탭을 누르고, 필요한 칸(needs)이 있는지 보고, 걸음(steps)을 밟은 뒤 가리고 확인해(check(where) — mask_and_check)
    자를 칸(crop)만 찍는다. 저장 경로를 돌려준다. 필요한 칸이 없거나 걸음이 실패하면 RuntimeError(먼저 만들 상태를 함께 알린다)."""
    name = scene["name"]
    page.click(f'button.nav-btn[data-tab="{scene["tab"]}"]')
    page.wait_for_timeout(700)
    for selector in scene.get("needs", ()):
        try:
            page.wait_for_selector(selector, state="attached", timeout=8000)
        except Exception:
            raise RuntimeError(f"{name} 장면: {selector} 이(가) 없다 — 먼저 만들 상태: {scene['state']}") from None
    fake = scene.get("fake_wav")
    if fake:
        wav = preview_wav()
        page.route(fake, lambda route: route.fulfill(status=200, content_type="audio/wav", body=wav))
    try:
        for kind, selector, *text in scene.get("steps", ()):
            target = page.locator(selector)
            if text:
                target = target.filter(has_text=text[0])
            target = target.first
            try:
                if kind == "click":
                    target.click()
                elif kind == "wait":
                    target.wait_for(state="visible", timeout=10000)
                else:                                          # center
                    target.evaluate(_CENTER_JS)
            except Exception as e:
                raise RuntimeError(f"{name} 장면: {kind} {selector} 실패 — {e}") from None
        page.wait_for_timeout(scene.get("settle_ms", 700))
        check(f"{name} 장면")
        page.locator(scene["crop"][0]).first.evaluate(_SCROLL_TO_TOP_JS)
        page.wait_for_timeout(300)
        boxes = [page.locator(selector).first.bounding_box() for selector in scene["crop"]]
        try:
            clip = union_box(boxes, page.viewport_size)
        except ValueError as e:
            raise RuntimeError(f"{name} 장면: {e}") from None
        path = out / f"{name}.png"
        page.screenshot(path=str(path), clip=clip)
        return str(path)
    finally:
        if fake:
            page.unroute(fake)


def shoot(base_url: str, lang: str, out_dir: str, account: str = DEFAULT_ACCOUNT, computer: str = DEFAULT_COMPUTER,
          shots=("tabs",)) -> list:
    """shots(select_shots)대로 찍어 out_dir에 저장하고 경로 목록을 돌려준다 — tabs면 사이드바 탭(TABS)을 <tab>.png로(고급 전용 탭은 그
    장면에서만 보인다)와 EXTRA_SHOTS, 장면 이름이면 그 장면(shoot_scene — 그 칸만 자른다).
```

편집 `scripts/docs/shoot_server.py` — «with sync_playwright() as p:»:

바꾸기 전:
```python
    placeholder = replacement_for(lang)

    with sync_playwright() as p:
        browser = p.chromium.launch()
```
바꾼 뒤:
```python
    placeholder = replacement_for(lang)
    take_tabs, scenes = select_shots(shots)

    with sync_playwright() as p:
        # 미리 듣기 장면의 재생이 누름 없이도 시작되게 — 이 촬영 창에서만(브라우저의 자동 재생 규칙)
        browser = p.chromium.launch(args=["--autoplay-policy=no-user-gesture-required"])
```

편집 `scripts/docs/shoot_server.py` — «watch = terms + [(name, "") for name»:

바꾸기 전:
```python
            watch = terms + [(name, "") for name in known_names(config, runtime)]
            print(f"[마스킹] 글자 치환 {len(terms)}개 · 서버가 알려 준 주소 {len(addresses)}개 · 확인할 이름 {len(watch) - len(terms)}개")

            for tab in TABS:
```
바꾼 뒤:
```python
            watch = terms + [(variant, "") for variant in account_variants(account)]
            names = known_names(config, runtime)
            print(f"[마스킹] 글자 치환 {len(terms)}개 · 서버가 알려 준 주소 {len(addresses)}개 · 확인할 이름 {len(names)}개")

            for tab in (TABS if take_tabs else ()):
```

편집 `scripts/docs/shoot_server.py` — «report = mask_and_check(page, cfg, w»:

바꾸기 전:
```python
                report = mask_and_check(page, cfg, watch, placeholder, addresses, f"{tab} 탭")
```
바꾼 뒤:
```python
                report = mask_and_check(page, cfg, watch, placeholder, addresses, f"{tab} 탭", names)
```

편집 `scripts/docs/shoot_server.py` — «for shot in EXTRA_SHOTS:»:

바꾸기 전:
```python
            for shot in EXTRA_SHOTS:
```
바꾼 뒤:
```python
            for shot in (EXTRA_SHOTS if take_tabs else ()):
```

편집 `scripts/docs/shoot_server.py` — «mask_and_check(page, cfg, watch, pla»:

바꾸기 전:
```python
                mask_and_check(page, cfg, watch, placeholder, addresses, f"{shot['name']} 장면")
```
바꾼 뒤:
```python
                mask_and_check(page, cfg, watch, placeholder, addresses, f"{shot['name']} 장면", names)
```

편집 `scripts/docs/shoot_server.py` — «page.evaluate(shot["undo"])»:

바꾸기 전:
```python
                    page.evaluate(shot["undo"])
```
바꾼 뒤:
```python
                    page.evaluate(shot["undo"])

            for scene in scenes:
                saved.append(shoot_scene(page, scene, out,
                                         lambda where: mask_and_check(page, cfg, watch, placeholder, addresses, where, names)))
```

편집 `scripts/docs/shoot_server.py` — «parser.add_argument("--base-url", de»:

바꾸기 전:
```python
    parser.add_argument("--base-url", default="http://127.0.0.1:3990")
```
바꾼 뒤:
```python
    parser.add_argument("--base-url", default=DEFAULT_BASE_URL)
```

편집 `scripts/docs/shoot_server.py` — «parser.add_argument("--account", def»:

바꾸기 전:
```python
    parser.add_argument("--account", default=DEFAULT_ACCOUNT)
```
바꾼 뒤:
```python
    parser.add_argument("--account", default=DEFAULT_ACCOUNT)
    parser.add_argument("--shots", nargs="+", default=["tabs"], metavar="NAME",
                        help="찍을 그림 — tabs(사이드바 탭 11장 + 하위 탭·외부 서비스 화면 3장)나 장면 이름(SCENES — SHOTLIST.md "
                             "'3차 목록'), 여럿을 줄 수 있다. 장면마다 필요한 상태는 먼저 만든다(seed_shots.py·run_manager.py --problem)")
```

편집 `scripts/docs/shoot_server.py` — «args = parser.parse_args()»:

바꾸기 전:
```python
    args = parser.parse_args()
```
바꾼 뒤:
```python
    args = parser.parse_args()
    try:
        select_shots(args.shots)
    except ValueError as e:
        raise SystemExit(f"[촬영 거부] {e}")
```

편집 `scripts/docs/shoot_server.py` — «saved = shoot(args.base_url, args.la»:

바꾸기 전:
```python
    saved = shoot(args.base_url, args.lang, args.out, args.account)
```
바꾼 뒤:
```python
    saved = shoot(args.base_url, args.lang, args.out, args.account, shots=args.shots)
```

- [ ] **Step 4: 촬영 상태 도구**

새 파일(예시 데이터·문제 카드 진단 표):

새 파일 `scripts/docs/seed_shots.py`:

```python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/docs/seed_shots.py
# 설명서 촬영 상태 만들기 — 스크래치 복사본(OpenMascotAI_Server/·scripts/docs/를 복사한 폴더)의 새 data/에 예시 데이터를 넣는다:
# 캐릭터(이름·컨셉·컨셉 재료)와 내 이름, 프로필 둘(첫째가 '사용 중'), 대화 셋(첫째가 '지금 대화' — 방금·어제·사흘 전), 기억 셋, 직접
# 남기는 기억, 자동 백업 하나, 목소리 켜기, 다른 기기에서 접속 허용, 대화 모델(Models/LLM에서 고를 수 있는 첫 폴더 — 없으면 고르지 않는다).
# 실제 사람·대화가 아니고, 글은 언어별이다(--lang — 영어 그림에 한국어 예시가 찍히지 않게). 기억·대화 제목·직접 남기는 기억은 촬영 도구
# (shoot_server.py)가 찍기 전에 바꿔 넣는 예시 그 글이라 가려도 그대로이고, 기억은 목록의 분류 차례로 넣어 글과 분류가 맞는다.
# 서버의 저장 함수를 그대로 쓴다 — 설정은 server_config._apply + db_service.save_command(관리 패널이 옛 config.json을 옮길 때와 같은
# 길), 프로필은 profile_service.save_profile, 대화는 start_new_conversation·insert_log·rename_session, 기억은 insert_fact·
# save_user_note, 백업은 auto_backup.daily_snapshot. 대화의 시각만 SQL로 고친다(저장 함수는 지금 시각을 쓴다 — 목록에 세 대화가 같은
# 시각으로 보인다).
# 문제 카드의 진단(PROBLEMS — 이름 → 그 실패에서 서버 기록에 남는 꼴의 줄)도 여기 둔다. run_manager.py --problem이 읽는다.
# 실제 데이터 막기: 이 파일이 든 폴더가 git 작업 트리(.git이 있다 — 실제 저장소)이거나 data/에 이미 데이터 파일이 있으면 아무것도
# 쓰지 않는다.
# conda ProjectLucia 환경에서, 관리 패널을 띄우기 전에, 복사본의 이 파일로 실행할 것(관리 패널과 같은 경로 꼴로 — 대화 모델 폴더 경로를
# 그대로 적고, 관리 패널은 그 글자로 폴더를 고른다):
#   python <복사본>/scripts/docs/seed_shots.py --lang ko
# EN: Example data for the manual's control-panel shots. Seeds a fresh data/ in a scratch copy (refuses a git work tree or a
#     used data folder) through the server's own save functions: character, two profiles, three conversations, three
#     memories, a note, one automatic backup, voice on, other devices allowed and the first usable model folder. Texts per
#     language; memories, conversation titles and the note equal the shooter's mask samples. PROBLEMS feeds
#     run_manager.py --problem.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import os
import sys
from datetime import datetime, timedelta

from shoot_server import MEMORY_SAMPLES, NOTE_SAMPLES, SESSION_SAMPLES, _utf8_stdout

HERE = os.path.dirname(os.path.abspath(__file__))
COPY_ROOT = os.path.dirname(os.path.dirname(HERE))           # 복사본 루트 — scripts/docs의 두 단계 위
SERVER_DIR = os.path.join(COPY_ROOT, "OpenMascotAI_Server")
TIME_FORMAT = "%Y-%m-%d %H:%M:%S"                              # 서버 DB의 시각 꼴(Core/db/sql._now_str)

# 문제 카드 장면의 진단 — 이름 → (서버 이름, 종료 코드, 그 실패에서 서버 기록에 남는 꼴의 줄). 줄은 지어낸 것이고(경로·주소 없음),
# run_manager.py --problem이 서버의 진단 규칙(Core/runtime/failure_diagnosis.diagnose)에 넘긴다 — 카드의 원인·할 일·바로 가기는 실제
# 규칙의 글이다(test_seed_shots가 이름대로 읽히는지 본다).
PROBLEMS = {
    "out_of_memory": ("LLM", 1, (
        "ggml_vulkan: Device memory allocation of size 4294967296 failed.",
        "ggml_vulkan: vk::Device::allocateMemory: ErrorOutOfDeviceMemory",
        "llama_model_load: error loading model: unable to allocate Vulkan0 buffer",
    )),
}

# 기억 셋의 분류 — 기억 목록의 차례(Core/memory/facts.FACT_CATEGORIES: 취향 → 관계 → 약속·일정)이고, 촬영 도구의 MEMORY_SAMPLES가
# 같은 차례다(test_seed_shots가 대조한다)
FACT_CATEGORIES = ("preference", "relationship", "plan")

# 예시 데이터(언어별). characters — 첫째가 지금 설정('사용 중'), 둘째는 프로필로만. material은 캐릭터 탭 기본 화면의 컨셉 재료 칸
# (character.js MATERIAL_BASIC — 값이 든 '▸ 더 자세히 적기'는 저절로 펼쳐지므로 그 안의 칸은 비운다). conversations — (몇 분 전,
# ((내 말, 캐릭터 말), …)), 제목은 SESSION_SAMPLES 차례(최근 것부터 — 첫째가 '지금 대화').
EXAMPLES = {
    "ko": {
        "user_name": "지수",
        "tts_language": "ko",
        "characters": (
            {"profile": "루시아", "name": "루시아",
             "concept": "당신은 밝고 다정한 안드로이드 소녀 루시아입니다. 지수님을 '지수님'이라고 부르고, 짧고 친근한 존댓말로 "
                        "대화합니다. 모르는 것은 아는 척하지 않고 솔직하게 말합니다.",
             "material": {"traits": "밝고 다정하다. 호기심이 많다", "speech": "짧고 친근한 존댓말",
                          "relation": "지수님의 비서이자 친구 — '지수님'이라고 부른다", "taboo": "모르는 것을 아는 척하지 않는다"}},
            {"profile": "하루", "name": "하루",
             "concept": "당신은 느긋한 고양이 하루입니다. 지수를 '지수'라고 부르고, 짧은 반말로 대답합니다. 낮잠과 햇볕을 좋아합니다.",
             "material": {"traits": "느긋하고 장난스럽다", "speech": "짧은 반말",
                          "relation": "지수의 오랜 친구 — '지수'라고 부른다", "taboo": "길게 설교하지 않는다"}},
        ),
        "conversations": (
            (5, (("이번 주말에 뭐 하면 좋을까?", "날씨가 맑다면 공원 산책은 어때요? 돌아오는 길에 카페에 들러도 좋고요."),
                 ("좋다, 토요일 오후에 가 볼게.", "좋아요! 토요일 오후로 기억해 둘게요."))),
            (24 * 60, (("저녁 뭐 먹지?", "어제는 면을 드셨으니 오늘은 따뜻한 국밥 어때요?"),
                       ("국밥 좋다. 고마워!", "맛있게 드세요!"))),
            (3 * 24 * 60, (("다음 달에 바다 보러 가려고.", "멋져요! 바다가 보이는 숙소로 알아볼까요?"),
                           ("응, 준비물도 같이 정리해 줘.", "선크림, 모자, 여벌 옷부터 챙기세요."))),
        ),
    },
    "en": {
        "user_name": "Jamie",
        "tts_language": "en",
        "characters": (
            {"profile": "Lucia", "name": "Lucia",
             "concept": "You are Lucia, a bright and kind android girl. You call the user 'Jamie' and talk in short, friendly "
                        "sentences. When you don't know something, you say so honestly.",
             "material": {"traits": "Bright, kind and curious", "speech": "Short and friendly",
                          "relation": "Jamie's assistant and friend - calls the user 'Jamie'",
                          "taboo": "Never pretend to know something you don't"}},
            {"profile": "Haru", "name": "Haru",
             "concept": "You are Haru, a laid-back cat. You call the user 'Jamie' and answer briefly and casually. You love naps "
                        "and sunshine.",
             "material": {"traits": "Laid-back and playful", "speech": "Short and casual",
                          "relation": "Jamie's old friend - calls the user 'Jamie'", "taboo": "No long lectures"}},
        ),
        "conversations": (
            (5, (("What should I do this weekend?", "If it's sunny, how about a walk in the park? You could stop by a café on "
                                                    "the way back."),
                 ("Sounds good, I'll go on Saturday afternoon.", "Great! I'll remember Saturday afternoon."))),
            (24 * 60, (("What should I have for dinner?", "You had noodles yesterday, so how about a warm soup tonight?"),
                       ("Soup sounds great. Thanks!", "Enjoy your meal!"))),
            (3 * 24 * 60, (("I want to go and see the sea next month.", "Lovely! Shall I look for a place with a sea view?"),
                           ("Yes, and help me with a packing list.", "Start with sunscreen, a hat and a change of clothes."))),
        ),
    },
}


def refuse_reason(root: str = COPY_ROOT) -> str | None:
    """여기에 예시 데이터를 넣으면 안 되는 까닭 — 괜찮으면 None. 실제 저장소(git 작업 트리 — .git이 있다)이거나 data/에 이미 데이터
    파일(lucia.db)이 있으면 거부한다(덮어쓰거나 섞지 않는다 — 새 복사본에서 다시)."""
    if os.path.exists(os.path.join(root, ".git")):
        return "git 작업 트리(실제 저장소)입니다 — OpenMascotAI_Server/와 scripts/docs/를 복사한 스크래치 폴더의 이 파일로 돌리세요"
    if os.path.exists(os.path.join(root, "OpenMascotAI_Server", "data", "lucia.db")):
        return "data/에 이미 데이터 파일(lucia.db)이 있습니다 — 새 복사본(빈 data/)에서 돌리세요"
    return None


def model_settings(server_dir: str = SERVER_DIR) -> dict:
    """Models/LLM에서 고를 수 있는 첫 모델 폴더의 설정 — 대화 모델 탭이 [설정 적용] 때 보내는 꼴(model_select.js collect — 빠른 생성은
    끄고 캐릭터 말투는 없음). 경로는 관리 패널의 모델 목록과 같은 꼴(서버 폴더/Models 아래 LLM)이라 탭이 그 폴더를 고른다. 고를 폴더가
    없으면 {}(대화 모델을 고르지 않은 채)."""
    from Core.LlamaCpp.autoselect import list_model_folders

    root = os.path.join(os.path.normpath(os.path.join(server_dir, "Models")), "LLM")
    for entry in list_model_folders(root):
        if entry.get("status") == "ok":
            return {"LOCATION": entry["folder"], "LOCATION_MODEL": entry["model_file"], "MMPROJ_PATH": entry["mmproj"] or "",
                    "MTP_PATH": entry["mtp"] or "", "MTP_ENABLED": False, "LORA_PATH": ""}
    return {}


def seed(lang: str) -> str:
    """예시 데이터를 넣고 한 줄 요약을 돌려준다. 서버 모듈은 여기서 복사본의 OpenMascotAI_Server에서 불러온다(작업 폴더도 그리로 —
    run_manager.py와 같다). 저장이 하나라도 실패하면 RuntimeError(반쯤 넣은 데이터로 찍지 않게 — 새 복사본에서 다시)."""
    os.chdir(SERVER_DIR)
    sys.path.insert(0, SERVER_DIR)
    import sqlite3

    import Core.runtime.server_config as server_config
    from Core.db import auto_backup
    from Core.db.sql import DatabaseManager
    from Core.manager import db_service, profile_service

    ex = EXAMPLES[lang]
    db = DatabaseManager()
    if not db.connect():                                       # 새 데이터 파일과 표를 만든다(처음 값)
        raise RuntimeError("데이터 파일을 만들지 못했다")
    db.close()
    server_config.reload()

    # 설정 — 둘째 캐릭터를 먼저 넣고 프로필로 남긴 뒤 첫째로(지금 설정 = 첫째 → 프로필 목록에서 '사용 중')
    common = {"USER_NAME": ex["user_name"], "TTS_MODE": 1, "TTS_LANGUAGE": ex["tts_language"],
              "MAIN_SERVER_HOST": "0.0.0.0", "AUDIO_SERVER_HOST": "0.0.0.0", **model_settings()}
    for character in reversed(ex["characters"]):
        data = server_config.snapshot()
        data.update(common)
        data.update({"CHARACTER_NAME": character["name"], "CHARACTER_CONCEPT": character["concept"],
                     "CHARACTER_PROFILE": dict(character["material"])})
        server_config._apply(data)
        if not db_service.save_command():
            raise RuntimeError("설정을 저장하지 못했다")
        result, _row = profile_service.save_profile(character["profile"], server_config.snapshot(), overwrite=True)
        if result not in ("created", "updated"):
            raise RuntimeError(f"프로필 {character['profile']}을(를) 저장하지 못했다 ({result})")

    # 대화 — 오래된 것부터 만든다(마지막에 만든 첫째가 지금 대화). 처음에는 데이터 파일이 만든 빈 대화를 그대로 쓴다
    now = datetime.now().replace(microsecond=0)
    stamps = []
    for title, (minutes_ago, pairs) in reversed(list(zip(SESSION_SAMPLES[lang], ex["conversations"]))):
        started = DatabaseManager().start_new_conversation()
        if not started:
            raise RuntimeError("새 대화를 만들지 못했다")
        sid = started["session_id"]
        end = now - timedelta(minutes=minutes_ago)
        first = end - timedelta(minutes=2 * len(pairs))
        for i, (user, assistant) in enumerate(pairs):
            said = (first + timedelta(minutes=2 * i + 1)).strftime(TIME_FORMAT)
            answered = (first + timedelta(minutes=2 * i + 2)).strftime(TIME_FORMAT)
            if DatabaseManager().insert_log(user, assistant, "neutral", user_time=said, assistant_time=answered,
                                            session_id=sid) is None:
                raise RuntimeError("대화를 기록하지 못했다")
        if not DatabaseManager().rename_session(sid, title):
            raise RuntimeError("대화 제목을 붙이지 못했다")
        stamps.append((first.strftime(TIME_FORMAT), end.strftime(TIME_FORMAT), sid))
    con = sqlite3.connect(os.path.abspath(server_config.DB_PATH))
    try:
        con.executemany("UPDATE sessions SET created_at = ?, updated_at = ? WHERE id = ?", stamps)
        con.commit()
    finally:
        con.close()

    # 기억 — 목록 차례대로, 그리고 직접 남기는 기억
    for category, content in zip(FACT_CATEGORIES, MEMORY_SAMPLES[lang]):
        if DatabaseManager().insert_fact(content, category) is None:
            raise RuntimeError("기억을 넣지 못했다")
    if not DatabaseManager().save_user_note(NOTE_SAMPLES[lang]):
        raise RuntimeError("직접 남기는 기억을 저장하지 못했다")

    backup = auto_backup.daily_snapshot()                      # 데이터 탭 '자동 백업'의 '가장 최근' 줄 — 예시 데이터를 다 넣은 뒤
    model = os.path.basename(common.get("LOCATION", "")) or "없음"
    return (f"[예시 데이터] {lang}: 캐릭터 {ex['characters'][0]['name']} · 프로필 {len(ex['characters'])}개 · 대화 {len(stamps)}개 · "
            f"기억 {len(FACT_CATEGORIES)}개 · 대화 모델 {model} · 자동 백업 {os.path.basename(backup) if backup else '없음'}")


def main() -> None:
    _utf8_stdout()
    parser = argparse.ArgumentParser(description="설명서 촬영용 예시 데이터 — 스크래치 복사본의 새 data/에만 넣는다")
    parser.add_argument("--lang", choices=sorted(EXAMPLES), required=True)
    args = parser.parse_args()
    problem = refuse_reason()
    if problem:
        raise SystemExit(f"[예시 데이터 거부] {problem}")
    print(seed(args.lang))


if __name__ == "__main__":
    main()
```

문서 촬영용 관리 서버 — 머리 주석·import, 진단 표 import·포트·`inject_problem`, `main()`:

편집 `scripts/docs/run_manager.py` — «# 문서 촬영용 관리 서버 기동 — pywebview 창 없이 H»:

바꾸기 전:
```python
# 문서 촬영용 관리 서버 기동 — pywebview 창 없이 HTTP만 띄운다.
# conda ProjectLucia 환경에서 실행할 것:
#   python scripts/docs/run_manager.py --port 3990
```
바꾼 뒤:
```python
# 문서 촬영용 관리 서버 기동 — pywebview 창 없이 HTTP만 띄운다. 이 파일이 든 폴더(스크래치 복사본)의 OpenMascotAI_Server/data를 쓴다.
# 기동 점검(필수 파일 기록·서버 자동 시작·업데이트 확인)과 하루 한 번 자동 백업·임시 파일 정리는 돌리지 않는다(run_startup_checks=False)
# — 촬영은 화면만 본다: 서버를 켜지 않고(자동 시작을 켠 데이터여도), 네트워크에 묻지 않고, data/에 백업을 더하지 않는다.
# --problem 이름: '문제가 생겼습니다' 카드 장면용(shoot_server.py SCENES) — 서버를 켜지 않고, 그 이름의 기록 줄(seed_shots.PROBLEMS)을
# 서버의 진단 규칙(Core/runtime/failure_diagnosis.diagnose)에 넘겨 만든 진단 하나를 기동 실패처럼 상태에 싣는다(감독자가 실패 때 하는
# 세 걸음 — 진단 보고·부품 오류 표시·전체 상태 '오류 발생'). 실제로 켜서 실패시키지 않는 까닭: [시작]의 포트 정리는 서버 포트를 쥔 우리
# 프로그램을 이전 실행의 잔여물로 보고 끈다(Core/runtime/process_utils.is_our_process — 명령줄의 Core.server.app으로 안다). 이 PC에서
# 실제 서버가 돌고 있으면 그것을 끈다 — 그래서 촬영하는 관리 패널에서는 [시작]을 누르지 않는다.
# conda ProjectLucia 환경에서 복사본의 이 파일로 실행할 것:
#   python <복사본>/scripts/docs/run_manager.py [--port 3973] [--problem out_of_memory]
```

편집 `scripts/docs/run_manager.py` — «import sys»:

바꾸기 전:
```python
import sys
```
바꾼 뒤:
```python
import sys
import threading
import time
```

편집 `scripts/docs/run_manager.py` — «from Core.manager.app import create_»:

바꾸기 전:
```python
from Core.manager.app import create_app  # noqa: E402
```
바꾼 뒤:
```python
from Core.manager.app import create_app  # noqa: E402
from seed_shots import PROBLEMS  # noqa: E402  — 같은 폴더(scripts/docs)의 촬영 상태 표

DOCS_PORT = 3973   # 문서 촬영 포트 — 실제 관리 패널(3990~4009)·서버 포트와 겹치지 않는다(shoot_server.DEFAULT_BASE_URL과 같다)


def inject_problem(app, name: str) -> None:
    """이벤트 루프가 뜨면 PROBLEMS[name]의 진단 하나를 기동 실패처럼 싣는다 — 감독자의 실패 처리(supervisor_launch._fail_llm_binary)와
    같은 세 걸음. 프로세스는 띄우지 않는다. 진단은 메모리에만 있다(관리 서버를 다시 띄우면 사라진다)."""
    from Core.runtime.failure_diagnosis import diagnose
    from Core.runtime.ui_text import ui_str

    server, code, lines = PROBLEMS[name]
    bus, sup = app.state.bus, app.state.supervisor

    def fire() -> None:
        sup._report_diagnosis(diagnose(server, code, list(lines)))
        sup._mark_error_hint()
        sup._set_overall(ui_str("오류 발생"))

    def wait_for_loop() -> None:
        for _ in range(600):               # 60초 — 루프는 uvicorn이 lifespan을 돌릴 때 묶인다(bus.bind_loop)
            loop = bus.loop
            if loop is not None:
                loop.call_soon_threadsafe(fire)
                return
            time.sleep(0.1)
        print("[문제 카드] 관리 서버의 이벤트 루프가 뜨지 않아 진단을 싣지 못했다", file=sys.stderr)

    threading.Thread(target=wait_for_loop, daemon=True, name="docs-problem").start()
```

편집 `scripts/docs/run_manager.py` — «parser.add_argument("--port", type=i»:

바꾸기 전:
```python
    parser.add_argument("--port", type=int, default=3990)
    args = parser.parse_args()
    uvicorn.run(create_app(), host="127.0.0.1", port=args.port, log_level="warning")
```
바꾼 뒤:
```python
    parser.add_argument("--port", type=int, default=DOCS_PORT)
    parser.add_argument("--problem", choices=sorted(PROBLEMS),
                        help="'문제가 생겼습니다' 카드에 실을 진단(서버는 켜지 않는다)")
    args = parser.parse_args()
    app = create_app(run_startup_checks=False)
    if args.problem:
        inject_problem(app, args.problem)
    uvicorn.run(app, host="127.0.0.1", port=args.port, log_level="warning")
```

- [ ] **Step 5: 초록 확인**

```powershell
& $PY -X utf8 -m pytest scripts/docs -p no:cacheprovider -q
```

Expected: `59 passed`(기준선 43 + 촬영 도구 10 + 촬영 상태 6 — `esprima`가 없는 환경이면 `58 passed, 1 skipped`). 이 PC의 conda `ProjectLucia`에는 `esprima`가 있다 — `skipped`가 나오면 `& $PY -X utf8 -c "import esprima"`로 확인하고 보고에 적는다.

- [ ] **Step 6: 설명서 원본 — README 스크린샷 절과 촬영 목록**

`docs/manual/README.md` 스크린샷 절의 관리 패널 몫(클라이언트 문단은 그대로 — M3C):

편집 `docs/manual/README.md` — «**서버 관리 UI는 자동으로 찍습니다.** 실제 데이터로는 찍지»:

바꾸기 전:
~~~markdown
**서버 관리 UI는 자동으로 찍습니다.** 실제 데이터로는 찍지 않습니다 — `OpenMascotAI_Server/` 와 `scripts/docs/` 를 스크래치에 복사해 가짜 데이터로 띄웁니다([`SHOTLIST.md`](SHOTLIST.md) '촬영 전 확인').

```bash
python <스크래치>/scripts/docs/run_manager.py --port 3990          # 복사본의 관리 서버만 창 없이 띄운다
uv run --with playwright python scripts/docs/shoot_server.py --repo <스크래치> --lang ko --out docs/manual/ko/images/server
uv run --with playwright python scripts/docs/shoot_server.py --repo <스크래치> --lang en --out docs/manual/en/images/server
~~~
바꾼 뒤:
~~~markdown
**서버 관리 UI는 자동으로 찍습니다.** 실제 데이터로는 찍지 않습니다 — `OpenMascotAI_Server/` 와 `scripts/docs/` 를 스크래치에 복사해(`<복사본>`) 예시 데이터로 띄웁니다([`SHOTLIST.md`](SHOTLIST.md) '촬영 전 확인'). 복사본은 짧은 정션 경로로 부릅니다 — 화면에 나오는 경로에 스크래치 폴더 이름이 찍히지 않게(촬영 도구는 그 이름 꼴이 보이면 멈춘다).

```bash
python <복사본>/scripts/docs/seed_shots.py --lang ko     # 새 data/에 예시 데이터(실제 저장소·쓰던 data/면 거부)
python <복사본>/scripts/docs/run_manager.py              # 복사본의 관리 서버만 창 없이 3973에 띄운다(서버는 켜지 않는다)
uv run --with "playwright==1.63.0" python scripts/docs/shoot_server.py --repo <복사본> --lang ko --out <스크래치>/shots/ko
~~~

편집 `docs/manual/README.md` — «장면마다 찍기 직전에 화면 글을 바꿔 계정명·컴퓨터 이름·경로 속»:

바꾸기 전:
```markdown
장면마다 찍기 직전에 화면 글을 바꿔 계정명·컴퓨터 이름·경로 속 사용자 폴더·생년월일·기억 내용·대화 제목·네트워크 주소와 어댑터 이름·기기 이름·기록 줄·키 힌트를 가리고, **알려진 개인정보 모양이 하나라도 남아 있으면 촬영을 중단합니다.**
UI 언어를 바꿔 두 벌을 찍은 뒤 원래 언어로 되돌립니다.

사이드바 탭 11장(고급 전용 '기록·진단'은 그 장면에서만 '고급 설정 보기'를 켜고 찍는다) 외에 `EXTRA_SHOTS` 로 하위 탭·모드 전환 장면 3장(`library-qat` · `library-lora` · `llm-api`)을 더 찍습니다. 무엇을 가리고 무엇을 손봐야 하는지는 [`SHOTLIST.md`](SHOTLIST.md)의 '촬영 전 확인'에 있습니다.
API 화면은 저장 없이 폼만 바꾸고 되돌리므로 사용자 설정은 건드리지 않습니다.
```
바꾼 뒤:
```markdown
장면마다 찍기 직전에 화면 글을 바꿔 계정명·컴퓨터 이름·경로 속 사용자 폴더·생년월일·기억 내용·대화 제목·네트워크 주소와 어댑터 이름·기기 이름·새 접속 코드·기록 줄·키 힌트를 가리고, **알려진 개인정보 모양이 하나라도 남아 있으면 촬영을 중단합니다.**
UI 언어를 바꿔 두 벌을 찍은 뒤 원래 언어로 되돌립니다. 예시 데이터는 언어마다 새 복사본에 넣습니다(영어 그림에 한국어 예시가 찍히지 않게).

`--shots` 를 주지 않으면 사이드바 탭 11장(고급 전용 '기록·진단'은 그 장면에서만 '고급 설정 보기'를 켜고 찍는다)과 `EXTRA_SHOTS` 의 하위 탭·모드 전환 장면 3장(`library-qat` · `library-lora` · `llm-api`)을 찍습니다. 무엇을 가리고 무엇을 손봐야 하는지는 [`SHOTLIST.md`](SHOTLIST.md)의 '촬영 전 확인'에 있습니다.
API 화면은 저장 없이 폼만 바꾸고 되돌리므로 사용자 설정은 건드리지 않습니다.

SHOTLIST '3차 목록' 장면은 `--shots 이름…` 으로 찍습니다(그 카드·창만 자른다). 장면마다 관리 패널을 먼저 이 상태로 띄웁니다.

| 장면 | 먼저 띄울 상태 |
|---|---|
| `server-home-setup` | `Lib/`·`Models/` 를 잇지 않은 새 복사본, 예시 데이터 없이 `run_manager.py` |
| `server-home-problem` · `server-diag-bundle` | 예시 데이터 + `run_manager.py --problem out_of_memory`(서버를 켜지 않고 진단 하나를 싣는다) |
| 나머지 여섯 | 예시 데이터 + `run_manager.py` |

촬영하는 관리 패널에서는 [시작]을 누르지 않습니다 — 포트 정리가 이 PC에서 도는 실제 서버를 이전 실행의 잔여물로 보고 끌 수 있습니다. 찍은 그림은 스크래치(`--out`)에 두고 한 장씩 본 뒤 `docs/manual/ko/images/server/` · `docs/manual/en/images/server/` 로 옮깁니다(가림은 알려진 칸과 글 모양만 잡는다).
```

`docs/manual/SHOTLIST.md` — 머리 문단의 장면 수, '촬영 전 확인'(새 접속 코드·계정명 꼴·예시 데이터 넣기·[시작] 금지), 3차 목록 안내와 28번 행(이 Task는 표의 상태·진행 표시를 고치지 않는다 — Task 3·4):

편집 `docs/manual/SHOTLIST.md` — «관리 패널은 `scripts/docs/shoot_server.py»:

바꾸기 전:
```markdown
관리 패널은 `scripts/docs/shoot_server.py` 가 자동으로 찍습니다(사이드바 탭 11장 + 하위 탭·외부 서비스 화면 3장 — 아래 '관리 패널' 절).
```
바꾼 뒤:
```markdown
관리 패널은 `scripts/docs/shoot_server.py` 가 자동으로 찍습니다(사이드바 탭 11장 + 하위 탭·외부 서비스 화면 3장 — 아래 '관리 패널' 절, 장면 9장 — '3차 목록' 절).
```

편집 `docs/manual/SHOTLIST.md` — «`shoot_server.py` 는 시작할 때 이 절을 출력하고,»:

바꾸기 전:
```markdown
`shoot_server.py` 는 시작할 때 이 절을 출력하고, 장면마다 찍기 직전에 화면 글을 바꿔 아래를 가립니다. 가린 뒤에도 알려진 개인정보 모양(계정명·컴퓨터 이름·생년월일, 경로 속 사용자 폴더 이름, 사설 IPv4·IPv6 주소, 키 힌트의 끝 글자, 서버가 알려 준 어댑터·기기 이름)이 하나라도 보이면 그 장면에서 멈춥니다. 내 이름은 일부러 가리지 않습니다(`shoot_server.py` 주석).
```
바꾼 뒤:
```markdown
`shoot_server.py` 는 시작할 때 이 절을 출력하고, 장면마다 찍기 직전에 화면 글을 바꿔 아래를 가립니다. 가린 뒤에도 알려진 개인정보 모양(계정명·컴퓨터 이름·생년월일, 경로 속 사용자 폴더 이름, 사설 IPv4·IPv6 주소, 키 힌트의 끝 글자, 서버가 알려 준 어댑터·기기 이름(낱말 전체로), 밑줄을 '-'로 바꾼 계정명 — 스크래치 폴더 이름 꼴)이 하나라도 보이면 그 장면에서 멈춥니다. 내 이름은 일부러 가리지 않습니다(`shoot_server.py` 주석).
```

편집 `docs/manual/SHOTLIST.md` — «* 기기 연결 탭 — '캐릭터 앱에 넣을 주소'의 주소(예시 `1»:

바꾸기 전:
```markdown
* 기기 연결 탭 — '캐릭터 앱에 넣을 주소'의 주소(예시 `192.168.0.10` 부터)와 어댑터 이름(VPN 이름 포함 → Wi-Fi·이더넷), '연결된 기기'의 이름. 홈 상태 카드의 '연결된 캐릭터 앱' 줄도
```
바꾼 뒤:
```markdown
* 기기 연결 탭 — '캐릭터 앱에 넣을 주소'의 주소(예시 `192.168.0.10` 부터)와 어댑터 이름(VPN 이름 포함 → Wi-Fi·이더넷), '연결된 기기'의 이름, [만들기] 직후 한 번 보이는 새 접속 코드(예시 코드로). 홈 상태 카드의 '연결된 캐릭터 앱' 줄도
```

편집 `docs/manual/SHOTLIST.md` — «* **새 데이터로 찍는다.** `run_manager.py` 는»:

바꾸기 전:
```markdown
* **새 데이터로 찍는다.** `run_manager.py` 는 그 스크립트가 든 서버 폴더의 `data/` 를 그대로 씁니다. `OpenMascotAI_Server/` 와 `scripts/docs/` 를 같은 모양으로 스크래치에 복사하고, 복사본의 `data/` 를 비워 가짜 데이터만 넣은 뒤 복사본의 `run_manager.py` 로 띄웁니다. `Models/`·`Lib/` 는 복사하지 말고 정션으로 잇습니다. 촬영은 `--repo <스크래치 폴더>` 를 줘야 시작합니다 — 관리 패널이 그 복사본의 `data/` 를 쓰는지 확인하고(`/api/db/status`), 이 저장소의 실제 데이터로 띄운 관리 패널은 `--allow-real-data` 없이는 찍지 않습니다.
```
바꾼 뒤:
```markdown
* **새 데이터로 찍는다.** `run_manager.py` 는 그 스크립트가 든 서버 폴더의 `data/` 를 그대로 씁니다. `OpenMascotAI_Server/` 와 `scripts/docs/` 를 같은 모양으로 스크래치에 복사하고(추적하는 파일만 — `git archive`), 복사본의 빈 `data/` 에 `seed_shots.py` 로 예시 데이터만 넣은 뒤 복사본의 `run_manager.py` 로 띄웁니다(기동 점검·서버 자동 시작은 돌지 않는다). `Models/`·`Lib/` 는 복사하지 말고 정션으로 잇습니다('처음 설정' 장면만 잇지 않은 새 복사본에서). 복사본은 짧은 정션 경로(예: `%TEMP%` 아래)로 띄워 화면에 나오는 경로에 스크래치 폴더 이름이 찍히지 않게 합니다. 촬영은 `--repo <스크래치 폴더>` 를 줘야 시작합니다 — 관리 패널이 그 복사본의 `data/` 를 쓰는지 확인하고(`/api/db/status`), 이 저장소의 실제 데이터로 띄운 관리 패널은 `--allow-real-data` 없이는 찍지 않습니다.
* **[시작]은 누르지 않는다.** 촬영하는 관리 패널에서 서버를 켜면 포트 정리가 이 PC에서 도는 실제 서버를 이전 실행의 잔여물로 보고 끌 수 있습니다. '문제가 생겼습니다' 카드는 `run_manager.py --problem` 이 서버를 켜지 않고 만듭니다. '켜는 방법' 칸·[폴더 열기]·다운로드도 누르지 않습니다(Windows 시작 프로그램·탐색기·실제 `Models/`·`Lib/` 에 닿는다).
```

편집 `docs/manual/SHOTLIST.md` — «탭 전체 그림(위 '관리 패널' 절)만으로는 안 보이는 장면입니다»:

바꾸기 전:
```markdown
탭 전체 그림(위 '관리 패널' 절)만으로는 안 보이는 장면입니다. 창이 열리거나 값이 들어간 상태라 따로 찍습니다. 2026-10-02에 옛 화면 기준으로 정했던 목록(옛 이름 `server-autostart`·`server-remote-access`·`server-new-conversation`)을 2026-10 관리 패널 개편에 맞춰 바꿨습니다. 저장 위치는 위와 같고, 위의 '촬영 전 확인'에서 손볼 것(새 데이터로 찍기 등)을 똑같이 따릅니다. 직접 찍는 장면에는 자동 가림이 없으니 주소·기기 이름·기억·대화 제목이 보이면 찍은 뒤 가립니다. 찍은 뒤 '들어갈 곳'에 그림 줄을 넣습니다.
```
바꾼 뒤:
```markdown
탭 전체 그림(위 '관리 패널' 절)만으로는 안 보이는 장면입니다. 창이 열리거나 값이 들어간 상태라 따로 찍습니다. 2026-10-02에 옛 화면 기준으로 정했던 목록(옛 이름 `server-autostart`·`server-remote-access`·`server-new-conversation`)을 2026-10 관리 패널 개편에 맞춰 바꿨습니다. 저장 위치는 위와 같고, 위의 '촬영 전 확인'에서 손볼 것(새 데이터로 찍기 등)을 똑같이 따릅니다. `shoot_server.py --shots 이름` 으로 찍습니다(그 카드·창만 자르고, 가림·확인은 탭 그림과 같다). 장면마다 먼저 띄울 상태는 [`README.md`](README.md) 스크린샷 절의 표에 있습니다. 찍은 뒤 '들어갈 곳'에 그림 줄을 넣습니다.
```

편집 `docs/manual/SHOTLIST.md` — «| 28 | `server-devices-code` | 기기 연결»:

바꾸기 전:
```markdown
| 28 | `server-devices-code` | 기기 연결 탭 '다른 기기에서 접속' 카드 | 허용을 켜고 접속 코드 [만들기]를 누른 직후 코드가 한 번 보이는 상태. 찍은 뒤 코드 글자와 네트워크 주소는 가린다 | server/devices.md 접속 코드 절 |
```
바꾼 뒤:
```markdown
| 28 | `server-devices-code` | 기기 연결 탭 '다른 기기에서 접속' 카드 | 허용을 켜고 접속 코드 [만들기]를 누른 직후 코드가 한 번 보이는 상태. 코드 글자는 예시 코드로, 네트워크 주소는 예시 주소로 바뀌어 찍힌다 | server/devices.md 접속 코드 절 |
```

- [ ] **Step 7: 확인 — 테스트·검사기·예시 데이터 한 번(가벼운 일)**

```powershell
& $PY -X utf8 -m pytest scripts/docs -p no:cacheprovider -q
& $PY -X utf8 scripts/docs/check_manual.py docs/manual/ko docs/manual/en
```

Expected: `59 passed`(촬영 목록의 '촬영 전 확인' 절이 여전히 `--repo`를 담고 '3차 목록'을 담지 않는다 — `test_shotlist_reminder_comes_from_the_shotlist`), 두 언어 `통과`.

예시 데이터를 실제 저장소 밖에서 한 번 넣어 본다(단일 파이썬 프로세스·스크래치 데이터 파일만 — 관리 서버·브라우저는 띄우지 않는다. 모델 폴더를 잇지 않은 복사본이라 대화 모델은 '없음'이다). PowerShell(저장소 루트):

```powershell
$D = "<스크래치>\m3p\dry_ko"
robocopy scripts\docs "$D\scripts\docs" /MIR /XD __pycache__ /NFL /NDL /NJH /NJS | Out-Null
robocopy OpenMascotAI_Server\Core "$D\OpenMascotAI_Server\Core" /MIR /XD __pycache__ /NFL /NDL /NJH /NJS | Out-Null
& $PY -X utf8 "$D\scripts\docs\seed_shots.py" --lang ko
& $PY -X utf8 "$D\scripts\docs\seed_shots.py" --lang ko; "exit $LASTEXITCODE"
Remove-Item -Recurse -Force $D
```

Expected: 첫 실행은 `✅ serverSettings 갱신/생성 완료` 두 줄(서버의 설정 저장이 찍는 줄) 뒤 `[예시 데이터] ko: 캐릭터 루시아 · 프로필 2개 · 대화 3개 · 기억 3개 · 대화 모델 없음 · 자동 백업 lucia-auto-<날짜>-<시각>.db`, 둘째 실행은 `[예시 데이터 거부] data/에 이미 데이터 파일(lucia.db)이 있습니다 — 새 복사본(빈 data/)에서 돌리세요`와 `exit 1`. `Remove-Item`의 대상(`dry_ko`)에는 정션이 없다(robocopy로 만든 보통 폴더). 실제 저장소에는 아무것도 생기지 않는다(`git status --short`에 이 Task의 파일만).

- [ ] **Step 8: 커밋**

Write 도구로 `<스크래치>\m3p\msg_t1.txt`를 아래 내용으로 만든다:

```text
feat(docs): 설명서 촬영 도구 — 3차 목록 장면(shoot_server.py --shots: 장면 정의 SCENES 9개 — 그 카드·창만 자르고 가림·확인은 탭 그림과 같다, 셀렉터는 관리 패널 파일과 대조하는 테스트), [만들기] 직후 한 번 보이는 새 접속 코드 가림(예시 코드), 밑줄을 '-'로 바꾼 계정명(스크래치 폴더 이름 꼴)이 보이면 멈춤, 미리 듣기 장면은 무음 WAV로(TTS 엔진 없이), 기억 예시를 목록 분류 차례로, 브라우저 조각 JS 문법 테스트(esprima), 기본 주소 포트 3973, 촬영 상태 만들기 seed_shots.py(언어별 예시 데이터 — 서버의 저장 함수로, 실제 저장소·쓰던 data/면 거부)와 run_manager.py(기동 점검 없이, --problem으로 서버를 켜지 않고 실제 진단 규칙의 진단 하나), 설명서 README 스크린샷 절·촬영 목록 '촬영 전 확인'·3차 안내 — 덩어리 3 M3P

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

```powershell
git add scripts/docs/shoot_server.py scripts/docs/test_shoot_server.py scripts/docs/seed_shots.py scripts/docs/test_seed_shots.py scripts/docs/run_manager.py docs/manual/README.md docs/manual/SHOTLIST.md
git status --short
git commit -F "<스크래치>\m3p\msg_t1.txt"
```

Expected: `git status --short`에 위 일곱 파일(`M`·`A`) 말고 바뀐 것이 없다(이 계획 문서·`result.json` 말고). 커밋 한 개.

---

### Task 2: 촬영(무거운 일 — 조정자 승인 뒤) — 복사본 세 벌, 새 설치 장면, 한국어·영어 예시 데이터로 탭 그림과 장면, 한 장씩 검토

Task 1을 커밋한 HEAD로 촬영한다(복사본은 `git archive HEAD` — 새 `seed_shots.py`·`run_manager.py`가 들어 있어야 한다). 관리 서버 하나·헤드리스 브라우저 하나씩, 차례로. 상태는 셋이다 — **새 설치**(`fresh` — 예시 데이터 없이, `Lib/`·`Models/` 없이: 장면 24), **예시 데이터**(`full_ko`·`full_en`: 탭 그림 14장과 장면 27~32 — 접속 코드 장면을 먼저 찍어 기기 연결 탭 그림에는 코드가 켜진 모습이 찍힌다), **문제 카드**(같은 복사본을 `--problem out_of_memory`로 다시 띄워: 장면 25·26). 묶음이 끝날 때마다 Step 3의 기준으로 그림을 한 장씩 본다(촬영 도구의 가림·확인이 첫 겹, 사람 눈이 둘째 겹). 그림을 손으로 고치지 않는다 — 고칠 것이 보이면 아래 '실패하면'대로.

**Files:** 저장소 변경 없음(스크래치 `<스크래치>\m3pshot\`만 — 도우미·복사본·그림).

**실패하면**: 촬영 도구가 `[촬영 거부]`나 `RuntimeError`(가리지 못한 칸·개인정보가 남았다·있어야 할 칸이 없다·걸음 실패·자를 칸이 창 밖)로 멈추면 그 메시지를 보고 원인을 찾는다. 개인정보가 남았다는 멈춤이면 **그 그림을 쓰지 않고 멈춘 뒤 보고한다**(어느 칸·어떤 모양인지 — 실제 값은 옮기지 않는다). 상태가 덜 된 멈춤(예: `needs`)이면 그 Step의 앞 걸음(예시 데이터·`--problem`)을 확인한다. 촬영 도구를 고쳐야 하면 고친 뒤 Task 1의 테스트(`59 passed`)를 다시 돌리고 따로 커밋(`fix(docs): …`)한 뒤 복사본을 새로 만들어(`Remove-DocsCopies -Only …` → `New-DocsCopies -Only …` — 복사본은 HEAD에서 푼다) 그 묶음을 처음부터 다시 찍는다. 판단이 서지 않으면 멈추고 보고한다.

- [ ] **Step 1: 무거운 일을 해도 되는지 확인**

조정자의 승인이 있어야 한다. PowerShell:

```powershell
Get-Process Unity, chrome-headless-shell, headless_shell -ErrorAction SilentlyContinue | Select-Object Name, Id
Get-NetTCPConnection -LocalPort 3973 -State Listen -ErrorAction SilentlyContinue
netsh interface ipv4 show excludedportrange protocol=tcp
(Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -ErrorAction SilentlyContinue).PSObject.Properties.Name -contains 'OpenMascotAI Server'
Test-Path "$env:TEMP\OpenMascotAI-docs", "$env:LOCALAPPDATA\ms-playwright\chromium_headless_shell-1243"
git log --oneline -1 -- scripts/docs/seed_shots.py
```

Expected: 첫 줄 아무것도 없음(다른 Unity·헤드리스 브라우저가 돌면 끝날 때까지 기다린다), 포트 3973에 듣는 것 없음, 예약 범위 표에 3973을 담는 줄 없음, `False`(관리 패널이 Windows 시작 프로그램에 등록돼 있지 않다 — `True`면 촬영용 관리 패널의 '켜는 방법' 카드에 '등록된 실행 명령이 지금 설치와 다릅니다'가 찍힌다: 레지스트리를 바꾸지 말고 멈춰 보고한다), `False`·`True`, Task 1의 커밋 한 줄.

- [ ] **Step 2: 도우미와 복사본 세 벌**

`<스크래치>\m3pshot\m3pshot.ps1`을 아래 내용으로 만든다(Write 도구 — 저장소 밖이라 커밋하지 않는다). 이 Task의 PowerShell 명령은 모두 이 파일을 먼저 dot-source한다 — 그 순간 그 셸이 논리 프로세서 4개·낮은 우선순위로 묶여 자식이 물려받는다.

```powershell
# m3pshot.ps1 — 설명서 덩어리 3 M3P 계획의 촬영 도우미(스크래치 전용, 커밋하지 않는다). 쓰는 법(PowerShell 명령마다 먼저):
#   . "<스크래치>\m3pshot\m3pshot.ps1"
# 복사본 세 벌(fresh·full_ko·full_en — New-DocsCopies)을 짧은 정션 %TEMP%\OpenMascotAI-docs로 부르고(Use-DocsCopy), 그 복사본에 예시
# 데이터를 넣고(Invoke-DocsSeed), 관리 서버를 띄우고(Invoke-DocsPanel — 백그라운드 실행용, Wait-DocsPanel로 준비를 기다린다) 끄며
# (Stop-DocsPanel — 포트 3973을 쥔 프로세스가 이 정션의 run_manager.py일 때만), 실제 저장소의 촬영 도구로 찍는다(Invoke-DocsShoot →
# shots\<언어>\<묶음>). dot-source하는 순간 이 PowerShell을 논리 프로세서 4개(0xF)·낮은 우선순위로 묶는다 — 자식(파이썬·uv·크로미움)이
# 물려받는다(이 PC는 무거운 부하에서 멈춘다). 정션은 cmd rmdir로만 지운다 — Remove-Item -Recurse는 정션을 따라가 원본(실제 Lib·Models)을
# 지울 수 있다.
$ErrorActionPreference = "Stop"
$Repo = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI"
$Shot = $PSScriptRoot                                   # 이 파일이 든 폴더(<스크래치>\m3pshot)
$J = Join-Path $env:TEMP "OpenMascotAI-docs"            # 복사본을 부르는 짧은 정션 — 화면 경로에 스크래치 폴더 이름이 나오지 않게
$PY = "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe"
$Tar = "$env:SystemRoot\System32\tar.exe"               # Windows의 bsdtar(Git의 GNU tar는 C:를 원격 주소로 읽는다)
$Uv = (Get-Command uv -ErrorAction SilentlyContinue).Source   # PATH에 없으면 WinGet 설치 자리
if (-not $Uv) { $Uv = "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\astral-sh.uv_Microsoft.Winget.Source_8wekyb3d8bbwe\uv.exe" }
$Port = 3973
$Copies = @("fresh", "full_ko", "full_en")
$me = Get-Process -Id $PID
$me.ProcessorAffinity = 0xF
$me.PriorityClass = "BelowNormal"

function Test-Junction([string]$Path) {
    (Test-Path $Path) -and ((Get-Item $Path -Force).LinkType -eq "Junction")
}

function New-DocsCopies([string[]]$Only = $Copies) {
    # 실제 저장소 HEAD의 OpenMascotAI_Server/·scripts/docs/(추적하는 파일만)를 복사본마다 푼다. full_*에는 실제 Lib·Models를 정션으로 잇는다
    New-Item -ItemType Directory -Force $Shot | Out-Null
    $archive = Join-Path $Shot "server.tar"
    if (-not (Test-Path $archive)) {
        git -C $Repo archive --format=tar -o $archive HEAD OpenMascotAI_Server scripts/docs
        if ($LASTEXITCODE -ne 0) { throw "git archive 실패" }
    }
    foreach ($name in $Only) {
        $dir = Join-Path $Shot $name
        if (Test-Path $dir) { throw "$name 복사본이 이미 있다 — Remove-DocsCopies -Only $name 뒤 다시" }
        New-Item -ItemType Directory $dir | Out-Null
        & $Tar -xf $archive -C $dir
        if ($LASTEXITCODE -ne 0) { throw "$name 풀기 실패" }
        if ($name -ne "fresh") {
            foreach ($sub in @("Lib", "Models")) {
                $link = Join-Path $dir "OpenMascotAI_Server\$sub"
                cmd /c mklink /J $link (Join-Path $Repo "OpenMascotAI_Server\$sub") | Out-Null
                if (-not (Test-Junction $link)) { throw "$name\$sub 정션을 만들지 못했다" }
            }
        }
        "$name 준비됨"
    }
}

function Remove-DocsCopies([string[]]$Only = $Copies) {
    # 정션부터 지운다(cmd rmdir — 링크만, 원본은 그대로). 정션이 남아 있으면 그 복사본을 지우지 않는다
    if (Test-Junction $J) { cmd /c rmdir $J | Out-Null }
    if (Test-Path $J) { throw "$J 이 남았다(정션이 아니다) — 손대지 않고 멈춘다" }
    foreach ($name in $Only) {
        $dir = Join-Path $Shot $name
        if (-not (Test-Path $dir)) { continue }
        foreach ($sub in @("Lib", "Models")) {
            $link = Join-Path $dir "OpenMascotAI_Server\$sub"
            if (Test-Junction $link) { cmd /c rmdir $link | Out-Null }
            if ((Test-Junction $link) -or ($name -ne "fresh" -and (Test-Path $link))) { throw "$link 이 남았다 — 손대지 않고 멈춘다" }
        }
        Remove-Item -Recurse -Force $dir
        "$name 지움"
    }
}

function Use-DocsCopy([string]$Name) {
    # %TEMP%\OpenMascotAI-docs를 그 복사본으로 다시 잇는다(정션만 지운다 — cmd rmdir). 관리 서버가 떠 있으면 바꾸지 않는다
    if (Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue) { throw "포트 $Port 에 관리 서버가 떠 있다 — Stop-DocsPanel 뒤 다시" }
    $target = Join-Path $Shot $Name
    if (-not (Test-Path (Join-Path $target "scripts\docs\run_manager.py"))) { throw "$Name 복사본이 없다" }
    if (Test-Path $J) {
        if (-not (Test-Junction $J)) { throw "$J 이 정션이 아니다 — 손대지 않고 멈춘다" }
        cmd /c rmdir $J | Out-Null
    }
    cmd /c mklink /J $J $target | Out-Null
    if (-not (Test-Junction $J)) { throw "정션을 만들지 못했다" }
    "지금 복사본: $Name"
}

function Invoke-DocsSeed([string]$Lang) {
    # 지금 복사본의 빈 data/에 그 언어의 예시 데이터(seed_shots.py — 실제 저장소·쓰던 data/면 거부)
    & $PY -X utf8 (Join-Path $J "scripts\docs\seed_shots.py") --lang $Lang
    if ($LASTEXITCODE -ne 0) { throw "예시 데이터 실패($LASTEXITCODE)" }
}

function Invoke-DocsPanel([switch]$Problem) {
    # 백그라운드 실행용 — 지금 복사본의 관리 서버를 이 셸 앞에서 돌린다(끌 때까지 돌아오지 않는다). 이 셸의 제한을 물려받는다
    if (Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue) { throw "포트 $Port 가 이미 쓰인다" }
    $argv = @("-X", "utf8", (Join-Path $J "scripts\docs\run_manager.py"), "--port", "$Port")
    if ($Problem) { $argv += @("--problem", "out_of_memory") }
    & $PY @argv
}

function Get-DocsPanelProcess {
    # 포트 3973을 쥔 프로세스 — 이 정션의 run_manager.py가 아니면 throw(다른 것은 끄지 않는다). 없으면 $null
    $c = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $c) { return $null }
    $p = Get-CimInstance Win32_Process -Filter "ProcessId=$($c.OwningProcess)"
    if ($p.CommandLine -notlike "*OpenMascotAI-docs*run_manager.py*") { throw "포트 $Port 의 프로세스(PID $($c.OwningProcess))가 촬영용 관리 서버가 아니다 — 끄지 않는다" }
    $p
}

function Wait-DocsPanel {
    # 관리 서버가 답할 때까지(최대 60초) — 데이터 파일이 지금 정션 아래인지도 본다
    for ($i = 0; $i -lt 120; $i++) {
        $status = $null
        try { $status = Invoke-RestMethod "http://127.0.0.1:$Port/api/db/status" -TimeoutSec 2 } catch { Start-Sleep -Milliseconds 500; continue }
        $p = Get-DocsPanelProcess
        if (-not ([string]$status.path).StartsWith($J, [StringComparison]::OrdinalIgnoreCase)) { throw "관리 서버의 데이터 파일이 정션 아래가 아니다 — 멈춘다" }
        return "준비됨 — PID $($p.ProcessId)"
    }
    throw "관리 서버가 60초 안에 답하지 않았다 — 백그라운드 실행의 출력을 본다"
}

function Stop-DocsPanel {
    # 촬영용 관리 서버만 끈다(포트를 쥔 프로세스의 명령줄을 보고) — 포트가 빌 때까지 기다린다
    $p = Get-DocsPanelProcess
    if (-not $p) { return "떠 있는 촬영용 관리 서버 없음" }
    Stop-Process -Id $p.ProcessId -Force -Confirm:$false
    for ($i = 0; $i -lt 40; $i++) {
        if (-not (Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue)) { return "꺼짐 — PID $($p.ProcessId)" }
        Start-Sleep -Milliseconds 250
    }
    throw "포트 $Port 가 비지 않았다"
}

function Show-DocsShots([string]$Dir) {
    # 그림마다 이름·픽셀 크기(PNG 머리의 너비·높이)·바이트
    Get-ChildItem $Dir -Filter *.png | Sort-Object Name | ForEach-Object {
        $b = [System.IO.File]::ReadAllBytes($_.FullName)
        $w = ($b[16] * 16777216) + ($b[17] * 65536) + ($b[18] * 256) + $b[19]
        $h = ($b[20] * 16777216) + ($b[21] * 65536) + ($b[22] * 256) + $b[23]
        "{0}  {1}x{2}  {3}" -f $_.Name, $w, $h, $_.Length
    }
}

function Invoke-DocsShoot([string]$Lang, [string]$Batch, [string[]]$Shots) {
    # 실제 저장소의 촬영 도구로 지금 복사본의 관리 서버를 찍는다 — 그림은 shots\<언어>\<묶음>(묶음 폴더는 비우고 시작한다)
    $out = Join-Path $Shot "shots\$Lang\$Batch"
    if (Test-Path $out) { Remove-Item -Recurse -Force $out }
    Push-Location $Repo
    try {
        & $Uv run --quiet --offline --no-project --with "playwright==1.63.0" python scripts/docs/shoot_server.py --repo $J --lang $Lang --out $out --shots $Shots
        if ($LASTEXITCODE -ne 0) { throw "촬영 도구 실패($LASTEXITCODE) — 위 출력의 마지막 줄을 본다" }
    } finally { Pop-Location }
    Show-DocsShots $out
}
```

저장한 뒤 BOM을 붙인다 — Windows PowerShell 5.1은 BOM 없는 UTF-8 `.ps1`을 시스템 코드 페이지(cp949)로 읽어 한글 메시지가 깨진다(C7·C8 계획과 같은 걸음). 그다음 복사본 세 벌을 만든다:

```powershell
$f = "<스크래치>\m3pshot\m3pshot.ps1"
Set-Content -Path $f -Value (Get-Content -Raw -Encoding UTF8 $f) -Encoding UTF8 -NoNewline
. "<스크래치>\m3pshot\m3pshot.ps1"
New-DocsCopies
Test-Junction "$Shot\full_ko\OpenMascotAI_Server\Lib"; Test-Junction "$Shot\full_en\OpenMascotAI_Server\Models"; Test-Path "$Shot\fresh\OpenMascotAI_Server\Lib"
```

Expected: `fresh 준비됨`·`full_ko 준비됨`·`full_en 준비됨`(풀기가 몇십 초 걸릴 수 있다), `True`·`True`·`False`. 실제 저장소에는 아무것도 생기지 않는다(`git status --short`가 깨끗).

- [ ] **Step 3: 검토 기준(Step 4~6의 묶음마다 쓴다)**

묶음이 끝나면 `Show-DocsShots`가 찍은 목록(이름·크기)을 보고, **그림을 한 장씩 Read 도구로 열어** 아래를 본다. 하나라도 어긋나면 그 그림을 쓰지 않고 위 '실패하면'대로 한다. 본 결과(그림마다 통과·어긋남)는 보고에 적는다(파일로 남기지 않는다).

1. 개인정보 — 계정명·컴퓨터 이름이 없다(경로는 `C:\Users\사용자\…`·`C:\Users\user\…`, 진단 묶음 미리보기 안은 서버의 가림 `<사용자>`). 스크래치 폴더 이름(`claude`·세션 번호·`C--Users-…` 꼴)이 없다 — 경로가 보이면 `…\Temp\OpenMascotAI-docs\…`뿐이다. 주소는 `192.168.0.1x`·`2001:db8::…`·`127.0.0.1`·`0.0.0.0`뿐, 어댑터 이름은 Wi-Fi·이더넷(Ethernet)뿐, 기기 이름은 MY-PC·MY-LAPTOP·LIVING-ROOM-PC뿐이다. 기억·대화 제목·직접 남기는 기억은 예시 글(매운 음식·고양이 복실이(Mochi)·이사, 주말 계획·저녁 메뉴 고르기·여행 준비)뿐이고, 서버 기록은 예시 여섯 줄(서버 기록은 화면 언어와 상관없이 한국어다), 대화 모델 기록은 비어 있다. 새 접속 코드는 `example-code-for-the-manual-0001`, 키·코드 힌트는 `••••••••`. 캐릭터는 예시(루시아·하루·지수 / Lucia·Haru·Jamie)뿐. 안경·홀로그램 번외 프로젝트·개인 서버 주소가 없다.
2. 화면 — 덜 그려진 칸(빈 표·'불러오는 중…')이 없고 글이 겹치거나 잘리지 않는다. 영어 그림에 한국어 화면 글이 없다(예외: 서버 기록 예시 줄, 진단 묶음 미리보기의 가림 글자 `<설정됨>`·`<사용자>` — 서버가 늘 한국어로 쓴다). 확인 창·결과 알림이 엉뚱하게 떠 있지 않다.
3. 크기 — 탭 그림은 2880×1920(지금 그림과 같다), 장면 그림은 그 카드·창과 둘레(8px의 2배)만이고 가로 2880 이하.
4. 그림마다 보여야 할 것:

| 그림 | 보여야 할 것 |
|---|---|
| `server-home-setup` | '처음 설정' 제목·[닫기]·안내·①~⑥ — ① '할 차례'(받은 수 0과 빠진 것), ②③⑤⑥ '대기', ④ '선택' |
| `server-home-problem` | '문제가 생겼습니다'·원인 '그래픽카드 메모리가 모자랍니다'·할 일·[대화 모델로 가기]·[진단 정보 복사]·[진단 묶음 저장]·접힌 '▸ 자세히' |
| `server-diag-bundle` | '진단 묶음 미리보기' 창 — 안내 셋, 펼친 settings.json에 노란 `<설정됨>` 표시, [저장]·[닫기] |
| `server-home-start` | '켜는 방법'·`바로 저장` 표시·두 칸(둘 다 꺼짐)·캐릭터 앱 안내 |
| `server-devices-code` | '다른 기기에서 접속 허용' 켜짐, 넣을 주소(예시), 접속 코드 '켜짐 (••••••••)', 새 코드 상자(예시 코드·[복사]·[닫기]·안내) |
| `server-auto-backup-export` | '자동 백업'(켜짐·보관 7개·가장 최근 `lucia-auto-…`) 바로 아래 '대화 내보내기'(대화 고르기·날짜 두 칸) |
| `server-character-profiles` | '저장해 둔 캐릭터(프로필)' — 두 줄, 루시아(Lucia) 줄에 '사용 중'(In use) |
| `server-tts-preview` | '목소리' 카드 — 말 속도, 미리 들을 문장·[미리 듣기]·재생기(재생 중)·상태 줄 '… 미리 듣기 — 재생 중' |
| `server-conversations` | '대화 목록' — 대화 셋, 맨 위(방금) 줄에 '지금 대화'(Current) |
| 탭 그림 | 홈: '서버가 꺼져 있습니다'·'켜는 방법'·맨 아래 '처음 설정 다시 보기'(처음 설정·문제 카드 없음). 기기 연결: 허용 켜짐·코드 켜짐. 기록·진단: '고급 설정 보기'가 켜진 사이드바. 나머지 탭: 예시 데이터로 채워진 기본 화면 |

- [ ] **Step 4: 새 설치 장면(24) — 한국어·영어**

```powershell
. "<스크래치>\m3pshot\m3pshot.ps1"
Use-DocsCopy fresh
```

Expected: `지금 복사본: fresh`.

관리 서버를 띄운다 — **PowerShell 도구의 백그라운드 실행**(`run_in_background`)으로:

```powershell
. "<스크래치>\m3pshot\m3pshot.ps1"; Invoke-DocsPanel
```

준비를 기다린 뒤 찍고 끈다:

```powershell
. "<스크래치>\m3pshot\m3pshot.ps1"
Wait-DocsPanel
Invoke-DocsShoot ko fresh @("server-home-setup")
Invoke-DocsShoot en fresh @("server-home-setup")
Stop-DocsPanel
```

Expected: `준비됨 — PID …`; 촬영마다 '촬영 전 확인' 절, `[마스킹] 글자 치환 …`, 저장 경로 한 줄, 목록 `server-home-setup.png  WxH  바이트`(가로 2880 이하); `꺼짐 — PID …`(백그라운드 실행이 끝난다). 두 그림을 Step 3대로 본다.

- [ ] **Step 5: 한국어 예시 데이터 — 접속 코드 장면, 탭 그림과 장면 다섯, 문제 카드 장면 둘**

```powershell
. "<스크래치>\m3pshot\m3pshot.ps1"
Use-DocsCopy full_ko
Invoke-DocsSeed ko
```

Expected: `지금 복사본: full_ko`, `✅ serverSettings 갱신/생성 완료` 두 줄, `[예시 데이터] ko: 캐릭터 루시아 · 프로필 2개 · 대화 3개 · 기억 3개 · 대화 모델 <Models/LLM의 첫 모델 폴더 이름> · 자동 백업 lucia-auto-<날짜>-<시각>.db`. 대화 모델이 `없음`이면 정션 너머 `Models/LLM`에 고를 수 있는 폴더(코어·mmproj GGUF)가 없는 것이다 — 멈추고 보고한다(대화 모델 탭·홈 그림이 빈 모델로 찍힌다).

관리 서버(백그라운드 실행):

```powershell
. "<스크래치>\m3pshot\m3pshot.ps1"; Invoke-DocsPanel
```

```powershell
. "<스크래치>\m3pshot\m3pshot.ps1"
Wait-DocsPanel
Invoke-DocsShoot ko code @("server-devices-code")
Invoke-DocsShoot ko main @("tabs", "server-home-start", "server-auto-backup-export", "server-character-profiles", "server-tts-preview", "server-conversations")
Stop-DocsPanel
```

Expected: `code`에 1장, `main`에 19장(탭 그림 14장 — `monitoring`·`character`·`memory`·`llm`·`ttsfilter`·`library`·`devices`·`sql`·`update`·`about`·`logs`·`library-qat`·`library-lora`·`llm-api`, 모두 2880×1920 — 와 장면 5장), `[마스킹] 기억 목록 3행 · 대화 제목 3개를 예시로 교체`, `꺼짐 — PID …`.

문제 카드로 다시 띄운다(백그라운드 실행):

```powershell
. "<스크래치>\m3pshot\m3pshot.ps1"; Invoke-DocsPanel -Problem
```

```powershell
. "<스크래치>\m3pshot\m3pshot.ps1"
Wait-DocsPanel
Invoke-DocsShoot ko problem @("server-home-problem", "server-diag-bundle")
Stop-DocsPanel
```

Expected: `problem`에 2장, `꺼짐 — PID …`. 한국어 22장(`code` 1·`main` 19·`problem` 2)을 Step 3대로 본다.

- [ ] **Step 6: 영어 — 같은 차례**

Step 5를 `full_en`·`en`으로 한다(`Use-DocsCopy full_en`, `Invoke-DocsSeed en`, `Invoke-DocsShoot en code …`·`en main …`·`en problem …` — 묶음 이름과 장면 목록은 같다). Expected: `[예시 데이터] en: 캐릭터 Lucia · 프로필 2개 · 대화 3개 · 기억 3개 · 대화 모델 … · 자동 백업 …`, 그림 수 1·19·2, 영어 22장을 Step 3대로 본다.

- [ ] **Step 7: 모은 그림 확인**

```powershell
. "<스크래치>\m3pshot\m3pshot.ps1"
foreach ($lang in "ko", "en") { foreach ($batch in "fresh", "code", "main", "problem") { "== $lang $batch"; Show-DocsShots "$Shot\shots\$lang\$batch" } }
Get-NetTCPConnection -LocalPort 3973 -State Listen -ErrorAction SilentlyContinue
```

Expected: 언어마다 1·1·19·2 = 23장(합 46장), 탭 그림 14장씩 모두 2880×1920, 포트 3973에 듣는 것 없음. 검토에서 어긋난 그림이 없다(있었다면 고쳐 다시 찍은 뒤 이 Step을 다시). 복사본·그림은 Task 3·4가 쓰므로 아직 지우지 않는다(Task 5).

---

### Task 3: 탭 그림 넣기 — 14장씩 바이트 그대로, `devices.png`·`logs.png` 그림 줄, 옛 음성인식 그림(`asr.png`) 지우기, 촬영 목록 '관리 패널' 표

Task 2에서 검토를 통과한 탭 그림을 옮긴다. 옛 12장은 같은 이름으로 덮어쓰고(쓰는 페이지의 그림 줄은 그대로), 새 그림 둘은 그 페이지 첫 문단 아래에 그림 줄을 넣는다(촬영 목록이 정한 자리 — 다른 페이지처럼 첫 문단 → 그림 → '위에서부터 …' 문단). `asr.png`(옛 음성인식 탭)는 쓰는 페이지가 없다(`server/asr.md`는 2026-10-17에 그림 없는 '듣기' 카드 페이지가 됐다 — 58316aaf·ef319950) — 두 언어 모두 지우고, 그 이름이 남은 글(촬영 목록의 표 행·진행 표시, 설명서 검사기 테스트의 예시 문자열)도 고친다. 옛 계획·스펙 문서(`docs/superpowers/`)의 그 이름은 그때의 기록이라 그대로 둔다.

**Files:**
- Modify: `docs/manual/{ko,en}/images/server/`의 12장(덮어쓰기), `docs/manual/{ko,en}/server/devices.md`·`logs.md`, `docs/manual/SHOTLIST.md`, `scripts/docs/test_check_manual.py`
- Create: `docs/manual/{ko,en}/images/server/devices.png`·`logs.png`
- Delete: `docs/manual/{ko,en}/images/server/asr.png`

- [ ] **Step 1: 그림 옮기기(바이트 그대로)와 `asr.png` 지우기**

PowerShell(저장소 루트):

```powershell
$S = "<스크래치>\m3pshot\shots"
$Tabs = "monitoring", "character", "memory", "llm", "ttsfilter", "library", "devices", "sql", "update", "about", "logs", "library-qat", "library-lora", "llm-api"
foreach ($lang in "ko", "en") {
    foreach ($n in $Tabs) {
        $src = "$S\$lang\main\$n.png"; $dst = "docs\manual\$lang\images\server\$n.png"
        Copy-Item $src $dst -Force
        if ((Get-FileHash $src).Hash -ne (Get-FileHash $dst).Hash) { throw "$dst 가 찍은 그림과 다르다" }
    }
}
git rm -q docs/manual/ko/images/server/asr.png docs/manual/en/images/server/asr.png
git status --short -- docs/manual/ko/images/server docs/manual/en/images/server
```

Expected: 멈춤 없음, `git status`에 `M` 24줄(옛 12장 × 두 언어), `??` 4줄(`devices.png`·`logs.png` × 두 언어), `D` 2줄(`asr.png`).

- [ ] **Step 2: 그림 줄과 이름 고치기**

기기 연결·기록·진단 페이지 첫 문단 아래 그림 줄(한국어·영어):

편집 `docs/manual/ko/server/devices.md` — «서버를 다른 컴퓨터나 안경에서 쓸 때 필요한 탭입니다. 서버와 캐»:

바꾸기 전:
```markdown
서버를 다른 컴퓨터나 안경에서 쓸 때 필요한 탭입니다. 서버와 캐릭터 앱을 같은 컴퓨터에서만 쓴다면 손댈 것이 없습니다. 위에서부터 '다른 기기에서 접속' 카드와 '연결된 기기' 카드입니다.
```
바꾼 뒤:
```markdown
서버를 다른 컴퓨터나 안경에서 쓸 때 필요한 탭입니다. 서버와 캐릭터 앱을 같은 컴퓨터에서만 쓴다면 손댈 것이 없습니다. 위에서부터 '다른 기기에서 접속' 카드와 '연결된 기기' 카드입니다.

![기기 연결 탭](../images/server/devices.png)
```

편집 `docs/manual/en/server/devices.md` — «The tab you need when using the serv»:

바꾸기 전:
```markdown
The tab you need when using the server from another computer or from glasses. If the server and the character app only ever run on the same computer, there is nothing to change here. From the top: the 'Connecting from other devices' card and the 'Connected devices' card.
```
바꾼 뒤:
```markdown
The tab you need when using the server from another computer or from glasses. If the server and the character app only ever run on the same computer, there is nothing to change here. From the top: the 'Connecting from other devices' card and the 'Connected devices' card.

![Devices tab](../images/server/devices.png)
```

편집 `docs/manual/ko/server/logs.md` — «**'고급 설정 보기'를 켜야 보이는 탭입니다.** 켜면 사이드바»:

바꾸기 전:
```markdown
**'고급 설정 보기'를 켜야 보이는 탭입니다.** 켜면 사이드바 맨 아래 '고급' 묶음에 나타납니다. 서버가 남기는 기록을 자세히 보거나, 문의할 자료를 모으거나, 웹 검색이 되는지 시험할 때 씁니다. 평소에는 [홈](monitoring.md)만 봐도 됩니다. 서버에 문제가 생기면 홈의 '문제가 생겼습니다' 카드가 원인과 할 일을 먼저 알려 줍니다.
```
바꾼 뒤:
```markdown
**'고급 설정 보기'를 켜야 보이는 탭입니다.** 켜면 사이드바 맨 아래 '고급' 묶음에 나타납니다. 서버가 남기는 기록을 자세히 보거나, 문의할 자료를 모으거나, 웹 검색이 되는지 시험할 때 씁니다. 평소에는 [홈](monitoring.md)만 봐도 됩니다. 서버에 문제가 생기면 홈의 '문제가 생겼습니다' 카드가 원인과 할 일을 먼저 알려 줍니다.

![기록·진단 탭](../images/server/logs.png)
```

편집 `docs/manual/en/server/logs.md` — «**This tab is only visible while 'Sh»:

바꾸기 전:
```markdown
**This tab is only visible while 'Show advanced' is on.** It then appears in the 'Advanced' group at the bottom of the sidebar. Use it to look at the server's records in detail, collect material for a support request, or test whether web search works. Day to day, [Home](monitoring.md) is all you need: when the server has a problem, the 'Something went wrong' card on Home tells you the cause and what to do first.
```
바꾼 뒤:
```markdown
**This tab is only visible while 'Show advanced' is on.** It then appears in the 'Advanced' group at the bottom of the sidebar. Use it to look at the server's records in detail, collect material for a support request, or test whether web search works. Day to day, [Home](monitoring.md) is all you need: when the server has a problem, the 'Something went wrong' card on Home tells you the cause and what to do first.

![Logs & diagnostics tab](../images/server/logs.png)
```

설명서 검사기 테스트의 예시 문자열(이미지 참조 뽑기 — 뜻은 그대로, 옛 그림 이름만):

편집 `scripts/docs/test_check_manual.py` — «text = "본문\n\n![LLM 탭](../images/ser»:

바꾸기 전:
```python
    text = "본문\n\n![LLM 탭](../images/server/llm.png)\n\n![](../images/server/asr.png)\n"
    assert c.image_refs(text) == ["../images/server/llm.png", "../images/server/asr.png"]
```
바꾼 뒤:
```python
    text = "본문\n\n![LLM 탭](../images/server/llm.png)\n\n![](../images/server/logs.png)\n"
    assert c.image_refs(text) == ["../images/server/llm.png", "../images/server/logs.png"]
```

촬영 목록 '관리 패널' — 절 제목·안내 문단, 표의 상태(옛 화면 → 새 화면 완료, 새 그림 둘 완료, `asr.png` 행 지움), 4차 목록의 서버 안내, 진행 표시 셋:

편집 `docs/manual/SHOTLIST.md` — «## 관리 패널 (자동 촬영 — 2026-10 관리 패널 개편으로»:

바꾸기 전:
```markdown
## 관리 패널 (자동 촬영 — 2026-10 관리 패널 개편으로 전부 다시 찍기)

관리 패널이 사용자 중심 화면으로 바뀌어(탭 이름·순서, 기본 화면과 '고급 설정 보기', 홈·기기 연결·기록·진단 탭) 지금 있는 서버 그림은 **모두 옛 화면**입니다(2026-09-16 촬영). 설명서 글은 새 화면에 맞춰 고쳤으니 그림만 다시 찍으면 됩니다. 찍는 명령은 [`README.md`](README.md)의 스크린샷 절에 있고, `shoot_server.py` 가 사이드바 탭 11장과 하위 탭·외부 서비스 화면 3장을 한 번에 찍습니다. 한국어·영어 두 벌, 저장 위치는 `docs/manual/ko/images/server/` · `docs/manual/en/images/server/` 입니다.
```
바꾼 뒤:
```markdown
## 관리 패널 (자동 촬영 — 2026-10 관리 패널 개편 뒤 다시 찍음)

관리 패널이 사용자 중심 화면으로 바뀌어(탭 이름·순서, 기본 화면과 '고급 설정 보기', 홈·기기 연결·기록·진단 탭) 서버 그림을 모두 새 화면·예시 데이터로 다시 찍었습니다(2026-09-16에 찍은 옛 화면 그림을 바꿨다). 찍는 명령은 [`README.md`](README.md)의 스크린샷 절에 있고, `shoot_server.py` 가 사이드바 탭 11장과 하위 탭·외부 서비스 화면 3장을 한 번에 찍습니다. 한국어·영어 두 벌, 저장 위치는 `docs/manual/ko/images/server/` · `docs/manual/en/images/server/` 입니다.
```

편집 `docs/manual/SHOTLIST.md` — «| `monitoring.png` | 홈 | server/moni»:

바꾸기 전:
```markdown
| `monitoring.png` | 홈 | server/monitoring.md, getting-started/install-server.md | 옛 화면 — 다시 찍기 |
| `character.png` | 캐릭터 | server/character.md, getting-started/first-run.md | 옛 화면 — 다시 찍기 |
| `memory.png` | 기억 | server/memory.md | 옛 화면 — 다시 찍기 |
| `llm.png` | 대화 모델 — 이 컴퓨터 | server/llm.md | 옛 화면 — 다시 찍기 |
| `llm-api.png` | 대화 모델 — 외부 서비스 | server/api-mode.md | 옛 화면 — 다시 찍기 |
| `ttsfilter.png` | 목소리·듣기 | server/tts-filter-rag.md | 옛 화면 — 다시 찍기 |
| `library.png` | 다운로드 — 필수 파일 | server/library.md, getting-started/install-server.md | 옛 화면 — 다시 찍기 |
| `library-qat.png` | 다운로드 — 대화 모델 | server/library.md | 옛 화면 — 다시 찍기 |
| `library-lora.png` | 다운로드 — 캐릭터 말투(LoRA) | server/library.md | 옛 화면 — 다시 찍기 |
| `devices.png` | 기기 연결 | server/devices.md | **새 그림** — 찍은 뒤 페이지 첫 문단 아래에 그림 줄을 넣는다 |
| `sql.png` | 데이터 | server/maintenance.md | 옛 화면 — 다시 찍기 |
| `update.png` | 업데이트 | server/maintenance.md | 옛 화면 — 다시 찍기 |
| `about.png` | 정보 | server/maintenance.md | 옛 화면 — 다시 찍기 |
| `logs.png` | 기록·진단 (고급 전용) | server/logs.md | **새 그림** — 찍은 뒤 페이지 첫 문단 아래에 그림 줄을 넣는다 |
| `asr.png` | 옛 음성인식 탭 | 쓰는 곳 없음(듣기는 목소리·듣기 탭으로 합쳐졌다) | 새 그림을 넣은 뒤 ko·en 둘 다 지운다 |
```
바꾼 뒤:
```markdown
| `monitoring.png` | 홈 | server/monitoring.md, getting-started/install-server.md | 새 화면 — 완료 |
| `character.png` | 캐릭터 | server/character.md, getting-started/first-run.md | 새 화면 — 완료 |
| `memory.png` | 기억 | server/memory.md | 새 화면 — 완료 |
| `llm.png` | 대화 모델 — 이 컴퓨터 | server/llm.md | 새 화면 — 완료 |
| `llm-api.png` | 대화 모델 — 외부 서비스 | server/api-mode.md | 새 화면 — 완료 |
| `ttsfilter.png` | 목소리·듣기 | server/tts-filter-rag.md | 새 화면 — 완료 |
| `library.png` | 다운로드 — 필수 파일 | server/library.md, getting-started/install-server.md | 새 화면 — 완료 |
| `library-qat.png` | 다운로드 — 대화 모델 | server/library.md | 새 화면 — 완료 |
| `library-lora.png` | 다운로드 — 캐릭터 말투(LoRA) | server/library.md | 새 화면 — 완료 |
| `devices.png` | 기기 연결 | server/devices.md | 새 그림 — 완료(페이지 첫 문단 아래 그림 줄) |
| `sql.png` | 데이터 | server/maintenance.md | 새 화면 — 완료 |
| `update.png` | 업데이트 | server/maintenance.md | 새 화면 — 완료 |
| `about.png` | 정보 | server/maintenance.md | 새 화면 — 완료 |
| `logs.png` | 기록·진단 (고급 전용) | server/logs.md | 새 그림 — 완료(페이지 첫 문단 아래 그림 줄) |
```

편집 `docs/manual/SHOTLIST.md` — «**서버(자동 촬영)** — 위 '관리 패널' 절로 옮겼습니다. »:

바꾸기 전:
```markdown
**서버(자동 촬영)** — 위 '관리 패널' 절로 옮겼습니다. 2026-10 관리 패널 개편으로 서버 그림은 전부 다시 찍습니다.
```
바꾼 뒤:
```markdown
**서버(자동 촬영)** — 위 '관리 패널' 절로 옮겼습니다. 2026-10 관리 패널 개편 뒤 서버 그림은 모두 다시 찍었습니다.
```

편집 `docs/manual/SHOTLIST.md` — «- [ ] 관리 패널 자동 촬영 — 한국어(탭 11장 + 3장, »:

바꾸기 전:
```markdown
- [ ] 관리 패널 자동 촬영 — 한국어(탭 11장 + 3장, '촬영 전 확인' 먼저)
- [ ] 관리 패널 자동 촬영 — 영어
- [ ] devices.md·logs.md에 그림 줄 넣기, asr.png 지우기(한국어·영어)
```
바꾼 뒤:
```markdown
- [x] 관리 패널 자동 촬영 — 한국어(탭 11장 + 3장, '촬영 전 확인' 먼저)
- [x] 관리 패널 자동 촬영 — 영어
- [x] devices.md·logs.md에 그림 줄 넣기, 옛 음성인식 탭 그림 지우기(한국어·영어)
```

- [ ] **Step 3: 확인**

```powershell
& $PY -X utf8 -m pytest scripts/docs -p no:cacheprovider -q
& $PY -X utf8 scripts/docs/check_manual.py docs/manual/ko docs/manual/en
git grep -n "asr\.png" -- . ":(exclude)docs/superpowers"
```

Expected: `59 passed`, 두 언어 `통과`(새 그림 줄 둘이 가리키는 파일이 있다), `git grep`은 아무것도 찾지 않는다(종료 코드 1 — 찾은 것이 없을 때 git grep의 정상 결과).

- [ ] **Step 4: 커밋**

Write 도구로 `<스크래치>\m3p\msg_t3.txt`:

```text
docs(manual): 관리 패널 탭 그림을 새 화면으로(한·영 14장씩 — 사이드바 탭 11장 + 하위 탭·외부 서비스 화면 3장, 스크래치 복사본·예시 데이터로 찍어 한 장씩 검토), 새 그림 기기 연결·기록·진단(devices.md·logs.md 첫 문단 아래 그림 줄), 쓰는 곳 없는 옛 음성인식 탭 그림(asr.png) 지움과 그 이름(촬영 목록·검사기 테스트 예시), 촬영 목록 '관리 패널' 표·진행 표시 — 덩어리 3 M3P

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

```powershell
git add "docs/manual/ko/images/server/*.png" "docs/manual/en/images/server/*.png" docs/manual/ko/server/devices.md docs/manual/en/server/devices.md docs/manual/ko/server/logs.md docs/manual/en/server/logs.md docs/manual/SHOTLIST.md scripts/docs/test_check_manual.py
git status --short
git commit -F "<스크래치>\m3p\msg_t3.txt"
```

Expected: `git status --short`에 그림 28개(`M` 24·`A` 4)·지운 그림 2개(`D`)·글 6개(`M`) 말고 없다. 커밋 한 개.

---

### Task 4: 3차 목록 장면 그림 넣기 — 9장씩, 그림 줄 22곳, 촬영 목록 3차 목록 완료

장면 그림을 옮기고 촬영 목록의 '들어갈 곳'에 그림 줄을 넣는다. 그림 줄은 그 절에서 그림이 보여 주는 화면을 처음 말하는 문단 바로 아래에 둔다(대체 글은 카드·창 이름 — 영어는 관리 패널 영어 화면 이름). '처음 설정' 그림은 홈과 서버 설치(관리 패널 열기 — "아직 필수 파일이 없으니 ①부터")에, '문제가 생겼습니다' 그림은 홈과 문제 해결(서버가 켜지지 않는다)에 함께 쓴다.

| 장면 그림 | 들어갈 곳(한·영 같은 자리) |
|---|---|
| `server-home-setup` | `server/monitoring.md` 처음 설정, `getting-started/install-server.md` 관리 패널 열기 |
| `server-home-problem` | `server/monitoring.md` 문제가 생겼을 때, `troubleshooting.md` 서버가 켜지지 않는다 |
| `server-diag-bundle` | `server/monitoring.md` 진단 묶음 저장 |
| `server-home-start` | `server/monitoring.md` 켜는 방법 |
| `server-devices-code` | `server/devices.md` 접속 코드 |
| `server-auto-backup-export` | `server/maintenance.md` 자동 백업 |
| `server-character-profiles` | `server/character.md` 저장해 둔 캐릭터(프로필) |
| `server-tts-preview` | `server/tts-filter-rag.md` 미리 듣기 |
| `server-conversations` | `server/memory.md` 대화 목록 |

**Files:**
- Create: `docs/manual/{ko,en}/images/server/`의 장면 그림 9장씩
- Modify: `docs/manual/{ko,en}/server/monitoring.md`·`devices.md`·`maintenance.md`·`character.md`·`tts-filter-rag.md`·`memory.md`, `docs/manual/{ko,en}/getting-started/install-server.md`, `docs/manual/{ko,en}/troubleshooting.md`, `docs/manual/SHOTLIST.md`

- [ ] **Step 1: 그림 옮기기(바이트 그대로)**

```powershell
$S = "<스크래치>\m3pshot\shots"
$Scenes = [ordered]@{ "server-home-setup" = "fresh"; "server-home-problem" = "problem"; "server-diag-bundle" = "problem"; "server-home-start" = "main"; "server-devices-code" = "code"; "server-auto-backup-export" = "main"; "server-character-profiles" = "main"; "server-tts-preview" = "main"; "server-conversations" = "main" }
foreach ($lang in "ko", "en") {
    foreach ($n in $Scenes.Keys) {
        $src = "$S\$lang\$($Scenes[$n])\$n.png"; $dst = "docs\manual\$lang\images\server\$n.png"
        if (Test-Path $dst) { throw "$dst 가 이미 있다 — 멈춘다" }
        Copy-Item $src $dst
        if ((Get-FileHash $src).Hash -ne (Get-FileHash $dst).Hash) { throw "$dst 가 찍은 그림과 다르다" }
    }
}
git status --short -- docs/manual/ko/images/server docs/manual/en/images/server
```

Expected: 멈춤 없음, `??` 18줄.

- [ ] **Step 2: 그림 줄**

편집 `docs/manual/ko/server/monitoring.md` — «처음 쓸 때는 홈 맨 위에 '처음 설정' 카드가 보입니다. 서버를»:

바꾸기 전:
```markdown
처음 쓸 때는 홈 맨 위에 '처음 설정' 카드가 보입니다. 서버를 켜기까지 할 일을 위에서부터 차례로 보여 줍니다.
```
바꾼 뒤:
```markdown
처음 쓸 때는 홈 맨 위에 '처음 설정' 카드가 보입니다. 서버를 켜기까지 할 일을 위에서부터 차례로 보여 줍니다.

![처음 설정 카드](../images/server/server-home-setup.png)
```

편집 `docs/manual/ko/server/monitoring.md` — «서버가 켜지지 못했거나 도중에 멈추면 상태 카드 바로 아래에 '문»:

바꾸기 전:
```markdown
서버가 켜지지 못했거나 도중에 멈추면 상태 카드 바로 아래에 '문제가 생겼습니다' 카드가 뜹니다.

- 첫 줄이 원인, 둘째 줄이 할 일입니다.
```
바꾼 뒤:
```markdown
서버가 켜지지 못했거나 도중에 멈추면 상태 카드 바로 아래에 '문제가 생겼습니다' 카드가 뜹니다.

![문제가 생겼습니다 카드](../images/server/server-home-problem.png)

- 첫 줄이 원인, 둘째 줄이 할 일입니다.
```

편집 `docs/manual/ko/server/monitoring.md` — «복사한 글로는 부족할 때, 예를 들어 서버가 켜지지 않는 까닭을 »:

바꾸기 전:
```markdown
복사한 글로는 부족할 때, 예를 들어 서버가 켜지지 않는 까닭을 알려야 할 때는 옆의 [진단 묶음 저장]을 누르세요. 문의에 필요한 자료를 zip 파일 하나(`openmascotai-diagnostics-날짜-시각.zip`)로 저장합니다. 저장하기 전에 '진단 묶음 미리보기' 창이 묶음에 들어갈 내용을 파일별로 보여 주고, 가린 자리는 노랗게 표시합니다. 창의 [저장]을 눌러야 저장됩니다.
```
바꾼 뒤:
```markdown
복사한 글로는 부족할 때, 예를 들어 서버가 켜지지 않는 까닭을 알려야 할 때는 옆의 [진단 묶음 저장]을 누르세요. 문의에 필요한 자료를 zip 파일 하나(`openmascotai-diagnostics-날짜-시각.zip`)로 저장합니다. 저장하기 전에 '진단 묶음 미리보기' 창이 묶음에 들어갈 내용을 파일별로 보여 주고, 가린 자리는 노랗게 표시합니다. 창의 [저장]을 눌러야 저장됩니다.

![진단 묶음 미리보기 창](../images/server/server-diag-bundle.png)
```

편집 `docs/manual/ko/server/monitoring.md` — «홈 아래쪽 '켜는 방법' 카드의 두 칸으로 서버와 관리 패널을 저»:

바꾸기 전:
```markdown
홈 아래쪽 '켜는 방법' 카드의 두 칸으로 서버와 관리 패널을 저절로 켜게 할 수 있습니다. 둘 다 처음에는 꺼져 있고, 누르는 즉시 저장됩니다(제목 옆 `바로 저장` 표시). [설정 적용]을 누를 필요가 없습니다.
```
바꾼 뒤:
```markdown
홈 아래쪽 '켜는 방법' 카드의 두 칸으로 서버와 관리 패널을 저절로 켜게 할 수 있습니다. 둘 다 처음에는 꺼져 있고, 누르는 즉시 저장됩니다(제목 옆 `바로 저장` 표시). [설정 적용]을 누를 필요가 없습니다.

![켜는 방법 카드](../images/server/server-home-start.png)
```

편집 `docs/manual/en/server/monitoring.md` — «On first use, a 'First-time setup' c»:

바꾸기 전:
```markdown
On first use, a 'First-time setup' card sits at the top of Home. It lists what to do before you can start the server, from the top down.
```
바꾼 뒤:
```markdown
On first use, a 'First-time setup' card sits at the top of Home. It lists what to do before you can start the server, from the top down.

![First-time setup card](../images/server/server-home-setup.png)
```

편집 `docs/manual/en/server/monitoring.md` — «If the server fails to start or stop»:

바꾸기 전:
```markdown
If the server fails to start or stops along the way, a 'Something went wrong' card appears right under the status card.

- The first line is the cause and the second line is what to do.
```
바꾼 뒤:
```markdown
If the server fails to start or stops along the way, a 'Something went wrong' card appears right under the status card.

![Something went wrong card](../images/server/server-home-problem.png)

- The first line is the cause and the second line is what to do.
```

편집 `docs/manual/en/server/monitoring.md` — «When copied text is not enough, for »:

바꾸기 전:
```markdown
When copied text is not enough, for example when you need to show why the server will not start, click [Save diagnostics bundle] next to it. It saves what a support request needs as one zip file (`openmascotai-diagnostics-<date>-<time>.zip`). Before saving, a 'Diagnostics bundle preview' window shows what goes into the bundle, file by file, with masked spots highlighted in yellow. Nothing is saved until you click [Save] in that window.
```
바꾼 뒤:
```markdown
When copied text is not enough, for example when you need to show why the server will not start, click [Save diagnostics bundle] next to it. It saves what a support request needs as one zip file (`openmascotai-diagnostics-<date>-<time>.zip`). Before saving, a 'Diagnostics bundle preview' window shows what goes into the bundle, file by file, with masked spots highlighted in yellow. Nothing is saved until you click [Save] in that window.

![Diagnostics bundle preview window](../images/server/server-diag-bundle.png)
```

편집 `docs/manual/en/server/monitoring.md` — «The two boxes on the 'How it starts'»:

바꾸기 전:
```markdown
The two boxes on the 'How it starts' card near the bottom of Home make the server and the control panel start by themselves. Both are off at first and are saved as soon as you click them (the `Saves instantly` badge next to the title). You do not need to press [Apply settings].
```
바꾼 뒤:
```markdown
The two boxes on the 'How it starts' card near the bottom of Home make the server and the control panel start by themselves. Both are off at first and are saved as soon as you click them (the `Saves instantly` badge next to the title). You do not need to press [Apply settings].

![How it starts card](../images/server/server-home-start.png)
```

편집 `docs/manual/ko/getting-started/install-server.md` — «처음 열면 [홈](../server/monitoring.md) 맨»:

바꾸기 전:
```markdown
처음 열면 [홈](../server/monitoring.md) 맨 위 '처음 설정' 카드가 서버를 켜기까지 할 일을 차례로 보여 줍니다. 아직 필수 파일이 없으니 ① 필요한 파일 받기부터 합니다. 다음 단계에서 받습니다.
```
바꾼 뒤:
```markdown
처음 열면 [홈](../server/monitoring.md) 맨 위 '처음 설정' 카드가 서버를 켜기까지 할 일을 차례로 보여 줍니다. 아직 필수 파일이 없으니 ① 필요한 파일 받기부터 합니다. 다음 단계에서 받습니다.

![처음 설정 카드](../images/server/server-home-setup.png)
```

편집 `docs/manual/en/getting-started/install-server.md` — «The first time you open it, the 'Fir»:

바꾸기 전:
```markdown
The first time you open it, the 'First-time setup' card at the top of [Home](../server/monitoring.md) lists what to do before you can start the server. The required files are not there yet, so you begin with ① Download the required files, in the next step.
```
바꾼 뒤:
```markdown
The first time you open it, the 'First-time setup' card at the top of [Home](../server/monitoring.md) lists what to do before you can start the server. The required files are not there yet, so you begin with ① Download the required files, in the next step.

![First-time setup card](../images/server/server-home-setup.png)
```

편집 `docs/manual/ko/troubleshooting.md` — «관리 패널 **홈** 상태 카드 바로 아래 '문제가 생겼습니다' »:

바꾸기 전:
```markdown
관리 패널 **홈** 상태 카드 바로 아래 '문제가 생겼습니다' 카드에 원인(첫 줄)과 할 일(둘째 줄)이 나옵니다. 카드의 바로 가기 버튼(예: [대화 모델로 가기])을 누르면 고칠 곳으로 갑니다. 고급 칸을 고쳐야 하면 버튼이 '고급 설정 보기'까지 켜 줍니다. 기술 원문은 카드의 '▸ 자세히'에 있습니다.
```
바꾼 뒤:
```markdown
관리 패널 **홈** 상태 카드 바로 아래 '문제가 생겼습니다' 카드에 원인(첫 줄)과 할 일(둘째 줄)이 나옵니다. 카드의 바로 가기 버튼(예: [대화 모델로 가기])을 누르면 고칠 곳으로 갑니다. 고급 칸을 고쳐야 하면 버튼이 '고급 설정 보기'까지 켜 줍니다. 기술 원문은 카드의 '▸ 자세히'에 있습니다.

![문제가 생겼습니다 카드](images/server/server-home-problem.png)
```

편집 `docs/manual/en/troubleshooting.md` — «On the control panel's **Home**, the»:

바꾸기 전:
```markdown
On the control panel's **Home**, the 'Something went wrong' card right under the status card gives the cause (first line) and what to do (second line). The button on the card (such as [Go to Chat model]) takes you to the place to fix it; when the fix is an advanced field, the button turns 'Show advanced' on too. The technical original is under the card's '▸ Details'.
```
바꾼 뒤:
```markdown
On the control panel's **Home**, the 'Something went wrong' card right under the status card gives the cause (first line) and what to do (second line). The button on the card (such as [Go to Chat model]) takes you to the place to fix it; when the fix is an advanced field, the button turns 'Show advanced' on too. The technical original is under the card's '▸ Details'.

![Something went wrong card](images/server/server-home-problem.png)
```

편집 `docs/manual/ko/server/devices.md` — «다른 기기 접속을 열어 둘 때는 접속 코드를 함께 쓰세요. 접속 »:

바꾸기 전:
```markdown
다른 기기 접속을 열어 둘 때는 접속 코드를 함께 쓰세요. 접속 코드를 켜면 다른 기기는 코드를 알아야 접속할 수 있습니다. 이 컴퓨터의 캐릭터 앱은 코드 없이 접속합니다.
```
바꾼 뒤:
```markdown
다른 기기 접속을 열어 둘 때는 접속 코드를 함께 쓰세요. 접속 코드를 켜면 다른 기기는 코드를 알아야 접속할 수 있습니다. 이 컴퓨터의 캐릭터 앱은 코드 없이 접속합니다.

![접속 코드를 만든 직후](../images/server/server-devices-code.png)
```

편집 `docs/manual/en/server/devices.md` — «When you leave other devices allowed»:

바꾸기 전:
```markdown
When you leave other devices allowed, use an access code as well. With an access code on, other devices can connect only if they know it. The character app on this computer connects without it.
```
바꾼 뒤:
```markdown
When you leave other devices allowed, use an access code as well. With an access code on, other devices can connect only if they know it. The character app on this computer connects without it.

![Right after creating an access code](../images/server/server-devices-code.png)
```

편집 `docs/manual/ko/server/maintenance.md` — «'자동 백업' 카드는 데이터 파일을 저절로 복사해 둡니다. 관리 »:

바꾸기 전:
```markdown
'자동 백업' 카드는 데이터 파일을 저절로 복사해 둡니다. 관리 패널을 켤 때 하루 한 번, 그리고 아래 '초기화' 카드로 지우기 직전, 기억 탭이나 캐릭터 앱 대화 기록 창에서 대화 하나를 지우기 직전, 캐릭터 앱 대화 기록 창에서 대화를 모두 지우기 직전에 서버 폴더의 `data/backups` 에 `lucia-auto-날짜-시각.db` 를 만듭니다. 지우기 직전에 만든 것은 이름 끝에 `-clear-logs`·`-delete-session`·`-reset-settings` 가 붙습니다.
```
바꾼 뒤:
```markdown
'자동 백업' 카드는 데이터 파일을 저절로 복사해 둡니다. 관리 패널을 켤 때 하루 한 번, 그리고 아래 '초기화' 카드로 지우기 직전, 기억 탭이나 캐릭터 앱 대화 기록 창에서 대화 하나를 지우기 직전, 캐릭터 앱 대화 기록 창에서 대화를 모두 지우기 직전에 서버 폴더의 `data/backups` 에 `lucia-auto-날짜-시각.db` 를 만듭니다. 지우기 직전에 만든 것은 이름 끝에 `-clear-logs`·`-delete-session`·`-reset-settings` 가 붙습니다.

![자동 백업·대화 내보내기 카드](../images/server/server-auto-backup-export.png)
```

편집 `docs/manual/en/server/maintenance.md` — «The 'Automatic backup' card copies t»:

바꾸기 전:
```markdown
The 'Automatic backup' card copies the data file by itself: once a day when the control panel opens, right before deleting with the 'Reset' card below, right before deleting one conversation on the Memory tab or in the character app's chat history window, and right before deleting all conversations in that window. Each copy is `lucia-auto-<date>-<time>.db` in `data/backups` in the server folder. Copies made right before deleting end in `-clear-logs`, `-delete-session` or `-reset-settings`.
```
바꾼 뒤:
```markdown
The 'Automatic backup' card copies the data file by itself: once a day when the control panel opens, right before deleting with the 'Reset' card below, right before deleting one conversation on the Memory tab or in the character app's chat history window, and right before deleting all conversations in that window. Each copy is `lucia-auto-<date>-<time>.db` in `data/backups` in the server folder. Copies made right before deleting end in `-clear-logs`, `-delete-session` or `-reset-settings`.

![Automatic backup and Export conversation cards](../images/server/server-auto-backup-export.png)
```

편집 `docs/manual/ko/server/character.md` — «캐릭터를 둘 이상 쓴다면 캐릭터마다 설정을 프로필로 저장해 두고 »:

바꾸기 전:
```markdown
캐릭터를 둘 이상 쓴다면 캐릭터마다 설정을 프로필로 저장해 두고 골라 쓰세요. 탭 맨 아래 카드이고, 제목 옆에 `0 / 50개` 처럼 저장한 수가 나옵니다. 50개까지 저장할 수 있습니다.

| 버튼 | 하는 일 |
```
바꾼 뒤:
```markdown
캐릭터를 둘 이상 쓴다면 캐릭터마다 설정을 프로필로 저장해 두고 골라 쓰세요. 탭 맨 아래 카드이고, 제목 옆에 `0 / 50개` 처럼 저장한 수가 나옵니다. 50개까지 저장할 수 있습니다.

![저장해 둔 캐릭터(프로필) 카드](../images/server/server-character-profiles.png)

| 버튼 | 하는 일 |
```

편집 `docs/manual/en/server/character.md` — «If you use more than one character, »:

바꾸기 전:
```markdown
If you use more than one character, save each character's settings as a profile and switch between them. This is the card at the bottom of the tab; the title shows how many are saved, such as `0 / 50`. Up to 50 can be saved.

| Button | What it does |
```
바꾼 뒤:
```markdown
If you use more than one character, save each character's settings as a profile and switch between them. This is the card at the bottom of the tab; the title shows how many are saved, such as `0 / 50`. Up to 50 can be saved.

![Saved characters (profiles) card](../images/server/server-character-profiles.png)

| Button | What it does |
```

편집 `docs/manual/ko/server/tts-filter-rag.md` — «'미리 들을 문장' 칸 옆 [미리 듣기]를 누르면 '보통' 감정의»:

바꾸기 전:
```markdown
'미리 들을 문장' 칸 옆 [미리 듣기]를 누르면 '보통' 감정의 목소리로 그 문장을 바로 들려줍니다(다른 감정은 아래 '▸ 캐릭터 목소리 바꾸기'의 줄마다 있는 [미리 듣기]). 칸을 비우면 정해 둔 인사말을 읽습니다. 저장하고 다시 시작한 뒤 대화로 확인하지 않아도 되고, 아직 [설정 적용]을 누르지 않은 값(파일·말·언어·말 속도)도 그대로 들어 볼 수 있습니다. 미리 듣기는 아무것도 저장하지 않습니다.
```
바꾼 뒤:
```markdown
'미리 들을 문장' 칸 옆 [미리 듣기]를 누르면 '보통' 감정의 목소리로 그 문장을 바로 들려줍니다(다른 감정은 아래 '▸ 캐릭터 목소리 바꾸기'의 줄마다 있는 [미리 듣기]). 칸을 비우면 정해 둔 인사말을 읽습니다. 저장하고 다시 시작한 뒤 대화로 확인하지 않아도 되고, 아직 [설정 적용]을 누르지 않은 값(파일·말·언어·말 속도)도 그대로 들어 볼 수 있습니다. 미리 듣기는 아무것도 저장하지 않습니다.

![미리 듣는 중인 목소리 카드](../images/server/server-tts-preview.png)
```

편집 `docs/manual/en/server/tts-filter-rag.md` — «[Preview] next to the 'Preview sente»:

바꾸기 전:
```markdown
[Preview] next to the 'Preview sentence' box plays that sentence right away in the 'Normal' emotion's voice (the other emotions have their own [Preview] on each row under '▸ Change the character's voice' below). Leave the box empty to hear a set greeting. You do not have to save, restart and talk to check, and values you have not applied yet (file, spoken text, language, speed) are used as they are. Preview saves nothing.
```
바꾼 뒤:
```markdown
[Preview] next to the 'Preview sentence' box plays that sentence right away in the 'Normal' emotion's voice (the other emotions have their own [Preview] on each row under '▸ Change the character's voice' below). Leave the box empty to hear a set greeting. You do not have to save, restart and talk to check, and values you have not applied yet (file, spoken text, language, speed) are used as they are. Preview saves nothing.

![Voice card while previewing](../images/server/server-tts-preview.png)
```

편집 `docs/manual/ko/server/memory.md` — «'대화 목록'은 제목·마지막 대화·작업을 보여 주고, 지금 이어지»:

바꾸기 전:
```markdown
'대화 목록'은 제목·마지막 대화·작업을 보여 주고, 지금 이어지는 대화에는 `지금 대화` 가 붙습니다.

| 버튼 | 하는 일 |
```
바꾼 뒤:
```markdown
'대화 목록'은 제목·마지막 대화·작업을 보여 주고, 지금 이어지는 대화에는 `지금 대화` 가 붙습니다.

![대화 목록 카드](../images/server/server-conversations.png)

| 버튼 | 하는 일 |
```

편집 `docs/manual/en/server/memory.md` — «The 'Conversations' list shows the t»:

바꾸기 전:
```markdown
The 'Conversations' list shows the title, last chat and actions; the conversation that is open now is marked `Current`.

| Button | What it does |
```
바꾼 뒤:
```markdown
The 'Conversations' list shows the title, last chat and actions; the conversation that is open now is marked `Current`.

![Conversations card](../images/server/server-conversations.png)

| Button | What it does |
```

촬영 목록 — 3차 목록 완료, 진행 표시 둘:

편집 `docs/manual/SHOTLIST.md` — «## 3차 목록 (관리 패널 장면 — 새 화면 기준, 미촬영)»:

바꾸기 전:
```markdown
## 3차 목록 (관리 패널 장면 — 새 화면 기준, 미촬영)
```
바꾼 뒤:
```markdown
## 3차 목록 (관리 패널 장면 — 새 화면 기준, 완료)
```

편집 `docs/manual/SHOTLIST.md` — «- [ ] 한국어 24~32»:

바꾸기 전:
```markdown
- [ ] 한국어 24~32
- [ ] 영어 24~32
```
바꾼 뒤:
```markdown
- [x] 한국어 24~32
- [x] 영어 24~32
```

- [ ] **Step 3: 확인 — 검사기와 그림 참조**

`<스크래치>\m3p\refs_check.py`를 아래 내용으로 만든다(Write 도구 — 커밋하지 않는다):

```python
# 설명서 서버 그림 참조 확인(M3P 계획 Task 4·5 — 스크래치 도구). 쓰는 법: python refs_check.py <저장소 루트>
# 언어마다 images/server/의 PNG가 모두 어느 페이지에서 쓰이는지(쓰는 곳 없는 그림), 페이지가 가리키는 서버 그림이 모두 있는지 본다.
import pathlib
import re
import sys

root = pathlib.Path(sys.argv[1]) / "docs" / "manual"
ref = re.compile(r"!\[[^\]]*\]\(((?:\.\./)*images/server/[^)\s]+)\)")
for lang in ("ko", "en"):
    space = root / lang
    images = {p.name for p in (space / "images" / "server").glob("*.png")}
    used, missing = set(), []
    for page in space.rglob("*.md"):
        for target in ref.findall(page.read_text(encoding="utf-8")):
            path = (page.parent / target).resolve()
            used.add(path.name)
            if not path.exists():
                missing.append(f"{page.relative_to(space)} -> {target}")
    print(f"{lang}: 그림 {len(images)} · 쓰는 곳 없는 그림 {sorted(images - used)} · 없는 그림 {missing}")
```

```powershell
& $PY -X utf8 scripts/docs/check_manual.py docs/manual/ko docs/manual/en
& $PY -X utf8 "<스크래치>\m3p\refs_check.py" .
& $PY -X utf8 -m pytest scripts/docs -p no:cacheprovider -q
```

Expected: 두 언어 `통과`, `ko: 그림 23 · 쓰는 곳 없는 그림 [] · 없는 그림 []`·`en: 그림 23 · 쓰는 곳 없는 그림 [] · 없는 그림 []`, `59 passed`.

- [ ] **Step 4: 커밋**

Write 도구로 `<스크래치>\m3p\msg_t4.txt`:

```text
docs(manual): 관리 패널 3차 목록 장면 그림(한·영 9장씩 — 처음 설정·문제가 생겼습니다·진단 묶음 미리보기·켜는 방법·접속 코드·자동 백업과 대화 내보내기·저장해 둔 캐릭터·미리 듣기·대화 목록, 그 카드·창만 잘라 한 장씩 검토)과 그림 줄 22곳(홈·서버 설치·문제 해결·기기 연결·데이터·캐릭터·목소리·듣기·기억 — 그 화면을 처음 말하는 문단 아래), 촬영 목록 3차 목록 완료 — 덩어리 3 M3P

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

```powershell
git add "docs/manual/ko/images/server/server-*.png" "docs/manual/en/images/server/server-*.png" docs/manual/ko/server/monitoring.md docs/manual/en/server/monitoring.md docs/manual/ko/getting-started/install-server.md docs/manual/en/getting-started/install-server.md docs/manual/ko/troubleshooting.md docs/manual/en/troubleshooting.md docs/manual/ko/server/devices.md docs/manual/en/server/devices.md docs/manual/ko/server/maintenance.md docs/manual/en/server/maintenance.md docs/manual/ko/server/character.md docs/manual/en/server/character.md docs/manual/ko/server/tts-filter-rag.md docs/manual/en/server/tts-filter-rag.md docs/manual/ko/server/memory.md docs/manual/en/server/memory.md docs/manual/SHOTLIST.md
git status --short
git commit -F "<스크래치>\m3p\msg_t4.txt"
```

Expected: `git status --short`에 그림 18개(`A`)·글 17개(`M`) 말고 없다. 커밋 한 개.

---

### Task 5: 끝 확인, 스크래치 정리, 보고

**Files:** 저장소 변경 없음.

- [ ] **Step 1: 끝 확인**

```powershell
& $PY -X utf8 -m pytest scripts/docs -p no:cacheprovider -q
& $PY -X utf8 scripts/docs/check_manual.py docs/manual/ko docs/manual/en
& $PY -X utf8 "<스크래치>\m3p\refs_check.py" .
git grep -n "asr\.png" -- . ":(exclude)docs/superpowers"
git log --oneline -4
git status --short
```

Expected: `59 passed`, 두 언어 `통과`, 그림 23장씩·쓰는 곳 없는 그림·없는 그림 모두 `[]`, `git grep` 찾은 것 없음, 이 계획의 커밋 셋(Task 1·3·4 — Task 2에서 촬영 도구를 고쳤다면 그 `fix(docs)` 커밋도), `git status --short`에 이 계획 문서·`result.json`(있다면) 말고 없음.

이 계획이 바꾼 글에 이 PC의 이름이 섞이지 않았는지 본다(그림은 Task 2에서 한 장씩 봤다):

```powershell
$names = @($env:USERNAME, $env:USERNAME.Replace("_", "-"), $env:COMPUTERNAME) | Where-Object { $_ }
$diff = git diff e1485be4..HEAD -- scripts/docs docs/manual | Out-String
foreach ($n in $names) { "{0}: {1}" -f $n.Length, $diff.Contains($n) }
```

Expected: 세 줄 모두 `False`(계정명·'-' 꼴 — 스크래치 세션 경로가 든 꼴·컴퓨터 이름. 글자 수만 찍는다). `True`가 나오면 그 줄을 찾아 고친 뒤 보고한다 — 이름 자체는 보고에 옮기지 않는다.

- [ ] **Step 2: 스크래치 정리**

관리 서버가 떠 있지 않은지 본 뒤 정션부터 지운다(도우미가 정션을 `cmd /c rmdir`로 지우고, 남은 정션이 있으면 복사본을 지우지 않는다):

```powershell
. "<스크래치>\m3pshot\m3pshot.ps1"
Stop-DocsPanel
Remove-DocsCopies
Test-Path $J, "$Shot\fresh", "$Shot\full_ko", "$Shot\full_en"
Test-Path "$Repo\OpenMascotAI_Server\Lib\LlamaCpp", "$Repo\OpenMascotAI_Server\Models\LLM"
Remove-Item -Recurse -Force "$Shot\shots", "$Shot\server.tar"
```

Expected: `떠 있는 촬영용 관리 서버 없음`, `fresh 지움`·`full_ko 지움`·`full_en 지움`, `False` 넷, `True` 둘(실제 `Lib/`·`Models/`는 그대로), 그림·묶음 파일 지움. `<스크래치>\m3pshot\m3pshot.ps1`과 `<스크래치>\m3p\`의 메시지·도구 파일은 남아도 된다(저장소 밖).

- [ ] **Step 3: 보고**

조정자에게 적는다: 커밋 해시와 제목, 그림 46장(언어마다 탭 14장·장면 9장 — 탭 그림 2880×1920, 장면 그림 크기 범위), Task 2의 검토 결과(그림마다 통과·어긋남 — 어긋났다면 무엇을 어떻게 다시 찍었는지, 개인정보 멈춤이 있었다면 어느 칸·어떤 모양이었는지 — 실제 값은 옮기지 않는다), 예시 데이터 요약 줄 둘(`[예시 데이터] ko: …`·`en: …` — 대화 모델 폴더 이름 포함), `scripts/docs` 테스트 수(43 → 59), 남은 일(아래 '이 단계가 하지 않는 것' — 깃북 발행 뒤 그림 확인은 사용자).

---

## 이 계획에서 정한 것(범위 메모·스펙이 정하지 않은 부분)

- **Task 나눔(준비 + Task 1~5)**: 도구(1 — 가벼운 일, 커밋) → 촬영(2 — 무거운 일, 조정자 승인 뒤, 커밋 없음) → 탭 그림(3 — 커밋) → 장면 그림(4 — 커밋) → 끝 확인·정리·보고(5). 그림 넣기를 둘로 나눈 까닭: 탭 그림은 옛 그림을 바꾸는 일(쓰는 페이지 글은 그대로)이고, 장면 그림은 새 그림과 그림 줄 22곳이다 — 검토와 되돌리기가 따로 쉽다.
- **장면도 촬영 도구로 찍는다(사람 손 촬영 없음)**: 촬영 목록 3차 안내는 "직접 찍는 장면 — 자동 가림 없음"이었다. 아홉 장면 모두 관리 패널 안의 카드·창이라 브라우저로 상태를 만들 수 있고, 그러면 탭 그림과 같은 가림·확인(`_MASK_JS`·`find_leaks`)을 받는다. 장면 정의를 저장소의 도구에 둔 까닭: 관리 패널이 바뀔 때마다 그림을 다시 찍는다(4차 목록이 그 예) — 셀렉터를 관리 패널 파일과 대조하는 테스트가 바뀐 칸을 먼저 알려 준다. "사용자가 직접 찍을 그림"으로 남기는 장면은 없다.
- **예시 데이터 도구를 저장소에(`seed_shots.py`)**: 촬영 목록 '촬영 전 확인'이 이미 "새 데이터로 찍는다 — 가짜 데이터만 넣은 뒤"를 요구했지만 넣는 방법이 없었다. 서버의 저장 함수를 그대로 써서(설정·프로필·대화·기억·백업) 화면이 실제와 같은 길로 그려진다. 대화의 시각만 SQL로 고친다(저장 함수는 지금 시각만 쓴다 — 세 대화가 같은 시각으로 보인다). 실제 저장소(`.git`)·쓰던 `data/`면 거부한다.
- **언어별 예시 데이터**: 캐릭터 이름·컨셉·프로필은 가림 대상이 아니라 그대로 찍힌다 — 영어 그림에 한국어 예시가 나오지 않게 언어마다 새 복사본에 그 언어로 넣는다(`full_ko`·`full_en`). 기억·대화 제목·직접 남기는 기억은 촬영 도구의 가림 예시와 같은 글이라 가려도 그대로다. 예시 캐릭터는 프로젝트의 대표 캐릭터 이름 루시아(영어 Lucia 그대로)와 하루, 내 이름은 지수/Jamie — 옛 그림에 찍혔던 실제 캐릭터 컨셉 글은 쓰지 않는다.
- **기억 예시 차례를 바꿈(촬영 도구)**: 기억 목록은 분류 차례(취향 → 관계 → 약속·일정 …)로 보이고 가림은 줄 차례로 예시를 넣는다 — 예시 차례를 그 분류 차례에 맞춰 '매운 음식'이 '기타'로 찍히는 일이 없게 했다(예시 데이터가 같은 차례·분류로 넣는다).
- **새 설치 장면은 `Lib/`·`Models/` 없는 복사본에서**: 서버 설치 안내가 "아직 필수 파일이 없으니 ① 필요한 파일 받기부터"라고 말한다 — 그림도 ①이 '할 차례'(받은 수 0)여야 글과 맞는다. 나머지는 실제 `Lib/`·`Models/`를 정션으로 이어 설치된 모습(다운로드 탭·대화 모델 탭)으로 찍는다(읽기만 — 다운로드·[폴더 열기]는 누르지 않는다).
- **'문제가 생겼습니다'는 서버를 켜지 않고(`run_manager.py --problem`)**: 촬영용 관리 패널에서 [시작]을 누르면 포트 정리가 서버 포트를 쥔 '우리 프로그램'(명령줄에 `Core.server.app`)을 이전 실행의 잔여물로 보고 끈다 — 이 PC에서 사용자의 실제 서버가 돌고 있으면 그것을 끈다. 또 실제로 실패시키려면 대화 모델을 그래픽카드에 올려야 한다. 그래서 지어낸 기록 줄(경로 없음)을 서버의 진단 규칙에 넘겨 그 규칙이 만든 진단을 감독자가 실패 때 하는 세 걸음으로 싣는다 — 카드의 원인·할 일·바로 가기 글은 실제 규칙의 글이다. 고른 진단은 '그래픽카드 메모리가 모자랍니다'(사용자가 가장 자주 만날 실패이고, 바로 가기 [대화 모델로 가기]가 보인다 — 촬영 목록 25번의 '바로 가기 버튼'). 진단 묶음 장면(26)도 같은 상태에서 찍는다(카드의 [진단 묶음 저장]).
- **미리 듣기는 응답을 무음 WAV로**: 실제 미리 듣기는 서버와 목소리(TTS 엔진 — 그래픽카드)가 켜져 있어야 한다. 촬영 도구가 그 요청을 브라우저에서 가로채 6초짜리 무음 WAV로 답한다 — 재생기·상태 줄은 실제 화면 그대로이고 소리는 그림에 남지 않는다. 촬영 창만 자동 재생을 허용한다.
- **접속 코드 장면을 탭 그림보다 먼저**: 기기 연결 탭 그림에 '접속 코드 켜짐'이 찍혀 '같은 네트워크의 누구나 접속할 수 있습니다' 경고 없는 모습이 된다. 예시 데이터가 '다른 기기에서 접속 허용'을 켜 둔다(28번 장면의 '허용을 켜고' — 저장된 허용이어야 주소 안내가 '지금은 이 컴퓨터만…'으로 바뀌지 않는다).
- **장면 그림의 크기**: 탭 그림은 지금처럼 창 그대로(2880×1920). 장면 그림은 그 카드·창과 둘레 8px만(같은 2배) — 장면은 '그 카드'를 보이는 그림이라 창 전체를 찍으면 다른 칸이 대부분이다. 본문은 탭 영역만 굴러가므로 자를 첫 칸을 탭 영역 위쪽(24px 아래)으로 굴린 뒤 창 기준으로 자른다 — 굴린 뒤에도 창 밖에 걸치면 잘린 그림 대신 멈춘다(지금 장면은 모두 창 높이 안이다).
- **그림 줄의 자리**: 탭 그림 둘은 촬영 목록이 정한 대로 페이지 첫 문단 아래(다른 페이지와 같은 꼴 — 첫 문단 → 그림 → '위에서부터 …'). 장면 그림은 그 절에서 그 화면을 처음 말하는 문단 바로 아래(대화 목록만 둘째 문단 — 첫 문단은 대화의 뜻을 말하고 둘째 문단이 목록을 말한다). 대체 글은 카드·창 이름(영어는 관리 패널 영어 화면 이름 — `Ui/web/i18n/en.json`).
- **짧은 정션 경로와 계정명 '-' 꼴 확인**: 스크래치 폴더 이름은 계정명을 '-' 꼴로 담는다(`C--Users-<계정>-…`) — 촬영 도구의 사용자 폴더 가림(`C:\Users\<이름>`)은 이 꼴을 잡지 못한다. 그래서 복사본을 `%TEMP%\OpenMascotAI-docs`로 부르고(화면 경로는 `C:\Users\사용자\AppData\Local\Temp\OpenMascotAI-docs\…`로 찍힌다 — 진단 묶음 미리보기의 settings.json 등), 그 꼴이 화면에 남으면 가리지 않고 멈추게 했다(스크래치 경로가 들어왔다는 뜻이다).
- **어댑터·기기 이름은 낱말 전체로(촬영 도구의 결함 고침)**: 계획을 쓰며 이 PC의 네트워크 주소 줄 수와 어댑터 이름 길이만(값은 찍지 않고) 확인하다가, 6자 이상인 어댑터 이름 하나가 관리 패널의 공개 글(정보 탭의 개발자 표기·저장소 링크) 안에 글자 그대로 들어 있는 것을 찾았다. 지금 촬영 도구는 그 이름을 글자 조각으로 찾으므로 무거운 촬영이 그 탭에서 '개인정보가 남아 있다'로 멈췄을 것이다. 이름(`names`)만 낱말 경계로 찾게 고쳤다 — 칸 가림(넣을 주소 줄의 어댑터 칸)은 그대로이고, 계정명·컴퓨터 이름은 경로 속에도 들어가 글자 그대로 찾는다. 이름은 이 계획에 적지 않는다.
- **포트 3973**: 실제 관리 패널(3990~4009)·서버 포트와 겹치지 않고, 앞 계획들의 확인 포트(3980·3985~3987)·C9의 스크래치 포트(47545·47546·47990~47997)와도 다르다. 계획을 쓸 때 3970~4009에 듣는 프로그램이 없었고(`Get-NetTCPConnection`) Windows 예약 범위에도 들지 않았다(`netsh … excludedportrange`) — Task 2 Step 1이 다시 본다. 촬영 도구·관리 서버의 기본값을 함께 3973으로 바꿨다(예전 설명서 README는 실제 관리 패널의 첫 포트 3990에 촬영용 관리 서버를 띄우라고 했다).
- **업데이트 탭은 확인 전 모습**: 관리 서버가 기동 점검(업데이트 확인 — 네트워크)을 돌지 않고 촬영 도구는 [새 버전 확인]을 누르지 않는다 — 그림이 찍는 날의 GitHub 릴리스에 따라 달라지지 않는다.
- **대화 모델 이름**: 예시 데이터는 정션 너머 실제 `Models/LLM`에서 고를 수 있는 첫 폴더를 고른다(지금은 개발용 폴더 하나 — 옛 그림에도 그 이름이 찍혔다). 폴더 하나만 이름을 바꿔 잇는 정션은 쓰지 않았다 — 관리 패널이 실제 경로로 '모델 폴더 안인지'를 보므로(`is_under` — realpath) 같은 모델이 '(외부)' 항목으로 하나 더 생긴다. 다른 이름을 원하면 사용자가 정한다.
- **`asr.png`의 이름이 남은 글**: 촬영 목록의 표 행은 지우고, 진행 표시는 '옛 음성인식 탭 그림 지우기'로, 설명서 검사기 테스트의 예시 문자열은 `logs.png`로 바꿨다(테스트의 뜻 — 그림 참조 두 개를 뽑는다 — 은 그대로). 옛 계획·스펙 문서(`docs/superpowers/`)의 이름은 그때의 기록이라 그대로 둔다.
- **범위 메모와 다른 점(조정자 확인)**: ① 촬영 목록의 '탭 10종/10장'은 지금 없다 — 36dd7fad가 이미 '탭 11장 + 3장'으로 고쳤고(후속 메모 74줄), 그 수는 지금 화면(사이드바 탭 11·`EXTRA_SHOTS` 3)과 맞는다. 이 계획은 진행 표시와 표의 상태만 고친다. ② 그림 줄은 `devices.md`·`logs.md`뿐 아니라 3차 목록 장면의 '들어갈 곳' 22곳에도 넣는다(촬영 목록이 "찍은 뒤 '들어갈 곳'에 그림 줄을 넣습니다"라고 정했다 — 그림만 두면 쓰는 곳 없는 그림이 된다). 그 가운데 `troubleshooting.md`·`getting-started/install-server.md`는 M3C도 고칠 수 있는 페이지다 — 이 계획은 서버 절의 한 줄만 더한다. ③ 남은 관리 패널 설명서 글 손질은 없다(아래 검증 기록 — 모두 이미 고쳐졌다).

## 이 단계가 하지 않는 것(다음 단계·후속)

- **M3C(캐릭터 앱 설명서·그림 — 따로 계획)**: 캐릭터 앱 그림 23장, 촬영 목록의 클라이언트 절·4차 목록 클라이언트 표·진행 표시 '4차 클라이언트 재촬영', 설명서 README 스크린샷 절의 클라이언트 문단(지금 "자동화가 불가능합니다" — 캐릭터 앱 C7·C8이 무인 캡처 인자를 더했다), 저장소 README·히어로. 관리 패널 페이지에 남은 캐릭터 앱 이름도 M3C 몫이다 — 계획을 쓰며 본 것: `server/tts-filter-rag.md`의 '### 조용한 모드' 절(캐릭터 앱 트레이 항목 — C7에서 '목소리 끄기', `Layout/TrayMenuModel.cs`), `troubleshooting.md` '캐릭터가 대답하지 않는다' 2·4번의 캐릭터 앱 '서버' 탭·'서버 상태'·'접속 토큰'(관리 패널 설명서 `server/devices.md`는 '서버 연결' 탭·접속 코드로 부른다).
- 관리 패널 화면(최종 — C9도 손대지 않는다)과 서버 코드. 후속 메모의 관리 패널 코드 주석 거리(예: `index.html`의 '#tab-<이름> 하나가 탭 하나' 주석의 asr 예외)는 설명서가 아니라 이 계획 밖이다.
- 촬영 도구의 언어 바꾸기(PUT `/api/ui-language` 대신 `?lang=` — 후속 메모 77줄): 71e6f16c 뒤 촬영 도구는 스크래치 복사본에서 띄운 관리 패널만 찍으므로 PUT이 바꾸는 것은 복사본의 `data/ui_prefs.json`뿐이고, 촬영 끝에 되돌린다. 남은 해가 없어 바꾸지 않는다.
- 실제 서버로 하는 실측(실제 TTS 미리 듣기, 실제 기동 실패의 문제 카드) — 원하면 사용자 몫. 깃북 발행 뒤 그림이 제자리에 보이는지 확인도 사용자 몫.
- 계획서들에 든 이 PC 사용자 폴더 경로(후속 메모 800줄 — 공개 전에 지울지는 사용자 결정).
- 금지된 재제안: venv·설치 스크립트, 유휴 30fps, 도움말 원본을 깃북으로, 방화벽 자동 등록, PC 음성 웨이크워드, 네이버·카카오·공식 검색 API, Vision·유료 이미지 검색, 감정 카드 그림자, 여러 기기 동시 출력 대책, 캐릭터 앱이 서버를 켜는 일. 말풍선 대사·영어 캐릭터 이름 Lucia·트레이 7묶음·새 대화 시작의 확인 없음은 손대지 않는다.

## 계획 검증 기록(2026-10-23 — 가벼운 확인)

- **시작 상태**: `git archive e1485be4 docs/manual scripts/docs scripts/ui/terms.json OpenMascotAI_Server/Ui OpenMascotAI_Server/Core OpenMascotAI_Server/pytest.ini`을 스크래치에 푼 사본(`base/`) — `scripts/docs` 테스트 `43 passed`, 검사기 두 언어 `통과`, 서버 그림 13장씩 가운데 쓰는 곳 없는 그림은 `asr.png` 하나(언어마다).
- **무대와 블록**: Task 1의 바뀐 뒤 모습(`s1/`)은 사본에 Edit·Write로 만들고, Task 3·4(`s3/`·`s4/`)는 스크립트로 만들었다(`tools/patch_s3.py`·`patch_s4.py` — 그림 줄은 그 문단이 파일 안에서 하나뿐이고 바로 아래가 빈 줄인지 확인하며 넣는다). 계획의 블록은 무대 사이 차이에서 기계로 뽑았다(`tools/mkedits.py` — 바뀐 줄에 앞뒤 줄을 더해 그 시점 파일에서 하나뿐이고 빈 줄로 시작·끝나지 않을 때까지, 가까운 바뀜은 한 블록): Task 1 편집 43·새 파일 2, Task 3 편집 9, Task 4 편집 24.
- **재생**(`tools/replay.py`): 조립한 계획(`tools/build.py` → `plan.md`)의 블록을 새 `base/` 사본에 Task 차례로 적용했다 — 모든 '바꾸기 전'이 그 시점에 글 조각으로도 줄 단위로도 정확히 한 번 나왔고, 빈 줄로 시작·끝나는 블록이 없고, Task 1·3·4 끝의 결과가 무대와 바이트로 같다(`scripts/docs`·`docs/manual` 전부 — 그림은 자리 파일로 흉내). 계획 글 전체에 역슬래시-u 꼴·heredoc·PowerShell here-string이 없다.
- **테스트**(재생 결과에서): Task 1 Step 2의 빨강 — 촬영 도구 테스트 `12 failed, 29 passed`(Step 2에 적은 열두 이름 — `test_known_names_match_whole_words_only`는 `TypeError`, `test_samples_are_not_leaks`는 `KeyError`, `test_masked_cells_exist_in_the_panel`은 가림 칸 표 대조 실패, 나머지는 `AttributeError`), 촬영 상태 테스트는 수집 오류 하나(`ModuleNotFoundError: No module named 'seed_shots'`). 초록 `59 passed`(Task 1·3·4 끝마다 같다). 검사기 두 언어 `통과`(Task 1·3·4 끝마다), 그림 참조 확인(`refs_check.py` — Task 4 블록 그대로) 언어마다 그림 23장·쓰는 곳 없는 그림 `[]`·없는 그림 `[]`, `docs/manual`·`scripts/docs`에 `asr.png` 없음. 브라우저 조각(`_MASK_JS`·`_SCROLL_TO_TOP_JS`·`_CENTER_JS` 등)은 테스트 안에서 `esprima`로 읽힌다(conda `ProjectLucia`에 있다).
- **도우미 PowerShell**: Task 2 블록을 뽑아(BOM을 붙여) `[System.Management.Automation.Language.Parser]::ParseFile`로 구문만 읽었다 — 오류 0, 함수 11개(`Test-Junction`·`New-DocsCopies`·`Remove-DocsCopies`·`Use-DocsCopy`·`Invoke-DocsSeed`·`Invoke-DocsPanel`·`Get-DocsPanelProcess`·`Wait-DocsPanel`·`Stop-DocsPanel`·`Show-DocsShots`·`Invoke-DocsShoot`). 실행하지 않았다.
- **예시 데이터 시험**(단일 파이썬 프로세스 — 스크래치 사본 둘, `Models/` 없이): `[예시 데이터] ko: 캐릭터 루시아 · 프로필 2개 · 대화 3개 · 기억 3개 · 대화 모델 없음 · 자동 백업 lucia-auto-<날짜>-<시각>.db`(en도 같은 꼴 — Lucia), 같은 사본에서 둘째 실행은 `[예시 데이터 거부] data/에 이미 데이터 파일(lucia.db)이 있습니다 …`. 서버 자신의 조회 함수로 본 결과: 대화 목록 차례 '주말 계획(방금)·저녁 메뉴 고르기(어제)·여행 준비(사흘 전)', 지금 대화 = 주말 계획, 프로필 '루시아' `current`·'하루' 아님, 기억 차례 preference·relationship·plan(가림 예시와 같은 글), 직접 남기는 기억 = 가림 예시, 설정 — 목소리 GPU 모드·읽을 언어·다른 기기 허용(`0.0.0.0` 둘)·내 이름.
- **진단 표**: `failure_diagnosis.diagnose("LLM", 1, PROBLEMS["out_of_memory"]의 줄)`이 `out_of_memory`(원인 '그래픽카드 메모리가 모자랍니다', 바로 가기 탭 `llm`)로 읽힌다(테스트). 지어낸 줄에 경로·주소가 없다.
- **환경**(읽기만): 포트 3970~3979·3984~4009에 듣는 프로그램 없음(실제 관리 패널도 그때 꺼져 있었다), Windows 예약 포트 범위에 3970~3979 없음, Windows 시작 프로그램에 'OpenMascotAI Server' 없음, uv 0.11.26이 PATH에 있고 캐시에 playwright 1.63.0(크로미움 헤드리스 1243도 설치돼 있다 — `--offline`), `tar.exe` 있음, `git archive HEAD OpenMascotAI_Server scripts/docs`는 13.2MB·파일 658개, 이 PC의 '캐릭터 앱에 넣을 주소' 줄은 2개(어댑터 예시 이름 3개로 겹치지 않는다 — 주소는 찍지 않았다). 그 어댑터 이름 하나가 관리 패널 공개 글 안에 글자 그대로 든다는 것을 이때 찾아 촬영 도구를 고쳤다(이 계획에서 정한 것).
- **관리 패널 화면 대조**(장면 셀렉터·글): 장면이 쓰는 id·클래스·글은 지금 관리 패널 파일(`Ui/web/js/tabs/…`·`modal.js`)과 서버(`Core/manager/diag_bundle.py`의 `settings.json`)에 있다 — 테스트(`SCENE_CELLS`)가 지킨다. 대체 글의 영어 카드 이름은 관리 패널 번역 표(`Ui/web/i18n/en.json`)의 그 말이다(First-time setup·Something went wrong·Diagnostics bundle preview·How it starts·Automatic backup·Export conversation·Saved characters (profiles)·Voice·Conversations·Devices·Logs & diagnostics).
- **남은 관리 패널 설명서 글(후속 메모 `.superpowers/ui-audit/followups.md`의 '덩어리 3')** — 모두 이미 고쳐졌거나 설명서 글이 아니다:

| 후속 메모 항목 | 지금 |
|---|---|
| 17줄 `privacy.md:74` ui_prefs.json 값에 '고급 설정 보기' | 고쳐짐 — 한·영 74줄에 있다(0191b114) |
| 74줄 촬영 목록 '탭 10종/10장' | 고쳐짐 — '탭 11장 + 3장'(36dd7fad), 지금 화면과 맞다 |
| 77줄 촬영 도구 언어 PUT, logs.png의 대화 모델 기록, `monitoring.md` '결과 알림 → 모니터링 탭' | 기록 창 가림은 71e6f16c(대화 모델 기록 비움), 결과 알림 글은 '기록·진단 탭'(58316aaf·ef319950). 언어 PUT은 스크래치 전용이 된 뒤 해가 없어 하지 않음 |
| 79줄 `monitoring.js` 주석 gpuSig | 설명서 글이 아님 — 지금 그 파일에 gpuSig가 없다 |
| 80줄 검증용 run_manager의 기동 점검 | 이 계획 Task 1이 한다(`run_startup_checks=False`) |
| 93줄 `tts-filter-rag.md` RAG 시험 버튼 위치 | 고쳐짐 — 그 페이지에서 빠지고 `logs.md` '웹 검색 시험'([RAG 테스트] — `logs.js`와 같은 이름)(58316aaf·ef319950) |
| 105줄 `api-mode.md`·`tuning/low-spec.md`·`monitoring.md` 토글 위치 | 고쳐짐 — '대화 모델 탭 맨 위'(58316aaf·ef319950·0191b114), `monitoring.md`에 옛 토글 줄 없음 |
| 109줄 `asr.md`가 `asr.png`를 씀 | 고쳐짐 — `asr.md`는 그림 없는 '듣기' 카드 페이지(58316aaf·ef319950). 남은 `asr.png`는 이 계획 Task 3이 지운다 |
| 150·232줄 `install-server.md`·`troubleshooting.md`의 옛 '[진단] 원인:' 인용 | 고쳐짐 — '문제가 생겼습니다' 카드의 원인·할 일로(0191b114) |
| 532줄 `character.md`·`memory.md`·`monitoring.md` '바로 적용', 촬영 목록 28번·캡처 | 고쳐짐 — '바로 적용' 없음('바로 저장', 58316aaf). 28번 장면은 이 계획이 찍는다 |
| 800줄 계획서들의 사용자 폴더 경로 | 설명서가 아님 — 사용자 결정 대기 |
| 816·870·877·892줄 | 캐릭터 앱(M3C) 몫 |

- **개인정보(이 계획 글)**: 계정명은 저장소 루트·파이썬 경로에만 나온다(지시받은 경로 — 앞 계획들과 같다). '-' 꼴 계정명·8.3 짧은 이름·스크래치 세션 번호·컴퓨터 이름·이 PC의 주소가 없다. 어댑터 이름과 같은 글자는 한 곳 — 앱의 레지스트리 키 이름(공개된 코드의 낱말) 안에 든 글자이고 어댑터 이름을 적은 것이 아니다. IPv4는 `0.0.0.0`·`127.0.0.1`·`192.168.0.1x`(예시)뿐, 스크래치 경로는 모두 `<스크래치>`.
- **하지 않은 것(무거운 확인)**: 관리 서버·브라우저를 띄우지 않았다(지시) — 장면 코드(클릭·기다림·가운데로·자르기·무음 WAV 가로채기·자동 재생)는 Task 2가 처음으로 실제 관리 패널에 돌린다. 셀렉터와 글은 테스트가 관리 패널 파일과 대조하고, 상태가 덜 되면 `needs`가 그 상태를 말하며 멈추고, 자를 칸이 창 밖이면 잘린 그림 대신 멈춘다. 고쳐야 하면 Task 2의 '실패하면'대로 `fix(docs)` 커밋 뒤 그 묶음을 다시 찍는다.
- **다시 돌려 보는 도구**(검토용, 저장소 밖): 스크래치 `m3p/` — `base/`·`s1/`·`s3/`·`s4/`(무대)·`parts/`(계획 조각)·`parts_verify.md`·`tools/mkedits.py`·`tools/build.py`(→ `plan.md`)·`tools/replay.py`(→ `trial/`)·`tools/patch_s3.py`·`tools/patch_s4.py`·`tools/refs_check.py`·`tools/privacy_scan.py`·`tools/seed_inspect.py`.
