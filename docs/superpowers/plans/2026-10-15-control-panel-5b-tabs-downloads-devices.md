# 관리 패널 사용자 중심 UI 5b단계 — 탭별 기본 화면: 다운로드 탭 · 기기 연결 탭 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 탭별 기본 화면(스펙 §4)의 둘째 묶음 — ① 다운로드 탭(§4-3): 하위 탭 "필수 파일 · 대화 모델 · 캐릭터 말투(LoRA)"(세그먼트 버튼), 필수 파일 줄 이름은 홈과 같은 쉬운 이름(대화 엔진 (모든 그래픽카드) · 대화 엔진 (NVIDIA 전용, 선택) · 목소리 엔진 · 소리 변환 도구 · 감정 분석 모델 · 음성 인식 모델 · 내 목소리 인식 모델)과 줄마다 하는 일 한 줄, 원래 이름(llama.cpp·GptSoVits·FFmpeg…)·빌드 번호·실패 원문(`download_progress.tech`)은 '▸ 자세히'에만. 줄 상태는 "받지 않음 · 약 89MB [받기]" · "받는 중 42% · 12MB/s · 1분 남음 [취소]" · "설치됨" · "새 버전 있음 [업데이트]" · "실패 [다시 시도]"(쉬운 원인 한 줄 + '▸ 자세히'), 진행 막대·속도·남은 시간은 받는 동안에만. 대화 모델 줄은 "(QAT)" 없는 이름 + 필요한 그래픽카드 메모리(설명서 표 기준)와 맨 위에 이 컴퓨터의 그래픽카드 메모리, 캐릭터 말투(LoRA)는 캐릭터별로 묶고 "받은 대화 모델과 같은 크기의 것을 받으세요"(파일 이름 규칙은 '▸ 자세히'). llama.cpp 새 버전은 로그 경고 줄 대신 대화 엔진 줄의 "새 버전 있음"(로그 줄은 고급에 그대로). ② 기기 연결 탭(§4-4·§8): '다른 기기에서 접속' 카드 — 접속 허용(설정 적용·다시 시작 안내), "캐릭터 앱에 넣을 주소"(이 PC의 사설 주소마다 어댑터 이름·[복사], 첫(기본 경로) 주소에 '보통 이것', VPN 안내), 접속 코드(꺼져 있고 접속이 허용돼 있으면 "같은 네트워크의 누구나 접속할 수 있습니다" 경고와 [만들기], 켜져 있으면 [새로 만들기]·[끄기]·보이기 창의 [복사]), 방화벽 여는 방법 ↗. '연결된 기기' 카드 — 이름·종류(PC·안경)·접속 시각, 서버가 꺼져 있을 때·읽지 못했을 때 한 줄. 고급 '받을 주소' 카드 — 메인 서버·음성 파일 서버가 받을 주소 칸(0.0.0.0 안내). 끝나면 두 탭 기본 보기(한국어·영어)의 금지어가 0건이다(5a 끝 기준 다운로드 22건·기기 연결 19건).

**Architecture:** 다운로드 탭은 세 모듈로 나눈다 — `tabs/library.js`(탭 껍데기 — 하위 탭·자료(`/api/state`·ws `download_progress`·ws `gpu`)·요청(받기·취소·전부 받기)), 새 `tabs/library/rows.js`(줄 하나 그리기 — 쉬운 상태 칸·버튼 짝 [받기]↔[취소]와 포커스 넘기기·받는 동안만 진행 막대·서버 상태 글에서 머리 "상태: "를 뗀 단계·실패 사유 한 줄·'▸ 자세히'), 새 `tabs/library/catalog.js`(표 — 하는 일 한 줄·대화 모델 이름과 필요한 메모리·원래 이름). 필수 파일 쉬운 이름은 홈과 같은 `js/essentials.js`. 서버는 읽기 전용 정보 둘만 더한다(스펙 §8이 허용한 범위): 관리 서버 기동 점검이 찾은 llama.cpp 최신 빌드를 다운로드 매니저가 기억해 `/api/state.llama_update`(`{checked, latest, vulkan, cuda}` — 줄마다 설치 빌드가 더 낮은가를 요청 때 다시 본다)로, 캐릭터 말투 등록부 항목에 짝이 되는 대화 모델 키(`model`). 기기 연결 탭은 `tabs/devices/remote.js`(다른 기기에서 접속 — 기본 카드 + 고급 '받을 주소' 카드 `hostsCardHtml`, `GET /api/config`의 `LAN_ADDRESSES`(3b단계가 실었다 — 주소·어댑터 이름·primary)로 넣을 주소 목록)와 `tabs/devices.js`('연결된 기기' — `GET /api/server/runtime`의 `client_list`)를 고친다. 저장되는 값·저장 흐름은 그대로다(접속 허용·받을 주소는 [설정 적용], 접속 코드는 바로). 요청이 도는 동안 스스로 바빠지는 버튼([받기]·[취소]·[다시 시도]·[업데이트]·[전부 받기]·[복사]·[만들기]·[새로 만들기]·[끄기])은 5a 최종 검토 커밋(`93b12bec`)이 더한 공용 `js/busy.js`(`setBusy(btn, on)`·`isBusy(btn)` — `aria-disabled` + `.is-busy`, `disabled`는 쓰지 않는다)를 쓴다 — 탭마다 바쁜 모양 CSS를 두지 않는다. 스펙: `docs/superpowers/specs/2026-10-13-control-panel-ui-design.md` §4 공통·§4-3·§4-4·§8·§9-1·§11, 상위 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §5·§6-2·§6-3.

**Tech Stack:** 바닐라 ES 모듈 JS·HTML·CSS(빌드 없음), pytest(웹 정적 계약 테스트 `tests/manager/test_web_ui_static.py`·`tests/manager/test_registry.py`·기본 화면 문구 게이트 `tests/manager/test_basic_view_copy.py`·서버 `tests/manager/test_manager_app.py`·`tests/runtime/test_model_registrys.py`), Python(관리 서버 기동 점검·다운로드 매니저·상태 라우트·등록부, `scripts/i18n` 번역 도구·게이트, `scripts/ui` 금지어 검사기·수집기), playwright(`uv run`, 마지막 확인만).

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. **5a단계(`docs/superpowers/plans/2026-10-14-control-panel-5a-tabs-llm-voice.md` Task 1~10과 검토 후속·마무리·최종 검토 커밋 — `93b12bec`)가 끝난 HEAD에서 시작한다.** `OpenMascotAI_Server/Ui/web/js/busy.js`(`export function setBusy(btn, on)`·`export function isBusy(btn)`)가 있어야 한다 — 없거나 이름이 다르면 시작하지 말고 보고한다(Task 2·4가 그것을 import한다). 시작 전에 `git status --short`에 `?? result.json`과 아직 커밋하지 않은 이 계획 문서 말고는 없어야 한다(다른 일의 미커밋 변경이 이 계획의 커밋에 섞이지 않게).
- 모든 '바꾸기 전' 글은 5a 끝 HEAD `93b12bec`의 복사본(`git archive 93b12bec`)에 Task 1부터 차례로 적용하며, 그 단계 시점에 파일 안에서 줄 단위로 정확히 한 번 나오는 것을 스크립트로 확인했다(편집 83곳). 실행 전에 실제 HEAD에서 앵커를 다시 확인하고(아래 '실행 전 확인'), 찾을 수 없으면 짐작해 고치지 말고 멈춰서 보고한다. 5a가 만진 공용 파일(`style.css`·`en.json`·`test_web_ui_static.py`·`test_basic_view_copy.py`·`client_screens.js`·`busy.js`·`hidden_values.js`·`gpu_util.js`·`api_view.js`·`model_select.js`)에는 되도록 기대지 않았다 — `style.css`는 다운로드 탭 옛 규칙 두 곳·머리 주석·바쁜 버튼 주석의 부르는 곳만, `busy.js`는 머리 주석의 부르는 곳 한 줄만(Task 2·4), `test_web_ui_static.py`는 다운로드·기기 연결 테스트와 5a의 캐릭터 앱 화면 이름 집합 한 줄(Task 4)만, `client_screens.js`는 이름 둘을 더하는 세 곳만 고친다. 덧붙이는 블록은 파일 맨 끝이라 5a가 끝에 무엇을 더했든 상관없다.
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY`). 셸의 `python`은 시스템 파이썬이라 pytest가 없다. pytest에는 늘 `-p no:cacheprovider`를 붙인다. 웹 계약 테스트·서버 테스트는 `OpenMascotAI_Server` 폴더에서, 번역 게이트(`$PY -m pytest scripts/i18n -q`, 44개)는 저장소 루트에서 돌린다. 번역 도구(`scripts/i18n/i18n_scan.py`)는 이 PC의 cp949 콘솔에서 '−'를 찍다 죽는다 — **늘 환경 변수 `PYTHONIOENCODING=utf-8`을 붙여 돌린다**(PowerShell `$env:PYTHONIOENCODING = "utf-8"`, bash `PYTHONIOENCODING=utf-8 $PY …`).
- 파일은 Edit(바꾸기 전 → 바꾼 뒤를 정확히 맞춰)·Write 도구로, 또는 저장소 밖에 Write로 쓴 `$PY` 패치 스크립트로 고친다. **셸 heredoc으로 코드를 쓰지 않는다** — 이 환경의 셸은 역슬래시를 바꿔 쓴다(`\\` → `\`, `"\n"`이 실제 줄바꿈이 된다 — 이 계획을 검증하면서도 두 번 재현됐다). Write/Edit는 `\uXXXX` 이스케이프를 풀어 저장한 사고가 있었다 — 새 코드에 `\u`를 쓰지 않는다(아래 편집은 `\u`가 든 줄을 old_string에 넣지 않는다). 채움 JSON도 한국어·기호를 글자 그대로 쓴다.
- '바꾸기 전'이 여러 줄이면 그 묶음 전체가 한 번에 맞아야 한다(Edit의 old_string). 같은 파일의 편집은 적힌 순서대로(위에서 아래로) 한다 — 뒤 편집의 '바꾸기 전'은 앞 편집이 끝난 글을 기준으로 정확히 한 번 나온다. 새 파일(`Create`)과 Task 2의 `tabs/library.js`(거의 다 바뀐다 — '파일 전체')는 Write로 통째로 쓴다(Write 전에 Read). 테스트 파일·`style.css`에 덧붙이는 블록은 그 파일 맨 끝에 붙인다(첫 줄의 빈 줄까지 그대로).
- 웹 JS는 Node 없이 정적 계약 테스트로 지킨다 — 괄호 균형·상대 import 경로·이름 import(`js/` 폴더를 훑으므로 새 모듈은 저절로 들어간다). 커밋 전 자체 점검으로 새로 만들거나 고친 모듈의 문법을 playwright에 딸린 Node로 본다 — `"C:/Users/RPIO_DEV_EX/.conda/envs/ProjectHiyori_Server/Lib/site-packages/playwright/driver/node.exe" --input-type=module --check < 파일.js`(출력 없이 종료 코드 0이면 통과). `node --check 파일.js`는 형식 표시 없는 ES 모듈에서 깨진 파일도 0으로 끝나므로 쓰지 않는다.
- 서버 규칙(`OpenMascotAI_Server/CLAUDE.md` 4번): 웹 JS의 새 한국어 문구는 `t()`로 감싸고, 모듈 최상위 상수로 두는 문구는 `// loc-key`, 화면에 안 보이는 한국어 비교 값은 `// loc-ignore`. 문구를 더하거나 지우는 Task는 커밋 전에 번역 표를 도구로 맞춘다 — 저장소 루트에서 `$PY scripts/i18n/i18n_scan.py sync` → 저장소 밖(스크래치 폴더)에 Write로 채움 JSON → `$PY scripts/i18n/i18n_scan.py fill web <파일>` → `$PY scripts/i18n/i18n_scan.py missing web`이 `[]`. `sync`는 코드에서 사라진 옛 문구를 표에서 지운다(− 숫자). 채움 파일은 `[{"ko", "ctx", "en"}]` 목록 모양(문맥 번역 `t("…", { ctx: "…" })`이 섞여 있다 — 문맥 없는 줄은 `"ctx": ""`).
- 용어(공통 설계 §5-1, `scripts/ui/terms.json`): 대화 모델·캐릭터 말투(LoRA)·목소리·음성 인식·감정 분석·그래픽카드(메모리)·캐릭터 앱·서버·관리 패널·다시 시작·접속 코드(예전 '접속 토큰')·외부 서비스·이 컴퓨터. 기본 화면에는 엔진·부품 이름(llama.cpp·CUDA·Vulkan·GptSoVits·FFmpeg·ONNX)·QAT·토큰·0.0.0.0·127.0.0.1·클라이언트·메인 서버를 쓰지 않는다 — 고급 '받을 주소' 카드는 기술 이름을 그대로 둔다. 버튼 이름은 동사 '받기'로 맞춘다([받기]·[다시 받기]·[전부 받기]). 대괄호는 실제 버튼 이름에만. 관리 패널 말투는 합니다체. 영어는 `en.json`의 기존 이름(Chat model·Character style (LoRA)·Graphics card·Character app·Apply settings·Start)과 맞추고, 캐릭터 앱 화면 이름(설정 창 '서버' 탭·'서버 IP' 칸)의 영어는 캐릭터 앱 번역 표와 같은 말(Server·Server IP — 웹 계약 테스트가 대조한다).
- DOM id는 그대로 둔다 — 다운로드 탭 `lib-*`(설명서 촬영 `scripts/docs/shoot_server.py`가 `#lib-subtab-qat`·`#lib-subtab-lora`를 누른다), 기기 연결 탭 `mon-*`(다른 기기 접속 카드 — 2단계에서 탭만 옮긴 id)·`dev-*`. 새 칸만 새 id(`lib-state-*`·`lib-desc-*`·`lib-more-*`·`lib-pc-mem`·`lib-model-none`·`lib-lora-none`·`dev-addresses`·`dev-address-note`·`dev-vpn-hint`·`dev-address-off`·`dev-code-warn`·`dev-hosts-card`).
- 브라우저 기본 창(`confirm` — 받은 양이 있는 받기 취소, 접속 코드 새로 만들기·끄기)과 저장 흐름은 이 단계에서 그대로 둔다(문구의 '토큰'만 '코드'로) — 패널 안 창(스펙 §5-1·§5-3)·저장 모델(§5-2)은 다음 단계.
- 접근성 규칙(5a 검토에서 굳은 것): 늦게 온 옛 응답은 버린다(요청 순번), 매번 DOM을 다시 만들지 않는다(서명이 같으면 그대로 — 글자 선택·화면 낭독기 위치), 스스로 바빠지는 버튼은 공용 `js/busy.js`(`disabled`가 아니라 `aria-disabled` + `.is-busy` — 포커스 유지, 바쁜 동안의 누름은 `isBusy`로 무시), 포커스를 든 버튼이 숨으면 짝 버튼으로 포커스를 옮긴다, 알림 영역(live region)은 뜻 있는 바뀜에만(받는 중 줄은 0.5초마다 바뀌므로 알림 영역이 아니다), 막다른 글 금지(할 일을 붙인다).
- CPU 사용을 낮게(이 PC의 멈춤 이력): Task마다 적힌 테스트 파일만, 관리 서버 하나·헤드리스 브라우저 하나씩. 서버 테스트 전체는 Task 6 커밋 뒤 한 번만(선택).
- Expected의 테스트 수는 이 계획을 `93b12bec` 복사본에 처음부터 재생해 얻은 값이다(웹 계약 138개 → Task 2 뒤 139 → 140 → 141 → Task 5 뒤 142, 기본 화면 문구 게이트 6 → Task 6 뒤 7, 번역 게이트 44). HEAD가 그보다 뒤라 같은 파일에 테스트가 더해졌으면 `passed`·`deselected` 수만 다를 수 있다 — `failed` 수와 실패하는 테스트 이름이 같으면 된다.
- 추적하지 않는 `result.json`(저장소 루트)은 건드리지 않는다. `git add`는 각 Task에 적은 파일만. 푸시하지 않는다.
- 커밋 메시지 끝 줄 `Co-Authored-By:`의 모델 이름(아래 예시는 `Claude Opus 5.5`)은 구현하는 모델의 이름으로 바꿔 쓴다.
- uv 경로: `C:/Users/RPIO_DEV_EX/AppData/Local/Microsoft/WinGet/Packages/astral-sh.uv_Microsoft.Winget.Source_8wekyb3d8bbwe/uv`(PATH에 없으면). 이 PC에 깔린 크로미움(빌드 1243)에 맞춰 `--offline --with "playwright==1.63.0"`으로 고정한다(Task 6).
- 실제 관리 패널(`openmascotai.py`)은 3990~4009 포트를 쓰고, 5a 확인용 관리 서버는 3985를 썼다 — 이 계획의 확인용 관리 서버는 **3986**에 띄우고(Task 6), 끌 때는 띄울 때 받은 PID로 그 프로세스만 끈다 — 같은 이름의 실행기를 다른 작업도 띄우므로 스크립트 이름으로 골라 끄지 않는다(수집기가 실제 패널에 붙으면 `POST /api/ui/dirty`로 미적용 표시를 지운다).
- **실행 전 확인(시작할 때 한 번):** HEAD가 `93b12bec`보다 뒤면 이 계획의 '바꾸기 전' 글이 그 HEAD에서도 그대로인지 본다 — 특히 5a가 만진 곳: `test_web_ui_static.py`의 `test_listen_card_basic_and_advanced_details` 안 `assert screens == {…}` 줄(Task 4), `client_screens.js`의 세 곳(Task 4), `busy.js` 머리 주석의 부르는 곳 줄(Task 2·4), `style.css`의 옛 다운로드 실패 행·배지 구역(Task 2)과 머리 주석·`.is-busy` 주석(Task 6). 다르면 그 '바꾸기 전'·'바꾼 뒤'를 실제 글에 맞춰 고친 뒤 시작한다(뜻은 같게).

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `OpenMascotAI_Server/Core/manager/startup_checks.py` | llama.cpp 새 버전 확인이 찾은 최신 빌드를 돌려준다(로그 줄은 그대로) |
| `OpenMascotAI_Server/Core/manager/downloads.py` | `DownloadManager.remember_llama_latest`·`llama_update_payload` — 대화 엔진 줄의 '새 버전 있음' 재료 |
| `OpenMascotAI_Server/Core/manager/app.py` | 기동 점검 스레드가 찾은 최신 빌드를 다운로드 매니저에 넘긴다 |
| `OpenMascotAI_Server/Core/manager/routes/system.py` | `/api/state.llama_update` |
| `OpenMascotAI_Server/Core/manager/registry.py` | `lora_items_payload`에 짝 대화 모델 키 `model` |
| `OpenMascotAI_Server/Ui/web/js/tabs/library.js` | 다운로드 탭 껍데기 — 하위 탭·자료·요청·대화 엔진 새 버전·이 컴퓨터 그래픽카드 메모리 줄·길 안내 |
| `OpenMascotAI_Server/Ui/web/js/tabs/library/rows.js` (새) | 줄 하나 그리기 — 쉬운 상태·버튼 짝과 포커스·진행 막대·상태 줄·'▸ 자세히' |
| `OpenMascotAI_Server/Ui/web/js/tabs/library/catalog.js` (새) | 표 — 하는 일 한 줄·대화 모델 이름과 필요한 메모리·원래 이름 |
| `OpenMascotAI_Server/Ui/web/js/tabs/devices/remote.js` | '다른 기기에서 접속' 카드(넣을 주소·접속 코드)·고급 '받을 주소' 카드 |
| `OpenMascotAI_Server/Ui/web/js/tabs/devices.js` | 카드 배치, '연결된 기기'(서버 꺼짐·읽지 못함 한 줄, '(이 컴퓨터)'는 이름 칸 밖) |
| `OpenMascotAI_Server/Ui/web/js/client_list.js` | `clientBaseName`(이름만) — `clientDisplayName`은 홈 한 줄 그대로 |
| `OpenMascotAI_Server/Ui/web/js/client_screens.js` | 캐릭터 앱 화면 이름 둘 더하기(설정 창 '서버' 탭·'서버 IP' 칸) |
| `OpenMascotAI_Server/Ui/web/js/clipboard.js` | 대체 복사 경로 뒤 포커스를 누른 버튼으로 되돌리기 |
| `OpenMascotAI_Server/Ui/web/css/style.css` | 다운로드 줄·하위 탭·그래픽카드 메모리 줄·넣을 주소 모양, 옛 다운로드 배지·실패 행 규칙 지우기, 머리 주석 |
| `OpenMascotAI_Server/Ui/web/i18n/en.json` | 새 문구 영어(도구가 고친다) |
| `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` | 새 계약 테스트 넷 + 바뀐 화면에 맞춘 다운로드 테스트 여섯·캐릭터 앱 화면 이름 집합 |
| `OpenMascotAI_Server/tests/manager/test_registry.py` | 줄 이름·원래 이름 표가 등록부와 같은지(catalog.js) |
| `OpenMascotAI_Server/tests/manager/test_manager_app.py` | 기동 점검 최신 빌드·`/api/state.llama_update`·기동 경로 |
| `OpenMascotAI_Server/tests/runtime/test_model_registrys.py` | 등록부 `model` 키 |
| `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` | 두 탭 기본 화면 문구 금지어 게이트(Task 6) |

다운로드 탭의 위에서부터 순서(끝난 뒤): 하위 탭 셋 · (필수 파일) '필수 파일' 카드 — [전부 받기]·안내 한 줄·일곱 줄 / (대화 모델) '대화 모델' 카드 — 이 컴퓨터의 그래픽카드 메모리·안내 한 줄·(받을 것이 아직 없으면) 길 안내·다섯 줄 / (캐릭터 말투(LoRA)) 카드 — 안내 한 줄·(받을 것이 아직 없으면) 길 안내·캐릭터별 머리글과 다섯 줄씩. 기기 연결 탭: '다른 기기에서 접속'(접속 허용·캐릭터 앱에 넣을 주소·접속 코드) · 고급 '받을 주소' · '연결된 기기'.

---

### Task 1: 서버 — 다운로드 탭 재료 둘: 기동 점검이 찾은 llama.cpp 최신 빌드(`/api/state.llama_update`), 캐릭터 말투 등록부의 짝 대화 모델 키(`model`)

스펙 §4-3은 llama.cpp 새 버전을 로그 경고 줄 대신 대화 엔진 줄의 "새 버전 있음"으로 보이라고 한다. 지금 새 버전은 관리 서버 기동 점검(`startup_checks.log_llamacpp_update_check` — 워커 스레드, 기동 때 한 번)이 로그 줄로만 알리고 어디에도 남지 않는다. 그 함수가 찾은 최신 빌드(예 `"b10950"`)를 돌려주게 하고(조회 실패면 `None` — 로그 줄은 그대로), `app.py`의 기동 점검 스레드가 다운로드 매니저에 기억시킨다(`DownloadManager.remember_llama_latest`). `/api/state`는 `llama_update = {checked, latest, vulkan, cuda}`를 싣는다 — `vulkan`·`cuda`는 줄마다 설치된 빌드(`llama_installed_builds`)가 최신보다 낮은가를 **요청 때마다** 다시 본다(그래서 [업데이트]로 새로 받으면 저절로 꺼진다). `checked`는 점검이 끝났는가 — 웹은 아직이면 다운로드 탭을 열 때 다시 읽는다(Task 3). 기존 테스트들이 이 함수를 `lambda: None` 같은 인자 없는 함수로 바꿔 끼우므로 서명은 그대로 두고 돌려주는 값만 더한다(app.py는 돌려받은 값을 넘긴다 — 바꿔 낀 함수가 `None`을 돌려줘도 된다).

캐릭터 말투(LoRA) 줄은 캐릭터별로 묶고 줄 이름을 짝이 되는 대화 모델 이름("Gemma4 31B용")으로 한다(Task 2). 지금 등록부 응답(`registry.lora_items_payload` — `/api/state.lora_items`)의 제목은 "루시아 LoRA — Gemma4 31B"(LoRA 단독 표기라 기본 화면 금지어)이고, 짝 모델은 키 글자에만 묻혀 있다 — 읽기 전용 칸 `model`(대화 모델 다운로드 키 `Gemma4_31b` 등)을 더한다. 둘 다 스펙 §8이 허용한 '기존 응답에 읽기 전용 필드'다.

**Files:**
- Modify: `OpenMascotAI_Server/Core/manager/startup_checks.py` (머리 주석, `log_llamacpp_update_check` 돌려주는 값)
- Modify: `OpenMascotAI_Server/Core/manager/downloads.py` (머리 주석, `__init__`, 새 `remember_llama_latest`·`llama_update_payload`)
- Modify: `OpenMascotAI_Server/Core/manager/app.py` (`_startup_checks`)
- Modify: `OpenMascotAI_Server/Core/manager/routes/system.py` (머리 주석, `get_state`)
- Modify: `OpenMascotAI_Server/Core/manager/registry.py` (`lora_items_payload`)
- Test: `OpenMascotAI_Server/tests/manager/test_manager_app.py`, `OpenMascotAI_Server/tests/runtime/test_model_registrys.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/runtime/test_model_registrys.py`(Edit 도구) — 등록부 응답의 키 묶음에 `model`을 더하고 값을 본다:

test_model_registrys.py — `test_lora_items_payload_has_title_and_tooltip_from_rule`:

바꾸기 전:
```python
    assert set(payload[0]) == {"key", "title", "title_i18n", "tooltip", "tooltip_i18n", "character", "file"}
```
바꾼 뒤:
```python
    assert set(payload[0]) == {"key", "title", "title_i18n", "tooltip", "tooltip_i18n", "character", "file", "model"}
    # 짝이 되는 대화 모델의 다운로드 키 — 다운로드 탭이 캐릭터별로 묶은 줄에 그 모델의 쉬운 이름을 붙인다(스펙 2026-10-13 control-panel-ui §4-3)
    assert [p["model"] for p in payload[:5]] == _QAT_KEYS and [p["model"] for p in payload[5:]] == _QAT_KEYS
```


`OpenMascotAI_Server/tests/manager/test_manager_app.py` 끝에 덧붙인다(Edit 도구) — 점검이 돌려주는 빌드, `/api/state.llama_update`의 판정, 실제 기동 경로(`run_startup_checks=True` 앱 — 기존 `_startup_app`·`_join_maintenance` 도우미를 쓴다, 자동 시작 판정은 무해화):

test_manager_app.py 끝에 덧붙인다:

```python


# ── 다운로드 탭 대화 엔진 '새 버전 있음'(스펙 2026-10-13 control-panel-ui §4-3) ─────────────────────────────────
def test_llamacpp_update_check_returns_the_latest_build(monkeypatch):
    """기동 점검은 찾은 최신 빌드를 돌려준다(다운로드 탭 '새 버전 있음'의 재료) — 조회에 실패하면 None, 설치본 비교가 터져도
    조회한 빌드는 준다."""
    from types import SimpleNamespace

    from Core.manager import startup_checks

    monkeypatch.setattr(startup_checks.releases, "fetch_latest_release", lambda: SimpleNamespace(build="b9999"))
    monkeypatch.setattr(startup_checks.binaries, "find_installed",
                        lambda d, s, backend: SimpleNamespace(build="b1000", exe_path="x"))
    assert startup_checks.log_llamacpp_update_check() == "b9999"

    def boom(d, s, backend):
        raise RuntimeError("scan exploded")
    monkeypatch.setattr(startup_checks.binaries, "find_installed", boom)
    assert startup_checks.log_llamacpp_update_check() == "b9999"

    def offline():
        raise OSError("offline")
    monkeypatch.setattr(startup_checks.releases, "fetch_latest_release", offline)
    assert startup_checks.log_llamacpp_update_check() is None


def test_state_reports_llama_update_for_engine_rows(tmp_path, monkeypatch):
    """/api/state.llama_update — 기동 점검 전에는 checked False, 기억한 최신 빌드보다 설치 빌드가 낮은 줄만 True(설치 안 됨·번호를
    읽지 못함은 False). 설치본은 요청 때마다 다시 보므로 [업데이트]로 새로 받으면 꺼진다."""
    with make_client(tmp_path, monkeypatch) as c:
        body = c.get("/api/state").json()
        assert body["llama_update"] == {"checked": False, "latest": None, "vulkan": False, "cuda": False}
        downloads = c.app.state.downloads
        downloads.remember_llama_latest("b9999")
        monkeypatch.setattr(downloads, "llama_installed_builds",
                            lambda: {"vulkan": "b1000", "cuda": "weird", "cuda_version": "13.3"})
        body = c.get("/api/state").json()
        assert body["llama_update"] == {"checked": True, "latest": "b9999", "vulkan": True, "cuda": False}
        monkeypatch.setattr(downloads, "llama_installed_builds",
                            lambda: {"vulkan": "b9999", "cuda": None, "cuda_version": ""})
        assert c.get("/api/state").json()["llama_update"]["vulkan"] is False
        downloads.remember_llama_latest(None)               # 조회 실패 — 점검은 끝났지만 비교할 빌드가 없다
        assert c.get("/api/state").json()["llama_update"] == {"checked": True, "latest": None, "vulkan": False, "cuda": False}


def test_startup_checks_hand_the_latest_llama_build_to_the_download_rows(tmp_path, monkeypatch):
    """실제 기동 경로(app.py 기동 점검 스레드) — llama.cpp 확인이 돌려준 최신 빌드를 다운로드 매니저가 기억한다(/api/state.llama_update)."""
    import threading

    from Core.manager import autostart, startup_checks
    app = _startup_app(tmp_path, monkeypatch)
    monkeypatch.setattr(startup_checks, "log_llamacpp_update_check", lambda: "b1234")
    monkeypatch.setattr(autostart, "maybe_auto_start", lambda *a, **kw: None)
    with TestClient(app, base_url=PANEL_BASE_URL) as c:
        for t in threading.enumerate():
            if t.name == "manager-startup-checks":
                t.join(timeout=5)
        assert c.get("/api/state").json()["llama_update"]["latest"] == "b1234"
    _join_maintenance()
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_manager_app.py tests/runtime/test_model_registrys.py -k "llamacpp_update_check_returns or llama_update_for_engine or hand_the_latest_llama or lora_items_payload_has_title" -q -p no:cacheprovider`
Expected: FAIL — `4 failed, 157 deselected`(점검이 아무것도 돌려주지 않는다, `/api/state`에 `llama_update`가 없다, `DownloadManager`에 `remember_llama_latest`가 없다 — 기동 점검 스레드가 그 줄에서 죽는다, 등록부 응답에 `model`이 없다)

- [ ] **Step 3: 기동 점검이 최신 빌드를 돌려주게 하기**

`OpenMascotAI_Server/Core/manager/startup_checks.py`(Edit 도구):

startup_checks.py — 머리 주석:

바꾸기 전:
```python
# EN: One-shot startup checks for the management server — essential-file status, newer llama.cpp
#     release, newer server release. Run on a worker thread from app.py's startup hook; results go
#     to the logger only (and thus to the web log panel), and no failure ever propagates.
```
바꾼 뒤:
```python
# llama.cpp 확인은 찾은 최신 빌드를 돌려준다 — app.py가 다운로드 매니저에 기억시켜 다운로드 탭 대화 엔진 줄의 '새 버전 있음'이 된다
# (/api/state.llama_update, 스펙 2026-10-13 control-panel-ui §4-3). 로그 줄은 고급('기록·진단' 서버 기록)에 그대로 남는다.
# EN: One-shot startup checks for the management server — essential-file status, newer llama.cpp
#     release, newer server release. Run on a worker thread from app.py's startup hook; results go
#     to the logger only (and thus to the web log panel), and no failure ever propagates. The llama.cpp
#     check also returns the latest build it saw, which feeds the Downloads tab's "update available" state.
```

startup_checks.py — `log_llamacpp_update_check`:

바꾸기 전:
```python
def log_llamacpp_update_check() -> None:
    """(워커 스레드) 최신 릴리즈 조회 → 설치본과 비교해 로그로 안내.

    logger 호출은 BusLogHandler가 스레드 안전한 EventBus.publish로 넘기므로
    워커 스레드에서 안전하다. 어떤 실패도 밖으로 전파하지 않는다.
```
바꾼 뒤:
```python
def log_llamacpp_update_check() -> str | None:
    """(워커 스레드) 최신 릴리즈 조회 → 설치본과 비교해 로그로 안내하고, 찾은 최신 빌드(예 "b10950")를 돌려준다.

    logger 호출은 BusLogHandler가 스레드 안전한 EventBus.publish로 넘기므로
    워커 스레드에서 안전하다. 어떤 실패도 밖으로 전파하지 않는다 — 조회에 실패하면 None, 설치본 비교가 터져도
    조회한 빌드는 돌려준다(app.py가 DownloadManager.remember_llama_latest로 넘긴다 — 다운로드 탭 '새 버전 있음').
```

startup_checks.py — `log_llamacpp_update_check`:

바꾸기 전:
```python
                    f"오프라인이면 무시하세요 ({type(e).__name__})")
        return
```
바꾼 뒤:
```python
                    f"오프라인이면 무시하세요 ({type(e).__name__})")
        return None
```

startup_checks.py — `log_llamacpp_update_check`:

바꾸기 전:
```python
        logger.exception("[업데이트] llama.cpp 업데이트 확인 중 오류")
```
바꾼 뒤:
```python
        logger.exception("[업데이트] llama.cpp 업데이트 확인 중 오류")
    return getattr(latest, "build", None)
```


- [ ] **Step 4: 다운로드 매니저가 기억하고 줄마다 판정하기**

`OpenMascotAI_Server/Core/manager/downloads.py`(Edit 도구 — 판정은 `releases.build_number`("b10950" → 10950)로, 둘 다 번호를 읽을 수 있을 때만):

downloads.py — 머리 주석:

바꾸기 전:
```python
# routes/downloads.py(기동·취소·일괄)와 routes/system.py(/api/state의 설치 빌드·CUDA 행·행별 설치 여부)가 쓴다.
```
바꾼 뒤:
```python
# routes/downloads.py(기동·취소·일괄)와 routes/system.py(/api/state의 설치 빌드·CUDA 행·행별 설치 여부·llama.cpp 새 버전)가 쓴다.
```

downloads.py — `__init__`:

바꾸기 전:
```python
        self.jobs: dict[str, BaseJob] = {}
```
바꾼 뒤:
```python
        self.jobs: dict[str, BaseJob] = {}
        # 기동 점검(startup_checks.log_llamacpp_update_check)이 찾은 llama.cpp 최신 빌드 — 다운로드 탭 '새 버전 있음'(llama_update_payload)
        self._llama_checked = False
        self._llama_latest: str | None = None
```

downloads.py — `remember_llama_latest`:

바꾸기 전:
```python

    def get(self, key: str) -> BaseJob | None:
```
바꾼 뒤:
```python

    def remember_llama_latest(self, build) -> None:
        """기동 점검이 찾은 llama.cpp 최신 빌드(예 "b10950", 조회 실패면 None)를 기억한다 — app.py의 기동 점검 스레드가 부른다."""
        self._llama_latest = build if isinstance(build, str) and build else None
        self._llama_checked = True

    def llama_update_payload(self, builds: dict) -> dict:
        """다운로드 탭 대화 엔진 두 줄의 '새 버전 있음'(스펙 2026-10-13 control-panel-ui §4-3) — {"checked", "latest", "vulkan", "cuda"}.

        checked: 기동 점검이 끝났는가(웹은 아직이면 탭을 열 때 다시 읽는다). vulkan·cuda: 설치된 빌드(builds — llama_installed_builds)가
        최신보다 낮은가 — 설치하지 않았거나 빌드 번호를 읽지 못하면 False. 설치본을 요청 때 다시 보므로 [업데이트]로 새로 받으면 꺼진다.
        """
        newest = releases.build_number(self._llama_latest) if self._llama_latest else None

        def older(build) -> bool:
            """설치 빌드가 최신보다 낮은가 — 둘 다 번호를 읽을 수 있을 때만."""
            current = releases.build_number(build) if isinstance(build, str) and build else None
            return newest is not None and current is not None and newest > current

        return {"checked": self._llama_checked, "latest": self._llama_latest,
                "vulkan": older((builds or {}).get("vulkan")), "cuda": older((builds or {}).get("cuda"))}

    def get(self, key: str) -> BaseJob | None:
```


- [ ] **Step 5: 기동 점검 스레드가 넘기고 `/api/state`가 싣기**

`OpenMascotAI_Server/Core/manager/app.py`(Edit 도구):

app.py — `_startup_checks`:

바꾸기 전:
```python
        startup_checks.log_llamacpp_update_check()
```
바꾼 뒤:
```python
        # 찾은 최신 빌드는 다운로드 매니저가 기억한다 — 다운로드 탭 대화 엔진 줄의 '새 버전 있음'(/api/state.llama_update)
        downloads.remember_llama_latest(startup_checks.log_llamacpp_update_check())
```


`OpenMascotAI_Server/Core/manager/routes/system.py`(Edit 도구):

system.py — 머리 주석:

바꾸기 전:
```python
# ctx.shutdown_event로 앱을 닫게 하는 유일한 경로. /api/state는 라이브러리 행별 설치 여부·용량(downloads[*].installed·
# size_bytes·available)과 DB 열기 실패 사유(db_error — 원문은 db_error_tech)·포트 충돌(port_conflicts)·자비스 컨텍스트
# 하한(jarvis_context)도 싣는다.
```
바꾼 뒤:
```python
# ctx.shutdown_event로 앱을 닫게 하는 유일한 경로. /api/state는 다운로드 탭 행별 설치 여부·용량(downloads[*].installed·
# size_bytes·available)·대화 엔진 새 버전(llama_update)과 DB 열기 실패 사유(db_error — 원문은 db_error_tech)·포트 충돌(port_conflicts)·
# 자비스 컨텍스트 하한(jarvis_context)도 싣는다.
```

system.py — `get_state`:

바꾸기 전:
```python
            "llama_installed_builds": builds,
```
바꾼 뒤:
```python
            "llama_installed_builds": builds,
            # 기동 점검이 찾은 llama.cpp 최신 빌드와 줄별 '새 버전 있음' — 다운로드 탭 대화 엔진 두 줄(스펙 2026-10-13 control-panel-ui §4-3)
            "llama_update": downloads.llama_update_payload(builds),
```


- [ ] **Step 6: 등록부 응답에 짝 대화 모델 키**

`OpenMascotAI_Server/Core/manager/registry.py`(Edit 도구):

registry.py — `lora_items_payload`:

바꾸기 전:
```python
    드롭다운과 홈 정보 줄이 받은 파일을 캐릭터 이름으로 보인다(웹 js/lora_names.js, 스펙 2026-10-13 control-panel-ui §4-1·§8)."""
```
바꾼 뒤:
```python
    드롭다운과 홈 정보 줄이 받은 파일을 캐릭터 이름으로 보인다(웹 js/lora_names.js, 스펙 2026-10-13 control-panel-ui §4-1·§8).
    model(짝이 되는 대화 모델의 다운로드 키 — Gemma4_31b 등)도 읽기 전용 — 다운로드 탭이 캐릭터별로 묶은 줄에 그 모델의 쉬운 이름을
    붙인다(웹 tabs/library/catalog.js, 같은 스펙 §4-3)."""
```

registry.py — `lora_items_payload`:

바꾸기 전:
```python
            "file": item.files[0],
```
바꾼 뒤:
```python
            "file": item.files[0],
            "model": size_key,
```


- [ ] **Step 7: 테스트가 통과하는지 확인**

새 화면 문구가 없다 — 번역 표는 그대로다.

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_manager_app.py tests/runtime/test_model_registrys.py tests/manager/test_autostart.py tests/manager/test_registry.py -q -p no:cacheprovider`
Expected: PASS — `201 passed`

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `144 passed`(웹은 아직 그대로 — 문구 게이트는 `downloads.py`·`download_jobs.py` 화면 문구도 본다)

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/startup_checks.py OpenMascotAI_Server/Core/manager/downloads.py OpenMascotAI_Server/Core/manager/app.py OpenMascotAI_Server/Core/manager/routes/system.py OpenMascotAI_Server/Core/manager/registry.py OpenMascotAI_Server/tests/manager/test_manager_app.py OpenMascotAI_Server/tests/runtime/test_model_registrys.py
git commit -m "feat(server): 다운로드 탭 재료 — 기동 점검이 찾은 llama.cpp 최신 빌드를 기억해 /api/state.llama_update(대화 엔진 줄 '새 버전 있음'), 캐릭터 말투 등록부에 짝 대화 모델 키(model)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 2: 다운로드 탭 기본 화면 — 하위 탭 셋, 줄마다 쉬운 이름·하는 일·쉬운 상태, 받는 동안만 진행 막대·[취소], 원래 이름·빌드·실패 원문은 '▸ 자세히'

지금 다운로드 탭(예전 '라이브러리')은 하위 탭 버튼이 "필수 파일 · Gemma4_QAT · LoRA", 줄 제목이 "llama.cpp (Vulkan) — 항상 최신 버전을 받습니다"·"GptSoVits (TTS 구동/모델)"·"Gemma4 E2B (QAT)"·"루시아 LoRA — Gemma4 E2B"이고, 받지 않은 줄마다 "진행률: 0% (- / -) 속도: - 남은시간: / 상태: 대기"가 뜬다(기본 보기 금지어 한국어 12·영어 10건). 스펙 §4-3대로 바꾼다:

- 하위 탭 "필수 파일 · 대화 모델 · 캐릭터 말투(LoRA)" — 대화 모델 탭 맨 위 카드와 같은 세그먼트 버튼(`.seg`, `aria-pressed`, 묶음 `role="group"`). 버튼·화면 id(`lib-subtab-*`·`lib-view-*`)는 그대로(설명서 촬영이 누른다).
- 줄 하나(`tabs/library/rows.js`): 이름 · 상태 칸 · 버튼 짝 / 하는 일 한 줄 / 진행 막대(받는 동안만 — 전체 크기를 모르면 값 없는 막대) / 상태 줄 / '▸ 자세히'. 상태 칸은 "받지 않음 · 약 89MB"(크기를 알 때만) · "받는 중 42% · 12MB/s · 1분 남음" · "설치됨 · 689MB" · "새 버전 있음"(Task 3이 재료를 넘긴다) · "실패" · "준비 중"(받을 파일이 아직 올라오지 않은 줄 — [받기]가 처음부터 꺼진다) · "받을 수 없음"(이 컴퓨터에서 받지 않는 줄 — NVIDIA 전용 엔진이 NVIDIA 그래픽카드·새 드라이버가 없을 때 등, 쉬운 안내 한 줄). 상태 줄은 서버의 사람 말(3b단계가 쉬운 말로 바꾼 `status_text`)에서 머리 "상태: "를 뗀 것 — 단계("받는 중 (2/5번째 파일)"·"압축 푸는 중..."), 실패 사유("연결 실패 — 인터넷 연결을 확인하고 다시 시도하세요"), 결과("다운로드 완료!"·"취소됨"). 쉬는 줄의 첫 상태("상태: 대기")와 받는 동안의 일반 글("상태: 다운로드 중..." — 상태 칸과 같은 말)은 보이지 않는다. '▸ 자세히'는 원래 이름(llama.cpp (Vulkan)·GPT-SoVITS (ONNX)·FFmpeg·Gemma4 E2B (QAT)…)·대화 엔진의 설치된 빌드·받을 수 없는 까닭(서버 사유)·실패 원문(`download_progress.tech` — `tMsg`로).
- 버튼 짝: [받기]/[다시 받기]/[다시 시도]/[업데이트] ↔ 받는 동안만 [취소]. 포커스를 든 버튼이 숨으면 짝으로 옮긴다(키보드로 [받기]를 누르면 받기가 시작되며 포커스가 [취소]로, 끝나면 [다시 받기]로 — body로 떨어지지 않는다). 요청이 도는 동안 누른 버튼·[전부 받기]는 공용 `js/busy.js`로 바쁨(`setBusy`·`isBusy` — `aria-disabled` + `.is-busy`, 포커스 유지, 바쁜 동안의 누름은 무시). [취소]는 받은 양이 있으면 지금처럼 먼저 묻는다(문구만 '받기').
- 필수 파일 줄 이름은 홈 '처음 설정'과 같은 `js/essentials.js`, 하는 일 한 줄·대화 모델 이름과 필요한 그래픽카드 메모리(설명서 `server/library.md` 표 — E2B·E4B 8GB 안팎, 12B 12~16GB, 26B-A4B 24GB 안팎, 31B 24GB 이상)·원래 이름은 새 표 `tabs/library/catalog.js`. 캐릭터 말투 줄은 캐릭터 이름(서버 `character` — 값이라 번역하지 않는다, `data-user-text`) 머리글 아래 "Gemma4 31B용"(서버 `model` 키 — Task 1), 저장 위치·파일 이름 규칙(서버 `tooltip`)은 그 줄의 '▸ 자세히'. 예전 동적 제목 규칙(`setLlamaTitles` — 엔진 이름·빌드 번호를 제목에)과 옛 서버 응답용 폴백은 없앤다(서버와 웹은 함께 배포된다).
- 대화 엔진 줄이 받기를 마치면 `/api/state`를 다시 읽어 설치된 빌드를 맞춘다(늦게 온 옛 응답은 버린다). 실패한 요청은 결과 알림(서버 기록 + 사이드바).

`tabs/library.js`는 거의 다 바뀌어 통째로 다시 쓴다(줄 키 목록 `ESSENTIAL_KEYS`·`QAT_KEYS`·`LORA_KEY_RE`·`SUBTABS`와 `log` 래퍼는 그대로 — `tests/manager/test_registry.py`·웹 계약 테스트가 본다).

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/tabs/library/catalog.js`
- Create: `OpenMascotAI_Server/Ui/web/js/tabs/library/rows.js`
- Modify(파일 전체): `OpenMascotAI_Server/Ui/web/js/tabs/library.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/busy.js` (머리 주석 — 부르는 곳)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (옛 라이브러리 실패 행·배지 규칙 지우기, 끝에 덧붙이기)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`, `OpenMascotAI_Server/tests/manager/test_registry.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_registry.py`(Edit 도구, 위에서 아래 순서) — 줄 이름·원래 이름 표는 `catalog.js`에서 읽는다(줄 키 목록은 `library.js` 그대로):

test_registry.py — 머리 주석:

바꾸기 전:
```python
# 레지스트리(Core.manager.registry)와 그 키를 하드코딩한 프런트(Ui/web/js/tabs/library.js)의
# 정합을 함께 본다 — 구 tests/test_ui_layout.py의 "탭 행 == 레지스트리 항목" 검증 대체.
```
바꾼 뒤:
```python
# 레지스트리(Core.manager.registry)와 그 키를 하드코딩한 프런트(Ui/web/js/tabs/library.js — 줄 키, tabs/library/catalog.js — 줄 이름·
# 원래 이름 표)의 정합을 함께 본다 — 구 tests/test_ui_layout.py의 "탭 행 == 레지스트리 항목" 검증 대체.
```

test_registry.py — `LIBRARY_JS`:

바꾸기 전:
```python
LIBRARY_JS = os.path.join(REPO_ROOT, "Ui", "web", "js", "tabs", "library.js")
```
바꾼 뒤:
```python
LIBRARY_JS = os.path.join(REPO_ROOT, "Ui", "web", "js", "tabs", "library.js")
CATALOG_JS = os.path.join(REPO_ROOT, "Ui", "web", "js", "tabs", "library", "catalog.js")
```

test_registry.py — `test_speaker_label_and_web_row`:

바꾸기 전:
```python
    """essential_check._LABELS와 library.js ROW_TITLES에 Speaker 행이 빠짐없이 반영됐는지 확인.

    ROW_TITLES 키 누락은 화면에 "undefined"가 찍히는 조용한 실패라 (제목이 동적인
    LlamaCpp·LlamaCppCuda를 뺀) ESSENTIAL_KEYS+QAT_KEYS 전체와 키 집합까지 맞춰본다."""
```
바꾼 뒤:
```python
    """essential_check._LABELS와 다운로드 탭 표(catalog.js ORIGINAL_NAMES — '▸ 자세히'의 원래 이름)에 Speaker 줄이 빠짐없이 반영됐는지 확인.

    원래 이름 키가 빠지면 그 줄의 '▸ 자세히'가 비는 조용한 실패라 ESSENTIAL_KEYS+QAT_KEYS 전체와 키 집합까지 맞춰 본다(줄 이름은
    js/essentials.js·catalog.js MODELS — 웹 계약 테스트가 본다)."""
```

test_registry.py — `test_qat_size_labels_match_library_row_titles`:

바꾸기 전:
```python

    essential_keys = _js_string_array(source, "ESSENTIAL_KEYS")
    qat_keys = _js_string_array(source, "QAT_KEYS")
    expected_row_title_keys = set(essential_keys + qat_keys) - {"LlamaCpp", "LlamaCppCuda"}

    m = re.search(r"const\s+ROW_TITLES\s*=\s*\{(.*?)\n\};", source, re.S)
    assert m, "library.js에서 ROW_TITLES 선언을 찾지 못했습니다"
    row_title_keys = set(re.findall(r'(\w+):\s*"', m.group(1)))

    assert row_title_keys == expected_row_title_keys

    speaker_title = re.search(r'Speaker:\s*"([^"]+)"', m.group(1))
    assert speaker_title and speaker_title.group(1) == "화자 인식 모델 (내 목소리만 듣기)"


def test_qat_size_labels_match_library_row_titles():
    """LoRA 행 제목(_QAT_SIZE_LABELS)과 QAT 행 제목(ROW_TITLES)은 '(QAT)' 접미만 달라야 한다 —
    JS 쪽 라벨만 고치면 LoRA 행이 옛 이름을 달고 나온다."""
    from Core.manager.registry import _QAT_SIZE_LABELS

    with open(LIBRARY_JS, encoding="utf-8") as f:
        source = f.read()
    m = re.search(r"const\s+ROW_TITLES\s*=\s*\{(.*?)\n\};", source, re.S)
    assert m, "library.js에서 ROW_TITLES 선언을 찾지 못했습니다"
    titles = dict(re.findall(r'(\w+):\s*"([^"]+)"', m.group(1)))
    for key, label in _QAT_SIZE_LABELS.items():
        assert titles[key] == f"{label} (QAT)", key
```
바꾼 뒤:
```python
    with open(CATALOG_JS, encoding="utf-8") as f:
        catalog = f.read()

    essential_keys = _js_string_array(source, "ESSENTIAL_KEYS")
    qat_keys = _js_string_array(source, "QAT_KEYS")
    m = re.search(r"export const ORIGINAL_NAMES = \{(.*?)\n\};", catalog, re.S)
    assert m, "catalog.js에서 ORIGINAL_NAMES 선언을 찾지 못했습니다"
    assert set(re.findall(r'(\w+):\s*"', m.group(1))) == set(essential_keys + qat_keys)

    speaker = re.search(r'Speaker:\s*"([^"]+)"', m.group(1))
    assert speaker and speaker.group(1) == "3D-Speaker CAM++"


def test_qat_size_labels_match_library_row_titles():
    """대화 모델 줄 이름(catalog.js MODELS — "(QAT)" 없이)은 서버 라벨(_QAT_SIZE_LABELS)과 같고, '▸ 자세히'의 원래 이름(ORIGINAL_NAMES)만
    '(QAT)'를 붙인다(스펙 2026-10-13 control-panel-ui §4-3). JS 쪽 이름만 고치면 캐릭터 말투 줄("… 용")과 어긋난다."""
    from Core.manager.registry import _QAT_SIZE_LABELS

    with open(CATALOG_JS, encoding="utf-8") as f:
        source = f.read()
    names = dict(re.findall(r'\{ key: "(\w+)", name: "([^"]+)"', source))
    m = re.search(r"export const ORIGINAL_NAMES = \{(.*?)\n\};", source, re.S)
    assert names and m, "catalog.js에서 MODELS·ORIGINAL_NAMES 선언을 찾지 못했습니다"
    originals = dict(re.findall(r'(\w+):\s*"([^"]+)"', m.group(1)))
    for key, label in _QAT_SIZE_LABELS.items():
        assert names[key] == label and originals[key] == f"{label} (QAT)", key
```


`OpenMascotAI_Server/tests/manager/test_web_ui_static.py`(Edit 도구, 위에서 아래 순서) — 옛 화면을 전제로 한 다운로드 테스트 여섯을 새 화면 계약으로 바꾸고, 파일 끝에 새 계약 테스트를 덧붙인다(줄 그리기·하위 탭·포커스 넘기기·표):

test_web_ui_static.py — `test_library_tab_lora_rows_use_server_title_and_tooltip`:

바꾸기 전:
```python
    """LoRA 행 제목·툴팁은 서버 페이로드(title/tooltip)를 textContent/title 속성으로만 싣는다 — innerHTML 금지."""
    js = _read("tabs/library.js")
    assert "item.tooltip" in js and "item.title" in js
    assert "row.title = item.tooltip" in js
    assert "${item.title}" not in js and "${item.tooltip}" not in js   # innerHTML 경유 금지
```
바꾼 뒤:
```python
    """캐릭터 말투(LoRA) 줄(스펙 2026-10-13 control-panel-ui §4-3) — 서버 lora_items를 캐릭터별로 묶고(character — 값이라 번역하지 않는다)
    줄 이름은 짝이 되는 대화 모델 이름("Gemma4 31B용" — 서버 model 키), 저장 위치·파일 이름 규칙(서버 tooltip)은 그 줄의 '▸ 자세히'.
    서버 글은 textContent·tMsg로만 — innerHTML 금지. 서버 제목("… LoRA — …")은 LoRA 단독 표기라 쓰지 않는다."""
    js = _read("tabs/library.js")
    assert 'tMsg(item, "tooltip")' in js and "item.title" not in js and "row.title = item.tooltip" not in js
    assert 't("{0}용", modelName(item.model))' in js and "heads[i].textContent = name" in js
    assert "${item.title}" not in js and "${item.tooltip}" not in js   # innerHTML 경유 금지
    assert '<h4 class="lib-group" data-user-text></h4>' in js, "캐릭터 이름 머리글은 비워 두고 textContent로 넣는다"
```

test_web_ui_static.py — `test_library_tab_has_cuda_row`:

바꾸기 전:
```python
    src = _read("tabs/library.js")
    # cuda_item은 기동 시 확정한 항목(행 활성 여부와 같은 근거), cuda_supported(OS 게이트)는
    # 구버전 응답 폴백에서 리눅스 '선택 · NVIDIA 전용' 문구가 새지 않게 하는 조건이다
    for needle in ('"LlamaCppCuda"', "llama_installed_builds", "cuda_availability",
                   "cuda_supported", "cuda_item", "setLlamaTitles", "llama.cpp (CUDA"):
        assert needle in src, f"{needle} 누락"
    assert "TODO(Task 12)" not in src
```
바꾼 뒤:
```python
    """대화 엔진 (NVIDIA 전용, 선택) 줄(스펙 2026-10-13 control-panel-ui §4-3) — 받을 판·설치된 빌드는 '▸ 자세히'(원래 이름 llama.cpp
    (CUDA 13.x)), 이 컴퓨터에서 받을 수 없으면 '받을 수 없음'과 쉬운 안내 한 줄, 서버 사유는 '▸ 자세히'(rows.js). cuda_item은 기동 때 정한
    필수 항목(줄의 실제 활성 여부와 같은 근거). 예전 제목 규칙(setLlamaTitles — 엔진 이름·빌드 번호가 제목에)은 없앴다."""
    src = _read("tabs/library.js")
    for needle in ('"LlamaCppCuda"', "llama_installed_builds", "cuda_item", "builds.cuda_version || item.version",
                   't("NVIDIA 그래픽카드와 새 드라이버가 있어야 받을 수 있습니다")', 't("설치된 빌드: {0}", installed)'):
        assert needle in src, f"{needle} 누락"
    for gone in ("setLlamaTitles", "cuda_supported", "cuda_availability", "TODO(Task 12)"):
        assert gone not in src, f"{gone} 잔존"
    rows = _read("tabs/library/rows.js")
    assert 't("받을 수 없는 까닭: {0}", statusWords(p))' in rows and 't("받을 수 없음")' in rows
```

test_web_ui_static.py — `test_library_cancel_confirm_and_failed_rows`:

바꾸기 전:
```python
    """U12: 받은 양이 있으면 취소 전에 묻고, 실패 행은 빨강 + [다시 시도](같은 항목 재요청)."""
    lib = _read("tabs/library.js")
    start = lib.index("getElementById(`lib-cancel-${key}`).addEventListener")
    cancel = lib[start:lib.index("});", start)]
    assert "received > 0" in cancel and "window.confirm(" in cancel
    assert cancel.index("window.confirm(") < cancel.index("/cancel`")
    row = _fn_body(lib, "function applyRowState(")
    assert "failed" in row and '"log-error"' in row and '"lib-row-error"' in row, "실패 행은 빨강(글자·테두리)"
    assert 't("다시 시도")' in row and 't("다운로드")' in row and "start.textContent" in row, "실패 행 버튼은 [다시 시도]"
    assert "DOWNLOAD_ERROR_TEXT[payload.error_code]" in row
    assert ".card.lib-row-error" in _read_css("style.css")
```
바꾼 뒤:
```python
    """U12: 받은 양이 있으면 취소 전에 묻고, 실패 줄은 빨강(상태 칸·상태 줄 — '실패'라는 글자로도 말한다) + [다시 시도](같은 항목을
    다시 요청). 서버 상태 글이 없을 때만 코드별 문구(DOWNLOAD_ERROR_TEXT)로 대신한다(줄 그리기 — tabs/library/rows.js)."""
    lib = _read("tabs/library.js")
    start = lib.index('cancel.addEventListener("click"')
    cancel = lib[start:lib.index("});", start)]
    assert "received > 0" in cancel and "window.confirm(" in cancel
    assert cancel.index("window.confirm(") < cancel.index("/cancel`")
    row = _fn_body(_read("tabs/library/rows.js"), "export function paintRow(")
    assert 'state = t("실패")' in row and '"lib-status log-error"' in row and "row.dataset.state = kind" in row
    assert 't("다시 시도")' in row and 't("받기")' in row and "setText(start," in row, "실패 줄 버튼은 [다시 시도]"
    assert "DOWNLOAD_ERROR_TEXT[p.error_code]" in row
    assert '.lib-row[data-state="failed"] .lib-state' in _read_css("style.css")
```

test_web_ui_static.py — `test_library_error_codes_match_server_download_codes`:

바꾸기 전:
```python
    from Core.manager.download_jobs import _ERROR_STATUS
    lib = _read("tabs/library.js")
```
바꾼 뒤:
```python
    from Core.manager.download_jobs import _ERROR_STATUS
    lib = _read("tabs/library/rows.js")                                       # 줄 그리기 모듈(탭별 기본 화면 5b)
```

test_web_ui_static.py — `test_library_rows_show_install_state_size_and_coming_soon`:

바꾸기 전:
```python
    """U5: 행에 설치됨 배지·용량·[다시 받기], 리포 ID가 빈 항목은 처음부터 비활성 + 준비 중. 서버 사람 말 상태 줄이 우선."""
    lib = _read("tabs/library.js")
    for needle in ("lib-badge-${key}", "lib-size-${key}", "payload.installed === true", "payload.available === false",
                   't("설치됨")', 't("준비 중", { ctx: "업로드 전" })', 't("다시 받기")', "payload.size_bytes"):
        assert needle in lib, f"library.js: {needle} 누락"
    row = _fn_body(lib, "function applyRowState(")
    assert "unavailable" in _fn_body(lib, "function applyRowState(").split("start.disabled")[1].split(";")[0]
    # S4 후속: 서버의 사람 말("{0} 필요, {1} 남음")이 있으면 그것, 코드별 고정 문구는 서버 문구가 없을 때만
    assert row.index("payload.status_text") < row.index("DOWNLOAD_ERROR_TEXT[payload.error_code]")
    css = _read_css("style.css")
    assert ".lib-badge.installed" in css
```
바꾼 뒤:
```python
    """U5 → 스펙 2026-10-13 control-panel-ui §4-3: 줄의 상태 칸은 쉬운 말 — "받지 않음 · 약 89MB" · "받는 중 42% · 12MB/s · 1분 남음" ·
    "설치됨 · 689MB" · "새 버전 있음" · "실패" · "준비 중"(리포 ID가 빈 항목 — 처음부터 [받기]가 꺼진다) · "받을 수 없음". 진행 막대는 받는
    동안만(전체 크기를 모르면 값 없는 막대). 상태 줄은 서버 사람 말(머리 "상태: "를 뗀다)이 우선이고 코드별 문구는 서버 글이 없을 때만."""
    rows = _read("tabs/library/rows.js")
    row = _fn_body(rows, "export function paintRow(")
    for needle in ("p.installed === true", "p.available === false", 't("설치됨 · {0}", size)', 't("받지 않음 · 약 {0}", size)',
                   't("준비 중", { ctx: "업로드 전" })', 't("새 버전 있음")', 't("다시 받기")', "sizeText(p.size_bytes)",
                   'start.disabled = kind === "off" || pending', "bar.hidden = !running", 'bar.removeAttribute("value")'):
        assert needle in row, f"rows.js paintRow: {needle} 누락"
    assert row.index("statusWords(p)") < row.index("DOWNLOAD_ERROR_TEXT[p.error_code]"), "서버 사람 말이 먼저"
    run = _fn_body(rows, "function runningText(")
    assert 't("받는 중 {0}%", pct)' in run and "`${speed}/s`" in run and "remainingText(p.eta_s)" in run
    assert 'const head = t("상태: {0}", "");' in _fn_body(rows, "export function statusWords(")
    css = _read_css("style.css")
    assert '.lib-row[data-state="installed"] .lib-state' in css and ".lib-desc:empty, .lib-status:empty" in css
    for gone in (".lib-badge", ".card.lib-row-error"):
        assert gone not in css, f"style.css: 없앤 줄 모양 {gone} 잔존"
```

test_web_ui_static.py — `test_s10_cuda_row_reason_is_true_for_linux`:

바꾸기 전:
```python
    받는다는 사실만 말한다. 라이브러리 탭 폴백 문구와 서버 사유가 같은 문장이다."""
```
바꾼 뒤:
```python
    받는다는 사실만 말한다. 다운로드 탭은 그 서버 사유를 '▸ 자세히'에 그대로(tMsg) 보인다 — 웹에 같은 문장을 따로 두지 않는다
    (예전 라이브러리 탭 폴백 제목은 없앴다, 탭별 기본 화면 5b)."""
```

test_web_ui_static.py — `test_s10_cuda_row_reason_is_true_for_linux`:

바꾸기 전:
```python
    assert "CUDA 프리빌드 없음" not in lib and f't("{reason}")' in lib
```
바꾼 뒤:
```python
    assert "CUDA 프리빌드 없음" not in lib and reason not in lib
    assert 't("받을 수 없는 까닭: {0}", statusWords(p))' in _read("tabs/library/rows.js")
```

test_web_ui_static.py 끝에 덧붙인다:

```python


# ── 탭별 기본 화면 5b(다운로드·기기 연결 — 스펙 2026-10-13 control-panel-ui §4-3·§4-4) ─────────────────────────────
def test_downloads_tab_plain_rows_subtabs_and_focus():
    """다운로드 탭(스펙 2026-10-13 control-panel-ui §4-3) — 하위 탭 셋 "필수 파일 · 대화 모델 · 캐릭터 말투(LoRA)"(세그먼트 버튼,
    aria-pressed). 필수 파일 줄 이름은 홈과 같은 쉬운 이름(essentials.js), 줄마다 하는 일 한 줄(catalog.js ROLES), 원래 이름(llama.cpp·
    GptSoVits·FFmpeg…·"(QAT)")은 '▸ 자세히'에만(catalog.js ORIGINAL_NAMES — 키 대조는 tests/manager/test_registry.py). 대화 모델 줄 이름은
    "(QAT)" 없이 + 필요한 그래픽카드 메모리(설명서 표). 버튼 짝([받기]↔[취소])은 포커스를 든 쪽이 숨으면 짝으로 옮기고, 요청 중인 버튼은
    공용 js/busy.js로 바쁨(aria-disabled — 포커스 유지). 줄은 알림 영역이 아니다(받는 중에는 0.5초마다 바뀐다)."""
    from Core.manager.registry import build_default_registry, build_essential_registry
    lib = _read("tabs/library.js")
    for needle in ('id="lib-subtab-essential" class="active" aria-pressed="true"', 'class="seg" id="lib-subtabs" role="group"',
                   'btn.setAttribute("aria-pressed", String(active))', "t(ESSENTIAL_NAMES[key])", "roleText(key)",
                   't("필요한 그래픽카드 메모리: {0}", t(m.need))', 't("전부 받기")', 'from "./library/rows.js"',
                   'from "./library/catalog.js"', 'from "../essentials.js"', 'import { isBusy, setBusy } from "../busy.js";',
                   "if (isBusy(start) || start.disabled) return;", "setBusy(start, true)", "if (isBusy(cancel)) return;",
                   "setBusy(cancel, true)", "if (isBusy(btn)) return;", "setBusy(btn, true)"):
        assert needle in lib, f"library.js: {needle} 누락"
    assert ".disabled = true" not in lib and "function setBusy(" not in lib, "바쁨은 공용 js/busy.js — disabled가 아니다(포커스가 body로 떨어지지 않게)"
    for old in ("Gemma4_QAT", '"전부 다운로드"', "진행률:", "남은시간", "LLM 탭", "ROW_TITLES", "humanTime"):
        assert old not in lib, f"library.js에 옛 문구·이름 {old!r}"
    rows = _read("tabs/library/rows.js")
    row = _fn_body(rows, "export function paintRow(")
    assert "if (running && hadStart) cancel.focus();" in row and "else if (!running && hadCancel) start.focus();" in row
    assert "lastDetail.get(key) !== sig" in row and "fillMore(`lib-more-${key}`, lines, raw)" in row
    assert "moreHtml(`lib-more-${key}`)" in _fn_body(rows, "export function rowHtml(")
    assert "aria-live" not in rows and 'role="status"' not in rows, "받는 중에는 0.5초마다 바뀐다 — 알림 영역에 두지 않는다"
    assert "el.textContent !== text" in _fn_body(rows, "function setText(")
    cat = _read("tabs/library/catalog.js")
    block = cat[cat.index("export const ROLES = {"):]
    roles = dict(re.findall(r'^\s*([A-Za-z]+): "([^"]+)", // loc-key', block[:block.index("\n};")], re.M))
    assert list(roles) == [i.key for i in build_essential_registry(system="Windows")], "하는 일 한 줄은 필수 파일마다(등록부 순서)"
    models = re.findall(r'\{ key: "([A-Za-z0-9_]+)", name: "([^"]+)", need: "([^"]+)" \}', cat)
    assert [m[0] for m in models] == list(build_default_registry().items), "대화 모델 줄은 등록부와 같은 키·순서"
    for word in ("llama.cpp", "GptSoVits", "GPT-SoVITS", "FFmpeg", "Vulkan", "CUDA", "QAT", "ONNX", "Qwen"):
        assert not any(word in text for text in list(roles.values()) + [m[1] for m in models]), f"줄 이름·하는 일에 {word}"
    assert 'from "' not in cat, "catalog.js는 아무것도 import하지 않는다"
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_registry.py -k "library_tab_lora_rows or library_tab_has_cuda_row or library_cancel_confirm or library_error_codes or library_rows_show_install or s10_cuda_row_reason or downloads_tab_plain_rows or speaker_label_and_web_row or qat_size_labels_match" -q -p no:cacheprovider`
Expected: FAIL — `9 failed, 145 deselected`(`tabs/library/rows.js`·`catalog.js`가 없다 — `FileNotFoundError`, `library.js`가 옛 화면이다)

- [ ] **Step 3: 표 `tabs/library/catalog.js` 만들기**

`OpenMascotAI_Server/Ui/web/js/tabs/library/catalog.js`를 Write 도구로 만든다. 아무것도 import하지 않는다(원문 표 — 쓰는 곳에서 `t()`):

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/library/catalog.js
// 다운로드 탭의 표(스펙 2026-10-13 control-panel-ui §4-3·§8 — 줄의 쉬운 이름·하는 일·원래 이름은 웹 쪽 표로 둔다). 필수 파일 줄의 쉬운
// 이름은 홈과 같은 js/essentials.js(ESSENTIAL_NAMES), 하는 일 한 줄은 ROLES, 대화 모델 줄은 MODELS(이름 — "(QAT)" 없이 — 과 필요한
// 그래픽카드 메모리: 사용설명서 server/library.md 표 기준), 엔진·모델의 원래 이름(llama.cpp·GptSoVits·FFmpeg…·"(QAT)")은 '▸ 자세히'에만
// 쓰는 ORIGINAL_NAMES(기본 화면 글 검사 밖). 키는 서버 등록부(Core/manager/registry.py)와 같다 — 웹 계약 테스트가 대조한다.
// 원문(모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다) — 쓰는 곳에서 t(). 아무것도 import하지 않는다. 부르는 곳: tabs/library.js.
// EN: Tables for the Downloads tab — one-line role of each essential file, chat-model names with the graphics memory they need
//     (from the manual's table) and the original engine/model names shown only in the Details fold. Keys match the server registry.
// ──────────────────────────────────────────────────────────────────────────────

// 필수 파일 키 → 하는 일 한 줄(원문). Speaker의 {0}은 캐릭터 앱 화면 이름 '내 목소리만 듣기'(client_screens.js — 그릴 때 끼운다)
export const ROLES = {
  LlamaCpp: "캐릭터가 대화할 때 쓰는 엔진입니다 — 어느 그래픽카드에서나 돌아가고, 받을 때마다 가장 새 버전을 받습니다", // loc-key
  LlamaCppCuda: "NVIDIA 그래픽카드에서 대화를 더 빠르게 합니다 — 받지 않아도 됩니다", // loc-key
  GptSoVits: "캐릭터의 목소리를 만듭니다", // loc-key
  Ffmpeg: "목소리 파일을 변환하고 말 속도를 맞춥니다", // loc-key
  Emotion: "캐릭터가 한 말의 감정을 읽어 표정과 목소리 느낌을 고릅니다", // loc-key
  Asr: "마이크로 한 말을 글자로 바꿉니다", // loc-key
  Speaker: "캐릭터 앱의 '{0}'에서 내 목소리를 알아봅니다", // loc-key
};

// 대화 모델 줄 — 다운로드 키·쉬운 이름(모델 이름은 고유명사라 번역하지 않는다)·필요한 그래픽카드 메모리(원문 — 쓰는 곳에서 t(),
// 한글이 없는 것은 그대로). 순서는 서버 등록부(build_default_registry)와 같다
export const MODELS = [
  { key: "Gemma4_e2b", name: "Gemma4 E2B", need: "8GB 안팎" }, // loc-key
  { key: "Gemma4_e4b", name: "Gemma4 E4B", need: "8GB 안팎" }, // loc-key
  { key: "Gemma4_12b", name: "Gemma4 12B", need: "12~16GB" },
  { key: "Gemma4_26b_a4b", name: "Gemma4 26B-A4B", need: "24GB 안팎" }, // loc-key
  { key: "Gemma4_31b", name: "Gemma4 31B", need: "24GB 이상" }, // loc-key
];

// 원래 이름 — '▸ 자세히'에만(엔진·모델 이름은 기본 화면에 쓰지 않는다, 공통 설계 §5-3). 고유명사라 번역하지 않는다
export const ORIGINAL_NAMES = {
  LlamaCpp: "llama.cpp (Vulkan)",
  LlamaCppCuda: "llama.cpp (CUDA)",
  GptSoVits: "GPT-SoVITS (ONNX)",
  Ffmpeg: "FFmpeg",
  Emotion: "KoELECTRA emotion (ONNX)",
  Asr: "Qwen3-ASR 0.6B",
  Speaker: "3D-Speaker CAM++",
  Gemma4_e2b: "Gemma4 E2B (QAT)",
  Gemma4_e4b: "Gemma4 E4B (QAT)",
  Gemma4_12b: "Gemma4 12B (QAT)",
  Gemma4_26b_a4b: "Gemma4 26B-A4B (QAT)",
  Gemma4_31b: "Gemma4 31B (QAT)",
};

/** 대화 모델 다운로드 키 → 쉬운 이름(모르는 키면 키 그대로). */
export function modelName(key) {
  const m = MODELS.find((x) => x.key === key);
  return m ? m.name : String(key || "");
}
```


- [ ] **Step 4: 줄 그리기 `tabs/library/rows.js` 만들기**

`OpenMascotAI_Server/Ui/web/js/tabs/library/rows.js`를 Write 도구로 만든다 — 실패 코드 문구 표 `DOWNLOAD_ERROR_TEXT`는 예전 `library.js`에서 옮긴다(서버 `download_jobs._ERROR_STATUS`와 같은 원문 — 웹 계약 테스트가 대조):

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/library/rows.js
// 다운로드 탭 줄 하나(스펙 2026-10-13 control-panel-ui §4-3) — 쉬운 이름·하는 일 한 줄·상태 칸("받지 않음 · 약 89MB" · "받는 중 42% ·
// 12MB/s · 1분 남음" · "설치됨" · "새 버전 있음" · "실패" · "준비 중" · "받을 수 없음")·버튼 짝([받기]/[다시 받기]/[업데이트]/[다시 시도] ↔
// 받는 동안만 [취소])·진행 막대(받는 동안만)·상태 줄(서버 상태 글에서 머리 "상태: "를 뗀 단계·실패 사유·결과)·'▸ 자세히'(원래 이름·
// 빌드 번호·실패 원문 tech — 기본 화면 글 검사 밖).
// 그리기만 한다 — 받기·취소 요청과 자료(/api/state.downloads·ws download_progress)는 tabs/library.js가 준다. 글이 같으면 다시 쓰지 않는다
// (끌어 잡은 글자 선택·화면 낭독기 위치를 지킨다). 포커스를 든 버튼이 숨으면 짝 버튼으로 옮긴다(키보드 사용자가 body로 떨어지지 않게).
// 서버 글은 tMsg로, 이름·글은 textContent로만 넣는다. 상태 칸·상태 줄은 알림 영역(live region)이 아니다 — 받는 중에는 0.5초마다 바뀐다.
// 실패 사유 코드(error_code)별 문구 DOWNLOAD_ERROR_TEXT는 서버 상태 글이 없을 때만 쓴다 — 서버(download_jobs._ERROR_STATUS)와 같은
// 원문(같은 번역 키)이다(웹 계약 테스트가 대조).
// EN: One Downloads-tab row — plain name, one-line role, a state cell, the action/cancel button pair (focus moves between them),
//     a progress bar only while downloading, the server's step/failure line without its "Status:" prefix and a Details fold
//     (original name, build, raw failure). Rendering only; tabs/library.js owns data and requests. Not a live region.
// ──────────────────────────────────────────────────────────────────────────────
import { fillMore, moreHtml } from "../../details.js";
import { t, tMsg } from "../../i18n.js";

// 실패 사유 코드 → 상태 글(서버 상태 글이 없을 때만). 서버 Core/manager/download_jobs.py _ERROR_STATUS와 같은 원문이다(번역 키를 함께 쓴다).
// 문구는 원문 — 쓰는 곳에서 t()
const DOWNLOAD_ERROR_TEXT = {
  network: "상태: 연결 실패 — 인터넷 연결을 확인하고 다시 시도하세요", // loc-key
  timeout: "상태: 시간 초과 — 잠시 뒤 다시 시도하세요", // loc-key
  disk_full: "상태: 저장 공간 부족 — 공간을 비운 뒤 다시 시도하세요", // loc-key
  permission: "상태: 권한 없음 — 폴더 쓰기 권한을 확인하세요", // loc-key
};
// 상태 줄에 따로 보이지 않는 서버 원문 — 쉬는 줄의 첫 상태 글과 받는 동안의 일반 글(상태 칸의 "받는 중 42% …"와 같은 말)
const QUIET_STATUS = new Set(["상태: 대기", "상태: 다운로드 중..."]);   // loc-ignore — 서버 원문 비교
const KIB = 1024;
const lastDetail = new Map();       // 줄 키 → 지금 '▸ 자세히'에 든 글의 서명 — 같으면 다시 채우지 않는다(펼침·글자 선택 유지)

/** 줄 HTML — 이름·하는 일·상태는 비워 두고 부르는 쪽(setRowText)·paintRow가 textContent로 채운다. 고정 문구뿐. */
export function rowHtml(key) {
  return `
    <li class="lib-row" id="lib-row-${key}">
      <div class="row lib-row-head">
        <span class="lib-title" id="lib-title-${key}"></span>
        <span class="lib-state" id="lib-state-${key}"></span>
        <span class="spacer"></span>
        <button type="button" id="lib-start-${key}">${t("받기")}</button>
        <button type="button" id="lib-cancel-${key}" hidden>${t("취소")}</button>
      </div>
      <div class="lib-desc muted" id="lib-desc-${key}"></div>
      <progress id="lib-bar-${key}" class="lib-bar" max="100" value="0" aria-labelledby="lib-title-${key}" hidden></progress>
      <div class="lib-status" id="lib-status-${key}"></div>
      ${moreHtml(`lib-more-${key}`)}
    </li>`;
}

/** el의 글이 text와 다를 때만 바꾼다(같은 글을 다시 넣으면 끌어 잡은 선택·화면 낭독기 위치가 풀린다). */
function setText(el, text) {
  if (el && el.textContent !== text) el.textContent = text;
}

/** 줄 이름·하는 일 한 줄을 넣는다(번역된 글 — 비면 하는 일 줄은 CSS가 숨긴다). */
export function setRowText(key, title, desc = "") {
  setText(document.getElementById(`lib-title-${key}`), title);
  setText(document.getElementById(`lib-desc-${key}`), desc);
}

/** 바이트 → "89MB"·"2.1GB"·"512KB"(1024 단위, GB는 소수 한 자리). 모르거나 0 이하면 "". */
export function sizeText(bytes) {
  const n = Number(bytes);
  if (bytes === null || bytes === undefined || !Number.isFinite(n) || n <= 0) return "";
  if (n >= KIB ** 3) return `${(n / KIB ** 3).toFixed(1)}GB`;
  if (n >= KIB ** 2) return `${Math.round(n / KIB ** 2)}MB`;
  return `${Math.max(1, Math.round(n / KIB))}KB`;
}

/** 남은 초 → "30초 남음"·"2분 남음"·"1시간 5분 남음". 모르면 "". */
export function remainingText(sec) {
  const s = Number(sec);
  if (sec === null || sec === undefined || !Number.isFinite(s) || s < 0) return "";
  if (s < 60) return t("{0}초 남음", Math.max(1, Math.ceil(s)));
  const minutes = Math.round(s / 60);
  if (minutes < 60) return t("{0}분 남음", minutes);
  const h = Math.floor(minutes / 60);
  const m = minutes % 60;
  return m ? t("{0}시간 {1}분 남음", h, m) : t("{0}시간 남음", h);
}

/** 서버 상태 글(status_text — "상태: 연결 실패 — …")을 번역해 머리 "상태: "를 뗀다 — 줄 머리는 상태 칸이 맡는다. 첫 글자는 대문자(영어). */
export function statusWords(p) {
  if (!p || !p.status_text) return "";
  const text = tMsg(p, "status_text");
  const head = t("상태: {0}", "");
  const body = head && text.startsWith(head) ? text.slice(head.length) : text;
  return body.charAt(0).toUpperCase() + body.slice(1);
}

/** 받는 동안의 상태 칸 — "받는 중 42% · 12MB/s · 1분 남음"(전체 크기를 모르면 퍼센트, 속도·남은 시간은 알 때만). */
function runningText(p) {
  const total = Number(p.total) || 0;
  const pct = Math.max(0, Math.min(100, Number(p.pct) || 0));
  const parts = [total > 0 ? t("받는 중 {0}%", pct) : t("받는 중")];
  const speed = sizeText(p.speed_bps);
  if (speed) parts.push(`${speed}/s`);
  const left = remainingText(p.eta_s);
  if (left) parts.push(left);
  return parts.join(" · ");
}

/**
 * 줄을 페이로드(download_progress — key, running, done, error, error_code, tech, pct, received, total, speed_bps, eta_s,
 * status_text, disabled, available, installed, size_bytes)대로 그린다. opts:
 *   update   — 설치돼 있는데 새 버전이 있다(대화 엔진 줄 — /api/state.llama_update)
 *   offHint  — 이 컴퓨터에서 받을 수 없는 줄(disabled)의 안내 한 줄(없으면 "이 컴퓨터에서는 받지 않습니다")
 *   detail   — '▸ 자세히' 글 줄(원래 이름·빌드 번호 등). 받을 수 없는 까닭(서버 상태 글)·실패 원문(tech)은 여기서 더한다.
 */
export function paintRow(key, payload, opts = {}) {
  const row = document.getElementById(`lib-row-${key}`);
  if (!row) return;
  const p = payload || {};
  const running = Boolean(p.running);
  const failed = Boolean(p.error) && !running;
  const off = Boolean(p.disabled) && !running;              // 이 컴퓨터에서 받을 수 없는 항목(OS·NVIDIA 조건)
  const pending = p.available === false && !running;        // 받을 파일이 아직 올라오지 않은 항목
  const installed = p.installed === true;
  const update = installed && !running && !failed && Boolean(opts.update);
  const size = sizeText(p.size_bytes);
  // 설치돼 있으면 받을 곳이 아직 없어도(직접 넣은 모델 폴더) '설치됨' — [다시 받기]는 받을 곳이 생길 때까지 꺼 둔다
  const kind = running ? "running" : failed ? "failed" : off ? "off"
    : update ? "update" : installed ? "installed" : pending ? "pending" : "missing";
  row.dataset.state = kind;

  let state;
  if (kind === "running") state = runningText(p);
  else if (kind === "failed") state = t("실패");
  else if (kind === "off") state = t("받을 수 없음");
  else if (kind === "pending") state = t("준비 중", { ctx: "업로드 전" });   // 문맥 키 — 같은 원문이 표시등 낱말(기동 중)로도 쓰인다
  else if (kind === "update") state = t("새 버전 있음");
  else if (kind === "installed") state = size ? t("설치됨 · {0}", size) : t("설치됨");
  else state = size ? t("받지 않음 · 약 {0}", size) : t("받지 않음");
  setText(document.getElementById(`lib-state-${key}`), state);

  // 상태 줄 — 받을 수 없는 줄은 안내, 쉬는 줄의 첫 상태·받는 동안의 일반 글·올라오기 전 줄은 비우고, 그 밖은 서버 글(단계·실패 사유·결과)
  const status = document.getElementById(`lib-status-${key}`);
  let line = "";
  if (kind === "off") line = opts.offHint || t("이 컴퓨터에서는 받지 않습니다");
  else if (kind === "failed") {
    line = statusWords(p) || (DOWNLOAD_ERROR_TEXT[p.error_code] ? statusWords({ status_text: DOWNLOAD_ERROR_TEXT[p.error_code] }) : "");
  } else if (kind !== "pending" && !QUIET_STATUS.has(p.status_text)) line = statusWords(p);
  setText(status, line);
  status.className = kind === "failed" ? "lib-status log-error" : (p.done && kind !== "running" && kind !== "off" ? "lib-status log-success" : "lib-status");

  // 버튼 짝 — 받는 동안만 [취소]. 포커스를 든 버튼이 숨으면 짝으로 옮긴다
  const start = document.getElementById(`lib-start-${key}`);
  const cancel = document.getElementById(`lib-cancel-${key}`);
  setText(start, kind === "failed" ? t("다시 시도") : kind === "update" ? t("업데이트", { ctx: "다운로드 버튼" })
    : installed ? t("다시 받기") : t("받기"));
  const hint = kind === "update" ? t("가장 새 버전을 받아 바꿉니다 — 서버를 다시 시작하면 새 버전을 씁니다")
    : (installed && kind !== "failed" ? t("이미 받은 파일은 확인만 하고 건너뛰며, 빠지거나 깨진 파일만 다시 받습니다") : "");
  if (hint) start.title = hint;
  else start.removeAttribute("title");
  start.disabled = kind === "off" || pending;               // 처음부터 받을 수 없는 줄 — 포커스를 든 채 바뀌는 일은 없다
  const hadStart = document.activeElement === start;
  const hadCancel = document.activeElement === cancel;
  start.hidden = running;
  cancel.hidden = !running;
  if (running && hadStart) cancel.focus();
  else if (!running && hadCancel) start.focus();

  // 진행 막대 — 받는 동안만. 전체 크기를 모르면(목록 조회·압축 풀기) 값 없는 막대(움직이는 모양)
  const bar = document.getElementById(`lib-bar-${key}`);
  bar.hidden = !running;
  if (running && Number(p.total) > 0) bar.value = Math.max(0, Math.min(100, Number(p.pct) || 0));
  else if (running) bar.removeAttribute("value");

  // '▸ 자세히' — 부르는 쪽 글 + 받을 수 없는 까닭(서버 상태 글) + 실패·확인 중 원문(tech). 바뀔 때만 다시 채운다
  const lines = (opts.detail || []).slice();
  if (kind === "off" && statusWords(p)) lines.push(t("받을 수 없는 까닭: {0}", statusWords(p)));
  const raw = (p.tech || p.tech_i18n) ? [tMsg(p, "tech")] : [];
  const sig = JSON.stringify([lines, raw]);
  if (lastDetail.get(key) !== sig) {
    lastDetail.set(key, sig);
    fillMore(`lib-more-${key}`, lines, raw);
  }
}
```


- [ ] **Step 5: `tabs/library.js`를 통째로 다시 쓰기**

`OpenMascotAI_Server/Ui/web/js/tabs/library.js`를 Read한 뒤 Write 도구로 아래 내용 전체로 바꾼다:

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/library.js
// 다운로드 탭(스펙 2026-10-13 control-panel-ui §4-3 — 예전 '라이브러리', 탭 id·DOM id는 그대로) — 하위 탭 셋 "필수 파일 · 대화 모델 ·
// 캐릭터 말투(LoRA)"(세그먼트 버튼, aria-pressed). 줄 그리기는 tabs/library/rows.js(쉬운 상태 칸·버튼 짝·받는 동안만 진행 막대·'▸ 자세히'),
// 이름·하는 일·원래 이름 표는 tabs/library/catalog.js와 홈과 같은 js/essentials.js. 이 파일은 자료와 요청만 맡는다:
//   · 진행 상황은 서버가 소유한다 — /api/state.downloads(부팅 스냅샷)와 ws download_progress를 줄에 그대로 넘긴다.
//   · 대화 엔진 두 줄의 '▸ 자세히'는 /api/state의 설치 빌드(llama_installed_builds)와 NVIDIA 판정(cuda_item) — 설치가 끝나면 /api/state를
//     다시 읽어 맞춘다(늦게 온 옛 응답은 버린다).
//   · 캐릭터 말투(LoRA) 줄은 /api/state.lora_items(서버 등록부)로 캐릭터별로 묶어 그린다 — 줄 이름은 짝이 되는 대화 모델 이름("Gemma4 31B용"),
//     저장 위치·파일 이름 규칙(서버 tooltip)은 그 줄의 '▸ 자세히'.
//   · [받기]/[다시 받기]/[다시 시도]는 POST /api/downloads/{key}/start, [취소]는 받은 양이 있으면 먼저 묻고(취소하면 받던 파일이 지워질 수
//     있다) POST …/cancel, [전부 받기]는 POST /api/downloads/essentials. 요청이 도는 동안 누른 버튼은 공용 js/busy.js로
//     바쁨(aria-disabled — 포커스 유지, 바쁜 동안의 누름은 무시한다).
// 모듈 계약: init(state)만 — 설정과 무관해 applyConfig/collectConfig는 두지 않는다.
// EN: Downloads tab — three sub-tabs (essential files, chat models, character styles). Rows are drawn by tabs/library/rows.js from
//     the server-owned progress (/api/state.downloads + ws download_progress); the chat-engine rows' Details also show installed
//     builds and the NVIDIA verdict. Busy buttons use the shared js/busy.js (aria-disabled, focus stays). main.js calls init(state) only.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { isBusy, setBusy } from "../busy.js";
import { on } from "../ws.js";
import { notify } from "../notice.js";
import { appendLog } from "./logs.js";
import { CLIENT_SCREENS } from "../client_screens.js";
import { ESSENTIAL_NAMES } from "../essentials.js";
import { t, tErr, tMsg } from "../i18n.js";
import { MODELS, ORIGINAL_NAMES, ROLES, modelName } from "./library/catalog.js";
import { paintRow, rowHtml, setRowText, sizeText } from "./library/rows.js";

// 필수 파일 7줄·대화 모델 5줄 — 서버 등록부(build_essential_registry·build_default_registry)와 같은 순서(tests/manager/test_registry.py가 대조)
const ESSENTIAL_KEYS = ["LlamaCpp", "LlamaCppCuda", "GptSoVits", "Ffmpeg", "Emotion", "Asr", "Speaker"];
const QAT_KEYS = ["Gemma4_e2b", "Gemma4_e4b", "Gemma4_12b", "Gemma4_26b_a4b", "Gemma4_31b"];

// 하위 탭 이름 — 버튼 id(lib-subtab-<name>)·화면 id(lib-view-<name>) 접미와 같다
const SUBTABS = ["essential", "qat", "lora"];

// /api/state.lora_items — {key, character, file, model, tooltip, …} 목록(서버 등록부 순서). 키는 rowHtml의 id 속성(innerHTML)에
// 들어가므로 영숫자·밑줄만 통과시킨다 — 그리기와 조회가 늘 같은 id를 보게.
const LORA_KEY_RE = /^[A-Za-z0-9_]+$/;

const rowState = new Map();     // 줄 키 → 마지막 download_progress 페이로드([취소] 확인의 받은 양·다시 그리기)
let state = {};                 // 마지막 /api/state(부팅·설치 뒤 다시 읽기) — 대화 엔진 줄의 빌드·NVIDIA 판정, 캐릭터 말투 목록
let stateSeq = 0;               // /api/state 다시 읽기 순번 — 늦게 온 옛 응답은 버린다

/** 기록·진단 탭 서버 기록 창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1). */
function log(message, css = "log-info") {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}

/** /api/state.lora_items 중 키가 안전한(영숫자·밑줄) 항목만. 없으면 빈 목록. */
function loraItems(s) {
  const items = (s && Array.isArray(s.lora_items)) ? s.lora_items : [];
  return items.filter((item) => item && typeof item.key === "string" && LORA_KEY_RE.test(item.key));
}

/** 캐릭터 말투 줄을 캐릭터별로 묶는다(서버 순서 유지) — [[캐릭터 이름, [항목…]], …]. 캐릭터 이름은 값이라 번역하지 않는다. */
function loraGroups(items) {
  const groups = new Map();
  for (const item of items) {
    const name = typeof item.character === "string" && item.character ? item.character : "";
    if (!groups.has(name)) groups.set(name, []);
    groups.get(name).push(item);
  }
  return Array.from(groups.entries());
}

/** 이 탭이 그리는 모든 줄 키(필수 + 대화 모델 + 캐릭터 말투). */
function allRowKeys() {
  return ESSENTIAL_KEYS.concat(QAT_KEYS, loraItems(state).map((item) => item.key));
}

// ── 화면 조립 ─────────────────────────────────────────────────────────────────
/** 탭 화면(하위 탭 버튼·세 화면·줄들)을 그리고 이름·첫 상태·버튼·ws를 배선한다. main.js가 부팅 때 한 번 부른다(state = /api/state). */
export function init(s) {
  state = s || {};
  const lora = loraItems(state);
  document.getElementById("tab-library").innerHTML = `
    <div class="row lib-subtabs">
      <div class="seg" id="lib-subtabs" role="group" aria-label="${t("받을 것 고르기")}">
        <button type="button" id="lib-subtab-essential" class="active" aria-pressed="true">${t("필수 파일")}</button>
        <button type="button" id="lib-subtab-qat" aria-pressed="false">${t("대화 모델", { ctx: "다운로드 하위 탭" })}</button>
        <button type="button" id="lib-subtab-lora" aria-pressed="false">${t("캐릭터 말투(LoRA)")}</button>
      </div>
    </div>
    <div id="lib-view-essential">
      <div class="card" id="lib-essential-card">
        <div class="row card-head"><h3>${t("필수 파일")}</h3><span class="spacer"></span>
          <button type="button" id="lib-download-all">${t("전부 받기")}</button></div>
        <div class="card-note">${t("서버가 쓰는 엔진과 모델입니다. 처음 한 번 [전부 받기]로 한꺼번에 받으면 됩니다 — 이미 받은 것은 확인만 하고 건너뜁니다.")}</div>
        <ul class="lib-list">${ESSENTIAL_KEYS.map(rowHtml).join("")}</ul>
      </div>
    </div>
    <div id="lib-view-qat" hidden>
      <div class="card" id="lib-model-card">
        <div class="row card-head"><h3>${t("대화 모델", { ctx: "다운로드 하위 탭" })}</h3></div>
        <ul class="lib-list">${QAT_KEYS.map(rowHtml).join("")}</ul>
      </div>
    </div>
    <div id="lib-view-lora" hidden>
      <div class="card" id="lib-lora-card">
        <div class="row card-head"><h3>${t("캐릭터 말투(LoRA)")}</h3></div>
        ${loraGroups(lora).map(([name, items]) => `
        <h4 class="lib-group" data-user-text></h4>
        <ul class="lib-list">${items.map((item) => rowHtml(item.key)).join("")}</ul>`).join("")}
      </div>
    </div>`;

  // 이름·하는 일은 textContent로만 넣는다(innerHTML에 서버 글을 넣지 않는다)
  for (const key of ESSENTIAL_KEYS) setRowText(key, t(ESSENTIAL_NAMES[key]), roleText(key));
  for (const m of MODELS) setRowText(m.key, m.name, t("필요한 그래픽카드 메모리: {0}", t(m.need)));
  const heads = document.querySelectorAll("#lib-lora-card .lib-group");
  loraGroups(lora).forEach(([name], i) => { if (heads[i]) heads[i].textContent = name; });
  for (const item of lora) setRowText(item.key, t("{0}용", modelName(item.model)));

  // 첫 상태 — /api/state.downloads 스냅샷(Core/manager/downloads.snapshot)
  const downloads = state.downloads || {};
  for (const key of allRowKeys()) {
    rowState.set(key, downloads[key] || {});
    repaint(key);
    wireRow(key);
  }
  document.getElementById("lib-download-all").addEventListener("click", onDownloadAll);
  for (const name of SUBTABS) {
    document.getElementById(`lib-subtab-${name}`).addEventListener("click", () => switchSubtab(name));
  }
  on("download_progress", onDownloadProgress);
}

/** 필수 파일 줄의 하는 일 한 줄(번역). */
function roleText(key) {
  return key === "Speaker" ? t(ROLES.Speaker, t(CLIENT_SCREENS.onlyMyVoice)) : t(ROLES[key]);
}

// ── 줄 그리기 ────────────────────────────────────────────────────────────────
/** 줄 하나를 마지막 페이로드와 줄 종류별 덧붙임(대화 엔진 빌드·원래 이름·저장 위치)으로 다시 그린다. */
function repaint(key) {
  paintRow(key, rowState.get(key), rowExtras(key));
}

/** 줄 종류별 paintRow 덧붙임 — '▸ 자세히' 글 줄과 받을 수 없을 때의 안내. */
function rowExtras(key) {
  if (key === "LlamaCpp" || key === "LlamaCppCuda") return engineExtras(key);
  const item = loraItems(state).find((x) => x.key === key);
  if (item) return { detail: item.tooltip ? [tMsg(item, "tooltip")] : [] };
  return { detail: ORIGINAL_NAMES[key] ? [t("원래 이름: {0}", ORIGINAL_NAMES[key])] : [] };
}

/** 대화 엔진 두 줄 — 원래 이름(NVIDIA 쪽은 받을 판 13.x 또는 설치된 판)·설치된 빌드, NVIDIA 쪽을 받을 수 없을 때의 안내. */
function engineExtras(key) {
  const builds = state.llama_installed_builds || {};
  const cuda = key === "LlamaCppCuda";
  const item = state.cuda_item || {};
  const version = cuda ? (builds.cuda_version || item.version || "") : "";
  const detail = [t("원래 이름: {0}", cuda && version ? `llama.cpp (CUDA ${version})` : ORIGINAL_NAMES[key])];
  const installed = cuda ? builds.cuda : (builds.vulkan || state.llama_installed_build);
  if (installed) detail.push(t("설치된 빌드: {0}", installed));
  return { detail, offHint: cuda ? t("NVIDIA 그래픽카드와 새 드라이버가 있어야 받을 수 있습니다") : "" };
}

/** GET /api/state를 다시 읽어 대화 엔진 줄을 맞춘다(설치가 끝난 뒤). 늦게 온 옛 응답은 버린다. 실패는 서버 기록에만. */
async function refreshState() {
  const seq = ++stateSeq;
  let fresh;
  try {
    fresh = await api.get("/api/state");
  } catch (err) {
    appendLog({ channel: "system", css: "log-error", message: t("다운로드 탭: 설치 상태를 다시 읽지 못했습니다 — {0}", tErr(err)) });
    return;
  }
  if (seq !== stateSeq || !fresh) return;
  state = { ...state, ...fresh, lora_items: state.lora_items };   // 줄 목록(캐릭터 말투)은 부팅 때 그린 그대로
  for (const key of ["LlamaCpp", "LlamaCppCuda"]) repaint(key);
}

// ── 버튼 ─────────────────────────────────────────────────────────────────────
/** 줄의 [받기]·[취소]에 POST /api/downloads/{key}/start·cancel을 배선한다. */
function wireRow(key) {
  const start = document.getElementById(`lib-start-${key}`);
  const cancel = document.getElementById(`lib-cancel-${key}`);
  if (!start || !cancel) return;
  start.addEventListener("click", async () => {
    if (isBusy(start) || start.disabled) return;
    setBusy(start, true);
    try {
      await api.post(`/api/downloads/${key}/start`);
      // 곧바로 download_progress(running)가 와서 [취소]로 바뀐다(포커스도 따라간다)
    } catch (err) {
      log(t("{0} 받기를 시작하지 못했습니다: {1}", rowTitle(key), tErr(err)), "log-error");
    } finally {
      setBusy(start, false);
    }
  });
  cancel.addEventListener("click", async () => {
    if (isBusy(cancel)) return;
    // 받은 양이 있으면 묻는다 — 취소하면 받던 파일이 지워져 처음부터 다시 받아야 할 수 있다(보고서 U12)
    const received = Number((rowState.get(key) || {}).received || 0);
    if (received > 0 && !window.confirm(t("{0} 받기를 취소할까요?", rowTitle(key)) + "\n"
                                        + t("지금까지 받은 {0}은(는) 지워질 수 있습니다.", sizeText(received)))) return;
    setBusy(cancel, true);
    try {
      await api.post(`/api/downloads/${key}/cancel`);
    } catch (err) {
      log(t("{0} 받기를 취소하지 못했습니다: {1}", rowTitle(key), tErr(err)), "log-error");
    } finally {
      setBusy(cancel, false);
    }
  });
}

/** 줄 이름(화면에 보이는 그대로 — 확인 창·알림용). */
function rowTitle(key) {
  return (document.getElementById(`lib-title-${key}`) || {}).textContent || key;
}

/** [전부 받기] — POST /api/downloads/essentials(서버가 빠진 필수 파일을 차례로 받는다). */
async function onDownloadAll() {
  const btn = document.getElementById("lib-download-all");
  if (isBusy(btn)) return;
  setBusy(btn, true);
  try {
    await api.post("/api/downloads/essentials");
  } catch (err) {
    log(t("필수 파일을 한꺼번에 받지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    setBusy(btn, false);
  }
}

// ── 하위 탭 ──────────────────────────────────────────────────────────────────
/** 하위 탭(essential·qat·lora) 화면과 버튼 표시(aria-pressed)를 바꾼다. */
function switchSubtab(which) {
  for (const name of SUBTABS) {
    const active = name === which;
    document.getElementById(`lib-view-${name}`).hidden = !active;
    const btn = document.getElementById(`lib-subtab-${name}`);
    btn.classList.toggle("active", active);
    btn.setAttribute("aria-pressed", String(active));
  }
}

// ── ws "download_progress" ──────────────────────────────────────────────────
/** ws "download_progress" — 줄 상태 반영, 대화 엔진 설치가 끝났으면 /api/state를 다시 읽어 빌드를 맞춘다. */
function onDownloadProgress(payload) {
  if (!payload || !payload.key || !rowState.has(payload.key)) return;   // 이 탭이 그리지 않는 줄(예: 정확한 음성 인식 모델)
  const before = rowState.get(payload.key) || {};
  rowState.set(payload.key, payload);
  repaint(payload.key);
  // 대화 엔진 줄이 받기를 마쳤다 — 설치된 빌드는 파일을 다시 훑어야 알 수 있어 /api/state를 다시 읽는다
  if ((payload.key === "LlamaCpp" || payload.key === "LlamaCppCuda") && before.running && !payload.running) refreshState();
}
```


`OpenMascotAI_Server/Ui/web/js/busy.js`(Edit 도구) — 머리 주석의 부르는 곳에 다운로드 탭을 더한다:

busy.js — 머리 주석:

바꾸기 전:
```js
// 부르는 곳: tabs/ttsfilter/preview.js([미리 듣기]), tabs/asr.js([정확한 모델 받기]), tabs/llm/api_view.js([연결 확인]).
```
바꾼 뒤:
```js
// 부르는 곳: tabs/ttsfilter/preview.js([미리 듣기]), tabs/asr.js([정확한 모델 받기]), tabs/llm/api_view.js([연결 확인]),
// tabs/library.js(다운로드 줄 [받기]·[취소]·[전부 받기]).
```


- [ ] **Step 6: 모양(CSS)**

`OpenMascotAI_Server/Ui/web/css/style.css`(Edit 도구) — 옛 줄 모양 두 곳(실패 행 테두리·설치됨 배지 — 쓰는 곳이 없어졌다)을 지우고 끝에 새 규칙을 덧붙인다. 바쁜 버튼 모양은 공용 `.is-busy`(`js/busy.js`와 함께 들어온 규칙)라 여기 두지 않는다:

style.css — CSS 「── '기록·진단' 서버 상태 카드 — 상태 표시등(이름 ■ 낱말, 보고서 U4 — tab」 근처:

바꾸기 전:
```css

/* ── 탭: 다운로드 — 실패 행(tabs/library.js, 보고서 U12) ───────────────── */
.card.lib-row-error { border-color: var(--err); }

/* ── 세그먼트 토글·저사양 묶음·API 사용량 카드(tabs/llm/provider_mode.js·tabs/logs/usage.js) ── */
```
바꾼 뒤:
```css

/* ── 세그먼트 토글·저사양 묶음·API 사용량 카드(tabs/llm/provider_mode.js·tabs/logs/usage.js) ── */
```

style.css — CSS 「── 카드 아래 쉬운 설명 한 줄(보고서 U9) — 대화 모델 탭의 예전 '고급 설정' 접」 근처:

바꾸기 전:
```css
.card-note { margin-top: 8px; font-size: 12px; color: var(--muted); }

/* ── 탭: 다운로드 — 설치됨 배지·용량(tabs/library.js, 보고서 U5) ───────────────── */
.lib-badge {
  padding: 1px 8px;
  border-radius: 10px;
  font-size: 11px;
  font-weight: 600;
  border: 1px solid var(--border);
}
.lib-badge:empty { display: none; }
.lib-badge.installed { color: var(--ok); border-color: var(--ok); }
.lib-badge.pending { color: var(--muted); }
.lib-size:empty { display: none; }
```
바꾼 뒤:
```css
.card-note { margin-top: 8px; font-size: 12px; color: var(--muted); }
```

style.css 끝에 덧붙인다:

```css

/* ── 탭별 기본 화면 5b — 다운로드 탭(tabs/library.js·library/rows.js, 스펙 2026-10-13 control-panel-ui §4-3) ─────────────── */
/* 하위 탭 셋(세그먼트 버튼) — 왼쪽에 둔다(.seg 기본은 margin-left: auto — 대화 모델 탭 맨 위 카드에서는 오른쪽 정렬) */
.lib-subtabs { margin-bottom: 12px; }
.lib-subtabs .seg { margin-left: 0; }
/* 줄 목록 — 카드 안에서 줄마다 가는 선으로 나눈다. 상태 칸 색: 설치됨 초록·새 버전 노랑·실패 빨강(글자로도 말한다) */
.lib-list { list-style: none; margin: 0; padding: 0; }
.card-note + .lib-list { margin-top: 8px; }
.lib-row { padding: 10px 0; border-top: 1px solid var(--border); }
.lib-list > .lib-row:first-child { border-top: 0; padding-top: 2px; }
.lib-title { font-weight: 600; }
.lib-state { color: var(--muted); font-size: 12px; }
.lib-row[data-state="installed"] .lib-state { color: var(--ok); }
.lib-row[data-state="update"] .lib-state { color: var(--warn); font-weight: 600; }
.lib-row[data-state="failed"] .lib-state { color: var(--err); font-weight: 600; }
.lib-row[data-state="running"] .lib-state { color: var(--text); }
.lib-desc { margin-top: 2px; font-size: 12px; }
.lib-desc:empty, .lib-status:empty { display: none; }
.lib-bar { display: block; margin-top: 6px; }
.lib-status { margin-top: 4px; font-size: 12px; }
.lib-row[data-state="off"] .lib-status { color: var(--muted); }
.lib-row details.more { margin-top: 4px; }
.lib-group { margin: 14px 0 2px; }
```


- [ ] **Step 7: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5b_task2.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "24GB 안팎",
    "ctx": "",
    "en": "around 24GB"
  },
  {
    "ko": "24GB 이상",
    "ctx": "",
    "en": "24GB or more"
  },
  {
    "ko": "8GB 안팎",
    "ctx": "",
    "en": "around 8GB"
  },
  {
    "ko": "NVIDIA 그래픽카드에서 대화를 더 빠르게 합니다 — 받지 않아도 됩니다",
    "ctx": "",
    "en": "Makes chatting faster on NVIDIA graphics cards - optional"
  },
  {
    "ko": "NVIDIA 그래픽카드와 새 드라이버가 있어야 받을 수 있습니다",
    "ctx": "",
    "en": "Needs an NVIDIA graphics card with a recent driver"
  },
  {
    "ko": "다운로드 탭: 설치 상태를 다시 읽지 못했습니다 — {0}",
    "ctx": "",
    "en": "Downloads tab: couldn't re-read the install state - {0}"
  },
  {
    "ko": "{0} 받기를 시작하지 못했습니다: {1}",
    "ctx": "",
    "en": "Couldn't start downloading {0}: {1}"
  },
  {
    "ko": "{0} 받기를 취소하지 못했습니다: {1}",
    "ctx": "",
    "en": "Couldn't cancel downloading {0}: {1}"
  },
  {
    "ko": "{0} 받기를 취소할까요?",
    "ctx": "",
    "en": "Cancel downloading {0}?"
  },
  {
    "ko": "{0}분 남음",
    "ctx": "",
    "en": "{0} min left"
  },
  {
    "ko": "{0}시간 {1}분 남음",
    "ctx": "",
    "en": "{0} h {1} min left"
  },
  {
    "ko": "{0}시간 남음",
    "ctx": "",
    "en": "{0} h left"
  },
  {
    "ko": "{0}용",
    "ctx": "",
    "en": "For {0}"
  },
  {
    "ko": "{0}초 남음",
    "ctx": "",
    "en": "{0} s left"
  },
  {
    "ko": "가장 새 버전을 받아 바꿉니다 — 서버를 다시 시작하면 새 버전을 씁니다",
    "ctx": "",
    "en": "Downloads the newest version - the server uses it after a restart"
  },
  {
    "ko": "대화 모델",
    "ctx": "다운로드 하위 탭",
    "en": "Chat models"
  },
  {
    "ko": "마이크로 한 말을 글자로 바꿉니다",
    "ctx": "",
    "en": "Turns what you say into the microphone into text"
  },
  {
    "ko": "목소리 파일을 변환하고 말 속도를 맞춥니다",
    "ctx": "",
    "en": "Converts voice audio and adjusts the speaking speed"
  },
  {
    "ko": "받기",
    "ctx": "",
    "en": "Download"
  },
  {
    "ko": "받는 중",
    "ctx": "",
    "en": "Downloading"
  },
  {
    "ko": "받는 중 {0}%",
    "ctx": "",
    "en": "Downloading {0}%"
  },
  {
    "ko": "받을 것 고르기",
    "ctx": "",
    "en": "Choose what to download"
  },
  {
    "ko": "받을 수 없는 까닭: {0}",
    "ctx": "",
    "en": "Why it can't be downloaded: {0}"
  },
  {
    "ko": "받을 수 없음",
    "ctx": "",
    "en": "Not available"
  },
  {
    "ko": "받지 않음",
    "ctx": "",
    "en": "Not downloaded"
  },
  {
    "ko": "받지 않음 · 약 {0}",
    "ctx": "",
    "en": "Not downloaded · about {0}"
  },
  {
    "ko": "새 버전 있음",
    "ctx": "",
    "en": "Update available"
  },
  {
    "ko": "서버가 쓰는 엔진과 모델입니다. 처음 한 번 [전부 받기]로 한꺼번에 받으면 됩니다 — 이미 받은 것은 확인만 하고 건너뜁니다.",
    "ctx": "",
    "en": "Engines and models the server uses. Press [Download all] once to get them all - anything already downloaded is only checked and skipped."
  },
  {
    "ko": "설치된 빌드: {0}",
    "ctx": "",
    "en": "Installed build: {0}"
  },
  {
    "ko": "설치됨 · {0}",
    "ctx": "",
    "en": "Installed · {0}"
  },
  {
    "ko": "업데이트",
    "ctx": "다운로드 버튼",
    "en": "Update"
  },
  {
    "ko": "원래 이름: {0}",
    "ctx": "",
    "en": "Original name: {0}"
  },
  {
    "ko": "이 컴퓨터에서는 받지 않습니다",
    "ctx": "",
    "en": "Not downloaded on this computer"
  },
  {
    "ko": "이미 받은 파일은 확인만 하고 건너뛰며, 빠지거나 깨진 파일만 다시 받습니다",
    "ctx": "",
    "en": "Files already downloaded are only checked and skipped; only missing or broken files are downloaded again"
  },
  {
    "ko": "전부 받기",
    "ctx": "",
    "en": "Download all"
  },
  {
    "ko": "캐릭터 앱의 '{0}'에서 내 목소리를 알아봅니다",
    "ctx": "",
    "en": "Recognizes your voice for '{0}' in the character app"
  },
  {
    "ko": "캐릭터가 대화할 때 쓰는 엔진입니다 — 어느 그래픽카드에서나 돌아가고, 받을 때마다 가장 새 버전을 받습니다",
    "ctx": "",
    "en": "The engine the character chats with - runs on any graphics card and always downloads the newest version"
  },
  {
    "ko": "캐릭터가 한 말의 감정을 읽어 표정과 목소리 느낌을 고릅니다",
    "ctx": "",
    "en": "Reads the feeling in what the character says to pick its expression and tone of voice"
  },
  {
    "ko": "캐릭터의 목소리를 만듭니다",
    "ctx": "",
    "en": "Creates the character's voice"
  },
  {
    "ko": "필수 파일을 한꺼번에 받지 못했습니다: {0}",
    "ctx": "",
    "en": "Couldn't download the required files: {0}"
  },
  {
    "ko": "필요한 그래픽카드 메모리: {0}",
    "ctx": "",
    "en": "Graphics memory needed: {0}"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 옛 줄 문구(진행률·속도·남은시간·옛 제목·"LLM 탭의 LoRA 드롭다운" 안내 등)를 지운다(`web: +41 −20`).

- [ ] **Step 8: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_registry.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `160 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): Node ESM 문법 검사 — `tabs/library.js`·`tabs/library/rows.js`·`tabs/library/catalog.js`.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/library.js OpenMascotAI_Server/Ui/web/js/busy.js OpenMascotAI_Server/Ui/web/js/tabs/library/catalog.js OpenMascotAI_Server/Ui/web/js/tabs/library/rows.js OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py OpenMascotAI_Server/tests/manager/test_registry.py
git commit -m "feat(web): 다운로드 탭 기본 화면 — 하위 탭 '필수 파일 · 대화 모델 · 캐릭터 말투(LoRA)', 줄마다 쉬운 이름·하는 일·쉬운 상태(받지 않음·받는 중·설치됨·실패·준비 중), 받는 동안만 진행 막대·[취소](포커스 넘기기), 원래 이름·빌드·실패 원문은 '▸ 자세히'

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 3: 다운로드 탭 — 대화 엔진 '새 버전 있음 [업데이트]', 대화 모델 하위 탭 맨 위 이 컴퓨터의 그래픽카드 메모리, 받을 것이 아직 없을 때의 길 안내

Task 2의 줄 그리기는 `opts.update`(설치돼 있는데 새 버전이 있다 → 상태 칸 "새 버전 있음", 버튼 [업데이트], 풍선 "가장 새 버전을 받아 바꿉니다 — 서버를 다시 시작하면 새 버전을 씁니다")를 이미 안다. 이 Task가 재료를 잇는다:

- 대화 엔진 두 줄: `/api/state.llama_update`(Task 1)의 `vulkan`·`cuda`를 `update`로, '▸ 자세히'에 "가장 새 빌드: b10950". 관리 패널이 기동 점검보다 먼저 떴으면(`checked` false) 다운로드 탭을 열 때 `/api/state`를 다시 읽는다(20초에 한 번까지, 늦게 온 옛 응답은 버린다 — 점검을 끈 확인용 관리 서버에서는 계속 false라 그 간격으로만 읽는다). [업데이트]로 새로 받으면 Task 2의 '받기를 마치면 다시 읽기'가 판정을 끈다.
- 대화 모델 하위 탭 맨 위: "이 컴퓨터의 그래픽카드 메모리: RTX 3090 24GB · RTX 3090 24GB · 합계 48GB"(카드 이름은 드라이버 값 — `data-user-text`, 내장 그래픽은 "(내장)", 내장이 아닌 카드가 둘 이상이면 합계, 목록을 못 읽으면 홈과 같은 "그래픽카드 정보를 읽지 못했습니다 — 그래픽 드라이버를 확인하세요", 없으면 "그래픽카드를 찾지 못했습니다 — 대화 모델 탭에서 외부 서비스를 쓸 수 있습니다"). 재료는 `/api/state.gpu`와 ws `gpu`(1초마다 — 구성 서명 `gpu_util.listSignature`가 같으면 다시 그리지 않는다). 그 아래 안내 한 줄 "그래픽카드 메모리에 맞는 크기를 받으세요. 필요한 메모리는 대략적인 값입니다 — 받은 뒤 대화 모델 탭의 예상이 더 정확합니다". 자동 추천은 2단계(스펙 §4-3).
- 받을 수 있는 대화 모델이 하나도 없으면(모두 리포가 비어 '준비 중' — 지금 그렇다) "아직 받을 수 있는 대화 모델이 없습니다 — 직접 구한 모델을 넣거나 외부 서비스를 쓸 수 있습니다" + [방법 보기 ↗](설명서 '대화 모델' 페이지 — 홈 '처음 설정' ②와 같은 링크·같은 문구). 캐릭터 말투도 "아직 받을 수 있는 캐릭터 말투(LoRA)가 없습니다 — 고르지 않으면 원래 말투로 대화합니다". 받을 곳이 생기면(ws `download_progress`의 `available`) 저절로 숨는다.
- 캐릭터 말투 카드 안내 "캐릭터의 말투를 입히는 파일입니다. 받은 대화 모델과 같은 크기의 것을 받으세요 — 받은 뒤 대화 모델 탭의 '캐릭터 말투(LoRA)'에서 고릅니다"(예전 "LLM 탭의 LoRA 드롭다운" 안내 — 1단계 후속 목록 `library.js:119`).

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/library.js` (머리 주석·import, 상수, `init`, `engineExtras`, 새 `paintHints`·`gbText`·`renderPcMemory`, `refreshState`, `onDownloadProgress`)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (끝에 덧붙이기)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구):

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_downloads_tab_engine_update_pc_memory_and_hints():
    """다운로드 탭(스펙 2026-10-13 control-panel-ui §4-3) — 대화 엔진 줄의 '새 버전 있음 [업데이트]'는 서버 /api/state.llama_update(기동 점검이
    찾은 최신 빌드와 설치 빌드를 비교 — 로그 경고 줄 대신이고 로그 줄은 고급에 그대로)를 따르고, 점검이 아직이면(checked false) 이 탭을 열 때
    다시 읽는다(20초에 한 번까지, 늦게 온 옛 응답은 버린다). 대화 모델 하위 탭 맨 위에 이 컴퓨터의 그래픽카드 메모리(카드 이름은 data-user-text,
    목록 구성이 같으면 다시 그리지 않는다), 받을 수 있는 모델·말투가 아직 없으면 길 안내(막다른 글 금지). 캐릭터 말투 안내는 "받은 대화 모델과
    같은 크기의 것을 받으세요"(예전 "LLM 탭의 LoRA 드롭다운" 안내를 바꿨다)."""
    lib = _read("tabs/library.js")
    eng = _fn_body(lib, "function engineExtras(")
    assert "state.llama_update" in eng and "update: Boolean(cuda ? upd.cuda : upd.vulkan)" in eng
    assert 't("가장 새 빌드: {0}", upd.latest)' in eng
    shown = lib[lib.index('window.addEventListener("oma:tab-shown"'):]
    shown = shown[:shown.index("});")]
    for needle in ('e.detail.tab === "library"', "!checked", "STATE_RETRY_MS", "refreshState()"):
        assert needle in shown, f"탭을 열 때 다시 읽기: {needle} 누락"
    ref = _fn_body(lib, "async function refreshState(")
    assert "seq !== stateSeq" in ref and "stateReadAt = Date.now()" in ref
    pc = _fn_body(lib, "function renderPcMemory(")
    for needle in ("listSignature(list)", "if (sig === pcSig) return;", "name.dataset.userText", 't("합계 {0}"',
                   't("그래픽카드 정보를 읽지 못했습니다 — 그래픽 드라이버를 확인하세요")', 't("(내장)")'):
        assert needle in pc, f"renderPcMemory: {needle} 누락"
    assert 'on("gpu", renderPcMemory)' in lib and "renderPcMemory(state.gpu)" in lib
    for needle in ('id="lib-model-none" hidden', 'id="lib-lora-none" hidden', 'pageUrl("llm", language())', 't("방법 보기 ↗")',
                   't("캐릭터의 말투를 입히는 파일입니다. 받은 대화 모델과 같은 크기의 것을 받으세요'):
        assert needle in lib, f"library.js: {needle} 누락"
    hints = _fn_body(lib, "function paintHints(")
    assert ".available === false" in hints and "none(QAT_KEYS)" in hints
    assert "if (before.available !== payload.available) paintHints();" in _fn_body(lib, "function onDownloadProgress(")
    assert "LoRA 드롭다운" not in lib and "LLM 탭" not in lib
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -k "downloads_tab_engine_update" -q -p no:cacheprovider`
Expected: FAIL — `1 failed, 139 deselected`(`engineExtras`가 `llama_update`를 보지 않는다)

- [ ] **Step 3: `tabs/library.js`**

`OpenMascotAI_Server/Ui/web/js/tabs/library.js`(Edit 도구, 위에서 아래 순서):

library.js — 머리 주석:

바꾸기 전:
```js
//   · 대화 엔진 두 줄의 '▸ 자세히'는 /api/state의 설치 빌드(llama_installed_builds)와 NVIDIA 판정(cuda_item) — 설치가 끝나면 /api/state를
//     다시 읽어 맞춘다(늦게 온 옛 응답은 버린다).
//   · 캐릭터 말투(LoRA) 줄은 /api/state.lora_items(서버 등록부)로 캐릭터별로 묶어 그린다 — 줄 이름은 짝이 되는 대화 모델 이름("Gemma4 31B용"),
//     저장 위치·파일 이름 규칙(서버 tooltip)은 그 줄의 '▸ 자세히'.
//   · [받기]/[다시 받기]/[다시 시도]는 POST /api/downloads/{key}/start, [취소]는 받은 양이 있으면 먼저 묻고(취소하면 받던 파일이 지워질 수
```
바꾼 뒤:
```js
//   · 대화 엔진 두 줄은 /api/state의 설치 빌드(llama_installed_builds)·새 버전(llama_update — 관리 서버 기동 점검이 찾은 최신 빌드와
//     비교한 '새 버전 있음 [업데이트]', 로그 경고 줄은 고급 '기록·진단'에 그대로)·NVIDIA 판정(cuda_item)을 함께 본다. 설치가 끝나면 /api/state를
//     다시 읽어 맞추고, 기동 점검이 아직이면(checked false) 이 탭을 열 때 다시 읽는다(20초에 한 번까지 — 늦게 온 옛 응답은 버린다).
//   · 대화 모델 하위 탭 맨 위에 이 컴퓨터의 그래픽카드 메모리(/api/state.gpu·ws gpu — 목록 구성이 같으면 다시 그리지 않는다). 받을 수 있는
//     대화 모델·캐릭터 말투가 아직 없으면 그 하위 탭에 길 안내(직접 구한 모델 넣기·외부 서비스 — 설명서 링크).
//   · 캐릭터 말투(LoRA) 줄은 /api/state.lora_items(서버 등록부)로 캐릭터별로 묶어 그린다 — 줄 이름은 짝이 되는 대화 모델 이름("Gemma4 31B용"),
//     저장 위치·파일 이름 규칙(서버 tooltip)은 그 줄의 '▸ 자세히'.
//   · [받기]/[다시 받기]/[업데이트]/[다시 시도]는 POST /api/downloads/{key}/start, [취소]는 받은 양이 있으면 먼저 묻고(취소하면 받던 파일이 지워질 수
```

library.js — 머리 주석:

바꾸기 전:
```js
//     the server-owned progress (/api/state.downloads + ws download_progress); the chat-engine rows' Details also show installed
//     builds and the NVIDIA verdict. Busy buttons use the shared js/busy.js (aria-disabled, focus stays). main.js calls init(state) only.
```
바꾼 뒤:
```js
//     the server-owned progress (/api/state.downloads + ws download_progress); the chat-engine rows also show "update available"
//     from the startup check's latest build. The chat-model sub-tab shows this PC's graphics memory and a way forward when nothing
//     can be downloaded yet. Busy buttons use the shared js/busy.js (aria-disabled, focus stays). main.js calls init(state) only.
```

library.js — import 줄:

바꾸기 전:
```js
import { ESSENTIAL_NAMES } from "../essentials.js";
import { t, tErr, tMsg } from "../i18n.js";
```
바꾼 뒤:
```js
import { pageUrl } from "../docs.js";
import { ESSENTIAL_NAMES } from "../essentials.js";
import { listSignature } from "../gpu_util.js";
import { language, t, tErr, tMsg } from "../i18n.js";
```

library.js — `LORA_KEY_RE`:

바꾸기 전:
```js

const rowState = new Map();     // 줄 키 → 마지막 download_progress 페이로드([취소] 확인의 받은 양·다시 그리기)
let state = {};                 // 마지막 /api/state(부팅·설치 뒤 다시 읽기) — 대화 엔진 줄의 빌드·NVIDIA 판정, 캐릭터 말투 목록
let stateSeq = 0;               // /api/state 다시 읽기 순번 — 늦게 온 옛 응답은 버린다
```
바꾼 뒤:
```js
const STATE_RETRY_MS = 20_000;  // 기동 점검(대화 엔진 새 버전)이 아직일 때 이 탭을 열며 /api/state를 다시 읽는 최소 간격

const rowState = new Map();     // 줄 키 → 마지막 download_progress 페이로드([취소] 확인의 받은 양·다시 그리기)
let state = {};                 // 마지막 /api/state(부팅·다시 읽기) — 대화 엔진 줄의 빌드·새 버전·NVIDIA 판정, 캐릭터 말투 목록
let stateSeq = 0;               // /api/state 다시 읽기 순번 — 늦게 온 옛 응답은 버린다
let stateReadAt = 0;            // /api/state를 마지막으로 읽은 때(ms — 부팅 포함)
let pcSig = null;               // 그래픽카드 메모리 줄에 지금 그려진 목록의 서명 — 같으면 다시 그리지 않는다
```

library.js — `init`:

바꾸기 전:
```js
        <div class="row card-head"><h3>${t("대화 모델", { ctx: "다운로드 하위 탭" })}</h3></div>
```
바꾼 뒤:
```js
        <div class="row card-head"><h3>${t("대화 모델", { ctx: "다운로드 하위 탭" })}</h3></div>
        <div class="lib-pc"><span class="muted">${t("이 컴퓨터의 그래픽카드 메모리:")}</span> <span id="lib-pc-mem"></span></div>
        <div class="card-note">${t("그래픽카드 메모리에 맞는 크기를 받으세요. 필요한 메모리는 대략적인 값입니다 — 받은 뒤 대화 모델 탭의 예상이 더 정확합니다.")}</div>
        <div class="row lib-hint" id="lib-model-none" hidden>
          <span class="muted">${t("아직 받을 수 있는 대화 모델이 없습니다 — 직접 구한 모델을 넣거나 외부 서비스를 쓸 수 있습니다")}</span>
          <a class="docs-inline" id="lib-model-doc" target="_blank" rel="noopener">${t("방법 보기 ↗")}</a></div>
```

library.js — `init`:

바꾸기 전:
```js
        <div class="row card-head"><h3>${t("캐릭터 말투(LoRA)")}</h3></div>
```
바꾼 뒤:
```js
        <div class="row card-head"><h3>${t("캐릭터 말투(LoRA)")}</h3></div>
        <div class="card-note">${t("캐릭터의 말투를 입히는 파일입니다. 받은 대화 모델과 같은 크기의 것을 받으세요 — 받은 뒤 대화 모델 탭의 '캐릭터 말투(LoRA)'에서 고릅니다.")}</div>
        <div class="row lib-hint" id="lib-lora-none" hidden>
          <span class="muted">${t("아직 받을 수 있는 캐릭터 말투(LoRA)가 없습니다 — 고르지 않으면 원래 말투로 대화합니다")}</span></div>
```

library.js — `init`:

바꾸기 전:
```js

  // 첫 상태 — /api/state.downloads 스냅샷(Core/manager/downloads.snapshot)
```
바꾼 뒤:
```js
  document.getElementById("lib-model-doc").href = pageUrl("llm", language());   // 설명서 '대화 모델' — 모델 폴더에 직접 넣는 법·외부 서비스

  // 첫 상태 — /api/state.downloads 스냅샷(Core/manager/downloads.snapshot)
  stateReadAt = Date.now();
```

library.js — `init`:

바꾸기 전:
```js
  }
  document.getElementById("lib-download-all").addEventListener("click", onDownloadAll);
```
바꾼 뒤:
```js
  }
  paintHints();
  renderPcMemory(state.gpu);
  document.getElementById("lib-download-all").addEventListener("click", onDownloadAll);
```

library.js — `init`:

바꾸기 전:
```js
  on("download_progress", onDownloadProgress);
```
바꾼 뒤:
```js
  on("download_progress", onDownloadProgress);
  on("gpu", renderPcMemory);          // 1초마다 — 목록 구성이 바뀐 틱에만 다시 그린다
  // 기동 점검(대화 엔진 새 버전)이 아직이었으면 이 탭을 열 때 다시 읽는다 — 패널이 점검보다 먼저 떴을 수 있다
  window.addEventListener("oma:tab-shown", (e) => {
    const checked = Boolean(state.llama_update && state.llama_update.checked);
    if (e.detail && e.detail.tab === "library" && !checked && Date.now() - stateReadAt > STATE_RETRY_MS) refreshState();
  });
```

library.js — `engineExtras`:

바꾸기 전:
```js
/** 대화 엔진 두 줄 — 원래 이름(NVIDIA 쪽은 받을 판 13.x 또는 설치된 판)·설치된 빌드, NVIDIA 쪽을 받을 수 없을 때의 안내. */
function engineExtras(key) {
  const builds = state.llama_installed_builds || {};
```
바꾼 뒤:
```js
/** 대화 엔진 두 줄 — '새 버전 있음'(서버 llama_update — 설치 빌드가 기동 점검의 최신 빌드보다 낮다), 원래 이름(NVIDIA 쪽은 받을 판 13.x 또는
 *  설치된 판)·설치된 빌드·가장 새 빌드, NVIDIA 쪽을 받을 수 없을 때의 안내. */
function engineExtras(key) {
  const builds = state.llama_installed_builds || {};
  const upd = state.llama_update || {};
```

library.js — `refreshState`:

바꾸기 전:
```js
  return { detail, offHint: cuda ? t("NVIDIA 그래픽카드와 새 드라이버가 있어야 받을 수 있습니다") : "" };
}

/** GET /api/state를 다시 읽어 대화 엔진 줄을 맞춘다(설치가 끝난 뒤). 늦게 온 옛 응답은 버린다. 실패는 서버 기록에만. */
async function refreshState() {
  const seq = ++stateSeq;
```
바꾼 뒤:
```js
  if (installed && upd.latest) detail.push(t("가장 새 빌드: {0}", upd.latest));
  return { update: Boolean(cuda ? upd.cuda : upd.vulkan), detail,
           offHint: cuda ? t("NVIDIA 그래픽카드와 새 드라이버가 있어야 받을 수 있습니다") : "" };
}

/** 받을 수 있는 대화 모델·캐릭터 말투가 하나도 없으면(모두 올라오기 전) 그 하위 탭에 길 안내를 보인다. */
function paintHints() {
  const none = (keys) => keys.length > 0 && keys.every((k) => (rowState.get(k) || {}).available === false);
  document.getElementById("lib-model-none").hidden = !none(QAT_KEYS);
  document.getElementById("lib-lora-none").hidden = !none(loraItems(state).map((item) => item.key));
}

/** 메가바이트 → "24GB"(정수에 가까우면 정수, 아니면 소수 한 자리). */
function gbText(mb) {
  const gb = (Number(mb) || 0) / 1024;
  return `${Math.abs(gb - Math.round(gb)) < 0.05 ? Math.round(gb) : gb.toFixed(1)}GB`;
}

/** 대화 모델 하위 탭 맨 위 "이 컴퓨터의 그래픽카드 메모리:" 줄 — 카드마다 이름(드라이버 값 — data-user-text·textContent)과 용량, 내장 그래픽은
 *  "(내장)", 내장이 아닌 카드가 둘 이상이면 합계. 목록이 비면 까닭과 할 일. ws gpu는 1초마다 오므로 구성이 같으면 다시 그리지 않는다. */
function renderPcMemory(payload) {
  const box = document.getElementById("lib-pc-mem");
  if (!box) return;
  const list = (payload && Array.isArray(payload.list)) ? payload.list : [];
  const error = Boolean(payload && payload.error);
  const sig = listSignature(list) + (list.length ? "" : (error ? "|error" : "|none"));
  if (sig === pcSig) return;
  pcSig = sig;
  box.replaceChildren();
  if (!list.length) {
    box.textContent = error ? t("그래픽카드 정보를 읽지 못했습니다 — 그래픽 드라이버를 확인하세요")
      : t("그래픽카드를 찾지 못했습니다 — 대화 모델 탭에서 외부 서비스를 쓸 수 있습니다");
    return;
  }
  list.forEach((g, i) => {
    if (i) box.append(" · ");
    const name = document.createElement("span");
    name.dataset.userText = "";          // 그래픽카드 이름은 드라이버 값 — 기본 화면 글 검사에서 뺀다(스펙 §9-1)
    name.textContent = String(g.gpu_name || "");
    box.append(name, ` ${gbText(g.gpu_total)}` + (g.integrated ? ` ${t("(내장)")}` : ""));
  });
  const dedicated = list.filter((g) => !g.integrated);
  if (dedicated.length > 1) {
    box.append(" · " + t("합계 {0}", gbText(dedicated.reduce((sum, g) => sum + (Number(g.gpu_total) || 0), 0))));
  }
}

/** GET /api/state를 다시 읽어 대화 엔진 줄(설치 빌드·새 버전)을 맞춘다 — 설치가 끝난 뒤, 기동 점검이 아직이던 채 이 탭을 열 때.
 *  늦게 온 옛 응답은 버린다. 실패는 서버 기록에만(다음에 탭을 열 때 다시 읽는다). */
async function refreshState() {
  const seq = ++stateSeq;
  stateReadAt = Date.now();
```

library.js — `onDownloadProgress`:

바꾸기 전:
```js
  repaint(payload.key);
```
바꾼 뒤:
```js
  repaint(payload.key);
  if (before.available !== payload.available) paintHints();
```


- [ ] **Step 4: 모양(CSS)**

`OpenMascotAI_Server/Ui/web/css/style.css` 끝에 덧붙인다(Edit 도구):

style.css 끝에 덧붙인다:

```css
/* 대화 모델 하위 탭 맨 위 그래픽카드 메모리 줄·받을 것이 아직 없을 때의 길 안내(tabs/library.js) */
.lib-pc { margin-bottom: 2px; }
.lib-hint { margin-top: 8px; }
```


- [ ] **Step 5: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5b_task3.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "가장 새 빌드: {0}",
    "ctx": "",
    "en": "Newest build: {0}"
  },
  {
    "ko": "그래픽카드 메모리에 맞는 크기를 받으세요. 필요한 메모리는 대략적인 값입니다 — 받은 뒤 대화 모델 탭의 예상이 더 정확합니다.",
    "ctx": "",
    "en": "Pick a size that fits your graphics memory. The memory needed is a rough figure - the estimate on the Chat model tab is more accurate once downloaded."
  },
  {
    "ko": "그래픽카드를 찾지 못했습니다 — 대화 모델 탭에서 외부 서비스를 쓸 수 있습니다",
    "ctx": "",
    "en": "No graphics card found - you can use an external service on the Chat model tab"
  },
  {
    "ko": "아직 받을 수 있는 대화 모델이 없습니다 — 직접 구한 모델을 넣거나 외부 서비스를 쓸 수 있습니다",
    "ctx": "",
    "en": "No chat model can be downloaded yet - you can add a model you got yourself or use an external service"
  },
  {
    "ko": "아직 받을 수 있는 캐릭터 말투(LoRA)가 없습니다 — 고르지 않으면 원래 말투로 대화합니다",
    "ctx": "",
    "en": "No character style (LoRA) can be downloaded yet - without one, the character talks in its original style"
  },
  {
    "ko": "이 컴퓨터의 그래픽카드 메모리:",
    "ctx": "",
    "en": "Graphics memory on this computer:"
  },
  {
    "ko": "캐릭터의 말투를 입히는 파일입니다. 받은 대화 모델과 같은 크기의 것을 받으세요 — 받은 뒤 대화 모델 탭의 '캐릭터 말투(LoRA)'에서 고릅니다.",
    "ctx": "",
    "en": "Files that give the character its way of talking. Download the one made for the same size as your chat model, then pick it under 'Character style (LoRA)' on the Chat model tab."
  },
  {
    "ko": "합계 {0}",
    "ctx": "",
    "en": "total {0}"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 6: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_registry.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `161 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): Node ESM 문법 검사 — `tabs/library.js`.

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/library.js OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 다운로드 탭 — 대화 엔진 '새 버전 있음 [업데이트]'(기동 점검 최신 빌드, 점검 전이면 탭을 열 때 다시 읽기), 대화 모델 하위 탭 맨 위 이 컴퓨터의 그래픽카드 메모리, 받을 것이 아직 없을 때의 길 안내, 캐릭터 말투 '같은 크기' 안내

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 4: 기기 연결 탭 '다른 기기에서 접속' — 캐릭터 앱에 넣을 주소(어댑터 이름·보통 이것·VPN 안내·[복사]), 접속 코드(꺼져 있으면 경고), 받을 주소 칸은 고급 '받을 주소' 카드

지금 카드에는 "클라이언트"·"접속 토큰"·"메인 서버 주소"·"0.0.0.0은 …"이 기본 화면에 있고(기본 보기 금지어 한국어 11·영어 8건), 다른 기기의 캐릭터 앱에 무엇을 넣어야 하는지(이 컴퓨터의 주소)는 보이지 않는다. 스펙 §4-4·§8대로 바꾼다:

- 접속 허용 줄 + 안내 "켜고 [설정 적용]을 누르면 서버가 다시 시작되고, 같은 네트워크의 다른 기기(다른 PC·안경)도 캐릭터 앱으로 접속할 수 있습니다…". 이 줄에 설정 키 표시(`settingAttrs("MAIN_SERVER_HOST", "AUDIO_SERVER_HOST")` — 토글이 두 주소를 바꿔 쓴다, 두 키 모두 단계 '기본').
- "캐릭터 앱에 넣을 주소" — `GET /api/config`의 `LAN_ADDRESSES`(3b단계가 실은 이 PC의 사설 IPv4 — `{address, interface, primary}`, 기본 경로 주소가 맨 앞 primary)를 줄마다 주소(고정폭)·어댑터 이름(Wi-Fi·이더넷·VPN 이름 — 둘 다 `data-user-text`)·[복사]로. 둘 이상이면 primary에 '보통 이것'과 "VPN을 쓰고 있다면 VPN이 아닌 Wi-Fi나 이더넷 쪽 주소를 넣으세요" 한 줄(3b 후속 — 이름으로 VPN을 가려내지는 않는다). 저장된 받을 주소가 특정 주소(0.0.0.0·이 컴퓨터만이 아닌 LAN 주소 — 고급 '받을 주소' 카드에서 정한 값)면 서버가 그 주소로만 받으므로 그 주소만 '받을 주소로 정해 둠'으로. 주소를 못 찾으면 "이 컴퓨터의 네트워크 주소를 찾지 못했습니다 — 네트워크(Wi-Fi·랜선) 연결을 확인하세요". 아래에 넣을 곳 "캐릭터 앱 설정 창 '서버' 탭의 '서버 IP' 칸에 넣으세요 (포트 3545)"(화면 이름은 `client_screens.js` — 영어는 캐릭터 앱 번역 표와 같은 Server·Server IP), 저장된 설정이 아직 이 컴퓨터만 받으면 "지금은 이 컴퓨터만 접속할 수 있습니다 — 위에서 접속을 허용하고 [설정 적용]을 누르세요". [복사]는 공용 `clipboard.js`(대체 경로가 포커스를 옮기면 누른 버튼으로 되돌린다 — 이 Task에서 고친다), 복사하는 동안 공용 `js/busy.js`로 바쁨, 결과는 사이드바 알림. 주소 목록은 서명이 같으면 다시 만들지 않는다. 주소·어댑터 이름은 진단 정보 복사·묶음에 싣지 않는다(3b 후속 — 테스트로 고정).
- 접속 코드(용어 사전 — 예전 '접속 토큰', 서버 키·DOM id는 그대로): 꺼짐이면 상태 "꺼짐"·[만들기], 접속 허용(폼)이 켜져 있으면 경고 "같은 네트워크의 누구나 접속할 수 있습니다 — 접속 코드를 만들어 두세요"(스펙 §4-4·§5-3 — 토글을 켜는 순간 보인다). 켜짐이면 "켜짐 (••••Ab12)"·[새로 만들기]·[끄기], 만든 직후 보이기 창 [복사]·[닫기]("이 코드는 지금만 볼 수 있습니다 — 복사해서 다른 기기의 캐릭터 앱 설정 창 '서버' 탭에 넣으세요…"). [만들기]·[새로 만들기]·[끄기]·[복사]는 요청 중 공용 `js/busy.js`로 바쁨(포커스 유지, 바쁜 동안의 누름은 무시), [끄기]가 포커스를 든 채 숨으면 [만들기]로, 보이기 창을 [닫기]·Esc로 닫으면 [새로 만들기]로 포커스. 확인 창(`confirm`)·결과 알림 문구도 '코드'로.
- 고급 '받을 주소' 카드(`data-level="advanced"` — 새 `hostsCardHtml`): 메인 서버·음성 파일 서버가 받을 주소 칸(id·검사 그대로 — 칸 묶음마다 `settingAttrs(f.key)`)과 "0.0.0.0은 이 컴퓨터의 모든 네트워크에서 받는다는 뜻이고, 127.0.0.1은 이 컴퓨터만 받는다는 뜻입니다. '다른 기기에서 접속 허용'이 두 칸을 함께 바꿉니다". 두 키는 기본 단계라(토글이 바꿔 쓰는 값 — `levels.js` 주석) 숨긴 값 알림에 세지 않는다 — 직접 정한 주소는 위 넣을 주소가 그 주소만 보여 준다(이 계획의 결정).
- 방화벽 여는 방법 ↗(설명서 `firewall` 페이지)는 그대로.

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/devices/remote.js` (머리 주석·import, 상태 변수, `cardHtml`, 새 `hostsCardHtml`, `init`, `onToggle`, 새 넣을 주소 구역(`fixedHost`·`renderAddresses`·`copyAddress`), `applyConfig`, `onSaved`, 공용 `js/busy.js` import(지역 바쁨 함수 없이), `renderToken`, `createToken`, `closeReveal`, `copyToken`, `turnTokenOff`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/devices.js` (머리 주석, `init` — 고급 카드 자리)
- Modify: `OpenMascotAI_Server/Ui/web/js/busy.js` (머리 주석 — 부르는 곳)
- Modify: `OpenMascotAI_Server/Ui/web/js/client_screens.js` (머리 주석, `serverIp`, `wordScreens`의 `serverTab`)
- Modify: `OpenMascotAI_Server/Ui/web/js/clipboard.js` (대체 경로 뒤 포커스 되돌리기)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (끝에 덧붙이기)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py`(Edit 도구, 위에서 아래 순서) — 5a의 캐릭터 앱 화면 이름 집합에 둘을 더하고(영어가 캐릭터 앱 번역 표와 같은지 그 테스트가 함께 본다), 파일 끝에 새 계약 테스트를 덧붙인다:

test_web_ui_static.py — `test_listen_card_basic_and_advanced_details`:

바꾸기 전:
```python
    assert screens == {("기타", ""), ("시작 시 자동 실행", ""), ("내 목소리만 듣기", ""), ("마이크", "캐릭터 앱 화면"), ("음성", "캐릭터 앱 화면")}
```
바꾼 뒤:
```python
    assert screens == {("기타", ""), ("시작 시 자동 실행", ""), ("내 목소리만 듣기", ""), ("마이크", "캐릭터 앱 화면"), ("음성", "캐릭터 앱 화면"),
                       ("서버 IP", ""), ("서버", "캐릭터 앱 화면")}       # 서버 IP·서버 탭 — 기기 연결 탭(5b)
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_devices_remote_card_addresses_and_access_code():
    """기기 연결 탭 '다른 기기에서 접속' 카드(스펙 2026-10-13 control-panel-ui §4-4·§8) — 접속 허용(설정 적용·다시 시작 안내) · "캐릭터 앱에 넣을
    주소"(GET /api/config LAN_ADDRESSES — 주소마다 어댑터 이름(data-user-text)과 [복사], 둘 이상이면 primary에 '보통 이것'과 VPN 안내, 받을 주소를
    특정 주소로 정해 두었으면 그 주소만, 저장된 설정이 이 컴퓨터만이면 할 일 한 줄, 주소를 못 찾으면 할 일) · 접속 코드(예전 '접속 토큰' — 꺼져
    있는데 접속 허용(폼)이 켜져 있으면 "같은 네트워크의 누구나 접속할 수 있습니다" 경고, 요청 중인 버튼은 aria-disabled, 누른 버튼이 숨으면 짝으로
    포커스) · 방화벽 여는 방법 ↗. 두 바인드 주소 칸은 고급 '받을 주소' 카드(0.0.0.0 안내). 캐릭터 앱 화면 이름은 client_screens.js."""
    remote = _read("tabs/devices/remote.js")
    card = _fn_body(remote, "export function cardHtml(")
    card = card[:card.index("\n/**")]                                         # 다음 함수(hostsCardHtml)의 머리 주석은 뺀다
    for needle in ('settingAttrs("MAIN_SERVER_HOST", "AUDIO_SERVER_HOST")', 't("캐릭터 앱에 넣을 주소")', 'id="dev-addresses"',
                   'id="dev-vpn-hint" class="card-note" hidden', 'id="dev-address-off" class="card-note card-warn" hidden',
                   't("접속 코드")', 'id="dev-code-warn" class="card-note card-warn" hidden',
                   't("같은 네트워크의 누구나 접속할 수 있습니다 — 접속 코드를 만들어 두세요")', "t(CLIENT_SCREENS.serverIp)",
                   "screens.serverTab", 'docUrl("firewall", language())'):
        assert needle in card, f"remote.js cardHtml: {needle} 누락"
    for old in ("토큰", "클라이언트", "0.0.0.0", "메인 서버", 'id="mon-main-host"'):
        assert old not in card, f"기본 카드에 {old!r} — 고급 '받을 주소' 카드나 쉬운 말로"
    hosts = _fn_body(remote, "export function hostsCardHtml(")
    assert 'id="dev-hosts-card" data-level="advanced"' in hosts and "settingAttrs(f.key)" in hosts and 't("받을 주소")' in hosts
    assert "0.0.0.0" in hosts, "고급 카드는 0.0.0.0 안내를 그대로"
    addr = _fn_body(remote, "function renderAddresses(")
    for needle in ("if (sig !== addressSig)", "addr.dataset.userText", "iface.dataset.userText", 't("보통 이것")',
                   't("받을 주소로 정해 둠")', "a.primary && list.length > 1", '"dev-vpn-hint").hidden = list.length < 2',
                   "savedAllow !== false", 't("이 컴퓨터의 네트워크 주소를 찾지 못했습니다'):
        assert needle in addr, f"renderAddresses: {needle} 누락"
    copy = _fn_body(remote, "async function copyAddress(")
    assert "copyText(address)" in copy and "button.focus()" in copy and "if (isBusy(button)) return;" in copy
    assert 'import { isBusy, setBusy } from "../../busy.js";' in remote and "function setBusy(" not in remote, "바쁨은 공용 js/busy.js"
    tok = _fn_body(remote, "function renderToken(")
    assert 'warn.hidden = tokenSet || !document.getElementById("mon-allow-remote").checked' in tok
    assert "if (hadOff && off.hidden) create.focus();" in tok
    assert "renderToken();" in _fn_body(remote, "function onToggle(")
    for fn in ("async function createToken(", "async function turnTokenOff("):
        body = _fn_body(remote, fn)
        assert "if (isBusy(button)) return;" in body and "setBusy(button, true)" in body and ".disabled = " not in body, fn
    assert 'document.getElementById("mon-token-create").focus()' in _fn_body(remote, "function closeReveal(")
    for text in _t_literals(remote):
        assert "토큰" not in text, f"접속 코드(용어 사전) — {text[:50]}"
    apply = _fn_body(remote, "export function applyConfig(")
    assert "data.LAN_ADDRESSES" in apply and "renderAddresses();" in apply and "savedAllow = data.ALLOW_REMOTE" in apply
    dev = _read("tabs/devices.js")
    assert dev.index("remote.cardHtml()") < dev.index("remote.hostsCardHtml()") < dev.index('id="dev-clients-card"')
    clip = _fn_body(_read("clipboard.js"), "export async function copyText(")
    assert "const before = document.activeElement;" in clip and "before.focus(" in clip, "대체 경로 뒤 포커스를 누른 버튼으로"
    assert "LAN_ADDRESSES" not in _read("tabs/monitoring/diag_copy.js"), "주소·어댑터 이름은 진단 정보 복사에 싣지 않는다"
    css = _read_css("style.css")
    assert ".dev-usual" in css and "#mon-token-create[aria-disabled" not in css, "바쁜 모양은 공용 .is-busy(버튼마다 규칙을 두지 않는다)"
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -k "listen_card_basic_and_advanced or devices_remote_card" -q -p no:cacheprovider`
Expected: FAIL — `2 failed, 139 deselected`(`client_screens.js`에 '서버 IP'·'서버' 탭이 없다, 카드가 옛 화면이다)

- [ ] **Step 3: 캐릭터 앱 화면 이름 둘**

`OpenMascotAI_Server/Ui/web/js/client_screens.js`(Edit 도구):

client_screens.js — 머리 주석:

바꾸기 전:
```js
// 부르는 곳: tabs/monitoring/panel_prefs.js(홈 '켜는 방법' 카드)·tabs/asr.js(목소리·듣기 탭 '듣기' 카드).
```
바꾼 뒤:
```js
// 부르는 곳: tabs/monitoring/panel_prefs.js(홈 '켜는 방법' 카드)·tabs/asr.js(목소리·듣기 탭 '듣기' 카드)·tabs/devices/remote.js(기기 연결 탭
// '캐릭터 앱에 넣을 주소'·접속 코드 — 설정 창 '서버' 탭의 '서버 IP' 칸).
```

client_screens.js — `CLIENT_SCREENS`:

바꾸기 전:
```js
};

/** 한 낱말인 캐릭터 앱 화면 이름 둘의 번역 — {trayMic, voiceTab}. t = i18n.js의 t(부르는 쪽이 넘긴다). 영어는 캐릭터 앱 번역 표와 같은 말이다. */
```
바꾼 뒤:
```js
  serverIp: "서버 IP", // loc-key — 캐릭터 앱 설정 창 '서버' 탭의 서버 주소 칸(영어 Server IP)
};

/** 한 낱말인 캐릭터 앱 화면 이름의 번역 — {trayMic, voiceTab, serverTab}. t = i18n.js의 t(부르는 쪽이 넘긴다). 영어는 캐릭터 앱 번역 표와 같은 말이다. */
```

client_screens.js — `wordScreens`:

바꾸기 전:
```js
    voiceTab: t("음성", { ctx: "캐릭터 앱 화면" }), // 캐릭터 앱 설정 창의 '음성' 탭(영어 Voice)
```
바꾼 뒤:
```js
    voiceTab: t("음성", { ctx: "캐릭터 앱 화면" }), // 캐릭터 앱 설정 창의 '음성' 탭(영어 Voice)
    serverTab: t("서버", { ctx: "캐릭터 앱 화면" }), // 캐릭터 앱 설정 창의 '서버' 탭(영어 Server)
```


- [ ] **Step 4: 복사 대체 경로 뒤 포커스 되돌리기**

`OpenMascotAI_Server/Ui/web/js/clipboard.js`(Edit 도구) — 숨긴 글 상자를 고르느라 옮겨 간 포커스를 지운 상자와 함께 잃지 않게:

clipboard.js — 머리 주석:

바꾸기 전:
```js
// 부르는 곳: tabs/monitoring/diag_copy.js([진단 정보 복사]), tabs/logs.js(로그창 [복사] — 2단계). 탭 모듈을 import하지 않는다.
```
바꾼 뒤:
```js
// 대체 경로는 textarea를 고르느라 포커스를 옮기므로 끝나면 누른 버튼(그 전 포커스)으로 되돌린다(키보드 사용자가 body로 떨어지지 않게).
// 부르는 곳: tabs/monitoring/diag_copy.js([진단 정보 복사]), tabs/logs.js(로그창 [복사] — 2단계), tabs/devices/remote.js(넣을 주소 [복사]).
// 탭 모듈을 import하지 않는다.
```

clipboard.js — `copyText`:

바꾸기 전:
```js
  } catch (_) { /* 아래 대체 경로 */ }
```
바꾼 뒤:
```js
  } catch (_) { /* 아래 대체 경로 */ }
  const before = document.activeElement;
```

clipboard.js — `copyText`:

바꾸기 전:
```js
  ta.remove();
```
바꾼 뒤:
```js
  ta.remove();
  if (before && before !== document.body && typeof before.focus === "function") before.focus({ preventScroll: true });
```


- [ ] **Step 5: '다른 기기에서 접속' 카드와 고급 '받을 주소' 카드**

`OpenMascotAI_Server/Ui/web/js/tabs/devices/remote.js`(Edit 도구, 위에서 아래 순서 — 루프백 판정·주소 검사·코드 만들기(`makeToken`)는 그대로):

remote.js — 머리 주석:

바꾸기 전:
```js
// '기기 연결' 탭 "다른 기기에서 접속" 카드(보안 S2 2단계, 결정 G4 — 관리 패널 2단계에서 모니터링 탭에서 옮김) — 설명서
// server/monitoring.md "다른 기기에서 접속" 절의 화면.
```
바꾼 뒤:
```js
// '기기 연결' 탭 "다른 기기에서 접속" 카드(보안 S2 2단계, 결정 G4 — 관리 패널 2단계에서 모니터링 탭에서 옮김, 기본 화면은 스펙 2026-10-13
// control-panel-ui §4-4·§8) — 설명서 server/monitoring.md "다른 기기에서 접속" 절의 화면.
```

remote.js — 머리 주석:

바꾸기 전:
```js
//     직접 넣은 LAN 주소는 그대로 저장된다. 바꾼 주소가 IP·컴퓨터 이름 모양이 아니면 적용을 막는다(서버가 뜨지 못한다).
```
바꾼 뒤:
```js
//     직접 넣은 LAN 주소는 그대로 저장된다. 바꾼 주소가 IP·컴퓨터 이름 모양이 아니면 적용을 막는다(서버가 뜨지 못한다).
//     두 주소 칸은 '고급 설정 보기'를 켜야 보이는 '받을 주소' 카드(hostsCardHtml)에 있다 — 설정 키 단계는 기본(levels.js — 기본 화면의 토글이
//     바꿔 쓰는 값)이라 숨긴 값 알림에는 세지 않고, 직접 정한 주소는 아래 '캐릭터 앱에 넣을 주소'가 그 주소만 보여 준다.
//   · "캐릭터 앱에 넣을 주소" — GET /api/config의 LAN_ADDRESSES(이 PC의 사설 IPv4 — [{address, interface, primary}], 서버가 기본 경로 주소를
//     맨 앞에 primary로)를 주소마다 어댑터 이름(Wi-Fi·이더넷·VPN 이름 — data-user-text)과 [복사]로 보인다. 둘 이상이면 primary에 '보통 이것'과
//     VPN 안내 한 줄. 받을 주소를 특정 주소로 정해 두었으면(고급) 그 주소만. 저장된 설정이 아직 이 컴퓨터만 받으면 그 사실과 할 일 한 줄.
//     주소·어댑터 이름은 진단 정보 복사·진단 묶음에 싣지 않는다(이 화면에서만).
```

remote.js — 머리 주석·import:

바꾸기 전:
```js
//   · 접속 토큰은 [설정 적용]을 거치지 않는다(재시작 없음 — 메인 서버가 요청마다 읽는다). [만들기]는 브라우저 crypto로 32자
//     (영문·숫자·. _ ~ -)를 만들어 PUT /api/access-token하고, 원문은 그 자리에서만 보여 준다([복사]). 닫으면 화면에서 지우고
//     끝 4자 힌트만 남는다(저장된 토큰을 다시 볼 API는 없다). [끄기]는 확인 뒤 DELETE. 이미 연결된 다른 기기는 다시 접속할
//     때까지 그대로다. 토큰 원문은 설정 저장 본문(collect)·로그·알림·콘솔에 싣지 않는다.
// 부르는 곳: tabs/devices.js(cardHtml·init, 모듈 계약 collectConfig/applyConfig/validateConfig/onSaved를 이리로 넘긴다).
// DOM id는 mon-* 그대로 — 다른 코드·CSS·테스트가 쓴다(2단계에서 탭만 옮김).
// EN: "Connecting from other devices" card — the Allow toggle and both bind addresses are settings saved by Apply (the form
//     always sends addresses that match the toggle; address fields are disabled while it is off), while the access token
//     is created in the browser (crypto, 32 chars), PUT right away, shown once with a copy button and then reduced to its
//     last-four hint; turning it off asks first. The token never goes into the settings body, logs, notices or the console log.
//     A "How to open the firewall" link on the right of the card title opens the manual page (docs.docUrl) in a new window.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import * as dirty from "../../dirty.js";
```
바꾼 뒤:
```js
//   · 접속 코드(예전 이름 '접속 토큰' — 서버 키·DOM id는 그대로)는 [설정 적용]을 거치지 않는다(재시작 없음 — 메인 서버가 요청마다 읽는다).
//     [만들기]는 브라우저 crypto로 32자(영문·숫자·. _ ~ -)를 만들어 PUT /api/access-token하고, 원문은 그 자리에서만 보여 준다([복사]).
//     닫으면 화면에서 지우고 끝 4자 힌트만 남는다(저장된 코드를 다시 볼 API는 없다). [끄기]는 확인 뒤 DELETE. 꺼져 있는데 접속 허용이
//     켜져 있으면(폼 기준) "같은 네트워크의 누구나 접속할 수 있습니다" 경고. 이미 연결된 다른 기기는 다시 접속할 때까지 그대로다.
//     코드 원문은 설정 저장 본문(collect)·로그·알림·콘솔에 싣지 않는다. 요청 중인 버튼은 공용 js/busy.js로 바쁨(aria-disabled — 포커스 유지), 누른 버튼이 숨으면
//     짝 버튼으로 포커스를 옮긴다(키보드 사용자가 body로 떨어지지 않게).
// 부르는 곳: tabs/devices.js(cardHtml·hostsCardHtml·init, 모듈 계약 collectConfig/applyConfig/validateConfig/onSaved를 이리로 넘긴다).
// DOM id는 mon-* 그대로 — 다른 코드·CSS·테스트가 쓴다(2단계에서 탭만 옮김). 새 칸만 dev-*.
// EN: "Connecting from other devices" card — the Allow toggle (Apply-saved; the two bind addresses live in the advanced "Listening
//     addresses" card and always follow the toggle), the addresses to enter in the character app (LAN_ADDRESSES with adapter names,
//     a copy button each, "usually this one" and a VPN hint), and the access code: created in the browser (crypto, 32 chars), PUT
//     right away, shown once with a copy button and then reduced to its last-four hint; off + remote allowed shows a warning; turning
//     it off asks first. The code never goes into the settings body, logs, notices or the console log. A "How to open the firewall"
//     link on the right of the card title opens the manual page (docs.docUrl) in a new window.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { isBusy, setBusy } from "../../busy.js";
import * as dirty from "../../dirty.js";
import { copyText } from "../../clipboard.js";
import { CLIENT_SCREENS, wordScreens } from "../../client_screens.js";
import { settingAttrs } from "../../levels.js";
```

remote.js — import 줄:

바꾸기 전:
```js
// 접속 토큰 문자 집합 — 서버 config_service._ACCESS_TOKEN_RE([A-Za-z0-9._~-])와 같다(URL 쿼리·Bearer 머리글에 그대로 실린다)
```
바꾼 뒤:
```js
// 접속 코드 문자 집합 — 서버 config_service._ACCESS_TOKEN_RE([A-Za-z0-9._~-])와 같다(URL 쿼리·Bearer 머리글에 그대로 실린다)
```

remote.js — `HOSTS`:

바꾸기 전:
```js
let report = () => {};             // 결과 한 줄(System 로그 + 사이드바 알림) — init이 받는다
```
바꾼 뒤:
```js
let report = () => {};             // 결과 한 줄(서버 기록 + 사이드바 알림) — init이 받는다
```

remote.js — `tokenHint`:

바꾸기 전:
```js
let tokenHint = "";                // 끝 4자 힌트(••••abcd)
```
바꾼 뒤:
```js
let tokenHint = "";                // 끝 4자 힌트(••••abcd)
let lanAddresses = [];             // GET /api/config의 LAN_ADDRESSES — [{address, interface, primary}]
let savedAllow = null;             // 저장된 ALLOW_REMOTE(불러오기·저장 뒤) — 주소 줄의 "지금은 이 컴퓨터만" 안내
let mainPort = "";                 // 저장된 MAIN_SERVER_PORT — 캐릭터 앱에 넣을 포트
let addressSig = "";               // 지금 그려진 주소 목록의 서명 — 같으면 다시 만들지 않는다(글자 선택·포커스 유지)
```

remote.js — `cardHtml`:

바꾸기 전:
```js
/** 카드 HTML — 고정 문구뿐(주소·토큰 상태는 applyConfig·renderToken이 값으로 넣는다). */
export function cardHtml() {
  const hostField = (h) => `<div class="field"><label for="${h.id}">${t(h.label)}</label>` +
    `<input type="text" id="${h.id}" style="width:150px" spellcheck="false" autocomplete="off" aria-describedby="mon-host-reason">` +
    `<span id="${h.id}-port" class="field-unit"></span></div>`;
```
바꾼 뒤:
```js
/** 카드 HTML — 고정 문구뿐(주소 목록·코드 상태는 applyConfig·renderAddresses·renderToken이 값으로 넣는다). 두 주소 칸은 hostsCardHtml. */
export function cardHtml() {
  const screens = wordScreens(t);
```

remote.js — `hostsCardHtml`:

바꾸기 전:
```js
      <div class="row">
        <label><input type="checkbox" id="mon-allow-remote"> ${t("다른 기기에서 접속 허용")}</label>
        <span class="muted grow">${t("켜고 [설정 적용]을 누르면 서버가 다시 켜지면서 같은 네트워크의 다른 기기도 접속할 수 있습니다. 끄면 이 컴퓨터의 클라이언트만 받습니다.")}</span>
      </div>
      <div class="row">${HOSTS.map(hostField).join("")}<span id="mon-host-reason" class="num-reason"></span></div>
      <div class="card-note">${t("0.0.0.0은 이 컴퓨터의 모든 네트워크에서 받는다는 뜻입니다. 다른 기기의 클라이언트 서버 탭에는 이 컴퓨터의 IP 주소와 포트를 넣으세요.")}</div>
      <div class="row card-sub">
        <h4>${t("접속 토큰")}</h4>
        <span id="mon-token-state" class="muted"></span><span class="spacer"></span>
        <button id="mon-token-create">${t("만들기")}</button>
        <button id="mon-token-off" class="danger" hidden>${t("끄기")}</button>
      </div>
      <div id="mon-token-reveal" class="token-reveal" hidden>
        <div class="row">
          <input type="text" id="mon-token-value" class="grow" readonly spellcheck="false" autocomplete="off"
                 aria-label="${t("새 접속 토큰")}" aria-describedby="mon-token-reveal-note">
          <button id="mon-token-copy" class="accent">${t("복사")}</button>
          <button id="mon-token-close">${t("닫기")}</button>
        </div>
        <div id="mon-token-reveal-note" class="muted">${t("이 토큰은 지금만 볼 수 있습니다 — 복사해서 다른 기기에서 쓰는 클라이언트의 서버 탭 접속 토큰 칸에 넣으세요. 닫으면 끝 네 글자만 남습니다.")}</div>
      </div>
      <div class="card-note">${t("토큰을 켜면 다른 기기는 토큰을 아는 경우에만 들어올 수 있습니다. 이 컴퓨터의 클라이언트는 토큰 없이 그대로 접속합니다. 켜고 끄는 데 재시작은 필요 없고, 이미 연결된 다른 기기는 다시 접속할 때부터 토큰을 확인합니다.")}</div>
    </div>`;
}

/** 토글·주소 칸·토큰 버튼을 배선한다. opts.report(message, css) — 결과 한 줄(System 로그 + 사이드바 알림). */
```
바꾼 뒤:
```js
      <div class="row" ${settingAttrs("MAIN_SERVER_HOST", "AUDIO_SERVER_HOST")}>
        <label><input type="checkbox" id="mon-allow-remote"> ${t("다른 기기에서 접속 허용")}</label>
      </div>
      <div class="card-note">${t("켜고 [설정 적용]을 누르면 서버가 다시 시작되고, 같은 네트워크의 다른 기기(다른 PC·안경)도 캐릭터 앱으로 접속할 수 있습니다. 끄면 이 컴퓨터의 캐릭터 앱만 접속합니다.")}</div>
      <div class="card-sub" id="dev-address-box">
        <h4>${t("캐릭터 앱에 넣을 주소")}</h4>
        <div id="dev-addresses" class="dev-addresses"></div>
        <div id="dev-address-note" class="card-note">${t("캐릭터 앱 설정 창 '{0}' 탭의 '{1}' 칸에 넣으세요", screens.serverTab, t(CLIENT_SCREENS.serverIp))}<span id="dev-address-port"></span></div>
        <div id="dev-vpn-hint" class="card-note" hidden>${t("VPN을 쓰고 있다면 VPN이 아닌 Wi-Fi나 이더넷 쪽 주소를 넣으세요")}</div>
        <div id="dev-address-off" class="card-note card-warn" hidden>${t("지금은 이 컴퓨터만 접속할 수 있습니다 — 위에서 접속을 허용하고 [설정 적용]을 누르세요")}</div>
      </div>
      <div class="row card-sub">
        <h4>${t("접속 코드")}</h4>
        <span id="mon-token-state" class="muted"></span><span class="spacer"></span>
        <button type="button" id="mon-token-create">${t("만들기")}</button>
        <button type="button" id="mon-token-off" class="danger" hidden>${t("끄기")}</button>
      </div>
      <div id="dev-code-warn" class="card-note card-warn" hidden>${t("같은 네트워크의 누구나 접속할 수 있습니다 — 접속 코드를 만들어 두세요")}</div>
      <div id="mon-token-reveal" class="token-reveal" hidden>
        <div class="row">
          <input type="text" id="mon-token-value" class="grow" readonly spellcheck="false" autocomplete="off"
                 aria-label="${t("새 접속 코드")}" aria-describedby="mon-token-reveal-note">
          <button type="button" id="mon-token-copy" class="accent">${t("복사")}</button>
          <button type="button" id="mon-token-close">${t("닫기")}</button>
        </div>
        <div id="mon-token-reveal-note" class="muted">${t("이 코드는 지금만 볼 수 있습니다 — 복사해서 다른 기기의 캐릭터 앱 설정 창 '{0}' 탭에 넣으세요. 닫으면 끝 네 글자만 남습니다.", screens.serverTab)}</div>
      </div>
      <div class="card-note">${t("접속 코드를 켜면 다른 기기는 코드를 알아야 접속할 수 있습니다. 이 컴퓨터의 캐릭터 앱은 코드 없이 접속합니다. 켜고 끄는 데 다시 시작은 필요 없고, 이미 연결된 기기는 다시 접속할 때부터 코드를 확인합니다.")}</div>
    </div>`;
}

/** '받을 주소' 카드 HTML(고급 — '고급 설정 보기'를 켜야 보인다) — 메인 서버·음성 파일 서버가 받을 주소 칸과 0.0.0.0 안내. 고정 문구뿐. */
export function hostsCardHtml() {
  // 칸 묶음마다 설정 키 표시(levels.js settingAttrs — 칸 정의 f.key). 두 키 모두 기본 단계(토글이 바꿔 쓰는 값)라 카드에만 data-level을 단다
  const hostField = (f) => `<div class="field" ${settingAttrs(f.key)}><label for="${f.id}">${t(f.label)}</label>` +
    `<input type="text" id="${f.id}" style="width:150px" spellcheck="false" autocomplete="off" aria-describedby="mon-host-reason">` +
    `<span id="${f.id}-port" class="field-unit"></span></div>`;
  return `
    <div class="card" id="dev-hosts-card" data-level="advanced">
      <h3>${t("받을 주소")}</h3>
      <div class="row">${HOSTS.map(hostField).join("")}<span id="mon-host-reason" class="num-reason"></span></div>
      <div class="card-note">${t("0.0.0.0은 이 컴퓨터의 모든 네트워크에서 받는다는 뜻이고, 127.0.0.1은 이 컴퓨터만 받는다는 뜻입니다. '다른 기기에서 접속 허용'이 두 칸을 함께 바꿉니다.")}</div>
    </div>`;
}

/** 토글·주소 칸·코드 버튼을 배선한다. opts.report(message, css) — 결과 한 줄(서버 기록 + 사이드바 알림). */
```

remote.js — `init`:

바꾸기 전:
```js
  document.getElementById("mon-token-close").addEventListener("click", closeReveal);
  document.getElementById("mon-token-reveal").addEventListener("keydown", (e) => {
    if (e.key === "Escape") { e.preventDefault(); closeReveal(); }
  });
  renderToken();
}

/** 토글을 사용자가 바꿨다 — 주소 칸을 토글에 맞춰 채우고(서버 규칙과 같게) 미적용 판정을 다시 본다. */
```
바꾼 뒤:
```js
  document.getElementById("mon-token-close").addEventListener("click", () => closeReveal(true));
  document.getElementById("mon-token-reveal").addEventListener("keydown", (e) => {
    if (e.key === "Escape") { e.preventDefault(); closeReveal(true); }
  });
  renderToken();
  renderAddresses();
}

/** 토글을 사용자가 바꿨다 — 주소 칸을 토글에 맞춰 채우고(서버 규칙과 같게) 미적용 판정·코드 경고를 다시 본다. */
```

remote.js — `onToggle`:

바꾸기 전:
```js
  renderHostReason();
  dirty.recheck();
```
바꾼 뒤:
```js
  renderHostReason();
  renderToken();
  dirty.recheck();
```

remote.js — `fixedHost`:

바꾸기 전:
```js
// ── 모듈 계약(tabs/devices.js가 그대로 넘긴다) ─────────────────────────────────────
/** 설정 로드 값 → 토글·주소·포트·토큰 상태(있는 키만). 토글은 서버가 계산한 ALLOW_REMOTE를 따른다. */
```
바꾼 뒤:
```js
// ── 캐릭터 앱에 넣을 주소 ────────────────────────────────────────────────────────
/** 받을 주소(저장값)가 특정 주소인가 — 0.0.0.0·::(모든 네트워크)·이 컴퓨터만·빈 값이 아니면 그 주소로만 받는다. */
function fixedHost() {
  const v = String(savedHosts.MAIN_SERVER_HOST ?? "").trim();
  return v && v !== ANY_HOST && v !== "::" && v !== "[::]" && !isLoopback(v) ? v : "";
}

/**
 * 주소 목록을 그린다 — 주소마다 주소·어댑터 이름(사용자 데이터 — textContent)·(둘 이상이면 첫 줄에)'보통 이것'·[복사]. 받을 주소를 특정
 * 주소로 정해 두었으면 그 주소만('받을 주소로 정해 둠'). 서명이 같으면 다시 만들지 않는다. 주소가 없으면 할 일 한 줄. 아래 안내 줄
 * (포트·VPN·이 컴퓨터만)은 매번 맞춘다.
 */
function renderAddresses() {
  const box = document.getElementById("dev-addresses");
  if (!box) return;
  const fixed = fixedHost();
  const list = fixed
    ? [{ address: fixed, interface: (lanAddresses.find((a) => a.address === fixed) || {}).interface || "", primary: true }]
    : lanAddresses;
  const sig = JSON.stringify([fixed, list]);
  if (sig !== addressSig) {
    addressSig = sig;
    box.replaceChildren();
    if (!list.length) {
      const empty = document.createElement("div");
      empty.className = "muted";
      empty.textContent = t("이 컴퓨터의 네트워크 주소를 찾지 못했습니다 — 네트워크(Wi-Fi·랜선) 연결을 확인하세요");
      box.append(empty);
    }
    for (const a of list) {
      const row = document.createElement("div");
      row.className = "row dev-address";
      const addr = document.createElement("code");
      addr.dataset.userText = "";          // 이 PC의 주소·어댑터 이름 — 기본 화면 글 검사에서 뺀다(스펙 §9-1)
      addr.textContent = a.address;
      const iface = document.createElement("span");
      iface.className = "muted";
      iface.dataset.userText = "";
      iface.textContent = a.interface || "";
      row.append(addr, iface);
      if (fixed || (a.primary && list.length > 1)) {
        const usual = document.createElement("span");
        usual.className = "dev-usual";
        usual.textContent = fixed ? t("받을 주소로 정해 둠") : t("보통 이것");
        row.append(usual);
      }
      const spacer = document.createElement("span");
      spacer.className = "spacer";
      const copy = document.createElement("button");
      copy.type = "button";
      copy.textContent = t("복사");
      copy.setAttribute("aria-label", t("{0} 복사", a.address));
      copy.addEventListener("click", () => copyAddress(a.address, copy));
      row.append(spacer, copy);
      box.append(row);
    }
  }
  document.getElementById("dev-address-port").textContent = mainPort ? " " + t("(포트 {0})", mainPort) : "";
  document.getElementById("dev-vpn-hint").hidden = list.length < 2;
  document.getElementById("dev-address-off").hidden = savedAllow !== false;
}

/** 주소 [복사] — 클립보드로(막혀 있으면 공용 도우미의 대체 경로). 복사하는 동안 바쁨(js/busy.js — 누름 무시), 결과는 사이드바 알림,
 *  포커스는 누른 버튼에 둔다. */
async function copyAddress(address, button) {
  if (isBusy(button)) return;
  setBusy(button, true);
  try {
    await copyText(address);
    report(t("주소 {0}을(를) 복사했습니다", address), "log-success");
  } catch (_) {
    report(t("복사하지 못했습니다 — 주소를 끌어 선택한 뒤 Ctrl+C로 복사하세요"), "log-warning");
  } finally {
    setBusy(button, false);
  }
  if (button && document.activeElement !== button) button.focus();
}

// ── 모듈 계약(tabs/devices.js가 그대로 넘긴다) ─────────────────────────────────────
/** 설정 로드 값 → 토글·주소·포트·코드 상태·넣을 주소(있는 키만). 토글은 서버가 계산한 ALLOW_REMOTE를 따른다. */
```

remote.js — `applyConfig`:

바꾸기 전:
```js
  if (typeof data.ALLOW_REMOTE === "boolean") document.getElementById("mon-allow-remote").checked = data.ALLOW_REMOTE;
```
바꾼 뒤:
```js
  if (typeof data.ALLOW_REMOTE === "boolean") {
    document.getElementById("mon-allow-remote").checked = data.ALLOW_REMOTE;
    savedAllow = data.ALLOW_REMOTE;
  }
```

remote.js — `applyConfig`:

바꾸기 전:
```js
  syncHostFields();
  renderHostReason();
  renderToken();
}

/** 저장 본문 몫 — 토글과 두 바인드 주소만(토큰은 싣지 않는다 — PUT /api/access-token으로만). 순수 읽기(폴링이 매초 부른다). */
```
바꾼 뒤:
```js
  if (Array.isArray(data.LAN_ADDRESSES)) {
    lanAddresses = data.LAN_ADDRESSES.filter((a) => a && typeof a.address === "string" && a.address)
      .map((a) => ({ address: a.address, interface: typeof a.interface === "string" ? a.interface : "", primary: Boolean(a.primary) }));
  }
  if (data.MAIN_SERVER_PORT !== undefined && data.MAIN_SERVER_PORT !== null) mainPort = String(data.MAIN_SERVER_PORT);
  syncHostFields();
  renderHostReason();
  renderToken();
  renderAddresses();
}

/** 저장 본문 몫 — 토글과 두 바인드 주소만(코드는 싣지 않는다 — PUT /api/access-token으로만). 순수 읽기(폴링이 매초 부른다). */
```

remote.js — `onSaved`:

바꾸기 전:
```js
/** 저장이 끝난 뒤 — 이번에 저장한 주소를 새 기준으로(바꾼 값만 검사하는 규칙). */
export function onSaved(result) {
  if (!result || !result.ok) return;
  for (const h of HOSTS) savedHosts[h.key] = document.getElementById(h.id).value.trim();
  renderHostReason();
}

// ── 접속 토큰 ─────────────────────────────────────────────────────────────────
/**
 * 접속 토큰 원문 — TOKEN_CHARS에서 length자를 고른다. rand(n)은 n바이트 난수(기본 crypto.getRandomValues). 나머지 편향이 없게
```
바꾼 뒤:
```js
/** 저장이 끝난 뒤 — 이번에 저장한 주소·허용을 새 기준으로(바꾼 값만 검사하는 규칙, 넣을 주소 줄의 안내). */
export function onSaved(result) {
  if (!result || !result.ok) return;
  for (const h of HOSTS) savedHosts[h.key] = document.getElementById(h.id).value.trim();
  savedAllow = document.getElementById("mon-allow-remote").checked;
  renderHostReason();
  renderAddresses();
}

// ── 접속 코드 ─────────────────────────────────────────────────────────────────
/**
 * 접속 코드 원문 — TOKEN_CHARS에서 length자를 고른다. rand(n)은 n바이트 난수(기본 crypto.getRandomValues). 나머지 편향이 없게
```

remote.js — `renderToken` 위 주석:

바꾸기 전:
```js
/** 토큰 상태 줄·버튼 — 켜짐이면 끝 4자 힌트와 [새로 만들기]·[끄기], 꺼짐이면 [만들기]. 항목은 있는데 이 계정이 못 읽으면 그 사유. */
```
바꾼 뒤:
```js
/**
 * 코드 상태 줄·버튼·경고 — 켜짐이면 끝 4자 힌트와 [새로 만들기]·[끄기], 꺼짐이면 [만들기], 항목은 있는데 이 계정이 못 읽으면 그 사유.
 * 꺼져 있는데 접속 허용 토글(폼)이 켜져 있으면 "같은 네트워크의 누구나 접속할 수 있습니다" 경고. [끄기]가 포커스를 든 채 숨으면 [만들기]로.
 */
```

remote.js — `renderToken`:

바꾸기 전:
```js
  if (!state || !create || !off) return;
  if (!tokenSet) state.textContent = t("꺼짐 — 다른 기기도 토큰 없이 접속합니다");
  else if (tokenHint) state.textContent = t("켜짐 ({0})", tokenHint);
  else state.textContent = t("켜짐 — 이 계정에서 읽을 수 없는 토큰입니다. 새로 만들거나 끄세요");
  create.textContent = tokenSet ? t("새로 만들기") : t("만들기");
  off.hidden = !tokenSet;
```
바꾼 뒤:
```js
  const warn = document.getElementById("dev-code-warn");
  if (!state || !create || !off) return;
  if (!tokenSet) state.textContent = t("꺼짐", { ctx: "접속 코드" });
  else if (tokenHint) state.textContent = t("켜짐 ({0})", tokenHint);
  else state.textContent = t("켜짐 — 이 계정에서 읽을 수 없는 코드입니다. 새로 만들거나 끄세요");
  create.textContent = tokenSet ? t("새로 만들기") : t("만들기");
  const hadOff = document.activeElement === off;
  off.hidden = !tokenSet;
  if (hadOff && off.hidden) create.focus();
  if (warn) warn.hidden = tokenSet || !document.getElementById("mon-allow-remote").checked;
```

remote.js — `createToken`:

바꾸기 전:
```js
  if (tokenSet && !window.confirm(t("접속 토큰을 새로 만듭니다. 지금 토큰을 쓰는 다른 기기는 다시 접속할 때 새 토큰이 필요합니다.") + "\n"
      + t("계속할까요?"))) return;
  const button = document.getElementById("mon-token-create");
  button.disabled = true;
```
바꾼 뒤:
```js
  const button = document.getElementById("mon-token-create");
  if (isBusy(button)) return;
  if (tokenSet && !window.confirm(t("접속 코드를 새로 만듭니다. 지금 코드를 쓰는 다른 기기는 다시 접속할 때 새 코드가 필요합니다.") + "\n"
      + t("계속할까요?"))) return;
  setBusy(button, true);
```

remote.js — `createToken`:

바꾸기 전:
```js
    report(t("접속 토큰을 만들었습니다 — 지금 복사해 두세요({0})", tokenHint), "log-success");
  } catch (err) {
    report(t("접속 토큰을 만들지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    button.disabled = false;
  }
}

/** 원문 상자를 연다 — 값은 읽기 전용 칸에만 넣고, 바로 복사할 수 있게 [복사]에 초점을 둔다. */
```
바꾼 뒤:
```js
    report(t("접속 코드를 만들었습니다 — 지금 복사해 두세요 ({0})", tokenHint), "log-success");
  } catch (err) {
    report(t("접속 코드를 만들지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    setBusy(button, false);
  }
}

/** 원문 상자를 연다 — 값은 읽기 전용 칸에만 넣고, 바로 복사할 수 있게 [복사]에 포커스를 둔다. */
```

remote.js — `closeReveal`:

바꾸기 전:
```js
/** 원문 상자를 닫는다 — 화면에서 원문을 지우고 힌트만 남긴다. */
function closeReveal() {
  const input = document.getElementById("mon-token-value");
  if (input) input.value = "";
  const box = document.getElementById("mon-token-reveal");
  if (box) box.hidden = true;
}

/** [복사] — 원문 칸의 글을 클립보드로(막혀 있으면 선택해 둔 채 Ctrl+C 안내). 원문은 알림에 싣지 않는다. */
async function copyToken() {
  const input = document.getElementById("mon-token-value");
  if (!input.value) return;
  try {
    await navigator.clipboard.writeText(input.value);
    report(t("접속 토큰을 복사했습니다"), "log-success");
  } catch (_) {
    input.select();
    const ok = document.execCommand("copy");
    report(ok ? t("접속 토큰을 복사했습니다") : t("복사하지 못했습니다 — 칸을 선택한 뒤 Ctrl+C로 복사하세요"),
           ok ? "log-success" : "log-warning");
  }
}

/** [끄기] — 확인 뒤 DELETE /api/access-token. 다른 기기 접속이 열려 있으면 토큰 없이 들어올 수 있게 된다는 것을 알린다. */
async function turnTokenOff() {
  const allow = document.getElementById("mon-allow-remote").checked;
  const lines = [t("접속 토큰을 끕니다.")];
  if (allow) lines.push(t("다른 기기에서 접속이 허용돼 있으면 같은 네트워크의 기기가 토큰 없이 들어올 수 있습니다."));
  lines.push(t("계속할까요?"));
  if (!window.confirm(lines.join("\n"))) return;
  const button = document.getElementById("mon-token-off");
  button.disabled = true;
```
바꾼 뒤:
```js
/** 원문 상자를 닫는다 — 화면에서 원문을 지우고 힌트만 남긴다. focusBack이면(닫기·Esc) 포커스를 [새로 만들기]로(상자와 함께 숨지 않게). */
function closeReveal(focusBack = false) {
  const input = document.getElementById("mon-token-value");
  if (input) input.value = "";
  const box = document.getElementById("mon-token-reveal");
  if (!box) return;
  const inside = box.contains(document.activeElement);
  box.hidden = true;
  if (focusBack && inside) document.getElementById("mon-token-create").focus();
}

/** [복사] — 원문 칸의 글을 클립보드로(막혀 있으면 선택해 둔 채 Ctrl+C 안내). 복사하는 동안 바쁨(js/busy.js). 원문은 알림에 싣지 않는다. */
async function copyToken() {
  const input = document.getElementById("mon-token-value");
  const button = document.getElementById("mon-token-copy");
  if (!input.value || isBusy(button)) return;
  setBusy(button, true);
  try {
    await navigator.clipboard.writeText(input.value);
    report(t("접속 코드를 복사했습니다"), "log-success");
  } catch (_) {
    input.select();
    const ok = document.execCommand("copy");
    report(ok ? t("접속 코드를 복사했습니다") : t("복사하지 못했습니다 — 칸을 선택한 뒤 Ctrl+C로 복사하세요"),
           ok ? "log-success" : "log-warning");
  } finally {
    setBusy(button, false);
  }
}

/** [끄기] — 확인 뒤 DELETE /api/access-token. 다른 기기 접속이 열려 있으면 코드 없이 들어올 수 있게 된다는 것을 알린다. */
async function turnTokenOff() {
  const button = document.getElementById("mon-token-off");
  if (isBusy(button)) return;
  const allow = document.getElementById("mon-allow-remote").checked;
  const lines = [t("접속 코드를 끕니다.")];
  if (allow) lines.push(t("다른 기기에서 접속이 허용돼 있으면 같은 네트워크의 기기가 코드 없이 들어올 수 있습니다."));
  lines.push(t("계속할까요?"));
  if (!window.confirm(lines.join("\n"))) return;
  setBusy(button, true);
```

remote.js — `turnTokenOff`:

바꾸기 전:
```js
    report(t("접속 토큰을 껐습니다"), "log-warning");
  } catch (err) {
    report(t("접속 토큰을 끄지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    button.disabled = false;
```
바꾼 뒤:
```js
    report(t("접속 코드를 껐습니다"), "log-warning");
  } catch (err) {
    report(t("접속 코드를 끄지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    setBusy(button, false);
```


`OpenMascotAI_Server/Ui/web/js/busy.js`(Edit 도구) — 머리 주석의 부르는 곳에 기기 연결 탭을 더한다:

busy.js — 머리 주석:

바꾸기 전:
```js
// tabs/library.js(다운로드 줄 [받기]·[취소]·[전부 받기]).
```
바꾼 뒤:
```js
// tabs/library.js(다운로드 줄 [받기]·[취소]·[전부 받기]), tabs/devices/remote.js(넣을 주소 [복사]·접속 코드 [만들기]·[끄기]·[복사]).
```


- [ ] **Step 6: 고급 카드 자리**

`OpenMascotAI_Server/Ui/web/js/tabs/devices.js`(Edit 도구) — '다른 기기에서 접속' 바로 아래, '연결된 기기' 위:

devices.js — 머리 주석:

바꾸기 전:
```js
// 허용 토글·두 바인드 주소는 [설정 적용], 접속 토큰은 바로)와 '연결된 기기' 카드(GET /api/server/runtime의 client_list — 이 탭이
```
바꾼 뒤:
```js
// 허용 토글은 [설정 적용], 캐릭터 앱에 넣을 주소·접속 코드는 바로)와 고급 '받을 주소' 카드(두 바인드 주소 — 같은 모듈), '연결된 기기' 카드(GET /api/server/runtime의 client_list — 이 탭이
```

devices.js — `init`:

바꾸기 전:
```js
    ${remote.cardHtml()}
```
바꾼 뒤:
```js
    ${remote.cardHtml()}
    ${remote.hostsCardHtml()}
```

devices.js — `init`:

바꾸기 전:
```js
  remote.init({ report });           // 토글·주소는 [설정 적용], 접속 토큰은 바로
```
바꾼 뒤:
```js
  remote.init({ report });           // 토글·받을 주소는 [설정 적용], 접속 코드는 바로
```


- [ ] **Step 7: 모양(CSS)**

`OpenMascotAI_Server/Ui/web/css/style.css` 끝에 덧붙인다(Edit 도구):

style.css 끝에 덧붙인다:

```css

/* ── 탭별 기본 화면 5b — 기기 연결 탭(tabs/devices.js·devices/remote.js, 스펙 2026-10-13 control-panel-ui §4-4) ─────────────── */
/* 캐릭터 앱에 넣을 주소 — 주소(고정폭)·어댑터 이름·'보통 이것' 표·[복사] 한 줄씩 */
.dev-addresses { margin-top: 6px; }
.dev-addresses > .dev-address + .dev-address { margin-top: 4px; }
.dev-address { gap: 8px; }
.dev-address code { font-family: var(--mono); font-size: 14px; color: var(--text); }
.dev-usual { padding: 0 8px; border: 1px solid var(--ok); border-radius: 10px; color: var(--ok); font-size: 11px; font-weight: 600; }
```


- [ ] **Step 8: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5b_task4.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "(포트 {0})",
    "ctx": "",
    "en": "(port {0})"
  },
  {
    "ko": "0.0.0.0은 이 컴퓨터의 모든 네트워크에서 받는다는 뜻이고, 127.0.0.1은 이 컴퓨터만 받는다는 뜻입니다. '다른 기기에서 접속 허용'이 두 칸을 함께 바꿉니다.",
    "ctx": "",
    "en": "0.0.0.0 means accepting on every network of this computer, and 127.0.0.1 means this computer only. 'Allow other devices' changes both fields together."
  },
  {
    "ko": "VPN을 쓰고 있다면 VPN이 아닌 Wi-Fi나 이더넷 쪽 주소를 넣으세요",
    "ctx": "",
    "en": "If you use a VPN, enter the Wi-Fi or Ethernet address, not the VPN one"
  },
  {
    "ko": "{0} 복사",
    "ctx": "",
    "en": "Copy {0}"
  },
  {
    "ko": "같은 네트워크의 누구나 접속할 수 있습니다 — 접속 코드를 만들어 두세요",
    "ctx": "",
    "en": "Anyone on the same network can connect - create an access code"
  },
  {
    "ko": "꺼짐",
    "ctx": "접속 코드",
    "en": "Off"
  },
  {
    "ko": "다른 기기에서 접속이 허용돼 있으면 같은 네트워크의 기기가 코드 없이 들어올 수 있습니다.",
    "ctx": "",
    "en": "While other devices are allowed, devices on the same network can connect without a code."
  },
  {
    "ko": "받을 주소",
    "ctx": "",
    "en": "Listening addresses"
  },
  {
    "ko": "받을 주소로 정해 둠",
    "ctx": "",
    "en": "set as the listening address"
  },
  {
    "ko": "보통 이것",
    "ctx": "",
    "en": "usually this one"
  },
  {
    "ko": "복사하지 못했습니다 — 주소를 끌어 선택한 뒤 Ctrl+C로 복사하세요",
    "ctx": "",
    "en": "Could not copy - select the address and press Ctrl+C"
  },
  {
    "ko": "새 접속 코드",
    "ctx": "",
    "en": "New access code"
  },
  {
    "ko": "서버",
    "ctx": "캐릭터 앱 화면",
    "en": "Server"
  },
  {
    "ko": "서버 IP",
    "ctx": "",
    "en": "Server IP"
  },
  {
    "ko": "이 컴퓨터의 네트워크 주소를 찾지 못했습니다 — 네트워크(Wi-Fi·랜선) 연결을 확인하세요",
    "ctx": "",
    "en": "Couldn't find this computer's network address - check the network (Wi-Fi or cable) connection"
  },
  {
    "ko": "이 코드는 지금만 볼 수 있습니다 — 복사해서 다른 기기의 캐릭터 앱 설정 창 '{0}' 탭에 넣으세요. 닫으면 끝 네 글자만 남습니다.",
    "ctx": "",
    "en": "You can see this code only now - copy it into the '{0}' tab of the character app settings on the other device. Once closed, only the last four characters remain."
  },
  {
    "ko": "접속 코드",
    "ctx": "",
    "en": "Access code"
  },
  {
    "ko": "접속 코드를 껐습니다",
    "ctx": "",
    "en": "Access code turned off"
  },
  {
    "ko": "접속 코드를 끄지 못했습니다: {0}",
    "ctx": "",
    "en": "Couldn't turn off the access code: {0}"
  },
  {
    "ko": "접속 코드를 끕니다.",
    "ctx": "",
    "en": "This turns off the access code."
  },
  {
    "ko": "접속 코드를 만들었습니다 — 지금 복사해 두세요 ({0})",
    "ctx": "",
    "en": "Access code created - copy it now ({0})"
  },
  {
    "ko": "접속 코드를 만들지 못했습니다: {0}",
    "ctx": "",
    "en": "Couldn't create the access code: {0}"
  },
  {
    "ko": "접속 코드를 복사했습니다",
    "ctx": "",
    "en": "Access code copied"
  },
  {
    "ko": "접속 코드를 새로 만듭니다. 지금 코드를 쓰는 다른 기기는 다시 접속할 때 새 코드가 필요합니다.",
    "ctx": "",
    "en": "This creates a new access code. Other devices using the current code will need the new one when they reconnect."
  },
  {
    "ko": "접속 코드를 켜면 다른 기기는 코드를 알아야 접속할 수 있습니다. 이 컴퓨터의 캐릭터 앱은 코드 없이 접속합니다. 켜고 끄는 데 다시 시작은 필요 없고, 이미 연결된 기기는 다시 접속할 때부터 코드를 확인합니다.",
    "ctx": "",
    "en": "With an access code on, other devices can connect only if they know it. The character app on this computer connects without it. Turning it on or off needs no restart, and devices already connected are checked from their next connection."
  },
  {
    "ko": "주소 {0}을(를) 복사했습니다",
    "ctx": "",
    "en": "Copied the address {0}"
  },
  {
    "ko": "지금은 이 컴퓨터만 접속할 수 있습니다 — 위에서 접속을 허용하고 [설정 적용]을 누르세요",
    "ctx": "",
    "en": "Right now only this computer can connect - allow other devices above and press [Apply settings]"
  },
  {
    "ko": "캐릭터 앱 설정 창 '{0}' 탭의 '{1}' 칸에 넣으세요",
    "ctx": "",
    "en": "Enter it in the '{1}' field on the '{0}' tab of the character app settings"
  },
  {
    "ko": "캐릭터 앱에 넣을 주소",
    "ctx": "",
    "en": "Address to enter in the character app"
  },
  {
    "ko": "켜고 [설정 적용]을 누르면 서버가 다시 시작되고, 같은 네트워크의 다른 기기(다른 PC·안경)도 캐릭터 앱으로 접속할 수 있습니다. 끄면 이 컴퓨터의 캐릭터 앱만 접속합니다.",
    "ctx": "",
    "en": "Turn this on and press [Apply settings]: the server restarts and other devices on the same network (other PCs, glasses) can connect with the character app too. When it is off, only the character app on this computer connects."
  },
  {
    "ko": "켜짐 — 이 계정에서 읽을 수 없는 코드입니다. 새로 만들거나 끄세요",
    "ctx": "",
    "en": "On - this account can't read the code. Create a new one or turn it off"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 9: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `147 passed`(홈 문구 게이트가 `client_screens.js`의 새 이름 둘의 영어를 본다)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): Node ESM 문법 검사 — `tabs/devices/remote.js`·`tabs/devices.js`·`client_screens.js`·`clipboard.js`.

- [ ] **Step 10: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/devices/remote.js OpenMascotAI_Server/Ui/web/js/tabs/devices.js OpenMascotAI_Server/Ui/web/js/busy.js OpenMascotAI_Server/Ui/web/js/client_screens.js OpenMascotAI_Server/Ui/web/js/clipboard.js OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 기기 연결 탭 '다른 기기에서 접속' — 캐릭터 앱에 넣을 주소(어댑터 이름·보통 이것·VPN 안내·[복사]), 접속 코드(접속 허용인데 꺼져 있으면 경고, 바쁜 버튼 포커스 유지), 받을 주소 칸은 고급 '받을 주소' 카드, 복사 대체 경로 뒤 포커스 되돌리기

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 5: 기기 연결 탭 '연결된 기기' — 서버가 꺼져 있을 때·읽지 못했을 때 한 줄, '(이 컴퓨터)'는 이름 칸 밖

지금 '연결된 기기' 카드는 서버가 꺼져 있어도 "연결된 기기 없음"이라 하고(왜 없는지·무엇을 하면 되는지 없음), 첫 조회가 실패하면 제목만 남는다(2단계 마무리 뒤 남은 것). 이름 뒤 "(이 컴퓨터)"는 우리 글인데 기기 이름 칸(`data-user-text`) 안에 붙어 기본 화면 글 검사에서 빠진다(2단계 최종 검토). 스펙 §4-4(이름 · 종류(PC·안경) · 접속 시각)는 그대로 두고:

- 서버가 꺼져 있으면 "서버가 꺼져 있습니다 — 홈에서 [시작]을 누르면 연결된 기기가 여기에 보입니다"(막다른 글 금지 — 할 일과 그 버튼이 있는 곳).
- 첫 응답 전에 읽지 못하면 "연결된 기기를 불러오지 못했습니다 — 잠시 뒤 다시 읽습니다"(그 뒤의 실패는 지난 목록을 둔 채 다음 주기에 다시 읽는다). 안내 줄도 목록처럼 서명이 같으면 다시 쓰지 않는다(5초마다 불린다). 늦게 온 옛 응답은 안내 줄도 바꾸지 않는다.
- "(이 컴퓨터)"를 이름 칸 밖의 흐린 칸으로 — 공용 `client_list.js`에 이름만 주는 `clientBaseName`을 더하고, 홈 한 줄(`clientDisplayName`)은 그것에 "(이 컴퓨터)"를 붙여 그대로 쓴다.

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/devices.js` (머리 주석·import, `refreshClients`, 새 `renderNote`, `renderClients`)
- Modify: `OpenMascotAI_Server/Ui/web/js/client_list.js` (머리 주석, 새 `clientBaseName`, `clientDisplayName`)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구):

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_devices_connected_list_states_and_local_mark():
    """'연결된 기기' 카드(스펙 2026-10-13 control-panel-ui §4-4) — 기기 이름(기기가 보낸 글 — data-user-text)·"(이 컴퓨터)"(우리 글 — 기본 화면 글
    검사에 들어가게 이름 칸 밖)·종류(PC·안경)·접속 시각. 서버가 꺼져 있으면 그 사실과 할 일 한 줄, 첫 응답 전에 읽지 못하면 "불러오지 못했습니다"
    한 줄(2단계 마무리 뒤 남은 것 — 제목만 남던 문제). 안내 줄도 서명이 같으면 다시 쓰지 않는다(5초마다 불린다)."""
    dev = _read("tabs/devices.js")
    ref = _fn_body(dev, "async function refreshClients(")
    assert 'if (seq === refreshSeq && !listSig) renderNote(t("연결된 기기를 불러오지 못했습니다 — 잠시 뒤 다시 읽습니다"));' in ref
    assert 't("서버가 꺼져 있습니다 — 홈에서 [시작]을 누르면 연결된 기기가 여기에 보입니다")' in ref
    assert ref.index("seq !== refreshSeq") < ref.index("!data.running"), "늦게 온 옛 응답은 안내 줄도 바꾸지 않는다"
    note = _fn_body(dev, "function renderNote(")
    assert "if (sig === listSig) return;" in note and "note.textContent = text;" in note
    rc = _fn_body(dev, "function renderClients(")
    assert "clientBaseName(c)" in rc and 't("이 컴퓨터")' in rc and "name.dataset.userText" in rc
    assert "here.dataset" not in rc, "'(이 컴퓨터)'는 우리 글 — 이름 칸(data-user-text) 밖"
    cl = _read("client_list.js")
    assert "export function clientBaseName(" in cl and "clientBaseName(c)" in _fn_body(cl, "export function clientDisplayName(")
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -k "devices_connected_list" -q -p no:cacheprovider`
Expected: FAIL — `1 failed, 141 deselected`(`refreshClients`가 서버 꺼짐·읽기 실패를 말하지 않는다)

- [ ] **Step 3: 이름만 주는 도우미**

`OpenMascotAI_Server/Ui/web/js/client_list.js`(Edit 도구):

client_list.js — 머리 주석:

바꾸기 전:
```js
// 부르는 곳: tabs/monitoring.js(상태 카드 "연결된 캐릭터 앱:" 줄), tabs/devices.js('연결된 기기' 카드 — 2단계). 탭 모듈을 import하지 않는다.
```
바꾼 뒤:
```js
// 부르는 곳: tabs/monitoring.js(상태 카드 "연결된 캐릭터 앱:" 줄 — clientDisplayName), tabs/devices.js('연결된 기기' 카드 — clientBaseName과
// 따로 둔 "(이 컴퓨터)"). 탭 모듈을 import하지 않는다.
```

client_list.js — `clientDisplayName`:

바꾸기 전:
```js
/** 표시 이름 — 기기가 보낸 이름, 없으면 안경은 "안경"·그 밖은 접속 주소. 이 컴퓨터(루프백)면 "(이 컴퓨터)"를 붙인다. c는 객체(부르는 쪽이 정규화). */
export function clientDisplayName(c) {
  let name = (typeof c.name === "string" && c.name) ? c.name
    : (c.kind === "glass") ? t("안경") : (c.host || t("알 수 없는 기기"));
```
바꾼 뒤:
```js
/** 기기 이름 — 기기가 보낸 이름, 없으면 안경은 "안경"·그 밖은 접속 주소. "(이 컴퓨터)"는 붙이지 않는다(기기 연결 탭은 이름 칸 밖에 따로 둔다).
 *  c는 객체(부르는 쪽이 정규화). */
export function clientBaseName(c) {
  return (typeof c.name === "string" && c.name) ? c.name
    : (c.kind === "glass") ? t("안경") : (c.host || t("알 수 없는 기기"));
}

/** 표시 이름 — clientBaseName에, 이 컴퓨터(루프백)면 "(이 컴퓨터)"를 붙인다(홈 상태 카드 한 줄). c는 객체(부르는 쪽이 정규화). */
export function clientDisplayName(c) {
  let name = clientBaseName(c);
```


- [ ] **Step 4: '연결된 기기' 카드**

`OpenMascotAI_Server/Ui/web/js/tabs/devices.js`(Edit 도구, 위에서 아래 순서):

devices.js — 머리 주석:

바꾸기 전:
```js
// 보이는 동안 5초마다, 탭을 열 때·가려졌던 창이 다시 보일 때 바로 읽는다. 첫 응답 전엔 빈 칸. 홈 상태 카드의 "연결된 캐릭터 앱:" 줄과
// 같은 자료·같은 표시 규칙 client_list.js).
// 기기 이름은 기기가 보낸 글이라 textContent·title로만 넣고 data-user-text를 붙인다(기본 화면 글 검사에서 뺀다 — 같은 스펙 §9-1).
```
바꾼 뒤:
```js
// 보이는 동안 5초마다, 탭을 열 때·가려졌던 창이 다시 보일 때 바로 읽는다. 첫 응답 전엔 빈 칸, 그때 읽지 못하면 "불러오지 못했습니다" 한 줄,
// 서버가 꺼져 있으면 그 사실과 할 일 한 줄. 홈 상태 카드의 "연결된 캐릭터 앱:" 줄과 같은 자료·같은 표시 규칙 client_list.js).
// 기기 이름은 기기가 보낸 글이라 textContent·title로만 넣고 data-user-text를 붙인다(기본 화면 글 검사에서 뺀다 — 같은 스펙 §9-1). 이름 뒤
// "(이 컴퓨터)"는 우리 글이라 이름 칸 밖에 따로 둔다(글 검사에 들어가게).
```

devices.js — import 줄:

바꾸기 전:
```js
import { clientDisplayName, clientKindLabel, connectedAgoText } from "../client_list.js";
```
바꾼 뒤:
```js
import { clientBaseName, clientKindLabel, connectedAgoText } from "../client_list.js";
```

devices.js — `refreshClients` 위 주석:

바꾸기 전:
```js
/** GET /api/server/runtime의 client_list로 목록을 다시 그린다. 서버가 꺼져 있으면 빈 목록. 실패는 조용히 넘긴다(다음 주기에 다시 읽는다). */
```
바꾼 뒤:
```js
/** GET /api/server/runtime의 client_list로 목록을 다시 그린다. 서버가 꺼져 있으면 그 사실과 할 일 한 줄. 첫 응답 전에 읽지 못하면
 *  "불러오지 못했습니다" 한 줄(제목만 남지 않게), 그 뒤의 실패는 조용히 넘긴다(다음 주기에 다시 읽는다). 늦게 온 옛 응답은 버린다. */
```

devices.js — `renderNote`:

바꾸기 전:
```js
    return;
  }
  if (seq !== refreshSeq) return;
  renderClients(data && data.running && Array.isArray(data.client_list) ? data.client_list : []);
}

/** 연결된 기기 줄들 — 이름(사용자 데이터)·종류·접속 시각, 주소는 줄의 풍선 도움말. 비면 "연결된 기기 없음". 서명이 같으면 다시 만들지 않는다.
 *  첫 응답 전에는 부르지 않는다(빈 칸 — listSig ""는 어떤 목록과도 달라 첫 응답은 빈 목록이어도 그린다). */
```
바꾼 뒤:
```js
    if (seq === refreshSeq && !listSig) renderNote(t("연결된 기기를 불러오지 못했습니다 — 잠시 뒤 다시 읽습니다"));
    return;
  }
  if (seq !== refreshSeq) return;
  if (!data || !data.running) {
    renderNote(t("서버가 꺼져 있습니다 — 홈에서 [시작]을 누르면 연결된 기기가 여기에 보입니다"));
    return;
  }
  renderClients(Array.isArray(data.client_list) ? data.client_list : []);
}

/** 목록 자리에 안내 한 줄(흐린 글) — 서명이 같으면 다시 쓰지 않는다(5초마다 불린다). */
function renderNote(text) {
  const box = document.getElementById("dev-clients");
  if (!box) return;
  const sig = `note:${text}`;
  if (sig === listSig) return;
  listSig = sig;
  const note = document.createElement("div");
  note.className = "muted";
  note.textContent = text;
  box.replaceChildren(note);
}

/** 연결된 기기 줄들 — 이름(사용자 데이터)·"(이 컴퓨터)"·종류(PC·안경)·접속 시각, 주소는 줄의 풍선 도움말. 비면 "연결된 기기 없음". 서명이 같으면
 *  다시 만들지 않는다. 첫 응답 전에는 부르지 않는다(빈 칸 — listSig ""는 어떤 목록과도 달라 첫 응답은 빈 목록이어도 그린다). */
```

devices.js — `renderClients`:

바꾸기 전:
```js
    return { name: clientDisplayName(c), kind: clientKindLabel(c.kind), host: c.host || "-", ago: connectedAgoText(c.age_sec) };
```
바꾼 뒤:
```js
    return { name: clientBaseName(c), local: Boolean(c.local), kind: clientKindLabel(c.kind), host: c.host || "-",
             ago: connectedAgoText(c.age_sec) };
```

devices.js — `renderClients`:

바꾸기 전:
```js
    name.className = "grow";
    name.dataset.userText = "";        // 기기가 보낸 이름 — 기본 화면 글 검사에서 뺀다(스펙 §9-1)
    name.textContent = it.name;
```
바꾼 뒤:
```js
    name.dataset.userText = "";        // 기기가 보낸 이름 — 기본 화면 글 검사에서 뺀다(스펙 §9-1)
    name.textContent = it.name;
    const here = document.createElement("span");
    here.className = "muted grow";     // "(이 컴퓨터)"는 우리 글 — 이름 칸 밖(글 검사에 들어간다). 아니면 빈 칸이 줄을 민다
    here.textContent = it.local ? `(${t("이 컴퓨터")})` : "";
```

devices.js — `renderClients`:

바꾸기 전:
```js
    row.append(name, kind, ago);
```
바꾼 뒤:
```js
    row.append(name, here, kind, ago);
```


- [ ] **Step 5: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5b_task5.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "서버가 꺼져 있습니다 — 홈에서 [시작]을 누르면 연결된 기기가 여기에 보입니다",
    "ctx": "",
    "en": "The server is off - press [Start] on Home and connected devices will show up here"
  },
  {
    "ko": "연결된 기기를 불러오지 못했습니다 — 잠시 뒤 다시 읽습니다",
    "ctx": "",
    "en": "Couldn't load the connected devices - trying again shortly"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 6: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `148 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): Node ESM 문법 검사 — `tabs/devices.js`·`client_list.js`.

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/devices.js OpenMascotAI_Server/Ui/web/js/client_list.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 기기 연결 탭 '연결된 기기' — 서버가 꺼져 있을 때·처음에 읽지 못했을 때 할 일 한 줄, '(이 컴퓨터)'는 이름 칸 밖(글 검사에 들어가게, 공용 clientBaseName)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 6: 마무리 — 두 탭 기본 화면 문구 게이트, 스타일 시트 머리 주석, 화면 확인·수집기

브라우저 수집기(`scripts/ui/collect_panel.py`)는 CI에서 못 돌리고, 지금은 하위 탭(대화 모델·캐릭터 말투)을 돌지 않는다(1단계 후속 — '수집기 완성'은 8단계) — 5a처럼 두 탭의 고정 문구를 서버 테스트 게이트(`tests/manager/test_basic_view_copy.py`)로도 지킨다. 기본 화면에만 쓰는 모듈(`tabs/library.js`·`tabs/library/rows.js`·`tabs/library/catalog.js`·`tabs/devices.js`)은 통째로, '다른 기기에서 접속' 모듈(`tabs/devices/remote.js`)은 기본 카드·넣을 주소·접속 코드 조각만 본다(고급 '받을 주소' 카드와 주소 형식 사유는 기술 이름을 그대로 둔다). 한국어 원문과 `en.json`의 영어를 같은 검사기(`scripts/ui/check_simple_view.py`·`terms.json`)로 본다. `client_screens.js`·`client_list.js`·`essentials.js`는 홈 게이트(`HOME_WEB_FILES`)가 이미 본다.

**Files:**
- Modify: `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` (게이트 — 끝에 덧붙이기)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (머리 주석 — 구역 순서, `.is-busy` 주석의 부르는 곳)

- [ ] **Step 1: 게이트 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` 끝에 덧붙인다(Edit 도구). `WEB_JS`·`SCAN`·`_check`·`_T_CALL`·`_TITLE_ATTR`는 홈·5a 단계가 이 파일에 둔 것이다.

test_basic_view_copy.py 끝에 덧붙인다:

```python


# ── 웹 다운로드·기기 연결 탭(스펙 2026-10-13 control-panel-ui §4-3·§4-4·§9-1) — 기본 화면 문구 ───────────────────────────────────
# 기본 화면에만 쓰는 모듈은 통째로(다운로드 탭 셋·연결된 기기 목록), '다른 기기에서 접속' 모듈(tabs/devices/remote.js)은 기본 카드·넣을 주소·접속
# 코드 조각만 본다 — 고급 '받을 주소' 카드(hostsCardHtml — 0.0.0.0 안내·메인 서버 주소 칸)와 그 칸의 형식 사유(hostProblem)는 기술 이름을 그대로
# 둔다. 엔진·모델 원래 이름(catalog.js ORIGINAL_NAMES — 한글이 없어 번역 키가 아니다)은 '▸ 자세히'에만 들어가 여기서 보지 않는다. 조각의
# 풍선 도움말(title 속성)은 뺀다(5a 게이트와 같은 규칙). 조각 끝 표시가 None이면 파일 끝까지.
DOWNLOADS_DEVICES_FILES = ("tabs/library.js", "tabs/library/rows.js", "tabs/library/catalog.js", "tabs/devices.js")
DOWNLOADS_DEVICES_SLICES = (
    ("tabs/devices/remote.js", "export function cardHtml(", "export function hostsCardHtml("),
    ("tabs/devices/remote.js", "// ── 캐릭터 앱에 넣을 주소", "// ── 모듈 계약"),
    ("tabs/devices/remote.js", "// ── 접속 코드", None),
)


def test_downloads_and_devices_tab_strings_have_no_dev_terms():
    """다운로드·기기 연결 탭 기본 화면(스펙 2026-10-13 control-panel-ui §4-3·§4-4)의 고정 문구에 금지어가 없다 — 한국어·영어. 모듈을 통째로
    보거나 기본 화면 조각만 본다(위 표). 문구를 고치며 엔진 이름(llama.cpp·GptSoVits·FFmpeg)·QAT·토큰·0.0.0.0·클라이언트가 다시 들어오면 실패한다."""
    problems = []
    for rel in DOWNLOADS_DEVICES_FILES:
        scan = SCAN.scan_js(f"OpenMascotAI_Server/Ui/web/js/{rel}", (WEB_JS / rel).read_text(encoding="utf-8"))
        keys = sorted({key.ko for key in scan.keys})
        assert keys, f"{rel}: 고정 문구를 하나도 못 찾음 — 경로·추출 규칙 확인"
        problems += [p for k in keys for p in _check(f"web/{rel}", k)]
    for rel, start, end in DOWNLOADS_DEVICES_SLICES:
        src = (WEB_JS / rel).read_text(encoding="utf-8")
        i = src.index(start)
        part = _TITLE_ATTR.sub("", src[i:src.index(end, i + len(start)) if end else len(src)])
        keys = sorted(set(_T_CALL.findall(part)))
        assert keys, f"{rel}: {start!r} 조각에서 문구를 못 찾음 — 표시 확인"
        problems += [p for k in keys for p in _check(f"web/{rel}", k)]
    assert not problems, "\n".join(problems)
```


- [ ] **Step 2: 게이트가 지금 코드에서 통과하는지 확인**

Task 2~5가 문구를 이미 쉬운 말로 바꿨다 — 실패하면 그 문구를 고친다(목록·조각에서 빼지 않는다).

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `7 passed`

- [ ] **Step 3: 게이트가 잡는지 확인(일부러 넣었다가 되돌리기)**

`OpenMascotAI_Server/Ui/web/js/tabs/library/catalog.js`의 하는 일 한 줄에 엔진 이름을 잠깐 넣는다(Edit 도구):

바꾸기 전:
```js
  Ffmpeg: "목소리 파일을 변환하고 말 속도를 맞춥니다", // loc-key
```
바꾼 뒤:
```js
  Ffmpeg: "FFmpeg로 목소리 파일을 변환하고 말 속도를 맞춥니다", // loc-key
```

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_basic_view_copy.py -k "downloads_and_devices" -q -p no:cacheprovider`
Expected: FAIL — `1 failed, 6 deselected` — 실패 줄에 `web/tabs/library/catalog.js [ko] engine-names: 'FFmpeg'`·`[en] engine-names`·`[en] 번역 없음: 'FFmpeg로 목소리 파일을 변환하고 말 속도를 맞춥니다'`.

곧바로 되돌린다(Edit 도구):

바꾸기 전:
```js
  Ffmpeg: "FFmpeg로 목소리 파일을 변환하고 말 속도를 맞춥니다", // loc-key
```
바꾼 뒤:
```js
  Ffmpeg: "목소리 파일을 변환하고 말 속도를 맞춥니다", // loc-key
```

`git diff --stat OpenMascotAI_Server/Ui/web/js/tabs/library/catalog.js`가 아무것도 보이지 않아야 한다(되돌렸다).

- [ ] **Step 4: 스타일 시트 머리 주석**

`OpenMascotAI_Server/Ui/web/css/style.css`(Edit 도구) — 머리 주석에서 지운 다운로드 배지·실패 행 구역을 빼고 5b 구역을 더하고, 바쁜 버튼(`.is-busy`) 주석이 부르는 곳을 `busy.js` 머리 주석으로 가리키게 한다:

style.css — 머리 주석:

바꾸기 전:
```css
   스크롤바 → 연결 끊김 배너·실패 카드·안내 카드 → 사이드바 배너 → '기록·진단' 서버 상태 카드·다운로드 탭 실패 행·세그먼트 토글·
   API 사용량 카드·대화 모델 '그래픽카드 세부' 카드별 메모리 예상 줄 → 사이드바 결과 알림·숫자 칸 사유·카드 아래 쉬운 설명 줄·
   다운로드 탭 배지·홈('처음 설정'·상태 카드·'문제' 카드·'▸ 자세히') →
   W3 서버 기능 화면(바로 적용 배지·대화 상자·진단 묶음 미리보기·자동 시작·접속 토큰·캐릭터 프로필·대화 내보내기·미리 듣기) →
   탭별 기본 화면 5a(대화 모델 메모리 예상·바로 가기 칸 강조·목소리 접기·숨긴 값 알림).
```
바꾼 뒤:
```css
   스크롤바 → 연결 끊김 배너·실패 카드·안내 카드 → 사이드바 배너 → '기록·진단' 서버 상태 카드·세그먼트 토글·
   API 사용량 카드·대화 모델 '그래픽카드 세부' 카드별 메모리 예상 줄 → 사이드바 결과 알림·숫자 칸 사유·카드 아래 쉬운 설명 줄·
   홈('처음 설정'·상태 카드·'문제' 카드·'▸ 자세히') →
   W3 서버 기능 화면(바로 적용 배지·대화 상자·진단 묶음 미리보기·자동 시작·접속 토큰·캐릭터 프로필·대화 내보내기·미리 듣기) →
   탭별 기본 화면 5a(대화 모델 메모리 예상·바로 가기 칸 강조·목소리 접기·숨긴 값 알림) →
   탭별 기본 화면 5b(다운로드 줄·하위 탭·그래픽카드 메모리 줄 → 기기 연결 넣을 주소·접속 코드).
```

style.css — CSS 「올리고 누를 때의 반응 — 꺼진 버튼과 바쁜 버튼(.is-busy)은 뺀다(:not(…, 」 근처:

바꾸기 전:
```css
/* 바쁜 버튼(js/busy.js setBusy — [미리 듣기]·[정확한 모델 받기]·[연결 확인]): disabled가 아니라 aria-disabled + .is-busy라 방금 누른 키보드
```
바꾼 뒤:
```css
/* 바쁜 버튼(js/busy.js setBusy — [미리 듣기]·[정확한 모델 받기]·[연결 확인]·다운로드 줄·접속 코드 등, 부르는 곳은 busy.js 머리 주석): disabled가 아니라 aria-disabled + .is-busy라 방금 누른 키보드
```


- [ ] **Step 5: 테스트 전체(웹 계약·문구 게이트·번역·관련 서버 테스트)**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py tests/manager/test_registry.py -q -p no:cacheprovider`
Expected: PASS — `164 passed`

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_manager_app.py tests/runtime/test_model_registrys.py tests/manager/test_autostart.py tests/manager/test_routes_access.py tests/manager/test_download_jobs.py -q -p no:cacheprovider`
Expected: PASS

Run(저장소 루트): `$PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider`
Expected: PASS(번역 게이트 44개 포함, playwright가 없는 환경이라 1개 건너뜀)

서버 테스트 전체는 CPU를 오래 쓰므로(이 PC의 멈춤 이력) 이 단계의 커밋 뒤 한 번만, 다른 무거운 작업이 없을 때 돌린다:
`$PY -m pytest -q -p no:cacheprovider -x`(`OpenMascotAI_Server` 폴더) — 실패가 있으면 이 계획이 고친 파일과 관련된 것인지 먼저 본다.

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/tests/manager/test_basic_view_copy.py OpenMascotAI_Server/Ui/web/css/style.css
git commit -m "test(web): 다운로드·기기 연결 탭 기본 화면 문구 금지어 게이트(한국어·영어), 스타일 시트 머리 주석

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

- [ ] **Step 7: 관리 서버를 새 코드로 띄워 두 탭 확인**

실제 관리 패널(`openmascotai.py`, 3990~4009)·5a 확인(3985)과 겹치지 않게 **3986** 포트를 쓴다. 먼저 비어 있는지 본다(PowerShell): `Get-NetTCPConnection -LocalPort 3986 -State Listen -ErrorAction SilentlyContinue` — 결과가 없어야 한다. 기동 점검을 끈 확인용 실행기를 저장소 밖(자기 스크래치 폴더)에 Write 도구로 만든다(5a Task 10의 것과 같고 기본 포트만 다르다). **끌 때는 띄울 때 받은 프로세스 번호(PID)만 쓴다** — 다른 작업도 같은 이름(`probe_run_manager.py`)의 실행기를 띄우므로 스크립트 이름으로 골라 끄면 남의 확인 서버까지 꺼진다.

`<스크래치 폴더>/probe_run_manager.py`:

```python
# 확인용 관리 서버 — scripts/docs/run_manager.py와 같지만(HTTP만, 창 없음) 기동 점검(데이터 자동 백업·서버 자동 시작·
# 업데이트 확인)을 끈다(run_startup_checks=False) — 화면만 보는 확인이라 data/에 아무것도 쓰지 않고 서버도 켜지 않는다.
# 기동 점검을 껐으므로 다운로드 탭 대화 엔진 줄의 '새 버전 있음'은 이 서버에서 보이지 않는다(checked false — 계획 검증은 응답을 가로채 확인했다).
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

브라우저로 확인한다(개발자 도구 콘솔을 열어 둔다). **[받기]·[전부 받기]·[다시 받기]·[업데이트]·접속 코드 [만들기]·[새로 만들기]·[끄기]·[설정 적용]은 누르지 않는다** — 실제로 받거나 사용자 설정·접속 코드를 바꾼다(받기 중·실패·새 버전·접속 코드 만들기는 계획을 검증할 때 API 응답·WS 프레임을 가로채 확인했다 — 아래 검증 기록). 체크 칸을 만졌으면 끝에 [변경 취소]로 되돌린다.
- `http://127.0.0.1:3986/?view=simple&lang=ko` — 다운로드 탭: 하위 탭 [필수 파일]·[대화 모델]·[캐릭터 말투(LoRA)](누르면 그 화면만 보이고 눌린 버튼이 강조된다) / '필수 파일' 카드 — [전부 받기], 일곱 줄의 쉬운 이름("대화 엔진 (모든 그래픽카드)"…"내 목소리 인식 모델")과 하는 일 한 줄, 받지 않은 줄은 "받지 않음"(크기를 알면 "· 약 689MB" 같은 크기)과 [받기], 받은 줄은 "설치됨"과 [다시 받기], 이 PC에 NVIDIA 그래픽카드가 없으면 대화 엔진 (NVIDIA 전용) 줄이 "받을 수 없음"과 안내 한 줄. "진행률"·"속도"·"상태: 대기"·엔진 이름은 보이지 않고, '▸ 자세히'를 펼치면 원래 이름(llama.cpp (Vulkan)…)·설치된 빌드가 보인다 / '대화 모델' — 맨 위 "이 컴퓨터의 그래픽카드 메모리: (카드 이름) 24GB", 안내 한 줄, (모델 리포가 비어 있는 지금은) "아직 받을 수 있는 대화 모델이 없습니다 — …" [방법 보기 ↗], 다섯 줄 "Gemma4 E2B … 필요한 그래픽카드 메모리: 8GB 안팎"과 "준비 중" / '캐릭터 말투(LoRA)' — 안내 한 줄("받은 대화 모델과 같은 크기의 것을 받으세요"), 길 안내, 머리글 "루시아"·"히요리" 아래 "Gemma4 E2B용"… 다섯 줄씩.
- 기기 연결 탭: '다른 기기에서 접속' — 접속 허용 체크 칸과 안내, "캐릭터 앱에 넣을 주소" 아래 이 PC의 주소·어댑터 이름·[복사](둘 이상이면 첫 줄에 '보통 이것'과 VPN 안내), "캐릭터 앱 설정 창 '서버' 탭의 '서버 IP' 칸에 넣으세요 (포트 3545)", (저장된 설정이 이 컴퓨터만이면) "지금은 이 컴퓨터만 접속할 수 있습니다 — …", 접속 코드 "꺼짐"·[만들기](체크 칸을 켜 보면 "같은 네트워크의 누구나 접속할 수 있습니다 — 접속 코드를 만들어 두세요"가 바로 뜬다 — 확인 뒤 [변경 취소]) / '연결된 기기' — 서버가 꺼져 있으면 "서버가 꺼져 있습니다 — 홈에서 [시작]을 누르면 연결된 기기가 여기에 보입니다". "토큰"·"클라이언트"·"0.0.0.0"·"메인 서버"는 보이지 않는다. 주소 [복사]를 누르면 사이드바 알림 "주소 …을(를) 복사했습니다"(클립보드가 막힌 창이면 Ctrl+C 안내)이고 포커스는 그 버튼에 남는다.
- `http://127.0.0.1:3986/?view=simple&lang=en` — 같은 화면이 영어로(Required files · Chat models · Character style (LoRA) · Download all · Not downloaded · Installed · For Gemma4 31B · Address to enter in the character app · usually this one · Access code · Off · Connected devices).
- `http://127.0.0.1:3986/?view=advanced` — 기기 연결 탭에 고급 '받을 주소' 카드(메인 서버 주소·음성 파일 서버 주소 칸, 포트, 0.0.0.0 안내)가 '다른 기기에서 접속'과 '연결된 기기' 사이에. 숨긴 값 알림은 두 탭 어디에도 없다(이 두 탭에는 단계 '고급'인 설정 칸이 없다).
- 홈 '처음 설정' ①의 [다운로드로 가기]를 누르면 다운로드 탭이 열리고 첫 제목("필수 파일")에 포커스가 간다.

- [ ] **Step 8: 두 탭 금지어 0건 확인(수집기)**

Run(저장소 루트 — uv 경로는 작업 환경 참고):
`uv run --quiet --offline --with "playwright==1.63.0" python scripts/ui/collect_panel.py --base-url http://127.0.0.1:3986 --out .superpowers/ui-audit/after-5b.json`

Expected: 종료 코드 1(다른 탭 안 문구는 다음 탭별 단계에서 바뀐다). 2(`수집 실패 (…)`)면 3986 서버가 떠 있고 첫 화면이 다 그려지는지 확인해 한 번 더, 그래도 2면 멈추고 그 줄을 보고한다. 두 탭에 위반이 없어야 한다:
`$PY -c "import json,collections,sys; sys.path.insert(0,'scripts/ui'); import check_simple_view as c; items=json.load(open('.superpowers/ui-audit/after-5b.json',encoding='utf-8')); vs=c.check_items(items,c.load_terms()); w=collections.Counter(v.where for v in vs); print(w.most_common()); print('library', w['tab/library'], 'devices', w['tab/devices'], 'llm', w['tab/llm'], 'ttsfilter', w['tab/ttsfilter'], 'home', w['tab/monitoring'], 'sidebar', w['sidebar'])"`
Expected: 마지막 줄 `library 0 devices 0 llm 0 ttsfilter 0 home 0 sidebar 0`. 앞줄의 `where`별 수를 5a 끝 기준치(다운로드 22·기기 연결 19)와 나란히 보고에 적는다. 수집기는 지금 기본 하위 탭(필수 파일)만 돈다 — 대화 모델·캐릭터 말투 하위 탭과 받는 중·실패·새 버전 상태는 Step 1의 게이트와 계획 검증(가짜 상태 브라우저 확인)이 본다.

- [ ] **Step 9: 관리 서버 끄기**

Step 7에서 적은 PID만 끈다(PowerShell): `Stop-Process -Id <Step 7의 PID> -Force -Confirm:$false`.
PID를 잃었으면 명령 줄에 **자기 스크래치 폴더 경로**와 `--port 3986`이 모두 든 프로세스만 확인한 뒤 그 번호를 끈다 — `Get-CimInstance Win32_Process -Filter "Name='python.exe'" | Where-Object { $_.CommandLine -like '*<스크래치 폴더>*probe_run_manager.py*--port*3986*' } | Select-Object ProcessId, CommandLine`. 스크립트 이름만으로 고르지 않는다.
그 뒤 `Get-NetTCPConnection -LocalPort 3986 -State Listen -ErrorAction SilentlyContinue` 결과가 없어야 한다.


---

## 이 계획에서 정한 것(스펙이 정하지 않은 부분)

- **다운로드 탭 모듈 셋**: `tabs/library.js`(껍데기 — 자료·요청·하위 탭), `tabs/library/rows.js`(줄 하나 그리기), `tabs/library/catalog.js`(표). `library.js`는 거의 다 바뀌어 Task 2에서 통째로 다시 쓴다(줄 키 목록·`LORA_KEY_RE`·`SUBTABS`·`log` 래퍼는 그대로 — 기존 테스트가 본다). 탭·DOM id는 그대로(`library`·`lib-*` — 설명서 촬영이 하위 탭 버튼을 누른다).
- **줄 상태 낱말**: 받지 않음(크기를 알 때만 "· 약 89MB") · 받는 중(전체 크기를 알면 "42%", 속도 "12MB/s"·남은 시간 "1분 남음"은 알 때만) · 설치됨(크기를 알면 "· 689MB" — 예전 배지 자리의 용량을 이어 보인다) · 새 버전 있음 · 실패 · 준비 중(받을 파일이 아직 없음 — 예전 '준비 중' 배지 문맥 번역 그대로) · 받을 수 없음(이 컴퓨터에서 받지 않는 줄 — 쉬운 안내 한 줄, 서버 사유는 '▸ 자세히'). 설치돼 있으면 받을 곳이 아직 없어도 '설치됨'(직접 넣은 모델 폴더 — [다시 받기]는 꺼 둔다). 크기는 1024 단위("89MB"·"2.1GB"). 크기를 모르는 줄(허깅페이스 항목은 한 번 받기 시작해 목록을 보기 전에는 크기를 모른다)은 크기 없이 — 크기 표를 새로 만들지 않았다.
- **상태 줄은 서버 글을 다시 쓰지 않고 머리만 뗀다**: 3b단계가 쉬운 말로 바꾼 `status_text`를 번역한 뒤 번역된 머리 "상태: "(`t("상태: {0}", "")`)를 떼어 보인다 — 서버 문구 수십 개·업데이트 탭·음성 인식 받기와 함께 쓰는 번역 키를 건드리지 않는다. 쉬는 줄의 "상태: 대기"와 받는 동안의 "상태: 다운로드 중..."(상태 칸과 같은 말)은 보이지 않는다. 실패 사유 코드 문구(`DOWNLOAD_ERROR_TEXT`)는 서버 글이 없을 때만.
- **버튼 짝과 포커스**: 버튼 하나를 [받기]↔[취소]로 바꿔 쓰지 않고 [받기]류([받기]·[다시 받기]·[다시 시도]·[업데이트])와 [취소] 두 버튼을 번갈아 보인다(두 번 누름이 곧바로 취소가 되지 않게). 포커스를 든 버튼이 숨으면 짝으로 옮긴다. 요청 중에는 공용 `js/busy.js`.
- **대화 엔진 새 버전**: 관리 서버 기동 점검이 찾은 최신 빌드를 다운로드 매니저가 기억하고 `/api/state.llama_update`가 줄마다 설치 빌드와 비교한다(요청 때마다 — [업데이트] 뒤 저절로 꺼진다). 기동 점검이 아직이면 다운로드 탭을 열 때 다시 읽는다(20초에 한 번까지). 서버 이벤트로 밀어 주는 길은 만들지 않았다(기동 점검은 한 번뿐이라 탭을 열 때 다시 읽기로 충분하다). 기동 점검을 끈 확인용 관리 서버에서는 보이지 않는다.
- **대화 모델 필요 메모리**는 설명서 표(스펙 §4-3의 값)를 웹 표(`catalog.js MODELS`)로 옮겼다(스펙 §8 — 쉬운 이름·하는 일·원래 이름과 함께 웹 쪽 표, 서버 정보를 더하지 않는다). "이 컴퓨터의 그래픽카드 메모리"는 카드마다 이름·용량, 내장이 아닌 카드가 둘 이상이면 합계(모델을 여러 카드에 나눠 올릴 수 있어서), 내장 그래픽은 "(내장)"이고 합계에서 뺀다. 맞는지 판정(추천)은 하지 않는다(스펙 §4-3 — 2단계).
- **캐릭터 말투 줄**: 캐릭터 이름 머리글(서버 `character` — 값이라 번역하지 않는다, 영어 화면도 "루시아" — 영어 이름은 사용자 결정 대기, 5a Task 4 검토 메모) 아래 "Gemma4 31B용"(서버 등록부에 짝 대화 모델 키 `model`을 더했다). 저장 위치·파일 이름·리포·규칙(서버 `tooltip`)은 줄마다의 '▸ 자세히'. 받은 대화 모델과 크기가 같은지 표시하지는 않는다(안내 한 줄만).
- **받을 것이 아직 없을 때**: 대화 모델이 모두 '준비 중'이면 "직접 구한 모델을 넣거나 외부 서비스를 쓸 수 있습니다" + [방법 보기 ↗](홈 '처음 설정' ②와 같은 문구·같은 설명서 링크), 캐릭터 말투가 모두 '준비 중'이면 "고르지 않으면 원래 말투로 대화합니다".
- **NVIDIA 전용 엔진을 받을 수 없을 때** 기본 화면은 "NVIDIA 그래픽카드와 새 드라이버가 있어야 받을 수 있습니다" 한 줄 — 서버 사유("NVIDIA GPU 없음"·"NVIDIA 드라이버 … 이상 필요"·리눅스 "Windows 전용 (리눅스는 Vulkan 사용)")에 금지어가 섞여 '▸ 자세히'로 보냈다. 서버 문구는 고치지 않았다(로그·고급 백엔드 칸이 같이 쓴다). 옛 서버 응답용 폴백 제목은 없앴다.
- **캐릭터 앱에 넣을 주소**: `LAN_ADDRESSES`를 모두 보이고(접속이 꺼져 있어도 — 미리 알아 두게, 그때는 "지금은 이 컴퓨터만 접속할 수 있습니다 — …"), '보통 이것'과 VPN 안내는 주소가 둘 이상일 때만, 저장된 받을 주소가 특정 LAN 주소면 그 주소만('받을 주소로 정해 둠'). 어댑터 이름으로 VPN을 가려내지 않았다(이름이 제각각 — 3b 후속의 '서버 vpn 표시'는 미룸). 넣을 곳은 캐릭터 앱 화면 이름으로("설정 창 '서버' 탭의 '서버 IP' 칸", 포트도 함께).
- **접속 코드 경고**는 접속 허용(폼)이 켜져 있고 코드가 꺼져 있을 때만 — 접속을 막아 둔 동안은 같은 네트워크의 누구도 들어올 수 없어 거짓 경고가 된다. 토글을 켜는 순간 보인다(스펙 §5-3 '켤 때').
- **받을 주소 칸**은 고급 '받을 주소' 카드(다른 기기에서 접속 바로 아래)로. 두 키의 단계는 기본 그대로(기본 화면 토글이 바꿔 쓰는 값)라 **기기 연결 탭에는 숨긴 값 알림이 뜨지 않는다** — 포트는 칸이 없다(데이터 표에서만, 5a 드리프트 테스트의 `_NO_FIELD_ADVANCED` 그대로). 직접 정한 주소는 넣을 주소가 그 주소만 보여 준다.
- **'연결된 기기'**: "(이 컴퓨터)"는 이름 칸(`data-user-text`) 밖의 흐린 칸 — 공용 `client_list.js`에 이름만 주는 `clientBaseName`을 더하고 홈 한 줄은 그대로. 이름 없는 안경은 이름도 종류도 "안경"(그대로).
- **공용 도우미 손질**: `clipboard.js`의 대체 복사 경로가 숨긴 글 상자로 옮긴 포커스를 누른 버튼으로 되돌린다(넣을 주소 [복사] — 진단 정보 복사·로그 복사도 같이 낫는다). `busy.js`·`.is-busy` 주석의 부르는 곳을 맞췄다.
- **브라우저 확인 창**(받기 취소·코드 새로 만들기·끄기)은 그대로 두고 문구만 '받기'·'코드'로 — 패널 안 창은 다음 단계.
- 확인용 관리 서버 포트는 3986(실제 패널 3990~4009·5a 확인 3985와 겹치지 않게).

## 이 단계가 하지 않는 것(다음 단계·후속)

- 패널 안 창(스펙 §5-1·§5-3) — 받기 취소·접속 코드 새로 만들기·끄기의 `window.confirm`. 저장 모델(§5-2).
- 받기가 끝나거나 실패했을 때의 알림(사이드바) — 지금은 상태 칸·상태 줄과 포커스가 돌아오는 버튼 이름으로만 안다. 필요하면 '이번 창에서 받기 시작한 줄'만 알리는 규칙으로.
- 허깅페이스 항목(감정 분석·음성 인식·내 목소리 인식·대화 모델·말투)의 처음 받기 전 크기 — 서버가 리포 목록을 보기 전에는 모른다(등록부에 크기 표가 필요).
- 어댑터 이름으로 VPN 가려내기(서버 `vpn` 표시, 3b 후속 선택 항목).
- 수집기가 하위 탭(대화 모델·캐릭터 말투)과 가짜 상태(받는 중·실패·새 버전)를 도는 것 — '수집기 완성'(8단계). 이 단계는 문구 게이트(Task 6)와 계획 검증의 가짜 상태 브라우저 확인으로 막았다.
- 영어 화면의 캐릭터 이름("루시아" → "Lucia") — 사용자 결정(정하면 `LORA_CHARACTERS`에 영어 이름과 `character_en`, 다운로드 줄·대화 모델 탭 목록을 함께).
- 캐릭터 앱(덩어리 2): 설정 창 '서버' 탭의 '접속 토큰' 칸 이름을 '접속 코드'로(관리 패널은 이제 '접속 코드'라 부르고 그 칸을 '서버' 탭으로만 가리킨다).
- 설명서(덩어리 3): `docs/manual/{ko,en}/server/library.md`(하위 탭 이름 Gemma4_QAT·LoRA → 대화 모델·캐릭터 말투(LoRA), "LLM 탭의 **LoRA** 드롭다운", "각 줄에 마우스를 올리면 저장 위치와 파일 이름 규칙이 보입니다" → '▸ 자세히', '새 버전 알림' 절의 로그 줄 → 대화 엔진 줄 '새 버전 있음', 표의 엔진 이름)·`server/monitoring.md`의 '다른 기기에서 접속' 절(접속 토큰·메인 서버 주소 칸 → 기기 연결 탭의 넣을 주소·접속 코드·고급 '받을 주소') — 이 단계 뒤 고친다. `SHOTLIST.md`의 library·library-qat·library-lora·`server-remote-access` 그림도 다시 찍는다. 기기 연결 탭 설명서 링크는 아직 모니터링 페이지(임시 매핑). **설명서를 고치기 전에는 배포하지 않는다.**
- 실측 점검표(사용자): 실제 받기·취소·다시 시도(인터넷을 끊어 실패 만들기), 대화 엔진 [업데이트](새 빌드가 나왔을 때), 다른 PC·안경에서 '보통 이것' 주소로 접속, 접속 코드 만들기·복사·끄기, VPN을 켠 PC에서 주소 목록, 키보드만으로 [받기] → [취소] → [다시 받기] 포커스.

## 계획 검증 기록(2026-10-15)

- 시작 상태: 5a 끝 HEAD `93b12bec`(`git archive`) — 웹 계약 138·문구 게이트 6·번역 게이트 44, 수집기 682개 중 위반 143건(다운로드 22·기기 연결 19). 코드는 스크래치 git 저장소에 Task마다 커밋하며 먼저 썼고(처음에는 5a가 끝나기 전이라 5a 끝을 흉내 낸 스크래치 복사본 위에 — 5a 마무리·최종 검토 커밋 `e7555480`·`93b12bec`이 들어온 뒤 `93b12bec` 위로 다시 쌓고 버튼마다의 바쁜 모양을 공용 `js/busy.js`로 바꿨다), 계획의 편집은 그 커밋 차이에서 만들었다(같은 파일의 편집은 위에서 아래로, '바꾸기 전'은 그 시점에 정확히 한 번 나올 때까지 앞뒤 줄을 붙였다. 파일 끝에 붙는 것은 덧붙이기, 번역 표는 도구로, `tabs/library.js`는 Task 2에서 파일 전체).
- 재생(`verify_plan.py --node --redfull`, `93b12bec` 복사본): 편집 83곳(Task 6의 일부러 넣었다가 되돌리는 2곳 포함) 모두 그 시점에 줄 단위로 정확히 한 번. 빨간 단계는 적힌 수만큼 실패하고 파일 전체를 돌려도 실패하는 테스트가 같다(Task 1 4개, Task 2 9개, Task 3 1개, Task 4 2개, Task 5 1개, Task 6은 일부러 넣은 엔진 이름으로 1개). 초록 단계 통과 — 웹 계약 138 → 139 → 140 → 141 → 142, 문구 게이트 6 → 7, 번역 게이트 44(매 Task, `missing web` = `[]` — `sync`는 Task 2 +41 −20·Task 3 +8·Task 4 +31 −16·Task 5 +2), 서버 Task 1 201개(`test_manager_app`·`test_model_registrys`·`test_autostart`·`test_registry`), Task 6 관련 서버 테스트 291개, `scripts/i18n`·`scripts/ui` 135 + 1 건너뜀. Task 2~6에서 만들거나 고친 JS의 Node ESM 문법 검사 통과(모두 13번). 끝 상태는 스크래치 저장소의 Task 6 커밋과 파일 단위로 같다(`diff -r`).
- 브라우저(Task마다 — 스크래치 복사본의 관리 서버 하나(포트 3986, 기동 점검 끔·새 설치 데이터·가짜 모델 폴더) + 헤드리스 크로미움 하나): `?view=simple|advanced` × `ko|en`에서 페이지 오류 0, 보이는 탭(기본 10·고급 11) 모두 열림, 실패 카드 0, 기기 연결 탭 카드는 기본 '다른 기기에서 접속'·'연결된 기기', 고급은 그 사이에 '받을 주소'(Task 4부터). 콘솔 오류는 일부러 실패시킨 `/api/server/runtime`(500)뿐. API 응답·WS 프레임을 브라우저에서 바꾼 가짜 상태 9가지(새 설치·줄 상태 일곱 가지·그래픽카드 두 장·조회 실패·접속 허용+코드 꺼짐·코드 켜짐+연결 기기 셋·특정 받을 주소·접속 꺼짐+주소 없음·연결 기기 조회 실패)에서 두 탭(하위 탭 셋 포함) 글의 금지어 — Task 0~1 다운로드 한국어 317·영어 299건·기기 연결 98·71건, Task 2~3 다운로드 0건, Task 4부터 둘 다 0건.
- 동작 확인(끝 상태): 줄 — 대화 엔진 "새 버전 있음"·[업데이트]·'▸ 자세히' "원래 이름: llama.cpp (Vulkan) / 설치된 빌드: b10900 / 가장 새 빌드: b10950", NVIDIA 전용 "받을 수 없음"·꺼진 [받기]·안내 한 줄·'▸ 자세히' "받을 수 없는 까닭: NVIDIA GPU 없음", 목소리 엔진 "받는 중 42% · 12MB/s · 1분 남음"·[취소]·막대 42, 소리 변환 도구 "실패"·"연결 실패 — 인터넷 연결을 확인하고 다시 시도하세요"·[다시 시도]·'▸ 자세히'에 원문, 감정 분석 "설치됨 · 452MB"·[다시 받기], 음성 인식 "다운로드 완료!", 내 목소리 인식 "받지 않음 · 약 28MB", 대화 모델 "Gemma4 E2B"·"필요한 그래픽카드 메모리: 8GB 안팎"·"준비 중", 말투 머리글 "루시아"·"히요리"와 "Gemma4 31B용"(영어 "For Gemma4 31B"). 키보드로 [받기] → (받는 중 프레임) 포커스 [취소] → (끝 프레임) [다시 받기]. 하위 탭 `aria-pressed`. 그래픽카드 두 장 "NVIDIA GeForce RTX 3090 24GB · NVIDIA GeForce RTX 3090 24GB · 합계 48GB", 조회 실패 "그래픽카드 정보를 읽지 못했습니다 — 그래픽 드라이버를 확인하세요", 모델이 모두 준비 중이면 길 안내와 [방법 보기 ↗](설명서 `server/llm`). 기기 연결 — 주소 셋(Wi-Fi '보통 이것'·WireGuard Tunnel·이더넷 2)과 VPN 안내, "(포트 3545)", 코드 꺼짐 경고, 특정 받을 주소면 그 주소만 '받을 주소로 정해 둠', 접속 꺼짐·주소 없음이면 할 일 두 줄, 코드 [만들기] → 보이기 창·포커스 [복사], [닫기] → 포커스 [새로 만들기], 주소 [복사] → 알림 "주소 192.168.0.10을(를) 복사했습니다"·포커스 그대로, 연결 기기 "SER8 · PC · 3분 전 접속 / 안경 · 안경 · 방금 접속 / DESKTOP-1 (이 컴퓨터) · PC · 1시간 전 접속", 서버 꺼짐·조회 실패 안내 줄. 받기·코드 요청은 가로채 실제로 받거나 저장하지 않았다.
- 수집기(`scripts/ui/collect_panel.py`, 끝 상태 — 새 설치 데이터): 검사 694개 · 위반 102건(시작 682개 · 143건). `tab/library` 0건(한국어 23·영어 23개 — 시작 19·19개에 12·10건), `tab/devices` 0건(17·17개 — 시작 15·15개에 11·8건), 대화 모델·목소리·듣기·홈·사이드바 0건 그대로. 남은 102건은 다음 탭별 단계의 탭 안 문구(정보 80·데이터 14·기억 6·캐릭터 2). 가짜 상태·동작 확인 중 두 탭에서 모은 글 1565개도 금지어 0건.
- 다시 돌려 보는 도구(검토용, 저장소 밖): 스크래치 `p5bplan/`(`HOWTO.txt`) — `dev/`(Task별 커밋 `t0`~`t6`, `t0` = `93b12bec`)·`gen_ops.py`·`tmpl/`·`make_parts.py`·`vars.json`·`build.py` → `plan_src.md`·`plan_final.md`, `verify_plan.py <plan_src.md> base <작업 폴더> [--from=N] [--upto=N] [--node] [--redfull] [--snap=snap]`, `base/`(= `93b12bec`), 브라우저 `smoke_driver.py <첫 Task> <끝 Task>`(포트 3986)·`run_smoke.py <트리> <이름> [--script=none] [--collect]`·`smoke_5b.py`(둘 다 3986이 차 있으면 시작하지 않고, 띄운 서버 프로세스만 끈다), 결과 `smoke_t0~6.json`·`smoke_end.json`·`collected_t0real.json`·`collected_end.json`·`shots_end/`.
