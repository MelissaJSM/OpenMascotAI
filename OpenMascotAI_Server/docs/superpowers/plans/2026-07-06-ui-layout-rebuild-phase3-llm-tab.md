# UI 레이아웃 재구축 - Phase 3: LLM 탭 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `Ui/untitled.ui`의 "LLM" 탭(`QWidget` `LLMTab`) 내부를 절대좌표에서 Qt 레이아웃으로 재구축한다. 이 탭은 모델 선택 영역(`LLMFindGroupBox`), 2페이지짜리 `QStackedWidget`(일반 설정 / 고급 설정), 그 안에 5열 GPU 선택 그리드와 8행 샘플러 설정 그리드를 포함하는, 지금까지 Phase 중 가장 복잡한 탭이다.

**Architecture:** `LLMTab`에 최상위 `QVBoxLayout`을 부여해 [모델 선택 그룹박스 → 스택위젯 → SQL 불러오기 버튼] 순으로 배치한다. 스택위젯의 각 페이지에도 자체 레이아웃을 부여한다. 반복되는 GPU 5열 그리드와 샘플러 8행 그리드는 `QGridLayout`으로 변환하는데, 위젯이 많고(GPU 그리드 26개, 샘플러 그리드 16개) 문서상 순서와 시각적 순서가 다른 곳이 있어(뒤에서 설명), 손으로 XML을 옮겨적기보다 **작은 재사용 가능한 Python 헬퍼 함수** 기반 스크립트로 처리한다.

**Tech Stack:** PyQt5 5.15 (`uic.loadUi` 런타임 로딩), Qt Designer `.ui` XML.

**참고 문서:**
- 스펙: `docs/superpowers/specs/2026-07-06-ui-layout-rebuild-design.md`
- Phase 1 플랜(완료): `docs/superpowers/plans/2026-07-06-ui-layout-rebuild-phase1-foundation.md` — 스크립트 기반 접근의 선례.
- Phase 2 플랜(완료): `docs/superpowers/plans/2026-07-06-ui-layout-rebuild-phase2-monitoring-tab.md` — 단순 탭에 대한 수동 Edit 방식의 선례.

---

## 중요: git 저장소 범위 주의사항

이 저장소의 git root는 `C:/Users/USERNAME` 전체이며, `Documents/GitHub/Lucia_backup` 밖에 있는 무관한 다른 프로젝트도 같은 저장소에 포함되어 있다. **`git add -A`, `git add .`, `git commit -a` 등 범위가 넓은 명령은 절대 사용하지 않는다.** 항상 `Documents/GitHub/Lucia_backup` 하위의 구체적 파일 경로만 `git add`에 명시한다. 이 작업은 `ui-layout-rebuild` 브랜치에서 이어서 진행한다 (`git branch --show-current`으로 확인).

**과거 timeout 관련 안내**: 이 환경에서는 `git commit`이 종종 "2분 타임아웃(exit 143)"을 보고하지만 실제로는 커밋이 완료되어 있는 경우가 많다 (느린 pre-commit hook으로 추정). 타임아웃이 뜨면 당황하지 말고 `git log --oneline -3`으로 커밋이 실제로 생겼는지 먼저 확인한다. 또한 `git` 명령이 `Unable to create '.../index.lock': File exists` 에러를 내면, `tasklist | grep -i git` (또는 `ps aux | grep git`)으로 실제로 실행 중인 git 프로세스가 있는지 먼저 확인하고, 없다면 (이전 타임아웃으로 남은 stale lock) `rm` 으로 lock 파일만 제거한 뒤 재시도한다 — 어떤 프로세스가 들고 있는지 먼저 확인 없이 지우지 않는다.

- [x] **Step 0: 브랜치 확인**

Run: `git branch --show-current`
Expected: `ui-layout-rebuild`.

---

## 실제 파일 구조 (사전 조사 결과)

`Ui/untitled.ui`에서 `LLMTab` 위젯은 (Phase 2 커밋 이후 기준) 210~2044번째 줄, 1835줄에 걸쳐 있다. 아래는 위젯명 + geometry(x,y,width,height)를 포함한 구조 트리다 (실행 전 반드시 재확인할 것 — 정확한 줄 번호는 이전 Phase 커밋에 따라 달라질 수 있으나, 아래 스크립트들은 전부 **위젯 이름 기반 텍스트 검색**을 사용하므로 줄 번호 변화에 영향받지 않는다):

```
LLMTab (QWidget)
├── LLMFindGroupBox (10,10,791,111) "LLM 모델"
│   ├── LLMFindButton (20,22,111,31) "찾기"
│   ├── LLMLocationGroupBox (150,10,621,51) "정보"
│   │   ├── LLMLocationTextBrowser (10,20,381,31)
│   │   └── LLMModelTextBrowser (400,20,211,31)
│   ├── MmprojStatusLabel (20,72,121,31) "Vision(mmproj)"
│   ├── MmprojPathTextBrowser (150,72,471,31)
│   └── MmprojFindButton (630,72,141,31) "수동 지정"
├── LLMstackedWidget (0,120,811,541) currentIndex=0
│   ├── page (QWidget)
│   │   ├── LLMSettingGroupBox (10,10,791,491) "LLM 일반 설정"
│   │   │   ├── LLMOutputInGroupBox (20,20,751,81) "LLM 출력"
│   │   │   │   ├── LLMOutputLabel (10,30,121,31)
│   │   │   │   ├── LLMOutputSpinBox (130,30,121,31)
│   │   │   │   ├── ModelSelectGroup (270,20,461,31) — native QWidget, 자식 없음, Python 코드에서 참조 안 됨 (죽은 위젯, grep으로 확인 — Task 3에서 삭제됨)
│   │   │   │   ├── CommuLogLabel (274,30,91,31)
│   │   │   │   ├── CommuLogSpinBox (380,30,111,31)
│   │   │   │   ├── LLMQuantLabel (507,30,101,31)
│   │   │   │   └── LLMCacheQuantComboBox (620,30,111,31)
│   │   │   ├── GPUGroupBox (20,116,751,311) "GPU"
│   │   │   │   └── groupBox_55 (20,20,711,271) "gpu 선택" — 5열 GPU 그리드, 아래 표 참조
│   │   │   └── LLMOutputInGroupBox_3 (20,430,751,51) "CPU / GPU 레이어"
│   │   │       ├── ThreadLabel (10,13,201,31)
│   │   │       └── ThreadComboBox (270,13,461,31)
│   │   └── LLMAdvancedButton (650,510,121,31) "고급 설정 >>"
│   └── page_2 (QWidget)
│       ├── groupBox_57 (10,30,791,461) "LLM 고급 설정" — 8행 샘플러 그리드, 아래 표 참조
│       └── LLMGeneralButton (650,510,121,31) "<< 일반 설정"
└── LoadCommandButtonLLM (80,664,631,31) "SQL 서버에서 불러오기"
```

**⚠️ 문서상 순서 ≠ 시각적 순서 (주의):**
1. `LoadCommandButtonLLM`은 문서에서 `LLMstackedWidget`보다 **앞**에 나오지만(369번째 줄 부근), 시각적으로는 스택위젯 **아래**(y=664)에 있다. `LLMTab`의 최상위 `QVBoxLayout`에서는 [`LLMFindGroupBox`, `LLMstackedWidget`, `LoadCommandButtonLLM`] 순서로 담아야 한다.
2. `LLMOutputInGroupBox` 안에서 `LLMCacheQuantComboBox`/`LLMQuantLabel`은 문서에서 `CommuLogLabel`/`CommuLogSpinBox`보다 **앞**에 나오지만, x좌표 기준 시각적 순서는 `CommuLogLabel`(274) → `CommuLogSpinBox`(380) → `LLMQuantLabel`(507) → `LLMCacheQuantComboBox`(620)다. `QHBoxLayout`에서는 이 시각적 순서대로 아이템을 넣어야 한다.

**objectName 보존 필수 (grep으로 확인됨, `Ui/controllers.py` 발췌):**
```
self.w.LLMAdvancedButton.clicked.connect(self.on_llm_advanced)
self.w.LLMGeneralButton.clicked.connect(self.on_llm_general)
def on_llm_advanced(self): self._shift(self.w.LLMstackedWidget, +1, "LLM")
def on_llm_general(self): self._shift(self.w.LLMstackedWidget, -1, "LLM")
getattr(self.w, f"GpuImage{i}", None)      # i = 0..4
getattr(self.w, f"GpuLabel{i}", None)      # i = 0..4
getattr(self.w, f"GpuCheckBox{i}", None)   # i = 0..4
getattr(self.w, f"GpuSpinBox{i}", None)    # i = 0..4
getattr(self.w, f"GpuPercentLabel{i}", None)  # i = 0..4
getattr(self.w, "ParallelCheckBox", None)
```
`GpuCheckBox0`~`4`는 이미 `sizePolicy` (Minimum/Fixed)가 지정되어 있음 — 건드리지 않는다. 그 외 위 목록의 모든 이름은 그대로 유지해야 한다. `LLMSettingGroupBox`, `LLMOutputInGroupBox`, `GPUGroupBox`, `groupBox_55`, `groupBox_57`, `LLMOutputInGroupBox_3`, `LLMLocationGroupBox` 등 컨테이너 이름은 Python 코드에서 참조되지 않는다 (grep으로 확인, 컨테이너 역할만 함).

---

### Task 1: 공용 헬퍼 스크립트 작성

**Files:**
- Create (임시, 작업 완료 후 삭제): `Ui/_rebuild_phase3_helpers.py`

이 파일은 Task 2~5에서 공통으로 쓰는 함수 3개를 담는다: 위젯을 이름으로 찾아 span(시작~끝 문자 위치)을 반환하는 함수, 그 위젯을 `<item>`으로 감싸는 함수, 그 위젯을 다른 위치로 옮기는 함수. Phase 1에서 겪은 "손으로 XML을 옮겨적다가 앵커가 어긋나는" 문제를 피하기 위해, 위젯 이름 기반 검색 + 태그 깊이 추적 방식을 쓴다.

- [x] **Step 1: 헬퍼 파일 작성**

```python
import re

def find_widget_span(content, widget_name):
    """content 안에서 <widget ... name="widget_name"> 여는 태그부터 짝이 맞는
    </widget> 까지의 (start, end) 문자 오프셋을 반환한다. end는 </widget> 바로 다음 위치."""
    m = re.search(r'<widget class="\w+" name="' + re.escape(widget_name) + r'"[^>]*>', content)
    if not m:
        raise ValueError(f"widget not found: {widget_name}")
    start = m.start()
    pos = m.end()
    depth = 1
    tag_re = re.compile(r'<widget\b[^>]*>|</widget>')
    while depth > 0:
        m2 = tag_re.search(content, pos)
        if not m2:
            raise ValueError(f"unbalanced <widget> tags scanning past {widget_name}")
        if m2.group(0) == '</widget>':
            depth -= 1
        else:
            depth += 1
        pos = m2.end()
    return start, pos


def wrap_as_item(content, widget_name, item_attrs=""):
    """widget_name을 <item {item_attrs}>...</item>으로 감싼다 (제자리에서, 이동 없음)."""
    start, end = find_widget_span(content, widget_name)
    widget_text = content[start:end]
    open_tag = f"<item {item_attrs}>" if item_attrs else "<item>"
    wrapped = f"{open_tag}\n{widget_text}\n</item>\n"
    return content[:start] + wrapped + content[end:]


def move_widget_before(content, widget_name, before_widget_name):
    """widget_name 전체 블록을 현재 위치에서 잘라내어, before_widget_name의
    여는 태그 바로 앞에 붙여넣는다."""
    start, end = find_widget_span(content, widget_name)
    widget_text = content[start:end]
    content_without = content[:start] + content[end:]
    m = re.search(r'<widget class="\w+" name="' + re.escape(before_widget_name) + r'"[^>]*>', content_without)
    if not m:
        raise ValueError(f"target widget not found: {before_widget_name}")
    insert_at = m.start()
    return content_without[:insert_at] + widget_text + "\n" + content_without[insert_at:]
```

이 내용을 `Ui/_rebuild_phase3_helpers.py`에 저장한다. (사람이 직접 실행할 코드가 아니라, Task 2~5의 스크립트가 `from _rebuild_phase3_helpers import ...` 형태로 불러다 쓰는 라이브러리다. Task 5 완료 후 삭제한다.)

- [x] **Step 2: 헬퍼 함수 자체 검증**

```bash
cd Ui
python3 - <<'EOF'
from _rebuild_phase3_helpers import find_widget_span, wrap_as_item, move_widget_before

sample = '''<a><widget class="QLabel" name="X"><widget class="QLabel" name="Y"></widget></widget><widget class="QPushButton" name="Z"></widget></a>'''
s, e = find_widget_span(sample, "X")
assert sample[s:e] == '<widget class="QLabel" name="X"><widget class="QLabel" name="Y"></widget></widget>', sample[s:e]

wrapped = wrap_as_item(sample, "Z", 'row="0" column="1"')
assert '<item row="0" column="1">' in wrapped
assert '<widget class="QPushButton" name="Z"></widget>' in wrapped
assert '</item>' in wrapped

moved = move_widget_before(sample, "Z", "X")
assert moved.index('name="Z"') < moved.index('name="X"'), "Z should now come before X"
print("helper self-test OK")

# 실제 파일의 위젯 중 일부는 name= 뒤에 추가 속성(예: native="true")이 붙어 있다
# (예: ModelSelectGroup). 여는 태그 정규식이 "name=...\">"로 바로 끝난다고
# 가정하면 이런 위젯을 찾지 못하므로, 이 케이스도 반드시 통과해야 한다.
sample2 = '<a><widget class="QWidget" name="ModelSelectGroup" native="true"></widget><widget class="QLabel" name="Q"></widget></a>'
s2, e2 = find_widget_span(sample2, "ModelSelectGroup")
assert sample2[s2:e2] == '<widget class="QWidget" name="ModelSelectGroup" native="true"></widget>', sample2[s2:e2]
moved2 = move_widget_before(sample2, "Q", "ModelSelectGroup")
assert moved2.index('name="Q"') < moved2.index('name="ModelSelectGroup"')
print("native-attribute regression test OK")
EOF
cd ..
```

Expected: `helper self-test OK`와 `native-attribute regression test OK` 출력, 에러 없음.

---

### Task 2: `LLMTab` 최상위 구조 + `LLMFindGroupBox` + `LLMLocationGroupBox`

**Files:**
- Modify: `Ui/untitled.ui`

- [x] **Step 1: 현재 상태 확인**

Run: `grep -n 'name="LLMTab"\|name="LLMFindGroupBox"\|name="LoadCommandButtonLLM"\|name="LLMstackedWidget"' Ui/untitled.ui`

`LLMTab`이 QWidget으로, `LLMFindGroupBox`/`LoadCommandButtonLLM`/`LLMstackedWidget`이 모두 QGroupBox/QPushButton/QStackedWidget으로 나오는지 확인한다. 순서는 문서상 `LLMFindGroupBox` → `LoadCommandButtonLLM` → `LLMstackedWidget`이어야 한다 (스펙 문서의 "문서상 순서 ≠ 시각적 순서" 참고).

- [x] **Step 2: 스크립트 작성 및 실행**

```python
import io
import sys
sys.path.insert(0, "Ui")
from _rebuild_phase3_helpers import find_widget_span, wrap_as_item, move_widget_before

PATH = "Ui/untitled.ui"
with io.open(PATH, "r", encoding="utf-8", newline="") as f:
    raw = f.read()
content = raw.replace("\r\n", "\n")

# 1) LLMTab 최상위: LLMFindGroupBox / LLMstackedWidget / LoadCommandButtonLLM 을
#    이 순서로 담는 QVBoxLayout(llmTabLayout) 추가.
#    문서 순서가 시각 순서와 다르므로, 먼저 LoadCommandButtonLLM을
#    LLMstackedWidget 뒤로 옮긴다 (여는 태그를 못 찾도록, "LLMTab" 자체가 아니라
#    LLMTab 내부의 마지막 위젯인 LLMstackedWidget 뒤에 옮기기 위해
#    "LLMTab 닫는 태그 앞"에 삽입하는 방식을 쓴다).
start_tab, end_tab = find_widget_span(content, "LLMTab")
# LLMstackedWidget이 끝나는 지점(= LLMTab이 끝나기 직전) 바로 앞에 LoadCommandButtonLLM을 삽입
_, end_stacked = find_widget_span(content, "LLMstackedWidget")
s_btn, e_btn = find_widget_span(content, "LoadCommandButtonLLM")
btn_text = content[s_btn:e_btn]
content = content[:s_btn] + content[e_btn:]
# LLMstackedWidget의 끝 위치가 btn 제거로 인해 앞으로 당겨졌을 수 있으므로 다시 찾는다
_, end_stacked = find_widget_span(content, "LLMstackedWidget")
content = content[:end_stacked] + "\n" + btn_text + content[end_stacked:]

# 2) 이제 문서 순서가 [LLMFindGroupBox, LLMstackedWidget, LoadCommandButtonLLM]이 됨.
#    각각을 <item>으로 감싼다 (LLMFindGroupBox는 사이즈폴리시도 함께 추가해야 하므로
#    아래 3)에서 처리하고, 여기서는 LLMstackedWidget과 LoadCommandButtonLLM만 감싼다).
content = wrap_as_item(content, "LoadCommandButtonLLM")
content = wrap_as_item(content, "LLMstackedWidget")

# 3) LLMFindGroupBox에 sizePolicy(Expanding/Fixed) 추가 후 <item>으로 감싼다.
old_lfgb = '''<widget class="QGroupBox" name="LLMFindGroupBox">
         <property name="geometry">
          <rect>
           <x>10</x>
           <y>10</y>
           <width>791</width>
           <height>111</height>
          </rect>
         </property>
         <property name="title">
          <string>LLM 모델</string>
         </property>'''
new_lfgb = '''<widget class="QGroupBox" name="LLMFindGroupBox">
         <property name="sizePolicy">
          <sizepolicy hsizetype="Expanding" vsizetype="Fixed">
           <horstretch>0</horstretch>
           <verstretch>0</verstretch>
          </sizepolicy>
         </property>
         <property name="title">
          <string>LLM 모델</string>
         </property>'''
assert content.count(old_lfgb) == 1, content.count(old_lfgb)
content = content.replace(old_lfgb, new_lfgb)
content = wrap_as_item(content, "LLMFindGroupBox")

# 4) LLMTab 여는 태그 바로 뒤에 llmTabLayout 여는 태그를, 닫는 태그 바로 앞에
#    </layout>를 추가해서 위 3개 <item>을 감싼다.
old_open = '''<widget class="QWidget" name="LLMTab">
        <attribute name="title">
         <string>LLM</string>
        </attribute>'''
new_open = '''<widget class="QWidget" name="LLMTab">
        <attribute name="title">
         <string>LLM</string>
        </attribute>
        <layout class="QVBoxLayout" name="llmTabLayout">'''
assert content.count(old_open) == 1, content.count(old_open)
content = content.replace(old_open, new_open)

start_tab, end_tab = find_widget_span(content, "LLMTab")
# end_tab은 </widget> 바로 다음 위치이므로, </widget> 앞에 </layout>을 삽입한다.
close_widget = "</widget>"
insert_at = content.rfind(close_widget, start_tab, end_tab)
content = content[:insert_at] + "</layout>\n" + content[insert_at:]

# 5) LLMLocationGroupBox: 자식 2개(TextBrowser)를 QHBoxLayout으로.
old_llg = '''<widget class="QGroupBox" name="LLMLocationGroupBox">
          <property name="geometry">
           <rect>
            <x>150</x>
            <y>10</y>
            <width>621</width>
            <height>51</height>
           </rect>
          </property>
          <property name="title">
           <string>정보</string>
          </property>'''
new_llg = '''<widget class="QGroupBox" name="LLMLocationGroupBox">
          <property name="sizePolicy">
           <sizepolicy hsizetype="Expanding" vsizetype="Fixed">
            <horstretch>0</horstretch>
            <verstretch>0</verstretch>
           </sizepolicy>
          </property>
          <property name="title">
           <string>정보</string>
          </property>
          <layout class="QHBoxLayout" name="llmLocationLayout">'''
assert content.count(old_llg) == 1, content.count(old_llg)
content = content.replace(old_llg, new_llg)
content = wrap_as_item(content, "LLMLocationTextBrowser", 'stretch="2"')
content = wrap_as_item(content, "LLMModelTextBrowser", 'stretch="1"')
# LLMLocationGroupBox 닫는 태그 바로 앞에 </layout> 삽입
s_llg, e_llg = find_widget_span(content, "LLMLocationGroupBox")
insert_at = content.rfind(close_widget, s_llg, e_llg)
content = content[:insert_at] + "</layout>\n" + content[insert_at:]

content = content.replace("\n", "\r\n")
with io.open(PATH, "w", encoding="utf-8", newline="") as f:
    f.write(content)
print("Task 2 script done")
```

이 스크립트를 실행한다 (파이썬 REPL 히어독 형태로, 리포지토리 루트에서):

```bash
python3 - <<'EOF'
# 위 코드 전체를 여기 붙여넣어 실행
EOF
```

- [x] **Step 3: XML 유효성 확인**

Run: `python -c "import xml.etree.ElementTree as ET; ET.parse('Ui/untitled.ui'); print('OK')"`
Expected: `OK`.

- [x] **Step 4: 구조 확인**

```bash
python3 - <<'EOF'
import xml.etree.ElementTree as ET
tree = ET.parse('Ui/untitled.ui')
root = tree.getroot()
llm_tab = root.find('.//widget[@name="LLMTab"]')
layout = llm_tab.find('layout')
assert layout.get('name') == 'llmTabLayout'
items = layout.findall('item')
names = [it.find('widget').get('name') for it in items]
print('llmTabLayout order:', names)
assert names == ['LLMFindGroupBox', 'LLMstackedWidget', 'LoadCommandButtonLLM'], names

find_box = root.find('.//widget[@name="LLMFindGroupBox"]')
assert find_box.find('property[@name="sizePolicy"]') is not None
loc_box = root.find('.//widget[@name="LLMLocationGroupBox"]')
loc_layout = loc_box.find('layout')
loc_names = [it.find('widget').get('name') for it in loc_layout.findall('item')]
print('llmLocationLayout order:', loc_names)
assert loc_names == ['LLMLocationTextBrowser', 'LLMModelTextBrowser'], loc_names
print("Task 2 structure OK")
EOF
```

Expected: `llmTabLayout order: ['LLMFindGroupBox', 'LLMstackedWidget', 'LoadCommandButtonLLM']`, `llmLocationLayout order: ['LLMLocationTextBrowser', 'LLMModelTextBrowser']`, `Task 2 structure OK`.

- [x] **Step 5: objectName 무결성 확인**

```bash
python3 - <<'EOF'
import xml.etree.ElementTree as ET
from collections import Counter
tree = ET.parse('Ui/untitled.ui')
root = tree.getroot()
names = [el.get('name') for tag in ('widget','layout','spacer','action') for el in root.iter(tag) if el.get('name')]
c = Counter(names)
dups = {k: v for k, v in c.items() if v > 1}
print('total names:', len(names), 'duplicates:', dups)
for n in ('LLMFindButton','LLMLocationGroupBox','LLMLocationTextBrowser','LLMModelTextBrowser',
          'MmprojStatusLabel','MmprojPathTextBrowser','MmprojFindButton','LoadCommandButtonLLM',
          'LLMstackedWidget','LLMAdvancedButton','LLMGeneralButton'):
    assert c.get(n) == 1, (n, c.get(n))
print('Task 2 objectNames OK')
EOF
```

Expected: `duplicates: {}`, `Task 2 objectNames OK`.

- [x] **Step 6: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "$(cat <<'EOF'
refactor: apply Qt layouts to the LLM tab's top-level structure

LLMTab's three top-level children (LLMFindGroupBox, LLMstackedWidget,
LoadCommandButtonLLM) were absolutely positioned with no layout, and
LoadCommandButtonLLM appeared before LLMstackedWidget in the document
despite being visually below it. Adds llmTabLayout (QVBoxLayout)
wrapping them in visual order, gives LLMFindGroupBox/LLMLocationGroupBox
sizePolicy + their own layouts (grid/hbox) so the model-picker row
resizes with the window instead of staying pinned.

Co-Authored-By: Claude Sonnet 5 <noreply@anthropic.com>
EOF
)"
```

---

### Task 3: "page" 구조 + `LLMSettingGroupBox` + `LLMOutputInGroupBox` + `LLMOutputInGroupBox_3`

**Files:**
- Modify: `Ui/untitled.ui`

이 Task는 `LLMstackedWidget`의 첫 페이지(`page`, "일반 설정") 내부를 다룬다. GPU 그리드(`groupBox_55`)는 Task 4에서 별도로 다룬다 — 여기서는 `GPUGroupBox`에 자체 레이아웃만 부여해 `groupBox_55`를 감싸고, `groupBox_55` 내부는 건드리지 않는다.

- [x] **Step 1: 스크립트 작성 및 실행**

```python
import io
import sys
sys.path.insert(0, "Ui")
from _rebuild_phase3_helpers import find_widget_span, wrap_as_item, move_widget_before

PATH = "Ui/untitled.ui"
with io.open(PATH, "r", encoding="utf-8", newline="") as f:
    raw = f.read()
content = raw.replace("\r\n", "\n")

# 1) "page": LLMSettingGroupBox(Expanding/Expanding) + LLMAdvancedButton을
#    오른쪽 정렬한 QHBoxLayout(스프링+버튼)을 담는 QVBoxLayout(pageLayout).
old_page = '''<widget class="QWidget" name="page">
          <widget class="QGroupBox" name="LLMSettingGroupBox">
           <property name="geometry">
            <rect>
             <x>10</x>
             <y>10</y>
             <width>791</width>
             <height>491</height>
            </rect>
           </property>
           <property name="title">
            <string>LLM 일반 설정</string>
           </property>'''
new_page = '''<widget class="QWidget" name="page">
          <layout class="QVBoxLayout" name="pageLayout">
           <item>
            <widget class="QGroupBox" name="LLMSettingGroupBox">
             <property name="sizePolicy">
              <sizepolicy hsizetype="Expanding" vsizetype="Expanding">
               <horstretch>0</horstretch>
               <verstretch>0</verstretch>
              </sizepolicy>
             </property>
             <property name="title">
              <string>LLM 일반 설정</string>
             </property>'''
assert content.count(old_page) == 1, content.count(old_page)
content = content.replace(old_page, new_page)

# LLMSettingGroupBox 닫는 태그 바로 뒤, LLMAdvancedButton 시작 전에
# item 닫기 + 버튼 행(스프링+버튼) 열기를 삽입한다.
old_between = '''</widget>
          <widget class="QPushButton" name="LLMAdvancedButton">
           <property name="geometry">
            <rect>
             <x>650</x>
             <y>510</y>
             <width>121</width>
             <height>31</height>
            </rect>
           </property>'''
new_between = '''</widget>
           </item>
           <item>
            <layout class="QHBoxLayout" name="llmAdvancedButtonRow">
             <item>
              <spacer name="llmAdvancedButtonSpacer">
               <property name="orientation">
                <enum>Qt::Horizontal</enum>
               </property>
               <property name="sizeHint" stdset="0">
                <size>
                 <width>40</width>
                 <height>20</height>
                </size>
               </property>
              </spacer>
             </item>
             <item>
              <widget class="QPushButton" name="LLMAdvancedButton">
               <property name="geometry">
                <rect>
                 <x>650</x>
                 <y>510</y>
                 <width>121</width>
                 <height>31</height>
                </rect>
               </property>'''
assert content.count(old_between) == 1, content.count(old_between)
content = content.replace(old_between, new_between)

# "page" 닫는 태그 바로 앞에서 열어둔 태그들을 닫는다:
# LLMAdvancedButton </widget> -> </item> -> </layout>(llmAdvancedButtonRow) -> </item> -> </layout>(pageLayout)
s_page, e_page = find_widget_span(content, "page")
close_widget = "</widget>"
# 주의: rfind(close_widget, s_page, e_page)는 "page" 자신의 닫는 태그를 찾는다
# (e_page가 "page" 자신의 </widget> 바로 다음 위치이므로, 그 태그 자체가 검색
# 범위의 마지막 항목이기 때문). 따라서 반환된 위치에 그대로("+len(close_widget)"
# 없이) 삽입해야 "page" 자신이 닫히기 직전에 새 태그들이 들어간다.
# "+len(close_widget)"을 더해 그 뒤에 삽입하면 "page"가 이미 닫힌 다음에
# 삽입되어 구조가 깨진다 (실제로 이 실수로 XML이 깨지는 버그가 있었다).
insert_at = content.rfind(close_widget, s_page, e_page)
content = (content[:insert_at] +
           "</item>\n"
           "</layout>\n"
           "</item>\n"
           "</layout>\n"
           + content[insert_at:])

# 2) LLMSettingGroupBox 내부: LLMOutputInGroupBox / GPUGroupBox / LLMOutputInGroupBox_3
#    를 순서대로 담는 QVBoxLayout(llmSettingGroupBoxLayout).
old_lsgb = '''<widget class="QGroupBox" name="LLMOutputInGroupBox">
            <property name="geometry">
             <rect>
              <x>20</x>
              <y>20</y>
              <width>751</width>
              <height>81</height>
             </rect>
            </property>
            <property name="title">
             <string>LLM 출력</string>
            </property>'''
new_lsgb = '''<layout class="QVBoxLayout" name="llmSettingGroupBoxLayout">
             <item>
              <widget class="QGroupBox" name="LLMOutputInGroupBox">
               <property name="sizePolicy">
                <sizepolicy hsizetype="Expanding" vsizetype="Fixed">
                 <horstretch>0</horstretch>
                 <verstretch>0</verstretch>
                </sizepolicy>
               </property>
               <property name="title">
                <string>LLM 출력</string>
               </property>'''
assert content.count(old_lsgb) == 1, content.count(old_lsgb)
content = content.replace(old_lsgb, new_lsgb)

# LLMOutputInGroupBox 닫는 태그 뒤에 item 닫기, GPUGroupBox sizePolicy 추가.
old_gpu_open = '''<widget class="QGroupBox" name="GPUGroupBox">
            <property name="geometry">
             <rect>
              <x>20</x>
              <y>116</y>
              <width>751</width>
              <height>311</height>
             </rect>
            </property>
            <property name="title">
             <string>GPU</string>
            </property>'''
new_gpu_open = '''</item>
             <item>
              <widget class="QGroupBox" name="GPUGroupBox">
               <property name="sizePolicy">
                <sizepolicy hsizetype="Expanding" vsizetype="Expanding">
                 <horstretch>0</horstretch>
                 <verstretch>0</verstretch>
                </sizepolicy>
               </property>
               <property name="title">
                <string>GPU</string>
               </property>
               <layout class="QVBoxLayout" name="gpuGroupBoxLayout">
                <item>'''
assert content.count(old_gpu_open) == 1, content.count(old_gpu_open)
content = content.replace(old_gpu_open, new_gpu_open)

# groupBox_55를 감싼 item과 gpuGroupBoxLayout을 GPUGroupBox 자신의 닫는 태그
# "보다 앞에서" 닫아야 한다. GPUGroupBox는 원래 groupBox_55를 레이아웃 없이 바로
# 담고 있었으므로, GPUGroupBox의 원래 닫는 태그가 groupBox_55의 닫는 태그
# 바로 뒤에 그대로 남아있다 - 이걸 literal 텍스트로 앞질러 짐작하지 않고,
# find_widget_span + rfind로 정확한 위치를 찾아 삽입한다 (LLMOutputInGroupBox_3의
# 여는 태그를 기준으로 앞쪽에 4개 닫기를 뭉쳐서 넣으면 GPUGroupBox 자신의
# 원래 닫는 태그보다 뒤에 삽입되어 순서가 어긋난다 - 실제로 이 방식에서 XML이
# 깨지는 버그가 있었다).
close_widget = "</widget>"
s_gpu, e_gpu = find_widget_span(content, "GPUGroupBox")
gpu_close_pos = content.rfind(close_widget, s_gpu, e_gpu)
content = content[:gpu_close_pos] + "</item>\n</layout>\n" + content[gpu_close_pos:]

# 이제 GPUGroupBox 자신의 닫는 태그(위에서 삽입한 텍스트 때문에 위치가 그대로 -
# rfind로 찾은 지점 자체는 건드리지 않았으므로) 바로 뒤에, old_gpu_open에서 이미
# 열어둔 GPUGroupBox 자신의 <item>을 닫는 </item>을 삽입한다.
s_gpu2, e_gpu2 = find_widget_span(content, "GPUGroupBox")
content = content[:e_gpu2] + "\n</item>\n" + content[e_gpu2:]

# LLMOutputInGroupBox_3에 sizePolicy + 레이아웃 여는 태그만 추가한다 (닫기는
# wrap_as_item으로 나중에 한 번에 처리 - LLMOutputLabel 버그를 겪은 뒤로 이
# 패턴을 모든 곳에 일관되게 적용한다).
old_thread_open = '''<widget class="QGroupBox" name="LLMOutputInGroupBox_3">
            <property name="geometry">
             <rect>
              <x>20</x>
              <y>430</y>
              <width>751</width>
              <height>51</height>
             </rect>
            </property>
            <property name="title">
             <string>CPU / GPU 레이어</string>
            </property>'''
new_thread_open = '''<widget class="QGroupBox" name="LLMOutputInGroupBox_3">
            <property name="sizePolicy">
             <sizepolicy hsizetype="Expanding" vsizetype="Fixed">
              <horstretch>0</horstretch>
              <verstretch>0</verstretch>
             </sizepolicy>
            </property>
            <property name="title">
             <string>CPU / GPU 레이어</string>
            </property>
            <layout class="QHBoxLayout" name="llmThreadRowLayout">'''
assert content.count(old_thread_open) == 1, content.count(old_thread_open)
content = content.replace(old_thread_open, new_thread_open)

content = wrap_as_item(content, "ThreadLabel")
content = wrap_as_item(content, "ThreadComboBox", 'stretch="2"')

# llmThreadRowLayout을 LLMOutputInGroupBox_3 닫는 태그 앞에서 닫고,
# LLMOutputInGroupBox_3 자신을 <item>으로 감싼다 (llmSettingGroupBoxLayout 안).
s_t3, e_t3 = find_widget_span(content, "LLMOutputInGroupBox_3")
insert_at = content.rfind(close_widget, s_t3, e_t3)
content = content[:insert_at] + "</layout>\n" + content[insert_at:]
content = wrap_as_item(content, "LLMOutputInGroupBox_3")

# llmSettingGroupBoxLayout을 LLMSettingGroupBox 닫는 태그 앞에서 닫는다.
# (LLMOutputInGroupBox_3의 item은 위에서 wrap_as_item이 이미 닫았으므로,
# 여기서는 layout만 닫으면 된다.)
s_lsgb, e_lsgb = find_widget_span(content, "LLMSettingGroupBox")
insert_at2 = content.rfind(close_widget, s_lsgb, e_lsgb)
content = content[:insert_at2] + "</layout>\n" + content[insert_at2:]

# 3) LLMOutputInGroupBox 내부: 시각적 순서(Label,Spinbox,CommuLogLabel,
#    CommuLogSpinBox,QuantLabel,QuantCombo)로 QHBoxLayout(llmOutputRowLayout).
#    ModelSelectGroup은 죽은 위젯(자식 없음, Python 미참조)이라 레이아웃에 넣지
#    않고 삭제한다 — 처음에는 "절대좌표로 그대로 두면 무해하다"고 가정했지만,
#    실제로 PyQt5 uic가 "레이아웃이 있는 위젯 안에 <item> 없이 떠 있는 위젯"을
#    만나면 Designer가 자동으로 채워주는 layout-position 속성을 요구해 KeyError로
#    로드가 깨진다는 걸 헤드리스 로드 테스트로 확인했다. 죽은 위젯이므로 삭제가
#    가장 단순하고 안전한 해결책이다.
old_output_open = '''<widget class="QLabel" name="LLMOutputLabel">'''
new_output_open = '''<layout class="QHBoxLayout" name="llmOutputRowLayout">
               <widget class="QLabel" name="LLMOutputLabel">'''
# 위 old_output_open은 파일 전체에서 유일해야 한다 (LLMOutputLabel은 한 번만 정의됨).
# 주의: 여기서는 <layout> 여는 태그만 삽입하고 <item>은 열지 않는다 — LLMOutputLabel도
# 나머지 형제 위젯들과 똑같이 wrap_as_item으로 감싸서 <item>/</item> 쌍을 정확히
# 맞춘다 (이전 버전에서 <item>만 열고 안 닫아서 XML이 깨졌던 버그를 수정).
assert content.count(old_output_open) == 1, content.count(old_output_open)
content = content.replace(old_output_open, new_output_open)
content = wrap_as_item(content, "LLMOutputLabel")
content = wrap_as_item(content, "LLMOutputSpinBox")
# <item> 순서는 문서상 위치로 결정되므로(호출 순서가 아니라), wrap하기 전에
# 원하는 최종 시각 순서(Label,Spinbox,CommuLogLabel,CommuLogSpinBox,QuantLabel,
# QuantCombo)대로 문서 위치를 먼저 맞춘다. 원래 문서 순서는
# ...,ModelSelectGroup,LLMCacheQuantComboBox,LLMQuantLabel,CommuLogLabel,CommuLogSpinBox
# 이므로 CommuLogLabel/CommuLogSpinBox를 ModelSelectGroup 앞으로, 그리고
# LLMQuantLabel을 LLMCacheQuantComboBox 앞으로 옮겨야 한다.
content = move_widget_before(content, "CommuLogLabel", "ModelSelectGroup")
content = move_widget_before(content, "CommuLogSpinBox", "ModelSelectGroup")
content = move_widget_before(content, "LLMQuantLabel", "LLMCacheQuantComboBox")
content = wrap_as_item(content, "CommuLogLabel")
content = wrap_as_item(content, "CommuLogSpinBox", 'stretch="1"')
content = wrap_as_item(content, "LLMQuantLabel")
content = wrap_as_item(content, "LLMCacheQuantComboBox", 'stretch="1"')

# ModelSelectGroup은 여기까지 CommuLogLabel/CommuLogSpinBox 재배치의 기준점(anchor)
# 으로만 썼다 - 이제 재배치가 끝났으니 삭제한다 (죽은 위젯이라 삭제해도 무해하고,
# 레이아웃 안에 <item> 없이 떠 있으면 uic 로드가 깨지므로 반드시 삭제해야 한다).
s_msg, e_msg = find_widget_span(content, "ModelSelectGroup")
content = content[:s_msg] + content[e_msg:]

# LLMOutputInGroupBox 닫는 태그 앞에 </layout> 삽입.
s_lo, e_lo = find_widget_span(content, "LLMOutputInGroupBox")
insert_at3 = content.rfind(close_widget, s_lo, e_lo)
content = content[:insert_at3] + "</layout>\n" + content[insert_at3:]

content = content.replace("\n", "\r\n")
with io.open(PATH, "w", encoding="utf-8", newline="") as f:
    f.write(content)
print("Task 3 script done")
```

- [x] **Step 2: XML 유효성 확인**

Run: `python -c "import xml.etree.ElementTree as ET; ET.parse('Ui/untitled.ui'); print('OK')"`
Expected: `OK`.

- [x] **Step 3: 구조 확인**

```bash
python3 - <<'EOF'
import xml.etree.ElementTree as ET
tree = ET.parse('Ui/untitled.ui')
root = tree.getroot()

page = root.find('.//widget[@name="page"]')
page_layout = page.find('layout')
assert page_layout.get('name') == 'pageLayout'
top_names = [(it.find('widget').get('name') if it.find('widget') is not None else it.find('layout').get('name')) for it in page_layout.findall('item')]
print('pageLayout items:', top_names)
assert top_names == ['LLMSettingGroupBox', 'llmAdvancedButtonRow'], top_names

lsgb = root.find('.//widget[@name="LLMSettingGroupBox"]')
lsgb_layout = lsgb.find('layout')
assert lsgb_layout.get('name') == 'llmSettingGroupBoxLayout'
mid_names = [it.find('widget').get('name') for it in lsgb_layout.findall('item')]
print('llmSettingGroupBoxLayout items:', mid_names)
assert mid_names == ['LLMOutputInGroupBox', 'GPUGroupBox', 'LLMOutputInGroupBox_3'], mid_names

out_row = root.find('.//widget[@name="LLMOutputInGroupBox"]/layout')
out_names = [it.find('widget').get('name') for it in out_row.findall('item')]
print('llmOutputRowLayout items:', out_names)
assert out_names == ['LLMOutputLabel','LLMOutputSpinBox','CommuLogLabel','CommuLogSpinBox','LLMQuantLabel','LLMCacheQuantComboBox'], out_names

thread_row = root.find('.//widget[@name="LLMOutputInGroupBox_3"]/layout')
thread_names = [it.find('widget').get('name') for it in thread_row.findall('item')]
print('llmThreadRowLayout items:', thread_names)
assert thread_names == ['ThreadLabel', 'ThreadComboBox'], thread_names

print("Task 3 structure OK")
EOF
```

Expected: 위 4개 리스트가 assert대로 정확히 일치, `Task 3 structure OK`.

- [x] **Step 4: objectName 무결성 확인**

```bash
python3 - <<'EOF'
import xml.etree.ElementTree as ET
from collections import Counter
tree = ET.parse('Ui/untitled.ui')
root = tree.getroot()
names = [el.get('name') for tag in ('widget','layout','spacer','action') for el in root.iter(tag) if el.get('name')]
c = Counter(names)
dups = {k: v for k, v in c.items() if v > 1}
print('total names:', len(names), 'duplicates:', dups)
assert dups == {}
for n in ('groupBox_55','GPUGroupBox','LLMAdvancedButton'):
    assert c.get(n) == 1, (n, c.get(n))
# ModelSelectGroup은 죽은 위젯이라 이 Task에서 삭제되므로, 더 이상 존재하지 않아야 한다.
assert c.get('ModelSelectGroup') is None, c.get('ModelSelectGroup')
print('Task 3 objectNames OK')
EOF
```

Expected: `duplicates: {}`, `Task 3 objectNames OK`.

- [x] **Step 5: 헤드리스 로드 확인**

```bash
python3 - <<'EOF'
from PyQt5 import uic
from PyQt5.QtWidgets import QApplication, QDialog
app = QApplication([])
w = QDialog()
uic.loadUi('Ui/untitled.ui', w)
print('loadUi OK')
w.show()
app.processEvents()
w.MainTab.setCurrentIndex(1)  # 모니터링 -> LLM 탭 (필수 - 이게 없으면 리사이즈가
                               # 이 탭에 전파되지 않아 결과가 조용히 무의미해진다)
app.processEvents()
w.resize(1200, 1200)
app.processEvents()
print('LLMSettingGroupBox:', w.LLMSettingGroupBox.geometry())
print('LLMAdvancedButton x (should be right-aligned, not stretched):', w.LLMAdvancedButton.x(), w.LLMAdvancedButton.width())
w.close()
EOF
```

Expected: 예외 없음, `LLMSettingGroupBox` 크기가 커짐, `LLMAdvancedButton`은 폭이 그대로 유지되고(약 121 근처) 오른쪽에 붙어 있음 (x가 크게 나옴, 왼쪽에 붙지 않음).

- [x] **Step 6: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "$(cat <<'EOF'
refactor: apply Qt layouts to the LLM tab's general-settings page

LLMSettingGroupBox and its children (LLMOutputInGroupBox,
LLMOutputInGroupBox_3) were absolutely positioned. Adds pageLayout
(LLMSettingGroupBox expanding, LLMAdvancedButton right-aligned via a
spring spacer) and llmSettingGroupBoxLayout (output row / GPU group /
thread row stacked, GPU group expanding). LLMOutputInGroupBox's row
is reordered to match its original left-to-right visual order (the
document had CommuLog and Quant widgets in a different sequence than
their x-coordinates implied). The GPU grid inside GPUGroupBox itself
is deliberately left untouched here - Task 4 handles it.

Co-Authored-By: Claude Sonnet 5 <noreply@anthropic.com>
EOF
)"
```

---

### Task 4: `groupBox_55` — GPU 5열 그리드

**Files:**
- Modify: `Ui/untitled.ui`

`groupBox_55`("gpu 선택")의 26개 자식 위젯(이미지 5, 라벨 5, 체크박스 5, 스핀박스 5, 퍼센트라벨 5, ParallelCheckBox 1)을 `QGridLayout`으로 감싼다. `QGridLayout`은 `<item row="R" column="C">`에 명시적 행/열이 있으므로, 문서 안에서의 순서를 바꿀 필요 없이 **제자리에서 각각 감싸기만** 하면 된다 (Task 2/3처럼 재배치가 필요 없어 더 단순하다).

**그리드 배치표** (row, column — GPU 인덱스 0~4가 그대로 column 0~4):

| row | col0 | col1 | col2 | col3 | col4 |
|---|---|---|---|---|---|
| 0 | GpuImage0 | GpuImage1 | GpuImage2 | GpuImage3 | GpuImage4 |
| 1 | GpuLabel0 | GpuLabel1 | GpuLabel2 | GpuLabel3 | GpuLabel4 |
| 2 | GpuCheckBox0 | GpuCheckBox1 | GpuCheckBox2 | GpuCheckBox3 | GpuCheckBox4 |
| 3 | GpuSpinBox0 | GpuSpinBox1 | GpuSpinBox2 | GpuSpinBox3 | GpuSpinBox4 |
| 4 | GpuPercentLabel0 | GpuPercentLabel1 | GpuPercentLabel2 | GpuPercentLabel3 | GpuPercentLabel4 |
| 5 | (비어있음) | (비어있음) | (비어있음) | ParallelCheckBox (colspan=2) | |

- [x] **Step 1: 스크립트 작성 및 실행**

```python
import io
import sys
sys.path.insert(0, "Ui")
from _rebuild_phase3_helpers import find_widget_span, wrap_as_item

PATH = "Ui/untitled.ui"
with io.open(PATH, "r", encoding="utf-8", newline="") as f:
    raw = f.read()
content = raw.replace("\r\n", "\n")

GRID = [
    ("GpuImage0", 0, 0), ("GpuImage1", 0, 1), ("GpuImage2", 0, 2), ("GpuImage3", 0, 3), ("GpuImage4", 0, 4),
    ("GpuLabel0", 1, 0), ("GpuLabel1", 1, 1), ("GpuLabel2", 1, 2), ("GpuLabel3", 1, 3), ("GpuLabel4", 1, 4),
    ("GpuCheckBox0", 2, 0), ("GpuCheckBox1", 2, 1), ("GpuCheckBox2", 2, 2), ("GpuCheckBox3", 2, 3), ("GpuCheckBox4", 2, 4),
    ("GpuSpinBox0", 3, 0), ("GpuSpinBox1", 3, 1), ("GpuSpinBox2", 3, 2), ("GpuSpinBox3", 3, 3), ("GpuSpinBox4", 3, 4),
    ("GpuPercentLabel0", 4, 0), ("GpuPercentLabel1", 4, 1), ("GpuPercentLabel2", 4, 2),
    ("GpuPercentLabel3", 4, 3), ("GpuPercentLabel4", 4, 4),
]

# GpuSpinBox0~4에는 sizePolicy가 없으므로 Expanding/Fixed을 추가해 칸 안에서 가로로
# 늘어나게 한다 (GpuCheckBox0~4는 이미 Minimum/Fixed가 있어 건드리지 않는다).
for name in ("GpuSpinBox0", "GpuSpinBox1", "GpuSpinBox2", "GpuSpinBox3", "GpuSpinBox4"):
    s, e = find_widget_span(content, name)
    widget_text = content[s:e]
    # 여는 태그 바로 뒤(첫 <property> 앞)에 sizePolicy 삽입
    idx = widget_text.index("<property")
    sp = ('<property name="sizePolicy">\n'
          '<sizepolicy hsizetype="Expanding" vsizetype="Fixed">\n'
          '<horstretch>0</horstretch><verstretch>0</verstretch>\n'
          '</sizepolicy>\n</property>\n')
    widget_text = widget_text[:idx] + sp + widget_text[idx:]
    content = content[:s] + widget_text + content[e:]

for name, row, col in GRID:
    content = wrap_as_item(content, name, f'row="{row}" column="{col}"')
content = wrap_as_item(content, "ParallelCheckBox", 'row="5" column="3" colspan="2"')

# groupBox_55에 QGridLayout(gpuGridLayout) 추가: title 프로퍼티 바로 뒤에 layout 열기,
# 마지막 자식(ParallelCheckBox의 item) 바로 뒤, groupBox_55 닫는 태그 앞에 layout 닫기.
old_gb55 = '''<widget class="QGroupBox" name="groupBox_55">
             <property name="geometry">
              <rect>
               <x>20</x>
               <y>20</y>
               <width>711</width>
               <height>271</height>
              </rect>
             </property>
             <property name="title">
              <string>gpu 선택</string>
             </property>'''
new_gb55 = '''<widget class="QGroupBox" name="groupBox_55">
             <property name="sizePolicy">
              <sizepolicy hsizetype="Expanding" vsizetype="Expanding">
               <horstretch>0</horstretch>
               <verstretch>0</verstretch>
              </sizepolicy>
             </property>
             <property name="title">
              <string>gpu 선택</string>
             </property>
             <layout class="QGridLayout" name="gpuGridLayout">'''
assert content.count(old_gb55) == 1, content.count(old_gb55)
content = content.replace(old_gb55, new_gb55)

s_gb55, e_gb55 = find_widget_span(content, "groupBox_55")
close_widget = "</widget>"
insert_at = content.rfind(close_widget, s_gb55, e_gb55)
content = content[:insert_at] + "</layout>\n" + content[insert_at:]

content = content.replace("\n", "\r\n")
with io.open(PATH, "w", encoding="utf-8", newline="") as f:
    f.write(content)
print("Task 4 script done")
```

- [x] **Step 2: XML 유효성 확인**

Run: `python -c "import xml.etree.ElementTree as ET; ET.parse('Ui/untitled.ui'); print('OK')"`
Expected: `OK`.

- [x] **Step 3: 그리드 구조 확인**

```bash
python3 - <<'EOF'
import xml.etree.ElementTree as ET
tree = ET.parse('Ui/untitled.ui')
root = tree.getroot()
gb55 = root.find('.//widget[@name="groupBox_55"]')
grid = gb55.find('layout')
assert grid.get('name') == 'gpuGridLayout'
items = grid.findall('item')
print('gpuGridLayout item count:', len(items))
assert len(items) == 26, len(items)
cells = {}
for it in items:
    w = it.find('widget')
    cells[w.get('name')] = (it.get('row'), it.get('column'), it.get('colspan'))
for i in range(5):
    assert cells[f'GpuImage{i}'] == ('0', str(i), None)
    assert cells[f'GpuLabel{i}'] == ('1', str(i), None)
    assert cells[f'GpuCheckBox{i}'] == ('2', str(i), None)
    assert cells[f'GpuSpinBox{i}'] == ('3', str(i), None)
    assert cells[f'GpuPercentLabel{i}'] == ('4', str(i), None)
assert cells['ParallelCheckBox'] == ('5', '3', '2')
print('Task 4 grid structure OK')
EOF
```

Expected: `gpuGridLayout item count: 26`, `Task 4 grid structure OK`.

- [x] **Step 4: objectName 무결성 + 헤드리스 로드 확인**

```bash
python3 - <<'EOF'
import xml.etree.ElementTree as ET
from collections import Counter
tree = ET.parse('Ui/untitled.ui')
root = tree.getroot()
names = [el.get('name') for tag in ('widget','layout','spacer','action') for el in root.iter(tag) if el.get('name')]
c = Counter(names)
assert {k: v for k, v in c.items() if v > 1} == {}
print('no duplicate names, total:', len(names))
EOF
python3 - <<'EOF'
from PyQt5 import uic
from PyQt5.QtWidgets import QApplication, QDialog
app = QApplication([])
w = QDialog()
uic.loadUi('Ui/untitled.ui', w)
print('loadUi OK')
for i in range(5):
    assert hasattr(w, f'GpuCheckBox{i}')
    assert hasattr(w, f'GpuSpinBox{i}')
assert hasattr(w, 'ParallelCheckBox')
w.close()
EOF
```

Expected: `no duplicate names, total: ...`, `loadUi OK`, 에러 없음.

- [x] **Step 5: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "$(cat <<'EOF'
refactor: convert the GPU selection grid to a QGridLayout

groupBox_55's 26 widgets (5 GPU columns x image/label/checkbox/spinbox/
percent-label rows, plus ParallelCheckBox) were absolutely positioned.
Wraps them in gpuGridLayout with explicit row/column placement matching
their original visual grid, so the GPU selection area resizes and
reflows correctly instead of staying pinned at fixed pixel coordinates.

Co-Authored-By: Claude Sonnet 5 <noreply@anthropic.com>
EOF
)"
```

**⚠️ 실행 후 코드 리뷰에서 발견된 문제 (후속 커밋 `69cefa7a`로 수정됨):** `GpuImage0-4`(디자인 타임에는 빈 QLabel, 런타임에 픽스맵이 채워짐)와 `GpuLabel0-4`/`GpuPercentLabel0-4`에 sizePolicy가 없어서, `groupBox_55`가 레이아웃 관리로 바뀌자 이 행들이 그리드의 남는 세로 공간을 놓고 `GpuCheckBox`/`GpuSpinBox`의 Fixed 행과 경쟁하며 불균형하게 늘어났다 (실측: `GpuImage0`이 원래 61×61 정사각형이어야 하는데 140×107로 찌그러짐). 실제 앱을 띄워보지 않고 구조 검증(assert)만 통과했다고 안심하면 놓치는 종류의 버그였다 — 헤드리스 로드 시 "일반적인" 화면 크기가 아니라 "자연 크기(natural size)"에서 확인해야 드러난다.

수정: `GpuImage0-4`는 `sizePolicy` Fixed/Fixed에 더해 `minimumSize`/`maximumSize` 61×61을 명시했다 (빈 라벨은 sizeHint가 거의 0으로 수렴하므로 Fixed 정책만으로는 부족하다 — 반드시 실제 크기를 못박아야 한다). `GpuLabel0-4`/`GpuPercentLabel0-4`는 디자인 타임에 실제 텍스트("Not Exist", "N / A")가 있어 sizeHint가 0으로 붕괴하지 않으므로, Preferred(h)/Fixed(v)만으로 충분했다 (세로 성장만 막으면 됨). 앱을 실제로 띄워 스크린샷으로 GPU 아이콘이 정사각형으로, 나머지 요소들이 정상 크기로 보이는지 확인했다.

- [x] **Task 4 후속 확인: 실제 크기(natural size) 왜곡 재확인**

```bash
python3 - <<'EOF'
from PyQt5 import uic
from PyQt5.QtWidgets import QApplication, QDialog
app = QApplication([])
w = QDialog()
uic.loadUi('Ui/untitled.ui', w)
w.MainTab.setCurrentIndex(1)
w.show()
app.processEvents()
print('GpuImage0 (자연 크기, 61x61이어야 함):', w.GpuImage0.geometry())
w.resize(1400, 1400)
app.processEvents()
print('GpuImage0 (리사이즈 후, 여전히 61x61이어야 함):', w.GpuImage0.geometry())
print('GpuSpinBox0 (리사이즈 후, 가로로 늘어나야 함):', w.GpuSpinBox0.geometry())
w.close()
EOF
```

Expected: `GpuImage0`은 리사이즈 전후 항상 61×61 (고정), `GpuSpinBox0`은 리사이즈 후 폭이 커짐 (가로로 늘어남).

---

### Task 5: "page_2" 구조 + `groupBox_57` 샘플러 그리드

**Files:**
- Modify: `Ui/untitled.ui`

**그리드 배치표** (row, col0=라벨, col1=스핀박스 — 원래 y좌표 순서대로 정렬):

| row | col0 (라벨) | col1 (스핀박스) |
|---|---|---|
| 0 | LLMTopKLabel | LLMTopKSpinBox |
| 1 | LLMTopPLabel | LLMTopPSpinBox |
| 2 | LLMMinPLabel | LLMMinPSpinBox |
| 3 | LLMTemperatureLabel | LLMTemperatureSpinBox |
| 4 | LLMRepetitionPenaltyLabel | LLMRepetitionPenaltySpinBox |
| 5 | LLMPresencePenaltyLabel | LLMPresencePenaltySpinBox |
| 6 | LLMFrequencyPenaltyLabel | LLMFrequencyPenaltySpinBox |
| 7 | GpuLayersLabel | LLMGpuLayersSpinBox |

- [x] **Step 1: 스크립트 작성 및 실행**

```python
import io
import sys
sys.path.insert(0, "Ui")
from _rebuild_phase3_helpers import find_widget_span, wrap_as_item

PATH = "Ui/untitled.ui"
with io.open(PATH, "r", encoding="utf-8", newline="") as f:
    raw = f.read()
content = raw.replace("\r\n", "\n")

# 1) "page_2": groupBox_57(Expanding/Expanding) + LLMGeneralButton을 오른쪽 정렬한
#    행을 담는 QVBoxLayout(page2Layout). page/pageLayout과 동일한 패턴.
old_page2 = '''<widget class="QWidget" name="page_2">
          <widget class="QGroupBox" name="groupBox_57">
           <property name="geometry">
            <rect>
             <x>10</x>
             <y>30</y>
             <width>791</width>
             <height>461</height>
            </rect>
           </property>
           <property name="title">
            <string>LLM 고급 설정</string>
           </property>'''
new_page2 = '''<widget class="QWidget" name="page_2">
          <layout class="QVBoxLayout" name="page2Layout">
           <item>
            <widget class="QGroupBox" name="groupBox_57">
             <property name="sizePolicy">
              <sizepolicy hsizetype="Expanding" vsizetype="Expanding">
               <horstretch>0</horstretch>
               <verstretch>0</verstretch>
              </sizepolicy>
             </property>
             <property name="title">
              <string>LLM 고급 설정</string>
             </property>
             <layout class="QGridLayout" name="samplerGridLayout">'''
assert content.count(old_page2) == 1, content.count(old_page2)
content = content.replace(old_page2, new_page2)

GRID = [
    ("LLMTopKLabel", "LLMTopKSpinBox", 0),
    ("LLMTopPLabel", "LLMTopPSpinBox", 1),
    ("LLMMinPLabel", "LLMMinPSpinBox", 2),
    ("LLMTemperatureLabel", "LLMTemperatureSpinBox", 3),
    ("LLMRepetitionPenaltyLabel", "LLMRepetitionPenaltySpinBox", 4),
    ("LLMPresencePenaltyLabel", "LLMPresencePenaltySpinBox", 5),
    ("LLMFrequencyPenaltyLabel", "LLMFrequencyPenaltySpinBox", 6),
    ("GpuLayersLabel", "LLMGpuLayersSpinBox", 7),
]

# 8개 스핀박스 모두 Expanding/Fixed sizePolicy 추가.
# 라벨도 Preferred/Fixed를 명시한다 (Task 4의 GPU 그리드에서 라벨/이미지에
# sizePolicy를 안 줬다가, 세로 방향 Fixed가 없는 행이 그리드의 남는 세로
# 공간을 놓고 부풀어 오르는 버그가 실제로 있었다 - 코드 리뷰와 실제 헤드리스
# 검증으로 발견/수정됨. 여기서는 처음부터 라벨에도 Fixed 세로 정책을 준다.)
def add_size_policy(content, name, h, v):
    s, e = find_widget_span(content, name)
    widget_text = content[s:e]
    idx = widget_text.index("<property")
    sp = (f'<property name="sizePolicy">\n'
          f'<sizepolicy hsizetype="{h}" vsizetype="{v}">\n'
          f'<horstretch>0</horstretch><verstretch>0</verstretch>\n'
          f'</sizepolicy>\n</property>\n')
    widget_text = widget_text[:idx] + sp + widget_text[idx:]
    return content[:s] + widget_text + content[e:]

for label_name, spin_name, _ in GRID:
    content = add_size_policy(content, spin_name, "Expanding", "Fixed")
    content = add_size_policy(content, label_name, "Preferred", "Fixed")

for label_name, spin_name, row in GRID:
    content = wrap_as_item(content, label_name, f'row="{row}" column="0"')
    content = wrap_as_item(content, spin_name, f'row="{row}" column="1"')

# groupBox_57 닫는 태그 앞에 </layout>(samplerGridLayout) 삽입.
s_gb57, e_gb57 = find_widget_span(content, "groupBox_57")
close_widget = "</widget>"
insert_at = content.rfind(close_widget, s_gb57, e_gb57)
content = content[:insert_at] + "</layout>\n" + content[insert_at:]

# groupBox_57 닫는 태그 뒤, LLMGeneralButton 앞에 item 닫기 + 오른쪽정렬 버튼 행 열기.
old_general_open = '''<widget class="QPushButton" name="LLMGeneralButton">
           <property name="geometry">
            <rect>
             <x>650</x>
             <y>510</y>
             <width>121</width>
             <height>31</height>
            </rect>
           </property>'''
new_general_open = '''</item>
           <item>
            <layout class="QHBoxLayout" name="llmGeneralButtonRow">
             <item>
              <spacer name="llmGeneralButtonSpacer">
               <property name="orientation">
                <enum>Qt::Horizontal</enum>
               </property>
               <property name="sizeHint" stdset="0">
                <size>
                 <width>40</width>
                 <height>20</height>
                </size>
               </property>
              </spacer>
             </item>
             <item>
              <widget class="QPushButton" name="LLMGeneralButton">
               <property name="geometry">
                <rect>
                 <x>650</x>
                 <y>510</y>
                 <width>121</width>
                 <height>31</height>
                </rect>
               </property>'''
assert content.count(old_general_open) == 1, content.count(old_general_open)
content = content.replace(old_general_open, new_general_open)

# page_2 닫는 태그 앞에서 열린 태그들을 전부 닫는다:
# LLMGeneralButton </widget> -> </item> -> </layout>(llmGeneralButtonRow) -> </item> -> </layout>(page2Layout)
# 주의(Task 3에서 겪은 것과 같은 버그): rfind는 "page_2" 자신의 닫는 태그를
# 찾으므로, "+len(close_widget)" 없이 그 위치에 그대로 삽입해야 한다.
s_page2, e_page2 = find_widget_span(content, "page_2")
insert_at2 = content.rfind(close_widget, s_page2, e_page2)
content = (content[:insert_at2] +
           "</item>\n"
           "</layout>\n"
           "</item>\n"
           "</layout>\n"
           + content[insert_at2:])

content = content.replace("\n", "\r\n")
with io.open(PATH, "w", encoding="utf-8", newline="") as f:
    f.write(content)
print("Task 5 script done")
```

- [x] **Step 2: XML 유효성 확인**

Run: `python -c "import xml.etree.ElementTree as ET; ET.parse('Ui/untitled.ui'); print('OK')"`
Expected: `OK`.

- [x] **Step 3: 구조 확인**

```bash
python3 - <<'EOF'
import xml.etree.ElementTree as ET
tree = ET.parse('Ui/untitled.ui')
root = tree.getroot()

page2 = root.find('.//widget[@name="page_2"]')
page2_layout = page2.find('layout')
assert page2_layout.get('name') == 'page2Layout'
top_names = [(it.find('widget').get('name') if it.find('widget') is not None else it.find('layout').get('name')) for it in page2_layout.findall('item')]
print('page2Layout items:', top_names)
assert top_names == ['groupBox_57', 'llmGeneralButtonRow'], top_names

gb57 = root.find('.//widget[@name="groupBox_57"]')
grid = gb57.find('layout')
assert grid.get('name') == 'samplerGridLayout'
items = grid.findall('item')
print('samplerGridLayout item count:', len(items))
assert len(items) == 16, len(items)
cells = {}
for it in items:
    w = it.find('widget')
    cells[w.get('name')] = (it.get('row'), it.get('column'))
expected_rows = [
    ("LLMTopKLabel", "LLMTopKSpinBox"),
    ("LLMTopPLabel", "LLMTopPSpinBox"),
    ("LLMMinPLabel", "LLMMinPSpinBox"),
    ("LLMTemperatureLabel", "LLMTemperatureSpinBox"),
    ("LLMRepetitionPenaltyLabel", "LLMRepetitionPenaltySpinBox"),
    ("LLMPresencePenaltyLabel", "LLMPresencePenaltySpinBox"),
    ("LLMFrequencyPenaltyLabel", "LLMFrequencyPenaltySpinBox"),
    ("GpuLayersLabel", "LLMGpuLayersSpinBox"),
]
for row, (label, spin) in enumerate(expected_rows):
    assert cells[label] == (str(row), '0'), (label, cells[label])
    assert cells[spin] == (str(row), '1'), (spin, cells[spin])
print("Task 5 structure OK")
EOF
```

Expected: `page2Layout items: ['groupBox_57', 'llmGeneralButtonRow']`, `samplerGridLayout item count: 16`, `Task 5 structure OK`.

- [x] **Step 4: objectName 무결성 + 헤드리스 로드/리사이즈 확인**

```bash
python3 - <<'EOF'
import xml.etree.ElementTree as ET
from collections import Counter
tree = ET.parse('Ui/untitled.ui')
root = tree.getroot()
names = [el.get('name') for tag in ('widget','layout','spacer','action') for el in root.iter(tag) if el.get('name')]
c = Counter(names)
assert {k: v for k, v in c.items() if v > 1} == {}
print('no duplicate names, total:', len(names))
EOF
python3 - <<'EOF'
from PyQt5 import uic
from PyQt5.QtWidgets import QApplication, QDialog
app = QApplication([])
w = QDialog()
uic.loadUi('Ui/untitled.ui', w)
print('loadUi OK')
w.show()
app.processEvents()
w.MainTab.setCurrentIndex(1)  # 모니터링 -> LLM 탭으로 전환 (필수! 이게 없으면
                               # LLM 탭은 "현재 페이지"가 아니라서 리사이즈해도
                               # 실제로 레이아웃이 갱신되지 않고, 아래 geometry
                               # 출력값들이 리사이즈 전후로 그대로인 채 조용히
                               # "통과"한 것처럼 보인다 - Task 5 실행 중 실제로
                               # 이 누락을 발견했다.)
w.LLMstackedWidget.setCurrentIndex(1)  # page_2로 전환
app.processEvents()
print('groupBox_57:', w.groupBox_57.geometry())
w.resize(1300, 1300)
app.processEvents()
print('groupBox_57 after resize:', w.groupBox_57.geometry())
print('LLMGeneralButton x (should stay right-aligned):', w.LLMGeneralButton.x())
w.close()
EOF
```

Expected: 예외 없음, 리사이즈 후 `groupBox_57` 크기가 커짐, `LLMGeneralButton`이 오른쪽에 붙어 있음(x가 창 크기에 비례해 커짐, 왼쪽 고정 아님).

- [x] **Step 5: 임시 헬퍼 파일 삭제**

```bash
rm Ui/_rebuild_phase3_helpers.py
```

(Task 1에서 만든 라이브러리 파일은 Phase 1의 `Ui/_rebuild_phase1.py`와 마찬가지로 작업 완료 후 삭제한다 — 저장소에 남기지 않는다.)

- [x] **Step 6: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "$(cat <<'EOF'
refactor: apply Qt layouts to the LLM tab's advanced-settings page

groupBox_57's 8 label+spinbox pairs (sampler settings: top-k, top-p,
min-p, temperature, repetition/presence/frequency penalty, GPU layer
count) were absolutely positioned. Wraps them in samplerGridLayout
(2 columns: label, spinbox - spinboxes Expanding so they fill extra
width) and gives page_2 the same pageLayout pattern as page (Task 3):
groupBox_57 expanding, LLMGeneralButton right-aligned via a spring
spacer.

Co-Authored-By: Claude Sonnet 5 <noreply@anthropic.com>
EOF
)"
```

---

### Task 6: 수동 검증

**Files:** 없음 (실행 검증만)

- [x] **Step 1: 애플리케이션 실행**

Run: `python ui_main.py`
Expected: 예외 없이 창이 열린다.

- [x] **Step 2: LLM 탭 전환 및 시각 확인**

"LLM" 탭을 클릭한다.
Expected: 모델 선택 영역(찾기 버튼, 경로/파일명, Vision mmproj), GPU 선택 그리드(그래픽카드 5개 아이콘/이름/체크박스/퍼센트), 스레드 설정이 이전과 시각적으로 동일하게 보인다.

- [x] **Step 3: 고급 설정 페이지 전환 확인**

"고급 설정 >>" 버튼을 클릭한다.
Expected: 예외 없이 샘플러 설정 페이지(top-k, top-p, temperature 등)로 전환된다. "<< 일반 설정" 버튼을 눌러 다시 돌아온다.

- [x] **Step 4: 창 리사이즈 확인**

창을 크게 조절한다.
Expected: GPU 그리드 영역과 샘플러 설정 영역이 창 크기에 맞춰 넓어진다. "고급 설정 >>"/"<< 일반 설정" 버튼은 계속 오른쪽에 붙어 있다 (창 전체 폭으로 늘어나지 않음).

- [x] **Step 5: 다른 탭 회귀 확인**

`모니터링`, `TTS`, `라이브러리` 탭으로 전환해본다.
Expected: 예외 없이 전환되고, 이번 Phase에서 건드리지 않은 탭들은 이전과 동일하게 보인다.

- [x] **Step 6: 애플리케이션 종료**

창을 닫는다.
Expected: 콘솔에 `종료 절차를 시작합니다...` 로그가 찍히고 정상 종료된다.

- [x] **Step 7: pytest 확인**

Run: `python -m pytest tests/ -q`
Expected: 기존 43개 테스트 모두 통과 (이번 Phase가 `.ui` 파일만 건드렸으므로 회귀가 없어야 한다).

**실제 검증 방법 (기록):** Windows 데스크톱에서 `python ui_main.py`를 실제로 띄우고, PowerShell로 창을 전면으로 가져와(`AttachThreadInput` + `SetForegroundWindow` 조합) 스크린샷으로 확인했다.
- LLM 탭: 모델 선택 영역, GPU 5열 그리드(아이콘 정사각형 유지, 체크박스/스핀박스/퍼센트 텍스트 모두 정상 크기)가 시각적으로 정상 렌더링됨을 확인.
- "고급 설정 >>" 클릭 → 샘플러 그리드(top_k/top_p/min_p/창의성/반복 차단 강도 등 8행) 정상 렌더링, "<< 일반 설정"으로 복귀 확인.
- 창을 900×900 → 1100×1300으로 확대 → GPU 그리드/샘플러 영역이 넓어지고, GPU 아이콘은 찌그러지지 않고 정사각형 유지, 스핀박스만 가로로 늘어남을 스크린샷으로 확인 (Task 4/5에서 고친 버그가 실제 앱에서도 재발하지 않음을 최종 확인).
- 라이브러리 탭 전환 확인 — 이번 Phase에서 건드리지 않은 탭이라 이전과 동일하게 보임 (회귀 없음).
- `CloseMainWindow()`로 정상 종료, 로그에 `종료 절차를 시작합니다...` 출력 확인.
- `python -m pytest tests/ -q` → 43개 전부 통과.
- **다루지 못한 부분**: TTS/캐릭터/SQL/About Me 탭까지는 개별적으로 클릭 확인하지 않았다 (이번 Phase가 `.ui` 파일 중 LLM 탭 부분만 건드렸고, 라이브러리 탭 회귀가 없음을 확인했으므로 낮은 리스크로 판단).

---

## Self-Review 결과

- **스펙 커버리지**: 스펙의 "작업 순서" 3번 항목(LLM 탭)을 다룬다. `LLMTab` 전체(모델 선택, 스택위젯 2페이지, GPU 그리드, 샘플러 그리드)를 사전 조사로 정확히 파악한 뒤 작성했다.
- **objectName 보존**: `Ui/controllers.py`에서 참조되는 모든 이름(`LLMAdvancedButton`, `LLMGeneralButton`, `LLMstackedWidget`, `GpuImage/Label/CheckBox/SpinBox/PercentLabel{0..4}`, `ParallelCheckBox`)을 각 Task의 objectName 검증 스텝에서 재확인한다.
- **문서 순서 vs 시각 순서 불일치**: `LoadCommandButtonLLM`(Task 2)과 `LLMOutputInGroupBox`의 `CommuLog*`/`Quant*` 위젯(Task 3)이 실제로 문서 순서와 시각 순서가 다름을 미리 조사해 확인했고, 이를 위해 헬퍼 함수에 `move_widget_before`를 포함시켰다. GPU/샘플러 그리드(Task 4/5)는 `QGridLayout`이라 재배치가 필요 없음을 확인했다.
- **죽은 위젯 처리**: `ModelSelectGroup`은 Python 코드에서 전혀 참조되지 않는 빈 native 위젯임을 grep으로 확인했다. 처음에는 "레이아웃에 넣지 않고 절대좌표로 남겨두면 무해하다"고 가정했으나, 실제로 스크립트를 real 파일에 대해 실행하고 헤드리스 로드까지 확인하는 과정에서 PyQt5 uic가 "레이아웃이 있는 위젯 안에 `<item>` 없이 떠 있는 위젯"을 만나면 `layout-position` 속성을 요구하며 `KeyError`로 로드가 깨진다는 걸 발견해, 삭제하는 쪽으로 계획을 수정했다 (죽은 위젯이라 삭제해도 실질적 영향 없음).
- **git 안전성**: 저장소 루트가 `C:/Users/USERNAME` 전체라는 점과, 이 환경에서 관찰된 git timeout/lock 관련 주의사항을 문서 상단에 명시했다.
- **재사용 가능한 도구**: Phase 1에서 스크립트 방식이 안전했던 경험을 살려, 위젯 이름 기반 검색 헬퍼(Task 1)를 만들어 Task 2~5에서 재사용하도록 설계했다 — 매 Task마다 앵커 문자열을 새로 만들 필요 없이 이름만 바꿔 호출한다.
