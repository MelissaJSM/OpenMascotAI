# UI 레이아웃 재구축 - Phase 1: 최상위 구조 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `Ui/untitled.ui`의 최상위 `QDialog`에 실제 Qt 레이아웃을 부여하고 `ui_main.py`에 High-DPI 스케일링을 활성화하여, 이후 탭별(모니터링/LLM/TTS/라이브러리/캐릭터/SQL/About Me) 레이아웃 재구축 작업의 전제조건을 만든다. 이 Phase가 끝나면 창을 리사이즈했을 때 탭 위젯 전체 영역이 반응하게 된다 (단, 각 탭 내부 콘텐츠의 절대좌표 배치는 이후 Phase에서 다룬다).

**Architecture:** 현재 `QDialog` 안에는 `verticalLayoutWidget`이라는 래퍼 `QWidget`이 고정 좌표로 박혀 있고, 그 래퍼만 `QVBoxLayout`을 갖고 있어 `QDialog` 자체는 레이아웃이 없다. 이 래퍼를 제거하고 안의 `QVBoxLayout`을 `QDialog` 자신의 레이아웃으로 승격한다. 또한 `MainFrame`(QFrame)도 지금은 레이아웃 없이 `MainTab`(QTabWidget)을 고정 좌표 자식으로 담고 있으므로, `MainFrame`에 새 `QVBoxLayout`을 추가해 `MainTab`을 감싼다. `ui_main.py`에서는 `QApplication` 인스턴스 생성 전에 High-DPI 속성을 설정한다.

**Tech Stack:** PyQt5 5.15 (`uic.loadUi` 런타임 로딩), Qt Designer `.ui` XML.

**참고 스펙:** `docs/superpowers/specs/2026-07-06-ui-layout-rebuild-design.md`

---

## 중요: git 저장소 범위 주의사항

이 저장소의 git root는 `C:/Users/USERNAME` 전체이며, `Documents/GitHub/Lucia_backup` 밖에 있는 무관한 다른 프로젝트(PycharmProjects 등)도 같은 저장소에 포함되어 있다. **`git add -A`, `git add .`, `git commit -a` 등 범위가 넓은 명령은 절대 사용하지 않는다.** 항상 `Documents/GitHub/Lucia_backup` 하위의 구체적 파일 경로만 `git add`에 명시한다. 아래 모든 단계의 명령어는 이미 이 원칙에 맞게 구체적 경로로 작성되어 있으니 그대로 따른다.

---

### Task 1: 브랜치 준비 — 기존 변경사항 커밋 후 새 브랜치 생성

**Files:**
- Modify (커밋만, 내용 변경 없음): `Core/LlamaCpp/server.py`, `Core/llm_handler.py`, `Ui/controllers.py`, `Ui/server_control.py`, `Ui/untitled.ui`

**배경:** 현재 `llama-cpp-python-migration` 브랜치에는 위 5개 파일에 대한 미커밋 변경사항이 있다 (LLM 백엔드 교체 작업의 일부: GPU 분배 비율 위젯 버그 수정, GGUF 토크나이저 로딩 수정, KV 캐시 프리픽스 재사용을 위한 프롬프트 조립 방식 변경 등). 이 UI 레이아웃 재구축 작업과는 목적이 다르므로, 먼저 이 변경사항을 마무리 커밋하고 별도 브랜치에서 레이아웃 작업을 진행한다.

- [x] **Step 1: 현재 브랜치와 대상 파일 상태 확인**

Run: `git status --short -- Core/LlamaCpp/server.py Core/llm_handler.py Ui/controllers.py Ui/server_control.py Ui/untitled.ui`
Expected: 5개 파일 모두 앞에 ` M` (modified) 표시.

- [x] **Step 2: diff를 훑어보고 커밋 메시지가 실제 변경 내용과 맞는지 확인**

Run: `git diff -- Core/LlamaCpp/server.py Core/llm_handler.py Ui/controllers.py Ui/server_control.py Ui/untitled.ui`
확인할 점: GPU 분배 비율(%) 위젯 최댓값 계산 수정, GGUF 파일용 토크나이저 로딩(`gguf_file` 인자) 수정, 시스템 프롬프트 재조립(KV 캐시 프리픽스 재사용) 관련 변경이 보이면 아래 커밋 메시지가 정확하다. 만약 예상과 다른 변경이 섞여 있다면 커밋 메시지를 그에 맞게 수정한다.

- [x] **Step 3: 5개 파일만 명시적으로 스테이징**

```bash
git add Core/LlamaCpp/server.py Core/llm_handler.py Ui/controllers.py Ui/server_control.py Ui/untitled.ui
```

- [x] **Step 4: 커밋**

```bash
git commit -m "$(cat <<'EOF'
fix: correct GPU split percentage widget and improve llama.cpp tokenizer/KV-cache handling

Co-Authored-By: Claude Sonnet 5 <noreply@anthropic.com>
EOF
)"
```

- [x] **Step 5: 커밋 확인**

Run: `git status --short -- Core/LlamaCpp/server.py Core/llm_handler.py Ui/controllers.py Ui/server_control.py Ui/untitled.ui`
Expected: 출력 없음 (커밋되어 더 이상 modified로 뜨지 않음).

- [x] **Step 6: UI 레이아웃 재구축용 새 브랜치 생성 및 전환**

```bash
git checkout -b ui-layout-rebuild
```

Expected: `Switched to a new branch 'ui-layout-rebuild'`

---

### Task 2: `ui_main.py` — High-DPI 스케일링 활성화

**Files:**
- Modify: `ui_main.py:202` (현재 `app = QApplication(sys.argv)` 줄 앞)

**배경:** OS/모니터 배율(DPI)이 다른 환경에서 위젯이 배율에 맞게 스케일되도록, `QApplication` 인스턴스를 만들기 **전**에 Qt 속성을 설정해야 한다. PyQt5 5.15.11 기준으로 `AA_EnableHighDpiScaling`, `AA_UseHighDpiPixmaps`, `HighDpiScaleFactorRoundingPolicy.PassThrough`가 모두 사용 가능함을 확인했다.

- [x] **Step 1: 현재 `run()` 함수의 해당 부분 확인**

`ui_main.py`의 `run()` 함수(203번째 줄 부근)에 다음 코드가 있는지 확인한다:

```python
    app = QApplication(sys.argv)

    # [수정됨] 앱 전체 기본 아이콘 설정 (안전장치)
```

- [x] **Step 2: High-DPI 속성 설정 코드 삽입**

위 블록을 다음으로 교체한다:

```python
    # [신규] 고해상도(High-DPI) 디스플레이 배율 대응 — 리눅스/고배율 모니터에서
    # 위젯 크기가 OS 배율에 맞춰 스케일되도록 QApplication 생성 전에 설정한다.
    QApplication.setAttribute(QtCore.Qt.AA_EnableHighDpiScaling, True)
    QApplication.setAttribute(QtCore.Qt.AA_UseHighDpiPixmaps, True)
    QApplication.setHighDpiScaleFactorRoundingPolicy(
        QtCore.Qt.HighDpiScaleFactorRoundingPolicy.PassThrough
    )

    app = QApplication(sys.argv)

    # [수정됨] 앱 전체 기본 아이콘 설정 (안전장치)
```

`QtCore`와 `QApplication`은 이미 파일 상단에서 임포트되어 있으므로 (`from PyQt5 import QtCore, uic`, `from PyQt5.QtWidgets import QApplication, ...`) 추가 임포트는 필요 없다.

- [x] **Step 3: 문법 오류 없이 임포트되는지 확인**

Run: `python -c "import ast; ast.parse(open('ui_main.py', encoding='utf-8').read())"`
Expected: 에러 없이 종료 (exit code 0).

- [x] **Step 4: 커밋**

```bash
git add ui_main.py
git commit -m "$(cat <<'EOF'
feat: enable Qt High-DPI scaling for cross-platform display consistency

Co-Authored-By: Claude Sonnet 5 <noreply@anthropic.com>
EOF
)"
```

---

### Task 3: `Ui/untitled.ui` — QDialog 레이아웃 승격 + MainFrame 내부 레이아웃 추가 (완료, 아래는 실제 실행 내용)

**Files:**
- Modify: `Ui/untitled.ui`

**⚠️ 실행 중 발견된 사실 (원래 계획을 수정함):** 이 Task를 처음 작성할 때는 `QDialog`가 `verticalLayoutWidget` 래퍼 하나만 직속 자식으로 갖는다고 가정했다. 실제로 구현 서브에이전트가 시도해보니 `QDialog`에는 자식이 **3개** 있었다:

1. `verticalLayoutWidget` (10,20,821,751) → `MainFrame` → `MainTab` (원래 계획이 다뤘던 부분)
2. `horizontalLayoutWidget` (400,790,431,80) → `EtcFrame` → `groupBox` (하단 "기타" 컨트롤 패널 — 종료/재시작/적용/시작 버튼)
3. `horizontalLayoutWidget_2` (10,790,361,80) → `StatusFrame` → `groupBox_56`/`groupBox_58` (하단 상태 패널 — 서버/클라이언트/LLM/TTS/Audio 상태 표시)

즉 다이얼로그 하단에 살아있는 푸터 패널 2개가 `verticalLayoutWidget`과 별개 형제로 존재했고, 원래 계획대로 `verticalLayout`만 승격했다면 `MainTab`이 다이얼로그 전체 영역으로 확장되면서 이 두 푸터 패널을 덮어버렸을 것이다. 구현 서브에이전트가 이를 발견하고 커밋 전에 BLOCKED로 멈춰서 작업 디렉토리를 깨끗한 상태로 되돌렸고 (좋은 판단이었음), 컨트롤러가 다음과 같이 설계를 수정해 직접 스크립트로 재작업했다.

**수정된 설계:** `verticalLayout`을 `QDialog`의 레이아웃으로 승격하되, 2개의 item을 갖도록 한다:
- Item 1: `MainFrame`(Expanding sizePolicy) → 새 `mainFrameLayout`(QVBoxLayout) → `MainTab`(Expanding sizePolicy) — 원래 계획과 동일.
- Item 2 (신규): 새 `footerLayout`(QHBoxLayout) → `StatusFrame`(왼쪽, 원래 x=10과 동일한 순서) → 수평 스프링 `spacer`(`footerSpacer`) → `EtcFrame`(오른쪽, 원래 x=400과 동일한 순서). `horizontalLayoutWidget`/`horizontalLayoutWidget_2` 래퍼와 그 안의 `horizontalLayout`/`horizontalLayout_2`는 제거되고 이 하나의 `footerLayout`으로 합쳐진다.
- `StatusFrame`/`EtcFrame`은 내부 콘텐츠가 여전히 절대좌표라 Qt가 sizeHint를 계산하지 못해 폭이 0으로 찌그러지는 문제가 있어, 각각 원래 폭/높이(361×80, 431×80)를 `minimumSize`로 명시했다. 코드 품질 리뷰에서 `minimumSize`만으로는 향후 `footerLayout`의 stretch/spacer가 바뀔 경우 두 프레임이 임의로 늘어날 수 있다는 지적이 있어, 후속 커밋(`8f480dcb`)에서 동일한 값으로 `maximumSize`도 추가해 완전히 고정했다.

이 구조는 실행 도중 (`docs/superpowers/plans/` 문서가 아니라 직접 대화에서) 사용자에게 확인 후 진행했다. 시각적으로는 원래와 동일하게 보이되(상태 패널 왼쪽, 기타 패널 오른쪽), 창을 넓히면 `StatusFrame`은 왼쪽에 고정되고 `EtcFrame`은 오른쪽으로 스프링처럼 밀려나며, `MainTab`은 창 크기에 맞춰 확장/축소된다.

**실행 방법:** XML 위젯 트리를 손으로 텍스트 편집하는 대신, 정확한 앵커 문자열 기반 치환을 수행하는 일회성 Python 스크립트(`Ui/_rebuild_phase1.py`, 작업 후 삭제됨)를 작성해 실행했다 — 250줄 넘는 `StatusFrame` 블록을 사람이 프롬프트/Edit 도구에 손으로 옮겨 적다가 생기는 오타 위험을 피하기 위함이었다. 파일이 CRLF 줄바꿈을 쓰는 것도 스크립트 작성 중 발견해 처리했다.

**검증 (headless `uic.loadUi`, 실제 창을 띄워 확인):**
- `python -c "import xml.etree.ElementTree as ET; ET.parse('Ui/untitled.ui')"` → 파싱 성공.
- 위젯 objectName 771개 → 768개(래퍼 3개 제거) + layout 3개(제거 2 + 신규 2) + spacer 1개, 중복 이름 없음, 원본 콘텐츠 위젯(`StatusTextBrowserIn` 등 상태 라벨, `ExitButton` 등 버튼) 모두 정확히 1개씩 보존.
- `w.resize(1200, 1000)` 후 `MainTab` geometry가 825×777 → 1176×890로 커짐. `w.resize(700, 600)`으로 줄이면 다시 축소됨 (최소 폭 아래로는 안 줄어듦 — 정상).
- `StatusFrame`은 항상 361×80 유지, `EtcFrame`은 항상 431×80 유지, 창이 넓어지면 `EtcFrame`의 x좌표만 오른쪽으로 이동 (스프링 동작 확인).
- `Ui/controllers.py`의 `NavController`가 요구하는 위젯(`Gemma3PrevButton` 등 8개 Prev/Next 버튼, 4개 StackedWidget)과 상태/로그 브라우저(`LLMTextBrowser`, `SystemTextBrowser`, `StatusTextBrowserIn/Out/LLM/TTS`, `StatusLabelAudio`) 전부 `hasattr` 확인됨.

- [x] **Step 1-6 (원래 계획의 세부 단계는 위 "수정된 설계"로 대체됨) — 완료, 커밋 `9b0c9aae`**

```bash
git add Ui/untitled.ui
git commit -m "refactor: promote QDialog and MainFrame to real Qt layouts ..."
```
(실제 커밋 메시지는 위 발견 사항과 검증 내용을 반영해 더 상세하게 작성함 — `git show 9b0c9aae`로 확인 가능)

---

### Task 4: 수동 검증

**Files:** 없음 (실행 검증만)

- [x] **Step 1: 애플리케이션 실행**

Run: `python ui_main.py`
Expected: 예외 없이 창이 열린다. 콘솔에 `MainWindow initialized` 로그가 찍힌다.

- [x] **Step 2: 창 리사이즈 확인**

창 테두리를 드래그해서 크게/작게 조절한다.
Expected: `MainTab`(탭 영역 전체)이 창 크기에 맞춰 커지거나 작아진다 (이전에는 창을 아무리 늘려도 내부가 전혀 반응하지 않았음). 각 탭 안의 개별 위젯(버튼, 텍스트박스 등)은 아직 절대좌표라 위치가 그대로일 수 있다 — 이는 정상이며 이후 Phase에서 다룬다.

- [x] **Step 3: 창 최대화 확인**

창 최대화 버튼을 누른다.
Expected: 크래시 없이 최대화되고, `MainTab` 영역이 화면 크기에 맞춰 커진다.

- [x] **Step 4: 기존 탭 전환/버튼 동작이 깨지지 않았는지 스모크 테스트**

`모니터링`, `LLM`, `TTS`, `라이브러리`, `캐릭터`, `SQL`, `About Me` 탭을 각각 한 번씩 클릭해 전환해본다.
Expected: 모든 탭이 예외 없이 전환된다. 콘솔에 objectName 관련 `AttributeError`나 `RuntimeError`가 찍히지 않는다.

- [x] **Step 5: 애플리케이션 종료**

창을 닫는다.
Expected: 콘솔에 `종료 절차를 시작합니다...` 로그가 찍히고 프로세스가 정상 종료된다.

**실제 검증 방법 (기록):** Windows 데스크톱에서 `python ui_main.py`를 실제로 띄우고 (`nohup ... &`로 백그라운드 실행), PowerShell로 창을 찾아 전면으로 가져온 뒤 스크린샷으로 시각 확인했다.
- 최초 실행: 모니터링 탭이 정상 렌더링됨 (LLM/시스템 로그창, 하단에 상태 패널·컨트롤 패널).
- `MoveWindow`로 창을 1300×1200으로 확대: `MainTab` 영역(로그창 포함)이 커지고, 하단 상태/컨트롤 패널은 아래쪽으로 따라 내려가 올바르게 앵커링됨. 로그창 내부 콘텐츠는 절대좌표라 그대로인 채 아래쪽에 빈 공간이 생기는 것도 확인 (예상된 동작, 이후 Phase에서 다룸).
- 마우스 좌표 시뮬레이션으로 `LLM` 탭, `라이브러리` 탭(중첩 서브탭 `Gemma3_Hiyori` 포함) 클릭 전환 확인 — 둘 다 예외 없이 정상 렌더링됨.
- `CloseMainWindow()`로 정상 종료, 로그에 `종료 절차를 시작합니다...` 출력 확인.
- **다루지 못한 부분**: 실제 창 제목표시줄의 최대화 버튼(□)을 직접 클릭하는 것 대신 `MoveWindow`로 크기만 변경해 확인했다 — 동작은 동일하지만 완전히 같은 경로는 아니다. 나머지 탭(TTS/캐릭터/SQL/About Me)과 각 탭의 개별 버튼 클릭까지는 스모크 테스트하지 않았다 (범위상 상단 구조 검증이 목적이었고, 개별 탭 내부 동작은 Phase 1이 건드리지 않은 영역).

- [ ] **Step 6: 문제 발견 시**

이 단계에서 문제가 발견되면(objectName 참조 깨짐, 레이아웃 경고 등) Task 3의 해당 Step으로 돌아가 XML을 수정하고 Step 5까지 다시 커밋한다 (새 커밋으로, `--amend` 사용하지 않음).

---

## Self-Review 결과

- **스펙 커버리지**: 스펙의 "작업 순서" 1번 항목(최상위 구조: QDialog 레이아웃 승격 + High-DPI)과 "브랜치 전략" 항목을 모두 다룬다. 나머지 탭별 작업(모니터링 이하)은 스펙에 명시된 대로 각 탭 작업 직전에 별도 플랜으로 작성한다 — 정확한 XML 변경 내용은 해당 탭을 직접 열어봐야 확정할 수 있기 때문이다.
- **objectName 보존**: `MainFrame`, `MainTab` 이름은 그대로 유지했고, 두 위젯 모두 Python 코드(`controllers.py`, `server_control.py`, `ui_main.py`)에서 이름으로 참조되지 않음을 grep으로 확인했다.
- **git 안전성**: 저장소 루트가 `C:/Users/USERNAME` 전체라는 점을 명시하고, 모든 git 명령을 Lucia_backup 하위 구체적 경로로 한정했다.
- **추가 기록 (실행 후)**: Task 3는 실행 중 계획의 전제(QDialog가 자식 위젯 1개만 가짐)가 틀렸다는 게 밝혀져 설계를 수정했다 (하단 푸터 패널 2개를 `footerLayout`으로 통합). Task 3 섹션에 실제 실행 내용으로 갱신해뒀다 — 이후 탭별 플랜을 쓸 implementer는 `Ui/untitled.ui`를 열어보기 전에 이 플랜만 보고 구조를 확정하지 말고, 항상 실제 파일을 먼저 확인해야 한다는 교훈을 남긴다.
