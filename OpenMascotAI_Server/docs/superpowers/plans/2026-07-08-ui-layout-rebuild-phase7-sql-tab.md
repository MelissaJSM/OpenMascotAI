# UI 레이아웃 재구축 - Phase 7: SQL 탭 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `Ui/untitled.ui`의 "SQL" 탭(`QWidget` `tab_10`)을 절대좌표에서 Qt 레이아웃으로 재구축한다. 419줄, 2개의 큰 그룹박스("SQL 설정" + "Test")로 구성되며 각각 2열 그리드 형태를 가진다.

**Architecture:** `tab_10`에 최상위 `QVBoxLayout`을 부여해 [SQL 설정 → Test] 순으로 배치한다(문서 순서가 이미 시각 순서와 일치해 재배치가 필요 없다). "SQL 설정"(`groupBox_46`)은 2열×3행 `QGridLayout`으로, DB 필드가 두 열에 걸쳐(colspan=2) 표시된다. "Test"(`groupBox_52`)도 2열×4행 `QGridLayout`으로, 상태 라벨 4개는 2열×2행, 결과 라벨과 테스트 버튼은 각각 `colspan=2` + `AlignHCenter`로 가운데 정렬한다(원래 절대좌표 설계에서 가운데 정렬되어 있던 것을 그대로 반영).

**Tech Stack:** PyQt5 5.15 (`uic.loadUi` 런타임 로딩), Qt Designer `.ui` XML.

**참고 문서:**
- 스펙: `docs/superpowers/specs/2026-07-06-ui-layout-rebuild-design.md`
- Phase 6 플랜(완료, 이번 Phase 헬퍼의 출처): `docs/superpowers/plans/2026-07-08-ui-layout-rebuild-phase6-character-tab.md`

---

## 중요: git 저장소 범위 주의사항

이 저장소의 git root는 `C:/Users/USERNAME` 전체이며, `Documents/GitHub/Lucia_backup` 밖에 있는 무관한 다른 프로젝트도 같은 저장소에 포함되어 있다. **`git add -A`, `git add .`, `git commit -a` 등 범위가 넓은 명령은 절대 사용하지 않는다.** 항상 `Documents/GitHub/Lucia_backup` 하위의 구체적 파일 경로만 `git add`에 명시한다. `ui-layout-rebuild` 브랜치에서 이어서 진행한다.

**git timeout/lock 안내**: `git commit`이 종종 "2분 타임아웃(exit 143)"을 보고하지만 실제로는 커밋이 완료되어 있는 경우가 많다. `git log --oneline -3`으로 먼저 확인한다.

**이 플랜의 스크립트는 컨트롤러(플랜 작성자)가 실제 `Ui/untitled.ui` 사본에 대해 이미 실행해 XML 유효성 + 구조 검증 + 헤드리스 로드/리사이즈까지 전부 통과한 것을 확인한 뒤 문서화되었다.**

- [x] **Step 0: 브랜치 확인**

Run: `git branch --show-current`
Expected: `ui-layout-rebuild`.

---

## 실제 파일 구조 (사전 조사 결과)

`Ui/untitled.ui`에서 SQL 탭(`tab_10`)은 17435~17854번째 줄, 419줄에 걸쳐 있다.

```
tab_10 (QWidget, "SQL")
├── groupBox_46 (y=10, "SQL 설정")
│   ├── groupBox_47 (10,30,371,61, "IP")     — row0 col0
│   │   ├── label_7
│   │   └── IPLineEdit
│   ├── groupBox_51 (410,30,371,61, "Port")  — row0 col1
│   │   ├── label_12
│   │   └── PortLineEdit
│   ├── groupBox_48 (10,100,771,61, "DB")    — row1, 두 열 전체(colspan=2)
│   │   ├── label_8
│   │   └── DBLineEdit
│   ├── groupBox_49 (10,170,371,61, "ID")    — row2 col0
│   │   ├── label_9
│   │   └── IDLineEdit
│   └── groupBox_50 (410,170,371,61, "Password") — row2 col1
│       ├── label_10
│       └── PWLineEdit
└── groupBox_52 (y=280, "Test")
    ├── TestIPLabel (20,50,361,81)      — row0 col0
    ├── TestDbLabel (430,50,341,81)     — row0 col1
    ├── TestIDLabel (20,170,361,81)     — row1 col0
    ├── TestPortLabel (430,170,341,81)  — row1 col1
    ├── TestResultLabel (230,270,301,61) — row2, 가운데 정렬(colspan=2)
    └── SqlTestButton (240,340,281,41)   — row3, 가운데 정렬(colspan=2)
```

문서 순서가 이미 시각 순서와 일치한다 — `tab_10` 최상위(groupBox_46 → groupBox_52), 각 필드 그룹박스 내부(라벨 → 입력창), `groupBox_52` 내부(IP → DB → ID → Port → Result → Button) 전부 재배치가 필요 없다. 이 탭에는 문서-순서-불일치 케이스가 없다(사전 조사로 확인).

**objectName 보존 필수** (grep으로 확인, `Ui/controllers.py` + `Core/sql.py` 발췌):
```
self.w.SqlTestButton.clicked.connect(self.on_sql_test_button)
self.w.IPLineEdit.setText(...); self.w.DBLineEdit.setText(...)
self.w.IDLineEdit.setText(...); self.w.PWLineEdit.setText(...); self.w.PortLineEdit.setText(...)
get_text("IPLineEdit"); get_text("DBLineEdit"); get_text("IDLineEdit")
get_text("PWLineEdit"); get_text("PortLineEdit")
ui.TestIPLabel.setText(...); ui.TestDbLabel.setText(...)
ui.TestIDLabel.setText(...); ui.TestPortLabel.setText(...)
ui.TestResultLabel.setText(...)   # Core/sql.py MySQLManager.test_mysql_connection
```
`groupBox_46`/`groupBox_47`/`groupBox_48`/`groupBox_49`/`groupBox_50`/`groupBox_51`/`groupBox_52`, `label_7`/`label_8`/`label_9`/`label_10`/`label_12` 이름은 Python 코드에서 참조되지 않는다(컨테이너/고정 라벨 역할만 함, grep으로 확인).

**프로퍼티 확인** (`geometry` 바로 뒤에 오는 프로퍼티들, 전부 헬퍼가 그대로 보존): `groupBox_46`~`groupBox_52` 전부 `geometry, title`만 있고 `toolTip`은 없다.

---

### Task 1: 공용 헬퍼 스크립트 재작성

**Files:**
- Create (임시, 작업 완료 후 삭제): `Ui/_rebuild_phase7_helpers.py`

- [x] **Step 1: 헬퍼 파일 작성**

```python
import re


def find_widget_span(content, widget_name):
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
    start, end = find_widget_span(content, widget_name)
    widget_text = content[start:end]
    open_tag = f"<item {item_attrs}>" if item_attrs else "<item>"
    wrapped = f"{open_tag}\n{widget_text}\n</item>\n"
    return content[:start] + wrapped + content[end:]


def move_widget_before(content, widget_name, before_widget_name):
    start, end = find_widget_span(content, widget_name)
    widget_text = content[start:end]
    content_without = content[:start] + content[end:]
    m = re.search(r'<widget class="\w+" name="' + re.escape(before_widget_name) + r'"[^>]*>', content_without)
    if not m:
        raise ValueError(f"target widget not found: {before_widget_name}")
    insert_at = m.start()
    return content_without[:insert_at] + widget_text + "\n" + content_without[insert_at:]


def reorder_children(content, ordered_names):
    """Reorder a set of sibling widgets into ordered_names sequence.
    The last name stays in place; every other widget is cascaded to sit
    right before its successor, processing from the end backward so each
    move_widget_before call always targets a widget that is already in
    its final position."""
    for i in range(len(ordered_names) - 2, -1, -1):
        content = move_widget_before(content, ordered_names[i], ordered_names[i + 1])
    return content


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


def strip_geometry_add_sizepolicy_and_layout(content, name, layout_class, layout_name, h="Expanding", v="Fixed"):
    """Remove a widget's <property name="geometry">...</property> block
    (regardless of its exact rect values), add a sizePolicy property in its
    place, and open a new <layout> right before the widget's first child
    (preserving any other properties -- toolTip, title, styleSheet -- that
    sit between geometry and the first child, in their original order)."""
    s, e = find_widget_span(content, name)
    widget_text = content[s:e]
    widget_text, n = re.subn(
        r'<property name="geometry">\s*<rect>.*?</rect>\s*</property>\s*',
        '', widget_text, count=1, flags=re.S)
    if n != 1:
        raise ValueError(f"geometry property not found for {name}")
    idx = widget_text.index("<property")
    sp = (f'<property name="sizePolicy">\n'
          f'<sizepolicy hsizetype="{h}" vsizetype="{v}">\n'
          f'<horstretch>0</horstretch><verstretch>0</verstretch>\n'
          f'</sizepolicy>\n</property>\n')
    widget_text = widget_text[:idx] + sp + widget_text[idx:]
    own_open_end = re.match(r'<widget\b[^>]*>', widget_text).end()
    # Look for whichever comes first: a raw <widget> child, or an <item>
    # wrapper (if a prior step already wrapped the first child in <item>).
    # Searching for <widget\b alone would land inside that <item> instead
    # of before it.
    child_match = re.search(r'<widget\b|<item\b', widget_text[own_open_end:])
    if not child_match:
        raise ValueError(f"no child widget found inside {name}")
    child_pos = own_open_end + child_match.start()
    layout_open = f'<layout class="{layout_class}" name="{layout_name}">'
    widget_text = widget_text[:child_pos] + layout_open + widget_text[child_pos:]
    return content[:s] + widget_text + content[e:]


def open_layout_before_first_child(content, name, layout_class, layout_name):
    """Open a new <layout> right before a widget's first child, without
    touching geometry or sizePolicy. Use this for QTabWidget/QStackedWidget
    pages (tab_N, page_N) and other container widgets that never had their
    own <property name="geometry"> to begin with."""
    s, e = find_widget_span(content, name)
    widget_text = content[s:e]
    own_open_end = re.match(r'<widget\b[^>]*>', widget_text).end()
    child_match = re.search(r'<widget\b|<item\b', widget_text[own_open_end:])
    if not child_match:
        raise ValueError(f"no child widget found inside {name}")
    child_pos = own_open_end + child_match.start()
    layout_open = f'<layout class="{layout_class}" name="{layout_name}">'
    widget_text = widget_text[:child_pos] + layout_open + widget_text[child_pos:]
    return content[:s] + widget_text + content[e:]


def close_layout_before_end(content, name):
    """Insert </layout> right before name's own closing </widget> tag."""
    s, e = find_widget_span(content, name)
    insert_at = content.rfind("</widget>", s, e)
    return content[:insert_at] + "</layout>\n" + content[insert_at:]
```

- [x] **Step 2: 헬퍼 함수 자체 검증**

```bash
cd Ui
python3 - <<'EOF'
from _rebuild_phase7_helpers import (find_widget_span, wrap_as_item, move_widget_before,
    reorder_children, add_size_policy, strip_geometry_add_sizepolicy_and_layout,
    open_layout_before_first_child, close_layout_before_end)

sample = '<a><widget class="QGroupBox" name="Fam"><property name="geometry"><rect><x>1</x><y>2</y><width>3</width><height>4</height></rect></property><property name="title"><string>hi</string></property><widget class="QLabel" name="X"></widget></widget></a>'
out = strip_geometry_add_sizepolicy_and_layout(sample, "Fam", "QGridLayout", "famLayout")
assert "<property name=\"geometry\">" not in out
assert '<layout class="QGridLayout" name="famLayout">' in out
fam_open = out.index('<widget class="QGroupBox" name="Fam">')
layout_pos = out.index('<layout class="QGridLayout" name="famLayout">')
x_pos = out.index('name="X"')
assert fam_open < layout_pos < x_pos

wrapped = wrap_as_item(sample, "Fam", 'row="0" column="1" colspan="2" alignment="Qt::AlignHCenter"')
assert '<item row="0" column="1" colspan="2" alignment="Qt::AlignHCenter">' in wrapped

print("helper self-test OK")
EOF
cd ..
```

Expected: `helper self-test OK`, 에러 없음.

---

### Task 2: `tab_10` 전체 구조 변환

**Files:**
- Modify: `Ui/untitled.ui`

- [x] **Step 1: 스크립트 작성 및 실행**

```python
import io
import sys
sys.path.insert(0, "Ui")
from _rebuild_phase7_helpers import (find_widget_span, wrap_as_item, move_widget_before,
    reorder_children, add_size_policy, strip_geometry_add_sizepolicy_and_layout,
    open_layout_before_first_child, close_layout_before_end)

PATH = "Ui/untitled.ui"
with io.open(PATH, "r", encoding="utf-8", newline="") as f:
    raw = f.read()
content = raw.replace("\r\n", "\n")

# Each of the 5 "field" groupboxes (IP/DB/ID/Password/Port) holds a
# QLabel + QLineEdit pair in correct left-to-right document order already.
FIELD_ROWS = [
    ("groupBox_47", "label_7", "IPLineEdit", "ipRowLayout"),
    ("groupBox_51", "label_12", "PortLineEdit", "portRowLayout"),
    ("groupBox_48", "label_8", "DBLineEdit", "dbRowLayout"),
    ("groupBox_49", "label_9", "IDLineEdit", "idRowLayout"),
    ("groupBox_50", "label_10", "PWLineEdit", "pwRowLayout"),
]
for gb, label_name, edit_name, layout_name in FIELD_ROWS:
    content = strip_geometry_add_sizepolicy_and_layout(
        content, gb, "QHBoxLayout", layout_name, "Expanding", "Fixed")
    content = add_size_policy(content, label_name, "Preferred", "Fixed")
    content = add_size_policy(content, edit_name, "Expanding", "Fixed")
    content = wrap_as_item(content, label_name)
    content = wrap_as_item(content, edit_name)
    content = close_layout_before_end(content, gb)

# groupBox_46 ("SQL 설정"): 2-column x 3-row grid, DB spans both columns.
content = strip_geometry_add_sizepolicy_and_layout(
    content, "groupBox_46", "QGridLayout", "sqlSettingsGridLayout", "Expanding", "Fixed")
content = wrap_as_item(content, "groupBox_47", 'row="0" column="0"')
content = wrap_as_item(content, "groupBox_51", 'row="0" column="1"')
content = wrap_as_item(content, "groupBox_48", 'row="1" column="0" colspan="2"')
content = wrap_as_item(content, "groupBox_49", 'row="2" column="0"')
content = wrap_as_item(content, "groupBox_50", 'row="2" column="1"')
content = close_layout_before_end(content, "groupBox_46")

# groupBox_52 ("Test"): 2-column x 2-row grid of status labels, then a
# centered result label and centered test button below (both colspan=2
# with AlignHCenter so they stay compact instead of stretching full width).
content = strip_geometry_add_sizepolicy_and_layout(
    content, "groupBox_52", "QGridLayout", "sqlTestGridLayout", "Expanding", "Expanding")
for name in ("TestIPLabel", "TestDbLabel", "TestIDLabel", "TestPortLabel"):
    content = add_size_policy(content, name, "Expanding", "Fixed")
content = add_size_policy(content, "TestResultLabel", "Fixed", "Fixed")
content = add_size_policy(content, "SqlTestButton", "Fixed", "Fixed")
content = wrap_as_item(content, "TestIPLabel", 'row="0" column="0"')
content = wrap_as_item(content, "TestDbLabel", 'row="0" column="1"')
content = wrap_as_item(content, "TestIDLabel", 'row="1" column="0"')
content = wrap_as_item(content, "TestPortLabel", 'row="1" column="1"')
content = wrap_as_item(content, "TestResultLabel", 'row="2" column="0" colspan="2" alignment="Qt::AlignHCenter"')
content = wrap_as_item(content, "SqlTestButton", 'row="3" column="0" colspan="2" alignment="Qt::AlignHCenter"')
content = close_layout_before_end(content, "groupBox_52")

# tab_10 top level: [groupBox_46, groupBox_52] already in correct visual
# order (y=10 then y=280) in the document. tab_10 has no geometry of its
# own, like every tab_N page.
content = open_layout_before_first_child(content, "tab_10", "QVBoxLayout", "sqlTabLayout")
content = wrap_as_item(content, "groupBox_46")
content = wrap_as_item(content, "groupBox_52")
content = close_layout_before_end(content, "tab_10")

content = content.replace("\n", "\r\n")
with io.open(PATH, "w", encoding="utf-8", newline="") as f:
    f.write(content)
print("Task 2 script done")
```

- [x] **Step 2: XML 유효성 확인**

Run: `python -c "import xml.etree.ElementTree as ET; ET.parse('Ui/untitled.ui'); print('OK')"`
Expected: `OK`.

- [x] **Step 3: title/toolTip 오염 스캔 + 구조 확인**

```bash
python3 - <<'EOF'
import re
import xml.etree.ElementTree as ET
from collections import Counter

with open('Ui/untitled.ui', encoding='utf-8') as f:
    content = f.read()
bad = list(re.finditer(r'<layout class="\w+" name="(\w+)">\s*<property name="(title|toolTip)">', content))
assert not bad, [m.group(1) for m in bad]

tree = ET.parse('Ui/untitled.ui')
root = tree.getroot()
names = [el.get('name') for tag in ('widget','layout','spacer','action') for el in root.iter(tag) if el.get('name')]
c = Counter(names)
assert {k: v for k, v in c.items() if v > 1} == {}

def find(name):
    return root.find(f'.//widget[@name="{name}"]')

tab10 = find("tab_10")
top = [it.find('widget').get('name') for it in tab10.find('layout').findall('item')]
assert top == ["groupBox_46", "groupBox_52"], top

gb46 = find("groupBox_46")
grid46 = gb46.find('layout')
cells46 = {it.find('widget').get('name'): (it.get('row'), it.get('column'), it.get('colspan')) for it in grid46.findall('item')}
assert cells46['groupBox_47'] == ('0', '0', None)
assert cells46['groupBox_51'] == ('0', '1', None)
assert cells46['groupBox_48'] == ('1', '0', '2')
assert cells46['groupBox_49'] == ('2', '0', None)
assert cells46['groupBox_50'] == ('2', '1', None)

gb47 = find("groupBox_47")
assert [it.find('widget').get('name') for it in gb47.find('layout').findall('item')] == ["label_7", "IPLineEdit"]

gb52 = find("groupBox_52")
grid52 = gb52.find('layout')
cells52 = {it.find('widget').get('name'): (it.get('row'), it.get('column'), it.get('colspan'), it.get('alignment')) for it in grid52.findall('item')}
assert cells52['TestIPLabel'] == ('0', '0', None, None)
assert cells52['TestDbLabel'] == ('0', '1', None, None)
assert cells52['TestIDLabel'] == ('1', '0', None, None)
assert cells52['TestPortLabel'] == ('1', '1', None, None)
assert cells52['TestResultLabel'] == ('2', '0', '2', 'Qt::AlignHCenter')
assert cells52['SqlTestButton'] == ('3', '0', '2', 'Qt::AlignHCenter')

print("Task 2 structure OK, total names:", len(names))
EOF
```

Expected: 예외 없음, `Task 2 structure OK`.

- [x] **Step 4: 헤드리스 로드 + 리사이즈 확인**

```bash
python3 - <<'EOF'
from PyQt5 import uic
from PyQt5.QtWidgets import QApplication, QDialog
app = QApplication([])
w = QDialog()
uic.loadUi('Ui/untitled.ui', w)
print('loadUi OK')
w.MainTab.setCurrentIndex(5)  # SQL 탭
w.show()
app.processEvents()
assert w.groupBox_47.y() == w.groupBox_51.y(), "IP/Port should be side by side"
assert w.groupBox_47.x() < w.groupBox_51.x()
assert w.groupBox_48.y() > w.groupBox_47.y()
assert w.groupBox_48.width() > w.groupBox_47.width()
w.resize(1300, 1300)
app.processEvents()
print('after resize groupBox_48 (DB):', w.groupBox_48.geometry())
print('after resize IPLineEdit:', w.IPLineEdit.geometry())
w.close()
EOF
```

Expected: 예외 없음.

- [x] **Step 5: 임시 헬퍼 파일 삭제**

```bash
rm Ui/_rebuild_phase7_helpers.py
```

- [x] **Step 6: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "$(cat <<'EOF'
refactor: apply Qt layouts to the SQL tab

tab_10's two groupboxes (SQL 설정 with IP/Port/DB/ID/Password fields,
Test with connection-test status labels and a test button) were
absolutely positioned in a 2-column grid arrangement. Converted both
to QGridLayout - DB spans both columns in the settings grid, and the
result label/test button use colspan=2 with AlignHCenter to stay
compact and centered rather than stretching full width, matching the
original absolute-position design. No document-order-vs-visual
mismatches found anywhere in this tab.

Co-Authored-By: Claude Sonnet 5 <noreply@anthropic.com>
EOF
)"
```

---

### Task 3: 수동 검증

**Files:** 없음 (실행 검증만)

- [x] **Step 1: pytest 회귀 확인**

Run: `python -m pytest tests/ -q`
Expected: 기존 43개 테스트 모두 통과.

- [x] **Step 2: 애플리케이션 실행**

Run: `python ui_main.py`
Expected: 예외 없이 창이 열린다.

- [x] **Step 3: SQL 탭 전환 및 시각 확인**

"SQL" 탭을 클릭한다.
Expected: IP/Port가 나란히, 그 아래 DB가 전체 너비로, 그 아래 ID/Password가 나란히 보인다. "Test" 그룹박스에는 상태 라벨 4개(2x2)와 가운데 정렬된 결과 라벨/테스트 버튼이 보인다.

- [x] **Step 4: 연결 테스트 버튼 확인**

"Test" 버튼을 클릭한다.
Expected: 예외 없이 동작하고(실제 DB 연결 성공 여부와 무관하게) 상태 라벨들의 텍스트가 갱신된다.

- [x] **Step 5: 창 리사이즈 확인**

창을 크게/작게 조절한다.
Expected: DB 입력창이 가로로 늘어나고, 결과 라벨/테스트 버튼은 가운데 정렬을 유지한 채 고정 크기를 유지한다.

- [x] **Step 6: 다른 탭 회귀 확인**

`모니터링`, `캐릭터` 탭으로 전환해본다.
Expected: 예외 없이 전환되고, 이번 Phase에서 건드리지 않은 탭들은 이전과 동일하게 보인다.

- [x] **Step 7: 애플리케이션 종료**

창을 닫는다.
Expected: 콘솔에 `종료 절차를 시작합니다...` 로그가 찍히고 정상 종료된다.

---

## Self-Review 결과

- **스펙 커버리지**: 스펙의 "작업 순서" 6번 항목(SQL 탭)을 다룬다. `tab_10`의 두 그룹박스(SQL 설정, Test) 전부를 사전 조사로 파악했다.
- **objectName 보존**: `Ui/controllers.py`와 `Core/sql.py`에서 참조되는 `IPLineEdit`/`DBLineEdit`/`IDLineEdit`/`PWLineEdit`/`PortLineEdit`/`SqlTestButton`/`TestIPLabel`/`TestDbLabel`/`TestIDLabel`/`TestPortLabel`/`TestResultLabel`을 구조 검증 스텝에서 재확인한다.
- **문서 순서 vs 시각 순서**: 이 탭은 사전 조사 결과 모든 레벨에서 문서 순서가 이미 시각 순서와 일치해 재배치가 필요 없었다 — 다른 탭들과 달리 이번엔 예외 케이스가 없음을 명시했다.
- **불규칙 그리드**: `groupBox_46`의 DB 필드 colspan=2, `groupBox_52`의 결과 라벨/버튼 colspan=2 + AlignHCenter로 원래 절대좌표 설계의 가운데 정렬 의도를 그대로 반영했다.
- **git 안전성**: 저장소 루트가 `C:/Users/USERNAME` 전체라는 점과 git timeout/lock 주의사항을 문서 상단에 명시했다.
- **범위 검증**: Task 2의 스크립트를 실제 `Ui/untitled.ui` 사본에 적용해 XML 유효성, 구조, objectName 중복, 헤드리스 로드/리사이즈까지 전부 통과함을 확인한 뒤 문서화했다.
