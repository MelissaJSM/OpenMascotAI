# Gemma4_QAT 다운로드 탭 재구성 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 라이브러리 탭의 모델 다운로드를 [필수 파일, Gemma4_QAT] 2개 탭으로 줄이고, Gemma4_QAT 탭에 E2B/E4B/12B/26B(A4B)/31B 사이즈당 단일 다운로드 행 5개만 둔다.

**Architecture:** 위젯 이름 규약(`{key}DownloadButton` 등 7종) 기반 자동 바인딩 구조는 그대로 두고, (1) 레지스트리를 5키로 축소, (2) NavController에서 Gemma 스택 네비게이션 제거, (3) `Ui/untitled.ui`에서 Gemma 탭 4개(tab_7/tab_14/tab_8/tab_15, 약 12,000줄)를 스크립트로 삭제하고 새 Gemma4_QAT 탭 XML을 삽입한다.

**Tech Stack:** Python 3.13(시스템 python, PyQt5 설치됨), PyQt5(.ui는 `uic.loadUi`로 로드), pytest (`pytest.ini`: testpaths=tests, pythonpath=.)

**스펙:** `docs/superpowers/specs/2026-08-03-gemma4-qat-download-tab-design.md`

**주의(git):** 이 저장소는 홈 디렉터리가 리포 루트다. `git add`는 반드시 프로젝트 상대 경로만 지정하고, git 명령은 느릴 수 있으니 타임아웃을 5~10분으로 잡는다. 커밋이 타임아웃돼도 실제로는 완료됐을 수 있으니 재시도 전에 `git log --oneline -1 -- <파일>`로 확인한다.

**확정 키/이름:**
- 레지스트리·위젯 접두어: `Gemma4_e2b`, `Gemma4_e4b`, `Gemma4_12b`, `Gemma4_26b_a4b`, `Gemma4_31b`
- 탭 이름: `Gemma4_QAT`, url_map은 전부 빈 문자열(미업로드 → 클릭 시 안내)

---

### Task 1: 레지스트리를 QAT 5키로 축소

**Files:**
- Modify: `Ui/model_registrys.py:24-48` (조합 생성 로직 → 5키 고정)
- Test: `tests/test_model_registrys.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_model_registrys.py`에서 `test_gguf_quant_levels_present`(27-30행)를 삭제하고, 그 자리에 아래 두 테스트를 추가한다:

```python
_QAT_KEYS = ["Gemma4_e2b", "Gemma4_e4b", "Gemma4_12b", "Gemma4_26b_a4b", "Gemma4_31b"]


def test_registry_is_exactly_the_five_qat_sizes():
    """다운로드 탭 축소: Gemma4 QAT 단일본 5종만 남긴다 (양자화 조합·Origin 제거)."""
    registry = build_default_registry()
    assert registry.items == _QAT_KEYS


def test_qat_urls_start_empty_so_buttons_stay_disabled():
    """리포 ID 미업로드 상태 — 클릭 시 '미업로드' 안내만 나와야 한다."""
    registry = build_default_registry()
    assert all(registry.url_map[k] == "" for k in registry.items)
```

나머지 기존 테스트(`test_every_item_has_a_url_map_entry`, `test_no_legacy_exllama_bpw_naming`, `test_tts1_removed_from_registry`, `test_emotion_router_moved_out_of_model_registry`, 필수 파일 테스트 전부)는 그대로 둔다 — 새 키 체계에서도 성립한다.

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_model_registrys.py -q`
Expected: `test_registry_is_exactly_the_five_qat_sizes` FAIL (items가 옛 조합 키), 나머지 PASS

- [ ] **Step 3: 최소 구현**

`Ui/model_registrys.py`의 24-48행(`_QUANT_LEVELS`, `_SIZE_TIERS`, `_GEMMA4_TIERS`, `_build_size_items`, `build_default_registry`)을 아래로 교체한다:

```python
# Gemma4 QAT 단일본 — 사이즈당 1항목 (양자화 선택·Hiyori/Origin 구분 없음)
_QAT_SIZE_KEYS = [
    "Gemma4_e2b",
    "Gemma4_e4b",
    "Gemma4_12b",
    "Gemma4_26b_a4b",
    "Gemma4_31b",
]


def build_default_registry() -> ModelRegistry:
    # GGUF 리포지토리 ID는 사용자가 변환/업로드하는 대로 채운다.
    # 지금은 전부 미업로드 상태(빈 문자열)이며, 다운로드 버튼은 값이 채워지기
    # 전까지 클릭 시 안내만 표시한다.
    return ModelRegistry(items=list(_QAT_SIZE_KEYS),
                         url_map={key: "" for key in _QAT_SIZE_KEYS})
```

파일 상단 주석(4-5행)의 "GGUF 양자화 레벨(Q4_K_M/...)로 구성" 문구를 "Gemma4 QAT 단일본(사이즈당 1항목)으로 구성"으로 고친다. `import` 중 더 이상 안 쓰는 것은 없다(`os`/`platform`/`server_config`는 필수 파일 레지스트리가 사용).

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_model_registrys.py -q`
Expected: 전부 PASS

- [ ] **Step 5: 연관 스위트 확인**

Run: `python -m pytest tests/test_download_controller_essentials.py tests/test_download_task.py -q`
Expected: 전부 PASS (컨트롤러는 items를 순회하며 위젯 없는 키를 건너뛰므로 영향 없음)

- [ ] **Step 6: 커밋**

```bash
git add Ui/model_registrys.py tests/test_model_registrys.py
git commit -m "feat: 모델 레지스트리를 Gemma4 QAT 5키로 축소"
```

---

### Task 2: NavController에서 Gemma 스택 네비게이션 제거

**Files:**
- Modify: `Ui/nav_controller.py` (전체 교체)
- Create: `tests/test_nav_controller.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_nav_controller.py` 생성:

```python
import sys

import pytest
from PyQt5.QtWidgets import QApplication, QDialog, QPushButton, QStackedWidget, QWidget

from Ui.nav_controller import NavController


@pytest.fixture(scope="module")
def qapp():
    return QApplication.instance() or QApplication(sys.argv[:1])


def _make_root(qapp):
    root = QDialog()
    root.LLMstackedWidget = QStackedWidget(root)
    root.LLMstackedWidget.addWidget(QWidget())
    root.LLMstackedWidget.addWidget(QWidget())
    root.LLMAdvancedButton = QPushButton(root)
    root.LLMGeneralButton = QPushButton(root)
    return root


def test_llm_page_toggle_works_without_gemma_widgets(qapp):
    """Gemma 탭 삭제 후에도 LLM 일반/고급 전환은 동작해야 한다.

    회귀 재현: 과거 required_widgets 검사에 Gemma 위젯 12종이 들어 있어,
    Gemma 위젯이 없으면 조기 반환으로 LLM 버튼 연결까지 통째로 건너뛰었다."""
    root = _make_root(qapp)
    NavController(root)
    assert root.LLMstackedWidget.currentIndex() == 0
    root.LLMAdvancedButton.click()
    assert root.LLMstackedWidget.currentIndex() == 1
    root.LLMGeneralButton.click()
    assert root.LLMstackedWidget.currentIndex() == 0


def test_missing_llm_widgets_do_not_crash(qapp):
    """위젯이 없는 루트(부분 UI 로드)에서도 생성만으로 예외가 없어야 한다."""
    NavController(QDialog())
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_nav_controller.py -q`
Expected: `test_llm_page_toggle_works_without_gemma_widgets` FAIL — 현재 구현은 Gemma 위젯이 없으면 조기 반환하므로 클릭해도 인덱스가 0에 머문다. `test_missing_llm_widgets_do_not_crash`는 PASS.

- [ ] **Step 3: 구현 (파일 전체 교체)**

`Ui/nav_controller.py` 전체를 아래로 교체한다:

```python
# ──────────────────────────────────────────────────────────────────────────────
# Ui/nav_controller.py
# StackedWidget 페이지 전환(네비게이션) 컨트롤러.
# 현재는 LLM 탭의 일반/고급 전환만 담당한다 (모델 다운로드 탭은 Gemma4_QAT
# 단일 페이지 구성이라 페이지 이동이 없다).
# ──────────────────────────────────────────────────────────────────────────────
import logging

from PyQt5.QtWidgets import QDialog

logger = logging.getLogger("system.controllers")


class NavController:
    def __init__(self, root: QDialog):
        self.w = root

        required_widgets = ("LLMstackedWidget", "LLMAdvancedButton", "LLMGeneralButton")
        for attr in required_widgets:
            if not hasattr(self.w, attr):
                logger.debug(f"[NavController] '{attr}' 위젯을 찾을 수 없어 네비게이션 연결을 건너뜁니다.")
                return

        self.w.LLMAdvancedButton.clicked.connect(self.on_llm_advanced)
        self.w.LLMGeneralButton.clicked.connect(self.on_llm_general)

    def _shift(self, stacked, delta: int, name: str):
        """
        QStackedWidget의 페이지를 이동시킵니다.
        :param stacked: 대상 QStackedWidget
        :param delta: 이동할 인덱스 변화량 (+1: 다음, -1: 이전)
        :param name: 로그용 이름
        """
        cur = stacked.currentIndex()
        cnt = stacked.count()
        new_idx = max(0, min(cnt - 1, cur + delta))
        stacked.setCurrentIndex(new_idx)
        logger.info(f"[{name}] 페이지 변경: {cur + 1} -> {new_idx + 1} (총 {cnt}페이지)")

    def on_llm_advanced(self): self._shift(self.w.LLMstackedWidget, +1, "LLM")
    def on_llm_general(self): self._shift(self.w.LLMstackedWidget, -1, "LLM")
```

- [ ] **Step 4: 통과 확인**

Run: `python -m pytest tests/test_nav_controller.py -q`
Expected: 2 PASS

- [ ] **Step 5: 커밋**

```bash
git add Ui/nav_controller.py tests/test_nav_controller.py
git commit -m "refactor: NavController에서 Gemma 스택 네비게이션 제거 — LLM 전환만 유지"
```

---

### Task 3: untitled.ui 수술 — Gemma 탭 4개 삭제 + Gemma4_QAT 탭 삽입

**Files:**
- Modify: `Ui/untitled.ui` (tab_7/tab_14/tab_8/tab_15 삭제, 새 탭 삽입, groupBox_2 툴팁 갱신)
- Create(스크래치, 커밋 안 함): `<scratchpad>/rebuild_qat_tab.py`
- Test: `tests/test_ui_layout.py`

- [ ] **Step 1: 실패하는 테스트 작성**

`tests/test_ui_layout.py` 끝에 추가한다:

```python
_QAT_KEYS = ("Gemma4_e2b", "Gemma4_e4b", "Gemma4_12b", "Gemma4_26b_a4b", "Gemma4_31b")


def test_model_tab_list_is_essential_plus_qat_only(main_ui):
    """모델 다운로드 내부 탭은 [필수 파일, Gemma4_QAT] 정확히 2개여야 한다."""
    titles = [main_ui.ModelTabList.tabText(i) for i in range(main_ui.ModelTabList.count())]
    assert titles == ["필수 파일", "Gemma4_QAT"]


def test_gemma4_qat_tab_has_all_download_rows(main_ui):
    """QAT 5종 각각에 다운로드 위젯 7종 세트가 있어야 바인딩 규약이 성립한다."""
    qat_page = main_ui.ModelTabList.widget(1)
    for key in _QAT_KEYS:
        for suffix in _DL_WIDGET_SUFFIXES:
            assert hasattr(main_ui, key + suffix), f"{key}{suffix} 누락"
            widget = getattr(main_ui, key + suffix)
            assert qat_page.isAncestorOf(widget), f"{key}{suffix}가 Gemma4_QAT 탭 밖에 있음"


def test_legacy_gemma_tabs_and_nav_widgets_removed(main_ui):
    """옛 Gemma 탭의 스택/이전·다음 버튼 잔재가 없어야 한다 (죽은 위젯 방지)."""
    for name in ("Gemma3StackedWidget", "Gemma4StackedWidget",
                 "Gemma3OriginStackedWidget", "Gemma4OriginStackedWidget",
                 "Gemma3PrevButton", "Gemma3NextButton",
                 "Gemma4PrevButton", "Gemma4NextButton",
                 "Gemma3_27b_2_0DownloadButton", "Gemma4_31b_2_0DownloadButton"):
        assert not hasattr(main_ui, name), f"{name} 잔재 존재"
```

- [ ] **Step 2: 실패 확인**

Run: `python -m pytest tests/test_ui_layout.py -q`
Expected: 새 테스트 3개 FAIL (탭이 5개, QAT 위젯 없음, 옛 위젯 존재), 기존 테스트 PASS

- [ ] **Step 3: 수술 스크립트 작성**

스크래치패드에 `rebuild_qat_tab.py` 작성 (커밋하지 않는 일회용 스크립트). 균형 카운트로 위젯 블록 경계를 계산하므로 줄 번호 변동에 안전하다:

```python
# -*- coding: utf-8 -*-
"""untitled.ui에서 Gemma 탭 4개(tab_7/tab_14/tab_8/tab_15)를 삭제하고
그 자리에 Gemma4_QAT 탭을 삽입한다. 프로젝트 루트에서 실행."""
import re
from pathlib import Path

UI = Path("Ui/untitled.ui")
lines = UI.read_text(encoding="utf-8").splitlines(keepends=True)

TITLES = {"tab_7": "Gemma3_Hiyori", "tab_14": "Gemma3_Origin",
          "tab_8": "Gemma4_Hiyori", "tab_15": "Gemma4_Origin"}


def find_widget_block(name):
    """<widget ... name="{name}"> 시작줄과, <widget/</widget> 균형이 맞는 끝줄을 찾는다."""
    start = next(i for i, l in enumerate(lines)
                 if f'<widget class="QWidget" name="{name}">' in l)
    depth = 0
    for i in range(start, len(lines)):
        depth += len(re.findall(r"<widget\b", lines[i]))
        depth -= lines[i].count("</widget>")
        if depth == 0:
            return start, i
    raise SystemExit(f"unbalanced block: {name}")


blocks = {}
for name, title in TITLES.items():
    s, e = find_widget_block(name)
    block_text = "".join(lines[s:e + 1])
    assert f"<string>{title}</string>" in block_text, f"{name}이 {title} 탭이 아님"
    blocks[name] = (s, e)

# 삭제 범위 겹침 방지 검증
spans = sorted(blocks.values())
for (s1, e1), (s2, e2) in zip(spans, spans[1:]):
    assert e1 < s2, "탭 블록이 겹침"

SIZES = [
    ("Gemma4_e2b", "Gemma4 E2B (QAT)"),
    ("Gemma4_e4b", "Gemma4 E4B (QAT)"),
    ("Gemma4_12b", "Gemma4 12B (QAT)"),
    ("Gemma4_26b_a4b", "Gemma4 26B-A4B (QAT)"),
    ("Gemma4_31b", "Gemma4 31B (QAT)"),
]

GROUP_TMPL = """<item>
<widget class="QGroupBox" name="{key}DownloadGroupBox">
 <property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
 <property name="title">
  <string>{title}</string>
 </property>
 <layout class="QGridLayout" name="{key}DownloadGridLayout">
 <item row="0" column="0">
<widget class="QLabel" name="{key}PercentLabel">
  <property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;{title} 다운로드의 진행률을 보여줍니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="text">
   <string>진행률: -</string>
  </property>
  <property name="alignment">
   <set>Qt::AlignCenter</set>
  </property>
 </widget>
</item>
 <item row="0" column="1">
<widget class="QLabel" name="{key}SpeedLabel">
  <property name="sizePolicy">
<sizepolicy hsizetype="Preferred" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;{title} 다운로드의 속도를 보여줍니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="text">
   <string>속도: -</string>
  </property>
  <property name="alignment">
   <set>Qt::AlignCenter</set>
  </property>
 </widget>
</item>
 <item row="0" column="2">
<widget class="QLabel" name="{key}EtaLabel">
  <property name="sizePolicy">
<sizepolicy hsizetype="Preferred" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;{title} 다운로드의 남은시간을 보여줍니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="text">
   <string>남은시간: -</string>
  </property>
  <property name="alignment">
   <set>Qt::AlignCenter</set>
  </property>
 </widget>
</item>
 <item row="0" column="3" colspan="2">
<widget class="QLabel" name="{key}StatusLabel">
  <property name="sizePolicy">
<sizepolicy hsizetype="Preferred" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;{title} 다운로드의 현재상황을 보여줍니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="text">
   <string>상태: 대기</string>
  </property>
  <property name="alignment">
   <set>Qt::AlignCenter</set>
  </property>
 </widget>
</item>
 <item row="1" column="0" colspan="3">
<widget class="QProgressBar" name="{key}ProgressBar">
  <property name="sizePolicy">
<sizepolicy hsizetype="Expanding" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;{title} 다운로드의 진행상황을 보여줍니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="value">
   <number>0</number>
  </property>
  <property name="textVisible">
   <bool>false</bool>
  </property>
 </widget>
</item>
 <item row="1" column="3">
<widget class="QPushButton" name="{key}DownloadButton">
  <property name="sizePolicy">
<sizepolicy hsizetype="Fixed" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;{title} 모델을 다운로드 합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="text">
   <string>다운로드</string>
  </property>
 </widget>
</item>
 <item row="1" column="4">
<widget class="QPushButton" name="{key}CancelButton">
  <property name="sizePolicy">
<sizepolicy hsizetype="Fixed" vsizetype="Fixed">
<horstretch>0</horstretch><verstretch>0</verstretch>
</sizepolicy>
</property>
  <property name="toolTip">
   <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;{title} 다운로드를 취소 합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
  </property>
  <property name="text">
   <string>취소</string>
  </property>
 </widget>
</item>
 </layout>
</widget>
</item>

"""

groups = "".join(GROUP_TMPL.format(key=key, title=title) for key, title in SIZES)

NEW_TAB = ("""          <widget class="QWidget" name="Gemma4QatTab">
           <attribute name="title">
            <string>Gemma4_QAT</string>
           </attribute>
           <layout class="QVBoxLayout" name="gemma4QatTabLayout">
""" + groups + """<item>
 <spacer name="gemma4QatSpacer">
  <property name="orientation">
   <enum>Qt::Vertical</enum>
  </property>
  <property name="sizeHint" stdset="0">
   <size><width>20</width><height>40</height></size>
  </property>
 </spacer>
</item>
           </layout>
          </widget>
""")

insert_at = blocks["tab_7"][0]
for s, e in sorted(blocks.values(), reverse=True):
    del lines[s:e + 1]
lines[insert_at:insert_at] = [NEW_TAB]
UI.write_text("".join(lines), encoding="utf-8")
print(f"done — 새 파일 줄 수: {len(lines)}")
```

- [ ] **Step 4: 스크립트 실행 + 로드 검증**

프로젝트 루트에서:

Run: `python <scratchpad>/rebuild_qat_tab.py`
Expected: `done — 새 파일 줄 수: ...` (기존 17,829줄에서 약 12,000줄 감소)

Run: `python -c "import sys; from PyQt5 import uic; from PyQt5.QtWidgets import QApplication; app=QApplication(sys.argv[:1]); ui=uic.loadUi('Ui/untitled.ui'); print('load ok', ui.Gemma4_31bDownloadButton is not None)"`
Expected: `load ok True` (XML이 깨졌으면 여기서 예외)

- [ ] **Step 5: groupBox_2 툴팁에서 Hiyori/Origin 설명 제거**

`Ui/untitled.ui`에서 "모델 다운로드" 그룹박스(`groupBox_2`)의 toolTip 문자열(수술 전 3433행 부근, `Hiyori: 사전에 히요리 컨셉이...` 포함 줄)을 아래로 교체한다 (Edit 도구, 한 줄):

기존:
```
<string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;모델을 다운로드합니다&lt;/p&gt;&lt;p&gt;필수 파일: llama.cpp·GptSoVits·ffmpeg(윈도우)·감정분석·검색분류 (구동 필수)&lt;/p&gt;&lt;p&gt;Hiyori: 사전에 히요리 컨셉이 합쳐진 모델(강력한 컨셉)&lt;/p&gt;&lt;p&gt;Origin: 순수 모델(자유로운 컨셉 가능)&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
```

교체:
```
<string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;모델을 다운로드합니다&lt;/p&gt;&lt;p&gt;필수 파일: llama.cpp·GptSoVits·ffmpeg(윈도우)·감정분석·검색분류 (구동 필수)&lt;/p&gt;&lt;p&gt;Gemma4_QAT: 사이즈별 QAT 단일본 (E2B/E4B/12B/26B-A4B/31B)&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
```

- [ ] **Step 6: 통과 확인**

Run: `python -m pytest tests/test_ui_layout.py tests/test_nav_controller.py -q`
Expected: 전부 PASS

- [ ] **Step 7: 커밋**

```bash
git add Ui/untitled.ui tests/test_ui_layout.py
git commit -m "feat: 다운로드 탭을 필수 파일 + Gemma4_QAT 2개로 축소 — QAT 5행 신설"
```

---

### Task 4: 전체 스위트 + 실앱 로드 확인

- [ ] **Step 1: 전체 테스트 실행**

Run: `python -m pytest -q`
Expected: 전부 PASS (기준: 기존 571개에서 증감 반영). 실패 시 원인을 고치기 전에는 완료 선언 금지.

- [ ] **Step 2: 앱 UI 로드 스모크 (선택 — 서버 미기동)**

`ui_main.py`는 서버 기동까지 얽혀 있으므로, uic 로드 + NavController/DownloadController 바인딩 경로가 위 테스트로 커버됨을 확인하는 선에서 마친다. 실앱 스모크는 사용자 수동 확인 항목으로 남긴다.

- [ ] **Step 3: 미결 사항 기록**

작업 완료 보고에 다음 미결을 명시한다:
- QAT 리포 ID 채우기 (url_map — 업로드 후)
- 실앱 수동 스모크 (라이브러리 탭 열어 2탭 확인)
