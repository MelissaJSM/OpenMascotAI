# 사용설명서 기반 정리 구현 계획 (0·1단계 + 스크린샷 하네스)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 새 공개 저장소에 올릴 수 있도록 히스토리에서 윈도우 계정명을 제거하고, 깃북이 동기화할 `docs/manual/` 골격과 서버 관리 UI 스크린샷 자동 촬영 도구를 만든다.

**Architecture:** 세 덩어리다. (1) `git-filter-repo`로 커밋 1198개 전체의 blob에서 계정명을 치환한다. (2) `docs/manual/{ko,en}` 에 깃북 Git Sync가 읽을 최소 골격(`.gitbook.yaml`·`SUMMARY.md`·홈 페이지)을 만든다 — 빈 스텁 페이지는 만들지 않고, 본문을 쓸 때마다 `SUMMARY.md`에 등록한다. (3) 스크린샷 하네스는 두 프로세스로 나눈다. 서버는 conda `ProjectLucia` 파이썬이 uvicorn으로 띄우고(관리 앱만, pywebview 창 없음), 촬영은 `uv`가 Playwright로 돌린다 — 한 환경에 두 의존성을 섞지 않기 위해서다.

**Tech Stack:** git-filter-repo (uv 실행) · FastAPI/uvicorn (conda `ProjectLucia`) · Playwright chromium (uv 실행, 브라우저 1243 설치 완료) · pytest

**선행 스펙:** `docs/superpowers/specs/2026-09-16-docs-gitbook-readme-design.md`

**후속 계획(이 문서 범위 밖):** 본문 집필(ko) · 영어판 · README 3종 개편 · `GuideDocument` 코드 변경. 2단계(새 리포 생성·푸시·깃북 연결)는 사용자가 수행한다.

---

## 사전 확인 (실측 완료)

| 항목 | 값 |
|---|---|
| 계정명 노출 | 추적 파일 81개 + 히스토리. **커밋 메시지·작성자에는 없음**(0건) — blob 치환만으로 충분 |
| 커밋 수 / `.git` | 1198개 / 74MB |
| git-filter-repo | 미설치. `uv run --with git-filter-repo git-filter-repo` 로 실행(검증 완료) |
| Playwright | chromium-headless-shell 1243 설치 완료. `uv run --with playwright python` 으로 스크린샷 성공 |
| conda 환경 | `C:\Users\USERNAME\.conda\envs\projectLucia\python.exe` — fastapi·uvicorn 있음, playwright 없음 |
| 관리 UI | `127.0.0.1:3990` (`openmascotai.py`의 `MANAGER_PORT_START`) |
| 탭 10종 | `monitoring · llm · ttsfilter · asr · library · character · memory · sql · update · about` (`index.html:19~28`, `button.nav-btn[data-tab="..."]`) |
| 언어 전환 | `PUT /api/ui-language` `{"language":"ko"|"en"}` (`routes/ui_language.py:21`). 저장 위치 `data/ui_prefs.json` |

**알려진 대가:** `git-filter-repo`는 모든 커밋 해시를 새로 만든다. 저장소 문서와 작업 메모에 적힌 기존 해시(`b086dff`, `16fa96b` 등)는 **전부 무효가 된다**. 히스토리 유지를 택한 이상 피할 수 없는 비용이며, 백업 사본에서는 옛 해시로 계속 조회할 수 있다.

**치환 문자열:** 윈도우 계정명 → `USERNAME`. 스펙 §9는 `<사용자>`로 적었으나, 꺾쇠는 마크다운·HTML에서 태그로 먹힐 수 있어 `USERNAME`으로 확정한다(Task 2에서 스펙도 함께 고친다).

**이 문서 자체도 치환 대상이었다.** 아래 명령의 `/c/Users/USERNAME/...` 는 실행 당시 실제 계정 경로였고, 치환 뒤 일반 표기로 남았다. 다시 실행할 사람은 자기 경로로 바꿔 쓴다.

---

## 파일 구조

| 파일 | 책임 |
|---|---|
| `docs/manual/ko/.gitbook.yaml` · `en/.gitbook.yaml` | 깃북에게 루트·목차 파일 위치를 알린다 |
| `docs/manual/ko/SUMMARY.md` · `en/SUMMARY.md` | 깃북 목차. 실제 존재하는 페이지만 등록 |
| `docs/manual/ko/README.md` · `en/README.md` | 깃북 홈 — 제품 소개 |
| `docs/manual/SHOTLIST.md` | 클라이언트 촬영 목록. `ko/`·`en/` 밖이라 깃북에 동기화되지 않는다 |
| `scripts/docs/shoot_server.py` | 촬영 하네스. 순수 로직(검사·탭 목록) + Playwright 촬영부. Playwright는 **함수 안에서 지연 import** — 저장소 pytest는 conda 환경에서 도는데 거기엔 playwright가 없다 |
| `scripts/docs/run_manager.py` | 관리 앱만 uvicorn으로 띄우는 래퍼(창 없음) |
| `scripts/docs/test_shoot_server.py` | 순수 로직 테스트 |

`scripts/` 에는 `__init__.py` 를 두지 않는다 — 기존 `scripts/i18n` 이 그 방식이고(테스트가 `import i18n_scan as s` 로 형제 모듈을 직접 읽는다), `__init__.py` 를 넣으면 pytest가 해당 디렉터리를 `sys.path` 에 넣지 않아 그 관례가 깨진다. 같은 이유로 하네스는 `python -m` 이 아니라 **파일 경로로 실행**한다.

---

### Task 1: 저장소 백업

히스토리 재작성 전 유일한 사본을 보존한다. 이 저장소는 원격이 없어 지금 로컬이 커밋 1198개의 유일본이다.

**Files:**
- Create: `C:\Users\USERNAME\Documents\GitHub\_backup\OpenMascotAI-prefilter.git` (저장소 밖)

- [ ] **Step 1: 미러 백업 만들기**

```bash
mkdir -p "/c/Users/USERNAME/Documents/GitHub/_backup"
git clone --mirror "/c/Users/USERNAME/Documents/GitHub/OpenMascotAI" \
  "/c/Users/USERNAME/Documents/GitHub/_backup/OpenMascotAI-prefilter.git"
```

기대: `Cloning into bare repository ... done.`

- [ ] **Step 2: 백업이 온전한지 확인**

```bash
git --git-dir="/c/Users/USERNAME/Documents/GitHub/_backup/OpenMascotAI-prefilter.git" rev-list --count HEAD
git --git-dir="/c/Users/USERNAME/Documents/GitHub/_backup/OpenMascotAI-prefilter.git" log --oneline -1
```

기대: `1199` 이상(설계 커밋 포함), 마지막 커밋이 `docs(manual): 깃북 사용설명서·README 전면 개편 설계` 또는 그 이후.

- [ ] **Step 3: 추적되지 않는 큰 파일이 백업에 안 들어간 것 확인**

```bash
du -sh "/c/Users/USERNAME/Documents/GitHub/_backup/OpenMascotAI-prefilter.git"
```

기대: 약 74MB 내외. (`CubismSdkForUnity-5-r.4.2.unitypackage` 25MB·`backup_model/`·`error.png`는 추적 밖이라 포함되지 않는다. 이 파일들이 필요하면 별도로 복사해 둔다.)

---

### Task 2: 히스토리 계정명 치환

**Files:**
- Modify: 저장소 전체 히스토리 (blob 내용)
- Modify: `docs/superpowers/specs/2026-09-16-docs-gitbook-readme-design.md` (치환 문자열 표기 일치)

- [ ] **Step 1: 치환 전 현황 기록**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
git grep -Il "<계정명>" -- . | wc -l
git rev-list --count HEAD
```

기대: 파일 `81`, 커밋 수를 메모해 둔다(치환 뒤 같아야 한다).

- [ ] **Step 2: 치환 규칙 파일 작성**

저장소 밖 스크래치패드에 만든다 — 규칙 파일 자체가 계정명을 담고 있어 커밋되면 안 된다.

```bash
SCRATCH="/c/Users/RPIO_D~1/AppData/Local/Temp/claude/C--Users-RPIO-DEV-EX-Documents-GitHub-OpenMascotAI/0ec7b6e9-3b65-450e-92f9-cf8c5d5dd28d/scratchpad"
printf '<계정명>==>USERNAME\n' > "$SCRATCH/replace-rules.txt"   # <계정명>은 실제 값으로
cat "$SCRATCH/replace-rules.txt"
```

기대: `<계정명>==>USERNAME` (실제 계정명이 찍힌다)

- [ ] **Step 3: 워킹트리가 깨끗한지 확인**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
git status --short
```

기대: 추적 파일 변경 없음(`??` 로 시작하는 미추적 항목 `backup_model/`·`error.png`만 허용). 변경이 있으면 먼저 커밋하거나 stash 한다.

- [ ] **Step 4: filter-repo 실행**

```bash
export PATH="$PATH:/c/Users/USERNAME/AppData/Local/Microsoft/WinGet/Packages/astral-sh.uv_Microsoft.Winget.Source_8wekyb3d8bbwe"
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
SCRATCH="/c/Users/RPIO_D~1/AppData/Local/Temp/claude/C--Users-RPIO-DEV-EX-Documents-GitHub-OpenMascotAI/0ec7b6e9-3b65-450e-92f9-cf8c5d5dd28d/scratchpad"
uv run --with git-filter-repo git-filter-repo --replace-text "$SCRATCH/replace-rules.txt" --force
```

기대: `Parsed 1199 commits` 류의 진행 출력 후 `Completely finished after N seconds.`

- [ ] **Step 5: 치환 검증**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
echo "워킹트리:"; git grep -Il "<계정명>" -- . | wc -l
echo "히스토리:"; git log -p --all | grep -c "<계정명>"
echo "치환 확인:"; git grep -Il "USERNAME" -- . | wc -l
echo "커밋 수:"; git rev-list --count HEAD
```

기대: 워킹트리 `0`, 히스토리 `0`, 치환 확인 `81`, 커밋 수는 Step 1과 동일.

- [ ] **Step 6: 치환이 코드를 깨뜨리지 않았는지 확인**

계정명은 문서의 경로 문자열에만 있었으므로 코드 영향이 없어야 한다.

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
git diff --stat HEAD@{1} HEAD -- '*.py' '*.cs' '*.js' '*.json' 2>/dev/null | tail -5
git grep -Il "USERNAME" -- '*.py' '*.cs' '*.js' | head
```

기대: 코드 파일 변경 없음(`devtools/dataset` 의 json 3건은 데이터셋 본문이라 변경될 수 있다 — 그 경우 해당 줄이 경로 문자열인지 눈으로 확인).

- [ ] **Step 7: 스펙 문서의 치환 표기 정정**

`docs/superpowers/specs/2026-09-16-docs-gitbook-readme-design.md` 의 §9 2번 항목을 고친다.

바꾸기 전:
```
2. `git-filter-repo --replace-text`로 히스토리 전체에서 계정명 → `<사용자>` 치환.
```
바꾼 뒤:
```
2. `git-filter-repo --replace-text`로 히스토리 전체에서 계정명 → `USERNAME` 치환. 꺾쇠 표기는 마크다운에서 태그로 먹혀 쓰지 않는다.
```

같은 문서 §8의 `C:\Users\<사용자>\...` 표기는 **본문 경로 예시**라 그대로 둔다(백틱 안이라 안전).

- [ ] **Step 8: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
git add docs/superpowers/specs/2026-09-16-docs-gitbook-readme-design.md
git commit -m "docs(manual): 히스토리 계정명 치환 표기를 USERNAME으로 확정

Co-Authored-By: Claude Opus 5 (1M context) <noreply@anthropic.com>"
```

---

### Task 3: 깃북 골격 (한국어)

빈 스텁 페이지는 만들지 않는다 — `SUMMARY.md`가 없는 파일을 가리키면 깃북 동기화가 깨진다. 본문을 쓸 때마다 목차에 등록한다.

**Files:**
- Create: `docs/manual/ko/.gitbook.yaml`
- Create: `docs/manual/ko/SUMMARY.md`
- Create: `docs/manual/ko/README.md`

- [ ] **Step 1: `.gitbook.yaml` 작성**

`docs/manual/ko/.gitbook.yaml`:
```yaml
root: ./

structure:
  readme: README.md
  summary: SUMMARY.md
```

- [ ] **Step 2: `SUMMARY.md` 작성**

`docs/manual/ko/SUMMARY.md`:
```markdown
# 목차

* [OpenMascotAI란](README.md)
```

- [ ] **Step 3: 홈 페이지 작성**

`docs/manual/ko/README.md`:
```markdown
# OpenMascotAI란

바탕화면 위에 Live2D 또는 VRM 캐릭터가 상주하며 말을 거는 윈도우 데스크톱 컴패니언입니다.

캐릭터는 화면에만 있고, 실제 생각은 **함께 설치하는 서버**가 합니다. 대화·음성 인식·음성 합성·감정 분석·화면 관찰·웹 검색이 모두 서버에서 처리되며, 기본 설정에서는 **내 컴퓨터의 그래픽카드**만 씁니다. 대화 내용이 밖으로 나가지 않습니다.

## 무엇을 할 수 있나요

* **대화** — 캐릭터 옆 입력창에 쓰거나 마이크로 말을 겁니다. 답이 감정에 맞는 표정·모션·목소리로 돌아옵니다.
* **자비스** — 알림 예약, 앱 실행, 웹 검색 같은 일을 말로 시킵니다.
* **리얼톡** — 화면을 보고 상황에 맞는 말을 먼저 겁니다. 얼마나 자주 말을 걸지 고를 수 있습니다.
* **기억** — 대화에서 알게 된 것을 항목별로 기억하고, 직접 적어 둘 수도 있습니다.
* **캐릭터 교체** — Live2D 모델과 VRM 모델을 가져와 바꿉니다.

## 시작하기 전에

캐릭터(클라이언트)와 서버를 **둘 다** 설치해야 합니다. 서버를 먼저 준비한 뒤 캐릭터를 실행하는 순서입니다.

그래픽카드 메모리가 부족하면 외부 AI 서비스(OpenAI·Anthropic·Gemini 등)의 키를 넣어 쓸 수도 있습니다. 이 경우 대화 내용이 해당 서비스로 전송되고 사용량만큼 과금됩니다.
```

- [ ] **Step 4: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
git add docs/manual/ko
git commit -m "docs(manual): 깃북 한국어 스페이스 골격 — .gitbook.yaml·목차·홈

Co-Authored-By: Claude Opus 5 (1M context) <noreply@anthropic.com>"
```

---

### Task 4: 깃북 골격 (영어)

**Files:**
- Create: `docs/manual/en/.gitbook.yaml`
- Create: `docs/manual/en/SUMMARY.md`
- Create: `docs/manual/en/README.md`

- [ ] **Step 1: `.gitbook.yaml` 작성**

`docs/manual/en/.gitbook.yaml`:
```yaml
root: ./

structure:
  readme: README.md
  summary: SUMMARY.md
```

- [ ] **Step 2: `SUMMARY.md` 작성**

`docs/manual/en/SUMMARY.md`:
```markdown
# Table of contents

* [What is OpenMascotAI](README.md)
```

- [ ] **Step 3: 홈 페이지 작성**

`docs/manual/en/README.md`:
```markdown
# What is OpenMascotAI

A Windows desktop companion. A Live2D or VRM character lives on your desktop and talks with you.

The character is only the face. The thinking happens in a **server you install alongside it** — chat, speech recognition, speech synthesis, emotion analysis, screen observation and web search all run there. By default everything runs on **your own graphics card**, so your conversations never leave the machine.

## What it does

* **Chat** — Type in the box beside the character, or speak into your microphone. Replies come back with matching expressions, motions and voice.
* **Jarvis** — Ask it to set reminders, launch apps or search the web.
* **Realtalk** — It watches your screen and speaks up when something is worth mentioning. You choose how talkative it is.
* **Memory** — It remembers what it learns about you as individual facts, and you can write notes yourself.
* **Character swap** — Bring in your own Live2D or VRM models.

## Before you start

You need **both** parts: the character (client) and the server. Set up the server first, then run the client.

If your graphics card does not have enough memory, you can supply an API key for an external service (OpenAI, Anthropic, Gemini and others) instead. Your conversations are then sent to that service and billed by usage.
```

- [ ] **Step 4: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
git add docs/manual/en
git commit -m "docs(manual): 깃북 영어 스페이스 골격

Co-Authored-By: Claude Opus 5 (1M context) <noreply@anthropic.com>"
```

---

### Task 5: 스크린샷 하네스 — 순수 로직 (TDD)

계정명이 화면에 남은 채 찍히는 것을 막는 판정 로직을 먼저 만든다. Playwright 없이 테스트할 수 있는 부분만 다룬다.

**Files:**
- Create: `scripts/docs/shoot_server.py`
- Test: `scripts/docs/test_shoot_server.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`scripts/docs/test_shoot_server.py`:
```python
# 스크린샷 하네스의 순수 로직 테스트 — Playwright 없이 돈다(촬영부는 지연 import).
# import 방식은 scripts/i18n의 기존 관례를 따른다(같은 디렉터리 모듈을 이름으로 직접 읽는다).
import shoot_server as s


def test_contains_account_detects_leftover():
    assert s.contains_account("C:/Users/testaccount/x", "testaccount") is True
    assert s.contains_account("C:/Users/사용자/x", "testaccount") is False


def test_contains_account_is_false_when_account_unknown():
    # 계정명을 못 읽은 환경에서 모든 촬영이 실패하면 안 된다.
    assert s.contains_account("아무 문자열", "") is False


def test_replacement_is_localized():
    assert s.replacement_for("ko") == "사용자"
    assert s.replacement_for("en") == "user"


def test_tabs_match_admin_ui():
    assert s.TABS == [
        "monitoring", "llm", "ttsfilter", "asr", "library",
        "character", "memory", "sql", "update", "about",
    ]
```

- [ ] **Step 2: 테스트가 실패하는지 확인**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
"/c/Users/USERNAME/.conda/envs/projectLucia/python.exe" -m pytest scripts/docs -v
```

기대: FAIL — `ModuleNotFoundError: No module named 'shoot_server'`

- [ ] **Step 3: 최소 구현**

`scripts/docs/shoot_server.py`:
```python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/docs/shoot_server.py
# 서버 관리 UI 스크린샷 자동 촬영 — 사용설명서(docs/manual)용.
#
# 왜 이 구조인가: 저장소 pytest는 conda ProjectLucia 환경에서 도는데 거기에 playwright가
# 없다. 그래서 판정 로직은 모듈 최상위에 순수 함수로 두고, Playwright는 shoot() 안에서만
# 지연 import 한다. 촬영 자체는 `uv run --with playwright python scripts/docs/shoot_server.py`
# 로 돌린다.
#
# 마스킹 원칙: 윈도우 계정명은 어떤 그림에도 남기지 않는다. 덧칠이 아니라 캡처 직전에
# DOM 텍스트를 바꾼 뒤 찍는다 — 빠뜨릴 여지가 없고 그림도 자연스럽다.
# ──────────────────────────────────────────────────────────────────────────────
from __future__ import annotations

import os

# 관리 UI 왼쪽 네비게이션 순서 (Ui/web/index.html:19~28의 button.nav-btn[data-tab])
TABS = [
    "monitoring", "llm", "ttsfilter", "asr", "library",
    "character", "memory", "sql", "update", "about",
]

DEFAULT_ACCOUNT = os.environ.get("USERNAME") or os.environ.get("USER") or ""


def replacement_for(lang: str) -> str:
    """그림에 남길 대체 문자열 — 문서 언어를 따른다."""
    return "user" if lang == "en" else "사용자"


def contains_account(text: str, account: str) -> bool:
    """account가 남아 있으면 True. account가 비면 검사할 것이 없으므로 False."""
    if not account:
        return False
    return account in text
```

- [ ] **Step 4: 테스트 통과 확인**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
"/c/Users/USERNAME/.conda/envs/projectLucia/python.exe" -m pytest scripts/docs -v
```

기대: 4 passed

- [ ] **Step 5: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
git add scripts/docs
git commit -m "test(docs): 스크린샷 하네스 마스킹 판정 로직

Co-Authored-By: Claude Opus 5 (1M context) <noreply@anthropic.com>"
```

---

### Task 6: 관리 서버 기동 래퍼

`openmascotai.py`는 pywebview 창을 연다. 촬영용으로는 창 없이 HTTP만 필요하다.

**Files:**
- Create: `scripts/docs/run_manager.py`

- [ ] **Step 1: 래퍼 작성**

`scripts/docs/run_manager.py`:
```python
# ──────────────────────────────────────────────────────────────────────────────
# scripts/docs/run_manager.py
# 문서 촬영용 관리 서버 기동 — pywebview 창 없이 HTTP만 띄운다.
# conda ProjectLucia 환경에서, 작업 디렉터리 = OpenMascotAI_Server 로 실행할 것.
#   python ../scripts/docs/run_manager.py --port 3990
# ──────────────────────────────────────────────────────────────────────────────
import argparse
import os
import sys

# FFmpeg DLL 경로 — openmascotai.py와 같은 이유로 다른 import보다 먼저.
_SERVER_DIR = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
_SERVER_DIR = os.path.join(_SERVER_DIR, "OpenMascotAI_Server")
if os.name == "nt":
    _ffmpeg = os.path.join(_SERVER_DIR, "Lib", "ffmpeg")
    if os.path.exists(_ffmpeg):
        os.environ["PATH"] = _ffmpeg + os.pathsep + os.environ.get("PATH", "")

os.chdir(_SERVER_DIR)
sys.path.insert(0, _SERVER_DIR)

import uvicorn  # noqa: E402

from Core.manager.app import create_app  # noqa: E402


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--port", type=int, default=3990)
    args = parser.parse_args()
    uvicorn.run(create_app(), host="127.0.0.1", port=args.port, log_level="warning")


if __name__ == "__main__":
    main()
```

- [ ] **Step 2: 기동 확인**

터미널 하나에서:
```bash
"/c/Users/USERNAME/.conda/envs/projectLucia/python.exe" \
  "/c/Users/USERNAME/Documents/GitHub/OpenMascotAI/scripts/docs/run_manager.py" --port 3990
```

다른 터미널에서:
```bash
curl -s http://127.0.0.1:3990/api/ui-language
```

기대: `{"language":"ko"}` 같은 JSON. 실패하면 첫 터미널의 오류 메시지를 보고 원인을 잡는다.

- [ ] **Step 3: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
git add scripts/docs/run_manager.py
git commit -m "feat(docs): 문서 촬영용 관리 서버 기동 래퍼

Co-Authored-By: Claude Opus 5 (1M context) <noreply@anthropic.com>"
```

---

### Task 7: 스크린샷 하네스 — 촬영부

**Files:**
- Modify: `scripts/docs/shoot_server.py` (끝에 촬영부 추가)

- [ ] **Step 1: 촬영부 작성**

`scripts/docs/shoot_server.py` 끝에 이어 붙인다:

```python
# ── 촬영부 ────────────────────────────────────────────────────────────────────
# Playwright는 여기서만 쓴다 — 최상위 import 하면 conda 환경의 pytest가 깨진다.

_MASK_JS = """([account, replacement]) => {
  const swap = (s) => s.split(account).join(replacement);
  const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  const nodes = [];
  while (walker.nextNode()) nodes.push(walker.currentNode);
  for (const n of nodes) {
    if (n.nodeValue && n.nodeValue.includes(account)) n.nodeValue = swap(n.nodeValue);
  }
  for (const el of document.querySelectorAll('input, textarea')) {
    if (el.value && el.value.includes(account)) el.value = swap(el.value);
    if (el.placeholder && el.placeholder.includes(account)) el.placeholder = swap(el.placeholder);
  }
  for (const el of document.querySelectorAll('[title]')) {
    if (el.title && el.title.includes(account)) el.title = swap(el.title);
  }
}"""

# 화면에 실제로 보이는 문자열을 한 덩어리로 모은다 — page.content()는 input의 value
# 프로퍼티 변경을 반영하지 않아서 그것만으로는 검사가 샌다.
_VISIBLE_JS = """() => {
  const parts = [document.body.innerText];
  for (const el of document.querySelectorAll('input, textarea')) {
    parts.push(el.value || '', el.placeholder || '');
  }
  for (const el of document.querySelectorAll('[title]')) parts.push(el.title || '');
  return parts.join('\\n');
}"""


def set_language(page, base_url: str, lang: str) -> None:
    """관리 패널 UI 언어를 바꾸고 다시 읽는다. data/ui_prefs.json에 저장된다."""
    page.request.put(f"{base_url}/api/ui-language", data={"language": lang})
    page.goto(base_url, wait_until="networkidle")


def read_language(page, base_url: str) -> str:
    return page.request.get(f"{base_url}/api/ui-language").json().get("language", "")


def shoot(base_url: str, lang: str, out_dir: str, account: str = DEFAULT_ACCOUNT) -> list:
    """탭 10종을 찍어 out_dir에 <tab>.png로 저장하고 경로 목록을 돌려준다.

    계정명이 마스킹 뒤에도 남아 있으면 그 탭에서 RuntimeError로 멈춘다 — 신상이 담긴
    그림을 만들고 나중에 찾느니 촬영을 실패시키는 편이 안전하다.
    """
    from pathlib import Path

    from playwright.sync_api import sync_playwright

    replacement = replacement_for(lang)
    out = Path(out_dir)
    out.mkdir(parents=True, exist_ok=True)
    saved = []

    with sync_playwright() as p:
        browser = p.chromium.launch()
        page = browser.new_page(viewport={"width": 1440, "height": 960}, device_scale_factor=2)
        original = read_language(page, base_url)
        try:
            set_language(page, base_url, lang)
            for tab in TABS:
                page.click(f'button.nav-btn[data-tab="{tab}"]')
                page.wait_for_timeout(700)
                page.evaluate(_MASK_JS, [account, replacement])
                visible = page.evaluate(_VISIBLE_JS)
                if contains_account(visible, account):
                    raise RuntimeError(f"{tab} 탭에 계정명이 남아 있다 — 촬영 중단")
                path = out / f"{tab}.png"
                page.screenshot(path=str(path))
                saved.append(str(path))
        finally:
            if original in ("ko", "en"):
                page.request.put(f"{base_url}/api/ui-language", data={"language": original})
            browser.close()
    return saved


def main() -> None:
    import argparse

    parser = argparse.ArgumentParser(description="서버 관리 UI 스크린샷 촬영")
    parser.add_argument("--base-url", default="http://127.0.0.1:3990")
    parser.add_argument("--lang", choices=("ko", "en"), required=True)
    parser.add_argument("--out", required=True)
    parser.add_argument("--account", default=DEFAULT_ACCOUNT)
    args = parser.parse_args()

    saved = shoot(args.base_url, args.lang, args.out, args.account)
    for path in saved:
        print(path)


if __name__ == "__main__":
    main()
```

- [ ] **Step 2: 순수 로직 테스트가 여전히 통과하는지 확인**

Playwright 지연 import가 지켜졌는지 확인하는 단계다.

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
"/c/Users/USERNAME/.conda/envs/projectLucia/python.exe" -m pytest scripts/docs -v
```

기대: 4 passed (playwright 미설치 환경인데도 import 오류가 없어야 한다)

- [ ] **Step 3: 실촬영 스모크**

Task 6의 래퍼를 띄운 상태에서:

```bash
export PATH="$PATH:/c/Users/USERNAME/AppData/Local/Microsoft/WinGet/Packages/astral-sh.uv_Microsoft.Winget.Source_8wekyb3d8bbwe"
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
uv run --with playwright python scripts/docs/shoot_server.py \
  --lang ko --out docs/manual/ko/images/server
```

기대: 10줄의 경로 출력. 오류로 멈추면 어느 탭인지 메시지에 나온다.

- [ ] **Step 4: 찍힌 그림 눈으로 확인**

```bash
ls -la docs/manual/ko/images/server
```

10개 파일이 있는지 확인한 뒤, Read 도구로 `monitoring.png`·`llm.png`·`about.png` 세 장을 열어 **레이아웃이 깨지지 않았는지, 계정명이 보이지 않는지** 확인한다. 경로가 표시되는 자리가 `C:\Users\사용자\...` 로 나와야 한다.

- [ ] **Step 5: 영어판 촬영**

```bash
export PATH="$PATH:/c/Users/USERNAME/AppData/Local/Microsoft/WinGet/Packages/astral-sh.uv_Microsoft.Winget.Source_8wekyb3d8bbwe"
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
uv run --with playwright python scripts/docs/shoot_server.py \
  --lang en --out docs/manual/en/images/server
```

기대: 10줄 출력. Read 도구로 `en/images/server/monitoring.png` 를 열어 UI가 영어로 나오는지 확인한다.

- [ ] **Step 6: 패널 언어가 원래대로 돌아왔는지 확인**

```bash
curl -s http://127.0.0.1:3990/api/ui-language
```

기대: 촬영 전 값과 같다(`shoot()`의 `finally`가 되돌린다).

- [ ] **Step 7: 커밋**

그림은 본문 집필 때 취사선택하므로, 이 단계에서는 **하네스만** 커밋하고 이미지는 다음 계획에서 정리해 넣는다.

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
git add scripts/docs/shoot_server.py
git commit -m "feat(docs): 서버 관리 UI 스크린샷 자동 촬영 — 캡처 전 계정명 마스킹

Co-Authored-By: Claude Opus 5 (1M context) <noreply@anthropic.com>"
```

---

### Task 8: 클라이언트 촬영 목록

클라이언트는 Unity IL2CPP 투명 오버레이라 접근성 트리가 없어 자동 촬영이 불가능하다. 사용자가 찍을 수 있도록 무엇을 어떤 상태로 찍을지 적는다.

**Files:**
- Create: `docs/manual/SHOTLIST.md`

- [ ] **Step 1: 목록 작성**

`docs/manual/SHOTLIST.md`:
```markdown
# 클라이언트 스크린샷 촬영 목록

깃북 동기화 대상(`ko/`·`en/`) 밖에 있어 문서로 발행되지 않는 작업용 문서입니다.

## 촬영 규칙

* **한국어·영어 두 벌**을 찍습니다. 설정 창의 언어를 바꾼 뒤 같은 목록을 한 번 더 찍으세요.
* 저장 위치 — 한국어는 `docs/manual/ko/images/client/`, 영어는 `docs/manual/en/images/client/`.
* 파일 이름은 아래 번호의 `이름` 칸 그대로(`.png`).
* **계정 이름이 보이지 않게** — 경로가 나오는 화면은 찍은 뒤 알려 주세요. 확인하고 가리겠습니다.
* 창 하나만 나오게 자르고, 바탕화면의 다른 프로그램은 피해 주세요.

## 목록

| 번호 | 이름 | 무엇을 | 어떤 상태로 |
|---|---|---|---|
| 1 | `desktop` | 바탕화면 위 캐릭터 전체 | 캐릭터 + 입력창 + 화면 하단 상태등이 함께 보이게 |
| 2 | `tray-menu` | 트레이 아이콘 우클릭 메뉴 | 메뉴가 펼쳐진 상태 |
| 3 | `chat` | 캐릭터와 대화 중 | 말풍선에 답이 떠 있고 감정 이미지가 함께 보이게 |
| 4 | `settings-live2d` | 설정 창 Live2D 탭 | 캐릭터 드롭다운이 보이게 |
| 5 | `settings-graphics` | 설정 창 그래픽 탭 | |
| 6 | `settings-server` | 설정 창 서버 탭 | 주소·포트가 채워진 상태 |
| 7 | `settings-voice` | 설정 창 음성 탭 | |
| 8 | `settings-sound` | 설정 창 사운드 탭 | 출력 장치 드롭다운이 보이게 |
| 9 | `settings-etc` | 설정 창 기타 탭 | 실시간 대화 설정이 보이게 |
| 10 | `mapping` | 매핑 편집 창 | 표정·모션 목록이 채워진 상태 |
| 11 | `log` | 로그 창 | 대화가 몇 줄 쌓인 상태 |
| 12 | `guide` | 가이드 창 | 본문이 표시된 상태 |
| 13 | `lock` | 잠금 화면 | 비밀번호 입력 대기 |
| 14 | `update` | 설정 창 업데이트 탭 | 확인 결과가 표시된 상태 |

## 진행 표시

찍은 항목에 체크해 주세요.

- [ ] 한국어 1~14
- [ ] 영어 1~14
```

- [ ] **Step 2: 커밋**

```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI
git add docs/manual/SHOTLIST.md
git commit -m "docs(manual): 클라이언트 스크린샷 촬영 목록

Co-Authored-By: Claude Opus 5 (1M context) <noreply@anthropic.com>"
```

---

## 완료 기준

- [ ] `git grep -Il "<계정명>"` 0건, `git log -p --all | grep -c "<계정명>"` 0건
- [ ] 커밋 수가 치환 전과 같다
- [ ] `_backup/OpenMascotAI-prefilter.git` 에 옛 히스토리가 남아 있다
- [ ] `docs/manual/{ko,en}` 에 `.gitbook.yaml`·`SUMMARY.md`·`README.md` 가 있다
- [ ] `python -m pytest scripts/docs` 4 passed
- [ ] `docs/manual/{ko,en}/images/server/` 에 탭 10종 그림이 찍혔고, 표본 확인에서 계정명이 보이지 않는다
- [ ] `docs/manual/SHOTLIST.md` 가 있다

## 다음 단계 (사용자)

1. 깃북에 **빈 스페이스 2개**(한국어·영어)를 만들고 URL을 알려 준다.
2. 깃허브에 **비공개** 리포 `MelissaJSM/OpenMascotAI` 를 만들고 푸시한다.
3. 각 스페이스의 Git Sync에서 프로젝트 디렉터리를 `docs/manual/ko` · `docs/manual/en` 으로 지정해 연결하고, 동기화가 되는지 확인한다(스펙 §13 위험 항목).
4. `docs/manual/SHOTLIST.md` 의 클라이언트 그림을 찍는다.
