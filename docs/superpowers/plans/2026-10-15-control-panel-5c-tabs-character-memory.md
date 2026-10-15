# 관리 패널 사용자 중심 UI 5c단계 — 탭별 기본 화면: 캐릭터 탭 · 기억 탭 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 탭별 기본 화면(스펙 §4)의 셋째 묶음 — ① 캐릭터 탭(§4-5): '이름' 카드(내 이름·캐릭터 이름 — 대화에 그대로 쓰인다, 내 성별·생년월일은 '▸ 더 알려 주기'), '컨셉 재료' 카드('재시작 없음' 표시 — 지금 '캐릭터 정보', 재료라는 안내 한 줄, 성격·말투·나와의 관계·호칭·하지 말 것, 나머지는 '▸ 더 자세히 적기', [컨셉 만들기] — 진행은 한 줄, 실패는 서버의 쉬운 사유와 '▸ 자세히', 로컬 모드에서 서버가 켜져 있으면 "서버가 켜져 있으면 만들 수 없습니다" + [서버 잠시 멈추기]), '캐릭터 컨셉 — 대화에 실제로 쓰이는 설명 글' 카드(글 상자·[이전 글로 되돌리기]), 맨 아래 '저장해 둔 캐릭터(프로필)'(열 이름은 용어 사전대로 — 목소리·캐릭터 말투(LoRA)). ② 기억 탭(§4-6): '기억'(기억 사용·"기억 N개 (최대 80개)"·한 줄 설명), '직접 남기는 기억'(글 상자·[저장]·"캐릭터의 말투·행동은 캐릭터 탭에서 정합니다"), '기억 목록'(내용·분류·날짜·[수정]·[삭제] — 상태·출처 열은 고급), '대화 목록'(지금 '대화 세션' — 제목·마지막 대화·[이어서 하기]·[이름 바꾸기]·[삭제]·[새 대화 시작](묻지 않는다), 안내는 "캐릭터 앱의 대화 기록 창"), 고급 '처리 기록'(현재 대화의 경계·추출 완료 위치·처리 기록 창), 맨 아래 빨간 '초기화'(뽑아낸 기억 모두 지우기·직접 적은 기억 모두 지우기 — 확인 창은 그대로). 결과는 카드 안 결과 줄과 '▸ 자세히', 표를 다시 그려도 포커스를 잃지 않는다. 끝나면 두 탭 기본 보기(한국어·영어)의 금지어가 0건이다(5a 끝 기준 캐릭터 2건·기억 6건).

**Architecture:** 캐릭터 탭은 `tabs/character.js`(카드 셋과 [컨셉 만들기] 흐름)와 `tabs/character/profiles.js`(맨 아래 프로필 카드)를 고친다. 칸 표시는 5a의 `levels.js` `settingAttrs`(이 두 탭의 설정 키는 모두 기본 단계라 숨긴 값 알림이 뜨지 않는다 — Task 5가 테스트로 고정), 접기는 5a의 `details.fold`(펼침 삼각형의 대체 글 ""), '▸ 자세히'는 `details.js`, 스스로 바빠지는 버튼은 `busy.js` `setBusy`(포커스 유지). `api.js`가 오류 본문의 기술 원문(`tech`·`tech_i18n`)을 `err.tech`·`err.techI18n`으로 싣고, 컨셉 만들기 409 `code: "server_running"`이면 홈 [중지]와 같은 `POST /api/server/stop`을 부르는 [서버 잠시 멈추기]를 보인다. 표를 다시 그려도 포커스를 지키는 새 공용 모듈 `js/row_focus.js`(행 `tr[data-row]`·동작 버튼 `button[data-act]`)를 프로필 표·기억 목록·대화 목록이 쓴다. 기억 탭 `tabs/memory.js`는 거의 모든 함수가 바뀌어 통째로 다시 쓴다(Task 4 — 쓰기 전에 이 계획의 기준과 같은 파일인지 확인) — 결과는 카드마다 결과 줄(`role="status"`)과 '▸ 자세히'(서버 사유 원문 — "DB 파일을 열 수 없습니다"·예외 글이 기본 화면에 나오지 않는다), 같은 줄을 System 로그·'처리 기록'(둘 다 고급)에 남기고 사이드바 알림은 쓰지 않는다(같은 결과를 두 번 읽지 않게). 조회 셋은 요청 번호로 늦은 응답을 버리고, 표는 서명이 같으면 다시 그리지 않는다. 캐릭터 앱의 '대화 기록' 창 이름은 `client_screens.js`의 새 `NEXT_CLIENT_SCREENS`(덩어리 2에서 캐릭터 앱이 바꿀 이름 — 영어는 용어 사전). 서버는 문구만 바꾼다 — 프로필 오류(`routes/character.py`)·불러오기 경고(`profile_service.py`)·데이터 표 안내(`db_service.py`의 바뀐 카드 이름). '바로 적용' 이름(배지·[설정 적용] 둘째 줄·결과 줄)은 공통 설계 §6-1대로 '재시작 없음'(`main.js` — 동작은 그대로). 스펙: `docs/superpowers/specs/2026-10-13-control-panel-ui-design.md` §4·§4-5·§4-6·§5-3·§7·§9·§11, 상위 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §4·§5·§6.

**Tech Stack:** 바닐라 ES 모듈 JS·HTML·CSS(빌드 없음), pytest(웹 정적 계약 테스트 `tests/manager/test_web_ui_static.py`·기본 화면 문구 게이트 `tests/manager/test_basic_view_copy.py`·관련 서버 테스트), Python(서버 문구 셋, `scripts/i18n` 번역 도구·게이트, `scripts/ui` 금지어 검사기·수집기), playwright(`uv run`, 마지막 확인만).

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. **5b단계(`docs/superpowers/plans/2026-10-15-control-panel-5b-tabs-downloads-devices.md` — 다운로드·기기 연결 탭)가 끝난 HEAD에서 시작한다.** 시작 전에 `git status --short`에 `?? result.json`과 아직 커밋하지 않은 이 계획 문서 말고는 없어야 한다(다른 일의 미커밋 변경이 이 계획의 커밋에 섞이지 않게).
- 이 계획의 모든 '바꾸기 전' 글은 5a 끝 HEAD `93b12bec`의 복사본에 Task 1부터 차례로 적용하며, 그 단계 시점에 파일 안에서 줄 단위로 정확히 한 번 나오는 것을 스크립트로 확인했다(아래 계획 검증 기록). 5b가 먼저 들어오며 같은 파일 몇 개를 고친다 — `css/style.css`·`i18n/en.json`·`busy.js`·`client_screens.js`·`tests/manager/test_web_ui_static.py`·`tests/manager/test_basic_view_copy.py`. 그래서 그 파일들의 편집은 5b가 건드리지 않는 줄에 기대거나 파일 끝에 덧붙이게 짰다(5b 계획 초안 끝 상태에 이 계획을 다시 적용해 본 결과는 검증 기록). **실행 전에 각 Task의 '바꾸기 전'을 실제 HEAD에서 한 번 더 확인하고, 맞지 않으면 짐작해 고치지 말고 그 자리의 실제 글을 보고 '바꾸기 전'만 실제 글로 맞춘다(바꾼 뒤의 뜻은 그대로) — 판단이 서지 않으면 멈추고 보고한다.**
- `tabs/memory.js`는 Task 4에서 통째로 다시 쓴다 — 쓰기 전에 `git diff --quiet 93b12bec -- OpenMascotAI_Server/Ui/web/js/tabs/memory.js`가 출력 없이 0으로 끝나야 한다(이 계획이 기대한 파일 그대로인지). 다르면 쓰지 말고 멈춰서 보고한다.
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY`). 셸의 `python`은 시스템 파이썬이라 pytest가 없다. pytest에는 늘 `-p no:cacheprovider`를 붙인다. 웹 계약 테스트·서버 테스트는 `OpenMascotAI_Server` 폴더에서, 번역 게이트(`$PY -m pytest scripts/i18n -q`, 44개)는 저장소 루트에서 돌린다. **번역 도구(`scripts/i18n/i18n_scan.py`)는 환경 변수 `PYTHONIOENCODING=utf-8`을 주고 돌린다** — 이 PC의 cp949 콘솔에서 `sync`가 '−' 출력 때 죽는다(PowerShell: `$env:PYTHONIOENCODING = "utf-8"`, Git Bash: 명령 앞에 `PYTHONIOENCODING=utf-8 `).
- 파일은 Edit(바꾸기 전 → 바꾼 뒤를 정확히 맞춰)·Write 도구로, 또는 저장소 밖에 Write로 쓴 `$PY` 패치 스크립트로 고친다. **셸 heredoc으로 코드를 쓰지 않는다** — 이 환경의 셸은 역슬래시를 바꿔 쓴다(`\\` → `\`, 정규식이 깨진다 — 계획을 쓰는 중에도 재현됐다). 이 환경의 Write/Edit는 `\uXXXX` 이스케이프를 풀어 저장한 사고가 있었다 — 새 코드에 `\u`를 쓰지 않고, 이미 `\u0001`·`\u0002`가 든 줄(`js/i18n.js`의 `keyOf`·`table` 주석, `js/tabs/monitoring.js`의 `renderClients` 서명 줄)은 old_string에 넣지 않는다(아래 편집은 모두 그 줄을 피한다). 정규식의 `\d`·`\s`·`\{`는 그대로 쓴다(풀리지 않는다 — 디스크 바이트로 확인했다). 채움 JSON도 한국어·기호를 글자 그대로 쓴다.
- '바꾸기 전'이 여러 줄이면 그 묶음 전체가 한 번에 맞아야 한다(Edit의 old_string). 같은 파일의 편집은 적힌 순서대로(위에서 아래로) 한다 — 뒤 편집의 '바꾸기 전'은 앞 편집이 끝난 글을 기준으로 정확히 한 번 나온다. 새 파일(`Create`)과 통째로 다시 쓰는 파일은 Write로 쓴다. 테스트 파일·`style.css`·`client_screens.js`에 덧붙이는 블록은 그 파일 맨 끝에 붙인다(첫 줄의 빈 줄까지 그대로 — 5b가 같은 파일 끝에 먼저 덧붙여 두었어도 그 뒤에 붙인다).
- 웹 JS는 Node 없이 정적 계약 테스트로 지킨다 — 괄호 균형(`test_js_modules_have_balanced_brackets` — `js/` 폴더를 훑으므로 새 모듈 `row_focus.js`도 저절로 들어간다), 상대 import 경로(`test_js_relative_imports_resolve`), 이름 import(`test_js_named_imports_resolve_to_exports`). 커밋 전 자체 점검으로 새로 만들거나 고친 모듈의 문법을 playwright에 딸린 Node로 본다 — `"C:/Users/RPIO_DEV_EX/.conda/envs/ProjectHiyori_Server/Lib/site-packages/playwright/driver/node.exe" --input-type=module --check < 파일.js`(출력 없이 종료 코드 0이면 통과). `node --check 파일.js`는 형식 표시 없는 ES 모듈에서 깨진 파일도 0으로 끝나므로 쓰지 않는다.
- 서버 규칙(`OpenMascotAI_Server/CLAUDE.md` 4번): 웹 JS의 새 한국어 문구는 `t()`로 감싸고, 모듈 최상위 상수로 두는 문구는 `// loc-key`(한 줄에 문자열이 여럿이면 그 줄 전부가 키), 화면에 안 보이는 한국어 비교 값은 `// loc-ignore`. 문구를 더하거나 지우는 Task는 커밋 전에 번역 표를 도구로 맞춘다 — 저장소 루트에서 `PYTHONIOENCODING=utf-8`로 `$PY scripts/i18n/i18n_scan.py sync` → 저장소 밖(스크래치 폴더)에 Write로 채움 JSON → `$PY scripts/i18n/i18n_scan.py fill web <파일>` → `$PY scripts/i18n/i18n_scan.py missing web`이 `[]`. `sync`는 코드에서 사라진 옛 문구를 표에서 지운다(− 숫자). 채움 파일은 `[{"ko", "ctx", "en"}]` 목록 모양(문맥 번역 `t("…", { ctx: "…" })`이 섞여 있다 — 문맥 없는 줄은 `"ctx": ""`). 채움 파일에 이미 표에 있는 문구가 있으면 영어를 그 값으로 바꾼다(Task 4의 '직접 남기는 기억' → "Notes to remember"가 그렇다).
- 용어(공통 설계 §5-1, `scripts/ui/terms.json`): 기억(장기기억·사실 기억 아님)·캐릭터 앱(클라이언트 아님)·캐릭터 말투(LoRA)(LoRA 단독 금지)·목소리(참조 음성 아님)·대화 기록(캐릭터 앱의 '로그' 창)·서버(메인 서버 아님)·다시 시작·데이터(DB 아님). 관리 패널 말투는 합니다체. 대괄호는 실제 버튼 이름에만 쓴다(탭·카드 이름은 따옴표). 고급 화면만 가리킬 때는 "'고급 설정 보기'를 켜고 …". 영어는 `en.json`의 기존 이름(Character name·Character concept·Apply settings·Restore previous text·Memory·Start a new conversation·Refresh list)과 맞춘다.
- DOM id는 탭 접두사를 따른다 — 캐릭터 `ch-*`(컨셉 재료 칸 `cp-*`), 기억 `mem-*`. 다른 코드·테스트가 쓰는 옛 id(`ch-name`·`ch-concept`·`ch-concept-undo`·`ch-generate`·`ch-generate-status`·`ch-user-*`·`cp-*`·`ch-profiles`·`ch-profile-*`·`mem-note`·`mem-note-save`·`mem-note-count`·`mem-grid`·`mem-refresh`·`mem-session-*`·`mem-new-conversation`·`mem-clear-*`·`mem-log`·`mem-stats`)는 그대로 두고, 새 카드·칸만 새 id(`ch-name-card`·`ch-material-card`·`ch-concept-card`·`ch-user-more`·`ch-material-more`·`ch-generate-row`·`ch-stop-server`·`ch-generate-more`·`ch-profiles-title`·`ch-profile-more`·`mem-card`·`mem-note-card`·`mem-list-card`·`mem-sessions-card`·`mem-log-card`·`mem-reset-card`·`mem-range`·`mem-*-status`·`mem-*-more`·`mem-*-title`).
- 브라우저 기본 창(`confirm`·`prompt`)과 저장 흐름([설정 적용])은 이 단계에서 그대로 둔다 — 저장 모델(스펙 §5-2)·패널 안 창(§5-1·§5-3)은 다음 단계. 확인 창 글만 용어 사전대로 고친다(5b와 같은 규칙). '새 대화 시작'은 확인을 없앤다(공통 설계 §6-2 — 지워지는 것이 없다).
- CPU 사용을 낮게(이 PC의 멈춤 이력): Task마다 웹 계약 테스트·번역 게이트·적힌 서버 테스트 파일만, 관리 서버 하나·헤드리스 브라우저 하나씩. 서버 테스트 전체는 Task 5 커밋 뒤 한 번만(선택).
- Expected의 테스트 수는 5a 끝(`93b12bec`) 복사본에서 잰 값이다(웹 계약 138개 → Task 1 뒤 139 → 140 → 141 → 143 → Task 5 뒤 144, 기본 화면 문구 게이트 6 → Task 3 뒤 7 → Task 5 뒤 8, 번역 게이트 44). **5b가 먼저 들어와 같은 두 파일에 테스트를 더하므로 실제 수는 그만큼 많다 — `passed`·`deselected` 수만 다를 수 있고, `failed` 수와 실패하는 테스트 이름이 같으면 된다.**
- 추적하지 않는 `result.json`(저장소 루트)은 건드리지 않는다. `git add`는 각 Task에 적은 파일만. 푸시하지 않는다.
- 커밋 메시지 끝 줄 `Co-Authored-By:`의 모델 이름(아래 예시는 `Claude Opus 5.5`)은 구현하는 모델의 이름으로 바꿔 쓴다.
- uv 경로: `C:/Users/RPIO_DEV_EX/AppData/Local/Microsoft/WinGet/Packages/astral-sh.uv_Microsoft.Winget.Source_8wekyb3d8bbwe/uv`(PATH에 없으면). 지금 uv가 고르는 최신 playwright(1.64)는 이 PC에 깔린 크로미움(빌드 1243)과 맞지 않아 실행이 실패한다 — `--offline --with "playwright==1.63.0"`으로 고정한다(Task 5).
- 실제 관리 패널(`openmascotai.py`)은 3990~4009 포트를 쓰고, 5a 확인은 3985·5b 확인은 3986을 썼다 — 이 계획의 확인용 관리 서버는 **3987**에 PowerShell `Start-Process -PassThru`로 띄우고(Task 5), 끌 때는 받은 PID로 그 프로세스만 끈다 — 같은 이름의 실행기를 다른 작업도 띄우므로 스크립트 이름으로 골라 끄지 않는다(수집기가 실제 패널에 붙으면 `POST /api/ui/dirty`로 미적용 표시를 지운다). PowerShell을 다른 프로그램(파이썬 등)에서 부를 때는 출력을 파이프로 받지 않는다 — `Start-Process`로 띄운 서버가 그 파이프를 물려받아 부른 쪽이 끝나지 않는다(계획 검증 중 재현). PID는 파일에 써서 받는다.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `OpenMascotAI_Server/Ui/web/js/tabs/character.js` | 캐릭터 탭 — '이름'·'컨셉 재료'·'캐릭터 컨셉' 카드, 칸 표시, [컨셉 만들기] 흐름(진행 한 줄·쉬운 실패·'▸ 자세히'·게이트·[서버 잠시 멈추기]·포커스) |
| `OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js` | 맨 아래 '저장해 둔 캐릭터(프로필)' — 열 이름·말투 이름·사용자 데이터 표시·서명·요청 번호·실패 줄·포커스·확인 창 글 |
| `OpenMascotAI_Server/Ui/web/js/row_focus.js` (새) | 표를 다시 그려도 포커스를 그 자리 행의 버튼(없으면 카드 제목)으로 — `rememberFocus`·`restoreFocus` |
| `OpenMascotAI_Server/Ui/web/js/tabs/memory.js` (통째로) | 기억 탭 — 카드 여섯(기억·직접 남기는 기억·기억 목록·대화 목록·고급 처리 기록·초기화), 결과 줄·'▸ 자세히', 열 단계, 요청 번호·서명·포커스, [새 대화 시작] 확인 없앰 |
| `OpenMascotAI_Server/Ui/web/js/api.js` | 오류 본문의 `tech`·`tech_i18n` → `err.tech`·`err.techI18n` |
| `OpenMascotAI_Server/Ui/web/js/client_screens.js` | 덩어리 2에서 캐릭터 앱이 바꿀 화면 이름 `NEXT_CLIENT_SCREENS`(대화 기록 창) |
| `OpenMascotAI_Server/Ui/web/js/main.js` | '바로 적용' → '재시작 없음'(배지·[설정 적용] 둘째 줄·결과 줄, 주석) |
| `OpenMascotAI_Server/Ui/web/js/busy.js`·`dirty.js`·`lora_names.js`·`tabs/llm/api_view.js` | 머리 주석(부르는 곳·이름)만 |
| `OpenMascotAI_Server/Ui/web/css/style.css` | 접기 안 칸 줄·[컨셉 만들기] 줄 간격, 빨간 '초기화' 카드, '지금 대화' 표시, 머리 주석 |
| `OpenMascotAI_Server/Ui/web/i18n/en.json` | 새 문구 영어(도구가 고친다) |
| `OpenMascotAI_Server/Core/manager/routes/character.py` | 프로필 데이터 파일 오류 문구(쉬운 말) |
| `OpenMascotAI_Server/Core/manager/profile_service.py` | 불러오기 경고의 'LoRA' → '캐릭터 말투(LoRA)' |
| `OpenMascotAI_Server/Core/manager/db_service.py` | 데이터 표 행 삭제 안내가 바뀐 카드 이름을 가리킨다 |
| `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` | 새 계약 테스트 6개(+ 공용 도우미 `_template`) + 바뀐 화면에 맞춘 기존 테스트 |
| `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` | 서버 프로필 문구 게이트(Task 3)·두 탭 웹 문구 게이트(Task 5) — 끝에 덧붙이기 |
| `OpenMascotAI_Server/tests/manager/test_routes_profiles.py`·`test_db_service.py`·`test_routes_sessions.py` | 바뀐 서버 문구 |

캐릭터 탭의 위에서부터 순서(끝난 뒤): '이름'(내 이름·캐릭터 이름·'▸ 더 알려 주기' — 내 성별·생년월일) · '컨셉 재료'('재시작 없음' 표시·안내 한 줄·성격·말투·나와의 관계·호칭·하지 말 것·'▸ 더 자세히 적기'·[컨셉 만들기]) · '캐릭터 컨셉 — 대화에 실제로 쓰이는 설명 글'([이전 글로 되돌리기]) · '저장해 둔 캐릭터(프로필)'. 기억 탭: '기억' · '직접 남기는 기억' · '기억 목록' · '대화 목록' · 고급 '처리 기록' · '초기화'(빨강). 두 탭 모두 고급 설정 칸이 없어 숨긴 값 알림 줄이 생기지 않는다.

---

### Task 1: 캐릭터 탭 카드 셋 — '이름'·'컨셉 재료'·'캐릭터 컨셉 — 대화에 실제로 쓰이는 설명 글', 프로필 카드는 맨 아래, '재시작 없음' 표시

지금 캐릭터 탭은 위에서부터 '캐릭터 프로필'·'사용자 정보'(사용자 이름·성별·생년월일)·'캐릭터 이름'·'캐릭터 정보'(재료 10칸 + [컨셉 생성])·'캐릭터 컨셉' 카드다(템플릿 끝에 짝 없는 `</div>`도 하나 남아 있다). 스펙 §4-5대로 '이름' 카드(내 이름·캐릭터 이름 — 대화에 그대로 쓰인다는 한 줄, 내 성별·생년월일은 '▸ 더 알려 주기' 접기), '컨셉 재료' 카드(지금 '캐릭터 정보' — 관리 패널만 읽는 재료라 제목에 '재시작 없음' 표시, "이 카드의 칸은 컨셉 글을 만드는 재료입니다…" 한 줄, 성격·말투·나와의 관계·호칭·하지 말 것, 나머지 여섯 칸은 '▸ 더 자세히 적기' 접기, [컨셉 만들기]), '캐릭터 컨셉 — 대화에 실제로 쓰이는 설명 글' 카드(글 상자·[이전 글로 되돌리기]), 맨 아래 프로필 카드로 다시 짠다. 스펙 문장의 "맨 아래 '캐릭터 컨셉' 글"은 프로필 카드가 맨 아래로 가므로 "바로 아래"로 쓴다(이 계획의 결정).

재료 칸의 키·순서(`PROFILE_FIELDS` — 서버 `concept_gen.FIELD_LABELS`와 1:1, 계약 테스트가 대조)와 저장되는 값은 그대로다 — 이름표만 새 이름(성격·나와의 관계·호칭·하지 말 것, 내 이름·내 성별·내 생년월일)이고, 보이는 칸·접기 안 칸은 키 목록(`MATERIAL_BASIC`·`MATERIAL_MORE`·`USER_MORE`)이 정한다. 칸 묶음에는 `levels.js` `settingAttrs`로 설정 키 표시를 단다(내 정보 셋은 칸마다, 재료 열 칸은 한 키 `CHARACTER_PROFILE`이라 바깥 묶음 하나, 캐릭터 이름·컨셉) — 이 탭의 키는 모두 기본 단계라 `data-level`은 붙지 않는다. 접기는 5a의 `details.fold`(목소리 카드와 같은 모양)이고 그 안 칸 줄 간격 한 줄과 [컨셉 만들기] 줄 위 간격을 CSS 끝에 더한다. '내 이름' 칸에는 "캐릭터가 나를 부를 이름" 안내 글을 단다(칸 정의 `placeholder`).

'재시작 없음': 지금 `main.js`가 `data-apply-keys` 묶음(컨셉 재료·외부 서비스 단가)에 다는 배지 이름은 '바로 적용'인데, 공통 설계 §6-1이 [설정 적용] 없이 바로 저장되는 칸의 '바로 저장'과 헷갈린다며 '재시작 없음'으로 바꾸기로 했다. 스펙 §4-5가 이 카드에 '재시작 없음'을 요구하므로 배지와 함께 같은 뜻의 [설정 적용] 둘째 줄("변경 있음 (재시작 없음)")·결과 줄("설정 저장됨 — 재시작 없이 반영됐습니다")도 이름만 맞춘다(동작은 그대로 — 저장 모델 §5-2의 나머지는 다음 단계).

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/character.js` (머리 주석·import, 칸 정의 이름표·키 목록, `inputHtml`·`rowHtml`·새 `userRowHtml`·`materialRowHtml`, `init` 템플릿, 주석)
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (배지·둘째 줄·결과 줄 이름, 주석)
- Modify: `OpenMascotAI_Server/Ui/web/js/dirty.js` · `OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js` (주석만)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (배지 주석, 끝에 5c 구역 — 접기 안 칸 줄·[컨셉 만들기] 줄 간격)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py`(Edit 도구, 위에서 아래 순서). 바뀐 화면에 맞추는 기존 테스트 넷 — `test_phase4_concept_api_mode_ui_contract`(컨셉 카드 아래 안내 한 줄), 홈 '처음 설정' ③이 가리키는 캐릭터 탭 칸 이름(`test_home_setup_card_focus_redraw_list_and_wording` — 이제 '캐릭터 이름' 칸 이름표와 '캐릭터 컨셉' 카드 제목), `test_w3_apply_button_tells_a_restart_from_an_immediate_apply`('재시작 없음' 세 곳, 옛 이름이 남지 않음 — 문구 목록 도우미 `_t_literals`는 5a가 이 파일에 둔 것), `test_w3_character_profiles_save_load_and_delete`(프로필 카드는 맨 아래). 그리고 파일 끝에 이 계획의 구역 머리·공용 도우미 `_template`(탭 템플릿 조각)·새 계약 `test_character_tab_cards_follow_the_spec`을 덧붙인다(뒤 Task들이 같은 도우미를 쓴다).

test_web_ui_static.py — `test_phase4_concept_api_mode_ui_contract`:

바꾸기 전:
```python
    assert "생성 결과를 검토·수정한 뒤 왼쪽 아래 [설정 적용]으로 저장하세요" in ch
```
바꾼 뒤:
```python
    assert "직접 고치거나 위 [컨셉 만들기]로 새로 만든 뒤 왼쪽 아래 [설정 적용]으로 저장합니다." in ch   # '캐릭터 컨셉' 카드 아래 한 줄(5c)
```

test_web_ui_static.py — `test_home_setup_card_focus_redraw_list_and_wording`:

바꾸기 전:
```python
    assert '<h3>${t("캐릭터 이름")}</h3>' in character_tab and '<h3>${t("캐릭터 컨셉")}</h3>' in character_tab, "캐릭터 탭의 칸 이름"
```
바꾼 뒤:
```python
    # 캐릭터 탭의 칸 이름 — '이름' 카드의 '캐릭터 이름' 칸, '캐릭터 컨셉 — 대화에 실제로 쓰이는 설명 글' 카드(탭별 기본 화면 5c)
    assert '<label for="ch-name" style="min-width:160px">${t("캐릭터 이름")}</label>' in character_tab, "캐릭터 탭의 칸 이름"
    assert '<h3>${t("캐릭터 컨셉")}<span class="muted">' in character_tab, "캐릭터 탭의 칸 이름"
```

test_web_ui_static.py — `test_w3_apply_button_tells_a_restart_from_an_immediate_apply`:

바꾸기 전:
```python
    """F17: [설정 적용] 둘째 줄 — 바뀐 키가 전부 관리 패널 전용(GET /api/config의 panel_only_keys)이면 "변경 있음 (바로 적용)",
    아니면 실행 중일 때 "변경 있음 (재시작)". 재시작 확인창은 재시작이 필요해 보일 때만 미리 묻고(W2의 "무조건" 정정), 관리
    전용만 바뀐 것 같으면 묻지 않고 ?defer_restart=1로 저장한 뒤 서버가 그래도 재시작을 요구하면(restart_deferred) 그때 묻는다.
    관리 전용 값만 저장했으면 "다음 서버 시작 시 반영"이라 하지 않는다. 관리 전용 칸 묶음에는 "바로 적용" 배지."""
```
바꾼 뒤:
```python
    """F17: [설정 적용] 둘째 줄 — 바뀐 키가 전부 관리 패널 전용(GET /api/config의 panel_only_keys)이면 "변경 있음 (재시작 없음)",
    아니면 실행 중일 때 "변경 있음 (재시작)". 재시작 확인창은 재시작이 필요해 보일 때만 미리 묻고(W2의 "무조건" 정정), 관리
    전용만 바뀐 것 같으면 묻지 않고 ?defer_restart=1로 저장한 뒤 서버가 그래도 재시작을 요구하면(restart_deferred) 그때 묻는다.
    관리 전용 값만 저장했으면 "다음 서버 시작 시 반영"이라 하지 않는다. 관리 전용 칸 묶음에는 '재시작 없음' 표시(공통 설계 §6-1 —
    예전 이름 '바로 적용'은 '바로 저장'과 헷갈렸다. 탭별 기본 화면 5c)."""
```

test_web_ui_static.py — `test_w3_apply_button_tells_a_restart_from_an_immediate_apply`:

바꾸기 전:
```python
                   't("변경 있음 (바로 적용)")', "defer_restart=1", "result.restart_deferred", '"/api/server/restart"',
                   't("설정 저장됨 — 바로 적용됐습니다")'):
```
바꾼 뒤:
```python
                   't("변경 있음 (재시작 없음)")', "defer_restart=1", "result.restart_deferred", '"/api/server/restart"',
                   't("설정 저장됨 — 재시작 없이 반영됐습니다")'):
```

test_web_ui_static.py — `test_w3_apply_button_tells_a_restart_from_an_immediate_apply`:

바꾸기 전:
```python
    assert "[data-apply-keys]" in badge and "keys.every((k) => panelOnlyKeys.has(k))" in badge and 't("바로 적용")' in badge
```
바꾼 뒤:
```python
    assert "[data-apply-keys]" in badge and "keys.every((k) => panelOnlyKeys.has(k))" in badge and 't("재시작 없음")' in badge
    assert "바로 적용" not in "".join(_t_literals(main)), "예전 이름 '바로 적용'이 [설정 적용] 둘째 줄·결과 줄·표시에 남았다"
```

test_web_ui_static.py — `test_w3_character_profiles_save_load_and_delete`:

바꾸기 전:
```python
    assert "profiles.cardHtml()" in ch and ch.index("profiles.cardHtml()") < ch.index('t("사용자 정보")'), "탭 맨 위"
```
바꾼 뒤:
```python
    # 탭 맨 아래(스펙 2026-10-13 control-panel-ui §4-5 — 예전에는 맨 위) — '캐릭터 컨셉' 카드 뒤
    assert "profiles.cardHtml()" in ch and ch.index("profiles.cardHtml()") > ch.index('id="ch-concept-card"'), "탭 맨 아래"
```

test_web_ui_static.py 끝에 덧붙인다:

```python



# ── 탭별 기본 화면 5c(캐릭터·기억 — 스펙 2026-10-13 control-panel-ui §4-5·§4-6) ─────────────────────────────────────────
def _template(src, start):
    """탭 템플릿 조각 — start가 든 자리부터 템플릿 글을 닫는 "`;"까지."""
    i = src.index(start)
    return src[i:src.index("`;", i)]


def test_character_tab_cards_follow_the_spec():
    """캐릭터 탭(스펙 2026-10-13 control-panel-ui §4-5) — 위에서부터 '이름' 카드(내 이름·캐릭터 이름, 내 성별·생년월일은 '▸ 더 알려 주기'),
    '컨셉 재료' 카드(관리 패널만 읽는 재료라 '재시작 없음' 표시 — 제목의 data-apply-keys, 안내 한 줄, 성격·말투·나와의 관계·호칭·하지 말 것과
    나머지는 '▸ 더 자세히 적기', [컨셉 만들기]), '캐릭터 컨셉 — 대화에 실제로 쓰이는 설명 글' 카드(글 상자·[이전 글로 되돌리기]), 맨 아래
    '저장해 둔 캐릭터(프로필)'. 접기는 공용 모양(details.fold — 펼침 삼각형의 대체 글이 ""), 칸 표시는 levels.js settingAttrs."""
    ch = _read("tabs/character.js")
    tpl = _template(ch, 'document.getElementById("tab-character").innerHTML')
    order = [tpl.index(n) for n in ('id="ch-name-card"', 'id="ch-material-card"', 'id="ch-concept-card"', "profiles.cardHtml()")]
    assert order == sorted(order), "카드 순서: 이름 → 컨셉 재료 → 캐릭터 컨셉 → 저장해 둔 캐릭터(맨 아래)"
    assert tpl.count("<div") == tpl.count("</div>"), "템플릿의 div 열기·닫기 수가 같다(예전에는 닫는 태그가 하나 남았다)"
    names = tpl[tpl.index('id="ch-name-card"'):tpl.index('id="ch-material-card"')]
    for needle in ('t("이름", { ctx: "캐릭터 탭 카드" })', 'userRowHtml("USER_NAME")', 'settingAttrs("CHARACTER_NAME")',
                   '<details class="fold" id="ch-user-more"><summary>${t("더 알려 주기")}</summary>', "USER_MORE.map(userRowHtml)"):
        assert needle in names, f"'이름' 카드: {needle} 누락"
    assert names.index('userRowHtml("USER_NAME")') < names.index('settingAttrs("CHARACTER_NAME")') < names.index('id="ch-user-more"')
    material = tpl[tpl.index('id="ch-material-card"'):tpl.index('id="ch-concept-card"')]
    for needle in ('<h3 data-apply-keys="CHARACTER_PROFILE">${t("컨셉 재료")}</h3>', 'settingAttrs("CHARACTER_PROFILE")',
                   "t(\"이 카드의 칸은 컨셉 글을 만드는 재료입니다. 대화에는 바로 아래 '캐릭터 컨셉' 글이 쓰입니다. 빈 칸은 빼고 만듭니다.\")",
                   "MATERIAL_BASIC.map(materialRowHtml)", '<details class="fold" id="ch-material-more"><summary>${t("더 자세히 적기")}</summary>',
                   "MATERIAL_MORE.map(materialRowHtml)", '<button id="ch-generate" class="accent">${t("컨셉 만들기")}</button>'):
        assert needle in material, f"'컨셉 재료' 카드: {needle} 누락"
    concept = tpl[tpl.index('id="ch-concept-card"'):tpl.index("profiles.cardHtml()")]
    for needle in ('<h3>${t("캐릭터 컨셉")}<span class="muted"> — ${t("대화에 실제로 쓰이는 설명 글")}</span></h3>',
                   '<button id="ch-concept-undo" hidden>${t("이전 글로 되돌리기")}</button>', 'settingAttrs("CHARACTER_CONCEPT")',
                   '<textarea id="ch-concept"'):
        assert needle in concept, f"'캐릭터 컨셉' 카드: {needle} 누락"
    # 칸 정의 — 보이는 칸·접기 안 칸은 스펙 순서, 이름은 새 이름(설정 키·재료 키는 그대로 — 저장 형식은 바뀌지 않는다)
    assert 'const USER_MORE = ["USER_GENDER", "USER_BIRTH"];' in ch
    assert 'const MATERIAL_BASIC = ["traits", "speech", "relation", "taboo"];' in ch
    assert 'const MATERIAL_MORE = ["gender", "birth", "first_person", "job", "likes", "dislikes"];' in ch
    labels = dict(re.findall(r'key: "(\w+)",(?: id: "[\w-]+",)? label: "([^"]+)"', ch))
    assert (labels["USER_NAME"], labels["USER_GENDER"], labels["USER_BIRTH"]) == ("내 이름", "내 성별", "내 생년월일")
    assert (labels["traits"], labels["relation"], labels["taboo"]) == ("성격", "나와의 관계·호칭", "하지 말 것")
    assert 'rowHtml(f, "ch-", settingAttrs(f.key))' in _fn_body(ch, "function userRowHtml(")
    for old in ("사용자 정보", "캐릭터 정보", "금지사항", "사용자와의 관계·호칭", "성격·특성", "사용자 이름", 't("컨셉 생성")',
                "원하시는 캐릭터의 이름"):
        assert old not in ch, f"character.js에 옛 이름 {old!r}"
    css = _read_css("style.css")
    assert "details.fold > .row { margin-top: 8px; }" in css, "접기 안 칸 줄 간격"
    assert '<div class="row" id="ch-generate-row">' in material and "#ch-generate-row { margin-top: 12px; }" in css, \
        "[컨셉 만들기] 줄은 위 접기와 띄운다"
    assert 'placeholder: "캐릭터가 나를 부를 이름"' in ch, "'내 이름' 칸 안내 글"
    assert 'f.placeholder ? ` placeholder="${t(f.placeholder)}"` : ""' in _fn_body(ch, "function inputHtml(")
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -k "phase4_concept_api_mode or home_setup_card_focus_redraw or w3_apply_button_tells or w3_character_profiles_save_load or character_tab_cards_follow" -q -p no:cacheprovider`
Expected: FAIL — `5 failed, 134 deselected`(새 안내 한 줄·'캐릭터 이름' 이름표·'재시작 없음'이 없다, 프로필 카드가 맨 위다, 카드 id가 없다)

- [ ] **Step 3: `character.js` — 카드 셋과 칸 정의**

머리 주석·`settingAttrs` import, 칸 정의(새 이름표·'내 이름' 안내 글·보이는 칸 키 목록), `inputHtml`(안내 글)·`rowHtml`(칸 표시 자리)과 새 `userRowHtml`·`materialRowHtml`, `init` 템플릿(카드 셋 + 맨 아래 프로필 — 짝 없는 `</div>`도 지운다), 주석 몇 줄을 고친다(Edit 도구, 위에서 아래 순서). [컨셉 만들기]의 동작(게이트·진행·실패 문구)은 Task 2에서 바꾼다 — 여기서는 버튼 이름과 자리만.

character.js — 머리 주석:

바꾸기 전:
```js
// 캐릭터 탭 — 캐릭터 프로필(맨 위, character/profiles.js — 보고서 F16) + 사용자 정보(서버 이관) + 캐릭터 특성 입력 + 컨셉 자동 생성.
```
바꾼 뒤:
```js
// 캐릭터 탭(스펙 2026-10-13 control-panel-ui §4-5) — 위에서부터 '이름' 카드(내 이름·캐릭터 이름 — 대화에 그대로 쓰인다, 내 성별·생년월일은
// '▸ 더 알려 주기'), '컨셉 재료' 카드(컨셉 글을 만드는 재료 CHARACTER_PROFILE — 성격·말투·나와의 관계·호칭·하지 말 것, 나머지는 '▸ 더 자세히
// 적기', [컨셉 만들기]), '캐릭터 컨셉 — 대화에 실제로 쓰이는 설명 글' 카드(글 상자·[이전 글로 되돌리기]), 맨 아래 '저장해 둔 캐릭터(프로필)'
// 카드(character/profiles.js — 보고서 F16).
```

character.js — 머리 주석·import:

바꾸기 전:
```js
//   · "캐릭터 정보" 칸들은 컨셉 생성 재료(CHARACTER_PROFILE)라 관리 패널만 읽는다 — 제목의 data-apply-keys로 main.js가
//     "바로 적용" 배지를 단다(보고서 F17)
// EN: Character tab — character profiles (top card), user profile fields, character name/profile inputs and the concept
//     auto-generation button (asks before overwriting a non-empty concept, one-shot undo afterwards).
//     main.js calls init/applyConfig/collectConfig; POST /api/character/generate fills the concept textarea.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import * as dirty from "../dirty.js";
```
바꾼 뒤:
```js
//   · '컨셉 재료' 칸들은 관리 패널만 읽는다(CHARACTER_PROFILE) — 제목의 data-apply-keys로 main.js가 '재시작 없음' 표시를 단다(보고서 F17)
//   · 칸 묶음의 설정 키 표시(data-setting)는 levels.js settingAttrs가 단다 — 바로 가기(goto.js)가 그 칸을 찾는다. 이 탭의 설정 키는 모두
//     기본 화면이라 숨긴 값 알림(hidden_values.js)이 셀 고급 칸이 없다
// EN: Character tab — a "Names" card (your name and the character name, used in the chat as written; your gender and birthday
//     under a fold), a "Concept material" card (the fields the concept is generated from — main four visible, the rest under a
//     fold — plus the generate button), the "Character concept" card (the text the chat actually uses, one-shot undo) and the
//     saved character profiles at the bottom. main.js calls init/applyConfig/collectConfig; POST /api/character/generate fills
//     the concept textarea.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import * as dirty from "../dirty.js";
import { settingAttrs } from "../levels.js";
```

character.js — import 줄:

바꾸기 전:
```js
// 사용자 정보(설정 키 1:1). 라벨·성별 옵션은 원문 키(옵션 값은 저장값 그대로) — 그릴 때 t()
const USER_FIELDS = [
  { key: "USER_NAME", id: "user-name", label: "사용자 이름", type: "text" }, // loc-key
  { key: "USER_GENDER", id: "user-gender", label: "사용자 성별", type: "select", // loc-key
    options: ["", "남성", "여성"] }, // loc-key
  { key: "USER_BIRTH", id: "user-birth", label: "사용자 생년월일", type: "date" }, // loc-key
];

// 캐릭터 특성(CHARACTER_PROFILE JSON 키 1:1 — 서버 concept_gen.FIELD_LABELS와 키·순서 동일)
const PROFILE_FIELDS = [
  { key: "gender", label: "성별", type: "select", options: ["", "남성", "여성"] }, // loc-key
  { key: "birth", label: "생년월일", type: "date" }, // loc-key
  { key: "traits", label: "성격·특성", type: "textarea" }, // loc-key
  { key: "speech", label: "말투", type: "text" }, // loc-key
  { key: "relation", label: "사용자와의 관계·호칭", type: "text" }, // loc-key
  { key: "job", label: "직업·배경", type: "text" }, // loc-key
  { key: "likes", label: "좋아하는 것", type: "text" }, // loc-key
  { key: "dislikes", label: "싫어하는 것", type: "text" }, // loc-key
  { key: "taboo", label: "금지사항", type: "text" }, // loc-key
  { key: "first_person", label: "1인칭", type: "text" }, // loc-key
];
```
바꾼 뒤:
```js
// 내 정보(설정 키 1:1). 라벨·성별 옵션은 원문 키(옵션 값은 저장값 그대로) — 그릴 때 t(). 내 이름은 '이름' 카드에, 성별·생년월일은 그 카드의
// '▸ 더 알려 주기' 안에(USER_MORE) 그린다
const USER_FIELDS = [
  { key: "USER_NAME", id: "user-name", label: "내 이름", type: "text", placeholder: "캐릭터가 나를 부를 이름" }, // loc-key
  { key: "USER_GENDER", id: "user-gender", label: "내 성별", type: "select", // loc-key
    options: ["", "남성", "여성"] }, // loc-key
  { key: "USER_BIRTH", id: "user-birth", label: "내 생년월일", type: "date" }, // loc-key
];
const USER_MORE = ["USER_GENDER", "USER_BIRTH"];

// 컨셉 재료(CHARACTER_PROFILE JSON 키 1:1 — 서버 concept_gen.FIELD_LABELS와 키·순서 동일). 카드에 보이는 칸은 MATERIAL_BASIC, 나머지는
// '▸ 더 자세히 적기' 안에 MATERIAL_MORE 순서로(스펙 §4-5)
const PROFILE_FIELDS = [
  { key: "gender", label: "성별", type: "select", options: ["", "남성", "여성"] }, // loc-key
  { key: "birth", label: "생년월일", type: "date" }, // loc-key
  { key: "traits", label: "성격", type: "textarea" }, // loc-key
  { key: "speech", label: "말투", type: "text" }, // loc-key
  { key: "relation", label: "나와의 관계·호칭", type: "text" }, // loc-key
  { key: "job", label: "직업·배경", type: "text" }, // loc-key
  { key: "likes", label: "좋아하는 것", type: "text" }, // loc-key
  { key: "dislikes", label: "싫어하는 것", type: "text" }, // loc-key
  { key: "taboo", label: "하지 말 것", type: "text" }, // loc-key
  { key: "first_person", label: "1인칭", type: "text" }, // loc-key
];
const MATERIAL_BASIC = ["traits", "speech", "relation", "taboo"];
const MATERIAL_MORE = ["gender", "birth", "first_person", "job", "likes", "dislikes"];
```

character.js — `inputHtml` 위 주석:

바꾸기 전:
```js
/** 필드 정의(f.type: select·textarea·text·date)에 맞는 입력 요소 HTML. id = idPrefix + (f.id 또는 f.key). */
```
바꾼 뒤:
```js
/** 필드 정의(f.type: select·textarea·text·date, f.placeholder — 입력 칸 안내 글 원문)에 맞는 입력 요소 HTML. id = idPrefix + (f.id 또는 f.key). */
```

character.js — `rowHtml`:

바꾸기 전:
```js
  return `<input type="${f.type}" id="${id}" class="grow">`;
}

/** 라벨 + 입력 요소 한 행의 HTML — label for로 칸과 묶는다(보고서 U14, 화면 읽기·라벨 클릭으로 칸 이동). */
function rowHtml(f, idPrefix) {
  const id = `${idPrefix}${f.id || f.key}`;
  return `<div class="row"><label for="${id}" style="min-width:160px">${t(f.label)}</label>${inputHtml(f, idPrefix)}</div>`;
```
바꾼 뒤:
```js
  return `<input type="${f.type}" id="${id}" class="grow"${f.placeholder ? ` placeholder="${t(f.placeholder)}"` : ""}>`;
}

/** 라벨 + 입력 요소 한 행의 HTML — label for로 칸과 묶는다(보고서 U14, 화면 읽기·라벨 클릭으로 칸 이동). attrs는 칸 묶음 표시
 *  (levels.js settingAttrs — 설정 키 하나에 1:1인 칸만. 컨셉 재료 칸들은 한 키를 함께 저장해 바깥 묶음이 표시를 단다). */
function rowHtml(f, idPrefix, attrs = "") {
  const id = `${idPrefix}${f.id || f.key}`;
  return `<div class="row"${attrs ? ` ${attrs}` : ""}><label for="${id}" style="min-width:160px">${t(f.label)}</label>` +
    `${inputHtml(f, idPrefix)}</div>`;
}

/** 내 정보 칸 한 행 — 설정 키 하나에 1:1이라 칸 표시를 단다. */
function userRowHtml(key) {
  const f = USER_FIELDS.find((x) => x.key === key);
  return rowHtml(f, "ch-", settingAttrs(f.key));
}

/** 컨셉 재료 칸 한 행(id는 cp-키). */
function materialRowHtml(key) {
  return rowHtml(PROFILE_FIELDS.find((x) => x.key === key), "cp-");
```

character.js — `init`:

바꾸기 전:
```js
    ${profiles.cardHtml()}
    <div class="card">
      <div class="row"><h3>${t("사용자 정보")}</h3>
        <span class="spacer"></span>
        <span class="muted">${t("캐릭터가 대화에서 참고하는 사용자 정보입니다")}</span></div>
      ${USER_FIELDS.map((f) => rowHtml(f, "ch-")).join("")}
    </div>
    <div class="card">
      <div class="row"><h3>${t("캐릭터 이름")}</h3></div>
      <div class="row">
        <input type="text" id="ch-name" class="grow" aria-label="${t("캐릭터 이름")}"
               placeholder="${t("원하시는 캐릭터의 이름을 입력 해 주세요")}">
      </div>
    </div>
    <div class="card">
      <div class="row"><h3 data-apply-keys="CHARACTER_PROFILE">${t("캐릭터 정보")}</h3>
        <span class="spacer"></span>
        <span class="muted">${t("빈 칸은 생성에서 생략됩니다")}</span></div>
      ${PROFILE_FIELDS.map((f) => rowHtml(f, "cp-")).join("")}
      <div class="row">
        <button id="ch-generate">${t("컨셉 생성")}</button>
        <span id="ch-generate-status" class="muted"></span>
      </div>
    </div>
    <div class="card">
      <div class="row"><h3>${t("캐릭터 컨셉")}</h3>
        <span class="spacer"></span>
        <span class="muted">${t("생성 결과를 검토·수정한 뒤 왼쪽 아래 [설정 적용]으로 저장하세요")}</span>
        <button id="ch-concept-undo" hidden>${t("이전 글로 되돌리기")}</button></div>
      <div class="row"><textarea id="ch-concept" class="grow" rows="10" aria-label="${t("캐릭터 컨셉")}"></textarea></div>
    </div>
    </div>`;
```
바꾼 뒤:
```js
    <div class="card" id="ch-name-card">
      <h3>${t("이름", { ctx: "캐릭터 탭 카드" })}</h3>
      ${userRowHtml("USER_NAME")}
      <div class="row" ${settingAttrs("CHARACTER_NAME")}><label for="ch-name" style="min-width:160px">${t("캐릭터 이름")}</label>
        <input type="text" id="ch-name" class="grow" autocomplete="off" placeholder="${t("캐릭터를 부를 이름")}"></div>
      <div class="card-note">${t("두 이름은 대화에 그대로 쓰입니다.")}</div>
      <details class="fold" id="ch-user-more"><summary>${t("더 알려 주기")}</summary>
        ${USER_MORE.map(userRowHtml).join("")}
      </details>
    </div>
    <div class="card" id="ch-material-card">
      <div class="row card-head"><h3 data-apply-keys="CHARACTER_PROFILE">${t("컨셉 재료")}</h3></div>
      <div class="row"><span class="muted">${t("이 카드의 칸은 컨셉 글을 만드는 재료입니다. 대화에는 바로 아래 '캐릭터 컨셉' 글이 쓰입니다. 빈 칸은 빼고 만듭니다.")}</span></div>
      <div ${settingAttrs("CHARACTER_PROFILE")}>
        ${MATERIAL_BASIC.map(materialRowHtml).join("")}
        <details class="fold" id="ch-material-more"><summary>${t("더 자세히 적기")}</summary>
          ${MATERIAL_MORE.map(materialRowHtml).join("")}
        </details>
      </div>
      <div class="row" id="ch-generate-row">
        <button id="ch-generate" class="accent">${t("컨셉 만들기")}</button>
        <span id="ch-generate-status" class="muted"></span>
      </div>
    </div>
    <div class="card" id="ch-concept-card">
      <div class="row card-head"><h3>${t("캐릭터 컨셉")}<span class="muted"> — ${t("대화에 실제로 쓰이는 설명 글")}</span></h3>
        <span class="spacer"></span>
        <button id="ch-concept-undo" hidden>${t("이전 글로 되돌리기")}</button></div>
      <div class="row" ${settingAttrs("CHARACTER_CONCEPT")}><textarea id="ch-concept" class="grow" rows="10" aria-label="${t("캐릭터 컨셉")}"></textarea></div>
      <div class="card-note">${t("직접 고치거나 위 [컨셉 만들기]로 새로 만든 뒤 왼쪽 아래 [설정 적용]으로 저장합니다.")}</div>
    </div>
    ${profiles.cardHtml()}`;
```

character.js — `init`:

바꾸기 전:
```js
  profiles.init();            // 캐릭터 프로필 카드(맨 위) — 목록 첫 조회
}

/** 캐릭터 특성 입력 10칸을 CHARACTER_PROFILE JSON 객체로 모은다. */
```
바꾼 뒤:
```js
  profiles.init();            // '저장해 둔 캐릭터(프로필)' 카드(맨 아래) — 목록 첫 조회
}

/** 컨셉 재료 입력 10칸을 CHARACTER_PROFILE JSON 객체로 모은다. */
```

character.js — `applyConfig` 위 주석:

바꾸기 전:
```js
/** 모듈 계약 — 설정 로드 값(이름·컨셉·사용자 정보·특성)을 폼에 반영한다(있는 키만). */
```
바꾼 뒤:
```js
/** 모듈 계약 — 설정 로드 값(이름·컨셉·내 정보·컨셉 재료)을 폼에 반영한다(있는 키만). */
```

character.js — `collectConfig` 위 주석:

바꾸기 전:
```js
/** 모듈 계약 — 캐릭터 이름·컨셉·특성 JSON과 사용자 정보 키를 모은다. 순수 읽기. */
```
바꾼 뒤:
```js
/** 모듈 계약 — 캐릭터 이름·컨셉·컨셉 재료 JSON과 내 정보 키를 모은다. 순수 읽기. */
```


- [ ] **Step 4: '바로 적용' → '재시작 없음' (`main.js`·`dirty.js`·`api_view.js`)**

`main.js`의 배지 글·풍선 도움말과 [설정 적용] 둘째 줄·결과 줄, 그 주석들, 그리고 같은 이름을 적은 `dirty.js`·`tabs/llm/api_view.js` 주석(Edit 도구).

main.js — 머리 주석:

바꾸기 전:
```js
// 전용이면 [설정 적용] 둘째 줄을 "변경 있음 (바로 적용)"으로 보이고 재시작을 묻지 않는다 — 그때는 ?defer_restart=1로 저장해
// 서버가 그래도 재시작을 요구하면(기동 시점 설정과 다른 키 등, restart_deferred) 저장 뒤에 묻는다. 관리 전용 칸 묶음
// (탭이 data-apply-keys로 표시)에는 "바로 적용" 배지를 단다.
```
바꾼 뒤:
```js
// 전용이면 [설정 적용] 둘째 줄을 "변경 있음 (재시작 없음)"으로 보이고 재시작을 묻지 않는다 — 그때는 ?defer_restart=1로 저장해
// 서버가 그래도 재시작을 요구하면(기동 시점 설정과 다른 키 등, restart_deferred) 저장 뒤에 묻는다. 관리 전용 칸 묶음
// (탭이 data-apply-keys로 표시)에는 '재시작 없음' 표시를 단다(공통 설계 2026-10-13 user-centered-ui §6-1 — 예전 이름 '바로 적용'은
// [설정 적용] 없이 바로 저장되는 칸의 '바로 저장'과 헷갈렸다).
```

main.js — `updateApplyButton` 위 주석:

바꾸기 전:
```js
 * 우선순위: 저장 중 > 재시작 중 > 변경 있음. 둘째 줄은 관리 전용 값만 바뀌었으면 "(바로 적용)", 아니면 실행 중일 때 "(재시작)".
```
바꾼 뒤:
```js
 * 우선순위: 저장 중 > 재시작 중 > 변경 있음. 둘째 줄은 관리 전용 값만 바뀌었으면 "(재시작 없음)", 아니면 실행 중일 때 "(재시작)".
```

main.js — `updateApplyButton`:

바꾸기 전:
```js
  else if (isDirty && !restartLikely()) sub = t("변경 있음 (바로 적용)");
```
바꾼 뒤:
```js
  else if (isDirty && !restartLikely()) sub = t("변경 있음 (재시작 없음)");
```

main.js — `applyConfig`:

바꾸기 전:
```js
  // 결과 한 줄(보고서 F17) — 재시작함 / 재시작을 웹에 맡김(아래에서 묻는다) / 관리 전용만 바뀌어 바로 적용 / 꺼진 서버라 다음 시작 때.
```
바꾼 뒤:
```js
  // 결과 한 줄(보고서 F17) — 재시작함 / 재시작을 웹에 맡김(아래에서 묻는다) / 관리 전용만 바뀌어 재시작 없이 반영 / 꺼진 서버라 다음 시작 때.
```

main.js — `applyConfig`:

바꾸기 전:
```js
    saved = t("설정 저장됨 — 바로 적용됐습니다");
```
바꾼 뒤:
```js
    saved = t("설정 저장됨 — 재시작 없이 반영됐습니다");
```

main.js — `markPanelOnlyFields` 위 주석:

바꾸기 전:
```js
 * 관리 패널 전용 설정(panel_only_keys)만 담은 칸 묶음에 "바로 적용" 배지를 단다(보고서 F17) — 탭이 제목 등에 data-apply-keys
```
바꾼 뒤:
```js
 * 관리 패널 전용 설정(panel_only_keys)만 담은 칸 묶음에 '재시작 없음' 표시를 단다(보고서 F17) — 탭이 제목 등에 data-apply-keys
```

main.js — `markPanelOnlyFields`:

바꾸기 전:
```js
    badge.textContent = t("바로 적용");
    badge.title = t("이 칸만 바꿨다면 [설정 적용]을 눌러도 서버를 다시 띄우지 않고 바로 저장됩니다");
```
바꾼 뒤:
```js
    badge.textContent = t("재시작 없음");
    badge.title = t("이 칸만 바꿨다면 [설정 적용]을 눌러도 서버를 다시 시작하지 않고 바로 저장됩니다");
```

main.js — `boot`:

바꾸기 전:
```js
  markPanelOnlyFields();       // 탭 DOM이 그려진 뒤 — 관리 전용 칸 묶음에 "바로 적용" 배지
```
바꾼 뒤:
```js
  markPanelOnlyFields();       // 탭 DOM이 그려진 뒤 — 관리 전용 칸 묶음에 '재시작 없음' 표시
```


dirty.js — 머리 주석:

바꾸기 전:
```js
//     onKeysChange 구독자에 알린다. main.js가 [설정 적용] 둘째 줄의 "재시작 / 바로 적용"을, 캐릭터 탭이 프로필 저장 전
```
바꾼 뒤:
```js
//     onKeysChange 구독자에 알린다. main.js가 [설정 적용] 둘째 줄의 "재시작 / 재시작 없음"을, 캐릭터 탭이 프로필 저장 전
```

dirty.js — `onKeysChange` 위 주석:

바꾸기 전:
```js
/** 바뀐 설정 키 목록 구독 — 목록이 달라질 때만 fn(키 배열). main.js가 [설정 적용] 둘째 줄(재시작 / 바로 적용)을 건다. */
```
바꾼 뒤:
```js
/** 바뀐 설정 키 목록 구독 — 목록이 달라질 때만 fn(키 배열). main.js가 [설정 적용] 둘째 줄(재시작 / 재시작 없음)을 건다. */
```


api_view.js — 머리 주석:

바꾸기 전:
```js
//   · 단가 카드 제목의 data-apply-keys — 관리 패널만 읽는 값이라 main.js가 "바로 적용" 배지를 단다(보고서 F17).
```
바꾼 뒤:
```js
//   · 단가 카드 제목의 data-apply-keys — 관리 패널만 읽는 값이라 main.js가 '재시작 없음' 표시를 단다(보고서 F17).
```


- [ ] **Step 5: 스타일 — 배지 주석, 접기 안 칸 줄·[컨셉 만들기] 줄 간격**

`OpenMascotAI_Server/Ui/web/css/style.css`(Edit 도구 — 끝의 덧붙이기는 파일 맨 끝에. 5b가 끝에 덧붙인 구역이 있으면 그 뒤에 붙인다):

style.css — CSS 「── W3: 서버 기능 화면(S4·S7·S8) ────────────────────────」 근처:

바꾸기 전:
```css
/* 관리 패널만 읽는 설정 묶음의 "바로 적용" 배지(main.js markPanelOnlyFields, 보고서 F17) — 초록 글자 6.6:1 */
```
바꾼 뒤:
```css
/* 관리 패널만 읽는 설정 묶음의 '재시작 없음' 표시(main.js markPanelOnlyFields, 보고서 F17 — 예전 이름 '바로 적용') — 초록 글자 6.6:1 */
```

style.css 끝에 덧붙인다:

```css

/* ── 탭별 기본 화면 5c(캐릭터·기억, 스펙 2026-10-13 control-panel-ui §4-5·§4-6) ───────────────────────────────────── */
/* 접기 안의 칸 줄(캐릭터 탭 '▸ 더 알려 주기'·'▸ 더 자세히 적기') — 요약 줄과 첫 칸 사이도 칸 사이(.row + .row)와 같은 간격 */
details.fold > .row { margin-top: 8px; }
/* '컨셉 재료' 카드의 [컨셉 만들기] 줄 — 바로 위 '▸ 더 자세히 적기' 접기와 띄운다(접기는 .row가 아니라 .row + .row 간격이 없다) */
#ch-generate-row { margin-top: 12px; }
```


- [ ] **Step 6: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5c_task1.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "나와의 관계·호칭",
    "ctx": "",
    "en": "Relationship to me / how they address me"
  },
  {
    "ko": "내 생년월일",
    "ctx": "",
    "en": "My birthday"
  },
  {
    "ko": "내 성별",
    "ctx": "",
    "en": "My gender"
  },
  {
    "ko": "내 이름",
    "ctx": "",
    "en": "My name"
  },
  {
    "ko": "대화에 실제로 쓰이는 설명 글",
    "ctx": "",
    "en": "the description the chat actually uses"
  },
  {
    "ko": "더 알려 주기",
    "ctx": "",
    "en": "Tell more about me"
  },
  {
    "ko": "더 자세히 적기",
    "ctx": "",
    "en": "Add more detail"
  },
  {
    "ko": "두 이름은 대화에 그대로 쓰입니다.",
    "ctx": "",
    "en": "Both names are used in the chat as written."
  },
  {
    "ko": "변경 있음 (재시작 없음)",
    "ctx": "",
    "en": "Pending changes (no restart)"
  },
  {
    "ko": "설정 저장됨 — 재시작 없이 반영됐습니다",
    "ctx": "",
    "en": "Settings saved - applied without a restart"
  },
  {
    "ko": "성격",
    "ctx": "",
    "en": "Personality"
  },
  {
    "ko": "이 카드의 칸은 컨셉 글을 만드는 재료입니다. 대화에는 바로 아래 '캐릭터 컨셉' 글이 쓰입니다. 빈 칸은 빼고 만듭니다.",
    "ctx": "",
    "en": "The fields on this card are material for writing the concept. The chat uses the 'Character concept' text right below. Empty fields are left out."
  },
  {
    "ko": "이 칸만 바꿨다면 [설정 적용]을 눌러도 서버를 다시 시작하지 않고 바로 저장됩니다",
    "ctx": "",
    "en": "If you changed only these fields, [Apply settings] saves them right away without restarting the server"
  },
  {
    "ko": "이름",
    "ctx": "캐릭터 탭 카드",
    "en": "Names"
  },
  {
    "ko": "재시작 없음",
    "ctx": "",
    "en": "No restart"
  },
  {
    "ko": "직접 고치거나 위 [컨셉 만들기]로 새로 만든 뒤 왼쪽 아래 [설정 적용]으로 저장합니다.",
    "ctx": "",
    "en": "Edit it yourself or make a new one with [Create concept] above, then save it with [Apply settings] at the bottom left."
  },
  {
    "ko": "캐릭터가 나를 부를 이름",
    "ctx": "",
    "en": "The name the character calls you"
  },
  {
    "ko": "캐릭터를 부를 이름",
    "ctx": "",
    "en": "The name you call the character"
  },
  {
    "ko": "컨셉 만들기",
    "ctx": "",
    "en": "Create concept"
  },
  {
    "ko": "컨셉 재료",
    "ctx": "",
    "en": "Concept material"
  },
  {
    "ko": "하지 말 것",
    "ctx": "",
    "en": "Things to avoid"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 7: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — `139 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): `"C:/Users/RPIO_DEV_EX/.conda/envs/ProjectHiyori_Server/Lib/site-packages/playwright/driver/node.exe" --input-type=module --check < OpenMascotAI_Server/Ui/web/js/tabs/character.js`(`main.js`·`dirty.js`·`tabs/llm/api_view.js`도) — 출력 없이 종료 코드 0.

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/character.js OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/js/dirty.js OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 캐릭터 탭 카드 셋 — '이름'('▸ 더 알려 주기')·'컨셉 재료'('재시작 없음' 표시·'▸ 더 자세히 적기'·[컨셉 만들기])·'캐릭터 컨셉 — 대화에 실제로 쓰이는 설명 글', 프로필 카드는 맨 아래, '바로 적용' 이름을 '재시작 없음'으로

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 2: [컨셉 만들기] 흐름 — 진행 한 줄, 쉬운 실패와 '▸ 자세히', 서버가 켜져 있으면 [서버 잠시 멈추기], 포커스 지키기

지금 [컨셉 만들기](옛 '컨셉 생성') 줄은 ① 진행 단계를 서버 이벤트의 같은 뜻 문구와 겹쳐 붙이고("모델 로드 중…(수십 초 …) — 대화 모델을 불러오는 중"), ② 실패를 "실패: (서버 사유)"로 쓰는데 서버 사유가 이미 "무슨 일 — 할 일" 문장이라 대시가 겹치고, 서버가 함께 보내는 기술 원문(`tech`·`tech_i18n` — 3b가 400·409 본문과 `concept_gen` 이벤트에 실었다)은 `api.js`가 버려 어디에도 안 보인다. ③ 로컬 모드에서 서버가 켜져 있으면 버튼을 끄고 "서버 구동 중에는 생성할 수 없습니다 — 서버 정지 후 사용"(옛말)만 보여 할 일이 없는 막다른 곳이고, ④ 외부 서비스 안내 "API 모드: 외부 서비스로 생성합니다(토큰 과금)"에 금지어 '토큰'이 있다. ⑤ 요청 중에 버튼을 `disabled`로 꺼 키보드 포커스가 body로 떨어지고, [이전 글로 되돌리기]도 누르는 순간 숨어 포커스를 잃는다. ⑥ 상태 프레임이 올 때마다 안내 줄을 다시 써서 방금 "완료 — …" 결과가 사라진다.

바꾼 뒤(스펙 §4-5·§6-2, 3b 후속):
- `api.js`가 오류 본문의 `tech`·`tech_i18n`을 `err.tech`·`err.techI18n`으로 옮긴다(관리 서버에 닿지 못한 오류도 빈 값으로 둔다).
- 진행 줄은 단계 이름 한 줄 — "대화 모델을 불러오는 중… 보통 수십 초 걸립니다" · "컨셉을 만드는 중…" · "외부 서비스에 요청하는 중…". 이 화면이 요청한 동안만 그리고, 끝 단계(done·error) 이벤트는 그리지 않는다 — 결과는 요청 응답이 알린다.
- 완료: "완료 — 아래 '캐릭터 컨셉' 글을 확인하고 왼쪽 아래 [설정 적용]으로 저장하세요"(이 화면에서 서버를 멈췄으면 "… 저장한 뒤 홈에서 [시작]을 누르세요"). 실패: 서버의 쉬운 사유를 그대로(사유가 없는 응답 — 본문 없는 500 등 — 이면 "컨셉을 만들지 못했습니다 — 잠시 뒤 다시 시도해 보세요"), 기술 원문(`err.tech`)과 사유 없는 응답의 요청 원문은 '▸ 자세히'에.
- 로컬 모드에서 서버가 켜져 있으면(WS `status.running`) — 또는 상태가 늦어 서버가 409 `code: "server_running"`으로 거절하면 — [컨셉 만들기]를 끄고 "서버가 켜져 있으면 만들 수 없습니다" + [서버 잠시 멈추기](홈 [중지]와 같은 `POST /api/server/stop` — 서버가 다 멈출 때까지 기다린다). 멈추면 "서버를 멈췄습니다 — 이제 [컨셉 만들기]를 누를 수 있습니다. 다 만든 뒤 홈에서 [시작]을 누르세요", 실패하면 "서버를 멈추지 못했습니다 — 홈에서 [중지]를 눌러 보세요" + '▸ 자세히'. 서버를 켠 채 만들기는 2단계(스펙 §10)라 그대로다.
- 외부 서비스 모드 안내: "외부 서비스로 만듭니다 — 만들 때마다 쓴 만큼 요금이 나갑니다".
- 바쁜 버튼은 `js/busy.js` `setBusy`(바쁜 동안의 누름은 무시). 포커스를 든 [컨셉 만들기]가 꺼지면 [서버 잠시 멈추기]로, 숨는 [서버 잠시 멈추기]에서는 [컨셉 만들기]로, 숨는 [이전 글로 되돌리기]에서는 되돌린 글 상자로 옮긴다.
- 진행·결과 줄은 `role="status"`이고, 안내 줄은 게이트(막힘·외부 서비스)가 바뀔 때만 다시 쓴다.
- 덮어쓰기 확인 창(브라우저 기본 창 — 다음 단계에서 패널 안 창)은 글만 새 이름으로: "지금 '캐릭터 컨셉' 글을 새로 만든 글로 바꿉니다." · "만든 뒤 [이전 글로 되돌리기]로 한 번 되돌릴 수 있습니다."

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/api.js` (머리 주석, `req` — 오류의 `tech`·`tech_i18n`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/character.js` (머리 주석·import, 진행 줄·안내 상수와 상태 값, `failureText`·`techLines`, `init` — 템플릿의 [컨셉 만들기] 줄·'▸ 자세히', 결과 줄 `say`·게이트·진행 이벤트·[서버 잠시 멈추기]·[컨셉 만들기]·[이전 글로 되돌리기])
- Modify: `OpenMascotAI_Server/Ui/web/js/busy.js` (머리 주석 — 부르는 곳)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py`(Edit 도구). `test_phase4_concept_api_mode_ui_contract` — 요금 안내·게이트 식·진행 단계 이름·완료 문구가 바뀐다. 파일 끝에 새 계약 `test_concept_generation_flow_speaks_plainly_and_offers_to_pause_the_server`를 덧붙인다.

test_web_ui_static.py — `test_phase4_concept_api_mode_ui_contract`:

바꾸기 전:
```python
    assert "API 모드: 외부 서비스로 생성합니다(토큰 과금)" in ch
    assert "btn.disabled = serverRunning" in ch or "btn.disabled = (!apiMode && serverRunning)" in ch
    assert 'api: "외부 API 호출 중…"' in ch
    # 저장 위치 안내는 실제 버튼 위치대로(보고서 U13) — "상단 '적용'"은 없는 버튼이었다
    assert "상단 '적용'" not in ch and "'적용'으로 저장" not in ch
    assert "직접 고치거나 위 [컨셉 만들기]로 새로 만든 뒤 왼쪽 아래 [설정 적용]으로 저장합니다." in ch   # '캐릭터 컨셉' 카드 아래 한 줄(5c)
    assert "완료 — 컨셉을 확인하고 왼쪽 아래 [설정 적용]으로 저장하세요" in ch
```
바꾼 뒤:
```python
    # 요금 안내는 쉬운 말('토큰'은 기본 화면 금지어 — 탭별 기본 화면 5c), 로컬 모드만 서버 게이트
    assert 'const API_NOTE = "외부 서비스로 만듭니다 — 만들 때마다 쓴 만큼 요금이 나갑니다"; // loc-key' in ch
    assert "const blocked = !apiMode && serverRunning;" in ch and "btn.disabled = blocked && !generating;" in ch
    assert 'api: "외부 서비스에 요청하는 중…"' in ch
    # 저장 위치 안내는 실제 버튼 위치대로(보고서 U13) — "상단 '적용'"은 없는 버튼이었다
    assert "상단 '적용'" not in ch and "'적용'으로 저장" not in ch
    assert "직접 고치거나 위 [컨셉 만들기]로 새로 만든 뒤 왼쪽 아래 [설정 적용]으로 저장합니다." in ch   # '캐릭터 컨셉' 카드 아래 한 줄(5c)
    assert "완료 — 아래 '캐릭터 컨셉' 글을 확인하고 왼쪽 아래 [설정 적용]으로 저장하세요" in ch
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_concept_generation_flow_speaks_plainly_and_offers_to_pause_the_server():
    """[컨셉 만들기](스펙 2026-10-13 control-panel-ui §4-5·§6-2, 3b 후속) — ① api.js가 오류 본문의 tech·tech_i18n을 err.tech·err.techI18n으로
    싣는다. ② 진행 줄은 단계 이름 한 줄(서버 detail을 겹쳐 붙이지 않는다 — 이 화면이 요청한 동안만), 결과는 요청 응답으로: 실패면 서버의 쉬운
    사유(사유가 없는 응답이면 일반 문장)와 '▸ 자세히'(err.tech, 사유 없는 응답의 요청 원문). ③ 로컬 모드에서 서버가 켜져 있거나(상태) 서버가
    409 code "server_running"으로 거절하면 "서버가 켜져 있으면 만들 수 없습니다" + [서버 잠시 멈추기](홈 [중지]와 같은 POST /api/server/stop).
    ④ 바쁜 버튼은 js/busy.js setBusy, 꺼지거나 숨는 버튼이 포커스를 들고 있으면 짝 버튼·글 상자로(body로 떨어지지 않게). ⑤ 진행·결과 줄은
    role="status"이고 게이트(막힘·외부 서비스)가 바뀔 때만 안내를 다시 쓴다 — 같은 상태 프레임이 방금 결과 줄을 지우지 않는다."""
    req = _fn_body(_read("api.js"), "async function req(")
    for needle in ('if (j && typeof j.tech === "string") tech = j.tech;',
                   'if (j && j.tech_i18n && typeof j.tech_i18n.tpl === "string") techI18n = j.tech_i18n;',
                   "err.tech = tech;", "err.techI18n = techI18n;"):
        assert needle in req, f"api.js req: {needle} 누락"
    ch = _read("tabs/character.js")
    for needle in ('import { isBusy, setBusy } from "../busy.js";', 'import { fillMore, moreHtml } from "../details.js";',
                   '<span id="ch-generate-status" class="muted" role="status"></span>',
                   '<button id="ch-stop-server" hidden>${t("서버 잠시 멈추기")}</button>', 'moreHtml("ch-generate-more")',
                   'const SERVER_ON_NOTE = "서버가 켜져 있으면 만들 수 없습니다"; // loc-key'):
        assert needle in ch, f"character.js: {needle} 누락"
    stages = re.search(r"const STAGE_TEXT = \{([\s\S]*?)\};", ch).group(1)
    assert set(re.findall(r'(\w+): "', stages)) == {"loading", "generating", "api"}, "진행 단계만 — 끝 단계는 요청 응답이 알린다"
    progress = ch[ch.index('on("concept_gen"'):]
    progress = progress[:progress.index("});")]
    assert "if (!generating" in progress and "say(t(STAGE_TEXT[p.stage]))" in progress and "detail" not in progress, \
        "진행 줄은 단계 이름만(서버 detail을 겹쳐 붙이지 않는다), 이 화면이 요청한 동안만"
    click = ch[ch.index('btn.addEventListener("click", async () => {'):]
    click = click[:click.index("\n  });")]
    for needle in ("if (generating || btn.disabled) return;", "setBusy(btn, true);", "setBusy(btn, false);",
                   'err.code === "server_running"', "serverRunning = true;", 'say(failureText(err), "log-error", techLines(err));'):
        assert needle in click, f"[컨셉 만들기]: {needle} 누락"
    assert "btn.disabled = true" not in click, "만드는 중은 disabled가 아니라 바쁨 표시(포커스를 지킨다)"
    assert "tErr(err)" in _fn_body(ch, "function failureText(")
    lines = _fn_body(ch, "function techLines(")
    assert 'tMsg({ tech: err.tech, tech_i18n: err.techI18n }, "tech")' in lines and "err.message" in lines
    stop = ch[ch.index('stopBtn.addEventListener("click", async () => {'):]
    stop = stop[:stop.index("\n  });")]
    assert stop.index("if (isBusy(stopBtn)) return;") < stop.index("setBusy(stopBtn, true);") < stop.index('api.post("/api/server/stop")')
    assert "serverRunning = false;" in stop and "refreshGate();" in stop and "setBusy(stopBtn, false);" in stop
    gate = ch[ch.index("const refreshGate = () => {"):]
    gate = gate[:gate.index("\n  };")]
    for needle in ("const blocked = !apiMode && serverRunning;", "stopBtn.hidden = !blocked || generating;",
                   "if (btnFocused && btn.disabled) stopBtn.focus();", "else if (stopFocused && stopBtn.hidden) btn.focus();",
                   "if (generating || sig === gateSig) return;", "say(t(SERVER_ON_NOTE))", "say(t(API_NOTE))"):
        assert needle in gate, f"refreshGate: {needle} 누락"
    undo = ch[ch.index('undo.addEventListener("click"'):]
    undo = undo[:undo.index("});")]
    assert "concept.focus();" in undo, "숨는 [이전 글로 되돌리기] 대신 되돌린 글 상자에 포커스"
    for old in ("토큰", "API 모드:", "모델 로드 중", "외부 API 호출", "서버 구동 중에는", 't("실패: {0}"'):
        assert old not in ch, f"character.js에 옛 문구 {old!r}"
    assert "tabs/character.js([컨셉 만들기]·[서버 잠시 멈추기])" in _read("busy.js"), "busy.js 머리 주석의 부르는 곳"
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -k "phase4_concept_api_mode or concept_generation_flow" -q -p no:cacheprovider`
Expected: FAIL — `2 failed, 138 deselected`(옛 'API 모드: … 토큰 과금' 안내와 게이트 식, `err.tech`가 없다, [서버 잠시 멈추기]가 없다)

- [ ] **Step 3: `api.js` — 오류의 기술 원문을 싣는다**

api.js — 머리 주석:

바꾸기 전:
```js
// EN: Thin REST wrapper over fetch for the management server — JSON bodies, and on non-2xx
//     an Error carrying FastAPI's `detail` / `detail_i18n` for tErr() to translate (plus the server's machine `code`
//     and the HTTP `status`). A request that never reached the
```
바꾼 뒤:
```js
// 오류 본문의 기술 원문(tech·tech_i18n — 서버 ui_value("tech", …), 예: 컨셉 만들기 400·409)도 err.tech·err.techI18n으로 옮긴다 —
// 기본 화면에는 쉬운 사유(detail)만 두고 원문은 '▸ 자세히'에 보인다(스펙 2026-10-13 control-panel-ui §4-5·§6-2, 3b 후속).
// EN: Thin REST wrapper over fetch for the management server — JSON bodies, and on non-2xx
//     an Error carrying FastAPI's `detail` / `detail_i18n` for tErr() to translate (plus the server's machine `code`,
//     the raw `tech` / `tech_i18n` for a "Details" fold and the HTTP `status`). A request that never reached the
```

api.js — `req` 위 주석:

바꾸기 전:
```js
 * 비-2xx면 `${method} ${path} → ${status}` 메시지의 Error를 던진다(err.detail·err.detailI18n 동봉).
```
바꾼 뒤:
```js
 * 비-2xx면 `${method} ${path} → ${status}` 메시지의 Error를 던진다(err.detail·err.detailI18n·err.code·err.tech·err.techI18n 동봉).
```

api.js — `req`:

바꾸기 전:
```js
    err.detailI18n = null;
```
바꾼 뒤:
```js
    err.detailI18n = null;
    err.tech = "";
    err.techI18n = null;
```

api.js — `req`:

바꾸기 전:
```js
    // FastAPI는 거부 사유를 {"detail": ...}에 담는다 — 문자열이면 메시지에 붙인다. 서버가 붙인 기계 코드(code)도 받아 둔다
    let detail = "";
    let detailI18n = null;
    let code = "";
```
바꾼 뒤:
```js
    // FastAPI는 거부 사유를 {"detail": ...}에 담는다 — 문자열이면 메시지에 붙인다. 서버가 붙인 기계 코드(code)·기술 원문(tech)도 받아 둔다
    let detail = "";
    let detailI18n = null;
    let code = "";
    let tech = "";
    let techI18n = null;
```

api.js — `req`:

바꾸기 전:
```js
      if (j && typeof j.code === "string") code = j.code;
```
바꾼 뒤:
```js
      if (j && typeof j.code === "string") code = j.code;
      if (j && typeof j.tech === "string") tech = j.tech;
      if (j && j.tech_i18n && typeof j.tech_i18n.tpl === "string") techI18n = j.tech_i18n;
```

api.js — `req`:

바꾸기 전:
```js
    err.code = code;       // 서버 기계 코드(예: 캐릭터 프로필 409 "exists" — 덮어쓰기 확인, 보고서 F16). 없으면 빈 문자열
```
바꾼 뒤:
```js
    err.code = code;       // 서버 기계 코드(예: 캐릭터 프로필 409 "exists" — 덮어쓰기 확인, 보고서 F16). 없으면 빈 문자열
    err.tech = tech;       // '▸ 자세히'에 둘 기술 원문(예외 이름·종료 코드 등). 없으면 빈 문자열
    err.techI18n = techI18n;   // 그 원문에 든 우리 문장의 번역 틀 {tpl, args}(없으면 null) — tMsg({ tech, tech_i18n }, "tech")로 옮긴다
```


- [ ] **Step 4: `character.js` — 진행 줄·실패·게이트·[서버 잠시 멈추기]·포커스**

머리 주석·import(`busy.js`·`details.js`), 진행 줄·안내 상수와 상태 값(`generating`·`pausedHere`), 새 `failureText`·`techLines`, `init`의 [컨셉 만들기] 줄(`role="status"`·[서버 잠시 멈추기]·'▸ 자세히' 자리)과 동작 전부를 고친다(Edit 도구, 위에서 아래 순서).

character.js — 머리 주석:

바꾸기 전:
```js
//   · 로컬 모드 생성은 서버(Supervisor) 정지 상태에서만, API 모드는 서버 실행 여부와 무관(외부 서비스 1회 호출·토큰 과금)
//     — 버튼 활성·안내는 WS status(running·provider_mode)로 따라간다(스펙 4차 §4-3)
```
바꾼 뒤:
```js
//   · 로컬 모드 생성은 서버(Supervisor) 정지 상태에서만, API 모드는 서버 실행 여부와 무관(외부 서비스 1회 호출·요금)
//     — 버튼 활성·안내는 WS status(running·provider_mode)로 따라간다(스펙 4차 §4-3). 로컬 모드에서 서버가 켜져 있으면 "서버가 켜져 있으면
//     만들 수 없습니다" + [서버 잠시 멈추기](홈 [중지]와 같은 POST /api/server/stop). 상태가 늦어 서버가 409 code "server_running"으로
//     거절해도 같은 줄과 버튼을 보인다(서버를 켠 채 만들기는 2단계 — 스펙 §10)
//   · 진행 줄은 한 줄 — 단계 이름만(서버 이벤트의 같은 뜻 문구를 겹쳐 붙이지 않는다, 3b 후속). 결과는 요청 응답으로: 완료, 또는 서버의 쉬운
//     사유 + '▸ 자세히'(err.tech — 서버 원문). 진행·결과 줄은 role="status"
//   · 바쁜 버튼은 js/busy.js setBusy(포커스를 지킨다). 포커스를 든 버튼이 꺼지거나 숨으면 짝 버튼·글 상자로 옮긴다 — body로 떨어지지 않게
```

character.js — 머리 주석·import:

바꾸기 전:
```js
//     fold — plus the generate button), the "Character concept" card (the text the chat actually uses, one-shot undo) and the
//     saved character profiles at the bottom. main.js calls init/applyConfig/collectConfig; POST /api/character/generate fills
//     the concept textarea.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
```
바꾼 뒤:
```js
//     fold — plus the generate button; in local mode a running server blocks it and a "Pause the server" button stops it), the
//     "Character concept" card (the text the chat actually uses, one-shot undo) and the saved character profiles at the bottom.
//     Progress is one plain line, failures are the server's plain reason with the raw cause in a "Details" fold.
//     main.js calls init/applyConfig/collectConfig; POST /api/character/generate fills the concept textarea.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { isBusy, setBusy } from "../busy.js";
import { fillMore, moreHtml } from "../details.js";
```

character.js — `MATERIAL_MORE`:

바꾸기 전:
```js
let serverRunning = false;   // WS status.running — 생성 버튼 게이트 표시용
let apiMode = false;         // WS status.provider_mode === "api" — API 모드는 서버 게이트 없이 과금 안내만(스펙 4차 §4-3)
```
바꾼 뒤:
```js
// 진행 줄(원문 — 그릴 때 t()) — 서버 이벤트 concept_gen의 진행 단계마다 한 줄. 끝 단계(done·error)는 요청 응답이 알린다
const STAGE_TEXT = { loading: "대화 모델을 불러오는 중… 보통 수십 초 걸립니다", // loc-key
                     generating: "컨셉을 만드는 중…", // loc-key
                     api: "외부 서비스에 요청하는 중…" }; // loc-key
const API_NOTE = "외부 서비스로 만듭니다 — 만들 때마다 쓴 만큼 요금이 나갑니다"; // loc-key
const SERVER_ON_NOTE = "서버가 켜져 있으면 만들 수 없습니다"; // loc-key

let serverRunning = false;   // WS status.running — 로컬 모드 생성 게이트(409 server_running을 받으면 상태 프레임 전에도 참으로 둔다)
let apiMode = false;         // WS status.provider_mode === "api" — API 모드는 서버 게이트 없이 요금 안내만(스펙 4차 §4-3)
let generating = false;      // [컨셉 만들기] 요청이 도는 중 — 진행 이벤트는 이때만 그린다(다른 창이 만든 것은 그 창이 알린다)
let pausedHere = false;      // 이 화면의 [서버 잠시 멈추기]로 서버를 멈췄다 — 다 만든 뒤 홈에서 다시 켜라고 덧붙인다
```

character.js — `failureText`:

바꾸기 전:
```js
/** 탭 DOM을 조립하고 생성 버튼·ws status/concept_gen 이벤트를 배선한다. main.js가 부팅 때 한 번 부른다. */
```
바꾼 뒤:
```js
/** 오류 → 기본 화면 한 줄 — 서버의 쉬운 사유(detail·detail_i18n — 관리 서버에 닿지 못했으면 그 사유). 사유가 없는 응답(본문 없는 500 등)이면
 *  일반 문장 — "POST /api/… → 500" 같은 원문은 '▸ 자세히'로(techLines). */
function failureText(err) {
  return err && (err.detail || Array.isArray(err.detailI18n)) ? tErr(err)
    : t("컨셉을 만들지 못했습니다 — 잠시 뒤 다시 시도해 보세요");
}

/** 오류 → '▸ 자세히' 줄 — 서버 기술 원문(tech·tech_i18n — api.js가 옮긴다), 사유가 없는 응답이면 요청 원문(err.message). 빈 줄은 fillMore가 뺀다. */
function techLines(err) {
  if (!err) return [];
  const lines = [tMsg({ tech: err.tech, tech_i18n: err.techI18n }, "tech")];
  if (!err.detail && !Array.isArray(err.detailI18n) && err.message) lines.push(err.message);
  return lines;
}

/** 탭 DOM을 조립하고 생성 버튼·[서버 잠시 멈추기]·ws status/concept_gen 이벤트를 배선한다. main.js가 부팅 때 한 번 부른다. */
```

character.js — `init`:

바꾸기 전:
```js
        <span id="ch-generate-status" class="muted"></span>
      </div>
```
바꾼 뒤:
```js
        <span id="ch-generate-status" class="muted" role="status"></span>
        <button id="ch-stop-server" hidden>${t("서버 잠시 멈추기")}</button>
      </div>
      ${moreHtml("ch-generate-more")}
```

character.js — `init`:

바꾸기 전:
```js
  const status = document.getElementById("ch-generate-status");
  const concept = document.getElementById("ch-concept");
  const undo = document.getElementById("ch-concept-undo");

  // [이전 글로 되돌리기] — 생성 결과로 덮기 직전의 글을 한 번 되살린다(보고서 U13). 프로그램적 변경이라 dirty를 바로 다시 본다.
```
바꾼 뒤:
```js
  const stopBtn = document.getElementById("ch-stop-server");
  const status = document.getElementById("ch-generate-status");
  const concept = document.getElementById("ch-concept");
  const undo = document.getElementById("ch-concept-undo");
  let gateSig = null;        // 마지막으로 안내 줄을 그린 게이트(막힘·외부 서비스) — 같은 게이트의 상태 프레임은 결과 줄을 덮지 않는다

  /** 진행·결과 한 줄 — css는 muted·log-success·log-error, tech(원문 줄 목록)는 '▸ 자세히'에(없으면 접기를 숨긴다). */
  const say = (text, css = "muted", tech = []) => {
    status.className = css;
    status.textContent = text;
    fillMore("ch-generate-more", tech);
  };

  // [이전 글로 되돌리기] — 생성 결과로 덮기 직전의 글을 한 번 되살린다(보고서 U13). 프로그램적 변경이라 dirty를 바로 다시 본다.
  // 누른 버튼이 숨으므로 포커스는 되돌린 글 상자로(body로 떨어지지 않게)
```

character.js — `init`:

바꾸기 전:
```js
    dirty.recheck();
    status.textContent = t("이전 컨셉으로 되돌렸습니다");
  });

  const API_NOTE = "API 모드: 외부 서비스로 생성합니다(토큰 과금)"; // loc-key
  /** 생성 버튼 활성 여부와 안내 문구를 현재 모드·서버 상태로 다시 계산한다. keepText면 문구는 건드리지 않는다. */
  const refreshGate = (keepText = false) => {
    // 생성 요청 중(busy)에는 status 재수신이 와도 버튼을 다시 켜지 않는다. API 모드는 서버 실행 여부와 무관(스펙 4차 §4-3).
    btn.disabled = (!apiMode && serverRunning) || !!btn.dataset.busy;
    btn.title = "";
    if (btn.dataset.busy || keepText) return;   // keepText: 요청 직후의 완료/실패 문구를 안내로 덮지 않는다
    if (apiMode) status.textContent = t(API_NOTE);
    else if (serverRunning) status.textContent = t("서버 구동 중에는 생성할 수 없습니다 — 서버 정지 후 사용");
    else status.textContent = "";
  };
  /** ws "status" 페이로드에서 running·provider_mode를 읽어 게이트를 갱신한다. */
```
바꾼 뒤:
```js
    concept.focus();
    dirty.recheck();
    say(t("이전 글로 되돌렸습니다"));
  });

  /** 버튼 둘과 안내 줄을 지금 모드·서버 상태로 맞춘다. 로컬 모드에서 서버가 켜져 있으면 [컨셉 만들기]를 끄고 [서버 잠시 멈추기]를 보인다 —
   *  만드는 중에는 바쁨 표시(setBusy)가 맡는다. 포커스를 든 버튼이 꺼지거나 숨으면 짝 버튼으로 옮긴다. 안내 줄은 게이트가 바뀔 때만 다시
   *  쓴다(같은 상태 프레임이 와도 방금 결과 줄을 지우지 않는다 — 화면 낭독기가 같은 글을 다시 읽지 않게). */
  const refreshGate = () => {
    const blocked = !apiMode && serverRunning;
    const btnFocused = document.activeElement === btn;
    const stopFocused = document.activeElement === stopBtn;
    btn.disabled = blocked && !generating;
    stopBtn.hidden = !blocked || generating;
    if (btnFocused && btn.disabled) stopBtn.focus();
    else if (stopFocused && stopBtn.hidden) btn.focus();
    const sig = `${blocked}|${apiMode}`;
    if (generating || sig === gateSig) return;
    gateSig = sig;
    if (blocked) say(t(SERVER_ON_NOTE));
    else if (apiMode) say(t(API_NOTE));
    else say("");
  };
  /** ws "status" 페이로드에서 running·provider_mode를 읽어 게이트를 갱신한다. 서버가 다시 켜지면 '이 화면에서 멈춤' 표시를 거둔다. */
```

character.js — `init`:

바꾸기 전:
```js
    apiMode = payload.provider_mode === "api";
```
바꾼 뒤:
```js
    apiMode = payload.provider_mode === "api";
    if (serverRunning) pausedHere = false;
```

character.js — `init`:

바꾸기 전:
```js
  // 스테이지 문구는 원문 키 — 표시할 때 t(STAGE_TEXT[p.stage] || p.stage)
  const STAGE_TEXT = { loading: "모델 로드 중…(수십 초 걸릴 수 있습니다)", // loc-key
                       generating: "컨셉 생성 중…", // loc-key
                       api: "외부 API 호출 중…", // loc-key
                       done: "완료", error: "실패" }; // loc-key
  on("concept_gen", (p) => {
    const stage = t(STAGE_TEXT[p.stage] || p.stage);
    status.textContent = p.detail ? `${stage} — ${tMsg(p, "detail")}` : stage;
  });

  btn.addEventListener("click", async () => {
    // 다듬어 둔 컨셉을 버튼 한 번에 잃지 않게 — 비어 있지 않으면 먼저 묻는다(보고서 U13)
    if (concept.value.trim() && !window.confirm(t("지금 컨셉을 새로 생성한 글로 바꿉니다.") + "\n"
        + t("생성 뒤 [이전 글로 되돌리기]로 한 번 되돌릴 수 있습니다.") + "\n" + t("계속할까요?"))) return;
    btn.disabled = true; btn.dataset.busy = "1";
    status.textContent = t("요청 중…");
```
바꾼 뒤:
```js
  // 진행 단계 — 이 화면이 요청한 동안만 한 줄로(서버 detail은 같은 뜻이라 붙이지 않는다). 끝 단계는 요청 응답이 알린다
  on("concept_gen", (p) => {
    if (!generating || !p || !Object.prototype.hasOwnProperty.call(STAGE_TEXT, p.stage)) return;
    say(t(STAGE_TEXT[p.stage]));
  });

  // [서버 잠시 멈추기] — 홈 [중지]와 같은 요청(서버가 다 멈출 때까지 기다린다). 바쁜 동안의 누름은 무시하고 포커스는 그대로 둔다
  stopBtn.addEventListener("click", async () => {
    if (isBusy(stopBtn)) return;
    setBusy(stopBtn, true);
    say(t("서버를 멈추는 중…"));
    try {
      await api.post("/api/server/stop");
      pausedHere = true;
      serverRunning = false;     // 멈춤이 끝났다 — 상태 프레임을 기다리지 않고 [컨셉 만들기]를 연다(포커스도 그리로)
      refreshGate();
      say(t("서버를 멈췄습니다 — 이제 [컨셉 만들기]를 누를 수 있습니다. 다 만든 뒤 홈에서 [시작]을 누르세요"));
    } catch (err) {
      say(t("서버를 멈추지 못했습니다 — 홈에서 [중지]를 눌러 보세요"), "log-error", [tErr(err)]);
    } finally {
      setBusy(stopBtn, false);
    }
  });

  btn.addEventListener("click", async () => {
    if (generating || btn.disabled) return;     // 만드는 중의 누름(Enter·Space 포함)은 무시한다
    // 다듬어 둔 컨셉을 버튼 한 번에 잃지 않게 — 비어 있지 않으면 먼저 묻는다(보고서 U13)
    if (concept.value.trim() && !window.confirm(t("지금 '캐릭터 컨셉' 글을 새로 만든 글로 바꿉니다.") + "\n"
        + t("만든 뒤 [이전 글로 되돌리기]로 한 번 되돌릴 수 있습니다.") + "\n" + t("계속할까요?"))) return;
    generating = true;
    setBusy(btn, true);
    say(t("요청 중…"));
```

character.js — `init`:

바꾸기 전:
```js
      status.textContent = t("완료 — 컨셉을 확인하고 왼쪽 아래 [설정 적용]으로 저장하세요");
    } catch (err) {
      // 서버가 준 사유(detail)만 보여준다 — "POST /api/... → 400" 프리픽스는 소음
      status.textContent = t("실패: {0}", tErr(err));
    } finally {
      delete btn.dataset.busy;
      refreshGate(true);      // 버튼 게이트만 갱신 — 결과 문구는 다음 status 프레임까지 남긴다
```
바꾼 뒤:
```js
      say(pausedHere && !apiMode
        ? t("완료 — 아래 '캐릭터 컨셉' 글을 확인하고 왼쪽 아래 [설정 적용]으로 저장한 뒤 홈에서 [시작]을 누르세요")
        : t("완료 — 아래 '캐릭터 컨셉' 글을 확인하고 왼쪽 아래 [설정 적용]으로 저장하세요"), "log-success");
    } catch (err) {
      if (err && err.code === "server_running") {
        serverRunning = true;    // 상태 프레임이 아직 오지 않았다 — 서버 판정을 따른다(다음 상태 프레임이 바로잡는다)
        gateSig = null;          // 아래 refreshGate가 "서버가 켜져 있으면 …" 줄과 [서버 잠시 멈추기]를 그린다
      } else {
        say(failureText(err), "log-error", techLines(err));
      }
    } finally {
      generating = false;
      setBusy(btn, false);
      refreshGate();
```


- [ ] **Step 5: `busy.js` 머리 주석 — 부르는 곳**

5b가 같은 머리 주석의 '부르는 곳' 줄을 고쳤으므로 그 줄은 건드리지 않고 바로 아래 "아무것도 import하지 않는다." 줄 앞에 한 줄을 넣는다(Edit 도구).

busy.js — 머리 주석:

바꾸기 전:
```js
// 아무것도 import하지 않는다.
```
바꾼 뒤:
```js
// 탭별 기본 화면 5c부터 tabs/character.js([컨셉 만들기]·[서버 잠시 멈추기])도 부른다.
// 아무것도 import하지 않는다.
```


- [ ] **Step 6: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5c_task2.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "대화 모델을 불러오는 중… 보통 수십 초 걸립니다",
    "ctx": "",
    "en": "Loading the chat model... this usually takes a few dozen seconds"
  },
  {
    "ko": "만든 뒤 [이전 글로 되돌리기]로 한 번 되돌릴 수 있습니다.",
    "ctx": "",
    "en": "Afterwards you can undo it once with [Restore previous text]."
  },
  {
    "ko": "서버 잠시 멈추기",
    "ctx": "",
    "en": "Pause the server"
  },
  {
    "ko": "서버가 켜져 있으면 만들 수 없습니다",
    "ctx": "",
    "en": "Can't create one while the server is running"
  },
  {
    "ko": "서버를 멈추는 중…",
    "ctx": "",
    "en": "Stopping the server..."
  },
  {
    "ko": "서버를 멈추지 못했습니다 — 홈에서 [중지]를 눌러 보세요",
    "ctx": "",
    "en": "Couldn't stop the server - try [Stop] on Home"
  },
  {
    "ko": "서버를 멈췄습니다 — 이제 [컨셉 만들기]를 누를 수 있습니다. 다 만든 뒤 홈에서 [시작]을 누르세요",
    "ctx": "",
    "en": "The server is stopped - you can press [Create concept] now. When you're done, press [Start] on Home"
  },
  {
    "ko": "완료 — 아래 '캐릭터 컨셉' 글을 확인하고 왼쪽 아래 [설정 적용]으로 저장하세요",
    "ctx": "",
    "en": "Done - check the 'Character concept' text below and save it with [Apply settings] at the bottom left"
  },
  {
    "ko": "완료 — 아래 '캐릭터 컨셉' 글을 확인하고 왼쪽 아래 [설정 적용]으로 저장한 뒤 홈에서 [시작]을 누르세요",
    "ctx": "",
    "en": "Done - check the 'Character concept' text below, save it with [Apply settings] at the bottom left, then press [Start] on Home"
  },
  {
    "ko": "외부 서비스로 만듭니다 — 만들 때마다 쓴 만큼 요금이 나갑니다",
    "ctx": "",
    "en": "Made with the external service - each time costs what it uses"
  },
  {
    "ko": "외부 서비스에 요청하는 중…",
    "ctx": "",
    "en": "Asking the external service..."
  },
  {
    "ko": "이전 글로 되돌렸습니다",
    "ctx": "",
    "en": "Restored the previous text"
  },
  {
    "ko": "지금 '캐릭터 컨셉' 글을 새로 만든 글로 바꿉니다.",
    "ctx": "",
    "en": "The current 'Character concept' text will be replaced with the new one."
  },
  {
    "ko": "컨셉을 만드는 중…",
    "ctx": "",
    "en": "Creating the concept..."
  },
  {
    "ko": "컨셉을 만들지 못했습니다 — 잠시 뒤 다시 시도해 보세요",
    "ctx": "",
    "en": "Couldn't create the concept - please try again in a moment"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 7: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — `140 passed`

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_routes_character.py tests/manager/test_concept_gen.py -q -p no:cacheprovider`
Expected: PASS(서버는 그대로 — 409 본문의 `code`·`tech`·`tech_i18n` 계약을 이 두 파일이 지킨다)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): Node 문법 검사 — `tabs/character.js`·`api.js`·`busy.js`.

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/api.js OpenMascotAI_Server/Ui/web/js/tabs/character.js OpenMascotAI_Server/Ui/web/js/busy.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): [컨셉 만들기] — 진행 한 줄, 쉬운 실패와 '▸ 자세히'(api.js가 오류의 tech 전달), 서버가 켜져 있으면(상태·409 server_running) [서버 잠시 멈추기], 바쁜 버튼·숨는 버튼 포커스 지키기, 요금 안내 쉬운 말

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 3: '저장해 둔 캐릭터(프로필)' 카드 — 용어 사전대로의 열 이름, 사용자 데이터 표시, 늦은 응답·다시 그리기·포커스, 서버 프로필 문구

지금 프로필 카드는 제목 '캐릭터 프로필', 열 '참조 음성'·'LoRA'(금지어 — 단독 표기), 말투 칸은 파일 이름 그대로("lucia-gemma4_31b.lora.gguf" — 금지어 '.gguf'·'lora'), 안내 한 줄에도 '참조 음성·LoRA'가 있다. 목록 실패는 "프로필 목록을 불러오지 못했습니다: DB를 열 수 없어 …"(서버 문구에 'DB'), 요청 중에는 카드의 버튼을 모두 `disabled`로 꺼 포커스를 잃고, 지운 뒤 표를 통째로 다시 그려 포커스가 body로 떨어진다. 불러오기 경고 "LoRA 파일이 없어 LoRA 설정은 그대로 둡니다 — …"·"설정을 DB에 저장하지 못했습니다 — …"는 사이드바 알림(기본 화면)에 그대로 나온다.

바꾼 뒤(스펙 §4-5, 3b 후속 — 서버 프로필 문구는 3b가 일부러 남겨 둔 것):
- 제목 '저장해 둔 캐릭터(프로필)', 안내 "캐릭터 이름·컨셉·컨셉 재료·내 이름·캐릭터 목소리·캐릭터 말투(LoRA)를 캐릭터마다 이름 붙여 저장해 두고 골라 씁니다. 저장은 지금 적용된 설정으로 합니다."
- 열 이름 이름·캐릭터 이름·컨셉·목소리("감정 N개 바꿈"/"기본 목소리")·캐릭터 말투(LoRA)·저장 시각·작업. 말투 칸은 5a의 `lora_names.js` `loraLabel`(받은 것은 캐릭터 이름, 직접 넣은 것은 확장자를 뺀 이름 — 원래 경로는 풍선 도움말).
- 사용자 데이터 칸(프로필 이름·캐릭터 이름·컨셉 앞부분·말투 이름)은 `data-user-text`(기본 화면 글 검사에서 뺀다 — 프로필 이름 옆 '사용 중' 표시는 빼지 않는다).
- 목록은 탭을 열 때마다 다시 읽는다(요청 번호로 늦게 온 앞 응답은 버린다). 내용이 같으면 다시 그리지 않는다(서명). 다시 그리면 포커스를 그 자리 행의 버튼으로 — 새 공용 모듈 `js/row_focus.js`(지운 행이면 다음 행의 같은 동작 버튼, 행이 없으면 카드 제목). 기억 탭(Task 4)도 같은 모듈을 쓴다.
- 목록을 못 읽으면 "저장해 둔 캐릭터 목록을 불러오지 못했습니다 — 잠시 뒤 이 탭을 다시 열어 보세요" + '▸ 자세히'(서버 사유). 저장·불러오기·삭제 실패 알림의 사유는 서버의 사람 말 그대로, 사유 없는 응답이면 "관리 서버가 처리하지 못했습니다 — 잠시 뒤 다시 해 보세요"(요청 원문 "POST … → 500"을 기본 화면에 내지 않는다).
- 누른 버튼만 바쁨 표시(`setBusy` — 포커스 유지). 확인 창(브라우저 기본 창)은 글만 용어 사전대로("캐릭터 목소리"·"캐릭터 말투(LoRA)"·"서버를 다시 시작해야 …"·"지금 다시 시작할까요?").
- 서버: 프로필 데이터 파일 오류 "데이터 파일을 열지 못해 저장해 둔 캐릭터를 다루지 못했습니다 — 잠시 뒤 다시 해 보세요"(`routes/character.py`), 불러오기 경고 "캐릭터 말투(LoRA) 파일이 없어 캐릭터 말투는 그대로 둡니다 — {0}"(`profile_service.py`). 두 파일의 화면 문구 전부를 기본 화면 문구 게이트가 본다(새 테스트).

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/row_focus.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js` (머리 주석·import, 상태 값, `reasonOf`, `cardHtml`, `init`, `withBusy`, `refresh`, `renderList`, 저장·불러오기·삭제의 사유와 확인 창 글)
- Modify: `OpenMascotAI_Server/Ui/web/js/lora_names.js` · `OpenMascotAI_Server/Ui/web/js/busy.js` (머리 주석 — 부르는 곳)
- Modify: `OpenMascotAI_Server/Core/manager/routes/character.py` (`_db_error`)
- Modify: `OpenMascotAI_Server/Core/manager/profile_service.py` (`load_changes` 경고)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`, `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`, `OpenMascotAI_Server/tests/manager/test_routes_profiles.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_routes_profiles.py` — 불러오기 경고 틀(Edit 도구):

test_routes_profiles.py — `test_load_skips_missing_lora_and_reference_audio_with_warnings`:

바꾸기 전:
```python
    assert "LoRA 파일이 없어 LoRA 설정은 그대로 둡니다 — {0}" in tpls
```
바꾼 뒤:
```python
    assert "캐릭터 말투(LoRA) 파일이 없어 캐릭터 말투는 그대로 둡니다 — {0}" in tpls   # 용어 사전(탭별 기본 화면 5c)
```


`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` 끝에 서버 프로필 문구 게이트를 덧붙인다(Edit 도구 — `_file_keys`·`_check`는 이 파일에 이미 있다. 5b가 끝에 덧붙인 구역이 있으면 그 뒤에):

test_basic_view_copy.py 끝에 덧붙인다:

```python


# ── 캐릭터 탭 '저장해 둔 캐릭터(프로필)'(스펙 2026-10-13 control-panel-ui §4-5) — 서버 프로필 문구 ─────────────────────────────
# 프로필 목록·저장·불러오기·삭제의 사유와 불러오기 경고는 기본 화면(목록 줄·사이드바 알림)에 그대로 보인다 — 두 파일의 화면 문구 전부를 본다.
PROFILE_SERVER_FILES = ("Core/manager/routes/character.py", "Core/manager/profile_service.py")


def test_character_profile_server_strings_have_no_dev_terms():
    """저장해 둔 캐릭터(프로필) 서버 문구에 금지어가 없다 — 한국어·영어(예전 'DB를 열 수 없어 …'·'LoRA 파일이 없어 LoRA 설정은 …')."""
    problems = []
    for rel in PROFILE_SERVER_FILES:
        keys = _file_keys(rel)
        assert keys, f"{rel}: 화면 문구를 하나도 못 찾음 — 경로·추출 규칙 확인"
        problems += [p for k in sorted(keys) for p in _check(rel, k)]
    assert not problems, "\n".join(problems)
```


`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 새 계약 `test_saved_character_profiles_card_follows_the_glossary_and_keeps_focus`를 덧붙인다(Edit 도구):

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_saved_character_profiles_card_follows_the_glossary_and_keeps_focus():
    """'저장해 둔 캐릭터(프로필)' 카드(스펙 2026-10-13 control-panel-ui §4-5, 3b 후속) — 제목, 열 이름은 용어 사전대로(참조 음성 → 목소리,
    LoRA → 캐릭터 말투(LoRA)), 말투 칸은 lora_names.js 이름(받은 것은 캐릭터 이름 — 원래 경로는 풍선), 사용자 데이터 칸(이름·캐릭터 이름·컨셉·
    말투 이름)은 data-user-text. 목록은 탭을 열 때 다시 읽고(요청 번호로 늦은 응답은 버린다) 내용이 같으면 다시 그리지 않으며(서명), 다시
    그려도 포커스는 그 자리 행의 버튼(js/row_focus.js — 없으면 카드 제목)으로. 못 읽으면 쉬운 한 줄과 '▸ 자세히'(서버 사유) — 요청 원문
    ("POST … → 500")은 기본 화면에 내지 않는다(reasonOf). 누른 버튼은 바쁨 표시(js/busy.js — disabled가 아니다)."""
    pf = _read("tabs/character/profiles.js")
    card = _fn_body(pf, "export function cardHtml(")
    for needle in ('<h3 id="ch-profiles-title">${t("저장해 둔 캐릭터(프로필)")}</h3>', 'moreHtml("ch-profile-more")',
                   't("캐릭터 이름·컨셉·컨셉 재료·내 이름·캐릭터 목소리·캐릭터 말투(LoRA)를 캐릭터마다 이름 붙여 저장해 두고 골라 씁니다. '
                   '저장은 지금 적용된 설정으로 합니다.")'):
        assert needle in card, f"cardHtml: {needle} 누락"
    render = _fn_body(pf, "function renderList(")
    assert '[t("이름"), t("캐릭터 이름"), t("컨셉"), t("목소리"), t("캐릭터 말투(LoRA)"), t("저장 시각"), t("작업")]' in render
    for needle in ("if (sig === listSig) return;", "const mark = rememberFocus(list);", 'name.dataset.userText = "";',
                   'cell(p.character_name || "—", p.character_name || "", true);', 'cell(loraLabel(p.lora_path) || "—", p.lora_path || "", true);',
                   't("감정 {0}개 바꿈", refs)', 'load.dataset.act = "load";', 'del.dataset.act = "delete";', "tr.dataset.row = String(p.name);"):
        assert needle in render, f"renderList: {needle} 누락"
    assert render.count('restoreFocus(list, mark, document.getElementById("ch-profiles-title"));') == 2, \
        "빈 목록·표 두 갈래 모두 포커스를 돌려준다(없으면 카드 제목)"
    refresh = _fn_body(pf, "async function refresh(")
    assert refresh.index("const seq = ++listSeq;") < refresh.index('api.get("/api/character-profiles")')
    assert refresh.count("if (seq !== listSeq) return;") == 2, "늦게 온 성공·실패 응답 모두 버린다"
    assert 'fillMore("ch-profile-more", [reasonOf(err)])' in refresh and 'fillMore("ch-profile-more", [])' in refresh
    init = _fn_body(pf, "export function init(")
    assert '"oma:tab-shown"' in init and 'e.detail.tab === "character"' in init, "탭을 열 때 다시 읽는다"
    busy = _fn_body(pf, "async function withBusy(")
    assert "setBusy(button, true);" in busy and "setBusy(button, false);" in busy and ".disabled" not in busy
    for needle in ('t("프로필 저장 실패: {0}", reasonOf(err))', 't("프로필 저장 실패: {0}", reasonOf(err2))',
                   't("프로필 불러오기 실패: {0}", reasonOf(err))', 't("프로필 삭제 실패: {0}", reasonOf(err))'):
        assert needle in pf, f"profiles.js: {needle} 누락 — 사유는 reasonOf(요청 원문 대신 일반 문장)"
    for old in ("참조 음성", '"LoRA"', "LoRA를", "baseName(", "메인 서버", "설정을 DB에", 't("캐릭터 프로필")', "b.disabled = true"):
        assert old not in pf, f"profiles.js에 옛 문구·방식 {old!r}"
    rf = _read("row_focus.js")
    assert "import " not in rf, "row_focus.js는 아무것도 import하지 않는다"
    for needle in ("export function rememberFocus(", "export function restoreFocus(", 'el.closest("tr[data-row]")',
                   "if (now && now !== document.body && document.contains(now)) return;", 'tr.querySelectorAll("button[data-act]")',
                   "buttons.find((b) => b.dataset.act === act && usable(b)) || buttons.find(usable)"):
        assert needle in rf, f"row_focus.js: {needle} 누락"
    assert "tabs/character/profiles.js('저장해 둔 캐릭터' 표의 캐릭터 말투 칸)" in _read("lora_names.js"), "lora_names.js 부르는 곳"
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_basic_view_copy.py tests/manager/test_routes_profiles.py tests/manager/test_web_ui_static.py -k "character_profile_server_strings or load_skips_missing_lora or saved_character_profiles_card" -q -p no:cacheprovider`
Expected: FAIL — `3 failed, 166 deselected`(서버 문구에 'DB'·'LoRA' 단독과 빠진 번역, 옛 경고 틀, 프로필 카드 제목·열 이름·`row_focus.js`가 없다)

- [ ] **Step 3: 공용 `row_focus.js` 만들기**

`OpenMascotAI_Server/Ui/web/js/row_focus.js`(Write 도구):

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/row_focus.js
// 표를 다시 그려도 키보드 포커스를 잃지 않게(탭별 기본 화면 5c — 포커스를 든 버튼이 표째 바뀌면 포커스가 body로 떨어진다). 행(tr[data-row])의
// 동작 버튼(button[data-act])이나 행 안 입력 칸에 포커스가 있으면 다시 그리기 전에 그 행 키·동작·행 순서를 기억하고(rememberFocus), 다시 그린
// 뒤 같은 행의 같은 동작 → 그 행의 다른 쓸 수 있는 버튼 → 같은 자리의 행(지운 행이면 다음 행, 맨 끝이었으면 마지막 행) → 대신 받을 요소(카드
// 제목 등) 순으로 돌려준다(restoreFocus). 그사이 포커스가 다른 곳으로 옮겨 갔으면(사용자가 옮겼으면) 건드리지 않는다. 행 키는 비교에만 쓰고
// 선택자에 넣지 않는다(서버 글이 들어 있을 수 있다).
// 부르는 곳: tabs/character/profiles.js(저장해 둔 캐릭터 표), tabs/memory.js(기억 목록·대화 목록 표). 아무것도 import하지 않는다.
// EN: Keeps keyboard focus across a table redraw — remembers the focused row control (tr[data-row], button[data-act]) before the
//     redraw and moves focus back to the same action, another usable button of that row, the row now at that position, or a
//     fallback element (the card heading). Leaves focus alone when it already moved somewhere else.
// ──────────────────────────────────────────────────────────────────────────────

/** root 안 행(tr[data-row])에 포커스가 있으면 {row, act, index}(행 키·동작 이름·행 순서), 없으면 null — 다시 그리기 전에 부른다. */
export function rememberFocus(root) {
  const el = document.activeElement;
  if (!root || !el || !root.contains(el)) return null;
  const tr = el.closest("tr[data-row]");
  if (!tr) return null;
  const rows = Array.from(root.querySelectorAll("tr[data-row]"));
  return { row: tr.dataset.row, act: el.dataset.act || "", index: rows.indexOf(tr) };
}

/** 포커스를 받을 수 있는 버튼인가 — 꺼지지 않았고 화면에 있다. */
function usable(btn) {
  return Boolean(btn) && !btn.disabled && btn.getClientRects().length > 0;
}

/** 행 안에서 포커스를 받을 버튼 — 같은 동작, 그것이 없거나 꺼졌으면 그 행의 다른 쓸 수 있는 동작 버튼(없으면 null). */
function buttonIn(tr, act) {
  const buttons = Array.from(tr.querySelectorAll("button[data-act]"));
  return buttons.find((b) => b.dataset.act === act && usable(b)) || buttons.find(usable) || null;
}

/** 다시 그린 뒤 — mark(rememberFocus의 값)가 있고 포커스가 떨어졌으면(body 또는 문서 밖) 같은 행 → 같은 자리 행 → fallback 순으로 준다.
 *  fallback이 원래 포커스를 받지 못하는 요소(제목)면 tabindex="-1"을 단다. */
export function restoreFocus(root, mark, fallback = null) {
  if (!mark || !root) return;
  const now = document.activeElement;
  if (now && now !== document.body && document.contains(now)) return;
  const rows = Array.from(root.querySelectorAll("tr[data-row]"));
  let target = null;
  const same = rows.find((tr) => tr.dataset.row === mark.row);
  if (same) target = buttonIn(same, mark.act);
  if (!target && rows.length) target = buttonIn(rows[Math.min(Math.max(mark.index, 0), rows.length - 1)], mark.act);
  target = target || fallback;
  if (!target) return;
  if (!target.matches("button, input, select, textarea, a[href]") && !target.hasAttribute("tabindex")) {
    target.setAttribute("tabindex", "-1");
  }
  target.focus();
}
```


- [ ] **Step 4: `profiles.js` — 카드·표·사유·포커스**

머리 주석·import(`busy.js`·`details.js`·`lora_names.js`·`row_focus.js`), 요청 번호·서명 상태 값, 새 `reasonOf`, `cardHtml`(제목·안내·'▸ 자세히' 자리), `init`(탭을 열 때 다시 읽기), `withBusy`(누른 버튼만 바쁨), `refresh`(요청 번호·실패 줄), `renderList`(서명·열 이름·사용자 데이터·동작 이름·포커스), 저장·불러오기·삭제의 사유와 확인 창 글을 고친다(Edit 도구, 위에서 아래 순서).

profiles.js — 머리 주석·import:

바꾸기 전:
```js
// 캐릭터 탭 맨 위 "캐릭터 프로필" 카드(보고서 F16 1단계) — 설명서 server/character.md "캐릭터 프로필" 절의 화면.
//   · 목록: GET /api/character-profiles → 표(이름·사용 중·캐릭터 이름·컨셉 앞부분·참조 음성을 바꾼 감정 수·LoRA·저장 시각)와
//     행마다 [불러오기]·[삭제]. 개수/상한(max — 50)을 제목 옆에 보인다.
//   · [프로필로 저장]: 서버는 "지금 적용된" 설정으로 저장한다 — 프로필 몫(PROFILE_KEYS)에 적용하지 않은 변경이 있으면 먼저
//     [설정 적용]을 안내하고 그래도 저장할지 묻는다. 같은 이름이면 409 code "exists" → 덮어쓸지 묻고 overwrite: true로 다시.
//     꽉 차면(409 full)·이름이 잘못되면(400) 서버의 사람 말 사유.
//   · [불러오기]: 무엇이 바뀌는지 묻고(미적용 변경은 사라진다는 안내 포함) POST /load → 경고(없는 LoRA·쓸 수 없는 참조 음성)를
//     모아 두고, 실행 중이고 재시작이 필요하면 [지금 재시작]할지 묻는다(POST /api/server/restart — 불러오기 자체는 재시작하지
//     않는다). 끝나면 페이지를 새로 읽어 모든 탭 폼을 저장된 설정으로 다시 채운다(reload.js — 결과·경고는 사이드바 알림으로).
//   · [삭제]: 확인 뒤 DELETE ?name=. 지금 설정은 그대로다.
//   · 이름·컨셉·경로는 서버 문자열이라 textContent·title로만 넣는다. 요청은 busy로 한 번에 하나.
// 부르는 곳: tabs/character.js(cardHtml을 탭 맨 위에 넣고 init을 부른다).
// EN: Character-profile card at the top of the Character tab — list with "in use" marks, save the applied settings under a
//     name (asks to Apply first when profile fields have unapplied edits; confirms overwrite on 409 "exists"), load with a
//     confirm, warnings and an optional restart, then reload the page; delete with a confirm.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import * as dirty from "../../dirty.js";
import { notify } from "../../notice.js";
import { reloadPage } from "../../reload.js";
```
바꾼 뒤:
```js
// 캐릭터 탭 맨 아래 '저장해 둔 캐릭터(프로필)' 카드(보고서 F16 1단계, 스펙 2026-10-13 control-panel-ui §4-5) — 설명서 server/character.md
// "캐릭터 프로필" 절의 화면.
//   · 목록: GET /api/character-profiles → 표(이름·사용 중·캐릭터 이름·컨셉 앞부분·목소리(바꾼 감정 수)·캐릭터 말투(LoRA)·저장 시각 — 열 이름은
//     용어 사전대로)와 행마다 [불러오기]·[삭제]. 개수/상한(max — 50)을 제목 옆에 보인다. 이름·캐릭터 이름·컨셉·말투 이름 칸은 사용자 데이터
//     (data-user-text — 기본 화면 글 검사에서 뺀다). 말투 이름은 lora_names.js(받은 것은 캐릭터 이름, 원래 파일 경로는 풍선 도움말).
//     목록은 탭을 열 때마다 다시 읽고(요청 번호로 늦은 응답은 버린다), 내용이 같으면 다시 그리지 않는다(서명). 못 읽으면 그 자리에 쉬운
//     한 줄과 '▸ 자세히'(서버 사유).
//   · [프로필로 저장]: 서버는 "지금 적용된" 설정으로 저장한다 — 프로필 몫(PROFILE_KEYS)에 적용하지 않은 변경이 있으면 먼저
//     [설정 적용]을 안내하고 그래도 저장할지 묻는다. 같은 이름이면 409 code "exists" → 덮어쓸지 묻고 overwrite: true로 다시.
//     꽉 차면(409 full)·이름이 잘못되면(400) 서버의 사람 말 사유.
//   · [불러오기]: 무엇이 바뀌는지 묻고(미적용 변경은 사라진다는 안내 포함) POST /load → 경고(없는 캐릭터 말투·쓸 수 없는 목소리 파일)를
//     모아 두고, 실행 중이고 재시작이 필요하면 지금 다시 시작할지 묻는다(POST /api/server/restart — 불러오기 자체는 재시작하지
//     않는다). 끝나면 페이지를 새로 읽어 모든 탭 폼을 저장된 설정으로 다시 채운다(reload.js — 결과·경고는 사이드바 알림으로).
//   · [삭제]: 확인 뒤 DELETE ?name=. 지금 설정은 그대로다. 표를 다시 그려도 포커스는 그 자리 행의 버튼으로(row_focus.js — body로 떨어지지 않게).
//   · 이름·컨셉·경로는 서버 문자열이라 textContent·title로만 넣는다. 요청은 busy로 한 번에 하나, 누른 버튼은 바쁨 표시(js/busy.js — 포커스 유지).
//   · 확인 창은 아직 브라우저 기본 창이다(패널 안 창은 다음 단계 — 스펙 §5-1) — 글만 용어 사전대로.
// 부르는 곳: tabs/character.js(cardHtml을 탭 맨 아래에 넣고 init을 부른다).
// EN: Saved character profiles card at the bottom of the Character tab — list with "in use" marks (voice and character-style
//     columns named as in the glossary, user data marked data-user-text, re-read when the tab is shown and redrawn only when it
//     changed, focus kept across redraws), save the applied settings under a name (asks to Apply first when profile fields have
//     unapplied edits; confirms overwrite on 409 "exists"), load with a confirm, warnings and an optional restart, then reload
//     the page; delete with a confirm.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { setBusy } from "../../busy.js";
import { fillMore, moreHtml } from "../../details.js";
import * as dirty from "../../dirty.js";
import { loraLabel } from "../../lora_names.js";
import { notify } from "../../notice.js";
import { reloadPage } from "../../reload.js";
import { rememberFocus, restoreFocus } from "../../row_focus.js";
```

profiles.js — `busy`:

바꾸기 전:
```js
let busy = false;            // 요청 하나가 도는 중 — 더블클릭·연타로 같은 요청이 겹치지 않게
```
바꾼 뒤:
```js
let busy = false;            // 요청 하나가 도는 중 — 더블클릭·연타로 같은 요청이 겹치지 않게
let listSeq = 0;             // 목록 요청 번호 — 늦게 온 앞 응답이 새 목록을 덮지 않게
let listSig = null;          // 마지막으로 그린 목록의 서명 — 같으면 다시 그리지 않는다(포커스·화면 낭독 위치를 지킨다)
```

profiles.js — `cardHtml`:

바꾸기 전:
```js
/** 카드 HTML — 제목·개수, 안내 한 줄, 이름 칸·[프로필로 저장], 목록 자리. 고정 문구뿐(목록은 refresh가 DOM으로 그린다). */
export function cardHtml() {
  return `
    <div class="card" id="ch-profiles">
      <div class="row card-head"><h3>${t("캐릭터 프로필")}</h3><span id="ch-profile-count" class="muted"></span></div>
      <div class="muted">${t("캐릭터마다 이름·컨셉·캐릭터 정보·사용자 이름·참조 음성·LoRA를 이름 붙여 저장해 두고 골라 씁니다. 저장은 지금 적용된 설정으로 합니다.")}</div>
```
바꾼 뒤:
```js
/** 오류 → 사유 한 줄 — 서버의 사람 말 사유(detail·detail_i18n — 관리 서버에 닿지 못했으면 그 사유). 사유 없는 응답이면 일반 문장
 *  ("POST /api/… → 500" 같은 요청 원문을 기본 화면에 내지 않는다). */
function reasonOf(err) {
  return err && (err.detail || Array.isArray(err.detailI18n)) ? tErr(err) : t("관리 서버가 처리하지 못했습니다 — 잠시 뒤 다시 해 보세요");
}

/** 카드 HTML — 제목·개수, 안내 한 줄, 이름 칸·[프로필로 저장], 목록 자리, 목록을 못 읽었을 때의 '▸ 자세히'. 고정 문구뿐(목록은 refresh가 그린다). */
export function cardHtml() {
  return `
    <div class="card" id="ch-profiles">
      <div class="row card-head"><h3 id="ch-profiles-title">${t("저장해 둔 캐릭터(프로필)")}</h3><span id="ch-profile-count" class="muted"></span></div>
      <div class="muted">${t("캐릭터 이름·컨셉·컨셉 재료·내 이름·캐릭터 목소리·캐릭터 말투(LoRA)를 캐릭터마다 이름 붙여 저장해 두고 골라 씁니다. 저장은 지금 적용된 설정으로 합니다.")}</div>
```

profiles.js — `init`:

바꾸기 전:
```js
    </div>`;
}

/** 버튼을 배선하고 목록을 처음 읽는다. character.js init이 cardHtml을 그린 뒤 한 번 부른다. */
export function init() {
  document.getElementById("ch-profile-save").addEventListener("click", () => withBusy(saveProfile));
  document.getElementById("ch-profile-name").addEventListener("keydown", (e) => {
    if (e.key === "Enter" && !e.isComposing) { e.preventDefault(); withBusy(saveProfile); }
```
바꾼 뒤:
```js
      ${moreHtml("ch-profile-more")}
    </div>`;
}

/** 버튼을 배선하고 목록을 처음 읽는다. character.js init이 cardHtml을 그린 뒤 한 번 부른다. 탭을 열 때마다 다시 읽는다. */
export function init() {
  const save = document.getElementById("ch-profile-save");
  save.addEventListener("click", () => withBusy(save, saveProfile));
  document.getElementById("ch-profile-name").addEventListener("keydown", (e) => {
    if (e.key === "Enter" && !e.isComposing) { e.preventDefault(); withBusy(save, saveProfile); }
  });
  // 다른 창·캐릭터 앱에서 바뀌었을 수 있다 — 탭을 열 때 다시 읽는다(내용이 같으면 다시 그리지 않는다)
  window.addEventListener("oma:tab-shown", (e) => {
    if (e.detail && e.detail.tab === "character" && !busy) refresh();
```

profiles.js — `withBusy`:

바꾸기 전:
```js
/** 요청 하나를 busy로 감싼다 — 진행 중이면 무시하고, 끝날 때까지 카드의 버튼을 잠근다. */
async function withBusy(fn) {
  if (busy) return;
  busy = true;
  const buttons = document.querySelectorAll("#ch-profiles button");
  buttons.forEach((b) => { b.disabled = true; });
```
바꾼 뒤:
```js
/** 요청 하나를 busy로 감싼다 — 진행 중이면 무시하고, 끝날 때까지 누른 버튼에 바쁨 표시(포커스는 그대로 — js/busy.js). */
async function withBusy(button, fn) {
  if (busy) return;
  busy = true;
  setBusy(button, true);
```

profiles.js — `withBusy`:

바꾸기 전:
```js
    document.querySelectorAll("#ch-profiles button").forEach((b) => { b.disabled = false; });
  }
}

/** GET /api/character-profiles로 목록을 다시 읽어 그린다. 실패(DB를 열 수 없음 등)는 목록 자리에 사유만 보인다. */
```
바꾼 뒤:
```js
    setBusy(button, false);
  }
}

/** GET /api/character-profiles로 목록을 다시 읽어 그린다. 실패(데이터 파일을 열 수 없음 등)는 목록 자리에 쉬운 한 줄과 '▸ 자세히'(사유).
 *  늦게 온 앞 요청의 응답은 버린다(listSeq). */
```

profiles.js — `refresh`:

바꾸기 전:
```js
  if (!list || !count) return;
```
바꾼 뒤:
```js
  if (!list || !count) return;
  const seq = ++listSeq;
```

profiles.js — `refresh`:

바꾸기 전:
```js
    count.textContent = "";
    list.replaceChildren(messageLine(t("프로필 목록을 불러오지 못했습니다: {0}", tErr(err))));
    return;
  }
```
바꾼 뒤:
```js
    if (seq !== listSeq) return;
    count.textContent = "";
    listSig = null;
    list.replaceChildren(messageLine(t("저장해 둔 캐릭터 목록을 불러오지 못했습니다 — 잠시 뒤 이 탭을 다시 열어 보세요")));
    fillMore("ch-profile-more", [reasonOf(err)]);
    return;
  }
  if (seq !== listSeq) return;
  fillMore("ch-profile-more", []);
```

profiles.js — `baseName`:

바꾸기 전:
```js
/** 경로의 파일 이름(구분자 / \ 둘 다) — 없으면 "". */
function baseName(path) {
  const parts = String(path || "").split(/[\\/]/);
  return parts[parts.length - 1] || "";
}

/** 프로필 표를 그린다 — 행마다 [불러오기]·[삭제](aria-label에 프로필 이름). 서버 문자열은 textContent·title로만. */
function renderList(profiles) {
  const list = document.getElementById("ch-profile-list");
  if (!profiles.length) {
    list.replaceChildren(messageLine(t("저장된 프로필이 없습니다. 위에 이름을 적고 [프로필로 저장]을 누르세요.")));
```
바꾼 뒤:
```js
/** 프로필 표를 그린다 — 행마다 [불러오기]·[삭제](aria-label에 프로필 이름). 서버 문자열은 textContent·title로만, 사용자 데이터 칸은
 *  data-user-text. 내용이 지난번과 같으면 그대로 두고, 다시 그리면 포커스를 그 자리 행의 버튼(없으면 카드 제목)으로 돌려준다. */
function renderList(profiles) {
  const list = document.getElementById("ch-profile-list");
  const sig = JSON.stringify(profiles);
  if (sig === listSig) return;
  listSig = sig;
  const mark = rememberFocus(list);
  if (!profiles.length) {
    list.replaceChildren(messageLine(t("저장된 프로필이 없습니다. 위에 이름을 적고 [프로필로 저장]을 누르세요.")));
    restoreFocus(list, mark, document.getElementById("ch-profiles-title"));
```

profiles.js — `renderList`:

바꾸기 전:
```js
  for (const h of [t("이름"), t("캐릭터 이름"), t("컨셉"), t("참조 음성"), "LoRA", t("저장 시각"), t("작업")]) {
```
바꾼 뒤:
```js
  for (const h of [t("이름"), t("캐릭터 이름"), t("컨셉"), t("목소리"), t("캐릭터 말투(LoRA)"), t("저장 시각"), t("작업")]) {
```

profiles.js — `renderList`:

바꾸기 전:
```js
    const nameCell = tr.insertCell();
    nameCell.textContent = p.name;
    nameCell.title = p.name;
```
바꾼 뒤:
```js
    tr.dataset.row = String(p.name);
    const nameCell = tr.insertCell();
    const name = document.createElement("span");
    name.dataset.userText = "";
    name.textContent = p.name;
    nameCell.title = p.name;
    nameCell.appendChild(name);
```

profiles.js — `renderList`:

바꾸기 전:
```js
    const cell = (text, title) => { const td = tr.insertCell(); td.textContent = text; if (title) td.title = title; return td; };
    cell(p.character_name || "—", p.character_name || "");
    cell(p.concept_preview || "—", p.concept_chars ? t("{0}자 — {1}", p.concept_chars, p.concept_preview) : "");
    const refs = Array.isArray(p.ref_audio) ? p.ref_audio.length : 0;
    cell(refs ? t("감정 {0}개", refs) : t("기본 목소리"), refs ? p.ref_audio.join(", ") : "");
    cell(baseName(p.lora_path) || "—", p.lora_path || "");
```
바꾼 뒤:
```js
    /** 칸 하나 — userText면 사용자 데이터(기본 화면 글 검사에서 뺀다). */
    const cell = (text, title, userText = false) => {
      const td = tr.insertCell();
      td.textContent = text;
      if (title) td.title = title;
      if (userText) td.dataset.userText = "";
      return td;
    };
    cell(p.character_name || "—", p.character_name || "", true);
    cell(p.concept_preview || "—", p.concept_chars ? t("{0}자 — {1}", p.concept_chars, p.concept_preview) : "", true);
    const refs = Array.isArray(p.ref_audio) ? p.ref_audio.length : 0;
    cell(refs ? t("감정 {0}개 바꿈", refs) : t("기본 목소리"), refs ? p.ref_audio.join(", ") : "");
    cell(loraLabel(p.lora_path) || "—", p.lora_path || "", true);
```

profiles.js — `renderList`:

바꾸기 전:
```js
    load.textContent = t("불러오기");
    load.setAttribute("aria-label", t("'{0}' 불러오기", p.name));
    load.addEventListener("click", () => withBusy(() => loadProfile(p.name)));
    const del = document.createElement("button");
    del.className = "danger";
    del.textContent = t("삭제");
    del.setAttribute("aria-label", t("'{0}' 삭제", p.name));
    del.addEventListener("click", () => withBusy(() => deleteProfile(p.name)));
    actions.append(load, " ", del);
  }
  list.replaceChildren(table);
```
바꾼 뒤:
```js
    load.dataset.act = "load";
    load.textContent = t("불러오기");
    load.setAttribute("aria-label", t("'{0}' 불러오기", p.name));
    load.addEventListener("click", () => withBusy(load, () => loadProfile(p.name)));
    const del = document.createElement("button");
    del.dataset.act = "delete";
    del.className = "danger";
    del.textContent = t("삭제");
    del.setAttribute("aria-label", t("'{0}' 삭제", p.name));
    del.addEventListener("click", () => withBusy(del, () => deleteProfile(p.name)));
    actions.append(load, " ", del);
  }
  list.replaceChildren(table);
  restoreFocus(list, mark, document.getElementById("ch-profiles-title"));
```

profiles.js — `saveProfile`:

바꾸기 전:
```js
    t("캐릭터 탭이나 참조 음성에 적용하지 않은 변경이 있습니다 — 프로필에는 지금 적용된 설정이 저장됩니다.") + "\n"
```
바꾼 뒤:
```js
    t("캐릭터 탭이나 캐릭터 목소리에 적용하지 않은 변경이 있습니다 — 프로필에는 지금 적용된 설정이 저장됩니다.") + "\n"
```

profiles.js — `saveProfile`:

바꾸기 전:
```js
        log(t("프로필 저장 실패: {0}", tErr(err2)), "log-error");
        return;
      }
    } else {
      log(t("프로필 저장 실패: {0}", tErr(err)), "log-error");
```
바꾼 뒤:
```js
        log(t("프로필 저장 실패: {0}", reasonOf(err2)), "log-error");
        return;
      }
    } else {
      log(t("프로필 저장 실패: {0}", reasonOf(err)), "log-error");
```

profiles.js — `loadProfile` 위 주석:

바꾸기 전:
```js
 * 프로필을 불러온다 — 무엇이 바뀌는지 묻고 POST /api/character-profiles/load. 실행 중이고 재시작이 필요하면 [지금 재시작]할지
```
바꾼 뒤:
```js
 * 프로필을 불러온다 — 무엇이 바뀌는지 묻고 POST /api/character-profiles/load. 실행 중이고 재시작이 필요하면 지금 다시 시작할지
```

profiles.js — `loadProfile`:

바꾸기 전:
```js
                 t("캐릭터 이름·컨셉·캐릭터 정보·사용자 이름·참조 음성·LoRA가 이 프로필 값으로 바뀌고 바로 저장됩니다.")];
```
바꾼 뒤:
```js
                 t("캐릭터 이름·컨셉·컨셉 재료·내 이름·캐릭터 목소리·캐릭터 말투(LoRA)가 이 프로필 값으로 바뀌고 바로 저장됩니다.")];
```

profiles.js — `loadProfile`:

바꾸기 전:
```js
    log(t("프로필 불러오기 실패: {0}", tErr(err)), "log-error");
    return;
  }
  const notes = warningTexts(out);
  if (out.db_saved === false) notes.push(t("설정을 DB에 저장하지 못했습니다 — 관리 패널을 다시 켜면 이전 설정으로 돌아갈 수 있습니다"));
  let tail = "";
  if (out.restart_required && out.running) {
    if (window.confirm(t("프로필을 불러왔습니다. 메인 서버를 재시작해야 대화에 반영됩니다.") + "\n" + t("지금 재시작할까요?"))) {
```
바꾼 뒤:
```js
    log(t("프로필 불러오기 실패: {0}", reasonOf(err)), "log-error");
    return;
  }
  const notes = warningTexts(out);
  if (out.db_saved === false) notes.push(t("설정을 데이터 파일에 저장하지 못했습니다 — 관리 패널을 다시 켜면 이전 설정으로 돌아갈 수 있습니다"));
  let tail = "";
  if (out.restart_required && out.running) {
    if (window.confirm(t("프로필을 불러왔습니다. 서버를 다시 시작해야 대화에 반영됩니다.") + "\n" + t("지금 다시 시작할까요?"))) {
```

profiles.js — `loadProfile`:

바꾸기 전:
```js
        notes.push(t("[{0} 실패] {1}", t("서버 재시작"), tErr(err)));
```
바꾼 뒤:
```js
        notes.push(t("[{0} 실패] {1}", t("서버 다시 시작"), reasonOf(err)));
```

profiles.js — `deleteProfile`:

바꾸기 전:
```js
    log(t("프로필 삭제 실패: {0}", tErr(err)), "log-error");
```
바꾼 뒤:
```js
    log(t("프로필 삭제 실패: {0}", reasonOf(err)), "log-error");
```


- [ ] **Step 5: 머리 주석 — 부르는 곳(`lora_names.js`·`busy.js`)**

lora_names.js — 머리 주석:

바꾸기 전:
```js
// 부르는 곳: main.js(boot — setLoraItems), tabs/llm/model_select.js(캐릭터 말투 드롭다운), tabs/monitoring.js(홈 정보 줄).
```
바꾼 뒤:
```js
// 부르는 곳: main.js(boot — setLoraItems), tabs/llm/model_select.js(캐릭터 말투 드롭다운), tabs/monitoring.js(홈 정보 줄),
// tabs/character/profiles.js('저장해 둔 캐릭터' 표의 캐릭터 말투 칸).
```


busy.js — 머리 주석:

바꾸기 전:
```js
// 탭별 기본 화면 5c부터 tabs/character.js([컨셉 만들기]·[서버 잠시 멈추기])도 부른다.
```
바꾼 뒤:
```js
// 탭별 기본 화면 5c부터 tabs/character.js([컨셉 만들기]·[서버 잠시 멈추기])·tabs/character/profiles.js(누른 [프로필로 저장]·[불러오기]·
// [삭제])도 부른다.
```


- [ ] **Step 6: 서버 프로필 문구**

character.py — `_db_error`:

바꾸기 전:
```python
    """DB를 열 수 없을 때(503) — 모니터링 탭 DB 카드가 같은 사유를 따로 보인다."""
    return _error(503, "db_error", [ui_fields("msg", "DB를 열 수 없어 프로필을 다루지 못했습니다")])
```
바꾼 뒤:
```python
    """DB를 열 수 없을 때(503) — 홈의 데이터 파일 카드가 같은 사유를 따로 보인다. 문구는 기본 화면(캐릭터 탭 '저장해 둔 캐릭터'의
    목록 줄·사이드바 알림)에 그대로 보이므로 쉬운 말로('DB' 대신 '데이터 파일', 스펙 2026-10-13 control-panel-ui §4-5·§6)."""
    return _error(503, "db_error", [ui_fields("msg", "데이터 파일을 열지 못해 저장해 둔 캐릭터를 다루지 못했습니다 — 잠시 뒤 다시 해 보세요")])
```


profile_service.py — `load_changes`:

바꾸기 전:
```python
        warnings.append(ui_fields("msg", "LoRA 파일이 없어 LoRA 설정은 그대로 둡니다 — {0}", lora))
```
바꾼 뒤:
```python
        warnings.append(ui_fields("msg", "캐릭터 말투(LoRA) 파일이 없어 캐릭터 말투는 그대로 둡니다 — {0}", lora))
```


- [ ] **Step 7: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5c_task3.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "감정 {0}개 바꿈",
    "ctx": "",
    "en": "{0} emotions changed"
  },
  {
    "ko": "관리 서버가 처리하지 못했습니다 — 잠시 뒤 다시 해 보세요",
    "ctx": "",
    "en": "The control panel couldn't handle it - please try again in a moment"
  },
  {
    "ko": "데이터 파일을 열지 못해 저장해 둔 캐릭터를 다루지 못했습니다 — 잠시 뒤 다시 해 보세요",
    "ctx": "",
    "en": "Couldn't open the data file, so the saved characters couldn't be used - please try again in a moment"
  },
  {
    "ko": "서버 다시 시작",
    "ctx": "",
    "en": "Restart the server"
  },
  {
    "ko": "설정을 데이터 파일에 저장하지 못했습니다 — 관리 패널을 다시 켜면 이전 설정으로 돌아갈 수 있습니다",
    "ctx": "",
    "en": "Couldn't save the settings to the data file - reopening the control panel may bring back the previous settings"
  },
  {
    "ko": "저장해 둔 캐릭터 목록을 불러오지 못했습니다 — 잠시 뒤 이 탭을 다시 열어 보세요",
    "ctx": "",
    "en": "Couldn't load the saved characters - open this tab again in a moment"
  },
  {
    "ko": "저장해 둔 캐릭터(프로필)",
    "ctx": "",
    "en": "Saved characters (profiles)"
  },
  {
    "ko": "지금 다시 시작할까요?",
    "ctx": "",
    "en": "Restart now?"
  },
  {
    "ko": "캐릭터 말투(LoRA) 파일이 없어 캐릭터 말투는 그대로 둡니다 — {0}",
    "ctx": "",
    "en": "The character style (LoRA) file is missing, so the character style stays as it is - {0}"
  },
  {
    "ko": "캐릭터 이름·컨셉·컨셉 재료·내 이름·캐릭터 목소리·캐릭터 말투(LoRA)가 이 프로필 값으로 바뀌고 바로 저장됩니다.",
    "ctx": "",
    "en": "The character name, concept, concept material, your name, character voice and character style (LoRA) change to this profile's values and are saved right away."
  },
  {
    "ko": "캐릭터 이름·컨셉·컨셉 재료·내 이름·캐릭터 목소리·캐릭터 말투(LoRA)를 캐릭터마다 이름 붙여 저장해 두고 골라 씁니다. 저장은 지금 적용된 설정으로 합니다.",
    "ctx": "",
    "en": "Save each character's name, concept, concept material, your name, character voice and character style (LoRA) under a name and switch between them. Saving uses the settings applied now."
  },
  {
    "ko": "캐릭터 탭이나 캐릭터 목소리에 적용하지 않은 변경이 있습니다 — 프로필에는 지금 적용된 설정이 저장됩니다.",
    "ctx": "",
    "en": "The Character tab or the character voice has unapplied changes - the profile stores the settings applied now."
  },
  {
    "ko": "프로필을 불러왔습니다. 서버를 다시 시작해야 대화에 반영됩니다.",
    "ctx": "",
    "en": "Profile loaded. Restart the server for the chat to use it."
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 8: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `148 passed`(웹 계약 141·문구 게이트 7)

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_routes_profiles.py tests/manager/test_routes_character.py -q -p no:cacheprovider`
Expected: PASS

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): Node 문법 검사 — `row_focus.js`·`tabs/character/profiles.js`·`lora_names.js`·`busy.js`.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/row_focus.js OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js OpenMascotAI_Server/Ui/web/js/lora_names.js OpenMascotAI_Server/Ui/web/js/busy.js OpenMascotAI_Server/Core/manager/routes/character.py OpenMascotAI_Server/Core/manager/profile_service.py OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py OpenMascotAI_Server/tests/manager/test_basic_view_copy.py OpenMascotAI_Server/tests/manager/test_routes_profiles.py
git commit -m "feat(web): '저장해 둔 캐릭터(프로필)' 카드 — 열 이름 목소리·캐릭터 말투(LoRA)(받은 말투는 캐릭터 이름), 사용자 데이터 표시, 탭 열 때 다시 읽기·늦은 응답 버리기·같은 목록은 그대로, 다시 그려도 포커스(row_focus.js), 실패 줄과 '▸ 자세히', 서버 프로필 문구 쉬운 말

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 4: 기억 탭 — 카드 여섯(기억·직접 남기는 기억·기억 목록·대화 목록·고급 처리 기록·빨간 초기화), 카드 안 결과 줄, 열 단계, 포커스

지금 기억 탭은 카드 셋이다 — 첫 카드에 '장기기억 (사실 기억)' 제목·사용 라디오·"기억 0 / 80건 · 현재 대화 #n · 현재 대화의 경계 … · 추출 완료 …" 현황·[새로고침]과 나란한 빨간 초기화 버튼 둘·메모 상자·긴 안내 두 문단('장기기억'·'프롬프트'·'윈도우 안(숨김)')·탭 로그 창이 한데 있고, '대화 세션' 카드(번호·제목·마지막 활동·건수·상태 열, [전환]·[이름]·[삭제], [새 대화 시작]은 확인 창, 안내에 '클라이언트'·'로그 창'), '기억 목록' 카드(번호·분류·내용·상태·출처 "log 101, 105"·갱신 열)다. 결과는 사이드바 알림(기본 화면)과 로그에 "기억 수정: #2 → 직접 작성으로 전환: …", "기억 조회 실패: DB 파일을 열 수 없습니다" 같은 글로 남는다. 요청 중에는 버튼을 `disabled`로 꺼 포커스를 잃고, 동작마다 표를 통째로 다시 그려 포커스가 body로 떨어진다.

바꾼 뒤(스펙 §4-6·§5-3·§11, 공통 설계 §5-4·§6-2·§6-3 — 위에서부터):
- '기억' 카드 — 기억 사용(예/아니오, [설정 적용]으로 저장 — 그대로), "기억 N개 (최대 80개)"(저장된 사용이 꺼져 있으면 " · 지금은 꺼져 있어 대화에 쓰지 않습니다"), 한 줄 설명, [새로고침].
- '직접 남기는 기억' 카드 — 글 상자(제목이 이름표)·글자 수·[저장](옛 '메모 저장')·결과 줄, "나에 관해 꼭 기억했으면 하는 것을 적습니다. 기억을 쓰는 동안 늘 대화에 들어갑니다. 캐릭터의 말투·행동은 캐릭터 탭에서 정합니다."
- '기억 목록' — 열 내용·분류·날짜(날짜만 — 시각은 풍선 도움말)·작업([수정]·[삭제]). 번호·상태(노출·숨김·직접 적음 — 풍선 도움말로 뜻)·출처(대화 기록 번호) 열은 칸에 `data-level="advanced"`라 '고급 설정 보기'를 켜야 보인다. 기억 내용은 사용자 데이터(`data-user-text`). 빈 목록은 "아직 기억이 없습니다 — 대화를 나누면 캐릭터가 나에 관한 것을 뽑아 둡니다". 고치는 줄은 Enter 저장·Esc 취소 그대로, 빈 내용이면 저장하지 않고 그 줄에 머문다.
- '대화 목록'(옛 '대화 세션') — 열 제목(지금 대화에는 '지금 대화' 표시, 손으로 붙인 제목은 사용자 데이터)·마지막 대화("YYYY-MM-DD HH:MM")·작업([이어서 하기](옛 '전환' — 지금 대화는 꺼짐)·[이름 바꾸기](옛 '이름')·[삭제]). 번호·기록 수 열은 고급. [새 대화 시작]은 묻지 않는다(지난 대화는 목록에 남아 지워지는 것이 없다 — 공통 설계 §6-2). 안내 "[이어서 하기]를 누르면 캐릭터 앱의 다음 말부터 그 대화로 이어집니다(열어 둔 캐릭터 앱의 대화 기록 창은 다시 여세요). 기억은 모든 대화가 함께 쓰고, 대화를 지우면 그 대화에서 뽑아낸 기억도 지워집니다." — 창 이름은 `client_screens.js`의 새 `NEXT_CLIENT_SCREENS.chatHistory`(캐릭터 앱은 덩어리 2에서 '로그'를 '대화 기록'으로 바꾼다 — 스펙대로 새 이름을 먼저 쓰고, 영어는 용어 사전의 chat history). 이름 바꾸기는 브라우저 입력 창 그대로(다음 단계에서 패널 안 창), 40자를 넘으면 보내기 전에 알린다.
- 고급 '처리 기록' 카드(`data-level="advanced"`) — "현재 대화 #n · 현재 대화의 경계: … · 추출 완료: …" 한 줄과 처리 기록 창.
- '초기화' 카드(맨 아래, 빨간 테두리·제목 — [새로고침]과 떨어진 카드, 스펙 §5-3) — "지운 기억은 되돌릴 수 없습니다. '직접 남기는 기억' 글은 지우지 않습니다 — 지우려면 그 글 상자를 비우고 [저장]을 누르세요." + [뽑아낸 기억 모두 지우기](확인 1번)·[직접 적은 기억 모두 지우기](개수 확인·확인 2번 — 없으면 묻지 않고 "직접 적은 기억이 없습니다"). 확인 창은 그대로(브라우저 기본 창 — 다음 단계), 글만 새 이름으로.
- 결과는 그 카드 안 결과 줄(`role="status"`)에 쉬운 한 줄("기억을 지웠습니다", "기억 목록을 불러오지 못했습니다 — 잠시 뒤 [새로고침]을 눌러 보세요" 등), 서버 사유·원문은 '▸ 자세히'. 같은 줄을 System 로그·'처리 기록'(둘 다 고급)에 남기고 사이드바 알림은 쓰지 않는다(같은 결과를 두 live region에서 두 번 읽지 않게 — 5a 최종 검토 접근성 후속). 불러오기 실패 줄은 다음에 잘 읽히면 지운다(동작 결과 줄은 그대로).
- 누른 버튼은 바쁨 표시(`setBusy`), 표는 서명이 같으면 다시 그리지 않고 다시 그려도 포커스는 그 자리 행의 버튼(`row_focus.js` — [이어서 하기]처럼 꺼지는 버튼이면 그 행의 다른 버튼, 행이 없으면 카드 제목)으로, 고치는 줄을 열면 그 입력 칸으로. 조회 셋(기억 목록·메모·대화 목록)은 요청 번호로 늦은 응답을 버린다. 탭을 열 때도 다시 읽는다(고치는 중이 아니면).

`memory.js`는 거의 모든 함수가 바뀌어 통째로 다시 쓴다(서버 API·`oma:db-changed`·메모 저장 안 한 글 지키기·고치는 중 막기·`innerHTML`은 템플릿과 고정 분류 목록 두 곳뿐 — 지금 계약은 그대로).

**Files:**
- Modify (통째로): `OpenMascotAI_Server/Ui/web/js/tabs/memory.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/client_screens.js` (머리 주석, 끝에 `NEXT_CLIENT_SCREENS`)
- Modify: `OpenMascotAI_Server/Ui/web/js/busy.js` (머리 주석 — 부르는 곳)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (끝에 — 빨간 '초기화' 카드·'지금 대화' 표시·대화 표 줄 커서)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py`(Edit 도구, 위에서 아래 순서). 바뀐 화면에 맞추는 기존 테스트 — `test_memory_tab_contract`(상태 낱말·이름 바꾸기 입력 창·메모 안내), `_LOG_WRAPPER_MODULES`(기억 탭은 이제 log 래퍼 대신 카드 안 결과 줄 — 목록에서 뺀다), [새 대화 시작] 테스트(묻지 않는다 — 이름도 `…without_asking`), `test_basic_view_results_reach_the_sidebar_notice`(기억 탭 줄을 뺀다 — 이제 '초기화' 카드 결과 줄, 새 테스트가 본다), 5a의 캐릭터 앱 화면 이름 테스트(캐릭터 앱 번역 표와 맞추는 것은 `CLIENT_SCREENS` 표만 — `NEXT_CLIENT_SCREENS`는 덩어리 2 전이라 영어가 용어 사전을 따른다). 파일 끝에 새 계약 둘 `test_memory_tab_cards_follow_the_spec`·`test_memory_tab_results_focus_and_late_answers`를 덧붙인다.

test_web_ui_static.py — `test_memory_tab_contract`:

바꾸기 전:
```python
                   "직접 작성", "노출 중", "윈도우 안(숨김)", "textContent",
```
바꾼 뒤:
```python
                   'user: "직접 적음"', 'visible: "노출"', 'hidden: "숨김"', "textContent",   # 고급 '상태' 열(탭별 기본 화면 5c)
```

test_web_ui_static.py — `test_memory_tab_contract`:

바꾸기 전:
```python
                   'prompt(t("새 제목(1~40자)")', "next === null", "현재 대화의 경계",
```
바꾼 뒤:
```python
                   'prompt(t("새 이름(1~{0}자)", TITLE_MAX), raw)', "next === null", "현재 대화의 경계",
```

test_web_ui_static.py — `test_memory_tab_contract`:

바꾸기 전:
```python
    assert "직접 기억시키고 싶은 내용은 여기에 적으세요" in src
```
바꾼 뒤:
```python
    assert "나에 관해 꼭 기억했으면 하는 것을 적습니다." in src   # '직접 남기는 기억' 카드 안내(5c)
```

test_web_ui_static.py — `_LOG_WRAPPER_MODULES`:

바꾸기 전:
```python
                        "tabs/library.js", "tabs/update.js", "tabs/sql.js", "tabs/sql/browser.js", "tabs/memory.js")
```
바꾼 뒤:
```python
                        "tabs/library.js", "tabs/update.js", "tabs/sql.js", "tabs/sql/browser.js")   # 기억 탭은 카드 안 결과 줄(5c)
```

test_web_ui_static.py — `test_w3_memory_tab_starts_a_new_conversation_after_asking`:

바꾸기 전:
```python
def test_w3_memory_tab_starts_a_new_conversation_after_asking():
    """F3·세션(스펙 2026-10-08 §7): 기억 탭 [새 대화 시작] — 확인 → POST /api/sessions → 결과 알림(created=false면 '이미 새 대화')
    → 목록·기억 다시 읽기. (옛 POST /api/memory/new-conversation·boundary_log_id 알림은 정식 세션 API로 바뀌었다)"""
    mem = _read("tabs/memory.js")
    assert 'id="mem-new-conversation"' in mem and 't("새 대화 시작")' in mem
    fn = _fn_body(mem, "function onNewConversation(")
    assert fn.index("confirm(") < fn.index('api.post("/api/sessions")')
```
바꾼 뒤:
```python
def test_w3_memory_tab_starts_a_new_conversation_without_asking():
    """F3·세션(스펙 2026-10-08 §7): 기억 탭 [새 대화 시작] — 묻지 않고 POST /api/sessions(지난 대화는 목록에 남아 지워지는 것이 없다 —
    공통 설계 2026-10-13 user-centered-ui §6-2, 탭별 기본 화면 5c) → '대화 목록' 결과 줄(created=false면 '이미 새 대화') → 목록·기억 다시
    읽기. (옛 POST /api/memory/new-conversation·boundary_log_id 알림은 정식 세션 API로 바뀌었다)"""
    mem = _read("tabs/memory.js")
    assert 'id="mem-new-conversation"' in mem and 't("새 대화 시작")' in mem
    fn = _fn_body(mem, "function onNewConversation(")
    assert "confirm(" not in fn and 'api.post("/api/sessions")' in fn
```

test_web_ui_static.py — `test_basic_view_results_reach_the_sidebar_notice`:

바꾸기 전:
```python
                           ("tabs/llm/api_view.js", "생성 파라미터를 기본값으로 되돌렸습니다 — [설정 적용]을 누르면 저장됩니다", "log-success"),
                           ("tabs/memory.js", "직접 작성 항목이 없습니다", "log-warning")):
```
바꾼 뒤:
```python
                           ("tabs/llm/api_view.js", "생성 파라미터를 기본값으로 되돌렸습니다 — [설정 적용]을 누르면 저장됩니다", "log-success")):
```

test_web_ui_static.py — `test_listen_card_basic_and_advanced_details`:

바꾸기 전:
```python
    screens = {(ko, "") for ko in re.findall(r'\w+: "([^"]+)", // loc-key', screens_src)}
```
바꾼 뒤:
```python
    # 캐릭터 앱이 아직 쓰지 않는 새 이름(NEXT_CLIENT_SCREENS — 덩어리 2에서 바뀐다)은 캐릭터 앱 번역 표와 맞추지 않는다 — 이 표만 본다(5c)
    block = re.search(r"export const CLIENT_SCREENS = \{([\s\S]*?)\n\};", screens_src).group(1)
    screens = {(ko, "") for ko in re.findall(r'\w+: "([^"]+)", // loc-key', block)}
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_memory_tab_cards_follow_the_spec():
    """기억 탭(스펙 2026-10-13 control-panel-ui §4-6) — 위에서부터 '기억'(기억 사용·"기억 N개 (최대 80개)"·한 줄 설명·[새로고침]),
    '직접 남기는 기억'(글 상자·[저장]·"캐릭터의 말투·행동은 캐릭터 탭에서 정합니다"), '기억 목록'(내용·분류·날짜·[수정]·[삭제] — 번호·상태·출처
    열은 고급), '대화 목록'(제목·마지막 대화·[이어서 하기]·[이름 바꾸기]·[삭제]·[새 대화 시작] — 번호·기록 수는 고급, 안내는 '캐릭터 앱의 대화
    기록 창' — client_screens.js NEXT_CLIENT_SCREENS), 고급 '처리 기록'(경계·추출 위치 줄과 처리 기록 창), 맨 아래 빨간 '초기화'(뽑아낸 기억
    모두 지우기·직접 적은 기억 모두 지우기). 기억 내용·손으로 붙인 대화 제목은 사용자 데이터(data-user-text)."""
    mem = _read("tabs/memory.js")
    tpl = _template(mem, 'document.getElementById("tab-memory").innerHTML')
    ids = ('id="mem-card"', 'id="mem-note-card"', 'id="mem-list-card"', 'id="mem-sessions-card"', 'id="mem-log-card"',
           'id="mem-reset-card"')
    order = [tpl.index(i) for i in ids]
    assert order == sorted(order), "카드 순서: 기억 → 직접 남기는 기억 → 기억 목록 → 대화 목록 → (고급) 처리 기록 → 초기화(맨 아래)"
    assert tpl.count("<div") == tpl.count("</div>")

    def card(start, end=None):
        i = tpl.index(start)
        return tpl[i:tpl.index(end)] if end else tpl[i:]

    first = card('id="mem-card"', 'id="mem-note-card"')
    for needle in ('<h3>${t("기억")}</h3>', 'settingAttrs("MEMORY_ENABLE")', '<legend>${t("기억 사용")}</legend>', 'id="mem-stats"',
                   '<button id="mem-refresh">${t("새로고침")}</button>',
                   't("캐릭터가 대화에서 알게 된 나에 관한 것(이름·취향·약속 같은 것)을 뽑아 두었다가 다음 대화에 씁니다. '
                   '켜고 끄기는 [설정 적용]으로 저장합니다.")'):
        assert needle in first, f"'기억' 카드: {needle} 누락"
    assert 't("기억 {0}개 (최대 {1}개)", out.count ?? facts.length, out.max ?? "-")' in _fn_body(mem, "async function refresh(")
    note = card('id="mem-note-card"', 'id="mem-list-card"')
    for needle in ('<h3 id="mem-note-title">${t("직접 남기는 기억")}</h3>', 'aria-labelledby="mem-note-title"',
                   '<button id="mem-note-save" class="accent">${t("저장")}</button>',
                   '<span id="mem-note-status" class="muted" role="status"></span>', 'moreHtml("mem-note-more")',
                   "캐릭터의 말투·행동은 캐릭터 탭에서 정합니다."):
        assert needle in note, f"'직접 남기는 기억' 카드: {needle} 누락"
    listing = card('id="mem-list-card"', 'id="mem-sessions-card"')
    assert '<span id="mem-list-status" class="muted" role="status"></span>' in listing and 'moreHtml("mem-list-more")' in listing
    sessions = card('id="mem-sessions-card"', 'id="mem-log-card"')
    for needle in ('${t("대화 목록")}</h3>', '<button id="mem-new-conversation">${t("새 대화 시작")}</button>',
                   "t(NEXT_CLIENT_SCREENS.chatHistory)", '<span id="mem-session-status" class="muted" role="status"></span>',
                   'moreHtml("mem-session-more")'):
        assert needle in sessions, f"'대화 목록' 카드: {needle} 누락"
    log_card = card('id="mem-log-card"', 'id="mem-reset-card"')
    assert '<div class="card" id="mem-log-card" data-level="advanced">' in tpl and 'id="mem-range"' in log_card and 'id="mem-log"' in log_card
    assert '<div class="card danger-card" id="mem-reset-card">' in tpl, "'초기화' 카드는 빨간 카드"
    reset = card('id="mem-reset-card"')
    for needle in ('<h3>${t("초기화")}</h3>',
                   '<button id="mem-clear-extracted" class="danger">${t("뽑아낸 기억 모두 지우기")}</button>',
                   '<button id="mem-clear-user" class="danger">${t("직접 적은 기억 모두 지우기")}</button>',
                   '<span id="mem-clear-status" class="muted" role="status"></span>', 'moreHtml("mem-clear-more")'):
        assert needle in reset, f"'초기화' 카드: {needle} 누락"
    assert "mem-refresh" not in reset and "mem-clear" not in first, "위험한 두 버튼은 [새로고침]과 떨어진 카드에"
    # 표 열 — 기본 화면은 내용·분류·날짜·작업 / 제목·마지막 대화·작업, 나머지 열은 고급(칸 data-level)
    grid = _fn_body(mem, "function renderGrid(")
    assert '[["#", true], [t("내용"), false], [t("분류"), false], [t("날짜"), false],' in grid
    assert '[t("상태"), true], [t("출처"), true], [t("작업"), false]]' in grid and 'th.dataset.level = "advanced"' in grid
    assert '[["#", true], [t("제목"), false], [t("마지막 대화"), false], [t("기록 수"), true], [t("작업"), false]]' in \
        _fn_body(mem, "function renderSessions(")
    assert 'td.dataset.level = "advanced"' in _fn_body(mem, "function cell(")
    view = _fn_body(mem, "function viewRow(")
    for needle in ('cell(tr, f.content, f.content).dataset.userText = "";', 'actionButton("edit", t("수정")',
                   'actionButton("delete", t("삭제")', "t(STATUS_WORDS[status]), t(STATUS_TIPS[status]), true"):
        assert needle in view, f"viewRow: {needle} 누락"
    row = _fn_body(mem, "function sessionRow(")
    for needle in ('actionButton("switch", t("이어서 하기")', 'actionButton("rename", t("이름 바꾸기")', 'actionButton("delete", t("삭제")',
                   "sw.disabled = isCurrent;", 'badge.textContent = t("지금 대화");',
                   'if (String(s.title || "").trim()) name.dataset.userText = "";'):
        assert needle in row, f"sessionRow: {needle} 누락"
    literals = "\n".join(_t_literals(mem))
    for old in ("장기기억", "사실 기억", "클라이언트", "로그 창", "윈도우", "프롬프트", "대화 세션", "추출된 기억 초기화", "직접 작성",
                "메모 저장", "건수", "마지막 활동"):
        assert old not in literals, f"memory.js 문구에 옛 이름 {old!r}"
    for old in ('t("전환")', 't("이름", { ctx: "대화 이름 바꾸기" })', 'statusOf(f) {\n  if (f.origin === "user") return t('):
        assert old not in mem, f"memory.js에 옛 단추·문구 {old!r}"
    screens = _read("client_screens.js")
    assert "export const NEXT_CLIENT_SCREENS = {" in screens and 'chatHistory: "대화 기록", // loc-key' in screens
    terms_path = os.path.join(os.path.dirname(__file__), "..", "..", "..", "scripts", "ui", "terms.json")
    with open(terms_path, encoding="utf-8") as f:
        glossary = {g["ko"]: g["en"] for g in json.load(f)["glossary"]}
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        en = {e["ko"]: e["en"] for e in json.load(f)["entries"] if not e.get("ctx")}
    assert en["대화 기록"].lower() == glossary["대화 기록"].lower(), "캐릭터 앱이 아직 쓰지 않는 새 이름의 영어는 용어 사전 그대로"


def test_memory_tab_results_focus_and_late_answers():
    """기억 탭 동작(스펙 2026-10-13 control-panel-ui §4-6, 공통 설계 §5-4·§6-2) — 결과는 그 카드 안 결과 줄(role="status")에 쉬운 한 줄로 쓰고
    서버 사유·원문은 '▸ 자세히'(why — 'DB 파일을 열 수 없습니다'·예외 글이 기본 화면에 나오지 않는다), 같은 줄을 System 로그·'처리 기록'
    (고급)에 남긴다 — 사이드바 알림은 쓰지 않는다(같은 결과를 두 번 읽지 않게). 누른 버튼은 바쁨 표시(js/busy.js), 표는 서명이 같으면 다시
    그리지 않고 다시 그려도 포커스는 그 자리 행으로(js/row_focus.js — 없으면 카드 제목), 고치는 줄을 열면 그 입력 칸으로. 조회 셋(기억
    목록·메모·대화 목록)은 요청 번호로 늦은 응답을 버리고, 불러오기 실패 줄은 다음에 잘 읽히면 지운다. [새 대화 시작]은 묻지 않고(지워지는
    것이 없다), 대화·기억 삭제와 초기화 두 버튼의 확인 창은 그대로(패널 안 창은 다음 단계). 대화 이름이 너무 길면 보내기 전에 알린다."""
    mem = _read("tabs/memory.js")
    for needle in ('import { setBusy } from "../busy.js";', 'import { rememberFocus, restoreFocus } from "../row_focus.js";',
                   'import { fillMore, moreHtml } from "../details.js";', 'import { NEXT_CLIENT_SCREENS } from "../client_screens.js";'):
        assert needle in mem, f"memory.js: {needle} 누락"
    assert "notify(" not in mem and "function log(" not in mem, "결과는 카드 안 줄로(사이드바 알림·log 래퍼 없음)"
    say = _fn_body(mem, "function say(")
    assert "fillMore(`mem-${where}-more`, tech);" in say and "record(" in say
    record = _fn_body(mem, "function record(")
    assert 'appendLog({ channel: "system", css, message });' in record and "tabLog(message, css);" in record
    why = _fn_body(mem, "function why(")
    assert 'tMsg(outOrErr, "error")' in why and "tErr(outOrErr)" in why
    assert "loadFailed.delete(where)" in _fn_body(mem, "function loadOk(")
    busy = _fn_body(mem, "async function withBusy(")
    assert "setBusy(button, true);" in busy and "setBusy(button, false);" in busy and ".disabled" not in busy
    for fn, seq in (("async function refresh(", "factsSeq"), ("async function loadNote(", "noteSeq"),
                    ("async function loadSessions(", "sessionsSeq")):
        body = _fn_body(mem, fn)
        assert f"const seq = ++{seq};" in body and body.count(f"if (seq !== {seq}) return;") == 2, f"{fn}: 늦게 온 성공·실패 응답을 버린다"
    for fn, sig, title in (("function renderGrid(", "factsSig", "mem-list-title"),
                           ("function renderSessions(", "sessionsSig", "mem-sessions-title")):
        body = _fn_body(mem, fn)
        assert f"if (sig === {sig}) return;" in body and "const mark = rememberFocus(grid);" in body
        assert f'restoreFocus(grid, mark, document.getElementById("{title}"));' in body
    assert "if (editing) editing.focus();" in _fn_body(mem, "function renderGrid(")
    new = _fn_body(mem, "function onNewConversation(")
    assert "confirm(" not in new and 'api.post("/api/sessions")' in new, "[새 대화 시작]은 묻지 않는다"
    for fn, call in (("function onDeleteSession(", "api.del("), ("function onDelete(", "api.del("),
                     ("function onClearExtracted(", "clearScope(")):
        body = _fn_body(mem, fn)
        assert body.index("confirm(") < body.index(call), f"{fn}: 확인 뒤에 지운다"
    user = _fn_body(mem, "function onClearUser(")
    assert user.count("confirm(") == 2 and 'say("clear", t("직접 적은 기억이 없습니다"), "log-warning");' in user
    rename = _fn_body(mem, "function onRenameSession(")
    assert 'prompt(t("새 이름(1~{0}자)", TITLE_MAX), raw)' in rename
    assert rename.index("cleaned.length > TITLE_MAX") < rename.index("api.put("), "너무 긴 이름은 보내기 전에 알린다"
    init = _fn_body(mem, "export function init(")
    assert '"oma:tab-shown"' in init and 'e.detail.tab === "memory"' in init and '"oma:db-changed"' in init
    css = _read_css("style.css")
    for needle in (".card.danger-card { border-color: var(--err); }", ".danger-card > h3 { color: var(--err); }", ".session-current {",
                   "#mem-session-grid tbody tr { cursor: default; }"):
        assert needle in css, f"style.css: {needle} 누락"
    assert "tabs/memory.js(기억 탭의 누른 버튼)" in _read("busy.js"), "busy.js 머리 주석의 부르는 곳"
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -k "memory_tab_contract or starts_a_new_conversation_without_asking or memory_tab_cards_follow or memory_tab_results_focus" -q -p no:cacheprovider`
Expected: FAIL — `4 failed, 139 deselected`(옛 상태 낱말·입력 창 글·메모 안내, [새 대화 시작]의 확인 창, 카드 id·결과 줄·`NEXT_CLIENT_SCREENS`·포커스 도우미가 없다)

- [ ] **Step 3: `memory.js` 통째로 다시 쓰기**

먼저 이 계획이 기대한 파일 그대로인지 본다(저장소 루트): `git diff --quiet 93b12bec -- OpenMascotAI_Server/Ui/web/js/tabs/memory.js` — 출력 없이 종료 코드 0이어야 한다(5a 끝 뒤로 아무도 이 파일을 고치지 않았다). 0이 아니면 쓰지 말고 멈춰서 보고한다. 그다음 `OpenMascotAI_Server/Ui/web/js/tabs/memory.js`를 아래 내용으로 Write 도구로 통째로 쓴다(정규식 `\d`·`\s`가 그대로 들어갔는지 디스크 바이트로 확인 — 예: `grep -c 'd{4}' …memory.js`가 2).

memory.js — 통째로(Write 도구):

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/memory.js
// 기억 탭(스펙 2026-10-13 control-panel-ui §4-6 — 항목별 사실 기억은 스펙 2026-09-03 §10, 대화 세션은 2026-10-08 §7). 위에서부터:
//   · '기억' 카드 — 기억 사용(예/아니오 — [설정 적용]으로 MEMORY_ENABLE 저장), "기억 N개 (최대 80개)", 한 줄 설명, [새로고침]
//   · '직접 남기는 기억' 카드(사용자 메모, 스펙 2026-09-03 user-note §6) — 글 상자·글자 수·[저장], "캐릭터의 말투·행동은 캐릭터 탭에서 정합니다"
//   · '기억 목록' — 내용·분류·날짜·[수정]·[삭제](고급이면 번호·상태(노출·숨김·직접 적음)·출처 열도 — 칸에 data-level="advanced")
//   · '대화 목록'(예전 '대화 세션') — 제목·마지막 대화·[이어서 하기]·[이름 바꾸기]·[삭제], [새 대화 시작](묻지 않는다 — 지난 대화는 목록에
//     남아 지워지는 것이 없다, 공통 설계 §6-2)·[목록 새로고침]. 안내 글의 캐릭터 앱 창 이름은 client_screens.js(덩어리 2에서 바뀌는 이름)
//   · 고급 '처리 기록' 카드 — 현재 대화의 경계·추출 완료 위치 한 줄과 처리 기록 창(#mem-log)
//   · '초기화' 카드(맨 아래, 빨강 — [새로고침] 같은 버튼과 떨어진 카드, 공통 설계 §6-2) — [뽑아낸 기억 모두 지우기](확인 1번)·[직접 적은 기억
//     모두 지우기](확인 2번). 각각 그 범위만 지우고 '직접 남기는 기억'은 건드리지 않는다. 전체 삭제 경로는 없다. 확인 창은 아직 브라우저
//     기본 창이다(패널 안 창은 다음 단계 — 스펙 §5-1)
//   · 결과는 그 카드 안 결과 줄(role="status")에 쉬운 한 줄로, 서버 사유·원문('DB 파일을 열 수 없습니다'·예외 글 등)은 '▸ 자세히'에. 같은
//     줄을 System 로그·'처리 기록'(둘 다 고급)에도 남긴다. 사이드바 알림은 쓰지 않는다(같은 결과를 두 곳에서 두 번 읽지 않게)
//   · 렌더는 전부 textContent — 서버/DB 문자열을 HTML로 해석하지 않는다(XSS 차단, sql/browser.js 관례). 기억 내용·대화 제목은 사용자
//     데이터(data-user-text — 기본 화면 글 검사에서 뺀다)
//   · 요청은 busy 플래그로 한 번에 하나, 누른 버튼은 바쁨 표시(js/busy.js — disabled가 아니라 포커스가 남는다). 표를 다시 그려도 포커스는
//     그 자리 행의 버튼으로(js/row_focus.js). 목록 내용이 같으면 다시 그리지 않는다(서명). 조회는 요청 번호로 늦게 온 응답을 버린다
//   · 고치는 중(editingId)에는 새로고침·다른 행 수정·삭제·대화 동작·초기화를 막는다 — 입력 중인 내용이 다시 그리기로 날아가지 않게
//   · 메모는 저장 안 한 변경(noteLoaded와 다름)이 있으면 서버 값으로 덮어쓰지 않는다
//   · 편집은 메인 서버 재시작 없이 다음 턴부터 반영된다(메인 서버가 매 턴 DB를 읽는다)
//   · DB 탭이 대화 로그를 초기화하면(window 이벤트 oma:db-changed) 목록을 다시 읽는다 — 옛 행이 남지 않게(보고서 N2). 탭을 열 때도 다시 읽는다
// EN: Memory tab — "Memory" card (use memory, count, one-line explanation), "Notes to remember" card (user note + Save), the memory
//     list (content, category, date, edit/delete — id, status and source columns only in the advanced view), the conversation list
//     (title, last chat, continue/rename/delete, start a new one without asking), an advanced "Processing log" card and a red
//     "Reset" card at the bottom. Results go to a status line inside each card with server reasons in a "Details" fold; focus is kept
//     across table redraws. main.js calls init/applyConfig/collectConfig.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { setBusy } from "../busy.js";
import { NEXT_CLIENT_SCREENS } from "../client_screens.js";
import { fillMore, moreHtml } from "../details.js";
import { settingAttrs } from "../levels.js";
import { rememberFocus, restoreFocus } from "../row_focus.js";
import { appendLog } from "./logs.js";
import { radioHtml, getRadio, setRadio, truthy } from "./ttsfilter/util.js";
import { t, tErr, tMsg } from "../i18n.js";

// 서버 memory.FACT_CATEGORIES·FACT_CATEGORY_LABELS와 같은 순서·라벨. 라벨·안내 상수는 원문 키 — 그릴 때 t()
const CATEGORIES = [
  ["profile", "인적사항"], ["preference", "취향"], ["relationship", "관계"], // loc-key
  ["plan", "약속·일정"], ["event", "사건"], ["other", "기타"], // loc-key
];
const LABEL = Object.fromEntries(CATEGORIES);
const EDITING_WARN = "고치고 있는 기억이 있습니다 — 먼저 [저장]이나 [취소]를 누르세요"; // loc-key
// 고급 '상태' 열 — 직접 적거나 고친 기억 / 대화에 함께 넣는 기억 / 그 기억을 뽑은 대화가 아직 최근 대화 안에 있어 따로 넣지 않는 기억
const STATUS_WORDS = {
  user: "직접 적음", // loc-key
  visible: "노출", // loc-key
  hidden: "숨김", // loc-key
};
const STATUS_TIPS = {
  user: "직접 적거나 고친 기억입니다", // loc-key
  visible: "대화에 함께 넣는 기억입니다", // loc-key
  hidden: "이 기억을 뽑은 대화가 아직 최근 대화 안에 있어 따로 넣지 않습니다", // loc-key
};
const TITLE_MAX = 40;    // 대화 이름 상한 — 서버 session_service.TITLE_MAX_CHARS와 같다

let facts = [];          // GET /api/memory/facts 응답의 facts
let editingId = null;    // 고치는 중인 기억 id (없으면 null)
let busy = false;        // 요청 진행 중 — 재진입(더블클릭·Enter 반복) 차단
let noteMax = 2000;      // 사용자 메모 최대 글자 수 — GET /api/memory/note의 max_chars로 갱신
let noteLoaded = "";     // 마지막으로 서버에서 읽어 textarea에 넣은 값 — 타이핑 중(저장 안 함) 판정 기준
let sessions = [];        // GET /api/sessions 응답의 sessions(updated_at 내림차순)
let currentSessionId = 0; // 지금 대화 id
let factsSeq = 0;        // 요청 번호(기억 목록·메모·대화 목록) — 늦게 온 앞 응답이 새 결과를 덮지 않게
let noteSeq = 0;
let sessionsSeq = 0;
let factsSig = null;     // 마지막으로 그린 표의 서명 — 같으면 다시 그리지 않는다(포커스·화면 낭독 위치를 지킨다)
let sessionsSig = null;
const loadFailed = new Set();   // 불러오기 실패를 보이고 있는 결과 줄(list·note·session) — 다음에 잘 읽히면 그 줄을 지운다

/** '처리 기록' 창(#mem-log — 고급 카드)에 시각과 함께 한 줄 추가한다(textContent). */
function tabLog(message, css) {
  const pane = document.getElementById("mem-log");
  if (!pane) return;
  const line = document.createElement("div");
  line.className = css;
  line.textContent = `[${new Date().toLocaleTimeString()}] ${message}`;
  pane.appendChild(line);
  pane.scrollTop = pane.scrollHeight;
}

/** 기록·진단 탭 System 로그창과 이 탭 '처리 기록'(둘 다 고급 화면)에 한 줄 남긴다. */
function record(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  tabLog(message, css);
}

/** 카드 안 결과 줄 — where는 note·list·session·clear(#mem-<where>-status, '▸ 자세히' #mem-<where>-more). css는 muted(지움)·log-success·
 *  log-warning·log-error, tech(서버 사유·원문 줄)는 '▸ 자세히'에. 비우는 것이 아니면 기록(record)에도 남긴다. */
function say(where, text, css = "muted", tech = []) {
  const line = document.getElementById(`mem-${where}-status`);
  if (line) {
    line.className = css;
    line.textContent = text;
  }
  fillMore(`mem-${where}-more`, tech);
  if (text && css !== "muted") {
    const extra = tech.filter((x) => typeof x === "string" && x.trim());
    record(extra.length ? `${text} (${extra.join(" / ")})` : text, css);
  }
}

/** 불러오기 실패 — 결과 줄에 쉬운 한 줄과 '▸ 자세히'. 다음에 잘 읽히면(loadOk) 이 줄만 지운다(동작 결과 줄은 그대로). */
function loadFailedSay(where, text, tech) {
  loadFailed.add(where);
  say(where, text, "log-error", tech);
}

/** 불러오기 성공 — 그 결과 줄이 불러오기 실패를 보이고 있었으면 지운다. */
function loadOk(where) {
  if (loadFailed.delete(where)) say(where, "");
}

/** 실패한 응답(ok:false — error·error_i18n)이나 요청 오류 → '▸ 자세히'에 둘 서버 사유·원문 줄 목록. */
function why(outOrErr) {
  if (!outOrErr) return [];
  if (outOrErr instanceof Error) return [(outOrErr.detail || Array.isArray(outOrErr.detailI18n)) ? tErr(outOrErr) : outOrErr.message];
  return outOrErr.error ? [tMsg(outOrErr, "error")] : [];
}

// 고정 목록(CATEGORIES)만으로 option을 만든다 — 서버 문자열은 들어오지 않는다.
// selected가 목록 밖이면 "other"를 고른다(서버가 모르는 분류를 돌려줘도 빈 select가 되지 않게).
/** 분류 select의 option HTML(고정 목록). selected가 목록 밖이면 other. */
function categoryOptions(selected) {
  const pick = LABEL[selected] ? selected : "other";
  return CATEGORIES.map(([v, l]) => `<option value="${v}"${v === pick ? " selected" : ""}>${t(l)}</option>`).join("");
}

/** 요청 1건을 busy 플래그로 한 번에 하나만 — 진행 중이면 무시, 누른 버튼은 끝날 때까지 바쁨 표시(포커스 유지 — js/busy.js). button이 없어도 된다. */
async function withBusy(button, fn) {
  if (busy) return;
  busy = true;
  setBusy(button, true);
  try {
    await fn();
  } finally {
    busy = false;
    setBusy(button, false);
  }
}

/** 고치는 기억이 있으면 그 카드의 결과 줄에 알리고 참 — 다른 동작을 막는다(입력 중인 글이 다시 그리기로 날아가지 않게). */
function blockedByEditing(where) {
  if (editingId === null) return false;
  say(where, t(EDITING_WARN), "log-warning");
  return true;
}

/** 'YYYY-MM-DD HH:MM:SS' → 'YYYY-MM-DD HH:MM'(초를 뗀다). 모양이 다르면 그대로. */
function shortTime(s) {
  const v = String(s || "");
  return /^\d{4}-\d{2}-\d{2} \d{2}:\d{2}/.test(v) ? v.slice(0, 16) : v;
}

/** 기억 '날짜' 칸 — 날짜만(시각은 풍선 도움말). 모양이 다르면 그대로. */
function dateOf(s) {
  const v = String(s || "");
  return /^\d{4}-\d{2}-\d{2}/.test(v) ? v.slice(0, 10) : v;
}

// ── DOM 조립 ─────────────────────────────────────────────────────────────────
/** 탭 DOM을 조립하고 버튼·메모 입력을 배선한 뒤 첫 조회를 시작한다. main.js가 부팅 때 한 번 부른다. */
export function init(_state) {
  document.getElementById("tab-memory").innerHTML = `
    <div class="card" id="mem-card">
      <div class="row card-head"><h3>${t("기억")}</h3><span class="spacer"></span><button id="mem-refresh">${t("새로고침")}</button></div>
      <div class="row">
        <fieldset ${settingAttrs("MEMORY_ENABLE")}><legend>${t("기억 사용")}</legend>
          ${radioHtml("mem-enable", t("예"), "yes", true)}
          ${radioHtml("mem-enable", t("아니오"), "no", false)}
        </fieldset>
        <span id="mem-stats" class="muted"></span>
      </div>
      <div class="card-note">${t("캐릭터가 대화에서 알게 된 나에 관한 것(이름·취향·약속 같은 것)을 뽑아 두었다가 다음 대화에 씁니다. 켜고 끄기는 [설정 적용]으로 저장합니다.")}</div>
    </div>

    <div class="card" id="mem-note-card">
      <h3 id="mem-note-title">${t("직접 남기는 기억")}</h3>
      <div class="row">
        <textarea id="mem-note" class="grow" rows="6" maxlength="2000" aria-labelledby="mem-note-title" aria-describedby="mem-note-count"
                  placeholder="${t("예: 고양이 이름은 복실이다. 다음 달 3일에 이사한다.")}"></textarea>
      </div>
      <div class="row">
        <span id="mem-note-count" class="muted">0 / 2000</span>
        <span id="mem-note-status" class="muted" role="status"></span>
        <span class="spacer"></span>
        <button id="mem-note-save" class="accent">${t("저장")}</button>
      </div>
      ${moreHtml("mem-note-more")}
      <div class="card-note">${t("나에 관해 꼭 기억했으면 하는 것을 적습니다. 기억을 쓰는 동안 늘 대화에 들어갑니다. 캐릭터의 말투·행동은 캐릭터 탭에서 정합니다.")}</div>
    </div>

    <div class="card" id="mem-list-card">
      <h3 id="mem-list-title">${t("기억 목록")}</h3>
      <div class="row"><div id="mem-grid" class="sqlb-grid grow"></div></div>
      <div class="row"><span id="mem-list-status" class="muted" role="status"></span></div>
      ${moreHtml("mem-list-more")}
    </div>

    <div class="card" id="mem-sessions-card">
      <div class="row card-head"><h3 id="mem-sessions-title">${t("대화 목록")}</h3>
        <span id="mem-session-stats" class="muted"></span>
        <span class="spacer"></span>
        <button id="mem-new-conversation">${t("새 대화 시작")}</button>
        <button id="mem-session-refresh">${t("목록 새로고침")}</button>
      </div>
      <div class="row"><span class="muted">
        ${t("[이어서 하기]를 누르면 캐릭터 앱의 다음 말부터 그 대화로 이어집니다(열어 둔 캐릭터 앱의 {0} 창은 다시 여세요). 기억은 모든 대화가 함께 쓰고, 대화를 지우면 그 대화에서 뽑아낸 기억도 지워집니다.", t(NEXT_CLIENT_SCREENS.chatHistory))}
      </span></div>
      <div class="row"><div id="mem-session-grid" class="sqlb-grid grow"></div></div>
      <div class="row"><span id="mem-session-status" class="muted" role="status"></span></div>
      ${moreHtml("mem-session-more")}
    </div>

    <div class="card" id="mem-log-card" data-level="advanced">
      <h3>${t("처리 기록")}</h3>
      <div class="row"><span id="mem-range" class="muted"></span></div>
      <div class="row"><div id="mem-log" class="log-pane grow" style="height:96px"></div></div>
    </div>

    <div class="card danger-card" id="mem-reset-card">
      <h3>${t("초기화")}</h3>
      <div class="row"><span class="muted">${t("지운 기억은 되돌릴 수 없습니다. '직접 남기는 기억' 글은 지우지 않습니다 — 지우려면 그 글 상자를 비우고 [저장]을 누르세요.")}</span></div>
      <div class="row">
        <button id="mem-clear-extracted" class="danger">${t("뽑아낸 기억 모두 지우기")}</button>
        <button id="mem-clear-user" class="danger">${t("직접 적은 기억 모두 지우기")}</button>
      </div>
      <div class="row"><span id="mem-clear-status" class="muted" role="status"></span></div>
      ${moreHtml("mem-clear-more")}
    </div>`;

  document.getElementById("mem-new-conversation").addEventListener("click", onNewConversation);
  document.getElementById("mem-refresh").addEventListener("click", onRefresh);
  document.getElementById("mem-session-refresh").addEventListener("click", onSessionRefresh);
  document.getElementById("mem-clear-extracted").addEventListener("click", onClearExtracted);
  document.getElementById("mem-clear-user").addEventListener("click", onClearUser);
  document.getElementById("mem-note").addEventListener("input", updateNoteCount);
  document.getElementById("mem-note-save").addEventListener("click", onSaveNote);
  // DB 탭이 대화 로그를 초기화하면 추출된 기억도 지워진다 — 옛 목록을 보이지 않게 다시 읽는다(보고서 N2). 캐릭터 앱과 나눈 대화로 목록이
  // 바뀌므로 탭을 열 때도 다시 읽는다. 고치는 중이면 입력을 지키려고 건너뛴다(사용자가 [새로고침]으로 다시 읽는다).
  window.addEventListener("oma:db-changed", () => {
    if (editingId === null) withBusy(null, refresh);
  });
  window.addEventListener("oma:tab-shown", (e) => {
    if (e.detail && e.detail.tab === "memory" && editingId === null) withBusy(null, refresh);
  });
  refresh();
}

// ── 모듈 계약 (main.js) — 키가 있을 때만 반영 ────────────────────────────────
/** 모듈 계약 — MEMORY_ENABLE 값을 라디오에 반영한다(키가 있을 때만). */
export function applyConfig(data) {
  if (!data) return;
  if (data.MEMORY_ENABLE !== undefined && data.MEMORY_ENABLE !== null) {
    setRadio("mem-enable", truthy(data.MEMORY_ENABLE));
  }
}

/** 모듈 계약 — MEMORY_ENABLE 하나를 모은다. 순수 읽기. */
export function collectConfig() {
  return { MEMORY_ENABLE: getRadio("mem-enable") };
}

// ── 조회·렌더 ────────────────────────────────────────────────────────────────
// 내부 조회 — 편집 동작 뒤에 부르므로 busy를 잡지 않는다(호출자의 busy 안에서 돈다).
/** GET /api/memory/facts로 목록·개수를 다시 읽어 그리고, 끝에 메모·대화 목록도 따로 읽는다. 늦게 온 앞 응답은 버린다. */
async function refresh() {
  const seq = ++factsSeq;
  const stats = document.getElementById("mem-stats");
  const failed = (tech) => {
    stats.textContent = "";
    loadFailedSay("list", t("기억 목록을 불러오지 못했습니다 — 잠시 뒤 [새로고침]을 눌러 보세요"), tech);
  };
  try {
    const out = await api.get("/api/memory/facts");
    if (seq !== factsSeq) return;
    if (!out.ok) {
      failed(why(out));
      return;
    }
    loadOk("list");
    facts = out.facts || [];
    const parts = [t("기억 {0}개 (최대 {1}개)", out.count ?? facts.length, out.max ?? "-")];
    if (out.enabled === false) parts.push(t("지금은 꺼져 있어 대화에 쓰지 않습니다"));
    stats.textContent = parts.join(" · ");
    document.getElementById("mem-range").textContent = memoryRangeText(out).join(" · ");
    renderGrid();
  } catch (err) {
    if (seq !== factsSeq) return;
    failed(why(err));
  } finally {
    await loadNote();     // 사실 조회 성공·실패와 무관하게 메모는 따로 읽는다
    await loadSessions(); // 대화 목록도 — 이어서 하기·새로·삭제 뒤 기억 상태(노출/숨김)와 함께 바뀐다
  }
}

// 고급 '처리 기록'의 두 경계(보고서 U15·세션 2026-10-08) — window_start_log_id: 지금 대화에서 캐릭터가 이어서 보는 범위의 시작(그다음 대화부터 —
// db.fetch_logs_after. 창 안의 대화에서 나온 기억은 '숨김'), last_fact_log_id: 기억 뽑기를 마친 마지막 대화. 0은 "처음부터"·"아직 없음",
// 값이 없으면(구 서버) 생략. current_session_id가 있으면 "현재 대화 #n"도 붙인다.
/** facts 응답의 현재 세션 id와 경계 id 두 개를 사람 말 조각 목록으로("현재 대화 #n"·"현재 대화의 경계: n번 대화 다음부터"·"추출 완료: m번 대화까지"). */
function memoryRangeText(out) {
  const parts = [];
  const sid = out.current_session_id;
  if (sid !== undefined && sid !== null && Number(sid) > 0) parts.push(t("현재 대화 #{0}", sid));
  const start = out.window_start_log_id;
  if (start !== undefined && start !== null) {
    parts.push(Number(start) > 0 ? t("현재 대화의 경계: {0}번 대화 다음부터", start) : t("현재 대화의 경계: 처음부터"));
  }
  const done = out.last_fact_log_id;
  if (done !== undefined && done !== null) {
    parts.push(Number(done) > 0 ? t("추출 완료: {0}번 대화까지", done) : t("추출 완료: 아직 없음"));
  }
  return parts;
}

// ── 직접 남기는 기억(사용자 메모) ────────────────────────────────────────────
// 값은 textarea.value로만 읽고 쓴다 — 서버 문자열을 HTML로 해석하지 않는다.
/** 메모 글자 수 표시(현재 / 최대)를 갱신한다. */
function updateNoteCount() {
  const note = document.getElementById("mem-note");
  const count = document.getElementById("mem-note-count");
  if (!note || !count) return;
  count.textContent = `${note.value.length} / ${noteMax}`;
}

/** GET /api/memory/note로 메모와 최대 글자 수를 읽는다. 저장 안 한 편집이 있으면 값은 덮지 않는다. 늦게 온 앞 응답은 버린다. */
async function loadNote() {
  const note = document.getElementById("mem-note");
  if (!note) return;
  const seq = ++noteSeq;
  const failed = (tech) => loadFailedSay("note", t("저장된 글을 불러오지 못했습니다 — 잠시 뒤 [새로고침]을 눌러 보세요"), tech);
  try {
    const out = await api.get("/api/memory/note");
    if (seq !== noteSeq) return;
    if (!out.ok) {
      failed(why(out));
      return;
    }
    loadOk("note");
    noteMax = out.max_chars ?? noteMax;
    note.maxLength = noteMax;
    // 저장 안 한 글 지키기 — 사실 편집(수정·삭제·초기화·새로고침) 뒤에도 refresh()가 여기로 오므로, 쓰고 있는 메모를 서버 값으로 덮지 않는다(한도만 갱신)
    if (note.value !== noteLoaded) {
      updateNoteCount();
      return;
    }
    note.value = out.note || "";
    noteLoaded = note.value;
    updateNoteCount();
  } catch (err) {
    if (seq !== noteSeq) return;
    failed(why(err));
  }
}

/** PUT /api/memory/note로 메모를 저장하고 서버 정규화 결과를 되읽는다. 결과는 카드 안 결과 줄에. */
async function saveNote() {
  const note = document.getElementById("mem-note");
  try {
    const out = await api.put("/api/memory/note", { note: note.value });
    if (!out.ok) {
      say("note", t("저장하지 못했습니다 — 잠시 뒤 다시 [저장]을 눌러 보세요"), "log-error", why(out));
      return;
    }
    noteLoaded = note.value;   // 저장한 값을 기준으로 삼아야 loadNote()가 저장 안 한 글로 보지 않는다
    say("note", out.length ? t("저장했습니다 ({0}자)", out.length) : t("비웠습니다 — 이제 직접 남기는 기억이 없습니다"), "log-success");
    await loadNote();          // 서버 strip·정규화 결과를 되읽는다
  } catch (err) {
    say("note", t("저장하지 못했습니다 — 잠시 뒤 다시 [저장]을 눌러 보세요"), "log-error", why(err));
  }
}

/** [저장] 클릭 — saveNote를 busy로 감싼다. */
function onSaveNote() {
  return withBusy(document.getElementById("mem-note-save"), saveNote);
}

/** [새로고침] 클릭 — 고치는 중이면 막고, 아니면 refresh를 busy로 감싼다. */
function onRefresh() {
  if (blockedByEditing("list")) return;
  return withBusy(document.getElementById("mem-refresh"), refresh);
}

// ── 대화 목록(예전 '대화 세션' 카드 — 스펙 2026-10-08 §7, control-panel-ui §4-6) ─────────────────────────────
/** 대화 제목 — 비어 있으면(아직 아무 말도 안 한 대화) "새 대화". 클라이언트 SessionListView.DisplayTitle과 같은 규칙. */
function sessionTitle(s) {
  const title = String(s.title || "").trim();
  return title || t("새 대화");
}

/** GET /api/sessions로 목록·지금 대화를 읽어 그린다(내부 — 호출자의 busy 안에서 돈다). 늦게 온 앞 응답은 버린다. */
async function loadSessions() {
  const stats = document.getElementById("mem-session-stats");
  if (!stats) return;
  const seq = ++sessionsSeq;
  const failed = (tech) => {
    stats.textContent = "";
    loadFailedSay("session", t("대화 목록을 불러오지 못했습니다 — 잠시 뒤 [목록 새로고침]을 눌러 보세요"), tech);
  };
  try {
    const out = await api.get("/api/sessions");
    if (seq !== sessionsSeq) return;
    if (!out.ok) {
      failed(why(out));
      return;
    }
    loadOk("session");
    sessions = out.sessions || [];
    currentSessionId = Number(out.current_session_id) || 0;
    stats.textContent = t("대화 {0}개", sessions.length);
    renderSessions();
  } catch (err) {
    if (seq !== sessionsSeq) return;
    failed(why(err));
  }
}

/** [목록 새로고침] — 고치는 중이면 막고 loadSessions를 busy로 감싼다. */
function onSessionRefresh() {
  if (blockedByEditing("session")) return;
  return withBusy(document.getElementById("mem-session-refresh"), loadSessions);
}

/** 대화 표를 그린다 — 제목·마지막 대화·작업(고급이면 번호·기록 수도 — 칸에 data-level="advanced"). 내용이 지난번과 같으면 그대로 두고,
 *  다시 그리면 포커스를 그 자리 행의 버튼으로(js/row_focus.js — 없으면 카드 제목). */
function renderSessions() {
  const grid = document.getElementById("mem-session-grid");
  if (!grid) return;
  const sig = JSON.stringify([sessions, currentSessionId]);
  if (sig === sessionsSig) return;
  sessionsSig = sig;
  const mark = rememberFocus(grid);
  const table = document.createElement("table");
  const hr = table.createTHead().insertRow();
  for (const [h, advanced] of [["#", true], [t("제목"), false], [t("마지막 대화"), false], [t("기록 수"), true], [t("작업"), false]]) {
    const th = document.createElement("th");
    th.scope = "col";
    th.textContent = h;
    if (advanced) th.dataset.level = "advanced";
    hr.appendChild(th);
  }
  const tbody = table.createTBody();
  if (sessions.length === 0) {
    const td = tbody.insertRow().insertCell();
    td.colSpan = 5;
    td.className = "muted";
    td.textContent = t("아직 대화가 없습니다");
  }
  for (const s of sessions) tbody.appendChild(sessionRow(s));
  grid.replaceChildren(table);
  restoreFocus(grid, mark, document.getElementById("mem-sessions-title"));
}

/** 동작 버튼 하나 — act는 포커스를 되돌릴 때 쓰는 이름(row_focus.js), label은 버튼 글, aria는 화면 낭독 이름. */
function actionButton(act, label, aria, css = "") {
  const b = document.createElement("button");
  b.dataset.act = act;
  b.textContent = label;
  b.setAttribute("aria-label", aria);
  if (css) b.className = css;
  return b;
}

/** 대화 한 행(tr) — 지금 대화에는 '지금 대화' 표시를 붙이고 [이어서 하기]를 끈다. 손으로 붙인 제목은 사용자 데이터(data-user-text). */
function sessionRow(s) {
  const tr = document.createElement("tr");
  tr.dataset.row = String(s.id);
  const isCurrent = Number(s.id) === currentSessionId;
  const title = sessionTitle(s);
  cell(tr, String(s.id), "", true);
  const titleCell = tr.insertCell();
  titleCell.title = title;
  const name = document.createElement("span");
  name.textContent = title;
  if (String(s.title || "").trim()) name.dataset.userText = "";
  titleCell.appendChild(name);
  if (isCurrent) {
    const badge = document.createElement("span");
    badge.className = "session-current";
    badge.textContent = t("지금 대화");
    titleCell.append(" ", badge);
  }
  cell(tr, shortTime(s.updated_at), s.updated_at || "");
  cell(tr, String(s.count ?? 0), "", true);
  const td = tr.insertCell();
  const sw = actionButton("switch", t("이어서 하기"), t("'{0}' 이어서 하기", title));
  sw.disabled = isCurrent;
  if (isCurrent) sw.title = t("지금 이어지고 있는 대화입니다");
  sw.addEventListener("click", () => onSwitchSession(s, sw));
  const rn = actionButton("rename", t("이름 바꾸기"), t("'{0}' 이름 바꾸기", title));
  rn.addEventListener("click", () => onRenameSession(s, rn));
  const del = actionButton("delete", t("삭제"), t("'{0}' 삭제", title), "danger");
  del.addEventListener("click", () => onDeleteSession(s, del));
  td.append(sw, " ", rn, " ", del);
  return tr;
}

/**
 * [새 대화 시작](보고서 F3·세션 2026-10-08) — 묻지 않고 POST /api/sessions(지난 대화는 목록에 남아 지워지는 것이 없다 — 공통 설계 §6-2).
 * 다음 말부터 새 대화에 기록한다(기록·기억 그대로, 재시작 없음). 지금 대화가 비어 있으면 서버가 새로 만들지 않는다(created=false →
 * "이미 새 대화"). 결과 뒤 목록·기억을 다시 읽는다. 고치는 중이면 막는다.
 */
function onNewConversation() {
  if (blockedByEditing("session")) return;
  return withBusy(document.getElementById("mem-new-conversation"), async () => {
    try {
      const out = await api.post("/api/sessions");
      if (!out.ok) {
        say("session", t("새 대화를 시작하지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(out));
        return;
      }
      say("session", out.created === false ? t("이미 새 대화입니다 — 지금 대화가 비어 있어 그대로 씁니다")
                                           : t("새 대화를 시작했습니다 — 캐릭터 앱의 다음 말부터 이 대화에 기록됩니다"), "log-success");
      await refresh();
    } catch (err) {
      say("session", t("새 대화를 시작하지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(err));
    }
  });
}

/** [이어서 하기] — POST /api/sessions/{id}/switch. 캐릭터 앱의 다음 말부터 그 대화로 이어진다(열린 대화 기록 창은 다시 열어야 맞다). */
function onSwitchSession(s, button) {
  if (blockedByEditing("session")) return;
  return withBusy(button, async () => {
    try {
      const out = await api.post(`/api/sessions/${s.id}/switch`);
      if (!out.ok) {
        say("session", t("그 대화로 바꾸지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(out));
        return;
      }
      say("session", t("'{0}' 대화를 이어서 합니다 — 캐릭터 앱의 다음 말부터 이 대화로 이어집니다", sessionTitle(s)), "log-success");
      await refresh();
    } catch (err) {
      say("session", t("그 대화로 바꾸지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(err));
    }
  });
}

/** [이름 바꾸기] — prompt()로 새 이름(1~TITLE_MAX자, 기본값은 원제목 — 제목 없는 대화는 빈 칸). 취소·빈 값·그대로면 아무것도 안 하고,
 *  너무 길면 묻지 않고 알린다. PUT /api/sessions/{id}. */
function onRenameSession(s, button) {
  if (blockedByEditing("session")) return;
  if (busy) return;   // 다른 요청이 도는 중이면 묻지도 않는다 — 묻고 나서 withBusy가 조용히 버리면 입력이 헛되다
  // 원제목 — 서버는 title이 ''일 때만 자동 제목을 채운다. 표시용 "새 대화"를 기본값으로 주면 그냥 확인만 해도 손 제목으로 박혀 자동 제목이 막힌다
  const raw = String(s.title || "").trim();
  const next = prompt(t("새 이름(1~{0}자)", TITLE_MAX), raw);
  if (next === null) return;
  const cleaned = next.trim();
  if (!cleaned || cleaned === raw) return;   // 빈 값·바뀐 게 없으면 헛 요청·헛 알림 없이 끝
  if (cleaned.length > TITLE_MAX) {
    say("session", t("대화 이름은 {0}자까지 쓸 수 있습니다 — [이름 바꾸기]를 다시 눌러 줄여 주세요", TITLE_MAX), "log-warning");
    return;
  }
  return withBusy(button, async () => {
    try {
      const out = await api.put(`/api/sessions/${s.id}`, { title: cleaned });
      if (!out.ok) {
        say("session", t("대화 이름을 바꾸지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(out));
        return;
      }
      say("session", t("대화 이름을 바꿨습니다"), "log-success");
      await loadSessions();
    } catch (err) {
      say("session", t("대화 이름을 바꾸지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(err));
    }
  });
}

/** [삭제] — 확인 한 번 뒤 DELETE /api/sessions/{id}. 그 대화와 거기서 뽑아낸 기억이 지워진다. 고치는 중이면 막는다. */
function onDeleteSession(s, button) {
  if (blockedByEditing("session")) return;
  return withBusy(button, async () => {
    if (!confirm(t("'{0}' 대화를 지울까요?", sessionTitle(s)) + "\n"
        + t("이 대화와 이 대화에서 뽑아낸 기억이 지워집니다. 되돌릴 수 없습니다."))) return;
    try {
      const out = await api.del(`/api/sessions/${s.id}`);
      if (!out.ok) {
        say("session", t("대화를 지우지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(out));
        return;
      }
      say("session", t("대화를 지웠습니다"), "log-success");
      await refresh();
    } catch (err) {
      say("session", t("대화를 지우지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(err));
    }
  });
}

// ── 기억 목록 ────────────────────────────────────────────────────────────────
/** 기억의 상태 키 — user(직접 적음) / visible(노출) / hidden(숨김). */
function statusOf(f) {
  if (f.origin === "user") return "user";
  return f.visible ? "visible" : "hidden";
}

/** 행에 td 하나를 textContent로 추가한다(title은 선택, advanced면 '고급 설정 보기'를 켜야 보이는 칸). */
function cell(tr, text, title = "", advanced = false) {
  const td = tr.insertCell();
  td.textContent = text;
  if (title) td.title = title;
  if (advanced) td.dataset.level = "advanced";
  return td;
}

/** 기억 표를 그린다 — 열은 내용·분류·날짜·작업(고급이면 번호·상태·출처도). 고치는 줄은 editRow, 나머지는 viewRow. 내용(+고치는 줄)이
 *  지난번과 같으면 그대로 둔다(서명). 고치는 줄을 열었으면 그 입력 칸에, 아니면 그 자리 행의 버튼(없으면 카드 제목)에 포커스를 준다. */
function renderGrid() {
  const grid = document.getElementById("mem-grid");
  // 고치던 항목이 목록에서 사라졌으면(삭제·초기화·다른 창) 고치기 상태를 정리한다
  if (editingId !== null && !facts.some((f) => f.id === editingId)) editingId = null;
  const sig = JSON.stringify([facts, editingId]);
  if (sig === factsSig) return;
  factsSig = sig;
  const mark = rememberFocus(grid);
  const table = document.createElement("table");
  const hr = table.createTHead().insertRow();
  for (const [h, advanced] of [["#", true], [t("내용"), false], [t("분류"), false], [t("날짜"), false],
                                [t("상태"), true], [t("출처"), true], [t("작업"), false]]) {
    const th = document.createElement("th");
    th.scope = "col";
    th.textContent = h;
    if (advanced) th.dataset.level = "advanced";
    hr.appendChild(th);
  }
  const tbody = table.createTBody();
  if (facts.length === 0) {
    const td = tbody.insertRow().insertCell();
    td.colSpan = 7;
    td.className = "muted";
    td.textContent = t("아직 기억이 없습니다 — 대화를 나누면 캐릭터가 나에 관한 것을 뽑아 둡니다");
  }
  for (const f of facts) tbody.appendChild(f.id === editingId ? editRow(f) : viewRow(f));
  grid.replaceChildren(table);
  const editing = grid.querySelector('tr[data-editing] input[type="text"]');
  if (editing) editing.focus();
  else restoreFocus(grid, mark, document.getElementById("mem-list-title"));
}

/** 보기 줄(tr) — 번호(고급)·내용(사용자 데이터)·분류·날짜·상태(고급)·출처(고급) + [수정]/[삭제]. */
function viewRow(f) {
  const tr = document.createElement("tr");
  tr.dataset.row = String(f.id);
  cell(tr, String(f.id), "", true);
  cell(tr, f.content, f.content).dataset.userText = "";
  cell(tr, LABEL[f.category] ? t(LABEL[f.category]) : f.category);
  cell(tr, dateOf(f.updated_at), f.updated_at || "");
  const status = statusOf(f);
  cell(tr, t(STATUS_WORDS[status]), t(STATUS_TIPS[status]), true);
  const sources = f.sources || [];
  cell(tr, sources.length ? sources.join(", ") : "—",
       sources.length ? t("이 기억을 뽑은 대화 기록 번호") : t("직접 적은 기억이라 뽑은 대화가 없습니다"), true);
  const td = tr.insertCell();
  const snippet = String(f.content || "").slice(0, 40);
  const edit = actionButton("edit", t("수정"), t("'{0}' 수정", snippet));
  edit.addEventListener("click", () => {
    if (blockedByEditing("list")) return;
    editingId = f.id;
    renderGrid();
  });
  const del = actionButton("delete", t("삭제"), t("'{0}' 삭제", snippet), "danger");
  del.disabled = editingId !== null;       // 고치는 중엔 다른 행 삭제 금지(행 밀림으로 입력 내용 유실 방지)
  del.addEventListener("click", () => onDelete(f, del));
  td.append(edit, " ", del);
  return tr;
}

/** 고치는 줄(tr) — 내용 input·분류 select + [저장]/[취소], Enter 저장·Esc 취소. 다른 칸은 보기 줄과 같은 자리. */
function editRow(f) {
  const tr = document.createElement("tr");
  tr.dataset.row = String(f.id);
  tr.dataset.editing = "";
  cell(tr, String(f.id), "", true);
  const input = document.createElement("input");
  input.type = "text";
  input.maxLength = 120;
  input.value = f.content;
  input.style.width = "100%";
  input.setAttribute("aria-label", t("고칠 내용"));
  tr.insertCell().appendChild(input);
  const sel = document.createElement("select");
  sel.innerHTML = categoryOptions(f.category);     // 고정 목록(CATEGORIES)만 — 서버 문자열 아님
  sel.setAttribute("aria-label", t("분류"));
  tr.insertCell().appendChild(sel);
  cell(tr, dateOf(f.updated_at), f.updated_at || "");
  cell(tr, t(STATUS_WORDS[statusOf(f)]), "", true);
  cell(tr, "", "", true);
  const td = tr.insertCell();
  const save = actionButton("save", t("저장"), t("고친 기억 저장"), "accent");
  save.addEventListener("click", () => onSave(f.id, input.value, sel.value, save));
  const cancel = actionButton("cancel", t("취소"), t("고치기 취소"));
  cancel.addEventListener("click", () => { editingId = null; renderGrid(); });
  td.append(save, " ", cancel);
  input.addEventListener("keydown", (ev) => {
    if (ev.key === "Enter" && !ev.isComposing) onSave(f.id, input.value, sel.value, save);
    if (ev.key === "Escape") { editingId = null; renderGrid(); }
  });
  return tr;
}

// ── 편집 동작 ────────────────────────────────────────────────────────────────
/** 고친 기억 저장 — PUT /api/memory/facts/{id}. 빈 내용은 저장하지 않는다(그 줄에 머문다). 고친 기억은 직접 적은 기억이 된다. */
function onSave(id, content, category, button) {
  return withBusy(button, async () => {
    const cleaned = content.trim();
    if (!cleaned) {
      say("list", t("내용이 비어 있어 저장하지 않았습니다 — 내용을 적거나 [취소]를 누르세요"), "log-warning");
      return;
    }
    try {
      const out = await api.put(`/api/memory/facts/${id}`, { content: cleaned, category });
      if (!out.ok) {
        say("list", t("기억을 고치지 못했습니다 — 잠시 뒤 다시 [저장]을 눌러 보세요"), "log-error", why(out));
        return;
      }
      editingId = null;
      say("list", t("고쳤습니다 — 이제 직접 적은 기억으로 남습니다"), "log-success");
      await refresh();
    } catch (err) {
      say("list", t("기억을 고치지 못했습니다 — 잠시 뒤 다시 [저장]을 눌러 보세요"), "log-error", why(err));
    }
  });
}

/** [삭제] — 확인 뒤 DELETE /api/memory/facts/{id}. */
function onDelete(f, button) {
  if (blockedByEditing("list")) return;
  return withBusy(button, async () => {
    if (!confirm(t("이 기억을 지울까요? 되돌릴 수 없습니다.") + "\n" + f.content)) return;
    try {
      const out = await api.del(`/api/memory/facts/${f.id}`);
      if (!out.ok) {
        say("list", t("기억을 지우지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(out));
        return;
      }
      say("list", t("기억을 지웠습니다"), "log-success");
      await refresh();
    } catch (err) {
      say("list", t("기억을 지우지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(err));
    }
  });
}

// ── 초기화(맨 아래 빨간 카드) ──────────────────────────────────────────────────
/** 범위별 초기화 — POST /api/memory/clear(body.scope). 성공하면 고치기 상태를 풀고 다시 읽은 뒤 응답을, 실패면 결과 줄에 알리고 null. */
async function clearScope(body) {
  try {
    const out = await api.post("/api/memory/clear", body);
    if (!out.ok) {
      say("clear", t("지우지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(out));
      return null;
    }
    editingId = null;
    await refresh();
    return out;
  } catch (err) {
    say("clear", t("지우지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(err));
    return null;
  }
}

/** [뽑아낸 기억 모두 지우기] — 확인 1번 뒤 scope=extracted. 직접 적은 기억과 '직접 남기는 기억' 글은 남는다. */
function onClearExtracted() {
  if (blockedByEditing("clear")) return;
  return withBusy(document.getElementById("mem-clear-extracted"), async () => {
    if (!confirm(t("대화에서 뽑아낸 기억을 모두 지울까요?") + "\n"
        + t("직접 적은 기억과 '직접 남기는 기억' 글은 남습니다. 되돌릴 수 없습니다."))) return;
    const out = await clearScope({ scope: "extracted" });
    if (out) say("clear", t("뽑아낸 기억 {0}개를 지웠습니다", out.deleted ?? 0), "log-success");
  });
}

/** [직접 적은 기억 모두 지우기] — 개수 확인·확인 2번 뒤 scope=user. 없으면 묻지 않고 알린다. '직접 남기는 기억' 글은 남는다. */
function onClearUser() {
  if (blockedByEditing("clear")) return;
  return withBusy(document.getElementById("mem-clear-user"), async () => {
    const n = facts.filter((f) => f.origin === "user").length;
    if (n === 0) {
      say("clear", t("직접 적은 기억이 없습니다"), "log-warning");
      return;
    }
    if (!confirm(t("직접 적거나 고친 기억 {0}개를 지울까요?", n) + "\n" + t("'직접 남기는 기억' 글은 남습니다."))) return;
    if (!confirm(t("정말로 지웁니다. 되돌릴 수 없습니다."))) return;
    const out = await clearScope({ scope: "user" });
    if (out) say("clear", t("직접 적은 기억 {0}개를 지웠습니다", out.deleted ?? 0), "log-success");
  });
}
```


- [ ] **Step 4: `client_screens.js` — 덩어리 2에서 바뀔 화면 이름**

머리 주석(5b가 고친 '부르는 곳' 줄은 건드리지 않는다)과 파일 끝 덧붙이기(Edit 도구):

client_screens.js — 머리 주석:

바꾸기 전:
```js
// 모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다, 쓰는 곳에서 t(). 아직 쓰지 않는 이름('대화 기록' 창)은 그 문구를 쓰는
// 탭별 기본 화면 단계에서 더한다. 아무것도 import하지 않는다.
```
바꾼 뒤:
```js
// 모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다, 쓰는 곳에서 t(). 캐릭터 앱이 덩어리 2에서 이름을 바꿀 화면('대화 기록' 창 — 지금
// 이름 '로그')은 맨 아래 NEXT_CLIENT_SCREENS에 둔다(탭별 기본 화면 5c). 아무것도 import하지 않는다.
```

client_screens.js 끝에 덧붙인다:

```js

// 캐릭터 앱이 덩어리 2에서 새 이름으로 바꿀 화면(스펙 2026-10-13 control-panel-ui §4-6·§11) — 관리 패널은 스펙대로 새 이름을 먼저 쓴다.
// 캐릭터 앱 번역 표에는 아직 없어 영어는 용어 사전(scripts/ui/terms.json glossary — '대화 기록' = chat history)을 따른다. 캐릭터 앱이
// 이름을 바꾸면 위 CLIENT_SCREENS로 옮긴다(그때부터 영어를 캐릭터 앱 번역 표와 맞추는 검사를 받는다).
// 부르는 곳: tabs/memory.js(기억 탭 '대화 목록' 안내).
export const NEXT_CLIENT_SCREENS = {
  chatHistory: "대화 기록", // loc-key — 캐릭터 앱의 대화 기록 창(지금 이름 '로그', 영어 Log)
};
```


- [ ] **Step 5: `busy.js` 머리 주석·스타일**

busy.js — 머리 주석:

바꾸기 전:
```js
// [삭제])도 부른다.
```
바꾼 뒤:
```js
// [삭제])·tabs/memory.js(기억 탭의 누른 버튼)도 부른다.
```


`OpenMascotAI_Server/Ui/web/css/style.css` 끝에 덧붙인다(Task 1이 만든 5c 구역 뒤 — 5b 덧붙이기가 그 뒤에 있으면 맨 끝에):

style.css 끝에 덧붙인다:

```css
/* 기억 탭(tabs/memory.js) '초기화' 카드 — 빨간 테두리·제목(위험한 동작은 [새로고침] 같은 버튼과 떨어진 빨간 카드에, 공통 설계 §6-2).
   제목 글자 대비는 --err 그대로(--panel 위 5.1:1) */
.card.danger-card { border-color: var(--err); }
.danger-card > h3 { color: var(--err); }
/* 대화 목록의 '지금 대화' 표시 — '저장해 둔 캐릭터' 표의 '사용 중'(.profile-current)과 같은 모양 */
.session-current {
  padding: 0 6px;
  border: 1px solid var(--accent);
  border-radius: 10px;
  color: #8fb4ff;
  font-size: 11px;
  font-weight: 600;
}
/* 대화 목록 표의 줄은 누르는 곳이 아니다(버튼만) — 기억 목록(#mem-grid)과 같다 */
#mem-session-grid tbody tr { cursor: default; }
```


- [ ] **Step 6: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5c_task4.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "'{0}' 대화를 이어서 합니다 — 캐릭터 앱의 다음 말부터 이 대화로 이어집니다",
    "ctx": "",
    "en": "Continuing '{0}' - the character app picks up this conversation from its next message"
  },
  {
    "ko": "'{0}' 대화를 지울까요?",
    "ctx": "",
    "en": "Delete the conversation '{0}'?"
  },
  {
    "ko": "'{0}' 수정",
    "ctx": "",
    "en": "Edit '{0}'"
  },
  {
    "ko": "'{0}' 이름 바꾸기",
    "ctx": "",
    "en": "Rename '{0}'"
  },
  {
    "ko": "'{0}' 이어서 하기",
    "ctx": "",
    "en": "Continue '{0}'"
  },
  {
    "ko": "'직접 남기는 기억' 글은 남습니다.",
    "ctx": "",
    "en": "Your 'Notes to remember' text stays."
  },
  {
    "ko": "[이어서 하기]를 누르면 캐릭터 앱의 다음 말부터 그 대화로 이어집니다(열어 둔 캐릭터 앱의 {0} 창은 다시 여세요). 기억은 모든 대화가 함께 쓰고, 대화를 지우면 그 대화에서 뽑아낸 기억도 지워집니다.",
    "ctx": "",
    "en": "Press [Continue] and the character app carries on with that conversation from its next message (reopen the character app's {0} window if it is open). All conversations share the same memory, and deleting a conversation also deletes the memories taken from it."
  },
  {
    "ko": "고쳤습니다 — 이제 직접 적은 기억으로 남습니다",
    "ctx": "",
    "en": "Edited - it now stays as a memory you wrote"
  },
  {
    "ko": "고치고 있는 기억이 있습니다 — 먼저 [저장]이나 [취소]를 누르세요",
    "ctx": "",
    "en": "A memory is being edited - press [Save] or [Cancel] first"
  },
  {
    "ko": "고치기 취소",
    "ctx": "",
    "en": "Cancel editing"
  },
  {
    "ko": "고친 기억 저장",
    "ctx": "",
    "en": "Save the edited memory"
  },
  {
    "ko": "고칠 내용",
    "ctx": "",
    "en": "New content"
  },
  {
    "ko": "그 대화로 바꾸지 못했습니다 — 잠시 뒤 다시 해 보세요",
    "ctx": "",
    "en": "Couldn't switch to that conversation - please try again in a moment"
  },
  {
    "ko": "기록 수",
    "ctx": "",
    "en": "Entries"
  },
  {
    "ko": "기억 {0}개 (최대 {1}개)",
    "ctx": "",
    "en": "{0} memories (up to {1})"
  },
  {
    "ko": "기억 목록을 불러오지 못했습니다 — 잠시 뒤 [새로고침]을 눌러 보세요",
    "ctx": "",
    "en": "Couldn't load the memory list - press [Refresh] in a moment"
  },
  {
    "ko": "기억 사용",
    "ctx": "",
    "en": "Use memory"
  },
  {
    "ko": "기억을 고치지 못했습니다 — 잠시 뒤 다시 [저장]을 눌러 보세요",
    "ctx": "",
    "en": "Couldn't edit the memory - press [Save] again in a moment"
  },
  {
    "ko": "기억을 지우지 못했습니다 — 잠시 뒤 다시 해 보세요",
    "ctx": "",
    "en": "Couldn't delete the memory - please try again in a moment"
  },
  {
    "ko": "기억을 지웠습니다",
    "ctx": "",
    "en": "Memory deleted"
  },
  {
    "ko": "나에 관해 꼭 기억했으면 하는 것을 적습니다. 기억을 쓰는 동안 늘 대화에 들어갑니다. 캐릭터의 말투·행동은 캐릭터 탭에서 정합니다.",
    "ctx": "",
    "en": "Write what you want the character to always remember about you. While memory is on, it always goes into the chat. The character's speech and behavior are set on the Character tab."
  },
  {
    "ko": "날짜",
    "ctx": "",
    "en": "Date"
  },
  {
    "ko": "내용이 비어 있어 저장하지 않았습니다 — 내용을 적거나 [취소]를 누르세요",
    "ctx": "",
    "en": "Not saved because it is empty - write something or press [Cancel]"
  },
  {
    "ko": "노출",
    "ctx": "",
    "en": "In use"
  },
  {
    "ko": "대화 {0}개",
    "ctx": "",
    "en": "{0} conversations"
  },
  {
    "ko": "대화 기록",
    "ctx": "",
    "en": "Chat history"
  },
  {
    "ko": "대화 목록",
    "ctx": "",
    "en": "Conversations"
  },
  {
    "ko": "대화 목록을 불러오지 못했습니다 — 잠시 뒤 [목록 새로고침]을 눌러 보세요",
    "ctx": "",
    "en": "Couldn't load the conversations - press [Refresh list] in a moment"
  },
  {
    "ko": "대화 이름은 {0}자까지 쓸 수 있습니다 — [이름 바꾸기]를 다시 눌러 줄여 주세요",
    "ctx": "",
    "en": "A conversation name can be up to {0} characters - press [Rename] again and shorten it"
  },
  {
    "ko": "대화 이름을 바꾸지 못했습니다 — 잠시 뒤 다시 해 보세요",
    "ctx": "",
    "en": "Couldn't rename the conversation - please try again in a moment"
  },
  {
    "ko": "대화 이름을 바꿨습니다",
    "ctx": "",
    "en": "Conversation renamed"
  },
  {
    "ko": "대화를 지우지 못했습니다 — 잠시 뒤 다시 해 보세요",
    "ctx": "",
    "en": "Couldn't delete the conversation - please try again in a moment"
  },
  {
    "ko": "대화를 지웠습니다",
    "ctx": "",
    "en": "Conversation deleted"
  },
  {
    "ko": "대화에 함께 넣는 기억입니다",
    "ctx": "",
    "en": "This memory goes into the chat"
  },
  {
    "ko": "대화에서 뽑아낸 기억을 모두 지울까요?",
    "ctx": "",
    "en": "Delete all memories taken from your chats?"
  },
  {
    "ko": "마지막 대화",
    "ctx": "",
    "en": "Last chat"
  },
  {
    "ko": "비웠습니다 — 이제 직접 남기는 기억이 없습니다",
    "ctx": "",
    "en": "Cleared - there are no notes to remember now"
  },
  {
    "ko": "뽑아낸 기억 {0}개를 지웠습니다",
    "ctx": "",
    "en": "Deleted {0} memories taken from chats"
  },
  {
    "ko": "뽑아낸 기억 모두 지우기",
    "ctx": "",
    "en": "Delete all memories taken from chats"
  },
  {
    "ko": "새 대화를 시작하지 못했습니다 — 잠시 뒤 다시 해 보세요",
    "ctx": "",
    "en": "Couldn't start a new conversation - please try again in a moment"
  },
  {
    "ko": "새 대화를 시작했습니다 — 캐릭터 앱의 다음 말부터 이 대화에 기록됩니다",
    "ctx": "",
    "en": "Started a new conversation - the character app's next message is recorded there"
  },
  {
    "ko": "새 이름(1~{0}자)",
    "ctx": "",
    "en": "New name (1-{0} characters)"
  },
  {
    "ko": "숨김",
    "ctx": "",
    "en": "Hidden"
  },
  {
    "ko": "아직 기억이 없습니다 — 대화를 나누면 캐릭터가 나에 관한 것을 뽑아 둡니다",
    "ctx": "",
    "en": "No memories yet - as you chat, the character picks up things about you"
  },
  {
    "ko": "아직 대화가 없습니다",
    "ctx": "",
    "en": "No conversations yet"
  },
  {
    "ko": "예: 고양이 이름은 복실이다. 다음 달 3일에 이사한다.",
    "ctx": "",
    "en": "e.g. My cat's name is Boksil. I'm moving on the 3rd of next month."
  },
  {
    "ko": "이 기억을 뽑은 대화 기록 번호",
    "ctx": "",
    "en": "Numbers of the chat entries this memory was taken from"
  },
  {
    "ko": "이 기억을 뽑은 대화가 아직 최근 대화 안에 있어 따로 넣지 않습니다",
    "ctx": "",
    "en": "The chat this memory came from is still in the recent conversation, so it isn't added separately"
  },
  {
    "ko": "이 기억을 지울까요? 되돌릴 수 없습니다.",
    "ctx": "",
    "en": "Delete this memory? It can't be undone."
  },
  {
    "ko": "이 대화와 이 대화에서 뽑아낸 기억이 지워집니다. 되돌릴 수 없습니다.",
    "ctx": "",
    "en": "The conversation and the memories taken from it will be deleted. It can't be undone."
  },
  {
    "ko": "이름 바꾸기",
    "ctx": "",
    "en": "Rename"
  },
  {
    "ko": "이미 새 대화입니다 — 지금 대화가 비어 있어 그대로 씁니다",
    "ctx": "",
    "en": "Already a new conversation - the current one is empty, so it is kept"
  },
  {
    "ko": "이어서 하기",
    "ctx": "",
    "en": "Continue"
  },
  {
    "ko": "저장된 글을 불러오지 못했습니다 — 잠시 뒤 [새로고침]을 눌러 보세요",
    "ctx": "",
    "en": "Couldn't load the saved text - press [Refresh] in a moment"
  },
  {
    "ko": "저장하지 못했습니다 — 잠시 뒤 다시 [저장]을 눌러 보세요",
    "ctx": "",
    "en": "Couldn't save - press [Save] again in a moment"
  },
  {
    "ko": "저장했습니다 ({0}자)",
    "ctx": "",
    "en": "Saved ({0} characters)"
  },
  {
    "ko": "지금 대화",
    "ctx": "",
    "en": "Current"
  },
  {
    "ko": "지금 이어지고 있는 대화입니다",
    "ctx": "",
    "en": "This is the conversation in progress"
  },
  {
    "ko": "지금은 꺼져 있어 대화에 쓰지 않습니다",
    "ctx": "",
    "en": "off now, so the chat doesn't use it"
  },
  {
    "ko": "지우지 못했습니다 — 잠시 뒤 다시 해 보세요",
    "ctx": "",
    "en": "Couldn't delete - please try again in a moment"
  },
  {
    "ko": "지운 기억은 되돌릴 수 없습니다. '직접 남기는 기억' 글은 지우지 않습니다 — 지우려면 그 글 상자를 비우고 [저장]을 누르세요.",
    "ctx": "",
    "en": "Deleted memories can't be brought back. Your 'Notes to remember' text is not deleted - to clear it, empty that box and press [Save]."
  },
  {
    "ko": "직접 적거나 고친 기억 {0}개를 지울까요?",
    "ctx": "",
    "en": "Delete the {0} memories you wrote or edited?"
  },
  {
    "ko": "직접 적거나 고친 기억입니다",
    "ctx": "",
    "en": "A memory you wrote or edited"
  },
  {
    "ko": "직접 적은 기억 {0}개를 지웠습니다",
    "ctx": "",
    "en": "Deleted {0} memories you wrote"
  },
  {
    "ko": "직접 적은 기억 모두 지우기",
    "ctx": "",
    "en": "Delete all memories you wrote"
  },
  {
    "ko": "직접 적은 기억과 '직접 남기는 기억' 글은 남습니다. 되돌릴 수 없습니다.",
    "ctx": "",
    "en": "Memories you wrote and your 'Notes to remember' text stay. It can't be undone."
  },
  {
    "ko": "직접 적은 기억이 없습니다",
    "ctx": "",
    "en": "There are no memories you wrote"
  },
  {
    "ko": "직접 적은 기억이라 뽑은 대화가 없습니다",
    "ctx": "",
    "en": "You wrote this memory, so it didn't come from a chat"
  },
  {
    "ko": "직접 적음",
    "ctx": "",
    "en": "Written by you"
  },
  {
    "ko": "처리 기록",
    "ctx": "",
    "en": "Processing log"
  },
  {
    "ko": "초기화",
    "ctx": "",
    "en": "Reset"
  },
  {
    "ko": "캐릭터가 대화에서 알게 된 나에 관한 것(이름·취향·약속 같은 것)을 뽑아 두었다가 다음 대화에 씁니다. 켜고 끄기는 [설정 적용]으로 저장합니다.",
    "ctx": "",
    "en": "The character picks up things about you from your chats (name, likes, plans and so on) and uses them in later chats. Turning it on or off is saved with [Apply settings]."
  },
  {
    "ko": "직접 남기는 기억",
    "ctx": "",
    "en": "Notes to remember"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 7: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `150 passed`(웹 계약 143·문구 게이트 7)

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_routes_sessions.py tests/memory -q -p no:cacheprovider`
Expected: PASS(서버는 그대로 — 기억·대화 목록 API 계약)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): Node 문법 검사 — `tabs/memory.js`·`client_screens.js`·`busy.js`.

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/memory.js OpenMascotAI_Server/Ui/web/js/client_screens.js OpenMascotAI_Server/Ui/web/js/busy.js OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 기억 탭 기본 화면 — '기억'·'직접 남기는 기억'·'기억 목록'(상태·출처는 고급)·'대화 목록'([이어서 하기]·[이름 바꾸기], [새 대화 시작]은 묻지 않음)·고급 '처리 기록'·빨간 '초기화', 카드 안 결과 줄과 '▸ 자세히', 늦은 응답·다시 그리기·포커스

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 5: 마무리 — 데이터 표 안내의 카드 이름, 두 탭 기본 화면 문구 게이트, 숨긴 값 알림이 없는 탭 고정, 스타일 머리 주석, 화면 확인·수집기

남은 것: ① 데이터 탭 '개발자 도구'(데이터 표)의 행 삭제 안내가 옛 카드 이름과 대괄호 탭 이름을 쓴다("[기억] 탭의 대화 세션 카드를 사용하세요" 등 — `db_service.py`, 대괄호는 버튼 이름에만). 바뀐 카드 이름으로 고친다(데이터 탭의 나머지 문구는 데이터 탭 단계). ② 브라우저 수집기(`scripts/ui/collect_panel.py`)는 CI에서 못 돌린다 — 5a처럼 두 탭의 고정 문구를 서버 테스트 게이트(`tests/manager/test_basic_view_copy.py`)로도 지킨다. 세 모듈(`tabs/character.js`·`tabs/character/profiles.js`·`tabs/memory.js`)은 통째로 본다 — 캐릭터 탭은 고급 칸이 없고 기억 탭의 고급 화면 글(번호·상태·출처 열, '처리 기록')도 금지어 없이 썼다. ③ 숨긴 값 알림(스펙 §4 공통·§7): 두 탭의 설정 칸은 모두 기본 단계라 알림이 뜨지 않는다 — 고급 칸이 새로 생기면 먼저 알리도록 계약 테스트로 고정한다(그때 알림 이름은 5a의 드리프트 테스트가 요구한다). ④ 스타일 시트 머리 주석.

**Files:**
- Modify: `OpenMascotAI_Server/Core/manager/db_service.py` (`_BROWSE_DELETE_GUIDE`)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (머리 주석)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_db_service.py`, `OpenMascotAI_Server/tests/manager/test_routes_sessions.py`, `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`(끝에 덧붙이기), `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`(끝에 덧붙이기)

- [ ] **Step 1: 실패하는 테스트 작성 — 데이터 표 안내**

`OpenMascotAI_Server/tests/manager/test_db_service.py`·`OpenMascotAI_Server/tests/manager/test_routes_sessions.py`(Edit 도구):

test_db_service.py — `test_browse_delete_row_whitelists_logs_only`:

바꾸기 전:
```python
    assert out["ok"] is False and "[기억] 탭" in out["error"]
```
바꾼 뒤:
```python
    assert out["ok"] is False and "기억 탭의 '기억 목록'" in out["error"]   # 카드 이름(탭별 기본 화면 5c)
    out = db_service.browse_delete_row("sessions", 1)
    assert out["ok"] is False and "기억 탭의 '대화 목록'" in out["error"]
    out = db_service.browse_delete_row("characterProfiles", 1)
    assert out["ok"] is False and "캐릭터 탭의 '저장해 둔 캐릭터(프로필)'" in out["error"]
```


test_routes_sessions.py — `test_db_browser_refuses_to_delete_session_rows`:

바꾸기 전:
```python
    assert out["ok"] is False and "대화 세션" in out["error"]
```
바꾼 뒤:
```python
    assert out["ok"] is False and "'대화 목록'" in out["error"]   # 기억 탭 카드 이름(탭별 기본 화면 5c)
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_db_service.py tests/manager/test_routes_sessions.py -k "browse_delete_row_whitelists or refuses_to_delete_session_rows" -q -p no:cacheprovider`
Expected: FAIL — `2 failed, 55 deselected`(옛 안내 "[기억] 탭을 사용하세요"·"… 대화 세션 카드 …")

- [ ] **Step 3: `db_service.py` — 데이터 표 안내가 바뀐 카드 이름을 가리킨다**

`OpenMascotAI_Server/Core/manager/db_service.py`(Edit 도구 — 5b는 이 파일을 고치지 않는다):

db_service.py — `_BROWSE_DELETE_GUIDE`:

바꾸기 전:
```python
    "memoryFacts": ui_text("[기억] 탭을 사용하세요"),
    "memoryFactSources": ui_text("[기억] 탭을 사용하세요"),
    "characterProfiles": ui_text("[캐릭터] 탭의 프로필 목록에서 지우세요"),     # 보고서 F16
    "sessions": ui_text("[기억] 탭의 대화 세션 카드를 사용하세요"),   # 스펙 2026-10-08 chat-sessions §7
```
바꾼 뒤:
```python
    # 기억·캐릭터 탭의 카드 이름(스펙 2026-10-13 control-panel-ui §4-5·§4-6 — 탭별 기본 화면 5c). 탭 이름에는 대괄호를 쓰지 않는다(대괄호는 버튼 이름)
    "memoryFacts": ui_text("기억 탭의 '기억 목록'에서 지우세요"),
    "memoryFactSources": ui_text("기억 탭의 '기억 목록'에서 지우세요"),
    "characterProfiles": ui_text("캐릭터 탭의 '저장해 둔 캐릭터(프로필)'에서 지우세요"),     # 보고서 F16
    "sessions": ui_text("기억 탭의 '대화 목록'에서 지우세요"),   # 스펙 2026-10-08 chat-sessions §7
```


- [ ] **Step 4: 두 탭 문구 게이트와 숨긴 값 알림 고정 테스트 덧붙이기**

`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` 끝에 덧붙인다(Edit 도구 — `WEB_JS`·`SCAN`·`_check`는 홈 단계가 이 파일에 둔 것이다. 5b가 끝에 덧붙인 구역이 있으면 그 뒤에):

test_basic_view_copy.py 끝에 덧붙인다:

```python


# ── 웹 캐릭터·기억 탭(스펙 2026-10-13 control-panel-ui §4-5·§4-6·§9-1) — 기본 화면 문구 ─────────────────────────────────────
# 두 탭의 모듈은 통째로 본다 — 캐릭터 탭은 고급 칸이 없고, 기억 탭의 고급 화면(번호·상태·출처 열, '처리 기록' 카드)도 금지어 없이 썼다.
# 사용자 데이터(기억 내용·대화 제목·프로필 이름·캐릭터 이름·컨셉·말투 이름)는 값으로만 들어와 여기 없다. 서버 프로필 문구는 위
# test_character_profile_server_strings_have_no_dev_terms, 컨셉 만들기 서버 문구는 BASIC_VIEW_FILES(concept_gen.py)가 본다.
CHARACTER_MEMORY_WEB_FILES = ("tabs/character.js", "tabs/character/profiles.js", "tabs/memory.js")


def test_character_and_memory_tab_strings_have_no_dev_terms():
    """캐릭터·기억 탭(스펙 2026-10-13 control-panel-ui §4-5·§4-6)의 고정 문구에 금지어가 없다 — 한국어·영어. 문구를 고치며 개발 용어
    (LoRA 단독·DB·토큰·클라이언트·장기기억 등)가 다시 들어오면 실패한다."""
    problems = []
    for rel in CHARACTER_MEMORY_WEB_FILES:
        scan = SCAN.scan_js(f"OpenMascotAI_Server/Ui/web/js/{rel}", (WEB_JS / rel).read_text(encoding="utf-8"))
        keys = sorted({key.ko for key in scan.keys})
        assert keys, f"{rel}: 고정 문구를 하나도 못 찾음 — 경로·추출 규칙 확인"
        problems += [p for k in keys for p in _check(f"web/{rel}", k)]
    assert not problems, "\n".join(problems)
```


`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구 — `_levels_table`·`_setting_marks`는 5a가 이 파일에 둔 것이다):

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_character_and_memory_tabs_hold_only_basic_settings():
    """숨긴 값 알림(스펙 2026-10-13 control-panel-ui §4 공통·§7)은 캐릭터·기억 탭에 뜨지 않는다 — 두 탭의 설정 칸(settingAttrs 표시)은 모두
    기본 단계다(캐릭터 이름·컨셉·컨셉 재료·내 이름·성별·생년월일 / 기억 사용). 고급 화면에만 있는 것(기억 탭 번호·상태·출처 열, '처리 기록'
    카드)은 설정 값이 아니라 data-level="advanced" 표시뿐이다. 두 탭에 고급 설정 칸이 새로 생기면 이 검사가 먼저 알리고, 그 키의 알림
    이름(hidden_values.js NOTICE_NAMES)은 test_hidden_values_notice_names_every_advanced_field가 요구한다."""
    table = _levels_table()
    marks = _setting_marks()
    char_keys = {k for keys in marks["tabs/character.js"] for k in keys}
    assert char_keys == {"USER_NAME", "USER_GENDER", "USER_BIRTH", "CHARACTER_NAME", "CHARACTER_PROFILE", "CHARACTER_CONCEPT"}, char_keys
    assert {k for keys in marks["tabs/memory.js"] for k in keys} == {"MEMORY_ENABLE"}
    for key in char_keys | {"MEMORY_ENABLE"}:
        assert table[key] == "basic", f"{key}: 캐릭터·기억 탭의 칸은 기본 화면"
    names = re.search(r"export const NOTICE_NAMES = \{([\s\S]*?)\n\};", _read("hidden_values.js")).group(1)
    assert not [k for k in char_keys | {"MEMORY_ENABLE"} if f"{k}:" in names], "기본 칸은 숨긴 값 알림 이름이 없다"
    mem = _read("tabs/memory.js")
    assert '<div class="card" id="mem-log-card" data-level="advanced">' in mem and "data-setting" not in mem
```


이 둘은 Task 1~4가 이미 맞춰 두었으므로 지금 통과해야 한다 — 실패하면 그 문구·칸을 고친다(목록에서 빼지 않는다).

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_basic_view_copy.py tests/manager/test_web_ui_static.py -k "character_and_memory_tab_strings or hold_only_basic_settings" -q -p no:cacheprovider`
Expected: PASS — `2 passed, 150 deselected`

- [ ] **Step 5: 게이트가 잡는지 확인(일부러 넣었다가 되돌리기)**

`OpenMascotAI_Server/Ui/web/js/tabs/memory.js`의 상태 낱말 하나에 금지어를 잠깐 넣는다(Edit 도구):

바꾸기 전:
```js
  visible: "노출", // loc-key
```
바꾼 뒤:
```js
  visible: "노출(DB)", // loc-key
```

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_basic_view_copy.py -k "character_and_memory_tab_strings" -q -p no:cacheprovider`
Expected: FAIL — `1 failed, 7 deselected` — 실패 줄에 `web/tabs/memory.js [ko] data-terms: 'DB'`와 `[en] 번역 없음: '노출(DB)'`.

곧바로 되돌린다(Edit 도구):

바꾸기 전:
```js
  visible: "노출(DB)", // loc-key
```
바꾼 뒤:
```js
  visible: "노출", // loc-key
```

`git diff --stat OpenMascotAI_Server/Ui/web/js/tabs/memory.js`가 아무것도 보이지 않아야 한다(되돌렸다 — Task 4 커밋 그대로).

- [ ] **Step 6: 스타일 시트 머리 주석**

`OpenMascotAI_Server/Ui/web/css/style.css`(Edit 도구). 5b가 머리 주석의 5a 줄 끝을 "→"로 바꾸고 5b 줄을 더했으므로, 이 편집은 그 아래 "문자열 값(content: 등)…" 줄 앞에 5c 줄을 넣고 W3 줄의 옛 배지 이름만 고친다:

style.css — 머리 주석:

바꾸기 전:
```css
   W3 서버 기능 화면(바로 적용 배지·대화 상자·진단 묶음 미리보기·자동 시작·접속 토큰·캐릭터 프로필·대화 내보내기·미리 듣기) →
```
바꾼 뒤:
```css
   W3 서버 기능 화면('재시작 없음' 표시·대화 상자·진단 묶음 미리보기·자동 시작·접속 토큰·캐릭터 프로필·대화 내보내기·미리 듣기) →
```

style.css — 머리 주석:

바꾸기 전:
```css
   문자열 값(content: 등)에 한국어를 넣지 않는다(i18n 게이트).
```
바꾼 뒤:
```css
   → 탭별 기본 화면 5c(캐릭터 접기 안 칸 줄·[컨셉 만들기] 줄 간격 → 기억 탭 빨간 '초기화' 카드·'지금 대화' 표시).
   문자열 값(content: 등)에 한국어를 넣지 않는다(i18n 게이트).
```


- [ ] **Step 7: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5c_task5.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "기억 탭의 '기억 목록'에서 지우세요",
    "ctx": "",
    "en": "Delete them in 'Memory list' on the Memory tab"
  },
  {
    "ko": "기억 탭의 '대화 목록'에서 지우세요",
    "ctx": "",
    "en": "Delete them in 'Conversations' on the Memory tab"
  },
  {
    "ko": "캐릭터 탭의 '저장해 둔 캐릭터(프로필)'에서 지우세요",
    "ctx": "",
    "en": "Delete them in 'Saved characters (profiles)' on the Character tab"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 8: 테스트 전체(웹 계약·문구 게이트·번역·관련 서버 테스트)**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `152 passed`(웹 계약 144·문구 게이트 8)

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_db_service.py tests/manager/test_routes_sessions.py tests/manager/test_routes_profiles.py tests/manager/test_routes_character.py tests/manager/test_concept_gen.py tests/memory -q -p no:cacheprovider`
Expected: PASS

Run(저장소 루트): `$PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider`
Expected: PASS(번역 게이트 44개 포함, playwright가 없는 환경이라 1개 건너뜀)

서버 테스트 전체는 CPU를 오래 쓰므로(이 PC의 멈춤 이력) 이 단계의 커밋 뒤 한 번만, 다른 무거운 작업이 없을 때 돌린다: `$PY -m pytest -q -p no:cacheprovider -x`(`OpenMascotAI_Server` 폴더) — 실패가 있으면 이 계획이 고친 파일과 관련된 것인지 먼저 본다.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/db_service.py OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_db_service.py OpenMascotAI_Server/tests/manager/test_routes_sessions.py OpenMascotAI_Server/tests/manager/test_basic_view_copy.py OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "test(web): 캐릭터·기억 탭 기본 화면 문구 금지어 게이트(한국어·영어)와 숨긴 값 알림 없는 탭 고정, 데이터 표 행 삭제 안내가 바뀐 카드 이름을 가리킴, 스타일 시트 머리 주석

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

- [ ] **Step 10: 관리 서버를 새 코드로 띄워 두 탭 확인**

실제 관리 패널(`openmascotai.py`, 3990~4009)·5a 확인(3985)·5b 확인(3986)과 겹치지 않게 **3987** 포트를 쓴다. 먼저 비어 있는지 본다(PowerShell): `Get-NetTCPConnection -LocalPort 3987 -State Listen -ErrorAction SilentlyContinue` — 결과가 없어야 한다. 기동 점검을 끈 확인용 실행기를 저장소 밖(자기 스크래치 폴더)에 Write 도구로 만든다(5a Task 10의 것과 같고 기본 포트만 다르다). **끌 때는 띄울 때 받은 프로세스 번호(PID)만 쓴다** — 다른 작업도 같은 이름(`probe_run_manager.py`)의 실행기를 띄우므로 스크립트 이름으로 골라 끄면 남의 확인 서버까지 꺼진다.

`<스크래치 폴더>/probe_run_manager.py`:

```python
# 확인용 관리 서버 — scripts/docs/run_manager.py와 같지만(HTTP만, 창 없음) 기동 점검(데이터 자동 백업·서버 자동 시작·
# 업데이트 확인)을 끈다(run_startup_checks=False) — 화면만 보는 확인이라 data/에 아무것도 쓰지 않고 서버도 켜지 않는다.
# 사용: python probe_run_manager.py --port 3987
import argparse
import sys

sys.path.insert(0, "C:/Users/RPIO_DEV_EX/Documents/GitHub/OpenMascotAI/scripts/docs")
import run_manager as rm  # 가져오는 순간 작업 폴더·sys.path·FFmpeg 경로가 run_manager.py와 똑같이 맞춰진다


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--port", type=int, default=3987)
    args = parser.parse_args()
    rm.uvicorn.run(rm.create_app(run_startup_checks=False), host="127.0.0.1", port=args.port, log_level="warning")


if __name__ == "__main__":
    main()
```

Run(PowerShell — 띄우고 PID를 적어 둔다):
`$probe = Start-Process -FilePath "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe" -ArgumentList "<스크래치 폴더>/probe_run_manager.py", "--port", "3987" -WindowStyle Hidden -PassThru; $probe.Id`
몇 초 뒤 `Get-NetTCPConnection -LocalPort 3987 -State Listen -ErrorAction SilentlyContinue | Select-Object OwningProcess`에 그 PID가 보이면 준비됐다.

브라우저로 확인한다(개발자 도구 콘솔을 열어 둔다). **이 서버는 실제 데이터(`data/`)를 쓴다 — [설정 적용]·[컨셉 만들기]·[서버 잠시 멈추기]·[프로필로 저장]·[불러오기]·두 탭의 [삭제]·[저장]·[이어서 하기]·[이름 바꾸기]·[새 대화 시작]·'초기화' 두 버튼은 누르지 않는다**(동작은 계획을 검증할 때 API 응답을 브라우저에서 가로채 확인했다 — 아래 검증 기록). 칸을 만졌으면 끝에 [변경 취소]로 되돌린다.
- `http://127.0.0.1:3987/?view=simple&lang=ko` — 캐릭터 탭: '이름'(내 이름 — 안내 글 "캐릭터가 나를 부를 이름"·캐릭터 이름·"두 이름은 대화에 그대로 쓰입니다."·'▸ 더 알려 주기'를 누르면 내 성별·내 생년월일) / '컨셉 재료'(제목 옆 '재시작 없음'·안내 한 줄·성격·말투·나와의 관계·호칭·하지 말 것·'▸ 더 자세히 적기'를 누르면 성별·생년월일·1인칭·직업·배경·좋아하는 것·싫어하는 것·[컨셉 만들기] — 서버가 꺼져 있으면 안내 없이 누를 수 있다) / '캐릭터 컨셉 — 대화에 실제로 쓰이는 설명 글'(글 상자, 아래 안내 한 줄) / 맨 아래 '저장해 둔 캐릭터(프로필)'(열 이름·목소리 "감정 N개 바꿈"/"기본 목소리"·캐릭터 말투(LoRA)는 받은 것이면 캐릭터 이름). 기억 탭: '기억'(기억 사용·"기억 N개 (최대 80개)"·한 줄 설명·[새로고침]) / '직접 남기는 기억'([저장]·"캐릭터의 말투·행동은 캐릭터 탭에서 정합니다") / '기억 목록'(내용·분류·날짜·작업) / '대화 목록'(제목·마지막 대화·[이어서 하기]·[이름 바꾸기]·[삭제]·[새 대화 시작]·안내 "…캐릭터 앱의 대화 기록 창…") / 맨 아래 빨간 '초기화'. '장기기억'·'클라이언트'·'로그 창'·'LoRA'(단독)·'DB'·'토큰'은 보이지 않는다.
- `http://127.0.0.1:3987/?view=simple&lang=en` — 같은 화면이 영어로(Names · My name · Concept material · No restart · Create concept · Character concept — the description the chat actually uses · Saved characters (profiles) · Memory · Use memory · Notes to remember · Memory list · Conversations · Continue · Rename · Reset).
- `http://127.0.0.1:3987/?view=advanced` — 기억 목록에 번호·상태·출처 열, 대화 목록에 번호·기록 수 열, '처리 기록' 카드(경계·추출 위치 줄과 처리 기록 창). 두 탭 아래에 숨긴 값 알림 줄은 없다.
- 홈 '처음 설정' ③의 [캐릭터로 가기](③이 보이면)를 누르면 캐릭터 탭이 열리고 첫 제목('이름')에 초점이 간다.
- (서버가 켜져 있다면 — 실제 서버를 켜지 않는다. 이 경우는 검증 기록의 가짜 상태로 확인했다) 캐릭터 탭 [컨셉 만들기] 옆에 "서버가 켜져 있으면 만들 수 없습니다"와 [서버 잠시 멈추기].

- [ ] **Step 11: 두 탭 금지어 0건 확인(수집기)**

Run(저장소 루트 — uv 경로는 작업 환경 참고. 이 PC의 크로미움(1243)과 맞는 playwright를 고정한다):
`uv run --quiet --offline --with "playwright==1.63.0" python scripts/ui/collect_panel.py --base-url http://127.0.0.1:3987 --out .superpowers/ui-audit/after-5c.json`

Expected: 종료 코드 1(다른 탭 안 문구는 뒤 탭별 단계에서 바뀐다). 2(`수집 실패 (…)`)면 3987 서버가 떠 있고 첫 화면이 다 그려지는지 확인해 한 번 더, 그래도 2면 멈추고 그 줄을 보고한다. 두 탭에 위반이 없어야 한다:
`$PY -c "import json,collections,sys; sys.path.insert(0,'scripts/ui'); import check_simple_view as c; items=json.load(open('.superpowers/ui-audit/after-5c.json',encoding='utf-8')); vs=c.check_items(items,c.load_terms()); w=collections.Counter(v.where for v in vs); print(w.most_common()); print('character', w['tab/character'], 'memory', w['tab/memory'], 'home', w['tab/monitoring'], 'sidebar', w['sidebar'])"`
Expected: 마지막 줄 `character 0 memory 0 home 0 sidebar 0`. 앞줄의 `where`별 수를 5a 끝 기준치(캐릭터 2·기억 6)와 나란히 보고에 적는다.

- [ ] **Step 12: 관리 서버 끄기**

Step 10에서 적은 PID만 끈다(PowerShell): `Stop-Process -Id <Step 10의 PID> -Force -Confirm:$false`.
PID를 잃었으면 명령 줄에 **자기 스크래치 폴더 경로**와 `--port 3987`가 모두 든 프로세스만 확인한 뒤 그 번호를 끈다 — `Get-CimInstance Win32_Process -Filter "Name='python.exe'" | Where-Object { $_.CommandLine -like '*<스크래치 폴더>*probe_run_manager.py*--port*3987*' } | Select-Object ProcessId, CommandLine`. 스크립트 이름만으로 고르지 않는다.
그 뒤 `Get-NetTCPConnection -LocalPort 3987 -State Listen -ErrorAction SilentlyContinue` 결과가 없어야 한다.


---

## 이 계획에서 정한 것(스펙이 정하지 않은 부분)

- **'재시작 없음' 이름 세 곳 함께**: 스펙 §4-5가 '컨셉 재료' 카드에 '재시작 없음' 표시를 요구하는데 그 표시는 `main.js`가 `data-apply-keys` 묶음마다 다는 배지(지금 '바로 적용')다. 공통 설계 §6-1의 이름 바꾸기를 배지·[설정 적용] 둘째 줄("변경 있음 (재시작 없음)")·결과 줄("설정 저장됨 — 재시작 없이 반영됐습니다")에 함께 적용했다 — 같은 화면에 두 이름이 섞이지 않게. 동작(재시작 판정·확인 창)은 그대로이고 나머지 저장 모델(§5-2)은 다음 단계.
- **캐릭터 탭 카드 순서·이름**: '이름'(영어 "Names" — 문맥 번역) · '컨셉 재료' · '캐릭터 컨셉 — 대화에 실제로 쓰이는 설명 글' · '저장해 둔 캐릭터(프로필)'. 스펙 문장 "대화에는 맨 아래 '캐릭터 컨셉' 글이 쓰입니다"는 프로필 카드가 맨 아래로 가므로 "바로 아래"로. 재료 이름표: 성격(옛 '성격·특성')·나와의 관계·호칭·하지 말 것, 내 정보: 내 이름·내 성별·내 생년월일. '▸ 더 자세히 적기' 안 순서는 스펙대로 성별·생년월일·1인칭·직업·배경·좋아하는 것·싫어하는 것('1인칭' 이름은 그대로). 재료 키·순서와 저장 형식은 그대로. '내 이름' 칸에 "캐릭터가 나를 부를 이름" 안내 글, '이름' 카드에 "두 이름은 대화에 그대로 쓰입니다."(스펙 "(대화에 바로 쓰임)").
- **[컨셉 만들기] 진행·결과**: 진행 줄은 단계 이름만(서버 이벤트의 같은 뜻 문구는 붙이지 않는다), 이 화면이 요청한 동안만. 끝 단계 이벤트는 그리지 않고 요청 응답이 알린다(이벤트와 응답 순서가 뒤바뀌어도 줄이 덮이지 않게). 실패는 서버의 쉬운 문장 그대로(앞에 "실패:"를 붙이지 않는다 — 대시 겹침), 사유가 없는 응답은 일반 문장, 원문은 '▸ 자세히'. 외부 서비스 안내 "외부 서비스로 만듭니다 — 만들 때마다 쓴 만큼 요금이 나갑니다".
- **서버가 켜져 있을 때**: 상태(로컬 모드 + `status.running`)로도, 409 `code: "server_running"`으로도 같은 줄 "서버가 켜져 있으면 만들 수 없습니다"와 [서버 잠시 멈추기]. [컨셉 만들기]는 그동안 꺼지고(막힌 버튼이라 바쁨 표시가 아니다) 포커스는 [서버 잠시 멈추기]로 넘긴다. [서버 잠시 멈추기]는 홈 [중지]와 같은 `POST /api/server/stop`을 직접 부르고(탭 모듈끼리 import하지 않는다), 멈춘 뒤 안내와 완료 줄에 "홈에서 [시작]"을 덧붙인다(멈춘 서버를 다시 켜는 길 — 대신 켜 주지는 않는다).
- **안내 줄 다시 쓰기**: 게이트(막힘·외부 서비스)가 바뀔 때만 — 상태 프레임마다 방금 결과 줄("완료 — …")을 지우던 동작을 고쳤다.
- **프로필 카드**: 말투 칸은 5a의 `lora_names.js`(받은 것은 캐릭터 이름 — 5b가 영어 이름을 정하면 함께 따라간다), 목소리 칸 "감정 N개 바꿈"/"기본 목소리", 빈 칸 "—". 결과 알림은 지금처럼 사이드바 알림 — [불러오기]가 페이지를 새로 읽어 결과를 넘기는 곳이 사이드바 알림뿐이라 저장·삭제도 같은 곳에 둔다(기억 탭과 다른 까닭). 목록은 탭을 열 때마다 다시 읽는다.
- **서버 문구 셋만**: 프로필 데이터 파일 오류·불러오기 경고(캐릭터 탭 기본 화면에 그대로 보인다)와 데이터 표 안내의 카드 이름. 기억·대화 목록 서버 문구("DB 파일을 열 수 없습니다"·예외 원문)는 웹이 쉬운 문장을 쓰고 서버 글은 '▸ 자세히'로 옮겨 그대로 둔다 — 같은 함수를 캐릭터 앱(WS 대화 세션)도 부른다.
- **기억 탭 결과 자리**: 카드마다 결과 줄 + '▸ 자세히', 사이드바 알림은 쓰지 않는다(같은 결과를 두 live region에서 두 번 읽던 5a 최종 검토 후속을 이 탭에서는 처음부터 피한다). 기록은 System 로그와 이 탭 '처리 기록'(고급)에. 불러오기 실패 줄만 다음에 잘 읽히면 지운다.
- **기억 탭 열**: 스펙의 기본 열(내용·분류·날짜·작업 / 제목·마지막 대화·작업) 밖은 모두 고급 — 번호 열도(스펙 목록에 없음). '대화 목록'의 '상태' 열 대신 제목 옆 '지금 대화' 표시, '건수'는 고급 '기록 수'. 상태 낱말 노출·숨김·직접 적음(뜻은 풍선 도움말), 출처는 대화 기록 번호. 날짜 칸은 날짜만(시각은 풍선), 마지막 대화는 분까지.
- **고급 '처리 기록' 카드**: 스펙 §4-6의 고급 두 가지(현재 대화의 경계·추출 완료 위치, 처리 기록 창)를 한 카드에.
- **확인 창**: [새 대화 시작]만 없앤다(공통 설계 §6-2). 대화·기억 삭제·초기화 두 버튼·프로필 확인 창은 브라우저 기본 창 그대로(다음 단계 §5-1) — 글만 용어 사전대로. 이름 바꾸기 입력 창도 그대로이고, 40자를 넘으면 보내기 전에 알린다(서버가 거절하기 전에).
- **'대화 기록' 창 이름**: 캐릭터 앱은 아직 '로그'라 부르지만 스펙대로 새 이름을 쓴다 — `client_screens.js`의 새 `NEXT_CLIENT_SCREENS`(영어는 용어 사전 "Chat history"). 캐릭터 앱 번역 표와 맞추는 5a 테스트는 지금 쓰는 이름 표(`CLIENT_SCREENS`)만 보게 좁혔다. 덩어리 2에서 캐릭터 앱이 이름을 바꾸면 옮긴다.
- **포커스 규칙(새 공용 `row_focus.js`)**: 표를 다시 그리면 같은 행의 같은 동작 → 그 행의 다른 쓸 수 있는 버튼(예: [이어서 하기]가 꺼지면 [이름 바꾸기]) → 같은 자리 행(지운 행이면 다음 행의 같은 동작) → 카드 제목. 그사이 사용자가 포커스를 옮겼으면 건드리지 않는다.
- **`memory.js` 통째로**: 거의 모든 함수가 바뀌어 편집 대신 Write — 쓰기 전에 `git diff --quiet 93b12bec`로 기준 파일인지 확인한다.
- **스타일 이름**: 빨간 카드 `.danger-card`(데이터 탭 '초기화' 카드도 쓸 수 있게 일반 이름), '지금 대화' `.session-current`.
- **영어**: '직접 남기는 기억' "Notes" → "Notes to remember", '대화 목록' "Conversations", [이어서 하기] "Continue", [컨셉 만들기] "Create concept", [서버 잠시 멈추기] "Pause the server", '재시작 없음' "No restart".
- 확인용 관리 서버 포트는 3987(실제 패널 3990~4009·5a 3985·5b 3986과 겹치지 않게), PowerShell `Start-Process -PassThru`로 띄우고 PID로만 끈다.

## 이 단계가 하지 않는 것(다음 단계·후속)

- 패널 안 창(스펙 §5-1·§5-3): 컨셉 덮어쓰기·프로필 저장(미적용 변경·같은 이름)·불러오기(재시작 여부)·삭제, 기억·대화 삭제, 대화 이름 바꾸기(입력 창), 초기화 두 버튼 — 브라우저 기본 창 그대로.
- 저장 모델(§5-2): 저장하지 않은 입력(기억 메모·고치는 기억·대화 이름)이 있으면 탭에 점·떠날 때 묻기, [설정 적용] 포커스, 나머지 '바로 저장' 표시.
- 서버를 켠 채 컨셉 만들기(2단계 — 스펙 §10), 접기 안 칸에 저장된 값이 있을 때 접기를 미리 펼쳐 두기, 홈 '처음 설정' ③에서 비어 있는 칸(캐릭터 이름/컨셉)까지 바로 가기(지금은 탭 첫 제목) — 필요하면 뒤 단계에서.
- 서버 기억·대화 목록 문구("DB 파일을 열 수 없습니다"·예외 원문 — 이제 '▸ 자세히' 안), `routes/system.py`의 "컨셉 생성이 진행 중입니다 — …"(홈 [시작] 거절 알림 — 금지어는 아니고 이름만 옛말), 데이터 표 안내의 "[서버 설정 초기화]"·"[대화 로그 초기화]"(데이터 탭 단계).
- 관리 서버에 닿지 못했을 때의 공용 문장 "관리 서버에 연결하지 못했습니다"(`api.js` — 모든 탭이 쓴다)에는 할 일이 없다(상위 설계 §2-3 원칙 4·§5-4 "무엇을 하면 되는지"). 두 탭도 5a처럼 그 문장을 그대로 보인다 — 부팅 실패 카드처럼 "관리 패널 창(openmascotai.py)이 켜져 있는지 확인하세요"를 붙이는 일은 공용 문장이라 여러 탭을 함께 보는 단계에서.
- 캐릭터 앱(덩어리 2): 대화 기록 창 이름을 '대화 기록'으로 바꾼 뒤 `NEXT_CLIENT_SCREENS.chatHistory`를 `CLIENT_SCREENS`로 옮기고 영어를 캐릭터 앱 번역 표와 맞춘다.
- 설명서(덩어리 3): `docs/manual/{ko,en}/server/character.md`(프로필 카드 위치·열 이름·'캐릭터 정보'·'컨셉 생성'·'사용자 정보')·`memory.md`(카드 이름·'대화 세션'·[전환]·확인 창)·`monitoring.md`('바로 적용' 32·218줄), `SHOTLIST.md` 28번(프로필 카드 '맨 위'·'바로 적용 표시')과 두 탭 그림 — **설명서를 고치기 전에는 배포하지 않는다.**
- 실측 점검표(사용자): 실제 서버가 켜진 채 [컨셉 만들기] → [서버 잠시 멈추기] → 만들기 → [설정 적용] → 홈 [시작], 실제 외부 서비스로 만들기(요금 안내), 실제 프로필 저장·불러오기·삭제와 받은 말투 이름, 실제 기억 고치기·삭제·초기화·대화 이어서 하기·이름 바꾸기·삭제와 캐릭터 앱 대화 기록 창, 화면 낭독기(NVDA 등)로 결과 줄·포커스 이동.

## 계획 검증 기록(2026-10-15)

- 시작 상태: 5a 끝 HEAD `93b12bec`의 복사본(웹 계약 138·문구 게이트 6·번역 게이트 44, 수집기 기준 캐릭터 2건·기억 6건 — `.superpowers/ui-audit/after-5a.json`). 코드는 스크래치 git 저장소에 Task마다 커밋하며 먼저 쓰고(`t0`~`t5`), 계획의 편집은 그 커밋 차이에서 만들었다(같은 파일의 편집은 위에서 아래로, '바꾸기 전'은 그 시점에 정확히 한 번 나올 때까지 앞뒤 줄을 붙였다 — 5b 계획 초안이 바꾸는 줄은 피했다. 파일 끝에 붙는 것은 덧붙이기, `memory.js`는 통째로 쓰기(앞 내용의 sha256 확인), 번역 표는 도구로).
- 재생(`verify_plan.py --node --redfull`, 5a 끝 복사본): 편집 86곳(Task 5의 일부러 넣었다가 되돌리는 2곳 포함)·새 파일 1·통째로 쓰기 1·덧붙이기 10·번역 5번 — 편집은 모두 그 시점에 줄 단위로 정확히 한 번. 빨간 단계는 적힌 수만큼 실패하고 파일 전체를 돌려도 실패하는 테스트가 같다(Task 1 5개, Task 2 2개, Task 3 3개, Task 4 4개, Task 5 2개 + 일부러 넣은 금지어 1개). 초록 단계 통과 — 웹 계약 138 → 139 → 140 → 141 → 143 → 144, 문구 게이트 6 → 7 → 8, 번역 게이트 44(매 Task, `missing web` = `[]`), 관련 서버 테스트(Task 2 26·Task 3 23·Task 4 149·Task 5 247), `scripts/i18n`·`scripts/ui` 135 + 1 건너뜀. Task마다 고친 JS의 Node ESM 문법 검사 통과(15번). 끝 상태는 스크래치 저장소의 Task 5 커밋과 파일 단위로 같다(`diff -r`).
- 5b와 겹치는 곳: 5b 계획자의 스크래치 끝 상태(`p5bplan/dev` HEAD `797bc8b`)에 같은 계획을 처음 재생했을 때 2곳이 맞지 않았다 — `busy.js` 머리 주석의 '부르는 곳' 줄과 `style.css` 머리 주석의 5a 줄(둘 다 5b가 고치는 줄). 편집 생성기가 5b가 바꾸는 줄에 기대지 않게 고친 뒤 다시 재생해 편집 86곳·테스트 모두 통과(웹 계약·문구 게이트 수만 5b 몫만큼 많다 — 끝 148·9). 실제 저장소에서도 — HEAD `d5ba0578`(5b Task 1~3), 그 위에 아직 커밋되지 않은 5b Task 4 작업(`busy.js`·`client_screens.js`·`style.css`·`en.json`·웹 계약 테스트)을 얹은 복사본, HEAD `ff50b846`(5b Task 1~4)에 진행 중인 Task 5 작업을 얹은 복사본 — 편집 86곳이 모두 맞았다(테스트 없이 앵커만). 실행 때는 작업 환경의 규칙대로 실제 HEAD에서 다시 확인한다.
- Task마다 브라우저 확인(`smoke_tasks.py 1 5` — 계획을 그 Task까지 다시 적용한 복사본마다 포트 3987에 관리 서버 하나·헤드리스 브라우저 하나, 띄울 때 받은 PID로만 끄고 다섯 번 모두 끈 뒤 포트가 비었다): 네 보기(기본·고급 × 한국어·영어) 모두 페이지 오류 0, 탭 10개(고급 11개)가 열리고 실패 카드 0, 두 탭에 숨긴 값 알림 줄 없음. Task 1 — 캐릭터 카드 순서 '이름'·'컨셉 재료'·'캐릭터 컨셉'·'저장해 둔 캐릭터'와 '재시작 없음' 표시([컨셉 만들기] 확인은 Task 2가 만드는 '▸ 자세히' 자리에서 멈춘다 — 예상대로). Task 2 — [컨셉 만들기] 확인 전부 통과, 이때 캐릭터 탭에 남은 금지어는 모두 프로필 카드 것(옛 안내의 'LoRA'·말투 칸의 파일 이름). Task 3 — 캐릭터 탭 금지어 0(모은 글 한국어 527·영어 477개), 기억 탭은 아직 옛 화면. Task 4·5 — 기억 탭 카드 기본 5장·고급 6장, 표 열 기본 4·3개/고급 7·5개, 두 탭 금지어 0(모은 글 2445개), 확인 전부 통과. Task 5 끝의 수집기(기본 보기 한국어·영어, 5a 끝 복사본 기준): 664개 중 위반 135건 — 캐릭터 0(26/26개)·기억 0(35/35개)·홈 0·사이드바 0(나머지 정보 80·다운로드 22·기기 연결 19·데이터 14는 5b·뒤 단계 몫). 5a 끝 수집(143건)에서 캐릭터 2·기억 6건이 빠졌다.
- 끝 상태 동작 확인(가짜 상태 — 프로필 목록·기억·대화 목록은 브라우저 안 가짜 백엔드, 상태 프레임은 브라우저에서 바꿈, **POST·PUT·DELETE는 모두 브라우저에서 답해 스크래치 서버에도 닿지 않았다** — `DELETE /api/character-profiles`·`DELETE /api/memory/facts/1`·`DELETE /api/sessions/1`·`POST /api/character/generate`·`POST /api/memory/clear`·`POST /api/server/stop`·`POST /api/sessions`·`POST /api/sessions/2/switch`·`PUT /api/memory/facts/2`·`PUT /api/memory/note`·`PUT /api/sessions/1` 등): [컨셉 만들기] — 요청을 붙잡고 진행 이벤트를 보내면 "대화 모델을 불러오는 중… 보통 수십 초 걸립니다" → "컨셉을 만드는 중…", 끝 이벤트(done)는 줄을 바꾸지 않고 응답이 "완료 — 아래 '캐릭터 컨셉' 글을 …"(포커스는 [컨셉 만들기]에 남음, [이전 글로 되돌리기] 보임). 400(tech) → 서버의 쉬운 문장 + '▸ 자세히' "llama-server(Vulkan) exit …", 본문 없는 500 → "컨셉을 만들지 못했습니다 — 잠시 뒤 다시 시도해 보세요" + '▸ 자세히' 요청 원문, 연결 끊김 → "관리 서버에 연결하지 못했습니다". 409 `server_running` → "서버가 켜져 있으면 만들 수 없습니다" + [서버 잠시 멈추기](포커스가 그리로), 누르면 "서버를 멈췄습니다 — …"·[컨셉 만들기]가 켜지고 포커스가 돌아온다. 상태로 막힘(로컬 + 켜짐) → 같은 줄과 버튼, 외부 서비스 → 요금 안내. 영어 화면도 같다. 프로필 — 열 이름(이름·캐릭터 이름·컨셉·목소리·캐릭터 말투(LoRA)·저장 시각·작업 / Name … Character style (LoRA) …), 받은 말투 "루시아"·직접 넣은 "my-style-lora", 사용자 데이터 칸 8개, 목록 실패 줄 + '▸ 자세히', [삭제](확인) 뒤 포커스는 다음 줄 [삭제]. 기억 — 기본 카드 5장·고급 6장, 기억 표 열 4개(고급 7개), 대화 표 열 3개(고급 5개), 기억·대화 목록·메모 불러오기 실패 줄, [수정] → 입력 칸에 포커스, Esc → 그 줄 [수정], Enter 저장 → 그 줄 [수정]·"고쳤습니다 — …", [삭제](확인) → 다음 줄 [삭제]·"기억을 지웠습니다", [새 대화 시작] → 확인 창 없이 "이미 새 대화입니다 — …", [이어서 하기] → 꺼진 그 버튼 대신 같은 줄 [이름 바꾸기]에 포커스, 이름 바꾸기 → 포커스 그대로·41자는 보내기 전에 안내, 대화 [삭제] → 다음 줄, [직접 적은 기억 모두 지우기] → 확인 두 번·"직접 적은 기억 1개를 지웠습니다"(다시 누르면 묻지 않고 "직접 적은 기억이 없습니다"), [뽑아낸 기억 모두 지우기] → "뽑아낸 기억 2개를 지웠습니다"·빈 목록 "아직 기억이 없습니다 — …", 메모 [저장] → "저장했습니다 (14자)"(포커스 그대로)·실패 줄. 콘솔 오류는 일부러 만든 실패 응답(400·409·500·503·연결 끊김)뿐, 페이지 오류 0.
- 다시 돌려 보는 도구(검토용, 저장소 밖): 스크래치 `p5cplan/`(`HOWTO.txt`) — `dev/`(Task별 커밋 `t0`~`t5`)·`gen_ops.py`(커밋 차이 → 편집, 5b가 바꾸는 줄 피하기)·`tmpl/`·`make_parts.py`·`build.py` → `plan_src.md`·`plan_final.md`, `verify_plan.py <plan_src.md> <base> <작업 폴더> [--upto=N] [--node] [--redfull] [--no-tests]`(`base/` = 5a 끝, `base_5b/` = 5b 초안 끝), 브라우저 `smoke_tasks.py <첫 Task> <끝 Task>`·`run_smoke5c.py <트리> <이름> [--collect]`(포트 3987, PowerShell `Start-Process -PassThru`, PID로만 끄기)·`smoke_5c.py`, 결과 `smoke_r1~5.*`·`smoke_t5.*`·`collected_t5.json`·`shots_*/`.
