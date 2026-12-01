# UI 레이아웃 재구축 - Phase 5: 라이브러리 탭 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `Ui/untitled.ui`의 "라이브러리" 탭(`QWidget` `tab_2`)을 절대좌표에서 Qt 레이아웃으로 재구축한다. 이 탭은 지금까지 다룬 어떤 탭보다 훨씬 크다(9170줄, 58개의 다운로드 진행률 위젯 묶음, 14개의 "모델 패밀리" 그룹박스, `ModelTabList`라는 6개 서브탭). 다만 그 58개 진행률 묶음은 전부 바이트 단위로 동일한 내부 구조를 갖고 있음을 사전 조사로 확인했으므로, 하나의 범용 변환 함수를 반복 적용하는 방식으로 처리한다.

**⚠️ Phase 3~4에서 발견된 교훈을 전부 계승한다:**
1. `<item stretch="N">` 금지.
2. 그룹박스의 `geometry` 바로 뒤에 `title`(또는 `toolTip`)이 있는 경우가 매우 흔하다 — 반드시 보존한 채로 `sizePolicy`를 삽입하고 `<layout>`을 연다.
3. 문서 순서와 시각 순서(y좌표)가 다른 경우가 매우 많다 — 절대 문서 순서를 시각 순서로 착각하지 않는다. 이 Phase에서는 **실제 파일을 파싱해 y좌표를 직접 추출**해서 데이터 테이블을 만들었다(아래 표 참조).
4. 위젯이 이미 `<item>`으로 감싸진 뒤에 `move_widget_before`의 대상으로 넘기면, 그 `<item>` **안쪽**에 삽입되어 버린다 — 반드시 감싸기 전에 재배치를 끝낸다.
5. (이번 Phase에서 새로 발견) 컨테이너 위젯 자신의 여는 태그 바로 뒤에 오는 "첫 자식"을 정규식으로 찾을 때, `<widget\b`만 찾으면 그 위젯 **자기 자신의** 여는 태그에 걸릴 수 있다(자기 자신의 span 전체를 대상으로 검색했기 때문). 반드시 자신의 여는 태그가 끝나는 지점 **이후**부터 검색해야 하고, 그 자식이 이미 `<item>`으로 감싸져 있을 수도 있으므로 `<widget\b` 또는 `<item\b` 중 먼저 나오는 것을 찾아야 한다.

**Architecture:** 58개의 "양자화 그룹박스"(ProgressBar/CancelButton/DownloadButton/SpeedLabel/StatusLabel/PercentLabel/EtaLabel 7개 위젯, 전부 동일한 상대좌표)는 전부 5열×2행 `QGridLayout`으로 변환하는 `apply_quant_grid()` 함수 하나로 처리한다. 14개의 "모델 패밀리" 그룹박스(양자화 그룹박스 4개 + VRAM 안내 라벨 박스 1개를 담는 큰 그룹박스)는 `wrap_family()` 함수로 처리하되, 문서 순서가 제각각 다르므로 실제로 추출한 y좌표 기반 순서를 데이터로 넘긴다. `ModelTabList`(6개 서브탭)의 각 서브탭 최상위 구조(StackedWidget + Prev/Next 버튼 행)는 `wrap_button_row()` 함수로 처리한다.

**Tech Stack:** PyQt5 5.15 (`uic.loadUi` 런타임 로딩), Qt Designer `.ui` XML.

**참고 문서:**
- 스펙: `docs/superpowers/specs/2026-07-06-ui-layout-rebuild-design.md`
- Phase 4 플랜(완료, 이번 Phase 헬퍼의 출발점): `docs/superpowers/plans/2026-07-06-ui-layout-rebuild-phase4-tts-tab.md`

---

## 중요: git 저장소 범위 주의사항

이 저장소의 git root는 `C:/Users/USERNAME` 전체이며, `Documents/GitHub/Lucia_backup` 밖에 있는 무관한 다른 프로젝트도 같은 저장소에 포함되어 있다. **`git add -A`, `git add .`, `git commit -a` 등 범위가 넓은 명령은 절대 사용하지 않는다.** 항상 `Documents/GitHub/Lucia_backup` 하위의 구체적 파일 경로만 `git add`에 명시한다. `ui-layout-rebuild` 브랜치에서 이어서 진행한다.

**git timeout/lock 안내**: `git commit`이 종종 "2분 타임아웃(exit 143)"을 보고하지만 실제로는 커밋이 완료되어 있는 경우가 많다. `git log --oneline -3`으로 먼저 확인한다.

**모든 스크립트는 컨트롤러(플랜 작성자)가 실제 파일에 대해 이미 순서대로 실행해(Task 1→7 누적 적용) XML 유효성 + 구조 검증 + 헤드리스 로드/리사이즈까지 전부 통과한 것을 확인한 뒤 이 플랜에 반영되었다.** 그래도 실행자는 각 Task의 검증 스텝을 실제로 실행해 확인한다.

- [x] **Step 0: 브랜치 확인**

Run: `git branch --show-current`
Expected: `ui-layout-rebuild`.

---

## 실제 파일 구조 (사전 조사 결과)

`Ui/untitled.ui`에서 라이브러리 탭(`tab_2`)은 4441~13611번째 줄, 9170줄에 걸쳐 있다.

```
tab_2 (QWidget, "라이브러리")
├── groupBox_54 ("감정분석 모델 찾기" 영역, y=10) — 문서에는 groupBox_2보다 뒤에 있지만 시각적으로는 위
│   └── LLMFindGroupBox_2
│       ├── EmotionFindButton
│       └── LLMLocationGroupBox_2
│           ├── EmotionLocationTextBrowser
│           └── EmotionModelTextBrowser
└── groupBox_2 ("모델 다운로드", y=193)
    └── ModelTabList (QTabWidget, 6개 서브탭)
        ├── tab_7 "OldModel_Hiyori"
        │   ├── OldModelStackedWidget (5 페이지: 27b/12b/4b/1b/270m)
        │   ├── OldModelPrevButton
        │   └── OldModelNextButton
        ├── tab_14 "OldModel_Origin" (tab_7과 동일 구조, "_Origin" 접미사)
        ├── tab_8 "Model_Hiyori"
        │   ├── ModelStackedWidget (2 페이지: 31b/26b_a4b)
        │   ├── ModelPrevButton
        │   └── ModelNextButton
        ├── tab_15 "Model_Origin" (tab_8과 동일 구조, "_Origin" 접미사)
        ├── tab_6 "TTS"
        │   └── Phi4StackedWidget_2 (1 페이지: page_8, TTS1)
        └── tab_5 "Etc"
            └── groupBox_41 (Emotion 다운로드 진행률, family 래퍼 없이 직접)
```

**58개의 "양자화 그룹박스" 전부 바이트 단위로 동일한 내부 구조를 가짐 (사전 검증 완료):**

| 위젯 | row | column | colspan | sizePolicy(h,v) |
|---|---|---|---|---|
| `{prefix}PercentLabel` | 0 | 0 | - | Expanding, Fixed |
| `{prefix}SpeedLabel` | 0 | 1 | - | Preferred, Fixed |
| `{prefix}EtaLabel` | 0 | 2 | - | Preferred, Fixed |
| `{prefix}StatusLabel` | 0 | 3 | 2 | Preferred, Fixed |
| `{prefix}ProgressBar` | 1 | 0 | 3 | Expanding, Fixed |
| `{prefix}DownloadButton` | 1 | 3 | - | Fixed, Fixed |
| `{prefix}CancelButton` | 1 | 4 | - | Fixed, Fixed |

**14개의 "모델 패밀리" 그룹박스**(양자화 그룹박스 4개 + VRAM 안내 라벨 박스, 대부분 문서 순서가 시각 순서와 다름 — 실제 y좌표를 읽어 아래처럼 확정함):

| family 그룹박스 | 시각 순서(문서 재배치 필요) | note 박스 |
|---|---|---|
| `groupBox_4` (OldModel_27b) | groupBox_16, groupBox_13, groupBox_14, groupBox_15 | groupBox_34 |
| `groupBox_5` (OldModel_12b) | groupBox_20, groupBox_17, groupBox_18, groupBox_19 | groupBox_35 |
| `groupBox_163` (OldModel_4b) | groupBox_167, groupBox_164, groupBox_165, groupBox_166 | groupBox_168 |
| `groupBox_6` (OldModel_1b) | groupBox_24, groupBox_21, groupBox_22, groupBox_23 | groupBox_36 |
| `groupBox_3` (OldModel_270m) | groupBox_177, groupBox_176, groupBox_175, groupBox_12 | groupBox_37 (문서상 2번째 위치, 시각적으론 마지막) |
| `groupBox_130` (OldModel_27b_Origin) | groupBox_131, groupBox_134, groupBox_133, groupBox_132 | groupBox_135 |
| `groupBox_136` (OldModel_12b_Origin) | groupBox_137, groupBox_140, groupBox_139, groupBox_138 | groupBox_141 |
| `groupBox_142` (OldModel_4b_Origin) | groupBox_146, groupBox_143, groupBox_144, groupBox_145 | groupBox_147 |
| `groupBox_169` (OldModel_1b_Origin) | groupBox_173, groupBox_170, groupBox_171, groupBox_172 | groupBox_174 |
| `groupBox_148` (OldModel_270m_Origin) | groupBox_180, groupBox_179, groupBox_178, groupBox_149 | groupBox_150 (문서상 2번째, 시각적으론 마지막) |
| `groupBox_7` (Model_31b) | groupBox_33, groupBox_30, groupBox_31, groupBox_32 | **없음** — note는 페이지 레벨의 `groupBox_40`(page_7) |
| `groupBox_8` (Model_26b_a4b) | groupBox_44, groupBox_45, groupBox_43, groupBox_39 | groupBox_59 |
| `groupBox_152` (Model_31b_Origin) | groupBox_155, groupBox_156, groupBox_154, groupBox_153 | **없음** — note는 페이지 레벨의 `groupBox_151`(page_14) |
| `groupBox_157` (Model_26b_a4b_Origin) | groupBox_160, groupBox_161, groupBox_159, groupBox_158 | groupBox_162 |

**objectName 보존 필수** (grep으로 확인, `Ui/controllers.py` 발췌):
```
"OldModelPrevButton","OldModelNextButton","OldModelOriginPrevButton","OldModelOriginNextButton",
"ModelPrevButton","ModelNextButton","ModelOriginPrevButton","ModelOriginNextButton",
"OldModelStackedWidget","ModelStackedWidget","OldModelOriginStackedWidget","ModelOriginStackedWidget"
self.w.EmotionFindButton.clicked.connect(...)
self._set_text("EmotionLocationTextBrowser", ...); self._set_text("EmotionModelTextBrowser", ...)
f"{key}DownloadButton", f"{key}CancelButton", f"{key}ProgressBar",
f"{key}PercentLabel", f"{key}SpeedLabel", f"{key}EtaLabel", f"{key}StatusLabel"   # key = 58개 prefix 전부
```
family 그룹박스(`groupBox_4` 등), note 박스(`groupBox_34` 등), 페이지 위젯(`OldModel_27b`, `page_16` 등), `ModelTabList`/`tab_N` 이름은 Python 코드에서 참조되지 않는다(컨테이너 역할만 함, grep으로 확인).

---

### Task 1: 공용 헬퍼 스크립트 작성

**Files:**
- Create (임시, 작업 완료 후 삭제): `Ui/_rebuild_phase5_helpers.py`

Phase 4의 4개 헬퍼(`find_widget_span`/`wrap_as_item`/`move_widget_before`/`add_size_policy`)에 더해, 이 Phase의 대규모 반복 패턴을 위한 6개 헬퍼를 추가한다. 전부 실제 파일에 대해 dry-run 검증을 마쳤다.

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


def insert_before_widget(content, widget_name, text):
    """Insert literal text right before widget_name's own opening tag.
    Whitespace-agnostic (locates the tag via find_widget_span's regex
    rather than matching surrounding indentation), unlike a literal
    string replace of a multi-line snippet."""
    start, _ = find_widget_span(content, widget_name)
    return content[:start] + text + content[start:]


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


def strip_geometry_add_sizepolicy(content, name, h, v):
    """Like strip_geometry_add_sizepolicy_and_layout, but for a leaf widget
    (e.g. a QTabWidget/QStackedWidget that manages its own pages) that
    needs sizePolicy without an additional internal <layout> being opened."""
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
    return content[:s] + widget_text + content[e:]


def open_layout_before_first_child(content, name, layout_class, layout_name):
    """Open a new <layout> right before a widget's first child, without
    touching geometry or sizePolicy. Use this for QTabWidget/QStackedWidget
    pages (tab_N, page_N) and other container widgets that never had their
    own <property name="geometry"> to begin with -- their size is already
    managed by the parent, so strip_geometry_add_sizepolicy_and_layout's
    geometry removal would raise ValueError here."""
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


def apply_quant_grid(content, groupbox_name, prefix, layout_name):
    """Convert one download-progress quantization groupbox (7 widgets:
    ProgressBar/CancelButton/DownloadButton/SpeedLabel/StatusLabel/
    PercentLabel/EtaLabel, all sharing objectName prefix `prefix`) from
    absolute positioning to a 5-column/2-row QGridLayout. Verified
    byte-identical internal geometry across all 58 instances of this
    pattern in the Library tab, so the row/col assignment below is fixed."""
    content = strip_geometry_add_sizepolicy_and_layout(
        content, groupbox_name, "QGridLayout", layout_name, "Expanding", "Fixed")
    content = add_size_policy(content, f"{prefix}PercentLabel", "Expanding", "Fixed")
    content = add_size_policy(content, f"{prefix}SpeedLabel", "Preferred", "Fixed")
    content = add_size_policy(content, f"{prefix}EtaLabel", "Preferred", "Fixed")
    content = add_size_policy(content, f"{prefix}StatusLabel", "Preferred", "Fixed")
    content = add_size_policy(content, f"{prefix}ProgressBar", "Expanding", "Fixed")
    content = add_size_policy(content, f"{prefix}DownloadButton", "Fixed", "Fixed")
    content = add_size_policy(content, f"{prefix}CancelButton", "Fixed", "Fixed")
    content = wrap_as_item(content, f"{prefix}PercentLabel", 'row="0" column="0"')
    content = wrap_as_item(content, f"{prefix}SpeedLabel", 'row="0" column="1"')
    content = wrap_as_item(content, f"{prefix}EtaLabel", 'row="0" column="2"')
    content = wrap_as_item(content, f"{prefix}StatusLabel", 'row="0" column="3" colspan="2"')
    content = wrap_as_item(content, f"{prefix}ProgressBar", 'row="1" column="0" colspan="3"')
    content = wrap_as_item(content, f"{prefix}DownloadButton", 'row="1" column="3"')
    content = wrap_as_item(content, f"{prefix}CancelButton", 'row="1" column="4"')
    content = close_layout_before_end(content, groupbox_name)
    return content


def wrap_note_box(content, note_groupbox_name, label_name, layout_name):
    """Convert a single-QLabel 'VRAM usage note' groupbox from absolute
    positioning to a one-item QVBoxLayout."""
    content = strip_geometry_add_sizepolicy_and_layout(
        content, note_groupbox_name, "QVBoxLayout", layout_name, "Expanding", "Fixed")
    content = add_size_policy(content, label_name, "Expanding", "Fixed")
    content = wrap_as_item(content, label_name)
    content = close_layout_before_end(content, note_groupbox_name)
    return content


def wrap_family(content, family_name, layout_name, ordered_children):
    """Give a family groupbox (e.g. groupBox_4, holding 4 already-converted
    quant boxes and usually one note box) a QVBoxLayout, reordering its
    children into ordered_children (visual top-to-bottom order) first."""
    content = reorder_children(content, ordered_children)
    content = strip_geometry_add_sizepolicy_and_layout(
        content, family_name, "QVBoxLayout", layout_name, "Expanding", "Expanding")
    for child in ordered_children:
        content = wrap_as_item(content, child)
    content = close_layout_before_end(content, family_name)
    return content


def wrap_button_row(content, page_tab_name, layout_name, row_layout_name,
                     spacer_name, prev_name, next_name, stacked_widget_name):
    """Shared shape across tab_7/tab_14/tab_8/tab_15: a QStackedWidget
    followed by two navigation buttons in left-to-right document order
    (call reorder_children first if a given tab has them reversed). Wraps
    the buttons in a right-aligned QHBoxLayout, then gives the tab itself
    a QVBoxLayout containing [stacked widget, button row]."""
    content = wrap_as_item(content, stacked_widget_name)
    spacer_xml = (
        f'<item><spacer name="{spacer_name}">'
        f'<property name="orientation"><enum>Qt::Horizontal</enum></property>'
        f'<property name="sizeHint" stdset="0"><size><width>40</width><height>20</height></size></property>'
        f'</spacer></item>\n')
    content = insert_before_widget(content, prev_name, spacer_xml)
    content = wrap_as_item(content, prev_name)
    content = wrap_as_item(content, next_name)

    spacer_item_pos = content.index(f'<item><spacer name="{spacer_name}"')
    layout_open = f'<layout class="QHBoxLayout" name="{row_layout_name}">'
    content = content[:spacer_item_pos] + layout_open + content[spacer_item_pos:]
    _, e = find_widget_span(content, next_name)
    assert content[e:e + 9] == "\n</item>\n", repr(content[e:e + 9])
    insert_at = e + 9
    content = content[:insert_at] + "</layout>\n" + content[insert_at:]

    # Wrap the whole row layout (a bare <layout>, not a <widget>) in its own
    # <item> for the tab's outer layout.
    content = content[:spacer_item_pos] + "<item>\n" + content[spacer_item_pos:]
    row_layout_end = content.index("</layout>\n", spacer_item_pos) + len("</layout>\n")
    content = content[:row_layout_end] + "</item>\n" + content[row_layout_end:]

    content = open_layout_before_first_child(content, page_tab_name, "QVBoxLayout", layout_name)
    content = close_layout_before_end(content, page_tab_name)
    return content
```

- [x] **Step 2: 헬퍼 함수 자체 검증**

```bash
cd Ui
python3 - <<'EOF'
from _rebuild_phase5_helpers import (find_widget_span, wrap_as_item, move_widget_before,
    reorder_children, add_size_policy, strip_geometry_add_sizepolicy_and_layout,
    strip_geometry_add_sizepolicy, open_layout_before_first_child, close_layout_before_end,
    apply_quant_grid, wrap_note_box, wrap_family, insert_before_widget, wrap_button_row)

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

### Task 2: `tab_2` 최상위 구조 + Emotion 모델 찾기 + Etc 서브탭

**Files:**
- Modify: `Ui/untitled.ui`

- [x] **Step 1: 스크립트 작성 및 실행**

```python
import io
import sys
sys.path.insert(0, "Ui")
from _rebuild_phase5_helpers import (find_widget_span, wrap_as_item, move_widget_before,
    reorder_children, add_size_policy, strip_geometry_add_sizepolicy_and_layout,
    strip_geometry_add_sizepolicy, open_layout_before_first_child, close_layout_before_end,
    apply_quant_grid, wrap_note_box)

PATH = "Ui/untitled.ui"
with io.open(PATH, "r", encoding="utf-8", newline="") as f:
    raw = f.read()
content = raw.replace("\r\n", "\n")

# 1) groupBox_54 (Emotion 모델 찾기) comes after groupBox_2 in the document but
#    is visually first (y=10 vs y=193). Reorder before wrapping tab_2 itself.
content = reorder_children(content, ["groupBox_54", "groupBox_2"])

# 2) Emotion finder area: groupBox_54 -> LLMFindGroupBox_2 -> [EmotionFindButton,
#    LLMLocationGroupBox_2 -> [EmotionLocationTextBrowser, EmotionModelTextBrowser]]
#    (already in correct doc order at every level, no reorders needed here).
#    Learning preemptively from the TTS tab's QTextBrowser height bug: add
#    maximumHeight to both textbrowsers up front.
content = strip_geometry_add_sizepolicy_and_layout(
    content, "LLMLocationGroupBox_2", "QHBoxLayout", "emotionLocationLayout", "Expanding", "Fixed")
for name in ("EmotionLocationTextBrowser", "EmotionModelTextBrowser"):
    content = add_size_policy(content, name, "Expanding", "Fixed")
    s, e = find_widget_span(content, name)
    widget_text = content[s:e]
    idx = widget_text.index("<property")
    widget_text = (widget_text[:idx] +
                   '<property name="maximumSize"><size><width>16777215</width><height>40</height></size></property>\n' +
                   widget_text[idx:])
    content = content[:s] + widget_text + content[e:]
    content = wrap_as_item(content, name)
content = close_layout_before_end(content, "LLMLocationGroupBox_2")

content = strip_geometry_add_sizepolicy_and_layout(
    content, "LLMFindGroupBox_2", "QHBoxLayout", "emotionFindRowLayout", "Expanding", "Fixed")
content = wrap_as_item(content, "EmotionFindButton")
content = wrap_as_item(content, "LLMLocationGroupBox_2")
content = close_layout_before_end(content, "LLMFindGroupBox_2")

content = strip_geometry_add_sizepolicy_and_layout(
    content, "groupBox_54", "QVBoxLayout", "emotionFinderGroupBoxLayout", "Expanding", "Fixed")
content = wrap_as_item(content, "LLMFindGroupBox_2")
content = close_layout_before_end(content, "groupBox_54")

# 3) groupBox_2 ("모델 다운로드"): single child ModelTabList, no reorder needed.
content = strip_geometry_add_sizepolicy_and_layout(
    content, "groupBox_2", "QVBoxLayout", "libraryDownloadLayout", "Expanding", "Expanding")
content = strip_geometry_add_sizepolicy(content, "ModelTabList", "Expanding", "Expanding")
content = wrap_as_item(content, "ModelTabList")
content = close_layout_before_end(content, "groupBox_2")

# 4) tab_2 top level: [groupBox_54, groupBox_2] in that (now-corrected) order.
#    tab_2 is a QTabWidget page with no geometry of its own, so open the
#    layout directly rather than via strip_geometry_add_sizepolicy_and_layout.
content = open_layout_before_first_child(content, "tab_2", "QVBoxLayout", "libraryTabLayout")
content = wrap_as_item(content, "groupBox_54")
content = wrap_as_item(content, "groupBox_2")
content = close_layout_before_end(content, "tab_2")

# 5) tab_5 (Etc): groupBox_41 is itself the one download-progress quant box
#    (Emotion prefix), no separate family wrapper, no note box, no reorder.
#    tab_5 also has no geometry of its own.
content = apply_quant_grid(content, "groupBox_41", "Emotion", "emotionDownloadGridLayout")
content = open_layout_before_first_child(content, "tab_5", "QVBoxLayout", "etcTabLayout")
content = wrap_as_item(content, "groupBox_41")
content = close_layout_before_end(content, "tab_5")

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

tab2 = find("tab_2")
top = [it.find('widget').get('name') for it in tab2.find('layout').findall('item')]
assert top == ['groupBox_54', 'groupBox_2'], top

gb2 = find("groupBox_2")
assert [it.find('widget').get('name') for it in gb2.find('layout').findall('item')] == ['ModelTabList']

gb54 = find("groupBox_54")
assert [it.find('widget').get('name') for it in gb54.find('layout').findall('item')] == ['LLMFindGroupBox_2']

lfgb2 = find("LLMFindGroupBox_2")
assert [it.find('widget').get('name') for it in lfgb2.find('layout').findall('item')] == ['EmotionFindButton', 'LLMLocationGroupBox_2']

llgb2 = find("LLMLocationGroupBox_2")
assert [it.find('widget').get('name') for it in llgb2.find('layout').findall('item')] == ['EmotionLocationTextBrowser', 'EmotionModelTextBrowser']

tab5 = find("tab_5")
assert [it.find('widget').get('name') for it in tab5.find('layout').findall('item')] == ['groupBox_41']

gb41 = find("groupBox_41")
grid41 = gb41.find('layout')
assert grid41.get('name') == 'emotionDownloadGridLayout'
items41 = {it.find('widget').get('name'): (it.get('row'), it.get('column'), it.get('colspan')) for it in grid41.findall('item')}
assert items41['EmotionPercentLabel'] == ('0','0',None)
assert items41['EmotionStatusLabel'] == ('0','3','2')
assert items41['EmotionProgressBar'] == ('1','0','3')
assert items41['EmotionDownloadButton'] == ('1','3',None)
assert items41['EmotionCancelButton'] == ('1','4',None)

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
w.MainTab.setCurrentIndex(3)  # 라이브러리 탭
w.show()
app.processEvents()
assert w.groupBox_54.y() < w.groupBox_2.y(), "Emotion 찾기 영역이 위에 있어야 한다"
assert w.EmotionLocationTextBrowser.x() < w.EmotionModelTextBrowser.x()
w.ModelTabList.setCurrentIndex(5)  # Etc
app.processEvents()
print('groupBox_41:', w.groupBox_41.geometry())
w.resize(1300, 1300)
app.processEvents()
print('after resize groupBox_2:', w.groupBox_2.geometry())
w.close()
EOF
```

Expected: 예외 없음, `loadUi OK`.

- [x] **Step 5: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "$(cat <<'EOF'
refactor: apply Qt layouts to the Library tab's top-level structure

tab_2's top-level children (groupBox_54 Emotion-model finder,
groupBox_2 model-download area) were absolutely positioned, with
groupBox_54 appearing after groupBox_2 in the document despite being
visually first. Reordered and converted to real layouts end to end,
including the Emotion finder's textbrowsers (given an explicit
maximumHeight up front, learning from the TTS tab's QTextBrowser
sizeHint regression rather than discovering it after the fact). Also
converts the Etc sub-tab's single download-progress groupbox
(groupBox_41) to the standard quantization grid used throughout the
rest of this tab.

Co-Authored-By: Claude Sonnet 5 <noreply@anthropic.com>
EOF
)"
```

---

### Task 3: OldModel_Hiyori 서브탭 (`tab_7`)

**Files:**
- Modify: `Ui/untitled.ui`

5개 모델 패밀리 페이지(27b/12b/4b/1b/270m), 각각 양자화 그룹박스 4개 + VRAM 안내 박스 1개.

- [x] **Step 1: 스크립트 작성 및 실행**

```python
import io
import sys
sys.path.insert(0, "Ui")
from _rebuild_phase5_helpers import (find_widget_span, wrap_as_item, move_widget_before,
    reorder_children, add_size_policy, strip_geometry_add_sizepolicy_and_layout,
    strip_geometry_add_sizepolicy, open_layout_before_first_child, close_layout_before_end,
    apply_quant_grid, wrap_note_box, wrap_family, insert_before_widget, wrap_button_row)

PATH = "Ui/untitled.ui"
with io.open(PATH, "r", encoding="utf-8", newline="") as f:
    raw = f.read()
content = raw.replace("\r\n", "\n")

FAMILIES = [
    ("groupBox_4", [
        ("groupBox_16", "OldModel_27b_2_0"), ("groupBox_13", "OldModel_27b_4_0"),
        ("groupBox_14", "OldModel_27b_6_0"), ("groupBox_15", "OldModel_27b_8_0"),
    ], "groupBox_34", "label"),
    ("groupBox_5", [
        ("groupBox_20", "OldModel_12b_2_0"), ("groupBox_17", "OldModel_12b_4_0"),
        ("groupBox_18", "OldModel_12b_6_0"), ("groupBox_19", "OldModel_12b_8_0"),
    ], "groupBox_35", "label_2"),
    ("groupBox_163", [
        ("groupBox_167", "OldModel_4b_2_0"), ("groupBox_164", "OldModel_4b_4_0"),
        ("groupBox_165", "OldModel_4b_6_0"), ("groupBox_166", "OldModel_4b_8_0"),
    ], "groupBox_168", "label_39"),
    ("groupBox_6", [
        ("groupBox_24", "OldModel_1b_2_0"), ("groupBox_21", "OldModel_1b_4_0"),
        ("groupBox_22", "OldModel_1b_6_0"), ("groupBox_23", "OldModel_1b_8_0"),
    ], "groupBox_36", "label_3"),
    ("groupBox_3", [
        ("groupBox_177", "OldModel_270m_2_0"), ("groupBox_176", "OldModel_270m_4_0"),
        ("groupBox_175", "OldModel_270m_6_0"), ("groupBox_12", "OldModel_270m_8_0"),
    ], "groupBox_37", "label_4"),
]
PAGES = ["OldModel_27b", "OldModel_12b", "OldModel_4b", "page_16", "OldModel_270m_8_0"]

for i, (family_name, quant_boxes, note_box, note_label) in enumerate(FAMILIES):
    for quant_box_name, prefix in quant_boxes:
        content = apply_quant_grid(content, quant_box_name, prefix, f"{prefix}GridLayout")
    content = wrap_note_box(content, note_box, note_label, f"{note_box}Layout")
    ordered_children = [qb for qb, _ in quant_boxes] + [note_box]
    content = wrap_family(content, family_name, f"{family_name}Layout", ordered_children)

    page_name = PAGES[i]
    content = open_layout_before_first_child(content, page_name, "QVBoxLayout", f"{page_name}Layout")
    content = wrap_as_item(content, family_name)
    content = close_layout_before_end(content, page_name)

# tab_7 top level: StackedWidget (already correct doc order) + right-aligned
# Prev/Next button row. OldModelStackedWidget manages its own pages directly
# (no <item> wrapper for QStackedWidget children), so just give it a
# sizePolicy without opening any additional internal layout.
content = strip_geometry_add_sizepolicy(content, "OldModelStackedWidget", "Expanding", "Expanding")
content = wrap_button_row(content, "tab_7", "oldModelTabLayout", "oldModelButtonRowLayout",
                           "oldModelButtonRowSpacer", "OldModelPrevButton", "OldModelNextButton",
                           "OldModelStackedWidget")

content = content.replace("\n", "\r\n")
with io.open(PATH, "w", encoding="utf-8", newline="") as f:
    f.write(content)
print("Task 3 script done")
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

tab7 = find("tab_7")
top = [(it.find('widget').get('name') if it.find('widget') is not None else it.find('layout').get('name')) for it in tab7.find('layout').findall('item')]
assert top == ["OldModelStackedWidget", "oldModelButtonRowLayout"], top

row = tab7.find('.//layout[@name="oldModelButtonRowLayout"]')
row_items = [(it.find('widget').get('name') if it.find('widget') is not None else it.find('spacer').get('name')) for it in row.findall('item')]
assert row_items == ["oldModelButtonRowSpacer", "OldModelPrevButton", "OldModelNextButton"], row_items

fam = find("groupBox_4")
fam_items = [it.find('widget').get('name') for it in fam.find('layout').findall('item')]
assert fam_items == ["groupBox_16", "groupBox_13", "groupBox_14", "groupBox_15", "groupBox_34"], fam_items

quant = find("groupBox_16")
grid = quant.find('layout')
cells = {it.find('widget').get('name'): (it.get('row'), it.get('column'), it.get('colspan')) for it in grid.findall('item')}
assert cells['OldModel_27b_2_0PercentLabel'] == ('0','0',None)
assert cells['OldModel_27b_2_0StatusLabel'] == ('0','3','2')
assert cells['OldModel_27b_2_0ProgressBar'] == ('1','0','3')
assert cells['OldModel_27b_2_0DownloadButton'] == ('1','3',None)
assert cells['OldModel_27b_2_0CancelButton'] == ('1','4',None)

note = find("groupBox_34")
assert [it.find('widget').get('name') for it in note.find('layout').findall('item')] == ["label"]

# family with note in doc-middle: groupBox_3
fam3 = find("groupBox_3")
fam3_items = [it.find('widget').get('name') for it in fam3.find('layout').findall('item')]
assert fam3_items == ["groupBox_177", "groupBox_176", "groupBox_175", "groupBox_12", "groupBox_37"], fam3_items

print("Task 3 structure OK, total names:", len(names))
EOF
```

Expected: 예외 없음, `Task 3 structure OK`.

- [x] **Step 4: 헤드리스 로드 + 리사이즈 + 페이지 전환 확인**

```bash
python3 - <<'EOF'
from PyQt5 import uic
from PyQt5.QtWidgets import QApplication, QDialog
app = QApplication([])
w = QDialog()
uic.loadUi('Ui/untitled.ui', w)
print('loadUi OK')
w.MainTab.setCurrentIndex(3)
w.ModelTabList.setCurrentIndex(0)
w.show()
app.processEvents()
assert w.groupBox_16.y() < w.groupBox_13.y() < w.groupBox_14.y() < w.groupBox_15.y() < w.groupBox_34.y()
assert w.OldModelPrevButton.x() < w.OldModelNextButton.x()
w.resize(1300, 1300)
app.processEvents()
print('OldModelNextButton x after resize (right-aligned):', w.OldModelNextButton.x())
w.OldModelStackedWidget.setCurrentIndex(4)  # 270m page (note-in-middle family)
app.processEvents()
assert w.groupBox_177.y() < w.groupBox_176.y() < w.groupBox_175.y() < w.groupBox_12.y() < w.groupBox_37.y()
w.close()
EOF
```

Expected: 예외 없음.

- [x] **Step 5: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "$(cat <<'EOF'
refactor: apply Qt layouts to the OldModel_Hiyori library sub-tab

5 model-family pages (27b/12b/4b/1b/270m), each holding 4 quantization
download-progress groupboxes + 1 VRAM-usage note box, were absolutely
positioned with document order scrambled relative to visual (y-sorted)
order in every single family - reordered using the actual extracted
y-coordinates rather than assumption. Converted each quantization
groupbox to the standard 5-column/2-row grid via apply_quant_grid().

Co-Authored-By: Claude Sonnet 5 <noreply@anthropic.com>
EOF
)"
```

---

### Task 4: OldModel_Origin 서브탭 (`tab_14`)

**Files:**
- Modify: `Ui/untitled.ui`

Task 3과 완전히 동일한 구조, `_Origin` 접미사. 버튼 문서 순서가 [Next, Prev]로 뒤집혀 있어 재배치가 필요하다.

- [x] **Step 1: 스크립트 작성 및 실행**

```python
import io
import sys
sys.path.insert(0, "Ui")
from _rebuild_phase5_helpers import (find_widget_span, wrap_as_item, move_widget_before,
    reorder_children, add_size_policy, strip_geometry_add_sizepolicy_and_layout,
    strip_geometry_add_sizepolicy, open_layout_before_first_child, close_layout_before_end,
    apply_quant_grid, wrap_note_box, wrap_family, insert_before_widget, wrap_button_row)

PATH = "Ui/untitled.ui"
with io.open(PATH, "r", encoding="utf-8", newline="") as f:
    raw = f.read()
content = raw.replace("\r\n", "\n")

FAMILIES = [
    ("groupBox_130", [
        ("groupBox_131", "OldModel_27b_2_0_Origin"), ("groupBox_134", "OldModel_27b_4_0_Origin"),
        ("groupBox_133", "OldModel_27b_6_0_Origin"), ("groupBox_132", "OldModel_27b_8_0_Origin"),
    ], "groupBox_135", "label_33"),
    ("groupBox_136", [
        ("groupBox_137", "OldModel_12b_2_0_Origin"), ("groupBox_140", "OldModel_12b_4_0_Origin"),
        ("groupBox_139", "OldModel_12b_6_0_Origin"), ("groupBox_138", "OldModel_12b_8_0_Origin"),
    ], "groupBox_141", "label_34"),
    ("groupBox_142", [
        ("groupBox_146", "OldModel_4b_2_0_Origin"), ("groupBox_143", "OldModel_4b_4_0_Origin"),
        ("groupBox_144", "OldModel_4b_6_0_Origin"), ("groupBox_145", "OldModel_4b_8_0_Origin"),
    ], "groupBox_147", "label_35"),
    ("groupBox_169", [
        ("groupBox_173", "OldModel_1b_2_0_Origin"), ("groupBox_170", "OldModel_1b_4_0_Origin"),
        ("groupBox_171", "OldModel_1b_6_0_Origin"), ("groupBox_172", "OldModel_1b_8_0_Origin"),
    ], "groupBox_174", "label_40"),
    ("groupBox_148", [
        ("groupBox_180", "OldModel_270m_2_0_Origin"), ("groupBox_179", "OldModel_270m_4_0_Origin"),
        ("groupBox_178", "OldModel_270m_6_0_Origin"), ("groupBox_149", "OldModel_270m_8_0_Origin"),
    ], "groupBox_150", "label_36"),
]
PAGES = ["OldModel_27b_4", "OldModel_12b_4", "OldModel_4b_4", "page_17", "OldModel_270m_8_3"]

for i, (family_name, quant_boxes, note_box, note_label) in enumerate(FAMILIES):
    for quant_box_name, prefix in quant_boxes:
        content = apply_quant_grid(content, quant_box_name, prefix, f"{prefix}GridLayout")
    content = wrap_note_box(content, note_box, note_label, f"{note_box}Layout")
    ordered_children = [qb for qb, _ in quant_boxes] + [note_box]
    content = wrap_family(content, family_name, f"{family_name}Layout", ordered_children)

    page_name = PAGES[i]
    content = open_layout_before_first_child(content, page_name, "QVBoxLayout", f"{page_name}Layout")
    content = wrap_as_item(content, family_name)
    content = close_layout_before_end(content, page_name)

# tab_14 top level: doc order is [StackedWidget, NextButton, PrevButton] --
# reversed from the left-to-right visual order -- reorder before wrapping.
content = reorder_children(content, ["OldModelOriginPrevButton", "OldModelOriginNextButton"])
content = strip_geometry_add_sizepolicy(content, "OldModelOriginStackedWidget", "Expanding", "Expanding")
content = wrap_button_row(content, "tab_14", "oldModelOriginTabLayout", "oldModelOriginButtonRowLayout",
                           "oldModelOriginButtonRowSpacer", "OldModelOriginPrevButton", "OldModelOriginNextButton",
                           "OldModelOriginStackedWidget")

content = content.replace("\n", "\r\n")
with io.open(PATH, "w", encoding="utf-8", newline="") as f:
    f.write(content)
print("Task 4 script done")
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

tab14 = find("tab_14")
top = [(it.find('widget').get('name') if it.find('widget') is not None else it.find('layout').get('name')) for it in tab14.find('layout').findall('item')]
assert top == ["OldModelOriginStackedWidget", "oldModelOriginButtonRowLayout"], top

row = tab14.find('.//layout[@name="oldModelOriginButtonRowLayout"]')
row_items = [(it.find('widget').get('name') if it.find('widget') is not None else it.find('spacer').get('name')) for it in row.findall('item')]
assert row_items == ["oldModelOriginButtonRowSpacer", "OldModelOriginPrevButton", "OldModelOriginNextButton"], row_items

fam = find("groupBox_130")
fam_items = [it.find('widget').get('name') for it in fam.find('layout').findall('item')]
assert fam_items == ["groupBox_131", "groupBox_134", "groupBox_133", "groupBox_132", "groupBox_135"], fam_items

print("Task 4 structure OK, total names:", len(names))
EOF
```

Expected: 예외 없음, `Task 4 structure OK`.

- [x] **Step 4: 헤드리스 로드 + 리사이즈 확인**

```bash
python3 - <<'EOF'
from PyQt5 import uic
from PyQt5.QtWidgets import QApplication, QDialog
app = QApplication([])
w = QDialog()
uic.loadUi('Ui/untitled.ui', w)
print('loadUi OK')
w.MainTab.setCurrentIndex(3)
w.ModelTabList.setCurrentIndex(1)
w.show()
app.processEvents()
assert w.OldModelOriginPrevButton.x() < w.OldModelOriginNextButton.x()
assert w.groupBox_131.y() < w.groupBox_134.y() < w.groupBox_133.y() < w.groupBox_132.y() < w.groupBox_135.y()
w.resize(1300, 1300)
app.processEvents()
print('OldModelOriginNextButton x after resize:', w.OldModelOriginNextButton.x())
w.close()
EOF
```

Expected: 예외 없음.

- [x] **Step 5: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "$(cat <<'EOF'
refactor: apply Qt layouts to the OldModel_Origin library sub-tab

Same shape as OldModel_Hiyori (tab_7), "_Origin" suffixed widget names.
tab_14's Prev/Next buttons were in reversed document order (Next before
Prev) unlike tab_7 - reordered before building the button row.

Co-Authored-By: Claude Sonnet 5 <noreply@anthropic.com>
EOF
)"
```

---

### Task 5: Model_Hiyori 서브탭 (`tab_8`)

**Files:**
- Modify: `Ui/untitled.ui`

2개 모델 패밀리 페이지(31b/26b_a4b). `page_7`(31b)은 특수 패턴: family 그룹박스(`groupBox_7`) 안에는 VRAM 안내 박스가 없고, 대신 페이지 레벨에 별도로 존재하는 `groupBox_40`이 그 역할을 하며, 문서상 family보다 먼저 나오지만 시각적으로는 마지막이라 페이지 레벨 재배치가 필요하다.

- [x] **Step 1: 스크립트 작성 및 실행**

```python
import io
import sys
sys.path.insert(0, "Ui")
from _rebuild_phase5_helpers import (find_widget_span, wrap_as_item, move_widget_before,
    reorder_children, add_size_policy, strip_geometry_add_sizepolicy_and_layout,
    strip_geometry_add_sizepolicy, open_layout_before_first_child, close_layout_before_end,
    apply_quant_grid, wrap_note_box, wrap_family, insert_before_widget, wrap_button_row)

PATH = "Ui/untitled.ui"
with io.open(PATH, "r", encoding="utf-8", newline="") as f:
    raw = f.read()
content = raw.replace("\r\n", "\n")

# page_7 (31b) is special: groupBox_7 (family) has NO internal note box --
# the note (groupBox_40/label_11) lives directly on the page instead, and
# in the document it appears BEFORE groupBox_7 despite being visually last
# (y=390 vs y=10) -- needs a page-level reorder.
content = apply_quant_grid(content, "groupBox_33", "Model_31b_2_0", "Model_31b_2_0GridLayout")
content = apply_quant_grid(content, "groupBox_30", "Model_31b_4_0", "Model_31b_4_0GridLayout")
content = apply_quant_grid(content, "groupBox_31", "Model_31b_6_0", "Model_31b_6_0GridLayout")
content = apply_quant_grid(content, "groupBox_32", "Model_31b_8_0", "Model_31b_8_0GridLayout")
content = wrap_family(content, "groupBox_7", "groupBox_7Layout",
                       ["groupBox_33", "groupBox_30", "groupBox_31", "groupBox_32"])
content = wrap_note_box(content, "groupBox_40", "label_11", "groupBox_40Layout")

content = reorder_children(content, ["groupBox_7", "groupBox_40"])
content = open_layout_before_first_child(content, "page_7", "QVBoxLayout", "page_7Layout")
content = wrap_as_item(content, "groupBox_7")
content = wrap_as_item(content, "groupBox_40")
content = close_layout_before_end(content, "page_7")

# page_5 (26b_a4b) follows the standard pattern: family groupBox_8 holds
# 4 quant boxes + 1 internal note box, and the page has only this one child.
content = apply_quant_grid(content, "groupBox_44", "Model_26b_a4b_2_0", "Model_26b_a4b_2_0GridLayout")
content = apply_quant_grid(content, "groupBox_45", "Model_26b_a4b_4_0", "Model_26b_a4b_4_0GridLayout")
content = apply_quant_grid(content, "groupBox_43", "Model_26b_a4b_6_0", "Model_26b_a4b_6_0GridLayout")
content = apply_quant_grid(content, "groupBox_39", "Model_26b_a4b_8_0", "Model_26b_a4b_8_0GridLayout")
content = wrap_note_box(content, "groupBox_59", "label_18", "groupBox_59Layout")
content = wrap_family(content, "groupBox_8", "groupBox_8Layout",
                       ["groupBox_44", "groupBox_45", "groupBox_43", "groupBox_39", "groupBox_59"])
content = open_layout_before_first_child(content, "page_5", "QVBoxLayout", "page_5Layout")
content = wrap_as_item(content, "groupBox_8")
content = close_layout_before_end(content, "page_5")

# tab_8 top level: doc order [StackedWidget, PrevButton, NextButton] is
# already left-to-right correct, no reorder needed.
content = strip_geometry_add_sizepolicy(content, "ModelStackedWidget", "Expanding", "Expanding")
content = wrap_button_row(content, "tab_8", "modelTabLayout", "modelButtonRowLayout",
                           "modelButtonRowSpacer", "ModelPrevButton", "ModelNextButton",
                           "ModelStackedWidget")

content = content.replace("\n", "\r\n")
with io.open(PATH, "w", encoding="utf-8", newline="") as f:
    f.write(content)
print("Task 5 script done")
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

page7 = find("page_7")
top = [it.find('widget').get('name') for it in page7.find('layout').findall('item')]
assert top == ["groupBox_7", "groupBox_40"], top

fam7 = find("groupBox_7")
assert [it.find('widget').get('name') for it in fam7.find('layout').findall('item')] == ["groupBox_33", "groupBox_30", "groupBox_31", "groupBox_32"]

fam8 = find("groupBox_8")
assert [it.find('widget').get('name') for it in fam8.find('layout').findall('item')] == ["groupBox_44", "groupBox_45", "groupBox_43", "groupBox_39", "groupBox_59"]

tab8 = find("tab_8")
top8 = [(it.find('widget').get('name') if it.find('widget') is not None else it.find('layout').get('name')) for it in tab8.find('layout').findall('item')]
assert top8 == ["ModelStackedWidget", "modelButtonRowLayout"], top8

print("Task 5 structure OK, total names:", len(names))
EOF
```

Expected: 예외 없음, `Task 5 structure OK`.

- [x] **Step 4: 헤드리스 로드 + 리사이즈 확인**

```bash
python3 - <<'EOF'
from PyQt5 import uic
from PyQt5.QtWidgets import QApplication, QDialog
app = QApplication([])
w = QDialog()
uic.loadUi('Ui/untitled.ui', w)
print('loadUi OK')
w.MainTab.setCurrentIndex(3)
w.ModelTabList.setCurrentIndex(2)
w.show()
app.processEvents()
assert w.groupBox_7.y() < w.groupBox_40.y()
assert w.ModelPrevButton.x() < w.ModelNextButton.x()
w.ModelStackedWidget.setCurrentIndex(1)
app.processEvents()
assert w.groupBox_44.y() < w.groupBox_45.y() < w.groupBox_43.y() < w.groupBox_39.y() < w.groupBox_59.y()
w.resize(1300, 1300)
app.processEvents()
print('ModelNextButton x after resize:', w.ModelNextButton.x())
w.close()
EOF
```

Expected: 예외 없음.

- [x] **Step 5: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "$(cat <<'EOF'
refactor: apply Qt layouts to the Model_Hiyori library sub-tab

2 model-family pages (31b/26b_a4b). page_7 (31b) uses a different
shape from every other family in this tab: its VRAM note box
(groupBox_40) lives at the page level rather than inside the family
groupbox, and appears before the family box in the document despite
being visually last - required a page-level reorder in addition to
the usual family-level one.

Co-Authored-By: Claude Sonnet 5 <noreply@anthropic.com>
EOF
)"
```

---

### Task 6: Model_Origin 서브탭 (`tab_15`)

**Files:**
- Modify: `Ui/untitled.ui`

Task 5와 동일 구조, `_Origin` 접미사. 버튼 문서 순서가 [Next, Prev]로 뒤집혀 있어 재배치가 필요하다.

- [x] **Step 1: 스크립트 작성 및 실행**

```python
import io
import sys
sys.path.insert(0, "Ui")
from _rebuild_phase5_helpers import (find_widget_span, wrap_as_item, move_widget_before,
    reorder_children, add_size_policy, strip_geometry_add_sizepolicy_and_layout,
    strip_geometry_add_sizepolicy, open_layout_before_first_child, close_layout_before_end,
    apply_quant_grid, wrap_note_box, wrap_family, insert_before_widget, wrap_button_row)

PATH = "Ui/untitled.ui"
with io.open(PATH, "r", encoding="utf-8", newline="") as f:
    raw = f.read()
content = raw.replace("\r\n", "\n")

# page_14 (31b) has the same page-level note pattern as page_7:
# groupBox_151/label_37 lives on the page, doc-before groupBox_152 despite
# being visually last.
content = apply_quant_grid(content, "groupBox_155", "Model_31b_2_0_Origin", "Model_31b_2_0_OriginGridLayout")
content = apply_quant_grid(content, "groupBox_156", "Model_31b_4_0_Origin", "Model_31b_4_0_OriginGridLayout")
content = apply_quant_grid(content, "groupBox_154", "Model_31b_6_0_Origin", "Model_31b_6_0_OriginGridLayout")
content = apply_quant_grid(content, "groupBox_153", "Model_31b_8_0_Origin", "Model_31b_8_0_OriginGridLayout")
content = wrap_family(content, "groupBox_152", "groupBox_152Layout",
                       ["groupBox_155", "groupBox_156", "groupBox_154", "groupBox_153"])
content = wrap_note_box(content, "groupBox_151", "label_37", "groupBox_151Layout")

content = reorder_children(content, ["groupBox_152", "groupBox_151"])
content = open_layout_before_first_child(content, "page_14", "QVBoxLayout", "page_14Layout")
content = wrap_as_item(content, "groupBox_152")
content = wrap_as_item(content, "groupBox_151")
content = close_layout_before_end(content, "page_14")

# page_15 (26b_a4b) follows the standard pattern.
content = apply_quant_grid(content, "groupBox_160", "Model_26b_a4b_2_0_Origin", "Model_26b_a4b_2_0_OriginGridLayout")
content = apply_quant_grid(content, "groupBox_161", "Model_26b_a4b_4_0_Origin", "Model_26b_a4b_4_0_OriginGridLayout")
content = apply_quant_grid(content, "groupBox_159", "Model_26b_a4b_6_0_Origin", "Model_26b_a4b_6_0_OriginGridLayout")
content = apply_quant_grid(content, "groupBox_158", "Model_26b_a4b_8_0_Origin", "Model_26b_a4b_8_0_OriginGridLayout")
content = wrap_note_box(content, "groupBox_162", "label_38", "groupBox_162Layout")
content = wrap_family(content, "groupBox_157", "groupBox_157Layout",
                       ["groupBox_160", "groupBox_161", "groupBox_159", "groupBox_158", "groupBox_162"])
content = open_layout_before_first_child(content, "page_15", "QVBoxLayout", "page_15Layout")
content = wrap_as_item(content, "groupBox_157")
content = close_layout_before_end(content, "page_15")

# tab_15 top level: doc order [StackedWidget, NextButton, PrevButton] is
# reversed from left-to-right visual order -- reorder before wrapping.
content = reorder_children(content, ["ModelOriginPrevButton", "ModelOriginNextButton"])
content = strip_geometry_add_sizepolicy(content, "ModelOriginStackedWidget", "Expanding", "Expanding")
content = wrap_button_row(content, "tab_15", "modelOriginTabLayout", "modelOriginButtonRowLayout",
                           "modelOriginButtonRowSpacer", "ModelOriginPrevButton", "ModelOriginNextButton",
                           "ModelOriginStackedWidget")

content = content.replace("\n", "\r\n")
with io.open(PATH, "w", encoding="utf-8", newline="") as f:
    f.write(content)
print("Task 6 script done")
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

page14 = find("page_14")
assert [it.find('widget').get('name') for it in page14.find('layout').findall('item')] == ["groupBox_152", "groupBox_151"]

tab15 = find("tab_15")
top15 = [(it.find('widget').get('name') if it.find('widget') is not None else it.find('layout').get('name')) for it in tab15.find('layout').findall('item')]
assert top15 == ["ModelOriginStackedWidget", "modelOriginButtonRowLayout"], top15
row = tab15.find('.//layout[@name="modelOriginButtonRowLayout"]')
row_items = [(it.find('widget').get('name') if it.find('widget') is not None else it.find('spacer').get('name')) for it in row.findall('item')]
assert row_items == ["modelOriginButtonRowSpacer", "ModelOriginPrevButton", "ModelOriginNextButton"], row_items

print("Task 6 structure OK, total names:", len(names))
EOF
```

Expected: 예외 없음, `Task 6 structure OK`.

- [x] **Step 4: 헤드리스 로드 + 리사이즈 확인**

```bash
python3 - <<'EOF'
from PyQt5 import uic
from PyQt5.QtWidgets import QApplication, QDialog
app = QApplication([])
w = QDialog()
uic.loadUi('Ui/untitled.ui', w)
print('loadUi OK')
w.MainTab.setCurrentIndex(3)
w.ModelTabList.setCurrentIndex(3)
w.show()
app.processEvents()
assert w.groupBox_152.y() < w.groupBox_151.y()
assert w.ModelOriginPrevButton.x() < w.ModelOriginNextButton.x()
w.ModelOriginStackedWidget.setCurrentIndex(1)
app.processEvents()
assert w.groupBox_160.y() < w.groupBox_161.y() < w.groupBox_159.y() < w.groupBox_158.y() < w.groupBox_162.y()
w.resize(1300, 1300)
app.processEvents()
print('ModelOriginNextButton x after resize:', w.ModelOriginNextButton.x())
w.close()
EOF
```

Expected: 예외 없음.

- [x] **Step 5: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "$(cat <<'EOF'
refactor: apply Qt layouts to the Model_Origin library sub-tab

Mirrors Model_Hiyori (tab_8) exactly, "_Origin" suffixed widget names.
Both the page_14 note-at-page-level pattern and the reversed Prev/Next
button document order needed the same handling as tab_14 did for the
OldModel side.

Co-Authored-By: Claude Sonnet 5 <noreply@anthropic.com>
EOF
)"
```

---

### Task 7: TTS 서브탭 (`tab_6`)

**Files:**
- Modify: `Ui/untitled.ui`

단일 페이지(`page_8`), family 래퍼 그룹박스 없이 `groupBox_42`가 직접 양자화 그리드 역할을 한다. Prev/Next 버튼 없음(모델이 하나뿐).

- [x] **Step 1: 스크립트 작성 및 실행**

```python
import io
import sys
sys.path.insert(0, "Ui")
from _rebuild_phase5_helpers import (find_widget_span, wrap_as_item, move_widget_before,
    reorder_children, add_size_policy, strip_geometry_add_sizepolicy_and_layout,
    strip_geometry_add_sizepolicy, open_layout_before_first_child, close_layout_before_end,
    apply_quant_grid, wrap_note_box, wrap_family, insert_before_widget, wrap_button_row)

PATH = "Ui/untitled.ui"
with io.open(PATH, "r", encoding="utf-8", newline="") as f:
    raw = f.read()
content = raw.replace("\r\n", "\n")

# TTS (tab_6): a single page (page_8) with no Prev/Next buttons (only one
# model in this sub-tab) and no separate "family" wrapper groupbox --
# groupBox_42 IS the one download-progress quant box directly (TTS1
# prefix), already followed by the note box (groupBox_38/label_5) in
# correct visual order in the document, so no reorder is needed here.
content = apply_quant_grid(content, "groupBox_42", "TTS1", "tts1DownloadGridLayout")
content = wrap_note_box(content, "groupBox_38", "label_5", "groupBox_38Layout")
content = open_layout_before_first_child(content, "page_8", "QVBoxLayout", "page_8Layout")
content = wrap_as_item(content, "groupBox_42")
content = wrap_as_item(content, "groupBox_38")
content = close_layout_before_end(content, "page_8")

# tab_6 top level: Phi4StackedWidget_2 is the only child, no button row.
content = strip_geometry_add_sizepolicy(content, "Phi4StackedWidget_2", "Expanding", "Expanding")
content = open_layout_before_first_child(content, "tab_6", "QVBoxLayout", "ttsLibraryTabLayout")
content = wrap_as_item(content, "Phi4StackedWidget_2")
content = close_layout_before_end(content, "tab_6")

content = content.replace("\n", "\r\n")
with io.open(PATH, "w", encoding="utf-8", newline="") as f:
    f.write(content)
print("Task 7 script done")
```

- [x] **Step 2: XML 유효성 확인**

Run: `python -c "import xml.etree.ElementTree as ET; ET.parse('Ui/untitled.ui'); print('OK')"`
Expected: `OK`.

- [x] **Step 3: title/toolTip 오염 스캔 + 구조 확인 + 전체 objectName 중복 최종 확인**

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

page8 = find("page_8")
assert [it.find('widget').get('name') for it in page8.find('layout').findall('item')] == ["groupBox_42", "groupBox_38"]

tab6 = find("tab_6")
assert [it.find('widget').get('name') for it in tab6.find('layout').findall('item')] == ["Phi4StackedWidget_2"]

print("Task 7 structure OK, total names:", len(names))
EOF
```

Expected: 예외 없음, `Task 7 structure OK`.

- [x] **Step 4: 헤드리스 로드 + 전체 6개 서브탭 순회 + 리사이즈 확인**

```bash
python3 - <<'EOF'
from PyQt5 import uic
from PyQt5.QtWidgets import QApplication, QDialog
app = QApplication([])
w = QDialog()
uic.loadUi('Ui/untitled.ui', w)
print('loadUi OK')
w.MainTab.setCurrentIndex(3)
w.show()
app.processEvents()

assert w.groupBox_54.y() < w.groupBox_2.y()
assert w.EmotionLocationTextBrowser.x() < w.EmotionModelTextBrowser.x()

for i in range(6):
    w.ModelTabList.setCurrentIndex(i)
    app.processEvents()
    print(f"sub-tab {i} OK, title={w.ModelTabList.tabText(i)}")

w.ModelTabList.setCurrentIndex(4)
app.processEvents()
assert w.groupBox_42.y() < w.groupBox_38.y()

w.resize(1400, 1400)
app.processEvents()
w.resize(1000, 1000)
app.processEvents()
w.close()
print("ALL LIBRARY TAB CHECKS PASSED")
EOF
```

Expected: 예외 없음, `ALL LIBRARY TAB CHECKS PASSED`.

- [x] **Step 5: 임시 헬퍼 파일 삭제**

```bash
rm Ui/_rebuild_phase5_helpers.py
```

- [x] **Step 6: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "$(cat <<'EOF'
refactor: apply Qt layouts to the TTS library sub-tab

page_8 has no separate family wrapper groupbox - groupBox_42 IS the
one download-progress quantization grid directly (TTS1 prefix),
already followed by its note box in correct document order. No
Prev/Next buttons needed (only one model in this sub-tab). This
completes layout conversion for all 6 ModelTabList sub-tabs.

Co-Authored-By: Claude Sonnet 5 <noreply@anthropic.com>
EOF
)"
```

---

### Task 8: 수동 검증

**Files:** 없음 (실행 검증만)

- [x] **Step 1: pytest 회귀 확인**

Run: `python -m pytest tests/ -q`
Expected: 기존 43개 테스트 모두 통과.

- [x] **Step 2: 애플리케이션 실행**

Run: `python ui_main.py`
Expected: 예외 없이 창이 열린다.

- [x] **Step 3: 라이브러리 탭 전환 및 시각 확인**

"라이브러리" 탭을 클릭한다.
Expected: "감정분석 모델 찾기" 영역이 위, "모델 다운로드" 영역이 아래에 정상적으로 보인다.

- [x] **Step 4: 6개 서브탭 전부 순회**

OldModel_Hiyori → OldModel_Origin → Model_Hiyori → Model_Origin → TTS → Etc 순서로 클릭한다.
Expected: 각 서브탭에서 다운로드 진행률 그룹박스(진행바/버튼/라벨)가 이전과 시각적으로 동일하게 보이고, 양자화 순서가 2.0→4.0→6.0→8.0으로 위에서 아래로 나열된다.

- [x] **Step 5: 이전/다음 버튼 확인**

OldModel_Hiyori에서 "다음"을 4번 눌러 5개 모델 페이지(27b→12b→4b→1b→270m)를 순회하고, "이전"으로 되돌아온다. OldModel_Origin/Model_Hiyori/Model_Origin에서도 동일하게 확인한다.

- [x] **Step 6: 창 리사이즈 확인**

창을 크게/작게 조절한다.
Expected: 다운로드 진행바가 가로로 늘어나고, 버튼들은 각 행의 오른쪽에 고정된 채로 유지된다. 라벨/버튼 높이는 리사이즈와 무관하게 고정 유지된다.

- [x] **Step 7: 다른 탭 회귀 확인**

`모니터링`, `LLM`, `TTS`(최상위 탭) 탭으로 전환해본다.
Expected: 예외 없이 전환되고, 이번 Phase에서 건드리지 않은 탭들은 이전과 동일하게 보인다.

- [x] **Step 8: 애플리케이션 종료**

창을 닫는다.
Expected: 콘솔에 `종료 절차를 시작합니다...` 로그가 찍히고 정상 종료된다.

---

## Self-Review 결과

- **스펙 커버리지**: 스펙의 "작업 순서" 4번 항목(라이브러리 탭)을 다룬다. `ModelTabList`의 6개 서브탭 전부(OldModel_Hiyori/OldModel_Origin/Model_Hiyori/Model_Origin/TTS/Etc)와 최상위 Emotion 모델 찾기 영역을 사전 조사로 전부 파악했다.
- **objectName 보존**: `Ui/controllers.py`에서 참조되는 이름(Prev/Next 버튼, StackedWidget, Emotion 관련, 58개 prefix의 7-위젯 세트)을 각 Task의 objectName 검증 스텝에서 재확인한다.
- **58개 양자화 그룹박스 균일성**: 실제 파일을 파싱해 7개 위젯의 상대좌표가 58개 인스턴스 전부 바이트 단위로 동일함을 사전에 검증했다(불일치 0건). 이에 기반해 `apply_quant_grid()` 하나로 전체를 처리한다.
- **문서 순서 vs 시각 순서**: `tab_2` 최상위(Emotion 찾기 vs 모델 다운로드), 14개 family 그룹박스 전부(양자화 4개 재배치, 2곳은 note 박스까지 문서 중간에 위치), `tab_14`/`tab_15`의 Prev/Next 버튼, `page_7`/`page_14`의 페이지 레벨 note 재배치까지 전부 실제 y좌표를 추출해 확정했다(가정에 의존하지 않음).
- **Phase 3~4 교훈 반영**: `<item stretch>` 미사용, `title`/`toolTip` 보존, 재배치 후 wrap 순서, 그리고 이번 Phase에서 새로 발견한 "이미 `<item>`으로 감싸진 자식을 `<widget\b`만으로 찾으면 잘못된 위치에 삽입되는" 버그를 헬퍼 자체에서 수정하고 self-test로 고정했다.
- **git 안전성**: 저장소 루트가 `C:/Users/USERNAME` 전체라는 점과 git timeout/lock 주의사항을 문서 상단에 명시했다.
- **범위 검증**: 이 플랜의 모든 스크립트(Task 1~7)를 실제 `Ui/untitled.ui` 사본에 순서대로 누적 적용해 XML 유효성, 구조, objectName 중복, 헤드리스 로드/리사이즈까지 전부 통과함을 확인한 뒤 문서화했다.
