# UI 레이아웃 재구축 - Phase 6: 캐릭터 탭 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `Ui/untitled.ui`의 "캐릭터" 탭(`QWidget` `tab_4`)을 절대좌표에서 Qt 레이아웃으로 재구축한다. 이 탭은 지금까지 다룬 탭 중 가장 단순하다(172줄, 최상위 자식 5개, 반복 패턴 없음).

**Architecture:** `tab_4`에 최상위 `QVBoxLayout`을 부여해 [캐릭터 이름 → 캐릭터 컨셉 → 피드백 지시어 → 검색 지시어 → 불러오기 버튼] 순으로 배치한다. 이름 필드(`groupBox_53`)는 고정 높이, 나머지 세 지시어 그룹박스는 `Expanding/Expanding`으로 남는 세로 공간을 균등하게 나눠 갖는다(세 지시어 모두 동등하게 중요한 여러 줄 입력창이라는 설계 의도를 반영 — TTS 탭의 한 줄짜리 `QTextBrowser` 경로 표시와는 다른 케이스이므로 높이를 제한하지 않는다).

**Tech Stack:** PyQt5 5.15 (`uic.loadUi` 런타임 로딩), Qt Designer `.ui` XML.

**참고 문서:**
- 스펙: `docs/superpowers/specs/2026-07-06-ui-layout-rebuild-design.md`
- Phase 5 플랜(완료, 이번 Phase 헬퍼의 출처): `docs/superpowers/plans/2026-07-08-ui-layout-rebuild-phase5-library-tab.md`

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

`Ui/untitled.ui`에서 캐릭터 탭(`tab_4`)은 17213~17385번째 줄, 172줄에 걸쳐 있다.

```
tab_4 (QWidget, "캐릭터")
├── CharacterConceptGroupBox (y=80, "캐릭터 컨셉")     — 문서상 1번째, 시각적으론 2번째
│   └── CharacterConceptTextEdit
├── CharacterFeedbackGroupBox (y=270, "피드백 지시어")  — 문서상 2번째, 시각적으론 3번째
│   └── CharacterFeedbackTextEdit
├── CharacterSearchGroupBox (y=460, "검색 지시어")      — 문서상 3번째, 시각적으론 4번째
│   └── CharacterSearchTextEdit
├── LoadCommandButton (y=650)                          — 문서상 4번째, 시각적으론 5번째(그대로)
└── groupBox_53 (y=10, "캐릭터 이름")                   — 문서상 5번째(마지막), 시각적으론 1번째(맨 위)
    └── CharacterLineEdit
```

**objectName 보존 필수** (grep으로 확인, `Ui/controllers.py` 발췌):
```
self.w.LoadCommandButton.clicked.connect(self.on_command_fetch)
self._set_text("CharacterLineEdit",  data.get("CHARACTER_NAME", ""))
self._set_text("CharacterConceptTextEdit",  data.get("CHARACTER_CONCEPT", ""))
self._set_text("CharacterFeedbackTextEdit", data.get("COMMAND_FEEDBACK", ""))
self._set_text("CharacterSearchTextEdit",   data.get("COMMAND_SEARCH", ""))
```
`CharacterConceptGroupBox`/`CharacterFeedbackGroupBox`/`CharacterSearchGroupBox`/`groupBox_53` 이름은 Python 코드에서 참조되지 않는다(컨테이너 역할만 함, grep으로 확인).

**⚠️ 문서 순서 ≠ 시각 순서 (주의, 1곳):** `groupBox_53`(캐릭터 이름)이 다른 4개 위젯보다 문서상 나중에 나오지만, 시각적으로는 맨 위(y=10)다.

**프로퍼티 확인** (`geometry` 바로 뒤에 오는 프로퍼티들, 전부 헬퍼가 그대로 보존):
```
CharacterConceptGroupBox / CharacterFeedbackGroupBox / CharacterSearchGroupBox: geometry, toolTip, title
groupBox_53: geometry, title (toolTip 없음)
```

---

### Task 1: 공용 헬퍼 스크립트 재작성

**Files:**
- Create (임시, 작업 완료 후 삭제): `Ui/_rebuild_phase6_helpers.py`

Phase 5의 헬퍼 중 이 Phase에서 실제로 쓰는 것만 가져온다 (`apply_quant_grid`/`wrap_note_box`/`wrap_family`/`wrap_button_row`는 이번 탭에 반복 패턴이 없어 불필요하므로 제외).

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
from _rebuild_phase6_helpers import (find_widget_span, wrap_as_item, move_widget_before,
    reorder_children, add_size_policy, strip_geometry_add_sizepolicy_and_layout,
    open_layout_before_first_child, close_layout_before_end)

sample = '''<a>
<widget class="QGroupBox" name="Fam">
<property name="geometry"><rect><x>1</x><y>2</y><width>3</width><height>4</height></rect></property>
<property name="title"><string>hi</string></property>
<widget class="QLabel" name="C"></widget>
<widget class="QLabel" name="A"></widget>
<widget class="QLabel" name="B"></widget>
</widget>
</a>'''
out = reorder_children(sample, ["A", "B", "C"])
ia, ib, ic = out.index('name="A"'), out.index('name="B"'), out.index('name="C"')
assert ia < ib < ic, (ia, ib, ic)

out2 = strip_geometry_add_sizepolicy_and_layout(sample, "Fam", "QVBoxLayout", "famLayout")
assert "<property name=\"geometry\">" not in out2
assert '<layout class="QVBoxLayout" name="famLayout">' in out2
assert "<property name=\"title\">" in out2
fam_open = out2.index('<widget class="QGroupBox" name="Fam">')
layout_pos = out2.index('<layout class="QVBoxLayout" name="famLayout">')
c_pos = out2.index('name="C"')
assert fam_open < layout_pos < c_pos

sample2 = '<a><widget class="QWidget" name="Tab"><widget class="QLabel" name="X"></widget></widget></a>'
sample2 = wrap_as_item(sample2, "X")
out3 = open_layout_before_first_child(sample2, "Tab", "QVBoxLayout", "tabLayout")
tab_open = out3.index('name="Tab"')
layout_pos3 = out3.index('<layout class="QVBoxLayout" name="tabLayout">')
item_pos = out3.index('<item>')
assert tab_open < layout_pos3 < item_pos, (tab_open, layout_pos3, item_pos)

print("helper self-test OK")
EOF
cd ..
```

Expected: `helper self-test OK`, 에러 없음.

---

### Task 2: `tab_4` 전체 구조 변환

**Files:**
- Modify: `Ui/untitled.ui`

- [x] **Step 1: 스크립트 작성 및 실행**

```python
import io
import sys
sys.path.insert(0, "Ui")
from _rebuild_phase6_helpers import (find_widget_span, wrap_as_item, move_widget_before,
    reorder_children, add_size_policy, strip_geometry_add_sizepolicy_and_layout,
    open_layout_before_first_child, close_layout_before_end)

PATH = "Ui/untitled.ui"
with io.open(PATH, "r", encoding="utf-8", newline="") as f:
    raw = f.read()
content = raw.replace("\r\n", "\n")

# tab_4 (캐릭터): document order is [CharacterConceptGroupBox(y=80),
# CharacterFeedbackGroupBox(y=270), CharacterSearchGroupBox(y=460),
# LoadCommandButton(y=650), groupBox_53(y=10)] -- groupBox_53 (캐릭터 이름,
# a name field) is visually first but doc-last. Reorder before wrapping.
content = reorder_children(content, [
    "groupBox_53", "CharacterConceptGroupBox", "CharacterFeedbackGroupBox",
    "CharacterSearchGroupBox", "LoadCommandButton",
])

# groupBox_53: single QLineEdit child, fixed-height name field.
content = strip_geometry_add_sizepolicy_and_layout(
    content, "groupBox_53", "QVBoxLayout", "characterNameLayout", "Expanding", "Fixed")
content = add_size_policy(content, "CharacterLineEdit", "Expanding", "Fixed")
content = wrap_as_item(content, "CharacterLineEdit")
content = close_layout_before_end(content, "groupBox_53")

# The three text-instruction groupboxes: single QTextEdit child each,
# Expanding/Expanding so they share leftover vertical space evenly (all
# three are equally-important multi-line instruction fields by design,
# unlike the TTS tab's short single-line QTextBrowser paths).
for gb, layout_name, edit_name in (
    ("CharacterConceptGroupBox", "characterConceptLayout", "CharacterConceptTextEdit"),
    ("CharacterFeedbackGroupBox", "characterFeedbackLayout", "CharacterFeedbackTextEdit"),
    ("CharacterSearchGroupBox", "characterSearchLayout", "CharacterSearchTextEdit"),
):
    content = strip_geometry_add_sizepolicy_and_layout(
        content, gb, "QVBoxLayout", layout_name, "Expanding", "Expanding")
    content = add_size_policy(content, edit_name, "Expanding", "Expanding")
    content = wrap_as_item(content, edit_name)
    content = close_layout_before_end(content, gb)

# LoadCommandButton: a full-width row (not right-aligned), matching how
# LoadCommandButtonTTS was treated in the TTS tab.
content = add_size_policy(content, "LoadCommandButton", "Expanding", "Fixed")

# tab_4 itself has no geometry of its own (like every tab_N page).
content = open_layout_before_first_child(content, "tab_4", "QVBoxLayout", "characterTabLayout")
content = wrap_as_item(content, "groupBox_53")
content = wrap_as_item(content, "CharacterConceptGroupBox")
content = wrap_as_item(content, "CharacterFeedbackGroupBox")
content = wrap_as_item(content, "CharacterSearchGroupBox")
content = wrap_as_item(content, "LoadCommandButton")
content = close_layout_before_end(content, "tab_4")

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

tab4 = find("tab_4")
top = [it.find('widget').get('name') for it in tab4.find('layout').findall('item')]
assert top == ["groupBox_53", "CharacterConceptGroupBox", "CharacterFeedbackGroupBox", "CharacterSearchGroupBox", "LoadCommandButton"], top

gb53 = find("groupBox_53")
assert [it.find('widget').get('name') for it in gb53.find('layout').findall('item')] == ["CharacterLineEdit"]

concept = find("CharacterConceptGroupBox")
assert [it.find('widget').get('name') for it in concept.find('layout').findall('item')] == ["CharacterConceptTextEdit"]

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
w.MainTab.setCurrentIndex(4)  # 캐릭터 탭
w.show()
app.processEvents()
assert w.groupBox_53.y() < w.CharacterConceptGroupBox.y() < w.CharacterFeedbackGroupBox.y() < w.CharacterSearchGroupBox.y() < w.LoadCommandButton.y()
w.resize(1300, 1300)
app.processEvents()
print('after resize CharacterConceptTextEdit:', w.CharacterConceptTextEdit.geometry())
w.resize(900, 600)
app.processEvents()
print('after shrink CharacterConceptGroupBox:', w.CharacterConceptGroupBox.geometry())
w.close()
EOF
```

Expected: 예외 없음.

- [x] **Step 5: 임시 헬퍼 파일 삭제**

```bash
rm Ui/_rebuild_phase6_helpers.py
```

- [x] **Step 6: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "$(cat <<'EOF'
refactor: apply Qt layouts to the Character tab

tab_4's 5 top-level children (name field, concept/feedback/search
instruction text areas, load-from-SQL button) were absolutely
positioned, with the name field (groupBox_53) appearing last in the
document despite being visually first. Reordered and converted to a
QVBoxLayout: the name field stays Fixed height, the three instruction
QTextEdits get Expanding/Expanding to share leftover vertical space
evenly (unlike the TTS tab's short single-line QTextBrowser paths,
these are meant to grow).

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

- [x] **Step 3: 캐릭터 탭 전환 및 시각 확인**

"캐릭터" 탭을 클릭한다.
Expected: "캐릭터 이름" 입력창이 맨 위, 그 아래로 "캐릭터 컨셉"/"피드백 지시어"/"검색 지시어" 세 개의 큰 텍스트 입력창이 순서대로, 맨 아래에 불러오기 버튼이 보인다.

- [x] **Step 4: 창 리사이즈 확인**

창을 크게/작게 조절한다.
Expected: 세 텍스트 입력창이 남는 세로 공간을 균등하게 나눠 커지고, 이름 필드/버튼 높이는 고정 유지된다.

- [x] **Step 5: 다른 탭 회귀 확인**

`모니터링`, `라이브러리` 탭으로 전환해본다.
Expected: 예외 없이 전환되고, 이번 Phase에서 건드리지 않은 탭들은 이전과 동일하게 보인다.

- [x] **Step 6: 애플리케이션 종료**

창을 닫는다.
Expected: 콘솔에 `종료 절차를 시작합니다...` 로그가 찍히고 정상 종료된다.

---

## Self-Review 결과

- **스펙 커버리지**: 스펙의 "작업 순서" 5번 항목(캐릭터 탭)을 다룬다. `tab_4`의 최상위 자식 5개 전부(이름/컨셉/피드백/검색/불러오기 버튼)를 사전 조사로 파악했다.
- **objectName 보존**: `Ui/controllers.py`에서 참조되는 `CharacterLineEdit`/`CharacterConceptTextEdit`/`CharacterFeedbackTextEdit`/`CharacterSearchTextEdit`/`LoadCommandButton`을 구조 검증 스텝에서 재확인한다.
- **문서 순서 vs 시각 순서**: `groupBox_53`(이름 필드)이 문서상 마지막이지만 시각적으로 맨 위인 것을 실제 y좌표로 확인해 재배치했다.
- **QTextEdit 높이 처리**: TTS 탭의 QTextBrowser 버그(기본 sizeHint 256x192로 인한 팽창)를 이미 알고 있었지만, 이번 세 텍스트 입력창은 실제로 크게 표시되어야 하는 다중행 입력창이므로 높이를 제한하지 않고 Expanding으로 남는 공간을 나눠 갖게 했다 — 실수가 아니라 의도적 선택임을 명시했다.
- **git 안전성**: 저장소 루트가 `C:/Users/USERNAME` 전체라는 점과 git timeout/lock 주의사항을 문서 상단에 명시했다.
- **범위 검증**: Task 2의 스크립트를 실제 `Ui/untitled.ui` 사본에 적용해 XML 유효성, 구조, objectName 중복, 헤드리스 로드/리사이즈까지 전부 통과함을 확인한 뒤 문서화했다.
