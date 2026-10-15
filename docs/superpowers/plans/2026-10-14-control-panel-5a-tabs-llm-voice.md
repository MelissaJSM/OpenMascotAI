# 관리 패널 사용자 중심 UI 5a단계 — 탭별 기본 화면: 숨긴 값 알림 · 대화 모델 탭 · 목소리·듣기 탭 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 탭별 기본 화면(스펙 §4)의 첫 묶음 — ① 공통: 설정 칸마다 설정 키 표시(`data-setting`)·단계 표시(`data-level`)를 단계 표(`levels.js` `LEVELS`) 하나에서 만들고(`settingAttrs`), 바로 가기가 그 칸까지 옮겨 초점을 주며(키가 없으면 탭 첫 제목에 초점), '고급 설정 보기'가 꺼져 있을 때 고급 칸에 기본값과 다른 저장값이 숨어 있으면 탭 맨 아래에 "고급 설정에서 바꾼 값이 N개 있습니다 (이름…) [보기]"를 보인다(§4 공통·§7). ② 대화 모델 탭(§4-1): 맨 위 "어디서 대화를 처리할까요?"(이 컴퓨터 (그래픽카드) / 외부 서비스 (API)), 이 컴퓨터 화면의 기본 '대화 모델' 카드(대화 모델·캐릭터 말투(LoRA) — 받은 말투는 캐릭터 이름, 그래픽카드 메모리 예상은 쉬운 말)와 고급 카드 셋(성능·메모리·그래픽카드 세부·샘플링), 외부 서비스 화면의 기본 '외부 서비스' 카드(서비스·키 받는 곳 ↗·API 키·[연결 확인]·모델 고르기·요금 안내)와 고급 카드 넷, '대화 기능'(웹 검색). ③ 목소리·듣기 탭(§4-2): '목소리' 카드(사용·처리 장치·읽을 언어·말 속도·미리 듣기·'▸ 캐릭터 목소리 바꾸기')와 '듣기' 카드(음성 인식 사용·캐릭터 앱에서 말 거는 법), 고급 카드 셋(목소리 그래픽카드·감정 분석·음성 인식 세부). 끝나면 두 탭 기본 보기(한국어·영어)의 금지어가 0건이다(홈 단계 끝 기준 대화 모델 26건·목소리·듣기 25건).

**Architecture:** 칸 표시의 단일 출처는 `js/levels.js` — 새 `settingAttrs(...keys)`가 `data-setting="KEY …"`와(고급 키면) `data-level="advanced"`를 만들고, 탭 템플릿은 칸 묶음 여는 태그에 그것을 넣는다(손으로 `data-setting`을 쓰지 않는다 — 계약 테스트). 카드처럼 설정 키가 아닌 묶음만 템플릿이 `data-level="advanced"`를 직접 단다. 이 표시를 세 곳이 쓴다: `js/goto.js`(`revealSetting` — 칸으로 옮겨 강조·초점, `focusTab` — 탭 첫 제목에 초점), 새 `js/hidden_values.js`(숨긴 값 알림 — `GET /api/config`의 `defaults`·`defaults_ignore`와 저장값을 서버 저장 판정과 같은 규칙으로 비교), 웹 계약 테스트(표시한 키가 표에 있는지·칸이 있는 고급 키가 모두 알림 이름을 갖는지 — 드리프트 테스트). 대화 모델 탭은 지금 모듈 구성을 그대로 두고 템플릿과 문구를 바꾼다 — 그래픽카드 메모리 예상 그리기만 새 `tabs/llm/estimate.js`로 빼고(`gpu.js`는 조회만), 받은 캐릭터 말투 이름은 새 `js/lora_names.js`(다운로드 등록부 `GET /api/state`의 `lora_items` — 서버 `registry.lora_items_payload`가 `character`·`file`을 싣는다)를 탭과 홈 정보 줄이 같이 쓴다. 목소리·듣기 탭은 `tabs/ttsfilter.js`(+ `ttsfilter/preview.js`·`ref_audio.js`·`util.js`)와 `tabs/asr.js`의 템플릿을 바꾼다 — 저장되는 값(`TTS_MODE` 0·1·2 등)은 그대로이고 화면만 '사용'·'처리 장치' 두 칸으로 나눠 보인다. 서버는 등록부 두 칸과 미리 듣기 거절 문구(`routes/tts.py` — 없어진 'TTS 사용·GPU 모드' 칸을 가리켰다)만 바꾼다. 스펙: `docs/superpowers/specs/2026-10-13-control-panel-ui-design.md` §4·§4-1·§4-2·§7·§11, 상위 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §4·§5.

**Tech Stack:** 바닐라 ES 모듈 JS·HTML·CSS(빌드 없음), pytest(웹 정적 계약 테스트 `tests/manager/test_web_ui_static.py`·기본 화면 문구 게이트 `tests/manager/test_basic_view_copy.py`), Python(서버 등록부·미리 듣기 라우트, `scripts/i18n` 번역 도구·게이트, `scripts/ui` 금지어 검사기·수집기), playwright(`uv run`, 마지막 확인만).

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. **홈 단계(`docs/superpowers/plans/2026-10-14-control-panel-4-home.md` Task 1~8)가 끝난 HEAD에서 시작한다.** 홈 단계 검토의 후속 커밋('▸ 자세히' 본문 글자 선택·요약 삼각형 표시, 영어 "Go to Updates" 같은 것)이 더 들어와 있어도 된다 — 이 계획의 편집은 그 줄들에 기대지 않는다. 시작 전에 `git status --short`에 `?? result.json`과 아직 커밋하지 않은 이 계획 문서 말고는 없어야 한다(다른 일의 미커밋 변경이 이 계획의 커밋에 섞이지 않게).
- 모든 '바꾸기 전' 글은 홈 단계 끝 상태(`3be41f84` + 홈 Task 2~8을 적용한 복사본)에 Task 1부터 차례로 적용하며, 그 단계 시점에 파일 안에서 줄 단위로 정확히 한 번 나오는 것을 스크립트로 확인했다(편집 154곳). Task마다 빨간 단계가 적힌 수만큼 실패하고, 초록 단계(웹 계약 테스트·번역 게이트·관련 서버 테스트)가 통과하고, 고친 JS가 Node ESM 문법 검사를 통과하고, 관리 서버를 띄워 브라우저로 두 탭이 오류 없이 그려지는 것까지 확인했다. 찾을 수 없으면 짐작해 고치지 말고 멈춰서 보고한다(홈 단계 뒤 그 파일이 바뀌었을 수 있다 — 홈 단계가 만든 `goto.js`·`main.js`·`tabs/monitoring.js`·`client_screens.js`가 특히 그렇다).
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY`). 셸의 `python`은 시스템 파이썬이라 pytest가 없다. pytest에는 늘 `-p no:cacheprovider`를 붙인다. 웹 계약 테스트·서버 테스트는 `OpenMascotAI_Server` 폴더에서, 번역 게이트(`$PY -m pytest scripts/i18n -q`, 44개)는 저장소 루트에서 돌린다.
- 파일은 Edit(바꾸기 전 → 바꾼 뒤를 정확히 맞춰)·Write 도구로, 또는 저장소 밖에 Write로 쓴 `$PY` 패치 스크립트로 고친다. **셸 heredoc으로 코드를 쓰지 않는다** — 이 환경의 셸은 역슬래시를 바꿔 쓴다(`\\` → `\`, 정규식이 깨진다 — 계획 검증 중에도 재현됐다). 이 환경의 Write/Edit는 `\uXXXX` 이스케이프를 풀어 저장한 사고가 있었다 — 새 코드에 `\u`를 쓰지 않고, 이미 `\u0001`·`\u0002`가 든 줄(`js/tabs/monitoring.js` `renderClients` 안 `const sig = …` 줄, `js/i18n.js`의 `keyOf`)은 old_string에 넣지 않는다(아래 편집은 모두 그 줄을 피한다). 채움 JSON도 한국어·기호를 글자 그대로 쓴다.
- '바꾸기 전'이 여러 줄이면 그 묶음 전체가 한 번에 맞아야 한다(Edit의 old_string). 같은 파일의 편집은 적힌 순서대로(위에서 아래로) 한다 — 뒤 편집의 '바꾸기 전'은 앞 편집이 끝난 글을 기준으로 정확히 한 번 나온다. 새 파일(`Create`)은 Write로 통째로 쓴다. 테스트 파일·`style.css`에 덧붙이는 블록은 그 파일 맨 끝에 붙인다(첫 줄의 빈 줄 두 개까지 그대로).
- 웹 JS는 Node 없이 정적 계약 테스트로 지킨다 — 괄호 균형(`test_js_modules_have_balanced_brackets`, 홈 단계부터 `js/` 폴더를 훑는다 — 새 모듈은 저절로 들어간다), 상대 import 경로(`test_js_relative_imports_resolve`), 이름 import(`test_js_named_imports_resolve_to_exports`). 커밋 전 자체 점검으로 새로 만들거나 고친 모듈의 문법을 playwright에 딸린 Node로 본다 — `"C:/Users/RPIO_DEV_EX/.conda/envs/ProjectHiyori_Server/Lib/site-packages/playwright/driver/node.exe" --input-type=module --check < 파일.js`(출력 없이 종료 코드 0이면 통과). `node --check 파일.js`는 형식 표시 없는 ES 모듈에서 깨진 파일도 0으로 끝나므로 쓰지 않는다.
- 서버 규칙(`OpenMascotAI_Server/CLAUDE.md` 4번): 웹 JS의 새 한국어 문구는 `t()`로 감싸고, 모듈 최상위 상수로 두는 문구는 `// loc-key`, 화면에 안 보이는 한국어 비교 값은 `// loc-ignore`. 문구를 더하거나 지우는 Task는 커밋 전에 번역 표를 도구로 맞춘다 — 저장소 루트에서 `$PY scripts/i18n/i18n_scan.py sync` → 저장소 밖(스크래치 폴더)에 Write로 채움 JSON → `$PY scripts/i18n/i18n_scan.py fill web <파일>` → `$PY scripts/i18n/i18n_scan.py missing web`이 `[]`. `sync`는 코드에서 사라진 옛 문구를 표에서 지운다(− 숫자). 채움 파일은 `[{"ko", "ctx", "en"}]` 목록 모양으로 쓴다(문맥 번역 `t("…", { ctx: "…" })`이 섞여 있다 — 문맥 없는 줄은 `"ctx": ""`). 채움 파일에 이미 표에 있는 문구가 있으면 영어를 그 값으로 바꾼다(Task 5의 '저사양' → "Low spec"이 그렇다).
- 용어(공통 설계 §5-1, `scripts/ui/terms.json`): 대화 모델·캐릭터 말투(LoRA)·목소리·음성 인식·감정 분석·그래픽카드(메모리)·캐릭터 앱·서버·관리 패널·다시 시작·외부 서비스·이 컴퓨터. 기본 화면에는 LLM·TTS·ASR·GPU·VRAM·MTP·SWA·KV·컨텍스트·토큰·양자화·샘플링 이름·엔진 이름(llama.cpp·CUDA·Vulkan·FFmpeg…)을 쓰지 않는다 — 고급 카드의 이름표는 기술 용어를 그대로 두고, 숨긴 값 알림이 쉬운 이름으로 가리킨다(이 계획의 결정). 관리 패널 말투는 합니다체. 영어는 `en.json`의 기존 이름(Chat model·Voice·Speech recognition·Emotion analysis·Graphics card·Character app·Show advanced·Apply settings)과 맞춘다.
- DOM id는 탭 접두사를 따른다 — 대화 모델 `llm-*`·외부 서비스 `api-*`·목소리 `tf-*`·듣기 `asr-*`. 다른 코드·테스트·CSS가 쓰는 옛 id(`llm-model-select`·`llm-lora-select`·`tf-mode`를 뺀 `tf-*`·`asr-enable`·`asr-model`·`asr-dl-*` 등)는 그대로 두고, 새 카드·칸만 새 id(`llm-model-card`·`llm-perf`·`llm-gpu-card`·`llm-sampling`·`api-service-card`·`api-detail-card`·`tf-voice-card`·`tf-device`·`tf-ref-fold`·`asr-listen-card`·`asr-detail-card`…).
- 브라우저 기본 창(`confirm`)과 저장 흐름([설정 적용]·[키 저장])은 이 단계에서 그대로 둔다 — 저장 모델(스펙 §5-2)·패널 안 창(§5-1·§5-3)은 다음 단계.
- CPU 사용을 낮게(이 PC의 멈춤 이력): Task마다 웹 계약 테스트·번역 게이트·적힌 서버 테스트 파일만, 관리 서버 하나·헤드리스 브라우저 하나씩. 서버 테스트 전체는 Task 10 커밋 뒤 한 번만(선택).
- Expected의 테스트 수는 계획을 검증한 값이다(홈 단계 끝 웹 계약 118개 → Task 1 뒤 119 → 121 → 122 → 123 → 124 → 125 → 126 → 127 → Task 9 뒤 128, 기본 화면 문구 게이트 5 → Task 10 뒤 6, 번역 게이트 44). 홈 단계 후속 커밋이 같은 파일에 테스트를 더했으면 `passed`·`deselected` 수만 다를 수 있다 — `failed` 수와 실패하는 테스트가 같으면 된다.
- **실행 전 덧붙임(2026-10-15):** 실제 홈 단계 끝 HEAD는 `e09a6fc5`(홈 Task 1~8 + 검토 후속 커밋들 + 마무리 커밋)다. 그 HEAD에서 이 계획의 154개 앵커를 다시 확인했고, 홈 후속이 바꾼 `goto.js` 머리 주석(부르는 곳 목록) 한 곳만 맞지 않아 Task 3의 그 '바꾸기 전'·'바꾼 뒤'를 실제 글로 고쳤다 (바꾼 뒤에도 `status_card.js`·`resources.js`가 남는다 — 홈 테스트가 요구). 홈 후속 테스트가 3개 늘어 웹 계약 테스트 수는 위 값보다 **3개 많고**(홈 끝 121 → … → Task 9 뒤 131), 빨강 단계의 `deselected` 수도 3개 많다 — 실패 수·실패하는 테스트 이름은 그대로다.
- 추적하지 않는 `result.json`(저장소 루트)은 건드리지 않는다. `git add`는 각 Task에 적은 파일만. 푸시하지 않는다.
- 커밋 메시지 끝 줄 `Co-Authored-By:`의 모델 이름(아래 예시는 `Claude Opus 5.5`)은 구현하는 모델의 이름으로 바꿔 쓴다.
- uv 경로: `C:/Users/RPIO_DEV_EX/AppData/Local/Microsoft/WinGet/Packages/astral-sh.uv_Microsoft.Winget.Source_8wekyb3d8bbwe/uv`(PATH에 없으면). 지금 uv가 고르는 최신 playwright(1.64)는 이 PC에 깔린 크로미움(빌드 1243)과 맞지 않아 실행이 실패한다 — `--offline --with "playwright==1.63.0"`으로 고정한다(Task 10).
- 실제 관리 패널(`openmascotai.py`)은 3990~4009 포트를 쓰고, 홈 단계 확인용 관리 서버는 3980을 썼다 — 이 계획의 확인용 관리 서버는 **3985**에 띄우고(Task 10), 끌 때는 띄울 때 받은 PID로 그 프로세스만 끈다 — 같은 이름의 실행기를 다른 작업도 띄우므로 스크립트 이름으로 골라 끄지 않는다(수집기가 실제 패널에 붙으면 `POST /api/ui/dirty`로 미적용 표시를 지운다).

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `OpenMascotAI_Server/Ui/web/js/levels.js` | `settingAttrs(...keys)` — 칸 표시(`data-setting`·고급이면 `data-level`)를 단계 표에서 |
| `OpenMascotAI_Server/Ui/web/js/hidden_values.js` (새) | 숨긴 값 알림 — 탭 구역마다 바뀐 고급 값 세기·한 줄·[보기], 쉬운 이름 표 `NOTICE_NAMES`, 서버와 같은 비교 `sameSetting` |
| `OpenMascotAI_Server/Ui/web/js/lora_names.js` (새) | 받은 캐릭터 말투(LoRA) 파일 → 캐릭터 이름(다운로드 등록부), 직접 넣은 파일은 확장자를 뺀 이름 |
| `OpenMascotAI_Server/Ui/web/js/goto.js` | `revealSetting`(칸까지 옮겨 강조·초점)·`focusTab`(탭 첫 제목에 초점) |
| `OpenMascotAI_Server/Ui/web/js/main.js` | 숨긴 값 알림 설치·저장 뒤 다시 읽기, 말투 이름 표 넘기기, 전환 확인·안내 문구 |
| `OpenMascotAI_Server/Ui/web/js/client_screens.js` | 캐릭터 앱 화면 이름 셋 더하기(트레이 '마이크'·설정 '음성' 탭·'내 목소리만 듣기') |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm.js` | 대화 모델 탭 이 컴퓨터 화면 — 기본 '대화 모델' 카드, 고급 '성능·메모리'·'그래픽카드 세부'·'생성 파라미터' 카드 |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/estimate.js` (새) | 그래픽카드 메모리 예상 그리기(카드별 쉬운 줄·부품 합계·서버 비고·'▸ 자세히') |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/gpu.js` | 예상 조회만(그리기는 `estimate.js`), 내장 그래픽 안내 자리 |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/model_select.js` | '대화 모델' 카드 안쪽(이름·안내 줄·말투 이름), 고급 카드에 둘 조각(`mtpHtml`·`mergeHtml`) |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js` | 맨 위 카드 — 이 컴퓨터 (그래픽카드) / 외부 서비스 (API)·한 줄 설명·저사양 안내 |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/web_search.js` | '대화 기능' 카드 — 웹 검색 설명 |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js` | 외부 서비스 화면 — 기본 '외부 서비스' 카드, 고급 카드 넷 |
| `OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js` | 홈 정보 줄의 말투 이름을 `lora_names.js`로 |
| `OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter.js` | '목소리' 카드·고급 '목소리 그래픽카드'·'감정 분석' 카드, TTS 모드 ↔ 두 칸 |
| `OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/preview.js` | 미리 듣기 줄([미리 듣기] 버튼)·말 속도("1.00배")·파일 안내 |
| `OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/ref_audio.js` | 감정별 목소리 줄 이름표·언어 이름·첫 줄 미리 듣기·경고 시 접기 펼치기 |
| `OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/util.js` | 읽을 언어 이름(`langName`·`langOptionsHtml`) |
| `OpenMascotAI_Server/Ui/web/js/tabs/asr.js` | '듣기' 카드·고급 '음성 인식 세부' 카드 |
| `OpenMascotAI_Server/Ui/web/css/style.css` | 메모리 예상·칸 강조·목소리 접기·숨긴 값 알림 모양, 예전 '고급 설정' 접기 규칙 지우기 |
| `OpenMascotAI_Server/Ui/web/i18n/en.json` | 새 문구 영어(도구가 고친다) |
| `OpenMascotAI_Server/Core/manager/registry.py` | `lora_items_payload`에 `character`·`file` |
| `OpenMascotAI_Server/Core/manager/routes/tts.py` | 미리 듣기 거절 문구를 화면 이름으로 |
| `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` | 새 계약 테스트 10개(+ 공용 도우미 `_setting_marks`·`_levels_table`·`_t_literals`·`_tab_of_module`) + 바뀐 화면에 맞춘 기존 테스트 |
| `OpenMascotAI_Server/tests/runtime/test_model_registrys.py` | 등록부 두 칸 |
| `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` | 두 탭 기본 화면 문구 금지어 게이트(Task 10) |

대화 모델 탭의 위에서부터 순서(끝난 뒤): 맨 위 "어디서 대화를 처리할까요?" 카드 · (이 컴퓨터) '대화 모델' 카드(대화 모델·캐릭터 말투(LoRA)·그래픽카드 메모리 예상) · 고급 '성능·메모리'·'그래픽카드 세부'·'샘플링' / (외부 서비스) '외부 서비스' 카드 · 고급 '외부 서비스 세부'·'단가'·'관찰 비용 가드'·'생성 파라미터' · '대화 기능' · (숨긴 값 알림). 목소리·듣기 탭: '목소리' · 고급 '목소리 그래픽카드'·'감정 분석' · '듣기' · 고급 '음성 인식 세부' · (숨긴 값 알림).

---

### Task 1: 칸 표시 `settingAttrs`와 대화 모델 탭 이 컴퓨터 화면 — 기본 '대화 모델' 카드 하나, 고급 카드 셋

지금 이 컴퓨터 화면은 '모델 지정'·'파라미터'·'GPU' 카드가 늘 보이고 나머지가 `<details>` '고급 설정' 접기 안에 있다. 스펙 §4-1대로 기본 화면에는 '대화 모델' 카드(대화 모델·캐릭터 말투(LoRA)·[목록 새로고침]·[모델 폴더 열기])만 두고, 나머지 칸은 '고급 설정 보기'를 켜야 보이는 카드 셋 — '성능·메모리'(컨텍스트·CPU 스레드·캐시 양자화·GPU 레이어·빠른 생성(MTP)·SWA)·'그래픽카드 세부'(실행 백엔드·카드별 사용/비율·분할 방식·합친 모델 줄)·'샘플링'([기본값으로]) — 으로 옮긴다. 접기 상자와 그 스타일은 없앤다. 합친 모델 줄은 분할 방식이 텐서 병렬일 때만 쓰는 것이라 '그래픽카드 세부' 카드의 분할 방식 아래로 옮기고 텐서 병렬일 때만 보인다.

칸마다 설정 키 표시를 단다 — 숨긴 값 알림(Task 9)·칸까지 옮기기(Task 3)가 그 표시로 칸을 찾는다. 표시는 `levels.js`의 새 `settingAttrs(...keys)`가 단계 표에서 만든다(`data-setting="KEY …"`, 고급 키면 `data-level="advanced"`까지) — 손으로 쓴 표시와 표가 어긋나지 않게 웹 계약 테스트가 손으로 쓴 `data-setting`을 막는다. 드롭다운 항목 글(폴더·파일 이름)은 사용자 데이터라 `data-user-text`(기본 화면 글 검사에서 빠진다). 기본 화면 드롭다운 글(모델 없음·말투 없음·고를 수 없는 폴더)과 안내 문구를 쉬운 말로 바꾼다.

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/levels.js` (머리 주석, `settingAttrs`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/model_select.js` (머리 주석·import, 문구 상수, `html`·`mtpHtml`·새 `mergeHtml`, 고를 수 없는 폴더 이름)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm.js` (머리 주석·import, `init` 템플릿 — 카드 넷, 숫자 칸 표시, 경고 시 접기 펼치기 없애기, 합친 모델 줄 보이기·엔진 받기 안내)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (`details.advanced`·`.adv-group` 규칙 지우기)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py`(Edit 도구). `test_gpu_selection_slots_follow_actual_gpu_count` — 슬롯 컨테이너에 설정 키 표시가 붙는다. `test_llm_tab_folds_advanced_settings_and_keeps_ids`는 접기 상자를 전제로 하므로 새 화면 계약 `test_llm_tab_basic_model_card_and_advanced_cards`로 바꾼다. 그리고 파일 끝에 이 계획의 공용 도우미(설정 표시 모으기 `_setting_marks`·단계 표 읽기 `_levels_table`)와 표시 규칙 테스트 `test_setting_markers_come_from_levels`를 덧붙인다(뒤 Task들이 같은 도우미를 쓴다).

test_web_ui_static.py — `test_gpu_selection_slots_follow_actual_gpu_count`:

바꾸기 전:
```python
    # 호출부는 컨테이너만 두고 render를 부른다(구조 변경 없음)
    assert '<div id="llm-gpu-slots"></div>' in _read("tabs/llm.js")
```
바꾼 뒤:
```python
    # 호출부는 컨테이너만 두고 render를 부른다(구조 변경 없음 — 컨테이너에 설정 키 표시만 더했다, 탭별 기본 화면 단계)
    assert '<div id="llm-gpu-slots" ${settingAttrs("GPU_INDEX", "GPU_SPLIT")}></div>' in _read("tabs/llm.js")
```

test_web_ui_static.py — `test_llm_tab_folds_advanced_settings_and_keeps_ids`:

바꾸기 전:
```python
def test_llm_tab_folds_advanced_settings_and_keeps_ids():
    """U9: 카드마다 쉬운 설명 한 줄, MTP·SWA·캐시 양자화·GPU 레이어·분할·샘플링은 <details> 고급 설정, 샘플링에 [기본값으로].
    id와 #tab-llm 이벤트 위임은 그대로."""
    llm = _read("tabs/llm.js")
    start = llm.index('<details class="card advanced"')
    adv = llm[start:llm.index("</details>", start)]
    for needle in ('t("고급 설정")', "modelSelect.mtpHtml(radioHtml)", 'radioHtml("llm-swa"', 'id="llm-cache-quant"',
                   "numFieldHtml(PARAM_NUMS[1])", 'id="llm-split-mode"', "SAMPLING_NUMS.map(numFieldHtml)",
                   'id="llm-sampling-defaults"'):
        assert needle in adv, f"고급 설정 안에 {needle} 누락"
    outside = llm[:start]
    for needle in ('id="llm-backend"', "numFieldHtml(PARAM_NUMS[0])", 'id="llm-threads"', 'id="llm-gpu-slots"'):
        assert needle in outside, f"{needle}는 고급 설정 밖(늘 보이는 곳)에 둔다"
    assert outside.count('class="card-note"') >= 3, "카드 아래 쉬운 설명 한 줄"
    assert "function resetSamplingDefaults()" in llm and "dirty.recheck()" in _fn_body(llm, "function resetSamplingDefaults()")
    assert 'id="llm-mtp-group"' in _read("tabs/llm/model_select.js")
    assert 'tab.addEventListener("input", onFormChange)' in llm and 'tab.addEventListener("change", onFormChange)' in llm
    assert "details.advanced" in _read_css("style.css")
```
바꾼 뒤:
```python
def test_llm_tab_basic_model_card_and_advanced_cards():
    """대화 모델 탭 이 컴퓨터 화면(스펙 2026-10-13 control-panel-ui §4-1) — 기본 화면은 '대화 모델' 카드 하나(대화 모델·캐릭터 말투(LoRA)
    드롭다운 — 항목 글은 폴더·파일 이름이라 data-user-text, [목록 새로고침]·[모델 폴더 열기]). 나머지는 '고급 설정 보기'를 켜야 보이는
    카드 셋 — '성능·메모리'(컨텍스트·CPU 스레드·캐시 양자화·GPU 레이어·빠른 생성(MTP)·SWA), '그래픽카드 세부'(실행 백엔드·카드별
    사용/비율·분할 방식·합친 모델 줄 — 텐서 병렬일 때만), '샘플링'([기본값으로]). 예전 <details> '고급 설정' 접기는 없앤다. 칸마다
    설정 키 표시(settingAttrs), id와 #tab-llm 이벤트 위임은 그대로(U9)."""
    llm = _read("tabs/llm.js")
    assert '<details class="card advanced"' not in llm and 'id="llm-advanced"' not in llm
    tpl = llm[llm.index('document.getElementById("tab-llm").innerHTML'):llm.index("modeCard.init(state)")]

    def card(card_id):
        start = tpl.index(f'id="{card_id}"')
        nxt = tpl.find('<div class="card"', start)
        return tpl[start:nxt if nxt > 0 else len(tpl)]

    model = card("llm-model-card")
    assert "data-level" not in model[:model.index(">")], "'대화 모델' 카드는 기본 화면"
    assert 't("대화 모델")' in model and "modelSelect.html()" in model and 'class="card-note"' in model
    for card_id, title, needles in (
        ("llm-perf", "성능·메모리", ("numFieldHtml(PARAM_NUMS[0])", 'id="llm-threads"', 'settingAttrs("CPU_THREADS")',
                                    'id="llm-cache-quant"', 'settingAttrs("CACHE_QUANT")', "numFieldHtml(PARAM_NUMS[1])",
                                    "modelSelect.mtpHtml(radioHtml)", 'radioHtml("llm-swa"', 'settingAttrs("SWA_FULL")')),
        ("llm-gpu-card", "그래픽카드 세부", ('id="llm-backend"', 'settingAttrs("BACKEND")', 'settingAttrs("GPU_INDEX", "GPU_SPLIT")',
                                         'id="llm-split-mode"', 'settingAttrs("SPLIT_MODE")',
                                         '<div id="llm-merge-wrap" hidden>${modelSelect.mergeHtml()}</div>')),
        ("llm-sampling", "샘플링", ("SAMPLING_NUMS.map(numFieldHtml)", 'id="llm-sampling-defaults"')),
    ):
        body = card(card_id)
        assert 'data-level="advanced"' in body[:body.index(">")], f"{card_id}: '고급 설정 보기'를 켜야 보이는 카드"
        assert f't("{title}")' in body, f"{card_id}: 제목 {title}"
        for needle in needles:
            assert needle in body, f"{card_id}: {needle} 누락"
    assert "settingAttrs(f.key)" in _fn_body(llm, "function numFieldHtml("), "숫자 칸도 설정 키 표시"
    upd = _fn_body(llm, "function updateBackendControls(")
    assert 'mergeWrap.hidden = split.value !== "tensor"' in upd, "합친 모델 줄은 분할 방식이 텐서 병렬일 때만"
    assert "아래 [합친 모델 만들기]" in upd and "t(ESSENTIAL_NAMES.LlamaCppCuda)" in upd
    for old in ("라이브러리 탭", "모델 지정", 'getElementById("llm-advanced")'):
        assert old not in llm, f"llm.js에 옛 이름·자리 {old!r}"
    assert "function resetSamplingDefaults()" in llm and "dirty.recheck()" in _fn_body(llm, "function resetSamplingDefaults()")
    assert 'tab.addEventListener("input", onFormChange)' in llm and 'tab.addEventListener("change", onFormChange)' in llm
    sel = _read("tabs/llm/model_select.js")
    html = _fn_body(sel, "export function html(")
    for needle in ('t("대화 모델")', 't("캐릭터 말투(LoRA)")', 't("목록 새로고침")', 't("모델 폴더 열기")',
                   'settingAttrs("LOCATION", "LOCATION_MODEL", "MMPROJ_PATH", "MTP_PATH")', 'settingAttrs("LORA_PATH")',
                   '<div class="row" data-level="advanced"><span id="llm-model-summary"'):
        assert needle in html, f"model_select.js html(): {needle} 누락"
    for select_id in ("llm-model-select", "llm-lora-select"):
        tag = re.search(r'<select id="%s"[^>]*>' % select_id, html).group(0)
        assert "data-user-text" in tag, f"{select_id}: 항목 글은 폴더·파일 이름(사용자 데이터 — 기본 화면 글 검사에서 뺀다)"
    mtp = _fn_body(sel, "export function mtpHtml(")
    assert 'id="llm-mtp-group"' in mtp and 'settingAttrs("MTP_ENABLED")' in mtp and 't("빠른 생성 (MTP)")' in mtp
    assert 'id="llm-lora-merge-row"' in _fn_body(sel, "export function mergeHtml(") and "llm-lora-merge-row" not in html
    assert 'const NONE_TEXT = "없음 (원래 말투)"' in sel and "t(INVALID_TEXT, name)" in sel
    for old in ("라이브러리", '"(없음)"', "LoRA</label>"):
        assert old not in sel, f"model_select.js에 옛 문구 {old!r}"
    css = _read_css("style.css")
    assert "details.advanced" not in css and ".adv-group" not in css, "없앤 접기 상자의 스타일이 남았다"
```

test_web_ui_static.py 끝에 덧붙인다:

```python


# ── 탭별 기본 화면 5a(대화 모델·목소리·듣기 — 스펙 2026-10-13 control-panel-ui §4 공통·§4-1·§4-2) ─────────────────
_SETTING_CALL = re.compile(r"settingAttrs\(([^)]*)\)")


def _setting_marks():
    """웹 JS 모듈마다 설정 칸 표시(levels.js settingAttrs)가 단 설정 키 묶음 — {모듈: [(키, …), …]}. 인자가 문자열 리터럴이면 그 키들,
    칸 정의 배열을 돌며 부르는 꼴(settingAttrs(f.key))이면 그 모듈의 칸 정의 키(key: "…") 하나씩."""
    marks = {}
    for root, _dirs, names in os.walk(WEB):
        for n in names:
            if not n.endswith(".js") or n == "levels.js":
                continue
            rel = os.path.relpath(os.path.join(root, n), WEB).replace(os.sep, "/")
            src = _read(rel)
            groups = []
            for args in _SETTING_CALL.findall(src):
                keys = re.findall(r'"([A-Z][A-Z0-9_]*)"', args)
                if keys:
                    groups.append(tuple(keys))
                elif args.strip() == "f.key":
                    groups += [(k,) for k in re.findall(r'\bkey: "([A-Z][A-Z0-9_]*)"', src)]
                else:
                    raise AssertionError(f"{rel}: settingAttrs({args}) — 설정 키 문자열이나 칸 정의(f.key)로 부른다")
            if groups:
                marks[rel] = groups
    return marks


def _levels_table():
    """levels.js LEVELS 표 → {키: 단계}."""
    m = re.search(r"export const LEVELS = \{(.*?)\n\};", _read("levels.js"), flags=re.S)
    return dict(re.findall(r'([A-Z][A-Z0-9_]*)\s*:\s*"(basic|advanced|internal)"', re.sub(r"//[^\n]*", "", m.group(1))))


def test_setting_markers_come_from_levels():
    """설정 칸 표시(스펙 2026-10-13 control-panel-ui §4 공통·§7) — 칸 묶음의 data-setting(설정 키)·data-level(고급)은 손으로 쓰지 않고
    levels.js settingAttrs가 단계 표(LEVELS)에서 만든다 — 표와 화면이 어긋나지 않는다(1단계 후속 '드리프트 테스트'). 표시한 키는 모두
    LEVELS에 있고(모르는 키는 levelOf가 고급으로 숨겨 버린다), 한 칸이 함께 저장하는 키는 단계가 같다. internal 키(관리 패널이 스스로
    쓰는 값)에는 칸이 없다."""
    levels = _read("levels.js")
    body = _fn_body(levels, "export function settingAttrs(")
    for needle in ('`data-setting="${keys.join(" ")}"`', 'levelOf(keys[0]) === "advanced"', 'data-level="advanced"'):
        assert needle in body, f"levels.js settingAttrs: {needle} 누락"
    for root, _dirs, names in os.walk(WEB):
        for n in names:
            rel = os.path.relpath(os.path.join(root, n), WEB).replace(os.sep, "/")
            if n.endswith(".js") and rel != "levels.js":
                assert 'data-setting="' not in _read(rel), f"{rel}: data-setting은 손으로 쓰지 않는다 — settingAttrs(…)"
    assert "data-setting" not in _index_html()
    table = _levels_table()
    marks = _setting_marks()
    assert "tabs/llm.js" in marks and "tabs/llm/model_select.js" in marks, "settingAttrs 호출을 못 찾음 — 정규식 확인"
    for rel, groups in marks.items():
        for keys in groups:
            for key in keys:
                assert key in table, f"{rel}: {key}는 LEVELS에 없는 키"
                assert table[key] != "internal", f"{rel}: {key}는 internal — 화면에 칸이 없는 값"
            assert len({table[k] for k in keys}) == 1, f"{rel}: {keys} — 한 칸이 함께 저장하는 키는 단계가 같아야"
    llm_keys = {k for rel in ("tabs/llm.js", "tabs/llm/model_select.js") for keys in marks[rel] for k in keys}
    for key in ("CONTEXT", "CPU_THREADS", "CACHE_QUANT", "GPU_LAYERS", "MTP_ENABLED", "SWA_FULL", "BACKEND", "GPU_INDEX",
                "GPU_SPLIT", "SPLIT_MODE", "LLM_TEMPERATURE", "LLM_TOP_K", "LLM_TOP_P", "LLM_MIN_P", "LLM_REPETITION_PENALTY",
                "LLM_PRESENCE_PENALTY", "LLM_FREQUENCY_PENALTY", "LOCATION", "LORA_PATH"):
        assert key in llm_keys, f"대화 모델 탭 이 컴퓨터 화면: {key} 칸에 설정 키 표시가 없다"
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -k "gpu_selection_slots or llm_tab_basic_model_card or setting_markers_come_from_levels" -q -p no:cacheprovider`
Expected: FAIL — `3 failed, 116 deselected`(`settingAttrs`가 없다, `<details class="card advanced"`가 남아 있다, 칸 표시가 없다)

- [ ] **Step 3: `levels.js`에 `settingAttrs` 더하기**

머리 주석에 표시 규칙을 적고, 파일 끝에 `settingAttrs`를 덧붙인다(Edit 도구).

levels.js — 머리 주석:

바꾸기 전:
```js
// 대조하므로 새 설정을 넣으면 여기에도 단계를 넣는다. 카드·칸을 숨기는 일은 이 표가 아니라 DOM의 data-level="advanced"와
// CSS(body.show-advanced, view.js)가 맡는다. 이 표는 숨긴 값 알림(같은 스펙 §7)과 분류 누락 검사의 단일 출처다.
// EN: Display level of every server setting key (basic / advanced / internal), mirrored 1:1 with
//     config_service.SETTING_APPLY by a static test. Hiding is done by data-level attributes plus CSS; this table feeds
//     the hidden-values notice and the classification check.
```
바꾼 뒤:
```js
// 대조하므로 새 설정을 넣으면 여기에도 단계를 넣는다. 숨기는 일은 DOM의 data-level="advanced"와 CSS(body.show-advanced, view.js)가
// 맡는다 — 설정 칸의 표시(settingAttrs: data-setting + 고급이면 data-level)는 이 표에서 만들어 칸과 표가 어긋나지 않는다(카드처럼
// 설정 키가 아닌 묶음은 템플릿이 data-level을 직접 단다). 이 표는 숨긴 값 알림(같은 스펙 §7)·칸까지 옮기기(goto.js)·분류 누락
// 검사의 단일 출처다.
// EN: Display level of every server setting key (basic / advanced / internal), mirrored 1:1 with
//     config_service.SETTING_APPLY by a static test. Hiding is done by data-level attributes plus CSS; settingAttrs() builds
//     a field's data-setting/data-level markers from this table, which also feeds the hidden-values notice, the jump to a
//     field (goto.js) and the classification check.
```

levels.js 끝에 덧붙인다:

```js

/**
 * 설정 칸 표시 속성 — 템플릿의 칸 묶음(.field·fieldset 등) 여는 태그에 그대로 넣는다. data-setting="KEY …"는 숨긴 값 알림
 * (hidden_values.js)과 칸까지 옮기기(goto.js revealSetting)가 칸을 찾는 표시, 고급 키면 data-level="advanced"가 더해져 '고급 설정
 * 보기'를 끄면 숨는다. keys는 그 칸이 함께 저장하는 설정 키 — 단계가 같아야 한다(웹 계약 테스트가 본다). 키는 고정 상수라
 * 이스케이프가 필요 없다.
 */
export function settingAttrs(...keys) {
  const attrs = `data-setting="${keys.join(" ")}"`;
  return levelOf(keys[0]) === "advanced" ? `${attrs} data-level="advanced"` : attrs;
}
```


- [ ] **Step 4: `model_select.js` — '대화 모델' 카드 안쪽**

머리 주석, `settingAttrs` import, 기본 화면 드롭다운 글 상수(모델 없음·말투 없음·고를 수 없는 폴더 — `INVALID_TEXT`는 새로), `html()`(이름 '대화 모델'·'캐릭터 말투(LoRA)'·[목록 새로고침]·[모델 폴더 열기], 드롭다운 `data-user-text`, 요약 줄은 고급, 합친 모델 줄은 빼서 새 `mergeHtml()`로), `mtpHtml()`('빠른 생성 (MTP)'), 고를 수 없는 폴더 항목 이름(사유는 풍선 도움말로)을 고친다(Edit 도구, 위에서 아래 순서).

model_select.js — 머리 주석:

바꾸기 전:
```js
// LLM 탭 — 모델·LoRA 드롭다운 (GET /api/models/llm, 스펙 2026-09-02 llm-model-dropdown §4).
//   · 모델 드롭다운: Models/LLM/ 바로 아래 폴더(+ 설정이 그 밖이면 "(외부)" 항목). invalid는 비활성.
//   · LoRA 드롭다운: 선택한 폴더 안의 *lora*.gguf + "(없음)"(= 순정, LORA_PATH 빈 값).
//   · MTP 라디오: 폴더에 MTP GGUF가 없으면 비활성 + 아니오. 라디오 HTML(mtpHtml)은 llm.js가 고급 설정 안에 둔다(보고서 U9).
```
바꾼 뒤:
```js
// 대화 모델 탭 — 모델·캐릭터 말투(LoRA) 드롭다운 (GET /api/models/llm, 스펙 2026-09-02 llm-model-dropdown §4,
// 기본 화면 이름은 스펙 2026-10-13 control-panel-ui §4-1).
//   · 모델 드롭다운('대화 모델'): Models/LLM/ 바로 아래 폴더(+ 설정이 그 밖이면 "(외부)" 항목). 고를 수 없는 폴더는 비활성 —
//     항목 이름에는 쉬운 말만, 서버 사유(코어·mmproj 파일 없음)는 풍선 도움말과 고급 화면의 요약 줄에.
//   · 캐릭터 말투(LoRA) 드롭다운: 선택한 폴더 안의 *lora*.gguf + "없음 (원래 말투)"(= 순정, LORA_PATH 빈 값). 두 드롭다운의 항목 글은
//     폴더·파일 이름(사용자 데이터 — data-user-text, 기본 화면 글 검사에서 빠진다).
//   · MTP 라디오('빠른 생성'): 폴더에 MTP GGUF가 없으면 비활성 + 아니오. 라디오 HTML(mtpHtml)은 llm.js가 고급 '성능·메모리' 카드에 둔다.
//   · 요약 줄("코어: … · mmproj ✓ · MTP ✓")은 고급 화면에만(data-level="advanced"). 합친 모델 줄(mergeHtml)은 llm.js가 고급 '그래픽카드
//     세부' 카드의 분할 방식 아래에 둔다(분할 방식이 텐서 병렬일 때만 보인다 — llm.js updateBackendControls).
```

model_select.js — 머리 주석:

바꾸기 전:
```js
// EN: Model/LoRA dropdowns and the MTP radio for the LLM tab — loads GET /api/models/llm, defers applyConfig until the
//     list arrives, and falls back to the last saved selection in collect(). Also owns the "merged model" line under the
//     LoRA dropdown (status/start/cancel/delete of /api/llm/lora-merge, ws "lora_merge" progress). llm.js calls
//     html/mtpHtml/wire/refresh/applySelection/collect/markSaved/mergeState/loraSelected.
```
바꾼 뒤:
```js
// EN: Model/LoRA dropdowns and the MTP ("fast generation") radio for the chat-model tab — loads GET /api/models/llm, defers
//     applyConfig until the list arrives, and falls back to the last saved selection in collect(). Also owns the "merged
//     model" line (status/start/cancel/delete of /api/llm/lora-merge, ws "lora_merge" progress) that llm.js places in the
//     advanced graphics-card card. llm.js calls html/mtpHtml/mergeHtml/wire/refresh/applySelection/collect/markSaved/
//     mergeState/loraSelected.
```

model_select.js — import 줄:

바꾸기 전:
```js
import { notify } from "../../notice.js";
```
바꾼 뒤:
```js
import { notify } from "../../notice.js";
import { settingAttrs } from "../../levels.js";
```

model_select.js — import 줄:

바꾸기 전:
```js
  "모델 폴더 안의 LoRA GGUF만 보입니다. 파일명 규칙: {캐릭터}-{모델키 소문자}.lora.gguf (예: lucia-gemma4_31b.lora.gguf). 라이브러리 → LoRA 탭에서 받으면 자동으로 이 폴더에 저장됩니다."; // loc-key
const EMPTY_TEXT = "(Models/LLM 에 모델 폴더가 없습니다 — 라이브러리 탭에서 다운로드)"; // loc-key
const NONE_TEXT = "(없음)"; // loc-key
```
바꾼 뒤:
```js
  "모델 폴더 안의 캐릭터 말투(LoRA) 파일만 보입니다. 다운로드 탭의 캐릭터 말투(LoRA)에서 받으면 이 폴더에 저장됩니다. 직접 넣는 파일의 이름 규칙: {캐릭터}-{모델키 소문자}.lora.gguf (예: lucia-gemma4_31b.lora.gguf)"; // loc-key
// 기본 화면에 보이는 드롭다운 글(웹 계약 테스트가 금지어를 본다) — 모델이 없을 때·말투 없음·고를 수 없는 폴더
const EMPTY_TEXT = "(받은 대화 모델이 없습니다 — 다운로드 탭에서 받거나 [모델 폴더 열기]로 연 폴더에 넣으세요)"; // loc-key
const NONE_TEXT = "없음 (원래 말투)"; // loc-key
const INVALID_TEXT = "{0} (필요한 파일이 없어 고를 수 없음)"; // loc-key
```

model_select.js — `html`:

바꾸기 전:
```js
/** 모델 지정 카드의 HTML(모델·LoRA 드롭다운·새로고침·폴더 열기·요약 줄). MTP 라디오는 고급 설정으로 옮겼다(mtpHtml, 보고서 U9). */
export function html() {
  return `
      <div class="row">
        <div class="field grow"><label for="llm-model-select">${t("모델")}</label>
          <select id="llm-model-select" class="grow" title="${t(MODEL_TITLE)}"></select></div>
        <button id="llm-model-refresh" title="${t("Models/LLM 폴더를 다시 읽습니다")}">${t("새로고침")}</button>
        <button id="llm-model-open" title="${t("선택한 모델 폴더를 탐색기로 엽니다(LoRA GGUF도 이 폴더에 넣습니다). 선택이 없으면 Models/LLM 루트를 엽니다.")}">${t("폴더 열기")}</button>
      </div>
      <div class="row"><span id="llm-model-summary" class="muted"></span></div>
      <div class="row">
        <div class="field grow"><label for="llm-lora-select">LoRA</label>
          <select id="llm-lora-select" class="grow" title="${t(LORA_TITLE)}"></select></div>
      </div>
      <div class="row" id="llm-lora-merge-row" hidden title="${t(MERGE_TITLE)}">
        <span id="llm-lora-merge-status" class="muted"></span>
        <span class="spacer"></span>
        <button id="llm-lora-merge-start">${t("합친 모델 만들기")}</button>
        <button id="llm-lora-merge-cancel" hidden>${t("취소")}</button>
        <button id="llm-lora-merge-delete" hidden title="${t("합친 모델 파일을 지웁니다. 텐서 병렬을 쓰지 않으면 필요 없는 파일입니다.")}">${t("합친 모델 삭제")}</button>
      </div>`;
}

/** MTP 사용 라디오 필드셋 HTML — llm.js가 고급 설정의 "모델 옵션" 줄에 SWA와 나란히 둔다. radioHtml은 llm.js의 조립 함수. */
export function mtpHtml(radioHtml) {
  return `
        <fieldset id="llm-mtp-group" title="${t("분리형 MTP GGUF(파일명에 mtp)가 모델 폴더에 있을 때만 켤 수 있습니다.")}">
          <legend>${t("MTP 사용")}</legend>
          ${radioHtml("llm-mtp", t("예"), "yes", false)}
          ${radioHtml("llm-mtp", t("아니오"), "no", true)}
        </fieldset>`;
```
바꾼 뒤:
```js
/** '대화 모델' 카드 안쪽 HTML — 대화 모델·캐릭터 말투(LoRA) 드롭다운(항목 글은 폴더·파일 이름이라 data-user-text), [목록 새로고침]·
 *  [모델 폴더 열기], 고급 화면에만 보이는 요약 줄. 빠른 생성(MTP) 라디오는 mtpHtml, 합친 모델 줄은 mergeHtml — llm.js가 고급 카드에 둔다. */
export function html() {
  return `
      <div class="row">
        <div class="field grow" ${settingAttrs("LOCATION", "LOCATION_MODEL", "MMPROJ_PATH", "MTP_PATH")}><label for="llm-model-select">${t("대화 모델")}</label>
          <select id="llm-model-select" class="grow" data-user-text title="${t(MODEL_TITLE)}"></select></div>
        <button id="llm-model-refresh" title="${t("Models/LLM 폴더를 다시 읽습니다")}">${t("목록 새로고침")}</button>
        <button id="llm-model-open" title="${t("선택한 모델 폴더를 탐색기로 엽니다(캐릭터 말투(LoRA) 파일도 이 폴더에 넣습니다). 선택이 없으면 Models/LLM 루트를 엽니다.")}">${t("모델 폴더 열기")}</button>
      </div>
      <div class="row" data-level="advanced"><span id="llm-model-summary" class="muted"></span></div>
      <div class="row">
        <div class="field grow" ${settingAttrs("LORA_PATH")}><label for="llm-lora-select">${t("캐릭터 말투(LoRA)")}</label>
          <select id="llm-lora-select" class="grow" data-user-text title="${t(LORA_TITLE)}"></select></div>
      </div>`;
}

/** 빠른 생성(MTP) 라디오 필드셋 HTML — llm.js가 고급 '성능·메모리' 카드에 SWA와 나란히 둔다. radioHtml은 llm.js의 조립 함수. */
export function mtpHtml(radioHtml) {
  return `
        <fieldset id="llm-mtp-group" ${settingAttrs("MTP_ENABLED")} title="${t("답을 미리 짐작해 말하는 속도를 올립니다. 모델 폴더에 빠른 생성용 파일(파일 이름에 mtp)이 있을 때만 켤 수 있습니다.")}">
          <legend>${t("빠른 생성 (MTP)")}</legend>
          ${radioHtml("llm-mtp", t("예"), "yes", false)}
          ${radioHtml("llm-mtp", t("아니오"), "no", true)}
        </fieldset>`;
}

/** 합친 모델 줄 HTML(스펙 2026-10-10 lora-merge §2) — llm.js가 고급 '그래픽카드 세부' 카드의 분할 방식 아래(#llm-merge-wrap 안)에 둔다.
 *  캐릭터 말투(LoRA)를 골랐을 때만 이 줄이 보이고(refreshMergeStatus), 분할 방식이 텐서 병렬이 아니면 감싼 칸째 숨는다(llm.js). */
export function mergeHtml() {
  return `
        <div class="row" id="llm-lora-merge-row" hidden title="${t(MERGE_TITLE)}">
          <span id="llm-lora-merge-status" class="muted"></span>
          <span class="spacer"></span>
          <button id="llm-lora-merge-start">${t("합친 모델 만들기")}</button>
          <button id="llm-lora-merge-cancel" hidden>${t("취소")}</button>
          <button id="llm-lora-merge-delete" hidden title="${t("합친 모델 파일을 지웁니다. 텐서 병렬을 쓰지 않으면 필요 없는 파일입니다.")}">${t("합친 모델 삭제")}</button>
        </div>`;
```

model_select.js — `renderModelOptions`:

바꾸기 전:
```js
    const label = e.status === "ok" ? name : `${name} (${tMsg(e, "problem")})`;
    const opt = new Option(label, e.folder);     // Option은 textContent로 넣는다 — 서버 문자열 innerHTML 금지
    opt.disabled = e.status !== "ok";
```
바꾼 뒤:
```js
    // 고를 수 없는 폴더는 쉬운 말만 — 서버 사유(코어·mmproj 파일 없음)는 풍선 도움말과 고급 화면의 요약 줄에
    const label = e.status === "ok" ? name : t(INVALID_TEXT, name);
    const opt = new Option(label, e.folder);     // Option은 textContent로 넣는다 — 서버 문자열 innerHTML 금지
    opt.disabled = e.status !== "ok";
    if (e.status !== "ok") opt.title = tMsg(e, "problem");
```


- [ ] **Step 5: `llm.js` — 카드 넷과 칸 표시**

머리 주석·import(`essentials.js`의 `ESSENTIAL_NAMES` — 엔진 받기 안내의 쉬운 이름, `levels.js`의 `settingAttrs`), `init` 템플릿(카드 넷 — '대화 모델'·고급 '성능·메모리'·'그래픽카드 세부'·'샘플링', 접기 상자 없앰), 경고가 있으면 접기를 펼치던 줄 지우기(`renderAllReasons`), 합친 모델 줄은 텐서 병렬일 때만·엔진 받기 안내 문구(`updateBackendControls`), 카드 머리 라벨 주석(`applyBackendStatus`), 숫자 칸 표시(`numFieldHtml`)를 고친다(Edit 도구, 위에서 아래 순서).

llm.js — 머리 주석:

바꾸기 전:
```js
// LLM 탭 — 모델 지정(모델·LoRA 드롭다운, MTP·SWA 라디오), 파라미터, 샘플링, GPU 슬롯 5개, 맨 아래 '대화 기능'(웹 검색 사용 —
// llm/web_search.js, 2단계에서 목소리 탭에서 옮김 — 로컬·API 두 화면 아래에 하나).
//   · 모델 지정은 Models/LLM/ 폴더 드롭다운(llm/model_select.js) — 찾기/자동 선택/해제 없음(2026-09-02)
//   · 순정 모드 라디오는 LoRA "(없음)"으로 흡수됐다
//   · GPU 슬롯: 최소 1개 체크 유지 / 2개 이상일 때만 병렬 체크박스 활성
//   · 실행 백엔드(BACKEND: 자동·Vulkan·CUDA)·다중 GPU 분할 방식(SPLIT_MODE: 레이어·텐서 — 옛 row는 서버가 tensor로 읽는다)
//     드롭다운은 GPU 카드에 있다 — 텐서 병렬은 CUDA + GPU 2장 이상에서만 활성이고,
//     실행 중인 백엔드는 ws "status"의 llm_backend로 GPU 카드 머리에 표시한다
//     (스펙 2026-09-07 §5-2). 텐서 병렬 + LoRA는 합친 모델(model_select의 합친 모델 줄, 스펙 2026-10-10 lora-merge)이
```
바꾼 뒤:
```js
// 대화 모델 탭(사이드바 data-tab="llm", 스펙 2026-10-13 control-panel-ui §4-1) — 맨 위 '어디서 대화를 처리할까요?'(llm/provider_mode.js),
// 이 컴퓨터 화면(#llm-local-view)과 외부 서비스 화면(#llm-api-view, llm/api_view.js), 맨 아래 '대화 기능'(웹 검색 — llm/web_search.js,
// 로컬·API 두 화면 아래에 하나). 이 컴퓨터 화면의 기본 화면은 '대화 모델' 카드 하나(대화 모델·캐릭터 말투(LoRA) 드롭다운·
// [목록 새로고침]·[모델 폴더 열기] — llm/model_select.js). 고급 화면('고급 설정 보기' — 카드에 data-level="advanced")에 '성능·메모리'
// (컨텍스트·CPU 스레드·캐시 양자화·GPU 레이어·빠른 생성(MTP)·SWA), '그래픽카드 세부'(실행 백엔드·카드별 사용/비율 — llm/gpu.js·분할
// 방식·합친 모델 줄 — 분할 방식이 텐서 병렬일 때만), '샘플링'([기본값으로]) 카드. 칸마다 levels.js settingAttrs로 설정 키 표시
// (data-setting, 고급 키면 data-level)를 단다 — 숨긴 값 알림·칸까지 옮기기가 그 표시로 칸을 찾는다.
//   · 대화 모델 고르기는 Models/LLM/ 폴더 드롭다운(llm/model_select.js) — 찾기/자동 선택/해제 없음(2026-09-02)
//   · 순정 모드 라디오는 캐릭터 말투(LoRA) "없음 (원래 말투)"로 흡수됐다
//   · GPU 슬롯: 최소 1개 체크 유지 / 2개 이상일 때만 병렬 체크박스 활성
//   · 실행 백엔드(BACKEND: 자동·Vulkan·CUDA)·다중 GPU 분할 방식(SPLIT_MODE: 레이어·텐서 — 옛 row는 서버가 tensor로 읽는다)
//     드롭다운은 '그래픽카드 세부' 카드에 있다 — 텐서 병렬은 CUDA + GPU 2장 이상에서만 활성이고,
//     실행 중인 백엔드는 ws "status"의 llm_backend로 그 카드 머리에 표시한다
//     (스펙 2026-09-07 §5-2). 텐서 병렬 + 캐릭터 말투(LoRA)는 합친 모델(model_select의 합친 모델 줄, 스펙 2026-10-10 lora-merge)이
```

llm.js — 머리 주석:

바꾸기 전:
```js
//   · 화면 구성(보고서 U9) — 카드마다 설명서(docs/manual/ko/server/llm.md)의 쉬운 문장 한 줄. MTP·SWA·캐시 양자화·
//     GPU 레이어·분할·샘플링은 <details> "고급 설정"으로 접고, 샘플링에 [기본값으로]. id·#tab-llm 이벤트 위임은 그대로다.
// GPU 슬롯 로직은 llm/gpu.js에 있다.
// EN: LLM tab — model/LoRA pick, parameters, GPU slots and backend, an "advanced" <details> (MTP, SWA, cache quant,
//     GPU layers, split, sampling with a reset button), local/API provider view, numeric field checks and the
//     debounced VRAM estimate. main.js calls init/applyConfig/collectConfig/onSaved/validateConfig/setProviderMode/
//     setConfigCollector.
```
바꾼 뒤:
```js
//   · 화면 구성(보고서 U9) — 카드마다 설명서(docs/manual/ko/server/llm.md)의 쉬운 문장 한 줄. 고급 카드 셋은 '고급 설정 보기'를 켜야
//     보인다(예전 <details> "고급 설정" 접기 대신 — 스펙 2026-10-13 control-panel-ui §4-1). id·#tab-llm 이벤트 위임은 그대로다.
// GPU 슬롯 로직은 llm/gpu.js에 있다.
// EN: Chat-model tab — the "where" card, the this-computer view (basic: the chat model + character style (LoRA) card; advanced
//     cards shown by "Show advanced": performance & memory, graphics-card details with the merged-model line, sampling with a
//     reset button), the external-service view, the chat-features card, numeric field checks and the debounced VRAM estimate.
//     Fields carry data-setting markers from levels.js settingAttrs. main.js calls init/applyConfig/collectConfig/onSaved/
//     validateConfig/setProviderMode/setConfigCollector.
```

llm.js — import 줄:

바꾸기 전:
```js
import { problemOf, rawOf, renderReason, revealField, sameValue } from "../num_field.js";
```
바꾼 뒤:
```js
import { ESSENTIAL_NAMES } from "../essentials.js";
import { problemOf, rawOf, renderReason, revealField, sameValue } from "../num_field.js";
import { settingAttrs } from "../levels.js";
```

llm.js — `CACHE_QUANTS`:

바꾸기 전:
```js
// GPU·드라이버 자격은 /api/state.cuda_availability가 따로 판정한다(라이브러리 탭 행 제목).
```
바꾼 뒤:
```js
// GPU·드라이버 자격은 /api/state.cuda_availability가 따로 판정한다(다운로드 탭 행 제목).
```

llm.js — `init`:

바꾸기 전:
```js
    <div class="card">
      <div class="row"><h3>${t("모델 지정")}</h3></div>
      ${modelSelect.html()}
      <div class="card-note">${t("Models/LLM 아래 폴더 하나가 모델 하나입니다. LoRA는 캐릭터 말투를 입히는 파일로, (없음)이면 순정 모델로 돌아갑니다.")}</div>
    </div>

    <div class="card">
      <h3>${t("파라미터")}</h3>
      <div class="row">
        ${numFieldHtml(PARAM_NUMS[0])}
        <div class="field"><label for="llm-threads">${t("CPU 스레드")}</label>
```
바꾼 뒤:
```js
    <div class="card" id="llm-model-card">
      <h3>${t("대화 모델")}</h3>
      ${modelSelect.html()}
      <div class="card-note">${t("직접 받은 모델은 [모델 폴더 열기]로 연 폴더에 모델마다 폴더 하나씩 넣으세요. 캐릭터 말투(LoRA)는 캐릭터의 말버릇을 입히는 파일입니다 — 없음이면 모델의 원래 말투로 대화합니다.")}</div>
    </div>

    <div class="card" id="llm-perf" data-level="advanced">
      <h3>${t("성능·메모리")}</h3>
      <div class="row">
        ${numFieldHtml(PARAM_NUMS[0])}
        <div class="field" ${settingAttrs("CPU_THREADS")}><label for="llm-threads">${t("CPU 스레드")}</label>
```

llm.js — `init`:

바꾸기 전:
```js
      <div class="card-note">${t("컨텍스트는 한 번에 기억할 수 있는 대화의 길이(토큰)입니다. 그래픽카드 메모리에 가장 크게 영향을 주니 모자라면 여기부터 줄이세요. CPU 스레드는 모델을 전부 그래픽카드에 올리면 거의 영향이 없습니다.")}</div>
    </div>

    <div class="card">
      <div class="row"><h3>GPU</h3>
        <span id="llm-backend-active" class="muted"></span></div>
      <div class="row">
        <div class="field" title="${t("자동: 선택 GPU가 전부 NVIDIA이고 llama.cpp (CUDA)가 설치돼 있으면 CUDA, 아니면 Vulkan. CUDA 기동에 실패하면 자동 모드에서만 Vulkan으로 한 번 재시도합니다.")}">
```
바꾼 뒤:
```js
      <div class="row">
        <div class="field" ${settingAttrs("CACHE_QUANT")}><label for="llm-cache-quant">${t("캐시 양자화")}</label>
          <select id="llm-cache-quant">${optionsHtml(CACHE_QUANTS)}</select></div>
        ${numFieldHtml(PARAM_NUMS[1])}
      </div>
      <div class="row">
        ${modelSelect.mtpHtml(radioHtml)}
        <fieldset ${settingAttrs("SWA_FULL")} title="${t("요청당 프리필 고정비 약 -0.8s(1.3s→0.5s), RAG↔일반 턴 전환 시 SWA 되감기 재계산(실측 7.5s) 제거. 단 VRAM을 컨텍스트에 비례해 크게 더 씁니다 — 실측 20480 ctx(-c=2×CONTEXT) +11.1GB. VRAM이 포화되면 생성 속도가 1/4로 떨어져 순손해이므로 여유가 충분할 때만 켜세요. 기본 꺼짐.")}">
          <legend>${t("SWA 전체 캐시 (--swa-full)")}</legend>
          ${radioHtml("llm-swa", t("예"), "yes", false)}
          ${radioHtml("llm-swa", t("아니오"), "no", true)}
        </fieldset>
      </div>
      <div class="card-note">${t("컨텍스트는 한 번에 기억할 수 있는 대화의 길이(토큰)입니다. 그래픽카드 메모리에 가장 크게 영향을 주니 모자라면 여기부터 줄이세요. CPU 스레드는 모델을 전부 그래픽카드에 올리면 거의 영향이 없습니다.")}</div>
      <div class="card-note">${t("캐시 양자화를 f16에서 q8_0으로 바꾸면 캐시 메모리가 절반 가까이 줄고 답의 품질은 거의 그대로입니다. GPU 레이어는 몇 층을 그래픽카드에 올릴지 정합니다(-1이면 전부).")}</div>
      <div class="card-note">${t("빠른 생성(MTP)은 답을 미리 짐작해 속도를 올립니다(모델 폴더에 그 파일이 있을 때만). SWA 전체 캐시는 요청마다 붙는 지연을 줄이지만 그래픽카드 메모리를 크게 더 씁니다 — 메모리가 아주 넉넉할 때만 켜세요.")}</div>
    </div>

    <div class="card" id="llm-gpu-card" data-level="advanced">
      <div class="row card-head"><h3>${t("그래픽카드 세부")}</h3>
        <span id="llm-backend-active" class="muted"></span></div>
      <div class="row">
        <div class="field" ${settingAttrs("BACKEND")} title="${t("자동: 선택 GPU가 전부 NVIDIA이고 llama.cpp (CUDA)가 설치돼 있으면 CUDA, 아니면 Vulkan. CUDA 기동에 실패하면 자동 모드에서만 Vulkan으로 한 번 재시도합니다.")}">
```

llm.js — `init`:

바꾸기 전:
```js
      <div id="llm-gpu-slots"></div>
      <div id="llm-gpu-est-notes" class="muted"></div>
      <div class="muted">${t("가중치+KV 캐시 기준 근사치입니다. 드라이버·다른 프로그램 사용분은 포함되지 않습니다.")}</div>
      <div id="llm-gpu-igpu-note" class="num-reason warn" hidden></div>
      <div class="card-note">${t("실행 백엔드는 자동으로 두는 것을 권합니다. 카드가 여러 장이면 사용 체크와 비율로 몫을 나눕니다.")}</div>
    </div>

    <details class="card advanced" id="llm-advanced">
      <summary>${t("고급 설정")}<span class="muted">${t("MTP · SWA · 캐시 양자화 · GPU 레이어 · 분할 · 샘플링")}</span></summary>
      <div class="adv-group">
        <h4>${t("모델 옵션")}</h4>
        <div class="row">
          ${modelSelect.mtpHtml(radioHtml)}
          <fieldset title="${t("요청당 프리필 고정비 약 -0.8s(1.3s→0.5s), RAG↔일반 턴 전환 시 SWA 되감기 재계산(실측 7.5s) 제거. 단 VRAM을 컨텍스트에 비례해 크게 더 씁니다 — 실측 20480 ctx(-c=2×CONTEXT) +11.1GB. VRAM이 포화되면 생성 속도가 1/4로 떨어져 순손해이므로 여유가 충분할 때만 켜세요. 기본 꺼짐.")}">
            <legend>${t("SWA 전체 캐시 (--swa-full)")}</legend>
            ${radioHtml("llm-swa", t("예"), "yes", false)}
            ${radioHtml("llm-swa", t("아니오"), "no", true)}
          </fieldset>
        </div>
        <div class="card-note">${t("MTP는 답을 미리 짐작해 속도를 올립니다(모델 폴더에 MTP 파일이 있을 때만). SWA 전체 캐시는 요청마다 붙는 지연을 줄이지만 그래픽카드 메모리를 크게 더 씁니다 — 메모리가 아주 넉넉할 때만 켜세요.")}</div>
      </div>
      <div class="adv-group">
        <h4>${t("메모리")}</h4>
        <div class="row">
          <div class="field"><label for="llm-cache-quant">${t("캐시 양자화")}</label>
            <select id="llm-cache-quant">${optionsHtml(CACHE_QUANTS)}</select></div>
          ${numFieldHtml(PARAM_NUMS[1])}
        </div>
        <div class="card-note">${t("캐시 양자화를 f16에서 q8_0으로 바꾸면 캐시 메모리가 절반 가까이 줄고 답의 품질은 거의 그대로입니다. GPU 레이어는 몇 층을 그래픽카드에 올릴지 정합니다(-1이면 전부).")}</div>
      </div>
      <div class="adv-group">
        <h4>${t("다중 GPU")}</h4>
        <div class="row">
          <div class="field" title="${t("텐서 병렬(실험)은 CUDA + GPU 2장 이상에서만. 가중치와 KV 캐시를 카드들에 나눠 동시에 계산합니다. llama.cpp의 실험 기능이라 서버가 뜨지 않으면 레이어 분할로 두세요.")}">
            <label for="llm-split-mode">${t("다중 GPU 분할 방식")}</label>
            <select id="llm-split-mode">
              <option value="layer">${t("레이어 분할")}</option>
              <option value="tensor">${t("텐서 병렬(실험)")}</option>
            </select></div>
          <span id="llm-split-note" class="muted"></span>
        </div>
        <div class="card-note">${t("텐서 병렬은 CUDA에서 카드가 두 장 이상일 때만 고를 수 있습니다. Vulkan에서는 레이어 분할로 돌아갑니다.")}</div>
      </div>
      <div class="adv-group">
        <div class="row"><h4>${t("샘플링")}</h4><span class="spacer"></span>
          <button id="llm-sampling-defaults" title="${t("샘플링 일곱 칸을 기본값으로 되돌립니다. [설정 적용]을 눌러야 저장됩니다.")}">${t("기본값으로")}</button></div>
        <div class="row">${SAMPLING_NUMS.map(numFieldHtml).join("")}</div>
        <div class="card-note">${t("대부분은 기본값 그대로 두면 됩니다. 같은 말을 반복하면 Repetition Penalty를 1.1 정도로 올리고, 엉뚱한 소리를 하면 Temperature를 0.6 정도로 낮춰 보세요.")}</div>
      </div>
    </details>
```
바꾼 뒤:
```js
      <div id="llm-gpu-slots" ${settingAttrs("GPU_INDEX", "GPU_SPLIT")}></div>
      <div id="llm-gpu-est-notes" class="muted"></div>
      <div class="muted">${t("가중치+KV 캐시 기준 근사치입니다. 드라이버·다른 프로그램 사용분은 포함되지 않습니다.")}</div>
      <div id="llm-gpu-igpu-note" class="num-reason warn" hidden></div>
      <div class="row">
        <div class="field" ${settingAttrs("SPLIT_MODE")} title="${t("텐서 병렬(실험)은 CUDA + GPU 2장 이상에서만. 가중치와 KV 캐시를 카드들에 나눠 동시에 계산합니다. llama.cpp의 실험 기능이라 서버가 뜨지 않으면 레이어 분할로 두세요.")}">
          <label for="llm-split-mode">${t("다중 GPU 분할 방식")}</label>
          <select id="llm-split-mode">
            <option value="layer">${t("레이어 분할")}</option>
            <option value="tensor">${t("텐서 병렬(실험)")}</option>
          </select></div>
        <span id="llm-split-note" class="muted"></span>
      </div>
      <div id="llm-merge-wrap" hidden>${modelSelect.mergeHtml()}</div>
      <div class="card-note">${t("실행 백엔드는 자동으로 두는 것을 권합니다. 카드가 여러 장이면 사용 체크와 비율로 몫을 나눕니다.")}</div>
      <div class="card-note">${t("텐서 병렬은 CUDA에서 카드가 두 장 이상일 때만 고를 수 있습니다. Vulkan에서는 레이어 분할로 돌아갑니다.")}</div>
    </div>

    <div class="card" id="llm-sampling" data-level="advanced">
      <div class="row card-head"><h3>${t("샘플링")}</h3><span class="spacer"></span>
        <button id="llm-sampling-defaults" title="${t("샘플링 일곱 칸을 기본값으로 되돌립니다. [설정 적용]을 눌러야 저장됩니다.")}">${t("기본값으로")}</button></div>
      <div class="row">${SAMPLING_NUMS.map(numFieldHtml).join("")}</div>
      <div class="card-note">${t("대부분은 기본값 그대로 두면 됩니다. 같은 말을 반복하면 Repetition Penalty를 1.1 정도로 올리고, 엉뚱한 소리를 하면 Temperature를 0.6 정도로 낮춰 보세요.")}</div>
    </div>
```

llm.js — `renderAllReasons`:

바꾸기 전:
```js
/** 모든 숫자 칸의 사유를 다시 그린다(설정 로드·저장·기본값 되돌리기 뒤). 고급 설정 안에 경고가 있으면 펼친다. */
function renderAllReasons() {
  for (const f of localFields().concat(apiView.numFields())) renderFieldReason(f);
  renderJarvisHint();
  const details = document.getElementById("llm-advanced");
  if (details && details.querySelector(".num-reason.warn:not(:empty), .num-reason.bad:not(:empty)")) details.open = true;
```
바꾼 뒤:
```js
/** 모든 숫자 칸의 사유를 다시 그린다(설정 로드·저장·기본값 되돌리기 뒤). 고급 카드 안 경고는 '고급 설정 보기'를 켜야 보인다 —
 *  기본 화면에서는 탭 아래 숨긴 값 알림이 기본값과 다른 고급 값을 알린다(스펙 2026-10-13 control-panel-ui §4 공통). */
function renderAllReasons() {
  for (const f of localFields().concat(apiView.numFields())) renderFieldReason(f);
  renderJarvisHint();
```

llm.js — `updateBackendControls`:

바꾸기 전:
```js
  // 분할 방식은 고급 설정 안으로 옮겼다(보고서 U9) — 텐서 병렬을 못 쓰는 사유는 그 옆에, 백엔드 옆에는 CUDA 설치 안내만.
  // 텐서 병렬 + LoRA인데 합친 모델이 없으면(스펙 2026-10-10 lora-merge) 서버가 기동을 거부하므로 여기서 미리 경고한다.
```
바꾼 뒤:
```js
  // 분할 방식은 고급 '그래픽카드 세부' 카드에 있다 — 텐서 병렬을 못 쓰는 사유는 그 옆에, 백엔드 옆에는 엔진 받기 안내만.
  // 텐서 병렬 + 캐릭터 말투(LoRA)인데 합친 모델이 없으면(스펙 2026-10-10 lora-merge) 서버가 기동을 거부하므로 여기서 미리 경고한다.
```

llm.js — `updateBackendControls`:

바꾸기 전:
```js
      noteText = t("텐서 병렬 + LoRA: 합친 모델이 필요합니다 — 모델 지정 카드의 [합친 모델 만들기]로 만드세요");
```
바꾼 뒤:
```js
      noteText = t("텐서 병렬 + 캐릭터 말투(LoRA): 합친 모델이 필요합니다 — 아래 [합친 모델 만들기]로 만드세요");
```

llm.js — `updateBackendControls`:

바꾸기 전:
```js
  note.textContent = (backend === "cuda" && cudaSupported && !installedBuilds.cuda)
    ? t("라이브러리 탭에서 llama.cpp (CUDA)를 받으세요. 재시작 후 반영됩니다") : "";
```
바꾼 뒤:
```js
  // 합친 모델 줄은 분할 방식이 텐서 병렬일 때만(스펙 2026-10-13 control-panel-ui §4-1) — 줄 자체(캐릭터 말투(LoRA)를 골랐을 때만)는
  // model_select가 정하고, 여기서는 감싼 칸을 숨긴다
  const mergeWrap = document.getElementById("llm-merge-wrap");
  if (mergeWrap) mergeWrap.hidden = split.value !== "tensor";
  note.textContent = (backend === "cuda" && cudaSupported && !installedBuilds.cuda)
    ? t("다운로드 탭에서 '{0}'을 받으세요 — 받은 뒤 서버를 다시 시작하면 반영됩니다", t(ESSENTIAL_NAMES.LlamaCppCuda)) : "";
```

llm.js — `applyBackendStatus` 위 주석:

바꾸기 전:
```js
/** ws "status"의 llm_backend를 GPU 카드 머리 라벨에 표시한다(LLM 정지·오류면 비운다). */
```
바꾼 뒤:
```js
/** ws "status"의 llm_backend를 '그래픽카드 세부' 카드 머리 라벨에 표시한다(대화 모델 정지·오류면 비운다). */
```

llm.js — `numFieldHtml`:

바꾸기 전:
```js
/** 숫자 입력 필드 HTML — label(for)·input[type=number](data-num = 설정 키)·단위·사유 줄(.num-reason, 보고서 U7·U14). */
function numFieldHtml(f) {
  const id = `llm-${f.id}`;
  return `<div class="field"><label for="${id}">${t(f.label)}</label>` +
```
바꾼 뒤:
```js
/** 숫자 입력 필드 HTML — 칸 묶음(설정 키 표시 settingAttrs)·label(for)·input[type=number](data-num = 설정 키)·단위·사유 줄
 *  (.num-reason, 보고서 U7·U14). */
function numFieldHtml(f) {
  const id = `llm-${f.id}`;
  return `<div class="field" ${settingAttrs(f.key)}><label for="${id}">${t(f.label)}</label>` +
```


- [ ] **Step 6: 없앤 접기 상자의 스타일 지우기**

`OpenMascotAI_Server/Ui/web/css/style.css`(Edit 도구):

style.css — CSS 「── 숫자 칸 옆 사유·단위(tabs/llm.js·llm/api_view.js, 보고서 U」 근처:

바꾸기 전:
```css
/* ── 탭: LLM — 카드 아래 쉬운 설명 한 줄·고급 설정 접기(보고서 U9) ─────────────── */
.card-note { margin-top: 8px; font-size: 12px; color: var(--muted); }
details.advanced > summary {
  cursor: pointer;
  font-weight: 600;
  list-style-position: inside;
}
details.advanced > summary .muted { font-weight: 400; margin-left: 6px; }
details.advanced[open] > summary { margin-bottom: 10px; }
details.advanced .adv-group + .adv-group { margin-top: 14px; padding-top: 12px; border-top: 1px solid var(--border); }
details.advanced .adv-group > h4 { margin-bottom: 6px; }
```
바꾼 뒤:
```css
/* ── 카드 아래 쉬운 설명 한 줄(보고서 U9) — 대화 모델 탭의 예전 '고급 설정' 접기는 '고급 설정 보기' 카드로 바뀌었다 ─────────────── */
.card-note { margin-top: 8px; font-size: 12px; color: var(--muted); }
```


- [ ] **Step 7: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5a_task1.json`을 Write 도구로 만든다(`{"한국어": "영어"}` 모양).

```json
{
  "(받은 대화 모델이 없습니다 — 다운로드 탭에서 받거나 [모델 폴더 열기]로 연 폴더에 넣으세요)": "(No chat models yet - get one on the Downloads tab, or put one in the folder that [Open model folder] opens)",
  "{0} (필요한 파일이 없어 고를 수 없음)": "{0} (can't be chosen - files are missing)",
  "그래픽카드 세부": "Graphics card details",
  "다운로드 탭에서 '{0}'을 받으세요 — 받은 뒤 서버를 다시 시작하면 반영됩니다": "Get '{0}' on the Downloads tab - it takes effect after you restart the server",
  "답을 미리 짐작해 말하는 속도를 올립니다. 모델 폴더에 빠른 생성용 파일(파일 이름에 mtp)이 있을 때만 켤 수 있습니다.": "Guesses ahead to answer faster. Can only be turned on when the model folder has the fast-generation file (mtp in its name).",
  "모델 폴더 안의 캐릭터 말투(LoRA) 파일만 보입니다. 다운로드 탭의 캐릭터 말투(LoRA)에서 받으면 이 폴더에 저장됩니다. 직접 넣는 파일의 이름 규칙: {캐릭터}-{모델키 소문자}.lora.gguf (예: lucia-gemma4_31b.lora.gguf)": "Only character style (LoRA) files inside the model folder are shown. Downloads from the Downloads tab's character style (LoRA) list are saved to this folder. Name rule for files you add yourself: {character}-{model key in lowercase}.lora.gguf (e.g. lucia-gemma4_31b.lora.gguf)",
  "모델 폴더 열기": "Open model folder",
  "빠른 생성 (MTP)": "Fast generation (MTP)",
  "빠른 생성(MTP)은 답을 미리 짐작해 속도를 올립니다(모델 폴더에 그 파일이 있을 때만). SWA 전체 캐시는 요청마다 붙는 지연을 줄이지만 그래픽카드 메모리를 크게 더 씁니다 — 메모리가 아주 넉넉할 때만 켜세요.": "Fast generation (MTP) guesses ahead to speed up answers (only when the model folder has that file). Full SWA cache cuts the delay added to every request but uses far more graphics memory - turn it on only when memory is very plentiful.",
  "선택한 모델 폴더를 탐색기로 엽니다(캐릭터 말투(LoRA) 파일도 이 폴더에 넣습니다). 선택이 없으면 Models/LLM 루트를 엽니다.": "Opens the selected model folder in Explorer (character style (LoRA) files go in this folder too). Opens the Models/LLM root if nothing is selected.",
  "성능·메모리": "Performance & memory",
  "직접 받은 모델은 [모델 폴더 열기]로 연 폴더에 모델마다 폴더 하나씩 넣으세요. 캐릭터 말투(LoRA)는 캐릭터의 말버릇을 입히는 파일입니다 — 없음이면 모델의 원래 말투로 대화합니다.": "Put each model you got yourself in its own folder inside the folder that [Open model folder] opens. A character style (LoRA) gives the character its way of speaking - with None, the model talks in its original style.",
  "캐릭터 말투(LoRA)": "Character style (LoRA)",
  "텐서 병렬 + 캐릭터 말투(LoRA): 합친 모델이 필요합니다 — 아래 [합친 모델 만들기]로 만드세요": "Tensor parallel + character style (LoRA): a merged model is required - build it with [Build merged model] below"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 8: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — `119 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): `"C:/Users/RPIO_DEV_EX/.conda/envs/ProjectHiyori_Server/Lib/site-packages/playwright/driver/node.exe" --input-type=module --check < OpenMascotAI_Server/Ui/web/js/tabs/llm.js`(`levels.js`·`tabs/llm/model_select.js`도) — 출력 없이 종료 코드 0.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/levels.js OpenMascotAI_Server/Ui/web/js/tabs/llm/model_select.js OpenMascotAI_Server/Ui/web/js/tabs/llm.js OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 대화 모델 탭 이 컴퓨터 화면 — 기본 '대화 모델' 카드 하나와 고급 카드 셋(성능·메모리·그래픽카드 세부·샘플링), 칸 표시는 levels.js settingAttrs가 단계 표에서

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 2: 그래픽카드 메모리 예상을 쉬운 말로(`tabs/llm/estimate.js`) — '대화 모델' 카드 안, 고를 모델 안내 항목

그래픽카드 메모리 예상은 지금 고급으로 옮긴 GPU 카드의 슬롯 줄("예상 N / M GB (LLM · TTS · 감정 · ASR)", "(KV 미상)", "⚠ 부족 예상")과 비고 한 줄뿐이라, 기본 화면에서는 모델을 골라도 메모리가 맞는지 알 수 없다. 스펙 §4-1대로 기본 '대화 모델' 카드 안에 쉬운 말 묶음을 둔다 — "그래픽카드 메모리 예상" 제목 옆에 카드별 줄("예상 19.0 / 24.0GB — 여유 있음", 카드가 여럿이면 카드 이름을 붙인 줄 여러 개 — 합치지 않는다), 아래에 부품 합계("대화 모델 16.4 · 목소리 1.9 · 감정 분석 0.6GB. 대략적인 값이며 다른 프로그램이 쓰는 메모리는 빠져 있습니다."), 서버 비고(이미 쉬운 말 — 3b단계), 내장 그래픽만 있을 때의 외부 서비스 권유, 조회 실패는 한 줄 + '▸ 자세히'(사유 원문). 그리기는 새 모듈 `tabs/llm/estimate.js`가 맡고, 부품 이름·수준 낱말(여유 있음·부족할 수 있음·켜지지 않을 가능성이 높음)을 고급 카드의 슬롯 줄(`gpu.js`)도 같이 쓴다. 아직 대화 모델을 고르지 않았을 때 드롭다운이 빈 칸으로 보이지 않게 "대화 모델을 고르세요" 안내 항목(값 "", 펼친 목록에는 숨김)을 둔다.

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/tabs/llm/estimate.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm.js` (머리 주석·import, `refreshEstimate`가 `estimate.render`·`renderError`, '대화 모델' 카드에 `estimate.html()`, 고급 카드의 예전 비고 줄 지우기)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/gpu.js` (머리 주석·import, 부품 이름·수준 낱말을 `estimate.js`에서, 내장 그래픽 안내 문구)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/model_select.js` ("대화 모델을 고르세요" 안내 항목)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (예상 묶음 모양 — 끝에 덧붙이기)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py`(Edit 도구). `test_phase4_vram_estimate_ui_contracts` — 슬롯 줄의 이름은 이제 공용 부품 이름(`PART_NAMES`)으로, 비고는 `estimate.render`가 그린다. `test_integrated_gpu_is_unchecked_on_first_install_only` — 내장 그래픽 안내 자리는 `estimate.js`에 있다. 끝에 새 테스트 둘을 덧붙인다.

test_web_ui_static.py — `test_phase4_vram_estimate_ui_contracts`:

바꾸기 전:
```python
    """4차 §3-4: LLM 탭 GPU 카드 예상 VRAM — 슬롯별 줄·디바운스 조회·순번 가드·경고 클래스·근사치 안내."""
    gpu = _read("tabs/llm/gpu.js")
    assert 'id="llm-gpu-est-${i}"' in gpu and "export function renderEstimate" in gpu
    assert "gpu-est-warn" in gpu and "gpu-est-over" in gpu and "KV 미상" in gpu
```
바꾼 뒤:
```python
    """4차 §3-4: 대화 모델 탭 예상 VRAM — 슬롯별 줄(고급 '그래픽카드 세부')·디바운스 조회·순번 가드·경고 클래스. 기본 화면의 쉬운 말
    묶음·근사치 안내는 test_llm_estimate_speaks_plainly."""
    gpu = _read("tabs/llm/gpu.js")
    assert 'id="llm-gpu-est-${i}"' in gpu and "export function renderEstimate" in gpu
    assert "gpu-est-warn" in gpu and "gpu-est-over" in gpu
```

test_web_ui_static.py — `test_phase4_vram_estimate_ui_contracts`:

바꾸기 전:
```python
        "웹 검색 사용 라디오(llm/web_search.js)도 그래픽카드 메모리와 무관 — 바꿔도 예상 VRAM을 다시 묻지 않는다"
    assert "가중치+KV 캐시 기준 근사치입니다" in llm
```
바꾼 뒤:
```python
        "웹 검색 사용 라디오(llm/web_search.js)도 그래픽카드 메모리와 무관 — 바꿔도 예상 VRAM을 다시 묻지 않는다"
```

test_web_ui_static.py — `test_integrated_gpu_is_unchecked_on_first_install_only`:

바꾸기 전:
```python
    assert "g.integrated" in _fn_body(gpu, "function renderIntegratedNote(") and 'id="llm-gpu-igpu-note"' in _read("tabs/llm.js")
```
바꾼 뒤:
```python
    assert "g.integrated" in _fn_body(gpu, "function renderIntegratedNote(") and 'id="llm-gpu-igpu-note"' in _read("tabs/llm/estimate.js")
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_llm_estimate_speaks_plainly():
    """그래픽카드 메모리 예상(스펙 2026-10-13 control-panel-ui §4-1) — 기본 화면 '대화 모델' 카드에 쉬운 말 묶음(tabs/llm/estimate.js):
    메모리를 쓰는 카드마다 "예상 a / b GB — 여유 있음 / 부족할 수 있음 / 켜지지 않을 가능성이 높음"(여럿이면 카드 이름 — data-user-text),
    부품 쉬운 이름 합계와 "대략적인 값" 한 문장, 서버 비고(3b의 쉬운 문장)는 그대로, 계산 실패 원문(tech)·요청 실패 사유는 '▸ 자세히'.
    고급 카드의 슬롯별 줄도 같은 이름표를 쓰고, 예전 'LLM · TTS · 감정 · ASR'·'(KV 미상)'·'⚠ 기동 실패 가능성 높음'은 없앤다."""
    est = _read("tabs/llm/estimate.js")
    names = re.search(r"export const PART_NAMES = \{([\s\S]*?)\n\};", est).group(1)
    assert dict(re.findall(r'(\w+): "([^"]+)"', names)) == {"llm": "대화 모델", "tts": "목소리", "emotion": "감정 분석", "asr": "음성 인식"}
    words = re.search(r"export const LEVEL_WORDS = \{([\s\S]*?)\n\};", est).group(1)
    assert dict(re.findall(r'(\w+): "([^"]+)"', words)) == {"ok": "여유 있음", "warn": "부족할 수 있음", "over": "켜지지 않을 가능성이 높음"}
    for needle in ('id="llm-est"', 'id="llm-est-lines"', 'id="llm-est-parts"', 'id="llm-est-notes"', 'id="llm-gpu-igpu-note"',
                   'moreHtml("llm-est-more")', 't("그래픽카드 메모리")'):
        assert needle in _fn_body(est, "export function html("), f"estimate.js html(): {needle} 누락"
    render = _fn_body(est, "export function render(")
    for needle in ('t("예상 {0} / {1}GB"', "Number(r.total_mb) > 0", 'rows.length > 1 ? String(row.gpu_name || "") : ""',
                   't("대략적인 값이며 다른 프로그램이 쓰는 메모리는 빠져 있습니다.")', "tMeta(metas[i])", 'tMsg(data, "tech")',
                   't("그래픽카드를 찾지 못해 예상할 수 없습니다")', 't("아직 그래픽카드 메모리를 쓰는 부품이 없습니다")'):
        assert needle in render, f"estimate.js render(): {needle} 누락"
    assert "tErr(err)" in _fn_body(est, "export function renderError(")
    assert 't("예상을 계산하지 못했습니다")' in _fn_body(est, "function renderFailure(") and 'fillMore("llm-est-more"' in est
    assert "who.dataset.userText" in _fn_body(est, "function addLine("), "그래픽카드 이름은 사용자 데이터"
    assert not re.search(r"innerHTML|insertAdjacentHTML|outerHTML", est), "서버 문구·카드 이름은 textContent로만"
    llm = _read("tabs/llm.js")
    model = llm[llm.index('id="llm-model-card"'):llm.index('id="llm-perf"')]
    assert "estimate.html()" in model, "예상 묶음은 기본 화면 '대화 모델' 카드에"
    refresh = _fn_body(llm, "async function refreshEstimate(")
    assert "estimate.render(data)" in refresh and "estimate.renderError(err)" in refresh
    for gone in ("llm-gpu-est-notes", "function setEstimateNotes(", "가중치+KV", "예상 VRAM 조회 실패"):
        assert gone not in llm, f"llm.js에 {gone} 잔존"
    gpu = _read("tabs/llm/gpu.js")
    assert 'import { LEVEL_WORDS, PART_KEYS, PART_NAMES, gb } from "./estimate.js";' in gpu
    assert "t(LEVEL_WORDS[level])" in _fn_body(gpu, "export function renderEstimate(")
    for gone in ("EST_LABELS", "KV 미상", "기동 실패 가능성", "부족 예상", "[API]"):
        assert gone not in gpu, f"gpu.js에 {gone} 잔존 — 쉬운 이름표(estimate.js)로"
    css = _read_css("style.css")
    for needle in (".est {", ".est-sub:empty", ".est-ok"):
        assert needle in css, f"style.css: {needle} 누락"


def test_llm_model_select_prompts_when_nothing_is_chosen():
    """대화 모델을 아직 고르지 않았으면(새 설치·저장된 폴더가 사라짐) 빈 칸 대신 "대화 모델을 고르세요" 안내 항목이 보인다 — 펼친 목록에는
    숨기고(hidden) 고를 수 없다(disabled). 값은 ""라 collect()의 폴백(마지막 저장 선택) 규칙은 그대로다."""
    sel = _read("tabs/llm/model_select.js")
    assert 'const PICK_TEXT = "대화 모델을 고르세요"' in sel
    render = _fn_body(sel, "function renderModelOptions(")
    for needle in ('new Option(t(PICK_TEXT), "")', "pick.disabled = true;", "pick.hidden = true;"):
        assert needle in render, f"renderModelOptions: {needle} 누락"
    assert render.index("pick.hidden = true;") < render.index("for (const e of entries)"), "안내 항목이 맨 앞"
    assert 'else if (!sel.disabled) sel.value = "";' in _fn_body(sel, "function selectFolder(")
    assert "sel.selectedIndex = -1" not in sel
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -k "integrated_gpu_is_unchecked or llm_estimate_speaks_plainly or model_select_prompts" -q -p no:cacheprovider`
Expected: FAIL — `3 failed, 118 deselected`(`tabs/llm/estimate.js`가 없다 — `FileNotFoundError`, 안내 항목 없음)

- [ ] **Step 3: `tabs/llm/estimate.js` 만들기**

`OpenMascotAI_Server/Ui/web/js/tabs/llm/estimate.js`를 Write 도구로 만든다.

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/tabs/llm/estimate.js
// 대화 모델 탭 '대화 모델' 카드의 그래픽카드 메모리 예상(스펙 2026-10-13 control-panel-ui §4-1) — POST /api/llm/vram-estimate 응답을 쉬운
// 말로 그린다: 메모리를 쓰는 카드마다 "예상 18.9 / 24.0GB — 여유 있음 / 부족할 수 있음 / 켜지지 않을 가능성이 높음"(카드가 여럿이면 줄
// 앞에 카드 이름 — data-user-text), 부품별 쉬운 이름 합계("대화 모델 16.4 · 목소리 1.9 · 감정 분석 0.6GB")와 "대략적인 값" 한 문장,
// 서버 비고(notes — 3b에서 쉬운 문장이 됐다) 한 줄씩. 계산 실패 원문(tech)과 요청 실패 사유는 '▸ 자세히'(js/details.js)에만.
// 내장 그래픽만 있을 때의 외부 서비스 권유 줄(#llm-gpu-igpu-note — llm/gpu.js가 채운다)도 이 묶음에 둔다. 고급 '그래픽카드 세부'
// 카드의 카드별 예상 줄(llm/gpu.js renderEstimate)은 같은 이름표(PART_NAMES·LEVEL_WORDS)를 쓴다. 조회·디바운스는 llm.js가 한다.
// 부르는 곳: tabs/llm.js(html을 '대화 모델' 카드에 넣고 응답마다 render, 요청 실패면 renderError), tabs/llm/gpu.js(이름표·gb).
// EN: Plain-language graphics-memory estimate on the chat-model card — "estimated used / total GB — level word" per loaded card,
//     a per-part breakdown with plain names, an "approximate" sentence and the server's plain notes; the raw failure text goes
//     to a Details fold. The advanced per-card lines (llm/gpu.js) share the part names and level words.
// ──────────────────────────────────────────────────────────────────────────────
import { fillMore, moreHtml } from "../../details.js";
import { t, tErr, tMeta, tMsg } from "../../i18n.js";

// 부품 이름·수준 낱말 — 원문(모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다, 쓰는 곳에서 t()). 키는 서버 응답(Core/hardware/
// vram_estimate.estimate_per_gpu의 items·level)과 같다.
export const PART_NAMES = {
  llm: "대화 모델", // loc-key
  tts: "목소리", // loc-key
  emotion: "감정 분석", // loc-key
  asr: "음성 인식", // loc-key
};
export const PART_KEYS = ["llm", "tts", "emotion", "asr"];
export const LEVEL_WORDS = {
  ok: "여유 있음", // loc-key
  warn: "부족할 수 있음", // loc-key
  over: "켜지지 않을 가능성이 높음", // loc-key
};
const LEVEL_CLASS = { ok: "est-ok", warn: "gpu-est-warn", over: "gpu-est-over" };

/** MB 값을 소수 한 자리 GB 글로. */
export function gb(mb) {
  return (Number(mb) / 1024).toFixed(1);
}

/** '대화 모델' 카드에 넣는 예상 묶음 HTML — 고정 문구뿐(값은 render가 textContent로 넣는다). */
export function html() {
  return `
      <div class="est" id="llm-est">
        <div class="row est-head"><span class="est-title">${t("그래픽카드 메모리")}</span>
          <div class="est-lines grow" id="llm-est-lines"></div></div>
        <div class="est-sub muted" id="llm-est-parts"></div>
        <div class="est-sub muted" id="llm-est-notes"></div>
        <div id="llm-gpu-igpu-note" class="num-reason warn" hidden></div>
        ${moreHtml("llm-est-more")}
      </div>`;
}

/** 줄 자리에 글 한 줄(div)을 더한다 — name이 있으면 카드 이름(사용자 데이터)을 앞에, level이 있으면 뒤에 낱말(색). 전부 textContent. */
function addLine(box, text, name = "", level = "") {
  const line = document.createElement("div");
  if (name) {
    const who = document.createElement("span");
    who.dataset.userText = "";                 // 그래픽카드 이름은 드라이버 값 — 기본 화면 글 검사에서 뺀다
    who.textContent = name;
    line.append(who, ": ");
  }
  line.append(text);
  if (level) {
    const word = document.createElement("span");
    word.className = LEVEL_CLASS[level] || "";
    word.textContent = t(LEVEL_WORDS[level]);
    line.append(" — ", word);
  }
  box.appendChild(line);
}

/** 비고 자리를 문장 목록으로 채운다(한 줄에 하나). */
function setNotes(texts) {
  const notes = document.getElementById("llm-est-notes");
  if (!notes) return;
  notes.replaceChildren();
  for (const text of texts) {
    const div = document.createElement("div");
    div.textContent = text;
    notes.appendChild(div);
  }
}

/** 계산·조회 실패 — 쉬운 한 줄만 보이고 원문은 '▸ 자세히'. */
function renderFailure(detail) {
  const lines = document.getElementById("llm-est-lines");
  if (!lines) return;
  lines.replaceChildren();
  addLine(lines, t("예상을 계산하지 못했습니다"));
  document.getElementById("llm-est-parts").textContent = "";
  setNotes([]);
  fillMore("llm-est-more", [detail]);
}

/**
 * vram-estimate 응답을 그린다 — 메모리를 쓰는 카드(total_mb > 0)마다 한 줄, 부품별 합계와 "대략적인 값" 한 문장, 서버 비고. 서버가
 * 계산에 실패해 원문(tech)을 실었으면 실패 한 줄과 '▸ 자세히'.
 */
export function render(data) {
  const lines = document.getElementById("llm-est-lines");
  const parts = document.getElementById("llm-est-parts");
  if (!lines || !parts) return;
  if (data && (data.tech || data.tech_i18n)) {
    renderFailure(tMsg(data, "tech"));
    return;
  }
  const gpus = data && Array.isArray(data.gpus) ? data.gpus : [];
  const rows = gpus.filter((r) => Number(r.total_mb) > 0);
  lines.replaceChildren();
  if (!gpus.length) addLine(lines, t("그래픽카드를 찾지 못해 예상할 수 없습니다"));
  else if (!rows.length) addLine(lines, t("아직 그래픽카드 메모리를 쓰는 부품이 없습니다"));
  for (const row of rows) {
    const level = Object.prototype.hasOwnProperty.call(LEVEL_WORDS, row.level) ? row.level : "ok";
    addLine(lines, t("예상 {0} / {1}GB", gb(row.total_mb), gb(row.capacity_mb)), rows.length > 1 ? String(row.gpu_name || "") : "", level);
  }
  const sums = PART_KEYS.map((key) => [key, rows.reduce((s, r) => s + (Number((r.items || {})[key]) || 0), 0)]).filter(([, mb]) => mb > 0);
  parts.textContent = sums.length
    ? `${sums.map(([key, mb]) => `${t(PART_NAMES[key])} ${gb(mb)}`).join(" · ")}GB. ${t("대략적인 값이며 다른 프로그램이 쓰는 메모리는 빠져 있습니다.")}`
    : "";
  // 서버 비고는 쉬운 문장(notes), notes_i18n은 같은 순서의 {tpl, args} — 있으면 템플릿으로 번역
  const notes = (data && data.notes) || [];
  const metas = (data && data.notes_i18n) || [];
  setNotes(notes.map((n, i) => (metas[i] ? tMeta(metas[i]) : t(n))));
  fillMore("llm-est-more", []);
}

/** 조회 요청 자체가 실패했을 때(관리 서버 응답 없음 등) — 쉬운 한 줄과 '▸ 자세히'의 사유. */
export function renderError(err) {
  renderFailure(tErr(err));
}
```


- [ ] **Step 4: `llm.js`가 예상 묶음을 쓰게 하기**

머리 주석·import(`estimate`, 쓰지 않게 된 `tMeta` 빼기), `refreshEstimate`(조회 실패 → `estimate.renderError`, 성공 → `estimate.render` — 예전 비고 줄 함수 `setEstimateNotes`는 지운다), `init` 템플릿('대화 모델' 카드에 `estimate.html()`, '그래픽카드 세부' 카드의 예전 비고·근사치 안내·내장 그래픽 안내 줄 지우기)을 고친다(Edit 도구, 위에서 아래 순서).

llm.js — 머리 주석:

바꾸기 전:
```js
//   · 예상 VRAM(스펙 2026-09-10 4차 §3-4) — GPU 카드 슬롯마다 "예상 N / M GB (LLM · TTS · 감정 · ASR)" 줄.
```
바꾼 뒤:
```js
//   · 예상 VRAM(스펙 2026-09-10 4차 §3-4) — 기본 화면 '대화 모델' 카드에 쉬운 말 묶음(llm/estimate.js — "예상 N / M GB — 여유 있음"·
//     부품별 쉬운 이름·"대략적인 값", 스펙 2026-10-13 control-panel-ui §4-1), 고급 '그래픽카드 세부' 카드 슬롯마다 카드별 줄(llm/gpu.js).
```

llm.js — import 줄:

바꾸기 전:
```js
import { settingAttrs } from "../levels.js";
```
바꾼 뒤:
```js
import { settingAttrs } from "../levels.js";
import * as estimate from "./llm/estimate.js";
```

llm.js — import 줄:

바꾸기 전:
```js
import { t, tErr, tMeta, tMsg } from "../i18n.js";
```
바꾼 뒤:
```js
import { t, tErr, tMsg } from "../i18n.js";
```

llm.js — `refreshEstimate` 위 주석:

바꾸기 전:
```js
/** POST /api/llm/vram-estimate를 불러 GPU 카드의 예상 줄과 비고를 갱신한다. 늦게 온 옛 응답은 버린다. */
```
바꾼 뒤:
```js
/** POST /api/llm/vram-estimate를 불러 '대화 모델' 카드의 쉬운 예상 묶음(llm/estimate.js)과 고급 카드의 카드별 줄(llm/gpu.js)을
 *  갱신한다. 늦게 온 옛 응답은 버린다. 조회 자체가 실패하면 카드별 줄은 비우고 쉬운 묶음은 실패 한 줄('▸ 자세히'에 사유). */
```

llm.js — `refreshEstimate`:

바꾸기 전:
```js
    setEstimateNotes([t("예상 VRAM 조회 실패: {0}", tErr(err))]);     // 이미 번역된 문장
```
바꾼 뒤:
```js
    estimate.renderError(err);
```

llm.js — `setEstimateNotes`:

바꾸기 전:
```js
  // 서버 notes는 한국어 문장, notes_i18n은 같은 순서의 {tpl, args}(값이 끼는 문장도 번역) — 없으면 원문으로 번역
  const notes = (data && data.notes) || [];
  const metas = (data && data.notes_i18n) || [];
  setEstimateNotes(notes.map((n, i) => (metas[i] ? tMeta(metas[i]) : t(n))));
}

/** 예상 VRAM 비고 줄(#llm-gpu-est-notes)에 문장들을 가운뎃점으로 이어 넣는다. */
function setEstimateNotes(texts) {
  const el = document.getElementById("llm-gpu-est-notes");
  if (el) el.textContent = texts.join(" · ");
```
바꾼 뒤:
```js
  estimate.render(data);
```

llm.js — `init`:

바꾸기 전:
```js
      ${modelSelect.html()}
```
바꾼 뒤:
```js
      ${modelSelect.html()}
      ${estimate.html()}
```

llm.js — `init`:

바꾸기 전:
```js
      <div id="llm-gpu-slots" ${settingAttrs("GPU_INDEX", "GPU_SPLIT")}></div>
      <div id="llm-gpu-est-notes" class="muted"></div>
      <div class="muted">${t("가중치+KV 캐시 기준 근사치입니다. 드라이버·다른 프로그램 사용분은 포함되지 않습니다.")}</div>
      <div id="llm-gpu-igpu-note" class="num-reason warn" hidden></div>
```
바꾼 뒤:
```js
      <div id="llm-gpu-slots" ${settingAttrs("GPU_INDEX", "GPU_SPLIT")}></div>
```


- [ ] **Step 5: `gpu.js` — 공용 이름·낱말로 슬롯 줄 그리기**

gpu.js — 머리 주석:

바꾸기 전:
```js
// LLM 탭 — GPU 슬롯 렌더·틱 갱신·설정 수집 (tabs/llm.js에서 분리).
```
바꾼 뒤:
```js
// 대화 모델 탭 고급 '그래픽카드 세부' 카드 — GPU 슬롯 렌더·틱 갱신·설정 수집 (tabs/llm.js에서 분리).
```

gpu.js — 머리 주석:

바꾸기 전:
```js
// 다시 조회한다(스펙 2026-09-10 4차 §3-4). 슬롯별 예상 VRAM 줄(renderEstimate)도 이 모듈이 그린다.
```
바꾼 뒤:
```js
// 다시 조회한다(스펙 2026-09-10 4차 §3-4). 슬롯별 예상 VRAM 줄(renderEstimate)도 이 모듈이 그린다 — 부품 이름·수준 낱말은
// 기본 화면 예상 묶음(llm/estimate.js)과 같은 쉬운 말이다.
```

gpu.js — 머리 주석:

바꾸기 전:
```js
//     내장은 기본 체크를 끈다(모델이 내장 쪽으로 절반씩 나뉘지 않게). 내장만 있으면 카드에 API 모드 안내 한 줄
// EN: GPU slot rows for the LLM tab — owns the gpu list state, re-renders rows on list-signature change, keeps
//     selection by gpu_id, collects GPU_INDEX/GPU_SPLIT/GPU_DEVICES and draws the per-slot VRAM estimate. On a first
//     install (no saved GPU layout) integrated GPUs start unchecked when a discrete one exists. Driven by llm.js.
```
바꾼 뒤:
```js
//     내장은 기본 체크를 끈다(모델이 내장 쪽으로 절반씩 나뉘지 않게). 내장만 있으면 기본 화면 예상 묶음에 외부 서비스 권유 한 줄
//     (#llm-gpu-igpu-note — 자리는 llm/estimate.js)
// EN: GPU slot rows for the chat-model tab's advanced graphics-card card — owns the gpu list state, re-renders rows on
//     list-signature change, keeps selection by gpu_id, collects GPU_INDEX/GPU_SPLIT/GPU_DEVICES and draws the per-slot VRAM
//     estimate with the same plain part names as llm/estimate.js. On a first install (no saved GPU layout) integrated GPUs
//     start unchecked when a discrete one exists. Driven by llm.js.
```

gpu.js — import 줄:

바꾸기 전:
```js
import { gpuLabel, listSignature, usageText } from "../../gpu_util.js";
```
바꾼 뒤:
```js
import { gpuLabel, listSignature, usageText } from "../../gpu_util.js";
import { LEVEL_WORDS, PART_KEYS, PART_NAMES, gb } from "./estimate.js";
```

gpu.js — `renderIntegratedNote` 위 주석:

바꾸기 전:
```js
/** 내장 그래픽만 있을 때 GPU 카드에 API 모드 안내 한 줄(#llm-gpu-igpu-note)을 보인다(조사 A8 #9). */
```
바꾼 뒤:
```js
/** 내장 그래픽만 있을 때 기본 화면 예상 묶음에 외부 서비스 권유 한 줄(#llm-gpu-igpu-note — llm/estimate.js)을 보인다(조사 A8 #9). */
```

gpu.js — `renderIntegratedNote`:

바꾸기 전:
```js
    ? t("내장 그래픽만 있습니다 — 대화 모델이 느리거나 메모리가 모자랄 수 있습니다. 이 탭 맨 위의 [API]로 외부 서비스를 쓰는 API 모드를 권합니다.")
```
바꾼 뒤:
```js
    ? t("내장 그래픽만 있습니다 — 대화 모델이 느리거나 메모리가 모자랄 수 있습니다. 이 탭 맨 위에서 외부 서비스(API)를 고르는 것을 권합니다.")
```

gpu.js — `gb`:

바꾸기 전:
```js
// null(조회 실패)이나 행이 없는 슬롯은 줄을 비운다 — 추정은 곁가지라 실패해도 카드를 깨지 않는다.
const EST_LABELS = { llm: "LLM", tts: "TTS", emotion: "감정", asr: "ASR" }; // loc-key — 그릴 때 t()
const EST_KEYS = ["llm", "tts", "emotion", "asr"];

/** MB 값을 소수 1자리 GB 문자열로. */
function gb(mb) { return (Number(mb) / 1024).toFixed(1); }

/** vram-estimate 응답을 슬롯별 예상 줄에 그린다. null이면 줄을 비운다. */
export function renderEstimate(data) {
  const rows = (data && Array.isArray(data.gpus)) ? data.gpus : [];
  const kvUnknown = Boolean(data && data.llm && data.llm.kv === null);
```
바꾼 뒤:
```js
// null(조회 실패)이나 행이 없는 슬롯은 줄을 비운다 — 추정은 곁가지라 실패해도 카드를 깨지 않는다. 부품 이름·수준 낱말은 기본 화면
// 예상 묶음(llm/estimate.js)과 같은 쉬운 말, 대화 내용을 담는 메모리를 못 셌다는 안내는 그 묶음의 서버 비고가 한다.

/** vram-estimate 응답을 슬롯별 예상 줄에 그린다("예상 a / b GB (부품 …) — 낱말"). null이면 줄을 비운다. */
export function renderEstimate(data) {
  const rows = (data && Array.isArray(data.gpus)) ? data.gpus : [];
```

gpu.js — `renderEstimate`:

바꾸기 전:
```js
    for (const key of EST_KEYS) {
      const v = items[key];
      if (v === null || v === undefined) continue;
      parts.push(`${t(EST_LABELS[key])} ${gb(v)}${key === "llm" && kvUnknown ? t("(KV 미상)") : ""}`);
    }
    let text = t("예상 {0} / {1}GB", gb(row.total_mb), gb(row.capacity_mb));
    if (parts.length) text += ` (${parts.join(" · ")})`;
    if (row.level === "over") { el.classList.add("gpu-est-over"); text += " " + t("⚠ 기동 실패 가능성 높음"); }
    else if (row.level === "warn") { el.classList.add("gpu-est-warn"); text += " " + t("⚠ 부족 예상"); }
```
바꾼 뒤:
```js
    for (const key of PART_KEYS) {
      const v = items[key];
      if (v === null || v === undefined) continue;
      parts.push(`${t(PART_NAMES[key])} ${gb(v)}`);
    }
    const level = Object.prototype.hasOwnProperty.call(LEVEL_WORDS, row.level) ? row.level : "ok";
    let text = t("예상 {0} / {1}GB", gb(row.total_mb), gb(row.capacity_mb));
    if (parts.length) text += ` (${parts.join(" · ")})`;
    text += " — " + t(LEVEL_WORDS[level]);
    if (level === "over") el.classList.add("gpu-est-over");
    else if (level === "warn") el.classList.add("gpu-est-warn");
```


- [ ] **Step 6: `model_select.js` — "대화 모델을 고르세요" 안내 항목**

model_select.js — `INVALID_TEXT`:

바꾸기 전:
```js
const INVALID_TEXT = "{0} (필요한 파일이 없어 고를 수 없음)"; // loc-key
```
바꾼 뒤:
```js
const INVALID_TEXT = "{0} (필요한 파일이 없어 고를 수 없음)"; // loc-key
const PICK_TEXT = "대화 모델을 고르세요"; // loc-key
```

model_select.js — `renderModelOptions`:

바꾸기 전:
```js
  sel.disabled = false;
```
바꾼 뒤:
```js
  sel.disabled = false;
  // 아직 고르지 않았을 때 보이는 안내 항목(펼친 목록에는 숨김) — 빈 칸으로 두면 고장처럼 보인다(selectFolder가 고른다)
  const pick = new Option(t(PICK_TEXT), "");
  pick.disabled = true;
  pick.hidden = true;
  sel.add(pick);
```

model_select.js — `selectFolder` 위 주석:

바꾸기 전:
```js
/** 폴더 경로로 option을 골라 선택한다. 없거나 비활성이면 선택 없음(-1). */
```
바꾼 뒤:
```js
/** 폴더 경로로 option을 골라 선택한다. 없거나 비활성이면 선택 없음 — "대화 모델을 고르세요" 안내 항목(값 ""). */
```

model_select.js — `selectFolder`:

바꾸기 전:
```js
  else if (!sel.disabled) sel.selectedIndex = -1;   // 아무것도 고르지 않은 상태(폴백은 collect가 처리)
```
바꾼 뒤:
```js
  else if (!sel.disabled) sel.value = "";   // 아무것도 고르지 않은 상태(폴백은 collect가 처리)
```


- [ ] **Step 7: 모양(CSS)**

`OpenMascotAI_Server/Ui/web/css/style.css` 끝에 덧붙인다(Edit 도구 — 파일 마지막 줄 뒤).

style.css 끝에 덧붙인다:

```css

/* ── 탭별 기본 화면 5a(대화 모델·목소리·듣기, 스펙 2026-10-13 control-panel-ui §4) ─────────────────────────── */
/* 대화 모델 카드의 그래픽카드 메모리 예상(tabs/llm/estimate.js) — 제목 칸 + 카드별 줄, 아래에 부품 합계·서버 비고 */
.est { margin-top: 10px; padding-top: 8px; border-top: 1px solid var(--border); }
.est-head { align-items: baseline; flex-wrap: nowrap; }
.est-title { flex: 0 0 auto; color: var(--muted); }
.est-lines > div + div { margin-top: 2px; }
.est-sub { margin-top: 4px; font-size: 12px; }
.est-sub:empty { display: none; }
.est-ok { color: var(--ok); }
```


- [ ] **Step 8: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5a_task2.json`을 Write 도구로 만든다(`{"한국어": "영어"}` 모양).

```json
{
  "그래픽카드를 찾지 못해 예상할 수 없습니다": "No graphics card found, so there's no estimate",
  "내장 그래픽만 있습니다 — 대화 모델이 느리거나 메모리가 모자랄 수 있습니다. 이 탭 맨 위에서 외부 서비스(API)를 고르는 것을 권합니다.": "Only integrated graphics found - the chat model may be slow or run out of memory. We recommend choosing the external service (API) at the top of this tab.",
  "대략적인 값이며 다른 프로그램이 쓰는 메모리는 빠져 있습니다.": "Approximate; memory used by other programs isn't included.",
  "대화 모델을 고르세요": "Choose a chat model",
  "부족할 수 있음": "may not be enough",
  "아직 그래픽카드 메모리를 쓰는 부품이 없습니다": "Nothing uses graphics memory yet",
  "여유 있음": "enough room",
  "예상을 계산하지 못했습니다": "Couldn't work out the estimate",
  "켜지지 않을 가능성이 높음": "likely won't start"
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 9: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — `121 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): Node ESM 문법 검사 — `tabs/llm/estimate.js`·`tabs/llm.js`·`tabs/llm/gpu.js`·`tabs/llm/model_select.js`.

- [ ] **Step 10: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/llm/estimate.js OpenMascotAI_Server/Ui/web/js/tabs/llm.js OpenMascotAI_Server/Ui/web/js/tabs/llm/gpu.js OpenMascotAI_Server/Ui/web/js/tabs/llm/model_select.js OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 대화 모델 카드의 그래픽카드 메모리 예상을 쉬운 말로(tabs/llm/estimate.js) — 카드별 줄·부품 이름·여유 낱말·대략값 안내, 고를 모델 안내 항목

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 3: 바로 가기가 그 설정 칸까지 — 칸으로 옮겨 강조·초점, 칸이 없으면 탭 첫 제목에 초점(`goto.js`)

홈 '문제' 카드·'처음 설정'의 바로 가기(`goto.js` `goTab`)는 지금 탭만 연다 — 고급 칸 진단(예: 분할 방식)이면 '고급 설정 보기'까지 켜지만 그 칸이 어디 있는지는 사용자가 찾아야 하고, 초점은 누른 버튼이 사라진 뒤 `body`로 떨어진다(키보드·화면 낭독기 사용자가 길을 잃는다 — 홈 단계 품질 검토). Task 1의 칸 표시(`data-setting`)로 칸을 찾아 옮긴다: 접힌 `<details>`는 열고(Task 7의 '▸ 캐릭터 목소리 바꾸기' 같은 곳), 같은 키의 칸이 여럿이면(이 컴퓨터·외부 서비스 화면의 샘플링 칸) 지금 보이는 것, 화면 가운데로 굴려 2.4초 강조(`.setting-flash`)하고 칸의 첫 입력 요소(꺼져 있으면 칸 자체)에 초점. 키가 없거나 칸을 못 찾으면 그 탭의 보이는 첫 제목에 `tabindex="-1"`로 초점을 주고 탭 맨 위를 보인다. 서버가 준 키는 모양(`/^[A-Z][A-Z0-9_]*$/`)을 본 뒤에만 선택자에 넣는다.

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/goto.js` (머리 주석, `revealSetting`·`focusTab`과 도우미, `goTab`)
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (`oma:go-tab` 처리 주석)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (`.setting-flash` — 끝에 덧붙이기)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구). 서버 진단이 가리키는 고급 칸(`failure_diagnosis.py`의 `tab_action("탭", "키")`)마다 그 탭 모듈에 칸 표시가 있는지도 본다 — 표시가 없으면 칸까지 옮기지 못한다.

test_web_ui_static.py 끝에 덧붙인다:

```python


def _tab_of_module(rel):
    """웹 모듈 → 그 화면이 있는 사이드바 탭(대화 모델 = tabs/llm.js·tabs/llm/*, 목소리·듣기 = tabs/ttsfilter*·tabs/asr.js)."""
    if rel.startswith("tabs/llm"):
        return "llm"
    if rel.startswith(("tabs/ttsfilter", "tabs/asr")):
        return "ttsfilter"
    return rel


def test_goto_reveals_the_setting_field_and_moves_focus():
    """바로 가기(js/goto.js — 공통 설계 2026-10-13 user-centered-ui §4-4, 스펙 control-panel-ui §4 공통): 고급 칸 키가 있으면 main.js가
    '고급 설정 보기'를 켜고 탭을 연 뒤 그 칸(levels.js settingAttrs 표시 data-setting)으로 옮긴다 — 접힌 <details>는 열고, 같은 키의 칸이
    여럿이면 지금 보이는 것, 화면 가운데로 굴려 잠깐 강조(.setting-flash)하고 칸의 입력 요소에 초점. 키가 없거나 칸을 못 찾으면 그 탭의
    첫 제목에 tabindex="-1"로 초점 — 키보드·화면 낭독기 사용자가 body에 떨어지지 않게(홈 단계 품질 검토). 서버 진단이 가리키는 고급
    칸(failure_diagnosis tab_action의 key)은 그 탭 모듈에 칸 표시가 있어야 옮겨 갈 수 있다."""
    goto = _read("goto.js")
    reveal = _fn_body(goto, "export function revealSetting(")
    for needle in ("validKey(key)", '[data-setting~="${key}"]', 'el.closest("details")', "d.open = true", "el.getClientRects().length",
                   'el.scrollIntoView({ block: "center" })', "flash(el)", "focusQuietly(", "el.querySelector(FOCUSABLE)"):
        assert needle in reveal, f"goto.js revealSetting: {needle} 누락"
    assert "/^[A-Z][A-Z0-9_]*$/" in _fn_body(goto, "function validKey("), "서버가 준 키는 모양을 본 뒤에 선택자에 넣는다"
    assert ":not(:disabled)" in goto, "꺼진 칸(부모 fieldset이 꺼진 것 포함)에는 초점을 주지 않는다"
    quiet = _fn_body(goto, "function focusQuietly(")
    assert 'el.setAttribute("tabindex", "-1")' in quiet and "preventScroll: true" in quiet
    assert '"setting-flash"' in _fn_body(goto, "function flash(") and "clearTimeout(flashTimers.get(el))" in goto
    focus_tab = _fn_body(goto, "function focusTab(")
    assert 'querySelectorAll("h2, h3")' in focus_tab and "focusQuietly(heading || section)" in focus_tab
    go = _fn_body(goto, "export function goTab(")
    assert "if (detail.handled && !(key && revealSetting(tab, key))) focusTab(tab);" in go
    assert go.index('new CustomEvent("oma:go-tab"') < go.index("revealSetting(tab, key)"), "탭이 열리고 고급이 켜진 뒤에 옮긴다"
    assert ".setting-flash" in _read_css("style.css")
    src = _read_core(os.path.join("runtime", "failure_diagnosis.py"))
    pairs = set(re.findall(r'tab_action\("([a-z]+)", "([A-Z][A-Z0-9_]*)"\)', src))
    assert pairs, "failure_diagnosis.py에서 고급 칸 바로 가기를 못 찾음 — 정규식 확인"
    marked = {(_tab_of_module(rel), key) for rel, groups in _setting_marks().items() for keys in groups for key in keys}
    for tab, key in sorted(pairs):
        assert (tab, key) in marked, f"진단 바로 가기 {tab}/{key}: 그 탭에 칸 표시(settingAttrs)가 없어 칸까지 옮겨 가지 못한다"
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -k "goto_reveals" -q -p no:cacheprovider`
Expected: FAIL — `1 failed, 121 deselected`(`revealSetting`이 없다)

- [ ] **Step 3: `goto.js` — 칸까지 옮기기와 초점**

머리 주석, 초점 받을 요소·강조 시간(`GO_LABELS` 아래)과 키 모양 검사·`revealSetting`·`focusTab`(`validTab` 뒤에 새로), `goTab` 위 주석과 본문(탭을 연 뒤 칸 또는 제목으로)을 고친다(Edit 도구, 위에서 아래 순서).

goto.js — 머리 주석:

바꾸기 전:
```js
// 칸(key)까지 옮기는 것은 탭에 고급 칸 표시(data-level)가 생기는 탭별 기본 화면 단계에서 한다 — 지금은 그 탭까지.
// 부르는 곳: tabs/monitoring.js(DB 카드·상태 카드 대화 모델 이유 줄의 [대화 모델로 가기]), tabs/monitoring/setup_card.js
// ('처음 설정'), tabs/monitoring/problem_card.js('문제' 카드), tabs/monitoring/status_card.js(그 이유 줄 버튼 이름 — goLabel),
// tabs/monitoring/resources.js(요금 줄의 단가 안내 — needsAdvanced). 탭 모듈을 import하지 않는다.
// EN: Jump to another tab from a tab module — dispatches oma:go-tab for main.js, which turns "Show advanced" on first when the
//     target tab or setting is advanced; also names the jump button ("Go to …", plus a note when it turns "Show advanced" on).
```
바꾼 뒤:
```js
// 탭이 열리면 key가 있을 때 그 칸까지 옮긴다(revealSetting — levels.js settingAttrs가 단 data-setting 표시로 칸을 찾아 화면 가운데로,
// 잠깐 강조, 칸의 입력 요소에 초점). key가 없거나 칸을 못 찾으면 그 탭의 첫 제목에 초점을 준다(tabindex="-1" — 키보드·화면 낭독기
// 사용자가 body에 떨어지지 않게, 홈 단계 품질 검토).
// 부르는 곳: tabs/monitoring.js(DB 카드·상태 카드 대화 모델 이유 줄의 [대화 모델로 가기]), tabs/monitoring/setup_card.js
// ('처음 설정'), tabs/monitoring/problem_card.js('문제' 카드), tabs/monitoring/status_card.js(그 이유 줄 버튼 이름 — goLabel),
// tabs/monitoring/resources.js(요금 줄의 단가 안내 — needsAdvanced). 탭 모듈을 import하지 않는다.
// EN: Jump to another tab from a tab module — dispatches oma:go-tab for main.js, which turns "Show advanced" on first when the
//     target tab or setting is advanced; then scrolls to the setting's field (data-setting marker), flashes it and focuses its
//     first control, or focuses the tab's first heading. Also names the jump button ("Go to …", plus a note when it turns
//     "Show advanced" on).
```

goto.js — `validTab`:

바꾸기 전:
```js
/** 사이드바 탭 id 모양인가(서버가 준 action.target을 선택자에 넣기 전에 본다). */
function validTab(tab) {
  return typeof tab === "string" && /^[a-z0-9_]+$/.test(tab);
```
바꾼 뒤:
```js
// 칸에서 초점을 받을 요소 — 꺼진 것(부모 fieldset이 꺼져도 :disabled)은 건너뛴다
const FOCUSABLE = 'input:not(:disabled):not([type="hidden"]), select:not(:disabled), textarea:not(:disabled), button:not(:disabled)';
const FLASH_MS = 2400;                 // 옮겨 온 칸의 강조(.setting-flash)를 두는 시간
const flashTimers = new WeakMap();     // 칸 → 강조를 거둘 타이머(같은 칸으로 다시 오면 새로 잰다)

/** 사이드바 탭 id 모양인가(서버가 준 action.target을 선택자에 넣기 전에 본다). */
function validTab(tab) {
  return typeof tab === "string" && /^[a-z0-9_]+$/.test(tab);
}

/** 설정 키 모양인가(서버가 준 action.key를 선택자에 넣기 전에 본다). */
function validKey(key) {
  return typeof key === "string" && /^[A-Z][A-Z0-9_]*$/.test(key);
}

/** 요소에 화면을 굴리지 않고 초점을 준다 — 원래 초점을 받지 못하는 요소면 tabindex="-1"을 단다. */
function focusQuietly(el) {
  if (!el.matches(FOCUSABLE) && !el.hasAttribute("tabindex")) el.setAttribute("tabindex", "-1");
  el.focus({ preventScroll: true });
}

/** 옮겨 온 칸을 잠깐 강조한다(.setting-flash — style.css). */
function flash(el) {
  clearTimeout(flashTimers.get(el));
  el.classList.add("setting-flash");
  flashTimers.set(el, setTimeout(() => el.classList.remove("setting-flash"), FLASH_MS));
}

/**
 * tab 구역 안에서 설정 키 key의 칸(levels.js settingAttrs 표시 data-setting)으로 옮긴다 — 접힌 <details>는 열고, 화면 가운데로 굴려
 * 잠깐 강조한 뒤 칸의 첫 입력 요소(없으면 칸 자체)에 초점을 준다. 같은 키의 칸이 여럿이면(이 컴퓨터·외부 서비스 화면) 지금 보이는 첫
 * 칸. 옮겼으면 true. '고급 설정 보기'는 main.js(oma:go-tab)가 먼저 켠다 — 꺼진 채 부르면 고급 칸은 보이지 않아 false.
 */
export function revealSetting(tab, key) {
  if (!validTab(tab) || !validKey(key)) return false;
  const section = document.getElementById(`tab-${tab}`);
  if (!section) return false;
  for (const el of section.querySelectorAll(`[data-setting~="${key}"]`)) {
    for (let d = el.closest("details"); d; d = d.parentElement && d.parentElement.closest("details")) d.open = true;
    if (!el.getClientRects().length) continue;      // 지금 화면이 아닌 쪽(숨은 화면·꺼진 고급) — 다음 후보
    el.scrollIntoView({ block: "center" });
    flash(el);
    focusQuietly(el.matches(FOCUSABLE) ? el : (el.querySelector(FOCUSABLE) || el));
    return true;
  }
  return false;
}

/** 탭으로 옮긴 뒤의 초점 — 그 탭의 보이는 첫 제목(없으면 탭 구역)에 tabindex="-1"로 주고 탭 맨 위를 보인다. */
function focusTab(tab) {
  const section = document.getElementById(`tab-${tab}`);
  if (!section) return;
  const heading = Array.from(section.querySelectorAll("h2, h3")).find((h) => h.getClientRects().length > 0);
  focusQuietly(heading || section);
  section.scrollIntoView({ block: "start" });
```

goto.js — `goTab` 위 주석:

바꾸기 전:
```js
/** tab으로 옮겨 달라고 main.js에 요청한다(oma:go-tab). 열었으면 true — main.js가 detail.handled를 채운다. */
```
바꾼 뒤:
```js
/** tab으로 옮겨 달라고 main.js에 요청한다(oma:go-tab — 고급이 필요하면 '고급 설정 보기'도 켠다). 열렸으면 key의 칸까지 옮기고, 키가
 *  없거나 칸을 못 찾으면 그 탭의 첫 제목에 초점을 준다. 열었으면 true — main.js가 detail.handled를 채운다(이벤트는 동기로 돈다). */
```

goto.js — `goTab`:

바꾸기 전:
```js
  window.dispatchEvent(new CustomEvent("oma:go-tab", { detail }));
```
바꾼 뒤:
```js
  window.dispatchEvent(new CustomEvent("oma:go-tab", { detail }));
  if (detail.handled && !(key && revealSetting(tab, key))) focusTab(tab);
```


- [ ] **Step 4: `main.js` 주석**

main.js — `oma:go-tab` 처리 위 주석:

바꾸기 전:
```js
// 않는다). 칸(detail.key)까지 옮기는 것은 탭별 기본 화면 단계 — 지금은 그 탭을 연다. 열었는지를 detail.handled로 돌려준다.
```
바꾼 뒤:
```js
// 않는다). 열었는지를 detail.handled로 돌려준다 — 칸(detail.key)까지 옮기기와 초점은 이 처리가 끝난 뒤 goto.js가 한다(revealSetting).
```


- [ ] **Step 5: 강조 모양(CSS)**

`OpenMascotAI_Server/Ui/web/css/style.css` 끝에 덧붙인다(Edit 도구).

style.css 끝에 덧붙인다:

```css
/* 바로 가기로 옮겨 온 설정 칸(js/goto.js revealSetting) — 잠깐 파란 테두리 */
.setting-flash { outline: 2px solid var(--accent); outline-offset: 3px; border-radius: var(--radius-sm); }
```


- [ ] **Step 6: 테스트가 통과하는지 확인**

새 문구가 없다 — 번역 표는 그대로다(`$PY scripts/i18n/i18n_scan.py missing web`이 `[]`인지만 본다).

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — `122 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): Node ESM 문법 검사 — `goto.js`·`main.js`. 브라우저 확인은 Task 10에서 한다(고급 칸 진단의 [… 가기] → '고급 설정 보기'가 켜지고 그 칸에 초점·강조, 탭만 가리키는 바로 가기 → 그 탭 첫 제목에 초점).

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/goto.js OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 바로 가기가 그 설정 칸까지 — 접힌 칸 열기·화면 가운데·잠깐 강조·입력 요소에 초점, 칸이 없으면 탭 첫 제목에 초점(키보드·화면 낭독기)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 4: 받은 캐릭터 말투(LoRA)는 캐릭터 이름으로 — 등록부 `character`·`file`, 공용 도우미 `lora_names.js`

캐릭터 말투(LoRA) 드롭다운과 홈 정보 줄은 지금 파일 이름(`lucia-gemma4_31b.lora.gguf`, 홈은 `.lora.gguf`를 뺀 `lucia-gemma4_31b`)을 보인다. 스펙 §4-1·§8대로 다운로드 탭에서 받은 파일은 캐릭터 이름("루시아")으로, 직접 넣은 파일은 확장자를 뺀 파일 이름으로, 원래 파일 이름은 풍선 도움말로 보인다. 받은 파일의 규칙 이름과 캐릭터 이름은 다운로드 등록부가 안다 — 서버 `registry.lora_items_payload`(`GET /api/state`의 `lora_items`)에 읽기 전용 두 칸 `character`(캐릭터 이름)·`file`(받으면 저장되는 규칙 이름)을 싣고, 새 웹 도우미 `js/lora_names.js`(`setLoraItems`·`loraLabel`·`loraFileName`)를 대화 모델 탭과 홈이 같이 쓴다. `main.js`가 탭을 그리기 전에 등록부를 넘긴다(탭 모듈끼리는 import하지 않는다).

**Files:**
- Modify: `OpenMascotAI_Server/Core/manager/registry.py` (`lora_items_payload` — `character`·`file`)
- Create: `OpenMascotAI_Server/Ui/web/js/lora_names.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (import, `boot`에서 `setLoraItems`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/model_select.js` (머리 주석·import, `renderLoraOptions` 항목 이름·풍선 도움말)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js` (import, `loraName` 지우고 `loraLabel`)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`, `OpenMascotAI_Server/tests/runtime/test_model_registrys.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/runtime/test_model_registrys.py`(Edit 도구) — 등록부 응답의 키 묶음에 두 칸을 더하고 값을 본다:

test_model_registrys.py — `test_lora_items_payload_has_title_and_tooltip_from_rule`:

바꾸기 전:
```python
    assert set(payload[0]) == {"key", "title", "title_i18n", "tooltip", "tooltip_i18n"}
```
바꾼 뒤:
```python
    assert set(payload[0]) == {"key", "title", "title_i18n", "tooltip", "tooltip_i18n", "character", "file"}
    # 받은 파일을 캐릭터 이름으로 보이는 재료(웹 js/lora_names.js — 스펙 2026-10-13 control-panel-ui §4-1·§8): 규칙 이름과 캐릭터 이름
    assert (payload[0]["character"], payload[0]["file"]) == ("루시아", "lucia-gemma4_e2b.lora.gguf")
    assert (last["character"], last["file"]) == ("히요리", "hiyori-gemma4_31b.lora.gguf")
    assert all(p["file"] == lora_filename(p["key"].split("_", 2)[1], p["key"].split("_", 2)[2]) for p in payload)
```


`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구):

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_character_style_names_come_from_the_download_registry():
    """캐릭터 말투(LoRA) 이름(스펙 2026-10-13 control-panel-ui §4-1·§8) — 다운로드 탭에서 받은 파일(등록부 규칙 이름 — /api/state.lora_items의
    file)은 캐릭터 이름(character), 직접 넣은 파일은 확장자(.lora.gguf)를 뺀 파일 이름, 없음은 "없음 (원래 말투)". 원래 파일 이름은 풍선
    도움말. 대화 모델 탭 드롭다운과 홈 정보 줄이 같은 도우미(js/lora_names.js)를 쓰고, main.js가 탭을 그리기 전에 등록부를 넘긴다."""
    names = _read("lora_names.js")
    for needle in ("export function setLoraItems(", "export function loraLabel(", "export function loraFileName(",
                   "item.file.toLowerCase()", "item.character", "byFile.get(file.toLowerCase())",
                   '.replace(/\\.lora\\.gguf$/i, "")'):
        assert needle in names, f"lora_names.js: {needle} 누락"
    assert "import " not in names, "lora_names.js는 아무것도 import하지 않는다"
    main = _read("main.js")
    boot = main[main.index("async function boot()"):]
    assert 'import { setLoraItems } from "./lora_names.js";' in main
    assert boot.index("setLoraItems(state.lora_items);") < boot.index("mod.init(state)"), "탭이 그리기 전에 넘긴다"
    lora = _fn_body(_read("tabs/llm/model_select.js"), "function renderLoraOptions(")
    assert "new Option(loraLabel(l.path) || l.name, l.path)" in lora and "opt.title = l.name;" in lora
    mon = _read("tabs/monitoring.js")
    assert "savedCfg.lora = loraLabel(c.LORA_PATH)" in mon and "function loraName(" not in mon, "홈 정보 줄도 같은 이름"
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/runtime/test_model_registrys.py -k "character_style_names or lora_items_payload_has_title" -q -p no:cacheprovider`
Expected: FAIL — `2 failed, 140 deselected`(`lora_names.js`가 없다, 등록부 응답에 `character`·`file`이 없다)

- [ ] **Step 3: 서버 등록부 두 칸**

`OpenMascotAI_Server/Core/manager/registry.py`(Edit 도구):

registry.py — `lora_items_payload`:

바꾸기 전:
```python
    (JS에 파일명 규칙을 중복 기재하지 않는다). 순서는 build_lora_items와 같다."""
```
바꾼 뒤:
```python
    (JS에 파일명 규칙을 중복 기재하지 않는다). 순서는 build_lora_items와 같다.
    character(캐릭터 이름 — 번역하지 않는 값)·file(받으면 저장되는 규칙 이름)은 읽기 전용 덧붙임 — 대화 모델 탭의 캐릭터 말투(LoRA)
    드롭다운과 홈 정보 줄이 받은 파일을 캐릭터 이름으로 보인다(웹 js/lora_names.js, 스펙 2026-10-13 control-panel-ui §4-1·§8)."""
```

registry.py — `lora_items_payload`:

바꾸기 전:
```python
                        size_key, item.files[0], repo, ui_text("{캐릭터}-{모델키 소문자}.lora.gguf")),
```
바꾼 뒤:
```python
                        size_key, item.files[0], repo, ui_text("{캐릭터}-{모델키 소문자}.lora.gguf")),
            "character": label,
            "file": item.files[0],
```


- [ ] **Step 4: `lora_names.js` 만들기**

`OpenMascotAI_Server/Ui/web/js/lora_names.js`를 Write 도구로 만든다. 아무것도 import하지 않는다(main.js·탭 모듈·홈이 같이 쓴다).

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/lora_names.js
// 캐릭터 말투(LoRA) 표시 이름(스펙 2026-10-13 control-panel-ui §4-1·§8) — 다운로드 탭에서 받은 파일(다운로드 등록부 규칙 이름
// {캐릭터}-{모델키 소문자}.lora.gguf — /api/state.lora_items의 file)은 캐릭터 이름(같은 항목의 character — 예: 루시아), 직접 넣은 파일은
// 확장자(.lora.gguf)를 뺀 파일 이름. 원래 파일 이름은 부르는 쪽이 풍선 도움말로 보인다. 캐릭터 이름은 값이라 번역하지 않는다.
// 부르는 곳: main.js(boot — setLoraItems), tabs/llm/model_select.js(캐릭터 말투 드롭다운), tabs/monitoring.js(홈 정보 줄).
// 아무것도 import하지 않는다.
// EN: Display names for character-style (LoRA) files — the character name for files saved by the Downloads tab (matched by the
//     registry's file name from /api/state.lora_items), otherwise the file name without .lora.gguf.
// ──────────────────────────────────────────────────────────────────────────────
let byFile = new Map();   // 받은 파일 이름(소문자) → 캐릭터 이름

/** 다운로드 등록부 항목(/api/state.lora_items — {file, character, …})을 받는다. 부팅 때 한 번(main.js). 옛 서버의 항목에는 둘이 없다. */
export function setLoraItems(items) {
  byFile = new Map();
  for (const item of Array.isArray(items) ? items : []) {
    if (item && typeof item.file === "string" && typeof item.character === "string" && item.character) {
      byFile.set(item.file.toLowerCase(), item.character);
    }
  }
}

/** 경로의 파일 이름(슬래시·역슬래시 모두 구분자로 본다). */
export function loraFileName(path) {
  return String(path || "").split("\\").join("/").split("/").pop() || "";
}

/** 캐릭터 말투(LoRA) 경로 → 표시 이름 — 받은 파일이면 캐릭터 이름, 아니면 .lora.gguf(없으면 .gguf)를 뺀 파일 이름. 비면 ""(없음). */
export function loraLabel(path) {
  const file = loraFileName(path);
  if (!file) return "";
  return byFile.get(file.toLowerCase()) || file.replace(/\.lora\.gguf$/i, "").replace(/\.gguf$/i, "");
}
```


- [ ] **Step 5: `main.js`가 탭을 그리기 전에 등록부를 넘기기**

main.js — import 줄:

바꾸기 전:
```js
import * as view from "./view.js";
```
바꾼 뒤:
```js
import * as view from "./view.js";
import { setLoraItems } from "./lora_names.js";
```

main.js — `boot`:

바꾸기 전:
```js
  }
  for (const [name, mod] of Object.entries(tabs)) {
```
바꾼 뒤:
```js
  }
  setLoraItems(state.lora_items);   // 받은 캐릭터 말투(LoRA)의 캐릭터 이름(다운로드 등록부) — 탭이 그리기 전에(대화 모델 탭·홈 정보 줄)
  for (const [name, mod] of Object.entries(tabs)) {
```


- [ ] **Step 6: 드롭다운 항목 이름**

`OpenMascotAI_Server/Ui/web/js/tabs/llm/model_select.js`(Edit 도구):

model_select.js — 머리 주석:

바꾸기 전:
```js
//   · 캐릭터 말투(LoRA) 드롭다운: 선택한 폴더 안의 *lora*.gguf + "없음 (원래 말투)"(= 순정, LORA_PATH 빈 값). 두 드롭다운의 항목 글은
```
바꾼 뒤:
```js
//   · 캐릭터 말투(LoRA) 드롭다운: 선택한 폴더 안의 *lora*.gguf + "없음 (원래 말투)"(= 순정, LORA_PATH 빈 값). 다운로드 탭에서 받은
//     파일은 캐릭터 이름, 직접 넣은 파일은 확장자를 뺀 이름(js/lora_names.js), 원래 파일 이름은 풍선 도움말. 두 드롭다운의 항목 글은
```

model_select.js — import 줄:

바꾸기 전:
```js
import { settingAttrs } from "../../levels.js";
```
바꾼 뒤:
```js
import { settingAttrs } from "../../levels.js";
import { loraLabel } from "../../lora_names.js";
```

model_select.js — `renderLoraOptions`:

바꾸기 전:
```js
  for (const l of (entry && entry.loras) || []) sel.add(new Option(l.name, l.path));
```
바꾼 뒤:
```js
  for (const l of (entry && entry.loras) || []) {
    // 받은 것은 캐릭터 이름, 직접 넣은 것은 확장자를 뺀 파일 이름(js/lora_names.js) — 원래 파일 이름은 풍선 도움말
    const opt = new Option(loraLabel(l.path) || l.name, l.path);
    opt.title = l.name;
    sel.add(opt);
  }
```


- [ ] **Step 7: 홈 정보 줄도 같은 이름**

`OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js`(Edit 도구 — 아래 '바꾸기 전'의 `split("\\")`는 파일에 있는 그대로 역슬래시 두 개다):

monitoring.js — import 줄:

바꾸기 전:
```js
import { goLabel, goTab } from "../goto.js";
```
바꾼 뒤:
```js
import { goLabel, goTab } from "../goto.js";
import { loraLabel } from "../lora_names.js";
```

monitoring.js — `loraName`:

바꾸기 전:
```js

/** 캐릭터 말투(LoRA) 파일 경로 → 표시 이름(파일 이름에서 .lora.gguf·.gguf를 뺀다). 비면 ""(없음). 다운로드 목록의 캐릭터 이름으로
 *  바꿔 보이는 것은 대화 모델 탭 단계(스펙 §4-1)에서 함께 한다. */
function loraName(path) {
  const file = String(path || "").split("\\").join("/").split("/").pop() || "";
  return file.replace(/\.lora\.gguf$/i, "").replace(/\.gguf$/i, "");
}

// ── 저장된 설정(읽기만 한다) ─────────────────────────────────────────────────
```
바꾼 뒤:
```js

// ── 저장된 설정(읽기만 한다) ─────────────────────────────────────────────────
```

monitoring.js — `rememberConfig`:

바꾸기 전:
```js
  if (has("LORA_PATH")) savedCfg.lora = loraName(c.LORA_PATH);
```
바꾼 뒤:
```js
  if (has("LORA_PATH")) savedCfg.lora = loraLabel(c.LORA_PATH);   // 받은 것은 캐릭터 이름, 직접 넣은 것은 확장자를 뺀 이름
```


- [ ] **Step 8: 테스트가 통과하는지 확인**

새 문구가 없다 — 번역 표는 그대로다.

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — `123 passed`

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/runtime/test_model_registrys.py tests/manager/test_registry.py -q -p no:cacheprovider`
Expected: PASS

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): Node ESM 문법 검사 — `lora_names.js`·`main.js`·`tabs/llm/model_select.js`·`tabs/monitoring.js`.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Core/manager/registry.py OpenMascotAI_Server/Ui/web/js/lora_names.js OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/js/tabs/llm/model_select.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js OpenMascotAI_Server/tests/manager/test_web_ui_static.py OpenMascotAI_Server/tests/runtime/test_model_registrys.py
git commit -m "feat(web): 받은 캐릭터 말투(LoRA)는 캐릭터 이름으로 — 등록부 lora_items에 character·file, 대화 모델 탭 드롭다운·홈 정보 줄이 같은 도우미(lora_names.js)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 5: 맨 위 카드·'대화 기능' 카드·전환 안내를 쉬운 말로 — 이 컴퓨터 (그래픽카드) / 외부 서비스 (API)

맨 위 카드의 두 버튼은 지금 [로컬]/[API]이고 설명은 버튼 묶음의 풍선 도움말("로컬: 이 PC의 llama-server…")에만 있다. 스펙 §4-1대로 버튼을 [이 컴퓨터 (그래픽카드)]·[외부 서비스 (API)]로, 카드 아래 한 줄 설명("이 컴퓨터: 대화가 밖으로 나가지 않습니다. 외부 서비스: … (쓴 만큼 요금).")을 둔다. 저사양·원래대로의 풍선 도움말·확인창·결과 안내는 용어 사전 이름(목소리·감정 분석·음성 인식·그래픽카드)으로, 영어의 "Low VRAM"은 "Low spec"으로 바꾼다. '대화 기능' 카드의 웹 검색은 기본값이 켜짐이라 "캐릭터가 모르는 것을 인터넷에서 찾아봅니다 — 검색어는 인터넷으로 나갑니다"를 적고 칸 표시를 단다. 전환 확인창·안내(`main.js`)와 외부 서비스로 바꾸는 중 안내 카드(`api_view.js` — Task 6이 카드 전체를 다시 짠다)·적용을 막은 칸의 화면 이름(`llm.js`)의 옛 이름(LLM 탭·로컬·이 PC·TTS·감정분석·음성인식·클라이언트·[API]·연결 테스트)도 새 이름으로. 동작은 그대로다(저장 방식은 스펙 §5-2 — 다음 단계).

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js` (머리 주석, `cardHtml`, 저사양·원래대로 확인창·안내, 미적용 표시 주석)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/web_search.js` (머리 주석·import, `cardHtml`)
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (전환 확인창·안내 문구)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm.js` (주석, 적용을 막은 칸의 화면 이름, CPU 스레드 사유 문구)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js` (외부 서비스로 바꾸는 중 안내 카드·[연결 확인] 이름)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구 — '저사양' 영어도 바꾼다)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py`(Edit 도구). 바뀐 문구를 고정하던 기존 테스트 넷(`test_api_mode_final_review_ui_contracts`·`test_phase4_low_vram_preset_contracts`·`test_low_vram_restore_contracts`·`test_basic_view_results_reach_the_sidebar_notice`)을 새 문구로 맞추고, 끝에 새 계약(문구 검사 도우미 `_t_literals`와 함께)을 덧붙인다.

test_web_ui_static.py — `test_api_mode_final_review_ui_contracts`:

바꾸기 전:
```python
    # 모델 ID가 빈 첫 전환은 확인창 없이 LLM 탭 안내로 간다(보고서 U6) — 확인창은 정해 둔 모델을 알려 준다
    assert "LLM 탭에서 모델 ID를 먼저 골라야 합니다" not in main
    assert 't("LLM 탭에 정해 둔 모델 {0}(으)로 전환합니다.", llm.apiModelId())' in main
```
바꾼 뒤:
```python
    # 모델 ID가 빈 첫 전환은 확인창 없이 대화 모델 탭 안내로 간다(보고서 U6) — 확인창은 정해 둔 모델을 알려 준다
    assert "LLM 탭에서 모델 ID를 먼저 골라야 합니다" not in main
    assert 't("대화 모델 탭에서 고른 모델 {0}(으)로 바꿉니다.", llm.apiModelId())' in main
```

test_web_ui_static.py — `test_phase4_low_vram_preset_contracts`:

바꾸기 전:
```python
    assert "이미 저사양 설정입니다 (TTS CPU 또는 끄기 · 감정분석 CPU · 음성인식 끄기)" in pm
    assert "TTS→CPU, 감정분석→CPU, 음성인식 끄기로 바꿉니다(TTS가 꺼져 있으면 그대로)" in pm
    assert 'title="${t("TTS를 CPU로(꺼져 있으면 그대로), 감정분석을 CPU로, 음성인식을 끕니다.' in pm
```
바꾼 뒤:
```python
    assert "이미 저사양 설정입니다 (목소리 CPU 또는 꺼짐 · 감정 분석 CPU · 음성 인식 꺼짐)" in pm
    assert "목소리와 감정 분석을 CPU로 바꾸고 음성 인식을 끕니다(목소리가 꺼져 있으면 그대로)" in pm
    assert 'title="${t("목소리와 감정 분석을 CPU로 바꾸고(목소리가 꺼져 있으면 그대로) 음성 인식을 꺼서 그래픽카드 메모리를 비웁니다.' in pm
```

test_web_ui_static.py — `test_low_vram_restore_contracts`:

바꾸기 전:
```python
    assert 'title="${t("저사양을 누르기 전 설정으로 되돌립니다(기억된 값이 없으면 TTS GPU·감정분석 GPU·음성인식 켜기). 설정 적용을 눌러야 반영됩니다.")}"' in mon
```
바꾼 뒤:
```python
    assert 'title="${t("저사양을 누르기 전 설정으로 되돌립니다(기억된 값이 없으면 목소리·감정 분석은 그래픽카드, 음성 인식은 켜기). [설정 적용]을 눌러야 반영됩니다.")}"' in mon
```

test_web_ui_static.py — `test_low_vram_restore_contracts`:

바꾸기 전:
```python
    assert "TTS·감정분석·음성인식을 저사양 이전 설정으로 되돌립니다(기억된 값이 없으면 GPU 기본값). 설정 적용을 누르면 반영됩니다. 계속할까요?" in handler
    assert "원래 설정으로 되돌렸습니다 — 설정 적용을 누르면 반영됩니다" in handler
```
바꾼 뒤:
```python
    assert "목소리·감정 분석·음성 인식을 저사양 이전 설정으로 되돌립니다(기억된 값이 없으면 그래픽카드 기본값). [설정 적용]을 누르면 반영됩니다. 계속할까요?" in handler
    assert "원래 설정으로 되돌렸습니다 — [설정 적용]을 누르면 반영됩니다" in handler
```

test_web_ui_static.py — `test_basic_view_results_reach_the_sidebar_notice`:

바꾸기 전:
```python
    for text, css in (("이미 저사양 설정입니다 (TTS CPU 또는 끄기 · 감정분석 CPU · 음성인식 끄기)", "log-warning"),
                      ("저사양 프리셋을 적용했습니다 — 설정 적용을 누르면 반영됩니다", "log-success"),
                      ("이미 원래 설정입니다", "log-warning"),
                      ("원래 설정으로 되돌렸습니다 — 설정 적용을 누르면 반영됩니다", "log-success")):
```
바꾼 뒤:
```python
    for text, css in (("이미 저사양 설정입니다 (목소리 CPU 또는 꺼짐 · 감정 분석 CPU · 음성 인식 꺼짐)", "log-warning"),
                      ("저사양으로 바꿨습니다 — [설정 적용]을 누르면 반영됩니다", "log-success"),
                      ("이미 원래 설정입니다", "log-warning"),
                      ("원래 설정으로 되돌렸습니다 — [설정 적용]을 누르면 반영됩니다", "log-success")):
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def _t_literals(src):
    """JS 소스의 t("…") 첫 인자 문자열 목록(번역 키) — 문구 검사용."""
    return re.findall(r'\bt\("((?:[^"\\]|\\.)*)"', src)


def test_llm_top_card_and_chat_features_speak_plainly():
    """대화 모델 탭 맨 위 '어디서 대화를 처리할까요?'(스펙 2026-10-13 control-panel-ui §4-1) — [이 컴퓨터 (그래픽카드)]·[외부 서비스 (API)]와
    한 줄 설명(대화가 밖으로 나가는지·요금), 저사양·원래대로 안내는 용어 사전 이름(목소리·감정 분석·음성 인식). '대화 기능' 카드는 웹 검색
    켜기/끄기 + "검색어는 인터넷으로 나갑니다"(기본값이 켜짐이라). 웹 자체 문구의 옛 이름(LLM 탭·로컬·이 PC·TTS·감정분석·음성인식·
    클라이언트)은 새 이름으로 — 전환 확인창·안내 줄(main.js), 외부 서비스 첫 전환 안내 카드, 적용을 막은 칸의 화면 이름(llm.js)."""
    pm = _read("tabs/llm/provider_mode.js")
    card = _fn_body(pm, "export function cardHtml(")
    for needle in ('t("이 컴퓨터 (그래픽카드)")', 't("외부 서비스 (API)")', '<div class="card-note">',
                   "이 컴퓨터: 대화가 밖으로 나가지 않습니다. 외부 서비스: 그래픽카드 메모리가 부족할 때"):
        assert needle in card, f"provider_mode.js cardHtml: {needle} 누락"
    assert 't("로컬")' not in pm and ">API</button>" not in pm and "llama-server" not in pm
    ws = _read("tabs/llm/web_search.js")
    assert 'settingAttrs("CHAT_WEB_TOOLS")' in ws and "검색어는 인터넷으로 나갑니다" in _fn_body(ws, "export function cardHtml(")
    api = _read("tabs/llm/api_view.js")
    for needle in ('t("외부 서비스로 바꾸는 중")', "[이 컴퓨터 (그래픽카드)]를 누르세요", 't("연결 확인")'):
        assert needle in api, f"api_view.js: {needle} 누락"
    old = ("LLM 탭", "로컬", "이 PC", "TTS", "감정분석", "음성인식", "클라이언트", "[API]", "API 모드 준비")
    for rel in ("main.js", "tabs/llm.js", "tabs/llm/provider_mode.js", "tabs/llm/web_search.js"):
        for text in _t_literals(_read(rel)):
            for word in old:
                assert word not in text, f"{rel}: 옛 이름 {word!r} — {text[:60]}"
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -k "api_mode_final_review or low_vram_preset_contracts or low_vram_restore_contracts or results_reach_the_sidebar_notice or top_card_and_chat_features" -q -p no:cacheprovider`
Expected: FAIL — `5 failed, 119 deselected`(새 문구가 없다)

- [ ] **Step 3: 맨 위 카드**

`OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js`(Edit 도구, 위에서 아래 순서):

provider_mode.js — 머리 주석:

바꾸기 전:
```js
// 로컬/API 토글과 저사양·원래대로 묶음(폼 모드가 API일 때만 보인다, 스펙 4차 §2·§2-4). 2단계는 자리만 옮기고 동작은 그대로다
// (고르기만 하고 [설정 적용]으로 저장하는 방식으로 바꾸는 것은 같은 스펙 §5-2, 5단계).
//   · [로컬]/[API]는 window 이벤트 oma:set-provider-mode를 쏜다 — 확인창·화면 전환·저장·재시작은 main.js가 맡는다.
```
바꾼 뒤:
```js
// [이 컴퓨터 (그래픽카드)]/[외부 서비스 (API)] 토글과 한 줄 설명(대화가 밖으로 나가는지·요금), 저사양·원래대로 묶음(폼 모드가 외부
// 서비스일 때만 보인다, 스펙 4차 §2·§2-4). 동작은 그대로다(고르기만 하고 [설정 적용]으로 저장하는 방식으로 바꾸는 것은 같은 스펙
// §5-2 — 저장 방식 단계).
//   · 두 버튼은 window 이벤트 oma:set-provider-mode를 쏜다 — 확인창·화면 전환·저장·재시작은 main.js가 맡는다.
```

provider_mode.js — 머리 주석:

바꾸기 전:
```js
// EN: Top card of the chat-model tab — the local/API switch (dispatches oma:set-provider-mode for main.js) and the low-VRAM /
```
바꾼 뒤:
```js
// EN: Top card of the chat-model tab — the this-computer / external-service switch with a one-line explanation (dispatches
//     oma:set-provider-mode for main.js) and the low-VRAM /
```

provider_mode.js — `cardHtml`:

바꾸기 전:
```js
        <div class="seg" id="llm-mode" role="group" aria-label="${t("어디서 대화를 처리할까요?")}"
             title="${t("로컬: 이 PC의 llama-server. API: 그래픽카드 메모리가 부족할 때 외부 LLM 서비스(OpenAI·Gemini 등)")}">
          <button id="llm-mode-local" class="active">${t("로컬")}</button>
          <button id="llm-mode-api">API</button>
        </div>
        <span id="llm-vram-presets" hidden>
          <button id="llm-low-vram" title="${t("TTS를 CPU로(꺼져 있으면 그대로), 감정분석을 CPU로, 음성인식을 끕니다. 설정 적용을 눌러야 반영됩니다.")}">${t("저사양")}</button>
          <button id="llm-vram-restore" title="${t("저사양을 누르기 전 설정으로 되돌립니다(기억된 값이 없으면 TTS GPU·감정분석 GPU·음성인식 켜기). 설정 적용을 눌러야 반영됩니다.")}">${t("원래대로")}</button>
        </span>
      </div>
```
바꾼 뒤:
```js
        <div class="seg" id="llm-mode" role="group" aria-label="${t("어디서 대화를 처리할까요?")}">
          <button id="llm-mode-local" class="active">${t("이 컴퓨터 (그래픽카드)")}</button>
          <button id="llm-mode-api">${t("외부 서비스 (API)")}</button>
        </div>
        <span id="llm-vram-presets" hidden>
          <button id="llm-low-vram" title="${t("목소리와 감정 분석을 CPU로 바꾸고(목소리가 꺼져 있으면 그대로) 음성 인식을 꺼서 그래픽카드 메모리를 비웁니다. [설정 적용]을 눌러야 반영됩니다.")}">${t("저사양")}</button>
          <button id="llm-vram-restore" title="${t("저사양을 누르기 전 설정으로 되돌립니다(기억된 값이 없으면 목소리·감정 분석은 그래픽카드, 음성 인식은 켜기). [설정 적용]을 눌러야 반영됩니다.")}">${t("원래대로")}</button>
        </span>
      </div>
      <div class="card-note">${t("이 컴퓨터: 대화가 밖으로 나가지 않습니다. 외부 서비스: 그래픽카드 메모리가 부족할 때 OpenAI·Anthropic·Google 같은 서비스를 빌려 씁니다(쓴 만큼 요금).")}</div>
```

provider_mode.js — `init`:

바꾸기 전:
```js
      report(t("이미 저사양 설정입니다 (TTS CPU 또는 끄기 · 감정분석 CPU · 음성인식 끄기)"), "log-warning");
      return;
    }
    if (!window.confirm(t("TTS→CPU, 감정분석→CPU, 음성인식 끄기로 바꿉니다(TTS가 꺼져 있으면 그대로). 설정 적용을 누르면 반영됩니다. 계속할까요?"))) return;
    const apply = new CustomEvent("oma:apply-low-vram-preset", { detail: { dryRun: false, changed: 0, prev: {} } });
    window.dispatchEvent(apply);
    mergeLowVramPrev(apply.detail.prev);
    report(t("저사양 프리셋을 적용했습니다 — 설정 적용을 누르면 반영됩니다"), "log-success");
```
바꾼 뒤:
```js
      report(t("이미 저사양 설정입니다 (목소리 CPU 또는 꺼짐 · 감정 분석 CPU · 음성 인식 꺼짐)"), "log-warning");
      return;
    }
    if (!window.confirm(t("목소리와 감정 분석을 CPU로 바꾸고 음성 인식을 끕니다(목소리가 꺼져 있으면 그대로). [설정 적용]을 누르면 반영됩니다. 계속할까요?"))) return;
    const apply = new CustomEvent("oma:apply-low-vram-preset", { detail: { dryRun: false, changed: 0, prev: {} } });
    window.dispatchEvent(apply);
    mergeLowVramPrev(apply.detail.prev);
    report(t("저사양으로 바꿨습니다 — [설정 적용]을 누르면 반영됩니다"), "log-success");
```

provider_mode.js — `init`:

바꾸기 전:
```js
    if (!window.confirm(t("TTS·감정분석·음성인식을 저사양 이전 설정으로 되돌립니다(기억된 값이 없으면 GPU 기본값). 설정 적용을 누르면 반영됩니다. 계속할까요?"))) return;
    window.dispatchEvent(new CustomEvent("oma:apply-vram-restore", { detail: { dryRun: false, values, changed: 0 } }));
    report(t("원래 설정으로 되돌렸습니다 — 설정 적용을 누르면 반영됩니다"), "log-success");
```
바꾼 뒤:
```js
    if (!window.confirm(t("목소리·감정 분석·음성 인식을 저사양 이전 설정으로 되돌립니다(기억된 값이 없으면 그래픽카드 기본값). [설정 적용]을 누르면 반영됩니다. 계속할까요?"))) return;
    window.dispatchEvent(new CustomEvent("oma:apply-vram-restore", { detail: { dryRun: false, values, changed: 0 } }));
    report(t("원래 설정으로 되돌렸습니다 — [설정 적용]을 누르면 반영됩니다"), "log-success");
```

provider_mode.js — `renderModeToggle`:

바꾸기 전:
```js
    // 미적용이 아니면 속성을 지운다 — 빈 title("")은 부모 #llm-mode의 풍선(로컬·API 설명)을 막는다
```
바꾼 뒤:
```js
    // 미적용이 아니면 속성을 지운다 — 빈 title("")이 남으면 화면 낭독기가 빈 설명을 읽는다(설명은 카드 아래 한 줄)
```


- [ ] **Step 4: '대화 기능' 카드**

`OpenMascotAI_Server/Ui/web/js/tabs/llm/web_search.js`(Edit 도구):

web_search.js — 머리 주석:

바꾸기 전:
```js
// 모델이 web_search/read_webpage 도구를 스스로 부를지. 아니오면 도구 없는 순수 대화(자비스 모드는 항상 사용).
```
바꾼 뒤:
```js
// 모델이 web_search/read_webpage 도구를 스스로 부를지. 아니오면 도구 없는 순수 대화(자비스 모드는 항상 사용). 기본값이 켜짐이라
// "검색어는 인터넷으로 나갑니다"를 함께 적는다(시안 확인 사항).
```

web_search.js — 머리 주석:

바꾸기 전:
```js
// ──────────────────────────────────────────────────────────────────────────────
import { getRadio, radioHtml, setRadio, truthy } from "../ttsfilter/util.js";
```
바꾼 뒤:
```js
// ──────────────────────────────────────────────────────────────────────────────
import { settingAttrs } from "../../levels.js";
import { getRadio, radioHtml, setRadio, truthy } from "../ttsfilter/util.js";
```

web_search.js — `cardHtml`:

바꾸기 전:
```js
        <fieldset><legend>${t("웹 검색 사용")}</legend>
          ${radioHtml("llm-web", t("예"), "yes", true)}
          ${radioHtml("llm-web", t("아니오"), "no", false)}
        </fieldset>
        <span class="muted grow">${t("일반 채팅에서 모델이 필요할 때 스스로 웹을 검색합니다(자비스 모드는 항상 사용). 아니오면 검색 없이 대화만 합니다.")}</span>
```
바꾼 뒤:
```js
        <fieldset ${settingAttrs("CHAT_WEB_TOOLS")}><legend>${t("웹 검색 사용")}</legend>
          ${radioHtml("llm-web", t("예"), "yes", true)}
          ${radioHtml("llm-web", t("아니오"), "no", false)}
        </fieldset>
        <span class="muted grow">${t("캐릭터가 모르는 것을 인터넷에서 찾아봅니다 — 검색어는 인터넷으로 나갑니다. 아니오면 검색 없이 대화만 합니다(자비스 모드는 늘 검색을 씁니다).")}</span>
```


- [ ] **Step 5: 전환 확인창·안내(`main.js`)**

main.js — `modeConfirmText`:

바꾸기 전:
```js
    ? t("API 모드는 그래픽카드 메모리가 부족할 때 외부 LLM 서비스(OpenAI·Gemini 등)를 쓰는 모드입니다.") + "\n"
      + t("TTS·감정분석·음성인식은 계속 이 PC에서 돌아갑니다.") + "\n"
      + t("LLM 탭에 정해 둔 모델 {0}(으)로 전환합니다.", llm.apiModelId()) + "\n"
    : t("로컬 모드로 돌아갑니다. 이전에 저장한 모델·GPU·LoRA 설정이 그대로 쓰입니다.") + "\n";
  // 관찰 발화 상한(observe_speak_max_per_hour)은 웹 UI에 노출되지 않아 여기서 켜짐 여부를 알 수 없다 —
  // API 전환 시에는 비용 경고를 항상 넣는다(스펙 §7-1).
  const cost = mode === "api"
    ? t("리얼톡(화면 관찰)이 켜져 있으면 이미지 비용이 계속 발생합니다. 클라이언트의 리얼톡 설정을 확인하세요.") + "\n"
```
바꾼 뒤:
```js
    ? t("외부 서비스(API)로 바꾸면 그래픽카드 메모리가 부족해도 OpenAI·Gemini 같은 서비스를 빌려 대화합니다.") + "\n"
      + t("목소리·감정 분석·음성 인식은 계속 이 컴퓨터에서 처리합니다.") + "\n"
      + t("대화 모델 탭에서 고른 모델 {0}(으)로 바꿉니다.", llm.apiModelId()) + "\n"
    : t("이 컴퓨터에서 처리하도록 돌아갑니다. 전에 저장한 대화 모델·그래픽카드·캐릭터 말투(LoRA) 설정을 그대로 씁니다.") + "\n";
  // 관찰 발화 상한(observe_speak_max_per_hour)은 웹 UI에 노출되지 않아 여기서 켜짐 여부를 알 수 없다 —
  // API 전환 시에는 비용 경고를 항상 넣는다(스펙 §7-1).
  const cost = mode === "api"
    ? t("리얼톡(화면을 보고 먼저 말 걸기)이 켜져 있으면 화면 사진을 보내는 요금이 계속 나갑니다. 캐릭터 앱의 리얼톡 설정을 확인하세요.") + "\n"
```

main.js — `oma:set-provider-mode` 처리:

바꾸기 전:
```js
    report(t("LLM 탭을 불러오지 못해 로컬·API 모드를 바꿀 수 없습니다 — 페이지를 새로 읽어 보세요"), "log-warning");
```
바꾼 뒤:
```js
    report(t("대화 모델 탭을 불러오지 못해 대화를 처리할 곳을 바꿀 수 없습니다 — 페이지를 새로 읽어 보세요"), "log-warning");
```

main.js — `oma:set-provider-mode` 처리:

바꾸기 전:
```js
    report(t("API 모드 준비 — LLM 탭에서 서비스·키·모델 ID를 고른 뒤 [설정 적용]을 누르세요"));
```
바꾼 뒤:
```js
    report(t("외부 서비스로 바꾸는 중 — 서비스·API 키·모델을 고른 뒤 [설정 적용]을 누르세요"));
```


- [ ] **Step 6: `llm.js`의 화면 이름**

llm.js — `init`:

바꾸기 전:
```js
  modeCard.init(state);                  // 맨 위 카드 — [로컬]/[API]는 main.js에 전환 요청, 저사양·원래대로는 폼만 바꾼다
```
바꾼 뒤:
```js
  modeCard.init(state);                  // 맨 위 카드 — [이 컴퓨터]/[외부 서비스]는 main.js에 전환 요청, 저사양·원래대로는 폼만 바꾼다
```

llm.js — `validateConfig`:

바꾸기 전:
```js
    const where = f.view === providerMode() ? "" : " " + (f.view === "api" ? t("(API 화면)") : t("(로컬 화면)"));
```
바꾼 뒤:
```js
    const where = f.view === providerMode() ? "" : " " + (f.view === "api" ? t("(외부 서비스 화면)") : t("(이 컴퓨터 화면)"));
```

llm.js — `renderThreadsReason`:

바꾸기 전:
```js
    reason.textContent = t("저장돼 있던 값이 이 PC 코어 수({0})보다 많습니다 — 바꾸지 않으면 그대로 저장됩니다", threadMax);
```
바꾼 뒤:
```js
    reason.textContent = t("저장돼 있던 값이 이 컴퓨터의 코어 수({0})보다 많습니다 — 바꾸지 않으면 그대로 저장됩니다", threadMax);
```


- [ ] **Step 7: 외부 서비스로 바꾸는 중 안내 카드**

`OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js`(Edit 도구):

api_view.js — `html`:

바꾸기 전:
```js
      <h3>${t("API 모드로 바꾸는 중")}</h3>
      <div>${t("서비스를 고르고 API 키를 저장한 뒤 모델 ID를 정하고, 왼쪽 아래 [설정 적용]을 누르세요. 적용하기 전까지는 지금 모드 그대로입니다.")}</div>
      <div class="muted">${t("TTS·감정분석·음성인식은 계속 이 PC에서 돌아갑니다.")} ${t("리얼톡(화면 관찰)이 켜져 있으면 이미지 비용이 계속 발생합니다. 클라이언트의 리얼톡 설정을 확인하세요.")}</div>
      <div class="muted">${t("그만두려면 이 탭 맨 위에서 [로컬]을 누르세요.")}</div>
```
바꾼 뒤:
```js
      <h3>${t("외부 서비스로 바꾸는 중")}</h3>
      <div>${t("서비스를 고르고 API 키를 저장한 뒤 [연결 확인]으로 모델을 고르고, 왼쪽 아래 [설정 적용]을 누르세요. 적용하기 전까지는 지금 처리 방식 그대로입니다.")}</div>
      <div class="muted">${t("목소리·감정 분석·음성 인식은 계속 이 컴퓨터에서 처리합니다.")} ${t("리얼톡(화면을 보고 먼저 말 걸기)이 켜져 있으면 화면 사진을 보내는 요금이 계속 나갑니다. 캐릭터 앱의 리얼톡 설정을 확인하세요.")}</div>
      <div class="muted">${t("그만두려면 이 탭 맨 위에서 [이 컴퓨터 (그래픽카드)]를 누르세요.")}</div>
```

api_view.js — `html`:

바꾸기 전:
```js
        <button id="api-test">${t("연결 테스트")}</button>
```
바꾼 뒤:
```js
        <button id="api-test">${t("연결 확인")}</button>
```

api_view.js — `html`:

바꾸기 전:
```js
          <input type="text" id="api-model" class="grow" placeholder="${t("연결 테스트 뒤 목록에서 고르거나 직접 입력")}"></div>
```
바꾼 뒤:
```js
          <input type="text" id="api-model" class="grow" placeholder="${t("[연결 확인] 뒤 목록에서 고르거나 직접 입력")}"></div>
```


- [ ] **Step 8: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5a_task5.json`을 Write 도구로 만든다(`{"한국어": "영어"}` 모양).

```json
{
  "(외부 서비스 화면)": "(external service view)",
  "(이 컴퓨터 화면)": "(this computer view)",
  "[연결 확인] 뒤 목록에서 고르거나 직접 입력": "Pick from the list after [Check connection], or type one",
  "그만두려면 이 탭 맨 위에서 [이 컴퓨터 (그래픽카드)]를 누르세요.": "To cancel, press [This computer (graphics card)] at the top of this tab.",
  "대화 모델 탭에서 고른 모델 {0}(으)로 바꿉니다.": "Switches to {0}, the model chosen on the Chat model tab.",
  "대화 모델 탭을 불러오지 못해 대화를 처리할 곳을 바꿀 수 없습니다 — 페이지를 새로 읽어 보세요": "The Chat model tab didn't load, so where chats run can't be changed - try reloading the page",
  "리얼톡(화면을 보고 먼저 말 걸기)이 켜져 있으면 화면 사진을 보내는 요금이 계속 나갑니다. 캐릭터 앱의 리얼톡 설정을 확인하세요.": "If RealTalk (talks first after looking at your screen) is on, you keep paying for the screenshots it sends. Check RealTalk in the character app's settings.",
  "목소리·감정 분석·음성 인식은 계속 이 컴퓨터에서 처리합니다.": "Voice, emotion analysis and speech recognition still run on this computer.",
  "목소리·감정 분석·음성 인식을 저사양 이전 설정으로 되돌립니다(기억된 값이 없으면 그래픽카드 기본값). [설정 적용]을 누르면 반영됩니다. 계속할까요?": "Restores voice, emotion analysis and speech recognition to the settings before Low spec (the graphics card defaults if nothing was remembered). Press [Apply settings] to take effect. Continue?",
  "목소리와 감정 분석을 CPU로 바꾸고 음성 인식을 끕니다(목소리가 꺼져 있으면 그대로). [설정 적용]을 누르면 반영됩니다. 계속할까요?": "Moves voice and emotion analysis to the CPU and turns speech recognition off (voice stays off if it's off). Press [Apply settings] to take effect. Continue?",
  "목소리와 감정 분석을 CPU로 바꾸고(목소리가 꺼져 있으면 그대로) 음성 인식을 꺼서 그래픽카드 메모리를 비웁니다. [설정 적용]을 눌러야 반영됩니다.": "Moves voice and emotion analysis to the CPU (voice stays off if it's off) and turns speech recognition off to free graphics memory. Takes effect after [Apply settings].",
  "서비스를 고르고 API 키를 저장한 뒤 [연결 확인]으로 모델을 고르고, 왼쪽 아래 [설정 적용]을 누르세요. 적용하기 전까지는 지금 처리 방식 그대로입니다.": "Choose a service, save its API key, pick a model with [Check connection], then press [Apply settings] at the bottom left. Until you apply, chats keep running where they do now.",
  "연결 확인": "Check connection",
  "외부 서비스 (API)": "External service (API)",
  "외부 서비스(API)로 바꾸면 그래픽카드 메모리가 부족해도 OpenAI·Gemini 같은 서비스를 빌려 대화합니다.": "With an external service (API), chats run on a service such as OpenAI or Gemini even when graphics memory is short.",
  "외부 서비스로 바꾸는 중": "Switching to an external service",
  "외부 서비스로 바꾸는 중 — 서비스·API 키·모델을 고른 뒤 [설정 적용]을 누르세요": "Switching to an external service - choose a service, API key and model, then press [Apply settings]",
  "원래 설정으로 되돌렸습니다 — [설정 적용]을 누르면 반영됩니다": "Restored the previous settings - press [Apply settings] to take effect",
  "이 컴퓨터 (그래픽카드)": "This computer (graphics card)",
  "이 컴퓨터: 대화가 밖으로 나가지 않습니다. 외부 서비스: 그래픽카드 메모리가 부족할 때 OpenAI·Anthropic·Google 같은 서비스를 빌려 씁니다(쓴 만큼 요금).": "This computer: chats never leave it. External service: when graphics memory is short, chats run on a service such as OpenAI, Anthropic or Google (you pay for what you use).",
  "이 컴퓨터에서 처리하도록 돌아갑니다. 전에 저장한 대화 모델·그래픽카드·캐릭터 말투(LoRA) 설정을 그대로 씁니다.": "Chats go back to running on this computer, with the chat model, graphics card and character style (LoRA) settings you saved before.",
  "이미 저사양 설정입니다 (목소리 CPU 또는 꺼짐 · 감정 분석 CPU · 음성 인식 꺼짐)": "Already on Low spec (voice on the CPU or off · emotion analysis on the CPU · speech recognition off)",
  "저사양": "Low spec",
  "저사양으로 바꿨습니다 — [설정 적용]을 누르면 반영됩니다": "Switched to Low spec - press [Apply settings] to take effect",
  "저사양을 누르기 전 설정으로 되돌립니다(기억된 값이 없으면 목소리·감정 분석은 그래픽카드, 음성 인식은 켜기). [설정 적용]을 눌러야 반영됩니다.": "Restores the settings from before Low spec (if nothing was remembered: voice and emotion analysis on the graphics card, speech recognition on). Takes effect after [Apply settings].",
  "저장돼 있던 값이 이 컴퓨터의 코어 수({0})보다 많습니다 — 바꾸지 않으면 그대로 저장됩니다": "The saved value is more than this computer's core count ({0}) - it stays as is unless you change it",
  "캐릭터가 모르는 것을 인터넷에서 찾아봅니다 — 검색어는 인터넷으로 나갑니다. 아니오면 검색 없이 대화만 합니다(자비스 모드는 늘 검색을 씁니다).": "The character looks up what it doesn't know online - search words are sent over the internet. With No, it just chats without searching (Jarvis mode always searches)."
}
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 9: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — `124 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): Node ESM 문법 검사 — `tabs/llm/provider_mode.js`·`tabs/llm/web_search.js`·`main.js`·`tabs/llm.js`·`tabs/llm/api_view.js`.

- [ ] **Step 10: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js OpenMascotAI_Server/Ui/web/js/tabs/llm/web_search.js OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/js/tabs/llm.js OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 대화 모델 탭 맨 위 카드·대화 기능 카드·전환 안내를 쉬운 말로 — 이 컴퓨터 (그래픽카드)/외부 서비스 (API)와 한 줄 설명, 저사양 안내, 웹 검색은 검색어가 나간다고

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 6: 외부 서비스 화면 — 기본 '외부 서비스' 카드(키 받는 곳·연결 확인·모델 고르기·요금 안내)와 고급 카드 넷

외부 서비스 화면은 지금 '연결'(서비스·`base_url`·키·연결 테스트)·'모델'(모델 ID·목록에서 고르기·컨텍스트 크기)·단가·관찰 비용 가드·생성 파라미터 카드 다섯이 늘 보인다. 스펙 §4-1대로 기본 화면은 '외부 서비스' 카드 하나 — 서비스, "키 받는 곳 ↗"(서비스별 API 키 페이지, 새 창 — '사용자 정의'는 숨김), API 키([키 저장]·[삭제] — 저장 방식은 그대로, §5-2는 다음 단계), [연결 확인](실패는 서버가 준 쉬운 사유 "실패: …", 서비스 원문은 '▸ 자세히'), 모델 고르기(연결 확인으로 받은 목록, 대화용이 앞 — 고르면 고급 '모델 ID 직접 입력' 칸에 들어가 저장된다, 모델 이름은 `data-user-text`), 자비스 모드 권장 모델·요금 안내 — 이고, 나머지는 고급 카드 넷('외부 서비스 세부'(모델 ID 직접 입력·컨텍스트 크기·서비스별 안내)·단가·관찰 비용 가드·생성 파라미터)로 옮긴다. 주소(`base_url`) 칸은 고급이지만 '사용자 정의' 서비스는 주소가 꼭 있어야 하므로 그 서비스를 고르면 기본 화면에도 보인다(칸 묶음의 `data-level`을 떼고 `oma:levels-changed`를 쏜다 — 숨긴 값 알림이 다시 센다, Task 9). 키 저장·삭제 결과 안내도 쉬운 말로 바꾼다.

키 받는 곳 주소(2026-10-14 확인 — 로그인 뒤 키를 만드는 페이지): OpenAI `https://platform.openai.com/api-keys`(OpenAI Responses도 같은 키), Anthropic `https://platform.claude.com/settings/keys`, Google Gemini `https://aistudio.google.com/apikey`, xAI `https://console.x.ai`, OpenRouter `https://openrouter.ai/settings/keys`.

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js` (머리 주석·import, 키 페이지 표·모델 고르기 안내 상수, `numField` 칸 표시, `html` — 기본 카드·고급 카드 넷, `wire`, 새 `presetName`·`renderKeyPage`·`syncAddressLevel`·`renderModelPick`, 키 저장·삭제 안내, `testConnection`, `apply`)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구). 키 받는 곳 표의 서비스가 서버 프리셋 목록(`Core/llm/providers/presets.ORDER`에서 '사용자 정의'를 뺀 것)과 같은지도 본다.

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_external_service_view_basic_card_and_advanced_cards():
    """대화 모델 탭 외부 서비스 화면(스펙 2026-10-13 control-panel-ui §4-1) — 기본 화면은 '외부 서비스' 카드 하나: 서비스·키 받는 곳 ↗
    (서비스별 키 페이지, 사용자 정의는 숨김)·API 키·[연결 확인](실패는 서버의 쉬운 사유, 서비스 원문 tech는 '▸ 자세히')·모델 고르기(연결
    확인으로 받은 목록, 대화용이 앞 — 모델 이름은 data-user-text)·요금 안내. 주소(base_url) 칸은 고급이지만 '사용자 정의' 서비스면 기본
    화면에도 보인다(그 서비스는 주소가 꼭 있어야 한다 — 후속 '대화 모델 탭'). 고급 카드: '외부 서비스 세부'(모델 ID 직접 입력·컨텍스트
    크기·서비스별 안내)·단가·관찰 비용 가드·생성 파라미터. 결과 안내는 쉬운 말(옛 '[API] …'·'연결 테스트'·'base_url' 이름표 없음)."""
    from Core.llm.providers.presets import ORDER
    api = _read("tabs/llm/api_view.js")
    tpl = _fn_body(api, "export function html(")
    svc = tpl[tpl.index('id="api-service-card"'):tpl.index('id="api-detail-card"')]
    assert "data-level" not in svc[:svc.index(">")], "'외부 서비스' 카드는 기본 화면"
    for needle in ('t("외부 서비스", { ctx: "카드 제목" })', 'settingAttrs("API_PRESET")', 'id="api-key-page"', 't("키 받는 곳 ↗")',
                   'id="api-base-url-field" ${settingAttrs("API_BASE_URL")}', 't("주소")', 'id="api-key"', 't("키 저장")', 't("연결 확인")',
                   'moreHtml("api-test-more")', 'settingAttrs("API_MODEL")', '<select id="api-model-pick" class="grow" data-user-text>',
                   't("쓴 만큼 요금이 나갑니다 — 홈에서 오늘·이번 달 사용량을 볼 수 있습니다.")', 'id="api-save-note"'):
        assert needle in svc, f"'외부 서비스' 카드: {needle} 누락"
    adv = tpl[tpl.index('id="api-detail-card"'):]
    assert adv.startswith('id="api-detail-card" data-level="advanced">') and adv.count('<div class="card" data-level="advanced">') == 3, \
        "고급 카드 넷(세부·단가·가드·생성 파라미터)"
    for needle in ('t("외부 서비스 세부")', 't("모델 ID 직접 입력")', 'id="api-model"', 'settingAttrs("API_CONTEXT_TOKENS")',
                   'id="api-preset-note"', 'data-apply-keys="API_PRICE_INPUT API_PRICE_OUTPUT API_PRICE_CACHE"',
                   "GUARDS.map((g) => numField(g, 110))", "SAMPLING.map((f) => numField(f))", 'id="api-sampling-defaults"'):
        assert needle in adv, f"고급 카드: {needle} 누락"
    assert "settingAttrs(f.key)" in _fn_body(api, "function numField(")
    pages = re.search(r"const KEY_PAGES = \{([\s\S]*?)\n\};", api).group(1)
    assert set(re.findall(r"^\s*([a-z_]+):", pages, re.M)) == set(ORDER) - {"custom"}, "서비스마다 키 받는 곳(사용자 정의는 없음)"
    assert all(url.startswith("https://") for url in re.findall(r'"(\w+://[^"]+)"', pages))
    level = _fn_body(api, "function syncAddressLevel(")
    for needle in ('sel.value === "custom"', 'field.removeAttribute("data-level")', 'field.setAttribute("data-level", "advanced")',
                   '"oma:levels-changed"'):
        assert needle in level, f"syncAddressLevel: {needle} 누락"
    for fn in ("export async function wire(", "function applyPendingPreset("):
        assert "syncAddressLevel();" in _fn_body(api, fn) and "renderKeyPage();" in _fn_body(api, fn), f"{fn}: 주소 칸·키 링크 맞추기"
    test = _fn_body(api, "async function testConnection(")
    for needle in ('t("실패: {0}", tMsg(r, "error"))', 'fillMore("api-test-more", [tMsg(r, "tech")])', "renderModelPick();",
                   'fillMore("api-test-more", [tErr(err)])'):
        assert needle in test, f"testConnection: {needle} 누락"
    pick = _fn_body(api, "function renderModelPick(")
    for needle in ("chatLikeModels(modelList)", "t(PICK_AFTER_TEST)", "t(PICK_MODEL)", "pick.replaceChildren(", "pick.value = current;"):
        assert needle in pick, f"renderModelPick: {needle} 누락"
    assert "renderModelPick();" in _fn_body(api, "export function apply(")
    for old in ("[API]", "연결 테스트", '<label for="api-base-url">base_url', "api-model-pick-field", "목록에서 고르기", "LLM 서비스"):
        assert old not in api, f"api_view.js에 옛 문구·자리 {old!r}"
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -k "external_service_view" -q -p no:cacheprovider`
Expected: FAIL — `1 failed, 124 deselected`(`id="api-service-card"`가 없다)

- [ ] **Step 3: `api_view.js` 머리 주석·import·상수**

`OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js`(Edit 도구, 위에서 아래 순서 — 이 Step부터 Step 6까지 같은 파일이다):

api_view.js — 머리 주석:

바꾸기 전:
```js
// LLM 탭의 API 모드 화면(스펙 2026-09-10 §7-2) — 연결·모델·단가·관찰 비용 가드·생성 파라미터 카드 5개.
//   · 맨 위 안내 카드(#api-setup-note)는 모델 ID 없이 처음 API로 바꿀 때만 보인다(보고서 U6 — main.js가 켜고 llm.js가 끈다).
//   · 키 저장/삭제는 설정 적용과 별개로 즉시(PUT/DELETE /api/llm/api-key). 폼에는 키가 남지 않는다.
//   · 연결 테스트(POST /api/llm/test)는 폼의 프리셋·base_url + 저장된 키로 GET /models.
```
바꾼 뒤:
```js
// 대화 모델 탭의 외부 서비스(API) 화면(스펙 2026-09-10 §7-2, 기본/고급은 스펙 2026-10-13 control-panel-ui §4-1).
//   · 기본 화면은 '외부 서비스' 카드 하나 — 서비스·키 받는 곳 링크·API 키([키 저장]·[삭제])·[연결 확인](결과는 서버의 쉬운 사유,
//     원문은 '▸ 자세히')·모델 고르기(연결 확인으로 받은 목록, 대화용이 앞 — 모델 이름은 서비스가 준 값이라 data-user-text)·요금 안내.
//     주소(base_url) 칸은 고급이지만 '사용자 정의' 서비스는 주소가 꼭 있어야 해서 그때는 기본 화면에도 보인다(syncAddressLevel).
//   · 고급 화면('고급 설정 보기')에 '외부 서비스 세부'(모델 ID 직접 입력·컨텍스트 크기·서비스별 안내)·단가·관찰 비용 가드·생성
//     파라미터 카드. 칸마다 levels.js settingAttrs로 설정 키 표시를 단다(숨긴 값 알림·칸까지 옮기기).
//   · 맨 위 안내 카드(#api-setup-note)는 모델 없이 처음 외부 서비스로 바꿀 때만 보인다(보고서 U6 — main.js가 켜고 llm.js가 끈다).
//   · 키 저장/삭제는 설정 적용과 별개로 즉시(PUT/DELETE /api/llm/api-key). 폼에는 키가 남지 않는다([설정 적용] 때 함께 저장하는
//     방식은 스펙 §5-2 — 저장 방식 단계).
//   · 연결 확인(POST /api/llm/test)은 폼의 프리셋·base_url + 저장된 키로 GET /models.
```

api_view.js — 머리 주석·import:

바꾸기 전:
```js
//   · 저장 거부 사유 중 "API 설정: …"(base_url 등)은 연결 카드 아래 한 줄(#api-save-note)로도 보인다 — 내부망 이름이
//     공인 주소로도 풀려 http://가 거부되면 서버 사유에 "IP 주소로 입력" 힌트가 들어 있다(S3 후속).
//   · 단가 카드 제목의 data-apply-keys — 관리 패널만 읽는 값이라 main.js가 "바로 적용" 배지를 단다(보고서 F17).
// EN: API-mode view of the LLM tab — connection/key, model, prices, observe cost guards and sampling cards (with a reset
//     button). llm.js embeds html() and calls wire/apply/collect/collectSampling/numFields/showSaveProblems.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import * as dirty from "../../dirty.js";
```
바꾼 뒤:
```js
//   · 저장 거부 사유 중 "API 설정: …"(base_url 등)은 '외부 서비스' 카드 아래 한 줄(#api-save-note)로도 보인다 — 내부망 이름이
//     공인 주소로도 풀려 http://가 거부되면 서버 사유에 "IP 주소로 입력" 힌트가 들어 있다(S3 후속).
//   · 단가 카드 제목의 data-apply-keys — 관리 패널만 읽는 값이라 main.js가 "바로 적용" 배지를 단다(보고서 F17).
// EN: External-service (API) view of the chat-model tab — basic: one card with service, key page link, API key, connection check
//     (plain reason + Details), model pick and a pricing note (the address field joins it for the custom service); advanced:
//     service details (manual model ID, context size), prices, RealTalk cost guards and sampling cards with a reset button.
//     llm.js embeds html() and calls wire/apply/collect/collectSampling/numFields/showSaveProblems.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../../api.js";
import * as dirty from "../../dirty.js";
import { fillMore, moreHtml } from "../../details.js";
import { settingAttrs } from "../../levels.js";
```

api_view.js — `keyHint`:

바꾸기 전:
```js
let keyHint = "";
```
바꾼 뒤:
```js
let keyHint = "";
let modelList = [];        // 마지막 [연결 확인]이 받은 모델 목록(없으면 빈 목록) — 기본 화면 모델 고르기

// 서비스별 API 키를 받는 곳(새 창) — '사용자 정의'는 없다(링크를 숨긴다)
const KEY_PAGES = {
  openai: "https://platform.openai.com/api-keys",
  openai_responses: "https://platform.openai.com/api-keys",
  anthropic: "https://platform.claude.com/settings/keys",
  gemini: "https://aistudio.google.com/apikey",
  xai: "https://console.x.ai",
  openrouter: "https://openrouter.ai/settings/keys",
};
// 기본 화면 모델 고르기 안내 항목(웹 계약 테스트가 금지어를 본다) — 연결 확인 전·고르기 전
const PICK_AFTER_TEST = "[연결 확인]을 누르면 고를 수 있습니다"; // loc-key
const PICK_MODEL = "모델을 고르세요"; // loc-key
```

api_view.js — `numField`:

바꾸기 전:
```js
/** 숫자 입력 필드 HTML — label(for)·input(data-num = 설정 키, 상한이 없으면 max 생략)·사유 줄(보고서 U7·U14). width는 칸 폭(px). */
function numField(f, width = 96) {
  return `<div class="field"><label for="${f.id}">${t(f.label)}</label>` +
```
바꾼 뒤:
```js
/** 숫자 입력 필드 HTML — 칸 묶음(설정 키 표시 settingAttrs)·label(for)·input(data-num = 설정 키, 상한이 없으면 max 생략)·사유 줄
 *  (보고서 U7·U14). width는 칸 폭(px). */
function numField(f, width = 96) {
  return `<div class="field" ${settingAttrs(f.key)}><label for="${f.id}">${t(f.label)}</label>` +
```


- [ ] **Step 4: `html()` — 기본 '외부 서비스' 카드와 고급 카드 넷**

api_view.js — `html` 위 주석:

바꾸기 전:
```js
/** API 화면 카드 5개(+ 첫 전환 안내 카드)의 HTML — llm.js가 #llm-api-view 안에 넣는다. */
```
바꾼 뒤:
```js
/** 외부 서비스 화면 HTML — 첫 전환 안내 카드 + 기본 '외부 서비스' 카드 + 고급 카드 넷. llm.js가 #llm-api-view 안에 넣는다. */
```

api_view.js — `html`:

바꾸기 전:
```js
    <div class="card">
      <div class="row"><h3>${t("연결")}</h3><span class="muted">${t("그래픽카드 메모리가 부족할 때 외부 LLM 서비스를 씁니다")}</span></div>
      <div class="row">
        <div class="field"><label for="api-preset">${t("서비스")}</label><select id="api-preset"></select></div>
        <div class="field grow"><label for="api-base-url">base_url</label><input type="text" id="api-base-url" class="grow" placeholder="${t("프리셋 기본값")}"></div>
      </div>
      <div class="row">
        <div class="field grow"><label for="api-key">${t("API 키")}</label>
          <input type="password" id="api-key" class="grow" autocomplete="off" placeholder="${t("키를 입력하고 저장")}"></div>
```
바꾼 뒤:
```js
    <div class="card" id="api-service-card">
      <div class="row card-head"><h3>${t("외부 서비스", { ctx: "카드 제목" })}</h3>
        <span class="muted">${t("그래픽카드 메모리가 부족할 때 외부 서비스를 빌려 대화합니다")}</span></div>
      <div class="row">
        <div class="field" ${settingAttrs("API_PRESET")}><label for="api-preset">${t("서비스")}</label><select id="api-preset"></select></div>
        <a id="api-key-page" class="docs-inline" target="_blank" rel="noopener" hidden>${t("키 받는 곳 ↗")}</a>
      </div>
      <div class="row" id="api-base-url-field" ${settingAttrs("API_BASE_URL")}>
        <div class="field grow"><label for="api-base-url">${t("주소")}</label>
          <input type="text" id="api-base-url" class="grow" placeholder="${t("비우면 서비스 기본 주소")}"></div>
      </div>
      <div class="row">
        <div class="field grow"><label for="api-key">${t("API 키")}</label>
          <input type="password" id="api-key" class="grow" autocomplete="off" placeholder="${t("키를 넣고 [키 저장]을 누르세요")}"></div>
```

api_view.js — `html`:

바꾸기 전:
```js
        <span id="api-test-status" class="muted"></span>
      </div>
      <div class="muted" id="api-preset-note"></div>
      <div class="num-reason bad" id="api-save-note" role="alert"></div>
    </div>
    <div class="card">
      <h3>${t("모델")}</h3>
      <div class="row">
        <div class="field grow"><label for="api-model">${t("모델 ID")}</label>
          <input type="text" id="api-model" class="grow" placeholder="${t("[연결 확인] 뒤 목록에서 고르거나 직접 입력")}"></div>
        <div class="field" id="api-model-pick-field" hidden><label for="api-model-pick">${t("목록에서 고르기")}</label>
          <select id="api-model-pick"></select></div>
        <div class="field"><label for="api-context">${t("컨텍스트 크기")}</label>
```
바꾼 뒤:
```js
        <span id="api-test-status" class="muted" role="status"></span>
      </div>
      ${moreHtml("api-test-more")}
      <div class="row">
        <div class="field grow" ${settingAttrs("API_MODEL")}><label for="api-model-pick">${t("모델")}</label>
          <select id="api-model-pick" class="grow" data-user-text></select></div>
      </div>
      <div class="card-note">${t("자비스 모드까지 쓰려면 Claude Haiku 4.5·GPT-4.1 mini 정도 이상의 모델을 권합니다.")}</div>
      <div class="card-note">${t("쓴 만큼 요금이 나갑니다 — 홈에서 오늘·이번 달 사용량을 볼 수 있습니다.")}</div>
      <div class="num-reason bad" id="api-save-note" role="alert"></div>
    </div>
    <div class="card" id="api-detail-card" data-level="advanced">
      <h3>${t("외부 서비스 세부")}</h3>
      <div class="row">
        <div class="field grow"><label for="api-model">${t("모델 ID 직접 입력")}</label>
          <input type="text" id="api-model" class="grow" placeholder="${t("목록에 없는 모델은 ID를 직접 넣으세요")}"></div>
        <div class="field" ${settingAttrs("API_CONTEXT_TOKENS")}><label for="api-context">${t("컨텍스트 크기")}</label>
```

api_view.js — `html`:

바꾸기 전:
```js
      <div class="muted">${t("도구 호출 안정성을 위해 소형 모델보다 Claude Haiku 4.5·GPT-4.1 mini급 이상을 권장합니다.")}</div>
    </div>
    <div class="card">
```
바꾼 뒤:
```js
      <div class="muted" id="api-preset-note"></div>
    </div>
    <div class="card" data-level="advanced">
```

api_view.js — `html`:

바꾸기 전:
```js
    </div>
    <div class="card">
      <h3>${t("관찰 비용 가드")}</h3>
```
바꾼 뒤:
```js
    </div>
    <div class="card" data-level="advanced">
      <h3>${t("관찰 비용 가드")}</h3>
```

api_view.js — `html`:

바꾸기 전:
```js
    <div class="card">
```
바꾼 뒤:
```js
    <div class="card" data-level="advanced">
```

api_view.js — `html`:

바꾸기 전:
```js
// 프리셋별 안내(2차 §7-2 최종 리뷰) — 연결 카드 끝(#api-preset-note)에 표시. wire()의 프리셋 change와
```
바꾼 뒤:
```js
// 프리셋별 안내(2차 §7-2 최종 리뷰) — 고급 '외부 서비스 세부' 카드 끝(#api-preset-note)에 표시. wire()의 프리셋 change와
```


- [ ] **Step 5: `wire()`, 새 도우미 넷(`presetName`·`renderKeyPage`·`syncAddressLevel`·`renderModelPick`), `applyPendingPreset`**

api_view.js — `wire`:

바꾸기 전:
```js
  try {
    presets = (await api.get("/api/llm/presets")).presets;
  } catch (err) { log(t("[API] 프리셋 목록 조회 실패: {0}", tErr(err)), "log-error"); presets = []; }
```
바꾼 뒤:
```js
  // 모델 고르기·모델 ID 칸은 목록을 기다리지 않고 먼저 배선한다(설정 로드가 목록보다 먼저 올 수 있다)
  document.getElementById("api-model-pick").addEventListener("change", (e) => {
    if (!e.target.value) return;
    const model = document.getElementById("api-model");
    model.value = e.target.value;
    model.dispatchEvent(new Event("input", { bubbles: true }));   // dirty 판정 즉시
  });
  document.getElementById("api-model").addEventListener("input", renderModelPick);   // 직접 넣은 모델 ID도 고르기 칸에 보인다
  renderModelPick();
  try {
    presets = (await api.get("/api/llm/presets")).presets;
  } catch (err) { log(t("외부 서비스 목록을 불러오지 못했습니다: {0}", tErr(err)), "log-error"); presets = []; }
```

api_view.js — `wire`:

바꾸기 전:
```js
  sel.addEventListener("change", () => {
    // 프리셋을 바꾸면 base_url 입력을 비운다(보안 부록 S10) — 빈 값은 그 서비스의 기본 주소이고 회색 안내로 보인다.
    // 옛 서비스 주소에 새 서비스의 키가 실리지 않게 한다(서버도 저장·연결 테스트에서 호스트를 대조한다).
```
바꾼 뒤:
```js
  renderKeyPage();
  syncAddressLevel();
  sel.addEventListener("change", () => {
    // 프리셋을 바꾸면 base_url 입력을 비운다(보안 부록 S10) — 빈 값은 그 서비스의 기본 주소이고 회색 안내로 보인다.
    // 옛 서비스 주소에 새 서비스의 키가 실리지 않게 한다(서버도 저장·연결 확인에서 호스트를 대조한다).
```

api_view.js — `wire`:

바꾸기 전:
```js
    renderPresetNote();
```
바꾼 뒤:
```js
    renderPresetNote();
    renderKeyPage();
    syncAddressLevel();
    modelList = [];                  // 다른 서비스의 모델 목록은 쓸 수 없다 — [연결 확인]을 다시
    renderModelPick();
```

api_view.js — `wire`:

바꾸기 전:
```js
  document.getElementById("api-sampling-defaults").addEventListener("click", resetSamplingDefaults);
  document.getElementById("api-model-pick").addEventListener("change", (e) => {
    if (!e.target.value) return;
    const model = document.getElementById("api-model");
    model.value = e.target.value;
    model.dispatchEvent(new Event("input", { bubbles: true }));   // dirty 판정 즉시
  });
```
바꾼 뒤:
```js
  document.getElementById("api-sampling-defaults").addEventListener("click", resetSamplingDefaults);
```

api_view.js — `presetName`:

바꾸기 전:
```js
  return p ? p.base_url : "";
```
바꾼 뒤:
```js
  return p ? p.base_url : "";
}

/** 프리셋 키 → 화면 이름(목록이 없으면 키 그대로). */
function presetName(key) {
  const p = presets.find((x) => x.key === key);
  return p ? t(p.label) : key;
}

/** '키 받는 곳 ↗' 링크를 지금 서비스의 키 페이지로 맞춘다 — 사용자 정의(없음)면 숨긴다. */
function renderKeyPage() {
  const link = document.getElementById("api-key-page");
  const sel = document.getElementById("api-preset");
  if (!link || !sel) return;
  const url = KEY_PAGES[sel.value] || "";
  link.hidden = !url;
  if (url) link.href = url;
}

/**
 * 주소(base_url) 칸은 고급이지만 '사용자 정의' 서비스는 주소가 꼭 있어야 한다 — 그때만 기본 화면에도 보인다(칸 묶음의 data-level을
 * 뗀다, 다른 서비스로 바꾸면 다시 고급). 숨긴 값 알림이 다시 세도록 oma:levels-changed를 쏜다.
 */
function syncAddressLevel() {
  const field = document.getElementById("api-base-url-field");
  const sel = document.getElementById("api-preset");
  if (!field || !sel) return;
  if (sel.value === "custom") field.removeAttribute("data-level");
  else field.setAttribute("data-level", "advanced");
  window.dispatchEvent(new CustomEvent("oma:levels-changed"));
}

/**
 * 기본 화면 모델 고르기(#api-model-pick)를 다시 그린다 — [연결 확인] 전에는 지금 모델 하나(없으면 안내 항목), 그 뒤에는 받은 목록
 * (대화용을 앞에). 지금 모델(고급 '모델 ID 직접 입력' 칸 — 저장되는 값)이 목록에 없으면 맨 앞에 더한다. 모델 이름은 textContent로만.
 */
function renderModelPick() {
  const pick = document.getElementById("api-model-pick");
  if (!pick) return;
  const current = modelId();
  const chat = chatLikeModels(modelList);
  const rest = modelList.filter((m) => !chat.includes(m));
  const opts = [];
  if (!modelList.length) {
    opts.push(current ? optionEl(current, current) : optionEl("", t(PICK_AFTER_TEST), true));
  } else {
    if (!current) opts.push(optionEl("", t(PICK_MODEL), true));
    else if (!modelList.includes(current)) opts.push(optionEl(current, current));
    opts.push(optionEl("", chat.length ? t("— 대화용 모델 —") : t("— 모델 —"), true), ...chat.map((m) => optionEl(m, m)));
    if (chat.length && rest.length) opts.push(optionEl("", t("— 그 외(임베딩·음성·이미지 등) —"), true));
    opts.push(...rest.map((m) => optionEl(m, m)));
  }
  pick.replaceChildren(...opts);
  pick.value = current;
```

api_view.js — `applyPendingPreset`:

바꾸기 전:
```js
  renderPresetNote();
}
```
바꾼 뒤:
```js
  renderPresetNote();
  renderKeyPage();
  syncAddressLevel();
}
```


- [ ] **Step 6: 키 저장·삭제 안내, [연결 확인] 결과, 설정 반영(`apply`)·첫 전환 안내(`showSetupNote`)**

api_view.js — `saveKey`:

바꾸기 전:
```js
  if (!key) { log(t("[API] 키가 비어 있습니다"), "log-warning"); return; }
```
바꾼 뒤:
```js
  if (!key) { log(t("API 키를 넣은 뒤 [키 저장]을 누르세요"), "log-warning"); return; }
```

api_view.js — `saveKey`:

바꾸기 전:
```js
    log(t("[API] {0} 키 저장됨 ({1}) — 재시작 없이 다음 호출부터 적용", preset, r.hint ?? ""), "log-success");
  } catch (err) { log(t("[API] 키 저장 실패: {0}", tErr(err)), "log-error"); }
```
바꾼 뒤:
```js
    log(t("{0} 키를 저장했습니다 ({1}) — 다시 시작하지 않아도 다음 대화부터 씁니다", presetName(preset), r.hint ?? ""), "log-success");
  } catch (err) { log(t("API 키를 저장하지 못했습니다: {0}", tErr(err)), "log-error"); }
```

api_view.js — `deleteKey`:

바꾸기 전:
```js
  if (!window.confirm(t("{0} 서비스의 저장된 API 키를 삭제할까요?", preset))) return;
  try {
    await api.del(`/api/llm/api-key?preset=${encodeURIComponent(preset)}`);
    setKeyState(false, "");
    log(t("[API] {0} 키 삭제됨", preset), "log-success");
  } catch (err) { log(t("[API] 키 삭제 실패: {0}", tErr(err)), "log-error"); }
}

/** [연결 테스트] — POST /api/llm/test로 모델 목록을 받아 대화용 모델을 앞에 둔 드롭다운을 채운다. */
```
바꾼 뒤:
```js
  if (!window.confirm(t("{0} 서비스의 저장된 API 키를 삭제할까요?", presetName(preset)))) return;
  try {
    await api.del(`/api/llm/api-key?preset=${encodeURIComponent(preset)}`);
    setKeyState(false, "");
    log(t("{0} 키를 지웠습니다", presetName(preset)), "log-success");
  } catch (err) { log(t("API 키를 지우지 못했습니다: {0}", tErr(err)), "log-error"); }
}

/**
 * [연결 확인] — POST /api/llm/test로 모델 목록을 받아 기본 화면 모델 고르기(대화용이 앞)를 채운다. 실패는 서버의 쉬운 사유
 * (error_code별 error — Core/manager/routes/llm_api.py)만 보이고 서비스 원문(tech)은 '▸ 자세히'에. 요청 자체가 실패하면 쉬운
 * 한 줄과 '▸ 자세히'의 사유.
 */
```

api_view.js — `testConnection`:

바꾸기 전:
```js
  status.textContent = t("확인 중…");
```
바꾼 뒤:
```js
  status.className = "muted";
  status.textContent = t("확인 중…");
  fillMore("api-test-more", []);
```

api_view.js — `testConnection`:

바꾸기 전:
```js
    if (!r.ok) { status.textContent = t("실패: {0}", tMsg(r, "error")); return; }
    // 자동으로 첫 항목을 채우지 않는다 — datalist 자동완성은 "입력된 글자로 시작하는 항목"만 보여줘
    // 알파벳순 첫 모델(babbage-002)만 보이는 착시가 있었다(2026-09-10). 대신 드롭다운을 따로 둔다.
    const chat = chatLikeModels(r.models);
    const pick = document.getElementById("api-model-pick");
    pick.replaceChildren(
      optionEl("", chat.length ? t("— 대화용 모델 —") : t("— 모델 —"), true),
      ...chat.map((m) => optionEl(m, m)),
      ...(chat.length && chat.length < r.models.length ? [optionEl("", t("— 그 외(임베딩·음성·이미지 등) —"), true)] : []),
      ...r.models.filter((m) => !chat.includes(m)).map((m) => optionEl(m, m)));
    document.getElementById("api-model-pick-field").hidden = false;
    status.textContent = chat.length && chat.length < r.models.length
      ? t("연결됨 · 모델 {0}개 (대화용 {1}개)", r.models.length, chat.length)
      : t("연결됨 · 모델 {0}개", r.models.length);
  } catch (err) {
    status.textContent = t("실패: {0}", tErr(err));
```
바꾼 뒤:
```js
    if (!r.ok) {
      status.className = "log-error";
      status.textContent = t("실패: {0}", tMsg(r, "error"));
      fillMore("api-test-more", [tMsg(r, "tech")]);
      return;
    }
    // 자동으로 첫 항목을 고르지 않는다 — 고른 모델은 사용자가 정한다(목록에 지금 모델이 있으면 그대로 고른 채)
    modelList = Array.isArray(r.models) ? r.models : [];
    renderModelPick();
    const chat = chatLikeModels(modelList);
    status.textContent = chat.length && chat.length < modelList.length
      ? t("연결됨 · 모델 {0}개 (대화용 {1}개)", modelList.length, chat.length)
      : t("연결됨 · 모델 {0}개", modelList.length);
  } catch (err) {
    status.className = "log-error";
    status.textContent = t("실패: {0}", err && err.network ? tErr(err) : t("연결 확인을 마치지 못했습니다"));
    fillMore("api-test-more", [tErr(err)]);
```

api_view.js — `apply`:

바꾸기 전:
```js
  if (has("API_MODEL")) document.getElementById("api-model").value = String(data.API_MODEL);
```
바꾼 뒤:
```js
  if (has("API_MODEL")) {
    document.getElementById("api-model").value = String(data.API_MODEL);
    renderModelPick();               // 기본 화면 모델 고르기도 저장된 모델로
  }
```

api_view.js — `showSaveProblems` 위 주석:

바꾸기 전:
```js
 * 저장 결과(llm.js onSaved가 넘긴다) 중 "API 설정: …" 거부 사유를 연결 카드 아래 한 줄(#api-save-note)에 보인다 — base_url 등
```
바꾼 뒤:
```js
 * 저장 결과(llm.js onSaved가 넘긴다) 중 "API 설정: …" 거부 사유를 '외부 서비스' 카드 아래 한 줄(#api-save-note)에 보인다 — base_url 등
```


- [ ] **Step 7: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5a_task6.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "API 키를 넣은 뒤 [키 저장]을 누르세요",
    "ctx": "",
    "en": "Enter the API key, then press [Save key]"
  },
  {
    "ko": "API 키를 저장하지 못했습니다: {0}",
    "ctx": "",
    "en": "Couldn't save the API key: {0}"
  },
  {
    "ko": "API 키를 지우지 못했습니다: {0}",
    "ctx": "",
    "en": "Couldn't delete the API key: {0}"
  },
  {
    "ko": "[연결 확인]을 누르면 고를 수 있습니다",
    "ctx": "",
    "en": "Press [Check connection] to choose"
  },
  {
    "ko": "{0} 키를 저장했습니다 ({1}) — 다시 시작하지 않아도 다음 대화부터 씁니다",
    "ctx": "",
    "en": "Saved the {0} key ({1}) - it's used from the next message, no restart needed"
  },
  {
    "ko": "{0} 키를 지웠습니다",
    "ctx": "",
    "en": "Deleted the {0} key"
  },
  {
    "ko": "그래픽카드 메모리가 부족할 때 외부 서비스를 빌려 대화합니다",
    "ctx": "",
    "en": "Chats through an external service when graphics memory is short"
  },
  {
    "ko": "모델 ID 직접 입력",
    "ctx": "",
    "en": "Enter model ID"
  },
  {
    "ko": "모델을 고르세요",
    "ctx": "",
    "en": "Choose a model"
  },
  {
    "ko": "목록에 없는 모델은 ID를 직접 넣으세요",
    "ctx": "",
    "en": "For a model that isn't listed, type its ID"
  },
  {
    "ko": "비우면 서비스 기본 주소",
    "ctx": "",
    "en": "Leave empty for the service's default address"
  },
  {
    "ko": "쓴 만큼 요금이 나갑니다 — 홈에서 오늘·이번 달 사용량을 볼 수 있습니다.",
    "ctx": "",
    "en": "You pay for what you use - Home shows today's and this month's usage."
  },
  {
    "ko": "연결 확인을 마치지 못했습니다",
    "ctx": "",
    "en": "The connection check didn't finish"
  },
  {
    "ko": "외부 서비스",
    "ctx": "카드 제목",
    "en": "External service"
  },
  {
    "ko": "외부 서비스 목록을 불러오지 못했습니다: {0}",
    "ctx": "",
    "en": "Couldn't load the list of external services: {0}"
  },
  {
    "ko": "외부 서비스 세부",
    "ctx": "",
    "en": "External service details"
  },
  {
    "ko": "자비스 모드까지 쓰려면 Claude Haiku 4.5·GPT-4.1 mini 정도 이상의 모델을 권합니다.",
    "ctx": "",
    "en": "For Jarvis mode too, we recommend a model at least as capable as Claude Haiku 4.5 or GPT-4.1 mini."
  },
  {
    "ko": "주소",
    "ctx": "",
    "en": "Address"
  },
  {
    "ko": "키 받는 곳 ↗",
    "ctx": "",
    "en": "Get a key ↗"
  },
  {
    "ko": "키를 넣고 [키 저장]을 누르세요",
    "ctx": "",
    "en": "Enter the key and press [Save key]"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 8: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — `125 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): Node ESM 문법 검사 — `tabs/llm/api_view.js`.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 외부 서비스 화면 — 기본 '외부 서비스' 카드(키 받는 곳·연결 확인·모델 고르기·요금 안내)와 고급 카드 넷, 사용자 정의 서비스의 주소 칸은 기본 화면

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 7: '목소리' 카드 — 사용·처리 장치·읽을 언어·말 속도·미리 듣기·'▸ 캐릭터 목소리 바꾸기', 고급 '목소리 그래픽카드'·'감정 분석'

목소리 구역은 지금 'TTS' 카드(TTS 사용: GPU 모드/CPU 모드/아니오 · 언어 설정(ko/ja… 코드) · 감정별 참조 음성 (원샷 클로닝)과 "PCM 권장" · 미리 들을 문장 · 말 속도("FFmpeg로…") · TTS GPU 선택)와 '감정분석' 카드(GPU 사용 · GPU 선택)가 늘 보인다. 스펙 §4-2대로 기본 화면은 '목소리' 카드 하나:
- 목소리 사용(예/아니오)과 처리 장치(그래픽카드 — 빠름 / CPU — 느림, 그래픽카드 메모리 안 씀) — **저장되는 `TTS_MODE`(0 끄기·1 그래픽카드·2 CPU)는 그대로**이고 화면만 두 칸으로 나눈다(`currentTtsMode`·`setTtsMode`가 잇는다 — 저사양·원래대로 이벤트 처리는 그 두 함수를 그대로 쓴다). 목소리를 끄면 처리 장치·언어·말 속도가 잠기고, 처리 장치 고른 값은 남는다.
- 읽을 언어 — 값(코드)은 그대로, 글은 이름(자동·한국어·일본어·중국어·영어 — `util.js` `langName`). '한국어'는 언어 토글의 같은 말과 영어가 달라 문맥 번역(읽을 언어).
- 말 속도 — 느리게·빠르게 사이 슬라이더와 "1.00배" 칸, 쉬운 안내(FFmpeg 이름 빼기).
- 미리 들을 문장과 [미리 듣기](첫 감정 줄의 목소리 — `ref_audio.previewFirst`), 안내 한 줄.
- '▸ 캐릭터 목소리 바꾸기' 접기(`<details class="fold" id="tf-ref-fold">`) — 감정별 wav 줄(그 파일에서 하는 말·언어 이름·[미리 듣기]·[기본으로]), [전부 기본으로], 미리 들을 수 있는 파일 안내. 저장 경고가 붙으면 접기를 펼친다.

고급 카드 둘 — '목소리 그래픽카드'(처리 장치가 그래픽카드일 때만 고를 수 있다)·'감정 분석'(처리 장치 그래픽카드/CPU·그래픽카드 — 켜고 끄는 칸이 없어 전부 고급). 외부 서비스 안내 줄(`#tf-api-note`)도 새 이름으로. 서버의 미리 듣기 거절 문구("음성 합성(TTS)이 꺼져 있습니다 — TTS 사용을 GPU 모드나 CPU 모드로 바꾸고…")는 없어진 칸을 가리키므로 화면 이름으로 바꾼다(`routes/tts.py` — 거절 코드는 그대로).

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/util.js` (머리 주석, `langName`·`langOptionsHtml`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/preview.js` (머리 주석·import, `listenHtml`(옛 `sentenceHtml`)·`filesNoteHtml`·`speedHtml`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/ref_audio.js` (머리 주석·import, 줄 이름표·언어 이름, `previewFirst`, 경고 시 접기 펼치기)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter.js` (머리 주석·import, `init` 템플릿 — 카드 셋, 외부 서비스 안내, TTS 모드 ↔ 두 칸)
- Modify: `OpenMascotAI_Server/Core/manager/routes/tts.py` (미리 듣기 거절 문구)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (접기 모양 — 끝에 덧붙이기)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구). 기존 계약(`setTtsMode(2)`·`currentTtsMode() === 1`·`{ setTtsMode(mode); updateTtsUiState(); }`·`tf-ref-group`·`tf-ref-reset-all`·`const LANGUAGES = [...]`·미리 듣기·말 속도 바늘)은 그대로 통과해야 한다.

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_voice_card_basic_and_advanced_cards():
    """목소리·듣기 탭 목소리 구역(스펙 2026-10-13 control-panel-ui §4-2) — 기본 화면은 '목소리' 카드 하나: 목소리 사용(예/아니오)·처리 장치
    (그래픽카드 — 빠름 / CPU — 느림, 그래픽카드 메모리 안 씀 — 저장되는 TTS_MODE 0·1·2는 그대로, 두 라디오로 나눠 보일 뿐)·읽을 언어
    (코드 대신 이름)·말 속도("1.00배")·[미리 듣기](첫 감정 줄의 목소리)·'▸ 캐릭터 목소리 바꾸기' 접기(감정별 wav·그 파일에서 하는 말·
    언어, [기본으로]·[전부 기본으로] — 저장 경고가 생기면 펼친다). 고급 카드: '목소리 그래픽카드'·'감정 분석'(처리 장치·그래픽카드).
    옛 이름(TTS·GPU 모드·감정분석·참조 음성·원샷 클로닝·PCM 권장·FFmpeg·대사)은 화면 문구에 없다. 미리 듣기 거절 사유(서버)도 화면
    이름으로 — 없어진 'TTS 사용·GPU 모드' 칸을 가리키지 않는다."""
    tf = _read("tabs/ttsfilter.js")
    tpl = _fn_body(tf, "export function init(")
    voice = tpl[tpl.index('id="tf-voice-card"'):tpl.index('id="tf-tts-gpu-card"')]
    assert "data-level" not in voice[:voice.index(">")], "'목소리' 카드는 기본 화면"
    for needle in ('t("목소리")', 'settingAttrs("TTS_MODE")', 't("목소리 사용")', 'radioHtml("tf-voice-on", t("예"), "yes", false)',
                   'radioHtml("tf-voice-on", t("아니오"), "no", true)', 't("처리 장치")',
                   'radioHtml("tf-device", t("그래픽카드 — 빠름"), "1", true)',
                   'radioHtml("tf-device", t("CPU — 느림, 그래픽카드 메모리 안 씀"), "2", false)', 'settingAttrs("TTS_LANGUAGE")',
                   't("읽을 언어")', "langOptionsHtml(LANGUAGES)", "preview.speedHtml()", "preview.listenHtml()",
                   '<details class="fold" id="tf-ref-fold">', 't("캐릭터 목소리 바꾸기")', 'settingAttrs("TTS_REF_AUDIO_OVERRIDES")',
                   't("전부 기본으로")', "preview.filesNoteHtml()"):
        assert needle in voice, f"'목소리' 카드: {needle} 누락"
    adv = tpl[tpl.index('id="tf-tts-gpu-card"'):]
    assert adv.startswith('id="tf-tts-gpu-card" data-level="advanced">') and 'id="tf-emotion-card" data-level="advanced">' in adv
    for needle in ('t("목소리 그래픽카드")', 'settingAttrs("TTS_GPU_INDEX")', 't("감정 분석")', 'settingAttrs("FILTER_USE_GPU")',
                   'radioHtml("tf-filter-use", t("그래픽카드"), "yes", false)', 'settingAttrs("FILTER_GPU_INDEX")'):
        assert needle in adv, f"고급 카드: {needle} 누락"
    # 저장값은 예전 그대로(0 끄기·1 그래픽카드·2 CPU) — 두 라디오로 나눠 보이고 모을 때 다시 합친다
    cur = _fn_body(tf, "function currentTtsMode(")
    assert 'if (!getRadio("tf-voice-on")) return 0;' in cur and 'radios("tf-device")' in cur
    assert 'setRadio("tf-voice-on", m === 1 || m === 2);' in _fn_body(tf, "function setTtsMode(")
    assert 'getElementById("tf-device-group").disabled = !on;' in _fn_body(tf, "function updateTtsUiState(")
    assert 'for (const name of ["tf-voice-on", "tf-device"])' in tpl
    assert 'getElementById("tf-preview-play").addEventListener("click", refAudio.previewFirst)' in tpl
    names = _fn_body(_read("tabs/ttsfilter/util.js"), "export function langName(")
    for needle in ('t("자동")', 't("한국어", { ctx: "읽을 언어" })', 't("일본어")', 't("중국어")', 't("영어")'):
        assert needle in names, f"langName: {needle} 누락"
    pv = _read("tabs/ttsfilter/preview.js")
    speed = _fn_body(pv, "export function speedHtml(")
    for needle in ('settingAttrs("TTS_SPEED")', 't("느리게")', 't("빠르게")', 't("배")', "1.00배가 보통 빠르기입니다"):
        assert needle in speed, f"speedHtml: {needle} 누락"
    assert '<button id="tf-preview-play" class="tf-ref-preview">' in _fn_body(pv, "export function listenHtml(")
    ref = _read("tabs/ttsfilter/ref_audio.js")
    assert "langOptionsHtml(PROMPT_LANGS)" in ref and 't("기본으로")' in ref and 't("그 파일에서 하는 말")' in ref
    assert "preview.playPreview(refKeys[0], rowValues(refKeys[0]))" in _fn_body(ref, "export function previewFirst(")
    warn = _fn_body(ref, "export function showRefWarnings(")
    assert 'getElementById("tf-ref-fold")' in warn and "if (shown && fold) fold.open = true;" in warn, "경고 붙은 줄이 보이게 편다"
    assert "details.fold > summary::before" in _read_css("style.css")
    old = ("TTS", "GPU", "감정분석", "참조 음성", "원샷", "클로닝", "PCM", "FFmpeg", "대사")
    for rel in ("tabs/ttsfilter.js", "tabs/ttsfilter/preview.js", "tabs/ttsfilter/ref_audio.js", "tabs/ttsfilter/util.js"):
        for text in _t_literals(_read(rel)):
            for word in old:
                assert word not in text, f"{rel}: 옛 이름 {word!r} — {text[:60]}"
    route = _read_core(os.path.join("manager", "routes", "tts.py"))
    assert "'목소리 사용'을 [예]로 바꾸고 [설정 적용]을" in route and "TTS 사용을" not in route and "음성 합성(TTS)" not in route
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -k "voice_card_basic" -q -p no:cacheprovider`
Expected: FAIL — `1 failed, 125 deselected`(`id="tf-voice-card"`가 없다)

- [ ] **Step 3: 읽을 언어 이름(`util.js`)**

`OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/util.js`(Edit 도구):

util.js — 머리 주석·import·새 `langName`:

바꾸기 전:
```js
// TTS/필터 탭 공용 소형 유틸 — 라디오/셀렉트 HTML 조립·읽기·쓰기, 진릿값 해석.
// tabs/ttsfilter.js의 잡동사니 섹션을 그대로 옮겼다 (ref_audio.js도 함께 쓴다).
// EN: Small shared helpers — radio/select markup, read/write and truthy parsing (ttsfilter.js, ref_audio.js, memory.js).
// ──────────────────────────────────────────────────────────────────────────────
```
바꾼 뒤:
```js
// 목소리·듣기 탭 공용 소형 유틸 — 라디오/셀렉트 HTML 조립·읽기·쓰기, 진릿값 해석, 읽을 언어 이름(코드 → 쉬운 이름).
// tabs/ttsfilter.js의 잡동사니 섹션을 그대로 옮겼다 (ref_audio.js·llm/web_search.js·memory.js도 함께 쓴다).
// EN: Small shared helpers — radio/select markup, read/write, truthy parsing and spoken-language names (ttsfilter.js,
//     ref_audio.js, llm/web_search.js, memory.js).
// ──────────────────────────────────────────────────────────────────────────────
import { t } from "../../i18n.js";

/** 읽을 언어 코드 → 화면 이름(자동·한국어·일본어·중국어·영어). 모르는 코드는 그대로. '한국어'는 언어 토글의 같은 말과 영어가 달라
 *  문맥 번역(읽을 언어). */
export function langName(code) {
  switch (code) {
    case "auto": return t("자동");
    case "ko": return t("한국어", { ctx: "읽을 언어" });
    case "ja": return t("일본어");
    case "zh": return t("중국어");
    case "en": return t("영어");
    default: return String(code);
  }
}

/** 언어 코드 배열을 option 목록 HTML로 — 값은 코드(저장되는 값 그대로), 글은 langName. */
export function langOptionsHtml(codes) {
  return codes.map((c) => `<option value="${c}">${langName(c)}</option>`).join("");
}

```


- [ ] **Step 4: 미리 듣기 줄·파일 안내·말 속도(`preview.js`)**

`sentenceHtml()`을 기본 화면 줄 `listenHtml()`([미리 듣기] 버튼 `#tf-preview-play` — 감정 줄 버튼과 같은 클래스라 요청·재생 중 잠금을 같이 받는다)과 접기 안 안내 `filesNoteHtml()`로 나누고, `speedHtml()`에 칸 표시·"배"·쉬운 안내를 넣는다(Edit 도구, 위에서 아래 순서).

preview.js — 머리 주석:

바꾸기 전:
```js
// TTS 탭 — 참조 음성 미리 듣기(보고서 F18, 결정 G6)와 말 속도(F24). 설명서 server/tts-filter-rag.md "미리 듣기"·"말 속도" 절의 화면.
//   · 미리 듣기: 감정 행마다 [미리 듣기](ref_audio.js가 단다) → 그 행의 지금 값(사용자 지정 행은 파일·대사·언어, 기본 행·파일을
```
바꾼 뒤:
```js
// 목소리·듣기 탭 '목소리' 카드 — 미리 듣기(보고서 F18, 결정 G6)와 말 속도(F24). 설명서 server/tts-filter-rag.md "미리 듣기"·"말 속도" 절.
//   · 기본 화면의 "미리 들을 문장" 줄과 [미리 듣기](listenHtml — 첫 감정 줄의 목소리로, ttsfilter.js가 ref_audio.previewFirst에
//     잇는다), '▸ 캐릭터 목소리 바꾸기' 안 감정 줄마다 [미리 듣기](ref_audio.js가 단다)와 미리 들을 수 있는 파일 안내(filesNoteHtml).
//   · 미리 듣기: [미리 듣기] → 그 줄의 지금 값(사용자 지정 행은 파일·대사·언어, 기본 행·파일을
```

preview.js — 머리 주석:

바꾸기 전:
```js
//   · 말 속도: 0.8~1.3, 0.05 단계, 기본 1.0 — 슬라이더와 숫자 칸이 같은 값을 가리키고 TTS_SPEED로 저장된다([설정 적용], 재시작 필요).
//     숫자 칸은 num_field 규칙(서버 NUMBER_RULES["TTS_SPEED"]와 같은 범위)으로 보고, 바꾼 값이 범위 밖이면 적용을 막는다.
// 부르는 곳: tabs/ttsfilter.js(speedHtml·sentenceHtml·init·collectSpeed·applySpeed·speedProblems·markSpeedSaved)와
// tabs/ttsfilter/ref_audio.js(행의 [미리 듣기] → playPreview).
// EN: Reference-voice preview and speaking speed for the TTS tab — POST /api/tts/preview with the row's unsaved values, the
```
바꾼 뒤:
```js
//   · 말 속도: 0.8~1.3, 0.05 단계, 기본 1.0 — 슬라이더(느리게–빠르게)와 숫자 칸("1.00배")이 같은 값을 가리키고 TTS_SPEED로
//     저장된다([설정 적용], 재시작 필요). 숫자 칸은 num_field 규칙(서버 NUMBER_RULES["TTS_SPEED"]와 같은 범위)으로 보고, 바꾼 값이
//     범위 밖이면 적용을 막는다.
// 부르는 곳: tabs/ttsfilter.js(speedHtml·listenHtml·filesNoteHtml·init·collectSpeed·applySpeed·speedProblems·markSpeedSaved)와
// tabs/ttsfilter/ref_audio.js(줄의 [미리 듣기] → playPreview).
// EN: Voice preview and speaking speed for the voice card — POST /api/tts/preview with the row's unsaved values, the
```

preview.js — import 줄:

바꾸기 전:
```js
import { fetchFile } from "../../download.js";
```
바꾼 뒤:
```js
import { fetchFile } from "../../download.js";
import { settingAttrs } from "../../levels.js";
```

preview.js — `sentenceHtml`:

바꾸기 전:
```js
/** 감정별 참조 음성 묶음 아래에 넣는 미리 듣기 줄 — 문장 칸·재생기·상태 줄·안내. 고정 문구뿐. */
export function sentenceHtml() {
  return `
          <div class="row tf-preview-row">
            <label for="tf-preview-sentence">${t("미리 들을 문장")}</label>
            <input type="text" id="tf-preview-sentence" class="grow" maxlength="200" autocomplete="off"
                   placeholder="${t("비우면 정해 둔 인사말을 읽습니다")}">
            <audio id="tf-preview-audio" controls hidden></audio>
          </div>
          <div class="row"><span id="tf-preview-status" class="muted" role="status"></span></div>
          <div class="card-note">${t("미리 듣기는 저장하지 않은 파일·대사·언어와 아래 말 속도로 들려주고 아무것도 저장하지 않습니다. 서버와 TTS가 켜져 있어야 하고, 캐릭터가 대답하는 중에는 막힙니다. 미리 들을 수 있는 파일은 사용자 폴더, 내장 목소리 폴더, 지금 쓰는 참조 음성 폴더 안의 .wav뿐입니다 — 다른 곳의 파일은 문서 폴더처럼 사용자 폴더 안으로 옮긴 뒤 고르세요.")}</div>`;
}

/** 말 속도 묶음 — 슬라이더·숫자 칸(사유 줄)·안내. TTS가 꺼져 있으면 ttsfilter.js가 묶음을 잠근다. */
export function speedHtml() {
  return `
      <div class="row">
        <fieldset id="tf-speed-group" class="grow"><legend>${t(SPEED.label)}</legend>
          <div class="row">
            <input type="range" id="tf-speed" min="${SPEED.min}" max="${SPEED.max}" step="${SPEED.step}" value="${SPEED.def}"
                   aria-label="${t(SPEED.label)}">
            <input type="number" id="${SPEED.id}" min="${SPEED.min}" max="${SPEED.max}" step="${SPEED.step}" value="${SPEED.def.toFixed(2)}"
                   style="width:80px" aria-label="${t("말 속도 값")}" aria-describedby="${SPEED.id}-reason">
            <span class="num-reason" id="${SPEED.id}-reason"></span>
            <span class="muted grow">${t("0.8(느리게)부터 1.3(빠르게)까지, 기본 1.0입니다. 1.0이 아니면 문장마다 FFmpeg로 빠르기만 바꿉니다(음높이는 그대로).")}</span>
          </div>
```
바꾼 뒤:
```js
/** '목소리' 카드의 미리 듣기 줄 — 문장 칸·[미리 듣기](첫 감정 줄의 목소리 — ttsfilter.js가 배선)·재생기·상태 줄·안내. 고정 문구뿐. */
export function listenHtml() {
  return `
      <div class="row tf-preview-row">
        <label for="tf-preview-sentence">${t("미리 들을 문장")}</label>
        <input type="text" id="tf-preview-sentence" class="grow" maxlength="200" autocomplete="off"
               placeholder="${t("비우면 정해 둔 인사말을 읽습니다")}">
        <button id="tf-preview-play" class="tf-ref-preview">${t("미리 듣기")}</button>
        <audio id="tf-preview-audio" controls hidden></audio>
      </div>
      <div class="row"><span id="tf-preview-status" class="muted" role="status"></span></div>
      <div class="card-note">${t("미리 듣기는 아무것도 저장하지 않습니다. 서버가 켜져 있고 목소리를 쓰는 중이어야 하며, 캐릭터가 대답하는 중에는 잠시 기다려야 합니다.")}</div>`;
}

/** '▸ 캐릭터 목소리 바꾸기' 안에 넣는 안내 — 미리 들을 수 있는 파일 자리(서버가 그 밖의 파일은 거부한다). 고정 문구뿐. */
export function filesNoteHtml() {
  return `
          <div class="card-note">${t("미리 들을 수 있는 파일은 사용자 폴더, 기본 목소리 폴더, 지금 쓰는 목소리 파일의 폴더 안에 있는 .wav뿐입니다 — 다른 곳의 파일은 사용자 폴더(예: 문서) 안으로 옮긴 뒤 고르세요.")}</div>`;
}

/** 말 속도 묶음 — 느리게–빠르게 슬라이더·숫자 칸("1.00배", 사유 줄)·안내. 목소리를 끄면 ttsfilter.js가 묶음을 잠근다. */
export function speedHtml() {
  return `
      <div class="row">
        <fieldset id="tf-speed-group" class="grow" ${settingAttrs("TTS_SPEED")}><legend>${t(SPEED.label)}</legend>
          <div class="row">
            <span class="muted">${t("느리게")}</span>
            <input type="range" id="tf-speed" min="${SPEED.min}" max="${SPEED.max}" step="${SPEED.step}" value="${SPEED.def}"
                   aria-label="${t(SPEED.label)}">
            <span class="muted">${t("빠르게")}</span>
            <input type="number" id="${SPEED.id}" min="${SPEED.min}" max="${SPEED.max}" step="${SPEED.step}" value="${SPEED.def.toFixed(2)}"
                   style="width:80px" aria-label="${t("말 속도 값")}" aria-describedby="${SPEED.id}-reason"><span class="field-unit">${t("배")}</span>
            <span class="num-reason" id="${SPEED.id}-reason"></span>
          </div>
          <div class="card-note">${t("1.00배가 보통 빠르기입니다(0.80~1.30배). 빠르기만 바뀌고 목소리 높이는 그대로입니다.")}</div>
```


- [ ] **Step 5: 감정별 목소리 줄(`ref_audio.js`)**

ref_audio.js — 머리 주석:

바꾸기 전:
```js
// TTS/필터 탭 — 감정별 참조 음성(원샷 클로닝) 행 렌더·기본값 수신·수집/복원·저장 경고 표시
// (tabs/ttsfilter.js에서 분리). refKeys/refDefaults/PROMPT_LANGS는 이 모듈이 소유한다.
// 행마다 [미리 듣기](보고서 F18) — 그 행의 지금 값(rowValues)을 preview.js playPreview에 넘긴다(저장하지 않은 값 그대로).
// EN: Per-emotion reference voice rows (one-shot cloning) for the TTS/filter tab — renders rows, loads server
//     defaults, collects/applies TTS_REF_AUDIO_OVERRIDES, shows save warnings and wires each row's Preview button
//     (preview.js). Driven by ttsfilter.js.
```
바꾼 뒤:
```js
// 목소리 카드 '▸ 캐릭터 목소리 바꾸기'(스펙 2026-10-13 control-panel-ui §4-2) — 감정별 목소리 파일(wav)·그 파일에서 하는 말·언어
// 줄 렌더·기본값 수신·수집/복원·저장 경고 표시(tabs/ttsfilter.js에서 분리). refKeys/refDefaults/PROMPT_LANGS는 이 모듈이 소유한다.
// 줄마다 [미리 듣기](보고서 F18) — 그 줄의 지금 값(rowValues)을 preview.js playPreview에 넘긴다(저장하지 않은 값 그대로). 기본 화면의
// [미리 듣기]는 첫 감정 줄(previewFirst). 저장 경고가 생기면 접힌 칸을 펼쳐 그 줄이 보이게 한다.
// EN: Per-emotion character-voice rows (wav file, its spoken text, language) in the voice card's "Change the character's voice"
//     fold — renders rows, loads server defaults, collects/applies TTS_REF_AUDIO_OVERRIDES, shows save warnings (opening the
//     fold) and wires each row's Preview button (preview.js). Driven by ttsfilter.js.
```

ref_audio.js — import 줄:

바꾸기 전:
```js
import { optionsHtml, setSelect } from "./util.js";
```
바꾼 뒤:
```js
import { langOptionsHtml, setSelect } from "./util.js";
```

ref_audio.js — `refRowHtml`:

바꾸기 전:
```js
            <input type="text" id="tf-ref-text-${key}" class="grow" placeholder="${t("참조 음성의 대사")}">
            <select id="tf-ref-lang-${key}">${optionsHtml(PROMPT_LANGS)}</select>
            <span id="tf-ref-badge-${key}" class="muted">${t("기본")}</span>
            <button id="tf-ref-preview-${key}" class="tf-ref-preview">${t("미리 듣기")}</button>
            <button id="tf-ref-reset-${key}" disabled>${t("기본값")}</button>
```
바꾼 뒤:
```js
            <input type="text" id="tf-ref-text-${key}" class="grow" placeholder="${t("그 파일에서 하는 말")}">
            <select id="tf-ref-lang-${key}">${langOptionsHtml(PROMPT_LANGS)}</select>
            <span id="tf-ref-badge-${key}" class="muted">${t("기본")}</span>
            <button id="tf-ref-preview-${key}" class="tf-ref-preview">${t("미리 듣기")}</button>
            <button id="tf-ref-reset-${key}" disabled>${t("기본으로")}</button>
```

ref_audio.js — `renderRefRows`:

바꾸기 전:
```js
    document.getElementById(`tf-ref-path-${key}`).setAttribute("aria-label", t("{0} 참조 음성 파일", label));
    document.getElementById(`tf-ref-text-${key}`).setAttribute("aria-label", t("{0} 참조 음성 대사", label));
    document.getElementById(`tf-ref-lang-${key}`).setAttribute("aria-label", t("{0} 대사 언어", label));
    const listen = document.getElementById(`tf-ref-preview-${key}`);
    listen.setAttribute("aria-label", t("{0} 미리 듣기", label));
    listen.title = t("이 줄의 참조 음성으로 만든 목소리를 바로 들려줍니다(저장하지 않은 값 그대로, 아무것도 저장하지 않음)");
```
바꾼 뒤:
```js
    document.getElementById(`tf-ref-path-${key}`).setAttribute("aria-label", t("{0} 목소리 파일", label));
    document.getElementById(`tf-ref-text-${key}`).setAttribute("aria-label", t("{0} 목소리 파일에서 하는 말", label));
    document.getElementById(`tf-ref-lang-${key}`).setAttribute("aria-label", t("{0} 말한 언어", label));
    const listen = document.getElementById(`tf-ref-preview-${key}`);
    listen.setAttribute("aria-label", t("{0} 미리 듣기", label));
    listen.title = t("이 줄의 목소리 파일로 만든 목소리를 바로 들려줍니다(저장하지 않은 값 그대로, 아무것도 저장하지 않습니다)");
```

ref_audio.js — `loadRefDefaults`:

바꾸기 전:
```js
    const message = t("참조 음성 기본값을 불러오지 못했습니다: {0}", tErr(err));
```
바꾼 뒤:
```js
    const message = t("기본 목소리 정보를 불러오지 못했습니다: {0}", tErr(err));
```

ref_audio.js — `previewFirst`:

바꾸기 전:
```js
/** 행에 경로·대사·언어를 넣고 사용자 지정/기본 상태(배지·회색·[기본값] 활성)를 맞춘다. */
```
바꾼 뒤:
```js
/** 기본 화면 [미리 듣기] — 첫 감정 줄(보통 '기본')의 지금 값으로 미리 듣는다(preview.js — 요청·재생 중이면 무시). */
export function previewFirst() {
  if (refKeys.length) preview.playPreview(refKeys[0], rowValues(refKeys[0]));
}

/** 행에 경로·대사·언어를 넣고 사용자 지정/기본 상태(배지·회색·[기본으로] 활성)를 맞춘다. */
```

ref_audio.js — `resetAllRefRows` 위 주석:

바꾸기 전:
```js
// "전부 기본값" 버튼 — 모든 행을 서버 기본값으로 되돌린다 (기존 init의 클릭 핸들러 본문)
/** [전부 기본값] — 모든 행을 서버 기본값으로 되돌린다. */
```
바꾼 뒤:
```js
// "전부 기본으로" 버튼 — 모든 행을 서버 기본값으로 되돌린다 (기존 init의 클릭 핸들러 본문)
/** [전부 기본으로] — 모든 행을 서버 기본값으로 되돌린다. */
```

ref_audio.js — `showRefWarnings`:

바꾸기 전:
```js
  }
  /** 감정 key 행의 경고 칸에 문구를 덧붙인다. */
```
바꾼 뒤:
```js
  }
  let shown = false;
  /** 감정 key 행의 경고 칸에 문구를 덧붙인다. */
```

ref_audio.js — `showRefWarnings`:

바꾸기 전:
```js
    el.textContent = el.textContent ? `${el.textContent} · ${msg}` : msg;
```
바꾼 뒤:
```js
    el.textContent = el.textContent ? `${el.textContent} · ${msg}` : msg;
    shown = true;
```

ref_audio.js — `showRefWarnings`:

바꾸기 전:
```js
    while ((m = re.exec(String(w))) !== null) add(m[1], m[2].trim());
  }
}
```
바꾼 뒤:
```js
    while ((m = re.exec(String(w))) !== null) add(m[1], m[2].trim());
  }
  // 경고가 붙은 줄은 접힌 '캐릭터 목소리 바꾸기' 안에 있다 — 펼쳐 보인다
  const fold = document.getElementById("tf-ref-fold");
  if (shown && fold) fold.open = true;
}
```


- [ ] **Step 6: '목소리' 카드와 고급 카드 둘(`ttsfilter.js`)**

머리 주석·import(`settingAttrs`, `langOptionsHtml` — 쓰지 않게 된 `optionsHtml`·`TTS_MODES` 표는 지운다), `init` 템플릿, 라디오 배선(목소리 사용·처리 장치 둘 다 `updateTtsUiState`), 외부 서비스 안내 문구(`applyApiNote`), 종속 칸 잠금(`updateTtsUiState` — 처리 장치 묶음 더하기), `currentTtsMode`·`setTtsMode`를 고친다(Edit 도구, 위에서 아래 순서).

ttsfilter.js — 머리 주석:

바꾸기 전:
```js
// 목소리·듣기 탭의 목소리 구역(#ttsfilter-root — 예전 TTS/필터 탭) — TTS 모드·언어(장기기억 토글은 기억 탭으로 이동 2026-09-03,
// 웹 검색 사용은 대화 모델 탭으로 이동 2단계),
// TTS/필터 보조 GPU 슬롯 5개.
// 기존 PyQt 위젯(Ui/config_binding.py + Ui/system_controller.py + Ui/gpu_panel.py)의
// 규칙을 1:1로 옮겼다.
//   · TTS 모드 0=끄기 / 1=GPU / 2=CPU  (원본 TTSModeOff/Gpu/CpuButton)
//   · 켜짐(1·2)이면 언어 그룹 활성, GPU 모드(1)일 때만 TTS GPU 슬롯 그룹 활성
```
바꾼 뒤:
```js
// 목소리·듣기 탭의 목소리 구역(#ttsfilter-root — 예전 TTS/필터 탭, 스펙 2026-10-13 control-panel-ui §4-2) — 기본 화면은 '목소리'
// 카드(사용·처리 장치·읽을 언어·말 속도·미리 듣기·'▸ 캐릭터 목소리 바꾸기' 접기), 고급 화면('고급 설정 보기')에 '목소리 그래픽카드'와
// '감정 분석'(처리 장치·그래픽카드 — 켜고 끄는 칸이 없어 전부 고급) 카드. 칸마다 levels.js settingAttrs로 설정 키 표시를 단다.
// (장기기억 토글은 기억 탭으로 이동 2026-09-03, 웹 검색 사용은 대화 모델 탭으로 이동 2단계.)
// 기존 PyQt 위젯(Ui/config_binding.py + Ui/system_controller.py + Ui/gpu_panel.py)의
// 규칙을 1:1로 옮겼다.
//   · 저장되는 TTS 모드는 예전 그대로 0=끄기 / 1=GPU / 2=CPU (원본 TTSModeOff/Gpu/CpuButton) — 화면은 '목소리 사용'(예/아니오)과
//     '처리 장치'(그래픽카드 — 빠름 / CPU — 느림, 그래픽카드 메모리 안 씀)로 나눠 보이고 currentTtsMode·setTtsMode가 잇는다
//   · 켜짐(1·2)이면 처리 장치·언어·말 속도 그룹 활성, 그래픽카드(1)일 때만 목소리 그래픽카드 슬롯 그룹 활성
```

ttsfilter.js — 머리 주석·import·상수:

바꾸기 전:
```js
//   · 보조 GPU 슬롯은 ttsfilter/aux_gpu.js, 참조 음성은 ttsfilter/ref_audio.js,
//     라디오/셀렉트 소형 유틸은 ttsfilter/util.js (하위 모듈; UI·동작 불변)
//   · 참조 음성 [미리 듣기](보고서 F18)와 말 속도(TTS_SPEED, F24 — 0.8~1.3 슬라이더·숫자 칸, 적용 전 검사)는 ttsfilter/preview.js.
//     말 속도 묶음은 언어 묶음처럼 TTS가 꺼져 있으면 잠근다(값은 그대로 저장된다).
// EN: Voice part of the voice & listening tab (#ttsfilter-root, formerly the TTS/filter tab) — TTS mode/language, reference
//     voices (with preview), speaking speed and emotion-filter GPU; aux GPU
//     slots live in ttsfilter/aux_gpu.js, preview/speed in ttsfilter/preview.js (web search → tabs/llm/web_search.js,
//     RAG test → tabs/logs.js).
//     main.js calls init/applyConfig/collectConfig/validateConfig/onSaved.
// ──────────────────────────────────────────────────────────────────────────────
import { on } from "../ws.js";
import * as auxGpu from "./ttsfilter/aux_gpu.js";
import * as preview from "./ttsfilter/preview.js";
import * as refAudio from "./ttsfilter/ref_audio.js";
import { radioHtml, optionsHtml, radios, getRadio, setRadio, setSelect, truthy } from "./ttsfilter/util.js";
import { t } from "../i18n.js";

// 언어 콤보 항목 — ONNX 프론트엔드 SUPPORTED_LANGUAGES 기준("cn"은 없다, "zh"가 맞다 — 2026-08-20)
const LANGUAGES = ["auto", "ko", "ja", "zh", "en"];

// TTS 모드 라디오 — 라벨은 원본 .ui 문구(원문 키 — 그릴 때 t(label)), value는 저장되는 TTS_MODE 값
const TTS_MODES = [
  { value: "1", label: "GPU 모드" }, // loc-key
  { value: "2", label: "CPU 모드" }, // loc-key
  { value: "0", label: "아니오", checked: true },   // loc-key — .ui 기본 체크 = 끄기
];
```
바꾼 뒤:
```js
//   · 보조 GPU 슬롯은 ttsfilter/aux_gpu.js, 캐릭터 목소리(감정별 wav) 줄은 ttsfilter/ref_audio.js,
//     라디오/셀렉트·읽을 언어 이름 소형 유틸은 ttsfilter/util.js (하위 모듈)
//   · [미리 듣기](보고서 F18 — 기본 화면 줄은 첫 감정 줄의 목소리)와 말 속도(TTS_SPEED, F24 — 0.8~1.3 슬라이더·숫자 칸 "1.00배",
//     적용 전 검사)는 ttsfilter/preview.js. 말 속도 묶음은 언어 묶음처럼 목소리를 끄면 잠근다(값은 그대로 저장된다).
// EN: Voice part of the voice & listening tab (#ttsfilter-root, formerly the TTS/filter tab) — basic: the voice card (use +
//     processor split of the saved TTS mode, language, speed, preview, "Change the character's voice" fold); advanced: the
//     voice graphics card and emotion analysis cards. Aux GPU slots live in ttsfilter/aux_gpu.js, preview/speed in
//     ttsfilter/preview.js (web search → tabs/llm/web_search.js, RAG test → tabs/logs.js).
//     main.js calls init/applyConfig/collectConfig/validateConfig/onSaved.
// ──────────────────────────────────────────────────────────────────────────────
import { on } from "../ws.js";
import { settingAttrs } from "../levels.js";
import * as auxGpu from "./ttsfilter/aux_gpu.js";
import * as preview from "./ttsfilter/preview.js";
import * as refAudio from "./ttsfilter/ref_audio.js";
import { radioHtml, langOptionsHtml, radios, getRadio, setRadio, setSelect, truthy } from "./ttsfilter/util.js";
import { t } from "../i18n.js";

// 언어 콤보 항목 — ONNX 프론트엔드 SUPPORTED_LANGUAGES 기준("cn"은 없다, "zh"가 맞다 — 2026-08-20). 화면 이름은 util.langName
const LANGUAGES = ["auto", "ko", "ja", "zh", "en"];
```

ttsfilter.js — `init`:

바꾸기 전:
```js
    <div id="tf-api-note" class="muted" hidden>${t("LLM은 외부 API를 쓰지만 TTS·감정분석·음성인식은 이 PC에서 돌아갑니다. 그래픽카드 메모리가 부족하면 CPU 모드나 끄기를 선택하세요.")}</div>
    <div class="card">
      <div class="row"><h3>TTS</h3></div>
      <div class="row">
        <fieldset><legend>${t("TTS 사용")}</legend>
          ${TTS_MODES.map((m) => radioHtml("tf-mode", t(m.label), m.value, m.checked)).join("")}
        </fieldset>
      </div>
      <div class="row">
        <fieldset id="tf-lang-group" class="grow" disabled><legend>${t("언어 설정")}</legend>
          <div class="field"><label for="tf-language">${t("언어")}</label>
            <select id="tf-language">${optionsHtml(LANGUAGES)}</select></div>
        </fieldset>
      </div>
      <div class="row">
        <fieldset id="tf-ref-group" class="grow"><legend>${t("감정별 참조 음성 (원샷 클로닝)")}</legend>
          <div class="row">
            <span class="muted grow">${t("감정마다 참조 .wav(PCM 권장, 3~10초)와 그 음성의 대사·언어를 지정합니다. 비워 두면 내장 기본 음성을 씁니다.")}</span>
            <button id="tf-ref-reset-all">${t("전부 기본값")}</button>
          </div>
          <div id="tf-ref-rows"></div>
          ${preview.sentenceHtml()}
        </fieldset>
      </div>
      ${preview.speedHtml()}
      <div class="row">
        <fieldset id="tf-tts-gpu-group" class="grow" disabled><legend>${t("TTS GPU 선택")}</legend>
          ${auxGpu.auxSlotsHtml(auxGpu.AUX_TTS)}
        </fieldset>
      </div>
    </div>

    <div class="card">
      <h3>${t("감정분석")}</h3>
      <div class="row">
        <fieldset><legend>${t("GPU 사용")}</legend>
          ${radioHtml("tf-filter-use", t("GPU 사용"), "yes", false)}
          ${radioHtml("tf-filter-use", t("CPU 모드"), "no", true)}
        </fieldset>
      </div>
      <div class="row">
        <fieldset id="tf-filter-gpu-group" class="grow" disabled><legend>${t("GPU 선택")}</legend>
```
바꾼 뒤:
```js
    <div id="tf-api-note" class="muted" hidden>${t("대화는 외부 서비스로 처리하지만 목소리·감정 분석·음성 인식은 이 컴퓨터에서 처리합니다. 그래픽카드 메모리가 부족하면 처리 장치를 CPU로 바꾸거나 끄세요.")}</div>
    <div class="card" id="tf-voice-card">
      <div class="row card-head"><h3>${t("목소리")}</h3><span class="muted">${t("캐릭터가 소리 내어 말합니다")}</span></div>
      <div class="row">
        <fieldset ${settingAttrs("TTS_MODE")}><legend>${t("목소리 사용")}</legend>
          ${radioHtml("tf-voice-on", t("예"), "yes", false)}
          ${radioHtml("tf-voice-on", t("아니오"), "no", true)}
        </fieldset>
        <fieldset id="tf-device-group" disabled><legend>${t("처리 장치")}</legend>
          ${radioHtml("tf-device", t("그래픽카드 — 빠름"), "1", true)}
          ${radioHtml("tf-device", t("CPU — 느림, 그래픽카드 메모리 안 씀"), "2", false)}
        </fieldset>
      </div>
      <div class="row">
        <fieldset id="tf-lang-group" ${settingAttrs("TTS_LANGUAGE")} disabled><legend>${t("읽을 언어")}</legend>
          <select id="tf-language" aria-label="${t("읽을 언어")}">${langOptionsHtml(LANGUAGES)}</select>
        </fieldset>
      </div>
      ${preview.speedHtml()}
      ${preview.listenHtml()}
      <details class="fold" id="tf-ref-fold">
        <summary>${t("캐릭터 목소리 바꾸기")}</summary>
        <fieldset id="tf-ref-group" ${settingAttrs("TTS_REF_AUDIO_OVERRIDES")}>
          <div class="row">
            <span class="muted grow">${t("감정마다 3~10초짜리 wav 파일과 그 파일에서 하는 말·언어를 정합니다. 비워 두면 기본 목소리를 씁니다.")}</span>
            <button id="tf-ref-reset-all">${t("전부 기본으로")}</button>
          </div>
          <div id="tf-ref-rows"></div>
          ${preview.filesNoteHtml()}
        </fieldset>
      </details>
    </div>

    <div class="card" id="tf-tts-gpu-card" data-level="advanced">
      <h3>${t("목소리 그래픽카드")}</h3>
      <fieldset id="tf-tts-gpu-group" ${settingAttrs("TTS_GPU_INDEX")} disabled><legend>${t("목소리에 쓸 그래픽카드")}</legend>
        ${auxGpu.auxSlotsHtml(auxGpu.AUX_TTS)}
      </fieldset>
      <div class="card-note">${t("처리 장치가 그래픽카드일 때만 고를 수 있습니다.")}</div>
    </div>

    <div class="card" id="tf-emotion-card" data-level="advanced">
      <div class="row card-head"><h3>${t("감정 분석")}</h3><span class="muted">${t("대화의 감정을 읽어 캐릭터 표정을 고릅니다")}</span></div>
      <div class="row">
        <fieldset ${settingAttrs("FILTER_USE_GPU")}><legend>${t("처리 장치")}</legend>
          ${radioHtml("tf-filter-use", t("그래픽카드"), "yes", false)}
          ${radioHtml("tf-filter-use", "CPU", "no", true)}
        </fieldset>
      </div>
      <div class="row">
        <fieldset id="tf-filter-gpu-group" class="grow" ${settingAttrs("FILTER_GPU_INDEX")} disabled><legend>${t("그래픽카드")}</legend>
```

ttsfilter.js — `init`:

바꾸기 전:
```js
  document.getElementById("tf-ref-reset-all").addEventListener("click", refAudio.resetAllRefRows);
```
바꾼 뒤:
```js
  document.getElementById("tf-ref-reset-all").addEventListener("click", refAudio.resetAllRefRows);
  document.getElementById("tf-preview-play").addEventListener("click", refAudio.previewFirst);   // 기본 화면 [미리 듣기]
```

ttsfilter.js — `init`:

바꾸기 전:
```js
  radios("tf-mode").forEach((r) => r.addEventListener("change", updateTtsUiState));
```
바꾼 뒤:
```js
  for (const name of ["tf-voice-on", "tf-device"]) radios(name).forEach((r) => r.addEventListener("change", updateTtsUiState));
```

ttsfilter.js — `applyApiNote`:

바꾸기 전:
```js
  const text = t("LLM은 외부 API를 쓰지만 TTS·감정분석·음성인식은 이 PC에서 돌아갑니다. 그래픽카드 메모리가 부족하면 CPU 모드나 끄기를 선택하세요.");
```
바꾼 뒤:
```js
  const text = t("대화는 외부 서비스로 처리하지만 목소리·감정 분석·음성 인식은 이 컴퓨터에서 처리합니다. 그래픽카드 메모리가 부족하면 처리 장치를 CPU로 바꾸거나 끄세요.");
```

ttsfilter.js — `updateTtsUiState`:

바꾸기 전:
```js
// TTS가 켜져(GPU/CPU) 있으면 언어 그룹을, GPU 모드일 때만 TTS GPU 슬롯 그룹을 연다.
// 설정 로드(applyConfig)는 필터 설정도 함께 받으므로 TTS가 꺼져도 잠그지 않는다.
/** TTS 모드에 맞춰 언어 그룹(켜짐)·TTS GPU 슬롯 그룹(GPU 모드)의 disabled를 맞춘다. */
function updateTtsUiState() {
  const mode = currentTtsMode();
  const on = (mode === 1 || mode === 2);
  document.getElementById("tf-lang-group").disabled = !on;
  document.getElementById("tf-speed-group").disabled = !on;     // 말 속도도 언어처럼 TTS가 켜져 있을 때만 의미가 있다
  // 참조 음성 그룹은 TTS 모드와 무관하게 열어 둔다 — 저장(PUT)이 깨진 경로를 400으로 막으므로
  // TTS가 꺼진 상태에서도 [기본값]으로 행을 되돌릴 수 있어야 한다 (리뷰 2026-08-20).
```
바꾼 뒤:
```js
// 목소리를 쓰면(그래픽카드/CPU) 처리 장치·언어·말 속도 그룹을, 그래픽카드일 때만 목소리 그래픽카드 슬롯 그룹을 연다.
// 설정 로드(applyConfig)는 필터 설정도 함께 받으므로 목소리를 꺼도 감정 분석은 잠그지 않는다.
/** TTS 모드에 맞춰 처리 장치·언어·말 속도 그룹(켜짐)·목소리 그래픽카드 슬롯 그룹(그래픽카드)의 disabled를 맞춘다. */
function updateTtsUiState() {
  const mode = currentTtsMode();
  const on = (mode === 1 || mode === 2);
  document.getElementById("tf-device-group").disabled = !on;    // 처리 장치 선택은 남겨 둔다 — 다시 켜면 고른 장치로 돌아온다
  document.getElementById("tf-lang-group").disabled = !on;
  document.getElementById("tf-speed-group").disabled = !on;     // 말 속도도 언어처럼 목소리를 쓸 때만 의미가 있다
  // 캐릭터 목소리 줄은 TTS 모드와 무관하게 열어 둔다 — 저장(PUT)이 깨진 경로를 400으로 막으므로
  // 목소리를 끈 상태에서도 [기본으로]로 줄을 되돌릴 수 있어야 한다 (리뷰 2026-08-20).
```

ttsfilter.js — `syncFilterGpuSlots` 위 주석:

바꾸기 전:
```js
/** 감정분석 GPU 사용 라디오에 맞춰 필터 GPU 슬롯 그룹의 disabled를 맞춘다. */
```
바꾼 뒤:
```js
/** 감정 분석 처리 장치 라디오에 맞춰 감정 분석 그래픽카드 슬롯 그룹의 disabled를 맞춘다. */
```

ttsfilter.js — `currentTtsMode`:

바꾸기 전:
```js
/** 체크된 TTS 모드 라디오 값(0·1·2). */
function currentTtsMode() {
  const hit = radios("tf-mode").find((r) => r.checked);
  return hit ? parseInt(hit.value, 10) : 0;
}

/** TTS 모드 라디오를 값에 맞춰 체크한다(change 이벤트는 나지 않는다). */
function setTtsMode(mode) {
  const target = radios("tf-mode").find((r) => r.value === String(mode));
  if (target) target.checked = true;
```
바꾼 뒤:
```js
/** 저장되는 TTS 모드(0·1·2) — '목소리 사용'이 아니오면 0, 예면 '처리 장치' 값(1 그래픽카드·2 CPU). */
function currentTtsMode() {
  if (!getRadio("tf-voice-on")) return 0;
  const hit = radios("tf-device").find((r) => r.checked);
  return hit ? parseInt(hit.value, 10) : 1;
}

/** TTS 모드 값을 두 라디오에 나눠 체크한다(change 이벤트는 나지 않는다) — 0이면 처리 장치는 그대로 둔다. */
function setTtsMode(mode) {
  const m = parseInt(mode, 10);
  setRadio("tf-voice-on", m === 1 || m === 2);
  const device = radios("tf-device").find((r) => r.value === String(m));
  if (device) device.checked = true;
```


- [ ] **Step 7: 미리 듣기 거절 문구(서버)**

`OpenMascotAI_Server/Core/manager/routes/tts.py`(Edit 도구) — 상태 줄에 그대로 보이는 문구다. 거절 코드(`tts_off`·`tts_not_ready`·`tts_failed`)와 상태 코드는 그대로다(`tests/manager/test_tts_preview.py`가 코드로 본다).

tts.py — 머리 주석:

바꾸기 전:
```python
# 참조 음성 미리듣기 API(보고서 F18) — POST /api/tts/preview가 TTS 서버에 직접 합성을 요청해 wav를 돌려준다(말 속도 적용).
```
바꾼 뒤:
```python
# 목소리 미리 듣기 API(보고서 F18) — POST /api/tts/preview가 TTS 서버에 직접 합성을 요청해 wav를 돌려준다(말 속도 적용).
# 거절 사유는 관리 패널 '목소리' 카드의 상태 줄에 그대로 보이므로 화면 이름(목소리·목소리 사용·설정 적용)으로 쓴다
# (스펙 2026-10-13 control-panel-ui §4-2 — 옛 'TTS 사용·GPU 모드·CPU 모드' 칸은 없다).
```

tts.py — `_unavailable`:

바꾸기 전:
```python
            return _error(503, "tts_off", ui_fields("msg", "음성 합성(TTS)이 꺼져 있습니다 — TTS 사용을 GPU 모드나 CPU 모드로 "
                                                         "바꾸고 설정 적용 뒤 다시 시도하세요"))
        return _error(503, "tts_not_ready", ui_fields("msg", "음성 합성(TTS)이 아직 준비되지 않았습니다 — 잠시 뒤 다시 누르세요"))
    if sup.snapshot().get("tts") != "running":
        return _error(503, "tts_not_ready", ui_fields("msg", "음성 합성(TTS)이 아직 준비되지 않았습니다 — 잠시 뒤 다시 누르세요"))
```
바꾼 뒤:
```python
            return _error(503, "tts_off", ui_fields("msg", "목소리가 꺼져 있습니다 — '목소리 사용'을 [예]로 바꾸고 [설정 적용]을 "
                                                         "누른 뒤 다시 누르세요"))
        return _error(503, "tts_not_ready", ui_fields("msg", "목소리가 아직 준비되지 않았습니다 — 잠시 뒤 다시 누르세요"))
    if sup.snapshot().get("tts") != "running":
        return _error(503, "tts_not_ready", ui_fields("msg", "목소리가 아직 준비되지 않았습니다 — 잠시 뒤 다시 누르세요"))
```

tts.py — `build_router`:

바꾸기 전:
```python
            return _error(502, "tts_failed", ui_fields("msg", "음성 합성 서버가 미리듣기를 만들지 못했습니다 — {0}", reason))
```
바꾼 뒤:
```python
            return _error(502, "tts_failed", ui_fields("msg", "목소리를 만들지 못했습니다 — {0}", reason))
```


- [ ] **Step 8: 접기 모양(CSS)**

`OpenMascotAI_Server/Ui/web/css/style.css` 끝에 덧붙인다(Edit 도구). 펼침 표시는 '▸ 자세히'처럼 글자 하나이고 화면 낭독기는 읽지 않는다(`content: "▸" / ""`).

style.css 끝에 덧붙인다:

```css

/* 목소리 카드 '▸ 캐릭터 목소리 바꾸기' 접기(tabs/ttsfilter.js — 스펙 2026-10-13 control-panel-ui §4-2). 펼침 표시는 '▸ 자세히'처럼
   글자 하나(화면 낭독기는 읽지 않는다), 글 크기는 본문 그대로 */
details.fold { margin-top: 10px; }
details.fold > summary { cursor: pointer; list-style: none; font-weight: 600; }
details.fold > summary::-webkit-details-marker { display: none; }
details.fold > summary::before { content: "▸" / ""; display: inline-block; width: 1.1em; }
details.fold[open] > summary::before { content: "▾" / ""; }
details.fold > fieldset { margin-top: 8px; }
```


- [ ] **Step 9: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5a_task7.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "1.00배가 보통 빠르기입니다(0.80~1.30배). 빠르기만 바뀌고 목소리 높이는 그대로입니다.",
    "ctx": "",
    "en": "1.00x is normal speed (0.80-1.30x). Only the speed changes; the pitch stays the same."
  },
  {
    "ko": "CPU — 느림, 그래픽카드 메모리 안 씀",
    "ctx": "",
    "en": "CPU - slower, doesn't use graphics memory"
  },
  {
    "ko": "{0} 말한 언어",
    "ctx": "",
    "en": "Language of the {0} voice file"
  },
  {
    "ko": "{0} 목소리 파일",
    "ctx": "",
    "en": "{0} voice file"
  },
  {
    "ko": "{0} 목소리 파일에서 하는 말",
    "ctx": "",
    "en": "What is said in the {0} voice file"
  },
  {
    "ko": "감정마다 3~10초짜리 wav 파일과 그 파일에서 하는 말·언어를 정합니다. 비워 두면 기본 목소리를 씁니다.",
    "ctx": "",
    "en": "For each emotion, choose a 3-10 second wav file, what is said in it and its language. Leave it empty to use the default voice."
  },
  {
    "ko": "그 파일에서 하는 말",
    "ctx": "",
    "en": "What is said in the file"
  },
  {
    "ko": "그래픽카드",
    "ctx": "",
    "en": "Graphics card"
  },
  {
    "ko": "그래픽카드 — 빠름",
    "ctx": "",
    "en": "Graphics card - fast"
  },
  {
    "ko": "기본 목소리 정보를 불러오지 못했습니다: {0}",
    "ctx": "",
    "en": "Couldn't load the default voice information: {0}"
  },
  {
    "ko": "기본으로",
    "ctx": "",
    "en": "Reset to default"
  },
  {
    "ko": "느리게",
    "ctx": "",
    "en": "Slower"
  },
  {
    "ko": "대화는 외부 서비스로 처리하지만 목소리·감정 분석·음성 인식은 이 컴퓨터에서 처리합니다. 그래픽카드 메모리가 부족하면 처리 장치를 CPU로 바꾸거나 끄세요.",
    "ctx": "",
    "en": "Chat goes through the external service, but voice, emotion analysis and speech recognition run on this computer. If graphics memory is short, switch them to CPU or turn them off."
  },
  {
    "ko": "대화의 감정을 읽어 캐릭터 표정을 고릅니다",
    "ctx": "",
    "en": "Reads the mood of the chat to choose the character's expression"
  },
  {
    "ko": "목소리 그래픽카드",
    "ctx": "",
    "en": "Voice graphics card"
  },
  {
    "ko": "목소리 사용",
    "ctx": "",
    "en": "Use voice"
  },
  {
    "ko": "목소리가 꺼져 있습니다 — '목소리 사용'을 [예]로 바꾸고 [설정 적용]을 누른 뒤 다시 누르세요",
    "ctx": "",
    "en": "The voice is off - set 'Use voice' to [Yes], press [Apply settings], then try again"
  },
  {
    "ko": "목소리가 아직 준비되지 않았습니다 — 잠시 뒤 다시 누르세요",
    "ctx": "",
    "en": "The voice isn't ready yet - try again in a moment"
  },
  {
    "ko": "목소리를 만들지 못했습니다 — {0}",
    "ctx": "",
    "en": "Couldn't make the voice - {0}"
  },
  {
    "ko": "목소리에 쓸 그래픽카드",
    "ctx": "",
    "en": "Graphics card for the voice"
  },
  {
    "ko": "미리 듣기는 아무것도 저장하지 않습니다. 서버가 켜져 있고 목소리를 쓰는 중이어야 하며, 캐릭터가 대답하는 중에는 잠시 기다려야 합니다.",
    "ctx": "",
    "en": "Preview saves nothing. The server must be running with the voice turned on, and while the character is answering you need to wait a moment."
  },
  {
    "ko": "미리 들을 수 있는 파일은 사용자 폴더, 기본 목소리 폴더, 지금 쓰는 목소리 파일의 폴더 안에 있는 .wav뿐입니다 — 다른 곳의 파일은 사용자 폴더(예: 문서) 안으로 옮긴 뒤 고르세요.",
    "ctx": "",
    "en": "Only .wav files inside your user folder, the default voice folder or the folder of a voice file in use can be previewed - move other files into your user folder (for example Documents) first, then choose them."
  },
  {
    "ko": "배",
    "ctx": "",
    "en": "x"
  },
  {
    "ko": "빠르게",
    "ctx": "",
    "en": "Faster"
  },
  {
    "ko": "영어",
    "ctx": "",
    "en": "English"
  },
  {
    "ko": "이 줄의 목소리 파일로 만든 목소리를 바로 들려줍니다(저장하지 않은 값 그대로, 아무것도 저장하지 않습니다)",
    "ctx": "",
    "en": "Plays the voice made from this row's voice file right away (unsaved values as they are; nothing is saved)"
  },
  {
    "ko": "일본어",
    "ctx": "",
    "en": "Japanese"
  },
  {
    "ko": "읽을 언어",
    "ctx": "",
    "en": "Speaking language"
  },
  {
    "ko": "전부 기본으로",
    "ctx": "",
    "en": "Reset all to default"
  },
  {
    "ko": "중국어",
    "ctx": "",
    "en": "Chinese"
  },
  {
    "ko": "처리 장치",
    "ctx": "",
    "en": "Runs on"
  },
  {
    "ko": "처리 장치가 그래픽카드일 때만 고를 수 있습니다.",
    "ctx": "",
    "en": "Available only when the voice runs on the graphics card."
  },
  {
    "ko": "캐릭터 목소리 바꾸기",
    "ctx": "",
    "en": "Change the character's voice"
  },
  {
    "ko": "캐릭터가 소리 내어 말합니다",
    "ctx": "",
    "en": "The character speaks out loud"
  },
  {
    "ko": "한국어",
    "ctx": "읽을 언어",
    "en": "Korean"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 10: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — `126 passed`

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_tts_preview.py -q -p no:cacheprovider`
Expected: PASS(문구만 바뀌었다)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): Node ESM 문법 검사 — `tabs/ttsfilter.js`·`tabs/ttsfilter/preview.js`·`tabs/ttsfilter/ref_audio.js`·`tabs/ttsfilter/util.js`.

- [ ] **Step 11: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter.js OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/preview.js OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/ref_audio.js OpenMascotAI_Server/Ui/web/js/tabs/ttsfilter/util.js OpenMascotAI_Server/Core/manager/routes/tts.py OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 목소리 카드 — 사용·처리 장치·읽을 언어·말 속도(배)·미리 듣기·'캐릭터 목소리 바꾸기' 접기, 고급 '목소리 그래픽카드'·'감정 분석' 카드, 미리 듣기 거절 문구를 화면 이름으로

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 8: '듣기' 카드 — 음성 인식 사용·캐릭터 앱에서 말 거는 법·설치 안 된 정확한 모델 경고, 고급 '음성 인식 세부'

음성 인식 구역은 지금 '음성인식 (Qwen3-ASR)' 카드(음성인식 사용·모델 선택 "Qwen3-ASR-0.6B (기본, 약 1GB)"·GPU 선택)와 '1.7B 모델 다운로드 (선택)' 카드가 늘 보인다. 스펙 §4-2대로 기본 화면은 '듣기' 카드 하나 — 음성 인식 사용(예/아니오), 상태(홈과 같은 낱말), 캐릭터 앱에서 말 거는 법("말을 걸려면 캐릭터 앱 트레이 메뉴의 '마이크'를 켜세요. 내 목소리에만 반응하게 하려면 캐릭터 앱 설정 '음성' 탭의 '내 목소리만 듣기'에서 목소리를 등록하세요." — 화면 이름은 `client_screens.js`에 더하고, 영어는 캐릭터 앱 번역 표와 같은 Microphone·Voice·Respond to my voice only). 고급 '음성 인식 세부' 카드에 모델 크기(기본 모델 (약 1GB) / 정확한 모델 (약 2.5GB) — 저장값 `0.6b`·`1.7b`는 그대로)·[정확한 모델 받기](따로 있던 다운로드 카드를 합쳤다)·그래픽카드. 설치 안 된 정확한 모델이 저장돼 있으면(이대로 켜면 서버가 시작되지 않는다) 경고 줄은 음성 인식을 켜는 곳인 기본 화면 '듣기' 카드에 둔다 — "'고급 설정 보기'를 켜고 '음성 인식 세부'에서 받거나 기본 모델로 바꾸세요".

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/client_screens.js` (머리 주석, 이름 셋)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/asr.js` (머리 주석·import, `MODELS` 이름, `init` 템플릿 — 카드 둘, 주석, 정확한 모델 안내 문구)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구). 기존 계약(`asr17Installed !== true`·`opt.disabled = missing`·`asr-model-note`·저사양 이벤트 바늘·`serviceState(raw).word`)은 그대로 통과해야 한다. 캐릭터 앱 화면 이름의 영어가 캐릭터 앱 번역 표(`OpenMascotAI_Client/Assets/Resources/Localization/en.json`)와 같은지도 본다.

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_listen_card_basic_and_advanced_details():
    """목소리·듣기 탭 음성 인식 구역(스펙 2026-10-13 control-panel-ui §4-2) — 기본 화면은 '듣기' 카드: 음성 인식 사용(예/아니오)·상태(홈과
    같은 낱말)·캐릭터 앱에서 말 거는 법(트레이 '마이크', 설정 '음성' 탭의 '내 목소리만 듣기' — 이름은 client_screens.js, 영어는 캐릭터 앱
    번역 표와 같은 말)·설치 안 된 정확한 모델을 고른 경고(음성 인식을 켜는 곳에 보여야 서버 시작 실패를 막는다). 고급 카드 '음성 인식
    세부': 모델 크기(기본 모델 약 1GB·정확한 모델 약 2.5GB)·[정확한 모델 받기](따로 있던 '1.7B 모델 다운로드' 카드를 합쳤다)·그래픽카드.
    옛 이름(음성인식·Qwen3-ASR 제목·GPU 선택·0.6B/1.7B 라벨)은 화면 문구에 없다(고급 카드의 모델 안내 한 줄만 기술 이름)."""
    asr = _read("tabs/asr.js")
    tpl = _fn_body(asr, "export function init(")
    listen = tpl[tpl.index('id="asr-listen-card"'):tpl.index('id="asr-detail-card"')]
    assert "data-level" not in listen[:listen.index(">")], "'듣기' 카드는 기본 화면"
    for needle in ('t("듣기")', 'id="asr-status"', 'settingAttrs("ASR_ENABLED")', 't("음성 인식 사용")', 'id="asr-model-note"',
                   "t(CLIENT_SCREENS.trayMic), t(CLIENT_SCREENS.voiceTab), t(CLIENT_SCREENS.onlyMyVoice)"):
        assert needle in listen, f"'듣기' 카드: {needle} 누락"
    detail = tpl[tpl.index('id="asr-detail-card"'):]
    assert detail.startswith('id="asr-detail-card" data-level="advanced">')
    for needle in ('t("음성 인식 세부")', 'settingAttrs("ASR_MODEL")', 't("모델 크기")', 'id="asr-dl-start"', 't("정확한 모델 받기")',
                   'id="asr-dl-status"', 'settingAttrs("ASR_GPU_INDEX")', "auxSlotsHtml()"):
        assert needle in detail, f"'음성 인식 세부' 카드: {needle} 누락"
    models = re.search(r"const MODELS = \[([\s\S]*?)\n\];", asr).group(1)
    assert re.findall(r'value: "([^"]+)", label: "([^"]+)"', models) == [("0.6b", "기본 모델 (약 1GB)"), ("1.7b", "정확한 모델 (약 2.5GB)")]
    sync = _fn_body(asr, "function syncModelAvailability(")
    assert "'고급 설정 보기'를 켜고 '음성 인식 세부'에서 받거나 기본 모델로 바꾸세요" in sync
    for text in _t_literals(asr):
        if text.startswith("기본 모델은 Qwen3-ASR"):
            continue                      # 고급 카드의 모델 안내 — 고급 화면은 기술 이름을 그대로 둔다
        for word in ("음성인식", "Qwen", "ASR", "GPU 선택", "1.7B", "0.6B"):
            assert word not in text, f"asr.js: 옛 이름 {word!r} — {text[:60]}"
    # 캐릭터 앱 화면 이름 — 영어도 캐릭터 앱 번역 표와 같은 말(이름이 어긋나면 사용자가 그 화면을 못 찾는다)
    screens = dict(re.findall(r'(\w+): "([^"]+)", // loc-key', _read("client_screens.js")))
    assert {"trayMic": "마이크", "voiceTab": "음성", "onlyMyVoice": "내 목소리만 듣기"}.items() <= screens.items()
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        web_en = {e["ko"]: e["en"] for e in json.load(f)["entries"] if not e.get("ctx")}
    client_json = os.path.join(os.path.dirname(__file__), "..", "..", "..", "OpenMascotAI_Client", "Assets", "Resources",
                               "Localization", "en.json")
    with open(client_json, encoding="utf-8") as f:
        client_en = {e["ko"]: e["en"] for e in json.load(f)["entries"] if not e.get("ctx")}
    for name in screens.values():
        assert web_en.get(name) and web_en.get(name) == client_en.get(name), f"'{name}': 관리 패널 영어가 캐릭터 앱과 다르다"
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -k "listen_card_basic" -q -p no:cacheprovider`
Expected: FAIL — `1 failed, 126 deselected`(`id="asr-listen-card"`가 없다)

- [ ] **Step 3: 캐릭터 앱 화면 이름 셋**

`OpenMascotAI_Server/Ui/web/js/client_screens.js`(Edit 도구):

client_screens.js — 머리 주석:

바꾸기 전:
```js
// 모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다, 쓰는 곳에서 t(). 아직 쓰지 않는 이름(트레이의 '마이크'·설정 '음성' 탭의
// '내 목소리만 듣기'·'대화 기록' 창)은 그 문구를 쓰는 탭별 기본 화면 단계에서 더한다. 아무것도 import하지 않는다.
// 부르는 곳: tabs/monitoring/panel_prefs.js(홈 '켜는 방법' 카드).
```
바꾼 뒤:
```js
// 모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다, 쓰는 곳에서 t(). 아직 쓰지 않는 이름('대화 기록' 창)은 그 문구를 쓰는
// 탭별 기본 화면 단계에서 더한다. 아무것도 import하지 않는다.
// 부르는 곳: tabs/monitoring/panel_prefs.js(홈 '켜는 방법' 카드)·tabs/asr.js(목소리·듣기 탭 '듣기' 카드).
```

client_screens.js — `CLIENT_SCREENS`:

바꾸기 전:
```js
  autostart: "시작 시 자동 실행", // loc-key — 그 탭의 자동 실행 칸(영어 Run on startup)
```
바꾼 뒤:
```js
  autostart: "시작 시 자동 실행", // loc-key — 그 탭의 자동 실행 칸(영어 Run on startup)
  trayMic: "마이크", // loc-key — 트레이 메뉴의 마이크 켜기·끄기(영어 Microphone)
  voiceTab: "음성", // loc-key — 캐릭터 앱 설정 창의 '음성' 탭(영어 Voice)
  onlyMyVoice: "내 목소리만 듣기", // loc-key — 그 탭의 내 목소리 등록 카드(영어 Respond to my voice only)
```


- [ ] **Step 4: '듣기' 카드와 '음성 인식 세부' 카드**

`OpenMascotAI_Server/Ui/web/js/tabs/asr.js`(Edit 도구, 위에서 아래 순서) — 머리 주석·import(`client_screens.js`·`levels.js`), 모델 이름, `init` 템플릿, 다운로드·설치 판정 주석, 정확한 모델 안내 문구(`syncModelAvailability`):

asr.js — 머리 주석:

바꾸기 전:
```js
// 음성인식 — Qwen3-ASR 온오프·모델 선택·보조 GPU 슬롯 + 1.7B 선택 다운로드. 2단계부터 따로인 탭이 아니라 목소리 탭(ttsfilter) 안
// 자기 자리(index.html #asr-root, 목소리 카드들 아래)에 그린다 — main.js NAV_OF가 탭 점·막힌 칸 옮기기를 그 탭으로 잇는다.
// 클라 Whisper → 서버 Qwen3-ASR 전환(2026-08-13)의 관리 UI.
//   · 온오프 라디오(예/아니오, 기본 아니오) — 꺼짐이면 모델/GPU 그룹 disabled
//     (ttsfilter의 updateTtsUiState와 같은 규칙 — 잠겨도 체크/선택 상태는 보존)
//   · 모델 select: 0.6b(기본 다운로드) / 1.7b(선택 다운로드 — 아래 카드에서 받는다). 1.7b는 설치 전에는 고를 수 없고
//     (서버 installed, 보고서 U5), 저장값이 미설치 1.7b면 바꾸지 않고 칸 아래에 경고만 한다
```
바꾼 뒤:
```js
// 음성 인식 — Qwen3-ASR 온오프·모델 크기·보조 GPU 슬롯 + 정확한 모델(1.7B) 선택 다운로드. 2단계부터 따로인 탭이 아니라 목소리 탭
// (ttsfilter) 안 자기 자리(index.html #asr-root, 목소리 카드들 아래)에 그린다 — main.js NAV_OF가 탭 점·막힌 칸 옮기기를 그 탭으로 잇는다.
// 클라 Whisper → 서버 Qwen3-ASR 전환(2026-08-13)의 관리 UI. 기본 화면은 '듣기' 카드(음성 인식 사용·상태·캐릭터 앱에서 말 거는 법 —
// 캐릭터 앱 화면 이름은 client_screens.js), 고급 화면('고급 설정 보기')은 '음성 인식 세부' 카드(모델 크기·정확한 모델 받기·
// 그래픽카드 — 스펙 2026-10-13 control-panel-ui §4-2). 칸마다 levels.js settingAttrs로 설정 키 표시를 단다.
//   · 온오프 라디오(예/아니오, 기본 아니오) — 꺼짐이면 모델/GPU 그룹 disabled
//     (ttsfilter의 updateTtsUiState와 같은 규칙 — 잠겨도 체크/선택 상태는 보존)
//   · 모델 select: 0.6b(기본 모델 — 기본 다운로드) / 1.7b(정확한 모델 — 같은 칸의 [정확한 모델 받기]로 받는다). 1.7b는 설치 전에는
//     고를 수 없고(서버 installed, 보고서 U5), 저장값이 미설치 1.7b면 바꾸지 않고 경고만 한다 — 경고 줄은 기본 화면 '듣기' 카드에
//     둔다(음성 인식을 켜는 곳에서 보여야 서버 시작 실패를 막는다)
```

asr.js — 머리 주석:

바꾸기 전:
```js
//   · 1.7B 다운로드: POST /api/downloads/Asr17/start — 진행/완료/실패는
```
바꾼 뒤:
```js
//   · 정확한 모델(1.7B) 다운로드: POST /api/downloads/Asr17/start — 진행/완료/실패는
```

asr.js — 머리 주석·import:

바꾸기 전:
```js
// EN: Speech-recognition part of the voice & listening tab (#asr-root) — Qwen3-ASR on/off, model pick, aux GPU slot and
//     the optional 1.7B download card.
//     main.js calls init/applyConfig/collectConfig; state arrives over ws status / gpu / download_progress.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { on } from "../ws.js";
import { gpuLabel, listSignature, usageText } from "../gpu_util.js";
```
바꾼 뒤:
```js
// EN: Speech-recognition part of the voice & listening tab (#asr-root) — basic: the "Listening" card (on/off, status, how to
//     talk from the character app); advanced: the details card (model size, accurate-model download, graphics card).
//     main.js calls init/applyConfig/collectConfig; state arrives over ws status / gpu / download_progress.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "../api.js";
import { CLIENT_SCREENS } from "../client_screens.js";
import { on } from "../ws.js";
import { gpuLabel, listSignature, usageText } from "../gpu_util.js";
import { settingAttrs } from "../levels.js";
```

asr.js — `MODELS`:

바꾸기 전:
```js
  { value: "0.6b", label: "Qwen3-ASR-0.6B (기본, 약 1GB)" }, // loc-key
  { value: "1.7b", label: "Qwen3-ASR-1.7B (선택 다운로드, 약 2.5GB)" }, // loc-key
```
바꾼 뒤:
```js
  { value: "0.6b", label: "기본 모델 (약 1GB)" }, // loc-key
  { value: "1.7b", label: "정확한 모델 (약 2.5GB)" }, // loc-key
```

asr.js — `init`:

바꾸기 전:
```js
    <div class="card">
      <div class="row"><h3>${t("음성인식 (Qwen3-ASR)")}</h3>
        <span id="asr-status" class="muted">${t("상태 : {0}", "-")}</span></div>
      <div class="row">
        <fieldset><legend>${t("음성인식 사용")}</legend>
```
바꾼 뒤:
```js
    <div class="card" id="asr-listen-card">
      <div class="row card-head"><h3>${t("듣기")}</h3><span class="muted grow">${t("캐릭터가 내 말을 알아듣습니다")}</span>
        <span id="asr-status" class="muted">${t("상태 : {0}", "-")}</span></div>
      <div class="row">
        <fieldset ${settingAttrs("ASR_ENABLED")}><legend>${t("음성 인식 사용")}</legend>
```

asr.js — `init`:

바꾸기 전:
```js
      <div class="row">
        <fieldset id="asr-model-group" class="grow" disabled><legend>${t("모델 선택")}</legend>
          <div class="field"><label for="asr-model">${t("모델")}</label>
            <select id="asr-model">${MODELS.map(
              (m) => `<option value="${m.value}">${t(m.label)}</option>`).join("")}</select></div>
          <div id="asr-model-note" class="num-reason warn"></div>
        </fieldset>
      </div>
      <div class="row">
        <fieldset id="asr-gpu-group" class="grow" disabled><legend>${t("GPU 선택")}</legend>
          ${auxSlotsHtml()}
        </fieldset>
      </div>
    </div>

    <div class="card">
      <h3>${t("1.7B 모델 다운로드 (선택)")}</h3>
      <div class="row">
        <button id="asr-dl-start">${t("다운로드")}</button>
        <span id="asr-dl-status" class="muted">${t("상태: 대기")}</span>
```
바꾼 뒤:
```js
      <div id="asr-model-note" class="num-reason warn"></div>
      <div class="card-note">${t("말을 걸려면 캐릭터 앱 트레이 메뉴의 '{0}'를 켜세요. 내 목소리에만 반응하게 하려면 캐릭터 앱 설정 '{1}' 탭의 '{2}'에서 목소리를 등록하세요.",
        t(CLIENT_SCREENS.trayMic), t(CLIENT_SCREENS.voiceTab), t(CLIENT_SCREENS.onlyMyVoice))}</div>
    </div>

    <div class="card" id="asr-detail-card" data-level="advanced">
      <h3>${t("음성 인식 세부")}</h3>
      <div class="row">
        <fieldset id="asr-model-group" class="grow" ${settingAttrs("ASR_MODEL")} disabled><legend>${t("모델 크기")}</legend>
          <div class="row">
            <select id="asr-model" aria-label="${t("모델 크기")}">${MODELS.map(
              (m) => `<option value="${m.value}">${t(m.label)}</option>`).join("")}</select>
            <button id="asr-dl-start">${t("정확한 모델 받기")}</button>
            <span id="asr-dl-status" class="muted">${t("상태: 대기")}</span>
          </div>
          <div class="card-note">${t("기본 모델은 Qwen3-ASR-0.6B, 정확한 모델은 Qwen3-ASR-1.7B입니다 — 정확한 모델은 따로 받아야 하고 그래픽카드 메모리를 더 씁니다.")}</div>
        </fieldset>
      </div>
      <div class="row">
        <fieldset id="asr-gpu-group" class="grow" ${settingAttrs("ASR_GPU_INDEX")} disabled><legend>${t("그래픽카드")}</legend>
          ${auxSlotsHtml()}
        </fieldset>
```

asr.js — `onDownloadStart` 위 주석:

바꾸기 전:
```js
// ── 1.7B 선택 다운로드 ───────────────────────────────────────────────────────
/** [다운로드] 클릭 — POST /api/downloads/Asr17/start. 이후 표시는 download_progress가 잇는다. */
```
바꾼 뒤:
```js
// ── 정확한 모델(1.7B) 선택 다운로드 ──────────────────────────────────────────
/** [정확한 모델 받기] 클릭 — POST /api/downloads/Asr17/start. 이후 표시는 download_progress가 잇는다. */
```

asr.js — `applyDownloadState`:

바꾸기 전:
```js
// 1.7B 모델 설치 여부(/api/state.downloads.Asr17·download_progress의 installed) — 설치 전에는 고를 수 없게 한다(보고서 U5).
// 설치 안 된 1.7B를 고른 채 음성인식을 켜면 서버 시작 전체가 실패한다(supervisor_launch — 음성인식 모델 파일 없음).
let asr17Installed = null;

/**
 * 모델 드롭다운의 1.7B 항목을 설치 전에는 끄고, 저장값이 이미 1.7B인데 설치가 안 돼 있으면 칸 아래에 경고한다.
 * 저장값은 바꾸지 않는다(사용자가 0.6B를 고르거나 1.7B를 받을 때까지 그대로 — 기존 저장값 불변 원칙).
```
바꾼 뒤:
```js
// 정확한 모델(1.7B) 설치 여부(/api/state.downloads.Asr17·download_progress의 installed) — 설치 전에는 고를 수 없게 한다(보고서 U5).
// 설치 안 된 1.7B를 고른 채 음성 인식을 켜면 서버 시작 전체가 실패한다(supervisor_launch — 음성 인식 모델 파일 없음).
let asr17Installed = null;

/**
 * 모델 드롭다운의 정확한 모델(1.7B) 항목을 설치 전에는 끄고, 저장값이 이미 1.7B인데 설치가 안 돼 있으면 '듣기' 카드에 경고한다.
 * 저장값은 바꾸지 않는다(사용자가 기본 모델을 고르거나 정확한 모델을 받을 때까지 그대로 — 기존 저장값 불변 원칙).
```

asr.js — `syncModelAvailability`:

바꾸기 전:
```js
    opt.title = missing ? t("아래 카드에서 1.7B 모델을 받은 뒤 고를 수 있습니다") : "";
  }
  if (note) {
    note.textContent = missing && sel.value === "1.7b"
      ? t("1.7B 모델이 아직 설치되지 않았습니다 — 아래에서 받거나 0.6B를 고르세요(이대로 음성인식을 켜면 서버 시작이 실패합니다)")
```
바꾼 뒤:
```js
    opt.title = missing ? t("[정확한 모델 받기]로 받은 뒤 고를 수 있습니다") : "";
  }
  if (note) {
    note.textContent = missing && sel.value === "1.7b"
      ? t("정확한 음성 인식 모델이 아직 설치되지 않았습니다 — '고급 설정 보기'를 켜고 '음성 인식 세부'에서 받거나 기본 모델로 바꾸세요(이대로 켜면 서버가 시작되지 않습니다)")
```


- [ ] **Step 5: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5a_task8.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "[정확한 모델 받기]로 받은 뒤 고를 수 있습니다",
    "ctx": "",
    "en": "Available after you get it with [Get the accurate model]"
  },
  {
    "ko": "기본 모델 (약 1GB)",
    "ctx": "",
    "en": "Standard model (about 1GB)"
  },
  {
    "ko": "기본 모델은 Qwen3-ASR-0.6B, 정확한 모델은 Qwen3-ASR-1.7B입니다 — 정확한 모델은 따로 받아야 하고 그래픽카드 메모리를 더 씁니다.",
    "ctx": "",
    "en": "The standard model is Qwen3-ASR-0.6B and the accurate model is Qwen3-ASR-1.7B - the accurate model is a separate download and uses more graphics memory."
  },
  {
    "ko": "내 목소리만 듣기",
    "ctx": "",
    "en": "Respond to my voice only"
  },
  {
    "ko": "듣기",
    "ctx": "",
    "en": "Listening"
  },
  {
    "ko": "마이크",
    "ctx": "",
    "en": "Microphone"
  },
  {
    "ko": "말을 걸려면 캐릭터 앱 트레이 메뉴의 '{0}'를 켜세요. 내 목소리에만 반응하게 하려면 캐릭터 앱 설정 '{1}' 탭의 '{2}'에서 목소리를 등록하세요.",
    "ctx": "",
    "en": "To talk, turn on '{0}' in the character app's tray menu. To have it respond only to your voice, register your voice under '{2}' on the '{1}' tab of the character app's settings."
  },
  {
    "ko": "모델 크기",
    "ctx": "",
    "en": "Model size"
  },
  {
    "ko": "음성",
    "ctx": "",
    "en": "Voice"
  },
  {
    "ko": "음성 인식 사용",
    "ctx": "",
    "en": "Use speech recognition"
  },
  {
    "ko": "음성 인식 세부",
    "ctx": "",
    "en": "Speech recognition details"
  },
  {
    "ko": "정확한 모델 (약 2.5GB)",
    "ctx": "",
    "en": "Accurate model (about 2.5GB)"
  },
  {
    "ko": "정확한 모델 받기",
    "ctx": "",
    "en": "Get the accurate model"
  },
  {
    "ko": "정확한 음성 인식 모델이 아직 설치되지 않았습니다 — '고급 설정 보기'를 켜고 '음성 인식 세부'에서 받거나 기본 모델로 바꾸세요(이대로 켜면 서버가 시작되지 않습니다)",
    "ctx": "",
    "en": "The accurate speech recognition model isn't installed yet - turn on 'Show advanced' and get it in 'Speech recognition details', or switch to the standard model (as it is, the server won't start)"
  },
  {
    "ko": "캐릭터가 내 말을 알아듣습니다",
    "ctx": "",
    "en": "The character understands what you say"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 6: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — `127 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): Node ESM 문법 검사 — `tabs/asr.js`·`client_screens.js`.

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/client_screens.js OpenMascotAI_Server/Ui/web/js/tabs/asr.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): '듣기' 카드 — 음성 인식 사용·캐릭터 앱에서 말 거는 법·설치 안 된 정확한 모델 경고, 고급 '음성 인식 세부'(모델 크기·정확한 모델 받기·그래픽카드)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 9: 숨긴 값 알림(`hidden_values.js`) — 고급 칸에 기본값과 다른 저장값이 있으면 탭 맨 아래 한 줄과 [보기]

'고급 설정 보기'를 끄면 고급 칸이 숨는다 — 거기 바꿔 둔 값(예: 창의성 0.5)이 있어도 기본 화면에서는 알 길이 없다. 스펙 §4 공통·§7대로 탭 구역마다 맨 아래에 "고급 설정에서 바꾼 값이 2개 있습니다 (대화 기억 길이, 창의성) [보기]"를 보인다. [보기]는 바로 가기(`goTab(탭, 첫 키)`)라 '고급 설정 보기'를 켜고 첫 칸으로 옮겨 초점·강조한다(Task 3).

- 무엇을 세나: 탭 구역 안 설정 칸 표시(`data-setting`) 가운데 `data-level="advanced"` 안에 있는 칸 — 지금 화면이 아닌 쪽(`[hidden]` 안 — 대화 모델 탭의 이 컴퓨터/외부 서비스 화면)은 빼고, 같은 키는 한 번. '사용자 정의' 서비스의 주소 칸처럼 기본 화면으로 나온 칸은 세지 않는다(Task 6이 `data-level`을 떼고 `oma:levels-changed`를 쏜다).
- 무엇과 비교하나: 저장된 값(`GET /api/config`의 `config`)과 서버 기본값(같은 응답의 `defaults` — 3b단계가 실었다). 그래픽카드 구성 키(`defaults_ignore` — 적용 때마다 이 PC의 카드 목록에서 다시 만든다)와 기본값이 없는 키는 비교하지 않는다. 같다는 판정은 서버 저장 판정 `config_service._same_setting`과 같다 — 켜기·끄기는 형까지, 숫자는 수로(0.8 == "0.8", 차이 1e-9 이하), 나머지(목록·객체)는 내용으로. 캐시 양자화는 빈 값(기본 — llama.cpp가 f16으로 쓴다)과 화면이 저장하는 `f16`을 같게 본다 — 안 그러면 처음 그대로 [설정 적용]만 눌러도 알림이 뜬다.
- 언제 다시 그리나: 부팅(`main.js`가 설정을 읽으면 `remember`, 탭을 그린 뒤 `install`), [설정 적용] 성공 뒤(`refresh` — 다시 읽는다), '고급 설정 보기' 전환(`oma:view-changed`)·대화 모델 탭 화면 전환(`oma:provider-mode-view`)·칸 단계 변경(`oma:levels-changed`). 고급 화면에서는 모든 칸이 보이므로 알림을 숨긴다.
- 이름: 고급 칸의 이름표는 기술 용어를 그대로 두고(이 계획의 결정), 알림은 쉬운 이름 표 `NOTICE_NAMES`(대화 기억 길이·창의성·단어 후보 수·외부 서비스 주소·하루 사용량 한도·감정 분석 처리 장치·음성 인식 모델 크기…)를 쓴다. **드리프트 테스트**: 단계 표의 고급 키 = 칸 표시가 있는 고급 키 ∪ 칸이 없는 고급 키(데이터 표에서만 고치는 받는 주소·포트·리얼톡 조정값·음성 인식 포트), 그리고 비교하는 키(칸 표시가 있는 고급 키 − `DEFAULTS_IGNORE`)는 모두 `NOTICE_NAMES`에 있다 — 새 고급 칸을 만들면 테스트가 이름을 요구한다.

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/hidden_values.js`
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (import, `boot`의 `remember`·`install`, `applyConfig` 성공 뒤 `refresh`)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (알림 줄 모양 — 끝에 덧붙이기)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구).

test_web_ui_static.py 끝에 덧붙인다:

```python


# 칸이 없는 고급 키 — 데이터 탭의 표에서만 고친다(받는 주소·포트, 리얼톡 조정값, 음성 인식 포트 — levels.js 주석과 같다)
_NO_FIELD_ADVANCED = {"LLAMA_HOST", "LLAMA_PORT", "TTS_HOST", "TTS_PORT", "AUDIO_SERVER_PORT", "MAIN_SERVER_PORT",
                      "OBSERVE_HASH_THRESHOLD", "OBSERVE_TEMPERATURE", "OBSERVE_SPEAK_COOLDOWN_SEC", "OBSERVE_SPEAK_MAX_PER_HOUR",
                      "OBSERVE_DYNAMIC_PASS_COUNT", "OBSERVE_DYNAMIC_COOLDOWN_SEC", "ASR_PORT"}


def test_hidden_values_notice_names_every_advanced_field():
    """숨긴 값 알림(스펙 2026-10-13 control-panel-ui §4 공통·§7, 1단계 후속 '드리프트 테스트') — js/hidden_values.js. '고급 설정 보기'가
    꺼져 있을 때 탭 구역 안 고급 칸(data-setting이 data-level="advanced" 안에 있는 칸 — 지금 화면이 아닌 [hidden] 안은 빼고)의 저장값이
    서버 기본값(GET /api/config defaults)과 다르면 구역 맨 아래 한 줄 "고급 설정에서 바꾼 값이 N개 있습니다 (이름…)" + [보기](goto.js
    goTab — '고급 설정 보기'를 켜고 첫 칸으로). 비교는 서버 저장 판정(_same_setting)과 같은 규칙, 그래픽카드 구성 키(defaults_ignore)는
    빼고, 캐시 양자화 빈 값은 f16과 같다. 칸이 있는 고급 키는 모두 쉬운 이름이 있고(NOTICE_NAMES), 칸이 없는 고급 키는 데이터 표에서만
    고치는 값뿐이다."""
    from Core.manager import config_service
    hv = _read("hidden_values.js")
    for needle in ("export function remember(", "export function install(", "export async function refresh(",
                   "export function sameSetting(", "export function changedKeys(", """el.closest('[data-level="advanced"]')""",
                   'el.closest("[hidden]")', "isAdvanced() ? [] : changedKeys(section)", "goTab(tab, keys[0])",
                   't("고급 설정에서 바꾼 값이 {0}개 있습니다 ({1})"', 't("보기")',
                   '["oma:view-changed", "oma:provider-mode-view", "oma:levels-changed"]'):
        assert needle in hv, f"hidden_values.js: {needle} 누락"
    same = _fn_body(hv, "export function sameSetting(")
    assert 'typeof a === "boolean" || typeof b === "boolean"' in same and "Math.abs(na - nb) <= 1e-9" in same, "서버 _same_setting과 같은 규칙"
    assert "CACHE_QUANT: (v) =>" in hv and config_service.setting_defaults()["CACHE_QUANT"] in ("", "f16"), "캐시 양자화 빈 값 = f16"
    differs = _fn_body(hv, "function differs(")
    assert "ignore.has(key)" in differs and 'levelOf(key) !== "advanced"' in differs
    main = _read("main.js")
    boot = main[main.index("async function boot()"):]
    assert 'import * as hiddenValues from "./hidden_values.js";' in main
    assert (boot.index("hiddenValues.remember(cfg);") < boot.index("mod.init(state)") < boot.index("hiddenValues.install();")
            < boot.index("connect();")), "설정을 읽으면 기억하고, 탭을 그린 뒤 그린다"
    save = _fn_body(main, "async function applyConfig(")
    assert save.index("dirty.rebase();") < save.index("hiddenValues.refresh();"), "저장이 끝난 뒤 다시 읽는다"
    assert ".hidden-values" in _read_css("style.css")
    # 드리프트: 칸이 있는 고급 키 = 표시(settingAttrs)된 고급 키, 그 밖의 고급 키는 데이터 표에서만 — 비교하는 키는 모두 이름이 있다
    table = _levels_table()
    advanced = {k for k, v in table.items() if v == "advanced"}
    marked = {k for groups in _setting_marks().values() for keys in groups for k in keys if table.get(k) == "advanced"}
    assert advanced == marked | _NO_FIELD_ADVANCED and not (marked & _NO_FIELD_ADVANCED), \
        f"고급 키 분류 — 칸도 표시도 없음: {sorted(advanced - marked - _NO_FIELD_ADVANCED)}, 칸이 생긴 키: {sorted(marked & _NO_FIELD_ADVANCED)}"
    block = re.search(r"export const NOTICE_NAMES = \{([\s\S]*?)\n\};", hv).group(1)
    names = dict(re.findall(r'^\s*([A-Z][A-Z0-9_]*): "([^"]+)", // loc-key', block, re.M))
    compared = marked - set(config_service.DEFAULTS_IGNORE)
    assert set(names) == compared, f"알림 이름 — 빠짐: {sorted(compared - set(names))}, 칸 없는 이름: {sorted(set(names) - compared)}"
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -k "hidden_values_notice" -q -p no:cacheprovider`
Expected: FAIL — `1 failed, 127 deselected`(`hidden_values.js`가 없다 — `FileNotFoundError`)

- [ ] **Step 3: `hidden_values.js` 만들기**

`OpenMascotAI_Server/Ui/web/js/hidden_values.js`를 Write 도구로 만든다.

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/hidden_values.js
// 숨긴 값 알림(스펙 2026-10-13 control-panel-ui §4 공통·§7) — '고급 설정 보기'가 꺼져 있을 때, 탭 구역 안 고급 칸(levels.js settingAttrs가
// 단 data-setting 표시가 data-level="advanced" 안에 있는 칸)에 저장된 값이 서버 기본값(GET /api/config의 defaults)과 다르면 그 구역 맨
// 아래에 한 줄을 단다 — "고급 설정에서 바꾼 값이 N개 있습니다 (이름, …)" + [보기](goto.js goTab — '고급 설정 보기'를 켜고 첫 칸으로).
//   · 지금 화면이 아닌 쪽([hidden] 안 — 대화 모델 탭의 이 컴퓨터/외부 서비스 화면)의 칸은 세지 않는다. 같은 키의 칸이 여럿이면 한 번.
//   · 그래픽카드 구성에 따라 정해지는 키(defaults_ignore)와 기본값이 없는 키는 비교하지 않는다.
//   · 같다는 판정은 서버 저장 판정(Core/manager/config_service._same_setting)과 같다 — 켜기·끄기는 형까지, 숫자는 수로(0.8 == "0.8"),
//     나머지(목록·객체 포함)는 내용으로. 캐시 양자화는 빈 값(기본 — llama.cpp가 f16으로 쓴다)과 화면이 저장하는 f16을 같게 본다(NORMALIZE).
//   · 이름은 NOTICE_NAMES의 쉬운 말(고급 칸의 이름표는 기술 용어를 그대로 둔다). 칸이 있는 고급 키는 모두 여기 있어야 한다(웹 계약 테스트).
//   · 저장된 값 기준이다 — 폼에서 바꾸고 아직 적용하지 않은 값은 [설정 적용]이 끝난 뒤 refresh가 다시 읽어 반영한다.
// 부르는 곳: main.js(boot — 설정을 읽으면 remember, 탭을 그린 뒤 install, [설정 적용] 성공 뒤 refresh). 다시 그리는 때:
// oma:view-changed(view.js)·oma:provider-mode-view(대화 모델 탭 화면 전환)·oma:levels-changed(칸 단계가 바뀜 — 외부 서비스
// '사용자 정의'의 주소 칸, tabs/llm/api_view.js).
// EN: Hidden-values notice — while "Show advanced" is off, each tab section whose advanced setting fields hold saved values that
//     differ from the server defaults gets one line ("N values changed in advanced settings (names)") and a [Show] button that
//     turns the advanced view on and jumps to the first field. Same equality rule as the server's _same_setting.
// ──────────────────────────────────────────────────────────────────────────────
import { api } from "./api.js";
import { goTab } from "./goto.js";
import { levelOf } from "./levels.js";
import { isAdvanced } from "./view.js";
import { t } from "./i18n.js";

// 고급 설정 키 → 알림에 쓰는 쉬운 이름(원문 — 모듈 최상위 상수는 번역 표가 로드되기 전에 평가된다, 쓰는 곳에서 t()).
export const NOTICE_NAMES = {
  CONTEXT: "대화 기억 길이", // loc-key
  CPU_THREADS: "CPU 스레드 수", // loc-key
  CACHE_QUANT: "대화 기억 압축", // loc-key
  GPU_LAYERS: "그래픽카드에 올릴 층 수", // loc-key
  MTP_ENABLED: "빠른 생성", // loc-key
  SWA_FULL: "첫 응답 빨리 받기", // loc-key
  BACKEND: "대화 엔진 종류", // loc-key
  SPLIT_MODE: "여러 그래픽카드 나누기 방식", // loc-key
  LLM_TEMPERATURE: "창의성", // loc-key
  LLM_TOP_K: "단어 후보 수", // loc-key
  LLM_TOP_P: "단어 후보 범위", // loc-key
  LLM_MIN_P: "최소 단어 확률", // loc-key
  LLM_REPETITION_PENALTY: "반복 줄이기", // loc-key
  LLM_PRESENCE_PENALTY: "새 주제 늘리기", // loc-key
  LLM_FREQUENCY_PENALTY: "같은 단어 줄이기", // loc-key
  API_BASE_URL: "외부 서비스 주소", // loc-key
  API_CONTEXT_TOKENS: "외부 서비스 대화 길이", // loc-key
  API_PRICE_INPUT: "입력 단가", // loc-key
  API_PRICE_OUTPUT: "출력 단가", // loc-key
  API_PRICE_CACHE: "캐시 읽기 단가", // loc-key
  API_DAILY_TOKEN_BUDGET: "하루 사용량 한도", // loc-key
  OBSERVE_API_CALLS_PER_HOUR: "리얼톡 시간당 호출 한도", // loc-key
  FILTER_USE_GPU: "감정 분석 처리 장치", // loc-key
  ASR_MODEL: "음성 인식 모델 크기", // loc-key
};

// 비교 전에 표기를 맞추는 키 — 화면이 저장하는 값과 기본값의 표기가 다르지만 뜻이 같은 것
const NORMALIZE = {
  CACHE_QUANT: (v) => (v === "" || v === null || v === undefined ? "f16" : v),   // 빈 값 = llama.cpp 기본(f16)
};

let saved = {};              // 저장된 값(GET /api/config의 config)
let defaults = {};           // 서버 기본값(GET /api/config의 defaults)
let ignore = new Set();      // 비교하지 않는 키(GET /api/config의 defaults_ignore)
let pending = false;         // 다시 그리기가 잡혀 있나 — 같은 순간의 알림 여럿을 한 번으로

/** 설정 값 → 유한한 수, 숫자로 못 읽으면 null(서버 _as_number와 같은 규칙 — 불리언·빈 글자·목록은 숫자가 아니다). */
function asNumber(v) {
  if (typeof v === "number") return Number.isFinite(v) ? v : null;
  if (typeof v === "string" && v.trim() !== "") {
    const n = Number(v.trim());
    return Number.isFinite(n) ? n : null;
  }
  return null;
}

/** 목록·객체의 내용 비교용 글자 — 객체 키 순서와 무관하게. */
function canonical(v) {
  if (Array.isArray(v)) return "[" + v.map(canonical).join(",") + "]";
  if (v && typeof v === "object") {
    return "{" + Object.keys(v).sort().map((k) => JSON.stringify(k) + ":" + canonical(v[k])).join(",") + "}";
  }
  return JSON.stringify(v === undefined ? null : v);
}

/** 설정 값 두 개가 같은가 — 서버 config_service._same_setting과 같다: 켜기·끄기는 형까지(false ≠ 0), 둘 다 숫자면 수로
 *  (차이 1e-9 이하), 나머지는 내용으로. */
export function sameSetting(a, b) {
  if (typeof a === "boolean" || typeof b === "boolean") return a === b;
  const na = asNumber(a);
  const nb = asNumber(b);
  if (na !== null && nb !== null) return Math.abs(na - nb) <= 1e-9;
  return canonical(a) === canonical(b);
}

/** key의 값을 비교용 표기로(NORMALIZE에 없으면 그대로). */
function normalize(key, v) {
  return Object.prototype.hasOwnProperty.call(NORMALIZE, key) ? NORMALIZE[key](v) : v;
}

/** 저장값이 기본값과 다른 고급 키인가 — 기본값이 없거나 비교에서 빼는 키는 거짓. */
function differs(key) {
  const has = (o) => Object.prototype.hasOwnProperty.call(o, key);
  if (ignore.has(key) || levelOf(key) !== "advanced" || !has(defaults) || !has(saved)) return false;
  return !sameSetting(normalize(key, saved[key]), normalize(key, defaults[key]));
}

/** 탭 구역 안에서 숨은 고급 칸의 바뀐 키(화면 순서, 같은 키는 한 번) — 지금 화면이 아닌 쪽([hidden] 안)과 고급이 아닌 칸은 뺀다. */
export function changedKeys(section) {
  const out = [];
  const seen = new Set();
  for (const el of section.querySelectorAll("[data-setting]")) {
    if (!el.closest('[data-level="advanced"]') || el.closest("[hidden]")) continue;
    for (const key of el.dataset.setting.split(" ")) {
      if (seen.has(key)) continue;
      seen.add(key);
      if (differs(key)) out.push(key);
    }
  }
  return out;
}

/** 탭 구역마다 알림 줄을 맞춘다 — '고급 설정 보기'가 켜져 있거나 바뀐 값이 없으면 숨긴다. 줄은 구역 맨 끝(.hidden-values). */
function render() {
  pending = false;
  for (const section of document.querySelectorAll("#content > section.tab")) {
    const keys = isAdvanced() ? [] : changedKeys(section);
    let box = section.querySelector(":scope > .hidden-values");
    if (!keys.length) {
      if (box) box.hidden = true;
      continue;
    }
    if (!box) {
      box = document.createElement("div");
      box.className = "row hidden-values";
      section.append(box);
    }
    const tab = section.id.replace(/^tab-/, "");
    const text = document.createElement("span");
    text.className = "muted";
    text.textContent = t("고급 설정에서 바꾼 값이 {0}개 있습니다 ({1})", keys.length,
                         keys.map((k) => t(NOTICE_NAMES[k] || k)).join(", "));
    const show = document.createElement("button");
    show.type = "button";
    show.textContent = t("보기");
    show.title = t("'고급 설정 보기'를 켜고 그 칸으로 갑니다");
    show.addEventListener("click", () => goTab(tab, keys[0]));
    box.replaceChildren(text, show);
    box.hidden = false;
  }
}

/** 다시 그리기를 잡는다 — 화면 전환 알림이 여럿 겹쳐도 한 번, 탭이 DOM을 다 바꾼 뒤에. */
function schedule() {
  if (pending) return;
  pending = true;
  setTimeout(render, 0);
}

/** 받은 GET /api/config 응답을 기억한다(main.js boot — 탭을 그리기 전에 읽은 응답). 기본값 표가 없으면(옛 서버·표를 못 만듦)
 *  비교할 것이 없어 알림도 없다. */
export function remember(cfg) {
  saved = (cfg && cfg.config && typeof cfg.config === "object") ? cfg.config : {};
  defaults = (cfg && cfg.defaults && typeof cfg.defaults === "object") ? cfg.defaults : {};
  ignore = new Set(Array.isArray(cfg && cfg.defaults_ignore) ? cfg.defaults_ignore : []);
}

/** 부팅(main.js — 탭 DOM이 그려진 뒤) 한 번 — 기억한 응답(remember)으로 알림을 그리고, 화면이 바뀔 때마다 다시 그린다. */
export function install() {
  for (const name of ["oma:view-changed", "oma:provider-mode-view", "oma:levels-changed"]) window.addEventListener(name, schedule);
  render();
}

/** [설정 적용]이 성공한 뒤(main.js) — 저장된 값을 다시 읽어 알림을 맞춘다. 읽지 못하면 지난 판정을 둔다. */
export async function refresh() {
  try {
    remember(await api.get("/api/config"));
  } catch (_) {
    return;
  }
  render();
}
```


- [ ] **Step 4: `main.js`에 잇기**

`OpenMascotAI_Server/Ui/web/js/main.js`(Edit 도구, 위에서 아래 순서) — import, [설정 적용] 성공 뒤 다시 읽기(기다리지 않는다), 부팅에서 설정을 읽은 직후 기억·탭을 그린 뒤 설치:

main.js — import 줄:

바꾸기 전:
```js
import * as view from "./view.js";
```
바꾼 뒤:
```js
import * as view from "./view.js";
import * as hiddenValues from "./hidden_values.js";
```

main.js — `applyConfig`:

바꾸기 전:
```js
  dirty.rebase();
  // 주 프로세스가 내려가 있어도(재시작 없이 저장된 경우 포함) 서버 put_config가 status를 직접
```
바꾼 뒤:
```js
  dirty.rebase();
  hiddenValues.refresh();      // 숨긴 값 알림을 방금 저장한 값으로(기다리지 않는다 — 못 읽으면 지난 판정을 둔다)
  // 주 프로세스가 내려가 있어도(재시작 없이 저장된 경우 포함) 서버 put_config가 status를 직접
```

main.js — `boot`:

바꾸기 전:
```js
    panelOnlyKeys = new Set(Array.isArray(cfg.panel_only_keys) ? cfg.panel_only_keys : []);
```
바꾼 뒤:
```js
    panelOnlyKeys = new Set(Array.isArray(cfg.panel_only_keys) ? cfg.panel_only_keys : []);
    hiddenValues.remember(cfg);  // 숨긴 값 알림(스펙 2026-10-13 control-panel-ui §7) — 저장값·서버 기본값·비교에서 뺄 키
```

main.js — `boot`:

바꾸기 전:
```js
  markPanelOnlyFields();       // 탭 DOM이 그려진 뒤 — 관리 전용 칸 묶음에 "바로 적용" 배지
```
바꾼 뒤:
```js
  markPanelOnlyFields();       // 탭 DOM이 그려진 뒤 — 관리 전용 칸 묶음에 "바로 적용" 배지
  hiddenValues.install();      // 탭 DOM이 그려진 뒤 — 고급 칸에 기본값과 다른 값이 숨어 있으면 그 탭 맨 아래에 한 줄
```


- [ ] **Step 5: 모양(CSS)**

`OpenMascotAI_Server/Ui/web/css/style.css` 끝에 덧붙인다(Edit 도구).

style.css 끝에 덧붙인다:

```css

/* 숨긴 값 알림(js/hidden_values.js — 스펙 2026-10-13 control-panel-ui §7): 고급 칸에 기본값과 다른 값이 숨어 있으면 탭 맨 아래 한 줄 */
.hidden-values { margin-top: 12px; padding: 8px 12px; border: 1px dashed var(--border); border-radius: var(--radius-sm); }
.hidden-values > span { flex: 1 1 auto; }
```


- [ ] **Step 6: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_5a_task9.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "'고급 설정 보기'를 켜고 그 칸으로 갑니다",
    "ctx": "",
    "en": "Turns on 'Show advanced' and goes to that field"
  },
  {
    "ko": "CPU 스레드 수",
    "ctx": "",
    "en": "CPU threads"
  },
  {
    "ko": "감정 분석 처리 장치",
    "ctx": "",
    "en": "Emotion analysis runs on"
  },
  {
    "ko": "같은 단어 줄이기",
    "ctx": "",
    "en": "Fewer repeated words"
  },
  {
    "ko": "고급 설정에서 바꾼 값이 {0}개 있습니다 ({1})",
    "ctx": "",
    "en": "Changed in advanced settings: {0} ({1})"
  },
  {
    "ko": "그래픽카드에 올릴 층 수",
    "ctx": "",
    "en": "Layers on the graphics card"
  },
  {
    "ko": "단어 후보 범위",
    "ctx": "",
    "en": "Word choice range"
  },
  {
    "ko": "단어 후보 수",
    "ctx": "",
    "en": "Word choices"
  },
  {
    "ko": "대화 기억 길이",
    "ctx": "",
    "en": "Chat memory length"
  },
  {
    "ko": "대화 기억 압축",
    "ctx": "",
    "en": "Chat memory compression"
  },
  {
    "ko": "대화 엔진 종류",
    "ctx": "",
    "en": "Chat engine type"
  },
  {
    "ko": "리얼톡 시간당 호출 한도",
    "ctx": "",
    "en": "RealTalk calls per hour"
  },
  {
    "ko": "반복 줄이기",
    "ctx": "",
    "en": "Less repetition"
  },
  {
    "ko": "보기",
    "ctx": "",
    "en": "Show"
  },
  {
    "ko": "빠른 생성",
    "ctx": "",
    "en": "Fast generation"
  },
  {
    "ko": "새 주제 늘리기",
    "ctx": "",
    "en": "More new topics"
  },
  {
    "ko": "여러 그래픽카드 나누기 방식",
    "ctx": "",
    "en": "Splitting across graphics cards"
  },
  {
    "ko": "외부 서비스 대화 길이",
    "ctx": "",
    "en": "External service chat length"
  },
  {
    "ko": "외부 서비스 주소",
    "ctx": "",
    "en": "External service address"
  },
  {
    "ko": "음성 인식 모델 크기",
    "ctx": "",
    "en": "Speech recognition model size"
  },
  {
    "ko": "입력 단가",
    "ctx": "",
    "en": "Input price"
  },
  {
    "ko": "창의성",
    "ctx": "",
    "en": "Creativity"
  },
  {
    "ko": "첫 응답 빨리 받기",
    "ctx": "",
    "en": "Faster first reply"
  },
  {
    "ko": "최소 단어 확률",
    "ctx": "",
    "en": "Minimum word chance"
  },
  {
    "ko": "출력 단가",
    "ctx": "",
    "en": "Output price"
  },
  {
    "ko": "캐시 읽기 단가",
    "ctx": "",
    "en": "Cache read price"
  },
  {
    "ko": "하루 사용량 한도",
    "ctx": "",
    "en": "Daily usage limit"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

- [ ] **Step 7: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: PASS — `128 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검(선택): Node ESM 문법 검사 — `hidden_values.js`·`main.js`.

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/hidden_values.js OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 숨긴 값 알림 — 고급 칸에 기본값과 다른 저장값이 있으면 탭 맨 아래 한 줄과 [보기](고급을 켜고 첫 칸으로), 칸 있는 고급 키 드리프트 테스트

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

### Task 10: 마무리 — 두 탭 기본 화면 문구 게이트, 스타일 시트 머리 주석, 화면 확인·수집기

브라우저 수집기(`scripts/ui/collect_panel.py`)는 CI에서 못 돌린다 — 홈 단계처럼 두 탭의 고정 문구를 서버 테스트 게이트(`tests/manager/test_basic_view_copy.py`)로도 지킨다. 기본 화면에만 쓰는 모듈(`hidden_values.js`·`tabs/llm/estimate.js`·`provider_mode.js`·`web_search.js`·`ttsfilter/preview.js`·`ref_audio.js`·`util.js`)은 통째로, 고급 카드와 한 파일에 있는 모듈(`llm.js`·`model_select.js`·`api_view.js`·`ttsfilter.js`·`asr.js`)은 기본 화면 카드 조각(템플릿의 두 표시 사이 — 풍선 도움말 `title`은 뺀다: 수집기도 보지 않고, 파일·폴더 이름을 그대로 둔다)과 이름 붙인 상수(목록 안내 줄)만 본다. 한국어 원문과 `en.json`의 영어를 같은 검사기(`scripts/ui/check_simple_view.py`·`terms.json`)로 본다.

**Files:**
- Modify: `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` (게이트 — 끝에 덧붙이기)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (머리 주석 — 구역 순서)

- [ ] **Step 1: 게이트 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` 끝에 덧붙인다(Edit 도구). `WEB_JS`·`SCAN`·`_check`는 홈 단계가 이 파일에 둔 것이다.

test_basic_view_copy.py 끝에 덧붙인다:

```python


# ── 웹 대화 모델·목소리·듣기 탭(스펙 2026-10-13 control-panel-ui §4·§9-1) — 기본 화면 문구 ───────────────────────────────────
# 기본 화면에만 쓰는 모듈은 통째로, 고급 카드와 한 파일에 있는 모듈은 기본 화면 카드 조각(템플릿 두 표시 사이 — 끝 표시는 넣지 않는다)의
# t() 원문과 이름 붙인 상수(목록 안내 줄)만 본다. 조각의 풍선 도움말(title)은 뺀다 — 수집기도 보지 않고, 파일·폴더 이름(Models/LLM 등)을
# 그대로 둔다. 고급 카드(성능·메모리·그래픽카드 세부·생성 파라미터·외부 서비스 세부·목소리 그래픽카드·감정 분석·음성 인식 세부)는 기술
# 이름을 그대로 두고, 숨긴 값 알림(hidden_values.js — 통째로 검사)이 쉬운 이름으로 가리킨다.
TAB_WEB_FILES = ("hidden_values.js", "tabs/llm/estimate.js", "tabs/llm/provider_mode.js", "tabs/llm/web_search.js",
                 "tabs/ttsfilter/preview.js", "tabs/ttsfilter/ref_audio.js", "tabs/ttsfilter/util.js")
TAB_WEB_SLICES = (
    ("tabs/llm.js", 'id="llm-model-card"', 'id="llm-perf"'),
    ("tabs/llm/model_select.js", "export function html(", "export function mtpHtml("),
    ("tabs/llm/api_view.js", 'id="api-service-card"', 'id="api-detail-card"'),
    ("tabs/llm/api_view.js", "async function testConnection(", "function optionEl("),
    ("tabs/ttsfilter.js", 'getElementById("ttsfilter-root").innerHTML', 'id="tf-tts-gpu-card"'),
    ("tabs/ttsfilter.js", "function applyApiNote(", "function updateTtsUiState("),
    ("tabs/asr.js", 'getElementById("asr-root").innerHTML', 'id="asr-detail-card"'),
    ("tabs/asr.js", "function syncModelAvailability(", "function auxSlotsHtml("),
)
TAB_WEB_CONSTANTS = {"tabs/llm/model_select.js": ("EMPTY_TEXT", "NONE_TEXT", "INVALID_TEXT", "PICK_TEXT"),
                     "tabs/llm/api_view.js": ("PICK_AFTER_TEST", "PICK_MODEL")}
_T_CALL = re.compile(r'\bt\("((?:[^"\\]|\\.)*)"')
_TITLE_ATTR = re.compile(r'title="\$\{t\((?:"(?:[^"\\]|\\.)*"|[A-Z_]+)[^}]*\)\}"')


def test_chat_model_and_voice_tab_strings_have_no_dev_terms():
    """대화 모델·목소리·듣기 탭 기본 화면(스펙 2026-10-13 control-panel-ui §4-1·§4-2)의 고정 문구에 금지어가 없다 — 한국어·영어. 모듈을
    통째로 보거나 기본 화면 카드 조각만 본다(위 표). 문구를 고치며 개발 용어(LLM·GPU·TTS·토큰·엔진 이름 등)가 다시 들어오면 실패한다."""
    problems = []
    for rel in TAB_WEB_FILES:
        scan = SCAN.scan_js(f"OpenMascotAI_Server/Ui/web/js/{rel}", (WEB_JS / rel).read_text(encoding="utf-8"))
        keys = sorted({key.ko for key in scan.keys})
        assert keys, f"{rel}: 고정 문구를 하나도 못 찾음 — 경로·추출 규칙 확인"
        problems += [p for k in keys for p in _check(f"web/{rel}", k)]
    for rel, start, end in TAB_WEB_SLICES:
        src = (WEB_JS / rel).read_text(encoding="utf-8")
        i = src.index(start)
        part = _TITLE_ATTR.sub("", src[i:src.index(end, i + len(start))])
        keys = sorted(set(_T_CALL.findall(part)))
        assert keys, f"{rel}: {start!r} 조각에서 문구를 못 찾음 — 표시 확인"
        problems += [p for k in keys for p in _check(f"web/{rel}", k)]
    for rel, names in TAB_WEB_CONSTANTS.items():
        src = (WEB_JS / rel).read_text(encoding="utf-8")
        for name in names:
            m = re.search(r'^const %s = "((?:[^"\\]|\\.)*)"; // loc-key' % name, src, re.M)
            assert m, f"{rel}: {name} 상수를 못 찾음"
            problems += _check(f"web/{rel}:{name}", m.group(1))
    assert not problems, "\n".join(problems)
```


- [ ] **Step 2: 게이트가 지금 코드에서 통과하는지 확인**

Task 1~9가 문구를 이미 쉬운 말로 바꿨다 — 실패하면 그 문구를 고친다(조각·목록에서 빼지 않는다).

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `6 passed`

- [ ] **Step 3: 게이트가 잡는지 확인(일부러 넣었다가 되돌리기)**

`OpenMascotAI_Server/Ui/web/js/hidden_values.js`의 이름 하나에 샘플링 이름을 잠깐 넣는다(Edit 도구):

바꾸기 전:
```js
  LLM_TEMPERATURE: "창의성", // loc-key
```
바꾼 뒤:
```js
  LLM_TEMPERATURE: "창의성(Temperature)", // loc-key
```

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_basic_view_copy.py -k "chat_model_and_voice" -q -p no:cacheprovider`
Expected: FAIL — `1 failed, 5 deselected` — 실패 줄에 `web/hidden_values.js [ko] sampling: 'Temperature'`·`[en] sampling`·`[en] 번역 없음: '창의성(Temperature)'`.

곧바로 되돌린다(Edit 도구):

바꾸기 전:
```js
  LLM_TEMPERATURE: "창의성(Temperature)", // loc-key
```
바꾼 뒤:
```js
  LLM_TEMPERATURE: "창의성", // loc-key
```

`git diff --stat OpenMascotAI_Server/Ui/web/js/hidden_values.js`가 아무것도 보이지 않아야 한다(되돌렸다).

- [ ] **Step 4: 스타일 시트 머리 주석**

`OpenMascotAI_Server/Ui/web/css/style.css`(Edit 도구):

style.css — 머리 주석:

바꾸기 전:
```css
   W3 서버 기능 화면(바로 적용 배지·대화 상자·진단 묶음 미리보기·자동 시작·접속 토큰·캐릭터 프로필·대화 내보내기·미리 듣기).
```
바꾼 뒤:
```css
   W3 서버 기능 화면(바로 적용 배지·대화 상자·진단 묶음 미리보기·자동 시작·접속 토큰·캐릭터 프로필·대화 내보내기·미리 듣기) →
   탭별 기본 화면 5a(대화 모델 메모리 예상·바로 가기 칸 강조·목소리 접기·숨긴 값 알림).
```


- [ ] **Step 5: 테스트 전체(웹 계약·문구 게이트·번역·관련 서버 테스트)**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `134 passed`

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/runtime/test_model_registrys.py tests/manager/test_registry.py tests/manager/test_tts_preview.py tests/manager/test_config_service.py tests/runtime/test_failure_diagnosis.py -q -p no:cacheprovider`
Expected: PASS

Run(저장소 루트): `$PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider`
Expected: PASS(번역 게이트 44개 포함, playwright가 없는 환경이라 1개 건너뜀)

서버 테스트 전체는 CPU를 오래 쓰므로(이 PC의 멈춤 이력) 이 단계의 커밋 뒤 한 번만, 다른 무거운 작업이 없을 때 돌린다:
`$PY -m pytest -q -p no:cacheprovider -x`(`OpenMascotAI_Server` 폴더) — 실패가 있으면 이 계획이 고친 파일과 관련된 것인지 먼저 본다.

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Server/tests/manager/test_basic_view_copy.py OpenMascotAI_Server/Ui/web/css/style.css
git commit -m "test(web): 대화 모델·목소리·듣기 탭 기본 화면 문구 금지어 게이트(한국어·영어), 스타일 시트 머리 주석

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

- [ ] **Step 7: 관리 서버를 새 코드로 띄워 두 탭 확인**

실제 관리 패널(`openmascotai.py`, 3990~4009)·홈 단계 확인(3980)과 겹치지 않게 **3985** 포트를 쓴다. 먼저 비어 있는지 본다(PowerShell): `Get-NetTCPConnection -LocalPort 3985 -State Listen -ErrorAction SilentlyContinue` — 결과가 없어야 한다. 기동 점검을 끈 확인용 실행기를 저장소 밖(자기 스크래치 폴더)에 Write 도구로 만든다(홈 단계 Task 8의 것과 같고 기본 포트만 다르다). **끌 때는 띄울 때 받은 프로세스 번호(PID)만 쓴다** — 다른 작업도 같은 이름(`probe_run_manager.py`)의 실행기를 띄우므로 스크립트 이름으로 골라 끄면 남의 확인 서버까지 꺼진다(계획 검증 중에 실제로 있었다).

`<스크래치 폴더>/probe_run_manager.py`:

```python
# 확인용 관리 서버 — scripts/docs/run_manager.py와 같지만(HTTP만, 창 없음) 기동 점검(데이터 자동 백업·서버 자동 시작·
# 업데이트 확인)을 끈다(run_startup_checks=False) — 화면만 보는 확인이라 data/에 아무것도 쓰지 않고 서버도 켜지 않는다.
# 사용: python probe_run_manager.py --port 3985
import argparse
import sys

sys.path.insert(0, "C:/Users/RPIO_DEV_EX/Documents/GitHub/OpenMascotAI/scripts/docs")
import run_manager as rm  # 가져오는 순간 작업 폴더·sys.path·FFmpeg 경로가 run_manager.py와 똑같이 맞춰진다


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--port", type=int, default=3985)
    args = parser.parse_args()
    rm.uvicorn.run(rm.create_app(run_startup_checks=False), host="127.0.0.1", port=args.port, log_level="warning")


if __name__ == "__main__":
    main()
```

Run(PowerShell — 띄우고 PID를 적어 둔다):
`$probe = Start-Process -FilePath "C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe" -ArgumentList "<스크래치 폴더>/probe_run_manager.py", "--port", "3985" -WindowStyle Hidden -PassThru; $probe.Id`
몇 초 뒤 `Get-NetTCPConnection -LocalPort 3985 -State Listen -ErrorAction SilentlyContinue | Select-Object OwningProcess`에 그 PID가 보이면 준비됐다.

브라우저로 확인한다(개발자 도구 콘솔을 열어 둔다). **[설정 적용]·[키 저장]·[삭제]·맨 위 [이 컴퓨터 (그래픽카드)]/[외부 서비스 (API)]는 누르지 않는다** — 맨 위 두 버튼은 확인 뒤 저장하고 서버를 다시 띄운다(외부 서비스 화면·[연결 확인] 결과는 계획을 검증할 때 API 응답을 가로채 확인했다 — 아래 검증 기록). 라디오·칸을 만졌으면 끝에 [변경 취소]로 되돌린다.
- `http://127.0.0.1:3985/?view=simple&lang=ko` — 대화 모델 탭: 맨 위 "어디서 대화를 처리할까요?" [이 컴퓨터 (그래픽카드)]·[외부 서비스 (API)]와 한 줄 설명 / (저장된 처리가 이 컴퓨터면) '대화 모델' 카드 — 대화 모델·캐릭터 말투(LoRA) 드롭다운(받은 말투는 캐릭터 이름, 원래 파일 이름은 풍선), [목록 새로고침]·[모델 폴더 열기], "그래픽카드 메모리 예상 … — 여유 있음"과 부품 합계("… 대략적인 값이며 …") / '대화 기능'의 웹 검색 설명. 고급 카드(성능·메모리·그래픽카드 세부·샘플링)는 보이지 않는다. 저장된 고급 값이 기본값과 다르면 탭 맨 아래 "고급 설정에서 바꾼 값이 N개 있습니다 (…)" — [보기]를 누르면 '고급 설정 보기'가 켜지고 그 칸이 화면 가운데에 잠깐 파란 테두리로 보이며 그 칸에 초점(Tab 키를 누르면 다음 칸으로)이 간다.
- 목소리·듣기 탭: '목소리' 카드 — 목소리 사용 예/아니오(아니오면 처리 장치·읽을 언어·말 속도가 잠긴다), 처리 장치 두 칸, 읽을 언어 이름(자동·한국어·일본어·중국어·영어), 말 속도 느리게–빠르게·"1.00 배", 미리 들을 문장·[미리 듣기](서버가 꺼져 있으면 "서버가 꺼져 있습니다 — 홈에서 [시작]을 누른 뒤 미리 들어 보세요"), '▸ 캐릭터 목소리 바꾸기'를 누르면 감정 다섯 줄(언어 이름·[미리 듣기]·[기본으로])과 [전부 기본으로] / '듣기' 카드 — 음성 인식 사용·상태·캐릭터 앱 '마이크'·'음성' 탭 '내 목소리만 듣기' 안내. 'TTS'·'GPU'·'음성인식'·'Qwen3-ASR'·'원샷'은 보이지 않는다.
- `http://127.0.0.1:3985/?view=simple&lang=en` — 같은 화면이 영어로(Where should conversations be processed? · This computer (graphics card) · External service (API) · Chat model · Character style (LoRA) · Voice · Use voice · Runs on · Speaking language · Listening · Use speech recognition).
- `http://127.0.0.1:3985/?view=advanced` — 대화 모델 탭에 고급 카드 셋, '그래픽카드 세부'의 분할 방식을 텐서 병렬로 바꾸면(캐릭터 말투(LoRA)를 골랐을 때) 합친 모델 줄이 보이고 레이어 분할로 돌리면 숨는다. 목소리·듣기 탭에 '목소리 그래픽카드'(처리 장치가 그래픽카드일 때만 고를 수 있다)·'감정 분석'·'음성 인식 세부'(모델 크기·[정확한 모델 받기]·그래픽카드). 숨긴 값 알림은 보이지 않는다.
- 홈 '처음 설정' ②의 [대화 모델로 가기]를 누르면 대화 모델 탭이 열리고 첫 제목("어디서 대화를 처리할까요?")에 초점이 간다(Tab 키가 그 아래부터 이어진다).

- [ ] **Step 8: 두 탭 금지어 0건 확인(수집기)**

Run(저장소 루트 — uv 경로는 작업 환경 참고. 이 PC의 크로미움(1243)과 맞는 playwright를 고정한다):
`uv run --quiet --offline --with "playwright==1.63.0" python scripts/ui/collect_panel.py --base-url http://127.0.0.1:3985 --out .superpowers/ui-audit/after-5a.json`

Expected: 종료 코드 1(다른 탭 안 문구는 다음 탭별 단계에서 바뀐다). 2(`수집 실패 (…)`)면 3985 서버가 떠 있고 첫 화면이 다 그려지는지 확인해 한 번 더, 그래도 2면 멈추고 그 줄을 보고한다. 두 탭에 위반이 없어야 한다:
`$PY -c "import json,collections,sys; sys.path.insert(0,'scripts/ui'); import check_simple_view as c; items=json.load(open('.superpowers/ui-audit/after-5a.json',encoding='utf-8')); vs=c.check_items(items,c.load_terms()); w=collections.Counter(v.where for v in vs); print(w.most_common()); print('llm', w['tab/llm'], 'ttsfilter', w['tab/ttsfilter'], 'home', w['tab/monitoring'], 'sidebar', w['sidebar'])"`
Expected: 마지막 줄 `llm 0 ttsfilter 0 home 0 sidebar 0`. 앞줄의 `where`별 수를 홈 단계 끝 기준치(대화 모델 26·목소리·듣기 25)와 나란히 보고에 적는다.

- [ ] **Step 9: 관리 서버 끄기**

Step 7에서 적은 PID만 끈다(PowerShell): `Stop-Process -Id <Step 7의 PID> -Force -Confirm:$false`.
PID를 잃었으면 명령 줄에 **자기 스크래치 폴더 경로**와 `--port 3985`가 모두 든 프로세스만 확인한 뒤 그 번호를 끈다 — `Get-CimInstance Win32_Process -Filter "Name='python.exe'" | Where-Object { $_.CommandLine -like '*<스크래치 폴더>*probe_run_manager.py*--port*3985*' } | Select-Object ProcessId, CommandLine`. 스크립트 이름만으로 고르지 않는다.
그 뒤 `Get-NetTCPConnection -LocalPort 3985 -State Listen -ErrorAction SilentlyContinue` 결과가 없어야 한다.


---

## 이 계획에서 정한 것(스펙이 정하지 않은 부분)

- **칸 표시의 단일 출처는 단계 표**: 칸 묶음의 `data-setting`(설정 키)·`data-level`(고급)은 `levels.js` `settingAttrs(...keys)`가 `LEVELS`에서 만든다 — 손으로 쓴 `data-setting`은 계약 테스트가 막고, 한 칸이 함께 저장하는 키(대화 모델 폴더 넷, 그래픽카드 칸 둘)는 단계가 같아야 한다. 카드처럼 설정 키가 아닌 묶음만 템플릿이 `data-level="advanced"`를 직접 단다.
- **고급 칸의 이름표는 기술 용어를 그대로 둔다**(컨텍스트·CPU 스레드·캐시 양자화·GPU 레이어·SWA 전체 캐시·Temperature·Top K…) — 고급을 켜는 사람은 그 이름으로 찾는다. 쉬운 이름은 숨긴 값 알림의 표(`NOTICE_NAMES` — 대화 기억 길이·창의성·단어 후보 수…)에만 쓴다. 빠른 생성(MTP)만 고급 이름표에도 "빠른 생성 (MTP)".
- **대화 모델 탭 고급 카드 셋**: '성능·메모리'(컨텍스트·CPU 스레드·캐시 양자화·GPU 레이어·빠른 생성·SWA)·'그래픽카드 세부'(실행 백엔드·카드별 사용/비율·분할 방식, 합친 모델 줄은 분할 방식이 텐서 병렬일 때만)·'샘플링'. 요약 줄("코어: … · mmproj ✓ · MTP ✓")은 고급 화면에만.
- **그래픽카드 메모리 예상**: '대화 모델' 카드 안. 카드가 여럿이면 카드별 줄(카드 이름은 `data-user-text`) — 합치지 않는다(어느 카드가 모자란지가 중요). 수준 낱말은 여유 있음·부족할 수 있음·켜지지 않을 가능성이 높음, 부품 합계 뒤에 "대략적인 값이며 다른 프로그램이 쓰는 메모리는 빠져 있습니다". 서버 비고는 3b단계에서 쉬운 말이 됐으니 기본 화면에 그대로 보이고 사유 원문(`tech`)만 '▸ 자세히'. 고급 카드의 슬롯 줄도 같은 부품 이름·낱말("(KV 미상)"은 뺐다 — 서버 비고가 같은 말을 한다).
- **고를 모델 안내 항목** "대화 모델을 고르세요"(값 "", 펼친 목록에는 숨김) — 빈 칸으로 보이지 않게.
- **받은 캐릭터 말투(LoRA) 이름**: 서버 등록부 응답에 읽기 전용 `character`·`file` 두 칸을 더했다(웹에 파일 이름 규칙을 다시 쓰지 않는다). 직접 넣은 파일은 확장자를 뺀 파일 이름, 원래 파일 이름은 풍선 도움말. 홈 정보 줄도 같은 도우미.
- **맨 위 카드**: 버튼 이름 [이 컴퓨터 (그래픽카드)]·[외부 서비스 (API)], 설명은 버튼 묶음의 풍선 대신 카드 아래 한 줄. 영어 '저사양'은 "Low VRAM" → "Low spec". 동작(누르면 확인 뒤 저장·재시작)은 그대로 — 저장 모델 단계(§5-2).
- **Task 순서**: 맨 위 카드·전환 안내(Task 5)를 외부 서비스 화면(Task 6)보다 먼저 — 전환 안내 카드 문구를 먼저 새 이름으로 바꾸고 Task 6이 화면 전체를 다시 짠다.
- **외부 서비스 화면**: [키 저장]은 그대로(§5-2 밖). "키 받는 곳 ↗"은 서비스별 키 페이지 다섯(2026-10-14 확인 — OpenAI·Anthropic·Google AI Studio·xAI·OpenRouter, OpenAI Responses는 OpenAI와 같은 키), '사용자 정의'는 숨김. 모델 고르기는 [연결 확인]으로 받은 목록(대화용 앞)이고 고르면 고급 '모델 ID 직접 입력' 칸에 들어간다 — 저장되는 값은 그 칸 하나. 주소 칸은 '사용자 정의'일 때만 기본 화면. [연결 확인] 실패는 서버의 쉬운 사유 + 서비스 원문은 '▸ 자세히', 네트워크 오류는 공용 번역, 그 밖의 예외는 "연결 확인을 마치지 못했습니다".
- **목소리**: 저장되는 `TTS_MODE`(0·1·2)는 그대로 두고 화면만 '목소리 사용'·'처리 장치' 두 칸 — 목소리를 꺼도 처리 장치 고른 값은 남는다. 감정 분석은 켜고 끄는 칸이 없어 카드째 고급. 기본 화면 [미리 듣기]는 첫 감정 줄(보통 '기본')의 목소리. '▸ 캐릭터 목소리 바꾸기'는 접혀 있고 저장 경고가 붙으면 펼친다. "원샷 클로닝"·"PCM 권장"·"FFmpeg"는 뺐다. 말 속도는 "1.00배"(느리게–빠르게). 읽을 언어 '한국어'는 문맥 번역(언어 토글의 "한국어"와 영어가 다르다).
- **미리 듣기 거절 문구(서버)**: "목소리가 꺼져 있습니다 — '목소리 사용'을 [예]로 바꾸고 [설정 적용]을 누른 뒤 다시 누르세요" 등 셋 — 옛 문구가 없어진 칸(TTS 사용·GPU 모드)을 가리켰다. 거절 코드는 그대로.
- **듣기**: 모델 이름은 "기본 모델 (약 1GB)"·"정확한 모델 (약 2.5GB)"(기술 이름은 고급 카드 안내 한 줄에), 따로 있던 다운로드 카드는 '음성 인식 세부'에 합쳤다([정확한 모델 받기]). 설치 안 된 정확한 모델 경고는 기본 화면 '듣기' 카드에(켜는 곳에서 보여야 서버 시작 실패를 막는다). 캐릭터 앱 화면 이름 셋(트레이 '마이크'·설정 '음성' 탭·'내 목소리만 듣기')을 `client_screens.js`에 더했고, 영어가 캐릭터 앱 번역 표와 같은지 테스트가 본다.
- **숨긴 값 알림**: 저장된 값 기준(폼에서 바꾸고 적용하지 않은 값은 [설정 적용] 뒤 다시 읽어 반영), 지금 화면이 아닌 쪽(`[hidden]`)의 칸은 빼고, 고급 화면에서는 숨긴다. 캐시 양자화 빈 값 ≡ `f16`(화면이 빈 값을 `f16`으로 저장한다 — 안 그러면 처음 그대로 적용만 해도 알림이 뜬다). 줄은 탭 구역 맨 끝, [보기]는 첫 칸으로.
- **바로 가기 초점**: 칸의 첫 입력 요소(꺼져 있으면 칸 자체에 `tabindex="-1"`), 같은 키의 칸이 여럿이면 보이는 것, 강조 2.4초. 칸을 못 찾거나 키가 없으면 탭의 보이는 첫 제목.
- **문구 게이트**(`test_basic_view_copy.py`): 기본 화면에만 쓰는 모듈은 통째로, 섞인 모듈은 기본 화면 카드 조각과 이름 붙인 상수만. 풍선 도움말(`title`)은 뺀다 — 수집기도 보지 않고, 파일·폴더 이름(Models/LLM 등)이 들어 있다.
- 확인용 관리 서버 포트는 3985(실제 패널 3990~4009·홈 단계 확인 3980과 겹치지 않게).

## 이 단계가 하지 않는 것(다음 단계·후속)

- 저장 모델(스펙 §5-2) — [키 저장]을 [설정 적용]에 합치기, 맨 위 두 버튼의 즉시 저장·재시작을 "고르고 [설정 적용]"으로, `main.js`의 적용 결과 안내("설정 저장됨 — 메인 서버를 재시작합니다 …")와 재시작 확인창 문구. 패널 안 창(§5-1·§5-3) — 브라우저 `confirm`.
- 목소리 파일 오류·저장 경고 사유의 옛 이름 — 서버 `tts_preview.py`(400 사유 "참조 음성은 사용자 폴더…"·"WAV 헤더를 읽을 수 없습니다(PCM .wav 권장)")·`config_service.py`(저장 경고 "참조 음성[{0}]: {1}"와 사유 "대사가 비어 있습니다 — 참조 음성의 대사를…"). 저장 경고 템플릿은 웹 `ref_audio.js`(`REF_MSG_TPL`)와의 계약이고 서버 테스트가 고정해 저장 모델 단계에서 함께 바꾼다. 미리 듣기 실패(502)의 기술 사유("HTTP 500"·예외 이름)도 상태 줄에 그대로 붙는다 — 서버에 `tech` 칸을 더해 '▸ 자세히'로 옮기는 것은 그때.
- 기본 화면에서 [설정 적용]이 고급 칸(숫자 칸 범위 밖 등) 때문에 막힐 때 '고급 설정 보기'를 켜고 그 칸으로 옮기기 — 지금은 탭만 연다(`main.js` `blockedByInvalidFields`, 저장 모델 단계).
- 탭 안 결과(저사양·원래대로·키 저장 등)를 카드 안 상태 줄로 옮기기 — 지금은 홈 단계 Task 7처럼 사이드바 알림(문구만 바꿨다).
- 고급 카드의 남은 개발 용어("최소 하나의 GPU는 선택되어야 합니다"·"GPU 감지 실패"·"No GPU"·"[LoRA 합치기] …" 기록 줄·풍선 도움말의 파일 이름) — 고급이라 그대로.
- `api.js`의 "METHOD /path → status" 폴백(모든 탭 공통)·'기록·진단' 로그 카드 이름 — 다른 탭 단계.
- 나머지 탭(캐릭터·기억·다운로드·기기 연결·데이터·업데이트·정보·기록·진단)의 기본 화면 — 5b단계부터.
- 설명서(덩어리 3): `docs/manual/{ko,en}/server/llm.md`·`tts-filter-rag.md`(목소리·듣기)·`monitoring.md`가 옛 화면(로컬/API·'모델 지정'·고급 설정 접기·TTS GPU 모드·원샷 클로닝)을 설명한다 — 이 단계 뒤 고친다. `SHOTLIST.md`의 두 탭 그림도 다시 찍는다. **설명서를 고치기 전에는 배포하지 않는다.**
- 실측 점검표: 실제 키로 [연결 확인]·모델 고르기, 미리 듣기 소리, 정확한 모델 받기, 저장된 고급 값이 있는 실제 설정에서 알림·[보기].

## 계획 검증 기록(2026-10-15)

- 시작 상태: `3be41f84` + 홈 계획 Task 2~8을 적용한 복사본(홈 단계 끝 — 웹 계약 118·문구 게이트 5·번역 게이트 44, 수집기 756개 중 위반 194건). 코드는 스크래치 git 저장소에 Task마다 커밋하며 먼저 쓰고, 계획의 편집은 그 커밋 차이에서 만들었다(같은 파일의 편집은 위에서 아래로, '바꾸기 전'은 그 시점에 정확히 한 번 나올 때까지 앞뒤 줄을 붙였다. 파일 끝에 붙는 것은 덧붙이기, 번역 표는 도구로).
- 재생(`verify_plan.py --node --redfull`): 시작 상태 복사본에 Task 1~10을 차례로 적용 — 편집 154곳(Task 10의 일부러 넣었다가 되돌리는 2곳 포함) 모두 그 시점에 줄 단위로 정확히 한 번. 빨간 단계는 적힌 수만큼 실패하고 파일 전체를 돌려도 실패하는 테스트가 같다(Task 1·2 각 3개, Task 3 1개, Task 4 2개, Task 5 5개, Task 6~9 각 1개, Task 10은 일부러 넣은 금지어로 1개). 초록 단계 통과 — 웹 계약 118 → 119 → 121 → 122 → 123 → 124 → 125 → 126 → 127 → 128, 문구 게이트 5 → 6, 번역 게이트 44(매 Task, `missing web` = `[]`), 등록부 34(Task 4), 미리 듣기 35 + 1 건너뜀(Task 7), 관련 서버 테스트 273 + 1(Task 10), `scripts/i18n`·`scripts/ui` 135 + 1. Task마다 고친 JS의 Node ESM 문법 검사 통과(28번). 끝 상태는 스크래치 저장소의 Task 10 커밋과 파일 단위로 같다(`diff -r`).
- 브라우저(Task마다 — 스크래치 복사본의 관리 서버 하나(포트 3985, 기동 점검 끔·새 설치 데이터) + 헤드리스 크로미움 하나): `?view=simple|advanced` × `ko|en`에서 페이지 오류 0, 보이는 탭(기본 10·고급 11) 모두 열림, 실패 카드 0, 대화 모델 탭 카드는 기본 맨 위·대화 모델·대화 기능, 고급은 성능·메모리·그래픽카드 세부·샘플링까지(Task 1부터). API 응답·WS 상태 프레임을 브라우저에서 바꾼 가짜 상태 11가지(새 설치·외부 서비스 xAI·사용자 정의·메모리 예상 카드 하나/둘/부족/조회 실패/네트워크 끊김·목소리 그래픽카드/CPU·고급 값 바꿈)에서 대화 모델 탭 글의 금지어 — Task 1~4 58건·Task 5 56건(옛 외부 서비스 화면 — Task 6이 고친다), Task 6부터 0건. 숨긴 값 알림은 Task 9부터(대화 모델 탭 "(대화 기억 길이, 창의성)"). 콘솔 오류는 일부러 끊은 메모리 예상 조회(`net::ERR_FAILED` 4)와 미리 듣기 거절(503 4 — 끝 상태 동작 확인)뿐. Task 6 스모크는 다른 작업이 같은 이름의 확인 서버를 끄면서 끊겨 한 번 다시 돌렸다(그래서 Task 10의 끄기는 PID로 한다).
- 동작 확인(끝 상태, 가짜 모델 폴더 — 받은 말투 `lucia-gemma4_31b.lora.gguf`·직접 넣은 `my-style.lora.gguf`): 고급 칸 진단(분할 방식) 바로 가기 → 버튼 이름 "'고급 설정 보기'를 켜고 대화 모델로 가기", 누르면 고급이 켜지고 그 칸(선택 칸이 꺼져 있어 칸 묶음)에 초점·강조·화면 안. 탭만 가리키는 진단·'처음 설정' ② → 대화 모델 탭 첫 제목 "어디서 대화를 처리할까요?"에 초점. 말투 드롭다운 "없음 (원래 말투)"·"루시아"(풍선 `lucia-gemma4_31b.lora.gguf`)·"my-style", 홈 정보 줄 "캐릭터 말투(LoRA): 루시아". [연결 확인] 실패 → "실패: 서비스가 API 키를 받아들이지 않았습니다 — …"와 '▸ 자세히'(`RuntimeError: HTTP 401`), 성공 → 모델 고르기에 대화용 3개가 앞, 고르면 고급 '모델 ID 직접 입력' 칸에 들어간다. 키 받는 곳 링크(xAI), 사용자 정의는 링크 숨김·주소 칸 기본 화면. 목소리: CPU 저장값 → 예·CPU, 아니오 → `TTS_MODE` 0(처리 장치 잠김, 고른 값 유지), 다시 예 → 2, 그래픽카드 → 1. 접기 펼침, 언어 이름(자동·한국어·일본어·중국어·영어 / Auto·Korean·Japanese·Chinese·English), [미리 듣기] → 서버 꺼짐 사유, 목소리 꺼짐 거절은 새 문구, 저장 경고 → 접기가 펼쳐진다. '듣기' — 설치 안 된 정확한 모델 저장값이면 기본 화면에 경고, 고급에 '음성 인식 세부'(정확한 모델 항목 잠김). 숨긴 값 알림 — 두 탭에 하나씩(대화 기억 길이·창의성 / 감정 분석 처리 장치·음성 인식 모델 크기 — 캐시 양자화 `f16`과 그래픽카드 구성 키는 세지 않는다), 고급 화면에서는 없음, [보기] → 고급이 켜지고 감정 분석 처리 장치 칸에 초점·강조, 외부 서비스 xAI + 주소를 바꾼 저장값 → "외부 서비스 주소" 하나(숨은 이 컴퓨터 화면의 대화 기억 길이는 세지 않음), 사용자 정의 → 없음. 실제 저장(스크래치 서버에 PUT): 처음 그대로 적용 → 알림 없음, 창의성 0.5로 적용 → 같은 페이지에서 고급을 끄자마자·새로 읽은 뒤 모두 "(창의성)", 0.8로 되돌려 적용 → 없음.
- 수집기(`scripts/ui/collect_panel.py`, 끝 상태 — 새 설치 데이터): 검사 682개 · 위반 143건(홈 단계 끝 756개 · 194건). `tab/llm` 0건(한국어 17·영어 17개 — 홈 단계 끝 34·34개에 13·13건), `tab/ttsfilter` 0건(25·25개 — 홈 단계 끝 45·45개에 14·11건), 홈·사이드바 0건. 남은 143건은 다음 탭별 단계의 탭 안 문구(정보 80·다운로드 22·기기 연결 19·데이터 14·기억 6·캐릭터 2). 가짜 상태·동작 확인 중 두 탭에서 모은 글 764개(외부 서비스 화면·연결 확인 결과·접기 안·듣기 경고·숨긴 값 알림 포함)도 금지어 0건.
- 다시 돌려 보는 도구(검토용, 저장소 밖): 스크래치 `p5aplan/`(`HOWTO.txt`) — `dev/`(Task별 커밋 `t0`~`t10`)·`gen_ops.py`(커밋 차이 → 편집)·`tmpl/`·`make_parts.py`·`build.py` → `plan_src.md`·`plan_final.md`, `verify_plan.py <plan_src.md> base <작업 폴더> [--from=N] [--upto=N] [--node] [--redfull] [--snap=snap]`, `base/`(= 홈 단계 끝), 브라우저 `smoke_driver.py <첫 Task> <끝 Task>`(포트 3985)·`run_smoke.py <트리> <이름> [--collect]`·`smoke_tabs.py`, 결과 `smoke_t1~9.json`·`smoke_end.json`·`collected_end.json`·`shots_end/`.
