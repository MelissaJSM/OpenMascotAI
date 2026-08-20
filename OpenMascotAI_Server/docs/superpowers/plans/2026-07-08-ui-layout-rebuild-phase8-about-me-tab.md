# UI 레이아웃 재구축 - Phase 8: About Me 탭 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `Ui/untitled.ui`의 "About Me" 탭(`QWidget` `tab_3`)을 절대좌표에서 Qt 레이아웃으로 재구축한다. 이 Phase를 끝으로 스펙에 명시된 7개 탭(모니터링/LLM/TTS/라이브러리/캐릭터/SQL/About Me) 전체의 레이아웃 재구축이 완료된다. 169줄, 단일 그룹박스 안에 로고 이미지 + GitHub/E-Mail 링크 + 라이선스 안내 + 라이브러리 크레딧으로 구성된 가장 단순한 정보 표시용 탭이다.

**Architecture:** `AboutMeGroupBox`에 `QVBoxLayout`을 부여해 [로고 이미지(가운데 정렬, 고정 크기) → GitHub/E-Mail 링크 행(스페이서로 가운데 정렬) → 라이선스 안내(높이 제한) → 라이브러리 크레딧(창 크기에 따라 성장)] 순으로 배치한다. GitHub/E-Mail 링크는 원래 절대좌표 설계에서 가로 중앙 부근에 나란히 배치되어 있었는데, **레이아웃 아이템이 `<layout>`을 감쌀 때는 PyQt5의 uic 파서가 `alignment` 속성을 지원하지 않는다는 것을 실제 파일로 검증하며 발견**했다 — 그래서 정렬은 상위 아이템의 `alignment`가 아니라 행 내부의 좌우 스페이서로 구현한다.

**Tech Stack:** PyQt5 5.15 (`uic.loadUi` 런타임 로딩), Qt Designer `.ui` XML.

**참고 문서:**
- 스펙: `docs/superpowers/specs/2026-07-06-ui-layout-rebuild-design.md`
- Phase 7 플랜(완료, 이번 Phase 헬퍼의 출처): `docs/superpowers/plans/2026-07-08-ui-layout-rebuild-phase7-sql-tab.md`

---

## 중요: git 저장소 범위 주의사항

이 저장소의 git root는 `C:/Users/USERNAME` 전체이며, `Documents/GitHub/Lucia_backup` 밖에 있는 무관한 다른 프로젝트도 같은 저장소에 포함되어 있다. **`git add -A`, `git add .`, `git commit -a` 등 범위가 넓은 명령은 절대 사용하지 않는다.** 항상 `Documents/GitHub/Lucia_backup` 하위의 구체적 파일 경로만 `git add`에 명시한다. `ui-layout-rebuild` 브랜치에서 이어서 진행한다.

**git timeout/lock 안내**: `git commit`이 종종 "2분 타임아웃(exit 143)"을 보고하지만 실제로는 커밋이 완료되어 있는 경우가 많다. `git log --oneline -3`으로 먼저 확인한다.

**이 플랜의 스크립트는 컨트롤러(플랜 작성자)가 실제 `Ui/untitled.ui` 사본에 대해 이미 실행해 XML 유효성 + 구조 검증 + 헤드리스 로드/리사이즈까지 전부 통과한 것을 확인한 뒤 문서화되었다.** 이 과정에서 두 가지 실제 버그를 발견하고 수정했다 (아래 "발견한 교훈" 참고).

- [x] **Step 0: 브랜치 확인**

Run: `git branch --show-current`
Expected: `ui-layout-rebuild`.

---

## 실제 파일 구조 (사전 조사 결과)

`Ui/untitled.ui`에서 About Me 탭(`tab_3`)은 17991~18160번째 줄, 169줄에 걸쳐 있다.

```
tab_3 (QWidget, "About Me")
└── AboutMeGroupBox (y=10, "Project Lucia - Server")
    ├── ProfileLabelImage (260,29,291,261)              — 문서 1번째, 로고 이미지
    ├── ProfileGithubLinkTextBrowser (200,310,151,41)   — 문서 2번째
    ├── LicenseTextBrowser (30,360,741,61)              — 문서 3번째
    ├── LibraryTextBrowser (30,430,741,241)             — 문서 4번째
    └── ProfileEmailLinkTextBrowser (470,310,131,41)    — 문서 5번째(마지막), 시각적으론 GitHub 링크와 같은 행(y=310)
```

**objectName 보존 필수** (grep으로 확인, `Ui/controllers.py` 발췌):
```
if hasattr(self.w, "ProfileLabelImage") and os.path.exists(sample_img):
    self.w.ProfileLabelImage.setPixmap(QPixmap(sample_img))
    self.w.ProfileLabelImage.setScaledContents(True)
```
`AboutMeGroupBox`/`ProfileGithubLinkTextBrowser`/`ProfileEmailLinkTextBrowser`/`LicenseTextBrowser`/`LibraryTextBrowser` 이름은 Python 코드에서 참조되지 않는다(정적 안내 텍스트만 담고 있음, grep으로 확인). 텍스트 내용 확인 결과 GitHub/E-Mail 링크는 각각 "GitHub"/"E-Mail" 한 줄짜리 링크 텍스트, License는 1~2줄짜리 라이선스 안내, Library는 사용된 오픈소스 라이브러리 목록(현재 5줄, 늘어날 수 있는 크레딧 목록)이다.

**⚠️ 문서 순서 ≠ 시각 순서 (주의, 1곳):** `ProfileEmailLinkTextBrowser`가 문서상 마지막에 나오지만, 시각적으로는 `ProfileGithubLinkTextBrowser`와 같은 행(y=310)에 나란히 있다.

**프로퍼티 확인** (`geometry` 바로 뒤에 오는 프로퍼티들, 전부 헬퍼가 그대로 보존): `AboutMeGroupBox`는 `geometry, title`만 있음. 나머지 5개 위젯은 `geometry, toolTip, styleSheet, ...`로 다양하지만 전부 정규식 기반 헬퍼가 그대로 보존한다.

**⚠️ 이번 Phase에서 dry-run 중 발견한 새로운 교훈 (실제 파일로 검증):**
1. **PyQt5 uic 파서는 `<layout>`을 감싸는 `<item>`에 `alignment` 속성을 지원하지 않는다.** `<item alignment="Qt::AlignHCenter"><layout>...</layout></item>` 형태로 작성하면 `TypeError: addLayout(self, layout, stretch=0): too many arguments`로 로드 자체가 실패한다. (`<item>`이 `<widget>`을 감쌀 때는 `alignment`가 정상 동작한다 — Phase 7의 `SqlTestButton`/`TestResultLabel`이 그 예다.) 그래서 GitHub/E-Mail 링크 행을 가운데 정렬할 때는 상위 아이템의 `alignment`가 아니라, 행 내부 좌우에 `QSpacerItem`을 넣어 가운데로 밀어내는 방식을 썼다.
2. **`sizePolicy`를 `Fixed/Fixed`로만 주면 원래 크기가 보존되지 않는다.** `Fixed` 정책은 "sizeHint를 넘지도 줄지도 않는다"는 뜻이지 "원래 지오메트리 크기를 고정한다"는 뜻이 아니다 — 픽스맵이 아직 없는 `QLabel`(`ProfileLabelImage`)은 sizeHint가 거의 0에 가깝게 붕괴해 헤드리스 테스트에서 실제로 6x14까지 줄어드는 것을 확인했다. 명시적 `minimumSize`/`maximumSize`를 원래 치수(291x261)로 함께 지정해야 크기가 실제로 보존된다.

---

### Task 1: 공용 헬퍼 스크립트 재작성

**Files:**
- Create (임시, 작업 완료 후 삭제): `Ui/_rebuild_phase8_helpers.py`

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
from _rebuild_phase8_helpers import (find_widget_span, wrap_as_item, move_widget_before,
    reorder_children, add_size_policy, strip_geometry_add_sizepolicy_and_layout,
    open_layout_before_first_child, close_layout_before_end)

sample = '<a><widget class="QGroupBox" name="Fam"><property name="geometry"><rect><x>1</x><y>2</y><width>3</width><height>4</height></rect></property><property name="title"><string>hi</string></property><widget class="QLabel" name="X"></widget></widget></a>'
out = strip_geometry_add_sizepolicy_and_layout(sample, "Fam", "QVBoxLayout", "famLayout")
assert "<property name=\"geometry\">" not in out
assert '<layout class="QVBoxLayout" name="famLayout">' in out
fam_open = out.index('<widget class="QGroupBox" name="Fam">')
layout_pos = out.index('<layout class="QVBoxLayout" name="famLayout">')
x_pos = out.index('name="X"')
assert fam_open < layout_pos < x_pos

print("helper self-test OK")
EOF
cd ..
```

Expected: `helper self-test OK`, 에러 없음.

---

### Task 2: `tab_3` 전체 구조 변환

**Files:**
- Modify: `Ui/untitled.ui`

- [x] **Step 1: 스크립트 작성 및 실행**

```python
import io
import sys
sys.path.insert(0, "Ui")
from _rebuild_phase8_helpers import (find_widget_span, wrap_as_item, move_widget_before,
    reorder_children, add_size_policy, strip_geometry_add_sizepolicy_and_layout,
    open_layout_before_first_child, close_layout_before_end)

PATH = "Ui/untitled.ui"
with io.open(PATH, "r", encoding="utf-8", newline="") as f:
    raw = f.read()
content = raw.replace("\r\n", "\n")

# AboutMeGroupBox children document order is [ProfileLabelImage,
# ProfileGithubLinkTextBrowser, LicenseTextBrowser, LibraryTextBrowser,
# ProfileEmailLinkTextBrowser] -- the email link is visually paired with
# the GitHub link (same row, y=310) but sits last in the document.
content = reorder_children(content, [
    "ProfileLabelImage", "ProfileGithubLinkTextBrowser", "ProfileEmailLinkTextBrowser",
    "LicenseTextBrowser", "LibraryTextBrowser",
])

# GitHub/E-Mail links: short single-line text, cap height like the TTS/
# Emotion finder textbrowsers (learned lesson: QTextBrowser's default
# sizeHint is ~256x192 and balloons a real layout row otherwise). Keep
# them horizontally Preferred (not Expanding) so the spacers below do the
# centering work instead of the textbrowsers stretching to fill the row.
for name in ("ProfileGithubLinkTextBrowser", "ProfileEmailLinkTextBrowser"):
    content = add_size_policy(content, name, "Preferred", "Fixed")
    s, e = find_widget_span(content, name)
    widget_text = content[s:e]
    idx = widget_text.index("<property")
    widget_text = (widget_text[:idx] +
                   '<property name="maximumSize"><size><width>16777215</width><height>45</height></size></property>\n' +
                   widget_text[idx:])
    content = content[:s] + widget_text + content[e:]

# Wrap GitHub+E-Mail in a QHBoxLayout with a spacer on each side to center
# the pair, matching their near-horizontal-center position in the
# original absolute-position design. (PyQt5's uic parser does not support
# an `alignment` attribute on an <item> that wraps a <layout> rather than
# a <widget> -- addLayout() only accepts a stretch factor -- so centering
# must happen via spacers inside the row, not via alignment on the item
# that wraps the row in AboutMeGroupBox's own layout.)
old_gh = '''<widget class="QTextBrowser" name="ProfileGithubLinkTextBrowser">'''
new_gh = '''<layout class="QHBoxLayout" name="profileLinkRowLayout">
       <item>
        <spacer name="profileLinkLeftSpacer">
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
        <widget class="QTextBrowser" name="ProfileGithubLinkTextBrowser">'''
assert content.count(old_gh) == 1, content.count(old_gh)
content = content.replace(old_gh, new_gh)
_, e = find_widget_span(content, "ProfileGithubLinkTextBrowser")
content = content[:e] + "\n</item>\n<item>\n" + content[e:]
_, e2 = find_widget_span(content, "ProfileEmailLinkTextBrowser")
content = (content[:e2] + '''
</item>
<item>
 <spacer name="profileLinkRightSpacer">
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
</layout>
''' + content[e2:])

# License: short 1-2 line notice, also height-capped (no need to grow).
content = add_size_policy(content, "LicenseTextBrowser", "Expanding", "Fixed")
s, e = find_widget_span(content, "LicenseTextBrowser")
widget_text = content[s:e]
idx = widget_text.index("<property")
widget_text = (widget_text[:idx] +
               '<property name="maximumSize"><size><width>16777215</width><height>65</height></size></property>\n' +
               widget_text[idx:])
content = content[:s] + widget_text + content[e:]

# Library credits list: meant to grow with the window (a potentially long,
# scrollable list), unlike the two short link browsers above.
content = add_size_policy(content, "LibraryTextBrowser", "Expanding", "Expanding")

# ProfileLabelImage: a fixed-size logo image (setScaledContents(True) is
# set at runtime in controllers.py, but the label itself keeps its
# original 291x261 size so the image doesn't balloon). Fixed sizePolicy
# alone only locks it to sizeHint (which collapses to near-nothing before
# a pixmap is set) -- an explicit min/max size is required to actually
# preserve the original dimensions.
content = add_size_policy(content, "ProfileLabelImage", "Fixed", "Fixed")
s, e = find_widget_span(content, "ProfileLabelImage")
widget_text = content[s:e]
idx = widget_text.index("<property")
widget_text = (widget_text[:idx] +
               '<property name="minimumSize"><size><width>291</width><height>261</height></size></property>\n'
               '<property name="maximumSize"><size><width>291</width><height>261</height></size></property>\n' +
               widget_text[idx:])
content = content[:s] + widget_text + content[e:]

# AboutMeGroupBox: single top-level groupbox, QVBoxLayout with the image
# and link row centered horizontally, license/library full width.
content = strip_geometry_add_sizepolicy_and_layout(
    content, "AboutMeGroupBox", "QVBoxLayout", "aboutMeLayout", "Expanding", "Expanding")
content = wrap_as_item(content, "ProfileLabelImage", 'alignment="Qt::AlignHCenter"')

# profileLinkRowLayout is a bare <layout>, not a <widget> -- wrap it in its
# own <item> manually (wrap_as_item only handles <widget> spans). No
# alignment attribute here (uic's addLayout() only accepts a stretch
# factor, not alignment) -- centering is done via the spacers inside the
# row itself instead.
link_row_start = content.index('<layout class="QHBoxLayout" name="profileLinkRowLayout">')
content = content[:link_row_start] + '<item>\n' + content[link_row_start:]
link_row_end = content.index("</layout>\n", link_row_start) + len("</layout>\n")
content = content[:link_row_end] + "</item>\n" + content[link_row_end:]

content = wrap_as_item(content, "LicenseTextBrowser")
content = wrap_as_item(content, "LibraryTextBrowser")
content = close_layout_before_end(content, "AboutMeGroupBox")

# tab_3 itself has no geometry of its own, single child (AboutMeGroupBox).
content = open_layout_before_first_child(content, "tab_3", "QVBoxLayout", "aboutMeTabLayout")
content = wrap_as_item(content, "AboutMeGroupBox")
content = close_layout_before_end(content, "tab_3")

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

tab3 = find("tab_3")
top = [it.find('widget').get('name') for it in tab3.find('layout').findall('item')]
assert top == ["AboutMeGroupBox"], top

gb = find("AboutMeGroupBox")
items = gb.find('layout').findall('item')
kinds = []
for it in items:
    w = it.find('widget'); l = it.find('layout')
    kinds.append((w.get('name') if w is not None else l.get('name'), it.get('alignment')))
assert kinds == [
    ("ProfileLabelImage", "Qt::AlignHCenter"),
    ("profileLinkRowLayout", None),
    ("LicenseTextBrowser", None),
    ("LibraryTextBrowser", None),
], kinds

row = root.find('.//layout[@name="profileLinkRowLayout"]')
row_items = []
for it in row.findall('item'):
    w = it.find('widget'); s = it.find('spacer')
    row_items.append(w.get('name') if w is not None else s.get('name'))
assert row_items == ["profileLinkLeftSpacer", "ProfileGithubLinkTextBrowser",
                      "ProfileEmailLinkTextBrowser", "profileLinkRightSpacer"], row_items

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
w.MainTab.setCurrentIndex(6)  # About Me 탭
w.show()
app.processEvents()
assert w.ProfileLabelImage.width() == 291 and w.ProfileLabelImage.height() == 261
assert w.ProfileGithubLinkTextBrowser.y() == w.ProfileEmailLinkTextBrowser.y()
assert w.ProfileGithubLinkTextBrowser.x() < w.ProfileEmailLinkTextBrowser.x()
w.resize(1300, 1300)
app.processEvents()
print('after resize LibraryTextBrowser:', w.LibraryTextBrowser.geometry())
print('after resize ProfileLabelImage (should stay 291x261):', w.ProfileLabelImage.geometry())
assert w.ProfileLabelImage.width() == 291 and w.ProfileLabelImage.height() == 261
print('after resize GithubLink/EmailLink x (should stay centered pair):', w.ProfileGithubLinkTextBrowser.x(), w.ProfileEmailLinkTextBrowser.x())
w.close()
EOF
```

Expected: 예외 없음.

- [x] **Step 5: 임시 헬퍼 파일 삭제**

```bash
rm Ui/_rebuild_phase8_helpers.py
```

- [x] **Step 6: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "$(cat <<'EOF'
refactor: apply Qt layouts to the About Me tab

tab_3's single groupbox (logo image, GitHub/E-Mail link row, license
notice, library credits) was absolutely positioned, with the E-Mail
link appearing last in the document despite sharing a row with the
GitHub link. Reordered and converted to a QVBoxLayout. Discovered two
new bugs while dry-running against the real file: PyQt5's uic parser
rejects an `alignment` attribute on an <item> wrapping a <layout>
(addLayout() only accepts a stretch factor) - worked around with
spacers inside the row instead of item alignment; and a Fixed
sizePolicy alone doesn't preserve a widget's original size, only caps
it at sizeHint - the profile image needed an explicit min/max size to
stay 291x261 instead of collapsing to sizeHint before a pixmap is set.

This completes the layout rebuild for all 7 tabs in the original scope.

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

- [x] **Step 3: About Me 탭 전환 및 시각 확인**

"About Me" 탭을 클릭한다.
Expected: 로고 이미지가 가운데, 그 아래 GitHub/E-Mail 링크가 나란히 가운데, 그 아래 라이선스 안내, 맨 아래 라이브러리 크레딧 목록이 보인다.

- [x] **Step 4: 창 리사이즈 확인**

창을 크게/작게 조절한다.
Expected: 로고 이미지 크기는 291x261로 고정 유지되고, GitHub/E-Mail 링크는 계속 가운데에 나란히 위치하며, 라이브러리 크레딧 영역만 창 크기에 따라 커진다.

- [x] **Step 5: 다른 탭 회귀 확인**

`모니터링`, `SQL` 탭으로 전환해본다.
Expected: 예외 없이 전환되고, 이번 Phase에서 건드리지 않은 탭들은 이전과 동일하게 보인다.

- [x] **Step 6: 애플리케이션 종료**

창을 닫는다.
Expected: 콘솔에 `종료 절차를 시작합니다...` 로그가 찍히고 정상 종료된다.

---

## Self-Review 결과

- **스펙 커버리지**: 스펙의 "작업 순서" 마지막 항목(About Me 탭)을 다룬다. `tab_3`의 유일한 그룹박스와 그 안의 5개 위젯 전부를 사전 조사로 파악했다. 이 Phase를 끝으로 스펙에 명시된 전체 탭(모니터링/LLM/TTS/라이브러리/캐릭터/SQL/About Me)의 레이아웃 재구축이 완료된다.
- **objectName 보존**: `Ui/controllers.py`에서 참조되는 `ProfileLabelImage`를 구조 검증 스텝에서 재확인한다.
- **문서 순서 vs 시각 순서**: `ProfileEmailLinkTextBrowser`가 문서상 마지막이지만 GitHub 링크와 같은 행에 있는 것을 실제 y좌표로 확인해 재배치했다.
- **새로 발견한 버그 2건**: (1) `<item>`이 `<layout>`을 감쌀 때 `alignment` 속성이 PyQt5 uic 파서에서 지원되지 않음 — dry-run 중 `TypeError: addLayout(...)`로 실제 발견, 스페이서 방식으로 우회. (2) `Fixed` sizePolicy만으로는 원래 지오메트리 크기가 보존되지 않음 — dry-run 중 로고 이미지가 6x14로 붕괴하는 것을 실제 헤드리스 테스트로 발견, 명시적 min/max size로 수정. 둘 다 실제 파일 dry-run이 아니었다면 실행 단계에서야 발견됐을 문제.
- **git 안전성**: 저장소 루트가 `C:/Users/USERNAME` 전체라는 점과 git timeout/lock 주의사항을 문서 상단에 명시했다.
- **범위 검증**: Task 2의 스크립트를 실제 `Ui/untitled.ui` 사본에 적용해 XML 유효성, 구조, objectName 중복, 헤드리스 로드/리사이즈까지 전부 통과함을 확인한 뒤 문서화했다.
