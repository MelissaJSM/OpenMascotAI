# 관리 패널 사용자 중심 UI 7단계 — 저장 방식(스펙 §5-2) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 관리 패널 웹 UI의 '무엇이 언제 저장되는가'를 스펙 `docs/superpowers/specs/2026-10-13-control-panel-ui-design.md` §5-2의 표대로 바꾼다. (1) API 키는 [키 저장]을 따로 누르지 않고 [설정 적용] 때 다른 설정과 함께 저장한다 — 키 칸에 글을 넣으면 미적용 표시가 켜지고(탭 점·"변경 있음 (재시작 없음)"), [연결 확인]은 넣은 키로 확인하며(저장하지 않는다), [키 저장] 버튼은 없앤다([삭제]는 확인 창과 함께 그대로). (2) 처리 방식(이 컴퓨터/외부 서비스)은 고르기만 하고, [설정 적용]이 바뀌는 결과(쓸 모델·대화가 그 서비스로 나감·요금·다시 시작 여부)를 창으로 알린 뒤 저장한다. (3) 바뀐 것이 없으면 [설정 적용]을 누를 수 없다(서버만 다시 시작하는 길은 홈의 [다시 시작] — 풍선이 가리킨다). (4) 기억 탭 '직접 남기는 기억'에 쓰던 글·기억 목록에서 고치던 기억·캐릭터 탭에 적던 프로필 이름처럼 그 자리의 [저장]으로 저장하는 입력을 저장하지 않았으면 그 탭에 점을 달고, 사이드바로 그 탭을 떠나거나 닫거나 페이지를 새로 읽을 때 무엇이 사라지는지 이름까지 묻는다. (5) '바로 저장' 표시를 스펙의 목록대로 마저 단다(진단 로그 파일·'고급 설정 보기' — 자동 시작·자동 백업은 5c·5d에서 달았다). 함께 — [설정 적용]의 결과 줄을 합니다체로("설정을 저장했습니다 — …"·"확인할 것: …"), 숨은 고급 칸이 [설정 적용]을 막으면 쉬운 이름으로 알리고 '고급 설정 보기'를 켜고 그 칸으로 갈지 묻고, 목소리 파일·미리 듣기의 거절 문구를 쉬운 말로(원문은 '▸ 자세히'에) 바꾼다. '재시작 없음' 표시·"변경 있음 (재시작 없음)"·"재시작 없이 반영됐습니다"는 5c에서 끝났다. 이 단계도 기능 최적화(재시작 없는 반영 등)는 하지 않는다 — 저장하는 때와 알리는 글만 바꾼다.

**Architecture:** 서버(Task 1·5·7) — `PUT /api/config`가 키 칸의 글을 가짜 키 `API_KEY`(`config_service.API_KEY_FIELD`)로 받아 모양만 먼저 보고(빈칸·줄바꿈이면 400, 아무것도 저장하지 않는다) 다른 검증을 모두 통과한 뒤 **설정이 아니라** `data/secrets.json`의 지금 저장하는 서비스 자리에 쓴다(응답은 힌트 `api_key_hint`뿐 — 키는 DB·로그·응답에 싣지 않는다). 메인 서버가 요청마다 secrets.json을 읽으므로 `GET /api/config`의 `panel_only_keys`에 `API_KEY`를 더해 웹이 "재시작 없음"을 미리 안다. `POST /api/llm/test`는 body `key`(넣은 키)가 있으면 그 키로 확인한다(저장하지 않는다). 목소리 파일 사유(`config_service._ref_msg`)는 "'기쁨' 목소리 파일: 파일을 찾지 못했습니다(a.wav) — 옮기거나 지웠다면 다시 고르세요" 꼴(줄 키는 `args[2]` — 웹이 그 줄에 단다), 미리 듣기 거절(`tts_preview.py`·`routes/tts.py`)은 쉬운 말 + 원문 `tech`. `POST /api/ui/dirty`는 `unsaved`(저장하지 않은 입력)도 받아 네이티브 창 X 확인(`openmascotai.CLOSE_TEXTS["unsaved"]`)이 읽는다. 웹 — `main.js`의 [설정 적용] 흐름: 바뀐 것이 없거나 바쁘면 무시(버튼은 `disabled`가 아니라 `js/busy.js`의 `setBusy`·`setBlocked` — `aria-disabled`라 방금 누른 키보드 사용자의 포커스가 버튼에 남는다) → 칸 검사(`blockedByInvalidFields` — 외부 서비스인데 모델이 없으면 창 없이 [연결 확인]으로, 숨은 고급 칸이면 '고급 설정 보기'를 켜고 그 칸으로 갈지 묻는 창) → 처리 방식이 바뀌었으면 `modeDialog`(아니면 예전처럼 다시 시작이 필요할 때 `restartDialog`) → `PUT /api/config`(보낸 설정 `sent`를 탭의 `onSaved(result, sent)`에 넘긴다 — 키 칸은 보낸 키 그대로일 때만 비운다). 처리 방식 카드(`provider_mode.js`)의 고르기는 폼만 바꾼다. 저장하지 않은 입력은 새 모듈 `js/unsaved.js`(등록부 — 탭이 "지금 저장하지 않은 입력의 이름"을 돌려주는 순수 함수를 등록하고, 이 모듈이 입력 이벤트·1초 폴링으로 탭 목록을 알린다)가 모으고, `main.js`가 탭 점(`.unsaved` — 설정 변경의 `.dirty`와 같은 점, 풍선이 어느 쪽인지 말한다)·사이드바 탭 떠나기 창(`leaveTabDialog`)·떠날 때 경고(beforeunload)·[프로그램 종료] 창을 맡고, 새로 읽는 창들은 `reload.js`의 `reloadLossLines()`·`inputLossLine()`으로 같은 글을 쓴다(새로 읽기로 떠나기로 했으면 `unsaved.release()` — 경고를 끈다). 스펙: §5-2(표와 '바로 저장' 목록)·§6(서버가 보내는 문구 — 목소리 파일·미리 듣기)·§9-3(동작 시나리오 — "API 키를 넣으면 미적용 표시가 켜지고 [설정 적용]이 활성, 바뀐 것이 없으면 비활성, 메모를 쓰다 떠나면 묻는다"), 상위 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §4-4·§5-4·§6-1.

**Tech Stack:** 바닐라 ES 모듈 JS·HTML·CSS(빌드 없음), FastAPI(관리 서버 라우트), pytest(웹 정적 계약 `tests/manager/test_web_ui_static.py`·기본 화면 문구 게이트 `tests/manager/test_basic_view_copy.py`·서버 테스트 `tests/manager/test_routes_llm_api.py`·`test_config_service.py`·`test_manager_app.py`·`test_tts_preview.py` 등·`tests/runtime/test_openmascotai.py`), Python(`scripts/i18n` 번역 도구·게이트, `scripts/ui` 금지어 검사기·수집기), playwright(`uv run`, 마지막 확인만).

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. **6단계(Task 7 `e96a20f9`)와 그 검토·마무리 커밋(`a670d70c` Task 1·2 검토, `e6e7a84f` Task 3·4 검토, `cb732c8a` Task 5·6·7 검토, `4ef514e0` 마무리 — 공용 `js/panel_window.js`, `13dd19f4` 최종 검토), 문서 커밋 `62db81be`(캐릭터 앱 설계)가 들어간 HEAD `13dd19f4`에서 시작한다.** 시작 전에 `git status --short`에 `?? result.json`과 아직 커밋하지 않은 이 계획 문서 말고는 없어야 한다(다른 일의 미커밋 변경이 이 계획의 커밋에 섞이지 않게).
- 이 계획의 모든 '바꾸기 전' 글은 HEAD `13dd19f4`의 복사본에 Task 1부터 차례로 적용하며, 그 단계 시점에 파일 안에서 줄 단위로 정확히 한 번 나오는 것을 스크립트로 확인했다(아래 계획 검증 기록). **실행 전에 각 Task의 '바꾸기 전'을 실제 HEAD에서 한 번 더 확인하고(이 계획을 쓰는 동안에도 6단계 커밋이 들어와 기준을 세 번 옮겼다 — 겹친 곳은 검증 기록의 '6단계 커밋과 겹친 곳'), 맞지 않으면 짐작해 고치지 말고 그 자리의 실제 글을 보고 '바꾸기 전'만 실제 글로 맞춘다(바꾼 뒤의 뜻은 그대로 — 검토 수정이 더한 줄은 살린다) — 판단이 서지 않으면 멈추고 보고한다.** 통째로 다시 쓰는 파일은 없다(새 파일은 `js/unsaved.js` 하나).
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY`). 셸의 `python`은 시스템 파이썬이라 pytest가 없다. pytest에는 늘 `-p no:cacheprovider`를 붙인다. 웹 계약 테스트·서버 테스트는 `OpenMascotAI_Server` 폴더에서, 번역 게이트(`$PY -m pytest scripts/i18n -q -p no:cacheprovider`, 44개)는 저장소 루트에서 돌린다. **번역 도구(`scripts/i18n/i18n_scan.py`)는 환경 변수 `PYTHONIOENCODING=utf-8`을 주고 돌린다** — 이 PC의 cp949 콘솔에서 `sync`가 '−' 출력 때 죽는다(PowerShell: `$env:PYTHONIOENCODING = "utf-8"`, Git Bash: 명령 앞에 `PYTHONIOENCODING=utf-8 `).
- 파일은 Edit(바꾸기 전 → 바꾼 뒤를 정확히 맞춰)·Write 도구로 고친다. **셸 heredoc으로 코드를 쓰지 않고, `$PY -`에 heredoc을 넘기지도 않는다** — 이 환경의 셸은 역슬래시를 바꿔 쓰고(`\\` → `\`, `\n`이 줄바꿈이 된다), `python -` heredoc은 끝나지 않고 걸린다(이 계획을 쓰는 중에도 둘 다 재현됐다). Git Bash에서 `perl`·`sed`에 `;`가 든 글을 넘기면 경로로 바꿔 버리는 일도 있었다. 이 환경의 Write/Edit는 `\uXXXX` 이스케이프를 풀어 저장한 사고가 있었다 — 이 계획의 '바꾸기 전'·'바꾼 뒤'·새 코드에는 `\u`가 없다. JS·파이썬 글자열 안의 `\n`과 테스트의 정규식 `\w`·`\s`·`\(`·`\.`는 그대로 쓴다(풀리지 않는다). 채움 JSON도 한국어·기호를 글자 그대로 쓴다.
- '바꾸기 전'이 여러 줄이면 그 묶음 전체가 한 번에 맞아야 한다(Edit의 old_string). 같은 파일의 편집은 적힌 순서대로(위에서 아래로) 한다 — 뒤 편집의 '바꾸기 전'은 앞 편집이 끝난 글을 기준으로 정확히 한 번 나온다. 새 파일(`js/unsaved.js`)은 Write로 쓴다. 테스트 파일에 덧붙이는 블록은 그 파일 맨 끝에 붙인다(첫 줄의 빈 줄까지 그대로).
- 웹 JS는 Node 없이 정적 계약 테스트로 지킨다 — 괄호 균형(`test_js_modules_have_balanced_brackets` — `js/` 폴더를 훑으므로 새 `unsaved.js`도 저절로 들어간다), 상대 import 경로, 이름 import(`test_js_named_imports_resolve_to_exports`). 커밋 전 자체 점검으로 고친 모듈의 문법을 playwright에 딸린 Node로 본다 — `"C:/Users/RPIO_DEV_EX/.conda/envs/ProjectHiyori_Server/Lib/site-packages/playwright/driver/node.exe" --input-type=module --check < 파일.js`(출력 없이 종료 코드 0이면 통과). `node --check 파일.js`는 형식 표시 없는 ES 모듈에서 깨진 파일도 0으로 끝나므로 쓰지 않는다. **문법 검사는 실행 중 오류를 못 잡는다** — 이 계획을 쓰는 중 `llm.js` `onSaved`의 매개변수 이름이 몸통의 `const`와 겹쳐 저장 뒤 처리가 `ReferenceError`로 멈춘 것을 브라우저 확인이 잡았다(Task 2의 테스트가 그 꼴을 막는다). Task 9의 브라우저 확인을 건너뛰지 않는다.
- 서버 규칙(`OpenMascotAI_Server/CLAUDE.md` 4번): 웹 JS의 새 한국어 문구는 `t()`로 감싸고, 모듈 최상위 상수로 두는 문구는 `// loc-key`. 서버의 새 화면 문구는 `ui_str`·`ui_fields`·`ui_text`로(번역 추출기가 모은다). 문구를 더하거나 지우는 Task는 커밋 전에 번역 표를 도구로 맞춘다 — 저장소 루트에서 `PYTHONIOENCODING=utf-8`로 `$PY scripts/i18n/i18n_scan.py sync` → 저장소 밖(스크래치 폴더)에 Write로 채움 JSON → `$PY scripts/i18n/i18n_scan.py fill web <파일>` → `$PY scripts/i18n/i18n_scan.py missing web`이 `[]`. `sync`는 코드에서 사라진 옛 문구를 표에서 지운다(− 숫자). 채움 파일은 `[{"ko", "ctx", "en"}]` 목록 모양(문맥 없는 줄은 `"ctx": ""`). 영어는 기존 이름과 맞춘다(Apply settings·Check connection·Cancel·Restart·Show advanced·Saves instantly·Notes to remember 등), 대시는 ` - `, 6단계 검토 결정대로 "묻는 사이"는 "while the question was open".
- 글 규칙(공통 설계 §5-4): 합니다체, 다시 시작을 권할 때는 대상을("서버를 다시 켜 보세요"), 대괄호는 지금 화면에 있는 버튼 이름에만, 고급 전용을 가리킬 때는 "'고급 설정 보기'를 켜고 …", 모든 알림은 다음 할 일까지, 한 줄에 대시를 겹쳐 쓰지 않는다(이 계획의 새 문구 72개 모두 대시는 많아야 하나 — 검증 기록), 기술 원문은 '▸ 자세히'(`tech`)에만. 용어(`scripts/ui/terms.json`): 서버·관리 패널('관리 서버'·'메인 서버'·'DB'는 기본 화면 글에 쓰지 않는다)·대화 기록·기억·캐릭터 앱·대화 모델·캐릭터 말투(LoRA)·접속 코드·그래픽카드. 탭 이름 홈·캐릭터·기억·대화 모델·목소리·듣기·다운로드·기기 연결·데이터·업데이트·정보·기록·진단.
- 창 규칙(6단계 그대로): 창은 `js/dialog.js`의 `confirmDialog`, 창 글은 이름이 …Dialog인 함수가 만들고(문구 게이트가 자동으로 찾는다), 답 바로 아래에 "창이 열린 동안" 주석과 함께 그사이 바뀌었을 수 있는 것을 다시 본다(웹 계약 테스트가 그 꼴을 본다). 창을 여는 곳은 파일마다 수를 고정했다(`DIALOG_SITES` — 이 계획으로 main.js 6 → 8, 합계 34 → 36).
- CPU 사용을 낮게(이 PC의 멈춤 이력): Task마다 적힌 테스트 파일과 문구·번역 게이트만, 관리 서버 하나·헤드리스 브라우저 하나씩. 서버 테스트를 넓게 도는 것은 Task 9에서 한 번(`tests/manager` 폴더 등 — 전체 서버 테스트는 돌리지 않는다).
- Expected의 테스트 수는 기준(`13dd19f4`) 복사본에서 잰 값이다(웹 계약 184 → Task 2 뒤 185 → 187 → 188 → 189 → 190 → 191 → Task 8 뒤 192, 기본 화면 문구 게이트 12 → Task 8 뒤 13, 번역 게이트 44, `tests/runtime/test_openmascotai.py` 48 → 49, `tests/manager/test_manager_app.py` 142 → 143). **실제 HEAD에 6단계 검토 수정 커밋이 더 들어와 테스트가 늘었으면 `passed` 수만 다를 수 있다 — `failed` 수와 실패하는 테스트 이름이 같으면 된다(그 커밋이 창을 여는 곳 표(`DIALOG_SITES`)나 이 계획이 고치는 테스트를 바꿨으면 '바꾸기 전'을 실제 글로 맞춘 뒤에).**
- 추적하지 않는 `result.json`(저장소 루트)은 건드리지 않는다. `git add`는 각 Task에 적은 파일만. 푸시하지 않는다.
- 커밋 메시지 끝 줄 `Co-Authored-By:`의 모델 이름(아래 예시는 `Claude Opus 5.5`)은 구현하는 모델의 이름으로 바꿔 쓴다.
- uv 경로: `C:/Users/RPIO_DEV_EX/AppData/Local/Microsoft/WinGet/Packages/astral-sh.uv_Microsoft.Winget.Source_8wekyb3d8bbwe/uv`(PATH에 없으면). 지금 uv가 고르는 최신 playwright(1.64)는 이 PC에 깔린 크로미움(빌드 1243)과 맞지 않아 실행이 실패한다 — `--offline --with "playwright==1.63.0"`으로 고정한다(Task 9).
- 실제 관리 패널(`openmascotai.py`)은 3990~4009 포트를 쓴다 — 이 계획의 확인용 관리 서버는 **3987**에 PowerShell `Start-Process -PassThru`로 띄우고(Task 9), 끌 때는 받은 PID로 그 프로세스만 끈다 — 같은 이름의 실행기를 다른 작업도 띄우므로(3980·3981·3986 등) 스크립트 이름으로 골라 끄지 않는다. PowerShell을 다른 프로그램(파이썬 등)에서 부를 때는 출력을 파이프로 받지 않는다 — `Start-Process`로 띄운 서버가 그 파이프를 물려받아 부른 쪽이 끝나지 않는다. PID는 파일에 써서 받는다.
- **안전·개인정보**: 확인용 관리 서버(Task 9)는 이 PC의 실제 데이터(`OpenMascotAI_Server/data/` — 대화·기억·설정·API 키·백업)를 쓴다. **[설정 적용]·[저장]·[프로필로 저장]과 창의 하는 일 버튼은 누르지 않고, 키 칸에 키를 넣지 않는다** — 창은 열어 보고 [취소]·[이 탭에 머물기]·Esc로만 닫고, 입력은 캐릭터 탭의 '프로필 이름' 칸에 가짜 글을 넣었다가 지운다(기억 탭은 실제 기억이 보이므로 열지 않는다). 저장하는 쪽 동작은 계획을 검증할 때 스크래치 복사본(새 데이터)에서 **모든 POST·PUT·DELETE를 브라우저 안에서 가짜로 답해** 확인했다(아래 검증 기록 — 스크래치 서버에도 닿지 않았다).

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `OpenMascotAI_Server/Core/manager/config_service.py` | API 키 칸(`API_KEY_FIELD`·`api_key_problem` — Task 1), 목소리 파일 사유를 쉬운 말로(`_ref_msg`·`validate_ref_audio` — Task 5) |
| `OpenMascotAI_Server/Core/manager/routes/config.py` | `PUT /api/config`가 API 키를 꺼내 보고·검증을 모두 통과한 뒤 secrets에 저장·응답 힌트, `GET`의 `panel_only_keys`에 `API_KEY`(Task 1) |
| `OpenMascotAI_Server/Core/manager/routes/llm_api.py` | `[연결 확인]`(`POST /api/llm/test`)은 넣은 키로(`key` — 저장하지 않음), `key_format`·`no_key` 문구(Task 1) |
| `OpenMascotAI_Server/Core/manager/concept_gen.py` | 외부 서비스 키 문제 안내를 [설정 적용]까지(Task 1) |
| `OpenMascotAI_Server/Core/manager/profile_service.py` | 프로필 불러오기의 목소리 파일 경고 꼴(Task 5) |
| `OpenMascotAI_Server/Core/manager/tts_preview.py`·`routes/tts.py` | 미리 듣기 거절·실패 문구를 쉬운 말로, 원문은 `tech`(Task 5) |
| `OpenMascotAI_Server/Core/manager/context.py`·`app.py`·`routes/system.py` | `POST /api/ui/dirty`의 `unsaved`(저장하지 않은 입력) — `panel_unsaved`(Task 7) |
| `OpenMascotAI_Server/openmascotai.py` | 네이티브 창 X 확인의 "저장하지 않은 입력" 줄(`CLOSE_TEXTS["unsaved"]`·`close_reasons` — Task 7) |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js` | [키 저장] 없앰·키 칸 → `API_KEY`(collect)·넣은 키로 [연결 확인]·저장 뒤 칸 비우기(`keySaved`, Task 2), 모델을 고르지 않아 막혔을 때 옮겨 갈 곳(`revealModelPick`, Task 3) |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm.js` | `onSaved(result, sentAll)`·메모리 예상 요청에서 키 빼기(Task 2), 외부 서비스인데 모델이 없으면 막기(`validateConfig`, Task 3), 막힌 칸에 키·입력 칸 싣기(Task 4) |
| `OpenMascotAI_Server/Ui/web/js/main.js` | [설정 적용] 흐름(Task 2·3·4), 탭 점·떠나기 창(Task 6), 떠날 때 경고·종료 창·관리 서버에 알리기·새로 읽는 창(Task 7) |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js`·`js/busy.js`·`js/num_field.js` | 처리 방식 카드 주석(폼만 바꾼다)·`setBlocked`를 쓰는 곳 주석(Task 3), 숨은 칸 주석(Task 4) |
| `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/status_card.js` | 홈 상태 카드의 키 안내를 [설정 적용]까지(Task 2) |
| `OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/ref_audio.js`·`preview.js`·`tabs/ttsfilter.js`·`js/download.js` | 목소리 파일 줄 경고를 서버 줄 키(`args[2]`)로, 미리 듣기 실패의 '▸ 자세히'(Task 5) |
| `OpenMascotAI_Server/Ui/web/js/unsaved.js` (새) | 저장하지 않은 입력 등록부 — `register`·`items`·`any`·`names`·`onChange`·`recheck`·`install`·`release`(Task 6) |
| `OpenMascotAI_Server/Ui/web/js/tabs/memory.js`·`tabs/character/profiles.js` | 저장하지 않은 입력 등록(메모·고치던 기억·프로필 이름, Task 6), 프로필 불러오기 창의 '사라지는 것'(Task 7) |
| `OpenMascotAI_Server/Ui/web/js/reload.js` | 새로 읽기 전 `unsaved.release()`, 새로 읽는 창의 '사라지는 것' 줄 `reloadLossLines`·`inputLossLine`(Task 7) |
| `OpenMascotAI_Server/Ui/web/js/tabs/sql.js`·`tabs/sql/browser.js`·`tabs/update.js` | [백업에서 되돌리기]·[서버 설정 처음으로]·설정 칸 저장·[지금 업데이트] 창의 '사라지는 것'(Task 7) |
| `OpenMascotAI_Server/Ui/web/js/tabs/logs/diag_log.js`·`index.html`·`css/style.css`·`js/view.js` | '바로 저장' 표시(진단 로그 파일·'고급 설정 보기' — Task 8), 탭 점 규칙(Task 6) |
| `OpenMascotAI_Server/Ui/web/i18n/en.json` | 새 문구 영어(도구가 고친다) |
| `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` | 웹 계약 — 매 Task, 바뀐 곳을 고정하던 기존 테스트도 새 꼴로 |
| `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` | 저장 방식 문구 게이트(Task 8) |
| `OpenMascotAI_Server/tests/manager/test_routes_llm_api.py`·`test_config_restart_keys.py`·`test_concept_gen.py`·`tests/runtime/test_failure_diagnosis.py` | API 키 저장·연결 확인(Task 1) |
| `OpenMascotAI_Server/tests/manager/test_config_service.py`·`test_manager_app.py`·`test_routes_profiles.py`·`test_tts_preview.py` | 목소리 파일·미리 듣기 문구(Task 5), `ui_dirty`의 `unsaved`(Task 7) |
| `OpenMascotAI_Server/tests/runtime/test_openmascotai.py` | 네이티브 창 X 확인의 "저장하지 않은 입력"(Task 7) |

**스펙 §5-2 표 → Task**

| 지금 | 바뀐 뒤 | Task |
|---|---|---|
| API 키는 [키 저장]을 따로 눌러야 저장 | [설정 적용] 때 함께 저장, 입력하면 미적용 표시, [키 저장] 없앰([삭제]는 확인 창과 함께) | 1(서버)·2(웹) |
| 로컬/API 전환은 누르는 즉시 확인 창 → 다른 미적용 변경까지 저장 | 고르기만 하고 [설정 적용]으로 저장, 바뀌는 결과는 적용할 때 창에서 | 3 |
| 바뀐 것이 없어도 [설정 적용]이 재시작 | 바뀐 것이 없으면 [설정 적용] 비활성, 재시작은 홈의 [다시 시작] | 3 |
| '바로 적용' 배지·"변경 있음 (바로 적용)"·"바로 적용됐습니다" | '재시작 없음'·"변경 있음 (재시작 없음)"·"재시작 없이 반영됐습니다", 즉시 저장 칸에는 '바로 저장' | 5c에서 끝남 + '바로 저장' 나머지 8 |
| 기억 메모·기억 수정·대화 이름은 저장 안 하고 떠나도 말이 없음 | 저장하지 않은 입력이 있으면 탭에 점, 다른 탭으로 가거나 닫을 때 묻는 창 | 6(점·떠나기)·7(닫기·새로 읽기) |
| '프로필로 저장'이 마지막으로 적용한 값을 저장 | 미적용 변경이 있으면 "적용하지 않은 변경은 들어가지 않습니다 — 먼저 [설정 적용]" | 6단계 `saveAppliedDialog`가 이미 이 말을 한다 — 그대로(이 계획에서 정한 것) |
| (함께) 결과 줄·숨은 칸·목소리 파일 문구 | 합니다체 결과 줄, 숨은 고급 칸이 막으면 켜고 그 칸으로, 목소리 파일·미리 듣기 쉬운 말 | 3·4·5 |

---
### Task 1: 서버 — [설정 적용]이 API 키를 함께 저장(`PUT /api/config`의 `API_KEY`), [연결 확인]은 넣은 키로

웹이 키 칸의 글을 다른 설정과 함께 보낼 자리를 서버에 먼저 만든다(웹은 Task 2).

- `PUT /api/config`가 `API_KEY`(가짜 설정 키 — `config_service.API_KEY_FIELD`)를 꺼낸다. 모양부터 본다(`api_key_problem` — 글이 아니거나 빈칸·줄바꿈·제어 문자가 들어 있으면 400 "API 설정: API 키에 빈칸이나 줄바꿈이 들어 있습니다 — 키를 다시 붙여 넣으세요", 이때는 설정도 키도 저장하지 않는다 — `secrets.set_api_key`와 같은 규칙). 다른 검증(참조 음성·접속 코드·외부 서비스 설정)을 모두 통과한 뒤에야 **설정이 아니라** `data/secrets.json`의 지금 저장하는 서비스 자리(머지한 `API_PRESET`의 `presets.key_preset_for` — `openai_responses`는 `openai` 키)에 쓴다. 키는 DB·설정 스냅샷·로그·응답에 싣지 않는다 — 응답은 `api_key_saved`·`api_key_hint`(끝 4자, `secrets.mask`)뿐. 키 칸이 비어 있으면(키를 보내지 않으면) 저장된 키는 그대로다(지우기는 [삭제]).
- 키는 재시작 없이 반영된다(메인 서버가 요청마다 secrets.json을 읽는다) — `GET /api/config`의 `panel_only_keys`에 `API_KEY`를 더해 웹이 [설정 적용] 둘째 줄 "변경 있음 (재시작 없음)"과 다시 시작 확인을 미리 안다. 설정 키가 아니라 `SETTING_APPLY`에는 넣지 않는다.
- `[연결 확인]`(`POST /api/llm/test`)은 body `key`(키 칸에 넣고 아직 저장하지 않은 키)가 있으면 그 키로 확인한다 — 같은 모양 규칙을 먼저 지나야 보내고(아니면 새 `error_code` `key_format` "API 키에 빈칸이나 줄바꿈이 들어 있습니다 — 키를 다시 붙여 넣으세요"), 저장하지 않으며 응답에도 싣지 않는다. 이 확인 한 번에만 그 키를 쓴다(프로바이더 인스턴스의 키 읽기를 바꿔 끼운다 — 저장된 키·다른 요청은 그대로). 키가 없을 때의 `no_key` 문구를 "API 키가 없습니다 — API 키 칸에 키를 넣은 뒤 다시 확인하세요"로(예전 "…키를 넣어 저장한 뒤…").
- 컨셉 만들기(외부 서비스)의 키 문제 안내를 "… 대화 모델 탭에서 키를 넣고 [설정 적용]을 누른 뒤 다시 해 보세요"로 — 이제 키도 [설정 적용]으로 저장되므로 5a의 문구 검사에서 'API 키' 안내를 빼던 예외 두 곳(`test_concept_gen.py`·`test_failure_diagnosis.py`)을 없앤다.

**Files:**
- Modify: `OpenMascotAI_Server/Core/manager/config_service.py` (머리 주석, 새 `API_KEY_FIELD`·`api_key_problem`)
- Modify: `OpenMascotAI_Server/Core/manager/routes/config.py` (머리 주석, `get_config`의 `panel_only_keys`, `put_config` — 꺼내기·모양 400·저장·응답 힌트)
- Modify: `OpenMascotAI_Server/Core/manager/routes/llm_api.py` (머리 주석, `test_connection` — 넣은 키, `_TEST_FAILURES`의 `no_key`·새 `key_format`)
- Modify: `OpenMascotAI_Server/Core/manager/concept_gen.py` (`_run_generation_api`의 키 안내)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_routes_llm_api.py`, `tests/manager/test_config_restart_keys.py`, `tests/manager/test_concept_gen.py`, `tests/runtime/test_failure_diagnosis.py`

- [ ] **Step 1: 실패하는 테스트 작성**

키 칸은 재시작 없이 반영되는 값으로 함께 알린다(`test_config_restart_keys.py`), 'API 키' 안내도 이제 [설정 적용]까지 말한다(두 예외를 없앤다), 그리고 `test_routes_llm_api.py` 끝에 PUT·연결 확인 계약 일곱을 덧붙인다 — 저장(다른 설정과 함께, 응답은 힌트만·키는 응답에 없음), 저장하는 서비스의 자리(`openai_responses` → `openai` 키), 빈칸 든 키는 400이고 아무것도 저장하지 않음, 키를 보내지 않으면 저장된 키 그대로, 연결 확인은 넣은 키로(저장하지 않음), 빈칸 든 키는 보내지 않고 `key_format`, 넣은 키도 저장된 키도 없으면 키 칸을 가리키는 `no_key`.

test_config_restart_keys.py — `test_get_config_lists_the_panel_only_keys_for_the_web`:

바꾸기 전:
```python
    assert body["panel_only_keys"] == sorted(config_service.PANEL_ONLY_KEYS)
```
바꾼 뒤:
```python
    # API 키 칸도 함께 — 바꿔도 재시작이 필요 없다(메인 서버가 요청마다 secrets.json을 읽는다, 스펙 2026-10-13 control-panel-ui §5-2 — 계획 7)
    assert body["panel_only_keys"] == sorted(config_service.PANEL_ONLY_KEYS | {config_service.API_KEY_FIELD})
    assert "API_KEY" in body["panel_only_keys"] and "API_KEY" not in config_service.SETTING_APPLY
```


test_failure_diagnosis.py — `test_advice_that_changes_chat_model_settings_says_apply_then_start`:

바꾸기 전:
```python
    API 키 안내는 뺀다 — 키는 [설정 적용]이 아니라 키 칸 옆 [키 저장]으로 저장한다(컨셉 오류 문구 검사와 같은 예외 —
    tests/manager/test_concept_gen.py). MTP 기술 안내('▸ 자세히')는 칸 이름(빠른 생성(MTP))과 할 일로 말한다."""
    checked = set()
    for d in _every_diagnosis():
        advice = str(d.advice)
        if "대화 모델 탭" in advice and "API 키" not in advice:
```
바꾼 뒤:
```python
    API 키 안내도 같다 — 키는 [설정 적용] 때 함께 저장된다(스펙 2026-10-13 control-panel-ui §5-2 — 예전 키 칸 옆 [키 저장]은 없어졌다,
    계획 7). MTP 기술 안내('▸ 자세히')는 칸 이름(빠른 생성(MTP))과 할 일로 말한다."""
    checked = set()
    for d in _every_diagnosis():
        advice = str(d.advice)
        if "대화 모델 탭" in advice:
```


test_concept_gen.py — `test_concept_errors_that_send_you_to_change_settings_say_apply_first`:

바꾸기 전:
```python
    해 보라고까지 말한다(바꾸기만 하고 다시 누르면 같은 오류가 되풀이된다 — 5a Task 1 품질 검토). API 키 문구는 뺀다 — 키는 [설정 적용]이
    아니라 키 칸 옆 [키 저장]으로 저장한다."""
```
바꾼 뒤:
```python
    해 보라고까지 말한다(바꾸기만 하고 다시 누르면 같은 오류가 되풀이된다 — 5a Task 1 품질 검토). API 키 문구도 같다 — 키는 [설정 적용] 때
    함께 저장된다(스펙 2026-10-13 control-panel-ui §5-2 — 예전 키 칸 옆 [키 저장]은 없어졌다, 계획 7)."""
```

test_concept_gen.py — `test_concept_errors_that_send_you_to_change_settings_say_apply_first`:

바꾸기 전:
```python
    pointing = [s for s in texts if "대화 모델 탭" in s and "API 키" not in s]
    assert len(pointing) >= 8, pointing     # 검사가 비지 않게 — 모델 고르기 둘·파일·그래픽카드 선택·엔진·불러오다 멈춤 둘·시간 초과
```
바꾼 뒤:
```python
    pointing = [s for s in texts if "대화 모델 탭" in s]
    assert len(pointing) >= 9, pointing     # 검사가 비지 않게 — 모델 고르기 둘·파일·그래픽카드 선택·엔진·불러오다 멈춤 둘·시간 초과·API 키
    assert any("API 키" in s for s in pointing), "API 키 문구도 검사에 든다(계획 7)"
```


test_routes_llm_api.py 끝에 덧붙인다:

```python


# ── API 키는 [설정 적용] 때 함께(스펙 2026-10-13 control-panel-ui §5-2 — 계획 7) ─────────────────────────────────────────
def test_config_put_saves_the_typed_api_key_with_the_other_settings(tmp_path, monkeypatch):
    """[설정 적용]이 키 칸의 글을 API_KEY로 함께 보낸다 — 지금 저장하는 서비스의 키 자리(secrets.json)에 쓰고, 설정 스냅샷·응답·GET에는
    키를 싣지 않는다(힌트만). 키만 바뀌면 재시작이 필요 없다(웹은 그때 defer_restart로 보내고 서버는 바뀐 설정이 없다고 답한다)."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config?defer_restart=1", json={"API_PRESET": "openai", "API_KEY": "  sk-abcdefgh  "})
    body = r.json()
    assert r.status_code == 200 and body["api_key_saved"] is True and body["api_key_hint"] == "••••efgh"
    assert body["restart_required"] is False and body["changed_keys"] == [] and body["restart_deferred"] is False
    assert secrets.get_api_key("openai") == "sk-abcdefgh"
    assert "sk-abcdefgh" not in r.text and "sk-abcdefgh" not in c.get("/api/config").text
    assert "API_KEY" not in server_config.snapshot()
    assert c.get("/api/config").json()["config"]["API_KEY_HINT"] == "••••efgh"


def test_config_put_saves_the_key_for_the_service_it_saves(tmp_path, monkeypatch):
    """키 자리는 같은 요청이 저장하는 서비스 — 서비스를 바꾸며 넣은 키는 새 서비스의 자리로(openai_responses는 openai 자리를 같이 쓴다)."""
    c = make_client(tmp_path, monkeypatch)
    assert c.put("/api/config", json={"API_PRESET": "anthropic", "API_KEY": "sk-ant-1234"}).status_code == 200
    assert secrets.get_api_key("anthropic") == "sk-ant-1234" and secrets.get_api_key("openai") is None
    assert c.put("/api/config", json={"API_PRESET": "openai_responses", "API_KEY": "sk-resp-5678"}).status_code == 200
    assert secrets.get_api_key("openai") == "sk-resp-5678"


def test_config_put_rejects_a_key_with_spaces_and_saves_nothing(tmp_path, monkeypatch):
    """빈칸·줄바꿈이 든 키는 400 — 다른 설정도 키도 그대로(머리글에 실을 수 없는 키가 requests 오류 문장에 되비치지 않게). 사유는
    'API 설정:' 꼴이라 웹이 '외부 서비스' 카드 아래 줄에도 보인다(api_view.js showSaveProblems)."""
    c = make_client(tmp_path, monkeypatch)
    before = server_config.API.MODEL
    r = c.put("/api/config", json={"API_MODEL": "changed", "API_KEY": "sk-a b"})
    assert r.status_code == 400 and "빈칸이나 줄바꿈" in r.json()["detail"] and "sk-a b" not in r.text
    assert r.json()["detail_i18n"][0]["tpl"].startswith("API 설정: ")
    assert server_config.API.MODEL == before and secrets.has_api_key("openai") is False
    assert c.put("/api/config", json={"API_KEY": 12345}).status_code == 400      # 글이 아닌 값


def test_config_put_without_a_typed_key_keeps_the_saved_key(tmp_path, monkeypatch):
    """키 칸이 비었으면(API_KEY 없음·빈 글) 저장된 키는 그대로 — 지우기는 [삭제](DELETE /api/llm/api-key)만."""
    c = make_client(tmp_path, monkeypatch)
    secrets.set_api_key("openai", "sk-keep-1234")
    for body in ({"API_MODEL": "m"}, {"API_MODEL": "m", "API_KEY": ""}, {"API_MODEL": "m", "API_KEY": "   "}):
        r = c.put("/api/config", json=body)
        assert r.status_code == 200 and r.json()["api_key_saved"] is False and r.json()["api_key_hint"] == ""
    assert secrets.get_api_key("openai") == "sk-keep-1234"


def test_connection_test_uses_the_typed_key_without_saving_it(tmp_path, monkeypatch):
    """[연결 확인]은 키 칸에 넣은 키로(아직 저장 전 — 저장은 [설정 적용]) — 저장된 키가 없어도 확인되고, 넣은 키는 저장되지 않으며 응답에도
    없다. 넣은 키가 없으면 저장된 키로."""
    c = make_client(tmp_path, monkeypatch)
    seen = []

    def list_models(self):
        seen.append(self._key())
        return ["gpt-a"]

    monkeypatch.setattr("Core.llm.providers.openai_compat.OpenAICompatProvider.list_models", list_models)
    r = c.post("/api/llm/test", json={"preset": "openai", "base_url": "", "key": " sk-typed-1234 "})
    assert r.json()["ok"] is True and seen == ["sk-typed-1234"]
    assert secrets.has_api_key("openai") is False and "sk-typed-1234" not in r.text
    secrets.set_api_key("openai", "sk-saved-5678")
    assert c.post("/api/llm/test", json={"preset": "openai", "base_url": ""}).json()["ok"] is True
    assert seen[-1] == "sk-saved-5678", "넣은 키가 없으면 저장된 키로"


def test_connection_test_refuses_a_typed_key_with_spaces(tmp_path, monkeypatch):
    """넣은 키에 빈칸·줄바꿈이 있으면 보내지 않고 key_format(저장과 같은 모양 규칙)."""
    c = make_client(tmp_path, monkeypatch)
    called = []
    monkeypatch.setattr("Core.llm.providers.openai_compat.OpenAICompatProvider.list_models",
                        lambda self: called.append(1) or [])
    r = c.post("/api/llm/test", json={"preset": "openai", "base_url": "", "key": "sk-a\nb"})
    body = r.json()
    assert body["ok"] is False and body["error_code"] == "key_format" and called == []
    assert "빈칸이나 줄바꿈" in body["error"] and "sk-a" not in r.text


def test_connection_test_without_any_key_points_at_the_key_field():
    """키가 저장돼 있지 않아도 키 칸에 넣으면 확인할 수 있다 — 키가 없을 때의 문장은 '저장한 뒤'가 아니라 키 칸에 넣으라고 한다."""
    from Core.manager.routes import llm_api
    text = llm_api._TEST_FAILURES["no_key"]
    assert "API 키 칸" in text and "저장" not in text
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_concept_gen.py tests/manager/test_config_restart_keys.py tests/manager/test_routes_llm_api.py tests/runtime/test_failure_diagnosis.py -q -p no:cacheprovider`
Expected: FAIL — `9 failed, 220 passed` — `test_concept_errors_that_send_you_to_change_settings_say_apply_first`(키 안내에 [설정 적용]이 없다), `test_get_config_lists_the_panel_only_keys_for_the_web`(`API_KEY` 없음), 새 일곱(`test_config_put_saves_the_typed_api_key_with_the_other_settings`·`test_config_put_saves_the_key_for_the_service_it_saves`·`test_config_put_rejects_a_key_with_spaces_and_saves_nothing`·`test_config_put_without_a_typed_key_keeps_the_saved_key`·`test_connection_test_uses_the_typed_key_without_saving_it`·`test_connection_test_refuses_a_typed_key_with_spaces`·`test_connection_test_without_any_key_points_at_the_key_field`). `test_failure_diagnosis.py`는 예외를 지워도 지금 통과한다(그 파일의 안내에는 'API 키'가 든 대화 모델 탭 안내가 없다 — 예외만 정리).

- [ ] **Step 3: `config_service.py` — API 키 칸과 모양 규칙**

config_service.py — 머리 주석:

바꾸기 전:
```python
# API 모드 설정(validate_api_settings)·숫자 설정(validate_numbers, 보고서 U7). 전부 routes/config.py의 GET/PUT /api/config가 부른다.
```
바꾼 뒤:
```python
# API 모드 설정(validate_api_settings)·숫자 설정(validate_numbers, 보고서 U7). 전부 routes/config.py의 GET/PUT /api/config가 부른다.
# [설정 적용]이 함께 보내는 API 키 칸(API_KEY_FIELD — 스펙 2026-10-13 control-panel-ui §5-2)은 설정이 아니라 data/secrets.json으로 간다 —
# 모양 검사(api_key_problem)는 저장(routes/config.py)과 연결 확인(routes/llm_api.py — 넣은 키로 확인)이 같이 쓴다.
```

config_service.py — 새 `API_KEY_FIELD`·`api_key_problem`:

바꾸기 전:
```python
    return errors


# ── 숫자 설정 검증 (PUT /api/config 전처리, 보고서 U7) ────────────────────────
```
바꾼 뒤:
```python
    return errors


# ── API 키 칸 (PUT /api/config — 스펙 2026-10-13 control-panel-ui §5-2) ──────────────────────────
# 웹 [설정 적용]이 다른 설정과 함께 보내는 API 키(키 칸에 넣고 아직 저장하지 않은 키). 설정 스냅샷의 키가 아니라 data/secrets.json에만
# 저장된다 — routes/config.py가 data에서 꺼내 secrets.set_api_key로 쓴다(DB·스냅샷·로그·응답에 싣지 않는다, 응답은 힌트만). 메인 서버가
# 요청마다 secrets.json에서 읽으므로 바꿔도 재시작이 필요 없다 — GET /api/config의 panel_only_keys에 함께 실어 웹이 [설정 적용] 둘째 줄
# ("재시작 없음")과 다시 시작 확인을 미리 안다. 설정 키가 아니라 SETTING_APPLY에는 넣지 않는다.
API_KEY_FIELD = "API_KEY"


def api_key_problem(value):
    """API 키 칸 값의 문제 문구(ui_fields("msg", …)) 또는 None. 없거나 비었으면 None(저장할 키가 없다 — 지우기는 [삭제]).
    글이 아니거나 빈칸·줄바꿈·제어 문자가 들어 있으면 문제다 — secrets.set_api_key와 같은 규칙(그런 키는 요청 머리글에 실을 수 없고
    requests가 오류 문장에 키를 되비춘다). 연결 확인(routes/llm_api.py)도 넣은 키를 이 규칙으로 먼저 본다."""
    if value is None or (isinstance(value, str) and not value.strip()):
        return None
    text = value.strip() if isinstance(value, str) else ""
    if not text or any(ch.isspace() or ord(ch) < 32 or ch == "\x7f" for ch in text):
        return ui_fields("msg", "API 설정: API 키에 빈칸이나 줄바꿈이 들어 있습니다 — 키를 다시 붙여 넣으세요")
    return None


# ── 숫자 설정 검증 (PUT /api/config 전처리, 보고서 U7) ────────────────────────
```


- [ ] **Step 4: `routes/config.py` — PUT이 키를 꺼내 보고·검증 뒤 저장, GET의 재시작 없는 값**

`put_config`에서 키는 참조 음성 검증 다음, 접속 토큰 처리 앞에서 꺼내고(`data.pop` — 아래 설정 처리·스냅샷에 섞이지 않는다), 저장은 외부 서비스 검증(400)까지 모두 통과한 뒤 `server_config._apply` 앞에서 한다. 차례가 바뀌면 거부되는 요청에 키만 저장되는 일이 생긴다.

config.py — 머리 주석:

바꾸기 전:
```python
# 설정과 다른 키·폼 표기 차이) 멋대로 재시작하지 않고 restart_deferred로 알려, 웹이 물은 뒤 POST /api/server/restart로 띄운다.
```
바꾼 뒤:
```python
# 설정과 다른 키·폼 표기 차이) 멋대로 재시작하지 않고 restart_deferred로 알려, 웹이 물은 뒤 POST /api/server/restart로 띄운다.
# API 키(스펙 2026-10-13 control-panel-ui §5-2): [설정 적용]이 키 칸의 글을 API_KEY로 함께 보낸다 — PUT이 꺼내 모양을 보고(400) 다른 검증을
# 모두 통과한 뒤 지금 저장하는 서비스의 키 자리(secrets.json)에 쓴다. 응답은 힌트(끝 4자)뿐이고, 재시작이 필요 없어 GET의 panel_only_keys에
# 함께 싣는다.
```

config.py — `get_config` — `panel_only_keys`에 `API_KEY`:

바꾸기 전:
```python
                "panel_only_keys": sorted(config_service.PANEL_ONLY_KEYS),
```
바꾼 뒤:
```python
                # API 키 칸도 재시작이 필요 없다(메인 서버가 요청마다 secrets.json을 읽는다 — 설정 키가 아니라 표 밖, 스펙 §5-2)
                "panel_only_keys": sorted(config_service.PANEL_ONLY_KEYS | {config_service.API_KEY_FIELD}),
```

config.py — `put_config` 독스트링 — 순서:

바꾸기 전:
```python
        순서: 참조 음성 검증(400) → API_KEY_* 제거 → 접속 토큰 값 거부(400)·마스킹 필드·GET의 읽기 전용 값(LAN_ADDRESSES·
        defaults·defaults_ignore) 제거 → 다른 기기 접속 허용 반영(400)
        → 숫자 설정 검증(400) → 현 스냅샷 위 얕은 머지 → API base_url 검사·정규화
        → API 모드 검증(400) → server_config._apply → 재시작 계획 → db_service.save_command → 재시작 또는 status 재발행.
```
바꾼 뒤:
```python
        순서: 참조 음성 검증(400) → API_KEY_* 제거·API 키 칸 꺼내기(모양 400) → 접속 토큰 값 거부(400)·마스킹 필드·GET의 읽기 전용 값
        (LAN_ADDRESSES·defaults·defaults_ignore) 제거 → 다른 기기 접속 허용 반영(400)
        → 숫자 설정 검증(400) → 현 스냅샷 위 얕은 머지 → API base_url 검사·정규화
        → API 모드 검증(400) → API 키 저장(secrets) → server_config._apply → 재시작 계획 → db_service.save_command → 재시작 또는 status 재발행.
```

config.py — `put_config` 독스트링 — API 키·반환:

바꾸기 전:
```python
        반환: {"ok", "restarted", "restart_deferred", "restart_required", "restart_keys", "changed_keys", "db_saved",
        "warnings"(문자열), "warnings_i18n"(같은 순서의 템플릿)}. restart_required는 서버가 꺼져 있어도 "다음 시작 때 반영되는
```
바꾼 뒤:
```python
        API 키 칸(API_KEY, 스펙 2026-10-13 control-panel-ui §5-2): 웹이 키 칸의 글을 다른 설정과 함께 보낸다 — 설정이 아니라 지금 저장하는
        서비스(머지한 API_PRESET)의 키 자리(data/secrets.json)에 쓰고, 재시작 계획에 들지 않는다(메인 서버가 요청마다 읽는다). 키는
        응답·로그에 싣지 않는다 — api_key_hint(끝 4자)만.
        반환: {"ok", "restarted", "restart_deferred", "restart_required", "restart_keys", "changed_keys", "db_saved",
        "api_key_saved", "api_key_hint", "warnings"(문자열), "warnings_i18n"(같은 순서의 템플릿)}. restart_required는 서버가 꺼져 있어도 "다음 시작 때 반영되는
```

config.py — `put_config` — 키 꺼내기·모양 400:

바꾸기 전:
```python
        data.pop("API_KEY_HINT", None)
```
바꾼 뒤:
```python
        data.pop("API_KEY_HINT", None)
        # API 키 칸(스펙 §5-2) — 설정이 아니라 secrets.json으로 간다. 꺼내서 모양만 먼저 보고(문제면 400 — 전역·DB·키 불변), 다른 검증을
        # 모두 통과한 뒤 아래에서 저장한다
        api_key = data.pop(config_service.API_KEY_FIELD, None)
        key_problem = config_service.api_key_problem(api_key)
        if key_problem:
            return JSONResponse(status_code=400, content=ui_msgs([key_problem]))
        api_key = api_key.strip() if isinstance(api_key, str) else ""
```

config.py — `put_config` — 검증을 모두 통과한 뒤 키 저장:

바꾸기 전:
```python
            return JSONResponse(status_code=400, content=ui_msgs(api_errors))
```
바꾼 뒤:
```python
            return JSONResponse(status_code=400, content=ui_msgs(api_errors))
        # API 키 — 검증을 모두 통과한 뒤 지금 저장하는 서비스의 키 자리(표의 key_preset — openai_responses는 openai 키를 쓴다)에 쓴다.
        # 응답에는 힌트(끝 4자)만 싣는다
        key_hint = ""
        if api_key:
            from Core.runtime import secrets
            preset = server_config.normalize_api_preset(merged.get("API_PRESET"))
            await asyncio.to_thread(secrets.set_api_key, presets.key_preset_for(preset), api_key)
            key_hint = secrets.mask(api_key)
```

config.py — `put_config` — 응답에 힌트:

바꾸기 전:
```python
        return {"ok": True, "restarted": restarted, "restart_deferred": deferred, **plan, "db_saved": db_saved,
```
바꾼 뒤:
```python
        return {"ok": True, "restarted": restarted, "restart_deferred": deferred, **plan, "db_saved": db_saved,
                "api_key_saved": bool(key_hint), "api_key_hint": key_hint,
```


- [ ] **Step 5: `routes/llm_api.py` — [연결 확인]은 넣은 키로**

llm_api.py — 머리 주석:

바꾸기 전:
```python
# 연결 테스트는 저장과 같은 base_url 검사(config_service.api_base_url_problem)를 먼저 통과해야 저장된 키로 요청한다.
# 실패는 쉬운 분류(error_code·error)로 답하고 서비스 예외 원문은 tech로 싣는다(스펙 2026-10-13 control-panel-ui §4-1·§6-2).
# error_code — 웹이 도움말·바로 가기를 고를 열쇠이고 외부 서비스 호출 실패에 두루 쓴다(코드를 더할 수는 있어도 있는 코드의
# 뜻은 바꾸지 않는다): address 주소(저장 검사에 걸림·형식 오류·404) · no_key 저장된 키 없음 · key_rejected 키 거부(401·403·
# 400·헤더에 실을 수 없는 키) · quota 사용 한도·잔액(402·429) · timeout 제때 답 없음 · network 연결 실패 · bad_response 알아볼
```
바꾼 뒤:
```python
# 연결 테스트는 저장과 같은 base_url 검사(config_service.api_base_url_problem)를 먼저 통과해야 키를 실어 요청한다 — 키 칸에 넣고 아직
# 저장하지 않은 키(body key — 키는 [설정 적용] 때 저장된다, 스펙 2026-10-13 control-panel-ui §5-2)가 있으면 그 키로, 없으면 저장된 키로.
# 넣은 키는 저장과 같은 모양 규칙(config_service.api_key_problem)을 먼저 지나야 보내고, 저장하지 않는다.
# 실패는 쉬운 분류(error_code·error)로 답하고 서비스 예외 원문은 tech로 싣는다(스펙 2026-10-13 control-panel-ui §4-1·§6-2).
# error_code — 웹이 도움말·바로 가기를 고를 열쇠이고 외부 서비스 호출 실패에 두루 쓴다(코드를 더할 수는 있어도 있는 코드의
# 뜻은 바꾸지 않는다): address 주소(저장 검사에 걸림·형식 오류·404) · no_key 넣은 키도 저장된 키도 없음 · key_format 넣은 키에 빈칸·
# 줄바꿈(보내지 않는다) · key_rejected 키 거부(401·403·400·헤더에 실을 수 없는 키) · quota 사용 한도·잔액(402·429) · timeout 제때 답 없음 ·
# network 연결 실패 · bad_response 알아볼
```

llm_api.py — 머리 주석(영어):

바꾸기 전:
```python
#     LLM tab. Keys go through secrets.py and never appear in responses (masked hint only). A failed connection test
#     answers with a plain reason (error) and a stable error_code (address, no_key, key_rejected, quota, timeout, network,
#     bad_response, service_error); the raw cause goes to tech, never with the key in it.
```
바꾼 뒤:
```python
#     LLM tab. Keys go through secrets.py and never appear in responses (masked hint only). The connection test uses the key typed
#     into the key field (not saved yet - Apply saves it) or else the saved key. A failed test answers with a plain reason (error) and
#     a stable error_code (address, no_key, key_format, key_rejected, quota, timeout, network, bad_response, service_error); the raw
#     cause goes to tech, never with the key in it.
```

llm_api.py — `test_connection` 독스트링:

바꾸기 전:
```python
        """폼의 프리셋·base_url(아직 저장 전일 수 있다)과 저장된 키로 모델 목록 조회. 실패는 500이 아니라 ok=False.
```
바꾼 뒤:
```python
        """폼의 프리셋·base_url(아직 저장 전일 수 있다)과 키 칸에 넣은 키(body key — 없으면 저장된 키)로 모델 목록 조회. 실패는 500이 아니라
        ok=False. 넣은 키는 저장하지 않고 응답에도 싣지 않는다.
```

llm_api.py — `test_connection` — 넣은 키 보기(모양·없음):

바꾸기 전:
```python
        if not secrets.has_api_key(presets.key_preset_for(preset)):
```
바꾼 뒤:
```python
        # 키 칸에 넣고 아직 저장하지 않은 키(키는 [설정 적용] 때 저장된다 — 스펙 §5-2)가 있으면 그 키로 확인한다 — 저장과 같은 모양 규칙을
        # 먼저 지나야 보낸다. 없으면 저장된 키로
        typed = str((data or {}).get("key") or "").strip()
        if typed and config_service.api_key_problem(typed):
            return _test_failure("key_format", "")
        if not typed and not secrets.has_api_key(presets.key_preset_for(preset)):
```

llm_api.py — `test_connection` — 이 확인에만 넣은 키:

바꾸기 전:
```python
        provider = provider_cls(preset=preset, base_url=base_url, model="", context_tokens=1)
```
바꾼 뒤:
```python
        provider = provider_cls(preset=preset, base_url=base_url, model="", context_tokens=1)
        if typed:
            provider._key = lambda: typed      # 이 확인 한 번에만 넣은 키를 쓴다(이 인스턴스 — 저장된 키·다른 요청은 그대로)
```

llm_api.py — `test_connection` — 오류 원문에서 가릴 키:

바꾸기 전:
```python
            key = secrets.get_api_key(presets.key_preset_for(preset))
```
바꾼 뒤:
```python
            key = typed or secrets.get_api_key(presets.key_preset_for(preset))
```

llm_api.py — `_TEST_FAILURES`:

바꾸기 전:
```python
    "no_key": ui_str("API 키가 저장돼 있지 않습니다 — 키를 넣어 저장한 뒤 다시 확인하세요"),
```
바꾼 뒤:
```python
    "no_key": ui_str("API 키가 없습니다 — API 키 칸에 키를 넣은 뒤 다시 확인하세요"),
    "key_format": ui_str("API 키에 빈칸이나 줄바꿈이 들어 있습니다 — 키를 다시 붙여 넣으세요"),
```


- [ ] **Step 6: `concept_gen.py` — 키 안내를 [설정 적용]까지**

concept_gen.py — `_run_generation_api`:

바꾸기 전:
```python
        err = ConceptGenError(ui_text("외부 서비스의 API 키가 없거나 맞지 않습니다 — 대화 모델 탭에서 키를 확인하세요"),
```
바꾼 뒤:
```python
        err = ConceptGenError(ui_text("외부 서비스의 API 키가 없거나 맞지 않습니다 — 대화 모델 탭에서 키를 넣고 [설정 적용]을 누른 뒤 "
                                      "다시 해 보세요"),
```


- [ ] **Step 7: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_7_task1.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "API 설정: API 키에 빈칸이나 줄바꿈이 들어 있습니다 — 키를 다시 붙여 넣으세요",
    "ctx": "",
    "en": "API settings: the API key has spaces or line breaks - paste the key again"
  },
  {
    "ko": "API 키가 없습니다 — API 키 칸에 키를 넣은 뒤 다시 확인하세요",
    "ctx": "",
    "en": "There is no API key - enter a key in the API key field, then check again"
  },
  {
    "ko": "API 키에 빈칸이나 줄바꿈이 들어 있습니다 — 키를 다시 붙여 넣으세요",
    "ctx": "",
    "en": "The API key has spaces or line breaks - paste the key again"
  },
  {
    "ko": "외부 서비스의 API 키가 없거나 맞지 않습니다 — 대화 모델 탭에서 키를 넣고 [설정 적용]을 누른 뒤 다시 해 보세요",
    "ctx": "",
    "en": "The external service's API key is missing or wrong - enter the key on the Chat model tab, press [Apply settings], then try again"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 `web: +4 −2`(옛 `no_key`·컨셉 키 안내가 빠진다 — 웹 번역 표 1665 → 1667개).

- [ ] **Step 8: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_routes_llm_api.py tests/manager/test_config_restart_keys.py tests/runtime/test_failure_diagnosis.py tests/manager/test_concept_gen.py tests/manager/test_config_service.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `328 passed`(기준 321 + 새 7 — `test_basic_view_copy.py`가 `llm_api.py`·`concept_gen.py`의 새 문구를 금지어로 본다)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/config_service.py OpenMascotAI_Server/Core/manager/routes/config.py OpenMascotAI_Server/Core/manager/routes/llm_api.py OpenMascotAI_Server/Core/manager/concept_gen.py OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_routes_llm_api.py OpenMascotAI_Server/tests/manager/test_config_restart_keys.py OpenMascotAI_Server/tests/manager/test_concept_gen.py OpenMascotAI_Server/tests/runtime/test_failure_diagnosis.py
git commit -m "feat(server): [설정 적용]이 API 키를 함께 저장 — PUT /api/config의 API_KEY(설정이 아니라 data/secrets.json의 지금 저장하는 서비스 자리, 빈칸·줄바꿈은 400이고 아무것도 저장하지 않음, 다른 검증을 모두 통과한 뒤 저장, 응답은 힌트만), GET panel_only_keys에 API_KEY(재시작 없음), [연결 확인]은 넣은 키로(저장하지 않음 — key_format·no_key 문구), 컨셉 만들기의 키 안내는 [설정 적용]까지

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 2: 웹 — API 키 칸은 [설정 적용]으로 저장([키 저장] 없앰), [연결 확인]은 넣은 키로

대화 모델 탭 '외부 서비스' 카드의 키 칸을 Task 1의 서버 자리에 잇는다.

- [키 저장] 버튼과 `saveKey`(즉시 `PUT /api/llm/api-key`)를 없앤다. 키 칸에 글이 있으면 `collect()`가 `API_KEY`로 내므로 미적용 표시가 켜진다(대화 모델 탭 점, [설정 적용] "변경 있음 (재시작 없음)" — 서버가 `panel_only_keys`에 `API_KEY`를 실어 준다). 칸이 비면 키를 내지 않아 표시가 꺼진다. [삭제]는 그대로 즉시(6단계의 확인 창).
- 칸 안내(placeholder) "키를 넣으면 [설정 적용] 때 저장됩니다", 칸은 힌트 줄을 설명으로 가리킨다(`aria-describedby="api-key-hint"` — 화면 낭독기가 "저장됨 …1234"·"저장된 키 없음"을 함께 읽는다). 다른 서비스를 골랐을 때의 힌트 "키를 넣고 [설정 적용]을 누르면 이 서비스에 기억됩니다", 첫 전환 안내 카드 "서비스를 고르고 API 키를 넣은 뒤 [연결 확인]으로 …".
- [연결 확인]은 키 칸의 글이 있으면 그 키(`key`)로 확인한다(서버는 저장하지 않는다 — Task 1).
- 저장 뒤: `main.js`가 보낸 설정(`sent` — `collectAll()` 한 번)을 `PUT`에 쓰고 탭의 `onSaved(result, sent)`에 함께 넘긴다. 대화 모델 탭 `onSaved(result, sentAll)` → `api_view.keySaved(result, sentAll)` — 서버가 저장했으면(`api_key_saved`) **보낸 키 그대로인 칸만** 비우고(기다리는 사이 새로 넣은 글은 지우지 않는다) 보낸 서비스가 아직 지금 서비스일 때만 힌트·[삭제]를 바꾼다(`stillPreset` — 5a의 늦은 답 규칙). 매개변수 이름은 `sentAll` — `onSaved` 몸통 아래쪽이 이미 `const sent = collectConfig();`를 쓰므로 같은 이름이면 부를 때 `ReferenceError`(TDZ)가 나 저장 뒤 처리(기준선 다시 잡기 등)가 통째로 멈춘다(이 계획을 쓰는 중 브라우저 확인이 잡았다 — 테스트가 막는다).
- 서비스를 바꿔도 칸의 글은 둔다 — [설정 적용] 때 그때의 서비스 자리에 저장된다(예전 [키 저장]도 누른 때의 서비스에 저장했다 — 이 계획에서 정한 것).
- 키는 다른 요청에 싣지 않는다 — 그래픽카드 메모리 예상(`POST /api/llm/vram-estimate`, `collectAllConfig()`를 보낸다)에서 `API_KEY`를 뺀다.
- 홈 상태 카드(`status_card.js`)의 외부 서비스 문제 세 문장을 "… 넣고 [설정 적용]을 누르세요"까지(키·주소 모두 [설정 적용]으로 저장된다).

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js` (머리 주석, `html` — 키 칸·[키 저장] 없앰·첫 전환 안내, `wire`, `refreshKeyHint`, `saveKey` → 새 `typedKey`·`keySaved`, `deleteKey` 주석, `testConnection`, `collect`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm.js` (`refreshEstimate`, `onSaved`)
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (`applyConfig` — 보낸 설정을 onSaved에)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/status_card.js` (`reasonSentence`)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

[키 저장]·`saveKey`·옛 상태 카드 문장·`mod.onSaved(result)`를 고정하던 테스트를 새 꼴로 고치고(위에서 아래 순서), 끝에 Task 2 계약을 덧붙인다:

test_web_ui_static.py — `test_main_wires_dirty_indicator_and_restart_confirm`:

바꾸기 전:
```python
    assert src.index("mod.onSaved(result)") < src.rindex("dirty.rebase()"), "rebase()는 onSaved 루프 뒤여야 한다"
```
바꾼 뒤:
```python
    assert src.index("mod.onSaved(result, sent)") < src.rindex("dirty.rebase()"), "rebase()는 onSaved 루프 뒤여야 한다"
```

test_web_ui_static.py — `test_small_display_fixes`:

바꾸기 전:
```python
    """U10: API 입력칸 grow, [hidden] 우선, 날짜 칸 어두운 색, 키 저장 버튼 이름."""
```
바꾼 뒤:
```python
    """U10: API 입력칸 grow, [hidden] 우선, 날짜 칸 어두운 색. [키 저장] 버튼은 없앴다 — 키는 [설정 적용] 때 함께 저장(계획 7)."""
```

test_web_ui_static.py — `test_small_display_fixes`:

바꾸기 전:
```python
    assert 't("키 저장")' in api
```
바꾼 뒤:
```python
    assert 't("키 저장")' not in api and 'id="api-key-save"' not in api, "키는 [설정 적용] 때 함께 저장한다(스펙 2026-10-13 §5-2, 계획 7)"
```

test_web_ui_static.py — `test_rebase_sites_stay_fixed_after_reload_helper`:

바꾸기 전:
```python
    assert save.index("mod.onSaved(result)") < save.index("dirty.rebase()"), "저장 성공 rebase는 onSaved 루프 뒤"
```
바꾼 뒤:
```python
    assert save.index("mod.onSaved(result, sent)") < save.index("dirty.rebase()"), "저장 성공 rebase는 onSaved 루프 뒤"
```

test_web_ui_static.py — `test_home_status_card_crash_wording_reason_sentences_and_label`:

바꾸기 전:
```python
    assert "API 키가 저장돼 있지 않습니다 — 대화 모델 탭에서 키를 넣으세요" in shown and "API 키 미설정 — 대화 모델 탭에서 입력하세요" not in shown
```
바꾼 뒤:
```python
    # 키는 [설정 적용] 때 저장된다(계획 7) — 키 안내도 그 단계까지
    assert ("API 키가 저장돼 있지 않습니다 — 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요" in shown
            and "API 키 미설정 — 대화 모델 탭에서 입력하세요" not in shown)
```

test_web_ui_static.py — `test_external_service_view_basic_card_and_advanced_cards`:

바꾸기 전:
```python
                   'id="api-base-url-field" ${settingAttrs("API_BASE_URL")}', 't("주소")', 'id="api-key"', 't("키 저장")', 't("연결 확인")',
```
바꾼 뒤:
```python
                   'id="api-base-url-field" ${settingAttrs("API_BASE_URL")}', 't("주소")', 'id="api-key"', 'aria-describedby="api-key-hint"', 't("연결 확인")',
```

test_web_ui_static.py — `test_external_service_view_basic_card_and_advanced_cards`:

바꾸기 전:
```python
    # 기억해 비교한다(바꿨다가 같은 서비스로 돌아왔으면 그 답이 맞다). 입력칸은 보낸 키 그대로일 때만 비운다
    assert 'return document.getElementById("api-preset").value === preset;' in _fn_body(api, "function stillPreset(")
    save = _fn_body(api, "async function saveKey(")
    assert save.index('await api.put("/api/llm/api-key"') < save.index("if (stillPreset(preset)) setKeyState(true, r.hint);")
    assert 'if (input.value.trim() === key) input.value = "";' in save and save.count("setKeyState(") == 1
```
바꾼 뒤:
```python
    # 기억해 비교한다(바꿨다가 같은 서비스로 돌아왔으면 그 답이 맞다). 키 저장은 [설정 적용]이 한다(계획 7 — keySaved: 입력칸은 보낸 키 그대로일
    # 때만 비운다)
    assert 'return document.getElementById("api-preset").value === preset;' in _fn_body(api, "function stillPreset(")
    saved = _fn_body(api, "export function keySaved(")
    assert 'if (input && input.value.trim() === sent.API_KEY) input.value = "";' in saved
    assert "if (stillPreset(sent.API_PRESET)) setKeyState(true, result.api_key_hint);" in saved and saved.count("setKeyState(") == 1
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_api_key_is_saved_by_apply_settings():
    """계획 7 Task 2 — API 키는 [설정 적용] 때 다른 설정과 함께 저장한다(스펙 2026-10-13 control-panel-ui §5-2): [키 저장]은 없고, 키 칸에 글이
    있으면 collect()가 API_KEY로 내어 미적용 표시가 켜지며(탭 점·[설정 적용] — 키는 재시작이 필요 없어 서버가 panel_only_keys에 싣는다),
    저장되면 보낸 키 그대로인 칸만 비우고 힌트를 단다(main.js가 보낸 설정을 onSaved에 넘긴다). 키는 다른 요청(그래픽카드 메모리 예상)에
    싣지 않고, [연결 확인]은 넣은 키로 확인한다(서버는 저장하지 않는다). 홈 상태 카드의 키·주소 안내는 [설정 적용]까지 말한다."""
    api = _read("tabs/llm/api_view.js")
    assert 'id="api-key-save"' not in api and 't("키 저장")' not in api and "function saveKey(" not in api
    assert 'api.put("/api/llm/api-key"' not in api, "키는 [설정 적용](PUT /api/config)으로만 저장한다 — [삭제]만 즉시"
    assert 'aria-describedby="api-key-hint"' in api and 't("키를 넣으면 [설정 적용] 때 저장됩니다")' in api
    assert 't("키를 넣고 [설정 적용]을 누르면 이 서비스에 기억됩니다")' in _fn_body(api, "async function refreshKeyHint(")
    assert "API 키를 넣은 뒤 [연결 확인]으로" in _fn_body(api, "export function html(")
    assert "if (typedKey()) out.API_KEY = typedKey();" in _fn_body(api, "export function collect(")
    assert 'return input ? input.value.trim() : "";' in _fn_body(api, "function typedKey(")
    assert "...(typedKey() ? { key: typedKey() } : {})," in _fn_body(api, "async function testConnection(")
    llm = _read("tabs/llm.js")
    est = _fn_body(llm, "async function refreshEstimate(")
    assert est.index("delete body.API_KEY;") < est.index('api.post("/api/llm/vram-estimate", body)'), "키를 예상 요청에 싣지 않는다"
    saved = _fn_body(llm, "export function onSaved(")
    assert saved.startswith("export function onSaved(result, sentAll) {") and "apiView.keySaved(result, sentAll);" in saved
    # 매개변수 이름이 몸통의 const와 겹치면(아래 숫자 저장값 줄의 const sent) 부를 때 ReferenceError(TDZ)로 저장 뒤 처리가 멈춘다
    assert "const sentAll" not in saved and "let sentAll" not in saved and "const sent = collectConfig();" in saved
    main = _read("main.js")
    apply = _fn_body(main, "async function applyConfig(")
    assert apply.index("const sent = collectAll();") < apply.index('"/api/config", sent);') < apply.index("mod.onSaved(result, sent);")
    sc = _read("tabs/monitoring/status_card.js")
    for line in ("API 키가 저장돼 있지 않습니다 — 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요",
                 "API 키가 거부됐습니다 — 대화 모델 탭에서 키를 다시 넣고 [설정 적용]을 누르세요",
                 "서비스 주소가 비어 있습니다 — 대화 모델 탭에서 주소를 넣고 [설정 적용]을 누르세요"):
        assert f't("{line}")' in sc, line
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: FAIL — `6 failed, 179 passed` — `test_main_wires_dirty_indicator_and_restart_confirm`·`test_rebase_sites_stay_fixed_after_reload_helper`(`mod.onSaved(result, sent)`), `test_small_display_fixes`·`test_external_service_view_basic_card_and_advanced_cards`([키 저장]이 아직 있다), `test_home_status_card_crash_wording_reason_sentences_and_label`(상태 카드 문장), 새 `test_api_key_is_saved_by_apply_settings`.

- [ ] **Step 3: `tabs/llm/api_view.js` — 키 칸은 [설정 적용]으로**

api_view.js — 머리 주석 — 기본 화면 카드:

바꾸기 전:
```js
//   · 기본 화면은 '외부 서비스' 카드 하나 — 서비스·키 받는 곳 링크·API 키([키 저장]·[삭제])·[연결 확인](결과는 서버의 쉬운 사유,
```
바꾼 뒤:
```js
//   · 기본 화면은 '외부 서비스' 카드 하나 — 서비스·키 받는 곳 링크·API 키(칸과 [삭제])·[연결 확인](결과는 서버의 쉬운 사유,
```

api_view.js — 머리 주석 — 키는 [설정 적용]으로:

바꾸기 전:
```js
//   · 키 저장/삭제는 설정 적용과 별개로 즉시(PUT/DELETE /api/llm/api-key — 삭제는 패널 안 창 deleteKeyDialog로 먼저 묻고, 같은 키를 함께
//     쓰는 서비스(key_preset)도 이름을 댄다. 묻고 지우는 동안 [삭제]는 바쁨 — 두 번째 누름은 무시). 폼에는 키가
//     남지 않는다([설정 적용] 때 함께 저장하는 방식은 스펙 §5-2 — 저장 방식 단계). 답을 기다리는 사이 서비스를 바꿨으면 그 답은 지금 서비스의
//     키 상태에 달지 않는다(stillPreset).
//   · 연결 확인(POST /api/llm/test)은 폼의 프리셋·base_url + 저장된 키로 GET /models. 서비스나 주소를 바꾸면 앞 확인의 결과(결과 줄·
```
바꾼 뒤:
```js
//   · API 키는 [설정 적용] 때 다른 설정과 함께 저장한다(스펙 2026-10-13 control-panel-ui §5-2 — 예전 [키 저장]은 없앴다): 키 칸에 글이
//     있으면 collect()가 API_KEY로 내어 미적용 표시(dirty.js — 탭 점, [설정 적용] "변경 있음 (재시작 없음)")가 켜지고, 서버(PUT /api/config)가
//     지금 저장하는 서비스의 키 자리에 쓴다. 저장되면 보낸 키 그대로인 칸만 비우고 힌트(끝 4자)를 단다(keySaved). 키는 페이지로 되돌아오지
//     않는다 — 응답·GET은 힌트뿐. [삭제]만 즉시(DELETE /api/llm/api-key — 패널 안 창 deleteKeyDialog로 먼저 묻고, 같은 키를 함께 쓰는
//     서비스(key_preset)도 이름을 댄다. 묻고 지우는 동안 [삭제]는 바쁨 — 두 번째 누름은 무시). 답을 기다리는 사이 서비스를 바꿨으면 그 답은
//     지금 서비스의 키 상태에 달지 않는다(stillPreset). 서비스를 바꿔도 칸의 글은 두고, [설정 적용] 때 그때의 서비스 자리에 저장된다(예전
//     [키 저장]도 누른 때의 서비스에 저장했다).
//   · 연결 확인(POST /api/llm/test)은 폼의 프리셋·base_url과 키 칸에 넣은 키(없으면 저장된 키)로 GET /models — 넣은 키는 저장하지 않는다
//     (저장은 [설정 적용]). 서비스나 주소를 바꾸면 앞 확인의 결과(결과 줄·
```

api_view.js — 머리 주석(영어):

바꾸기 전:
```js
//     Changing the service or address clears the last connection check and drops an answer that arrives late (request counter);
//     a key save/delete answer that arrives after the service changed leaves the new service's key state alone. While checking,
```
바꾼 뒤:
```js
//     Changing the service or address clears the last connection check and drops an answer that arrives late (request counter).
//     The API key field is saved by Apply with the other settings (collect() sends API_KEY while the field holds text; the server
//     answers with a masked hint only) and the connection check uses the typed key, else the saved one; Delete is immediate after
//     a dialog, and its late answer leaves a newly chosen service's key state alone. While checking,
```

api_view.js — `html` — 첫 전환 안내:

바꾸기 전:
```js
      <div>${t("서비스를 고르고 API 키를 저장한 뒤 [연결 확인]으로 모델을 고르고, 왼쪽 아래 [설정 적용]을 누르세요. 적용하기 전까지는 지금 처리 방식 그대로입니다.")}</div>
```
바꾼 뒤:
```js
      <div>${t("서비스를 고르고 API 키를 넣은 뒤 [연결 확인]으로 모델을 고르고, 왼쪽 아래 [설정 적용]을 누르세요. 적용하기 전까지는 지금 처리 방식 그대로입니다.")}</div>
```

api_view.js — `html` — 키 칸, [키 저장] 없앰:

바꾸기 전:
```js
          <input type="password" id="api-key" class="grow" autocomplete="new-password" placeholder="${t("키를 넣고 [키 저장]을 누르세요")}"></div>
        <button id="api-key-save">${t("키 저장")}</button>
```
바꾼 뒤:
```js
          <input type="password" id="api-key" class="grow" autocomplete="new-password" aria-describedby="api-key-hint"
                 placeholder="${t("키를 넣으면 [설정 적용] 때 저장됩니다")}"></div>
```

api_view.js — `wire` — [키 저장] 배선 없앰:

바꾸기 전:
```js
  document.getElementById("api-base-url").addEventListener("input", resetCheck);   // 주소를 고쳐도 앞 주소로 확인한 결과는 맞지 않는다
  document.getElementById("api-key-save").addEventListener("click", saveKey);
```
바꾼 뒤:
```js
  document.getElementById("api-base-url").addEventListener("input", resetCheck);   // 주소를 고쳐도 앞 주소로 확인한 결과는 맞지 않는다
```

api_view.js — `refreshKeyHint`:

바꾸기 전:
```js
    else document.getElementById("api-key-hint").textContent = t("키를 저장하면 이 서비스에 기억됩니다");
```
바꾼 뒤:
```js
    else document.getElementById("api-key-hint").textContent = t("키를 넣고 [설정 적용]을 누르면 이 서비스에 기억됩니다");
```

api_view.js — `saveKey` → 새 `typedKey`·`keySaved`, `deleteKey` 위 주석:

바꾸기 전:
```js
/** [키 저장] — PUT /api/llm/api-key로 키를 즉시 저장하고 입력칸을 비운다(설정 적용과 무관). 기다리는 사이 서비스를 바꿨으면 키는 보낸
 *  서비스에 저장됐다고 알리기만 하고 지금 서비스의 키 상태는 건드리지 않는다(stillPreset). 입력칸은 보낸 키 그대로일 때만 비운다. */
async function saveKey() {
  const preset = document.getElementById("api-preset").value;
  const input = document.getElementById("api-key");
  const key = input.value.trim();
  if (!key) { log(t("API 키를 넣은 뒤 [키 저장]을 누르세요"), "log-warning"); return; }
  try {
    const r = await api.put("/api/llm/api-key", { preset, key });
    if (input.value.trim() === key) input.value = "";        // 기다리는 사이 새로 넣은 키는 지우지 않는다
    if (stillPreset(preset)) setKeyState(true, r.hint);
    log(t("{0} 키를 저장했습니다 ({1}) — 다시 시작하지 않아도 다음 대화부터 씁니다", presetName(preset), r.hint ?? ""), "log-success");
  } catch (err) { log(t("API 키를 저장하지 못했습니다: {0}", tErr(err)), "log-error"); }
}

/** [삭제] — 창으로 물은 뒤 DELETE /api/llm/api-key로 현재 프리셋의 저장 키를 지운다. 기다리는 사이 서비스를 바꿨으면 지금 서비스의 키 상태는
 *  건드리지 않는다(stillPreset — [키 저장]과 같은 규칙). 묻는 창과 지우는 요청이 도는 동안 버튼은 바쁨(busy.js) — 그동안의 누름(두 번 누르기·
 *  Enter)은 무시한다(창이 둘 뜨고 지우기가 두 번 가지 않게). 지워 [삭제]가 꺼지면(disabled — 포커스가 다음 프레임에 body로 떨어진다) 포커스는
 *  키 칸으로 — 답을 기다리는 사이 사용자가 다른 곳으로 옮겼으면(Tab으로 [연결 확인]·서비스 고르기) 그대로 둔다. */
```
바꾼 뒤:
```js
/** 키 칸에 넣은 글(앞뒤 빈칸 뺌, 없으면 "") — [설정 적용]이 API_KEY로 함께 보내고(collect), [연결 확인]이 그 키로 확인한다. 순수 읽기. */
function typedKey() {
  const input = document.getElementById("api-key");
  return input ? input.value.trim() : "";
}

/**
 * [설정 적용]이 끝난 뒤(llm.js onSaved — sent는 보낸 설정) — 서버가 키를 저장했으면(api_key_saved) 보낸 키 그대로인 칸만 비우고(기다리는 사이
 * 새로 넣은 글은 지우지 않는다) 힌트(끝 4자)를 단다. 보낸 서비스가 아직 지금 서비스일 때만 힌트·[삭제]를 바꾼다(stillPreset). 키는 응답에
 * 없다 — 힌트뿐. main.js는 이 뒤에 기준선을 다시 잡아 미적용 표시를 끈다.
 */
export function keySaved(result, sent) {
  if (!result || !result.ok || !result.api_key_saved || !sent || !sent.API_KEY) return;
  const input = document.getElementById("api-key");
  if (input && input.value.trim() === sent.API_KEY) input.value = "";
  if (stillPreset(sent.API_PRESET)) setKeyState(true, result.api_key_hint);
}

/** [삭제] — 창으로 물은 뒤 DELETE /api/llm/api-key로 현재 프리셋의 저장 키를 지운다. 기다리는 사이 서비스를 바꿨으면 지금 서비스의 키 상태는
 *  건드리지 않는다(stillPreset). 키 칸에 넣은 글은 그대로 둔다([설정 적용] 때 저장된다). 묻는 창과 지우는 요청이 도는 동안 버튼은
 *  바쁨(busy.js) — 그동안의 누름(두 번 누르기·Enter)은 무시한다(창이 둘 뜨고 지우기가 두 번 가지 않게). 지워 [삭제]가 꺼지면(disabled —
 *  포커스가 다음 프레임에 body로 떨어진다) 포커스는 키 칸으로 — 답을 기다리는 사이 사용자가 다른 곳으로 옮겼으면(Tab으로 [연결 확인]·서비스
 *  고르기) 그대로 둔다. */
```

api_view.js — `testConnection` 위 주석:

바꾸기 전:
```js
 * [연결 확인] — POST /api/llm/test로 모델 목록을 받아 기본 화면 모델 고르기(대화용이 앞)를 채운다. 실패는 서버의 쉬운 사유
```
바꾼 뒤:
```js
 * [연결 확인] — POST /api/llm/test로 모델 목록을 받아 기본 화면 모델 고르기(대화용이 앞)를 채운다. 키 칸에 넣은 키가 있으면 그 키로
 * 확인한다(key — 아직 저장 전, 서버는 저장하지 않는다), 없으면 저장된 키로. 실패는 서버의 쉬운 사유
```

api_view.js — `testConnection` — 넣은 키:

바꾸기 전:
```js
      base_url: document.getElementById("api-base-url").value.trim(),
```
바꾼 뒤:
```js
      base_url: document.getElementById("api-base-url").value.trim(),
      ...(typedKey() ? { key: typedKey() } : {}),
```

api_view.js — `collect` 위 주석:

바꾸기 전:
```js
/** 모듈 계약 — 프리셋·base_url·모델·컨텍스트·단가·가드 키를 모은다. 순수 읽기(폴링이 매초 부른다). */
```
바꾼 뒤:
```js
/** 모듈 계약 — 프리셋·base_url·모델·컨텍스트·단가·가드 키를 모은다. 키 칸에 글이 있으면 API_KEY도(스펙 2026-10-13 control-panel-ui §5-2 —
 *  [설정 적용] 때 함께 저장된다, 칸이 비면 키를 내지 않아 미적용 표시가 꺼진다). 순수 읽기(폴링이 매초 부른다). */
```

api_view.js — `collect`:

바꾸기 전:
```js
  };
  for (const p of PRICES) out[p.key] = numberOr(p.id, 0, parseFloat);
```
바꾼 뒤:
```js
  };
  if (typedKey()) out.API_KEY = typedKey();
  for (const p of PRICES) out[p.key] = numberOr(p.id, 0, parseFloat);
```


- [ ] **Step 4: `tabs/llm.js` — 저장 결과를 키 칸에, 메모리 예상에는 키를 싣지 않기**

llm.js — `refreshEstimate`:

바꾸기 전:
```js
  try {
    data = await api.post("/api/llm/vram-estimate", collectAllConfig());
```
바꾼 뒤:
```js
  const body = collectAllConfig();
  delete body.API_KEY;                 // 키 칸의 글은 예상과 무관하다 — 키를 다른 요청에 싣지 않는다([설정 적용]만 보낸다)
  try {
    data = await api.post("/api/llm/vram-estimate", body);
```

llm.js — `onSaved`:

바꾸기 전:
```js
/** 저장 결과 훅(main.js) — 성공했을 때만 model_select의 폴백 기준·숫자 저장값을 옮기고 첫 API 전환 안내를 내린다.
 * 거부면 API 설정 사유(base_url 등)를 API 화면 연결 카드에 한 줄로 보인다(S3 후속). */
export function onSaved(result) {
  if (result && result.ok) {
    modelSelect.markSaved();
```
바꾼 뒤:
```js
/** 저장 결과 훅(main.js) — 성공했을 때만 model_select의 폴백 기준·숫자 저장값을 옮기고 첫 API 전환 안내를 내린다. API 키 칸은 보낸 키가
 * 저장됐으면 비우고 힌트를 단다(sentAll — main.js가 보낸 설정 전체, api_view.keySaved — 아래 숫자 저장값 줄의 const sent와 이름이 겹치면
 * 호출 때 ReferenceError가 난다). 거부면 API 설정 사유(base_url·키 모양 등)를 API 화면 연결 카드에 한 줄로 보인다(S3 후속). */
export function onSaved(result, sentAll) {
  if (result && result.ok) {
    modelSelect.markSaved();
    apiView.keySaved(result, sentAll);
```


- [ ] **Step 5: `main.js` — 보낸 설정을 탭의 onSaved에 함께**

main.js — `applyConfig`:

바꾸기 전:
```js
  try {
    result = await api.put(askBeforeRestart ? "/api/config?defer_restart=1" : "/api/config", collectAll());
```
바꾼 뒤:
```js
  const sent = collectAll();     // 보낸 설정 — 탭 onSaved가 받는다(API 키 칸은 보낸 키 그대로일 때만 비운다)
  try {
    result = await api.put(askBeforeRestart ? "/api/config?defer_restart=1" : "/api/config", sent);
```

main.js — `applyConfig`:

바꾸기 전:
```js
    if (mod.onSaved) mod.onSaved(result);
```
바꾼 뒤:
```js
    if (mod.onSaved) mod.onSaved(result, sent);
```


- [ ] **Step 6: `tabs/monitoring/status_card.js` — 키·주소 안내를 [설정 적용]까지**

status_card.js — `reasonSentence`:

바꾸기 전:
```js
  if (tpl === REASON_KEY_MISSING) return t("API 키가 저장돼 있지 않습니다 — 대화 모델 탭에서 키를 넣으세요");
  if (tpl === REASON_KEY_REJECTED) return t("API 키가 거부됐습니다 — 대화 모델 탭에서 키를 확인하세요");
  if (tpl === REASON_NO_ADDRESS) return t("서비스 주소가 비어 있습니다 — 대화 모델 탭에서 주소를 넣으세요");
```
바꾼 뒤:
```js
  if (tpl === REASON_KEY_MISSING) return t("API 키가 저장돼 있지 않습니다 — 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요");
  if (tpl === REASON_KEY_REJECTED) return t("API 키가 거부됐습니다 — 대화 모델 탭에서 키를 다시 넣고 [설정 적용]을 누르세요");
  if (tpl === REASON_NO_ADDRESS) return t("서비스 주소가 비어 있습니다 — 대화 모델 탭에서 주소를 넣고 [설정 적용]을 누르세요");
```


- [ ] **Step 7: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_7_task2.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "서비스를 고르고 API 키를 넣은 뒤 [연결 확인]으로 모델을 고르고, 왼쪽 아래 [설정 적용]을 누르세요. 적용하기 전까지는 지금 처리 방식 그대로입니다.",
    "ctx": "",
    "en": "Choose a service, enter its API key, pick a model with [Check connection], then press [Apply settings] at the bottom left. Until you apply, chats keep running where they do now."
  },
  {
    "ko": "키를 넣으면 [설정 적용] 때 저장됩니다",
    "ctx": "",
    "en": "The key is saved when you press [Apply settings]"
  },
  {
    "ko": "키를 넣고 [설정 적용]을 누르면 이 서비스에 기억됩니다",
    "ctx": "",
    "en": "Enter a key and press [Apply settings] to remember it for this service"
  },
  {
    "ko": "API 키가 저장돼 있지 않습니다 — 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요",
    "ctx": "",
    "en": "No API key is saved - enter the key on the Chat model tab and press [Apply settings]"
  },
  {
    "ko": "API 키가 거부됐습니다 — 대화 모델 탭에서 키를 다시 넣고 [설정 적용]을 누르세요",
    "ctx": "",
    "en": "The API key was rejected - enter the key again on the Chat model tab and press [Apply settings]"
  },
  {
    "ko": "서비스 주소가 비어 있습니다 — 대화 모델 탭에서 주소를 넣고 [설정 적용]을 누르세요",
    "ctx": "",
    "en": "The service address is empty - enter it on the Chat model tab and press [Apply settings]"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 `web: +6 −10`(옛 [키 저장] 문구들 — 버튼 이름·"키를 넣고 [키 저장]을 누르세요"·저장 결과 줄 등을 지운다, 1667 → 1663개).

- [ ] **Step 8: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `197 passed`(웹 계약 185·문구 게이트 12)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검: Node 문법 검사 — `tabs/llm/api_view.js`·`tabs/llm.js`·`main.js`·`tabs/monitoring/status_card.js`.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js OpenMascotAI_Server/Ui/web/js/tabs/llm.js OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring/status_card.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): API 키는 [설정 적용]으로 — [키 저장] 없앰, 키 칸에 글이 있으면 미적용(탭 점·'변경 있음 (재시작 없음)'), 저장되면 보낸 키 그대로인 칸만 비우고 힌트(onSaved에 보낸 설정을 넘김 — 매개변수 이름 sentAll), [연결 확인]은 넣은 키로, 서비스를 바꿔도 칸의 글은 남김, 메모리 예상 요청에는 키를 싣지 않음, 홈 상태 카드의 키·주소 안내도 [설정 적용]까지

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 3: 웹 — [설정 적용]은 바뀐 것이 있을 때만, 처리 방식은 고르기만 하고 [설정 적용]이 창으로 묻고 저장, 결과 줄은 합니다체

- **바뀐 것이 없으면 [설정 적용]을 누를 수 없다**(스펙 §5-2): 예전에는 바뀐 것이 없어도 눌러 서버를 다시 시작하는 길이었다 — 그 길은 홈의 [다시 시작]이다. 버튼은 `disabled`가 아니라 `js/busy.js`의 `setBusy`(저장·다시 시작하는 동안 — 바쁨)·`setBlocked`(바뀐 것이 없을 때 — 막힘)로 `aria-disabled`를 단다 — 방금 [설정 적용]을 누른 키보드 사용자의 포커스가 저장이 끝나 버튼이 막혀도 버튼에 남는다(예전에는 저장하는 동안 `disabled`가 되어 포커스가 body로 떨어졌다 — 5a 최종 검토 메모). 그동안의 누름은 처리기 맨 앞에서 무시한다(`if (applying || overall === "restarting" || !dirty.isDirty()) return;`). 막혀 있을 때 풍선 "바뀐 설정이 없습니다 — 서버만 다시 시작하려면 홈에서 [다시 시작]을 누르세요", 바뀌었을 때는 예전처럼 "바뀐 탭: …", 풍선이 없으면 `title`을 지운다(빈 풍선을 화면 낭독기가 읽지 않게). `restartLikely()`는 이제 "바뀐 키 중 관리 패널 전용이 아닌 것이 있다"만 본다(바뀐 것이 없는 [설정 적용]이 없어졌다).
- **처리 방식(대화 모델 탭 맨 위 '어디서 대화를 처리할까요?' 카드)은 고르기만 한다**: `oma:set-provider-mode`는 폼(대화 모델 탭 화면)만 바꾸고 미적용 표시를 켠다 — 창도 저장도 하지 않는다(6단계까지는 고르는 즉시 창 → 다른 미적용 변경까지 저장·재시작). 6단계 검토가 그 창 뒤에 더한 알림("묻는 사이 … [외부 서비스 (API)]를 한 번 더 눌러 주세요")도 창과 함께 없어진다 — 이제 [설정 적용]의 창이 다시 보고 다시 누를 버튼([설정 적용])을 말한다(같은 규칙). 모델 없이 외부 서비스를 고르면 그 화면 맨 위 안내 카드(`#api-setup-note`)를 켠다(예전 첫 전환의 탭 이동·알림 한 줄은 없앤다 — 그 카드는 이미 대화 모델 탭에 있다). 저장된 방식으로 되돌리면 미적용 표시가 꺼진다.
- **[설정 적용]이 바뀌는 결과를 창으로 묻는다**: 폼의 처리 방식(`formProviderMode()`)이 저장된 것(`savedMode`)과 다르면 `modeDialog(mode)` — 제목 "대화를 외부 서비스에서 처리하도록 저장할까요?"·"대화를 이 컴퓨터에서 처리하도록 저장할까요?", 본문(외부 서비스면 고른 모델·대화 내용이 그 서비스로 나감·요금·목소리 등은 이 컴퓨터·리얼톡 요금, 이 컴퓨터면 "대화 모델 탭에서 고른 대화 모델로 이 컴퓨터에서 대화합니다 — 대화 내용은 밖으로 나가지 않습니다(웹 검색을 켜 두면 검색어만 나갑니다)."), 서버가 켜져 있으면 "저장하면 서버를 다시 시작합니다."와 끊기는 것·걸리는 시간(6단계 최종 검토가 다시 시작을 묻는 창 모두에 단 공용 줄 `restartCostText(mode)` — 바꿀 처리 방식 기준, 그대로 둔다)·버튼 [저장하고 다시 시작], 꺼져 있으면 "다음에 서버를 켤 때부터 적용됩니다."·버튼 [저장], 되돌리는 곳. "[설정 적용]을 누르지 않은 다른 설정 변경도 함께 저장됩니다" 줄은 뺀다(이제 [설정 적용] 자신의 창이다). 창이 열린 동안 서버가 켜지거나 꺼졌으면(창이 말한 다시 시작 여부와 달라진다) 저장하지 않고 "묻는 사이 서버 상태가 바뀌어 저장하지 않았습니다 — [설정 적용]을 다시 누르세요". 처리 방식이 그대로면 예전처럼 다시 시작이 필요할 때만 `restartDialog`.
- **외부 서비스인데 모델을 고르지 않았으면 창보다 먼저 막는다**(서버도 400으로 거부한다 — 창에 동의한 뒤 빨간 실패를 보지 않게): 대화 모델 탭 `validateConfig`가 문제로 내고 "설정을 적용하지 않았습니다 — [연결 확인]을 누른 뒤 외부 서비스의 모델을 고르세요", 그 자리로 옮긴다(`api_view.revealModelPick` — 받은 목록이 있으면 모델 고르기 칸, 없으면 [연결 확인]에 포커스). 알림 한 줄에 대시가 겹치지 않게 사유 문장은 할 일로만 썼다.
- **결과 줄을 합니다체로**: "설정 저장됨 — …" → "설정을 저장했습니다 — 서버를 다시 시작합니다"(외부 서비스면 "…(외부 서비스로 대화하면 몇 초면 끝납니다)" — 예전 "(API 모드는 모델 로딩이 없어 빠릅니다)"), "… 서버를 다시 시작해야 반영되는 변경이 있습니다", "… 재시작 없이 반영됐습니다", "… 다음에 서버를 켤 때 반영됩니다", "설정을 저장했습니다 — 홈에서 [다시 시작]을 누르면 반영됩니다"(저장 뒤 다시 시작을 [나중에 하기]로 닫았을 때). 실패 "설정을 저장하지 못했습니다: {0}"(예전 "설정 저장 실패: {0}"), 서버 경고 "확인할 것: {0}"(예전 "설정 경고: {0}").

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (머리 주석·import, `oma:go-tab` 위 주석, `restartLikely`, `modeDialog`, `oma:set-provider-mode` 처리, `updateApplyButton`, `applyConfig`·`offerRestart`의 결과 줄, `blockedByInvalidFields` 주석, [설정 적용] 처리)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm.js` (머리 주석, `validateConfig`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js` (새 `revealModelPick`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js` (머리 주석, `init` 주석)
- Modify: `OpenMascotAI_Server/Ui/web/js/busy.js` (머리 주석 — 부르는 곳)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

[설정 적용]의 `disabled`(6단계 최종 검토가 고정한 [변경 취소] 표시 줄 `… || disabled;` 포함 — 바쁨 이름이 `busy`가 된다)·고르는 즉시 창·옛 결과 줄·첫 전환의 탭 이동을 고정하던 테스트를 새 꼴로 고치고(위에서 아래 순서 — 첫 전환 테스트는 이름도 `test_provider_pick_only_changes_the_form_and_guides_a_first_api_switch`로), 끝에 Task 3 계약 둘을 덧붙인다:

test_web_ui_static.py — `test_main_wires_dirty_indicator_and_restart_confirm`:

바꾸기 전:
```python
                   'classList.toggle("dirty"', "result.restarted", "다음 서버 시작 시 반영",
                   '"beforeunload"', 'createElement("small")', "state.status.running",
                   # 기존 실패 경로 계약은 그대로
                   "설정 저장 실패", "onSaved({ ok: false"):
```
바꾼 뒤:
```python
                   'classList.toggle("dirty"', "result.restarted", "다음에 서버를 켤 때 반영",
                   '"beforeunload"', 'createElement("small")', "state.status.running",
                   # 기존 실패 경로 계약은 그대로(문장만 합니다체 — 계획 7)
                   "설정을 저장하지 못했습니다", "onSaved({ ok: false"):
```

test_web_ui_static.py — `test_first_api_switch_goes_to_llm_tab_without_saving` → 새 이름 `test_provider_pick_only_changes_the_form_and_guides_a_first_api_switch`:

바꾸기 전:
```python
def test_first_api_switch_goes_to_llm_tab_without_saving():
    """U6: 대상이 API이고 모델 ID가 비어 있으면 저장하지 않고 화면만 바꾼 뒤 LLM 탭으로 안내한다. 되돌리기 경로는 유지."""
    main = _read("main.js")
    start = main.index('window.addEventListener("oma:set-provider-mode"')
    handler = main[start:main.index("\n});", start)]
    first = handler[handler.index('if (mode === "api" && !llm.apiModelId())'):]
    first = first[:first.index("return;")]
    assert "applyConfig()" not in first and "window.confirm(" not in first, "첫 전환은 저장·확인 없이"
    assert 'llm.setProviderMode("api")' in first and 'showTab("llm")' in first and "llm.showApiSetupNote(true)" in first
    assert "if (mode === savedMode) { llm.setProviderMode(mode); dirty.recheck(); return; }" in handler
    assert handler.index("if (mode === savedMode)") < handler.index('if (mode === "api" && !llm.apiModelId())')
```
바꾼 뒤:
```python
def test_provider_pick_only_changes_the_form_and_guides_a_first_api_switch():
    """U6·스펙 2026-10-13 control-panel-ui §5-2(계획 7): 처리 방식 고르기는 폼(대화 모델 탭 화면)만 바꾼다 — 창·저장 없이 미적용 표시만 켠다.
    모델 없이 외부 서비스를 고르면 안내 카드를 켜고(저장된 모드로 되돌리면 끈다), 모델을 고르기 전에는 [설정 적용]이 막힌다."""
    main = _read("main.js")
    start = main.index('window.addEventListener("oma:set-provider-mode"')
    handler = main[start:main.index("\n});", start)]
    assert "confirmDialog(" not in handler and "applyConfig(" not in handler and "async" not in handler, "고르기는 저장·창 없이"
    order = ["if (applying) return;", 'failedTabs.has("llm")', "if (mode === llm.providerMode()) return;", "llm.setProviderMode(mode);",
             'llm.showApiSetupNote(mode === "api" && mode !== savedMode && !llm.apiModelId());', "dirty.recheck();"]
    assert [handler.index(x) for x in order] == sorted(handler.index(x) for x in order)
```

test_web_ui_static.py — `test_number_fields_explain_on_change_and_block_apply`:

바꾸기 전:
```python
    assert click.index("blockedByInvalidFields()") < click.index("await confirmDialog(restartDialog())"), "막힐 저장을 두고 재시작을 묻지 않는다"
    block = _fn_body(main, "function blockedByInvalidFields(")
    assert "mod.validateConfig" in block and "liveTabs()" in block and ".reveal()" in block
    mode = main[main.index('window.addEventListener("oma:set-provider-mode"'):]
    mode = mode[:mode.index("\n});")]
    assert mode.index("blockedByInvalidFields()") < mode.index("await applyConfig()"), "모드 전환 저장도 같은 검사"
```
바꾼 뒤:
```python
    # 막힐 저장을 두고 묻지 않는다 — 처리 방식 창·재시작 창 모두 칸 검사 뒤(처리 방식 전환도 [설정 적용]이 저장한다 — 계획 7)
    assert click.index("blockedByInvalidFields()") < click.index("await confirmDialog(modeDialog(mode))") \
        < click.index("await confirmDialog(restartDialog())"), "막힐 저장을 두고 묻지 않는다"
    block = _fn_body(main, "function blockedByInvalidFields(")
    assert "mod.validateConfig" in block and "liveTabs()" in block and ".reveal()" in block
```

test_web_ui_static.py — `test_w3_apply_button_tells_a_restart_from_an_immediate_apply`:

바꾸기 전:
```python
                   't("설정 저장됨 — 재시작 없이 반영됐습니다")'):
        assert needle in main, f"main.js: {needle} 누락"
    likely = _fn_body(main, "function restartLikely(")
    assert "panelOnlyKeys.has(" in likely and "!keys.length" in likely, "바뀐 키가 없으면(서버가 예전처럼 재시작) 재시작으로 본다"
```
바꾼 뒤:
```python
                   't("설정을 저장했습니다 — 재시작 없이 반영됐습니다")'):
        assert needle in main, f"main.js: {needle} 누락"
    likely = _fn_body(main, "function restartLikely(")
    # 바뀐 것이 없으면 [설정 적용]을 누를 수 없다(스펙 2026-10-13 control-panel-ui §5-2 — 계획 7) — 예전의 "바뀐 키가 없으면 재시작" 갈래는 없다
    assert "return dirty.changedKeys().some((k) => !panelOnlyKeys.has(k));" in likely and "!keys.length" not in likely
```

test_web_ui_static.py — `test_w3_apply_button_tells_a_restart_from_an_immediate_apply`:

바꾸기 전:
```python
    assert "다음 서버 시작 시 반영" in apply, "꺼진 서버에 재시작 키를 저장한 경우의 안내는 그대로"
```
바꾼 뒤:
```python
    assert "다음에 서버를 켤 때 반영" in apply, "꺼진 서버에 재시작 키를 저장한 경우의 안내는 그대로"
```

test_web_ui_static.py — `test_home_db_card_notice_click_and_restart_wording`:

바꾸기 전:
```python
    assert 't("설정 저장됨 — 홈에서 [다시 시작]을 누르면 반영됩니다")' in _read("main.js")
```
바꾼 뒤:
```python
    assert 't("설정을 저장했습니다 — 홈에서 [다시 시작]을 누르면 반영됩니다")' in _read("main.js")
```

test_web_ui_static.py — `test_home_db_card_notice_click_and_restart_wording`:

바꾸기 전:
```python
    for text in ("설정 저장됨 — 서버를 다시 시작합니다 (API 모드는 모델 로딩이 없어 빠릅니다)", "설정 저장됨 — 서버를 다시 시작합니다",
                 "설정 저장됨 — 서버를 다시 시작해야 반영되는 변경이 있습니다"):
```
바꾼 뒤:
```python
    for text in ("설정을 저장했습니다 — 서버를 다시 시작합니다(외부 서비스로 대화하면 몇 초면 끝납니다)", "설정을 저장했습니다 — 서버를 다시 시작합니다",
                 "설정을 저장했습니다 — 서버를 다시 시작해야 반영되는 변경이 있습니다"):
```

test_web_ui_static.py — `test_main_and_home_confirms_are_panel_dialogs`:

바꾸기 전:
```python
    for needle in ('t("대화를 외부 서비스에서 처리할까요?")', 't("대화를 이 컴퓨터에서 처리할까요?")', 't("외부 서비스로 바꾸기")',
                   't("이 컴퓨터로 바꾸기")', "dirty.isDirty() && t(", "running ? t(", 't("\'어디서 대화를 처리할까요?\' 카드에서 언제든 다시 바꿀 수 있습니다.")',
                   'running ? t("저장하면 서버를 다시 시작합니다.") : t("다음에 서버를 켤 때부터 적용됩니다."),',
                   "running && restartCostText(mode),"):
        assert needle in mode, f"modeDialog: {needle} 누락"
    assert "danger" not in mode
```
바꾼 뒤:
```python
    # 처리 방식은 [설정 적용]이 저장한다(계획 7) — 창은 바뀌는 결과·다시 시작 여부를 말하고 버튼은 [설정 적용]의 일(저장·저장하고 다시 시작)
    for needle in ('t("대화를 외부 서비스에서 처리하도록 저장할까요?")', 't("대화를 이 컴퓨터에서 처리하도록 저장할까요?")',
                   'confirm: running ? t("저장하고 다시 시작") : t("저장")', "running ? t(",
                   't("\'어디서 대화를 처리할까요?\' 카드에서 언제든 다시 바꿀 수 있습니다.")',
                   'running ? t("저장하면 서버를 다시 시작합니다.") : t("다음에 서버를 켤 때부터 적용됩니다."),',
                   "running && restartCostText(mode),"):
        assert needle in mode, f"modeDialog: {needle} 누락"
    assert "danger" not in mode and "dirty.isDirty()" not in mode and "외부 서비스로 바꾸기" not in mode
```

test_web_ui_static.py — `test_main_and_home_recheck_after_the_dialog`:

바꾸기 전:
```python
    sw = main[main.index('window.addEventListener("oma:set-provider-mode"'):]
    sw = sw[:sw.index("\n});")]
    order = ["const wasRunning = running;", "await confirmDialog(modeDialog(mode))",
             'if (applying || overall === "restarting" || running !== wasRunning) {', "llm.setProviderMode(mode);\n  if (blockedByInvalidFields())"]
    assert [sw.index(x) for x in order] == sorted(sw.index(x) for x in order)
    # 그만둔 까닭과 다시 누를 버튼 — 버튼은 대화 모델 탭 맨 위 카드의 이름 그대로(바꾸려던 쪽)
    assert ('report(mode === "api" ? t("묻는 사이 서버 상태가 바뀌어 바꾸지 않았습니다 — [외부 서비스 (API)]를 한 번 더 눌러 주세요")\n'
            '      : t("묻는 사이 서버 상태가 바뀌어 바꾸지 않았습니다 — [이 컴퓨터 (그래픽카드)]를 한 번 더 눌러 주세요"), "log-warning");') in sw
    pm = _read("tabs/llm/provider_mode.js")
    assert '<button id="llm-mode-local" class="active">${t("이 컴퓨터 (그래픽카드)")}</button>' in pm
    assert '<button id="llm-mode-api">${t("외부 서비스 (API)")}</button>' in pm
    click = main[main.index('getElementById("apply-btn").addEventListener'):]
    click = click[:click.index("\n});")]
    order = ["if (running && restart) {", "await confirmDialog(restartDialog())", 'if (applying || overall === "restarting") {',
             "applying = true;"]
    assert [click.index(x) for x in order] == sorted(click.index(x) for x in order)
```
바꾼 뒤:
```python
    click = main[main.index('getElementById("apply-btn").addEventListener'):]
    click = click[:click.index("\n});")]
    # 처리 방식이 바뀐 [설정 적용](계획 7) — 창이 말한 '다시 시작하는지'가 그대로인지(서버가 켜지거나 꺼졌으면 저장하지 않는다)·다시 시작 중·저장 중
    order = ["if (mode !== savedMode) {", "const wasRunning = running;", "await confirmDialog(modeDialog(mode))",
             'if (applying || overall === "restarting" || running !== wasRunning) {',
             'report(t("묻는 사이 서버 상태가 바뀌어 저장하지 않았습니다 — [설정 적용]을 다시 누르세요"), "log-warning");',
             "} else if (running && restart) {", "await confirmDialog(restartDialog())", 'if (applying || overall === "restarting") {',
             "applying = true;"]
    assert [click.index(x) for x in order] == sorted(click.index(x) for x in order)
    # 처리 방식 카드의 버튼 이름(첫 전환 안내 카드가 [이 컴퓨터 (그래픽카드)]로 그만두는 길을 말한다)
    pm = _read("tabs/llm/provider_mode.js")
    assert '<button id="llm-mode-local" class="active">${t("이 컴퓨터 (그래픽카드)")}</button>' in pm
    assert '<button id="llm-mode-api">${t("외부 서비스 (API)")}</button>' in pm
```

test_web_ui_static.py — `test_chat_model_tab_dialogs_and_merged_model_delete_confirm` — [변경 취소] 표시 줄:

바꾸기 전:
```python
    assert 'if (revert) revert.hidden = !isDirty || disabled;' in _read("main.js"), "[변경 취소]는 적용하지 않은 변경이 있을 때만 보인다"
```
바꾼 뒤:
```python
    assert 'if (revert) revert.hidden = !isDirty || busy;' in _read("main.js"), "[변경 취소]는 적용하지 않은 변경이 있을 때만 보인다(저장·다시 시작하는 동안은 숨는다)"
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_apply_button_is_unavailable_while_nothing_changed_and_keeps_focus():
    """계획 7 Task 3 — 스펙 2026-10-13 control-panel-ui §5-2: 바뀐 것이 없으면 [설정 적용]을 누를 수 없다(서버만 다시 시작하려면 홈의 [다시 시작] —
    풍선이 그 길을 말한다). 누를 수 없는 동안(바뀐 것 없음 — 막힘, 저장·다시 시작하는 동안 — 바쁨)은 disabled가 아니라 aria-disabled(공용
    busy.js setBlocked·setBusy)라 방금 누른 키보드 사용자의 포커스가 버튼에 남는다(예전에는 저장하는 동안 disabled가 되어 body로 떨어졌다).
    그동안의 누름은 처리기가 맨 먼저 무시한다."""
    main = _read("main.js")
    assert 'import { setBlocked, setBusy } from "./busy.js";' in main
    upd = _fn_body(main, "function updateApplyButton(")
    assert "btn.disabled" not in upd and ".disabled = " not in upd, "disabled는 누른 버튼의 포커스를 body로 떨어뜨린다"
    assert 'const busy = applying || overall === "restarting";' in upd
    assert upd.index("setBusy(btn, busy);") < upd.index("setBlocked(btn, !busy && !isDirty);"), "바쁨 먼저 — 바쁜 동안 막힘을 풀어도 aria-disabled가 남는다"
    assert 't("바뀐 설정이 없습니다 — 서버만 다시 시작하려면 홈에서 [다시 시작]을 누르세요")' in upd
    assert 'btn.removeAttribute("title");' in upd and 'btn.classList.toggle("dirty", isDirty && !busy);' in upd
    assert "if (revert) revert.hidden = !isDirty || busy;" in upd
    click = main[main.index('getElementById("apply-btn").addEventListener'):]
    click = click[:click.index("\n});")]
    assert click.index('if (applying || overall === "restarting" || !dirty.isDirty()) return;') < click.index("blockedByInvalidFields()")
    assert "main.js([설정 적용]" in _read("busy.js"), "busy.js 머리의 부르는 곳"


def test_provider_mode_is_saved_by_apply_after_a_dialog():
    """계획 7 Task 3 — 스펙 2026-10-13 control-panel-ui §5-2: 처리 방식(로컬/외부 서비스)은 고르기만 하고 [설정 적용]이 저장한다 — 그때 바뀌는
    결과(대화가 그 서비스로 나감·요금·리얼톡 요금, 이 컴퓨터면 대화가 밖으로 나가지 않음)와 다시 시작 여부를 창으로 알린다(modeDialog — 버튼은
    저장·저장하고 다시 시작). 외부 서비스인데 모델을 고르지 않았으면 창을 띄우기 전에 막고 [연결 확인](받은 목록이 있으면 모델 칸)으로 옮긴다.
    결과 줄은 합니다체("설정을 저장했습니다 — …")이고 'API 모드'·'모델 로딩' 같은 말을 쓰지 않는다."""
    main = _read("main.js")
    mode = _fn_body(main, "function modeDialog(")
    for needle in ('t("OpenAI·Anthropic·Google 같은 서비스를 빌려 대화 모델 탭에서 고른 {0} 모델로 대화합니다 — 대화 내용이 그 서비스로 나가고, 쓴 만큼 요금이 나갑니다.", llm.apiModelId())',
                   't("대화 모델 탭에서 고른 대화 모델로 이 컴퓨터에서 대화합니다 — 대화 내용은 밖으로 나가지 않습니다(웹 검색을 켜 두면 검색어만 나갑니다).")',
                   "toApi && t(\"목소리·감정 분석·음성 인식은 계속 이 컴퓨터에서 처리합니다.\")",
                   't("저장하면 서버를 다시 시작합니다.")', "running && restartCostText(mode),", 't("다음에 서버를 켤 때부터 적용됩니다.")'):
        assert needle in mode, f"modeDialog: {needle} 누락"
    llm = _read("tabs/llm.js")
    check = _fn_body(llm, "export function validateConfig(")
    assert check.index('if (providerMode() === "api" && !apiView.modelId()) {') < check.index("for (const f of sentFields())")
    assert 't("[연결 확인]을 누른 뒤 외부 서비스의 모델을 고르세요")' in check and "reveal: apiView.revealModelPick" in check
    reveal = _fn_body(_read("tabs/llm/api_view.js"), "export function revealModelPick(")
    assert 'document.getElementById(modelList.length ? "api-model-pick" : "api-test")' in reveal and "target.focus();" in reveal
    apply = _fn_body(main, "async function applyConfig(")
    texts = [s for s in _t_literals(apply) if s.startswith("설정")]
    assert texts and all(s.startswith(("설정을 저장했습니다 — ", "설정을 저장하지 못했습니다")) for s in texts), texts
    assert not [s for s in _t_literals(main) if "API 모드" in s or "로딩" in s or s.startswith("설정 저장됨")]
    pm = _read("tabs/llm/provider_mode.js")
    assert "동작은 그대로다" not in pm and "저장은\n// [설정 적용]이 한다" in pm
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: FAIL — `10 failed, 177 passed` — `test_main_wires_dirty_indicator_and_restart_confirm`, `test_provider_pick_only_changes_the_form_and_guides_a_first_api_switch`, `test_number_fields_explain_on_change_and_block_apply`, `test_w3_apply_button_tells_a_restart_from_an_immediate_apply`, `test_home_db_card_notice_click_and_restart_wording`, `test_main_and_home_confirms_are_panel_dialogs`, `test_main_and_home_recheck_after_the_dialog`, `test_chat_model_tab_dialogs_and_merged_model_delete_confirm`([변경 취소] 표시 줄), 새 `test_apply_button_is_unavailable_while_nothing_changed_and_keeps_focus`·`test_provider_mode_is_saved_by_apply_after_a_dialog`.

- [ ] **Step 3: `main.js` — [설정 적용]이 처리 방식을 묻고 저장, 누를 수 없을 때, 결과 줄**

main.js — 머리 주석:

바꾸기 전:
```js
// 설정 적용 버튼(숫자 칸 검사 → PUT /api/config + 미적용 강조 + 다시 시작 확인 창), 미적용 탭 점·변경 취소, 로컬↔API 모드 전환 요청,
// 언어 토글, '고급 설정 보기' 스위치 부팅(view.js), 프로그램 종료(확인 창), 부팅 실패 카드·관리 서버 연결 끊김 배너.
```
바꾼 뒤:
```js
// 설정 적용 버튼(바뀐 것이 없으면 누를 수 없다 → 칸 검사 → 처리 방식이 바뀌었으면 그 결과를 묻는 창·아니면 다시 시작 확인 창 → PUT /api/config
// + 미적용 강조), 미적용 탭 점·변경 취소, 처리 방식 고르기(대화 모델 탭 맨 위 카드 — 폼만 바꾸고 저장은 [설정 적용], 스펙 2026-10-13
// control-panel-ui §5-2), 언어 토글, '고급 설정 보기' 스위치 부팅(view.js), 프로그램 종료(확인 창), 부팅 실패 카드·관리 서버 연결 끊김 배너.
```

main.js — 머리 주석:

바꾸기 전:
```js
//     sidebar tab switch, the Apply button (number-field check, then PUT /api/config with dirty highlight and
//     restart confirm), per-tab dirty dots and "discard changes", the local↔API provider-mode request from the
//     chat-model tab's top card, the language toggle, the "show advanced settings" switch (view.js), Exit (with a confirm when
```
바꾼 뒤:
```js
//     sidebar tab switch, the Apply button (unavailable while nothing changed; field checks, then a dialog about a provider-mode
//     change or a restart, then PUT /api/config with dirty highlight), per-tab dirty dots and "discard changes", the provider-mode
//     pick from the chat-model tab's top card (form only - Apply saves it), the language toggle, the "show advanced settings"
//     switch (view.js), Exit (with a confirm when
```

main.js — import 줄:

바꾸기 전:
```js
import { connect, on } from "./ws.js";
```
바꾼 뒤:
```js
import { connect, on } from "./ws.js";
import { setBlocked, setBusy } from "./busy.js";
```

main.js — `oma:go-tab` 처리:

바꾸기 전:
```js
// ── 설정 적용 버튼 (스펙 2026-09-07 apply-dirty-indicator §3-2·§3-3) ──────────
// 실행 중에도 탭·버튼을 잠그지 않는다. 대신 "폼 ≠ 마지막 저장"을 버튼 강조로 알리고,
// 실행 중 적용(= 전 프로세스 재시작)은 확인창을 거친다. clean이어도 버튼은 눌린다 —
// 판정에 구멍이 있어도 적용 자체가 막히면 안 된다.
```
바꾼 뒤:
```js
// ── 설정 적용 버튼 (스펙 2026-09-07 apply-dirty-indicator §3-2·§3-3, 2026-10-13 control-panel-ui §5-2) ──────────
// 실행 중에도 탭·버튼을 잠그지 않는다. 대신 "폼 ≠ 마지막 저장"을 버튼 강조로 알리고, 실행 중 적용(= 전 프로세스 재시작)은 확인창을
// 거친다. 바뀐 것이 없으면 [설정 적용]을 누를 수 없다(스펙 §5-2 — 예전에는 바뀐 것이 없어도 눌러 서버를 다시 시작했다). 서버만 다시
// 시작하려면 홈의 [다시 시작].
```

main.js — `restartLikely`:

바꾸기 전:
```js
 * 지금 [설정 적용]을 누르면 서버를 다시 시작해야 할 것 같은가(웹의 짐작, 보고서 F17) — 바뀐 키 중 관리 패널 전용이 아닌 것이
 * 있으면 참. 바뀐 키가 하나도 없어도 참이다(서버는 예전처럼 재시작한다). 최종 판정은 서버다(기동 시점 설정·표기 차이) —
 * 거짓으로 짐작하고 묻지 않은 저장은 서버가 restart_deferred로 되돌려 주고 그때 묻는다(applyConfig·offerRestart).
 */
function restartLikely() {
  const keys = dirty.isDirty() ? dirty.changedKeys() : [];
  return !keys.length || keys.some((k) => !panelOnlyKeys.has(k));
```
바꾼 뒤:
```js
 * 지금 [설정 적용]을 누르면 서버를 다시 시작해야 할 것 같은가(웹의 짐작, 보고서 F17) — 바뀐 키 중 관리 패널 전용(panel_only_keys — API 키
 * 칸도 든다)이 아닌 것이 있으면 참. 바뀐 것이 없으면 [설정 적용]을 누를 수 없다(스펙 2026-10-13 control-panel-ui §5-2). 최종 판정은
 * 서버다(기동 시점 설정·표기 차이) — 거짓으로 짐작하고 묻지 않은 저장은 서버가 restart_deferred로 되돌려 주고 그때 묻는다
 * (applyConfig·offerRestart).
 */
function restartLikely() {
  return dirty.changedKeys().some((k) => !panelOnlyKeys.has(k));
```

main.js — `modeDialog`:

바꾸기 전:
```js
// 로컬↔API 전환 창(대화 모델 탭 맨 위 카드) — 무엇이 바뀌고 무엇이 그대로인지·요금·다시 시작 여부·되돌리는 곳을 한 번에.
// API로 가는 창은 모델 ID가 이미 정해져 있을 때만 뜬다(비어 있으면 아래 첫 전환 경로가 대화 모델 탭으로 안내한다).
/** mode("api" | "local")로 바꿀 때의 창 — 어디서 처리하는지(API면 쓸 모델·대화가 밖으로 나감·요금, 리얼톡 요금), 미적용 변경 동반 저장,
 *  다시 시작 여부(켜져 있으면 끊기는 것·걸리는 시간 — 다시 시작을 묻는 다른 창과 같은 공용 restart_cost.js 줄, 바꿀 처리 방식 기준), 되돌리는
 *  곳. 관찰 발화 상한(observe_speak_max_per_hour)은 웹에 없어 리얼톡이 켜졌는지 모른다 — API면 늘 넣는다(스펙 §7-1). */
function modeDialog(mode) {
  const toApi = mode === "api";
  return {
    title: toApi ? t("대화를 외부 서비스에서 처리할까요?") : t("대화를 이 컴퓨터에서 처리할까요?"),
    items: [
      toApi ? t("OpenAI·Anthropic·Google 같은 서비스를 빌려 대화 모델 탭에서 고른 {0} 모델로 대화합니다 — 대화 내용이 그 서비스로 나가고, 쓴 만큼 요금이 나갑니다.", llm.apiModelId())
        : t("전에 저장한 대화 모델·그래픽카드·캐릭터 말투(LoRA) 설정으로 이 컴퓨터에서 대화합니다."),
      toApi && t("목소리·감정 분석·음성 인식은 계속 이 컴퓨터에서 처리합니다."),
      toApi && t("리얼톡(화면을 보고 먼저 말 걸기)이 켜져 있으면 화면 사진을 보내는 요금도 계속 나갑니다 — 캐릭터 앱의 리얼톡 설정을 확인하세요."),
      dirty.isDirty() && t("[설정 적용]을 누르지 않은 다른 설정 변경도 함께 저장됩니다."),
```
바꾼 뒤:
```js
// 처리 방식이 바뀐 [설정 적용]의 창(대화 모델 탭 맨 위 카드 — 고르기만 하고 [설정 적용]으로 저장한다, 스펙 2026-10-13 control-panel-ui §5-2) —
// 바뀌는 결과(어디서 처리하는지·대화가 밖으로 나가는지·요금), 다시 시작 여부, 되돌리는 곳을 한 번에. 외부 서비스로 가는 창은 모델이 정해져
// 있을 때만 뜬다(비어 있으면 [설정 적용]이 그 전에 막는다 — llm.js validateConfig).
/** mode("api" | "local")로 바꿔 저장할 때의 창 — 어디서 처리하는지(외부 서비스면 쓸 모델·대화가 그 서비스로 나감·요금, 리얼톡 요금), 다시
 *  시작 여부(지금 서버 상태 — 켜져 있으면 끊기는 것·걸리는 시간은 다시 시작을 묻는 다른 창과 같은 공용 restart_cost.js 줄, 바꿀 처리 방식
 *  기준. 답을 받은 뒤 서버 상태가 바뀌었으면 저장하지 않는다), 되돌리는 곳. 관찰 발화 상한(observe_speak_max_per_hour)은 웹에 없어
 *  리얼톡이 켜졌는지 모른다 — 외부 서비스면 늘 넣는다(스펙 2026-09-10 §7-1). 다른 설정 변경도 함께 저장되는 것은 [설정 적용]이라 따로 말하지 않는다. */
function modeDialog(mode) {
  const toApi = mode === "api";
  return {
    title: toApi ? t("대화를 외부 서비스에서 처리하도록 저장할까요?") : t("대화를 이 컴퓨터에서 처리하도록 저장할까요?"),
    items: [
      toApi ? t("OpenAI·Anthropic·Google 같은 서비스를 빌려 대화 모델 탭에서 고른 {0} 모델로 대화합니다 — 대화 내용이 그 서비스로 나가고, 쓴 만큼 요금이 나갑니다.", llm.apiModelId())
        : t("대화 모델 탭에서 고른 대화 모델로 이 컴퓨터에서 대화합니다 — 대화 내용은 밖으로 나가지 않습니다(웹 검색을 켜 두면 검색어만 나갑니다)."),
      toApi && t("목소리·감정 분석·음성 인식은 계속 이 컴퓨터에서 처리합니다."),
      toApi && t("리얼톡(화면을 보고 먼저 말 걸기)이 켜져 있으면 화면 사진을 보내는 요금도 계속 나갑니다 — 캐릭터 앱의 리얼톡 설정을 확인하세요."),
```

main.js — `modeDialog`:

바꾸기 전:
```js
    confirm: toApi ? t("외부 서비스로 바꾸기") : t("이 컴퓨터로 바꾸기"),
  };
}

// 대화 모델 탭 맨 위 카드(tabs/llm/provider_mode.js)가 보내는 전환 요청 — 확인 → LLM 탭 화면 전환 → 평소의 적용 흐름
// (collectAll()에 새 모드가 실려 다른 탭의 미적용 변경과 함께 저장·재시작된다). "(미적용)" 표시는 저장이 끝나
// status.provider_mode가 바뀌면 그 카드가 거둔다.
//   · 폼(LLM 탭 화면)이 이미 그 모드면 할 일 없음.
//   · 저장된 모드로 되돌리는 요청은 화면만 되돌린다(확인·저장 없음) — 첫 API 전환에서 화면만 API로 바꾼 뒤
//     그만두는 길이기도 하다.
//   · 첫 API 전환(폼의 모델 ID가 빈 정상 경로, 보고서 U6) — 저장하면 서버가 400으로 거부해 빨간 "설정 저장 실패"만
//     남는다. 저장하지 않고 화면만 API로 바꾼 뒤 LLM 탭으로 옮겨 안내한다. 미적용 표시는 남고, 서비스·키·모델 ID를
//     고른 뒤 [설정 적용]이 평소대로 저장(실행 중이면 재시작 확인)한다.
//   · LLM 탭이 부팅에 실패했으면 모드를 바꿀 폼이 없다 — 안내만 남긴다(그 탭은 저장에서도 빠져 있다).
window.addEventListener("oma:set-provider-mode", async (e) => {
  if (applying || overall === "restarting") return;
```
바꾼 뒤:
```js
    confirm: running ? t("저장하고 다시 시작") : t("저장"),
  };
}

// 대화 모델 탭 맨 위 카드(tabs/llm/provider_mode.js)의 고르기 — 폼(대화 모델 탭 화면)만 바꾼다(스펙 2026-10-13 control-panel-ui §5-2): 미적용
// 표시가 켜지고(그 버튼의 "(미적용)"·탭 점·[설정 적용]), 저장은 [설정 적용]이 바뀌는 결과를 창으로 알린 뒤 한다(modeDialog). 저장된 처리
// 방식으로 되돌리면 표시가 꺼진다.
//   · 모델 없이 외부 서비스를 고르면 그 화면 맨 위 안내 카드를 켠다(보고서 U6) — 모델을 고르기 전에는 [설정 적용]이 막힌다(llm.js validateConfig).
//   · 저장하는 동안의 누름은 무시한다 — 저장이 끝나며 기준선을 다시 잡을 때 섞이지 않게.
//   · 대화 모델 탭이 부팅에 실패했으면 바꿀 화면이 없다 — 안내만 남긴다(그 탭은 저장에서도 빠져 있다).
window.addEventListener("oma:set-provider-mode", (e) => {
  if (applying) return;
```

main.js — `oma:set-provider-mode` 처리:

바꾸기 전:
```js
  if (mode === savedMode) { llm.setProviderMode(mode); dirty.recheck(); return; }
  if (mode === "api" && !llm.apiModelId()) {
    llm.setProviderMode("api");
    llm.showApiSetupNote(true);
    dirty.recheck();
    showTab("llm");
    report(t("외부 서비스로 바꾸는 중 — 서비스·API 키·모델을 고른 뒤 [설정 적용]을 누르세요"));
    return;
  }
  const wasRunning = running;
  if (!(await confirmDialog(modeDialog(mode)))) return;
  // 창이 열린 동안 서버가 켜지거나 꺼졌으면 창이 말한 것(다시 시작하는지)과 달라진다 — 다시 시작 중이거나 저장이 시작됐어도 그만둔다.
  // 다시 누를 버튼은 화면의 이름 그대로(대화 모델 탭 맨 위 카드 — tabs/llm/provider_mode.js)
  if (applying || overall === "restarting" || running !== wasRunning) {
    report(mode === "api" ? t("묻는 사이 서버 상태가 바뀌어 바꾸지 않았습니다 — [외부 서비스 (API)]를 한 번 더 눌러 주세요")
      : t("묻는 사이 서버 상태가 바뀌어 바꾸지 않았습니다 — [이 컴퓨터 (그래픽카드)]를 한 번 더 눌러 주세요"), "log-warning");
    return;
  }
  llm.setProviderMode(mode);
  if (blockedByInvalidFields()) return;   // 전환은 다른 칸과 함께 저장된다 — 범위 밖 칸이 있으면 저장하지 않는다(U7)
  applying = true;
  updateApplyButton();
  try {
    await applyConfig();          // collectAll()에 새 모드가 실려 저장·재시작된다
  } finally {
    applying = false;
    updateApplyButton();
  }
});

/**
 * 설정 적용 버튼의 라벨·둘째 줄·disabled·dirty 강조·툴팁(바뀐 탭)과 변경 취소 버튼 표시를 현재 상태
 * (applying·overall·dirty·바뀐 키·running)에서 다시 그린다. dirty 전환·바뀐 키·탭 목록 변경·WS status·적용 전후에 부른다.
 * 우선순위: 저장 중 > 재시작 중 > 변경 있음. 둘째 줄은 관리 전용 값만 바뀌었으면 "(재시작 없음)", 아니면 실행 중일 때 "(재시작)".
```
바꾼 뒤:
```js
  llm.setProviderMode(mode);
  llm.showApiSetupNote(mode === "api" && mode !== savedMode && !llm.apiModelId());
  dirty.recheck();
});

/**
 * 설정 적용 버튼의 라벨·둘째 줄·누를 수 있는지·dirty 강조·풍선과 변경 취소 버튼 표시를 현재 상태(applying·overall·dirty·바뀐 키·running)에서
 * 다시 그린다. dirty 전환·바뀐 키·탭 목록 변경·WS status·적용 전후에 부른다. 우선순위: 저장 중 > 재시작 중 > 변경 있음 > 바뀐 것 없음.
 * 둘째 줄은 관리 전용 값만 바뀌었으면 "(재시작 없음)", 아니면 실행 중일 때 "(재시작)".
 * 누를 수 없을 때 — 저장·다시 시작하는 동안(바쁨)과 바뀐 것이 없을 때(막힘, 스펙 2026-10-13 control-panel-ui §5-2) — 는 disabled가 아니라
 * aria-disabled(busy.js setBusy·setBlocked)라 방금 누른 키보드 사용자의 포커스가 버튼에 남는다(예전에는 저장하는 동안 disabled가 되어
 * 포커스가 body로 떨어졌다). 그동안의 누름은 처리기가 무시한다. 바뀐 것이 없으면 풍선이 홈의 [다시 시작]을 가리킨다.
```

main.js — `updateApplyButton`:

바꾸기 전:
```js
  let label = t("설정 적용");
  let sub = "";                // 둘째 줄(작게) — 사이드바 폭(180px)에 한 줄로는 안 들어간다
  let disabled = false;
  if (applying) { label = t("저장 중…"); disabled = true; }
  else if (overall === "restarting") { label = t("재시작 중…"); disabled = true; }
```
바꾼 뒤:
```js
  const busy = applying || overall === "restarting";
  let label = t("설정 적용");
  let sub = "";                // 둘째 줄(작게) — 사이드바 폭(180px)에 한 줄로는 안 들어간다
  if (applying) label = t("저장 중…");
  else if (overall === "restarting") label = t("재시작 중…");
```

main.js — `updateApplyButton`:

바꾸기 전:
```js
  btn.disabled = disabled;
  btn.classList.toggle("dirty", isDirty && !disabled);
  btn.title = isDirty && changedTabLabels.length ? t("바뀐 탭: {0}", changedTabLabels.join(", ")) : "";
  const revert = document.getElementById("revert-btn");
  if (revert) revert.hidden = !isDirty || disabled;
```
바꾼 뒤:
```js
  setBusy(btn, busy);                    // 바쁨 먼저 — 바쁜 동안 setBlocked(false)는 aria-disabled를 남긴다
  setBlocked(btn, !busy && !isDirty);
  btn.classList.toggle("dirty", isDirty && !busy);
  const tip = !busy && !isDirty ? t("바뀐 설정이 없습니다 — 서버만 다시 시작하려면 홈에서 [다시 시작]을 누르세요")
    : (isDirty && changedTabLabels.length ? t("바뀐 탭: {0}", changedTabLabels.join(", ")) : "");
  if (tip) btn.title = tip;
  else btn.removeAttribute("title");     // 빈 title은 화면 낭독기가 빈 설명을 읽는다
  const revert = document.getElementById("revert-btn");
  if (revert) revert.hidden = !isDirty || busy;
```

main.js — `applyConfig`:

바꾸기 전:
```js
    report(t("설정 저장 실패: {0}", tErr(err)), "log-error");
```
바꾼 뒤:
```js
    report(t("설정을 저장하지 못했습니다: {0}", tErr(err)), "log-error");
```

main.js — `applyConfig`:

바꾸기 전:
```js
    const line = t("설정 경고: {0}", txt);
```
바꾼 뒤:
```js
    const line = t("확인할 것: {0}", txt);
```

main.js — `applyConfig`:

바꾸기 전:
```js
  // restart_required가 없는 옛 응답은 예전처럼 "다음 서버 시작 시 반영"
  let saved;
  if (result && result.restarted) {
    saved = formProviderMode() === "api"
      ? t("설정 저장됨 — 서버를 다시 시작합니다 (API 모드는 모델 로딩이 없어 빠릅니다)")
      : t("설정 저장됨 — 서버를 다시 시작합니다");
  } else if (result && result.restart_deferred) {
    saved = t("설정 저장됨 — 서버를 다시 시작해야 반영되는 변경이 있습니다");
  } else if (result && result.restart_required === false) {
    saved = t("설정 저장됨 — 재시작 없이 반영됐습니다");
  } else {
    saved = t("설정 저장됨 — 다음 서버 시작 시 반영됩니다");
```
바꾼 뒤:
```js
  // restart_required가 없는 옛 응답은 예전처럼 "다음에 서버를 켤 때 반영". 외부 서비스로 대화하면 대화 모델을 불러오지 않아 다시 시작이 빠르다
  let saved;
  if (result && result.restarted) {
    saved = formProviderMode() === "api"
      ? t("설정을 저장했습니다 — 서버를 다시 시작합니다(외부 서비스로 대화하면 몇 초면 끝납니다)")
      : t("설정을 저장했습니다 — 서버를 다시 시작합니다");
  } else if (result && result.restart_deferred) {
    saved = t("설정을 저장했습니다 — 서버를 다시 시작해야 반영되는 변경이 있습니다");
  } else if (result && result.restart_required === false) {
    saved = t("설정을 저장했습니다 — 재시작 없이 반영됐습니다");
  } else {
    saved = t("설정을 저장했습니다 — 다음에 서버를 켤 때 반영됩니다");
```

main.js — `offerRestart`:

바꾸기 전:
```js
    report(t("설정 저장됨 — 홈에서 [다시 시작]을 누르면 반영됩니다"), "log-warning");
```
바꾼 뒤:
```js
    report(t("설정을 저장했습니다 — 홈에서 [다시 시작]을 누르면 반영됩니다"), "log-warning");
```

main.js — `blockedByInvalidFields`:

바꾸기 전:
```js
// 재시작 확인창은 재시작이 필요해 보일 때만 미리 묻는다(보고서 F17 — W2까지는 실행 중이면 무조건 물었다). 관리 전용 값만
// 바뀐 것 같으면 묻지 않고 저장하되 서버가 재시작을 멋대로 하지 않게 하고(askBeforeRestart), 필요하다는 답이 오면 그때 묻는다.
document.getElementById("apply-btn").addEventListener("click", async () => {
  if (applying) return;
  if (blockedByInvalidFields()) return;     // 확인창보다 먼저 — 막힐 저장을 두고 재시작을 묻지 않는다
  const restart = restartLikely();
  if (running && restart) {
    if (!(await confirmDialog(restartDialog()))) return;
    // 창이 열린 동안 다시 시작이 시작됐으면(다른 창·자동 시작) 그 틈에 저장하지 않는다 — [설정 적용]도 그동안 꺼진다
```
바꾼 뒤:
```js
// [설정 적용](스펙 2026-10-13 control-panel-ui §5-2) — 바뀐 것이 없거나 저장·다시 시작하는 동안은 누를 수 없다(aria-disabled — 그 누름은
// 무시한다). 처리 방식(대화 모델 탭 맨 위 카드)이 바뀌었으면 바뀌는 결과를 창으로 먼저 알린다(modeDialog — 다시 시작 여부도 그 창이 말한다).
// 아니면 재시작 확인창은 재시작이 필요해 보일 때만 미리 묻는다(보고서 F17 — W2까지는 실행 중이면 무조건 물었다). 관리 전용 값만 바뀐 것
// 같으면 묻지 않고 저장하되 서버가 재시작을 멋대로 하지 않게 하고(askBeforeRestart), 필요하다는 답이 오면 그때 묻는다.
document.getElementById("apply-btn").addEventListener("click", async () => {
  if (applying || overall === "restarting" || !dirty.isDirty()) return;
  if (blockedByInvalidFields()) return;     // 창보다 먼저 — 막힐 저장을 두고 묻지 않는다
  const mode = formProviderMode();
  const restart = restartLikely();
  if (mode !== savedMode) {
    const wasRunning = running;
    if (!(await confirmDialog(modeDialog(mode)))) return;
    // 창이 열린 동안 서버가 켜지거나 꺼졌으면 창이 말한 것(다시 시작하는지)과 달라진다 — 다시 시작 중이거나 저장이 시작됐어도 그만둔다
    if (applying || overall === "restarting" || running !== wasRunning) {
      report(t("묻는 사이 서버 상태가 바뀌어 저장하지 않았습니다 — [설정 적용]을 다시 누르세요"), "log-warning");
      return;
    }
  } else if (running && restart) {
    if (!(await confirmDialog(restartDialog()))) return;
    // 창이 열린 동안 다시 시작이 시작됐으면(다른 창·자동 시작) 그 틈에 저장하지 않는다 — [설정 적용]도 그동안 누를 수 없다
```

main.js — `#apply-btn` 처리:

바꾸기 전:
```js
    updateApplyButton();   // 재시작이 걸렸다면 곧 status(restarting)가 와서 다시 비활성된다
```
바꾼 뒤:
```js
    updateApplyButton();   // 재시작이 걸렸다면 곧 status(restarting)가 와서 다시 바쁨이 된다
```


- [ ] **Step 4: `tabs/llm.js` — 외부 서비스인데 모델이 없으면 막기**

llm.js — 머리 주석:

바꾸기 전:
```js
//     전환 요청(main.js)·설정 로드가 부르고, 저장은 main.js의 적용 흐름. 그 카드에 저사양·원래대로 묶음도 있다(폼이 API일 때).
//     모델 ID가 빈 첫 API 전환은 main.js가 저장하지 않고 화면만 바꾼 뒤 안내 카드를 켠다(apiModelId·showApiSetupNote, 보고서 U6).
```
바꾼 뒤:
```js
//     고르기(main.js — 폼만 바꾼다)·설정 로드가 부르고, 저장은 [설정 적용](바뀌었으면 그 결과를 묻는 창 — 스펙 2026-10-13 control-panel-ui
//     §5-2). 그 카드에 저사양·원래대로 묶음도 있다(폼이 API일 때). 모델 없이 외부 서비스를 고르면 main.js가 안내 카드를 켜고
//     (apiModelId·showApiSetupNote, 보고서 U6), 모델을 고르기 전에는 [설정 적용]을 막는다(validateConfig — 서버도 거부한다).
```

llm.js — `validateConfig`:

바꾸기 전:
```js
/** 모듈 계약(main.js) — 적용을 막을 숫자 칸 문제 [{message, reveal}]. 바꾼 값이 숫자가 아니거나 범위 밖이면 문제다.
 * 저장돼 있던 값을 그대로 둔 칸은 막지 않는다(사유 줄의 경고만, 서버도 경고만 남긴다). 순수 읽기 + 사유 줄 갱신. */
export function validateConfig() {
  const problems = [];
```
바꾼 뒤:
```js
/** 모듈 계약(main.js) — 적용을 막을 문제 [{message, reveal}]. 외부 서비스인데 모델을 고르지 않았으면 문제다(서버도 거부한다 — 창을 띄우기
 * 전에 막는다, 스펙 2026-10-13 control-panel-ui §5-2). 숫자 칸은 바꾼 값이 숫자가 아니거나 범위 밖이면 문제다. 저장돼 있던 값을 그대로 둔
 * 칸은 막지 않는다(사유 줄의 경고만, 서버도 경고만 남긴다). 순수 읽기 + 사유 줄 갱신. */
export function validateConfig() {
  const problems = [];
  if (providerMode() === "api" && !apiView.modelId()) {
    problems.push({ message: t("[연결 확인]을 누른 뒤 외부 서비스의 모델을 고르세요"),
                    reveal: apiView.revealModelPick });
  }
```


- [ ] **Step 5: `tabs/llm/api_view.js` — 막혔을 때 옮겨 갈 곳**

api_view.js — `revealModelPick`:

바꾸기 전:
```js
}

/** 첫 API 전환 안내 카드(#api-setup-note)를 보이거나 숨긴다 — main.js(첫 전환)·llm.js(로컬로 돌아감·저장 성공)가 부른다. */
```
바꾼 뒤:
```js
}

/** 외부 서비스의 모델을 고르지 않아 [설정 적용]이 막혔을 때(llm.js validateConfig) — 받은 목록이 있으면 모델 고르기 칸, 없으면 [연결 확인]을
 *  화면 가운데로 굴려 포커스를 준다(그 막힘의 다음 할 일). */
export function revealModelPick() {
  const target = document.getElementById(modelList.length ? "api-model-pick" : "api-test");
  if (!target) return;
  target.scrollIntoView({ block: "center" });
  target.focus();
}

/** 첫 API 전환 안내 카드(#api-setup-note)를 보이거나 숨긴다 — main.js(첫 전환)·llm.js(로컬로 돌아감·저장 성공)가 부른다. */
```


- [ ] **Step 6: `tabs/llm/provider_mode.js`·`busy.js` — 주석**

provider_mode.js — 머리 주석:

바꾸기 전:
```js
// 서비스일 때만 보인다, 스펙 4차 §2·§2-4). 동작은 그대로다(고르기만 하고 [설정 적용]으로 저장하는 방식으로 바꾸는 것은 같은 스펙
// §5-2 — 저장 방식 단계).
//   · 두 버튼은 window 이벤트 oma:set-provider-mode를 쏜다 — 확인창·화면 전환·저장·재시작은 main.js가 맡는다.
```
바꾼 뒤:
```js
// 서비스일 때만 보인다, 스펙 4차 §2·§2-4). 고르기만 하면 폼(대화 모델 탭 화면)만 바뀌고(미적용 표시 — 버튼의 "(미적용)"·탭 점), 저장은
// [설정 적용]이 한다 — 그때 바뀌는 결과(대화가 밖으로 나가는지·요금·다시 시작)를 창으로 알린다(main.js modeDialog, 같은 스펙 §5-2).
//   · 두 버튼은 window 이벤트 oma:set-provider-mode를 쏜다 — 화면 전환은 main.js가(llm.setProviderMode), 저장·창은 [설정 적용]이 맡는다.
```

provider_mode.js — 머리 주석:

바꾸기 전:
```js
//     oma:set-provider-mode for main.js) and the low-VRAM /
//     restore presets, moved from the monitoring status card without behaviour changes.
```
바꾼 뒤:
```js
//     oma:set-provider-mode for main.js; picking only changes the form, Apply saves it after a dialog about what changes) and the
//     low-VRAM / restore presets.
```

provider_mode.js — `init`:

바꾸기 전:
```js
  // 로컬/API 토글 — 탭끼리는 import하지 않으므로 window 이벤트로 main.js에 넘긴다(확인창·저장·재시작은 그쪽).
  // 강조는 폼 모드를 따른다(llm.js가 oma:provider-mode-view로 알린다) — 여기서 직접 바꾸지 않는다.
  // 여기서 "이미 그 모드"를 걸러내지 않는다 — 저장 모드와 탭 화면이 어긋난 상태(모델 ID 없이 처음 API로 바꿔
  // 화면만 API인 동안 등, 보고서 U6)에서 저장 모드 버튼을 눌러 화면만 되돌리는 경로가 필요하다. 판정은 main.js가 한다.
```
바꾼 뒤:
```js
  // 로컬/API 토글 — 탭끼리는 import하지 않으므로 window 이벤트로 main.js에 넘긴다(화면 전환은 그쪽, 저장과 그 창은 [설정 적용] — 스펙 §5-2).
  // 강조는 폼 모드를 따른다(llm.js가 oma:provider-mode-view로 알린다) — 여기서 직접 바꾸지 않는다.
  // 여기서 "이미 그 모드"를 걸러내지 않는다 — 판정은 main.js가 한다(폼이 이미 그 모드면 할 일이 없고, 저장된 모드로 되돌리면 미적용 표시가 꺼진다).
```


busy.js — 머리 주석:

바꾸기 전:
```js
// 부르는 곳: tabs/ttsfilter/preview.js([미리 듣기]), tabs/asr.js([정확한 모델 받기]), tabs/llm/api_view.js([연결 확인]·API 키 [삭제]),
```
바꾼 뒤:
```js
// 부르는 곳: main.js([설정 적용] — 저장·다시 시작하는 동안 바쁨, 바뀐 것이 없으면 아래 setBlocked — 계획 7),
// tabs/ttsfilter/preview.js([미리 듣기]), tabs/asr.js([정확한 모델 받기]), tabs/llm/api_view.js([연결 확인]·API 키 [삭제]),
```

busy.js — 머리 주석:

바꾸기 전:
```js
// aria-describedby로 잇는다. 부르는 곳: tabs/sql.js.
```
바꾼 뒤:
```js
// aria-describedby로 잇는다(까닭이 풍선뿐이면 풍선 — [설정 적용]). 부르는 곳: tabs/sql.js, main.js([설정 적용] — 바뀐 것이 없을 때).
```


- [ ] **Step 7: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_7_task3.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "대화를 외부 서비스에서 처리하도록 저장할까요?",
    "ctx": "",
    "en": "Save and process conversations on an external service?"
  },
  {
    "ko": "대화를 이 컴퓨터에서 처리하도록 저장할까요?",
    "ctx": "",
    "en": "Save and process conversations on this computer?"
  },
  {
    "ko": "대화 모델 탭에서 고른 대화 모델로 이 컴퓨터에서 대화합니다 — 대화 내용은 밖으로 나가지 않습니다(웹 검색을 켜 두면 검색어만 나갑니다).",
    "ctx": "",
    "en": "Chats run on this computer with the chat model chosen on the Chat model tab - your chats stay on it (only web search words go out while web search is on)."
  },
  {
    "ko": "바뀐 설정이 없습니다 — 서버만 다시 시작하려면 홈에서 [다시 시작]을 누르세요",
    "ctx": "",
    "en": "Nothing has changed - to restart just the server, click [Restart] on Home"
  },
  {
    "ko": "설정을 저장하지 못했습니다: {0}",
    "ctx": "",
    "en": "Couldn't save the settings: {0}"
  },
  {
    "ko": "확인할 것: {0}",
    "ctx": "",
    "en": "Please check: {0}"
  },
  {
    "ko": "설정을 저장했습니다 — 서버를 다시 시작합니다(외부 서비스로 대화하면 몇 초면 끝납니다)",
    "ctx": "",
    "en": "Settings saved - restarting the server (only a few seconds when chats run on an external service)"
  },
  {
    "ko": "설정을 저장했습니다 — 서버를 다시 시작합니다",
    "ctx": "",
    "en": "Settings saved - restarting the server"
  },
  {
    "ko": "설정을 저장했습니다 — 서버를 다시 시작해야 반영되는 변경이 있습니다",
    "ctx": "",
    "en": "Settings saved - some changes take effect only after the server restarts"
  },
  {
    "ko": "설정을 저장했습니다 — 재시작 없이 반영됐습니다",
    "ctx": "",
    "en": "Settings saved - applied without a restart"
  },
  {
    "ko": "설정을 저장했습니다 — 다음에 서버를 켤 때 반영됩니다",
    "ctx": "",
    "en": "Settings saved - they take effect the next time the server starts"
  },
  {
    "ko": "설정을 저장했습니다 — 홈에서 [다시 시작]을 누르면 반영됩니다",
    "ctx": "",
    "en": "Settings saved - click [Restart] on Home to apply them"
  },
  {
    "ko": "묻는 사이 서버 상태가 바뀌어 저장하지 않았습니다 — [설정 적용]을 다시 누르세요",
    "ctx": "",
    "en": "The server state changed while the question was open, so nothing was saved - click [Apply settings] again"
  },
  {
    "ko": "[연결 확인]을 누른 뒤 외부 서비스의 모델을 고르세요",
    "ctx": "",
    "en": "Click [Check connection], then choose the external service model"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 `web: +14 −17`(옛 결과 줄 — "설정 저장됨 — …"·"설정 저장 실패: {0}"·"설정 경고: {0}", 옛 창 글 — "대화를 외부 서비스에서 처리할까요?"·[외부 서비스로 바꾸기] 등, 첫 전환 알림, 6단계 검토의 처리 방식 알림 둘을 지운다, 1663 → 1660개).

- [ ] **Step 8: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `199 passed`(웹 계약 187·문구 게이트 12 — 새 창 글도 게이트가 자동으로 본다)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검: Node 문법 검사 — `main.js`·`tabs/llm.js`·`tabs/llm/api_view.js`·`tabs/llm/provider_mode.js`·`busy.js`.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/js/tabs/llm.js OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js OpenMascotAI_Server/Ui/web/js/busy.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): [설정 적용]은 바뀐 것이 있을 때만(aria-disabled — 포커스는 버튼에 남고 풍선이 홈 [다시 시작]을 가리킴), 처리 방식 고르기는 폼만 바꾸고 [설정 적용]이 바뀌는 결과를 창으로 물은 뒤 저장(창이 열린 동안 서버가 켜지거나 꺼지면 저장하지 않음), 외부 서비스인데 모델이 없으면 창 없이 막고 [연결 확인]으로, 결과 줄은 합니다체('설정을 저장했습니다 — …'·'확인할 것: …')

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 4: 웹 — 숨은 고급 칸이 [설정 적용]을 막으면 쉬운 이름으로, '고급 설정 보기'를 켜고 그 칸으로 갈지 묻는 창

탭별 기본 화면 단계가 남긴 일(그때 `num_field.js` 주석 — "[설정 적용]이 막혔을 때 고급을 켜고 그 칸까지 옮기는 일은 저장 모델 단계에서")을 한다. 예전에는 '고급 설정 보기'가 꺼져 숨은 고급 칸(예: 대화 모델 탭 '컨텍스트')의 값이 범위 밖이면 알림이 그 칸의 기술 이름표("설정을 적용하지 않았습니다 — 컨텍스트: …")로 말하고, 숨은 칸으로는 갈 수 없었다.

- 막은 칸이 숨은 고급 칸(`levels.js` `levelOf(key) === "advanced"`, '고급 설정 보기' 꺼짐)이면 숨긴 값 알림과 같은 쉬운 이름(`hidden_values.js`의 `NOTICE_NAMES` — '대화 길이' 등)으로 말한다(`hiddenFieldName`). 그 탭을 열 수 있고 칸이 다른 처리 방식 화면(`[hidden]`) 안이 아니면 창으로 묻는다 — `hiddenFieldDialog`: 제목 "'고급 설정 보기'를 켜고 그 칸으로 갈까요?", 본문 "숨겨 둔 칸 '{이름}'의 값이 맞지 않아 설정을 적용하지 않았습니다."·"'고급 설정 보기'는 누르는 즉시 저장되고, 사이드바 맨 아래에서 언제든 다시 끌 수 있습니다.", 버튼 [켜고 그 칸으로 가기](파랑 — 폼은 그대로다). 켜는 것은 바로 저장되는 일이라 묻지 않고 켜지 않는다(2단계 재검증 결정 — 이 계획에서 정한 것).
- [켜고 그 칸으로 가기] → '고급 설정 보기'를 켜고(이미 켜져 있으면 다시 저장하지 않는다) 그 칸으로 옮기고 알림 "설정을 적용하지 않았습니다 — '{이름}' 칸의 값을 고친 뒤 [설정 적용]을 다시 누르세요". [취소] → 알림 "설정을 적용하지 않았습니다 — '고급 설정 보기'를 켜고 '{이름}' 칸의 값을 고치세요"(+ 다른 처리 방식 화면이면 그 화면 이름). 창이 열린 동안 바뀔 것은 없다(칸은 창이 막는다 — 주석).
- 그 밖(기본 화면 칸·이름 없는 칸)은 예전 그대로(그 탭을 열고 칸으로 옮기고 사유 알림). System 로그 기록은 칸 이름표 그대로(기록은 고급 화면).
- 막는 일이 창을 기다리게 되어 `blockedByInvalidFields`가 `async`가 되고 [설정 적용] 처리가 `await`한다. 대화 모델 탭 `validateConfig`의 문제는 `key`·`input`·`where`를 함께 싣는다.

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (import, `blockedByInvalidFields`·새 `hiddenFieldName`·`hiddenFieldDialog`, [설정 적용] 처리)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm.js` (`validateConfig`와 그 주석)
- Modify: `OpenMascotAI_Server/Ui/web/js/num_field.js` (`revealField` 주석)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

창을 여는 곳 표(`DIALOG_SITES` — main.js 6 → 7, 합계는 표에서 센다 — 34 → 35)와 그 위 주석(이 계획의 실측 점검표)을 고치고, 끝에 Task 4 계약을 덧붙인다:

test_web_ui_static.py — `DIALOG_SITES`(표와 위 주석):

바꾸기 전:
```python
# 함께 고친다(브라우저 기본 창을 바꾸고 합친 모델 삭제 확인을 더한 것 — main.js의 언어 저장 실패 alert는 창이 아니라 사이드바 알림이 됐다)
DIALOG_SITES = {"main.js": 6, "tabs/monitoring.js": 1, "tabs/llm/provider_mode.js": 2, "tabs/llm/api_view.js": 1, "tabs/llm/model_select.js": 1,
```
바꾼 뒤:
```python
# 함께 고친다(브라우저 기본 창을 바꾸고 합친 모델 삭제 확인을 더한 것 — main.js의 언어 저장 실패 alert는 창이 아니라 사이드바 알림이 됐다).
# 계획 7: 처리 방식 창은 [설정 적용]으로 옮겼고(수는 그대로), [설정 적용]을 막은 숨은 고급 칸의 창(main.js hiddenFieldDialog)을 더했다(그 실측은
# 계획 7 문서 docs/superpowers/plans/2026-10-16-control-panel-7-save-model.md의 실측 점검표)
DIALOG_SITES = {"main.js": 7, "tabs/monitoring.js": 1, "tabs/llm/provider_mode.js": 2, "tabs/llm/api_view.js": 1, "tabs/llm/model_select.js": 1,
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_hidden_advanced_field_that_blocks_apply_offers_to_show_it():
    """계획 7 Task 4 — '고급 설정 보기'가 꺼져 숨은 고급 칸의 값이 [설정 적용]을 막으면, 기본 화면 알림은 그 칸의 이름표(기술 용어 — '컨텍스트'
    등) 대신 숨긴 값 알림과 같은 쉬운 이름으로 말하고, 고급을 켜면 보이는 칸이면 '고급 설정 보기'를 켜고 그 칸으로 갈지 창으로 묻는다(켜기는
    바로 저장되는 일이라 묻지 않고 켜지 않는다 — 2단계 재검증 결정). [켜고 그 칸으로 가기]는 고급을 켜고(이미 켜져 있으면 다시 저장하지 않는다)
    그 칸으로 옮긴다. 다른 처리 방식 화면의 칸은 켜도 보이지 않아 묻지 않는다. 기록(System 로그)에는 칸 이름표 그대로."""
    main = _read("main.js")
    assert 'import { levelOf } from "./levels.js";' in main
    block = _fn_body(main, "async function blockedByInvalidFields(")
    # 알림은 칸의 쉬운 이름으로 — 창에서 켜고 왔으면 고친 뒤 다시 누르라고, 아니면 '고급 설정 보기'를 켜는 길부터('고급 설정' 단독은 쓰지 않는다)
    order = ['t("설정 적용 막힘: {0}", p.message)', "const plain = hiddenFieldName(problems[0]);", "if (!plain) {", "let go = false;",
             "go = await confirmDialog(hiddenFieldDialog(plain))", "// 창이 열린 동안", "if (!view.isAdvanced()) view.setAdvanced(true);",
             "if (showTab(navOf(name)) && problems[0].reveal) problems[0].reveal();\n      }",
             'notify(go ? t("설정을 적용하지 않았습니다 — \'{0}\' 칸의 값을 고친 뒤 [설정 적용]을 다시 누르세요", plain)',
             't("설정을 적용하지 않았습니다 — \'고급 설정 보기\'를 켜고 \'{0}\' 칸의 값을 고치세요", plain) + (problems[0].where || "")']
    assert [block.index(x) for x in order] == sorted(block.index(x) for x in order)
    assert 'if (showTab(navOf(name)) && !problems[0].input.closest("[hidden]")) {' in block, "다른 처리 방식 화면의 칸은 켜도 보이지 않는다 — 묻지 않는다"
    name = _fn_body(main, "function hiddenFieldName(")
    for needle in ("view.isAdvanced()", 'levelOf(p.key) !== "advanced"', "hiddenValues.NOTICE_NAMES[p.key]", "t(name)"):
        assert needle in name, f"hiddenFieldName: {needle} 누락"
    ask = _fn_body(main, "function hiddenFieldDialog(")
    assert 'title: t("\'고급 설정 보기\'를 켜고 그 칸으로 갈까요?")' in ask and 'confirm: t("켜고 그 칸으로 가기")' in ask
    assert "danger" not in ask and "컨텍스트" not in ask
    click = main[main.index('getElementById("apply-btn").addEventListener'):]
    assert "if (await blockedByInvalidFields()) return;" in click[:click.index("\n});")]
    llm = _read("tabs/llm.js")
    assert "key: f.key, input, where, reveal: () => revealField(input)" in _fn_body(llm, "export function validateConfig(")
    assert "main.js가 '고급 설정 보기'를 켜고 그 칸으로 갈지 먼저" in _read("num_field.js")
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: FAIL — `3 failed, 185 passed` — `test_every_dialog_site_is_counted_and_every_builder_used`("표 35곳 → 지금 34곳" — main.js는 아직 6곳), `test_every_dialog_rechecks_what_could_change_while_it_was_open`("창을 여는 곳 34곳 — 창 수 표(DIALOG_SITES)와 같아야 한다" — 6단계 검토의 다시 보기 꼴 검사도 표를 따른다), 새 `test_hidden_advanced_field_that_blocks_apply_offers_to_show_it`.

- [ ] **Step 3: `main.js` — 숨은 고급 칸이 막을 때**

main.js — import 줄:

바꾸기 전:
```js
import * as hiddenValues from "./hidden_values.js";
```
바꾼 뒤:
```js
import * as hiddenValues from "./hidden_values.js";
import { levelOf } from "./levels.js";
```

main.js — `blockedByInvalidFields`:

바꾸기 전:
```js
 * 적용 전 숫자 칸 검사(보고서 U7) — 탭의 validateConfig()가 돌려준 문제([{message, reveal}] — 바꾼 값이 범위 밖이거나 숫자가
 * 아닌 칸)가 있으면 저장하지 않는다. 첫 문제의 탭으로 옮겨 그 칸을 보이고(num_field.revealField — '고급 설정 보기'가 꺼져 숨은 고급 칸은
 * 보이지 못하고 탭만 열린다: 고급을 켜고 그 칸까지 옮기는 일은 저장 모델 단계) 사유를 로그·알림에 남긴다.
 * 저장돼 있던 값이 범위 밖인 칸은 탭이 문제로 내지 않는다(경고만 — 서버도 같은 규칙). 막았으면 true. 부팅 실패 탭은 뺀다.
 */
function blockedByInvalidFields() {
  for (const [name, mod] of liveTabs()) {
    const problems = (mod.validateConfig && mod.validateConfig()) || [];
    if (!problems.length) continue;
    // 숨은 탭(고급 끔)은 showTab이 열지 않는다 — 그때는 칸을 펼치지 않고 아래 로그·알림의 사유만 남긴다
    // (고급 칸으로 바로 가기는 탭별 기본 화면 단계에서 — 스펙 2026-10-13 user-centered-ui §4-4)
    if (showTab(navOf(name)) && problems[0].reveal) problems[0].reveal();
    for (const p of problems) {
      logs.appendLog({ channel: "system", css: "log-error", message: t("설정 적용 막힘: {0}", p.message) });
    }
    notify(t("설정을 적용하지 않았습니다 — {0}", problems[0].message), "log-error");
    return true;
  }
  return false;
```
바꾼 뒤:
```js
 * 적용 전 칸 검사(보고서 U7) — 탭의 validateConfig()가 돌려준 문제([{message, reveal, key?, input?, where?}] — 바꾼 값이 범위 밖이거나
 * 숫자가 아닌 칸, 외부 서비스의 모델 없음)가 있으면 저장하지 않는다. 첫 문제의 탭으로 옮겨 그 칸을 보이고(reveal) 사유를 로그·알림에 남긴다.
 * '고급 설정 보기'가 꺼져 숨은 고급 칸(levels.js advanced)이면 알림은 칸의 이름표(기술 용어 — 고급 화면용) 대신 숨긴 값 알림과 같은 쉬운
 * 이름으로 말하고, 고급을 켜면 보이는 칸(지금 처리 방식 화면 안)이면 '고급 설정 보기'를 켜고 그 칸으로 갈지 창으로 묻는다(스펙 2026-10-13
 * control-panel-ui §5-2, 공통 설계 §4-4 — 켜기는 바로 저장되는 일이라 묻지 않고 켜지 않는다). 저장돼 있던 값이 범위 밖인 칸은 탭이 문제로
 * 내지 않는다(경고만 — 서버도 같은 규칙). 막았으면 true. 부팅 실패 탭은 뺀다.
 */
async function blockedByInvalidFields() {
  for (const [name, mod] of liveTabs()) {
    const problems = (mod.validateConfig && mod.validateConfig()) || [];
    if (!problems.length) continue;
    for (const p of problems) {
      logs.appendLog({ channel: "system", css: "log-error", message: t("설정 적용 막힘: {0}", p.message) });   // 기록은 고급 화면 — 칸 이름표 그대로
    }
    const plain = hiddenFieldName(problems[0]);
    if (!plain) {
      // 숨은 탭(고급 끔)은 showTab이 열지 않는다 — 그때는 칸을 펼치지 않고 알림의 사유만 남긴다
      if (showTab(navOf(name)) && problems[0].reveal) problems[0].reveal();
      notify(t("설정을 적용하지 않았습니다 — {0}", problems[0].message), "log-error");
      return true;
    }
    // 숨긴 고급 칸 — 고급을 켜면 보이는 칸이면(다른 처리 방식 화면([hidden]) 안이 아니면) 켜고 그 칸으로 갈지 묻는다
    let go = false;
    if (showTab(navOf(name)) && !problems[0].input.closest("[hidden]")) {
      go = await confirmDialog(hiddenFieldDialog(plain));
      // 창이 열린 동안 바뀌는 것 없음 — 칸은 창이 막고(바탕 inert) 상태 프레임은 폼을 바꾸지 않는다. 켜기는 이미 켜져 있으면 다시 저장하지 않는다
      if (go) {
        if (!view.isAdvanced()) view.setAdvanced(true);
        if (showTab(navOf(name)) && problems[0].reveal) problems[0].reveal();
      }
    }
    notify(go ? t("설정을 적용하지 않았습니다 — '{0}' 칸의 값을 고친 뒤 [설정 적용]을 다시 누르세요", plain)
      : t("설정을 적용하지 않았습니다 — '고급 설정 보기'를 켜고 '{0}' 칸의 값을 고치세요", plain) + (problems[0].where || ""), "log-error");
    return true;
  }
  return false;
}

/** 문제의 칸이 '고급 설정 보기'가 꺼져 숨은 고급 칸(levels.js advanced)이면 숨긴 값 알림과 같은 쉬운 이름(hidden_values.js NOTICE_NAMES — 번역됨),
 *  아니면 "" — 그 칸의 이름표('컨텍스트' 등)는 고급 화면용 기술 용어라 기본 화면 알림·창에 쓰지 않는다. */
function hiddenFieldName(p) {
  if (view.isAdvanced() || !p || !p.key || !p.input || levelOf(p.key) !== "advanced") return "";
  const name = hiddenValues.NOTICE_NAMES[p.key];
  return name ? t(name) : "";
}

/** 숨은 고급 칸이 [설정 적용]을 막았을 때의 창 — 무엇이 막았는지(쉬운 이름), '고급 설정 보기'를 켜면 바로 저장되고 언제든 끌 수 있다는 것.
 *  하는 일은 켜고 그 칸으로 가기(폼은 그대로 — 고친 뒤 [설정 적용]을 다시 누른다). */
function hiddenFieldDialog(name) {
  return {
    title: t("'고급 설정 보기'를 켜고 그 칸으로 갈까요?"),
    items: [t("숨겨 둔 칸 '{0}'의 값이 맞지 않아 설정을 적용하지 않았습니다.", name),
            t("'고급 설정 보기'는 누르는 즉시 저장되고, 사이드바 맨 아래에서 언제든 다시 끌 수 있습니다.")],
    confirm: t("켜고 그 칸으로 가기"),
  };
```

main.js — `#apply-btn` 처리:

바꾸기 전:
```js
  if (blockedByInvalidFields()) return;     // 창보다 먼저 — 막힐 저장을 두고 묻지 않는다
```
바꾼 뒤:
```js
  if (await blockedByInvalidFields()) return;     // 창보다 먼저 — 막힐 저장을 두고 묻지 않는다(숨은 고급 칸이면 그 칸으로 갈지 묻는다)
```


- [ ] **Step 4: `tabs/llm.js` — 문제에 칸 키·입력 칸 싣기**

llm.js — `validateConfig` 위 주석:

바꾸기 전:
```js
/** 모듈 계약(main.js) — 적용을 막을 문제 [{message, reveal}]. 외부 서비스인데 모델을 고르지 않았으면 문제다(서버도 거부한다 — 창을 띄우기
```
바꾼 뒤:
```js
/** 모듈 계약(main.js) — 적용을 막을 문제 [{message, reveal, key?, input?, where?}](key·input — main.js가 숨은 고급 칸인지 보고 쉬운 이름으로
 * 말한다, where — 다른 처리 방식 화면의 칸이면 그 화면 이름). 외부 서비스인데 모델을 고르지 않았으면 문제다(서버도 거부한다 — 창을 띄우기
```

llm.js — `validateConfig`:

바꾸기 전:
```js
    problems.push({ message: t("{0}: {1}", t(f.label), problem) + where, reveal: () => revealField(input) });
```
바꾼 뒤:
```js
    problems.push({ message: t("{0}: {1}", t(f.label), problem) + where, key: f.key, input, where, reveal: () => revealField(input) });
```


- [ ] **Step 5: `num_field.js` — 주석**

num_field.js — `revealField` 위 주석:

바꾸기 전:
```js
 *  고급 카드 안의 칸(기본 화면)이면 아무것도 못 한다 — [설정 적용]이 막혔을 때 고급을 켜고 그 칸까지 옮기는 일은 저장 모델 단계에서
 *  한다(탭별 기본 화면 계획의 '남은 것'). */
```
바꾼 뒤:
```js
 *  고급 카드 안의 칸(기본 화면)이면 아무것도 못 한다 — [설정 적용]이 그런 칸에 막히면 main.js가 '고급 설정 보기'를 켜고 그 칸으로 갈지 먼저
 *  묻고(창), 켠 뒤에 이 함수를 부른다(계획 7). */
```


- [ ] **Step 6: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_7_task4.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "설정을 적용하지 않았습니다 — '{0}' 칸의 값을 고친 뒤 [설정 적용]을 다시 누르세요",
    "ctx": "",
    "en": "Settings were not applied - fix the value in the '{0}' field, then click [Apply settings] again"
  },
  {
    "ko": "설정을 적용하지 않았습니다 — '고급 설정 보기'를 켜고 '{0}' 칸의 값을 고치세요",
    "ctx": "",
    "en": "Settings were not applied - turn on 'Show advanced' and fix the value in the '{0}' field"
  },
  {
    "ko": "'고급 설정 보기'를 켜고 그 칸으로 갈까요?",
    "ctx": "",
    "en": "Turn on 'Show advanced' and go to that field?"
  },
  {
    "ko": "숨겨 둔 칸 '{0}'의 값이 맞지 않아 설정을 적용하지 않았습니다.",
    "ctx": "",
    "en": "The hidden field '{0}' has a value that doesn't fit, so the settings were not applied."
  },
  {
    "ko": "'고급 설정 보기'는 누르는 즉시 저장되고, 사이드바 맨 아래에서 언제든 다시 끌 수 있습니다.",
    "ctx": "",
    "en": "'Show advanced' is saved as soon as you click it, and you can turn it off again at the bottom of the sidebar at any time."
  },
  {
    "ko": "켜고 그 칸으로 가기",
    "ctx": "",
    "en": "Turn on and go there"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 `web: +6 −0`(1660 → 1666개).

- [ ] **Step 7: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `200 passed`(웹 계약 188·문구 게이트 12)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검: Node 문법 검사 — `main.js`·`tabs/llm.js`·`num_field.js`.

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/js/tabs/llm.js OpenMascotAI_Server/Ui/web/js/num_field.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 숨은 고급 칸이 [설정 적용]을 막으면 쉬운 이름(숨긴 값 알림과 같은 이름)으로 알리고 '고급 설정 보기'를 켜고 그 칸으로 갈지 묻는 창 — 켜면 그 칸에 포커스와 고친 뒤 다시 누르라는 한 줄, 켜지 않으면 고치는 길 한 줄(켜기는 바로 저장되는 일이라 묻지 않고 켜지 않음)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 5: 서버·웹 — 목소리 파일·미리 듣기 문구를 쉬운 말로, 원문은 '▸ 자세히'에

[설정 적용]이 목소리 파일(감정별 참조 음성) 때문에 거부되거나 경고할 때와 [미리 듣기]가 거절될 때의 글을 스펙 §6(서버가 보내는 문구)대로 바꾼다. 예전 글은 감정 키와 버튼이 아닌 대괄호("참조 음성[happy]: 파일이 없습니다 — C:\…\a.wav"), 형식 이름("WAV 헤더…PCM"), 내부 설정 이름("TTS_REF_AUDIO_OVERRIDES는 객체(JSON object)여야 합니다")을 보였다.

- 목소리 파일 사유(`config_service._ref_msg`)는 "'{감정 이름}' 목소리 파일: {사유}" — 감정 이름은 `tts_client.EMOTION_LABELS`(받는 쪽이 번역 — 모르는 키는 그대로), 감정 키는 글에 넣지 않고 셋째 인자(`args[2]`)로만 싣는다(웹 `ref_audio.js`가 `REF_MSG_TPL`로 알아보고 `args[2]`로 줄을 찾아 `args[1]`(사유)을 그 줄 옆에 단다 — 예전처럼 한국어 원문을 정규식으로 파싱하던 길은 없앤다). 사유는 쉬운 말과 할 일, 파일은 이름만: "알 수 없는 감정입니다", "저장 형식이 잘못됐습니다 — 이 줄을 기본으로 되돌린 뒤 다시 고르세요", "고를 수 없는 언어입니다 — 한국어·일본어·영어·중국어 중에서 고르세요", "파일을 고르지 않았습니다 — 파일을 고르거나 이 줄을 기본으로 되돌리세요", "파일을 찾지 못했습니다({0}) — 옮기거나 지웠다면 다시 고르세요", "wav 파일이 아닙니다({0}) — wav 파일을 고르세요", "파일을 읽지 못했습니다({0}) — 녹음 프로그램에서 wav로 다시 저장한 파일을 고르세요", 경고 "길이가 {0}초입니다 — {1}~{2}초 길이일 때 목소리가 가장 자연스럽습니다"·"'그 파일에서 하는 말'이 비어 있습니다 — 그 파일에서 하는 말을 그대로 적으면 억양이 더 자연스럽습니다", 형식 전체가 깨졌으면 "캐릭터 목소리 설정을 읽지 못했습니다 — 목소리·듣기 탭에서 목소리 파일을 다시 고른 뒤 [설정 적용]을 누르세요". 저장 때의 사유에는 기술 원문이 남지 않아 따로 `tech`를 싣지 않는다(이 계획에서 정한 것).
- 프로필 불러오기의 목소리 파일 경고(`profile_service`)는 "{사유} (이 감정은 기본 목소리로 둡니다)"(예전 "{0} — 이 감정은 기본 목소리를 씁니다" — 사유 안의 대시와 겹쳤다).
- 미리 듣기 거절(`tts_preview.py` — `PreviewError`·`_bad_request`·`_bad_path`가 `tech`를 받는다, `routes/tts.py` `_error`가 `tech`·`tech_i18n`을 싣는다): 칸 이름은 화면 이름(`_FIELD_NAMES` — '목소리 파일'·'그 파일에서 하는 말'·'목소리 파일의 언어'·'미리 들을 문장'·'읽을 언어'), 거절은 쉬운 말과 할 일("서버의 data 폴더에 있는 파일은 쓸 수 없습니다 — 다른 폴더의 파일을 고르세요", "이 폴더의 파일은 미리 들을 수 없습니다 — 사용자 폴더(예: 문서) 안으로 옮긴 뒤 고르세요", "네트워크에 있는 파일은 미리 들을 수 없습니다 — …", "파일이 너무 큽니다({0}) — {1}MB보다 작은 파일을 고르세요" 등), 받은 경로·옛 규칙 문장("감정은 … 중 하나여야 합니다" 등)은 `tech`. 합성 실패(502)는 "목소리를 만들지 못했습니다 — 잠시 뒤 다시 누르고, 계속되면 다른 목소리 파일로 들어 보세요", 그 사유("HTTP 500" 등)는 `tech`.
- 웹: `download.js` `fetchFile`이 오류의 `tech`·`tech_i18n`을 `err.tech`·`err.techI18n`으로 싣고, `preview.js`가 상태 줄 아래 '▸ 자세히'(`moreHtml("tf-preview-more")`)에 원문을 둔다(새로 누르면 거둔다 — 원문은 상태 줄·알림에 나오지 않는다).

**Files:**
- Modify: `OpenMascotAI_Server/Core/manager/config_service.py` (`_ref_msg`, `validate_ref_audio`)
- Modify: `OpenMascotAI_Server/Core/manager/profile_service.py` (`load_changes`의 경고 꼴)
- Modify: `OpenMascotAI_Server/Core/manager/tts_preview.py` (머리 주석·import, `PreviewError`·`_bad_request`·`_bad_path`·새 `_FIELD_NAMES`, `_text_field`, `parse_request`, `_refuse_outside`, `check_ref_path`)
- Modify: `OpenMascotAI_Server/Core/manager/routes/tts.py` (머리 주석·import, `_error`, 거절·502)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/ref_audio.js` (`REF_MSG_TPL`, `showRefWarnings`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter.js` (`onSaved` 위 주석)
- Modify: `OpenMascotAI_Server/Ui/web/js/download.js` (머리 주석, `fetchFile`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/preview.js` (머리 주석·import, `listenHtml`, `playPreview`)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_config_service.py`, `tests/manager/test_manager_app.py`, `tests/manager/test_routes_profiles.py`, `tests/manager/test_tts_preview.py`, `tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

옛 "참조 음성[감정키]: …" 꼴을 보던 테스트를 새 꼴(감정 키는 `args[2]`)로 고치고, 새 계약 셋을 덧붙인다 — 목소리 파일 글이 쉬운 말인지(`test_voice_file_messages_speak_plainly` — 감정 키·전체 경로·형식 이름·대괄호가 없다), 미리 듣기 거절의 원문은 `tech`인지(`test_refusals_speak_plainly_and_keep_the_raw_cause_in_tech`), 웹의 '▸ 자세히'와 줄 경고(`test_voice_preview_failure_details_and_row_warnings`).

test_config_service.py — `test_validate_ref_audio_items_carry_row_key_and_nested_reason`:

바꾸기 전:
```python
    """웹 ref_audio.js는 tpl "참조 음성[{0}]: {1}"의 args[0]으로 행을 찾고 args[1](중첩 템플릿)을 번역해 붙인다."""
    errors, _ = _validate_ref_audio_items({"happy": {"path": str(tmp_path / "no.wav"), "text": "x", "lang": "ko"}})
    assert errors[0]["msg"] == f"참조 음성[happy]: 파일이 없습니다 — {tmp_path / 'no.wav'}"
    assert errors[0]["msg_i18n"] == {"tpl": "참조 음성[{0}]: {1}",
                                     "args": ["happy", {"tpl": "파일이 없습니다 — {0}", "args": [str(tmp_path / "no.wav")]}]}
    errors, _ = _validate_ref_audio_items([1])
    assert errors[0] == {"msg": "TTS_REF_AUDIO_OVERRIDES는 객체(JSON object)여야 합니다", "msg_i18n": None}
```
바꾼 뒤:
```python
    """웹 ref_audio.js는 tpl "'{0}' 목소리 파일: {1}"을 알아보고 args[2](감정 키)로 행을 찾아 args[1](중첩 템플릿)을 번역해 붙인다 — 감정 이름
    (args[0])도 중첩 템플릿이라 받는 쪽이 번역하고, 감정 키·버튼이 아닌 대괄호·전체 경로는 글에 없다(계획 7)."""
    errors, _ = _validate_ref_audio_items({"happy": {"path": str(tmp_path / "no.wav"), "text": "x", "lang": "ko"}})
    assert errors[0]["msg"] == "'기쁨' 목소리 파일: 파일을 찾지 못했습니다(no.wav) — 옮기거나 지웠다면 다시 고르세요"
    assert errors[0]["msg_i18n"] == {"tpl": "'{0}' 목소리 파일: {1}",
                                     "args": [{"tpl": "기쁨", "args": []},
                                              {"tpl": "파일을 찾지 못했습니다({0}) — 옮기거나 지웠다면 다시 고르세요", "args": ["no.wav"]},
                                              "happy"]}
    errors, _ = _validate_ref_audio_items([1])
    assert errors[0] == {"msg": "캐릭터 목소리 설정을 읽지 못했습니다 — 목소리·듣기 탭에서 목소리 파일을 다시 고른 뒤 [설정 적용]을 누르세요",
                         "msg_i18n": None}
```

test_config_service.py — `test_validate_ref_audio_rejects_missing_file_and_bad_lang`:

바꾸기 전:
```python
    assert len(errors) == 1 and "happy" in errors[0] and "파일이 없습니다" in errors[0]
```
바꾼 뒤:
```python
    assert len(errors) == 1 and "'기쁨' 목소리 파일" in errors[0] and "파일을 찾지 못했습니다(no.wav)" in errors[0]
    assert str(tmp_path) not in errors[0], "파일 이름만 — 전체 경로는 그 줄의 풍선에 있다"
```

test_config_service.py — `test_validate_ref_audio_rejects_non_wav_and_unreadable`:

바꾸기 전:
```python
    assert len(errors) == 1 and ".wav" in errors[0]
    fake = tmp_path / "fake.wav"; fake.write_bytes(b"not a wav at all")
    errors, _ = validate_ref_audio({"angry": {"path": str(fake), "text": "x", "lang": "ko"}})
    assert len(errors) == 1 and "WAV" in errors[0]
```
바꾼 뒤:
```python
    assert len(errors) == 1 and "wav 파일이 아닙니다(voice.mp3)" in errors[0]
    fake = tmp_path / "fake.wav"; fake.write_bytes(b"not a wav at all")
    errors, _ = validate_ref_audio({"angry": {"path": str(fake), "text": "x", "lang": "ko"}})
    assert len(errors) == 1 and "파일을 읽지 못했습니다(fake.wav)" in errors[0] and "PCM" not in errors[0]
```

test_config_service.py — `test_validate_ref_audio_rejects_unknown_emotion_and_empty_path`:

바꾸기 전:
```python
    assert len(errors) == 1 and "경로" in errors[0]
```
바꾼 뒤:
```python
    assert len(errors) == 1 and "파일을 고르지 않았습니다" in errors[0]
```

test_config_service.py — `test_validate_ref_audio_warns_on_duration_and_empty_text`:

바꾸기 전:
```python
    assert any("happy" in w and "2.0초" in w for w in warnings)
    assert any("happy" in w and "대사" in w for w in warnings)
    assert any("sad" in w and "15.0초" in w for w in warnings)
```
바꾼 뒤:
```python
    assert "'기쁨' 목소리 파일: 길이가 2.0초입니다 — 3~10초 길이일 때 목소리가 가장 자연스럽습니다" in warnings
    assert any(w.startswith("'기쁨' 목소리 파일: '그 파일에서 하는 말'이 비어 있습니다") for w in warnings)
    assert any(w.startswith("'슬픔' 목소리 파일: 길이가 15.0초입니다") for w in warnings)
```

test_config_service.py — `test_validate_ref_audio_accepts_json_string`:

바꾸기 전:
```python
    assert len(errors) == 1 and "JSON" in errors[0]
```
바꾼 뒤:
```python
    assert len(errors) == 1 and "캐릭터 목소리 설정을 읽지 못했습니다" in errors[0]
```

test_config_service.py 끝에 덧붙인다:

```python


def test_voice_file_messages_speak_plainly():
    """계획 7 Task 5 — 감정별 목소리 파일 문구(스펙 2026-10-13 control-panel-ui §6): 감정 키 대신 감정 이름, 버튼이 아닌 대괄호 없음, 형식 이름
    (PCM·WAV 머리글)·설정 키 이름(TTS_REF_AUDIO_OVERRIDES)·'참조 음성'·'대사' 없이 할 일까지. 웹과 같은 틀 "'{0}' 목소리 파일: {1}"을 쓴다
    (tabs/ttsfilter/ref_audio.js REF_MSG_TPL — 감정 키는 args[2])."""
    import ast
    import inspect
    import re
    from pathlib import Path

    tree = ast.parse(inspect.getsource(config_service))
    texts = []
    for fn in (n for n in ast.walk(tree) if isinstance(n, ast.FunctionDef) and n.name in ("validate_ref_audio", "_ref_msg")):
        for call in ast.walk(fn):
            if isinstance(call, ast.Call) and isinstance(call.func, ast.Name) and call.func.id in ("ui_text", "ui_fields"):
                literals = [a.value for a in call.args if isinstance(a, ast.Constant) and isinstance(a.value, str) and a.value != "msg"]
                texts += literals[:1]
    assert len(texts) >= 11 and "'{0}' 목소리 파일: {1}" in texts, texts
    for text in texts:
        for old in ("참조 음성", "PCM", "WAV", "TTS_", "대사", "JSON", "[{0}]"):
            assert old not in text, f"{old!r} — {text}"
        assert "[" not in text.replace("[설정 적용]", ""), f"대괄호는 화면의 버튼 이름에만 — {text}"
    ra = (Path(config_service.__file__).resolve().parents[2] / "Ui" / "web" / "js" / "tabs" / "ttsfilter" / "ref_audio.js").read_text(encoding="utf-8")
    assert 'const REF_MSG_TPL = "\'{0}\' 목소리 파일: {1}";' in ra and "add(String(w.args[2])," in ra
    assert not re.search(r"참조 음성\\\[", ra), "옛 원문 파싱(참조 음성[감정키])은 없다"
```


test_manager_app.py — `test_config_put_rejects_bad_ref_audio_without_saving`:

바꾸기 전:
```python
        assert "참조 음성[happy]" in r.json()["detail"]
        # 조각별 템플릿(웹 api.js detailI18n → tErr·ref_audio.js 행 표시)
        assert r.json()["detail_i18n"][0]["tpl"] == "참조 음성[{0}]: {1}"
        assert r.json()["detail_i18n"][0]["args"][0] == "happy"
```
바꾼 뒤:
```python
        assert "'기쁨' 목소리 파일: 파일을 찾지 못했습니다(none.wav)" in r.json()["detail"]
        # 조각별 템플릿(웹 api.js detailI18n → tErr·ref_audio.js 행 표시 — 감정 키는 args[2], 계획 7)
        assert r.json()["detail_i18n"][0]["tpl"] == "'{0}' 목소리 파일: {1}"
        assert r.json()["detail_i18n"][0]["args"][2] == "happy"
```

test_manager_app.py — `test_config_put_saves_ref_audio_and_returns_warnings`:

바꾸기 전:
```python
        assert len(body["warnings"]) == 2 and all("참조 음성[sad]" in w for w in body["warnings"])
        # warnings는 문자열 목록 그대로, warnings_i18n은 같은 순서의 {tpl, args}
        assert [m["tpl"] for m in body["warnings_i18n"]] == ["참조 음성[{0}]: {1}"] * 2
        assert all(m["args"][0] == "sad" for m in body["warnings_i18n"])
```
바꾼 뒤:
```python
        assert len(body["warnings"]) == 2 and all(w.startswith("'슬픔' 목소리 파일: ") for w in body["warnings"])
        # warnings는 문자열 목록 그대로, warnings_i18n은 같은 순서의 {tpl, args}(감정 키는 args[2])
        assert [m["tpl"] for m in body["warnings_i18n"]] == ["'{0}' 목소리 파일: {1}"] * 2
        assert all(m["args"][2] == "sad" for m in body["warnings_i18n"])
```


test_routes_profiles.py — `test_load_skips_missing_lora_and_reference_audio_with_warnings`:

바꾸기 전:
```python
    assert "{0} — 이 감정은 기본 목소리를 씁니다" in tpls
    assert any("happy" in w for w in body["warnings"])
```
바꾼 뒤:
```python
    assert "{0} (이 감정은 기본 목소리로 둡니다)" in tpls
    ref_warn = next(w for w in body["warnings"] if "목소리 파일" in w)
    assert ref_warn.startswith("'기쁨' 목소리 파일: ") and str(tmp_path) not in ref_warn, "감정 이름과 파일 이름만(전체 경로 없이 — 계획 7)"
```


test_tts_preview.py — `test_tts_server_failure_is_a_502`:

바꾸기 전:
```python
    assert r.status_code == 502 and _code(r) == "tts_failed" and "HTTP 500" in r.json()["detail"]
```
바꾼 뒤:
```python
    assert r.status_code == 502 and _code(r) == "tts_failed"
    # 기본 화면 문장은 쉬운 말과 할 일, 원문("HTTP 500")은 '▸ 자세히'(tech — 계획 7)
    assert "HTTP 500" not in r.json()["detail"] and r.json()["tech"] == "HTTP 500"
    assert r.json()["detail"].startswith("목소리를 만들지 못했습니다 — 잠시 뒤 다시 누르고")
```

test_tts_preview.py 끝에 덧붙인다:

```python


def test_refusals_speak_plainly_and_keep_the_raw_cause_in_tech(client, state, home, tmp_path):
    """계획 7 Task 5 — 미리 듣기 거절은 쉬운 말과 할 일(목소리·듣기 탭의 이름, 파일 이름만), 받은 경로·형식 이름은 tech(웹 '▸ 자세히' —
    스펙 2026-10-13 control-panel-ui §6). 예전 "참조 음성은 …"·"PCM .wav 권장"·칸 키 이름(text)은 기본 화면에 나오지 않는다."""
    outside = _wav(tmp_path / "outside" / "x.wav")
    body = client.post("/api/tts/preview", json={"emotion": "happy", "path": outside}).json()
    assert body["code"] == "bad_path" and body["tech"] == outside
    assert body["detail"] == "이 폴더의 파일은 미리 들을 수 없습니다 — 사용자 폴더(예: 문서) 안으로 옮긴 뒤 고르세요"
    missing = str(home / "missing.wav")
    body = client.post("/api/tts/preview", json={"emotion": "happy", "path": missing}).json()
    assert body["detail"] == "파일을 찾지 못했습니다(missing.wav) — 옮기거나 지웠다면 다시 고르세요" and body["tech"] == missing
    bad = home / "bad.wav"
    bad.write_bytes(b"not a wav at all")
    body = client.post("/api/tts/preview", json={"emotion": "happy", "path": str(bad)}).json()
    assert "PCM" not in body["detail"] and "PCM" in body["tech"] and body["tech_i18n"]["tpl"].startswith("WAV 헤더를")
    body = client.post("/api/tts/preview", json={"emotion": "happy", "lang": "fr"}).json()
    assert body["detail"] == "고를 수 없는 언어입니다 — 한국어·일본어·영어·중국어 중에서 고르세요" and "ko/ja/en/zh" in body["tech"]
    body = client.post("/api/tts/preview", json={"emotion": "happy", "text": "가" * 301}).json()
    assert body["detail"] == "'그 파일에서 하는 말'은(는) 300자까지 쓸 수 있습니다"
    assert state["posted"] == []
```


test_web_ui_static.py 끝에 덧붙인다:

```python


def test_voice_preview_failure_details_and_row_warnings():
    """계획 7 Task 5 — 미리 듣기 실패의 원문(받은 경로·합성 실패 "HTTP 500" — 서버 tech)은 상태 줄 아래 '▸ 자세히'에만(공용 details.js), 상태 줄·
    알림은 서버의 쉬운 사유. download.js도 api.js처럼 오류 본문의 tech·tech_i18n을 옮긴다. 저장 경고·거부는 서버의 새 틀("'{0}' 목소리 파일:
    {1}" — 감정 키는 args[2])로 그 감정 줄 옆에 단다(템플릿이 아닌 글은 건너뛴다)."""
    pv = _read("tabs/ttsfilter/preview.js")
    assert 'import { fillMore, moreHtml } from "../../details.js";' in pv
    listen = _fn_body(pv, "export function listenHtml(")
    assert listen.index('id="tf-preview-status"') < listen.index('${moreHtml("tf-preview-more")}')
    play = _fn_body(pv, "export async function playPreview(")
    assert play.index('fillMore("tf-preview-more", []);') < play.index("await fetchFile(")
    assert 'fillMore("tf-preview-more", [tMsg({ tech: err.tech, tech_i18n: err.techI18n }, "tech")]);' in play
    dl = _fn_body(_read("download.js"), "export async function fetchFile(")
    assert 'err.tech = body && typeof body.tech === "string" ? body.tech : "";' in dl and "err.techI18n = " in dl
    ra = _read("tabs/ttsfilter/ref_audio.js")
    warn = _fn_body(ra, "export function showRefWarnings(")
    assert "add(String(w.args[2])," in warn and "re.exec(" not in warn and "참조 음성" not in warn
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_config_service.py tests/manager/test_manager_app.py tests/manager/test_routes_profiles.py tests/manager/test_tts_preview.py tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: FAIL — `13 failed, 469 passed, 1 skipped` — `test_config_service.py`의 `test_validate_ref_audio_items_carry_row_key_and_nested_reason`·`test_validate_ref_audio_rejects_missing_file_and_bad_lang`·`test_validate_ref_audio_rejects_non_wav_and_unreadable`·`test_validate_ref_audio_rejects_unknown_emotion_and_empty_path`·`test_validate_ref_audio_warns_on_duration_and_empty_text`·`test_validate_ref_audio_accepts_json_string`·새 `test_voice_file_messages_speak_plainly`, `test_manager_app.py`의 `test_config_put_rejects_bad_ref_audio_without_saving`·`test_config_put_saves_ref_audio_and_returns_warnings`, `test_routes_profiles.py`의 `test_load_skips_missing_lora_and_reference_audio_with_warnings`, `test_tts_preview.py`의 `test_tts_server_failure_is_a_502`·새 `test_refusals_speak_plainly_and_keep_the_raw_cause_in_tech`, 웹 계약 새 `test_voice_preview_failure_details_and_row_warnings`.

- [ ] **Step 3: `config_service.py` — 목소리 파일 사유**

config_service.py — `_ref_msg`:

바꾸기 전:
```python
    """"참조 음성[감정키]: 사유" 한 건 — 사유는 중첩 템플릿(웹 ref_audio.js가 args[0]으로 행을 찾고 args[1]을 번역)."""
    return ui_fields("msg", "참조 음성[{0}]: {1}", key, reason)
```
바꾼 뒤:
```python
    """감정별 목소리 파일 한 건의 문제 — "'기쁨' 목소리 파일: 사유"(스펙 2026-10-13 control-panel-ui §6 — 예전 "참조 음성[happy]: 사유"는 감정 키와
    버튼이 아닌 대괄호를 보였다). 감정 이름(tts_client.EMOTION_LABELS — 모르는 키는 그대로)과 사유는 중첩 템플릿이라 받는 쪽이 번역한다. 감정
    키는 글에 넣지 않고 셋째 인자로만 싣는다 — 웹 ref_audio.js가 tpl(REF_MSG_TPL)로 이 문구를 알아보고 args[2]로 줄을 찾아 args[1](사유)을 그
    줄 옆에 단다. 사유에는 기술 원문(형식 이름·전체 경로)을 넣지 않는다 — 파일 이름과 할 일만."""
    from Core.speech.tts_client import EMOTION_LABELS   # 함수 안 import — tts_client는 requests를 끌어온다(관리 앱 기동 경로를 가볍게)
    label = UiText(EMOTION_LABELS[key]) if key in EMOTION_LABELS else str(key)
    return ui_fields("msg", "'{0}' 목소리 파일: {1}", label, reason, key)
```

config_service.py — `validate_ref_audio` 독스트링:

바꾸기 전:
```python
    사용자에게 알린다. 메시지는 전부 "참조 음성[감정키]: 사유" 형식 — UI가 감정키로
    행을 찾아 옆에 표시한다(템플릿이 있으면 msg_i18n args로, 구 응답은 원문 파싱).
```
바꾼 뒤:
```python
    사용자에게 알린다. 감정별 메시지는 전부 "'감정 이름' 목소리 파일: 사유" 형식(_ref_msg) — UI가 msg_i18n의 감정 키(args[2])로
    행을 찾아 옆에 표시한다. 사유는 쉬운 말과 할 일(파일 이름만 — 전체 경로·형식 이름은 넣지 않는다).
```

config_service.py — `validate_ref_audio`:

바꾸기 전:
```python
            return [ui_fields("msg", "TTS_REF_AUDIO_OVERRIDES: JSON을 해석할 수 없습니다")], []
    if not isinstance(overrides, dict):
        return [ui_fields("msg", "TTS_REF_AUDIO_OVERRIDES는 객체(JSON object)여야 합니다")], []
    for key, item in overrides.items():
        if key not in server_config.TTS_EMOTION_KEYS:
            errors.append(_ref_msg(key, ui_text("알 수 없는 감정 키입니다")))
            continue
        if not isinstance(item, dict):
            errors.append(_ref_msg(key, ui_text("항목 형식이 잘못되었습니다")))
            continue
        lang = str(item.get("lang") or "").strip().lower()
        if lang not in server_config.TTS_PROMPT_LANGS:
            errors.append(_ref_msg(key, ui_text("지원하지 않는 대사 언어 '{0}' (ko/ja/en/zh)", lang)))
        path = str(item.get("path") or "")
        if not path:
            errors.append(_ref_msg(key, ui_text("파일 경로가 비어 있습니다")))
            continue
        if not os.path.isfile(path):
            errors.append(_ref_msg(key, ui_text("파일이 없습니다 — {0}", path)))
            continue
        if not path.lower().endswith(".wav"):
            errors.append(_ref_msg(key, ui_text(".wav 파일만 지원합니다 — {0}", os.path.basename(path))))
            continue
        duration = _wav_duration(path)
        if duration is None:
            errors.append(_ref_msg(key, ui_text("WAV 헤더를 읽을 수 없습니다(PCM .wav 권장) — {0}",
                                                os.path.basename(path))))
            continue
        if not (REF_AUDIO_MIN_SEC <= duration <= REF_AUDIO_MAX_SEC):
            warnings.append(_ref_msg(key, ui_text("길이 {0}초 — 권장 {1}~{2}초를 벗어나 품질이 떨어질 수 있습니다",
                                                  f"{duration:.1f}", f"{REF_AUDIO_MIN_SEC:.0f}",
                                                  f"{REF_AUDIO_MAX_SEC:.0f}")))
        if not str(item.get("text") or "").strip():
            warnings.append(_ref_msg(key, ui_text("대사가 비어 있습니다 — 참조 음성의 대사를 넣어야 억양·품질이 좋아집니다")))
```
바꾼 뒤:
```python
            return [ui_fields("msg", "캐릭터 목소리 설정을 읽지 못했습니다 — 목소리·듣기 탭에서 목소리 파일을 다시 고른 뒤 [설정 적용]을 "
                                     "누르세요")], []
    if not isinstance(overrides, dict):
        return [ui_fields("msg", "캐릭터 목소리 설정을 읽지 못했습니다 — 목소리·듣기 탭에서 목소리 파일을 다시 고른 뒤 [설정 적용]을 "
                                 "누르세요")], []
    for key, item in overrides.items():
        if key not in server_config.TTS_EMOTION_KEYS:
            errors.append(_ref_msg(key, ui_text("알 수 없는 감정입니다")))
            continue
        if not isinstance(item, dict):
            errors.append(_ref_msg(key, ui_text("저장 형식이 잘못됐습니다 — 이 줄을 기본으로 되돌린 뒤 다시 고르세요")))
            continue
        lang = str(item.get("lang") or "").strip().lower()
        if lang not in server_config.TTS_PROMPT_LANGS:
            errors.append(_ref_msg(key, ui_text("고를 수 없는 언어입니다 — 한국어·일본어·영어·중국어 중에서 고르세요")))
        path = str(item.get("path") or "")
        if not path:
            errors.append(_ref_msg(key, ui_text("파일을 고르지 않았습니다 — 파일을 고르거나 이 줄을 기본으로 되돌리세요")))
            continue
        if not os.path.isfile(path):
            errors.append(_ref_msg(key, ui_text("파일을 찾지 못했습니다({0}) — 옮기거나 지웠다면 다시 고르세요",
                                                os.path.basename(path))))
            continue
        if not path.lower().endswith(".wav"):
            errors.append(_ref_msg(key, ui_text("wav 파일이 아닙니다({0}) — wav 파일을 고르세요", os.path.basename(path))))
            continue
        duration = _wav_duration(path)
        if duration is None:
            errors.append(_ref_msg(key, ui_text("파일을 읽지 못했습니다({0}) — 녹음 프로그램에서 wav로 다시 저장한 파일을 고르세요",
                                                os.path.basename(path))))
            continue
        if not (REF_AUDIO_MIN_SEC <= duration <= REF_AUDIO_MAX_SEC):
            warnings.append(_ref_msg(key, ui_text("길이가 {0}초입니다 — {1}~{2}초 길이일 때 목소리가 가장 자연스럽습니다",
                                                  f"{duration:.1f}", f"{REF_AUDIO_MIN_SEC:.0f}",
                                                  f"{REF_AUDIO_MAX_SEC:.0f}")))
        if not str(item.get("text") or "").strip():
            warnings.append(_ref_msg(key, ui_text("'그 파일에서 하는 말'이 비어 있습니다 — 그 파일에서 하는 말을 그대로 적으면 억양이 "
                                                  "더 자연스럽습니다")))
```


- [ ] **Step 4: `profile_service.py` — 불러오기 경고 꼴**

profile_service.py — `load_changes`:

바꾸기 전:
```python
            warnings.extend(ui_fields("msg", "{0} — 이 감정은 기본 목소리를 씁니다", ui_of(err, "msg")) for err in errors)
```
바꾼 뒤:
```python
            warnings.extend(ui_fields("msg", "{0} (이 감정은 기본 목소리로 둡니다)", ui_of(err, "msg")) for err in errors)
```


- [ ] **Step 5: `tts_preview.py` — 거절은 쉬운 말, 원문은 tech**

tts_preview.py — 머리 주석:

바꾸기 전:
```python
# 막는다.
```
바꾼 뒤:
```python
# 막는다.
# 거절 문구는 쉬운 말과 할 일(목소리·듣기 탭의 이름 — 파일 이름만), 받은 경로·형식 이름 같은 원문은 tech로 따로 싣는다(웹 '▸ 자세히' — 스펙
# 2026-10-13 control-panel-ui §6).
```

tts_preview.py — import 줄:

바꾸기 전:
```python
from Core.runtime.ui_text import ui_fields
```
바꾼 뒤:
```python
from Core.runtime.ui_text import ui_fields, ui_text
```

tts_preview.py — `PreviewError`·`_bad_request`·`_bad_path`, 새 `_FIELD_NAMES`:

바꾸기 전:
```python
    """미리듣기 거절 — HTTP 상태, 기계가 읽는 code, 사람 말 사유(ui_fields("msg", …))."""

    def __init__(self, status: int, code: str, problem: dict):
        """status·code·problem(ui_fields("msg", …))을 담는다 — 라우트가 {"detail", "detail_i18n", "code"}로 바꾼다."""
        super().__init__(problem.get("msg"))
        self.status, self.code, self.problem = status, code, problem


def _bad_request(problem: dict) -> PreviewError:
    """400 bad_request 거절 — problem은 호출부가 ui_fields("msg", 리터럴, …)로 만든다(i18n 추출은 리터럴만 본다)."""
    return PreviewError(400, "bad_request", problem)


def _bad_path(problem: dict) -> PreviewError:
    """400 bad_path 거절 — 참조 음성 파일이 허용되지 않음."""
    return PreviewError(400, "bad_path", problem)
```
바꾼 뒤:
```python
    """미리듣기 거절 — HTTP 상태, 기계가 읽는 code, 사람 말 사유(ui_fields("msg", …)), 원문(tech — 받은 경로 등, 웹 '▸ 자세히', 없으면 "")."""

    def __init__(self, status: int, code: str, problem: dict, tech=""):
        """status·code·problem(ui_fields("msg", …))·tech(글 또는 ui_text)를 담는다 — 라우트가 {"detail", "detail_i18n", "code", "tech",
        "tech_i18n"}로 바꾼다."""
        super().__init__(problem.get("msg"))
        self.status, self.code, self.problem, self.tech = status, code, problem, tech


def _bad_request(problem: dict, tech="") -> PreviewError:
    """400 bad_request 거절 — problem은 호출부가 ui_fields("msg", 리터럴, …)로 만든다(i18n 추출은 리터럴만 본다)."""
    return PreviewError(400, "bad_request", problem, tech)


def _bad_path(problem: dict, tech="") -> PreviewError:
    """400 bad_path 거절 — 목소리 파일이 허용되지 않음. tech는 받은 경로 같은 원문('▸ 자세히')."""
    return PreviewError(400, "bad_path", problem, tech)


# 요청 칸 → 화면 이름(거절 문구에 칸 키 대신 넣는다 — 받는 쪽이 번역, 목소리·듣기 탭의 이름)
_FIELD_NAMES = {"path": ui_text("목소리 파일"), "text": ui_text("그 파일에서 하는 말"), "lang": ui_text("목소리 파일의 언어"),
                "sentence": ui_text("미리 들을 문장"), "text_lang": ui_text("읽을 언어")}
```

tts_preview.py — `_text_field`:

바꾸기 전:
```python
        raise _bad_request(ui_fields("msg", "{0} 칸은 글이어야 합니다", name))
    value = value.strip()
    if len(value) > limit:
        raise _bad_request(ui_fields("msg", "{0} 칸은 {1}자까지 쓸 수 있습니다", name, limit))
```
바꾼 뒤:
```python
        raise _bad_request(ui_fields("msg", "'{0}' 칸에는 글을 넣어야 합니다", _FIELD_NAMES.get(name, name)))
    value = value.strip()
    if len(value) > limit:
        raise _bad_request(ui_fields("msg", "'{0}'은(는) {1}자까지 쓸 수 있습니다", _FIELD_NAMES.get(name, name), limit))
```

tts_preview.py — `parse_request` — 감정:

바꾸기 전:
```python
        raise _bad_request(ui_fields("msg", "감정은 {0} 중 하나여야 합니다", ", ".join(server_config.TTS_EMOTION_KEYS)))
```
바꾼 뒤:
```python
        raise _bad_request(ui_fields("msg", "알 수 없는 감정입니다 — 페이지를 새로 읽은 뒤 다시 누르세요"),
                           ui_text("감정은 {0} 중 하나여야 합니다", ", ".join(server_config.TTS_EMOTION_KEYS)))
```

tts_preview.py — `parse_request` — 언어 둘:

바꾸기 전:
```python
        raise _bad_request(ui_fields("msg", "참조 음성 대사 언어는 {0} 중 하나여야 합니다",
                                     "/".join(server_config.TTS_PROMPT_LANGS)))
    text_lang = (_text_field(data, "text_lang", 8) or str(server_config.TTS.TTS_LANGUAGE or "ko")).lower()
    if text_lang not in TEXT_LANGS:
        raise _bad_request(ui_fields("msg", "합성 언어는 {0} 중 하나여야 합니다", "/".join(TEXT_LANGS)))
```
바꾼 뒤:
```python
        raise _bad_request(ui_fields("msg", "고를 수 없는 언어입니다 — 한국어·일본어·영어·중국어 중에서 고르세요"),
                           ui_text("참조 음성 대사 언어는 {0} 중 하나여야 합니다", "/".join(server_config.TTS_PROMPT_LANGS)))
    text_lang = (_text_field(data, "text_lang", 8) or str(server_config.TTS.TTS_LANGUAGE or "ko")).lower()
    if text_lang not in TEXT_LANGS:
        raise _bad_request(ui_fields("msg", "읽을 언어를 알아보지 못했습니다 — '읽을 언어'를 다시 고르세요"),
                           ui_text("합성 언어는 {0} 중 하나여야 합니다", "/".join(TEXT_LANGS)))
```

tts_preview.py — `_refuse_outside`:

바꾸기 전:
```python
        raise _bad_path(ui_fields("msg", "서버 data 폴더의 파일은 참조 음성으로 쓸 수 없습니다"))
    if not any(_inside(norm, root) for root in roots):
        raise _bad_path(ui_fields("msg", "참조 음성은 사용자 폴더, 내장 목소리 폴더, 지금 쓰는 참조 음성 폴더 안의 파일만 "
                                         "미리 들을 수 있습니다 — {0}", raw))
```
바꾼 뒤:
```python
        raise _bad_path(ui_fields("msg", "서버의 data 폴더에 있는 파일은 쓸 수 없습니다 — 다른 폴더의 파일을 고르세요"), raw)
    if not any(_inside(norm, root) for root in roots):
        raise _bad_path(ui_fields("msg", "이 폴더의 파일은 미리 들을 수 없습니다 — 사용자 폴더(예: 문서) 안으로 옮긴 뒤 고르세요"), raw)
```

tts_preview.py — `check_ref_path`:

바꾸기 전:
```python
        raise _bad_path(ui_fields("msg", "장치 경로 형식(\\\\?\\ 등)은 쓸 수 없습니다 — 일반 파일 경로로 고르세요"))
    if _is_network(raw):
        raise _bad_path(ui_fields("msg", "네트워크 경로의 참조 음성은 미리 들을 수 없습니다 — 이 컴퓨터에 있는 파일을 고르세요"))
    if not os.path.isabs(raw):
        raise _bad_path(ui_fields("msg", "참조 음성 파일은 전체 경로로 지정하세요 — {0}", raw))
    if not raw.lower().endswith(".wav"):
        raise _bad_path(ui_fields("msg", ".wav 파일만 미리 들을 수 있습니다 — {0}", os.path.basename(raw)))
```
바꾼 뒤:
```python
        raise _bad_path(ui_fields("msg", "이런 형식의 경로는 쓸 수 없습니다 — 이 컴퓨터에 있는 파일을 다시 고르세요"), raw)
    if _is_network(raw):
        raise _bad_path(ui_fields("msg", "네트워크에 있는 파일은 미리 들을 수 없습니다 — 이 컴퓨터에 있는 파일을 고르세요"), raw)
    if not os.path.isabs(raw):
        raise _bad_path(ui_fields("msg", "파일 위치를 알아보지 못했습니다 — 파일을 다시 고르세요"), raw)
    if not raw.lower().endswith(".wav"):
        raise _bad_path(ui_fields("msg", "wav 파일만 미리 들을 수 있습니다({0}) — wav 파일을 고르세요", os.path.basename(raw)))
```

tts_preview.py — `check_ref_path`:

바꾸기 전:
```python
        raise _bad_path(ui_fields("msg", "네트워크 경로의 참조 음성은 미리 들을 수 없습니다 — 이 컴퓨터에 있는 파일을 고르세요"))
    _refuse_outside(os.path.normcase(real), _norm(data_dir), allowed_roots(), raw)
    if not os.path.isfile(real):
        raise _bad_path(ui_fields("msg", "파일이 없습니다 — {0}", raw))
    if os.path.getsize(real) > REF_FILE_MAX_BYTES:
        raise _bad_path(ui_fields("msg", "참조 음성 파일이 너무 큽니다(최대 {0}MB) — {1}",
                                  REF_FILE_MAX_BYTES // (1024 * 1024), os.path.basename(raw)))
    if config_service._wav_duration(real) is None:
        raise _bad_path(ui_fields("msg", "WAV 헤더를 읽을 수 없습니다(PCM .wav 권장) — {0}", os.path.basename(raw)))
```
바꾼 뒤:
```python
        raise _bad_path(ui_fields("msg", "네트워크에 있는 파일은 미리 들을 수 없습니다 — 이 컴퓨터에 있는 파일을 고르세요"), raw)
    _refuse_outside(os.path.normcase(real), _norm(data_dir), allowed_roots(), raw)
    if not os.path.isfile(real):
        raise _bad_path(ui_fields("msg", "파일을 찾지 못했습니다({0}) — 옮기거나 지웠다면 다시 고르세요", os.path.basename(raw)), raw)
    if os.path.getsize(real) > REF_FILE_MAX_BYTES:
        raise _bad_path(ui_fields("msg", "파일이 너무 큽니다({0}) — {1}MB보다 작은 파일을 고르세요",
                                  os.path.basename(raw), REF_FILE_MAX_BYTES // (1024 * 1024)))
    if config_service._wav_duration(real) is None:
        raise _bad_path(ui_fields("msg", "파일을 읽지 못했습니다({0}) — 녹음 프로그램에서 wav로 다시 저장한 파일을 고르세요",
                                  os.path.basename(raw)),
                        ui_text("WAV 헤더를 읽을 수 없습니다(PCM .wav 권장) — {0}", raw))
```


- [ ] **Step 6: `routes/tts.py` — 응답에 tech, 합성 실패 문구**

tts.py — 머리 주석:

바꾸기 전:
```python
# (tts_failed) — 전부 {"detail", "detail_i18n", "code"}. 규칙은 Core/manager/tts_preview, 말 속도는 Core/speech/tts_speed.
# 감정별 내장 기본값 조회(GET /api/tts/ref-audio/defaults)는 routes/config.py에 있다.
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 화면(목소리 카드 [미리 듣기])은 웹 W3 몫.
# EN: POST /api/tts/preview — synthesizes a preview through the running TTS server with the per-launch key and returns
#     audio/wav (speaking speed applied). 400/409/502/503 carry {"detail", "detail_i18n", "code"}.
```
바꾼 뒤:
```python
# (tts_failed) — 전부 {"detail", "detail_i18n", "code", "tech", "tech_i18n"}: detail은 쉬운 말과 할 일, 원문(받은 경로·형식 이름·합성 실패
# 사유 — "HTTP 500" 등)은 tech(웹 '▸ 자세히', 스펙 2026-10-13 control-panel-ui §6). 규칙은 Core/manager/tts_preview, 말 속도는 Core/speech/tts_speed.
# 감정별 내장 기본값 조회(GET /api/tts/ref-audio/defaults)는 routes/config.py에 있다.
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 화면(목소리 카드 [미리 듣기])은 웹 W3 몫.
# EN: POST /api/tts/preview — synthesizes a preview through the running TTS server with the per-launch key and returns
#     audio/wav (speaking speed applied). 400/409/502/503 carry {"detail", "detail_i18n", "code", "tech", "tech_i18n"} — a plain
#     reason plus the raw cause for the panel's "Details" fold.
```

tts.py — `_error`:

바꾸기 전:
```python
from Core.runtime.ui_text import ui_fields, ui_msgs
from Core.speech import tts_speed


def _error(status: int, code: str, problem: dict) -> JSONResponse:
    """오류 응답 — {"detail", "detail_i18n"}(웹 api.js·tErr) + 기계가 읽는 code."""
    return JSONResponse(status_code=status, content={**ui_msgs([problem]), "code": code})
```
바꾼 뒤:
```python
from Core.runtime.ui_text import ui_fields, ui_msgs, ui_value
from Core.speech import tts_speed


def _error(status: int, code: str, problem: dict, tech="") -> JSONResponse:
    """오류 응답 — {"detail", "detail_i18n"}(웹 tErr — 쉬운 말) + 기계가 읽는 code + 원문 tech·tech_i18n(웹 '▸ 자세히', 없으면 "")."""
    return JSONResponse(status_code=status, content={**ui_msgs([problem]), "code": code, **ui_value("tech", tech)})
```

tts.py — `build_router`:

바꾸기 전:
```python
            return _error(e.status, e.code, e.problem)
```
바꾼 뒤:
```python
            return _error(e.status, e.code, e.problem, e.tech)
```

tts.py — `build_router`:

바꾸기 전:
```python
            return _error(502, "tts_failed", ui_fields("msg", "목소리를 만들지 못했습니다 — {0}", reason))
```
바꾼 뒤:
```python
            return _error(502, "tts_failed", ui_fields("msg", "목소리를 만들지 못했습니다 — 잠시 뒤 다시 누르고, 계속되면 다른 목소리 "
                                                             "파일로 들어 보세요"), reason)
```


- [ ] **Step 7: 웹 — 줄 경고는 `args[2]`로, 미리 듣기 실패의 '▸ 자세히'**

ref_audio.js — `applyRefOverrides`:

바꾸기 전:
```js
// 서버 config_service._ref_msg 템플릿 — args[0]=감정키, args[1]=사유(중첩 {tpl, args})
const REF_MSG_TPL = "참조 음성[{0}]: {1}"; // loc-ignore — 서버 템플릿과 비교하는 계약 문자열

// 저장 응답의 경고/거부 사유를 감정키로 찾아 행 옆에 표시한다. items 원소는 서버 템플릿 {tpl, args}(번역해 표시)
// 또는 한국어 원문 문자열(템플릿 없는 응답 — "참조 음성[감정키]: ..." 형식을 파싱, 거부(400)는 " / "로 이어져 온다).
/** 저장 응답의 경고·거부 사유를 감정별 행 옆에 표시한다(템플릿 {tpl, args} 또는 원문 문자열). */
```
바꾼 뒤:
```js
// 서버 config_service._ref_msg 템플릿 — args[0]=감정 이름(중첩), args[1]=사유(중첩 {tpl, args}), args[2]=감정 키(글에는 없다 — 줄을 찾는 열쇠)
const REF_MSG_TPL = "'{0}' 목소리 파일: {1}"; // loc-ignore — 서버 템플릿과 비교하는 계약 문자열

// 저장 응답의 경고/거부 사유를 감정 키로 찾아 행 옆에 표시한다. items 원소는 서버 템플릿 {tpl, args}(사유를 번역해 표시) — 템플릿이 아닌 글
// (네트워크 오류 등)은 행과 무관해 건너뛴다(사이드바 알림이 이미 보인다).
/** 저장 응답의 경고·거부 사유를 감정별 행 옆에 표시한다(서버 템플릿 {tpl, args}만 — 감정 키는 args[2]). */
```

ref_audio.js — `showRefWarnings`:

바꾸기 전:
```js
  const re = /참조 음성\[([a-z]+)\]:\s*([^/]*)/g; // loc-ignore — 템플릿 없는 서버 원문 파싱
  for (const w of items || []) {
    if (w && typeof w === "object") {
      if (w.tpl !== REF_MSG_TPL || !Array.isArray(w.args)) continue;     // 행과 무관한 조각(JSON 형식 오류 등)
      const reason = w.args[1];
      add(String(w.args[0]), reason && typeof reason === "object" ? tMeta(reason) : t(String(reason ?? "")));
      continue;
    }
    let m;
    while ((m = re.exec(String(w))) !== null) add(m[1], m[2].trim());
```
바꾼 뒤:
```js
  for (const w of items || []) {
    if (!w || typeof w !== "object" || w.tpl !== REF_MSG_TPL || !Array.isArray(w.args)) continue;   // 행과 무관한 조각(형식 오류·글 등)
    const reason = w.args[1];
    add(String(w.args[2]), reason && typeof reason === "object" ? tMeta(reason) : t(String(reason ?? "")));
```


ttsfilter.js — `onSaved` 위 주석:

바꾸기 전:
```js
// 둘 다 "참조 음성[감정키]: 사유" 조각을 행 옆에 표시한다 (이전 저장의 경고는 지운다).
// 템플릿이 있으면 템플릿으로(번역), 없으면(구 서버·네트워크 오류) 한국어 원문을 파싱한다.
```
바꾼 뒤:
```js
// 둘 다 감정별 목소리 파일 조각("'기쁨' 목소리 파일: 사유" — 서버 템플릿)을 그 감정 줄 옆에 표시한다(이전 저장의 경고는 지운다).
// 템플릿이 없는 글(네트워크 오류 등)은 줄과 무관해 ref_audio.js가 건너뛴다.
```


download.js — 머리 주석:

바꾸기 전:
```js
// 쓰지 않는다. 비-2xx는 api.js와 같은 모양의 Error(detail·detailI18n — tErr가 사람 말로 번역 + code·status)로 던진다.
```
바꾼 뒤:
```js
// 쓰지 않는다. 비-2xx는 api.js와 같은 모양의 Error(detail·detailI18n — tErr가 사람 말로 번역 + code·status, 원문 tech·techI18n — '▸ 자세히')로
// 던진다.
```

download.js — `fetchFile`:

바꾸기 전:
```js
    err.code = body && typeof body.code === "string" ? body.code : "";
```
바꾼 뒤:
```js
    err.code = body && typeof body.code === "string" ? body.code : "";
    err.tech = body && typeof body.tech === "string" ? body.tech : "";     // '▸ 자세히'에 둘 원문(예: 미리 듣기 합성 실패 "HTTP 500")
    err.techI18n = body && body.tech_i18n && typeof body.tech_i18n.tpl === "string" ? body.tech_i18n : null;
```


preview.js — 머리 주석:

바꾸기 전:
```js
//     상태 줄과 알림에 보인다. 파일은 사용자 폴더·내장 목소리 폴더·지금 쓰는 참조 음성 폴더 안의 .wav만 된다는 안내를 둔다
```
바꾼 뒤:
```js
//     상태 줄과 알림에 보이고, 원문(받은 경로·합성 실패 사유 "HTTP 500" 등 — tech)은 상태 줄 아래 '▸ 자세히'에 둔다(계획 7). 파일은 사용자 폴더·내장 목소리 폴더·지금 쓰는 참조 음성 폴더 안의 .wav만 된다는 안내를 둔다
```

preview.js — import 줄:

바꾸기 전:
```js
import { setBusy } from "../../busy.js";
```
바꾼 뒤:
```js
import { setBusy } from "../../busy.js";
import { fillMore, moreHtml } from "../../details.js";
```

preview.js — import 줄:

바꾸기 전:
```js
import { t, tErr } from "../../i18n.js";
```
바꾼 뒤:
```js
import { t, tErr, tMsg } from "../../i18n.js";
```

preview.js — `listenHtml`:

바꾸기 전:
```js
      <div class="row"><span id="tf-preview-status" class="muted" role="status"></span></div>
```
바꾼 뒤:
```js
      <div class="row"><span id="tf-preview-status" class="muted" role="status"></span></div>
      ${moreHtml("tf-preview-more")}
```

preview.js — `playPreview`:

바꾸기 전:
```js
    setStatus(t("{0} 목소리를 만드는 중… 처음에는 몇 초 걸릴 수 있습니다", playingLabel), "muted");
```
바꾼 뒤:
```js
    setStatus(t("{0} 목소리를 만드는 중… 처음에는 몇 초 걸릴 수 있습니다", playingLabel), "muted");
    fillMore("tf-preview-more", []);       // 앞 실패의 원문을 거둔다
```

preview.js — `playPreview`:

바꾸기 전:
```js
      setStatus(tErr(err), css);
```
바꾼 뒤:
```js
      setStatus(tErr(err), css);
      fillMore("tf-preview-more", [tMsg({ tech: err.tech, tech_i18n: err.techI18n }, "tech")]);   // 원문은 '▸ 자세히'에만
```


- [ ] **Step 8: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_7_task5.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "'{0}' 목소리 파일: {1}",
    "ctx": "",
    "en": "'{0}' voice file: {1}"
  },
  {
    "ko": "캐릭터 목소리 설정을 읽지 못했습니다 — 목소리·듣기 탭에서 목소리 파일을 다시 고른 뒤 [설정 적용]을 누르세요",
    "ctx": "",
    "en": "Couldn't read the character voice settings - choose the voice files again on the Voice & listening tab, then press [Apply settings]"
  },
  {
    "ko": "알 수 없는 감정입니다",
    "ctx": "",
    "en": "Unknown emotion"
  },
  {
    "ko": "저장 형식이 잘못됐습니다 — 이 줄을 기본으로 되돌린 뒤 다시 고르세요",
    "ctx": "",
    "en": "The saved format is wrong - reset this row to the default, then choose again"
  },
  {
    "ko": "고를 수 없는 언어입니다 — 한국어·일본어·영어·중국어 중에서 고르세요",
    "ctx": "",
    "en": "This language can't be used - choose Korean, Japanese, English or Chinese"
  },
  {
    "ko": "파일을 고르지 않았습니다 — 파일을 고르거나 이 줄을 기본으로 되돌리세요",
    "ctx": "",
    "en": "No file is chosen - choose a file or reset this row to the default"
  },
  {
    "ko": "파일을 찾지 못했습니다({0}) — 옮기거나 지웠다면 다시 고르세요",
    "ctx": "",
    "en": "Couldn't find the file ({0}) - if you moved or deleted it, choose it again"
  },
  {
    "ko": "wav 파일이 아닙니다({0}) — wav 파일을 고르세요",
    "ctx": "",
    "en": "Not a wav file ({0}) - choose a wav file"
  },
  {
    "ko": "파일을 읽지 못했습니다({0}) — 녹음 프로그램에서 wav로 다시 저장한 파일을 고르세요",
    "ctx": "",
    "en": "Couldn't read the file ({0}) - save it again as wav in a recording program and choose that file"
  },
  {
    "ko": "길이가 {0}초입니다 — {1}~{2}초 길이일 때 목소리가 가장 자연스럽습니다",
    "ctx": "",
    "en": "It is {0} seconds long - the voice sounds most natural with a {1}-{2} second file"
  },
  {
    "ko": "'그 파일에서 하는 말'이 비어 있습니다 — 그 파일에서 하는 말을 그대로 적으면 억양이 더 자연스럽습니다",
    "ctx": "",
    "en": "'What is said in the file' is empty - writing exactly what the file says makes the intonation more natural"
  },
  {
    "ko": "{0} (이 감정은 기본 목소리로 둡니다)",
    "ctx": "",
    "en": "{0} (this emotion keeps the built-in voice)"
  },
  {
    "ko": "목소리 파일",
    "ctx": "",
    "en": "Voice file"
  },
  {
    "ko": "목소리 파일의 언어",
    "ctx": "",
    "en": "Language of the voice file"
  },
  {
    "ko": "'{0}' 칸에는 글을 넣어야 합니다",
    "ctx": "",
    "en": "The '{0}' field needs text"
  },
  {
    "ko": "'{0}'은(는) {1}자까지 쓸 수 있습니다",
    "ctx": "",
    "en": "'{0}' can be up to {1} characters"
  },
  {
    "ko": "알 수 없는 감정입니다 — 페이지를 새로 읽은 뒤 다시 누르세요",
    "ctx": "",
    "en": "Unknown emotion - reload the page, then try again"
  },
  {
    "ko": "읽을 언어를 알아보지 못했습니다 — '읽을 언어'를 다시 고르세요",
    "ctx": "",
    "en": "Couldn't recognize the voice language - choose 'Voice language' again"
  },
  {
    "ko": "서버의 data 폴더에 있는 파일은 쓸 수 없습니다 — 다른 폴더의 파일을 고르세요",
    "ctx": "",
    "en": "Files in the server's data folder can't be used - choose a file in another folder"
  },
  {
    "ko": "이 폴더의 파일은 미리 들을 수 없습니다 — 사용자 폴더(예: 문서) 안으로 옮긴 뒤 고르세요",
    "ctx": "",
    "en": "Files in this folder can't be previewed - move the file into your user folder (such as Documents), then choose it"
  },
  {
    "ko": "이런 형식의 경로는 쓸 수 없습니다 — 이 컴퓨터에 있는 파일을 다시 고르세요",
    "ctx": "",
    "en": "This kind of path can't be used - choose a file on this computer again"
  },
  {
    "ko": "네트워크에 있는 파일은 미리 들을 수 없습니다 — 이 컴퓨터에 있는 파일을 고르세요",
    "ctx": "",
    "en": "Files on the network can't be previewed - choose a file on this computer"
  },
  {
    "ko": "파일 위치를 알아보지 못했습니다 — 파일을 다시 고르세요",
    "ctx": "",
    "en": "Couldn't recognize where the file is - choose the file again"
  },
  {
    "ko": "wav 파일만 미리 들을 수 있습니다({0}) — wav 파일을 고르세요",
    "ctx": "",
    "en": "Only wav files can be previewed ({0}) - choose a wav file"
  },
  {
    "ko": "파일이 너무 큽니다({0}) — {1}MB보다 작은 파일을 고르세요",
    "ctx": "",
    "en": "The file is too large ({0}) - choose a file smaller than {1} MB"
  },
  {
    "ko": "목소리를 만들지 못했습니다 — 잠시 뒤 다시 누르고, 계속되면 다른 목소리 파일로 들어 보세요",
    "ctx": "",
    "en": "Couldn't make the voice - try again in a moment, and if it keeps happening, try another voice file"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 `web: +26 −22`(옛 목소리 파일·미리 듣기 문구를 지운다 — 옛 규칙 문장 몇은 이제 `tech`라 그대로 남는다, '▸ 자세히'도 번역된다, 1666 → 1670개).

- [ ] **Step 9: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_config_service.py tests/manager/test_manager_app.py tests/manager/test_routes_profiles.py tests/manager/test_tts_preview.py tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `494 passed, 1 skipped`(웹 계약 189·문구 게이트 12 포함)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검: Node 문법 검사 — `tabs/ttsfilter/ref_audio.js`·`tabs/ttsfilter.js`·`download.js`·`tabs/ttsfilter/preview.js`.

- [ ] **Step 10: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/config_service.py OpenMascotAI_Server/Core/manager/profile_service.py OpenMascotAI_Server/Core/manager/tts_preview.py OpenMascotAI_Server/Core/manager/routes/tts.py OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/ref_audio.js OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter.js OpenMascotAI_Server/Ui/web/js/download.js OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/preview.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_config_service.py OpenMascotAI_Server/tests/manager/test_manager_app.py OpenMascotAI_Server/tests/manager/test_routes_profiles.py OpenMascotAI_Server/tests/manager/test_tts_preview.py OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(server,web): 목소리 파일·미리 듣기 문구를 쉬운 말로 — 목소리 파일 사유는 '{감정 이름}' 목소리 파일: 사유 꼴(할 일까지, 파일 이름만 — 감정 키는 args[2]로만, 웹은 원문 파싱 없이 그 줄에), 미리 듣기 거절·합성 실패의 원문(받은 경로·옛 규칙 문장·'HTTP 500')은 tech로 '▸ 자세히'에, 프로필 불러오기 경고는 '(이 감정은 기본 목소리로 둡니다)'

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 6: 웹 — 저장하지 않은 입력(`js/unsaved.js`): 탭 점, 그 탭을 떠나기 전에 묻는 창

스펙 §5-2 "기억 메모·기억 수정·대화 이름은 저장 안 하고 떠나도 말이 없음 → 저장하지 않은 입력이 있으면 탭에 점, 다른 탭으로 가거나 닫을 때 묻는 창"의 앞 절반(닫기·새로 읽기는 Task 7). 설정 칸은 `dirty.js`가 보고 [설정 적용]이 저장하지만, 이 입력은 그 자리의 [저장]이 저장한다 — [설정 적용]은 건드리지 않는다.

- 새 모듈 `js/unsaved.js` — 등록부. 탭 모듈이 init에서 `register(tab, check)`로 "지금 저장하지 않은 입력의 이름(번역된 글) 목록"을 돌려주는 순수 함수를 건다. `items(tab?)`·`any()`·`names(tab?)`(", "로 이은 한 줄 — 창 글에), `onChange(fn)`(저장하지 않은 입력이 있는 탭 목록이 달라질 때만), `recheck()`, `install()`(main.js boot에서 한 번 — `#content`의 trusted input/change와 1초 폴링, 창이 가려진 동안 쉼 — dirty.js와 같은 꼴), `release()`(떠나기로 한 뒤 — Task 7). 판정이 예외를 내면 그 판정은 없다고 본다(콘솔에만 — 판정 실패로 탭을 옮기지 못하는 일이 없게). 탭 모듈을 import하지 않는다.
- 등록하는 것 셋: 기억 탭 — '직접 남기는 기억' 글 상자가 마지막으로 읽거나 저장한 글(`noteLoaded`)과 다르면 "기억 탭의 '직접 남기는 기억'에 쓰던 글", 기억 목록의 고치는 줄이 원래 기억과 내용·분류가 다르면 "기억 탭에서 고치던 기억"(열어만 두고 그대로면 아니다). 캐릭터 탭 — '프로필 이름' 칸에 글이 있으면 "캐릭터 탭에 적던 프로필 이름"(저장하면 칸을 비운다). 저장·다시 읽기·고치는 줄을 열고 닫은 뒤에는 `unsaved.recheck()`로 점을 바로 맞춘다(폴링을 기다리지 않게). 대화 이름 바꾸기는 6단계에서 패널 안 입력 창이 되어 창이 열린 동안 탭을 옮길 수 없고 창을 닫으면 그 글을 버리는 것이 창의 뜻이라 세지 않는다(이 계획에서 정한 것).
- 탭 점: 저장하지 않은 입력이 있는 탭 버튼에 `.unsaved` — 적용하지 않은 설정 변경의 `.dirty`와 같은 점(둘 다여도 점 하나), 풍선이 어느 쪽인지 말한다("저장하지 않은 입력이 있습니다"·"적용하지 않은 변경이 있습니다"·"적용하지 않은 변경과 저장하지 않은 입력이 있습니다"). [설정 적용] 풍선의 "바뀐 탭"은 설정 변경이 있는 탭만(입력은 [설정 적용]이 저장하지 않는다). `renderDirtyTabs`가 받은 목록과 `unsaved.onChange`의 목록을 `renderTabMarks` 하나가 그린다.
- 떠나기 창: 사이드바 탭 버튼으로 다른 탭을 누르면 지금 탭에 저장하지 않은 입력이 있을 때 먼저 묻는다(`leaveTabTo` → `leaveTabDialog`): 제목 "저장하지 않은 입력을 두고 다른 탭으로 갈까요?", 본문 "저장하지 않은 것: {이름}"·"탭을 옮겨도 쓰던 내용은 그 탭에 그대로 남습니다 — 페이지를 새로 읽거나 프로그램을 닫으면 사라집니다.", 버튼 [이 탭에 머물기]·[다른 탭으로 가기](파랑 — 옮겨도 잃는 것이 없다). 떠날 때마다 묻는다(그 탭의 입력을 잊지 않게 알리는 창). 프로그램이 옮기는 길(홈의 바로 가기·새로 읽은 뒤 복귀·적용을 막은 칸으로 옮기기·'고급 설정 보기'를 끌 때 첫 탭으로)은 `showTab`을 바로 불러 묻지 않는다. 창을 여는 곳 표 main.js 7 → 8(합계 36).

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/unsaved.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/memory.js` (머리 주석·import, `init`의 등록, 새 `unsavedInputs`, `loadNote`·`renderGrid`의 recheck)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js` (머리 주석·import, `init`의 등록, `saveProfile`의 recheck)
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (머리 주석·import, 탭 버튼 처리 → 새 `leaveTabTo`·`leaveTabDialog`, `renderDirtyTabs` → `renderTabMarks`, boot의 `unsaved.install()`)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (탭 점 규칙에 `.nav-btn.unsaved::after`)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

창을 여는 곳 표(main.js 7 → 8, 합계 35 → 36)와 그 위 주석을 고치고, 끝에 Task 6 계약을 덧붙인다:

test_web_ui_static.py — `DIALOG_SITES`(표와 위 주석):

바꾸기 전:
```python
# 계획 7: 처리 방식 창은 [설정 적용]으로 옮겼고(수는 그대로), [설정 적용]을 막은 숨은 고급 칸의 창(main.js hiddenFieldDialog)을 더했다(그 실측은
# 계획 7 문서 docs/superpowers/plans/2026-10-16-control-panel-7-save-model.md의 실측 점검표)
DIALOG_SITES = {"main.js": 7, "tabs/monitoring.js": 1, "tabs/llm/provider_mode.js": 2, "tabs/llm/api_view.js": 1, "tabs/llm/model_select.js": 1,
```
바꾼 뒤:
```python
# 계획 7: 처리 방식 창은 [설정 적용]으로 옮겼고(수는 그대로), [설정 적용]을 막은 숨은 고급 칸의 창(main.js hiddenFieldDialog)과 저장하지 않은
# 입력을 두고 탭을 떠날 때의 창(leaveTabDialog)을 더했다(그 실측은 계획 7 문서 docs/superpowers/plans/2026-10-16-control-panel-7-save-model.md의
# 실측 점검표)
DIALOG_SITES = {"main.js": 8, "tabs/monitoring.js": 1, "tabs/llm/provider_mode.js": 2, "tabs/llm/api_view.js": 1, "tabs/llm/model_select.js": 1,
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_unsaved_input_marks_its_tab_and_asks_before_leaving():
    """계획 7 Task 6 — 스펙 2026-10-13 control-panel-ui §5-2·공통 설계 §6-1: 설정이 아닌 데이터 편집(기억 탭 '직접 남기는 기억'에 쓰던 글·고치던
    기억, 캐릭터 탭에 적던 프로필 이름)을 저장하지 않았으면 그 탭 버튼에 점, 사이드바 탭 버튼으로 그 탭을 떠나기 전에 묻는 창(빨강 아님 —
    쓰던 글은 탭을 옮겨도 그 탭에 남는다). 판정은 탭이 등록한 순수 함수(js/unsaved.js — 입력 이벤트·1초 폴링으로 다시 본다), 프로그램이
    옮기는 길(바로 가기·새로 읽은 뒤 복귀·막힌 칸)은 묻지 않는다."""
    un = _read("unsaved.js")
    for needle in ("export function register(tab, check)", "export function items(tab = null)", "export function any()",
                   "export function names(tab = null)", "export function onChange(fn)", "export function recheck()",
                   "export function install()", "export function release()", "if (released) return [];",
                   "if (e.isTrusted) recheck();", "if (!document.hidden) recheck();"):
        assert needle in un, f"unsaved.js: {needle} 누락"
    assert not re.search(r'from "\./tabs/', un), "탭 모듈을 import하지 않는다(탭이 이 모듈을 import해 등록한다)"
    mem = _read("tabs/memory.js")
    assert 'import * as unsaved from "../unsaved.js";' in mem and 'unsaved.register("memory", unsavedInputs);' in mem
    check = _fn_body(mem, "function unsavedInputs(")
    for needle in ("note.value !== noteLoaded", 't("기억 탭의 \'직접 남기는 기억\'에 쓰던 글")', "input.value !== fact.content",
                   't("기억 탭에서 고치던 기억")'):
        assert needle in check, f"unsavedInputs: {needle} 누락"
    assert "unsaved.recheck();" in _fn_body(mem, "function renderGrid(") and "unsaved.recheck();" in _fn_body(mem, "async function loadNote(")
    pf = _read("tabs/character/profiles.js")
    assert 'unsaved.register("character", () => {' in _fn_body(pf, "export function init(")
    assert 't("캐릭터 탭에 적던 프로필 이름")' in pf
    save = _fn_body(pf, "async function saveProfile(")
    assert save.index('input.value = "";') < save.index("unsaved.recheck();")
    main = _read("main.js")
    assert 'import * as unsaved from "./unsaved.js";' in main
    assert 'btn.addEventListener("click", () => leaveTabTo(btn.dataset.tab));' in main
    leave = _fn_body(main, "async function leaveTabTo(")
    order = ["const from = activeTab();", "unsaved.names(from)", "await confirmDialog(leaveTabDialog(inputs))", "// 창이 열린 동안",
             "showTab(name);"]
    assert [leave.index(x) for x in order] == sorted(leave.index(x) for x in order)
    ask = _fn_body(main, "function leaveTabDialog(")
    for needle in ('title: t("저장하지 않은 입력을 두고 다른 탭으로 갈까요?")', 't("저장하지 않은 것: {0}", inputs)',
                   'confirm: t("다른 탭으로 가기")', 'cancel: t("이 탭에 머물기")'):
        assert needle in ask, f"leaveTabDialog: {needle} 누락"
    assert "danger" not in ask
    marks = _fn_body(main, "function renderTabMarks(")
    for needle in ('btn.classList.toggle("dirty", on);', 'btn.classList.toggle("unsaved", typed);',
                   't("적용하지 않은 변경과 저장하지 않은 입력이 있습니다")', 't("저장하지 않은 입력이 있습니다")',
                   "if (on) labels.push(btn.textContent.trim());"):
        assert needle in marks, f"renderTabMarks: {needle} 누락"
    assert "unsaved.onChange((tabs) => {" in main
    boot = main[main.index("async function boot()"):]
    assert boot.index("mod.init(state)") < boot.index("unsaved.install();"), "탭이 init에서 등록한 뒤에 켠다"
    css = _read_css("style.css")
    assert ".nav-btn.dirty::after,\n.nav-btn.unsaved::after {" in css
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: FAIL — `3 failed, 187 passed` — `test_every_dialog_site_is_counted_and_every_builder_used`("표 36곳 → 지금 35곳" — main.js는 아직 7곳), `test_every_dialog_rechecks_what_could_change_while_it_was_open`(표를 따른다), 새 `test_unsaved_input_marks_its_tab_and_asks_before_leaving`(`unsaved.js`가 없다 — 파일을 읽다 실패).

- [ ] **Step 3: 새 `js/unsaved.js`**

`OpenMascotAI_Server/Ui/web/js/unsaved.js` (Write 도구 — 새 파일):

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/unsaved.js
// 저장하지 않은 입력(설정이 아닌 데이터 편집 — 스펙 2026-10-13 control-panel-ui §5-2, 공통 설계 2026-10-13 user-centered-ui §6-1). 설정 칸은
// dirty.js가 보고 [설정 적용]이 저장하지만, 이 입력은 그 자리의 [저장]이 저장한다 — 기억 탭 '직접 남기는 기억'에 쓰던 글, 기억 목록에서 고치던
// 기억, 캐릭터 탭에 적던 프로필 이름. 탭 모듈이 "지금 저장하지 않은 입력이 무엇인지" 알려 주는 함수를 등록해 두고(register), 이 모듈이 그
// 이름 목록을 모은다.
//   · 쓰는 곳: main.js — 사이드바 탭 점(onChange), 다른 탭으로 갈 때 묻는 창(names(tab)).
//   · 판정은 등록한 함수(순수 읽기 — 화면의 지금 값과 마지막으로 읽거나 저장한 값을 비교)가 하고, 이 모듈은 #content의 입력 이벤트와 1초
//     폴링(dirty.js와 같은 꼴 — [저장]·다시 읽기·[취소]가 글을 바꾸는 경우를 잡는다, 창이 가려져 있으면 쉰다)으로 바뀐 탭 목록을 알린다.
//   · 페이지를 떠나기로 한 뒤에는 release()로 비운다 — 그 뒤로는 저장하지 않은 입력이 없다고 본다.
//   · 탭 모듈을 import하지 않는다(탭이 이 모듈을 import해 등록한다) — dirty.js처럼 어디서든 import할 수 있다.
// EN: Unsaved input that is not a setting (the memory note, a memory being edited, a profile name being typed) — each tab registers
//     a pure check returning the names of its unsaved input; main.js puts a dot on those tabs and asks before leaving such a tab.
//     Rechecks on trusted input/change plus a 1 s poll (paused while the page is hidden). Imports no tab module.
// ──────────────────────────────────────────────────────────────────────────────
// 폴링 주기(ms) — dirty.js와 같다([저장]·다시 읽기처럼 프로그램이 글을 바꾸는 경우를 잡는 안전망)
const POLL_MS = 1000;

const sources = [];        // [{tab, check}] — check() → 그 탭에서 저장하지 않은 입력의 이름(번역된 글) 목록
let tabList = [];          // 지금 저장하지 않은 입력이 있는 탭(정렬) — 바뀔 때만 알린다
let released = false;      // 페이지를 떠나기로 했다(release) — 그 뒤로는 아무것도 없다고 본다
let installed = false;
const listeners = new Set();

/** 탭 하나의 판정을 등록한다 — tab은 사이드바 탭 이름(data-tab), check()는 그 탭에서 저장하지 않은 입력의 이름 목록(번역된 글, 없으면 []).
 *  순수 읽기여야 한다(1초마다 부른다). 탭 모듈이 init에서 한 번 부른다. */
export function register(tab, check) {
  sources.push({ tab, check });
}

/** 지금 저장하지 않은 입력 [{tab, name}] — tab을 주면 그 탭 것만. 판정이 예외를 내면 그 판정은 없다고 본다(콘솔에만 남긴다 — 판정 실패로
 *  탭을 옮기지 못하는 일이 없게). */
export function items(tab = null) {
  if (released) return [];
  const out = [];
  for (const s of sources) {
    if (tab && s.tab !== tab) continue;
    let names = [];
    try { names = s.check() || []; } catch (err) { console.warn("unsaved: 판정 실패", err); }
    for (const name of names) if (name) out.push({ tab: s.tab, name });
  }
  return out;
}

/** 저장하지 않은 입력이 하나라도 있는가. */
export function any() {
  return items().length > 0;
}

/** 저장하지 않은 입력의 이름을 한 줄로("…, …") — 창 글에 넣는다. tab을 주면 그 탭 것만. 없으면 "". */
export function names(tab = null) {
  return items(tab).map((i) => i.name).join(", ");
}

/** 바뀐 탭 목록 구독 — 목록이 달라질 때만 fn(탭 이름 배열). main.js가 사이드바 탭 점을 건다. 해제 API는 없다. */
export function onChange(fn) {
  listeners.add(fn);
}

/** 지금 판정으로 탭 목록을 다시 세고, 달라졌으면 알린다. 입력 이벤트·폴링, 탭의 [저장]·다시 그리기 뒤에 부른다. */
export function recheck() {
  const tabs = [...new Set(items().map((i) => i.tab))].sort();
  if (tabs.join("\n") === tabList.join("\n")) return;
  tabList = tabs;
  listeners.forEach((fn) => fn(tabs.slice()));
}

/** main.js boot에서 한 번(탭 init 뒤) — #content의 trusted input/change와 1초 폴링(가려진 동안은 쉼)으로 판정을 다시 본다. 재호출은 무시. */
export function install() {
  if (installed) return;
  installed = true;
  const content = document.getElementById("content");
  if (content) {
    for (const type of ["input", "change"]) content.addEventListener(type, (e) => { if (e.isTrusted) recheck(); });
  }
  setInterval(() => { if (!document.hidden) recheck(); }, POLL_MS);
  document.addEventListener("visibilitychange", () => { if (!document.hidden) recheck(); });
  recheck();
}

/** 페이지를 떠나기로 했다 — 그 뒤로는 저장하지 않은 입력이 없다고 본다(점도 거둔다). */
export function release() {
  released = true;
  recheck();
}
```


- [ ] **Step 4: `tabs/memory.js` — 메모·고치던 기억 등록**

memory.js — 머리 주석:

바꾸기 전:
```js
//   · 메모는 저장 안 한 변경(noteLoaded와 다름)이 있으면 서버 값으로 덮어쓰지 않는다
```
바꾼 뒤:
```js
//   · 메모는 저장 안 한 변경(noteLoaded와 다름)이 있으면 서버 값으로 덮어쓰지 않는다
//   · 저장하지 않은 입력(js/unsaved.js — 사이드바 탭 점·다른 탭으로 갈 때 묻는 창, 스펙 2026-10-13 control-panel-ui §5-2): 메모 글 상자가
//     마지막으로 읽거나 저장한 글과 다르면, 고치는 줄의 내용·분류가 원래 기억과 다르면(열어만 두고 그대로면 아니다). 탭을 옮겨도 둘 다 그대로
//     남는다(위 두 규칙)
```

memory.js — import 줄:

바꾸기 전:
```js
import { rememberFocus, restoreFocus } from "../row_focus.js";
```
바꾼 뒤:
```js
import { rememberFocus, restoreFocus } from "../row_focus.js";
import * as unsaved from "../unsaved.js";
```

memory.js — `init`:

바꾸기 전:
```js
  document.getElementById("mem-note-save").addEventListener("click", onSaveNote);
```
바꾼 뒤:
```js
  document.getElementById("mem-note-save").addEventListener("click", onSaveNote);
  unsaved.register("memory", unsavedInputs);     // 저장하지 않은 입력 — 탭 점·떠날 때 묻기(js/unsaved.js)
```

memory.js — `unsavedInputs`:

바꾸기 전:
```js
  refresh();
```
바꾼 뒤:
```js
  refresh();
}

/** 이 탭에서 저장하지 않은 입력의 이름 목록(js/unsaved.js가 1초마다 부른다 — 순수 읽기): '직접 남기는 기억' 글 상자가 마지막으로 읽거나 저장한
 *  글과 다르면, 고치는 줄의 내용·분류가 원래 기억과 다르면(열어만 두고 그대로면 넣지 않는다). */
function unsavedInputs() {
  const out = [];
  const note = document.getElementById("mem-note");
  if (note && note.value !== noteLoaded) out.push(t("기억 탭의 '직접 남기는 기억'에 쓰던 글"));
  const row = editingId === null ? null : document.querySelector("#mem-grid tr[data-editing]");
  const fact = row && facts.find((f) => f.id === editingId);
  const input = row && row.querySelector('input[type="text"]');
  const sel = row && row.querySelector("select");
  if (fact && input && sel && (input.value !== fact.content || sel.value !== (LABEL[fact.category] ? fact.category : "other"))) {
    out.push(t("기억 탭에서 고치던 기억"));
  }
  return out;
```

memory.js — `loadNote`:

바꾸기 전:
```js
    updateNoteCount();
  } catch (err) {
```
바꾼 뒤:
```js
    updateNoteCount();
    unsaved.recheck();         // 저장·다시 읽은 글이 기준이 됐다 — 탭 점을 바로 맞춘다(폴링을 기다리지 않게)
  } catch (err) {
```

memory.js — `renderGrid`:

바꾸기 전:
```js
  else restoreFocus(grid, mark, document.getElementById("mem-list-title"));
```
바꾼 뒤:
```js
  else restoreFocus(grid, mark, document.getElementById("mem-list-title"));
  unsaved.recheck();           // 고치는 줄을 열거나 닫았다(저장·취소·사라짐) — 탭 점을 바로 맞춘다
```


- [ ] **Step 5: `tabs/character/profiles.js` — 적던 프로필 이름 등록**

profiles.js — 머리 주석:

바꾸기 전:
```js
//     main.js의 다시 시작 창과 같은 공용 줄(restart_cost.js — 상태 프레임의 저장된 처리 방식으로).
```
바꾼 뒤:
```js
//     main.js의 다시 시작 창과 같은 공용 줄(restart_cost.js — 상태 프레임의 저장된 처리 방식으로).
//   · 이름 칸에 적고 [프로필로 저장]하지 않은 이름은 저장하지 않은 입력이다(js/unsaved.js — 캐릭터 탭 점·다른 탭으로 갈 때 묻는 창, 스펙
//     2026-10-13 control-panel-ui §5-2). 저장하면 칸을 비운다.
```

profiles.js — import 줄:

바꾸기 전:
```js
import { rememberFocus, restoreFocus } from "../../row_focus.js";
```
바꾼 뒤:
```js
import { rememberFocus, restoreFocus } from "../../row_focus.js";
import * as unsaved from "../../unsaved.js";
```

profiles.js — `init`:

바꾸기 전:
```js
    if (e.key === "Enter" && !e.isComposing) { e.preventDefault(); withBusy(save, saveProfile); }
```
바꾼 뒤:
```js
    if (e.key === "Enter" && !e.isComposing) { e.preventDefault(); withBusy(save, saveProfile); }
  });
  // 적고 저장하지 않은 프로필 이름 — 탭 점·떠날 때 묻기(js/unsaved.js, 순수 읽기)
  unsaved.register("character", () => {
    const input = document.getElementById("ch-profile-name");
    return input && input.value.trim() ? [t("캐릭터 탭에 적던 프로필 이름")] : [];
```

profiles.js — `saveProfile`:

바꾸기 전:
```js
  input.value = "";
```
바꾼 뒤:
```js
  input.value = "";
  unsaved.recheck();           // 저장했다 — 적던 이름이 없어졌으니 탭 점을 바로 거둔다
```


- [ ] **Step 6: `main.js` — 탭 점과 떠나기 창**

main.js — 머리 주석:

바꾸기 전:
```js
// import하지 않는다(의존은 한 방향).
```
바꾼 뒤:
```js
// import하지 않는다(의존은 한 방향).
// 저장하지 않은 입력(js/unsaved.js — 설정이 아닌 데이터 편집: 기억 메모·고치던 기억·적던 프로필 이름, 스펙 §5-2)도 그 탭 버튼에 점을 달고,
// 사이드바 탭 버튼으로 그 탭을 떠나기 전에 창으로 묻는다(쓰던 글은 탭을 옮겨도 그 탭에 남는다 — 잊지 않게 알리는 창).
```

main.js — import 줄:

바꾸기 전:
```js
import * as dirty from "./dirty.js";
```
바꾼 뒤:
```js
import * as dirty from "./dirty.js";
import * as unsaved from "./unsaved.js";
```

main.js — 탭 버튼 처리 → 새 `leaveTabTo`·`leaveTabDialog`:

바꾸기 전:
```js
document.querySelectorAll(".nav-btn").forEach((btn) => {
  btn.addEventListener("click", () => showTab(btn.dataset.tab));
});
```
바꾼 뒤:
```js
// 사이드바 탭 버튼 — 지금 탭에 저장하지 않은 입력(js/unsaved.js)이 있으면 다른 탭으로 가기 전에 묻는다(스펙 2026-10-13 control-panel-ui §5-2).
// 프로그램이 옮기는 길(바로 가기·새로 읽은 뒤 복귀·적용을 막은 칸으로)은 묻지 않는다 — 쓰던 글은 탭을 옮겨도 그 탭에 남는다.
document.querySelectorAll(".nav-btn").forEach((btn) => {
  btn.addEventListener("click", () => leaveTabTo(btn.dataset.tab));
});

/** 사이드바 탭 버튼으로 name 탭으로 간다 — 지금 탭에 저장하지 않은 입력이 있으면 창으로 묻고([이 탭에 머물기]면 가지 않는다) 연다. */
async function leaveTabTo(name) {
  const from = activeTab();
  const inputs = from === name ? "" : unsaved.names(from);
  if (inputs) {
    if (!(await confirmDialog(leaveTabDialog(inputs)))) return;
    // 창이 열린 동안 바뀌는 것 없음 — 탭 버튼·칸은 창이 막고(바탕 inert), 쓰던 글은 탭을 옮겨도 그 탭에 남는다
  }
  showTab(name);
}

/** 저장하지 않은 입력을 두고 다른 탭으로 갈 때의 창 — 무엇을 저장하지 않았는지(이름), 탭을 옮겨도 남지만 새로 읽거나 닫으면 사라진다는 것.
 *  다른 탭으로 가도 잃는 것이 없어 빨강이 아니다. */
function leaveTabDialog(inputs) {
  return {
    title: t("저장하지 않은 입력을 두고 다른 탭으로 갈까요?"),
    items: [t("저장하지 않은 것: {0}", inputs),
            t("탭을 옮겨도 쓰던 내용은 그 탭에 그대로 남습니다 — 페이지를 새로 읽거나 프로그램을 닫으면 사라집니다.")],
    confirm: t("다른 탭으로 가기"),
    cancel: t("이 탭에 머물기"),
  };
}
```

main.js — `renderDirtyTabs` → 새 `renderTabMarks`:

바꾸기 전:
```js
/** 바뀐 탭 버튼에 점(•)을 달고 설정 적용 버튼 툴팁에 쓸 탭 이름을 모은다(보고서 U18). names = dirty.onTabsChange 목록. */
function renderDirtyTabs(names) {
  const changed = new Set(names.map(navOf));     // 모듈 이름 → 사이드바 탭(음성 인식이 바뀌면 목소리 탭에 점)
  const labels = [];
  document.querySelectorAll(".nav-btn").forEach((btn) => {
    const on = changed.has(btn.dataset.tab);
    btn.classList.toggle("dirty", on);
    if (on) {
      btn.title = t("적용하지 않은 변경이 있습니다");
      labels.push(btn.textContent.trim());
    } else {
      btn.removeAttribute("title");
    }
```
바꾼 뒤:
```js
let dirtyNavTabs = new Set();      // 적용하지 않은 설정 변경이 있는 사이드바 탭(dirty.onTabsChange — 모듈 이름을 navOf로)
let unsavedNavTabs = new Set();    // 저장하지 않은 입력이 있는 사이드바 탭(unsaved.onChange)

/** 설정 변경이 있는 탭 목록을 받는다(보고서 U18) — names = dirty.onTabsChange 목록(모듈 이름). */
function renderDirtyTabs(names) {
  dirtyNavTabs = new Set(names.map(navOf));     // 모듈 이름 → 사이드바 탭(음성 인식이 바뀌면 목소리 탭에 점)
  renderTabMarks();
}

/** 탭 버튼에 점(•)을 단다 — 적용하지 않은 설정 변경(.dirty)·저장하지 않은 입력(.unsaved, 스펙 2026-10-13 control-panel-ui §5-2)이 있는 탭. 풍선은
 *  어느 쪽인지 말하고, 설정 적용 버튼 풍선에 쓸 탭 이름은 설정 변경이 있는 탭만 모은다([설정 적용]은 입력을 저장하지 않는다). */
function renderTabMarks() {
  const labels = [];
  document.querySelectorAll(".nav-btn").forEach((btn) => {
    const on = dirtyNavTabs.has(btn.dataset.tab);
    const typed = unsavedNavTabs.has(btn.dataset.tab);
    btn.classList.toggle("dirty", on);
    btn.classList.toggle("unsaved", typed);
    if (on) labels.push(btn.textContent.trim());
    if (on && typed) btn.title = t("적용하지 않은 변경과 저장하지 않은 입력이 있습니다");
    else if (on) btn.title = t("적용하지 않은 변경이 있습니다");
    else if (typed) btn.title = t("저장하지 않은 입력이 있습니다");
    else btn.removeAttribute("title");
```

main.js — `unsaved.onChange` 구독:

바꾸기 전:
```js
dirty.onTabsChange(renderDirtyTabs);
```
바꾼 뒤:
```js
dirty.onTabsChange(renderDirtyTabs);
unsaved.onChange((tabs) => {
  unsavedNavTabs = new Set(tabs);
  renderTabMarks();
});
```

main.js — boot — `unsaved.install()`:

바꾸기 전:
```js
  dirty.trackTabs(collectByTab);
```
바꾼 뒤:
```js
  dirty.trackTabs(collectByTab);
  unsaved.install();           // 저장하지 않은 입력(탭이 init에서 등록했다) — 탭 점·떠날 때 묻기
```


- [ ] **Step 7: `style.css` — 같은 점**

style.css — 탭 점(`.nav-btn.dirty::after`):

바꾸기 전:
```css
/* 적용하지 않은 변경이 있는 탭(main.js renderDirtyTabs, 보고서 U18) — 이름 뒤 점 하나 */
.nav-btn.dirty::after {
```
바꾼 뒤:
```css
/* 적용하지 않은 변경(.dirty)이나 저장하지 않은 입력(.unsaved — js/unsaved.js, 계획 7)이 있는 탭(main.js renderTabMarks, 보고서 U18) — 이름 뒤
   점 하나(둘 다여도 하나 — 무엇인지는 풍선) */
.nav-btn.dirty::after,
.nav-btn.unsaved::after {
```


- [ ] **Step 8: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_7_task6.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "기억 탭의 '직접 남기는 기억'에 쓰던 글",
    "ctx": "",
    "en": "the text you were writing in 'Notes to remember' on the Memory tab"
  },
  {
    "ko": "기억 탭에서 고치던 기억",
    "ctx": "",
    "en": "the memory you were editing on the Memory tab"
  },
  {
    "ko": "캐릭터 탭에 적던 프로필 이름",
    "ctx": "",
    "en": "the profile name you were typing on the Character tab"
  },
  {
    "ko": "적용하지 않은 변경과 저장하지 않은 입력이 있습니다",
    "ctx": "",
    "en": "There are unapplied changes and unsaved input"
  },
  {
    "ko": "저장하지 않은 입력이 있습니다",
    "ctx": "",
    "en": "There is unsaved input"
  },
  {
    "ko": "저장하지 않은 입력을 두고 다른 탭으로 갈까요?",
    "ctx": "",
    "en": "Leave the unsaved input and go to another tab?"
  },
  {
    "ko": "저장하지 않은 것: {0}",
    "ctx": "",
    "en": "Not saved: {0}"
  },
  {
    "ko": "탭을 옮겨도 쓰던 내용은 그 탭에 그대로 남습니다 — 페이지를 새로 읽거나 프로그램을 닫으면 사라집니다.",
    "ctx": "",
    "en": "It stays on that tab when you switch tabs - it is lost if the page reloads or the program closes."
  },
  {
    "ko": "다른 탭으로 가기",
    "ctx": "",
    "en": "Go to the other tab"
  },
  {
    "ko": "이 탭에 머물기",
    "ctx": "",
    "en": "Stay on this tab"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 `web: +10 −0`(1670 → 1680개).

- [ ] **Step 9: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `202 passed`(웹 계약 190·문구 게이트 12 — 새 이름 셋은 캐릭터·기억 탭 모듈 게이트가, 떠나기 창 글은 창 글 게이트가 본다)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검: Node 문법 검사 — `unsaved.js`·`tabs/memory.js`·`tabs/character/profiles.js`·`main.js`.

- [ ] **Step 10: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/unsaved.js OpenMascotAI_Server/Ui/web/js/tabs/memory.js OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 저장하지 않은 입력(js/unsaved.js — 기억 메모·고치던 기억·적던 프로필 이름)이 있으면 그 탭에 점(설정 변경과 같은 점, 풍선이 어느 쪽인지 말함), 사이드바로 그 탭을 떠나기 전에 묻는 창([이 탭에 머물기]·[다른 탭으로 가기] — 글은 그 탭에 남음, 프로그램이 옮기는 길은 묻지 않음)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 7: 서버·웹 — 닫거나 새로 읽을 때도 저장하지 않은 입력을 이름까지(떠날 때 경고·종료 창·네이티브 창 X·새로 읽는 창·업데이트)

스펙 §5-2의 "…닫을 때 묻는 창"과, 6단계가 다음 단계로 미뤄 둔 새로 읽는 창 글("저장하지 않은 다른 입력(기억 탭에서 쓰던 글 등)" — 무엇인지 말하지 못했다)을 마저 한다.

- **떠날 때 경고**(브라우저 창을 닫거나 새로 읽을 때 — beforeunload): 적용하지 않은 설정 변경이나 저장하지 않은 입력이 있으면.
- **관리 서버에 알리기**: `reportDirty()`가 둘 다 보낸다 — `POST /api/ui/dirty` `{dirty, unsaved}`(둘 중 하나가 바뀔 때마다 — `dirty.onChange`·`unsaved.onChange`). 서버는 각각 불리언 `true`만 켜고 나머지(보내지 않은 값 포함)는 끈다(`ctx.panel_unsaved` — `context.py`·`app.state.panel_unsaved`). 새 페이지는 부팅 때 지금 값으로 덮는다(예전 `reportDirty(false)`).
- **네이티브 창 X 확인**(pywebview — `openmascotai.close_reasons`): `panel_unsaved`면 "unsaved" — `CLOSE_TEXTS` "· 저장하지 않은 입력이 있습니다 — 종료하면 사라집니다."(영어 "· You have input that is not saved - it will be lost when you quit."). 네이티브 창은 이름까지는 말하지 않는다(파이썬은 이름을 모른다 — 웹 창이 말한다).
- **[프로그램 종료] 창**(`exitReasons`): 같은 문장 + "저장하지 않은 것: {이름}". 6단계 최종 검토가 정한 빨강(사라지는 것이 있을 때만 — 적용하지 않은 설정 변경)을 저장하지 않은 입력이 사라질 때도 단다(`danger: dirty.isDirty() || unsaved.any()` — 그 검토 테스트도 함께 고친다). 종료를 고르면 `unsaved.release()`(경고를 끄고 관리 서버에 알린 값도 지운다).
- **새로 읽는 창**: `reload.js`에 `reloadLossLines()`(적용하지 않은 설정 변경이 있으면 "페이지를 새로 읽으므로 [설정 적용]을 누르지 않은 설정 변경도 사라집니다." + `inputLossLine()`)·`inputLossLine()`(저장하지 않은 입력이 있으면 "페이지를 새로 읽으므로 저장하지 않은 입력({이름})도 사라집니다 — 남기려면 [취소]를 누르고 먼저 저장하세요.", 없으면 ""). 쓰는 곳: [변경 취소](`revertDialog` — 첫 줄이 설정 변경을 말하므로 `inputLossLine()`만), 언어(`languageDialog` — 이제 설정 변경이나 입력 **어느 하나라도** 있으면 묻는다: "언어를 바꾸면 페이지를 새로 읽습니다." + 설정 변경이 있으면 "[설정 적용]을 누르지 않은 설정 변경은 사라집니다 — 남기려면 [취소]를 누르고 먼저 [설정 적용]을 누르세요." + `inputLossLine()`), 프로필 [불러오기](`loadDialog`), [백업에서 되돌리기]·[서버 설정 처음으로] 첫 창(`sql.js` — 예전 `dirtyLossNote`를 없앤다), 개발자 도구 설정 칸 저장(`browser.js` — 설정 변경이나 입력이 있으면 묻는다). [지금 업데이트] 창은 새로 읽기가 아니라 패널이 다시 뜨는 일이라 따로 "저장하지 않은 입력({이름})도 사라집니다 — 남기려면 먼저 저장하세요."이고(설정 변경 줄도 다른 창과 같은 말로 — "[설정 적용]을 누르지 않은 설정 변경은 사라집니다 — 남기려면 먼저 [설정 적용]을 누르세요."), 6단계 검토가 정한 빨강(적용하지 않은 설정 변경이 사라질 때 — 버리는 일이 든 창)을 저장하지 않은 입력이 사라질 때도 단다(`danger: dirty.isDirty() || Boolean(inputs)` — 그 검토 테스트도 함께 고친다).
- **떠나기로 했으면 경고를 끈다**: `reloadPage`가 `dirty.rebase()` 다음에 `unsaved.release()`(창이 이미 말했다 — 브라우저 경고를 또 내지 않는다).

**Files:**
- Modify: `OpenMascotAI_Server/Core/manager/context.py` (`panel_unsaved`)
- Modify: `OpenMascotAI_Server/Core/manager/app.py` (`app.state.panel_unsaved`)
- Modify: `OpenMascotAI_Server/Core/manager/routes/system.py` (머리 주석, `ui_dirty`)
- Modify: `OpenMascotAI_Server/openmascotai.py` (`CLOSE_TEXTS`, `close_reasons`)
- Modify: `OpenMascotAI_Server/Ui/web/js/reload.js` (머리 주석·import, `reloadPage`, 새 `reloadLossLines`·`inputLossLine`)
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (머리 주석·import, `reportDirty`, `revertDialog`, beforeunload, 언어 처리·`languageDialog`, `exitReasons`·`exitDialog`, 종료 처리, boot)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js` (머리 주석·import, `loadDialog`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/sql.js` (import, `dirtyLossNote` 없앰, `restoreBackupDialog`·`resetSettingsDialog`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/sql/browser.js` (머리 주석·import, `beginEdit`, `settingsCellDialog`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/update.js` (import, `applyDialog`)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`, `tests/manager/test_manager_app.py`, `tests/runtime/test_openmascotai.py`

- [ ] **Step 1: 실패하는 테스트 작성**

6단계가 고정한 옛 문장·자리(`reportDirty(false)`, "저장하지 않은 다른 입력(기억 탭에서 쓰던 글 등)", `dirtyLossNote()`, 언어 창의 `if (dirty.isDirty()) {` 등)를 새 꼴로 고치고, 6단계 검토가 더한 종료 창·네이티브 창 대조(`test_exit_dialog_lines_match_the_native_close_confirm_in_both_languages` — 한국어·영어)에 넷째 사유 "unsaved"를 넣고, 끝에 계약을 덧붙인다 — 웹(`test_closing_or_reloading_names_unsaved_input`), 관리 서버 라우트(`test_ui_dirty_route_tracks_unsaved_input`), 네이티브 창(`_panel_state`에 `unsaved`, `test_close_reasons_name_unsaved_input`):

test_web_ui_static.py — `test_exit_button_confirms_what_would_be_lost_before_rebase`:

바꾸기 전:
```python
    """U2: [프로그램 종료]는 서버 실행 중·다운로드 진행 중·미적용 변경이 있으면 나열해 묻는다 — 묻기는 기준선 재설정보다 먼저.
    문장은 네이티브 창 X 확인(openmascotai.CLOSE_TEXTS)과 같다."""
```
바꾼 뒤:
```python
    """U2: [프로그램 종료]는 서버 실행 중·다운로드 진행 중·미적용 변경·저장하지 않은 입력(계획 7)이 있으면 나열해 묻는다 — 묻기는 기준선
    재설정보다 먼저. 문장은 네이티브 창 X 확인(openmascotai.CLOSE_TEXTS)과 같다."""
```

test_web_ui_static.py — `test_exit_button_confirms_what_would_be_lost_before_rebase`:

바꾸기 전:
```python
    body = _fn_body(main, "function exitReasons()")
    for reason in ("server", "downloads", "dirty"):
```
바꾼 뒤:
```python
    body = _fn_body(main, "function exitReasons()")
    for reason in ("server", "downloads", "dirty", "unsaved"):
```

test_web_ui_static.py — `test_exit_button_confirms_what_would_be_lost_before_rebase`:

바꾸기 전:
```python
    assert '"/api/ui/dirty"' in main and "dirty.onChange(reportDirty)" in main and "reportDirty(false)" in main
```
바꾼 뒤:
```python
    assert '"/api/ui/dirty"' in main and "dirty.onChange(reportDirty)" in main and "reportDirty();" in main
```

test_web_ui_static.py — `test_main_and_home_confirms_are_panel_dialogs`:

바꾸기 전:
```python
    assert "danger: dirty.isDirty()" in exit_body and "focusCancel" not in exit_body, \
        "종료는 적용하지 않은 변경이 사라질 때만 빨강(첫 포커스 [취소]), 아니면 파랑(첫 포커스 [종료] — 파란 창의 규칙)"
```
바꾼 뒤:
```python
    assert "danger: dirty.isDirty() || unsaved.any()" in exit_body and "focusCancel" not in exit_body, \
        "종료는 적용하지 않은 변경이나 저장하지 않은 입력이 사라질 때만 빨강(첫 포커스 [취소]), 아니면 파랑(첫 포커스 [종료] — 파란 창의 규칙)"
```

test_web_ui_static.py — `test_main_and_home_confirms_are_panel_dialogs`:

바꾸기 전:
```python
    # 페이지를 새로 읽는 창은 사라지는 것을 정직하게 — 적용하지 않은 설정 변경과 저장하지 않은 다른 입력(기억 탭에서 쓰던 글 등)
    for fn in ("revertDialog", "languageDialog"):
        assert "저장하지 않은 다른 입력(기억 탭에서 쓰던 글 등)" in _fn_body(main, f"function {fn}(")
    lang = main[main.index('getElementById("lang-btn")'):]
    lang = lang[:lang.index("\n});")]
    assert 'report(t("언어를 저장하지 못했습니다: {0}", tErr(err)), "log-error");' in lang
    assert lang.index("if (dirty.isDirty()) {") < lang.index("await confirmDialog(languageDialog())")
```
바꾼 뒤:
```python
    # 페이지를 새로 읽는 창은 사라지는 것을 정직하게 — 적용하지 않은 설정 변경과 저장하지 않은 입력(계획 7 — 있을 때만, 이름까지: reload.js)
    for fn in ("revertDialog", "languageDialog"):
        assert "inputLossLine()" in _fn_body(main, f"function {fn}(")
    lang = main[main.index('getElementById("lang-btn")'):]
    lang = lang[:lang.index("\n});")]
    assert 'report(t("언어를 저장하지 못했습니다: {0}", tErr(err)), "log-error");' in lang
    assert lang.index("if (dirty.isDirty() || unsaved.any()) {") < lang.index("await confirmDialog(languageDialog())")
```

test_web_ui_static.py — `test_exit_dialog_lines_match_the_native_close_confirm_in_both_languages`:

바꾸기 전:
```python
    """[프로그램 종료] 창의 본문 줄과 네이티브 창 X 확인(openmascotai.CLOSE_TEXTS)은 세 사유(서버·다운로드·적용하지 않은 변경) 모두 같은 문장이다 —
```
바꾼 뒤:
```python
    """[프로그램 종료] 창의 본문 줄과 네이티브 창 X 확인(openmascotai.CLOSE_TEXTS)은 네 사유(서버·다운로드·적용하지 않은 변경·저장하지 않은 입력) 모두 같은 문장이다 —
```

test_web_ui_static.py — `test_exit_dialog_lines_match_the_native_close_confirm_in_both_languages`:

바꾸기 전:
```python
    assert set(openmascotai.CLOSE_TEXTS["ko"]) == set(openmascotai.CLOSE_TEXTS["en"]) >= {"server", "downloads", "dirty"}
    for reason in ("server", "downloads", "dirty"):
```
바꾼 뒤:
```python
    assert set(openmascotai.CLOSE_TEXTS["ko"]) == set(openmascotai.CLOSE_TEXTS["en"]) >= {"server", "downloads", "dirty", "unsaved"}
    for reason in ("server", "downloads", "dirty", "unsaved"):
```

test_web_ui_static.py — `test_character_and_memory_dialogs_say_what_goes_and_recheck`:

바꾸기 전:
```python
    assert 'dirty.isDirty() && t("페이지를 새로 읽으므로 [설정 적용]을 누르지 않은 설정 변경도 사라집니다.")' in _fn_body(pf, "function loadDialog(")
```
바꾼 뒤:
```python
    assert "...reloadLossLines()" in _fn_body(pf, "function loadDialog(")
```

test_web_ui_static.py — `test_data_and_update_dialogs_say_what_goes_and_recheck`:

바꾸기 전:
```python
    for needle in ('title: t("백업에서 되돌릴까요?")', '{ label: t("고른 파일:"), text: fileName, user: true }', "dirtyLossNote()",
```
바꾼 뒤:
```python
    for needle in ('title: t("백업에서 되돌릴까요?")', '{ label: t("고른 파일:"), text: fileName, user: true }', "...reloadLossLines()",
```

test_web_ui_static.py — `test_data_and_update_dialogs_say_what_goes_and_recheck`:

바꾸기 전:
```python
    assert "dirtyLossNote()" in _fn_body(sql, "function resetSettingsDialog(") and "dirtyLossNote()" not in _fn_body(sql, "function clearLogsDialog(")
```
바꾼 뒤:
```python
    assert "...reloadLossLines()" in _fn_body(sql, "function resetSettingsDialog(")
    assert "reloadLossLines" not in _fn_body(sql, "function clearLogsDialog("), "대화 기록 지우기는 페이지를 새로 읽지 않는다"
```

test_web_ui_static.py — `test_data_and_update_dialogs_say_what_goes_and_recheck`:

바꾸기 전:
```python
             't("남는 것: 대화 기록·기억·저장해 둔 캐릭터·외부 서비스 API 키·접속 코드")', "backupItem(), dirtyLossNote()"]
```
바꾼 뒤:
```python
             't("남는 것: 대화 기록·기억·저장해 둔 캐릭터·외부 서비스 API 키·접속 코드")', "backupItem(), ...reloadLossLines()"]
```

test_web_ui_static.py — `test_data_and_update_dialogs_say_what_goes_and_recheck`:

바꾸기 전:
```python
    assert "warn: autoBackupOn === false" in _fn_body(sql, "function backupItem(") and "return note ? " in _fn_body(sql, "function backupItem(")
    assert 't("페이지를 새로 읽으므로 [설정 적용]을 누르지 않은 설정 변경도 사라집니다.")' in _fn_body(sql, "function dirtyLossNote(")
```
바꾼 뒤:
```python
    assert "warn: autoBackupOn === false" in _fn_body(sql, "function backupItem(") and "return note ? " in _fn_body(sql, "function backupItem(")
```

test_web_ui_static.py — `test_data_and_update_dialogs_say_what_goes_and_recheck`:

바꾸기 전:
```python
    assert "danger: true" in _fn_body(browser, "function settingsCellDialog("), "저장해도 적용하지 않은 변경을 잃는다"
```
바꾼 뒤:
```python
    assert "danger: true" in _fn_body(browser, "function settingsCellDialog("), "저장해도 적용하지 않은 변경·저장하지 않은 입력을 잃는다"
```

test_web_ui_static.py — `test_data_and_update_dialogs_say_what_goes_and_recheck`:

바꾸기 전:
```python
    assert "danger: dirty.isDirty()," in ask, "적용하지 않은 변경이 사라지면 빨강(첫 포커스는 [취소])"
```
바꾼 뒤:
```python
    assert "danger: dirty.isDirty() || Boolean(inputs)," in ask, "적용하지 않은 변경이나 저장하지 않은 입력이 사라지면 빨강(첫 포커스는 [취소])"
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_closing_or_reloading_names_unsaved_input():
    """계획 7 Task 7 — 스펙 2026-10-13 control-panel-ui §5-2: 저장하지 않은 입력(js/unsaved.js)은 닫거나 페이지를 새로 읽을 때도 말한다 — 브라우저의
    떠날 때 경고(beforeunload)·[프로그램 종료] 창(이름까지)·네이티브 창 X 확인(관리 서버에 알린 값 — POST /api/ui/dirty의 unsaved), 페이지를 새로
    읽는 창(변경 취소·언어·프로필 불러오기·백업에서 되돌리기·서버 설정 처음으로·설정 칸 저장 — reload.js reloadLossLines·inputLossLine, 있는 것만)과
    [지금 업데이트] 창. 떠나기로 했으면(새로 읽기·종료) unsaved.release()로 경고를 끈다. 옛 문장 '저장하지 않은 다른 입력(기억 탭에서 쓰던 글 등)'은
    무엇인지 말하지 않아 없앴다. 종료 창의 '저장하지 않은 입력' 줄이 네이티브 창과 같은 문장인지는 한국어·영어 모두
    test_exit_dialog_lines_match_the_native_close_confirm_in_both_languages가 본다."""
    main = _read("main.js")
    unload = main[main.index('window.addEventListener("beforeunload"'):]
    assert "if (!dirty.isDirty() && !unsaved.any()) return;" in unload[:unload.index("});")]
    report = _fn_body(main, "function reportDirty(")
    assert 'api.post("/api/ui/dirty", { dirty: dirty.isDirty(), unsaved: unsaved.any() })' in report
    assert "unsaved.onChange(reportDirty);" in main
    reasons = _fn_body(main, "function exitReasons()")
    assert "const inputs = unsaved.names();" in reasons and 't("저장하지 않은 것: {0}", inputs)' in reasons
    start = main.index('getElementById("exit-btn")')
    handler = main[start:main.index("});", start)]
    order = ["await confirmDialog(exitDialog())", "dirty.rebase();", "unsaved.release();", '"/api/shutdown"']
    assert [handler.index(x) for x in order] == sorted(handler.index(x) for x in order), "묻고, 경고를 끄고, 종료한다"
    reload_js = _read("reload.js")
    page = _fn_body(reload_js, "export function reloadPage(")
    assert page.index("dirty.rebase();") < page.index("unsaved.release();") < page.index("location.reload();")
    lines = _fn_body(reload_js, "export function reloadLossLines(")
    assert 't("페이지를 새로 읽으므로 [설정 적용]을 누르지 않은 설정 변경도 사라집니다.")' in lines and "inputLossLine()]" in lines
    line = _fn_body(reload_js, "export function inputLossLine(")
    assert "const inputs = unsaved.names();" in line
    assert 't("페이지를 새로 읽으므로 저장하지 않은 입력({0})도 사라집니다 — 남기려면 [취소]를 누르고 먼저 저장하세요.", inputs)' in line
    assert not re.search(r'from "\./tabs/', reload_js), "reload.js는 탭 모듈을 import하지 않는다"
    ask = _fn_body(main, "function languageDialog(")
    assert 't("언어를 바꾸면 페이지를 새로 읽습니다.")' in ask and "dirty.isDirty() && t(" in ask and "inputLossLine()" in ask
    browser = _read("tabs/sql/browser.js")
    assert "if (gridTable === SETTINGS_TABLE && (dirty.isDirty() || unsaved.any())) {" in _fn_body(browser, "function beginEdit(")
    assert "...reloadLossLines()" in _fn_body(browser, "function settingsCellDialog(")
    upd = _fn_body(_read("tabs/update.js"), "function applyDialog()")
    assert "const inputs = unsaved.names();" in upd
    assert 'inputs && t("저장하지 않은 입력({0})도 사라집니다 — 남기려면 먼저 저장하세요.", inputs)' in upd
    # 같은 사실은 같은 말로 — 설정 변경 줄은 새로 읽는 창·언어 창과 같은 '[설정 적용]을 누르지 않은 설정 변경'(6단계 검토 후속)
    assert 'dirty.isDirty() && t("[설정 적용]을 누르지 않은 설정 변경은 사라집니다 — 남기려면 먼저 [설정 적용]을 누르세요.")' in upd
    assert "dirtyLossNote" not in _read("tabs/sql.js")
    for rel in ("main.js", "tabs/character/profiles.js", "tabs/sql.js", "tabs/sql/browser.js", "tabs/update.js"):
        assert "저장하지 않은 다른 입력" not in _read(rel), f"{rel}: 무엇인지 말하지 않는 옛 문장"
```


test_manager_app.py 끝에 덧붙인다:

```python


def test_ui_dirty_route_tracks_unsaved_input(tmp_path, monkeypatch):
    """계획 7 — 웹 패널은 저장하지 않은 입력(기억 메모·고치던 기억·적던 프로필 이름) 여부도 알려 둔다(body unsaved) — 네이티브 창 X 확인이 읽는다.
    둘은 따로 켜지고 꺼지며 불리언 true만 켠다. 보내지 않은 쪽은 끈다(한쪽만 보내는 옛 페이지)."""
    with make_client(tmp_path, monkeypatch) as c:
        dirty, unsaved = c.app.state.panel_dirty, c.app.state.panel_unsaved
        assert not unsaved.is_set()
        assert c.post("/api/ui/dirty", json={"dirty": False, "unsaved": True}).json() == {"ok": True}
        assert unsaved.is_set() and not dirty.is_set()
        assert c.post("/api/ui/dirty", json={"dirty": True, "unsaved": 1}).json() == {"ok": True}
        assert dirty.is_set() and not unsaved.is_set(), "불리언 true만 켠다"
        c.post("/api/ui/dirty", json={"unsaved": True})
        assert unsaved.is_set() and not dirty.is_set(), "보내지 않은 쪽은 끈다"
        evil = {"Origin": "http://evil.example"}
        assert c.post("/api/ui/dirty", json={"unsaved": False}, headers=evil).status_code == 403
        assert unsaved.is_set()
```


test_openmascotai.py — `_panel_state`:

바꾸기 전:
```python
def _panel_state(overall="stopped", running=False, jobs=None, dirty=False):
    """close_reasons가 읽는 app.state 대역 — supervisor.snapshot()·downloads.jobs·panel_dirty."""
    snap = {"overall": overall, "running": running}
    flag = threading.Event()
    if dirty:
        flag.set()
    return types.SimpleNamespace(
        supervisor=types.SimpleNamespace(snapshot=lambda: dict(snap)),
        downloads=types.SimpleNamespace(jobs=jobs or {}),
        panel_dirty=flag)
```
바꾼 뒤:
```python
def _panel_state(overall="stopped", running=False, jobs=None, dirty=False, unsaved=False):
    """close_reasons가 읽는 app.state 대역 — supervisor.snapshot()·downloads.jobs·panel_dirty·panel_unsaved(계획 7)."""
    snap = {"overall": overall, "running": running}
    flag, typed = threading.Event(), threading.Event()
    if dirty:
        flag.set()
    if unsaved:
        typed.set()
    return types.SimpleNamespace(
        supervisor=types.SimpleNamespace(snapshot=lambda: dict(snap)),
        downloads=types.SimpleNamespace(jobs=jobs or {}),
        panel_dirty=flag, panel_unsaved=typed)
```

test_openmascotai.py 끝에 덧붙인다:

```python


def test_close_reasons_name_unsaved_input():
    """계획 7 — 웹 패널이 알려 둔 '저장하지 않은 입력 있음'(panel_unsaved)도 닫기 전에 묻는다(웹 [프로그램 종료] 창과 같은 문장)."""
    assert openmascotai.close_reasons(_panel_state(unsaved=True)) == ["unsaved"]
    state = _panel_state(overall="running(ready)", running=True, dirty=True, unsaved=True)
    assert openmascotai.close_reasons(state) == ["server", "dirty", "unsaved"]
    ko = openmascotai.close_confirm_text(["unsaved"], "ko")
    assert "저장하지 않은 입력이 있습니다" in ko and ko.endswith("종료할까요?")
    en = openmascotai.close_confirm_text(["unsaved"], "en")
    assert "not saved" in en and not any("가" <= ch <= "힣" for ch in en)
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_manager_app.py tests/manager/test_web_ui_static.py tests/runtime/test_openmascotai.py -q -p no:cacheprovider`
Expected: FAIL — `8 failed, 375 passed` — `test_ui_dirty_route_tracks_unsaved_input`(`app.state.panel_unsaved`가 없다), 웹 계약 `test_exit_button_confirms_what_would_be_lost_before_rebase`·`test_main_and_home_confirms_are_panel_dialogs`·`test_exit_dialog_lines_match_the_native_close_confirm_in_both_languages`(`CLOSE_TEXTS`에 "unsaved"가 없다)·`test_character_and_memory_dialogs_say_what_goes_and_recheck`·`test_data_and_update_dialogs_say_what_goes_and_recheck`·새 `test_closing_or_reloading_names_unsaved_input`, `test_close_reasons_name_unsaved_input`.

- [ ] **Step 3: 관리 서버 — `unsaved` 받기와 네이티브 창 X 확인**

context.py — `ManagerContext` — `panel_unsaved`:

바꾸기 전:
```python
    panel_dirty: threading.Event = field(default_factory=threading.Event)
```
바꾼 뒤:
```python
    panel_dirty: threading.Event = field(default_factory=threading.Event)
    # 웹 패널이 알려 준 "저장하지 않은 입력 있음"(POST /api/ui/dirty의 unsaved — 기억 메모·고치던 기억·적던 프로필 이름, 계획 7). 위와 같다.
    panel_unsaved: threading.Event = field(default_factory=threading.Event)
```


app.py — `create_app`:

바꾸기 전:
```python
    app.state.panel_dirty = ctx.panel_dirty     # 네이티브 창 X 확인(openmascotai.close_reasons)이 읽는다
```
바꾼 뒤:
```python
    app.state.panel_dirty = ctx.panel_dirty     # 네이티브 창 X 확인(openmascotai.close_reasons)이 읽는다
    app.state.panel_unsaved = ctx.panel_unsaved  # 저장하지 않은 입력 — 위와 같다(계획 7)
```


system.py — 머리 주석:

바꾸기 전:
```python
# 상태 조회·서버 제어·파일 선택기·LLM 모델 목록·미적용 변경 보고·종료 (Core/manager/app.py에서 분리).
```
바꾼 뒤:
```python
# 상태 조회·서버 제어·파일 선택기·LLM 모델 목록·미적용 변경·저장하지 않은 입력 보고·종료 (Core/manager/app.py에서 분리).
```

system.py — 머리 주석:

바꾸기 전:
```python
#     listing/opening, the panel's unapplied-changes report (/api/ui/dirty) and /api/shutdown.
```
바꾼 뒤:
```python
#     listing/opening, the panel's unapplied-changes / unsaved-input report (/api/ui/dirty) and /api/shutdown.
```

system.py — `build_router`:

바꾸기 전:
```python
        """웹 패널의 미적용 변경 여부 보고 — body {"dirty": bool}. 불리언 true만 켠다(메모리 보관, 저장하지 않음).

        파이썬은 폼 상태를 모르므로 페이지(main.js)가 dirty가 바뀔 때마다 알려 둔다. 네이티브 창 X 확인
        (openmascotai.close_reasons)이 이 값을 읽는다(보고서 U2).
        """
        if (body or {}).get("dirty") is True:
            ctx.panel_dirty.set()
        else:
            ctx.panel_dirty.clear()
```
바꾼 뒤:
```python
        """웹 패널의 미적용 변경·저장하지 않은 입력 여부 보고 — body {"dirty": bool, "unsaved": bool}. 각각 불리언 true만 켜고 나머지(없는
        값 포함)는 끈다(메모리 보관, 저장하지 않음).

        파이썬은 폼 상태를 모르므로 페이지(main.js)가 둘 중 하나가 바뀔 때마다 둘 다 알려 둔다. 네이티브 창 X 확인
        (openmascotai.close_reasons)이 이 값을 읽는다(보고서 U2 — 저장하지 않은 입력은 계획 7, 스펙 2026-10-13 control-panel-ui §5-2).
        """
        body = body or {}
        for key, flag in (("dirty", ctx.panel_dirty), ("unsaved", ctx.panel_unsaved)):
            if body.get(key) is True:
                flag.set()
            else:
                flag.clear()
```


openmascotai.py — `CLOSE_TEXTS`:

바꾸기 전:
```python
        "dirty": "· 적용하지 않은 설정 변경이 있습니다 — 저장되지 않고 사라집니다.",
```
바꾼 뒤:
```python
        "dirty": "· 적용하지 않은 설정 변경이 있습니다 — 저장되지 않고 사라집니다.",
        "unsaved": "· 저장하지 않은 입력이 있습니다 — 종료하면 사라집니다.",
```

openmascotai.py — `CLOSE_TEXTS`:

바꾸기 전:
```python
        "dirty": "· You have settings changes that are not applied - they will be lost.",
```
바꾼 뒤:
```python
        "dirty": "· You have settings changes that are not applied - they will be lost.",
        "unsaved": "· You have input that is not saved - it will be lost when you quit.",
```

openmascotai.py — `close_reasons`:

바꾸기 전:
```python
    """창을 닫기 전에 물어볼 사유 목록 — "server"(실행·기동·재시작 중)·"downloads"(진행 중)·"dirty"(미적용 변경).

    state는 관리 앱의 app.state(supervisor·downloads·panel_dirty). 미적용 변경은 파이썬이 알 수 없으므로 웹 패널이
    POST /api/ui/dirty로 알려 둔 값을 본다. 창의 UI 스레드에서 불리므로 읽기만 한다.
```
바꾼 뒤:
```python
    """창을 닫기 전에 물어볼 사유 목록 — "server"(실행·기동·재시작 중)·"downloads"(진행 중)·"dirty"(미적용 변경)·"unsaved"(저장하지 않은 입력).

    state는 관리 앱의 app.state(supervisor·downloads·panel_dirty·panel_unsaved). 미적용 변경과 저장하지 않은 입력은 파이썬이 알 수
    없으므로 웹 패널이 POST /api/ui/dirty로 알려 둔 값을 본다. 창의 UI 스레드에서 불리므로 읽기만 한다.
```

openmascotai.py — `close_reasons`:

바꾸기 전:
```python
        reasons.append("dirty")
```
바꾼 뒤:
```python
        reasons.append("dirty")
    if state.panel_unsaved.is_set():
        reasons.append("unsaved")
```


- [ ] **Step 4: `reload.js` — 떠나기로 했으면 경고 끄기, '사라지는 것' 줄**

reload.js — 머리 주석:

바꾸기 전:
```js
// tabs/sql/browser.js가 reloadState()로 받는다), 저장소가 막혀 있으면 조용히 생략한다.
```
바꾼 뒤:
```js
// tabs/sql/browser.js가 reloadState()로 받는다), 저장소가 막혀 있으면 조용히 생략한다.
// 새로 읽는 창에 넣을 '사라지는 것' 줄(reloadLossLines·inputLossLine — 적용하지 않은 설정 변경·저장하지 않은 입력, 계획 7 — 스펙 2026-10-13
// control-panel-ui §5-2)도 여기 둔다 — 새로 읽는 창(변경 취소·언어·프로필 불러오기·백업에서 되돌리기·서버 설정 처음으로·설정 칸 저장)이 같은
// 글을 쓴다.
```

reload.js — import 줄:

바꾸기 전:
```js
import * as dirty from "./dirty.js";
```
바꾼 뒤:
```js
import * as dirty from "./dirty.js";
import * as unsaved from "./unsaved.js";
import { t } from "./i18n.js";
```

reload.js — `reloadPage` 위 주석:

바꾸기 전:
```js
 * 미적용 경고(beforeunload)는 내지 않는다 — 부르는 쪽이 이미 묻거나(변경 취소·언어) 서버 값이 바뀌었다(초기화·복원).
```
바꾼 뒤:
```js
 * 미적용·저장하지 않은 입력 경고(beforeunload)는 내지 않는다 — 부르는 쪽이 이미 묻거나(변경 취소·언어·프로필 불러오기·설정 칸 저장·초기화·
 * 복원 — 사라지는 것은 그 창이 reloadLossLines로 말한다) 서버 값이 바뀌었다.
```

reload.js — `reloadLossLines`:

바꾸기 전:
```js
  location.reload();
```
바꾼 뒤:
```js
  unsaved.release();           // 떠나기로 했다 — 저장하지 않은 입력 경고도 끈다(창이 이미 말했다)
  location.reload();
}

/** 페이지를 새로 읽는 창에 넣을 줄 — 적용하지 않은 설정 변경(dirty.js)이 있으면 그 줄, 저장하지 않은 입력(unsaved.js)이 있으면 그 이름과
 *  남기는 길(inputLossLine). 없는 것은 빼고 돌려준다 — 창 본문 목록에 펼쳐 넣는다(...reloadLossLines()). */
export function reloadLossLines() {
  return [dirty.isDirty() ? t("페이지를 새로 읽으므로 [설정 적용]을 누르지 않은 설정 변경도 사라집니다.") : "", inputLossLine()]
    .filter(Boolean);
}

/** 저장하지 않은 입력이 있으면 그 이름과 남기는 길 한 줄(페이지를 새로 읽는 창), 없으면 "". */
export function inputLossLine() {
  const inputs = unsaved.names();
  return inputs ? t("페이지를 새로 읽으므로 저장하지 않은 입력({0})도 사라집니다 — 남기려면 [취소]를 누르고 먼저 저장하세요.", inputs) : "";
```


- [ ] **Step 5: `main.js` — 떠날 때 경고·알리기·[변경 취소]·언어·종료**

main.js — 머리 주석:

바꾸기 전:
```js
// 사이드바 탭 버튼으로 그 탭을 떠나기 전에 창으로 묻는다(쓰던 글은 탭을 옮겨도 그 탭에 남는다 — 잊지 않게 알리는 창).
```
바꾼 뒤:
```js
// 사이드바 탭 버튼으로 그 탭을 떠나기 전에 창으로 묻는다(쓰던 글은 탭을 옮겨도 그 탭에 남는다 — 잊지 않게 알리는 창). 닫거나 페이지를
// 새로 읽을 때도 이름까지 말한다(떠날 때 경고·[프로그램 종료] 창·네이티브 창 X 확인 — POST /api/ui/dirty의 unsaved, 새로 읽는 창은 reload.js).
```

main.js — import 줄:

바꾸기 전:
```js
import { reloadPage, reloadState } from "./reload.js";
```
바꾼 뒤:
```js
import { inputLossLine, reloadPage, reloadState } from "./reload.js";
```

main.js — `reportDirty`:

바꾸기 전:
```js
// 미적용 변경 여부를 관리 서버에 알려 둔다 — 파이썬은 폼을 모르므로 네이티브 창 X 확인(openmascotai.py)이 이 값을 읽는다
// (POST /api/ui/dirty, 보고서 U2). 알리기 실패는 무시한다(확인창이 덜 뜰 뿐 동작은 막지 않는다).
/** dirty 전환을 관리 서버에 보고한다(메모리 보관). */
function reportDirty(isDirty) {
  api.post("/api/ui/dirty", { dirty: Boolean(isDirty) }).catch(() => {});
}
dirty.onChange(reportDirty);
```
바꾼 뒤:
```js
// 미적용 변경·저장하지 않은 입력 여부를 관리 서버에 알려 둔다 — 파이썬은 폼을 모르므로 네이티브 창 X 확인(openmascotai.py)이 이 값을 읽는다
// (POST /api/ui/dirty, 보고서 U2 — 저장하지 않은 입력은 계획 7). 알리기 실패는 무시한다(확인창이 덜 뜰 뿐 동작은 막지 않는다).
/** 지금 미적용 변경·저장하지 않은 입력이 있는지 관리 서버에 보고한다(메모리 보관) — 둘 중 하나가 바뀔 때마다 둘 다 보낸다. */
function reportDirty() {
  api.post("/api/ui/dirty", { dirty: dirty.isDirty(), unsaved: unsaved.any() }).catch(() => {});
}
dirty.onChange(reportDirty);
unsaved.onChange(reportDirty);
```

main.js — `revertDialog` 위 주석:

바꾸기 전:
```js
/** [변경 취소] 창 — 버리는 것(적용하지 않은 설정 변경 — 새로 읽기라 저장하지 않은 다른 입력도), 되돌릴 수 없다는 것. */
```
바꾼 뒤:
```js
/** [변경 취소] 창 — 버리는 것(적용하지 않은 설정 변경 — 새로 읽기라 저장하지 않은 입력이 있으면 그것도, 이름까지), 되돌릴 수 없다는 것. */
```

main.js — `revertDialog`:

바꾸기 전:
```js
            t("페이지를 새로 읽으므로 저장하지 않은 다른 입력(기억 탭에서 쓰던 글 등)도 사라집니다."),
```
바꾼 뒤:
```js
            inputLossLine(),
```

main.js — `revertDialog`:

바꾸기 전:
```js
// 미적용 변경이 있으면 창 닫기 경고 (§3-4). pywebview 네이티브 닫기는 이 경고 대신 openmascotai.py의 closing
// 확인이 맡는다(reportDirty로 알린 값을 읽는다).
window.addEventListener("beforeunload", (e) => {
  if (!dirty.isDirty()) return;
```
바꾼 뒤:
```js
// 미적용 변경이나 저장하지 않은 입력(js/unsaved.js — 계획 7)이 있으면 창 닫기 경고 (§3-4). pywebview 네이티브 닫기는 이 경고 대신
// openmascotai.py의 closing 확인이 맡는다(reportDirty로 알린 값을 읽는다).
window.addEventListener("beforeunload", (e) => {
  if (!dirty.isDirty() && !unsaved.any()) return;
```

main.js — `beforeunload` 처리:

바꾸기 전:
```js
// 언어 토글(스펙 2026-09-15 ui-i18n §5-5) — 저장 후 새로고침. 새로고침은 미적용 폼 변경을 버리므로 있으면 먼저 묻는다.
```
바꾼 뒤:
```js
// 언어 토글(스펙 2026-09-15 ui-i18n §5-5) — 저장 후 새로고침. 새로고침은 미적용 폼 변경·저장하지 않은 입력을 버리므로 있으면 먼저 묻는다.
```

main.js — `#lang-btn` 처리:

바꾸기 전:
```js
  if (dirty.isDirty()) {
```
바꾼 뒤:
```js
  if (dirty.isDirty() || unsaved.any()) {
```

main.js — `languageDialog`:

바꾸기 전:
```js
/** 언어 전환 창(적용하지 않은 변경이 있을 때만) — 새로 읽기라 사라지는 것, 남기는 길([설정 적용] 먼저). */
function languageDialog() {
  return {
    title: t("언어를 바꿀까요?"),
    items: [t("언어를 바꾸면 페이지를 새로 읽습니다 — [설정 적용]을 누르지 않은 설정 변경과 저장하지 않은 다른 입력(기억 탭에서 쓰던 글 등)이 사라집니다."),
            t("남기려면 [취소]를 누르고 먼저 [설정 적용]을 누르세요.")],
```
바꾼 뒤:
```js
/** 언어 전환 창(적용하지 않은 변경이나 저장하지 않은 입력이 있을 때만) — 새로 읽기라 사라지는 것(있는 것만 — 입력은 이름까지)과 남기는 길. */
function languageDialog() {
  return {
    title: t("언어를 바꿀까요?"),
    items: [t("언어를 바꾸면 페이지를 새로 읽습니다."),
            dirty.isDirty() && t("[설정 적용]을 누르지 않은 설정 변경은 사라집니다 — 남기려면 [취소]를 누르고 먼저 [설정 적용]을 누르세요."),
            inputLossLine()],
```

main.js — `exitReasons` 위 주석:

바꾸기 전:
```js
 * [프로그램 종료] 창이 말할 것 — 서버가 켜져 있음·다운로드 진행 중·미적용 변경. 없으면 [](묻지 않고 종료). 네이티브 창 X 확인
```
바꾼 뒤:
```js
 * [프로그램 종료] 창이 말할 것 — 서버가 켜져 있음·다운로드 진행 중·미적용 변경·저장하지 않은 입력(이름까지 — 계획 7). 없으면 [](묻지 않고
 * 종료). 네이티브 창 X 확인
```

main.js — `exitDialog`:

바꾸기 전:
```js
  return lines;
}

/** [프로그램 종료] 창 — 종료하면 멈추거나 사라지는 것(exitReasons). 적용하지 않은 설정 변경이 사라질 때만 빨강(첫 포커스는 [취소] — 버리는
 *  일이 든 창, [지금 업데이트] 창과 같은 규칙 — 6단계 최종 검토, 사용자 대신 정한 결정). 서버·다운로드만 멈추는 종료는 파랑이다(받던 조각은
 *  남아 이어받고, 서버는 다음에 다시 켠다). */
function exitDialog() {
  return { title: t("프로그램을 종료할까요?"), items: exitReasons(), confirm: t("종료"), danger: dirty.isDirty() };
```
바꾼 뒤:
```js
  const inputs = unsaved.names();
  if (inputs) lines.push(t("저장하지 않은 입력이 있습니다 — 종료하면 사라집니다."), t("저장하지 않은 것: {0}", inputs));
  return lines;
}

/** [프로그램 종료] 창 — 종료하면 멈추거나 사라지는 것(exitReasons). 적용하지 않은 설정 변경이나 저장하지 않은 입력(계획 7)이 사라질 때만 빨강
 *  (첫 포커스는 [취소] — 버리는 일이 든 창, [지금 업데이트] 창과 같은 규칙 — 6단계 최종 검토, 사용자 대신 정한 결정). 서버·다운로드만 멈추는
 *  종료는 파랑이다(받던 조각은 남아 이어받고, 서버는 다음에 다시 켠다). */
function exitDialog() {
  return { title: t("프로그램을 종료할까요?"), items: exitReasons(), confirm: t("종료"), danger: dirty.isDirty() || unsaved.any() };
```

main.js — `#exit-btn` 처리:

바꾸기 전:
```js
  dirty.rebase();              // 종료를 택했으니 미적용 경고(beforeunload)는 더 내지 않는다
```
바꾼 뒤:
```js
  dirty.rebase();              // 종료를 택했으니 미적용 경고(beforeunload)는 더 내지 않는다
  unsaved.release();           // 저장하지 않은 입력도 — 경고를 끄고 관리 서버에 알린 값도 지운다(reportDirty)
```

main.js — `boot`:

바꾸기 전:
```js
  reportDirty(false);          // 새 페이지 — 이전 페이지가 남긴 "미적용 있음"을 지운다(새로 읽기 직전 보고가 끊겼을 수 있다)
```
바꾼 뒤:
```js
  reportDirty();               // 새 페이지 — 이전 페이지가 남긴 "미적용 있음"·"저장하지 않은 입력 있음"을 지금 값으로 덮는다(직전 보고가 끊겼을 수 있다)
```


- [ ] **Step 6: 새로 읽는 창들과 [지금 업데이트] 창**

profiles.js — 머리 주석:

바꾸기 전:
```js
//   · [불러오기]: 무엇이 바뀌는지 묻고(미적용 변경은 사라진다는 안내 포함) POST /load → 경고(없는 캐릭터 말투·쓸 수 없는 목소리 파일)를
```
바꾼 뒤:
```js
//   · [불러오기]: 무엇이 바뀌는지 묻고(새로 읽기라 사라지는 미적용 변경·저장하지 않은 입력 안내 포함 — reload.js reloadLossLines) POST /load → 경고(없는 캐릭터 말투·쓸 수 없는 목소리 파일)를
```

profiles.js — import 줄:

바꾸기 전:
```js
import { reloadPage } from "../../reload.js";
```
바꾼 뒤:
```js
import { reloadLossLines, reloadPage } from "../../reload.js";
```

profiles.js — `loadDialog` 위 주석:

바꾸기 전:
```js
 *  사라지는 적용하지 않은 설정 변경(dirty가 아는 것). */
```
바꾼 뒤:
```js
 *  사라지는 적용하지 않은 설정 변경·저장하지 않은 입력(reload.js reloadLossLines — 있는 것만). */
```

profiles.js — `loadDialog`:

바꾸기 전:
```js
            dirty.isDirty() && t("페이지를 새로 읽으므로 [설정 적용]을 누르지 않은 설정 변경도 사라집니다.")],
```
바꾼 뒤:
```js
            ...reloadLossLines()],
```


sql.js — import 줄:

바꾸기 전:
```js
import * as dirty from "../dirty.js";
import { filenameFrom, saveBlob } from "../download.js";
import { reloadPage, reloadState } from "../reload.js";
```
바꾼 뒤:
```js
import { filenameFrom, saveBlob } from "../download.js";
import { reloadLossLines, reloadPage, reloadState } from "../reload.js";
```

sql.js — `dirtyLossNote` 없앰:

바꾸기 전:
```js
let statusSig = null;        // 마지막으로 그린 '데이터 파일' 상태 — 같으면 다시 쓰지 않는다(화면 낭독기·로그가 같은 줄을 되풀이하지 않게)

/** 페이지를 새로 읽는 일(되돌리기·설정 처음으로)의 창 한 줄 — 적용하지 않은 설정 변경(dirty.js가 아는 것)이 있으면 그 줄, 없으면 "". */
function dirtyLossNote() {
  return dirty.isDirty() ? t("페이지를 새로 읽으므로 [설정 적용]을 누르지 않은 설정 변경도 사라집니다.") : "";
}
```
바꾼 뒤:
```js
let statusSig = null;        // 마지막으로 그린 '데이터 파일' 상태 — 같으면 다시 쓰지 않는다(화면 낭독기·로그가 같은 줄을 되풀이하지 않게)
```

sql.js — `restoreBackupDialog` 위 주석:

바꾸기 전:
```js
 *  있다), 새로 읽기라 사라지는 적용하지 않은 설정 변경. */
```
바꾼 뒤:
```js
 *  있다), 새로 읽기라 사라지는 적용하지 않은 설정 변경·저장하지 않은 입력(reload.js reloadLossLines — 있는 것만). */
```

sql.js — `restoreBackupDialog`:

바꾸기 전:
```js
            dirtyLossNote()],
```
바꾼 뒤:
```js
            ...reloadLossLines()],
```

sql.js — `resetSettingsDialog` 위 주석:

바꾸기 전:
```js
 *  키·접속 코드), 지우기 전 백업 줄, 새로 읽기라 사라지는 적용하지 않은 설정 변경. */
```
바꾼 뒤:
```js
 *  키·접속 코드), 지우기 전 백업 줄, 새로 읽기라 사라지는 적용하지 않은 설정 변경·저장하지 않은 입력(reload.js reloadLossLines — 있는
 *  것만). */
```

sql.js — `resetSettingsDialog`:

바꾸기 전:
```js
            backupItem(), dirtyLossNote()],
```
바꾼 뒤:
```js
            backupItem(), ...reloadLossLines()],
```


browser.js — 머리 주석:

바꾸기 전:
```js
//     옛 폼으로 [설정 적용]하면 방금 고친 칸이 덮인다. 미적용 폼 변경이 있으면 저장 전에 패널 안 창으로 묻는다(그사이 표를 다시 읽었거나
```
바꾼 뒤:
```js
//     옛 폼으로 [설정 적용]하면 방금 고친 칸이 덮인다. 미적용 폼 변경이나 저장하지 않은 입력(js/unsaved.js)이 있으면 저장 전에 패널 안 창으로
//     묻는다(그사이 표를 다시 읽었거나
```

browser.js — import 줄:

바꾸기 전:
```js
import { reloadPage, reloadState } from "../../reload.js";
```
바꾼 뒤:
```js
import { reloadLossLines, reloadPage, reloadState } from "../../reload.js";
import * as unsaved from "../../unsaved.js";
```

browser.js — `beginEdit`:

바꾸기 전:
```js
    // 설정 칸은 저장 뒤 페이지를 새로 읽는다 — 미적용 폼 변경이 있으면 사라지므로 먼저 묻는다(취소하면 편집 계속)
    if (gridTable === SETTINGS_TABLE && dirty.isDirty()) {
```
바꾼 뒤:
```js
    // 설정 칸은 저장 뒤 페이지를 새로 읽는다 — 미적용 폼 변경·저장하지 않은 입력이 있으면 사라지므로 먼저 묻는다(취소하면 편집 계속)
    if (gridTable === SETTINGS_TABLE && (dirty.isDirty() || unsaved.any())) {
```

browser.js — `settingsCellDialog` 위 주석:

바꾸기 전:
```js
/** serverSettings 칸 저장 창(적용하지 않은 변경이 있을 때) — 저장하면 페이지를 새로 읽고 그 변경이 사라진다는 것. 저장해도 그 변경을 잃으므로 빨강. */
```
바꾼 뒤:
```js
/** serverSettings 칸 저장 창(적용하지 않은 변경이나 저장하지 않은 입력이 있을 때) — 저장하면 페이지를 새로 읽고 그것이 사라진다는 것(reload.js
 *  reloadLossLines — 있는 것만, 입력은 이름까지). 저장해도 그것을 잃으므로 빨강. */
```

browser.js — `settingsCellDialog`:

바꾸기 전:
```js
            t("페이지를 새로 읽으므로 [설정 적용]을 누르지 않은 설정 변경도 사라집니다.")],
```
바꾼 뒤:
```js
            ...reloadLossLines()],
```


update.js — import 줄:

바꾸기 전:
```js
import * as dirty from "../dirty.js";
```
바꾼 뒤:
```js
import * as dirty from "../dirty.js";
import * as unsaved from "../unsaved.js";
```

update.js — `applyDialog`:

바꾸기 전:
```js
/** [지금 업데이트] 창 — 새 버전·용량, 받은 뒤 서버가 멈추고 패널이 다시 뜬다는 예고, 대화 끊김·미적용 변경, 받는 동안 멈추는 길('업데이트하는
 *  중' 카드 — 그 카드와 [취소]는 받기가 시작돼야 화면에 나오므로 대괄호 없이 카드 이름만). 적용하지 않은 설정 변경이 사라지면 빨강(첫 포커스는
 *  [취소] — 버리는 일이 든 창), 아니면 파랑. */
function applyDialog() {
  const s = lastStatus || {};
```
바꾼 뒤:
```js
/** [지금 업데이트] 창 — 새 버전·용량, 받은 뒤 서버가 멈추고 패널이 다시 뜬다는 예고, 대화 끊김·미적용 변경·저장하지 않은 입력(이름까지 —
 *  계획 7), 받는 동안 멈추는 길('업데이트하는 중' 카드 — 그 카드와 [취소]는 받기가 시작돼야 화면에 나오므로 대괄호 없이 카드 이름만). 적용하지
 *  않은 설정 변경이나 저장하지 않은 입력이 사라지면 빨강(첫 포커스는 [취소] — 버리는 일이 든 창), 아니면 파랑. */
function applyDialog() {
  const s = lastStatus || {};
  const inputs = unsaved.names();
```

update.js — `applyDialog`:

바꾸기 전:
```js
            dirty.isDirty() && t("적용하지 않은 설정 변경은 사라집니다 — 남기려면 먼저 [설정 적용]을 누르세요."),
            t("받는 동안에는 '업데이트하는 중' 카드에서 멈출 수 있습니다.")],
    confirm: t("지금 업데이트"),
    danger: dirty.isDirty(),
```
바꾼 뒤:
```js
            dirty.isDirty() && t("[설정 적용]을 누르지 않은 설정 변경은 사라집니다 — 남기려면 먼저 [설정 적용]을 누르세요."),
            inputs && t("저장하지 않은 입력({0})도 사라집니다 — 남기려면 먼저 저장하세요.", inputs),
            t("받는 동안에는 '업데이트하는 중' 카드에서 멈출 수 있습니다.")],
    confirm: t("지금 업데이트"),
    danger: dirty.isDirty() || Boolean(inputs),
```


- [ ] **Step 7: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_7_task7.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "페이지를 새로 읽으므로 저장하지 않은 입력({0})도 사라집니다 — 남기려면 [취소]를 누르고 먼저 저장하세요.",
    "ctx": "",
    "en": "The page reloads, so unsaved input ({0}) is lost too - to keep it, click [Cancel] and save it first."
  },
  {
    "ko": "언어를 바꾸면 페이지를 새로 읽습니다.",
    "ctx": "",
    "en": "Changing the language reloads the page."
  },
  {
    "ko": "[설정 적용]을 누르지 않은 설정 변경은 사라집니다 — 남기려면 [취소]를 누르고 먼저 [설정 적용]을 누르세요.",
    "ctx": "",
    "en": "Settings changes not applied with [Apply settings] are lost - to keep them, click [Cancel] and click [Apply settings] first."
  },
  {
    "ko": "저장하지 않은 입력이 있습니다 — 종료하면 사라집니다.",
    "ctx": "",
    "en": "You have input that is not saved - it will be lost when you quit."
  },
  {
    "ko": "저장하지 않은 입력({0})도 사라집니다 — 남기려면 먼저 저장하세요.",
    "ctx": "",
    "en": "Unsaved input ({0}) will be lost too - save it first to keep it."
  },
  {
    "ko": "[설정 적용]을 누르지 않은 설정 변경은 사라집니다 — 남기려면 먼저 [설정 적용]을 누르세요.",
    "ctx": "",
    "en": "Settings changes not applied with [Apply settings] will be lost - click [Apply settings] first to keep them."
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 `web: +6 −4`(6단계의 옛 문장 둘 — "페이지를 새로 읽으므로 저장하지 않은 다른 입력(기억 탭에서 쓰던 글 등)도 사라집니다."·언어 창의 한 줄 — 과 "남기려면 [취소]를 누르고 먼저 [설정 적용]을 누르세요.", [지금 업데이트] 창의 옛 설정 변경 줄 "적용하지 않은 설정 변경은 사라집니다 — …"을 지운다, 1680 → 1682개). 웹 종료 창의 영어는 네이티브 창과 같은 문장이어야 한다(웹 계약이 대조한다).

- [ ] **Step 8: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py tests/manager/test_manager_app.py tests/runtime/test_openmascotai.py -q -p no:cacheprovider`
Expected: PASS — `395 passed`(웹 계약 191·문구 게이트 12·관리 앱 143·네이티브 창 49)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검: Node 문법 검사 — `reload.js`·`main.js`·`tabs/character/profiles.js`·`tabs/sql.js`·`tabs/sql/browser.js`·`tabs/update.js`.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/context.py OpenMascotAI_Server/Core/manager/app.py OpenMascotAI_Server/Core/manager/routes/system.py OpenMascotAI_Server/openmascotai.py OpenMascotAI_Server/Ui/web/js/reload.js OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js OpenMascotAI_Server/Ui/web/js/tabs/sql.js OpenMascotAI_Server/Ui/web/js/tabs/sql/browser.js OpenMascotAI_Server/Ui/web/js/tabs/update.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py OpenMascotAI_Server/tests/manager/test_manager_app.py OpenMascotAI_Server/tests/runtime/test_openmascotai.py
git commit -m "feat(server,web): 닫거나 새로 읽을 때도 저장하지 않은 입력을 이름까지 — 떠날 때 경고, [프로그램 종료] 창, 네이티브 창 X 확인(POST /api/ui/dirty의 unsaved — CLOSE_TEXTS unsaved), 새로 읽는 창(변경 취소·언어·프로필 불러오기·백업에서 되돌리기·서버 설정 처음으로·설정 칸 저장 — reload.js reloadLossLines)과 [지금 업데이트] 창(설정 변경 줄도 같은 말로), [프로그램 종료]·[지금 업데이트] 창은 입력이 사라질 때도 빨강, 떠나기로 했으면 경고를 끈다(unsaved.release)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 8: 웹 — '바로 저장' 표시 마저(진단 로그 파일·'고급 설정 보기'), 저장 방식 문구 게이트

스펙 §5-2 "'바로 저장' 칸: 자동 시작 두 칸, 진단 로그 파일, 자동 백업 두 칸, '고급 설정 보기'" — 자동 시작(홈 '켜는 방법' 카드)과 자동 백업(데이터 탭)은 5c·5d에서 카드 제목 옆에 달았다. 남은 둘을 단다.

- 진단 로그 파일('기록·진단' 탭 System 로그 카드 머리의 체크 — 고급 전용 탭): 칸 바로 뒤에 같은 표시(`.save-badge` — 풍선 "누르는 즉시 저장됩니다 — [설정 적용]을 누르지 않아도 됩니다")를 칸과 한 덩어리(`span.save-pair` — 칸에 붙이고 다음 칸 '경고·오류만'과는 띄운다)로.
- '고급 설정 보기'(사이드바 맨 아래 버튼): 버튼 안 둘째 줄에(사이드바 폭 180px에 한 줄로는 안 들어간다 — `.view-toggle`에 `flex-wrap`, 표시는 스위치 뒤 글자 시작에 맞춘다). 버튼 이름은 '고급 설정 보기'로만 읽히게 표시는 `aria-hidden`(저장 방식은 버튼 풍선이 이미 말한다 — "… 누르면 바로 저장됩니다"). 기본 창(1280×860)에서 탭 목록이 굴리지 않고 다 보이는 것을 Task 9에서 본다(계획을 검증할 때 기본·고급 × 한국어·영어 모두 그랬다 — 검증 기록).
- 문구 게이트(`test_basic_view_copy.py`): 저장 방식의 웹 글을 통째로 보는 새 게이트(`main.js`·`reload.js` — `test_save_model_strings_have_no_dev_terms`), [설정 적용]을 막는 사유(`tabs/llm.js` `validateConfig` 조각), 서버의 미리 듣기 파일 둘(`tts_preview.py`·`routes/tts.py` — 통째로), `config_service.py`의 목소리 파일 사유·API 키 칸 문구(고르기 목록 — 나머지는 고급 칸 이름표·고급 '외부 서비스 세부' 사유라 고르지 않는다). 저장하지 않은 입력의 이름(기억·캐릭터 탭 모듈)·[설정 적용]과 떠나기 창 글(창 글 게이트)·상태 카드(홈 게이트)·목소리 탭 줄 경고(`ref_audio.js`·`preview.js` — 목소리 탭 게이트)는 이미 다른 게이트가 본다. 새 게이트는 처음부터 통과한다(이 계획의 글이 이미 지킨다 — 앞으로 바뀔 때 막는 울타리).

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/logs/diag_log.js` (머리 주석, `toggleHtml`)
- Modify: `OpenMascotAI_Server/Ui/web/index.html` (`#view-btn`과 그 주석)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (`.view-toggle` 둘째 줄, `.save-pair`)
- Modify: `OpenMascotAI_Server/Ui/web/js/view.js` (머리 주석)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`, `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`test_web_ui_static.py` 끝에 '바로 저장' 표시 계약을, `test_basic_view_copy.py`에 게이트 목록과 새 게이트를 더한다:

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_instant_save_badges_on_every_instant_save_field():
    """계획 7 Task 8 — 스펙 2026-10-13 control-panel-ui §5-2: '바로 저장' 칸(자동 시작 두 칸·진단 로그 파일·자동 백업 두 칸·'고급 설정 보기')에는
    '바로 저장' 표시가 있다. 자동 시작·자동 백업은 카드 제목 옆(5c·5d), 진단 로그 파일은 그 칸 바로 뒤(칸과 한 덩어리 — 옆 칸과 떨어져 보이게),
    '고급 설정 보기'는 버튼 둘째 줄(사이드바 폭에 한 줄로는 안 들어간다 — 버튼 이름은 '고급 설정 보기'로만 읽히게 aria-hidden)."""
    badge = '<span class="save-badge" title="${t("누르는 즉시 저장됩니다 — [설정 적용]을 누르지 않아도 됩니다")}">${t("바로 저장")}</span>'
    for rel in ("tabs/monitoring/panel_prefs.js", "tabs/sql/auto_backup.js", "tabs/logs/diag_log.js"):
        assert badge in _read(rel), f"{rel}: '바로 저장' 표시 누락"
    toggle = _fn_body(_read("tabs/logs/diag_log.js"), "export function toggleHtml(")
    assert 'return `<span class="save-pair"><label id="mon-diag-log-label"' in toggle and "</span></span>`;\n}" in toggle, \
        "칸과 표시를 한 덩어리로"
    assert toggle.index("</label>") < toggle.index('class="save-badge"'), "칸 바로 뒤"
    html = _index_html()
    start = html.index('id="view-btn"')
    btn = html[start:html.index("</button>", start)]
    assert '고급 설정 보기<span class="save-badge" aria-hidden="true">바로 저장</span>' in btn
    css = _read_css("style.css")
    assert ".view-toggle { flex-wrap: wrap; row-gap: 4px; }" in css and ".view-toggle .save-badge { margin-left: 34px; }" in css
    assert ".save-pair { margin-right: 8px; }" in css and ".save-pair .save-badge { margin-left: 4px; }" in css
```


test_basic_view_copy.py — `BASIC_VIEW_FILES` — 미리 듣기 두 파일:

바꾸기 전:
```python
    "Core/manager/routes/maintenance.py": set(),
```
바꾼 뒤:
```python
    "Core/manager/routes/maintenance.py": set(),
    # 목소리 미리 듣기의 거절·실패 문구(계획 7 — 쉬운 말로 다시 썼고, 원문 사유는 tech로 '▸ 자세히'에만)
    "Core/manager/tts_preview.py": set(),
    "Core/manager/routes/tts.py": set(),
```

test_basic_view_copy.py — `BASIC_VIEW_ONLY` — `config_service.py`:

바꾸기 전:
```python
        "그 폴더를 열 수 없습니다 — 다른 폴더를 고르세요",
```
바꾼 뒤:
```python
        "그 폴더를 열 수 없습니다 — 다른 폴더를 고르세요",
    },
    # [설정 적용]이 막을 때·경고할 때 사이드바 알림·목소리 파일 줄에 나오는 문구(계획 7 — 목소리 파일 사유와 API 키 칸). 나머지는 고급 칸
    # 이름표(컨텍스트·GPU 레이어 등)와 고급 '외부 서비스 세부'(base_url) 사유라 고르지 않는다
    "Core/manager/config_service.py": {
        "'{0}' 목소리 파일: {1}", "알 수 없는 감정입니다", "저장 형식이 잘못됐습니다 — 이 줄을 기본으로 되돌린 뒤 다시 고르세요",
        "고를 수 없는 언어입니다 — 한국어·일본어·영어·중국어 중에서 고르세요", "파일을 고르지 않았습니다 — 파일을 고르거나 이 줄을 기본으로 되돌리세요",
        "파일을 찾지 못했습니다({0}) — 옮기거나 지웠다면 다시 고르세요", "wav 파일이 아닙니다({0}) — wav 파일을 고르세요",
        "파일을 읽지 못했습니다({0}) — 녹음 프로그램에서 wav로 다시 저장한 파일을 고르세요",
        "길이가 {0}초입니다 — {1}~{2}초 길이일 때 목소리가 가장 자연스럽습니다",
        "'그 파일에서 하는 말'이 비어 있습니다 — 그 파일에서 하는 말을 그대로 적으면 억양이 더 자연스럽습니다",
        "캐릭터 목소리 설정을 읽지 못했습니다 — 목소리·듣기 탭에서 목소리 파일을 다시 고른 뒤 [설정 적용]을 누르세요",
        "API 설정: API 키에 빈칸이나 줄바꿈이 들어 있습니다 — 키를 다시 붙여 넣으세요",
        "API 설정: 모델이 비어 있습니다 — [연결 확인]을 누른 뒤 모델을 고르세요",
```

test_basic_view_copy.py — `TAB_WEB_SLICES` — `validateConfig` 조각:

바꾸기 전:
```python
    ("tabs/asr.js", "function syncModelAvailability(", "function auxSlotsHtml("),
```
바꾼 뒤:
```python
    ("tabs/asr.js", "function syncModelAvailability(", "function auxSlotsHtml("),
    ("tabs/llm.js", "export function validateConfig(", "function resetSamplingDefaults("),   # [설정 적용]을 막는 사유(계획 7)
```

test_basic_view_copy.py 끝에 덧붙인다:

```python



# ── 저장 방식(스펙 2026-10-13 control-panel-ui §5-2 — 계획 7) — [설정 적용]·탭 점·떠날 때·새로 읽을 때의 글 ──────────────────────────
# main.js(설정 적용 결과·막힌 칸 알림과 창·탭 점 풍선·떠날 때와 종료 창)와 reload.js(새로 읽는 창의 '사라지는 것' 줄)는 통째로 본다.
# 저장하지 않은 입력의 이름(js/unsaved.js에 등록하는 글)은 그 탭 모듈(기억·캐릭터 — 위 CHARACTER_MEMORY_WEB_FILES)에 있다.
SAVE_MODEL_WEB_FILES = ("main.js", "reload.js")


def test_save_model_strings_have_no_dev_terms():
    """[설정 적용]·탭 점·저장하지 않은 입력·새로 읽기의 글(스펙 2026-10-13 control-panel-ui §5-2)에 금지어가 없다 — 한국어·영어."""
    problems = []
    for rel in SAVE_MODEL_WEB_FILES:
        scan = SCAN.scan_js(f"OpenMascotAI_Server/Ui/web/js/{rel}", (WEB_JS / rel).read_text(encoding="utf-8"))
        keys = sorted({key.ko for key in scan.keys})
        assert keys, f"{rel}: 고정 문구를 하나도 못 찾음 — 경로·추출 규칙 확인"
        problems += [p for k in keys for p in _check(f"web/{rel}", k)]
    assert not problems, "\n".join(problems)
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_basic_view_copy.py tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: FAIL — `1 failed, 204 passed` — 새 `test_instant_save_badges_on_every_instant_save_field`. 게이트 쪽(새 `test_save_model_strings_have_no_dev_terms`와 목록을 더한 두 게이트)은 처음부터 통과한다.

- [ ] **Step 3: `tabs/logs/diag_log.js` — 칸 바로 뒤 '바로 저장'**

diag_log.js — 머리 주석:

바꾸기 전:
```js
// 저장이 실패하면 체크를 되돌리고 사유를 알린다. 모니터링 탭(monitoring/panel_prefs.js)에서 옮겨 왔다(2단계).
// 부르는 곳: tabs/logs.js(toggleHtml을 System 로그 카드 머리에 넣고 init을 부른다).
// EN: "Diagnostic log file" toggle on the System log card — saves on click (no Apply, no restart); a failed save reverts it.
```
바꾼 뒤:
```js
// 저장이 실패하면 체크를 되돌리고 사유를 알린다. 모니터링 탭(monitoring/panel_prefs.js)에서 옮겨 왔다(2단계). 칸 바로 뒤에 '바로 저장'
// 표시(스펙 2026-10-13 control-panel-ui §5-2 — 계획 7)를 칸과 한 덩어리로 둔다 — 옆 칸('경고·오류만')과 떨어져 보이게.
// 부르는 곳: tabs/logs.js(toggleHtml을 System 로그 카드 머리에 넣고 init을 부른다).
// EN: "Diagnostic log file" toggle on the System log card — saves on click (no Apply, no restart; marked "Saves instantly");
//     a failed save reverts it.
```

diag_log.js — `toggleHtml`:

바꾸기 전:
```js
/** System 로그 카드 머리의 [진단 로그 파일] 칸. 고정 문구뿐(파일 경로는 init 뒤 title로). */
export function toggleHtml() {
  return `<label id="mon-diag-log-label" title="${t("System 로그를 data/logs/server.log 파일에도 남깁니다(1MB가 차면 새 파일로 넘기고 이전 파일은 세 개까지 둡니다). 대화 모델 로그는 빼지만 대화 조각이 섞일 수 있습니다. 바로 저장됩니다.")}"><input type="checkbox" id="mon-diag-log"> ${t("진단 로그 파일")}</label>`;
```
바꾼 뒤:
```js
/** System 로그 카드 머리의 [진단 로그 파일] 칸과 '바로 저장' 표시(한 덩어리 — span.save-pair: 칸과 붙이고 다음 칸과는 띄운다). 고정 문구뿐
 *  (파일 경로는 init 뒤 title로). */
export function toggleHtml() {
  return `<span class="save-pair"><label id="mon-diag-log-label" title="${t("System 로그를 data/logs/server.log 파일에도 남깁니다(1MB가 차면 새 파일로 넘기고 이전 파일은 세 개까지 둡니다). 대화 모델 로그는 빼지만 대화 조각이 섞일 수 있습니다. 바로 저장됩니다.")}"><input type="checkbox" id="mon-diag-log"> ${t("진단 로그 파일")}</label>
        <span class="save-badge" title="${t("누르는 즉시 저장됩니다 — [설정 적용]을 누르지 않아도 됩니다")}">${t("바로 저장")}</span></span>`;
```


- [ ] **Step 4: `index.html`·`style.css`·`view.js` — '고급 설정 보기' 둘째 줄과 표시 간격**

index.html — `#view-btn`과 그 주석:

바꾸기 전:
```html
      <!-- '고급 설정 보기'(js/view.js, 스펙 2026-10-13 control-panel-ui §7) — 누르는 즉시 저장. 켜면 data-level="advanced" 칸이 보인다 -->
      <button id="view-btn" class="view-toggle" type="button" aria-pressed="false"
              title="세부 조정·기록·진단 같은 고급 항목을 보이거나 숨깁니다. 누르면 바로 저장됩니다"><span class="view-switch" aria-hidden="true"></span>고급 설정 보기</button>
```
바꾼 뒤:
```html
      <!-- '고급 설정 보기'(js/view.js, 스펙 2026-10-13 control-panel-ui §7) — 누르는 즉시 저장. 켜면 data-level="advanced" 칸이 보인다.
           '바로 저장' 표시(§5-2)는 사이드바 폭에 한 줄로 안 들어가 버튼 둘째 줄 — 버튼 이름은 '고급 설정 보기'로만 읽히게 aria-hidden(저장 방식은
           풍선 도움말이 말한다) -->
      <button id="view-btn" class="view-toggle" type="button" aria-pressed="false"
              title="세부 조정·기록·진단 같은 고급 항목을 보이거나 숨깁니다. 누르면 바로 저장됩니다"><span class="view-switch" aria-hidden="true"></span>고급 설정 보기<span class="save-badge" aria-hidden="true">바로 저장</span></button>
```


style.css — '고급 설정 보기' — 둘째 줄의 '바로 저장':

바꾸기 전:
```css
.view-toggle.on .view-switch::after { left: 13px; background: #fff; }
```
바꾼 뒤:
```css
.view-toggle.on .view-switch::after { left: 13px; background: #fff; }
/* '고급 설정 보기'의 '바로 저장' 표시(index.html, 스펙 2026-10-13 control-panel-ui §5-2 — 계획 7) — 사이드바 폭(180px)에 한 줄로는 안 들어가
   둘째 줄에 둔다(줄 사이는 좁게, 스위치 뒤 글자 시작에 맞춘다) */
.view-toggle { flex-wrap: wrap; row-gap: 4px; }
.view-toggle .save-badge { margin-left: 34px; }
```

style.css — '바로 저장' 표시 — 새 `.save-pair`:

바꾸기 전:
```css
/* '바로 저장' 표시(공통 설계 §6-1 — [설정 적용] 없이 누르는 즉시 저장되는 칸 묶음, 홈 '켜는 방법' 카드) */
```
바꾼 뒤:
```css
/* '바로 저장' 표시(공통 설계 §6-1 — [설정 적용] 없이 누르는 즉시 저장되는 칸 묶음, 홈 '켜는 방법' 카드). 칸 하나 바로 뒤에 붙일 때(진단 로그
   파일 — tabs/logs/diag_log.js)는 .save-pair로 칸과 묶어 칸에 붙이고 다음 칸과는 띄운다 */
.save-pair { margin-right: 8px; }
.save-pair .save-badge { margin-left: 4px; }
```


view.js — 머리 주석:

바꾸기 전:
```js
// (data/ui_prefs.json)에 바로 저장한다(설정 적용과 무관 — '바로 저장'). 저장은 누른 순서대로 하나씩 하고, 실패하면 서버가
```
바꾼 뒤:
```js
// (data/ui_prefs.json)에 바로 저장한다(설정 적용과 무관 — 버튼 둘째 줄의 '바로 저장' 표시, index.html). 저장은 누른 순서대로 하나씩 하고, 실패하면 서버가
```


- [ ] **Step 5: 번역 표 확인(새 문구 없음)**

'바로 저장'과 그 풍선은 이미 표에 있다(5c). Run(저장소 루트, `PYTHONIOENCODING=utf-8`): `$PY scripts/i18n/i18n_scan.py sync` → 바뀌는 것 없음, `$PY scripts/i18n/i18n_scan.py missing web` → `[]`. `en.json`은 바뀌지 않는다(커밋에 넣지 않는다).

- [ ] **Step 6: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `205 passed`(웹 계약 192·문구 게이트 13)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검: Node 문법 검사 — `tabs/logs/diag_log.js`·`view.js`.

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/logs/diag_log.js OpenMascotAI_Server/Ui/web/index.html OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/js/view.js OpenMascotAI_Server/tests/manager/test_web_ui_static.py OpenMascotAI_Server/tests/manager/test_basic_view_copy.py
git commit -m "feat(web): '바로 저장' 표시를 마저 — 진단 로그 파일(칸 바로 뒤, 한 덩어리)·'고급 설정 보기'(버튼 둘째 줄, 이름은 그대로), 저장 방식 문구 게이트(main.js·reload.js 통째로, [설정 적용]을 막는 사유, 목소리 미리 듣기 서버 문구, 목소리 파일·API 키 칸 사유)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 9: 마무리 확인 — 넓은 테스트 한 번, 새 코드로 띄운 관리 패널에서 저장 방식 확인, 금지어 0건(커밋 없음)

- [ ] **Step 1: 넓은 테스트(이 계획에서 한 번)**

이 계획이 고친 서버 모듈을 부르는 테스트 폴더·파일만(서버 테스트 전체는 돌리지 않는다 — 작업 환경의 CPU 규칙):

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager tests/runtime/test_openmascotai.py tests/runtime/test_failure_diagnosis.py tests/runtime/test_secrets.py tests/llm/test_key_safety.py -q -p no:cacheprovider`
Expected: PASS — `1636 passed, 2 skipped`(기준 `1616 passed, 2 skipped` + 새 테스트 20)

Run(저장소 루트): `$PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider`
Expected: PASS — `135 passed, 1 skipped`

테스트가 저장소에 빈 폴더(`OpenMascotAI_Server/audio_files`·`temp_images`)를 만들면 `git status --short`에 보이지 않는지 확인한다(무시 목록에 있다 — 보이면 지운다).

- [ ] **Step 2: 확인용 관리 서버 띄우기(포트 3987)**

실제 관리 패널(`openmascotai.py`, 3990~4009)·다른 작업의 확인 서버(3980·3981·3986 등)와 겹치지 않게 **3987**을 쓴다. 먼저 비어 있는지 본다(PowerShell): `Get-NetTCPConnection -LocalPort 3987 -State Listen -ErrorAction SilentlyContinue` — 결과가 없어야 한다. 기동 점검을 끈 확인용 실행기를 저장소 밖(자기 스크래치 폴더)에 Write 도구로 만든다(6단계 Task 7의 것과 같고 기본 포트만 다르다). **끌 때는 띄울 때 받은 프로세스 번호(PID)만 쓴다** — 다른 작업도 같은 이름(`probe_run_manager.py`)의 실행기를 띄우므로 스크립트 이름으로 골라 끄면 남의 확인 서버까지 꺼진다.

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

- [ ] **Step 3: 브라우저로 저장 방식 확인(실제 데이터 — 저장하지 않는 동작만)**

개발자 도구(콘솔·네트워크)를 열어 둔다. **이 서버는 실제 데이터를 쓴다 — [설정 적용]·[저장]·[프로필로 저장]과 창의 하는 일 버튼은 누르지 않고, 키 칸에 키를 넣지 않는다**(작업 환경의 '안전·개인정보' — 저장하는 쪽은 계획을 검증할 때 스크래치 복사본에서 모든 POST·PUT·DELETE를 가짜로 답해 확인했다, 아래 검증 기록). 기억 탭은 실제 기억이 보이므로 열지 않는다. 주소창에 `?view=`·`?lang=`를 붙인 창은 '고급 설정 보기'·언어를 저장하지 않는다(검사용).

`http://127.0.0.1:3987/?view=simple&lang=ko`:
1. 사이드바 [설정 적용]이 흐리고 풍선 "바뀐 설정이 없습니다 — 서버만 다시 시작하려면 홈에서 [다시 시작]을 누르세요". Tab으로 가서 Enter → 아무 일 없고(네트워크에 `PUT /api/config` 없음) 포커스는 버튼에 남는다.
2. '고급 설정 보기' 버튼 안 둘째 줄에 '바로 저장'. 창이 1280×860 이상이면 사이드바 탭 목록이 굴리지 않고 다 보인다.
3. 대화 모델 탭 맨 위 카드에서 지금과 다른 처리 방식을 누른다 → 창이 뜨지 않고 미적용 표시(그 버튼의 "(미적용)"·대화 모델 탭 점·[설정 적용] "변경 있음")가 켜진다(외부 서비스인데 모델이 없으면 그 화면 맨 위 안내 카드). 원래 방식을 다시 누르면 표시가 꺼진다. 외부 서비스 화면의 '외부 서비스' 카드에 [키 저장]이 없고 키 칸 안내는 "키를 넣으면 [설정 적용] 때 저장됩니다".
4. 캐릭터 탭 '프로필 이름' 칸에 "시험"을 넣는다 → 캐릭터 탭 버튼에 점, 풍선 "저장하지 않은 입력이 있습니다". 사이드바 [홈]을 누른다 → 창 "저장하지 않은 입력을 두고 다른 탭으로 갈까요?"(목록 "저장하지 않은 것: 캐릭터 탭에 적던 프로필 이름", 버튼 [이 탭에 머물기]·[다른 탭으로 가기]) → [이 탭에 머물기] → 캐릭터 탭 그대로, 칸의 글 그대로.
5. 그대로 언어 버튼 → "언어를 바꿀까요?"(목록에 "페이지를 새로 읽으므로 저장하지 않은 입력(캐릭터 탭에 적던 프로필 이름)도 사라집니다 — …") → [취소]. [프로그램 종료] → "프로그램을 종료할까요?"(빨강·첫 포커스 [취소] — 입력이 사라진다, 목록에 "저장하지 않은 입력이 있습니다 — 종료하면 사라집니다."·"저장하지 않은 것: 캐릭터 탭에 적던 프로필 이름") → [취소]. 브라우저 탭을 닫으려 하면 브라우저의 떠날 때 경고가 뜬다 → 머문다.
6. '프로필 이름' 칸을 비운다 → 캐릭터 탭 점이 사라진다.
7. '고급 설정 보기'를 켠다(이 창은 `?view=` 지정이라 저장되지 않는다) → '기록·진단' 탭 System 로그 머리의 [진단 로그 파일] 바로 뒤에 '바로 저장'(체크는 누르지 않는다). 다시 끈다.

`http://127.0.0.1:3987/?view=simple&lang=en` — 같은 화면이 영어로(Saves instantly · Leave the unsaved input and go to another tab? · Stay on this tab · Go to the other tab · There is unsaved input · [Apply settings] 풍선 "Nothing has changed - to restart just the server, click [Restart] on Home").

브라우저 기본 창(주소가 찍힌 회색 창)은 떠날 때 경고 말고는 어디서도 뜨지 않는다. 콘솔에 빨간 오류가 없다.

- [ ] **Step 4: 금지어 0건 확인(수집기)**

Run(저장소 루트 — uv 경로는 작업 환경 참고. 이 PC의 크로미움(1243)과 맞는 playwright를 고정한다):
`uv run --quiet --offline --with "playwright==1.63.0" python scripts/ui/collect_panel.py --base-url http://127.0.0.1:3987 --out .superpowers/ui-audit/after-7.json`

Expected: 종료 코드 0 — 패널 전체 기본 보기(한국어·영어)에 금지어 0건(6단계 끝과 같다 — 수집기는 창을 열지 않는다, 창 글은 문구 게이트와 계획 검증의 브라우저 확인이 본다). 2(`수집 실패 (…)`)면 3987 서버가 떠 있고 첫 화면이 다 그려지는지 확인해 한 번 더, 그래도 2면 멈추고 그 줄을 보고한다.

- [ ] **Step 5: 관리 서버 끄기**

Step 2에서 적은 PID만 끈다(PowerShell): `Stop-Process -Id <Step 2의 PID> -Force -Confirm:$false`.
PID를 잃었으면 명령 줄에 **자기 스크래치 폴더 경로**와 `--port 3987`이 모두 든 프로세스만 확인한 뒤 그 번호를 끈다 — `Get-CimInstance Win32_Process -Filter "Name='python.exe'" | Where-Object { $_.CommandLine -like '*<스크래치 폴더>*probe_run_manager.py*--port*3987*' } | Select-Object ProcessId, CommandLine`. 스크립트 이름만으로 고르지 않는다.
그 뒤 `Get-NetTCPConnection -LocalPort 3987 -State Listen -ErrorAction SilentlyContinue` 결과가 없어야 한다.

---
## 이 계획에서 정한 것(스펙이 정하지 않은 부분)

이 계획은 사용자가 자는 동안 쓰였다 — 갈림길마다 추천안으로 정했고 아래에 모두 적었다(바꾸려면 그 Task 전에).

- **Task 나눔(9개)**: 서버의 키 자리(Task 1) → 웹의 키 칸(Task 2) → [설정 적용]·처리 방식·결과 줄(Task 3) → 숨은 고급 칸(Task 4) → 목소리 파일·미리 듣기 문구(Task 5) → 저장하지 않은 입력의 점·떠나기 창(Task 6) → 닫기·새로 읽기(Task 7) → '바로 저장'·게이트(Task 8) → 확인(Task 9, 커밋 없음). 10개를 넘지 않아 계획을 나누지 않았다.
- **API 키는 `PUT /api/config` 한 요청에**(가짜 키 `API_KEY`): 웹이 [설정 적용] 앞이나 뒤에 `PUT /api/llm/api-key`를 따로 부르면 둘 중 하나만 성공하는 경우가 생긴다(키만 저장되고 설정은 거부 등). 서버가 키 모양을 먼저 보고, 다른 검증을 모두 통과한 뒤에 저장한다 — 거부되는 요청은 키도 설정도 바꾸지 않는다. 키는 설정 스냅샷·DB가 아니라 5a 규칙대로 `data/secrets.json`에만(응답은 힌트만).
- **키 저장 자리 = 그 [설정 적용]이 저장하는 서비스**(머지한 `API_PRESET` — `openai_responses`는 `openai` 키): 칸에 넣은 뒤 서비스를 바꾸면 바꾼 서비스에 저장된다. 서비스를 바꿔도 칸의 글은 지우지 않는다(붙여 넣은 키를 잃지 않게 — 예전 [키 저장]도 칸을 지우지 않았다).
- **키는 재시작 없는 값**: 메인 서버가 요청마다 secrets.json을 읽으므로 `GET /api/config`의 `panel_only_keys`에 `API_KEY`를 싣는다 — 키만 넣고 [설정 적용]하면 "변경 있음 (재시작 없음)"이고 다시 시작을 묻지 않는다.
- **[연결 확인]은 넣은 키로, 저장하지 않는다**: 저장하기 전에 맞는 키인지 본다(스펙 §9-3 "API 키를 넣으면 미적용 표시가 켜지고 [설정 적용]이 활성"의 흐름 — 넣고 확인하고 적용). 모양이 틀린 키는 보내지 않는다(`key_format`).
- **저장 결과를 키 칸에 다는 기준은 '보낸 값'**: main.js가 `collectAll()`을 한 번만 불러 그 값을 `PUT`과 탭의 `onSaved(result, sent)`에 함께 쓴다 — 기다리는 사이 칸에 새로 넣은 글은 지우지 않는다(5a의 늦은 답 규칙).
- **[설정 적용]의 '누를 수 없음'은 `aria-disabled`**(`busy.js`의 `setBusy`·`setBlocked`, `disabled` 아님): 포커스가 버튼에 남고 화면 낭독기는 "사용할 수 없음"으로 읽는다. 바쁨(저장·다시 시작 중)과 막힘(바뀐 것 없음)을 따로 단다. 막힘 풍선이 홈 [다시 시작]을 가리킨다(스펙 "재시작은 홈의 [다시 시작]").
- **처리 방식은 폼만, 결과는 [설정 적용]의 창 하나**: 처리 방식이 바뀌었으면 `modeDialog`가 다시 시작 여부까지 말하므로 `restartDialog`를 또 띄우지 않는다(두 번 묻지 않는다). 버튼은 [설정 적용]의 일 — [저장]·[저장하고 다시 시작]. 창이 열린 동안 서버가 켜지거나 꺼지면 저장하지 않는다(6단계 규칙 그대로 — 알림은 다시 누를 버튼 [설정 적용]을 말한다, 6단계 검토 결정과 같은 꼴). 모델 없이 외부 서비스를 고른 첫 전환은 그 화면 맨 위 안내 카드만 켠다(예전의 탭 이동·알림은 그 카드가 이미 대화 모델 탭에 있어 없앴다).
- **처리 방식 창의 다시 시작 줄은 6단계 최종 검토 그대로**: `13dd19f4`가 다시 시작을 묻는 창 모두에 단 "저장하면 서버를 다시 시작합니다."와 공용 줄 `restartCostText(mode)`(끊기는 것·걸리는 시간 — 바꿀 처리 방식 기준)를 그대로 쓴다. 이 계획은 제목("…처리하도록 저장할까요?")·버튼([저장하고 다시 시작]·[저장])·이 컴퓨터 쪽 본문 한 줄과 다시 보기 알림만 바꾼다.
- **다시 누를 틈**(6단계 검토가 저장 방식 단계로 넘긴 것 — 누른 뒤 상태 프레임이 오기 전에 또 누를 수 있는가): [설정 적용]은 저장하는 동안 바쁨이고, 저장이 끝나면 기준선을 다시 잡아 바뀐 것이 없으니 막힘이며, 다시 시작하는 동안(`restarting`)은 처리기가 무시한다 — 상태 프레임을 기다리는 사이에도 다시 누를 틈이 없다. 다른 버튼(홈의 [다시 시작] 등)의 같은 틈은 '하지 않는 것'.
- **외부 서비스인데 모델이 없으면 창보다 먼저 막는다**: 창에 동의한 뒤 서버 400을 보지 않게. 사유는 할 일로만("[연결 확인]을 누른 뒤 외부 서비스의 모델을 고르세요") — 알림 앞머리 "설정을 적용하지 않았습니다 — "와 대시가 겹치지 않게.
- **숨은 고급 칸은 묻고 켠다**(저절로 켜지 않는다): '고급 설정 보기'는 누르는 즉시 저장되는 값이라(2단계 재검증 결정 — "켜면 저장까지 되므로") 창이 그 사실과 끄는 길을 말한다. 이름은 숨긴 값 알림과 같은 `NOTICE_NAMES`(같은 칸을 두 곳이 다른 이름으로 부르지 않게). 다른 처리 방식 화면의 칸은 켜도 보이지 않아 묻지 않고 그 화면 이름을 알림에 붙인다.
- **결과 줄**: "설정을 저장했습니다 — …"(합니다체), 실패 "설정을 저장하지 못했습니다: {사유}", 서버 경고 "확인할 것: {경고}"(사이드바 알림에서 저장 줄과 " · "로 잇는다 — 경고가 성공에 묻히지 않게, 5a 규칙 그대로).
- **목소리 파일 사유**: 감정 이름과 파일 이름만, 감정 키는 `args[2]`로만(웹은 한국어 원문을 정규식으로 파싱하던 길을 버린다 — 템플릿 없는 응답은 줄에 달지 않고 사이드바 알림만). 저장 때 사유에는 남은 기술 원문이 없어 `tech`를 싣지 않는다. 미리 듣기 거절은 받은 경로·옛 규칙 문장을 `tech`로('▸ 자세히').
- **저장하지 않은 입력은 등록부로**(`js/unsaved.js`): main.js는 탭 모듈을 import하지 않는다는 의존 규칙을 지키려고 탭이 판정 함수를 등록한다(dirty.js처럼 입력 이벤트 + 1초 폴링). 세는 것은 셋 — 기억 메모, 고치던 기억(내용·분류가 원래와 다를 때만), 적던 프로필 이름. 대화 이름 바꾸기는 6단계에서 패널 안 입력 창이 되어 세지 않는다(창이 열린 동안 탭을 옮길 수 없고, 창을 닫으면 버리는 것이 그 창의 뜻). 개발자 도구의 표 칸 편집도 세지 않는다(고급 — 스펙 §5-3 "셀 편집 저장 방식(Enter 즉시 저장)은 그대로").
- **탭 점은 하나**: 설정 변경과 저장하지 않은 입력을 같은 점으로(사이드바가 좁다), 무엇인지는 풍선. [설정 적용] 풍선의 "바뀐 탭"은 설정만.
- **떠나기 창**: 사이드바 탭 버튼으로 떠날 때만, 떠날 때마다 묻는다. 빨강이 아니다(옮겨도 그 탭에 글이 남는다 — 잃는 것이 없다). 프로그램이 옮기는 길(바로 가기·새로 읽은 뒤 복귀·막힌 칸으로)은 묻지 않는다 — 사용자가 고른 이동이 아니거나 그 자체가 할 일을 보여 주는 길이다.
- **닫기·새로 읽기**: 웹 창은 이름까지, 네이티브 창 X는 이름 없이 한 줄(파이썬은 폼을 모른다 — 번역된 이름을 서버에 보내 두지 않는다). `POST /api/ui/dirty`는 두 값 모두 `true`만 켜고 빠진 값은 끈다(한쪽만 보내는 옛 페이지가 다른 쪽을 켜 둔 채 남기지 않게). 새로 읽는 창의 '사라지는 것' 줄은 `reload.js` 한 곳에(같은 글 — 6단계의 `dirtyLossNote`·창마다 쓰던 줄을 모았다). 언어 창은 입력만 있어도 묻는다(새로 읽으면 사라진다). [지금 업데이트] 창은 새로 읽기가 아니라 패널이 다시 뜨는 일이라 따로 한 줄. 떠나기로 했으면(새로 읽기·종료) `unsaved.release()`로 브라우저 경고를 끈다(창이 이미 말했다).
- **[지금 업데이트]·[프로그램 종료] 창의 빨강을 넓힌다**: 6단계 검토(`cb732c8a` — [지금 업데이트], `13dd19f4` — [프로그램 종료], 사용자 대신 정한 결정)가 "적용하지 않은 설정 변경이 사라질 때만 빨강(첫 포커스는 [취소] — 버리는 일이 든 창)"으로 정했다 — 저장하지 않은 입력이 사라질 때도 같은 까닭이라 `danger: dirty.isDirty() || Boolean(inputs)`·`danger: dirty.isDirty() || unsaved.any()`(그 검토 테스트도 함께 고친다). 새로 읽는 창들은 이미 늘 빨강이다.
- **같은 사실은 같은 말로**(6단계 검토가 저장 방식 단계로 넘긴 것 — [지금 업데이트] 창과 새로 읽는 창의 말 맞추기): 사라지는 설정 변경은 어느 창에서나 "[설정 적용]을 누르지 않은 설정 변경" — [지금 업데이트] 창의 "적용하지 않은 설정 변경은 사라집니다 — …"를 "[설정 적용]을 누르지 않은 설정 변경은 사라집니다 — 남기려면 먼저 [설정 적용]을 누르세요."로(그 창은 [취소]를 부르지 않는다 — 6단계 검토 규칙). 종료 창·네이티브 창의 "적용하지 않은 설정 변경이 있습니다 — …"는 두 창이 같은 문장이어야 해 그대로 둔다.
- **창을 여는 곳 표의 실측 점검표**: 6단계 검토가 표 옆에 실측 점검표 자리(`DIALOG_CHECKLIST` — 6단계 계획 Task 7 Step 8)를 두었다. 이 계획이 더하는 두 창(숨은 고급 칸·떠나기)은 6단계 문서를 고치지 않고 표 위 주석에 이 계획의 실측 점검표('이 단계가 하지 않는 것'의 마지막 줄)를 적는다.
- **'프로필로 저장' 창은 그대로**: 6단계(검토 수정 `e6e7a84f` 포함) `saveAppliedDialog`가 이미 §5-2 마지막 줄을 말한다("…프로필에는 지금 적용된 설정이 저장되고, 고친 내용은 들어가지 않습니다."·"고친 내용까지 넣으려면 [취소]를 누르고 [설정 적용]을 누른 뒤 [프로필로 저장]을 다시 누르세요.").
- **'바로 저장' 표시 자리**: 진단 로그 파일은 카드 제목 옆이 아니라 칸 바로 뒤(그 카드의 다른 칸 — '경고·오류만'·[복사]·[비우기] — 은 저장하는 칸이 아니다), '고급 설정 보기'는 버튼 둘째 줄 + `aria-hidden`(버튼 이름이 "고급 설정 보기 바로 저장"으로 읽히지 않게 — 풍선이 저장 방식을 말한다).
- **문구 게이트**: `main.js`·`reload.js`를 통째로(이 계획의 새 글뿐 아니라 main.js에 남는 옛 글까지 — Task 8 뒤 번역 도구가 모으는 main.js 글 86개(옛 글 56·새 글 30)와 reload.js 글 2개가 모두 금지어 없이 통과한다), 서버는 미리 듣기 두 파일 통째로와 `config_service.py`의 고른 글만.
- **영어**: 6단계 검토 결정대로 "묻는 사이" = "while the question was open", 새 이름 Saves instantly(기존)·Stay on this tab·Go to the other tab·"Not saved: {0}"·"Leave the unsaved input and go to another tab?", 대시는 " - ".
- 확인용 관리 서버 포트는 **3987**(실제 패널 3990~4009, 다른 작업의 확인 서버 3980·3981·3986과 겹치지 않게), PowerShell `Start-Process -PassThru`로 띄우고 PID로만 끈다.

## 이 단계가 하지 않는 것(다음 단계·후속)

- **기능 최적화**(재시작 없는 반영 늘리기·설치기 등): 공통 설계 1단계 범위 밖 — 이 단계도 저장하는 때와 알리는 글만 바꾼다.
- **서버의 `PUT /api/llm/api-key`**(예전 [키 저장]의 길): 웹은 더 부르지 않지만 라우트는 남긴다 — 다른 클라이언트·스크립트가 쓰는지 확인한 뒤 지울지 정한다(후속). `DELETE`([삭제])는 그대로 쓴다.
- **개발자 도구 표 칸 편집을 저장하지 않은 입력으로 세기**: 스펙 §5-3대로 Enter 즉시 저장 그대로(고급).
- **네이티브 창 X 확인에 입력 이름까지**: 파이썬은 이름을 모른다(웹 [프로그램 종료] 창은 이름까지 말한다).
- **다른 버튼의 다시 누를 틈**(6단계 검토 후속): [설정 적용] 말고 누른 뒤 상태 프레임이 올 때까지의 틈(홈의 [다시 시작]·[시작]·[중지] 등)은 이 단계에서 보지 않았다 — 저장 방식이 아니라 그 버튼들의 일이다.
- **저장하는 동안 고친 칸**: [설정 적용]이 끝나며 기준선을 다시 잡을 때 그사이 고친 값이 함께 '저장됨'으로 보이는 예전 규칙(5a)은 그대로다 — 저장하는 동안은 짧고, 다음 저장에서 다시 보낸다.
- **배치·홈의 후속**(저장 방식과 함께 적어 둔 것 가운데 화면 배치의 일 — 값이 든 접기 펼치기, 홈 '처음 설정'에서 빈 칸으로 바로 가기): 이 단계의 범위(저장 시점과 그 알림) 밖.
- **풍선(title) 글의 문구 게이트**: 예전과 같이 수집기·게이트가 보지 않는다(새 풍선 셋 — 막힌 [설정 적용]·탭 점 둘 — 은 금지어 없이 썼다: 계획 검증의 브라우저 확인이 모은 글에 넣어 한국어·영어로 봤다).
- **설명서(덩어리 3)**: [키 저장]·처리 방식 전환·[설정 적용]이 흐려지는 것·탭 점·떠나기 창·'바로 저장' 표시를 그린 그림과 글(`docs/manual/{ko,en}/server/*.md`), `SHOTLIST.md` — **설명서를 고치기 전에는 배포하지 않는다.**
- **실측 점검표(사용자)**: 실제 pywebview(WebView2) 창에서 — 키를 넣고 [설정 적용](힌트·대화 동작, 다른 서비스로 바꾼 뒤 저장), 처리 방식을 바꾸고 [설정 적용](켜진 서버 — [저장하고 다시 시작], 꺼진 서버 — [저장]), 숨은 고급 칸 창([켜고 그 칸으로 가기] 뒤 포커스), 미리 듣기 실패의 '▸ 자세히', 메모를 쓰다 다른 탭·창 X(네이티브 확인에 새 줄)·[프로그램 종료]·언어, 화면 낭독기(NVDA)가 막힌 [설정 적용]을 "사용할 수 없음"으로 읽는지와 탭 점 풍선.

## 계획 검증 기록(2026-10-16)

- **기준**: HEAD `13dd19f4`(6단계 Task 7 `e96a20f9` + 검토 수정 `a670d70c` Task 1·2, `e6e7a84f` Task 3·4, `cb732c8a` Task 5·6·7 + 마무리 `4ef514e0` + 문서 `62db81be` + 최종 검토 `13dd19f4`)의 `git archive` 복사본 — 웹 계약 184·기본 화면 문구 게이트 12·번역 게이트 44·`tests/runtime/test_openmascotai.py` 48·`tests/manager/test_manager_app.py` 142·`scripts/i18n`·`scripts/ui` 135 + 1 건너뜀, 웹 번역 표 1665개, Task 9의 넓은 묶음 `1616 passed, 2 skipped`(`cb732c8a`에서 실패하던 `tests/manager/test_db_service.py`의 둘은 `13dd19f4`가 고쳤다 — 빼지 않는다).
- **기준을 세 번 옮겼다**: 이 계획은 처음 6단계 끝 `e96a20f9`를 기준으로 썼고 그 기준에서 끝까지 검증했다(편집 205곳 재생·빨강/초록·Node 검사·Task마다 브라우저 확인 여덟 번 모두 통과·수집기 532개 금지어 0). 쓰는 동안 6단계 커밋이 들어와 기준을 `e6e7a84f`(재생 통과)로, `cb732c8a`(재생·빨강/초록·Node 통과, 브라우저 확인은 Task 5까지)로, 다시 `13dd19f4`로 옮기고 겹친 곳을 실제 글로 맞췄다 — 아래 '6단계 커밋과 겹친 곳'. 아래 기록은 모두 마지막 기준 `13dd19f4`의 것이다.
- **코드를 먼저 쓰고 계획을 그 차이에서 만들었다**: 스크래치 git 저장소에 Task마다 커밋하며 코드를 쓰고(`t0` = 기준, `t1`~`t8`), 계획의 편집은 그 커밋 차이에서 만들었다(같은 파일의 편집은 위에서 아래로, '바꾸기 전'은 그 시점에 정확히 한 번 나올 때까지 앞뒤 줄을 붙이고 빈 줄로 시작하거나 끝나지 않게 했다. 파일 끝에 붙는 것은 덧붙이기, 새 파일은 `js/unsaved.js` 하나, 통째로 다시 쓰는 파일은 없다, 번역 표는 도구로).
- **재생**(`verify_plan.py --node --redfull`, 기준 복사본): 편집 210곳·새 파일 1·덧붙이기 13·번역 7번 — 편집은 모두 그 시점에 줄 단위로 정확히 한 번 나왔고 '바꾸기 전'·'바꾼 뒤'에 `\u`가 든 줄은 없다. 빨간 단계는 적힌 수만큼 실패하고 파일 전체를 돌려도 실패하는 테스트가 같다 — Task 1 `9 failed, 220 passed`, Task 2 `6 failed, 179 passed`, Task 3 `10 failed, 177 passed`, Task 4 `3 failed, 185 passed`, Task 5 `13 failed, 469 passed, 1 skipped`, Task 6 `3 failed, 187 passed`, Task 7 `8 failed, 375 passed`, Task 8 `1 failed, 204 passed`(이름은 각 Task의 Step 2). 초록 단계 통과 — Task 1 `328 passed`, 웹 계약 184 → 185 → 187 → 188 → 189 → 190 → 191 → 192, 문구 게이트 12 → 13, 관리 앱 142 → 143, 네이티브 창 48 → 49, 번역 게이트 44(매 Task, `missing web` = `[]`, `sync`는 `web: +4 −2`·`+6 −10`·`+14 −17`·`+6 −0`·`+26 −22`·`+10 −0`·`+6 −4`, 웹 번역 표 1665 → 1667 → 1663 → 1660 → 1666 → 1670 → 1680 → 1682개 — Task 8은 새 문구 없음). Task마다 고친 JS의 Node ESM 문법 검사 통과(28개 파일). Task 9의 넓은 묶음 `1636 passed, 2 skipped`, `scripts/i18n`·`scripts/ui` `135 passed, 1 skipped`. 끝 상태는 스크래치 저장소의 Task 8 커밋과 파일 단위로 같다(`diff -r`). 새 문구 72개(한국어·영어 모두 한 줄에 대시가 많아야 하나).
- **실제 저장소**: 이 계획을 마칠 때 HEAD는 `13dd19f4`(기준과 같다), 작업 트리에는 추적하지 않는 `result.json`(과 이 계획 문서)뿐이었다.
- **6단계 커밋과 겹친 곳**(이 계획을 옮기며 실제 글로 맞춘 곳 — 6단계 쪽이 이 자리를 또 고치면 여기부터 본다): `tabs/llm/api_view.js` 머리 주석의 키 저장/삭제 줄·`deleteKey` 주석(`e6e7a84f` — [삭제] 바쁨, 같은 키를 쓰는 서비스), `main.js`의 처리 방식 전환 처리(`a670d70c` — 다시 누를 버튼 이름을 말하는 알림: Task 3이 그 창과 함께 없앤다)·import 줄(`restart_cost.js`), `main.js` `modeDialog`의 다시 시작 줄과 위 주석(`13dd19f4` — 공용 `restartCostText(mode)`: Task 3은 그 줄을 그대로 두고 제목·버튼·이 컴퓨터 쪽 본문만 바꾼다)과 그 창 글을 고정한 `test_main_and_home_confirms_are_panel_dialogs`, [변경 취소] 표시 줄을 고정한 `test_chat_model_tab_dialogs_and_merged_model_delete_confirm`(`13dd19f4` — Task 3이 바쁨 이름을 `busy`로), `exitDialog`의 빨강과 그 테스트(`13dd19f4` — 적용하지 않은 설정 변경이 사라질 때만: Task 7이 저장하지 않은 입력까지 넓힌다), `busy.js` 머리 주석의 부르는 곳(`e6e7a84f`), 웹 계약의 `test_main_and_home_recheck_after_the_dialog`(처리 방식 알림·카드 버튼 이름)·`test_exit_dialog_lines_match_the_native_close_confirm_in_both_languages`(`a670d70c` — Task 7이 넷째 사유를 넣는다)·`DIALOG_SITES` 표와 그 위 주석(`cb732c8a` — 합계 단언이 표로 옮겼다, `DIALOG_CHECKLIST`), `tabs/sql.js` `resetSettingsDialog` 주석과 줄 차례 테스트(`cb732c8a`), `tabs/update.js` `applyDialog`의 주석과 빨강(`cb732c8a` — Task 7이 넓힌다), 문구 게이트 `BASIC_VIEW_ONLY`의 끝(`cb732c8a` — `routes/system.py` 줄 다음에 덧붙인다). 그 밖에 이 계획의 편집이 기대는 6단계 글: `main.js`의 `restartDialog`·`offerRestart`·[설정 적용]·[변경 취소]·언어·종료 처리와 `revertDialog`·`languageDialog`·`exitReasons`, `profiles.js`의 `saveAppliedDialog`(그대로 둔다)·`loadDialog`, `sql.js`의 `dirtyLossNote`·`restoreBackupDialog`, `sql/browser.js`의 `settingsCellDialog`와 그 조건, `memory.js`의 `renderGrid`·`loadNote`, 웹 계약의 창 테스트 넷(`test_main_and_home_confirms_are_panel_dialogs`·`test_character_and_memory_dialogs_say_what_goes_and_recheck`·`test_data_and_update_dialogs_say_what_goes_and_recheck`·`test_exit_button_confirms_what_would_be_lost_before_rebase`). `4ef514e0`(공용 `js/panel_window.js`)·`62db81be`(문서)는 이 계획의 편집과 겹치지 않는다.
- **Task마다 브라우저 확인**(`smoke_tasks.py` — 계획을 그 Task까지 다시 적용한 복사본마다 포트 3987에 관리 서버 하나·헤드리스 브라우저 하나, 새 데이터, 띄울 때 받은 PID로만 끄고 여덟 번 모두 끈 뒤 포트가 비었다. 확인은 누적이다. **모든 POST·PUT·DELETE는 브라우저 안에서 가짜로 답해 스크래치 서버에도 닿지 않았다**, 기억·프로필은 가짜 데이터):
  - Task 1·2(서버와 키 칸 — 화면만): 보기 둘 × 언어 둘에서 탭이 모두 열리고(10·10·11·11개) 실패 카드·페이지 오류·콘솔 오류·브라우저 기본 창 0.
  - Task 3(키는 [설정 적용]으로·넣은 키로 [연결 확인], [설정 적용]의 막힘과 바쁨 — 포커스가 버튼에 남는다, 처리 방식은 폼만 바뀌고 [설정 적용]이 창으로 묻는다 — 창이 열린 동안 서버가 켜지거나 꺼지면 저장하지 않는다, 켜진 서버에서는 "저장하면 서버를 다시 시작합니다."와 공용 걸리는 시간 줄): 106개 통과·실패 0.
  - Task 4(+ 숨은 고급 칸 창과 [켜고 그 칸으로 가기] 뒤 포커스): 130개 통과·실패 0.
  - Task 5(+ 미리 듣기 실패의 '▸ 자세히'·목소리 파일 줄 경고): 140개 통과·실패 0(콘솔 오류 넷은 일부러 가짜로 돌려준 400·502).
  - Task 6(+ 탭 점·떠나기 창·관리 서버에 알리기): 192개 통과·실패 0.
  - Task 7(+ 떠날 때 경고·[프로그램 종료]·언어·[변경 취소]·프로필 불러오기·[서버 설정 처음으로]·[지금 업데이트] 창의 이름과 빨강): 253개 통과·실패 0.
  - Task 8(+ '바로 저장' 표시·사이드바 배치, 수집기): 287개 통과·실패 0, 수집기 532개 금지어 0.
  - 확인이 모은 창 글·화면 글(Task 3의 84개 → Task 8의 212개)도 모두 금지어 0. 모든 Task에서 페이지 오류 0·브라우저 기본 창 0(떠날 때 경고만 뜬다)이고, 끈 뒤 포트 3987이 비었다. 확인 스크립트는 6단계 검토(`a670d70c`)가 문장 끝 부호가 없는 본문 줄 끝에 단 화면 낭독기용 '. '(화면에 안 보이는 글)를 빼고 보이는 글만 비교한다 — 그 표시가 떠나기 창 첫 줄("저장하지 않은 것: …")에 붙는지도 본다.
- **브라우저 확인이 잡아 고친 것**(계획에 반영): ① `llm.js` `onSaved(result, sent)`의 매개변수가 몸통 아래의 `const sent`와 겹쳐 부를 때 `ReferenceError`(TDZ) — 저장 뒤 기준선 다시 잡기·키 칸 비우기가 통째로 멈췄다(정적 계약 테스트·Node 문법 검사는 못 잡는다). 매개변수를 `sentAll`로 하고 그 꼴을 막는 단언을 Task 2 테스트에 넣었다. ② 모델 없는 외부 서비스의 막힘 알림이 "설정을 적용하지 않았습니다 — 외부 서비스의 모델을 고르지 않았습니다 — …"로 대시가 겹쳤다 — 사유를 할 일로만("[연결 확인]을 누른 뒤 외부 서비스의 모델을 고르세요"). ③ 진단 로그 파일의 '바로 저장'이 옆 칸('경고·오류만')과 같은 간격이라 어느 칸의 표시인지 흐렸다 — 칸과 한 덩어리(`.save-pair`)로 붙였다(화면 사진으로 확인).
- **다시 돌려 보는 도구**(검토용, 저장소 밖): 스크래치 `p7plan/` — `dev/`(Task별 커밋 `t0`~`t8`, `t0` = `13dd19f4`)·`patch_t1~8.py`(코드)·`patch_tN_tests.py`(테스트)·`fills/taskN.json`·`snippets/unsaved_t6.js`·`rebuild_all.py`·`gen_ops.py`(커밋 차이 → 편집)·`tmpl/`·`make_parts.py`·`build.py` → `plan_src.md`·`plan_final.md`, `verify_plan.py <plan_src.md> <base> <작업 폴더> [--upto=N] [--node] [--redfull] [--no-tests]`(`base/` = 기준 복사본), `red_probe.py`·`count_greens.py`·`sync_counts.py`·`new_strings.py`, 브라우저 `smoke_tasks.py <첫 Task> <끝 Task>`·`run_smoke7.py <트리> <이름> [--collect]`(포트 3987, PowerShell `Start-Process -PassThru`, PID로만 끄기)·`smoke_7.py`(`make_smoke7.py`가 `smoke_7_checks.py`로 만든다), 기준 옮기기 `rebase_base.sh`, 결과 `verify_full.log`·`smoke_tasks_summary.log`·`smoke_r1~8.*`·`collected_r8.json`·`shots_r1~8/`, 앞 기준의 기록은 `prev_e96/`(`e96a20f9`)·`base_prev_*`·`dev_prev_*`.
