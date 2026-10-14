# 관리 패널 사용자 중심 UI 4단계 — 홈(상태 카드·처음 설정·문제 카드·켜는 방법) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 관리 패널의 첫 화면 '홈'(사이드바 `data-tab="monitoring"`)을 스펙 §3대로 다시 짠다 — ① 상태 카드: 큰 문장 하나와 점 색, [시작]/[중지]/[다시 시도]·[다시 시작], 쉬운 부품 줄(대화 모델 · 목소리 · 음성 인식 · 캐릭터 앱), 정보 줄(대화 모델 · 캐릭터 말투(LoRA) · 처리), 연결된 캐릭터 앱, 그래픽카드 메모리 줄·막대, 외부 서비스 요금(오늘 · 이번 달) ② '처음 설정' 여섯 단계(✓·할 차례·대기·선택, 바로 가기, 저절로 접힘·세션 동안만 닫기·"처음 설정 다시 보기") ③ '문제' 카드(상태 스냅샷의 구조화된 진단 — 쉬운 원인·해결, 바로 가기, 진단 두 버튼, [닫기], '▸ 자세히') ④ '켜는 방법' 카드(자동 시작 두 칸 — 바로 저장 + 캐릭터 앱 안내). 원래 표시등 6개·실행 백엔드·"모델 · 컨텍스트" 줄은 스펙 §4-9대로 '기록·진단'(고급) 탭 '서버 상태' 카드로 옮긴다. 기본 보기의 결과 알림 클릭·안 보이던 결과 안내도 함께 고친다. 끝나면 홈 기본 보기(한국어·영어)의 금지어가 0건이다.

**Architecture:** 홈은 모듈 여럿으로 나눈다 — `tabs/monitoring.js`는 조립·상태 보관·서버 호출(시작/중지/다시 시작, 준비 점검 `GET /api/setup-check`, 실행 정보 `GET /api/server/runtime`)만 하고, 그리기는 `tabs/monitoring/` 아래 모듈이 맡는다: `status_card.js`(큰 문장·버튼·부품 줄·정보 줄), `resources.js`(그래픽카드 메모리·외부 서비스 요금), `problem_card.js`('문제' 카드), `setup_card.js`('처음 설정'), `diag_copy.js`(진단 정보 복사 글 — `monitoring.js`에서 옮김), `panel_prefs.js`('켜는 방법' 카드). 탭 밖 공용 모듈을 새로 둔다 — `gpu_meter.js`(그래픽카드 줄 그리기 — '기록·진단' 카드와 홈이 meter를 하나씩), `usage_summary.js`(외부 서비스 사용량 조회·요약), `goto.js`(탭 모듈의 바로 가기 요청 — window 이벤트 `oma:go-tab`을 `main.js`가 받아 연다. 고급 전용 탭·고급 칸이면 '고급 설정 보기'를 먼저 켠다), `details.js`('▸ 자세히' 접힘 상자 — `data-detail`), `essentials.js`(필수 파일 쉬운 이름 — 다운로드 탭 단계가 같은 표를 쓴다), `client_screens.js`(관리 패널 문구가 가리키는 캐릭터 앱 화면 이름, 스펙 §11). 홈은 저장된 설정을 읽기만 한다(`applyConfig` — 저장 키 없음, [설정 적용] 뒤 `GET /api/config`로 다시 읽는다). 서버 코드는 바꾸지 않는다 — 3a·3b가 실어 둔 `status.diagnosis`·`model.tech`·`db_error_tech`·`defaults`를 그린다. 스펙: `docs/superpowers/specs/2026-10-13-control-panel-ui-design.md` §3·§4-9·§9·§11, 상위 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §4·§5.

**Tech Stack:** 바닐라 ES 모듈 JS·HTML·CSS(빌드 없음), pytest(웹 정적 계약 테스트 `tests/manager/test_web_ui_static.py`·기본 화면 문구 게이트 `tests/manager/test_basic_view_copy.py`), Python(`scripts/i18n` 번역 도구·게이트, `scripts/ui` 금지어 검사기·수집기), playwright(`uv run`, 마지막 확인만).

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. 1·2·3a·3b단계가 끝난 HEAD `389ad864`에서 시작한다. 시작 전에 `git status --short`에 `?? result.json`과 아직 커밋하지 않은 이 계획 문서 말고는 없어야 한다(다른 일의 미커밋 변경이 이 계획의 커밋에 섞이지 않게).
- 모든 '바꾸기 전' 글은 `389ad864`를 `git archive`로 꺼낸 복사본에 Task 1부터 차례로 적용하며, 그 단계 시점에 파일 안에서 줄 단위로 정확히 한 번 나오는 것을 스크립트로 확인했다(편집 148곳). Task마다 빨간 단계가 적힌 수만큼 실패하고, 초록 단계(웹 계약 테스트·번역 게이트)가 통과하고, 고친 JS가 Node ESM 문법 검사를 통과하고, 관리 서버를 띄워 브라우저로 모든 탭이 오류 없이 열리는 것까지 확인했다. 찾을 수 없으면 짐작해 고치지 말고 멈춰서 보고한다(`389ad864` 뒤에 그 파일이 바뀌었을 수 있다).
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY`). 셸의 `python`은 시스템 파이썬이라 pytest가 없다. pytest에는 늘 `-p no:cacheprovider`를 붙인다. 웹 계약 테스트는 `OpenMascotAI_Server` 폴더에서, 번역 게이트(`$PY -m pytest scripts/i18n -q`, 44개)는 저장소 루트에서 돌린다.
- 파일은 Edit(바꾸기 전 → 바꾼 뒤를 정확히 맞춰)·Write 도구로, 또는 저장소 밖에 Write로 쓴 `$PY` 패치 스크립트로 고친다. **셸 heredoc으로 코드를 쓰지 않는다** — 이 환경의 셸은 역슬래시를 바꿔 쓴다(`\\` → `\`, 정규식이 깨진다 — 계획 검증 중에도 재현됐다). 이 환경의 Write/Edit는 `\uXXXX` 이스케이프를 풀어 저장한 사고가 있었다 — 새 코드에 `\u`를 쓰지 않고, 이미 `\u0001`·`\u0002`가 든 줄(`js/tabs/monitoring.js` `renderClients` 안 `const sig = …` 줄, `js/i18n.js`의 `keyOf`)은 old_string에 넣지 않는다(아래 편집은 모두 그 줄을 피한다 — 그래서 `renderClients`는 `monitoring.js`에 그대로 둔다). 채움 JSON도 한국어·기호를 글자 그대로 쓴다.
- 웹 JS는 Node 없이 정적 계약 테스트로 지킨다. 새 모듈은 그 파일의 괄호 균형 목록(`test_js_modules_have_balanced_brackets`)에 넣는다 — Task 1~5에 그 Edit가 있고, Task 8이 목록을 `js/` 폴더 훑기로 바꾼다. 상대 import 경로(`test_js_relative_imports_resolve`)와 이름 import(`test_js_named_imports_resolve_to_exports`)도 실제 파일과 대조된다. 커밋 전 자체 점검으로 새로 만들거나 고친 모듈의 문법을 playwright에 딸린 Node로 본다 — `"C:/Users/RPIO_DEV_EX/.conda/envs/ProjectHiyori_Server/Lib/site-packages/playwright/driver/node.exe" --input-type=module --check < 파일.js`(출력 없이 종료 코드 0이면 통과). `node --check 파일.js`는 형식 표시 없는 ES 모듈에서 깨진 파일도 0으로 끝나므로 쓰지 않는다.
- 서버 규칙(`OpenMascotAI_Server/CLAUDE.md` 4번): 웹 JS의 새 한국어 문구는 `t()`로 감싸고, 모듈 최상위 상수로 두는 문구는 `// loc-key`, 화면에 안 보이는 한국어 비교 값은 `// loc-ignore`. 문구를 더하거나 지우는 Task는 커밋 전에 번역 표를 도구로 맞춘다 — 저장소 루트에서 `$PY scripts/i18n/i18n_scan.py sync` → 저장소 밖(스크래치 폴더)에 Write로 채움 JSON → `$PY scripts/i18n/i18n_scan.py fill web <파일>` → `$PY scripts/i18n/i18n_scan.py missing web`이 `[]`. `sync`는 코드에서 사라진 옛 문구를 표에서 지운다(− 숫자). 문맥 번역(`t("…", { ctx: "…" })`)이 있으면 채움 파일을 `[{"ko", "ctx", "en"}]` 목록 모양으로 쓴다(Task 5).
- 용어(공통 설계 §5-1): 대화 모델·캐릭터 말투(LoRA)·목소리·음성 인식·감정 분석·그래픽카드(메모리)·캐릭터 앱·서버·관리 패널·다시 시작. 탭 이름: 홈·캐릭터·기억·대화 모델·목소리·듣기·다운로드·기기 연결·데이터·업데이트·정보·기록·진단(영어 Home·Character·Memory·Chat model·Voice & listening·Downloads·Devices·Data·Update(s)·About·Logs & diagnostics). 관리 패널 말투는 합니다체. 사이드바 스위치 영어 이름은 "Show advanced".
- 홈의 DOM id는 탭 id(`monitoring`)를 따라 `mon-` 접두사를 쓴다 — 남기는 옛 id(`mon-startstop`·`mon-restart`·`mon-db-error*`·`mon-diag-copy`·`mon-diag-bundle`·`mon-autostart-*`·`mon-setup`·`mon-clients*`)는 다른 코드·테스트·CSS가 쓰므로 그대로, 새 요소도 `mon-`(예: `mon-status-*`·`mon-part-*`·`mon-problem-*`·`mon-step-*`·`mon-gpu-mem-*`). '기록·진단'으로 옮기는 표시등은 id 그대로(`lamp-*`·`st-*`), 실행 정보 줄만 `logs-runtime`.
- 브라우저 기본 창(`confirm`)은 이 단계에서 그대로 둔다 — 패널 안 창으로 바꾸는 것은 6단계(스펙 §5-1). [시작] 확인 창은 문구만 새 이름으로 바꾼다.
- CPU 사용을 낮게(이 PC의 멈춤 이력): Task마다 웹 계약 테스트·번역 게이트만, 관리 서버 하나·헤드리스 브라우저 하나씩. 서버 테스트 전체는 Task 8 커밋 뒤 한 번만(선택).
- Expected의 테스트 수는 계획을 검증한 값이다(`389ad864` 웹 계약 111개 → Task마다 +1 → Task 7 뒤 118개, 번역 게이트 44개). 다른 작업이 같은 파일에 테스트를 더했으면 `passed` 수만 다를 수 있다 — `failed` 수와 실패하는 테스트가 같으면 된다.
- 추적하지 않는 `result.json`(저장소 루트)은 건드리지 않는다. `git add`는 각 Task에 적은 파일만. 푸시하지 않는다.
- 커밋 메시지 끝 줄 `Co-Authored-By:`의 모델 이름(아래 예시는 `Claude Opus 5.5`)은 구현하는 모델의 이름으로 바꿔 쓴다.
- uv 경로: `C:/Users/RPIO_DEV_EX/AppData/Local/Microsoft/WinGet/Packages/astral-sh.uv_Microsoft.Winget.Source_8wekyb3d8bbwe/uv`(PATH에 없으면). 지금 uv가 고르는 최신 playwright(1.64)는 이 PC에 깔린 크로미움(빌드 1243)과 맞지 않아 실행이 실패한다 — `--offline --with "playwright==1.63.0"`으로 고정한다(Task 8).
- 실제 관리 패널(`openmascotai.py`)은 3990~4009 포트를 쓴다 — 확인용 관리 서버는 3980에 띄우고(Task 8), 끌 때는 그 프로세스만 끈다(수집기가 실제 패널에 붙으면 `POST /api/ui/dirty`로 미적용 표시를 지운다).

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `OpenMascotAI_Server/Ui/web/js/gpu_meter.js` (새) | 그래픽카드 줄 그리기 공용 — `createGpuMeter(body, opts)`가 그리는 함수를 돌려준다(자리·id 접두사·구성 서명을 meter마다) |
| `OpenMascotAI_Server/Ui/web/js/usage_summary.js` (새) | 외부 서비스 사용량 조회(`fetchUsage`)·요약(`costSummary`)·금액 글(`usdText`) |
| `OpenMascotAI_Server/Ui/web/js/goto.js` (새) | 탭 모듈의 바로 가기(`goTab` → `oma:go-tab`)·버튼 이름(`goLabel`)·고급 필요 판정(`needsAdvanced`) |
| `OpenMascotAI_Server/Ui/web/js/details.js` (새) | '▸ 자세히' 접힘 상자(`moreHtml`·`fillMore`, `data-detail`) |
| `OpenMascotAI_Server/Ui/web/js/essentials.js` (새) | 필수 파일 키 → 쉬운 이름(스펙 §4-3) |
| `OpenMascotAI_Server/Ui/web/js/client_screens.js` (새) | 관리 패널 문구가 가리키는 캐릭터 앱 화면 이름(스펙 §11) |
| `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/status_card.js` (새) | 상태 카드 — 큰 문장·점 색·주 버튼·[다시 시작]·부품 줄·정보 줄 |
| `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/resources.js` (새) | 상태 카드 자원 줄 — 그래픽카드 메모리·외부 서비스 요금 |
| `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/problem_card.js` (새) | '문제' 카드 — `status.diagnosis` |
| `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/setup_card.js` (새) | '처음 설정' 여섯 단계·"처음 설정 다시 보기" |
| `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/diag_copy.js` (새) | 진단 정보 복사 글·`[진단]` 줄 모으기(`monitoring.js`에서 옮김) |
| `OpenMascotAI_Server/Ui/web/js/tabs/logs/server_state.js` (새) | '기록·진단' '서버 상태' 카드 — 표시등 6개·실행 백엔드·실행 정보 줄(홈에서 옮김) |
| `OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js` | 홈 조립·상태 보관·서버 호출·저장값 읽기(`applyConfig`) — 표시등·버튼 사양·시작하기 카드·최근 진단·진단 정보 글을 내보낸다 |
| `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/panel_prefs.js` | '켜는 방법' 카드(`cardHtml`) |
| `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/diag_bundle.js` | 주석(버튼 자리) |
| `OpenMascotAI_Server/Ui/web/js/tabs/logs.js` | '서버 상태' 카드를 맨 위에 |
| `OpenMascotAI_Server/Ui/web/js/tabs/logs/usage.js` | GPU 카드는 `gpu_meter.js`, 조회는 `usage_summary.js` |
| `OpenMascotAI_Server/Ui/web/js/service_state.js` | 쉬운 상태어 `plainState`(꺼짐·켜는 중·준비됨·문제 있음·사용 안 함) |
| `OpenMascotAI_Server/Ui/web/js/client_list.js` | 기기 종류 '글래스' → '안경' |
| `OpenMascotAI_Server/Ui/web/js/main.js` | `oma:go-tab` 처리, 재시작 안내 문구 |
| `OpenMascotAI_Server/Ui/web/js/notice.js` | 기본 보기에서는 글을 눌러도 이동하지 않음(누를 수 있는 모양 `.linked`) |
| `OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js` | 재시작 안내 문구 |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js`·`llm/gpu.js`·`llm.js`·`llm/api_view.js`·`llm/model_select.js`·`memory.js` | 결과 안내를 사이드바 알림으로(Task 7 — 문구는 그대로) |
| `OpenMascotAI_Server/Ui/web/js/gpu_util.js` | 주석(호출처) |
| `OpenMascotAI_Server/Ui/web/index.html` | 주석(결과 알림) |
| `OpenMascotAI_Server/Ui/web/css/style.css` | 상태 카드·'문제' 카드·'▸ 자세히'·'처음 설정' 단계·'바로 저장' 표시·결과 알림 모양 |
| `OpenMascotAI_Server/Ui/web/i18n/en.json` | 새 문구 영어(도구가 고친다) |
| `OpenMascotAI_Server/Core/manager/routes/usage.py`·`tests/manager/test_routes_usage.py` | 주석만(호출자) |
| `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` | 새 계약 테스트 7개 + 옮긴 구조에 맞춘 기존 테스트, 괄호 균형은 폴더 훑기(Task 8) |
| `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` | 웹 홈 모듈 문구 금지어 게이트(Task 8) |

홈의 위에서부터 순서(끝난 뒤): (부팅 실패 카드 — `main.js`) · DB 오류 카드(오류일 때만) · '처음 설정'(①~③이 덜 됐을 때·다시 열었을 때) · 상태 카드(큰 문장·버튼 / 부품 줄 / 정보 줄 / 연결된 캐릭터 앱 / 그래픽카드 메모리 / 외부 서비스 요금) · '문제' 카드(진단이 있을 때만) · '켜는 방법' · "처음 설정 다시 보기"(카드가 접혀 있을 때만).

---

### Task 1: 공용 도우미 두 개 — 그래픽카드 줄(`gpu_meter.js`)·외부 서비스 사용량 조회(`usage_summary.js`)

홈 상태 카드가 '기록·진단' 탭과 같은 그래픽카드 줄·사용량 조회를 쓰게 된다(Task 4). 지금 `tabs/logs/usage.js`의 그리기는 고정 id·모듈 상태 하나라 두 곳에 못 그리고(2단계 최종 검토), 탭 모듈끼리는 import하지 않는다 — 줄 그리기를 meter(부르는 쪽마다 하나 — 자리·id 접두사·구성 서명을 따로 가진다)로, 사용량 조회·요약을 공용 모듈로 뺀다. '기록·진단' 탭 카드는 새 도우미를 쓰고, 화면은 바뀌지 않는다(id `mon-gpu-*`·문구 그대로).

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/gpu_meter.js`
- Create: `OpenMascotAI_Server/Ui/web/js/usage_summary.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/logs/usage.js` (머리 주석·import, GPU 카드를 meter로, 조회를 `fetchUsage`로)
- Modify: `OpenMascotAI_Server/Ui/web/js/gpu_util.js` (주석 — 호출처)
- Modify: `OpenMascotAI_Server/Core/manager/routes/usage.py`, `OpenMascotAI_Server/tests/manager/test_routes_usage.py` (낡은 주석 — 호출자는 이제 monitoring.js가 아니다)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구).

```python


def test_shared_gpu_meter_and_usage_summary_helpers():
    """홈 단계(스펙 2026-10-13 control-panel-ui §3-1) 준비 — 그래픽카드 줄과 외부 서비스 사용량 조회를 탭 밖 공용 모듈로 뺀다.
    '기록·진단' 탭 카드와 홈 상태 카드가 같은 규칙으로 그린다 — meter마다 그릴 자리·id 접두사·구성 서명을 따로 가진다(고정 id·
    모듈 상태 하나로는 두 곳에 못 그린다 — 2단계 최종 검토). 이름·조회 실패 사유는 textContent로만."""
    meter = _read("gpu_meter.js")
    assert "export function createGpuMeter(body, opts)" in meter
    update = _fn_body(meter, "export function createGpuMeter(")
    for needle in ("listSignature(list)", "opts.idPrefix", "usagePercent(info)", "opts.text(info)", "gpu_load", '"—"',
                   "buildRows("):
        assert needle in update, f"createGpuMeter: {needle} 누락"
    rows = _fn_body(meter, "function buildRows(")
    assert "opts.empty(error)" in rows and "name.dataset.userText" in rows and "textContent" in rows
    assert not re.search(r"innerHTML|insertAdjacentHTML|outerHTML", meter), "GPU 이름은 드라이버 값 — textContent로만"
    summary = _read("usage_summary.js")
    for needle in ("export function fetchUsage(range)", "/api/usage?range=", "export function costSummary(data)",
                   "export function usdText(usd)", 't("$0.01 미만")'):
        assert needle in summary, f"usage_summary.js: {needle} 누락"
    for rel in ("gpu_meter.js", "usage_summary.js"):
        assert 'from "./tabs/' not in _read(rel), f"{rel}는 탭 모듈을 import하지 않는다"
    usage = _read("tabs/logs/usage.js")
    assert re.search(r'createGpuMeter\(document\.getElementById\("mon-gpu-body"\), \{\s*idPrefix: "mon-gpu", load: true', usage)
    assert "fetchUsage(usageRange)" in usage and "api.get(" not in usage
    for gone in ("function buildGpuRows(", "let gpuSig"):
        assert gone not in usage, f"logs/usage.js에 {gone} 잔존 — gpu_meter.js로 옮겼다"
```

같은 파일의 기존 테스트 둘을 새 자리에 맞춘다. `test_phase3_usage_ui_contracts` — 사용량 조회 경로는 이제 공용 모듈에 있다:

바꾸기 전:
```python
    for needle in ("mon-usage", "/api/usage", "mon-usage-guard", "data-range", 'provider_mode === "api"',
```
바꾼 뒤:
```python
    for needle in ("mon-usage", "fetchUsage(usageRange)", "mon-usage-guard", "data-range", 'provider_mode === "api"',
```

`test_monitoring_shows_gpu_load_clients_model_and_pinned_diagnosis` — 부하 칸은 공용 meter가 그린다:

바꾸기 전:
```python
    tick = _fn_body(usage, "function onGpuTick(")
    assert "gpu_load" in tick and "mon-gpu-load-" in tick and '"—"' in tick
```
바꾼 뒤:
```python
    meter = _fn_body(_read("gpu_meter.js"), "export function createGpuMeter(")  # 줄 그리기는 공용 gpu_meter.js(홈 단계)
    assert "gpu_load" in meter and "-load-${i}" in meter and '"—"' in meter
    assert 'idPrefix: "mon-gpu", load: true' in usage
```

`test_gpu_selection_slots_follow_actual_gpu_count` — 구성 서명 규칙은 이제 공용 meter가 쓴다:

바꾸기 전:
```python
    # GPU 사용량 카드('기록·진단' 탭 — 2단계에서 모니터링에서 옮김)도 같은 서명 규칙을 쓴다
    assert "listSignature(" in _read("tabs/logs/usage.js")
```
바꾼 뒤:
```python
    # GPU 줄 공용 도우미(gpu_meter.js — '기록·진단' 탭 GPU 사용량 카드·홈 그래픽카드 메모리 줄)도 같은 서명 규칙을 쓴다
    assert "listSignature(" in _read("gpu_meter.js") and "createGpuMeter(" in _read("tabs/logs/usage.js")
```

괄호 균형 목록에 새 모듈 둘을 넣는다.

바꾸기 전:
```python
                "clipboard.js", "client_list.js",
```
바꾼 뒤:
```python
                "clipboard.js", "client_list.js", "gpu_meter.js", "usage_summary.js",
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider -k "shared_gpu_meter or phase3_usage or pinned_diagnosis or gpu_selection_slots or balanced_brackets"`
Expected: FAIL — `5 failed`(새 모듈 파일이 없다 — `FileNotFoundError`, `fetchUsage(usageRange)` 없음)

- [ ] **Step 3: `gpu_meter.js` 만들기**

`OpenMascotAI_Server/Ui/web/js/gpu_meter.js`를 Write 도구로 만든다.

```javascript
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/gpu_meter.js
// 그래픽카드 줄 그리기 공용(스펙 2026-10-13 control-panel-ui §3-1·§4-9) — 실제로 있는 카드마다 한 줄(이름·오른쪽 글·막대, 고르면 부하).
// '기록·진단' 탭 GPU 사용량 카드(tabs/logs/usage.js — 사용률·MB·부하)와 홈 상태 카드의 그래픽카드 메모리 줄(tabs/monitoring/
// resources.js — GB, 부하 없음)이 함께 쓴다. 부르는 곳마다 meter를 하나씩 만든다 — 그릴 자리·id 접두사·구성 서명(구성이 바뀐 틱에만
// 행을 다시 만든다 — gpu_util.listSignature)을 meter가 따로 가진다(고정 id·모듈 상태 하나로는 두 곳에 못 그린다).
// GPU 이름·조회 실패 사유는 드라이버 값이라 textContent로만 넣는다. 탭 모듈을 import하지 않는다.
// EN: Shared per-GPU rows (name, text, bar, optional load) for the logs tab's GPU usage card and the home's graphics-memory
//     lines. Each caller owns one meter (its container, id prefix and rebuild signature).
// ──────────────────────────────────────────────────────────────────────────────
import { gpuLabel, listSignature, usagePercent } from "./gpu_util.js";
import { t, tMsg } from "./i18n.js";

/**
 * GPU 줄 묶음 하나를 만들고 그리는 함수 update(payload)를 돌려준다 — payload는 ws "gpu"·/api/state.gpu({list, error, error_i18n}).
 * body = 줄을 그릴 요소. opts:
 *   idPrefix — 줄 요소 id 앞부분(`${idPrefix}-bar-${i}`·`-pct-${i}`·`-load-${i}`)
 *   text(info) — 줄 오른쪽 글(사용량 표기)          label(info) — 이름 칸 글(없으면 gpu_util.gpuLabel — "이름 (용량MB)")
 *   load — 부하 칸을 둔다                          userText — 이름 칸에 data-user-text(기본 화면 글 검사에서 뺀다, 스펙 §9-1)
 *   empty(error) — 카드가 하나도 없을 때의 글(error = 조회 실패 사유, 없으면 "")
 * 1초마다 DOM을 통째로 새로 만들면 막대가 깜빡인다 — 구성이 바뀐 틱에만 행을 다시 짓고 평소엔 막대·글만 바꾼다.
 */
export function createGpuMeter(body, opts) {
  let sig = null;              // 지금 그려진 구성의 서명 — null은 아직 그리지 않음
  return function update(payload) {
    if (!body) return;
    const list = (payload && Array.isArray(payload.list)) ? payload.list : [];
    const error = tMsg(payload, "error") || "";      // 그래픽카드 조회 실패 사유(error_i18n)
    const next = list.length ? listSignature(list) : `none:${error}`;
    if (next !== sig) {
      sig = next;
      buildRows(body, list, error, opts);
    }
    list.forEach((info, i) => {
      const bar = document.getElementById(`${opts.idPrefix}-bar-${i}`);
      const text = document.getElementById(`${opts.idPrefix}-pct-${i}`);
      if (!bar || !text) return;
      const value = usagePercent(info);
      bar.value = value === null ? 0 : value;        // 사용량을 모르면 빈 막대
      text.textContent = opts.text(info);
      const load = document.getElementById(`${opts.idPrefix}-load-${i}`);
      if (load) {
        const v = info.gpu_load;                     // 0~100, 잴 수 없는 카드·플랫폼은 null이라 "—"(보고서 U20)
        load.textContent = t("부하 {0}", v === null || v === undefined ? "—" : `${Math.round(v)}%`);
      }
    });
  };
}

/** 줄을 새로 만든다 — 카드가 없으면 opts.empty(error) 글 한 줄만. */
function buildRows(body, list, error, opts) {
  body.replaceChildren();
  if (!list.length) {
    const msg = document.createElement("div");
    msg.className = "muted";
    msg.textContent = opts.empty(error);
    body.appendChild(msg);
    return;
  }
  list.forEach((info, i) => {
    const row = document.createElement("div");
    row.className = "gpu-usage";
    const head = document.createElement("div");
    head.className = "row";
    const name = document.createElement("span");
    name.className = "grow";
    if (opts.userText) name.dataset.userText = "";
    name.textContent = opts.label ? opts.label(info) : gpuLabel(info);
    head.append(name);
    if (opts.load) {
      const load = document.createElement("span");
      load.className = "muted";
      load.id = `${opts.idPrefix}-load-${i}`;
      head.append(load);
    }
    const text = document.createElement("span");
    text.className = "muted";
    text.id = `${opts.idPrefix}-pct-${i}`;
    head.append(text);
    const bar = document.createElement("progress");
    bar.id = `${opts.idPrefix}-bar-${i}`;
    bar.max = 100;
    bar.value = 0;
    row.append(head, bar);
    body.appendChild(row);
  });
}
```

- [ ] **Step 4: `usage_summary.js` 만들기**

`OpenMascotAI_Server/Ui/web/js/usage_summary.js`를 Write 도구로 만든다.

```javascript
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/usage_summary.js
// 외부 서비스(API) 사용량 조회·요약 공용(스펙 2026-10-13 control-panel-ui §3-1·§4-9) — GET /api/usage?range=today|month.
// '기록·진단' 탭 API 사용량 표(tabs/logs/usage.js)와 홈 상태 카드의 "오늘 약 $… · 이번 달 약 $…" 한 줄(tabs/monitoring/resources.js)이
// 같은 조회를 쓴다. 금액은 서버가 단가로 추정한 값(cost.estimated_usd) — 단가가 없으면 null이라 부르는 쪽이 호출 횟수를 보인다.
// 탭 모듈을 import하지 않는다.
// EN: Shared API-usage fetch and summary (estimated USD or call counts) for the logs tab's usage table and the home's cost line.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "./api.js";
import { t } from "./i18n.js";

/** GET /api/usage — range는 "today" 또는 "month"(그 밖이면 today). Promise<응답 JSON>(실패는 api.js 오류를 그대로 던진다). */
export function fetchUsage(range) {
  return api.get(`/api/usage?range=${range === "month" ? "month" : "today"}`);
}

/**
 * 응답 하나의 요약 — {usd: 추정 금액(달러, 모르면 null), calls: 호출 수}. 서버는 기록이 없으면 금액을 null로 주므로, 입력·출력 단가가
 * 둘 다 있고 호출이 0번이면 0달러로 본다(단가가 없으면 null 그대로 — 부르는 쪽이 호출 횟수를 보인다).
 */
export function costSummary(data) {
  const totals = (data && data.totals) || {};
  const cost = (data && data.cost) || {};
  const calls = Number(totals.calls || 0);
  const priced = Number(cost.input_per_m) > 0 && Number(cost.output_per_m) > 0;
  let usd = cost.estimated_usd === null || cost.estimated_usd === undefined ? null : Number(cost.estimated_usd);
  if (usd === null && priced && calls === 0) usd = 0;
  return { usd, calls };
}

/** 금액 한 칸(번역됨) — 0이면 "$0", 1센트 미만이면 "$0.01 미만", 그 밖은 "약 $1.23"(추정이라 '약'을 붙인다). */
export function usdText(usd) {
  if (usd === 0) return "$0";
  if (usd < 0.01) return t("$0.01 미만");
  return t("약 {0}", `$${usd.toFixed(2)}`);
}
```

- [ ] **Step 5: '기록·진단' 사용량 카드가 새 도우미를 쓰게 하기**

`OpenMascotAI_Server/Ui/web/js/tabs/logs/usage.js`를 Edit 도구로 고친다. 머리 주석·import:

바꾸기 전:
```javascript
//   · GPU 사용량 — 실제로 있는 GPU만 한 줄씩(이름·부하 %·사용량·막대). ws "gpu"(1초)와 /api/state 스냅샷으로 그리고, 목록 구성이
//     바뀐 틱에만 행을 다시 만든다(gpu_util.listSignature — 선택 슬롯 세 탭과 같은 규칙).
//   · API 사용량(3차 스펙 §2-2) — 저장 모드가 API일 때만 보인다(ws "status".provider_mode). GET /api/usage?range=today|month를
//     이 탭이 보이는 동안(창이 가려지면 쉰다 — logsShown) 30초마다·API 모드가 된 순간·이 탭을 열 때·범위 토글에 다시 읽고,
//     늦게 온 옛 응답은 버린다. 다른 탭을 보는 동안은 조회하지 않는다(탭을 열 때 바로 새로 읽는다).
```
바꾼 뒤:
```javascript
//   · GPU 사용량 — 실제로 있는 GPU만 한 줄씩(이름·부하 %·사용량·막대). ws "gpu"(1초)와 /api/state 스냅샷으로 그린다 — 줄 그리기는
//     공용 gpu_meter.js(홈 상태 카드의 그래픽카드 메모리 줄도 같은 도우미 — 목록 구성이 바뀐 틱에만 행을 다시 만든다).
//   · API 사용량(3차 스펙 §2-2) — 저장 모드가 API일 때만 보인다(ws "status".provider_mode). 공용 usage_summary.fetchUsage
//     (GET /api/usage?range=today|month — 홈 요금 줄과 같은 조회)로 이 탭이 보이는 동안(창이 가려지면 쉰다 — logsShown) 30초마다·
//     API 모드가 된 순간·이 탭을 열 때·범위 토글에 다시 읽고, 늦게 온 옛 응답은 버린다. 다른 탭을 보는 동안은 조회하지 않는다.
```

바꾸기 전:
```javascript
import { api } from "../../api.js";
import { on } from "../../ws.js";
import { gpuLabel, listSignature, usagePercent, usageText } from "../../gpu_util.js";
import { t, tErr, tMsg } from "../../i18n.js";
```
바꾼 뒤:
```javascript
import { on } from "../../ws.js";
import { createGpuMeter } from "../../gpu_meter.js";
import { usageText } from "../../gpu_util.js";
import { fetchUsage } from "../../usage_summary.js";
import { t, tErr } from "../../i18n.js";
```

`init` 맨 앞에서 이 카드의 meter를 만든다(id·문구는 예전 그대로):

바꾸기 전:
```javascript
export function init(state) {
  for (const btn of document.querySelectorAll("#mon-usage-range button")) {
```
바꾼 뒤:
```javascript
export function init(state) {
  gpuMeter = createGpuMeter(document.getElementById("mon-gpu-body"), {
    idPrefix: "mon-gpu", load: true, text: usageText,
    empty: (error) => (error ? t("GPU 감지 실패 — {0}", error) : t("GPU 감지 실패")),
  });
  for (const btn of document.querySelectorAll("#mon-usage-range button")) {
```

GPU 카드 구역(`// ── GPU 사용량 카드` 줄부터 `buildGpuRows` 끝까지)을 meter 호출로 바꾼다:

바꾸기 전:
```javascript
// ── GPU 사용량 카드 ──────────────────────────────────────────────────────────
// 실제로 있는 GPU만 한 줄씩 그린다(선택 슬롯 세 탭도 2026-09-11부터 같은 방식).
// 표기 규칙(usageText)·목록 서명(listSignature)은 gpu_util이 소유한다.
let gpuSig = "";     // 지금 그려진 GPU 구성의 서명 — 바뀔 때만 행을 다시 만든다

// ws "gpu" 이벤트(1초 주기) + init의 state.gpu
/** ws "gpu" 핸들러(1초) — 구성 서명이 바뀌면 행을 다시 짓고, 평소엔 막대·문구만 갱신한다. */
function onGpuTick(payload) {
  const body = document.getElementById("mon-gpu-body");
  if (!body) return;
  const list = (payload && payload.list) || [];
  const error = tMsg(payload, "error") || "";      // Vulkan 조회 실패 사유(error_i18n)

  // 1초마다 DOM을 통째로 새로 만들면 progress가 매 틱 깜빡인다 — 구성이 바뀐
  // 틱에서만 행을 다시 짓고, 평소에는 막대 값과 문구만 갱신한다.
  const sig = list.length ? listSignature(list) : `none:${error}`;
  if (sig !== gpuSig) {
    gpuSig = sig;
    buildGpuRows(body, list, error);
  }

  list.forEach((info, i) => {
    const bar = document.getElementById(`mon-gpu-bar-${i}`);
    const pct = document.getElementById(`mon-gpu-pct-${i}`);
    if (!bar || !pct) return;
    const value = usagePercent(info);
    bar.value = value === null ? 0 : value;    // 사용량 미지원이면 빈 막대
    pct.textContent = usageText(info);
    // 부하(보고서 U20) — gpu_load(0~100), 측정할 수 없는 GPU·플랫폼은 null이라 "—"
    const load = document.getElementById(`mon-gpu-load-${i}`);
    if (load) {
      const v = info.gpu_load;
      load.textContent = t("부하 {0}", v === null || v === undefined ? "—" : `${Math.round(v)}%`);
    }
  });
}

// GPU 이름/오류 문구는 드라이버가 주는 값이라 textContent로만 넣는다(HTML 주입 차단).
/** GPU 사용량 카드의 행(이름·비율·progress)을 새로 만든다. 목록이 비면 사유 문구만. */
function buildGpuRows(body, list, error) {
  body.replaceChildren();
  if (!list.length) {
    // GPU가 없는 것과 Vulkan 조회가 실패한 것을 사유로 구분해 보여준다
    const msg = document.createElement("div");
    msg.className = "muted";
    msg.textContent = error ? t("GPU 감지 실패 — {0}", error) : t("GPU 감지 실패");
    body.appendChild(msg);
    return;
  }
  list.forEach((info, i) => {
    const row = document.createElement("div");
    row.className = "gpu-usage";

    const head = document.createElement("div");
    head.className = "row";
    const name = document.createElement("span");
    name.className = "grow";
    name.textContent = gpuLabel(info);         // 이름 (용량MB) + 내장 그래픽이면 "(내장)"
    const load = document.createElement("span");
    load.className = "muted";
    load.id = `mon-gpu-load-${i}`;
    const pct = document.createElement("span");
    pct.className = "muted";
    pct.id = `mon-gpu-pct-${i}`;
    head.append(name, load, pct);

    const bar = document.createElement("progress");
    bar.id = `mon-gpu-bar-${i}`;
    bar.max = 100;
    bar.value = 0;

    row.append(head, bar);
    body.appendChild(row);
  });
}
```
바꾼 뒤:
```javascript
// ── GPU 사용량 카드 ──────────────────────────────────────────────────────────
// 실제로 있는 GPU만 한 줄씩 그린다 — 줄 그리기·구성 서명은 공용 gpu_meter.js, 표기 규칙(usageText)은 gpu_util. 이름·사유는 textContent로만.
let gpuMeter = null;   // 이 카드의 meter(init이 만든다 — 홈 상태 카드는 자기 meter를 따로 가진다)

/** ws "gpu" 핸들러(1초) + init의 state.gpu — meter가 구성이 바뀐 틱에만 행을 다시 짓고 평소엔 막대·글만 바꾼다. */
function onGpuTick(payload) {
  if (gpuMeter) gpuMeter(payload);
}
```

사용량 조회를 공용 도우미로:

바꾸기 전:
```javascript
    data = await api.get(`/api/usage?range=${usageRange}`);
```
바꾼 뒤:
```javascript
    data = await fetchUsage(usageRange);
```

- [ ] **Step 6: 낡은 주석 고치기**

`OpenMascotAI_Server/Ui/web/js/gpu_util.js`(Edit 도구) — 호출처:

바꾸기 전:
```javascript
// 호출처: tabs/llm/gpu.js · tabs/ttsfilter/aux_gpu.js · tabs/asr.js(선택 슬롯) · tabs/logs/usage.js(GPU 카드) · tabs/monitoring.js(진단 정보).
```
바꾼 뒤:
```javascript
// 호출처: tabs/llm/gpu.js · tabs/ttsfilter/aux_gpu.js · tabs/asr.js(선택 슬롯) · gpu_meter.js('기록·진단' GPU 카드·홈 그래픽카드 메모리 줄)
//         · tabs/logs/usage.js(GPU 카드 표기) · tabs/monitoring.js(진단 정보).
```

바꾸기 전:
```javascript
// 선택 슬롯(LLM·TTS/감정·음성인식)과 '기록·진단' 탭 GPU 사용량 카드(tabs/logs/usage.js)가 같은 표기를 쓴다. GPU 이름은 드라이버 문자열 —
```
바꾼 뒤:
```javascript
// 선택 슬롯(LLM·TTS/감정·음성인식)과 GPU 줄(gpu_meter.js — '기록·진단' 탭 GPU 사용량 카드)이 같은 표기를 쓴다. GPU 이름은 드라이버 문자열 —
```

바꾸기 전:
```javascript
// 선택 슬롯(LLM/TTS·필터/음성인식)과 '기록·진단' 탭 GPU 사용량 카드(tabs/logs/usage.js)가 "구성이 바뀐 틱에만 행을 다시 만든다"의
```
바꾼 뒤:
```javascript
// 선택 슬롯(LLM/TTS·필터/음성인식)과 GPU 줄(gpu_meter.js — '기록·진단' 탭 카드·홈 그래픽카드 메모리 줄)이 "구성이 바뀐 틱에만 행을 다시 만든다"의
```

`OpenMascotAI_Server/Core/manager/routes/usage.py`(Edit 도구):

바꾸기 전:
```python
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 호출자는 웹 모니터링 탭 사용량 카드(monitoring.js).
```
바꾼 뒤:
```python
# 진입점: routes/__init__.py ALL_BUILDERS → app.py가 마운트. 호출자는 웹 공용 조회 usage_summary.js — '기록·진단' 탭 사용량 표
# (tabs/logs/usage.js)와 홈 상태 카드의 요금 한 줄(tabs/monitoring/resources.js).
```

바꾸기 전:
```python
            # 사유만 보낸다 — 웹 monitoring.js가 "사용량 조회 실패: {0}"를 앞에 붙인다(접두어 중복 방지)
```
바꾼 뒤:
```python
            # 사유만 보낸다 — 웹 '기록·진단' 탭(tabs/logs/usage.js)이 "사용량 조회 실패: {0}"를 앞에 붙인다(접두어 중복 방지)
```

`OpenMascotAI_Server/tests/manager/test_routes_usage.py`(Edit 도구):

바꾸기 전:
```python
    """DB 오류 500 — detail은 사유만. "사용량 조회 실패: " 접두어는 웹 monitoring.js가 붙인다(중복 방지)."""
```
바꾼 뒤:
```python
    """DB 오류 500 — detail은 사유만. "사용량 조회 실패: " 접두어는 웹 '기록·진단' 탭(tabs/logs/usage.js)이 붙인다(중복 방지)."""
```

- [ ] **Step 7: 번역 표에 새 문구 영어 넣기**

새 한국어 문구는 `usage_summary.js`의 하나다("약 {0}"은 이미 표에 있다 — "about {0}". GPU 줄 문구는 옮기기만 했다).

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_home_task1.json`을 Write 도구로 만든다.

```json
{
  "$0.01 미만": "under $0.01"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 8: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — `112 passed`

Run: `$PY -m pytest tests/manager/test_routes_usage.py -q -p no:cacheprovider`
Expected: PASS(주석만 바뀌었다)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): `"C:/Users/RPIO_DEV_EX/.conda/envs/ProjectHiyori_Server/Lib/site-packages/playwright/driver/node.exe" --input-type=module --check < OpenMascotAI_Server/Ui/web/js/gpu_meter.js`(`usage_summary.js`·`tabs/logs/usage.js`도) — 출력 없이 종료 코드 0.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/gpu_meter.js OpenMascotAI_Server/Ui/web/js/usage_summary.js OpenMascotAI_Server/Ui/web/js/tabs/logs/usage.js OpenMascotAI_Server/Ui/web/js/gpu_util.js OpenMascotAI_Server/Core/manager/routes/usage.py OpenMascotAI_Server/tests/manager/test_routes_usage.py OpenMascotAI_Server/tests/manager/test_web_ui_static.py OpenMascotAI_Server/Ui/web/i18n/en.json
git commit -m "refactor(web): 그래픽카드 줄(gpu_meter.js)·외부 서비스 사용량 조회(usage_summary.js)를 공용 도우미로 — '기록·진단' 사용량 카드가 쓰게(홈 상태 카드 준비)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```


### Task 2: 홈 '문제' 카드 — 구조화된 진단(`status.diagnosis`)·바로 가기(`goto.js`)·'▸ 자세히'(`details.js`)·진단 정보 복사 옮기기

로그의 `[진단]` 원인·해결 두 줄을 베끼던 '최근 진단' 카드를, 감독자 상태 스냅샷의 구조화된 진단(3a — `code`·`summary`·`advice`·`detail`·`evidence`·`action`·`seq`)을 그리는 '문제' 카드로 바꾼다(스펙 §3-3). 원인·해결은 쉬운 말, 바로 가기 버튼은 `action`(탭이면 새 공용 모듈 `js/goto.js`가 window 이벤트 `oma:go-tab`을 쏘고 `main.js`가 연다 — 고급 전용 탭이나 고급 칸이면 '고급 설정 보기'를 먼저 켠다), 설명서면 새 창 링크. [진단 정보 복사]·[진단 묶음 저장]은 이 카드로 옮기고(id 그대로), [닫기]는 보고 번호(`seq`)를 메모리에만 기억한다. 맨 아래 '▸ 자세히'(새 공용 모듈 `js/details.js` — `data-detail`이라 기본 화면 글 검사가 건너뛴다)에 기술 안내·근거 줄. 진단 정보 글을 만드는 코드는 `tabs/monitoring/diag_copy.js`로 옮기며 지금 진단(코드·원인·해결·자세히)·대화 모델 판정 원문(`model.tech`)·데이터 파일 원문(`db_error_tech`)을 더한다(3b 후속). 진단이 없으면 기본 화면에는 진단 두 버튼이 없다 — 스펙 §2 표대로 '기록·진단'(고급)에 늘 있다.

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/goto.js`
- Create: `OpenMascotAI_Server/Ui/web/js/details.js`
- Create: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/problem_card.js`
- Create: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/diag_copy.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (`oma:go-tab` 처리)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js` ('최근 진단' 카드·진단 줄 모으기·진단 정보 글 삭제, '문제' 카드, `goTab`은 goto.js)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/diag_bundle.js` (주석)
- Modify: `OpenMascotAI_Server/Ui/web/js/gpu_util.js` (주석 — 호출처)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` ('최근 진단' 줄 모양 → '문제' 카드·'▸ 자세히')
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구).

```python


def test_home_problem_card_draws_the_structured_diagnosis():
    """홈 '문제' 카드(스펙 2026-10-13 control-panel-ui §3-3·§6-1) — 감독자 상태 스냅샷의 status.diagnosis가 있을 때만 상태 카드 바로
    아래에 뜬다. 원인·해결은 쉬운 말(tMsg summary·advice), 바로 가기는 action(탭이면 goto.js — 고급 전용 탭·고급 칸이면 '고급 설정
    보기'를 먼저 켠다, 설명서면 새 창 링크), [진단 정보 복사]·[진단 묶음 저장]·[닫기](보고 번호 seq를 메모리에만 — 관리 패널을 다시
    켜면 1부터), 맨 아래 '▸ 자세히'(detail·근거). 로그 줄을 베끼던 '최근 진단' 카드는 없앤다. 서버 문구는 textContent로만."""
    from Core.runtime.failure_diagnosis import ACTION_TABS
    card = _read("tabs/monitoring/problem_card.js")
    for needle in ('id="mon-problem" hidden', 'id="mon-diag-copy"', 'id="mon-diag-bundle"', 'id="mon-problem-close"',
                   'moreHtml("mon-problem-more")', 'tMsg(d, "summary")', 'tMsg(d, "advice")', 'tMsg(d, "detail")',
                   "d.evidence", 'a.kind === "tab"', 'a.kind === "doc"', "goLabel(a.target", "goTab(a.target",
                   "docUrl(a.page, language())", "dismissedSeq = current.seq", "d.seq === dismissedSeq", '"oma:view-changed"'):
        assert needle in card, f"problem_card.js: {needle} 누락"
    assert "localStorage" not in card and "sessionStorage" not in card, "[닫기]는 메모리에만(관리 패널을 다시 켜면 seq가 1부터)"
    paint = _fn_body(card, "function paint(")
    assert "innerHTML" not in paint and "textContent" in paint
    goto = _read("goto.js")
    for needle in ('"oma:go-tab"', "export function goTab(", "export function goLabel(", "export function needsAdvanced(",
                   'levelOf(key) === "advanced"', 'btn.dataset.level === "advanced"', "!isAdvanced()",
                   """t("'고급 설정 보기'를 켜고 {0}", base)"""):
        assert needle in goto, f"goto.js: {needle} 누락"
    assert 'from "./tabs/' not in goto, "goto.js는 탭 모듈을 import하지 않는다"
    labels = re.search(r"const GO_LABELS = \{([\s\S]*?)\n\};", goto).group(1)
    assert set(re.findall(r"^\s*([a-z]+):", labels, re.M)) == set(ACTION_TABS), "진단 바로 가기 대상 탭마다 버튼 이름"
    main = _read("main.js")
    start = main.index('window.addEventListener("oma:go-tab"')
    handler = main[start:main.index("\n});", start)]
    assert "if (d.advanced && !view.isAdvanced()) view.setAdvanced(true);" in handler and "d.handled = showTab(d.tab);" in handler
    assert handler.index("view.setAdvanced(true)") < handler.index("showTab(d.tab)"), "고급 전용 탭은 스위치를 켠 뒤에야 보인다"
    det = _read("details.js")
    for needle in ("export function moreHtml(", "export function fillMore(", "data-detail", 't("자세히")', "textContent"):
        assert needle in det, f"details.js: {needle} 누락"
    assert "innerHTML" not in _fn_body(det, "export function fillMore(")
    mon = _read("tabs/monitoring.js")
    assert "problemCard.cardHtml()" in mon and "problemCard.render(s.diagnosis)" in mon and "problemCard.init()" in mon
    for gone in ('id="mon-diag"', "function renderDiagnosis(", "diagPinned", "diagDismissedSig", "function goTab(",
                 "function diagnosticsText("):
        assert gone not in mon, f"monitoring.js에 {gone} 잔존 — '문제' 카드·goto.js·diag_copy.js로 바꿨다"
    assert 'from "../goto.js"' in mon and 'goTab("sql")' in mon
    css = _read_css("style.css")
    for needle in (".card.problem-card", "details.more > summary", "details.more[open] > summary::before"):
        assert needle in css, f"style.css: {needle} 누락"
    assert "#mon-diag " not in css
```

진단 정보 글을 보던 기존 테스트들을 새 자리(`tabs/monitoring/diag_copy.js`·`problem_card.js`)에 맞춘다. `test_log_tools_and_diagnostics_copy_without_secrets` 전체:

바꾸기 전:
```python
def test_log_tools_and_diagnostics_copy_without_secrets():
    """U19: 로그창 [복사]·경고·오류만·세로 크기 조절, [진단 정보 복사](상태 API 값 요약 — API 키·대화 원문 없음)."""
    mon = _read("tabs/monitoring.js")
    logs = _read("tabs/logs.js")                                               # 로그창 도구는 '기록·진단' 탭(2단계)
    for needle in ('id="mon-sys-copy"', 'id="mon-llm-copy"', 'id="mon-sys-problems"', '"only-problems"',
                   'from "../clipboard.js"'):
        assert needle in logs, f"logs.js: {needle} 누락"
    assert 'id="mon-diag-copy"' in mon and 'from "../clipboard.js"' in mon
    clip = _read("clipboard.js")                                                # 클립보드 도우미는 공용 모듈(2단계)
    assert "navigator.clipboard.writeText" in clip and 'document.execCommand("copy")' in clip
    text = _fn_body(mon, "function diagnosticsText(")
    for needle in ("state.version", "state.platform", "port_conflicts", "db_error", "diagLines", "llama_installed_builds"):
        assert needle in text, f"진단 정보에 {needle} 누락"
    for secret in ("API_KEY", "log-llm", "api-key"):
        assert secret not in text, f"진단 정보에 {secret}이(가) 들어가면 안 된다"
    assert 'p.channel === "llm"' in _fn_body(mon, "function trackDiagnosis("), "대화(LLM 채널) 줄은 모으지 않는다"
    copy = _fn_body(mon, "async function copyDiagnostics(")
```
바꾼 뒤:
```python
def test_log_tools_and_diagnostics_copy_without_secrets():
    """U19: 로그창 [복사]·경고·오류만·세로 크기 조절, [진단 정보 복사](상태 API 값 요약 — API 키·대화 원문 없음). 진단 정보 글은
    홈 단계에서 monitoring/diag_copy.js로 옮겼고 지금 진단(status.diagnosis)·판정 원문(model.tech·db_error_tech)을 더한다."""
    card = _read("tabs/monitoring/problem_card.js")                            # 진단 두 버튼은 홈 '문제' 카드(홈 단계)
    dc = _read("tabs/monitoring/diag_copy.js")
    logs = _read("tabs/logs.js")                                               # 로그창 도구는 '기록·진단' 탭(2단계)
    for needle in ('id="mon-sys-copy"', 'id="mon-llm-copy"', 'id="mon-sys-problems"', '"only-problems"',
                   'from "../clipboard.js"'):
        assert needle in logs, f"logs.js: {needle} 누락"
    assert 'id="mon-diag-copy"' in card and 'from "../../clipboard.js"' in dc
    clip = _read("clipboard.js")                                                # 클립보드 도우미는 공용 모듈(2단계)
    assert "navigator.clipboard.writeText" in clip and 'document.execCommand("copy")' in clip
    text = _fn_body(dc, "function diagnosticsText(")
    for needle in ("state.version", "state.platform", "port_conflicts", "db_error", "diagLines", "llama_installed_builds",
                   "s.diagnosis", 'tMsg(d, "summary")', 'tMsg(m, "tech")', 'tMsg(state, "db_error_tech")'):
        assert needle in text, f"진단 정보에 {needle} 누락"
    for secret in ("API_KEY", "log-llm", "api-key"):
        assert secret not in text, f"진단 정보에 {secret}이(가) 들어가면 안 된다"
    assert 'p.channel === "llm"' in _fn_body(dc, "function trackDiagnosis("), "대화(LLM 채널) 줄은 모으지 않는다"
    copy = _fn_body(dc, "export async function copyDiagnostics(")
```

`test_monitoring_shows_gpu_load_clients_model_and_pinned_diagnosis` — 화면에 고정하던 `[진단]` 두 줄은 없어지고, 진단 정보 글에만 모은다:

바꾸기 전:
```python
    diag = _fn_body(mon, "function trackDiagnosis(")
    assert '"[진단] 원인"' in diag and '"[진단] 해결"' in diag
    assert 'id="mon-diag"' in mon and 'on("log", trackDiagnosis)' in mon and 'on("reconnect", resetDiagnosis)' in mon
```
바꾼 뒤:
```python
    dc = _read("tabs/monitoring/diag_copy.js")    # [진단] 줄은 진단 정보 글에만 모은다(홈 단계 — 화면은 구조화된 진단의 '문제' 카드)
    assert '"[진단]"' in _fn_body(dc, "function trackDiagnosis(")
    assert 'on("log", trackDiagnosis)' in dc and 'on("reconnect", resetDiagnosis)' in dc
```

`test_monitoring_lists_connected_clients_under_the_lamps`의 마지막 줄:

바꾸기 전:
```python
    assert "client_list" not in _fn_body(mon, "function diagnosticsText(")      # 진단 정보 복사 글에는 이름·주소가 들어가지 않는다(스펙 §7-2)
```
바꾼 뒤:
```python
    dc = _read("tabs/monitoring/diag_copy.js")                                 # 진단 정보 글은 monitoring/diag_copy.js(홈 단계)
    assert "client_list" not in _fn_body(dc, "function diagnosticsText(")       # 진단 정보 복사 글에는 이름·주소가 들어가지 않는다(스펙 §7-2)
```

`test_diagnostics_copy_masks_user_folder_names`:

바꾸기 전:
```python
    mon = _read("tabs/monitoring.js")
    assert 'from "../redact.js"' in mon
    body = _fn_body(mon, "function diagnosticsText(")
```
바꾼 뒤:
```python
    dc = _read("tabs/monitoring/diag_copy.js")                                 # 진단 정보 글은 monitoring/diag_copy.js(홈 단계)
    assert 'from "../../redact.js"' in dc
    body = _fn_body(dc, "function diagnosticsText(")
```

`test_w3_diagnostics_bundle_previews_before_saving` — 버튼은 '문제' 카드에 있다:

바꾸기 전:
```python
    assert 'id="mon-diag-bundle"' in mon and "diagBundle.openBundlePreview" in mon and "saveBundle" not in mon
```
바꾼 뒤:
```python
    assert 'id="mon-diag-bundle"' in _read("tabs/monitoring/problem_card.js")   # 버튼은 홈 '문제' 카드(홈 단계)
    assert "diagBundle.openBundlePreview" in mon and "saveBundle" not in mon
```

`test_logs_tab_has_diagnostics_usage_and_web_search_test` — 모니터링은 이벤트를 받아 `diag_copy.js`에 넘긴다:

바꾸기 전:
```python
    for needle in ('window.addEventListener("oma:diag-copy"', 'window.addEventListener("oma:diag-bundle"',
                   "copyDiagnostics(e.detail && e.detail.button)", "() => copyDiagnostics()",
                   "async function copyDiagnostics(button)"):
        assert needle in mon, f"monitoring.js: {needle} 누락"
```
바꾼 뒤:
```python
    for needle in ('window.addEventListener("oma:diag-copy"', 'window.addEventListener("oma:diag-bundle"',
                   "diagCopy.copyDiagnostics(e.detail && e.detail.button)", "() => diagCopy.copyDiagnostics()"):
        assert needle in mon, f"monitoring.js: {needle} 누락"
```

바꾸기 전:
```python
    # 누른 버튼의 잠금은 성공·실패 모두 끝에 푼다(finally)
    assert re.search(r"finally\s*\{\s*btn\.disabled = false;\s*\}", _fn_body(mon, "async function copyDiagnostics("))
```
바꾼 뒤:
```python
    # 누른 버튼의 잠금은 성공·실패 모두 끝에 푼다(finally) — 진단 정보 글은 monitoring/diag_copy.js(홈 단계), 버튼이 없어도 죽지 않는다
    copy = _fn_body(_read("tabs/monitoring/diag_copy.js"), "export async function copyDiagnostics(")
    assert 'button || document.getElementById("mon-diag-copy")' in copy
    assert re.search(r"finally\s*\{\s*if \(btn\) btn\.disabled = false;\s*\}", copy)
```

괄호 균형 목록에 새 모듈 넷을 넣는다.

바꾸기 전:
```python
                "clipboard.js", "client_list.js", "gpu_meter.js", "usage_summary.js",
```
바꾼 뒤:
```python
                "clipboard.js", "client_list.js", "gpu_meter.js", "usage_summary.js", "goto.js", "details.js",
```

바꾸기 전:
```python
                "tabs/llm/provider_mode.js", "tabs/llm/web_search.js"):
```
바꾼 뒤:
```python
                "tabs/llm/provider_mode.js", "tabs/llm/web_search.js",
                "tabs/monitoring/problem_card.js", "tabs/monitoring/diag_copy.js"):
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider -k "problem_card or diagnostics_copy or pinned_diagnosis or connected_clients or masks_user_folder or bundle_previews or diagnostics_usage or balanced_brackets"`
Expected: FAIL — `8 failed`(새 모듈 파일이 없다 — `FileNotFoundError`)

- [ ] **Step 3: 바로 가기 공용 모듈 `goto.js` 만들기**

`OpenMascotAI_Server/Ui/web/js/goto.js`를 Write 도구로 만든다.

```javascript
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/goto.js
// 다른 탭으로 바로 가기(스펙 2026-10-13 control-panel-ui §3-2·§3-3, 공통 설계 2026-10-13 user-centered-ui §4-4) — 탭 모듈은 main.js를
// import하지 않으므로 window 이벤트 oma:go-tab {tab, key, advanced, handled}을 쏘고 main.js가 연다(showTab). 고급 전용 탭(사이드바
// 버튼이 data-level="advanced" — 지금은 '기록·진단')이나 고급 설정 칸(levels.js — 진단 action.key)을 가리키면 advanced = true라
// main.js가 '고급 설정 보기'를 먼저 켠다(꺼져 있을 때만 — 바로 저장된다). 그래서 버튼 이름도 그렇게 말한다(goLabel).
// 칸(key)까지 옮기는 것은 탭에 고급 칸 표시(data-level)가 생기는 탭별 기본 화면 단계에서 한다 — 지금은 그 탭까지.
// 부르는 곳: tabs/monitoring.js(DB 카드·시작하기 카드), tabs/monitoring/problem_card.js('문제' 카드). 탭 모듈을 import하지 않는다.
// EN: Jump to another tab from a tab module — dispatches oma:go-tab for main.js, which turns "Show advanced" on first when the
//     target tab or setting is advanced; also names the jump button ("Go to …", plus a note when it turns "Show advanced" on).
// ──────────────────────────────────────────────────────────────────────────────
import { levelOf } from "./levels.js";
import { isAdvanced } from "./view.js";
import { t } from "./i18n.js";

// 사이드바 탭 id → 바로 가기 버튼 이름(원문 — 모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다, 쓰는 곳에서 t()).
// 진단 바로 가기 대상 탭(Core/runtime/failure_diagnosis.ACTION_TABS)과 같은 목록이다 — 웹 계약 테스트가 대조한다.
const GO_LABELS = {
  monitoring: "홈으로 가기", // loc-key
  character: "캐릭터로 가기", // loc-key
  memory: "기억으로 가기", // loc-key
  llm: "대화 모델로 가기", // loc-key
  ttsfilter: "목소리·듣기로 가기", // loc-key
  library: "다운로드로 가기", // loc-key
  devices: "기기 연결로 가기", // loc-key
  sql: "데이터로 가기", // loc-key
  update: "업데이트로 가기", // loc-key
  about: "정보로 가기", // loc-key
  logs: "기록·진단으로 가기", // loc-key
};

/** 사이드바 탭 id 모양인가(서버가 준 action.target을 선택자에 넣기 전에 본다). */
function validTab(tab) {
  return typeof tab === "string" && /^[a-z0-9_]+$/.test(tab);
}

/** tab(사이드바 data-tab)·key(설정 키, 없으면 "")로 가려면 '고급 설정 보기'가 켜져 있어야 하는가 — 고급 칸이거나 고급 전용 탭. */
export function needsAdvanced(tab, key = "") {
  if (key && levelOf(key) === "advanced") return true;
  if (!validTab(tab)) return false;
  const btn = document.querySelector(`.nav-btn[data-tab="${tab}"]`);
  return Boolean(btn && btn.dataset.level === "advanced");
}

/** 바로 가기 버튼 이름 — "대화 모델로 가기", 고급을 켜야 하는데 꺼져 있으면 "'고급 설정 보기'를 켜고 대화 모델로 가기". */
export function goLabel(tab, key = "") {
  const base = Object.prototype.hasOwnProperty.call(GO_LABELS, tab) ? t(GO_LABELS[tab]) : t("바로 가기");
  return needsAdvanced(tab, key) && !isAdvanced() ? t("'고급 설정 보기'를 켜고 {0}", base) : base;
}

/** tab으로 옮겨 달라고 main.js에 요청한다(oma:go-tab). 열었으면 true — main.js가 detail.handled를 채운다. */
export function goTab(tab, key = "") {
  if (!validTab(tab)) return false;
  const detail = { tab, key, advanced: needsAdvanced(tab, key), handled: false };
  window.dispatchEvent(new CustomEvent("oma:go-tab", { detail }));
  return detail.handled;
}
```

`OpenMascotAI_Server/Ui/web/js/main.js`(Edit 도구) — '고급 설정 보기' 전환 처리 바로 뒤에 바로 가기 요청 처리를 더한다:

바꾸기 전:
```javascript
window.addEventListener("oma:view-changed", () => {
  const btn = document.querySelector(".nav-btn.active");
  if (btn && btn.getClientRects().length === 0) showTab("monitoring");
});
```
바꾼 뒤:
```javascript
window.addEventListener("oma:view-changed", () => {
  const btn = document.querySelector(".nav-btn.active");
  if (btn && btn.getClientRects().length === 0) showTab("monitoring");
});

// 탭 모듈의 바로 가기 요청(js/goto.js — 홈 '문제' 카드·시작하기 카드·DB 카드). 고급 전용 탭·고급 칸을 가리키면(detail.advanced)
// '고급 설정 보기'를 먼저 켠다(공통 설계 2026-10-13 user-centered-ui §4-4 — 버튼 이름이 그렇게 말한다. 이미 켜져 있으면 다시 저장하지
// 않는다). 칸(detail.key)까지 옮기는 것은 탭별 기본 화면 단계 — 지금은 그 탭을 연다. 열었는지를 detail.handled로 돌려준다.
window.addEventListener("oma:go-tab", (e) => {
  const d = e.detail || {};
  if (d.advanced && !view.isAdvanced()) view.setAdvanced(true);
  d.handled = showTab(d.tab);
});
```

- [ ] **Step 4: '▸ 자세히' 공용 모듈 `details.js` 만들기**

`OpenMascotAI_Server/Ui/web/js/details.js`를 Write 도구로 만든다.

```javascript
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/details.js
// '▸ 자세히' 접힘 상자 공용(공통 설계 2026-10-13 user-centered-ui §5-4 — 기술 원문·코드는 여기에만, 스펙 control-panel-ui §9-1) —
// <details class="more" data-detail>. data-detail 안은 기본 화면 글 검사(scripts/ui/collect_panel.py)가 모으지 않는다. 글은
// textContent로만 넣는다(서버 원문·경로·근거 줄). 펼침 표시(▸/▾)는 style.css가 그린다. 탭 모듈을 import하지 않는다.
// 부르는 곳: tabs/monitoring/problem_card.js('문제' 카드).
// EN: Shared "Details" fold (<details class="more" data-detail>) — technical text lives only here and the simple-view collector
//     skips it. Text is inserted with textContent only.
// ──────────────────────────────────────────────────────────────────────────────
import { t } from "./i18n.js";

/** 접힌 상자 HTML — 처음엔 숨김(글이 생기면 fillMore가 보인다). id는 상자, `${id}-body`는 글 자리. 고정 문구뿐. */
export function moreHtml(id) {
  return `<details class="more" id="${id}" data-detail hidden><summary>${t("자세히")}</summary>` +
    `<div class="more-body" id="${id}-body"></div></details>`;
}

/**
 * 상자 글을 채운다 — lines(문자열 목록, 빈 것은 뺀다)는 한 줄씩, raw(문자열 목록 — 근거 원문 줄)는 고정폭 칸 하나에.
 * 둘 다 비면 상자를 숨기고 접는다. 전부 textContent라 서버 글이 HTML로 해석되지 않는다.
 */
export function fillMore(id, lines = [], raw = []) {
  const box = document.getElementById(id);
  const body = document.getElementById(`${id}-body`);
  if (!box || !body) return;
  const text = lines.filter((x) => typeof x === "string" && x.trim());
  const rawLines = raw.filter((x) => typeof x === "string" && x.trim());
  body.replaceChildren();
  for (const line of text) {
    const div = document.createElement("div");
    div.textContent = line;
    body.appendChild(div);
  }
  if (rawLines.length) {
    const pre = document.createElement("pre");
    pre.className = "more-raw";
    pre.textContent = rawLines.join("\n");
    body.appendChild(pre);
  }
  box.hidden = !text.length && !rawLines.length;
  if (box.hidden) box.open = false;
}
```

- [ ] **Step 5: 진단 정보 글을 `tabs/monitoring/diag_copy.js`로 옮기기**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring/diag_copy.js`를 Write 도구로 만든다. `copyDiagnostics`·`diagnosticsText`·`[진단]` 줄 모으기는 `monitoring.js`에 있던 것과 같고, 바뀐 것은 — 지금 진단 두 줄·`model.tech`·`db_error_tech`·필수 파일은 키 이름 그대로(문의용)·서비스 키 목록(표시등 표 대신)·버튼이 없어도 죽지 않게.

```javascript
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/monitoring/diag_copy.js
// [진단 정보 복사](보고서 U19) — 홈 '문제' 카드의 버튼과 '기록·진단' 탭의 같은 버튼(window 이벤트 oma:diag-copy로 tabs/monitoring.js를
// 거친다). 상태·준비 점검·실행 정보를 새로 읽어 문의용 요약 글을 만들어 클립보드에 넣는다 — 버전·OS·서버/서비스 상태·지금 진단
// (status.diagnosis의 규칙 이름·원인·해결·자세히)·대화 엔진 백엔드·실행 정보·llama.cpp 빌드·GPU·필수 파일(키 이름)·대화 모델(판정
// 원문 model.tech 포함)·DB(원문 db_error_tech 포함)·포트 충돌·업데이트·최근 [진단] 줄. API 키(상태에 없다)·대화 원문(LLM 로그)·
// 접속 기기 이름·주소는 넣지 않고, 경로 속 사용자 폴더 이름은 redact.maskUserPaths로 가린다(W2 검토 후속).
// 최근 [진단] 줄은 System 채널 ws "log"에서 모은다(재연결이면 비운다 — 서버가 로그 재생 버퍼를 다시 보낸다).
// 부르는 곳: tabs/monitoring.js(init을 한 번, 버튼·oma:diag-copy마다 copyDiagnostics).
// EN: "Copy diagnostics" — builds the support summary (status, current diagnosis, backend, runtime, builds, GPUs, essentials,
//     chat model incl. model.tech, data file incl. db_error_tech, port conflicts, update, recent [진단] log lines), masks user
//     folder names and copies it. Collects the recent [진단] lines from the System log stream.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { on } from "../../ws.js";
import { copyText } from "../../clipboard.js";
import { gpuLabel } from "../../gpu_util.js";
import { maskUserPaths } from "../../redact.js";
import { language, t, tErr, tMsg } from "../../i18n.js";

const DIAG_KEEP = 12;     // 진단 정보에 실을 최근 [진단] 줄 수
// 서비스 상태 키(감독자 스냅샷) — "서비스:" 줄에 원래 상태값 그대로 싣는다(화면의 낱말은 '기록·진단' 탭 표시등·홈 부품 줄이 따로 바꾼다)
const SERVICE_KEYS = ["in", "out", "llm", "tts", "asr", "audio"];

let diagLines = [];       // 최근 [진단] 줄(System 로그, 최신이 끝)
let report = () => {};    // 결과 한 줄(System 로그 + 사이드바 알림) — init이 받는다

/** [진단] 줄 모으기를 배선한다. opts.report(message, css) — 결과 한 줄. tabs/monitoring.js init이 한 번 부른다. */
export function init(opts = {}) {
  if (typeof opts.report === "function") report = opts.report;
  on("log", trackDiagnosis);         // 로그창 표시는 logs.js appendLog가 따로 한다
  on("reconnect", resetDiagnosis);   // 재연결 — 서버가 로그를 다시 보내므로 [진단] 줄도 재생분으로 다시 모인다
}

/** ws "log" — System 채널의 [진단] 줄만 모은다(대화 — LLM 채널 — 줄은 모으지 않는다). */
function trackDiagnosis(p) {
  if (!p || p.channel === "llm" || typeof p.message !== "string" || !p.message.includes("[진단]")) return; // loc-ignore — 서버 로그 원문 비교
  diagLines.push(p.message);
  if (diagLines.length > DIAG_KEEP) diagLines.splice(0, diagLines.length - DIAG_KEEP);
}

/** 재연결 — 모은 [진단] 줄을 비운다(같은 줄이 두 번 쌓이지 않게). */
function resetDiagnosis() {
  diagLines = [];
}

/** [진단 정보 복사] — 상태·준비 점검·실행 정보를 새로 읽어 요약 글을 만들어 복사한다(비밀값·대화 원문 없음).
 *  button — 누른 버튼(복사하는 동안 잠근다). 없으면 홈 '문제' 카드의 버튼('기록·진단' 탭의 버튼은 oma:diag-copy로 온다). */
export async function copyDiagnostics(button) {
  const btn = button || document.getElementById("mon-diag-copy");
  if (btn) btn.disabled = true;
  try {
    const [state, setup, runtime] = await Promise.all([
      api.get("/api/state"),
      api.get("/api/setup-check").catch(() => null),
      api.get("/api/server/runtime").catch(() => null),
    ]);
    await copyText(diagnosticsText(state, setup, runtime));
    report(t("진단 정보를 복사했습니다 — 문의할 때 붙여 넣으세요(API 키·대화 내용은 들어 있지 않습니다)"), "log-success");
  } catch (err) {
    report(t("진단 정보를 복사하지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    if (btn) btn.disabled = false;
  }
}

/**
 * 진단 정보 글 — 상태 API 값만 쓴다(API 키는 상태에 없고, 대화 원문(LLM 로그)·접속 기기 목록은 읽지 않는다). 지금 진단이 있으면
 * 원인·해결·자세히를, 대화 모델·데이터 파일 판정이 실패했으면 원문(tech)을 함께 싣는다. 경로 속 사용자 폴더 이름은 가린다.
 */
function diagnosticsText(state, setup, runtime) {
  const s = (state && state.status) || {};
  const b = s.llm_backend || {};
  const builds = (state && state.llama_installed_builds) || {};
  const gpus = ((state && state.gpu && state.gpu.list) || []).map((g) => {
    const load = g.gpu_load === null || g.gpu_load === undefined ? "—" : `${Math.round(g.gpu_load)}%`;
    const used = g.gpu_used === null || g.gpu_used === undefined ? "?" : `${g.gpu_used}MB`;
    return t("{0} — 사용 {1} · 부하 {2}", gpuLabel(g), used, load);
  });
  const conflicts = ((state && state.port_conflicts) || []).map((c) => tMsg(c, "text"));
  const upd = (state && state.update) || {};
  const lines = [
    t("[OpenMascotAI 진단 정보] {0}", new Date().toLocaleString()),
    t("버전: {0} · OS: {1} · CPU 코어: {2} · 패널 언어: {3}", (state && state.version) || "?", (state && state.platform) || "?",
      (state && state.cpu_count) || "?", language()),
    t("서버: {0} · 모드: {1}", s.overall || "?", s.provider_mode || "?"),
    t("서비스: {0}", SERVICE_KEYS.map((k) => `${k}=${s[k] || "-"}`).join(", ")),
  ];
  const d = s.diagnosis;
  if (d && typeof d === "object") {
    lines.push(t("지금 진단: {0} — {1} / {2}", d.code || "?", tMsg(d, "summary"), tMsg(d, "advice")));
    if (d.detail) lines.push(t("진단 자세히: {0}", tMsg(d, "detail")));
  }
  lines.push(
    t("LLM 백엔드: {0}", b.active ? `${tMsg(b, "label")}${b.reason ? ` (${tMsg(b, "reason")})` : ""}` : "-"),
    runtime && runtime.running
      ? t("실행 정보: 클라이언트 {0} · 모델 {1} · 컨텍스트 {2}", runtime.clients ?? "?", runtime.model || "-", runtime.context ?? "-")
      : t("실행 정보: 서버 꺼짐"),
    t("llama.cpp: Vulkan {0} · CUDA {1}", builds.vulkan || "-",
      builds.cuda ? `${builds.cuda_version || ""} ${builds.cuda}`.trim() : "-"),
    t("GPU: {0}", gpus.length ? gpus.join(" | ") : (tMsg(state && state.gpu, "error") || "-")),
  );
  if (setup) {
    const ess = setup.essentials || {};
    lines.push(t("필수 파일: {0}/{1}{2}", ess.ok ?? "?", ess.total ?? "?",
                 (ess.missing || []).length ? " — " + t("빠진 것: {0}", ess.missing.join(", ")) : ""));
    const m = setup.model || {};
    lines.push(t("대화 모델({0}): {1}", m.mode || "?", m.ok ? (m.name || "-") : tMsg(m, "problem"))
               + (m.tech ? ` — ${tMsg(m, "tech")}` : ""));
  }
  lines.push(t("DB: {0}", state && state.db_error ? tMsg(state, "db_error") : t("정상"))
             + (state && state.db_error_tech ? ` (${tMsg(state, "db_error_tech")})` : ""));
  lines.push(t("포트 충돌: {0}", conflicts.length ? conflicts.join(" / ") : t("없음")));
  lines.push(t("업데이트: 현재 {0} · 최신 {1}", upd.current || "?", upd.latest || "-"));
  lines.push(t("최근 [진단] 줄:"));
  if (diagLines.length) lines.push(...diagLines.map((line) => "  " + line));
  else lines.push("  " + t("(없음)"));
  return maskUserPaths(lines.join("\n"), t("<사용자>"));
}
```

- [ ] **Step 6: '문제' 카드 모듈 `problem_card.js` 만들기**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring/problem_card.js`를 Write 도구로 만든다.

```javascript
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/monitoring/problem_card.js
// 홈 '문제' 카드(스펙 2026-10-13 control-panel-ui §3-3·§6-1) — 감독자 상태 스냅샷의 구조화된 진단(status.diagnosis — code·summary·
// advice·detail(각 _i18n)·evidence·action·seq)이 있을 때만 상태 카드 바로 아래에 뜬다. 원인(summary)·해결(advice)은 쉬운 말(tMsg),
// 바로 가기는 action — 탭이면 js/goto.js(고급 전용 탭·고급 칸이면 '고급 설정 보기'를 먼저 켠다 — 버튼 이름이 그렇게 말한다),
// 설명서면 새 창 링크(docs.docUrl). [진단 정보 복사]·[진단 묶음 저장](id mon-diag-copy·mon-diag-bundle — 배선은 tabs/monitoring.js)·
// [닫기], 맨 아래 '▸ 자세히'(detail·근거 원문 — js/details.js). [닫기]는 그 진단의 보고 번호(seq)를 이 창 메모리에만 기억한다 —
// 번호가 다른 새 진단이 오면 다시 뜨고, 새로 읽어도 다시 뜬다(관리 패널을 다시 켜면 번호가 1부터라 저장하지 않는다 — 3a 마무리).
// 진단은 새 기동·사용자 정지 때 서버가 지운다(카드도 사라진다). 카드 틀은 늘 DOM에 있고(hidden) 서버 문구는 textContent로만 넣는다.
// 부르는 곳: tabs/monitoring.js(cardHtml을 상태 카드 바로 아래에 넣고 init을 부른 뒤, 상태가 올 때마다 render).
// EN: Home "Problem" card — renders status.diagnosis: plain cause/fix, a jump button from action (tab via goto.js, or a manual
//     link), the diagnostics copy/bundle buttons, a dismiss remembered in memory by seq and a Details fold (detail, evidence).
// ──────────────────────────────────────────────────────────────────────────────
import { docUrl } from "../../docs.js";
import { fillMore, moreHtml } from "../../details.js";
import { goLabel, goTab } from "../../goto.js";
import { language, t, tMsg } from "../../i18n.js";

let current = null;        // 지금 받은 진단(status.diagnosis) — 없으면 null
let dismissedSeq = null;   // [닫기]로 닫은 진단의 보고 번호(이 창 메모리에만)

/** 카드 HTML — 처음엔 숨김. 고정 문구뿐(서버 문구는 paint가 textContent로 넣는다). */
export function cardHtml() {
  return `
    <div class="card problem-card" id="mon-problem" hidden>
      <div class="row card-head"><h3>${t("문제가 생겼습니다")}</h3><span class="spacer"></span>
        <button id="mon-problem-close" title="${t("새 문제가 생길 때까지 이 안내를 숨깁니다")}">${t("닫기")}</button></div>
      <p class="problem-cause" id="mon-problem-cause"></p>
      <p class="problem-fix" id="mon-problem-fix"></p>
      <div class="row">
        <button id="mon-problem-go" class="accent" hidden></button>
        <a id="mon-problem-doc" class="docs-inline" target="_blank" rel="noopener" hidden>${t("설명서 보기 ↗")}</a>
        <span class="spacer"></span>
        <button id="mon-diag-copy" title="${t("문의할 때 붙여 넣을 요약(버전·그래픽카드·서버 상태·지금 문제·데이터 상태)을 복사합니다. API 키와 대화 내용은 들어가지 않습니다.")}">${t("진단 정보 복사")}</button>
        <button id="mon-diag-bundle" title="${t("문의에 필요한 자료를 zip 파일 하나로 저장합니다. 저장하기 전에 들어갈 내용을 파일별로 먼저 보여 줍니다.")}">${t("진단 묶음 저장")}</button>
      </div>
      ${moreHtml("mon-problem-more")}
    </div>`;
}

/** [닫기]·바로 가기를 배선한다(진단 두 버튼은 tabs/monitoring.js가 배선한다). 부팅 때 한 번. */
export function init() {
  document.getElementById("mon-problem-close").addEventListener("click", () => {
    if (current) dismissedSeq = current.seq;
    paint();
  });
  document.getElementById("mon-problem-go").addEventListener("click", () => {
    const a = actionOf(current);
    if (a && a.kind === "tab") goTab(a.target, a.key || "");
  });
  // '고급 설정 보기'를 켜고 끄면 바로 가기 이름("'고급 설정 보기'를 켜고 …")이 달라진다
  window.addEventListener("oma:view-changed", paint);
}

/** 상태 스냅샷의 진단을 받아 다시 그린다(없으면 숨긴다) — 부팅 스냅샷·ws "status"마다. */
export function render(diagnosis) {
  current = diagnosis && typeof diagnosis === "object" ? diagnosis : null;
  paint();
}

/** 진단의 바로 가기 — {kind: "tab", target, key} 또는 {kind: "doc", page}. 모양이 아니면 null. */
function actionOf(d) {
  const a = d && d.action;
  if (!a || typeof a !== "object") return null;
  if (a.kind === "tab" && typeof a.target === "string" && a.target) return a;
  if (a.kind === "doc" && typeof a.page === "string" && a.page) return a;
  return null;
}

/** 카드를 지금 진단으로 그린다 — 진단이 없거나 [닫기]로 닫은 그 진단(같은 보고 번호)이면 숨긴다. */
function paint() {
  const card = document.getElementById("mon-problem");
  if (!card) return;
  const d = current;
  card.hidden = !d || d.seq === dismissedSeq;
  if (card.hidden) return;
  document.getElementById("mon-problem-cause").textContent = tMsg(d, "summary");
  document.getElementById("mon-problem-fix").textContent = tMsg(d, "advice");
  const a = actionOf(d);
  const go = document.getElementById("mon-problem-go");
  go.hidden = !(a && a.kind === "tab");
  if (!go.hidden) go.textContent = goLabel(a.target, a.key || "");
  const doc = document.getElementById("mon-problem-doc");
  doc.hidden = !(a && a.kind === "doc");
  if (!doc.hidden) doc.href = docUrl(a.page, language());
  fillMore("mon-problem-more", [tMsg(d, "detail")], Array.isArray(d.evidence) ? d.evidence.map(String) : []);
}
```

- [ ] **Step 7: `monitoring.js`에서 '최근 진단'을 '문제' 카드로 바꾸기**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js`를 Edit 도구로 고친다. 머리 주석(둘째 줄부터 EN 끝 줄까지):

바꾸기 전:
```javascript
// Ui/web/js/tabs/monitoring.js
// 모니터링 탭 — 서버 시작/중지/재시작 버튼·상태 표시등(이름 ■ 낱말 + 설명 툴팁).
// 그 위로 상황별 카드 셋 — DB 열기 실패(복원 안내), 시작하기(첫 실행 준비 ①~④, GET /api/setup-check — 보고서 U8),
// 최근 진단(로그의 [진단] 원인·해결 두 줄과 포트 충돌 고정 — U20·S4a 후속). 상태 카드 아래 줄은 실행 정보(클라이언트 연결 수·
// 올라간 모델·컨텍스트, GET /api/server/runtime를 몇 초마다), 그 아래 "접속:" 줄(기기 이름·종류·주소·접속 시간 — 스펙 2026-10-13,
// 표시 규칙은 client_list.js)과 [진단 정보 복사](버전·OS·GPU·서비스·[진단]·포트 충돌·DB 요약, 비밀값·대화 원문 없음, 경로 속
// 사용자 폴더 이름은 <사용자>로 가림 — U19)·[진단 묶음 저장](미리보기 창 → zip, monitoring/diag_bundle.js — F12), 자동 시작 두 칸
// (바로 저장, monitoring/panel_prefs.js — F11). [시작]은 같은 준비 점검으로 빠진 것이 있으면 먼저 묻는다.
// 관리 패널 2단계(스펙 2026-10-13 control-panel-ui §2)에서 옮긴 것 — System/LLM 로그·진단 로그 파일·GPU·API 사용량은 '기록·진단'
// (tabs/logs.js), 다른 기기에서 접속은 '기기 연결'(tabs/devices.js), 로컬/API 전환·저사양은 대화 모델 탭 맨 위
// (tabs/llm/provider_mode.js). '기록·진단' 탭의 진단 두 버튼은 window 이벤트(oma:diag-copy·oma:diag-bundle)로 이 모듈이 처리한다.
// main.js가 init(state)·onSaved(result)를 부른다(설정 키 없음). 안내 줄은 logs.js의 appendLog로 System 로그창에 남긴다.
// EN: Monitoring tab — server start/stop/restart and status lamps, the DB-failure card, the first-run "getting started"
//     checklist (asks before [Start] when something is missing), pinned recent diagnosis lines and port conflicts, runtime
//     info and the "Connected:" device line, "copy diagnostics" / "save diagnostics bundle" (also requested from the logs tab
//     through window events) and the auto-start toggles. Phase 2 moved the logs and GPU/API usage to the logs tab, remote
//     access to the devices tab and the local/API switch to the chat-model tab's top card. main.js calls init(state) and
//     onSaved(result).
```
바꾼 뒤:
```javascript
// Ui/web/js/tabs/monitoring.js
// 홈(사이드바 data-tab="monitoring") — 서버 시작/중지/재시작 버튼·상태 표시등(이름 ■ 낱말 + 설명 툴팁).
// 그 위로 상황별 카드 둘 — DB 열기 실패(복원 안내), 시작하기(첫 실행 준비 ①~④, GET /api/setup-check — 보고서 U8). 상태 카드 아래 줄은
// 실행 정보(클라이언트 연결 수·올라간 모델·컨텍스트, GET /api/server/runtime를 몇 초마다), 그 아래 "접속:" 줄(기기 이름·종류·주소·
// 접속 시간 — 스펙 2026-10-13, 표시 규칙은 client_list.js)과 자동 시작 두 칸(바로 저장, monitoring/panel_prefs.js — F11).
// 상태 카드 바로 아래 '문제' 카드(monitoring/problem_card.js — 상태 스냅샷의 구조화된 진단 status.diagnosis, 스펙 2026-10-13
// control-panel-ui §3-3)에 [진단 정보 복사](monitoring/diag_copy.js — U19)·[진단 묶음 저장](monitoring/diag_bundle.js — F12)이 있다.
// [시작]은 같은 준비 점검으로 빠진 것이 있으면 먼저 묻는다. 다른 탭으로 가는 버튼은 goto.js(main.js가 연다).
// 관리 패널 2단계(스펙 2026-10-13 control-panel-ui §2)에서 옮긴 것 — System/LLM 로그·진단 로그 파일·GPU·API 사용량은 '기록·진단'
// (tabs/logs.js), 다른 기기에서 접속은 '기기 연결'(tabs/devices.js), 로컬/API 전환·저사양은 대화 모델 탭 맨 위
// (tabs/llm/provider_mode.js). '기록·진단' 탭의 진단 두 버튼은 window 이벤트(oma:diag-copy·oma:diag-bundle)로 이 모듈이 처리한다
// (받았다는 표시 detail.handled를 남긴다 — 없으면 logs.js가 알린다).
// main.js가 init(state)·onSaved(result)를 부른다(설정 키 없음). 안내 줄은 logs.js의 appendLog로 System 로그창에 남긴다.
// EN: Home tab (data-tab "monitoring") — server start/stop/restart and status lamps, the DB-failure card, the first-run
//     "getting started" checklist (asks before [Start] when something is missing), runtime info and the "Connected:" device
//     line, the auto-start toggles and the "Problem" card for status.diagnosis with "copy diagnostics" / "save diagnostics
//     bundle" (also requested from the logs tab through window events). Phase 2 moved the logs and GPU/API usage to the logs
//     tab, remote access to the devices tab and the local/API switch to the chat-model tab's top card. main.js calls
//     init(state) and onSaved(result).
```

import 묶음:

바꾸기 전:
```javascript
import { clientDisplayName, clientKindLabel, connectedAgoText } from "../client_list.js";
import { copyText } from "../clipboard.js";
import { gpuLabel } from "../gpu_util.js";
import { notify } from "../notice.js";
import { maskUserPaths } from "../redact.js";
import { serviceState } from "../service_state.js";
import { appendLog } from "./logs.js";
import * as diagBundle from "./monitoring/diag_bundle.js";
import * as panelPrefs from "./monitoring/panel_prefs.js";
import { language, t, tErr, tMsg } from "../i18n.js";
```
바꾼 뒤:
```javascript
import { clientDisplayName, clientKindLabel, connectedAgoText } from "../client_list.js";
import { goTab } from "../goto.js";
import { notify } from "../notice.js";
import { serviceState } from "../service_state.js";
import { appendLog } from "./logs.js";
import * as diagBundle from "./monitoring/diag_bundle.js";
import * as diagCopy from "./monitoring/diag_copy.js";
import * as panelPrefs from "./monitoring/panel_prefs.js";
import * as problemCard from "./monitoring/problem_card.js";
import { t, tErr, tMsg } from "../i18n.js";
```

실행 정보·최근 진단 상태 변수 — 진단 줄·고정 표시·포트 충돌 목록은 이제 이 모듈이 갖지 않는다:

바꾸기 전:
```javascript
// ── 실행 정보·최근 진단(보고서 U19·U20) ──────────────────────────────────────
const RUNTIME_REFRESH_MS = 5000;  // 모니터링 탭이 보이는 동안 실행 정보(클라이언트 수·모델·포트 충돌) 조회 주기
const DIAG_KEEP = 12;             // 진단 정보에 실을 최근 [진단] 줄 수
let runtimeSeq = 0;
let runtimeTimer = null;
let portConflicts = [];           // /api/state·/api/server/runtime의 port_conflicts
let diagLines = [];               // 최근 [진단] 줄(System 로그, 최신이 끝) — 진단 정보 복사용
let diagPinned = { cause: "", fix: "", time: "" };   // 고정해 보일 마지막 원인·해결 두 줄
let diagDismissedSig = "";        // [✕]로 닫은 내용의 서명 — 새 진단이 오면 다시 보인다
let lastOverall = "";             // 직전 status의 "overall|in" — 바뀔 때만 실행 정보를 다시 읽는다
```
바꾼 뒤:
```javascript
// ── 실행 정보(보고서 U20) ─────────────────────────────────────────────────────
const RUNTIME_REFRESH_MS = 5000;  // 홈이 보이는 동안 실행 정보(클라이언트 수·모델) 조회 주기
let runtimeSeq = 0;
let runtimeTimer = null;
let lastOverall = "";             // 직전 status의 "overall|in" — 바뀔 때만 실행 정보를 다시 읽는다
```

상태 카드의 진단 두 버튼은 '문제' 카드로 간다:

바꾸기 전:
```javascript
      <div class="row"><span id="mon-runtime" class="muted mon-runtime"></span><span class="spacer"></span>
        <button id="mon-diag-copy" title="${t("문의할 때 붙여 넣을 요약(버전·OS·GPU·서비스 상태·최근 진단·포트 충돌·DB 상태)을 클립보드에 복사합니다. API 키와 대화 내용은 들어가지 않습니다.")}">${t("진단 정보 복사")}</button>
        <button id="mon-diag-bundle" title="${t("문의에 필요한 자료를 zip 파일 하나로 저장합니다. 저장하기 전에 들어갈 내용을 파일별로 먼저 보여 줍니다.")}">${t("진단 묶음 저장")}</button></div>
```
바꾼 뒤:
```javascript
      <div class="row"><span id="mon-runtime" class="muted mon-runtime"></span></div>
```

'최근 진단' 카드 자리에 '문제' 카드(상태 카드 바로 아래):

바꾸기 전:
```javascript
    <div class="card" id="mon-diag" hidden>
      <div class="row card-head"><h3>${t("최근 진단")}</h3><span id="mon-diag-time" class="muted"></span><span class="spacer"></span>
        <button id="mon-diag-close" title="${t("새 진단이 나올 때까지 숨깁니다")}" aria-label="${t("새 진단이 나올 때까지 숨깁니다")}">✕</button></div>
      <div id="mon-diag-lines"></div>
    </div>`;
```
바꾼 뒤:
```javascript
    ${problemCard.cardHtml()}`;
```

버튼·이벤트 배선:

바꾸기 전:
```javascript
  document.getElementById("mon-diag-copy").addEventListener("click", () => copyDiagnostics());
  // 진단 묶음(보고서 F12) — 먼저 미리보기 창, 저장은 그 창의 [저장]이 한다
  document.getElementById("mon-diag-bundle").addEventListener("click", () => diagBundle.openBundlePreview({ report }));
  // '기록·진단' 탭의 같은 두 버튼(tabs/logs.js)은 window 이벤트로 이리로 온다 — 누른 버튼(detail.button)을 잠근다.
  // logs.js는 이 모듈이 import하는 쪽이라 거꾸로 부르지 않는다(순환 import 금지). 받았다는 표시(detail.handled)를 남긴다 —
  // 이 탭이 부팅에 실패해 리스너가 없으면 logs.js가 그 표시가 없는 것을 보고 알린다
  window.addEventListener("oma:diag-copy", (e) => {
    if (e.detail) e.detail.handled = true;
    copyDiagnostics(e.detail && e.detail.button);
  });
  window.addEventListener("oma:diag-bundle", (e) => {
    if (e.detail) e.detail.handled = true;
    diagBundle.openBundlePreview({ report, button: e.detail && e.detail.button });
  });
  panelPrefs.init({ report });       // 자동 시작 두 칸(바로 저장)
  document.getElementById("mon-diag-close").addEventListener("click", () => {
    diagDismissedSig = diagSignature();
    renderDiagnosis();
  });
  wireSetupCard();
  document.getElementById("mon-db-error-go").addEventListener("click", () => goTab("sql"));

  on("status", applyStatus);
  on("log", trackDiagnosis);         // [진단] 줄을 따로 모은다(고정 표시·진단 정보) — 로그창은 logs.js appendLog가 채운다
  on("reconnect", resetDiagnosis);   // 재연결 — 서버가 로그를 다시 보내므로 [진단] 줄도 재생분으로 다시 모인다
```
바꾼 뒤:
```javascript
  // '문제' 카드의 두 버튼 — [진단 정보 복사](monitoring/diag_copy.js)·[진단 묶음 저장](보고서 F12 — 먼저 미리보기 창, 저장은 그 창의 [저장])
  document.getElementById("mon-diag-copy").addEventListener("click", () => diagCopy.copyDiagnostics());
  document.getElementById("mon-diag-bundle").addEventListener("click", () => diagBundle.openBundlePreview({ report }));
  // '기록·진단' 탭의 같은 두 버튼(tabs/logs.js)은 window 이벤트로 이리로 온다 — 누른 버튼(detail.button)을 잠근다.
  // logs.js는 이 모듈이 import하는 쪽이라 거꾸로 부르지 않는다(순환 import 금지). 받았다는 표시(detail.handled)를 남긴다 —
  // 이 탭이 부팅에 실패해 리스너가 없으면 logs.js가 그 표시가 없는 것을 보고 알린다
  window.addEventListener("oma:diag-copy", (e) => {
    if (e.detail) e.detail.handled = true;
    diagCopy.copyDiagnostics(e.detail && e.detail.button);
  });
  window.addEventListener("oma:diag-bundle", (e) => {
    if (e.detail) e.detail.handled = true;
    diagBundle.openBundlePreview({ report, button: e.detail && e.detail.button });
  });
  panelPrefs.init({ report });       // 자동 시작 두 칸(바로 저장)
  problemCard.init();                // '문제' 카드 — 바로 가기·[닫기](진단의 보고 번호를 메모리에만)
  diagCopy.init({ report });         // [진단] 줄 모으기(진단 정보 복사 글) — 로그창은 logs.js appendLog가 채운다
  wireSetupCard();
  document.getElementById("mon-db-error-go").addEventListener("click", () => goTab("sql"));

  on("status", applyStatus);
```

부팅 끝 — 포트 충돌 목록·최근 진단 그리기는 없어진다:

바꾸기 전:
```javascript
  setupDismissed = readSetupClosed();
  portConflicts = (state && Array.isArray(state.port_conflicts)) ? state.port_conflicts : [];
  applyStatus(state.status);
  renderDiagnosis();
  scheduleSetupCheck();
```
바꾼 뒤:
```javascript
  setupDismissed = readSetupClosed();
  applyStatus(state.status);
  scheduleSetupCheck();
```

탭 이동은 공용 `goto.js`가 맡는다 — 이 모듈의 `goTab`을 지운다:

바꾸기 전:
```javascript
/** 사이드바 탭 name으로 옮긴다(탭 버튼 클릭과 같다 — 탭 모듈끼리는 import하지 않는다). */
function goTab(name) {
  const btn = document.querySelector(`.nav-btn[data-tab="${name}"]`);
  if (btn) btn.click();
}

/** System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1 — 다른 탭 log() 래퍼와 같은 규칙). */
```
바꾼 뒤:
```javascript
/** System 로그창에 한 줄 남기고, 결과(성공·경고·실패)면 사이드바 알림에도 보인다(보고서 U1 — 다른 탭 log() 래퍼와 같은 규칙). */
```

실행 정보 — 포트 충돌은 이제 '문제' 카드의 진단(3a — 포트 충돌 진단)과 진단 정보 글이 보인다:

바꾸기 전:
```javascript
/** 실행 정보를 다시 읽어 상태 카드 아래 줄·클라이언트 수·포트 충돌을 갱신한다. 실패는 조용히 넘긴다(곁가지). */
```
바꾼 뒤:
```javascript
/** 실행 정보를 다시 읽어 상태 카드 아래 줄·클라이언트 수를 갱신한다. 실패는 조용히 넘긴다(곁가지). */
```

바꾸기 전:
```javascript
/** 실행 정보 줄("모델: … · 컨텍스트 N 토큰")·클라이언트 연결 수·"접속:" 기기 줄·포트 충돌을 그린다. 서버가 꺼져 있으면 줄을 비운다. */
```
바꾼 뒤:
```javascript
/** 실행 정보 줄("모델: … · 컨텍스트 N 토큰")·클라이언트 연결 수·"접속:" 기기 줄을 그린다. 서버가 꺼져 있으면 줄을 비운다. */
```

바꾸기 전:
```javascript
  renderClients(up && Array.isArray(d.client_list) ? d.client_list : []);
  portConflicts = (d && Array.isArray(d.port_conflicts)) ? d.port_conflicts : [];
  renderDiagnosis();
}
```
바꾼 뒤:
```javascript
  renderClients(up && Array.isArray(d.client_list) ? d.client_list : []);
}
```

'최근 진단'·진단 정보 복사 구역 전체(`// ── 최근 진단` 줄부터 `diagnosticsText` 끝까지)를 지운다 — 진단 정보 글은 `monitoring/diag_copy.js`로 옮겼다:

바꾸기 전:
```javascript
// ── 최근 진단(보고서 U20)·진단 정보 복사(U19) ────────────────────────────────
// 서버 로그의 "[진단] 원인:"·"[진단] 해결:" 줄을 모아 마지막 원인·해결 두 줄을 고정해 보인다(근거 줄은 진단 정보에만).
/** ws "log" 두 번째 핸들러 — System 채널의 [진단] 줄을 모은다. 로그창 표시는 appendLog가 따로 한다. */
function trackDiagnosis(p) {
  if (!p || p.channel === "llm" || typeof p.message !== "string" || !p.message.includes("[진단]")) return; // loc-ignore — 서버 로그 원문 비교
  diagLines.push(p.message);
  if (diagLines.length > DIAG_KEEP) diagLines.splice(0, diagLines.length - DIAG_KEEP);
  const time = (p.message.match(/^\[(\d{2}:\d{2}:\d{2})\]/) || [])[1] || "";
  if (p.message.includes("[진단] 원인")) diagPinned = { cause: p.message, fix: "", time }; // loc-ignore — 서버 로그 원문 비교
  else if (p.message.includes("[진단] 해결") && diagPinned.cause) diagPinned.fix = p.message; // loc-ignore — 서버 로그 원문 비교
  renderDiagnosis();
}

/** 재연결 — 서버가 로그를 다시 보내므로 모은 [진단] 줄을 비운다(같은 줄이 두 번 쌓이지 않게). */
function resetDiagnosis() {
  diagLines = [];
  diagPinned = { cause: "", fix: "", time: "" };
  renderDiagnosis();
}

/** 지금 보일 진단 내용의 서명 — [✕]로 닫은 것과 같으면 숨긴다(새 진단·새 포트 충돌이 오면 다시 보인다). */
function diagSignature() {
  return [diagPinned.cause, diagPinned.fix, ...portConflicts.map((c) => c.text)].filter(Boolean).join("\n");
}

/** 최근 진단 카드 — 원인·해결 두 줄과 포트 충돌(남의 프로그램 이름·PID)을 textContent로 그린다. 없거나 닫았으면 숨긴다. */
function renderDiagnosis() {
  const card = document.getElementById("mon-diag");
  const box = document.getElementById("mon-diag-lines");
  if (!card || !box) return;
  const sig = diagSignature();
  card.hidden = !sig || sig === diagDismissedSig;
  if (card.hidden) return;
  box.replaceChildren();
  for (const text of [diagPinned.cause, diagPinned.fix]) {
    if (!text) continue;
    const div = document.createElement("div");
    div.className = "diag-line";
    // "[시각][로거][레벨] " 머리는 떼고 "[진단] …"부터 보인다(시각은 카드 제목 옆). 원문 전체는 툴팁·진단 정보에
    const at = text.indexOf("[진단]"); // loc-ignore — 서버 로그 원문 비교
    div.textContent = at > 0 ? text.slice(at) : text;
    div.title = text;
    box.appendChild(div);
  }
  for (const c of portConflicts) {
    const div = document.createElement("div");
    div.className = "diag-line diag-port";
    div.textContent = tMsg(c, "text");
    box.appendChild(div);
  }
  document.getElementById("mon-diag-time").textContent = diagPinned.time;
}

/** [진단 정보 복사] — 상태·준비 점검·실행 정보를 새로 읽어 요약 글을 만들어 복사한다(비밀값·대화 원문 없음).
 *  button — 누른 버튼(복사하는 동안 잠근다). 없으면 상태 카드의 버튼('기록·진단' 탭의 버튼은 oma:diag-copy로 온다). */
async function copyDiagnostics(button) {
  const btn = button || document.getElementById("mon-diag-copy");
  btn.disabled = true;
  try {
    const [state, setup, runtime] = await Promise.all([
      api.get("/api/state"),
      api.get("/api/setup-check").catch(() => null),
      api.get("/api/server/runtime").catch(() => null),
    ]);
    await copyText(diagnosticsText(state, setup, runtime));
    report(t("진단 정보를 복사했습니다 — 문의할 때 붙여 넣으세요(API 키·대화 내용은 들어 있지 않습니다)"), "log-success");
  } catch (err) {
    report(t("진단 정보를 복사하지 못했습니다: {0}", tErr(err)), "log-error");
  } finally {
    btn.disabled = false;
  }
}

/**
 * 진단 정보 글 — 버전·OS·서버/서비스 상태·백엔드·실행 정보·llama.cpp 빌드·GPU·필수 파일·대화 모델·DB·포트 충돌·업데이트·
 * 최근 [진단] 줄. 상태 API 값만 쓴다 — API 키(상태에 없다)·대화 원문(LLM 로그)은 넣지 않는다. 경로 속 사용자 폴더 이름
 * (C:\Users\이름·/home/이름 — [진단] 줄의 모델 경로·예외 근거에 실린다)은 redact.maskUserPaths로 가린다(W2 검토 후속).
 */
function diagnosticsText(state, setup, runtime) {
  const s = (state && state.status) || {};
  const b = s.llm_backend || {};
  const builds = (state && state.llama_installed_builds) || {};
  const gpus = ((state && state.gpu && state.gpu.list) || []).map((g) => {
    const load = g.gpu_load === null || g.gpu_load === undefined ? "—" : `${Math.round(g.gpu_load)}%`;
    const used = g.gpu_used === null || g.gpu_used === undefined ? "?" : `${g.gpu_used}MB`;
    return t("{0} — 사용 {1} · 부하 {2}", gpuLabel(g), used, load);
  });
  const conflicts = ((state && state.port_conflicts) || []).map((c) => tMsg(c, "text"));
  const upd = (state && state.update) || {};
  const lines = [
    t("[OpenMascotAI 진단 정보] {0}", new Date().toLocaleString()),
    t("버전: {0} · OS: {1} · CPU 코어: {2} · 패널 언어: {3}", (state && state.version) || "?", (state && state.platform) || "?",
      (state && state.cpu_count) || "?", language()),
    t("서버: {0} · 모드: {1}", s.overall || "?", s.provider_mode || "?"),
    t("서비스: {0}", LAMPS.map((l) => `${l.key}=${s[l.key] || "-"}`).join(", ")),
    t("LLM 백엔드: {0}", b.active ? `${tMsg(b, "label")}${b.reason ? ` (${tMsg(b, "reason")})` : ""}` : "-"),
    runtime && runtime.running
      ? t("실행 정보: 클라이언트 {0} · 모델 {1} · 컨텍스트 {2}", runtime.clients ?? "?", runtime.model || "-", runtime.context ?? "-")
      : t("실행 정보: 서버 꺼짐"),
    t("llama.cpp: Vulkan {0} · CUDA {1}", builds.vulkan || "-",
      builds.cuda ? `${builds.cuda_version || ""} ${builds.cuda}`.trim() : "-"),
    t("GPU: {0}", gpus.length ? gpus.join(" | ") : (tMsg(state && state.gpu, "error") || "-")),
  ];
  if (setup) {
    const ess = setup.essentials || {};
    lines.push(t("필수 파일: {0}/{1}{2}", ess.ok ?? "?", ess.total ?? "?",
                 (ess.missing || []).length ? " — " + t("빠진 것: {0}", essentialNames(ess.missing)) : ""));
    const m = setup.model || {};
    lines.push(t("대화 모델({0}): {1}", m.mode || "?", m.ok ? (m.name || "-") : tMsg(m, "problem")));
  }
  lines.push(t("DB: {0}", state && state.db_error ? tMsg(state, "db_error") : t("정상")));
  lines.push(t("포트 충돌: {0}", conflicts.length ? conflicts.join(" / ") : t("없음")));
  lines.push(t("업데이트: 현재 {0} · 최신 {1}", upd.current || "?", upd.latest || "-"));
  lines.push(t("최근 [진단] 줄:"));
  if (diagLines.length) lines.push(...diagLines.map((line) => "  " + line));
  else lines.push("  " + t("(없음)"));
  return maskUserPaths(lines.join("\n"), t("<사용자>"));
}

/** ws "status" 핸들러 — 버튼 사양·상태 표시등(색·낱말·툴팁)·LLM 백엔드 라벨을 갱신한다. */
```
바꾼 뒤:
```javascript
/** ws "status" 핸들러 — 버튼 사양·상태 표시등(색·낱말·툴팁)·LLM 백엔드 라벨을 갱신한다. */
```

상태가 올 때마다 '문제' 카드도 그린다:

바꾸기 전:
```javascript
function applyStatus(s) {
  running = s.running;
```
바꾼 뒤:
```javascript
function applyStatus(s) {
  running = s.running;
  problemCard.render(s.diagnosis);   // 구조화된 진단 — 새 기동·사용자 정지 때 서버가 지운다(카드도 사라진다)
```

- [ ] **Step 8: 주석·모양 고치기**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring/diag_bundle.js`(Edit 도구):

바꾸기 전:
```javascript
 * opts.report(message, css) — 결과 한 줄(System 로그 + 사이드바 알림). opts.button — 누른 버튼(미리보기를 받는 동안 잠근다,
 * 없으면 모니터링 상태 카드의 버튼). 미리보기를 못 받으면 사유만 알린다.
```
바꾼 뒤:
```javascript
 * opts.report(message, css) — 결과 한 줄(System 로그 + 사이드바 알림). opts.button — 누른 버튼(미리보기를 받는 동안 잠근다,
 * 없으면 홈 '문제' 카드의 버튼). 미리보기를 못 받으면 사유만 알린다.
```

`OpenMascotAI_Server/Ui/web/js/gpu_util.js`(Edit 도구):

바꾸기 전:
```javascript
//         · tabs/logs/usage.js(GPU 카드 표기) · tabs/monitoring.js(진단 정보).
```
바꾼 뒤:
```javascript
//         · tabs/logs/usage.js(GPU 카드 표기) · tabs/monitoring/diag_copy.js(진단 정보).
```

`OpenMascotAI_Server/Ui/web/css/style.css`(Edit 도구) — '최근 진단' 줄 모양을 지우고 '문제' 카드·'▸ 자세히' 모양을 더한다:

바꾸기 전:
```css
/* ── 탭: 모니터링 — 시작하기 카드·DB 카드·최근 진단·실행 정보(보고서 U8·U19·U20) ──────── */
```
바꾼 뒤:
```css
/* ── 탭: 홈(모니터링) — 시작하기 카드·DB 카드·실행 정보(보고서 U8·U20) ─────────────── */
```

바꾸기 전:
```css
#mon-diag .diag-line { font-family: var(--mono); font-size: 12px; word-break: break-all; color: #ff8a87; }
#mon-diag .diag-line.diag-port { color: var(--warn); }
.mon-runtime:empty { display: none; }
```
바꾼 뒤:
```css
.mon-runtime:empty { display: none; }

/* 홈 '문제' 카드(tabs/monitoring/problem_card.js, 스펙 2026-10-13 control-panel-ui §3-3) — 빨간 테두리, 원인 굵게·해결 한 줄 */
.card.problem-card { border-color: var(--err); }
.problem-card .card-head > h3 { color: var(--err); }
.problem-card .problem-cause { margin: 0 0 4px; font-weight: 600; }
.problem-card .problem-fix { margin: 0 0 10px; }

/* '▸ 자세히' 접힘 상자(js/details.js — 기술 원문·근거 줄은 여기에만, 공통 설계 §5-4). 펼침 표시는 기본 삼각형 대신 글자 하나 */
details.more { margin-top: 10px; }
details.more > summary { cursor: pointer; color: var(--muted); font-size: 12px; list-style: none; }
details.more > summary::-webkit-details-marker { display: none; }
details.more > summary::before { content: "▸"; display: inline-block; width: 1.1em; }
details.more[open] > summary::before { content: "▾"; }
details.more .more-body { margin-top: 6px; font-size: 12px; color: var(--muted); word-break: break-all; }
details.more .more-raw {
  margin: 6px 0 0;
  padding: 6px 8px;
  background: #12141a;
  border: 1px solid var(--border);
  border-radius: var(--radius-sm);
  font-family: var(--mono);
  white-space: pre-wrap;
  -webkit-user-select: text;          /* pywebview가 끄는 글자 선택을 되살린다(.log-pane과 같은 이유 — 근거 줄을 복사해 문의할 수 있게) */
  user-select: text;
  cursor: text;
}
```

- [ ] **Step 9: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

그다음 스크래치 폴더에 아래 내용의 `fill_home_task2.json`을 Write 도구로 만든다(`sync`는 없어진 '최근 진단' 문구들을 표에서 지운다).

```json
{
  "홈으로 가기": "Go to Home",
  "캐릭터로 가기": "Go to Character",
  "기억으로 가기": "Go to Memory",
  "대화 모델로 가기": "Go to Chat model",
  "목소리·듣기로 가기": "Go to Voice & listening",
  "다운로드로 가기": "Go to Downloads",
  "기기 연결로 가기": "Go to Devices",
  "데이터로 가기": "Go to Data",
  "업데이트로 가기": "Go to Update",
  "정보로 가기": "Go to About",
  "기록·진단으로 가기": "Go to Logs & diagnostics",
  "바로 가기": "Go there",
  "'고급 설정 보기'를 켜고 {0}": "{0} (turns on 'Show advanced')",
  "자세히": "Details",
  "문제가 생겼습니다": "Something went wrong",
  "새 문제가 생길 때까지 이 안내를 숨깁니다": "Hides this until a new problem comes up",
  "설명서 보기 ↗": "Open the manual ↗",
  "문의할 때 붙여 넣을 요약(버전·그래픽카드·서버 상태·지금 문제·데이터 상태)을 복사합니다. API 키와 대화 내용은 들어가지 않습니다.": "Copies a summary to paste when you ask for help (version, graphics cards, server state, the current problem, data status). API keys and conversations are not included.",
  "지금 진단: {0} — {1} / {2}": "Current diagnosis: {0} - {1} / {2}",
  "진단 자세히: {0}": "Diagnosis details: {0}"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 10: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — `113 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): 새로 만들거나 고친 JS(`goto.js`·`details.js`·`tabs/monitoring/problem_card.js`·`tabs/monitoring/diag_copy.js`·`tabs/monitoring.js`·`main.js`)를 Node ESM 문법 검사(작업 환경 참고).

- [ ] **Step 11: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/goto.js OpenMascotAI_Server/Ui/web/js/details.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring/problem_card.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring/diag_copy.js OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring/diag_bundle.js OpenMascotAI_Server/Ui/web/js/gpu_util.js OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 홈 '문제' 카드 — 구조화된 진단(쉬운 원인·해결·바로 가기·▸ 자세히·[닫기]는 보고 번호로), 진단 두 버튼을 카드로, 진단 정보 글에 지금 진단·model.tech·db_error_tech

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```


### Task 3: 홈 상태 카드(큰 문장·점·버튼·부품 줄)와 '켜는 방법' 카드 — 표시등 6개는 '기록·진단' '서버 상태' 카드로

홈 맨 위 카드를 스펙 §3-1의 상태 카드로 바꾼다 — 큰 문장 하나와 점 색(준비됨 초록·켜는 중 노랑·꺼짐 회색·켜지 못함/켜졌지만 문제 빨강), 주 버튼 [시작]/[중지]/[다시 시도](켜지 못한 뒤), 켜져 있을 때만 [다시 시작], 부품 줄(대화 모델 · 목소리 · 음성 인식 · 캐릭터 앱 — 꺼짐·켜는 중·준비됨·문제 있음·사용 안 함). 저장된 설정에서 끈 목소리·음성 인식은 서버가 꺼져 있어도 '사용 안 함'이라, 홈이 처음으로 설정을 읽는다(`applyConfig` — 저장은 하지 않는다, [설정 적용] 뒤에는 `GET /api/config`로 다시 읽는다). 원래 표시등 6개(수신·클라이언트 연결·LLM·TTS·음성인식·오디오)·실행 백엔드 라벨·"모델 · 컨텍스트 N 토큰" 줄은 스펙 §4-9대로 '기록·진단'(고급) 탭 맨 위 '서버 상태' 카드(`tabs/logs/server_state.js`)로 옮긴다 — 홈에서는 지운다(같은 id를 두 곳에 그리지 않는다). 자동 시작 두 칸은 '켜는 방법' 카드('바로 저장' 표시 + "캐릭터 앱은 따로 켭니다" 안내)로 묶고, 그 안내가 가리키는 캐릭터 앱 화면 이름은 새 모듈 `js/client_screens.js` 한곳에 둔다(스펙 §11).

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/status_card.js`
- Create: `OpenMascotAI_Server/Ui/web/js/tabs/logs/server_state.js`
- Create: `OpenMascotAI_Server/Ui/web/js/client_screens.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/service_state.js` (쉬운 상태어 `plainState`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js` (표시등·버튼 사양 삭제 → 상태 카드, 저장값 읽기 `applyConfig`·`refreshConfig`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/panel_prefs.js` ('켜는 방법' 카드 `cardHtml`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/logs.js` ('서버 상태' 카드를 맨 위에)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css`
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구).

```python


def test_home_status_card_headline_buttons_and_parts():
    """홈 상태 카드(스펙 2026-10-13 control-panel-ui §3-1) — 큰 문장 하나와 점 색(준비됨·켜는 중·꺼짐·켜지 못함·켜졌지만 문제), 주 버튼
    [시작]/[중지]/[다시 시도](켜지 못한 뒤)와 켜져 있을 때만 [다시 시작], 부품 줄(대화 모델·목소리·음성 인식·캐릭터 앱 — 쉬운 상태어
    다섯 가지, 저장된 설정에서 끈 것은 '사용 안 함'). '수신'·'오디오'는 부품 줄에 없고 문제일 때만 큰 문장이 '문제'가 된다(§2 표).
    원래 표시등 6개·실행 백엔드·실행 정보 줄은 '기록·진단' 탭 '서버 상태' 카드(§4-9)로 옮기고, 자동 시작 두 칸은 '켜는 방법' 카드."""
    card = _read("tabs/monitoring/status_card.js")
    for needle in ('id="mon-status-dot"', 'id="mon-status-line"', 'id="mon-startstop"', 'id="mon-restart" hidden',
                   'id="mon-parts"', "export function cardHtml(", "export function render(", "plainState(",
                   't("준비됐습니다 — 캐릭터와 대화할 수 있습니다")', 't("서버가 꺼져 있습니다")',
                   't("서버를 켜지 못했습니다 — 아래 안내를 확인하세요")', 't("다시 시도")', 't("다시 시작")', 't("중지")'):
        assert needle in card, f"status_card.js: {needle} 누락"
    parts = re.search(r"const PARTS = \[([\s\S]*?)\n\];", card).group(1)
    assert re.findall(r'id: "([a-z]+)"', parts) == ["llm", "tts", "asr", "apps"], "부품 줄 = 대화 모델·목소리·음성 인식·캐릭터 앱"
    head = _fn_body(card, "function headline(")
    for needle in ("s.error_hint", "s.diagnosis", '"restarting"', "isProblem(s.in)", "isProblem(s.audio)", '"problem"',
                   '"starting"', '"ready"', "opts.voiceOn !== false", "opts.asrOn !== false"):
        assert needle in head, f"headline: {needle} 누락"
    assert "innerHTML" not in _fn_body(card, "export function render(")
    state = _read("service_state.js")
    assert "export function plainState(" in state
    for word in ("꺼짐", "켜는 중", "준비됨", "문제 있음", "사용 안 함"):
        assert f'word: "{word}"' in state, f"쉬운 상태어 {word} 누락"
    srv = _read("tabs/logs/server_state.js")                                   # 원래 표시등은 '기록·진단'(고급, §4-9)
    for needle in ("const LAMPS = [", 'id="st-llm-backend"', 'id="st-out-count"', 'id="logs-runtime"', '"/api/server/runtime"',
                   "export function cardHtml(", "export function init(", "logsShown()"):
        assert needle in srv, f"logs/server_state.js: {needle} 누락"
    logs = _read("tabs/logs.js")
    assert "serverState.cardHtml()" in logs and "serverState.init(state)" in logs
    init = _fn_body(logs, "export function init(")
    assert init.index('on("log", appendLog)') < init.index("serverState.init(state)"), "로그 구독이 먼저(카드가 예외를 내도 로그창은 산다)"
    mon = _read("tabs/monitoring.js")
    for gone in ("const LAMPS", "function lampHtml(", "BTN_MAP", "mon-lamps", 'id="st-llm-backend"', "function fmtInt(",
                 'id="mon-runtime"'):
        assert gone not in mon, f"monitoring.js에 {gone} 잔존 — 상태 카드(status_card.js)·'기록·진단' 서버 상태 카드로 옮겼다"
    for needle in ("statusCard.cardHtml(", "statusCard.render(", "export function applyConfig(", '"/api/config"',
                   "panelPrefs.cardHtml()"):
        assert needle in mon, f"monitoring.js: {needle} 누락"
    assert "export function collectConfig(" not in mon, "홈은 설정을 읽기만 한다(저장 키 없음)"
    prefs = _read("tabs/monitoring/panel_prefs.js")
    for needle in ("export function cardHtml(", 'id="mon-startup"', 't("켜는 방법")', 't("바로 저장")', "autostartRowHtml()",
                   "t(CLIENT_SCREENS.etcTab)", "t(CLIENT_SCREENS.autostart)"):
        assert needle in prefs, f"panel_prefs.js: {needle} 누락"
    screens = _read("client_screens.js")
    assert "export const CLIENT_SCREENS" in screens and '"시작 시 자동 실행"' in screens and "import " not in screens
    css = _read_css("style.css")
    for needle in (".status-dot.dot-ready", ".status-dot.dot-failed", ".status-card .status-line", ".save-badge"):
        assert needle in css, f"style.css: {needle} 누락"
```

표시등·실행 백엔드·실행 정보 줄을 보던 기존 테스트를 새 자리(`tabs/logs/server_state.js`)에 맞춘다. `test_monitoring_tab_shows_llm_backend_label`:

바꾸기 전:
```python
def test_monitoring_tab_shows_llm_backend_label():
    src = _read("tabs/monitoring.js")
```
바꾼 뒤:
```python
def test_monitoring_tab_shows_llm_backend_label():
    src = _read("tabs/logs/server_state.js")                                   # 실행 백엔드 라벨은 '기록·진단' 서버 상태 카드(홈 단계)
```

`test_monitoring_lamps_have_words_titles_and_asr`:

바꾸기 전:
```python
    """U4: 표시등은 색만으로 말하지 않는다 — 낱말·툴팁, 꺼짐은 회색(오류만 빨강), 음성인식 추가, "발신" → "클라이언트 연결"."""
    mon = _read("tabs/monitoring.js")
```
바꾼 뒤:
```python
    """U4: 표시등은 색만으로 말하지 않는다 — 낱말·툴팁, 꺼짐은 회색(오류만 빨강), 음성인식 추가, "발신" → "클라이언트 연결".
    표시등 6개는 홈 단계에서 '기록·진단' 탭 서버 상태 카드(tabs/logs/server_state.js)로 옮겼다."""
    mon = _read("tabs/logs/server_state.js")
```

`test_monitoring_shows_gpu_load_clients_model_and_pinned_diagnosis` — 연결 수 자리·모델·컨텍스트 줄은 서버 상태 카드, 홈은 실행 정보에서 연결 수·접속 기기만 쓴다:

바꾸기 전:
```python
    assert 'id="st-out-count"' in mon and "/api/server/runtime" in mon and "RUNTIME_REFRESH_MS" in mon
    rt = _fn_body(mon, "function renderRuntime(")
    assert "d.clients" in rt and "d.model" in rt and "d.context" in rt
```
바꾼 뒤:
```python
    srv = _read("tabs/logs/server_state.js")          # 연결 수 자리·모델·컨텍스트 줄은 '기록·진단' 서버 상태 카드(홈 단계)
    assert 'id="st-out-count"' in srv and "/api/server/runtime" in mon and "RUNTIME_REFRESH_MS" in mon
    rt = _fn_body(srv, "function renderRuntime(")
    assert "d.clients" in rt and "d.model" in rt and "d.context" in rt
    assert "d.clients" in _fn_body(mon, "function renderRuntime("), "홈 부품 줄 '캐릭터 앱'은 연결 수를 쓴다"
```

`test_w3_autostart_and_diagnostic_log_toggles_save_right_away` — 자동 시작 두 칸은 '켜는 방법' 카드 안에 있다:

바꾸기 전:
```python
    for needle in ("panelPrefs.autostartRowHtml()", "panelPrefs.init("):
```
바꾼 뒤:
```python
    for needle in ("panelPrefs.cardHtml()", "panelPrefs.init("):
```

`test_db_open_failure_card_points_to_restore` — [시작] 버튼은 상태 카드 모듈이 그린다:

바꾸기 전:
```python
    assert mon.index('id="mon-db-error"') < mon.index('id="mon-setup"') < mon.index('id="mon-startstop"'), "탭 맨 위 카드들"
```
바꾼 뒤:
```python
    assert mon.index('id="mon-db-error"') < mon.index('id="mon-setup"') < mon.index("statusCard.cardHtml("), "탭 맨 위 카드들"
```

`test_devices_tab_owns_remote_access_and_lists_clients` — 홈은 이제 `applyConfig`로 저장값을 읽기만 한다(다른 기기 접속 키는 여전히 없다):

바꾸기 전:
```python
    for gone in ("remote.cardHtml", "remote.init(", 'from "./monitoring/remote.js"', "export function collectConfig(",
                 "export function applyConfig(", "export function validateConfig("):
        assert gone not in mon, f"monitoring.js에 {gone} 잔존 — 기기 연결 탭으로 옮겼다"
```
바꾼 뒤:
```python
    for gone in ("remote.cardHtml", "remote.init(", 'from "./monitoring/remote.js"', "export function collectConfig(",
                 "ALLOW_REMOTE", "export function validateConfig("):
        assert gone not in mon, f"monitoring.js에 {gone} 잔존 — 기기 연결 탭으로 옮겼다(홈의 applyConfig는 저장값을 읽기만 한다)"
```

괄호 균형 목록에 새 모듈 셋을 넣는다.

바꾸기 전:
```python
                "tabs/monitoring/problem_card.js", "tabs/monitoring/diag_copy.js"):
```
바꾼 뒤:
```python
                "tabs/monitoring/problem_card.js", "tabs/monitoring/diag_copy.js", "tabs/monitoring/status_card.js",
                "tabs/logs/server_state.js", "client_screens.js"):
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider -k "status_card or llm_backend_label or lamps_have_words or pinned_diagnosis or autostart_and_diagnostic or db_open_failure or balanced_brackets"`
Expected: FAIL — `7 failed`(새 모듈 파일이 없다·`panelPrefs.cardHtml()`·`statusCard.cardHtml(` 없음)

- [ ] **Step 3: 쉬운 상태어 `plainState` 더하기**

`OpenMascotAI_Server/Ui/web/js/service_state.js`(Edit 도구) — 머리 주석:

바꾸기 전:
```javascript
// 홈(모니터링) 탭 표시등과 목소리·듣기 탭 음성 인식 구역(tabs/asr.js)의 상태 줄이 함께 쓴다 — 탭끼리는 import하지 않으므로
// gpu_util.js처럼 공용 모듈에 둔다.
```
바꾼 뒤:
```javascript
// 원래 상태값의 낱말(serviceState)은 '기록·진단' 탭 표시등(tabs/logs/server_state.js)과 목소리·듣기 탭 음성 인식 구역(tabs/asr.js)의
// 상태 줄이, 쉬운 상태어 다섯 가지(plainState — 꺼짐·켜는 중·준비됨·문제 있음·사용 안 함, 스펙 2026-10-13 control-panel-ui §3-1)는
// 홈 상태 카드 부품 줄(tabs/monitoring/status_card.js)이 쓴다 — 탭끼리는 import하지 않으므로 gpu_util.js처럼 공용 모듈에 둔다.
```

바꾸기 전:
```javascript
// EN: Maps supervisor service states to lamp colour classes and human words; shared by the home (monitoring) lamps and the
//     speech-recognition part of the voice & listening tab.
```
바꾼 뒤:
```javascript
// EN: Maps supervisor service states to lamp colour classes and human words (the logs tab's lamps, the speech-recognition part of
//     the voice & listening tab) and to the five plain words of the home status card's parts row (plainState).
```

파일 끝에 덧붙인다:

```javascript

// 홈 부품 줄의 쉬운 상태어(스펙 2026-10-13 control-panel-ui §3-1, 공통 설계 §5-4) — 꺼짐·켜는 중·준비됨·문제 있음·사용 안 함.
// key는 부르는 쪽이 판정에 쓰는 이름(off·starting·ready·problem·disabled), cls는 style.css의 .st-*, word는 원문(쓰는 곳에서 t()).
const PLAIN = {
  off: { key: "off", cls: "st-stopped", word: "꺼짐" }, // loc-key
  starting: { key: "starting", cls: "st-running-booting", word: "켜는 중" }, // loc-key
  ready: { key: "ready", cls: "st-running-ready", word: "준비됨" }, // loc-key
  problem: { key: "problem", cls: "st-error", word: "문제 있음" }, // loc-key
  disabled: { key: "disabled", cls: "st-disabled", word: "사용 안 함" }, // loc-key
};
const PLAIN_OF = {
  "stopped": PLAIN.off,
  "disabled": PLAIN.disabled,
  "booting": PLAIN.starting,
  "running(booting)": PLAIN.starting,
  "running(process)": PLAIN.starting,
  "restarting": PLAIN.starting,
  "running": PLAIN.ready,
  "running(ready)": PLAIN.ready,
  "running(idle)": PLAIN.ready,
  "error": PLAIN.problem,
  "오류 발생": PLAIN.problem, // loc-ignore — 서버 상태값(키)
};

/** 상태값 하나 → 쉬운 상태어 {key, cls, word}(word는 원문 — 쓰는 곳에서 t()). 모르는 값·값 없음은 꺼짐. */
export function plainState(state) {
  return PLAIN_OF[state] || PLAIN.off;
}
```

- [ ] **Step 4: 상태 카드 모듈 `status_card.js` 만들기**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring/status_card.js`를 Write 도구로 만든다.

```javascript
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/monitoring/status_card.js
// 홈 상태 카드(스펙 2026-10-13 control-panel-ui §3-1) — 큰 문장 하나와 점 색(준비됨 초록·켜는 중 노랑·꺼짐 회색·켜지 못함 빨강·
// 켜졌지만 일부 문제 빨강), 주 버튼(mon-startstop — [시작]/[중지]/[다시 시도](켜지 못한 뒤)/다시 시작하는 중…)과 켜져 있을 때만
// [다시 시작](mon-restart), 부품 줄(대화 모델 · 목소리 · 음성 인식 · 캐릭터 앱 — 상태어는 꺼짐·켜는 중·준비됨·문제 있음·사용 안 함,
// service_state.plainState. 저장된 설정에서 끈 목소리·음성 인식은 서버가 꺼져 있어도 '사용 안 함'). '수신'·'오디오'는 부품 줄에
// 없고 문제일 때만 큰 문장이 '문제'가 된다(스펙 §2 표). 원래 표시등 6개는 '기록·진단' 탭(tabs/logs/server_state.js).
// 그리기만 한다 — 버튼 배선·서버 호출·준비 점검은 tabs/monitoring.js. 문구는 고정 목록뿐이고 textContent로 넣는다.
// EN: Home status card — one headline with a coloured dot, the primary start/stop/retry button, restart while running and the
//     plain-word parts row (chat model, voice, speech recognition, character apps). Rendering only; monitoring.js wires actions.
// ──────────────────────────────────────────────────────────────────────────────
import { plainState } from "../../service_state.js";
import { t } from "../../i18n.js";

// 부품 줄 — 상태 스냅샷 키(캐릭터 앱은 "out"과 연결 수)·이름(원문, 그릴 때 t())
const PARTS = [
  { id: "llm", name: "대화 모델" }, // loc-key
  { id: "tts", name: "목소리" }, // loc-key
  { id: "asr", name: "음성 인식" }, // loc-key
  { id: "apps", name: "캐릭터 앱" }, // loc-key
];
const FAILED = "오류 발생"; // loc-ignore — 서버 상태값(overall) 비교

/** 부품 하나의 HTML — 이름 ● 상태어(처음엔 꺼짐). 고정 문구뿐. */
function partHtml(p) {
  return `<span class="part" id="mon-part-${p.id}">${t(p.name)} <b class="st-stopped" id="mon-part-${p.id}-dot" aria-hidden="true">●</b> ` +
    `<span class="part-word" id="mon-part-${p.id}-word">${t("꺼짐")}</span></span>`;
}

/** 카드 HTML — extra는 부품 줄 아래에 붙일 HTML(부르는 쪽의 고정 틀). 고정 문구뿐. */
export function cardHtml(extra = "") {
  return `
    <div class="card status-card" id="mon-status">
      <div class="row">
        <span class="status-dot dot-stopped" id="mon-status-dot" aria-hidden="true"></span>
        <span class="status-line" id="mon-status-line" role="status">${t("서버가 꺼져 있습니다")}</span>
        <span class="spacer"></span>
        <button id="mon-restart" hidden>${t("다시 시작")}</button>
        <button id="mon-startstop" class="accent">${t("시작")}</button>
      </div>
      <div class="row parts" id="mon-parts">${PARTS.map(partHtml).join("")}</div>${extra}
    </div>`;
}

/**
 * 상태 카드를 다시 그린다. s = 상태 스냅샷(ws "status"·부팅 /api/state.status), opts = {voiceOn, asrOn — 저장된 설정(모르면 undefined —
 * 켜져 있는 것으로 본다), clients — 실행 정보의 캐릭터 앱 연결 수(모르면 null)}.
 */
export function render(s, opts = {}) {
  const st = s || {};
  const head = headline(st, opts);
  const dot = document.getElementById("mon-status-dot");
  const line = document.getElementById("mon-status-line");
  if (dot) dot.className = `status-dot dot-${head.kind}`;
  if (line) line.textContent = head.text;
  renderButtons(st, head.kind);
  for (const p of PARTS) {
    const view = partView(st, p.id, opts);
    const mark = document.getElementById(`mon-part-${p.id}-dot`);
    const word = document.getElementById(`mon-part-${p.id}-word`);
    if (mark) mark.className = view.cls;
    if (word) word.textContent = view.text;
  }
}

/** 큰 문장과 점 색 — {kind: ready | starting | stopped | failed | problem, text(번역됨)}. */
function headline(s, opts) {
  if (s.error_hint || s.overall === FAILED) {
    return { kind: "failed", text: s.diagnosis ? t("서버를 켜지 못했습니다 — 아래 안내를 확인하세요")
      : t("서버를 켜지 못했습니다 — [다시 시도]를 눌러 보세요") };
  }
  if (s.overall === "restarting") return { kind: "starting", text: t("다시 시작하는 중… 잠시 기다려 주세요") };
  if (!s.running) return { kind: "stopped", text: t("서버가 꺼져 있습니다") };
  // 켜져 있다 — '수신'·'오디오'는 부품 줄에 없으니 문제면 큰 문장이 알린다(스펙 §2 표)
  if (isProblem(s.in) || isProblem(s.audio)) {
    return { kind: "problem", text: t("켜졌지만 서버 일부가 동작하지 않습니다 — [다시 시작]을 눌러 보세요") };
  }
  if (PARTS.some((p) => partView(s, p.id, opts).key === "problem")) {
    return { kind: "problem", text: t("켜졌지만 일부가 동작하지 않습니다 — 아래에서 '문제 있음'을 확인하세요") };
  }
  if (s.in !== "running(ready)") return { kind: "starting", text: t("켜는 중… 서버를 준비하고 있습니다") };
  if (isStarting(s.llm)) return { kind: "starting", text: t("켜는 중… 대화 모델을 불러오고 있습니다 (보통 수십 초)") };
  if (opts.voiceOn !== false && isStarting(s.tts)) return { kind: "starting", text: t("켜는 중… 목소리를 준비하고 있습니다") };
  if (opts.asrOn !== false && isStarting(s.asr)) return { kind: "starting", text: t("켜는 중… 음성 인식을 준비하고 있습니다") };
  return { kind: "ready", text: t("준비됐습니다 — 캐릭터와 대화할 수 있습니다") };
}

/** 주 버튼(시작·중지·다시 시도·다시 시작하는 중…)과 [다시 시작](켜져 있고 서버가 응답할 때만 — 예전 버튼 사양 표와 같은 조건). */
function renderButtons(s, kind) {
  const main = document.getElementById("mon-startstop");
  const restart = document.getElementById("mon-restart");
  if (!main || !restart) return;
  const restarting = s.overall === "restarting";
  if (restarting) main.textContent = t("다시 시작하는 중…");
  else if (s.running) main.textContent = t("중지");
  else main.textContent = kind === "failed" ? t("다시 시도") : t("시작");
  main.disabled = restarting;
  main.classList.toggle("accent", !s.running && !restarting);   // 켜기·다시 시도는 파란 주 버튼, 중지는 보통 버튼
  restart.hidden = !(s.running && !restarting && (s.overall === "running(process)" || s.overall === "running(ready)"));
}

/** 부품 하나의 모양 — {key(plainState의 key, 캐릭터 앱이 연결 없음이면 "idle"), cls(색 — style.css .st-*), text(번역된 상태어)}. */
function partView(s, id, opts) {
  if ((id === "tts" && opts.voiceOn === false) || (id === "asr" && opts.asrOn === false)) return viewOf(plainState("disabled"));
  if (id !== "apps") return viewOf(plainState(s[id]));
  const st = plainState(s.out);
  if (!s.running || st.key !== "ready") return viewOf(st);
  if (s.out !== "running(ready)") return { key: "idle", cls: "st-running-idle", text: t("연결 없음") };
  const n = Number.isInteger(opts.clients) ? opts.clients : null;
  return { key: "ready", cls: "st-running-ready", text: n === null ? t("연결됨") : t("{0}대 연결됨", n) };
}

/** plainState 결과 → 그릴 모양(상태어 번역). */
function viewOf(st) {
  return { key: st.key, cls: st.cls, text: t(st.word) };
}

/** 상태값이 '문제 있음'인가. */
function isProblem(v) {
  return plainState(v).key === "problem";
}

/** 상태값이 '켜는 중'인가. */
function isStarting(v) {
  return plainState(v).key === "starting";
}
```

- [ ] **Step 5: '기록·진단' 탭 '서버 상태' 카드 `tabs/logs/server_state.js` 만들기**

`OpenMascotAI_Server/Ui/web/js/tabs/logs/server_state.js`를 Write 도구로 만든다. 표시등 표·표시등 HTML·표시등과 실행 백엔드 라벨을 그리는 코드는 `monitoring.js`에 있던 것 그대로다(실행 정보 조회는 이 탭이 보일 때만).

```javascript
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/logs/server_state.js
// '기록·진단' 탭 맨 위 '서버 상태' 카드(스펙 2026-10-13 control-panel-ui §4-9) — 홈에서 옮겨 온 표시등 6개(수신·클라이언트 연결·LLM·
// TTS·음성인식·오디오 — 이름 ■ 낱말, 설명은 풍선, 보고서 U4)와 실행 중인 대화 엔진 라벨(실행 백엔드, 스펙 2026-09-07 §5-3), 실행 정보
// 줄(올라간 모델·컨텍스트 토큰). 홈 상태 카드는 같은 상태를 쉬운 상태어(부품 줄 — service_state.plainState)로 보이고, 이 카드는 원래
// 상태값의 낱말(serviceState)이다. ws "status"로 표시등을, GET /api/server/runtime(이 탭이 보이는 동안 5초마다·탭을 열 때·상태가
// 바뀔 때)으로 연결 수·실행 정보를 그린다. 문구는 고정 목록(LAMPS)과 서버 값(textContent)뿐.
// 부르는 곳: tabs/logs.js(cardHtml을 탭 맨 위에 넣고 init(state)을 부른다).
// EN: "Server state" card on the logs tab — the six raw status lamps with their words, the running chat-engine backend label
//     and the runtime line (loaded model, context tokens), moved from the home tab; refreshed while this tab is visible.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import { on } from "../../ws.js";
import { serviceState } from "../../service_state.js";
import { t, tMsg } from "../../i18n.js";

// 상태 표시등(보고서 U4) — 서버 스냅샷 키·라벨·설명. 색만으로 말하지 않게 옆에 낱말(실행 중·준비 중·꺼짐·오류 등)을
// 붙이고 설명은 툴팁으로. "out"은 캐릭터 앱이 메인 서버에 붙어 있는지라 "클라이언트 연결"(연결됨/없음)로 부른다.
// 라벨·설명은 원문 — 그릴 때 t()
const LAMPS = [
  { key: "in", label: "수신", desc: "메인 서버 — 캐릭터 앱의 요청을 받습니다" }, // loc-key
  { key: "out", label: "클라이언트 연결", desc: "캐릭터 앱이 메인 서버에 연결돼 있는지" }, // loc-key
  { key: "llm", label: "LLM", desc: "대화 모델(이 PC의 llama-server 또는 외부 API)" }, // loc-key
  { key: "tts", label: "TTS", desc: "음성 합성" }, // loc-key
  { key: "asr", label: "음성인식", desc: "음성인식 (Qwen3-ASR)" }, // loc-key
  { key: "audio", label: "오디오", desc: "음성 파일 서버 — 합성한 소리를 캐릭터 앱에 보냅니다" }, // loc-key
];
const RUNTIME_REFRESH_MS = 5000;  // 이 탭이 보이는 동안 실행 정보(연결 수·모델·컨텍스트) 조회 주기
let runtimeSeq = 0;               // 응답 순번 — 늦게 온 옛 응답은 버린다
let runtimeTimer = null;
let lastPhase = "";               // 직전 status의 "overall|in" — 바뀌면 실행 정보를 다시 읽는다

/** 표시등 하나의 HTML — 라벨 ■ 낱말(초기값 꺼짐). LLM은 옆에 실행 백엔드 라벨, 클라이언트 연결은 연결 수 자리를 둔다.
 * 문구는 고정 목록(LAMPS)뿐. */
function lampHtml(l) {
  return `<span class="lamp" id="lamp-${l.key}">${t(l.label)} <b id="st-${l.key}" class="st-stopped">■</b> ` +
    `<span id="st-${l.key}-word" class="lamp-word">${t(serviceState("stopped").word)}</span>` +
    (l.key === "llm" ? ` <span id="st-llm-backend" class="muted"></span>` : "") +
    (l.key === "out" ? ` <span id="st-out-count" class="lamp-word" title="${t("메인 서버에 붙어 있는 캐릭터 앱 수")}"></span>` : "") +
    `</span>`;
}

/** 카드 HTML — 표시등 6개와 실행 정보 줄. */
export function cardHtml() {
  return `
    <div class="card" id="logs-server-state">
      <h3>${t("서버 상태")}</h3>
      <div class="row mon-lamps">${LAMPS.map(lampHtml).join("")}</div>
      <div class="row"><span id="logs-runtime" class="muted mon-runtime"></span></div>
    </div>`;
}

/** ws status·탭 표시·주기 조회를 배선하고 부팅 스냅샷으로 첫 화면을 그린다. logs.js init이 탭을 그린 뒤 부른다(state = /api/state). */
export function init(state) {
  // 탭을 열 때 바로 한 번, 보이는 동안은 5초마다(창이 가려져 있으면 쉰다) — main.js가 탭 전환마다 oma:tab-shown을 쏜다
  window.addEventListener("oma:tab-shown", (e) => {
    if (e.detail && e.detail.tab === "logs") refreshRuntime();
  });
  if (runtimeTimer === null) {
    runtimeTimer = setInterval(() => { if (logsShown()) refreshRuntime(); }, RUNTIME_REFRESH_MS);
  }
  on("status", applyStatus);
  applyStatus((state && state.status) || {});
}

/** '기록·진단' 탭이 지금 보이는가 — 탭 구역이 활성이고 창이 가려지지 않았다(logs/usage.js와 같은 판정). */
function logsShown() {
  const section = document.getElementById("tab-logs");
  return Boolean(section && section.classList.contains("active")) && !document.hidden;
}

/** ws "status" — 표시등(색·낱말·풍선)과 실행 백엔드 라벨. 상태가 바뀌었고 이 탭이 보이면 실행 정보를 바로 다시 읽는다. */
function applyStatus(s) {
  if (!s) return;
  const phase = `${s.overall}|${s.in}`;
  if (phase !== lastPhase) {
    lastPhase = phase;
    if (logsShown()) refreshRuntime();
  }
  for (const lamp of LAMPS) {
    const b = document.getElementById(`st-${lamp.key}`);
    if (!b) continue;
    // error_hint면 정지 전이라도 수신·클라이언트 연결을 오류로 (mark_error_hint 재현)
    const raw = (s.error_hint && (lamp.key === "in" || lamp.key === "out")) ? "error" : s[lamp.key];
    const info = serviceState(raw, lamp.key === "out");
    const word = t(info.word);
    b.className = info.cls;
    const wordEl = document.getElementById(`st-${lamp.key}-word`);
    if (wordEl) wordEl.textContent = word;
    const box = document.getElementById(`lamp-${lamp.key}`);
    if (box) box.title = `${t(lamp.desc)} — ${word}`;
  }

  // 실행 중인 LLM 백엔드 라벨 (스펙 2026-09-07 §5-3).
  // 여기는 한 줄짜리 상태 표시라 사용자가 할 일이 있는 사유만 붙인다 — 폴백은 CUDA로
  // 뜨려다 실패했다는 뜻이라 알려야 하고, 나머지(설정·자동·CUDA 미설치·이 OS는 Vulkan만
  // 지원·선택 GPU 없음)는 정상 동작의 설명일 뿐이라 "CUDA를 깔라"는 재촉으로 읽힌다.
  // LLM 탭에도 같은 취지의 억제 규칙이 있다 (Ui/web/js/tabs/llm.js applyBackendStatus —
  // 탭끼리는 서로 import하지 않으므로 각 파일이 자기 목록을 갖는다).
  const lb = document.getElementById("st-llm-backend");
  if (!lb) return;
  const b = s.llm_backend;
  // API 모드는 error여도 라벨을 보인다 — 사유(키 없음·인증 실패·도달 불가)가 곧 힌트다
  if (b && b.active === "api") {
    lb.textContent = tMsg(b, "label") + (b.reason && s.llm === "error" ? ` · ${tMsg(b, "reason")}` : "");
    return;
  }
  const showReason = Boolean(b && b.reason && b.reason.startsWith("CUDA 실패로 폴백")); // loc-ignore — 서버 원문 비교
  lb.textContent = (b && b.active && s.llm !== "stopped" && s.llm !== "error")
    ? `${tMsg(b, "label")}${showReason ? " · " + tMsg(b, "reason") : ""}`
    : "";
}

// GET /api/server/runtime — {running, clients, client_list, model, context, mode, port_conflicts}. 늦게 온 옛 응답은 버린다.
/** 실행 정보를 다시 읽어 연결 수·실행 정보 줄을 그린다. 실패는 조용히 넘긴다(다음 주기에 다시 읽는다). */
async function refreshRuntime() {
  const seq = ++runtimeSeq;
  let data;
  try {
    data = await api.get("/api/server/runtime");
  } catch (_) {
    return;
  }
  if (seq !== runtimeSeq) return;
  renderRuntime(data);
}

/** 실행 정보 줄("모델: … · 컨텍스트 N 토큰")과 클라이언트 연결 수. 서버가 꺼져 있으면 비운다. 서버 값은 textContent로만. */
function renderRuntime(d) {
  const line = document.getElementById("logs-runtime");
  const count = document.getElementById("st-out-count");
  const up = Boolean(d && d.running);
  if (line) {
    const parts = [];
    if (up && d.model) parts.push(t("모델: {0}", d.model));
    if (up && d.context) parts.push(t("컨텍스트 {0} 토큰", fmtInt(d.context)));
    line.textContent = parts.join(" · ");
  }
  if (count) count.textContent = up && d.clients !== null && d.clients !== undefined ? `(${d.clients})` : "";
}

/** 정수를 천 단위 구분 문자열로(실행 정보 줄의 컨텍스트 토큰 수). */
function fmtInt(n) { return Number(n || 0).toLocaleString("ko-KR"); }
```

`OpenMascotAI_Server/Ui/web/js/tabs/logs.js`(Edit 도구) — 머리 주석:

바꾸기 전:
```javascript
// 위에서부터 진단([진단 정보 복사]·[진단 묶음 저장]) · System 로그 · LLM 로그 · GPU 사용량 · API 사용량(API 모드에서만) · 웹 검색
// 시험 — 모두 다른 탭에서 옮겨 왔다(2단계, 동작 그대로).
```
바꾼 뒤:
```javascript
// 위에서부터 서버 상태(표시등 6개·실행 백엔드·실행 정보 — logs/server_state.js) · 진단([진단 정보 복사]·[진단 묶음 저장]) · System 로그 ·
// LLM 로그 · GPU 사용량 · API 사용량(API 모드에서만) · 웹 검색 시험 — 모두 다른 탭에서 옮겨 왔다(2단계·홈 단계, 동작 그대로).
```

바꾸기 전:
```javascript
//   · 진단 두 버튼 — 홈(모니터링) 상태 카드의 같은 버튼과 같은 동작이다. 진단 줄·준비 점검을 모으는 쪽이 모니터링이고 모니터링이
```
바꾼 뒤:
```javascript
//   · 진단 두 버튼 — 홈 '문제' 카드의 같은 버튼과 같은 동작이다. 진단 줄·준비 점검을 모으는 쪽이 모니터링(홈)이고 모니터링이
```

바꾸기 전:
```javascript
//     from other tabs without behaviour changes. Other modules import appendLog; main.js boots this module first.
```
바꾼 뒤:
```javascript
//     from other tabs without behaviour changes, under the server-state card (six raw lamps, backend, runtime line — moved from
//     the home tab). Other modules import appendLog; main.js boots this module first.
```

import와 카드 자리·배선:

바꾸기 전:
```javascript
import * as diagLog from "./logs/diag_log.js";
import * as usage from "./logs/usage.js";
```
바꾼 뒤:
```javascript
import * as diagLog from "./logs/diag_log.js";
import * as serverState from "./logs/server_state.js";
import * as usage from "./logs/usage.js";
```

바꾸기 전:
```javascript
  document.getElementById("tab-logs").innerHTML = `
    <div class="card" id="logs-diag">
```
바꾼 뒤:
```javascript
  document.getElementById("tab-logs").innerHTML = `
    ${serverState.cardHtml()}
    <div class="card" id="logs-diag">
```

바꾸기 전:
```javascript
  usage.init(state);                 // GPU·API 사용량 카드(ws gpu·status, 이 탭이 보이는 동안 30초 주기)
}
```
바꾼 뒤:
```javascript
  usage.init(state);                 // GPU·API 사용량 카드(ws gpu·status, 이 탭이 보이는 동안 30초 주기)
  serverState.init(state);           // 서버 상태 카드(표시등·실행 백엔드 — ws status, 실행 정보는 이 탭이 보이는 동안 5초 주기)
}
```

- [ ] **Step 6: '켜는 방법' 카드 — `client_screens.js`·`panel_prefs.cardHtml`**

`OpenMascotAI_Server/Ui/web/js/client_screens.js`를 Write 도구로 만든다.

```javascript
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/client_screens.js
// 관리 패널 문구가 가리키는 캐릭터 앱 화면 이름(스펙 2026-10-13 control-panel-ui §11) — 캐릭터 앱 화면을 고치는 덩어리 2에서 이름이
// 바뀌면 여기만 맞춘다(영어는 캐릭터 앱 번역 표 OpenMascotAI_Client/Assets/Resources/Localization/en.json과 같은 말로 둔다). 원문 —
// 모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다, 쓰는 곳에서 t(). 아직 쓰지 않는 이름(트레이의 '마이크'·설정 '음성' 탭의
// '내 목소리만 듣기'·'대화 기록' 창)은 그 문구를 쓰는 탭별 기본 화면 단계에서 더한다. 아무것도 import하지 않는다.
// 부르는 곳: tabs/monitoring/panel_prefs.js(홈 '켜는 방법' 카드).
// EN: Character-app screen names the control panel's text refers to — one place to update when the app renames them.
// ──────────────────────────────────────────────────────────────────────────────
export const CLIENT_SCREENS = {
  etcTab: "기타", // loc-key — 캐릭터 앱 설정 창의 '기타' 탭(영어 Other)
  autostart: "시작 시 자동 실행", // loc-key — 그 탭의 자동 실행 칸(영어 Run on startup)
};
```

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring/panel_prefs.js`(Edit 도구) — 머리 주석·import:

바꾸기 전:
```javascript
// 모니터링 탭의 자동 시작 두 칸 — [설정 적용]을 거치지 않고 누르는 즉시 저장한다(서버 재시작 없음, data/ui_prefs.json).
//   · 자동 시작(보고서 F11, 결정 G10 — 둘 다 기본 꺼짐): 상태 카드 아래 줄의 [관리 패널을 켜면 서버도 시작]·[Windows에 로그인하면
```
바꾼 뒤:
```javascript
// 홈 '켜는 방법' 카드(스펙 2026-10-13 control-panel-ui §3-1) — 자동 시작 두 칸은 [설정 적용]을 거치지 않고 누르는 즉시 저장한다
// ('바로 저장' 표시 — 서버 재시작 없음, data/ui_prefs.json). 아래 한 줄은 캐릭터 앱은 따로 켠다는 안내(화면 이름은 client_screens.js).
//   · 자동 시작(보고서 F11, 결정 G10 — 둘 다 기본 꺼짐): [관리 패널을 켜면 서버도 시작]·[Windows에 로그인하면
```

바꾸기 전:
```javascript
// 부르는 곳: tabs/monitoring.js(autostartRowHtml을 카드에 넣고 init을 부른다).
// EN: Auto-start preferences on the monitoring tab that save on click (no Apply, no restart) — start the server with the panel
```
바꾼 뒤:
```javascript
// 부르는 곳: tabs/monitoring.js(cardHtml을 홈에 넣고 init을 부른다).
// EN: The home's "How it starts" card — auto-start preferences that save on click (no Apply, no restart) — start the server with the panel
```

바꾸기 전:
```javascript
import { api } from "../../api.js";
import { t, tErr } from "../../i18n.js";
```
바꾼 뒤:
```javascript
import { api } from "../../api.js";
import { CLIENT_SCREENS } from "../../client_screens.js";
import { t, tErr } from "../../i18n.js";
```

카드 HTML을 더하고, 칸 풍선의 옛 이름("메인 서버")을 고친다:

바꾸기 전:
```javascript
/** 상태 카드 아래 줄 — 자동 시작 두 칸과 다시 등록 안내(처음엔 숨김). 고정 문구뿐. */
export function autostartRowHtml() {
  return `
      <div class="row mon-autostart">
        <label title="${t("관리 패널을 켤 때 필수 파일과 대화 모델이 준비돼 있으면 메인 서버도 함께 시작합니다. 바로 저장됩니다.")}"><input type="checkbox" id="mon-autostart-server"> ${t("관리 패널을 켜면 서버도 시작")}</label>
```
바꾼 뒤:
```javascript
/** 홈 '켜는 방법' 카드 — '바로 저장' 표시·자동 시작 두 칸·캐릭터 앱은 따로 켠다는 안내(스펙 2026-10-13 control-panel-ui §3-1). 고정 문구뿐. */
export function cardHtml() {
  return `
    <div class="card" id="mon-startup">
      <div class="row card-head"><h3>${t("켜는 방법")}</h3>
        <span class="save-badge" title="${t("누르는 즉시 저장됩니다 — [설정 적용]을 누르지 않아도 됩니다")}">${t("바로 저장")}</span></div>
      ${autostartRowHtml()}
      <p class="card-note">${t("캐릭터 앱은 따로 켭니다 — 캐릭터 앱 설정 '{0}' 탭의 '{1}'을 켜 두면 Windows에 로그인할 때 함께 켜집니다", t(CLIENT_SCREENS.etcTab), t(CLIENT_SCREENS.autostart))}</p>
    </div>`;
}

/** 자동 시작 두 칸과 다시 등록 안내(처음엔 숨김) — cardHtml이 넣는다. 고정 문구뿐. */
export function autostartRowHtml() {
  return `
      <div class="row mon-autostart">
        <label title="${t("관리 패널을 켤 때 필요한 파일과 대화 모델이 준비돼 있으면 서버도 함께 시작합니다. 바로 저장됩니다.")}"><input type="checkbox" id="mon-autostart-server"> ${t("관리 패널을 켜면 서버도 시작")}</label>
```

- [ ] **Step 7: `monitoring.js`가 상태 카드를 쓰게 하기**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js`(Edit 도구) — 머리 주석(둘째 줄부터 EN 끝 줄까지):

바꾸기 전:
```javascript
// Ui/web/js/tabs/monitoring.js
// 홈(사이드바 data-tab="monitoring") — 서버 시작/중지/재시작 버튼·상태 표시등(이름 ■ 낱말 + 설명 툴팁).
// 그 위로 상황별 카드 둘 — DB 열기 실패(복원 안내), 시작하기(첫 실행 준비 ①~④, GET /api/setup-check — 보고서 U8). 상태 카드 아래 줄은
// 실행 정보(클라이언트 연결 수·올라간 모델·컨텍스트, GET /api/server/runtime를 몇 초마다), 그 아래 "접속:" 줄(기기 이름·종류·주소·
// 접속 시간 — 스펙 2026-10-13, 표시 규칙은 client_list.js)과 자동 시작 두 칸(바로 저장, monitoring/panel_prefs.js — F11).
// 상태 카드 바로 아래 '문제' 카드(monitoring/problem_card.js — 상태 스냅샷의 구조화된 진단 status.diagnosis, 스펙 2026-10-13
// control-panel-ui §3-3)에 [진단 정보 복사](monitoring/diag_copy.js — U19)·[진단 묶음 저장](monitoring/diag_bundle.js — F12)이 있다.
// [시작]은 같은 준비 점검으로 빠진 것이 있으면 먼저 묻는다. 다른 탭으로 가는 버튼은 goto.js(main.js가 연다).
// 관리 패널 2단계(스펙 2026-10-13 control-panel-ui §2)에서 옮긴 것 — System/LLM 로그·진단 로그 파일·GPU·API 사용량은 '기록·진단'
// (tabs/logs.js), 다른 기기에서 접속은 '기기 연결'(tabs/devices.js), 로컬/API 전환·저사양은 대화 모델 탭 맨 위
// (tabs/llm/provider_mode.js). '기록·진단' 탭의 진단 두 버튼은 window 이벤트(oma:diag-copy·oma:diag-bundle)로 이 모듈이 처리한다
// (받았다는 표시 detail.handled를 남긴다 — 없으면 logs.js가 알린다).
// main.js가 init(state)·onSaved(result)를 부른다(설정 키 없음). 안내 줄은 logs.js의 appendLog로 System 로그창에 남긴다.
// EN: Home tab (data-tab "monitoring") — server start/stop/restart and status lamps, the DB-failure card, the first-run
//     "getting started" checklist (asks before [Start] when something is missing), runtime info and the "Connected:" device
//     line, the auto-start toggles and the "Problem" card for status.diagnosis with "copy diagnostics" / "save diagnostics
//     bundle" (also requested from the logs tab through window events). Phase 2 moved the logs and GPU/API usage to the logs
//     tab, remote access to the devices tab and the local/API switch to the chat-model tab's top card. main.js calls
//     init(state) and onSaved(result).
```
바꾼 뒤:
```javascript
// Ui/web/js/tabs/monitoring.js
// 홈(사이드바 data-tab="monitoring") — 위에서부터 DB 열기 실패 카드(복원 안내), 시작하기(첫 실행 준비 ①~④, GET /api/setup-check —
// 보고서 U8), 상태 카드(monitoring/status_card.js — 큰 문장·점 색·[시작]/[중지]/[다시 시도]·[다시 시작]·부품 줄, 스펙 2026-10-13
// control-panel-ui §3-1)와 그 안 "접속:" 줄(기기 이름·종류·주소·접속 시간 — 표시 규칙은 client_list.js), '문제' 카드
// (monitoring/problem_card.js — 상태 스냅샷의 구조화된 진단 status.diagnosis, §3-3 — [진단 정보 복사](monitoring/diag_copy.js — U19)·
// [진단 묶음 저장](monitoring/diag_bundle.js — F12)), '켜는 방법' 카드(자동 시작 두 칸 — 바로 저장, monitoring/panel_prefs.js — F11).
// 실행 정보(GET /api/server/runtime — 연결 수·접속 기기)는 홈이 보이는 동안 몇 초마다 읽는다. 저장된 설정은 읽기만 한다(applyConfig —
// 목소리·음성 인식을 끈 설정이면 부품 줄에 '사용 안 함', [설정 적용] 뒤 GET /api/config로 다시 읽는다).
// [시작]은 같은 준비 점검으로 빠진 것이 있으면 먼저 묻는다. 다른 탭으로 가는 버튼은 goto.js(main.js가 연다).
// 관리 패널 2단계·홈 단계에서 옮긴 것 — System/LLM 로그·진단 로그 파일·GPU·API 사용량·표시등 6개·실행 백엔드·실행 정보 줄은
// '기록·진단'(tabs/logs.js), 다른 기기에서 접속은 '기기 연결'(tabs/devices.js), 로컬/API 전환·저사양은 대화 모델 탭 맨 위
// (tabs/llm/provider_mode.js). '기록·진단' 탭의 진단 두 버튼은 window 이벤트(oma:diag-copy·oma:diag-bundle)로 이 모듈이 처리한다
// (받았다는 표시 detail.handled를 남긴다 — 없으면 logs.js가 알린다).
// main.js가 init(state)·applyConfig(config)·onSaved(result)를 부른다(저장할 설정 키 없음). 안내 줄은 logs.js의 appendLog로 System 로그창에.
// EN: Home tab (data-tab "monitoring") — the DB-failure card, the first-run "getting started" checklist (asks before [Start] when
//     something is missing), the status card (headline, start/stop/retry/restart, plain-word parts row, connected devices),
//     the "Problem" card for status.diagnosis with "copy diagnostics" / "save diagnostics bundle" (also requested from the logs
//     tab through window events) and the "How it starts" auto-start card. Reads (never saves) the saved settings it needs.
//     main.js calls init(state), applyConfig(config) and onSaved(result).
```

import — 표시등이 없어져 `serviceState`를 쓰지 않는다:

바꾸기 전:
```javascript
import { serviceState } from "../service_state.js";
import { appendLog } from "./logs.js";
```
바꾼 뒤:
```javascript
import { appendLog } from "./logs.js";
```

바꾸기 전:
```javascript
import * as problemCard from "./monitoring/problem_card.js";
import { t, tErr, tMsg } from "../i18n.js";
```
바꾼 뒤:
```javascript
import * as problemCard from "./monitoring/problem_card.js";
import * as statusCard from "./monitoring/status_card.js";
import { t, tErr, tMsg } from "../i18n.js";
```

표시등 표·버튼 사양 표를 지우고, 상태 카드가 쓸 상태 변수를 둔다:

바꾸기 전:
```javascript
// 상태 표시등(보고서 U4) — 서버 스냅샷 키·라벨·설명. 색만으로 말하지 않게 옆에 낱말(실행 중·준비 중·꺼짐·오류 등)을
// 붙이고 설명은 툴팁으로. "out"은 캐릭터 앱이 메인 서버에 붙어 있는지라 "클라이언트 연결"(연결됨/없음)로 부른다.
// 라벨·설명은 원문 — 그릴 때 t()
const LAMPS = [
  { key: "in", label: "수신", desc: "메인 서버 — 캐릭터 앱의 요청을 받습니다" }, // loc-key
  { key: "out", label: "클라이언트 연결", desc: "캐릭터 앱이 메인 서버에 연결돼 있는지" }, // loc-key
  { key: "llm", label: "LLM", desc: "대화 모델(이 PC의 llama-server 또는 외부 API)" }, // loc-key
  { key: "tts", label: "TTS", desc: "음성 합성" }, // loc-key
  { key: "asr", label: "음성인식", desc: "음성인식 (Qwen3-ASR)" }, // loc-key
  { key: "audio", label: "오디오", desc: "음성 파일 서버 — 합성한 소리를 캐릭터 앱에 보냅니다" }, // loc-key
];
// overall → 버튼 사양 (ServerStatusView.update_controls mapping 그대로). 라벨은 원문 — 그릴 때 t(spec.label)
const BTN_MAP = {
  "stopped":            { label: "시작",      startEnabled: true,  restartEnabled: false }, // loc-key
  "running(process)":   { label: "중지",      startEnabled: true,  restartEnabled: true }, // loc-key
  "running(booting)":   { label: "중지",      startEnabled: true,  restartEnabled: false }, // loc-key
  "running(ready)":     { label: "중지",      startEnabled: true,  restartEnabled: true }, // loc-key
  "restarting":         { label: "재시작중…", startEnabled: false, restartEnabled: false }, // loc-key
  "오류 발생":          { label: "시작",      startEnabled: true,  restartEnabled: false }, // loc-ignore — 서버 상태값 키(라벨 "시작"은 위 줄의 키)
};

let running = false;
```
바꾼 뒤:
```javascript
let running = false;             // 메인 서버 프로세스가 살아 있는가(ws "status".running) — [시작]/[중지]를 가른다
let lastStatus = null;           // 마지막 상태 스냅샷 — 저장된 설정·연결 수가 바뀌면 상태 카드를 다시 그린다
let lastClients = null;          // 실행 정보의 캐릭터 앱 연결 수(모르면 null) — 부품 줄 '캐릭터 앱'
// 저장된 설정 중 홈이 쓰는 값(applyConfig·저장 뒤 GET /api/config) — 모르면 undefined(켜져 있는 것으로 본다)
const savedCfg = { voiceOn: undefined, asrOn: undefined };
```

표시등 HTML 함수를 지운다:

바꾸기 전:
```javascript
/** 표시등 하나의 HTML — 라벨 ■ 낱말(초기값 꺼짐). LLM은 옆에 실행 백엔드 라벨, 클라이언트 연결은 연결 수 자리를 둔다.
 * 문구는 고정 목록(LAMPS)뿐. */
function lampHtml(l) {
  return `<span class="lamp" id="lamp-${l.key}">${t(l.label)} <b id="st-${l.key}" class="st-stopped">■</b> ` +
    `<span id="st-${l.key}-word" class="lamp-word">${t(serviceState("stopped").word)}</span>` +
    (l.key === "llm" ? ` <span id="st-llm-backend" class="muted"></span>` : "") +
    (l.key === "out" ? ` <span id="st-out-count" class="lamp-word" title="${t("메인 서버에 붙어 있는 캐릭터 앱 수")}"></span>` : "") +
    `</span>`;
}

/**
```
바꾼 뒤:
```javascript
/**
```

옛 상태 카드 자리에 새 상태 카드(안에 "접속:" 줄)·'문제' 카드·'켜는 방법' 카드:

바꾸기 전:
```javascript
    <div class="card">
      <div class="row">
        <button id="mon-startstop">${t("시작")}</button>
        <button id="mon-restart" disabled>${t("재시작")}</button>
      </div>
      <div class="row mon-lamps">${LAMPS.map(lampHtml).join("")}</div>
      <div class="row"><span id="mon-runtime" class="muted mon-runtime"></span></div>
      <div class="row" id="mon-clients-row" hidden><span id="mon-clients" class="muted mon-runtime"
        title="${t("메인 서버에 붙어 있는 기기 — 이름은 기기가 보낸 컴퓨터 이름, 없으면 접속 주소. 이름에 마우스를 올리면 종류·주소·접속 시간이 보입니다.")}"></span></div>
      ${panelPrefs.autostartRowHtml()}
    </div>
    ${problemCard.cardHtml()}`;
```
바꾼 뒤:
```javascript
    ${statusCard.cardHtml(clientsRowHtml())}
    ${problemCard.cardHtml()}
    ${panelPrefs.cardHtml()}`;
```

설정 저장 결과 — 저장값도 다시 읽는다:

바꾸기 전:
```javascript
/** 모듈 계약 — 설정 저장 결과(main.js). 저장에 성공했으면 모델·캐릭터 준비가 바뀌었을 수 있어 시작하기 카드를 다시 점검한다.
 * 이 탭에는 설정 키가 없다(다른 기기 접속 카드와 그 키는 '기기 연결' 탭 — tabs/devices.js). */
export function onSaved(result) {
  if (result && result.ok) scheduleSetupCheck();
}
```
바꾼 뒤:
```javascript
/** 모듈 계약 — 설정 저장 결과(main.js). 저장에 성공했으면 모델·캐릭터 준비와 홈이 쓰는 저장값(목소리·음성 인식 사용 등)이 바뀌었을 수
 * 있어 시작하기 카드를 다시 점검하고 저장된 설정을 다시 읽는다. 이 탭에는 저장할 설정 키가 없다(collectConfig 없음). */
export function onSaved(result) {
  if (!result || !result.ok) return;
  scheduleSetupCheck();
  refreshConfig();
}
```

실행 정보 — 모델·컨텍스트 줄은 '기록·진단' 탭으로 갔고, 홈은 연결 수(부품 줄)와 "접속:" 줄만 쓴다:

바꾸기 전:
```javascript
/** 실행 정보를 다시 읽어 상태 카드 아래 줄·클라이언트 수를 갱신한다. 실패는 조용히 넘긴다(곁가지). */
```
바꾼 뒤:
```javascript
/** 실행 정보를 다시 읽어 캐릭터 앱 연결 수·"접속:" 줄을 갱신한다. 실패는 조용히 넘긴다(곁가지). */
```

바꾸기 전:
```javascript
/** 실행 정보 줄("모델: … · 컨텍스트 N 토큰")·클라이언트 연결 수·"접속:" 기기 줄을 그린다. 서버가 꺼져 있으면 줄을 비운다. */
function renderRuntime(d) {
  const line = document.getElementById("mon-runtime");
  const count = document.getElementById("st-out-count");
  const up = Boolean(d && d.running);
  if (line) {
    const parts = [];
    if (up && d.model) parts.push(t("모델: {0}", d.model));
    if (up && d.context) parts.push(t("컨텍스트 {0} 토큰", fmtInt(d.context)));
    line.textContent = parts.join(" · ");
  }
  if (count) count.textContent = up && d.clients !== null && d.clients !== undefined ? `(${d.clients})` : "";
  renderClients(up && Array.isArray(d.client_list) ? d.client_list : []);
}
```
바꾼 뒤:
```javascript
/** 실행 정보 — 캐릭터 앱 연결 수(부품 줄)와 "접속:" 기기 줄을 그린다. 서버가 꺼져 있으면 비운다(올라간 모델·컨텍스트 줄은 '기록·진단' 탭). */
function renderRuntime(d) {
  const up = Boolean(d && d.running);
  lastClients = up && Number.isInteger(d.clients) ? d.clients : null;
  renderClients(up && Array.isArray(d.client_list) ? d.client_list : []);
  renderStatus();
}
```

"접속:" 줄 자리 HTML(상태 카드 안에 들어간다)을 더하고, 서명 주석의 옛 이름을 고친다:

바꾸기 전:
```javascript
// 이름·종류·접속 시간 문구는 client_list.js(기기 연결 탭과 같은 규칙)

let clientsSig = "";   // 지금 그려진 "접속:" 줄의 서명 — 같으면 DOM을 건드리지 않는다(5초 갱신이 떠 있는 풍선을 지우지 않게, tabs/logs/usage.js의 gpuSig와 같은 방식)
```
바꾼 뒤:
```javascript
// 이름·종류·접속 시간 문구는 client_list.js(기기 연결 탭과 같은 규칙)

/** "접속:" 줄 자리(처음엔 숨김) — 상태 카드(status_card.js)가 부품 줄 아래에 넣는다. 고정 문구뿐. */
function clientsRowHtml() {
  return `
      <div class="row" id="mon-clients-row" hidden><span id="mon-clients" class="muted mon-runtime"
        title="${t("메인 서버에 붙어 있는 기기 — 이름은 기기가 보낸 컴퓨터 이름, 없으면 접속 주소. 이름에 마우스를 올리면 종류·주소·접속 시간이 보입니다.")}"></span></div>`;
}

let clientsSig = "";   // 지금 그려진 "접속:" 줄의 서명 — 같으면 DOM을 건드리지 않는다(5초 갱신이 떠 있는 풍선을 지우지 않게, gpu_meter.js와 같은 방식)
```

상태 핸들러 — 버튼·표시등·실행 백엔드를 직접 그리던 부분을 상태 카드 그리기로 바꾸고, 저장값 읽기를 더한다(파일 끝의 숫자 표기 도우미도 지운다):

바꾸기 전:
```javascript
/** ws "status" 핸들러 — 버튼 사양·상태 표시등(색·낱말·툴팁)·LLM 백엔드 라벨을 갱신한다. */
function applyStatus(s) {
  running = s.running;
  problemCard.render(s.diagnosis);   // 구조화된 진단 — 새 기동·사용자 정지 때 서버가 지운다(카드도 사라진다)
  // 상태가 바뀌면 실행 정보(클라이언트 수·모델·포트 충돌)를 곧바로 다시 읽는다. 메인 서버가 준비(수신 running(ready))까지
  // 간 세션은 시작하기 카드를 끝낸다(다시 꺼도 이번 세션에는 띄우지 않는다)
  const phase = `${s.overall}|${s.in}`;
  if (phase !== lastOverall) {
    lastOverall = phase;
    refreshRuntime();
  }
  if (s.in === "running(ready)") setupStarted = true;
  renderSetup();
  const spec = BTN_MAP[s.overall] || BTN_MAP["stopped"];
  const btn = document.getElementById("mon-startstop");
  btn.textContent = t(spec.label);
  btn.disabled = !spec.startEnabled;
  document.getElementById("mon-restart").disabled = !spec.restartEnabled;
  for (const lamp of LAMPS) {
    const b = document.getElementById(`st-${lamp.key}`);
    if (!b) continue;
    // error_hint면 정지 전이라도 수신·클라이언트 연결을 오류로 (mark_error_hint 재현)
    const raw = (s.error_hint && (lamp.key === "in" || lamp.key === "out")) ? "error" : s[lamp.key];
    const info = serviceState(raw, lamp.key === "out");
    const word = t(info.word);
    b.className = info.cls;
    const wordEl = document.getElementById(`st-${lamp.key}-word`);
    if (wordEl) wordEl.textContent = word;
    const box = document.getElementById(`lamp-${lamp.key}`);
    if (box) box.title = `${t(lamp.desc)} — ${word}`;
  }

  // 실행 중인 LLM 백엔드 라벨 (스펙 2026-09-07 §5-3).
  // 여기는 한 줄짜리 상태 표시라 사용자가 할 일이 있는 사유만 붙인다 — 폴백은 CUDA로
  // 뜨려다 실패했다는 뜻이라 알려야 하고, 나머지(설정·자동·CUDA 미설치·이 OS는 Vulkan만
  // 지원·선택 GPU 없음)는 정상 동작의 설명일 뿐이라 "CUDA를 깔라"는 재촉으로 읽힌다.
  // LLM 탭에도 같은 취지의 억제 규칙이 있다 (Ui/web/js/tabs/llm.js applyBackendStatus —
  // 탭끼리는 서로 import하지 않으므로 각 파일이 자기 목록을 갖는다).
  const lb = document.getElementById("st-llm-backend");
  if (!lb) return;
  const b = s.llm_backend;
  // API 모드는 error여도 라벨을 보인다 — 사유(키 없음·인증 실패·도달 불가)가 곧 힌트다
  if (b && b.active === "api") {
    lb.textContent = tMsg(b, "label") + (b.reason && s.llm === "error" ? ` · ${tMsg(b, "reason")}` : "");
    return;
  }
  const showReason = Boolean(b && b.reason && b.reason.startsWith("CUDA 실패로 폴백")); // loc-ignore — 서버 원문 비교
  lb.textContent = (b && b.active && s.llm !== "stopped" && s.llm !== "error")
    ? `${tMsg(b, "label")}${showReason ? " · " + tMsg(b, "reason") : ""}`
    : "";
}

// ── 숫자 표기 ─────────────────────────────────────────────────────────────────
/** 정수를 천 단위 구분 문자열로(실행 정보 줄의 컨텍스트 토큰 수). */
function fmtInt(n) { return Number(n || 0).toLocaleString("ko-KR"); }
```
바꾼 뒤:
```javascript
/** ws "status" 핸들러 — 상태 카드(큰 문장·버튼·부품 줄)·'문제' 카드·시작하기 카드를 다시 그린다. */
function applyStatus(s) {
  running = s.running;
  lastStatus = s;
  problemCard.render(s.diagnosis);   // 구조화된 진단 — 새 기동·사용자 정지 때 서버가 지운다(카드도 사라진다)
  // 상태가 바뀌면 실행 정보(연결 수·접속 기기)를 곧바로 다시 읽는다. 메인 서버가 준비(수신 running(ready))까지
  // 간 세션은 시작하기 카드를 끝낸다(다시 꺼도 이번 세션에는 띄우지 않는다)
  const phase = `${s.overall}|${s.in}`;
  if (phase !== lastOverall) {
    lastOverall = phase;
    refreshRuntime();
  }
  if (s.in === "running(ready)") setupStarted = true;
  renderSetup();
  renderStatus();
}

/** 상태 카드를 마지막 상태·저장된 설정·연결 수로 다시 그린다(status_card.js). */
function renderStatus() {
  statusCard.render(lastStatus, { voiceOn: savedCfg.voiceOn, asrOn: savedCfg.asrOn, clients: lastClients });
}

// ── 저장된 설정(읽기만 한다) ─────────────────────────────────────────────────
// 이 탭은 설정을 저장하지 않는다(collectConfig 없음) — 부팅 때 main.js가 applyConfig로 저장값을 주고, [설정 적용]이 성공하면 onSaved가
// GET /api/config로 다시 읽는다(미적용 폼 변경은 들어가지 않는다 — 부품 줄은 서버가 실제로 쓰는 저장값을 따른다).
/** 모듈 계약 — 부팅 때 저장된 설정(main.js). 홈이 쓰는 값을 기억하고 상태 카드를 다시 그린다. */
export function applyConfig(config) {
  rememberConfig(config);
  renderStatus();
}

/** 켜고 끄는 설정값 — true·1·"1"·"true"면 켬. */
function flag(v) {
  return v === true || v === 1 || v === "1" || String(v).toLowerCase() === "true";
}

/** 설정 객체에서 홈이 쓰는 값을 기억한다 — 키가 없으면(옛 서버) 그 값은 그대로 둔다. */
function rememberConfig(c) {
  if (!c || typeof c !== "object") return;
  const has = (k) => Object.prototype.hasOwnProperty.call(c, k);
  if (has("TTS_MODE")) savedCfg.voiceOn = Number(c.TTS_MODE) !== 0;
  if (has("ASR_ENABLED")) savedCfg.asrOn = flag(c.ASR_ENABLED);
}

/** [설정 적용] 뒤 저장된 설정을 다시 읽어 상태 카드를 다시 그린다. 실패는 조용히 넘긴다(다음 저장·새로 읽기 때 맞춰진다). */
async function refreshConfig() {
  let cfg;
  try {
    cfg = await api.get("/api/config");
  } catch (_) {
    return;
  }
  rememberConfig(cfg && cfg.config);
  renderStatus();
}
```

- [ ] **Step 8: 모양(CSS)**

`OpenMascotAI_Server/Ui/web/css/style.css`(Edit 도구) — 표시등 구역 이름:

바꾸기 전:
```css
/* ── 탭: 모니터링 — 상태 표시등(이름 ■ 낱말, 보고서 U4) ───────────────────── */
```
바꾼 뒤:
```css
/* ── '기록·진단' 서버 상태 카드 — 상태 표시등(이름 ■ 낱말, 보고서 U4 — tabs/logs/server_state.js) ─────── */
```

상태 카드·'바로 저장' 표시 — 홈 구역 끝('문제' 카드 앞)에:

바꾸기 전:
```css
.mon-runtime:empty { display: none; }

```
바꾼 뒤:
```css
.mon-runtime:empty { display: none; }

/* 홈 상태 카드(tabs/monitoring/status_card.js, 스펙 2026-10-13 control-panel-ui §3-1) — 큰 문장·점 색·부품 줄 */
.status-card .status-line { font-size: 16px; font-weight: 600; }
.status-dot { width: 12px; height: 12px; flex: 0 0 auto; border-radius: 50%; background: var(--idle); }
.status-dot.dot-ready { background: var(--ok); }
.status-dot.dot-starting { background: var(--warn); }
.status-dot.dot-stopped { background: var(--idle); }
.status-dot.dot-failed, .status-dot.dot-problem { background: var(--err); }
.status-card .parts { gap: 6px 18px; }
.status-card .part { white-space: nowrap; }
.status-card .part-word { color: var(--muted); font-size: 12px; }
/* '바로 저장' 표시(공통 설계 §6-1 — [설정 적용] 없이 누르는 즉시 저장되는 칸 묶음, 홈 '켜는 방법' 카드) */
.save-badge {
  margin-left: 8px;
  padding: 1px 8px;
  border: 1px solid var(--accent);
  border-radius: 10px;
  color: #8fb4ff;
  font-size: 11px;
  font-weight: 600;
}

```

바꾸기 전:
```css
/* 모니터링 — 자동 시작 두 칸(tabs/monitoring/panel_prefs.js, F11) */
```
바꾼 뒤:
```css
/* 홈 '켜는 방법' 카드 — 자동 시작 두 칸(tabs/monitoring/panel_prefs.js, F11) */
```

- [ ] **Step 9: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

그다음 스크래치 폴더에 아래 내용의 `fill_home_task3.json`을 Write 도구로 만든다(`sync`는 없어진 버튼 사양 문구 — "재시작"·"재시작중…" 등 — 를 표에서 지운다).

```json
{
  "캐릭터 앱": "Character app",
  "서버가 꺼져 있습니다": "The server is off",
  "다시 시작": "Restart",
  "다시 시작하는 중…": "Restarting…",
  "서버를 켜지 못했습니다 — 아래 안내를 확인하세요": "The server couldn't start - see the note below",
  "서버를 켜지 못했습니다 — [다시 시도]를 눌러 보세요": "The server couldn't start - click [Try again]",
  "다시 시작하는 중… 잠시 기다려 주세요": "Restarting… please wait",
  "켜졌지만 서버 일부가 동작하지 않습니다 — [다시 시작]을 눌러 보세요": "The server is on, but part of it isn't working - click [Restart]",
  "켜졌지만 일부가 동작하지 않습니다 — 아래에서 '문제 있음'을 확인하세요": "The server is on, but something isn't working - look for 'problem' below",
  "켜는 중… 서버를 준비하고 있습니다": "Starting… getting the server ready",
  "켜는 중… 대화 모델을 불러오고 있습니다 (보통 수십 초)": "Starting… loading the chat model (usually under a minute)",
  "켜는 중… 목소리를 준비하고 있습니다": "Starting… getting the voice ready",
  "켜는 중… 음성 인식을 준비하고 있습니다": "Starting… getting speech recognition ready",
  "준비됐습니다 — 캐릭터와 대화할 수 있습니다": "Ready - you can talk to your character",
  "연결 없음": "none connected",
  "{0}대 연결됨": "{0} connected",
  "켜는 중": "starting",
  "준비됨": "ready",
  "문제 있음": "problem",
  "서버 상태": "Server state",
  "시작 시 자동 실행": "Run on startup",
  "켜는 방법": "How it starts",
  "바로 저장": "Saves instantly",
  "누르는 즉시 저장됩니다 — [설정 적용]을 누르지 않아도 됩니다": "Saved as soon as you click - no need to press [Apply settings]",
  "캐릭터 앱은 따로 켭니다 — 캐릭터 앱 설정 '{0}' 탭의 '{1}'을 켜 두면 Windows에 로그인할 때 함께 켜집니다": "The character app starts separately - turn on '{1}' on the '{0}' tab of its settings to open it when you sign in to Windows",
  "관리 패널을 켤 때 필요한 파일과 대화 모델이 준비돼 있으면 서버도 함께 시작합니다. 바로 저장됩니다.": "When the control panel opens, also start the server if the required files and the chat model are ready. Saved instantly."
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 10: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — `114 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): 새로 만들거나 고친 JS(`service_state.js`·`client_screens.js`·`tabs/monitoring/status_card.js`·`tabs/logs/server_state.js`·`tabs/logs.js`·`tabs/monitoring.js`·`tabs/monitoring/panel_prefs.js`)를 Node ESM 문법 검사.

- [ ] **Step 11: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/monitoring/status_card.js OpenMascotAI_Server/Ui/web/js/tabs/logs/server_state.js OpenMascotAI_Server/Ui/web/js/client_screens.js OpenMascotAI_Server/Ui/web/js/service_state.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring/panel_prefs.js OpenMascotAI_Server/Ui/web/js/tabs/logs.js OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 홈 상태 카드(큰 문장·점 색·시작/중지/다시 시도·다시 시작·쉬운 부품 줄)와 '켜는 방법' 카드 — 표시등 6개·실행 백엔드·실행 정보 줄은 '기록·진단' 서버 상태 카드로

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```


### Task 4: 상태 카드 정보 줄·연결된 캐릭터 앱·그래픽카드 메모리·외부 서비스 요금

상태 카드 아래쪽을 채운다(스펙 §3-1) — 정보 줄 "대화 모델: (폴더 이름) · 캐릭터 말투(LoRA): (이름) · 처리: 이 컴퓨터 / 외부 서비스(이름)"(외부 서비스면 말투 칸은 없다), 지금 '접속:' 줄을 "연결된 캐릭터 앱:"으로, 그래픽카드 메모리(카드마다 이름·"사용 5.2 / 24.0GB"·막대 — Task 1의 `gpu_meter.js`), 외부 서비스 모드면 "외부 서비스 요금: 오늘 약 $… · 이번 달 약 $…"(단가가 없으면 호출 횟수 — Task 1의 `usage_summary.js`, 홈이 보일 때만 30초마다). 2단계 최종 검토가 "기본 보기에 그래픽카드 메모리·API 비용이 하나도 없다 → 홈 단계 없이 배포 금지"라 한 두 가지다. 폴더·파일·기기·그래픽카드 이름은 사용자 데이터라 `data-user-text` 칸에 넣는다(기본 화면 글 검사에서 뺀다 — 스펙 §9-1). 모델 이름은 준비 점검(`/api/setup-check`의 `model.name`), 말투·서비스는 저장된 설정(`LORA_PATH`·`API_PRESET`, 서비스 이름표는 `GET /api/llm/presets`를 외부 서비스 모드일 때 한 번)에서 온다. 기기 종류 '글래스'는 용어대로 '안경'으로 바꾼다(2단계 최종 검토 — 기기 연결 탭도 같은 규칙을 쓴다).

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/resources.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/status_card.js` (정보 줄 `renderInfo`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js` (정보 줄 값·서비스 이름표, 자원 줄, "연결된 캐릭터 앱:")
- Modify: `OpenMascotAI_Server/Ui/web/js/client_list.js` (글래스 → 안경)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css`
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구).

```python


def test_home_status_card_info_apps_and_resources():
    """홈 상태 카드 아래쪽(스펙 2026-10-13 control-panel-ui §3-1) — 정보 줄("대화 모델: 폴더 이름 · 캐릭터 말투(LoRA): 이름 · 처리: 이 컴퓨터 /
    외부 서비스(이름)" — 이름은 data-user-text), "연결된 캐릭터 앱:" 줄(지금 '접속:' 줄 — 기기 이름은 data-user-text), 그래픽카드 메모리
    (카드마다 한 줄·막대 — 공용 gpu_meter.js, 이름은 data-user-text), 외부 서비스 모드면 "오늘 약 $… · 이번 달 약 $…"(단가가 없으면
    호출 횟수 — 공용 usage_summary.js, 홈이 보일 때만 조회). 2단계 최종 검토: 기본 보기에 그래픽카드 메모리·외부 서비스 요금이 없으면 배포 금지."""
    card = _read("tabs/monitoring/status_card.js")
    for needle in ('id="mon-info"', "export function renderInfo(", 't("대화 모델:")', 't("캐릭터 말투(LoRA):")', 't("처리:")',
                   't("이 컴퓨터")', 't("외부 서비스 ({0})", info.service)', 't("없음 (원래 말투)")', 't("고르지 않음")',
                   "val.dataset.userText"):
        assert needle in card, f"status_card.js: {needle} 누락"
    assert "innerHTML" not in _fn_body(card, "export function renderInfo(") + _fn_body(card, "function addItem(")
    res = _read("tabs/monitoring/resources.js")
    for needle in ('id="mon-gpu-mem"', 'id="mon-api-cost-row" hidden', "createGpuMeter(", 'idPrefix: "mon-gpu-mem"',
                   "userText: true", 'fetchUsage("today")', 'fetchUsage("month")', "costSummary(", "usdText(",
                   't("외부 서비스 요금: 오늘 {0} · 이번 달 {1}"', 't("외부 서비스 사용: 오늘 {0}회 · 이번 달 {1}회"',
                   "homeShown()", "seq !== costSeq", 'provider_mode === "api"', '"oma:tab-shown"'):
        assert needle in res, f"resources.js: {needle} 누락"
    timer = res[res.index("costTimer = setInterval("):]
    assert "apiMode && homeShown()" in timer[:timer.index("COST_REFRESH_MS")], "요금은 홈이 보이고 API 모드일 때만 30초마다"
    assert "logs/usage.js" not in res and "/logs.js" not in res, "탭 모듈을 import하지 않는다(공용 도우미만)"
    mon = _read("tabs/monitoring.js")
    for needle in ("resources.html()", "resources.init(state)", "statusCard.renderInfo(", '"/api/llm/presets"', "LORA_PATH",
                   "API_PRESET", 't("연결된 캐릭터 앱:")', "item.dataset.userText"):
        assert needle in mon, f"monitoring.js: {needle} 누락"
    assert 't("접속:")' not in mon
    cl = _read("client_list.js")
    assert 't("안경")' in cl and "글래스" not in cl, "기기 종류는 용어대로 '안경'(스펙 §4-4)"
    css = _read_css("style.css")
    for needle in (".status-card .info-row", ".status-card .res"):
        assert needle in css, f"style.css: {needle} 누락"
```

`test_monitoring_lists_connected_clients_under_the_lamps` — 줄 머리글과 기기 종류 이름이 바뀐다:

바꾸기 전:
```python
    assert "row.hidden = true" in rc and "row.hidden = false" in rc and 't("접속:")' in rc
```
바꾼 뒤:
```python
    assert "row.hidden = true" in rc and "row.hidden = false" in rc and 't("연결된 캐릭터 앱:")' in rc
```

바꾸기 전:
```python
    assert 't("글래스")' in _fn_body(cl, "export function clientKindLabel(")
```
바꾼 뒤:
```python
    assert 't("안경")' in _fn_body(cl, "export function clientKindLabel(")
```

괄호 균형 목록에 새 모듈을 넣는다.

바꾸기 전:
```python
                "tabs/logs/server_state.js", "client_screens.js"):
```
바꾼 뒤:
```python
                "tabs/logs/server_state.js", "client_screens.js", "tabs/monitoring/resources.js"):
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider -k "info_apps_and_resources or connected_clients or balanced_brackets"`
Expected: FAIL — `3 failed`(`id="mon-info"`·`resources.js` 없음, `t("연결된 캐릭터 앱:")`·`t("안경")` 없음)

- [ ] **Step 3: 자원 줄 모듈 `resources.js` 만들기**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring/resources.js`를 Write 도구로 만든다.

```javascript
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/monitoring/resources.js
// 홈 상태 카드 아래쪽 자원 줄(스펙 2026-10-13 control-panel-ui §3-1) — 그래픽카드 메모리(카드마다 이름·"사용 5.2 / 24.0GB"·막대 — 공용
// gpu_meter.js, 부하·사용률·MB는 '기록·진단' 탭 카드)와, 외부 서비스(API) 모드일 때 "외부 서비스 요금: 오늘 약 $… · 이번 달 약 $…"
// (입력·출력 단가가 없으면 호출 횟수 — 공용 usage_summary.js). 요금은 홈이 보이는 동안(창이 가려지면 쉰다) 30초마다·API 모드가 된
// 순간·홈을 열 때 읽고, 늦게 온 옛 응답은 버린다. 그래픽카드 이름은 드라이버 값이라 data-user-text 칸에 textContent로만 넣는다.
// 부르는 곳: tabs/monitoring.js(html()을 상태 카드에 넣고 init(state)을 부른다).
// EN: The home status card's resource lines — graphics memory per card (shared gpu_meter.js) and, in API mode, today's and this
//     month's estimated cost (or call counts) from the shared usage fetch, polled while the home tab is visible.
// ──────────────────────────────────────────────────────────────────────────────
import { on } from "../../ws.js";
import { createGpuMeter } from "../../gpu_meter.js";
import { costSummary, fetchUsage, usdText } from "../../usage_summary.js";
import { t } from "../../i18n.js";

const COST_REFRESH_MS = 30_000;   // 홈이 보이고 API 모드일 때 요금을 다시 읽는 주기('기록·진단' 사용량 표와 같다)
let apiMode = false;              // 저장 모드가 API인가(ws "status".provider_mode) — 요금 줄이 보이는 조건
let costTimer = null;
let costSeq = 0;                  // 응답 순번 — 늦게 온 옛 응답이 새 줄을 덮지 않게
let meter = null;                 // 그래픽카드 메모리 줄(init이 만든다 — '기록·진단' 카드와 따로)

/** 자원 줄 HTML — 그래픽카드 메모리 머리글·줄 자리와 요금 줄(처음엔 숨김). 고정 문구뿐. */
export function html() {
  return `
      <div class="res" id="mon-res">
        <div class="res-title muted">${t("그래픽카드 메모리")}</div>
        <div id="mon-gpu-mem"></div>
        <div class="row" id="mon-api-cost-row" hidden><span id="mon-api-cost"
          title="${t("단가로 계산한 추정 금액입니다 — 실제 청구는 서비스 사이트에서 확인하세요")}"></span></div>
      </div>`;
}

/** 그래픽카드 줄·요금 조회를 배선하고 부팅 스냅샷으로 첫 화면을 그린다. monitoring.js init이 탭을 그린 뒤 부른다(state = /api/state). */
export function init(state) {
  meter = createGpuMeter(document.getElementById("mon-gpu-mem"), {
    idPrefix: "mon-gpu-mem", text: memoryText, userText: true,
    label: (info) => String(info.gpu_name || ""),
    empty: () => t("그래픽카드를 찾지 못했습니다"),
  });
  on("gpu", (payload) => meter(payload));   // 1초마다 — 구성이 바뀐 틱에만 줄을 다시 만든다
  meter(state && state.gpu);                // 첫 ws 틱(1초)까지 빈 줄로 두지 않는다
  // 홈을 열 때 바로 한 번, 보이는 동안 30초마다(창이 가려져 있으면 쉬고, 다시 보이면 바로 한 번) — 다른 탭을 보는 동안은 읽지 않는다
  window.addEventListener("oma:tab-shown", (e) => {
    if (e.detail && e.detail.tab === "monitoring" && apiMode) refreshCost();
  });
  if (costTimer === null) {
    costTimer = setInterval(() => { if (apiMode && homeShown()) refreshCost(); }, COST_REFRESH_MS);
    document.addEventListener("visibilitychange", () => { if (apiMode && homeShown()) refreshCost(); });
  }
  on("status", applyStatus);
  applyStatus(state && state.status);
}

/** 홈이 지금 보이는가 — 탭 구역이 활성이고 창이 가려지지 않았다. */
function homeShown() {
  const section = document.getElementById("tab-monitoring");
  return Boolean(section && section.classList.contains("active")) && !document.hidden;
}

/** ws "status" — 요금 줄은 저장 모드가 API일 때만. 방금 API 모드가 됐고 홈이 보이면 30초를 기다리지 않고 바로 읽는다. */
function applyStatus(s) {
  const nowApi = Boolean(s) && s.provider_mode === "api";
  const row = document.getElementById("mon-api-cost-row");
  if (row) row.hidden = !nowApi;
  if (!apiMode && nowApi && homeShown()) refreshCost();
  apiMode = nowApi;
}

/** 메가바이트 → 기가바이트 글(소수 한 자리). */
function gb(mb) {
  return (Number(mb || 0) / 1024).toFixed(1);
}

/** 그래픽카드 한 줄 오른쪽 글 — "사용 5.2 / 24.0GB", 사용량을 잴 수 없는 카드는 "24.0GB · 사용량을 알 수 없음". */
function memoryText(info) {
  if (info.gpu_used === null || info.gpu_used === undefined) return t("{0}GB · 사용량을 알 수 없음", gb(info.gpu_total));
  return t("사용 {0} / {1}GB", gb(info.gpu_used), gb(info.gpu_total));
}

/** 오늘·이번 달 사용량을 읽어 요금 줄을 그린다. 실패하면 한 줄 안내(다음 주기에 다시 읽는다). */
async function refreshCost() {
  const el = document.getElementById("mon-api-cost");
  if (!el) return;
  const seq = ++costSeq;
  let today;
  let month;
  try {
    [today, month] = await Promise.all([fetchUsage("today"), fetchUsage("month")]);
  } catch (_) {
    if (seq === costSeq) el.textContent = t("외부 서비스 사용량을 불러오지 못했습니다");
    return;
  }
  if (seq !== costSeq) return;
  el.textContent = costLine(costSummary(today), costSummary(month));
}

/** 요금 한 줄 — 둘 다 금액을 알면 "오늘 약 $… · 이번 달 약 $…"(usdText가 '약'을 붙인다), 아니면 호출 횟수. */
function costLine(a, b) {
  if (a.usd !== null && b.usd !== null) {
    return t("외부 서비스 요금: 오늘 {0} · 이번 달 {1}", usdText(a.usd), usdText(b.usd));
  }
  return t("외부 서비스 사용: 오늘 {0}회 · 이번 달 {1}회", a.calls.toLocaleString(), b.calls.toLocaleString());
}
```

- [ ] **Step 4: 상태 카드에 정보 줄 더하기**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring/status_card.js`(Edit 도구) — 머리 주석에 한 줄:

바꾸기 전:
```javascript
// 없고 문제일 때만 큰 문장이 '문제'가 된다(스펙 §2 표). 원래 표시등 6개는 '기록·진단' 탭(tabs/logs/server_state.js).
```
바꾼 뒤:
```javascript
// 없고 문제일 때만 큰 문장이 '문제'가 된다(스펙 §2 표). 원래 표시등 6개는 '기록·진단' 탭(tabs/logs/server_state.js).
// 부품 줄 아래 정보 줄 — "대화 모델: (폴더 이름) · 캐릭터 말투(LoRA): (이름) · 처리: 이 컴퓨터 / 외부 서비스(이름)"(renderInfo — 이름은
// 사용자 데이터라 data-user-text 칸). 그 아래는 부르는 쪽이 넣는 줄(연결된 캐릭터 앱·자원 줄 — tabs/monitoring.js·resources.js).
```

바꾸기 전:
```javascript
      <div class="row parts" id="mon-parts">${PARTS.map(partHtml).join("")}</div>${extra}
```
바꾼 뒤:
```javascript
      <div class="row parts" id="mon-parts">${PARTS.map(partHtml).join("")}</div>
      <div class="info-row" id="mon-info"></div>${extra}
```

파일 끝에 정보 줄 그리기를 덧붙인다:

```javascript

/**
 * 정보 줄 — "대화 모델: (폴더 이름) · 캐릭터 말투(LoRA): (이름) · 처리: 이 컴퓨터"(외부 서비스면 "대화 모델: (모델) · 처리: 외부 서비스
 * (서비스 이름)" — 말투 칸 없음). info = {mode: "local" | "api", model: 이름(null = 고르지 않음, undefined = 아직 모름 — 칸을 빼고 그린다),
 * lora: 이름("" = 없음, null·undefined = 모름 — 칸을 뺀다), service: 서비스 이름 또는 null}. 폴더·파일 이름은 사용자 데이터라
 * data-user-text 칸에 textContent로만 넣는다(기본 화면 글 검사에서 뺀다 — 스펙 §9-1).
 */
export function renderInfo(info) {
  const el = document.getElementById("mon-info");
  if (!el) return;
  el.replaceChildren();
  const api = info.mode === "api";
  if (info.model !== undefined) {
    if (info.model) addItem(el, t("대화 모델:"), info.model, true);
    else addItem(el, t("대화 모델:"), t("고르지 않음"));
  }
  if (!api && info.lora !== null && info.lora !== undefined) {
    if (info.lora) addItem(el, t("캐릭터 말투(LoRA):"), info.lora, true);
    else addItem(el, t("캐릭터 말투(LoRA):"), t("없음 (원래 말투)"));
  }
  addItem(el, t("처리:"), api ? (info.service ? t("외부 서비스 ({0})", info.service) : t("외부 서비스")) : t("이 컴퓨터"));
}

/** 정보 줄 항목 하나 — 이름표(흐리게) + 값. userText면 값 칸에 data-user-text(폴더·파일 이름 — 기본 화면 글 검사에서 뺀다). */
function addItem(el, label, value, userText = false) {
  if (el.childNodes.length) el.append(document.createTextNode(" · "));
  const name = document.createElement("span");
  name.className = "muted";
  name.textContent = `${label} `;
  const val = document.createElement("span");
  if (userText) val.dataset.userText = "";
  val.textContent = value;
  el.append(name, val);
}
```

- [ ] **Step 5: `monitoring.js` — 정보 줄 값·자원 줄·"연결된 캐릭터 앱:"**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js`(Edit 도구) — 머리 주석의 상태 카드 설명:

바꾸기 전:
```javascript
// control-panel-ui §3-1)와 그 안 "접속:" 줄(기기 이름·종류·주소·접속 시간 — 표시 규칙은 client_list.js), '문제' 카드
```
바꾼 뒤:
```javascript
// control-panel-ui §3-1 — 정보 줄 "대화 모델 · 캐릭터 말투(LoRA) · 처리"), 그 안 "연결된 캐릭터 앱:" 줄(기기 이름·종류·주소·접속 시간 —
// 표시 규칙은 client_list.js)과 자원 줄(그래픽카드 메모리·외부 서비스 요금 — monitoring/resources.js), '문제' 카드
```

바꾸기 전:
```javascript
// 목소리·음성 인식을 끈 설정이면 부품 줄에 '사용 안 함', [설정 적용] 뒤 GET /api/config로 다시 읽는다).
```
바꾼 뒤:
```javascript
// 목소리·음성 인식을 끈 설정이면 부품 줄에 '사용 안 함', 정보 줄의 캐릭터 말투·외부 서비스 이름 — [설정 적용] 뒤 GET /api/config로
// 다시 읽는다). 외부 서비스 이름표는 GET /api/llm/presets를 외부 서비스 모드일 때 한 번 읽는다.
```

import:

바꾸기 전:
```javascript
import * as problemCard from "./monitoring/problem_card.js";
import * as statusCard from "./monitoring/status_card.js";
```
바꾼 뒤:
```javascript
import * as problemCard from "./monitoring/problem_card.js";
import * as resources from "./monitoring/resources.js";
import * as statusCard from "./monitoring/status_card.js";
```

저장값에 말투·서비스를 더하고 서비스 이름표 자리를 둔다:

바꾸기 전:
```javascript
// 저장된 설정 중 홈이 쓰는 값(applyConfig·저장 뒤 GET /api/config) — 모르면 undefined(켜져 있는 것으로 본다)
const savedCfg = { voiceOn: undefined, asrOn: undefined };
```
바꾼 뒤:
```javascript
// 저장된 설정 중 홈이 쓰는 값(applyConfig·저장 뒤 GET /api/config) — voiceOn·asrOn은 모르면 undefined(켜져 있는 것으로 본다),
// lora는 캐릭터 말투(LoRA) 표시 이름("" = 없음, null = 모름), preset은 외부 서비스 키("" = 모름)
const savedCfg = { voiceOn: undefined, asrOn: undefined, lora: null, preset: "" };
let presetLabels = null;         // 외부 서비스 키 → 이름(원문, GET /api/llm/presets) — 외부 서비스 모드일 때 처음 한 번 읽는다
let presetsLoading = false;
```

상태 카드 안에 자원 줄을 넣고 배선한다:

바꾸기 전:
```javascript
    ${statusCard.cardHtml(clientsRowHtml())}
```
바꾼 뒤:
```javascript
    ${statusCard.cardHtml(clientsRowHtml() + resources.html())}
```

바꾸기 전:
```javascript
  problemCard.init();                // '문제' 카드 — 바로 가기·[닫기](진단의 보고 번호를 메모리에만)
```
바꾼 뒤:
```javascript
  problemCard.init();                // '문제' 카드 — 바로 가기·[닫기](진단의 보고 번호를 메모리에만)
  resources.init(state);             // 그래픽카드 메모리·외부 서비스 요금(ws gpu·status, 요금은 홈이 보이는 동안 30초 주기)
```

준비 점검이 오면 정보 줄(모델 이름)도 다시 그린다:

바꾸기 전:
```javascript
  setupData = data;
  renderSetup();
  return data;
```
바꾼 뒤:
```javascript
  setupData = data;
  renderSetup();
  renderStatus();                        // 정보 줄의 대화 모델 이름은 준비 점검에서 온다
  return data;
```

"접속:" 줄 → "연결된 캐릭터 앱:"(기기 이름은 사용자 데이터 칸):

바꾸기 전:
```javascript
/** "접속:" 줄 자리(처음엔 숨김) — 상태 카드(status_card.js)가 부품 줄 아래에 넣는다. 고정 문구뿐. */
function clientsRowHtml() {
  return `
      <div class="row" id="mon-clients-row" hidden><span id="mon-clients" class="muted mon-runtime"
        title="${t("메인 서버에 붙어 있는 기기 — 이름은 기기가 보낸 컴퓨터 이름, 없으면 접속 주소. 이름에 마우스를 올리면 종류·주소·접속 시간이 보입니다.")}"></span></div>`;
}
```
바꾼 뒤:
```javascript
/** "연결된 캐릭터 앱:" 줄 자리(처음엔 숨김) — 상태 카드(status_card.js)가 정보 줄 아래에 넣는다. 고정 문구뿐. */
function clientsRowHtml() {
  return `
      <div class="row" id="mon-clients-row" hidden><span id="mon-clients" class="mon-runtime"
        title="${t("서버에 연결된 캐릭터 앱 — 이름은 그 기기가 보낸 컴퓨터 이름(없으면 주소)입니다. 이름에 마우스를 올리면 종류·주소·접속 시간이 보입니다.")}"></span></div>`;
}
```

바꾸기 전:
```javascript
/** "접속: 이름 · 이름 …" 줄 — 기기가 보낸 이름은 textContent·title로만 넣는다(LAN 기기 이름이 HTML로 해석되지 않게). 비면 행을 숨긴다.
```
바꾼 뒤:
```javascript
/** "연결된 캐릭터 앱: 이름 · 이름 …" 줄 — 기기가 보낸 이름은 textContent·title로만, data-user-text 칸에 넣는다(LAN 기기 이름이 HTML로
 * 해석되지 않게, 기본 화면 글 검사에서 빠지게 — 스펙 §9-1). 비면 행을 숨긴다.
```

바꾸기 전:
```javascript
  el.append(document.createTextNode(t("접속:") + " "));
  items.forEach((it, i) => {
    if (i > 0) el.append(document.createTextNode(" · "));
    const item = document.createElement("span");
    item.className = "mon-client";
```
바꾼 뒤:
```javascript
  const head = document.createElement("span");
  head.className = "muted";
  head.textContent = t("연결된 캐릭터 앱:") + " ";
  el.append(head);
  items.forEach((it, i) => {
    if (i > 0) el.append(document.createTextNode(" · "));
    const item = document.createElement("span");
    item.className = "mon-client";
    item.dataset.userText = "";
```

상태 카드 그리기에 정보 줄을 더하고, 정보 줄 값(모델 이름·말투·서비스 이름표)을 모은다:

바꾸기 전:
```javascript
/** 상태 카드를 마지막 상태·저장된 설정·연결 수로 다시 그린다(status_card.js). */
function renderStatus() {
  statusCard.render(lastStatus, { voiceOn: savedCfg.voiceOn, asrOn: savedCfg.asrOn, clients: lastClients });
}
```
바꾼 뒤:
```javascript
/** 상태 카드를 마지막 상태·저장된 설정·연결 수·준비 점검으로 다시 그린다(status_card.js — 큰 문장·부품 줄·정보 줄). */
function renderStatus() {
  statusCard.render(lastStatus, { voiceOn: savedCfg.voiceOn, asrOn: savedCfg.asrOn, clients: lastClients });
  statusCard.renderInfo(infoView());
}

/** 정보 줄 값 — 처리 방식(준비 점검의 mode, 아직 없으면 저장 모드)·대화 모델 이름(준비 점검 — 아직 없으면 undefined)·
 *  캐릭터 말투(LoRA) 이름·외부 서비스 이름(저장된 설정 + 이름표). 외부 서비스 모드인데 이름표가 없으면 읽기 시작한다. */
function infoView() {
  const m = (setupData && setupData.model) || {};
  const mode = m.mode || ((lastStatus && lastStatus.provider_mode) === "api" ? "api" : "local");
  if (mode === "api" && !presetLabels) loadPresets();
  const preset = savedCfg.preset;
  const service = preset ? t((presetLabels && presetLabels[preset]) || preset) : null;
  return { mode, model: setupData ? (m.name || null) : undefined, lora: savedCfg.lora, service };
}

/** 외부 서비스 이름표(GET /api/llm/presets)를 한 번 읽는다 — 실패하면 빈 표(서비스 키를 그대로 보인다, 다시 읽지 않는다). */
async function loadPresets() {
  if (presetLabels || presetsLoading) return;
  presetsLoading = true;
  const labels = {};
  try {
    const out = await api.get("/api/llm/presets");
    for (const p of (out && Array.isArray(out.presets)) ? out.presets : []) {
      if (p && typeof p.key === "string") labels[p.key] = String(p.label || p.key);
    }
  } catch (_) { /* 빈 표 — 서비스 키를 그대로 보인다 */ }
  presetLabels = labels;
  presetsLoading = false;
  renderStatus();
}

/** 캐릭터 말투(LoRA) 파일 경로 → 표시 이름(파일 이름에서 .lora.gguf·.gguf를 뺀다). 비면 ""(없음). 다운로드 목록의 캐릭터 이름으로
 *  바꿔 보이는 것은 대화 모델 탭 단계(스펙 §4-1)에서 함께 한다. */
function loraName(path) {
  const file = String(path || "").split("\\").join("/").split("/").pop() || "";
  return file.replace(/\.lora\.gguf$/i, "").replace(/\.gguf$/i, "");
}
```

바꾸기 전:
```javascript
  if (has("ASR_ENABLED")) savedCfg.asrOn = flag(c.ASR_ENABLED);
}
```
바꾼 뒤:
```javascript
  if (has("ASR_ENABLED")) savedCfg.asrOn = flag(c.ASR_ENABLED);
  if (has("LORA_PATH")) savedCfg.lora = loraName(c.LORA_PATH);
  if (has("API_PRESET")) savedCfg.preset = String(c.API_PRESET || "");
}
```

- [ ] **Step 6: 기기 종류 '글래스' → '안경'**

`OpenMascotAI_Server/Ui/web/js/client_list.js`(Edit 도구):

바꾸기 전:
```javascript
// 부르는 곳: tabs/monitoring.js(상태 카드 "접속:" 줄), tabs/devices.js('연결된 기기' 카드 — 2단계). 탭 모듈을 import하지 않는다.
```
바꾼 뒤:
```javascript
// 부르는 곳: tabs/monitoring.js(상태 카드 "연결된 캐릭터 앱:" 줄), tabs/devices.js('연결된 기기' 카드 — 2단계). 탭 모듈을 import하지 않는다.
// 기기 종류 이름은 용어대로 PC·안경(스펙 2026-10-13 control-panel-ui §4-4).
```

바꾸기 전:
```javascript
/** 기기 종류 라벨 — pc는 "PC"(한글 없음, 번역 불필요), glass는 글래스, 그 밖은 알 수 없는 기기. */
export function clientKindLabel(kind) {
  if (kind === "pc") return "PC";
  if (kind === "glass") return t("글래스");
```
바꾼 뒤:
```javascript
/** 기기 종류 라벨 — pc는 "PC"(한글 없음, 번역 불필요), glass는 안경, 그 밖은 알 수 없는 기기. */
export function clientKindLabel(kind) {
  if (kind === "pc") return "PC";
  if (kind === "glass") return t("안경");
```

바꾸기 전:
```javascript
/** 표시 이름 — 기기가 보낸 이름, 없으면 글래스는 "글래스"·그 밖은 접속 주소. 이 컴퓨터(루프백)면 "(이 컴퓨터)"를 붙인다. c는 객체(부르는 쪽이 정규화). */
```
바꾼 뒤:
```javascript
/** 표시 이름 — 기기가 보낸 이름, 없으면 안경은 "안경"·그 밖은 접속 주소. 이 컴퓨터(루프백)면 "(이 컴퓨터)"를 붙인다. c는 객체(부르는 쪽이 정규화). */
```

바꾸기 전:
```javascript
    : (c.kind === "glass") ? t("글래스") : (c.host || t("알 수 없는 기기"));
```
바꾼 뒤:
```javascript
    : (c.kind === "glass") ? t("안경") : (c.host || t("알 수 없는 기기"));
```

- [ ] **Step 7: 모양(CSS)**

`OpenMascotAI_Server/Ui/web/css/style.css`(Edit 도구) — 상태 카드 규칙 뒤에:

바꾸기 전:
```css
.status-card .part-word { color: var(--muted); font-size: 12px; }
```
바꾼 뒤:
```css
.status-card .part-word { color: var(--muted); font-size: 12px; }
/* 정보 줄·자원 줄(tabs/monitoring/status_card.js·resources.js) — 이름 칸은 사용자 데이터(data-user-text). 정보 줄은 글 한 줄이라 flex가 아니다 */
.status-card .info-row { margin-top: 8px; }
.status-card .res { margin-top: 10px; padding-top: 8px; border-top: 1px solid var(--border); }
.status-card .res-title { font-size: 12px; margin-bottom: 4px; }
#mon-api-cost-row { margin-top: 8px; }
```

- [ ] **Step 8: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

그다음 스크래치 폴더에 아래 내용의 `fill_home_task4.json`을 Write 도구로 만든다(`sync`는 없어진 "접속:"·"글래스"·옛 풍선 문구를 지운다).

```json
{
  "대화 모델:": "Chat model:",
  "캐릭터 말투(LoRA):": "Character style (LoRA):",
  "처리:": "Runs on:",
  "고르지 않음": "not chosen",
  "없음 (원래 말투)": "None (original style)",
  "외부 서비스": "external service",
  "외부 서비스 ({0})": "external service ({0})",
  "그래픽카드 메모리": "Graphics memory",
  "그래픽카드를 찾지 못했습니다": "No graphics card found",
  "사용 {0} / {1}GB": "{0} / {1} GB used",
  "{0}GB · 사용량을 알 수 없음": "{0} GB · usage unknown",
  "외부 서비스 요금: 오늘 {0} · 이번 달 {1}": "External service cost: {0} today · {1} this month",
  "외부 서비스 사용: 오늘 {0}회 · 이번 달 {1}회": "External service use: {0} calls today · {1} this month",
  "외부 서비스 사용량을 불러오지 못했습니다": "Couldn't load the external service usage",
  "단가로 계산한 추정 금액입니다 — 실제 청구는 서비스 사이트에서 확인하세요": "An estimate from the prices you set - check the service's site for the actual bill",
  "연결된 캐릭터 앱:": "Connected character apps:",
  "서버에 연결된 캐릭터 앱 — 이름은 그 기기가 보낸 컴퓨터 이름(없으면 주소)입니다. 이름에 마우스를 올리면 종류·주소·접속 시간이 보입니다.": "Character apps connected to the server - the name is the computer name the device sent (or its address). Hover over a name to see its type, address and when it connected.",
  "안경": "Glasses"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 9: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — `115 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): `tabs/monitoring/resources.js`·`tabs/monitoring/status_card.js`·`tabs/monitoring.js`·`client_list.js`를 Node ESM 문법 검사.

- [ ] **Step 10: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/monitoring/resources.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring/status_card.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js OpenMascotAI_Server/Ui/web/js/client_list.js OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 홈 상태 카드 정보 줄(대화 모델·캐릭터 말투(LoRA)·처리)·연결된 캐릭터 앱·그래픽카드 메모리·외부 서비스 요금(오늘·이번 달), 기기 종류 '안경'

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```


### Task 5: '처음 설정' 여섯 단계 — 상태·바로 가기·닫기·다시 보기

'시작하기' 카드(① 필수 파일 ② 대화 모델 ③ 캐릭터 ④ 시작)를 스펙 §3-2의 '처음 설정' 여섯 단계로 바꾼다 — ① 필요한 파일 받기(N/M) → 다운로드, ② 대화 모델 고르기 → 대화 모델(받을 수 있는 모델이 아직 없으면 "직접 구한 모델을 넣거나 외부 서비스를 쓸 수 있습니다 [방법 보기 ↗]", 직접 넣은 모델의 판정 원문 `model.tech`는 '▸ 자세히'), ③ 캐릭터 정하기 → 캐릭터, ④ 목소리 켜기(선택) → 목소리·듣기(목소리를 켜면 ✓), ⑤ 서버 시작(①·②가 끝나야 누를 수 있다), ⑥ 캐릭터 앱 켜기(안내만 — 캐릭터 앱을 대신 실행하지 않는다, 하나라도 연결되면 ✓) → 기기 연결. 단계마다 상태(✓ · 할 차례 · 대기 · 선택)와 바로 가기(Task 2의 `goto.js`). ①~③이 덜 됐을 때 홈 맨 위에 뜨고, 다 마치면 저절로 접힌다. [닫기]는 이 창 세션 동안만(새로 읽어도 유지 — `sessionStorage`), 홈 맨 아래 "처음 설정 다시 보기"가 언제든 다시 연다 — 예전의 영구 숨김(`localStorage` `oma.setupCardClosed`)은 읽지 않고 지운다. 단계 문구의 옛 이름(라이브러리 탭·LLM 탭·Gemma4_QAT·모델 ID·API 모드)을 새 탭 이름·쉬운 말로 바꾸고(3b 후속), 필수 파일 이름은 엔진 원래 이름 대신 스펙 §4-3의 쉬운 이름(새 공용 모듈 `js/essentials.js` — 다운로드 탭 단계가 같은 표를 쓴다). [시작] 확인 창(브라우저 기본 창 — 패널 안 창은 6단계)도 같은 이름을 쓴다.

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/essentials.js`
- Create: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/setup_card.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js` (옛 시작하기 카드 코드 삭제 → `setup_card.js`, 연결 기기·받을 수 있는 모델 기억, [시작] 확인 창 문구)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css`
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` — 옛 시작하기 카드 테스트 `test_getting_started_card_and_start_check` 전체를 '처음 설정' 테스트로 바꾼다(Edit 도구):

바꾸기 전:
```python
def test_getting_started_card_and_start_check():
    """U8: 준비가 끝나기 전까지 시작하기 카드(① 필수 파일 ② 대화 모델 ③ 캐릭터 ④ 시작, 탭 이동 버튼), [시작]은 같은 점검으로
    빠진 것을 확인창에 나열한다. 점검은 GPU 재열거 없는 /api/setup-check."""
    mon = _read("tabs/monitoring.js")
    for needle in ('id="mon-setup"', "/api/setup-check", 'stepHtml("files"', 'stepHtml("model"', 'stepHtml("character"',
                   'stepHtml("start"', 'data-go="${go}"', "setupStarted", "SETUP_CLOSED_KEY"):
        assert needle in mon, f"monitoring.js: {needle} 누락"
    start = _fn_body(mon, "async function startServer(")
    assert "await refreshSetup()" in start and "window.confirm(" in start
    assert start.index("window.confirm(") < start.index('"/api/server/start"')
    handler = mon[mon.index('getElementById("mon-startstop").addEventListener'):]
    handler = handler[:handler.index("});")]
    assert "startServer()" in handler and '"/api/server/stop"' in handler
    assert 's.in === "running(ready)"' in _fn_body(mon, "function applyStatus("), "준비까지 간 세션은 카드를 끝낸다"
    assert "export function onSaved(" in mon, "설정 저장 뒤 다시 점검한다"
```
바꾼 뒤:
```python
def test_getting_started_card_and_start_check():
    """홈 '처음 설정'(스펙 2026-10-13 control-panel-ui §3-2, 옛 U8 시작하기 카드) — 여섯 단계(필요한 파일·대화 모델·캐릭터·목소리(선택)·
    서버 시작·캐릭터 앱 — 안내만, 캐릭터 앱을 대신 실행하지 않는다), 상태(✓·할 차례·대기·선택)와 바로 가기(goto.js — 새 탭 이름),
    ②는 받을 수 있는 모델이 아직 없으면 방법 보기 링크·판정 원문(model.tech)은 '▸ 자세히', ⑤ [시작]은 ①·②가 끝나야 누를 수 있다,
    ⑥은 캐릭터 앱이 하나라도 연결되면 ✓. ①~③이 덜 됐을 때 뜨고 다 마치면 저절로 접히며, [닫기]는 이 창 세션 동안만, 홈 맨 아래
    "처음 설정 다시 보기"가 다시 연다. [시작]은 같은 점검(/api/setup-check — GPU 재열거 없음)으로 빠진 것을 확인창에 나열한다."""
    card = _read("tabs/monitoring/setup_card.js")
    steps = re.search(r"const STEPS = \[([\s\S]*?)\n\];", card).group(1)
    assert re.findall(r'id: "([a-z]+)"', steps) == ["files", "model", "character", "voice", "start", "apps"]
    assert re.findall(r'go: "([a-z]*)"', steps) == ["library", "llm", "character", "ttsfilter", "", "devices"]
    for needle in ('id="mon-setup" hidden', 'id="mon-setup-close"', 'id="mon-setup-reopen" hidden', 't("처음 설정 다시 보기")',
                   't("직접 구한 모델을 넣거나 외부 서비스를 쓸 수 있습니다")', 't("방법 보기 ↗")', 'pageUrl("llm", language())',
                   'moreHtml("mon-step-model-more")', 'tMsg(model, "tech")', 'tMsg(model, "problem")', "essentialNames(missing)",
                   "v.modelsAvailable !== false", "v.appsSeen", "v.voiceOn === true", 't("할 차례")', 't("대기")',
                   't("선택", { ctx: "처음 설정 단계" })', "goLabel(s.go)", "goTab(go.dataset.go)", "sessionStorage",
                   "removeItem(OLD_CLOSED_KEY)", "name.dataset.userText"):
        assert needle in card, f"setup_card.js: {needle} 누락"
    assert "localStorage.setItem" not in card and "localStorage.getItem" not in card, "[닫기]는 영구 숨김이 아니다(스펙 §3-2)"
    paint = _fn_body(card, "function paint(")
    for needle in ("incompleteSeen", "reopened", "isClosed()", "allDone", "s.optional"):
        assert needle in paint, f"paint: {needle} 누락"
    start_btn = _fn_body(card, "function paintStart(")
    assert "steps.files.done && steps.model.done" in start_btn and "v.running" in start_btn, "⑤ [시작]은 ①·②가 끝나고 꺼져 있을 때만"
    for old in ("라이브러리 탭", "LLM 탭", "Gemma4_QAT", "모델 ID", "API 모드"):
        assert old not in card, f"setup_card.js에 옛 이름 {old!r} — 새 탭 이름·쉬운 말로(3b 후속)"
    mon = _read("tabs/monitoring.js")
    for needle in ("setupCard.cardHtml()", "setupCard.reopenHtml()", "setupCard.init(", "setupCard.render(", "appsSeen",
                   "MODEL_DOWNLOAD_PREFIX", 'from "../essentials.js"', "/api/setup-check", "setupStarted"):
        assert needle in mon, f"monitoring.js: {needle} 누락"
    for gone in ("SETUP_CLOSED_KEY", "function stepHtml(", "function setupSteps(", "ESSENTIAL_LABELS", "function wireSetupCard(",
                 "라이브러리 탭", "LLM 탭"):
        assert gone not in mon, f"monitoring.js에 {gone} 잔존 — setup_card.js·essentials.js로 옮겼다"
    start = _fn_body(mon, "async function startServer(")
    assert "await refreshSetup()" in start and "window.confirm(" in start
    assert start.index("window.confirm(") < start.index('"/api/server/start"')
    assert "(다운로드 탭)" in start
    handler = mon[mon.index('getElementById("mon-startstop").addEventListener'):]
    handler = handler[:handler.index("});")]
    assert "startServer()" in handler and '"/api/server/stop"' in handler
    assert 's.in === "running(ready)"' in _fn_body(mon, "function applyStatus("), "준비까지 간 세션은 ⑤를 마친다"
    assert "export function onSaved(" in mon, "설정 저장 뒤 다시 점검한다"
```

`test_s10_setup_card_counts_only_what_api_mode_needs` 전체:

바꾸기 전:
```python
def test_s10_setup_card_counts_only_what_api_mode_needs():
    """API 모드의 ① 필수 파일 줄은 그 모드에 필요한 것만 센다고 밝히고, 빠진 것은 그 항목만 받으라고 한다
    ([전부 다운로드]는 API 모드에 필요 없는 엔진까지 받는다). 로컬 모드 문구는 그대로."""
    steps = _fn_body(_read("tabs/monitoring.js"), "function setupSteps(")
    api = [line for line in steps.splitlines() if "API 모드에 필요한 것만" in line]
    assert len(api) == 2, "API 모드 문구 둘(다 됨·빠진 것 있음)"
    assert not any("[전부 다운로드]" in line for line in api)
    assert '"{0}/{1} 준비됨 — 빠진 것: {2}. 라이브러리 탭의 [전부 다운로드]로 받으세요"' in steps, "로컬 문구 유지"
```
바꾼 뒤:
```python
def test_s10_setup_card_counts_only_what_api_mode_needs():
    """외부 서비스(API) 모드의 ① 필요한 파일 줄은 그 모드에 필요한 것만 센다고 밝히고, 빠진 것은 그 항목만 받으라고 한다
    ([전부 다운로드]는 외부 서비스 모드에 필요 없는 엔진까지 받는다). 이 컴퓨터 모드는 [전부 다운로드](홈 단계 — '처음 설정')."""
    steps = _fn_body(_read("tabs/monitoring/setup_card.js"), "function computeSteps(")
    api = [line for line in steps.splitlines() if "외부 서비스에 필요한 것만" in line]
    assert len(api) == 2, "외부 서비스 모드 문구 둘(다 됨·빠진 것 있음)"
    assert not any("[전부 다운로드]" in line for line in api)
    assert '"{0}/{1}개 받음 — 빠진 것: {2}. 다운로드 탭의 [전부 다운로드]로 받으세요"' in steps, "이 컴퓨터 모드 문구"
```

`test_db_open_failure_card_points_to_restore` — 카드 순서는 이제 모듈 호출 순서로 보고, 옛 배선 함수 이름(`wireSetupCard`)에 기대던 줄을 고친다:

바꾸기 전:
```python
    assert mon.index('id="mon-db-error"') < mon.index('id="mon-setup"') < mon.index("statusCard.cardHtml("), "탭 맨 위 카드들"
    assert "textContent" in tpl[:tpl.index("wireSetupCard")] or 'getElementById("mon-db-error-reason").textContent' in mon
```
바꾼 뒤:
```python
    assert mon.index('id="mon-db-error"') < mon.index("setupCard.cardHtml()") < mon.index("statusCard.cardHtml("), "탭 맨 위 카드들"
    assert 'getElementById("mon-db-error-reason").textContent' in mon, "사유(서버 문구)는 textContent로만"
```

필수 파일 쉬운 이름이 서버 등록부와 같은지 보는 테스트를 파일 끝에 덧붙인다:

```python


def test_essential_plain_names_cover_the_registry():
    """필수 파일 쉬운 이름(js/essentials.js — 스펙 2026-10-13 control-panel-ui §4-3)은 서버 필수 파일 등록부의 키와 같다 — 키가 늘면 쉬운
    이름도 더해야 한다(빠지면 '처음 설정'에 영어 키가 그대로 보인다). 엔진 원래 이름은 쓰지 않는다(공통 설계 §5-3)."""
    from Core.manager.registry import build_essential_registry
    src = _read("essentials.js")
    block = re.search(r"export const ESSENTIAL_NAMES = \{([\s\S]*?)\n\};", src).group(1)
    assert re.findall(r"^\s*([A-Za-z]+):", block, re.M) == [i.key for i in build_essential_registry(system="Windows")]
    names = " ".join(re.findall(r':\s*"([^"]*)"', block))
    for engine in ("llama.cpp", "GptSoVits", "FFmpeg", "Vulkan", "CUDA", "TTS", "ASR", "Qwen"):
        assert engine not in names, f"쉬운 이름에 {engine}"
    assert "export function essentialNames(" in src and 'from "./tabs/' not in src
```

괄호 균형 목록에 새 모듈 둘을 넣는다.

바꾸기 전:
```python
                "tabs/logs/server_state.js", "client_screens.js", "tabs/monitoring/resources.js"):
```
바꾼 뒤:
```python
                "tabs/logs/server_state.js", "client_screens.js", "tabs/monitoring/resources.js",
                "essentials.js", "tabs/monitoring/setup_card.js"):
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider -k "getting_started or api_mode_needs or db_open_failure or essential_plain_names or balanced_brackets"`
Expected: FAIL — `5 failed`(새 모듈 파일이 없다·`setupCard.cardHtml()` 없음)

- [ ] **Step 3: 필수 파일 쉬운 이름 `essentials.js` 만들기**

`OpenMascotAI_Server/Ui/web/js/essentials.js`를 Write 도구로 만든다.

```javascript
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/essentials.js
// 필수 파일 키(Core/manager/registry.py build_essential_registry)의 쉬운 이름(스펙 2026-10-13 control-panel-ui §4-3) — 홈 '처음 설정' ①과
// [시작] 확인 창이 쓰고, 다운로드 탭이 쉬운 이름으로 바뀌는 탭별 기본 화면 단계에서 같은 표를 쓴다. 엔진 원래 이름(llama.cpp·
// GptSoVits·FFmpeg…)은 기본 화면에 쓰지 않는다(공통 설계 §5-3 — '▸ 자세히'에만). 등록부와 같은 키인지 웹 계약 테스트가 대조한다.
// 원문(모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다) — 쓰는 곳에서 t(). 탭 모듈을 import하지 않는다.
// EN: Plain names of the essential-file keys, used by the home's first-time setup and the [Start] confirm (the Downloads tab later).
// ──────────────────────────────────────────────────────────────────────────────
import { t } from "./i18n.js";

export const ESSENTIAL_NAMES = {
  LlamaCpp: "대화 엔진 (모든 그래픽카드)", // loc-key
  LlamaCppCuda: "대화 엔진 (NVIDIA 전용, 선택)", // loc-key
  GptSoVits: "목소리 엔진", // loc-key
  Ffmpeg: "소리 변환 도구", // loc-key
  Emotion: "감정 분석 모델", // loc-key
  Asr: "음성 인식 모델", // loc-key
  Speaker: "내 목소리 인식 모델", // loc-key
};

/** 필수 파일 키 목록 → 쉬운 이름을 쉼표로 이은 글(번역). 표에 없는 키는 그대로(등록부와 표가 어긋나면 테스트가 잡는다). */
export function essentialNames(keys) {
  return (keys || [])
    .map((k) => (Object.prototype.hasOwnProperty.call(ESSENTIAL_NAMES, k) ? t(ESSENTIAL_NAMES[k]) : String(k)))
    .join(", ");
}
```

- [ ] **Step 4: '처음 설정' 카드 모듈 `setup_card.js` 만들기**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring/setup_card.js`를 Write 도구로 만든다.

```javascript
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/monitoring/setup_card.js
// 홈 '처음 설정' 카드(스펙 2026-10-13 control-panel-ui §3-2) — 여섯 단계, 단계마다 상태(✓ · 할 차례 · 대기 · 선택)와 바로 가기(goto.js):
//   ① 필요한 파일 받기(N/M) → 다운로드   ② 대화 모델 고르기 → 대화 모델(받을 수 있는 대화 모델이 아직 없으면 "직접 구한 모델을 넣거나
//   외부 서비스를 쓸 수 있습니다 [방법 보기 ↗]", 판정 원문 model.tech는 '▸ 자세히')   ③ 캐릭터 정하기 → 캐릭터   ④ 목소리 켜기(선택) →
//   목소리·듣기(목소리를 켜면 ✓)   ⑤ 서버 시작(①·②가 끝나면 누를 수 있다)   ⑥ 캐릭터 앱 켜기 → 기기 연결(안내만 — 캐릭터 앱을
//   대신 실행하지 않는다, 공통 설계 결정 2. 하나라도 연결되면 ✓).
// 보이는 규칙: ①~③ 중 빠진 것이 있으면 홈 맨 위에 뜨고, 그렇게 뜬 뒤에는 ④를 뺀 다섯 단계를 다 마칠 때까지 남는다 — 다 마치면 저절로
// 접힌다(숨김). [닫기]는 이 창 세션 동안만 닫는다(sessionStorage — 새로 읽어도 유지, 막힌 환경이면 이 페이지 동안만). 접히거나 닫혀
// 있으면 홈 맨 아래 "처음 설정 다시 보기"가 다시 연다(다시 연 카드는 다 마쳐도 [닫기] 전까지 남는다). 예전의 영구 숨김
// (localStorage oma.setupCardClosed)은 읽지 않고 지운다.
// 그리기·배선만 한다 — 준비 점검(GET /api/setup-check)·서버 상태·연결 기기·저장된 설정은 tabs/monitoring.js가 render(view)로 준다.
// 서버 문구(대화 모델 문제·판정 원문)는 tMsg, 사용자 데이터(모델 이름)는 data-user-text 칸에 textContent로만.
// EN: Home "First-time setup" card — six steps with done / up next / waiting / optional states and jump buttons; shows itself
//     while steps 1–3 are incomplete, folds away when everything is done, [Close] hides it for this browser session and the
//     "Show first-time setup again" link at the bottom reopens it.
// ──────────────────────────────────────────────────────────────────────────────
import { fillMore, moreHtml } from "../../details.js";
import { pageUrl } from "../../docs.js";
import { essentialNames } from "../../essentials.js";
import { goLabel, goTab } from "../../goto.js";
import { language, t, tMsg } from "../../i18n.js";

// 단계 — id·표시(번호)·이름(원문 — 그릴 때 t())·바로 가기 탭(goto.js — 비면 [시작] 버튼)·선택 단계(다 마쳤는지에 세지 않는다)
const STEPS = [
  { id: "files", mark: "①", name: "필요한 파일 받기", go: "library" }, // loc-key
  { id: "model", mark: "②", name: "대화 모델 고르기", go: "llm" }, // loc-key
  { id: "character", mark: "③", name: "캐릭터 정하기", go: "character" }, // loc-key
  { id: "voice", mark: "④", name: "목소리 켜기 (선택)", go: "ttsfilter", optional: true }, // loc-key
  { id: "start", mark: "⑤", name: "서버 시작", go: "" }, // loc-key
  { id: "apps", mark: "⑥", name: "캐릭터 앱 켜기", go: "devices" }, // loc-key
];
const CLOSED_KEY = "oma.setupClosed";          // [닫기] — 이 창 세션 동안만(sessionStorage)
const OLD_CLOSED_KEY = "oma.setupCardClosed";  // 예전 영구 숨김(localStorage) — 읽지 않고 지운다(스펙 §3-2)
let closedHere = false;       // 이 페이지에서 [닫기]를 눌렀다 — sessionStorage가 막힌 환경에서도 이 페이지 동안은 닫혀 있게
let reopened = false;         // "처음 설정 다시 보기"로 열었다 — 다 마쳐도 [닫기] 전까지 보인다
let incompleteSeen = false;   // 이 페이지에서 ①~③ 중 빠진 것을 본 적이 있다 — 그 뒤로는 다 마칠 때까지 보인다
let onStart = () => {};       // ⑤ [시작] — tabs/monitoring.js가 준다(준비 점검 확인 창을 거치는 시작)
let last = null;              // 마지막 render(view) — [닫기]·다시 보기 뒤 다시 그린다

/** 단계 한 줄 HTML — 표시(번호/✓)·이름·상태 칩·안내 글·바로 가기(또는 [시작]). ②는 모델 안내 줄·'▸ 자세히'를 더 둔다. 고정 문구뿐. */
function stepHtml(s) {
  const btn = s.go ? `<button data-go="${s.go}">${goLabel(s.go)}</button>`
    : `<button id="mon-setup-start" class="accent">${t("시작")}</button>`;
  return `<div class="setup-step" id="mon-step-${s.id}">` +
    `<div class="row setup-step-head"><span class="step-mark" data-mark="${s.mark}">${s.mark}</span>` +
    `<span class="step-name">${t(s.name)}</span><span class="step-state" id="mon-step-${s.id}-state"></span>` +
    `<span class="step-text" id="mon-step-${s.id}-text"></span>${btn}</div>` +
    (s.id === "model" ? modelExtraHtml() : "") +
    `</div>`;
}

/** ②의 덧붙임 — 받을 수 있는 대화 모델이 아직 없을 때의 안내와 방법 보기 링크(처음엔 숨김), 판정 원문을 담을 '▸ 자세히'. */
function modelExtraHtml() {
  return `<div class="step-extra" id="mon-step-model-hint" hidden>` +
    `<span class="muted">${t("직접 구한 모델을 넣거나 외부 서비스를 쓸 수 있습니다")}</span> ` +
    `<a class="docs-inline" id="mon-step-model-doc" target="_blank" rel="noopener">${t("방법 보기 ↗")}</a></div>` +
    moreHtml("mon-step-model-more");
}

/** 카드 HTML — 처음엔 숨김(render가 보이는 규칙대로 연다). 고정 문구뿐. */
export function cardHtml() {
  return `
    <div class="card notice" id="mon-setup" hidden>
      <div class="row card-head"><h3>${t("처음 설정")}</h3><span class="spacer"></span>
        <button id="mon-setup-close" title="${t("이 안내를 닫습니다 — 홈 맨 아래 '처음 설정 다시 보기'로 다시 열 수 있습니다")}">${t("닫기")}</button></div>
      <div class="muted">${t("처음 쓸 때 필요한 준비입니다. 위에서부터 차례로 마치세요.")}</div>
      ${STEPS.map(stepHtml).join("")}
    </div>`;
}

/** 홈 맨 아래 "처음 설정 다시 보기" 자리 — 카드가 접히거나 닫혀 있을 때만 보인다. 고정 문구뿐. */
export function reopenHtml() {
  return `
    <div class="setup-reopen" id="mon-setup-reopen" hidden>
      <button type="button" class="link-btn" id="mon-setup-reopen-btn">${t("처음 설정 다시 보기")}</button>
    </div>`;
}

/** 버튼을 배선한다. opts.onStart() — ⑤ [시작](tabs/monitoring.js의 시작 — 준비 점검 확인 창 포함). 부팅 때 한 번. */
export function init(opts = {}) {
  if (typeof opts.onStart === "function") onStart = opts.onStart;
  try { window.localStorage.removeItem(OLD_CLOSED_KEY); } catch (_) { /* 막힌 환경 — 읽지 않으니 남아도 상관없다 */ }
  document.getElementById("mon-setup").addEventListener("click", (e) => {
    const go = e.target && e.target.closest && e.target.closest("button[data-go]");
    if (go) goTab(go.dataset.go);
  });
  document.getElementById("mon-setup-start").addEventListener("click", () => onStart());
  document.getElementById("mon-setup-close").addEventListener("click", () => {
    reopened = false;
    setClosed(true);
    paint();
  });
  document.getElementById("mon-setup-reopen-btn").addEventListener("click", () => {
    reopened = true;
    setClosed(false);
    paint();
    const card = document.getElementById("mon-setup");
    if (card && !card.hidden) card.scrollIntoView({ block: "nearest" });
  });
  const doc = document.getElementById("mon-step-model-doc");
  if (doc) doc.href = pageUrl("llm", language());   // 설명서 '대화 모델' 쪽 — 모델 폴더에 직접 넣는 법과 외부 서비스 안내
}

/** [닫기]로 닫혀 있는가 — 이 페이지에서 닫았거나 이 창 세션에서 닫았다(sessionStorage). */
function isClosed() {
  if (closedHere) return true;
  try { return window.sessionStorage.getItem(CLOSED_KEY) === "1"; } catch (_) { return false; }
}

/** [닫기]·다시 보기 — 이 창 세션 동안만 기억한다(막힌 환경이면 이 페이지 동안만). */
function setClosed(on) {
  closedHere = on;
  try {
    if (on) window.sessionStorage.setItem(CLOSED_KEY, "1");
    else window.sessionStorage.removeItem(CLOSED_KEY);
  } catch (_) { /* 막힌 환경 — closedHere로만 */ }
}

/**
 * 카드를 다시 그린다. view = {setup: GET /api/setup-check 응답(없으면 null — 아무것도 보이지 않는다), voiceOn: 저장된 목소리 사용(모르면
 * undefined), started: 이번 세션에 서버가 준비까지 갔다(또는 처음부터 켜져 있었다), running: 메인 서버가 살아 있다, appsSeen: 이번
 * 세션에 캐릭터 앱이 하나라도 연결됐다, modelsAvailable: 다운로드 탭에 받을 수 있는 대화 모델이 있다(모르면 null)}.
 */
export function render(view) {
  last = view;
  paint();
}

/** 보이는 규칙대로 카드·"다시 보기" 줄을 보이거나 숨기고, 보이면 단계마다 그린다. */
function paint() {
  const card = document.getElementById("mon-setup");
  const reopen = document.getElementById("mon-setup-reopen");
  if (!card || !reopen) return;
  const v = last;
  if (!v || !v.setup) {
    card.hidden = true;
    reopen.hidden = true;
    return;
  }
  const steps = computeSteps(v);
  if (!(steps.files.done && steps.model.done && steps.character.done)) incompleteSeen = true;
  const allDone = STEPS.every((s) => s.optional || steps[s.id].done);
  card.hidden = isClosed() || !(reopened || (incompleteSeen && !allDone));
  reopen.hidden = !card.hidden;
  if (card.hidden) return;
  let current = null;                        // 할 차례 = 순서대로 처음 덜 된 단계(선택 단계는 세지 않는다)
  for (const s of STEPS) {
    const step = steps[s.id];
    if (!current && !s.optional && !step.done) current = s.id;
    const state = step.done ? "" : s.optional ? t("선택", { ctx: "처음 설정 단계" })
      : current === s.id ? t("할 차례") : t("대기");
    paintStep(s, step, state, current === s.id);
  }
  paintModelExtra(v, steps.model);
  paintStart(v, steps);
}

/** 점검 결과·상태 → 단계별 {done, text, name?(사용자 데이터 — 모델 이름)}. 문구는 번역된 쉬운 말(서버 사유는 tMsg). */
function computeSteps(v) {
  const d = v.setup;
  const ess = d.essentials || { ok: 0, total: 0, missing: [] };
  const missing = ess.missing || [];
  const model = d.model || {};
  const ch = d.character || {};
  const api = model.mode === "api";
  // 외부 서비스 모드는 그 모드에 필요한 것(감정 분석 + 켠 기능의 엔진)만 센다(서버 readiness.required_essentials) — [전부 다운로드]는
  // 쓰지 않는 엔진까지 받으므로 빠진 항목만 받으라고 한다
  let filesText;
  if (api) {
    filesText = missing.length
      ? t("{0}/{1}개 받음 — 빠진 것: {2}. 다운로드 탭에서 그 항목만 받으세요 (외부 서비스에 필요한 것만)", ess.ok, ess.total, essentialNames(missing))
      : t("{0}/{1}개 받음 (외부 서비스에 필요한 것만)", ess.ok, ess.total);
  } else {
    filesText = missing.length
      ? t("{0}/{1}개 받음 — 빠진 것: {2}. 다운로드 탭의 [전부 다운로드]로 받으세요", ess.ok, ess.total, essentialNames(missing))
      : t("{0}/{1}개 받음", ess.ok, ess.total);
  }
  let modelText;
  if (model.ok) modelText = api ? t("준비됨 (외부 서비스)") : t("준비됨");
  else if (api) modelText = t("{0} — 대화 모델 탭에서 서비스·API 키·모델을 정하고 [설정 적용]을 누르세요", tMsg(model, "problem"));
  else modelText = t("{0} — 대화 모델 탭에서 고른 뒤 [설정 적용]을 누르세요", tMsg(model, "problem"));
  let startText;
  if (v.started) startText = t("서버가 켜졌습니다");
  else if (d.ready) startText = t("준비가 끝났습니다 — [시작]을 누르세요. 대화 모델을 불러오는 데 수십 초 걸릴 수 있습니다");
  else startText = t("①·②를 마치면 시작할 수 있습니다");
  return {
    files: { done: !missing.length, text: filesText },
    model: { done: Boolean(model.ok), text: modelText, name: model.ok ? (model.name || "") : "" },
    character: { done: Boolean(ch.ok), text: ch.ok ? t("이름과 성격이 정해져 있습니다")
      : t("캐릭터 탭에서 이름과 성격을 정하고 [설정 적용]을 누르세요(서버를 켜기 전에 하는 편이 편합니다)") },
    voice: { done: v.voiceOn === true, text: v.voiceOn === true ? t("켜져 있습니다")
      : t("켜면 캐릭터가 소리 내어 말합니다 — 목소리·듣기 탭에서 켜고 [설정 적용]을 누르세요") },
    start: { done: Boolean(v.started), text: startText },
    apps: { done: Boolean(v.appsSeen), text: v.appsSeen ? t("캐릭터 앱이 연결됐습니다")
      : t("이 컴퓨터: OpenMascotAI를 실행하세요 · 다른 컴퓨터: [기기 연결]에서 접속을 허용하세요") },
  };
}

/** 단계 한 줄 — 표시(✓/번호)·상태 칩·안내 글(모델 이름은 data-user-text 칸에). */
function paintStep(s, step, state, current) {
  const row = document.getElementById(`mon-step-${s.id}`);
  const text = document.getElementById(`mon-step-${s.id}-text`);
  const chip = document.getElementById(`mon-step-${s.id}-state`);
  if (!row || !text || !chip) return;
  row.classList.toggle("done", step.done);
  row.classList.toggle("current", current);
  const mark = row.querySelector(".step-mark");
  if (mark) mark.textContent = step.done ? "✓" : mark.dataset.mark;
  chip.textContent = state;
  text.replaceChildren();
  if (step.name) {
    const name = document.createElement("span");
    name.dataset.userText = "";
    name.textContent = step.name;
    text.append(name, document.createTextNode(" — "));
  }
  text.append(document.createTextNode(step.text));
}

/** ②의 덧붙임 — 이 컴퓨터 모드에서 아직 못 골랐고 받을 수 있는 대화 모델이 없으면 방법 안내, 판정 원문(model.tech)은 '▸ 자세히'. */
function paintModelExtra(v, step) {
  const model = (v.setup && v.setup.model) || {};
  const hint = document.getElementById("mon-step-model-hint");
  if (hint) hint.hidden = step.done || model.mode === "api" || v.modelsAvailable !== false;
  fillMore("mon-step-model-more", step.done ? [] : [tMsg(model, "tech")]);
}

/** ⑤ [시작] — ①·②가 끝났고 서버가 꺼져 있을 때만 누를 수 있다(스펙 §3-2). */
function paintStart(v, steps) {
  const btn = document.getElementById("mon-setup-start");
  if (btn) btn.disabled = !(steps.files.done && steps.model.done) || Boolean(v.running);
}
```

- [ ] **Step 5: `monitoring.js`가 '처음 설정' 모듈을 쓰게 하기**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js`(Edit 도구) — 머리 주석의 카드 목록:

바꾸기 전:
```javascript
// 홈(사이드바 data-tab="monitoring") — 위에서부터 DB 열기 실패 카드(복원 안내), 시작하기(첫 실행 준비 ①~④, GET /api/setup-check —
// 보고서 U8), 상태 카드(monitoring/status_card.js — 큰 문장·점 색·[시작]/[중지]/[다시 시도]·[다시 시작]·부품 줄, 스펙 2026-10-13
```
바꾼 뒤:
```javascript
// 홈(사이드바 data-tab="monitoring") — 위에서부터 DB 열기 실패 카드(복원 안내), '처음 설정'(여섯 단계 — monitoring/setup_card.js,
// GET /api/setup-check, 스펙 2026-10-13 control-panel-ui §3-2 — 맨 아래 "처음 설정 다시 보기"가 다시 연다), 상태 카드
// (monitoring/status_card.js — 큰 문장·점 색·[시작]/[중지]/[다시 시도]·[다시 시작]·부품 줄, 스펙 2026-10-13
```

바꾸기 전:
```javascript
// EN: Home tab (data-tab "monitoring") — the DB-failure card, the first-run "getting started" checklist (asks before [Start] when
//     something is missing), the status card (headline, start/stop/retry/restart, plain-word parts row, connected devices),
```
바꾼 뒤:
```javascript
// EN: Home tab (data-tab "monitoring") — the DB-failure card, the six-step "First-time setup" card ([Start] asks first when
//     something is missing), the status card (headline, start/stop/retry/restart, plain-word parts row, connected devices),
```

import:

바꾸기 전:
```javascript
import { clientDisplayName, clientKindLabel, connectedAgoText } from "../client_list.js";
import { goTab } from "../goto.js";
```
바꾼 뒤:
```javascript
import { clientDisplayName, clientKindLabel, connectedAgoText } from "../client_list.js";
import { essentialNames } from "../essentials.js";
import { goTab } from "../goto.js";
```

바꾸기 전:
```javascript
import * as resources from "./monitoring/resources.js";
import * as statusCard from "./monitoring/status_card.js";
```
바꾼 뒤:
```javascript
import * as resources from "./monitoring/resources.js";
import * as setupCard from "./monitoring/setup_card.js";
import * as statusCard from "./monitoring/status_card.js";
```

시작하기 카드 상태 변수 — 표시 이름 표·닫기 기억은 모듈로 갔다. 연결 기기·받을 수 있는 대화 모델을 기억한다:

바꾸기 전:
```javascript
// ── 시작하기 카드(보고서 U8) ──────────────────────────────────────────────────
// 필수 파일 키 → 표시 이름(라이브러리 탭 행 제목과 같은 원문 — 같은 번역을 쓴다). 그릴 때 t()
const ESSENTIAL_LABELS = {
  LlamaCpp: "llama.cpp (Vulkan)", LlamaCppCuda: "llama.cpp (CUDA)",
  GptSoVits: "GptSoVits (TTS 구동/모델)", // loc-key
  Ffmpeg: "FFmpeg (윈도우 전용 · 오디오 처리)", // loc-key
  Emotion: "감정분석 모델", // loc-key
  Asr: "음성인식 모델 (Qwen3-ASR 0.6B)", // loc-key
  Speaker: "화자 인식 모델 (내 목소리만 듣기)", // loc-key
};
// 카드를 닫았다는 기억(브라우저마다) — 막힌 환경(pywebview 일부·프라이빗)이면 이 세션 동안만 닫힌다
const SETUP_CLOSED_KEY = "oma.setupCardClosed";
const SETUP_REFRESH_DEBOUNCE_MS = 500;
let setupData = null;            // 마지막 GET /api/setup-check 응답
let setupTimer = null;           // 디바운스 타이머
let setupSeq = 0;                // 응답 순번 — 늦게 온 옛 응답이 새 결과를 덮지 않게
let setupDismissed = false;      // [✕]로 닫음(기억 포함)
let setupStarted = false;        // 이번 세션에 서버가 준비(running(ready))까지 갔거나 처음부터 실행 중이었다 — 카드는 할 일을 다 했다
let setupIncompleteSeen = false; // 이번 세션에 준비가 덜 된 것을 본 적이 있다 — 다 마치면 ④(시작)만 남은 카드를 계속 보인다
```
바꾼 뒤:
```javascript
// ── '처음 설정'(스펙 2026-10-13 control-panel-ui §3-2 — 그리기는 monitoring/setup_card.js) ──────────────────────
const SETUP_REFRESH_DEBOUNCE_MS = 500;
let setupData = null;            // 마지막 GET /api/setup-check 응답
let setupTimer = null;           // 디바운스 타이머
let setupSeq = 0;                // 응답 순번 — 늦게 온 옛 응답이 새 결과를 덮지 않게
let setupStarted = false;        // 이번 세션에 서버가 준비(running(ready))까지 갔거나 처음부터 실행 중이었다 — ⑤ 서버 시작 ✓
let appsSeen = false;            // 이번 세션에 캐릭터 앱이 하나라도 연결됐다 — ⑥ 캐릭터 앱 켜기 ✓
// 다운로드 탭 '대화 모델' 줄의 키 — 서버 등록부(Core/manager/registry.py build_default_registry)의 키는 모두 이 접두사다
// (tests/manager/test_registry.py가 고정한다 — 캐릭터 말투(LoRA) 줄은 "Lora_"로 시작해 섞이지 않는다). 받을 곳이 정해진 것
// (available)이 하나도 없으면 ②에 "직접 구한 모델을 넣거나 외부 서비스를 쓸 수 있습니다" 안내를 보인다.
const MODEL_DOWNLOAD_PREFIX = "Gemma4_";
const modelAvailability = new Map();   // 대화 모델 다운로드 키 → available(/api/state.downloads·ws download_progress)
```

옛 단계 HTML 함수를 지운다:

바꾸기 전:
```javascript
/**
 * 시작하기 카드 한 단계 행 HTML — 표시(번호/✓)·이름·상태 글·이동 버튼(data-go = 사이드바 탭, 없으면 [시작]).
 * name·goLabel은 이미 번역된 고정 문구(서버 문자열은 넣지 않는다 — 상태 글은 textContent로 따로 채운다).
 */
function stepHtml(id, mark, name, go, goLabel) {
  return `<div class="row setup-step" id="mon-step-${id}"><span class="step-mark" data-mark="${mark}">${mark}</span>` +
    `<span class="step-name">${name}</span><span class="step-text" id="mon-step-${id}-text"></span>` +
    (go ? `<button data-go="${go}">${goLabel}</button>` : `<button id="mon-setup-start" class="accent">${t("시작")}</button>`) +
    `</div>`;
}

/** 탭 DOM을 조립하고 버튼·진단 이벤트·ws status/log([진단] 줄)/reconnect/download_progress를 배선한다. main.js가 부팅 때 한 번 부른다. */
```
바꾼 뒤:
```javascript
/** 탭 DOM을 조립하고 버튼·진단 이벤트·ws status/log([진단] 줄)/reconnect/download_progress를 배선한다. main.js가 부팅 때 한 번 부른다. */
```

옛 시작하기 카드 HTML 자리에 '처음 설정' 카드, 홈 맨 아래에 "처음 설정 다시 보기":

바꾸기 전:
```javascript
    <div class="card notice" id="mon-setup" hidden>
      <div class="row card-head"><h3>${t("시작하기")}</h3><span class="spacer"></span>
        <button id="mon-setup-close" title="${t("이 안내를 닫습니다")}" aria-label="${t("이 안내를 닫습니다")}">✕</button></div>
      <div class="muted">${t("처음 쓸 때 필요한 준비입니다. 위에서부터 차례로 마친 뒤 [시작]을 누르세요.")}</div>
      ${stepHtml("files", "①", t("필수 파일"), "library", t("라이브러리 탭"))}
      ${stepHtml("model", "②", t("대화 모델"), "llm", t("LLM 탭"))}
      ${stepHtml("character", "③", t("캐릭터"), "character", t("캐릭터 탭"))}
      ${stepHtml("start", "④", t("시작"), "", "")}
    </div>
    ${statusCard.cardHtml(clientsRowHtml() + resources.html())}
    ${problemCard.cardHtml()}
    ${panelPrefs.cardHtml()}`;
```
바꾼 뒤:
```javascript
    ${setupCard.cardHtml()}
    ${statusCard.cardHtml(clientsRowHtml() + resources.html())}
    ${problemCard.cardHtml()}
    ${panelPrefs.cardHtml()}
    ${setupCard.reopenHtml()}`;
```

배선 — 옛 `wireSetupCard()` 대신 모듈 init, 다운로드 진행에서 받을 수 있는 대화 모델을 기억:

바꾸기 전:
```javascript
  wireSetupCard();
  document.getElementById("mon-db-error-go").addEventListener("click", () => goTab("sql"));

  on("status", applyStatus);
  // 다운로드가 끝나면 필수 파일·모델 준비가 바뀌었을 수 있다 — 시작하기 카드를 다시 점검한다
  on("download_progress", (p) => { if (p && !p.running && (p.done || p.error)) scheduleSetupCheck(); });
```
바꾼 뒤:
```javascript
  setupCard.init({ onStart: () => { if (!running) startServer(); } });   // '처음 설정' ⑤ [시작]은 [시작] 버튼과 같은 점검을 거친다
  document.getElementById("mon-db-error-go").addEventListener("click", () => goTab("sql"));

  on("status", applyStatus);
  // 다운로드가 끝나면 필수 파일·모델 준비가 바뀌었을 수 있다 — '처음 설정'을 다시 점검한다. 대화 모델 줄은 받을 수 있는지도 기억한다
  on("download_progress", (p) => {
    trackModelDownload(p);
    if (p && !p.running && (p.done || p.error)) scheduleSetupCheck();
  });
  for (const p of Object.values((state && state.downloads) || {})) trackModelDownload(p);
```

바꾸기 전:
```javascript
  setupStarted = Boolean(state && state.status && state.status.running);
  setupDismissed = readSetupClosed();
  applyStatus(state.status);
```
바꾼 뒤:
```javascript
  setupStarted = Boolean(state && state.status && state.status.running);
  applyStatus(state.status);
```

옛 닫기 기억·배선 함수를 지우고 구역 설명을 바꾼다(디바운스 예약 함수부터는 그대로):

바꾸기 전:
```javascript
// ── 시작하기 카드·시작 전 점검(보고서 U8) ───────────────────────────────────
// GET /api/setup-check — {essentials: {ok, total, missing[키]}, model: {ok, mode, name, problem(_i18n)},
// character: {ok, name, concept}, ready}. 저장된 설정 기준이다(미적용 폼 변경은 [설정 적용] 뒤에 반영된다).
/** 카드를 닫았다는 기억을 읽는다(막힌 환경이면 false). */
function readSetupClosed() {
  try { return window.localStorage.getItem(SETUP_CLOSED_KEY) === "1"; } catch (_) { return false; }
}

/** 카드를 닫았다는 기억을 남긴다(막힌 환경이면 이 세션만). */
function writeSetupClosed() {
  try { window.localStorage.setItem(SETUP_CLOSED_KEY, "1"); } catch (_) { /* 이 세션 동안만 닫힌다 */ }
}

/** 시작하기 카드의 이동 버튼(data-go)·[시작]·[✕]를 배선한다. */
function wireSetupCard() {
  const card = document.getElementById("mon-setup");
  card.addEventListener("click", (e) => {
    const go = e.target && e.target.closest && e.target.closest("button[data-go]");
    if (go) goTab(go.dataset.go);
  });
  document.getElementById("mon-setup-start").addEventListener("click", () => { if (!running) startServer(); });
  document.getElementById("mon-setup-close").addEventListener("click", () => {
    setupDismissed = true;
    writeSetupClosed();
    renderSetup();
  });
}

/** 준비 점검을 0.5초 디바운스로 예약한다(다운로드 완료·설정 저장·탭 표시가 몰려도 한 번만 읽는다). */
```
바꾼 뒤:
```javascript
// ── '처음 설정'·시작 전 점검(보고서 U8, 스펙 §3-2) ─────────────────────────────
// GET /api/setup-check — {essentials: {ok, total, missing[키]}, model: {ok, mode, name, problem(_i18n), tech(_i18n)},
// character: {ok, name, concept}, ready}. 저장된 설정 기준이다(미적용 폼 변경은 [설정 적용] 뒤에 반영된다).
/** 준비 점검을 0.5초 디바운스로 예약한다(다운로드 완료·설정 저장·탭 표시가 몰려도 한 번만 읽는다). */
```

옛 단계 계산·그리기(표시 이름 함수부터 `renderSetup` 끝까지)를 모듈 호출로 바꾼다:

바꾸기 전:
```javascript
/** 필수 파일 키 목록을 표시 이름으로 이은 글(번역). */
function essentialNames(keys) {
  return (keys || []).map((k) => (ESSENTIAL_LABELS[k] ? t(ESSENTIAL_LABELS[k]) : k)).join(", ");
}

/** 점검 결과 → 단계별 {done, text}. 문구는 번역된 사람 말(서버 사유는 tMsg). */
function setupSteps(d) {
  const ess = d.essentials || { ok: 0, total: 0, missing: [] };
  const model = d.model || {};
  const ch = d.character || {};
  const filesDone = !(ess.missing || []).length;
  let modelText;
  if (model.ok) modelText = model.mode === "api" ? t("API 모델 {0} — 준비됨", model.name || "") : t("{0} — 준비됨", model.name || "");
  else if (model.mode === "api") modelText = t("{0} — LLM 탭에서 서비스·키·모델 ID를 정하고 [설정 적용]을 누르세요", tMsg(model, "problem"));
  else modelText = t("{0} — 라이브러리 탭 Gemma4_QAT에서 모델을 받은 뒤 LLM 탭에서 고르고 [설정 적용]을 누르세요", tMsg(model, "problem"));
  const chText = ch.ok ? t("이름과 컨셉이 정해져 있습니다")
    : t("캐릭터 탭에서 이름과 컨셉을 정하고 [설정 적용]을 누르세요(서버를 켜기 전에 하는 편이 편합니다)");
  // API 모드는 그 모드에 필요한 것(감정분석 + 켠 기능의 엔진)만 센다(서버 readiness.required_essentials) — [전부 다운로드]는
  // 쓰지 않는 엔진까지 받으므로 빠진 항목만 받으라고 한다
  let filesText;
  if (model.mode === "api") {
    filesText = filesDone ? t("{0}/{1} 준비됨 (API 모드에 필요한 것만)", ess.ok, ess.total)
      : t("{0}/{1} 준비됨 — 빠진 것: {2}. 라이브러리 탭에서 그 항목만 받으세요 (API 모드에 필요한 것만)",
          ess.ok, ess.total, essentialNames(ess.missing));
  } else {
    filesText = filesDone ? t("{0}/{1} 준비됨", ess.ok, ess.total)
      : t("{0}/{1} 준비됨 — 빠진 것: {2}. 라이브러리 탭의 [전부 다운로드]로 받으세요", ess.ok, ess.total, essentialNames(ess.missing));
  }
  return {
    files: { done: filesDone, text: filesText },
    model: { done: Boolean(model.ok), text: modelText },
    character: { done: Boolean(ch.ok), text: chText },
    start: { done: false, text: d.ready ? t("준비가 끝났습니다 — [시작]을 누르세요. 모델을 올리는 데 수십 초 걸릴 수 있습니다")
      : t("①·② 준비가 끝나면 시작할 수 있습니다") },
  };
}

/** 시작하기 카드를 그린다 — 닫았거나 이번 세션에 서버를 이미 띄웠으면 숨긴다. 준비가 처음부터 끝나 있던 경우도 숨긴다. */
function renderSetup() {
  const card = document.getElementById("mon-setup");
  if (!card) return;
  const d = setupData;
  const complete = Boolean(d && d.ready && d.character && d.character.ok);
  if (d && !complete) setupIncompleteSeen = true;
  card.hidden = !d || setupDismissed || setupStarted || (complete && !setupIncompleteSeen);
  if (card.hidden) return;
  const steps = setupSteps(d);
  for (const [id, step] of Object.entries(steps)) {
    const row = document.getElementById(`mon-step-${id}`);
    const text = document.getElementById(`mon-step-${id}-text`);
    if (!row || !text) continue;
    row.classList.toggle("done", step.done);
    const mark = row.querySelector(".step-mark");
    if (mark) mark.textContent = step.done ? "✓" : mark.dataset.mark;
    text.textContent = step.text;
  }
  const start = document.getElementById("mon-setup-start");
  if (start) start.disabled = running;
}

/** [시작] 전 점검(보고서 U8) — 서버가 뜨지 못할 것(필수 파일·대화 모델)이 빠졌으면 목록을 보여 묻는다. 캐릭터만 빠졌으면 묻지 않는다
```
바꾼 뒤:
```javascript
/** '처음 설정' 카드를 지금 점검 결과·상태로 다시 그린다(setup_card.js — 보이는 규칙도 그쪽). */
function renderSetup() {
  setupCard.render({ setup: setupData, voiceOn: savedCfg.voiceOn, started: setupStarted, running, appsSeen,
                     modelsAvailable: modelsAvailable() });
}

/** 다운로드 줄 상태(/api/state.downloads 한 항목·ws download_progress)에서 대화 모델 줄이 받을 수 있는지 기억한다. */
function trackModelDownload(p) {
  if (!p || typeof p.key !== "string" || !p.key.startsWith(MODEL_DOWNLOAD_PREFIX) || p.available === undefined) return;
  modelAvailability.set(p.key, p.available !== false);
}

/** 다운로드 탭에 받을 수 있는 대화 모델이 있는가 — 모르면 null. */
function modelsAvailable() {
  if (!modelAvailability.size) return null;
  return [...modelAvailability.values()].some(Boolean);
}

/** [시작] 전 점검(보고서 U8) — 서버가 뜨지 못할 것(필수 파일·대화 모델)이 빠졌으면 목록을 보여 묻는다. 캐릭터만 빠졌으면 묻지 않는다
```

[시작] 확인 창의 필수 파일 줄 — 쉬운 이름·새 탭 이름:

바꾸기 전:
```javascript
      lines.push(t("· 필수 파일 {0}/{1} — 빠진 것: {2} (라이브러리 탭)", ess.ok, ess.total, essentialNames(ess.missing)));
```
바꾼 뒤:
```javascript
      lines.push(t("· 필요한 파일 {0}/{1} — 빠진 것: {2} (다운로드 탭)", ess.ok, ess.total, essentialNames(ess.missing)));
```

실행 정보 — 캐릭터 앱이 하나라도 연결되면 ⑥을 마친 것으로 기억한다:

바꾸기 전:
```javascript
  lastClients = up && Number.isInteger(d.clients) ? d.clients : null;
  renderClients(up && Array.isArray(d.client_list) ? d.client_list : []);
  renderStatus();
}
```
바꾼 뒤:
```javascript
  lastClients = up && Number.isInteger(d.clients) ? d.clients : null;
  const list = up && Array.isArray(d.client_list) ? d.client_list : [];
  if ((lastClients || 0) > 0 || list.length) appsSeen = true;   // '처음 설정' ⑥ — 이번 세션에 한 번이라도 연결됐다
  renderClients(list);
  renderStatus();
  renderSetup();
}
```

저장값이 바뀌면 '처음 설정' ④(목소리)도 다시 그린다:

바꾸기 전:
```javascript
export function applyConfig(config) {
  rememberConfig(config);
  renderStatus();
}
```
바꾼 뒤:
```javascript
export function applyConfig(config) {
  rememberConfig(config);
  renderStatus();
  renderSetup();
}
```

바꾸기 전:
```javascript
  rememberConfig(cfg && cfg.config);
  renderStatus();
}
```
바꾼 뒤:
```javascript
  rememberConfig(cfg && cfg.config);
  renderStatus();
  renderSetup();
}
```

- [ ] **Step 6: 모양(CSS)**

`OpenMascotAI_Server/Ui/web/css/style.css`(Edit 도구) — 단계 줄은 이제 한 칸(머리 줄 + 덧붙임)이다:

바꾸기 전:
```css
.setup-step { align-items: center; flex-wrap: nowrap; }       /* 긴 안내 글은 그 칸 안에서 줄을 바꾸고 버튼은 오른쪽에 둔다 */
.setup-step > button { flex: 0 0 auto; }
.setup-step .step-mark { width: 1.4em; flex: 0 0 auto; text-align: center; font-weight: 700; color: var(--muted); }
.setup-step.done .step-mark { color: var(--ok); }
.setup-step .step-name { min-width: 92px; flex: 0 0 auto; font-weight: 600; }
.setup-step .step-text { flex: 1 1 auto; min-width: 0; color: var(--muted); }
```
바꾼 뒤:
```css
/* '처음 설정'(tabs/monitoring/setup_card.js, 스펙 §3-2) — 단계 한 칸 = 머리 줄(번호·이름·상태 칩·안내 글·버튼) + ②의 덧붙임 */
.setup-step { padding: 2px 0; }
.setup-step-head { align-items: center; flex-wrap: nowrap; }  /* 긴 안내 글은 그 칸 안에서 줄을 바꾸고 버튼은 오른쪽에 둔다 */
.setup-step-head > button { flex: 0 0 auto; }
.setup-step .step-mark { width: 1.4em; flex: 0 0 auto; text-align: center; font-weight: 700; color: var(--muted); }
.setup-step.done .step-mark { color: var(--ok); }
.setup-step .step-name { min-width: 120px; flex: 0 0 auto; font-weight: 600; }
.setup-step .step-state { flex: 0 0 auto; padding: 0 6px; border: 1px solid var(--border); border-radius: 10px; color: var(--muted); font-size: 11px; }
.setup-step .step-state:empty { display: none; }
.setup-step.current .step-state { border-color: var(--accent); color: #8fb4ff; }
.setup-step .step-text { flex: 1 1 auto; min-width: 0; color: var(--muted); }
.setup-step .step-extra,
.setup-step details.more { margin: 4px 0 0 calc(1.4em + var(--gap)); font-size: 12px; }
/* 홈 맨 아래 "처음 설정 다시 보기" — 링크 모양 버튼 */
.setup-reopen { margin-top: 4px; text-align: center; }
.link-btn { padding: 0; border: 0; background: transparent; color: var(--accent); font-size: 12px; text-decoration: underline; }
.link-btn:hover:not(:disabled) { border: 0; background: transparent; color: #8fb4ff; }
```

- [ ] **Step 7: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

그다음 스크래치 폴더에 아래 내용의 `fill_home_task5.json`을 Write 도구로 만든다. 문맥 번역("선택" — 처음 설정 단계)이 있어 목록 모양으로 쓴다(`sync`는 옛 시작하기 카드 문구를 지운다).

```json
[
  {"ko": "대화 엔진 (모든 그래픽카드)", "ctx": "", "en": "Chat engine (any graphics card)"},
  {"ko": "대화 엔진 (NVIDIA 전용, 선택)", "ctx": "", "en": "Chat engine (NVIDIA only, optional)"},
  {"ko": "목소리 엔진", "ctx": "", "en": "Voice engine"},
  {"ko": "소리 변환 도구", "ctx": "", "en": "Audio converter"},
  {"ko": "감정 분석 모델", "ctx": "", "en": "Emotion analysis model"},
  {"ko": "음성 인식 모델", "ctx": "", "en": "Speech recognition model"},
  {"ko": "내 목소리 인식 모델", "ctx": "", "en": "My-voice recognition model"},
  {"ko": "필요한 파일 받기", "ctx": "", "en": "Download the required files"},
  {"ko": "대화 모델 고르기", "ctx": "", "en": "Choose a chat model"},
  {"ko": "캐릭터 정하기", "ctx": "", "en": "Set up your character"},
  {"ko": "목소리 켜기 (선택)", "ctx": "", "en": "Turn on the voice (optional)"},
  {"ko": "캐릭터 앱 켜기", "ctx": "", "en": "Open the character app"},
  {"ko": "직접 구한 모델을 넣거나 외부 서비스를 쓸 수 있습니다", "ctx": "", "en": "You can add a model you got yourself or use an external service"},
  {"ko": "방법 보기 ↗", "ctx": "", "en": "See how ↗"},
  {"ko": "처음 설정", "ctx": "", "en": "First-time setup"},
  {"ko": "이 안내를 닫습니다 — 홈 맨 아래 '처음 설정 다시 보기'로 다시 열 수 있습니다", "ctx": "", "en": "Closes this guide - reopen it with 'Show first-time setup again' at the bottom of Home"},
  {"ko": "처음 쓸 때 필요한 준비입니다. 위에서부터 차례로 마치세요.", "ctx": "", "en": "What you need before the first use. Work through it from the top."},
  {"ko": "처음 설정 다시 보기", "ctx": "", "en": "Show first-time setup again"},
  {"ko": "선택", "ctx": "처음 설정 단계", "en": "optional"},
  {"ko": "할 차례", "ctx": "", "en": "up next"},
  {"ko": "대기", "ctx": "", "en": "waiting"},
  {"ko": "{0}/{1}개 받음 — 빠진 것: {2}. 다운로드 탭에서 그 항목만 받으세요 (외부 서비스에 필요한 것만)", "ctx": "", "en": "{0}/{1} downloaded - missing: {2}. Download just those on the Downloads tab (only what the external service needs)"},
  {"ko": "{0}/{1}개 받음 (외부 서비스에 필요한 것만)", "ctx": "", "en": "{0}/{1} downloaded (only what the external service needs)"},
  {"ko": "{0}/{1}개 받음 — 빠진 것: {2}. 다운로드 탭의 [전부 다운로드]로 받으세요", "ctx": "", "en": "{0}/{1} downloaded - missing: {2}. Get them with [Download all] on the Downloads tab"},
  {"ko": "{0}/{1}개 받음", "ctx": "", "en": "{0}/{1} downloaded"},
  {"ko": "준비됨 (외부 서비스)", "ctx": "", "en": "ready (external service)"},
  {"ko": "{0} — 대화 모델 탭에서 서비스·API 키·모델을 정하고 [설정 적용]을 누르세요", "ctx": "", "en": "{0} - choose the service, API key and model on the Chat model tab, then click [Apply settings]"},
  {"ko": "{0} — 대화 모델 탭에서 고른 뒤 [설정 적용]을 누르세요", "ctx": "", "en": "{0} - choose one on the Chat model tab, then click [Apply settings]"},
  {"ko": "서버가 켜졌습니다", "ctx": "", "en": "The server is on"},
  {"ko": "준비가 끝났습니다 — [시작]을 누르세요. 대화 모델을 불러오는 데 수십 초 걸릴 수 있습니다", "ctx": "", "en": "Ready - click [Start]. Loading the chat model can take up to a minute"},
  {"ko": "①·②를 마치면 시작할 수 있습니다", "ctx": "", "en": "You can start once steps 1 and 2 are done"},
  {"ko": "이름과 성격이 정해져 있습니다", "ctx": "", "en": "The name and personality are set"},
  {"ko": "캐릭터 탭에서 이름과 성격을 정하고 [설정 적용]을 누르세요(서버를 켜기 전에 하는 편이 편합니다)", "ctx": "", "en": "Set the name and personality on the Character tab, then click [Apply settings] (easier before you start the server)"},
  {"ko": "켜져 있습니다", "ctx": "", "en": "On"},
  {"ko": "켜면 캐릭터가 소리 내어 말합니다 — 목소리·듣기 탭에서 켜고 [설정 적용]을 누르세요", "ctx": "", "en": "Turn it on and your character speaks out loud - switch it on on the Voice & listening tab, then click [Apply settings]"},
  {"ko": "캐릭터 앱이 연결됐습니다", "ctx": "", "en": "A character app is connected"},
  {"ko": "이 컴퓨터: OpenMascotAI를 실행하세요 · 다른 컴퓨터: [기기 연결]에서 접속을 허용하세요", "ctx": "", "en": "This computer: run OpenMascotAI · Another computer: allow access on [Devices]"},
  {"ko": "· 필요한 파일 {0}/{1} — 빠진 것: {2} (다운로드 탭)", "ctx": "", "en": "· Required files {0}/{1} - missing: {2} (Downloads tab)"}
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 8: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — `116 passed`

Run: `$PY -m pytest tests/manager/test_registry.py -q -p no:cacheprovider`
Expected: PASS(대화 모델 다운로드 키 접두사 `Gemma4_` 규칙이 그대로다)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): `essentials.js`·`tabs/monitoring/setup_card.js`·`tabs/monitoring.js`를 Node ESM 문법 검사.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/essentials.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring/setup_card.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 홈 '처음 설정' 여섯 단계(필요한 파일·대화 모델·캐릭터·목소리(선택)·서버 시작·캐릭터 앱) — 상태·바로 가기·저절로 접힘·세션 동안만 닫기·'처음 설정 다시 보기', 필수 파일 쉬운 이름(essentials.js)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```


### Task 6: DB 오류 카드 쉬운 말·'▸ 자세히', 기본 보기의 결과 알림 클릭, [다시 시작] 안내 문구

홈의 남은 옛 문구를 정리한다. DB 열기 실패 카드 — 제목·안내를 쉬운 말로("DB 탭의 [DB 가져오기(복원)]" → "데이터 탭에서 되돌릴 수 있습니다"), 버튼은 Task 2의 바로 가기 이름("데이터로 가기"), 서버가 주는 원문 `db_error_tech`는 '▸ 자세히'(3b 후속). 결과 알림 글을 누르면 '기록·진단'(고급)이 보일 때만 그 탭으로 가고, 기본 보기에서는 아무 데도 가지 않는다 — 예전에는 홈으로 갔는데 홈에는 이제 로그가 없다(2단계 최종 검토). 그때는 누를 수 있는 모양(밑줄·손가락)도 빼고, 글 풍선은 지금처럼 전체 문구다. 저장 뒤 재시작을 미룬 안내와 프로필 불러오기 안내의 "모니터링 탭에서 [재시작]"을 홈의 새 버튼 이름 "홈에서 [다시 시작]"으로 바꾼다.

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js` (DB 카드)
- Modify: `OpenMascotAI_Server/Ui/web/js/notice.js` (기본 보기 클릭·누를 수 있는 모양)
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (재시작 안내 문구·주석)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js` (재시작 안내 문구)
- Modify: `OpenMascotAI_Server/Ui/web/index.html` (주석)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css`
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구).

```python


def test_home_db_card_notice_click_and_restart_wording():
    """홈 단계 마무리(스펙 2026-10-13 control-panel-ui §3) — DB 열기 실패 카드는 쉬운 말·데이터 탭 바로 가기·원문(db_error_tech)은
    '▸ 자세히'(3b 후속). 결과 알림 글은 '기록·진단'(고급)이 보일 때만 그 탭으로 — 기본 보기에서는 아무 데도 가지 않고 누를 수 있는
    모양도 뺀다(홈엔 로그가 없다 — 2단계 최종 검토). 재시작을 미룬 안내는 홈의 새 버튼 이름 [다시 시작]."""
    mon = _read("tabs/monitoring.js")
    for needle in ('moreHtml("mon-db-error-more")', 'tMsg(state, "db_error_tech")', 'goLabel("sql")', 'goTab("sql")',
                   't("데이터 파일에 문제가 있습니다")'):
        assert needle in mon, f"monitoring.js: {needle} 누락"
    card = mon[mon.index('id="mon-db-error"'):mon.index("setupCard.cardHtml()")]
    for old in ("DB 탭", "DB 가져오기", "데이터베이스"):
        assert old not in card, f"DB 카드에 옛 이름 {old!r}"
    notice = _read("notice.js")
    wire = _fn_body(notice, "function wire(")
    assert 'nav-btn[data-tab="monitoring"]' not in notice, "기본 보기에서 홈으로 보내지 않는다(홈엔 로그가 없다)"
    assert "const btn = logsButton();" in wire and "if (btn) btn.click();" in wire
    assert 'classList.toggle("linked", linked)' in _fn_body(notice, "function syncHint(")
    css = _read_css("style.css")
    assert ".result-notice .notice-text.linked:hover" in css and ".result-notice .notice-text:not(.linked)" in css
    assert 't("설정 저장됨 — 홈에서 [다시 시작]을 누르면 반영됩니다")' in _read("main.js")
    assert 't("홈에서 [다시 시작]을 누르면 대화에 반영됩니다")' in _read("tabs/character/profiles.js")
    for rel in ("main.js", "tabs/character/profiles.js"):
        assert "[재시작]하면" not in _read(rel), f"{rel}: 홈 버튼 이름은 이제 [다시 시작]"
```

결과 알림 클릭을 보던 기존 테스트 둘을 고친다. `test_result_notice_sits_above_apply_and_fails_stay_until_closed`:

바꾸기 전:
```python
    """U1: 사이드바 [설정 적용] 위 한 줄 알림 — 성공·경고는 잠시 뒤 사라지고 실패는 닫을 때까지 남는다. 누르면 기록·진단이 보이면 그 탭, 아니면 모니터링."""
```
바꾼 뒤:
```python
    """U1: 사이드바 [설정 적용] 위 한 줄 알림 — 성공·경고는 잠시 뒤 사라지고 실패는 닫을 때까지 남는다. 누르면 기록·진단이 보일 때만 그 탭(홈 단계)."""
```

바꾸기 전:
```python
    for needle in ("export function notify(", "export function dismiss(", '"log-success"', '"log-warning"',
                   '"log-error"', 'nav-btn[data-tab="monitoring"]'):
```
바꾼 뒤:
```python
    for needle in ("export function notify(", "export function dismiss(", '"log-success"', '"log-warning"',
                   '"log-error"', 'nav-btn[data-tab="logs"]'):
```

`test_result_notice_opens_the_logs_tab_when_shown`:

바꾸기 전:
```python
    """결과 알림 글을 누르면 자세한 줄이 있는 '기록·진단' 탭으로 — 고급 전용 탭이라 버튼이 보일 때만, 숨어 있으면 모니터링 탭(2단계)."""
```
바꾼 뒤:
```python
    """결과 알림 글을 누르면 자세한 줄이 있는 '기록·진단' 탭으로 — 고급 전용 탭이라 버튼이 보일 때만, 숨어 있으면 아무 데도 가지 않는다
    (2단계에는 모니터링 탭으로 갔지만 홈 단계부터 홈엔 로그가 없다)."""
```

바꾸기 전:
```python
    assert "logsButton() ||" in wire and 'nav-btn[data-tab="monitoring"]' in wire
```
바꾼 뒤:
```python
    assert "logsButton()" in wire and "logsButton() ||" not in wire and 'nav-btn[data-tab="monitoring"]' not in wire
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider -k "db_card_notice_click or result_notice"`
Expected: FAIL — `2 failed`(`test_home_db_card_notice_click_and_restart_wording` — `moreHtml("mon-db-error-more")` 없음, `test_result_notice_opens_the_logs_tab_when_shown` — `logsButton() ||`가 아직 있음. `test_result_notice_sits_above_apply…`는 바늘을 `nav-btn[data-tab="logs"]`로 바꿔 지금도 통과한다)

- [ ] **Step 3: DB 오류 카드**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js`(Edit 도구) — import:

바꾸기 전:
```javascript
import { essentialNames } from "../essentials.js";
import { goTab } from "../goto.js";
```
바꾼 뒤:
```javascript
import { fillMore, moreHtml } from "../details.js";
import { essentialNames } from "../essentials.js";
import { goLabel, goTab } from "../goto.js";
```

카드 HTML:

바꾸기 전:
```javascript
    <div class="card boot-error" id="mon-db-error" hidden>
      <h3>${t("데이터베이스를 열지 못했습니다")}</h3>
      <p class="muted" id="mon-db-error-reason"></p>
      <p class="muted">${t("DB 탭의 [DB 가져오기(복원)]로 백업 파일을 고르면 되돌릴 수 있습니다. 자동 백업은 서버 폴더의 data/backups 안에 있습니다.")}</p>
      <button id="mon-db-error-go" class="accent">${t("DB 탭으로")}</button>
    </div>
```
바꾼 뒤:
```javascript
    <div class="card boot-error" id="mon-db-error" hidden>
      <h3>${t("데이터 파일에 문제가 있습니다")}</h3>
      <p class="muted" id="mon-db-error-reason"></p>
      <p class="muted">${t("백업 파일이 있으면 데이터 탭에서 되돌릴 수 있습니다. 자동 백업은 서버 폴더의 data/backups 안에 있습니다.")}</p>
      <button id="mon-db-error-go" class="accent">${goLabel("sql")}</button>
      ${moreHtml("mon-db-error-more")}
    </div>
```

사유 채우기 — 원문은 '▸ 자세히':

바꾸기 전:
```javascript
  // DB 열기 실패(조사 A2 #16) — 사유(서버 문구)는 textContent로만
  const dbError = state && state.db_error ? tMsg(state, "db_error") : "";
  document.getElementById("mon-db-error").hidden = !dbError;
  document.getElementById("mon-db-error-reason").textContent = dbError ? t("사유: {0}", dbError) : "";
```
바꾼 뒤:
```javascript
  // DB 열기 실패(조사 A2 #16) — 사유(서버의 쉬운 문구)는 textContent로만, 원문(db_error_tech — 예외·경로)은 '▸ 자세히'(3b)
  const dbError = state && state.db_error ? tMsg(state, "db_error") : "";
  document.getElementById("mon-db-error").hidden = !dbError;
  document.getElementById("mon-db-error-reason").textContent = dbError ? t("사유: {0}", dbError) : "";
  fillMore("mon-db-error-more", dbError ? [tMsg(state, "db_error_tech")] : []);
```

- [ ] **Step 4: 결과 알림 — 기본 보기에서는 누를 수 없는 글**

`OpenMascotAI_Server/Ui/web/js/notice.js`(Edit 도구) — 머리 주석:

바꾸기 전:
```javascript
// 사라지며 실패는 [✕]로 닫을 때까지 남는다(새 알림이 오면 바뀐다). 글을 누르면 자세한 줄이 있는 '기록·진단' 탭으로 간다 —
// 고급 전용 탭이라 '고급 설정 보기'가 꺼져 버튼이 숨어 있으면 모니터링 탭으로(스펙 2026-10-13 control-panel-ui §2).
```
바꾼 뒤:
```javascript
// 사라지며 실패는 [✕]로 닫을 때까지 남는다(새 알림이 오면 바뀐다). 글을 누르면 자세한 줄이 있는 '기록·진단' 탭으로 간다 —
// 고급 전용 탭이라 '고급 설정 보기'가 꺼져 버튼이 숨어 있으면 아무 데도 가지 않고 누를 수 있는 모양도 뺀다(홈 단계 — 홈에는 로그가
// 없다. 서버 문제는 홈 '문제' 카드가 따로 보인다, 스펙 2026-10-13 control-panel-ui §2·§3-3).
```

바꾸기 전:
```javascript
//     dismissed; clicking the text opens the logs tab (the monitoring tab while that advanced-only tab is hidden).
```
바꾼 뒤:
```javascript
//     dismissed; clicking the text opens the logs tab (does nothing while that advanced-only tab is hidden).
```

글 풍선과 함께 누를 수 있는 모양(`.linked`)을 맞춘다:

바꾸기 전:
```javascript
/** 결과 알림 글의 풍선 — '기록·진단'이 보일 때만 "눌러서 … 이동", 아니면 속성을 지워 #result-notice의 전체 문구 풍선이 보이게("" 은 부모 풍선을 막는다). */
function syncHint(p) {
  if (logsButton()) p.text.title = t("눌러서 기록·진단 탭의 로그로 이동");
  else p.text.removeAttribute("title");
}
```
바꾼 뒤:
```javascript
/** 결과 알림 글의 풍선·모양 — '기록·진단'이 보일 때만 "눌러서 … 이동"과 누를 수 있는 모양(.linked — 밑줄·손가락), 아니면 속성을 지워
 *  #result-notice의 전체 문구 풍선이 보이게("" 은 부모 풍선을 막는다) 하고 보통 글 모양으로. */
function syncHint(p) {
  const linked = Boolean(logsButton());
  p.text.classList.toggle("linked", linked);
  if (linked) p.text.title = t("눌러서 기록·진단 탭의 로그로 이동");
  else p.text.removeAttribute("title");
}
```

바꾸기 전:
```javascript
 * 글 클릭 → '기록·진단' 탭(자세한 줄은 System 로그에 — 숨어 있으면 모니터링 탭), [✕] → 닫기. 처음 알릴 때 한 번만 배선한다.
```
바꾼 뒤:
```javascript
 * 글 클릭 → '기록·진단' 탭(자세한 줄은 System 로그에 — 숨어 있으면 아무 데도 가지 않는다), [✕] → 닫기. 처음 알릴 때 한 번만 배선한다.
```

바꾸기 전:
```javascript
  p.text.addEventListener("click", () => {
    const btn = logsButton() || document.querySelector('.nav-btn[data-tab="monitoring"]');
    if (btn) btn.click();
  });
```
바꾼 뒤:
```javascript
  p.text.addEventListener("click", () => {
    // 기본 보기(기록·진단 숨김)에서는 가지 않는다 — 홈에는 로그가 없어 홈으로 보내면 눌러도 아무것도 안 보였다(2단계 최종 검토)
    const btn = logsButton();
    if (btn) btn.click();
  });
```

`OpenMascotAI_Server/Ui/web/css/style.css`(Edit 도구):

바꾸기 전:
```css
.result-notice .notice-text:hover:not(:disabled) { background: transparent; text-decoration: underline; }
```
바꾼 뒤:
```css
/* 누를 수 있는 모양은 '기록·진단'이 보일 때만(.linked — notice.js syncHint). 기본 보기에서는 보통 글이다 */
.result-notice .notice-text:not(.linked) { cursor: default; }
.result-notice .notice-text:hover:not(:disabled) { background: transparent; }
.result-notice .notice-text.linked:hover:not(:disabled) { text-decoration: underline; }
```

`OpenMascotAI_Server/Ui/web/index.html`(Edit 도구) — 주석:

바꾸기 전:
```html
      <!-- 결과 알림(js/notice.js, 보고서 U1) — 성공 초록·경고 노랑·실패 빨강. 글을 누르면 기록·진단 탭(숨어 있으면 모니터링 탭), ✕로 닫는다 -->
```
바꾼 뒤:
```html
      <!-- 결과 알림(js/notice.js, 보고서 U1) — 성공 초록·경고 노랑·실패 빨강. 글을 누르면 기록·진단 탭(숨어 있으면 가지 않는다), ✕로 닫는다 -->
```

- [ ] **Step 5: [다시 시작] 안내 문구**

`OpenMascotAI_Server/Ui/web/js/main.js`(Edit 도구):

바꾸기 전:
```javascript
    report(t("설정 저장됨 — 모니터링 탭에서 [재시작]하면 반영됩니다"), "log-warning");
```
바꾼 뒤:
```javascript
    report(t("설정 저장됨 — 홈에서 [다시 시작]을 누르면 반영됩니다"), "log-warning");
```

바꾸기 전:
```javascript
 * 부팅 실패 — 상태·설정을 못 읽으면 탭이 빈 채로 남으므로 모니터링 탭에 사유와 [다시 시도]를 보인다.
```
바꾼 뒤:
```javascript
 * 부팅 실패 — 상태·설정을 못 읽으면 탭이 빈 채로 남으므로 홈(모니터링 탭) 맨 위에 사유와 [다시 시도]를 보인다.
```

`OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js`(Edit 도구):

바꾸기 전:
```javascript
      tail = t("모니터링 탭에서 [재시작]하면 대화에 반영됩니다");
```
바꾼 뒤:
```javascript
      tail = t("홈에서 [다시 시작]을 누르면 대화에 반영됩니다");
```

- [ ] **Step 6: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

그다음 스크래치 폴더에 아래 내용의 `fill_home_task6.json`을 Write 도구로 만든다(`sync`는 옛 DB 카드·재시작 문구를 지운다).

```json
{
  "데이터 파일에 문제가 있습니다": "There's a problem with the data file",
  "백업 파일이 있으면 데이터 탭에서 되돌릴 수 있습니다. 자동 백업은 서버 폴더의 data/backups 안에 있습니다.": "If you have a backup file, you can restore it on the Data tab. Automatic backups are in data/backups in the server folder.",
  "설정 저장됨 — 홈에서 [다시 시작]을 누르면 반영됩니다": "Settings saved - click [Restart] on Home to apply them",
  "홈에서 [다시 시작]을 누르면 대화에 반영됩니다": "Click [Restart] on Home to use it in conversations"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 7: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — `117 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): `tabs/monitoring.js`·`notice.js`·`main.js`·`tabs/character/profiles.js`를 Node ESM 문법 검사.

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js OpenMascotAI_Server/Ui/web/js/notice.js OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js OpenMascotAI_Server/Ui/web/index.html OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "fix(web): 홈 DB 오류 카드 쉬운 말·데이터로 가기·원문은 ▸ 자세히, 기본 보기에서 결과 알림 클릭은 이동하지 않음, 재시작 안내는 홈의 [다시 시작]

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```


### Task 7: 기본 보기에서 안 보이던 결과 안내를 사이드바 알림으로

2단계 뒤 기본 보기에는 로그창이 없다('기록·진단'은 고급 전용). 그런데 버튼 결과 몇 개는 정보 줄(`log-info`)로 System 로그에만 남아 — 사이드바 알림은 성공·경고·실패만 띄운다(`notice.js` `KINDS`) — 기본 보기에서는 버튼이 죽은 것처럼 보인다(2단계 최종 검토 목록): 대화 모델 탭 맨 위 저사양·원래대로 네 가지, 그래픽카드 하나는 선택돼야 한다는 안내, 샘플링·생성 파라미터 [기본값으로], 기억 탭의 직접 작성 항목 없음, 캐릭터 말투 합치기 시작·취소. 각 줄의 종류만 알림이 뜨는 것(성공 `log-success`·경고 `log-warning`)으로 바꾼다 — 문구는 그대로다(그 탭들의 쉬운 말·'카드 안 상태 줄'은 탭별 기본 화면 단계). 저사양 카드는 `appendLog`를 직접 부르던 것을 다른 탭과 같은 결과 한 줄 함수(`report` — 로그 + 알림)로 바꾼다.

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/gpu.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/memory.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/model_select.js`
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구).

```python


def test_basic_view_results_reach_the_sidebar_notice():
    """기본 보기에는 로그창이 없다(2단계 — '기록·진단'은 고급 전용). 버튼을 누른 결과를 정보 줄(log-info)로 System 로그에만 남기면 기본
    보기에서는 버튼이 죽은 것처럼 보인다(2단계 최종 검토) — 결과 안내는 사이드바 알림이 뜨는 종류(성공·경고)로 남긴다. 문구는 그대로,
    카드 안 상태 줄은 탭별 기본 화면 단계."""
    pm = _read("tabs/llm/provider_mode.js")
    assert 'from "../../notice.js"' in pm and "notify(message, css)" in _fn_body(pm, "function report(")
    for text, css in (("이미 저사양 설정입니다 (TTS CPU 또는 끄기 · 감정분석 CPU · 음성인식 끄기)", "log-warning"),
                      ("저사양 프리셋을 적용했습니다 — 설정 적용을 누르면 반영됩니다", "log-success"),
                      ("이미 원래 설정입니다", "log-warning"),
                      ("원래 설정으로 되돌렸습니다 — 설정 적용을 누르면 반영됩니다", "log-success")):
        assert f'report(t("{text}"), "{css}")' in pm, f"provider_mode.js: {text}"
    assert '"log-info"' not in pm, "결과 안내를 로그에만 남기지 않는다"
    for rel, text, css in (("tabs/llm/gpu.js", "최소 하나의 GPU는 선택되어야 합니다.", "log-warning"),
                           ("tabs/llm.js", "샘플링을 기본값으로 되돌렸습니다 — [설정 적용]을 누르면 저장됩니다", "log-success"),
                           ("tabs/llm/api_view.js", "생성 파라미터를 기본값으로 되돌렸습니다 — [설정 적용]을 누르면 저장됩니다", "log-success"),
                           ("tabs/memory.js", "직접 작성 항목이 없습니다", "log-warning")):
        assert f'log(t("{text}"), "{css}")' in _read(rel), f"{rel}: {text}"
    sel = _read("tabs/llm/model_select.js")
    assert 'log(t("[LoRA 합치기] 시작: {0} (예상 {1})", fileName, res.estimate_text || "-"), "log-success")' in sel
    assert 'log(t("[LoRA 합치기] 취소를 요청했습니다"), "log-success")' in sel
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider -k "results_reach_the_sidebar_notice"`
Expected: FAIL — `1 failed`(`provider_mode.js`가 `notice.js`를 아직 import하지 않는다)

- [ ] **Step 3: 저사양·원래대로 결과를 알림으로**

`OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js`(Edit 도구):

바꾸기 전:
```javascript
import { on } from "../../ws.js";
import { appendLog } from "../logs.js";
import { t } from "../../i18n.js";
```
바꾼 뒤:
```javascript
import { on } from "../../ws.js";
import { notify } from "../../notice.js";
import { appendLog } from "../logs.js";
import { t } from "../../i18n.js";
```

바꾸기 전:
```javascript
let formModeKnown = false;   // oma:provider-mode-view를 한 번이라도 받았나 — 받기 전엔 저장 모드로 시드한다
```
바꾼 뒤:
```javascript
let formModeKnown = false;   // oma:provider-mode-view를 한 번이라도 받았나 — 받기 전엔 저장 모드로 시드한다

/** 결과 한 줄 — System 로그창에 남기고 사이드바 알림에도 보인다(보고서 U1 — 다른 탭 log() 래퍼와 같은 규칙). 기본 보기에는 로그창이
 *  없어(2단계) 정보 줄로만 남기면 버튼이 죽은 것처럼 보인다 — 저사양·원래대로 결과는 성공·경고로 남긴다(홈 단계). */
function report(message, css) {
  appendLog({ channel: "system", css, message });
  notify(message, css);
}
```

바꾸기 전:
```javascript
      appendLog({ channel: "system", css: "log-info", message: t("이미 저사양 설정입니다 (TTS CPU 또는 끄기 · 감정분석 CPU · 음성인식 끄기)") });
```
바꾼 뒤:
```javascript
      report(t("이미 저사양 설정입니다 (TTS CPU 또는 끄기 · 감정분석 CPU · 음성인식 끄기)"), "log-warning");
```

바꾸기 전:
```javascript
    appendLog({ channel: "system", css: "log-info", message: t("저사양 프리셋을 적용했습니다 — 설정 적용을 누르면 반영됩니다") });
```
바꾼 뒤:
```javascript
    report(t("저사양 프리셋을 적용했습니다 — 설정 적용을 누르면 반영됩니다"), "log-success");
```

바꾸기 전:
```javascript
      appendLog({ channel: "system", css: "log-info", message: t("이미 원래 설정입니다") });
```
바꾼 뒤:
```javascript
      report(t("이미 원래 설정입니다"), "log-warning");
```

바꾸기 전:
```javascript
    appendLog({ channel: "system", css: "log-info", message: t("원래 설정으로 되돌렸습니다 — 설정 적용을 누르면 반영됩니다") });
```
바꾼 뒤:
```javascript
    report(t("원래 설정으로 되돌렸습니다 — 설정 적용을 누르면 반영됩니다"), "log-success");
```

- [ ] **Step 4: 나머지 결과 줄의 종류를 바꾸기**

각 파일의 `log()` 래퍼는 이미 알림으로 분기한다(`notify(message, css)`) — 둘째 인자만 더한다(Edit 도구).

`OpenMascotAI_Server/Ui/web/js/tabs/llm/gpu.js`:

바꾸기 전:
```javascript
    log(t("최소 하나의 GPU는 선택되어야 합니다."));
```
바꾼 뒤:
```javascript
    log(t("최소 하나의 GPU는 선택되어야 합니다."), "log-warning");
```

`OpenMascotAI_Server/Ui/web/js/tabs/llm.js`:

바꾸기 전:
```javascript
  log(t("샘플링을 기본값으로 되돌렸습니다 — [설정 적용]을 누르면 저장됩니다"));
```
바꾼 뒤:
```javascript
  log(t("샘플링을 기본값으로 되돌렸습니다 — [설정 적용]을 누르면 저장됩니다"), "log-success");
```

`OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js`:

바꾸기 전:
```javascript
  log(t("생성 파라미터를 기본값으로 되돌렸습니다 — [설정 적용]을 누르면 저장됩니다"));
```
바꾼 뒤:
```javascript
  log(t("생성 파라미터를 기본값으로 되돌렸습니다 — [설정 적용]을 누르면 저장됩니다"), "log-success");
```

`OpenMascotAI_Server/Ui/web/js/tabs/memory.js`:

바꾸기 전:
```javascript
    if (n === 0) { log(t("직접 작성 항목이 없습니다")); return; }
```
바꾼 뒤:
```javascript
    if (n === 0) { log(t("직접 작성 항목이 없습니다"), "log-warning"); return; }
```

`OpenMascotAI_Server/Ui/web/js/tabs/llm/model_select.js`:

바꾸기 전:
```javascript
    log(t("[LoRA 합치기] 시작: {0} (예상 {1})", fileName, res.estimate_text || "-"));
```
바꾼 뒤:
```javascript
    log(t("[LoRA 합치기] 시작: {0} (예상 {1})", fileName, res.estimate_text || "-"), "log-success");
```

바꾸기 전:
```javascript
    log(t("[LoRA 합치기] 취소를 요청했습니다"));
```
바꾼 뒤:
```javascript
    log(t("[LoRA 합치기] 취소를 요청했습니다"), "log-success");
```

- [ ] **Step 5: 테스트가 통과하는지 확인**

문구는 바뀌지 않았다 — 번역 표는 그대로다(게이트는 돌린다).

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — `118 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): 고친 여섯 파일을 Node ESM 문법 검사.

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js OpenMascotAI_Server/Ui/web/js/tabs/llm/gpu.js OpenMascotAI_Server/Ui/web/js/tabs/llm.js OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js OpenMascotAI_Server/Ui/web/js/tabs/memory.js OpenMascotAI_Server/Ui/web/js/tabs/llm/model_select.js OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "fix(web): 기본 보기에서 안 보이던 버튼 결과(저사양·원래대로·그래픽카드 하나·기본값으로·직접 작성 항목 없음·말투 합치기)를 사이드바 알림으로

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```


### Task 8: 마무리 — 홈 기본 화면 문구 게이트, 괄호 검사 목록을 폴더 훑기로, 화면 확인·수집기

홈 모듈의 고정 문구(t() 원문·`loc-key` 상수)를 브라우저 없이 금지어 검사기로 보는 게이트를 더한다(서버 문구 게이트 `tests/manager/test_basic_view_copy.py`에 웹 홈 모듈 줄 — 수집기 `scripts/ui/collect_panel.py`는 CI에서 못 돌린다). 웹 계약 테스트의 괄호 균형 목록은 손으로 적던 목록 대신 `js/` 폴더를 훑는다(2단계 최종 검토 — `i18n.js`·`ws.js`가 빠져 있었다). 스타일 시트 머리 주석의 구역 이름을 고친 뒤, 관리 서버를 새 코드로 띄워 홈을 눈으로 확인하고 수집기로 홈 금지어 0건을 확인한다.

**Files:**
- Modify: `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` (웹 홈 모듈 게이트)
- Modify: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` (괄호 균형 — 폴더 훑기)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (머리 주석)

- [ ] **Step 1: 게이트 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` 끝에 덧붙인다(Edit 도구).

```python


# ── 웹 홈(스펙 2026-10-13 control-panel-ui §3·§9-1) — 기본 화면 홈 모듈의 고정 문구 ────────────────────────────────────
# 홈 단계에서 다시 쓴 모듈의 t() 원문·loc-key 상수(번역 추출기 i18n_scan.scan_js와 같은 규칙)를 같은 검사기로 본다 — 한국어와 en.json의
# 영어. 브라우저 수집기(scripts/ui/collect_panel.py)는 CI에서 못 돌려 이 게이트가 회귀를 먼저 잡는다. 사용자 데이터(모델·기기·그래픽카드
# 이름)·'▸ 자세히' 원문은 값으로만 들어와 여기 없다. 빼는 모듈: 진단 정보 복사 글(tabs/monitoring/diag_copy.js — 문의용 원문)·진단 묶음
# 미리보기(tabs/monitoring/diag_bundle.js — 묶음에 든 파일을 설명하는 창, 패널 안 창 단계에서 다시 본다)·그래픽카드 줄 공용
# (gpu_meter.js — 부하 줄은 '기록·진단' 탭만).
WEB_JS = SERVER_DIR / "Ui" / "web" / "js"
HOME_WEB_FILES = ("tabs/monitoring.js", "tabs/monitoring/status_card.js", "tabs/monitoring/problem_card.js",
                  "tabs/monitoring/setup_card.js", "tabs/monitoring/resources.js", "tabs/monitoring/panel_prefs.js",
                  "goto.js", "details.js", "essentials.js", "client_screens.js", "usage_summary.js", "client_list.js")


def test_home_web_strings_have_no_dev_terms():
    """홈 기본 화면 모듈(상태 카드·'처음 설정'·'문제' 카드·자원 줄·'켜는 방법'과 그 공용 도우미)의 고정 문구에 금지어가 없다 — 한국어·영어
    (스펙 2026-10-13 control-panel-ui §3·§9-1). 문구를 고치며 개발 용어(LLM·GPU·토큰·엔진 이름 등)가 다시 들어오면 실패한다."""
    problems = []
    for rel in HOME_WEB_FILES:
        scan = SCAN.scan_js(f"OpenMascotAI_Server/Ui/web/js/{rel}", (WEB_JS / rel).read_text(encoding="utf-8"))
        keys = sorted({key.ko for key in scan.keys})
        assert keys, f"{rel}: 고정 문구를 하나도 못 찾음 — 경로·추출 규칙 확인"
        problems += [p for k in keys for p in _check(f"web/{rel}", k)]
    assert not problems, "\n".join(problems)
```

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` — 괄호 균형 검사의 손으로 적던 모듈 목록을 폴더 훑기로 바꾼다(Edit 도구 — 아래 '바꾸기 전'은 Task 1~5가 더한 줄까지 포함한 지금 모습이다). 목록에 없던 `ws.js`는 `` `ws://${location.host}/ws` ``의 `//`를 줄 주석으로 걷어 내 괄호가 어긋나 보였다 — 줄 주석 걷기는 `:` 바로 뒤의 `//`(주소)를 건너뛴다(계획 검증 때 61개 모듈 모두 통과):

바꾸기 전:
```python
def test_js_modules_have_balanced_brackets():
    """Node가 없는 환경의 최소 문법 가드 — 문자열·템플릿·주석을 걷어낸 뒤 괄호 균형만 본다."""
    for rel in ("api.js", "dirty.js", "docs.js", "main.js", "reload.js", "service_state.js", "notice.js", "num_field.js",
                "filepicker.js", "gpu_util.js", "redact.js", "download.js", "modal.js", "levels.js", "view.js",
                "clipboard.js", "client_list.js", "gpu_meter.js", "usage_summary.js", "goto.js", "details.js",
                "tabs/asr.js", "tabs/character.js", "tabs/character/profiles.js", "tabs/library.js", "tabs/llm.js",
                "tabs/llm/api_view.js", "tabs/llm/gpu.js", "tabs/llm/model_select.js", "tabs/llm/model_paths.js",
                "tabs/memory.js", "tabs/monitoring.js", "tabs/devices/remote.js", "tabs/monitoring/panel_prefs.js",
                "tabs/monitoring/diag_bundle.js", "tabs/sql.js", "tabs/sql/browser.js", "tabs/sql/chat_export.js",
                "tabs/sql/auto_backup.js", "tabs/ttsfilter.js", "tabs/ttsfilter/aux_gpu.js", "tabs/ttsfilter/ref_audio.js",
                "tabs/ttsfilter/util.js", "tabs/ttsfilter/preview.js", "tabs/update.js",
                "tabs/logs.js", "tabs/logs/diag_log.js", "tabs/logs/usage.js", "tabs/devices.js",
                "tabs/llm/provider_mode.js", "tabs/llm/web_search.js",
                "tabs/monitoring/problem_card.js", "tabs/monitoring/diag_copy.js", "tabs/monitoring/status_card.js",
                "tabs/logs/server_state.js", "client_screens.js", "tabs/monitoring/resources.js",
                "essentials.js", "tabs/monitoring/setup_card.js"):
        src = _read(rel)
        stripped = re.sub(r"//[^\n]*", "", src)                      # 줄 주석
```
바꾼 뒤:
```python
def test_js_modules_have_balanced_brackets():
    """Node가 없는 환경의 최소 문법 가드 — 문자열·템플릿·주석을 걷어낸 뒤 괄호 균형만 본다. 모듈 목록은 js/ 폴더를 훑는다(홈 단계 —
    손으로 적던 목록은 새 모듈을 빠뜨리기 쉬웠다. i18n.js·ws.js가 빠져 있었다, 2단계 최종 검토)."""
    modules = sorted(os.path.relpath(os.path.join(root, n), WEB).replace(os.sep, "/")
                     for root, _dirs, names in os.walk(WEB) for n in names if n.endswith(".js"))
    assert len(modules) > 50, f"JS 모듈을 {len(modules)}개만 찾음 — 경로 확인"
    for rel in modules:
        src = _read(rel)
        stripped = re.sub(r"(?<!:)//[^\n]*", "", src)                # 줄 주석(주소의 "ws://"·"https://"는 주석이 아니다 — ws.js)
```

- [ ] **Step 2: 테스트 돌려 보기**

게이트는 지금 코드에서도 통과해야 한다(Task 2~6이 문구를 이미 쉬운 말로 바꿨다) — 실패하면 그 문구를 고친다(빼기 목록에 넣지 않는다).

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `5 passed`

Run: `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider -k "balanced_brackets"`
Expected: PASS — `1 passed, 117 deselected`(이제 `i18n.js`·`ws.js`를 포함한 모든 모듈)

- [ ] **Step 3: 스타일 시트 머리 주석**

`OpenMascotAI_Server/Ui/web/css/style.css`(Edit 도구):

바꾸기 전:
```css
   LLM 예상 VRAM → 사이드바 결과 알림·숫자 칸 사유·LLM 고급 설정·라이브러리 배지·모니터링 시작하기/진단 카드 →
```
바꾼 뒤:
```css
   LLM 예상 VRAM → 사이드바 결과 알림·숫자 칸 사유·LLM 고급 설정·라이브러리 배지·홈('처음 설정'·상태 카드·'문제' 카드·'▸ 자세히') →
```

- [ ] **Step 4: 테스트 전체(웹 계약·번역·관련 서버 테스트)**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — `118 passed`

Run: `$PY -m pytest tests/manager/test_registry.py tests/manager/test_routes_usage.py tests/runtime/test_failure_diagnosis.py -q -p no:cacheprovider`
Expected: PASS

Run(저장소 루트): `$PY -m pytest scripts/i18n scripts/ui scripts/docs -q -p no:cacheprovider`
Expected: PASS(번역 게이트 44개 포함, playwright가 없는 환경이라 1개 건너뜀)

서버 테스트 전체는 CPU를 오래 쓰므로(이 PC의 멈춤 이력) 이 단계의 커밋 뒤 한 번만, 다른 무거운 작업이 없을 때 돌린다:
`$PY -m pytest -q -p no:cacheprovider -x`(`OpenMascotAI_Server` 폴더) — 실패가 있으면 이 계획이 고친 파일과 관련된 것인지 먼저 본다.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/tests/manager/test_basic_view_copy.py OpenMascotAI_Server/tests/manager/test_web_ui_static.py OpenMascotAI_Server/Ui/web/css/style.css
git commit -m "test(web): 홈 기본 화면 모듈 문구 금지어 게이트(한국어·영어), 괄호 균형 검사는 js/ 폴더를 훑는다

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

- [ ] **Step 6: 관리 서버를 새 코드로 띄워 홈 확인**

실제 관리 패널(`openmascotai.py`)과 겹치지 않게 3980 포트를 쓴다. 먼저 비어 있는지 본다(PowerShell): `Get-NetTCPConnection -LocalPort 3980 -State Listen -ErrorAction SilentlyContinue` — 결과가 없어야 한다. `scripts/docs/run_manager.py`는 기동 점검(하루 한 번 데이터 자동 백업·업데이트 확인)을 돌므로 쓰지 않고, 기동 점검을 끈 확인용 실행기를 저장소 밖(스크래치 폴더)에 Write 도구로 만든다 — 파일 이름에 `probe_run_manager`를 넣어 나중에 그 프로세스만 찾아 끈다.

`<스크래치 폴더>/probe_run_manager.py`:

```python
# 홈 단계 확인용 관리 서버 — scripts/docs/run_manager.py와 같지만(HTTP만, 창 없음) 기동 점검(데이터 자동 백업·서버 자동 시작·
# 업데이트 확인)을 끈다(run_startup_checks=False) — 화면만 보는 확인이라 data/에 아무것도 쓰지 않고 서버도 켜지 않는다.
# 사용: python probe_run_manager.py --port 3980
import argparse
import sys

sys.path.insert(0, "C:/Users/RPIO_DEV_EX/Documents/GitHub/OpenMascotAI/scripts/docs")
import run_manager as rm  # 가져오는 순간 작업 폴더·sys.path·FFmpeg 경로가 run_manager.py와 똑같이 맞춰진다


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--port", type=int, default=3980)
    args = parser.parse_args()
    rm.uvicorn.run(rm.create_app(run_startup_checks=False), host="127.0.0.1", port=args.port, log_level="warning")


if __name__ == "__main__":
    main()
```

Run(백그라운드): `$PY <스크래치 폴더>/probe_run_manager.py --port 3980`

브라우저로 확인한다(개발자 도구 콘솔을 열어 둔다). [설정 적용]·[시작]·[중지]는 누르지 않는다.
- `http://127.0.0.1:3980/?view=simple&lang=ko` — 홈 위에서부터: (설정이 덜 됐으면) '처음 설정' 여섯 단계 · 상태 카드(큰 문장 "서버가 꺼져 있습니다"와 회색 점, [시작], 부품 줄 "대화 모델 · 목소리 · 음성 인식 · 캐릭터 앱"과 꺼짐/사용 안 함, 정보 줄 "대화 모델: … · 캐릭터 말투(LoRA): … · 처리: 이 컴퓨터", 그래픽카드 메모리 줄·막대) · '켜는 방법'('바로 저장' 표시·자동 시작 두 칸·캐릭터 앱 안내) · (처음 설정이 접혀 있으면) 맨 아래 "처음 설정 다시 보기". 표시등 6개·"모델: … 컨텍스트"·진단 두 버튼·'최근 진단'은 없다. 콘솔에 빨간 오류가 없다.
- "처음 설정 다시 보기"를 누르면 카드가 열리고, [닫기]를 누르면 닫히며 링크가 다시 보인다. 단계의 [… 가기]를 누르면 그 탭으로 간다. 새로 읽어도(F5) 닫은 상태가 유지되고, 브라우저 창을 새로 열면(세션이 바뀌면) 설정이 덜 된 경우 다시 뜬다.
- `http://127.0.0.1:3980/?view=simple&lang=en` — 같은 화면이 영어로(Home · "The server is off" · Chat model / Voice / Speech recognition / Character app · How it starts · Show first-time setup again).
- `http://127.0.0.1:3980/?view=advanced` — '기록·진단' 맨 위 '서버 상태' 카드에 표시등 6개(수신·클라이언트 연결·LLM·TTS·음성인식·오디오)·실행 정보 줄, 그 아래 진단 두 버튼·로그 두 창·GPU 사용량. 결과 알림이 떠 있을 때 글을 누르면 '기록·진단'으로 간다. `?view=simple`에서는 같은 글이 밑줄 없이 보통 글이고 눌러도 탭이 바뀌지 않는다.
- '문제' 카드(진단이 있을 때만)는 실제로 서버를 실패시켜야 보인다 — 이 확인에서는 하지 않는다(실측 점검표 항목: "일부러 포트를 막아 '문제' 카드 띄우기", 스펙 §9-4). 계획을 검증할 때 API 응답을 가로채 가짜 진단 넷(탭·고급 칸·설명서·기록·진단 바로 가기)으로 확인했다.

- [ ] **Step 7: 홈 금지어 0건 확인(수집기)**

Run(저장소 루트 — uv 경로는 작업 환경 참고. 이 PC의 크로미움(1243)과 맞는 playwright를 고정한다):
`uv run --quiet --offline --with "playwright==1.63.0" python scripts/ui/collect_panel.py --base-url http://127.0.0.1:3980 --out .superpowers/ui-audit/after-home.json`

Expected: 종료 코드 1(다른 탭 안 문구는 탭별 기본 화면 단계에서 바뀐다). 2(`수집 실패 (…)`)면 3980 서버가 떠 있고 첫 화면이 다 그려지는지 확인해 한 번 더, 그래도 2면 멈추고 그 줄을 보고한다. 홈·사이드바에 위반이 없어야 한다:
`$PY -c "import json,collections,sys; sys.path.insert(0,'scripts/ui'); import check_simple_view as c; items=json.load(open('.superpowers/ui-audit/after-home.json',encoding='utf-8')); vs=c.check_items(items,c.load_terms()); w=collections.Counter(v.where for v in vs); print(w.most_common()); print('home', w['tab/monitoring'], 'sidebar', w['sidebar'])"`
Expected: 마지막 줄 `home 0 sidebar 0`. 앞줄의 `where`별 수를 2단계 끝 기준치(`.superpowers/ui-audit/baseline-phase2.json` — 686개 중 219건, 홈 7건)와 나란히 보고에 적는다.

- [ ] **Step 8: 관리 서버 끄기**

Step 6에서 띄운 확인용 실행기만 끈다(PowerShell):
`Get-CimInstance Win32_Process -Filter "Name='python.exe'" | Where-Object { $_.CommandLine -like '*probe_run_manager.py*' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -Confirm:$false }`
그 뒤 `Get-NetTCPConnection -LocalPort 3980 -State Listen -ErrorAction SilentlyContinue` 결과가 없어야 한다.


---

## 이 계획에서 정한 것(스펙이 정하지 않은 부분)

- **표시등 6개는 홈에서 빼고 '기록·진단' 탭 맨 위 '서버 상태' 카드로 옮겼다**(`tabs/logs/server_state.js` — 실행 백엔드 라벨·"모델 · 컨텍스트 N 토큰" 줄·연결 수 자리와 함께). 홈에 고급 표시로 남기는 안 대신 — 스펙 §4-9가 기록·진단에 6개 전부를 두라 하고, 같은 id를 두 곳에 그리지 않아도 되며, 홈은 쉬운 부품 줄만 남는다.
- **큰 문장은 다섯 가지**: 준비됨(초록) · 켜는 중(노랑 — 서버 준비/대화 모델 "(보통 수십 초)"/목소리/음성 인식, 다시 시작하는 중) · 꺼짐(회색) · 켜지 못함(빨강 — 진단이 있으면 "아래 안내를 확인하세요", 없으면 "[다시 시도]를 눌러 보세요") · 켜졌지만 문제(빨강 — 부품 줄의 '문제 있음'을 가리키고, 부품 줄에 없는 '수신'·'오디오'가 문제면 "[다시 시작]을 눌러 보세요"). `error_hint`도 켜지 못함으로 본다.
- **버튼**: 주 버튼은 [시작]·[다시 시도]일 때만 파란색(accent), [중지]는 보통 버튼(눈에 띄는 큰 [중지]가 실수로 눌리지 않게). [다시 시작]은 켜져 있고 서버가 응답할 때만(예전 버튼 사양 표의 `restartEnabled`와 같은 조건) 보이고, 아닐 때는 숨긴다(꺼 두지 않는다). 버튼 이름 '재시작' → '다시 시작'(용어 사전).
- **부품 줄 상태어**: 다섯 가지(꺼짐·켜는 중·준비됨·문제 있음·사용 안 함 — `service_state.plainState`)에 캐릭터 앱만 "N대 연결됨"·"연결 없음"을 더했다(스펙의 '연결 대수'). 목소리·음성 인식을 저장된 설정에서 껐으면 서버가 꺼져 있어도 '사용 안 함' — 그래서 홈이 처음으로 저장된 설정을 **읽기만** 한다(`applyConfig`, `collectConfig` 없음, [설정 적용]이 성공하면 `GET /api/config`로 다시 읽는다 — 미적용 폼 값이 아니라 서버가 실제로 쓰는 값).
- **정보 줄**: 대화 모델 이름은 준비 점검의 `model.name`(모델 폴더 이름, 외부 서비스면 모델 ID — 아직 점검 전이면 칸을 빼고 그린다), 캐릭터 말투(LoRA)는 `LORA_PATH`의 파일 이름에서 `.lora.gguf`를 뺀 것(빈 값 = "없음 (원래 말투)", 받은 LoRA의 캐릭터 이름으로 보이는 것은 대화 모델 탭 단계), 외부 서비스 이름은 `GET /api/llm/presets`를 외부 서비스 모드일 때 한 번. 폴더·파일·기기·그래픽카드 이름은 `data-user-text`.
- **그래픽카드 메모리**는 외부 서비스 모드에서도 보인다(목소리·감정 분석·음성 인식이 그래픽카드를 쓴다). 카드마다 "사용 5.2 / 24.0GB"와 막대, 부하는 기록·진단에만. 외부 서비스 요금은 오늘·이번 달 두 번 조회(홈이 보이고 API 모드일 때만 30초마다) — "약 $0.42" · "$0.01 미만" · "$0", 단가가 있고 호출이 0번이면 $0, 입력·출력 단가가 없으면 호출 횟수.
- **'문제' 카드**: 제목 "문제가 생겼습니다", 원인 굵게·해결 한 줄, 바로 가기(탭 → "…로 가기", 설명서 → "설명서 보기 ↗" 새 창 링크), 진단 두 버튼(id 그대로 — 그래서 기본 보기의 진단 두 버튼은 진단이 있을 때만 보이고, 고급의 '기록·진단'에는 늘 있다 — 스펙 §2 표), [닫기]는 보고 번호(`seq`)만 메모리에. 고급 전용 탭(`logs`)이나 고급 칸(`action.key` — `levels.js`)으로 가는 버튼은 이름이 "'고급 설정 보기'를 켜고 …로 가기"이고 누르면 `main.js`가 스위치를 켠다(꺼져 있을 때만 — 바로 저장된다, 주소창 `?view=` 지정 창이면 저장하지 않는다). 그 칸까지 옮겨 보이는 것은 4단계(탭에 고급 칸 표시가 생길 때). 포트 충돌 줄(남의 프로그램 이름·PID)은 홈에 그리지 않는다 — 3a의 포트 진단이 같은 일을 쉬운 말로 하고, 원문은 진단 정보 글에 남는다.
- **진단 정보 복사 글**은 `tabs/monitoring/diag_copy.js`로 옮기며 지금 진단(규칙 이름·원인·해결·자세히)·`model.tech`·`db_error_tech`를 더했고, 빠진 필수 파일은 표시 이름 대신 키(문의용 — 번역과 무관하게 정확). '기록·진단' 탭 버튼이 쓰는 window 이벤트 다리(`oma:diag-copy`·`oma:diag-bundle`)는 그대로 둔다(없애려면 진단 모듈을 탭 밖으로 빼야 한다 — 뒤로 미룸).
- **'처음 설정'**: ①~③ 중 빠진 것이 있을 때 뜨고, 그렇게 뜬 뒤에는 ④(선택)를 뺀 다섯 단계를 다 마칠 때까지 남는다. ⑤ ✓ = 이번 세션에 서버가 준비까지 갔거나 처음부터 켜져 있었다, ⑥ ✓ = 이번 세션에 캐릭터 앱이 한 번이라도 연결됐다(서버를 다시 켜는 동안 ✓가 깜박이지 않게 세션 동안 유지). '할 차례' = 순서대로 처음 덜 된 단계(선택 단계 제외), 나머지는 '대기', ④는 '선택'. [닫기]는 `sessionStorage`(새로 읽기·언어 전환 뒤에도 닫힌 채, 새 창이면 다시 뜬다)이고 예전 `localStorage` 영구 숨김 키는 지운다. "처음 설정 다시 보기"로 연 카드는 다 마쳐도 [닫기] 전까지 남는다. ② [방법 보기 ↗]는 설명서 대화 모델 쪽(`server/llm` — 모델 폴더에 직접 넣는 법·외부 서비스 안내)이고, 이 컴퓨터 모드에서 아직 못 골랐고 다운로드 탭에 받을 수 있는 대화 모델이 하나도 없을 때만 보인다(다운로드 키 접두사 `Gemma4_` — 등록부 테스트가 고정). ⑤ [시작]은 ①·②가 끝났고 꺼져 있을 때만 누를 수 있고, 상태 카드 [시작]과 같은 준비 점검 확인 창을 거친다.
- **필수 파일 쉬운 이름**은 스펙 §4-3 이름 그대로 새 공용 표(`js/essentials.js`)에 — 다운로드 탭 단계가 같은 표를 쓴다. 키가 서버 등록부와 같은지 테스트가 대조한다.
- **'켜는 방법'**: '바로 저장'은 새 표시(`.save-badge` — 파란 테두리)로 했다 — 지금 있는 초록 '바로 적용'(관리 전용 설정, 5단계에서 '재시작 없음'으로 바뀐다)과 섞이지 않게. 캐릭터 앱 안내는 그 앱의 화면 이름("기타" 탭의 "시작 시 자동 실행" — 영어는 캐릭터 앱 표와 같은 Other·Run on startup)을 `js/client_screens.js` 한곳에서 가져온다(스펙 §11).
- **결과 알림 클릭(기본 보기)**: 아무 데도 가지 않고 누를 수 있는 모양(밑줄·손가락)도 뺀다. '문제' 카드로 스크롤하는 안은 택하지 않았다 — 알림(패널 동작의 결과)과 진단(서버 실패)은 다른 출처라 엉뚱한 카드로 데려갈 수 있고, '문제' 카드는 이미 홈 상태 카드 바로 아래에 있다.
- **기본 보기에서 안 보이던 결과 안내**(작업 범위 5번): 문구는 그대로 두고 종류만 알림이 뜨는 것(성공·경고)으로 — 카드 안 상태 줄로 옮기는 것은 탭별 기본 화면 단계.
- 기기 종류 '글래스' → '안경'(공통 설계 용어 — 기기 연결 탭도 같은 도우미를 쓴다).
- 홈 DOM id 접두사는 `mon-` 그대로(탭 id `monitoring`) — 옛 id를 바꾸지 않고 새 요소도 같은 접두사.
- 웹 홈 모듈 문구 게이트를 서버 문구 게이트 파일(`test_basic_view_copy.py`)에 더했다 — 진단 정보 글·진단 묶음 미리보기·그래픽카드 줄 공용(부하 — 고급)은 뺐다. 웹 계약 테스트의 괄호 균형 검사는 손 목록 대신 폴더를 훑고, 줄 주석 걷기가 `ws://`의 `//`를 주석으로 오해하지 않게 했다(`ws.js`가 목록에 없던 까닭).
- DB 오류 카드 제목은 "데이터 파일에 문제가 있습니다"(서버의 세 가지 사유 — 파일 손상·설정 다시 읽기 실패·설정 읽기 실패 — 를 모두 덮는 말).

## 이 단계가 하지 않는 것(다음 단계·후속)

- '문제' 카드의 고급 칸 바로 가기에서 **그 칸까지** 옮겨 보이기 — 탭에 `data-level` 표시와 설정 키 → 칸 표가 생기는 4단계(탭별 기본 화면). 숨긴 값 알림 — 5단계.
- 브라우저 기본 창 → 패널 안 창(6단계): [시작] 확인 창·[다시 시작] 확인 창 등. 진단 묶음 미리보기 창의 안내 문구("접속 토큰"·"<비밀값>"·파일 이름)도 그때 다시 본다(창 안 글은 수집기가 모으지 않는다).
- 탭 안 결과를 카드 안 상태 줄로(저사양·원래대로 등 — 4단계), 받은 캐릭터 말투(LoRA)를 캐릭터 이름으로 보이기(대화 모델 탭), '기록·진단' 로그 카드 이름 'System 로그'/'LLM 로그' → '서버 기록'/'대화 모델 기록'과 그 이름을 쓰는 진단 묶음 README(4단계), `api.js`의 "METHOD /path → status" 폴백·부팅 실패 카드 문구(뒤 웹 단계), 진단 이벤트 다리 없애기(선택).
- 2단계 마무리 검토의 작은 것(`#mon-usage-range` 접근성, `logsShown`·`devicesShown`·`homeShown` 공용 도우미로 합치기, 기기 연결 첫 조회 실패 줄) — 탭별 단계.
- 설명서(덩어리 3): `docs/manual/{ko,en}/server/monitoring.md`가 옛 홈(시작하기 카드·표시등 여섯 개·최근 진단·진단 두 버튼)을 설명한다 — 홈 단계 뒤 고친다. `SHOTLIST.md`의 홈 그림도 다시 찍는다. **이 단계 뒤 설명서를 고치기 전에는 배포하지 않는다.**
- 캐릭터 앱(덩어리 2) 쪽 후속 목록(관리 패널 화면 이름을 가리키는 캐릭터 앱 문구 등)은 그대로 남는다.
- '켠 지 몇 시간'(서버가 켠 시각을 기록하지 않음)·포트 번호를 화면에서 바꾸기 — 스펙 §10, 2단계.

## 계획 검증 기록(2026-10-14)

- `389ad864`를 `git archive`로 꺼낸 복사본에 Task 1~8을 차례로 적용: 편집 148곳 모두 그 시점에 줄 단위로 정확히 한 번. 빨간 단계는 적힌 수만큼 실패(파일 전체를 돌려도 실패하는 테스트가 같다), 초록 단계 통과 — 웹 계약 111 → 112 → 113 → 114 → 115 → 116 → 117 → 118, 번역 게이트 44(매 Task), `test_basic_view_copy.py` 5, `scripts/i18n scripts/ui scripts/docs` 159(1 건너뜀), 관련 서버 테스트(`test_registry`·`test_routes_usage`·`test_failure_diagnosis`) 145. Task마다 고친 JS 전부 Node ESM 문법 검사 통과. 웹 홈 문구 게이트는 금지어를 일부러 넣으면 실패하는 것까지 확인.
- 브라우저(Task마다, 스크래치 복사본의 관리 서버 하나 + 헤드리스 크로미움 하나, 사용자 데이터 없음 — 새 설치 상태): `?view=simple|advanced` × `ko|en`에서 페이지 오류·콘솔 오류 0, 보이는 탭(기본 10·고급 11) 모두 열림, 실패 카드 0. API 응답과 WS 상태 프레임을 브라우저에서 바꿔 홈 상태 8가지(새 설치·준비됨·켜는 중·켜지 못함 + 진단 넷(대화 모델 탭·고급 칸·설명서·기록·진단 바로 가기)·외부 서비스)를 한국어·영어로 그려 금지어 검사 — 홈 위반 Task 1·2 88건 → Task 3·4 20건(옛 시작하기 카드) → Task 5~8 0건(500개 중).
- 동작 확인(Task 8 상태): '처음 설정' — 새 설치에서 뜨고 ① 할 차례·②③⑤⑥ 대기·④ 선택, ⑤ [시작] 비활성, ② 방법 안내·설명서 링크, [닫기] → 다시 보기 링크, 새로 읽어도 닫힌 채, 다시 보기로 열림, [캐릭터로 가기] → 캐릭터 탭. 상태 카드 [시작] → 확인 창에 새 이름("필요한 파일 … (다운로드 탭)"). '문제' 카드 — [닫기] 뒤 같은 진단은 숨은 채·새 번호면 다시, "대화 모델로 가기" → 대화 모델 탭, 진단이 지워지면 사라짐, 고급 칸 진단 → "'고급 설정 보기'를 켜고 대화 모델로 가기" → 스위치 켜짐·대화 모델 탭. 결과 알림 — 기본 보기에서 누를 수 없는 모양·이동 없음, 고급에서 '기록·진단'으로. '기록·진단' 서버 상태 카드에 표시등 6개.
- 수집기(`scripts/ui/collect_panel.py`, 끝난 상태의 스크래치 복사본 — 새 설치 데이터): 검사 756개 · 위반 194건(2단계 끝 같은 방식 710개 · 227건). `tab/monitoring` 0건(108개 — 한국어 54·영어 54), `sidebar` 0건. 나머지는 탭 안 문구(정보 80·대화 모델 26·목소리·듣기 25·다운로드 22·기기 연결 19·데이터 14·기억 6·캐릭터 2) — 탭별 기본 화면 단계에서 다룬다.
- 다시 돌려 보는 도구(검토용, 저장소 밖): 스크래치 `p4plan/` — `parts/*.md`(op 표시가 든 계획 원본) → `build.py` → `plan_src.md`·`plan_final.md`, `verify_plan.py <plan_src.md> base <작업 폴더> [--from=N] [--upto=N] [--node] [--redfull] [--snap=snap]`, `base/`(= `389ad864`), 브라우저 확인 `smoke_driver.py <첫 Task> <끝 Task>`(+ `smoke_home.py`·`interact_home.py`·`probe_run_manager.py`·`gen_fixtures.py`).
