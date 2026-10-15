# 관리 패널 사용자 중심 UI 6단계 — 패널 안 확인·입력 창(스펙 §5-1)과 위험한 동작(§5-3) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 관리 패널 웹 UI(`OpenMascotAI_Server/Ui/web/js`)에 남은 브라우저 기본 창 34곳(`confirm` 32·`prompt` 1·`alert` 1, 파일 12개 — 스펙 §1의 "38곳"은 5a~5d에서 줄었다)을 접근성 있는 패널 안 창 하나(`js/dialog.js`)로 바꾸고, 창마다 본문을 공통 설계 §5-4대로 다시 쓴다 — 제목은 하려는 일을 묻는 말("대화 기록을 모두 지울까요?"), 본문 목록은 바뀌거나 지워지는 것·남는 것·되돌릴 수 있는지, 버튼은 [취소]와 하는 일 이름(동사 — "모두 지우기"·"저장하고 다시 시작"·"받기 취소" 등, '확인'·'예' 없음)이고 지우거나 버리는 일은 빨간 주 버튼이다(승인한 시안 panel-d.html과 같은 모양). 입력이 필요한 곳(대화 이름 바꾸기 — 예전 `prompt`)은 같은 창의 입력 칸, 언어 저장 실패(예전 `alert`)는 창이 아니라 사이드바 알림이다. 확인을 하나 새로 붙인다 — [합친 모델 삭제](스펙 §5-3: 수 GB, 다시 만드는 데 10분 안팎). 패널 안 창은 브라우저 기본 창과 달리 페이지를 멈추지 않으므로(그사이 상태 프레임·진행 메시지·늦게 온 응답이 온다) 답을 받은 곳마다 그사이 바뀌었을 수 있는 것(서버가 켜졌는지·받기가 끝났는지·표를 다시 그렸는지·다른 작업이 시작됐는지)을 다시 보고, 이제 맞지 않으면 그 자리 결과 줄에 한 줄 알리고 그만둔다(5d 최종 검토). 끝나면 `Ui/web/js`에 브라우저 기본 창 호출이 0건이고(정적 게이트), 창 글이 금지어 검사를 한국어·영어로 통과하며(문구 게이트), 페이지를 떠날 때의 브라우저 자체 경고(beforeunload)는 그대로다.

**Architecture:** 창 하나 `js/dialog.js`(새, Task 1)가 `confirmDialog(spec)` → `Promise<boolean>`, `promptDialog(spec)` → `Promise<string|null>`을 내보낸다 — 부르는 쪽은 예전 `if (!window.confirm(…)) return;` 한 줄을 `if (!(await confirmDialog(xDialog()))) return;` 한 줄로 바꾼다. 창 글은 부르는 모듈의 **이름이 …Dialog인 함수**(창 글 만들기 — `{title, items, confirm, cancel?, danger?, fallback?}`, 입력 창은 `label·value·maxLength`)가 만들고(번역은 거기서 `t()`), 창은 `index.html`의 새 `#dialog-root`(파일 선택기·진단 묶음 미리보기의 `#modal-root`와 따로, 그 위)에 textContent로만 그린다. 접근성: `role="alertdialog"`(확인)·`"dialog"`(입력) + `aria-modal`·`aria-labelledby`(제목)·`aria-describedby`(본문 목록), 열면 포커스가 창 안으로(위험한 일이면 [취소], 입력 창은 입력 칸 — 글을 골라 둔다, 그 밖에는 하는 일 버튼), Tab·Shift+Tab은 창 안에서 돌고, Esc·바깥 누르기는 취소(한글 조합 중의 키는 조합 몫), 누르고 있던 Enter의 반복은 창 버튼을 누르지 않으며, 바탕(body의 다른 자식)은 `inert`. 닫으면 바탕을 풀고 창을 비운 뒤 포커스를 연 요소로 돌려주고 나서 답을 넘긴다 — 연 요소가 사라졌거나(표를 다시 그림) 꺼졌으면 같은 표의 같은 행·같은 동작(`row_focus.js`) → `spec.fallback` → 연 요소가 있던 카드 제목 → 그 탭의 첫 제목 → 지금 탭의 사이드바 버튼 순(body로 떨어지지 않는다). 창은 한 번에 하나(줄을 선다 — 브라우저 기본 창처럼 차례로). 나타나는 효과는 움직임 줄이기를 켜지 않았을 때만. 부르는 곳마다 답 바로 아래에 "창이 열린 동안" 주석과 함께 다시 보는 것(또는 다시 볼 것이 없는 까닭)을 적고 웹 계약 테스트가 그 꼴을 본다(Task 1). 기본 화면 문구 게이트는 `Ui/web/js` 전부에서 …Dialog 함수를 찾아 그 글(과 그 함수가 부르는 같은 파일의 글 도우미)을 한국어·영어로 보므로 새 창도 저절로 검사에 들어간다(Task 1). Task 2~6이 영역별로 부르는 곳을 바꾸고 각 영역의 옛 계약 테스트를 새 꼴로 고친다 — main.js와 홈(Task 2, 네이티브 창 X 확인 문장 `openmascotai.CLOSE_TEXTS`도 같은 말로), 대화 모델 탭(Task 3, 합친 모델 삭제 확인 새로), 캐릭터·기억(Task 4), 다운로드·기기 연결(Task 5), 데이터·업데이트(Task 6). Task 7은 브라우저 기본 창 0건 정적 게이트, 창을 여는 곳 수 고정, 다른 패널 안 창(진단 묶음 미리보기·파일 고르기) 문구 게이트(홈 게이트가 이 단계로 미뤄 둔 것 — '접속 토큰' → '접속 코드'), 화면 확인·수집기. 스펙: `docs/superpowers/specs/2026-10-13-control-panel-ui-design.md` §5-1·§5-2(다음 단계 — 이 계획의 글이 어긋나지 않게만)·§5-3·§9, 상위 `docs/superpowers/specs/2026-10-13-user-centered-ui-design.md` §5-1·§5-4·§6-2.

**Tech Stack:** 바닐라 ES 모듈 JS·HTML·CSS(빌드 없음), pytest(웹 정적 계약 테스트 `tests/manager/test_web_ui_static.py`·기본 화면 문구 게이트 `tests/manager/test_basic_view_copy.py`·`tests/runtime/test_openmascotai.py`), Python(`scripts/i18n` 번역 도구·게이트, `scripts/ui` 금지어 검사기·수집기), playwright(`uv run`, 마지막 확인만).

**작업 환경:**
- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`, 브랜치 `feature/user-centered-ui`. **5d단계가 끝난 HEAD `1cc7b4b9`("5d 마무리 ②")에서 시작한다.** 시작 전에 `git status --short`에 `?? result.json`과 아직 커밋하지 않은 이 계획 문서 말고는 없어야 한다(다른 일의 미커밋 변경이 이 계획의 커밋에 섞이지 않게).
- 이 계획의 모든 '바꾸기 전' 글은 HEAD `1cc7b4b9`의 복사본에 Task 1부터 차례로 적용하며, 그 단계 시점에 파일 안에서 줄 단위로 정확히 한 번 나오는 것을 스크립트로 확인했다(아래 계획 검증 기록). **실행 전에 각 Task의 '바꾸기 전'을 실제 HEAD에서 한 번 더 확인하고(5d 검토 수정 커밋이 뒤에 들어올 수 있다), 맞지 않으면 짐작해 고치지 말고 그 자리의 실제 글을 보고 '바꾸기 전'만 실제 글로 맞춘다(바꾼 뒤의 뜻은 그대로) — 판단이 서지 않으면 멈추고 보고한다.** 이 계획에는 통째로 다시 쓰는 파일이 없다(새 파일은 `js/dialog.js` 하나).
- 파이썬은 반드시 `C:/Users/RPIO_DEV_EX/.conda/envs/ProjectLucia/python.exe`(아래 `$PY`). 셸의 `python`은 시스템 파이썬이라 pytest가 없다. pytest에는 늘 `-p no:cacheprovider`를 붙인다. 웹 계약 테스트·서버 테스트는 `OpenMascotAI_Server` 폴더에서, 번역 게이트(`$PY -m pytest scripts/i18n -q -p no:cacheprovider`, 44개)는 저장소 루트에서 돌린다. **번역 도구(`scripts/i18n/i18n_scan.py`)는 환경 변수 `PYTHONIOENCODING=utf-8`을 주고 돌린다** — 이 PC의 cp949 콘솔에서 `sync`가 '−' 출력 때 죽는다(PowerShell: `$env:PYTHONIOENCODING = "utf-8"`, Git Bash: 명령 앞에 `PYTHONIOENCODING=utf-8 `).
- 파일은 Edit(바꾸기 전 → 바꾼 뒤를 정확히 맞춰)·Write 도구로 고친다. **셸 heredoc으로 코드를 쓰지 않는다** — 이 환경의 셸은 역슬래시를 바꿔 쓴다(`\\` → `\`, `\n`이 줄바꿈이 된다 — 이 계획을 쓰는 중에도 재현됐다). 이 환경의 Write/Edit는 `\uXXXX` 이스케이프를 풀어 저장한 사고가 있었다 — 이 계획의 '바꾸기 전'·'바꾼 뒤'·새 코드에는 `\u`가 없다(그런 줄 — `js/i18n.js`의 `keyOf`·`table` 주석 — 은 건드리지 않는다). JS 글자열 안의 `\n`(예전 확인 창 문장을 잇던 줄바꿈)과 테스트의 정규식 `\w`·`\s`·`\(`는 그대로 쓴다(풀리지 않는다). 채움 JSON도 한국어·기호를 글자 그대로 쓴다.
- '바꾸기 전'이 여러 줄이면 그 묶음 전체가 한 번에 맞아야 한다(Edit의 old_string). 같은 파일의 편집은 적힌 순서대로(위에서 아래로) 한다 — 뒤 편집의 '바꾸기 전'은 앞 편집이 끝난 글을 기준으로 정확히 한 번 나온다. 새 파일(`js/dialog.js`)은 Write로 쓴다. 테스트 파일·`style.css`·`tabs/memory.js`에 덧붙이는 블록은 그 파일 맨 끝에 붙인다(첫 줄의 빈 줄까지 그대로).
- 웹 JS는 Node 없이 정적 계약 테스트로 지킨다 — 괄호 균형(`test_js_modules_have_balanced_brackets` — `js/` 폴더를 훑으므로 새 `dialog.js`도 저절로 들어간다), 상대 import 경로, 이름 import(`test_js_named_imports_resolve_to_exports` — 탭 모듈의 새 `import { confirmDialog … } from "…/dialog.js"`도 본다). 커밋 전 자체 점검으로 새로 만들거나 고친 모듈의 문법을 playwright에 딸린 Node로 본다 — `"C:/Users/RPIO_DEV_EX/.conda/envs/ProjectHiyori_Server/Lib/site-packages/playwright/driver/node.exe" --input-type=module --check < 파일.js`(출력 없이 종료 코드 0이면 통과). `node --check 파일.js`는 형식 표시 없는 ES 모듈에서 깨진 파일도 0으로 끝나므로 쓰지 않는다.
- 서버 규칙(`OpenMascotAI_Server/CLAUDE.md` 4번): 웹 JS의 새 한국어 문구는 `t()`로 감싸고, 모듈 최상위 상수로 두는 문구는 `// loc-key`. 문구를 더하거나 지우는 Task는 커밋 전에 번역 표를 도구로 맞춘다 — 저장소 루트에서 `PYTHONIOENCODING=utf-8`로 `$PY scripts/i18n/i18n_scan.py sync` → 저장소 밖(스크래치 폴더)에 Write로 채움 JSON → `$PY scripts/i18n/i18n_scan.py fill web <파일>` → `$PY scripts/i18n/i18n_scan.py missing web`이 `[]`. `sync`는 코드에서 사라진 옛 문구를 표에서 지운다(− 숫자 — 예전 확인 창 문장들). 채움 파일은 `[{"ko", "ctx", "en"}]` 목록 모양(문맥 없는 줄은 `"ctx": ""`). 영어는 기존 이름과 맞춘다(Apply settings·Restart·Discard changes·Save as profile·Restore previous text·Create·Create new·Restore from backup·Create a backup file now·Low spec·Restore·Build merged model·Notes to remember 등), 대시는 ` - `.
- 창 글 규칙(공통 설계 §5-4, 승인 시안 panel-d.html): 제목은 하려는 일을 묻는 말("…할까요?" — 입력 창은 하는 일 이름 "대화 이름 바꾸기"), 본문은 목록 — "지워지는 것: …"·"남는 것: …"·되돌릴 수 있는지(자동 백업이 켜져 있어야 되돌릴 수 있는 일은 그렇다고, 아니면 "되돌릴 수 없습니다"), 버튼은 [취소](또는 상황에 맞는 이름 — 받기 취소 창의 [계속 받기], 다시 시작 창의 [나중에 하기]) + 하는 일 이름. 지우거나 덮거나 버리는 일만 빨강(`danger: true` — 첫 포커스는 [취소]), 폼만 바꾸거나 저장·다시 시작하는 일은 파랑. 창 안의 대괄호는 지금 화면에 있는 버튼 이름에만(그 창의 [취소] 포함), 카드 이름은 따옴표. 새로 읽는 일(되돌리기·처음으로·프로필 불러오기·언어·변경 취소·설정 칸 저장)의 창은 `dirty.js`가 아는 것만 사라진다고 말한다 — "[설정 적용]을 누르지 않은 설정 변경"(5d 최종 검토 — 그 밖의 저장하지 않은 입력은 아직 셀 수 없다; [변경 취소]·언어 창만 "저장하지 않은 다른 입력(기억 탭에서 쓰던 글 등)도 사라집니다"를 늘 붙인다 — 버리는 것 자체가 그 창의 일이라서). 사용자 데이터(기억 내용·고른 파일 이름)는 `{label, text, user: true}` 줄 — `data-user-text`로 그려 금지어 검사에서 뺀다.
- 용어(공통 설계 §5-1, `scripts/ui/terms.json`): 서버(메인 서버 아님 — '관리 서버'도 창 글에 쓰지 않는다: 문구 게이트가 따로 본다)·관리 패널·데이터(DB 아님)·대화 기록·기억·캐릭터 앱·대화 모델·캐릭터 말투(LoRA)·접속 코드(토큰 아님)·그래픽카드. 관리 패널 말투는 합니다체.
- 저장 방식(스펙 §5-2 — [키 저장] 없애기, 로컬/API 전환은 고르기만 하고 [설정 적용] 때 창으로 알리기, 바뀐 것이 없으면 [설정 적용] 꺼짐, 저장하지 않은 입력 경고)은 **다음 단계**다 — 이 계획은 동작을 바꾸지 않고(예/아니오 뒤에 하는 일은 예전 그대로) 창과 글만 바꾼다. 창 글은 다음 단계와 어긋나지 않게 썼다(예: API 키 [삭제] 창은 없어질 [키 저장]을 부르지 않는다) — 다음 단계에서 다시 고칠 글은 아래 '이 단계가 하지 않는 것'에 적었다.
- CPU 사용을 낮게(이 PC의 멈춤 이력): Task마다 웹 계약 테스트·문구 게이트·번역 게이트·적힌 서버 테스트 파일만, 관리 서버 하나·헤드리스 브라우저 하나씩. 서버 테스트 전체는 Task 7 커밋 뒤 한 번만(선택).
- Expected의 테스트 수는 5d 끝(`1cc7b4b9`) 복사본에서 잰 값이다(웹 계약 162개 → Task 1 뒤 166 → 168 → 169 → 170 → 171 → 172 → Task 7 뒤 174, 기본 화면 문구 게이트 10 → Task 1 뒤 11 → Task 7 뒤 12, 번역 게이트 44, `tests/runtime/test_openmascotai.py` 48). **실제 HEAD에 5d 검토 수정 커밋이 더 들어와 테스트가 늘었으면 `passed` 수만 다를 수 있다 — `failed` 수와 실패하는 테스트 이름이 같으면 된다.**
- 추적하지 않는 `result.json`(저장소 루트)은 건드리지 않는다. `git add`는 각 Task에 적은 파일만. 푸시하지 않는다.
- 커밋 메시지 끝 줄 `Co-Authored-By:`의 모델 이름(아래 예시는 `Claude Opus 5.5`)은 구현하는 모델의 이름으로 바꿔 쓴다.
- uv 경로: `C:/Users/RPIO_DEV_EX/AppData/Local/Microsoft/WinGet/Packages/astral-sh.uv_Microsoft.Winget.Source_8wekyb3d8bbwe/uv`(PATH에 없으면). 지금 uv가 고르는 최신 playwright(1.64)는 이 PC에 깔린 크로미움(빌드 1243)과 맞지 않아 실행이 실패한다 — `--offline --with "playwright==1.63.0"`으로 고정한다(Task 7).
- 실제 관리 패널(`openmascotai.py`)은 3990~4009 포트를 쓴다 — 이 계획의 확인용 관리 서버는 **3986**에 PowerShell `Start-Process -PassThru`로 띄우고(Task 7), 끌 때는 받은 PID로 그 프로세스만 끈다 — 같은 이름의 실행기를 다른 작업도 띄우므로 스크립트 이름으로 골라 끄지 않는다. PowerShell을 다른 프로그램(파이썬 등)에서 부를 때는 출력을 파이프로 받지 않는다 — `Start-Process`로 띄운 서버가 그 파이프를 물려받아 부른 쪽이 끝나지 않는다. PID는 파일에 써서 받는다.
- **안전·개인정보**: 확인용 관리 서버(Task 7)는 이 PC의 실제 데이터(`OpenMascotAI_Server/data/` — 대화·기억·설정·백업)를 쓴다. **창은 열어 보고 [취소]·Esc·바깥 누르기로만 닫는다 — 창의 하는 일 버튼(모두 지우기·되돌리기·처음으로 되돌리기·삭제·덮어쓰기·불러오기·받기 취소·끄기·새로 만들기·종료·지금 업데이트·저장하고 다시 시작·외부 서비스로 바꾸기·그래도 시작·언어 바꾸기 등)은 누르지 않는다.** 하는 일 버튼 쪽 동작은 계획을 검증할 때 스크래치 복사본(새 데이터)에서, **모든 POST·PUT·DELETE를 브라우저 안에서 가짜로 답해** 확인했다(아래 검증 기록 — 스크래치 서버에도 닿지 않았다). 예외는 하나 — 칸을 만졌으면 끝에 [변경 취소]의 창에서 [변경 버리기]로 되돌린다(저장된 설정을 다시 불러올 뿐 데이터·설정 파일에는 아무것도 쓰지 않는다). 기억 탭은 실제 대화 제목·기억이 보이므로 이 확인에서 열지 않는다(입력 창은 가짜 글로 — Task 7 Step 8).

---

## 파일 구조

| 파일 | 역할 |
|---|---|
| `OpenMascotAI_Server/Ui/web/js/dialog.js` (새) | 패널 안 확인·입력 창 하나 — `confirmDialog`·`promptDialog`, 접근성(역할·aria·포커스 가두기·inert·Esc·바깥 누르기·키 반복), 포커스 돌려주기, 한 번에 하나 |
| `OpenMascotAI_Server/Ui/web/index.html` | `#dialog-root`(창 틀), 머리 주석 |
| `OpenMascotAI_Server/Ui/web/css/style.css` | 창 규칙(바탕·창·본문 목록·노란 줄·입력 칸·버튼 줄·움직임 줄이기), 머리 주석 |
| `OpenMascotAI_Server/Ui/web/js/row_focus.js` | 머리 주석(부르는 곳 — dialog.js) |
| `OpenMascotAI_Server/Ui/web/js/main.js` | [설정 적용]의 다시 시작·저장 뒤 다시 시작·처리 방식 전환·[변경 취소]·언어 전환·[프로그램 종료] 창(창 글 …Dialog), 언어 저장 실패는 사이드바 알림, 창 뒤 다시 보기 |
| `OpenMascotAI_Server/openmascotai.py` | 네이티브 창 X 확인의 서버 줄(`CLOSE_TEXTS` — 웹 종료 창과 같은 문장, '메인 서버' → '서버') |
| `OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js` | 홈 [시작] 전 점검 창(`startDialog`), 창 뒤 다시 보기 |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js` | [저사양]·[원래대로] 창 |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js` | API 키 [삭제] 창, 지운 뒤 포커스는 키 칸 |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm/model_select.js` | 새 확인 — [합친 모델 삭제] 창, 창 뒤 다시 보기, 숨는 버튼의 포커스 |
| `OpenMascotAI_Server/Ui/web/js/tabs/llm.js` | 합친 모델 줄이 숨을 때 포커스(분할 방식 칸·카드 제목) |
| `OpenMascotAI_Server/Ui/web/js/tabs/character.js` | 컨셉 덮기 창, 창 뒤 다시 보기(서버가 켜지면 만들지 않는다) |
| `OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js` | 프로필 저장(적용된 설정)·덮어쓰기·불러오기·불러온 뒤 다시 시작·삭제 창 |
| `OpenMascotAI_Server/Ui/web/js/tabs/memory.js` | 대화 이름 바꾸기(입력 창)·대화 삭제·기억 삭제·초기화 두 버튼 창, 창 뒤 다시 보기(목록에서 사라졌으면 하지 않는다) |
| `OpenMascotAI_Server/Ui/web/js/tabs/library.js` | 받기 [취소] 창, 창 뒤 다시 보기(그사이 끝났으면 보내지 않는다) |
| `OpenMascotAI_Server/Ui/web/js/tabs/devices/remote.js` | 접속 코드 [새로 만들기]·[끄기] 창 |
| `OpenMascotAI_Server/Ui/web/js/tabs/sql.js` | [백업에서 되돌리기]·[대화 기록 모두 지우기]·[서버 설정 처음으로] 창(지우기 둘은 두 번), 창 뒤 다시 보기 |
| `OpenMascotAI_Server/Ui/web/js/tabs/sql/browser.js` | 개발자 도구 serverSettings 칸 저장·[선택 행 삭제] 창, 창 뒤 다시 보기 |
| `OpenMascotAI_Server/Ui/web/js/tabs/update.js` | [지금 업데이트] 창, 창 뒤 다시 보기 |
| `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/diag_bundle.js`·`js/modal.js` | 진단 묶음 미리보기 문구('접속 코드'), modal.js 머리 주석(Task 7) |
| `OpenMascotAI_Server/Ui/web/i18n/en.json` | 새 문구 영어(도구가 고친다) |
| `OpenMascotAI_Server/tests/manager/test_web_ui_static.py` | 창 계약·다시 보기 꼴·브라우저 기본 창 0건·창 수 고정 + 바뀐 부르는 곳에 맞춘 기존 테스트 |
| `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` | 창 글 문구 게이트(…Dialog 함수 자동 찾기)·다른 패널 안 창 게이트 |
| `OpenMascotAI_Server/tests/runtime/test_openmascotai.py` | 네이티브 창 X 확인 문장 |

**바꾸는 창(브라우저 기본 창 34곳 + 새 확인 1곳)** — 하는 일 버튼 뒤에 일어나는 일은 예전 그대로다. "다시 보기"는 답을 받은 뒤 다시 보는 것(그사이 바뀌면 그 자리 결과 줄에 한 줄 알리고 그만둔다), "—"는 창이 열린 동안 바뀔 것이 없는 곳(까닭은 그 자리 주석).

| 곳(파일 · 예전 줄) | 묻는 일 | 새 제목 / 하는 일 버튼 | 빨강 | 다시 보기 |
|---|---|---|---|---|
| main.js:266 | 처리 방식 전환(대화 모델 탭 맨 위 카드) | "대화를 외부 서비스에서 처리할까요?"·"대화를 이 컴퓨터에서 처리할까요?" / [외부 서비스로 바꾸기]·[이 컴퓨터로 바꾸기] | | 저장 중·다시 시작 중·창이 말한 서버 상태(켜짐/꺼짐)가 바뀌었는지 |
| main.js:410 | 저장 뒤 다시 시작(서버가 다시 시작을 요구) | "서버를 지금 다시 시작할까요?" / [지금 다시 시작]·[나중에 하기] | | 이미 다시 시작 중·서버가 꺼졌는지 |
| main.js:467 | [설정 적용]이 서버를 다시 시작 | "설정을 저장하고 서버를 다시 시작할까요?" / [저장하고 다시 시작] | | 저장 중·다시 시작 중 |
| main.js:481 | [변경 취소] | "적용하지 않은 변경을 버릴까요?" / [변경 버리기] | 예 | — |
| main.js:498 | 언어 전환(적용하지 않은 변경이 있을 때) | "언어를 바꿀까요?" / [언어 바꾸기] | 예 | — |
| main.js:508 | 언어 저장 실패(`alert`) | 창 없음 — 사이드바 알림 "언어를 저장하지 못했습니다: …" | | |
| main.js:545 | [프로그램 종료] | "프로그램을 종료할까요?" / [종료] | 예 | — |
| monitoring.js:255 | 홈 [시작] — 준비 안 됨 | "준비되지 않은 채로 서버를 시작할까요?" / [그래도 시작] | | 그사이 서버가 켜졌는지 |
| provider_mode.js:124 | [저사양] | "저사양 설정으로 바꿀까요?" / [저사양으로 바꾸기] | | — |
| provider_mode.js:142 | [원래대로] | "저사양 전 설정으로 되돌릴까요?" / [원래대로 되돌리기] | | — |
| api_view.js:407 | API 키 [삭제] | "{서비스} API 키를 지울까요?" / [삭제] | 예 | — |
| model_select.js(새) | [합친 모델 삭제] | "합친 모델을 지울까요?" / [삭제] | 예 | 그사이 합치기가 시작됐거나 고른 모델·말투가 바뀌었는지 |
| character.js:254 | [컨셉 만들기] — 컨셉 글을 덮기 | "캐릭터 컨셉 글을 새로 만들까요?" / [새로 만들기] | | 그사이 서버가 켜져 [컨셉 만들기]가 꺼졌는지 |
| profiles.js:247 | [프로필로 저장] — 적용하지 않은 변경 | "지금 적용된 설정으로 저장할까요?" / [적용된 설정으로 저장] | | — |
| profiles.js:256 | 같은 이름 덮어쓰기(409 exists) | "'{이름}' 프로필을 덮어쓸까요?" / [덮어쓰기] | 예 | — |
| profiles.js:290 | [불러오기] | "'{이름}' 프로필을 불러올까요?" / [불러오기] | 예 | — |
| profiles.js:302 | 불러온 뒤 다시 시작 | "서버를 지금 다시 시작할까요?" / [지금 다시 시작]·[나중에 하기] | | 이미 다시 시작 중·서버가 꺼졌는지(main.js:410과 같다) |
| profiles.js:322 | 프로필 [삭제] | "'{이름}' 프로필을 지울까요?" / [삭제] | 예 | — |
| memory.js:567 | 대화 [이름 바꾸기](`prompt`) | 입력 창 "대화 이름 바꾸기"(이름표 "새 이름(1~40자)", 칸 maxlength 40) / [이름 바꾸기] | | 그 대화가 아직 목록에 있는지 |
| memory.js:595 | 대화 [삭제] | "'{제목}' 대화를 지울까요?"(제목 없으면 "이 대화를 지울까요?") / [삭제] | 예 | 그 대화가 아직 목록에 있는지 |
| memory.js:750 | 기억 [삭제] | "이 기억을 지울까요?"(내용은 사용자 데이터 줄) / [삭제] | 예 | 그 기억이 아직 목록에 있는지 |
| memory.js:787 | [뽑아낸 기억 모두 지우기] | "대화에서 뽑아낸 기억을 모두 지울까요?" / [모두 지우기] | 예 | — |
| memory.js:803·804 | [직접 적은 기억 모두 지우기](두 번) | "직접 적거나 고친 기억 {n}개를 지울까요?" / [계속하기] → "정말 지울까요?" / [모두 지우기] | 예 | 직접 적은 기억이 아직 있는지 |
| library.js:373 | 받은 만큼 있는 받기 [취소] | "{줄 이름} 받기를 취소할까요?" / [받기 취소]·[계속 받기] | 예 | 그사이 받기가 끝났는지 |
| remote.js:509 | 접속 코드 [새로 만들기] | "접속 코드를 새로 만들까요?" / [새로 만들기] | 예 | — |
| remote.js:574 | 접속 코드 [끄기] | "접속 코드를 끌까요?" / [끄기] | 예 | — |
| sql.js:335 | [백업에서 되돌리기] | "백업에서 되돌릴까요?"(고른 파일은 사용자 데이터 줄) / [되돌리기] | 예 | 그사이 서버가 켜졌거나(게이트) 다른 데이터 작업이 시작됐는지 |
| sql.js:396·398 | [대화 기록 모두 지우기](두 번) | "대화 기록을 모두 지울까요?" / [계속하기] → "정말 지울까요?" / [모두 지우기] | 예 | 다른 데이터 작업이 시작됐는지 |
| sql.js:426·428 | [서버 설정 처음으로](두 번) | "서버 설정을 처음으로 되돌릴까요?" / [계속하기] → "정말 처음으로 되돌릴까요?" / [처음으로 되돌리기] | 예 | 다른 데이터 작업이 시작됐는지 |
| browser.js:321 | serverSettings 칸 저장(적용하지 않은 변경) | "이 칸을 저장할까요?" / [저장] | 예 | 그 칸이 아직 있는지(표를 다시 읽었는지)·되돌리는 중인지 |
| browser.js:379 | [선택 행 삭제] | "고른 행을 지울까요?" / [삭제] | 예 | 고른 행이 그대로인지·되돌리는 중인지 |
| update.js:369 | [지금 업데이트] | "지금 업데이트할까요?" / [지금 업데이트] | | 그사이 업데이트 상태가 바뀌어 버튼이 꺼졌는지 |

---
### Task 1: 패널 안 창 하나 — `js/dialog.js`(확인·입력, 접근성), 창 틀 `#dialog-root`, 스타일, 계약·문구 게이트

브라우저 기본 창(`confirm`·`prompt`)은 제목에 페이지 주소가 찍히고 버튼이 '확인/취소'로 고정되며, 화면 낭독기·키보드 흐름이 패널과 따로 논다(스펙 §1·§5-1). 이 Task는 그것을 대신할 창 하나를 만든다 — 아직 부르는 곳은 바꾸지 않는다(Task 2~6).

- `confirmDialog(spec)` → `Promise<boolean>`, `promptDialog(spec)` → `Promise<string|null>`. spec = `{title, items?, confirm, cancel?, danger?, fallback?}`(+ 입력 창은 `{label, value?, maxLength?}`). 본문 목록 한 줄은 글 하나 또는 `{text, label?, user?, warn?}`(user = 사용자 데이터 `data-user-text`, warn = 노란 줄), 빈 값(조건에 따라 빠진 줄 — `cond && t("…")`)은 건너뛴다. 기본 [취소] 이름 하나만 여기서 번역한다(`t("취소")`).
- 접근성: 확인은 `role="alertdialog"`, 입력은 `"dialog"`, 둘 다 `aria-modal="true"`·`aria-labelledby="dialog-title"`·(목록이 있을 때만) `aria-describedby="dialog-body"`. 첫 포커스 — 위험한 일([취소])·입력 창(입력 칸, 글을 골라 둔다)·그 밖(하는 일 버튼). Tab·Shift+Tab은 창 안에서 돈다(끝 → 처음, 처음 → 끝), 포커스가 창 밖으로 나가면 되돌린다. Esc·바깥(어두운 바탕을 눌렀다 뗀 것만 — 입력 칸에서 시작한 끌기는 아니다)은 취소, 입력 칸의 Enter는 하는 일 버튼, 한글 조합 중의 Enter·Esc는 조합 몫(`isComposing`), 누르고 있던 Enter·Space의 반복(`repeat`)은 창 버튼을 누르지 않는다(창을 연 Enter를 떼지 않아도 창이 저절로 닫히지 않게). 창이 떠 있는 동안 body의 다른 자식(앱·연결 끊김 배너·`#modal-root`)은 `inert`.
- 닫을 때 순서: 키·포커스 처리기 떼기 → 바탕 inert 풀기 → 창 비우기 → 포커스 돌려주기 → 답(resolve). 돌려줄 곳은 연 요소 → (창이 열린 동안 표를 다시 그렸으면) 같은 표의 같은 행·같은 동작(`row_focus.js`) → `spec.fallback` → 연 요소가 있던 카드 제목 → 그 탭의 첫 제목 → 지금 탭의 사이드바 버튼(body로 떨어지지 않는다). 답을 넘기기 전에 돌려주므로 그 뒤 부르는 쪽이 옮기는 포커스가 이긴다.
- 한 번에 하나 — 창이 떠 있는 동안 온 요청은 줄을 서서 앞 창이 닫힌 뒤 열린다(브라우저 기본 창처럼 차례로 묻는다 — 프로필 불러오기 뒤 "지금 다시 시작할까요?"처럼 앞 요청이 끝난 뒤 묻는 곳이 있다).
- 글은 textContent로만 — 틀(innerHTML)에는 바깥 글이 섞이지 않는다. 창 틀 `#dialog-root`는 `index.html`의 `#modal-root` 다음(z-index 110 > 100 — 파일 선택기·진단 묶음 미리보기 위), 비면 숨는다. 화면 위에 떠서 뒤 배치를 밀지 않는다(position: fixed). 나타나는 효과(120ms 밝아짐)는 움직임 줄이기를 켜지 않은 화면에서만.
- 계약 테스트 넷 — 창(역할·aria·키·inert·textContent), 닫는 순서와 돌려줄 곳, 창 틀·스타일·움직임 줄이기, 그리고 **부르는 곳의 꼴**: `await confirmDialog(`·`await promptDialog(` 바로 아래(7줄 안)에 "창이 열린 동안" 주석과 함께 다시 보는 것 또는 다시 볼 것이 없는 까닭을 적고, 창 글은 이름이 …Dialog인 함수를 넘긴다(아직 부르는 곳이 없어 이 검사는 지금은 그냥 통과한다 — Task 2부터 부르는 곳마다 잡는다). 문구 게이트(`test_basic_view_copy.py`)는 `Ui/web/js` 전부에서 …Dialog 함수를 찾아 그 t() 원문·loc-key 상수와, 그 함수가 부르는 같은 파일 함수의 글까지 한국어·영어로 본다 — '관리 서버'(금지어 규칙에 없어 따로)와 동사가 아닌 버튼('확인'·'예'·'아니오')도 잡는다.

**Files:**
- Create: `OpenMascotAI_Server/Ui/web/js/dialog.js`
- Modify: `OpenMascotAI_Server/Ui/web/index.html` (머리 주석, `#dialog-root`)
- Modify: `OpenMascotAI_Server/Ui/web/css/style.css` (머리 주석, 끝에 창 규칙)
- Modify: `OpenMascotAI_Server/Ui/web/js/row_focus.js` (머리 주석 — 부르는 곳)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`, `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` (끝에 덧붙이기)

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 이 계획의 구역 머리와 새 계약 넷을 덧붙인다(Edit 도구 — `_read`·`_read_css`·`_fn_body`·`_index_html`·`WEB`은 이 파일의 도우미다):

test_web_ui_static.py 끝에 덧붙인다:

```python


# ── 패널 안 확인·입력 창(스펙 2026-10-13 control-panel-ui §5-1·§5-3 — 계획 6) ─────────────────────────────────────────────
def test_dialog_component_is_accessible_and_promise_based():
    """패널 안 창 하나(js/dialog.js — 브라우저 기본 창 confirm·prompt·alert 대신): confirmDialog → true/false, promptDialog → 글/null이라
    부르는 쪽은 예전 한 줄을 await 한 줄로 바꾼다. role="alertdialog"(확인)·"dialog"(입력) + aria-modal, 제목 aria-labelledby, 본문 목록
    aria-describedby(목록이 있을 때만). 포커스는 창 안으로(위험한 일이면 [취소], 입력 창은 입력 칸), Tab은 창 안에서 돌고, Esc·바깥 누르기는
    취소(한글 조합 중의 키는 조합 몫), 누르고 있던 키의 반복은 무시, 바탕은 inert. 글은 textContent로만 — 틀(innerHTML)에는 바깥 글이 없다."""
    src = _read("dialog.js")
    for needle in ("export function confirmDialog(spec)", "export function promptDialog(spec)", 'aria-modal="true"',
                   'aria-labelledby="dialog-title"', 'box.setAttribute("role", prompt ? "dialog" : "alertdialog");',
                   'if (list.children.length) box.setAttribute("aria-describedby", "dialog-body");',
                   "for (const el of quiet) el.inert = true;", "for (const el of quiet) el.inert = false;",
                   'ok.classList.add(spec.danger ? "danger" : "accent");', 'cancel.textContent = spec.cancel || t("취소");',
                   "if (item.user) span.dataset.userText = \"\";", 'if (item.warn) li.className = "dialog-warn";',
                   "if (spec.maxLength) input.maxLength = spec.maxLength;", "(spec.danger ? cancel : ok).focus();",
                   'import { rememberFocus, restoreFocus } from "./row_focus.js";'):
        assert needle in src, f"dialog.js: {needle} 누락"
    show = _fn_body(src, "function show(")
    frame = show[show.index("root.innerHTML = `"):show.index("`;", show.index("root.innerHTML = `"))]
    assert "${" not in frame, "창 틀에는 바깥 글을 섞지 않는다(제목·본문·버튼은 textContent)"
    assert "innerHTML" not in _fn_body(src, "function itemEl("), "본문 줄은 textContent로만"
    key = show[show.index("const onKey = (e) => {"):show.index("const onFocusIn")]
    assert key.index("e.isComposing") < key.index('"Escape"') < key.index("e.repeat") < key.index('e.target === input') < key.index('"Tab"')
    assert "trap(e);" in key and "finish(false);" in key and "finish(true);" in key
    trap = show[show.index("const trap = (e) => {"):show.index("const onKey")]
    assert "last.focus();" in trap and "first.focus();" in trap and "e.shiftKey" in trap
    assert "e.target === backdrop && downOnBackdrop" in show, "바깥을 눌렀다 뗀 것만 취소 — 창 안에서 시작한 끌기는 아니다"
    assert "input.focus();" in show and "input.select();" in show


def test_dialog_gives_focus_back_before_it_answers():
    """닫을 때 순서(계획 6): 키 처리기 떼기 → 바탕 inert 풀기 → 창 비우기 → 포커스 돌려주기 → 답(resolve) — 답을 받은 쪽이 옮기는 포커스가
    이기고, inert인 바탕에는 포커스를 줄 수 없어서다. 돌려줄 곳은 연 요소 → (표를 다시 그렸으면) 같은 표의 같은 행·같은 동작(row_focus.js)
    → spec.fallback → 연 요소가 있던 카드 제목 → 그 탭의 첫 제목 → 지금 탭의 사이드바 버튼 — body로 떨어지지 않는다. 창은 한 번에 하나
    (앞 창이 닫힌 뒤 다음 창 — 줄 서기)."""
    src = _read("dialog.js")
    show = _fn_body(src, "function show(")
    finish = show[show.index("const finish = (yes) => {"):show.index("const trap")]
    order = ['document.removeEventListener("keydown", onKey, true);', "el.inert = false;", "root.replaceChildren();", "focusBack(at);",
             "resolve(value);"]
    assert [finish.index(x) for x in order] == sorted(finish.index(x) for x in order), "닫는 순서"
    back = _fn_body(src, "function focusBack(")
    chain = ["focusOn(at.opener)", "restoreFocus(at.grid, at.mark, null);", "at.fallback", "headingOf(at.card)", "headingOf(at.section)",
             '".nav-btn.active"']
    assert [back.index(x) for x in chain] == sorted(back.index(x) for x in chain), "돌려줄 곳의 순서"
    usable = _fn_body(src, "function usable(")
    for needle in ("el.isConnected", "!el.disabled", '!el.closest("[inert]")', "el.checkVisibility()"):
        assert needle in usable, f"usable: {needle} 누락"
    assert "const opener = focusedElement();" in show and "rememberFocus(grid)" in show
    assert "el !== document.body" in _fn_body(src, "function focusedElement(")
    queue = _fn_body(src, "function enqueue(")
    assert "const next = queue.then(run);" in queue and "queue = next.catch(() => {});" in queue


def test_dialog_root_style_and_reduced_motion():
    """창 틀(#dialog-root)은 index.html에 #modal-root 다음 — 파일 선택기·진단 묶음 미리보기 창 위에 뜬다(z-index 110 > 100). 비어 있으면 숨고,
    화면 위에 떠서 뒤 배치를 밀지 않는다(position: fixed). 나타나는 효과는 움직임 줄이기를 켜지 않은 화면에서만."""
    html = _index_html()
    assert html.index('<div id="modal-root"></div>') < html.index('<div id="dialog-root"></div>') < html.index('<script type="module"')
    css = _read_css("style.css")
    assert "#dialog-root:empty { display: none; }" in css
    backdrop = css[css.index("#dialog-root .dialog-backdrop {"):css.index("}", css.index("#dialog-root .dialog-backdrop {"))]
    assert "position: fixed;" in backdrop and "z-index: 110;" in backdrop and "animation" not in backdrop
    motion = css.index("@media (prefers-reduced-motion: no-preference) {\n  #dialog-root .dialog-backdrop { animation: dialog-in")
    assert css.count("animation: dialog-in") == 1 and motion > 0, "효과는 no-preference 안에서만"
    assert "#dialog-root .dialog-list > li:only-child { list-style: none;" in css and "overflow-wrap: anywhere" in css


def test_every_dialog_rechecks_what_could_change_while_it_was_open():
    """브라우저 기본 창(confirm)은 페이지를 멈췄지만 패널 안 창은 멈추지 않는다 — 그사이 상태 프레임·진행 메시지·늦게 온 응답이 화면과 상태를
    바꾼다(5d 최종 검토). 그래서 창의 답을 받는 곳마다 바로 아래(7줄 안)에 "창이 열린 동안" 주석과 함께 자기 전제(바쁨·서버 상태·고른 행·
    받는 중인지)를 다시 보고 — 이제 맞지 않으면 그 자리 결과 줄에 한 줄 알리고 그만둔다 — 다시 볼 것이 없으면 그 까닭을 적는다(계획 6).
    부르는 곳은 dialog.js 머리 규칙대로 창 글 만들기 함수(이름 …Dialog)를 넘긴다."""
    for root, _dirs, names in os.walk(WEB):
        for n in names:
            if not n.endswith(".js") or n == "dialog.js":
                continue
            rel = os.path.relpath(os.path.join(root, n), WEB).replace(os.sep, "/")
            src = _read(rel)
            lines = src.split("\n")
            for i, line in enumerate(lines):
                if re.search(r"\bawait (?:confirmDialog|promptDialog)\(", line):
                    assert "창이 열린 동안" in "\n".join(lines[i:i + 8]), f"{rel}:{i + 1}: 창 뒤에 다시 보는 것(또는 까닭)이 없다"
            for call in re.findall(r"\b(?:confirmDialog|promptDialog)\(([^)]*)", src):
                assert re.match(r"\w+Dialog\(", call), f"{rel}: 창 글은 …Dialog 함수가 만든다(문구 게이트가 본다) — {call[:60]!r}"
```


`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` 끝에 창 글 문구 게이트를 덧붙인다(Edit 도구 — `WEB_JS`·`SCAN`·`EN`·`_check`·`_T_CALL`은 이 파일에 이미 있다):

test_basic_view_copy.py 끝에 덧붙인다:

```python


# ── 패널 안 확인·입력 창(스펙 2026-10-13 control-panel-ui §5-1·§5-3·§9-1 — 계획 6) — 창 글 ───────────────────────────────────────────
# 창 글(제목·본문 목록·버튼 이름·입력 칸 이름표)은 이름이 …Dialog인 함수가 만든다(js/dialog.js 머리 — 부르는 곳은 그 함수만 넘긴다, 웹 계약
# 테스트가 본다). Ui/web/js 전부에서 그 함수를 찾아 t() 원문·loc-key 상수와, 그 함수가 부르는 같은 파일의 함수(글 도우미 — 지우기 전 백업 줄·
# 다시 시작 비용 줄·줄 이름 등)의 t() 원문까지 한국어·en.json 영어로 본다. 창이 늘 쓰는 기본 버튼 이름(dialog.js)도 본다. 고급 화면에서만 뜨는
# 창(개발자 도구·합친 모델)도 같은 규칙이다 — 창은 기본 화면 글처럼 읽힌다. 이름은 용어 사전의 '관리 패널'·'서버'만 — '관리 서버'는 금지어
# 규칙에 없어 따로 본다(영어 'management server'도). 버튼은 동사 — '확인'·'예'·'아니오'만으로 된 버튼은 쓰지 않는다(공통 설계 §5-4).
_DIALOG_BUILDER = re.compile(r"^(?:export )?function (\w+Dialog)\(", re.M)
_CALLED = re.compile(r"\b([A-Za-z_]\w*)\(")
_LOC_CONST = re.compile(r"\bt\(([A-Z][A-Z0-9_]*)\b")
_NOT_VERBS = {"확인", "예", "네", "아니오", "아니요", "OK"}


def _js_fn(src: str, name: str) -> str:
    """src의 최상위 함수 name 몸통(다음 최상위 선언 직전까지) — 없으면 ""."""
    m = re.search(r"^(?:export )?(?:async )?function %s\(" % re.escape(name), src, re.M)
    if not m:
        return ""
    ends = [i for i in (src.find(mark, m.end()) for mark in ("\nfunction ", "\nasync function ", "\nexport ", "\ndocument.",
                                                              "\nwindow.", "\non(")) if i > 0]
    return src[m.start():min(ends) if ends else len(src)]


def _dialog_texts() -> list:
    """(어디, 한국어 원문) — 창 글 만들기 함수와 그 함수가 부르는 같은 파일 함수의 t() 원문·loc-key 상수. dialog.js 자체는 뺀다."""
    out = []
    for path in sorted(WEB_JS.rglob("*.js")):
        rel = path.relative_to(WEB_JS).as_posix()
        if rel == "dialog.js":
            continue
        src = path.read_text(encoding="utf-8")
        for name in _DIALOG_BUILDER.findall(src):
            body = _js_fn(src, name)
            helpers = sorted({f for f in _CALLED.findall(body) if f != name and _js_fn(src, f)})
            for part in [body] + [_js_fn(src, f) for f in helpers]:
                out += [(f"web/{rel}:{name}", ko) for ko in _T_CALL.findall(part)]
                for const in _LOC_CONST.findall(part):
                    m = re.search(r'^const %s = "((?:[^"\\]|\\.)*)"; // loc-key' % const, src, re.M)
                    if m:
                        out.append((f"web/{rel}:{name}:{const}", m.group(1)))
            for label in re.findall(r'\b(?:confirm|cancel): t\("((?:[^"\\]|\\.)*)"', body):
                if label in _NOT_VERBS:
                    out.append((f"web/{rel}:{name}", f"__not_a_verb__{label}"))
    return out


def test_dialog_texts_have_no_dev_terms():
    """패널 안 창 글(스펙 2026-10-13 control-panel-ui §5-1·§9-1)에 금지어가 없다 — 한국어·영어. 창 글 만들기 함수(…Dialog)를 Ui/web/js 전부에서
    찾아 보므로 새 창도 저절로 검사에 들어온다. '관리 서버'(용어 사전은 '관리 패널'·'서버'만)와 동사가 아닌 버튼('확인'·'예')도 잡는다."""
    problems = []
    scan = SCAN.scan_js("OpenMascotAI_Server/Ui/web/js/dialog.js", (WEB_JS / "dialog.js").read_text(encoding="utf-8"))
    keys = sorted({key.ko for key in scan.keys})
    assert keys == ["취소"], f"dialog.js: 창이 늘 쓰는 글은 기본 [취소]뿐이다 — {keys}"
    problems += [p for k in keys for p in _check("web/dialog.js", k)]
    for where, ko in _dialog_texts():
        if ko.startswith("__not_a_verb__"):
            problems.append(f"{where}: 버튼 '{ko[14:]}' — 하는 일 이름(동사)으로")
            continue
        problems += _check(where, ko)
        if "관리 서버" in ko or "management server" in EN.get(ko, "").lower():
            problems.append(f"{where}: '관리 서버' — 용어 사전은 '관리 패널'·'서버'만: {ko!r}")
    assert not problems, "\n".join(problems)
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: FAIL — `4 failed, 173 passed` — `test_dialog_component_is_accessible_and_promise_based`·`test_dialog_gives_focus_back_before_it_answers`·`test_dialog_root_style_and_reduced_motion`(`js/dialog.js`·`#dialog-root`·창 규칙이 없다)·`test_dialog_texts_have_no_dev_terms`(`dialog.js`가 없어 읽지 못한다). `test_every_dialog_rechecks_what_could_change_while_it_was_open`은 부르는 곳이 아직 없어 통과한다.

- [ ] **Step 3: 새 `js/dialog.js`**

`OpenMascotAI_Server/Ui/web/js/dialog.js`를 Write 도구로 만든다(역슬래시가 없는 파일이다):

```js
// ──────────────────────────────────────────────────────────────────────────────
// Ui/web/js/dialog.js
// 패널 안 확인·입력 창(스펙 2026-10-13 control-panel-ui §5-1·§5-3, 공통 설계 2026-10-13 user-centered-ui §5-4) — 브라우저 기본 창
// (confirm·prompt·alert)을 대신하는 창 하나. 제목은 하려는 일("…할까요?"), 본문 목록은 무엇이 바뀌거나 지워지는지·남는 것·되돌릴 수
// 있는지, 버튼은 [취소]와 하는 일 이름(동사 — "모두 지우기"·"다시 시작" 등, 위험한 일이면 빨강). 입력이 필요한 곳(예전 prompt)은 같은
// 창의 입력 칸이다.
//   · confirmDialog(spec) → Promise<boolean>(하는 일 버튼이면 true), promptDialog(spec) → Promise<string|null>(취소면 null). 부르는 쪽은
//     예전 confirm·prompt 한 줄을 await 한 줄로 바꾼다. spec = {title, items?, confirm, cancel?, danger?, fallback?} + 입력 창은
//     {label, value?, maxLength?}. 글은 모두 부르는 쪽이 t()로 번역해 넘기고 여기서는 textContent로만 넣는다(서버·사용자 글이 HTML로
//     해석되지 않게). items의 한 줄은 글 하나 또는 {text, label?, user?, warn?} — user는 사용자 데이터(data-user-text — 기본 화면 글
//     검사에서 뺀다, 기억 내용·파일 이름 등), warn은 노란 줄. 빈 값(조건에 따라 빠진 줄)은 건너뛴다.
//   · 접근성: role="alertdialog"(확인)·"dialog"(입력) + aria-modal="true", 제목은 aria-labelledby, 본문 목록은 aria-describedby. 열면
//     포커스를 창 안으로 — 위험한 일이면 [취소], 입력 창이면 입력 칸(글을 골라 둔다), 그 밖에는 하는 일 버튼. Tab·Shift+Tab은 창 안에서만
//     돈다. Esc와 바깥(어두운 바탕) 누르기는 취소다(한글 조합 중의 Enter·Esc는 조합 몫). 창이 떠 있는 동안 바탕(body의 다른 자식)은
//     inert — 누를 수도, 화면 낭독기가 읽을 수도 없다. 누르고 있던 키의 반복(Enter·Space)은 창 버튼을 누르지 않는다 — 창을 연 Enter를
//     떼지 않고 있어도 창의 버튼까지 눌리지 않게.
//   · 닫으면 포커스를 연 요소로 돌려준다. 그 요소가 사라졌거나(표를 다시 그림) 꺼졌거나 숨었으면 같은 표의 같은 행·같은 동작
//     (row_focus.js) → spec.fallback → 연 요소가 있던 카드의 제목 → 그 탭의 첫 제목 → 지금 탭의 사이드바 버튼 순 — body로 떨어지지
//     않는다. 포커스를 돌려준 다음에 답을 넘긴다(그 뒤 부르는 쪽이 옮기는 포커스가 이긴다).
//   · 한 번에 하나 — 창이 떠 있는 동안 온 요청은 줄을 서서 앞 창이 닫힌 뒤 열린다(브라우저 기본 창처럼 차례로 묻는다).
//   · 브라우저 기본 창과 달리 창이 떠 있는 동안에도 페이지는 돈다(상태 프레임·진행 메시지·늦게 온 응답). 부르는 쪽은 답을 받은 뒤
//     자기 전제(바쁨·서버 상태·고른 행·받는 중인지)를 다시 보고, 이제 맞지 않으면 그 자리 결과 줄에 한 줄로 알리고 그만둔다 — 부르는
//     곳마다 "창이 열린 동안" 주석으로 다시 보는 것(또는 다시 볼 것이 없는 까닭)을 적는다(웹 계약 테스트가 확인한다).
//   · 움직임 줄이기를 켠 화면은 나타나는 효과 없이 바로 보인다(style.css). 창은 화면 위에 떠서 뒤 화면의 배치를 밀지 않는다.
// 창 틀은 index.html의 #dialog-root(파일 선택기·진단 묶음 미리보기의 #modal-root와 따로 — 그 위에 뜬다). 부르는 곳: main.js와 탭 모듈의
// 확인·입력(이름이 …Dialog인 함수가 창 글을 만든다 — 기본 화면 문구 게이트가 그 함수들을 본다).
// EN: In-panel confirm/input dialog replacing the browser's confirm()/prompt()/alert() — a title, a body list, verb buttons
//     (red primary for dangerous actions) and an optional text field. Promise API: confirmDialog → boolean, promptDialog →
//     string|null. alertdialog/dialog role with aria-modal, labelled and described; focus moves in (cancel for dangerous
//     actions, the field for prompts), Tab is trapped, Esc and a backdrop click cancel, the rest of the page is inert, held-key
//     repeats are ignored. Focus goes back to the opener or a sensible fallback (never the body) before the answer resolves.
//     One dialog at a time (queued). Text is inserted with textContent only.
// ──────────────────────────────────────────────────────────────────────────────
import { rememberFocus, restoreFocus } from "./row_focus.js";
import { t } from "./i18n.js";

let queue = Promise.resolve();   // 앞 창이 닫혀야 다음 창이 열린다(한 번에 하나)

/** 확인 창을 열고 답을 기다린다 — 하는 일 버튼이면 true, [취소]·Esc·바깥 누르기면 false. 창 틀이 없으면(부팅 실패) 묻지 못해 false. */
export function confirmDialog(spec) {
  return enqueue(() => show(spec, false));
}

/** 입력 창을 열고 답을 기다린다 — 하는 일 버튼·Enter면 입력 칸의 글(다듬지 않은 그대로), [취소]·Esc·바깥 누르기면 null. */
export function promptDialog(spec) {
  return enqueue(() => show(spec, true));
}

/** 창 요청을 줄에 세운다 — 앞 창이 닫힌 뒤 run이 창을 연다. 앞 창이 오류로 끝나도 줄은 이어진다. */
function enqueue(run) {
  const next = queue.then(run);
  queue = next.catch(() => {});
  return next;
}

/** 지금 포커스를 든 요소 — body·문서 밖이면 null(돌려줄 곳이 없다). */
function focusedElement() {
  const el = document.activeElement;
  return el && el !== document.body && document.contains(el) ? el : null;
}

/** 포커스를 받을 수 있는가 — 문서 안에 있고, 꺼지지 않았고, inert 안이 아니고, 화면에 보인다. */
function usable(el) {
  return Boolean(el) && el.isConnected && !el.disabled && !el.closest("[inert]") && el.checkVisibility();
}

/** el에 포커스 — 원래 포커스를 받지 못하는 요소(제목)면 tabindex="-1"을 단다. 실제로 갔으면 true. */
function focusOn(el) {
  if (!usable(el)) return false;
  if (!el.matches("button, input, select, textarea, a[href]") && !el.hasAttribute("tabindex")) el.setAttribute("tabindex", "-1");
  el.focus();
  return document.activeElement === el;
}

/** 상자(카드·탭 구역) 안의 보이는 첫 제목 — 상자가 사라졌으면 null. */
function headingOf(box) {
  if (!box || !box.isConnected) return null;
  return Array.from(box.querySelectorAll("h2, h3")).find((h) => h.checkVisibility()) || null;
}

/** 창을 닫은 뒤의 포커스 — 연 요소 → 같은 표의 같은 행·같은 동작 → fallback → 카드 제목 → 탭 첫 제목 → 지금 탭의 사이드바 버튼. */
function focusBack(at) {
  if (focusOn(at.opener)) return;
  if (at.mark && at.grid && at.grid.isConnected) {
    restoreFocus(at.grid, at.mark, null);
    if (at.grid.contains(document.activeElement)) return;
  }
  for (const el of [at.fallback, headingOf(at.card), headingOf(at.section), document.querySelector(".nav-btn.active")]) {
    if (focusOn(el)) return;
  }
}

/** 본문 목록 한 줄 — 글 하나 또는 {text, label?, user?, warn?}(textContent로만). */
function itemEl(item) {
  const li = document.createElement("li");
  if (typeof item === "string") {
    li.textContent = item;
    return li;
  }
  if (item.label) li.append(item.label, " ");
  const span = document.createElement("span");
  span.textContent = String(item.text ?? "");
  if (item.user) span.dataset.userText = "";
  li.append(span);
  if (item.warn) li.className = "dialog-warn";
  return li;
}

/** 창 하나를 그리고 답이 나면 닫는다 — 닫을 때 바탕의 inert를 거두고 포커스를 돌려준 뒤 resolve. prompt면 입력 창. */
function show(spec, prompt) {
  return new Promise((resolve) => {
    const root = document.getElementById("dialog-root");
    if (!root) {
      resolve(prompt ? null : false);
      return;
    }
    const opener = focusedElement();
    const table = opener ? opener.closest("table") : null;
    const grid = table ? table.parentElement : null;       // 표째 다시 그려도 남는 자리(표를 감싼 칸)
    const at = { opener, grid, mark: grid ? rememberFocus(grid) : null, card: opener ? opener.closest(".card") : null,
                 section: opener ? opener.closest(".tab") : null, fallback: spec.fallback || null };
    // 고정 틀 — 바깥 글은 섞지 않는다(제목·본문·버튼·이름표는 아래에서 textContent로)
    root.innerHTML = `
      <div class="dialog-backdrop"><div class="dialog" aria-modal="true" aria-labelledby="dialog-title">
        <h3 id="dialog-title"></h3>
        <ul id="dialog-body" class="dialog-list"></ul>
        <div class="dialog-field"><label for="dialog-input"></label><input type="text" id="dialog-input" autocomplete="off"></div>
        <div class="row dialog-actions"><span class="spacer"></span>
          <button type="button" class="dialog-cancel"></button><button type="button" class="dialog-confirm"></button></div>
      </div></div>`;
    const backdrop = root.querySelector(".dialog-backdrop");
    const box = root.querySelector(".dialog");
    const list = root.querySelector("#dialog-body");
    const input = root.querySelector("#dialog-input");
    const cancel = root.querySelector(".dialog-cancel");
    const ok = root.querySelector(".dialog-confirm");
    box.setAttribute("role", prompt ? "dialog" : "alertdialog");
    root.querySelector("#dialog-title").textContent = spec.title;
    for (const item of spec.items || []) {
      if (item) list.append(itemEl(item));
    }
    if (list.children.length) box.setAttribute("aria-describedby", "dialog-body");
    else list.remove();
    if (prompt) {
      root.querySelector(".dialog-field label").textContent = spec.label || "";
      input.value = spec.value || "";
      if (spec.maxLength) input.maxLength = spec.maxLength;
    } else {
      root.querySelector(".dialog-field").remove();
    }
    cancel.textContent = spec.cancel || t("취소");
    ok.textContent = spec.confirm;
    ok.classList.add(spec.danger ? "danger" : "accent");

    // 바탕을 잠근다 — body의 다른 자식(앱·연결 끊김 배너·#modal-root)을 inert로. 원래 inert였던 것은 건드리지 않는다
    const quiet = Array.from(document.body.children).filter((el) => el !== root && !el.inert && el.tagName !== "SCRIPT");
    for (const el of quiet) el.inert = true;

    let done = false;
    let downOnBackdrop = false;
    /** 답을 낸다 — 한 번만. 키·포커스 처리기를 떼고, 바탕을 풀고, 창을 비우고, 포커스를 돌려준 뒤 resolve. */
    const finish = (yes) => {
      if (done) return;
      done = true;
      document.removeEventListener("keydown", onKey, true);
      document.removeEventListener("focusin", onFocusIn);
      const value = prompt ? (yes ? input.value : null) : yes;
      for (const el of quiet) el.inert = false;
      root.replaceChildren();
      focusBack(at);
      resolve(value);
    };
    /** Tab·Shift+Tab을 창 안에서 돌린다(끝에서 처음으로, 처음에서 끝으로). */
    const trap = (e) => {
      const stops = Array.from(box.querySelectorAll("button, input")).filter((el) => !el.disabled && el.checkVisibility());
      if (!stops.length) return;
      const first = stops[0];
      const last = stops[stops.length - 1];
      const inside = box.contains(document.activeElement);
      if (e.shiftKey && (!inside || document.activeElement === first)) {
        e.preventDefault();
        last.focus();
      } else if (!e.shiftKey && (!inside || document.activeElement === last)) {
        e.preventDefault();
        first.focus();
      }
    };
    /** 창이 떠 있는 동안의 키 — Esc 취소, 입력 칸의 Enter는 하는 일 버튼, 누르고 있던 Enter·Space의 반복은 무시, Tab은 창 안에서. */
    const onKey = (e) => {
      if (e.isComposing) return;
      if (e.key === "Escape") {
        e.preventDefault();
        finish(false);
      } else if (e.repeat && (e.key === "Enter" || e.key === " ")) {
        e.preventDefault();
      } else if (e.key === "Enter" && e.target === input) {
        e.preventDefault();
        finish(true);
      } else if (e.key === "Tab") {
        trap(e);
      }
    };
    /** 포커스가 창 밖으로 나가면(바탕은 inert라 보통은 없다) 창의 첫 자리로 되돌린다. */
    const onFocusIn = (e) => {
      if (!box.contains(e.target)) (prompt ? input : cancel).focus();
    };
    document.addEventListener("keydown", onKey, true);
    document.addEventListener("focusin", onFocusIn);
    cancel.addEventListener("click", () => finish(false));
    ok.addEventListener("click", () => finish(true));
    // 바깥(어두운 바탕)을 눌렀다 뗀 것만 취소 — 창 안에서 시작한 끌기(입력 칸 글 고르기)가 바탕에서 끝나도 닫지 않는다
    backdrop.addEventListener("pointerdown", (e) => { downOnBackdrop = e.target === backdrop; });
    backdrop.addEventListener("click", (e) => {
      if (e.target === backdrop && downOnBackdrop) finish(false);
      downOnBackdrop = false;
    });

    if (prompt) {
      input.focus();
      input.select();
    } else {
      (spec.danger ? cancel : ok).focus();
    }
  });
}
```


- [ ] **Step 4: `index.html` — 창 틀과 머리 주석**

Edit 도구, 위에서 아래 순서:

index.html — 머리 주석:

바꾸기 전:
```html
     + #modal-root(filepicker.js 모달). 진입 스크립트는 js/main.js.
     텍스트 노드·title/alt 등 속성은 i18n 추출기(scripts/i18n)가 키로 모으고 i18n.js localizeDom이 번역한다.
     EN: The single admin-panel page served to the pywebview window — sidebar, one empty <section>
         per tab that js/tabs/*.js fills at boot, the static About tab (정보), and the modal root.
```
바꾼 뒤:
```html
     + #modal-root(filepicker.js 모달) + #dialog-root(dialog.js 패널 안 확인·입력 창). 진입 스크립트는 js/main.js.
     텍스트 노드·title/alt 등 속성은 i18n 추출기(scripts/i18n)가 키로 모으고 i18n.js localizeDom이 번역한다.
     EN: The single admin-panel page served to the pywebview window — sidebar, one empty <section>
         per tab that js/tabs/*.js fills at boot, the static About tab (정보), the modal root and the dialog root.
```

index.html — `#modal-root` 다음에 `#dialog-root`:

바꾸기 전:
```html
<div id="modal-root"></div>
```
바꾼 뒤:
```html
<div id="modal-root"></div>
<!-- ── 확인·입력 창 루트: dialog.js가 창 하나를 그리고 닫으면 비운다(비면 CSS :empty로 숨김). 브라우저 기본 창(confirm·prompt·alert) 대신
     — 스펙 2026-10-13 control-panel-ui §5-1. 창이 떠 있는 동안 body의 다른 자식(앱·배너·#modal-root)은 inert ── -->
<div id="dialog-root"></div>
```


- [ ] **Step 5: `style.css` — 머리 주석과 창 규칙**

머리 주석의 구역 목록 끝에 한 줄을 더하고(Edit 도구), 파일 맨 끝에 창 규칙을 덧붙인다(첫 줄의 빈 줄까지):

style.css — 머리 주석:

바꾸기 전:
```css
   진행 막대(.lib-bar — 크기를 모르면 흐르는 띠), 정보 탭 접기(details.fold); 새 규칙은 공통 컴포넌트의 .is-blocked 하나다.
```
바꾼 뒤:
```css
   진행 막대(.lib-bar — 크기를 모르면 흐르는 띠), 정보 탭 접기(details.fold); 새 규칙은 공통 컴포넌트의 .is-blocked 하나다.
   → 패널 안 확인·입력 창(계획 6 — #dialog-root, js/dialog.js: 바탕·창·본문 목록·입력 칸·버튼 줄, 나타나는 효과는 움직임 줄이기를 켜지 않았을 때만).
```

style.css 끝에 덧붙인다:

```css

/* ── 패널 안 확인·입력 창(js/dialog.js, 스펙 2026-10-13 control-panel-ui §5-1 — 계획 6) ──────────────────────────────────────── */
/* 브라우저 기본 창 대신 화면 위에 뜨는 창 하나 — 제목·본문 목록·입력 칸(입력 창만)·버튼 줄([취소] + 하는 일 — 위험하면 빨간 button.danger).
   #modal-root(파일 선택기·진단 묶음 미리보기)보다 위에 뜬다. 뒤 화면은 inert로 잠기고 배치는 그대로다(덮기만 한다). 비어 있으면 숨는다 */
#dialog-root:empty { display: none; }
#dialog-root .dialog-backdrop {
  position: fixed;
  inset: 0;
  z-index: 110;
  display: flex;
  align-items: center;
  justify-content: center;
  background: rgba(9, 10, 13, .6);
}
#dialog-root .dialog {
  display: flex;
  flex-direction: column;
  gap: 12px;
  width: min(480px, 92vw);
  max-height: 82vh;
  padding: 16px 18px;
  background: var(--panel);
  border: 1px solid var(--border);
  border-radius: var(--radius);
  box-shadow: 0 12px 32px rgba(0, 0, 0, .45);
}
#dialog-root .dialog h3 { font-size: 14px; line-height: 1.4; }
/* 본문 목록 — 길면 목록만 굴린다(버튼 줄은 늘 보인다). 한 줄뿐이면 글머리 없이. 사용자 글(기억 내용·파일 이름)도 칸 안에서 줄을 바꾼다 */
#dialog-root .dialog-list { flex: 0 1 auto; min-height: 0; overflow-y: auto; margin: 0; padding-left: 18px; overflow-wrap: anywhere; }
#dialog-root .dialog-list > li + li { margin-top: 4px; }
#dialog-root .dialog-list > li:only-child { list-style: none; margin-left: -18px; }
#dialog-root .dialog-warn { color: var(--warn); }
#dialog-root .dialog-field { display: flex; flex-direction: column; gap: 4px; }
#dialog-root .dialog-actions { gap: var(--gap); }
/* 나타날 때 바탕과 창이 잠깐 밝아진다 — 움직임 줄이기를 켠 화면은 효과 없이 바로 보인다 */
@media (prefers-reduced-motion: no-preference) {
  #dialog-root .dialog-backdrop { animation: dialog-in 120ms ease-out; }
}
@keyframes dialog-in {
  from { opacity: 0; }
  to   { opacity: 1; }
}
```


- [ ] **Step 6: `row_focus.js` 머리 주석(부르는 곳)**

row_focus.js — 머리 주석:

바꾸기 전:
```js
// 부르는 곳: tabs/character/profiles.js(저장해 둔 캐릭터 표), tabs/memory.js(기억 목록·대화 목록 표). 아무것도 import하지 않는다.
```
바꾼 뒤:
```js
// 부르는 곳: tabs/character/profiles.js(저장해 둔 캐릭터 표), tabs/memory.js(기억 목록·대화 목록 표), dialog.js(패널 안 창을 닫은 뒤 — 창이
// 열린 동안 표를 다시 그렸으면 연 버튼과 같은 행·같은 동작으로). 아무것도 import하지 않는다.
```


- [ ] **Step 7: 번역 표 확인(새 문구 없음)**

창이 늘 쓰는 글은 기존 `t("취소")`뿐이다(index.html에 더한 것은 주석). Run(저장소 루트, `PYTHONIOENCODING=utf-8`): `$PY scripts/i18n/i18n_scan.py sync` → Expected: `web: +0 −0`. 이어서 `$PY scripts/i18n/i18n_scan.py missing web` → Expected: `[]`.

- [ ] **Step 8: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `177 passed`(웹 계약 166·문구 게이트 11)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검: Node 문법 검사 — `dialog.js`·`row_focus.js`.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/dialog.js OpenMascotAI_Server/Ui/web/index.html OpenMascotAI_Server/Ui/web/css/style.css OpenMascotAI_Server/Ui/web/js/row_focus.js OpenMascotAI_Server/tests/manager/test_web_ui_static.py OpenMascotAI_Server/tests/manager/test_basic_view_copy.py
git commit -m "feat(web): 패널 안 확인·입력 창 하나(dialog.js) — confirmDialog·promptDialog(약속으로 답), alertdialog·aria-modal·제목·본문 목록 이름, 첫 포커스(위험하면 [취소]·입력 칸)·Tab 가두기·Esc와 바깥 누르기는 취소·한글 조합과 키 반복은 무시·바탕 inert, 닫으면 연 버튼(사라졌으면 같은 행·카드 제목·탭 버튼)으로 포커스를 돌려준 뒤 답, 한 번에 하나, #dialog-root·창 규칙(움직임 줄이기면 효과 없음), 계약 테스트·부르는 곳의 '창이 열린 동안' 다시 보기 꼴·창 글 문구 게이트

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 2: 사이드바·홈 — main.js의 창 여섯(설정 적용의 다시 시작·저장 뒤 다시 시작·처리 방식 전환·변경 취소·언어·종료)과 홈 [시작] 전 점검, 언어 저장 실패는 알림, 네이티브 창 X 확인 문장

main.js의 브라우저 기본 창 일곱 곳과 홈 [시작] 전 점검 한 곳을 바꾼다.

- 창 글(…Dialog): `restartDialog`("설정을 저장하고 서버를 다시 시작할까요?" — 끊기는 것·걸리는 시간 한 줄 `restartCostText`: "진행 중인 대화·음성이 끊기고, 대화 모델을 다시 불러오는 데 수십 초가 걸립니다", 외부 서비스면 "… 대화 모델을 불러오지 않아 몇 초면 끝납니다" — 예전 "메인 서버를 재시작합니다"·"API 모드는 모델 로딩이 없어"), `offerRestartDialog`("서버를 지금 다시 시작할까요?" — [지금 다시 시작]·[나중에 하기], "나중에 홈에서 [다시 시작]을 눌러도 됩니다" — 예전 "메인 서버를 다시 띄워야"), `modeDialog`(처리 방식 전환 — 어디서 처리하는지, 외부 서비스면 쓸 모델·대화가 그 서비스로 나감·요금·리얼톡 요금, 적용하지 않은 다른 변경도 함께 저장, 서버가 켜져 있으면 다시 시작·아니면 다음에 켤 때, 되돌리는 곳 '어디서 대화를 처리할까요?' 카드 — 서비스 예시 "OpenAI·Anthropic·Google 같은 서비스를 빌려"는 그 카드와 같은 말), `revertDialog`·`languageDialog`(빨강 — 버리는 것: [설정 적용]을 누르지 않은 설정 변경과 저장하지 않은 다른 입력(기억 탭에서 쓰던 글 등), 되돌릴 수 없음), `exitDialog`(빨강 — 종료하면 멈추거나 사라지는 것 `exitReasons`). 홈 `startDialog`("준비되지 않은 채로 서버를 시작할까요?" — [그래도 시작], 빠진 것 줄은 예전 "· " 머리 없이 목록으로).
- 창 뒤 다시 보기(창은 페이지를 멈추지 않는다): 처리 방식 전환은 저장 중·다시 시작 중이거나 **창이 말한 서버 상태(켜짐 → "다시 시작합니다", 꺼짐 → "다음에 켤 때")가 바뀌었으면** 바꾸지 않고 알림 "묻는 사이 서버 상태가 바뀌어 바꾸지 않았습니다 — 한 번 더 눌러 주세요", [설정 적용]의 다시 시작은 그사이 다시 시작이 시작됐으면(다른 창·자동 시작 — 그 틈에 저장하지 않는다) 알림, 저장 뒤 다시 시작은 이미 다시 시작 중이면 "서버가 이미 다시 시작하는 중입니다 — 끝나면 저장한 설정이 반영됩니다", 서버가 꺼졌으면 "묻는 사이 서버가 꺼졌습니다 — 다음에 켤 때 저장한 설정이 반영됩니다"(다시 시작을 보내지 않는다), 홈 [시작]은 그사이 켜졌으면 다시 켜지 않는다(상태 카드가 켜는 중·준비됨을 보인다). [변경 취소]·언어·종료는 다시 볼 것이 없다(그 까닭을 주석으로).
- 언어 저장 실패(예전 `alert`)는 창이 아니라 main.js의 다른 결과와 같은 자리 — `report`(System 로그 + 사이드바 알림), 페이지는 그대로.
- 네이티브 창 X 확인(`openmascotai.py` `CLOSE_TEXTS` — pywebview 창의 닫기 단추, 브라우저 창이 아니라 그대로 둔다)의 서버 줄을 웹 종료 창과 같은 말로: "· 서버가 켜져 있습니다 — 종료하면 서버도 멈추고 진행 중인 대화·음성이 끊깁니다."(영어 "· The server is running - quitting stops it and cuts off conversations and speech in progress."). 웹 창은 본문 목록이라 줄 앞 "· " 없이 같은 문장이다(정적 테스트가 대조한다).

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/main.js` (머리 주석·import, `restartLikely` 주석, `restartCostText`·`restartDialog`·`modeDialog`, 처리 방식 전환 처리, `offerRestart`·`offerRestartDialog`, [설정 적용]·[변경 취소]·언어·종료 처리와 그 창 글)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js` (import, `startServer`·새 `startDialog`)
- Modify: `OpenMascotAI_Server/openmascotai.py` (`CLOSE_TEXTS` 서버 줄·주석)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`, `OpenMascotAI_Server/tests/runtime/test_openmascotai.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` — 예전 `window.confirm`·`restartConfirmText`·`modeConfirmText`·`exitConfirmText`를 보던 기존 테스트를 새 창으로 고치고(Edit 도구, 위에서 아래 순서), 끝에 Task 2 계약 둘을 덧붙인다:

test_web_ui_static.py — `test_main_wires_dirty_indicator_and_restart_confirm`:

바꾸기 전:
```python
                   'on("status"', "window.confirm(restartConfirmText())", "서버를 다시 시작합니다",
```
바꾼 뒤:
```python
                   'on("status"', "await confirmDialog(restartDialog())", "서버를 다시 시작합니다",
```

test_web_ui_static.py — `test_api_mode_final_review_ui_contracts`:

바꾸기 전:
```python
    # 모델 ID가 빈 첫 전환은 확인창 없이 대화 모델 탭 안내로 간다(보고서 U6) — 확인창은 정해 둔 모델을 알려 준다
    assert "LLM 탭에서 모델 ID를 먼저 골라야 합니다" not in main
    assert 't("대화 모델 탭에서 고른 모델 {0}(으)로 바꿉니다.", llm.apiModelId())' in main
```
바꾼 뒤:
```python
    # 모델 ID가 빈 첫 전환은 확인창 없이 대화 모델 탭 안내로 간다(보고서 U6) — 확인 창은 정해 둔 모델을 알려 준다(패널 안 창, 계획 6)
    assert "LLM 탭에서 모델 ID를 먼저 골라야 합니다" not in main
    assert "고른 {0} 모델로 대화합니다" in _fn_body(main, "function modeDialog(") and "llm.apiModelId())" in _fn_body(main, "function modeDialog(")
```

test_web_ui_static.py — `test_exit_button_confirms_what_would_be_lost_before_rebase`:

바꾸기 전:
```python
    assert "exitConfirmText()" in handler and "window.confirm(" in handler
    assert handler.index("window.confirm(") < handler.index("dirty.rebase()"), "확인은 rebase 앞"
    assert handler.index("dirty.rebase()") < handler.index('"/api/shutdown"')
    body = _fn_body(main, "function exitConfirmText()")
    for reason in ("server", "downloads", "dirty"):
        assert openmascotai.CLOSE_TEXTS["ko"][reason] in body, f"{reason}: 네이티브 확인창과 같은 문장이어야 한다"
```
바꾼 뒤:
```python
    assert "if (exitReasons().length) {" in handler and "await confirmDialog(exitDialog())" in handler
    assert handler.index("await confirmDialog(") < handler.index("dirty.rebase()"), "확인은 rebase 앞"
    assert handler.index("dirty.rebase()") < handler.index('"/api/shutdown"')
    body = _fn_body(main, "function exitReasons()")
    for reason in ("server", "downloads", "dirty"):
        # 네이티브 창은 줄 앞에 "· "(글만 있는 창), 패널 안 창은 본문 목록이라 그 표시 없이 같은 문장(계획 6)
        assert openmascotai.CLOSE_TEXTS["ko"][reason].removeprefix("· ") in body, f"{reason}: 네이티브 확인창과 같은 문장이어야 한다"
```

test_web_ui_static.py — `test_failed_tab_is_left_out_of_saving`:

바꾸기 전:
```python
    assert "llm.providerMode()" not in _fn_body(main, "function restartConfirmText()")
```
바꾼 뒤:
```python
    assert "llm.providerMode()" not in _fn_body(main, "function restartDialog()")
    assert "llm.providerMode()" not in _fn_body(main, "function restartCostText()")
```

test_web_ui_static.py — `test_dirty_tabs_dots_and_discard_button`:

바꾸기 전:
```python
    assert "window.confirm(" in handler and "reloadPage(" in handler
    assert handler.index("window.confirm(") < handler.index("reloadPage(")
```
바꾼 뒤:
```python
    assert "await confirmDialog(revertDialog())" in handler and "reloadPage(" in handler
    assert handler.index("await confirmDialog(") < handler.index("reloadPage(")
```

test_web_ui_static.py — `test_number_fields_explain_on_change_and_block_apply`:

바꾸기 전:
```python
    assert click.index("blockedByInvalidFields()") < click.index("window.confirm(restartConfirmText())"), "막힐 저장을 두고 재시작을 묻지 않는다"
```
바꾼 뒤:
```python
    assert click.index("blockedByInvalidFields()") < click.index("await confirmDialog(restartDialog())"), "막힐 저장을 두고 재시작을 묻지 않는다"
```

test_web_ui_static.py — `test_getting_started_card_and_start_check`:

바꾸기 전:
```python
    assert "await refreshSetup()" in start and "window.confirm(" in start
    assert start.index("window.confirm(") < start.index('"/api/server/start"')
    assert "(다운로드 탭)" in start
    # 캐릭터 줄은 무엇이 비었는지 — 어디서 무엇을 할지(홈 마무리 — 괄호 속 탭 이름이 아니라 할 일까지). 준비 점검은 이름과 컨셉이 둘 다
    # 있어야 통과이고 두 칸을 따로 알려 주므로(readiness character.name·concept) 비어 있는 쪽만 말한다(5a Task 1 품질 검토 — 홈 최종 후속)
    for needle in ('t("· 캐릭터 컨셉이 비어 있습니다 — 캐릭터 탭에서 채우세요")', 't("· 캐릭터 이름이 비어 있습니다 — 캐릭터 탭에서 채우세요")',
                   't("· 캐릭터 이름과 컨셉이 비어 있습니다 — 캐릭터 탭에서 채우세요")', "ch.name === true", "ch.concept === true"):
        assert needle in start, f"startServer: {needle} 누락"
    assert "이름이나 컨셉" not in start and "(캐릭터 탭)" not in start
```
바꾼 뒤:
```python
    assert "await refreshSetup()" in start and "await confirmDialog(startDialog(d))" in start
    assert start.index("await confirmDialog(") < start.index('"/api/server/start"')
    ask = _fn_body(mon, "function startDialog(")            # 창 글(계획 6 — 패널 안 창)
    assert "(다운로드 탭에서 받습니다)" in ask
    # 캐릭터 줄은 무엇이 비었는지 — 어디서 무엇을 할지(홈 마무리 — 괄호 속 탭 이름이 아니라 할 일까지). 준비 점검은 이름과 컨셉이 둘 다
    # 있어야 통과이고 두 칸을 따로 알려 주므로(readiness character.name·concept) 비어 있는 쪽만 말한다(5a Task 1 품질 검토 — 홈 최종 후속)
    for needle in ('t("캐릭터 컨셉이 비어 있습니다 — 캐릭터 탭에서 채우세요")', 't("캐릭터 이름이 비어 있습니다 — 캐릭터 탭에서 채우세요")',
                   't("캐릭터 이름과 컨셉이 비어 있습니다 — 캐릭터 탭에서 채우세요")', "ch.name === true", "ch.concept === true"):
        assert needle in ask, f"startDialog: {needle} 누락"
    assert "이름이나 컨셉" not in ask and "(캐릭터 탭)" not in ask
```

test_web_ui_static.py — `test_w3_apply_button_tells_a_restart_from_an_immediate_apply`:

바꾸기 전:
```python
    assert "running && restart && !window.confirm(restartConfirmText())" in click
```
바꾼 뒤:
```python
    assert "if (running && restart) {" in click and "await confirmDialog(restartDialog())" in click
```

test_web_ui_static.py — `test_w3_apply_button_tells_a_restart_from_an_immediate_apply`:

바꾸기 전:
```python
    assert offer.index("window.confirm(") < offer.index('"/api/server/restart"')
```
바꾼 뒤:
```python
    assert offer.index("await confirmDialog(offerRestartDialog())") < offer.index('"/api/server/restart"')
```

test_web_ui_static.py — `test_s10_exit_confirm_says_partial_downloads_are_kept`:

바꾸기 전:
```python
    assert ko in _fn_body(_read("main.js"), "function exitConfirmText()")
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        table = {e["ko"]: e["en"] for e in json.load(f)["entries"]}
    assert table[ko] == en, "영어 화면의 종료 확인도 네이티브 창과 같은 문장"
```
바꾼 뒤:
```python
    # 패널 안 창은 본문 목록이라 줄 앞 "· " 없이 같은 문장(계획 6)
    assert ko.removeprefix("· ") in _fn_body(_read("main.js"), "function exitReasons()")
    with open(os.path.join(WEB, "..", "i18n", "en.json"), encoding="utf-8") as f:
        table = {e["ko"]: e["en"] for e in json.load(f)["entries"]}
    assert table[ko.removeprefix("· ")] == en.removeprefix("· "), "영어 화면의 종료 확인도 네이티브 창과 같은 문장"
```

test_web_ui_static.py — `test_llm_top_card_and_chat_features_speak_plainly`:

바꾸기 전:
```python
    assert examples in card and examples in _fn_body(_read("main.js"), "function modeConfirmText("), "서비스 예시는 맨 위 카드와 전환 확인창이 같다"
```
바꾼 뒤:
```python
    assert examples in card and examples in _fn_body(_read("main.js"), "function modeDialog("), "서비스 예시는 맨 위 카드와 전환 확인 창이 같다"
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_main_and_home_confirms_are_panel_dialogs():
    """계획 6 Task 2 — main.js의 확인 창 여섯(처리 방식 전환·[설정 적용]의 다시 시작·저장 뒤 다시 시작·[변경 취소]·언어 전환·프로그램 종료)과
    홈 [시작] 전 점검은 패널 안 창(dialog.js)이다. 언어 저장 실패는 창이 아니라 사이드바 알림(main.js의 다른 결과와 같은 자리 — 페이지는 그대로).
    창 글은 하려는 일을 묻는 제목·바뀌거나 사라지는 것과 되돌릴 수 있는지·동사 버튼이고, 버리거나 끊는 일(변경 버리기·언어 바꾸기·종료)은
    빨강이다. 옛 이름 '메인 서버'는 쓰지 않는다(주석도)."""
    main = _read("main.js")
    assert 'import { confirmDialog } from "./dialog.js";' in main
    for gone in ("window.confirm(", "confirm(t(", "alert(", "restartConfirmText", "modeConfirmText", "exitConfirmText", "메인 서버"):
        assert gone not in main, f"main.js: {gone!r} 남음"
    for fn, title, verb, danger in (("restartDialog", "설정을 저장하고 서버를 다시 시작할까요?", "저장하고 다시 시작", False),
                                    ("offerRestartDialog", "서버를 지금 다시 시작할까요?", "지금 다시 시작", False),
                                    ("revertDialog", "적용하지 않은 변경을 버릴까요?", "변경 버리기", True),
                                    ("languageDialog", "언어를 바꿀까요?", "언어 바꾸기", True),
                                    ("exitDialog", "프로그램을 종료할까요?", "종료", True)):
        body = _fn_body(main, f"function {fn}(")
        assert f'title: t("{title}")' in body and f'confirm: t("{verb}")' in body, f"{fn}: 제목·동사 버튼"
        assert ("danger: true" in body) == danger, f"{fn}: 버리거나 끊는 일만 빨강"
    assert 'cancel: t("나중에 하기")' in _fn_body(main, "function offerRestartDialog(")
    mode = _fn_body(main, "function modeDialog(")
    for needle in ('t("대화를 외부 서비스에서 처리할까요?")', 't("대화를 이 컴퓨터에서 처리할까요?")', 't("외부 서비스로 바꾸기")',
                   't("이 컴퓨터로 바꾸기")', "dirty.isDirty() && t(", "running ? t(", 't("\'어디서 대화를 처리할까요?\' 카드에서 언제든 다시 바꿀 수 있습니다.")'):
        assert needle in mode, f"modeDialog: {needle} 누락"
    assert "danger" not in mode
    # 페이지를 새로 읽는 창은 사라지는 것을 정직하게 — 적용하지 않은 설정 변경과 저장하지 않은 다른 입력(기억 탭에서 쓰던 글 등)
    for fn in ("revertDialog", "languageDialog"):
        assert "저장하지 않은 다른 입력(기억 탭에서 쓰던 글 등)" in _fn_body(main, f"function {fn}(")
    lang = main[main.index('getElementById("lang-btn")'):]
    lang = lang[:lang.index("\n});")]
    assert 'report(t("언어를 저장하지 못했습니다: {0}", tErr(err)), "log-error");' in lang
    assert lang.index("if (dirty.isDirty()) {") < lang.index("await confirmDialog(languageDialog())")
    mon = _read("tabs/monitoring.js")
    assert 'import { confirmDialog } from "../dialog.js";' in mon and "window.confirm(" not in mon
    start = _fn_body(mon, "function startDialog(")
    assert 't("준비되지 않은 채로 서버를 시작할까요?")' in start and 'confirm: t("그래도 시작")' in start and "danger" not in start
    assert "· " not in start, "창은 본문 목록 — 줄 앞 표시 없이"


def test_main_and_home_recheck_after_the_dialog():
    """창이 열린 동안에도 상태 프레임이 온다(브라우저 기본 창과 다르다 — 5d 최종 검토) — 답을 받은 뒤 다시 본다(계획 6):
    처리 방식 전환은 창이 말한 '다시 시작하는지'가 그대로인지(서버가 켜지거나 꺼졌으면 그만둔다)·다시 시작 중·저장 중, [설정 적용]의 다시
    시작은 다시 시작 중·저장 중, 저장 뒤 다시 시작은 이미 다시 시작 중이거나 서버가 꺼졌으면 보내지 않고 알림 한 줄, 홈 [시작]은 그사이
    켜졌으면 다시 켜지 않는다. [변경 취소]·언어·종료는 다시 볼 것이 없는 까닭을 적는다."""
    main = _read("main.js")
    sw = main[main.index('window.addEventListener("oma:set-provider-mode"'):]
    sw = sw[:sw.index("\n});")]
    order = ["const wasRunning = running;", "await confirmDialog(modeDialog(mode))",
             'if (applying || overall === "restarting" || running !== wasRunning) {', "llm.setProviderMode(mode);\n  if (blockedByInvalidFields())"]
    assert [sw.index(x) for x in order] == sorted(sw.index(x) for x in order)
    assert 'report(t("묻는 사이 서버 상태가 바뀌어 바꾸지 않았습니다 — 한 번 더 눌러 주세요"), "log-warning");' in sw
    click = main[main.index('getElementById("apply-btn").addEventListener'):]
    click = click[:click.index("\n});")]
    order = ["if (running && restart) {", "await confirmDialog(restartDialog())", 'if (applying || overall === "restarting") {',
             "applying = true;"]
    assert [click.index(x) for x in order] == sorted(click.index(x) for x in order)
    offer = _fn_body(main, "async function offerRestart(")
    order = ["await confirmDialog(offerRestartDialog())", 'if (overall === "restarting" || !running) {', '"/api/server/restart"']
    assert [offer.index(x) for x in order] == sorted(offer.index(x) for x in order)
    for marker in ('getElementById("revert-btn").addEventListener', 'getElementById("lang-btn").addEventListener',
                   'getElementById("exit-btn").addEventListener'):
        part = main[main.index(marker):]
        part = part[:part.index("\n});")]
        assert "// 창이 열린 동안" in part, f"{marker}: 다시 볼 것이 없는 까닭"
    start = _fn_body(_read("tabs/monitoring.js"), "async function startServer(")
    assert start.index("await confirmDialog(startDialog(d))") < start.index("if (running) return;") < start.index('"/api/server/start"')
```


`OpenMascotAI_Server/tests/runtime/test_openmascotai.py`(네이티브 창 X 확인 문장):

test_openmascotai.py — `test_close_confirm_text_lists_reasons_in_panel_language`:

바꾸기 전:
```python
    assert "메인 서버가 실행 중" in ko and "적용하지 않은 설정 변경" in ko and "다운로드" not in ko
```
바꾼 뒤:
```python
    assert "서버가 켜져 있습니다" in ko and "메인 서버" not in ko and "적용하지 않은 설정 변경" in ko and "다운로드" not in ko
```

test_openmascotai.py — `test_make_close_guard_follows_ui_language`:

바꾸기 전:
```python
    assert "메인 서버" in guard()
```
바꾼 뒤:
```python
    assert "서버가 켜져 있습니다" in guard()
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/runtime/test_openmascotai.py -q -p no:cacheprovider`
Expected: FAIL — `14 failed, 202 passed` — 웹 계약 12개(`test_main_wires_dirty_indicator_and_restart_confirm`·`test_api_mode_final_review_ui_contracts`·`test_exit_button_confirms_what_would_be_lost_before_rebase`·`test_failed_tab_is_left_out_of_saving`·`test_dirty_tabs_dots_and_discard_button`·`test_number_fields_explain_on_change_and_block_apply`·`test_getting_started_card_and_start_check`·`test_w3_apply_button_tells_a_restart_from_an_immediate_apply`·`test_s10_exit_confirm_says_partial_downloads_are_kept`·`test_llm_top_card_and_chat_features_speak_plainly`·새 `test_main_and_home_confirms_are_panel_dialogs`·`test_main_and_home_recheck_after_the_dialog`)와 `test_close_confirm_text_lists_reasons_in_panel_language`·`test_make_close_guard_follows_ui_language`(아직 "메인 서버").

- [ ] **Step 3: `main.js` — 창 여섯과 다시 보기, 언어 저장 실패 알림**

Edit 도구, 위에서 아래 순서(JS 글자열 안의 `"\n"`은 글자 그대로 — 예전 확인 창 문장을 잇던 줄바꿈이다):

main.js — 머리 주석(한국어):

바꾸기 전:
```js
// 설정 적용 버튼(숫자 칸 검사 → PUT /api/config + 미적용 강조 + 재시작 확인창), 미적용 탭 점·변경 취소, 로컬↔API 모드 전환 요청,
// 언어 토글, '고급 설정 보기' 스위치 부팅(view.js), 프로그램 종료(확인창), 부팅 실패 카드·관리 서버 연결 끊김 배너.
```
바꾼 뒤:
```js
// 설정 적용 버튼(숫자 칸 검사 → PUT /api/config + 미적용 강조 + 다시 시작 확인 창), 미적용 탭 점·변경 취소, 로컬↔API 모드 전환 요청,
// 언어 토글, '고급 설정 보기' 스위치 부팅(view.js), 프로그램 종료(확인 창), 부팅 실패 카드·관리 서버 연결 끊김 배너.
// 확인 창은 모두 패널 안 창(dialog.js — 스펙 2026-10-13 control-panel-ui §5-1)이고 창 글은 …Dialog 함수가 만든다. 창은 페이지를 멈추지
// 않으므로 답을 받은 뒤 그사이 바뀌었을 수 있는 것(저장 중·다시 시작 중·서버가 켜졌는지)을 다시 보고, 맞지 않으면 알림 한 줄로 그만둔다.
```

main.js — 머리 주석(영어):

바꾸기 전:
```js
//     notices also go to the sidebar notice.
```
바꾼 뒤:
```js
//     notices also go to the sidebar notice. Every confirm is the in-panel dialog (dialog.js); after an answer the handler
//     re-checks what may have changed while the dialog was open and stops with a notice when it no longer applies.
```

main.js — import 줄:

바꾸기 전:
```js
import { connect, on } from "./ws.js";
```
바꾼 뒤:
```js
import { connect, on } from "./ws.js";
import { confirmDialog } from "./dialog.js";
```

main.js — `restartLikely` 위 주석:

바꾸기 전:
```js
 * 지금 [설정 적용]을 누르면 메인 서버를 다시 띄워야 할 것 같은가(웹의 짐작, 보고서 F17) — 바뀐 키 중 관리 패널 전용이 아닌 것이
```
바꾼 뒤:
```js
 * 지금 [설정 적용]을 누르면 서버를 다시 시작해야 할 것 같은가(웹의 짐작, 보고서 F17) — 바뀐 키 중 관리 패널 전용이 아닌 것이
```

main.js — `restartCostText`·`restartConfirmText`·`modeConfirmText` → `restartCostText`·새 `restartDialog`·`modeDialog`:

바꾸기 전:
```js
/** 재시작이 끊는 것·걸리는 시간 한 줄 — API 모드는 llama-server를 띄우지 않아 수 초면 끝난다(스펙 2026-09-10 §7-1). */
function restartCostText() {
  return formProviderMode() === "api"
    ? t("진행 중인 대화·음성은 끊깁니다. API 모드는 모델 로딩이 없어 수 초면 끝납니다.")
    : t("진행 중인 대화·음성은 끊기고, 모델을 다시 불러오는 데 수십 초가 걸립니다.");
}

// 실행 중 적용 확인창 — 재시작이 필요해 보일 때만 미리 묻는다(보고서 F17)
/** 메인 서버가 실행 중일 때 설정 적용 버튼이 띄우는 confirm 문구. 현재 폼의 프로바이더 모드에 따라 소요 시간 안내가 다르다. */
function restartConfirmText() {
  // 문장마다 t()를 따로 부르고 줄바꿈은 번역 밖에서 잇는다(키가 문장 단위로 남게)
  return t("설정을 저장하고 메인 서버를 재시작합니다.") + "\n" + restartCostText() + "\n" + t("계속할까요?");
}

// 로컬↔API 전환 확인창(대화 모델 탭 맨 위 카드) — 무엇이 바뀌고 무엇이 그대로인지·비용·재시작 여부를 한 번에.
// API로 가는 확인창은 모델 ID가 이미 정해져 있을 때만 뜬다(비어 있으면 아래 첫 전환 경로가 LLM 탭으로 안내한다).
/** mode("api" | "local")로 전환할 때의 confirm 문구 — 모드 설명 + (API면) 쓸 모델·비용 경고 + 미적용 변경 동반 저장 안내 + 재시작 여부. */
function modeConfirmText(mode) {
  const base = mode === "api"
    ? t("외부 서비스(API)로 바꾸면 그래픽카드 메모리가 부족해도 OpenAI·Anthropic·Google 같은 서비스를 빌려 대화합니다.") + "\n"
      + t("목소리·감정 분석·음성 인식은 계속 이 컴퓨터에서 처리합니다.") + "\n"
      + t("대화 모델 탭에서 고른 모델 {0}(으)로 바꿉니다.", llm.apiModelId()) + "\n"
    : t("이 컴퓨터에서 처리하도록 돌아갑니다. 전에 저장한 대화 모델·그래픽카드·캐릭터 말투(LoRA) 설정을 그대로 씁니다.") + "\n";
  // 관찰 발화 상한(observe_speak_max_per_hour)은 웹 UI에 노출되지 않아 여기서 켜짐 여부를 알 수 없다 —
  // API 전환 시에는 비용 경고를 항상 넣는다(스펙 §7-1).
  const cost = mode === "api"
    ? t("리얼톡(화면을 보고 먼저 말 걸기)이 켜져 있으면 화면 사진을 보내는 요금이 계속 나갑니다. 캐릭터 앱의 리얼톡 설정을 확인하세요.") + "\n"
    : "";
  const dirtyNote = dirty.isDirty() ? t("미적용 변경이 함께 저장됩니다.") + "\n" : "";
  const restart = running ? t("전환하면 서버가 재시작됩니다.") : t("다음 서버 시작부터 적용됩니다.");
  return base + cost + dirtyNote + restart + "\n" + t("계속할까요?");
```
바꾼 뒤:
```js
/** 다시 시작이 끊는 것·걸리는 시간 한 줄(창 본문) — 외부 서비스로 대화하면 대화 엔진을 띄우지 않아 몇 초면 끝난다(스펙 2026-09-10 §7-1). */
function restartCostText() {
  return formProviderMode() === "api"
    ? t("진행 중인 대화·음성이 끊깁니다 — 외부 서비스로 대화하면 대화 모델을 불러오지 않아 몇 초면 끝납니다.")
    : t("진행 중인 대화·음성이 끊기고, 대화 모델을 다시 불러오는 데 수십 초가 걸립니다.");
}

/** [설정 적용]이 서버를 다시 시작하기 전의 창(보고서 F17 — 다시 시작이 필요해 보일 때만 미리 묻는다) — 끊기는 것·걸리는 시간은 지금 폼의
 *  처리 방식에 따라 다르다. */
function restartDialog() {
  return {
    title: t("설정을 저장하고 서버를 다시 시작할까요?"),
    items: [restartCostText()],
    confirm: t("저장하고 다시 시작"),
  };
}

// 로컬↔API 전환 창(대화 모델 탭 맨 위 카드) — 무엇이 바뀌고 무엇이 그대로인지·요금·다시 시작 여부·되돌리는 곳을 한 번에.
// API로 가는 창은 모델 ID가 이미 정해져 있을 때만 뜬다(비어 있으면 아래 첫 전환 경로가 대화 모델 탭으로 안내한다).
/** mode("api" | "local")로 바꿀 때의 창 — 어디서 처리하는지(API면 쓸 모델·대화가 밖으로 나감·요금, 리얼톡 요금), 미적용 변경 동반 저장,
 *  다시 시작 여부, 되돌리는 곳. 관찰 발화 상한(observe_speak_max_per_hour)은 웹에 없어 리얼톡이 켜졌는지 모른다 — API면 늘 넣는다(스펙 §7-1). */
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
      running ? t("저장하면 서버를 다시 시작합니다 — 진행 중인 대화·음성이 끊깁니다.") : t("다음에 서버를 켤 때부터 적용됩니다."),
      t("'어디서 대화를 처리할까요?' 카드에서 언제든 다시 바꿀 수 있습니다."),
    ],
    confirm: toApi ? t("외부 서비스로 바꾸기") : t("이 컴퓨터로 바꾸기"),
  };
```

main.js — 처리 방식 전환 처리(`oma:set-provider-mode`) — 창과 다시 보기:

바꾸기 전:
```js
  if (!window.confirm(modeConfirmText(mode))) return;
```
바꾼 뒤:
```js
  const wasRunning = running;
  if (!(await confirmDialog(modeDialog(mode)))) return;
  // 창이 열린 동안 서버가 켜지거나 꺼졌으면 창이 말한 것(다시 시작하는지)과 달라진다 — 다시 시작 중이거나 저장이 시작됐어도 그만둔다
  if (applying || overall === "restarting" || running !== wasRunning) {
    report(t("묻는 사이 서버 상태가 바뀌어 바꾸지 않았습니다 — 한 번 더 눌러 주세요"), "log-warning");
    return;
  }
```

main.js — `offerRestart` — 창과 다시 보기:

바꾸기 전:
```js
  const ask = t("저장한 설정 중에 메인 서버를 다시 띄워야 반영되는 것이 있습니다.") + "\n" + restartCostText() + "\n"
    + t("지금 재시작할까요?");
  if (!window.confirm(ask)) {
    report(t("설정 저장됨 — 홈에서 [다시 시작]을 누르면 반영됩니다"), "log-warning");
```
바꾼 뒤:
```js
  if (!(await confirmDialog(offerRestartDialog()))) {
    report(t("설정 저장됨 — 홈에서 [다시 시작]을 누르면 반영됩니다"), "log-warning");
    return;
  }
  // 창이 열린 동안 다시 시작이 시작됐으면 그것이 반영하고, 서버가 꺼졌으면 다음에 켤 때 반영된다 — 다시 시작을 보내지 않는다
  if (overall === "restarting" || !running) {
    report(overall === "restarting" ? t("서버가 이미 다시 시작하는 중입니다 — 끝나면 저장한 설정이 반영됩니다")
      : t("묻는 사이 서버가 꺼졌습니다 — 다음에 켤 때 저장한 설정이 반영됩니다"), "log-warning");
```

main.js — `markPanelOnlyFields` 위에 새 `offerRestartDialog`:

바꾸기 전:
```js
    report(t("서버를 다시 시작하지 못했습니다: {0}", tErr(err)), "log-error");   // 홈 [다시 시작] 실패와 같은 문장(tabs/monitoring.js)
  }
}
```
바꾼 뒤:
```js
    report(t("서버를 다시 시작하지 못했습니다: {0}", tErr(err)), "log-error");   // 홈 [다시 시작] 실패와 같은 문장(tabs/monitoring.js)
  }
}

/** 저장 뒤 다시 시작을 묻는 창 — 다시 시작해야 반영되는 설정이 있다는 것, 끊기는 것·걸리는 시간, 나중에 하는 길(홈 [다시 시작]). */
function offerRestartDialog() {
  return {
    title: t("서버를 지금 다시 시작할까요?"),
    items: [t("저장한 설정 중에 서버를 다시 시작해야 반영되는 것이 있습니다."), restartCostText(),
            t("나중에 홈에서 [다시 시작]을 눌러도 됩니다.")],
    confirm: t("지금 다시 시작"),
    cancel: t("나중에 하기"),
  };
}
```

main.js — [설정 적용] 처리(`#apply-btn`) — 창과 다시 보기:

바꾸기 전:
```js
  if (running && restart && !window.confirm(restartConfirmText())) return;
```
바꾼 뒤:
```js
  if (running && restart) {
    if (!(await confirmDialog(restartDialog()))) return;
    // 창이 열린 동안 다시 시작이 시작됐으면(다른 창·자동 시작) 그 틈에 저장하지 않는다 — [설정 적용]도 그동안 꺼진다
    if (applying || overall === "restarting") {
      report(t("묻는 사이 서버가 다시 시작하기 시작해 저장하지 않았습니다 — 끝난 뒤 [설정 적용]을 다시 누르세요"), "log-warning");
      return;
    }
  }
```

main.js — [변경 취소] 처리(`#revert-btn`)·새 `revertDialog`:

바꾸기 전:
```js
document.getElementById("revert-btn").addEventListener("click", () => {
  if (applying) return;
  if (!window.confirm(t("적용하지 않은 변경을 모두 버리고 마지막으로 저장된 설정으로 되돌립니다.") + "\n" + t("계속할까요?"))) return;
  reloadPage({ tab: activeTab(), notice: t("적용하지 않은 변경을 버리고 저장된 설정을 다시 불러왔습니다") });
});
```
바꾼 뒤:
```js
document.getElementById("revert-btn").addEventListener("click", async () => {
  if (applying) return;
  if (!(await confirmDialog(revertDialog()))) return;
  // 창이 열린 동안 바뀌는 것 없음 — 저장은 창이 막고(바탕이 inert), 새로 읽어 저장된 설정을 다시 불러오는 것은 그사이 무엇이 와도 맞다
  reloadPage({ tab: activeTab(), notice: t("적용하지 않은 변경을 버리고 저장된 설정을 다시 불러왔습니다") });
});

/** [변경 취소] 창 — 버리는 것(적용하지 않은 설정 변경 — 새로 읽기라 저장하지 않은 다른 입력도), 되돌릴 수 없다는 것. */
function revertDialog() {
  return {
    title: t("적용하지 않은 변경을 버릴까요?"),
    items: [t("[설정 적용]을 누르지 않은 설정 변경을 모두 버리고 마지막으로 저장된 설정을 다시 불러옵니다."),
            t("페이지를 새로 읽으므로 저장하지 않은 다른 입력(기억 탭에서 쓰던 글 등)도 사라집니다."),
            t("버린 변경은 되돌릴 수 없습니다.")],
    confirm: t("변경 버리기"),
    danger: true,
  };
}
```

main.js — 언어 처리(`#lang-btn`) — 미적용이면 창:

바꾸기 전:
```js
  if (dirty.isDirty() && !confirm(t("적용하지 않은 설정 변경이 사라집니다. 언어를 바꿀까요?"))) return;
```
바꾼 뒤:
```js
  if (dirty.isDirty()) {
    if (!(await confirmDialog(languageDialog()))) return;
    // 창이 열린 동안 바뀌는 것 없음 — 저장은 창이 막고, 언어를 바꿔 새로 읽는 것은 그사이 무엇이 와도 맞다
  }
```

main.js — 언어 처리 — 저장 실패는 알림:

바꾸기 전:
```js
      alert(t("언어를 저장하지 못했습니다: {0}", tErr(err)));
```
바꾼 뒤:
```js
      report(t("언어를 저장하지 못했습니다: {0}", tErr(err)), "log-error");   // 사이드바 알림·System 로그 — 페이지는 그대로(새로 읽지 않는다)
```

main.js — 언어 처리 뒤에 새 `languageDialog`:

바꾸기 전:
```js
  reloadPage({ tab: activeTab() });   // 묻고 동의했으니 beforeunload 경고는 내지 않는다(reloadPage가 기준선을 다시 잡는다)
});

// ── 프로그램 종료 (보고서 U2) ─────────────────────────────────────────────────
```
바꾼 뒤:
```js
  reloadPage({ tab: activeTab() });   // 묻고 동의했으니 beforeunload 경고는 내지 않는다(reloadPage가 기준선을 다시 잡는다)
});

/** 언어 전환 창(적용하지 않은 변경이 있을 때만) — 새로 읽기라 사라지는 것, 남기는 길([설정 적용] 먼저). */
function languageDialog() {
  return {
    title: t("언어를 바꿀까요?"),
    items: [t("언어를 바꾸면 페이지를 새로 읽습니다 — [설정 적용]을 누르지 않은 설정 변경과 저장하지 않은 다른 입력(기억 탭에서 쓰던 글 등)이 사라집니다."),
            t("남기려면 [취소]를 누르고 먼저 [설정 적용]을 누르세요.")],
    confirm: t("언어 바꾸기"),
    danger: true,
  };
}

// ── 프로그램 종료 (보고서 U2) ─────────────────────────────────────────────────
```

main.js — `exitConfirmText` → `exitReasons`·새 `exitDialog`, [프로그램 종료] 처리:

바꾸기 전:
```js
 * [프로그램 종료] 확인창 문구 — 서버 실행 중·다운로드 진행 중·미적용 변경을 나열한다. 사유가 없으면 ""(묻지 않고 종료).
 * 네이티브 창 X 확인(openmascotai.py CLOSE_TEXTS)과 같은 문장을 쓴다. 종료로 끊긴 다운로드는 받던 .part를 남겨 다음에
 * 이어받는다(downloads.cancel_all, 보고서 D17) — 사용자 [취소]만 조각을 지운다.
 */
function exitConfirmText() {
  const lines = [];
  if (serverActive()) lines.push(t("· 메인 서버가 실행 중입니다 — 진행 중인 대화·음성이 끊깁니다."));
  if (runningDownloads.size) lines.push(t("· 다운로드가 진행 중입니다 — 여기서 멈추지만 받던 조각은 남아, 다음에 다시 받을 때 이어받습니다."));
  if (dirty.isDirty()) lines.push(t("· 적용하지 않은 설정 변경이 있습니다 — 저장되지 않고 사라집니다."));
  if (!lines.length) return "";
  return [t("프로그램을 종료합니다."), ...lines, t("종료할까요?")].join("\n");
}

document.getElementById("exit-btn").addEventListener("click", async () => {
  const ask = exitConfirmText();
  if (ask && !window.confirm(ask)) return;   // 묻기는 기준선 재설정보다 먼저 — 취소하면 미적용 표시가 그대로 남는다
```
바꾼 뒤:
```js
 * [프로그램 종료] 창이 말할 것 — 서버가 켜져 있음·다운로드 진행 중·미적용 변경. 없으면 [](묻지 않고 종료). 네이티브 창 X 확인
 * (openmascotai.py CLOSE_TEXTS)과 같은 문장이다(그쪽은 줄 앞에 "· " — 여기는 창의 본문 목록). 종료로 끊긴 다운로드는 받던 .part를 남겨
 * 다음에 이어받는다(downloads.cancel_all, 보고서 D17) — 사용자 [취소]만 조각을 지운다.
 */
function exitReasons() {
  const lines = [];
  if (serverActive()) lines.push(t("서버가 켜져 있습니다 — 종료하면 서버도 멈추고 진행 중인 대화·음성이 끊깁니다."));
  if (runningDownloads.size) lines.push(t("다운로드가 진행 중입니다 — 여기서 멈추지만 받던 조각은 남아, 다음에 다시 받을 때 이어받습니다."));
  if (dirty.isDirty()) lines.push(t("적용하지 않은 설정 변경이 있습니다 — 저장되지 않고 사라집니다."));
  return lines;
}

/** [프로그램 종료] 창 — 종료하면 멈추거나 사라지는 것(exitReasons). */
function exitDialog() {
  return { title: t("프로그램을 종료할까요?"), items: exitReasons(), confirm: t("종료"), danger: true };
}

document.getElementById("exit-btn").addEventListener("click", async () => {
  if (exitReasons().length) {   // 묻기는 기준선 재설정보다 먼저 — 취소하면 미적용 표시가 그대로 남는다
    if (!(await confirmDialog(exitDialog()))) return;
    // 창이 열린 동안 바뀌어도 그대로 종료한다 — 종료를 골랐고, 그사이 시작된 다운로드도 받던 조각이 남아 다음에 이어받는다
  }
```


- [ ] **Step 4: `tabs/monitoring.js` — 홈 [시작] 전 점검 창**

monitoring.js — import 줄:

바꾸기 전:
```js
import { on } from "../ws.js";
```
바꾼 뒤:
```js
import { on } from "../ws.js";
import { confirmDialog } from "../dialog.js";
```

monitoring.js — `startServer` 위 주석:

바꾸기 전:
```js
/** [시작] 전 점검(보고서 U8) — 서버가 뜨지 못할 것(필수 파일·대화 모델)이 빠졌으면 목록을 보여 묻는다. 캐릭터만 빠졌으면 묻지 않는다
```
바꾼 뒤:
```js
/** [시작] 전 점검(보고서 U8) — 서버가 뜨지 못할 것(필수 파일·대화 모델)이 빠졌으면 창으로 묻는다. 캐릭터만 빠졌으면 묻지 않는다
```

monitoring.js — `startServer` 본문·새 `startDialog`:

바꾸기 전:
```js
    const ess = d.essentials || { ok: 0, total: 0, missing: [] };
    const lines = [t("아직 준비되지 않은 것이 있습니다 — 이대로 시작하면 실패할 수 있습니다.")];
    if ((ess.missing || []).length) {
      lines.push(t("· 필요한 파일 {0}/{1} — 빠진 것: {2} (다운로드 탭)", ess.ok, ess.total, essentialNames(ess.missing)));
    }
    if (d.model && !d.model.ok) lines.push(t("· 대화 모델: {0}", tMsg(d.model, "problem")));
    // 캐릭터 점검은 이름과 컨셉이 둘 다 있어야 통과한다(readiness) — 점검이 두 칸을 따로 알려 주므로(character.name·concept) 비어 있는
    // 쪽만 말한다(처음 설정 ③과 같은 규칙)
    const ch = d.character;
    if (ch && !ch.ok) {
      lines.push(ch.name === true ? t("· 캐릭터 컨셉이 비어 있습니다 — 캐릭터 탭에서 채우세요")
        : ch.concept === true ? t("· 캐릭터 이름이 비어 있습니다 — 캐릭터 탭에서 채우세요")
        : t("· 캐릭터 이름과 컨셉이 비어 있습니다 — 캐릭터 탭에서 채우세요"));
    }
    lines.push(t("그래도 시작할까요?"));
    if (!window.confirm(lines.join("\n"))) return;
  }
  callServerApi("/api/server/start", START_FAILED);
```
바꾼 뒤:
```js
    if (!(await confirmDialog(startDialog(d)))) return;
    // 창이 열린 동안 서버가 켜졌으면(다른 창·'처음 설정' ⑤) 다시 켜지 않는다 — 상태 카드가 켜는 중·준비됨을 보인다
    if (running) return;
  }
  callServerApi("/api/server/start", START_FAILED);
}

/** [시작] 전 점검 창 — 준비되지 않은 것(필요한 파일·대화 모델·캐릭터)과 이대로 시작하면 켜지지 못할 수 있다는 것. d = GET /api/setup-check.
 *  캐릭터 점검은 이름과 컨셉이 둘 다 있어야 통과한다(readiness) — 점검이 두 칸을 따로 알려 주므로(character.name·concept) 비어 있는 쪽만
 *  말한다(처음 설정 ③과 같은 규칙). */
function startDialog(d) {
  const ess = d.essentials || { ok: 0, total: 0, missing: [] };
  const ch = d.character;
  return {
    title: t("준비되지 않은 채로 서버를 시작할까요?"),
    items: [
      (ess.missing || []).length && t("필요한 파일 {0}/{1} — 빠진 것: {2}(다운로드 탭에서 받습니다)", ess.ok, ess.total, essentialNames(ess.missing)),
      d.model && !d.model.ok && t("대화 모델: {0}", tMsg(d.model, "problem")),
      ch && !ch.ok && (ch.name === true ? t("캐릭터 컨셉이 비어 있습니다 — 캐릭터 탭에서 채우세요")
        : ch.concept === true ? t("캐릭터 이름이 비어 있습니다 — 캐릭터 탭에서 채우세요")
        : t("캐릭터 이름과 컨셉이 비어 있습니다 — 캐릭터 탭에서 채우세요")),
      t("이대로 시작하면 서버가 켜지지 못할 수 있습니다 — 그러면 홈에 까닭과 할 일이 나옵니다."),
    ],
    confirm: t("그래도 시작"),
  };
```


- [ ] **Step 5: `openmascotai.py` — 네이티브 창 X 확인의 서버 줄**

openmascotai.py — `CLOSE_TEXTS` 위 주석·한국어 서버 줄:

바꾸기 전:
```python
# 웹 [프로그램 종료] 확인창(main.js exitConfirmText)과 같은 문장을 쓴다.
CLOSE_TEXTS = {
    "ko": {
        "head": "창을 닫으면 프로그램이 종료됩니다.",
        "server": "· 메인 서버가 실행 중입니다 — 진행 중인 대화·음성이 끊깁니다.",
```
바꾼 뒤:
```python
# 웹 [프로그램 종료] 창(main.js exitReasons — 패널 안 창의 본문 목록이라 줄 앞 "· " 없이)과 같은 문장을 쓴다.
CLOSE_TEXTS = {
    "ko": {
        "head": "창을 닫으면 프로그램이 종료됩니다.",
        "server": "· 서버가 켜져 있습니다 — 종료하면 서버도 멈추고 진행 중인 대화·음성이 끊깁니다.",
```

openmascotai.py — `CLOSE_TEXTS` 영어 서버 줄:

바꾸기 전:
```python
        "server": "· The main server is running - conversations and speech in progress will stop.",
```
바꾼 뒤:
```python
        "server": "· The server is running - quitting stops it and cuts off conversations and speech in progress.",
```


- [ ] **Step 6: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_6_task2.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "'어디서 대화를 처리할까요?' 카드에서 언제든 다시 바꿀 수 있습니다.",
    "ctx": "",
    "en": "You can switch back at any time on the 'Where should conversations be processed?' card."
  },
  {
    "ko": "OpenAI·Anthropic·Google 같은 서비스를 빌려 대화 모델 탭에서 고른 {0} 모델로 대화합니다 — 대화 내용이 그 서비스로 나가고, 쓴 만큼 요금이 나갑니다.",
    "ctx": "",
    "en": "Chats run on a service such as OpenAI, Anthropic or Google with {0}, the model chosen on the Chat model tab - your conversations go to that service and you pay for what you use."
  },
  {
    "ko": "[설정 적용]을 누르지 않은 다른 설정 변경도 함께 저장됩니다.",
    "ctx": "",
    "en": "Other settings changes not yet applied with [Apply settings] are saved too."
  },
  {
    "ko": "[설정 적용]을 누르지 않은 설정 변경을 모두 버리고 마지막으로 저장된 설정을 다시 불러옵니다.",
    "ctx": "",
    "en": "All settings changes not applied with [Apply settings] are discarded and the last saved settings are loaded again."
  },
  {
    "ko": "그래도 시작",
    "ctx": "",
    "en": "Start anyway"
  },
  {
    "ko": "나중에 하기",
    "ctx": "",
    "en": "Later"
  },
  {
    "ko": "나중에 홈에서 [다시 시작]을 눌러도 됩니다.",
    "ctx": "",
    "en": "You can also click [Restart] on Home later."
  },
  {
    "ko": "남기려면 [취소]를 누르고 먼저 [설정 적용]을 누르세요.",
    "ctx": "",
    "en": "To keep them, click [Cancel] and click [Apply settings] first."
  },
  {
    "ko": "다운로드가 진행 중입니다 — 여기서 멈추지만 받던 조각은 남아, 다음에 다시 받을 때 이어받습니다.",
    "ctx": "",
    "en": "A download is in progress - it stops here, but its part is kept and resumes the next time you download it."
  },
  {
    "ko": "다음에 서버를 켤 때부터 적용됩니다.",
    "ctx": "",
    "en": "It takes effect the next time the server starts."
  },
  {
    "ko": "대화 모델: {0}",
    "ctx": "",
    "en": "Chat model: {0}"
  },
  {
    "ko": "대화를 외부 서비스에서 처리할까요?",
    "ctx": "",
    "en": "Process conversations on an external service?"
  },
  {
    "ko": "대화를 이 컴퓨터에서 처리할까요?",
    "ctx": "",
    "en": "Process conversations on this computer?"
  },
  {
    "ko": "리얼톡(화면을 보고 먼저 말 걸기)이 켜져 있으면 화면 사진을 보내는 요금도 계속 나갑니다 — 캐릭터 앱의 리얼톡 설정을 확인하세요.",
    "ctx": "",
    "en": "If RealTalk (talks first after looking at your screen) is on, you also keep paying for the screenshots it sends - check RealTalk in the character app's settings."
  },
  {
    "ko": "묻는 사이 서버 상태가 바뀌어 바꾸지 않았습니다 — 한 번 더 눌러 주세요",
    "ctx": "",
    "en": "The server state changed while asking, so nothing was switched - click it once more"
  },
  {
    "ko": "묻는 사이 서버가 꺼졌습니다 — 다음에 켤 때 저장한 설정이 반영됩니다",
    "ctx": "",
    "en": "The server stopped while asking - the saved settings take effect the next time it starts"
  },
  {
    "ko": "묻는 사이 서버가 다시 시작하기 시작해 저장하지 않았습니다 — 끝난 뒤 [설정 적용]을 다시 누르세요",
    "ctx": "",
    "en": "The server began restarting while asking, so nothing was saved - click [Apply settings] again once it is done"
  },
  {
    "ko": "버린 변경은 되돌릴 수 없습니다.",
    "ctx": "",
    "en": "Discarded changes can't be brought back."
  },
  {
    "ko": "변경 버리기",
    "ctx": "",
    "en": "Discard changes"
  },
  {
    "ko": "서버가 이미 다시 시작하는 중입니다 — 끝나면 저장한 설정이 반영됩니다",
    "ctx": "",
    "en": "The server is already restarting - the saved settings take effect when it is done"
  },
  {
    "ko": "서버가 켜져 있습니다 — 종료하면 서버도 멈추고 진행 중인 대화·음성이 끊깁니다.",
    "ctx": "",
    "en": "The server is running - quitting stops it and cuts off conversations and speech in progress."
  },
  {
    "ko": "서버를 지금 다시 시작할까요?",
    "ctx": "",
    "en": "Restart the server now?"
  },
  {
    "ko": "설정을 저장하고 서버를 다시 시작할까요?",
    "ctx": "",
    "en": "Save the settings and restart the server?"
  },
  {
    "ko": "언어 바꾸기",
    "ctx": "",
    "en": "Change language"
  },
  {
    "ko": "언어를 바꾸면 페이지를 새로 읽습니다 — [설정 적용]을 누르지 않은 설정 변경과 저장하지 않은 다른 입력(기억 탭에서 쓰던 글 등)이 사라집니다.",
    "ctx": "",
    "en": "Changing the language reloads the page - settings changes not applied with [Apply settings] and other unsaved input (such as text you were writing on the Memory tab) are lost."
  },
  {
    "ko": "언어를 바꿀까요?",
    "ctx": "",
    "en": "Change the language?"
  },
  {
    "ko": "외부 서비스로 바꾸기",
    "ctx": "",
    "en": "Switch to the external service"
  },
  {
    "ko": "이 컴퓨터로 바꾸기",
    "ctx": "",
    "en": "Switch to this computer"
  },
  {
    "ko": "이대로 시작하면 서버가 켜지지 못할 수 있습니다 — 그러면 홈에 까닭과 할 일이 나옵니다.",
    "ctx": "",
    "en": "The server may fail to start like this - if it does, Home shows why and what to do."
  },
  {
    "ko": "저장하고 다시 시작",
    "ctx": "",
    "en": "Save and restart"
  },
  {
    "ko": "저장하면 서버를 다시 시작합니다 — 진행 중인 대화·음성이 끊깁니다.",
    "ctx": "",
    "en": "Saving restarts the server - conversations and speech in progress are cut off."
  },
  {
    "ko": "저장한 설정 중에 서버를 다시 시작해야 반영되는 것이 있습니다.",
    "ctx": "",
    "en": "Some of the saved settings take effect only after the server restarts."
  },
  {
    "ko": "적용하지 않은 변경을 버릴까요?",
    "ctx": "",
    "en": "Discard the unapplied changes?"
  },
  {
    "ko": "적용하지 않은 설정 변경이 있습니다 — 저장되지 않고 사라집니다.",
    "ctx": "",
    "en": "You have settings changes that are not applied - they will be lost."
  },
  {
    "ko": "전에 저장한 대화 모델·그래픽카드·캐릭터 말투(LoRA) 설정으로 이 컴퓨터에서 대화합니다.",
    "ctx": "",
    "en": "Chats run on this computer with the chat model, graphics card and character style (LoRA) settings you saved before."
  },
  {
    "ko": "종료",
    "ctx": "",
    "en": "Quit"
  },
  {
    "ko": "준비되지 않은 채로 서버를 시작할까요?",
    "ctx": "",
    "en": "Start the server even though it isn't ready?"
  },
  {
    "ko": "지금 다시 시작",
    "ctx": "",
    "en": "Restart now"
  },
  {
    "ko": "진행 중인 대화·음성이 끊기고, 대화 모델을 다시 불러오는 데 수십 초가 걸립니다.",
    "ctx": "",
    "en": "Conversations and speech in progress are cut off, and reloading the chat model takes tens of seconds."
  },
  {
    "ko": "진행 중인 대화·음성이 끊깁니다 — 외부 서비스로 대화하면 대화 모델을 불러오지 않아 몇 초면 끝납니다.",
    "ctx": "",
    "en": "Conversations and speech in progress are cut off - with an external service there is no chat model to load, so it takes only a few seconds."
  },
  {
    "ko": "캐릭터 이름과 컨셉이 비어 있습니다 — 캐릭터 탭에서 채우세요",
    "ctx": "",
    "en": "The character name and concept are empty - fill them in on the Character tab"
  },
  {
    "ko": "캐릭터 이름이 비어 있습니다 — 캐릭터 탭에서 채우세요",
    "ctx": "",
    "en": "The character name is empty - fill it in on the Character tab"
  },
  {
    "ko": "캐릭터 컨셉이 비어 있습니다 — 캐릭터 탭에서 채우세요",
    "ctx": "",
    "en": "The character concept is empty - fill it in on the Character tab"
  },
  {
    "ko": "페이지를 새로 읽으므로 저장하지 않은 다른 입력(기억 탭에서 쓰던 글 등)도 사라집니다.",
    "ctx": "",
    "en": "The page reloads, so other unsaved input (such as text you were writing on the Memory tab) is lost too."
  },
  {
    "ko": "프로그램을 종료할까요?",
    "ctx": "",
    "en": "Quit the program?"
  },
  {
    "ko": "필요한 파일 {0}/{1} — 빠진 것: {2}(다운로드 탭에서 받습니다)",
    "ctx": "",
    "en": "Required files {0}/{1} - missing: {2} (get them on the Downloads tab)"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 예전 확인 창 문장 25개를 지운다(− 25 — "설정을 저장하고 메인 서버를 재시작합니다." 등). 종료 창의 세 줄 영어는 `openmascotai.CLOSE_TEXTS["en"]`에서 "· "를 뗀 것과 같아야 한다(`test_s10_exit_confirm_says_partial_downloads_are_kept`가 본다).

- [ ] **Step 7: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py tests/runtime/test_openmascotai.py -q -p no:cacheprovider`
Expected: PASS — `227 passed`(웹 계약 168·문구 게이트 11·네이티브 창 48)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검: Node 문법 검사 — `main.js`·`tabs/monitoring.js`.

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/js/tabs/monitoring.js OpenMascotAI_Server/openmascotai.py OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py OpenMascotAI_Server/tests/runtime/test_openmascotai.py
git commit -m "feat(web): 사이드바·홈의 확인을 패널 안 창으로 — [설정 적용]의 다시 시작('설정을 저장하고 서버를 다시 시작할까요?')·저장 뒤 다시 시작([지금 다시 시작]·[나중에 하기])·처리 방식 전환(쓸 모델·요금·다시 시작 여부·되돌리는 곳)·[변경 취소]·언어(빨강 — 사라지는 것)·[프로그램 종료](빨강)·홈 [시작] 전 점검, 창이 열린 동안 바뀐 서버 상태·다시 시작·저장을 다시 보고 알림 한 줄, 언어 저장 실패는 사이드바 알림, 네이티브 창 X 확인과 웹 종료 창의 '서버가 켜져 있습니다'(메인 서버 → 서버)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 3: 대화 모델 탭 — [저사양]·[원래대로], API 키 [삭제], 새 확인 [합친 모델 삭제](§5-3)

- [저사양]·[원래대로](`tabs/llm/provider_mode.js` — 폼만 바꾸고 [설정 적용]으로 저장하므로 빨강이 아니다): `lowVramDialog`("저사양 설정으로 바꿀까요?" — 바뀌는 것(목소리·감정 분석은 CPU, 음성 인식은 끔 — 그래픽카드 메모리를 비운다), "[설정 적용]을 눌러야 반영되고, 그 전에는 [원래대로]나 [변경 취소]로 되돌릴 수 있습니다", [저사양으로 바꾸기])·`restoreDialog`("저사양 전 설정으로 되돌릴까요?" — [원래대로 되돌리기]). 다시 볼 것이 없다 — 세 탭의 칸은 창이 막고 상태 프레임은 폼을 바꾸지 않는다.
- API 키 [삭제](`tabs/llm/api_view.js`): `deleteKeyDialog`("OpenAI API 키를 지울까요?" — 빨강, "저장된 키를 지웁니다 — 되돌릴 수 없고, 다시 쓰려면 키를 다시 넣어야 합니다", "외부 서비스로 대화하는 중이면 키를 다시 넣을 때까지 대화할 수 없습니다"). 창 글은 [키 저장]을 부르지 않는다 — 저장 방식 단계(§5-2)에서 그 버튼이 없어진다. 지워서 [삭제]가 꺼지면 포커스는 키 칸으로(예전에는 body로 떨어졌다).
- 새 확인 [합친 모델 삭제](`tabs/llm/model_select.js`, 스펙 §5-3 — 예전에는 묻지 않고 지웠다, 고급 '그래픽카드 세부' 카드): `deleteMergedDialog`("합친 모델을 지울까요?" — 빨강, "지워지는 것: 지금 고른 대화 모델과 캐릭터 말투(LoRA)로 만든 합친 모델 파일(17.2 GB)"(크기를 알 때만), "원래 대화 모델과 캐릭터 말투(LoRA) 파일은 그대로 남습니다", "되돌릴 수 없습니다 — 다시 쓰려면 [합친 모델 만들기]로 다시 만들어야 하고, 27B 모델 기준 10분 안팎 걸립니다"(줄 풍선 `MERGE_TITLE`과 같은 기준)). 창이 열린 동안 합치기가 시작됐거나(ws `lora_merge` — [합친 모델 삭제]가 숨는다) 고른 모델·말투가 바뀌었으면 지우지 않고 알림 "묻는 사이 합친 모델 상태가 바뀌어 지우지 않았습니다 — 줄을 확인한 뒤 다시 누르세요". 지운 뒤 숨는 버튼의 포커스는 보이는 짝 버튼([합친 모델 만들기])·카드 제목으로(`renderMerge`), 레이어 분할이라 합친 모델 줄째 숨으면 분할 방식 칸(잠겨 있으면 카드 제목)으로(`llm.js updateBackendControls`) — body로 떨어지지 않게.

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js` (머리 주석·import, 두 처리, 새 `lowVramDialog`·`restoreDialog`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js` (머리 주석·import, `deleteKey`·새 `deleteKeyDialog`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm/model_select.js` (머리 주석·import, `renderMerge` 포커스, `deleteMerged`·새 `deleteMergedDialog`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/llm.js` (`updateBackendControls` — 합친 모델 줄이 숨을 때 포커스)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` — 저사양·원래대로 계약을 새 창으로 고치고(Edit 도구, 위에서 아래 순서), 끝에 Task 3 계약을 덧붙인다:

test_web_ui_static.py — `test_phase4_low_vram_preset_contracts`:

바꾸기 전:
```python
    assert "dryRun: true" in handler and "dryRun: false" in handler and "window.confirm(" in handler
```
바꾼 뒤:
```python
    assert "dryRun: true" in handler and "dryRun: false" in handler and "await confirmDialog(lowVramDialog())" in handler
```

test_web_ui_static.py — `test_low_vram_restore_contracts`:

바꾸기 전:
```python
    assert "window.confirm(" in handler and "probe.detail.changed === 0" in handler
    assert "saved || VRAM_RESTORE_DEFAULTS" in handler, "기억이 없으면 GPU 기본값"
    assert "이미 원래 설정입니다" in handler
    assert "목소리·감정 분석·음성 인식을 저사양 이전 설정으로 되돌립니다(기억된 값이 없으면 그래픽카드 기본값). [설정 적용]을 누르면 반영됩니다. 계속할까요?" in handler
```
바꾼 뒤:
```python
    assert "await confirmDialog(restoreDialog())" in handler and "probe.detail.changed === 0" in handler
    assert "saved || VRAM_RESTORE_DEFAULTS" in handler, "기억이 없으면 GPU 기본값"
    assert "이미 원래 설정입니다" in handler
    assert "목소리·감정 분석·음성 인식을 [저사양]을 누르기 전 설정으로 되돌립니다(기억된 값이 없으면 목소리·감정 분석은 그래픽카드, 음성 인식은 켜기)." in \
        _fn_body(mon, "function restoreDialog(")
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_chat_model_tab_dialogs_and_merged_model_delete_confirm():
    """계획 6 Task 3 — 대화 모델 탭의 확인: [저사양]·[원래대로](폼만 바꾼다 — 빨강 아님, 되돌리는 길), API 키 [삭제](빨강 — 되돌릴 수 없고 다시
    넣어야 한다, [키 저장] 이름은 부르지 않는다 — 저장 방식 단계에서 없어진다), 새 확인 [합친 모델 삭제](스펙 2026-10-13 control-panel-ui §5-3 —
    수 GB·다시 만드는 데 10분 안팎: 지워지는 것·남는 것·되돌릴 수 없음). 창이 열린 동안 합치기가 시작되거나 고른 모델·말투가 바뀌면 지우지 않고
    알림 한 줄. 지운 뒤 숨는 버튼의 포커스는 짝 버튼·분할 방식 칸·카드 제목으로(body로 떨어지지 않게)."""
    pm = _read("tabs/llm/provider_mode.js")
    assert 'import { confirmDialog } from "../../dialog.js";' in pm and "window.confirm(" not in pm
    for fn, title, verb in (("lowVramDialog", "저사양 설정으로 바꿀까요?", "저사양으로 바꾸기"),
                            ("restoreDialog", "저사양 전 설정으로 되돌릴까요?", "원래대로 되돌리기")):
        body = _fn_body(pm, f"function {fn}(")
        assert f'title: t("{title}")' in body and f'confirm: t("{verb}")' in body and "danger" not in body, fn
    assert "[원래대로]나 [변경 취소]로 되돌릴 수 있습니다" in _fn_body(pm, "function lowVramDialog(")
    api = _read("tabs/llm/api_view.js")
    assert 'import { confirmDialog } from "../../dialog.js";' in api and "window.confirm(" not in api
    key = _fn_body(api, "function deleteKeyDialog(")
    assert 't("{0} API 키를 지울까요?", presetName(preset))' in key and 'confirm: t("삭제")' in key and "danger: true" in key
    assert "키 저장" not in key, "[키 저장]은 저장 방식 단계(§5-2)에서 없어진다 — 창 글이 부르지 않는다"
    delete = _fn_body(api, "async function deleteKey(")
    order = ["await confirmDialog(deleteKeyDialog(preset))", "// 창이 열린 동안", "const hadFocus = document.activeElement === del;",
             "await api.del(", 'if (hadFocus && del.disabled) document.getElementById("api-key").focus();']
    assert [delete.index(x) for x in order] == sorted(delete.index(x) for x in order)
    ms = _read("tabs/llm/model_select.js")
    assert 'import { confirmDialog } from "../../dialog.js";' in ms
    merged = _fn_body(ms, "async function deleteMerged(")
    order = ["await confirmDialog(deleteMergedDialog())", "if (del.hidden || JSON.stringify(mergeQuery()) !== JSON.stringify(q)) {",
             '"/api/llm/lora-merge/delete"']
    assert [merged.index(x) for x in order] == sorted(merged.index(x) for x in order), "묻고, 다시 보고, 지운다"
    assert 'log(t("묻는 사이 합친 모델 상태가 바뀌어 지우지 않았습니다 — 줄을 확인한 뒤 다시 누르세요"), "log-warning");' in merged
    ask = _fn_body(ms, "function deleteMergedDialog(")
    for needle in ('title: t("합친 모델을 지울까요?")', 'confirm: t("삭제")', "danger: true", "mergeData.size_text",
                   "원래 대화 모델과 캐릭터 말투(LoRA) 파일은 그대로 남습니다.", "[합친 모델 만들기]로 다시 만들어야 하고, 27B 모델 기준 10분 안팎 걸립니다."):
        assert needle in ask, f"deleteMergedDialog: {needle} 누락"
    assert "27B 모델 기준 10분 안팎" in ms[ms.index("export const MERGE_TITLE"):], "창과 줄 풍선이 같은 기준을 말한다"
    render = _fn_body(ms, "function renderMerge(")
    assert render.index("const had = [start, cancel, del].find((b) => b === document.activeElement);") < render.index("del.hidden = !showDelete;")
    assert "if (had && had.hidden) {" in render
    upd = _fn_body(_read("tabs/llm.js"), "function updateBackendControls(")
    assert upd.index("const had = mergeWrap.contains(document.activeElement);") < upd.index("if (had && mergeWrap.hidden) {")
    assert "if (!split.disabled) split.focus();" in upd
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: FAIL — `3 failed, 166 passed` — `test_phase4_low_vram_preset_contracts`·`test_low_vram_restore_contracts`(아직 `window.confirm`)·`test_chat_model_tab_dialogs_and_merged_model_delete_confirm`(창 글·합친 모델 확인이 없다).

- [ ] **Step 3: `tabs/llm/provider_mode.js` — [저사양]·[원래대로] 창**

Edit 도구, 위에서 아래 순서:

provider_mode.js — 머리 주석:

바꾸기 전:
```js
//   · 저사양·원래대로는 세 탭 폼만 바꾼다(oma:apply-low-vram-preset·oma:apply-vram-restore — ttsfilter.js·asr.js·llm.js가 받는다).
```
바꾼 뒤:
```js
//   · 저사양·원래대로는 세 탭 폼만 바꾼다(oma:apply-low-vram-preset·oma:apply-vram-restore — ttsfilter.js·asr.js·llm.js가 받는다). 바꾸기 전에
//     패널 안 창(dialog.js)으로 무엇이 바뀌는지·되돌리는 길을 묻는다(창 글은 lowVramDialog·restoreDialog).
```

provider_mode.js — import 줄:

바꾸기 전:
```js
import { on } from "../../ws.js";
```
바꾼 뒤:
```js
import { on } from "../../ws.js";
import { confirmDialog } from "../../dialog.js";
```

provider_mode.js — [저사양] 처리(`init` 안) — async:

바꾸기 전:
```js
  document.getElementById("llm-low-vram").addEventListener("click", () => {
```
바꾼 뒤:
```js
  document.getElementById("llm-low-vram").addEventListener("click", async () => {
```

provider_mode.js — [저사양] 처리 — 창:

바꾸기 전:
```js
    if (!window.confirm(t("목소리와 감정 분석을 CPU로 바꾸고 음성 인식을 끕니다(목소리가 꺼져 있으면 그대로). [설정 적용]을 누르면 반영됩니다. 계속할까요?"))) return;
```
바꾼 뒤:
```js
    if (!(await confirmDialog(lowVramDialog()))) return;
    // 창이 열린 동안 바뀌는 것 없음 — 세 탭의 칸은 창이 막고(바탕 inert) 상태 프레임은 폼을 바꾸지 않는다
```

provider_mode.js — [원래대로] 처리 — async:

바꾸기 전:
```js
  document.getElementById("llm-vram-restore").addEventListener("click", () => {
```
바꾼 뒤:
```js
  document.getElementById("llm-vram-restore").addEventListener("click", async () => {
```

provider_mode.js — [원래대로] 처리 — 창:

바꾸기 전:
```js
    if (!window.confirm(t("목소리·감정 분석·음성 인식을 저사양 이전 설정으로 되돌립니다(기억된 값이 없으면 그래픽카드 기본값). [설정 적용]을 누르면 반영됩니다. 계속할까요?"))) return;
```
바꾼 뒤:
```js
    if (!(await confirmDialog(restoreDialog()))) return;
    // 창이 열린 동안 바뀌는 것 없음 — 세 탭의 칸은 창이 막고(바탕 inert) 상태 프레임은 폼을 바꾸지 않는다
```

provider_mode.js — `applyStatus` 위에 새 `lowVramDialog`·`restoreDialog`:

바꾸기 전:
```js
  applyStatus((state && state.status) || {});   // 첫 WS 프레임 전에도 "(미적용)" 판정이 맞도록 스냅샷으로 시드
```
바꾼 뒤:
```js
  applyStatus((state && state.status) || {});   // 첫 WS 프레임 전에도 "(미적용)" 판정이 맞도록 스냅샷으로 시드
}

/** [저사양] 창 — 바뀌는 것(목소리·감정 분석은 CPU, 음성 인식은 끔 — 그래픽카드 메모리를 비운다)과 되돌리는 길([설정 적용] 전에는 [원래대로]·
 *  [변경 취소]). 폼만 바꾸므로 빨강이 아니다. */
function lowVramDialog() {
  return {
    title: t("저사양 설정으로 바꿀까요?"),
    items: [t("목소리와 감정 분석을 CPU로 바꾸고 음성 인식을 끕니다(목소리가 꺼져 있으면 그대로) — 그래픽카드 메모리를 비웁니다."),
            t("[설정 적용]을 눌러야 반영되고, 그 전에는 [원래대로]나 [변경 취소]로 되돌릴 수 있습니다.")],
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


- [ ] **Step 4: `tabs/llm/api_view.js` — API 키 [삭제] 창**

api_view.js — 머리 주석:

바꾸기 전:
```js
//   · 키 저장/삭제는 설정 적용과 별개로 즉시(PUT/DELETE /api/llm/api-key). 폼에는 키가 남지 않는다([설정 적용] 때 함께 저장하는
//     방식은 스펙 §5-2 — 저장 방식 단계). 답을 기다리는 사이 서비스를 바꿨으면 그 답은 지금 서비스의 키 상태에 달지 않는다(stillPreset).
```
바꾼 뒤:
```js
//   · 키 저장/삭제는 설정 적용과 별개로 즉시(PUT/DELETE /api/llm/api-key — 삭제는 패널 안 창 deleteKeyDialog로 먼저 묻는다). 폼에는 키가
//     남지 않는다([설정 적용] 때 함께 저장하는 방식은 스펙 §5-2 — 저장 방식 단계). 답을 기다리는 사이 서비스를 바꿨으면 그 답은 지금 서비스의
//     키 상태에 달지 않는다(stillPreset).
```

api_view.js — import 줄:

바꾸기 전:
```js
import { api } from "../../api.js";
```
바꾼 뒤:
```js
import { api } from "../../api.js";
import { confirmDialog } from "../../dialog.js";
```

api_view.js — `deleteKey`:

바꾸기 전:
```js
/** [삭제] — confirm 뒤 DELETE /api/llm/api-key로 현재 프리셋의 저장 키를 지운다. 기다리는 사이 서비스를 바꿨으면 지금 서비스의 키 상태는
 *  건드리지 않는다(stillPreset — [키 저장]과 같은 규칙). */
async function deleteKey() {
  const preset = document.getElementById("api-preset").value;
  if (!window.confirm(t("{0} 서비스의 저장된 API 키를 삭제할까요?", presetName(preset)))) return;
```
바꾼 뒤:
```js
/** [삭제] — 창으로 물은 뒤 DELETE /api/llm/api-key로 현재 프리셋의 저장 키를 지운다. 기다리는 사이 서비스를 바꿨으면 지금 서비스의 키 상태는
 *  건드리지 않는다(stillPreset — [키 저장]과 같은 규칙). 지워 [삭제]가 꺼지면 포커스는 키 칸으로(body로 떨어지지 않게). */
async function deleteKey() {
  const preset = document.getElementById("api-preset").value;
  const del = document.getElementById("api-key-delete");
  if (!(await confirmDialog(deleteKeyDialog(preset)))) return;
  // 창이 열린 동안 바뀌는 것 없음 — 서비스 고르기는 창이 막는다(바탕 inert). 답을 기다리는 사이 바꾼 서비스는 아래 stillPreset이 본다
  const hadFocus = document.activeElement === del;
```

api_view.js — `deleteKeyDialog`:

바꾸기 전:
```js
  } catch (err) { log(t("API 키를 지우지 못했습니다: {0}", tErr(err)), "log-error"); }
```
바꾼 뒤:
```js
  } catch (err) { log(t("API 키를 지우지 못했습니다: {0}", tErr(err)), "log-error"); }
  if (hadFocus && del.disabled) document.getElementById("api-key").focus();
}

/** [삭제] 창 — 지워지는 것(이 서비스의 저장된 키)과 되돌릴 수 없다는 것, 외부 서비스로 대화하는 중이면 키를 다시 넣을 때까지 대화가 멈춘다는 것. */
function deleteKeyDialog(preset) {
  return {
    title: t("{0} API 키를 지울까요?", presetName(preset)),
    items: [t("저장된 키를 지웁니다 — 되돌릴 수 없고, 다시 쓰려면 키를 다시 넣어야 합니다."),
            t("외부 서비스로 대화하는 중이면 키를 다시 넣을 때까지 대화할 수 없습니다.")],
    confirm: t("삭제"),
    danger: true,
  };
```


- [ ] **Step 5: `tabs/llm/model_select.js` — [합친 모델 삭제] 확인(새), 숨는 버튼의 포커스**

model_select.js — 머리 주석:

바꾸기 전:
```js
//     레이어 분할은 합친 모델을 쓰지 않으므로 낡거나 손상된 합친 모델에도 다시 만들라고 하지 않고 [합친 모델 삭제]로 지우는 길만 보인다.
```
바꾼 뒤:
```js
//     레이어 분할은 합친 모델을 쓰지 않으므로 낡거나 손상된 합친 모델에도 다시 만들라고 하지 않고 [합친 모델 삭제]로 지우는 길만 보인다.
//     [합친 모델 삭제]는 패널 안 창(dialog.js)으로 먼저 묻는다 — 수 GB 파일이고 다시 만드는 데 10분 안팎이다(스펙 2026-10-13 control-panel-ui
//     §5-3). 포커스를 든 버튼이 숨으면 보이는 짝 버튼(없으면 카드 제목)으로 옮긴다.
```

model_select.js — import 줄:

바꾸기 전:
```js
import { api } from "../../api.js";
```
바꾼 뒤:
```js
import { api } from "../../api.js";
import { confirmDialog } from "../../dialog.js";
```

model_select.js — `renderMerge` — 포커스를 든 버튼 기억:

바꾸기 전:
```js
  status.textContent = text;
```
바꾼 뒤:
```js
  status.textContent = text;
  const had = [start, cancel, del].find((b) => b === document.activeElement);
```

model_select.js — `renderMerge` — 숨은 버튼의 포커스:

바꾸기 전:
```js
  del.hidden = !showDelete;
```
바꾼 뒤:
```js
  del.hidden = !showDelete;
  // 포커스를 든 버튼이 숨었으면(지운 뒤 [합친 모델 삭제] 등) 보이는 짝 버튼, 없으면 이 카드의 제목으로 — body로 떨어지지 않게
  if (had && had.hidden) {
    const next = [start, cancel, del].find((b) => !b.hidden);
    const title = row.closest(".card") ? row.closest(".card").querySelector("h3") : null;
    if (next) next.focus();
    else if (title) {
      title.setAttribute("tabindex", "-1");
      title.focus();
    }
  }
```

model_select.js — `deleteMerged` — 창과 다시 보기:

바꾸기 전:
```js
/** [합친 모델 삭제] — POST /api/llm/lora-merge/delete 뒤 상태 재조회. */
async function deleteMerged() {
  const q = mergeQuery();
  if (!q) return;
```
바꾼 뒤:
```js
/** [합친 모델 삭제] — 창으로 물은 뒤(스펙 §5-3 — 수 GB, 다시 만드는 데 10분 안팎) POST /api/llm/lora-merge/delete, 그 뒤 상태 재조회. */
async function deleteMerged() {
  const q = mergeQuery();
  if (!q) return;
  const del = document.getElementById("llm-lora-merge-delete");
  if (!(await confirmDialog(deleteMergedDialog()))) return;
  // 창이 열린 동안 합치기가 시작됐거나(ws lora_merge — [합친 모델 삭제]가 숨는다) 고른 모델·말투가 바뀌었으면 지우지 않는다
  if (del.hidden || JSON.stringify(mergeQuery()) !== JSON.stringify(q)) {
    log(t("묻는 사이 합친 모델 상태가 바뀌어 지우지 않았습니다 — 줄을 확인한 뒤 다시 누르세요"), "log-warning");
    return;
  }
```

model_select.js — `onMergeEvent` 위에 새 `deleteMergedDialog`:

바꾸기 전:
```js
    log(t("[LoRA 합치기] 삭제 실패: {0}", tErr(err)), "log-error");
  }
  refreshMergeStatus();
}

/** ws "lora_merge" — 이 선택의 잡이면 진행률을 그리고, 끝났으면(running=false) 파일 상태를 다시 읽는다. */
```
바꾼 뒤:
```js
    log(t("[LoRA 합치기] 삭제 실패: {0}", tErr(err)), "log-error");
  }
  refreshMergeStatus();
}

/** [합친 모델 삭제] 창 — 지워지는 것(지금 고른 대화 모델과 캐릭터 말투(LoRA)로 만든 합친 모델 파일 — 크기를 알면 크기도), 남는 것(원래 두 파일),
 *  되돌릴 수 없고 다시 만드는 데 걸리는 시간(27B 기준 10분 안팎 — 줄 풍선 MERGE_TITLE과 같은 기준). */
function deleteMergedDialog() {
  const size = mergeData && mergeData.state === "ok" && mergeData.size_text ? String(mergeData.size_text) : "";
  return {
    title: t("합친 모델을 지울까요?"),
    items: [size ? t("지워지는 것: 지금 고른 대화 모델과 캐릭터 말투(LoRA)로 만든 합친 모델 파일({0})", size)
              : t("지워지는 것: 지금 고른 대화 모델과 캐릭터 말투(LoRA)로 만든 합친 모델 파일"),
            t("원래 대화 모델과 캐릭터 말투(LoRA) 파일은 그대로 남습니다."),
            t("되돌릴 수 없습니다 — 다시 쓰려면 [합친 모델 만들기]로 다시 만들어야 하고, 27B 모델 기준 10분 안팎 걸립니다.")],
    confirm: t("삭제"),
    danger: true,
  };
}

/** ws "lora_merge" — 이 선택의 잡이면 진행률을 그리고, 끝났으면(running=false) 파일 상태를 다시 읽는다. */
```


- [ ] **Step 6: `tabs/llm.js` — 합친 모델 줄이 숨을 때 포커스**

llm.js — `updateBackendControls`:

바꾸기 전:
```js
  if (mergeWrap) mergeWrap.hidden = split.value !== "tensor" && !hasMerged;
```
바꾼 뒤:
```js
  if (mergeWrap) {
    const had = mergeWrap.contains(document.activeElement);
    mergeWrap.hidden = split.value !== "tensor" && !hasMerged;
    // 합친 모델을 지워 줄이 숨으면(레이어 분할) 포커스를 분할 방식 칸으로(잠겨 있으면 카드 제목) — body로 떨어지지 않게
    if (had && mergeWrap.hidden) {
      const title = mergeWrap.closest(".card") ? mergeWrap.closest(".card").querySelector("h3") : null;
      if (!split.disabled) split.focus();
      else if (title) {
        title.setAttribute("tabindex", "-1");
        title.focus();
      }
    }
  }
```


- [ ] **Step 7: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_6_task3.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "[설정 적용]을 눌러야 반영되고, 그 전에는 [원래대로]나 [변경 취소]로 되돌릴 수 있습니다.",
    "ctx": "",
    "en": "It takes effect only after [Apply settings]; until then you can undo it with [Restore] or [Discard changes]."
  },
  {
    "ko": "[설정 적용]을 눌러야 반영됩니다.",
    "ctx": "",
    "en": "It takes effect only after [Apply settings]."
  },
  {
    "ko": "{0} API 키를 지울까요?",
    "ctx": "",
    "en": "Delete the {0} API key?"
  },
  {
    "ko": "되돌릴 수 없습니다 — 다시 쓰려면 [합친 모델 만들기]로 다시 만들어야 하고, 27B 모델 기준 10분 안팎 걸립니다.",
    "ctx": "",
    "en": "This can't be undone - to use it again you have to build it again with [Build merged model], which takes about 10 minutes for a 27B model."
  },
  {
    "ko": "목소리·감정 분석·음성 인식을 [저사양]을 누르기 전 설정으로 되돌립니다(기억된 값이 없으면 목소리·감정 분석은 그래픽카드, 음성 인식은 켜기).",
    "ctx": "",
    "en": "Voice, emotion analysis and speech recognition go back to the settings from before you clicked [Low spec] (if nothing was remembered: voice and emotion analysis on the graphics card, speech recognition on)."
  },
  {
    "ko": "목소리와 감정 분석을 CPU로 바꾸고 음성 인식을 끕니다(목소리가 꺼져 있으면 그대로) — 그래픽카드 메모리를 비웁니다.",
    "ctx": "",
    "en": "Voice and emotion analysis move to the CPU and speech recognition is turned off (the voice stays off if it is off) - this frees graphics memory."
  },
  {
    "ko": "묻는 사이 합친 모델 상태가 바뀌어 지우지 않았습니다 — 줄을 확인한 뒤 다시 누르세요",
    "ctx": "",
    "en": "The merged model changed while asking, so nothing was deleted - check its line and click again"
  },
  {
    "ko": "외부 서비스로 대화하는 중이면 키를 다시 넣을 때까지 대화할 수 없습니다.",
    "ctx": "",
    "en": "If you chat through the external service, chatting stops until you enter a key again."
  },
  {
    "ko": "원래 대화 모델과 캐릭터 말투(LoRA) 파일은 그대로 남습니다.",
    "ctx": "",
    "en": "The original chat model and character style (LoRA) files stay as they are."
  },
  {
    "ko": "원래대로 되돌리기",
    "ctx": "",
    "en": "Restore"
  },
  {
    "ko": "저사양 설정으로 바꿀까요?",
    "ctx": "",
    "en": "Switch to low-spec settings?"
  },
  {
    "ko": "저사양 전 설정으로 되돌릴까요?",
    "ctx": "",
    "en": "Go back to the settings from before low spec?"
  },
  {
    "ko": "저사양으로 바꾸기",
    "ctx": "",
    "en": "Switch to low spec"
  },
  {
    "ko": "저장된 키를 지웁니다 — 되돌릴 수 없고, 다시 쓰려면 키를 다시 넣어야 합니다.",
    "ctx": "",
    "en": "The saved key is deleted - this can't be undone, and you have to enter the key again to use it."
  },
  {
    "ko": "지워지는 것: 지금 고른 대화 모델과 캐릭터 말투(LoRA)로 만든 합친 모델 파일",
    "ctx": "",
    "en": "Deleted: the merged model file built from the chosen chat model and character style (LoRA)"
  },
  {
    "ko": "지워지는 것: 지금 고른 대화 모델과 캐릭터 말투(LoRA)로 만든 합친 모델 파일({0})",
    "ctx": "",
    "en": "Deleted: the merged model file built from the chosen chat model and character style (LoRA) ({0})"
  },
  {
    "ko": "합친 모델을 지울까요?",
    "ctx": "",
    "en": "Delete the merged model?"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 예전 확인 창 문장 3개를 지운다(− 3).

- [ ] **Step 8: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `180 passed`(웹 계약 169·문구 게이트 11)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검: Node 문법 검사 — `tabs/llm/provider_mode.js`·`tabs/llm/api_view.js`·`tabs/llm/model_select.js`·`tabs/llm.js`.

- [ ] **Step 9: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/llm/provider_mode.js OpenMascotAI_Server/Ui/web/js/tabs/llm/api_view.js OpenMascotAI_Server/Ui/web/js/tabs/llm/model_select.js OpenMascotAI_Server/Ui/web/js/tabs/llm.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 대화 모델 탭의 확인을 패널 안 창으로 — [저사양]·[원래대로](바뀌는 것·되돌리는 길), API 키 [삭제](빨강 — 지운 뒤 포커스는 키 칸), 새 확인 [합친 모델 삭제](스펙 §5-3 — 지워지는 파일과 크기·남는 것·다시 만드는 데 10분 안팎, 창이 열린 동안 합치기가 시작되면 지우지 않음, 숨는 버튼의 포커스는 짝 버튼·분할 방식 칸·카드 제목)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 4: 캐릭터·기억 탭 — 컨셉 덮기, 프로필 저장·덮어쓰기·불러오기·다시 시작·삭제, 대화 이름 바꾸기(입력 창)·대화와 기억 삭제·초기화 두 버튼

- 캐릭터 탭 `conceptDialog`(컨셉 글이 비어 있지 않을 때 [컨셉 만들기] — "캐릭터 컨셉 글을 새로 만들까요?", 지금 글이 새 글로 바뀌고 [이전 글로 되돌리기]로 한 번 되돌릴 수 있다, 외부 서비스면 그 요금 줄(안내 줄 `API_NOTE`와 같은 글), [새로 만들기] — 되돌릴 수 있어 빨강이 아니다). 창이 열린 동안 서버가 켜지면(로컬 모드 — 상태 프레임) [컨셉 만들기]가 꺼지고 그 까닭 줄과 [서버 잠시 멈추기]가 이미 보인다 — 만들지 않고, 닫은 뒤 포커스는 [서버 잠시 멈추기](`fallback`).
- 프로필(`tabs/character/profiles.js` — 요청이 도는 동안(창이 열린 동안 포함) busy라 목록을 다시 읽지 않아 목록은 다시 볼 것이 없다, 다른 창이 지운 프로필은 서버 사유가 결과. 불러온 뒤 다시 시작 창만 답을 받은 뒤 서버를 다시 본다 — Task 2의 저장 뒤 다시 시작 창과 같게, 상태 프레임(ws `status`)의 마지막 값으로 그사이 이미 다시 시작 중이면 "서버가 이미 다시 시작하는 중입니다 — 끝나면 불러온 설정이 반영됩니다", 꺼졌으면 "묻는 사이 서버가 꺼졌습니다 — 다음에 켤 때 불러온 설정이 반영됩니다"를 새로 읽은 뒤 알림에 두고 다시 시작을 보내지 않는다(다시 시작은 꺼진 서버도 켠다 — 그사이 끈 서버를 되살리지 않게)): `saveAppliedDialog`("지금 적용된 설정으로 저장할까요?" — 고친 내용은 들어가지 않는다, 넣으려면 [취소] 뒤 먼저 [설정 적용])·`overwriteDialog`("'여행' 프로필을 덮어쓸까요?" — 빨강, 예전에는 서버의 질문 꼴 사유 "… 이미 있습니다 — 덮어쓸까요?"를 그대로 창에 썼다)·`loadDialog`("'여행' 프로필을 불러올까요?" — 빨강: 캐릭터 몫 설정이 바뀌고 바로 저장된다, 지금 값을 남기려면 먼저 [프로필로 저장] — 아니면 되돌릴 수 없다, 적용하지 않은 설정 변경이 있으면 "페이지를 새로 읽으므로 [설정 적용]을 누르지 않은 설정 변경도 사라집니다")·`loadRestartDialog`(main.js 저장 뒤 다시 시작 창과 같은 제목·버튼 [지금 다시 시작]·[나중에 하기])·`deleteProfileDialog`(빨강 — 이 프로필만, 지금 설정은 그대로, 되돌릴 수 없음).
- 기억 탭(`tabs/memory.js`): 대화 [이름 바꾸기]는 입력 창 `renameDialog`("대화 이름 바꾸기" — 이름표 "새 이름(1~40자)", 칸은 원제목(제목 없는 대화는 빈 칸 — 자동 제목을 막지 않게)·`maxlength` 40이라 더 길게 넣을 수 없다 — 예전 "대화 이름은 40자까지 …" 알림은 없앤다). `deleteSessionDialog`(빨강 — "지워지는 것: 이 대화의 기록과 이 대화에서 뽑아낸 기억", 지금 대화면 "지우면 캐릭터 앱의 다음 말부터 가장 최근 대화(없으면 새 대화)로 이어집니다"(서버 `_ensure_current_session`), 되돌릴 수 없음)·`deleteFactDialog`(빨강 — 지워지는 기억 내용은 사용자 데이터 줄)·`clearExtractedDialog`(빨강 — "남는 것: 직접 적거나 고친 기억과 '직접 남기는 기억' 글")·`clearUserDialog`→`clearUserFinalDialog`(두 번 — [계속하기] → "정말 지울까요?" [모두 지우기]). 이 탭의 배경 다시 읽기(탭 열기·데이터 탭의 대화 기록 지우기)는 busy를 잡지 않으므로 창이 열린 동안 목록이 바뀔 수 있다 — 답을 받은 뒤 그 대화·기억이 아직 목록에 있는지(직접 적은 기억은 아직 있는지) 다시 보고, 없으면 그 카드 결과 줄에 "그 대화는 이미 목록에 없습니다 — 지우지 않았습니다" 꼴로 알리고 그만둔다. 표를 다시 그렸어도 창은 연 버튼과 같은 행·같은 동작으로 포커스를 돌려준다(Task 1).

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/character.js` (머리 주석·import, [컨셉 만들기] 처리, 새 `conceptDialog`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js` (머리 주석·import, 저장·불러오기·삭제, 새 창 글 다섯)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/memory.js` (머리 주석·import, 이름 바꾸기·대화 삭제·기억 삭제·초기화 두 버튼, 새 창 글 여섯 — 끝 셋은 파일 끝에 덧붙인다)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` — 컨셉·프로필·기억 탭 계약을 새 창으로 고치고(Edit 도구, 위에서 아래 순서), 끝에 Task 4 계약을 덧붙인다:

test_web_ui_static.py — `test_memory_tab_contract`:

바꾸기 전:
```python
                   'prompt(t("새 이름(1~{0}자)", TITLE_MAX), raw)', "next === null", "현재 대화의 경계",
```
바꾼 뒤:
```python
                   "await promptDialog(renameDialog(raw))", "next === null", "현재 대화의 경계",
```

test_web_ui_static.py — `test_concept_generation_asks_before_overwriting_and_can_undo_once`:

바꾸기 전:
```python
    assert "concept.value.trim() && !window.confirm(" in handler
    assert handler.index("window.confirm(") < handler.index('"/api/character/generate"')
```
바꾼 뒤:
```python
    assert "if (concept.value.trim()) {" in handler and "await confirmDialog(conceptDialog(stopBtn))" in handler
    assert handler.index("await confirmDialog(") < handler.index('"/api/character/generate"')
```

test_web_ui_static.py — `test_w3_character_profiles_save_load_and_delete`:

바꾸기 전:
```python
    assert load.index("window.confirm(") < load.index('"/api/character-profiles/load"')
    assert "out.restart_required && out.running" in load
    assert load.index('"/api/server/restart"') < load.index("reloadPage(")
    delete = _fn_body(pf, "async function deleteProfile(")
    assert delete.index("window.confirm(") < delete.index("api.del(")
```
바꾼 뒤:
```python
    assert load.index("await confirmDialog(loadDialog(name))") < load.index('"/api/character-profiles/load"')
    assert "out.restart_required && out.running" in load
    assert load.index('"/api/server/restart"') < load.index("reloadPage(")
    delete = _fn_body(pf, "async function deleteProfile(")
    assert delete.index("await confirmDialog(deleteProfileDialog(name))") < delete.index("api.del(")
```

test_web_ui_static.py — `test_memory_tab_results_focus_and_late_answers`:

바꾸기 전:
```python
    것이 없다), 대화·기억 삭제와 초기화 두 버튼의 확인 창은 그대로(패널 안 창은 다음 단계) — 제목 없는 대화는 "이 대화를 지울까요?"("'새 대화'
    대화를 …"가 아니다). 대화 이름이 너무 길면 보내기 전에 알린다."""
```
바꾼 뒤:
```python
    것이 없다), 대화·기억 삭제와 초기화 두 버튼은 패널 안 창으로 묻는다(계획 6) — 제목 없는 대화는 "이 대화를 지울까요?"("'새 대화'
    대화를 …"가 아니다). 대화 이름은 입력 창의 칸이 글자 수 상한을 지킨다(maxlength — 예전에는 보내기 전에 알렸다)."""
```

test_web_ui_static.py — `test_memory_tab_results_focus_and_late_answers`:

바꾸기 전:
```python
        assert body.index("confirm(") < body.index(call), f"{fn}: 확인 뒤에 지운다"
    for fn in ("function onDeleteSession(", "function onSwitchSession("):
        assert "const own = ownTitle(s);" in _fn_body(mem, fn) and "sessionTitle(" not in _fn_body(mem, fn), \
            f"{fn}: 문장에는 붙은 제목만 — 표시용 '새 대화'를 넣으면 \"'새 대화' 대화를 …\"가 된다"
    assert 't("이 대화를 지울까요?")' in _fn_body(mem, "function onDeleteSession(")
    assert 't("고른 대화를 이어서 합니다 — 캐릭터 앱의 다음 말부터 이 대화로 이어집니다")' in _fn_body(mem, "function onSwitchSession(")
    user = _fn_body(mem, "function onClearUser(")
    assert user.count("confirm(") == 2 and 'say("clear", t("직접 적은 기억이 없습니다"), "log-warning");' in user
    rename = _fn_body(mem, "function onRenameSession(")
    assert 'prompt(t("새 이름(1~{0}자)", TITLE_MAX), raw)' in rename
    assert rename.index("cleaned.length > TITLE_MAX") < rename.index("api.put("), "너무 긴 이름은 보내기 전에 알린다"
```
바꾼 뒤:
```python
        assert body.index("await confirmDialog(") < body.index(call), f"{fn}: 확인 뒤에 지운다"
    for fn in ("function deleteSessionDialog(", "function onSwitchSession("):
        assert "const own = ownTitle(s);" in _fn_body(mem, fn) and "sessionTitle(" not in _fn_body(mem, fn), \
            f"{fn}: 문장에는 붙은 제목만 — 표시용 '새 대화'를 넣으면 \"'새 대화' 대화를 …\"가 된다"
    assert 't("이 대화를 지울까요?")' in _fn_body(mem, "function deleteSessionDialog(")
    assert 't("고른 대화를 이어서 합니다 — 캐릭터 앱의 다음 말부터 이 대화로 이어집니다")' in _fn_body(mem, "function onSwitchSession(")
    user = _fn_body(mem, "function onClearUser(")
    assert user.count("await confirmDialog(") == 2 and 'say("clear", t("직접 적은 기억이 없습니다"), "log-warning");' in user
    rename = _fn_body(mem, "function onRenameSession(")
    assert "await promptDialog(renameDialog(raw))" in rename
    assert "maxLength: TITLE_MAX" in _fn_body(mem, "function renameDialog("), "글자 수 상한은 입력 칸이 지킨다"
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_character_and_memory_dialogs_say_what_goes_and_recheck():
    """계획 6 Task 4 — 캐릭터 탭(컨셉 덮기·프로필 저장·같은 이름 덮어쓰기·불러오기·불러온 뒤 다시 시작·프로필 삭제)과 기억 탭(대화 이름 바꾸기 —
    입력 창·대화 삭제·기억 삭제·초기화 두 버튼)은 패널 안 창이다. 지우거나 덮는 창은 빨강·지워지는 것과 남는 것·되돌릴 수 없음, 기억 내용은
    사용자 데이터(data-user-text). 기억 탭은 배경 다시 읽기가 busy를 잡지 않아 창이 열린 동안 목록이 바뀔 수 있다 — 답을 받은 뒤 그 대화·기억이
    아직 목록에 있는지 다시 보고 없으면 그 카드 결과 줄에 알리고 그만둔다. 컨셉 덮기는 창이 열린 동안 서버가 켜져 [컨셉 만들기]가 꺼지면 만들지
    않는다(까닭 줄은 이미 보인다). 프로필을 불러온 뒤 다시 시작은 창이 열린 동안 서버가 꺼졌거나 이미 다시 시작 중이면 보내지 않는다(main.js
    offerRestart와 같다 — 상태 프레임으로 다시 본다)."""
    ch = _read("tabs/character.js")
    assert 'import { confirmDialog } from "../dialog.js";' in ch and "window.confirm(" not in ch
    start = ch.index('btn.addEventListener("click", async () => {')
    handler = ch[start:ch.index("\n  });", start)]
    order = ["await confirmDialog(conceptDialog(stopBtn))", "if (generating || btn.disabled) return;\n    }", "generating = true;"]
    assert [handler.index(x) for x in order] == sorted(handler.index(x) for x in order)
    concept = _fn_body(ch, "function conceptDialog(")
    assert 'title: t("캐릭터 컨셉 글을 새로 만들까요?")' in concept and "apiMode && t(API_NOTE)" in concept and "danger" not in concept
    pf = _read("tabs/character/profiles.js")
    assert 'import { confirmDialog } from "../../dialog.js";' in pf and "window.confirm(" not in pf and "confirm(tErr(" not in pf
    for fn, title, verb, danger in (("saveAppliedDialog", "지금 적용된 설정으로 저장할까요?", "적용된 설정으로 저장", False),
                                    ("overwriteDialog", "'{0}' 프로필을 덮어쓸까요?", "덮어쓰기", True),
                                    ("loadDialog", "'{0}' 프로필을 불러올까요?", "불러오기", True),
                                    ("loadRestartDialog", "서버를 지금 다시 시작할까요?", "지금 다시 시작", False),
                                    ("deleteProfileDialog", "'{0}' 프로필을 지울까요?", "삭제", True)):
        body = _fn_body(pf, f"function {fn}(")
        assert f'title: t("{title}"' in body and f'confirm: t("{verb}")' in body, fn
        assert ("danger: true" in body) == danger, f"{fn}: 덮거나 지우는 창만 빨강"
    assert 'dirty.isDirty() && t("페이지를 새로 읽으므로 [설정 적용]을 누르지 않은 설정 변경도 사라집니다.")' in _fn_body(pf, "function loadDialog(")
    load = _fn_body(pf, "async function loadProfile(")
    order = ["await confirmDialog(loadRestartDialog())", 'svc && svc.overall === "restarting"', "svc && !svc.running",
             'api.post("/api/server/restart")']
    assert [load.index(x) for x in order] == sorted(load.index(x) for x in order), "불러온 뒤 다시 시작 — 묻고, 서버를 다시 보고, 보낸다"
    assert 'import { on } from "../../ws.js";' in pf and 'on("status", (s) => { svc = ' in _fn_body(pf, "export function init(")
    for fn in ("async function saveProfile(", "async function loadProfile(", "async function deleteProfile("):
        assert "// 창이 열린 동안" in _fn_body(pf, fn), f"{fn}: 다시 볼 것이 없는 까닭(busy가 목록 다시 읽기를 막는다)"
    mem = _read("tabs/memory.js")
    assert 'import { confirmDialog, promptDialog } from "../dialog.js";' in mem
    for gone in ("confirm(t(", "confirm((", "prompt(t(", "cleaned.length > TITLE_MAX"):
        assert gone not in mem, f"memory.js: {gone} 남음"
    rename = _fn_body(mem, "function onRenameSession(")
    order = ["await promptDialog(renameDialog(raw))", "if (next === null) return;", "if (!sessions.some((x) => x.id === s.id)) {",
             "withBusy(button"]
    assert [rename.index(x) for x in order] == sorted(rename.index(x) for x in order)
    assert "async function onRenameSession(" in mem
    for fn, check, line in (("function onDeleteSession(", "if (!sessions.some((x) => x.id === s.id)) {", "그 대화는 이미 목록에 없습니다 — 지우지 않았습니다"),
                            ("function onDelete(", "if (!facts.some((x) => x.id === f.id)) {", "그 기억은 이미 목록에 없습니다 — 지우지 않았습니다")):
        body = _fn_body(mem, fn)
        assert body.index("await confirmDialog(") < body.index(check) < body.index("api.del("), f"{fn}: 묻고, 다시 보고, 지운다"
        assert line in body
    user = _fn_body(mem, "function onClearUser(")
    assert user.index("await confirmDialog(clearUserFinalDialog())") < user.index('if (!facts.some((f) => f.origin === "user")) {') \
        < user.index('clearScope({ scope: "user" })')
    fact = _fn_body(mem, "function deleteFactDialog(")
    assert '{ label: t("지워지는 기억:"), text: f.content, user: true }' in fact and "danger: true" in fact, "기억 내용은 사용자 데이터"
    session = _fn_body(mem, "function deleteSessionDialog(")
    assert "s.id === currentSessionId && t(" in session and "danger: true" in session
    for fn in ("clearExtractedDialog", "clearUserDialog", "clearUserFinalDialog"):
        assert "danger: true" in _fn_body(mem, f"function {fn}("), fn
    assert 'confirm: t("계속하기")' in _fn_body(mem, "function clearUserDialog(") and 'confirm: t("모두 지우기")' in _fn_body(mem, "function clearUserFinalDialog(")
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: FAIL — `5 failed, 165 passed` — `test_memory_tab_contract`·`test_concept_generation_asks_before_overwriting_and_can_undo_once`·`test_w3_character_profiles_save_load_and_delete`·`test_memory_tab_results_focus_and_late_answers`(아직 `confirm`·`prompt`)·`test_character_and_memory_dialogs_say_what_goes_and_recheck`.

- [ ] **Step 3: `tabs/character.js` — 컨셉 덮기 창**

character.js — 머리 주석:

바꾸기 전:
```js
//   · 컨셉 칸이 비어 있지 않으면 덮기 전에 묻고, 생성 뒤에는 [이전 글로 되돌리기]로 한 번 되돌릴 수 있다(보고서 U13)
```
바꾼 뒤:
```js
//   · 컨셉 칸이 비어 있지 않으면 덮기 전에 패널 안 창으로 묻고(conceptDialog — 창이 열린 동안 서버가 켜져 막히면 만들지 않는다), 생성 뒤에는
//     [이전 글로 되돌리기]로 한 번 되돌릴 수 있다(보고서 U13)
```

character.js — import 줄:

바꾸기 전:
```js
import { cleanStop, serverBusy } from "../service_state.js";
```
바꾼 뒤:
```js
import { cleanStop, serverBusy } from "../service_state.js";
import { confirmDialog } from "../dialog.js";
```

character.js — [컨셉 만들기] 처리(`init` 안) — 창과 다시 보기:

바꾸기 전:
```js
    if (concept.value.trim() && !window.confirm(t("지금 '캐릭터 컨셉' 글을 새로 만든 글로 바꿉니다.") + "\n"
        + t("만든 뒤 [이전 글로 되돌리기]로 한 번 되돌릴 수 있습니다.") + "\n" + t("계속할까요?"))) return;
```
바꾼 뒤:
```js
    if (concept.value.trim()) {
      if (!(await confirmDialog(conceptDialog(stopBtn)))) return;
      // 창이 열린 동안 서버가 켜지면(로컬 모드 — 상태 프레임) [컨셉 만들기]가 꺼지고 그 까닭 줄과 [서버 잠시 멈추기]가 이미 보인다 — 만들지 않는다
      if (generating || btn.disabled) return;
    }
```

character.js — `collectProfile` 위에 새 `conceptDialog`:

바꾸기 전:
```js
}

/** 컨셉 재료 입력 10칸을 CHARACTER_PROFILE JSON 객체로 모은다. */
```
바꾼 뒤:
```js
}

/** [컨셉 만들기] 창(컨셉 글이 비어 있지 않을 때) — 지금 글이 새 글로 바뀌고 [이전 글로 되돌리기]로 한 번 되돌릴 수 있다는 것, 외부 서비스로
 *  만들면 그 요금(안내 줄 API_NOTE와 같은 글). 창이 열린 동안 서버가 켜져 [컨셉 만들기]가 꺼지면 닫은 뒤 포커스는 [서버 잠시 멈추기](stopBtn —
 *  막혔을 때 보이는 다음 할 일, refreshGate와 같은 자리). */
function conceptDialog(stopBtn) {
  return {
    title: t("캐릭터 컨셉 글을 새로 만들까요?"),
    items: [t("지금 '캐릭터 컨셉' 글을 새로 만든 글로 바꿉니다."), t("만든 뒤 [이전 글로 되돌리기]로 한 번 되돌릴 수 있습니다."),
            apiMode && t(API_NOTE)],
    confirm: t("새로 만들기"),
    fallback: stopBtn,
  };
}

/** 컨셉 재료 입력 10칸을 CHARACTER_PROFILE JSON 객체로 모은다. */
```


- [ ] **Step 4: `tabs/character/profiles.js` — 프로필 창 다섯과 불러온 뒤 다시 시작의 다시 보기**

Edit 도구, 위에서 아래 순서:

profiles.js — 머리 주석:

바꾸기 전:
```js
//   · 확인 창은 아직 브라우저 기본 창이다(패널 안 창은 다음 단계 — 스펙 §5-1) — 글만 용어 사전대로.
```
바꾼 뒤:
```js
//   · 확인은 패널 안 창(dialog.js — 창 글은 이 파일의 …Dialog 함수). 요청이 도는 동안(busy — 창이 열린 동안 포함) 목록을 다시 읽지 않아
//     창이 묻는 프로필이 그사이 바뀌지 않는다 — 다른 창이 지운 프로필은 서버의 사유가 결과다. 불러온 뒤 다시 시작 창은 답을 받은 뒤
//     상태 프레임(ws status)으로 서버를 다시 본다 — 그사이 꺼졌거나 이미 다시 시작 중이면 보내지 않는다(main.js offerRestart와 같다).
```

profiles.js — import 줄(dialog.js):

바꾸기 전:
```js
import { setBusy } from "../../busy.js";
```
바꾼 뒤:
```js
import { setBusy } from "../../busy.js";
import { confirmDialog } from "../../dialog.js";
```

profiles.js — import 줄(ws.js):

바꾸기 전:
```js
import { rememberFocus, restoreFocus } from "../../row_focus.js";
```
바꾼 뒤:
```js
import { rememberFocus, restoreFocus } from "../../row_focus.js";
import { on } from "../../ws.js";
```

profiles.js — 모듈 상태 — 새 `svc`(마지막 상태 프레임):

바꾸기 전:
```js
let listSig = null;          // 마지막으로 그린 목록의 서명 — 같으면 다시 그리지 않는다(포커스·화면 낭독 위치를 지킨다)
```
바꾼 뒤:
```js
let listSig = null;          // 마지막으로 그린 목록의 서명 — 같으면 다시 그리지 않는다(포커스·화면 낭독 위치를 지킨다)
let svc = null;              // 마지막 상태 프레임의 서버(running·overall — ws status) — 불러온 뒤 다시 시작 창이 열린 동안 바뀌었는지 본다(모르면 null)
```

profiles.js — `init` — 상태 프레임 받기:

바꾸기 전:
```js
  });
  refresh();
```
바꾼 뒤:
```js
  });
  // 불러온 뒤 다시 시작 창의 답을 받은 뒤 서버를 다시 본다(loadProfile) — 이 카드는 상태를 그리지 않고 마지막 값만 둔다
  on("status", (s) => { svc = { running: Boolean(s.running), overall: s.overall || "stopped" }; });
  refresh();
```

profiles.js — `saveProfile` — 적용하지 않은 변경 창:

바꾸기 전:
```js
  if (pending.length && !window.confirm(
    t("캐릭터 탭이나 캐릭터 목소리에 적용하지 않은 변경이 있습니다 — 프로필에는 지금 적용된 설정이 저장됩니다.") + "\n"
    + t("고친 내용까지 넣으려면 먼저 [설정 적용]을 누르세요.") + "\n" + t("그래도 지금 적용된 설정으로 저장할까요?"))) return;
```
바꾼 뒤:
```js
  if (pending.length) {
    if (!(await confirmDialog(saveAppliedDialog()))) return;
    // 창이 열린 동안 바뀌는 것 없음 — 칸은 창이 막고(바탕 inert) 목록 다시 읽기는 busy가 막는다
  }
```

profiles.js — `saveProfile` — 같은 이름 덮어쓰기 창:

바꾸기 전:
```js
      // 서버 사유가 곧 질문이다("'이름' 프로필이 이미 있습니다 — 덮어쓸까요?")
      if (!window.confirm(tErr(err))) return;
```
바꾼 뒤:
```js
      // 같은 이름의 프로필이 있다(서버 사유는 질문 꼴 — 창은 덮어쓰면 무엇이 바뀌는지를 말한다)
      if (!(await confirmDialog(overwriteDialog(name)))) return;
      // 창이 열린 동안 바뀌는 것 없음 — 그사이 다른 창이 그 프로필을 지웠어도 덮어쓰기 요청은 같은 이름으로 새로 저장한다
```

profiles.js — `warningTexts` 위에 새 창 글 다섯(`saveAppliedDialog`·`overwriteDialog`·`loadDialog`·`loadRestartDialog`·`deleteProfileDialog`):

바꾸기 전:
```js
}

/** 응답의 경고 목록 → 번역된 글 목록(warnings_i18n이 있으면 템플릿으로, 없으면 원문). */
```
바꾼 뒤:
```js
}

/** [프로필로 저장] 창(프로필 몫에 적용하지 않은 변경이 있을 때) — 저장되는 것은 지금 적용된 설정이고 고친 내용은 들어가지 않는다는 것,
 *  넣는 길([취소] 뒤 [설정 적용]). */
function saveAppliedDialog() {
  return {
    title: t("지금 적용된 설정으로 저장할까요?"),
    items: [t("캐릭터 탭이나 캐릭터 목소리에 적용하지 않은 변경이 있습니다 — 프로필에는 지금 적용된 설정이 저장되고, 고친 내용은 들어가지 않습니다."),
            t("고친 내용까지 넣으려면 [취소]를 누르고 먼저 [설정 적용]을 누르세요.")],
    confirm: t("적용된 설정으로 저장"),
  };
}

/** 같은 이름 덮어쓰기 창(409 code "exists") — 그 프로필의 값이 지금 적용된 설정으로 바뀌고 되돌릴 수 없다. */
function overwriteDialog(name) {
  return {
    title: t("'{0}' 프로필을 덮어쓸까요?", name),
    items: [t("같은 이름의 프로필이 이미 있습니다 — 덮어쓰면 그 프로필의 값이 지금 적용된 설정으로 바뀝니다."),
            t("덮어쓴 프로필은 되돌릴 수 없습니다.")],
    confirm: t("덮어쓰기"),
    danger: true,
  };
}

/** [불러오기] 창 — 바뀌는 것(캐릭터 몫 설정 — 바로 저장된다), 지금 값을 남기는 길([프로필로 저장] 먼저 — 아니면 되돌릴 수 없다), 새로 읽기라
 *  사라지는 적용하지 않은 설정 변경(dirty가 아는 것). */
function loadDialog(name) {
  return {
    title: t("'{0}' 프로필을 불러올까요?", name),
    items: [t("캐릭터 이름·컨셉·컨셉 재료·내 이름·캐릭터 목소리·캐릭터 말투(LoRA)가 이 프로필 값으로 바뀌고 바로 저장됩니다."),
            t("지금 값을 남기려면 먼저 [프로필로 저장]으로 저장해 두세요 — 저장해 두지 않으면 되돌릴 수 없습니다."),
            dirty.isDirty() && t("페이지를 새로 읽으므로 [설정 적용]을 누르지 않은 설정 변경도 사라집니다.")],
    confirm: t("불러오기"),
    danger: true,
  };
}

/** 불러온 뒤 다시 시작 창(실행 중이고 다시 시작이 필요할 때) — main.js 저장 뒤 다시 시작 창과 같은 제목·버튼. */
function loadRestartDialog() {
  return {
    title: t("서버를 지금 다시 시작할까요?"),
    items: [t("프로필을 불러왔습니다 — 서버를 다시 시작해야 대화에 반영됩니다."), t("진행 중인 대화·음성이 끊깁니다."),
            t("나중에 홈에서 [다시 시작]을 눌러도 됩니다.")],
    confirm: t("지금 다시 시작"),
    cancel: t("나중에 하기"),
  };
}

/** [삭제] 창 — 지우는 것은 저장해 둔 이 프로필뿐(지금 설정은 그대로), 되돌릴 수 없다. */
function deleteProfileDialog(name) {
  return {
    title: t("'{0}' 프로필을 지울까요?", name),
    items: [t("저장해 둔 이 프로필만 지웁니다 — 지금 설정은 그대로입니다."), t("지운 프로필은 되돌릴 수 없습니다.")],
    confirm: t("삭제"),
    danger: true,
  };
}

/** 응답의 경고 목록 → 번역된 글 목록(warnings_i18n이 있으면 템플릿으로, 없으면 원문). */
```

profiles.js — `loadProfile` — 불러오기 창:

바꾸기 전:
```js
  const lines = [t("'{0}' 프로필을 불러옵니다.", name),
                 t("캐릭터 이름·컨셉·컨셉 재료·내 이름·캐릭터 목소리·캐릭터 말투(LoRA)가 이 프로필 값으로 바뀌고 바로 저장됩니다.")];
  if (dirty.isDirty()) lines.push(t("적용하지 않은 설정 변경은 사라집니다."));
  lines.push(t("계속할까요?"));
  if (!window.confirm(lines.join("\n"))) return;
```
바꾼 뒤:
```js
  if (!(await confirmDialog(loadDialog(name)))) return;
  // 창이 열린 동안 바뀌는 것 없음 — 목록 다시 읽기는 busy가 막고, 그사이 다른 창이 지운 프로필은 서버가 사유로 거절한다
```

profiles.js — `loadProfile` — 불러온 뒤 다시 시작 창과 다시 보기:

바꾸기 전:
```js
    if (window.confirm(t("프로필을 불러왔습니다. 서버를 다시 시작해야 대화에 반영됩니다.") + "\n" + t("지금 다시 시작할까요?"))) {
      try {
        await api.post("/api/server/restart");
        tail = t("서버를 다시 시작합니다");
      } catch (err) {
        notes.push(t("서버를 다시 시작하지 못했습니다 — {0}", reasonOf(err)));
```
바꾼 뒤:
```js
    if (await confirmDialog(loadRestartDialog())) {
      // 창이 열린 동안 다시 시작이 시작됐으면 그것이 반영하고, 서버가 꺼졌으면 다음에 켤 때 반영된다 — 다시 시작을 보내지 않는다(main.js offerRestart와 같다)
      if (svc && svc.overall === "restarting") {
        tail = t("서버가 이미 다시 시작하는 중입니다 — 끝나면 불러온 설정이 반영됩니다");
      } else if (svc && !svc.running) {
        tail = t("묻는 사이 서버가 꺼졌습니다 — 다음에 켤 때 불러온 설정이 반영됩니다");
      } else {
        try {
          await api.post("/api/server/restart");
          tail = t("서버를 다시 시작합니다");
        } catch (err) {
          notes.push(t("서버를 다시 시작하지 못했습니다 — {0}", reasonOf(err)));
        }
```

profiles.js — `deleteProfile` — 창:

바꾸기 전:
```js
/** 프로필을 지운다 — 확인 뒤 DELETE /api/character-profiles?name=. 지금 설정은 그대로다. */
async function deleteProfile(name) {
  if (!window.confirm(t("'{0}' 프로필을 지울까요? 지금 설정은 그대로입니다.", name))) return;
```
바꾼 뒤:
```js
/** 프로필을 지운다 — 창으로 물은 뒤 DELETE /api/character-profiles?name=. 지금 설정은 그대로다. */
async function deleteProfile(name) {
  if (!(await confirmDialog(deleteProfileDialog(name)))) return;
  // 창이 열린 동안 바뀌는 것 없음 — 목록 다시 읽기는 busy가 막고, 그사이 다른 창이 지웠으면 서버 사유가 결과다
```


- [ ] **Step 5: `tabs/memory.js` — 입력 창·삭제·초기화 창과 다시 보기**

Edit 도구, 위에서 아래 순서(마지막 블록은 파일 맨 끝에 덧붙인다):

memory.js — 머리 주석:

바꾸기 전:
```js
//     모두 지우기](확인 2번). 각각 그 범위만 지우고 '직접 남기는 기억'은 건드리지 않는다. 전체 삭제 경로는 없다. 확인 창은 아직 브라우저
//     기본 창이다(패널 안 창은 다음 단계 — 스펙 §5-1)
```
바꾼 뒤:
```js
//     모두 지우기](확인 2번). 각각 그 범위만 지우고 '직접 남기는 기억'은 건드리지 않는다. 전체 삭제 경로는 없다. 확인·이름 바꾸기는 패널 안
//     창(dialog.js — 창 글은 이 파일의 …Dialog 함수). 창이 열린 동안에도 배경 다시 읽기(탭 열기·데이터 탭의 대화 기록 지우기)가 목록을 바꿀 수
//     있어, 답을 받은 뒤 그 대화·기억이 아직 목록에 있는지 다시 보고 없으면 그 카드 결과 줄에 알리고 그만둔다
```

memory.js — import 줄:

바꾸기 전:
```js
import { setBusy } from "../busy.js";
```
바꾼 뒤:
```js
import { setBusy } from "../busy.js";
import { confirmDialog, promptDialog } from "../dialog.js";
```

memory.js — `onRenameSession` — 주석·async:

바꾸기 전:
```js
/** [이름 바꾸기] — prompt()로 새 이름(1~TITLE_MAX자, 기본값은 원제목 — 제목 없는 대화는 빈 칸). 취소·빈 값·그대로면 아무것도 안 하고,
 *  너무 길면 묻지 않고 알린다. PUT /api/sessions/{id}. */
function onRenameSession(s, button) {
```
바꾼 뒤:
```js
/** [이름 바꾸기] — 입력 창(promptDialog — 입력 칸 maxlength TITLE_MAX라 그보다 길게 넣을 수 없다, 기본값은 원제목 — 제목 없는 대화는 빈 칸)으로
 *  새 이름을 받는다. 취소·빈 값·그대로면 아무것도 안 한다. 창이 열린 동안 목록이 바뀌어 그 대화가 없어졌으면 알리고 그만둔다.
 *  PUT /api/sessions/{id}. */
async function onRenameSession(s, button) {
```

memory.js — `onRenameSession` — 입력 창과 다시 보기:

바꾸기 전:
```js
  const next = prompt(t("새 이름(1~{0}자)", TITLE_MAX), raw);
  if (next === null) return;
  const cleaned = next.trim();
  if (!cleaned || cleaned === raw) return;   // 빈 값·바뀐 게 없으면 헛 요청·헛 알림 없이 끝
  if (cleaned.length > TITLE_MAX) {
    say("session", t("대화 이름은 {0}자까지 쓸 수 있습니다 — [이름 바꾸기]를 다시 눌러 줄여 주세요", TITLE_MAX), "log-warning");
    return;
  }
```
바꾼 뒤:
```js
  const next = await promptDialog(renameDialog(raw));
  if (next === null) return;
  // 창이 열린 동안 배경 다시 읽기(탭 열기·데이터 탭의 대화 기록 지우기 — busy를 잡지 않는다)로 그 대화가 없어졌으면 바꾸지 않는다
  if (!sessions.some((x) => x.id === s.id)) {
    say("session", t("그 대화는 이미 목록에 없습니다 — 이름을 바꾸지 않았습니다"), "log-warning");
    return;
  }
  const cleaned = next.trim();
  if (!cleaned || cleaned === raw) return;   // 빈 값·바뀐 게 없으면 헛 요청·헛 알림 없이 끝
```

memory.js — `onDeleteSession` — 창과 다시 보기:

바꾸기 전:
```js
/** [삭제] — 확인 한 번 뒤 DELETE /api/sessions/{id}. 그 대화와 거기서 뽑아낸 기억이 지워진다. 고치는 중이면 막는다. */
function onDeleteSession(s, button) {
  if (blockedByEditing("session")) return;
  return withBusy(button, async () => {
    const own = ownTitle(s);
    if (!confirm((own ? t("'{0}' 대화를 지울까요?", own) : t("이 대화를 지울까요?")) + "\n"
        + t("이 대화와 이 대화에서 뽑아낸 기억이 지워집니다. 되돌릴 수 없습니다."))) return;
```
바꾼 뒤:
```js
/** [삭제] — 창으로 한 번 물은 뒤 DELETE /api/sessions/{id}. 그 대화와 거기서 뽑아낸 기억이 지워진다. 고치는 중이면 막는다. 창이 열린 동안
 *  목록이 바뀌어 그 대화가 없어졌으면 지우지 않는다. */
function onDeleteSession(s, button) {
  if (blockedByEditing("session")) return;
  return withBusy(button, async () => {
    if (!(await confirmDialog(deleteSessionDialog(s)))) return;
    // 창이 열린 동안 배경 다시 읽기(탭 열기 등 — busy를 잡지 않는다)로 그 대화가 없어졌으면 지우지 않는다
    if (!sessions.some((x) => x.id === s.id)) {
      say("session", t("그 대화는 이미 목록에 없습니다 — 지우지 않았습니다"), "log-warning");
      return;
    }
```

memory.js — 기억 목록 구역 위에 새 `renameDialog`·`deleteSessionDialog`:

바꾸기 전:
```js
      say("session", t("대화를 지우지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(err));
    }
  });
}

// ── 기억 목록 ────────────────────────────────────────────────────────────────
```
바꾼 뒤:
```js
      say("session", t("대화를 지우지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(err));
    }
  });
}

/** [이름 바꾸기] 입력 창 — 이름표는 글자 수 범위, 칸은 원제목(제목 없는 대화는 빈 칸)과 글자 수 상한(서버 TITLE_MAX_CHARS). */
function renameDialog(raw) {
  return {
    title: t("대화 이름 바꾸기"),
    label: t("새 이름(1~{0}자)", TITLE_MAX),
    value: raw,
    maxLength: TITLE_MAX,
    confirm: t("이름 바꾸기"),
  };
}

/** 대화 [삭제] 창 — 지워지는 것(그 대화의 기록과 거기서 뽑아낸 기억), 지금 대화면 다음 말이 이어질 곳, 되돌릴 수 없다. 문장에는 붙은 제목만
 *  (표시용 '새 대화'를 넣으면 "'새 대화' 대화를 …"이 된다 — 제목이 없으면 "이 대화"). */
function deleteSessionDialog(s) {
  const own = ownTitle(s);
  return {
    title: own ? t("'{0}' 대화를 지울까요?", own) : t("이 대화를 지울까요?"),
    items: [t("지워지는 것: 이 대화의 기록과 이 대화에서 뽑아낸 기억"),
            s.id === currentSessionId && t("지금 대화입니다 — 지우면 캐릭터 앱의 다음 말부터 가장 최근 대화(없으면 새 대화)로 이어집니다."),
            t("되돌릴 수 없습니다.")],
    confirm: t("삭제"),
    danger: true,
  };
}

// ── 기억 목록 ────────────────────────────────────────────────────────────────
```

memory.js — `onDelete` — 창과 다시 보기:

바꾸기 전:
```js
/** [삭제] — 확인 뒤 DELETE /api/memory/facts/{id}. */
function onDelete(f, button) {
  if (blockedByEditing("list")) return;
  return withBusy(button, async () => {
    if (!confirm(t("이 기억을 지울까요? 되돌릴 수 없습니다.") + "\n" + f.content)) return;
```
바꾼 뒤:
```js
/** [삭제] — 창으로 물은 뒤 DELETE /api/memory/facts/{id}. 창이 열린 동안 목록이 바뀌어 그 기억이 없어졌으면 지우지 않는다. */
function onDelete(f, button) {
  if (blockedByEditing("list")) return;
  return withBusy(button, async () => {
    if (!(await confirmDialog(deleteFactDialog(f)))) return;
    // 창이 열린 동안 배경 다시 읽기(탭 열기·데이터 탭의 대화 기록 지우기 — busy를 잡지 않는다)로 그 기억이 없어졌으면 지우지 않는다
    if (!facts.some((x) => x.id === f.id)) {
      say("list", t("그 기억은 이미 목록에 없습니다 — 지우지 않았습니다"), "log-warning");
      return;
    }
```

memory.js — 초기화 구역 위에 새 `deleteFactDialog`:

바꾸기 전:
```js
      say("list", t("기억을 지우지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(err));
    }
  });
}

// ── 초기화(맨 아래 빨간 카드) ──────────────────────────────────────────────────
```
바꾼 뒤:
```js
      say("list", t("기억을 지우지 못했습니다 — 잠시 뒤 다시 해 보세요"), "log-error", why(err));
    }
  });
}

/** 기억 [삭제] 창 — 지워지는 기억(내용 — 사용자 데이터라 data-user-text)과 되돌릴 수 없다는 것. */
function deleteFactDialog(f) {
  return {
    title: t("이 기억을 지울까요?"),
    items: [{ label: t("지워지는 기억:"), text: f.content, user: true }, t("되돌릴 수 없습니다.")],
    confirm: t("삭제"),
    danger: true,
  };
}

// ── 초기화(맨 아래 빨간 카드) ──────────────────────────────────────────────────
```

memory.js — `onClearExtracted` — 창:

바꾸기 전:
```js
    if (!confirm(t("대화에서 뽑아낸 기억을 모두 지울까요?") + "\n"
        + t("직접 적은 기억과 '직접 남기는 기억' 글은 남습니다. 되돌릴 수 없습니다."))) return;
```
바꾼 뒤:
```js
    if (!(await confirmDialog(clearExtractedDialog()))) return;
    // 창이 열린 동안 목록이 다시 그려져도 지우는 범위(뽑아낸 기억 전부)는 같다 — 다시 볼 것 없음
```

memory.js — `onClearUser` — 창 두 번과 다시 보기:

바꾸기 전:
```js
    if (!confirm(t("직접 적거나 고친 기억 {0}개를 지울까요?", n) + "\n" + t("'직접 남기는 기억' 글은 남습니다."))) return;
    if (!confirm(t("정말로 지웁니다. 되돌릴 수 없습니다."))) return;
```
바꾼 뒤:
```js
    if (!(await confirmDialog(clearUserDialog(n)))) return;
    // 창이 열린 동안 바뀌는 것은 다음 창 뒤에 한 번에 본다
    if (!(await confirmDialog(clearUserFinalDialog()))) return;
    // 창이 열린 동안 배경 다시 읽기로 직접 적은 기억이 없어졌으면 지울 것이 없다
    if (!facts.some((f) => f.origin === "user")) {
      say("clear", t("직접 적은 기억이 없습니다"), "log-warning");
      return;
    }
```

memory.js 끝에 덧붙인다:

```js

/** [뽑아낸 기억 모두 지우기] 창 — 남는 것(직접 적거나 고친 기억·'직접 남기는 기억' 글), 되돌릴 수 없다. */
function clearExtractedDialog() {
  return {
    title: t("대화에서 뽑아낸 기억을 모두 지울까요?"),
    items: [t("남는 것: 직접 적거나 고친 기억과 '직접 남기는 기억' 글"), t("되돌릴 수 없습니다.")],
    confirm: t("모두 지우기"),
    danger: true,
  };
}

/** [직접 적은 기억 모두 지우기] 첫 창 — 몇 개가 지워지는지, 남는 것, 한 번 더 묻는다는 것. */
function clearUserDialog(n) {
  return {
    title: t("직접 적거나 고친 기억 {0}개를 지울까요?", n),
    items: [t("남는 것: 대화에서 뽑아낸 기억과 '직접 남기는 기억' 글"), t("되돌릴 수 없어 한 번 더 묻습니다.")],
    confirm: t("계속하기"),
    danger: true,
  };
}

/** [직접 적은 기억 모두 지우기] 마지막 창 — 되돌릴 수 없다는 것만. */
function clearUserFinalDialog() {
  return {
    title: t("정말 지울까요?"),
    items: [t("직접 적거나 고친 기억을 모두 지웁니다 — 되돌릴 수 없습니다.")],
    confirm: t("모두 지우기"),
    danger: true,
  };
}
```


- [ ] **Step 6: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_6_task4.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "'{0}' 프로필을 덮어쓸까요?",
    "ctx": "",
    "en": "Overwrite the profile '{0}'?"
  },
  {
    "ko": "'{0}' 프로필을 불러올까요?",
    "ctx": "",
    "en": "Load the profile '{0}'?"
  },
  {
    "ko": "'{0}' 프로필을 지울까요?",
    "ctx": "",
    "en": "Delete the profile '{0}'?"
  },
  {
    "ko": "같은 이름의 프로필이 이미 있습니다 — 덮어쓰면 그 프로필의 값이 지금 적용된 설정으로 바뀝니다.",
    "ctx": "",
    "en": "A profile with this name already exists - overwriting replaces its values with the settings applied now."
  },
  {
    "ko": "계속하기",
    "ctx": "",
    "en": "Continue"
  },
  {
    "ko": "고친 내용까지 넣으려면 [취소]를 누르고 먼저 [설정 적용]을 누르세요.",
    "ctx": "",
    "en": "To include your edits, click [Cancel] and click [Apply settings] first."
  },
  {
    "ko": "그 기억은 이미 목록에 없습니다 — 지우지 않았습니다",
    "ctx": "",
    "en": "That memory is no longer in the list - nothing was deleted"
  },
  {
    "ko": "그 대화는 이미 목록에 없습니다 — 이름을 바꾸지 않았습니다",
    "ctx": "",
    "en": "That conversation is no longer in the list - it was not renamed"
  },
  {
    "ko": "그 대화는 이미 목록에 없습니다 — 지우지 않았습니다",
    "ctx": "",
    "en": "That conversation is no longer in the list - nothing was deleted"
  },
  {
    "ko": "남는 것: 대화에서 뽑아낸 기억과 '직접 남기는 기억' 글",
    "ctx": "",
    "en": "Kept: the memories taken from chats and your 'Notes to remember' text"
  },
  {
    "ko": "남는 것: 직접 적거나 고친 기억과 '직접 남기는 기억' 글",
    "ctx": "",
    "en": "Kept: the memories you wrote or edited and your 'Notes to remember' text"
  },
  {
    "ko": "대화 이름 바꾸기",
    "ctx": "",
    "en": "Rename conversation"
  },
  {
    "ko": "덮어쓰기",
    "ctx": "",
    "en": "Overwrite"
  },
  {
    "ko": "덮어쓴 프로필은 되돌릴 수 없습니다.",
    "ctx": "",
    "en": "An overwritten profile can't be brought back."
  },
  {
    "ko": "되돌릴 수 없습니다.",
    "ctx": "",
    "en": "This can't be undone."
  },
  {
    "ko": "되돌릴 수 없어 한 번 더 묻습니다.",
    "ctx": "",
    "en": "This can't be undone, so you will be asked once more."
  },
  {
    "ko": "모두 지우기",
    "ctx": "",
    "en": "Delete all"
  },
  {
    "ko": "묻는 사이 서버가 꺼졌습니다 — 다음에 켤 때 불러온 설정이 반영됩니다",
    "ctx": "",
    "en": "The server stopped while asking - the loaded settings take effect the next time it starts"
  },
  {
    "ko": "서버가 이미 다시 시작하는 중입니다 — 끝나면 불러온 설정이 반영됩니다",
    "ctx": "",
    "en": "The server is already restarting - the loaded settings take effect when it is done"
  },
  {
    "ko": "이 기억을 지울까요?",
    "ctx": "",
    "en": "Delete this memory?"
  },
  {
    "ko": "저장해 둔 이 프로필만 지웁니다 — 지금 설정은 그대로입니다.",
    "ctx": "",
    "en": "Only this saved profile is deleted - the current settings stay as they are."
  },
  {
    "ko": "적용된 설정으로 저장",
    "ctx": "",
    "en": "Save the applied settings"
  },
  {
    "ko": "정말 지울까요?",
    "ctx": "",
    "en": "Really delete?"
  },
  {
    "ko": "지금 값을 남기려면 먼저 [프로필로 저장]으로 저장해 두세요 — 저장해 두지 않으면 되돌릴 수 없습니다.",
    "ctx": "",
    "en": "To keep the current values, save them first with [Save as profile] - otherwise they can't be brought back."
  },
  {
    "ko": "지금 대화입니다 — 지우면 캐릭터 앱의 다음 말부터 가장 최근 대화(없으면 새 대화)로 이어집니다.",
    "ctx": "",
    "en": "This is the current conversation - after deleting it, the character app continues in the most recent conversation (or a new one) from its next message."
  },
  {
    "ko": "지금 적용된 설정으로 저장할까요?",
    "ctx": "",
    "en": "Save with the settings applied now?"
  },
  {
    "ko": "지운 프로필은 되돌릴 수 없습니다.",
    "ctx": "",
    "en": "A deleted profile can't be brought back."
  },
  {
    "ko": "지워지는 것: 이 대화의 기록과 이 대화에서 뽑아낸 기억",
    "ctx": "",
    "en": "Deleted: this conversation's history and the memories taken from it"
  },
  {
    "ko": "지워지는 기억:",
    "ctx": "",
    "en": "Memory to delete:"
  },
  {
    "ko": "직접 적거나 고친 기억을 모두 지웁니다 — 되돌릴 수 없습니다.",
    "ctx": "",
    "en": "All memories you wrote or edited are deleted - this can't be undone."
  },
  {
    "ko": "진행 중인 대화·음성이 끊깁니다.",
    "ctx": "",
    "en": "Conversations and speech in progress are cut off."
  },
  {
    "ko": "캐릭터 컨셉 글을 새로 만들까요?",
    "ctx": "",
    "en": "Create a new character concept text?"
  },
  {
    "ko": "캐릭터 탭이나 캐릭터 목소리에 적용하지 않은 변경이 있습니다 — 프로필에는 지금 적용된 설정이 저장되고, 고친 내용은 들어가지 않습니다.",
    "ctx": "",
    "en": "There are unapplied changes on the Character tab or in the character voice - the profile saves the settings applied now, without your edits."
  },
  {
    "ko": "페이지를 새로 읽으므로 [설정 적용]을 누르지 않은 설정 변경도 사라집니다.",
    "ctx": "",
    "en": "The page reloads, so settings changes not applied with [Apply settings] are lost too."
  },
  {
    "ko": "프로필을 불러왔습니다 — 서버를 다시 시작해야 대화에 반영됩니다.",
    "ctx": "",
    "en": "Profile loaded - restart the server for the chat to use it."
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 예전 확인 창 문장 14개를 지운다(− 14 — "정말로 지웁니다. 되돌릴 수 없습니다." 등).

- [ ] **Step 7: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `181 passed`(웹 계약 170·문구 게이트 11)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검: Node 문법 검사 — `tabs/character.js`·`tabs/character/profiles.js`·`tabs/memory.js`.

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/character.js OpenMascotAI_Server/Ui/web/js/tabs/character/profiles.js OpenMascotAI_Server/Ui/web/js/tabs/memory.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 캐릭터·기억 탭의 확인을 패널 안 창으로 — 컨셉 덮기(창이 열린 동안 서버가 켜지면 만들지 않음), 프로필 저장(적용된 설정)·덮어쓰기·불러오기(빨강 — 남기는 길)·불러온 뒤 다시 시작(창이 열린 동안 서버가 꺼졌거나 이미 다시 시작 중이면 보내지 않음)·삭제, 대화 이름 바꾸기는 입력 창(40자 칸), 대화·기억 삭제와 초기화 두 버튼(지워지는 것·남는 것, 기억 내용은 사용자 데이터), 창이 열린 동안 목록에서 사라진 대화·기억은 하지 않고 알림

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 5: 다운로드·기기 연결 탭 — 받기 [취소], 접속 코드 [새로 만들기]·[끄기]

- 받기 [취소](`tabs/library.js` — 받은 양이 있을 때만 묻는다, 보고서 U12): `cancelDownloadDialog`("대화 엔진 (모든 그래픽카드) 받기를 취소할까요?" — 줄 이름은 화면 그대로, 캐릭터 말투 줄은 캐릭터 이름까지(`rowTitle`), "지금까지 받은 1MB은(는) 지워질 수 있습니다", "다시 받을 때 처음부터 받아야 할 수 있습니다", 버튼은 [계속 받기]·[받기 취소](빨강 — 창의 취소와 받기 취소가 같은 '취소'로 헷갈리지 않게)). 받기는 창이 열린 동안에도 진행 메시지가 와서 끝날 수 있다 — 답을 받은 뒤 아직 받는 중인지 다시 보고, 끝났으면 취소를 보내지 않고 알림 "… 받기가 그사이 끝나 취소하지 않았습니다"(줄은 이미 그 결과를 보인다). 그때 숨은 [취소] 대신 포커스는 그 줄의 [받기]·[다시 받기](`fallback`).
- 접속 코드(`tabs/devices/remote.js` — 두 코드 버튼은 요청이 하나씩이라 함께 잠기고 코드 상태는 이 화면의 요청만 바꾸므로 다시 볼 것이 없다): `rotateTokenDialog`(이미 켜져 있을 때 [새로 만들기] — "접속 코드를 새로 만들까요?", 빨강, "지금 코드로는 새로 접속할 수 없게 됩니다 — 이미 연결된 기기는 그대로지만, 다시 접속할 때 새 코드가 필요합니다", 새 코드는 그 자리에서 한 번만 보인다, 되돌릴 수 없음)·`tokenOffDialog`([끄기] — "접속 코드를 끌까요?", 빨강, 다른 기기 접속이 허용돼 있으면(저장값이나 토글) 코드 없이 들어올 수 있다는 줄, 다시 켜는 길 [만들기]).

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/library.js` (머리 주석·import, [취소] 처리, 새 `cancelDownloadDialog`)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/devices/remote.js` (머리 주석·import, `createToken`·`turnTokenOff`, 새 `rotateTokenDialog`·`tokenOffDialog`)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` — 받기 취소·접속 코드 계약을 새 창으로 고치고(Edit 도구, 위에서 아래 순서), 끝에 Task 5 계약을 덧붙인다:

test_web_ui_static.py — `test_library_cancel_confirm_and_failed_rows`:

바꾸기 전:
```python
    assert "received > 0" in cancel and "window.confirm(" in cancel
    assert cancel.index("window.confirm(") < cancel.index("/cancel`")
```
바꾼 뒤:
```python
    assert "if (received > 0) {" in cancel and "await confirmDialog(cancelDownloadDialog(key, received, start))" in cancel
    assert cancel.index("await confirmDialog(") < cancel.index("/cancel`")
```

test_web_ui_static.py — `test_w3_remote_access_card_toggle_addresses_and_token`:

바꾸기 전:
```python
    assert "if (tokenSet && !window.confirm(" in create
    assert create.index("window.confirm(") < create.index("makeToken(") < create.index('api.put("/api/access-token"')
```
바꾼 뒤:
```python
    assert "if (tokenSet) {" in create and "await confirmDialog(rotateTokenDialog())" in create
    assert create.index("await confirmDialog(") < create.index("makeToken(") < create.index('api.put("/api/access-token"')
```

test_web_ui_static.py — `test_w3_remote_access_card_toggle_addresses_and_token`:

바꾸기 전:
```python
    assert off.index("window.confirm(") < off.index('api.del("/api/access-token")')
```
바꾼 뒤:
```python
    assert off.index("await confirmDialog(tokenOffDialog())") < off.index('api.del("/api/access-token")')
```

test_web_ui_static.py — `test_devices_remote_card_addresses_and_access_code`:

바꾸기 전:
```python
    assert "savedAllow === true ||" in _fn_body(remote, "async function turnTokenOff(")
```
바꾼 뒤:
```python
    assert "savedAllow === true ||" in _fn_body(remote, "function tokenOffDialog(")      # 창 글(계획 6 — 패널 안 창)
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_download_cancel_and_access_code_dialogs():
    """계획 6 Task 5 — 받은 만큼 있는 받기 [취소](빨강 — 받은 만큼 지워질 수 있다, 버튼은 [계속 받기]·[받기 취소]로 창의 취소와 갈린다)와 접속 코드
    [새로 만들기](이미 켜져 있을 때)·[끄기](빨강 — 되돌릴 수 없음·다시 켜는 길)는 패널 안 창이다. 받기는 창이 열린 동안에도 진행 메시지가 와서
    끝날 수 있다 — 답을 받은 뒤 아직 받는 중인지 다시 보고, 끝났으면 취소를 보내지 않고 알림 한 줄. 그때 숨은 [취소] 대신 포커스는 그 줄의
    [받기]·[다시 받기](fallback)."""
    lib = _read("tabs/library.js")
    assert 'import { confirmDialog } from "../dialog.js";' in lib and "window.confirm(" not in lib
    start = lib.index('cancel.addEventListener("click"')
    cancel = lib[start:lib.index("\n  });", start)]
    order = ["await confirmDialog(cancelDownloadDialog(key, received, start))", "if (!(rowState.get(key) || {}).running) {",
             "setBusy(cancel, true);", "/cancel`"]
    assert [cancel.index(x) for x in order] == sorted(cancel.index(x) for x in order), "묻고, 아직 받는 중인지 다시 보고, 보낸다"
    assert 'log(t("{0} 받기가 그사이 끝나 취소하지 않았습니다", rowTitle(key)), "log-warning");' in cancel
    ask = _fn_body(lib, "function cancelDownloadDialog(")
    for needle in ('title: t("{0} 받기를 취소할까요?", rowTitle(key))', 'confirm: t("받기 취소")', 'cancel: t("계속 받기")', "danger: true",
                   "fallback: start", 't("지금까지 받은 {0}은(는) 지워질 수 있습니다.", sizeText(received))'):
        assert needle in ask, f"cancelDownloadDialog: {needle} 누락"
    remote = _read("tabs/devices/remote.js")
    assert 'import { confirmDialog } from "../../dialog.js";' in remote and "window.confirm(" not in remote
    rotate = _fn_body(remote, "function rotateTokenDialog(")
    assert 'title: t("접속 코드를 새로 만들까요?")' in rotate and 'confirm: t("새로 만들기")' in rotate and "danger: true" in rotate
    assert "이미 연결된 기기는 그대로지만" in rotate, "이미 연결된 기기는 다시 접속할 때까지 그대로다(머리 주석과 같은 사실)"
    off = _fn_body(remote, "function tokenOffDialog(")
    for needle in ('title: t("접속 코드를 끌까요?")', 'confirm: t("끄기")', "danger: true", "savedAllow === true", "allow && t(", "[만들기]"):
        assert needle in off, f"tokenOffDialog: {needle} 누락"
    for fn in ("async function createToken(", "async function turnTokenOff("):
        body = _fn_body(remote, fn)
        assert body.index("await confirmDialog(") < body.index("// 창이 열린 동안") < body.index("lockCodeButtons(true);"), fn
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: FAIL — `4 failed, 167 passed` — `test_library_cancel_confirm_and_failed_rows`·`test_w3_remote_access_card_toggle_addresses_and_token`·`test_devices_remote_card_addresses_and_access_code`(아직 `window.confirm`)·`test_download_cancel_and_access_code_dialogs`.

- [ ] **Step 3: `tabs/library.js` — 받기 [취소] 창과 다시 보기**

library.js — 머리 주석:

바꾸기 전:
```js
//   · [받기]/[다시 받기]/[업데이트]/[다시 시도]는 POST /api/downloads/{key}/start, [취소]는 받은 양이 있으면 먼저 묻고(취소하면 받던 파일이 지워질 수
//     있다) POST …/cancel, [전부 받기]는 POST /api/downloads/essentials. 요청이 도는 동안 누른 버튼은 공용 js/busy.js로
```
바꾼 뒤:
```js
//   · [받기]/[다시 받기]/[업데이트]/[다시 시도]는 POST /api/downloads/{key}/start, [취소]는 받은 양이 있으면 먼저 패널 안 창으로 묻고(취소하면
//     받던 파일이 지워질 수 있다 — dialog.js cancelDownloadDialog, 창이 열린 동안 받기가 끝났으면 보내지 않는다) POST …/cancel, [전부 받기]는
//     POST /api/downloads/essentials. 요청이 도는 동안 누른 버튼은 공용 js/busy.js로
```

library.js — import 줄:

바꾸기 전:
```js
import { isBusy, setBusy } from "../busy.js";
```
바꾼 뒤:
```js
import { isBusy, setBusy } from "../busy.js";
import { confirmDialog } from "../dialog.js";
```

library.js — [취소] 처리(`wireRow` 안) — 창과 다시 보기:

바꾸기 전:
```js
    if (received > 0 && !window.confirm(t("{0} 받기를 취소할까요?", rowTitle(key)) + "\n"
                                        + t("지금까지 받은 {0}은(는) 지워질 수 있습니다.", sizeText(received)))) return;
```
바꾼 뒤:
```js
    if (received > 0) {
      if (!(await confirmDialog(cancelDownloadDialog(key, received, start)))) return;
      // 창이 열린 동안 받기가 끝나거나 멈췄으면(진행 메시지 — 줄이 이미 그 결과를 보인다) 취소할 것이 없다
      if (!(rowState.get(key) || {}).running) {
        log(t("{0} 받기가 그사이 끝나 취소하지 않았습니다", rowTitle(key)), "log-warning");
        return;
      }
    }
```

library.js — `rowTitle` 위에 새 `cancelDownloadDialog`:

바꾸기 전:
```js
    }
  });
}
```
바꾼 뒤:
```js
    }
  });
}

/** 받기 [취소] 창(받은 양이 있을 때) — 지워질 수 있는 것(받은 만큼)과 다시 받을 때 처음부터 받아야 할 수 있다는 것. 버튼은 [계속 받기]·[받기 취소]
 *  (창의 취소와 받기 취소가 같은 낱말로 헷갈리지 않게). 창이 열린 동안 받기가 끝나 [취소]가 숨으면 닫은 뒤 포커스는 그 줄의 [받기]·[다시 받기](start). */
function cancelDownloadDialog(key, received, start) {
  return {
    title: t("{0} 받기를 취소할까요?", rowTitle(key)),
    items: [t("지금까지 받은 {0}은(는) 지워질 수 있습니다.", sizeText(received)), t("다시 받을 때 처음부터 받아야 할 수 있습니다.")],
    confirm: t("받기 취소"),
    cancel: t("계속 받기"),
    danger: true,
    fallback: start,
  };
}
```


- [ ] **Step 4: `tabs/devices/remote.js` — 접속 코드 창 둘**

remote.js — 머리 주석:

바꾸기 전:
```js
//     닫으면 화면에서 지우고 끝 4자 힌트만 남는다(저장된 코드를 다시 볼 API는 없다). [끄기]는 확인 뒤 DELETE. 꺼져 있는데 서버가 다른 기기를
```
바꾼 뒤:
```js
//     닫으면 화면에서 지우고 끝 4자 힌트만 남는다(저장된 코드를 다시 볼 API는 없다). [끄기]는 패널 안 창으로 확인 뒤 DELETE(이미 켜져 있을 때의
//     [새로 만들기]도 창으로 먼저 묻는다 — dialog.js, 창 글은 rotateTokenDialog·tokenOffDialog). 꺼져 있는데 서버가 다른 기기를
```

remote.js — import 줄:

바꾸기 전:
```js
import { isBusy, setBusy } from "../../busy.js";
```
바꾼 뒤:
```js
import { isBusy, setBusy } from "../../busy.js";
import { confirmDialog } from "../../dialog.js";
```

remote.js — `createToken` — 창:

바꾸기 전:
```js
  if (tokenSet && !window.confirm(t("접속 코드를 새로 만듭니다. 지금 코드를 쓰는 다른 기기는 다시 접속할 때 새 코드가 필요합니다.") + "\n"
      + t("계속할까요?"))) return;
```
바꾼 뒤:
```js
  if (tokenSet) {
    if (!(await confirmDialog(rotateTokenDialog()))) return;
    // 창이 열린 동안 바뀌는 것 없음 — 코드 두 버튼은 요청이 하나씩이라 함께 잠기고, 코드 상태는 이 화면의 요청만 바꾼다
  }
```

remote.js — `showReveal` 위에 새 `rotateTokenDialog`·`tokenOffDialog`:

바꾸기 전:
```js
    lockCodeButtons(false);
  }
}

/** 원문 상자를 연다 — 값은 읽기 전용 칸에만 넣고, 바로 복사할 수 있게 [복사]에 포커스를 둔다. */
```
바꾼 뒤:
```js
    lockCodeButtons(false);
  }
}

/** 이미 켜진 접속 코드의 [새로 만들기] 창 — 지금 코드로는 새로 접속할 수 없게 되고(이미 연결된 기기는 다시 접속할 때까지 그대로) 새 코드는
 *  한 번만 보인다는 것, 되돌릴 수 없다는 것. */
function rotateTokenDialog() {
  return {
    title: t("접속 코드를 새로 만들까요?"),
    items: [t("지금 코드로는 새로 접속할 수 없게 됩니다 — 이미 연결된 기기는 그대로지만, 다시 접속할 때 새 코드가 필요합니다."),
            t("새 코드는 만든 자리에서 한 번만 보이니 바로 복사해 두세요."),
            t("되돌릴 수 없습니다.")],
    confirm: t("새로 만들기"),
    danger: true,
  };
}

/** 접속 코드 [끄기] 창 — 다른 기기 접속이 허용돼 있거나 허용하려는 중이면 코드 없이 들어올 수 있게 된다는 것, 다시 켜는 길([만들기]). */
function tokenOffDialog() {
  const allow = savedAllow === true || document.getElementById("mon-allow-remote").checked;
  return {
    title: t("접속 코드를 끌까요?"),
    items: [allow && t("다른 기기에서 접속이 허용돼 있으면 같은 네트워크의 기기가 코드 없이 들어올 수 있습니다."),
            t("다시 켜려면 [만들기]로 새 코드를 만들어 다른 기기에 넣어야 합니다.")],
    confirm: t("끄기"),
    danger: true,
  };
}

/** 원문 상자를 연다 — 값은 읽기 전용 칸에만 넣고, 바로 복사할 수 있게 [복사]에 포커스를 둔다. */
```

remote.js — `turnTokenOff` — 창:

바꾸기 전:
```js
  const allow = savedAllow === true || document.getElementById("mon-allow-remote").checked;
  const lines = [t("접속 코드를 끕니다.")];
  if (allow) lines.push(t("다른 기기에서 접속이 허용돼 있으면 같은 네트워크의 기기가 코드 없이 들어올 수 있습니다."));
  lines.push(t("계속할까요?"));
  if (!window.confirm(lines.join("\n"))) return;
```
바꾼 뒤:
```js
  if (!(await confirmDialog(tokenOffDialog()))) return;
  // 창이 열린 동안 바뀌는 것 없음 — 코드 두 버튼은 요청이 하나씩이라 함께 잠기고, 접속 허용은 [설정 적용](창이 막는다)으로만 바뀐다
```


- [ ] **Step 5: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_6_task5.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "{0} 받기가 그사이 끝나 취소하지 않았습니다",
    "ctx": "",
    "en": "{0} finished downloading in the meantime, so nothing was cancelled"
  },
  {
    "ko": "계속 받기",
    "ctx": "",
    "en": "Keep downloading"
  },
  {
    "ko": "다시 받을 때 처음부터 받아야 할 수 있습니다.",
    "ctx": "",
    "en": "Downloading it again may have to start from the beginning."
  },
  {
    "ko": "다시 켜려면 [만들기]로 새 코드를 만들어 다른 기기에 넣어야 합니다.",
    "ctx": "",
    "en": "To turn it on again, make a new code with [Create] and enter it on your other devices."
  },
  {
    "ko": "받기 취소",
    "ctx": "",
    "en": "Cancel download"
  },
  {
    "ko": "새 코드는 만든 자리에서 한 번만 보이니 바로 복사해 두세요.",
    "ctx": "",
    "en": "The new code is shown only once, right where it is made - copy it straight away."
  },
  {
    "ko": "접속 코드를 끌까요?",
    "ctx": "",
    "en": "Turn off the access code?"
  },
  {
    "ko": "접속 코드를 새로 만들까요?",
    "ctx": "",
    "en": "Make a new access code?"
  },
  {
    "ko": "지금 코드로는 새로 접속할 수 없게 됩니다 — 이미 연결된 기기는 그대로지만, 다시 접속할 때 새 코드가 필요합니다.",
    "ctx": "",
    "en": "The current code stops working for new connections - devices already connected stay connected, but they need the new code the next time they connect."
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 예전 확인 창 문장 2개를 지운다(− 2).

- [ ] **Step 6: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `182 passed`(웹 계약 171·문구 게이트 11)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

자체 점검: Node 문법 검사 — `tabs/library.js`·`tabs/devices/remote.js`.

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/library.js OpenMascotAI_Server/Ui/web/js/tabs/devices/remote.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 다운로드·기기 연결 탭의 확인을 패널 안 창으로 — 받기 [취소]([계속 받기]·[받기 취소] — 창이 열린 동안 받기가 끝나면 보내지 않고 알림, 포커스는 그 줄의 받기 버튼), 접속 코드 [새로 만들기]·[끄기](빨강 — 이미 연결된 기기·코드 없이 들어오는 기기·다시 켜는 길)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 6: 데이터·업데이트 탭 — [백업에서 되돌리기]·[대화 기록 모두 지우기]·[서버 설정 처음으로], 개발자 도구의 설정 칸 저장·[선택 행 삭제], [지금 업데이트]

- 데이터 탭(`tabs/sql.js`): `restoreBackupDialog`("백업에서 되돌릴까요?" — 빨강, 지금 데이터(대화·기억·설정)가 고른 파일의 내용으로 바뀐다, 고른 파일 이름은 사용자 데이터 줄, "바꾸기 전에 지금 데이터를 서버 폴더의 data 안에 따로 저장하므로, 그 파일로 다시 되돌릴 수 있습니다", 적용하지 않은 설정 변경 줄 `dirtyLossNote`). [대화 기록 모두 지우기]·[서버 설정 처음으로]는 두 번 묻는다(예전처럼) — 첫 창 `clearLogsDialog`·`resetSettingsDialog`([계속하기] — 지워지거나 처음으로 돌아가는 것·남는 것(서버 동작 그대로: 대화 기록을 지워도 직접 적은 기억·'직접 남기는 기억' 글·서버 설정은 남는다), 지우기 전 백업 줄 `backupItem` — 자동 백업이 꺼져 있으면 노란 줄, 모르면 없음), 마지막 창 `clearLogsFinalDialog`·`resetSettingsFinalDialog`(되돌릴 수 있는지 `undoLine` — 자동 백업이 켜져 있으면 "그 전 데이터가 백업으로 남습니다 — 필요하면 [백업에서 되돌리기]로 되돌릴 수 있습니다", 아니면 "되돌릴 수 없습니다 — 마지막 확인입니다". 예전 둘째 창은 자동 백업이 켜져 있어도 늘 "되돌릴 수 없습니다"라 했다 — 첫 창의 "지우기 전에 자동으로 백업합니다"와 어긋났다). `dirtyLossNote`는 이제 창 한 줄("페이지를 새로 읽으므로 [설정 적용]을 누르지 않은 설정 변경도 사라집니다" — `dirty.js`가 아는 것만, 5d 최종 검토), `backupLine`은 `backupItem`·`undoLine`으로. 창 뒤 다시 보기: 되돌리기는 그사이 서버가 켜져(상태 프레임) 게이트가 닫혔거나 다른 데이터 작업이 시작됐으면 그 카드 결과 줄에 할 일("먼저 [서버 잠시 멈추기]를 누르세요 — …"·"다른 데이터 작업이 끝난 뒤 다시 누르세요")만 두고 그만둔다, 지우기·처음으로는 두 번째 창 뒤 `refuseWhileBusy`를 다시 부른다.
- 개발자 도구(`tabs/sql/browser.js` — 고급): serverSettings 칸을 적용하지 않은 변경이 있는 채 저장하면 `settingsCellDialog`("이 칸을 저장할까요?" — 빨강: 저장해도 그 변경을 잃는다, [저장]). 창이 열린 동안 표를 다시 읽어 그 칸이 사라졌거나(다른 표·데이터 탭의 지우기) 되돌리는 중이면 옛 칸이라 저장하지 않고 "묻는 사이 표가 바뀌어 저장하지 않았습니다 — 칸을 다시 골라 고치세요". [선택 행 삭제]는 `deleteRowDialog`("고른 행을 지울까요?" — 빨강, "logs 표에서 3번 행(대화 한 줄)을 지웁니다"(예전 "pk=3" 대신 번호), 되돌릴 수 없음) — 고른 행 번호를 기억해 두고, 그사이 표를 다시 읽어 선택이 바뀌었거나 되돌리는 중이면 지우지 않는다.
- 업데이트 탭(`tabs/update.js`): `applyDialog`("지금 업데이트할까요?" — 새 버전·크기, 받은 뒤 서버를 멈추고 적용한 다음 관리 패널을 다시 시작, 서버가 켜져 있으면 대화·음성이 끊긴다, 적용하지 않은 설정 변경 줄, "받는 동안에는 '업데이트하는 중' 카드의 [취소]로 멈출 수 있습니다"(창의 [취소]와 헷갈리지 않게 자리를 밝힌다), [지금 업데이트] — 빨강이 아니다). 창이 열린 동안 업데이트 상태가 바뀌어(다른 창이 시작함 — ws `update_status`) [지금 업데이트]가 꺼지거나 바쁘면 시작하지 않고 결과 줄에 "묻는 사이 업데이트 상태가 바뀌어 시작하지 않았습니다 — 지금 상태를 확인한 뒤 다시 누르세요".

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/sql.js` (머리 주석·import, `dirtyLossNote`·`backupItem`·`undoLine`, 되돌리기·지우기·처음으로 처리와 창 글)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/sql/browser.js` (머리 주석·import, 칸 편집 저장·행 삭제와 창 글)
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/update.js` (머리 주석·import, `applyDialog`·`onApply`)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` — 업데이트·데이터 탭 계약을 새 창으로 고치고(Edit 도구, 위에서 아래 순서), 끝에 Task 6 계약을 덧붙인다:

test_web_ui_static.py — `test_update_tab_confirms_and_speaks_plainly`:

바꾸기 전:
```python
    assert apply_fn.index("window.confirm(applyConfirmText())") < apply_fn.index('"/api/update/apply"')
    confirm = _fn_body(upd, "function applyConfirmText()")
```
바꾼 뒤:
```python
    assert apply_fn.index("await confirmDialog(applyDialog())") < apply_fn.index('"/api/update/apply"')
    confirm = _fn_body(upd, "function applyDialog()")
```

test_web_ui_static.py — `test_data_tab_cards_follow_the_spec`:

바꾸기 전:
```python
    assert "backupLine()" in _fn_body(sql, "async function onClearLogs()") and "backupLine()" in _fn_body(sql, "async function onResetSettings()")
```
바꾼 뒤:
```python
    assert "backupItem()" in _fn_body(sql, "function clearLogsDialog()") and "backupItem()" in _fn_body(sql, "function resetSettingsDialog()")
```

test_web_ui_static.py — `test_data_tab_restore_waits_for_a_stopped_server`:

바꾸기 전:
```python
    assert imp.index("window.confirm(") < imp.index("restoring = true;") < imp.index('send("/api/db/import"')
```
바꾼 뒤:
```python
    assert imp.index("await confirmDialog(restoreBackupDialog(file.name))") < imp.index("restoring = true;") < imp.index('send("/api/db/import"')
```

test_web_ui_static.py 끝에 덧붙인다:

```python


def test_data_and_update_dialogs_say_what_goes_and_recheck():
    """계획 6 Task 6 — 데이터 탭([백업에서 되돌리기]·[대화 기록 모두 지우기]·[서버 설정 처음으로] — 둘은 창 두 번, 개발자 도구의 serverSettings 칸
    저장·[선택 행 삭제])과 업데이트 탭([지금 업데이트])은 패널 안 창이다. 첫 창은 지워지거나 바뀌는 것·남는 것·지우기 전 백업(꺼져 있으면 노란 줄),
    마지막 창은 되돌릴 수 있는지를 정직하게(자동 백업이 켜져 있으면 백업에서 되돌릴 수 있다, 아니면 없다 — 예전 둘째 창은 늘 "되돌릴 수 없습니다").
    새로 읽는 일의 창은 dirty.js가 아는 것만 말한다([설정 적용]을 누르지 않은 설정 변경). 답을 받은 뒤 다시 본다 — 되돌리기는 서버가 켜져 게이트가
    닫혔거나 다른 작업이 시작됐으면 할 일 한 줄, 지우기·처음으로는 refuseWhileBusy, 개발자 도구는 그사이 표를 다시 읽었으면(칸이 사라짐·고른 행이
    바뀜) 옛 칸·행이라 하지 않는다, 업데이트는 그사이 버튼이 꺼졌으면 시작하지 않는다."""
    sql = _read("tabs/sql.js")
    assert 'import { confirmDialog } from "../dialog.js";' in sql and "window.confirm(" not in sql and "backupLine" not in sql
    imp = _fn_body(sql, "async function onImportFile(ev)")
    order = ["await confirmDialog(restoreBackupDialog(file.name))", "if (busy || isBlocked(importBtn)) {",
             'say("sql-backup", t(busy ? OTHER_JOB : GATE_CLICK), "log-warning", [], { log: false });', "busy = true;"]
    assert [imp.index(x) for x in order] == sorted(imp.index(x) for x in order), "묻고, 게이트·바쁨을 다시 보고, 되돌린다"
    for fn, first, final in (("async function onClearLogs()", "clearLogsDialog()", "clearLogsFinalDialog()"),
                             ("async function onResetSettings()", "resetSettingsDialog()", "resetSettingsFinalDialog()")):
        body = _fn_body(sql, fn)
        order = [f"await confirmDialog({first})", f"await confirmDialog({final})", 'if (refuseWhileBusy(button, "sql-reset")) return;\n  busy = true;']
        assert [body.index(x) for x in order] == sorted(body.index(x) for x in order), f"{fn}: 두 번 묻고 다시 본다"
    restore = _fn_body(sql, "function restoreBackupDialog(")
    for needle in ('title: t("백업에서 되돌릴까요?")', '{ label: t("고른 파일:"), text: fileName, user: true }', "dirtyLossNote()",
                   'confirm: t("되돌리기")', "danger: true"):
        assert needle in restore, f"restoreBackupDialog: {needle} 누락"
    for fn in ("clearLogsDialog", "resetSettingsDialog"):
        body = _fn_body(sql, f"function {fn}(")
        assert "backupItem()" in body and 'confirm: t("계속하기")' in body and "danger: true" in body, fn
    assert "dirtyLossNote()" in _fn_body(sql, "function resetSettingsDialog(") and "dirtyLossNote()" not in _fn_body(sql, "function clearLogsDialog(")
    for fn, verb in (("clearLogsFinalDialog", "모두 지우기"), ("resetSettingsFinalDialog", "처음으로 되돌리기")):
        body = _fn_body(sql, f"function {fn}(")
        assert "items: [undoLine()]" in body and f'confirm: t("{verb}")' in body and "danger: true" in body, fn
    undo = _fn_body(sql, "function undoLine(")
    assert "autoBackupOn ?" in undo and "[백업에서 되돌리기]" in undo and "되돌릴 수 없습니다 — 마지막 확인입니다." in undo
    assert "warn: autoBackupOn === false" in _fn_body(sql, "function backupItem(") and "return note ? " in _fn_body(sql, "function backupItem(")
    assert 't("페이지를 새로 읽으므로 [설정 적용]을 누르지 않은 설정 변경도 사라집니다.")' in _fn_body(sql, "function dirtyLossNote(")
    browser = _read("tabs/sql/browser.js")
    assert 'import { confirmDialog } from "../../dialog.js";' in browser and "window.confirm(" not in browser
    edit = _fn_body(browser, "function beginEdit(")
    order = ["await confirmDialog(settingsCellDialog())", "if (!ta.isConnected || gridTable !== SETTINGS_TABLE || locked()) {",
             "ta.disabled = true;"]
    assert [edit.index(x) for x in order] == sorted(edit.index(x) for x in order), "묻고, 그 칸이 아직 있는지 다시 보고, 저장한다"
    row = _fn_body(browser, "async function onDeleteRow(")
    order = ["const pk = selectedPk;", "await confirmDialog(deleteRowDialog(pk))", 'if (selectedPk !== pk || gridTable !== "logs" || locked()) {',
             "setBusy(button, true);"]
    assert [row.index(x) for x in order] == sorted(row.index(x) for x in order)
    assert "pk=" not in _fn_body(browser, "function deleteRowDialog(") and "danger: true" in _fn_body(browser, "function deleteRowDialog(")
    assert "danger: true" in _fn_body(browser, "function settingsCellDialog("), "저장해도 적용하지 않은 변경을 잃는다"
    upd = _read("tabs/update.js")
    assert 'import { confirmDialog } from "../dialog.js";' in upd and "window.confirm(" not in upd
    apply_fn = _fn_body(upd, "async function onApply()")
    order = ["await confirmDialog(applyDialog())", "if (isBusy(btn) || btn.disabled) {\n    say(", "setBusy(btn, true);"]
    assert [apply_fn.index(x) for x in order] == sorted(apply_fn.index(x) for x in order)
    ask = _fn_body(upd, "function applyDialog()")
    assert 'title: t("지금 업데이트할까요?")' in ask and 'confirm: t("지금 업데이트")' in ask and "danger" not in ask
    assert "[취소]" in ask, "받는 동안 멈추는 길(진행 카드의 [취소])"
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: FAIL — `4 failed, 168 passed` — `test_update_tab_confirms_and_speaks_plainly`·`test_data_tab_cards_follow_the_spec`·`test_data_tab_restore_waits_for_a_stopped_server`(아직 `window.confirm`·`backupLine`)·`test_data_and_update_dialogs_say_what_goes_and_recheck`.

- [ ] **Step 3: `tabs/sql.js` — 되돌리기·지우기·처음으로 창과 다시 보기**

Edit 도구, 위에서 아래 순서:

sql.js — 머리 주석(초기화 카드 줄):

바꾸기 전:
```js
//     /api/db/reset-settings — 대화·기억·API 키는 남는다), 확인 창 두 번(아직 브라우저 기본 창 — 패널 안 창은 다음 단계, 스펙 §5-1).
```
바꾼 뒤:
```js
//     /api/db/reset-settings — 대화·기억·API 키는 남는다), 패널 안 창 두 번(dialog.js — 첫 창은 지워지는 것·남는 것·지우기 전 백업, 둘째 창은
//     되돌릴 수 있는지 — 자동 백업이 켜져 있으면 백업에서 되돌릴 수 있다고, 아니면 되돌릴 수 없다고).
```

sql.js — 머리 주석(창 뒤 다시 보기 줄):

바꾸기 전:
```js
//   · 대화 기록 지우기는 설정과 무관하므로 새로 읽지 않고 데이터 표와 기억 탭만 다시 읽는다(window 이벤트 oma:db-changed, N2).
```
바꾼 뒤:
```js
//   · 대화 기록 지우기는 설정과 무관하므로 새로 읽지 않고 데이터 표와 기억 탭만 다시 읽는다(window 이벤트 oma:db-changed, N2).
//   · 확인 창은 페이지를 멈추지 않는다 — 답을 받은 뒤 다시 본다: 되돌리기는 그사이 서버가 켜져 게이트가 닫혔거나 다른 데이터 작업이 시작됐으면
//     그만두고(그 카드 결과 줄에 할 일), 지우기·처음으로는 다른 데이터 작업이 시작됐으면 그만둔다(refuseWhileBusy).
```

sql.js — import 줄:

바꾸기 전:
```js
import { isBlocked, isBusy, setBlocked, setBusy } from "../busy.js";
```
바꾼 뒤:
```js
import { isBlocked, isBusy, setBlocked, setBusy } from "../busy.js";
import { confirmDialog } from "../dialog.js";
```

sql.js — `dirtyLossNote` — 창 한 줄:

바꾸기 전:
```js
/** 미적용 변경이 있으면 확인 창에 덧붙일 한 줄(끝에 줄바꿈 포함), 없으면 "" — 새로 읽기가 그 변경을 버린다. */
function dirtyLossNote() {
  return dirty.isDirty() ? t("적용하지 않은 설정 변경도 사라집니다.") + "\n" : "";
```
바꾼 뒤:
```js
/** 페이지를 새로 읽는 일(되돌리기·설정 처음으로)의 창 한 줄 — 적용하지 않은 설정 변경(dirty.js가 아는 것)이 있으면 그 줄, 없으면 "". */
function dirtyLossNote() {
  return dirty.isDirty() ? t("페이지를 새로 읽으므로 [설정 적용]을 누르지 않은 설정 변경도 사라집니다.") : "";
```

sql.js — `backupLine` → 새 `backupItem`·`undoLine`:

바꾸기 전:
```js
/** 확인 창 줄 — 지우기 전 백업 안내가 있으면 끝에 줄바꿈을 붙여, 없으면 "". */
function backupLine() {
  const note = backupNote();
  return note ? note + "\n" : "";
```
바꾼 뒤:
```js
/** 창의 지우기 전 백업 줄 — 자동 백업이 꺼져 있으면 노란 줄(먼저 백업하라고), 아직 모르면 null(줄 없음). */
function backupItem() {
  const note = backupNote();
  return note ? { text: note, warn: autoBackupOn === false } : null;
}

/** 마지막 확인 창의 되돌리기 줄 — 자동 백업이 켜져 있으면 그 전 데이터가 백업으로 남아 되돌릴 수 있고, 아니면(꺼짐·모름) 되돌릴 수 없다. */
function undoLine() {
  return autoBackupOn ? t("자동 백업이 켜져 있어 그 전 데이터가 백업으로 남습니다 — 필요하면 [백업에서 되돌리기]로 되돌릴 수 있습니다.")
    : t("되돌릴 수 없습니다 — 마지막 확인입니다.");
```

sql.js — `onImportFile` — 창과 다시 보기:

바꾸기 전:
```js
  if (!window.confirm(t("고른 백업 파일로 지금 데이터(대화·기억·설정)를 바꿉니다.") + "\n"
                      + t("지금 데이터는 바꾸기 전에 서버 폴더의 data 안에 따로 저장합니다.") + "\n"
                      + t("고른 파일: {0}", file.name) + "\n" + dirtyLossNote() + t("계속할까요?"))) return;
```
바꾼 뒤:
```js
  if (!(await confirmDialog(restoreBackupDialog(file.name)))) return;
  // 창이 열린 동안 서버가 켜져(상태 프레임) 게이트가 닫혔거나 다른 데이터 작업이 시작됐으면 되돌리지 않는다 — 할 일을 그 카드 결과 줄에
  if (busy || isBlocked(importBtn)) {
    say("sql-backup", t(busy ? OTHER_JOB : GATE_CLICK), "log-warning", [], { log: false });
    return;
  }
```

sql.js — 초기화 구역 위에 새 `restoreBackupDialog`:

바꾸기 전:
```js
}

// ── 초기화 ───────────────────────────────────────────────────────────────────
```
바꾼 뒤:
```js
}

/** [백업에서 되돌리기] 창 — 바뀌는 것(지금 데이터 전부), 고른 파일(사용자 데이터), 되돌리는 길(바꾸기 전 따로 저장 — 그 파일로 다시 되돌릴 수
 *  있다), 새로 읽기라 사라지는 적용하지 않은 설정 변경. */
function restoreBackupDialog(fileName) {
  return {
    title: t("백업에서 되돌릴까요?"),
    items: [t("지금 데이터(대화·기억·설정)를 고른 백업 파일의 내용으로 바꿉니다."),
            { label: t("고른 파일:"), text: fileName, user: true },
            t("바꾸기 전에 지금 데이터를 서버 폴더의 data 안에 따로 저장하므로, 그 파일로 다시 되돌릴 수 있습니다."),
            dirtyLossNote()],
    confirm: t("되돌리기"),
    danger: true,
  };
}

// ── 초기화 ───────────────────────────────────────────────────────────────────
```

sql.js — `onClearLogs` — 창 두 번과 다시 보기:

바꾸기 전:
```js
  // 되돌릴 수 없는 삭제 — 브라우저 확인 창으로 두 번 묻는다(패널 안 창은 다음 단계)
  if (!window.confirm(t("대화 기록과 대화 목록을 모두 지우고, 대화에서 뽑아낸 기억도 함께 지웁니다. 직접 적은 기억은 남습니다.") + "\n"
                      + backupLine() + t("계속할까요?"))) return;
  if (!window.confirm(t("정말 지웁니다. 되돌릴 수 없습니다.") + "\n" + t("마지막 확인입니다."))) return;
```
바꾼 뒤:
```js
  // 되돌릴 수 없는 삭제 — 두 번 묻는다(첫 창은 지워지는 것·남는 것·지우기 전 백업, 둘째 창은 되돌릴 수 있는지)
  if (!(await confirmDialog(clearLogsDialog()))) return;
  // 창이 열린 동안 바뀌는 것은 다음 창 뒤에 한 번에 본다
  if (!(await confirmDialog(clearLogsFinalDialog()))) return;
  // 창이 열린 동안 다른 데이터 작업이 시작됐으면 지우지 않는다 — 그 카드 결과 줄에 까닭(refuseWhileBusy)
  if (refuseWhileBusy(button, "sql-reset")) return;
```

sql.js — `onResetSettings` 위에 새 창 글 넷(`clearLogsDialog`·`clearLogsFinalDialog`·`resetSettingsDialog`·`resetSettingsFinalDialog`):

바꾸기 전:
```js
}

/** [서버 설정 처음으로] — 확인 창 두 번 뒤 POST /api/db/reset-settings(대화·기억은 남는다). 성공하면 페이지를 새로 읽는다(D6). */
```
바꾼 뒤:
```js
}

/** [대화 기록 모두 지우기] 첫 창 — 지워지는 것·남는 것(서버 동작 그대로 — Core/db/sql.delete_all_logs), 지우기 전 백업 줄. */
function clearLogsDialog() {
  return {
    title: t("대화 기록을 모두 지울까요?"),
    items: [t("지워지는 것: 모든 대화 기록과 대화 목록, 대화에서 뽑아낸 기억"),
            t("남는 것: 직접 적거나 고친 기억과 '직접 남기는 기억' 글, 서버 설정"),
            backupItem()],
    confirm: t("계속하기"),
    danger: true,
  };
}

/** [대화 기록 모두 지우기] 마지막 창 — 되돌릴 수 있는지(자동 백업). */
function clearLogsFinalDialog() {
  return { title: t("정말 지울까요?"), items: [undoLine()], confirm: t("모두 지우기"), danger: true };
}

/** [서버 설정 처음으로] 첫 창 — 처음으로 돌아가는 것·남는 것, 지우기 전 백업 줄, 새로 읽기라 사라지는 적용하지 않은 설정 변경. */
function resetSettingsDialog() {
  return {
    title: t("서버 설정을 처음으로 되돌릴까요?"),
    items: [t("처음으로 돌아가는 것: 고른 대화 모델·목소리 설정·캐릭터 이름과 컨셉을 포함한 서버 설정 전부"),
            t("남는 것: 대화 기록·기억·외부 서비스 API 키"),
            backupItem(), dirtyLossNote()],
    confirm: t("계속하기"),
    danger: true,
  };
}

/** [서버 설정 처음으로] 마지막 창 — 되돌릴 수 있는지(자동 백업). */
function resetSettingsFinalDialog() {
  return { title: t("정말 처음으로 되돌릴까요?"), items: [undoLine()], confirm: t("처음으로 되돌리기"), danger: true };
}

/** [서버 설정 처음으로] — 확인 창 두 번 뒤 POST /api/db/reset-settings(대화·기억은 남는다). 성공하면 페이지를 새로 읽는다(D6). */
```

sql.js — `onResetSettings` — 창 두 번과 다시 보기:

바꾸기 전:
```js
  if (!window.confirm(t("서버 설정을 처음 값으로 되돌립니다 — 고른 대화 모델·목소리 설정·캐릭터 이름과 컨셉도 처음으로 돌아갑니다. 대화 기록·기억·외부 서비스 API 키는 남습니다.") + "\n"
                      + backupLine() + dirtyLossNote() + t("계속할까요?"))) return;
  if (!window.confirm(t("정말 처음으로 되돌립니다. 되돌릴 수 없습니다.") + "\n" + t("마지막 확인입니다."))) return;
```
바꾼 뒤:
```js
  if (!(await confirmDialog(resetSettingsDialog()))) return;
  // 창이 열린 동안 바뀌는 것은 다음 창 뒤에 한 번에 본다
  if (!(await confirmDialog(resetSettingsFinalDialog()))) return;
  // 창이 열린 동안 다른 데이터 작업이 시작됐으면 처음으로 되돌리지 않는다 — 그 카드 결과 줄에 까닭(refuseWhileBusy)
  if (refuseWhileBusy(button, "sql-reset")) return;
```


- [ ] **Step 4: `tabs/sql/browser.js` — 설정 칸 저장·행 삭제 창과 다시 보기**

browser.js — 머리 주석(행 삭제 줄):

바꾸기 전:
```js
//   · 행 클릭 선택 → [선택 행 삭제] (logs 외 테이블에선 비활성, confirm 1회). 대화 기록 전체·서버 설정을 지우는 두 버튼은 데이터 탭
```
바꾼 뒤:
```js
//   · 행 클릭 선택 → [선택 행 삭제] (logs 외 테이블에선 비활성, 패널 안 창으로 1회 확인 — 그사이 표가 바뀌었으면 지우지 않는다). 대화 기록
//     전체·서버 설정을 지우는 두 버튼은 데이터 탭
```

browser.js — 머리 주석(설정 칸 줄):

바꾸기 전:
```js
//     옛 폼으로 [설정 적용]하면 방금 고친 칸이 덮인다. 미적용 폼 변경이 있으면 저장 전에 묻는다.
```
바꾼 뒤:
```js
//     옛 폼으로 [설정 적용]하면 방금 고친 칸이 덮인다. 미적용 폼 변경이 있으면 저장 전에 패널 안 창으로 묻는다(그사이 표를 다시 읽었거나
//     되돌리기가 시작됐으면 그 편집은 옛 칸이라 저장하지 않는다).
```

browser.js — import 줄:

바꾸기 전:
```js
import { isBusy, setBusy } from "../../busy.js";
```
바꾼 뒤:
```js
import { isBusy, setBusy } from "../../busy.js";
import { confirmDialog } from "../../dialog.js";
```

browser.js — `beginEdit` — 설정 칸 저장 창과 다시 보기:

바꾸기 전:
```js
    if (gridTable === SETTINGS_TABLE && dirty.isDirty()
        && !window.confirm(t("이 칸을 저장하면 페이지를 새로 읽어 저장된 설정을 다시 불러옵니다.") + "\n"
                           + t("적용하지 않은 설정 변경도 사라집니다.") + "\n" + t("계속할까요?"))) {
      ta.focus();
      return;
```
바꾼 뒤:
```js
    if (gridTable === SETTINGS_TABLE && dirty.isDirty()) {
      if (!(await confirmDialog(settingsCellDialog()))) {
        ta.focus();
        return;
      }
      // 창이 열린 동안 표를 다시 읽었거나(다른 표·데이터 탭의 지우기 — 이 칸이 사라진다) 되돌리기가 시작됐으면 이 편집은 옛 칸이다
      if (!ta.isConnected || gridTable !== SETTINGS_TABLE || locked()) {
        if (ta.isConnected) cancel();
        say(LINE, t("묻는 사이 표가 바뀌어 저장하지 않았습니다 — 칸을 다시 골라 고치세요"), "log-warning", [], { log: false });
        return;
      }
```

browser.js — `saveCell` 위에 새 `settingsCellDialog`:

바꾸기 전:
```js
  });
}
```
바꾼 뒤:
```js
  });
}

/** serverSettings 칸 저장 창(적용하지 않은 변경이 있을 때) — 저장하면 페이지를 새로 읽고 그 변경이 사라진다는 것. 저장해도 그 변경을 잃으므로 빨강. */
function settingsCellDialog() {
  return {
    title: t("이 칸을 저장할까요?"),
    items: [t("이 칸을 저장하면 페이지를 새로 읽어 저장된 설정을 다시 불러옵니다."),
            t("페이지를 새로 읽으므로 [설정 적용]을 누르지 않은 설정 변경도 사라집니다.")],
    confirm: t("저장"),
    danger: true,
  };
}
```

browser.js — 행 삭제 구역 머리에 새 `deleteRowDialog`·`onDeleteRow` 주석:

바꾸기 전:
```js
/** [선택 행 삭제] — logs 테이블만, confirm 뒤 POST /api/db/browse/delete-row. 누른 버튼은 바쁨 표시(포커스가 남는다). */
```
바꾼 뒤:
```js
/** [선택 행 삭제] 창 — 지워지는 행(logs 표의 대화 한 줄 — 번호)과 되돌릴 수 없다는 것. */
function deleteRowDialog(pk) {
  return {
    title: t("고른 행을 지울까요?"),
    items: [t("logs 표에서 {0}번 행(대화 한 줄)을 지웁니다.", pk), t("되돌릴 수 없습니다.")],
    confirm: t("삭제"),
    danger: true,
  };
}

/** [선택 행 삭제] — logs 테이블만, 창으로 물은 뒤 POST /api/db/browse/delete-row. 누른 버튼은 바쁨 표시(포커스가 남는다). */
```

browser.js — `onDeleteRow` — 창과 다시 보기:

바꾸기 전:
```js
  if (!window.confirm(t("logs 행(pk={0})을 삭제합니다.", selectedPk) + "\n" + t("계속할까요?"))) return;
```
바꾼 뒤:
```js
  const pk = selectedPk;
  if (!(await confirmDialog(deleteRowDialog(pk)))) return;
  // 창이 열린 동안 표를 다시 읽어 고른 행이 바뀌었거나(선택이 풀린다) 되돌리기가 시작됐으면 지우지 않는다
  if (selectedPk !== pk || gridTable !== "logs" || locked()) {
    say(LINE, t("묻는 사이 표가 바뀌어 지우지 않았습니다 — 행을 다시 고르세요"), "log-warning", [], { log: false });
    return;
  }
```


- [ ] **Step 5: `tabs/update.js` — [지금 업데이트] 창과 다시 보기**

update.js — 머리 주석:

바꾸기 전:
```js
// [지금 업데이트](확인 창 → 받기 → 받은 파일 확인 → 적용기 → 다시 시작) · '바뀐 점 보기 ↗' · 결과 줄 · 안내 한 줄. '업데이트하는 중' 카드는
```
바꾼 뒤:
```js
// [지금 업데이트](패널 안 확인 창 → 받기 → 받은 파일 확인 → 적용기 → 다시 시작) · '바뀐 점 보기 ↗' · 결과 줄 · 안내 한 줄. '업데이트하는 중' 카드는
```

update.js — import 줄:

바꾸기 전:
```js
import { isBusy, setBusy } from "../busy.js";
```
바꾼 뒤:
```js
import { isBusy, setBusy } from "../busy.js";
import { confirmDialog } from "../dialog.js";
```

update.js — `applyConfirmText` → `applyDialog`, `onApply` — 창과 다시 보기:

바꾸기 전:
```js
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
```
바꾼 뒤:
```js
/** [지금 업데이트] 창 — 새 버전·용량, 받은 뒤 서버가 멈추고 패널이 다시 뜬다는 예고, 대화 끊김·미적용 변경, 받는 동안 멈추는 길([취소]). */
function applyDialog() {
  const s = lastStatus || {};
  return {
    title: t("지금 업데이트할까요?"),
    items: [t("새 버전: {0}", disp(s.latest) + (s.size_bytes ? ` (${humanBytes(s.size_bytes)})` : "")),
            t("받은 뒤 서버를 멈추고 새 버전을 적용한 다음 관리 패널을 다시 시작합니다."),
            serverRunning && t("진행 중인 대화·음성은 끊깁니다."),
            dirty.isDirty() && t("적용하지 않은 설정 변경은 사라집니다 — 남기려면 먼저 [설정 적용]을 누르세요."),
            t("받는 동안에는 '업데이트하는 중' 카드의 [취소]로 멈출 수 있습니다.")],
    confirm: t("지금 업데이트"),
  };
}

/** [지금 업데이트] — 창으로 물은 뒤 POST /api/update/apply(받기 시작). 이후 진행은 ws가 잇는다(보고서 U11). 거절(409)은 서버의 쉬운 사유.
 *  창이 열린 동안 업데이트 상태가 바뀌어(다른 창이 시작했거나 새 버전 정보가 바뀜 — [지금 업데이트]가 꺼진다) 더는 맞지 않으면 시작하지 않는다. */
async function onApply() {
  const btn = document.getElementById("upd-apply");
  if (isBusy(btn) || btn.disabled) return;
  if (!(await confirmDialog(applyDialog()))) return;
  // 창이 열린 동안 업데이트 상태가 바뀌었으면(ws update_status — 버튼이 꺼지거나 바쁨) 시작하지 않는다
  if (isBusy(btn) || btn.disabled) {
    say(t("묻는 사이 업데이트 상태가 바뀌어 시작하지 않았습니다 — 지금 상태를 확인한 뒤 다시 누르세요"), "log-warning");
    return;
  }
```


- [ ] **Step 6: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_6_task6.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "logs 표에서 {0}번 행(대화 한 줄)을 지웁니다.",
    "ctx": "",
    "en": "Row {0} of the logs table (one chat line) is deleted."
  },
  {
    "ko": "고른 파일:",
    "ctx": "",
    "en": "Chosen file:"
  },
  {
    "ko": "고른 행을 지울까요?",
    "ctx": "",
    "en": "Delete the chosen row?"
  },
  {
    "ko": "남는 것: 대화 기록·기억·외부 서비스 API 키",
    "ctx": "",
    "en": "Kept: chat history, memories and external service API keys"
  },
  {
    "ko": "남는 것: 직접 적거나 고친 기억과 '직접 남기는 기억' 글, 서버 설정",
    "ctx": "",
    "en": "Kept: the memories you wrote or edited, your 'Notes to remember' text and the server settings"
  },
  {
    "ko": "대화 기록을 모두 지울까요?",
    "ctx": "",
    "en": "Delete all chat history?"
  },
  {
    "ko": "되돌리기",
    "ctx": "",
    "en": "Restore"
  },
  {
    "ko": "되돌릴 수 없습니다 — 마지막 확인입니다.",
    "ctx": "",
    "en": "This can't be undone - this is the last check."
  },
  {
    "ko": "묻는 사이 업데이트 상태가 바뀌어 시작하지 않았습니다 — 지금 상태를 확인한 뒤 다시 누르세요",
    "ctx": "",
    "en": "The update state changed while asking, so nothing was started - check the current state and click again"
  },
  {
    "ko": "묻는 사이 표가 바뀌어 저장하지 않았습니다 — 칸을 다시 골라 고치세요",
    "ctx": "",
    "en": "The table changed while asking, so nothing was saved - pick the cell again and edit it"
  },
  {
    "ko": "묻는 사이 표가 바뀌어 지우지 않았습니다 — 행을 다시 고르세요",
    "ctx": "",
    "en": "The table changed while asking, so nothing was deleted - pick the row again"
  },
  {
    "ko": "바꾸기 전에 지금 데이터를 서버 폴더의 data 안에 따로 저장하므로, 그 파일로 다시 되돌릴 수 있습니다.",
    "ctx": "",
    "en": "The current data is saved separately in the server folder's data first, so you can restore it from that file again."
  },
  {
    "ko": "받는 동안에는 '업데이트하는 중' 카드의 [취소]로 멈출 수 있습니다.",
    "ctx": "",
    "en": "While it downloads you can stop it with [Cancel] on the 'Updating' card."
  },
  {
    "ko": "백업에서 되돌릴까요?",
    "ctx": "",
    "en": "Restore from the backup?"
  },
  {
    "ko": "서버 설정을 처음으로 되돌릴까요?",
    "ctx": "",
    "en": "Reset the server settings?"
  },
  {
    "ko": "이 칸을 저장할까요?",
    "ctx": "",
    "en": "Save this cell?"
  },
  {
    "ko": "자동 백업이 켜져 있어 그 전 데이터가 백업으로 남습니다 — 필요하면 [백업에서 되돌리기]로 되돌릴 수 있습니다.",
    "ctx": "",
    "en": "Automatic backup is on, so the data from before is kept in a backup - if needed you can bring it back with [Restore from backup]."
  },
  {
    "ko": "정말 처음으로 되돌릴까요?",
    "ctx": "",
    "en": "Really reset?"
  },
  {
    "ko": "지금 데이터(대화·기억·설정)를 고른 백업 파일의 내용으로 바꿉니다.",
    "ctx": "",
    "en": "The current data (chats, memories and settings) is replaced with the chosen backup file."
  },
  {
    "ko": "지금 업데이트할까요?",
    "ctx": "",
    "en": "Update now?"
  },
  {
    "ko": "지워지는 것: 모든 대화 기록과 대화 목록, 대화에서 뽑아낸 기억",
    "ctx": "",
    "en": "Deleted: all chat history and conversations, and the memories taken from chats"
  },
  {
    "ko": "처음으로 돌아가는 것: 고른 대화 모델·목소리 설정·캐릭터 이름과 컨셉을 포함한 서버 설정 전부",
    "ctx": "",
    "en": "Reset: every server setting, including the chosen chat model, the voice settings and the character name and concept"
  },
  {
    "ko": "처음으로 되돌리기",
    "ctx": "",
    "en": "Reset"
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 예전 확인 창 문장 11개를 지운다(− 11 — 마지막으로 남아 있던 "계속할까요?"도 이제 없어진다).

- [ ] **Step 7: 테스트가 통과하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `183 passed`(웹 계약 172·문구 게이트 11)

Run(저장소 루트): `$PY -m pytest scripts/i18n -q -p no:cacheprovider`
Expected: PASS — `44 passed`

이제 `Ui/web/js`의 `confirm(`·`prompt(`·`alert(`은 `dialog.js` 머리 주석의 낱말뿐이다 — Git Bash `grep -rn "confirm(\|prompt(\|alert(" OpenMascotAI_Server/Ui/web/js | grep -v "confirmDialog\|promptDialog"`가 그 한 줄만 보인다(정적 게이트는 Task 7).

자체 점검: Node 문법 검사 — `tabs/sql.js`·`tabs/sql/browser.js`·`tabs/update.js`.

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/sql.js OpenMascotAI_Server/Ui/web/js/tabs/sql/browser.js OpenMascotAI_Server/Ui/web/js/tabs/update.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py
git commit -m "feat(web): 데이터·업데이트 탭의 확인을 패널 안 창으로 — [백업에서 되돌리기](고른 파일은 사용자 데이터, 따로 저장하는 길), [대화 기록 모두 지우기]·[서버 설정 처음으로](두 번 — 지워지는 것·남는 것·지우기 전 백업, 마지막 창은 자동 백업이 켜졌을 때만 되돌릴 수 있다고), 개발자 도구 설정 칸 저장·행 삭제, [지금 업데이트], 창이 열린 동안 서버가 켜지거나 다른 작업·표 다시 읽기·업데이트 상태가 바뀌면 하지 않고 할 일 한 줄

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

---
### Task 7: 마무리 — 브라우저 기본 창 0건 게이트, 창을 여는 곳 수 고정, 다른 패널 안 창 문구 게이트('접속 코드'), 화면 확인·수집기

남은 것: ① 스펙 §9-2 "브라우저 기본 창 0건" — `Ui/web/js` 어디에도 `confirm(`·`prompt(`·`alert(` 호출이 없다(`window.` 붙은 것 포함, 주석·글자열은 빼고 — 괄호 균형 검사와 같은 걷어내기). 떠날 때의 브라우저 자체 경고(beforeunload)는 그대로임도 함께 고정한다. ② 창을 여는 곳 수를 파일마다 고정한다(34곳 — 새 창을 더하거나 빼면 이 표·실측 점검표·문구 게이트를 함께 보게), 창 글 함수(…Dialog 34개)는 모두 어딘가에서 창으로 열린다. ③ 다른 패널 안 창 — 진단 묶음 미리보기(`tabs/monitoring/diag_bundle.js`가 `modal.js` 창에 그린다)와 파일 고르기(`filepicker.js`)는 확인·입력 창이 아니지만 같은 패널 안 창이다. 홈 게이트가 "패널 안 창 단계에서 다시 본다"고 미뤄 둔 진단 묶음 미리보기를 이제 본다 — 안내 줄의 '접속 토큰'을 용어 사전의 '접속 코드'로(영어 "access token" → "access code"). 두 창이 아직 dialog.js의 바탕 잠금(inert)·Tab 가두기를 쓰지 않는 것은 `modal.js` 머리 주석에 후속으로 적는다(이 단계는 브라우저 기본 창을 바꾸는 범위). ④ 화면 확인과 수집기.

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/monitoring/diag_bundle.js` (안내 줄 '접속 코드')
- Modify: `OpenMascotAI_Server/Ui/web/js/modal.js` (머리 주석 — 확인·입력은 dialog.js, 후속)
- Modify: `OpenMascotAI_Server/Ui/web/i18n/en.json` (도구)
- Test: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`(끝에 덧붙이기), `OpenMascotAI_Server/tests/manager/test_basic_view_copy.py`(홈 게이트 주석, 끝에 덧붙이기)

- [ ] **Step 1: 게이트·고정 테스트 덧붙이기**

`OpenMascotAI_Server/tests/manager/test_web_ui_static.py` 끝에 덧붙인다(Edit 도구 — `WEB`·`_read`·`re`·`os`는 이 파일에 이미 있다):

test_web_ui_static.py 끝에 덧붙인다:

```python


# 패널 안 창으로 묻는 곳(계획 6) — 파일마다 창을 여는 수. 새 창을 더하거나 빼면 이 표와 실측 점검표를 함께 고친다(브라우저 기본 창 34곳을 바꾸고 합친
# 모델 삭제 확인을 더한 것 — main.js의 언어 저장 실패 alert는 창이 아니라 사이드바 알림이 됐다)
DIALOG_SITES = {"main.js": 6, "tabs/monitoring.js": 1, "tabs/llm/provider_mode.js": 2, "tabs/llm/api_view.js": 1, "tabs/llm/model_select.js": 1,
                "tabs/character.js": 1, "tabs/character/profiles.js": 5, "tabs/memory.js": 6, "tabs/library.js": 1, "tabs/devices/remote.js": 2,
                "tabs/sql.js": 5, "tabs/sql/browser.js": 2, "tabs/update.js": 1}


def _js_code(src):
    """주석과 글자열을 걷어낸 JS — 호출만 남긴다(괄호 균형 검사와 같은 규칙: 주소의 "https://"는 주석이 아니다)."""
    code = re.sub(r"(?<!:)//[^\n]*", "", src)
    code = re.sub(r"/\*.*?\*/", "", code, flags=re.S)
    code = re.sub(r"`(?:\\.|[^`\\])*`", "``", code, flags=re.S)
    code = re.sub(r'"(?:\\.|[^"\\\n])*"', '""', code)
    return re.sub(r"'(?:\\.|[^'\\\n])*'", "''", code)


def test_no_native_browser_dialogs_left():
    """스펙 2026-10-13 control-panel-ui §9-2 — 브라우저 기본 창 0건: Ui/web/js 어디에도 confirm(·prompt(·alert( 호출이 없다(window. 붙은 것 포함,
    주석·글자열은 빼고 본다). 확인·입력은 패널 안 창(dialog.js confirmDialog·promptDialog)이고, 페이지를 떠날 때의 브라우저 자체 경고
    (beforeunload)는 그대로다(main.js — 브라우저가 띄우는 창이라 대신할 수 없다)."""
    found = []
    for root, _dirs, names in os.walk(WEB):
        for n in names:
            if n.endswith(".js"):
                rel = os.path.relpath(os.path.join(root, n), WEB).replace(os.sep, "/")
                for m in re.finditer(r"(?<![\w$.])(?:window\s*\.\s*)?(confirm|prompt|alert)\s*\(", _js_code(_read(rel))):
                    found.append(f"{rel}: {m.group(0)}")
    assert not found, "브라우저 기본 창이 남았다 — dialog.js의 패널 안 창으로:\n" + "\n".join(found)
    main = _read("main.js")
    assert 'window.addEventListener("beforeunload", (e) => {' in main and 'e.returnValue = "";' in main, "떠날 때 경고는 브라우저 것 그대로"


def test_every_dialog_site_is_counted_and_every_builder_used():
    """패널 안 창을 여는 곳은 파일마다 위 표(DIALOG_SITES)만큼 — 다른 파일에 새 창이 생기거나 수가 바뀌면 여기서 알고 실측 점검표·문구 게이트를
    함께 본다. 창 글 만들기 함수(…Dialog)는 모두 어딘가에서 창으로 열린다(쓰이지 않는 창 글이 남지 않게)."""
    counts = {}
    builders = {}
    for root, _dirs, names in os.walk(WEB):
        for n in names:
            if not n.endswith(".js") or n == "dialog.js":
                continue
            rel = os.path.relpath(os.path.join(root, n), WEB).replace(os.sep, "/")
            src = _read(rel)
            sites = len(re.findall(r"\bawait (?:confirmDialog|promptDialog)\(", src))
            if sites:
                counts[rel] = sites
            for name in re.findall(r"^function (\w+Dialog)\(", src, re.M):
                builders[name] = (rel, src)
    assert counts == DIALOG_SITES, f"창을 여는 곳이 바뀌었다 — {counts}"
    assert sum(counts.values()) == 34
    for name, (rel, src) in builders.items():
        assert re.search(r"(?:confirmDialog|promptDialog)\(%s\(" % name, src), f"{rel}: {name}()을 여는 곳이 없다"
    assert len(builders) == 34, sorted(builders)
```


`OpenMascotAI_Server/tests/manager/test_basic_view_copy.py` — 홈 게이트 주석을 고치고(Edit 도구), 끝에 다른 패널 안 창 게이트를 덧붙인다:

test_basic_view_copy.py — 홈 게이트 주석(`HOME_WEB_FILES` 위):

바꾸기 전:
```python
# 미리보기(tabs/monitoring/diag_bundle.js — 묶음에 든 파일을 설명하는 창, 패널 안 창 단계에서 다시 본다)·그래픽카드 줄 공용
```
바꾼 뒤:
```python
# 미리보기(tabs/monitoring/diag_bundle.js — 묶음에 든 파일을 설명하는 창, 계획 6부터 아래 패널 안 창 게이트가 본다)·그래픽카드 줄 공용
```

test_basic_view_copy.py 끝에 덧붙인다:

```python


# 다른 패널 안 창(계획 6) — 진단 묶음 미리보기(tabs/monitoring/diag_bundle.js — modal.js의 창에 그린다)와 파일 고르기(filepicker.js)는 확인·입력 창이
# 아니지만 같은 패널 안 창이라 같은 규칙으로 본다(홈 게이트가 '패널 안 창 단계에서 다시 본다'고 미뤄 둔 것). 모듈을 통째로 — 한국어·영어.
OTHER_WINDOW_FILES = ("modal.js", "filepicker.js", "tabs/monitoring/diag_bundle.js")


def test_other_panel_windows_have_no_dev_terms():
    """진단 묶음 미리보기·파일 고르기 창(스펙 2026-10-13 control-panel-ui §5-1·§9-1)의 고정 문구에 금지어가 없다 — 한국어·영어(예전 미리보기의
    '접속 토큰' → 용어 사전의 '접속 코드')."""
    problems = []
    for rel in OTHER_WINDOW_FILES:
        scan = SCAN.scan_js(f"OpenMascotAI_Server/Ui/web/js/{rel}", (WEB_JS / rel).read_text(encoding="utf-8"))
        keys = sorted({key.ko for key in scan.keys})
        assert keys, f"{rel}: 고정 문구를 하나도 못 찾음 — 경로·추출 규칙 확인"
        problems += [p for k in keys for p in _check(f"web/{rel}", k)]
    assert not problems, "\n".join(problems)
```


- [ ] **Step 2: 테스트가 실패하는지 확인**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_basic_view_copy.py tests/manager/test_web_ui_static.py -q -p no:cacheprovider`
Expected: FAIL — `1 failed, 185 passed` — `test_other_panel_windows_have_no_dev_terms`만(실패 줄에 `web/tabs/monitoring/diag_bundle.js [ko] token-ko: '토큰'`과 `[en] token-en: 'token'`). 브라우저 기본 창 0건·창 수 고정은 Task 2~6이 이미 맞춰 두어 통과한다 — 다음 Step에서 잡는지 확인한다.

- [ ] **Step 3: 게이트가 잡는지 확인(일부러 넣었다가 되돌리기)**

ⓐ 브라우저 기본 창 0건 — `main.js`에 기본 창 호출을 잠깐 넣는다(Edit 도구):

바꾸기 전:
```js
function activeTab() {
  const btn = document.querySelector(".nav-btn.active");
```
바꾼 뒤:
```js
function activeTab() {
  window.confirm("probe");
  const btn = document.querySelector(".nav-btn.active");
```

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -k "no_native_browser_dialogs_left" -q -p no:cacheprovider`
Expected: FAIL — `1 failed, 173 deselected` — 실패 줄에 `main.js: window.confirm(`.

곧바로 되돌린다(Edit 도구):

바꾸기 전:
```js
function activeTab() {
  window.confirm("probe");
  const btn = document.querySelector(".nav-btn.active");
```
바꾼 뒤:
```js
function activeTab() {
  const btn = document.querySelector(".nav-btn.active");
```

ⓑ 창 뒤 다시 보기 꼴(Task 1) — `tabs/update.js`의 다시 보기 주석에서 표시 낱말을 잠깐 지운다(Edit 도구):

바꾸기 전:
```js
  // 창이 열린 동안 업데이트 상태가 바뀌었으면(ws update_status — 버튼이 꺼지거나 바쁨) 시작하지 않는다
```
바꾼 뒤:
```js
  // 업데이트 상태가 바뀌었으면(ws update_status — 버튼이 꺼지거나 바쁨) 시작하지 않는다
```

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py -k "every_dialog_rechecks" -q -p no:cacheprovider`
Expected: FAIL — `1 failed, 173 deselected` — 실패 줄에 `tabs/update.js:…: 창 뒤에 다시 보는 것(또는 까닭)이 없다`.

곧바로 되돌린다(Edit 도구):

바꾸기 전:
```js
  // 업데이트 상태가 바뀌었으면(ws update_status — 버튼이 꺼지거나 바쁨) 시작하지 않는다
```
바꾼 뒤:
```js
  // 창이 열린 동안 업데이트 상태가 바뀌었으면(ws update_status — 버튼이 꺼지거나 바쁨) 시작하지 않는다
```

`git diff --stat OpenMascotAI_Server/Ui/web/js/main.js OpenMascotAI_Server/Ui/web/js/tabs/update.js`가 아무것도 보이지 않아야 한다(되돌렸다 — Task 2·6 커밋 그대로).

- [ ] **Step 4: 진단 묶음 미리보기 문구와 `modal.js` 머리 주석**

diag_bundle.js — `previewBody`:

바꾸기 전:
```js
    note(t("대화 기록과 기억, API 키·접속 토큰 값은 들어가지 않습니다. 로그 속 대화 문장은 <대화 가림>, 이름·컨셉 같은 개인 설정은 <설정됨>, 비밀값처럼 보이는 글은 <비밀값>, 경로 속 사용자 폴더 이름은 <사용자>로 가려집니다(노란 표시).")),
```
바꾼 뒤:
```js
    note(t("대화 기록과 기억, API 키·접속 코드 값은 들어가지 않습니다. 로그 속 대화 문장은 <대화 가림>, 이름·컨셉 같은 개인 설정은 <설정됨>, 비밀값처럼 보이는 글은 <비밀값>, 경로 속 사용자 폴더 이름은 <사용자>로 가려집니다(노란 표시).")),
```


modal.js — 머리 주석:

바꾸기 전:
```js
// 부르는 곳: tabs/monitoring/diag_bundle.js(진단 묶음 미리보기).
```
바꾼 뒤:
```js
// 부르는 곳: tabs/monitoring/diag_bundle.js(진단 묶음 미리보기). 확인·입력(예전 브라우저 기본 창)은 이 모듈이 아니라 dialog.js의 패널 안 창이다 —
// 창이 떠 있는 동안 바탕을 잠그는(inert)·Tab을 창 안에 가두는 규칙은 아직 dialog.js에만 있다(후속).
```


- [ ] **Step 5: 번역 표에 새 문구 영어 넣기**

Run(저장소 루트, 환경 변수 `PYTHONIOENCODING=utf-8` — 작업 환경 참고): `$PY scripts/i18n/i18n_scan.py sync`

그다음 저장소 밖(스크래치 폴더)에 아래 내용의 `fill_6_task7.json`을 Write 도구로 만든다(문맥 번역이 있어 `[{"ko", "ctx", "en"}]` 목록 모양 — 문맥이 없는 줄은 `"ctx": ""`).

```json
[
  {
    "ko": "대화 기록과 기억, API 키·접속 코드 값은 들어가지 않습니다. 로그 속 대화 문장은 <대화 가림>, 이름·컨셉 같은 개인 설정은 <설정됨>, 비밀값처럼 보이는 글은 <비밀값>, 경로 속 사용자 폴더 이름은 <사용자>로 가려집니다(노란 표시).",
    "ctx": "",
    "en": "Chat history, memories and the values of API keys and the access code are not included. Conversation text in the logs becomes <대화 가림>, personal settings such as names and the concept become <설정됨>, secret-looking text becomes <비밀값>, and the user-folder name in paths becomes <사용자> (highlighted in yellow)."
  }
]
```

Run: `$PY scripts/i18n/i18n_scan.py fill web <위 파일 경로>`
Run: `$PY scripts/i18n/i18n_scan.py missing web`
Expected: `[]`

`sync`는 예전 안내 줄 1개를 지운다(− 1).

- [ ] **Step 6: 테스트 전체(웹 계약·문구 게이트·번역·관련 서버 테스트)**

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/manager/test_web_ui_static.py tests/manager/test_basic_view_copy.py -q -p no:cacheprovider`
Expected: PASS — `186 passed`(웹 계약 174·문구 게이트 12)

Run(`OpenMascotAI_Server` 폴더에서): `$PY -m pytest tests/runtime/test_openmascotai.py -q -p no:cacheprovider`
Expected: PASS — `48 passed`

Run(저장소 루트): `$PY -m pytest scripts/i18n scripts/ui -q -p no:cacheprovider`
Expected: PASS — `135 passed, 1 skipped`(번역 게이트 44개 포함, playwright가 없는 환경이라 1개 건너뜀)

서버 테스트 전체는 CPU를 오래 쓰므로(이 PC의 멈춤 이력) 이 단계의 커밋 뒤 한 번만, 다른 무거운 작업이 없을 때 돌린다: `$PY -m pytest -q -p no:cacheprovider -x`(`OpenMascotAI_Server` 폴더) — 실패가 있으면 이 계획이 고친 파일과 관련된 것인지 먼저 본다.

자체 점검: Node 문법 검사 — `tabs/monitoring/diag_bundle.js`·`modal.js`.

- [ ] **Step 7: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/monitoring/diag_bundle.js OpenMascotAI_Server/Ui/web/js/modal.js OpenMascotAI_Server/Ui/web/i18n/en.json OpenMascotAI_Server/tests/manager/test_web_ui_static.py OpenMascotAI_Server/tests/manager/test_basic_view_copy.py
git commit -m "test(web): 브라우저 기본 창 0건 게이트(주석·글자열 빼고, 떠날 때 경고는 그대로)와 창을 여는 곳 34곳 고정, 다른 패널 안 창(진단 묶음 미리보기·파일 고르기) 문구 게이트 — 미리보기 안내 '접속 토큰' → '접속 코드', modal.js 머리 주석(바탕 잠금·Tab 가두기는 후속)

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
```

- [ ] **Step 8: 관리 서버를 새 코드로 띄워 창 확인**

실제 관리 패널(`openmascotai.py`, 3990~4009)과 겹치지 않게 **3986** 포트를 쓴다. 먼저 비어 있는지 본다(PowerShell): `Get-NetTCPConnection -LocalPort 3986 -State Listen -ErrorAction SilentlyContinue` — 결과가 없어야 한다. 기동 점검을 끈 확인용 실행기를 저장소 밖(자기 스크래치 폴더)에 Write 도구로 만든다(5d Task 6의 것과 같다). **끌 때는 띄울 때 받은 프로세스 번호(PID)만 쓴다** — 다른 작업도 같은 이름(`probe_run_manager.py`)의 실행기를 띄우므로 스크립트 이름으로 골라 끄면 남의 확인 서버까지 꺼진다.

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

브라우저로 확인한다(개발자 도구 콘솔을 열어 둔다). **이 서버는 실제 데이터를 쓴다 — 창은 열어 보고 [취소]·Esc·바깥 누르기로만 닫는다. 창의 하는 일 버튼은 누르지 않는다**(작업 환경의 '안전·개인정보' — 하는 일 쪽은 계획을 검증할 때 스크래치 복사본에서 가짜 응답으로 확인했다, 아래 검증 기록).
- `http://127.0.0.1:3986/?view=simple&lang=ko` — 데이터 탭 [대화 기록 모두 지우기]: 창이 화면 가운데 뜨고(뒤 화면은 어둡게, 배치는 그대로), 제목 "대화 기록을 모두 지울까요?"·목록(지워지는 것·남는 것·지우기 전 백업 줄)·[취소]·빨간 [계속하기], 포커스는 [취소]. Tab·Shift+Tab이 창 안 두 버튼만 돈다. 뒤 화면의 버튼은 눌리지도 Tab으로 가지도 않는다. Esc → 창이 닫히고 포커스는 [대화 기록 모두 지우기]. [서버 설정 처음으로]도 열었다가 바깥(어두운 곳)을 눌러 닫는다. 캐릭터 탭 '캐릭터 이름' 칸에 글자 하나를 더해 미적용으로 만든 뒤 사이드바 [변경 취소] → 빨간 "적용하지 않은 변경을 버릴까요?" → [취소](칸 그대로), 언어 버튼 → "언어를 바꿀까요?" → [취소], [프로그램 종료] → "프로그램을 종료할까요?"(목록에 "적용하지 않은 설정 변경이 있습니다 — …") → [취소]. 입력 창은 실제 대화 제목이 보이는 기억 탭 대신 개발자 도구 콘솔에서 가짜 글로 연다(개인정보 — 기억 탭의 [이름 바꾸기]는 계획 검증 때 가짜 데이터로 확인했다): `const m = await import("/js/dialog.js"); await m.promptDialog({ title: "입력 창 시험", label: "새 이름(1~40자)", value: "시험 이름", maxLength: 40, confirm: "이름 바꾸기" });` — 입력 칸을 한 번 눌러 키보드를 페이지로 가져온다. 칸에 "시험 이름"이 있고 40자 넘게 들어가지 않으며, Enter는 그 글을, Esc는 `null`을 돌려준다(콘솔에 찍힌다). 마지막으로 [변경 취소] → [변경 버리기] — 하는 일 버튼 가운데 이것 하나만 누른다(저장된 설정을 다시 불러올 뿐 데이터·설정 파일에는 아무것도 쓰지 않는다 — 만든 미적용을 되돌린다).
- `http://127.0.0.1:3986/?view=simple&lang=en` — 같은 창이 영어로(Delete all chat history? · Cancel · Continue, Discard the unapplied changes? · Discard changes, Change the language? · Change language, Quit the program? · Quit).
- Windows 설정 '애니메이션 효과'를 끈 화면(움직임 줄이기)에서는 창이 효과 없이 바로 나타난다(선택).
- 브라우저 기본 창(주소가 찍힌 회색 창)은 어디서도 뜨지 않는다. 페이지를 떠날 때의 브라우저 경고(미적용이 있을 때 탭을 닫으려 하면)만 그대로다.

- [ ] **Step 9: 금지어 0건 확인(수집기)**

Run(저장소 루트 — uv 경로는 작업 환경 참고. 이 PC의 크로미움(1243)과 맞는 playwright를 고정한다):
`uv run --quiet --offline --with "playwright==1.63.0" python scripts/ui/collect_panel.py --base-url http://127.0.0.1:3986 --out .superpowers/ui-audit/after-6.json`

Expected: 종료 코드 0 — 패널 전체 기본 보기(한국어·영어)에 금지어 0건(5d 끝과 같다 — 수집기는 창을 열지 않는다, 창 글은 Task 1·7의 문구 게이트가 본다). 2(`수집 실패 (…)`)면 3986 서버가 떠 있고 첫 화면이 다 그려지는지 확인해 한 번 더, 그래도 2면 멈추고 그 줄을 보고한다.

- [ ] **Step 10: 관리 서버 끄기**

Step 8에서 적은 PID만 끈다(PowerShell): `Stop-Process -Id <Step 8의 PID> -Force -Confirm:$false`.
PID를 잃었으면 명령 줄에 **자기 스크래치 폴더 경로**와 `--port 3986`이 모두 든 프로세스만 확인한 뒤 그 번호를 끈다 — `Get-CimInstance Win32_Process -Filter "Name='python.exe'" | Where-Object { $_.CommandLine -like '*<스크래치 폴더>*probe_run_manager.py*--port*3986*' } | Select-Object ProcessId, CommandLine`. 스크립트 이름만으로 고르지 않는다.
그 뒤 `Get-NetTCPConnection -LocalPort 3986 -State Listen -ErrorAction SilentlyContinue` 결과가 없어야 한다.

---
## 이 계획에서 정한 것(스펙이 정하지 않은 부분)

- **Task 나눔(7개)**: 창 하나와 게이트(Task 1) → 사이드바·홈(Task 2) → 대화 모델 탭(Task 3, 합친 모델 삭제 확인 새로) → 캐릭터·기억(Task 4) → 다운로드·기기 연결(Task 5) → 데이터·업데이트(Task 6) → 0건 게이트·마무리·확인(Task 7). Task마다 그 영역의 옛 계약 테스트를 새 창 꼴로 고친다(옛 테스트가 `window.confirm(`을 문자 그대로 보던 곳이 많다). 10개를 넘지 않아 계획을 나누지 않았다.
- **창의 꼴**: 약속(Promise)으로 답하는 함수 둘 — 예전 한 줄을 await 한 줄로 바꿀 수 있게. 창 글은 부르는 모듈의 …Dialog 함수가 만든다(`{title, items, confirm, cancel?, danger?, fallback?}` + 입력 창 `label·value·maxLength`) — 글이 한 함수에 모여 문구 게이트가 자동으로 찾고, 부르는 곳은 짧게 남는다. 본문은 늘 목록(한 줄뿐이면 글머리 없이 — CSS), 시안 panel-d.html의 꼴.
- **창 틀**: `#modal-root`(파일 선택기·진단 묶음 미리보기 — innerHTML로 통째로 갈아 끼운다)와 따로 `#dialog-root`를 둔다 — 같은 틀을 쓰면 미리보기 위에서 묻는 일이 생길 때 서로 지운다. z-index 110(> 100).
- **한 번에 하나 = 줄 서기**(거절하지 않는다): 브라우저 기본 창은 페이지를 멈춰 두 번째 질문이 앞 창이 닫힌 뒤에야 생겼다 — 줄 서기가 같은 결과다. 거절(바로 '아니오')은 프로필 불러오기 뒤 "지금 다시 시작할까요?"처럼 앞 요청이 끝난 뒤 묻는 곳에서 사용자가 대답한 적 없는 '아니오'가 된다.
- **역할**: 확인은 `alertdialog`(대답이 필요한 끼어드는 창), 입력은 `dialog`. 첫 포커스 — 지우거나 버리는 창은 [취소](실수로 Enter를 눌러도 안전), 입력 창은 입력 칸(글을 골라 둔다 — 바로 덮어쓸 수 있게), 그 밖은 하는 일 버튼.
- **키·마우스**: Esc와 바깥 누르기(어두운 바탕에서 눌렀다 뗀 것만 — 입력 칸에서 글을 고르다 바탕에서 뗀 것은 닫지 않는다)는 취소, 입력 칸 Enter는 하는 일 버튼, 한글 조합 중(`isComposing`)의 Enter·Esc는 조합 몫, 누르고 있던 Enter·Space의 반복은 막는다(Enter를 누른 채로 있으면 창을 연 키가 창의 버튼까지 누를 수 있다 — 하는 일 버튼에 포커스가 가는 창에서 위험하다).
- **포커스 돌려주기**: 연 요소 → (표를 다시 그렸으면) 같은 행·같은 동작(`row_focus.js`를 그대로 쓴다) → `fallback`(부르는 쪽이 정함 — 받기 [취소] 창은 그 줄의 [받기], 컨셉 창은 [서버 잠시 멈추기]) → 카드 제목 → 탭 첫 제목 → 지금 탭의 사이드바 버튼. 연 곳이 사이드바(설정 적용 등)면 카드가 없어 사이드바 버튼으로 간다. 답을 넘기기 전에 돌려주므로, 하는 일이 버튼을 숨기거나 끄는 곳은 그 뒤에 부르는 쪽이 옮긴다(API 키 [삭제] → 키 칸, [합친 모델 삭제] → 짝 버튼·분할 방식 칸·카드 제목 — 예전에도 body로 떨어지던 곳을 이번에 고쳤다).
- **빨강**: 지우거나 덮거나 버리는 일 — 삭제 모두, 초기화 둘(두 창 모두), 되돌리기, 덮어쓰기, 프로필 불러오기(지금 캐릭터 설정을 덮는다), [변경 취소]·언어(적용하지 않은 변경을 버린다), 설정 칸 저장(저장해도 적용하지 않은 변경을 잃는다), 받기 취소, 접속 코드 새로 만들기·끄기, 종료. 파랑 — 저장하고 다시 시작·지금 다시 시작·처리 방식 전환·[저사양]·[원래대로]·컨셉 새로 만들기([이전 글로 되돌리기]가 있다)·[그래도 시작]·[지금 업데이트]·적용된 설정으로 저장.
- **버튼 이름**: [취소]가 기본이고, 창의 취소가 헷갈리는 곳만 따로 — 받기 취소 창은 [계속 받기]·[받기 취소], 다시 시작을 묻는 창(저장 뒤·프로필 불러온 뒤)은 [나중에 하기](저장은 이미 끝났다 — '취소'는 저장을 취소하는 것처럼 읽힌다). 두 번 묻는 창의 첫 창은 [계속하기].
- **창 뒤 다시 보기**: 브라우저 기본 창과 달리 창이 열린 동안 페이지가 돈다 — 부르는 곳마다 그 함수가 창 앞에서 본 전제를 다시 보고(5d 최종 검토), 바뀌면 그 자리 결과 줄(그 탭의 원래 결과 자리 — main.js·프로필·다운로드·기기 연결은 사이드바 알림, 기억·데이터·업데이트·개발자 도구는 카드 결과 줄)에 "묻는 사이 …(이/가) 바뀌어 …하지 않았습니다 — 할 일" 꼴 한 줄을 두고 그만둔다. 화면이 이미 까닭을 보이는 곳은 조용히 그만둔다(컨셉 — 막힘 줄과 [서버 잠시 멈추기]가 이미 보인다, 홈 [시작] — 상태 카드가 켜는 중을 보인다). 다시 볼 것이 없는 곳(바탕이 inert라 그 상태를 바꿀 길이 없고 배경 갱신도 없는 곳 — [변경 취소]·언어·종료·저사양·원래대로·API 키·프로필(불러온 뒤 다시 시작 창 말고)·접속 코드·초기화 첫 창)은 그 까닭을 "창이 열린 동안" 주석으로 적는다 — 웹 계약 테스트가 모든 부르는 곳에서 그 주석을 본다(Task 1).
- **다시 시작을 묻는 두 창은 같은 규칙**: 저장 뒤 다시 시작(main.js)과 프로필을 불러온 뒤 다시 시작(profiles.js)은 같은 제목·버튼이고, 답을 받은 뒤 상태 프레임(ws `status`)의 마지막 값으로 다시 본다 — 그사이 이미 다시 시작 중이면 그것이 반영하고, 꺼졌으면 다음에 켤 때 반영된다고 알리고 다시 시작을 보내지 않는다(서버의 다시 시작은 꺼진 서버도 켠다 — 그사이 끈 서버를 되살리지 않게). 프로필 쪽은 상태를 아직 모르면(첫 프레임 전) 예전처럼 보낸다(main.js는 부팅 때부터 상태 프레임을 받는다).
- **창 안의 대괄호**: 지금 화면에 있거나 그 일 뒤에 바로 나오는 버튼 이름만 — 컨셉 창의 [이전 글로 되돌리기](만든 뒤), 저사양 창의 [변경 취소](바꾼 뒤), 합친 모델 창의 [합친 모델 만들기](지운 뒤 텐서 병렬이면), 접속 코드 끄기 창의 [만들기](끈 뒤). 창 자신에게도 [취소]가 있어 다른 곳의 [취소]는 자리를 밝힌다 — [지금 업데이트] 창은 "받는 동안에는 '업데이트하는 중' 카드의 [취소]로 멈출 수 있습니다".
- **처리 방식 전환의 다시 보기**: 창이 "저장하면 서버를 다시 시작합니다"(켜짐)나 "다음에 서버를 켤 때부터 적용됩니다"(꺼짐)를 말했으므로, 그사이 서버가 켜지거나 꺼졌으면 사용자가 동의한 것과 결과가 달라진다 — 바꾸지 않고 다시 누르게 한다.
- **언어 저장 실패(예전 `alert`)**: 창이 아니라 main.js의 다른 결과와 같은 사이드바 알림·System 로그(결과는 한 곳 — 알림만으로 충분한 실패라 끼어드는 창을 띄우지 않는다).
- **두 번 묻기 그대로**: [대화 기록 모두 지우기]·[서버 설정 처음으로]·[직접 적은 기억 모두 지우기]는 예전처럼 두 번 묻는다(동작 그대로). 마지막 창의 '되돌릴 수 있는지'는 자동 백업 켜짐 여부대로 바로잡았다(예전에는 켜져 있어도 "되돌릴 수 없습니다").
- **정직한 '사라지는 것'**: 새로 읽는 창은 `dirty.js`가 아는 "[설정 적용]을 누르지 않은 설정 변경"만 말한다(그 밖의 저장하지 않은 입력은 아직 셀 수 없다 — 저장 방식 단계 §5-2). 버리는 것 자체가 일인 [변경 취소]·언어 창만 "저장하지 않은 다른 입력(기억 탭에서 쓰던 글 등)도 사라집니다"를 늘 붙인다(새로 읽으면 사실이다).
- **네이티브 창 X 확인(pywebview, `openmascotai.CLOSE_TEXTS`)**: 브라우저 창이 아니라 그대로 두되, 웹 종료 창과 같은 문장이라는 계약(정적 테스트)에 따라 서버 줄을 함께 고쳤다("· 메인 서버가 실행 중입니다 — …" → "· 서버가 켜져 있습니다 — 종료하면 서버도 멈추고 …"). 웹 창은 본문 목록이라 "· "를 뗀 같은 문장.
- **대화 이름 바꾸기**: 입력 칸 `maxlength` 40이 상한을 지킨다(예전 5c는 보내기 전에 "40자까지" 알림 — 이제 넣을 수 없다). 제목 없는 대화의 칸은 빈 칸(자동 제목을 막지 않게 — 5c 규칙 그대로).
- **대화 삭제 창**: 지금 대화면 다음 말이 어디로 이어지는지 한 줄(서버 `_ensure_current_session` — 가장 최근 대화, 없으면 새 대화).
- **개발자 도구 행 삭제 창**: "logs 표에서 3번 행(대화 한 줄)" — 고급 화면이라 표 이름은 그대로, 'pk'만 번호로(창 글은 모두 같은 문구 게이트를 지난다).
- **[합친 모델 삭제] 창**: 크기는 상태 조회가 준 `size_text`(파일이 맞을 때만), 다시 만드는 시간은 줄 풍선(`MERGE_TITLE`)과 같은 "27B 모델 기준 10분 안팎".
- **문구 게이트**: …Dialog 함수를 `Ui/web/js` 전부에서 자동으로 찾고, 그 함수가 부르는 같은 파일 함수(한 단계 — `backupItem`·`restartCostText`·`rowTitle` 등)의 글도 본다. 금지어 규칙에 없는 '관리 서버'(영어 'management server')와 동사가 아닌 버튼('확인'·'예'·'아니오'·'OK')도 잡는다. 고급 화면에서만 뜨는 창(개발자 도구·합친 모델)도 같은 규칙. 다른 패널 안 창(진단 묶음 미리보기·파일 고르기)은 통째로(Task 7).
- **정적 게이트**: 브라우저 기본 창 0건은 주석·글자열을 걷어낸 코드에서 `confirm(`·`prompt(`·`alert(`(앞에 `window.`만 허용, 다른 객체의 같은 이름 메서드는 아니다)을 찾는다. 창을 여는 곳은 파일마다 수를 고정(34) — 늘거나 줄면 이 표와 실측 점검표를 함께 고친다.
- **움직임**: 나타나는 효과는 바탕의 120ms 밝아짐 하나(`prefers-reduced-motion: no-preference` 안에서만).
- **영어**: Cancel(기존)·Continue·Delete·Delete all·Overwrite·Load·Restore·Reset·Save·Save and restart·Restart now·Later·Discard changes·Change language·Quit·Start anyway·Switch to the external service·Switch to this computer·Switch to low spec·Create new·Turn off·Cancel download·Keep downloading·Update now·Save the applied settings·Rename conversation. 대시는 " - ".
- 확인용 관리 서버 포트는 3986(실제 패널 3990~4009와 겹치지 않게 — 5d 확인과 같은 번호), PowerShell `Start-Process -PassThru`로 띄우고 PID로만 끈다.

## 이 단계가 하지 않는 것(다음 단계·후속)

- **저장 방식(스펙 §5-2) — 다음 단계(계획 7)**: [키 저장] 없애기, 로컬/API 전환은 고르기만 하고 [설정 적용] 때 창으로 알리기, 바뀐 것이 없으면 [설정 적용] 꺼짐, 저장하지 않은 입력(기억 메모·기억 고치기·프로필 이름 등)의 탭 점·떠날 때 묻기. **그때 다시 고칠 창 글**: `modeDialog`(적용할 때 뜨는 창으로 옮긴다 — "[설정 적용]을 누르지 않은 다른 설정 변경도 함께 저장됩니다"·"저장하면 서버를 다시 시작합니다" 줄과 제목·버튼 [외부 서비스로 바꾸기]가 바뀐다), 새로 읽는 창들(`revertDialog`·`languageDialog`·`exitDialog`·`loadDialog`·`restoreBackupDialog`·`resetSettingsDialog`·`settingsCellDialog`·`applyDialog`)의 "[설정 적용]을 누르지 않은 설정 변경"·"저장하지 않은 다른 입력(기억 탭에서 쓰던 글 등)" — 저장하지 않은 입력을 셀 수 있게 되면 무엇이 사라지는지 이름으로, `saveAppliedDialog`(스펙 §5-2의 '프로필로 저장' 안내와 맞춘다). `deleteKeyDialog`는 [키 저장]을 부르지 않아 그대로 맞다. 이 단계에서 그대로 둔 [설정 적용] 포커스(저장하는 동안 버튼이 꺼져 포커스가 body로 — 5a 최종 검토 메모)도 그때.
- **다른 패널 안 창의 접근성**: 진단 묶음 미리보기(`modal.js`)·파일 고르기(`filepicker.js`)는 아직 바탕 inert·Tab 가두기·사라진 연 요소의 대신 자리를 쓰지 않는다(파일 고르기는 role="dialog"도 없다). dialog.js의 도우미를 꺼내 함께 쓰게 하는 것은 후속(이 단계는 브라우저 기본 창을 바꾸는 범위 — 문구만 게이트에 넣었다).
- **확인 줄이기(사용자 결정)**: 공통 설계 §6-2 "확인은 되돌릴 수 없는 동작에만" — [저사양]·[원래대로]·컨셉 새로 만들기는 되돌릴 수 있는데 확인이 있고, 초기화 셋은 두 번 묻는다. 이 단계는 동작을 바꾸지 않았다 — 줄일지 사용자가 정한다.
- **부팅 실패 카드 글(main.js `showBootFailure`)**: 사유가 없을 때 "관리 서버가 응답하지 않습니다."와 관리 패널에 닿지 못했을 때의 안내 "관리 패널 창(openmascotai.py)이 켜져 있는지 확인한 뒤 [다시 시도]를 누르세요."가 api.js의 쉬운 줄("관리 패널과 연결이 끊겼습니다 — 관리 패널 창을 다시 열어 보세요")과 다른 말을 한다(5d 최종 검토 메모) — 창·알림이 아니라 이 단계에서 고치지 않았다(여러 탭을 함께 보는 전역 문구 단계에서).
- main.js 설정 저장 결과 줄의 "(API 모드는 모델 로딩이 없어 빠릅니다)" — 창이 아니라 그대로(저장 방식 단계에서 결과 줄을 다시 쓴다).
- 캐릭터 앱(덩어리 2)의 확인 카드(내 목소리 등록 삭제 등 — 공통 설계 §6-2).
- 설명서(덩어리 3): 확인 창을 그린 그림·글(`docs/manual/{ko,en}/server/*.md`의 "확인 창이 뜨면 [확인]" 꼴 안내, 데이터 탭 초기화 두 번 묻기, [합친 모델 삭제] 확인), `SHOTLIST.md` — **설명서를 고치기 전에는 배포하지 않는다.**
- 실측 점검표(사용자): 실제 pywebview(WebView2) 창에서 창 34곳을 한 번씩 — 바탕이 눌리지 않는지·Tab이 창 안에서만 도는지·Esc·바깥 누르기·포커스 돌아오는 곳, 화면 낭독기(NVDA)가 제목과 본문 목록을 읽는지(alertdialog), Windows '애니메이션 효과' 끔에서 효과 없음, 실제 서버로 하는 일 버튼(실제 데이터 — 백업을 먼저 만들어 두고): [대화 기록 모두 지우기](자동 백업 켜짐·꺼짐 두 창 글), [서버 설정 처음으로], 프로필 불러오기 → [지금 다시 시작], 받기 [취소], 접속 코드 새로 만들기·끄기, [합친 모델 삭제](텐서 병렬 서버 PC), [지금 업데이트]·[프로그램 종료]·네이티브 창 X의 새 문장.

## 계획 검증 기록(2026-10-16)

- 시작 상태: 5d 끝 HEAD `1cc7b4b9`의 복사본(웹 계약 162·문구 게이트 10·번역 게이트 44·`tests/runtime/test_openmascotai.py` 48·`scripts/i18n`·`scripts/ui` 135 + 1 건너뜀, 웹 번역 표 1569개, 패널 전체 기본 보기 금지어 0건 — 5d 끝 수집). 브라우저 기본 창은 `Ui/web/js`에 34곳(`confirm` 32·`prompt` 1·`alert` 1, 파일 12개 — `memory.js`의 주석 속 낱말 한 줄은 빼고 셌다). 코드는 스크래치 git 저장소에 Task마다 커밋하며 먼저 쓰고(`t0`~`t7`), 계획의 편집은 그 커밋 차이에서 만들었다(같은 파일의 편집은 위에서 아래로, '바꾸기 전'은 그 시점에 정확히 한 번 나올 때까지 앞뒤 줄을 붙이고 빈 줄로 시작하거나 끝나지 않게 했다. 파일 끝에 붙는 것은 덧붙이기, 새 파일은 `js/dialog.js` 하나, 통째로 다시 쓰는 파일은 없다, 번역 표는 도구로).
- 재생(`verify_plan.py --node`와 `--redfull`, 5d 끝 복사본): 편집 129곳(Task 7의 일부러 넣었다가 되돌리는 4곳 포함)·새 파일 1·덧붙이기 11·번역 6번 — 편집은 모두 그 시점에 줄 단위로 정확히 한 번 나왔고 `\u`가 든 줄은 없다. 빨간 단계는 적힌 수만큼 실패하고, 파일 전체를 돌려도 실패하는 테스트가 같다(Task 1 4개, Task 2 14개(웹 계약 12·네이티브 창 2), Task 3 3개, Task 4 5개, Task 5 4개, Task 6 4개, Task 7 1개 + 일부러 넣은 두 곳이 각각 1개 — 실패 줄 `main.js: window.confirm(`·`tabs/update.js:…: 창 뒤에 다시 보는 것(또는 까닭)이 없다`). 초록 단계 통과 — 웹 계약 162 → 166 → 168 → 169 → 170 → 171 → 172 → 174, 문구 게이트 10 → 11 → 12, 번역 게이트 44(매 Task, `missing web` = `[]`, 웹 번역 표 1569 → 1590 → 1604 → 1625 → 1632 → 1644 → 1644개 — `sync`의 − 25·3·14·2·11·1은 예전 확인 창 문장), 네이티브 창 테스트 48(Task 2·7), `scripts/i18n`·`scripts/ui` 135 + 1 건너뜀. Task마다 고친 JS의 Node ESM 문법 검사 통과(20개 파일). 끝 상태는 스크래치 저장소의 Task 7 커밋과 파일 단위로 같다(`diff -r`).
- 실제 저장소: 확인 시점 HEAD `1cc7b4b9`(이 계획의 기준과 같다 — `git archive`가 복사본과 파일 단위로 같다)에 테스트 없이 다시 적용 — 편집 129곳이 모두 맞았고 끝 상태가 Task 7 커밋과 같다. 실행 때는 작업 환경의 규칙대로 실제 HEAD에서 다시 확인한다.
- Task마다 브라우저 확인(`smoke_tasks.py` — 계획을 그 Task까지 다시 적용한 복사본마다 포트 3986에 관리 서버 하나·헤드리스 브라우저 하나, 새 데이터, 띄울 때 받은 PID로만 끄고 일곱 번 모두 끈 뒤 포트가 비었다. 확인은 누적이다 — 그 Task까지 생긴 창을 모두 다시 본다. **모든 POST·PUT·DELETE는 브라우저 안에서 가짜로 답해 스크래치 서버에도 닿지 않았다**, 대화 제목·기억·프로필·파일 이름은 가짜 데이터): 일곱 번 모두 네 보기(기본·고급 × 한국어·영어)에서 탭 10개(고급 11개)가 열리고 실패 카드 0·페이지 오류 0·확인 오류 0·브라우저 기본 창 0(떠날 때 경고만 — 새로 읽기·다음 확인으로 넘어갈 때 미적용이 남은 경우). 콘솔 오류는 일부러 만든 실패 응답(409·500)뿐.
  - Task 1 — 창 하나 79가지 통과(아래 '창' 줄). 모은 글 4개 금지어 0.
  - Task 2 — 누적 220가지 통과(사이드바·홈 다섯 확인), 모은 창 글 168개 금지어 0. 브라우저 안에서 답한 요청: `PUT /api/config`·`POST /api/server/restart`·`POST /api/server/start`·`POST /api/shutdown`·`PUT /api/ui-language`·`POST /api/ui/dirty`·`POST /api/llm/vram-estimate`.
  - Task 3 — 누적 299가지(+ 저사양·API 키·합친 모델), 모은 글 234개 금지어 0. + `DELETE /api/llm/api-key`·`POST /api/llm/lora-merge/delete`.
  - Task 4 — 누적 468가지(+ 컨셉·프로필·기억), 모은 글 398개 금지어 0. + `POST /api/character/generate`·`POST /api/character-profiles`(두 번째는 overwrite)·`POST /api/character-profiles/load`·`DELETE /api/character-profiles`·`PUT /api/sessions/2`·`DELETE /api/memory/facts/11`·`POST /api/memory/clear`.
  - Task 5 — 누적 523가지(+ 받기 취소·접속 코드), 모은 글 450개 금지어 0. + `POST /api/downloads/LlamaCpp/cancel`·`PUT /api/access-token`·`DELETE /api/access-token`.
  - Task 6 — 누적 665가지(+ 되돌리기·초기화·개발자 도구·업데이트), 모은 글 610개 금지어 0. + `POST /api/db/import`·`POST /api/db/clear-logs`·`POST /api/db/reset-settings`·`POST /api/db/browse/update`·`POST /api/db/browse/delete-row`·`POST /api/update/apply`.
  - Task 7 — 누적 665가지 그대로 통과(18가지 확인 — 창을 여는 34곳 모두), 모은 글 610개 금지어 0, 브라우저 안에서 답한 쓰기 요청 25가지.
  - (Task 1~4와 Task 5~7은 두 번에 나눠 돌렸다 — Task 5·6의 창 글 두 줄을 다듬은 뒤 Task 5부터 다시. Task 1~4의 재생은 그 편집과 겹치지 않는다.)
- 창(Task 1 — 시험용 창을 페이지에서 직접 열어): 역할 `alertdialog`/`dialog`·`aria-modal`·제목 이름·본문 목록 설명(목록이 없으면 `aria-describedby` 없음), 기본 [취소] 이름, 빈 줄 건너뛰기, 사용자 글은 `data-user-text`로 글 그대로(HTML로 해석되지 않음), 노란 줄, 창이 떠도 뒤 배치가 움직이지 않음, Tab·Shift+Tab은 창 안에서만, 바탕에 포커스가 가지 않고(inert) 닫으면 풀림, Esc·바깥 누르기는 취소, 창 안에서 시작해 바탕에서 끝난 끌기는 닫지 않음, Enter는 하는 일 버튼, 입력 창은 글을 골라 두고 Tab이 입력 칸까지 돌며 Enter는 글·Esc는 null, 한글 조합 중 Esc는 닫지 않음, 누르고 있던 Enter의 반복은 창을 닫지 않음, 닫은 뒤 포커스는 연 버튼 → (사라지거나 꺼지면) 카드 제목 → (연 곳이 없으면) 지금 탭 버튼, 표를 다시 그려도 같은 행의 같은 동작, 한 번에 하나(앞 창이 닫히면 다음 창, 답은 차례대로), 움직임 줄이기면 효과 없음·평소엔 나타나는 효과. 한국어·영어.
- 부르는 곳마다(키보드로 열고 한국어·영어): 제목·목록·버튼 이름·빨강·첫 포커스, [취소]·Esc → 요청 없음·포커스는 연 버튼, 하는 일 버튼 → 예전과 같은 요청(위 목록). **창이 열린 동안 상태를 바꿔 본 곳**(상태 프레임·진행 메시지·배경 다시 읽기를 브라우저에서 밀어 넣음 — 모두 요청을 보내지 않고 그 자리에 까닭 한 줄, 포커스는 body가 아니다): [설정 적용](그사이 다시 시작이 시작됨 → 저장하지 않음), 저장 뒤 다시 시작(그사이 서버가 꺼짐 → 다시 시작하지 않음), 처리 방식 전환(그사이 서버가 켜짐 → 바꾸지 않음), 홈 [시작](그사이 켜짐 → 다시 켜지 않음), [합친 모델 삭제](그사이 합치기가 시작됨), [컨셉 만들기](그사이 서버가 켜짐 → 만들지 않고 포커스는 [서버 잠시 멈추기]), 프로필 불러온 뒤 다시 시작(그사이 서버가 꺼짐 → 보내지 않고 새로 읽은 뒤 알림에 그 까닭), 대화 삭제(그사이 목록에서 사라짐), 받기 [취소](그사이 받기가 끝남 → 보내지 않고 포커스는 그 줄의 받기 버튼), [백업에서 되돌리기](그사이 서버가 켜짐 → 할 일 한 줄·막힌 버튼에 포커스), [선택 행 삭제](그사이 표를 다시 읽음), [지금 업데이트](그사이 업데이트가 시작됨). 그 밖에 [변경 취소]·언어(미적용 줄, 저장 실패는 사이드바 알림 한 줄 — 기본 창 없음)·[프로그램 종료](`POST /api/shutdown`), 저사양 → [변경 취소]가 보임, API 키를 지운 뒤 꺼진 [삭제] 대신 키 칸, 대화 이름 바꾸기(입력 칸 원제목·40자 상한, `PUT`), 기억 내용은 사용자 데이터 줄, 초기화 두 번 묻기(둘째 창 취소 → 지우지 않음, 자동 백업 켜짐·꺼짐에 따라 '지우기 전 백업' 줄과 '되돌릴 수 있는지' 줄이 바뀜), 접속 코드 [새로 만들기] 뒤 포커스 [복사]·[끄기] 뒤 [만들기], 개발자 도구 설정 칸 저장(취소 → 편집 계속).
- 수집기(Task 7 끝, 기본 보기 한국어·영어, `collect_panel.py`): 모은 글 530개 중 위반 0건 — 패널 전체 0(종료 코드 0, 5d 끝과 같다). 수집기는 창을 열지 않는다 — 창 글은 위 확인이 모은 610개(한국어·영어, 사용자 글 빼고)와 문구 게이트(Task 1·7)가 본다.
- 다시 돌려 보는 도구(검토용, 저장소 밖): 스크래치 `p6plan/`(`HOWTO.txt`) — `dev/`(Task별 커밋 `t0`~`t7`)·`patch_t1~7.py`(코드)·`patch_tN_tests.py`(테스트)·`rebuild_all.py`·`gen_ops.py`(커밋 차이 → 편집)·`tmpl/`·`make_parts.py`·`build.py` → `plan_src.md`·`plan_final.md`, `verify_plan.py <plan_src.md> <base> <작업 폴더> [--upto=N] [--node] [--redfull] [--no-tests]`(`base/` = 5d 끝, `base_real/` = 확인 시점 실제 HEAD), 브라우저 `smoke_tasks.py <첫 Task> <끝 Task>`·`run_smoke6.py <트리> <이름> [--collect]`(포트 3986, PowerShell `Start-Process -PassThru`, PID로만 끄기)·`smoke_6.py`, 결과 `verify_plain.log`·`verify_full.log`·`verify_real.log`·`smoke_tasks_summary.log`·`smoke_r1~7.*`·`collected_r7.json`·`shots_r1~7/`.
