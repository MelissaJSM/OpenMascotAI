# 관리 패널 사용자 중심 UI 8단계 — 마무리(스펙 §12) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 관리 패널 공사의 마지막 단계(스펙 `docs/superpowers/specs/2026-10-13-control-panel-ui-design.md` §12 "번역·수집기 완성·금지어 0건·캡처")를 끝낸다. (1) 기본 화면 글 수집기(`scripts/ui/collect_panel.py`)를 스펙 §9-1대로 완성한다 — 상태 다섯(평소·처음 설치·문제 발생·외부 서비스·받는 중)을 서버를 바꾸지 않고 응답 위에 덧씌우고, 다운로드 탭의 하위 화면·기본 접기·고르지 않은 선택지까지 모으며, 페이지가 보내는 쓰기 요청은 서버에 닿지 않게 브라우저 안에서 답한다. (2) 6·7단계 검토가 손으로 확인하던 패널 안 창과 저장 방식의 동작(두 번 누르기·모달 위 Esc·창을 연 Enter·거꾸로 겹친 창·파일 고르기의 두 번 누르기와 누르고 있는 Enter·바뀐 것이 없을 때의 [설정 적용]·저장하지 않은 입력을 두고 떠나기)을 저장소 안 브라우저 점검(`scripts/ui/check_panel_behavior.py`)으로 만든다. (3) 1~7단계 후속 목록(`.superpowers/ui-audit/followups.md`)에 남은 화면 수준의 결함·문구·접근성·주석·테스트 위생을 고친다 — 부팅 실패 카드의 엇갈린 안내와 '관리 서버', 새로 읽은 뒤 포커스가 body에서 시작함, 다시 시작하는 동안 0.4초 '꺼져 있습니다' 깜빡임, 아무도 부르지 않는 키 저장 경로와 캐릭터 앱까지 가는 옛 키 문구, 로그 카드 이름('서버 기록'·'대화 모델 기록'), 고급 칸 이름표와 숨긴 값 알림의 이름 불일치, 기본 화면 풍선 문구 게이트, 한 알림에 쌓이는 구분자, 누른 뒤의 틈(다시 시작 두 번·저장 중에 친 글·누르고 있던 Enter·첫 진행 줄 깜빡임), 그리고 공통 설계 §6-2("확인은 되돌릴 수 없는 동작에만")대로 되돌릴 수 있는 세 동작([저사양]·[원래대로]·컨셉 새로 만들기)의 확인 창을 없앤다(지우기 셋의 두 번 묻는 창은 그대로). 이 단계도 기능 최적화는 하지 않는다 — 화면에 보이는 글·포커스·누르기의 틈과 검사 도구만 바꾼다.

**Architecture:** 서버(Task 2·3·5·8·11) — `PUT /api/llm/api-key`를 없애고(7단계부터 [설정 적용]이 `PUT /api/config`로 키를 저장한다 — 웹·캐릭터 앱 모두 부르지 않는다, `DELETE`는 둔다) `GET /api/config`가 서비스마다 저장된 키의 힌트(`API_KEY_HINTS` — 읽기 전용, `PUT`이 버린다)를 싣는다. 캐릭터 앱 말풍선·홈 이유 줄까지 가는 키 문구(`Core/llm/*`·`supervisor_launch.py`)는 "관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요" 꼴(HTTP 번호 없음). 감독자(`supervisor.py`)는 다시 시작하는 정지·쉼 동안 `overall`을 "restarting"으로 두고 새 기동의 첫 부품 램프 때 내린다. 남은 서버 문구(컨셉 만들기 API 실패 분류·자동 시작 등록 실패·받을 줄 이름·합친 모델 실패)와 진단 묶음 README의 로그 이름. 웹 — 부팅·다시 연결·새로 읽기(`main.js` 실패 카드는 쉬운 한 줄과 '▸ 자세히', 한 탭의 한 부분만 실패하면 그 부분 이름, 새로 읽은 뒤 포커스는 누른 자리·카드 제목·지금 탭 버튼), 결과는 한 곳에(새 공용 `js/voice_file_notes.js` — 목소리 파일 경고는 줄에 달고 알림은 짧게, 미리 듣기 실패는 상태 줄에만), 이름·풍선(`hidden_values.js` `labelPlainNames`, `MODEL_TITLE`·`LORA_TITLE`), 누른 뒤의 틈(`panel_window.js` `holdEnterRepeats` — 창을 닫은 Enter의 반복을 버린다, 홈 [다시 시작] 바쁨, 데이터 탭 `refuseImport`, 기억 고치는 줄, 컨셉 첫 줄), 작은 접근성·모양(그래픽카드 막대·세그먼트 포커스·`#conn-banner`는 잠그지 않음·값이 든 접기·③의 빈 칸). 도구 — `scripts/i18n/i18n_scan.py`는 cp949 콘솔에서도 스스로 UTF-8로 찍고, `scripts/ui/terms.json`은 '관리 서버'를 금지어로(용어 사전의 '관리 패널'), 테스트 공용 진단 목록 `tests/diagnosis_rules.py`, 수집기 완성(Task 12)과 새 동작 점검기(Task 13). 스펙: §9(검증)·§12(순서 — 마무리), §5-1(창)·§5-2(저장 방식)·§6(서버 문구)·§2 표(로그 이름), 상위 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §5-3·§5-4·§6-2.

**Tech Stack:** 바닐라 ES 모듈 JS·HTML·CSS(빌드 없음), FastAPI(관리 서버 라우트), pytest(웹 정적 계약 `tests/manager/test_web_ui_static.py`·기본 화면 문구 게이트 `tests/manager/test_basic_view_copy.py`·서버 테스트), Python 단일 파일 도구(`scripts/i18n` 번역 도구·게이트, `scripts/ui` 금지어 검사기·수집기·새 동작 점검기 — 표준 라이브러리만, playwright는 실행할 때만 `uv run`), playwright(`uv run`, Task 14의 확인만).

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. **7단계 최종 검토 수정 `559b72ba`와 그 뒤 캐릭터 앱 C1·C2 커밋들(`9189d913`~`32624a91` — 클라이언트와 `scripts/ui/check_client_copy.py`·`client_copy_gate.json`·그 테스트, 관리 패널 쪽은 캐릭터 앱 화면 이름 `Ui/web/js/client_screens.js`와 그 테스트·번역 표)이 들어간 HEAD `32624a91`에서 시작한다.** 시작 전에 `git status --short`에 다른 일의 미커밋 변경이 없어야 한다(아직 커밋하지 않은 계획 문서 `?? docs/superpowers/plans/…`는 괜찮다 — 그 파일은 이 계획의 커밋에 넣지 않는다).
- 이 계획의 모든 '바꾸기 전' 글은 HEAD `32624a91`의 복사본에 Task 1부터 차례로 적용하며, 그 단계 시점에 파일 안에서 줄 단위로 정확히 한 번 나오는 것을 스크립트로 확인했다(아래 계획 검증 기록). **실행 전에 각 Task의 '바꾸기 전'을 실제 HEAD에서 한 번 더 확인하고, 맞지 않으면 짐작해 고치지 말고 그 자리의 실제 글을 보고 '바꾸기 전'만 실제 글로 맞춘다(바꾼 뒤의 뜻은 그대로 — 다른 커밋이 더한 줄은 살린다) — 판단이 서지 않으면 멈추고 보고한다.** 통째로 다시 쓰는 파일은 `scripts/ui/collect_panel.py`·`scripts/ui/test_collect_panel.py` 둘(Task 12 — 거의 모든 줄이 바뀐다, 앞 내용의 sha256을 적어 둔다), 새 파일은 `Ui/web/js/voice_file_notes.js`(Task 7)·`tests/diagnosis_rules.py`(Task 11)·`scripts/ui/check_panel_behavior.py`와 그 테스트(Task 13).
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY`). 셸의 `python`은 시스템 파이썬이라 pytest가 없다. pytest에는 늘 `-p no:cacheprovider`를 붙인다. 서버 테스트·웹 계약은 `OpenMascotAI_Server` 폴더에서, 번역 게이트(`scripts/i18n`)·`scripts/ui`는 저장소 루트에서 돌린다. 번역 도구는 Task 1이 끝나면 `PYTHONIOENCODING` 없이도 cp949 콘솔에서 죽지 않는다 — Task 1 전에는 `PYTHONIOENCODING=utf-8`을 주고 돌린다(PowerShell: `$env:PYTHONIOENCODING = "utf-8"`, Git Bash: 명령 앞에 `PYTHONIOENCODING=utf-8 `).
- 파일은 Edit(바꾸기 전 → 바꾼 뒤를 정확히 맞춰)·Write 도구로 고친다. **셸 heredoc으로 코드를 쓰지 않고, `$PY -`에 heredoc을 넘기지도 않는다** — 이 환경의 셸은 역슬래시를 바꿔 쓰고(`\\` → `\`), `cat`·`python -`이 표준 입력을 기다리며 끝나지 않는 일이 이 계획을 쓰는 중에도 두 번 있었다. 이 환경의 Write/Edit는 `\uXXXX` 이스케이프를 풀어 저장한 사고가 있었다 — 이 계획의 '바꾸기 전'·'바꾼 뒤'·새 코드에는 `\u`가 없다. JS·파이썬 글자열 안의 `\n`·`\\`와 정규식 `\w`·`\s`·`\(`·`\.`는 그대로 쓴다(풀리지 않는다). 채움 JSON도 한국어·기호를 글자 그대로 쓴다.
- '바꾸기 전'이 여러 줄이면 그 묶음 전체가 한 번에 맞아야 한다(Edit의 old_string). 같은 파일의 편집은 적힌 순서대로(위에서 아래로) 한다 — 뒤 편집의 '바꾸기 전'은 앞 편집이 끝난 글을 기준으로 정확히 한 번 나온다. 테스트 파일에 덧붙이는 블록은 그 파일 맨 끝에 붙인다(첫 줄의 빈 줄까지 그대로). 통째로 쓰는 파일(Task 12)은 Write로 쓰기 전에 지금 내용의 sha256이 적힌 값과 같은지 본다(`$PY -c "import hashlib,sys;print(hashlib.sha256(open(sys.argv[1],'rb').read()).hexdigest())" <파일>`) — 다르면 멈추고 보고한다.
- 웹 JS는 Node 없이 정적 계약 테스트로 지킨다(괄호 균형·상대 import 경로·이름 import). 커밋 전 자체 점검으로 고친 모듈의 문법을 playwright에 딸린 Node로 본다 — `"C:/Users/RPIO_DEV_EX/.conda/envs/ProjectHiyori_Server/Lib/site-packages/playwright/driver/node.exe" --input-type=module --check < 파일.js`(출력 없이 종료 코드 0이면 통과). `node --check 파일.js`는 형식 표시 없는 ES 모듈에서 깨진 파일도 0으로 끝나므로 쓰지 않는다. 문법 검사는 실행 중 오류를 못 잡는다 — Task 14의 브라우저 확인을 건너뛰지 않는다.
- 서버 규칙(`OpenMascotAI_Server/CLAUDE.md` 4번): 웹 JS의 새 한국어 문구는 `t()`로 감싸고, 모듈 최상위 상수로 두는 문구는 `// loc-key`. 서버의 새 화면 문구는 `ui_str`·`ui_fields`·`ui_text`로. 문구를 더하거나 지우는 Task는 커밋 전에 번역 표를 도구로 맞춘다 — 저장소 루트에서 `$PY scripts/i18n/i18n_scan.py sync` → 저장소 밖(스크래치 폴더)에 Write로 채움 JSON → `$PY scripts/i18n/i18n_scan.py fill web <파일>` → `$PY scripts/i18n/i18n_scan.py missing web`이 `[]`. `sync`는 코드에서 사라진 옛 문구를 표에서 지운다(− 숫자). `fill`은 이미 있는 줄의 영어도 바꾼다(Task 8의 영어 다듬기). 채움 파일은 `[{"ko", "ctx", "en"}]` 목록 모양(문맥 없는 줄은 `"ctx": ""`). 영어는 기존 이름과 맞춘다(Apply settings·Show advanced·Restore previous text·Low spec·Restore·Server log·Chat model log 등), 대시는 ` - `.
- 글 규칙(공통 설계 §5-4): 합니다체, 다시 시작을 권할 때는 대상을, 대괄호는 지금 화면에 있는 버튼 이름에만, 고급 전용을 가리킬 때는 "'고급 설정 보기'를 켜고 …", 모든 알림은 다음 할 일까지, 한 줄에 대시를 겹쳐 쓰지 않는다(이 계획의 새 문구 모두 대시는 많아야 하나 — 검증 기록), 기술 원문은 '▸ 자세히'(`tech`)에만. 용어(`scripts/ui/terms.json`): 서버·관리 패널('관리 서버'·'메인 서버'·'DB'는 기본 화면 글에 쓰지 않는다 — Task 6이 '관리 서버'를 규칙으로 막는다)·대화 기록·기억·캐릭터 앱·대화 모델·캐릭터 말투(LoRA)·접속 코드·그래픽카드. 탭 이름 홈·캐릭터·기억·대화 모델·목소리·듣기·다운로드·기기 연결·데이터·업데이트·정보·기록·진단.
- 창 규칙(6단계 그대로): 창은 `js/dialog.js`의 `confirmDialog`, 창 글은 이름이 …Dialog인 함수가 만들고, 답 바로 아래에 "창이 열린 동안" 주석과 함께 그사이 바뀌었을 수 있는 것을 다시 본다. 창을 여는 곳은 파일마다 수를 고정했다(`DIALOG_SITES` — 이 계획으로 `provider_mode.js` 2·`character.js` 1이 빠져 합계 37 → 34).
- CPU 사용을 낮게(이 PC의 멈춤 이력): Task마다 적힌 테스트 파일과 문구·번역 게이트만, 관리 서버 하나·헤드리스 브라우저 하나씩. 서버 테스트를 넓게 도는 것은 Task 14에서 한 번(전체 서버 테스트는 돌리지 않는다).
- Expected의 테스트 수는 기준(`32624a91`) 복사본에서 잰 값이다(웹 계약 `test_web_ui_static.py` 201 → Task 2 뒤 202 → Task 6 203 → 204 → 205 → 206 → 207 → Task 11 뒤 208, 기본 화면 문구 게이트 14 → Task 5 뒤 15 → Task 8 뒤 18 → Task 11 뒤 19, 번역 게이트 44 → Task 1 뒤 45, `scripts/ui` 106 + 1 건너뜀 → Task 6 뒤 109 → Task 12 뒤 146 + 2 건너뜀 → Task 13 뒤 190 + 2 건너뜀). **실제 HEAD에 다른 커밋이 더 들어와 테스트가 늘었으면 `passed` 수만 다를 수 있다 — `failed` 수와 실패하는 테스트 이름이 같으면 된다.**
- `git add`는 각 Task에 적은 파일만. 푸시하지 않는다. 커밋 메시지 끝 줄 `Co-Authored-By:`의 모델 이름(아래 예시는 `Claude Opus 5.5`)은 구현하는 모델의 이름으로 바꿔 쓴다.
- uv 경로: `C:/Users/RPIO_DEV_EX/AppData/Local/Microsoft/WinGet/Packages/astral-sh.uv_Microsoft.Winget.Source_8wekyb3d8bbwe/uv`(PATH에 없으면). 지금 uv가 고르는 최신 playwright는 이 PC에 깔린 크로미움(빌드 1243)과 맞지 않아 실행이 실패한다 — `--offline --with "playwright==1.63.0"`으로 고정한다(Task 14).
- 실제 관리 패널(`openmascotai.py`)은 3990~4009 포트를 쓴다 — 이 계획의 확인용 관리 서버는 **3986**에 PowerShell `Start-Process -PassThru`로 띄우고(Task 14), 끌 때는 받은 PID로 그 프로세스만 끈다 — 같은 이름의 실행기를 다른 작업도 띄우므로 스크립트 이름으로 골라 끄지 않는다. 수집기와 동작 점검기의 기본 주소도 3986이다(Task 12·13 — 쓰고 있는 관리 패널 3990이 아니다). PowerShell을 다른 프로그램에서 부를 때는 출력을 파이프로 받지 않는다 — `Start-Process`로 띄운 서버가 그 파이프를 물려받아 부른 쪽이 끝나지 않는다.
- **안전·개인정보**: 확인용 관리 서버(Task 14)는 이 PC의 실제 데이터(`OpenMascotAI_Server/data/` — 대화·기억·설정·API 키·백업)를 쓴다. **손으로 하는 확인에서는 [설정 적용]·[저장]·[프로필로 저장]과 창의 하는 일 버튼을 누르지 않고, 키 칸에 키를 넣지 않고, 기억 탭은 열지 않는다.** 수집기(Task 12)와 동작 점검기(Task 13)는 GET이 아닌 `/api/` 요청을 모두 브라우저 안에서 가짜로 답해 서버에 닿지 않게 하고(답한 요청을 센다), 파일 고르기 목록(`GET /api/browse`)도 가짜로 답한다 — 사용자 디스크를 나열하지 않는다. 결과 파일은 git이 추적하지 않는 `.superpowers/ui-audit/` 아래에 쓴다(로그 줄 같은 사용자 데이터가 섞일 수 있다).

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `scripts/i18n/i18n_scan.py` | cp949 콘솔에서도 스스로 UTF-8로 찍는다(`_utf8_stdout` — Task 1) |
| `scripts/ui/test_check_simple_view.py`·`scripts/ui/test_collect_panel.py` | 머리 주석의 실행 줄에서 로컬 사용자 경로를 뺀다(Task 1), '관리 서버' 규칙 테스트(Task 6), 수집기 테스트 통째로(Task 12) |
| `OpenMascotAI_Server/Core/manager/routes/llm_api.py`·`routes/config.py` | 키 저장 경로 `PUT /api/llm/api-key` 없앰, `GET /api/config`의 `API_KEY_HINTS`(Task 2), 머리 주석(Task 11) |
| `OpenMascotAI_Server/Core/llm/client.py`·`providers/anthropic_native.py`·`oneshot.py`·`openai_compat.py`·`openai_responses.py`·`Core/manager/supervisor_launch.py` | 캐릭터 앱·홈까지 가는 키 문구를 [설정 적용]까지(Task 2) |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js`·`tabs/monitoring/status_card.js` | 고른 서비스의 키 힌트를 바로(Task 2), 홈 이유 줄 문구(Task 2)·깜빡임 주석(Task 3) |
| `OpenMascotAI_Server/Core/manager/supervisor.py` | 다시 시작 동안 "restarting" 유지(Task 3) |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js`·`tabs/character.js` | [저사양]·[원래대로]·컨셉 새로 만들기의 확인 창 없앰(Task 4), 컨셉 첫 줄(Task 9), 값이 든 접기(Task 10) |
| `OpenMascotAI_Server/Core/manager/concept_gen.py`·`routes/maintenance.py`·`lora_merge_service.py`·`Core/LlamaCpp/backend_select.py`·`Core/speech/tts_launcher.py`·`tts_speed.py`·`Ui/web/js/tabs/llm/model_select.js` | 남은 서버 문구·합친 모델 알림(Task 5), 대화 모델 카드 풍선(Task 8) |
| `OpenMascotAI_Server/Ui/web/js/main.js`·`api.js`·`i18n.js`·`reload.js`·`view.js`·`tabs/logs.js`·`tabs/character/profiles.js` | 부팅 실패 카드·사유 없는 응답·새로 읽은 뒤 포커스·다시 연결(Task 6), [설정 적용] 알림(Task 7), 이름표 쉬운 이름 부르기(Task 8), 주석(Task 11) |
| `scripts/ui/terms.json` | '관리 서버'·'management server'를 금지어 규칙과 용어 사전에(Task 6) |
| `OpenMascotAI_Server/Ui/web/js/voice_file_notes.js` (새) | 목소리 파일 경고 알아보기·짧은 알림 줄(Task 7) |
| `OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter.js`·`tabs/ttsfilter/ref_audio.js`·`tabs/ttsfilter/preview.js` | 프로필을 불러온 뒤 경고를 줄에, 미리 듣기 결과는 상태 줄 한 곳(Task 7), 주석(Task 11) |
| `OpenMascotAI_Server/Ui/web/js/hidden_values.js`·`notice.js`·`tabs/logs/diag_log.js`·`tabs/monitoring.js`·`tabs/sql/chat_export.js`·`index.html`·`css/style.css`·`Core/manager/diag_bundle.py` | 로그 카드 이름·고급 칸 이름표의 쉬운 이름·홈 풍선·정보 탭 소개 줄·대화 내보내기 형식 이름(Task 8), 홈 [다시 시작](Task 9) |
| `OpenMascotAI_Server/Ui/web/js/panel_window.js`·`tabs/memory.js`·`tabs/sql.js` | 누르고 있던 Enter·저장 중 친 글·데이터 탭 거절 줄(Task 9), `#conn-banner`(Task 10) |
| `OpenMascotAI_Server/Ui/web/js/gpu_meter.js`·`tabs/logs/usage.js`·`tabs/devices/remote.js`·`tabs/monitoring/setup_card.js`·`dialog.js`·`modal.js`·`filepicker.js` | 작은 접근성·모양(Task 10) |
| `OpenMascotAI_Server/Core/llm/web_tools.py`·`Core/manager/downloads.py`·`registry.py`·`routes/vram.py`·`Ui/web/js/gpu_util.js`·`tabs/ttsfilter/aux_gpu.js`·`tabs/monitoring/diag_bundle.js`·`docs/superpowers/specs/2026-10-13-control-panel-ui-design.md` | 사실과 다른 주석·스펙 두 줄(Task 11) |
| `OpenMascotAI_Server/tests/diagnosis_rules.py` (새) | 테스트 공용 진단 목록(Task 11) |
| `scripts/ui/collect_panel.py` | 수집기 완성 — 읽기 전용 지킴이·상태 다섯·하위 화면·접기·선택지(Task 12, 통째로) |
| `scripts/ui/check_panel_behavior.py`·`scripts/ui/test_check_panel_behavior.py` (새) | 패널 안 창·저장 방식 동작 점검(Task 13) |
| `OpenMascotAI_Server/Ui/web/i18n/en.json` | 새 문구 영어(도구가 고친다) |
| `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`·`test_basic_view_copy.py`·서버 테스트들 | 매 Task — 바뀐 곳을 고정하던 기존 테스트도 새 꼴로 |

**후속 목록 → Task**(`.superpowers/ui-audit/followups.md`·`decisions-overnight.md`의 열린 항목 중 덩어리 2(캐릭터 앱)·덩어리 3(설명서)·사용자 결정·실측이 아닌 것 — 전체 대조는 맨 끝 '후속 목록 대조')

| 후속 항목 | Task |
|---|---|
| 번역 도구가 cp949 콘솔에서 '−'를 찍다 죽음, 테스트 머리 주석의 로컬 사용자 경로 | 1 |
| 아무도 부르지 않는 `PUT /api/llm/api-key`, 서비스별 키 있음 표시, `Core/llm`의 "API 키 미설정 — 대화 모델 탭에서 입력하세요" 류(캐릭터 앱 말풍선까지 간다) | 2 |
| 다시 시작의 정지 단계에 '꺼져 있습니다' 깜빡임(홈·캐릭터 탭) | 3 |
| 되돌릴 수 있는 세 동작의 확인 창(공통 설계 §6-2) — 사용자에게 알린 결정 | 4 |
| 컨셉 API 실패가 늘 "잠시 뒤 다시", 자동 시작 등록 실패 원문, 받을 줄의 옛 이름(llama.cpp (CUDA)·GptSoVits·FFmpeg), "[LoRA 합치기]" 알림 | 5 |
| 부팅 실패 카드의 엇갈린 안내와 '관리 서버', 사유 없는 응답의 "GET /api/… → 500", 한 부분만 실패해도 "이 탭" 과장, 새로 읽은 뒤 포커스 body, 언어 저장 실패 원문, 다시 연결 뒤 미적용 상태·다운로드 재동기, 부팅 전 로그 줄, `view.install` 두 번, 다른 창 문구 게이트의 '관리 서버' 규칙 | 6 |
| 긴 합친 알림의 구분자 쌓임(목소리 파일·프로필 불러오기 경고), 미리 듣기 결과가 두 곳에서 읽힘 | 7 |
| 로그 카드 이름·진단 묶음 README, `NOTICE_NAMES`와 고급 이름표 불일치, 풍선 문구 게이트(대화 모델 카드 풍선의 GGUF·이름 규칙), 홈 풍선의 "(없으면 주소)", 영어 "you got yourself"·행 삭제 안내의 대문자, 정보 탭 소개 줄이 배너를 되풀이 | 8 |
| 기억 고치는 줄 [저장] 뒤 친 글이 사라짐, 데이터 탭 거절 문장이 진행 줄을 덮음·파일 고르는 사이 서버가 켜지면 말없이 끝남, 홈 [다시 시작] 두 번, 컨셉 첫 줄이 즉시 거절에도 "불러오는 중…", 누르고 있던 Enter가 닫힌 창을 다시 엶 | 9 |
| 사용량 모르는 카드의 빈 막대, 켜진 세그먼트의 포커스 대비, `#mon-usage-range` 접근성, 다음 할 일 줄이 노란 경고 모양, 창이 열린 동안 `#conn-banner` inert, 값이 든 접기, 홈 ③에서 빈 칸으로 | 10 |
| 낡은 주석(옛 탭 이름·`detail.handled`·'notes만 읽는다'), 스펙의 `internal` 단계, 테스트 바늘 둘, 손으로 관리하는 래퍼 목록, 진단 규칙 목록 두 벌, 사실과 다른 테스트 주석, 진단 묶음의 어댑터 이름 | 11 |
| 수집기가 하위 화면·고르지 않은 선택지·가짜 상태를 보지 않음, 페이지의 쓰기 요청이 서버에 닿음 | 12 |
| 저장소 안 브라우저 점검(창 부품·두 번 누르기·모달 Esc·keypress·거꾸로 겹친 창·파일 고르기 두 번 누르기·누르고 있는 Enter·저장 방식) | 13 |
| 번역·수집기·금지어 0건·캡처(스펙 §12 마무리) | 14 |

---
### Task 1: 도구 — 번역 도구는 cp949 콘솔에서도 UTF-8로, 테스트 머리 주석의 로컬 경로 빼기

번역 도구(`scripts/i18n/i18n_scan.py`)는 이 PC의 한국어 Windows 콘솔(cp949)에서 `sync`가 클라 표를 저장한 뒤 '−'(빼기 기호)를 찍다 `UnicodeEncodeError`로 죽어 웹 표를 남기지 못했다 — 그동안 `PYTHONIOENCODING=utf-8`로 비켜 갔다(관리 패널 5a 구현자 메모). `main()`이 맨 먼저 표준 출력·오류를 UTF-8로 바꾼다(`scripts/ui/check_simple_view.py`의 `_utf8_stdout`와 같은 규칙 — 바꾸지 못해도 계속한다). 함께 `scripts/ui` 테스트 둘의 머리 주석에 적힌 로컬 사용자 경로(`C:/Users/RPIO_DEV_EX/…`)를 "conda ProjectLucia 환경의 파이썬"으로 바꾼다(공개 저장소 위생 — 2단계 후속).

**Files:**
- Modify: `scripts/i18n/i18n_scan.py` (머리 주석, 새 `_utf8_stdout`, `main`)
- Modify: `scripts/ui/test_check_simple_view.py`, `scripts/ui/test_collect_panel.py` (머리 주석 실행 줄)
- Test: `scripts/i18n/test_i18n_scan.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`main()`이 무엇을 읽거나 찍기 전에 콘솔을 UTF-8로 바꾸는지 본다 — `sys.stdout`을 cp949 스트림으로 바꿔 두고 `sync`를 부르되 저장소를 읽는 첫 함수(`scan_repo`)에서 멈춰, 그때 이미 UTF-8인지 본다.

test_i18n_scan.py 끝에 덧붙인다:

```python


def test_main_switches_a_cp949_console_to_utf8_first(monkeypatch):
    """한국어 Windows 콘솔(cp949)에서 sync가 '−'(빼기 기호)를 찍다 UnicodeEncodeError로 죽던 것 — 클라 표만 저장하고 웹 표는 남기지
    못했다(관리 패널 5a 구현자 메모, 그동안 PYTHONIOENCODING=utf-8로 비켜 갔다). main은 저장소를 읽기 전에 표준 출력을 UTF-8로 바꾼다."""
    import io
    import sys

    console = io.TextIOWrapper(io.BytesIO(), encoding="cp949")
    monkeypatch.setattr(sys, "stdout", console)

    class Stop(Exception):
        pass

    def stop():
        raise Stop

    monkeypatch.setattr(s, "scan_repo", stop)     # 바꾸는 때만 본다 — 저장소를 읽거나 표를 쓰지 않는다
    with pytest.raises(Stop):
        s.main(["sync"])
    assert console.encoding.replace("-", "").lower() == "utf8"
    print("web: +1 −2 → 3개")                     # cp949로는 '−'를 쓸 수 없다 — 바꾼 뒤에는 그대로 찍힌다
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(저장소 루트): `$PY -m pytest scripts/i18n/test_i18n_scan.py -q -p no:cacheprovider`
Expected: FAIL — `1 failed, 35 passed` — 새 `test_main_switches_a_cp949_console_to_utf8_first`.

- [ ] **Step 3: `i18n_scan.py` — 콘솔을 UTF-8로**

i18n_scan.py — 머리 주석:

바꾸기 전:
```python
# CLI 사용법: python scripts/i18n/i18n_scan.py --help
```
바꾼 뒤:
```python
# CLI 사용법: python scripts/i18n/i18n_scan.py --help
# 출력은 늘 UTF-8 — 한국어 Windows 콘솔(cp949)에서 '−'·'⏎' 같은 글자를 찍다 멈추지 않게 main이 맨 먼저 바꾼다(PYTHONIOENCODING 없이 된다).
```

i18n_scan.py — `main`:

바꾸기 전:
```python
def main(argv=None) -> int:
    import argparse
```
바꾼 뒤:
```python
def _utf8_stdout() -> None:
    """표준 출력·오류를 UTF-8로(못 쓰는 글자는 바꿔 찍는다) — 바꾸지 못해도 계속한다(scripts/ui/check_simple_view.py와 같은 규칙).
    한국어 Windows 콘솔(cp949)에서 sync가 클라 표를 저장한 뒤 '−'(빼기 기호)를 찍다 UnicodeEncodeError로 죽어 웹 표를 남기지 못했다
    (관리 패널 5a 구현자 메모 — 그동안 PYTHONIOENCODING=utf-8로 비켜 갔다)."""
    for stream in (sys.stdout, sys.stderr):
        try:
            stream.reconfigure(encoding="utf-8", errors="replace")
        except (AttributeError, ValueError, OSError):
            pass


def main(argv=None) -> int:
    import argparse
    _utf8_stdout()      # 무엇을 읽거나 찍기 전에 — argparse의 한국어 도움말·오류도 같은 콘솔로 나간다
```


- [ ] **Step 4: 테스트 머리 주석의 실행 줄**

test_check_simple_view.py — 머리 주석:

바꾸기 전:
```python
# 실행: (저장소 루트) C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe -m pytest scripts/ui -q
```
바꾼 뒤:
```python
# 실행: (저장소 루트, conda ProjectLucia 환경의 파이썬) python -m pytest scripts/ui -q
```


test_collect_panel.py — 머리 주석:

바꾸기 전:
```python
# 실행: (저장소 루트) C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe -m pytest scripts/ui -q
```
바꾼 뒤:
```python
# 실행: (저장소 루트, conda ProjectLucia 환경의 파이썬) python -m pytest scripts/ui -q
```


- [ ] **Step 5: 테스트가 통과하는지 확인**

Run(저장소 루트): `$PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider`
Expected: PASS — `151 passed, 1 skipped`(번역 게이트 45 = 44 + 새 1, `scripts/ui` 106 + 1 건너뜀)

자체 점검: 이 PC의 콘솔(PowerShell)에서 `PYTHONIOENCODING` 없이 `$PY scripts/i18n/i18n_scan.py sync`를 한 번 돌려 `client: +0 −0 → …개`·`web: +0 −0 → 1702개`가 끝까지 찍히는지 본다(바뀌는 것은 없다 — `git status --short`가 깨끗하다).

- [ ] **Step 6: 커밋**

```bash
git add scripts/i18n/i18n_scan.py scripts/i18n/test_i18n_scan.py scripts/ui/test_check_simple_view.py scripts/ui/test_collect_panel.py
git commit -m "fix(tools): 번역 도구는 cp949 콘솔에서도 스스로 UTF-8로 찍는다(PYTHONIOENCODING 없이 sync가 '−'에서 죽지 않음), scripts/ui 테스트 머리 주석의 로컬 사용자 경로를 뺀다

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 2: 서버·웹 — API 키 마무리: 안 쓰는 키 저장 경로 없앰, 서비스별 키 힌트, 키 문구는 [설정 적용]까지

7단계부터 [설정 적용]이 `PUT /api/config`로 키를 저장한다 — 예전 키 저장 경로 `PUT /api/llm/api-key`는 웹도 캐릭터 앱도 부르지 않는다(확인: `Ui/web/js`·`OpenMascotAI_Client`에 그 경로를 부르는 곳이 `DELETE`뿐). 남겨 두면 검증을 거치지 않는 두 번째 저장 길이라 없앤다(`DELETE /api/llm/api-key`는 그대로 — [삭제]가 쓴다). 함께:

- `GET /api/config`가 서비스마다 저장된 키의 힌트(`API_KEY_HINTS` — `{서비스: "••••abcd" 또는 ""}`, 읽기 전용 — `PUT`이 버린다)를 싣는다. 대화 모델 탭은 서비스를 바꾸면 그 서비스의 키 상태를 바로 보인다(예전에는 저장하지 않은 서비스로 바꾸면 늘 "키를 넣고 [설정 적용]을 누르면…"이었다 — 이미 키가 있어도).
- 캐릭터 앱 말풍선·홈 이유 줄까지 가는 키 문구(`Core/llm/client.py`·`providers/*`·`supervisor_launch.py` — `LLMUnauthorized`·`health`의 `detail`·감독자 힌트)를 할 일이 있는 쉬운 말로: "API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요", "외부 서비스가 API 키를 받아들이지 않았습니다 — 관리 패널의 대화 모델 탭에서 키를 다시 넣고 [설정 적용]을 누르세요", "API 키에 이 모델을 쓸 권한이 없습니다 — 관리 패널의 대화 모델 탭에서 키와 모델을 확인하세요", 로컬 엔진의 내부 키 거부는 "대화 엔진이 서버의 요청을 받아들이지 않았습니다 — 관리 패널 홈에서 [다시 시작]을 누르세요". 예전 "API 키 미설정 — 대화 모델 탭에서 입력하세요"는 캐릭터 앱 화면에서 어느 프로그램의 탭인지 몰랐고 [설정 적용] 단계가 없었으며, 거부 문구는 "HTTP 401" 같은 번호를 보였다(7단계 후속).
- 홈 이유 줄(`status_card.js` `REASON_KEY_MISSING` — 서버 힌트와 같은 원문으로 알아본다)도 같은 문장.

**Files:**
- Modify: `OpenMascotAI_Server/Core/manager/routes/llm_api.py` (머리 주석·import, `PUT /api/llm/api-key` 없앰, `llm_test` 위 주석)
- Modify: `OpenMascotAI_Server/Core/manager/routes/config.py` (`get_config` — `API_KEY_HINTS`, `put_config` — 읽기 전용 칸 버리기)
- Modify: `OpenMascotAI_Server/Core/llm/client.py`, `Core/llm/providers/anthropic_native.py`, `oneshot.py`, `openai_compat.py`, `openai_responses.py`, `Core/manager/supervisor_launch.py` (키 문구)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js` (`refreshKeyHint`), `Ui/web/js/tabs/monitoring/status_card.js` (`REASON_KEY_MISSING`)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_routes_llm_api.py`, `tests/llm/test_llm_handler_api_mode.py`, `tests/llm/test_providers_openai_compat.py`, `tests/manager/test_supervisor_api_mode.py`, `tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

옛 키 저장 경로를 쓰던 테스트를 `PUT /api/config`(7단계의 저장 길)로 옮기고, 옛 경로가 없는지(405)·서비스별 힌트·새 문구를 본다. 웹 계약은 고른 서비스의 힌트를 먼저 보는지(`test_key_hint_follows_the_picked_service`).

test_routes_llm_api.py — 머리:

바꾸기 전:
```python
"""/api/llm/* (스펙 §3-2·§7-2) — 프리셋 목록, 키 저장/삭제(스냅샷 마스킹), 연결 테스트.
```
바꾼 뒤:
```python
"""/api/llm/* (스펙 §3-2·§7-2) — 프리셋 목록, 키 삭제(스냅샷 마스킹 — 저장은 [설정 적용]의 PUT /api/config, 계획 7·8), 연결 테스트.
```

test_routes_llm_api.py — `test_api_key_put_delete_and_masked_in_config`:

바꾸기 전:
```python
def test_api_key_put_delete_and_masked_in_config(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/llm/api-key", json={"preset": "openai", "key": "sk-abcdefgh"})
    assert r.status_code == 200 and r.json() == {"ok": True, "preset": "openai", "hint": "••••efgh"}
```
바꾼 뒤:
```python
def test_api_key_delete_and_masked_in_config(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    assert c.put("/api/config", json={"API_PRESET": "openai", "API_KEY": "sk-abcdefgh"}).status_code == 200
```

test_routes_llm_api.py — `test_api_key_put_rejects_empty_and_bad_preset`:

바꾸기 전:
```python
def test_api_key_put_rejects_empty_and_bad_preset(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    assert c.put("/api/llm/api-key", json={"preset": "openai", "key": "  "}).status_code == 400
    assert c.put("/api/llm/api-key", json={"preset": "zzz", "key": "k"}).status_code == 400


def test_api_key_put_rejects_control_chars(tmp_path, monkeypatch):
    """개행이 든 키는 requests InvalidHeader 메시지에 키가 되비쳐 /api/llm/test 오류 문자열로 새나간다 — 400."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/llm/api-key", json={"preset": "openai", "key": "sk-a\nb"})
    assert r.status_code == 400 and "제어문자" in r.json()["detail"]
```
바꾼 뒤:
```python
def test_api_key_delete_rejects_a_bad_preset(tmp_path, monkeypatch):
    c = make_client(tmp_path, monkeypatch)
    assert c.delete("/api/llm/api-key?preset=zzz").status_code == 400


def test_config_put_rejects_a_key_with_control_chars(tmp_path, monkeypatch):
    """개행이 든 키는 requests InvalidHeader 메시지에 키가 되비쳐 /api/llm/test 오류 문자열로 새나간다 — 400(키도 설정도 그대로)."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"API_PRESET": "openai", "API_KEY": "sk-a\nb"})
    assert r.status_code == 400 and "sk-a" not in r.text
```

test_routes_llm_api.py — `test_api_key_routes_map_to_key_preset`:

바꾸기 전:
```python
    """openai_responses 프리셋의 키는 openai 키와 같은 자리(스펙 §2-2)."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/llm/api-key", json={"preset": "openai_responses", "key": "sk-shared1234"})
    assert r.status_code == 200 and r.json()["preset"] == "openai_responses"
    assert secrets.get_api_key("openai") == "sk-shared1234"
    server_config._apply({**server_config.snapshot(), "API_PRESET": "openai_responses"})
```
바꾼 뒤:
```python
    """openai_responses 프리셋의 키는 openai 키와 같은 자리(스펙 §2-2) — [설정 적용]으로 저장하고 [삭제]로 지운다."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/config", json={"API_PRESET": "openai_responses", "API_KEY": "sk-shared1234"})
    assert r.status_code == 200 and r.json()["api_key_saved"] is True
    assert secrets.get_api_key("openai") == "sk-shared1234"
```

test_routes_llm_api.py 끝에 덧붙인다:

```python


# ── 키 저장 길은 [설정 적용] 하나, 서비스별 키 힌트(계획 8) ─────────────────────────────────────────────────────
def test_the_old_key_save_route_is_gone(tmp_path, monkeypatch):
    """예전 [키 저장]의 길(PUT /api/llm/api-key)은 없다 — 웹은 계획 7부터 [설정 적용](PUT /api/config의 API_KEY)으로 저장하고, 캐릭터 앱·
    스크립트도 부르지 않는다. 같은 주소의 DELETE([삭제])는 그대로라 405 — 키는 저장되지 않는다."""
    c = make_client(tmp_path, monkeypatch)
    r = c.put("/api/llm/api-key", json={"preset": "openai", "key": "sk-abcdefgh"})
    assert r.status_code == 405 and secrets.has_api_key("openai") is False
    assert c.delete("/api/llm/api-key?preset=openai").status_code == 200


def test_config_lists_the_saved_key_hint_of_every_service(tmp_path, monkeypatch):
    """GET /api/config는 서비스마다 저장된 키의 힌트를 싣는다(API_KEY_HINTS — 없으면 "") — 대화 모델 탭이 아직 저장하지 않은 서비스를 골라도
    그 서비스에 키가 있는지 바로 보인다. 키 자리를 함께 쓰는 서비스(openai_responses → openai)는 같은 힌트, 키 원문은 싣지 않는다.
    읽기 전용이라 PUT에 섞여 와도 버린다."""
    c = make_client(tmp_path, monkeypatch)
    secrets.set_api_key("openai", "sk-abcdefgh")
    secrets.set_api_key("anthropic", "sk-ant-9876")
    body = c.get("/api/config")
    hints = body.json()["config"]["API_KEY_HINTS"]
    assert set(hints) == set(server_config.API_PRESETS)
    assert hints["openai"] == hints["openai_responses"] == "••••efgh" and hints["anthropic"] == "••••9876"
    assert hints["gemini"] == "" and hints["custom"] == ""
    assert "sk-abcdefgh" not in body.text and "sk-ant-9876" not in body.text
    r = c.put("/api/config", json={"API_KEY_HINTS": {"gemini": "••••x"}, "API_MODEL": "m"})
    assert r.status_code == 200 and "API_KEY_HINTS" not in server_config.snapshot()
    assert c.get("/api/config").json()["config"]["API_KEY_HINTS"]["gemini"] == ""
```


test_llm_handler_api_mode.py — `test_api_mode_without_key_raises_before_http`:

바꾸기 전:
```python
    with pytest.raises(base.LLMUnauthorized, match="API 키 미설정 — 대화 모델 탭에서 입력하세요") as excinfo:
        llm_handler._call_llama_server({"messages": []})
    assert calls == []
    # 문구는 ui_text 템플릿째 — exc_text·exc_tech를 거쳐도 받는 쪽(웹 tMeta)이 번역한다
    assert excinfo.value.args[0].i18n == {"tpl": "API 키 미설정 — 대화 모델 탭에서 입력하세요", "args": []}
```
바꾼 뒤:
```python
    with pytest.raises(base.LLMUnauthorized) as excinfo:
        llm_handler._call_llama_server({"messages": []})
    assert calls == []
    # 문구는 ui_text 템플릿째 — exc_text·exc_tech를 거쳐도 받는 쪽(웹 tMeta)이 번역한다. 캐릭터 앱 말풍선까지 가므로 어디서(관리 패널의
    # 대화 모델 탭) 무엇을 할지([설정 적용]까지 — 키는 [설정 적용] 때 저장된다, 계획 7·8)
    assert str(excinfo.value) == "API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요"
    assert excinfo.value.args[0].i18n == {"tpl": "API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요", "args": []}
```

test_llm_handler_api_mode.py — `test_unauthorized_message_by_mode`:

바꾸기 전:
```python
    with pytest.raises(base.LLMUnauthorized, match=r"llama-server가 내부 API 키를 거부했습니다\(HTTP 401\) — 서버를 재시작하세요") as excinfo:
        llm_handler._post_checked({"messages": []}, stream=False)
    assert excinfo.value.args[0].i18n == {"tpl": "llama-server가 내부 API 키를 거부했습니다(HTTP {0}) — 서버를 재시작하세요",
                                          "args": ["401"]}
    _api_mode(monkeypatch)
    _patch_post(monkeypatch, [_FakeResp(403)])
    with pytest.raises(base.LLMUnauthorized, match=r"API 키가 거부되었습니다\(HTTP 403\) — 대화 모델 탭에서 API 키를 확인하세요") as excinfo:
        llm_handler._post_checked({"messages": []}, stream=False)
    assert excinfo.value.args[0].i18n == {"tpl": "API 키가 거부되었습니다(HTTP {0}) — 대화 모델 탭에서 API 키를 확인하세요",
                                          "args": ["403"]}
```
바꾼 뒤:
```python
    with pytest.raises(base.LLMUnauthorized) as excinfo:
        llm_handler._post_checked({"messages": []}, stream=False)
    # 캐릭터 앱 말풍선까지 가는 글 — 엔진 이름·상태 번호 없이 할 일(계획 8)
    assert excinfo.value.args[0].i18n == {"tpl": "대화 엔진이 서버의 요청을 받아들이지 않았습니다 — 관리 패널 홈에서 [다시 시작]을 누르세요",
                                          "args": []}
    _api_mode(monkeypatch)
    _patch_post(monkeypatch, [_FakeResp(403)])
    with pytest.raises(base.LLMUnauthorized) as excinfo:
        llm_handler._post_checked({"messages": []}, stream=False)
    assert excinfo.value.args[0].i18n == {"tpl": "외부 서비스가 API 키를 받아들이지 않았습니다 — 관리 패널의 대화 모델 탭에서 키를 다시 넣고 [설정 적용]을 누르세요", "args": []}
    assert "HTTP" not in str(excinfo.value)
```


test_providers_openai_compat.py — `test_health_without_key_does_not_hit_network`:

바꾸기 전:
```python
    assert st["status"] == "unauthorized" and "미설정" in st["detail"]
```
바꾼 뒤:
```python
    assert st["status"] == "unauthorized" and st["detail"] == "API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요"     # 인자 없는 틀은 원문 그대로(웹이 원문으로 번역한다)
```


test_supervisor_api_mode.py — `test_start_llm_api_without_key_marks_error_but_continues`:

바꾸기 전:
```python
        assert "미설정" in sup.snapshot()["llm_backend"]["reason"]
        assert sup.snapshot()["llm_backend"]["reason_i18n"] == {"tpl": "API 키 미설정 — 대화 모델 탭에서 입력하세요", "args": []}
```
바꾼 뒤:
```python
        assert "저장돼 있지 않습니다" in sup.snapshot()["llm_backend"]["reason"]
        assert sup.snapshot()["llm_backend"]["reason_i18n"] == {"tpl": "API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요", "args": []}
```


test_web_ui_static.py — `test_home_status_card_crash_wording_reason_sentences_and_label`:

바꾸기 전:
```python
    for tpl in ('"API 키 미설정 — 대화 모델 탭에서 입력하세요"', '"API 키 거부(HTTP {0})"',
```
바꾼 뒤:
```python
    for tpl in ('"API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요"', '"API 키 거부(HTTP {0})"',
```

test_web_ui_static.py — `test_home_status_card_crash_wording_reason_sentences_and_label`:

바꾸기 전:
```python
    # 키 미설정은 '▸ 자세히'를 두지 않는다 — 원문("API 키 미설정 — …")이 쉬운 문장과 같은 말이다. 키 거부·주소 없음·연결 실패 원문은
```
바꾼 뒤:
```python
    # 키 미설정은 '▸ 자세히'를 두지 않는다 — 원문("API 키가 저장돼 있지 않습니다 — 관리 패널의 …")이 쉬운 문장과 같은 말이다. 키 거부·주소 없음·연결 실패 원문은
```

test_web_ui_static.py — `test_home_status_card_crash_wording_reason_sentences_and_label`:

바꾸기 전:
```python
    # 키 미설정도 다른 셋과 같은 꼴(무엇이 문제인지 — 어디서 무엇을 할지) — 서버 문구("API 키 미설정 — …")를 그대로 쓰지 않는다
    # 키는 [설정 적용] 때 저장된다(계획 7) — 키 안내도 그 단계까지
    assert ("API 키가 저장돼 있지 않습니다 — 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요" in shown
            and "API 키 미설정 — 대화 모델 탭에서 입력하세요" not in shown)
```
바꾼 뒤:
```python
    # 키 미설정도 다른 셋과 같은 꼴(무엇이 문제인지 — 어디서 무엇을 할지) — 서버 문구(캐릭터 앱 말풍선용 — "관리 패널의 …")를 그대로 쓰지
    # 않는다(관리 패널 안에서는 "관리 패널의"가 군더더기다). 키는 [설정 적용] 때 저장된다(계획 7) — 키 안내도 그 단계까지
    assert ("API 키가 저장돼 있지 않습니다 — 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요" in shown
            and "API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요" not in shown)
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_key_hint_follows_the_picked_service():
    """계획 8 — 서비스를 바꾸면(저장 전) 그 서비스에 저장된 키의 힌트·[삭제]를 바로 보인다: 서버가 서비스마다 힌트를 싣고(GET /api/config의
    API_KEY_HINTS), refreshKeyHint가 답이 온 때 고른 서비스로 고른다. 그 표가 없는 옛 서버면 예전처럼 저장된 서비스만 안다."""
    refresh = _fn_body(_read("tabs/llm/api_view.js"), "async function refreshKeyHint(")
    assert "const hints = cfg.API_KEY_HINTS;" in refresh
    assert "Object.prototype.hasOwnProperty.call(hints, sel.value)" in refresh
    assert "setKeyState(Boolean(hints[sel.value]), hints[sel.value]);" in refresh
    assert refresh.index("cfg.API_KEY_HINTS") < refresh.index("cfg.API_PRESET === sel.value"), "서비스별 힌트가 먼저 — 옛 서버만 저장된 서비스로"
    assert 't("키를 넣고 [설정 적용]을 누르면 이 서비스에 기억됩니다")' in refresh
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_routes_llm_api.py tests/llm/test_llm_handler_api_mode.py tests/llm/test_providers_openai_compat.py tests/manager/test_supervisor_api_mode.py tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: FAIL — `8 failed, 341 passed` — `test_routes_llm_api.py`의 새 `test_the_old_key_save_route_is_gone`·새 `test_config_lists_the_saved_key_hint_of_every_service`, `test_llm_handler_api_mode.py`의 `test_api_mode_without_key_raises_before_http`·`test_unauthorized_message_by_mode`, `test_providers_openai_compat.py`의 `test_health_without_key_does_not_hit_network`, `test_supervisor_api_mode.py`의 `test_start_llm_api_without_key_marks_error_but_continues`, 웹 계약의 `test_home_status_card_crash_wording_reason_sentences_and_label`·새 `test_key_hint_follows_the_picked_service`.

- [ ] **Step 3: 라우트 — 키 저장 경로 없앰, 서비스별 힌트**

llm_api.py — 머리 주석:

바꾸기 전:
```python
# LLM API 모드 보조 라우트(스펙 2026-09-10 §3-2·§7-2): 프리셋 목록, API 키 저장/삭제(재시작 없음),
```
바꾼 뒤:
```python
# LLM API 모드 보조 라우트(스펙 2026-09-10 §3-2·§7-2): 프리셋 목록, API 키 삭제(재시작 없음 — 저장은 [설정 적용]이 PUT /api/config로 한다,
# 스펙 2026-10-13 control-panel-ui §5-2. 예전 키 저장 경로 PUT /api/llm/api-key는 계획 8에서 없앴다 — 웹·캐릭터 앱 모두 부르지 않는다),
```

llm_api.py — 머리 주석(영어):

바꾸기 전:
```python
# EN: /api/llm/presets, PUT/DELETE /api/llm/api-key, POST /api/llm/test — API-mode helpers for the web
```
바꾼 뒤:
```python
# EN: /api/llm/presets, DELETE /api/llm/api-key (Apply saves keys through PUT /api/config), POST /api/llm/test — API-mode helpers for the web
```

llm_api.py — import 줄:

바꾸기 전:
```python
from fastapi import APIRouter, HTTPException
```
바꾼 뒤:
```python
from fastapi import APIRouter
```

llm_api.py — import 줄:

바꾸기 전:
```python
from Core.runtime.ui_text import UiText, exc_text, ui_fields, ui_msgs, ui_str, ui_value
```
바꾼 뒤:
```python
from Core.runtime.ui_text import UiText, ui_fields, ui_msgs, ui_str, ui_value
```

llm_api.py — `llm_presets` 아래 — 키 저장 경로 없앰:

바꾸기 전:
```python
        return {"presets": presets.listing()}

    @router.put("/api/llm/api-key")
    async def put_api_key(data: dict):
        """프리셋의 API 키를 저장한다(재시작 없음). body {"preset", "key"}.

        모르는 프리셋·빈 키는 400. 응답 hint는 마스킹된 뒤 4자 — 키 원문은 싣지 않는다.
        """
        preset = str((data or {}).get("preset") or "").strip().lower()
        key = str((data or {}).get("key") or "").strip()
        if preset not in server_config.API_PRESETS:
            return _bad_preset(preset)
        if not key:
            raise HTTPException(400, ui_str("API 키가 비어 있습니다"))
        try:
            # 검증은 요청 프리셋, 저장은 표의 key_preset(openai_responses → openai 키 공유, 스펙 2차 §2-2)
            await asyncio.to_thread(secrets.set_api_key, presets.key_preset_for(preset), key)
        except ValueError as e:         # 공백·개행·제어문자
            return JSONResponse(status_code=400, content=ui_msgs([ui_value("msg", exc_text(e))]))
        return {"ok": True, "preset": preset, "hint": secrets.mask(key)}
```
바꾼 뒤:
```python
        return {"presets": presets.listing()}
```

llm_api.py — `llm_test` 위 주석:

바꾸기 전:
```python
        if preset not in server_config.API_PRESETS:      # PUT/DELETE와 같은 거부 — 조용히 openai로 바꾸지 않는다
```
바꾼 뒤:
```python
        if preset not in server_config.API_PRESETS:      # DELETE와 같은 거부 — 조용히 openai로 바꾸지 않는다
```


config.py — `get_config` 독스트링:

바꾸기 전:
```python
        반환: {"config": 스냅샷(API_KEY_SET·API_KEY_HINT·LAN_ADDRESSES 포함), "gpu_valid": bool, "panel_only_keys": [키…],
```
바꾼 뒤:
```python
        반환: {"config": 스냅샷(API_KEY_SET·API_KEY_HINT·API_KEY_HINTS·LAN_ADDRESSES 포함), "gpu_valid": bool, "panel_only_keys": [키…],
```

config.py — `get_config` — 서비스별 키 힌트:

바꾸기 전:
```python
        data["API_KEY_HINT"] = hint
```
바꾼 뒤:
```python
        data["API_KEY_HINT"] = hint
        # 서비스마다 저장된 키의 힌트(없으면 "") — 대화 모델 탭에서 서비스를 바꾸면(저장 전) 그 서비스에 키가 있는지 바로 보인다(계획 8 —
        # 예전에는 저장한 서비스의 키만 알려 다른 서비스를 고르면 "키를 넣고 [설정 적용]을 누르면 …"만 보였다). 읽기 전용 — PUT은 버린다
        data["API_KEY_HINTS"] = {p: secrets.key_hint(presets.key_preset_for(p)) for p in server_config.API_PRESETS}
```

config.py — `put_config` — 읽기 전용 칸 버리기:

바꾸기 전:
```python
        data.pop("API_KEY_HINT", None)
```
바꾼 뒤:
```python
        data.pop("API_KEY_HINT", None)
        data.pop("API_KEY_HINTS", None)          # GET이 실은 서비스별 키 힌트(읽기 전용) — 설정이 아니다
```


- [ ] **Step 4: 키 문구 — 대화 엔진·외부 서비스·감독자**

client.py — `_post_checked`:

바꾸기 전:
```python
        raise LLMUnauthorized(ui_text("API 키 미설정 — 대화 모델 탭에서 입력하세요"))
```
바꾼 뒤:
```python
        raise LLMUnauthorized(ui_text("API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요"))
```

client.py — `_post_checked`:

바꾸기 전:
```python
            if api_mode:
                raise LLMUnauthorized(ui_text("API 키가 거부되었습니다(HTTP {0}) — 대화 모델 탭에서 API 키를 확인하세요", code))
            raise LLMUnauthorized(ui_text("llama-server가 내부 API 키를 거부했습니다(HTTP {0}) — 서버를 재시작하세요", code))
```
바꾼 뒤:
```python
            # 이 글은 캐릭터 앱 말풍선까지 간다(서버 오류 프레임) — 상태 번호는 빼고 할 일을 말한다. 키 거부 번호는 홈 '대화 모델' 이유 줄의
            # '▸ 자세히'(프로바이더 health "API 키 거부(HTTP …)")에 있다
            if api_mode:
                raise LLMUnauthorized(ui_text("외부 서비스가 API 키를 받아들이지 않았습니다 — 관리 패널의 대화 모델 탭에서 키를 다시 넣고 [설정 적용]을 누르세요"))
            raise LLMUnauthorized(ui_text("대화 엔진이 서버의 요청을 받아들이지 않았습니다 — 관리 패널 홈에서 [다시 시작]을 누르세요"))
```


anthropic_native.py — `_call` — 키 없음:

바꾸기 전:
```python
            raise LLMUnauthorized(ui_text("API 키 미설정 — 대화 모델 탭에서 입력하세요"))
```
바꾼 뒤:
```python
            raise LLMUnauthorized(ui_text("API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요"))
```

anthropic_native.py — `_call` — 401·403:

바꾸기 전:
```python
                raise LLMUnauthorized(ui_text("API 키가 거부되었습니다(HTTP {0}) — 대화 모델 탭에서 API 키를 확인하세요", 401)) from e
            except anthropic.PermissionDeniedError as e:
                raise LLMUnauthorized(ui_text("API 키 권한이 없습니다(HTTP {0}) — 대화 모델 탭에서 API 키를 확인하세요", 403)) from e
```
바꾼 뒤:
```python
                raise LLMUnauthorized(ui_text("외부 서비스가 API 키를 받아들이지 않았습니다 — 관리 패널의 대화 모델 탭에서 키를 다시 넣고 [설정 적용]을 누르세요")) from e
            except anthropic.PermissionDeniedError as e:
                raise LLMUnauthorized(ui_text("API 키에 이 모델을 쓸 권한이 없습니다 — 관리 패널의 대화 모델 탭에서 키와 모델을 확인하세요")) from e
```

anthropic_native.py — `health` — 키 없음:

바꾸기 전:
```python
            return {"status": "unauthorized", **ui_fields("detail", "API 키 미설정 — 대화 모델 탭에서 입력하세요")}
```
바꾼 뒤:
```python
            return {"status": "unauthorized", **ui_fields("detail", "API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요")}
```


oneshot.py — `_post`:

바꾸기 전:
```python
        raise LLMUnauthorized(ui_text("API 키가 거부되었습니다(HTTP {0}) — 대화 모델 탭에서 API 키를 확인하세요", code))
```
바꾼 뒤:
```python
        raise LLMUnauthorized(ui_text("외부 서비스가 API 키를 받아들이지 않았습니다 — 관리 패널의 대화 모델 탭에서 키를 다시 넣고 [설정 적용]을 누르세요"))
```

oneshot.py — `complete_once`:

바꾸기 전:
```python
        raise LLMUnauthorized(ui_text("API 키 미설정 — 대화 모델 탭에서 입력하세요"))
```
바꾼 뒤:
```python
        raise LLMUnauthorized(ui_text("API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요"))
```


openai_compat.py — `health` — 키 없음:

바꾸기 전:
```python
            return {"status": "unauthorized", **ui_fields("detail", "API 키 미설정 — 대화 모델 탭에서 입력하세요")}
```
바꾼 뒤:
```python
            return {"status": "unauthorized", **ui_fields("detail", "API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요")}
```


openai_responses.py — `_post` — 키 없음:

바꾸기 전:
```python
            raise LLMUnauthorized(ui_text("API 키 미설정 — 대화 모델 탭에서 입력하세요"))
```
바꾼 뒤:
```python
            raise LLMUnauthorized(ui_text("API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요"))
```

openai_responses.py — `_post` — 401·403:

바꾸기 전:
```python
                raise LLMUnauthorized(ui_text("API 키가 거부되었습니다(HTTP {0}) — 대화 모델 탭에서 API 키를 확인하세요", code))
```
바꾼 뒤:
```python
                raise LLMUnauthorized(ui_text("외부 서비스가 API 키를 받아들이지 않았습니다 — 관리 패널의 대화 모델 탭에서 키를 다시 넣고 [설정 적용]을 누르세요"))
```


supervisor_launch.py — `_start_llm_api` 독스트링:

바꾸기 전:
```python
        폴러가 60초마다 GET /models로 갱신한다. 키가 없어도 기동은 계속된다 — 램프·힌트가 LLM 탭을 가리킨다."""
```
바꾼 뒤:
```python
        폴러가 60초마다 GET /models로 갱신한다. 키가 없어도 기동은 계속된다 — 램프·힌트가 대화 모델 탭을 가리킨다."""
```

supervisor_launch.py — `_start_llm_api` — 키 없음 힌트:

바꾸기 전:
```python
            self._llm_api_hint = ui_text("API 키 미설정 — 대화 모델 탭에서 입력하세요")
```
바꾼 뒤:
```python
            self._llm_api_hint = ui_text("API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요")
```


- [ ] **Step 5: 웹 — 고른 서비스의 키 힌트, 홈 이유 줄**

api_view.js — `refreshKeyHint` 위 주석:

바꾸기 전:
```js
// 프리셋을 바꾼 직후 그 프리셋의 키 유무를 알기 위해 /api/config를 다시 읽는다 — 서버가 현재 저장된
// 프리셋 기준으로 힌트를 주므로, 폼 프리셋 ≠ 저장 프리셋이면 "저장 후 확인"으로 안내한다.
/** 프리셋 변경 뒤 GET /api/config로 그 프리셋의 키 저장 여부를 다시 읽어 힌트를 맞춘다. */
```
바꾼 뒤:
```js
// 프리셋을 바꾼 직후 그 프리셋의 키 유무를 알기 위해 /api/config를 다시 읽는다 — 서버가 서비스마다 저장된 키의 힌트(API_KEY_HINTS — 계획 8)를
// 주므로 아직 저장하지 않은 서비스를 골라도 그 서비스의 키 유무·[삭제]가 맞다. 그 표가 없는 옛 서버면 저장된 서비스만 알고, 다른 서비스는
// "저장 후 확인"으로 안내한다. 답을 기다리는 사이 또 바꿨으면 답이 온 때의 서비스로 고른다(같은 응답에 모든 서비스가 있다).
/** 프리셋 변경 뒤 GET /api/config로 지금 고른 프리셋의 키 저장 여부를 다시 읽어 힌트·[삭제]를 맞춘다. */
```

api_view.js — `refreshKeyHint`:

바꾸기 전:
```js
    if (cfg.API_PRESET === sel.value) setKeyState(cfg.API_KEY_SET, cfg.API_KEY_HINT);
```
바꾼 뒤:
```js
    const hints = cfg.API_KEY_HINTS;
    if (hints && typeof hints === "object" && Object.prototype.hasOwnProperty.call(hints, sel.value)) {
      setKeyState(Boolean(hints[sel.value]), hints[sel.value]);
    } else if (cfg.API_PRESET === sel.value) setKeyState(cfg.API_KEY_SET, cfg.API_KEY_HINT);
```


status_card.js — `REASON_KEY_MISSING`:

바꾸기 전:
```js
const REASON_KEY_MISSING = "API 키 미설정 — 대화 모델 탭에서 입력하세요"; // loc-ignore — 서버 이유 템플릿 비교
```
바꾼 뒤:
```js
const REASON_KEY_MISSING = "API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요"; // loc-ignore — 서버 이유 템플릿 비교
```

status_card.js — `renderReason` 위 주석:

바꾸기 전:
```js
 *  키 미설정은 원문("API 키 미설정 — …")이 쉬운 문장과 같은 말이라 더할 것이 없어 '▸ 자세히'를 두지 않는다 — 키 거부(HTTP 번호)·주소
```
바꾼 뒤:
```js
 *  키 미설정은 원문("API 키가 저장돼 있지 않습니다 — 관리 패널의 …")이 쉬운 문장과 같은 말이라 더할 것이 없어 '▸ 자세히'를 두지 않는다 — 키 거부(HTTP 번호)·주소
```


- [ ] **Step 6: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_8_task2.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "API 키가 저장돼 있지 않습니다 — 관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]을 누르세요",
    "ctx": "",
    "en": "No API key is saved - enter the key on the control panel's Chat model tab and press [Apply settings]"
  },
  {
    "ko": "API 키에 이 모델을 쓸 권한이 없습니다 — 관리 패널의 대화 모델 탭에서 키와 모델을 확인하세요",
    "ctx": "",
    "en": "This API key isn't allowed to use this model - check the key and the model on the control panel's Chat model tab"
  },
  {
    "ko": "대화 엔진이 서버의 요청을 받아들이지 않았습니다 — 관리 패널 홈에서 [다시 시작]을 누르세요",
    "ctx": "",
    "en": "The chat engine didn't accept the server's request - click [Restart] on the control panel's Home"
  },
  {
    "ko": "외부 서비스가 API 키를 받아들이지 않았습니다 — 관리 패널의 대화 모델 탭에서 키를 다시 넣고 [설정 적용]을 누르세요",
    "ctx": "",
    "en": "The external service didn't accept the API key - enter the key again on the control panel's Chat model tab and press [Apply settings]"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 `web: +4 −5`(옛 키 문구 다섯을 지운다, 1702 → 1701개).

- [ ] **Step 7: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_routes_llm_api.py tests/llm/test_llm_handler_api_mode.py tests/llm/test_providers_openai_compat.py tests/manager/test_supervisor_api_mode.py tests/manager/test_web_ui_static.py tests/llm/test_anthropic_native.py tests/llm/test_oneshot.py tests/llm/test_openai_responses.py tests/manager/test_config_restart_keys.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `476 passed`(웹 계약 202·문구 게이트 14 포함)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `45 passed`

자체 점검: Node 문법 검사 — `tabs/llm/api_view.js`·`tabs/monitoring/status_card.js`. `OpenMascotAI_Client`와 `Ui/web/js`에 `api-key`를 `PUT`으로 부르는 곳이 없는지 한 번 더 찾는다(Grep `"/api/llm/api-key"` — 남는 것은 웹의 `api.del` 하나).

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/routes/llm_api.py OpenMascotAI_Server/Core/manager/routes/config.py OpenMascotAI_Server/Core/llm/client.py OpenMascotAI_Server/Core/llm/providers/anthropic_native.py OpenMascotAI_Server/Core/llm/providers/oneshot.py OpenMascotAI_Server/Core/llm/providers/openai_compat.py OpenMascotAI_Server/Core/llm/providers/openai_responses.py OpenMascotAI_Server/Core/manager/supervisor_launch.py OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring/status_card.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_routes_llm_api.py OpenMascotAI_Server/tests/llm/test_llm_handler_api_mode.py OpenMascotAI_Server/tests/llm/test_providers_openai_compat.py OpenMascotAI_Server/tests/manager/test_supervisor_api_mode.py OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "fix(server,web): API 키 마무리 — 아무도 부르지 않는 키 저장 경로 PUT /api/llm/api-key를 없애고(DELETE는 그대로), GET /api/config가 서비스별 키 힌트(API_KEY_HINTS, 읽기 전용)를 실어 서비스를 바꾸면 그 키 상태를 바로 보인다, 캐릭터 앱·홈까지 가는 키 문구는 '관리 패널의 대화 모델 탭에서 키를 넣고 [설정 적용]'까지(HTTP 번호 없이)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 3: 서버 — 다시 시작하는 동안 '꺼져 있습니다'로 깜빡이지 않게

홈 [다시 시작]·[설정 적용]의 다시 시작은 감독자의 `_restart_locked`(restarting 표시 → 전체 정지 → 0.4초 쉼 → 기동)를 탄다. 정지 끝(`_stop_locked`)이 `overall`을 "stopped"로 발행해 그 틈에 홈이 0.4초쯤 '서버가 꺼져 있습니다'·[시작]으로, 캐릭터 탭이 '서버가 꺼져 있으면…' 줄로 깜빡였다(관리 패널 홈 최종 검토 — `status_card.js`가 주석으로만 적어 두었다). 다시 시작의 정지·쉼 동안에는 "restarting"을 그대로 두고(`_stop_locked(keep_restarting=True)` — 서비스 램프는 내리되 `overall`은 조용히 둔다), 새 기동이 첫 부품 램프를 낼 때 함께 내린다(`_start_locked`가 남은 프로세스를 정리할 때도 restarting이면 유지, 서비스를 띄우기 직전에 "stopped"로 조용히 바꿔 첫 프레임이 평범한 '켜는 중' — [중지]가 바로 쓰인다). 기동이 상태를 바꾸지 못하고 끝나면(이미 떠 있는 메인 등) "stopped"로 내린다 — "restarting"에 멈춰 있으면 홈의 버튼이 잠긴 채 남는다. "restarting" 발행은 예전처럼 한 번(테스트가 고정한다).

**Files:**
- Modify: `OpenMascotAI_Server/Core/manager/supervisor.py` (머리 주석, `_start_locked`, `_stop_locked`, `_restart_locked`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/status_card.js` (`headline`의 주석)
- Test: `OpenMascotAI_Server/tests/manager/test_supervisor.py`

- [ ] **Step 1: 실패하는 테스트 작성**

다시 시작 동안 발행된 `overall`을 차례로 모아 "stopped"가 끼지 않는지, 기동 뒤 첫 부품 램프와 함께 "restarting"이 내려가는지 본다.

test_supervisor.py 끝에 덧붙인다:

```python


# ── 다시 시작 사이의 '꺼짐' 깜빡임(관리 패널 홈 최종 검토·5c 후속 — 계획 8) ──────────────────────────────────────────────
def test_restart_keeps_restarting_through_the_stop_and_the_pause(monkeypatch):
    """다시 시작은 멈추는 동안·쉬는 동안 "restarting"만 발행한다 — 예전에는 정지 끝에 "stopped"를 내 홈이 0.4초쯤 '서버가 꺼져 있습니다'로,
    캐릭터 탭이 '서버가 꺼져 있다'로 깜빡였다. 기동이 상태를 바꾸지 못하고 끝나면 "stopped"로 내린다(홈 버튼이 잠긴 채 남지 않게)."""
    async def run():
        _no_port_cleanup(monkeypatch)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        sup._set_overall("running(process)")
        published = []
        monkeypatch.setattr(sup, "_publish", lambda: published.append(sup.snapshot()["overall"]))

        async def start_locked():
            published.append("<start>")

        monkeypatch.setattr(sup, "_start_locked", start_locked)
        await sup.restart(delay=0)
        before = published[:published.index("<start>")]
        assert before and set(before) == {"restarting"}, published
        assert published[-1] == "stopped" and sup.snapshot()["overall"] == "stopped", published
    asyncio.run(run())


def test_start_after_a_restart_leaves_restarting_with_the_first_part(monkeypatch, tmp_path):
    """다시 시작의 기동은 첫 부품 램프(켜는 중)가 나가는 프레임에서 "restarting"을 함께 내린다 — 그 프레임부터는 처음 켤 때와 같은
    '켜는 중'(웹 launching)이라 대화 모델을 불러오는 동안 홈의 [중지]를 누를 수 있다. 그 앞 프레임(지난 오류 지우기)은 아직 "restarting"."""
    async def run():
        _stub_both_backends(monkeypatch)
        monkeypatch.setattr(server_config.LLM, "BACKEND", "vulkan", raising=False)
        _set_tts_mode(monkeypatch, 1)
        monkeypatch.setattr(server_config.TTS, "TTS_GPU_INDEX", -1, raising=False)
        _asr_ready(monkeypatch, tmp_path)
        monkeypatch.setattr(server_config.ASR, "ASR_GPU_INDEX", -1)
        monkeypatch.setattr("Core.manager.supervisor_launch.init_server_settings", lambda: None)
        sup = Supervisor(_bus_with_loop(), workdir=".")
        monkeypatch.setattr(sup, "_check_and_free_startup_ports", lambda: True)
        monkeypatch.setattr(sup, "_poll_health_ready", lambda interval=1.0: None)
        _capture_spawn(sup, monkeypatch)
        sup._set_overall_quiet("restarting")
        frames = []
        monkeypatch.setattr(sup, "_publish", lambda: frames.append((sup.snapshot()["overall"], sup.snapshot()["llm"])))
        await asyncio.wait_for(sup._start_locked(), timeout=30)
        first = next(i for i, (_overall, llm) in enumerate(frames) if llm == "booting")
        assert first > 0 and all(overall == "restarting" for overall, _llm in frames[:first]), frames
        assert frames[first][0] == "stopped", frames
    asyncio.run(run())
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_supervisor.py -q -p no:cacheprovider`
Expected: FAIL — `2 failed, 99 passed` — 새 `test_restart_keeps_restarting_through_the_stop_and_the_pause`·새 `test_start_after_a_restart_leaves_restarting_with_the_first_part`.

- [ ] **Step 3: `supervisor.py` — 정지·쉼 동안 restarting 유지**

supervisor.py — 머리 주석:

바꾸기 전:
```python
# 수명 잠금을 누가 쥐고 있는지는 lifecycle_busy로 알린다 — 컨셉 만들기(concept_gen.generate 로컬 모드)가 다시 시작의 틈을 막는 데 쓴다.
```
바꾼 뒤:
```python
# 수명 잠금을 누가 쥐고 있는지는 lifecycle_busy로 알린다 — 컨셉 만들기(concept_gen.generate 로컬 모드)가 다시 시작의 틈을 막는 데 쓴다.
# 다시 시작은 멈추는 동안·쉬는 동안에도 overall "restarting"을 그대로 두고(정지 끝의 "stopped"를 내지 않는다), 새 기동의 첫 부품 램프가 나갈 때
# 함께 내린다 — 예전에는 그 틈에 홈이 0.4초쯤 '서버가 꺼져 있습니다'로, 캐릭터 탭이 '서버가 꺼져 있다'로 깜빡였다(관리 패널 홈 최종 검토).
```

supervisor.py — 머리 주석(영어):

바꾸기 전:
```python
#     lifecycle_busy tells whether that lock is held (local concept generation stays out of the restart gap).
```
바꾼 뒤:
```python
#     lifecycle_busy tells whether that lock is held (local concept generation stays out of the restart gap).
#     A restart keeps overall "restarting" through the stop and the pause and leaves it with the first part lamp of the new start.
```

supervisor.py — `_start_locked` — 남은 프로세스 정리:

바꾸기 전:
```python
            await self._stop_locked()
```
바꾼 뒤:
```python
            await self._stop_locked(keep_restarting=self._overall == "restarting")
```

supervisor.py — `_start_locked` — 첫 부품 전:

바꾸기 전:
```python
        pyexe = self._pick_python_exe()
```
바꾼 뒤:
```python
        pyexe = self._pick_python_exe()

        # 다시 시작이면 여기까지 "restarting"이다(_restart_locked — 멈추는 동안·쉬는 동안 홈이 '꺼져 있습니다'로 깜빡이지 않게). 첫 부품
        # 램프(켜는 중·오류)가 나갈 때 함께 나가도록 조용히 내린다 — 그 프레임부터는 처음 켤 때와 같은 '켜는 중'(웹 service_state.launching)이라
        # 대화 모델을 불러오는 동안에도 홈의 [중지]를 누를 수 있다
        if self._overall == "restarting":
            self._set_overall_quiet("stopped")
```

supervisor.py — `_stop_locked` 머리·독스트링:

바꾸기 전:
```python
    async def _stop_locked(self, timeout: float = 2.0, reset_status: bool = True):
        """정지 본문(락 보유 상태에서 호출) — 폴러·감시·재시도 태스크 회수 → 프로세스 4개 종료·포트 해제 → 상태 초기화.

        reset_status=False면 오류 표시를 남긴다(_error_teardown_locked 경로).
```
바꾼 뒤:
```python
    async def _stop_locked(self, timeout: float = 2.0, reset_status: bool = True, keep_restarting: bool = False):
        """정지 본문(락 보유 상태에서 호출) — 폴러·감시·재시도 태스크 회수 → 프로세스 4개 종료·포트 해제 → 상태 초기화.

        reset_status=False면 오류 표시를 남긴다(_error_teardown_locked 경로).
        keep_restarting=True(다시 시작의 정지 — _restart_locked)면 상태를 초기화하되 overall은 "restarting"에 두고 발행하지 않는다 — 정지
        끝에 "stopped"가 나가면 웹이 다시 시작 사이에 '꺼짐'을 그린다. 초기화한 램프는 이어지는 기동의 첫 발행이 함께 보낸다.
```

supervisor.py — `_stop_locked` — 끝 상태:

바꾸기 전:
```python
                self._service[k] = "stopped"
            self._set_overall("stopped")
```
바꾼 뒤:
```python
                self._service[k] = "stopped"
            if keep_restarting:
                self._set_overall_quiet("restarting")
            else:
                self._set_overall("stopped")
```

supervisor.py — `_restart_locked` 독스트링:

바꾸기 전:
```python
        /restart 요청 경로는 예약 때 이미 restarting을 발행했으므로(_schedule_restart_request) 같은 값을 두 번 내지 않는다.
```
바꾼 뒤:
```python
        /restart 요청 경로는 예약 때 이미 restarting을 발행했으므로(_schedule_restart_request) 같은 값을 두 번 내지 않는다.
        정지·쉼 동안에도 "restarting"을 그대로 둔다(keep_restarting) — 기동의 첫 부품 램프가 내린다(_start_locked). 기동이 상태를 바꾸지
        못하고 끝나면(이미 떠 있는 메인 등) "stopped"로 내린다 — "restarting"에 멈춰 있으면 홈의 버튼이 잠긴 채 남는다.
```

supervisor.py — `_restart_locked` — 정지·쉼·기동:

바꾸기 전:
```python
        await self._stop_locked()
        await asyncio.sleep(delay)
        await self._start_locked()
```
바꾼 뒤:
```python
        await self._stop_locked(keep_restarting=True)
        await asyncio.sleep(delay)
        await self._start_locked()
        if self._overall == "restarting":
            self._set_overall("stopped")
```


- [ ] **Step 4: `status_card.js` — 깜빡임을 적어 둔 주석**

status_card.js — `headline`:

바꾸기 전:
```js
    // 다시 시작의 정지 단계(감독자 _restart_locked → _stop_locked)는 사용자 정지와 같은 평범한 "stopped"를 내서 0.4초쯤 "꺼져 있습니다"가
    // 보인다 — 스냅샷만으로는 가를 수 없어 고치려면 서버가 그동안 overall을 "restarting"으로 둬야 한다(여기서는 고치지 않는다)
```
바꾼 뒤:
```js
    // 다시 시작의 정지·쉼 동안 감독자는 overall을 "restarting"으로 둔다(위 줄 — 예전에는 "stopped"를 내 0.4초쯤 "꺼져 있습니다"가 보였다).
    // 새 기동의 첫 부품이 켜는 중이 되는 프레임부터 여기 — 처음 켤 때와 같은 '켜는 중'이다
```


- [ ] **Step 5: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_supervisor.py tests/manager/test_supervisor_health.py tests/manager/test_supervisor_api_mode.py -q -p no:cacheprovider`
Expected: PASS — `131 passed`

자체 점검: Node 문법 검사 — `tabs/monitoring/status_card.js`.

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/supervisor.py OpenMascotAI_Server/Ui/web/js/tabs/monitoring/status_card.js OpenMascotAI_Server/tests/manager/test_supervisor.py
git commit -m "fix(server): 다시 시작하는 동안 '꺼져 있습니다'로 깜빡이지 않게 — 정지·쉼 동안 overall은 restarting 그대로(발행은 한 번), 새 기동의 첫 부품 램프와 함께 내리고 기동이 상태를 못 바꾸면 stopped로

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 4: 웹 — 되돌릴 수 있는 세 동작은 묻지 않는다([저사양]·[원래대로]·컨셉 새로 만들기)

공통 설계 §6-2 "확인은 되돌릴 수 없는 동작에만"대로 되돌릴 수 있는 세 동작의 확인 창을 없앤다(사용자에게 미리 알린 결정 — 반대 없음). 지우기 셋([대화 기록 모두 지우기]·[서버 설정 처음으로]·기억 초기화)의 두 번 묻는 창은 그대로다.

- 대화 모델 탭 [저사양]·[원래대로](`provider_mode.js`): 세 탭의 폼만 바꾸고 [설정 적용] 전에는 서로 되돌릴 수 있다 — 묻지 않고 바로 바꾸고, 결과 한 줄(사이드바 알림)이 무엇이 바뀌었는지와 되돌리는 길을 말한다: "저사양으로 바꿨습니다(그래픽카드를 쓰던 목소리·감정 분석은 CPU로, 음성 인식은 끔) — [설정 적용]을 누르면 반영되고, 그 전에는 [원래대로]로 되돌릴 수 있습니다", "목소리·감정 분석·음성 인식을 [저사양] 전 설정으로 되돌렸습니다 — [설정 적용]을 누르면 반영됩니다". 창 글 함수 `lowVramDialog`·`restoreDialog`와 `dialog.js` import를 없앤다.
- 캐릭터 탭 [컨셉 만들기](`character.js`): 있던 컨셉 글을 덮어도 [이전 글로 되돌리기]가 한 번 되돌린다(5c부터 있다) — 묻지 않고 만들고, 있던 글을 덮었으면 끝 줄에 "마음에 들지 않으면 [이전 글로 되돌리기]를 누르세요"를 붙인다(그 버튼은 막 나타났다). 창 글 함수 `conceptDialog`와 창이 열린 동안 처리 방식이 바뀌었는지 보던 `wasApi`를 없앤다.
- 창을 여는 곳 표(`DIALOG_SITES`)에서 `provider_mode.js` 2·`character.js` 1을 뺀다(합계 37 → 34). 창 문구 게이트와 "창 뒤에 다시 본다" 테스트가 그 둘을 더는 찾지 않는다.

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js` (머리 주석·import, `init`의 두 처리기, `lowVramDialog`·`restoreDialog` 없앰)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/character.js` (머리 주석·import, `init`의 [컨셉 만들기], `conceptDialog` 없앰)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

세 동작을 고정하던 테스트를 "묻지 않는다" 꼴로 고치고(`test_concept_generation_asks_before_overwriting_and_can_undo_once` → `test_concept_generation_overwrites_without_asking_and_can_undo_once`), `DIALOG_SITES`에서 둘을 뺀다.

test_web_ui_static.py — `test_phase4_low_vram_preset_contracts`:

바꾸기 전:
```python
    """4차 §2: 저사양 버튼 — dryRun 선검사 → 확인창 → 세 탭 폼 변경(서버 호출 없음).
```
바꾼 뒤:
```python
    """4차 §2: 저사양 버튼 — dryRun 선검사 → 세 탭 폼 변경(서버 호출 없음, 묻지 않는다 — 폼만 바뀌어 [원래대로]로 되돌린다, 계획 8).
```

test_web_ui_static.py — `test_phase4_low_vram_preset_contracts`:

바꾸기 전:
```python
    assert "목소리와 감정 분석을 CPU로 바꾸고 음성 인식을 끕니다(목소리가 꺼져 있으면 그대로)" in pm
```
바꾼 뒤:
```python
    assert "function lowVramDialog(" not in pm, "[저사양]은 묻지 않는다 — 바뀌는 것은 버튼 풍선과 결과 줄이 말한다(계획 8)"
```

test_web_ui_static.py — `test_phase4_low_vram_preset_contracts`:

바꾸기 전:
```python
    assert "dryRun: true" in handler and "dryRun: false" in handler and "await confirmDialog(lowVramDialog())" in handler
```
바꾼 뒤:
```python
    assert "dryRun: true" in handler and "dryRun: false" in handler
    assert "confirmDialog" not in handler and "async" not in handler, "되돌릴 수 있는 일이라 묻지 않는다(공통 설계 §6-2 — 계획 8)"
    assert ('t("저사양으로 바꿨습니다(그래픽카드를 쓰던 목소리·감정 분석은 CPU로, 음성 인식은 끔) — [설정 적용]을 누르면 반영되고, 그 전에는 '
            '[원래대로]로 되돌릴 수 있습니다")') in handler, "결과 줄이 바뀐 것과 되돌리는 길을 말한다"
```

test_web_ui_static.py — `test_low_vram_restore_contracts`:

바꾸기 전:
```python
    폼 모드(oma:provider-mode-view)가 API일 때만 보인다. 핸들러는 서버를 부르지 않고 dryRun 선검사 → 확인창."""
```
바꾼 뒤:
```python
    폼 모드(oma:provider-mode-view)가 API일 때만 보인다. 핸들러는 서버를 부르지 않고 dryRun 선검사 뒤 묻지 않고 바꾼다(계획 8)."""
```

test_web_ui_static.py — `test_low_vram_restore_contracts`:

바꾸기 전:
```python
    # 원래대로 핸들러 슬라이스 — 서버 호출 없음·dryRun 선검사·확인창·성공 로그·키 삭제
```
바꾼 뒤:
```python
    # 원래대로 핸들러 슬라이스 — 서버 호출 없음·dryRun 선검사·성공 로그·키 삭제(묻지 않는다 — 계획 8)
```

test_web_ui_static.py — `test_low_vram_restore_contracts`:

바꾸기 전:
```python
    assert "await confirmDialog(restoreDialog())" in handler and "probe.detail.changed === 0" in handler
    assert "saved || VRAM_RESTORE_DEFAULTS" in handler, "기억이 없으면 GPU 기본값"
    assert "이미 원래 설정입니다" in handler
    assert "목소리·감정 분석·음성 인식을 [저사양]을 누르기 전 설정으로 되돌립니다(기억된 값이 없으면 목소리·감정 분석은 그래픽카드, 음성 인식은 켜기)." in \
        _fn_body(mon, "function restoreDialog(")
    assert "원래 설정으로 되돌렸습니다 — [설정 적용]을 누르면 반영됩니다" in handler
```
바꾼 뒤:
```python
    assert "confirmDialog" not in handler and "probe.detail.changed === 0" in handler
    assert "saved || VRAM_RESTORE_DEFAULTS" in handler, "기억이 없으면 GPU 기본값"
    assert "이미 원래 설정입니다" in handler
    assert "function restoreDialog(" not in mon and "function lowVramDialog(" not in mon
    assert "목소리·감정 분석·음성 인식을 [저사양] 전 설정으로 되돌렸습니다 — [설정 적용]을 누르면 반영됩니다" in handler
```

test_web_ui_static.py — `test_concept_generation_asks_before_overwriting_and_can_undo_once`:

바꾸기 전:
```python
def test_concept_generation_asks_before_overwriting_and_can_undo_once():
    """U13: 컨셉 칸이 비어 있지 않으면 덮기 전에 묻고, 생성 뒤 [이전 글로 되돌리기]로 한 번 되돌린다."""
    ch = _read("tabs/character.js")
    start = ch.index('btn.addEventListener("click", async () => {')
    handler = ch[start:ch.index("\n  });", start)]
    assert "if (concept.value.trim()) {" in handler and "await confirmDialog(conceptDialog(stopBtn))" in handler
    assert handler.index("await confirmDialog(") < handler.index('"/api/character/generate"')
    assert "previousConcept = concept.value.trim() ? concept.value : null;" in handler
```
바꾼 뒤:
```python
def test_concept_generation_overwrites_without_asking_and_can_undo_once():
    """U13: 컨셉 칸에 글이 있어도 묻지 않고 만들고(계획 8 — 공통 설계 §6-2 "확인은 되돌릴 수 없는 동작에만"), 생성 뒤 [이전 글로 되돌리기]로 한 번
    되돌린다 — 덮었으면 완료 줄이 그 버튼을 말한다."""
    ch = _read("tabs/character.js")
    start = ch.index('btn.addEventListener("click", async () => {')
    handler = ch[start:ch.index("\n  });", start)]
    assert "confirmDialog" not in handler and "conceptDialog" not in ch and 'from "../dialog.js"' not in ch
    assert "previousConcept = concept.value.trim() ? concept.value : null;" in handler
    assert ("say(previousConcept === null ? done : `${done}. ${t(\"마음에 들지 않으면 [이전 글로 되돌리기]를 누르세요\")}`, \"log-success\");"
            in handler), "덮었으면 되돌리는 길을 완료 줄에"
```

test_web_ui_static.py — `test_basic_view_results_reach_the_sidebar_notice`:

바꾸기 전:
```python
                      ("저사양으로 바꿨습니다 — [설정 적용]을 누르면 반영됩니다", "log-success"),
                      ("이미 원래 설정입니다", "log-warning"),
                      ("원래 설정으로 되돌렸습니다 — [설정 적용]을 누르면 반영됩니다", "log-success")):
```
바꾼 뒤:
```python
                      ("저사양으로 바꿨습니다(그래픽카드를 쓰던 목소리·감정 분석은 CPU로, 음성 인식은 끔) — [설정 적용]을 누르면 반영되고, "
                       "그 전에는 [원래대로]로 되돌릴 수 있습니다", "log-success"),
                      ("이미 원래 설정입니다", "log-warning"),
                      ("목소리·감정 분석·음성 인식을 [저사양] 전 설정으로 되돌렸습니다 — [설정 적용]을 누르면 반영됩니다", "log-success")):
```

test_web_ui_static.py — `test_chat_model_tab_dialogs_and_merged_model_delete_confirm`:

바꾸기 전:
```python
    assert 'import { confirmDialog } from "../../dialog.js";' in pm and "window.confirm(" not in pm
    for fn, title, verb in (("lowVramDialog", "저사양 설정으로 바꿀까요?", "저사양으로 바꾸기"),
                            ("restoreDialog", "저사양 전 설정으로 되돌릴까요?", "원래대로 되돌리기")):
        body = _fn_body(pm, f"function {fn}(")
        assert f'title: t("{title}")' in body and f'confirm: t("{verb}")' in body and "danger" not in body, fn
    # 창 안의 대괄호는 지금 화면에 있는 버튼만(6단계 최종 검토) — [원래대로]는 [저사양] 바로 옆에 늘 함께 보이고, 사이드바 [변경 취소]는 적용하지
    # 않은 변경이 생긴 뒤에야 보인다(그래서 말하지 않는다)
    low = _fn_body(pm, "function lowVramDialog(")
    assert 't("[설정 적용]을 눌러야 반영되고, 그 전에는 [원래대로]로 되돌릴 수 있습니다.")' in low and "변경 취소" not in low
```
바꾼 뒤:
```python
    # [저사양]·[원래대로]는 묻지 않는다(계획 8 — 폼만 바뀌어 되돌릴 수 있다, 공통 설계 §6-2) — 결과 줄이 되돌리는 길을 말한다
    assert 'from "../../dialog.js"' not in pm and "Dialog(" not in pm and "window.confirm(" not in pm
```

test_web_ui_static.py — `test_character_and_memory_dialogs_say_what_goes_and_recheck`:

바꾸기 전:
```python
    assert 'import { confirmDialog } from "../dialog.js";' in ch and "window.confirm(" not in ch
    start = ch.index('btn.addEventListener("click", async () => {')
    handler = ch[start:ch.index("\n  });", start)]
    order = ["const wasApi = apiMode;", "await confirmDialog(conceptDialog(stopBtn))",
             "if (generating || btn.disabled) return;\n      if (apiMode && !wasApi) {",
             't("묻는 사이 대화 처리가 외부 서비스로 바뀌어 만들지 않았습니다 — 외부 서비스로 만들면 쓴 만큼 요금이 나갑니다. '
             '그래도 만들려면 [컨셉 만들기]를 다시 누르세요"), "log-warning");\n        return;\n      }\n    }', "generating = true;"]
    assert [handler.index(x) for x in order] == sorted(handler.index(x) for x in order), "창이 본 처리 방식을 잡고, 묻고, 다시 보고, 만든다"
    concept = _fn_body(ch, "function conceptDialog(")
    assert 'title: t("캐릭터 컨셉 글을 새로 만들까요?")' in concept and "apiMode && t(API_NOTE)" in concept and "danger" not in concept
    # [이전 글로 되돌리기]는 만든 뒤에야 화면에 나온다(hidden) — 창 안의 대괄호는 지금 화면에 있는 버튼만(6단계 최종 검토)
    assert 't("만든 뒤 한 번은 이전 글로 되돌릴 수 있습니다.")' in concept and "[이전 글로 되돌리기]" not in concept
```
바꾼 뒤:
```python
    # 컨셉 덮기는 묻지 않는다 — [이전 글로 되돌리기]로 한 번 되돌릴 수 있다(계획 8 — test_concept_generation_overwrites_without_asking_and_can_undo_once)
    assert 'from "../dialog.js"' not in ch and "Dialog(" not in ch and "window.confirm(" not in ch
```

test_web_ui_static.py — `test_data_and_update_dialogs_say_what_goes_and_recheck`:

바꾸기 전:
```python
DIALOG_SITES = {"main.js": 9, "tabs/monitoring.js": 1, "tabs/llm/provider_mode.js": 2, "tabs/llm/api_view.js": 1, "tabs/llm/model_select.js": 1,
                "tabs/character.js": 1, "tabs/character/profiles.js": 5, "tabs/memory.js": 6, "tabs/library.js": 1, "tabs/devices/remote.js": 2,
```
바꾼 뒤:
```python
# 계획 8: 되돌릴 수 있는 세 동작([저사양]·[원래대로] — provider_mode.js 2, 컨셉 덮기 — character.js 1)은 창을 없앴다(공통 설계 §6-2 "확인은
# 되돌릴 수 없는 동작에만"). 지우기 셋([대화 기록 모두 지우기]·[서버 설정 처음으로]·기억 초기화)의 두 번 묻는 창은 그대로다.
DIALOG_SITES = {"main.js": 9, "tabs/monitoring.js": 1, "tabs/llm/api_view.js": 1, "tabs/llm/model_select.js": 1,
                "tabs/character/profiles.js": 5, "tabs/memory.js": 6, "tabs/library.js": 1, "tabs/devices/remote.js": 2,
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: FAIL — `8 failed, 194 passed` — `test_phase4_low_vram_preset_contracts`·`test_low_vram_restore_contracts`·`test_concept_generation_overwrites_without_asking_and_can_undo_once`·`test_basic_view_results_reach_the_sidebar_notice`·`test_every_dialog_rechecks_what_could_change_while_it_was_open`·`test_chat_model_tab_dialogs_and_merged_model_delete_confirm`·`test_character_and_memory_dialogs_say_what_goes_and_recheck`·`test_every_dialog_site_is_counted_and_every_builder_used`.

- [ ] **Step 3: `provider_mode.js` — [저사양]·[원래대로]는 바로**

provider_mode.js — 머리 주석:

바꾸기 전:
```js
//   · 저사양·원래대로는 세 탭 폼만 바꾼다(oma:apply-low-vram-preset·oma:apply-vram-restore — ttsfilter.js·asr.js·llm.js가 받는다). 바꾸기 전에
//     패널 안 창(dialog.js)으로 무엇이 바뀌는지·되돌리는 길을 묻는다(창 글은 lowVramDialog·restoreDialog).
```
바꾼 뒤:
```js
//   · 저사양·원래대로는 세 탭 폼만 바꾼다(oma:apply-low-vram-preset·oma:apply-vram-restore — ttsfilter.js·asr.js·llm.js가 받는다). 묻지 않고
//     바로 바꾼다 — 폼만 바뀌어 [설정 적용] 전에는 [원래대로]·[저사양]으로 되돌릴 수 있다(공통 설계 2026-10-13 user-centered-ui §6-2 "확인은
//     되돌릴 수 없는 동작에만" — 계획 8에서 창을 없앴다). 결과 한 줄(사이드바 알림)이 무엇이 바뀌었는지와 되돌리는 길을 말한다.
```

provider_mode.js — import 줄:

바꾸기 전:
```js
import { on } from "../../ws.js";
import { confirmDialog } from "../../dialog.js";
```
바꾼 뒤:
```js
import { on } from "../../ws.js";
```

provider_mode.js — `init`:

바꾸기 전:
```js
  // dryRun으로 먼저 "바뀔 게 있나"를 세어 이미 저사양이면 확인창 없이 로그만 남긴다. llm.js도 같은 이벤트를
  // 구독해(dryRun이 아니면) 예상 VRAM을 다시 조회한다 — 이름·detail 계약을 바꾸면 그쪽도 함께 봐야 한다.
  // TTS는 GPU일 때만 CPU로 바꾸고 꺼짐은 그대로 둔다(ttsfilter.js가 판정) — 문구도 그 취지.
  // 실제 디스패치의 detail.prev에 각 탭이 "바꾸기 직전 값"을 넣어 주면(§2-4) localStorage에 합쳐 둔다.
  document.getElementById("llm-low-vram").addEventListener("click", async () => {
```
바꾼 뒤:
```js
  // dryRun으로 먼저 "바뀔 게 있나"를 세어 이미 저사양이면 그렇다고만 알린다(바꿀 것이 있어도 묻지 않는다 — 폼만 바뀐다). llm.js도 같은 이벤트를
  // 구독해(dryRun이 아니면) 예상 VRAM을 다시 조회한다 — 이름·detail 계약을 바꾸면 그쪽도 함께 봐야 한다.
  // TTS는 GPU일 때만 CPU로 바꾸고 꺼짐은 그대로 둔다(ttsfilter.js가 판정) — 문구도 그 취지.
  // 실제 디스패치의 detail.prev에 각 탭이 "바꾸기 직전 값"을 넣어 주면(§2-4) localStorage에 합쳐 둔다.
  document.getElementById("llm-low-vram").addEventListener("click", () => {
```

provider_mode.js — `init`:

바꾸기 전:
```js
    if (!(await confirmDialog(lowVramDialog()))) return;
    // 창이 열린 동안 바뀌는 것 없음 — 세 탭의 칸은 창이 막고(바탕 inert) 상태 프레임은 폼을 바꾸지 않는다
    const apply = new CustomEvent("oma:apply-low-vram-preset", { detail: { dryRun: false, changed: 0, prev: {} } });
    window.dispatchEvent(apply);
    mergeLowVramPrev(apply.detail.prev);
    report(t("저사양으로 바꿨습니다 — [설정 적용]을 누르면 반영됩니다"), "log-success");
  });
  // 원래대로(스펙 4차 §2-4) — 기억된 직전 값(없으면 GPU 기본값)으로 세 탭 폼을 되돌린다. 저사양과 같은
  // dryRun 선검사 → 확인창 → 실제 디스패치 순서이고, 각 탭은 values에 자기 키가 있고 현재와 다를 때만 센다.
  // 되돌린 뒤 기억을 지운다 — 다음 저사양이 새 직전 값을 기억하게.
  document.getElementById("llm-vram-restore").addEventListener("click", async () => {
```
바꾼 뒤:
```js
    const apply = new CustomEvent("oma:apply-low-vram-preset", { detail: { dryRun: false, changed: 0, prev: {} } });
    window.dispatchEvent(apply);
    mergeLowVramPrev(apply.detail.prev);
    report(t("저사양으로 바꿨습니다(그래픽카드를 쓰던 목소리·감정 분석은 CPU로, 음성 인식은 끔) — [설정 적용]을 누르면 반영되고, 그 전에는 [원래대로]로 되돌릴 수 있습니다"), "log-success");
  });
  // 원래대로(스펙 4차 §2-4) — 기억된 직전 값(없으면 GPU 기본값)으로 세 탭 폼을 되돌린다. 저사양과 같은
  // dryRun 선검사 → 실제 디스패치 순서이고(묻지 않는다 — 폼만 바뀐다), 각 탭은 values에 자기 키가 있고 현재와 다를 때만 센다.
  // 되돌린 뒤 기억을 지운다 — 다음 저사양이 새 직전 값을 기억하게.
  document.getElementById("llm-vram-restore").addEventListener("click", () => {
```

provider_mode.js — `init`:

바꾸기 전:
```js
    if (!(await confirmDialog(restoreDialog()))) return;
    // 창이 열린 동안 바뀌는 것 없음 — 세 탭의 칸은 창이 막고(바탕 inert) 상태 프레임은 폼을 바꾸지 않는다
    window.dispatchEvent(new CustomEvent("oma:apply-vram-restore", { detail: { dryRun: false, values, changed: 0 } }));
    report(t("원래 설정으로 되돌렸습니다 — [설정 적용]을 누르면 반영됩니다"), "log-success");
```
바꾼 뒤:
```js
    window.dispatchEvent(new CustomEvent("oma:apply-vram-restore", { detail: { dryRun: false, values, changed: 0 } }));
    report(t("목소리·감정 분석·음성 인식을 [저사양] 전 설정으로 되돌렸습니다 — [설정 적용]을 누르면 반영됩니다"), "log-success");
```

provider_mode.js — `lowVramDialog`:

바꾸기 전:
```js
  applyStatus((state && state.status) || {});   // 첫 WS 프레임 전에도 "(미적용)" 판정이 맞도록 스냅샷으로 시드
}

/** [저사양] 창 — 바뀌는 것(목소리·감정 분석은 CPU, 음성 인식은 끔 — 그래픽카드 메모리를 비운다)과 되돌리는 길([설정 적용] 전에는 [원래대로] —
 *  [저사양] 바로 옆에 늘 함께 보인다. 사이드바 [변경 취소]는 적용하지 않은 변경이 생긴 뒤에야 보여 말하지 않는다). 폼만 바꾸므로 빨강이 아니다. */
function lowVramDialog() {
  return {
    title: t("저사양 설정으로 바꿀까요?"),
    items: [t("목소리와 감정 분석을 CPU로 바꾸고 음성 인식을 끕니다(목소리가 꺼져 있으면 그대로) — 그래픽카드 메모리를 비웁니다."),
            t("[설정 적용]을 눌러야 반영되고, 그 전에는 [원래대로]로 되돌릴 수 있습니다.")],
    confirm: t("저사양으로 바꾸기"),
  };
}

/** [원래대로] 창 — 저사양을 누르기 전 설정으로(기억이 없으면 그래픽카드 기본값) 세 칸을 되돌린다는 것, [설정 적용]을 눌러야 반영된다는 것. */
function restoreDialog() {
  return {
    title: t("저사양 전 설정으로 되돌릴까요?"),
    items: [t("목소리·감정 분석·음성 인식을 [저사양]을 누르기 전 설정으로 되돌립니다(기억된 값이 없으면 목소리·감정 분석은 그래픽카드, 음성 인식은 켜기)."),
            t("[설정 적용]을 눌러야 반영됩니다.")],
    confirm: t("원래대로 되돌리기"),
  };
```
바꾼 뒤:
```js
  applyStatus((state && state.status) || {});   // 첫 WS 프레임 전에도 "(미적용)" 판정이 맞도록 스냅샷으로 시드
```


- [ ] **Step 4: `character.js` — 컨셉은 묻지 않고 만들고 되돌리는 길을 말한다**

character.js — 머리 주석:

바꾸기 전:
```js
//   · 컨셉 칸이 비어 있지 않으면 덮기 전에 패널 안 창으로 묻고(conceptDialog — 창이 열린 동안 서버가 켜져 막히면 만들지 않는다), 생성 뒤에는
//     [이전 글로 되돌리기]로 한 번 되돌릴 수 있다(보고서 U13)
```
바꾼 뒤:
```js
//   · 컨셉 칸에 글이 있어도 묻지 않고 만든다 — 만든 뒤 [이전 글로 되돌리기]로 한 번 되돌릴 수 있어서다(보고서 U13 — 공통 설계 2026-10-13
//     user-centered-ui §6-2 "확인은 되돌릴 수 없는 동작에만", 계획 8에서 창을 없앴다). 덮었으면 완료 줄이 그 버튼을 말한다
```

character.js — import 줄:

바꾸기 전:
```js
import { cleanStop, serverBusy } from "../service_state.js";
import { confirmDialog } from "../dialog.js";
```
바꾼 뒤:
```js
import { cleanStop, serverBusy } from "../service_state.js";
```

character.js — `init`:

바꾸기 전:
```js
    // 다듬어 둔 컨셉을 버튼 한 번에 잃지 않게 — 비어 있지 않으면 먼저 묻는다(보고서 U13)
    if (concept.value.trim()) {
      const wasApi = apiMode;      // 창이 요금 줄(API_NOTE)을 보였는가 — conceptDialog가 이 값으로 그린다
      if (!(await confirmDialog(conceptDialog(stopBtn)))) return;
      // 창이 열린 동안 서버가 켜지면(로컬 모드 — 상태 프레임) [컨셉 만들기]가 꺼지고 그 까닭 줄과 [서버 잠시 멈추기]가 이미 보인다 — 만들지 않는다.
      // 대화 처리가 외부 서비스로 바뀌었으면(상태 프레임) 창은 요금을 말하지 않았다 — 만들지 않고 결과 줄에 요금과 다시 누를 버튼을 둔다
      if (generating || btn.disabled) return;
      if (apiMode && !wasApi) {
        say(t("묻는 사이 대화 처리가 외부 서비스로 바뀌어 만들지 않았습니다 — 외부 서비스로 만들면 쓴 만큼 요금이 나갑니다. 그래도 만들려면 [컨셉 만들기]를 다시 누르세요"), "log-warning");
        return;
      }
    }
```
바꾼 뒤:
```js
    // 다듬어 둔 컨셉은 덮여도 잃지 않는다 — 만든 뒤 [이전 글로 되돌리기]가 한 번 되돌린다(아래 previousConcept, 그래서 묻지 않는다)
```

character.js — `init`:

바꾸기 전:
```js
      say(pausedHere && !apiMode
        ? t("완료 — 아래 '캐릭터 컨셉' 글을 확인하고 왼쪽 아래 [설정 적용]으로 저장한 뒤 홈에서 [시작]을 누르세요")
        : t("완료 — 아래 '캐릭터 컨셉' 글을 확인하고 왼쪽 아래 [설정 적용]으로 저장하세요"), "log-success");
```
바꾼 뒤:
```js
      const done = pausedHere && !apiMode
        ? t("완료 — 아래 '캐릭터 컨셉' 글을 확인하고 왼쪽 아래 [설정 적용]으로 저장한 뒤 홈에서 [시작]을 누르세요")
        : t("완료 — 아래 '캐릭터 컨셉' 글을 확인하고 왼쪽 아래 [설정 적용]으로 저장하세요");
      // 있던 글을 덮었으면 되돌리는 길도 — 그 버튼은 지금 막 나타났다(묻지 않고 덮는 대신, 계획 8)
      say(previousConcept === null ? done : `${done}. ${t("마음에 들지 않으면 [이전 글로 되돌리기]를 누르세요")}`, "log-success");
```

character.js — `conceptDialog`:

바꾸기 전:
```js
  profiles.init();            // '저장해 둔 캐릭터(프로필)' 카드(맨 아래) — 목록 첫 조회
}

/** [컨셉 만들기] 창(컨셉 글이 비어 있지 않을 때) — 지금 글이 새 글로 바뀌고 만든 뒤 한 번 이전 글로 되돌릴 수 있다는 것(그 버튼은 만든 뒤에야
 *  화면에 나와 대괄호 없이), 외부 서비스로 만들면 그 요금(안내 줄 API_NOTE와 같은 글). 창이 열린 동안 서버가 켜져 [컨셉 만들기]가 꺼지면 닫은 뒤
 *  포커스는 [서버 잠시 멈추기](stopBtn — 막혔을 때 보이는 다음 할 일, refreshGate와 같은 자리). */
function conceptDialog(stopBtn) {
  return {
    title: t("캐릭터 컨셉 글을 새로 만들까요?"),
    items: [t("지금 '캐릭터 컨셉' 글을 새로 만든 글로 바꿉니다."), t("만든 뒤 한 번은 이전 글로 되돌릴 수 있습니다."),
            apiMode && t(API_NOTE)],
    confirm: t("새로 만들기"),
    fallback: stopBtn,
  };
```
바꾼 뒤:
```js
  profiles.init();            // '저장해 둔 캐릭터(프로필)' 카드(맨 아래) — 목록 첫 조회
```


- [ ] **Step 5: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_8_task4.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "저사양으로 바꿨습니다(그래픽카드를 쓰던 목소리·감정 분석은 CPU로, 음성 인식은 끔) — [설정 적용]을 누르면 반영되고, 그 전에는 [원래대로]로 되돌릴 수 있습니다",
    "ctx": "",
    "en": "Switched to Low spec (voice and emotion analysis that used the graphics card now use the CPU, speech recognition off) - press [Apply settings] to take effect, or [Restore] to undo it before that"
  },
  {
    "ko": "목소리·감정 분석·음성 인식을 [저사양] 전 설정으로 되돌렸습니다 — [설정 적용]을 누르면 반영됩니다",
    "ctx": "",
    "en": "Put voice, emotion analysis and speech recognition back to how they were before [Low spec] - press [Apply settings] to take effect"
  },
  {
    "ko": "마음에 들지 않으면 [이전 글로 되돌리기]를 누르세요",
    "ctx": "",
    "en": "If you don't like it, press [Restore previous text]"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 `web: +3 −14`(세 창의 제목·본문·버튼과 옛 결과 줄을 지운다, 1701 → 1690개).

- [ ] **Step 6: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `216 passed`(웹 계약 202·문구 게이트 14)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `45 passed`

자체 점검: Node 문법 검사 — `tabs/llm/provider_mode.js`·`tabs/character.js`.

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js OpenMascotAI_Server/Ui/web/js/tabs/character.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 되돌릴 수 있는 세 동작은 묻지 않는다(공통 설계 §6-2) — 대화 모델 탭 [저사양]·[원래대로]는 폼만 바꾸고 결과 줄이 바뀐 것과 되돌리는 길을, 컨셉 만들기는 있던 글을 덮었으면 [이전 글로 되돌리기]를 말한다, 창을 여는 곳 37 → 34(지우기 셋의 두 번 묻는 창은 그대로)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 5: 서버·웹 — 앞 단계가 마무리로 넘긴 서버 문구

앞 단계 검토가 "마무리에서"로 넘긴 서버 문구를 고친다(모두 기본 화면이나 사이드바 알림에 그대로 보인다):

- 컨셉 만들기(외부 서비스) 실패(`concept_gen.py`): 예전에는 늘 "외부 서비스에 요청하지 못했습니다 — 잠시 뒤 다시 시도해 보세요"라 잔액이 없거나 모델 이름이 틀려도 다시 하라고 했다(3b 후속). 상태 번호로 할 일이 다른 셋만 가른다(연결 확인 `routes/llm_api.py`의 규칙과 같다) — 402·429 "외부 서비스 사용 한도에 걸렸습니다 — 잠시 뒤 다시 해 보고, 계속되면 서비스 계정의 잔액과 사용 한도를 확인하세요", 404 "외부 서비스가 고른 모델을 찾지 못했습니다 — 대화 모델 탭에서 [연결 확인]을 누른 뒤 모델을 다시 고르고 [설정 적용]을 누르세요", 연결 실패 "외부 서비스에 연결하지 못했습니다 — 인터넷 연결을 확인한 뒤 다시 해 보세요". 번호는 예외나 그 원인(`__cause__` — oneshot은 `requests.HTTPError`, Anthropic 어댑터는 `APIStatusError`를 감싼다)에서 읽는다. 원문은 예전처럼 `tech`.
- 홈 '켜는 방법'의 Windows 시작 프로그램 등록·해제 실패(`routes/maintenance.py`): 예외 글이 결과 줄에 그대로 나왔다 → "Windows 시작 프로그램에 등록하지 못했습니다 — 잠시 뒤 다시 켜 보고, 계속되면 백신 프로그램이 막고 있는지 확인하세요"(빼기는 "…빼지 못했습니다 — 잠시 뒤 다시 꺼 보고, …"), 원문은 `tech`와 서버 기록.
- 받을 줄 이름(`Core/LlamaCpp/backend_select.py`·`Core/speech/tts_launcher.py`·`tts_speed.py`): "다운로드 탭에서 llama.cpp (CUDA)를 받으세요"처럼 그 탭에 없는 원래 이름을 가리켰다 → 다운로드 탭에 보이는 줄 이름('대화 엔진 (NVIDIA 전용, 선택)'·'대화 엔진 (모든 그래픽카드)'·'목소리 엔진'·'소리 변환 도구' — 원래 이름은 그 줄의 '▸ 자세히'). 새 게이트 `test_download_advice_names_the_rows_as_shown`이 `Core`의 "다운로드 탭" 문장에 옛 이름이 다시 들어오지 않게 막는다.
- 합친 모델(`lora_merge_service.py`·`tabs/llm/model_select.js`): 사이드바 알림의 "[LoRA 합치기] …"는 버튼이 아닌 대괄호와 'LoRA' 단독 표기였다 → "합친 모델을 만들기 시작했습니다 — {파일}, 예상 {시간}"·"합친 모델을 만들었습니다"·"합친 모델 만들기를 취소했습니다"·"합친 모델을 만들지 못했습니다 — '그래픽카드 세부'의 합친 모델 줄에서 까닭을 확인하세요" 등, 지우기 결과는 서버 문장 그대로. 예상하지 못한 합치기 오류의 상태 줄은 예외 이름 없이 "상태: 실패 — 예상하지 못한 오류로 멈췄습니다. 기록·진단 탭의 서버 기록에서 자세한 내용을 확인하세요"(원문은 서버 기록 — `logger.exception`).

**Files:**
- Modify: `OpenMascotAI_Server/Core/manager/concept_gen.py` (`_run_generation_api`, 새 `_API_FAILURES`·`_api_failure_kind`)
- Modify: `OpenMascotAI_Server/Core/manager/routes/maintenance.py` (import, `put_autostart`)
- Modify: `OpenMascotAI_Server/Core/LlamaCpp/backend_select.py`, `Core/speech/tts_launcher.py`, `Core/speech/tts_speed.py` (받을 줄 이름)
- Modify: `OpenMascotAI_Server/Core/manager/lora_merge_service.py` (`run`), `Ui/web/js/tabs/llm/model_select.js` (`startMerge`·`cancelMerge`·`deleteMerged`·`onMergeEvent`)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_concept_gen.py`, `tests/manager/test_routes_maintenance.py`, `tests/manager/test_autostart.py`, `tests/manager/test_lora_merge_service.py`, `tests/llamacpp/test_llamacpp_backend_select.py`, `tests/manager/test_web_ui_static.py`, `tests/manager/test_basic_view_copy.py`

- [ ] **Step 1: 실패하는 테스트 작성**

test_concept_gen.py 끝에 덧붙인다:

```python


# ── API 모드 실패 중 할 일이 다른 것(관리 패널 3b 후속 — 계획 8) ─────────────────────────────────────────────────────
def _http_failure(status):
    """oneshot이 올리는 꼴 — requests.HTTPError(응답 상태 번호)를 RuntimeError("HTTP nnn — …")로 감싼 예외."""
    import requests
    resp = requests.Response()
    resp.status_code = status
    try:
        raise requests.HTTPError(response=resp)
    except requests.HTTPError as e:
        try:
            raise RuntimeError(f"HTTP {status} — x") from e
        except RuntimeError as wrapped:
            return wrapped


class _StatusError(Exception):
    """Anthropic 어댑터가 감싸는 SDK 오류 대역 — status_code만 있다."""
    def __init__(self, status):
        super().__init__(f"status {status}")
        self.status_code = status


def _anthropic_failure(status):
    try:
        raise _StatusError(status)
    except _StatusError as e:
        try:
            raise RuntimeError(f"Anthropic 오류(HTTP {status}): x") from e
        except RuntimeError as wrapped:
            return wrapped


@pytest.mark.parametrize("make, expected", [
    (lambda: _http_failure(429), "사용 한도에 걸렸습니다"),
    (lambda: _http_failure(402), "사용 한도에 걸렸습니다"),
    (lambda: _anthropic_failure(429), "사용 한도에 걸렸습니다"),
    (lambda: _http_failure(404), "고른 모델을 찾지 못했습니다"),
    (lambda: _anthropic_failure(404), "고른 모델을 찾지 못했습니다"),
    (lambda: __import__("requests").ConnectionError("refused"), "인터넷 연결을 확인한 뒤"),
    (lambda: _http_failure(500), "잠시 뒤 다시 시도해 보세요"),
], ids=["quota-429", "quota-402", "quota-anthropic", "model-404", "model-anthropic", "network", "other-500"])
def test_generate_api_mode_failures_say_what_to_do(api_mode_cfg, monkeypatch, make, expected):
    """외부 서비스로 컨셉을 만들다 실패하면 할 일이 다른 것을 가른다 — 사용 한도(402·429)는 잔액·한도, 모델을 못 찾음(404)은 [연결 확인] 뒤 모델
    다시 고르기, 연결 실패는 인터넷 확인. 그 밖은 예전처럼 "잠시 뒤 다시"(관리 패널 3b 후속 — 예전에는 모두 "잠시 뒤 다시"였다). 원문은 tech."""
    from Core.llm.providers import oneshot
    exc = make()

    def boom(*args, **kwargs):
        raise exc

    monkeypatch.setattr(oneshot, "complete_once", boom)
    with pytest.raises(concept_gen.ConceptGenError, match=expected) as ei:
        asyncio.run(concept_gen.generate({}, _Sup(alive=False), _Bus()))
    assert ei.value.tech and "HTTP" not in str(ei.value)
```


test_routes_maintenance.py 끝에 덧붙인다:

```python



def test_autostart_registration_failure_is_plain_with_details(client, monkeypatch):
    """Windows 시작 프로그램 등록이 실패하면 500 — 홈 결과 알림에는 할 일까지 쉬운 사유(detail_i18n), 원문은 tech(예전에는 예외 글이 사유에
    그대로 들어가 "[WinError 5] …"가 기본 화면에 보였다 — 관리 패널 5d 후속)."""
    monkeypatch.setattr(maintenance.autostart, "supported", lambda: True)

    def boom(_on):
        raise OSError("[WinError 5] denied")

    monkeypatch.setattr(maintenance.autostart, "set_login", boom)
    r = client.put("/api/autostart", json={"login": True})
    assert r.status_code == 500
    body = r.json()
    assert [m["tpl"] for m in body["detail_i18n"]] == [
        "Windows 시작 프로그램에 등록하지 못했습니다 — 잠시 뒤 다시 켜 보고, 계속되면 백신 프로그램이 막고 있는지 확인하세요"]
    assert "WinError" not in body["detail"] and body["tech"] == "OSError: [WinError 5] denied"
    r = client.put("/api/autostart", json={"login": False})
    assert r.status_code == 500 and r.json()["detail_i18n"][0]["tpl"].startswith("Windows 시작 프로그램에서 빼지 못했습니다 — ")
```


같은 실패를 예전 문구(`{0}`에 예외 글)로 고정해 둔 레지스트리 테스트도 새 기대로 바꾼다:

test_autostart.py — `test_autostart_route_explains_a_registry_failure`:

바꾸기 전:
```python
    assert body["detail_i18n"][0]["tpl"] == "Windows 시작 프로그램에 등록하지 못했습니다 — {0}"
```
바꾼 뒤:
```python
    # 기본 화면 사유는 할 일까지 쉬운 한 줄, 레지스트리 원문은 tech에만(관리 패널 5d 후속 — 계획 8)
    assert body["detail_i18n"][0]["tpl"] == ("Windows 시작 프로그램에 등록하지 못했습니다 — 잠시 뒤 다시 켜 보고, 계속되면 백신 "
                                            "프로그램이 막고 있는지 확인하세요")
    assert "access denied" not in body["detail"] and body["tech"] == "PermissionError: access denied"
```


test_lora_merge_service.py — `test_unexpected_exception_is_reported_not_raised`:

바꾸기 전:
```python
    assert last["error_code"] == "unknown" and last["error"] == "RuntimeError" and "RuntimeError" in last["status_text"]
```
바꾼 뒤:
```python
    # 예외 이름은 error에만 — 상태 글(합친 모델 줄)은 쉬운 말과 원문이 있는 곳(서버 기록, 계획 8)
    assert last["error_code"] == "unknown" and last["error"] == "RuntimeError" and "RuntimeError" not in last["status_text"]
    assert "서버 기록" in last["status_text"]
```


test_llamacpp_backend_select.py — `test_reasons_and_errors_carry_templates`:

바꾸기 전:
```python
    assert none.error.i18n["args"][0] == {"tpl": "다운로드 탭 → 필수 파일에서 llama.cpp (Vulkan)을 받으세요",
```
바꾼 뒤:
```python
    # 받으라는 줄은 다운로드 탭에 보이는 이름 그대로(계획 8 — 원래 이름 llama.cpp (Vulkan)은 그 줄의 '▸ 자세히'에만)
    assert none.error.i18n["args"][0] == {"tpl": "다운로드 탭 → 필수 파일에서 '대화 엔진 (모든 그래픽카드)'을 받으세요",
```


test_web_ui_static.py — `test_basic_view_results_reach_the_sidebar_notice`:

바꾸기 전:
```python
    assert 'log(t("[LoRA 합치기] 시작: {0} (예상 {1})", fileName, res.estimate_text || "-"), "log-success")' in sel
    assert 'log(t("[LoRA 합치기] 취소를 요청했습니다"), "log-success")' in sel
```
바꾼 뒤:
```python
    assert 'log(t("합친 모델을 만들기 시작했습니다 — {0}, 예상 {1}", fileName, res.estimate_text || "-"), "log-success")' in sel
    assert 'log(t("합친 모델 만들기 취소를 요청했습니다"), "log-success")' in sel
    # 사이드바 알림에 버튼이 아닌 대괄호·'LoRA' 단독 표기를 싣지 않는다(계획 8 — 예전 "[LoRA 합치기] …")
    assert "[LoRA 합치기]" not in sel
    for text in ("합친 모델을 만들었습니다", "합친 모델 만들기를 취소했습니다",
                 "합친 모델을 만들지 못했습니다 — '그래픽카드 세부'의 합친 모델 줄에서 까닭을 확인하세요"):
        assert f't("{text}")' in sel, text
```


test_basic_view_copy.py 끝에 덧붙인다:

```python



# ── 받기 안내는 다운로드 탭의 줄 이름 그대로(스펙 2026-10-13 control-panel-ui §4-3 — 계획 8) ─────────────────────────────────
# 다운로드 탭 줄 이름은 쉬운 이름('대화 엔진 (NVIDIA 전용, 선택)'·'목소리 엔진'·'소리 변환 도구')이고 원래 이름(llama.cpp·GptSoVits·FFmpeg)은 줄의
# '▸ 자세히'에만 있다 — "다운로드 탭에서 llama.cpp (CUDA)를 받으세요"는 그 탭에서 찾을 수 없는 이름을 가리킨다.
_OLD_ROW_NAMES = ("llama.cpp (CUDA)를", "llama.cpp (Vulkan)을", "GptSoVits를", "FFmpeg를")


def test_download_advice_names_the_rows_as_shown():
    """서버 문구(화면·로그)가 다운로드 탭에서 받으라고 할 때는 그 탭에 보이는 줄 이름을 쓴다 — 원래 엔진 이름이 아니라."""
    problems = []
    for path in sorted((SERVER_DIR / "Core").rglob("*.py")):
        for line, text in _string_literals(path):
            if "다운로드 탭" in text:
                problems += [f"{path.relative_to(SERVER_DIR).as_posix()}:{line}: {old!r} — {text[:70]!r}" for old in _OLD_ROW_NAMES
                             if old in text]
    assert not problems, "\n".join(problems)
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_concept_gen.py tests/manager/test_routes_maintenance.py tests/manager/test_autostart.py tests/manager/test_lora_merge_service.py tests/llamacpp/test_llamacpp_backend_select.py tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: FAIL — `12 failed, 326 passed` — `test_concept_gen.py`의 새 `test_generate_api_mode_failures_say_what_to_do` 여섯(`quota-429`·`quota-402`·`quota-anthropic`·`model-404`·`model-anthropic`·`network` — `other-500`은 지금도 통과), `test_routes_maintenance.py`의 새 `test_autostart_registration_failure_is_plain_with_details`, `test_autostart.py`의 `test_autostart_route_explains_a_registry_failure`(바꾼 기대), `test_lora_merge_service.py`의 `test_unexpected_exception_is_reported_not_raised`, `test_llamacpp_backend_select.py`의 `test_reasons_and_errors_carry_templates`, 웹 계약의 `test_basic_view_results_reach_the_sidebar_notice`, 문구 게이트의 새 `test_download_advice_names_the_rows_as_shown`.

- [ ] **Step 3: 컨셉 만들기 — 할 일이 다른 실패 셋**

concept_gen.py — `_run_generation_api` — 실패 분류:

바꾸기 전:
```python
    except Exception as e:      # noqa: BLE001 — HTTP·연결 오류 등 — 쉬운 문구, 원문은 tech로(HTTP 오류는 상태 번호만)
        err = ConceptGenError(ui_text("외부 서비스에 요청하지 못했습니다 — 잠시 뒤 다시 시도해 보세요"),
                              tech=_api_failure_tech(e))
```
바꾼 뒤:
```python
    except Exception as e:      # noqa: BLE001 — HTTP·연결 오류 등 — 할 일이 다른 것(사용 한도·모델·연결)만 가르고, 원문은 tech로
        err = ConceptGenError(_API_FAILURES.get(_api_failure_kind(e), _API_FAILURE_OTHER), tech=_api_failure_tech(e))
```

concept_gen.py — 새 `_API_FAILURES`·`_api_failure_kind`:

바꾸기 전:
```python
    return {"concept": text.strip()}
```
바꾼 뒤:
```python
    return {"concept": text.strip()}


# API 모드 실패 중 할 일이 다른 것(관리 패널 3b 후속 — 예전에는 늘 "잠시 뒤 다시"였다: 잔액이 없거나 모델 이름이 틀리면 다시 해도 같다).
# 상태 번호 규칙은 연결 확인(routes/llm_api.py _failure_code)과 같다 — 402·429 사용 한도, 404 모델(대화 요청의 404는 주소가 아니라 모델 이름
# — 주소가 틀렸으면 연결 확인이 먼저 막는다). 그 밖은 _API_FAILURE_OTHER
_API_FAILURES = {
    "quota": ui_text("외부 서비스 사용 한도에 걸렸습니다 — 잠시 뒤 다시 해 보고, 계속되면 서비스 계정의 잔액과 사용 한도를 확인하세요"),
    "model": ui_text("외부 서비스가 고른 모델을 찾지 못했습니다 — 대화 모델 탭에서 [연결 확인]을 누른 뒤 모델을 다시 고르고 "
                     "[설정 적용]을 누르세요"),
    "network": ui_text("외부 서비스에 연결하지 못했습니다 — 인터넷 연결을 확인한 뒤 다시 해 보세요"),
}
_API_FAILURE_OTHER = ui_text("외부 서비스에 요청하지 못했습니다 — 잠시 뒤 다시 시도해 보세요")


def _api_failure_kind(e: BaseException) -> str:
    """API 모드 실패 → "quota"·"model"·"network"·""(그 밖). 상태 번호는 예외나 그 원인(oneshot은 requests.HTTPError에서, Anthropic 어댑터는
    APIStatusError에서 RuntimeError로 감싼다 — __cause__)의 response.status_code·status_code에서 읽는다."""
    import requests
    for err in (e, e.__cause__):
        if err is None:
            continue
        if isinstance(err, (requests.ConnectionError, ConnectionError)):
            return "network"
        status = getattr(getattr(err, "response", None), "status_code", None)
        if not isinstance(status, int):
            status = getattr(err, "status_code", None)
        if status in (402, 429):
            return "quota"
        if status == 404:
            return "model"
    return ""
```


- [ ] **Step 4: 자동 시작 등록 실패**

maintenance.py — import 줄:

바꾸기 전:
```python
import asyncio
```
바꾼 뒤:
```python
import asyncio
import logging
```

maintenance.py — import 줄:

바꾸기 전:
```python
from Core.runtime.ui_text import exc_text, tech_value, ui_fields, ui_msgs
```
바꾼 뒤:
```python
from Core.runtime.ui_text import exc_text, tech_value, ui_fields, ui_msgs

logger = logging.getLogger("system.maintenance")
```

maintenance.py — `put_autostart` — 등록 실패:

바꾸기 전:
```python
                problem = (ui_fields("msg", "Windows 시작 프로그램에 등록하지 못했습니다 — {0}", exc_text(e)) if login
                           else ui_fields("msg", "Windows 시작 프로그램에서 빼지 못했습니다 — {0}", exc_text(e)))
                return JSONResponse(status_code=500, content=ui_msgs([problem]))
```
바꾼 뒤:
```python
                # 기본 화면(홈 '켜는 방법' 결과 알림)에는 할 일까지 쉬운 말로, 원문은 tech와 서버 기록(고급 '기록·진단')에만(관리 패널 5d 후속)
                logger.warning(f"Windows 시작 프로그램 {'등록' if login else '해제'} 실패: {exc_text(e)}")   # loc-ignore — 서버 기록(원문)
                problem = (ui_fields("msg", "Windows 시작 프로그램에 등록하지 못했습니다 — 잠시 뒤 다시 켜 보고, 계속되면 백신 "
                                     "프로그램이 막고 있는지 확인하세요") if login
                           else ui_fields("msg", "Windows 시작 프로그램에서 빼지 못했습니다 — 잠시 뒤 다시 꺼 보고, 계속되면 백신 "
                                          "프로그램이 막고 있는지 확인하세요"))
                return JSONResponse(status_code=500, content={**ui_msgs([problem]), **tech_value(e)})
```


- [ ] **Step 5: 받을 줄 이름**

backend_select.py — `_vulkan` — 받을 줄 이름:

바꾸기 전:
```python
                "다운로드 탭 → 필수 파일에서 llama.cpp (Vulkan)을 받으세요"))
```
바꾼 뒤:
```python
                "다운로드 탭 → 필수 파일에서 '대화 엔진 (모든 그래픽카드)'을 받으세요"))
```

backend_select.py — `_cuda` — 받을 줄 이름:

바꾸기 전:
```python
                         ui_text("CUDA 바이너리가 설치되지 않았습니다. 다운로드 탭에서 llama.cpp (CUDA)를 받으세요 ({0})",
                                 detail) if detail else
                         ui_text("CUDA 바이너리가 설치되지 않았습니다. 다운로드 탭에서 llama.cpp (CUDA)를 받으세요"))
```
바꾼 뒤:
```python
                         ui_text("CUDA 바이너리가 설치되지 않았습니다. 다운로드 탭에서 '대화 엔진 (NVIDIA 전용, 선택)'을 받으세요 ({0})",
                                 detail) if detail else
                         ui_text("CUDA 바이너리가 설치되지 않았습니다. 다운로드 탭에서 '대화 엔진 (NVIDIA 전용, 선택)'을 받으세요"))
```


tts_launcher.py — `main`:

바꾸기 전:
```python
        print(f"❌ TTS 서버 파일(api_v2.py)이 없습니다: {API_V2_PATH} — 다운로드 탭 → 필수 파일에서 GptSoVits를 받으세요")
```
바꾼 뒤:
```python
        print(f"❌ TTS 서버 파일(api_v2.py)이 없습니다: {API_V2_PATH} — 다운로드 탭 → 필수 파일에서 '목소리 엔진'을 받으세요")
```


tts_speed.py — `apply_speed`:

바꾸기 전:
```python
        _warn_once("missing", "⚠️ [말 속도] ffmpeg를 찾지 못해 원래 속도로 재생합니다 — 다운로드 탭에서 FFmpeg를 받으세요")   # loc-ignore — 로그
```
바꾼 뒤:
```python
        _warn_once("missing", "⚠️ [말 속도] ffmpeg를 찾지 못해 원래 속도로 재생합니다 — 다운로드 탭에서 '소리 변환 도구'를 받으세요")   # loc-ignore — 로그
```


- [ ] **Step 6: 합친 모델 — 상태 줄과 알림**

lora_merge_service.py — `run` — 예상하지 못한 오류:

바꾸기 전:
```python
            self._report(**ui_fields("status_text", "상태: 에러 ({0})", type(e).__name__))
```
바꾼 뒤:
```python
            # 예외 이름은 상태 줄에 싣지 않는다(error에만) — 원문은 아래 logger.exception이 서버 기록에 남긴다
            self._report(**ui_fields("status_text", "상태: 실패 — 예상하지 못한 오류로 멈췄습니다. 기록·진단 탭의 서버 기록에서 "
                                                    "자세한 내용을 확인하세요"))
```


model_select.js — `startMerge`:

바꾸기 전:
```js
    log(t("[LoRA 합치기] 시작: {0} (예상 {1})", fileName, res.estimate_text || "-"), "log-success");
  } catch (err) {
    log(t("[LoRA 합치기] 시작 실패: {0}", tErr(err)), "log-error");
```
바꾼 뒤:
```js
    log(t("합친 모델을 만들기 시작했습니다 — {0}, 예상 {1}", fileName, res.estimate_text || "-"), "log-success");
  } catch (err) {
    log(t("합친 모델을 만들기 시작하지 못했습니다: {0}", tErr(err)), "log-error");
```

model_select.js — `cancelMerge`:

바꾸기 전:
```js
    log(t("[LoRA 합치기] 취소를 요청했습니다"), "log-success");
  } catch (err) {
    log(t("[LoRA 합치기] 취소 실패: {0}", tErr(err)), "log-error");
```
바꾼 뒤:
```js
    log(t("합친 모델 만들기 취소를 요청했습니다"), "log-success");
  } catch (err) {
    log(t("합친 모델 만들기를 취소하지 못했습니다: {0}", tErr(err)), "log-error");
```

model_select.js — `deleteMerged`:

바꾸기 전:
```js
      log(t("[LoRA 합치기] {0}", tMsg(res, "message")));
    } catch (err) {
      log(t("[LoRA 합치기] 삭제 실패: {0}", tErr(err)), "log-error");
```
바꾼 뒤:
```js
      log(tMsg(res, "message"), "log-success");   // 서버의 한 문장("합친 모델을 지웠습니다"·"지울 파일이 없습니다")
    } catch (err) {
      log(t("합친 모델을 지우지 못했습니다: {0}", tErr(err)), "log-error");
```

model_select.js — `onMergeEvent`:

바꾸기 전:
```js
  if (p.done || p.error_code) {
    const css = p.done ? "log-info" : (p.error_code === "cancelled" ? "log-warning" : "log-error");
    log(t("[LoRA 합치기] {0}", tMsg(p, "status_text")), css);
  }
```
바꾼 뒤:
```js
  // 끝난 결과는 짧은 한 문장 — 파일·크기·걸린 시간·실패 사유는 합친 모델 줄의 상태 글(status_text)이 말한다. 예전에는 상태 글 앞에 대괄호
  // 꼬리표를 붙여 버튼이 아닌 대괄호와 'LoRA' 단독 표기가 사이드바 알림에 나왔다(관리 패널 마무리 — 계획 8)
  if (p.done) log(t("합친 모델을 만들었습니다"), "log-success");
  else if (p.error_code === "cancelled") log(t("합친 모델 만들기를 취소했습니다"), "log-warning");
  else if (p.error_code) log(t("합친 모델을 만들지 못했습니다 — '그래픽카드 세부'의 합친 모델 줄에서 까닭을 확인하세요"), "log-error");
```


- [ ] **Step 7: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_8_task5.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "CUDA 바이너리가 설치되지 않았습니다. 다운로드 탭에서 '대화 엔진 (NVIDIA 전용, 선택)'을 받으세요",
    "ctx": "",
    "en": "The CUDA binaries aren't installed. Download 'Chat engine (NVIDIA only, optional)' in the Downloads tab"
  },
  {
    "ko": "CUDA 바이너리가 설치되지 않았습니다. 다운로드 탭에서 '대화 엔진 (NVIDIA 전용, 선택)'을 받으세요 ({0})",
    "ctx": "",
    "en": "The CUDA binaries aren't installed. Download 'Chat engine (NVIDIA only, optional)' in the Downloads tab ({0})"
  },
  {
    "ko": "다운로드 탭 → 필수 파일에서 '대화 엔진 (모든 그래픽카드)'을 받으세요",
    "ctx": "",
    "en": "Download 'Chat engine (any graphics card)' under Essential files in the Downloads tab"
  },
  {
    "ko": "Windows 시작 프로그램에 등록하지 못했습니다 — 잠시 뒤 다시 켜 보고, 계속되면 백신 프로그램이 막고 있는지 확인하세요",
    "ctx": "",
    "en": "Couldn't add it to the Windows startup programs - try turning it on again in a moment, and if it keeps happening, check whether antivirus software is blocking it"
  },
  {
    "ko": "Windows 시작 프로그램에서 빼지 못했습니다 — 잠시 뒤 다시 꺼 보고, 계속되면 백신 프로그램이 막고 있는지 확인하세요",
    "ctx": "",
    "en": "Couldn't remove it from the Windows startup programs - try turning it off again in a moment, and if it keeps happening, check whether antivirus software is blocking it"
  },
  {
    "ko": "상태: 실패 — 예상하지 못한 오류로 멈췄습니다. 기록·진단 탭의 서버 기록에서 자세한 내용을 확인하세요",
    "ctx": "",
    "en": "Status: failed - it stopped with an unexpected error. See the details in the server log on the Logs & diagnostics tab"
  },
  {
    "ko": "외부 서비스 사용 한도에 걸렸습니다 — 잠시 뒤 다시 해 보고, 계속되면 서비스 계정의 잔액과 사용 한도를 확인하세요",
    "ctx": "",
    "en": "The external service's usage limit was reached - try again in a moment, and if it keeps happening, check the balance and usage limits of your service account"
  },
  {
    "ko": "외부 서비스가 고른 모델을 찾지 못했습니다 — 대화 모델 탭에서 [연결 확인]을 누른 뒤 모델을 다시 고르고 [설정 적용]을 누르세요",
    "ctx": "",
    "en": "The external service couldn't find the chosen model - press [Check connection] on the Chat model tab, choose the model again and press [Apply settings]"
  },
  {
    "ko": "외부 서비스에 연결하지 못했습니다 — 인터넷 연결을 확인한 뒤 다시 해 보세요",
    "ctx": "",
    "en": "Couldn't connect to the external service - check the internet connection and try again"
  },
  {
    "ko": "합친 모델 만들기 취소를 요청했습니다",
    "ctx": "",
    "en": "Asked to cancel building the merged model"
  },
  {
    "ko": "합친 모델 만들기를 취소하지 못했습니다: {0}",
    "ctx": "",
    "en": "Couldn't cancel building the merged model: {0}"
  },
  {
    "ko": "합친 모델 만들기를 취소했습니다",
    "ctx": "",
    "en": "Canceled building the merged model"
  },
  {
    "ko": "합친 모델을 만들기 시작하지 못했습니다: {0}",
    "ctx": "",
    "en": "Couldn't start building the merged model: {0}"
  },
  {
    "ko": "합친 모델을 만들기 시작했습니다 — {0}, 예상 {1}",
    "ctx": "",
    "en": "Started building the merged model - {0}, estimated {1}"
  },
  {
    "ko": "합친 모델을 만들었습니다",
    "ctx": "",
    "en": "Built the merged model"
  },
  {
    "ko": "합친 모델을 만들지 못했습니다 — '그래픽카드 세부'의 합친 모델 줄에서 까닭을 확인하세요",
    "ctx": "",
    "en": "Couldn't build the merged model - see why on the merged model row under 'Graphics card details'"
  },
  {
    "ko": "합친 모델을 지우지 못했습니다: {0}",
    "ctx": "",
    "en": "Couldn't delete the merged model: {0}"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 `web: +17 −12`(1690 → 1695개).

- [ ] **Step 8: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_concept_gen.py tests/manager/test_routes_maintenance.py tests/manager/test_autostart.py tests/manager/test_lora_merge_service.py tests/llamacpp/test_llamacpp_backend_select.py tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py tests/speech/test_tts_launcher.py tests/speech/test_tts_speed.py -q -p no:cacheprovider`
Expected: PASS — `371 passed`(웹 계약 202·문구 게이트 15)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `45 passed`

자체 점검: Node 문법 검사 — `tabs/llm/model_select.js`.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/concept_gen.py OpenMascotAI_Server/Core/manager/routes/maintenance.py OpenMascotAI_Server/Core/LlamaCpp/backend_select.py OpenMascotAI_Server/Core/speech/tts_launcher.py OpenMascotAI_Server/Core/speech/tts_speed.py OpenMascotAI_Server/Core/manager/lora_merge_service.py OpenMascotAI_Server/Ui/web/js/tabs/llm/model_select.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_concept_gen.py OpenMascotAI_Server/tests/manager/test_routes_maintenance.py OpenMascotAI_Server/tests/manager/test_autostart.py OpenMascotAI_Server/tests/manager/test_lora_merge_service.py OpenMascotAI_Server/tests/llamacpp/test_llamacpp_backend_select.py OpenMascotAI_Server/tests/manager/test_web_ui_static.py OpenMascotAI_Server/tests/manager/test_basic_view_copy.py
git commit -m "fix(server,web): 마무리로 넘긴 서버 문구 — 컨셉 만들기 API 실패는 사용 한도·모델 없음·연결 실패를 갈라 할 일을, 자동 시작 등록 실패는 쉬운 한 줄(원문은 자세히·서버 기록), 받으라는 줄은 다운로드 탭에 보이는 이름으로(게이트), 합친 모델 알림에서 [LoRA 합치기] 꼬리표와 예외 이름을 뺀다

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 6: 웹 — 부팅 실패·다시 연결·새로 읽기에서 사용자를 잃지 않게

- 부팅 실패 카드(`main.js` `showBootFailure`): 관리 패널에 닿지 못했을 때 사유 줄은 `api.js`의 공용 문장("관리 패널과 연결이 끊겼습니다 — 관리 패널 창을 다시 열어 보세요")인데 그 아래에 다른 할 일("관리 패널 창(openmascotai.py)이 켜져 있는지 …")을 덧붙이고, 사유가 없으면 "관리 서버가 응답하지 않습니다."라고 해 두 안내가 엇갈렸다(관리 패널 5d 최종 검토). 이제 사유는 한 줄 — 서버가 사유를 주면 그 글(공용 연결 문장 포함), 화면 쪽 오류(부팅 코드의 예외)는 "관리 패널 화면을 준비하지 못했습니다 — [다시 시도]를 눌러 보고, 계속되면 관리 패널을 다시 켜 보세요" — 이고 원문(예외 글·`tech`)은 카드의 '▸ 자세히'(공용 `details.js`)에만. "사유: {원문}"·'관리 서버'·`openmascotai.py`는 화면에 없다.
- 탭 하나의 실패(`showTabFailure`): 목소리·듣기 탭은 두 모듈이 나눠 그린다 — 음성 인식만 실패해도 "이 탭의 설정은 저장에서 제외"라고 과장했다(2단계 Task 8 검토). 그 부분 이름(`PART_NAMES` — '목소리'·'음성 인식')으로 "이 탭의 음성 인식 부분을 불러오지 못했습니다"·"음성 인식 설정은 저장에서 빠지고 저장된 값은 그대로 둡니다 — [다시 시도]를 눌러 보세요", 알림도 그 부분. 원문은 '▸ 자세히'.
- 사유 없는 응답(본문 없는 500 등): `tErr`가 요청 원문("GET /api/state → 500")을 기본 화면 알림에 보였다(3a·3b 후속) → `api.js`의 `NO_REASON` "관리 패널이 처리하지 못했습니다 — 잠시 뒤 다시 해 보세요". 원문은 `err.message`에 남아 부르는 쪽이 '▸ 자세히'·서버 기록에 둔다.
- '관리 서버'를 금지어로(`scripts/ui/terms.json` — 규칙 `g-server-names-ko`·`en`과 용어 사전 '관리 패널'의 옛 이름): 기본 화면·창·서버 문구 게이트와 수집기가 모두 잡는다(6단계 Task 7 검토 — 다른 창 문구 게이트에 그 규칙이 없었다). 캐릭터 앱 문구 게이트(`scripts/ui/check_client_copy.py`)도 같은 규칙을 읽는다 — 이 변경으로 새 위반이 없는지 Step 6에서 본다.
- 패널이 스스로 새로 읽은 뒤 포커스(5d 최종 검토 — 모든 탭이 body에서 시작했다): `reloadPage({focus})`로 넘긴 자리(언어 버튼 `lang-btn`, 프로필 불러오기의 카드 제목 `ch-profiles-title`)가 보이면 그리로, 아니면 지금 탭 버튼으로(`focusAfterReload` — 받을 수 없는 요소에는 `tabindex="-1"`). 데이터 탭 결과는 그 뒤 `sql.js`가 그 카드 제목으로 옮긴다(5d 그대로). 브라우저 새로 고침(F5)은 넘긴 것이 없어 처음 연 것과 같다(브라우저 기본 — 바꾸지 않는다).
- 다시 연결: 관리 패널이 다시 켜졌으면(업데이트 적용 등) 알려 둔 미적용 상태가 없다 — 다시 붙을 때마다 다시 알리고(`on("reconnect", reportDirty)`, 7단계 후속), 웹소켓이 열릴 때마다 받는 중인 다운로드를 `/api/state`로 다시 맞춘다(`resyncDownloads` — 끊긴 동안 끝난 받기를 [프로그램 종료] 창이 말하던 것, 5b 최종 검토).
- 작은 것: 언어 저장 실패는 "언어를 저장하지 못했습니다 — 잠시 뒤 다시 눌러 보세요"(원문은 서버 기록 줄 끝), 부팅 중 로그창이 생기기 전에 온 줄은 받아 두었다가 붙이고(`logs.js` — 200줄까지, 1단계 최종 검토: 부팅 중 스위치 저장 실패 줄이 버려졌다), `view.install`은 한 번만 배선한다(두 번이면 클릭 하나에 두 번 바뀐다).

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (import, 새 `PART_NAMES`, 다시 연결, 언어 버튼, 새 `resyncDownloads`, `failureCard`·새 `prependFailure`, `showBootFailure`·`showTabFailure`·새 `focusAfterReload`, `boot`)
- Modify: `OpenMascotAI_Server/Ui/web/js/api.js` (새 `NO_REASON`), `Ui/web/js/i18n.js` (`tErr`), `Ui/web/js/reload.js` (`reloadPage` 주석 — `focus`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js` (`loadProfile` — 새로 읽은 뒤 포커스), `Ui/web/js/tabs/logs.js` (부팅 전 줄), `Ui/web/js/view.js` (`install` 한 번)
- Modify: `scripts/ui/terms.json` ('관리 서버')
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`, `scripts/ui/test_check_simple_view.py`

- [ ] **Step 1: 실패하는 테스트 작성**

부팅 실패·실패한 탭·연결 실패 문장을 고정하던 테스트를 새 꼴로 고치고, 부팅·다시 연결·새로 읽기를 한데 보는 새 계약(`test_boot_reconnect_and_reload_never_leave_the_user_lost`)과 '관리 서버' 규칙 테스트를 더한다.

test_web_ui_static.py — `test_boot_failure_ws_banner_and_hidden_polling`:

바꾸기 전:
```python
    assert "showBootFailure(tErr(err)" in boot and "showTabFailure(name, err)" in boot
```
바꾼 뒤:
```python
    assert "showBootFailure(err);" in boot and "showTabFailure(name, err)" in boot
```

test_web_ui_static.py — `test_failed_tab_is_left_out_of_saving`:

바꾸기 전:
```python
    assert 't("{0} 탭 초기화 실패로 이 탭의 설정은 저장에서 제외됩니다(저장된 값은 그대로 둡니다)"' in main
    assert 't("이 탭의 설정은 저장에서 제외되고, 저장된 값은 그대로 둡니다.")' in _fn_body(main, "function showTabFailure(")
```
바꾼 뒤:
```python
    assert 't("{0} 탭을 불러오지 못해 그 탭의 설정은 저장에서 뺍니다 — 저장된 값은 그대로입니다"' in main
    assert ('t("이 탭의 설정은 저장에서 빠지고 저장된 값은 그대로 둡니다 — [다시 시도]를 눌러 보세요")'
            in _fn_body(main, "function showTabFailure("))
```

test_web_ui_static.py — `test_unreachable_manager_is_reported_in_plain_words`:

바꾸기 전:
```python
    assert "openmascotai.py" in boot_fail and "[다시 시도]" in boot_fail
```
바꾼 뒤:
```python
    # 끊겼으면 api.js의 공용 문장 하나뿐 — 다른 할 일(프로그램 파일 이름)·'관리 서버'를 덧붙이지 않는다(관리 패널 5d 최종 검토 — 계획 8)
    assert "openmascotai.py" not in boot_fail and "관리 서버" not in boot_fail and "tErr(err)" in boot_fail
    assert "[다시 시도]" in boot_fail
```

test_web_ui_static.py — `test_main_and_home_confirms_are_panel_dialogs`:

바꾸기 전:
```python
    assert 'report(t("언어를 저장하지 못했습니다: {0}", tErr(err)), "log-error");' in lang
```
바꾼 뒤:
```python
    assert 'report(t("언어를 저장하지 못했습니다 — 잠시 뒤 다시 눌러 보세요"), "log-error", tErr(err));' in lang
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_boot_reconnect_and_reload_never_leave_the_user_lost():
    """계획 8 — 부팅·다시 연결·새로 읽기의 마무리(관리 패널 1단계·5b·5d·7단계 후속):
    · 부팅 실패 카드는 쉬운 한 줄과 '▸ 자세히'(원문) — "사유: <원문>"·'관리 서버'·프로그램 파일 이름을 기본 화면에 내지 않는다.
    · 한 탭을 둘이 나눠 그리는 모듈(목소리·음성 인식)의 실패는 "이 탭"이 아니라 그 부분 이름으로.
    · 사유 없는 응답(본문 없는 500)은 tErr가 쉬운 한 줄로 — "POST /api/… → 500" 요청 원문은 기본 화면에 나오지 않는다.
    · 새로 읽은 뒤 포커스는 body가 아니라 넘겨받은 자리(언어 버튼·프로필 카드 제목) 또는 지금 탭 버튼.
    · 다시 붙으면 저장하지 않은 입력·미적용 여부를 다시 알리고(관리 패널이 다시 켜졌을 수 있다), 받는 중 목록을 /api/state로 다시 맞춘다.
    · 로그창이 생기기 전에 온 줄은 받아 두었다가 붙이고, '고급 설정 보기' 배선은 한 번만."""
    main = _read("main.js")
    card = _fn_body(main, "function failureCard(")
    assert 'card.insertAdjacentHTML("beforeend", moreHtml(`${id}-more`));' in card
    assert "fillMore(`${card.id}-more`, tech);" in _fn_body(main, "function prependFailure(")
    boot_fail = _fn_body(main, "function showBootFailure(")
    assert 't("사유: {0}"' not in main, "원문은 '▸ 자세히'에만"
    assert ('t("관리 패널 화면을 준비하지 못했습니다 — [다시 시도]를 눌러 보고, 계속되면 관리 패널을 다시 켜 보세요")' in boot_fail)
    assert "boot().catch((err) => showBootFailure(err));" in main
    assert re.search(r'const PART_NAMES = \{\n  ttsfilter: "목소리", // loc-key\n  asr: "음성 인식", // loc-key\n\};', main)
    tab_fail = _fn_body(main, "function showTabFailure(")
    assert 't("이 탭의 {0} 부분을 불러오지 못했습니다", part)' in tab_fail
    assert 't("{0} 탭의 {1} 부분을 불러오지 못해 그 설정은 저장에서 뺍니다 — 저장된 값은 그대로입니다"' in main
    i18n = _read("i18n.js")
    t_err = _fn_body(i18n, "export function tErr(")
    assert "if (err && !err.detail && err.status) return t(NO_REASON);" in t_err
    assert (t_err.index("return err.detailI18n.map(") < t_err.index("return t(NO_REASON);")
            < t_err.index("return t((err && (err.detail || err.message))")), "서버 사유가 먼저, 원문 폴백은 끝"
    assert 'import { api, NO_REASON } from "./api.js";' in i18n
    assert ('export const NO_REASON = "관리 패널이 처리하지 못했습니다 — 잠시 뒤 다시 해 보세요"; // loc-key'
            in _read("api.js"))
    # 새로 읽은 뒤 포커스
    focus = _fn_body(main, "function focusAfterReload(")
    for needle in ("el.getClientRects().length", 'el.setAttribute("tabindex", "-1");', "document.activeElement === el",
                   'document.querySelector(".nav-btn.active")', "btn.focus();"):
        assert needle in focus, needle
    boot = main[main.index("async function boot()"):]
    assert boot.index("if (back && back.tab) showTab(back.tab);") < boot.index("if (back) focusAfterReload(back.focus);") < \
        boot.index("connect();")
    assert 'reloadPage({ tab: activeTab(), focus: "lang-btn" });' in main
    assert 'reloadPage({ tab: "character", focus: "ch-profiles-title",' in _read("tabs/character/profiles.js")
    assert 'id="ch-profiles-title"' in _read("tabs/character/profiles.js")
    assert "focus?" in _read("reload.js")
    # 다시 붙을 때
    assert 'on("reconnect", reportDirty);' in main
    assert 'on("open", resyncDownloads);' in main
    resync = _fn_body(main, "async function resyncDownloads(")
    assert 'api.get("/api/state")' in resync and "runningDownloads.clear();" in resync and "trackDownload(p)" in resync
    # 로그창 전의 줄·스위치 배선 한 번
    logs = _read("tabs/logs.js")
    append_log = _fn_body(logs, "export function appendLog(")
    assert "if (early.length < EARLY_MAX) early.push(p);" in append_log
    assert "for (const p of early.splice(0)) appendLog(p);" in _fn_body(logs, "export function init(")
    install = _fn_body(_read("view.js"), "export function install(")
    assert install.index("if (installed) return;") < install.index("installed = true;") < install.index("addEventListener")
```


test_check_simple_view.py 끝에 덧붙인다:

```python



@pytest.mark.parametrize("text, lang", [("관리 서버가 응답하지 않습니다", "ko"), ("관리서버 연결", "ko"),
                                        ("The management server is not responding", "en")],
                         ids=["ko-sentence", "ko-no-space", "en"])
def test_management_server_is_not_a_glossary_name(terms, text, lang):
    """서버 쪽 이름은 '서버'·'관리 패널' 둘뿐이다(공통 설계 §5-2) — '관리 서버'('management server')도 기본 화면에 쓰지 않는다(관리 패널 마무리 —
    계획 8: 예전에는 창 글 게이트만 따로 찾았고 부팅 실패 카드의 "관리 서버가 응답하지 않습니다."는 빠져나갔다)."""
    assert rule_ids(text, lang, terms) == [f"g-server-names-{lang}"]
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: FAIL — `5 failed, 198 passed` — `test_boot_failure_ws_banner_and_hidden_polling`·`test_failed_tab_is_left_out_of_saving`·`test_unreachable_manager_is_reported_in_plain_words`·`test_main_and_home_confirms_are_panel_dialogs`·새 `test_boot_reconnect_and_reload_never_leave_the_user_lost`.

Run(저장소 루트): `$PY -m pytest scripts/ui/test_check_simple_view.py -q -p no:cacheprovider`
Expected: FAIL — `3 failed, 82 passed` — 새 `test_management_server_is_not_a_glossary_name`의 셋(`ko-sentence`·`ko-no-space`·`en`).

- [ ] **Step 3: `api.js`·`i18n.js` — 사유 없는 응답**

api.js — `NETWORK_FAILURE`:

바꾸기 전:
```js
const NETWORK_FAILURE = "관리 패널과 연결이 끊겼습니다 — 관리 패널 창을 다시 열어 보세요"; // loc-key
```
바꾼 뒤:
```js
const NETWORK_FAILURE = "관리 패널과 연결이 끊겼습니다 — 관리 패널 창을 다시 열어 보세요"; // loc-key
// 관리 패널이 답했지만 사유가 없을 때(본문 없는 500 등)의 쉬운 한 줄 — 원문 키(i18n.js tErr가 쓴다). 요청 원문("GET /api/state → 500")은
// err.message에 남아 부르는 쪽이 '▸ 자세히'·서버 기록에만 둔다(관리 패널 3a·3b 후속 — 예전에는 그 원문이 기본 화면 알림에 나왔다)
export const NO_REASON = "관리 패널이 처리하지 못했습니다 — 잠시 뒤 다시 해 보세요"; // loc-key
```


i18n.js — import 줄:

바꾸기 전:
```js
import { api } from "./api.js";
```
바꾼 뒤:
```js
import { api, NO_REASON } from "./api.js";
```

i18n.js — `tErr`:

바꾸기 전:
```js
  }
  return t((err && (err.detail || err.message)) || "");
```
바꾼 뒤:
```js
  }
  // 관리 패널이 답했는데 사유가 없는 응답(본문 없는 500 등 — api.js가 err.status만 단다)은 쉬운 한 줄 — 요청 원문("POST /api/… → 500")은
  // 기본 화면에 내지 않는다(err.message — 부르는 쪽이 '▸ 자세히'·서버 기록에 둔다)
  if (err && !err.detail && err.status) return t(NO_REASON);
  return t((err && (err.detail || err.message)) || "");
```


- [ ] **Step 4: `main.js` — 실패 카드·부분 이름·포커스·다시 연결**

main.js — import 줄:

바꾸기 전:
```js
import { notify, rewriteNotice } from "./notice.js";
```
바꾼 뒤:
```js
import { notify, rewriteNotice } from "./notice.js";
import { fillMore, moreHtml } from "./details.js";
```

main.js — `NAV_OF` 아래 — 새 `PART_NAMES`:

바꾸기 전:
```js
const NAV_OF = { asr: "ttsfilter" };
```
바꾼 뒤:
```js
const NAV_OF = { asr: "ttsfilter" };

// 한 탭을 둘이 나눠 그리는 모듈의 부분 이름(원문 — 쓰는 곳에서 t()) — 그 부분만 부팅에 실패하면 실패 카드·알림이 "이 탭"이 아니라 그 부분을
// 말한다(목소리·듣기 탭: 목소리 카드는 ttsfilter, 듣기 카드는 asr — 관리 패널 2단계 Task 8 검토, 예전에는 음성 인식만 실패해도 "이 탭의 설정은
// 저장에서 제외"라고 했다)
const PART_NAMES = {
  ttsfilter: "목소리", // loc-key
  asr: "음성 인식", // loc-key
};
```

main.js — `reportDirty` 구독 — 다시 붙을 때:

바꾸기 전:
```js
unsaved.onChange(reportDirty);
```
바꾼 뒤:
```js
unsaved.onChange(reportDirty);
// 관리 패널(이 페이지를 띄운 서버)이 다시 켜졌으면(업데이트 적용 등) 알려 둔 값이 없다 — 다시 붙을 때마다 다시 알린다(관리 패널 7단계 후속)
on("reconnect", reportDirty);
```

main.js — 언어 버튼 — 저장 실패·포커스:

바꾸기 전:
```js
      report(t("언어를 저장하지 못했습니다: {0}", tErr(err)), "log-error");   // 사이드바 알림·System 로그 — 페이지는 그대로(새로 읽지 않는다)
      return;
    }
  }
  reloadPage({ tab: activeTab() });   // 묻고 동의했으니 beforeunload 경고는 내지 않는다(reloadPage가 기준선을 다시 잡는다)
```
바꾼 뒤:
```js
      // 사이드바 알림은 할 일까지 쉬운 한 줄, 원문은 서버 기록 줄 끝에만 — 페이지는 그대로(새로 읽지 않는다)
      report(t("언어를 저장하지 못했습니다 — 잠시 뒤 다시 눌러 보세요"), "log-error", tErr(err));
      return;
    }
  }
  // 묻고 동의했으니 beforeunload 경고는 내지 않는다(reloadPage가 기준선을 다시 잡는다). 새로 읽은 뒤 포커스는 이 버튼으로(focusAfterReload)
  reloadPage({ tab: activeTab(), focus: "lang-btn" });
```

main.js — `trackDownload` 아래 — 새 `resyncDownloads`:

바꾸기 전:
```js
on("download_progress", trackDownload);
```
바꾼 뒤:
```js
on("download_progress", trackDownload);

/** 받는 중인 다운로드 목록을 /api/state로 다시 맞춘다 — 웹소켓이 열릴 때마다(처음·다시 붙을 때). 끊긴 동안 끝나거나 시작된 받기를 놓치면
 *  [프로그램 종료] 창이 없는 다운로드를 말하거나 진행 중인 것을 빠뜨렸다(관리 패널 5b 최종 검토). 읽지 못하면 지난 목록을 둔다. */
async function resyncDownloads() {
  try {
    const state = await api.get("/api/state");
    runningDownloads.clear();
    for (const p of Object.values(state.downloads || {})) trackDownload(p);
  } catch (_) { /* 다음 진행 메시지가 다시 맞춘다 */ }
}
on("open", resyncDownloads);
```

main.js — `failureCard` 위 주석·머리:

바꾸기 전:
```js
/** 실패 카드 한 장 — 제목·사유·(있으면) 안내 한 줄·[다시 시도](페이지 새로 읽기 — retryLoad). 문구는 이미 번역된 값으로 받는다(textContent로만
 *  넣는다). */
function failureCard(id, title, reason, note = "") {
```
바꾼 뒤:
```js
/** 실패 카드 한 장 — 제목·사유·(있으면) 안내 한 줄·'▸ 자세히'(tech — 원문 줄 목록, 비면 숨는다)·[다시 시도](페이지 새로 읽기 — retryLoad).
 *  문구는 이미 번역된 값으로 받는다(textContent로만 넣는다 — '▸ 자세히' 틀은 고정 문구뿐인 details.js moreHtml, 원문은 fillMore가 글로 넣는다). */
function failureCard(id, title, reason, note = "", tech = []) {
```

main.js — `failureCard` — '▸ 자세히' 틀:

바꾸기 전:
```js
  }
  const retry = document.createElement("button");
```
바꾼 뒤:
```js
  }
  card.insertAdjacentHTML("beforeend", moreHtml(`${id}-more`));
  const retry = document.createElement("button");
```

main.js — `failureCard` 아래 — 새 `prependFailure`:

바꾸기 전:
```js
  return card;
```
바꾼 뒤:
```js
  return card;
}

/** 실패 카드를 구역 맨 위에 넣고 '▸ 자세히'를 채운다(카드가 문서에 붙은 뒤 — fillMore는 id로 찾는다). */
function prependFailure(section, card, tech) {
  section.prepend(card);
  fillMore(`${card.id}-more`, tech);
```

main.js — `showBootFailure`·`showTabFailure`, 새 `focusAfterReload`:

바꾸기 전:
```js
 * 부팅 실패 — 상태·설정을 못 읽으면 탭이 빈 채로 남으므로 홈(모니터링 탭) 맨 위에 사유와 [다시 시도]를 보인다.
 * 관리 서버에 닿지도 못했으면(network) 사유는 api.js의 사람 말("관리 패널과 연결이 끊겼습니다 — …")이고 할 일을 한 줄 덧붙인다.
 */
function showBootFailure(reason, network = false) {
  if (document.getElementById("boot-error")) return;
  showTab("monitoring");
  const section = document.getElementById("tab-monitoring");
  if (section) section.prepend(failureCard("boot-error", t("관리 패널을 불러오지 못했습니다"),
                                           reason ? t("사유: {0}", reason) : t("관리 서버가 응답하지 않습니다."),
                                           network ? t("관리 패널 창(openmascotai.py)이 켜져 있는지 확인한 뒤 [다시 시도]를 누르세요.") : ""));
}

/** 탭 하나의 초기화 실패 — 그 탭에만 사유와 [다시 시도]를 보이고 나머지 탭은 계속 쓴다(그 탭은 저장에서 빠진다).
 *  다른 탭 안 자기 자리(#<이름>-root — 목소리 탭의 ttsfilter-root·asr-root)가 있으면 거기에, 없으면 탭 구역 맨 위에. */
function showTabFailure(name, err) {
  const section = document.getElementById(`${name}-root`) || document.getElementById(`tab-${navOf(name)}`);
  if (section) section.prepend(failureCard(`tab-error-${name}`, t("이 탭을 불러오지 못했습니다"),
                                           t("사유: {0}", (err && err.message) || String(err)),
                                           t("이 탭의 설정은 저장에서 제외되고, 저장된 값은 그대로 둡니다.")));
```
바꾼 뒤:
```js
 * 부팅 실패 — 상태·설정을 못 읽으면 탭이 빈 채로 남으므로 홈 맨 위에 쉬운 사유 한 줄과 [다시 시도]를 보이고 원문은 '▸ 자세히'에 둔다.
 * 관리 패널에 닿지도 못했으면(err.network) 사유는 api.js의 공용 문장("관리 패널과 연결이 끊겼습니다 — 관리 패널 창을 다시 열어 보세요")
 * 하나뿐이다 — 예전에는 그 아래에 다른 할 일("관리 패널 창(openmascotai.py)이 켜져 있는지 …")과 '관리 서버'를 덧붙여 두 안내가 엇갈렸다
 * (관리 패널 5d 최종 검토). 서버가 사유를 주면 그 글, 사유 없는 응답(tErr의 쉬운 한 줄)·화면 쪽 오류(부팅 코드의 예외)는 다시 시도하라는 글.
 */
function showBootFailure(err) {
  if (document.getElementById("boot-error")) return;
  showTab("monitoring");
  const section = document.getElementById("tab-monitoring");
  if (!section) return;
  const fromServer = Boolean(err && (err.network || err.detail || Array.isArray(err.detailI18n)));
  const reason = fromServer ? tErr(err)
    : t("관리 패널 화면을 준비하지 못했습니다 — [다시 시도]를 눌러 보고, 계속되면 관리 패널을 다시 켜 보세요");
  const tech = [err && err.tech, err && err.message, err && !err.message ? String(err) : ""].filter(Boolean).map(String);
  prependFailure(section, failureCard("boot-error", t("관리 패널을 불러오지 못했습니다"), reason, "", tech), tech);
}

/** 탭 하나(또는 한 탭을 나눠 그리는 모듈의 한 부분 — PART_NAMES)의 초기화 실패 — 그 자리에만 쉬운 사유와 [다시 시도]를 보이고 나머지는 계속
 *  쓴다(그 모듈은 저장에서 빠진다). 원문(예외 글)은 '▸ 자세히'. 다른 탭 안 자기 자리(#<이름>-root — 목소리 탭의 ttsfilter-root·asr-root)가
 *  있으면 거기에, 없으면 탭 구역 맨 위에. */
function showTabFailure(name, err) {
  const section = document.getElementById(`${name}-root`) || document.getElementById(`tab-${navOf(name)}`);
  if (!section) return;
  const part = PART_NAMES[name] ? t(PART_NAMES[name]) : "";
  const tech = [(err && err.message) || String(err)];
  prependFailure(section, failureCard(`tab-error-${name}`,
                                      part ? t("이 탭의 {0} 부분을 불러오지 못했습니다", part) : t("이 탭을 불러오지 못했습니다"),
                                      part ? t("{0} 설정은 저장에서 빠지고 저장된 값은 그대로 둡니다 — [다시 시도]를 눌러 보세요", part)
                                        : t("이 탭의 설정은 저장에서 빠지고 저장된 값은 그대로 둡니다 — [다시 시도]를 눌러 보세요"), "", tech), tech);
}

/** 새로 읽은 뒤의 첫 포커스 — 넘겨받은 자리(id — 누른 버튼·그 일의 카드 제목, reload.js reloadPage의 focus)가 보이면 그리로, 아니면 지금 탭
 *  버튼으로. 새로 읽은 페이지는 포커스가 body에서 시작해 키보드 사용자가 맨 위부터 다시 탭해야 했다(관리 패널 5d 최종 검토). 포커스를 받지 않는
 *  요소(카드 제목)에는 tabindex="-1"을 단다. 데이터 탭 결과(sqlLine을 넘긴 새로 읽기)는 이 뒤에 tabs/sql.js가 그 카드 제목으로 옮긴다. */
function focusAfterReload(id) {
  const el = id ? document.getElementById(id) : null;
  if (el && el.getClientRects().length) {
    if (!el.matches("button, a[href], input, select, textarea, [tabindex]")) el.setAttribute("tabindex", "-1");
    el.focus();
    if (document.activeElement === el) return;
  }
  const btn = document.querySelector(".nav-btn.active");
  if (btn) btn.focus();
```

main.js — `boot` — 부팅 실패:

바꾸기 전:
```js
    showBootFailure(tErr(err), Boolean(err && err.network));
```
바꾼 뒤:
```js
    showBootFailure(err);
```

main.js — `boot` — 실패한 탭 알림:

바꾸기 전:
```js
    report(t("{0} 탭 초기화 실패로 이 탭의 설정은 저장에서 제외됩니다(저장된 값은 그대로 둡니다)", tabLabel(navOf(name))), "log-error");
```
바꾼 뒤:
```js
    report(PART_NAMES[name]
      ? t("{0} 탭의 {1} 부분을 불러오지 못해 그 설정은 저장에서 뺍니다 — 저장된 값은 그대로입니다", tabLabel(navOf(name)), t(PART_NAMES[name]))
      : t("{0} 탭을 불러오지 못해 그 탭의 설정은 저장에서 뺍니다 — 저장된 값은 그대로입니다", tabLabel(navOf(name))), "log-error");
```

main.js — `boot` — 새로 읽은 뒤 포커스:

바꾸기 전:
```js
  connect();
}
boot().catch((err) => showBootFailure((err && err.message) || String(err)));
```
바꾼 뒤:
```js
  if (back) focusAfterReload(back.focus);
  connect();
}
boot().catch((err) => showBootFailure(err));
```


- [ ] **Step 5: 새로 읽기·로그·보기 스위치**

reload.js — `reloadPage` 위 주석:

바꾸기 전:
```js
 * 페이지를 새로 읽는다. state {tab?, notice?, noticeCss?, sqlTable?, sqlLine?, sqlTech?}는 새 페이지가 reloadState()로 한 번 받는다
 * (sqlLine — 데이터 탭이 notice를 다시 둘 카드 결과 줄 id, 없으면 사이드바 알림뿐 · sqlTech — 그 줄의 '▸ 자세히' 원문 목록).
```
바꾼 뒤:
```js
 * 페이지를 새로 읽는다. state {tab?, notice?, noticeCss?, focus?, sqlTable?, sqlLine?, sqlTech?}는 새 페이지가 reloadState()로 한 번 받는다
 * (focus — 새로 읽은 뒤 포커스를 줄 요소 id: 누른 버튼·그 일의 카드 제목, 없으면 지금 탭 버튼 — main.js focusAfterReload ·
 * sqlLine — 데이터 탭이 notice를 다시 둘 카드 결과 줄 id, 없으면 사이드바 알림뿐 · sqlTech — 그 줄의 '▸ 자세히' 원문 목록).
```


profiles.js — `loadProfile`:

바꾸기 전:
```js
  reloadPage({ tab: "character", notice: parts.join(" · "), noticeCss: notes.length ? "log-warning" : "log-success" });
```
바꾼 뒤:
```js
  reloadPage({ tab: "character", focus: "ch-profiles-title", notice: parts.join(" · "),
               noticeCss: notes.length ? "log-warning" : "log-success" });
```


logs.js — `MAX_LOG_LINES` 아래 — 부팅 전 줄 모아 두기:

바꾸기 전:
```js
const MAX_LOG_LINES = 2000;   // 로그창 하나에 남기는 줄 수 상한 — 넘으면 오래된 줄부터 지운다
```
바꾼 뒤:
```js
const MAX_LOG_LINES = 2000;   // 로그창 하나에 남기는 줄 수 상한 — 넘으면 오래된 줄부터 지운다
const EARLY_MAX = 200;        // 로그창이 생기기 전에 받아 두는 줄 수 상한
const early = [];             // 로그창이 생기기 전(부팅 중 — 이 탭 init 전, '고급 설정 보기' 저장 실패 같은)에 온 줄 — init이 붙인다
```

logs.js — `init` — 모아 둔 줄 쏟기:

바꾸기 전:
```js
    </div>`;
```
바꾼 뒤:
```js
    </div>`;
  // 로그창이 생기기 전에 들어온 줄을 차례대로 붙인다 — 예전에는 버렸다(관리 패널 1단계 최종 검토: 부팅 중 스위치 저장 실패 줄)
  for (const p of early.splice(0)) appendLog(p);
```

logs.js — `appendLog` — 창이 없을 때:

바꾸기 전:
```js
/** ws "log" 핸들러이자 다른 탭의 안내 출구 — {channel, css, message}를 해당 로그창에 한 줄 추가한다(2000줄 상한·자동 스크롤). */
export function appendLog(p) {
  const pane = document.getElementById(p.channel === "llm" ? "log-llm" : "log-system");
  if (!pane) return;
```
바꾼 뒤:
```js
/** ws "log" 핸들러이자 다른 탭의 안내 출구 — {channel, css, message}를 해당 로그창에 한 줄 추가한다(2000줄 상한·자동 스크롤). 로그창이 아직
 *  없으면(부팅 중) 받아 두었다가 init이 붙인다(EARLY_MAX줄까지). */
export function appendLog(p) {
  const pane = document.getElementById(p.channel === "llm" ? "log-llm" : "log-system");
  if (!pane) {
    if (early.length < EARLY_MAX) early.push(p);
    return;
  }
```


view.js — `report` 아래 — 한 번만 배선:

바꾸기 전:
```js
let report = () => {};           // 결과 한 줄(System 로그 + 사이드바 알림) — install이 받는다
```
바꾼 뒤:
```js
let report = () => {};           // 결과 한 줄(System 로그 + 사이드바 알림) — install이 받는다
let installed = false;           // install을 이미 불렀나 — 두 번 부르면 클릭 하나에 두 번 바뀐다(관리 패널 1단계 최종 검토)
```

view.js — `install`:

바꾸기 전:
```js
export function install(opts = {}) {
```
바꾼 뒤:
```js
export function install(opts = {}) {
  if (installed) return;
  installed = true;
```


- [ ] **Step 6: `terms.json` — '관리 서버'**

terms.json — 용어 사전 '관리 패널':

바꾸기 전:
```json
    {"ko": "관리 패널", "en": "control panel", "replaces_ko": ["서버 관리 창", "서버 관리 패널"], "replaces_en": ["admin panel"]},
```
바꾼 뒤:
```json
    {"ko": "관리 패널", "en": "control panel", "replaces_ko": ["서버 관리 창", "서버 관리 패널", "관리 서버"], "replaces_en": ["admin panel", "management server"]},
```

terms.json — 규칙 `g-server-names-ko`·`g-server-names-en`:

바꾸기 전:
```json
    {"id": "g-server-names-ko", "langs": ["ko"], "pattern": "메인\\s*서버|서버\\s*관리\\s*창|서버\\s*관리\\s*패널", "note": "→ 서버 / 관리 패널"},
    {"id": "g-server-names-en", "langs": ["en"], "pattern": "main server|admin panel", "flags": "i", "note": "→ server / control panel"},
```
바꾼 뒤:
```json
    {"id": "g-server-names-ko", "langs": ["ko"], "pattern": "메인\\s*서버|서버\\s*관리\\s*창|서버\\s*관리\\s*패널|관리\\s*서버", "note": "→ 서버 / 관리 패널"},
    {"id": "g-server-names-en", "langs": ["en"], "pattern": "main server|admin panel|management server", "flags": "i", "note": "→ server / control panel"},
```


Run(저장소 루트): `$PY scripts/ui/check_client_copy.py`
Expected: 종료 코드 0, 끝 줄 `위반 267건 · 기준치 267건 · 예외 0건 · 새 위반 0 · 고쳐짐 0`(캐릭터 앱 문구에는 '관리 서버'가 없다 — 이 규칙이 캐릭터 앱 게이트에 새 위반을 만들지 않는다. 그사이 캐릭터 앱 단계가 기준치를 줄였으면 건수만 다르다 — `새 위반 0`이면 된다).

- [ ] **Step 7: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_8_task6.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "{0} 설정은 저장에서 빠지고 저장된 값은 그대로 둡니다 — [다시 시도]를 눌러 보세요",
    "ctx": "",
    "en": "The {0} settings are left out of saving and the saved values stay as they are - press [Try again]"
  },
  {
    "ko": "{0} 탭을 불러오지 못해 그 탭의 설정은 저장에서 뺍니다 — 저장된 값은 그대로입니다",
    "ctx": "",
    "en": "The {0} tab couldn't be loaded, so its settings are left out of saving - the saved values stay as they are"
  },
  {
    "ko": "{0} 탭의 {1} 부분을 불러오지 못해 그 설정은 저장에서 뺍니다 — 저장된 값은 그대로입니다",
    "ctx": "",
    "en": "The {1} part of the {0} tab couldn't be loaded, so its settings are left out of saving - the saved values stay as they are"
  },
  {
    "ko": "관리 패널 화면을 준비하지 못했습니다 — [다시 시도]를 눌러 보고, 계속되면 관리 패널을 다시 켜 보세요",
    "ctx": "",
    "en": "Couldn't prepare the control panel screen - press [Try again], and if it keeps happening, restart the control panel"
  },
  {
    "ko": "언어를 저장하지 못했습니다 — 잠시 뒤 다시 눌러 보세요",
    "ctx": "",
    "en": "Couldn't save the language - press it again in a moment"
  },
  {
    "ko": "이 탭의 {0} 부분을 불러오지 못했습니다",
    "ctx": "",
    "en": "Couldn't load the {0} part of this tab"
  },
  {
    "ko": "이 탭의 설정은 저장에서 빠지고 저장된 값은 그대로 둡니다 — [다시 시도]를 눌러 보세요",
    "ctx": "",
    "en": "This tab's settings are left out of saving and the saved values stay as they are - press [Try again]"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 `web: +7 −5`(1695 → 1697개).

- [ ] **Step 8: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `218 passed`(웹 계약 203·문구 게이트 15)

Run(저장소 루트): `$PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider`
Expected: PASS — `154 passed, 1 skipped`(`scripts/ui` 109)

자체 점검: Node 문법 검사 — `main.js`·`api.js`·`i18n.js`·`reload.js`·`tabs/character/profiles.js`·`tabs/logs.js`·`view.js`.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/js/api.js OpenMascotAI_Server/Ui/web/js/i18n.js OpenMascotAI_Server/Ui/web/js/reload.js OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js OpenMascotAI_Server/Ui/web/js/tabs/logs.js OpenMascotAI_Server/Ui/web/js/view.js scripts/ui/terms.json scripts/ui/test_check_simple_view.py OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "fix(web): 부팅 실패·다시 연결·새로 읽기에서 사용자를 잃지 않게 — 부팅 실패 카드는 쉬운 사유 한 줄('관리 서버'·openmascotai.py·'사유: 원문' 없이, 원문은 자세히), 한 부분만 실패하면 그 부분 이름, 사유 없는 응답은 NO_REASON, '관리 서버'를 금지어로(terms.json), 새로 읽은 뒤 포커스는 누른 자리·카드 제목·지금 탭 버튼, 다시 붙으면 미적용 상태·받는 중인 다운로드를 다시 맞춘다, 언어 저장 실패 문구, 부팅 전 로그 줄을 붙인다, 보기 스위치는 한 번만 배선

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 7: 웹 — 결과는 한 곳에: 목소리 파일 경고는 줄에, 알림은 짧게, 미리 듣기는 상태 줄에

- [설정 적용]의 사이드바 알림은 저장 줄 뒤에 첫 경고 글을 그대로 이어("설정을 저장했습니다 — … · '기쁨' 목소리 파일: 파일을 찾지 못했습니다(a.wav) — 옮기거나 …") 한 알림에 대시가 셋까지 쌓였다(7단계 후속). 목소리 파일 경고는 목소리·듣기 탭이 이미 그 줄에 단다 — 알림은 몇 개인지와 그곳만: "{저장 줄} · 목소리 파일 2개를 확인하세요(목소리·듣기 탭에 표시했습니다)". 그 밖의 경고는 저장 줄의 머리와 첫 경고만("설정을 저장했습니다 · {경고}" — 한 줄에 대시 하나). 줄마다의 경고는 예전처럼 서버 기록에 남는다.
- 프로필 불러오기도 같은 꼴: 목소리 파일 경고(서버 `profile_service`가 틀을 한 겹 감싼 "{사유} (이 감정은 기본 목소리로 둡니다)")는 알림에서 짧은 줄로, 경고 목록은 새로 읽은 페이지로 넘겨(`reloadPage({refWarnings})`) 목소리·듣기 탭이 기본 목소리 정보를 받은 뒤 그 줄에 단다(줄을 다시 그린 뒤 — 순서가 바뀌면 지워진다). 그 밖의 경고(캐릭터 말투(LoRA) 파일 없음·데이터 파일 저장 실패)는 예전처럼 글로.
- 알아보는 규칙은 새 공용 모듈 `js/voice_file_notes.js` 하나(`REF_MSG_TPL`을 `ref_audio.js`에서 옮긴다 — 탭 모듈끼리 import하지 않게): `refPart`(그 틀이거나 그 틀을 첫 인자로 한 겹 감싼 경고면 그 틀, 감정 키 `args[2]`가 있을 때만), `refWarningCount`, `refWarningPointer`.
- 미리 듣기 실패(`preview.js`): 상태 줄(`role="status"`)과 사이드바 알림이 같은 말을 두 번 읽었다(5a 최종 검토) → 상태 줄 한 곳(원문은 '▸ 자세히'와 서버 기록 줄 끝 — 예전 그대로), 감정 줄의 [미리 듣기]면 상태 줄이 접기 위라 화면 밖일 수 있어 보이게 굴린다(포커스는 누른 버튼에 남는다).

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/voice_file_notes.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (import, `applyConfig`의 알림)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js` (import, `loadProfile`), `Ui/web/js/reload.js` (`reloadPage` 주석 — `refWarnings`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter.js` (import, `init`), `tabs/ttsfilter/ref_audio.js` (import, 틀 옮김, `showRefWarnings`), `tabs/ttsfilter/preview.js` (import, `logLine`, `playPreview`)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`, `tests/manager/test_config_service.py`

- [ ] **Step 1: 실패하는 테스트 작성**

틀의 자리(`ref_audio.js` → `voice_file_notes.js`)를 고정하던 두 테스트를 옮기고, 새 계약(`test_voice_file_warnings_point_at_the_marked_rows`)을 더한다. [설정 적용] 결과 줄 문구 검사는 머리만("설정을 저장했습니다")도 받는다.

test_config_service.py — `test_voice_file_messages_speak_plainly`:

바꾸기 전:
```python
    ra = (Path(config_service.__file__).resolve().parents[2] / "Ui" / "web" / "js" / "tabs" / "ttsfilter" / "ref_audio.js").read_text(encoding="utf-8")
    assert 'const REF_MSG_TPL = "\'{0}\' 목소리 파일: {1}";' in ra and "add(String(w.args[2])," in ra
```
바꾼 뒤:
```python
    web = Path(config_service.__file__).resolve().parents[2] / "Ui" / "web" / "js"
    ra = (web / "tabs" / "ttsfilter" / "ref_audio.js").read_text(encoding="utf-8")
    notes = (web / "voice_file_notes.js").read_text(encoding="utf-8")     # 틀은 공용 모듈에(계획 8 — 알림 셋이 같이 쓴다)
    assert 'export const REF_MSG_TPL = "\'{0}\' 목소리 파일: {1}";' in notes and "add(String(part.args[2])," in ra
```


test_web_ui_static.py — `test_provider_mode_is_saved_by_apply_after_a_dialog`:

바꾸기 전:
```python
    assert texts and all(s.startswith(("설정을 저장했습니다 — ", "설정을 저장하지 못했습니다")) for s in texts), texts
```
바꾼 뒤:
```python
    # 머리만("설정을 저장했습니다")은 첫 경고를 붙일 때 — 경고 글의 대시와 겹치지 않게 저장 줄의 꼬리를 뺀다(계획 8)
    assert texts and all(s == "설정을 저장했습니다" or s.startswith(("설정을 저장했습니다 — ", "설정을 저장하지 못했습니다"))
                         for s in texts), texts
```

test_web_ui_static.py — `test_voice_preview_failure_details_and_row_warnings`:

바꾸기 전:
```python
             'fillMore("tf-preview-more", [tech]);', 'report(t("미리 듣기: {0}", tErr(err)), css, tech);']
    assert [play.index(x) for x in order] == sorted(play.index(x) for x in order)
    report = _fn_body(pv, "function report(")
    assert report.startswith('function report(message, css = "log-info", tech = "") {')
    assert 'appendLog({ channel: "system", css, message: tech ? `${message} (${tech})` : message });' in report
    assert "notify(message, css);" in report, "알림은 원문 없이"
```
바꾼 뒤:
```python
             'fillMore("tf-preview-more", [tech]);', 'logLine(t("미리 듣기: {0}", tErr(err)), css, tech);']
    assert [play.index(x) for x in order] == sorted(play.index(x) for x in order)
    log_line = _fn_body(pv, "function logLine(")
    assert log_line.startswith('function logLine(message, css = "log-info", tech = "") {')
    assert 'appendLog({ channel: "system", css, message: tech ? `${message} (${tech})` : message });' in log_line
    # 결과는 카드의 상태 줄 한 곳 — 사이드바 알림까지 내면 화면 낭독기가 두 번 읽는다(관리 패널 5a 최종 검토 — 계획 8)
    assert "notify(" not in pv and "notice.js" not in pv
```

test_web_ui_static.py — `test_voice_preview_failure_details_and_row_warnings`:

바꾸기 전:
```python
    assert "add(String(w.args[2])," in warn and "re.exec(" not in warn and "참조 음성" not in warn
```
바꾼 뒤:
```python
    assert "add(String(part.args[2]), part === w ? text : t(w.tpl, text));" in warn and "re.exec(" not in warn and "참조 음성" not in warn
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_voice_file_warnings_point_at_the_marked_rows():
    """계획 8 — 한 알림에 긴 경고를 이어 붙이지 않는다(관리 패널 7단계 후속: 목소리 파일 경고·프로필 불러오기 경고의 대시·구분자 쌓임).
    [설정 적용]의 목소리 파일 경고와 프로필 불러오기의 목소리 파일 경고는 "목소리 파일 N개를 확인하세요(목소리·듣기 탭에 표시했습니다)"로 짧게
    알리고, 목소리·듣기 탭이 그 줄에 단다 — 프로필 불러오기는 페이지를 새로 읽으므로 경고를 넘겨(reload.js refWarnings) 기본 목소리 정보를 받은
    뒤(줄을 다시 그린 뒤) 단다. 그 밖의 [설정 적용] 경고는 저장 줄의 머리와 첫 경고만(한 줄에 대시 하나). 감정 키·틀은 공용 voice_file_notes.js."""
    notes = _read("voice_file_notes.js")
    assert 'export const REF_MSG_TPL = "\'{0}\' 목소리 파일: {1}"; // loc-ignore' in notes
    part = _fn_body(notes, "export function refPart(")
    assert "meta.tpl === REF_MSG_TPL ? meta : meta.args[0]" in part and "return part.args[2] ? part : null;" in part
    assert 't("목소리 파일 {0}개를 확인하세요(목소리·듣기 탭에 표시했습니다)", n)' in _fn_body(notes, "export function refWarningPointer(")
    assert not re.search(r'from "\./tabs/', notes), "공용 모듈 — 탭을 import하지 않는다"
    main = _read("main.js")
    apply = _fn_body(main, "async function applyConfig(")
    for needle in ("const refWarned = refWarningCount((result && result.warnings_i18n) || []);",
                   'if (refWarned) notify(`${saved} · ${refWarningPointer(refWarned)}`, "log-warning");',
                   'else if (warned.length) notify(`${t("설정을 저장했습니다")} · ${warned[0]}`, "log-warning");'):
        assert needle in apply, needle
    assert 'notify(saved + " · " + warned[0]' not in apply
    pf = _read("tabs/character/profiles.js")
    load = _fn_body(pf, "async function loadProfile(")
    for needle in ("const refWarnings = metas.filter((m) => refPart(m));",
                   "const notes = warningTexts(out).filter((_, i) => !refPart(metas[i]));",
                   "if (refWarnings.length) parts.push(refWarningPointer(refWarnings.length));",
                   'notice: parts.join(" · "), refWarnings,'):
        assert needle in load, needle
    tf = _read("tabs/ttsfilter.js")
    assert "refAudio.loadRefDefaults().then(() => {" in tf
    assert "if (back && Array.isArray(back.refWarnings) && back.refWarnings.length) refAudio.showRefWarnings(back.refWarnings);" in tf
    assert "refWarnings?" in _read("reload.js")
    assert 'import { refPart } from "../../voice_file_notes.js";' in _read("tabs/ttsfilter/ref_audio.js")
    pv = _read("tabs/ttsfilter/preview.js")
    play = _fn_body(pv, "export async function playPreview(")
    assert play.index('logLine(t("미리 듣기: {0}", tErr(err)), css, tech);') < play.index('line.scrollIntoView({ block: "nearest" });')
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py tests/manager/test_config_service.py -q -p no:cacheprovider`
Expected: FAIL — `3 failed, 367 passed` — 웹 계약의 `test_voice_preview_failure_details_and_row_warnings`·새 `test_voice_file_warnings_point_at_the_marked_rows`, `test_config_service.py`의 `test_voice_file_messages_speak_plainly`.

- [ ] **Step 3: 새 공용 모듈 `voice_file_notes.js`**

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/voice_file_notes.js
// 목소리 파일 경고 알아보기 — 서버 config_service._ref_msg 틀("'{0}' 목소리 파일: {1}", args[2] = 감정 키 — 줄을 찾는 열쇠)과 프로필 불러오기가
// 그 틀을 한 겹 감싼 꼴(profile_service.load_changes — "{0} (이 감정은 기본 목소리로 둡니다)"). [설정 적용] 결과 알림(main.js)과 프로필 불러오기
// 알림(tabs/character/profiles.js)은 긴 경고 글을 이어 붙이지 않고 "목소리 파일 N개를 확인하세요(목소리·듣기 탭에 표시했습니다)"로 줄이고,
// 목소리·듣기 탭(tabs/ttsfilter/ref_audio.js showRefWarnings)이 그 줄에 단다(관리 패널 7단계 후속 — 예전에는 한 알림에 대시·구분자가 쌓였다).
// 탭 모듈끼리 import하지 않으려고 공용 모듈에 둔다.
// EN: Recognises the per-emotion voice-file warnings (the server's "'{0}' voice file: {1}" template with the emotion key in args[2], or
//     that template wrapped once by a profile load) so the apply / profile-load notices point at the marked rows instead of
//     repeating them, and the voice tab can mark the rows.
// ──────────────────────────────────────────────────────────────────────────────
import { t } from "./i18n.js";

// 서버 config_service._ref_msg 템플릿 — args[0]=감정 이름(중첩), args[1]=사유(중첩 {tpl, args}), args[2]=감정 키(글에는 없다 — 줄을 찾는 열쇠)
export const REF_MSG_TPL = "'{0}' 목소리 파일: {1}"; // loc-ignore — 서버 템플릿과 비교하는 계약 문자열

/** 경고 하나({tpl, args})의 목소리 파일 부분 — 그 틀 자체이거나 그 틀을 첫 인자로 한 겹 감싼 경고면 그 틀(감정 키 args[2]가 있을 때만),
 *  아니면 null(행과 무관한 경고·글). */
export function refPart(meta) {
  if (!meta || typeof meta !== "object" || !Array.isArray(meta.args)) return null;
  const part = meta.tpl === REF_MSG_TPL ? meta : meta.args[0];
  if (!part || typeof part !== "object" || part.tpl !== REF_MSG_TPL || !Array.isArray(part.args)) return null;
  return part.args[2] ? part : null;
}

/** 경고 목록 중 목소리 파일 줄에 다는 경고 수. */
export function refWarningCount(items) {
  return (items || []).filter((m) => refPart(m)).length;
}

/** 알림에 붙일 짧은 한 줄 — 목소리 파일 n개를 확인하라는 말과 표시한 곳. */
export function refWarningPointer(n) {
  return t("목소리 파일 {0}개를 확인하세요(목소리·듣기 탭에 표시했습니다)", n);
}
```


- [ ] **Step 4: 목소리·듣기 탭 — 틀은 공용 모듈에서, 불러오기 경고도 줄에, 미리 듣기는 상태 줄에**

ref_audio.js — import 줄:

바꾸기 전:
```js
import { langOptionsHtml, setSelect } from "./util.js";
```
바꾼 뒤:
```js
import { langOptionsHtml, setSelect } from "./util.js";
import { refPart } from "../../voice_file_notes.js";
```

ref_audio.js — `applyRefOverrides`:

바꾸기 전:
```js
// 서버 config_service._ref_msg 템플릿 — args[0]=감정 이름(중첩), args[1]=사유(중첩 {tpl, args}), args[2]=감정 키(글에는 없다 — 줄을 찾는 열쇠)
const REF_MSG_TPL = "'{0}' 목소리 파일: {1}"; // loc-ignore — 서버 템플릿과 비교하는 계약 문자열

// 저장 응답의 경고/거부 사유를 감정 키로 찾아 행 옆에 표시한다. items 원소는 서버 템플릿 {tpl, args}(사유를 번역해 표시) — 템플릿이 아닌 글
// (네트워크 오류 등)은 행과 무관해 건너뛴다(사이드바 알림이 이미 보인다).
/** 저장 응답의 경고·거부 사유를 감정별 행 옆에 표시한다(서버 템플릿 {tpl, args}만 — 감정 키는 args[2]). */
```
바꾼 뒤:
```js
// 저장 응답(과 프로필 불러오기 — 새로 읽은 뒤 ttsfilter.js가 넘긴다)의 경고/거부 사유를 감정 키로 찾아 행 옆에 표시한다. items 원소는 서버 템플릿
// {tpl, args}(사유를 번역해 표시 — 틀은 공용 voice_file_notes.js REF_MSG_TPL) — 템플릿이 아닌 글(네트워크 오류 등)은 행과 무관해 건너뛴다
// (사이드바 알림이 이미 보인다). 프로필 불러오기가 감싼 꼴("{0} (이 감정은 기본 목소리로 둡니다)")은 감싼 말까지 단다.
/** 저장 응답·프로필 불러오기의 경고·거부 사유를 감정별 행 옆에 표시한다(서버 템플릿 {tpl, args}만 — 감정 키는 그 틀의 args[2]). */
```

ref_audio.js — `showRefWarnings`:

바꾸기 전:
```js
    if (!w || typeof w !== "object" || w.tpl !== REF_MSG_TPL || !Array.isArray(w.args)) continue;   // 행과 무관한 조각(형식 오류·글 등)
    const reason = w.args[1];
    add(String(w.args[2]), reason && typeof reason === "object" ? tMeta(reason) : t(String(reason ?? "")));
```
바꾼 뒤:
```js
    const part = refPart(w);
    if (!part) continue;   // 행과 무관한 조각(형식 오류·글 등)
    const reason = part.args[1];
    const text = reason && typeof reason === "object" ? tMeta(reason) : t(String(reason ?? ""));
    add(String(part.args[2]), part === w ? text : t(w.tpl, text));   // 줄 앞의 감정 이름은 줄이 이미 말한다
```


ttsfilter.js — import 줄:

바꾸기 전:
```js
import { settingAttrs } from "../levels.js";
```
바꾼 뒤:
```js
import { settingAttrs } from "../levels.js";
import { reloadState } from "../reload.js";
```

ttsfilter.js — `init`:

바꾸기 전:
```js
  refAudio.loadRefDefaults();          // 비동기 — 도착하면 '기본' 행을 채운다
```
바꾼 뒤:
```js
  // 비동기 — 도착하면 '기본' 행을 채운다(줄을 다시 그린다). 프로필을 불러와 새로 읽은 페이지면 그다음에 불러오기의 목소리 파일 경고를 그 줄에
  // 단다 — 알림은 "목소리 파일 N개를 확인하세요"로 짧게 가리켰다(tabs/character/profiles.js, 계획 8)
  const back = reloadState();
  refAudio.loadRefDefaults().then(() => {
    if (back && Array.isArray(back.refWarnings) && back.refWarnings.length) refAudio.showRefWarnings(back.refWarnings);
  });
```


preview.js — import 줄:

바꾸기 전:
```js
import { settingAttrs } from "../../levels.js";
import { notify } from "../../notice.js";
```
바꾼 뒤:
```js
import { settingAttrs } from "../../levels.js";
```

preview.js — `report`:

바꾸기 전:
```js
/** System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). tech(원문 — 받은 경로·합성 실패 사유)가 있으면
 *  로그 줄 끝에만 붙인다 — 알림은 쉬운 한 줄이고, 상태 줄은 다음 미리 듣기가 덮으므로 원인을 나중에 찾을 수 있게(데이터 탭 lines.js say와 같다). */
function report(message, css = "log-info", tech = "") {
  appendLog({ channel: "system", css, message: tech ? `${message} (${tech})` : message });
  notify(message, css);
```
바꾼 뒤:
```js
/** System 로그창(고급 '기록·진단'의 서버 기록)에만 한 줄 — tech(원문 — 받은 경로·합성 실패 사유)가 있으면 줄 끝에 붙인다. 상태 줄은 다음 미리
 *  듣기가 덮으므로 원인을 나중에 찾을 수 있게(데이터 탭 lines.js say와 같다). 사이드바 알림은 띄우지 않는다 — 결과는 카드의 상태 줄(role="status")
 *  한 곳이다(예전에는 두 곳에서 화면 낭독기가 같은 말을 두 번 읽었다 — 관리 패널 5a 최종 검토, 계획 8). */
function logLine(message, css = "log-info", tech = "") {
  appendLog({ channel: "system", css, message: tech ? `${message} (${tech})` : message });
```

preview.js — `playPreview`:

바꾸기 전:
```js
      fillMore("tf-preview-more", [tech]);   // 원문은 '▸ 자세히'와 System 로그(고급 '기록·진단') 줄 끝에만 — 상태 줄·알림은 쉬운 사유
      report(t("미리 듣기: {0}", tErr(err)), css, tech);
```
바꾼 뒤:
```js
      fillMore("tf-preview-more", [tech]);   // 원문은 '▸ 자세히'와 System 로그(고급 '기록·진단') 줄 끝에만 — 상태 줄은 쉬운 사유
      logLine(t("미리 듣기: {0}", tErr(err)), css, tech);
      // 감정 줄에서 누른 [미리 듣기]면 이 상태 줄이 접기 위라 화면 밖일 수 있다 — 보이게 굴린다(포커스는 누른 버튼에 남는다)
      const line = document.getElementById("tf-preview-status");
      if (line) line.scrollIntoView({ block: "nearest" });
```


- [ ] **Step 5: [설정 적용]·프로필 불러오기 알림**

main.js — import 줄:

바꾸기 전:
```js
import { fillMore, moreHtml } from "./details.js";
```
바꾼 뒤:
```js
import { fillMore, moreHtml } from "./details.js";
import { refWarningCount, refWarningPointer } from "./voice_file_notes.js";
```

main.js — `applyConfig`:

바꾸기 전:
```js
  if (warned.length) notify(saved + " · " + warned[0], "log-warning");
```
바꾼 뒤:
```js
  // 사이드바 알림은 짧게(관리 패널 7단계 후속 — 예전에는 저장 줄 뒤에 첫 경고 글을 그대로 이어 한 알림에 대시가 쌓였다): 목소리 파일 경고는
  // 목소리·듣기 탭이 그 줄에 달았으니(ttsfilter.js onSaved) 몇 개인지와 그곳만, 그 밖의 경고는 저장 줄의 머리와 첫 경고만(경고 글에 대시가
  // 있어 저장 줄의 꼬리는 뺀다 — 한 줄에 대시 하나). 줄마다의 경고는 위에서 서버 기록에 남겼다
  const refWarned = refWarningCount((result && result.warnings_i18n) || []);
  if (refWarned) notify(`${saved} · ${refWarningPointer(refWarned)}`, "log-warning");
  else if (warned.length) notify(`${t("설정을 저장했습니다")} · ${warned[0]}`, "log-warning");
```


profiles.js — import 줄:

바꾸기 전:
```js
import { rememberFocus, restoreFocus } from "../../row_focus.js";
```
바꾼 뒤:
```js
import { rememberFocus, restoreFocus } from "../../row_focus.js";
import { refPart, refWarningPointer } from "../../voice_file_notes.js";
```

profiles.js — `loadProfile`:

바꾸기 전:
```js
  const notes = warningTexts(out);
```
바꾼 뒤:
```js
  // 목소리 파일 경고는 새로 읽은 뒤 목소리·듣기 탭이 그 줄에 단다(refWarnings — reload.js로 넘긴다) — 알림에는 몇 개인지와 그곳만(계획 8 —
  // 예전에는 경고 글을 " / "로 모두 이어 한 알림에 대시가 여럿 쌓였다). 그 밖의 경고(캐릭터 말투(LoRA) 파일 없음·데이터 파일 저장 실패)는 글로
  const metas = out.warnings_i18n || [];
  const refWarnings = metas.filter((m) => refPart(m));
  const notes = warningTexts(out).filter((_, i) => !refPart(metas[i]));
```

profiles.js — `loadProfile`:

바꾸기 전:
```js
  if (notes.length) parts.push(t("경고: {0}", notes.join(" / ")));
  // 폼을 저장된(불러온) 설정으로 다시 채운다 — 옛 폼 그대로 [설정 적용]을 누르면 불러오기 전 값이 되살아난다(reload.js)
  reloadPage({ tab: "character", focus: "ch-profiles-title", notice: parts.join(" · "),
               noticeCss: notes.length ? "log-warning" : "log-success" });
```
바꾼 뒤:
```js
  if (refWarnings.length) parts.push(refWarningPointer(refWarnings.length));
  if (notes.length) parts.push(t("경고: {0}", notes.join(" / ")));
  // 폼을 저장된(불러온) 설정으로 다시 채운다 — 옛 폼 그대로 [설정 적용]을 누르면 불러오기 전 값이 되살아난다(reload.js)
  reloadPage({ tab: "character", focus: "ch-profiles-title", notice: parts.join(" · "), refWarnings,
               noticeCss: notes.length || refWarnings.length ? "log-warning" : "log-success" });
```


reload.js — `KEY`:

바꾸기 전:
```js
 * 페이지를 새로 읽는다. state {tab?, notice?, noticeCss?, focus?, sqlTable?, sqlLine?, sqlTech?}는 새 페이지가 reloadState()로 한 번 받는다
 * (focus — 새로 읽은 뒤 포커스를 줄 요소 id: 누른 버튼·그 일의 카드 제목, 없으면 지금 탭 버튼 — main.js focusAfterReload ·
```
바꾼 뒤:
```js
 * 페이지를 새로 읽는다. state {tab?, notice?, noticeCss?, focus?, refWarnings?, sqlTable?, sqlLine?, sqlTech?}는 새 페이지가 reloadState()로 받는다
 * (refWarnings — 프로필 불러오기의 목소리 파일 경고 {tpl, args} 목록: 목소리·듣기 탭이 그 줄에 단다, tabs/ttsfilter.js ·
 * focus — 새로 읽은 뒤 포커스를 줄 요소 id: 누른 버튼·그 일의 카드 제목, 없으면 지금 탭 버튼 — main.js focusAfterReload ·
```


- [ ] **Step 6: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_8_task7.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "목소리 파일 {0}개를 확인하세요(목소리·듣기 탭에 표시했습니다)",
    "ctx": "",
    "en": "Check {0} voice file(s) (marked on the Voice & listening tab)"
  },
  {
    "ko": "설정을 저장했습니다",
    "ctx": "",
    "en": "Settings saved"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 `web: +2 −0`(1697 → 1699개).

- [ ] **Step 7: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py tests/manager/test_config_service.py -q -p no:cacheprovider`
Expected: PASS — `370 passed`(웹 계약 204·문구 게이트 15)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `45 passed`

자체 점검: Node 문법 검사 — `voice_file_notes.js`·`main.js`·`tabs/character/profiles.js`·`reload.js`·`tabs/ttsfilter.js`·`tabs/ttsfilter/ref_audio.js`·`tabs/ttsfilter/preview.js`.

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/voice_file_notes.js OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js OpenMascotAI_Server/Ui/web/js/reload.js OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter.js OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/ref_audio.js OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/preview.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py OpenMascotAI_Server/tests/manager/test_config_service.py
git commit -m "fix(web): 결과는 한 곳에 — [설정 적용]·프로필 불러오기의 목소리 파일 경고는 목소리·듣기 탭이 그 줄에 달고 알림은 '목소리 파일 N개를 확인하세요'로 짧게(불러오기 경고는 새로 읽은 뒤 그 줄에), 그 밖의 경고는 저장 줄 머리와 첫 경고만(대시 하나), 미리 듣기 실패는 상태 줄 한 곳 — 공용 voice_file_notes.js

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 8: 서버·웹 — 이름과 풍선: 로그 카드 이름, 고급 칸 이름표의 쉬운 이름, 풍선 문구 게이트

- 로그 카드 이름(스펙 §2 표 — '서버 기록'·'대화 모델 기록', 진단 글은 이미 "기록·진단 탭의 서버 기록"이라 부른다): '기록·진단' 탭의 "System 로그"·"LLM 로그" → "서버 기록"·"대화 모델 기록"(`logs.js`), [진단 로그 파일] 풍선·결과 줄(`diag_log.js`), 결과 알림 글의 풍선("눌러서 기록·진단 탭의 서버 기록으로 이동" — `notice.js`), 진단 묶음 README(`diag_bundle.py` — "관리 패널 서버 기록 끝 300줄"·"대화 모델 기록", 영어 "server log"). 두 옛 이름을 옛 화면 이름 게이트(`OLD_SCREEN_NAMES`)에 더한다. 코드 이름("System 로그창" — `appendLog`의 system 채널)은 그대로 둔다(`logs.js` 머리 주석이 말한다).
- 고급 칸 이름표의 쉬운 이름(7단계 후속): 숨긴 값 알림은 쉬운 이름("대화 길이")으로 말하는데 [보기]로 옮겨 간 칸의 이름표는 기술 용어("컨텍스트")라 같은 칸인지 잇기 어려웠다. 이름표(5a 결정대로 기술 용어 그대로)에 알림의 쉬운 이름을 괄호로 덧붙인다 — "컨텍스트 (대화 길이)"·"Temperature (창의성)"(`hidden_values.js` `labelPlainNames` — 한 키만 가진 고급 칸의 label·legend, 둘이 서로를 품으면 덧붙이지 않는다: "빠른 생성 (MTP)"·"주소"는 그대로, 흐린 보통 굵기 `.plain-name`, `textContent`로만). 부팅 때 탭 DOM을 그린 뒤 한 번(`main.js`).
- 풍선 문구 게이트(5a 후속 — 지금까지 사람이 검토): 기본 화면 조각(`TAB_WEB_SLICES`·`DOWNLOADS_DEVICES_SLICES`)의 `title="${t(…)}"`(원문이나 같은 파일의 `// loc-key` 상수)와 `index.html`의 고정 `title`을 한국어·영어로 본다 — 폴더 이름 `Models/LLM`은 탐색기에 그대로 보이는 이름이라 빼고 본다(`test_basic_view_tooltips_have_no_dev_terms`). 걸리는 둘을 고친다 — 대화 모델 드롭다운 풍선(`MODEL_TITLE` — "코어 GGUF + mmproj GGUF 필수, 빠른 생성 파일(MTP)…" → 필요한 파일이 빠진 폴더는 고를 수 없고 빠진 파일은 '고급 설정 보기'를 켜고 목록 아래 줄에서 본다)과 캐릭터 말투 드롭다운 풍선(`LORA_TITLE` — 파일 이름 규칙 "{캐릭터}-{모델키 소문자}.lora.gguf" → 그 규칙은 다운로드 탭 그 줄의 '▸ 자세히'에 있다고). 고급 카드의 풍선은 기술 이름을 그대로 둔다.
- 작은 문구: 홈 '연결된 캐릭터 앱' 풍선의 "(없으면 주소)"는 5b가 바꾼 이름 규칙과 다르다(이름을 보내지 않은 이 컴퓨터의 기기는 '이 컴퓨터', 안경은 '안경', 이 컴퓨터의 기기는 풍선에 주소 없음) → "…이름은 그 기기가 보낸 컴퓨터 이름이고, 보내지 않았으면 '이 컴퓨터'·'안경'이나 접속 주소로 보입니다. 이름에 마우스를 올리면 종류·접속 시간(다른 기기면 주소도)이 보입니다." 정보 탭 소개 줄이 바로 위 배너 그림의 슬로건("바탕화면 위의 Live2D / VRM 캐릭터")을 되풀이했다(5d 후속) → "캐릭터의 성격·목소리·기억을 맡고, 캐릭터 앱이 여기에 접속합니다. …". 영어 다듬기(번역 표만): 직접 받은 모델 "you got yourself" → "you downloaded yourself"(5c 후속), 데이터 탭 행 삭제 안내는 대시 뒤에 이어지므로 소문자로 시작("delete them in …" — 같은 자리의 "press [Reset server settings] …"와 같게, 5d 후속).
- 데이터 탭 '대화 내보내기' 형식 선택지(계획을 검증하며 수집기에서 찾음): Task 12의 수집기는 고르지 않은 선택지도 모으는데, "JSON (.json)"이 개발 파일 이름 규칙(`dev-file` — 기본 화면의 `.json`)에 걸린다. 한글이 없는 라벨이라 번역 키가 아니어서 정적 게이트에도 들어오지 않았다 → "JSON (다른 프로그램용)"(`// loc-key`, 영어 "JSON (for other programs)" — 받은 파일 이름에는 그대로 `.json`이 붙는다). 데이터 탭 문구 게이트가 형식 표(`FORMATS`)의 라벨을 표째로 본다. 다른 둘("Markdown (.md)"·"텍스트 (.txt)")은 규칙에 걸리지 않아 그대로 둔다.

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/logs.js` (머리 주석, `init`의 두 카드 제목), `Ui/web/js/tabs/logs/diag_log.js` (`toggleHtml`·`renderDiagLog`·`saveDiagLog`), `Ui/web/js/notice.js` (`syncHint`), `Core/manager/diag_bundle.py` (`README_TEXT`)
- Modify: `OpenMascotAI_Server/Ui/web/js/hidden_values.js` (머리 주석, 새 `labelPlainNames`), `Ui/web/js/main.js` (`boot`), `Ui/web/css/style.css` (새 `.plain-name`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/model_select.js` (`MODEL_TITLE`·`LORA_TITLE`), `Ui/web/js/tabs/monitoring.js` (`clientsRowHtml` 풍선), `Ui/web/index.html` (정보 탭 소개 줄), `Ui/web/js/tabs/sql/chat_export.js` (`FORMATS`)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구 — 새 문구와 영어 다듬기 다섯 줄)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`, `tests/manager/test_basic_view_copy.py`, `tests/manager/test_diag_bundle.py`

- [ ] **Step 1: 실패하는 테스트 작성**

옛 이름·옛 풍선 글을 고정하던 테스트를 새 꼴로 고치고, 새 계약 넷을 더한다 — 웹 계약 `test_log_cards_and_advanced_labels_use_plain_names`, 문구 게이트 `test_basic_view_tooltips_have_no_dev_terms`·`test_english_copy_leftovers`·`test_about_intro_does_not_repeat_the_banner`. 데이터 탭 문구 게이트는 대화 내보내기 형식 표도 본다.

test_web_ui_static.py — `test_llm_tab_uses_model_dropdowns_and_has_no_path_pickers`:

바꾸기 전:
```python
    # 툴팁 문구 — 파일명 규칙·저장 안내(사용자 실수 방지, 사용자 요청 2026-09-02)
    assert "{캐릭터}-{모델키 소문자}.lora.gguf" in sel and "lucia-gemma4_31b.lora.gguf" in sel
    assert "Models/LLM/" in sel
```
바꾼 뒤:
```python
    # 툴팁 문구 — 저장 안내와 파일명 규칙이 있는 곳(사용자 실수 방지, 사용자 요청 2026-09-02). 규칙 자체는 다운로드 탭 그 줄의 '▸ 자세히'
    # (서버 registry.py lora_items tooltip) — 기본 화면 풍선에는 파일 형식을 쓰지 않는다(계획 8 풍선 문구 게이트)
    assert "이름 규칙은 다운로드 탭 그 줄의 '▸ 자세히'에 있습니다" in sel and "Models/LLM" in sel
    assert "{캐릭터}-{모델키 소문자}.lora.gguf" in _read_core("manager/registry.py")
```

test_web_ui_static.py — `test_llm_tab_basic_model_card_and_advanced_cards`:

바꾸기 전:
```python
    # 기본 카드 풍선 도움말은 쉬운 이름 — 맨 "LoRA"·"MTP"·"루트" 대신(파일·폴더 이름 Models/LLM·GGUF·mmproj는 그대로)
    assert "MTP·LoRA 선택" not in sel and "빠른 생성 파일(MTP)·캐릭터 말투(LoRA) 파일은 선택" in sel
```
바꾼 뒤:
```python
    # 기본 카드 풍선 도움말은 쉬운 이름 — 맨 "LoRA"·"MTP"·"루트" 대신(폴더 이름 Models/LLM은 그대로, 파일 형식 GGUF·mmproj는 쓰지 않는다 —
    # 빠진 파일은 고급 요약 줄에서, 계획 8)
    assert "MTP·LoRA 선택" not in sel and "필요한 파일이 빠진 폴더는 고를 수 없고" in sel and "코어 GGUF" not in sel
```

test_web_ui_static.py — `test_result_notice_opens_the_logs_tab_when_shown`:

바꾸기 전:
```python
    assert 't("눌러서 기록·진단 탭의 로그로 이동")' in notice and "모니터링 탭의 로그" not in notice
```
바꾼 뒤:
```python
    assert 't("눌러서 기록·진단 탭의 서버 기록으로 이동")' in notice and "모니터링 탭의 로그" not in notice
```

test_web_ui_static.py — `test_about_tab_basic_view_follows_the_spec`:

바꾸기 전:
```python
                   "대화·목소리·감정 분석을 이 컴퓨터에서 처리하고, 원하면 대화는 외부 서비스로 처리할 수도 있습니다.",
```
바꾼 뒤:
```python
                   "대화·목소리·감정 분석은 이 컴퓨터에서 처리하고, 원하면 대화는 외부 서비스로 처리할 수도 있습니다.",
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_log_cards_and_advanced_labels_use_plain_names():
    """계획 8 — 기록·진단 탭의 두 로그 카드는 스펙 이름(control-panel-ui §2 표 — '서버 기록'·'대화 모델 기록', 진단 글이 이미 "서버 기록"이라
    부른다). 고급 칸의 이름표(기술 용어 그대로)에는 숨긴 값 알림이 쓰는 쉬운 이름을 괄호로 덧붙인다(둘이 서로를 품으면 덧붙이지 않는다 —
    "빠른 생성 (MTP)"·"빠른 생성") — 알림의 [보기]로 옮겨 간 칸이 알림이 말한 칸인지 이을 수 있게(관리 패널 7단계 후속). 홈 '연결된 캐릭터 앱'
    풍선은 오늘의 이름 규칙(이름을 보내지 않은 기기 — '이 컴퓨터'·'안경'·주소, 이 컴퓨터의 기기는 풍선에 주소 없음)대로."""
    logs = _read("tabs/logs.js")
    assert '<h3>${t("서버 기록")}</h3>' in logs and '<h3>${t("대화 모델 기록")}</h3>' in logs
    old = re.compile(r'\bt\("[^"]*(?:System 로그|LLM 로그)')
    for root, _dirs, names in os.walk(WEB):
        for n in names:
            if n.endswith(".js"):
                with open(os.path.join(root, n), encoding="utf-8") as f:
                    assert not old.search(f.read()), f"{n}: 옛 로그 카드 이름이 화면 글에"
    hv = _read("hidden_values.js")
    plain = _fn_body(hv, "export function labelPlainNames(")
    for needle in ("document.querySelectorAll('[data-setting][data-level=\"advanced\"]')",
                   'el.matches("fieldset") ? el.querySelector(":scope > legend") : el.querySelector("label, legend")',
                   'if (!label || label.querySelector(".plain-name")) continue;',
                   "if (!own || own.includes(plain) || plain.includes(own)) continue;",
                   'span.className = "plain-name muted";', "span.textContent = ` (${name})`;"):
        assert needle in plain, needle
    assert "innerHTML" not in plain
    main = _read("main.js")
    assert main.index("markPanelOnlyFields();       //") < main.index("hiddenValues.labelPlainNames();") \
        < main.index("hiddenValues.install();")
    assert ".plain-name { font-weight: normal; }" in _read_css("style.css")
    mon = _read("tabs/monitoring.js")
    assert "(없으면 주소)" not in mon and "보내지 않았으면 '이 컴퓨터'·'안경'이나 접속 주소로 보입니다" in mon
```


test_basic_view_copy.py — `OLD_SCREEN_NAMES`와 위 주석:

바꾸기 전:
```python
# 음성인식 탭 → 목소리·듣기 탭(웹 검색은 대화 모델 탭), DB 탭 → 데이터 탭, About Me 탭 → 정보 탭, 시작하기 카드 → 홈의 '처음 설정'.
OLD_SCREEN_NAMES = ("라이브러리 탭", "필수 파일 탭", "LLM 탭", "모니터링 탭", "TTS 탭", "음성·감정·검색 탭", "음성인식 탭",
                    "음성 인식 탭", "DB 탭", "About Me 탭", "시작하기 카드")
```
바꾼 뒤:
```python
# 음성인식 탭 → 목소리·듣기 탭(웹 검색은 대화 모델 탭), DB 탭 → 데이터 탭, About Me 탭 → 정보 탭, 시작하기 카드 → 홈의 '처음 설정',
# 기록·진단 탭의 로그 창 System 로그 → 서버 기록, LLM 로그 → 대화 모델 기록(계획 8).
OLD_SCREEN_NAMES = ("라이브러리 탭", "필수 파일 탭", "LLM 탭", "모니터링 탭", "TTS 탭", "음성·감정·검색 탭", "음성인식 탭",
                    "음성 인식 탭", "DB 탭", "About Me 탭", "시작하기 카드", "System 로그", "LLM 로그")
```

test_basic_view_copy.py — `test_data_update_about_tab_strings_have_no_dev_terms` — 대화 내보내기 형식 표:

바꾸기 전:
```python
        problems += [p for k in keys for p in _check(f"web/{rel}", k)]
    html = (SERVER_DIR / "Ui" / "web" / "index.html").read_text(encoding="utf-8")
```
바꾼 뒤:
```python
        problems += [p for k in keys for p in _check(f"web/{rel}", k)]
    # 대화 내보내기 형식 선택지는 표째로 본다 — 고르지 않은 선택지도 기본 화면 글이고(수집기가 모두 모은다), 한글이 없는 라벨은 번역 키가
    # 아니라 위 추출에 들어오지 않았다("JSON (.json)" — 계획 8 수집기에서 찾음)
    chat = (WEB_JS / "tabs/sql/chat_export.js").read_text(encoding="utf-8")
    labels = re.findall(r'label: "([^"]*)"', chat.split("const FORMATS = [", 1)[1].split("];", 1)[0])
    assert len(labels) == 3, f"chat_export.js FORMATS 라벨을 못 찾음 — {labels}"
    problems += [p for k in labels for p in _check("web/tabs/sql/chat_export.js#FORMATS", k)]
    html = (SERVER_DIR / "Ui" / "web" / "index.html").read_text(encoding="utf-8")
```

test_basic_view_copy.py 끝에 덧붙인다:

```python



# ── 기본 화면 풍선 도움말(title — 스펙 2026-10-13 control-panel-ui §9-1, 계획 8) ─────────────────────────────────────────────────
# 위 조각 게이트들은 풍선(title 속성)을 뺐다 — 수집기도 풍선은 읽지 않는다. 풍선도 기본 화면 글이다: 같은 기본 화면 조각(TAB_WEB_SLICES·
# DOWNLOADS_DEVICES_SLICES)의 title="${t(…)}"(원문이나 같은 파일의 // loc-key 상수)와 index.html의 고정 title(사이드바·머리·알림 — 모두 기본
# 화면)을 한국어·영어로 본다. 폴더 이름(Models/LLM — 탐색기에 그대로 보이는 이름)은 빼고 본다. 고급 카드의 풍선은 기술 이름을 그대로 둔다.
_TOOLTIP = re.compile(r'title="\$\{t\(("(?:[^"\\]|\\.)*"|[A-Z_]+)[^}]*\)\}"')
_FOLDER_NAMES = re.compile(r"Models/LLM/?")


def _check_tooltip(where: str, ko: str) -> list:
    """풍선 하나의 문제 — 폴더 이름을 뺀 한국어 원문과 영어 번역의 금지어, 빠진 번역."""
    en = EN.get(ko, "")
    found = GATE.find_violations(_FOLDER_NAMES.sub("", ko), "ko", TERMS, where)
    if en:
        found += GATE.find_violations(_FOLDER_NAMES.sub("", en), "en", TERMS, where)
    missing = [] if en or not _HANGUL.search(ko) else [f"{where} [en] 번역 없음: {ko!r}"]
    return [GATE.format_violation(v) for v in found] + missing


def test_basic_view_tooltips_have_no_dev_terms():
    """기본 화면 조각과 index.html의 풍선 도움말에 금지어가 없다 — 한국어·영어(계획 8, 관리 패널 5a 후속 '풍선 문구 게이트'). 대화 모델
    카드의 풍선이 파일 형식(GGUF·mmproj·.lora.gguf 이름 규칙)을 말하던 것을 막는다 — 빠진 파일은 고급 요약 줄, 말투 파일 이름 규칙은 다운로드 탭
    그 줄의 '▸ 자세히'에 있다."""
    problems, seen = [], 0
    for rel, start, end in TAB_WEB_SLICES + DOWNLOADS_DEVICES_SLICES:
        src = (WEB_JS / rel).read_text(encoding="utf-8")
        i = src.index(start)
        part = src[i:src.index(end, i + len(start)) if end else len(src)]
        for m in _TOOLTIP.finditer(part):
            raw = m.group(1)
            if raw.startswith('"'):
                ko = json.loads(raw)
            else:
                c = re.search(r'^(?:export )?const %s =\s*"((?:[^"\\]|\\.)*)"; // loc-key' % raw, src, re.M)
                assert c, f"{rel}: 풍선 상수 {raw}를 못 찾음 — // loc-key 정의인지 확인"
                ko = json.loads('"' + c.group(1) + '"')
            seen += 1
            problems += _check_tooltip(f"web/{rel} title", ko)
    html = (SERVER_DIR / "Ui" / "web" / "index.html").read_text(encoding="utf-8")
    for ko in re.findall(r'\stitle="([^"$]+)"', html):
        seen += 1
        problems += _check_tooltip("web/index.html title", ko)
    assert seen >= 10, f"풍선을 {seen}개밖에 못 찾음 — 조각 표시·정규식 확인"
    assert not problems, "\n".join(problems)


def test_english_copy_leftovers():
    """영어 문장 다듬기(계획 8 — 관리 패널 5b·5c 후속): 직접 받은 모델은 "you downloaded yourself"(예전 "you got yourself"), 대시 뒤에 오는
    데이터 탭 행 삭제 안내는 소문자로 시작한다(같은 자리의 "press [Reset server settings] …"와 같게 — 예전 "Delete them in …")."""
    assert not [e["ko"] for e in _ENTRIES if "got yourself" in e["en"]]
    from Core.manager import db_service
    guides = {str(v) for v in db_service._BROWSE_DELETE_GUIDE.values()}
    assert len(guides) >= 4
    for ko in guides:
        en = EN.get(ko, "")
        assert en and en[0].islower(), f"{ko!r} → {en!r}: 대시 뒤에 이어지는 말은 소문자로"


def test_about_intro_does_not_repeat_the_banner():
    """정보 탭 소개 줄은 바로 위 배너 그림의 슬로건(docs/brand/generate.py TAGLINE_SERVER_*)을 되풀이하지 않는다(계획 8, 관리 패널 5d 후속) —
    배너가 '무엇인지'를 말하고 소개 줄은 '무엇을 맡는지·어디서 처리하는지'를 말한다."""
    html = (SERVER_DIR / "Ui" / "web" / "index.html").read_text(encoding="utf-8")
    start = html.index('<section id="tab-about"')
    basic = html[start:html.index('<details class="fold" id="about-libs" data-detail>', start)]
    intro = [text for _, text in SCAN.scan_html_texts(basic) if "외부 서비스" in text]
    assert len(intro) == 1, intro
    brand = (REPO_DIR / "docs" / "brand" / "generate.py").read_text(encoding="utf-8")
    for name, lang in (("TAGLINE_SERVER_KO", "ko"), ("TAGLINE_SERVER_EN", "en")):
        tagline = re.search(r'^%s = "([^"]*)"$' % name, brand, re.M).group(1)
        text = intro[0] if lang == "ko" else EN.get(intro[0], "")
        assert text, "소개 줄의 영어 번역이 없다"
        for half in tagline.split(" · "):
            head = " ".join(half.split()[:3])
            assert head not in text, f"{name}: 소개 줄이 배너의 {head!r}를 되풀이 — {text!r}"
```


test_diag_bundle.py — `test_readme_uses_the_panel_words_and_keeps_the_file_names`:

바꾸기 전:
```python
    for word in ("API 키·접속 코드는 설정 여부만", "API 키·접속 코드 값", "대화 엔진 종류와 설치된 빌드", "데이터 상태", "대화 모델 로그",
                 "데이터 파일", "목소리 엔진의 기록", "graphics cards, chat engine type and installed builds", "data status",
                 "API keys / the access code only as set or not set", "the values of API keys and the access code", "the chat model log",
                 "the data file", "the control panel's System log", "Lines from the voice engine"):
```
바꾼 뒤:
```python
    # 로그 두 카드의 이름은 '서버 기록'·'대화 모델 기록'(계획 8 — 스펙 control-panel-ui §2 표, 예전 'System 로그'·'대화 모델 로그')
    for gone in ("System 로그", "System log", "대화 모델 로그"):
        assert gone not in readme, f"README에 옛 카드 이름 {gone!r}"
    for word in ("API 키·접속 코드는 설정 여부만", "API 키·접속 코드 값", "대화 엔진 종류와 설치된 빌드", "데이터 상태", "대화 모델 기록",
                 "관리 패널 서버 기록 끝 300줄", "데이터 파일", "목소리 엔진의 기록", "graphics cards, chat engine type and installed builds",
                 "data status", "API keys / the access code only as set or not set", "the values of API keys and the access code",
                 "the chat model log", "the data file", "the control panel's server log", "Lines from the voice engine"):
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py tests/manager/test_diag_bundle.py -q -p no:cacheprovider`
Expected: FAIL — `11 failed, 225 passed` — 웹 계약의 `test_llm_tab_uses_model_dropdowns_and_has_no_path_pickers`·`test_llm_tab_basic_model_card_and_advanced_cards`·`test_result_notice_opens_the_logs_tab_when_shown`·`test_about_tab_basic_view_follows_the_spec`·새 `test_log_cards_and_advanced_labels_use_plain_names`, 문구 게이트의 `test_server_strings_do_not_name_old_screens`(README의 "System 로그")·새 `test_basic_view_tooltips_have_no_dev_terms`·새 `test_english_copy_leftovers`·새 `test_about_intro_does_not_repeat_the_banner`, `test_diag_bundle.py`의 `test_readme_uses_the_panel_words_and_keeps_the_file_names`, 데이터 탭 문구 게이트 `test_data_update_about_tab_strings_have_no_dev_terms`(형식 표의 "JSON (.json)" — 한국어·영어 두 줄).

- [ ] **Step 3: 로그 카드 이름 — 탭·풍선·진단 묶음**

logs.js — 머리 주석:

바꾸기 전:
```js
// 위에서부터 서버 상태(표시등 6개·실행 백엔드·실행 정보 — logs/server_state.js) · 진단([진단 정보 복사]·[진단 묶음 저장]) · System 로그 ·
// LLM 로그 · GPU 사용량 · API 사용량(API 모드에서만) · 웹 검색 시험 — 모두 다른 탭에서 옮겨 왔다(2단계·홈 단계, 동작 그대로).
```
바꾼 뒤:
```js
// 위에서부터 서버 상태(표시등 6개·실행 백엔드·실행 정보 — logs/server_state.js) · 진단([진단 정보 복사]·[진단 묶음 저장]) · 서버 기록(예전
// 'System 로그') · 대화 모델 기록(예전 'LLM 로그' — 두 이름은 스펙 2026-10-13 control-panel-ui §2 표, 계획 8) · GPU 사용량 · API 사용량(API
// 모드에서만) · 웹 검색 시험 — 모두 다른 탭에서 옮겨 왔다(2단계·홈 단계, 동작 그대로). 코드의 "System 로그창"은 서버 기록 창이다.
```

logs.js — `init`:

바꾸기 전:
```js
      <div class="row card-head"><h3>${t("System 로그")}</h3><span class="spacer"></span>
```
바꾼 뒤:
```js
      <div class="row card-head"><h3>${t("서버 기록")}</h3><span class="spacer"></span>
```

logs.js — `init`:

바꾸기 전:
```js
      <div class="row card-head"><h3>${t("LLM 로그")}</h3><span class="spacer"></span>
```
바꾼 뒤:
```js
      <div class="row card-head"><h3>${t("대화 모델 기록")}</h3><span class="spacer"></span>
```


diag_log.js — `toggleHtml`:

바꾸기 전:
```js
  return `<span class="save-pair"><label id="mon-diag-log-label" title="${t("System 로그를 data/logs/server.log 파일에도 남깁니다(1MB가 차면 새 파일로 넘기고 이전 파일은 세 개까지 둡니다). 대화 모델 로그는 빼지만 대화 조각이 섞일 수 있습니다. 바로 저장됩니다.")}"><input type="checkbox" id="mon-diag-log"> ${t("진단 로그 파일")}</label>
```
바꾼 뒤:
```js
  return `<span class="save-pair"><label id="mon-diag-log-label" title="${t("서버 기록을 data/logs/server.log 파일에도 남깁니다(1MB가 차면 새 파일로 넘기고 이전 파일은 세 개까지 둡니다). 대화 모델 기록은 빼지만 대화 조각이 섞일 수 있습니다. 바로 저장됩니다.")}"><input type="checkbox" id="mon-diag-log"> ${t("진단 로그 파일")}</label>
```

diag_log.js — `renderDiagLog`:

바꾸기 전:
```js
  const base = t("System 로그를 data/logs/server.log 파일에도 남깁니다(1MB가 차면 새 파일로 넘기고 이전 파일은 세 개까지 둡니다). 대화 모델 로그는 빼지만 대화 조각이 섞일 수 있습니다. 바로 저장됩니다.");
```
바꾼 뒤:
```js
  const base = t("서버 기록을 data/logs/server.log 파일에도 남깁니다(1MB가 차면 새 파일로 넘기고 이전 파일은 세 개까지 둡니다). 대화 모델 기록은 빼지만 대화 조각이 섞일 수 있습니다. 바로 저장됩니다.");
```

diag_log.js — `saveDiagLog`:

바꾸기 전:
```js
    else report(on ? t("진단 로그 파일을 켰습니다 — System 로그가 data/logs/server.log에도 남습니다")
```
바꾼 뒤:
```js
    else report(on ? t("진단 로그 파일을 켰습니다 — 서버 기록이 data/logs/server.log에도 남습니다")
```


notice.js — `syncHint`:

바꾸기 전:
```js
    p.text.title = t("눌러서 기록·진단 탭의 로그로 이동");
```
바꾼 뒤:
```js
    p.text.title = t("눌러서 기록·진단 탭의 서버 기록으로 이동");
```


diag_bundle.py — `README_TEXT` — 한국어:

바꾸기 전:
```python
    "- panel_log_tail.txt: 관리 패널 System 로그 끝 300줄",                                  # loc-ignore — 진단 묶음 안내 파일
    "- server_log_tail.txt: 진단 로그 파일을 켜 두었을 때만, 그 끝 300줄",                     # loc-ignore — 진단 묶음 안내 파일
    "들어 있지 않은 것: API 키·접속 코드 값, 대화 기록과 기억, 대화 모델 로그, 참조 음성 파일, 데이터 파일",   # loc-ignore — 진단 묶음 안내 파일
```
바꾼 뒤:
```python
    "- panel_log_tail.txt: 관리 패널 서버 기록 끝 300줄",                                    # loc-ignore — 진단 묶음 안내 파일
    "- server_log_tail.txt: 진단 로그 파일을 켜 두었을 때만, 그 끝 300줄",                     # loc-ignore — 진단 묶음 안내 파일
    "들어 있지 않은 것: API 키·접속 코드 값, 대화 기록과 기억, 대화 모델 기록, 참조 음성 파일, 데이터 파일",   # loc-ignore — 진단 묶음 안내 파일
```

diag_bundle.py — `README_TEXT` — 영어:

바꾸기 전:
```python
    "- panel_log_tail.txt: the last 300 lines of the control panel's System log",
```
바꾼 뒤:
```python
    "- panel_log_tail.txt: the last 300 lines of the control panel's server log",
```


- [ ] **Step 4: 고급 칸 이름표의 쉬운 이름**

hidden_values.js — 머리 주석:

바꾸기 전:
```js
// 부르는 곳: main.js(boot — 설정을 읽으면 remember, 탭을 그린 뒤 install, [설정 적용] 성공 뒤 refresh). 다시 그리는 때:
```
바꾼 뒤:
```js
// 고급 칸의 이름표(기술 용어 그대로)에는 이 쉬운 이름을 괄호로 덧붙인다(labelPlainNames — 둘이 서로를 품으면 덧붙이지 않는다): 알림에서 [보기]로
// 옮겨 간 칸이 알림이 말한 칸인지 잇기 어려웠다("대화 길이" → 이름표 "컨텍스트", 관리 패널 7단계 후속 — 계획 8).
// 부르는 곳: main.js(boot — 설정을 읽으면 remember, 탭을 그린 뒤 install·labelPlainNames, [설정 적용] 성공 뒤 refresh). 다시 그리는 때:
```

hidden_values.js — `render` 아래 — 새 `labelPlainNames`:

바꾸기 전:
```js
}

/** 다시 그리기를 잡는다 — 화면 전환 알림이 여럿 겹쳐도 한 번, 탭이 DOM을 다 바꾼 뒤에. */
```
바꾼 뒤:
```js
}

/** 고급 칸 이름표에 숨긴 값 알림의 쉬운 이름을 괄호로 덧붙인다 — 한 키만 가진 고급 칸(data-setting이 하나, data-level="advanced")의 이름표
 *  (label·legend — 묶음 칸은 바로 아래 legend)에, 이름표와 쉬운 이름이 서로를 품지 않을 때만("빠른 생성 (MTP)"·"빠른 생성", "주소"·"외부 서비스
 *  주소"는 덧붙이지 않는다). 이름표는 고급 화면용 기술 용어 그대로 둔다(5a 결정). 부팅 때 탭 DOM을 그린 뒤 한 번(main.js) — 이미 단 이름표는
 *  건너뛴다. 사용자 글이 아닌 고정 이름표라 textContent로만 단다. */
export function labelPlainNames() {
  for (const el of document.querySelectorAll('[data-setting][data-level="advanced"]')) {
    const keys = el.dataset.setting.split(" ");
    if (keys.length !== 1 || !Object.prototype.hasOwnProperty.call(NOTICE_NAMES, keys[0])) continue;
    const label = el.matches("fieldset") ? el.querySelector(":scope > legend") : el.querySelector("label, legend");
    if (!label || label.querySelector(".plain-name")) continue;
    const name = t(NOTICE_NAMES[keys[0]]);
    const own = label.textContent.trim().toLowerCase();
    const plain = name.toLowerCase();
    if (!own || own.includes(plain) || plain.includes(own)) continue;
    const span = document.createElement("span");
    span.className = "plain-name muted";
    span.textContent = ` (${name})`;
    label.append(span);
  }
}

/** 다시 그리기를 잡는다 — 화면 전환 알림이 여럿 겹쳐도 한 번, 탭이 DOM을 다 바꾼 뒤에. */
```


main.js — `boot`:

바꾸기 전:
```js
  markPanelOnlyFields();       // 탭 DOM이 그려진 뒤 — 관리 전용 칸 묶음에 '재시작 없음' 표시
```
바꾼 뒤:
```js
  markPanelOnlyFields();       // 탭 DOM이 그려진 뒤 — 관리 전용 칸 묶음에 '재시작 없음' 표시
  hiddenValues.labelPlainNames();   // 탭 DOM이 그려진 뒤 — 고급 칸 이름표에 숨긴 값 알림의 쉬운 이름(괄호, 둘이 다를 때만)
```


style.css — `.hidden-values > span` 아래 — 새 `.plain-name`:

바꾸기 전:
```css
.hidden-values > span { flex: 1 1 0; min-width: 0; }
```
바꾼 뒤:
```css
.hidden-values > span { flex: 1 1 0; min-width: 0; }
/* 고급 칸 이름표 뒤의 쉬운 이름(hidden_values.js labelPlainNames — "컨텍스트 (대화 길이)") — 이름표보다 흐리게, 굵기는 보통 */
.plain-name { font-weight: normal; }
```


- [ ] **Step 5: 풍선·소개 줄**

model_select.js — `MODEL_TITLE`·`LORA_TITLE`:

바꾸기 전:
```js
export const MODEL_TITLE =
  "Models/LLM/ 바로 아래 폴더를 하나씩 대화 모델로 나열합니다. 직접 구한 모델도 폴더째 넣으면 보입니다(코어 GGUF + mmproj GGUF 필수, 빠른 생성 파일(MTP)·캐릭터 말투(LoRA) 파일은 선택)."; // loc-key
export const LORA_TITLE =
  "모델 폴더 안의 캐릭터 말투(LoRA) 파일만 보입니다. 다운로드 탭의 캐릭터 말투(LoRA)에서 받으면 이 폴더에 저장됩니다. 직접 넣는 파일의 이름 규칙: {캐릭터}-{모델키 소문자}.lora.gguf (예: lucia-gemma4_31b.lora.gguf)"; // loc-key
```
바꾼 뒤:
```js
// 기본 화면 카드의 풍선이라 파일 형식(GGUF·mmproj·.lora.gguf)은 쓰지 않는다(풍선 문구 게이트 — 계획 8): 빠진 파일은 고급 요약 줄
// (renderSummary — 고를 수 없는 폴더와 사유), 말투 파일 이름 규칙은 다운로드 탭 그 줄의 '▸ 자세히'(서버 lora_items tooltip)에 있다
export const MODEL_TITLE =
  "모델 폴더(Models/LLM) 바로 아래 폴더를 하나씩 대화 모델로 보여 줍니다. 직접 구한 모델도 폴더째 넣으면 보입니다. 필요한 파일이 빠진 폴더는 고를 수 없고, 빠진 파일은 '고급 설정 보기'를 켜고 목록 아래 줄에서 볼 수 있습니다."; // loc-key
export const LORA_TITLE =
  "고른 대화 모델 폴더 안의 캐릭터 말투(LoRA) 파일만 보입니다. 다운로드 탭의 캐릭터 말투(LoRA)에서 받으면 이 폴더에 저장됩니다. 직접 넣는 파일의 이름 규칙은 다운로드 탭 그 줄의 '▸ 자세히'에 있습니다."; // loc-key
```


monitoring.js — `clientsRowHtml`:

바꾸기 전:
```js
        title="${t("서버에 연결된 캐릭터 앱 — 이름은 그 기기가 보낸 컴퓨터 이름(없으면 주소)입니다. 이름에 마우스를 올리면 종류·주소·접속 시간이 보입니다.")}"></span></div>`;
```
바꾼 뒤:
```js
        title="${t("서버에 연결된 캐릭터 앱 — 이름은 그 기기가 보낸 컴퓨터 이름이고, 보내지 않았으면 '이 컴퓨터'·'안경'이나 접속 주소로 보입니다. 이름에 마우스를 올리면 종류·접속 시간(다른 기기면 주소도)이 보입니다.")}"></span></div>`;
```


index.html — 정보 탭 소개 줄:

바꾸기 전:
```html
          바탕화면 위의 Live2D / VRM 캐릭터를 위한 서버입니다. 대화·목소리·감정 분석을 이 컴퓨터에서 처리하고, 원하면 대화는 외부 서비스로 처리할 수도 있습니다.
```
바꾼 뒤:
```html
          캐릭터의 성격·목소리·기억을 맡고, 캐릭터 앱이 여기에 접속합니다. 대화·목소리·감정 분석은 이 컴퓨터에서 처리하고, 원하면 대화는 외부 서비스로 처리할 수도 있습니다.
```


데이터 탭 대화 내보내기 형식 — JSON은 확장자 대신 쓰임새로:

chat_export.js — `FORMATS` — JSON 라벨:

바꾸기 전:
```js
// 형식 — 서버 chat_export.FORMATS의 값. 라벨은 원문 키(그릴 때 t())
const FORMATS = [
  { value: "md", label: "Markdown (.md)" },
  { value: "txt", label: "텍스트 (.txt)" }, // loc-key
  { value: "json", label: "JSON (.json)" },
```
바꾼 뒤:
```js
// 형식 — 서버 chat_export.FORMATS의 값. 라벨은 원문 키(그릴 때 t()). 고르지 않은 선택지도 기본 화면 글이라(수집기가 모두 모은다 — 계획 8)
// JSON은 확장자('.json' — 개발 파일 이름 규칙) 대신 쓰임새로 부른다. 받은 파일 이름에는 그대로 .json이 붙는다
const FORMATS = [
  { value: "md", label: "Markdown (.md)" },
  { value: "txt", label: "텍스트 (.txt)" }, // loc-key
  { value: "json", label: "JSON (다른 프로그램용)" }, // loc-key
```


- [ ] **Step 6: 번역 표에 새 문구 영어 넣기(영어 다듬기 다섯 줄 포함)**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_8_task8.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "JSON (다른 프로그램용)",
    "ctx": "",
    "en": "JSON (for other programs)"
  },
  {
    "ko": "고른 대화 모델 폴더 안의 캐릭터 말투(LoRA) 파일만 보입니다. 다운로드 탭의 캐릭터 말투(LoRA)에서 받으면 이 폴더에 저장됩니다. 직접 넣는 파일의 이름 규칙은 다운로드 탭 그 줄의 '▸ 자세히'에 있습니다.",
    "ctx": "",
    "en": "Only character style (LoRA) files inside the chosen chat model's folder are shown. Downloads from the Downloads tab's character style (LoRA) list are saved to this folder. The naming rule for files you add yourself is under '▸ Details' on that row of the Downloads tab."
  },
  {
    "ko": "눌러서 기록·진단 탭의 서버 기록으로 이동",
    "ctx": "",
    "en": "Click to open the server log in the Logs & diagnostics tab"
  },
  {
    "ko": "대화 모델 기록",
    "ctx": "",
    "en": "Chat model log"
  },
  {
    "ko": "모델 폴더(Models/LLM) 바로 아래 폴더를 하나씩 대화 모델로 보여 줍니다. 직접 구한 모델도 폴더째 넣으면 보입니다. 필요한 파일이 빠진 폴더는 고를 수 없고, 빠진 파일은 '고급 설정 보기'를 켜고 목록 아래 줄에서 볼 수 있습니다.",
    "ctx": "",
    "en": "Shows each folder directly under the model folder (Models/LLM) as a chat model. Models you downloaded yourself show up too if you put them in as a folder. A folder missing a needed file can't be picked; turn on 'Show advanced' to see the missing files on the line below the list."
  },
  {
    "ko": "서버 기록",
    "ctx": "",
    "en": "Server log"
  },
  {
    "ko": "서버 기록을 data/logs/server.log 파일에도 남깁니다(1MB가 차면 새 파일로 넘기고 이전 파일은 세 개까지 둡니다). 대화 모델 기록은 빼지만 대화 조각이 섞일 수 있습니다. 바로 저장됩니다.",
    "ctx": "",
    "en": "Also writes the server log to data/logs/server.log (moves on to a new file at 1 MB and keeps up to three older files). The chat model log is left out, but bits of conversation can still appear. Saved right away."
  },
  {
    "ko": "서버에 연결된 캐릭터 앱 — 이름은 그 기기가 보낸 컴퓨터 이름이고, 보내지 않았으면 '이 컴퓨터'·'안경'이나 접속 주소로 보입니다. 이름에 마우스를 올리면 종류·접속 시간(다른 기기면 주소도)이 보입니다.",
    "ctx": "",
    "en": "Character apps connected to the server - the name is the computer name the device sent, or 'This computer', 'Glasses' or its address if it sent none. Hover over a name to see the kind and connection time (and the address for other devices)."
  },
  {
    "ko": "진단 로그 파일을 켰습니다 — 서버 기록이 data/logs/server.log에도 남습니다",
    "ctx": "",
    "en": "Turned on the diagnostic log file - the server log is also written to data/logs/server.log"
  },
  {
    "ko": "캐릭터의 성격·목소리·기억을 맡고, 캐릭터 앱이 여기에 접속합니다. 대화·목소리·감정 분석은 이 컴퓨터에서 처리하고, 원하면 대화는 외부 서비스로 처리할 수도 있습니다.",
    "ctx": "",
    "en": "It keeps your character's personality, voice and memories, and the character app connects to it. Chat, voice and emotion analysis run on this computer, and if you like, the chat can run on an external service instead."
  },
  {
    "ko": "아직 받을 수 있는 대화 모델이 없습니다 — 직접 구한 모델을 넣거나 외부 서비스를 쓸 수 있습니다",
    "ctx": "",
    "en": "No chat model can be downloaded yet - you can add a model you downloaded yourself or use an external service"
  },
  {
    "ko": "직접 구한 모델을 넣거나 외부 서비스를 쓸 수 있습니다",
    "ctx": "",
    "en": "You can add a model you downloaded yourself or use an external service"
  },
  {
    "ko": "기억 탭의 '기억 목록'에서 지우세요",
    "ctx": "",
    "en": "delete them in 'Memory list' on the Memory tab"
  },
  {
    "ko": "기억 탭의 '대화 목록'에서 지우세요",
    "ctx": "",
    "en": "delete them in 'Conversations' on the Memory tab"
  },
  {
    "ko": "캐릭터 탭의 '저장해 둔 캐릭터(프로필)'에서 지우세요",
    "ctx": "",
    "en": "delete them in 'Saved characters (profiles)' on the Character tab"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 `web: +10 −9`(1699 → 1700개). `fill`은 열 새 줄과 이미 있는 다섯 줄(직접 받은 모델 둘·행 삭제 안내 셋)의 영어를 함께 쓴다 — `15개 채움`.

- [ ] **Step 7: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py tests/manager/test_diag_bundle.py -q -p no:cacheprovider`
Expected: PASS — `236 passed`(웹 계약 205·문구 게이트 18)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `45 passed`

자체 점검: Node 문법 검사 — `tabs/logs.js`·`tabs/logs/diag_log.js`·`notice.js`·`hidden_values.js`·`main.js`·`tabs/llm/model_select.js`·`tabs/monitoring.js`·`tabs/sql/chat_export.js`.

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/logs.js OpenMascotAI_Server/Ui/web/js/tabs/logs/diag_log.js OpenMascotAI_Server/Ui/web/js/notice.js OpenMascotAI_Server/Core/manager/diag_bundle.py OpenMascotAI_Server/Ui/web/js/hidden_values.js OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/js/tabs/llm/model_select.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js OpenMascotAI_Server/Ui/web/index.html OpenMascotAI_Server/Ui/web/js/tabs/sql/chat_export.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py OpenMascotAI_Server/tests/manager/test_basic_view_copy.py OpenMascotAI_Server/tests/manager/test_diag_bundle.py
git commit -m "feat(server,web): 이름과 풍선 — 로그 카드는 '서버 기록'·'대화 모델 기록'(진단 묶음 README·옛 화면 이름 게이트도), 고급 칸 이름표에 숨긴 값 알림의 쉬운 이름을 괄호로, 기본 화면 풍선도 금지어 게이트에(폴더 이름 Models/LLM은 빼고) — 대화 모델·캐릭터 말투 드롭다운 풍선을 고친다, 홈 연결된 앱 풍선·정보 탭 소개 줄, 데이터 탭 대화 내보내기 형식 'JSON (다른 프로그램용)'(게이트가 형식 표도 본다), 영어 다듬기

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 9: 웹 — 누른 바로 뒤의 틈: 두 번 다시 시작·저장 중에 친 글·누르고 있던 Enter·첫 진행 줄

앞 단계 검토가 남긴 "누른 뒤 상태가 오기 전" 틈 다섯을 막는다.

- 홈 [다시 시작](`tabs/monitoring.js`): 서버는 다시 시작을 백그라운드로 받아 응답이 바로 오고 '다시 시작하는 중' 상태 프레임은 조금 뒤에 온다 — 그 틈에 또 누르면 다시 시작이 두 번 돌았다(6단계 Task 7 검토). 누르면 바쁨(`busy.js` — 누름은 무시하고 포커스는 버튼에 남는다)으로 두고, "restarting" 프레임이 오거나(그때 버튼은 숨는다) 5초가 지나면 푼다(`holdRestart`·`RESTART_HOLD_MS`). 요청이 실패하면 바로 푼다(`callServerApi`가 성공 여부를 돌려준다).
- 기억 고치는 줄(`tabs/memory.js`): [저장]이 도는 동안 그 줄에 더 친 글은 응답 뒤 줄이 닫히며 사라졌다(7단계 Task 6 검토 — 같은 경쟁의 메모·프로필 이름은 7단계 검토 수정 `54460354`가 고쳤다). 칸이 보낸 값과 다르면 줄을 연 채 두고(다시 그려도 친 글을 옮긴다 — `renderGrid`·`editRow(f, carry)`, 기준은 저장된 값이라 저장하지 않은 입력으로 남아 탭 점·떠나기 창이 말한다) "고쳤습니다 — 저장하는 동안 더 고친 글은 아직 저장하지 않았습니다. 다시 [저장]을 누르세요"라고 한다.
- 데이터 탭(`tabs/sql.js`): '백업' 카드에서 백업 파일을 만드는 동안 [백업에서 되돌리기]를 누르면 "다른 데이터 작업이 끝난 뒤 다시 누르세요"가 같은 결과 줄의 "백업 파일을 만드는 중…"을 덮었다 — 작업이 진행을 쓰는 줄(`busyLine`)이면 덮지 않는다(진행 줄이 이미 말한다). 파일을 고르는 사이 서버가 켜지거나 다른 작업이 시작되면 말없이 끝났다 → 까닭을 그 카드 줄에(누를 때·파일을 고른 뒤·창 뒤가 같은 도우미 `refuseImport`, 5d 최종 검토).
- [컨셉 만들기](`tabs/character.js`): 첫 줄 "대화 모델을 불러오는 중… 보통 수십 초 걸립니다"를 누르자마자 내서, 서버가 바로 거절해도(서버가 켜져 있음) 거절 줄 앞에 번쩍였다(5c 최종 검토) — 0.3초 기다렸다가 내고(`FIRST_STAGE_DELAY_MS`), 그 사이 서버의 진행 프레임이나 응답이 오면 내지 않는다.
- 패널 안 창을 닫은 Enter(`panel_window.js` `holdEnterRepeats` — `focusBack`이 건다): 창이 닫히면 포커스가 연 버튼으로 돌아가는데, 창을 닫은 Enter(파일 고르기의 파일 줄·확인 창 버튼)를 누르고 있으면 그 반복이 연 버튼을 다시 눌러 창이 또 열렸다(Task 13의 점검기를 만들며 코드에서 찾았다 — 그 점검기의 파일 고르기 확인이 이 꼴을 본다). 그 Enter를 떼거나 다른 키를 새로 누를 때까지 반복(`keydown` repeat — 막으면 따라오는 keypress도 없다)을 버린다. 새로 누른 키는 막지 않는다 — 창을 마우스로 닫았으면 첫 새 누름에 거둔다.

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js` (import, 새 `RESTART_HOLD_MS`·`restartHold`, [다시 시작] 처리기, `callServerApi`, 새 `holdRestart`, `applyStatus`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/memory.js` (`renderGrid`, 새 `typedInRow`, `editRow`, `onSave`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/sql.js` (새 `busyLine`, `refuseWhileBusy`, 새 `refuseImport`, 네 데이터 작업)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/character.js` (새 `FIRST_STAGE_DELAY_MS`·`firstStageTimer`, `init`)
- Modify: `OpenMascotAI_Server/Ui/web/js/panel_window.js` (머리 주석, `focusBack`, 새 `holdEnterRepeats`)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

되돌리기 처리 순서를 고정하던 두 테스트를 `refuseImport` 꼴로 고치고, 새 계약(`test_presses_right_after_a_press_neither_double_nor_vanish`)을 더한다.

test_web_ui_static.py — `test_data_tab_restore_waits_for_a_stopped_server`:

바꾸기 전:
```python
    assert "if (isBlocked(importBtn)) {" in init and 'say("sql-backup", t(GATE_CLICK), "log-warning", [], { log: false });' in init, \
        "막힌 버튼을 누르면 할 일(서버 잠시 멈추기)을 말한다 — 까닭 줄과 같은 글을 되풀이하지 않는다"
```
바꾼 뒤:
```python
    # 막힌 버튼을 누르면 할 일(서버 잠시 멈추기)을 말한다 — 까닭 줄과 같은 글을 되풀이하지 않는다. 누를 때·파일을 고른 뒤·창 뒤가 같은 도우미(계획 8)
    assert "if (refuseImport(importBtn)) return;" in init
    assert 'if (!isBlocked(importBtn)) return false;\n  say("sql-backup", t(GATE_CLICK), "log-warning", [], { log: false });' \
        in _fn_body(sql, "function refuseImport(")
```

test_web_ui_static.py — `test_data_tab_restore_waits_for_a_stopped_server`:

바꾸기 전:
```python
    assert 'if (refuseWhileBusy(importBtn, "sql-backup")) return;' in init
```
바꾼 뒤:
```python
    assert "if (refuseImport(importBtn)) return;" in init
```

test_web_ui_static.py — `test_data_and_update_dialogs_say_what_goes_and_recheck`:

바꾸기 전:
```python
    order = ["await confirmDialog(restoreBackupDialog(file.name))", "if (busy || isBlocked(importBtn)) {",
             'say("sql-backup", t(busy ? OTHER_JOB : GATE_CLICK), "log-warning", [], { log: false });', "busy = true;"]
    assert [imp.index(x) for x in order] == sorted(imp.index(x) for x in order), "묻고, 게이트·바쁨을 다시 보고, 되돌린다"
```
바꾼 뒤:
```python
    order = ["if (refuseImport(importBtn)) return;            //", "await confirmDialog(restoreBackupDialog(file.name))",
             "if (refuseImport(importBtn)) return;\n  busy = true;"]
    assert [imp.index(x) for x in order] == sorted(imp.index(x) for x in order), "고른 뒤·묻고 난 뒤 게이트·바쁨을 다시 보고, 되돌린다"
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_presses_right_after_a_press_neither_double_nor_vanish():
    """계획 8 — 누른 뒤 바로 일어나는 일(관리 패널 5c·5d·6·7단계 후속):
    기억 고치는 줄의 [저장]이 도는 동안 더 친 글은 버리지 않는다(줄을 연 채, 기준은 보낸 값 — 다시 그려도 친 글을 옮긴다). 데이터 탭에서 같은
    카드의 진행 줄("백업 파일을 만드는 중…")을 다른 버튼의 거절 문장이 덮지 않고, 파일을 고르는 사이 서버가 켜졌거나 다른 작업이 시작됐으면
    말없이 끝나지 않는다. 홈 [다시 시작]은 '다시 시작하는 중' 프레임(또는 5초)까지 바쁨 — 빠른 두 번째 누름이 다시 시작을 두 번 돌리지 않는다.
    [컨셉 만들기]의 첫 단계 줄은 0.3초 뒤 — 바로 거절되면 "불러오는 중…"이 번쩍이지 않는다. 패널 안 창을 닫은 Enter를 누르고 있어도 그 반복이
    연 버튼을 다시 눌러 창을 또 열지 않는다(scripts/ui/check_panel_behavior.py의 파일 고르기 점검)."""
    mem = _read("tabs/memory.js")
    typed = _fn_body(mem, "function typedInRow(")
    assert 'if (!row || row.dataset.row !== String(id)) return null;' in typed
    grid = _fn_body(mem, "function renderGrid(")
    assert grid.index("const carry = editingId === null ? null : typedInRow(editingId);") < grid.index("grid.replaceChildren(table);")
    assert "editRow(f, carry)" in grid
    row = _fn_body(mem, "function editRow(")
    assert row.startswith("function editRow(f, carry = null) {")
    assert row.index("sel.dataset.orig = sel.value;") < row.index("input.value = carry.content;"), "기준은 저장된 값, 칸에는 친 글"
    save = _fn_body(mem, "function onSave(")
    for needle in ("const typed = typedInRow(id);",
                   "const more = Boolean(typed) && (typed.content.trim() !== cleaned || typed.category !== category);",
                   "if (!more) editingId = null;",
                   't("고쳤습니다 — 저장하는 동안 더 고친 글은 아직 저장하지 않았습니다. 다시 [저장]을 누르세요")'):
        assert needle in save, needle
    assert "editingId = null;\n      say(" not in save
    sql = _read("tabs/sql.js")
    assert 'if (line !== busyLine) say(line, t(OTHER_JOB), "log-warning", [], { log: false });' in _fn_body(sql, "function refuseWhileBusy(")
    refuse = _fn_body(sql, "function refuseImport(")
    assert refuse.index('if (refuseWhileBusy(importBtn, "sql-backup")) return true;') < refuse.index("if (!isBlocked(importBtn)) return false;") \
        < refuse.index('say("sql-backup", t(GATE_CLICK), "log-warning", [], { log: false });')
    for fn, line in (("async function onExport()", "sql-backup"), ("async function onImportFile(ev)", "sql-backup"),
                     ("async function onClearLogs()", "sql-reset"), ("async function onResetSettings()", "sql-reset")):
        body = _fn_body(sql, fn)
        assert f'busy = true;\n  busyLine = "{line}";' in body and 'busy = false;\n    busyLine = "";' in body, fn
    assert _fn_body(sql, "async function onImportFile(ev)").count("if (refuseImport(importBtn)) return;") == 2
    mon = _read("tabs/monitoring.js")
    assert 'import { isBusy, setBusy } from "../busy.js";' in mon and "const RESTART_HOLD_MS = 5000;" in mon
    for needle in ("if (isBusy(restartBtn)) return;", "holdRestart(true);",
                   'if (!(await callServerApi("/api/server/restart", RESTART_FAILED))) holdRestart(false);'):
        assert needle in mon, needle
    hold = _fn_body(mon, "function holdRestart(")
    assert "restartHold = on ? setTimeout(() => holdRestart(false), RESTART_HOLD_MS) : null;" in hold and "setBusy(btn, on);" in hold
    status = _fn_body(mon, "function applyStatus(")
    assert status.index('if (restartHold && s && s.overall === "restarting") holdRestart(false);') < status.index("running = statusCard.active(s);")
    call = _fn_body(mon, "async function callServerApi(")
    assert "return true;" in call and "return false;" in call
    ch = _read("tabs/character.js")
    assert "const FIRST_STAGE_DELAY_MS = 300;" in ch
    click = ch[ch.index('btn.addEventListener("click", async () => {'):]
    click = click[:click.index("\n  });")]
    assert click.index("firstStageTimer = setTimeout(() => {") < click.index('say(t(STAGE_TEXT[apiMode ? "api" : "loading"]));') \
        < click.index("}, FIRST_STAGE_DELAY_MS);") < click.index('await api.post("/api/character/generate"')
    assert click.index("} finally {") < click.rindex("clearTimeout(firstStageTimer);")
    progress = ch[ch.index('on("concept_gen"'):]
    progress = progress[:progress.index("});")]
    assert progress.index("clearTimeout(firstStageTimer);") < progress.index("say(t(STAGE_TEXT[p.stage]));")
    pw = _read("panel_window.js")
    hold = _fn_body(pw, "function holdEnterRepeats(")
    for needle in ('if (e.key === "Enter" && e.repeat) {', "e.preventDefault();", "e.stopImmediatePropagation();",
                   "} else if (!e.repeat) {", 'const onUp = (e) => { if (e.key === "Enter") off(); };',
                   'document.addEventListener("keydown", onDown, true);', 'document.addEventListener("keyup", onUp, true);'):
        assert needle in hold, needle
    assert _fn_body(pw, "export function focusBack(").startswith("export function focusBack(at) {\n  holdEnterRepeats();")
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: FAIL — `3 failed, 221 passed` — `test_data_tab_restore_waits_for_a_stopped_server`·`test_data_and_update_dialogs_say_what_goes_and_recheck`·새 `test_presses_right_after_a_press_neither_double_nor_vanish`.

- [ ] **Step 3: 홈 [다시 시작]**

monitoring.js — import 줄:

바꾸기 전:
```js
import { api } from "../api.js";
```
바꾼 뒤:
```js
import { api } from "../api.js";
import { isBusy, setBusy } from "../busy.js";
```

monitoring.js — `presetsLoading`:

바꾸기 전:
```js
let presetsLoading = false;
```
바꾼 뒤:
```js
let presetsLoading = false;
// [다시 시작]을 누른 뒤 '다시 시작하는 중' 상태 프레임을 기다리는 동안의 바쁨(holdRestart) — 그 사이 또 누르면 다시 시작이 두 번 돈다
const RESTART_HOLD_MS = 5000;
let restartHold = null;          // 그 기다림의 타이머(없으면 null)
```

monitoring.js — `init`:

바꾸기 전:
```js
  document.getElementById("mon-restart").addEventListener("click", () =>
    callServerApi("/api/server/restart", RESTART_FAILED));
```
바꾼 뒤:
```js
  const restartBtn = document.getElementById("mon-restart");
  restartBtn.addEventListener("click", async () => {
    if (isBusy(restartBtn)) return;
    holdRestart(true);
    if (!(await callServerApi("/api/server/restart", RESTART_FAILED))) holdRestart(false);
  });
```

monitoring.js — `holdRestart`:

바꾸기 전:
```js
  } catch (err) {
    report(t(failed, tErr(err)), "log-error");
  }
```
바꾼 뒤:
```js
    return true;
  } catch (err) {
    report(t(failed, tErr(err)), "log-error");
    return false;
  }
}

/** [다시 시작]을 누른 뒤 잠그기 — 서버는 다시 시작을 백그라운드로 받아 응답이 바로 오고 '다시 시작하는 중' 상태 프레임은 조금 뒤에 온다. 그 틈에
 *  또 누르면 다시 시작이 두 번 돌았다(관리 패널 6단계 후속, 계획 8). 바쁨 표시(busy.js — 누름은 무시하고 포커스는 버튼에 남는다)로 그 프레임이
 *  오거나(applyStatus — 그때 버튼은 숨는다) RESTART_HOLD_MS가 지날 때까지 둔다. 요청이 실패하면 바로 푼다. */
function holdRestart(on) {
  clearTimeout(restartHold);
  restartHold = on ? setTimeout(() => holdRestart(false), RESTART_HOLD_MS) : null;
  const btn = document.getElementById("mon-restart");
  if (btn) setBusy(btn, on);
```

monitoring.js — `applyStatus`:

바꾸기 전:
```js
function applyStatus(s) {
```
바꾼 뒤:
```js
function applyStatus(s) {
  if (restartHold && s && s.overall === "restarting") holdRestart(false);   // 누른 [다시 시작]이 받아들여졌다 — 이제 상태가 말한다
```


- [ ] **Step 4: 기억 고치는 줄**

memory.js — `renderGrid`:

바꾸기 전:
```js
  factsSig = sig;
```
바꾼 뒤:
```js
  factsSig = sig;
  // 고치는 줄을 연 채 다시 그리면(저장하는 동안 더 고친 글이 있어 줄을 닫지 않았다 — onSave) 칸에 친 글을 새 줄로 옮긴다
  const carry = editingId === null ? null : typedInRow(editingId);
```

memory.js — `renderGrid`:

바꾸기 전:
```js
  for (const f of facts) tbody.appendChild(f.id === editingId ? editRow(f) : viewRow(f));
```
바꾼 뒤:
```js
  for (const f of facts) tbody.appendChild(f.id === editingId ? editRow(f, carry) : viewRow(f));
```

memory.js — `editRow`:

바꾸기 전:
```js
/** 고치는 줄(tr) — 내용 input·분류 select + [저장]/[취소], Enter 저장·Esc 취소. 다른 칸은 보기 줄과 같은 자리. */
function editRow(f) {
```
바꾼 뒤:
```js
/** 고치는 줄(id)의 지금 칸 값 {content, category} — 그 줄이 열려 있지 않으면 null. */
function typedInRow(id) {
  const row = document.querySelector("#mem-grid tr[data-editing]");
  if (!row || row.dataset.row !== String(id)) return null;
  const input = row.querySelector('input[type="text"]');
  const sel = row.querySelector("select");
  return input && sel ? { content: input.value, category: sel.value } : null;
}

/** 고치는 줄(tr) — 내용 input·분류 select + [저장]/[취소], Enter 저장·Esc 취소. 다른 칸은 보기 줄과 같은 자리. carry({content, category})가
 *  있으면 다시 그린 줄이다 — 기준(data-orig)은 저장된 기억(f), 칸에는 그사이 친 글(저장하지 않은 입력으로 남는다). */
function editRow(f, carry = null) {
```

memory.js — `editRow`:

바꾸기 전:
```js
  sel.dataset.orig = sel.value;
```
바꾼 뒤:
```js
  sel.dataset.orig = sel.value;
  if (carry) {
    input.value = carry.content;
    sel.value = carry.category;
  }
```

memory.js — `onSave`:

바꾸기 전:
```js
      editingId = null;
      say("list", t("고쳤습니다 — 이제 직접 적은 기억으로 남습니다"), "log-success");
```
바꾼 뒤:
```js
      // 저장하는 동안 그 줄에 더 고친 글은 버리지 않는다(메모와 같은 규칙 — 관리 패널 7단계 후속, 계획 8): 칸이 보낸 값과 다르면 줄을 연 채
      // 두고(다시 그려도 친 글은 옮긴다 — renderGrid) 다시 [저장]을 누르라고 한다. 같으면 줄을 닫는다
      const typed = typedInRow(id);
      const more = Boolean(typed) && (typed.content.trim() !== cleaned || typed.category !== category);
      if (!more) editingId = null;
      if (more) say("list", t("고쳤습니다 — 저장하는 동안 더 고친 글은 아직 저장하지 않았습니다. 다시 [저장]을 누르세요"), "log-warning");
      else say("list", t("고쳤습니다 — 이제 직접 적은 기억으로 남습니다"), "log-success");
```


- [ ] **Step 5: 데이터 탭**

sql.js — `busy`:

바꾸기 전:
```js
let busy = false;            // 데이터 작업(백업·되돌리기·지우기·처음으로)이 도는 중 — 한 번에 하나
```
바꾼 뒤:
```js
let busy = false;            // 데이터 작업(백업·되돌리기·지우기·처음으로)이 도는 중 — 한 번에 하나
let busyLine = "";           // 그 작업이 진행·결과를 쓰는 결과 줄 id — 같은 카드의 다른 버튼은 그 줄을 덮지 않는다(refuseWhileBusy)
```

sql.js — `refuseWhileBusy`:

바꾸기 전:
```js
 *  그 버튼 카드의 결과 줄(line)에 까닭을 말하고 true. 둘 다 아니면 false(누름을 받는다). */
function refuseWhileBusy(button, line) {
  if (isBusy(button)) return true;
  if (!busy) return false;
  say(line, t(OTHER_JOB), "log-warning", [], { log: false });
```
바꾼 뒤:
```js
 *  그 버튼 카드의 결과 줄(line)에 까닭을 말하고 true — 단 그 작업이 같은 줄에 진행을 쓰는 중이면('백업' 카드의 만들기·되돌리기) 진행 줄이
 *  이미 말하므로 덮지 않는다(예전에는 "다른 데이터 작업이…"가 "백업 파일을 만드는 중…"을 덮었다 — 관리 패널 5d 후속, 계획 8). 둘 다 아니면
 *  false(누름을 받는다). */
function refuseWhileBusy(button, line) {
  if (isBusy(button)) return true;
  if (!busy) return false;
  if (line !== busyLine) say(line, t(OTHER_JOB), "log-warning", [], { log: false });
  return true;
}

/** [백업에서 되돌리기]를 지금 받을 수 없으면 까닭을 '백업' 카드 결과 줄에 말하고 true — 다른 데이터 작업이 도는 중(refuseWhileBusy)이거나 서버가
 *  켜져 있다(GATE_CLICK). 누를 때, 파일을 고른 뒤, 확인 창 뒤에 본다 — 그 사이에 바뀔 수 있다(예전에는 파일을 고르는 사이 서버가 켜지면 말없이
 *  끝났다 — 관리 패널 5d 후속, 계획 8). */
function refuseImport(importBtn) {
  if (refuseWhileBusy(importBtn, "sql-backup")) return true;
  if (!isBlocked(importBtn)) return false;
  say("sql-backup", t(GATE_CLICK), "log-warning", [], { log: false });
```

sql.js — `init`:

바꾸기 전:
```js
    if (refuseWhileBusy(importBtn, "sql-backup")) return;
    if (isBlocked(importBtn)) {
      say("sql-backup", t(GATE_CLICK), "log-warning", [], { log: false });
      return;
    }
```
바꾼 뒤:
```js
    if (refuseImport(importBtn)) return;
```

sql.js — `onExport`:

바꾸기 전:
```js
  if (refuseWhileBusy(button, "sql-backup")) return;
  busy = true;
  setBusy(button, true);
```
바꾼 뒤:
```js
  if (refuseWhileBusy(button, "sql-backup")) return;
  busy = true;
  busyLine = "sql-backup";
  setBusy(button, true);
```

sql.js — `onExport`:

바꾸기 전:
```js
    say("sql-backup", plain, "log-error", tech);
  } finally {
    busy = false;
    setBusy(button, false);
  }
```
바꾼 뒤:
```js
    say("sql-backup", plain, "log-error", tech);
  } finally {
    busy = false;
    busyLine = "";
    setBusy(button, false);
  }
```

sql.js — `onImportFile`:

바꾸기 전:
```js
  if (busy || isBlocked(importBtn)) return;       // 파일을 고르는 사이 서버가 켜졌다 — 까닭 줄이 보인다
  if (!(await confirmDialog(restoreBackupDialog(file.name)))) return;
  // 창이 열린 동안 서버가 켜져(상태 프레임) 게이트가 닫혔거나 다른 데이터 작업이 시작됐으면 되돌리지 않는다 — 할 일을 그 카드 결과 줄에
  if (busy || isBlocked(importBtn)) {
    say("sql-backup", t(busy ? OTHER_JOB : GATE_CLICK), "log-warning", [], { log: false });
    return;
  }
  busy = true;
```
바꾼 뒤:
```js
  if (refuseImport(importBtn)) return;            // 파일을 고르는 사이 서버가 켜졌거나 다른 데이터 작업이 시작됐다
  if (!(await confirmDialog(restoreBackupDialog(file.name)))) return;
  // 창이 열린 동안 서버가 켜져(상태 프레임) 게이트가 닫혔거나 다른 데이터 작업이 시작됐으면 되돌리지 않는다 — 할 일을 그 카드 결과 줄에
  if (refuseImport(importBtn)) return;
  busy = true;
  busyLine = "sql-backup";
```

sql.js — `onImportFile`:

바꾸기 전:
```js
    busy = false;
    restoring = false;
```
바꾼 뒤:
```js
    busy = false;
    busyLine = "";
    restoring = false;
```

sql.js — `onClearLogs`:

바꾸기 전:
```js
  if (refuseWhileBusy(button, "sql-reset")) return;
  busy = true;
  setBusy(button, true);
  say("sql-reset", t("대화 기록을 지우는 중…"));
```
바꾼 뒤:
```js
  if (refuseWhileBusy(button, "sql-reset")) return;
  busy = true;
  busyLine = "sql-reset";
  setBusy(button, true);
  say("sql-reset", t("대화 기록을 지우는 중…"));
```

sql.js — `onClearLogs`:

바꾸기 전:
```js
    const [plain, tech] = failure(err, t(CLEAR_FAILED));
    say("sql-reset", plain, "log-error", tech);
  } finally {
    busy = false;
    setBusy(button, false);
  }
}
```
바꾼 뒤:
```js
    const [plain, tech] = failure(err, t(CLEAR_FAILED));
    say("sql-reset", plain, "log-error", tech);
  } finally {
    busy = false;
    busyLine = "";
    setBusy(button, false);
  }
}
```

sql.js — `onResetSettings`:

바꾸기 전:
```js
  busy = true;
  setBusy(button, true);
```
바꾼 뒤:
```js
  busy = true;
  busyLine = "sql-reset";
  setBusy(button, true);
```

sql.js — `onResetSettings`:

바꾸기 전:
```js
    busy = false;
    setBusy(button, false);
```
바꾼 뒤:
```js
    busy = false;
    busyLine = "";
    setBusy(button, false);
```


- [ ] **Step 6: 컨셉 첫 줄**

character.js — `STAGE_TEXT`:

바꾸기 전:
```js
                     api: "외부 서비스에 요청하는 중…" }; // loc-key
```
바꾼 뒤:
```js
                     api: "외부 서비스에 요청하는 중…" }; // loc-key
// [컨셉 만들기]를 누른 뒤 첫 단계 줄을 내기 전에 기다리는 시간 — 서버가 바로 거절하면(서버가 켜져 있음·만드는 중) 오지도 않을 "불러오는 중…"이
// 거절 줄 앞에 번쩍이지 않게(관리 패널 5c 후속, 계획 8). 그 사이 서버의 진행 프레임이 오면 그 줄이 먼저다
const FIRST_STAGE_DELAY_MS = 300;
```

character.js — `previousConcept`:

바꾸기 전:
```js
let previousConcept = null;  // 생성 결과로 덮기 직전의 컨셉 — [이전 글로 되돌리기] 한 번용(쓰면 null)
```
바꾼 뒤:
```js
let previousConcept = null;  // 생성 결과로 덮기 직전의 컨셉 — [이전 글로 되돌리기] 한 번용(쓰면 null)
let firstStageTimer = null;  // 첫 단계 줄을 낼 타이머(FIRST_STAGE_DELAY_MS) — 진행 프레임·응답이 먼저 오면 지운다
```

character.js — `init`:

바꾸기 전:
```js
    if (!generating || !p || !Object.prototype.hasOwnProperty.call(STAGE_TEXT, p.stage)) return;
```
바꾼 뒤:
```js
    if (!generating || !p || !Object.prototype.hasOwnProperty.call(STAGE_TEXT, p.stage)) return;
    clearTimeout(firstStageTimer);
    firstStageTimer = null;
```

character.js — `init`:

바꾸기 전:
```js
    // 내면 화면 낭독기가 두 번 읽는다. 같은 글은 say가 다시 쓰지 않는다
    say(t(STAGE_TEXT[apiMode ? "api" : "loading"]));
```
바꾼 뒤:
```js
    // 내면 화면 낭독기가 두 번 읽는다. 같은 글은 say가 다시 쓰지 않는다. 바로 거절될 수 있어 잠깐 기다렸다가 낸다(FIRST_STAGE_DELAY_MS)
    firstStageTimer = setTimeout(() => {
      firstStageTimer = null;
      say(t(STAGE_TEXT[apiMode ? "api" : "loading"]));
    }, FIRST_STAGE_DELAY_MS);
```

character.js — `init`:

바꾸기 전:
```js
    } finally {
      generating = false;
```
바꾼 뒤:
```js
    } finally {
      clearTimeout(firstStageTimer);
      firstStageTimer = null;
      generating = false;
```


- [ ] **Step 7: 창을 닫은 Enter의 반복**

panel_window.js — 머리 주석:

바꾸기 전:
```js
//   · 창 안 알림 줄(announce) — role="status" 줄에 한 줄. 같은 글이 또 오면 비웠다가 다음 프레임에 다시 써서 화면 낭독기가 다시 읽게 한다.
```
바꾼 뒤:
```js
//   · 창 안 알림 줄(announce) — role="status" 줄에 한 줄. 같은 글이 또 오면 비웠다가 다음 프레임에 다시 써서 화면 낭독기가 다시 읽게 한다.
//   · 누르고 있던 Enter(holdEnterRepeats) — 창이 닫히면 포커스가 연 버튼으로 돌아간다. 창을 닫은 Enter(파일 고르기의 파일 줄·창 버튼)를
//     누르고 있으면 그 반복이 연 버튼을 다시 눌러 창이 또 열렸다(계획 8 — scripts/ui/check_panel_behavior.py). 그 Enter를 떼거나 다른 키를 새로
//     누를 때까지 반복을 버린다 — focusBack이 건다.
```

panel_window.js — `focusBack`:

바꾸기 전:
```js
export function focusBack(at) {
```
바꾼 뒤:
```js
export function focusBack(at) {
  holdEnterRepeats();
```

panel_window.js — `holdEnterRepeats`:

바꾸기 전:
```js
  if (open && !open.contains(document.activeElement) && !focusOn(tabStops(open)[0])) focusOn(open);
```
바꾼 뒤:
```js
  if (open && !open.contains(document.activeElement) && !focusOn(tabStops(open)[0])) focusOn(open);
}

/** 창이 닫힌 뒤 누르고 있던 Enter의 반복(keydown repeat — 막지 않으면 따라오는 keypress가 포커스를 받은 버튼을 누른다)을 버린다. 그 Enter를
 *  떼거나(keyup) 다른 키를 새로 누르면(반복이 아닌 keydown — 누르고 있던 Enter는 이미 뗐다) 거둔다. 창을 마우스로 닫았으면 반복이 오지 않아
 *  첫 새 누름에 거둔다 — 새 누름은 막지 않는다. */
function holdEnterRepeats() {
  const off = () => {
    document.removeEventListener("keydown", onDown, true);
    document.removeEventListener("keyup", onUp, true);
  };
  const onDown = (e) => {
    if (e.key === "Enter" && e.repeat) {
      e.preventDefault();
      e.stopImmediatePropagation();
    } else if (!e.repeat) {
      off();
    }
  };
  const onUp = (e) => { if (e.key === "Enter") off(); };
  document.addEventListener("keydown", onDown, true);
  document.addEventListener("keyup", onUp, true);
```


- [ ] **Step 8: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_8_task9.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "고쳤습니다 — 저장하는 동안 더 고친 글은 아직 저장하지 않았습니다. 다시 [저장]을 누르세요",
    "ctx": "",
    "en": "Edited - what you changed while it was saving isn't saved yet. Press [Save] again"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 `web: +1 −0`(1700 → 1701개).

- [ ] **Step 9: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `224 passed`(웹 계약 206·문구 게이트 18)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `45 passed`

자체 점검: Node 문법 검사 — `tabs/monitoring.js`·`tabs/memory.js`·`tabs/sql.js`·`tabs/character.js`·`panel_window.js`.

- [ ] **Step 10: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js OpenMascotAI_Server/Ui/web/js/tabs/memory.js OpenMascotAI_Server/Ui/web/js/tabs/sql.js OpenMascotAI_Server/Ui/web/js/tabs/character.js OpenMascotAI_Server/Ui/web/js/panel_window.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "fix(web): 누른 바로 뒤의 틈 — 홈 [다시 시작]은 다시 시작 프레임(또는 5초)까지 바쁨, 기억 고치는 줄은 저장하는 동안 친 글을 남긴다, 데이터 탭은 같은 카드의 진행 줄을 덮지 않고 파일을 고르는 사이 막혔으면 까닭을 말한다, 컨셉 첫 줄은 0.3초 뒤, 창을 닫은 Enter의 반복이 연 버튼을 다시 누르지 않는다

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 10: 웹 — 작은 접근성·모양

- 그래픽카드 막대(`gpu_meter.js` — 홈 그래픽카드 메모리 줄·'기록·진단' GPU 카드 공용): 사용량을 잴 수 없는 카드(내장 그래픽 등)는 빈 막대가 "0% 사용"으로 읽혔다(5b 후속) → 막대를 숨긴다. 오른쪽 글이 이미 "… · 사용량을 알 수 없음"이라 말한다.
- 세그먼트 버튼(`.seg` — 대화 모델 탭 처리 방식, 다운로드 하위 탭, API 사용량 범위): 켜진(파란) 버튼의 포커스 테두리가 밝은 글자색이라 바탕과 대비가 2.3:1이었다(3a 후속) → 켜진 버튼은 그 글자색(#0d1220, 약 5.8:1). '기록·진단' API 사용량의 [오늘]/[이달](`#mon-usage-range`)도 다른 세그먼트처럼 이름 있는 묶음(`role="group"`·"사용량 기간")과 `aria-pressed`·`type="button"`.
- 기기 연결 탭 "지금은 이 컴퓨터만 접속할 수 있습니다 — 위에서 접속을 허용하고 [설정 적용]을 누르세요"는 다음 할 일인데 노란 경고 모양(`card-warn`)이었다(5b 최종 검토) → 보통 안내 줄.
- 연결 끊김 배너(`#conn-banner`, `role="status"`): 패널 안 창이 떠 있는 동안 바탕과 함께 `inert`로 잠겨 화면 낭독기가 창이 닫힌 뒤에야 끊김을 알렸다(5d 후속) → 잠그지 않는다(`panel_window.js` `NEVER_LOCKED` — 누를 것이 없는 알림 줄이라 창의 포커스 가두기와 겹치지 않는다). 세 창의 바탕 잠그기 주석도 맞춘다.
- 캐릭터 탭의 값이 든 접기(5c 후속): '더 알려 주기'(내 성별·생년월일)·'더 자세히 적기'(컨셉 재료)에 적어 둔 값이 닫힌 접기 안에 숨어 비어 있는 줄 알았다 → 설정을 받을 때 값이 든 접기를 펼친다(`openFoldWithValues` — 닫지는 않는다, 비어 있으면 닫힌 채).
- 홈 '처음 설정' ③ 캐릭터 정하기(5c 후속): [캐릭터로 가기]가 탭 맨 위로만 갔다 → 비어 있는 칸(캐릭터 이름이나 컨셉 — 준비 점검이 따로 알려 준다)으로 간다(`goTab(tab, key)` — `goto.js` `revealSetting`).

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/gpu_meter.js` (`createGpuMeter`)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (`.seg button.active:focus-visible`), `Ui/web/js/tabs/logs/usage.js` (`apiCardHtml`, `init`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/devices/remote.js` (`cardHtml`)
- Modify: `OpenMascotAI_Server/Ui/web/js/panel_window.js` (머리 주석, 새 `NEVER_LOCKED`, `lockBackground`), `Ui/web/js/dialog.js`·`modal.js`·`filepicker.js`·`index.html` (바탕 잠그기 주석)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/character.js` (`applyConfig`, 새 `openFoldWithValues`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/setup_card.js` (`init`, `computeSteps`, `paintStep`)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

옛 꼴을 고정하던 세 테스트(③ 바로 가기·기기 연결 카드·바탕 잠그기)를 고치고 새 계약(`test_small_accessibility_and_look_fixes`)을 더한다.

test_web_ui_static.py — `test_getting_started_card_and_start_check`:

바꾸기 전:
```python
                   't("선택", { ctx: "처음 설정 단계" })', "goLabel(s.go)", "goTab(go.dataset.go)", "sessionStorage",
```
바꾼 뒤:
```python
                   't("선택", { ctx: "처음 설정 단계" })', "goLabel(s.go)", 'goTab(go.dataset.go, go.dataset.key || "")', "sessionStorage",
```

test_web_ui_static.py — `test_devices_remote_card_addresses_and_access_code`:

바꾸기 전:
```python
                   'id="dev-vpn-hint" class="card-note" hidden', 'id="dev-address-off" class="card-note card-warn" hidden></div>',
```
바꾼 뒤:
```python
                   'id="dev-vpn-hint" class="card-note" hidden', 'id="dev-address-off" class="card-note" hidden></div>',
```

test_web_ui_static.py — `test_dialog_component_is_accessible_and_promise_based`:

바꾸기 전:
```python
    for needle in ("for (const el of Array.from(document.body.children)) {", 'if (keep.includes(el) || el.tagName === "SCRIPT") continue;',
```
바꾼 뒤:
```python
    for needle in ("for (const el of Array.from(document.body.children)) {",
                   'if (keep.includes(el) || el.tagName === "SCRIPT" || NEVER_LOCKED.includes(el.id)) continue;',
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_small_accessibility_and_look_fixes():
    """계획 8 — 작은 접근성·모양(관리 패널 3a·5b·5c·5d 후속): 사용량을 잴 수 없는 그래픽카드는 막대를 숨긴다(빈 막대는 "0% 사용"으로 읽혔다 —
    오른쪽 글이 모른다고 말한다). 켜진 세그먼트 버튼의 포커스 테두리는 어두운 글자색(파란 바탕과 2.3:1 → 약 5.8:1). API 사용량 [오늘]/[이달]도
    이름 있는 묶음·aria-pressed(다른 세그먼트 토글과 같다). 기기 연결 탭의 "지금은 이 컴퓨터만…"은 다음 할 일이라 노란 경고 모양이 아니다.
    연결 끊김 배너(role=status)는 패널 안 창이 떠 있어도 inert로 잠그지 않는다 — 창이 닫힌 뒤에야 끊김을 알렸다. 캐릭터 탭의 값이 든 접기는
    펼친다. 홈 '처음 설정' ③은 비어 있는 칸(이름이나 컨셉)으로 간다."""
    meter = _read("gpu_meter.js")
    assert "row.bar.hidden = value === null;" in meter and "if (value !== null) row.bar.value = value;" in meter
    assert "value === null ? 0 : value" not in meter
    css = _read_css("style.css")
    assert ".seg button.active:focus-visible { outline-color: #0d1220; }" in css
    usage = _read("tabs/logs/usage.js")
    for needle in ('<div class="seg" id="mon-usage-range" role="group" aria-label="${t("사용량 기간")}">',
                   '<button type="button" data-range="today" class="active" aria-pressed="true">',
                   '<button type="button" data-range="month" aria-pressed="false">',
                   'b.setAttribute("aria-pressed", String(b === btn));'):
        assert needle in usage, needle
    assert 'id="dev-address-off" class="card-note" hidden' in _read("tabs/devices/remote.js")
    pw = _read("panel_window.js")
    assert 'const NEVER_LOCKED = ["conn-banner"];' in pw
    with open(os.path.join(WEB, "..", "index.html"), encoding="utf-8") as f:
        html = f.read()
    assert '\n<div id="conn-banner"' in html, "배너는 body의 직접 자식(앱 밖, 들여쓰기 없음) — 잠그기는 body의 자식만 본다"
    ch = _read("tabs/character.js")
    fold = _fn_body(ch, "function openFoldWithValues(")
    assert 'some((el) => el.value !== "")) fold.open = true;' in fold and "fold.open = false" not in fold
    assert 'for (const id of ["ch-user-more", "ch-material-more"]) openFoldWithValues(id);' in _fn_body(ch, "export function applyConfig(")
    card = _read("tabs/monitoring/setup_card.js")
    assert 'key: ch.ok ? "" : ch.name === true ? "CHARACTER_CONCEPT" : "CHARACTER_NAME" },' in card
    paint = _fn_body(card, "function paintStep(")
    assert paint.index("if (stepSigs.get(s.id) === sig) return;") < paint.index('if (go) go.dataset.key = step.key || "";')
    assert 'step.text, step.key || ""]);' in paint
    assert 'if (go) goTab(go.dataset.go, go.dataset.key || "");' in card
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: FAIL — `4 failed, 221 passed` — `test_getting_started_card_and_start_check`·`test_devices_remote_card_addresses_and_access_code`·`test_dialog_component_is_accessible_and_promise_based`·새 `test_small_accessibility_and_look_fixes`.

- [ ] **Step 3: 그래픽카드 막대·세그먼트·기기 연결 줄**

gpu_meter.js — `createGpuMeter`:

바꾸기 전:
```js
      row.bar.value = value === null ? 0 : value;    // 사용량을 모르면 빈 막대
```
바꾼 뒤:
```js
      // 사용량을 잴 수 없는 카드는 막대를 숨긴다 — 빈 막대는 "0% 사용"으로 읽혔다(관리 패널 5b 후속, 계획 8). 오른쪽 글이 모른다고 말한다
      row.bar.hidden = value === null;
      if (value !== null) row.bar.value = value;
```


style.css — `.seg button:focus-visible` 아래 — 켜진 버튼:

바꾸기 전:
```css
.seg button:focus-visible { outline: 2px solid var(--text); outline-offset: -3px; }
```
바꾼 뒤:
```css
.seg button:focus-visible { outline: 2px solid var(--text); outline-offset: -3px; }
/* 켜진 쪽(accent 바탕)의 포커스 테두리는 그 글자색 — 밝은 글자색 테두리는 파란 바탕과 대비가 2.3:1이었다(약 5.8:1, 관리 패널 3a 후속) */
.seg button.active:focus-visible { outline-color: #0d1220; }
```


usage.js — `apiCardHtml`:

바꾸기 전:
```js
        <div class="seg" id="mon-usage-range">
          <button data-range="today" class="active">${t("오늘")}</button>
          <button data-range="month">${t("이달")}</button>
```
바꾼 뒤:
```js
        <div class="seg" id="mon-usage-range" role="group" aria-label="${t("사용량 기간")}">
          <button type="button" data-range="today" class="active" aria-pressed="true">${t("오늘")}</button>
          <button type="button" data-range="month" aria-pressed="false">${t("이달")}</button>
```

usage.js — `init`:

바꾸기 전:
```js
        b.classList.toggle("active", b === btn);
```
바꾼 뒤:
```js
        b.classList.toggle("active", b === btn);
        b.setAttribute("aria-pressed", String(b === btn));   // 색만으로 말하지 않게 — 다른 세그먼트 토글과 같다(관리 패널 3a 후속)
```


remote.js — `cardHtml`:

바꾸기 전:
```js
        <div id="dev-address-off" class="card-note card-warn" hidden></div>
```
바꾼 뒤:
```js
        <div id="dev-address-off" class="card-note" hidden></div>
```


- [ ] **Step 4: 연결 끊김 배너는 잠그지 않는다**

panel_window.js — 머리 주석:

바꾸기 전:
```js
//   · 바탕 잠그기(lockBackground·unlockBackground) — 창이 떠 있는 동안 body의 다른 자식(앱·배너·아래 창 틀)을 inert로: 누를 수도, Tab으로 갈
//     수도, 화면 낭독기가 읽을 수도 없다. 창 틀(keep)과 SCRIPT는 건드리지 않고, 이 모듈이 잠그지 않았는데 이미 inert인 것(남이 잠근 것)도
```
바꾼 뒤:
```js
//   · 바탕 잠그기(lockBackground·unlockBackground) — 창이 떠 있는 동안 body의 다른 자식(앱·아래 창 틀)을 inert로: 누를 수도, Tab으로 갈
//     수도, 화면 낭독기가 읽을 수도 없다. 창 틀(keep)·SCRIPT·연결 끊김 배너(NEVER_LOCKED — 누를 것이 없는 알림 줄)는 건드리지 않고, 이 모듈이
//     잠그지 않았는데 이미 inert인 것(남이 잠근 것)도
```

panel_window.js — `locks` 아래 — 새 `NEVER_LOCKED`:

바꾸기 전:
```js
const locks = new Map();         // 이 모듈이 잠근 요소 → 그 요소를 잠가 둔 창 수(겹쳐 뜬 창 — 마지막 창이 닫힐 때만 푼다)
```
바꾼 뒤:
```js
const locks = new Map();         // 이 모듈이 잠근 요소 → 그 요소를 잠가 둔 창 수(겹쳐 뜬 창 — 마지막 창이 닫힐 때만 푼다)
// 잠그지 않는 바탕 — 연결 끊김 배너(index.html #conn-banner, role="status")는 누를 것이 없는 알림 줄이라 창이 떠 있어도 화면 낭독기가 바로
// 읽게 둔다(예전에는 창이 닫힌 뒤에야 끊김을 알렸다 — 관리 패널 5d 후속, 계획 8)
const NEVER_LOCKED = ["conn-banner"];
```

panel_window.js — `lockBackground`:

바꾸기 전:
```js
    if (keep.includes(el) || el.tagName === "SCRIPT") continue;
```
바꾼 뒤:
```js
    if (keep.includes(el) || el.tagName === "SCRIPT" || NEVER_LOCKED.includes(el.id)) continue;
```


dialog.js — `show` — 바탕 잠그기 주석:

바꾸기 전:
```js
    // 바탕을 잠근다 — body의 다른 자식(앱·연결 끊김 배너·#modal-root)을 inert로. 남이 잠가 둔 것은 건드리지 않는다(panel_window.js —
```
바꾼 뒤:
```js
    // 바탕을 잠근다 — body의 다른 자식(앱·#modal-root — 연결 끊김 배너는 빼고)을 inert로. 남이 잠가 둔 것은 건드리지 않는다(panel_window.js —
```


modal.js — 머리 주석:

바꾸기 전:
```js
// role="dialog"·aria-modal·aria-labelledby(제목)를 달고, 열면 첫 버튼에 초점을 준다. 창이 떠 있는 동안 바탕(앱·배너)은 inert — 누를 수도, Tab으로
```
바꾼 뒤:
```js
// role="dialog"·aria-modal·aria-labelledby(제목)를 달고, 열면 첫 버튼에 초점을 준다. 창이 떠 있는 동안 바탕(앱)은 inert — 누를 수도, Tab으로
```

modal.js — `openModal` — 바탕 잠그기 주석:

바꾸기 전:
```js
  // 바탕을 잠근다(앱·배너 — 이 창 틀과 그 위에 뜨는 확인 창 틀 #dialog-root는 빼고). 그다음 포커스를 창 안 첫 버튼으로
```
바꾼 뒤:
```js
  // 바탕을 잠근다(앱 — 이 창 틀과 그 위에 뜨는 확인 창 틀 #dialog-root, 연결 끊김 배너는 빼고). 그다음 포커스를 창 안 첫 버튼으로
```


filepicker.js — 머리 주석:

바꾸기 전:
```js
// '폴더 고르기'). 열면 포커스는 곧바로 창 안(창 틀 — 목록을 받으면 첫 항목으로)이고, 창이 떠 있는 동안 바탕(앱·배너)은 inert, Tab·Shift+Tab은
```
바꾼 뒤:
```js
// '폴더 고르기'). 열면 포커스는 곧바로 창 안(창 틀 — 목록을 받으면 첫 항목으로)이고, 창이 떠 있는 동안 바탕(앱)은 inert, Tab·Shift+Tab은
```

filepicker.js — `openPicker` — 바탕 잠그기 주석:

바꾸기 전:
```js
    // 바탕을 잠그고(앱·배너 — 이 창 틀과 그 위에 뜨는 확인 창 틀 #dialog-root는 빼고) 포커스를 곧바로 창 안(창 틀)으로 — 목록을 받으면 첫 항목으로
```
바꾼 뒤:
```js
    // 바탕을 잠그고(앱 — 이 창 틀과 그 위에 뜨는 확인 창 틀 #dialog-root, 연결 끊김 배너는 빼고) 포커스를 곧바로 창 안(창 틀)으로 — 목록을 받으면 첫 항목으로
```


index.html — `#modal-root`·`#dialog-root` 위 주석:

바꾸기 전:
```html
     창이 떠 있는 동안 body의 다른 자식(앱·배너)은 inert — 위에 뜨는 #dialog-root는 빼고(panel_window.js) ── -->
<div id="modal-root"></div>
<!-- ── 확인·입력 창 루트: dialog.js가 창 하나를 그리고 닫으면 비운다(비면 CSS :empty로 숨김). 브라우저 기본 창(confirm·prompt·alert) 대신
     — 스펙 2026-10-13 control-panel-ui §5-1. 창이 떠 있는 동안 body의 다른 자식(앱·배너·#modal-root)은 inert ── -->
```
바꾼 뒤:
```html
     창이 떠 있는 동안 body의 다른 자식(앱)은 inert — 위에 뜨는 #dialog-root와 연결 끊김 배너는 빼고(panel_window.js) ── -->
<div id="modal-root"></div>
<!-- ── 확인·입력 창 루트: dialog.js가 창 하나를 그리고 닫으면 비운다(비면 CSS :empty로 숨김). 브라우저 기본 창(confirm·prompt·alert) 대신
     — 스펙 2026-10-13 control-panel-ui §5-1. 창이 떠 있는 동안 body의 다른 자식(앱·#modal-root)은 inert, 연결 끊김 배너는 빼고 ── -->
```


- [ ] **Step 5: 값이 든 접기·③의 빈 칸**

character.js — `applyConfig` — 값이 든 접기, 새 `openFoldWithValues`:

바꾸기 전:
```js
    for (const f of PROFILE_FIELDS) setVal(`cp-${f.key}`, profile[f.key] ?? "");
```
바꾼 뒤:
```js
    for (const f of PROFILE_FIELDS) setVal(`cp-${f.key}`, profile[f.key] ?? "");
  // 값이 든 접기는 펼친다 — 적어 둔 값(성별·생년월일·직업 등)이 닫힌 접기 안에 숨어 있으면 비어 있는 줄 안다(관리 패널 5c 후속, 계획 8).
  // 비어 있으면 닫힌 채(처음 쓰는 사람에게는 짧은 화면), 열린 접기를 닫지는 않는다
  for (const id of ["ch-user-more", "ch-material-more"]) openFoldWithValues(id);
}

/** 접기(details) 안 입력 칸에 값이 하나라도 있으면 펼친다 — 닫지는 않는다. */
function openFoldWithValues(id) {
  const fold = document.getElementById(id);
  if (fold && Array.from(fold.querySelectorAll("input, select, textarea")).some((el) => el.value !== "")) fold.open = true;
```


setup_card.js — `init` — 바로 가기:

바꾸기 전:
```js
    if (go) goTab(go.dataset.go);
```
바꾼 뒤:
```js
    if (go) goTab(go.dataset.go, go.dataset.key || "");   // ③은 비어 있는 칸으로(paintStep이 단 data-key)
```

setup_card.js — `computeSteps` 위 주석:

바꾸기 전:
```js
/** 점검 결과·상태 → 단계별 {done, text, name?(사용자 데이터 — 모델 이름)}. 문구는 번역된 쉬운 말(서버 사유는 tMsg). */
```
바꾼 뒤:
```js
/** 점검 결과·상태 → 단계별 {done, text, name?(사용자 데이터 — 모델 이름), key?(바로 가기가 갈 설정 칸 — ③의 빈 칸)}. 문구는 번역된 쉬운
 *  말(서버 사유는 tMsg). */
```

setup_card.js — `computeSteps` — ③의 빈 칸:

바꾸기 전:
```js
    character: { done: Boolean(ch.ok), text: characterText },
```
바꾼 뒤:
```js
    character: { done: Boolean(ch.ok), text: characterText,
                 key: ch.ok ? "" : ch.name === true ? "CHARACTER_CONCEPT" : "CHARACTER_NAME" },
```

setup_card.js — `paintStep` — 바로 가기 칸:

바꾸기 전:
```js
  const sig = JSON.stringify([step.done, current, state, step.name || "", step.text]);
  if (stepSigs.get(s.id) === sig) return;
  stepSigs.set(s.id, sig);
```
바꾼 뒤:
```js
  const sig = JSON.stringify([step.done, current, state, step.name || "", step.text, step.key || ""]);
  if (stepSigs.get(s.id) === sig) return;
  stepSigs.set(s.id, sig);
  // 바로 가기가 갈 칸 — ③은 비어 있는 칸(캐릭터 이름이나 컨셉, goto.js revealSetting)으로 간다(예전에는 탭 맨 위로만 — 관리 패널 5c 후속, 계획 8)
  const go = row.querySelector("button[data-go]");
  if (go) go.dataset.key = step.key || "";
```


- [ ] **Step 6: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_8_task10.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "사용량 기간",
    "ctx": "",
    "en": "Usage period"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 `web: +1 −0`(1701 → 1702개).

- [ ] **Step 7: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `225 passed`(웹 계약 207·문구 게이트 18)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `45 passed`

자체 점검: Node 문법 검사 — `gpu_meter.js`·`tabs/logs/usage.js`·`tabs/devices/remote.js`·`panel_window.js`·`dialog.js`·`modal.js`·`filepicker.js`·`tabs/character.js`·`tabs/monitoring/setup_card.js`.

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/gpu_meter.js OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/js/tabs/logs/usage.js OpenMascotAI_Server/Ui/web/js/tabs/devices/remote.js OpenMascotAI_Server/Ui/web/js/panel_window.js OpenMascotAI_Server/Ui/web/js/dialog.js OpenMascotAI_Server/Ui/web/js/modal.js OpenMascotAI_Server/Ui/web/js/filepicker.js OpenMascotAI_Server/Ui/web/index.html OpenMascotAI_Server/Ui/web/js/tabs/character.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring/setup_card.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "fix(web): 작은 접근성·모양 — 사용량을 모르는 그래픽카드는 막대를 숨기고, 켜진 세그먼트의 포커스 테두리 대비, API 사용량 [오늘]/[이달]은 이름 있는 묶음·aria-pressed, 다음 할 일 줄은 경고 모양이 아니게, 연결 끊김 배너는 창이 떠 있어도 잠그지 않는다, 값이 든 접기를 펼치고, 처음 설정 ③은 비어 있는 칸으로

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 11: 주석·스펙·테스트 위생 — 사실과 다른 주석, `internal` 단계, 손으로 관리하던 목록

동작은 바꾸지 않는다. 앞 단계 검토가 적어 둔 것 중 지금 코드와 다른 말을 하는 주석과, 손으로 두 벌 관리하던 테스트 목록을 고친다.

- 테스트(지키는 테스트 — 지금 코드에서 처음부터 통과한다): 진단 목록 두 벌(기본 화면 금지어 게이트 `_diagnoses`와 규칙 테스트의 `_table_rules`·`_launch_diagnoses`·`_every_diagnosis`)을 새 공용 `tests/diagnosis_rules.py`로 합치고(`tests/wavgen.py`처럼 `from diagnosis_rules import …`), 게이트가 `failure_diagnosis`가 낼 수 있는 진단 이름(규칙 표의 code와 공장 함수의 `code="…"`)을 모두 보는지 새 테스트로 지킨다(3a 후속 — 한쪽에만 더한 진단이 게이트를 비켜 갔다). 탭의 `log()`·`report()` 래퍼가 알림으로 분기하는지 보던 손 목록(`_LOG_WRAPPER_MODULES` — `devices.js`·`logs.js`·`profiles.js`를 빠뜨렸다)을 `Ui/web/js` 폴더 훑기로. 2단계가 남긴 바늘 둘(사이드바가 업데이트 배너도 지켜보는지·API 사용량 주기 조회가 하나인지). 사실과 다른 테스트 주석(루프 없는 버스는 상태 발행을 재생 버퍼에 쌓지 않고 버린다 — `event_bus.REPLAY_TYPES`). 진단 묶음에 기기 연결 탭의 어댑터 이름(VPN 이름 등)이 들어가지 않는지(3b 후속 — 복사는 웹 계약이 이미 본다).
- 주석: 옛 탭 이름으로 지금 자리를 말하는 주석 — `Core/llm/web_tools.py`('TTS/필터/RAG 탭'), `Core/manager/downloads.py`·`registry.py`('음성인식 탭'·'라이브러리 탭'·'LLM 탭'), `routes/llm_api.py`·`routes/vram.py`('웹 LLM 탭'), `Ui/web/js/gpu_util.js`·`tabs/ttsfilter/aux_gpu.js`('TTS/필터 탭'), `tabs/monitoring/diag_bundle.js`('모니터링 탭'), `tabs/memory.js`('DB 탭'), `main.js`·`tabs/ttsfilter.js`('LLM 탭'). `routes/vram.py`의 "지금 웹은 notes만 읽는다"(웹은 `tech`를 '▸ 자세히'에 넣는다), `tabs/logs.js` 머리 주석에 `detail.handled`(홈 탭이 실패하면 진단 두 버튼이 알린다), `index.html`의 "탭 구역 하나가 탭 하나"(목소리·듣기 탭은 두 모듈). "예전 ○○ 탭에서 옮겨 왔다" 같은 내력과 코드 이름(`tab-sql`·`mon-*` 등 — 정한 대로 바꾸지 않는다)은 그대로 둔다.
- 스펙 두 곳(`docs/superpowers/specs/2026-10-13-control-panel-ui-design.md`): §7 단계 표에 세 번째 단계 `internal`(프로그램이 스스로 기록하는 값 — `GPU_DEVICES`, 칸이 없다)이 있다는 한 줄, §9-1 "풍선 도움말은 사람이 검토한다" → 기본 화면 조각의 풍선은 정적 게이트가 본다(Task 8), §9-2 분류 누락 검사의 "(또는 `internal`)".

**Files:**
- Create: `OpenMascotAI_Server/tests/diagnosis_rules.py`
- Modify: `OpenMascotAI_Server/tests/runtime/test_failure_diagnosis.py` (import, 세 도우미 없앰), `tests/manager/test_basic_view_copy.py` (import, `_diagnoses`, 새 `test_the_gate_sees_every_diagnosis_the_server_can_make`), `tests/manager/test_web_ui_static.py` (`_LOG_WRAPPER_MODULES` 없앰, 래퍼 테스트, 버스 주석, 새 바늘 테스트), `tests/manager/test_diag_bundle.py` (새 어댑터 이름 테스트)
- Modify: `OpenMascotAI_Server/Core/llm/web_tools.py`, `Core/manager/downloads.py`, `Core/manager/registry.py`, `Core/manager/routes/llm_api.py`, `Core/manager/routes/vram.py` (주석)
- Modify: `OpenMascotAI_Server/Ui/web/index.html`, `Ui/web/js/gpu_util.js`, `main.js`, `tabs/logs.js`, `tabs/memory.js`, `tabs/monitoring/diag_bundle.js`, `tabs/ttsfilter.js`, `tabs/ttsfilter/aux_gpu.js` (주석)
- Modify: `docs/superpowers/specs/2026-10-13-control-panel-ui-design.md` (§7·§9-1·§9-2)

- [ ] **Step 1: 공용 진단 목록과 지키는 테스트**

```python
# ──────────────────────────────────────────────────────────────────────────────
# tests/diagnosis_rules.py
# 진단 목록 도우미(테스트 공용 — tests/wavgen.py처럼 `from diagnosis_rules import …`로 부른다). Core/runtime/failure_diagnosis.py가 낼 수
# 있는 진단을 한 곳에 모은다 — 규칙 표 전부(table_rules), 기동 진단 공장 함수의 변형별 진단(launch_diagnoses), 파이썬 패키지 누락·예외까지
# 더한 전부(every_diagnosis), 그리고 소스가 단 진단 이름 전부(produced_codes — 표의 이름 + 공장 함수의 code="…").
# 쓰는 곳: tests/runtime/test_failure_diagnosis.py(규칙·문구 규칙), tests/manager/test_basic_view_copy.py(기본 화면 금지어 게이트 — 게이트가
# 모든 진단 이름을 보는지도). 예전에는 두 파일이 같은 목록을 손으로 따로 적어, 한쪽에만 더한 진단이 게이트를 비켜 갔다(관리 패널 3a 후속, 계획 8).
# EN: Shared diagnosis lists for the tests — every rule-table entry, one launch diagnosis per variant, the package-missing and
#     Python-exception diagnoses, and every diagnosis code the module can produce (read from its source).
# ──────────────────────────────────────────────────────────────────────────────
import re
from pathlib import Path
from types import SimpleNamespace

import Core.runtime.failure_diagnosis as fd
from Core.runtime import process_utils
from Core.runtime.failure_diagnosis import diagnose


def table_rules() -> tuple:
    """규칙 표 전부 — llama.cpp 인자 거절·줄 규칙·종료 코드·폴백."""
    return (fd._LLAMA_ARG_RULE,) + fd._RULES + tuple(fd._EXIT_CODES.values()) + (fd._FALLBACK,)


def launch_diagnoses() -> list:
    """기동 진단 전부 — 이름을 아는·모르는 포트 점유와 합친 모델의 세 상태까지 변형별로 하나씩. 프로그램 이름(foo.exe)은 표본 값이다."""
    holders = [SimpleNamespace(name="foo.exe", pid=4321)]
    unnamed = [SimpleNamespace(name=process_utils.UNKNOWN_PROCESS_NAME, pid=77)]
    return [fd.port_held(3545, holders), fd.port_held(3545, unnamed), fd.port_stuck(3545), fd.port_stuck(None),
            fd.engine_unavailable("x"), fd.asr_engine_unavailable("y"), fd.model_files_invalid("z"),
            fd.asr_model_missing("C:/m.gguf"), fd.spawn_failed("LLM", "OSError: boom"),
            *(fd.merged_model_needed(s, "a.lora.gguf", "m.gguf") for s in ("missing", "stale", "broken"))]


def every_diagnosis() -> list:
    """규칙 표·기동 진단에 파이썬 패키지 누락(서버·목소리 엔진)·파이썬 예외까지 — 문구 규칙·금지어 검사용."""
    built = [diagnose("Main", 1, ["ModuleNotFoundError: No module named 'x'"]),
             diagnose("TTS", 1, ["ModuleNotFoundError: No module named 'x'"]),
             diagnose("Main", 1, ["Traceback (most recent call last):", "RuntimeError: boom"])]
    return [*table_rules(), *launch_diagnoses(), *built]


def produced_codes() -> set:
    """failure_diagnosis가 낼 수 있는 진단 이름 전부 — 규칙 표의 code와 공장 함수가 단 code="…"(소스에서 읽는다)."""
    src = Path(fd.__file__).read_text(encoding="utf-8")
    return {r.code for r in table_rules()} | set(re.findall(r'\bcode="(\w+)"', src))
```


test_failure_diagnosis.py — import 줄:

바꾸기 전:
```python
from Core.runtime.failure_diagnosis import Diagnosis, classify_line, diagnose
```
바꾼 뒤:
```python
from Core.runtime.failure_diagnosis import Diagnosis, classify_line, diagnose
# 진단 목록은 공용 도우미(tests/diagnosis_rules.py — 금지어 게이트 tests/manager/test_basic_view_copy.py와 같은 목록, 계획 8). 아래 테스트는
# 예전 이름 그대로 부른다
from diagnosis_rules import every_diagnosis as _every_diagnosis, launch_diagnoses as _launch_diagnoses, table_rules as _table_rules
```

test_failure_diagnosis.py — `_table_rules` 없앰:

바꾸기 전:
```python
    assert d.to_payload()["detail_i18n"] is None and d.to_payload()["action"] is None


def _table_rules():
    return (fd._LLAMA_ARG_RULE,) + fd._RULES + tuple(fd._EXIT_CODES.values()) + (fd._FALLBACK,)


def test_rule_codes_are_unique_and_actions_point_at_known_places():
```
바꾼 뒤:
```python
    assert d.to_payload()["detail_i18n"] is None and d.to_payload()["action"] is None


def test_rule_codes_are_unique_and_actions_point_at_known_places():
```

test_failure_diagnosis.py — `_launch_diagnoses` 없앰:

바꾸기 전:
```python
# ── 기동 진단(감독자가 직접 만든다) ──────────────────────────────────────

def _launch_diagnoses():
    """기동 진단 전부 — 이름을 아는·모르는 포트 점유와 합친 모델의 세 상태까지 변형별로 하나씩."""
    from types import SimpleNamespace
    holders = [SimpleNamespace(name="foo.exe", pid=4321)]
    unnamed = [SimpleNamespace(name=process_utils.UNKNOWN_PROCESS_NAME, pid=77)]
    return [fd.port_held(3545, holders), fd.port_held(3545, unnamed), fd.port_stuck(3545), fd.port_stuck(None),
            fd.engine_unavailable("x"), fd.asr_engine_unavailable("y"), fd.model_files_invalid("z"),
            fd.asr_model_missing("C:/m.gguf"), fd.spawn_failed("LLM", "OSError: boom"),
            *(fd.merged_model_needed(s, "a.lora.gguf", "m.gguf") for s in ("missing", "stale", "broken"))]


def test_launch_diagnoses_have_codes_and_known_actions():
```
바꾼 뒤:
```python
# ── 기동 진단(감독자가 직접 만든다) ──────────────────────────────────────

def test_launch_diagnoses_have_codes_and_known_actions():
```

test_failure_diagnosis.py — `_every_diagnosis` 없앰:

바꾸기 전:
```python
        assert d.advice.endswith("계속되면 관리 패널을 관리자 권한으로 실행해 보세요")


def _every_diagnosis():
    """규칙 표·기동 진단에 파이썬 패키지 누락(서버·목소리 엔진)·파이썬 예외까지 — 문구 규칙 검사용."""
    built = [diagnose("Main", 1, ["ModuleNotFoundError: No module named 'x'"]),
             diagnose("TTS", 1, ["ModuleNotFoundError: No module named 'x'"]),
             diagnose("Main", 1, ["Traceback (most recent call last):", "RuntimeError: boom"])]
    return [*_table_rules(), *_launch_diagnoses(), *built]
```
바꾼 뒤:
```python
        assert d.advice.endswith("계속되면 관리 패널을 관리자 권한으로 실행해 보세요")
```


test_basic_view_copy.py — import 줄:

바꾸기 전:
```python
from types import SimpleNamespace

from Core.runtime import failure_diagnosis as fd
from Core.runtime.ui_text import UiText
```
바꾼 뒤:
```python

from Core.runtime.ui_text import UiText
from diagnosis_rules import every_diagnosis, produced_codes
```

test_basic_view_copy.py — `_diagnoses`:

바꾸기 전:
```python
    """기본 화면(홈 '문제' 카드)에 나올 수 있는 진단 전부 — (어디, Diagnosis 또는 규칙)."""
    rules = (fd._LLAMA_ARG_RULE,) + fd._RULES + tuple(fd._EXIT_CODES.values()) + (fd._FALLBACK,)
    out = [(f"diagnosis/{r.code}", r) for r in rules]
    out += [
        ("diagnosis/server_package_missing", fd.diagnose("Main", 1, ["ModuleNotFoundError: No module named 'x'"])),
        ("diagnosis/voice_package_missing", fd.diagnose("TTS", 1, ["ModuleNotFoundError: No module named 'x'"])),
        ("diagnosis/python_exception", fd.diagnose("Main", 1, ["Traceback (most recent call last):",
                                                                "RuntimeError: boom"])),
    ]
    holders = [SimpleNamespace(name="foo.exe", pid=4321)]        # 표본 값 — 프로그램 이름은 사용자 데이터라 검사 밖
    out += [
        ("launch/port_held", fd.port_held(3545, holders)),
        ("launch/port_stuck", fd.port_stuck(3545)),
        ("launch/engine_unavailable", fd.engine_unavailable("x")),
        ("launch/asr_engine_unavailable", fd.asr_engine_unavailable("x")),
        ("launch/model_files_invalid", fd.model_files_invalid("x")),
        ("launch/asr_model_missing", fd.asr_model_missing("x")),
        ("launch/merged_model_needed/missing", fd.merged_model_needed("missing", "x", "y")),
        ("launch/merged_model_needed/stale", fd.merged_model_needed("stale", "x", "y")),
        ("launch/merged_model_needed/broken", fd.merged_model_needed("broken", "x", "y")),
        ("launch/spawn_failed", fd.spawn_failed("LLM", "x")),
    ]
    return out
```
바꾼 뒤:
```python
    """기본 화면(홈 '문제' 카드)에 나올 수 있는 진단 전부 — (어디, Diagnosis 또는 규칙). 목록은 공용 tests/diagnosis_rules.py(규칙 테스트와
    같은 목록 — 계획 8). 프로그램 이름(foo.exe)은 표본 값 — 사용자 데이터라 검사 밖."""
    return [(f"diagnosis/{d.code}#{i}", d) for i, d in enumerate(every_diagnosis())]
```

test_basic_view_copy.py — 새 `test_the_gate_sees_every_diagnosis_the_server_can_make`:

바꾸기 전:
```python
        problems += _check(f"{where}/advice", d.advice)
    assert not problems, "\n".join(problems)


# ── 파일 단위(스펙 §6-2) — 화면 문구(ui_str·ui_fields·ui_text 리터럴)를 번역 추출기와 같은 규칙으로 모은다 ──────────
```
바꾼 뒤:
```python
        problems += _check(f"{where}/advice", d.advice)
    assert not problems, "\n".join(problems)


def test_the_gate_sees_every_diagnosis_the_server_can_make():
    """failure_diagnosis가 낼 수 있는 진단 이름(규칙 표의 code·공장 함수의 code="…")은 모두 위 게이트가 본다 — 새 규칙·공장 함수를 더하면
    tests/diagnosis_rules.py에도 더해야 한다(예전에는 두 테스트가 목록을 손으로 따로 적어 한쪽에만 더한 진단이 게이트를 비켜 갔다 — 계획 8)."""
    seen = {d.code for _, d in _diagnoses()}
    assert produced_codes() - seen == set()
    assert len(produced_codes()) >= 30, "진단 이름을 거의 못 읽음 — 정규식·규칙 표 확인"


# ── 파일 단위(스펙 §6-2) — 화면 문구(ui_str·ui_fields·ui_text 리터럴)를 번역 추출기와 같은 규칙으로 모은다 ──────────
```


test_web_ui_static.py — `_LOG_WRAPPER_MODULES` 없앰:

바꾸기 전:
```python
# W1 교훈: 코드 조각을 통째로 고정하지 않고 계약이 되는 토큰(id·API 경로·함수 이름·문구)만 본다.
_LOG_WRAPPER_MODULES = ("tabs/llm.js", "tabs/llm/gpu.js", "tabs/llm/model_select.js", "tabs/llm/api_view.js",
                        "tabs/library.js")   # 기억 탭(5c)·데이터 탭·업데이트 탭(5d)은 카드 안 결과 줄
```
바꾼 뒤:
```python
# W1 교훈: 코드 조각을 통째로 고정하지 않고 계약이 되는 토큰(id·API 경로·함수 이름·문구)만 본다.
```

test_web_ui_static.py — `test_tab_log_wrappers_notify_but_server_log_stream_does_not`:

바꾸기 전:
```python
    """U1: 각 탭의 log() 래퍼가 알림으로 분기한다. 서버 WS 로그 핸들러(logs.js appendLog — 2단계)는 알림을 띄우지 않는다."""
    for rel in _LOG_WRAPPER_MODULES:
        body = _fn_body(_read(rel), "function log(")
        assert "notify(message, css)" in body, f"{rel}: log() 래퍼가 알림으로 분기하지 않는다"
```
바꾼 뒤:
```python
    """U1: 각 탭의 log()·report() 래퍼가 알림으로 분기한다 — Ui/web/js 전부를 훑는다(예전 손 목록은 devices.js·logs.js의 report와
    profiles.js의 log를 빠뜨렸다 — 계획 8). 알림 없이 서버 기록에만 남기는 래퍼는 다른 이름이다(monitoring.js logOnly·preview.js logLine).
    기억·데이터·업데이트 탭은 카드 안 결과 줄이라 래퍼가 없다. 서버 WS 로그 핸들러(logs.js appendLog — 2단계)는 알림을 띄우지 않는다."""
    found = []
    for root, _dirs, names in os.walk(WEB):
        for n in names:
            if not n.endswith(".js"):
                continue
            rel = os.path.relpath(os.path.join(root, n), WEB).replace(os.sep, "/")
            src = _read(rel)
            for head in ("function log(", "function report("):
                if f"\n{head}" in src:
                    found.append(f"{rel} {head}")
                    assert "notify(message, css)" in _fn_body(src, f"\n{head}"), f"{rel}: {head} 래퍼가 알림으로 분기하지 않는다"
    assert len(found) >= 10, found
```

test_web_ui_static.py — `_real_diagnosis_lines` — 버스 주석:

바꾸기 전:
```python
        sup = Supervisor(EventBus(), workdir=".")      # 루프 없는 버스 — 상태 발행은 재생 버퍼에만 쌓인다
```
바꾼 뒤:
```python
        sup = Supervisor(EventBus(), workdir=".")      # 루프 없는 버스 — 로그는 재생 버퍼에 남고 상태 발행은 버려진다(event_bus.REPLAY_TYPES)
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_contract_needles_left_from_phase_2():
    """관리 패널 2단계 마무리에서 남긴 바늘 둘(계획 8): 사이드바는 업데이트 배너가 나타나거나 커져도 지금 탭 버튼을 보이게 둔다(main.js —
    ResizeObserver가 탭 목록과 배너를 함께 본다), '기록·진단' 탭의 API 사용량 주기 조회는 하나다(타이머가 늘어 같은 요청이 겹치지 않게)."""
    main = _read("main.js")
    assert "observer.observe(list);" in main and "if (banner) observer.observe(banner);" in main
    assert _read("tabs/logs/usage.js").count("setInterval(") == 1
```


test_diag_bundle.py 끝에 덧붙인다:

```python


def test_bundle_never_names_network_adapters(seeded, monkeypatch):
    """기기 연결 탭의 주소 목록(GET /api/config의 LAN_ADDRESSES — 주소마다 어댑터 이름)은 묶음에 넣지 않는다 — 어댑터 이름(VPN 이름 등)은
    사용자 환경을 드러낸다(관리 패널 3b 후속, 계획 8 — 진단 정보 복사는 tests/manager/test_web_ui_static.py가 본다)."""
    from Core.runtime import lan_addresses
    monkeypatch.setattr(lan_addresses, "private_ipv4_addresses",
                        lambda: [{"address": "10.77.0.5", "interface": "WireGuard-SecretTunnel", "primary": True}])
    with seeded as c:
        listed = c.get("/api/config").json()["config"]["LAN_ADDRESSES"]
        text = _all_text(_zip_files(c.get("/api/diagnostics/bundle")))
    assert listed and listed[0]["interface"] == "WireGuard-SecretTunnel"       # 화면은 받는다(표본이 실제로 쓰였다)
    assert "WireGuard-SecretTunnel" not in text and "10.77.0.5" not in text
```


- [ ] **Step 2: 지키는 테스트가 통과하고, 일부러 깨면 잡는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py tests/manager/test_diag_bundle.py tests/runtime/test_failure_diagnosis.py -q -p no:cacheprovider`
Expected: PASS — `360 passed`(웹 계약 208·문구 게이트 19 — 새 테스트 셋은 지금 코드가 맞아 처음부터 통과한다)

일부러 깨 보기(커밋하지 않는다): `tests/diagnosis_rules.py`의 `launch_diagnoses` 목록에서 `fd.spawn_failed("LLM", "OSError: boom"),`를 잠깐 지우고 `$PY -m pytest tests/manager/test_basic_view_copy.py -q -p no:cacheprovider -k test_the_gate_sees_every_diagnosis`(서버 폴더) → `1 failed`(`{'spawn_failed'}`)가 나오면 그 줄을 되돌리고 같은 명령이 `1 passed`인지 본다.

- [ ] **Step 3: 서버 주석**

web_tools.py — 웹 도구 스위치 주석:

바꾸기 전:
```python
# 관리 UI TTS/필터/RAG 탭의 "웹 검색 사용" 토글이 바꾸고, 저장 시 메인 서버가 재시작되며 반영된다.
```
바꾼 뒤:
```python
# 관리 패널 대화 모델 탭 '대화 기능' 카드의 "웹 검색 사용"(tabs/llm/web_search.js)이 바꾸고, [설정 적용] 때 메인 서버가 다시 시작되며 반영된다.
```


downloads.py — `__init__` — 음성 인식 1.7B 주석:

바꾸기 전:
```python
        # 선택 다운로드(필수 아님): 음성인식 1.7B — 음성인식 탭 버튼이 호출.
```
바꾼 뒤:
```python
        # 선택 다운로드(필수 아님): 음성 인식 1.7B — 목소리·듣기 탭 고급 '음성 인식 세부' 카드의 [정확한 모델 받기]가 호출.
```

downloads.py — `__init__` — 캐릭터 LoRA 주석:

바꾸기 전:
```python
        # 선택 다운로드: 캐릭터 LoRA 10종 — 라이브러리 탭 "LoRA" 하위 탭이 단건 기동.
        # 저장 위치가 모델 폴더(LLM/<사이즈 키>)라 LLM 탭 LoRA 드롭다운에 바로 나타난다.
```
바꾼 뒤:
```python
        # 선택 다운로드: 캐릭터 LoRA 10종 — 다운로드 탭 "캐릭터 말투(LoRA)" 하위 탭이 단건 기동.
        # 저장 위치가 모델 폴더(LLM/<사이즈 키>)라 대화 모델 탭의 캐릭터 말투(LoRA) 드롭다운에 바로 나타난다.
```

downloads.py — `llama_installed_builds` 독스트링:

바꾸기 전:
```python
        """{"vulkan": 빌드|None, "cuda": 빌드|None, "cuda_version": "13.3"|""} — 라이브러리 탭·상태 표시용.
```
바꾼 뒤:
```python
        """{"vulkan": 빌드|None, "cuda": 빌드|None, "cuda_version": "13.3"|""} — 다운로드 탭·상태 표시용.
```

downloads.py — `cuda_item_payload` 독스트링:

바꾸기 전:
```python
        """라이브러리 탭 CUDA 행이 쓸 {"enabled", "reason", "version"} — 기동 시 확정한 항목 그대로.
```
바꾼 뒤:
```python
        """다운로드 탭 CUDA 줄('대화 엔진 (NVIDIA 전용, 선택)')이 쓸 {"enabled", "reason", "version"} — 기동 시 확정한 항목 그대로.
```


registry.py — 필수 파일 레지스트리 주석:

바꾸기 전:
```python
# 필수 파일 레지스트리 (라이브러리 탭 "필수 파일")
```
바꾼 뒤:
```python
# 필수 파일 레지스트리 (다운로드 탭 "필수 파일")
```

registry.py — `build_asr_optional_item` 독스트링:

바꾸기 전:
```python
    """음성인식 1.7B — 필수 아님(음성인식 탭에서 선택 다운로드)."""
```
바꾼 뒤:
```python
    """음성 인식 1.7B — 필수 아님(목소리·듣기 탭 고급 '음성 인식 세부'의 [정확한 모델 받기]로 따로 받는다)."""
```

registry.py — LoRA 등록부 주석:

바꾸기 전:
```python
# LoRA 등록부 (라이브러리 탭 "LoRA" 하위 탭) — 스펙 2026-09-02 llm-model-dropdown §5
# 캐릭터당 HF 리포 1개, 그 안에 Gemma4 사이즈별 파일 1개. 저장 위치는 해당 모델 폴더
# (Models/LLM/<사이즈 키>/)라 LLM 탭의 LoRA 드롭다운(폴더 안 *lora*.gguf)에 바로 뜬다.
```
바꾼 뒤:
```python
# LoRA 등록부 (다운로드 탭 "캐릭터 말투(LoRA)" 하위 탭) — 스펙 2026-09-02 llm-model-dropdown §5
# 캐릭터당 HF 리포 1개, 그 안에 Gemma4 사이즈별 파일 1개. 저장 위치는 해당 모델 폴더
# (Models/LLM/<사이즈 키>/)라 대화 모델 탭의 캐릭터 말투(LoRA) 드롭다운(폴더 안 *lora*.gguf)에 바로 뜬다.
```


llm_api.py — 머리 주석:

바꾸기 전:
```python
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 호출자는 웹 LLM 탭 API 모드 카드(tabs/llm/api_view.js).
# 키 저장소는 Core/runtime/secrets.py, 프리셋 표는 Core/llm/providers/presets.py.
# EN: /api/llm/presets, DELETE /api/llm/api-key (Apply saves keys through PUT /api/config), POST /api/llm/test — API-mode helpers for the web
#     LLM tab. Keys go through secrets.py and never appear in responses (masked hint only). The connection test uses the key typed
```
바꾼 뒤:
```python
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 호출자는 웹 대화 모델 탭의 외부 서비스 화면(tabs/llm/api_view.js).
# 키 저장소는 Core/runtime/secrets.py, 프리셋 표는 Core/llm/providers/presets.py.
# EN: /api/llm/presets, DELETE /api/llm/api-key (Apply saves keys through PUT /api/config), POST /api/llm/test — API-mode helpers for the web
#     chat model tab. Keys go through secrets.py and never appear in responses (masked hint only). The connection test uses the key typed
```


vram.py — 머리 주석:

바꾸기 전:
```python
# tech(+tech_i18n — '▸ 자세히' 자리, 지금 웹은 notes만 읽는다)로 따로 싣는다(스펙 2026-10-13 control-panel-ui §6-2).
```
바꾼 뒤:
```python
# tech(+tech_i18n — 웹 tabs/llm/estimate.js가 실패 한 줄 아래 '▸ 자세히'에 넣는다)로 따로 싣는다(스펙 2026-10-13 control-panel-ui §6-2).
```

vram.py — 머리 주석:

바꾸기 전:
```python
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 호출자는 웹 LLM 탭의 예상 VRAM 표시(tabs/llm.js·tabs/llm/gpu.js, 폼 변경마다).
```
바꾼 뒤:
```python
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 호출자는 웹 대화 모델 탭의 그래픽카드 메모리 예상(tabs/llm/estimate.js·
# tabs/llm.js, 폼 변경마다).
```


- [ ] **Step 4: 웹 주석**

index.html — 탭 구역 주석:

바꾸기 전:
```html
  <!-- ── 탭 구역: #tab-<이름> 하나가 탭 하나. 내용은 같은 이름의 js/tabs/<이름>.js가 그린다(About만 정적) ── -->
```
바꾼 뒤:
```html
  <!-- ── 탭 구역: #tab-<이름> 하나가 탭 하나. 내용은 같은 이름의 js/tabs/<이름>.js가 그린다(About만 정적, 목소리·듣기 탭은 두 모듈 — 아래) ── -->
```


gpu_util.js — 머리 주석:

바꾸기 전:
```js
// GPU 사용량 표기 공통 규칙 — LLM 탭 · TTS/필터 탭 · 기록·진단 탭이 같은 문구를 쓴다.
```
바꾼 뒤:
```js
// GPU 사용량 표기 공통 규칙 — 대화 모델 탭 · 목소리·듣기 탭 · 기록·진단 탭이 같은 문구를 쓴다.
```


main.js — `formProviderMode` 위 주석:

바꾸기 전:
```js
/** 폼(LLM 탭 화면)이 고른 프로바이더 모드 — LLM 탭이 부팅에 실패했으면 그 폼을 읽지 않고 저장된 모드로 대신한다. */
```
바꾼 뒤:
```js
/** 폼(대화 모델 탭 화면)이 고른 프로바이더 모드 — 대화 모델 탭이 부팅에 실패했으면 그 폼을 읽지 않고 저장된 모드로 대신한다. */
```

main.js — `boot` — 예상 VRAM 주석:

바꾸기 전:
```js
  // 예상 VRAM(스펙 2026-09-10 4차 §3-4) — 다른 탭(TTS·ASR)의 값도 계산에 들어가므로 전체 폼 수집 함수를
  // LLM 탭에 주입한다(탭 모듈은 main.js를 import하지 않는다). 주입 즉시 첫 조회가 잡힌다. LLM 탭이 실패했으면 넣지 않는다.
```
바꾼 뒤:
```js
  // 예상 VRAM(스펙 2026-09-10 4차 §3-4) — 다른 탭(목소리·듣기)의 값도 계산에 들어가므로 전체 폼 수집 함수를
  // 대화 모델 탭에 주입한다(탭 모듈은 main.js를 import하지 않는다). 주입 즉시 첫 조회가 잡힌다. 대화 모델 탭이 실패했으면 넣지 않는다.
```


logs.js — 머리 주석:

바꾸기 전:
```js
//     이 모듈을 import하므로, 반대로 부르지 않고 window 이벤트(oma:diag-copy·oma:diag-bundle, detail.button = 누른 버튼)로 넘긴다.
```
바꾼 뒤:
```js
//     이 모듈을 import하므로, 반대로 부르지 않고 window 이벤트(oma:diag-copy·oma:diag-bundle, detail.button = 누른 버튼)로 넘긴다.
//     받은 쪽(tabs/monitoring.js)은 detail.handled를 참으로 단다 — 홈 탭이 부팅에 실패해 받을 리스너가 없으면 그 표시가 없어 이 탭이 까닭을 알린다.
```


memory.js — 머리 주석:

바꾸기 전:
```js
//   · DB 탭이 대화 로그를 초기화하면(window 이벤트 oma:db-changed) 목록을 다시 읽는다 — 옛 행이 남지 않게(보고서 N2). 탭을 열 때도 다시 읽는다
```
바꾼 뒤:
```js
//   · 데이터 탭이 대화 기록을 모두 지우면(window 이벤트 oma:db-changed) 목록을 다시 읽는다 — 옛 행이 남지 않게(보고서 N2). 탭을 열 때도 다시 읽는다
```

memory.js — `init` — 다시 읽기 주석:

바꾸기 전:
```js
  // DB 탭이 대화 로그를 초기화하면 추출된 기억도 지워진다 — 옛 목록을 보이지 않게 다시 읽는다(보고서 N2). 캐릭터 앱과 나눈 대화로 목록이
```
바꾼 뒤:
```js
  // 데이터 탭이 대화 기록을 모두 지우면 뽑아 둔 기억도 지워진다 — 옛 목록을 보이지 않게 다시 읽는다(보고서 N2). 캐릭터 앱과 나눈 대화로 목록이
```


diag_bundle.js — 머리 주석:

바꾸기 전:
```js
// 모니터링 탭 [진단 묶음 저장](보고서 F12) — 설명서 server/monitoring.md "진단 묶음 저장" 절의 화면.
```
바꾼 뒤:
```js
// 홈 '문제' 카드와 '기록·진단' 탭의 [진단 묶음 저장](보고서 F12) — 설명서 server/monitoring.md "진단 묶음 저장" 절의 화면.
```


ttsfilter.js — `init` — API 모드 안내 주석:

바꾸기 전:
```js
  // API 모드 안내(스펙 2026-09-10 §7-3) — LLM 탭 화면이 보여주는 모드(폼 모드)를 따른다. 전환 저장이
```
바꾼 뒤:
```js
  // API 모드 안내(스펙 2026-09-10 §7-3) — 대화 모델 탭 화면이 보여주는 모드(폼 모드)를 따른다. 전환 저장이
```


aux_gpu.js — 머리 주석:

바꾸기 전:
```js
// TTS/필터 탭 — 보조 GPU 슬롯(TTS/필터 두 그룹) 렌더·틱 갱신·설정 수집/복원 (tabs/ttsfilter.js에서 분리).
```
바꾼 뒤:
```js
// 목소리·듣기 탭 — 보조 GPU 슬롯(목소리·감정 분석 두 그룹, 고급 카드) 렌더·틱 갱신·설정 수집/복원 (tabs/ttsfilter.js에서 분리).
```


- [ ] **Step 5: 스펙 두 곳**

2026-10-13-control-panel-ui-design.md — §7 — 세 번째 단계 `internal`:

바꾸기 전:
```markdown
  카드·칸은 `data-level="advanced"`로 표시한다. 설정 키가 아닌 카드(로그·DB 브라우저·진단 등)도 같은 표시를 쓴다.
```
바꾼 뒤:
```markdown
  카드·칸은 `data-level="advanced"`로 표시한다. 설정 키가 아닌 카드(로그·DB 브라우저·진단 등)도 같은 표시를 쓴다.
  표에는 기본·고급 말고 세 번째 단계 `internal`(프로그램이 스스로 기록하는 값 — 예: `GPU_DEVICES`, 화면에 칸이 없다)도 있다(`Ui/web/js/levels.js`).
```

2026-10-13-control-panel-ui-design.md — §9-1 풍선 도움말·§9-2 분류 누락:

바꾸기 전:
```markdown
  설명·이름, 그래픽카드 이름). 풍선 도움말은 사람이 검토한다.
- 새로 허용 문구가 꼭 필요하면 근거와 함께 `scripts/ui/terms.json`의 `allow`에 더한다.

### 9-2. 정적 검사(pytest — `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 계열)
- 분류 누락: `SETTING_APPLY` 키 전부가 기본/고급 표에 있다.
```
바꾼 뒤:
```markdown
  설명·이름, 그래픽카드 이름). 풍선 도움말은 수집기가 모으지 않는다 — 기본 화면 조각의 풍선은 정적 게이트(`test_basic_view_copy.py`)가
  본다(관리 패널 마무리, 계획 8).
- 새로 허용 문구가 꼭 필요하면 근거와 함께 `scripts/ui/terms.json`의 `allow`에 더한다.

### 9-2. 정적 검사(pytest — `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 계열)
- 분류 누락: `SETTING_APPLY` 키 전부가 기본/고급(또는 `internal`) 표에 있다.
```


- [ ] **Step 6: 테스트가 통과하는지 확인(주석만 바뀌었으니 같은 수)**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py tests/manager/test_diag_bundle.py tests/runtime/test_failure_diagnosis.py tests/manager/test_registry.py tests/manager/test_downloads.py -q -p no:cacheprovider`
Expected: PASS — `429 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `45 passed`(번역 표는 그대로 — `sync`를 돌려도 `web: +0 −0`)

자체 점검: Node 문법 검사 — `gpu_util.js`·`main.js`·`tabs/logs.js`·`tabs/memory.js`·`tabs/monitoring/diag_bundle.js`·`tabs/ttsfilter.js`·`tabs/ttsfilter/aux_gpu.js`.

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Server/tests/diagnosis_rules.py OpenMascotAI_Server/tests/runtime/test_failure_diagnosis.py OpenMascotAI_Server/tests/manager/test_basic_view_copy.py OpenMascotAI_Server/tests/manager/test_web_ui_static.py OpenMascotAI_Server/tests/manager/test_diag_bundle.py OpenMascotAI_Server/Core/llm/web_tools.py OpenMascotAI_Server/Core/manager/downloads.py OpenMascotAI_Server/Core/manager/registry.py OpenMascotAI_Server/Core/manager/routes/llm_api.py OpenMascotAI_Server/Core/manager/routes/vram.py OpenMascotAI_Server/Ui/web/index.html OpenMascotAI_Server/Ui/web/js/gpu_util.js OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/js/tabs/logs.js OpenMascotAI_Server/Ui/web/js/tabs/memory.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring/diag_bundle.js OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter.js OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/aux_gpu.js docs/superpowers/specs/2026-10-13-control-panel-ui-design.md
git commit -m "test,docs: 위생 — 진단 목록을 공용 tests/diagnosis_rules.py로 합치고 게이트가 모든 진단 이름을 보는지 지킨다, 래퍼 목록은 폴더 훑기, 2단계 바늘 둘·버스 주석·진단 묶음의 어댑터 이름, 옛 탭 이름으로 지금 자리를 말하던 주석과 'notes만 읽는다', 스펙의 internal 단계·풍선 게이트

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 12: 도구 — 수집기 완성(스펙 §9-1): 읽기 전용 지킴이, 상태 다섯, 하위 화면·접기·선택지

지금 수집기(`scripts/ui/collect_panel.py`)는 평소 상태의 보이는 탭만 돌고, 고른 선택지 하나만 모으며, 다운로드 탭의 하위 화면('대화 모델'·'캐릭터 말투(LoRA)')과 기본 접기 안은 보지 않고, 페이지가 스스로 보내는 쓰기 요청(`POST /api/ui/dirty` 등)이 확인용 서버에 닿았다(2단계·5b 후속, 스펙 §9-1 "상태 5가지 … playwright가 API 응답을 가로채 가짜 상태를 넣는다 … 사용자 설정·데이터는 바꾸지 않는다"). 통째로 다시 쓴다(거의 모든 줄이 바뀐다 — 앞 내용의 sha256을 적었다):

- 읽기 전용 지킴이: `page.route("**/api/**")`가 GET이 아닌 `/api/` 요청을 서버로 보내지 않고 브라우저 안에서 200 `{"ok": true}`로 답하고 센다(`write_answer` — 대화 모델 탭의 그래픽카드 메모리 예상 `POST /api/llm/vram-estimate`만 카드 한 장의 예상으로 답한다: `{"ok": true}`면 "찾지 못해 예상할 수 없습니다"만 보여 평소 문장이 검사에서 빠진다). 웹소켓은 서버 → 페이지만 잇고(`page.route_web_socket` — 관리 서버 `/ws`는 보내기만 한다), 페이지 → 서버 글은 넘기지 않고 센다. 브라우저 기본 창은 세어 닫는다(떠날 때 경고만 받아 준다) — 하나라도 뜨면 저장 없이 종료 코드 2. 명령줄 끝 줄이 브라우저가 대신 답한 쓰기 요청 수(종류별)와 기본 창 수를 말한다.
- 상태 다섯(`--state`, 기본 전부): 평소(사이드바와 보이는 탭 전부 — where 이름은 예전 그대로), 처음 설치(서버 꺼짐·필수 파일·대화 모델 줄 모두 받지 않음·준비 점검 0개·대화 모델·캐릭터 이름·컨셉 없음 — 홈·대화 모델·다운로드·캐릭터 탭), 문제 발생(감독자 `_error_teardown_locked`의 상태 틀 + 원인을 못 찾은 진단 `_FALLBACK` — 홈), 외부 서비스(처리 방식 api·서비스·모델·키 힌트 — Task 2의 서비스별 힌트 `API_KEY_HINTS`도·요금 — 홈·대화 모델 탭), 받는 중(감정 분석 모델 42% — 다운로드·홈 탭). 진짜 GET 응답과 소켓의 status 틀 위에 그 상태의 값만 덧씌운다(`deep_merge` — 나머지 칸은 진짜 그대로, 실패 응답은 그대로). 가짜 문장은 서버 원문 그대로여야 한다 — 테스트가 `failure_diagnosis.py`·`supervisor.py`·`readiness.py`·`download_jobs.py`와 대조한다. where 이름은 `<상태>/tab/<탭>[/<하위>]`. 상태·언어마다 새 브라우저 문맥(처음 설정 카드의 세션 기억이 섞이지 않게).
- 하위 화면(`SUB_VIEWS` — 다운로드 탭의 `#lib-subtab-qat`·`#lib-subtab-lora`, 끝나면 `#lib-subtab-essential`로)·기본 접기(보이는 닫힌 `<details>`를 펼친다 — '▸ 자세히'(`data-detail`)·사용자 데이터 안은 그대로, 누르지 않고 `open`을 켠다)·고르지 않은 선택지(사용자 데이터·'▸ 자세히' 밖의 보이는 select의 숨지 않은 선택지 전부).
- 기본 주소는 확인용 서버 `http://127.0.0.1:3986`(쓰고 있는 관리 패널 3990이 아니다 — Task 13 점검기와 같다). 풍선 도움말은 여전히 모으지 않는다 — Task 8의 정적 게이트가 본다.
- playwright는 `collect()` 안에서만 지연 import(conda pytest에는 없다). 브라우저 쪽 배선(요청 답·소켓 중계·기본 창·탭 도는 순서)은 playwright 대역으로 테스트한다. 실제 크로미움 테스트 둘은 playwright가 있을 때만 돈다(conda에서는 건너뛴다 — 1 → 2 건너뜀).

**Files:**
- Modify(통째로): `scripts/ui/collect_panel.py`
- Test(통째로): `scripts/ui/test_collect_panel.py`

- [ ] **Step 1: 실패하는 테스트 작성(통째로)**

test_collect_panel.py — 통째로(Write 도구):

```python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/test_collect_panel.py
# 관리 패널 기본 화면 글 수집기의 순수 함수 테스트 — 주소·항목 만들기, 수집·접기 스크립트 계약, 읽기 전용 지킴이(쓰기 답·소켓 글),
# 가짜 상태 표(탭·덧씌우기·서버 원문과 같은 문장), 하위 화면 표, 자리 이름, 명령줄(종료 코드·--state·요약 줄), playwright 대역으로 본
# 브라우저 쪽 배선(요청 답·소켓 중계·기본 창·탭 도는 순서). 실제 크로미움 테스트 둘은 playwright가 있을 때만 돈다.
# 실행: (저장소 루트, conda ProjectLucia 환경의 파이썬) python -m pytest scripts/ui -q
# EN: Pure-function tests for the control-panel simple-view collector (URL, items, collect/fold script contracts, read-only
#     guard, fake-state table, sub-view table, spot names, CLI exit codes, --state and the summary line) plus the browser-side
#     wiring against playwright stand-ins. The two real-browser tests run only where playwright is installed.
# ──────────────────────────────────────────────────────────────────────────────
import copy
import json
import re
from pathlib import Path
from types import SimpleNamespace

import pytest

import check_simple_view as c
import collect_panel as cp

ROOT = Path(__file__).resolve().parents[2]      # 저장소 루트


def read(rel: str) -> str:
    """저장소 루트 기준 파일 글(UTF-8)."""
    return (ROOT / rel).read_text(encoding="utf-8")


# ── 주소·항목 ────────────────────────────────────────────────────────────────
def test_page_url_adds_view_and_lang():
    assert cp.page_url("http://127.0.0.1:3990/", "en") == "http://127.0.0.1:3990/?view=simple&lang=en"
    assert cp.page_url("http://127.0.0.1:3990", "ko", "advanced") == "http://127.0.0.1:3990/?view=advanced&lang=ko"


@pytest.mark.parametrize("lang, view", [("jp", "simple"), ("ko", "expert")])
def test_page_url_rejects_unknown(lang, view):
    with pytest.raises(ValueError):
        cp.page_url("http://127.0.0.1:3990", lang, view)


def test_to_items_dedupes_and_drops_blank():
    items = cp.to_items("tab/monitoring", "ko", ["준비됨", "  ", "준비됨", "시작", None])
    assert items == [{"lang": "ko", "where": "tab/monitoring", "text": "준비됨"},
                     {"lang": "ko", "where": "tab/monitoring", "text": "시작"}]


def test_items_feed_the_checker():
    items = cp.to_items("tab/llm", "ko", ["컨텍스트 13312", "대화 모델"])
    got = [(v.where, v.rule_id) for v in c.check_items(items, c.load_terms())]
    assert got == [("tab/llm", "context-ko")]


def test_gathered_rejects_empty():
    with pytest.raises(cp.CollectError):
        cp._gathered("tab/llm", "ko", ["  ", None])
    assert cp._gathered("tab/llm", "ko", ["대화 모델"]) == [{"lang": "ko", "where": "tab/llm", "text": "대화 모델"}]


# ── 브라우저에서 도는 스크립트의 계약 ────────────────────────────────────────
def test_visible_text_script_contract():
    # 사용자 데이터·'▸ 자세히'·글 상자는 빼고, 안내 글과 보이는 select의 숨지 않은 선택지 글은 모두 넣고, 숨은 요소는 뺀다는 계약
    js = cp.VISIBLE_TEXTS_JS
    for needle in ("[data-user-text]", "[data-detail]", "textarea", "select", "placeholder", "el.options", "opt.hidden",
                   "checkVisibility"):
        assert needle in js, needle
    assert "selectedIndex" not in js      # 고른 것 하나가 아니라 선택지 전부(펼쳐야 보이는 목록도 기본 화면 글이다)


def test_open_folds_script_contract():
    # 보이는 닫힌 <details>만, '▸ 자세히'(data-detail)·사용자 데이터 안은 펼치지 않고, 누르지 않고 open을 켠다는 계약
    js = cp.OPEN_FOLDS_JS
    for needle in ("details:not([open])", "[data-detail]", "[data-user-text]", "checkVisibility", ".open = true"):
        assert needle in js, needle
    assert "click" not in js


# ── 읽기 전용 지킴이 ─────────────────────────────────────────────────────────
@pytest.mark.parametrize("method, url, expected", [
    ("POST", "http://127.0.0.1:3986/api/ui/dirty", {"ok": True}),
    ("PUT", "http://127.0.0.1:3986/api/config?defer_restart=1", {"ok": True}),
    ("DELETE", "http://127.0.0.1:3986/api/llm/api-key?preset=openai", {"ok": True}),
    ("post", "http://127.0.0.1:3986/api/server/start", {"ok": True}),
    ("GET", "http://127.0.0.1:3986/api/state", None),
    ("GET", "http://127.0.0.1:3986/api/usage?range=today", None),
    ("POST", "http://127.0.0.1:3986/js/main.js", None),
    ("GET", "http://127.0.0.1:3986/i18n/en.json", None),
])
def test_write_answer_answers_only_non_get_api_requests(method, url, expected):
    assert cp.write_answer(method, url) == expected


def test_write_answer_estimate_and_copies():
    answer = cp.write_answer("POST", "http://127.0.0.1:3986/api/llm/vram-estimate")
    assert answer == cp.VRAM_ESTIMATE and answer["gpus"] and answer["gpus"][0]["level"] == "ok"
    answer["gpus"].clear()                                   # 답을 고쳐도 표는 그대로
    cp.write_answer("POST", "http://127.0.0.1:3986/api/ui/dirty")["ok"] = False
    assert cp.VRAM_ESTIMATE["gpus"] and cp.OK_ANSWER == {"ok": True}


def test_api_path():
    assert cp.api_path("http://127.0.0.1:3986/api/usage?range=month") == "/api/usage"
    assert cp.api_path("http://127.0.0.1:3986/js/api.js") == ""
    assert cp.api_path("http://127.0.0.1:3986/") == ""


def test_ws_frame_merges_status_only_for_states_that_fake_it():
    frame = json.dumps({"type": "status", "payload": {"running": True, "overall": "running(ready)", "in": "running(ready)",
                                                      "provider_mode": "local", "diagnosis": None}})
    got = json.loads(cp.ws_frame("problem", frame))
    assert got["type"] == "status"
    assert got["payload"]["running"] is False and got["payload"]["overall"] == "오류 발생" and got["payload"]["in"] == "stopped"
    assert got["payload"]["diagnosis"]["seq"] == 1 and got["payload"]["provider_mode"] == "local"   # 상태에 없는 칸은 진짜 그대로
    api = json.loads(cp.ws_frame("external", frame))["payload"]
    assert api["provider_mode"] == "api" and api["llm_backend"]["active"] == "api" and api["running"] is True
    other = json.dumps({"type": "gpu", "payload": {"list": []}})
    for state, message in (("problem", other), ("normal", frame), ("downloading", frame), ("problem", "not json"),
                           ("problem", bytes([0]) + b"binary")):
        assert cp.ws_frame(state, message) == message, state
    assert cp.STATES["problem"]["status"]["diagnosis"]["seq"] == 1      # 표는 그대로


# ── 덧씌우기 ─────────────────────────────────────────────────────────────────
def test_deep_merge_merges_nested_dicts_without_touching_inputs():
    base = {"a": {"x": 1, "y": [1, 2]}, "b": None, "keep": "real"}
    patch = {"a": {"y": [3], "z": {"q": 1}}, "b": {"c": 2}}
    before = copy.deepcopy((base, patch))
    out = cp.deep_merge(base, patch)
    assert out == {"a": {"x": 1, "y": [3], "z": {"q": 1}}, "b": {"c": 2}, "keep": "real"}
    assert (base, patch) == before
    out["a"]["z"]["q"] = 9
    out["a"]["x"] = 0
    assert patch["a"]["z"]["q"] == 1 and base["a"]["x"] == 1      # 결과가 입력을 나눠 갖지 않는다
    assert cp.deep_merge({"a": 1}, None) is None and cp.deep_merge(None, {"a": 1}) == {"a": 1}


# ── 상태 표 ──────────────────────────────────────────────────────────────────
def test_state_table_covers_five_states_with_tabs():
    assert cp.STATE_NAMES == ("normal", "first_run", "problem", "external", "downloading")
    assert set(cp.STATES) == set(cp.STATE_NAMES)
    normal = cp.STATES["normal"]
    assert normal["tabs"] is None and normal["sidebar"] is True        # 평소는 사이드바와 보이는 탭 전부
    assert normal["status"] is None and normal["get"] == {}             # 평소는 아무것도 덧씌우지 않는다
    # 기본 화면 사이드바 탭(고급 전용 data-level="advanced" 버튼 빼고) — Ui/web/index.html
    index = read("OpenMascotAI_Server/Ui/web/index.html")
    basic = [m.group(2) for m in re.finditer(r'<button class="nav-btn( active)?" data-tab="(\w+)">', index)]
    assert "monitoring" in basic and "logs" not in basic
    expected = {"first_run": ("monitoring", "llm", "library", "character"), "problem": ("monitoring",),
                "external": ("monitoring", "llm"), "downloading": ("library", "monitoring")}
    for name, tabs in expected.items():
        spec = cp.STATES[name]
        assert spec["tabs"] == tabs and set(tabs) <= set(basic), name
        assert spec["sidebar"] is False and (spec["get"] or spec["status"]), name


def test_normal_state_fakes_nothing():
    real = {"status": {"running": True}, "downloads": {}}
    for path in ("/api/state", "/api/config", "/api/setup-check", "/api/usage"):
        assert not cp.fakes("normal", path)
        assert cp.get_patch("normal", path, real) is None
    assert cp.fake_json("normal", "/api/state", real) == real


def test_first_run_state_fakes():
    real = {"status": {"running": True, "overall": "running(ready)", "tts": "running", "diagnosis": {"seq": 4}},
            "downloads": {"LlamaCpp": {"key": "LlamaCpp", "installed": True, "done": True, "available": True, "size_bytes": 7,
                                       "status_text": "상태: 이미 설치됨"},
                          "Lora_lucia_31b": {"key": "Lora_lucia_31b", "installed": True}},
            "gpu": {"list": [1]}}
    before = copy.deepcopy(real)
    got = cp.fake_json("first_run", "/api/state", real)
    assert got["status"]["running"] is False and got["status"]["overall"] == "stopped" and got["status"]["tts"] == "stopped"
    assert got["status"]["diagnosis"] is None and got["status"]["provider_mode"] == "local"
    rows = got["downloads"]
    assert set(cp.ESSENTIAL_KEYS + cp.MODEL_KEYS) | {"Lora_lucia_31b"} == set(rows)
    assert all(row["installed"] is False and row["running"] is False and row["status_text"] == "상태: 대기" for row in rows.values())
    assert rows["LlamaCpp"]["size_bytes"] == 7 and rows["LlamaCpp"]["available"] is True     # 크기·받을 수 있는지는 진짜 그대로
    assert got["gpu"] == {"list": [1]} and real == before
    setup = cp.fake_json("first_run", "/api/setup-check", {"essentials": {"ok": 7, "total": 7, "missing": []}, "ready": True})
    assert setup["ready"] is False and setup["essentials"]["ok"] == 0 and setup["essentials"]["missing"]
    assert setup["model"]["ok"] is False and setup["character"] == {"ok": False, "name": False, "concept": False}
    config = cp.fake_json("first_run", "/api/config", {"config": {"CHARACTER_NAME": "루시아", "TTS_MODE": 1}, "defaults": {}})
    assert config["config"]["CHARACTER_NAME"] == "" and config["config"]["CHARACTER_CONCEPT"] == ""
    assert config["config"]["TTS_MODE"] == 1 and config["defaults"] == {}
    runtime = cp.fake_json("first_run", "/api/server/runtime", {"running": True, "clients": 2, "client_list": [{"name": "pc"}],
                                                                "port_conflicts": []})
    assert runtime["running"] is False and runtime["client_list"] == [] and runtime["port_conflicts"] == []


def test_problem_state_fakes():
    got = cp.fake_json("problem", "/api/state", {"status": {"running": True, "overall": "running(ready)", "diagnosis": None},
                                                 "downloads": {"Emotion": {"installed": True}}})
    status = got["status"]
    assert status["running"] is False and status["error_hint"] is True and status["llm"] == "error"
    assert status["overall"] == "오류 발생"
    d = status["diagnosis"]
    assert d["code"] == "unknown" and d["seq"] == 1 and d["action"] == {"kind": "tab", "target": "logs", "key": ""}
    for name in ("summary", "advice", "detail"):
        assert d[f"{name}_i18n"] == {"tpl": d[name], "args": []}
    assert got["downloads"] == {"Emotion": {"installed": True}}        # 상태 틀만 바꾼다
    assert not cp.fakes("problem", "/api/config") and cp.fakes("problem", "/api/server/runtime")


def test_external_state_fakes():
    config = cp.fake_json("external", "/api/config", {"config": {"LLM_PROVIDER_MODE": "local", "API_BASE_URL": "", "CONTEXT": 13312,
                                                                 "API_KEY_HINTS": {"openai": "", "anthropic": ""}},
                                                      "panel_only_keys": ["API_KEY"]})
    assert config["config"]["LLM_PROVIDER_MODE"] == "api" and config["config"]["API_KEY_SET"] is True
    assert config["config"]["API_KEY_HINT"].endswith("abcd") and config["config"]["API_MODEL"] == cp.API_MODEL
    # 키 칸은 서비스별 힌트 표를 먼저 본다(계획 8) — 고른 서비스 칸만 덧씌우고 다른 서비스는 진짜 그대로
    assert config["config"]["API_KEY_HINTS"] == {cp.API_PRESET: cp.API_KEY_HINT, "anthropic": ""}
    assert config["config"]["CONTEXT"] == 13312 and config["panel_only_keys"] == ["API_KEY"]
    state = cp.fake_json("external", "/api/state", {"status": {"running": False, "provider_mode": "local", "llm_backend": None}})
    assert state["status"]["provider_mode"] == "api" and state["status"]["llm_backend"]["active"] == "api"
    assert state["status"]["running"] is False                           # 서버 켜짐 여부는 진짜 그대로
    usage = cp.fake_json("external", "/api/usage", {"range": "today", "rows": [], "totals": {"calls": 0}, "cost": {"estimated_usd": None}})
    assert usage["cost"]["estimated_usd"] > 0.01 and usage["totals"]["calls"] > 0 and usage["range"] == "today"
    setup = cp.fake_json("external", "/api/setup-check", {"model": {"ok": False, "mode": "local"}, "ready": False})
    assert setup["model"]["mode"] == "api" and setup["model"]["ok"] is True


def test_downloading_state_fakes():
    got = cp.fake_json("downloading", "/api/state", {"status": {"running": True},
                                                     "downloads": {"Emotion": {"key": "Emotion", "installed": True, "available": True},
                                                                   "Asr": {"key": "Asr", "installed": True}}})
    row = got["downloads"][cp.DOWNLOADING_KEY]
    assert row["running"] is True and 0 < row["pct"] < 100 and row["received"] < row["total"]
    assert row["status_text_i18n"]["tpl"].format(*row["status_text_i18n"]["args"]) == row["status_text"]
    assert row["available"] is True and got["downloads"]["Asr"] == {"key": "Asr", "installed": True}
    assert got["status"] == {"running": True}                            # 상태 틀은 그대로
    setup = cp.fake_json("downloading", "/api/setup-check", {"essentials": {"ok": 6, "total": 6, "missing": []}, "ready": True})
    assert setup["essentials"] == {"ok": 5, "total": 6, "missing": [cp.DOWNLOADING_KEY]} and setup["ready"] is False
    again = cp.fake_json("downloading", "/api/setup-check", {"essentials": {"ok": 4, "total": 6, "missing": ["Asr", "Emotion"]}})
    assert again["essentials"] == {"ok": 4, "total": 6, "missing": ["Asr", "Emotion"]}


def test_fake_rows_use_the_library_tab_keys():
    src = read("OpenMascotAI_Server/Ui/web/js/tabs/library.js")
    keys = lambda name: re.findall(r'"(\w+)"', re.search(rf"const {name} = \[(.*?)\];", src).group(1))  # noqa: E731
    assert list(cp.ESSENTIAL_KEYS) == keys("ESSENTIAL_KEYS")
    assert list(cp.MODEL_KEYS) == keys("QAT_KEYS")
    assert cp.DOWNLOADING_KEY in cp.ESSENTIAL_KEYS
    assert set(cp.FIRST_RUN_SETUP["essentials"]["missing"]) <= set(cp.ESSENTIAL_KEYS)


def test_fake_texts_are_the_servers_own_sentences():
    # 가짜 상태의 문장은 서버 원문 그대로여야 한다 — 바뀌면 화면이 옛 문장을 보이고 영어 번역도 빗나간다
    diagnosis = read("OpenMascotAI_Server/Core/runtime/failure_diagnosis.py")
    for name in ("summary", "advice", "detail"):
        assert f'ui_text("{cp.PROBLEM_DIAGNOSIS[name]}")' in diagnosis, name
    assert '"unknown", ()' in diagnosis and 'tab_action("logs"))' in diagnosis
    supervisor = read("OpenMascotAI_Server/Core/manager/supervisor.py")
    assert 'ui_str("오류 발생")' in supervisor and f'"{cp.API_STATUS["llm_backend"]["label_i18n"]["tpl"]}"' in supervisor
    assert f'ui_str("{cp.FIRST_RUN_SETUP["model"]["problem"]}")' in read("OpenMascotAI_Server/Core/manager/readiness.py")
    jobs = read("OpenMascotAI_Server/Core/manager/download_jobs.py")
    assert f'"{cp.DOWNLOADING_ROW["status_text_i18n"]["tpl"]}"' in jobs and f'"{cp.IDLE_ROW["status_text"]}"' in jobs


# ── 하위 화면·자리 이름 ──────────────────────────────────────────────────────
def test_sub_views_exist_in_library_js():
    src = read("OpenMascotAI_Server/Ui/web/js/tabs/library.js")
    assert cp.SUB_VIEWS == {"library": (("qat", "#lib-subtab-qat"), ("lora", "#lib-subtab-lora"))}
    assert set(cp.SUB_VIEW_HOME) == set(cp.SUB_VIEWS)
    for tab, subs in cp.SUB_VIEWS.items():
        for _name, selector in subs + (("home", cp.SUB_VIEW_HOME[tab]),):
            assert selector.startswith("#") and f'id="{selector[1:]}"' in src, selector


@pytest.mark.parametrize("state, tab, sub, expected", [
    ("normal", None, None, "sidebar"),
    ("normal", "llm", None, "tab/llm"),
    ("normal", "library", "qat", "tab/library/qat"),
    ("first_run", "monitoring", None, "first_run/tab/monitoring"),
    ("downloading", "library", "lora", "downloading/tab/library/lora"),
    ("problem", None, None, "problem/sidebar"),
])
def test_where_name(state, tab, sub, expected):
    assert cp.where_name(state, tab, sub) == expected


def test_summary_line_reports_writes_and_dialogs():
    got = cp.Collected(items=[{"lang": "ko", "where": "tab/llm", "text": "대화 모델"}],
                       writes=["POST /api/ui/dirty", "POST /api/llm/vram-estimate", "POST /api/ui/dirty"], dialogs=[])
    line = cp.summary_line(got, "c.json")
    assert line.startswith("모은 글 1개 → c.json")
    assert "쓰기 요청 3건(POST /api/ui/dirty 2 · POST /api/llm/vram-estimate 1)" in line and line.endswith("브라우저 기본 창 0개")
    assert cp.write_kinds([]) == ""


# ── 명령줄 ───────────────────────────────────────────────────────────────────
def fake_collect(items, writes=(), dialogs=()):
    """collect 대역 — 받은 인자를 calls에 남기고 정한 결과를 돌려준다."""
    calls = []

    def collect(base_url, langs, states):
        calls.append((base_url, langs, states))
        return cp.Collected(items=list(items), writes=list(writes), dialogs=list(dialogs))
    return collect, calls


def test_main_exit_codes(tmp_path, monkeypatch, capsys):
    out = tmp_path / "c.json"
    fake, _ = fake_collect(cp.to_items("tab/llm", "ko", ["대화 모델"]), writes=["POST /api/ui/dirty"] * 2)
    monkeypatch.setattr(cp, "collect", fake)
    assert cp.main(["--out", str(out)]) == 0
    assert json.loads(out.read_text(encoding="utf-8")) == [{"lang": "ko", "where": "tab/llm", "text": "대화 모델"}]
    first = capsys.readouterr().out.splitlines()[0]
    assert "쓰기 요청 2건" in first and "브라우저 기본 창 0개" in first
    fake, _ = fake_collect(cp.to_items("tab/llm", "ko", ["컨텍스트 13312"]))
    monkeypatch.setattr(cp, "collect", fake)
    assert cp.main(["--out", str(out)]) == 1
    assert cp.main(["--out", str(out), "--no-check"]) == 0


def test_main_returns_2_when_collect_fails(tmp_path, monkeypatch):
    def boom(base_url, langs, states):
        raise cp.CollectError("[ko] tab/llm: 0")
    monkeypatch.setattr(cp, "collect", boom)
    out = tmp_path / "c.json"
    assert cp.main(["--out", str(out)]) == 2
    assert not out.exists()


def test_main_returns_2_when_native_dialogs_appeared(tmp_path, monkeypatch, capsys):
    fake, _ = fake_collect(cp.to_items("tab/llm", "ko", ["대화 모델"]), writes=["POST /api/ui/dirty"],
                           dialogs=["confirm: 정말 지울까요?"])
    monkeypatch.setattr(cp, "collect", fake)
    out = tmp_path / "c.json"
    assert cp.main(["--out", str(out), "--no-check"]) == 2
    assert not out.exists()
    said = capsys.readouterr().out
    assert "기본 창 1개" in said and "confirm: 정말 지울까요?" in said and "쓰기 요청 1건" in said


def test_main_state_and_lang_options(tmp_path, monkeypatch):
    fake, calls = fake_collect(cp.to_items("tab/llm", "ko", ["대화 모델"]))
    monkeypatch.setattr(cp, "collect", fake)
    out = str(tmp_path / "c.json")
    assert cp.main(["--out", out, "--no-check"]) == 0
    # 기본은 확인용 서버(3986 — 쓰고 있는 관리 패널 3990이 아니다)·두 언어·다섯 상태
    assert cp.DEFAULT_BASE_URL == "http://127.0.0.1:3986"
    assert calls[-1] == (cp.DEFAULT_BASE_URL, ("ko", "en"), cp.STATE_NAMES)
    assert cp.main(["--out", out, "--no-check", "--state", "problem", "--state", "external", "--state", "problem",
                    "--lang", "en", "--base-url", "http://127.0.0.1:3991"]) == 0
    assert calls[-1] == ("http://127.0.0.1:3991", ("en",), ("problem", "external"))
    with pytest.raises(SystemExit):
        cp.main(["--out", out, "--state", "broken"])


def test_collect_rejects_unknown_state():
    with pytest.raises(ValueError):
        cp.collect("http://127.0.0.1:3990", ("ko",), ("normal", "broken"))     # playwright를 부르기 전에 막는다


# ── 브라우저 쪽 배선(playwright 대역 — 실제 브라우저 없이 순서·답·덧씌우기를 본다) ─────────────────────────────
class FakeResponse:
    """route.fetch() 대역 — body가 글이면 JSON이 아닌 응답."""
    def __init__(self, status, body):
        self.status, self.body = status, body

    def json(self):
        if isinstance(self.body, str):
            raise ValueError("not json")
        return self.body


class FakeRoute:
    """page.route 처리기가 받는 route 대역 — 마지막 처리(fulfill·continue·abort)를 done에 남긴다."""
    def __init__(self, method, url, response=None):
        self.request = SimpleNamespace(method=method, url=url)
        self.response, self.done = response, None

    def fetch(self):
        if self.response is None:
            raise RuntimeError("connection refused")
        return self.response

    def fulfill(self, **kw):
        self.done = ("fulfill", kw)

    def continue_(self):
        self.done = ("continue",)

    def abort(self):
        self.done = ("abort",)


def test_answer_route_guard_and_fakes():
    got = cp.Collected()
    write = FakeRoute("POST", "http://127.0.0.1:3986/api/ui/dirty")
    cp._answer(write, "normal", got)
    assert write.done[0] == "fulfill" and json.loads(write.done[1]["body"]) == {"ok": True} and write.done[1]["status"] == 200
    assert got.writes == ["POST /api/ui/dirty"]
    real = FakeRoute("GET", "http://127.0.0.1:3986/api/state")
    cp._answer(real, "normal", got)
    assert real.done == ("continue",)                                   # 평소는 진짜 서버 그대로
    faked = FakeRoute("GET", "http://127.0.0.1:3986/api/state", FakeResponse(200, {"status": {"running": True}, "gpu": {}}))
    cp._answer(faked, "problem", got)
    body = json.loads(faked.done[1]["body"])
    assert body["status"]["overall"] == "오류 발생" and body["gpu"] == {}
    for response in (FakeResponse(500, {"detail": "x"}), FakeResponse(200, "<html>")):
        route = FakeRoute("GET", "http://127.0.0.1:3986/api/state", response)
        cp._answer(route, "problem", got)
        assert route.done == ("fulfill", {"response": response})        # 실패·JSON 아닌 응답은 덧씌우지 않는다
    down = FakeRoute("GET", "http://127.0.0.1:3986/api/setup-check")
    cp._answer(down, "first_run", got)
    assert down.done == ("abort",)
    assert got.writes == ["POST /api/ui/dirty"]                          # GET은 쓰기로 세지 않는다


class FakeSocket:
    """route_web_socket 처리기가 받는 소켓 대역 — 보낸 글(sent)과 받는 처리기(handler)."""
    def __init__(self):
        self.sent, self.handler, self.server = [], None, None

    def connect_to_server(self):
        self.server = FakeSocket()
        return self.server

    def on_message(self, fn):
        self.handler = fn

    def send(self, message):
        self.sent.append(message)


def test_relay_rewrites_status_and_drops_page_messages():
    got = cp.Collected()
    ws = FakeSocket()
    cp._relay(ws, "first_run", got)
    ws.server.handler(json.dumps({"type": "status", "payload": {"running": True, "overall": "running(ready)"}}))
    log = json.dumps({"type": "log_added", "payload": {"message": "x"}})
    ws.server.handler(log)
    assert json.loads(ws.sent[0])["payload"]["running"] is False and ws.sent[1] == log
    ws.handler("hello")                                                  # 페이지 → 서버 글은 넘기지 않는다
    assert ws.server.sent == [] and got.writes == ["WS /ws"]


def test_on_dialog_counts_and_closes():
    got = cp.Collected()
    seen = []
    for kind in ("confirm", "beforeunload"):
        dialog = SimpleNamespace(type=kind, message="정말요?", accept=lambda k=kind: seen.append(("accept", k)),
                                 dismiss=lambda k=kind: seen.append(("dismiss", k)))
        cp._on_dialog(dialog, got)
    assert got.dialogs == ["confirm: 정말요?", "beforeunload: 정말요?"]
    assert seen == [("dismiss", "confirm"), ("accept", "beforeunload")]


class FakePage:
    """page 대역 — 보이는 사이드바 탭(tabs)을 정하고, 누른 것·펼친 접기·모은 구역을 calls에 차례로 남긴다."""
    def __init__(self, tabs):
        self.tabs, self.calls = tabs, []

    def on(self, event, fn):
        pass

    def route(self, pattern, fn):
        self.calls.append(("route", pattern))

    def route_web_socket(self, pattern, fn):
        self.calls.append(("ws", pattern))

    def goto(self, url, wait_until=None):
        self.calls.append(("goto", url))

    def wait_for_function(self, js):
        assert js == cp.BOOTED_JS

    def wait_for_timeout(self, ms):
        pass

    def click(self, selector):
        self.calls.append(("click", selector))

    def evaluate(self, js, arg=None):
        if js == cp.VISIBLE_TABS_JS:
            return list(self.tabs)
        if js == cp.OPEN_FOLDS_JS:
            self.calls.append(("folds", arg))
            return 0
        assert js == cp.VISIBLE_TEXTS_JS
        self.calls.append(("texts", arg))
        return [f"글 {arg}"]


class FakeBrowser:
    """browser 대역 — 문맥 하나(닫혔는지 본다)."""
    def __init__(self, page):
        self.page, self.closed = page, False

    def new_context(self, **kw):
        return self

    def new_page(self):
        return self.page

    def close(self):
        self.closed = True


def test_collect_spot_visits_tabs_sub_views_and_folds():
    page = FakePage(["monitoring", "library", "about"])
    browser = FakeBrowser(page)
    items = cp._collect_spot(browser, "http://127.0.0.1:3986", "normal", "ko", 0, cp.Collected())
    assert [i["where"] for i in items] == ["sidebar", "tab/monitoring", "tab/library", "tab/library/qat", "tab/library/lora",
                                           "tab/about"]
    assert [c[1] for c in page.calls if c[0] == "click"] == [
        '#sidebar .nav-btn[data-tab="monitoring"]', '#sidebar .nav-btn[data-tab="library"]', "#lib-subtab-qat",
        "#lib-subtab-lora", "#lib-subtab-essential", '#sidebar .nav-btn[data-tab="about"]']
    assert page.calls[:3] == [("route", "**/api/**"), ("ws", "**/ws"), ("goto", "http://127.0.0.1:3986/?view=simple&lang=ko")]
    texts = [i for i, c in enumerate(page.calls) if c[0] == "texts" and c[1] != "#sidebar"]
    assert all(page.calls[i - 1][0] == "folds" and page.calls[i - 1][1] == page.calls[i][1] for i in texts)  # 펼친 뒤 모은다
    assert browser.closed


def test_collect_spot_fake_state_visits_only_its_tabs():
    page = FakePage(["monitoring", "character", "llm", "about"])
    items = cp._collect_spot(FakeBrowser(page), "http://127.0.0.1:3986", "external", "en", 0, cp.Collected())
    assert [(i["where"], i["lang"]) for i in items] == [("external/tab/monitoring", "en"), ("external/tab/llm", "en")]
    browser = FakeBrowser(FakePage(["monitoring", "llm"]))                    # 다운로드 탭이 보이지 않는다
    with pytest.raises(cp.CollectError):
        cp._collect_spot(browser, "http://127.0.0.1:3986", "first_run", "ko", 0, cp.Collected())
    assert browser.closed


# ── 실제 크로미움(playwright가 있을 때만 — uv run --with playwright --with pytest, conda 환경에서는 건너뛴다) ─────────
def test_visible_text_script_on_fixture_page():
    """접힌 details 안·숨김·글 상자·사용자 데이터·자세히·숨은 선택지는 빼고, 안내 글·보이는 select의 선택지는 모두 넣고, 공백은 접는다."""
    pw = pytest.importorskip("playwright.sync_api")
    html = """<div id="root">
  <p>보임</p>
  <details><summary>접힘 제목</summary><p>접힌 내용</p></details>
  <details open><summary>펼침 제목</summary><p>펼친 내용</p></details>
  <div style="visibility:hidden">숨김</div>
  <div hidden>hidden 속성</div>
  <div style="display:none">display none</div>
  <select><option>고르지 않음</option><option selected>고른 것</option><option hidden>숨은 선택지</option></select>
  <select data-user-text><option selected>사용자 선택</option></select>
  <select style="display:none"><option>숨은 상자 선택지</option></select>
  <input placeholder="안내 글">
  <textarea>글 상자 내용</textarea>
  <div data-user-text><span>사용자 글</span></div>
  <div data-detail><span>자세히 글</span><select><option>자세히 선택지</option></select></div>
  <p>여러   칸
     공백</p>
</div>"""
    with pw.sync_playwright() as p:
        browser = p.chromium.launch()
        try:
            page = browser.new_page()
            page.set_content(html)
            got = page.evaluate(cp.VISIBLE_TEXTS_JS, "#root")
        finally:
            browser.close()
    assert got == ["보임", "접힘 제목", "펼침 제목", "펼친 내용", "여러 칸 공백", "안내 글", "고르지 않음", "고른 것"]


def test_open_folds_script_on_fixture_page():
    """보이는 기본 접기는 안쪽 접기까지 펼치고, '▸ 자세히'·사용자 데이터 안·숨은 접기는 그대로 둔다 — 펼친 뒤에는 안의 글도 모인다."""
    pw = pytest.importorskip("playwright.sync_api")
    html = """<div id="root">
  <details class="fold" id="a"><summary>바깥 접기</summary><p>바깥 내용</p>
    <details class="fold" id="b"><summary>안쪽 접기</summary><p>안쪽 내용</p></details></details>
  <details class="more" id="c" data-detail><summary>자세히</summary><p>자세히 내용</p></details>
  <div data-user-text><details id="d"><summary>사용자 접기</summary><p>사용자 내용</p></details></div>
  <div hidden><details id="e"><summary>숨은 접기</summary><p>숨은 내용</p></details></div>
</div>"""
    with pw.sync_playwright() as p:
        browser = p.chromium.launch()
        try:
            page = browser.new_page()
            page.set_content(html)
            opened = page.evaluate(cp.OPEN_FOLDS_JS, "#root")
            state = page.evaluate("() => ['a', 'b', 'c', 'd', 'e'].map((id) => document.getElementById(id).open)")
            got = page.evaluate(cp.VISIBLE_TEXTS_JS, "#root")
        finally:
            browser.close()
    assert opened == 2
    assert state == [True, True, False, False, False]
    assert got == ["바깥 접기", "바깥 내용", "안쪽 접기", "안쪽 내용"]
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(저장소 루트): `$PY -m pytest scripts/ui/test_collect_panel.py -q -p no:cacheprovider`
Expected: FAIL — `39 failed, 7 passed, 2 skipped` — 지금 수집기에 없는 표·함수(`STATES`·`write_answer`·`deep_merge`·`ws_frame`·`SUB_VIEWS`·`Collected`·`_answer`·`_relay`·`_collect_spot`·`OPEN_FOLDS_JS` 등)를 보는 테스트 전부.

- [ ] **Step 3: 수집기(통째로)**

collect_panel.py — 통째로(Write 도구):

```python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/collect_panel.py
# 관리 패널 기본 화면 글 모으기 — 사용자 중심 UI 덩어리 1 검증(스펙 2026-10-13 control-panel-ui §9-1).
# 관리 서버(scripts/docs/run_manager.py)를 playwright 창으로 ?view=simple&lang=ko|en 주소로 열고, 상태 다섯(STATES 표 — 평소·처음 설치·
# 문제 발생·외부 서비스·받는 중)마다 정한 탭과 하위 화면(SUB_VIEWS — 다운로드 탭의 '대화 모델'·'캐릭터 말투(LoRA)')을 돌며 화면에 보이는
# 글·입력칸 안내 글·선택지 글을 모아 check_simple_view.py 형식([{"lang", "where", "text"}])으로 저장한 뒤 검사한다. 평소는 사이드바와 보이는
# 탭 전부(where = sidebar·tab/<탭>·tab/library/<하위>), 가짜 상태는 그 상태의 탭만(where 앞에 '<상태>/').
# 서버는 바꾸지 않는다(읽기 전용): /api/ 아래 GET이 아닌 요청은 서버로 보내지 않고 브라우저 안에서 답하고({"ok": true} — 예상 메모리
# 계산만 WRITE_ANSWERS의 답), 소켓은 서버 → 페이지 쪽만 잇는다. 가짜 상태는 서버를 바꾸지 않고 진짜 GET 응답·소켓 status 틀 위에 그 상태의
# 값만 덧씌운다(나머지 칸은 진짜 그대로). 누르는 것은 사이드바 탭 버튼과 하위 탭 버튼뿐 — [설정 적용]·동작 버튼은 누르지 않는다.
# 기본 접기(<details> — '▸ 더 알려 주기' 등)는 펼쳐서 모으고, '▸ 자세히'(data-detail)·사용자 데이터 칸(data-user-text)·글 상자 내용·숨은
# 요소(checkVisibility로 가른다)·숨은 선택지는 모으지 않는다. 마우스를 올려야 보이는 풍선 도움말(title)도 모으지 않는다 — 기본 화면 조각의
# 풍선은 정적 게이트(OpenMascotAI_Server/tests/manager/test_basic_view_copy.py)가 본다.
# 상태·언어마다 새 브라우저 문맥이다(세션 저장소의 '처음 설정' 기억이 상태끼리 섞이지 않게).
# 판정 로직은 순수 함수로 두고 playwright는 collect() 안에서만 지연 import 한다(conda 환경의 pytest에는 playwright가 없다).
# 종료 코드 — 0: 통과 · 1: 금지어 위반 · 2: 검사를 못 했다(수집 실패·시간 초과·한 자리에서 0개 수집·브라우저 기본 창이 뜸·검사 파일 오류).
#
# 모은 글에는 로그 줄 같은 사용자 데이터가 섞일 수 있어 git 추적에서 빠진 .superpowers/ 아래에 저장한다.
#   uv run --offline --with "playwright==1.63.0" python scripts/ui/collect_panel.py --base-url http://127.0.0.1:3986 --out .superpowers/ui-audit/after-8.json
#   (위 명령에 --state problem --lang ko 처럼 붙이면 그 상태·언어만 — 둘 다 여러 번 줄 수 있다)
#   python scripts/ui/check_simple_view.py .superpowers/ui-audit/after-8.json      # 모은 파일만 다시 검사
# EN: Collects the control panel's simple-view text with playwright into the check_simple_view.py input format, then runs
#     the checker. Five states (normal, first run, problem, external service, downloading) are faked on top of the real GET
#     responses and the socket's status frames without touching the server: every non-GET /api request is answered inside
#     the browser and page-to-server socket messages are dropped. Per state it visits a fixed list of tabs plus the Downloads
#     sub-tabs, opens the plain folds (never the "Details" folds) and also gathers every option of non-user-data selects.
#     Exit codes: 0 pass, 1 banned-term violations, 2 could not check (collection failed, a spot gathered nothing, a native
#     browser dialog appeared, timed out).
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import copy
import json
from collections import Counter
from dataclasses import dataclass, field
from pathlib import Path
from urllib.parse import urlencode, urlsplit

# 기본 주소 — 따로 띄운 확인용 관리 서버(scripts/docs/run_manager.py --port 3986). 쓰고 있는 관리 패널(3990)을 기본으로 두지 않는다
# (check_panel_behavior.py와 같다 — 계획 8)
DEFAULT_BASE_URL = "http://127.0.0.1:3986"
LANGS = ("ko", "en")
VIEWS = ("simple", "advanced")
STATE_NAMES = ("normal", "first_run", "problem", "external", "downloading")

# 화면에 보이는 글을 모으는 스크립트(인자: CSS 선택자). 숨은 요소(display:none·visibility:hidden·opacity 0·접힌 details 안)는
# checkVisibility()로 가려 뺀다 — getClientRects()는 접힌 details 안 글에도 영역이 있다고 답해 숨김 판정에 못 쓴다.
# 사용자 데이터(data-user-text)·'▸ 자세히'(data-detail)·글 상자는 뺀다. select 안 글은 걷기에서 빼고 따로 — 사용자 데이터·'▸ 자세히' 밖의
# 보이는 select는 숨지 않은 선택지(option.hidden·display:none이 아닌 것) 글을 모두 넣는다(펼쳐야 보이는 목록도 기본 화면 글이다).
# 입력칸 안내 글(placeholder)도 넣고, 글 안의 연속 공백·줄바꿈은 한 칸으로 접는다.
# 마우스를 올려야 보이는 풍선 도움말(title)은 모으지 않는다 — 정적 게이트가 본다(스펙 §9-1, 계획 8).
# 아래는 파이썬 일반(raw 아닌) 문자열이다 — 공백 정규식의 역슬래시는 소스에 두 개를 써야 실행되는 JS에 하나로 들어간다.
VISIBLE_TEXTS_JS = """(selector) => {
  const root = document.querySelector(selector);
  if (!root) return [];
  const SKIP = '[data-user-text], [data-detail], script, style, template, textarea, select';
  const QUIET = '[data-user-text], [data-detail]';
  const shown = (el) => el.checkVisibility({ checkVisibilityCSS: true, checkOpacity: true });
  const fold = (s) => (s || '').replace(/\\s+/g, ' ').trim();
  const out = [];
  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
  while (walker.nextNode()) {
    const node = walker.currentNode;
    const el = node.parentElement;
    const text = fold(node.nodeValue);
    if (!text || !el || el.closest(SKIP) || !shown(el)) continue;
    out.push(text);
  }
  for (const el of root.querySelectorAll('input[placeholder], textarea[placeholder]')) {
    if (el.closest(QUIET) || !shown(el)) continue;
    if (fold(el.placeholder)) out.push(fold(el.placeholder));
  }
  for (const el of root.querySelectorAll('select')) {
    if (el.closest(QUIET) || !shown(el)) continue;
    for (const opt of el.options) {
      if (opt.hidden || getComputedStyle(opt).display === 'none') continue;
      if (fold(opt.text)) out.push(fold(opt.text));
    }
  }
  return out;
}"""

# 지금 보이는 사이드바 탭 이름 — 고급 전용 탭은 기본 화면에서 숨어 있어 빠진다.
VISIBLE_TABS_JS = """() => Array.from(document.querySelectorAll('#sidebar .nav-btn'))
  .filter((b) => getComputedStyle(b).display !== 'none' && b.getClientRects().length > 0)
  .map((b) => b.dataset.tab)"""

# 기본 접기 펼치기(인자: CSS 선택자) — 보이는 닫힌 <details> 중 '▸ 자세히'(data-detail — 공용 details.js의 details.more와 정보 탭의
# '사용한 라이브러리와 모델')·사용자 데이터 안의 것을 뺀 것(캐릭터 탭 '더 알려 주기'·'더 자세히 적기', 목소리 탭 '캐릭터 목소리 바꾸기' —
# details.fold). 접기 안의 접기는 바깥이 펼쳐져야 보이므로 바뀌는 것이 없을 때까지 몇 번 되풀이한다. 요약줄을 누르는 대신 open을 켠다 —
# 같은 펼침이고(toggle 이벤트도 같다) 누르기가 탭의 위임 클릭 처리기에 닿지 않는다. 펼친 수를 돌려준다.
OPEN_FOLDS_JS = """(selector) => {
  const root = document.querySelector(selector);
  if (!root) return 0;
  const shown = (el) => el.checkVisibility({ checkVisibilityCSS: true, checkOpacity: true });
  let opened = 0;
  for (let round = 0; round < 5; round += 1) {
    const closed = Array.from(root.querySelectorAll('details:not([open])'))
      .filter((d) => !d.closest('[data-detail], [data-user-text]') && shown(d));
    if (!closed.length) break;
    for (const d of closed) d.open = true;
    opened += closed.length;
  }
  return opened;
}"""

# 부팅이 끝났는가 — 탭 구역은 부팅이 끝나야 채워진다(정보 탭만 정적). 비어 있는 구역이 하나도 없을 때까지 기다린다.
BOOTED_JS = "() => document.querySelectorAll('#content > section.tab:empty').length === 0"

# 하위 화면(누르는 것은 이 버튼들뿐 — 화면만 바꾸고 아무것도 저장하지 않는다) — 탭 → ((이름, 버튼 선택자), …). 그 탭을 모은 뒤 차례로 눌러
# 따로 모으고(where = tab/<탭>/<이름>), 끝나면 SUB_VIEW_HOME으로 되돌린다. 다운로드 탭 하위 탭 버튼 id는 tabs/library.js(lib-subtab-<이름>).
SUB_VIEWS = {"library": (("qat", "#lib-subtab-qat"), ("lora", "#lib-subtab-lora"))}
SUB_VIEW_HOME = {"library": "#lib-subtab-essential"}

# 클릭·부팅 뒤 기다리기 — 응답을 기다리는 /api 요청이 남아 있으면 이만큼씩, 모두 합해 이만큼까지 더 기다린다(늦은 응답은 다음 자리의 몫).
SETTLE_STEP_MS = 100
SETTLE_MAX_MS = 3000


# ── 읽기 전용 지킴이 ─────────────────────────────────────────────────────────
# /api/ 아래 GET이 아닌 요청(페이지가 스스로 보내는 POST /api/ui/dirty — 진짜 패널의 '저장하지 않은 입력' 표시를 지운다 — 등)은 서버로
# 보내지 않고 브라우저 안에서 200으로 답한다.
OK_ANSWER = {"ok": True}
# 대화 모델 탭 '그래픽카드 메모리' 예상(POST /api/llm/vram-estimate — 계산만 하지만 POST라 서버로 보내지 않는다). {"ok": true}로 답하면
# '그래픽카드를 찾지 못해 예상할 수 없습니다'만 보여 평소 문장(예상 a / bGB — 여유 있음·부품별 합계·대략적인 값)이 검사에서 빠진다 —
# 카드 한 장의 예상(Core/hardware/vram_estimate.estimate_per_gpu 모양)으로 답한다.
VRAM_ESTIMATE = {
    "gpus": [{"gpu_id": 0, "gpu_name": "", "capacity_mb": 24576, "total_mb": 19374.1, "ratio": 0.788, "level": "ok",
              "items": {"llm": 16793.6, "tts": 1986.6, "emotion": 593.9, "asr": None}}],
    "notes": [], "notes_i18n": [],
}
WRITE_ANSWERS = {"/api/llm/vram-estimate": VRAM_ESTIMATE}


def api_path(url: str) -> str:
    """요청 주소 → 관리 서버 API 경로('/api/…' — 물음표 뒤는 뺀다). API가 아니면 ''."""
    path = urlsplit(url).path
    return path if path.startswith("/api/") else ""


def write_answer(method: str, url: str):
    """브라우저가 대신 줄 답 — /api/ 아래 GET이 아닌 요청이면 JSON 본문(WRITE_ANSWERS에 있으면 그 답, 아니면 {"ok": true}의 사본),
    아니면 None(GET·정적 파일은 그대로 보낸다)."""
    path = api_path(url)
    if not path or method.upper() == "GET":
        return None
    return copy.deepcopy(WRITE_ANSWERS.get(path, OK_ANSWER))


def deep_merge(base, patch):
    """base에 patch를 덧씌운 새 값 — 둘 다 dict면 키마다 재귀, 아니면 patch(목록·None 포함)가 이긴다. 입력은 바꾸지 않는다(깊은 복사)."""
    if isinstance(base, dict) and isinstance(patch, dict):
        out = copy.deepcopy(base)
        for key, value in patch.items():
            out[key] = deep_merge(out.get(key), value)
        return out
    return copy.deepcopy(patch)


# ── 가짜 상태(스펙 §9-1 — 서버를 바꾸지 않고 응답만 덧씌운다) ─────────────────
def _ui(name: str, text: str) -> dict:
    """서버 ui_value(name, ui_text(text))와 같은 두 칸 — 인자 없는 우리 문장(웹 tMsg가 번역 표에서 찾는다)."""
    return {name: text, f"{name}_i18n": {"tpl": text, "args": []}}


# 다운로드 줄 키 — tabs/library.js의 ESSENTIAL_KEYS·QAT_KEYS와 같은 순서(테스트가 대조한다)
ESSENTIAL_KEYS = ("LlamaCpp", "LlamaCppCuda", "GptSoVits", "Ffmpeg", "Emotion", "Asr", "Speaker")
MODEL_KEYS = ("Gemma4_e2b", "Gemma4_e4b", "Gemma4_12b", "Gemma4_26b_a4b", "Gemma4_31b")
DOWNLOADING_KEY = "Emotion"     # 받는 중 상태의 줄 — 감정 분석 모델(허깅페이스 저장소 — 파일마다 "받는 중 (i/n번째 파일)")

# 꺼진 서버(감독자 Core/manager/supervisor.py snapshot — 처음 켠 패널, 이 컴퓨터 모드라 llm_backend는 결정 전)
FIRST_RUN_STATUS = {"running": False, "overall": "stopped", "in": "stopped", "out": "stopped", "llm": "stopped",
                    "tts": "stopped", "asr": "stopped", "audio": "stopped", "error_hint": False, "diagnosis": None,
                    "provider_mode": "local", "llm_backend": {"active": None, "label": "", "reason": "", "reason_i18n": None}}
# 켜지지 못한 서버의 진단 — failure_diagnosis._FALLBACK(원인을 못 찾은 규칙 — 해결은 _ASK_FOR_HELP)의 Diagnosis.to_payload() + 보고 번호
# seq(supervisor._report_diagnosis). 문장은 서버 원문 그대로다(테스트가 대조한다 — 영어 화면은 같은 원문 키로 번역된다).
PROBLEM_DIAGNOSIS = {
    "code": "unknown",
    **_ui("summary", "원인을 자동으로 찾지 못했습니다"),
    **_ui("advice", "서버를 다시 켜 보세요. 계속되면 [진단 묶음 저장]으로 자료를 모아 문의하세요"),
    **_ui("detail", "'고급 설정 보기'를 켜고 기록·진단 탭의 서버 기록에서 마지막 오류 줄을 확인하세요"),
    "action": {"kind": "tab", "target": "logs", "key": ""},
    "evidence": [],
    "seq": 1,
}
# 오류 정리 뒤 상태 틀(supervisor._error_teardown_locked — 목소리·음성 인식을 켠 설정의 값)
PROBLEM_STATUS = {"running": False, "overall": "오류 발생", "in": "stopped", "out": "stopped", "llm": "error", "tts": "error",
                  "asr": "error", "audio": "error", "error_hint": True, "diagnosis": PROBLEM_DIAGNOSIS}
# 메인 서버가 꺼져 있을 때의 실행 정보(routes/system.py GET /api/server/runtime — 연결된 캐릭터 앱 없음)
STOPPED_RUNTIME = {"running": False, "clients": None, "client_list": [], "model": None, "context": None}

# 받지 않은 줄(download_jobs BaseJob.last의 첫 상태 + 설치 안 됨) — 받을 수 있는지(available·disabled)·크기(size_bytes)는 진짜 그대로
IDLE_ROW = {"running": False, "done": False, "error": None, "error_code": None, "tech": None, "tech_i18n": None, "pct": 0,
            "received": 0, "total": 0, "speed_bps": None, "eta_s": None, "status_text": "상태: 대기", "status_text_i18n": None,
            "installed": False}
# 받는 중인 줄(HfRepoJob._fetch_entries의 보고 — 상태 글은 서버 ui_fields 모양, 원문 tech는 받는 파일 이름)
DOWNLOADING_ROW = {"key": DOWNLOADING_KEY, "running": True, "done": False, "error": None, "error_code": None,
                   "tech": "model.onnx", "tech_i18n": None, "pct": 42, "received": 189792256, "total": 451936256,
                   "speed_bps": 12582912.0, "eta_s": 20.6, "status_text": "상태: 받는 중 (2/5번째 파일)",
                   "status_text_i18n": {"tpl": "상태: 받는 중 ({0}/{1}번째 파일)", "args": ["2", "5"]}, "installed": False}

# 처음 설치의 준비 점검(Core/manager/readiness.setup_check — NVIDIA 전용 엔진은 건너뛴 컴퓨터: 6개 중 0개)
FIRST_RUN_SETUP = {
    "essentials": {"ok": 0, "total": 6, "missing": ["LlamaCpp", "GptSoVits", "Ffmpeg", "Emotion", "Asr", "Speaker"]},
    "model": {"ok": False, "mode": "local", "name": None, "problem": "대화 모델을 고르지 않았습니다", "problem_i18n": None,
              "tech": None, "tech_i18n": None},
    "character": {"ok": False, "name": False, "concept": False},
    "ready": False,
}
# 처음 설치의 저장된 설정(GET /api/config의 config — 대화 모델·캐릭터 이름·컨셉이 비어 있다)
FIRST_RUN_CONFIG = {"config": {"LLM_PROVIDER_MODE": "local", "LOCATION": "", "LOCATION_MODEL": "", "MMPROJ_PATH": "",
                               "LORA_PATH": "", "CHARACTER_NAME": "", "CHARACTER_CONCEPT": ""}}

# 외부 서비스(API) 모드 — 서비스·모델·키 힌트(서버 secrets.mask 모양 '••••' + 끝 4자). 대화 모델 탭의 키 칸은 서비스별 힌트 표
# (API_KEY_HINTS — 계획 8)를 먼저 본다 — 그 서비스 칸도 덧씌운다(다른 서비스 칸은 진짜 그대로)
API_PRESET = "openai"
API_MODEL = "gpt-4.1-mini"
API_KEY_HINT = "••••abcd"
API_CONFIG = {"config": {"LLM_PROVIDER_MODE": "api", "API_PRESET": API_PRESET, "API_MODEL": API_MODEL,
                         "API_KEY_SET": True, "API_KEY_HINT": API_KEY_HINT, "API_KEY_HINTS": {API_PRESET: API_KEY_HINT}}}
# 상태 틀의 API 모드 칸(supervisor.snapshot provider_mode·_llm_backend_payload — 키가 있어 이유는 비어 있다)
API_STATUS = {"provider_mode": "api",
              "llm_backend": {"active": "api", "label": f"API · {API_PRESET} · {API_MODEL}",
                              "label_i18n": {"tpl": "API · {0} · {1}", "args": [API_PRESET, API_MODEL]},
                              "reason": "", "reason_i18n": None}}
# 준비 점검의 대화 모델 칸(readiness.model_readiness — 모델 ID와 키가 있는 API 모드)
API_SETUP = {"model": {"ok": True, "mode": "api", "name": API_MODEL, "problem": "", "problem_i18n": None,
                       "tech": None, "tech_i18n": None}}
# 사용량(routes/usage.py GET /api/usage — 단가가 있어 추정 금액이 있다: 홈 "외부 서비스 요금: 오늘 약 $0.42 · …")
API_USAGE = {"totals": {"calls": 120, "prompt_tokens": 900000, "completion_tokens": 40000},
             "cost": {"input_per_m": 0.4, "output_per_m": 1.6, "estimated_usd": 0.424}}


def _first_run_rows(real: dict) -> dict:
    """처음 설치의 /api/state 덧씌움 — 필수 파일·대화 모델 줄과 진짜 응답의 줄(캐릭터 말투 포함)을 모두 받지 않은 줄로."""
    keys = dict.fromkeys(ESSENTIAL_KEYS + MODEL_KEYS + tuple((real.get("downloads") or {}).keys()))
    return {"downloads": {key: {"key": key, **IDLE_ROW} for key in keys}}


def _downloading_setup(real: dict) -> dict:
    """받는 중의 준비 점검 덧씌움 — 받는 중인 파일은 아직 없으니 빠진 필수 파일에 더한다(진짜 점검의 수에 맞춘다)."""
    ess = real.get("essentials") or {}
    missing = list(dict.fromkeys(list(ess.get("missing") or []) + [DOWNLOADING_KEY]))
    total = max(int(ess.get("total") or 0), len(missing))
    return {"essentials": {"ok": total - len(missing), "total": total, "missing": missing}, "ready": False}


# 상태 표 — tabs: 돌 탭(None = 보이는 탭 전부), sidebar: 사이드바도 모으는가, status: 상태 틀에 덧씌울 값(GET /api/state의 status와
# 소켓 {"type": "status"} 틀 — None이면 그대로), get: GET 경로 → 덧씌울 dict 또는 함수(진짜 응답 → dict).
STATES = {
    "normal": {"tabs": None, "sidebar": True, "status": None, "get": {}},
    "first_run": {"tabs": ("monitoring", "llm", "library", "character"), "sidebar": False, "status": FIRST_RUN_STATUS,
                  "get": {"/api/state": _first_run_rows, "/api/setup-check": FIRST_RUN_SETUP, "/api/config": FIRST_RUN_CONFIG,
                          "/api/server/runtime": STOPPED_RUNTIME}},
    "problem": {"tabs": ("monitoring",), "sidebar": False, "status": PROBLEM_STATUS,
                "get": {"/api/server/runtime": STOPPED_RUNTIME}},
    "external": {"tabs": ("monitoring", "llm"), "sidebar": False, "status": API_STATUS,
                 "get": {"/api/config": API_CONFIG, "/api/setup-check": API_SETUP, "/api/usage": API_USAGE}},
    "downloading": {"tabs": ("library", "monitoring"), "sidebar": False, "status": None,
                    "get": {"/api/state": {"downloads": {DOWNLOADING_KEY: DOWNLOADING_ROW}},
                            "/api/setup-check": _downloading_setup}},
}


def fakes(state: str, path: str) -> bool:
    """그 상태가 GET 응답 path에 덧씌울 것이 있는가 — 있으면 진짜 응답을 받아(route.fetch) 덧씌우고, 없으면 그대로 보낸다."""
    spec = STATES[state]
    return path in spec["get"] or (path == "/api/state" and spec["status"] is not None)


def get_patch(state: str, path: str, real=None):
    """그 상태가 GET 응답 path에 덧씌울 dict(없으면 None) — 표의 값이 함수면 진짜 응답으로 만든다. /api/state에는 상태 틀(status)도 넣는다."""
    spec = STATES[state]
    patch = spec["get"].get(path)
    if callable(patch):
        patch = patch(real if isinstance(real, dict) else {})
    if path == "/api/state" and spec["status"] is not None:
        patch = deep_merge(patch or {}, {"status": spec["status"]})
    return copy.deepcopy(patch)


def fake_json(state: str, path: str, real: dict) -> dict:
    """진짜 GET 응답 위에 그 상태의 값을 덧씌운 새 응답 — 덧씌우지 않은 칸은 진짜 그대로(입력은 바꾸지 않는다)."""
    patch = get_patch(state, path, real)
    return deep_merge(real, patch) if patch is not None else copy.deepcopy(real)


def ws_frame(state: str, message):
    """서버 → 페이지 소켓 글 하나 — 상태 틀을 바꾸는 상태면 {"type": "status"} 글의 payload에 그 상태의 status를 덧씌운 JSON, 나머지
    (다른 종류·JSON이 아닌 글·바이트)는 그대로."""
    status = STATES[state]["status"]
    if status is None or not isinstance(message, str):
        return message
    try:
        frame = json.loads(message)
    except ValueError:
        return message
    if not isinstance(frame, dict) or frame.get("type") != "status":
        return message
    payload = frame.get("payload") if isinstance(frame.get("payload"), dict) else {}
    return json.dumps({**frame, "payload": deep_merge(payload, status)}, ensure_ascii=False)


def where_name(state: str, tab: str | None = None, sub: str | None = None) -> str:
    """모은 자리 이름 — 'sidebar'·'tab/<탭>'·'tab/<탭>/<하위>', 가짜 상태면 앞에 '<상태>/'."""
    where = "sidebar" if tab is None else f"tab/{tab}" + (f"/{sub}" if sub else "")
    return where if state == "normal" else f"{state}/{where}"


# ── 모은 글 ──────────────────────────────────────────────────────────────────
def page_url(base_url: str, lang: str, view: str = "simple") -> str:
    """검사할 관리 패널 주소 — 그 창에서만 쓰는 보기·언어 옵션을 붙인다(저장되지 않는다)."""
    if lang not in LANGS:
        raise ValueError(f"lang must be one of {LANGS}: {lang!r}")
    if view not in VIEWS:
        raise ValueError(f"view must be one of {VIEWS}: {view!r}")
    return base_url.rstrip("/") + "/?" + urlencode({"view": view, "lang": lang})


def to_items(where: str, lang: str, texts) -> list:
    """모은 글 목록 → 검사기 입력 항목. 같은 자리의 같은 글은 한 번만(처음 순서 유지), 빈 글은 뺀다."""
    seen = set()
    items = []
    for text in texts:
        text = (text or "").strip()
        if not text or text in seen:
            continue
        seen.add(text)
        items.append({"lang": lang, "where": where, "text": text})
    return items


class CollectError(RuntimeError):
    """수집 자체를 믿을 수 없을 때 — 검사 결과(1)와 섞이지 않게 종료 코드 2로 끝낸다."""


def _gathered(where: str, lang: str, texts) -> list:
    """to_items + 한 자리에서 한 글자도 못 모았으면 실패(선택자가 빗나갔거나 탭이 열리지 않은 것 — 조용한 통과 방지)."""
    items = to_items(where, lang, texts)
    if not items:
        raise CollectError(f"[{lang}] {where}: 모은 글이 0개 — 선택자가 빗나갔거나 탭이 열리지 않았습니다")
    return items


@dataclass
class Collected:
    """collect() 결과 — 모은 글(검사기 입력), 서버로 보내지 않고 브라우저가 답한 쓰기 요청("메서드 경로"), 뜬 브라우저 기본 창("종류: 글")."""
    items: list = field(default_factory=list)
    writes: list = field(default_factory=list)
    dialogs: list = field(default_factory=list)


def write_kinds(writes) -> str:
    """쓰기 요청 목록 → "POST /api/ui/dirty 3 · POST /api/llm/vram-estimate 2"(많은 것부터, 같으면 이름 순). 없으면 ""."""
    counts = Counter(writes)
    return " · ".join(f"{name} {n}" for name, n in sorted(counts.items(), key=lambda kv: (-kv[1], kv[0])))


def summary_line(got: Collected, out) -> str:
    """명령줄 한 줄 요약 — 모은 글 수·저장한 곳, 브라우저가 대신 답한 쓰기 요청 수(종류별), 브라우저 기본 창 수(0이어야 한다)."""
    kinds = write_kinds(got.writes)
    return (f"모은 글 {len(got.items)}개 → {out} · 서버로 보내지 않고 브라우저가 답한 쓰기 요청 {len(got.writes)}건"
            + (f"({kinds})" if kinds else "") + f" · 브라우저 기본 창 {len(got.dialogs)}개")


# ── 브라우저 ─────────────────────────────────────────────────────────────────
def _on_dialog(dialog, got: Collected) -> None:
    """브라우저 기본 창(confirm·alert·prompt·beforeunload) — 세고 닫는다(0이어야 한다). 떠날 때 경고(beforeunload)만 받아들인다 — 닫으면
    이동이 막히고, 받아들여도 저장하는 일은 없다."""
    got.dialogs.append(f"{dialog.type}: {dialog.message[:80]}")
    if dialog.type == "beforeunload":
        dialog.accept()
    else:
        dialog.dismiss()


def _answer(route, state: str, got: Collected) -> None:
    """/api 요청 하나 — 쓰기는 브라우저 안에서 답하고(write_answer, 서버에 닿지 않는다), 가짜 상태가 덧씌울 GET은 진짜 응답을 받아
    덧씌워 답하고(fake_json — 실패 응답·JSON 아닌 응답은 그대로, 받지 못하면 끊는다), 나머지는 그대로 서버로."""
    request = route.request
    answer = write_answer(request.method, request.url)
    if answer is not None:
        got.writes.append(f"{request.method} {api_path(request.url)}")
        route.fulfill(status=200, content_type="application/json", body=json.dumps(answer, ensure_ascii=False))
        return
    path = api_path(request.url)
    if not path or not fakes(state, path):
        route.continue_()
        return
    try:
        response = route.fetch()
    except Exception:  # noqa: BLE001 — 서버에 닿지 못했다: 페이지가 연결 실패로 보게 끊는다(수집은 부팅 실패·0개 수집으로 드러난다)
        route.abort()
        return
    try:
        real = response.json()
    except ValueError:
        real = None
    if response.status != 200 or not isinstance(real, dict):
        route.fulfill(response=response)
        return
    route.fulfill(status=200, content_type="application/json",
                  body=json.dumps(fake_json(state, path, real), ensure_ascii=False))


def _relay(ws, state: str, got: Collected) -> None:
    """관리 서버 /ws(그 서버는 보내기만 한다 — Core/manager/app.py ws_endpoint) — 진짜 서버에 이어 서버 → 페이지 글은 ws_frame을 거쳐
    넘기고, 페이지 → 서버 글은 넘기지 않는다(쓰기로 센다)."""
    server = ws.connect_to_server()
    server.on_message(lambda message: ws.send(ws_frame(state, message)))
    ws.on_message(lambda message: got.writes.append("WS /ws"))


def _settle(page, pending: set, wait_ms: int) -> None:
    """클릭·부팅 뒤 — wait_ms 기다리고, 아직 답을 기다리는 /api 요청이 있으면 끝날 때까지(최대 SETTLE_MAX_MS) 조금씩 더 기다린다."""
    page.wait_for_timeout(wait_ms)
    waited = 0
    while pending and waited < SETTLE_MAX_MS:
        page.wait_for_timeout(SETTLE_STEP_MS)
        waited += SETTLE_STEP_MS


def _gather_view(page, state: str, lang: str, tab: str, sub: str | None = None) -> list:
    """지금 보이는 탭 구역 하나 — 기본 접기를 펼친 뒤 글을 모은다(where_name)."""
    section = f"#tab-{tab}"
    page.evaluate(OPEN_FOLDS_JS, section)
    return _gathered(where_name(state, tab, sub), lang, page.evaluate(VISIBLE_TEXTS_JS, section))


def _collect_spot(browser, base_url: str, state: str, lang: str, wait_ms: int, got: Collected) -> list:
    """한 상태·한 언어 — 새 브라우저 문맥에서 지킴이(읽기 전용·가짜 상태·기본 창 세기)를 건 뒤 열고, 그 상태의 자리를 돌며 모은다."""
    spec = STATES[state]
    context = browser.new_context(viewport={"width": 1440, "height": 960})
    try:
        page = context.new_page()
        pending = set()    # 답을 기다리는 /api 요청
        page.on("dialog", lambda dialog: _on_dialog(dialog, got))
        page.on("request", lambda request: pending.add(request) if api_path(request.url) else None)
        page.on("requestfinished", lambda request: pending.discard(request))
        page.on("requestfailed", lambda request: pending.discard(request))
        page.route("**/api/**", lambda route: _answer(route, state, got))
        page.route_web_socket("**/ws", lambda ws: _relay(ws, state, got))
        page.goto(page_url(base_url, lang), wait_until="networkidle")
        page.wait_for_function(BOOTED_JS)
        _settle(page, pending, wait_ms)
        items = []
        if spec["sidebar"]:
            items += _gathered(where_name(state), lang, page.evaluate(VISIBLE_TEXTS_JS, "#sidebar"))
        visible = page.evaluate(VISIBLE_TABS_JS)
        tabs = list(visible) if spec["tabs"] is None else list(spec["tabs"])
        missing = [tab for tab in tabs if tab not in visible]
        if not tabs or missing:
            raise CollectError(f"[{lang}] {state}: 보이는 사이드바 탭이 없거나 빠졌습니다 — {missing or '0개'}")
        for tab in tabs:
            page.click(f'#sidebar .nav-btn[data-tab="{tab}"]')
            _settle(page, pending, wait_ms)
            items += _gather_view(page, state, lang, tab)
            for sub, button in SUB_VIEWS.get(tab, ()):
                page.click(button)
                _settle(page, pending, wait_ms)
                items += _gather_view(page, state, lang, tab, sub)
            if tab in SUB_VIEW_HOME:
                page.click(SUB_VIEW_HOME[tab])     # 첫 하위 화면으로 되돌려 둔다
        return items
    finally:
        context.close()


def collect(base_url: str, langs=LANGS, states=STATE_NAMES, wait_ms: int = 700) -> Collected:
    """playwright로 상태·언어마다 기본 화면을 돌며 글을 모은다 — 서버는 바꾸지 않는다(쓰기 요청은 브라우저가 답하고 센다, 기본 창도 센다)."""
    unknown = [s for s in states if s not in STATES]
    if unknown:
        raise ValueError(f"state must be one of {STATE_NAMES}: {unknown}")
    from playwright.sync_api import sync_playwright

    got = Collected()
    with sync_playwright() as p:
        browser = p.chromium.launch()
        try:
            for state in states:
                for lang in langs:
                    got.items += _collect_spot(browser, base_url, state, lang, wait_ms, got)
        finally:
            browser.close()
    return got


def main(argv=None) -> int:
    """명령줄 — 모아서 저장하고(--no-check가 아니면) 검사한다. 검사기의 종료 코드(0/1/2)를 그대로 돌려주고, 수집 자체가 실패했거나 브라우저
    기본 창이 떴으면 저장 없이 2."""
    import check_simple_view      # 같은 폴더 — 스크립트로 실행하면 이 폴더가 sys.path 맨 앞이다
    check_simple_view._utf8_stdout()      # 윈도우 콘솔(cp949)에서 --help·한국어 출력이 멈추지 않게 — parse_args보다 먼저
    parser = argparse.ArgumentParser(description="관리 패널 기본 화면 글 모으기 + 금지어 검사 — 스펙 2026-10-13 control-panel-ui §9-1")
    parser.add_argument("--base-url", default=DEFAULT_BASE_URL,
                        help="관리 서버 주소 — 따로 띄운 scripts/docs/run_manager.py(쓰고 있는 관리 패널(3990)과 다른 포트)")
    parser.add_argument("--lang", choices=LANGS, action="append", help="모을 언어(여러 번 줄 수 있다, 기본 ko·en 둘 다)")
    parser.add_argument("--state", choices=STATE_NAMES, action="append",
                        help="모을 상태(여러 번 줄 수 있다, 기본 다섯 모두 — normal·first_run·problem·external·downloading)")
    parser.add_argument("--out", required=True, help="모은 글을 저장할 JSON 파일")
    parser.add_argument("--no-check", action="store_true", help="모으기만 하고 검사는 하지 않는다")
    args = parser.parse_args(argv)
    langs = tuple(dict.fromkeys(args.lang or LANGS))
    states = tuple(dict.fromkeys(args.state or STATE_NAMES))
    try:
        got = collect(args.base_url, langs, states)
    except Exception as e:  # noqa: BLE001 — playwright 오류·시간 초과·수집 가드 모두 '검사 못 함'
        print(f"수집 실패 ({type(e).__name__}): {(str(e).splitlines() or [''])[0]}")
        return 2
    if got.dialogs:
        print(f"수집 실패 — 브라우저 기본 창 {len(got.dialogs)}개가 떴습니다(서버로 보내지 않고 브라우저가 답한 쓰기 요청 "
              f"{len(got.writes)}건): {got.dialogs[0]}")
        return 2
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(got.items, ensure_ascii=False, indent=1), encoding="utf-8")
    print(summary_line(got, out))
    if args.no_check:
        return 0
    return check_simple_view.main([str(out)])


if __name__ == "__main__":
    raise SystemExit(main())
```


- [ ] **Step 4: 테스트가 통과하는지 확인**

Run(저장소 루트): `$PY -m pytest scripts/ui -q -p no:cacheprovider`
Expected: PASS — `146 passed, 2 skipped`(`test_collect_panel.py` 46 + 2 건너뜀)

자체 점검: playwright 없이 명령줄이 깨끗이 끝나는지 — `$PY scripts/ui/collect_panel.py --out <스크래치 폴더>/c.json` → `수집 실패 (ModuleNotFoundError): No module named 'playwright'`, 종료 코드 2, 파일을 쓰지 않는다. 실제 서버에 대고 돌리는 것은 Task 14.

- [ ] **Step 5: 커밋**

```bash
git add scripts/ui/collect_panel.py scripts/ui/test_collect_panel.py
git commit -m "feat(tools): 수집기 완성(스펙 §9-1) — GET이 아닌 /api 요청은 브라우저 안에서 답해 서버에 닿지 않고(소켓도 서버→페이지만), 상태 다섯(평소·처음 설치·문제 발생·외부 서비스·받는 중)을 진짜 응답 위에 덧씌우고, 다운로드 하위 화면·기본 접기·고르지 않은 선택지까지 모은다, 브라우저 기본 창이 뜨면 2, 기본 주소는 확인용 3986

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 13: 도구 — 저장소 안 브라우저 점검: 패널 안 창과 저장 방식(`scripts/ui/check_panel_behavior.py`)

6·7단계 검토는 창 부품과 저장 방식의 동작을 스크래치의 일회용 스모크로 확인했다 — 저장소에 남지 않아 다음 수정이 같은 틈을 다시 열어도 잡을 수 없었다(6단계 검토 후속 "저장소 안 브라우저 점검 스크립트(scripts/ui/ — 창 부품·두 번 누르기·모달 Esc·keypress·다시 보기)", 6단계 최종 검토 "파일 고르기 두 번 누르기·누르고 있는 Enter, 역순으로 겹친 창 뒤 포커스", 6단계 검토의 '맹목 갱신' 위험 — 소스 줄을 고정하는 테스트마다 브라우저 시나리오 짝). 수집기처럼 따로 띄운 확인용 관리 서버에 대고 돌리는 새 점검기를 만든다. 검사 일곱(`--check NAME`, 기본 전부, 표 순서):

1. `dialog_double_click` — 두 번 묻는 창(둘째 창은 줄 맨 앞 `followUp`)의 하는 일 버튼을 두 번 누르면(playwright 두 번 누르기·사람 손 120ms 간격) 둘째 누름이 막 뜬 둘째 창에 답하지 않고 Esc가 그 창을 취소한다. 한 번씩 누르기·키보드(Enter·Space)는 두 창 모두 답한다. 1280×860·1024×768.
2. `dialog_esc_over_modal` — 미리보기 창(`modal.js`) 위에 뜬 확인 창: 첫 Esc는 확인 창만(답 false, 포커스는 아래 창 안), 둘째 Esc가 아래 창을 닫는다. 포커스는 body로 떨어지지 않는다.
3. `dialog_opening_enter` — 입력 칸의 keydown Enter가 연 창(보통·위험)은 따라오는 keypress로 버튼이 눌리지 않는다. 첫 포커스는 보통 창이면 하는 일 버튼, 위험한 창이면 [취소], 새로 누른 Enter는 그 버튼을 누른다.
4. `dialog_reverse_stacking` — 버튼 A가 연 창 안의 버튼 B가 연 확인 창: 첫 Esc 뒤 포커스는 B, 둘째 Esc 뒤 A, 어느 단계에서도 body가 아니다.
5. `filepicker_double_click_and_held_enter` — 파일 고르기(가짜 `GET /api/browse` 목록): 창 안에서 폴더 줄을 두 번 누르면 그 폴더를 한 번만 연다(파일은 고르지 않는다), 파일 줄에서 Enter를 누르고 있으면 그 파일을 한 번만 고르고 창은 한 번 닫히며 포커스는 연 버튼 — 반복이 연 버튼을 다시 눌러 창을 또 열지 않는다(Task 9의 `holdEnterRepeats`가 막는다 — Task 9 전 코드에서는 이 줄이 실패한다).
6. `apply_blocked_when_nothing_changed` — 부팅 뒤 바뀐 것이 없으면 [설정 적용]은 `aria-disabled="true"`·풍선은 바뀐 설정이 없다고 말하고, Enter·마우스로 눌러도 `PUT /api/config`가 없고 창도 없으며 포커스는 버튼에 남는다(한국어·영어 — 풍선 둘 중 하나: 홈에 [다시 시작]이 보이는지에 따라).
7. `leave_tab_asks_for_unsaved_input` — 캐릭터 탭 '프로필 이름' 칸에 가짜 글을 적으면 탭 버튼에 점, 홈 탭 버튼을 누르면 "저장하지 않은 입력을 두고 다른 탭으로 갈까요?"(목록 "저장하지 않은 것: 캐릭터 탭에 적던 프로필 이름", [이 탭에 머물기]·[다른 탭으로 가기]), 머물면 탭·글이 그대로, 칸을 비우면 점이 사라지고 저장 요청은 없다(한국어·영어).

서버와 데이터는 바꾸지 않는다 — GET이 아닌 `/api/` 요청은 모두 브라우저 안에서 가짜로 답하고(결과 JSON의 `answered`), 파일 고르기 목록은 늘 가짜다. 시험용 버튼·입력 칸은 지금 탭 구역 맨 앞에 잠깐 끼워 넣는다(id `pb-`, 페이지를 새로 읽으면 사라진다 — 패널 모듈 `/js/dialog.js`·`/js/modal.js`·`/js/filepicker.js`를 같은 주소로 import해 패널과 같은 것을 쓴다). 브라우저 기본 창은 떠날 때 경고 말고는 실패. 결과 JSON(`.superpowers/` 아래) `{"checks", "passes", "failures", "answered", "native", "page_errors"}`, 종료 코드 0 통과·1 실패한 확인·2 검사를 못 했다(모르는 이름·브라우저 없음·검사 도중 오류). 판정 도우미는 순수 함수이고 playwright는 `run_checks()` 안에서만 import한다(테스트가 AST로 본다). 확인에 쓰는 화면 글(한국어·영어)은 테스트가 `main.js`·`profiles.js`·`en.json`과 대조하고, 기대는 id·함수는 웹 코드에 있는지 본다.

**Files:**
- Create: `scripts/ui/check_panel_behavior.py`
- Test: `scripts/ui/test_check_panel_behavior.py` (새)

- [ ] **Step 1: 실패하는 테스트 작성(새 파일)**

```python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/test_check_panel_behavior.py
# 관리 패널 동작 검사의 순수 함수 테스트 — 검사 표, 요청 답하기(GET이 아닌 /api/는 가짜·GET은 그대로·/api 밖은 그대로), 종료 코드,
# --check 고르기, main(가짜 실행기로 JSON 쓰기), 주소, 요청·기본 창 처리(가짜 route·dialog), 검사가 기대는 웹 코드의 id·함수·화면 글
# (웹 파일을 저장소에서 직접 읽는다), playwright 지연 import, 끼워 넣는 JS의 괄호 짝.
# 실행: (저장소 루트, conda ProjectLucia 환경의 파이썬) python -m pytest scripts/ui -q
# EN: Pure tests for the control-panel behaviour checks (check table, request answering, exit codes, --check selection, main with a
#     fake runner, page URL, route/dialog handling with stub objects, the web ids/functions/strings the checks rely on, the lazy
#     playwright import and bracket balance of the injected JS). No playwright needed.
# ──────────────────────────────────────────────────────────────────────────────
import ast
import json
import re
from pathlib import Path

import pytest

import check_panel_behavior as cpb

REPO = Path(__file__).resolve().parents[2]
WEB = REPO / "OpenMascotAI_Server" / "Ui" / "web"
BASE = "http://127.0.0.1:3986"
SEVEN = ["dialog_double_click", "dialog_esc_over_modal", "dialog_opening_enter", "dialog_reverse_stacking",
         "filepicker_double_click_and_held_enter", "apply_blocked_when_nothing_changed", "leave_tab_asks_for_unsaved_input"]


def web(rel: str) -> str:
    return (WEB / rel).read_text(encoding="utf-8")


# ── 검사 표 ──────────────────────────────────────────────────────────────────
def test_check_table_has_the_seven_checks_in_order():
    assert list(cpb.CHECKS) == SEVEN
    for name, fn in cpb.CHECKS.items():
        assert callable(fn), name
        assert fn.__doc__ and fn.__doc__.strip(), f"{name}: 설명(docstring) 없음"


# ── 요청 답하기(decide) ───────────────────────────────────────────────────────
@pytest.mark.parametrize("method", ["POST", "PUT", "DELETE", "PATCH", "post"])
def test_non_get_api_requests_are_answered_in_the_browser(method):
    action, key, status, body = cpb.decide(method, f"{BASE}/api/ui/dirty?x=1")
    assert (action, key, status, body) == ("answer", f"{method.upper()} /api/ui/dirty", 200, {"ok": True})
    body["ok"] = False                      # 돌려준 몸체를 고쳐도 기본 답은 그대로
    assert cpb.DEFAULT_ANSWER == {"ok": True}


def test_check_fakes_answer_their_paths():
    fakes = {"PUT /api/config": {"ok": True, "restarted": False},
             "POST /api/server/restart": (503, {"detail": "busy"}),
             "GET /api/setup-check": lambda q: {"seen": q}}
    assert cpb.decide("PUT", f"{BASE}/api/config?defer_restart=1", fakes) == \
        ("answer", "PUT /api/config", 200, {"ok": True, "restarted": False})
    assert cpb.decide("POST", f"{BASE}/api/server/restart", fakes) == ("answer", "POST /api/server/restart", 503, {"detail": "busy"})
    assert cpb.decide("GET", f"{BASE}/api/setup-check?a=1&b=", fakes) == \
        ("answer", "GET /api/setup-check", 200, {"seen": {"a": "1", "b": ""}})


def test_gets_pass_through_unless_faked():
    assert cpb.decide("GET", f"{BASE}/api/state") == ("pass", "GET /api/state", None, None)
    assert cpb.decide("GET", f"{BASE}/api/config")[0] == "pass"
    assert cpb.decide("GET", f"{BASE}/api/config", {"GET /api/config": {"config": {}}})[0] == "answer"


def test_the_file_browser_listing_is_always_fake():
    # 사용자 디스크를 나열하지 않는다 — 검사가 가짜 답을 주지 않아도 GET /api/browse는 서버로 가지 않는다
    for url in (f"{BASE}/api/browse", f"{BASE}/api/browse?dir=C%3A%5C", f"{BASE}/api/browse?dir=D%3A%5CMusic&exts=.wav"):
        assert cpb.decide("GET", url)[0] == "answer", url
    assert cpb.decide("GET", f"{BASE}/api/browse?dir=D%3A%5CMusic")[2] == 404


@pytest.mark.parametrize("method, path", [("GET", "/"), ("GET", "/?view=simple&lang=ko"), ("GET", "/js/main.js"),
                                          ("GET", "/i18n/en.json"), ("POST", "/ws"), ("POST", "/apix/save")])
def test_requests_outside_api_pass_through(method, path):
    assert cpb.decide(method, BASE + path)[0] == "pass"


def test_fake_browse_tree():
    sep = chr(92)
    assert cpb.FAKE_HOME == "C:" + sep + "Fake"
    assert cpb.FAKE_FOLDER == cpb.FAKE_HOME + sep + "alpha"
    assert cpb.FAKE_FILE == cpb.FAKE_HOME + sep + "voice.wav"
    top = cpb.fake_browse({})
    assert top["home"] == cpb.FAKE_HOME and top["roots"] == ["C:" + sep] and top["sep"] == sep
    home = cpb.fake_browse({"dir": cpb.FAKE_HOME, "exts": ".wav"})
    assert [d["name"] for d in home["dirs"]] == ["alpha"]
    assert [f["name"] for f in home["files"]][0] == "voice.wav"
    assert home["path"] + sep + home["dirs"][0]["name"] == cpb.FAKE_FOLDER
    assert [f["name"] for f in cpb.fake_browse({"dir": cpb.FAKE_FOLDER})["files"]] == ["inner.wav"]
    status, body = cpb.fake_browse({"dir": "D:" + sep})
    assert status == 404 and body["detail"]


# ── 종료 코드·검사 고르기 ──────────────────────────────────────────────────────
def result(checks, failures=()):
    out = cpb.new_result()
    out["checks"] = dict(checks)
    out["failures"] = list(failures)
    return out


def test_exit_codes():
    assert cpb.exit_code(result({"a": "ok", "b": "ok"})) == 0
    assert cpb.exit_code(result({"a": "ok"}, ["a: 저장하지 않는다 — 'PUT'"])) == 1
    assert cpb.exit_code(result({"a": "ok", "b": "error: TimeoutError: …"})) == 2
    assert cpb.exit_code(result({"b": "error: TimeoutError: …"}, ["a: x"])) == 2     # 못 한 검사가 있으면 통과·실패를 말할 수 없다
    assert cpb.exit_code(result({})) == 2                                              # 돈 검사가 없다


def test_select_checks():
    assert cpb.select_checks(None) == SEVEN
    assert cpb.select_checks([]) == SEVEN
    assert cpb.select_checks(["leave_tab_asks_for_unsaved_input", "dialog_double_click", "dialog_double_click"]) == \
        ["dialog_double_click", "leave_tab_asks_for_unsaved_input"]                    # 표 순서, 겹치면 한 번
    with pytest.raises(ValueError, match="no_such_check"):
        cpb.select_checks(["dialog_double_click", "no_such_check"])


# ── main ─────────────────────────────────────────────────────────────────────
def test_main_rejects_unknown_check_names_with_2(tmp_path, monkeypatch):
    def runner(base_url, names):
        raise AssertionError("모르는 이름이면 돌리지 않는다")
    monkeypatch.setattr(cpb, "run_checks", runner)
    out = tmp_path / "r.json"
    assert cpb.main(["--out", str(out), "--check", "dialog_double_click", "--check", "nope"]) == 2
    assert not out.exists()


@pytest.mark.parametrize("statuses, failures, code", [({"apply_blocked_when_nothing_changed": "ok"}, [], 0),
                                                      ({"apply_blocked_when_nothing_changed": "ok"}, ["x: 실패"], 1),
                                                      ({"apply_blocked_when_nothing_changed": "error: TimeoutError: t"}, [], 2)])
def test_main_writes_the_result_json_and_returns_the_code(tmp_path, monkeypatch, statuses, failures, code):
    calls = []

    def runner(base_url, names):
        calls.append((base_url, list(names)))
        out = result(statuses, failures)
        out["answered"] = ["apply_blocked_when_nothing_changed: POST /api/ui/dirty"]
        return out
    monkeypatch.setattr(cpb, "run_checks", runner)
    out = tmp_path / "audit" / "after-8-behavior.json"
    argv = ["--base-url", "http://127.0.0.1:3999", "--out", str(out), "--check", "apply_blocked_when_nothing_changed"]
    assert cpb.main(argv) == code
    assert calls == [("http://127.0.0.1:3999", ["apply_blocked_when_nothing_changed"])]
    data = json.loads(out.read_text(encoding="utf-8"))
    assert set(data) == {"checks", "passes", "failures", "answered", "native", "page_errors"}
    assert data["checks"] == statuses and data["failures"] == failures


def test_main_runs_every_check_by_default(tmp_path, monkeypatch):
    calls = []
    monkeypatch.setattr(cpb, "run_checks", lambda base_url, names: calls.append((base_url, list(names))) or result({n: "ok" for n in names}))
    assert cpb.main(["--out", str(tmp_path / "r.json")]) == 0
    assert calls == [(cpb.DEFAULT_BASE_URL, SEVEN)]


def test_main_returns_2_without_writing_when_the_browser_cannot_start(tmp_path, monkeypatch):
    def runner(base_url, names):
        raise RuntimeError("Executable doesn't exist" + chr(10) + "둘째 줄")
    monkeypatch.setattr(cpb, "run_checks", runner)
    out = tmp_path / "r.json"
    assert cpb.main(["--out", str(out)]) == 2
    assert not out.exists()


def test_page_url_is_the_simple_view_with_a_language():
    assert cpb.page_url("http://127.0.0.1:3986/", "ko") == "http://127.0.0.1:3986/?view=simple&lang=ko"
    assert cpb.page_url("http://127.0.0.1:3986", "en") == "http://127.0.0.1:3986/?view=simple&lang=en"
    assert cpb.page_url(BASE) == BASE + "/?view=simple&lang=ko"
    with pytest.raises(ValueError):
        cpb.page_url(BASE, "jp")


# ── 요청·기본 창 처리(Session — 가짜 route·dialog) ─────────────────────────────
class StubRequest:
    def __init__(self, method, url):
        self.method, self.url = method, url


class StubRoute:
    def __init__(self, method, url):
        self.request = StubRequest(method, url)
        self.calls = []

    def continue_(self):
        self.calls.append(("continue",))

    def fulfill(self, status, content_type, body):
        self.calls.append(("fulfill", status, content_type, json.loads(body)))

    def abort(self):
        self.calls.append(("abort",))


class StubDialog:
    def __init__(self, kind, message=""):
        self.type, self.message, self.calls = kind, message, []

    def accept(self):
        self.calls.append("accept")

    def dismiss(self):
        self.calls.append("dismiss")


def test_session_answers_writes_and_lets_gets_through():
    s = cpb.Session(BASE + "/")
    s.check = "apply_blocked_when_nothing_changed"
    s.fakes = {"PUT /api/config": (500, {"detail": "boom"})}
    routes = [StubRoute("PUT", f"{BASE}/api/config?defer_restart=1"), StubRoute("POST", f"{BASE}/api/ui/dirty"),
              StubRoute("GET", f"{BASE}/api/state"), StubRoute("GET", f"{BASE}/api/browse?dir=D%3A%5C")]
    for route in routes:
        s.handle_route(route)
    assert routes[0].calls == [("fulfill", 500, "application/json", {"detail": "boom"})]
    assert routes[1].calls == [("fulfill", 200, "application/json", {"ok": True})]
    assert routes[2].calls == [("continue",)]
    assert routes[3].calls[0][:2] == ("fulfill", 404)
    assert s.answered == ["PUT /api/config", "POST /api/ui/dirty"]
    assert s.result["answered"] == ["apply_blocked_when_nothing_changed: PUT /api/config",
                                    "apply_blocked_when_nothing_changed: POST /api/ui/dirty"]
    assert s.writes_since(0) == ["PUT /api/config"] and s.since(1) == ["POST /api/ui/dirty"]
    assert [(m, p) for m, p, _ in s.seen] == [("PUT", "/api/config"), ("POST", "/api/ui/dirty"), ("GET", "/api/state"),
                                              ("GET", "/api/browse")]
    assert s.seen[3][2] == {"dir": "D:" + chr(92)}


def test_session_aborts_when_a_fake_answer_breaks():
    s = cpb.Session(BASE)
    s.check = "dialog_double_click"
    s.fakes = {"POST /api/broken": lambda q: 1 / 0}
    route = StubRoute("POST", f"{BASE}/api/broken")
    s.handle_route(route)
    assert route.calls == [("abort",)]                   # 서버로 보내지 않는다
    assert len(s.result["failures"]) == 1 and s.answered == []


def test_session_native_dialogs():
    s = cpb.Session(BASE)
    s.check = "leave_tab_asks_for_unsaved_input"
    leave, alert = StubDialog("beforeunload"), StubDialog("alert", "저장했습니다")
    s.on_dialog(leave)
    s.on_dialog(alert)
    assert leave.calls == ["accept"] and alert.calls == ["dismiss"]
    assert s.result["native"] == ["leave_tab_asks_for_unsaved_input: beforeunload: ",
                                  "leave_tab_asks_for_unsaved_input: alert: 저장했습니다"]
    assert len(s.result["failures"]) == 1 and "alert" in s.result["failures"][0]


def test_session_run_marks_ok_and_errors(monkeypatch):
    def fine(sess):
        sess.expect("맞다", True)
        sess.expect("틀렸다", False, {"got": 1})

    def broken(sess):
        raise RuntimeError("화면에 없습니다" + chr(10) + "둘째 줄")
    monkeypatch.setitem(cpb.CHECKS, "pb_fine", fine)
    monkeypatch.setitem(cpb.CHECKS, "pb_broken", broken)
    s = cpb.Session(BASE)
    s.run("pb_fine")
    s.run("pb_broken")
    assert s.result["checks"] == {"pb_fine": "ok", "pb_broken": "error: RuntimeError: 화면에 없습니다"}
    assert s.result["passes"] == ["pb_fine: 맞다"]
    assert s.result["failures"] == ["pb_fine: 틀렸다 — {'got': 1}"]
    assert s.check == "" and s.fakes == {}
    assert cpb.exit_code(s.result) == 2


# ── 검사가 기대는 웹 코드(id·함수·화면 글) ─────────────────────────────────────
@pytest.mark.parametrize("rel, needles", [
    ("index.html", [f'id="{cpb.APPLY_ID}"', 'id="dialog-root"', 'id="modal-root"', 'id="content"', 'id="sidebar"', 'class="tab',
                    'data-tab="monitoring"', 'data-tab="character"', 'data-tab="sql"', 'class="nav-btn']),
    ("js/dialog.js", ["export function confirmDialog", 'id="dialog-title"', 'id="dialog-body"', 'class="dialog-cancel"',
                      'class="dialog-confirm"', '"dialog-sr"', "spec.followUp", "e.detail > 1", "e.repeat"]),
    ("js/modal.js", ["export function openModal", 'class="modal"', 'e.key === "Escape"', "dialogIsOpen()"]),
    ("js/filepicker.js", ["export function pickFile", 'id="fp-path"', 'id="fp-list"', '"fp-dir"', '"fp-file"', "/api/browse",
                          'addEventListener("dblclick"', "e.repeat"]),
    ("js/panel_window.js", ["export function focusBack", "export function freshPress"]),
    ("js/tabs/character/profiles.js", [f'id="{cpb.PROFILE_NAME_ID}"', 'unsaved.register("character"']),
    ("js/unsaved.js", ["export function register", "export function names"]),
    ("js/main.js", ['classList.toggle("unsaved"', "setBlocked(btn, !busy && !isDirty)", '"/api/config"', '"/api/ui/dirty"',
                    "async function leaveTabTo"]),
    ("js/busy.js", ['setAttribute("aria-disabled", "true")']),
])
def test_web_code_has_what_the_checks_use(rel, needles):
    text = web(rel)
    missing = [n for n in needles if n not in text]
    assert missing == [], f"{rel}: {missing}"


def test_injected_scripts_import_existing_panel_modules():
    js = "".join(getattr(cpb, name) for name in dir(cpb) if name.endswith("_JS"))
    paths = sorted(set(re.findall(r"import\('(/js/[a-z_/]+\.js)'\)", js)))
    assert paths == ["/js/dialog.js", "/js/filepicker.js", "/js/modal.js"]
    for path in paths:
        assert (WEB / path.lstrip("/")).is_file(), path


def test_korean_texts_are_the_panel_strings():
    main_js, profiles_js = web("js/main.js"), web("js/tabs/character/profiles.js")
    ko = cpb.TEXTS["ko"]
    for text in (ko["leave_title"], ko["leave_stay"], ko["leave_go"], *ko["apply_clean"]):
        assert f't("{text}")' in main_js, text
    assert 't("저장하지 않은 것: {0}", inputs)' in main_js
    assert 't("캐릭터 탭에 적던 프로필 이름")' in profiles_js
    assert ko["leave_item"] == "저장하지 않은 것: {0}".format("캐릭터 탭에 적던 프로필 이름")


def test_english_texts_are_the_en_json_translations():
    entries = json.loads(web("i18n/en.json"))["entries"]
    en = {e["ko"]: e["en"] for e in entries if not e.get("ctx")}
    ko, eng = cpb.TEXTS["ko"], cpb.TEXTS["en"]
    for key in ("leave_title", "leave_stay", "leave_go"):
        assert en[ko[key]] == eng[key], key
    assert tuple(en[text] for text in ko["apply_clean"]) == eng["apply_clean"]
    assert en["저장하지 않은 것: {0}"].replace("{0}", en["캐릭터 탭에 적던 프로필 이름"]) == eng["leave_item"]
    assert set(cpb.TEXTS) == set(cpb.LANGS)


# ── 소스 계약 ────────────────────────────────────────────────────────────────
def test_playwright_is_imported_only_inside_the_runner():
    tree = ast.parse(Path(cpb.__file__).read_text(encoding="utf-8"))
    top = [n for n in tree.body if isinstance(n, (ast.Import, ast.ImportFrom))]
    names = [a.name for n in top for a in n.names] + [n.module or "" for n in top if isinstance(n, ast.ImportFrom)]
    assert not any("playwright" in name for name in names)
    runner = next(n for n in tree.body if isinstance(n, ast.FunctionDef) and n.name == "run_checks")
    assert any(isinstance(n, ast.ImportFrom) and n.module == "playwright.sync_api" for n in ast.walk(runner))


def test_sources_have_no_control_characters():
    # Write 도구가 이스케이프를 풀어 제어 문자를 심은 사고를 막는다(경로의 역슬래시·JS 글)
    for path in (Path(cpb.__file__), Path(__file__)):
        text = path.read_text(encoding="utf-8")
        bad = sorted({hex(ord(ch)) for ch in text if ord(ch) < 32 and ord(ch) not in (9, 10, 13)})
        assert bad == [], path.name


def unbalanced(js: str):
    """JS 글의 괄호 짝 — 따옴표 안은 건너뛴다(끼워 넣는 JS는 정규식·템플릿 글을 쓰지 않는다). 짝이 맞으면 None."""
    closing = {")": "(", "]": "[", "}": "{"}
    stack, quote, i = [], None, 0
    while i < len(js):
        ch = js[i]
        if quote:
            if ch == chr(92):
                i += 2
                continue
            if ch == quote:
                quote = None
        elif ch in "'\"`":
            quote = ch
        elif ch in "([{":
            stack.append(ch)
        elif ch in ")]}":
            if not stack or stack.pop() != closing[ch]:
                return f"{ch} @ {i}"
        i += 1
    return f"닫히지 않음 {''.join(stack)}{quote or ''}" if stack or quote else None


def test_injected_and_reading_scripts_are_balanced():
    assert unbalanced("() => { f('(}', [1]); }") is None          # 따옴표 안의 괄호는 세지 않는다
    assert unbalanced("() => { f(1; }") is not None
    assert unbalanced("() => { f('x) }") is not None
    names = sorted(name for name in dir(cpb) if name.endswith("_JS"))
    assert len(names) >= 13
    for name in names:
        js = getattr(cpb, name)
        assert js.lstrip().startswith(("(", "async (")), name
        assert unbalanced(js) is None, (name, unbalanced(js))
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(저장소 루트): `$PY -m pytest scripts/ui/test_check_panel_behavior.py -q -p no:cacheprovider`
Expected: 수집 오류 — `1 error`(`ModuleNotFoundError: No module named 'check_panel_behavior'`, 종료 코드 2 — 모듈이 아직 없다).

- [ ] **Step 3: 점검기(새 파일)**

```python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/ui/check_panel_behavior.py
# 관리 패널 동작 검사(스펙 2026-10-13 control-panel-ui §5-1·§5-2·§9-3) — 패널 안 창(확인·입력 창 dialog.js, 미리보기 창 modal.js, 파일 고르기
# filepicker.js)과 저장 모델([설정 적용]·저장하지 않은 입력)이 사람 손 입력(두 번 누르기·누르고 있는 Enter·창을 연 Enter·Esc)에 맞게 움직이는지
# playwright로 확인한다 — 6·7단계 검토에서 고친 것들의 회귀 검사. 검사 하나 = 이름 붙은 함수 하나(CHECKS), 확인 하나 = 한국어 이름표 한 줄.
# 따로 띄운 관리 서버(scripts/docs/run_manager.py)를 ?view=simple&lang=ko|en 주소로 연다(그 창에서만 — 보기·언어는 저장되지 않는다).
# 서버와 사용자 데이터는 바꾸지 않는다:
#   · GET이 아닌 /api/ 요청은 모두 브라우저 안에서 가짜로 답하고(기본 {"ok": true}, 검사가 길마다 따로 줄 수 있다) "answered"에 남긴다 —
#     관리 서버에 닿지 않는다. GET은 서버로 가되 검사가 가짜로 답하는 길은 예외이고, 파일 고르기 목록(GET /api/browse)은 늘 가짜다
#     (사용자 디스크를 나열하지 않는다).
#   · 시험용 버튼·입력 칸은 지금 탭 구역 맨 앞에 잠깐 끼워 넣고(id가 pb-로 시작), 페이지를 새로 읽으면 사라진다.
#   · 브라우저 기본 창(alert·confirm·prompt)은 남기고 닫는다 — 떠날 때 경고(beforeunload) 말고는 실패다(beforeunload는 다음 페이지 읽기가
#     이어지게 받아 준다).
# 판정 도우미(요청 답하기·검사 고르기·종료 코드)는 순수 함수이고 playwright는 run_checks() 안에서만 지연 import 한다(conda pytest에는 없다).
# 종료 코드 — 0: 통과 · 1: 실패한 확인이 있다(브라우저 기본 창 포함) · 2: 검사를 못 했다(모르는 검사 이름·브라우저를 못 띄움·검사 도중 오류).
#
#   python scripts/docs/run_manager.py --port 3986      # (conda ProjectLucia) 쓰고 있는 관리 패널과 다른 포트로 따로 띄운다
#   uv run --offline --with "playwright==1.63.0" python scripts/ui/check_panel_behavior.py --base-url http://127.0.0.1:3986 --out .superpowers/ui-audit/after-8-behavior.json
#   … --check dialog_double_click --check leave_tab_asks_for_unsaved_input      # 고른 검사만(여러 번 줄 수 있다, 기본은 전부)
# 결과 JSON(.superpowers/ 아래 — git 추적 밖) = {"checks": {이름: "ok"|"error: …"}, "passes": [...], "failures": [...], "answered": [...],
#   "native": [...], "page_errors": [...]} — page_errors는 참고용이다(종료 코드에 들어가지 않는다).
# EN: Browser behaviour checks for the control panel (in-panel dialogs, the preview window, the file picker, [Apply settings]
#     and unsaved input) against a separately started management server, opened with ?view=simple&lang=… so nothing is
#     saved. Every non-GET /api/ request is answered inside the browser (it never reaches the server) and recorded; GETs
#     pass through except faked ones (GET /api/browse is always faked — the user's disk is never listed). Native dialogs
#     other than beforeunload are failures. The pure helpers are unit-tested without playwright, which is imported lazily
#     in run_checks(). Exit codes: 0 pass, 1 failed expectations, 2 could not run (unknown check, no browser, a check raised).
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import argparse
import json
from pathlib import Path
from urllib.parse import parse_qs, urlsplit

import collect_panel      # 같은 폴더 — 검사할 패널 주소(?view=·?lang=)를 같은 함수로 만든다

DEFAULT_BASE_URL = "http://127.0.0.1:3986"
LANGS = ("ko", "en")
VIEWPORT = (1280, 860)              # 기본 창 크기
SMALL_VIEWPORT = (1024, 768)        # 좁은 창 — 두 번 누르기 검사만 두 크기에서
TIMEOUT_MS = 7000                   # 요소·창을 기다리는 한도
BOOT_TIMEOUT_MS = 30000             # 페이지 읽기·탭 구역이 다 채워지기까지의 한도(차가운 서버)
BOOT_SETTLE_MS = 900                # 탭 구역이 다 채워진 뒤 더 기다리는 시간(첫 상태 프레임·dirty.js 첫 판정)
DIALOG_SETTLE_MS = 250              # 창이 뜬 뒤 나타나는 효과가 끝나기를 기다리는 시간(버튼 자리를 재기 전에)
HUMAN_GAP_MS = 120                  # 사람 손 두 번 누르기의 두 누름 사이
DEFAULT_ANSWER = {"ok": True}       # 검사가 따로 정하지 않은 GET이 아닌 요청의 가짜 답
# 저장·동작이 아닌 GET이 아닌 요청 — 관리 서버에 미적용·입력 상태 알리기, 그래픽카드 메모리 예상(계산만). '저장 요청 없음'에서 뺀다
READ_LIKE = ("POST /api/ui/dirty", "POST /api/llm/vram-estimate")

# ── 가짜 파일 목록(GET /api/browse) — 사용자 디스크 대신. 경로는 서버 OS(윈도우) 꼴이다 ──
FAKE_ROOT = "C:\\"
FAKE_HOME = "C:\\Fake"                       # 선택기가 처음 여는 사용자 폴더(home)
FAKE_FOLDER = FAKE_HOME + "\\alpha"          # 두 번 눌러 들어갈 폴더(목록 첫 줄)
FAKE_FILE = FAKE_HOME + "\\voice.wav"        # 누르고 있는 Enter로 고를 파일(파일 첫 줄)
FAKE_TREE = {
    FAKE_HOME: {"parent": FAKE_ROOT, "dirs": ["alpha"], "files": ["voice.wav", "other.wav"]},
    FAKE_FOLDER: {"parent": FAKE_HOME, "dirs": [], "files": ["inner.wav"]},
}

# ── 패널의 id(웹 코드와 같아야 한다 — 테스트가 index.html·탭 모듈과 대조한다) ──
APPLY_ID = "apply-btn"                       # index.html — 사이드바 [설정 적용]
PROFILE_NAME_ID = "ch-profile-name"          # tabs/character/profiles.js — 프로필 이름 칸(저장하지 않은 입력)
# 시험용으로 끼워 넣는 것의 id(pb- = panel behavior)
TWO_STEP_ID = "pb-two-step"
ENTER_INPUTS = (("pb-enter-plain", False), ("pb-enter-danger", True))
OPEN_WINDOW_ID = "pb-open-window"
ASK_ID = "pb-ask"
PICK_ID = "pb-pick"
TYPED_NAME = "시험용 이름"                    # 프로필 이름 칸에 적는 글 — 저장하지 않고 다시 비운다

# 두 번 묻는 창(지우기 같은 위험한 일 — 둘째 창은 줄 맨 앞에 선다, dialog.js followUp — 실제 두 번 묻는 창들과 같다)
TWO_FIRST = {"title": "시험: 기록을 지울까요?", "items": ["되돌릴 수 없어 한 번 더 묻습니다."], "confirm": "계속하기", "danger": True}
TWO_SECOND = {"title": "시험: 정말 지울까요?", "items": ["되돌릴 수 없습니다."], "confirm": "모두 지우기", "danger": True, "followUp": True}
OVER_MODAL_TITLE = "시험: 아래 창 위의 확인 창"
STACK_TITLE = "시험: 창 안에서 연 확인 창"

# 확인에 쓰는 화면 글 — 한국어는 main.js·profiles.js의 t() 원문, 영어는 Ui/web/i18n/en.json 번역(테스트가 둘 다 원본과 대조한다)
TEXTS = {
    "ko": {
        # [설정 적용] 풍선(바뀐 것이 없을 때) — 홈에 [다시 시작]이 보이면 앞의 것, 아니면 뒤의 것(관리 서버의 지금 상태에 따라)
        "apply_clean": ("바뀐 설정이 없습니다 — 서버만 다시 시작하려면 홈에서 [다시 시작]을 누르세요",
                        "바뀐 설정이 없습니다 — 설정을 바꾸면 누를 수 있습니다"),
        "leave_title": "저장하지 않은 입력을 두고 다른 탭으로 갈까요?",
        "leave_stay": "이 탭에 머물기",
        "leave_go": "다른 탭으로 가기",
        "leave_item": "저장하지 않은 것: 캐릭터 탭에 적던 프로필 이름",
    },
    "en": {
        "apply_clean": ("Nothing has changed - to restart just the server, click [Restart] on Home",
                        "Nothing has changed - you can click this once you change a setting"),
        "leave_title": "Leave the unsaved input and go to another tab?",
        "leave_stay": "Stay on this tab",
        "leave_go": "Go to the other tab",
        "leave_item": "Not saved: the profile name you were typing on the Character tab",
    },
}


# ── 순수 함수(테스트가 playwright 없이 본다) ─────────────────────────────────────
def page_url(base_url: str, lang: str = "ko") -> str:
    """검사할 패널 주소 — 늘 기본 화면(?view=simple)에 언어(?lang=)를 붙인다. 그 창에서만 쓰고 저장하지 않는다(collect_panel.page_url)."""
    return collect_panel.page_url(base_url, lang, "simple")


def fake_browse(query: dict):
    """GET /api/browse의 가짜 답 — 사용자 디스크 대신 FAKE_TREE. dir가 없으면 루트·사용자 폴더(FAKE_HOME)만, 모르는 폴더는 404(쉬운 사유 —
    진짜 서버의 404 본문과 같은 꼴). 몸체만 돌려주면 200, (상태, 몸체)면 그 상태."""
    folder = (query or {}).get("dir", "")
    if not folder:
        return {"roots": [FAKE_ROOT], "home": FAKE_HOME, "path": "", "parent": "", "dirs": [], "files": [], "sep": "\\"}
    node = FAKE_TREE.get(folder)
    if node is None:
        return 404, {"detail": "그 폴더를 열 수 없습니다 — 다른 폴더를 고르세요", "detail_i18n": None}
    return {"path": folder, "parent": node["parent"], "sep": "\\", "roots": [FAKE_ROOT],
            "dirs": [{"name": name} for name in node["dirs"]],
            "files": [{"name": name, "size": 1024} for name in node["files"]]}


# 검사와 상관없이 늘 가짜로 답하는 길 — 파일 고르기 목록은 사용자 디스크를 나열하므로 어떤 검사에서도 서버로 보내지 않는다
DEFAULT_FAKES = {"GET /api/browse": fake_browse}


def decide(method: str, url: str, fakes=None) -> tuple:
    """요청 하나를 어떻게 할지 — ("answer", 길, 상태 코드, 몸체) 또는 ("pass", 길, None, None). 길 = "METHOD /path"(물음표 뒤는 뺀다).
    /api/ 밖은 그대로 보낸다. 가짜 답 표(DEFAULT_FAKES 위에 검사가 준 fakes — 길별 몸체, (상태, 몸체), 또는 물음표 뒤 값 dict를 받아 그중
    하나를 돌려주는 함수)에 있으면 그것, 없으면 GET이 아닌 요청은 기본 답(DEFAULT_ANSWER)으로 브라우저 안에서 답하고(서버에 닿지 않는다)
    GET은 서버로 보낸다."""
    parts = urlsplit(url)
    verb = method.upper()
    key = f"{verb} {parts.path}"
    if not parts.path.startswith("/api/"):
        return ("pass", key, None, None)
    table = {**DEFAULT_FAKES, **(fakes or {})}
    if key in table:
        answer = table[key]
        if callable(answer):
            answer = answer({name: values[0] for name, values in parse_qs(parts.query, keep_blank_values=True).items()})
        status, body = answer if isinstance(answer, tuple) else (200, answer)
        return ("answer", key, status, body)
    if verb != "GET":
        return ("answer", key, 200, dict(DEFAULT_ANSWER))
    return ("pass", key, None, None)


def new_result() -> dict:
    """결과 JSON의 빈 틀 — checks(검사별 "ok"·"error: …"), passes·failures(확인 한 줄씩), answered(브라우저 안에서 답한 GET이 아닌 요청),
    native(브라우저 기본 창), page_errors(페이지 오류 — 참고용, 종료 코드에는 들어가지 않는다)."""
    return {"checks": {}, "passes": [], "failures": [], "answered": [], "native": [], "page_errors": []}


def select_checks(requested=None) -> list:
    """--check로 고른 검사 이름 → 돌릴 이름 목록(검사 표 순서, 겹치면 한 번). 없으면 전부. 모르는 이름이 있으면 ValueError(고를 수 있는 이름과 함께)."""
    if not requested:
        return list(CHECKS)
    unknown = [name for name in requested if name not in CHECKS]
    if unknown:
        raise ValueError(f"모르는 검사 이름: {', '.join(unknown)} — 고를 수 있는 것: {', '.join(CHECKS)}")
    return [name for name in CHECKS if name in requested]


def exit_code(result: dict) -> int:
    """결과 → 종료 코드. 돈 검사가 없거나 하나라도 오류로 끝났으면 2(검사를 못 했다), 실패한 확인이 있으면 1, 아니면 0."""
    checks = result.get("checks") or {}
    if not checks or any(str(status).startswith("error") for status in checks.values()):
        return 2
    return 1 if result.get("failures") else 0


def _quietly(action) -> None:
    """playwright 동작 하나 — 페이지가 그사이 다시 읽혀 이미 끝난 요청·창이면 조용히 넘어간다."""
    try:
        action()
    except Exception:  # noqa: BLE001 — 이미 처리됐거나 닫힌 대상
        pass


# ── 한 번 실행의 상태 ─────────────────────────────────────────────────────────
class Session:
    """한 번 실행의 상태 — 브라우저 창(page), 지금 검사 이름과 그 검사의 가짜 답(fakes), 본 /api/ 요청(seen — 검사가 센다, 결과 JSON에는
    넣지 않는다), 브라우저 안에서 답한 요청의 길(answered — since()가 센다), 결과 JSON(result)."""

    def __init__(self, base_url: str):
        self.base = base_url.rstrip("/")
        self.page = None
        self.check = ""
        self.fakes = {}
        self.seen = []           # [(METHOD, path, 물음표 뒤 값 dict)]
        self.answered = []       # ["METHOD /path"]
        self.result = new_result()

    def expect(self, label: str, cond, detail=None) -> bool:
        """확인 한 줄 — 맞으면 passes, 아니면 failures(이름표 — 실제 값)에. 맞았는지를 돌려준다."""
        tag = f"{self.check or '(검사 밖)'}: {label}"
        if cond:
            self.result["passes"].append(tag)
        else:
            self.result["failures"].append(f"{tag} — {detail!r}"[:600])
        return bool(cond)

    def since(self, mark: int) -> list:
        """mark 뒤 브라우저 안에서 답한 요청의 길."""
        return self.answered[mark:]

    def writes_since(self, mark: int) -> list:
        """mark 뒤 답한 요청 중 저장·동작인 것(READ_LIKE — 상태 알리기·메모리 예상 — 는 뺀다)."""
        return [key for key in self.since(mark) if key not in READ_LIKE]

    def handle_route(self, route) -> None:
        """/api/ 요청 하나 — decide()대로 브라우저 안에서 답하거나 서버로 보낸다. 가짜 답을 만들다 오류가 나면 서버로 보내지 않고 끊는다."""
        req = route.request
        try:
            action, key, status, body = decide(req.method, req.url, self.fakes)
        except Exception as e:  # noqa: BLE001 — 가짜 답 함수 오류: 보내지 않고 끊는다(서버에 닿지 않게)
            self.expect("가짜 답을 만들었다", False, f"{req.method} {req.url}: {type(e).__name__}: {e}")
            _quietly(route.abort)
            return
        parts = urlsplit(req.url)
        self.seen.append((req.method.upper(), parts.path,
                          {name: values[0] for name, values in parse_qs(parts.query, keep_blank_values=True).items()}))
        if action == "pass":
            _quietly(route.continue_)
            return
        if req.method.upper() != "GET":
            self.answered.append(key)
            self.result["answered"].append(f"{self.check or '(검사 밖)'}: {key}")
        _quietly(lambda: route.fulfill(status=status, content_type="application/json",
                                       body=json.dumps(body, ensure_ascii=False)))

    def on_dialog(self, dialog) -> None:
        """브라우저 기본 창 — 남기고 닫는다. 떠날 때 경고(beforeunload)는 다음 페이지 읽기가 이어지게 받아 주고, 그 밖의 창은 실패다."""
        self.result["native"].append(f"{self.check or '(검사 밖)'}: {dialog.type}: {dialog.message[:80]}")
        if dialog.type == "beforeunload":
            _quietly(dialog.accept)
            return
        self.expect("브라우저 기본 창이 뜨지 않는다", False, f"{dialog.type}: {dialog.message[:80]}")
        _quietly(dialog.dismiss)

    def on_page_error(self, error) -> None:
        """페이지 오류(잡히지 않은 예외) — 참고용으로 남긴다(가짜 답을 받은 탭의 곁가지 오류일 수 있어 실패로 세지 않는다)."""
        first = (str(error).splitlines() or [""])[0]
        self.result["page_errors"].append(f"{self.check or '(검사 밖)'}: {first}"[:300])

    def run(self, name: str) -> None:
        """검사 하나 — 끝까지 돌았으면 "ok", 도중에 예외가 나면 "error: …"(그 검사만 못 한 것으로 두고 다음 검사로)."""
        self.check, self.fakes = name, {}
        try:
            CHECKS[name](self)
            self.result["checks"][name] = "ok"
        except Exception as e:  # noqa: BLE001 — playwright 시간 초과·화면 구조 변화 모두 '그 검사를 못 했다'
            first = (str(e).splitlines() or [""])[0]
            self.result["checks"][name] = f"error: {type(e).__name__}: {first}"[:400]
        finally:
            self.check, self.fakes = "", {}


# ── 화면 읽기(page.evaluate) ──────────────────────────────────────────────────
WINDOWS_JS = """() => {
  const title = document.querySelector('#dialog-root #dialog-title');
  return { dialog: title ? title.textContent : null, dialogs: document.querySelectorAll('#dialog-root .dialog').length,
           modal: Boolean(document.querySelector('#modal-root .modal')) };
}"""

# 지금 뜬 확인 창 — 본문 줄 글은 화면 낭독기용 '. '(.dialog-sr)를 뺀 보이는 글
DIALOG_JS = """() => {
  const box = document.querySelector('#dialog-root .dialog');
  if (!box) return null;
  const q = (s) => box.querySelector(s);
  const a = document.activeElement;
  const sr = (n) => n.nodeType === 1 && n.classList.contains('dialog-sr');
  return {
    title: q('#dialog-title').textContent,
    items: Array.from(box.querySelectorAll('#dialog-body > li'))
      .map((li) => Array.from(li.childNodes).filter((n) => !sr(n)).map((n) => n.textContent).join('').trim()),
    cancel: q('.dialog-cancel').textContent, confirm: q('.dialog-confirm').textContent,
    danger: q('.dialog-confirm').classList.contains('danger'),
    focus: a === q('.dialog-cancel') ? 'cancel' : a === q('.dialog-confirm') ? 'confirm' : (a ? a.tagName + '#' + (a.id || '') : null),
  };
}"""

FOCUS_JS = """() => {
  const a = document.activeElement;
  if (!a) return null;
  return { tag: a.tagName, id: a.id || null, inModal: document.getElementById('modal-root').contains(a),
           inDialog: document.getElementById('dialog-root').contains(a) };
}"""

TITLE_IS_JS = "(t) => { const el = document.querySelector('#dialog-root #dialog-title'); return Boolean(el) && el.textContent === t; }"
ACTIVE_TAB_JS = "() => ((document.querySelector('#content > section.tab.active') || {}).id || '').replace('tab-', '')"
HAS_CLASS_JS = "([sel, cls]) => { const el = document.querySelector(sel); return el ? el.classList.contains(cls) : null; }"
ANSWERS_JS = "() => (window.__ans || []).slice()"

# 파일 고르기 창 — 열렸는지·위치 칸·포커스(id 또는 태그)·연 버튼이 받은 답(__picks)과 연 횟수(__opens)
PICKER_JS = """() => {
  const root = document.getElementById('modal-root');
  const path = root.querySelector('#fp-path');
  const a = document.activeElement;
  return { open: Boolean(root.querySelector('.modal #fp-list')), path: path ? path.value : null,
           focus: a && a !== document.body ? (a.id || a.tagName) : 'BODY', picks: (window.__picks || []).slice(),
           opens: window.__opens || 0 };
}"""

# ── 시험용으로 끼워 넣는 것(지금 탭 구역 맨 앞 — 페이지를 새로 읽으면 사라진다). 패널 모듈은 같은 주소로 import해 패널과 같은 것을 쓴다 ──
TWO_STEP_JS = """async ([id, first, second]) => {
  const dialog = await import('/js/dialog.js');
  window.__ans = [];
  const btn = document.createElement('button');
  btn.type = 'button'; btn.id = id; btn.textContent = '시험: 두 번 묻는 창';
  document.querySelector('#content > section.tab.active').prepend(btn);
  btn.addEventListener('click', async () => {
    if (!(await dialog.confirmDialog(first))) { window.__ans.push('first:no'); return; }
    window.__ans.push('first:yes');
    window.__ans.push((await dialog.confirmDialog(second)) ? 'second:yes' : 'second:no');
  });
}"""

MODAL_THEN_DIALOG_JS = """async (title) => {
  const dialog = await import('/js/dialog.js');
  const modal = await import('/js/modal.js');
  window.__ans = [];
  const body = document.createElement('p');
  body.textContent = '시험용 창 본문';
  modal.openModal({ title: '시험: 아래 창', body, actions: [{ label: '닫기' }] });
  await new Promise((done) => setTimeout(done, 100));
  dialog.confirmDialog({ title, confirm: '하기' }).then((v) => window.__ans.push(v));
}"""

ENTER_INPUTS_JS = """async (inputs) => {
  const dialog = await import('/js/dialog.js');
  window.__ans = [];
  const host = document.querySelector('#content > section.tab.active');
  for (const [id, danger] of inputs) {
    const input = document.createElement('input');
    input.type = 'text'; input.id = id; input.setAttribute('aria-label', id);
    host.prepend(input);
    input.addEventListener('keydown', (e) => {
      if (e.key !== 'Enter') return;
      dialog.confirmDialog({ title: id, confirm: '하기', danger }).then((v) => window.__ans.push(id + ':' + v));
    });
  }
}"""

STACK_JS = """async ([openerId, askId, title]) => {
  const dialog = await import('/js/dialog.js');
  const modal = await import('/js/modal.js');
  window.__ans = [];
  const opener = document.createElement('button');
  opener.type = 'button'; opener.id = openerId; opener.textContent = '시험: 창 열기';
  document.querySelector('#content > section.tab.active').prepend(opener);
  opener.addEventListener('click', () => {
    const body = document.createElement('div');
    const ask = document.createElement('button');
    ask.type = 'button'; ask.id = askId; ask.textContent = '시험: 창 안에서 묻기';
    ask.addEventListener('click', () => { dialog.confirmDialog({ title, confirm: '하기' }).then((v) => window.__ans.push(v)); });
    body.append(ask);
    modal.openModal({ title: '시험: 겹친 창', body, actions: [{ label: '닫기' }] });
  });
}"""

PICK_OPENER_JS = """async (id) => {
  const picker = await import('/js/filepicker.js');
  window.__picks = []; window.__opens = 0;
  const btn = document.createElement('button');
  btn.type = 'button'; btn.id = id; btn.textContent = '시험: 파일 고르기';
  document.querySelector('#content > section.tab.active').prepend(btn);
  btn.addEventListener('click', () => {
    window.__opens += 1;
    picker.pickFile({ exts: ['.wav'] }).then((v) => window.__picks.push(v));
  });
}"""


# ── 브라우저 도우미 ───────────────────────────────────────────────────────────
def boot(s: Session, lang: str = "ko", tab: str | None = None, viewport=VIEWPORT) -> None:
    """패널을 새로 연다(끼워 넣은 것은 사라진다) — 창 크기·기본 화면·언어를 맞추고 탭 구역이 다 채워질 때까지 기다린다. tab이면 그 탭으로."""
    s.page.set_viewport_size({"width": viewport[0], "height": viewport[1]})
    s.page.goto(page_url(s.base, lang), wait_until="networkidle", timeout=BOOT_TIMEOUT_MS)
    s.page.wait_for_selector("#sidebar .nav-btn.active", timeout=BOOT_TIMEOUT_MS)
    s.page.wait_for_function("() => document.querySelectorAll('#content > section.tab:empty').length === 0", timeout=BOOT_TIMEOUT_MS)
    s.page.wait_for_timeout(BOOT_SETTLE_MS)
    if tab:
        s.page.click(nav(tab))
        s.page.wait_for_function(f"(t) => ({ACTIVE_TAB_JS})() === t", arg=tab)
        s.page.wait_for_timeout(300)


def windows(s: Session) -> dict:
    """떠 있는 창 — {dialog: 확인 창 제목|None, dialogs: 확인 창 수, modal: 미리보기·파일 고르기 창이 떠 있는가}."""
    return s.page.evaluate(WINDOWS_JS)


def dialog_state(s: Session):
    """지금 뜬 확인 창의 제목·본문 줄·버튼 글·위험 표시·포커스(cancel|confirm|그 밖) — 없으면 None."""
    return s.page.evaluate(DIALOG_JS)


def focus(s: Session):
    """지금 포커스 — {tag, id, inModal, inDialog}."""
    return s.page.evaluate(FOCUS_JS)


def not_body(f) -> bool:
    """포커스가 body·html이 아닌 요소에 있는가."""
    return bool(f) and f.get("tag") not in ("BODY", "HTML")


def answers(s: Session) -> list:
    """끼워 넣은 버튼·칸이 받은 확인 창의 답(window.__ans)."""
    return s.page.evaluate(ANSWERS_JS)


def reset_answers(s: Session) -> None:
    s.page.evaluate("() => { window.__ans = []; }")


def wait_title(s: Session, title: str, timeout: int = 4000) -> bool:
    """확인 창 제목이 title이 될 때까지 기다린다 — 떴으면 나타나는 효과가 끝나게 조금 더 기다리고 True, 시간 안에 안 뜨면 False."""
    try:
        s.page.wait_for_function(TITLE_IS_JS, arg=title, timeout=timeout)
    except Exception:  # noqa: BLE001 — playwright TimeoutError(지연 import라 이름으로 잡지 않는다)
        return False
    s.page.wait_for_timeout(DIALOG_SETTLE_MS)
    return True


def wait_any_dialog(s: Session, timeout: int = 4000) -> bool:
    """확인 창이 하나 뜰 때까지 기다린다(제목은 부르는 쪽이 따로 본다) — 떴으면 True."""
    try:
        s.page.wait_for_selector("#dialog-root .dialog", timeout=timeout)
    except Exception:  # noqa: BLE001
        return False
    s.page.wait_for_timeout(DIALOG_SETTLE_MS)
    return True


def close_windows(s: Session) -> None:
    """뒷정리 — 떠 있는 확인 창·미리보기·파일 고르기 창을 Esc로 닫는다(몇 번까지만)."""
    for _ in range(4):
        shown = windows(s)
        if not shown["dialogs"] and not shown["modal"]:
            return
        s.page.keyboard.press("Escape")
        s.page.wait_for_timeout(250)


def center(page, selector: str) -> tuple:
    """요소 가운데 화면 좌표 — 보이지 않으면 RuntimeError."""
    box = page.locator(selector).first.bounding_box()
    if not box:
        raise RuntimeError(f"{selector}: 화면에 없습니다")
    return box["x"] + box["width"] / 2, box["y"] + box["height"] / 2


def human_double_click(page, x: float, y: float, gap_ms: int = HUMAN_GAP_MS) -> None:
    """사람 손 두 번 누르기 — 누름1(click_count 1) … gap_ms … 누름2(click_count 2 — 브라우저 click.detail 2와 dblclick)."""
    page.mouse.move(x, y)
    page.mouse.down(click_count=1)
    page.mouse.up(click_count=1)
    page.wait_for_timeout(gap_ms)
    page.mouse.down(click_count=2)
    page.mouse.up(click_count=2)


def has_class(s: Session, selector: str, cls: str):
    return s.page.evaluate(HAS_CLASS_JS, [selector, cls])


def nav(tab: str) -> str:
    return f'#sidebar .nav-btn[data-tab="{tab}"]'


def picker(s: Session) -> dict:
    """파일 고르기 창과 시험용 연 버튼의 상태(PICKER_JS)."""
    return s.page.evaluate(PICKER_JS)


def reset_picks(s: Session) -> None:
    s.page.evaluate("() => { window.__picks = []; window.__opens = 0; }")


def open_picker(s: Session, opener: str) -> None:
    """연 버튼에 포커스를 두고 Enter로 파일 고르기 창을 연다 — 처음 목록(가짜 사용자 폴더)이 그려질 때까지 기다린다."""
    s.page.focus(opener)
    s.page.keyboard.press("Enter")
    s.page.wait_for_selector("#modal-root .fp-file")
    s.page.wait_for_timeout(300)


def browse_gets(s: Session, mark: int, folder: str) -> int:
    """mark 뒤 그 폴더를 읽은 GET /api/browse 수(가짜로 답한 것)."""
    return sum(1 for method, path, query in s.seen[mark:]
               if method == "GET" and path == "/api/browse" and query.get("dir") == folder)


# ── 검사 ─────────────────────────────────────────────────────────────────────
def check_dialog_double_click(s: Session) -> None:
    """두 번 묻는 창(dialog.js, 둘째 창은 followUp) — 첫 창의 하는 일 버튼을 두 번 누르면(playwright dblclick·사람 손 120ms 간격 누름1→누름2)
    둘째 누름(click.detail 2)이 막 뜬 둘째 창에 답하지 않고 Esc가 그 창을 취소한다. 한 번씩 누르기와 키보드(Enter·Space)는 두 창 모두
    답한다. 1280x860·1024x768."""
    opener = f"#{TWO_STEP_ID}"
    for width, height in (VIEWPORT, SMALL_VIEWPORT):
        size = f"{width}x{height}"
        boot(s, tab="sql", viewport=(width, height))
        s.page.evaluate(TWO_STEP_JS, [TWO_STEP_ID, TWO_FIRST, TWO_SECOND])
        for mode in ("playwright 두 번 누르기", f"사람 손 {HUMAN_GAP_MS}ms 두 번 누르기"):
            reset_answers(s)
            s.page.click(opener)
            if not s.expect(f"{size} {mode}: 첫 창이 뜬다", wait_title(s, TWO_FIRST["title"]), windows(s)):
                close_windows(s)
                continue
            x, y = center(s.page, "#dialog-root .dialog-confirm")
            if mode.startswith("playwright"):
                s.page.mouse.dblclick(x, y)
            else:
                human_double_click(s.page, x, y)
            s.page.wait_for_timeout(400)
            got, shown = answers(s), windows(s)
            s.expect(f"{size} {mode}: 둘째 누름은 막 뜬 둘째 창에 답하지 않는다(둘째 창이 떠 있다)",
                     got == ["first:yes"] and shown["dialog"] == TWO_SECOND["title"], (got, shown))
            s.page.keyboard.press("Escape")
            s.page.wait_for_timeout(350)
            got, shown = answers(s), windows(s)
            s.expect(f"{size} {mode}: Esc로 둘째 창을 취소한다", got == ["first:yes", "second:no"] and not shown["dialogs"], (got, shown))
            close_windows(s)
        # 한 번씩 누르기 — 누름마다 click.detail 1
        reset_answers(s)
        s.page.click(opener)
        if wait_title(s, TWO_FIRST["title"]):
            s.page.click("#dialog-root .dialog-confirm")
            if wait_title(s, TWO_SECOND["title"]):
                s.page.click("#dialog-root .dialog-confirm")
                s.page.wait_for_timeout(350)
        s.expect(f"{size} 한 번씩 누르면 두 창 모두 답한다", answers(s) == ["first:yes", "second:yes"], (answers(s), windows(s)))
        close_windows(s)
        # 키보드 — 위험한 창이라 첫 포커스는 [취소], Tab으로 하는 일 버튼에 가서 Enter(첫 창)·Space(둘째 창). 키보드 누름은 click.detail 0
        reset_answers(s)
        s.page.focus(opener)
        s.page.keyboard.press("Enter")
        if wait_title(s, TWO_FIRST["title"]):
            s.page.keyboard.press("Tab")
            s.page.keyboard.press("Enter")
            if wait_title(s, TWO_SECOND["title"]):
                s.page.keyboard.press("Tab")
                s.page.keyboard.press(" ")
                s.page.wait_for_timeout(350)
        s.expect(f"{size} 키보드(Enter·Space)는 두 창 모두 답한다", answers(s) == ["first:yes", "second:yes"], (answers(s), windows(s)))
        close_windows(s)


def check_dialog_esc_over_modal(s: Session) -> None:
    """미리보기 창(modal.js) 위에 뜬 확인 창(dialog.js) — Esc는 확인 창만 닫고(답 false) 아래 창은 남긴다(포커스는 아래 창 안), 둘째 Esc가
    아래 창을 닫는다. 포커스는 body로 떨어지지 않는다."""
    boot(s)
    s.page.evaluate(MODAL_THEN_DIALOG_JS, OVER_MODAL_TITLE)
    opened = wait_title(s, OVER_MODAL_TITLE)
    shown = windows(s)
    if not s.expect("아래 창 위에 확인 창이 뜬다", opened and shown["modal"] and shown["dialogs"] == 1, shown):
        close_windows(s)
        return
    s.page.keyboard.press("Escape")
    s.page.wait_for_timeout(350)
    shown, f = windows(s), focus(s)
    s.expect("첫 Esc는 확인 창만 닫는다(답 false) — 아래 창은 남는다",
             not shown["dialogs"] and shown["modal"] and answers(s) == [False], (shown, answers(s)))
    s.expect("첫 Esc 뒤 포커스는 아래 창 안", bool(f) and f["inModal"], f)
    s.page.keyboard.press("Escape")
    s.page.wait_for_timeout(350)
    shown, f = windows(s), focus(s)
    s.expect("둘째 Esc가 아래 창을 닫는다", not shown["modal"] and not shown["dialogs"], shown)
    s.expect("둘째 Esc 뒤 포커스가 body가 아니다", not_body(f), f)
    close_windows(s)


def check_dialog_opening_enter(s: Session) -> None:
    """창을 연 Enter — 입력 칸의 keydown Enter가 연 창(보통·위험)은 그 Enter를 따라오는 keypress로 버튼이 눌리지 않는다(창이 남고 답이
    없다). 창이 열린 뒤 새로 누른 Enter는 포커스 든 버튼을 누른다 — 보통 창은 하는 일 버튼(true), 위험한 창은 [취소](false)."""
    boot(s, tab="sql")
    s.page.evaluate(ENTER_INPUTS_JS, [list(pair) for pair in ENTER_INPUTS])
    for input_id, danger in ENTER_INPUTS:
        kind = "위험한 창" if danger else "보통 창"
        reset_answers(s)
        s.page.focus(f"#{input_id}")
        s.page.keyboard.press("Enter")
        s.page.wait_for_timeout(400)
        shown, got = windows(s), answers(s)
        s.expect(f"{kind}: 창을 연 Enter는 창 버튼을 누르지 않는다(창이 남고 답이 없다)", shown["dialog"] == input_id and got == [], (shown, got))
        d = dialog_state(s)
        want_focus = "cancel" if danger else "confirm"
        s.expect(f"{kind}: 첫 포커스는 {'[취소]' if danger else '하는 일 버튼'}", bool(d) and d["focus"] == want_focus, d)
        s.page.keyboard.press("Enter")
        s.page.wait_for_timeout(400)
        want = [f"{input_id}:{'false' if danger else 'true'}"]
        got, shown = answers(s), windows(s)
        s.expect(f"{kind}: 새로 누른 Enter는 포커스 든 버튼을 누른다", got == want and not shown["dialogs"], (got, shown))
        close_windows(s)


def check_dialog_reverse_stacking(s: Session) -> None:
    """겹친 창을 거꾸로 닫기 — 버튼 A가 연 창(modal.js) 안의 버튼 B가 연 확인 창(dialog.js): 첫 Esc는 확인 창만 닫고(답 false) 포커스는 B,
    둘째 Esc는 아래 창을 닫고 포커스는 A. 어느 단계에서도 포커스가 body로 떨어지지 않는다."""
    boot(s, tab="sql")
    s.page.evaluate(STACK_JS, [OPEN_WINDOW_ID, ASK_ID, STACK_TITLE])
    reset_answers(s)
    trail = []                               # 단계마다 포커스 — body로 떨어진 적이 없어야 한다
    s.page.focus(f"#{OPEN_WINDOW_ID}")
    s.page.keyboard.press("Enter")
    s.page.wait_for_selector(f"#modal-root .modal #{ASK_ID}")
    s.page.wait_for_timeout(DIALOG_SETTLE_MS)
    f = focus(s)
    trail.append(f)
    s.expect("A로 연 창 — 포커스는 그 창 안", bool(f) and f["inModal"], f)
    s.page.focus(f"#{ASK_ID}")
    s.page.keyboard.press("Enter")
    opened = wait_title(s, STACK_TITLE)
    d = dialog_state(s)
    trail.append(focus(s))
    if not s.expect("B로 연 확인 창이 뜨고 포커스는 그 창의 하는 일 버튼", opened and bool(d) and d["focus"] == "confirm", d):
        close_windows(s)
        return
    s.page.keyboard.press("Escape")
    s.page.wait_for_timeout(350)
    shown, f = windows(s), focus(s)
    trail.append(f)
    s.expect("첫 Esc는 확인 창만 닫는다(답 false) — 아래 창은 남는다",
             not shown["dialogs"] and shown["modal"] and answers(s) == [False], (shown, answers(s)))
    s.expect("첫 Esc 뒤 포커스는 B", bool(f) and f["id"] == ASK_ID, f)
    s.page.keyboard.press("Escape")
    s.page.wait_for_timeout(350)
    shown, f = windows(s), focus(s)
    trail.append(f)
    s.expect("둘째 Esc는 아래 창을 닫는다", not shown["modal"] and not shown["dialogs"], shown)
    s.expect("둘째 Esc 뒤 포커스는 A", bool(f) and f["id"] == OPEN_WINDOW_ID, f)
    s.expect("포커스가 body로 떨어지지 않는다", all(not_body(x) for x in trail), trail)
    close_windows(s)


def check_filepicker_double_click_and_held_enter(s: Session) -> None:
    """파일 고르기(filepicker.js pickFile, 가짜 GET /api/browse 목록) — 창 안에서 폴더 줄을 두 번 누르면(playwright·사람 손) 그 폴더를 한 번만
    연다(그 폴더 GET 한 번, 파일은 고르지 않는다 — Esc로 닫으면 답 null·포커스는 연 버튼). 파일 줄에서 Enter를 누르고 있으면(키 반복) 그
    파일을 한 번만 고르고 창은 한 번 닫히며 포커스는 연 버튼으로 돌아온다 — 반복 Enter가 연 버튼을 다시 눌러 창을 또 열지도 않는다."""
    boot(s, tab="sql")
    s.page.evaluate(PICK_OPENER_JS, PICK_ID)
    opener = f"#{PICK_ID}"
    for mode in ("playwright 두 번 누르기", f"사람 손 {HUMAN_GAP_MS}ms 두 번 누르기"):
        reset_picks(s)
        mark = len(s.seen)
        open_picker(s, opener)
        x, y = center(s.page, "#modal-root .fp-dir")
        if mode.startswith("playwright"):
            s.page.mouse.dblclick(x, y)
        else:
            human_double_click(s.page, x, y)
        s.page.wait_for_timeout(700)
        st, gets = picker(s), browse_gets(s, mark, FAKE_FOLDER)
        s.expect(f"{mode}: 폴더 줄을 두 번 누르면 그 폴더를 한 번만 연다(그 폴더 GET 한 번)",
                 gets == 1 and st["path"] == FAKE_FOLDER, {"gets": gets, "picker": st})
        s.expect(f"{mode}: 폴더를 두 번 눌러도 파일은 고르지 않는다(창이 열려 있다)", st["open"] and st["picks"] == [], st)
        s.page.keyboard.press("Escape")
        s.page.wait_for_timeout(350)
        st = picker(s)
        s.expect(f"{mode}: Esc로 닫으면 답은 null, 포커스는 연 버튼",
                 not st["open"] and st["picks"] == [None] and st["focus"] == PICK_ID, st)
        close_windows(s)
    # 파일 줄에서 Enter를 누르고 있기 — 첫 keydown이 고르고 닫은 뒤에 오는 반복(repeat)들
    reset_picks(s)
    open_picker(s, opener)
    s.page.focus("#modal-root .fp-file")
    s.page.keyboard.down("Enter")
    s.page.wait_for_timeout(250)
    st = picker(s)
    s.expect("누르고 있는 Enter: 첫 Enter가 그 파일을 고르고 창을 닫는다", not st["open"] and st["picks"] == [FAKE_FILE], st)
    s.expect("누르고 있는 Enter: 닫히면 포커스는 연 버튼", st["focus"] == PICK_ID, st)
    for _ in range(3):
        s.page.keyboard.down("Enter")        # 누르고 있는 키 — playwright는 repeat: true로 보낸다
        s.page.wait_for_timeout(80)
    s.page.keyboard.up("Enter")
    s.page.wait_for_timeout(600)
    st = picker(s)
    s.expect("누르고 있는 Enter: 파일은 한 번만 고르고 창은 한 번만 닫힌다", st["picks"] == [FAKE_FILE], st)
    s.expect("누르고 있는 Enter: 반복이 연 버튼을 다시 눌러 창을 또 열지 않는다(닫힌 채·포커스는 연 버튼)",
             st["opens"] == 1 and not st["open"] and st["focus"] == PICK_ID, st)
    close_windows(s)


def check_apply_blocked_when_nothing_changed(s: Session) -> None:
    """[설정 적용] — 부팅 뒤 바뀐 것이 없으면 누를 수 없다(aria-disabled="true", 풍선은 바뀐 설정이 없다고 말한다). 포커스를 두고 Enter를
    누르거나 마우스로 눌러도 저장(PUT /api/config)하지 않고 창도 뜨지 않으며 포커스는 그 버튼에 남는다. 한국어·영어."""
    apply = f"#{APPLY_ID}"
    for lang in LANGS:
        boot(s, lang=lang)
        s.page.wait_for_timeout(600)          # dirty.js 1초 폴링이 한 번 더 돈 뒤에 본다
        aria = s.page.get_attribute(apply, "aria-disabled")
        s.expect(f'[{lang}] 바뀐 것이 없으면 aria-disabled="true"', aria == "true", aria)
        title = s.page.get_attribute(apply, "title")
        s.expect(f"[{lang}] 풍선은 바뀐 설정이 없다고 말한다", title in TEXTS[lang]["apply_clean"], title)
        mark = len(s.answered)
        s.page.focus(apply)
        s.page.keyboard.press("Enter")
        s.page.wait_for_timeout(500)
        f, shown = focus(s), windows(s)
        s.expect(f"[{lang}] Enter — 저장하지 않는다(PUT /api/config 없음)", "PUT /api/config" not in s.since(mark), s.since(mark))
        s.expect(f"[{lang}] Enter — 창이 뜨지 않고 포커스는 [설정 적용]에 남는다",
                 not shown["dialogs"] and bool(f) and f["id"] == APPLY_ID, (shown, f))
        s.page.click(apply, force=True)       # aria-disabled 버튼 — playwright의 누를 수 있는지 검사(enabled)를 건너뛰고 진짜로 누른다
        s.page.wait_for_timeout(500)
        f, shown = focus(s), windows(s)
        s.expect(f"[{lang}] 마우스로 눌러도 저장하지 않는다(PUT /api/config 없음)", "PUT /api/config" not in s.since(mark), s.since(mark))
        s.expect(f"[{lang}] 마우스로 눌러도 창이 뜨지 않고 포커스는 [설정 적용]에 남는다",
                 not shown["dialogs"] and bool(f) and f["id"] == APPLY_ID, (shown, f))
        close_windows(s)


def check_leave_tab_asks_for_unsaved_input(s: Session) -> None:
    """저장하지 않은 입력(unsaved.js) — 캐릭터 탭 프로필 이름 칸에 적으면 그 탭 버튼에 점(.unsaved), 홈 탭 버튼을 누르면 '저장하지 않은 입력을
    두고 다른 탭으로 갈까요?' 창([이 탭에 머물기]·[다른 탭으로 가기] — 무엇을 저장하지 않았는지 말한다), 머물면 캐릭터 탭과 적던 글이
    그대로, 칸을 비우면 점이 사라진다. 저장 요청은 없다(관리 서버에 알리기 POST /api/ui/dirty만 — 브라우저 안에서 답한다). 한국어·영어."""
    field = f"#{PROFILE_NAME_ID}"
    for lang in LANGS:
        words = TEXTS[lang]
        boot(s, lang=lang, tab="character")
        mark = len(s.answered)
        s.expect(f"[{lang}] 처음에는 캐릭터 탭 버튼에 점이 없다", has_class(s, nav("character"), "unsaved") is False,
                 s.page.get_attribute(nav("character"), "class"))
        s.page.fill(field, TYPED_NAME)
        s.page.wait_for_timeout(600)
        s.expect(f"[{lang}] 프로필 이름을 적으면 캐릭터 탭 버튼에 점(.unsaved)", has_class(s, nav("character"), "unsaved") is True,
                 s.page.get_attribute(nav("character"), "class"))
        s.page.click(nav("monitoring"))
        opened = wait_any_dialog(s)
        d = dialog_state(s)
        if not s.expect(f"[{lang}] 홈 탭 버튼을 누르면 묻는 창이 뜬다", opened and bool(d), {"active": s.page.evaluate(ACTIVE_TAB_JS)}):
            # 묻지 않고 떠났다 — 적은 글을 지워 다음 페이지 읽기에 떠날 때 경고가 남지 않게 한다(캐릭터 탭으로 돌아가 비운다)
            s.page.click(nav("character"))
            s.page.wait_for_timeout(300)
            s.page.fill(field, "")
            continue
        s.expect(f"[{lang}] 창 제목", d["title"] == words["leave_title"], d["title"])
        s.expect(f"[{lang}] 버튼 — [{words['leave_stay']}]·[{words['leave_go']}]",
                 d["cancel"] == words["leave_stay"] and d["confirm"] == words["leave_go"], (d["cancel"], d["confirm"]))
        s.expect(f"[{lang}] 무엇을 저장하지 않았는지 말한다", d["items"][:1] == [words["leave_item"]], d["items"])
        s.page.click("#dialog-root .dialog-cancel")
        s.page.wait_for_timeout(400)
        active, f = s.page.evaluate(ACTIVE_TAB_JS), focus(s)
        s.expect(f"[{lang}] [{words['leave_stay']}] — 캐릭터 탭에 머문다", active == "character" and not windows(s)["dialogs"], active)
        s.expect(f"[{lang}] [{words['leave_stay']}] — 적던 글이 그대로다", s.page.input_value(field) == TYPED_NAME, s.page.input_value(field))
        s.expect(f"[{lang}] 머문 뒤 포커스가 body가 아니다", not_body(f), f)
        s.page.fill(field, "")
        s.page.wait_for_timeout(600)
        s.expect(f"[{lang}] 칸을 비우면 점이 사라진다", has_class(s, nav("character"), "unsaved") is False,
                 s.page.get_attribute(nav("character"), "class"))
        s.expect(f"[{lang}] 저장 요청이 없다(관리 서버에 알리기만 — 브라우저 안에서 답했다)", s.writes_since(mark) == [], s.writes_since(mark))
        close_windows(s)


# 검사 표 — 이름 → 함수(--check로 고른다). 순서대로 돈다
CHECKS = {
    "dialog_double_click": check_dialog_double_click,
    "dialog_esc_over_modal": check_dialog_esc_over_modal,
    "dialog_opening_enter": check_dialog_opening_enter,
    "dialog_reverse_stacking": check_dialog_reverse_stacking,
    "filepicker_double_click_and_held_enter": check_filepicker_double_click_and_held_enter,
    "apply_blocked_when_nothing_changed": check_apply_blocked_when_nothing_changed,
    "leave_tab_asks_for_unsaved_input": check_leave_tab_asks_for_unsaved_input,
}


# ── 실행 ─────────────────────────────────────────────────────────────────────
def run_checks(base_url: str, names) -> dict:
    """playwright 크로미움 창 하나로 고른 검사를 차례로 돌려 결과(new_result 꼴)를 돌려준다. /api/ 요청은 모두 Session.handle_route를 거친다.
    브라우저를 띄우지 못하면 예외(main이 2로 끝낸다)."""
    from playwright.sync_api import sync_playwright

    s = Session(base_url)
    with sync_playwright() as p:
        browser = p.chromium.launch()
        try:
            context = browser.new_context(viewport={"width": VIEWPORT[0], "height": VIEWPORT[1]})
            s.page = context.new_page()
            s.page.set_default_timeout(TIMEOUT_MS)
            s.page.on("dialog", s.on_dialog)
            s.page.on("pageerror", s.on_page_error)
            s.page.route("**/api/**", s.handle_route)
            for name in names:
                s.run(name)
        finally:
            browser.close()
    return s.result


def print_summary(result: dict, out: Path, code: int) -> None:
    """사람이 읽는 요약 — 실패한 확인·못 한 검사를 줄마다, 끝에 개수와 종료 코드."""
    for line in result["failures"]:
        print("  실패", line)
    for name, status in result["checks"].items():
        if status != "ok":
            print("  못 함", f"{name}: {status}")
    print(f"검사 {len(result['checks'])}개 — 확인 통과 {len(result['passes'])} · 실패 {len(result['failures'])} · "
          f"브라우저 기본 창 {len(result['native'])} · 브라우저 안에서 답한 요청 {len(result['answered'])} → {out} (종료 코드 {code})")


def main(argv=None) -> int:
    """명령줄 — 검사를 돌려 결과 JSON을 저장하고 종료 코드(0 통과·1 실패·2 못 함)를 돌려준다. 모르는 검사 이름이거나 브라우저를 못 띄우면 저장
    없이 2."""
    import check_simple_view      # 같은 폴더 — 스크립트로 실행하면 이 폴더가 sys.path 맨 앞이다
    check_simple_view._utf8_stdout()      # 윈도우 콘솔(cp949)에서 --help·한국어 출력이 멈추지 않게 — parse_args보다 먼저
    parser = argparse.ArgumentParser(description="관리 패널 동작 검사(패널 안 창·저장 모델) — 스펙 2026-10-13 control-panel-ui §9-3")
    parser.add_argument("--base-url", default=DEFAULT_BASE_URL,
                        help="관리 서버 주소 — 따로 띄운 scripts/docs/run_manager.py(쓰고 있는 관리 패널과 다른 포트)")
    parser.add_argument("--out", required=True, help="결과 JSON 파일(.superpowers/ui-audit/ 아래 권장 — git 추적 밖)")
    parser.add_argument("--check", action="append", metavar="NAME",
                        help=f"돌릴 검사(여러 번 줄 수 있다, 기본은 전부): {', '.join(CHECKS)}")
    args = parser.parse_args(argv)
    try:
        names = select_checks(args.check)
    except ValueError as e:
        print(e)
        return 2
    try:
        result = run_checks(args.base_url, names)
    except Exception as e:  # noqa: BLE001 — playwright가 없거나 브라우저를 못 띄우면 '검사를 못 했다'
        print(f"검사를 못 했습니다 ({type(e).__name__}): {(str(e).splitlines() or [''])[0]}")
        return 2
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(result, ensure_ascii=False, indent=1), encoding="utf-8")
    code = exit_code(result)
    print_summary(result, out, code)
    return code


if __name__ == "__main__":
    raise SystemExit(main())
```


- [ ] **Step 4: 테스트가 통과하는지 확인**

Run(저장소 루트): `$PY -m pytest scripts/ui -q -p no:cacheprovider`
Expected: PASS — `190 passed, 2 skipped`(`test_check_panel_behavior.py` 44)

자체 점검: playwright 없이 — `$PY scripts/ui/check_panel_behavior.py --out <스크래치 폴더>/b.json` → `검사를 못 했습니다 (ModuleNotFoundError): …`, 종료 코드 2, 파일을 쓰지 않는다. `--check nope` → 고를 수 있는 이름 목록과 종료 코드 2. 실제 서버에 대고 돌리는 것은 Task 14.

- [ ] **Step 5: 커밋**

```bash
git add scripts/ui/check_panel_behavior.py scripts/ui/test_check_panel_behavior.py
git commit -m "feat(tools): 저장소 안 브라우저 점검 check_panel_behavior.py — 패널 안 창(두 번 누르기·모달 위 Esc·창을 연 Enter·거꾸로 겹친 창·파일 고르기 두 번 누르기와 누르고 있는 Enter)과 저장 방식(바뀐 것이 없을 때 [설정 적용]·저장하지 않은 입력을 두고 떠나기) 일곱 검사, 쓰기 요청은 브라우저 안에서 답하고 파일 목록은 가짜, 종료 코드 0/1/2

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 14: 마무리 확인 — 넓은 테스트, 확인용 관리 패널에서 수집기·동작 점검기, 캡처(커밋 없음)

- [ ] **Step 1: 넓은 테스트(이 계획에서 한 번)**

이 계획이 고친 서버 모듈을 부르는 테스트 폴더·파일만(서버 테스트 전체는 돌리지 않는다 — 작업 환경의 CPU 규칙):

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager tests/llm tests/runtime/test_failure_diagnosis.py tests/llamacpp/test_llamacpp_backend_select.py tests/speech/test_tts_launcher.py tests/speech/test_tts_speed.py -q -p no:cacheprovider`
Expected: PASS — `2313 passed, 1 skipped`(계획 검증 기록의 '넓은 묶음')

Run(저장소 루트): `$PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider`
Expected: PASS — `235 passed, 2 skipped`

Run(저장소 루트): `$PY scripts/ui/check_client_copy.py`
Expected: 종료 코드 0, `새 위반 0`(Task 6의 '관리 서버' 규칙이 캐릭터 앱 문구 게이트에 새 위반을 만들지 않는다).

테스트가 저장소에 빈 폴더(`OpenMascotAI_Server/audio_files`·`temp_images`)를 만들면 `git status --short`에 보이지 않는지 확인한다(무시 목록에 있다 — 보이면 지운다).

- [ ] **Step 2: 확인용 관리 서버 띄우기(포트 3986, 실제 데이터 — 읽기만)**

실제 관리 패널(`openmascotai.py`, 3990~4009)과 겹치지 않게 **3986**을 쓴다(수집기·동작 점검기의 기본 주소). 먼저 비어 있는지 본다(PowerShell): `Get-NetTCPConnection -LocalPort 3986 -State Listen -ErrorAction SilentlyContinue` — 결과가 없어야 한다(다른 작업이 쓰고 있으면 멈추고 보고한다). 기동 점검을 끈 확인용 실행기를 저장소 밖(자기 스크래치 폴더)에 Write 도구로 만든다 — 저장소 경로를 인자로 받는다(Step 7에서 스크래치 복사본에도 쓴다). **끌 때는 띄울 때 받은 프로세스 번호(PID)만 쓴다** — 다른 작업도 같은 이름의 실행기를 띄우므로 스크립트 이름으로 골라 끄면 남의 확인 서버까지 꺼진다.

`<스크래치 폴더>/probe_run_manager.py`:

```python
# 확인용 관리 서버 — scripts/docs/run_manager.py와 같지만(HTTP만, 창 없음) 기동 점검(데이터 자동 백업·서버 자동 시작·
# 업데이트 확인)을 끈다(run_startup_checks=False) — 화면만 보는 확인이라 data/에 아무것도 쓰지 않고 서버도 켜지 않는다.
# 사용: python probe_run_manager.py --repo <저장소 루트> --port 3986
import argparse
import sys


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--repo", default="C:/Users/RPIO_DEV_EX/Documents/GitHub/OpenMascotAI")
    parser.add_argument("--port", type=int, default=3986)
    args = parser.parse_args()
    sys.path.insert(0, args.repo + "/scripts/docs")
    import run_manager as rm  # 가져오는 순간 작업 폴더·sys.path·FFmpeg 경로가 그 저장소의 run_manager.py와 똑같이 맞춰진다
    rm.uvicorn.run(rm.create_app(run_startup_checks=False), host="127.0.0.1", port=args.port, log_level="warning")


if __name__ == "__main__":
    main()
```

Run(PowerShell — 띄우고 PID를 적어 둔다):
`$probe = Start-Process -FilePath "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe" -ArgumentList "<스크래치 폴더>/probe_run_manager.py", "--port", "3986" -WindowStyle Hidden -PassThru; $probe.Id`
몇 초 뒤 `Get-NetTCPConnection -LocalPort 3986 -State Listen -ErrorAction SilentlyContinue | Select-Object OwningProcess`에 그 PID가 보이면 준비됐다.

- [ ] **Step 3: 브라우저로 이 계획이 바꾼 화면 보기(실제 데이터 — 저장하지 않는 동작만)**

**이 서버는 실제 데이터를 쓴다 — [설정 적용]·[저장]·[프로필로 저장]·[다시 시작]과 창의 하는 일 버튼은 누르지 않고, 키 칸에 키를 넣지 않고, 기억 탭은 열지 않는다.** 주소창의 `?view=`·`?lang=`는 그 창에서만 쓰고 저장하지 않는다. 개발자 도구(콘솔·네트워크)를 열어 둔다.

`http://127.0.0.1:3986/?view=simple&lang=ko`:
1. 새로 읽은 뒤 포커스: 사이드바 아래 언어 버튼(`한국어 / English`)을 누른다 — 주소창에 `?lang=`가 있어 설정을 저장하지 않고 주소만 바꿔 새로 읽는다. 영어로 다시 그려지면 포커스가 그 언어 버튼에 있다 — Tab을 누르면 그다음 칸으로 가고 문서 맨 앞(body)에서 시작하지 않는다. 한 번 더 눌러 한국어로 돌린다. F5 같은 브라우저 새로 고침은 처음 연 것과 같아 포커스를 옮기지 않는다(브라우저 기본 — 이 계획이 고친 것은 패널이 스스로 새로 읽는 경우다).
2. 정보 탭 소개 줄이 "캐릭터의 성격·목소리·기억을 맡고, 캐릭터 앱이 여기에 접속합니다. …"(배너의 첫 말을 되풀이하지 않는다).
3. 대화 모델 탭 '대화 모델' 드롭다운·'캐릭터 말투(LoRA)' 드롭다운 풍선에 GGUF·mmproj·`.lora.gguf`가 없다.

`http://127.0.0.1:3986/?view=advanced&lang=ko`:
4. '기록·진단' 탭의 두 로그 카드 이름이 '서버 기록'·'대화 모델 기록', [진단 로그 파일] 풍선도 "서버 기록을 …"(체크는 누르지 않는다).
5. 대화 모델 탭 '성능·메모리' 이름표 "컨텍스트 (대화 길이)"·"캐시 양자화 (대화 캐시 압축)"·"GPU 레이어 (그래픽카드에 올릴 층 수)"·"CPU 스레드"(덧붙이지 않음)·"빠른 생성 (MTP)"(덧붙이지 않음), 생성 파라미터 "Temperature (창의성)" 등. 쉬운 이름은 흐린 보통 굵기.
6. 대화 모델 탭 맨 위 처리 방식이 '외부 서비스'면 그 화면 '외부 서비스' 카드의 서비스 드롭다운을 다른 서비스로 바꿔 본다 → 키 칸 옆 힌트가 그 서비스의 저장 상태(저장된 키가 있으면 "••••" 꼴)를 바로 보인다. 원래 서비스로 되돌린다([설정 적용]은 누르지 않는다 — 사이드바 [변경 취소]로 버려도 된다).

`?view=simple&lang=en`·`?view=advanced&lang=en`으로 2·4·5를 한 번씩 — 영어(Server log · Chat model log · "Context (Chat length)").

브라우저 기본 창(주소가 찍힌 회색 창)은 어디서도 뜨지 않는다. 콘솔에 빨간 오류가 없다.

- [ ] **Step 4: 금지어 0건(수집기 — 상태 다섯)**

Run(저장소 루트 — uv 경로는 작업 환경 참고):
`uv run --quiet --offline --with "playwright==1.63.0" python scripts/ui/collect_panel.py --base-url http://127.0.0.1:3986 --out .superpowers/ui-audit/after-8.json`

Expected: 종료 코드 0 — 상태 다섯 × 한국어·영어, 기본 화면 금지어 0건. 끝 줄의 "서버로 보내지 않고 브라우저가 답한 쓰기 요청 N건(…)"은 `POST /api/ui/dirty`·`POST /api/llm/vram-estimate`·`WS /ws` 같은 것뿐이고 "브라우저 기본 창 0개". 1이면 걸린 글을 그대로 보고하고 멈춘다(그 글을 고치는 것은 이 계획 밖의 결정이다 — 허용 목록에 넣지 않는다). 2(`수집 실패 (…)`)면 3986 서버가 떠 있고 첫 화면이 다 그려지는지 확인해 한 번 더, 그래도 2면 멈추고 그 줄을 보고한다.

- [ ] **Step 5: 패널 동작 점검(동작 점검기 — 일곱)**

Run(저장소 루트):
`uv run --quiet --offline --with "playwright==1.63.0" python scripts/ui/check_panel_behavior.py --base-url http://127.0.0.1:3986 --out .superpowers/ui-audit/after-8-behavior.json`

Expected: 종료 코드 0 — 끝 줄 "검사 7개 — 확인 통과 N · 실패 0 · 브라우저 기본 창 0 · …"(`native`에 떠날 때 경고만 있을 수 있다). 1이면 실패한 확인 줄을 그대로 보고하고 멈춘다. 2면 `checks`의 `error: …`를 보고 한 번 더, 그래도 2면 멈추고 보고한다.

- [ ] **Step 6: 관리 서버 끄기**

Step 2에서 적은 PID만 끈다(PowerShell): `Stop-Process -Id <Step 2의 PID> -Force -Confirm:$false`.
PID를 잃었으면 명령 줄에 **자기 스크래치 폴더 경로**와 `--port 3986`이 모두 든 프로세스만 확인한 뒤 그 번호를 끈다 — `Get-CimInstance Win32_Process -Filter "Name='python.exe'" | Where-Object { $_.CommandLine -like '*<스크래치 폴더>*probe_run_manager.py*--port*3986*' } | Select-Object ProcessId, CommandLine`. 스크립트 이름만으로 고르지 않는다.
그 뒤 `Get-NetTCPConnection -LocalPort 3986 -State Listen -ErrorAction SilentlyContinue` 결과가 없어야 한다.

- [ ] **Step 7: 캡처(스크래치 복사본 — 새 데이터)**

실제 데이터(기억·대화·이름)가 그림에 남지 않게 커밋된 트리를 스크래치 폴더에 풀어 새 데이터로 띄운다(6단계 캡처와 같은 방법):
Run(Git Bash, 저장소 루트): `mkdir -p <스크래치 폴더>/after8_copy && git archive HEAD | tar -x -C <스크래치 폴더>/after8_copy`
Run(PowerShell): `Get-NetTCPConnection -LocalPort 3985 -State Listen -ErrorAction SilentlyContinue`(비어 있어야 한다) → `$copy = Start-Process -FilePath "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe" -ArgumentList "<스크래치 폴더>/probe_run_manager.py", "--repo", "<스크래치 폴더>/after8_copy", "--port", "3985" -WindowStyle Hidden -PassThru; $copy.Id`
Run(저장소 루트): `uv run --quiet --offline --with "playwright==1.63.0" python scripts/docs/shoot_server.py --base-url http://127.0.0.1:3985 --lang ko --out .superpowers/ui-audit/after-8/ko` 와 같은 명령의 `--lang en --out .superpowers/ui-audit/after-8/en`.
Expected: 두 폴더에 탭마다 그림(하위 탭·외부 서비스 화면 포함 — `shoot_server.py`가 정한 목록). 끝나면 `Stop-Process -Id <$copy.Id> -Force -Confirm:$false`로 끄고 포트 3985가 비었는지 본 뒤 `<스크래치 폴더>/after8_copy`를 지운다. `.superpowers/ui-audit/after-8/README.txt`에 기준 커밋·방법(스크래치 복사본·새 데이터·3985)·그림 목록을 적는다(git 추적 밖).

---
## 이 계획에서 정한 것(스펙이 정하지 않은 부분)

자율 진행 규칙(추천안으로 정하고 모두 적는다)으로 정했다 — 바꾸려면 그 Task 전에.

- **Task 나눔(14개)**: 마무리는 서로 기대지 않는 작은 묶음이 많아 한 계획에 두되, 한 Task가 한 가지 일만 하게 나눴다 — 도구(1) → API 키(2) → 다시 시작 깜빡임(3) → 되돌릴 수 있는 세 동작(4) → 서버 문구(5) → 부팅·다시 연결·새로 읽기(6) → 결과는 한 곳(7) → 이름·풍선(8) → 누른 뒤의 틈(9) → 접근성·모양(10) → 주석·스펙·테스트 위생(11) → 수집기(12) → 동작 점검기(13) → 확인(14, 커밋 없음). Task 12·13은 웹 코드에 기대지 않아 앞 Task와 바꿔 해도 되지만, 동작 점검기의 파일 고르기 확인은 Task 9가 끝나야 통과한다.
- **기준 = `32624a91`**: 이 계획은 처음 7단계 끝 `54460354`에서 썼고, 쓰는 동안 들어온 7단계 최종 검토 수정 `559b72ba`와 캐릭터 앱 C1(`9abb6313`까지)·C2(`32624a91`까지) 커밋을 받아 기준을 두 번 옮겼다 — 겹친 곳은 계획 검증 기록의 '기준을 옮기며 맞춘 곳'.
- **키 저장 경로는 없애고 지우기는 둔다**: `PUT /api/llm/api-key`는 7단계 뒤로 부르는 곳이 없고 검증 없는 두 번째 저장 길이다. `DELETE`는 [삭제]가 쓴다. 서비스별 힌트는 `GET /api/config`의 읽기 전용 칸(`API_KEY_HINTS` — 모든 프리셋, 키는 싣지 않고 `secrets.mask` 힌트만)이고 `PUT`은 그 칸을 버린다(돌려보내도 저장하지 않는다).
- **키 문구**: 캐릭터 앱 말풍선에도 그대로 가므로 어느 프로그램인지("관리 패널의 대화 모델 탭")와 [설정 적용] 단계를 넣고, HTTP 번호는 뺀다(할 일이 같다 — 번호는 서버 기록에). 403은 "이 모델을 쓸 권한이 없습니다 — 키와 모델을 확인하세요"로 401과 가른다. 로컬 엔진의 내부 키 거부는 키 문제가 아니라 엔진 문제라 홈 [다시 시작].
- **다시 시작의 상태 틀**: 정지·쉼 동안 `overall`은 "restarting" 그대로(발행은 예전처럼 한 번 — 상태 틀이 바뀌지 않으니 다시 내지 않는다), 서비스를 띄우기 직전에 조용히 "stopped"로 바꿔 첫 부품 램프 프레임이 평범한 '켜는 중'(그때부터 [중지]가 쓰인다 — 대화 모델을 불러오는 수십 초 동안 [중지]를 못 누르면 안 된다).
- **되돌릴 수 있는 세 동작은 묻지 않는다**(공통 설계 §6-2 — 사용자에게 알린 결정, 반대 없음): 결과 줄이 무엇이 바뀌었는지와 되돌리는 길을 말한다. 지우기 셋의 두 번 묻는 창·[삭제] 창들은 그대로.
- **컨셉 만들기 API 실패의 분류는 셋만**: 할 일이 다른 것(사용 한도·모델 없음·연결 실패)만 가르고 나머지는 예전 "잠시 뒤 다시". 404를 모델로 보는 것은 대화 요청에서 주소가 틀렸으면 [연결 확인]이 먼저 막기 때문(연결 확인 `routes/llm_api.py`에 `model_id` 코드를 더하자는 후속은 더하지 않는다 — 연결 확인은 `GET /models`뿐이라 모델 이름을 보지 않는다).
- **부팅 실패 카드는 사유 한 줄**: 연결 실패의 할 일은 공용 문장 하나가 말한다. '관리 서버'는 기본 화면·창·서버 문구의 금지어(`terms.json`)가 되지만 **코드 주석의 '관리 서버'(관리 프로세스를 가리키는 개발 용어)는 그대로 둔다** — 화면 글만 '관리 패널'.
- **사유 없는 응답의 글**: "관리 패널이 처리하지 못했습니다 — 잠시 뒤 다시 해 보세요"(`NO_REASON` — 요청 원문은 `err.message`에 남아 '▸ 자세히'·서버 기록으로).
- **새로 읽은 뒤 포커스 차례**: 넘겨받은 자리(누른 버튼·그 일의 카드 제목) → 지금 탭 버튼. 언어 버튼·프로필 불러오기만 자리를 넘긴다(다른 새로 읽기는 탭 버튼으로 충분하다 — 데이터 탭은 5d부터 그 카드 제목). 패널이 스스로 새로 읽을 때만이다 — 브라우저 새로 고침(F5)은 넘긴 것이 없어 처음 연 것과 같다(브라우저 기본 — 손대지 않는다).
- **알림을 짧게 하는 기준**: 같은 글을 그 자리(목소리 파일 줄·미리 듣기 상태 줄)가 이미 보이면 알림은 개수와 그곳만 말하거나(목소리 파일) 띄우지 않는다(미리 듣기 — 상태 줄은 `role="status"`라 화면 낭독기가 읽는다). 그 밖의 [설정 적용] 경고는 첫 경고만(전부는 서버 기록에).
- **로그 카드 이름만 바꾸고 코드 이름은 둔다**: 화면은 '서버 기록'·'대화 모델 기록', 코드의 채널·id(`system`·`llm`·`mon-sys-*`)와 주석의 "System 로그창"은 그대로(`logs.js` 머리 주석이 말한다).
- **고급 칸 이름표는 바꾸지 않고 쉬운 이름을 덧붙인다**: 5a 결정(고급 화면은 기술 이름 그대로 — 찾는 사람이 쓰는 이름)을 지키면서 숨긴 값 알림과 잇는다. 이름표와 쉬운 이름이 서로를 품으면(대소문자 무시) 덧붙이지 않는다. 부팅 때 한 번(언어를 바꾸면 페이지를 새로 읽는다).
- **대화 내보내기 형식 'JSON (다른 프로그램용)'**(계획을 검증하며 수집기에서 찾음 — Task 8): 고르지 않은 선택지의 "JSON (.json)"이 개발 파일 이름 규칙에 걸린다. 허용 목록에 넣지 않고 쓰임새로 부른다. 확장자를 모두 빼지는 않는다 — ".md"·".txt"는 규칙에 걸리지 않고 메모장으로 열 사람에게 쓸모가 있다. 받은 파일 이름에는 그대로 `.json`이 붙는다.
- **풍선 문구 게이트의 범위**: 기본 화면 조각과 `index.html`의 고정 풍선만. 폴더 이름 `Models/LLM`은 탐색기에 그대로 보이는 이름이라 빼고 본다. 고급 카드 풍선(빠른 생성·SWA·분할 방식 등)은 기술 이름을 그대로 둔다.
- **누른 뒤의 틈**: 홈 [다시 시작]은 5초까지 바쁨(상태 프레임이 오면 바로 푼다), 컨셉 첫 줄은 0.3초 기다림, 데이터 탭은 같은 카드의 진행 줄을 덮지 않음, 기억 고치는 줄은 저장 중 친 글을 남김, 창을 닫은 Enter의 반복은 버림(`focusBack`에 한 번 — 세 창 모두). 같은 틈의 [지금 업데이트]는 그대로 둔다 — 누를 때마다 창이 먼저 묻고, 진행 중이면 서버가 409로 거절해 두 번 시작하지 않는다.
- **연결 끊김 배너는 잠그지 않는다**: 누를 것이 없는 `role="status"` 줄이라 창의 포커스 가두기와 겹치지 않는다(화면 낭독기가 끊김을 바로 읽는다).
- **값이 든 접기는 펼치기만**: 설정을 받을 때(부팅·[변경 취소]·프로필 불러오기 뒤 새로 읽기) 값이 있으면 펼치고 닫지는 않는다.
- **③의 빈 칸**: 둘 다 비었으면 캐릭터 이름 칸(위에 있다), 이름만 있으면 컨셉 칸.
- **주석 정리의 범위**: 옛 탭 이름으로 "지금 어디"를 말하는 주석만 고친다 — 내력("예전 ○○ 탭에서 옮겨 왔다")·코드 id(`tab-sql`·`mon-*`·`logs-*` — id 접두사는 정리하지 않기로 정한다: 테스트·설명서가 쓰는 계약이고 사용자에게 보이지 않는다)는 그대로(3차 정리 뒤 '정리 작업 재제안 금지').
- **진단 목록은 공용 도우미 하나**: `tests/diagnosis_rules.py`(tests 폴더 맨 위 — `wavgen.py`와 같은 방법). 게이트가 모든 진단 이름을 보는지 지키는 테스트는 처음부터 통과한다 — 일부러 깨 보는 확인을 Task 11에 적었다.
- **수집기**: 쓰기 요청은 모두 브라우저 안에서 답한다(예외 하나 — 그래픽카드 메모리 예상은 카드 한 장의 예상으로 답해 평소 문장도 검사한다), 소켓은 서버 → 페이지만, 떠날 때 경고는 받아 준다(다음 페이지 읽기가 막히지 않게 — 저장하는 일은 없다), 상태·언어마다 새 브라우저 문맥, 접기는 누르지 않고 `open`을 켠다, 사이드바는 평소 상태에서만, 가짜 상태는 서버가 실제로 보내는 원문만 쓴다(테스트가 대조), 기본 주소 3986.
- **동작 점검기**: 검사 일곱, 1~5는 한국어만(시험용 창 글은 끼워 넣은 글), 6·7은 한국어·영어, 시험 요소는 데이터 탭에 끼워 넣는다(6단계 스모크와 같은 자리 — 정적 구역이라 다시 그려지지 않는다), 페이지 오류는 참고만(가짜 답을 받은 곁가지 오류일 수 있다), [설정 적용]은 `aria-disabled`라 `force` 누르기, 기본 주소 3986.
- **캡처는 스크래치 복사본에서**: 실제 기억·대화·이름이 그림에 남지 않게(6단계 캡처와 같은 방법 — 커밋된 트리를 풀어 새 데이터로 3985에). 확인용 실제 데이터 서버(3986)는 수집기·점검기·눈으로 보기만.

---
## 이 단계가 하지 않는 것

- **사용설명서(덩어리 3)**: 이 계획이 바꾼 이름·문구(로그 카드 '서버 기록'·'대화 모델 기록', 확인 창이 없어진 [저사양]·[원래대로]·컨셉 만들기, 부팅 실패 카드, 키 문구)와 앞 단계가 남긴 설명서 항목(`api-mode.md`·SHOTLIST의 [키 저장], `maintenance.md`·`character.md`·`memory.md`·`monitoring.md`·`library.md`, 떠나기 창·점의 두 뜻·바로 저장·목소리 파일 문구)은 덩어리 3에서. README 히어로·캐릭터 앱 About 배너의 "모든 AI 추론은 로컬 GPU에서"와 서버 정보 탭의 어긋남도 덩어리 3(공개 파일)·덩어리 2.
- **캐릭터 앱(덩어리 2)**: 캐릭터 앱이 서버 키 문구(Task 2)를 어떻게 보이는지, 화자 모델 문구의 '라이브러리 탭', 대화 기록 창의 백업 실패 사유 등.
- **기능 최적화(2단계)**: llama.cpp 새 버전 백그라운드 재확인(지금은 기동 때 한 번), [전부 받기]의 서버 일괄 플래그(항목 사이에 잠깐 한가해진다), 네트워크가 바뀌면 다시 읽는 주소 목록 끝점, 다른 기기에서 브라우저로 관리 패널 열기.
- **동작을 바꾸지 않는 정리**(3차 정리 뒤 '정리 작업 재제안 금지'): 탭이 보이는지 보는 도우미 여섯을 하나로(`devicesShown`·`logsShown`·`monitoringShown` 등), 진단 두 버튼의 window 이벤트 다리와 모듈마다의 `report`·`log` 래퍼 공용화, id 접두사 정리(정하지 않기로 정했다 — 이 계획에서 정한 것).
- **구조를 바꾸는 배치**: 목소리·듣기 탭의 카드 차례를 스펙 §4-2(목소리 → 듣기 → 고급: 목소리 그래픽카드·감정 분석·인식 모델)대로 하려면 두 모듈이 그리는 자리를 섞어야 하고, 대화 모델 탭 '대화 기능' 카드는 고급을 켜면 고급 카드 아래로 간다 — 기본 화면에는 영향이 없어 사용자 확인 뒤 따로.
- **사례가 없거나 고르기로 남긴 것**: 거의 동시에 두 자식이 죽으면 나중 진단이 먼저 진단을 덮음(실측 사례 없음 — 검토로 남긴다), 서버가 VPN 주소에 `vpn: true`를 다는 것(선택 — 기기 연결 탭은 어댑터 이름과 VPN 안내를 이미 보인다), 받은 캐릭터 말투에 "(Gemma4 E2B용)" 힌트(선택), 캐릭터 말투를 고른 직후 "아래 합친 모델 줄…"이 잠깐 보임(문장은 맞다), 되돌리는 동안 컨셉 만들기 거절 문구(5d가 '선택'으로 미룸 — [서버 잠시 멈추기]로 풀린다), 1024px 영어에서 다운로드 표 고정 열이 "Character style (LoRA)" 머리 일부를 가림(표 구조 — 따로), 줄 선 창이 열린 동안 앞 처리의 포커스 이동이 사라짐·입력 창 값이 최대 길이보다 길 때 자르지 않음·창 제목의 사용자 데이터 표시·표를 다시 그린 뒤 바쁨을 다시 거는 공용 도우미(지금 그런 경우가 없다 — 대화 제목은 40자 이하), 테스트 `_setting_marks`의 `f.key` 보강(바란 것이 기록에 없다), 고정 주소 확인을 사설 IPv4 밖으로(서버가 사설 주소만 싣는다 — 그대로).
- **깨지기 쉬운 테스트 전부를 바꾸기**: 소스 줄을 고정하는 테스트의 위험은 Task 13의 브라우저 점검으로 짝을 만든 것까지. 나머지 고정(`main.count("logs.appendLog(") == 4` 등)은 그 코드를 고칠 때.
- **사용자가 정한 것·재제안 금지**: venv·설치 스크립트, 유휴 30fps 절감, 깃북 원문 전환, 방화벽 자동 등록, PC 음성 채팅 웨이크워드, 네이버·카카오·공식 검색 API, 비전·유료 역이미지 검색, 감정 카드 그림자, 트레이·말풍선 배치 되돌리기, 여러 기기 동시 출력 대책, 캐릭터 앱이 서버를 켜는 것, 캐릭터 영어 이름(사용자 결정 "Lucia").
- **실측**(사람 손·실기): NVDA로 점·창·상태 줄 읽기, 한글 입력기의 Enter/Esc, 실제 서버로 컨셉 만들기·외부 서비스 키 넣기·[설정 적용], 실제 연결 끊김 때 배너 읽기 — 실측 목록으로 넘긴다(Task 14는 저장하지 않는 동작만 본다).

---
## 계획 검증 기록(2026-10-16)

- **기준**: HEAD `32624a91`(7단계 최종 검토 수정 `559b72ba` + 캐릭터 앱 C1·C2 커밋 `9189d913`~`32624a91`)의 `git archive` 복사본 — 웹 계약 201·기본 화면 문구 게이트 14·번역 게이트 44·`scripts/ui` 106 + 1 건너뜀, 웹 번역 표 1702개, 캐릭터 앱 문구 게이트 `위반 267건 · 기준치 267건`.
- **기준을 옮기며 맞춘 곳**: 이 계획은 처음 7단계 끝 `54460354`에서 썼고 그 기준의 스크래치 저장소에 13 Task를 쓰며 Task마다 빨강/초록을 확인했다. 쓰는 동안 `559b72ba`와 캐릭터 앱 C1 커밋이 들어와 `9abb6313`으로, 다시 C2 커밋(`dc872e44`~`32624a91`)이 들어와 `32624a91`로 옮겼다. 첫 번째에 겹친 곳(그 커밋 쪽이 이 자리를 또 고치면 여기부터 본다): `main.js`의 import 줄(`notify, rewriteNotice`·`reloadLossLines` — Task 6·7의 '바꾸기 전'), 실패 카드 `failureCard`의 위 주석과 [다시 시도](`retryLoad` — Task 6이 '▸ 자세히' 틀과 새 `prependFailure`를 더하는 자리), 창을 여는 곳 표의 `main.js` 8 → 9(`retryDialog` — Task 4의 `DIALOG_SITES`). 두 번째(C2 — 관리 패널 쪽은 캐릭터 앱 화면 이름 `client_screens.js`·그 테스트·번역 표 +3 −2, 그리고 `client_copy_gate.json` 기준치 272 → 267)는 모든 패치를 새 기준에 다시 얹어 보니 '바꾸기 전'이 하나도 움직이지 않았다 — 바뀐 것은 숫자뿐이다: 번역 표 개수가 Task마다 1개씩 많고(1702 → … → 1702), Task 6·14의 캐릭터 앱 문구 게이트 줄이 `위반 267건 · 기준치 267건`. Task 6이 `terms.json`의 '관리 패널' 용어에 더하는 '관리 서버'·'management server' 금지는 그 게이트도 읽지만, 캐릭터 앱 파일에는 두 낱말이 없어(`OpenMascotAI_Client`의 `.cs`·`.json`·`.unity`·`.prefab` 검색 0건) 새 위반이 생기지 않는다 — Task 6과 Task 14 모두 `새 위반 0 · 고쳐짐 0`. 기준을 옮긴 뒤 아래를 모두 다시 했다.
- **코드를 먼저 쓰고 계획을 그 차이에서 만들었다**: 스크래치 git 저장소에 Task마다 커밋하며 코드를 쓰고(`t0` = 기준, `t1`~`t13`), 계획의 편집은 그 커밋 차이에서 만들었다 — 같은 파일의 편집은 위에서 아래로, '바꾸기 전'은 그 시점에 정확히 한 번 나올 때까지 앞뒤 줄을 붙이고 빈 줄로 시작하거나 끝나지 않게 했다. 파일 끝에 붙는 것은 덧붙이기, 새 파일 4(`voice_file_notes.js`·`tests/diagnosis_rules.py`·`check_panel_behavior.py`와 그 테스트), 통째로 쓰는 파일 2(수집기와 그 테스트 — 앞 내용의 sha256), 번역 표는 도구로. 수집기·동작 점검기의 첫 판은 이 계획을 쓰며 따로 맡겨 만들고(브라우저 없이 — 순수 함수와 playwright 대역 테스트), 받은 뒤 기본 주소(3986)·서비스별 키 힌트(Task 2)·풍선 게이트 주석(Task 8)·NUL 이스케이프 없는 테스트 글로 맞췄다.
- **재생(계획 글 그대로)**: `verify_plan.py --node --redfull`, 기준 복사본 — 편집 246곳·덧붙이기 16·새 파일 4·통째로 2·번역 8번·실행 2번(`check_client_copy.py`). 편집은 모두 그 시점에 줄 단위로 정확히 한 번 나왔고, 통째로 쓰는 두 파일의 앞 내용 sha256이 맞았고, '바꾸기 전'·'바꾼 뒤'·새 코드에 `\u`가 없다. 번역 `sync`는 `web: +4 −5`·`+3 −14`·`+17 −12`·`+7 −5`·`+2 −0`·`+10 −9`·`+1 −0`·`+1 −0`(1702 → 1701 → 1690 → 1695 → 1697 → 1699 → 1700 → 1701 → 1702개), 매번 `missing web` = `[]`. Task마다 고친 JS의 Node ESM 문법 검사 통과(49번 — 겹친 파일 포함). 끝 상태는 스크래치 저장소의 Task 13 커밋과 파일 단위로 같다(`diff -r`). 새 문구 45개·지운 문구 45개·영어만 다듬은 기존 줄 5개 — 한국어·영어 모두 한 줄에 대시가 많아야 하나. 재생 결과 `문제 없음`.
- **빨강/초록**(각 Task에 적힌 명령 그대로 — 빨강은 앞 시점에 그 Task의 테스트만 얹고 파일 전체로 돌려 실패한 이름까지 각 Task의 Step 2와 대조했다): Task 1 `1 failed, 35 passed` → `151 passed, 1 skipped`, Task 2 `8 failed, 341 passed` → `476 passed`, Task 3 `2 failed, 99 passed` → `131 passed`, Task 4 `8 failed, 194 passed` → `216 passed`, Task 5 `12 failed, 326 passed` → `371 passed`, Task 6 `5 failed, 198 passed`·`3 failed, 82 passed` → `218 passed`·`154 passed, 1 skipped`, Task 7 `3 failed, 367 passed` → `370 passed`, Task 8 `11 failed, 225 passed` → `236 passed`, Task 9 `3 failed, 221 passed` → `224 passed`, Task 10 `4 failed, 221 passed` → `225 passed`, Task 11(지키는 테스트) `360 passed` → `429 passed`(일부러 깨면 `1 failed`), Task 12 `39 failed, 7 passed, 2 skipped` → `146 passed, 2 skipped`, Task 13 수집 오류 `1 error`(모듈 없음) → `190 passed, 2 skipped`, 번역 게이트 매 Task `45 passed`(Task 1부터). 웹 계약 201 → 202(Task 2) → 203(6) → 204(7) → 205(8) → 206(9) → 207(10) → 208(11), 문구 게이트 14 → 15(5) → 18(8) → 19(11).
- **넓은 묶음(Task 14 Step 1)**: `2313 passed, 1 skipped`(서버), `235 passed, 2 skipped`(scripts). 한 번은 서버 테스트 전체도 돌렸다(한 프로세스, 약 2분 30초) — 기준 `5312 passed, 8 skipped` → 끝 `5337 passed, 8 skipped`, 실패 0. 넓은 묶음 밖에서 깨지는 테스트는 없다.
- **무거운 검증에서 찾아 계획에 고친 것**(모두 그 Task 안에서 — 허용 목록은 쓰지 않았다): (1) Task 5 — 넓은 묶음에서 `tests/manager/test_autostart.py::test_autostart_route_explains_a_registry_failure`가 깨졌다(Windows 시작 프로그램 등록 실패를 예전 틀 "…등록하지 못했습니다 — {0}"으로 고정). 그 테스트를 새 기대(쉬운 한 줄·원문은 `tech`)로 바꾸는 편집을 Step 1에 더하고 Task 5의 테스트 명령에 넣었다 — 빨강 `11 failed, 302 passed` → `12 failed, 326 passed`, 초록 `346` → `371 passed`. (2) Task 8 — 수집기(상태 다섯 × 두 언어)가 데이터 탭 '대화 내보내기' 형식의 고르지 않은 선택지 "JSON (.json)"을 개발 파일 이름 규칙(`dev-file`, 한국어·영어 두 줄)으로 잡았다. Task 12의 수집기가 모든 선택지를 모으며 처음 보인 글이고, 한글이 없는 라벨이라 번역 키가 아니어서 정적 게이트에도 없었다 → "JSON (다른 프로그램용)"(`// loc-key`, 영어 "JSON (for other programs)"), 데이터 탭 문구 게이트가 형식 표(`FORMATS`)를 표째로 본다 — 그 게이트의 빨강이 수집기와 같은 두 줄이다. Task 8 빨강 `10 failed, 226 passed` → `11 failed, 225 passed`, `fill` 14 → 15개, 번역 표 개수가 Task 8부터 1개씩 많다. (3) Task 14 Step 3의 1번 — "F5로 새로 읽으면 포커스가 탭 버튼"은 계획이 고친 것이 아니었다(브라우저 새로 고침은 넘긴 것이 없어 처음 연 것과 같다 — 브라우저 기본). 패널이 스스로 새로 읽는 경우를 보도록 주소창 `?lang=` 창의 언어 버튼(저장하지 않는다)으로 바꾸고, Task 6 설명과 '정한 것'에 범위를 적었다.
- **Task별 브라우저 스모크**(계획에 넣지 않은 스크래치 스크립트 — 재생 트리를 Task 커밋마다 새 데이터로 풀어 3986에 하나씩 띄우고 헤드리스 크로미움 하나로, 모든 쓰기 요청은 브라우저 안 가짜 답, 소켓은 서버 → 페이지만): 검사 18개·확인 62개 — Task 2 서비스별 키 힌트, Task 4 [저사양]·[원래대로]·컨셉 덮기에 창 없음과 되돌리는 길, Task 6 부팅 실패 카드 두 꼴·새로 읽은 뒤 포커스(넘긴 자리·탭 버튼)·언어 저장 실패, Task 7 [설정 적용] 알림과 목소리 파일 줄·프로필 불러오기 알림·포커스·줄·미리 듣기 실패 한 곳, Task 8 로그 카드 이름·[진단 로그 파일] 풍선·쉬운 이름(한국어·영어)·드롭다운 풍선·영어 소개 줄, Task 9 [다시 시작] 바쁨과 요청 한 번·기억 고치는 줄·데이터 탭 진행 줄·컨셉 첫 줄, Task 10 사용량 기간 묶음·연결 끊김 배너·기기 연결 안내 줄·값이 든 접기·③·그래픽카드 막대. 결과: `t2` 2개(확인 10)·`t4` 3(18)·`t6` 6(30)·`t7` 9(37)·`t8` 10(45)·`t9` 14(54)·`t10` 18(62)·`t13` 18(62) 모두 통과, 브라우저 기본 창 0·페이지 오류 0·콘솔 오류는 가짜로 돌려준 실패 응답(500·502·409)뿐. 기준(`t0`)에서는 같은 스모크가 실패 35·오류 1(옛 [원래대로] 확인 창이 다음 누름을 막는다) — 모든 검사가 기준에서 빨강이다. Task 3(웹은 주석뿐)·Task 5(서버 문구·합친 모델 알림 — 합친 모델 줄은 LoRA가 있는 모델이 있어야 보인다)는 테스트가 본다.
- **수집기·동작 점검기**(계획의 Task 12·13 판 그대로, 마지막 트리를 새 데이터로 3986에): 수집기 `모은 글 1498개 · 위반 0`(상태 다섯 × 한국어·영어 — 언어마다 749), 브라우저가 답한 쓰기 26건(`POST /api/llm/vram-estimate` 16 · `POST /api/ui/dirty` 10), 브라우저 기본 창 0, 종료 코드 0. 동작 점검기 `검사 7개 — 확인 통과 78 · 실패 0 · 브라우저 기본 창 0`, 브라우저 안에서 답한 요청 24(`POST /api/ui/dirty` 14 · `POST /api/llm/vram-estimate` 10), 페이지 오류 0, 종료 코드 0. 같은 두 도구를 기준 트리에 돌리면 수집기는 위 "JSON (.json)" 두 줄(종료 코드 1), 동작 점검기는 `filepicker_double_click_and_held_enter` 하나가 실패한다(누르고 있는 Enter의 반복이 파일 고르기를 다시 연다 — `opens: 2`, Task 13에 적은 예상 그대로, Task 9가 고친다).
- **캡처**: `.superpowers/ui-audit/after-8/`(git 추적 밖) — `ko/`·`en/` 각 14장(`scripts/docs/shoot_server.py`의 탭 목록·추가 장면·가림 규칙을 그대로 쓰되 언어는 주소창 `?lang=`, 쓰기 요청은 브라우저 안에서 답했다 — `shoot_server.py`는 `PUT /api/ui-language`를 서버로 보내므로 직접 돌리지 않았다), 이 계획이 바꾼 동작의 장면 20장, `README.txt`(방법·그림 목록), 결과 JSON 넷(수집기·동작 점검기·스모크·Task별 스모크). 계정 이름(긴 이름·8.3 이름)은 찍기 전에 바꿨고 결과 파일에도 없다. 구현 뒤 Task 14 Step 7이 `ko/`·`en/`을 다시 찍는다.
- **보고만 하는 관찰**(이 계획에서 고치지 않는다): 사이드바 결과 알림은 세 줄에서 말줄임이라 "설정을 저장했습니다 — 재시작 없이 반영됐습니다 · 목소리 파일 1개를 확인하세요(…)"는 셋째 줄 "목소리 파일…"에서 끊긴다(마우스를 올리면 전부 — 예전부터의 알림 규칙). 고급 'SWA 전체 캐시 (--swa-full)' 이름표에는 쉬운 이름이 둘째 괄호로 붙는다("… (--swa-full) (답 시작 지연 줄이기)" — 쉬운 이름은 흐린 글씨라 구별된다).
- **playwright 없는 명령줄**: 수집기·동작 점검기 모두 `ModuleNotFoundError`를 한 줄로 알리고 종료 코드 2, 결과 파일을 쓰지 않는다. 동작 점검기 `--check nope`은 고를 수 있는 이름과 2.
- **실제 저장소**: 이 검증을 마칠 때 HEAD는 `32624a91`(기준과 같다), 작업 트리에는 이 계획 문서(추적하지 않음)뿐이었다. 실제 관리 패널 포트(3990~4009)는 쓰지 않았고(검증하는 동안 그 포트에 듣는 프로세스 없음), Unity는 떠 있지 않았다. 띄운 확인 서버는 띄울 때 받은 PID로만 껐다.

---
## 후속 목록 대조(`.superpowers/ui-audit/followups.md`·`decisions-overnight.md`, 기준 `32624a91`)

후속 목록의 줄을 항목으로 나눠(여러 가지를 담은 줄은 나눴다) 지금 코드와 하나씩 대조했다(7단계 끝 `54460354` 기준, 뒤에 들어온 `559b72ba`까지) — 항목 653: 이미 고친 것 488, 열린 것 144(이 계획이 맡는 것과 미루거나 이 단계 밖인 것), 해당 없음 21(절차 메모·필요할 때만 하는 것).

- **이 계획이 맡는 것**: 머리의 '후속 목록 → Task' 표(Task 1~13). 7단계 최종 검토 목록(저장 결과 훅·받을 주소 모양·[설정 적용] 풍선과 홈 [다시 시작]의 한 판정·다른 처리 방식 화면 알림의 대시·떠나기 창 뒤 다시 보기·실패 카드 [다시 시도]·저장 중 처리 방식 고르기·고급을 끈 뒤 막힌 칸 알림)은 `559b72ba`가 고쳤다(이 계획의 기준에 들어 있다).
- **이미 고친 것(488)** — 고친 커밋(항목 수): `e09a6fc5`(30) · `18423e7b`(1) · `7bf38772`(1) · `c3e6a049`(9) · `a7cd3068`(7) · `4cb9b5d7`(10) · `ed342917`(5) · `8e68f5fb`(3) · `7214881d`(3) · `5f7218cd`(22) · `e7555480`(22) · `5b02cb61`(4) · `14932758`(3) · `09006f06`(6) · `20310793`(5) · `d6591b2d`(3) · `d1026a9d`(4) · `50a3afdc`(5) · `effa75aa`(8) · `3758d4b2`(15) · `74bd075b`(9) · `b8d78a9c`(5) · `a90240f9`(5) · `93b12bec`(1) · `4cc6b110`(2) · `ed729563`(1) · `ceeffe55`·`62627709`(1) · `a3c8ec6e`(7) · `447080c7`(6) · `5b6109e7`(1) · `41c3015e`(2) · `34423e98`(1) · `7852d0b0`(1) · `80537b6d`(7) · `1bea076e`(5) · `c6d9e49e`(3) · `cd97ec15`(7) · `d0f2f15a`(3) · `d642e7a6`(8) · `ff50b846`(4) · `62627709`(6) · `7f3ff470`(2) · `ebe24fe0`(6) · `6841227e`·`27c501a2`(1) · `3cca20ff`(1) · `210dceea`·`34423e98`(1) · `0a5ecb3c`·`65ee5637`(1) · `15a9b590`(2) · `f20d0f3d`(11) · `9b822d14`(10) · `7dca931a`(1) · `004de5c0`(2) · `ebab16fb`(2) · `45c3c06f`(1) · `c6d9e49e`·`a8dfd795`(1) · `c6d9e49e`·`8e68f5fb`(1) · `7dca931a`·`f63e7601`·`15a9b590`(1) · `f63e7601`·`45c3c06f`(1) · `c8d1e96a`(1) · `f63e7601`(1) · `cd97ec15`·`14932758`(1) · `21afdab9`(3) · `4533087f`·`cd97ec15`·`a3c8ec6e`(1) · `a18d92b7`·`14932758`(1) · `a18d92b7`(1) · `a2e42ff5`(5) · `a8dfd795`(1) · `cd97ec15`·`80537b6d`(1) · `c6d9e49e`·`a3c8ec6e`(1) · `1bea076e`·`c6d9e49e`(1) · `4533087f`(1) · `4a4d503a`(18) · `06798610`(19) · `4fedab39`(3) · `f61c6193`(17) · `30052ec7`(4) · `abfd9349`(6) · `27c501a2`(3) · `f3c15165`(1) · `1cc7b4b9`(10) · `30991d1b`(2) · `73a8baaf`(16) · `8129d599`(3) · `cb732c8a`(15) · `a670d70c`(16) · `4ef514e0`(4) · `e6e7a84f`(10) · `54460354`(26). 이 문서에는 커밋별 개수만 둔다(항목마다 지금 코드의 근거 줄까지 대조했다).
- **미루거나 이 단계 밖인 것**: '이 단계가 하지 않는 것'(위) — 덩어리 2(캐릭터 앱)·덩어리 3(설명서)·2단계(기능)·동작을 바꾸지 않는 정리·구조를 바꾸는 배치·사례가 없거나 고르기로 남긴 것·사용자 결정·실측. 대조 중 '이미 고침'으로 보이지만 확인할 실기 항목(실측 체크리스트·NVDA·실서버 [설정 적용])은 메모리의 실측 목록에 남는다.

---
