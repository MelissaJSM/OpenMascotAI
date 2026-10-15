# 관리 패널 사용자 중심 UI 5d단계 — 탭별 기본 화면: 데이터 탭 · 업데이트 · 정보 탭 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 탭별 기본 화면(스펙 §4)의 마지막 묶음 — ① 데이터 탭(§4-7): '백업' 카드([지금 백업 파일 만들기] · [백업에서 되돌리기] + "대화·기억·설정이 모두 들어 있습니다. 되돌리기는 서버를 멈춘 뒤 할 수 있고, 지금 데이터는 먼저 따로 저장됩니다" — 서버가 켜져 있거나 켜지는 중이면 되돌리기는 aria-disabled + 까닭 한 줄 + [서버 잠시 멈추기], 되돌리는 동안은 초기화·데이터 표 편집을 잠근다), '자동 백업'('바로 저장' 표시 · 하루 한 번 · 보관 개수 · "가장 최근: 오늘 17:29 · N개 보관 중" [폴더 열기]), '대화 내보내기'(그대로 + 개인정보 경고), 따로 떨어진 빨간 '초기화' 카드([대화 기록 모두 지우기] · [서버 설정 처음으로] — 데이터 표 도구줄에서 옮긴다, "지우기 전에 자동으로 백업합니다"는 자동 백업이 켜져 있을 때만), 고급 '데이터 파일'(위치·열 수 있는지)과 '개발자 도구 — 데이터 표 직접 편집'(경고 "잘못 고치면 서버가 켜지지 않을 수 있습니다. 먼저 백업하세요"). ② 업데이트 탭(§4-8): 지금 버전 · 최신 버전(오류 원문 대신 서버가 싣는 쉬운 사유 `status.error_text` — "아직 올라온 새 버전이 없습니다"·"인터넷에 연결하지 못했습니다" — 원문은 '▸ 자세히', 웹의 `ERROR_TEXT` 표는 지운다) · [새 버전 확인] · [지금 업데이트] · 바뀐 점 보기 ↗ · 안내 "업데이트하는 동안 서버가 잠시 멈춥니다. 캐릭터 앱도 같은 버전으로 맞추세요. 대화 엔진 같은 부품의 새 버전은 다운로드 탭에서 받습니다", 진행 카드는 업데이트하는 동안에만, 마지막 적용 기록은 고급. ③ 정보 탭(§4-8): 소개 줄(대화·목소리·감정 분석을 이 컴퓨터에서, 원하면 외부 서비스 — 예전 "모두 로컬 GPU(Vulkan)에서"), 링크(사용설명서·GitHub·새 버전 받기·문의), 라이선스 요약, 엔진·모델 이름은 접힌 '▸ 사용한 라이브러리와 모델'(data-detail) 안에만. 결과는 카드 안 결과 줄과 '▸ 자세히'(사이드바 알림은 쓰지 않는다), 늦게 온 응답은 버리고 같은 글은 다시 쓰지 않으며 포커스는 body로 떨어지지 않는다. 끝나면 패널 전체 기본 보기(한국어·영어)의 금지어가 0건이다(5c 끝 기준 정보 80건·데이터 14건, 업데이트 0건).

**Architecture:** 서버는 문구와 작은 끝점 하나만 바꾼다(Task 1) — 대화 내보내기 503 문구(`routes/export.py` — 예전 "DB를 열 수 없어 …"), 데이터 표 행 삭제 안내가 새 '초기화' 카드의 실제 버튼 이름을 가리키게(`db_service.py`), 설정 칸 저장 힌트의 '메인 서버'를 '서버'로, 되돌리기 거절에 기계 코드 `code: "server_running"`(`routes/db.py` — 웹이 [서버 잠시 멈추기]를 붙인다), 새 `POST /api/backup/open-folder`(`routes/maintenance.py` — 서버가 정한 자동 백업 폴더만 연다). 데이터 탭은 카드 결과 줄 공용 모듈 `tabs/sql/lines.js`(새 — 기억 탭 5c 마무리의 `say`·`loadFailedSay` 규칙: say가 불러오기 실패 표시를 거두고, loadFailedSay는 say 뒤에 표시를 단다, 원문은 '▸ 자세히', System 로그에만 남기고 사이드바 알림 없음)를 네 모듈이 함께 쓴다 — `tabs/sql/auto_backup.js`(통째로)·`tabs/sql/chat_export.js`(Task 2), `tabs/sql.js`·`tabs/sql/browser.js`(통째로, Task 3). 되돌리기 게이트는 홈·캐릭터 탭과 같은 `service_state.serverBusy`/`cleanStop`(서버 `run_while_idle`의 '떠 있는 프로세스가 없을 때'와 같은 뜻)이고, 막힌 버튼은 `busy.js`의 새 `setBlocked`(aria-disabled + `.is-blocked` — 포커스가 남는다). 대화 기록을 지우면 지금처럼 `oma:db-changed`를 쏜다(기억 탭이 다시 읽는다). 업데이트 탭 `tabs/update.js`는 통째로 다시 쓴다(Task 4) — 서버의 `error_text`·`tech`를 쓰고, 진행 카드는 업데이트하는 동안만, 고급 '마지막 적용 기록', 정보 탭 버전(`#about-version`)도 채운다. 정보 탭은 정적 HTML(`index.html`)이고 엔진 이름 목록은 `details.fold` + `data-detail`, 배너 이미지의 문구(예전 "모든 AI 추론은 로컬 GPU에서 · Server · FastAPI · llama.cpp")도 같은 뜻으로 다시 뽑는다(`docs/brand/generate.py about-server` — Task 5). 세 탭에는 서버 설정 칸이 없어 숨긴 값 알림이 뜨지 않는다(Task 6이 테스트로 고정). 스펙: `docs/superpowers/specs/2026-10-13-control-panel-ui-design.md` §4·§4-7·§4-8·§5-3·§6-2·§7·§9, 상위 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §4-1·§5·§6.

**Tech Stack:** 바닐라 ES 모듈 JS·HTML·CSS(빌드 없음), pytest(웹 정적 계약 테스트 `tests/manager/test_web_ui_static.py`·기본 화면 문구 게이트 `tests/manager/test_basic_view_copy.py`·관련 서버 테스트), Python(서버 문구·끝점, `scripts/i18n` 번역 도구·게이트, `scripts/ui` 금지어 검사기·수집기, 브랜드 생성기 `docs/brand/generate.py` — Pillow·Chrome 헤드리스), playwright(`uv run`, 마지막 확인만).

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. **5c단계가 끝난 HEAD `f61c6193`("5c 마무리 ②")에서 시작한다.** 시작 전에 `git status --short`에 `?? result.json`과 아직 커밋하지 않은 이 계획 문서 말고는 없어야 한다(다른 일의 미커밋 변경이 이 계획의 커밋에 섞이지 않게).
- 이 계획의 모든 '바꾸기 전' 글은 HEAD `f61c6193`의 복사본에 Task 1부터 차례로 적용하며, 그 단계 시점에 파일 안에서 줄 단위로 정확히 한 번 나오는 것을 스크립트로 확인했다(아래 계획 검증 기록). **실행 전에 각 Task의 '바꾸기 전'을 실제 HEAD에서 한 번 더 확인하고(5c 검토 수정 커밋이 뒤에 들어올 수 있다), 맞지 않으면 짐작해 고치지 말고 그 자리의 실제 글을 보고 '바꾸기 전'만 실제 글로 맞춘다(바꾼 뒤의 뜻은 그대로) — 판단이 서지 않으면 멈추고 보고한다.**
- 통째로 다시 쓰는 파일 넷 — `tabs/sql/auto_backup.js`(Task 2)·`tabs/sql.js`·`tabs/sql/browser.js`(Task 3)·`tabs/update.js`(Task 4). 쓰기 전에 그 파일이 이 계획의 기준 그대로인지 본다: `git diff --quiet f61c6193 -- <파일>`이 출력 없이 0으로 끝나야 한다. 다르면(`f61c6193` 뒤에 누가 고쳤으면) 쓰지 말고 멈춰서 보고한다 — 덮으면 그 수정이 사라진다.
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY`). 셸의 `python`은 시스템 파이썬이라 pytest가 없다. pytest에는 늘 `-p no:cacheprovider`를 붙인다. 웹 계약 테스트·서버 테스트는 `OpenMascotAI_Server` 폴더에서, 번역 게이트(`$PY -m pytest scripts/i18n -q -p no:cacheprovider`, 44개)는 저장소 루트에서 돌린다. **번역 도구(`scripts/i18n/i18n_scan.py`)는 환경 변수 `PYTHONIOENCODING=utf-8`을 주고 돌린다** — 이 PC의 cp949 콘솔에서 `sync`가 '−' 출력 때 죽는다(PowerShell: `$env:PYTHONIOENCODING = "utf-8"`, Git Bash: 명령 앞에 `PYTHONIOENCODING=utf-8 `).
- 파일은 Edit(바꾸기 전 → 바꾼 뒤를 정확히 맞춰)·Write 도구로, 또는 저장소 밖에 Write로 쓴 `$PY` 패치 스크립트로 고친다. **셸 heredoc으로 코드를 쓰지 않는다** — 이 환경의 셸은 역슬래시를 바꿔 쓴다(`\\` → `\`, 정규식이 깨진다 — 이 계획을 쓰는 중에도 재현됐다). 이 환경의 Write/Edit는 `\uXXXX` 이스케이프를 풀어 저장한 사고가 있었다 — 새 코드에 `\u`를 쓰지 않고, 이미 `\u…`가 든 줄(`js/i18n.js`의 `keyOf`·`table` 주석, `Core/manager/update/service.py`의 `_first_token`·`_fetch_text` 독스트링)은 old_string에 넣지 않는다(아래 편집은 모두 그 줄을 피한다). 정규식의 `\d`·`\s`·`\{`는 그대로 쓴다(풀리지 않는다). 통째로 쓴 파일은 정규식 글자가 그대로 들어갔는지 디스크 바이트로 확인한다(각 Step에 적었다). 채움 JSON도 한국어·기호를 글자 그대로 쓴다.
- '바꾸기 전'이 여러 줄이면 그 묶음 전체가 한 번에 맞아야 한다(Edit의 old_string). 같은 파일의 편집은 적힌 순서대로(위에서 아래로) 한다 — 뒤 편집의 '바꾸기 전'은 앞 편집이 끝난 글을 기준으로 정확히 한 번 나온다. 새 파일(`tabs/sql/lines.js`)과 통째로 다시 쓰는 파일은 Write로 쓴다. 테스트 파일·`busy.js`에 덧붙이는 블록은 그 파일 맨 끝에 붙인다(첫 줄의 빈 줄까지 그대로).
- 웹 JS는 Node 없이 정적 계약 테스트로 지킨다 — 괄호 균형(`test_js_modules_have_balanced_brackets` — `js/` 폴더를 훑으므로 새 `tabs/sql/lines.js`도 저절로 들어간다), 상대 import 경로(`test_js_relative_imports_resolve`), 이름 import(`test_js_named_imports_resolve_to_exports`). 커밋 전 자체 점검으로 새로 만들거나 고친 모듈의 문법을 playwright에 딸린 Node로 본다 — `"C:/Users/RPIO_DEV_EX/.conda/envs/ProjectHiyori_Server/Lib/site-packages/playwright/driver/node.exe" --input-type=module --check < 파일.js`(출력 없이 종료 코드 0이면 통과). `node --check 파일.js`는 형식 표시 없는 ES 모듈에서 깨진 파일도 0으로 끝나므로 쓰지 않는다.
- 서버 규칙(`OpenMascotAI_Server/CLAUDE.md` 4번): 웹 JS의 새 한국어 문구는 `t()`로 감싸고, 모듈 최상위 상수로 두는 문구는 `// loc-key`, 화면에 안 보이는 한국어 비교 값은 `// loc-ignore`. 서버의 화면 문구는 `ui_str`·`ui_fields`·`ui_text`로 만든다. 문구를 더하거나 지우는 Task는 커밋 전에 번역 표를 도구로 맞춘다 — 저장소 루트에서 `PYTHONIOENCODING=utf-8`로 `$PY scripts/i18n/i18n_scan.py sync` → 저장소 밖(스크래치 폴더)에 Write로 채움 JSON → `$PY scripts/i18n/i18n_scan.py fill web <파일>` → `$PY scripts/i18n/i18n_scan.py missing web`이 `[]`. `sync`는 코드에서 사라진 옛 문구를 표에서 지운다(− 숫자). 채움 파일은 `[{"ko", "ctx", "en"}]` 목록 모양(문맥 없는 줄은 `"ctx": ""`). 정적 HTML(`index.html`)의 한국어 글 노드도 같은 도구가 키로 모은다.
- 용어(공통 설계 §5-1, `scripts/ui/terms.json`): 데이터(DB 아님)·서버(메인 서버 아님 — '관리 서버'도 화면 글에 쓰지 않는다: 이 탭의 쉬운 줄은 "관리 패널과 연결이 끊겼습니다 — …", `api.js`의 원문은 '▸ 자세히')·관리 패널·대화 기록·기억·캐릭터 앱·대화 엔진(llama.cpp 아님)·그래픽카드(GPU 아님). 관리 패널 말투는 합니다체. 대괄호는 실제 버튼 이름에만 쓴다(탭·카드 이름은 따옴표). 기본 화면 글에는 엔진·패키지 이름(SQLite·GitHub Release·zip·Vulkan·ONNX 등)을 쓰지 않는다 — 정보 탭 목록은 '▸ 사용한 라이브러리와 모델'(data-detail) 안에만. 고급 '개발자 도구' 카드는 표·열 이름(logs·PK·NULL)을 그대로 둔다(공통 설계 §4-1). 영어는 `en.json`의 기존 이름(Data·Updates·About·Pause the server·Apply settings·Check for updates 등)과 맞춘다.
- DOM id는 탭 접두사를 따른다 — 데이터 `sql-*`(개발자 도구 표 `sqlb-*`), 업데이트 `upd-*`, 정보 `about-*`. 다른 코드·테스트가 쓰는 옛 id(`sql-export`·`sql-import`·`sql-import-file`·`sql-db-path`·`sql-clear-logs`·`sql-reset-settings`·`sql-backup-enabled`·`sql-backup-keep`·`sql-backup-keep-reason`·`sql-backup-info`·`sql-chat-*`·`sqlb-*`·`upd-current`·`upd-latest`·`upd-notes`·`upd-check`·`upd-apply`·`upd-progress-card`·`upd-bar`·`upd-status`·`upd-pct`·`upd-cancel`·`upd-last`·`upd-log`·`upd-log-btn`·`update-banner*`·`about-manual-link`)는 그대로 두고, 새 카드·줄만 새 id(`sql-backup-card`(이제 '백업' 카드 — 예전 이 id는 자동 백업 카드였다)·`sql-auto-card`·`sql-reset-card`·`sql-file-card`·`sql-dev-card`·`sql-import-gate`·`sql-import-reason`·`sql-stop-server`·`sql-backup-open`·`sql-reset-backup`·`sql-<카드>-status`·`sql-<카드>-more`·`upd-card`·`upd-title`·`upd-result`·`upd-*-more`·`upd-progress-title`·`upd-last-card`·`about-version`·`about-license`·`about-libs`).
- 브라우저 기본 창(`confirm`)과 저장 흐름([설정 적용])은 이 단계에서 그대로 둔다 — 저장 모델(스펙 §5-2)·패널 안 창(§5-1·§5-3)은 다음 단계. 확인 창 글만 용어 사전대로 고친다(무엇이 지워지는지·남는지·되돌릴 수 있는지 — 공통 설계 §5-4). 데이터 표 셀 편집 저장 방식(Enter 즉시 저장)도 그대로(스펙 §5-3).
- CPU 사용을 낮게(이 PC의 멈춤 이력): Task마다 웹 계약 테스트·번역 게이트·적힌 서버 테스트 파일만, 관리 서버 하나·헤드리스 브라우저 하나씩. 서버 테스트 전체는 Task 6 커밋 뒤 한 번만(선택).
- Expected의 테스트 수는 5c 끝(`f61c6193`) 복사본에서 잰 값이다(웹 계약 154개 → Task 2 뒤 157 → 159 → 160 → 161 → Task 6 뒤 162, 기본 화면 문구 게이트 9 → Task 6 뒤 10, 번역 게이트 44). **실제 HEAD에 5c 검토 수정 커밋이 더 들어와 테스트가 늘었으면 `passed`·`deselected` 수만 다를 수 있다 — `failed` 수와 실패하는 테스트 이름이 같으면 된다.**
- 추적하지 않는 `result.json`(저장소 루트)은 건드리지 않는다. `git add`는 각 Task에 적은 파일만. 푸시하지 않는다.
- 커밋 메시지 끝 줄 `Co-Authored-By:`의 모델 이름(아래 예시는 `Claude Opus 5.5`)은 구현하는 모델의 이름으로 바꿔 쓴다.
- uv 경로: `C:/Users/RPIO_DEV_EX/AppData/Local/Microsoft/WinGet/Packages/astral-sh.uv_Microsoft.Winget.Source_8wekyb3d8bbwe/uv`(PATH에 없으면). 지금 uv가 고르는 최신 playwright(1.64)는 이 PC에 깔린 크로미움(빌드 1243)과 맞지 않아 실행이 실패한다 — `--offline --with "playwright==1.63.0"`으로 고정한다(Task 6).
- 실제 관리 패널(`openmascotai.py`)은 3990~4009 포트를 쓴다 — 이 계획의 확인용 관리 서버는 **3986**에 PowerShell `Start-Process -PassThru`로 띄우고(Task 6), 끌 때는 받은 PID로 그 프로세스만 끈다 — 같은 이름의 실행기를 다른 작업도 띄우므로 스크립트 이름으로 골라 끄지 않는다(수집기가 실제 패널에 붙으면 `POST /api/ui/dirty`로 미적용 표시를 지운다). PowerShell을 다른 프로그램(파이썬 등)에서 부를 때는 출력을 파이프로 받지 않는다 — `Start-Process`로 띄운 서버가 그 파이프를 물려받아 부른 쪽이 끝나지 않는다. PID는 파일에 써서 받는다.
- **개인정보**: 확인용 관리 서버(Task 6)는 이 PC의 실제 데이터(`OpenMascotAI_Server/data/` — 대화·기억·설정·백업)를 쓴다. 화면만 보고 **데이터를 옮기거나 바꾸는 버튼은 누르지 않는다** — [지금 백업 파일 만들기](실제 대화가 든 파일이 내려받아진다)·[백업에서 되돌리기]·[서버 잠시 멈추기]·[대화 기록 모두 지우기]·[서버 설정 처음으로]·[폴더 열기]·[대화 내보내기]·자동 백업 칸·데이터 표 편집·[선택 행 삭제]·[새 버전 확인](인터넷으로 나간다)·[지금 업데이트]·[취소]·[기록 보기]·[설정 적용]. 이 버튼들의 동작은 계획을 검증할 때 스크래치 복사본(새 데이터)에서, **모든 POST·PUT과 데이터를 내보내는 GET(`/api/db/export`·`/api/logs/export`)을 브라우저 안에서 가짜로 답해** 확인했다(아래 검증 기록). 칸을 만졌으면 끝에 [변경 취소]로 되돌린다.

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `OpenMascotAI_Server/Core/manager/routes/export.py` | 대화 내보내기 503 문구(쉬운 말) |
| `OpenMascotAI_Server/Core/manager/db_service.py` | 데이터 표 행 삭제 안내(새 '초기화' 카드의 버튼 이름)·설정 칸 저장 힌트('서버') |
| `OpenMascotAI_Server/Core/manager/routes/db.py` | 되돌리기 거절에 `code: "server_running"` |
| `OpenMascotAI_Server/Core/manager/routes/maintenance.py` | 새 `POST /api/backup/open-folder`(자동 백업 폴더 열기) |
| `OpenMascotAI_Server/Ui/web/js/tabs/sql/lines.js` (새) | 데이터 탭 카드 결과 줄 공용 — `lineHtml`·`say`·`loadFailedSay`·`loadOk`·`failure` |
| `OpenMascotAI_Server/Ui/web/js/tabs/sql/auto_backup.js` (통째로) | '자동 백업' — '바로 저장' 표시, 가장 최근·보관 개수, [폴더 열기], 결과 줄, 늦은 응답·포커스 |
| `OpenMascotAI_Server/Ui/web/js/tabs/sql/chat_export.js` | '대화 내보내기' — 결과 줄, 바쁨 표시, 대화 드롭다운은 사용자 데이터 |
| `OpenMascotAI_Server/Ui/web/js/tabs/sql.js` (통째로) | 데이터 탭 — '백업'(되돌리기 게이트)·'초기화'·고급 '데이터 파일', 결과 줄, 되돌리는 동안 잠금, 새로 읽은 뒤 결과 줄·포커스 |
| `OpenMascotAI_Server/Ui/web/js/tabs/sql/browser.js` (통째로) | 고급 '개발자 도구 — 데이터 표 직접 편집'(경고·결과 줄·되돌리는 동안 잠금·포커스), 초기화 두 버튼은 뺌 |
| `OpenMascotAI_Server/Ui/web/js/busy.js` | 새 `setBlocked`·`isBlocked`(지금은 누를 수 없는 버튼), 머리 주석 |
| `OpenMascotAI_Server/Ui/web/js/details.js` | 머리 주석(부르는 곳)만 |
| `OpenMascotAI_Server/Ui/web/js/tabs/update.js` (통째로) | 업데이트 탭 — 서버 `error_text`·원문은 '▸ 자세히', 진행 카드는 업데이트하는 동안만, 고급 마지막 적용 기록, 결과 줄, 포커스, 정보 탭 버전 |
| `OpenMascotAI_Server/Core/manager/update/service.py`·`routes/update.py` | 주석만(웹 `ERROR_TEXT`가 없어졌다) |
| `OpenMascotAI_Server/Ui/web/index.html` | 정보 탭 — 이름·버전·소개·링크 넷, '라이선스' 카드와 접힌 '▸ 사용한 라이브러리와 모델'(data-detail) |
| `docs/brand/generate.py` | 서버 About 배너 문구(개발 용어 없이) + `about-server` 모드 — 실행하면 `Ui/web/img/openmascotai_about*.png`·`docs/brand/about-server*.svg`를 다시 쓴다 |
| `OpenMascotAI_Server/Ui/web/css/style.css` | `.is-blocked`와 버튼 반응 규칙, 머리·구역 주석 |
| `OpenMascotAI_Server/Ui/web/i18n/en.json` | 새 문구 영어(도구가 고친다) |
| `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` | 새 계약 테스트 8개 + 바뀐 화면에 맞춘 기존 테스트 |
| `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` | 서버 문구 게이트 목록(Task 1)·세 탭 웹 문구와 배너 문구 게이트(Task 6) |
| `OpenMascotAI_Server/tests/manager/test_chat_export.py`·`test_db_service.py`·`test_manager_app.py`·`test_routes_maintenance.py`·`test_update_service.py` | 바뀐 서버 문구·새 끝점 |

데이터 탭의 위에서부터 순서(끝난 뒤): '백업'([지금 백업 파일 만들기]·[백업에서 되돌리기]·(막혔을 때만) 까닭 줄과 [서버 잠시 멈추기]·결과 줄·안내 두 줄) · '자동 백업'('바로 저장' 표시·하루 한 번·보관 개수·"가장 최근: … · N개 보관 중" [폴더 열기]·결과 줄·안내) · '대화 내보내기'(형식·대화·기간·[대화 내보내기]·결과 줄·안내·개인정보 경고) · '초기화'(빨강 — 두 줄 안내·[대화 기록 모두 지우기]·[서버 설정 처음으로]·지우기 전 백업 한 줄·결과 줄) · 고급 '데이터 파일'(위치·열 수 있는지) · 고급 '개발자 도구 — 데이터 표 직접 편집'(경고 한 줄·표). 업데이트 탭: '서버 업데이트'(지금 버전·최신 버전·[새 버전 확인]·[지금 업데이트]·바뀐 점 보기 ↗·결과 줄·안내) · '업데이트하는 중'(업데이트하는 동안만) · 고급 '마지막 적용 기록'. 정보 탭: 배너·이름과 버전·소개 한 줄·링크 넷·개발자 / '라이선스'(요약 세 줄·'▸ 사용한 라이브러리와 모델'). 세 탭 모두 서버 설정 칸이 없어 숨긴 값 알림 줄이 생기지 않는다.

---
### Task 1: 서버 — 대화 내보내기 503 문구, 데이터 표 안내의 새 버튼 이름, 설정 칸 저장 힌트, 되돌리기 거절 코드, 자동 백업 폴더 열기

데이터 탭 화면이 기대는 서버 쪽 다섯 가지를 먼저 바꾼다(웹은 Task 2~3).
- `routes/export.py` — 대화 내보내기가 데이터 파일을 못 열 때의 503 문구 "DB를 열 수 없어 대화를 내보내지 못했습니다"는 '대화 내보내기' 카드 결과 줄에 그대로 보인다(기본 화면 — 5c 최종 검토 메모) → "데이터 파일을 열지 못해 대화를 내보내지 못했습니다 — 잠시 뒤 다시 시도하세요". 이 파일과 `routes/maintenance.py`(자동 백업 설정 거절·새 [폴더 열기] 실패 — 홈 '켜는 방법' 문구도 같은 파일)를 서버 문구 게이트 `BASIC_VIEW_FILES`에 넣는다.
- `db_service.py` — 데이터 표에서 지울 수 없는 표의 안내가 아직 버튼처럼 "[서버 설정 초기화]를 사용하세요"·"[대화 로그 초기화]를 사용하세요"라 부른다(그 두 버튼은 Task 3에서 새 '초기화' 카드의 [서버 설정 처음으로]·[대화 기록 모두 지우기]가 된다 — 5c 최종 검토 메모) → "데이터 탭 '초기화' 카드의 [서버 설정 처음으로]를 누르세요"·"…[대화 기록 모두 지우기]를 누르세요". 설정 칸(serverSettings·speakerProfile)을 저장했을 때의 힌트 "메인 서버는 재시작 시 반영됩니다"는 새로 읽은 뒤 사이드바 알림(기본 화면)에도 보이므로 "서버를 다시 시작하면 반영됩니다".
- `routes/db.py` — 되돌리기(`POST /api/db/import`)는 떠 있는 프로세스가 하나라도 있으면 거절한다(`supervisor.run_while_idle`). 웹은 상태 램프로 먼저 막지만 램프가 아직 못 본 프로세스(오류 정리 중 등)는 이 거절로만 안다 — 거절에 기계 코드 `code: "server_running"`을 실어 웹이 [서버 잠시 멈추기]를 붙이게 한다(캐릭터 탭 컨셉 만들기 409와 같은 이름).
- `routes/maintenance.py` — 새 `POST /api/backup/open-folder`: '자동 백업' 카드 [폴더 열기](스펙 §4-7 "가장 최근: … · N개 보관 중 [폴더 열기]"). 열 폴더는 서버가 정한다(`auto_backup.backups_dir()` — 없으면 만든다, 본문은 읽지 않아 다른 경로를 열 수 없다), 파일 관리자는 대화 모델 탭 [모델 폴더 열기]와 같은 `browse.open_folder`. 열지 못하면 500 — 쉬운 사유(`detail`·`detail_i18n`)와 원문(`tech`·`tech_i18n`, 웹 '▸ 자세히').

**Files:**
- Modify: `OpenMascotAI_Server/Core/manager/routes/export.py` (머리 주석, 503 문구)
- Modify: `OpenMascotAI_Server/Core/manager/db_service.py` (`_BROWSE_DELETE_GUIDE`, `browse_update` 힌트)
- Modify: `OpenMascotAI_Server/Core/manager/routes/db.py` (`db_import` 독스트링·거절 코드)
- Modify: `OpenMascotAI_Server/Core/manager/routes/maintenance.py` (머리 주석·import, 새 `open_backup_folder`)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_chat_export.py`, `test_db_service.py`, `test_manager_app.py`, `test_routes_maintenance.py`, `test_basic_view_copy.py`

- [ ] **Step 1: 실패하는 테스트 작성**

다섯 테스트 파일을 고친다(Edit 도구, 파일마다 위에서 아래 순서) — 503 문구, 데이터 표 안내의 버튼 이름과 두 힌트, 되돌리기 거절 코드, 새 끝점 두 테스트(서버가 정한 폴더만 연다 / 실패는 500 + 쉬운 사유·원문), 서버 문구 게이트 목록.

test_chat_export.py — `test_db_that_cannot_open_is_a_503`:

바꾸기 전:
```python
    assert r.status_code == 503 and r.json()["code"] == "db_error"


def test_export_can_be_limited_to_one_session(client, logs):
```
바꾼 뒤:
```python
    assert r.status_code == 503 and r.json()["code"] == "db_error"
    # 데이터 탭 '대화 내보내기' 카드 결과 줄에 그대로 보이는 쉬운 말(탭별 기본 화면 5d — 예전 'DB를 열 수 없어 …')
    assert r.json()["detail"] == "데이터 파일을 열지 못해 대화를 내보내지 못했습니다 — 잠시 뒤 다시 시도하세요"


def test_export_can_be_limited_to_one_session(client, logs):
```


test_db_service.py — `test_browse_update_serversettings_reloads_and_hints`:

바꾸기 전:
```python
    assert out["ok"] is True and reloads == [1]
    assert "재시작" in out["hint"]
```
바꾼 뒤:
```python
    assert out["ok"] is True and reloads == [1]
    assert out["hint"] == "서버를 다시 시작하면 반영됩니다"      # 용어 사전의 '서버'(예전 '메인 서버는 재시작 시 …')
```

test_db_service.py — `test_browse_update_speaker_profile_hints_restart`:

바꾸기 전:
```python
    assert "재시작" in out["hint"]
```
바꾼 뒤:
```python
    assert out["hint"] == "서버를 다시 시작하면 반영됩니다"
```

test_db_service.py — `test_browse_delete_row_whitelists_logs_only`:

바꾸기 전:
```python
    out = db_service.browse_delete_row("serverSettings", 1)
    assert out["ok"] is False and "서버 설정 초기화" in out["error"]
    out = db_service.browse_delete_row("memoryState", 1)
    assert out["ok"] is False and "대화 로그 초기화" in out["error"]
```
바꾼 뒤:
```python
    # 데이터 탭 '초기화' 카드의 실제 버튼 이름(탭별 기본 화면 5d)
    out = db_service.browse_delete_row("serverSettings", 1)
    assert out["ok"] is False and "'초기화' 카드의 [서버 설정 처음으로]" in out["error"]
    out = db_service.browse_delete_row("memoryState", 1)
    assert out["ok"] is False and "'초기화' 카드의 [대화 기록 모두 지우기]" in out["error"]
```


test_manager_app.py — `test_db_import_route_rejects_when_running`:

바꾸기 전:
```python
        assert body["ok"] is False and "서버를 멈춘 뒤" in body["error"]
```
바꾼 뒤:
```python
        assert body["ok"] is False and "서버를 멈춘 뒤" in body["error"]
        assert body["code"] == "server_running"     # 웹 데이터 탭이 [서버 잠시 멈추기]를 붙인다(탭별 기본 화면 5d)
```


test_routes_maintenance.py — `test_backup_open_folder_opens_only_the_backup_folder`:

바꾸기 전:
```python
        "lucia-auto-20261002-080000-clear-logs.db", "lucia-auto-20261001-080000.db"]


def test_diag_log_toggle_takes_effect_without_restart(client):
```
바꾼 뒤:
```python
        "lucia-auto-20261002-080000-clear-logs.db", "lucia-auto-20261001-080000.db"]


def test_backup_open_folder_opens_only_the_backup_folder(client, monkeypatch):
    """'자동 백업' 카드 [폴더 열기](탭별 기본 화면 5d) — 서버가 정한 자동 백업 폴더만 연다(없으면 만든다). 본문의 경로는 읽지 않는다."""
    opened = []
    monkeypatch.setattr(maintenance.browse, "open_folder", opened.append)
    body = client.post("/api/backup/open-folder", json={"folder": "C:/Windows"}).json()
    assert body == {"ok": True, "folder": auto_backup.backups_dir()}
    assert opened == [auto_backup.backups_dir()] and os.path.isdir(auto_backup.backups_dir())


def test_backup_open_folder_failure_is_a_plain_500_with_details(client, monkeypatch):
    """열지 못하면 500 — 기본 화면에는 쉬운 사유(detail_i18n), 원문은 tech('▸ 자세히')."""
    def boom(_folder):
        raise OSError("no file manager")

    monkeypatch.setattr(maintenance.browse, "open_folder", boom)
    r = client.post("/api/backup/open-folder")
    assert r.status_code == 500
    body = r.json()
    assert [m["tpl"] for m in body["detail_i18n"]] == ["백업 폴더를 열지 못했습니다 — 서버 폴더의 data/backups를 직접 열어 보세요"]
    assert body["tech"] == "OSError: no file manager"


def test_diag_log_toggle_takes_effect_without_restart(client):
```


test_basic_view_copy.py — `BASIC_VIEW_FILES`:

바꾸기 전:
```python
    "Core/manager/routes/vram.py": set(),       # 메모리 예상이 실패했을 때의 비고 줄(원문은 tech)
```
바꾼 뒤:
```python
    "Core/manager/routes/vram.py": set(),       # 메모리 예상이 실패했을 때의 비고 줄(원문은 tech)
    # 데이터 탭(탭별 기본 화면 5d) — '대화 내보내기' 카드 거절 문구, '자동 백업' 카드 설정 거절·[폴더 열기] 실패(홈 '켜는 방법' 문구도 같은 파일)
    "Core/manager/routes/export.py": set(),
    "Core/manager/routes/maintenance.py": set(),
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_chat_export.py tests/manager/test_db_service.py tests/manager/test_manager_app.py tests/manager/test_routes_maintenance.py tests/manager/test_basic_view_copy.py -k "cannot_open_is_a_503 or reloads_and_hints or hints_restart or whitelists_logs_only or rejects_when_running or backup_open_folder or basic_view_files_have_no_dev_terms" -q -p no:cacheprovider`
Expected: FAIL — `8 failed, 235 deselected`(옛 503 문구 'DB …'·옛 버튼 이름·'메인 서버' 힌트, 거절에 `code`가 없다, 새 끝점이 없다(405), 게이트가 export.py의 'DB'를 잡는다)

- [ ] **Step 3: `routes/export.py`·`db_service.py`·`routes/db.py` — 문구와 거절 코드**

export.py — 머리 주석:

바꾸기 전:
```python
# 않는다). 형식·기간·세션이 잘못되면 400, DB를 열 수 없으면 503 — 둘 다 {"detail", "detail_i18n", "code"}.
```
바꾼 뒤:
```python
# 않는다). 형식·기간·세션이 잘못되면 400, 데이터 파일을 열 수 없으면 503 — 둘 다 {"detail", "detail_i18n", "code"}.
# 거절 문구는 데이터 탭 '대화 내보내기' 카드의 결과 줄에 그대로 보인다(기본 화면 — 스펙 2026-10-13 control-panel-ui §4-7·§6-2).
```

export.py — 503 문구(`_db_opens` 검사 뒤):

바꾸기 전:
```python
            return _error(503, "db_error", [ui_fields("msg", "DB를 열 수 없어 대화를 내보내지 못했습니다")])
```
바꾼 뒤:
```python
            return _error(503, "db_error", [ui_fields("msg", "데이터 파일을 열지 못해 대화를 내보내지 못했습니다 — 잠시 뒤 다시 "
                                                             "시도하세요")])
```


db_service.py — `_BROWSE_DELETE_GUIDE`:

바꾸기 전:
```python
    "serverSettings": ui_text("[서버 설정 초기화]를 사용하세요"),
    "memoryState": ui_text("[대화 로그 초기화]를 사용하세요"),
```
바꾼 뒤:
```python
    # 데이터 탭 '초기화' 카드의 버튼 이름(스펙 2026-10-13 control-panel-ui §4-7 — 탭별 기본 화면 5d: 데이터 표 도구줄에서 옮겼다)
    "serverSettings": ui_text("데이터 탭 '초기화' 카드의 [서버 설정 처음으로]를 누르세요"),
    "memoryState": ui_text("데이터 탭 '초기화' 카드의 [대화 기록 모두 지우기]를 누르세요"),
```

db_service.py — `browse_update`:

바꾸기 전:
```python
            hint = ui_str("메인 서버는 재시작 시 반영됩니다")
```
바꾼 뒤:
```python
            hint = ui_str("서버를 다시 시작하면 반영됩니다")   # 새로 읽은 뒤 사이드바 알림에도 보인다 — 용어 사전의 '서버'
```


db.py — `db_import` 독스트링:

바꾸기 전:
```python
        한다(supervisor.run_while_idle — 그동안 [시작]은 기다린다). 오류로 멈춘 뒤(overall "오류 발생")에도 된다."""
```
바꾼 뒤:
```python
        한다(supervisor.run_while_idle — 그동안 [시작]은 기다린다). 오류로 멈춘 뒤(overall "오류 발생")에도 된다.
        떠 있는 프로세스가 있어 거절하면 code "server_running" — 웹 데이터 탭이 [서버 잠시 멈추기]를 붙인다(탭별 기본 화면 5d)."""
```

db.py — `db_import` 거절 응답:

바꾸기 전:
```python
        if not ran:
            return {"ok": False,
```
바꾼 뒤:
```python
        if not ran:
            return {"ok": False, "code": "server_running",
```


- [ ] **Step 4: `routes/maintenance.py` — [폴더 열기] 끝점**

maintenance.py — 머리 주석(한국어):

바꾸기 전:
```python
# 자동 시작(F11: 관리 패널을 켤 때 서버 자동 시작·Windows 로그인 시 관리 패널 실행).
```
바꾼 뒤:
```python
# 자동 시작(F11: 관리 패널을 켤 때 서버 자동 시작·Windows 로그인 시 관리 패널 실행), 자동 백업 폴더 열기(데이터 탭 '자동 백업' 카드의
# [폴더 열기] — 탭별 기본 화면 5d, 스펙 2026-10-13 control-panel-ui §4-7: 열 폴더는 서버가 정한다, 요청은 경로를 받지 않는다).
```

maintenance.py — 머리 주석(영어):

바꾸기 전:
```python
#     HKCU Run). Applied immediately; invalid input gets a 400 and a registry failure a 500, both with translatable
#     reasons.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
```
바꾼 뒤:
```python
#     HKCU Run), plus opening the automatic-backup folder in the file manager (the server picks the folder). Applied
#     immediately; invalid input gets a 400 and a registry or file-manager failure a 500, all with translatable reasons.
# ──────────────────────────────────────────────────────────────────────────────
import asyncio
import os
```

maintenance.py — import 줄:

바꾸기 전:
```python
from Core.manager import autostart, diag_log
from Core.runtime import ui_prefs
from Core.runtime.ui_text import exc_text, ui_fields, ui_msgs
```
바꾼 뒤:
```python
from Core.manager import autostart, browse, diag_log
from Core.runtime import ui_prefs
from Core.runtime.ui_text import exc_text, tech_value, ui_fields, ui_msgs
```

maintenance.py — `build_router` — 자동 백업 설정 저장 라우트 뒤에 새 `open_backup_folder`:

바꾸기 전:
```python
        return await asyncio.to_thread(_backup_payload)

    @router.get("/api/diagnostics/log-file")
```
바꾼 뒤:
```python
        return await asyncio.to_thread(_backup_payload)

    @router.post("/api/backup/open-folder")
    async def open_backup_folder():
        """'자동 백업' 카드 [폴더 열기] — 자동 백업 폴더(data/backups, 없으면 만든다)를 파일 관리자로 연다. 열 폴더는 서버가 정한다(본문을
        읽지 않는다 — 다른 경로를 열 수 없다). 열지 못하면 500 — 쉬운 사유(detail·detail_i18n)와 원문(tech·tech_i18n, 웹 '▸ 자세히')."""
        folder = auto_backup.backups_dir()
        try:
            await asyncio.to_thread(os.makedirs, folder, exist_ok=True)
            await asyncio.to_thread(browse.open_folder, folder)
        except OSError as e:
            problem = ui_fields("msg", "백업 폴더를 열지 못했습니다 — 서버 폴더의 data/backups를 직접 열어 보세요")
            return JSONResponse(status_code=500, content={**ui_msgs([problem]), **tech_value(e)})
        return {"ok": True, "folder": folder}

    @router.get("/api/diagnostics/log-file")
```


- [ ] **Step 5: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5d_task1.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "데이터 탭 '초기화' 카드의 [대화 기록 모두 지우기]를 누르세요",
    "ctx": "",
    "en": "press [Delete all chat history] on the 'Reset' card of the Data tab"
  },
  {
    "ko": "데이터 탭 '초기화' 카드의 [서버 설정 처음으로]를 누르세요",
    "ctx": "",
    "en": "press [Reset server settings] on the 'Reset' card of the Data tab"
  },
  {
    "ko": "데이터 파일을 열지 못해 대화를 내보내지 못했습니다 — 잠시 뒤 다시 시도하세요",
    "ctx": "",
    "en": "Couldn't open the data file, so the conversation wasn't exported - please try again in a moment"
  },
  {
    "ko": "백업 폴더를 열지 못했습니다 — 서버 폴더의 data/backups를 직접 열어 보세요",
    "ctx": "",
    "en": "Couldn't open the backup folder - open data/backups in the server folder yourself"
  },
  {
    "ko": "서버를 다시 시작하면 반영됩니다",
    "ctx": "",
    "en": "Takes effect when the server restarts"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 6: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_chat_export.py tests/manager/test_db_service.py tests/manager/test_manager_app.py tests/manager/test_routes_maintenance.py tests/manager/test_db_health.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — `154 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/routes/export.py OpenMascotAI_Server/Core/manager/db_service.py OpenMascotAI_Server/Core/manager/routes/db.py OpenMascotAI_Server/Core/manager/routes/maintenance.py OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_chat_export.py OpenMascotAI_Server/tests/manager/test_db_service.py OpenMascotAI_Server/tests/manager/test_manager_app.py OpenMascotAI_Server/tests/manager/test_routes_maintenance.py OpenMascotAI_Server/tests/manager/test_basic_view_copy.py
git commit -m "feat(server): 데이터 탭 서버 쪽 — 대화 내보내기 503 쉬운 문구, 데이터 표 안내가 새 '초기화' 카드 버튼 이름을 가리킴, 설정 칸 힌트 '서버', 되돌리기 거절 code server_running, 자동 백업 폴더 열기 POST /api/backup/open-folder

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 2: 데이터 탭 — 카드 결과 줄 공용(`tabs/sql/lines.js`), '자동 백업' 카드('바로 저장'·가장 최근·[폴더 열기]), '대화 내보내기' 카드

지금 데이터 탭의 결과는 모두 탭 맨 위 '데이터베이스' 카드의 작업 로그 창(`#sql-clear-log`)·System 로그·사이드바 알림에 함께 간다(같은 결과를 두 live region이 두 번 읽고, "자동 백업 설정을 읽지 못했습니다: 관리 서버에 연결하지 못했습니다"처럼 원문이 기본 화면에 보인다). 이 Task는 카드마다 결과 줄을 두는 공용 모듈을 만들고 하위 카드 둘을 옮긴다(탭 몸통 `tabs/sql.js`와 개발자 도구는 Task 3 — 그때까지 옛 `sql.js`가 두 카드를 그대로 붙인다).

- 새 `tabs/sql/lines.js` — `lineHtml(id)`(결과 줄 `#<id>-status` role="status" + '▸ 자세히' `#<id>-more`)·`say(id, text, css, tech, {log})`(같은 글이면 다시 쓰지 않는다, 비우는 것이 아니면 System 로그(고급)에도 — 사이드바 알림은 쓰지 않는다)·`loadFailedSay`·`loadOk`(기억 탭 5c 마무리와 같은 순서 — say가 그 줄의 불러오기 실패 표시를 먼저 거두고, loadFailedSay는 say 뒤에 표시를 단다: 다음 불러오기 성공이 방금 쓴 동작 결과를 지우지 않게)·`failure(err, fallback)`(서버의 쉬운 사유가 있으면 그 글, 관리 패널에 닿지 못했으면 "관리 패널과 연결이 끊겼습니다 — 잠시 뒤 다시 해 보세요"(`api.js`의 "관리 서버에 …" 원문은 '▸ 자세히'), 사유 없는 응답(본문 없는 500, `download.js`의 "HTTP 500" 대체 글)은 fallback).
- '자동 백업'(`tabs/sql/auto_backup.js` — 거의 모든 함수가 바뀌어 통째로): 제목 옆 '바로 저장' 표시(홈 '켜는 방법'과 같은 `.save-badge` — 공통 설계 §6-1), "가장 최근: 오늘 17:29 · 3개 보관 중"(백업 이름 `lucia-auto-YYYYMMDD-HHMMSS…`에서 시각만 — 오늘이 아니면 "2026-10-14 17:29", 없으면 "아직 자동 백업이 없습니다", 이름 목록은 그 줄의 풍선 도움말) + [폴더 열기](Task 1의 끝점 — 폴더 경로는 버튼 풍선 도움말, 실패는 결과 줄 + '▸ 자세히'). 안내 한 줄은 '초기화' 카드 이름으로("… 그리고 아래 '초기화' 카드로 지우기 직전에 …"), '바로 저장됩니다'는 표시로 옮긴다. 저장하는 동안 칸을 끄지 않는다(Enter로 저장한 키보드 사용자의 포커스가 body로 떨어진다) — 저장 중에 또 누른 켜기는 되돌리고, 또 바꾼 보관 개수는 저장이 끝난 뒤 그 칸의 마지막 값으로 한 번 더 저장한다(마지막 값이 이긴다). 탭을 열 때 다시 읽고(하루가 지나 새 백업이 생겼을 수 있다) 늦게 온 응답·저장 중에 온 응답은 버리며, 고치는 중(포커스)인 보관 개수 칸은 덮지 않는다. 처음 읽기 전에는 두 칸을 끈 채 둔다(모르는 값을 저장하지 않게). 켜짐 여부는 `opts.onSettings`로 알린다 — Task 3의 '초기화' 카드 안내 줄이 쓴다. 결과("자동 백업을 껐습니다 — '초기화' 카드로 지우기 전에도 백업하지 않습니다" 등)는 결과 줄, 저장 실패는 "자동 백업 설정을 저장하지 못했습니다 — 잠시 뒤 다시 해 보세요" + '▸ 자세히'(서버 거절 사유·원문).
- '대화 내보내기'(`tabs/sql/chat_export.js`): 스펙대로 지금 그대로 + 개인정보 경고(이미 있다). 설명의 "데이터베이스 백업과 달리"를 "백업 파일과 달리"로, 결과·거절(서버의 쉬운 사유 — Task 1의 503 문구 포함)은 카드 결과 줄, 받는 동안 버튼은 바쁨 표시(`setBusy` — 예전 `disabled`는 포커스를 버렸다), 대화 드롭다운은 사용자 데이터 표시(`data-user-text` — 대화 제목이 든 선택지, 수집기 후속 메모).

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/tabs/sql/lines.js`
- Modify (통째로): `OpenMascotAI_Server/Ui/web/js/tabs/sql/auto_backup.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/sql/chat_export.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/busy.js`·`OpenMascotAI_Server/Ui/web/js/details.js` (머리 주석 — 부르는 곳)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 이 계획의 구역 머리와 새 계약 셋을 덧붙인다(Edit 도구 — `_fn_body`·`_template`은 앞 단계가 이 파일에 둔 도우미다):

test_web_ui_static.py 끝에 덧붙인다:

```python


# ── 탭별 기본 화면 5d(데이터·업데이트·정보 — 스펙 2026-10-13 control-panel-ui §4-7·§4-8) ─────────────────────────────────────
def test_data_tab_card_lines_are_shared_and_quiet():
    """데이터 탭 카드의 결과 줄 공용(tabs/sql/lines.js — 탭별 기본 화면 5d): 줄마다 role="status"와 '▸ 자세히'(details.js — data-detail), 같은
    글은 다시 쓰지 않고, 사이드바 알림 없이 System 로그에만 남긴다(같은 결과를 두 번 읽지 않게). 불러오기 실패 줄은 기억 탭 5c 마무리와 같은
    순서(say가 표시를 먼저 거두고, loadFailedSay는 say 뒤에 표시를 단다). 실패 한 줄은 서버의 쉬운 사유·'관리 패널과 연결이 끊겼습니다'·
    fallback 셋 중 하나이고, 원문(api.js의 '관리 서버 …'·"HTTP 500"·tech)은 '▸ 자세히'로만 간다."""
    lines = _read("tabs/sql/lines.js")
    for needle in ("export function lineHtml(", "export function say(", "export function loadFailedSay(", "export function loadOk(",
                   "export function failure(", 'role="status"', "moreHtml(`${id}-more`)", 'import { appendLog } from "../logs.js";',
                   'const NETWORK_TEXT = "관리 패널과 연결이 끊겼습니다 — 잠시 뒤 다시 해 보세요"; // loc-key'):
        assert needle in lines, f"lines.js: {needle} 누락"
    assert "notify(" not in lines and "notice.js" not in lines, "사이드바 알림은 쓰지 않는다"
    say = _fn_body(lines, "export function say(")
    assert say.index("loadFailed.delete(id);") < say.index("line.textContent = text"), "새 글은 불러오기 실패 표시를 먼저 거둔다"
    assert "if (line.textContent !== text) line.textContent = text;" in say, "같은 글은 다시 쓰지 않는다(화면 낭독기가 또 읽지 않게)"
    assert 'if (log && text && css !== "muted")' in say
    failed = _fn_body(lines, "export function loadFailedSay(")
    assert failed.index("say(id, text") < failed.index("loadFailed.add(id);"), "표시는 say 뒤에 단다(기억 탭 5c 마무리와 같은 순서)"
    fail = _fn_body(lines, "export function failure(")
    assert fail.index("err.network") < fail.index("err.detailI18n"), "관리 패널에 닿지 못한 실패가 먼저 — api.js 원문은 '▸ 자세히'로"
    assert "^HTTP" in fail and "return [fallback, [...tech, err.message" in fail, "download.js의 'HTTP 500' 대체 글은 기본 화면에 쓰지 않는다"


def test_data_tab_auto_backup_card_saves_instantly_and_opens_the_folder():
    """'자동 백업' 카드(스펙 2026-10-13 control-panel-ui §4-7·§5-2 — '바로 저장'): 표시·하루 한 번·보관 개수, "가장 최근: … · N개 보관 중"과
    [폴더 열기](서버가 정한 폴더 — POST /api/backup/open-folder), 결과는 카드 결과 줄(사이드바 알림 없음). 저장하는 동안 칸을 끄지 않는다
    (Enter로 저장한 키보드 사용자의 포커스 — 겹친 바꿈은 되돌린다). 탭을 열 때 다시 읽되 늦게 온 응답·저장 중에 온 응답은 버리고 고치는 중인
    칸은 덮지 않는다. 켜짐 여부는 데이터 탭에 알린다('초기화' 카드의 지우기 전 백업 안내)."""
    ab = _read("tabs/sql/auto_backup.js")
    card = _fn_body(ab, "export function cardHtml(")
    for needle in ('id="sql-auto-card"', 'class="save-badge"', 't("바로 저장")', 'id="sql-backup-open"', 't("폴더 열기")',
                   "lineHtml(LINE)", 'id="sql-backup-info"'):
        assert needle in card, f"auto_backup.js 카드: {needle} 누락"
    assert 'const LINE = "sql-auto";' in ab and "report(" not in ab and "notify(" not in ab
    render = _fn_body(ab, "function render(")
    assert "if (document.activeElement !== keep) keep.value = String(saved.keep);" in render, "고치는 중인 칸은 덮지 않는다"
    assert "onSettings({ ...saved });" in render
    assert 't("가장 최근: {0} · {1}개 보관 중", whenOf(backups[0]), backups.length)' in render and 't("아직 자동 백업이 없습니다")' in render
    assert 't("오늘 {0}"' in _fn_body(ab, "function whenOf(")
    load = _fn_body(ab, "async function load(")
    assert "if (seq !== loadSeq || saving) return;" in load and "loadOk(LINE);" in load and "loadFailedSay(LINE," in load
    for fn in ("async function saveEnabled(", "async function saveKeep("):
        body = _fn_body(ab, fn)
        assert "disabled" not in body, f"{fn}: 저장하는 동안 칸을 끄지 않는다(포커스가 body로 떨어진다)"
        assert "loadSeq += 1;" in body and "afterSave();" in body, f"{fn}: 도는 읽기 응답은 버리고 저장 표시는 꼭 내린다"
    keep = _fn_body(ab, "async function saveKeep(")
    assert keep.index("if (saving) { keepAgain = true; return; }") < keep.index("api.put("), \
        "저장하는 동안 또 바꾼 값은 되돌리지 않고 끝난 뒤 한 번 더 저장한다(마지막 값이 이긴다)"
    assert "if (keepAgain) {" in _fn_body(ab, "function afterSave(")
    opener = _fn_body(ab, "async function openFolder(")
    assert 'api.post("/api/backup/open-folder")' in opener and "if (isBusy(btn)) return;" in opener and "setBusy(btn, true);" in opener
    assert 'e.detail.tab === "sql"' in _fn_body(ab, "export function init(")
    assert "export function refresh()" in ab


def test_data_tab_chat_export_card_reports_in_its_own_line():
    """'대화 내보내기' 카드(스펙 2026-10-13 control-panel-ui §4-7 — 지금 그대로 + 개인정보 경고): 받는 동안 버튼은 바쁨 표시(busy.js — 포커스
    유지), 결과·거절(서버의 쉬운 사유)은 카드 결과 줄('▸ 자세히'에 원문), 대화 드롭다운은 사용자 데이터(data-user-text — 대화 제목), 설명은
    '데이터베이스' 대신 '백업 파일'."""
    ex = _read("tabs/sql/chat_export.js")
    card = _fn_body(ex, "export function cardHtml(")
    for needle in ('id="sql-chat-session" data-user-text', "lineHtml(LINE)", "card-note card-warn",
                   't("대화를 메모장이나 다른 프로그램에서 바로 열리는 파일로 내려받습니다. 백업 파일과 달리 대화만 들어갑니다(기억·설정은 빠집니다).")'):
        assert needle in card, f"chat_export.js 카드: {needle} 누락"
    assert "데이터베이스" not in ex and "report(" not in ex and "notify(" not in ex
    run = _fn_body(ex, "async function onExport(")
    assert "if (isBusy(button)) return;" in run and "setBusy(button, true);" in run and "setBusy(button, false);" in run
    assert "disabled" not in run and "failure(err," in run and 'say(LINE, plain, "log-error", tech);' in run
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -k "data_tab_card_lines or data_tab_auto_backup_card or data_tab_chat_export_card" -q -p no:cacheprovider`
Expected: FAIL — `3 failed, 154 deselected`(`tabs/sql/lines.js`가 없다, 자동 백업 카드에 '바로 저장'·[폴더 열기]·결과 줄이 없다, 대화 내보내기가 아직 `report`·`disabled`를 쓴다)

- [ ] **Step 3: 새 `tabs/sql/lines.js`**

`OpenMascotAI_Server/Ui/web/js/tabs/sql/lines.js`를 Write 도구로 만든다(정규식 `/^HTTP \d{3}$/`의 `\d`가 그대로 들어갔는지 디스크에서 확인 — Git Bash `grep -cF 'HTTP \d{3}$/' OpenMascotAI_Server/Ui/web/js/tabs/sql/lines.js`가 1):

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/sql/lines.js
// 데이터 탭 카드의 결과 줄 공용(탭별 기본 화면 5d — 스펙 2026-10-13 control-panel-ui §4-7; 기억 탭 tabs/memory.js의 say·loadFailedSay와 같은
// 규칙). 카드마다 결과 줄 하나(#<id>-status, role="status")와 '▸ 자세히'(#<id>-more — details.js, 서버 사유 원문·예외 글은 여기에만).
//   · say: 같은 글이면 다시 쓰지 않는다(화면 낭독기가 또 읽지 않게). 비우는 것이 아니면 같은 줄(+ '▸ 자세히' 글)을 System 로그(고급 '기록·진단')에도
//     남긴다 — 사이드바 알림은 쓰지 않는다(같은 결과를 두 곳에서 두 번 읽지 않게). { log: false }는 로그에 남기지 않는다(새로 읽은 뒤 다시
//     보이는 줄·막힌 버튼의 까닭처럼 이미 남긴 것).
//   · loadFailedSay·loadOk: 불러오기 실패 줄은 다음에 잘 읽히면 지우고, 그사이 동작 결과가 덮었으면(say) 그대로 둔다(say가 그 표시를 먼저
//     거두고, loadFailedSay는 say 뒤에 표시를 단다 — 기억 탭 5c 마무리와 같은 순서).
//   · failure: 요청 실패 → [기본 화면 한 줄, '▸ 자세히' 줄 목록]. 서버가 준 쉬운 사유(detail·detail_i18n)가 있으면 그 글, 관리 패널에 닿지
//     못했으면(err.network) 쉬운 한 줄(api.js의 원문은 '▸ 자세히'), 사유 없는 응답(본문 없는 500, download.js의 "HTTP 500" 대체 글)이면
//     fallback — 요청 줄·상태 번호·tech는 '▸ 자세히'.
// 부르는 곳: tabs/sql.js('백업'·'초기화'·'데이터 파일' 카드), tabs/sql/auto_backup.js, tabs/sql/chat_export.js, tabs/sql/browser.js.
// 다른 탭 모듈은 import하지 않는다(로그 창 tabs/logs.js의 appendLog만).
// EN: Shared result line for the Data tab's cards — one role="status" line per card plus a "Details" fold for raw server text.
//     A line is rewritten only when its text changes and is mirrored to the System log (never to the sidebar notice);
//     load-failure lines clear themselves on the next good load unless an action result replaced them. failure() turns a
//     request error into a plain line and detail lines.
// ──────────────────────────────────────────────────────────────────────────────
import { fillMore, moreHtml } from "../../details.js";
import { appendLog } from "../logs.js";
import { t, tErr, tMsg } from "../../i18n.js";

// 관리 패널(이 화면을 띄운 프로그램)에 닿지 못했을 때의 쉬운 한 줄 — 원문 키(쓰는 곳에서 t()). api.js의 사유 원문은 '▸ 자세히'로 간다
const NETWORK_TEXT = "관리 패널과 연결이 끊겼습니다 — 잠시 뒤 다시 해 보세요"; // loc-key

const loadFailed = new Set();     // 불러오기 실패를 보이고 있는 결과 줄 id — 다음에 잘 읽히면 그 줄만 지운다(loadOk)

/** 결과 줄과 '▸ 자세히' 상자 HTML — id는 카드 이름(예: "sql-backup" → #sql-backup-status·#sql-backup-more). 고정 문구뿐. */
export function lineHtml(id) {
  return `<div class="row"><span id="${id}-status" class="muted" role="status"></span></div>${moreHtml(`${id}-more`)}`;
}

/** 결과 줄 — css는 muted(지움·진행)·log-success·log-warning·log-error, tech(원문 줄 목록 — 빈 줄은 뺀다)는 '▸ 자세히'에. 새 글은 그 줄의
 *  '불러오기 실패' 표시를 거둔다 — 다음 불러오기 성공(loadOk)이 방금 쓴 동작 결과를 지우지 않게. opts.log가 거짓이면 System 로그에 남기지 않는다. */
export function say(id, text, css = "muted", tech = [], { log = true } = {}) {
  loadFailed.delete(id);
  const line = document.getElementById(`${id}-status`);
  if (line) {
    line.className = css;
    if (line.textContent !== text) line.textContent = text;
  }
  const extra = tech.filter((x) => typeof x === "string" && x.trim());
  fillMore(`${id}-more`, extra);
  if (log && text && css !== "muted") {
    appendLog({ channel: "system", css, message: extra.length ? `${text} (${extra.join(" / ")})` : text });
  }
}

/** 불러오기 실패 — 결과 줄에 쉬운 한 줄과 '▸ 자세히'. 다음에 잘 읽히면(loadOk) 이 줄만 지운다. 표시는 say 뒤에 단다(say가 그 표시를 거둔다). */
export function loadFailedSay(id, text, tech = []) {
  say(id, text, "log-error", tech);
  loadFailed.add(id);
}

/** 불러오기 성공 — 그 결과 줄이 불러오기 실패를 보이고 있었으면 지운다(동작 결과 줄은 그대로). */
export function loadOk(id) {
  if (loadFailed.delete(id)) say(id, "");
}

/** 요청 실패(api.js·download.js가 던진 Error 또는 fetch의 TypeError) → [기본 화면 한 줄, '▸ 자세히' 줄 목록]. 서버의 쉬운 사유가 있으면
 *  그 글이 한 줄이고, 관리 패널에 닿지 못했으면 NETWORK_TEXT, 사유가 없으면 fallback. 원문(tech·요청 줄·상태 번호)은 '▸ 자세히'. */
export function failure(err, fallback) {
  if (!err) return [fallback, []];
  if (err.network) return [t(NETWORK_TEXT), [tErr(err)]];
  const tech = [tMsg({ tech: err.tech, tech_i18n: err.techI18n }, "tech")];
  const detail = typeof err.detail === "string" ? err.detail : "";
  if (Array.isArray(err.detailI18n) || (detail && !/^HTTP \d{3}$/.test(detail))) return [tErr(err), tech];
  return [fallback, [...tech, err.message || ""]];
}
```


- [ ] **Step 4: `tabs/sql/auto_backup.js` 통째로 다시 쓰기**

먼저 기준 파일인지 본다(저장소 루트): `git diff --quiet f61c6193 -- OpenMascotAI_Server/Ui/web/js/tabs/sql/auto_backup.js` — 출력 없이 종료 코드 0이어야 한다. 0이 아니면 쓰지 말고 멈춰서 보고한다. 그다음 아래 내용으로 Write 도구로 통째로 쓴다(이름 정규식의 `\d`가 그대로 들어갔는지 — Git Bash `grep -cF '(\d{4})(\d{2})(\d{2})' OpenMascotAI_Server/Ui/web/js/tabs/sql/auto_backup.js`가 1):

auto_backup.js — 통째로(Write 도구):

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/sql/auto_backup.js
// 데이터 탭 '자동 백업' 카드(스펙 2026-10-13 control-panel-ui §4-7 — 보고서 D19/F4, 결정 G9: 기본 켜짐·7개) — 설명서 server/maintenance.md
// "자동 백업" 절의 화면. 관리 패널을 켤 때 하루 한 번(그리고 '초기화' 카드로 지우기 직전에) data/backups에 데이터를 복사해 두고 최근 것부터
// 보관 개수만큼 남긴다.
//   · 켜기·보관 개수는 [설정 적용]을 거치지 않고 바로 저장한다('바로 저장' 표시 — GET/PUT /api/backup/settings, data/ui_prefs.json, 재시작
//     없음). 보관 개수는 숫자 칸 규칙(num_field — 1~keep_max 정수)으로 보고, 바꾼 값이 범위 밖이면 칸 옆에 사유만 보이고 저장하지 않는다.
//     저장이 실패하면 칸을 마지막 저장값으로 되돌린다. 저장하는 동안 칸을 끄지 않는다(Enter로 저장한 키보드 사용자의 포커스가 body로
//     떨어지지 않게) — 저장 중에 또 누른 켜기는 되돌리고, 또 바꾼 보관 개수는 저장이 끝난 뒤 그 칸의 마지막 값으로 한 번 더 저장한다
//     (saving·keepAgain — 마지막 값이 이긴다).
//   · "가장 최근: 오늘 17:29 · 5개 보관 중" + [폴더 열기](POST /api/backup/open-folder — 서버가 정한 자동 백업 폴더를 연다, 폴더 경로는 버튼의
//     풍선 도움말, 백업 이름 목록은 그 줄의 풍선 도움말).
//   · 결과는 카드 안 결과 줄(lines.js — role="status", 서버 원문은 '▸ 자세히', System 로그에도). 사이드바 알림은 쓰지 않는다.
//   · 탭을 열 때(oma:tab-shown)와 refresh()(데이터 탭이 지운 뒤 — 지우기 전 백업이 하나 늘었다) 다시 읽는다. 요청 번호로 늦게 온 응답은
//     버리고(저장 중에 온 읽기 응답도 — 저장 응답이 그린다), 보관 개수 칸을 고치는 중(포커스)이면 그 칸 값은 덮지 않는다. 글이 같으면 다시
//     쓰지 않는다.
//   · 켜짐 여부는 opts.onSettings({enabled, keep})로 알린다 — '초기화' 카드의 "지우기 전에 자동으로 백업합니다" 줄(tabs/sql.js).
// 부르는 곳: tabs/sql.js(cardHtml을 '백업' 카드 아래에 넣고 init을 부른다).
// EN: "Automatic backup" card on the Data tab — daily snapshot on/off and how many to keep (1..keep_max), saved instantly through
//     /api/backup/settings ("Saves instantly" badge); an out-of-range count only shows the reason next to the field. Shows the
//     newest backup time and count with an [Open folder] button, reports results in the card's own status line, re-reads on tab
//     show (late answers dropped) and tells tabs/sql.js whether backups are on.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { isBusy, setBusy } from "../../busy.js";
import { problemOf, rawOf, renderReason } from "../../num_field.js";
import { failure, lineHtml, loadFailedSay, loadOk, say } from "./lines.js";
import { t } from "../../i18n.js";

// 보관 개수 칸 정의(num_field) — 상한은 서버 keep_max로 덮인다. 라벨은 원문 키(그릴 때 t())
const KEEP = { label: "보관 개수", min: 1, max: 60, int: true, def: 7 }; // loc-key
// 자동 백업 파일 이름 — lucia-auto-YYYYMMDD-HHMMSS[-이유].db(서버 Core/db/auto_backup._NAME_RE와 같은 꼴). 날짜·시·분만 꺼내 쓴다
const NAME_RE = /^lucia-auto-(\d{4})(\d{2})(\d{2})-(\d{2})(\d{2})\d{2}/;
const LINE = "sql-auto";     // 이 카드의 결과 줄(lines.js)
const SAVE_FAILED = "자동 백업 설정을 저장하지 못했습니다 — 잠시 뒤 다시 해 보세요"; // loc-key

let onSettings = () => {};   // 켜기·보관 개수가 정해질 때마다 — tabs/sql.js가 '초기화' 카드 안내를 맞춘다
let saved = { enabled: true, keep: 7 };   // 마지막으로 읽거나 저장한 값 — 실패하면 되돌릴 기준
let loaded = false;          // 한 번이라도 읽었다 — 그 전에는 칸을 끈 채 둔다(모르는 값을 저장하지 않게)
let saving = false;          // 저장 중 — 겹친 바꿈을 받지 않는다(같은 값을 두 번 보내거나 앞 응답이 뒤 값을 덮지 않게)
let keepAgain = false;       // 저장하는 동안 보관 개수 칸을 또 바꿨다 — 끝나면 그 칸의 마지막 값으로 한 번 더 저장한다
let loadSeq = 0;             // 읽기 요청 번호 — 늦게 온 앞 응답이 새 값을 덮지 않게

/** 카드 HTML — '바로 저장' 표시·켜기·보관 개수(사유 줄)·가장 최근 백업과 [폴더 열기]·결과 줄·안내. 고정 문구뿐. */
export function cardHtml() {
  return `
    <div class="card" id="sql-auto-card">
      <div class="row card-head"><h3>${t("자동 백업")}</h3>
        <span class="save-badge" title="${t("누르는 즉시 저장됩니다 — [설정 적용]을 누르지 않아도 됩니다")}">${t("바로 저장")}</span></div>
      <div class="row">
        <label><input type="checkbox" id="sql-backup-enabled" disabled> ${t("하루 한 번 자동 백업")}</label>
        <div class="field"><label for="sql-backup-keep">${t(KEEP.label)}</label>
          <input type="number" id="sql-backup-keep" min="${KEEP.min}" max="${KEEP.max}" step="1" style="width:72px" disabled
                 aria-describedby="sql-backup-keep-reason">
          <span class="field-unit">${t("개")}</span>
          <span class="num-reason" id="sql-backup-keep-reason"></span></div>
      </div>
      <div class="row"><span id="sql-backup-info" class="muted"></span><button id="sql-backup-open">${t("폴더 열기")}</button></div>
      ${lineHtml(LINE)}
      <div class="card-note">${t("관리 패널을 켤 때 하루 한 번, 그리고 아래 '초기화' 카드로 지우기 직전에 데이터를 서버 폴더의 data/backups에 복사해 두고 최근 것부터 보관 개수만큼 남깁니다. 백업 파일에도 대화가 그대로 들어 있습니다.")}</div>
    </div>`;
}

/** 칸·[폴더 열기]를 배선하고 지금 설정을 읽는다. opts.onSettings({enabled, keep}) — 값이 정해질 때마다(tabs/sql.js). */
export function init(opts = {}) {
  if (typeof opts.onSettings === "function") onSettings = opts.onSettings;
  document.getElementById("sql-backup-enabled").addEventListener("change", saveEnabled);
  const keep = document.getElementById("sql-backup-keep");
  keep.addEventListener("input", () => renderKeepReason());
  keep.addEventListener("change", saveKeep);
  document.getElementById("sql-backup-open").addEventListener("click", openFolder);
  // 탭을 열 때 다시 읽는다 — 하루가 지나 새 백업이 생겼거나 다른 창에서 바꿨을 수 있다
  window.addEventListener("oma:tab-shown", (e) => {
    if (e.detail && e.detail.tab === "sql") load();
  });
  load();
}

/** 다시 읽는다 — 데이터 탭이 '초기화' 카드로 지운 뒤(지우기 전 자동 백업이 하나 늘었다) 부른다. */
export function refresh() {
  load();
}

/** 백업 파일 이름 → "오늘 17:29" 또는 "2026-10-14 17:29"(이 컴퓨터의 날짜 기준). 이름 꼴이 다르면 이름 그대로. */
function whenOf(name) {
  const m = NAME_RE.exec(String(name || ""));
  if (!m) return String(name || "");
  const [, y, mo, d, h, mi] = m;
  const now = new Date();
  const today = `${now.getFullYear()}${String(now.getMonth() + 1).padStart(2, "0")}${String(now.getDate()).padStart(2, "0")}`;
  return `${y}${mo}${d}` === today ? t("오늘 {0}", `${h}:${mi}`) : `${y}-${mo}-${d} ${h}:${mi}`;
}

/** 응답({enabled, keep, keep_min, keep_max, folder, backups — 최신부터})을 칸·안내 줄에 그린다. 고치는 중인 보관 개수 칸은 덮지 않는다. */
function render(s) {
  if (!s) return;
  saved = { enabled: Boolean(s.enabled), keep: Number(s.keep) };
  loaded = true;
  if (Number.isInteger(s.keep_max)) KEEP.max = s.keep_max;
  if (Number.isInteger(s.keep_min)) KEEP.min = s.keep_min;
  const box = document.getElementById("sql-backup-enabled");
  box.disabled = false;
  box.checked = saved.enabled;
  const keep = document.getElementById("sql-backup-keep");
  if (document.activeElement !== keep) keep.value = String(saved.keep);
  keep.min = String(KEEP.min);
  keep.max = String(KEEP.max);
  keep.disabled = !saved.enabled;
  const backups = Array.isArray(s.backups) ? s.backups : [];
  const info = document.getElementById("sql-backup-info");
  const text = backups.length ? t("가장 최근: {0} · {1}개 보관 중", whenOf(backups[0]), backups.length)
                              : t("아직 자동 백업이 없습니다");
  if (info.textContent !== text) info.textContent = text;
  info.title = backups.join("\n");
  document.getElementById("sql-backup-open").title = s.folder ? t("{0} 폴더를 엽니다", s.folder) : "";
  renderKeepReason();
  onSettings({ ...saved });
}

/** 보관 개수 칸 옆 사유를 다시 그린다(범위 밖·정수 아님은 빨강). 비운 칸은 사유 없이 둔다 — 저장하면 지금 값으로 돌아간다. */
function renderKeepReason() {
  const keep = document.getElementById("sql-backup-keep");
  const reason = document.getElementById("sql-backup-keep-reason");
  if (String(keep.value).trim() === "" && !keep.validity.badInput) {
    keep.classList.remove("bad");
    reason.classList.remove("bad", "warn", "info");
    reason.textContent = "";
    return;
  }
  renderReason(KEEP, keep, reason, saved.keep);
}

/** GET /api/backup/settings — 늦게 온 앞 응답과 저장 중에 온 응답은 버린다(저장 응답이 그린다). 실패하면 결과 줄에 알리고, 한 번도 못
 *  읽었으면 칸을 끈 채 둔다(모르는 값을 저장하지 않게). */
async function load() {
  const seq = ++loadSeq;
  try {
    const s = await api.get("/api/backup/settings");
    if (seq !== loadSeq || saving) return;
    render(s);
    loadOk(LINE);
  } catch (err) {
    if (seq !== loadSeq) return;
    const [, tech] = failure(err, "");
    loadFailedSay(LINE, loaded ? t("자동 백업 설정을 다시 읽지 못했습니다 — 다른 탭에 갔다가 돌아오면 다시 읽습니다")
                               : t("자동 백업 설정을 읽지 못했습니다 — 다른 탭에 갔다가 돌아오면 다시 읽습니다"), tech);
  }
}

/** 저장 실패의 결과 줄 — 관리 패널에 닿지 못했으면 그 한 줄, 아니면 SAVE_FAILED. 서버 거절 사유·원문은 '▸ 자세히'. */
function saveFailed(err) {
  const [plain, tech] = failure(err, t(SAVE_FAILED));
  const network = Boolean(err && err.network);
  say(LINE, network ? plain : t(SAVE_FAILED), "log-error", network ? tech : [plain, ...tech]);
}

/** 저장이 끝났다 — 저장하는 동안 보관 개수 칸을 또 바꿨으면(keepAgain) 그 칸의 마지막 값으로 한 번 더 저장한다(마지막 값이 이긴다). */
function afterSave() {
  saving = false;
  if (keepAgain) {
    keepAgain = false;
    saveKeep();
  }
}

/** [하루 한 번 자동 백업] 체크를 바로 저장한다 — 실패하면 되돌린다. 저장 중에 또 누르면 그 누름은 되돌린다. */
async function saveEnabled(e) {
  const box = e.target;
  if (saving) { box.checked = !box.checked; return; }
  const on = box.checked;
  saving = true;
  loadSeq += 1;                 // 도는 읽기의 응답은 버린다 — 이 저장의 응답이 그린다
  try {
    render(await api.put("/api/backup/settings", { enabled: on }));
    say(LINE, on ? t("자동 백업을 켰습니다 — 관리 패널을 켤 때 하루 한 번 백업합니다")
                 : t("자동 백업을 껐습니다 — '초기화' 카드로 지우기 전에도 백업하지 않습니다"),
        on ? "log-success" : "log-warning");
  } catch (err) {
    box.checked = !on;
    saveFailed(err);
  } finally {
    afterSave();
  }
}

/** 보관 개수를 바로 저장한다 — 바꾼 값이 범위 밖·정수 아님이면 사유만 보이고 저장하지 않는다. 실패하면 저장값으로 되돌린다. */
async function saveKeep() {
  const input = document.getElementById("sql-backup-keep");
  const raw = rawOf(input);                       // 숫자가 아닌 글을 쳤으면 "?"(브라우저가 value를 비운다)
  const problem = problemOf(KEEP, raw);
  if (problem || String(raw).trim() === "") {
    renderKeepReason();
    if (problem) say(LINE, t("보관 개수: {0}", problem), "log-warning", [], { log: false });
    else input.value = String(saved.keep);          // 비우면 저장값으로(서버 기본값이 아니라 지금 값을 지킨다)
    return;
  }
  const keep = Number(raw);
  if (saving) { keepAgain = true; return; }       // 도는 저장이 끝나면 이 칸의 마지막 값으로 한 번 더(afterSave)
  if (keep === saved.keep) { renderKeepReason(); return; }
  saving = true;
  loadSeq += 1;
  try {
    render(await api.put("/api/backup/settings", { keep }));
    say(LINE, t("자동 백업 보관 개수를 {0}개로 바꿨습니다", keep), "log-success");
  } catch (err) {
    input.value = String(saved.keep);
    renderKeepReason();
    saveFailed(err);
  } finally {
    afterSave();
  }
}

/** [폴더 열기] — 서버가 정한 자동 백업 폴더를 파일 관리자로 연다. 바쁜 동안의 누름은 무시하고 포커스는 그대로 둔다. 열리면 지난 실패 줄을 거둔다. */
async function openFolder(e) {
  const btn = e.currentTarget;
  if (isBusy(btn)) return;
  setBusy(btn, true);
  try {
    await api.post("/api/backup/open-folder");
    say(LINE, "");
  } catch (err) {
    const [plain, tech] = failure(err, t("백업 폴더를 열지 못했습니다 — 잠시 뒤 다시 해 보세요"));
    say(LINE, plain, "log-error", tech);
  } finally {
    setBusy(btn, false);
  }
}
```


- [ ] **Step 5: `tabs/sql/chat_export.js` — 결과 줄·바쁨 표시·사용자 데이터 표시**

Edit 도구, 위에서 아래 순서:

chat_export.js — 머리 주석·import:

바꾸기 전:
```js
// DB 탭 "대화 내보내기" 카드(보고서 F9) — 설명서 server/maintenance.md "대화 내보내기" 절의 화면.
// 형식(Markdown·텍스트·JSON)과 기간(시작·끝 날짜 — 두 날짜 모두 포함, 한쪽을 비우면 처음부터·끝까지, 둘 다 비우면 전체)을 골라
// [대화 내보내기]를 누르면 GET /api/logs/export?format=&from=&to=&lang=(지금 화면 언어 — 파일 속 제목·이름표가 따른다)를 fetch로
// 받아 상태를 확인한 뒤에만 blob으로 저장한다(download.js — 링크로 받으면 서버 오류 JSON이 파일로 저장된다). 오류(형식·기간 400,
// DB 503)는 서버의 사람 말 사유(detail_i18n). 시작이 끝보다 뒤면 보내지 않고 알린다. 내보낸 파일에는 대화가 그대로 들어 있다는
// 안내를 카드에 둔다. 날짜 칸은 설정이 아니라 [설정 적용]·미적용 판정과 무관하다.
// 대화 드롭다운(스펙 2026-10-08 §7) — GET /api/sessions로 "전체"+세션(최근 활동 순)을 채우고(포커스할 때마다 다시 읽는다) 고른 값을 session=<id> 인자로
// 보낸다. "전체"는 인자 없음 = 여러 대화가 시간순으로 섞여 나온다. 서버/DB 문자열(제목)은 option의 textContent로만 싣는다.
// 부르는 곳: tabs/sql.js(cardHtml을 데이터베이스 카드 아래에 넣고 init을 부른다 — 결과는 sql.js가 준 report로).
// EN: "Export conversation" card on the DB tab — pick a format, an optional conversation (session) and an optional date range,
//     fetch /api/logs/export in the current panel language, check the status and save the file as a blob; server reasons
//     are shown in plain words.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { fetchFile, saveBlob } from "../../download.js";
import { language, t, tErr } from "../../i18n.js";
```
바꾼 뒤:
```js
// 데이터 탭 "대화 내보내기" 카드(보고서 F9, 스펙 2026-10-13 control-panel-ui §4-7 — 지금 그대로 + 개인정보 경고) — 설명서 server/maintenance.md
// "대화 내보내기" 절의 화면.
// 형식(Markdown·텍스트·JSON)과 기간(시작·끝 날짜 — 두 날짜 모두 포함, 한쪽을 비우면 처음부터·끝까지, 둘 다 비우면 전체)을 골라
// [대화 내보내기]를 누르면 GET /api/logs/export?format=&from=&to=&lang=(지금 화면 언어 — 파일 속 제목·이름표가 따른다)를 fetch로
// 받아 상태를 확인한 뒤에만 blob으로 저장한다(download.js — 링크로 받으면 서버 오류 JSON이 파일로 저장된다). 거절(형식·기간 400,
// 데이터 파일 503)은 서버의 쉬운 사유(detail_i18n)를 결과 줄에, 원문은 '▸ 자세히'(lines.js — 사이드바 알림은 쓰지 않는다). 시작이 끝보다
// 뒤면 보내지 않고 알린다. 내보낸 파일에는 대화가 그대로 들어 있다는 경고를 카드에 둔다. 날짜 칸은 설정이 아니라 [설정 적용]·미적용
// 판정과 무관하다. 누른 버튼은 받는 동안 바쁨 표시(busy.js — 포커스가 남는다).
// 대화 드롭다운(스펙 2026-10-08 §7) — GET /api/sessions로 "전체"+세션(최근 활동 순)을 채우고(포커스할 때마다 다시 읽는다) 고른 값을 session=<id> 인자로
// 보낸다. "전체"는 인자 없음 = 여러 대화가 시간순으로 섞여 나온다. 서버/DB 문자열(제목)은 option의 textContent로만 싣고, 드롭다운은 사용자
// 데이터(data-user-text — 기본 화면 글 검사에서 뺀다)다.
// 부르는 곳: tabs/sql.js(cardHtml을 '자동 백업' 카드 아래에 넣고 init을 부른다).
// EN: "Export conversation" card on the Data tab — pick a format, an optional conversation (session) and an optional date range,
//     fetch /api/logs/export in the current panel language, check the status and save the file as a blob; the result (or the
//     server's plain reason, raw text under "Details") goes to the card's own status line.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { isBusy, setBusy } from "../../busy.js";
import { fetchFile, saveBlob } from "../../download.js";
import { failure, lineHtml, say } from "./lines.js";
import { language, t } from "../../i18n.js";
```

chat_export.js — `FORMATS`:

바꾸기 전:
```js
];

let report = () => {};       // 결과 한 줄(DB 탭 로그 + System 로그 + 사이드바 알림) — init이 받는다

/** 카드 HTML — 형식·기간·[대화 내보내기]와 안내. 고정 문구뿐. */
```
바꾼 뒤:
```js
];
const LINE = "sql-chat";     // 이 카드의 결과 줄(lines.js)

/** 카드 HTML — 형식·기간·[대화 내보내기]·결과 줄과 안내·개인정보 경고. 고정 문구뿐. */
```

chat_export.js — `cardHtml`:

바꾸기 전:
```js
      <div class="muted">${t("대화를 메모장이나 다른 프로그램에서 바로 열리는 파일로 내려받습니다. 데이터베이스 백업과 달리 대화만 들어갑니다(기억·설정 제외).")}</div>
      <div class="row">
        <div class="field"><label for="sql-chat-format">${t("형식")}</label><select id="sql-chat-format">${options}</select></div>
        <div class="field"><label for="sql-chat-session">${t("대화")}</label><select id="sql-chat-session"><option value="">${t("전체")}</option></select></div>
```
바꾼 뒤:
```js
      <div class="muted">${t("대화를 메모장이나 다른 프로그램에서 바로 열리는 파일로 내려받습니다. 백업 파일과 달리 대화만 들어갑니다(기억·설정은 빠집니다).")}</div>
      <div class="row">
        <div class="field"><label for="sql-chat-format">${t("형식")}</label><select id="sql-chat-format">${options}</select></div>
        <div class="field"><label for="sql-chat-session">${t("대화")}</label><select id="sql-chat-session" data-user-text><option value="">${t("전체")}</option></select></div>
```

chat_export.js — `cardHtml`:

바꾸기 전:
```js
      </div>
```
바꾼 뒤:
```js
      </div>
      ${lineHtml(LINE)}
```

chat_export.js — `init`:

바꾸기 전:
```js
/** [대화 내보내기]를 배선하고 세션 드롭다운을 채운다(포커스할 때마다 다시 읽는다 — 새 세션이 생겼을 수 있다). opts.report(message, css) — 결과 한 줄. */
export function init(opts = {}) {
  if (typeof opts.report === "function") report = opts.report;
```
바꾼 뒤:
```js
/** [대화 내보내기]를 배선하고 세션 드롭다운을 채운다(포커스할 때마다 다시 읽는다 — 새 세션이 생겼을 수 있다). */
export function init() {
```

chat_export.js — `onExport`:

바꾸기 전:
```js
/** [대화 내보내기] — 기간을 확인하고 GET /api/logs/export를 받아(상태 확인 뒤) 파일로 저장한다. */
async function onExport() {
  const button = document.getElementById("sql-chat-export");
```
바꾼 뒤:
```js
/** [대화 내보내기] — 기간을 확인하고 GET /api/logs/export를 받아(상태 확인 뒤) 파일로 저장한다. 받는 동안의 누름은 무시한다(바쁨 표시). */
async function onExport() {
  const button = document.getElementById("sql-chat-export");
  if (isBusy(button)) return;
```

chat_export.js — `onExport`:

바꾸기 전:
```js
    report(t("기간의 시작 날짜가 끝 날짜보다 뒤입니다 — 날짜를 바꿔 주세요"), "log-warning");
```
바꾼 뒤:
```js
    say(LINE, t("기간의 시작 날짜가 끝 날짜보다 뒤입니다 — 날짜를 바꿔 주세요"), "log-warning", [], { log: false });
```

chat_export.js — `onExport`:

바꾸기 전:
```js
  button.disabled = true;
```
바꾼 뒤:
```js
  setBusy(button, true);
  say(LINE, t("대화를 내보내는 중…"));
```

chat_export.js — `onExport`:

바꾸기 전:
```js
    report(t("대화를 내보냈습니다: {0} — 대화가 그대로 들어 있으니 보관에 조심하세요", name), "log-success");
  } catch (err) {
    report(t("대화 내보내기 실패: {0}", tErr(err)), "log-error");
  } finally {
    button.disabled = false;
```
바꾼 뒤:
```js
    say(LINE, t("대화를 내보냈습니다: {0} — 대화가 그대로 들어 있으니 보관에 조심하세요", name), "log-success");
  } catch (err) {
    const [plain, tech] = failure(err, t("대화를 내보내지 못했습니다 — 잠시 뒤 다시 해 보세요"));
    say(LINE, plain, "log-error", tech);
  } finally {
    setBusy(button, false);
```


- [ ] **Step 6: `busy.js`·`details.js` 머리 주석(부르는 곳)**

busy.js — 머리 주석:

바꾸기 전:
```js
// [삭제])·tabs/memory.js(기억 탭의 누른 버튼)도 부른다.
```
바꾼 뒤:
```js
// [삭제])·tabs/memory.js(기억 탭의 누른 버튼)도, 5d부터 tabs/sql/auto_backup.js([폴더 열기])·tabs/sql/chat_export.js([대화 내보내기])도 부른다.
```


details.js — 머리 주석:

바꾸기 전:
```js
// (메모리 예상 실패 원문), tabs/library/rows.js(다운로드 줄 — 원래 이름·빌드·실패 원문).
```
바꾼 뒤:
```js
// (메모리 예상 실패 원문), tabs/library/rows.js(다운로드 줄 — 원래 이름·빌드·실패 원문), tabs/sql/lines.js(데이터 탭 카드 결과 줄 — 서버 사유 원문).
```


- [ ] **Step 7: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5d_task2.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "{0} 폴더를 엽니다",
    "ctx": "",
    "en": "Opens the folder {0}"
  },
  {
    "ko": "가장 최근: {0} · {1}개 보관 중",
    "ctx": "",
    "en": "Latest: {0} · {1} kept"
  },
  {
    "ko": "관리 패널과 연결이 끊겼습니다 — 잠시 뒤 다시 해 보세요",
    "ctx": "",
    "en": "Lost the connection to the control panel - please try again in a moment"
  },
  {
    "ko": "관리 패널을 켤 때 하루 한 번, 그리고 아래 '초기화' 카드로 지우기 직전에 데이터를 서버 폴더의 data/backups에 복사해 두고 최근 것부터 보관 개수만큼 남깁니다. 백업 파일에도 대화가 그대로 들어 있습니다.",
    "ctx": "",
    "en": "Once a day when the control panel opens, and right before you delete something with the 'Reset' card below, your data is copied to data/backups in the server folder, keeping the newest copies up to the number set here. Backup files contain your conversations too."
  },
  {
    "ko": "대화를 내보내는 중…",
    "ctx": "",
    "en": "Exporting the conversation..."
  },
  {
    "ko": "대화를 내보내지 못했습니다 — 잠시 뒤 다시 해 보세요",
    "ctx": "",
    "en": "Couldn't export the conversation - please try again in a moment"
  },
  {
    "ko": "대화를 메모장이나 다른 프로그램에서 바로 열리는 파일로 내려받습니다. 백업 파일과 달리 대화만 들어갑니다(기억·설정은 빠집니다).",
    "ctx": "",
    "en": "Downloads your conversations as a file that opens directly in Notepad or other programs. Unlike a backup file, it holds only the conversations (no memories or settings)."
  },
  {
    "ko": "백업 폴더를 열지 못했습니다 — 잠시 뒤 다시 해 보세요",
    "ctx": "",
    "en": "Couldn't open the backup folder - please try again in a moment"
  },
  {
    "ko": "아직 자동 백업이 없습니다",
    "ctx": "",
    "en": "No automatic backups yet"
  },
  {
    "ko": "오늘 {0}",
    "ctx": "",
    "en": "today {0}"
  },
  {
    "ko": "자동 백업 설정을 다시 읽지 못했습니다 — 다른 탭에 갔다가 돌아오면 다시 읽습니다",
    "ctx": "",
    "en": "Couldn't reload the automatic backup settings - they are read again when you come back to this tab"
  },
  {
    "ko": "자동 백업 설정을 읽지 못했습니다 — 다른 탭에 갔다가 돌아오면 다시 읽습니다",
    "ctx": "",
    "en": "Couldn't read the automatic backup settings - they are read again when you come back to this tab"
  },
  {
    "ko": "자동 백업 설정을 저장하지 못했습니다 — 잠시 뒤 다시 해 보세요",
    "ctx": "",
    "en": "Couldn't save the automatic backup settings - please try again in a moment"
  },
  {
    "ko": "자동 백업을 껐습니다 — '초기화' 카드로 지우기 전에도 백업하지 않습니다",
    "ctx": "",
    "en": "Turned off automatic backup - no backup is made before deleting with the 'Reset' card either"
  },
  {
    "ko": "폴더 열기",
    "ctx": "",
    "en": "Open folder"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 8: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `166 passed`(웹 계약 157·문구 게이트 9)

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_routes_maintenance.py tests/manager/test_chat_export.py -q -p no:cacheprovider`
Expected: PASS(서버는 그대로 — 자동 백업·대화 내보내기 API 계약)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): Node 문법 검사 — `tabs/sql/lines.js`·`tabs/sql/auto_backup.js`·`tabs/sql/chat_export.js`·`busy.js`·`details.js`.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/sql/lines.js OpenMascotAI_Server/Ui/web/js/tabs/sql/auto_backup.js OpenMascotAI_Server/Ui/web/js/tabs/sql/chat_export.js OpenMascotAI_Server/Ui/web/js/busy.js OpenMascotAI_Server/Ui/web/js/details.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 데이터 탭 카드 결과 줄 공용(lines.js), '자동 백업' — '바로 저장' 표시·가장 최근과 보관 개수·[폴더 열기]·저장 중에도 포커스·늦은 응답, '대화 내보내기' — 결과 줄·바쁨 표시·대화 드롭다운은 사용자 데이터

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 3: 데이터 탭 — '백업' 카드와 되돌리기 게이트, 빨간 '초기화' 카드, 고급 '데이터 파일'·'개발자 도구 — 데이터 표 직접 편집'

지금 데이터 탭 맨 위 카드는 '데이터베이스 (SQLite) · 백업/복원' — "DB 파일 경로" 칸·[DB 내보내기(백업)]·빨간 [DB 가져오기(복원)]·"상태 : OK (파일 열기 성공)"·"…가져오기는 메인 서버를 중지한 뒤에만 되고, 기존 DB는 data/ 안에 …"·작업 로그 창이고, 맨 아래 'DB 브라우저' 도구줄에는 [새로고침] 옆에 빨간 [대화 로그 초기화]·[서버 설정 초기화]가 있다(5c 끝 수집기 기준 데이터 탭 금지어 14건). 되돌리기는 서버가 켜져 있어도 눌리고(서버가 거절할 때까지 기다린다), 되돌리는 동안에도 초기화·표 편집이 눌린다(3b 후속 메모).

바꾼 뒤(스펙 §4-7·§5-3, 공통 설계 §4-1·§6-2 — 위에서부터):
- '백업' 카드 — [지금 백업 파일 만들기](강조 — 예전 [DB 내보내기(백업)])·[백업에서 되돌리기](예전 빨간 [DB 가져오기(복원)] — 확인 창과 되돌리기 전 따로 저장이 있어 보통 버튼, 스펙 시안대로) + 안내 두 줄 "백업 파일에는 대화·기억·설정이 모두 들어 있습니다(외부 서비스 API 키와 접속 코드는 빼고). 되돌리기는 서버를 멈춘 뒤 할 수 있고, 지금 데이터는 먼저 따로 저장됩니다."(API 키·접속 코드는 `data/secrets.json`이라 백업 파일에 없다 — 이 계획의 결정). 결과 줄과 '▸ 자세히'(서버의 쉬운 사유 — 3b가 만든 `error`, 원문 `tech`).
- 되돌리기 게이트 — 서버가 켜져 있거나 켜지는 중이면(`service_state.serverBusy` — 홈 주 버튼·캐릭터 탭 [컨셉 만들기]와 같은 판정, 서버 `run_while_idle`의 '떠 있는 프로세스가 없을 때'와 같은 뜻) [백업에서 되돌리기]는 aria-disabled(새 `busy.js` `setBlocked` — 흐리게·'안 됨' 커서, 포커스가 남는다)와 까닭 줄 설명(`aria-describedby` — 막혔을 때만), 까닭 줄 "서버가 켜져 있으면 되돌릴 수 없습니다 — 먼저 서버를 멈추세요" 옆에 [서버 잠시 멈추기](홈 [중지]와 같은 `POST /api/server/stop` — 캐릭터 탭 5c와 같은 이름·동작). 막힌 버튼을 누르면 결과 줄에 할 일 "먼저 [서버 잠시 멈추기]를 누르세요 — 서버가 멈추면 되돌릴 수 있습니다"(파일 고르기 창은 열지 않는다). 서버가 `code: "server_running"`으로 거절하면(Task 1 — 램프가 못 본 프로세스) 깨끗이 멈춘 상태 프레임(`cleanStop`)이나 [서버 잠시 멈추기]가 끝날 때까지 막아 둔다. 멈추면 상태 프레임을 기다리지 않고 열고 포커스는 [백업에서 되돌리기]로, 되돌린 뒤에는 "홈에서 [시작]을 누르면 서버가 다시 켜집니다"를 덧붙인다.
- 되돌리는 동안 — [백업에서 되돌리기]는 바쁨 표시, '초기화' 두 버튼은 잠그고(`disabled` — 포커스는 바쁜 버튼에 있다), 개발자 도구의 셀 편집·행 삭제는 "데이터를 되돌리는 중에는 고칠 수 없습니다 — 끝난 뒤 다시 해 보세요". 데이터 작업(백업·되돌리기·지우기·처음으로)은 한 번에 하나.
- '자동 백업'·'대화 내보내기' — Task 2의 카드(켜짐 여부를 받아 '초기화' 카드 안내에 쓴다).
- '초기화' 카드(빨강 — 기억 탭의 `.danger-card`, [새로고침] 같은 버튼과 떨어진 카드) — 두 줄 안내 "대화 기록을 지우면 대화에서 뽑아낸 기억도 함께 지워집니다(직접 적은 기억은 남습니다). 서버 설정을 처음으로 되돌려도 대화와 기억은 남습니다." + [대화 기록 모두 지우기](예전 [대화 로그 초기화])·[서버 설정 처음으로](예전 [서버 설정 초기화]) + "지우기 전에 자동으로 백업합니다."(자동 백업이 꺼져 있으면 노란 글 "자동 백업이 꺼져 있어 지우기 전에 백업하지 않습니다 — 필요하면 먼저 위 [지금 백업 파일 만들기]를 누르세요.", 아직 모르면 비움 — 지우기 전 백업은 자동 백업이 켜져 있을 때만 만든다, `Core/db/auto_backup.before_destructive`). 확인 창은 두 번 그대로(브라우저 기본 창), 글은 무엇이 지워지고 남는지 — "대화 기록과 대화 목록을 모두 지우고, 대화에서 뽑아낸 기억도 함께 지웁니다. 직접 적은 기억은 남습니다." / "서버 설정을 처음 값으로 되돌립니다 — 고른 대화 모델·목소리 설정·캐릭터 이름과 컨셉도 처음으로 돌아갑니다. 대화 기록·기억·외부 서비스 API 키는 남습니다." + 지우기 전 백업 줄. 대화 기록을 지우면 지금처럼 데이터 표와 기억 탭을 다시 읽고(`oma:db-changed`) 자동 백업 카드도 다시 읽는다(지우기 전 백업이 하나 늘었다). 서버 설정 처음으로는 지금처럼 페이지를 새로 읽는다.
- 고급 '데이터 파일'(`data-level="advanced"`) — 위치(경로 칸)와 "열 수 있습니다"/"데이터 파일을 열지 못했습니다 — 백업 파일이 있으면 위 [백업에서 되돌리기]로 되돌리세요"(서버 사유는 '▸ 자세히'). 탭을 열 때 다시 읽고, 늦게 온 응답은 버리고, 같은 상태는 다시 쓰지 않는다.
- 고급 '개발자 도구 — 데이터 표 직접 편집'(`tabs/sql/browser.js`, `data-level="advanced"` — 예전 'DB 브라우저') — 맨 위 노란 경고 "잘못 고치면 서버가 켜지지 않을 수 있습니다. 먼저 백업하세요.", 표·열 이름은 그대로(개발자 도구 — 공통 설계 §4-1), 초기화 두 버튼은 뺐다, 결과는 이 카드의 결과 줄(예전 탭 로그 창·사이드바 알림 대신), [선택 행 삭제]는 바쁨 표시, 꺼지는 버튼([다음]·지운 뒤의 [선택 행 삭제])에 포커스가 있었으면 테이블 드롭다운으로. 셀 편집 저장 방식(Enter 즉시 저장)은 그대로(스펙 §5-3).
- 새로 읽는 결과(서버 설정 처음으로·되돌리기·설정 칸 저장)는 main.js가 새로 읽은 뒤 사이드바 알림으로 읽고, 이 탭은 같은 글을 그 카드의 결과 줄에 로그 없이 다시 둔 뒤(줄은 init이 만들며 채우므로 바뀜으로 읽히지 않는다 — 한 번만 읽힌다) 포커스를 그 카드 제목으로 옮긴다(body에 머물지 않게). 그 밖의 결과는 결과 줄에만(사이드바 알림 없음).

`sql.js`·`browser.js`는 거의 모든 함수가 바뀌어 통째로 다시 쓴다(API·`oma:db-changed`·새로 읽기·표 그리기 규칙은 그대로).

**Files:**
- Modify (통째로): `OpenMascotAI_Server/Ui/web/js/tabs/sql.js`
- Modify (통째로): `OpenMascotAI_Server/Ui/web/js/tabs/sql/browser.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/busy.js` (머리 주석, 끝에 `setBlocked`·`isBlocked`)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (버튼 반응 규칙에 `.is-blocked`, `.is-blocked` 모양)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py`(Edit 도구, 위에서 아래 순서). 바뀐 화면에 맞추는 기존 테스트 — `_LOG_WRAPPER_MODULES`(데이터 탭은 이제 log 래퍼 대신 카드 결과 줄 — `tabs/sql.js`·`tabs/sql/browser.js`를 뺀다), `test_w3_db_auto_backup_controls_use_the_number_field_rules`(데이터 탭이 자동 백업·대화 내보내기 카드에 `report`를 넘기지 않는다), 두 버튼 반응 규칙 검사(`.is-blocked`도 뺀다 — `test_error_colour_has_aa_text_contrast_on_the_panel_surfaces`의 정규식, `test_busy_buttons_share_one_helper_and_keep_focus`). 파일 끝에 새 계약 둘 `test_data_tab_cards_follow_the_spec`·`test_data_tab_restore_waits_for_a_stopped_server`를 덧붙인다.

test_web_ui_static.py — `_LOG_WRAPPER_MODULES`:

바꾸기 전:
```python
                        "tabs/library.js", "tabs/update.js", "tabs/sql.js", "tabs/sql/browser.js")   # 기억 탭은 카드 안 결과 줄(5c)
```
바꾼 뒤:
```python
                        "tabs/library.js", "tabs/update.js")   # 기억 탭(5c)·데이터 탭(5d)은 카드 안 결과 줄(tabs/sql/lines.js)
```

test_web_ui_static.py — `test_w3_db_auto_backup_controls_use_the_number_field_rules`:

바꾸기 전:
```python
    assert "autoBackup.cardHtml()" in sql and "autoBackup.init({ report })" in sql
    assert "chatExport.cardHtml()" in sql and "chatExport.init({ report })" in sql
```
바꾼 뒤:
```python
    assert "autoBackup.cardHtml()" in sql and "autoBackup.init({ onSettings:" in sql     # 결과는 카드 결과 줄(5d) — 켜짐 여부만 받는다
    assert "chatExport.cardHtml()" in sql and "chatExport.init();" in sql
```

test_web_ui_static.py — `test_error_colour_has_aa_text_contrast_on_the_panel_surfaces`:

바꾸기 전:
```python
    hover = re.search(r"button\.danger:hover:not\(:disabled(?:, \.is-busy)?\)\s*\{\s*background:\s*(#[0-9a-fA-F]{6})", css).group(1)
```
바꾼 뒤:
```python
    hover = re.search(r"button\.danger:hover:not\(:disabled(?:, \.is-busy)?(?:, \.is-blocked)?\)\s*\{\s*background:\s*(#[0-9a-fA-F]{6})",
                      css).group(1)
```

test_web_ui_static.py — `test_busy_buttons_share_one_helper_and_keep_focus`:

바꾸기 전:
```python
        assert f"{sel}:not(:disabled, .is-busy) {{" in rules, f"{sel}: 바쁜 버튼은 올리고 눌러도 반응하지 않는다"
```
바꾼 뒤:
```python
        assert f"{sel}:not(:disabled, .is-busy, .is-blocked) {{" in rules, f"{sel}: 바쁜·막힌 버튼은 올리고 눌러도 반응하지 않는다"
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_data_tab_cards_follow_the_spec():
    """데이터 탭(스펙 2026-10-13 control-panel-ui §4-7) — 위에서부터 '백업'([지금 백업 파일 만들기]·[백업에서 되돌리기]·안내 두 줄), '자동 백업',
    '대화 내보내기', 따로 떨어진 빨간 '초기화'([대화 기록 모두 지우기]·[서버 설정 처음으로] — 데이터 표 도구줄에서 옮겼다, 지우기 전 백업 안내),
    고급 '데이터 파일'·'개발자 도구 — 데이터 표 직접 편집'(경고 한 줄). 결과는 카드 결과 줄(tabs/sql/lines.js)이고 사이드바 알림은 쓰지 않는다 —
    새로 읽은 뒤의 결과만 main.js가 사이드바 알림으로 알리고, 이 탭은 같은 글을 그 카드 결과 줄에 로그 없이 다시 둔다."""
    sql = _read("tabs/sql.js")
    tpl = _template(sql, 'document.getElementById("tab-sql").innerHTML')
    order = [tpl.index(n) for n in ('<div class="card" id="sql-backup-card">', "autoBackup.cardHtml()", "chatExport.cardHtml()",
                                    '<div class="card danger-card" id="sql-reset-card">',
                                    '<div class="card" id="sql-file-card" data-level="advanced">', "browser.browserCardHtml()")]
    assert order == sorted(order), "카드 순서: 백업 → 자동 백업 → 대화 내보내기 → 초기화(빨강) → 고급 데이터 파일 → 고급 개발자 도구"
    assert tpl.count("<div") == tpl.count("</div>"), "템플릿의 div 열기·닫기 수가 같다"
    backup = tpl[tpl.index('id="sql-backup-card"'):tpl.index("autoBackup.cardHtml()")]
    for needle in ('<button id="sql-export" class="accent">${t("지금 백업 파일 만들기")}</button>',
                   '<button id="sql-import">${t("백업에서 되돌리기")}</button>', '<div class="row" id="sql-import-gate" hidden>',
                   '<span id="sql-import-reason" class="muted">${t(GATE_TEXT)}</span>', '${t("서버 잠시 멈추기")}', 'lineHtml("sql-backup")',
                   "대화·기억·설정이 모두 들어 있습니다", "되돌리기는 서버를 멈춘 뒤 할 수 있고, 지금 데이터는 먼저 따로 저장됩니다."):
        assert needle in backup, f"'백업' 카드: {needle} 누락"
    reset = tpl[tpl.index('id="sql-reset-card"'):tpl.index('id="sql-file-card"')]
    for needle in ('<button id="sql-clear-logs" class="danger">${t("대화 기록 모두 지우기")}</button>',
                   '<button id="sql-reset-settings" class="danger">${t("서버 설정 처음으로")}</button>', 'id="sql-reset-backup"',
                   'lineHtml("sql-reset")'):
        assert needle in reset, f"'초기화' 카드: {needle} 누락"
    note = _fn_body(sql, "function backupNote(")
    assert 't("지우기 전에 자동으로 백업합니다.")' in note and "[지금 백업 파일 만들기]" in note, "자동 백업이 꺼져 있으면 먼저 백업하라고"
    assert "backupLine()" in _fn_body(sql, "async function onClearLogs()") and "backupLine()" in _fn_body(sql, "async function onResetSettings()")
    init = _fn_body(sql, "export function init(")
    assert "autoBackup.init({ onSettings: (s) => { autoBackupOn = Boolean(s.enabled); renderBackupNote(); } });" in init
    assert 'say(line, String(back.notice)' in init and "{ log: false }" in init, \
        "새로 읽은 뒤의 결과는 그 카드 결과 줄에 로그 없이(사이드바 알림은 main.js)"
    assert "setTimeout(() => focusCardOf(line), 0);" in init and 'title.setAttribute("tabindex", "-1");' in _fn_body(sql, "function focusCardOf("), \
        "새로 읽은 뒤 포커스는 그 카드 제목으로(body에 머물지 않게)"
    assert 'sqlLine: line,' in _fn_body(sql, "function reloadWithNotice(")
    browser = _read("tabs/sql/browser.js")
    card = _fn_body(browser, "export function browserCardHtml(")
    for needle in ('<div class="card" id="sql-dev-card" data-level="advanced">', 't("개발자 도구 — 데이터 표 직접 편집")',
                   '<div class="card-note card-warn">${t("잘못 고치면 서버가 켜지지 않을 수 있습니다. 먼저 백업하세요.")}</div>',
                   '<select id="sqlb-table" data-user-text></select>', "lineHtml(LINE)"):
        assert needle in card, f"개발자 도구 카드: {needle} 누락"
    assert "sql-clear-logs" not in browser and "sql-reset-settings" not in browser, "초기화 두 버튼은 '초기화' 카드로 옮겼다"
    assert 'reloadPage({ tab: "sql", sqlTable: currentTable, notice: saved, sqlLine: LINE });' in _fn_body(browser, "async function saveCell(")
    for rel in ("tabs/sql.js", "tabs/sql/browser.js"):
        src = _read(rel)
        assert "notify(" not in src and "notice.js" not in src and "function log(" not in src and "tabLog(" not in src, \
            f"{rel}: 결과는 카드 결과 줄(사이드바 알림·탭 로그 창 없음)"


def test_data_tab_restore_waits_for_a_stopped_server():
    """[백업에서 되돌리기](스펙 2026-10-13 control-panel-ui §4-7, 3b 후속) — 서버가 켜져 있거나 켜지는 중이면 막는다: 판정은 홈·캐릭터 탭과 같은
    service_state.serverBusy(서버 run_while_idle의 '떠 있는 프로세스가 없을 때'와 같은 뜻), 버튼은 aria-disabled(busy.js setBlocked — 포커스가
    남는다)·까닭 줄 설명(막혔을 때만)·[서버 잠시 멈추기](POST /api/server/stop — 숨으면 포커스는 [백업에서 되돌리기]로). 서버가 code
    server_running으로 거절한 막힘은 깨끗이 멈춘 프레임이나 [서버 잠시 멈추기]가 끝날 때까지 둔다. 되돌리는 동안은 '초기화' 두 버튼과 데이터
    표 편집을 막는다. 데이터 작업은 한 번에 하나다."""
    sql = _read("tabs/sql.js")
    assert 'import { cleanStop, serverBusy } from "../service_state.js";' in sql
    assert 'import { isBlocked, isBusy, setBlocked, setBusy } from "../busy.js";' in sql
    status = _fn_body(sql, "function applyStatus(")
    assert "serverOn = serverBusy(payload);" in status and "if (cleanStop(payload)) refused = false;" in status
    gate = _fn_body(sql, "function refreshGate(")
    for needle in ("const blocked = (serverOn || refused) && !restoring;", "setBlocked(importBtn, blocked);",
                   'importBtn.setAttribute("aria-describedby", "sql-import-reason");', 'importBtn.removeAttribute("aria-describedby");',
                   "gate.hidden = !blocked;", "if (stopFocused && gate.hidden) importBtn.focus();"):
        assert needle in gate, f"refreshGate: {needle} 누락"
    init = _fn_body(sql, "export function init(")
    assert "if (isBlocked(importBtn)) {" in init and 'say("sql-backup", t(GATE_CLICK), "log-warning", [], { log: false });' in init, \
        "막힌 버튼을 누르면 할 일(서버 잠시 멈추기)을 말한다 — 까닭 줄과 같은 글을 되풀이하지 않는다"
    assert "browser.init({ locked: () => restoring });" in init and 'on("status", applyStatus);' in init
    imp = _fn_body(sql, "async function onImportFile(ev)")
    assert imp.index("window.confirm(") < imp.index("restoring = true;") < imp.index('fetch("/api/db/import"')
    assert "lockResets(true);" in imp and "lockResets(false);" in imp and 'out.code === "server_running"' in imp
    assert imp.index("setBusy(importBtn, false);") < imp.index("refreshGate();"), "바쁨을 푼 뒤 막힘(aria-disabled)을 다시 단다"
    stop = _fn_body(sql, "async function onStopServer(")
    assert 'api.post("/api/server/stop")' in stop and "refused = false;" in stop and "if (isBusy(stopBtn)) return;" in stop
    for fn in ("async function onClearLogs()", "async function onResetSettings()", "async function onExport()"):
        assert "if (busy || isBusy(button)) return;" in _fn_body(sql, fn), f"{fn}: 데이터 작업은 한 번에 하나"
    browser = _read("tabs/sql/browser.js")
    for fn in ("function beginEdit(", "async function onDeleteRow("):
        assert "if (locked()) {" in _fn_body(browser, fn), f"browser.js {fn}: 되돌리는 동안은 고치지 않는다"
    controls = _fn_body(browser, "function updateControls(")
    assert controls.index("const focused = document.activeElement;") < controls.index(".disabled ="), "꺼지기 전에 포커스를 기억한다"
    assert 'document.getElementById("sqlb-table").focus();' in controls
    busy = _read("busy.js")
    blocked = _fn_body(busy, "export function setBlocked(")
    for needle in ('btn.classList.toggle("is-blocked", Boolean(on));', 'if (on) btn.setAttribute("aria-disabled", "true");',
                   'else if (!btn.classList.contains("is-busy")) btn.removeAttribute("aria-disabled");'):
        assert needle in blocked, f"setBlocked: {needle} 누락"
    assert 'return Boolean(btn) && btn.classList.contains("is-blocked");' in _fn_body(busy, "export function isBlocked(")
    css = re.sub(r"/\*.*?\*/", "", _read_css("style.css"), flags=re.S)
    assert ".is-blocked { opacity: .45; cursor: not-allowed; }" in css
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -k "w3_db_auto_backup_controls or busy_buttons_share_one_helper or data_tab_cards_follow or data_tab_restore_waits" -q -p no:cacheprovider`
Expected: FAIL — `4 failed, 155 deselected`(옛 `sql.js`가 `report`를 넘긴다, 반응 규칙에 `.is-blocked`가 없다, 새 카드 id·게이트·`setBlocked`가 없다)

- [ ] **Step 3: `busy.js` — 지금은 누를 수 없는 버튼(`setBlocked`·`isBlocked`)**

머리 주석(Task 2가 고친 '부르는 곳' 줄 뒤)과 파일 끝 덧붙이기(Edit 도구). `setBusy`는 그대로다(바쁨을 풀면 aria-disabled를 늘 거두므로, 막힌 버튼은 바쁨을 푼 뒤 `setBlocked`를 다시 부른다 — `sql.js` `refreshGate`).

busy.js — 머리 주석:

바꾸기 전:
```js
// [삭제])·tabs/memory.js(기억 탭의 누른 버튼)도, 5d부터 tabs/sql/auto_backup.js([폴더 열기])·tabs/sql/chat_export.js([대화 내보내기])도 부른다.
```
바꾼 뒤:
```js
// [삭제])·tabs/memory.js(기억 탭의 누른 버튼)도, 5d부터 tabs/sql/auto_backup.js([폴더 열기])·tabs/sql/chat_export.js([대화 내보내기])·
// tabs/sql.js(데이터 탭 누른 버튼)·tabs/sql/browser.js([선택 행 삭제])도 부른다.
// 지금은 누를 수 없는 버튼(setBlocked·isBlocked — 탭별 기본 화면 5d): 일하는 중이 아니라 조건이 맞지 않는 것(서버가 켜져 있을 때의 데이터 탭
// [백업에서 되돌리기])도 같은 aria-disabled에 .is-blocked(흐리게·'안 됨' 커서)를 단다 — 포커스가 남고, 까닭은 부르는 쪽이 보이는 글로 두고
// aria-describedby로 잇는다. 부르는 곳: tabs/sql.js.
```

busy.js 끝에 덧붙인다:

```js

/** 버튼을 지금은 누를 수 없음으로 두거나(on) 푼다 — aria-disabled="true"와 .is-blocked. 풀 때 바쁨(.is-busy) 중이면 aria-disabled는 남긴다
 *  (setBusy(btn, false)는 aria-disabled를 늘 거두므로 바쁨을 푼 뒤에 다시 부른다). disabled는 건드리지 않는다. btn이 없으면 아무것도 안 한다. */
export function setBlocked(btn, on) {
  if (!btn) return;
  btn.classList.toggle("is-blocked", Boolean(on));
  if (on) btn.setAttribute("aria-disabled", "true");
  else if (!btn.classList.contains("is-busy")) btn.removeAttribute("aria-disabled");
}

/** 버튼이 지금은 누를 수 없음인가(.is-blocked) — 누름을 받아 까닭을 알릴 때 본다. btn이 없으면 false. */
export function isBlocked(btn) {
  return Boolean(btn) && btn.classList.contains("is-blocked");
}
```


- [ ] **Step 4: 스타일 — `.is-blocked`와 버튼 반응 규칙**

`OpenMascotAI_Server/Ui/web/css/style.css`(Edit 도구, 위에서 아래 순서 — 공통 컴포넌트 구역의 버튼 규칙):

style.css — 버튼 반응 규칙(`button:hover`·`button:active`):

바꾸기 전:
```css
/* 올리고 누를 때의 반응 — 꺼진 버튼과 바쁜 버튼(.is-busy)은 뺀다(:not(…, …)의 무게는 가장 무거운 하나라 예전 :not(:disabled)와 같다) */
button:hover:not(:disabled, .is-busy) { background: var(--panel-hi); border-color: #3a4150; }
button:active:not(:disabled, .is-busy) { background: #1b1e25; }
```
바꾼 뒤:
```css
/* 올리고 누를 때의 반응 — 꺼진 버튼·바쁜 버튼(.is-busy)·지금은 누를 수 없는 버튼(.is-blocked)은 뺀다(:not(…, …)의 무게는 가장 무거운
   하나라 예전 :not(:disabled)와 같다) */
button:hover:not(:disabled, .is-busy, .is-blocked) { background: var(--panel-hi); border-color: #3a4150; }
button:active:not(:disabled, .is-busy, .is-blocked) { background: #1b1e25; }
```

style.css — `.is-busy` 뒤에 새 `.is-blocked`:

바꾸기 전:
```css
.is-busy { opacity: .45; cursor: progress; }
```
바꾼 뒤:
```css
.is-busy { opacity: .45; cursor: progress; }
/* 지금은 누를 수 없는 버튼(js/busy.js setBlocked — 서버가 켜져 있을 때의 데이터 탭 [백업에서 되돌리기]): 바쁜 버튼처럼 aria-disabled라 포커스가
   남고 화면 낭독기가 까닭 줄(aria-describedby)을 함께 읽는다. 모양은 흐리게, 커서는 '안 됨'(올리고 눌러도 위 반응 규칙이 뺀다) */
.is-blocked { opacity: .45; cursor: not-allowed; }
```

style.css — `button.accent:hover`:

바꾸기 전:
```css
button.accent:hover:not(:disabled, .is-busy) { background: #6a9dff; border-color: #6a9dff; }
```
바꾼 뒤:
```css
button.accent:hover:not(:disabled, .is-busy, .is-blocked) { background: #6a9dff; border-color: #6a9dff; }
```

style.css — `button.danger:hover`:

바꾸기 전:
```css
button.danger:hover:not(:disabled, .is-busy) { background: #ee7a76; border-color: #ee7a76; }
```
바꾼 뒤:
```css
button.danger:hover:not(:disabled, .is-busy, .is-blocked) { background: #ee7a76; border-color: #ee7a76; }
```


- [ ] **Step 5: `tabs/sql.js` 통째로 다시 쓰기**

먼저 기준 파일인지 본다(저장소 루트): `git diff --quiet f61c6193 -- OpenMascotAI_Server/Ui/web/js/tabs/sql.js` — 출력 없이 종료 코드 0이어야 한다. 0이 아니면 쓰지 말고 멈춰서 보고한다. 그다음 아래 내용으로 Write 도구로 통째로 쓴다:

sql.js — 통째로(Write 도구):

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/sql.js
// 데이터 탭(사이드바 data-tab="sql", 스펙 2026-10-13 control-panel-ui §4-7) — 위에서부터:
//   · '백업' 카드 — [지금 백업 파일 만들기](GET /api/db/export — fetch로 받아 상태를 본 뒤에만 blob으로 저장, 실패는 200 + JSON {ok:false,
//     error, tech}로도 온다)·[백업에서 되돌리기](숨긴 file input → 확인 창 → multipart POST /api/db/import) + 안내 두 줄. 되돌리기는 서버가
//     켜져 있거나 켜지는 중이면 막는다 — 판정은 홈·캐릭터 탭과 같은 service_state.serverBusy(서버 run_while_idle의 '떠 있는 프로세스가 없을
//     때'와 같은 뜻): 버튼은 aria-disabled(busy.js setBlocked — 포커스가 남고, 화면 낭독기가 까닭 줄을 함께 읽는다 — aria-describedby는
//     막혔을 때만 단다) + 까닭 한 줄 + [서버 잠시 멈추기](홈 [중지]와 같은 POST /api/server/stop). 램프가 아직 못 본 프로세스는 서버가
//     code "server_running"으로 거절한다 — 그 거절은 깨끗이 멈춘 상태 프레임(service_state.cleanStop)이나 [서버 잠시 멈추기]가 끝날
//     때까지 막아 둔다(tabs/character.js와 같은 규칙).
//   · '자동 백업'(sql/auto_backup.js — 바로 저장)·'대화 내보내기'(sql/chat_export.js) 카드
//   · '초기화' 카드(빨강, 따로 떨어진 카드 — 공통 설계 §6-2, 예전 데이터 표 도구줄의 두 버튼) — [대화 기록 모두 지우기](POST
//     /api/db/clear-logs — 대화 기록·대화 목록과 대화에서 뽑아낸 기억, 직접 적은 기억은 남는다)·[서버 설정 처음으로](POST
//     /api/db/reset-settings — 대화·기억·API 키는 남는다), 확인 창 두 번(아직 브라우저 기본 창 — 패널 안 창은 다음 단계, 스펙 §5-1).
//     "지우기 전에 자동으로 백업합니다"는 자동 백업이 켜져 있을 때만 그렇게 말하고, 꺼져 있으면 먼저 백업하라고 한다(auto_backup.js가 알린다).
//   · 고급(data-level="advanced"): '데이터 파일'(위치·열 수 있는지 — GET /api/db/status, 탭을 열 때 다시 읽는다), '개발자 도구 — 데이터 표
//     직접 편집'(sql/browser.js — 경고 한 줄)
//   · 결과는 카드마다 결과 줄(sql/lines.js — role="status", 서버 사유 원문은 '▸ 자세히', 같은 줄을 System 로그에도). 사이드바 알림은 쓰지
//     않는다. 단, 페이지를 새로 읽는 결과(서버 설정 처음으로·되돌리기·데이터 표 설정 칸 저장)는 main.js가 새로 읽은 뒤 사이드바 알림으로
//     알리고, 이 탭은 같은 글을 그 카드의 결과 줄에 로그 없이 다시 둔다 — 줄은 init이 만들면서 채우므로 바뀜으로 읽히지 않는다(한 번만 읽힌다).
//   · 설정 처음으로·되돌리기가 성공하면 페이지를 새로 읽어 모든 탭 폼을 저장된 설정으로 다시 채운다(reload.js, 보고서 D6) — 옛 폼 그대로
//     [설정 적용]을 누르면 그 전 설정이 다시 저장되고, 되돌린 뒤 데이터 표·기억 탭의 옛 행 번호로 편집하면 새 데이터의 같은 번호 행이
//     바뀐다(N2). 미적용 변경이 있으면 확인 창에 "함께 사라진다"를 덧붙인다.
//   · 대화 기록 지우기는 설정과 무관하므로 새로 읽지 않고 데이터 표와 기억 탭만 다시 읽는다(window 이벤트 oma:db-changed, N2).
//   · 데이터 작업(백업·되돌리기·지우기·처음으로)은 한 번에 하나(busy). 누른 버튼은 바쁨 표시(busy.js setBusy — 포커스가 남는다). 되돌리는
//     동안은 '초기화' 두 버튼과 데이터 표 편집도 막는다(restoring — 되돌린 데이터와 섞이지 않게).
//   · 렌더는 전부 textContent — 서버 문자열을 HTML로 해석하지 않는다.
// EN: Data tab — a "Backup" card (create a backup file now / restore from a backup; restore is blocked with a reason and a
//     "Pause the server" button while the server is on or starting, using the shared service_state.serverBusy rule), the
//     "Automatic backup" and "Export conversation" cards, a separate red "Reset" card (delete all chat history / reset server
//     settings, double-confirmed, auto-backed-up first when automatic backup is on) and advanced cards for the data file and the
//     developer table editor. Results stay in each card's status line with raw reasons in a "Details" fold; a restore locks the
//     resets and table edits. main.js calls init(state) only.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { isBlocked, isBusy, setBlocked, setBusy } from "../busy.js";
import * as dirty from "../dirty.js";
import { filenameFrom, saveBlob } from "../download.js";
import { reloadPage, reloadState } from "../reload.js";
import { cleanStop, serverBusy } from "../service_state.js";
import { on } from "../ws.js";
import * as autoBackup from "./sql/auto_backup.js";
import * as browser from "./sql/browser.js";
import * as chatExport from "./sql/chat_export.js";
import { failure, lineHtml, say } from "./sql/lines.js";
import { t, tMsg } from "../i18n.js";

// 원문 키 — 모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다(쓰는 곳에서 t())
const GATE_TEXT = "서버가 켜져 있으면 되돌릴 수 없습니다 — 먼저 서버를 멈추세요"; // loc-key
const GATE_CLICK = "먼저 [서버 잠시 멈추기]를 누르세요 — 서버가 멈추면 되돌릴 수 있습니다"; // loc-key
const EXPORT_FAILED = "백업 파일을 만들지 못했습니다 — 잠시 뒤 다시 해 보세요"; // loc-key
const IMPORT_FAILED = "되돌리지 못했습니다 — 잠시 뒤 다시 해 보세요"; // loc-key
const CLEAR_FAILED = "대화 기록을 지우지 못했습니다 — 잠시 뒤 다시 시도하세요"; // loc-key
const RESET_FAILED = "서버 설정을 처음으로 되돌리지 못했습니다 — 잠시 뒤 다시 시도하세요"; // loc-key

let serverOn = false;        // 마지막 상태 프레임이 서버가 켜져 있거나 켜지는 중이라 한다(service_state.serverBusy) — 되돌리기 게이트
let refused = false;         // 서버가 code server_running으로 거절했다 — 깨끗이 멈춘 프레임(cleanStop)이나 [서버 잠시 멈추기]가 끝날 때까지 막는다
let busy = false;            // 데이터 작업(백업·되돌리기·지우기·처음으로)이 도는 중 — 한 번에 하나
let restoring = false;       // 되돌리는 중 — '초기화' 두 버튼과 데이터 표 편집을 막는다
let pausedHere = false;      // 이 화면의 [서버 잠시 멈추기]로 서버를 멈췄다 — 되돌린 뒤 홈에서 다시 켜라고 덧붙인다
let autoBackupOn = null;     // 자동 백업이 켜져 있나(auto_backup.js가 알린다 — 모르면 null) — '초기화' 카드의 지우기 전 백업 안내
let statusSeq = 0;           // GET /api/db/status 요청 번호 — 늦게 온 앞 응답이 새 결과를 덮지 않게
let statusSig = null;        // 마지막으로 그린 '데이터 파일' 상태 — 같으면 다시 쓰지 않는다(화면 낭독기·로그가 같은 줄을 되풀이하지 않게)

/** 미적용 변경이 있으면 확인 창에 덧붙일 한 줄(끝에 줄바꿈 포함), 없으면 "" — 새로 읽기가 그 변경을 버린다. */
function dirtyLossNote() {
  return dirty.isDirty() ? t("적용하지 않은 설정 변경도 사라집니다.") + "\n" : "";
}

/** '초기화' 카드·확인 창의 지우기 전 백업 한 줄 — 자동 백업이 꺼져 있으면 먼저 백업하라고 한다. 아직 모르면 "". */
function backupNote() {
  if (autoBackupOn === null) return "";
  return autoBackupOn ? t("지우기 전에 자동으로 백업합니다.")
    : t("자동 백업이 꺼져 있어 지우기 전에 백업하지 않습니다 — 필요하면 먼저 위 [지금 백업 파일 만들기]를 누르세요.");
}

/** 확인 창 줄 — 지우기 전 백업 안내가 있으면 끝에 줄바꿈을 붙여, 없으면 "". */
function backupLine() {
  const note = backupNote();
  return note ? note + "\n" : "";
}

/** 성공 뒤 페이지를 새로 읽는다 — 데이터 탭·지금 보던 표로 돌아와 결과를 그 카드(line)의 결과 줄에 다시 두고, 사이드바 알림은 main.js가
 *  띄운다. tech는 '▸ 자세히'에 둘 원문(빈 줄은 뺀다). */
function reloadWithNotice(notice, css = "log-success", line = "sql-reset", tech = []) {
  reloadPage({ tab: "sql", notice, noticeCss: css, sqlTable: browser.currentTableName(), sqlLine: line,
               sqlTech: tech.filter((x) => typeof x === "string" && x.trim()) });
}

// ── DOM 조립 ─────────────────────────────────────────────────────────────────
/** 탭 DOM(백업·자동 백업·대화 내보내기·초기화 + 고급 데이터 파일·개발자 도구)을 조립하고 배선한 뒤 상태를 읽는다. main.js가 부팅 때 한 번 부른다. */
export function init(state) {
  document.getElementById("tab-sql").innerHTML = `
    <div class="card" id="sql-backup-card">
      <h3>${t("백업")}</h3>
      <div class="row">
        <button id="sql-export" class="accent">${t("지금 백업 파일 만들기")}</button>
        <button id="sql-import">${t("백업에서 되돌리기")}</button>
        <input type="file" id="sql-import-file" accept=".db" hidden>
      </div>
      <div class="row" id="sql-import-gate" hidden>
        <span id="sql-import-reason" class="muted">${t(GATE_TEXT)}</span>
        <button id="sql-stop-server">${t("서버 잠시 멈추기")}</button>
      </div>
      ${lineHtml("sql-backup")}
      <div class="card-note">${t("백업 파일에는 대화·기억·설정이 모두 들어 있습니다(외부 서비스 API 키와 접속 코드는 빼고). 되돌리기는 서버를 멈춘 뒤 할 수 있고, 지금 데이터는 먼저 따로 저장됩니다.")}</div>
    </div>

    ${autoBackup.cardHtml()}
    ${chatExport.cardHtml()}

    <div class="card danger-card" id="sql-reset-card">
      <h3>${t("초기화")}</h3>
      <div class="row"><span class="muted">${t("대화 기록을 지우면 대화에서 뽑아낸 기억도 함께 지워집니다(직접 적은 기억은 남습니다). 서버 설정을 처음으로 되돌려도 대화와 기억은 남습니다.")}</span></div>
      <div class="row">
        <button id="sql-clear-logs" class="danger">${t("대화 기록 모두 지우기")}</button>
        <button id="sql-reset-settings" class="danger">${t("서버 설정 처음으로")}</button>
      </div>
      <div class="row"><span id="sql-reset-backup" class="muted"></span></div>
      ${lineHtml("sql-reset")}
    </div>

    <div class="card" id="sql-file-card" data-level="advanced">
      <h3>${t("데이터 파일")}</h3>
      <div class="row"><div class="field grow"><label for="sql-db-path">${t("위치")}</label>
        <input type="text" id="sql-db-path" class="grow" readonly placeholder="${t("서버에서 경로를 불러오는 중...")}"></div></div>
      ${lineHtml("sql-db")}
    </div>
    ${browser.browserCardHtml()}`;

  const importBtn = document.getElementById("sql-import");
  document.getElementById("sql-export").addEventListener("click", onExport);
  // 되돌리기 버튼은 숨긴 file input을 여는 트리거 — 실제 처리는 change에서. 막혀 있으면 까닭을 결과 줄로 알린다(포커스는 그대로)
  importBtn.addEventListener("click", () => {
    if (busy || isBusy(importBtn)) return;
    if (isBlocked(importBtn)) {
      say("sql-backup", t(GATE_CLICK), "log-warning", [], { log: false });
      return;
    }
    document.getElementById("sql-import-file").click();
  });
  document.getElementById("sql-import-file").addEventListener("change", onImportFile);
  document.getElementById("sql-stop-server").addEventListener("click", onStopServer);
  document.getElementById("sql-clear-logs").addEventListener("click", onClearLogs);
  document.getElementById("sql-reset-settings").addEventListener("click", onResetSettings);
  autoBackup.init({ onSettings: (s) => { autoBackupOn = Boolean(s.enabled); renderBackupNote(); } });
  chatExport.init();                            // 대화 내보내기 — 형식·기간을 골라 파일로
  browser.init({ locked: () => restoring });    // 개발자 도구 카드 배선 + 첫 조회 — 되돌리는 동안은 고치지 않는다

  on("status", applyStatus);
  applyStatus(state && state.status);          // 첫 WS 프레임 전에도 맞도록 /api/state 스냅샷으로 먼저 세운다
  // 탭을 열 때 '데이터 파일' 상태를 다시 읽는다(자동 백업 카드는 auto_backup.js가 스스로 다시 읽는다)
  window.addEventListener("oma:tab-shown", (e) => {
    if (e.detail && e.detail.tab === "sql") refreshStatus();
  });

  // 설정 처음으로·되돌리기·설정 칸 저장 뒤 새로 읽은 페이지 — 그 결과를 그 카드의 결과 줄에 다시 둔다(사이드바 알림은 main.js가 띄우고,
  // System 로그에는 다시 남기지 않는다 — 서버 재생분보다 앞 맨 위에 끼던 W1 문제)
  const back = reloadState();
  if (back && back.tab === "sql" && back.notice) {
    const line = String(back.sqlLine || "sql-reset");
    say(line, String(back.notice), back.noticeCss || "log-success", Array.isArray(back.sqlTech) ? back.sqlTech : [], { log: false });
    setTimeout(() => focusCardOf(line), 0);       // main.js가 이 탭을 연 뒤에(부팅의 나머지가 끝난 다음) — 포커스가 body에 머물지 않게
  }
  refreshStatus();
}

/** 결과 줄이 든 카드의 제목에 포커스(tabindex="-1") — 새로 읽은 뒤(그 결과는 사이드바 알림이 읽는다) 키보드 사용자가 body에서 시작하지
 *  않게. 보이지 않는 카드(고급 카드인데 '고급 설정 보기'가 꺼짐)면 그대로 둔다. */
function focusCardOf(line) {
  const status = document.getElementById(`${line}-status`);
  const card = status ? status.closest(".card") : null;
  const title = card ? card.querySelector("h3") : null;
  if (!title || !title.checkVisibility()) return;
  title.setAttribute("tabindex", "-1");
  title.focus();
}

// ── 되돌리기 게이트 ───────────────────────────────────────────────────────────
/** ws "status"(또는 /api/state.status) — 서버가 켜져 있는지는 홈·캐릭터 탭과 같은 공용 판정(service_state.serverBusy). 서버가 거절한
 *  막힘(refused)은 깨끗이 멈춘 프레임(cleanStop)이 와야 풀린다. 서버가 다시 켜지면 '이 화면에서 멈춤' 표시를 거둔다. */
function applyStatus(payload) {
  if (!payload) return;
  serverOn = serverBusy(payload);
  if (cleanStop(payload)) refused = false;
  if (serverOn) pausedHere = false;
  refreshGate();
}

/** [백업에서 되돌리기]·까닭 줄·[서버 잠시 멈추기]를 지금 상태로 맞춘다. 막혔으면 버튼은 aria-disabled(setBlocked — 포커스가 남는다)와 까닭
 *  줄 설명(aria-describedby — 막혔을 때만), 풀리면 그 둘을 거둔다. 숨는 [서버 잠시 멈추기]에 포커스가 있었으면 [백업에서 되돌리기]로 옮긴다. */
function refreshGate() {
  const importBtn = document.getElementById("sql-import");
  const stopBtn = document.getElementById("sql-stop-server");
  const gate = document.getElementById("sql-import-gate");
  if (!importBtn || !stopBtn || !gate) return;
  const blocked = (serverOn || refused) && !restoring;
  const stopFocused = document.activeElement === stopBtn;
  setBlocked(importBtn, blocked);
  if (blocked) importBtn.setAttribute("aria-describedby", "sql-import-reason");
  else importBtn.removeAttribute("aria-describedby");
  gate.hidden = !blocked;
  if (stopFocused && gate.hidden) importBtn.focus();
}

/** [서버 잠시 멈추기] — 홈 [중지]와 같은 요청(서버가 다 멈출 때까지 기다린다). 멈추면 상태 프레임을 기다리지 않고 [백업에서 되돌리기]를 연다
 *  (포커스도 그리로). 바쁜 동안의 누름은 무시한다. */
async function onStopServer() {
  const stopBtn = document.getElementById("sql-stop-server");
  if (isBusy(stopBtn)) return;
  setBusy(stopBtn, true);
  say("sql-backup", t("서버를 멈추는 중…"));
  try {
    await api.post("/api/server/stop");
    pausedHere = true;
    serverOn = false;
    refused = false;
    setBusy(stopBtn, false);
    refreshGate();
    say("sql-backup", t("서버를 멈췄습니다 — 이제 [백업에서 되돌리기]를 누를 수 있습니다. 되돌린 뒤 홈에서 [시작]을 누르세요"), "log-success");
  } catch (err) {
    const [, tech] = failure(err, "");
    say("sql-backup", t("서버를 멈추지 못했습니다 — 홈에서 [중지]를 눌러 보세요"), "log-error", tech);
  } finally {
    setBusy(stopBtn, false);
  }
}

// ── '데이터 파일'(고급) ─────────────────────────────────────────────────────────
/** GET /api/db/status — 데이터 파일 위치와 열 수 있는지. 늦게 온 앞 응답은 버리고, 같은 상태는 다시 쓰지 않는다. 사유 원문은 '▸ 자세히'. */
async function refreshStatus() {
  const seq = ++statusSeq;
  let text;
  let css;
  let tech = [];
  try {
    const out = await api.get("/api/db/status");
    if (seq !== statusSeq) return;
    const path = document.getElementById("sql-db-path");
    if (path && path.value !== (out.path || "")) path.value = out.path || "";
    if (out.ok) {
      text = t("열 수 있습니다");
      css = "log-success";
    } else {
      text = t("데이터 파일을 열지 못했습니다 — 백업 파일이 있으면 위 [백업에서 되돌리기]로 되돌리세요");
      css = "log-error";
      tech = [out.error ? tMsg(out, "error") : ""];
    }
  } catch (err) {
    if (seq !== statusSeq) return;
    [, tech] = failure(err, "");
    text = t("데이터 파일 상태를 읽지 못했습니다 — 다른 탭에 갔다가 돌아오면 다시 읽습니다");
    css = "log-error";
  }
  const sig = JSON.stringify([text, css, tech]);
  if (sig === statusSig) return;
  statusSig = sig;
  say("sql-db", text, css, tech, { log: css !== "log-success" });
}

// ── 백업 파일 만들기 ──────────────────────────────────────────────────────────
// 파일 이름(Content-Disposition)·blob 저장은 download.js 공용(대화 내보내기·진단 묶음과 같다). 이 엔드포인트는 실패를
// 200 + JSON {ok:false, error, tech}로도 주므로 Content-Type으로 한 번 더 가른다.
/** [지금 백업 파일 만들기] — GET /api/db/export를 blob으로 받아 a[download]로 저장한다. JSON 응답이면 서버의 쉬운 사유를 결과 줄에. */
async function onExport() {
  const button = document.getElementById("sql-export");
  if (busy || isBusy(button)) return;
  busy = true;
  setBusy(button, true);
  say("sql-backup", t("백업 파일을 만드는 중…"));
  try {
    const r = await fetch("/api/db/export");
    const type = r.headers.get("Content-Type") || "";
    if (!r.ok || type.includes("application/json")) {
      const out = await r.json().catch(() => null);
      say("sql-backup", out && out.error ? tMsg(out, "error") : t(EXPORT_FAILED), "log-error",
          [out ? tMsg(out, "tech") : "", r.ok ? "" : `HTTP ${r.status}`]);
      return;
    }
    const blob = await r.blob();
    const filename = filenameFrom(r.headers.get("Content-Disposition")) || "lucia-backup.db";
    saveBlob(blob, filename);
    say("sql-backup", t("백업 파일을 내려받았습니다: {0}", filename), "log-success");
  } catch (err) {
    const [plain, tech] = failure(err, t(EXPORT_FAILED));
    say("sql-backup", plain, "log-error", tech);
  } finally {
    busy = false;
    setBusy(button, false);
  }
}

// ── 백업에서 되돌리기 ─────────────────────────────────────────────────────────
/** 되돌리는 동안 '초기화' 두 버튼을 잠근다(되돌린 데이터와 섞이지 않게). 포커스는 바쁨 표시가 붙은 [백업에서 되돌리기]에 있다. */
function lockResets(on) {
  for (const id of ["sql-clear-logs", "sql-reset-settings"]) {
    const btn = document.getElementById(id);
    if (btn) btn.disabled = on;
  }
}

/** 숨긴 file input의 change — 확인 창 뒤 multipart POST /api/db/import로 데이터를 바꾼다. 성공하면 페이지를 새로 읽는다(D6·N2). 서버가
 *  code server_running으로 거절하면 게이트를 닫고(refused) 까닭을 알린다. */
async function onImportFile(ev) {
  const file = ev.target.files && ev.target.files[0];
  ev.target.value = "";                           // 같은 파일 재선택도 change가 나게
  if (!file) return;
  const importBtn = document.getElementById("sql-import");
  if (busy || isBlocked(importBtn)) return;       // 파일을 고르는 사이 서버가 켜졌다 — 까닭 줄이 보인다
  if (!window.confirm(t("고른 백업 파일로 지금 데이터(대화·기억·설정)를 바꿉니다.") + "\n"
                      + t("지금 데이터는 바꾸기 전에 서버 폴더의 data 안에 따로 저장합니다.") + "\n"
                      + t("고른 파일: {0}", file.name) + "\n" + dirtyLossNote() + t("계속할까요?"))) return;
  busy = true;
  restoring = true;
  setBusy(importBtn, true);
  lockResets(true);
  say("sql-backup", t("되돌리는 중…"));
  try {
    const fd = new FormData();
    fd.append("file", file);
    // api.post는 JSON 전용이라 multipart는 fetch를 직접 쓴다
    const r = await fetch("/api/db/import", { method: "POST", body: fd });
    if (!r.ok) {
      say("sql-backup", t(IMPORT_FAILED), "log-error", [`HTTP ${r.status}`]);
      return;
    }
    const out = await r.json();
    if (out && out.ok) {
      // 되돌린 데이터 기준으로 폼·데이터 표·기억 탭을 전부 다시 읽는다 — 옛 행 번호로 편집하지 않게(보고서 D6·N2)
      const message = t("백업에서 되돌렸습니다.")
                      + (out.backup ? " " + t("되돌리기 전 데이터는 data/{0}에 따로 저장했습니다.", out.backup) : "")
                      + (out.warning ? " " + tMsg(out, "warning") : "")
                      + (pausedHere ? " " + t("홈에서 [시작]을 누르면 서버가 다시 켜집니다.") : "");
      reloadWithNotice(message, out.warning ? "log-warning" : "log-success", "sql-backup", [tMsg(out, "tech")]);
      return;
    }
    if (out && out.code === "server_running") {
      refused = true;          // 램프가 아직 못 본 프로세스 — 깨끗이 멈춘 프레임이나 [서버 잠시 멈추기]가 끝날 때까지 둔다
      say("sql-backup", t(GATE_CLICK), "log-warning", [], { log: false });
      return;
    }
    say("sql-backup", out && out.error ? tMsg(out, "error") : t(IMPORT_FAILED), "log-error", [out ? tMsg(out, "tech") : ""]);
  } catch (err) {
    const [plain, tech] = failure(err, t(IMPORT_FAILED));
    say("sql-backup", plain, "log-error", tech);
  } finally {
    busy = false;
    restoring = false;
    lockResets(false);
    setBusy(importBtn, false);
    refreshGate();                                  // 바쁨을 풀면 aria-disabled도 빠진다 — 막혀 있으면 다시 단다
  }
}

// ── 초기화 ───────────────────────────────────────────────────────────────────
/** '초기화' 카드의 지우기 전 백업 줄 — 자동 백업 켜짐 여부가 정해질 때마다(auto_backup.js). 꺼져 있으면 노란 글로 먼저 백업하라고 한다. */
function renderBackupNote() {
  const el = document.getElementById("sql-reset-backup");
  if (!el) return;
  const text = backupNote();
  if (el.textContent !== text) el.textContent = text;
  el.className = autoBackupOn === false ? "log-warning" : "muted";
}

/** [대화 기록 모두 지우기] — 확인 창 두 번 뒤 POST /api/db/clear-logs. 데이터 표·기억 탭을 다시 읽고(oma:db-changed) 자동 백업 카드도
 *  다시 읽는다(지우기 전 백업이 하나 늘었다). */
async function onClearLogs() {
  const button = document.getElementById("sql-clear-logs");
  if (busy || isBusy(button)) return;
  // 되돌릴 수 없는 삭제 — 브라우저 확인 창으로 두 번 묻는다(패널 안 창은 다음 단계)
  if (!window.confirm(t("대화 기록과 대화 목록을 모두 지우고, 대화에서 뽑아낸 기억도 함께 지웁니다. 직접 적은 기억은 남습니다.") + "\n"
                      + backupLine() + t("계속할까요?"))) return;
  if (!window.confirm(t("정말 지웁니다. 되돌릴 수 없습니다.") + "\n" + t("마지막 확인입니다."))) return;
  busy = true;
  setBusy(button, true);
  say("sql-reset", t("대화 기록을 지우는 중…"));
  try {
    const out = await api.post("/api/db/clear-logs");
    if (out && out.ok) {
      say("sql-reset", t("대화 기록을 모두 지웠습니다"), "log-success");
      // 지운 행이 표·기억 탭에 남아 있으면 그 번호로 편집·삭제하게 된다(보고서 N2) — 둘 다 다시 읽는다
      await browser.refreshTables();
      window.dispatchEvent(new CustomEvent("oma:db-changed"));
      autoBackup.refresh();
    } else {
      say("sql-reset", out && out.error ? tMsg(out, "error") : t(CLEAR_FAILED), "log-error", [out ? tMsg(out, "tech") : ""]);
    }
  } catch (err) {
    const [plain, tech] = failure(err, t(CLEAR_FAILED));
    say("sql-reset", plain, "log-error", tech);
  } finally {
    busy = false;
    setBusy(button, false);
  }
}

/** [서버 설정 처음으로] — 확인 창 두 번 뒤 POST /api/db/reset-settings(대화·기억은 남는다). 성공하면 페이지를 새로 읽는다(D6). */
async function onResetSettings() {
  const button = document.getElementById("sql-reset-settings");
  if (busy || isBusy(button)) return;
  if (!window.confirm(t("서버 설정을 처음 값으로 되돌립니다 — 고른 대화 모델·목소리 설정·캐릭터 이름과 컨셉도 처음으로 돌아갑니다. 대화 기록·기억·외부 서비스 API 키는 남습니다.") + "\n"
                      + backupLine() + dirtyLossNote() + t("계속할까요?"))) return;
  if (!window.confirm(t("정말 처음으로 되돌립니다. 되돌릴 수 없습니다.") + "\n" + t("마지막 확인입니다."))) return;
  busy = true;
  setBusy(button, true);
  say("sql-reset", t("서버 설정을 처음으로 되돌리는 중…"));
  try {
    const out = await api.post("/api/db/reset-settings");
    if (out && out.ok) {
      const message = t("서버 설정을 처음으로 되돌렸습니다.") + (out.restarted ? " " + t("서버를 다시 시작합니다.") : "");
      // 폼을 기본값으로 다시 채운다 — 옛 폼 그대로 적용하면 처음으로 되돌리기 전 설정이 되살아난다(보고서 D6)
      reloadWithNotice(message);
      return;
    }
    say("sql-reset", out && out.error ? tMsg(out, "error") : t(RESET_FAILED), "log-error", [out ? tMsg(out, "tech") : ""]);
  } catch (err) {
    const [plain, tech] = failure(err, t(RESET_FAILED));
    say("sql-reset", plain, "log-error", tech);
  } finally {
    busy = false;
    setBusy(button, false);
  }
}
```


- [ ] **Step 6: `tabs/sql/browser.js` 통째로 다시 쓰기**

먼저 `git diff --quiet f61c6193 -- OpenMascotAI_Server/Ui/web/js/tabs/sql/browser.js`가 출력 없이 0이어야 한다(아니면 멈춰서 보고). 그다음 Write 도구로:

browser.js — 통째로(Write 도구):

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/sql/browser.js
// 데이터 탭 — 고급 '개발자 도구 — 데이터 표 직접 편집' 카드(data-level="advanced" — 스펙 2026-10-13 control-panel-ui §4-7·§5-3, 공통 설계
// §4-1: 개발자 도구로 묶고 경고 한 줄 "잘못 고치면 서버가 켜지지 않을 수 있습니다. 먼저 백업하세요") (tabs/sql.js에서 분리, llm/gpu.js와 같은
// 하위 모듈 관례). 고급 화면이라 표·열 이름(logs·PK·NULL 등)은 그대로 둔다.
//   · 테이블 드롭다운(행 수 표시) + 새로고침 → 그리드 (페이지 50행)
//   · 셀 더블클릭 → textarea 인라인 편집 (Enter 저장 · Shift+Enter 줄바꿈 · Esc 취소) — 셀 편집 저장 방식은 그대로(스펙 §5-3)
//   · 행 클릭 선택 → [선택 행 삭제] (logs 외 테이블에선 비활성, confirm 1회). 대화 기록 전체·서버 설정을 지우는 두 버튼은 데이터 탭
//     '초기화' 카드로 옮겼다(공통 설계 §6-2 — [새로고침] 같은 버튼 옆에 두지 않는다)
//   · 키보드(보고서 U14) — 셀은 Tab으로 옮겨 다니고(tabindex), Enter = 편집(더블클릭과 같다), Space = 그 행 선택(클릭과 같다). 꺼지는
//     버튼(이전·다음·선택 행 삭제)에 포커스가 있었으면 테이블 드롭다운으로 옮긴다(body로 떨어지지 않게), 누른 [선택 행 삭제]는 바쁨 표시
//   · 렌더는 전부 textContent — 서버/DB 문자열을 HTML로 해석하지 않는다 (XSS 차단). 테이블 드롭다운은 사용자 데이터 표시(data-user-text)
//   · 결과는 이 카드의 결과 줄(lines.js — role="status", 사유 원문은 '▸ 자세히', System 로그에도). 사이드바 알림은 쓰지 않는다
//   · serverSettings 셀을 저장하면 페이지를 새로 읽어 모든 탭 폼을 새 값으로 다시 채운다(reload.js, 보고서 D6) —
//     옛 폼으로 [설정 적용]하면 방금 고친 칸이 덮인다. 미적용 폼 변경이 있으면 저장 전에 묻는다.
//     새로 읽은 뒤에도 같은 테이블로 돌아오고(reloadState().sqlTable) 결과는 이 카드의 결과 줄에 다시 보인다(sqlLine).
//   · 데이터 탭이 되돌리는 동안(opts.locked())은 셀 편집·행 삭제를 받지 않는다 — 되돌린 데이터와 섞이지 않게.
// EN: Advanced "Developer tools - edit data tables directly" card of the Data tab (with a warning) — table dropdown, paged grid
//     (50 rows), inline cell edit and logs-row delete over /api/db/browse/*. sql.js embeds browserCardHtml() and calls init();
//     refreshTables/currentTableName are exported for sql.js (reload after clearing the chat history, keep the table across a
//     page reload). Results go to the card's own status line; edits are refused while the Data tab restores a backup.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { isBusy, setBusy } from "../../busy.js";
import * as dirty from "../../dirty.js";
import { reloadPage, reloadState } from "../../reload.js";
import { failure, lineHtml, say } from "./lines.js";
import { t, tMsg } from "../../i18n.js";

// 셀을 고치면 관리 서버 설정이 바뀌는 테이블 — 저장 뒤 페이지를 새로 읽어 폼을 맞춘다(D6)
const SETTINGS_TABLE = "serverSettings";
const LINE = "sql-dev";     // 이 카드의 결과 줄(lines.js)
const LOCKED_TEXT = "데이터를 되돌리는 중에는 고칠 수 없습니다 — 끝난 뒤 다시 해 보세요"; // loc-key

const PAGE_SIZE = 50;

let currentTable = "";      // 드롭다운에서 선택된 테이블 이름
let columns = [];           // [{name, pk}] — /rows 응답의 컬럼 메타
let rows = [];              // 현재 페이지의 행 (원시 값 2차원 배열)
let total = 0;              // 테이블 전체 행 수
let offset = 0;             // 현재 페이지 시작 오프셋
let selectedPk = null;      // 선택 행의 PK 값 (없으면 null)
let editing = false;        // 편집 textarea 열림 여부 (동시 편집 방지)
let locked = () => false;   // 데이터 탭이 되돌리는 중인가 — init이 받는다

// ── 카드 마크업 (sql.js의 innerHTML 템플릿에 삽입된다) ───────────────────────
/** '개발자 도구 — 데이터 표 직접 편집' 카드 HTML(고급) — sql.js의 innerHTML 템플릿에 끼워 넣는다. */
export function browserCardHtml() {
  return `
    <div class="card" id="sql-dev-card" data-level="advanced">
      <h3>${t("개발자 도구 — 데이터 표 직접 편집")}</h3>
      <div class="card-note card-warn">${t("잘못 고치면 서버가 켜지지 않을 수 있습니다. 먼저 백업하세요.")}</div>
      <div class="row">
        <div class="field"><label for="sqlb-table">${t("테이블")}</label>
          <select id="sqlb-table" data-user-text></select></div>
        <button id="sqlb-refresh">${t("새로고침")}</button>
        <button id="sqlb-delete" class="danger" disabled>${t("선택 행 삭제")}</button>
        <span class="spacer"></span>
        <button id="sqlb-prev" disabled>${t("이전")}</button>
        <span id="sqlb-range" class="muted">0 / 0</span>
        <button id="sqlb-next" disabled>${t("다음")}</button>
      </div>
      <div class="row"><span class="muted">
        ${t("셀 더블클릭으로 편집 (Enter 저장 · Shift+Enter 줄바꿈 · Esc 취소).")}
        ${t("키보드: Tab으로 칸 이동 · Enter 편집 · Space 행 선택.")}
        ${t("행 삭제는 logs 테이블만 됩니다 — 대화 기록 전체와 서버 설정은 위 '초기화' 카드에서 지우세요.")}
      </span></div>
      <div class="row"><div id="sqlb-grid" class="sqlb-grid grow"></div></div>
      ${lineHtml(LINE)}
    </div>`;
}

// ── 초기화 (sql.js init 끝에서 호출) ─────────────────────────────────────────
/** 카드 버튼·페이지 이동·테이블 change를 배선하고 테이블 목록을 조회한다(sql.js init에서). opts.locked() — 데이터 탭이 되돌리는 중인가. */
export function init(opts = {}) {
  if (typeof opts.locked === "function") locked = opts.locked;
  document.getElementById("sqlb-refresh").addEventListener("click", refreshTables);
  document.getElementById("sqlb-delete").addEventListener("click", onDeleteRow);
  document.getElementById("sqlb-prev").addEventListener("click", () => {
    loadRows(Math.max(0, offset - PAGE_SIZE));
  });
  document.getElementById("sqlb-next").addEventListener("click", () => {
    if (offset + PAGE_SIZE < total) loadRows(offset + PAGE_SIZE);
  });
  document.getElementById("sqlb-table").addEventListener("change", (ev) => {
    currentTable = ev.target.value;
    loadRows(0);
  });
  // 새로 읽기 전에 보던 테이블로 돌아온다(설정 셀 편집·초기화·복원 뒤) — 목록에 없으면 refreshTables가 첫 항목으로
  const back = reloadState();
  if (back && typeof back.sqlTable === "string") currentTable = back.sqlTable;
  refreshTables();
}

/** 지금 드롭다운에서 고른 테이블 이름(없으면 "") — sql.js가 새로 읽기 뒤 같은 테이블로 돌아오게 넘긴다. */
export function currentTableName() {
  return currentTable;
}

// ── 테이블 목록 ──────────────────────────────────────────────────────────────
/** GET /api/db/browse/tables로 드롭다운을 다시 채우고 첫 페이지를 읽는다. sql.js가 대화 기록을 지운 뒤에도 부른다(N2). */
export async function refreshTables() {
  const select = document.getElementById("sqlb-table");
  try {
    const out = await api.get("/api/db/browse/tables");
    if (!out.ok) {
      say(LINE, t("테이블 목록 조회 실패"), "log-error", [out.error ? tMsg(out, "error") : ""]);
      return;
    }
    const names = out.tables.map((tb) => tb.name);
    select.textContent = "";                    // option 전부 제거
    for (const tb of out.tables) {
      const opt = document.createElement("option");
      opt.value = tb.name;
      opt.textContent = t("{0} ({1}행)", tb.name, tb.rows);
      select.appendChild(opt);
    }
    // 기존 선택 유지 — 사라진 테이블이면 첫 항목으로
    if (!names.includes(currentTable)) currentTable = names[0] || "";
    select.value = currentTable;
    await loadRows(0);
  } catch (err) {
    const [, tech] = failure(err, "");
    say(LINE, t("테이블 목록 조회 실패"), "log-error", tech);
  }
}

// ── 행 조회 (페이지 단위) ────────────────────────────────────────────────────
/** 현재 테이블의 한 페이지(50행)를 GET /api/db/browse/rows로 읽어 그린다. 빈 마지막 페이지면 한 페이지 뒤로. */
async function loadRows(newOffset) {
  if (!currentTable) {
    columns = []; rows = []; total = 0; offset = 0;
    renderGrid();
    return;
  }
  try {
    const out = await api.get(
      `/api/db/browse/rows?table=${encodeURIComponent(currentTable)}`
      + `&limit=${PAGE_SIZE}&offset=${newOffset}`);
    if (!out.ok) {
      say(LINE, t("행 조회 실패"), "log-error", [out.error ? tMsg(out, "error") : ""]);
      return;
    }
    // 삭제 등으로 마지막 페이지가 통째로 사라졌으면 한 페이지 뒤로 물러난다
    if (out.rows.length === 0 && newOffset > 0 && out.total > 0) {
      return loadRows(Math.max(0, newOffset - PAGE_SIZE));
    }
    columns = out.columns;
    rows = out.rows;
    total = out.total;
    offset = newOffset;
    selectedPk = null;                          // 페이지가 바뀌면 선택 해제
    renderGrid();
  } catch (err) {
    const [, tech] = failure(err, "");
    say(LINE, t("행 조회 실패"), "log-error", tech);
  }
}

// ── 그리드 렌더 (전부 textContent) ───────────────────────────────────────────
/** PK 컬럼의 인덱스(없으면 -1). */
function pkIndex() {
  return columns.findIndex((c) => c.pk > 0);
}

/** 셀 표시 문자열 — null·undefined는 "NULL". */
function display(value) {
  return value === null || value === undefined ? "NULL" : String(value);
}

/** td에 값을 textContent·title로 넣는다. */
function paintCell(td, value) {
  td.textContent = display(value);
  td.title = display(value);                    // 말줄임된 긴 값은 title로 전체 표시
}

/** 그리드 표를 전부 다시 그린다(편집 중이던 textarea는 취소 처리). */
function renderGrid() {
  // 그리드를 다시 그리면 열려 있던 textarea는 DOM과 함께 파괴된다 — cancel()이
  // 불릴 기회가 없으므로 여기서 editing을 반드시 리셋한다. 안 하면 편집 중
  // 페이지 이동/새로고침 한 번에 세션 내내 더블클릭 편집이 조용히 죽는다.
  if (editing) {
    editing = false;
    say(LINE, t("그리드를 다시 그려 진행 중이던 셀 편집을 취소했습니다."), "log-warning");
  }
  const grid = document.getElementById("sqlb-grid");
  grid.textContent = "";
  updateControls();
  if (!columns.length) {
    const empty = document.createElement("span");
    empty.className = "muted";
    empty.textContent = t("표시할 테이블이 없습니다.");
    grid.appendChild(empty);
    return;
  }

  const table = document.createElement("table");
  const thead = document.createElement("thead");
  const headRow = document.createElement("tr");
  for (const c of columns) {
    const th = document.createElement("th");
    th.textContent = c.pk > 0 ? `${c.name} (PK)` : c.name;
    headRow.appendChild(th);
  }
  thead.appendChild(headRow);
  table.appendChild(thead);

  const tbody = document.createElement("tbody");
  const pkIdx = pkIndex();
  rows.forEach((row, rowIdx) => {
    const tr = document.createElement("tr");
    tr.addEventListener("click", () => selectRow(tr, row, pkIdx));
    row.forEach((value, colIdx) => {
      const td = document.createElement("td");
      paintCell(td, value);
      td.tabIndex = 0;                                     // 키보드로 칸을 옮겨 다닌다(보고서 U14)
      td.addEventListener("dblclick", () => beginEdit(td, rowIdx, colIdx));
      td.addEventListener("keydown", (ev) => {
        if (ev.target !== td) return;                      // 편집 중인 textarea의 키는 그쪽 처리기가 받는다
        if (ev.key === "Enter") { ev.preventDefault(); beginEdit(td, rowIdx, colIdx); }
        else if (ev.key === " ") { ev.preventDefault(); selectRow(tr, row, pkIdx); }
      });
      tr.appendChild(td);
    });
    tbody.appendChild(tr);
  });
  table.appendChild(tbody);
  grid.appendChild(table);
}

/** 페이지 범위 표시와 이전/다음/삭제 버튼 활성을 현재 상태로 맞춘다. 꺼지는 버튼에 포커스가 있었으면 테이블 드롭다운으로 옮긴다
 *  (마지막 쪽에서 [다음]·지운 뒤의 [선택 행 삭제] — body로 떨어지지 않게). */
function updateControls() {
  const focused = document.activeElement;
  const start = total === 0 ? 0 : offset + 1;
  const end = offset + rows.length;
  document.getElementById("sqlb-range").textContent = `${start}~${end} / ${total}`;
  document.getElementById("sqlb-prev").disabled = offset <= 0;
  document.getElementById("sqlb-next").disabled = offset + PAGE_SIZE >= total;
  document.getElementById("sqlb-delete").disabled =
    !(currentTable === "logs" && selectedPk !== null);
  if (focused && focused.disabled && ["sqlb-prev", "sqlb-next", "sqlb-delete"].includes(focused.id)) {
    document.getElementById("sqlb-table").focus();
  }
}

// ── 행 선택 ──────────────────────────────────────────────────────────────────
/** 행 클릭 — 선택 강조를 옮기고 selectedPk를 기억한다(편집 중엔 무시). */
function selectRow(tr, row, pkIdx) {
  if (editing) return;                          // 편집 중엔 선택을 바꾸지 않는다
  const prev = tr.parentElement.querySelector(".selected");
  if (prev) prev.classList.remove("selected");
  tr.classList.add("selected");
  selectedPk = pkIdx >= 0 ? row[pkIdx] : null;
  updateControls();
}

// ── 셀 인라인 편집 ───────────────────────────────────────────────────────────
/** 셀 더블클릭 — textarea 인라인 편집을 연다(되돌리는 중·PK 없음·PK 컬럼·동시 편집은 거부). */
function beginEdit(td, rowIdx, colIdx) {
  if (locked()) {
    say(LINE, t(LOCKED_TEXT), "log-warning", [], { log: false });
    return;
  }
  if (editing) {
    // renderGrid가 editing을 리셋하므로 여기 걸리는 건 진짜 동시 편집 시도뿐
    say(LINE, t("다른 셀을 편집 중입니다 — 저장(Enter)하거나 취소(Esc)한 뒤 시도하세요."), "log-warning", [], { log: false });
    return;
  }
  const pkIdx = pkIndex();
  if (pkIdx < 0) {
    say(LINE, t("PK가 없는 테이블은 편집할 수 없습니다."), "log-warning", [], { log: false });
    return;
  }
  if (columns[colIdx].pk > 0) {
    say(LINE, t("PK 컬럼은 편집할 수 없습니다."), "log-warning", [], { log: false });
    return;
  }
  editing = true;
  const original = rows[rowIdx][colIdx];
  const ta = document.createElement("textarea");
  ta.value = original === null || original === undefined ? "" : String(original);
  ta.rows = 3;
  ta.setAttribute("aria-label", t("{0} 편집 — Enter 저장 · Esc 취소", `${currentTable}.${columns[colIdx].name}`));
  td.textContent = "";
  td.appendChild(ta);
  ta.focus();

  /** 편집 취소 — 원래 값으로 셀을 되돌리고 키보드 초점을 그 칸에 돌려준다. */
  const cancel = () => {
    editing = false;
    paintCell(td, original);
    td.focus();
  };
  ta.addEventListener("keydown", async (ev) => {
    if (ev.key === "Escape") { cancel(); return; }
    if (ev.key !== "Enter" || ev.shiftKey) return;   // Shift+Enter는 줄바꿈
    ev.preventDefault();
    if (locked()) {                                   // 편집을 연 뒤 되돌리기가 시작됐다 — 저장하지 않고 원래 값으로
      cancel();
      say(LINE, t(LOCKED_TEXT), "log-warning", [], { log: false });
      return;
    }
    // 설정 칸은 저장 뒤 페이지를 새로 읽는다 — 미적용 폼 변경이 있으면 사라지므로 먼저 묻는다(취소하면 편집 계속)
    if (currentTable === SETTINGS_TABLE && dirty.isDirty()
        && !window.confirm(t("이 칸을 저장하면 페이지를 새로 읽어 저장된 설정을 다시 불러옵니다.") + "\n"
                           + t("적용하지 않은 설정 변경도 사라집니다.") + "\n" + t("계속할까요?"))) {
      ta.focus();
      return;
    }
    ta.disabled = true;                              // 저장 중 재입력 방지
    await saveCell(td, rowIdx, colIdx, ta.value, cancel);
  });
}

/** POST /api/db/browse/update로 셀 값을 저장한다. 실패하면 cancel로 원복. */
async function saveCell(td, rowIdx, colIdx, value, cancel) {
  const name = `${currentTable}.${columns[colIdx].name}`;
  try {
    const out = await api.post("/api/db/browse/update", {
      table: currentTable,
      pk: rows[rowIdx][pkIndex()],
      column: columns[colIdx].name,
      value,
    });
    if (out && out.ok) {
      rows[rowIdx][colIdx] = value;
      editing = false;
      paintCell(td, value);
      td.focus();                                    // 키보드로 이어서 다른 칸을 고칠 수 있게
      const saved = t("저장됨: {0}", name) + (out.hint ? ` — ${tMsg(out, "hint")}` : "");
      if (currentTable === SETTINGS_TABLE) {
        // 관리 서버 설정이 바뀌었다 — 모든 탭 폼을 새 값으로 다시 채운다(옛 폼으로 적용하면 이 칸이 덮인다, D6)
        reloadPage({ tab: "sql", sqlTable: currentTable, notice: saved, sqlLine: LINE });
        return;
      }
      say(LINE, saved, "log-success");
    } else {
      cancel();                                      // 실패 시 원복
      say(LINE, t("{0} 저장 실패", name), "log-error", [(out && out.error) ? tMsg(out, "error") : ""]);
    }
  } catch (err) {
    cancel();
    const [, tech] = failure(err, "");
    say(LINE, t("{0} 저장 실패", name), "log-error", tech);
  }
}

// ── 선택 행 삭제 (logs 전용) ─────────────────────────────────────────────────
/** [선택 행 삭제] — logs 테이블만, confirm 뒤 POST /api/db/browse/delete-row. 누른 버튼은 바쁨 표시(포커스가 남는다). */
async function onDeleteRow() {
  const button = document.getElementById("sqlb-delete");
  if (selectedPk === null || currentTable !== "logs" || isBusy(button)) return;
  if (locked()) {
    say(LINE, t(LOCKED_TEXT), "log-warning", [], { log: false });
    return;
  }
  if (!window.confirm(t("logs 행(pk={0})을 삭제합니다.", selectedPk) + "\n" + t("계속할까요?"))) return;

  setBusy(button, true);                             // 요청 중 중복 클릭 방지
  try {
    const out = await api.post("/api/db/browse/delete-row",
                               { table: currentTable, pk: selectedPk });
    if (out && out.ok) {
      say(LINE, t("행 삭제 완료: logs pk={0}", selectedPk), "log-success");
      selectedPk = null;
      await refreshTables();                         // 드롭다운 행 수 + 그리드 갱신
    } else {
      say(LINE, t("행 삭제 실패"), "log-error", [(out && out.error) ? tMsg(out, "error") : ""]);
    }
  } catch (err) {
    const [, tech] = failure(err, "");
    say(LINE, t("행 삭제 실패"), "log-error", tech);
  } finally {
    setBusy(button, false);
    updateControls();                                // 선택 상태 기준으로 재계산
  }
}
```


- [ ] **Step 7: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5d_task3.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "{0} 저장 실패",
    "ctx": "",
    "en": "Couldn't save {0}"
  },
  {
    "ko": "개발자 도구 — 데이터 표 직접 편집",
    "ctx": "",
    "en": "Developer tools - edit data tables directly"
  },
  {
    "ko": "고른 백업 파일로 지금 데이터(대화·기억·설정)를 바꿉니다.",
    "ctx": "",
    "en": "Your current data (conversations, memories and settings) will be replaced with the chosen backup file."
  },
  {
    "ko": "고른 파일: {0}",
    "ctx": "",
    "en": "Chosen file: {0}"
  },
  {
    "ko": "대화 기록 모두 지우기",
    "ctx": "",
    "en": "Delete all chat history"
  },
  {
    "ko": "대화 기록과 대화 목록을 모두 지우고, 대화에서 뽑아낸 기억도 함께 지웁니다. 직접 적은 기억은 남습니다.",
    "ctx": "",
    "en": "This deletes all chat history and the conversation list, together with the memories taken from your chats. Memories you wrote stay."
  },
  {
    "ko": "대화 기록을 모두 지웠습니다",
    "ctx": "",
    "en": "Deleted all chat history"
  },
  {
    "ko": "대화 기록을 지우는 중…",
    "ctx": "",
    "en": "Deleting the chat history..."
  },
  {
    "ko": "대화 기록을 지우면 대화에서 뽑아낸 기억도 함께 지워집니다(직접 적은 기억은 남습니다). 서버 설정을 처음으로 되돌려도 대화와 기억은 남습니다.",
    "ctx": "",
    "en": "Deleting the chat history also deletes the memories taken from your chats (memories you wrote stay). Resetting the server settings keeps your conversations and memories."
  },
  {
    "ko": "데이터 파일",
    "ctx": "",
    "en": "Data file"
  },
  {
    "ko": "데이터 파일 상태를 읽지 못했습니다 — 다른 탭에 갔다가 돌아오면 다시 읽습니다",
    "ctx": "",
    "en": "Couldn't read the data file status - it is read again when you come back to this tab"
  },
  {
    "ko": "데이터 파일을 열지 못했습니다 — 백업 파일이 있으면 위 [백업에서 되돌리기]로 되돌리세요",
    "ctx": "",
    "en": "Couldn't open the data file - if you have a backup file, restore it with [Restore from backup] above"
  },
  {
    "ko": "데이터를 되돌리는 중에는 고칠 수 없습니다 — 끝난 뒤 다시 해 보세요",
    "ctx": "",
    "en": "Can't edit while the data is being restored - try again when it finishes"
  },
  {
    "ko": "되돌리기 전 데이터는 data/{0}에 따로 저장했습니다.",
    "ctx": "",
    "en": "The data from before the restore was saved separately as data/{0}."
  },
  {
    "ko": "되돌리는 중…",
    "ctx": "",
    "en": "Restoring..."
  },
  {
    "ko": "되돌리지 못했습니다 — 잠시 뒤 다시 해 보세요",
    "ctx": "",
    "en": "Couldn't restore - please try again in a moment"
  },
  {
    "ko": "먼저 [서버 잠시 멈추기]를 누르세요 — 서버가 멈추면 되돌릴 수 있습니다",
    "ctx": "",
    "en": "Press [Pause the server] first - you can restore once the server stops"
  },
  {
    "ko": "백업",
    "ctx": "",
    "en": "Backup"
  },
  {
    "ko": "백업 파일에는 대화·기억·설정이 모두 들어 있습니다(외부 서비스 API 키와 접속 코드는 빼고). 되돌리기는 서버를 멈춘 뒤 할 수 있고, 지금 데이터는 먼저 따로 저장됩니다.",
    "ctx": "",
    "en": "A backup file holds your conversations, memories and settings (except external service API keys and the access code). You can restore after stopping the server, and your current data is saved separately first."
  },
  {
    "ko": "백업 파일을 만드는 중…",
    "ctx": "",
    "en": "Creating the backup file..."
  },
  {
    "ko": "백업 파일을 만들지 못했습니다 — 잠시 뒤 다시 해 보세요",
    "ctx": "",
    "en": "Couldn't create the backup file - please try again in a moment"
  },
  {
    "ko": "백업에서 되돌렸습니다.",
    "ctx": "",
    "en": "Restored from the backup."
  },
  {
    "ko": "백업에서 되돌리기",
    "ctx": "",
    "en": "Restore from backup"
  },
  {
    "ko": "서버 설정 처음으로",
    "ctx": "",
    "en": "Reset server settings"
  },
  {
    "ko": "서버 설정을 처음 값으로 되돌립니다 — 고른 대화 모델·목소리 설정·캐릭터 이름과 컨셉도 처음으로 돌아갑니다. 대화 기록·기억·외부 서비스 API 키는 남습니다.",
    "ctx": "",
    "en": "This returns the server settings to their starting values - the chosen chat model, voice settings and the character name and concept go back too. Chat history, memories and external service API keys stay."
  },
  {
    "ko": "서버 설정을 처음으로 되돌렸습니다.",
    "ctx": "",
    "en": "Server settings were reset."
  },
  {
    "ko": "서버 설정을 처음으로 되돌리는 중…",
    "ctx": "",
    "en": "Resetting the server settings..."
  },
  {
    "ko": "서버가 켜져 있으면 되돌릴 수 없습니다 — 먼저 서버를 멈추세요",
    "ctx": "",
    "en": "Can't restore while the server is on - stop the server first"
  },
  {
    "ko": "서버를 다시 시작합니다.",
    "ctx": "",
    "en": "Restarting the server."
  },
  {
    "ko": "서버를 멈췄습니다 — 이제 [백업에서 되돌리기]를 누를 수 있습니다. 되돌린 뒤 홈에서 [시작]을 누르세요",
    "ctx": "",
    "en": "The server is stopped - you can press [Restore from backup] now. Afterwards, press [Start] on the Home tab"
  },
  {
    "ko": "열 수 있습니다",
    "ctx": "",
    "en": "Opens normally"
  },
  {
    "ko": "위치",
    "ctx": "",
    "en": "Location"
  },
  {
    "ko": "자동 백업이 꺼져 있어 지우기 전에 백업하지 않습니다 — 필요하면 먼저 위 [지금 백업 파일 만들기]를 누르세요.",
    "ctx": "",
    "en": "Automatic backup is off, so no backup is made before deleting - if you need one, press [Create a backup file now] above first."
  },
  {
    "ko": "잘못 고치면 서버가 켜지지 않을 수 있습니다. 먼저 백업하세요.",
    "ctx": "",
    "en": "A wrong edit can stop the server from starting. Make a backup first."
  },
  {
    "ko": "정말 지웁니다. 되돌릴 수 없습니다.",
    "ctx": "",
    "en": "This really deletes it. It can't be undone."
  },
  {
    "ko": "정말 처음으로 되돌립니다. 되돌릴 수 없습니다.",
    "ctx": "",
    "en": "This really resets the settings. It can't be undone."
  },
  {
    "ko": "지금 데이터는 바꾸기 전에 서버 폴더의 data 안에 따로 저장합니다.",
    "ctx": "",
    "en": "Before replacing it, your current data is saved separately inside the data folder of the server folder."
  },
  {
    "ko": "지금 백업 파일 만들기",
    "ctx": "",
    "en": "Create a backup file now"
  },
  {
    "ko": "지우기 전에 자동으로 백업합니다.",
    "ctx": "",
    "en": "A backup is made automatically before deleting."
  },
  {
    "ko": "테이블 목록 조회 실패",
    "ctx": "",
    "en": "Couldn't load the table list"
  },
  {
    "ko": "행 삭제 실패",
    "ctx": "",
    "en": "Couldn't delete the row"
  },
  {
    "ko": "행 삭제는 logs 테이블만 됩니다 — 대화 기록 전체와 서버 설정은 위 '초기화' 카드에서 지우세요.",
    "ctx": "",
    "en": "Only rows of the logs table can be deleted - delete all chat history or the server settings with the 'Reset' card above."
  },
  {
    "ko": "행 조회 실패",
    "ctx": "",
    "en": "Couldn't load the rows"
  },
  {
    "ko": "홈에서 [시작]을 누르면 서버가 다시 켜집니다.",
    "ctx": "",
    "en": "Press [Start] on the Home tab to turn the server back on."
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 8: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `168 passed`(웹 계약 159·문구 게이트 9)

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_db_service.py tests/manager/test_manager_app.py tests/manager/test_db_health.py -q -p no:cacheprovider`
Expected: PASS(서버는 Task 1 그대로 — 데이터 API 계약)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): Node 문법 검사 — `tabs/sql.js`·`tabs/sql/browser.js`·`busy.js`.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/sql.js OpenMascotAI_Server/Ui/web/js/tabs/sql/browser.js OpenMascotAI_Server/Ui/web/js/busy.js OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 데이터 탭 기본 화면 — '백업'([지금 백업 파일 만들기]·[백업에서 되돌리기] — 서버가 켜져 있으면 aria-disabled·까닭·[서버 잠시 멈추기]), 빨간 '초기화'([대화 기록 모두 지우기]·[서버 설정 처음으로] — 지우기 전 백업 안내), 고급 '데이터 파일'·'개발자 도구 — 데이터 표 직접 편집'(경고), 되돌리는 동안 잠금, 카드 결과 줄·새로 읽은 뒤 포커스

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 4: 업데이트 탭 — 서버의 쉬운 사유(`error_text`)와 '▸ 자세히', 진행 카드는 업데이트하는 동안만, 고급 마지막 적용 기록

지금 업데이트 탭은 '서버 업데이트' 카드(현재 버전·최신 버전 — 확인 실패면 웹 `ERROR_TEXT` 표의 "확인 실패 — GitHub에 연결하지 못했습니다 …"(서버 `failure_text`와 말이 다르고 'GitHub'·'System 로그'·'릴리스'가 든다 — 3b 후속 메모, 원문은 풍선 도움말)·[최신 버전 확인]·"변경 내용 보기 ↗"·안내 "GitHub Release에서 서버 zip을 내려받아 …"·[지금 업데이트]), 늘 보이는 진행 카드("진행률: 0% (- / -)"·"속도: -"·"상태: 대기"·[취소] — 5b 시안 메모 "진행 표시가 늘 0%로 보임"), '마지막 적용' 카드(원문 로그 한 줄·[로그 보기])다. 결과는 사이드바 알림·System 로그에 "[업데이트] …" 글로 가고, 확인 요청이 실패하면 "확인 실패 — 관리 서버에 요청하지 못했습니다".

바꾼 뒤(스펙 §4-8·§6-2, 공통 설계 §5-4·§6-3):
- '서버 업데이트' 카드 — 지금 버전 · 최신 버전(확인 결과 한 줄, `role="status"`): 확인 중 "확인 중…", 확인 실패면 서버가 싣는 쉬운 사유 `status.error_text`("아직 올라온 새 버전이 없습니다"·"인터넷에 연결하지 못했습니다 — 연결을 확인하세요"·…) + '▸ 자세히'(`status.error` 원문 — 예전 풍선 도움말), 새 버전이 있으면 "새 버전 v1.3.0이 있습니다", 없으면 "지금 버전이 최신입니다", 확인한 적이 없으면 "아직 확인하지 않았습니다 — [새 버전 확인]을 누르세요". 웹의 `ERROR_TEXT` 표는 지운다(코드마다 쉬운 사유는 서버 `failure_text` 한 곳 — 서버 테스트가 코드 목록과 대조한다). [새 버전 확인](예전 [최신 버전 확인])·[지금 업데이트]·'바뀐 점 보기 ↗'(예전 "변경 내용 보기 ↗", 풍선 도움말 "새 버전에서 바뀐 점을 브라우저로 엽니다"). 결과 줄(`role="status"`, '▸ 자세히'): [지금 업데이트] 시작 "업데이트를 시작했습니다 — 새 버전을 받은 뒤 서버를 멈추고 적용합니다. 다 되면 관리 패널이 다시 시작됩니다", 거절(409)은 서버의 쉬운 사유, 업데이트 실패(phase failed)는 "업데이트하지 못했습니다. (서버의 쉬운 사유)" + '▸ 자세히'(잡의 `tech`·`status.error`), [취소]로 멈추면 "업데이트를 취소했습니다". 다시 확인하는 동안(서버는 지난 실패를 아직 들고 있다)에는 지난 실패를 다시 알리지 않는다. 안내 한 줄은 스펙 그대로 "업데이트하는 동안 서버가 잠시 멈춥니다. 캐릭터 앱도 같은 버전으로 맞추세요. 대화 엔진 같은 부품의 새 버전은 다운로드 탭에서 받습니다."
- '업데이트하는 중' 카드 — 업데이트하는 동안(적용 단계 downloading·staged·applying 또는 받기 잡이 도는 중)에만 보인다: 진행 막대(크기를 모르면 다운로드 줄과 같은 흐르는 띠 — `.lib-bar`), 단계 한 줄(서버 `status_text`에서 "상태: "를 뗀 글 — 다운로드 탭 5b와 같은 규칙), "42% · 33.6 MB / 80.0 MB · 2.1 MB/s", [취소](서버가 취소를 보지 않는 준비 완료·적용 단계에서는 꺼짐 — 보고서 N3·D12 그대로).
- 고급 '마지막 적용 기록'(`data-level="advanced"`) — 결과 한 줄(원문 로그의 마지막 줄)과 [기록 보기](예전 [로그 보기], `aria-expanded`).
- 사이드바 알림은 쓰지 않는다(결과는 카드 안 두 줄 — 같은 글을 두 곳에서 읽지 않게), 기록은 System 로그(고급)에만. 두 줄은 글이 바뀔 때만 쓴다. 진행 줄(0.5초마다 바뀐다)은 알림 영역이 아니다.
- 포커스 — 누른 버튼은 바쁨 표시(`setBusy`), [새 버전 확인]은 확인하는 동안(다른 창이 확인해도) disabled가 아니라 바쁨. 업데이트가 시작돼 [지금 업데이트]·[새 버전 확인]이 꺼지거나, 끝나 진행 카드가 숨으면 포커스는 다음 쓸 수 있는 버튼([취소]·[새 버전 확인]·[지금 업데이트]) → 보이는 카드 제목으로(body로 떨어지지 않게). [새 버전 확인]의 늦게 온 응답은 요청 번호로 버린다.
- 정보 탭의 버전(Task 5의 `#about-version`)도 여기서 채운다(업데이트·정보는 한 묶음 — 스펙 §4-8, 버전은 이 모듈이 이미 갖고 있다).
- 사이드바 업데이트 배너(새 버전 표시)는 그대로.

`update.js`는 거의 모든 함수가 바뀌어 통째로 다시 쓴다(상태·진행 이벤트·확인 창 글·[취소] 잠금 규칙·배너·다시 연결 뒤 다시 읽기는 그대로). 서버는 주석만 고친다(`service.py`·`routes/update.py`가 지운 웹 표를 가리킨다).

**Files:**
- Modify (통째로): `OpenMascotAI_Server/Ui/web/js/tabs/update.js`
- Modify: `OpenMascotAI_Server/Core/manager/update/service.py`·`OpenMascotAI_Server/Core/manager/routes/update.py` (주석만)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`, `OpenMascotAI_Server/tests/manager/test_update_service.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_update_service.py`(Edit 도구 — 코드마다 쉬운 사유가 있다는 검사와 독스트링 둘):

test_update_service.py — `test_error_codes_are_one_list_shared_with_the_web`:

바꾸기 전:
```python
    """서버가 싣는 코드는 ERROR_CODES 한 곳에 있다 — 웹 update.js의 ERROR_TEXT가 이 목록과 같은지 정적 테스트가 대조한다."""
```
바꾼 뒤:
```python
    """서버가 싣는 코드는 ERROR_CODES 한 곳에 있고 코드마다 쉬운 사유(failure_text)가 있다 — 웹 업데이트 탭은 코드별 표 없이 그 사유
    (status.error_text)를 그대로 그린다(탭별 기본 화면 5d — 예전 웹 ERROR_TEXT 표는 지웠다)."""
```

test_update_service.py — `test_error_codes_are_one_list_shared_with_the_web`:

바꾸기 전:
```python
                                       "verify_failed", "unknown")
```
바꾼 뒤:
```python
                                       "verify_failed", "unknown")
    assert set(service_mod._FAILURE_TEXT) == set(service_mod.ERROR_CODES), "코드마다 쉬운 사유 한 문장"
```

test_update_service.py — `test_failed_check_carries_the_plain_failure_text`:

바꾸기 전:
```python
    """확인 실패 상태에는 오류 코드의 쉬운 사유(error_text + error_text_i18n)도 싣는다 — 웹이 자기 ERROR_TEXT 표 대신 서버의
    원문을 그리게 될 자리(스펙 2026-10-13 control-panel-ui §4-8). 확인이 성공하면 지운다."""
```
바꾼 뒤:
```python
    """확인 실패 상태에는 오류 코드의 쉬운 사유(error_text + error_text_i18n)도 싣는다 — 웹 업데이트 탭의 '최신 버전' 줄이 그리는
    글(스펙 2026-10-13 control-panel-ui §4-8 — 탭별 기본 화면 5d). 확인이 성공하면 지운다."""
```


`OpenMascotAI_Server/tests/manager/test_web_ui_static.py`(Edit 도구, 위에서 아래 순서). 바뀐 화면에 맞추는 기존 테스트 — `test_update_tab_confirms_and_speaks_plainly`(`ERROR_TEXT` 표 대신 서버 `error_text`·'▸ 자세히', 지난 실패를 다시 알리지 않음, [취소] 잠금은 `renderProgress`), `_LOG_WRAPPER_MODULES`(업데이트 탭도 카드 결과 줄 — `tabs/update.js`를 뺀다), `test_update_tab_links_release_notes_and_names_disk_and_permission`('바뀐 점 보기 ↗', 공간·권한 사유는 서버 `failure_text`). 파일 끝에 새 계약 `test_update_tab_basic_view_follows_the_spec`을 덧붙인다.

test_web_ui_static.py — `test_update_tab_confirms_and_speaks_plainly`:

바꾸기 전:
```python
    """U11·N3: [지금 업데이트]는 확인창부터, 오류는 코드별 사람 말(원문은 툴팁), 확인 요청 실패도 "확인 중…"에 머물지 않고,
    서버가 취소를 보지 않는 단계에서는 [취소]를 끈다."""
    from Core.manager.update.service import BUSY_PHASES, ERROR_CODES
    upd = _read("tabs/update.js")
    m = re.search(r"const ERROR_TEXT = \{([\s\S]*?)\n\};", upd)
    assert m and re.findall(r"\b([a-z_]+):", m.group(1)) == list(ERROR_CODES), "서버 ERROR_CODES와 같은 코드 목록"
    assert ".slice(0, 60)" not in upd, "예외 원문 자르기 대신 코드별 문구"
    # 다시 확인하는 동안은 지난 오류 대신 "확인 중…"(W1 검토 반영) — checking 판정이 오류 판정보다 먼저
    status_fn = _fn_body(upd, "function applyStatus(st)")
    assert status_fn.index('stage === "checking"') < status_fn.index("lastStatus.error")
    # 진행 중 phase 목록은 한 곳(서버 BUSY_PHASES와 같은 값)
    busy = re.search(r"const BUSY_PHASES = \[([^\]]*)\]", upd)
    assert busy and re.findall(r'"([a-z]+)"', busy.group(1)) == list(BUSY_PHASES)
    assert upd.count('"downloading"') == 1 and "BUSY_PHASES.includes(" in status_fn
```
바꾼 뒤:
```python
    """U11·N3 → 탭별 기본 화면 5d(스펙 2026-10-13 control-panel-ui §4-8): [지금 업데이트]는 확인 창부터, 실패 문구는 서버가 싣는 쉬운 사유
    (status.error_text — 코드마다 한 문장은 서버 failure_text 한 곳, 웹 ERROR_TEXT 표는 지웠다)이고 원문(status.error·잡의 tech)은 '▸ 자세히',
    확인 요청 자체가 실패해도 "확인 중…"에 머물지 않고, 서버가 취소를 보지 않는 단계에서는 [취소]를 끈다."""
    from Core.manager.update.service import _FAILURE_TEXT, BUSY_PHASES, ERROR_CODES
    upd = _read("tabs/update.js")
    assert "const ERROR_TEXT" not in upd and set(_FAILURE_TEXT) == set(ERROR_CODES), "코드별 쉬운 사유는 서버 한 곳(failure_text)"
    assert ".slice(0, 60)" not in upd, "예외 원문 자르기 대신 서버의 쉬운 사유"
    # 다시 확인하는 동안은 지난 오류 대신 "확인 중…"(W1 검토 반영) — checking 판정이 오류 판정보다 먼저
    latest = _fn_body(upd, "function latestText(")
    assert latest.index('st.stage === "checking"') < latest.index("st.error &&")
    assert 'tMsg(st, "error_text")' in latest and '[tMsg(st, "error")]' in latest, "쉬운 사유는 서버 error_text, 원문은 '▸ 자세히'"
    result = _fn_body(upd, "function renderResult(")
    assert 't("업데이트하지 못했습니다. {0}", reason)' in result and 'tMsg(lastProgress, "tech")' in result
    assert 'st.stage !== "checking"' in result, "다시 확인하는 동안에는 지난 실패를 다시 알리지 않는다"
    # 진행 중 phase 목록은 한 곳(서버 BUSY_PHASES와 같은 값)
    busy = re.search(r"const BUSY_PHASES = \[([^\]]*)\]", upd)
    assert busy and re.findall(r'"([a-z]+)"', busy.group(1)) == list(BUSY_PHASES)
    assert upd.count('"downloading"') == 1 and "BUSY_PHASES.includes(" in _fn_body(upd, "function updating(")
```

test_web_ui_static.py — `test_update_tab_confirms_and_speaks_plainly`:

바꾸기 전:
```python
    assert "관리 서버에 요청하지 못했습니다" in check.split("catch (e)")[1]
    # 서버가 검증 단계 사이마다 취소를 보므로(보고서 D12) [취소]는 준비 완료(staged)부터만 끈다
    locked = re.search(r"CANCEL_LOCKED_STAGES\s*=\s*\[([^\]]*)\]", upd)
    assert locked and set(re.findall(r'"([a-z]+)"', locked.group(1))) == {"staged", "applying"}
    assert "CANCEL_LOCKED_STAGES.includes(" in _fn_body(upd, "function renderCancel()")
```
바꾼 뒤:
```python
    assert "failureOf(e, t(CHECK_FAILED))" in check.split("catch (e)")[1] and "setLatest(plain, tech);" in check
    assert "관리 서버" not in re.sub(r"//[^\n]*", "", upd), "화면 문구는 용어 사전대로(관리 패널) — api.js의 원문은 '▸ 자세히'로"
    # 서버가 검증 단계 사이마다 취소를 보므로(보고서 D12) [취소]는 준비 완료(staged)부터만 끈다
    locked = re.search(r"CANCEL_LOCKED_STAGES\s*=\s*\[([^\]]*)\]", upd)
    assert locked and set(re.findall(r'"([a-z]+)"', locked.group(1))) == {"staged", "applying"}
    assert "CANCEL_LOCKED_STAGES.includes(" in _fn_body(upd, "function renderProgress()")
```

test_web_ui_static.py — `_LOG_WRAPPER_MODULES`:

바꾸기 전:
```python
                        "tabs/library.js", "tabs/update.js")   # 기억 탭(5c)·데이터 탭(5d)은 카드 안 결과 줄(tabs/sql/lines.js)
```
바꾼 뒤:
```python
                        "tabs/library.js")   # 기억 탭(5c)·데이터 탭·업데이트 탭(5d)은 카드 안 결과 줄
```

test_web_ui_static.py — `test_update_tab_links_release_notes_and_names_disk_and_permission`:

바꾸기 전:
```python
    """조사 A8 #14: "변경 내용 보기"(서버 notes_url, https만, 기본 브라우저 — target=_blank). S4 후속: 공간 부족·권한 실패 문구."""
    upd = _read("tabs/update.js")
    for needle in ('id="upd-notes"', 'target="_blank"', 'rel="noopener"', "st.notes_url", 'protocol === "https:"'):
        assert needle in upd, f"update.js: {needle} 누락"
    assert "renderNotesLink(lastStatus)" in _fn_body(upd, "function applyStatus(")
    m = re.search(r"const ERROR_TEXT = \{([\s\S]*?)\n\};", upd)
    assert "disk_full:" in m.group(1) and "permission:" in m.group(1)
```
바꾼 뒤:
```python
    """조사 A8 #14: '바뀐 점 보기 ↗'(서버 notes_url, https만, 기본 브라우저 — target=_blank). S4 후속: 공간 부족·권한 실패도 서버가 쉬운
    사유를 싣는다(failure_text — 웹 업데이트 탭은 그 글을 그린다, 탭별 기본 화면 5d)."""
    from Core.manager.update.service import failure_text
    upd = _read("tabs/update.js")
    for needle in ('id="upd-notes"', 'target="_blank"', 'rel="noopener"', "st.notes_url", 'protocol === "https:"', 't("바뀐 점 보기 ↗")'):
        assert needle in upd, f"update.js: {needle} 누락"
    assert "renderNotesLink(lastStatus)" in _fn_body(upd, "function applyStatus(")
    assert str(failure_text("disk_full")).startswith("저장 공간이 부족합니다")
    assert str(failure_text("permission")).startswith("서버 폴더에 쓸 권한이 없습니다")
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_update_tab_basic_view_follows_the_spec():
    """업데이트 탭(스펙 2026-10-13 control-panel-ui §4-8): '서버 업데이트' 카드 — 지금 버전 · 최신 버전(role=status, '▸ 자세히') · [새 버전 확인] ·
    [지금 업데이트] · '바뀐 점 보기 ↗' · 결과 줄(role=status, '▸ 자세히') · 안내 한 줄. 진행 카드는 업데이트하는 동안에만(처음엔 hidden),
    마지막 적용 기록은 고급. 결과는 사이드바 알림 없이 카드 안에서, 글이 바뀔 때만 쓴다(화면 낭독기가 같은 글을 또 읽지 않게). 꺼지거나 숨는
    버튼의 포커스는 다음 버튼·카드 제목으로 옮긴다. 정보 탭의 버전(#about-version)도 채운다."""
    upd = _read("tabs/update.js")
    tpl = _template(upd, 'document.getElementById("tab-update").innerHTML')
    order = [tpl.index(n) for n in ('<div class="card" id="upd-card">', '<div class="card" id="upd-progress-card" hidden>',
                                    '<div class="card" id="upd-last-card" data-level="advanced">')]
    assert order == sorted(order), "카드 순서: 서버 업데이트 → 진행(업데이트하는 동안만) → 고급 마지막 적용 기록"
    assert tpl.count("<div") == tpl.count("</div>"), "템플릿의 div 열기·닫기 수가 같다"
    card = tpl[:tpl.index('id="upd-progress-card"')]
    for needle in ('t("지금 버전")', '<span id="upd-latest" role="status">', 'moreHtml("upd-latest-more")', 't("새 버전 확인")',
                   't("지금 업데이트")', 't("바뀐 점 보기 ↗")', '<span id="upd-result" class="muted" role="status">',
                   'moreHtml("upd-result-more")',
                   't("업데이트하는 동안 서버가 잠시 멈춥니다. 캐릭터 앱도 같은 버전으로 맞추세요. 대화 엔진 같은 부품의 새 버전은 다운로드 탭에서 받습니다.")'):
        assert needle in card, f"'서버 업데이트' 카드: {needle} 누락"
    assert "GitHub" not in card and "zip" not in card, "기본 화면 안내에 개발 용어(GitHub Release·서버 zip)를 쓰지 않는다"
    assert "card.hidden = !updating();" in _fn_body(upd, "function renderProgress(")
    assert "notify(" not in upd and "notice.js" not in upd and "function log(" not in upd, "결과는 카드 안에서(사이드바 알림 없음)"
    assert "if (el && el.textContent !== text) el.textContent = text;" in _fn_body(upd, "function setText(")
    focus = _fn_body(upd, "function keepFocus(")
    assert "before.disabled" in focus and 'title.setAttribute("tabindex", "-1");' in focus
    for fn in ("function renderButtons(", "function renderProgress("):
        body = _fn_body(upd, fn)
        assert body.index("const before = document.activeElement;") < body.index("keepFocus(before);"), f"{fn}: 바꾸기 전 포커스를 기억한다"
    assert 'setBusy(check, checking || lastStatus.stage === "checking");' in _fn_body(upd, "function renderButtons("), \
        "확인하는 동안 [새 버전 확인]은 disabled가 아니라 바쁨(포커스가 남는다)"
    assert 'setText(document.getElementById("about-version"), disp(lastStatus.current));' in _fn_body(upd, "function applyStatus(")
    for fn in ("async function onCheck()", "async function onApply()", "async function onCancel()"):
        assert "if (isBusy(btn) || btn.disabled) return;" in _fn_body(upd, fn), f"{fn}: 바쁜 동안의 누름은 무시"
    check = _fn_body(upd, "async function onCheck()")
    assert check.index("const seq = ++checkSeq;") < check.index('api.post("/api/update/check")') and "if (seq !== checkSeq) return;" in check
    assert 'btn.setAttribute("aria-expanded", "true");' in _fn_body(upd, "async function toggleLog(")
    assert "renderResult(lastStatus);" in _fn_body(upd, "function applyProgress("), "진행이 먼저 끝나도 취소 결과를 놓치지 않는다"
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_update_service.py -k "update_tab_confirms or update_tab_links_release or update_tab_basic_view or error_codes_are_one_list" -q -p no:cacheprovider`
Expected: FAIL — `3 failed, 1 passed, 205 deselected`(웹 `ERROR_TEXT` 표가 남아 있다, '바뀐 점 보기 ↗'·결과 줄·진행 카드 숨김·고급 카드가 없다 — 서버 검사 `test_error_codes_are_one_list_shared_with_the_web`는 서버가 이미 코드마다 사유를 싣고 있어 통과한다)

- [ ] **Step 3: `tabs/update.js` 통째로 다시 쓰기**

먼저 기준 파일인지 본다(저장소 루트): `git diff --quiet f61c6193 -- OpenMascotAI_Server/Ui/web/js/tabs/update.js` — 출력 없이 종료 코드 0이어야 한다. 0이 아니면 쓰지 말고 멈춰서 보고한다. 그다음 아래 내용으로 Write 도구로 통째로 쓴다(버전 정규식 `/^v/i`가 그대로 들어갔는지 — Git Bash `grep -cF '/^v/i' OpenMascotAI_Server/Ui/web/js/tabs/update.js`가 1):

update.js — 통째로(Write 도구):

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/update.js
// 업데이트 탭(스펙 2026-10-13 control-panel-ui §4-8) — '서버 업데이트' 카드: 지금 버전 · 최신 버전(확인 결과 한 줄) · [새 버전 확인] ·
// [지금 업데이트](확인 창 → 받기 → 받은 파일 확인 → 적용기 → 다시 시작) · '바뀐 점 보기 ↗' · 결과 줄 · 안내 한 줄. '업데이트하는 중' 카드는
// 업데이트하는 동안에만 보인다(진행 막대·받은 양·단계 한 줄·[취소]). 고급(data-level="advanced"): '마지막 적용 기록'(결과 한 줄 + [기록 보기] —
// 적용기 기록 원문).
//   · 상태는 /api/state.update + ws update_status, 진행은 download_progress(key=ServerUpdate)(다운로드 탭과 같은 계약).
//   · 실패 문구는 서버가 정한다 — status.error_text(+_i18n: Core/manager/update/service.py failure_text, error_code마다 쉬운 사유 한 문장).
//     웹은 코드별 문구 표를 두지 않는다(예전 ERROR_TEXT — 서버 문구와 말이 달랐다, 3b 후속). 확인 실패는 '최신 버전' 줄에("아직 올라온 새
//     버전이 없습니다"·"인터넷에 연결하지 못했습니다 — …"), 업데이트 실패(phase failed)는 결과 줄에 "업데이트하지 못했습니다. (사유)" —
//     원문(status.error·잡의 tech)은 '▸ 자세히'에만.
//   · 다시 확인하는 동안(stage checking)은 지난 오류 대신 "확인 중…".
//   · [취소]는 서버가 취소를 보지 않는 단계(stage: staged·applying)에서 끈다(보고서 N3). 받은 뒤의 검증(verifying)은 단계 사이마다 취소를
//     본다(보고서 D12). [취소]로 멈추면 결과 줄에 알린다.
//   · '최신 버전' 줄과 결과 줄은 role="status" — 글이 바뀔 때만 쓴다(화면 낭독기가 같은 글을 또 읽지 않게). 진행 줄(0.5초마다 바뀐다)은 알림
//     영역이 아니다. 사이드바 알림은 쓰지 않는다 — 기록은 System 로그(고급 '기록·진단')에만.
//   · 바쁜 버튼은 js/busy.js setBusy(포커스를 지킨다). 포커스를 든 버튼이 꺼지거나 그 카드가 숨으면 다음 쓸 수 있는 버튼이나 카드 제목으로
//     옮긴다(body로 떨어지지 않게).
//   · 정보 탭의 버전(#about-version — 정적 HTML)도 여기서 채운다(업데이트·정보는 한 묶음 — 스펙 §4-8).
// EN: Update tab — current/latest version (plain check result; the server's error_text, raw error under "Details"), check and
//     update-now (confirm, download, verify, applier, restart), a "What's new" link, a result line and a note; a progress card
//     shown only while updating (bar, amount, stage, Cancel — disabled once the server no longer honours it); an advanced
//     "Last applied update" card. Status lines are live regions written only on change; focus never drops to the page body.
//     main.js calls init(state) only; progress arrives via ws update_status and download_progress.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { isBusy, setBusy } from "../busy.js";
import { fillMore, moreHtml } from "../details.js";
import * as dirty from "../dirty.js";
import { on } from "../ws.js";
import { appendLog } from "./logs.js";
import { t, tErr, tMsg } from "../i18n.js";

const KEY = "ServerUpdate";
// 적용이 진행 중인 phase(서버 update/service.py BUSY_PHASES와 같은 값) — 이 동안 [지금 업데이트]·[새 버전 확인]을 끄고 진행 카드를 보인다.
const BUSY_PHASES = ["downloading", "staged", "applying"];
// 서버가 이 단계부터는 취소를 받지 않는다(준비 완료 뒤 — 서버를 멈추고 적용기로 넘긴다) — [취소]를 끈다(보고서 N3).
// 검증(verifying) 중에는 서버가 단계 사이마다 취소를 본다(서버 update/service.py, 보고서 D12).
const CANCEL_LOCKED_STAGES = ["staged", "applying"];
// 쉬운 한 줄(원문 키 — 쓰는 곳에서 t()). 관리 패널에 닿지 못했을 때의 줄은 데이터 탭(tabs/sql/lines.js)과 같은 글이다
const NETWORK_TEXT = "관리 패널과 연결이 끊겼습니다 — 잠시 뒤 다시 해 보세요"; // loc-key
const CHECK_FAILED = "새 버전을 확인하지 못했습니다 — 잠시 뒤 다시 [새 버전 확인]을 눌러 보세요"; // loc-key
const START_FAILED = "업데이트를 시작하지 못했습니다 — 잠시 뒤 다시 해 보세요"; // loc-key
const UNKNOWN_FAILURE = "알 수 없는 문제가 생겼습니다 — 잠시 뒤 다시 시도하세요"; // loc-key

let bannerDismissed = false;
let lastStatus = {};          // 마지막 상태(/api/state.update·update_status·[새 버전 확인] 응답)
let lastProgress = {};        // 마지막 download_progress(key=ServerUpdate) — 진행 카드·[취소] 판정
let serverRunning = false;    // ws status.running — 확인 창의 "대화가 끊긴다" 줄
let checkSeq = 0;             // [새 버전 확인] 요청 번호 — 늦게 온 앞 응답이 새 상태를 덮지 않게
let checking = false;         // 이 화면의 [새 버전 확인] 요청이 도는 중
let cancelAsked = false;      // [취소]를 눌렀다 — 업데이트가 멈추면 결과 줄에 알린다
let wasUpdating = false;      // 지난 그리기 때 업데이트 중이었다 — 멈춤(취소)을 한 번만 알린다
let failureShown = false;     // 결과 줄이 업데이트 실패를 보이고 있다 — 실패가 걷히면 지운다

/** System 로그창(고급 '기록·진단')에 한 줄 — 사이드바 알림은 띄우지 않는다(결과 줄이 같은 글을 읽는다). */
function record(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
}

/** 글이 바뀔 때만 쓴다 — role=status 줄을 같은 글로 다시 쓰면 화면 낭독기가 또 읽는다. */
function setText(el, text) {
  if (el && el.textContent !== text) el.textContent = text;
}

/** 결과 줄(#upd-result) — css는 muted·log-success·log-warning·log-error, tech(원문 줄 — 빈 줄은 뺀다)는 '▸ 자세히'. 글이 바뀌었고 비우는 것이
 *  아니면 System 로그에도 남긴다. */
function say(text, css = "muted", tech = []) {
  const line = document.getElementById("upd-result");
  if (!line) return;
  const changed = line.textContent !== text;
  line.className = css;
  setText(line, text);
  const extra = tech.filter((x) => typeof x === "string" && x.trim());
  fillMore("upd-result-more", extra);
  if (changed && text && css !== "muted") record(extra.length ? `${text} (${extra.join(" / ")})` : text, css);
}

/** '최신 버전' 줄(#upd-latest) — 글과 '▸ 자세히'(원문). */
function setLatest(text, tech = []) {
  setText(document.getElementById("upd-latest"), text);
  fillMore("upd-latest-more", tech.filter((x) => typeof x === "string" && x.trim()));
}

/** 요청 실패 → [기본 화면 한 줄, '▸ 자세히' 줄 목록] — 서버의 쉬운 사유(409 detail 등)가 있으면 그 글, 관리 패널에 닿지 못했으면 NETWORK_TEXT,
 *  사유가 없으면 fallback. 원문(요청 줄·상태 번호)은 '▸ 자세히'. */
function failureOf(err, fallback) {
  if (!err) return [fallback, []];
  if (err.network) return [t(NETWORK_TEXT), [tErr(err)]];
  if (err.detail || Array.isArray(err.detailI18n)) return [tErr(err), []];
  return [fallback, [err.message || ""]];
}

/** 버전 표시 문자열 — "v" 접두를 보장한다. 값이 없으면 "—". */
function disp(v) { if (!v) return "—"; return /^v/i.test(v) ? v : `v${v}`; }
/** 바이트 수를 "12.3 MB" 형식으로. null이면 "". */
function humanBytes(n) {
  if (n === null || n === undefined || !Number.isFinite(Number(n))) return "";
  const u = ["B", "KB", "MB", "GB"]; let i = 0; let x = Number(n);
  while (x >= 1024 && i < u.length - 1) { x /= 1024; i++; }
  return `${x.toFixed(i ? 1 : 0)} ${u[i]}`;
}

/** 업데이트하는 중인가 — 적용 단계(BUSY_PHASES)이거나 받기 잡이 도는 중. 진행 카드는 이때만 보인다. */
function updating() {
  return BUSY_PHASES.includes(lastStatus.phase) || Boolean(lastProgress.running);
}

/** 탭 DOM을 조립하고 버튼·상단 배너·ws update_status/download_progress/status/reconnect를 배선한다. main.js가 부팅 때 한 번 부른다. */
export function init(state) {
  document.getElementById("tab-update").innerHTML = `
    <div class="card" id="upd-card">
      <h3 id="upd-title">${t("서버 업데이트")}</h3>
      <div class="row"><span>${t("지금 버전")}</span><span class="spacer"></span><b id="upd-current">—</b></div>
      <div class="row"><span>${t("최신 버전")}</span><span class="spacer"></span><span id="upd-latest" role="status">—</span></div>
      ${moreHtml("upd-latest-more")}
      <div class="row">
        <button id="upd-check">${t("새 버전 확인")}</button>
        <button id="upd-apply" class="accent" disabled>${t("지금 업데이트")}</button>
        <a id="upd-notes" target="_blank" rel="noopener" hidden title="${t("새 버전에서 바뀐 점을 브라우저로 엽니다")}">${t("바뀐 점 보기 ↗")}</a>
      </div>
      <div class="row"><span id="upd-result" class="muted" role="status"></span></div>
      ${moreHtml("upd-result-more")}
      <div class="card-note">${t("업데이트하는 동안 서버가 잠시 멈춥니다. 캐릭터 앱도 같은 버전으로 맞추세요. 대화 엔진 같은 부품의 새 버전은 다운로드 탭에서 받습니다.")}</div>
    </div>
    <div class="card" id="upd-progress-card" hidden>
      <h3 id="upd-progress-title">${t("업데이트하는 중")}</h3>
      <div class="row"><progress id="upd-bar" class="grow lib-bar" max="100" aria-labelledby="upd-progress-title"></progress></div>
      <div class="row"><span id="upd-status"></span><span class="spacer"></span><span id="upd-pct" class="muted"></span>
        <button id="upd-cancel" disabled>${t("취소")}</button></div>
    </div>
    <div class="card" id="upd-last-card" data-level="advanced">
      <div class="row card-head"><h3>${t("마지막 적용 기록")}</h3><span class="spacer"></span>
        <button id="upd-log-btn" aria-expanded="false" aria-controls="upd-log">${t("기록 보기")}</button></div>
      <div class="row"><span id="upd-last" class="muted">${t("기록 없음")}</span></div>
      <pre id="upd-log" class="log-pane hidden" style="max-height:240px;overflow:auto"></pre>
    </div>`;
  document.getElementById("upd-check").addEventListener("click", onCheck);
  document.getElementById("upd-apply").addEventListener("click", onApply);
  document.getElementById("upd-cancel").addEventListener("click", onCancel);
  document.getElementById("upd-log-btn").addEventListener("click", toggleLog);
  document.getElementById("update-banner-go").addEventListener("click", () => document.querySelector('.nav-btn[data-tab="update"]').click());
  document.getElementById("update-banner-close").addEventListener("click", () => { bannerDismissed = true; renderBanner(); });

  serverRunning = Boolean(state && state.status && state.status.running);
  applyProgress(((state && state.downloads) || {})[KEY]);
  applyStatus((state && state.update) || { current: state && state.version });
  on("update_status", applyStatus);
  on("download_progress", (p) => { if (p && p.key === KEY) applyProgress(p); });
  on("status", (s) => { serverRunning = Boolean(s && s.running); });
  // 브라우저 탭으로 열어 둔 경우: 적용 뒤 새 관리 패널에 ws가 재연결되면 /api/state를 다시 읽어
  // 현재 버전·phase("applying" 고착)·진행 표시를 새 패널 기준으로 맞춘다(pywebview 경로는 창이 새로 뜨므로 무관).
  on("reconnect", async () => {
    try {
      const s = await api.get("/api/state");
      applyProgress(((s && s.downloads) || {})[KEY]);
      applyStatus((s && s.update) || { current: s && s.version });
    } catch (_) { /* 재연결 직후 일시 실패는 다음 이벤트가 덮는다 */ }
  });
}

/** 상태 → '최신 버전' 줄 [글, '▸ 자세히' 줄]. 다시 확인하는 동안은 지난 오류 대신 "확인 중…", 확인 실패면 서버의 쉬운 사유(error_text — 원문
 *  error는 '▸ 자세히'), 업데이트 실패(phase failed)는 결과 줄이 알리므로 여기서는 버전만 말한다. */
function latestText(st) {
  if (st.stage === "checking") return [t("확인 중…"), []];
  if (st.error && st.phase !== "failed") {
    return [st.error_text ? tMsg(st, "error_text") : t(CHECK_FAILED), [tMsg(st, "error")]];
  }
  if (!st.latest) return [t("아직 확인하지 않았습니다 — [새 버전 확인]을 누르세요"), []];
  return [st.available ? t("새 버전 {0}이 있습니다", disp(st.latest)) : t("지금 버전이 최신입니다"), []];
}

/** /api/state.update·ws update_status·[새 버전 확인] 응답을 버전·버튼·결과 줄·진행 카드·고급 기록·배너·[취소]·정보 탭 버전에 반영한다. */
function applyStatus(st) {
  lastStatus = st || {};
  setText(document.getElementById("upd-current"), disp(lastStatus.current));
  setText(document.getElementById("about-version"), disp(lastStatus.current));
  if (!checking || lastStatus.stage === "checking") {
    const [text, tech] = latestText(lastStatus);
    setLatest(text, tech);
  }
  renderNotesLink(lastStatus);
  renderResult(lastStatus);
  renderButtons();
  renderProgress();
  renderLast(lastStatus);
  renderBanner();
}

/** 결과 줄 — 업데이트 실패(phase failed)면 "업데이트하지 못했습니다. (서버의 쉬운 사유)"와 '▸ 자세히'(잡의 tech·status.error), 실패가 걷히면
 *  지운다 — 다시 확인하는 동안(stage checking — 서버는 지난 실패를 아직 들고 있다)도 걷힌 것으로 본다. [취소]로 업데이트가 멈추면 한 번
 *  알린다. 상태(update_status)와 진행(download_progress)이 어느 순서로 와도 멈춘 것을 놓치지 않게 둘 다 부른다. */
function renderResult(st) {
  const now = updating();
  if (st.phase === "failed" && st.error && st.stage !== "checking") {
    const reason = st.error_text ? tMsg(st, "error_text") : t(UNKNOWN_FAILURE);
    say(t("업데이트하지 못했습니다. {0}", reason), "log-error", [tMsg(lastProgress, "tech"), tMsg(st, "error")]);
    failureShown = true;
    cancelAsked = false;
  } else if (wasUpdating && !now && cancelAsked) {
    say(t("업데이트를 취소했습니다"), "log-warning");
    cancelAsked = false;
    failureShown = false;
  } else if (failureShown) {
    say("");
    failureShown = false;
  }
  wasUpdating = now;
}

/** 값이 https 주소면 그대로, 아니면 "" — 링크로 열리므로 javascript:·file: 같은 주소는 버린다(서버도 https만 싣는다). */
function httpsUrl(value) {
  if (typeof value !== "string" || !value) return "";
  try {
    return new URL(value).protocol === "https:" ? value : "";
  } catch (_) {
    return "";
  }
}

/** '바뀐 점 보기 ↗' 링크 — 서버가 준 릴리스 페이지(notes_url)가 https 주소일 때만 보인다(조사 A8 #14). 확인 중·실패면 숨긴다. */
function renderNotesLink(st) {
  const a = document.getElementById("upd-notes");
  if (!a) return;
  const url = httpsUrl(st.notes_url);
  const ok = Boolean(url) && Boolean(st.latest) && !st.error && st.stage !== "checking";
  a.hidden = !ok;
  if (ok) a.href = url;
  else a.removeAttribute("href");
}

/** 포커스를 든 요소가 꺼지거나 숨었으면 다음 쓸 수 있는 버튼([취소]·[새 버전 확인]·[지금 업데이트]) → 보이는 카드 제목으로 옮긴다 —
 *  body로 떨어지지 않게. before는 바꾸기 전의 document.activeElement. */
function keepFocus(before) {
  if (!before || before === document.body) return;
  const lost = before.disabled || !before.checkVisibility() || !document.contains(before);
  if (!lost) return;
  const candidates = ["upd-cancel", "upd-check", "upd-apply"].map((id) => document.getElementById(id));
  const next = candidates.find((b) => b && !b.disabled && b.checkVisibility());
  const title = document.getElementById(updating() ? "upd-progress-title" : "upd-title");
  const target = next || title;
  if (!target) return;
  if (target === title) title.setAttribute("tabindex", "-1");
  target.focus();
}

/** [지금 업데이트]·[새 버전 확인] — 새 버전이 없거나 업데이트하는 중이면 [지금 업데이트]를 끄고, 업데이트하는 중이면 [새 버전 확인]을 끈다. 이 화면이나
 *  다른 창의 확인(stage checking)이 도는 동안 [새 버전 확인]은 바쁨 표시(포커스가 남는다). 꺼진 버튼의 포커스는 keepFocus가 옮긴다. */
function renderButtons() {
  const apply = document.getElementById("upd-apply");
  const check = document.getElementById("upd-check");
  if (!apply || !check) return;
  const before = document.activeElement;
  const busyPhase = BUSY_PHASES.includes(lastStatus.phase);
  apply.disabled = !lastStatus.available || busyPhase;
  check.disabled = busyPhase;
  setBusy(check, checking || lastStatus.stage === "checking");
  keepFocus(before);
}

/** 상단 업데이트 배너 표시 여부 — 새 버전이 있고, 닫지 않았고, 적용 중이 아닐 때만. */
function renderBanner() {
  const b = document.getElementById("update-banner");
  const show = Boolean(lastStatus && lastStatus.available) && !bannerDismissed && lastStatus.phase !== "applying";
  b.classList.toggle("hidden", !show);
  if (show) document.getElementById("update-banner-ver").textContent = disp(lastStatus.latest);
}

/** 진행 카드 — 업데이트하는 동안에만 보이고, [취소]는 받는 중·검증 중일 때만(서버가 취소를 받지 않는 준비 완료·적용 단계에서는 끈다, N3·D12).
 *  카드가 숨거나 [취소]가 꺼질 때 그 안의 포커스는 keepFocus가 옮긴다. */
function renderProgress() {
  const card = document.getElementById("upd-progress-card");
  const cancel = document.getElementById("upd-cancel");
  if (!card || !cancel) return;
  const before = document.activeElement;
  card.hidden = !updating();
  const locked = CANCEL_LOCKED_STAGES.includes(lastStatus.stage);
  cancel.disabled = !lastProgress.running || locked;
  keepFocus(before);
}

/** 진행 한 줄 — "42% · 12.3 MB / 80.0 MB · 2.1 MB/s"(전체 크기를 모르면 받은 양만, 속도는 알 때만). */
function amountText(p) {
  const total = Number(p.total) || 0;
  const got = humanBytes(p.received);
  const parts = [];
  if (total > 0) parts.push(`${Math.max(0, Math.min(100, Number(p.pct) || 0))}%`, `${got} / ${humanBytes(total)}`);
  else if (Number(p.received) > 0) parts.push(t("{0} 받음", got));
  const speed = humanBytes(p.speed_bps);
  if (p.speed_bps && speed) parts.push(`${speed}/s`);
  return parts.join(" · ");
}

/** 서버 상태 줄(status_text — "상태: 받는 중…")에서 "상태: "를 뗀 단계 한 줄. 없으면 "". */
function stageText(p) {
  if (!p || !p.status_text) return "";
  const text = tMsg(p, "status_text");
  const head = t("상태: {0}", "");
  return head && text.startsWith(head) ? text.slice(head.length) : text;
}

/** download_progress(key=ServerUpdate) 페이로드를 진행 막대·받은 양·단계 줄·[취소]에 반영한다. 전체 크기를 모르면 흐르는 막대(값 없음). */
function applyProgress(p) {
  lastProgress = p || {};
  const bar = document.getElementById("upd-bar");
  if (Number(lastProgress.total) > 0) bar.value = Math.max(0, Math.min(100, Number(lastProgress.pct) || 0));
  else bar.removeAttribute("value");
  setText(document.getElementById("upd-pct"), amountText(lastProgress));
  setText(document.getElementById("upd-status"), stageText(lastProgress));
  renderResult(lastStatus);
  renderProgress();
}

/** [새 버전 확인] — POST /api/update/check 결과를 applyStatus로 반영한다. 요청 자체가 실패해도 "확인 중…"에 머물지 않는다(쉬운 줄 + '▸ 자세히').
 *  바쁜 동안의 누름은 무시하고 포커스는 그대로 둔다. 지난 결과 줄은 거둔다. */
async function onCheck() {
  const btn = document.getElementById("upd-check");
  if (isBusy(btn) || btn.disabled) return;
  const seq = ++checkSeq;
  checking = true;
  setBusy(btn, true);
  say("");
  setLatest(t("확인 중…"));
  try {
    const st = await api.post("/api/update/check");
    if (seq !== checkSeq) return;
    checking = false;
    applyStatus(st);
  } catch (e) {
    if (seq !== checkSeq) return;
    checking = false;
    const [plain, tech] = failureOf(e, t(CHECK_FAILED));
    setLatest(plain, tech);
    record(t("[업데이트] 확인 실패: {0}", tErr(e)), "log-error");
  } finally {
    if (seq === checkSeq) {
      checking = false;
      renderButtons();
    }
  }
}

/** [지금 업데이트] 확인 창 문구 — 새 버전·용량, 받은 뒤 서버가 멈추고 패널이 다시 뜬다는 예고, 대화 끊김·미적용 변경 경고. */
function applyConfirmText() {
  const s = lastStatus || {};
  const lines = [
    t("새 버전: {0}", disp(s.latest) + (s.size_bytes ? ` (${humanBytes(s.size_bytes)})` : "")),
    t("받은 뒤 서버를 멈추고 새 버전을 적용한 다음 관리 패널을 다시 시작합니다."),
  ];
  if (serverRunning) lines.push(t("진행 중인 대화·음성은 끊깁니다."));
  if (dirty.isDirty()) lines.push(t("적용하지 않은 설정 변경은 사라집니다 — 남기려면 먼저 [설정 적용]을 누르세요."));
  lines.push(t("계속할까요?"));
  return lines.join("\n");
}

/** [지금 업데이트] — 확인 창 뒤 POST /api/update/apply(받기 시작). 이후 진행은 ws가 잇는다(보고서 U11). 거절(409)은 서버의 쉬운 사유. */
async function onApply() {
  const btn = document.getElementById("upd-apply");
  if (isBusy(btn) || btn.disabled) return;
  if (!window.confirm(applyConfirmText())) return;
  setBusy(btn, true);
  try {
    await api.post("/api/update/apply");
    say(t("업데이트를 시작했습니다 — 새 버전을 받은 뒤 서버를 멈추고 적용합니다. 다 되면 관리 패널이 다시 시작됩니다"), "log-success");
  } catch (e) {
    const [plain, tech] = failureOf(e, t(START_FAILED));
    say(plain, "log-error", tech);
  } finally {
    setBusy(btn, false);
    renderButtons();
  }
}

/** [취소] — 받는 중·검증 중인 업데이트를 멈춘다(POST /api/downloads/ServerUpdate/cancel). 멈추면 결과 줄이 알린다(renderResult). */
async function onCancel() {
  const btn = document.getElementById("upd-cancel");
  if (isBusy(btn) || btn.disabled) return;
  setBusy(btn, true);
  cancelAsked = true;
  try {
    await api.post(`/api/downloads/${KEY}/cancel`);
  } catch (e) {
    cancelAsked = false;
    const [plain, tech] = failureOf(e, t("취소하지 못했습니다 — 잠시 뒤 다시 해 보세요"));
    say(plain, "log-error", tech);
  } finally {
    setBusy(btn, false);
    renderProgress();
  }
}

/** 고급 '마지막 적용 기록' 한 줄 — 직전 적용 결과(성공·실패)와 적용기 기록의 마지막 줄(원문). */
function renderLast(st) {
  const last = st.last_result;
  setText(document.getElementById("upd-last"), last ? `${last.ok ? t("성공") : t("실패")} — ${last.line}` : t("기록 없음"));
}

/** [기록 보기] — 마지막 적용 기록 원문(GET /api/update/last-log)을 펼치거나 접는다(aria-expanded). 읽지 못하면 그 자리에 한 줄. */
async function toggleLog() {
  const btn = document.getElementById("upd-log-btn");
  const pre = document.getElementById("upd-log");
  if (!pre.classList.contains("hidden")) {
    pre.classList.add("hidden");
    btn.setAttribute("aria-expanded", "false");
    return;
  }
  try {
    pre.textContent = (await api.get("/api/update/last-log")).text || t("(기록 없음)");
  } catch (e) {
    pre.textContent = t("기록을 불러오지 못했습니다 — 잠시 뒤 다시 [기록 보기]를 눌러 보세요");
    record(t("[업데이트] 로그 조회 실패: {0}", tErr(e)), "log-error");
  }
  pre.classList.remove("hidden");
  btn.setAttribute("aria-expanded", "true");
}
```


- [ ] **Step 4: 서버 주석 — 지운 웹 표 대신 서버 사유**

`OpenMascotAI_Server/Core/manager/update/service.py`(Edit 도구, 위에서 아래 순서 — 파일 끝 쪽 `_first_token`·`_fetch_text` 독스트링의 `\u…` 줄은 건드리지 않는다)와 `routes/update.py` 머리 주석:

service.py — 머리 주석:

바꾸기 전:
```python
# 최신 릴리스 페이지(notes_url)도 싣는다 — 웹 "변경 내용 보기" 링크(조사 A8 #14).
```
바꾼 뒤:
```python
# 최신 릴리스 페이지(notes_url)도 싣는다 — 웹 '바뀐 점 보기 ↗' 링크(조사 A8 #14).
```

service.py — `ERROR_CODES`·`_CHECK_FAILURE_LOG` 위 주석:

바꾸기 전:
```python
# status.error_code가 가질 수 있는 값 — 웹 update.js ERROR_TEXT가 같은 목록을 쓴다(정적 테스트가 대조한다).
# disk_full·permission은 받기·풀기 중의 공간 부족·쓰기 권한 실패(다운로드 잡 코드 그대로, 웹 W2 — S4 후속).
ERROR_CODES = ("no_release", "rate_limited", "network", "disk_full", "permission", "verify_failed", "unknown")
# 확인 실패 코드 → System 로그 한 줄(관리 패널 로그는 번역하지 않는다 — 스펙 2026-09-15 ui-i18n §2). 기동 점검
# (startup_checks)과 [최신 버전 확인] 라우트가 같은 문장을 쓴다. 표에 없는 코드는 원문을 괄호로 붙인다.
```
바꾼 뒤:
```python
# status.error_code가 가질 수 있는 값 — 코드마다 아래 _FAILURE_TEXT에 쉬운 사유가 있다(웹 업데이트 탭은 코드별 표 없이 그 사유 status.error_text를
# 그린다 — 탭별 기본 화면 5d, 테스트가 대조한다).
# disk_full·permission은 받기·풀기 중의 공간 부족·쓰기 권한 실패(다운로드 잡 코드 그대로, 웹 W2 — S4 후속).
ERROR_CODES = ("no_release", "rate_limited", "network", "disk_full", "permission", "verify_failed", "unknown")
# 확인 실패 코드 → System 로그 한 줄(관리 패널 로그는 번역하지 않는다 — 스펙 2026-09-15 ui-i18n §2). 기동 점검
# (startup_checks)과 [새 버전 확인] 라우트가 같은 문장을 쓴다. 표에 없는 코드는 원문을 괄호로 붙인다.
```

service.py — `_FAILURE_TEXT` 위 주석:

바꾸기 전:
```python
# 2026-10-13 control-panel-ui §4-8·§6-2). 문장 자체가 실패를 말하므로 "실패 —"를 앞에 붙이지 않는다. disk_full·permission은
# 웹 update.js ERROR_TEXT와 같은 원문(번역 키를 함께 쓴다). 고급 전용인 기록·진단 탭은 가는 길('고급 설정 보기'를 켜고)까지
# 말한다. 예외 원문은 status.error와 잡의 tech에만 남는다.
```
바꾼 뒤:
```python
# 2026-10-13 control-panel-ui §4-8·§6-2). 문장 자체가 실패를 말하므로 "실패 —"를 앞에 붙이지 않는다(웹은 업데이트 실패에만
# "업데이트하지 못했습니다."를 앞에 둔다). 고급 전용인 기록·진단 탭은 가는 길('고급 설정 보기'를 켜고)까지 말한다. 예외 원문은
# status.error와 잡의 tech에만 남는다(웹 '▸ 자세히').
```

service.py — `UpdateService.__init__`의 상태 주석:

바꾸기 전:
```python
        # error_text(+_i18n)는 그 코드의 쉬운 사유(failure_text — 웹이 자기 ERROR_TEXT 표 대신 쓸 원문, 스펙 2026-10-13 §4-8).
        # notes_url: 마지막으로 확인한 최신 릴리스의 페이지(https) — 웹 업데이트 탭 "변경 내용 보기" 링크(조사 A8 #14).
```
바꾼 뒤:
```python
        # error_text(+_i18n)는 그 코드의 쉬운 사유(failure_text — 웹 업데이트 탭이 그대로 그린다, 스펙 2026-10-13 §4-8).
        # notes_url: 마지막으로 확인한 최신 릴리스의 페이지(https) — 웹 업데이트 탭 '바뀐 점 보기 ↗' 링크(조사 A8 #14).
```

service.py — `_set`의 error_text 주석:

바꾸기 전:
```python
        if "error_code" in fields:   # error_text — 웹이 자기 ERROR_TEXT 표 대신 쓸 쉬운 사유(스펙 2026-10-13 control-panel-ui §4-8)
```
바꾼 뒤:
```python
        if "error_code" in fields:   # error_text — 웹 업데이트 탭이 그리는 쉬운 사유(스펙 2026-10-13 control-panel-ui §4-8)
```


update.py — 머리 주석:

바꾸기 전:
```python
# [최신 버전 확인] 실패는 System 로그에도 사람 말 한 줄을 남긴다 — 웹 "알 수 없는 오류 — System 로그를 확인하세요"가 가리킬 곳.
```
바꾼 뒤:
```python
# [새 버전 확인] 실패는 System 로그에도 사람 말 한 줄을 남긴다 — 화면(웹 업데이트 탭)은 상태의 쉬운 사유(error_text)를 그린다.
```


- [ ] **Step 5: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5d_task4.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "{0} 받음",
    "ctx": "",
    "en": "{0} downloaded"
  },
  {
    "ko": "기록 보기",
    "ctx": "",
    "en": "View record"
  },
  {
    "ko": "기록을 불러오지 못했습니다 — 잠시 뒤 다시 [기록 보기]를 눌러 보세요",
    "ctx": "",
    "en": "Couldn't load the record - press [View record] again in a moment"
  },
  {
    "ko": "마지막 적용 기록",
    "ctx": "",
    "en": "Last applied update"
  },
  {
    "ko": "바뀐 점 보기 ↗",
    "ctx": "",
    "en": "What's new ↗"
  },
  {
    "ko": "새 버전 {0}이 있습니다",
    "ctx": "",
    "en": "New version {0} is available"
  },
  {
    "ko": "새 버전 확인",
    "ctx": "",
    "en": "Check for updates"
  },
  {
    "ko": "새 버전에서 바뀐 점을 브라우저로 엽니다",
    "ctx": "",
    "en": "Opens what changed in the new version in your browser"
  },
  {
    "ko": "새 버전을 확인하지 못했습니다 — 잠시 뒤 다시 [새 버전 확인]을 눌러 보세요",
    "ctx": "",
    "en": "Couldn't check for a new version - press [Check for updates] again in a moment"
  },
  {
    "ko": "아직 확인하지 않았습니다 — [새 버전 확인]을 누르세요",
    "ctx": "",
    "en": "Not checked yet - press [Check for updates]"
  },
  {
    "ko": "알 수 없는 문제가 생겼습니다 — 잠시 뒤 다시 시도하세요",
    "ctx": "",
    "en": "Something unexpected went wrong - please try again in a moment"
  },
  {
    "ko": "업데이트를 시작하지 못했습니다 — 잠시 뒤 다시 해 보세요",
    "ctx": "",
    "en": "Couldn't start the update - please try again in a moment"
  },
  {
    "ko": "업데이트를 시작했습니다 — 새 버전을 받은 뒤 서버를 멈추고 적용합니다. 다 되면 관리 패널이 다시 시작됩니다",
    "ctx": "",
    "en": "Update started - after the new version is downloaded, the server stops and the update is applied. The control panel restarts when it's done"
  },
  {
    "ko": "업데이트를 취소했습니다",
    "ctx": "",
    "en": "Update canceled"
  },
  {
    "ko": "업데이트하는 동안 서버가 잠시 멈춥니다. 캐릭터 앱도 같은 버전으로 맞추세요. 대화 엔진 같은 부품의 새 버전은 다운로드 탭에서 받습니다.",
    "ctx": "",
    "en": "The server pauses briefly while updating. Update the character app to the same version too. New versions of parts such as the chat engine are on the Downloads tab."
  },
  {
    "ko": "업데이트하는 중",
    "ctx": "",
    "en": "Updating"
  },
  {
    "ko": "업데이트하지 못했습니다. {0}",
    "ctx": "",
    "en": "Couldn't update. {0}"
  },
  {
    "ko": "지금 버전",
    "ctx": "",
    "en": "Current version"
  },
  {
    "ko": "지금 버전이 최신입니다",
    "ctx": "",
    "en": "You have the latest version"
  },
  {
    "ko": "취소하지 못했습니다 — 잠시 뒤 다시 해 보세요",
    "ctx": "",
    "en": "Couldn't cancel - please try again in a moment"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 6: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `169 passed`(웹 계약 160·문구 게이트 9)

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_update_service.py tests/manager/test_manager_app.py -q -p no:cacheprovider`
Expected: PASS

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): Node 문법 검사 — `tabs/update.js`.

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/update.js OpenMascotAI_Server/Core/manager/update/service.py OpenMascotAI_Server/Core/manager/routes/update.py OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py OpenMascotAI_Server/tests/manager/test_update_service.py
git commit -m "feat(web): 업데이트 탭 기본 화면 — 최신 버전 줄은 서버의 쉬운 사유(error_text, 웹 ERROR_TEXT 표 삭제)·원문은 '▸ 자세히', [새 버전 확인]·바뀐 점 보기 ↗·결과 줄, 진행 카드는 업데이트하는 동안만, 고급 '마지막 적용 기록', 포커스·늦은 응답, 정보 탭 버전

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 5: 정보 탭 — 소개 줄·링크 넷·라이선스 요약, 엔진·모델 이름은 '▸ 사용한 라이브러리와 모델' 접기 안에, 배너 문구

지금 정보 탭(`index.html`의 정적 HTML)은 배너 아래 "Live2D / VRM 데스크톱 컴패니언 OpenMascotAI의 로컬 백엔드 — LLM 대화 · 음성인식(ASR) · 음성합성(TTS) · 감정 분석 · 화면 관찰 · 웹 검색(RAG)을 모두 로컬 GPU(Vulkan)에서 처리합니다."·링크(사용설명서·GitHub·Releases·E-Mail)·라이선스 카드("해당 프로젝트는 MIT 라이선스의 효과를 받습니다." — 뜻은 풍선 도움말에)·늘 펼쳐진 외부 라이브러리 목록(엔진·모델·패키지 이름과 'LLM·ASR 추론'·'TTS'·'RAG')이다 — 5c 끝 수집기 기준 금지어 80건(한국어 42·영어 38). 배너 이미지에도 "모든 AI 추론은 로컬 GPU에서 · Server · FastAPI · llama.cpp"가 구워져 있다(수집기는 이미지 속 글을 못 읽는다).

바꾼 뒤(스펙 §4-8 — 승인한 시안 "OpenMascotAI v1.2.5 — 바탕화면 위의 Live2D / VRM 캐릭터. 대화·목소리·감정 분석을 이 컴퓨터에서 처리합니다(원하면 외부 서비스도)."):
- 첫 카드 — 배너, "OpenMascotAI v…"(버전은 Task 4의 `update.js`가 `#about-version`에 채운다), 소개 한 줄 "바탕화면 위의 Live2D / VRM 캐릭터를 위한 서버입니다. 대화·목소리·감정 분석을 이 컴퓨터에서 처리하고, 원하면 대화는 외부 서비스로 처리할 수도 있습니다.", 링크 넷 — 사용설명서 · GitHub · 새 버전 받기(예전 Releases) · 문의(예전 E-Mail, 같은 mailto) — 와 개발자 한 줄(그대로).
- '라이선스' 카드 — 요약 "OpenMascotAI는 MIT 라이선스로 공개합니다 — 상업적으로 써도 되지만, 출처(개발자 표기)는 바꾸지 말고 그대로 밝혀야 합니다."(예전 풍선 도움말 "상업적 허용, 대신 반드시 출처 표기 / 개발자를 위변조하여 표기 금지"를 보이는 글로), 외부 라이브러리·모델의 라이선스 한 줄과 THIRD_PARTY_NOTICES.md 링크(그대로), 그 아래 접힌 '▸ 사용한 라이브러리와 모델'(`details.fold` — 목소리 카드의 접기와 같은 모양, `data-detail` — 기본 화면 글 검사가 모으지 않는다). 접기 안은 지금 목록을 글자 그대로 옮긴다(번역 키 그대로 — `test_s10_about_tab_lists_current_components`가 계속 지킨다) + "이 외에 다양한 프로젝트를 참고하였습니다."(예전 풍선 도움말).
- 배너 — `docs/brand/generate.py`의 서버 About 배너 문구를 같은 뜻으로(한국어 "바탕화면 위의 Live2D / VRM 캐릭터 · 대화와 목소리를 이 컴퓨터에서" + 칩 "서버 · 관리 패널", 영어 "Live2D / VRM desktop companion · chat and voice on this computer" + "Server · control panel") 바꾸고, 서버 About 배너만 다시 뽑는 `about-server` 모드로 `Ui/web/img/openmascotai_about.png`·`openmascotai_about_en.png`(그리고 원본 `docs/brand/about-server*.svg`)를 다시 만든다. README 히어로·캐릭터 앱 배너는 그대로(개발자용 저장소 첫 화면·덩어리 2 몫) — 전체 다시 뽑기(`generate.py`)를 돌려도 서버 배너는 새 문구로 나온다. (이 계획이 대신 정한 일 — 스펙은 소개 글만 말한다. 되돌리려면 이 Task의 Step 5만 빼면 된다.)

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/index.html` (정보 탭 구역)
- Modify: `docs/brand/generate.py` (서버 About 배너 문구·칩, `about-server` 모드)
- Modify (생성): `OpenMascotAI_Server/Ui/web/img/openmascotai_about.png`·`openmascotai_about_en.png`, `docs/brand/about-server.svg`·`about-server-en.svg`
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 새 계약을 덧붙인다(Edit 도구 — `_index_html`·`_fn_body`는 이 파일의 도우미):

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_about_tab_basic_view_follows_the_spec():
    """정보 탭(스펙 2026-10-13 control-panel-ui §4-8) — 소개 한 줄(대화·목소리·감정 분석을 이 컴퓨터에서, 원하면 외부 서비스 — 예전 "모두 로컬
    GPU(Vulkan)에서"), 링크 넷(사용설명서·GitHub·새 버전 받기·문의), 라이선스 요약, 엔진·모델·패키지 이름은 접힌 '▸ 사용한 라이브러리와 모델'
    (data-detail — 기본 화면 글 검사가 모으지 않는다) 안에만. 버전은 tabs/update.js가 #about-version에 채운다. 배너 이미지의 문구도 같은
    뜻이다(docs/brand/generate.py의 서버 About 배너 — 개발 용어 없이)."""
    html = _index_html()
    start = html.index('<section id="tab-about"')
    about = html[start:html.index("</section>", start)]
    fold_at = about.index('<details class="fold" id="about-libs" data-detail>')
    basic = about[:fold_at]
    for needle in ('<span id="about-version" class="muted"></span>',
                   "대화·목소리·감정 분석을 이 컴퓨터에서 처리하고, 원하면 대화는 외부 서비스로 처리할 수도 있습니다.",
                   ">사용설명서</a>", ">GitHub</a>", ">새 버전 받기</a>", ">문의</a>", "<h3>라이선스</h3>", "MIT 라이선스로 공개합니다"):
        assert needle in basic, f"정보 탭 기본 화면: {needle} 누락"
    for gone in ("로컬 GPU", "Vulkan", ">Releases</a>", ">E-Mail</a>", "LLM", "TTS", "ASR", "RAG", "로컬 백엔드"):
        assert gone not in basic, f"정보 탭 기본 화면에 {gone!r}가 남아 있다"
    assert "<summary>사용한 라이브러리와 모델</summary>" in about[fold_at:]
    for name in ("ggml-org / llama.cpp", "RVC-Boss / GPT-SoVITS", "Microsoft / ONNX Runtime", "FFmpeg", "SQLite", "deedy5/ddgs"):
        assert about.index(name) > fold_at, f"{name}: 기술 이름은 접기 안에만"
    assert 'setText(document.getElementById("about-version")' in _read("tabs/update.js"), "버전은 업데이트 탭 모듈이 채운다"
    brand = open(os.path.join(WEB, "..", "..", "..", "..", "docs", "brand", "generate.py"), encoding="utf-8").read()
    body = brand[brand.index("def svg_about_server("):brand.index("def find_chrome(")]
    assert "chip_server_about(*chip)" in body and "CHIP_SERVER)" not in body, "서버 About 배너 칩에 기술 이름(FastAPI·llama.cpp)을 넣지 않는다"
    assert 'TAGLINE_SERVER_KO = "바탕화면 위의 Live2D / VRM 캐릭터 · 대화와 목소리를 이 컴퓨터에서"' in brand
    assert '"about-server": render_about_server' in brand
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -k "about_tab_basic_view or s10_about_tab or about_banner" -q -p no:cacheprovider`
Expected: FAIL — `1 failed, 2 passed, 158 deselected`(`#about-version`·새 소개 줄·링크 이름·'라이선스' 카드·접기가 없다 — 옛 목록 검사 `test_s10_about_tab_lists_current_components`와 배너 검사는 통과한다)

- [ ] **Step 3: `index.html` — 정보 탭 구역**

Edit 도구, 위에서 아래 순서(정보 탭 구역 머리 주석 → 첫 카드 → 라이선스 카드 → 목록 카드를 접기로):

index.html — 정보 탭 머리 주석·첫 카드(이름과 버전·소개 줄):

바꾸기 전:
```html
    <!-- 정보 탭(About) — 정적 콘텐츠 (JS 모듈이 없는 유일한 탭이라 여기에 직접 둔다).
         외부 라이브러리/모델 목록은 requirements.txt·Core/manager/registry.py·Lib/ 기준으로 유지하고, 라이선스 표기는 저장소 루트
         THIRD_PARTY_NOTICES.md(구성요소별 버전·라이선스의 진본 — 서버·클라이언트 릴리스 zip에도 들어간다)와 맞춘다. -->
    <section id="tab-about" class="tab">
      <div class="card" style="text-align:center">
        <!-- 배너에 문구가 구워져 있어 언어별 이미지를 쓴다 — i18n.js localizeDom이 영어면 data-src-en으로 갈아 끼운다 -->
        <img src="img/openmascotai_about.png" data-src-en="img/openmascotai_about_en.png" alt="OpenMascotAI Server"
             style="width:640px;max-width:100%;margin:0 auto;display:block;border-radius:var(--radius)">
        <p style="margin:12px 0 0;font-size:14px;color:var(--muted)">
          <!-- 번역 스윕은 텍스트 노드 단위(i18n.js localizeDom) — 조각이 줄바꿈 없이 한 노드여야 키가 깔끔하다 -->
          Live2D / VRM 데스크톱 컴패니언 <b>OpenMascotAI</b>의 로컬 백엔드 — LLM 대화 · 음성인식(ASR) · 음성합성(TTS) · 감정 분석 · 화면 관찰 · 웹 검색(RAG)을 모두 로컬 GPU(Vulkan)에서 처리합니다.
```
바꾼 뒤:
```html
    <!-- 정보 탭(스펙 2026-10-13 control-panel-ui §4-8) — 정적 콘텐츠(JS 모듈이 없는 유일한 탭이라 여기에 직접 둔다). 위에서부터 배너·이름과 버전
         (#about-version — tabs/update.js가 채운다)·소개 한 줄(대화·목소리·감정 분석을 이 컴퓨터에서, 원하면 외부 서비스)·링크 넷(사용설명서·GitHub·
         새 버전 받기·문의), '라이선스' 요약과 접힌 '▸ 사용한 라이브러리와 모델'. 엔진·모델·패키지 이름은 그 접기 안에만 둔다(data-detail —
         기본 화면 글 검사 scripts/ui/collect_panel.py가 모으지 않는다). 목록은 requirements.txt·Core/manager/registry.py·Lib/ 기준으로
         유지하고, 라이선스 표기는 저장소 루트 THIRD_PARTY_NOTICES.md(구성요소별 버전·라이선스의 진본 — 서버·클라이언트 릴리스 zip에도
         들어간다)와 맞춘다. -->
    <section id="tab-about" class="tab">
      <div class="card" style="text-align:center">
        <!-- 배너에 문구가 구워져 있어 언어별 이미지를 쓴다 — i18n.js localizeDom이 영어면 data-src-en으로 갈아 끼운다(docs/brand/generate.py가 만든다) -->
        <img src="img/openmascotai_about.png" data-src-en="img/openmascotai_about_en.png" alt="OpenMascotAI Server"
             style="width:640px;max-width:100%;margin:0 auto;display:block;border-radius:var(--radius)">
        <p style="margin:12px 0 0;font-size:16px;font-weight:600">OpenMascotAI <span id="about-version" class="muted"></span></p>
        <p style="margin:6px 0 0;font-size:14px;color:var(--muted)">
          <!-- 번역 스윕은 텍스트 노드 단위(i18n.js localizeDom) — 문장이 줄바꿈 없이 한 노드여야 키가 깔끔하다 -->
          바탕화면 위의 Live2D / VRM 캐릭터를 위한 서버입니다. 대화·목소리·감정 분석을 이 컴퓨터에서 처리하고, 원하면 대화는 외부 서비스로 처리할 수도 있습니다.
```

index.html — 링크 이름(새 버전 받기·문의):

바꾸기 전:
```html
             style="font-size:18px;font-weight:600">Releases</a>
          <a href="mailto:jsm930602@gmail.com"
             style="font-size:18px;font-weight:600">E-Mail</a>
```
바꾼 뒤:
```html
             style="font-size:18px;font-weight:600">새 버전 받기</a>
          <a href="mailto:jsm930602@gmail.com"
             style="font-size:18px;font-weight:600">문의</a>
```

index.html — '라이선스' 카드 머리:

바꾸기 전:
```html
      <div class="card" style="text-align:center"
           title="상업적 허용, 대신 반드시 출처 표기 / 개발자를 위변조하여 표기 금지">
        <p style="font-size:16px;font-weight:600;margin:0">해당 프로젝트는 MIT 라이선스의 효과를 받습니다.</p>
```
바꾼 뒤:
```html
      <div class="card" id="about-license">
        <h3>라이선스</h3>
        <p style="margin:0;font-size:14px">OpenMascotAI는 MIT 라이선스로 공개합니다 — 상업적으로 써도 되지만, 출처(개발자 표기)는 바꾸지 말고 그대로 밝혀야 합니다.</p>
```

index.html — 목록 카드 → 접기 '사용한 라이브러리와 모델':

바꾸기 전:
```html
      </div>

      <div class="card" title="이 외에 다양한 프로젝트를 참고하였습니다.">
        <h3 style="font-size:14px">· 프로젝트에 사용된 외부 라이브러리 / 모델은 다음과 같습니다.</h3>

        <h4 style="font-size:13px;margin:12px 0 0;color:var(--muted)">AI 모델</h4>
        <ul style="margin:6px 0 0;padding-left:22px;font-size:14px;line-height:1.9">
          <li><a href="https://ai.google.dev/gemma?hl=ko" target="_blank" rel="noopener">Google / Gemma 4</a> — 대화·관찰·요약 LLM (QAT GGUF, Gemma 이용약관)</li>
          <li><a href="https://huggingface.co/MelissaJ/lucia_gemma4_31B_qat_gguf-GGUF" target="_blank" rel="noopener">MelissaJ / Lucia LoRA (Gemma 4)</a> — 루시아 페르소나 파인튜닝 LoRA (런타임 로드)</li>
          <li><a href="https://huggingface.co/ggml-org/Qwen3-ASR-0.6B-GGUF" target="_blank" rel="noopener">Qwen / Qwen3-ASR 0.6B · 1.7B</a> — 음성인식 (GGUF by ggml-org, Apache-2.0)</li>
          <li><a href="https://huggingface.co/MelissaJ/koelectra-emotion-7-emotion-base-onnx" target="_blank" rel="noopener">MelissaJ / koelectra-emotion-7-emotion-base-onnx</a> — 감정 분석 (7분류, ONNX, Apache-2.0)</li>
          <li><a href="https://github.com/monologg/KoELECTRA" target="_blank" rel="noopener">monologg / KoELECTRA</a> — 위 감정 분석 모델의 베이스 모델 (Apache-2.0)</li>
          <li><a href="https://huggingface.co/csukuangfj/speaker-embedding-models" target="_blank" rel="noopener">csukuangfj / speaker-embedding-models (3D-Speaker CAM++)</a> — 화자 인식 · 내 목소리만 듣기 (ONNX)</li>
          <li><a href="https://unsloth.ai" target="_blank" rel="noopener">Unsloth</a> — LoRA 파인튜닝 · QAT GGUF 배포본 (Apache-2.0)</li>
        </ul>

        <h4 style="font-size:13px;margin:14px 0 0;color:var(--muted)">추론 엔진 / 런타임</h4>
        <ul style="margin:6px 0 0;padding-left:22px;font-size:14px;line-height:1.9">
          <li><a href="https://github.com/ggml-org/llama.cpp" target="_blank" rel="noopener">ggml-org / llama.cpp</a> — LLM·ASR 추론 (프리빌드 Vulkan·CUDA llama-server, 최신 릴리스 자동 관리, MIT)</li>
          <li><a href="https://github.com/RVC-Boss/GPT-SoVITS" target="_blank" rel="noopener">RVC-Boss / GPT-SoVITS</a> — 감정별 음성합성 TTS (ONNX 포팅본 — 원본은 MIT)</li>
          <li><a href="https://onnxruntime.ai" target="_blank" rel="noopener">Microsoft / ONNX Runtime</a> — KoELECTRA·GPT-SoVITS 추론 (WebGPU/CPU, 전 GPU 벤더, MIT)</li>
          <li><a href="https://github.com/k2-fsa/sherpa-onnx" target="_blank" rel="noopener">k2-fsa / sherpa-onnx</a> — 화자 인식 임베딩 추론 (Apache-2.0)</li>
          <li><a href="https://ffmpeg.org" target="_blank" rel="noopener">FFmpeg</a> — TTS 오디오 변환·말 속도 (Windows용 ffmpeg.zip, GPL v3 이상)</li>
        </ul>

        <h4 style="font-size:13px;margin:14px 0 0;color:var(--muted)">서버 / 유틸리티</h4>
        <ul style="margin:6px 0 0;padding-left:22px;font-size:14px;line-height:1.9">
          <li><a href="https://fastapi.tiangolo.com" target="_blank" rel="noopener">FastAPI</a> · <a href="https://www.starlette.io" target="_blank" rel="noopener">Starlette</a> · <a href="https://www.uvicorn.org" target="_blank" rel="noopener">Uvicorn</a> — REST / WebSocket 서버 (MIT · BSD-3)</li>
          <li><a href="https://pywebview.flowrl.com" target="_blank" rel="noopener">pywebview</a> — 이 관리 UI의 네이티브 창 (BSD-3)</li>
          <li><a href="https://github.com/huggingface/tokenizers" target="_blank" rel="noopener">Hugging Face tokenizers</a> · <a href="https://github.com/huggingface/huggingface_hub" target="_blank" rel="noopener">huggingface_hub</a> — 토크나이저 · 모델 다운로드 (Apache-2.0)</li>
          <li><a href="https://github.com/deedy5/ddgs" target="_blank" rel="noopener">ddgs</a> — 웹 검색(RAG) · 여러 검색 엔진(위키백과·Grokipedia 먼저, Brave·DuckDuckGo·Google·Mojeek·Startpage·Yahoo 중 무작위) (MIT)</li>
          <li><a href="https://github.com/py-pdf/pypdf" target="_blank" rel="noopener">pypdf</a> — 자비스 파일 보기의 PDF 글 읽기 (BSD-3)</li>
          <li><a href="https://github.com/giampaolo/psutil" target="_blank" rel="noopener">psutil</a> · <a href="https://python-pillow.org" target="_blank" rel="noopener">Pillow</a> · <a href="https://www.python-httpx.org" target="_blank" rel="noopener">httpx</a> · <a href="https://requests.readthedocs.io" target="_blank" rel="noopener">requests</a> · <a href="https://pypi.org/project/nvidia-ml-py/" target="_blank" rel="noopener">nvidia-ml-py</a> — 프로세스/이미지/HTTP/GPU 유틸</li>
          <li>SQLite(파이썬 표준 라이브러리) — 대화 로그·설정 저장</li>
        </ul>
```
바꾼 뒤:
```html
        <!-- 엔진·모델·패키지 이름은 이 접기 안에만(data-detail — 기본 화면 글 검사가 보지 않는다). 펼침 표시는 공용 details.fold(style.css) -->
        <details class="fold" id="about-libs" data-detail>
          <summary>사용한 라이브러리와 모델</summary>
          <h4 style="font-size:13px;margin:12px 0 0;color:var(--muted)">AI 모델</h4>
          <ul style="margin:6px 0 0;padding-left:22px;font-size:14px;line-height:1.9">
            <li><a href="https://ai.google.dev/gemma?hl=ko" target="_blank" rel="noopener">Google / Gemma 4</a> — 대화·관찰·요약 LLM (QAT GGUF, Gemma 이용약관)</li>
            <li><a href="https://huggingface.co/MelissaJ/lucia_gemma4_31B_qat_gguf-GGUF" target="_blank" rel="noopener">MelissaJ / Lucia LoRA (Gemma 4)</a> — 루시아 페르소나 파인튜닝 LoRA (런타임 로드)</li>
            <li><a href="https://huggingface.co/ggml-org/Qwen3-ASR-0.6B-GGUF" target="_blank" rel="noopener">Qwen / Qwen3-ASR 0.6B · 1.7B</a> — 음성인식 (GGUF by ggml-org, Apache-2.0)</li>
            <li><a href="https://huggingface.co/MelissaJ/koelectra-emotion-7-emotion-base-onnx" target="_blank" rel="noopener">MelissaJ / koelectra-emotion-7-emotion-base-onnx</a> — 감정 분석 (7분류, ONNX, Apache-2.0)</li>
            <li><a href="https://github.com/monologg/KoELECTRA" target="_blank" rel="noopener">monologg / KoELECTRA</a> — 위 감정 분석 모델의 베이스 모델 (Apache-2.0)</li>
            <li><a href="https://huggingface.co/csukuangfj/speaker-embedding-models" target="_blank" rel="noopener">csukuangfj / speaker-embedding-models (3D-Speaker CAM++)</a> — 화자 인식 · 내 목소리만 듣기 (ONNX)</li>
            <li><a href="https://unsloth.ai" target="_blank" rel="noopener">Unsloth</a> — LoRA 파인튜닝 · QAT GGUF 배포본 (Apache-2.0)</li>
          </ul>

          <h4 style="font-size:13px;margin:14px 0 0;color:var(--muted)">추론 엔진 / 런타임</h4>
          <ul style="margin:6px 0 0;padding-left:22px;font-size:14px;line-height:1.9">
            <li><a href="https://github.com/ggml-org/llama.cpp" target="_blank" rel="noopener">ggml-org / llama.cpp</a> — LLM·ASR 추론 (프리빌드 Vulkan·CUDA llama-server, 최신 릴리스 자동 관리, MIT)</li>
            <li><a href="https://github.com/RVC-Boss/GPT-SoVITS" target="_blank" rel="noopener">RVC-Boss / GPT-SoVITS</a> — 감정별 음성합성 TTS (ONNX 포팅본 — 원본은 MIT)</li>
            <li><a href="https://onnxruntime.ai" target="_blank" rel="noopener">Microsoft / ONNX Runtime</a> — KoELECTRA·GPT-SoVITS 추론 (WebGPU/CPU, 전 GPU 벤더, MIT)</li>
            <li><a href="https://github.com/k2-fsa/sherpa-onnx" target="_blank" rel="noopener">k2-fsa / sherpa-onnx</a> — 화자 인식 임베딩 추론 (Apache-2.0)</li>
            <li><a href="https://ffmpeg.org" target="_blank" rel="noopener">FFmpeg</a> — TTS 오디오 변환·말 속도 (Windows용 ffmpeg.zip, GPL v3 이상)</li>
          </ul>

          <h4 style="font-size:13px;margin:14px 0 0;color:var(--muted)">서버 / 유틸리티</h4>
          <ul style="margin:6px 0 0;padding-left:22px;font-size:14px;line-height:1.9">
            <li><a href="https://fastapi.tiangolo.com" target="_blank" rel="noopener">FastAPI</a> · <a href="https://www.starlette.io" target="_blank" rel="noopener">Starlette</a> · <a href="https://www.uvicorn.org" target="_blank" rel="noopener">Uvicorn</a> — REST / WebSocket 서버 (MIT · BSD-3)</li>
            <li><a href="https://pywebview.flowrl.com" target="_blank" rel="noopener">pywebview</a> — 이 관리 UI의 네이티브 창 (BSD-3)</li>
            <li><a href="https://github.com/huggingface/tokenizers" target="_blank" rel="noopener">Hugging Face tokenizers</a> · <a href="https://github.com/huggingface/huggingface_hub" target="_blank" rel="noopener">huggingface_hub</a> — 토크나이저 · 모델 다운로드 (Apache-2.0)</li>
            <li><a href="https://github.com/deedy5/ddgs" target="_blank" rel="noopener">ddgs</a> — 웹 검색(RAG) · 여러 검색 엔진(위키백과·Grokipedia 먼저, Brave·DuckDuckGo·Google·Mojeek·Startpage·Yahoo 중 무작위) (MIT)</li>
            <li><a href="https://github.com/py-pdf/pypdf" target="_blank" rel="noopener">pypdf</a> — 자비스 파일 보기의 PDF 글 읽기 (BSD-3)</li>
            <li><a href="https://github.com/giampaolo/psutil" target="_blank" rel="noopener">psutil</a> · <a href="https://python-pillow.org" target="_blank" rel="noopener">Pillow</a> · <a href="https://www.python-httpx.org" target="_blank" rel="noopener">httpx</a> · <a href="https://requests.readthedocs.io" target="_blank" rel="noopener">requests</a> · <a href="https://pypi.org/project/nvidia-ml-py/" target="_blank" rel="noopener">nvidia-ml-py</a> — 프로세스/이미지/HTTP/GPU 유틸</li>
            <li>SQLite(파이썬 표준 라이브러리) — 대화 로그·설정 저장</li>
          </ul>
          <p style="margin:12px 0 0;font-size:13px;color:var(--muted)">이 외에 다양한 프로젝트를 참고하였습니다.</p>
        </details>
```


- [ ] **Step 4: `docs/brand/generate.py` — 서버 About 배너 문구와 `about-server` 모드**

Edit 도구, 위에서 아래 순서:

generate.py — 독스트링 사용법:

바꾸기 전:
```python
    python docs/brand/generate.py             # 전체
    python docs/brand/generate.py about-en    # About 배너 영어판만(기존 PNG는 그대로)
```
바꾼 뒤:
```python
    python docs/brand/generate.py               # 전체
    python docs/brand/generate.py about-en      # About 배너 영어판만(기존 PNG는 그대로)
    python docs/brand/generate.py about-server  # 서버 About 배너만(한국어·영어 — 관리 패널 정보 탭)
```

generate.py — `TAGLINE_EN` 뒤에 서버 배너 슬로건·칩:

바꾸기 전:
```python
TAGLINE_EN = "Live2D / VRM desktop companion · all AI inference on your local GPU"
```
바꾼 뒤:
```python
TAGLINE_EN = "Live2D / VRM desktop companion · all AI inference on your local GPU"
# 서버 About 배너(관리 패널 정보 탭 — 기본 화면, 스펙 2026-10-13 control-panel-ui §4-8)의 슬로건과 칩: 개발 용어(GPU·FastAPI·llama.cpp)를 쓰지
# 않고, 대화는 외부 서비스로도 할 수 있으니 "모든 AI 추론은 로컬"이라 하지 않는다(정보 탭 소개 줄과 같은 뜻). README 히어로·클라 배너는 그대로.
TAGLINE_SERVER_KO = "바탕화면 위의 Live2D / VRM 캐릭터 · 대화와 목소리를 이 컴퓨터에서"
TAGLINE_SERVER_EN = "Live2D / VRM desktop companion · chat and voice on this computer"
CHIP_SERVER_KO = ("서버", "관리 패널")
CHIP_SERVER_EN = ("Server", "control panel")
```

generate.py — `svg_about_server`(새 `chip_server_about`):

바꾸기 전:
```python
def svg_about_server(tagline: str = TAGLINE_KO) -> str:
    """서버 About me 배너: 배경 = --panel(#1E2128, .card 배경), Server 칩만."""
    return svg_banner(DARK_TILE, CHIP_SERVER, tagline)
```
바꾼 뒤:
```python
def chip_server_about(name: str, sub: str) -> str:
    """서버 About 배너의 칩 — 서버 아이콘 + 이름(밝게) · 하는 일(흐리게). 기술 이름(FastAPI·llama.cpp)은 넣지 않는다."""
    return (f'<g transform="scale(0.22)"><rect width="256" height="256" rx="58" fill="#262A33"/>'
            f'<path d="{BUBBLE}" fill="none" stroke="{BLUE}" stroke-width="14" stroke-linejoin="round"/>{EYES.format(c=BLUE)}</g>'
            f'<text x="72" y="38" font-family="{FONT}" font-size="24" fill="{TEXT}">{name} <tspan fill="{MUTED}">· {sub}</tspan></text>')


def svg_about_server(tagline: str = TAGLINE_SERVER_KO, chip: tuple = CHIP_SERVER_KO) -> str:
    """서버 About 배너(관리 패널 정보 탭): 배경 = --panel(#1E2128, .card 배경), 서버 칩만(기술 이름 없이)."""
    return svg_banner(DARK_TILE, chip_server_about(*chip), tagline)
```

generate.py — `render_about_en`의 서버 영어판·새 `render_about_server`:

바꾸기 전:
```python
    (BRAND / "about-server-en.svg").write_text(svg_about_server(TAGLINE_EN), encoding="utf-8")
    render(svg_about_client(TAGLINE_EN), 1280, 400, CLIENT_LOC_DIR / "openmascotai_about_en.png", chrome)
    render(svg_about_server(TAGLINE_EN), 1280, 400, SERVER_DIR / "openmascotai_about_en.png", chrome)
```
바꾼 뒤:
```python
    (BRAND / "about-server-en.svg").write_text(svg_about_server(TAGLINE_SERVER_EN, CHIP_SERVER_EN), encoding="utf-8")
    render(svg_about_client(TAGLINE_EN), 1280, 400, CLIENT_LOC_DIR / "openmascotai_about_en.png", chrome)
    render(svg_about_server(TAGLINE_SERVER_EN, CHIP_SERVER_EN), 1280, 400, SERVER_DIR / "openmascotai_about_en.png", chrome)


def render_about_server(chrome: str) -> None:
    """서버 About 배너만(한국어·영어) — 관리 패널 정보 탭(web/img). 클라 배너·히어로·아이콘은 건드리지 않는다."""
    (BRAND / "about-server.svg").write_text(svg_about_server(), encoding="utf-8")
    (BRAND / "about-server-en.svg").write_text(svg_about_server(TAGLINE_SERVER_EN, CHIP_SERVER_EN), encoding="utf-8")
    render(svg_about_server(), 1280, 400, SERVER_DIR / "openmascotai_about.png", chrome)
    render(svg_about_server(TAGLINE_SERVER_EN, CHIP_SERVER_EN), 1280, 400, SERVER_DIR / "openmascotai_about_en.png", chrome)
```

generate.py — `main`(모드 표):

바꾸기 전:
```python
        if sys.argv[1] != "about-en":
            sys.exit("사용법: generate.py [about-en]")
        render_about_en(find_chrome())
```
바꾼 뒤:
```python
        modes = {"about-en": render_about_en, "about-server": render_about_server}
        if sys.argv[1] not in modes:
            sys.exit("사용법: generate.py [about-en | about-server]")
        modes[sys.argv[1]](find_chrome())
```


- [ ] **Step 5: 서버 About 배너 다시 뽑기**

Chrome(또는 Edge)과 Pillow가 있어야 한다(이 PC에는 있다 — `C:\Program Files\Google\Chrome\Application\chrome.exe`, ProjectLucia의 Pillow). 저장소 루트에서:

Run(저장소 루트): `$PY docs/brand/generate.py about-server`

Expected: `OK`. 그다음 두 그림을 열어 본다 — 1280×400, 한국어판 슬로건 "바탕화면 위의 Live2D / VRM 캐릭터 · 대화와 목소리를 이 컴퓨터에서"와 칩 "서버 · 관리 패널", 영어판 "Live2D / VRM desktop companion · chat and voice on this computer"와 "Server · control panel"(글자가 오른쪽 끝에서 잘리지 않는다). `git status --short`에 `Ui/web/img/openmascotai_about.png`·`openmascotai_about_en.png`·`docs/brand/about-server.svg`·`about-server-en.svg` 넷이 바뀐 것으로 보인다(SVG는 생성기가 CRLF로 쓰지만 `.gitattributes`가 LF로 맞춘다). 다른 그림(클라 배너·히어로·아이콘)은 바뀌지 않아야 한다.

- [ ] **Step 6: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5d_task5.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "OpenMascotAI는 MIT 라이선스로 공개합니다 — 상업적으로 써도 되지만, 출처(개발자 표기)는 바꾸지 말고 그대로 밝혀야 합니다.",
    "ctx": "",
    "en": "OpenMascotAI is released under the MIT License - you may use it commercially, but you must keep the credit (the developer's name) as it is."
  },
  {
    "ko": "라이선스",
    "ctx": "",
    "en": "License"
  },
  {
    "ko": "문의",
    "ctx": "",
    "en": "Contact"
  },
  {
    "ko": "바탕화면 위의 Live2D / VRM 캐릭터를 위한 서버입니다. 대화·목소리·감정 분석을 이 컴퓨터에서 처리하고, 원하면 대화는 외부 서비스로 처리할 수도 있습니다.",
    "ctx": "",
    "en": "The server for your Live2D / VRM desktop character. Chat, voice and emotion analysis run on this computer, and if you like, the chat can run on an external service instead."
  },
  {
    "ko": "사용한 라이브러리와 모델",
    "ctx": "",
    "en": "Libraries and models used"
  },
  {
    "ko": "새 버전 받기",
    "ctx": "",
    "en": "Get the new version"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 7: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `170 passed`(웹 계약 161·문구 게이트 9)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/index.html docs/brand/generate.py docs/brand/about-server.svg docs/brand/about-server-en.svg OpenMascotAI_Server/Ui/web/img/openmascotai_about.png OpenMascotAI_Server/Ui/web/img/openmascotai_about_en.png OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 정보 탭 기본 화면 — 이름·버전·소개 줄(대화·목소리·감정 분석을 이 컴퓨터에서, 원하면 외부 서비스)·링크 넷(사용설명서·GitHub·새 버전 받기·문의), '라이선스' 요약, 엔진·모델 이름은 접힌 '▸ 사용한 라이브러리와 모델'(data-detail), 서버 About 배너 문구도 개발 용어 없이

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 6: 마무리 — 세 탭 기본 화면 문구 게이트(배너 문구 포함), 숨긴 값 알림이 없는 탭 고정, 스타일 주석, 화면 확인·수집기

남은 것: ① 브라우저 수집기(`scripts/ui/collect_panel.py`)는 CI에서 못 돌린다 — 5a~5c처럼 세 탭의 고정 문구를 서버 테스트 게이트(`tests/manager/test_basic_view_copy.py`)로도 지킨다: 데이터 탭 모듈 넷(카드 결과 줄 공용 포함)과 업데이트 탭은 통째로(고급 '데이터 파일'·'마지막 적용 기록' 글도 금지어 없이 썼다), 정보 탭은 `index.html`의 `#tab-about` 가운데 '▸ 사용한 라이브러리와 모델' 접기 앞까지(번역 추출기와 같은 규칙 — 풍선 도움말 `title`은 뺀다), 그리고 배너에 구워 넣는 서버 About 배너 문구(`docs/brand/generate.py` — 수집기가 이미지 속 글은 못 읽는다). 고급 '개발자 도구'(`tabs/sql/browser.js`)는 표·열 이름을 그대로 두는 개발자 도구라 뺀다. ② 숨긴 값 알림(스펙 §4 공통·§7): 세 탭에는 서버 설정 칸이 없다 — 자동 백업의 켜기·보관 개수는 서버 설정(`SETTING_APPLY`)이 아니라 바로 저장되는 관리 패널 값(`data/ui_prefs.json`)이고 고급 카드들은 설정 값이 아니라 `data-level="advanced"` 표시뿐이다 → 알림이 뜨지 않음을 계약 테스트로 고정한다(설정 칸이 새로 생기면 먼저 알리고, 그 키의 알림 이름 `NOTICE_NAMES`는 5a의 드리프트 테스트가 요구한다). ③ 스타일 시트 머리·구역 주석.

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (머리 주석, '대화 내보내기'·진행 막대 구역 주석)
- Test: `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`(끝에 덧붙이기), `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`(끝에 덧붙이기)

- [ ] **Step 1: 세 탭 문구 게이트와 숨긴 값 알림 고정 테스트 덧붙이기**

`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` 끝에 덧붙인다(Edit 도구 — `WEB_JS`·`SCAN`·`GATE`·`TERMS`·`_check`·`REPO_DIR`은 이 파일에 이미 있다):

test_basic_view_copy.py 끝에 덧붙인다:

```python


# ── 웹 데이터·업데이트·정보 탭(스펙 2026-10-13 control-panel-ui §4-7·§4-8·§9-1) — 기본 화면 문구 ─────────────────────────────────────
# 데이터 탭 모듈(카드 결과 줄 공용 lines.js 포함)과 업데이트 탭 모듈은 통째로 본다 — 고급 카드('데이터 파일'·'마지막 적용 기록')도 금지어 없이
# 썼다. 고급 '개발자 도구 — 데이터 표 직접 편집'(tabs/sql/browser.js)은 표·열 이름(logs·PK·NULL)을 그대로 두는 개발자 도구라 뺀다(공통 설계
# §4-1). 정보 탭은 정적 HTML(index.html)의 #tab-about 가운데 '▸ 사용한 라이브러리와 모델' 접기(data-detail — 엔진·모델·패키지 이름) 앞까지를
# 번역 추출기와 같은 규칙(i18n_scan.scan_html_texts)으로 보고 풍선 도움말(title)은 뺀다. 정보 탭 배너 이미지에 구워 넣는 서버 About 배너의
# 슬로건·칩(docs/brand/generate.py)도 본다 — 수집기는 이미지 속 글을 못 읽는다.
DATA_UPDATE_WEB_FILES = ("tabs/sql.js", "tabs/sql/lines.js", "tabs/sql/auto_backup.js", "tabs/sql/chat_export.js", "tabs/update.js")
_HTML_TITLE = re.compile(r'\stitle="[^"]*"')


def test_data_update_about_tab_strings_have_no_dev_terms():
    """데이터·업데이트·정보 탭(스펙 2026-10-13 control-panel-ui §4-7·§4-8)의 기본 화면 문구에 금지어가 없다 — 한국어·영어. 문구를 고치며 개발
    용어(DB·SQLite·GitHub Release·zip·GPU·Vulkan·LLM·메인 서버 등)가 다시 들어오면 실패한다."""
    problems = []
    for rel in DATA_UPDATE_WEB_FILES:
        scan = SCAN.scan_js(f"OpenMascotAI_Server/Ui/web/js/{rel}", (WEB_JS / rel).read_text(encoding="utf-8"))
        keys = sorted({key.ko for key in scan.keys})
        assert keys, f"{rel}: 고정 문구를 하나도 못 찾음 — 경로·추출 규칙 확인"
        problems += [p for k in keys for p in _check(f"web/{rel}", k)]
    html = (SERVER_DIR / "Ui" / "web" / "index.html").read_text(encoding="utf-8")
    start = html.index('<section id="tab-about"')
    basic = _HTML_TITLE.sub("", html[start:html.index('<details class="fold" id="about-libs" data-detail>', start)])
    texts = sorted({text for _, text in SCAN.scan_html_texts(basic)})
    assert "라이선스" in texts and len(texts) >= 6, f"정보 탭 기본 화면 글을 못 찾음 — {texts}"
    problems += [p for k in texts for p in _check("web/index.html#tab-about", k)]
    brand = (REPO_DIR / "docs" / "brand" / "generate.py").read_text(encoding="utf-8")
    for name, lang in (("TAGLINE_SERVER_KO", "ko"), ("TAGLINE_SERVER_EN", "en"), ("CHIP_SERVER_KO", "ko"), ("CHIP_SERVER_EN", "en")):
        m = re.search(r"^%s = (.+)$" % name, brand, re.M)
        assert m, f"generate.py: {name} 없음"
        for text in re.findall(r'"([^"]*)"', m.group(1)):
            found = GATE.find_violations(text, lang, TERMS, f"docs/brand/generate.py:{name}")
            problems += [GATE.format_violation(v) for v in found]
    assert not problems, "\n".join(problems)
```


`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구 — `_setting_marks`·`_index_html`은 이 파일의 도우미):

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_data_update_about_tabs_hold_no_setting_fields():
    """숨긴 값 알림(스펙 2026-10-13 control-panel-ui §4 공통·§7)은 데이터·업데이트·정보 탭에 뜨지 않는다 — 세 탭에는 서버 설정 칸(levels.js
    settingAttrs 표시)이 없다: 자동 백업의 켜기·보관 개수는 서버 설정(SETTING_APPLY)이 아니라 바로 저장되는 관리 패널 값(data/ui_prefs.json —
    '바로 저장' 표시)이고, 고급 화면의 '데이터 파일'·'개발자 도구'·'마지막 적용 기록'은 설정 값이 아니라 data-level="advanced" 표시뿐이다.
    데이터 표에서 고치는 설정(serverSettings)은 칸이 아니라 표라 알림 대상이 아니다. 세 탭에 설정 칸이 새로 생기면 이 검사가 먼저 알리고,
    고급 키의 알림 이름(hidden_values.js NOTICE_NAMES)은 test_hidden_values_notice_names_every_advanced_field가 요구한다."""
    marks = _setting_marks()
    for rel in ("tabs/sql.js", "tabs/sql/lines.js", "tabs/sql/auto_backup.js", "tabs/sql/chat_export.js", "tabs/sql/browser.js",
                "tabs/update.js"):
        assert rel not in marks, f"{rel}: 설정 칸이 생겼다 — 기본/고급 단계와 숨긴 값 알림 이름을 정한다"
        assert "data-setting" not in _read(rel)
    html = _index_html()
    start = html.index('<section id="tab-about"')
    assert "data-setting" not in html[start:html.index("</section>", start)]
    assert '<div class="card" id="sql-file-card" data-level="advanced">' in _read("tabs/sql.js")
    assert '<div class="card" id="sql-dev-card" data-level="advanced">' in _read("tabs/sql/browser.js")
    assert '<div class="card" id="upd-last-card" data-level="advanced">' in _read("tabs/update.js")
```


이 둘은 Task 1~5가 이미 맞춰 두었으므로 지금 통과해야 한다 — 실패하면 그 문구·칸을 고친다(목록에서 빼지 않는다).

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_basic_view_copy.py tests/manager/test_web_ui_static.py -k "data_update_about_tab_strings or hold_no_setting_fields" -q -p no:cacheprovider`
Expected: PASS — `2 passed, 170 deselected`

- [ ] **Step 2: 게이트가 잡는지 확인(일부러 넣었다가 되돌리기)**

`OpenMascotAI_Server/Ui/web/js/tabs/sql.js`의 까닭 줄 상수에 금지어를 잠깐 넣는다(Edit 도구):

바꾸기 전:
```js
const GATE_TEXT = "서버가 켜져 있으면 되돌릴 수 없습니다 — 먼저 서버를 멈추세요"; // loc-key
```
바꾼 뒤:
```js
const GATE_TEXT = "서버가 켜져 있으면 되돌릴 수 없습니다 — 먼저 메인 서버를 멈추세요"; // loc-key
```

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_basic_view_copy.py -k "data_update_about_tab_strings" -q -p no:cacheprovider`
Expected: FAIL — `1 failed, 9 deselected` — 실패 줄에 `web/tabs/sql.js [ko] g-server-names-ko: '메인 서버'`와 `[en] 번역 없음: '서버가 켜져 있으면 되돌릴 수 없습니다 — 먼저 메인 서버를 멈추세요'`.

곧바로 되돌린다(Edit 도구):

바꾸기 전:
```js
const GATE_TEXT = "서버가 켜져 있으면 되돌릴 수 없습니다 — 먼저 메인 서버를 멈추세요"; // loc-key
```
바꾼 뒤:
```js
const GATE_TEXT = "서버가 켜져 있으면 되돌릴 수 없습니다 — 먼저 서버를 멈추세요"; // loc-key
```

`git diff --stat OpenMascotAI_Server/Ui/web/js/tabs/sql.js`가 아무것도 보이지 않아야 한다(되돌렸다 — Task 3 커밋 그대로).

- [ ] **Step 3: 스타일 시트 주석**

`OpenMascotAI_Server/Ui/web/css/style.css`(Edit 도구, 위에서 아래 순서 — 머리 주석의 구역 목록에 `.is-blocked`와 5d 줄, '대화 내보내기' 구역 이름 'DB 탭' → '데이터 탭', 진행 막대 주석에 업데이트 탭):

style.css — 머리 주석(구역 목록):

바꾸기 전:
```css
   공통 컴포넌트(카드·버튼·바쁜 버튼 .is-busy·폼·진행 바) → 탭별 요소('기록·진단' GPU 사용량·로그 창·DB 그리드·상태색) → 모달·파일 선택기 →
```
바꾼 뒤:
```css
   공통 컴포넌트(카드·버튼·바쁜 버튼 .is-busy·지금은 누를 수 없는 버튼 .is-blocked·폼·진행 바) → 탭별 요소('기록·진단' GPU 사용량·로그 창·
   데이터 표 그리드·상태색) → 모달·파일 선택기 →
```

style.css — 머리 주석(5d 줄):

바꾸기 전:
```css
   '초기화' 카드·'지금 대화' 표시).
```
바꾼 뒤:
```css
   '초기화' 카드·'지금 대화' 표시).
   탭별 기본 화면 5d(데이터·업데이트·정보)는 새 규칙 없이 공용 모양을 쓴다 — 빨간 '초기화' 카드(.danger-card), '바로 저장'(.save-badge), 업데이트
   진행 막대(.lib-bar — 크기를 모르면 흐르는 띠), 정보 탭 접기(details.fold); 새 규칙은 공통 컴포넌트의 .is-blocked 하나다.
```

style.css — '대화 내보내기' 구역 주석:

바꾸기 전:
```css
/* DB 탭 대화 내보내기 기간(sql/chat_export.js, F9) — 시작 ~ 끝을 한 줄로. 카드 아래 주의 한 줄은 노랑 */
```
바꾼 뒤:
```css
/* 데이터 탭 대화 내보내기 기간(sql/chat_export.js, F9) — 시작 ~ 끝을 한 줄로. 카드 아래 주의 한 줄은 노랑(개발자 도구 카드의 경고 줄도) */
```

style.css — 진행 막대 주석(`.lib-bar:indeterminate` 위):

바꾸기 전:
```css
/* 전체 크기를 모르는 동안(목록 조회·압축 풀기 — 값 없는 막대)은 빈 막대(0%)와 헷갈리지 않게 밝은 띠가 흐른다. 움직임 줄이기를 켠 화면은 멈춘 빗금 */
```
바꾼 뒤:
```css
/* 전체 크기를 모르는 동안(목록 조회·압축 풀기 — 값 없는 막대)은 빈 막대(0%)와 헷갈리지 않게 밝은 띠가 흐른다. 움직임 줄이기를 켠 화면은 멈춘 빗금.
   업데이트 탭의 진행 막대(tabs/update.js #upd-bar)도 같은 모양을 쓴다(5d) */
```


- [ ] **Step 4: 테스트 전체(웹 계약·문구 게이트·번역·관련 서버 테스트)**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `172 passed`(웹 계약 162·문구 게이트 10)

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_db_service.py tests/manager/test_chat_export.py tests/manager/test_routes_maintenance.py tests/manager/test_manager_app.py tests/manager/test_update_service.py tests/manager/test_db_health.py -q -p no:cacheprovider`
Expected: PASS

Run(저장소 루트): `$PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider`
Expected: PASS(번역 게이트 44개 포함, playwright가 없는 환경이라 1개 건너뜀)

서버 테스트 전체는 CPU를 오래 쓰므로(이 PC의 멈춤 이력) 이 단계의 커밋 뒤 한 번만, 다른 무거운 작업이 없을 때 돌린다: `$PY -m pytest -q -p no:cacheprovider -x`(`OpenMascotAI_Server` 폴더) — 실패가 있으면 이 계획이 고친 파일과 관련된 것인지 먼저 본다.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/tests/manager/test_basic_view_copy.py OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "test(web): 데이터·업데이트·정보 탭 기본 화면 문구 금지어 게이트(한국어·영어, 서버 About 배너 문구 포함)와 설정 칸 없는 탭 고정, 스타일 시트 주석

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

- [ ] **Step 6: 관리 서버를 새 코드로 띄워 세 탭 확인**

실제 관리 패널(`openmascotai.py`, 3990~4009)과 겹치지 않게 **3986** 포트를 쓴다. 먼저 비어 있는지 본다(PowerShell): `Get-NetTCPConnection -LocalPort 3986 -State Listen -ErrorAction SilentlyContinue` — 결과가 없어야 한다. 기동 점검을 끈 확인용 실행기를 저장소 밖(자기 스크래치 폴더)에 Write 도구로 만든다(5c Task 5의 것과 같고 기본 포트만 다르다). **끌 때는 띄울 때 받은 프로세스 번호(PID)만 쓴다** — 다른 작업도 같은 이름(`probe_run_manager.py`)의 실행기를 띄우므로 스크립트 이름으로 골라 끄면 남의 확인 서버까지 꺼진다.

`<스크래치 폴더>/probe_run_manager.py`:

```python
# 확인용 관리 서버 — scripts/docs/run_manager.py와 같지만(HTTP만, 창 없음) 기동 점검(데이터 자동 백업·서버 자동 시작·
# 업데이트 확인)을 끈다(run_startup_checks=False) — 화면만 보는 확인이라 data/에 아무것도 쓰지 않고 서버도 켜지 않는다.
# 사용: python probe_run_manager.py --port 3986
import argparse
import sys

sys.path.insert(0, "C:/Users/RPIO_DEV_EX/Documents/GitHub/OpenMascotAI/scripts/docs")
import run_manager as rm  # 가져오는 순간 작업 폴더·sys.path·FFmpeg 경로가 run_manager.py와 똑같이 맞춰진다


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--port", type=int, default=3986)
    args = parser.parse_args()
    rm.uvicorn.run(rm.create_app(run_startup_checks=False), host="127.0.0.1", port=args.port, log_level="warning")


if __name__ == "__main__":
    main()
```

Run(PowerShell — 띄우고 PID를 적어 둔다):
`$probe = Start-Process -FilePath "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe" -ArgumentList "<스크래치 폴더>/probe_run_manager.py", "--port", "3986" -WindowStyle Hidden -PassThru; $probe.Id`
몇 초 뒤 `Get-NetTCPConnection -LocalPort 3986 -State Listen -ErrorAction SilentlyContinue | Select-Object OwningProcess`에 그 PID가 보이면 준비됐다.

브라우저로 확인한다(개발자 도구 콘솔을 열어 둔다). **이 서버는 실제 데이터를 쓴다 — 작업 환경의 '개인정보' 줄에 적은 버튼은 누르지 않는다**(동작은 계획을 검증할 때 스크래치 복사본에서 가짜 응답으로 확인했다 — 아래 검증 기록). 칸을 만졌으면 끝에 [변경 취소]로 되돌린다.
- `http://127.0.0.1:3986/?view=simple&lang=ko` — 데이터 탭: '백업'([지금 백업 파일 만들기]·[백업에서 되돌리기] — 서버가 꺼져 있으면 까닭 줄 없이 누를 수 있는 모양·안내 두 줄) / '자동 백업'(제목 옆 '바로 저장'·하루 한 번·보관 개수 N 개·"가장 최근: … · N개 보관 중"(자동 백업이 하나도 없으면 "아직 자동 백업이 없습니다")·[폴더 열기]의 풍선 도움말에 폴더 경로) / '대화 내보내기'(그대로 + 노란 경고) / 빨간 '초기화'(두 줄 안내·[대화 기록 모두 지우기]·[서버 설정 처음으로]·"지우기 전에 자동으로 백업합니다."). 업데이트 탭: '서버 업데이트'(지금 버전·최신 버전 "아직 확인하지 않았습니다 — [새 버전 확인]을 누르세요"(기동 점검을 껐으므로)·[새 버전 확인]·[지금 업데이트](꺼짐)·안내 한 줄), 진행 카드는 보이지 않는다. 정보 탭: 새 배너(서버 · 관리 패널)·"OpenMascotAI v…"·소개 한 줄·링크 넷·'라이선스'·접힌 '▸ 사용한 라이브러리와 모델'(누르면 펼쳐지고 엔진·모델 목록). 'DB'·'SQLite'·'메인 서버'·'GitHub Release'·'zip'·'GPU'·'Vulkan'·'LLM'·'About Me'는 기본 화면에 보이지 않는다.
- `http://127.0.0.1:3986/?view=simple&lang=en` — 같은 화면이 영어로(Backup · Create a backup file now · Restore from backup · Automatic backup · Saves instantly · Open folder · Export conversation · Reset · Delete all chat history · Reset server settings · Server update · Check for updates · Update now · License · Libraries and models used · Get the new version · Contact).
- `http://127.0.0.1:3986/?view=advanced` — 데이터 탭 아래에 '데이터 파일'(위치·"열 수 있습니다")과 '개발자 도구 — 데이터 표 직접 편집'(노란 경고 한 줄·표 — 초기화 두 버튼은 없다), 업데이트 탭에 '마지막 적용 기록'. 세 탭 아래에 숨긴 값 알림 줄은 없다.
- 홈에 데이터 열기 실패 카드가 보이면(데이터 파일이 망가진 경우만) [데이터로 가기]가 데이터 탭을 열고 첫 제목('백업')에 초점이 간다.

- [ ] **Step 7: 금지어 0건 확인(수집기)**

Run(저장소 루트 — uv 경로는 작업 환경 참고. 이 PC의 크로미움(1243)과 맞는 playwright를 고정한다):
`uv run --quiet --offline --with "playwright==1.63.0" python scripts/ui/collect_panel.py --base-url http://127.0.0.1:3986 --out .superpowers/ui-audit/after-5d.json`

Expected: 종료 코드 0 — 패널 전체 기본 보기(한국어·영어)에 금지어 0건(5c 끝은 정보 80·데이터 14건이 남아 종료 코드 1이었다). 2(`수집 실패 (…)`)면 3986 서버가 떠 있고 첫 화면이 다 그려지는지 확인해 한 번 더, 그래도 2면 멈추고 그 줄을 보고한다. 세 탭에서 글을 모았는지도 본다:
`$PY -c "import json,collections,sys; sys.path.insert(0,'scripts/ui'); import check_simple_view as c; items=json.load(open('.superpowers/ui-audit/after-5d.json',encoding='utf-8')); vs=c.check_items(items,c.load_terms()); print('violations', len(vs)); n=collections.Counter(i['where'] for i in items); print('sql', n['tab/sql'], 'update', n['tab/update'], 'about', n['tab/about'])"`
Expected: `violations 0`, 둘째 줄의 세 수가 모두 0보다 크다(한국어·영어 합). 보고에 5c 끝 기준치(정보 80·데이터 14·업데이트 0)와 나란히 적는다.

- [ ] **Step 8: 관리 서버 끄기**

Step 6에서 적은 PID만 끈다(PowerShell): `Stop-Process -Id <Step 6의 PID> -Force -Confirm:$false`.
PID를 잃었으면 명령 줄에 **자기 스크래치 폴더 경로**와 `--port 3986`이 모두 든 프로세스만 확인한 뒤 그 번호를 끈다 — `Get-CimInstance Win32_Process -Filter "Name='python.exe'" | Where-Object { $_.CommandLine -like '*<스크래치 폴더>*probe_run_manager.py*--port*3986*' } | Select-Object ProcessId, CommandLine`. 스크립트 이름만으로 고르지 않는다.
그 뒤 `Get-NetTCPConnection -LocalPort 3986 -State Listen -ErrorAction SilentlyContinue` 결과가 없어야 한다.


---
## 이 계획에서 정한 것(스펙이 정하지 않은 부분)

- **Task 나눔(6개)**: 서버 문구·끝점(Task 1) → 데이터 탭 하위 카드(결과 줄 공용·자동 백업·대화 내보내기, Task 2) → 데이터 탭 몸통(백업·되돌리기 게이트·초기화·고급 둘, Task 3) → 업데이트 탭(Task 4) → 정보 탭과 배너(Task 5) → 게이트·마무리·확인(Task 6). 10개를 넘지 않아 계획을 나누지 않았다.
- **[폴더 열기]의 새 끝점**: 스펙 §4-7의 "N개 보관 중 [폴더 열기]"를 위해 `POST /api/backup/open-folder`를 새로 둔다 — 열 폴더는 서버가 정하고(`auto_backup.backups_dir()`, 본문을 읽지 않아 다른 경로를 열 수 없다) 파일 관리자는 대화 모델 탭 [모델 폴더 열기]와 같은 `browse.open_folder`. 실패는 500 + 쉬운 사유("… 서버 폴더의 data/backups를 직접 열어 보세요")·원문. 폴더 경로는 버튼 풍선 도움말.
- **되돌리기 게이트**: 판정은 홈·캐릭터 탭과 같은 `service_state.serverBusy`(서버 `run_while_idle`의 '떠 있는 프로세스가 없을 때'와 같은 뜻 — 5c 최종 검토 메모). 램프가 못 본 프로세스는 서버 거절로만 알 수 있어 거절에 `code: "server_running"`을 새로 싣고(Task 1), 그 거절을 받으면 깨끗이 멈춘 상태 프레임(`cleanStop`)이나 [서버 잠시 멈추기] 성공까지 막아 둔다. 막힌 모양은 새 `busy.js` `setBlocked`(aria-disabled + `.is-blocked` — 스펙 "aria-disabled + 까닭 한 줄", 포커스가 남는다; 캐릭터 탭 [컨셉 만들기]는 5c대로 `disabled`), 까닭 줄은 막혔을 때만 `aria-describedby`. 막힌 버튼을 누르면 까닭을 되풀이하지 않고 할 일 한 줄("먼저 [서버 잠시 멈추기]를 누르세요 — …"). [서버 잠시 멈추기]는 캐릭터 탭 5c와 같은 이름·동작(`POST /api/server/stop` 직접 — 탭 모듈끼리 import하지 않는다), 멈춘 뒤 포커스는 [백업에서 되돌리기], 멈춘 결과 줄과(이 버튼으로 멈췄을 때만) 되돌린 뒤 줄에 "홈에서 [시작]"(다시 켜는 길 — 대신 켜 주지는 않는다).
- **되돌리기 버튼 색**: 예전 빨간 [DB 가져오기(복원)]은 보통 버튼으로 — 확인 창과 되돌리기 전 따로 저장이 있고, 스펙 시안 순서대로 [지금 백업 파일 만들기]가 강조(파랑)다. 빨강은 '초기화' 카드에만.
- **되돌리는 동안 잠금**: 데이터 작업(백업·되돌리기·대화 기록 지우기·설정 처음으로)은 한 번에 하나. 되돌리는 동안 '초기화' 두 버튼은 `disabled`(포커스는 바쁜 [백업에서 되돌리기]에 있다), 개발자 도구는 셀 편집·행 삭제 때 "데이터를 되돌리는 중에는 고칠 수 없습니다 — …"로 거절(표 읽기는 된다).
- **결과 자리**: 데이터·업데이트 탭 모두 카드 안 결과 줄 + '▸ 자세히', 사이드바 알림은 쓰지 않는다(5c 기억 탭과 같은 까닭 — 두 live region 겹침). 기록은 System 로그(고급)에만. 예외는 페이지를 새로 읽는 결과(서버 설정 처음으로·되돌리기·개발자 도구의 설정 칸 저장) — 지금처럼 main.js가 새로 읽은 뒤 사이드바 알림으로 읽고, 이 탭은 같은 글을 그 카드 결과 줄에 로그 없이 둔 뒤 포커스를 그 카드 제목으로 옮긴다(한 번만 읽히고 body에 머물지 않는다).
- **'초기화' 카드의 백업 줄**: 스펙 "지우기 전에 자동으로 백업합니다"는 자동 백업이 켜져 있을 때만 맞다(`Core/db/auto_backup.before_destructive`는 꺼져 있으면 만들지 않는다) — 꺼져 있으면 노란 글 "자동 백업이 꺼져 있어 지우기 전에 백업하지 않습니다 — 필요하면 먼저 위 [지금 백업 파일 만들기]를 누르세요.", 아직 모르면 비운다. 확인 창 둘째 줄도 같은 규칙. 켜짐 여부는 자동 백업 카드가 알린다(`onSettings`).
- **안내·확인 창 글**: '백업' 안내에 "(외부 서비스 API 키와 접속 코드는 빼고)"를 붙였다(둘은 `data/secrets.json` — 백업 파일에 없다, 설명서 maintenance.md와 같은 뜻). [서버 설정 처음으로] 확인 창은 "고른 대화 모델·목소리 설정·캐릭터 이름과 컨셉도 처음으로 … 대화 기록·기억·외부 서비스 API 키는 남습니다", [대화 기록 모두 지우기]는 "대화에서 뽑아낸 기억도 함께 … 직접 적은 기억은 남습니다"(서버 동작 그대로). 두 번 묻기·브라우저 기본 창은 그대로(§5-1은 다음 단계).
- **카드 id·옛 자리**: '백업' 카드가 `sql-backup-card`(예전엔 자동 백업 카드 id — 이 id를 찾는 다른 코드는 없다), 자동 백업 `sql-auto-card`, `sql-reset-card`·`sql-file-card`·`sql-dev-card`. 옛 탭 작업 로그 창 `#sql-clear-log`는 없앤다(결과는 카드 결과 줄, 기록은 System 로그). 다른 코드·테스트가 쓰는 칸·버튼 id는 그대로.
- **사용자 데이터 표시**: 대화 내보내기의 대화 드롭다운(대화 제목)과 개발자 도구 표 드롭다운에 `data-user-text`(수집기가 금지어 검사에서 뺀다 — 사용자·데이터 이름).
- **대화 내보내기 형식 목록**: 스펙 "지금 그대로" — 형식 이름("JSON (.json)" 등)은 파일 형식이라 그대로 두었다(수집기 금지어 아님).
- **업데이트 탭**: 진행 카드가 보이는 조건 = 적용 단계(downloading·staged·applying) 또는 받기 잡이 도는 중. 확인 실패는 '최신 버전' 줄에, 업데이트 실패는 결과 줄 "업데이트하지 못했습니다. (서버 사유)"(사유에 대시가 있어 마침표로 잇는다). 확인한 적이 없으면 "아직 확인하지 않았습니다 — [새 버전 확인]을 누르세요". 버튼 [최신 버전 확인] → [새 버전 확인](영어 "Check for updates" — 기존 번역), 링크 "변경 내용 보기 ↗" → "바뀐 점 보기 ↗"("What's new ↗"). 정보 탭 버전은 `update.js`가 채운다. 사이드바 업데이트 배너의 [업데이트 탭] 버튼은 그대로(사이드바 폭).
- **정보 탭**: 소개 줄은 스펙 시안의 뜻을 한 문장 둘로("…위한 서버입니다. 대화·목소리·감정 분석을 이 컴퓨터에서 처리하고, 원하면 대화는 외부 서비스로 …"). 링크 이름 Releases → "새 버전 받기", E-Mail → "문의"(같은 mailto). 라이선스 요약은 예전 풍선 도움말의 뜻을 보이는 글로. 엔진·모델 목록은 글자 그대로(번역 키 그대로) 접기 안으로, "이 외에 다양한 프로젝트를 참고하였습니다."도 접기 안 글로. 서버 About 배너도 개발 용어 없이 다시 뽑았다(서버 배너만 — 되돌리려면 Task 5 Step 5와 `generate.py` 편집을 뺀다; README 히어로·캐릭터 앱 배너는 그대로).
- **숨긴 값 알림**: 세 탭에는 서버 설정 칸이 없어 알림이 뜨지 않는다 — 자동 백업 두 칸은 바로 저장되는 관리 패널 값이라 `NOTICE_NAMES`에 넣지 않았고, 테스트가 그대로임을 고정한다.
- **영어**: Backup · Create a backup file now · Restore from backup · Pause the server(기존) · Automatic backup·Saves instantly·Keep(기존) · Latest: {0} · {1} kept · today {0} · Open folder · Reset(기존) · Delete all chat history · Reset server settings · Data file · Location · Opens normally · Developer tools - edit data tables directly · Current version · Check for updates · What's new ↗ · Updating · Last applied update · View record · License · Get the new version · Contact · Libraries and models used.
- 확인용 관리 서버 포트는 3986(실제 패널 3990~4009와 겹치지 않게 — 5b 확인이 쓰던 번호, 지금은 비어 있다), PowerShell `Start-Process -PassThru`로 띄우고 PID로만 끈다.

## 이 단계가 하지 않는 것(다음 단계·후속)

- **되돌리는 동안의 [컨셉 만들기]**(5c 최종 검토 메모 7 — 선택): 되돌리기가 supervisor의 생명주기 잠금을 잡으므로 그동안 로컬 [컨셉 만들기]는 "서버가 켜져 있으면 만들 수 없습니다"를 받는다. 되돌리기 전용 코드·문구는 supervisor·`concept_gen` 생명주기 쪽을 고쳐야 해서 이 단계에서 하지 않는다(되돌리기는 몇 초라 드물다).
- 패널 안 창(스펙 §5-1·§5-3): 되돌리기·초기화 두 버튼·업데이트·행 삭제 확인 창은 브라우저 기본 창 그대로(글만 고쳤다). 저장 모델(§5-2)도 다음 단계.
- 공용 "관리 서버" 문장 — `api.js`·`download.js`의 "관리 서버에 연결하지 못했습니다", `main.js` 부팅 실패 카드, `index.html` `#conn-banner` "관리 서버와 연결이 끊겼습니다 — 다시 연결하는 중…". 평소 숨어 있어 수집기에 잡히지 않고, 이 세 탭에서는 '▸ 자세히' 안에만 보인다(쉬운 줄은 "관리 패널과 연결이 끊겼습니다 — …"). 여러 탭을 함께 보는 전역 단계에서.
- 홈 데이터 열기 실패 카드 글이 [백업에서 되돌리기]를 이름으로 부르게(선택, 홈 탭).
- 옛 이름이 남은 서버 주석·로그(화면에 안 보임): `Core/db/auto_backup.py`·`Core/db/sql.py`("대화 로그 초기화"·"서버 설정 초기화"), `Core/manager/db_backup.py` 로그("DB 내보내기 중 오류" 등), `db_service.py` 머리 주석("DB 브라우저").
- 설명서(덩어리 3): `docs/manual/{ko,en}/server/maintenance.md`(데이터·업데이트·정보 탭 — 버튼 이름 [DB 내보내기(백업)]·[DB 가져오기(복원)]·[대화 로그 초기화]·[서버 설정 초기화]·[최신 버전 확인]·'DB 브라우저'), 같은 이름을 부르는 `monitoring.md`·`memory.md`·`faq.md`·`privacy.md`·`troubleshooting.md`·`client/guide.md`·`docs/release-checklist.md`, `SHOTLIST.md`와 세 탭 그림 — **설명서를 고치기 전에는 배포하지 않는다.**
- 실측 점검표(사용자): 실제 서버가 켜진 채 [백업에서 되돌리기](까닭 줄·[서버 잠시 멈추기]) → 멈춘 뒤 실제 되돌리기 → 홈 [시작], 실제 [지금 백업 파일 만들기]·[폴더 열기](파일 탐색기)·자동 백업 켜기/끄기·보관 개수, 실제 [대화 기록 모두 지우기]·[서버 설정 처음으로](자동 백업 켜짐/꺼짐 줄), 실제 업데이트 확인·적용·취소(인터넷), 정보 탭 링크 넷, 화면 낭독기(NVDA 등)로 결과 줄·까닭 줄·포커스 이동.

## 계획 검증 기록(2026-10-16)

- 시작 상태: 5c 끝 HEAD `f61c6193`의 복사본(웹 계약 154·문구 게이트 9·번역 게이트 44, 관련 서버 테스트 288 — `test_db_service`·`test_chat_export`·`test_routes_maintenance`·`test_manager_app`·`test_update_service`·`test_db_health`, 수집기 기준 정보 80건·데이터 14건·업데이트 0건 — 5c 끝 수집). 코드는 스크래치 git 저장소에 Task마다 커밋하며 먼저 쓰고(`t0`~`t6`), 계획의 편집은 그 커밋 차이에서 만들었다(같은 파일의 편집은 위에서 아래로, '바꾸기 전'은 그 시점에 정확히 한 번 나올 때까지 앞뒤 줄을 붙이고 빈 줄로 시작하거나 끝나지 않게 했다. 파일 끝에 붙는 것은 덧붙이기, 네 파일은 통째로 쓰기(재생 도구는 앞 내용의 sha256을, 계획은 `git diff --quiet f61c6193`을 본다), 번역 표는 도구로, 배너 그림은 생성기로).
- 재생(`verify_plan.py --node`와 `--redfull`, 5c 끝 복사본): 편집 65곳(Task 6의 일부러 넣었다가 되돌리는 2곳 포함)·새 파일 1·통째로 쓰기 4·덧붙이기 7·번역 5번·생성기 실행 1번 — 편집은 모두 그 시점에 줄 단위로 정확히 한 번 나왔고 `\u`가 든 줄은 없다. 빨간 단계는 적힌 수만큼 실패하고, 파일 전체를 돌려도 실패하는 테스트가 같다(Task 1 8개, Task 2 3개, Task 3 4개, Task 4 3개, Task 5 1개 + 일부러 넣은 금지어 1개 — 실패 줄에 `g-server-names-ko`와 빠진 영어). 초록 단계 통과 — 웹 계약 154 → 154 → 157 → 159 → 160 → 161 → 162, 문구 게이트 9 → 10, 번역 게이트 44(매 Task, `missing web` = `[]`, 웹 번역 표 1576 → 1577 → 1583 → 1570 → 1567 → 1568개), 관련 서버 테스트(Task 1 250·Task 2 41·Task 3 200·Task 4 191·Task 6 290), `scripts/i18n`·`scripts/ui` 135 + 1 건너뜀. Task마다 고친 JS의 Node ESM 문법 검사 통과(10번). 배너 생성기 `OK` — 두 그림 1280×400, 눈으로 봐서 슬로건·칩이 잘리지 않는다. 끝 상태는 스크래치 저장소의 Task 6 커밋과 파일 단위로 같다(`diff -r` — 생성기가 CRLF로 쓴 SVG 두 개만 줄 끝이 다르고, PNG 두 장은 이 PC에서 바이트까지 같다).
- 실제 저장소: 확인 시점 HEAD `f61c6193`(이 계획의 기준과 같다 — `git archive`가 복사본과 파일 단위로 같다)에 테스트 없이 다시 적용 — 편집 65곳이 모두 맞았다. 실행 때는 작업 환경의 규칙대로 실제 HEAD에서 다시 확인한다.
- Task마다 브라우저 확인(`smoke_tasks.py 1 6` — 계획을 그 Task까지 다시 적용한 복사본마다 포트 3986에 관리 서버 하나·헤드리스 브라우저 하나, 새 데이터, 띄울 때 받은 PID로만 끄고 여섯 번 모두 끈 뒤 포트가 비었다. 그 Task에 화면이 있는 확인만 돌렸다): 여섯 번 모두 네 보기(기본·고급 × 한국어·영어)에서 페이지 오류 0, 탭 10개(고급 11개)가 열리고 실패 카드 0, 확인 오류 0. Task 1 — 서버만 바뀌었다(모은 글의 금지어는 아직 옛 화면인 데이터·정보 탭에만). Task 2 — '자동 백업'·'대화 내보내기' 확인 통과(탭 몸통은 옛 `sql.js`). Task 3 — 데이터 탭 기본 카드 4장('백업'·'자동 백업'·'대화 내보내기'·'초기화'), 서버가 켜진 상태면 [백업에서 되돌리기]가 aria-disabled·`.is-blocked`·`aria-describedby="sql-import-reason"`과 [서버 잠시 멈추기], 자동 백업이 꺼진 상태면 '초기화' 카드의 노란 줄, 확인 여섯 가지 통과, 데이터 탭 금지어 0. Task 4 — 업데이트 확인 통과. Task 5·6 — 확인 여덟 가지 모두 통과, 여러 상태에서 모은 세 탭 글 2354개(한국어·영어) 금지어 0. (Task 6 뒤 시험 파일 두 곳의 빈 줄을 하나 줄이고 앵커 경계를 다듬었다 — 웹 파일은 바이트까지 같아 브라우저 결과는 그대로다.)
- 끝 상태 동작 확인(Task 6 복사본 — 자동 백업 설정·업데이트 상태는 브라우저 안 가짜 백엔드, 상태 프레임은 브라우저에서 바꿈, **POST·PUT과 데이터를 내보내는 두 GET은 모두 브라우저에서 답해 스크래치 서버에도 닿지 않았다** — `GET /api/db/export`·`GET /api/logs/export`·`POST /api/backup/open-folder`·`POST /api/db/browse/delete-row`·`POST /api/db/browse/update`·`POST /api/db/clear-logs`·`POST /api/db/import`·`POST /api/db/reset-settings`·`POST /api/downloads/ServerUpdate/cancel`·`POST /api/server/stop`·`POST /api/update/apply`·`POST /api/update/check`·`PUT /api/backup/settings` 등 15가지):
  - 백업 — [지금 백업 파일 만들기](키보드) → "백업 파일을 내려받았습니다: lucia-backup-….db"(포커스 그대로), 실패 → "백업 파일을 만들지 못했습니다 — 저장 공간과 …" + '▸ 자세히' 원문. 되돌리기 — 백업이 아닌 파일 → 서버의 쉬운 사유 + '▸ 자세히', 서버 거절(`code: "server_running"`) → 할 일 줄과 게이트, 성공 → 새로 읽은 뒤 사이드바 알림과 '백업' 카드 결과 줄에 같은 글 "백업에서 되돌렸습니다. 되돌리기 전 데이터는 data/…에 따로 저장했습니다."(카드 줄은 로그 없이), 포커스는 '백업' 제목. 되돌리는 동안 초기화 두 버튼 꺼짐·[백업에서 되돌리기] 바쁨·셀 편집은 "데이터를 되돌리는 중에는 고칠 수 없습니다 — …", 끝나면 풀린다.
  - 게이트 — 서버 켜짐 → 위 aria 표시, 누르면 파일 고르기 창 없이 "먼저 [서버 잠시 멈추기]를 누르세요 — …"(포커스 그대로), [서버 잠시 멈추기] → 게이트가 풀리고 "서버를 멈췄습니다 — 이제 [백업에서 되돌리기]를 …", 포커스는 [백업에서 되돌리기]. 영어도 같다(Pause the server·Restore from backup).
  - 초기화 — 확인 창 두 번(첫 창 둘째 줄이 자동 백업 켜짐/꺼짐에 따라 바뀐다), "대화 기록을 모두 지웠습니다"(포커스 그대로), 실패 → 쉬운 줄 + '▸ 자세히', [서버 설정 처음으로] → 새로 읽은 뒤 데이터 탭이 열리고 결과 줄·알림 "서버 설정을 처음으로 되돌렸습니다."
  - 자동 백업 — "가장 최근: 오늘 17:29 · 3개 보관 중"(이름 목록은 풍선), [폴더 열기] 풍선 "… 폴더를 엽니다", 끄기 → 결과 줄과 '초기화' 카드 줄이 함께 바뀌고 포커스 그대로, 보관 개수 5(Enter와 change가 겹쳐 저장 중에 또 바뀌어도 마지막 값) → "자동 백업 보관 개수를 5개로 바꿨습니다", 범위 밖 → 칸 사유, [폴더 열기] 성공은 조용히(포커스 그대로)·실패는 쉬운 줄 + '▸ 자세히', 저장 실패(칸은 되돌아감)·불러오기 실패 줄.
  - 대화 내보내기 — 성공 줄(파일 이름과 보관 주의), 503 → "데이터 파일을 열지 못해 대화를 내보내지 못했습니다 — …"(Task 1 문구), 기간이 거꾸로면 사유.
  - 고급 — '데이터 파일' "열 수 있습니다"/실패 줄 + '▸ 자세히', 개발자 도구 경고 줄, 셀 저장 → "저장됨: logs.user — 서버를 다시 시작하면 반영됩니다", 행 삭제 → 포커스는 테이블 드롭다운, 설정 칸 저장 → 새로 읽은 뒤 데이터 탭·같은 글.
  - 업데이트 — 최신 버전 줄(최신·"인터넷에 연결하지 못했습니다 — 연결을 확인하세요"·"아직 올라온 새 버전이 없습니다" — 원문은 '▸ 자세히'·"새 버전 v1.3.0이 있습니다"), 실패 상태 → "업데이트하지 못했습니다. 받은 파일이 올바르지 않습니다 — 다시 시도하세요" + '▸ 자세히', 받는 중 → 진행 카드 "받는 중..."·"42% · 33.6 MB / 80.0 MB · 2.1 MB/s"·[취소], [새 버전 확인] 실패 → 그 줄(포커스 그대로), 관리 패널에 닿지 못함 → "관리 패널과 연결이 끊겼습니다 — …"(api.js 원문은 '▸ 자세히'), [지금 업데이트] → 확인 창 → 시작 줄·진행 카드·포커스는 '업데이트하는 중' 제목, [취소] → "업데이트를 취소했습니다"·진행 카드 숨김·포커스 [새 버전 확인], 실패 뒤 다시 확인하는 동안 지난 실패를 다시 알리지 않음, 409 → 서버 사유. 업데이트하는 중이 아니면 진행 카드는 없다.
  - 정보 — 접기는 닫힌 채·`data-detail`(펼쳐도 기본 화면 글 수가 같다), 버전 "v1.2.5", 링크 넷(영어 Manual·GitHub·Get the new version·Contact), 영어 화면은 영어 배너.
  - 콘솔 오류는 일부러 만든 실패 응답(400·409·500·503·연결 끊김)뿐, 페이지 오류 0, 확인 창 28번.
- 수집기(Task 6 끝, 기본 보기 한국어·영어, `collect_panel.py`): 모은 글 530개 중 위반 0건 — 데이터 0(한국어 28·영어 28개)·업데이트 0(8·8개)·정보 0(13·13개), 패널 전체 0(종료 코드 0). 5c 끝의 94건(정보 80·데이터 14)이 모두 빠졌다.
- 다시 돌려 보는 도구(검토용, 저장소 밖): 스크래치 `p5dplan/`(`HOWTO.txt`) — `dev/`(Task별 커밋 `t0`~`t6`)·`gen_ops.py`(커밋 차이 → 편집)·`tmpl/`·`make_parts.py`·`build.py` → `plan_src.md`·`plan_final.md`, `verify_plan.py <plan_src.md> <base> <작업 폴더> [--upto=N] [--node] [--redfull] [--no-tests]`(`base/` = 5c 끝, `base_real/` = 확인 시점 실제 HEAD), 브라우저 `smoke_tasks.py <첫 Task> <끝 Task>`·`run_smoke5d.py <트리> <이름> [--collect]`(포트 3986, PowerShell `Start-Process -PassThru`, PID로만 끄기)·`smoke_5d.py`·`smoke_counts.py`, 결과 `verify_plain.log`·`verify_full.log`·`verify_real.log`·`smoke_tasks_summary.log`·`smoke_r1~6.*`·`collected_r6.json`·`shots_r1~6/`.
