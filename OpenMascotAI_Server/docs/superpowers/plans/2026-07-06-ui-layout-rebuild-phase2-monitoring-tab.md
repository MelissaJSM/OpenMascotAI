# UI 레이아웃 재구축 - Phase 2: 모니터링 탭 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `Ui/untitled.ui`의 "모니터링" 탭(`QWidget` `tab`) 내부를 절대좌표에서 Qt 레이아웃으로 재구축한다. Phase 1에서 `MainTab`(탭 위젯 전체)까지는 창 크기에 반응하게 만들었지만, 각 탭 페이지 내부 콘텐츠는 아직 절대좌표라 반응하지 않는다. 이 Phase가 끝나면 모니터링 탭의 LLM/시스템 로그창이 탭 영역 크기에 맞춰 확장/축소된다.

**Architecture:** 모니터링 탭(`tab`)은 `LLMGroupBox`("LLM" 로그)와 `SystemGroupBox`("시스템" 로그) 2개의 그룹박스만 세로로 나열된 단순한 구조다. 각 그룹박스는 `QTextBrowser`(로그 표시)와 그 아래 `QPushButton`(삭제 버튼)을 담고 있다. `tab`에 `QVBoxLayout`을 부여해 두 그룹박스를 감싸고(둘 다 Expanding, 균등 분할), 각 그룹박스에도 자체 `QVBoxLayout`을 부여해 텍스트브라우저(Expanding)와 버튼(가로만 Expanding, 세로는 Fixed)을 감싼다.

**Tech Stack:** PyQt5 5.15 (`uic.loadUi` 런타임 로딩), Qt Designer `.ui` XML.

**참고 문서:**
- 스펙: `docs/superpowers/specs/2026-07-06-ui-layout-rebuild-design.md`
- Phase 1 플랜(선행 작업, 완료됨): `docs/superpowers/plans/2026-07-06-ui-layout-rebuild-phase1-foundation.md`

---

## 중요: git 저장소 범위 주의사항

이 저장소의 git root는 `C:/Users/USERNAME` 전체이며, `Documents/GitHub/Lucia_backup` 밖에 있는 무관한 다른 프로젝트도 같은 저장소에 포함되어 있다. **`git add -A`, `git add .`, `git commit -a` 등 범위가 넓은 명령은 절대 사용하지 않는다.** 항상 `Documents/GitHub/Lucia_backup` 하위의 구체적 파일 경로만 `git add`에 명시한다.

이 작업은 Phase 1과 동일한 브랜치 `ui-layout-rebuild`에서 이어서 진행한다 (탭마다 새 브랜치를 만들지 않는다 — 브랜치 분리는 애초에 무관한 llama-cpp-python-migration 작업과 UI 레이아웃 작업을 분리하기 위한 것이었지, 탭 단위 격리를 위한 것이 아니었다).

- [x] **Step 0: 브랜치 확인**

Run: `git branch --show-current`
Expected: `ui-layout-rebuild`. 아니라면 `git checkout ui-layout-rebuild`로 전환한다.

---

## 실제 파일 구조 (사전 조사 결과)

`Ui/untitled.ui`의 86~203번째 줄이 "모니터링" 탭(`tab`) 전체다 (라인 번호는 Phase 1 커밋 이후 기준이며, 실행 전 반드시 아래 Step 1에서 재확인한다):

```
tab (QWidget, title="모니터링")
├── LLMGroupBox (QGroupBox, title="LLM", geometry 10,10,791,331)
│   ├── LLMTextBrowser (QTextBrowser, geometry 10,20,771,261)
│   └── LLMTextDeleteButton (QPushButton, "삭제", geometry 10,290,771,31)
└── SystemGroupBox (QGroupBox, title="시스템", geometry 10,350,791,331)
    ├── SystemTextBrowser (QTextBrowser, geometry 20,20,771,261)
    └── SystemLogDeleteButton (QPushButton, "삭제", geometry 10,290,771,31)
```

**objectName 보존 필수 (grep으로 확인됨):**
- `ui_main.py:122-123` — `getattr(self, "SystemTextBrowser", None)`, `getattr(self, "LLMTextBrowser", None)`
- `Ui/controllers.py:190-193` — `self.w.LLMTextDeleteButton.clicked.connect(...)`, `self.w.SystemLogDeleteButton.clicked.connect(...)`
- `Ui/controllers.py:483,486` — `self.w.LLMTextBrowser.clear()`, `self.w.SystemTextBrowser.clear()`

`LLMGroupBox`/`SystemGroupBox`는 Python 코드에서 이름으로 참조되지 않는다 (컨테이너 역할만 함).

---

### Task 1: `Ui/untitled.ui` — 모니터링 탭에 Qt 레이아웃 적용

**Files:**
- Modify: `Ui/untitled.ui` (86~203번째 줄 부근, "모니터링" 탭 전체)

- [x] **Step 1: 현재 파일 상태 재확인**

Run: `grep -n "<widget class=\"QWidget\" name=\"tab\">" Ui/untitled.ui`

라인 번호가 86이 아니라면(Phase 1 이후 다른 변경이 있었다면), 아래 각 Step의 old_string은 여전히 텍스트 내용으로 유일하게 매치되므로 라인 번호와 무관하게 적용 가능하다. 단, 다음 명령으로 tab 위젯이 정확히 118줄(86~203)로 닫히는지 재확인한다:

```bash
python3 - <<'EOF'
import re
with open("Ui/untitled.ui", encoding="utf-8") as f:
    lines = f.readlines()
start = next(i for i, l in enumerate(lines, 1) if 'name="tab"' in l and 'QWidget' in l)
depth = 0
for i in range(start, len(lines) + 1):
    line = lines[i-1]
    depth += len(re.findall(r'<widget\b', line)) - len(re.findall(r'</widget>', line))
    if i > start and depth == 0:
        print(f"tab: {start} to {i} ({i - start + 1} lines)")
        break
EOF
```

Expected: `tab: 86 to 203 (118 lines)` (정확한 줄 번호는 다를 수 있으나 118줄이어야 한다). 다르면 아래 Step들을 진행하기 전에 실제 내용을 다시 읽고 old_string을 그에 맞게 조정한다.

- [x] **Step 2: `tab` + `LLMGroupBox` + `LLMTextBrowser` 여는 부분 수정**

다음 블록을 (정확히 이 텍스트를 파일에서 찾는다):

```xml
       <widget class="QWidget" name="tab">
        <property name="enabled">
         <bool>true</bool>
        </property>
        <attribute name="title">
         <string>모니터링</string>
        </attribute>
        <widget class="QGroupBox" name="LLMGroupBox">
         <property name="geometry">
          <rect>
           <x>10</x>
           <y>10</y>
           <width>791</width>
           <height>331</height>
          </rect>
         </property>
         <property name="title">
          <string>LLM</string>
         </property>
         <widget class="QTextBrowser" name="LLMTextBrowser">
          <property name="geometry">
           <rect>
            <x>10</x>
            <y>20</y>
            <width>771</width>
            <height>261</height>
           </rect>
          </property>
```

다음으로 교체한다:

```xml
       <widget class="QWidget" name="tab">
        <property name="enabled">
         <bool>true</bool>
        </property>
        <attribute name="title">
         <string>모니터링</string>
        </attribute>
        <layout class="QVBoxLayout" name="monitoringTabLayout">
         <item>
          <widget class="QGroupBox" name="LLMGroupBox">
           <property name="sizePolicy">
            <sizepolicy hsizetype="Expanding" vsizetype="Expanding">
             <horstretch>0</horstretch>
             <verstretch>0</verstretch>
            </sizepolicy>
           </property>
           <property name="title">
            <string>LLM</string>
           </property>
           <layout class="QVBoxLayout" name="llmGroupBoxLayout">
            <item>
             <widget class="QTextBrowser" name="LLMTextBrowser">
              <property name="sizePolicy">
               <sizepolicy hsizetype="Expanding" vsizetype="Expanding">
                <horstretch>0</horstretch>
                <verstretch>0</verstretch>
               </sizepolicy>
              </property>
```

(이 블록 바로 다음에 원래 있던 `<property name="toolTip">` 이하 `LLMTextBrowser`의 나머지 속성들은 그대로 둔다 — 건드리지 않는다.)

- [x] **Step 3: `LLMTextDeleteButton` ~ `SystemGroupBox`/`SystemTextBrowser` 여는 부분 수정**

다음 블록을 찾는다 (Step 2에서 손대지 않은, `LLMTextBrowser`의 나머지 속성 다음에 이어지는 부분):

```xml
         </widget>
         <widget class="QPushButton" name="LLMTextDeleteButton">
          <property name="geometry">
           <rect>
            <x>10</x>
            <y>290</y>
            <width>771</width>
            <height>31</height>
           </rect>
          </property>
          <property name="toolTip">
           <string>대화 로그를 삭제합니다.</string>
          </property>
          <property name="text">
           <string>삭제</string>
          </property>
         </widget>
        </widget>
        <widget class="QGroupBox" name="SystemGroupBox">
         <property name="geometry">
          <rect>
           <x>10</x>
           <y>350</y>
           <width>791</width>
           <height>331</height>
          </rect>
         </property>
         <property name="title">
          <string>시스템</string>
         </property>
         <widget class="QTextBrowser" name="SystemTextBrowser">
          <property name="geometry">
           <rect>
            <x>20</x>
            <y>20</y>
            <width>771</width>
            <height>261</height>
           </rect>
          </property>
```

다음으로 교체한다:

```xml
         </widget>
            </item>
            <item>
             <widget class="QPushButton" name="LLMTextDeleteButton">
              <property name="sizePolicy">
               <sizepolicy hsizetype="Expanding" vsizetype="Fixed">
                <horstretch>0</horstretch>
                <verstretch>0</verstretch>
               </sizepolicy>
              </property>
              <property name="toolTip">
               <string>대화 로그를 삭제합니다.</string>
              </property>
              <property name="text">
               <string>삭제</string>
              </property>
             </widget>
            </item>
           </layout>
          </widget>
         </item>
         <item>
          <widget class="QGroupBox" name="SystemGroupBox">
           <property name="sizePolicy">
            <sizepolicy hsizetype="Expanding" vsizetype="Expanding">
             <horstretch>0</horstretch>
             <verstretch>0</verstretch>
            </sizepolicy>
           </property>
           <property name="title">
            <string>시스템</string>
           </property>
           <layout class="QVBoxLayout" name="systemGroupBoxLayout">
            <item>
             <widget class="QTextBrowser" name="SystemTextBrowser">
              <property name="sizePolicy">
               <sizepolicy hsizetype="Expanding" vsizetype="Expanding">
                <horstretch>0</horstretch>
                <verstretch>0</verstretch>
               </sizepolicy>
              </property>
```

(이 블록 바로 다음에 원래 있던 `<property name="toolTip">` 이하 `SystemTextBrowser`의 나머지 속성들은 그대로 둔다 — 건드리지 않는다.)

- [x] **Step 4: `SystemLogDeleteButton` ~ 탭 끝까지 닫는 태그 수정**

다음 블록을 찾는다 (Step 3에서 손대지 않은, `SystemTextBrowser`의 나머지 속성 다음에 이어지는, 탭의 마지막 부분):

```xml
         </widget>
         <widget class="QPushButton" name="SystemLogDeleteButton">
          <property name="geometry">
           <rect>
            <x>10</x>
            <y>290</y>
            <width>771</width>
            <height>31</height>
           </rect>
          </property>
          <property name="toolTip">
           <string>시스템 로그를 삭제합니다.</string>
          </property>
          <property name="text">
           <string>삭제</string>
          </property>
         </widget>
        </widget>
       </widget>
```

다음으로 교체한다:

```xml
         </widget>
            </item>
            <item>
             <widget class="QPushButton" name="SystemLogDeleteButton">
              <property name="sizePolicy">
               <sizepolicy hsizetype="Expanding" vsizetype="Fixed">
                <horstretch>0</horstretch>
                <verstretch>0</verstretch>
               </sizepolicy>
              </property>
              <property name="toolTip">
               <string>시스템 로그를 삭제합니다.</string>
              </property>
              <property name="text">
               <string>삭제</string>
              </property>
             </widget>
            </item>
           </layout>
          </widget>
         </item>
        </layout>
       </widget>
```

닫는 태그 순서(안쪽부터 바깥쪽): `SystemLogDeleteButton`(위젯) → `<item>`(그 위젯) → `</layout>`(`systemGroupBoxLayout`) → `</widget>`(`SystemGroupBox`) → `</item>`(그 그룹박스) → `</layout>`(`monitoringTabLayout`) → `</widget>`(`tab`).

**주의: `</widget>` 뒤에 반드시 `</item>`이 하나 더 온다** — 이 탭의 부모인 `MainTab`이 다음 탭(`LLMTab`)을 여는 부분이 이어지므로, 위 교체 이후 파일의 나머지 부분(`<widget class="QWidget" name="LLMTab">`부터)은 전혀 건드리지 않는다.

- [x] **Step 5: XML 유효성 확인**

Run: `python -c "import xml.etree.ElementTree as ET; ET.parse('Ui/untitled.ui'); print('OK')"`
Expected: `OK` 출력, 에러 없음.

- [x] **Step 6: 구조 확인**

Run:
```bash
python3 - <<'EOF'
import xml.etree.ElementTree as ET
tree = ET.parse('Ui/untitled.ui')
root = tree.getroot()
tab = root.find('.//widget[@name="tab"]')
layout = tab.find('layout')
print('monitoringTabLayout items:', len(layout.findall('item')))
for item in layout.findall('item'):
    w = item.find('widget')
    print(' -', w.get('name'), 'sizePolicy:', w.find('property[@name="sizePolicy"]') is not None)
    inner_layout = w.find('layout')
    print('   inner layout:', inner_layout.get('name'))
    for inner_item in inner_layout.findall('item'):
        iw = inner_item.find('widget')
        print('    -', iw.get('name'), 'sizePolicy:', iw.find('property[@name="sizePolicy"]') is not None)
EOF
```

Expected 출력 (순서/이름 정확히 일치):
```
monitoringTabLayout items: 2
 - LLMGroupBox sizePolicy: True
   inner layout: llmGroupBoxLayout
    - LLMTextBrowser sizePolicy: True
    - LLMTextDeleteButton sizePolicy: True
 - SystemGroupBox sizePolicy: True
   inner layout: systemGroupBoxLayout
    - SystemTextBrowser sizePolicy: True
    - SystemLogDeleteButton sizePolicy: True
```

- [x] **Step 7: objectName 및 나머지 탭 무결성 확인**

Run:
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
for n in ('LLMTextBrowser','SystemTextBrowser','LLMTextDeleteButton','SystemLogDeleteButton','LLMGroupBox','SystemGroupBox'):
    print(n, c.get(n))
# 다른 탭 내용이 안 건드려졌는지 스팟 체크
print('LLMTab still present:', root.find('.//widget[@name="LLMTab"]') is not None)
print('LLMGroupBox in LLM settings tab (GpuCheckBox0) still present:', root.find('.//widget[@name="GpuCheckBox0"]') is not None)
EOF
```

Expected: `duplicates: {}`, 위 6개 이름 모두 `1`, `LLMTab still present: True`, `GpuCheckBox0 still present: True`.

- [x] **Step 8: 헤드리스 로드 + 리사이즈 검증**

Run:
```bash
python3 - <<'EOF'
from PyQt5 import uic
from PyQt5.QtWidgets import QApplication, QDialog
app = QApplication([])
w = QDialog()
uic.loadUi('Ui/untitled.ui', w)
w.show()
app.processEvents()
print('initial LLMTextBrowser:', w.LLMTextBrowser.geometry())
print('initial SystemTextBrowser:', w.SystemTextBrowser.geometry())
w.resize(1200, 1200)
app.processEvents()
print('after resize LLMTextBrowser:', w.LLMTextBrowser.geometry())
print('after resize SystemTextBrowser:', w.SystemTextBrowser.geometry())
print('LLMTextDeleteButton height (should stay ~small, not stretch):', w.LLMTextDeleteButton.height())
w.close()
EOF
```

Expected: `resize` 이후 `LLMTextBrowser`/`SystemTextBrowser`의 width/height가 커진다 (창을 키운 만큼). `LLMTextDeleteButton`의 높이는 리사이즈 전후로 거의 변하지 않는다 (Fixed 세로 정책이 적용되어 버튼이 세로로 늘어나지 않음).

- [x] **Step 9: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "$(cat <<'EOF'
refactor: apply Qt layouts to the monitoring tab

The 모니터링 tab's two log panels (LLMGroupBox/SystemGroupBox, each
holding a QTextBrowser + delete button) were absolutely positioned
with no layout, so they didn't resize even after Phase 1 made MainTab
itself responsive. Wraps the tab in monitoringTabLayout (splitting the
two group boxes evenly), and gives each group box its own layout
(llmGroupBoxLayout/systemGroupBoxLayout) with the text browser set to
Expanding and the delete button set to Expanding-width/Fixed-height so
it doesn't stretch tall.

Co-Authored-By: Claude Sonnet 5 <noreply@anthropic.com>
EOF
)"
```

---

### Task 2: 수동 검증

**Files:** 없음 (실행 검증만)

- [x] **Step 1: 애플리케이션 실행 및 모니터링 탭 확인**

Run: `python ui_main.py`
Expected: 예외 없이 창이 열리고, 기본 선택 탭인 "모니터링"에 LLM/시스템 로그창이 이전과 시각적으로 동일하게 보인다.

- [x] **Step 2: 창 리사이즈 확인**

창을 크게/작게 조절한다.
Expected: LLM/시스템 로그창이 창 크기에 맞춰 커지거나 작아진다. 두 그룹박스가 대략 균등하게 세로 공간을 나눠 갖는다 (하나만 과도하게 커지지 않음). 삭제 버튼은 로그창 바로 아래 고정된 높이로 유지된다.

- [x] **Step 3: 다른 탭 회귀 확인**

`LLM`, `TTS`, `라이브러리` 탭으로 전환해본다.
Expected: 예외 없이 전환되고, 이 탭들의 내용은 이번 Phase에서 건드리지 않았으므로 이전과 동일하게 보인다 (아직 절대좌표 상태 그대로).

- [x] **Step 4: 로그 삭제 버튼 동작 확인**

"삭제" 버튼(LLM/시스템 각각)을 클릭한다.
Expected: 콘솔에 `AttributeError`/`RuntimeError` 없이 동작한다 (`Ui/controllers.py`의 `on_llm_delete`/`on_system_delete` 시그널 연결이 정상 유지됨을 의미).

**실제 확인:** 마우스 좌표 시뮬레이션으로 두 "삭제" 버튼을 각각 클릭. 로그 콘솔에 에러 없음, 두 텍스트브라우저가 모두 placeholder 텍스트("대화 로그"/"시스템 로그")로 정상 초기화됨 — 시그널 연결이 레이아웃 변경 이후에도 그대로 유지됨을 확인.

- [x] **Step 5: 애플리케이션 종료**

창을 닫는다.
Expected: 콘솔에 `종료 절차를 시작합니다...` 로그가 찍히고 정상 종료된다.

**실제 검증 방법 (기록):** Windows 데스크톱에서 `python ui_main.py`를 실제로 띄우고, PowerShell로 창을 전면으로 가져와(`AttachThreadInput` + `SetForegroundWindow` 조합 사용 — 단순 `SetForegroundWindow`만으로는 포커스가 안 옮겨지는 경우가 있었음) 스크린샷으로 확인했다.
- 초기 크기(900×900 근처)에서 모니터링 탭 클릭 → LLM/시스템 로그창이 위아래로 균등하게 보임 (Task 1의 헤드리스 검증과 일치).
- 창을 900×1350으로 세로로 크게 늘림 → 두 로그창이 함께 세로로 늘어나며 균등하게 공간을 나눠 가짐, 삭제 버튼은 로그창 바로 아래 고정 높이 유지, 하단 상태/컨트롤 패널은 그대로 하단에 고정. 창 영역만 잘라서 캡처해 확인함.
- `CloseMainWindow()`로 정상 종료, 로그에 `종료 절차를 시작합니다...` 출력 확인.
- **다루지 못한 부분**: Step 3에서 LLM/라이브러리 탭까지는 Task 1(Phase 1) 검증 때 이미 클릭 확인했으나 이번 Phase 2 세션에서 재확인하지는 않았다.

---

## Self-Review 결과

- **스펙 커버리지**: 스펙의 "작업 순서" 2번 항목(모니터링 탭)을 다룬다. LLMGroupBox/SystemGroupBox 두 그룹만 존재하는 단순 구조임을 사전 조사로 확인했다.
- **objectName 보존**: `LLMTextBrowser`, `SystemTextBrowser`, `LLMTextDeleteButton`, `SystemLogDeleteButton` 이름을 그대로 유지했고, 이들이 `ui_main.py`/`Ui/controllers.py`에서 참조되는 지점을 Step 7에서 재확인하도록 명시했다.
- **git 안전성**: 저장소 루트가 `C:/Users/USERNAME` 전체라는 점을 명시하고, 모든 git 명령을 Lucia_backup 하위 구체적 경로로 한정했다.
- **Phase 1 교훈 반영**: "실제 파일을 먼저 확인해야 한다"는 Phase 1의 교훈에 따라, 이 플랜은 이미 실제 `Ui/untitled.ui`의 모니터링 탭 내용을 직접 읽고 작성되었다 (Phase 1의 첫 시도처럼 가정만으로 쓰지 않음). 다만 Step 1에서 실행자가 재확인하도록 안전장치를 남겼다.
