# UI 레이아웃 재구축 - Phase 4: TTS 탭 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `Ui/untitled.ui`의 "TTS" 탭(`QWidget` `tab_27`) 내부를 절대좌표에서 Qt 레이아웃으로 재구축한다. LLM 탭과 구조가 비슷하지만(모델 찾기 영역 + 2페이지 스택위젯 + GPU 그리드 + 샘플러 그리드), 모델 찾기 영역이 GPT/CKPT 2개로 중첩되어 있고, GPU 그리드는 체크박스 대신 라디오버튼을 쓰며, 샘플러 페이지에 불규칙한 그리드와 라디오버튼 쌍을 담은 네이티브 컨테이너 위젯이 여러 개 있어 LLM 탭보다 더 복잡하다.

**⚠️ Phase 3 완료 후 실사용 중 발견된 교훈 두 가지를 이 Phase 전체에 걸쳐 반드시 적용한다:**
1. **`<item stretch="N">`은 유효한 Qt Designer XML이 아니다.** `PyQt5.uic`는 조용히 무시하지만 Qt Designer 등 엄격한 파서는 거부한다. 이 Phase에서는 아이템 stretch를 전혀 쓰지 않는다.
2. **위젯에 `sizePolicy`를 주면서 `geometry`를 제거하려면, 그 위젯이 실제로 부모의 `<layout>` 안 `<item>`으로 들어가 있어야 한다.** 부모가 레이아웃이 없는데 자식의 geometry만 지우면(sizePolicy만 남기면) Qt가 그 자식의 크기를 sizeHint로만 판단해 찌그러들거나 (0,0)으로 붕괴한다 (Phase 3에서 `LLMFindGroupBox`/`LLMLocationGroupBox`가 실제로 이렇게 망가졌었다). 이 Phase에서는 **절대좌표로 남겨두는 위젯은 geometry를 그대로 유지**하고, **레이아웃으로 옮기는 위젯은 반드시 실제 부모 레이아웃의 `<item>`으로 감싼다** — 이 둘을 섞지 않는다. 애매하면 부모까지 함께 레이아웃으로 옮긴다 (이번 Phase는 그렇게 설계했다 — 절대좌표로 남기는 부분이 거의 없다).

**Architecture:** `tab_27`에 최상위 `QVBoxLayout`을 부여해 [모델 찾기 영역(GPT+CKPT) → 스택위젯 → SQL 불러오기 버튼] 순으로 배치한다. 모델 찾기 영역의 외곽 그룹박스(`LLMFindGroupBox_5`)에도 실제 `QVBoxLayout`을 부여해 GPT/CKPT 찾기 서브 그룹박스 2개를 담는다(LLM 탭과 달리 이번엔 껍데기 그룹박스도 완전히 레이아웃 관리한다 — Phase 3의 교훈 반영). 스택위젯의 각 페이지도 LLM 탭과 같은 패턴(그룹박스 Expanding + 오른쪽 정렬 버튼 행)을 따르고, GPU 그리드/샘플러 그리드는 `QGridLayout`으로 변환한다. Yes/No 라디오버튼 쌍을 담은 네이티브 컨테이너 위젯 3개는 문서 순서가 시각 순서와 반대라 재배치가 필요하다.

**Tech Stack:** PyQt5 5.15 (`uic.loadUi` 런타임 로딩), Qt Designer `.ui` XML.

**참고 문서:**
- 스펙: `docs/superpowers/specs/2026-07-06-ui-layout-rebuild-design.md`
- Phase 3 플랜(완료, 이번 Phase의 헬퍼 스크립트/패턴 출처): `docs/superpowers/plans/2026-07-06-ui-layout-rebuild-phase3-llm-tab.md`

---

## 중요: git 저장소 범위 주의사항

이 저장소의 git root는 `C:/Users/USERNAME` 전체이며, `Documents/GitHub/Lucia_backup` 밖에 있는 무관한 다른 프로젝트도 같은 저장소에 포함되어 있다. **`git add -A`, `git add .`, `git commit -a` 등 범위가 넓은 명령은 절대 사용하지 않는다.** 항상 `Documents/GitHub/Lucia_backup` 하위의 구체적 파일 경로만 `git add`에 명시한다. 이 작업은 `ui-layout-rebuild` 브랜치에서 이어서 진행한다.

**git timeout/lock 안내**: `git commit`이 종종 "2분 타임아웃(exit 143)"을 보고하지만 실제로는 커밋이 완료되어 있는 경우가 많다. `git log --oneline -3`으로 먼저 확인한다. `index.lock` 에러가 나면 `tasklist | grep -i git`으로 실행 중인 git 프로세스가 없는지 먼저 확인 후 lock 파일만 지운다.

**모든 스크립트는 컨트롤러(플랜 작성자)가 실제 파일에 대해 먼저 실행해 XML 유효성 + 구조 + 헤드리스 로드/리사이즈까지 검증한 뒤 이 플랜에 반영되었다** — Phase 3에서 스크립트를 실행해보지 않고 손으로 추정한 부분에서 버그가 반복됐던 것을 교훈 삼아, 이번엔 미리 검증된 스크립트만 담았다. 그래도 실행자는 Step마다 assert 결과를 반드시 실제로 확인한다.

- [x] **Step 0: 브랜치 확인**

Run: `git branch --show-current`
Expected: `ui-layout-rebuild`.

---

## 실제 파일 구조 (사전 조사 결과)

`Ui/untitled.ui`에서 TTS 탭(`tab_27`)은 (Phase 3 마지막 커밋 기준) 2423~3923번째 줄, 1501줄에 걸쳐 있다.

```
tab_27 (QWidget)
├── LLMFindGroupBox_5 (10,10,791,151) — 껍데기 그룹박스, 제목 없음
│   ├── LLMFindGroupBox_3 (20,19,741,61) "GPT 모델" — 문서상 먼저 나오는 CKPT보다 시각적으로 위(y=19 < y=85)
│   │   ├── TTSGPTFindButton (20,15,111,31) "찾기"
│   │   └── LLMLocationGroupBox_3 (150,10,581,41) "정보"
│   │       ├── TTSGPTLocationTextBrowser (10,13,361,21)
│   │       └── TTSGPTModelTextBrowser (380,13,191,21)
│   └── LLMFindGroupBox_4 (20,85,741,61) "CKPT 모델" — 문서상 먼저 나오지만 시각적으로 아래(y=85)
│       ├── TTSCKPTFindButton (20,15,111,31) "찾기"
│       └── LLMLocationGroupBox_4 (150,10,581,41) "정보"
│           ├── TTSCKPTLocationTextBrowser (10,13,361,21)
│           └── TTSCKPTModelTextBrowser (380,13,191,21)
├── TTSstackedWidget (10,160,791,461) currentIndex=0
│   ├── page_3 (일반 설정)
│   │   ├── LLMSettingGroupBox_3 (0,10,791,411)
│   │   │   ├── TTSEnableGroup (230,10,331,51) "TTS 사용 여부"
│   │   │   │   ├── TTSEnableLabel (13,14,111,31)
│   │   │   │   └── CommuLogTimeGroup_2 (138,14,181,31) — native, Yes/No 라디오 2개
│   │   │   │       (문서 순서: TTSEnableNo 먼저, TTSEnableButtonYes 나중 — 시각 순서는 반대(Yes가 x=20, No가 x=110))
│   │   │   ├── groupBox_60 (20,60,751,71) "언어"
│   │   │   │   ├── LanguageLabel (10,20,201,31)
│   │   │   │   └── LanguageComboBox (270,20,461,31)
│   │   │   └── GPUGroupBox_3 (20,140,751,251) "GPU"
│   │   │       └── TTSGpuGroupBox (20,18,711,211) "gpu 선택" — 5열 GPU 그리드, 아래 표 참조
│   │   └── TTSAdvancedButton (640,430,121,31) "고급 설정 >>"
│   └── page_4 (고급 설정/샘플러)
│       ├── LLMOutputInGroupBox_5 (20,10,751,221) — TextSplitMethod/BatchSize/ParallelInfer/SplitBucket/Seed
│       ├── LLMOutputInGroupBox_7 (20,240,751,181) — TopK/TopP/Temperature/RepetitionPenalty/SpeedFactor
│       └── TTSGeneralButton (640,430,121,31) "<< 일반 설정"
└── LoadCommandButtonTTS (80,638,631,51) "SQL 서버에서 불러오기"
```

**objectName 보존 필수 (grep으로 확인됨, `Ui/controllers.py` 발췌):**
```
self.w.TTSAdvancedButton.clicked.connect(self.on_tts_advanced)
self.w.TTSGeneralButton.clicked.connect(self.on_tts_general)
self._shift(self.w.TTSstackedWidget, +1, "TTS")  # on_tts_advanced/general
self.w.LoadCommandButtonTTS.clicked.connect(...)
self.w.TTSGPTFindButton.clicked.connect(...)
self.w.TTSCKPTFindButton.clicked.connect(...)
self.w.TTSEnableButtonYes.toggled.connect(self.on_tts_enable_toggled)
getattr(self.w, f"TTSGpuImage{i}", None)      # i = 0..4
getattr(self.w, f"TTSradioButton{i}", None)   # i = 0..4
getattr(self.w, f"TTSGpuLabel{i}", None)      # i = 0..4
getattr(self.w, f"TTSPercentLabel{i}", None)  # i = 0..4
self._set_text("TTSGPTLocationTextBrowser", ...); self._set_text("TTSCKPTLocationTextBrowser", ...)
set_spin("LLMTemperatureSpinBox"...) # 주의: 이건 LLM 탭 것! TTS 탭엔 별도로 TemperatureSpinBox(접두어 없음) 존재
set_combo("TextSplitMethodComboBox", ...); set_spin("BatchSizeSpinBox", ...)
set_radio(("ParallelInferRadioButtonYes","ParallelInferRadioButtonNo"), ...)
set_radio(("SplitBucketRadioButtonYes","SplitBucketRadioButtonNo"), ...)
set_spin("SeedSpinBox", ...); set_spin("TopKSpinBox", ...); set_spin("TopPSpinBox", ...)
set_spin("TemperatureSpinBox", ...); set_spin("RepetitionPenaltySpinBox", ...); set_spin("SpeedFactorSpinBox", ...)
set_combo("LanguageComboBox", ...); set_radio(("TTSEnableButtonYes","TTSEnableNo"), ...)
```
`LLMFindGroupBox_5/_4/_3`, `LLMLocationGroupBox_3/_4`, `LLMSettingGroupBox_3`, `GPUGroupBox_3`, `TTSGpuGroupBox`, `groupBox_60`, `TTSEnableGroup`, `CommuLogTimeGroup_2`, `LLMOutputInGroupBox_5/_7`, `ParallelInferWidget`, `MipMapWidget_4` 등 컨테이너 이름은 Python 코드에서 참조되지 않는다 (컨테이너 역할만 함, grep으로 확인).

**⚠️ 문서 순서 ≠ 시각 순서 (주의, 총 7곳 — 이 Phase 스크립트를 실제 파일에 대해 dry-run하며 추가로 3곳을 더 발견했다):**
1. `LLMFindGroupBox_5` 안에서 `LLMFindGroupBox_4`(CKPT)가 `LLMFindGroupBox_3`(GPT)보다 문서상 먼저 나오지만, 시각적으로는 GPT가 위(y=19), CKPT가 아래(y=85)다.
2. `CommuLogTimeGroup_2` 안에서 `TTSEnableNo`가 `TTSEnableButtonYes`보다 문서상 먼저 나오지만, 시각적으로는 Yes가 왼쪽(x=20), No가 오른쪽(x=110)이다.
3. `ParallelInferWidget` 안에서 `ParallelInferRadioButtonNo`가 `ParallelInferRadioButtonYes`보다 먼저 나오지만, 시각적으로는 Yes가 왼쪽(x=150), No가 오른쪽(x=250)이다.
4. `MipMapWidget_4` 안에서 `SplitBucketRadioButtonNo`가 `SplitBucketRadioButtonYes`보다 먼저 나오지만, 시각적으로는 Yes가 왼쪽(x=150), No가 오른쪽(x=250)이다.
5. `LLMSettingGroupBox_3` 안에서 실제 문서 순서는 `GPUGroupBox_3`, `groupBox_60`, `TTSEnableGroup` 순인데, 시각적으로는 `TTSEnableGroup`(y=10) → `groupBox_60`(y=60) → `GPUGroupBox_3`(y=140) 순으로 정반대다.
6. `TTSEnableGroup` 안에서 `CommuLogTimeGroup_2`가 `TTSEnableLabel`보다 문서상 먼저 나오지만, 시각적으로는 라벨(x=13)이 컨테이너(x=138)보다 왼쪽이다.
7. `groupBox_60` 안에서 `LanguageComboBox`가 `LanguageLabel`보다 문서상 먼저 나오지만, 시각적으로는 라벨(x=10)이 콤보박스(x=270)보다 왼쪽이다.

GPU/샘플러 그리드(`QGridLayout`)는 명시적 row/column이 있으므로 재배치가 필요 없다.

**⚠️ 그룹박스마다 `geometry` 바로 뒤에 `title`(GPU 그리드는 `toolTip`도) 프로퍼티가 있다.** 레이아웃을 여는 문자열 치환에서 `geometry`까지만 잘라내면 `title`이 새로 연 `<layout>` 태그의 자식으로 잘못 들어가고, `uic`가 `'QVBoxLayout' object has no attribute 'setTitle'` 같은 에러로 로드 시점에 실패한다(XML 자체는 well-formed라 `ET.parse`로는 못 잡는다 — 반드시 `uic.loadUi`로 헤드리스 로드까지 해봐야 드러난다). 아래 각 Task 스크립트는 `title`/`toolTip`을 옮기지 않고 그대로 보존하도록 이미 반영되어 있다.

**⚠️ `move_widget_before`는 `<widget>` 태그 자체를 찾아 그 앞에 삽입한다 — 이미 `wrap_as_item`으로 감싸진 위젯을 기준(`before_widget_name`)으로 넘기면, 새 위젯이 그 `<item>` 껍데기 *안쪽*(`<item>`과 `<widget>` 사이)에 삽입되어 중첩/빈 `<item>` 구조가 생긴다.** 두 위젯을 재배치해야 할 때는 항상 **둘 다 아직 `<item>`으로 감싸지 않은 상태에서** `move_widget_before`를 먼저 실행하고, 그 다음에 최종 순서대로 `wrap_as_item`을 적용한다.

---

### Task 1: 공용 헬퍼 스크립트 재작성

**Files:**
- Create (임시, 작업 완료 후 삭제): `Ui/_rebuild_phase4_helpers.py`

Phase 3에서 쓰던 것과 완전히 동일한 헬퍼다 (Phase 3 완료 후 삭제되어 다시 만든다).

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
    """widget_name을 <item {item_attrs}>...</item>으로 감싼다 (제자리에서, 이동 없음).
    주의: item_attrs에 "stretch"는 절대 쓰지 않는다 (유효하지 않은 Qt Designer 속성)."""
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


def add_size_policy(content, name, h, v):
    """name 위젯의 여는 태그 바로 뒤(첫 <property> 앞)에 sizePolicy를 삽입한다."""
    s, e = find_widget_span(content, name)
    widget_text = content[s:e]
    idx = widget_text.index("<property")
    sp = (f'<property name="sizePolicy">\n'
          f'<sizepolicy hsizetype="{h}" vsizetype="{v}">\n'
          f'<horstretch>0</horstretch><verstretch>0</verstretch>\n'
          f'</sizepolicy>\n</property>\n')
    widget_text = widget_text[:idx] + sp + widget_text[idx:]
    return content[:s] + widget_text + content[e:]
```

(`add_size_policy`는 Phase 3에서 각 Task 스크립트마다 로컬 함수로 정의했었는데, 이번엔 반복을 줄이기 위해 헬퍼 모듈에 포함시켰다.)

- [x] **Step 2: 헬퍼 함수 자체 검증**

```bash
cd Ui
python3 - <<'EOF'
from _rebuild_phase4_helpers import find_widget_span, wrap_as_item, move_widget_before, add_size_policy

sample = '''<a><widget class="QLabel" name="X"><widget class="QLabel" name="Y"></widget></widget><widget class="QPushButton" name="Z"><property name="text"><string/></property></widget></a>'''
s, e = find_widget_span(sample, "X")
assert sample[s:e] == '<widget class="QLabel" name="X"><widget class="QLabel" name="Y"></widget></widget>', sample[s:e]

wrapped = wrap_as_item(sample, "Z", 'row="0" column="1"')
assert '<item row="0" column="1">' in wrapped

moved = move_widget_before(sample, "Z", "X")
assert moved.index('name="Z"') < moved.index('name="X"')

sp_added = add_size_policy(sample, "Z", "Fixed", "Fixed")
assert '<sizepolicy hsizetype="Fixed" vsizetype="Fixed">' in sp_added

sample2 = '<a><widget class="QWidget" name="ModelSelectGroup" native="true"></widget><widget class="QLabel" name="Q"></widget></a>'
s2, e2 = find_widget_span(sample2, "ModelSelectGroup")
assert sample2[s2:e2] == '<widget class="QWidget" name="ModelSelectGroup" native="true"></widget>', sample2[s2:e2]

print("helper self-test OK")
EOF
cd ..
```

Expected: `helper self-test OK`, 에러 없음.

---

### Task 2: `tab_27` 최상위 구조 + 모델 찾기 영역(GPT/CKPT)

**Files:**
- Modify: `Ui/untitled.ui`

**⚠️ Phase 3 교훈 적용**: `LLMFindGroupBox_5`(껍데기)와 그 자식 `LLMFindGroupBox_3`/`_4`도 전부 실제 레이아웃으로 관리한다 — LLM 탭의 `LLMFindGroupBox`처럼 "sizePolicy만 주고 자식은 절대좌표로 방치"하지 않는다.

- [x] **Step 1: 현재 상태 확인**

Run: `grep -n 'name="tab_27"\|name="LLMFindGroupBox_5"\|name="LoadCommandButtonTTS"\|name="TTSstackedWidget"' Ui/untitled.ui`

문서 순서가 `LLMFindGroupBox_5` → `LoadCommandButtonTTS` → `TTSstackedWidget`인지 확인한다 (LLM 탭과 동일한 문서-순서-불일치 패턴).

- [x] **Step 2: 스크립트 작성 및 실행**

```python
import io
import sys
sys.path.insert(0, "Ui")
from _rebuild_phase4_helpers import find_widget_span, wrap_as_item, move_widget_before, add_size_policy

PATH = "Ui/untitled.ui"
with io.open(PATH, "r", encoding="utf-8", newline="") as f:
    raw = f.read()
content = raw.replace("\r\n", "\n")
close_widget = "</widget>"

# 1) tab_27 최상위: LLMFindGroupBox_5 / TTSstackedWidget / LoadCommandButtonTTS 를
#    이 순서로 담는 QVBoxLayout(ttsTabLayout). 문서 순서가 시각 순서와 다르므로
#    LoadCommandButtonTTS를 TTSstackedWidget 뒤로 옮긴다 (Phase 3 Task 2와 동일 패턴).
_, end_stacked = find_widget_span(content, "TTSstackedWidget")
s_btn, e_btn = find_widget_span(content, "LoadCommandButtonTTS")
btn_text = content[s_btn:e_btn]
content = content[:s_btn] + content[e_btn:]
_, end_stacked = find_widget_span(content, "TTSstackedWidget")
content = content[:end_stacked] + "\n" + btn_text + content[end_stacked:]

content = wrap_as_item(content, "LoadCommandButtonTTS")
content = wrap_as_item(content, "TTSstackedWidget")

old_lfgb5 = '''<widget class="QGroupBox" name="LLMFindGroupBox_5">
         <property name="geometry">
          <rect>
           <x>10</x>
           <y>10</y>
           <width>791</width>
           <height>151</height>
          </rect>
         </property>
         <property name="title">
          <string>TTS 모델</string>
         </property>'''
new_lfgb5 = '''<widget class="QGroupBox" name="LLMFindGroupBox_5">
         <property name="sizePolicy">
          <sizepolicy hsizetype="Expanding" vsizetype="Fixed">
           <horstretch>0</horstretch>
           <verstretch>0</verstretch>
          </sizepolicy>
         </property>
         <property name="title">
          <string>TTS 모델</string>
         </property>
         <layout class="QVBoxLayout" name="ttsFindGroupBoxLayout">'''
assert content.count(old_lfgb5) == 1, content.count(old_lfgb5)
content = content.replace(old_lfgb5, new_lfgb5)
content = wrap_as_item(content, "LLMFindGroupBox_5")

old_open = '''<widget class="QWidget" name="tab_27">
        <attribute name="title">
         <string>TTS</string>
        </attribute>'''
new_open = '''<widget class="QWidget" name="tab_27">
        <attribute name="title">
         <string>TTS</string>
        </attribute>
        <layout class="QVBoxLayout" name="ttsTabLayout">'''
assert content.count(old_open) == 1, content.count(old_open)
content = content.replace(old_open, new_open)

start_tab, end_tab = find_widget_span(content, "tab_27")
insert_at = content.rfind(close_widget, start_tab, end_tab)
content = content[:insert_at] + "</layout>\n" + content[insert_at:]

# 2) LLMFindGroupBox_5 안: 시각 순서(GPT 먼저, CKPT 나중)로 재배치 후
#    ttsFindGroupBoxLayout에 담는다.
content = move_widget_before(content, "LLMFindGroupBox_3", "LLMFindGroupBox_4")

old_gpt = '''<widget class="QGroupBox" name="LLMFindGroupBox_3">
          <property name="geometry">
           <rect>
            <x>20</x>
            <y>19</y>
            <width>741</width>
            <height>61</height>
           </rect>
          </property>
          <property name="title">
           <string>TTS(.ckpt)</string>
          </property>'''
new_gpt = '''<widget class="QGroupBox" name="LLMFindGroupBox_3">
          <property name="sizePolicy">
           <sizepolicy hsizetype="Expanding" vsizetype="Fixed">
            <horstretch>0</horstretch>
            <verstretch>0</verstretch>
           </sizepolicy>
          </property>
          <property name="title">
           <string>TTS(.ckpt)</string>
          </property>
          <layout class="QHBoxLayout" name="ttsGptFindRowLayout">'''
assert content.count(old_gpt) == 1, content.count(old_gpt)
content = content.replace(old_gpt, new_gpt)
content = wrap_as_item(content, "TTSGPTFindButton")
content = wrap_as_item(content, "LLMLocationGroupBox_3")
s, e = find_widget_span(content, "LLMFindGroupBox_3")
insert_at = content.rfind(close_widget, s, e)
content = content[:insert_at] + "</layout>\n" + content[insert_at:]
content = wrap_as_item(content, "LLMFindGroupBox_3")

old_ckpt = '''<widget class="QGroupBox" name="LLMFindGroupBox_4">
          <property name="geometry">
           <rect>
            <x>20</x>
            <y>85</y>
            <width>741</width>
            <height>61</height>
           </rect>
          </property>
          <property name="title">
           <string>TTS(.pth)</string>
          </property>'''
new_ckpt = '''<widget class="QGroupBox" name="LLMFindGroupBox_4">
          <property name="sizePolicy">
           <sizepolicy hsizetype="Expanding" vsizetype="Fixed">
            <horstretch>0</horstretch>
            <verstretch>0</verstretch>
           </sizepolicy>
          </property>
          <property name="title">
           <string>TTS(.pth)</string>
          </property>
          <layout class="QHBoxLayout" name="ttsCkptFindRowLayout">'''
assert content.count(old_ckpt) == 1, content.count(old_ckpt)
content = content.replace(old_ckpt, new_ckpt)
content = wrap_as_item(content, "TTSCKPTFindButton")
content = wrap_as_item(content, "LLMLocationGroupBox_4")
s, e = find_widget_span(content, "LLMFindGroupBox_4")
insert_at = content.rfind(close_widget, s, e)
content = content[:insert_at] + "</layout>\n" + content[insert_at:]
content = wrap_as_item(content, "LLMFindGroupBox_4")

s, e = find_widget_span(content, "LLMFindGroupBox_5")
insert_at = content.rfind(close_widget, s, e)
content = content[:insert_at] + "</layout>\n" + content[insert_at:]

# 3) LLMLocationGroupBox_3 / _4 내부: 텍스트브라우저 2개를 QHBoxLayout으로.
for suffix, prefix in (("_3", "GPT"), ("_4", "CKPT")):
    gb_name = f"LLMLocationGroupBox{suffix}"
    old_llg = f'''<widget class="QGroupBox" name="{gb_name}">
           <property name="geometry">
            <rect>
             <x>150</x>
             <y>10</y>
             <width>581</width>
             <height>41</height>
            </rect>
           </property>
           <property name="title">
            <string>정보</string>
           </property>'''
    new_llg = f'''<widget class="QGroupBox" name="{gb_name}">
           <property name="sizePolicy">
            <sizepolicy hsizetype="Expanding" vsizetype="Fixed">
             <horstretch>0</horstretch>
             <verstretch>0</verstretch>
            </sizepolicy>
           </property>
           <property name="title">
            <string>정보</string>
           </property>
           <layout class="QHBoxLayout" name="tts{prefix}LocationLayout">'''
    assert content.count(old_llg) == 1, f"{gb_name}: {content.count(old_llg)}"
    content = content.replace(old_llg, new_llg)
    content = wrap_as_item(content, f"TTS{prefix}LocationTextBrowser")
    content = wrap_as_item(content, f"TTS{prefix}ModelTextBrowser")
    s, e = find_widget_span(content, gb_name)
    insert_at = content.rfind(close_widget, s, e)
    content = content[:insert_at] + "</layout>\n" + content[insert_at:]

content = content.replace("\n", "\r\n")
with io.open(PATH, "w", encoding="utf-8", newline="") as f:
    f.write(content)
print("Task 2 script done")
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

tab = root.find('.//widget[@name="tab_27"]')
layout = tab.find('layout')
assert layout.get('name') == 'ttsTabLayout'
names = [it.find('widget').get('name') for it in layout.findall('item')]
print('ttsTabLayout order:', names)
assert names == ['LLMFindGroupBox_5', 'TTSstackedWidget', 'LoadCommandButtonTTS'], names

fgb5 = root.find('.//widget[@name="LLMFindGroupBox_5"]')
fgb5_layout = fgb5.find('layout')
assert fgb5_layout.get('name') == 'ttsFindGroupBoxLayout'
fgb5_names = [it.find('widget').get('name') for it in fgb5_layout.findall('item')]
print('ttsFindGroupBoxLayout order:', fgb5_names)
assert fgb5_names == ['LLMFindGroupBox_3', 'LLMFindGroupBox_4'], fgb5_names

for suffix, prefix, row_layout in (("_3", "GPT", "ttsGptFindRowLayout"), ("_4", "CKPT", "ttsCkptFindRowLayout")):
    fgb = root.find(f'.//widget[@name="LLMFindGroupBox{suffix}"]')
    row = fgb.find('layout')
    assert row.get('name') == row_layout, (suffix, row.get('name'))
    row_names = [it.find('widget').get('name') for it in row.findall('item')]
    print(f'{row_layout} order:', row_names)
    assert row_names == [f'TTS{prefix}FindButton', f'LLMLocationGroupBox{suffix}'], row_names

    loc = root.find(f'.//widget[@name="LLMLocationGroupBox{suffix}"]')
    loc_layout = loc.find('layout')
    assert loc_layout.get('name') == f'tts{prefix}LocationLayout'
    loc_names = [it.find('widget').get('name') for it in loc_layout.findall('item')]
    print(f'tts{prefix}LocationLayout order:', loc_names)
    assert loc_names == [f'TTS{prefix}LocationTextBrowser', f'TTS{prefix}ModelTextBrowser'], loc_names

print("Task 2 structure OK")
EOF
```

Expected: 모든 리스트가 assert대로 정확히 일치, `Task 2 structure OK`.

- [x] **Step 5: objectName 무결성 확인**

```bash
python3 - <<'EOF'
import xml.etree.ElementTree as ET
from collections import Counter
tree = ET.parse('Ui/untitled.ui')
root = tree.getroot()
names = [el.get('name') for tag in ('widget','layout','spacer','action') for el in root.iter(tag) if el.get('name')]
c = Counter(names)
assert {k: v for k, v in c.items() if v > 1} == {}
for n in ('TTSGPTFindButton','TTSCKPTFindButton','TTSGPTLocationTextBrowser','TTSGPTModelTextBrowser',
          'TTSCKPTLocationTextBrowser','TTSCKPTModelTextBrowser','LoadCommandButtonTTS','TTSstackedWidget'):
    assert c.get(n) == 1, (n, c.get(n))
print('total names:', len(names), 'Task 2 objectNames OK')
EOF
```

Expected: `Task 2 objectNames OK`.

- [x] **Step 6: 헤드리스 로드 + 리사이즈 확인**

```bash
python3 - <<'EOF'
from PyQt5 import uic
from PyQt5.QtWidgets import QApplication, QDialog
app = QApplication([])
w = QDialog()
uic.loadUi('Ui/untitled.ui', w)
print('loadUi OK')
w.MainTab.setCurrentIndex(2)  # TTS 탭
w.show()
app.processEvents()
print('LLMFindGroupBox_5:', w.LLMFindGroupBox_5.geometry())
print('LLMFindGroupBox_3 (GPT, 위):', w.LLMFindGroupBox_3.geometry())
print('LLMFindGroupBox_4 (CKPT, 아래):', w.LLMFindGroupBox_4.geometry())
assert w.LLMFindGroupBox_3.y() < w.LLMFindGroupBox_4.y(), "GPT가 CKPT보다 위에 있어야 한다"
w.resize(1300, 1300)
app.processEvents()
print('after resize LLMFindGroupBox_5:', w.LLMFindGroupBox_5.geometry())
w.close()
EOF
```

Expected: 예외 없음, `loadUi OK`, GPT 그룹박스가 CKPT 그룹박스보다 위에 위치, 리사이즈 후 `LLMFindGroupBox_5` 폭이 커짐.

- [x] **Step 7: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "$(cat <<'EOF'
refactor: apply Qt layouts to the TTS tab's top-level structure

tab_27's top-level children (LLMFindGroupBox_5, TTSstackedWidget,
LoadCommandButtonTTS) and the nested GPT/CKPT model-finder groupboxes
inside LLMFindGroupBox_5 were absolutely positioned, with LLMFindGroupBox_4
(CKPT) appearing before LLMFindGroupBox_3 (GPT) in the document despite
being visually below it. Unlike the LLM tab's LLMFindGroupBox (left
partially absolute), this rebuild gives every level here a real layout
end to end, per the lesson from that tab's later sizing regression.

Co-Authored-By: Claude Sonnet 5 <noreply@anthropic.com>
EOF
)"
```

---

### Task 3: `page_3` 구조 (일반 설정) + `TTSEnableGroup` + `groupBox_60` + `GPUGroupBox_3` 껍데기

**Files:**
- Modify: `Ui/untitled.ui`

이 Task는 `TTSstackedWidget`의 첫 페이지(`page_3`)를 다룬다. `TTSGpuGroupBox`의 GPU 그리드 내부는 Task 4에서 별도로 다룬다 — 여기서는 `GPUGroupBox_3`에 자체 레이아웃만 부여해 `TTSGpuGroupBox`를 감싸고, 내부는 건드리지 않는다.

- [x] **Step 1: 스크립트 작성 및 실행**

```python
import io
import sys
sys.path.insert(0, "Ui")
from _rebuild_phase4_helpers import find_widget_span, wrap_as_item, move_widget_before, add_size_policy

PATH = "Ui/untitled.ui"
with io.open(PATH, "r", encoding="utf-8", newline="") as f:
    raw = f.read()
content = raw.replace("\r\n", "\n")
close_widget = "</widget>"

# 1) "page_3": LLMSettingGroupBox_3(Expanding/Expanding) + TTSAdvancedButton을
#    오른쪽 정렬한 행을 담는 QVBoxLayout(page3Layout).
old_page3 = '''<widget class="QWidget" name="page_3">
          <widget class="QGroupBox" name="LLMSettingGroupBox_3">
           <property name="geometry">
            <rect>
             <x>0</x>
             <y>10</y>
             <width>791</width>
             <height>411</height>
            </rect>
           </property>
           <property name="title">
            <string>TTS 일반 설정</string>
           </property>'''
new_page3 = '''<widget class="QWidget" name="page_3">
          <layout class="QVBoxLayout" name="page3Layout">
           <item>
            <widget class="QGroupBox" name="LLMSettingGroupBox_3">
             <property name="sizePolicy">
              <sizepolicy hsizetype="Expanding" vsizetype="Expanding">
               <horstretch>0</horstretch>
               <verstretch>0</verstretch>
              </sizepolicy>
             </property>
             <property name="title">
              <string>TTS 일반 설정</string>
             </property>'''
assert content.count(old_page3) == 1, content.count(old_page3)
content = content.replace(old_page3, new_page3)

old_between = '''</widget>
          <widget class="QPushButton" name="TTSAdvancedButton">
           <property name="geometry">'''
new_between = '''</widget>
           </item>
           <item>
            <layout class="QHBoxLayout" name="ttsAdvancedButtonRowLayout">
             <item>
              <spacer name="ttsAdvancedButtonSpacer">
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
              <widget class="QPushButton" name="TTSAdvancedButton">
               <property name="geometry">'''
assert content.count(old_between) == 1, content.count(old_between)
content = content.replace(old_between, new_between)

s_page3, e_page3 = find_widget_span(content, "page_3")
insert_at = content.rfind(close_widget, s_page3, e_page3)
content = (content[:insert_at] +
           "</item>\n"
           "</layout>\n"
           "</item>\n"
           "</layout>\n"
           + content[insert_at:])

# 2) LLMSettingGroupBox_3 내부의 실제 문서 순서는 GPUGroupBox_3, groupBox_60,
#    TTSEnableGroup -- 시각 y좌표 순서(TTSEnableGroup y=10, groupBox_60 y=60,
#    GPUGroupBox_3 y=140)와 정반대다. 다른 어떤 편집보다 먼저 재배치한다.
content = move_widget_before(content, "TTSEnableGroup", "GPUGroupBox_3")
content = move_widget_before(content, "groupBox_60", "GPUGroupBox_3")

old_enable = '''<widget class="QGroupBox" name="TTSEnableGroup">
            <property name="geometry">
             <rect>
              <x>230</x>
              <y>10</y>
              <width>331</width>
              <height>51</height>
             </rect>
            </property>
            <property name="title">
             <string>TTS 활성화</string>
            </property>'''
new_enable = '''<layout class="QVBoxLayout" name="ttsSettingGroupBoxLayout">
              <widget class="QGroupBox" name="TTSEnableGroup">
               <property name="sizePolicy">
                <sizepolicy hsizetype="Expanding" vsizetype="Fixed">
                 <horstretch>0</horstretch>
                 <verstretch>0</verstretch>
                </sizepolicy>
               </property>
               <property name="title">
                <string>TTS 활성화</string>
               </property>
               <layout class="QHBoxLayout" name="ttsEnableRowLayout">'''
assert content.count(old_enable) == 1, content.count(old_enable)
content = content.replace(old_enable, new_enable)

# TTSEnableLabel이 CommuLogTimeGroup_2보다 문서에서 뒤에 오는데, 시각적으로는
# 라벨(x=13)이 컨테이너(x=138)보다 왼쪽이다. 다른 편집보다 먼저 재배치한다.
content = move_widget_before(content, "TTSEnableLabel", "CommuLogTimeGroup_2")
content = wrap_as_item(content, "TTSEnableLabel")

# CommuLogTimeGroup_2 자체도 Yes/No 라디오 2개를 담는 QHBoxLayout이 필요하다
# (native 컨테이너라 레이아웃이 없으면 sizePolicy만으로는 붕괴한다).
old_commulog = '''<widget class="QWidget" name="CommuLogTimeGroup_2" native="true">
             <property name="geometry">
              <rect>
               <x>138</x>
               <y>14</y>
               <width>181</width>
               <height>31</height>
              </rect>
             </property>'''
new_commulog = '''<widget class="QWidget" name="CommuLogTimeGroup_2" native="true">
               <property name="sizePolicy">
                <sizepolicy hsizetype="Preferred" vsizetype="Fixed">
                 <horstretch>0</horstretch>
                 <verstretch>0</verstretch>
                </sizepolicy>
               </property>
               <layout class="QHBoxLayout" name="ttsEnableYesNoLayout">'''
assert content.count(old_commulog) == 1, content.count(old_commulog)
content = content.replace(old_commulog, new_commulog)

content = move_widget_before(content, "TTSEnableButtonYes", "TTSEnableNo")
content = add_size_policy(content, "TTSEnableButtonYes", "Minimum", "Fixed")
content = add_size_policy(content, "TTSEnableNo", "Minimum", "Fixed")
content = wrap_as_item(content, "TTSEnableButtonYes")
content = wrap_as_item(content, "TTSEnableNo")
s, e = find_widget_span(content, "CommuLogTimeGroup_2")
insert_at = content.rfind(close_widget, s, e)
content = content[:insert_at] + "</layout>\n" + content[insert_at:]
content = wrap_as_item(content, "CommuLogTimeGroup_2")
s, e = find_widget_span(content, "TTSEnableGroup")
insert_at = content.rfind(close_widget, s, e)
content = content[:insert_at] + "</layout>\n" + content[insert_at:]
content = wrap_as_item(content, "TTSEnableGroup")

# groupBox_60 내부: LanguageLabel + LanguageComboBox를 QHBoxLayout으로.
# LanguageComboBox가 LanguageLabel보다 문서에서 앞에 오는데, 시각적으로는
# 라벨(x=10)이 콤보박스(x=270)보다 왼쪽이다.
old_gb60 = '''<widget class="QGroupBox" name="groupBox_60">
            <property name="geometry">
             <rect>
              <x>20</x>
              <y>60</y>
              <width>751</width>
              <height>71</height>
             </rect>
            </property>
            <property name="title">
             <string>언어 설정</string>
            </property>'''
new_gb60 = '''<widget class="QGroupBox" name="groupBox_60">
            <property name="sizePolicy">
             <sizepolicy hsizetype="Expanding" vsizetype="Fixed">
              <horstretch>0</horstretch>
              <verstretch>0</verstretch>
             </sizepolicy>
            </property>
            <property name="title">
             <string>언어 설정</string>
            </property>
            <layout class="QHBoxLayout" name="ttsLanguageRowLayout">'''
assert content.count(old_gb60) == 1, content.count(old_gb60)
content = content.replace(old_gb60, new_gb60)
content = move_widget_before(content, "LanguageLabel", "LanguageComboBox")
content = wrap_as_item(content, "LanguageLabel")
content = wrap_as_item(content, "LanguageComboBox")
s, e = find_widget_span(content, "groupBox_60")
insert_at = content.rfind(close_widget, s, e)
content = content[:insert_at] + "</layout>\n" + content[insert_at:]
content = wrap_as_item(content, "groupBox_60")

# GPUGroupBox_3: TTSGpuGroupBox만 감싸는 QVBoxLayout (내부는 Task 4에서).
old_gpu3 = '''<widget class="QGroupBox" name="GPUGroupBox_3">
            <property name="geometry">
             <rect>
              <x>20</x>
              <y>140</y>
              <width>751</width>
              <height>251</height>
             </rect>
            </property>
            <property name="title">
             <string>GPU</string>
            </property>'''
new_gpu3 = '''<widget class="QGroupBox" name="GPUGroupBox_3">
            <property name="sizePolicy">
             <sizepolicy hsizetype="Expanding" vsizetype="Expanding">
              <horstretch>0</horstretch>
              <verstretch>0</verstretch>
             </sizepolicy>
            </property>
            <property name="title">
             <string>GPU</string>
            </property>
            <layout class="QVBoxLayout" name="ttsGpuGroupBoxLayout">'''
assert content.count(old_gpu3) == 1, content.count(old_gpu3)
content = content.replace(old_gpu3, new_gpu3)
content = wrap_as_item(content, "TTSGpuGroupBox")
s, e = find_widget_span(content, "GPUGroupBox_3")
insert_at = content.rfind(close_widget, s, e)
content = content[:insert_at] + "</layout>\n" + content[insert_at:]
content = wrap_as_item(content, "GPUGroupBox_3")

# ttsSettingGroupBoxLayout 닫기 (LLMSettingGroupBox_3 닫는 태그 앞).
s, e = find_widget_span(content, "LLMSettingGroupBox_3")
insert_at = content.rfind(close_widget, s, e)
content = content[:insert_at] + "</layout>\n" + content[insert_at:]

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

page3 = root.find('.//widget[@name="page_3"]')
page3_layout = page3.find('layout')
top_names = [(it.find('widget').get('name') if it.find('widget') is not None else it.find('layout').get('name')) for it in page3_layout.findall('item')]
print('page3Layout items:', top_names)
assert top_names == ['LLMSettingGroupBox_3', 'ttsAdvancedButtonRowLayout'], top_names

lsgb = root.find('.//widget[@name="LLMSettingGroupBox_3"]')
mid_names = [it.find('widget').get('name') for it in lsgb.find('layout').findall('item')]
print('ttsSettingGroupBoxLayout items:', mid_names)
assert mid_names == ['TTSEnableGroup', 'groupBox_60', 'GPUGroupBox_3'], mid_names

enable = root.find('.//widget[@name="TTSEnableGroup"]')
enable_names = [it.find('widget').get('name') for it in enable.find('layout').findall('item')]
print('TTSEnableGroup row:', enable_names)
assert enable_names == ['TTSEnableLabel', 'CommuLogTimeGroup_2'], enable_names

commulog = root.find('.//widget[@name="CommuLogTimeGroup_2"]')
yn_names = [it.find('widget').get('name') for it in commulog.find('layout').findall('item')]
print('CommuLogTimeGroup_2 (Yes/No order):', yn_names)
assert yn_names == ['TTSEnableButtonYes', 'TTSEnableNo'], yn_names

lang = root.find('.//widget[@name="groupBox_60"]')
lang_names = [it.find('widget').get('name') for it in lang.find('layout').findall('item')]
print('groupBox_60 row:', lang_names)
assert lang_names == ['LanguageLabel', 'LanguageComboBox'], lang_names

gpu3 = root.find('.//widget[@name="GPUGroupBox_3"]')
gpu3_names = [it.find('widget').get('name') for it in gpu3.find('layout').findall('item')]
assert gpu3_names == ['TTSGpuGroupBox'], gpu3_names

print("Task 3 structure OK")
EOF
```

Expected: 위 리스트들이 assert대로 정확히 일치, `Task 3 structure OK`.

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
print('total names:', len(names), 'no duplicates')
EOF
python3 - <<'EOF'
from PyQt5 import uic
from PyQt5.QtWidgets import QApplication, QDialog
app = QApplication([])
w = QDialog()
uic.loadUi('Ui/untitled.ui', w)
print('loadUi OK')
w.MainTab.setCurrentIndex(2)
w.show()
app.processEvents()
print('TTSEnableGroup:', w.TTSEnableGroup.geometry())
print('TTSEnableButtonYes:', w.TTSEnableButtonYes.geometry())
print('TTSEnableNo:', w.TTSEnableNo.geometry())
assert w.TTSEnableButtonYes.x() < w.TTSEnableNo.x(), "Yes가 No보다 왼쪽에 있어야 한다"
w.resize(1300, 1300)
app.processEvents()
print('GPUGroupBox_3 after resize:', w.GPUGroupBox_3.geometry())
print('TTSAdvancedButton x (should stay right-aligned):', w.TTSAdvancedButton.x())
w.close()
EOF
```

Expected: 예외 없음, Yes가 No보다 왼쪽, 리사이즈 후 `GPUGroupBox_3` 커짐, `TTSAdvancedButton` 오른쪽 정렬 유지.

- [x] **Step 5: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "$(cat <<'EOF'
refactor: apply Qt layouts to the TTS tab's general-settings page

LLMSettingGroupBox_3 and its children (TTSEnableGroup, groupBox_60,
GPUGroupBox_3) were absolutely positioned. TTSEnableGroup's native
CommuLogTimeGroup_2 container (wrapping the enable Yes/No radio pair)
had its Yes/No document order reversed from visual order - reordered
and given its own layout rather than leaving it as an unmanaged
absolute child (the exact class of bug found in the LLM tab's
LLMFindGroupBox). GPUGroupBox_3 only wraps TTSGpuGroupBox here - its
GPU grid internals are Task 4.

Co-Authored-By: Claude Sonnet 5 <noreply@anthropic.com>
EOF
)"
```

---

### Task 4: `TTSGpuGroupBox` — GPU 5열 그리드 (체크박스 대신 라디오버튼)

**Files:**
- Modify: `Ui/untitled.ui`

**그리드 배치표** (row, column — GPU 인덱스 0~4가 그대로 column 0~4). LLM 탭의 GPU 그리드와 달리 스핀박스 행이 없다(4행뿐).

| row | col0 | col1 | col2 | col3 | col4 |
|---|---|---|---|---|---|
| 0 | TTSGpuImage0 | TTSGpuImage1 | TTSGpuImage2 | TTSGpuImage3 | TTSGpuImage4 |
| 1 | TTSGpuLabel0 | TTSGpuLabel1 | TTSGpuLabel2 | TTSGpuLabel3 | TTSGpuLabel4 |
| 2 | TTSradioButton0 | TTSradioButton1 | TTSradioButton2 | TTSradioButton3 | TTSradioButton4 |
| 3 | TTSPercentLabel0 | TTSPercentLabel1 | TTSPercentLabel2 | TTSPercentLabel3 | TTSPercentLabel4 |

- [x] **Step 1: 스크립트 작성 및 실행**

```python
import io
import sys
sys.path.insert(0, "Ui")
from _rebuild_phase4_helpers import find_widget_span, wrap_as_item, add_size_policy

PATH = "Ui/untitled.ui"
with io.open(PATH, "r", encoding="utf-8", newline="") as f:
    raw = f.read()
content = raw.replace("\r\n", "\n")
close_widget = "</widget>"

GRID = [
    ("TTSGpuImage0", 0, 0), ("TTSGpuImage1", 0, 1), ("TTSGpuImage2", 0, 2), ("TTSGpuImage3", 0, 3), ("TTSGpuImage4", 0, 4),
    ("TTSGpuLabel0", 1, 0), ("TTSGpuLabel1", 1, 1), ("TTSGpuLabel2", 1, 2), ("TTSGpuLabel3", 1, 3), ("TTSGpuLabel4", 1, 4),
    ("TTSradioButton0", 2, 0), ("TTSradioButton1", 2, 1), ("TTSradioButton2", 2, 2), ("TTSradioButton3", 2, 3), ("TTSradioButton4", 2, 4),
    ("TTSPercentLabel0", 3, 0), ("TTSPercentLabel1", 3, 1), ("TTSPercentLabel2", 3, 2),
    ("TTSPercentLabel3", 3, 3), ("TTSPercentLabel4", 3, 4),
]

# Phase 3의 GPU 그리드 교훈: 이미지는 Fixed+명시적 크기, 라벨은 Preferred/Fixed,
# 라디오버튼은 Minimum/Fixed (GpuCheckBox와 동일한 관례) - 세로 방향은 전부 Fixed로
# 통일해 그리드의 남는 세로 공간을 누구도 흡수하지 않게 한다(부풀어 오름 방지).
for i in range(5):
    content = add_size_policy(content, f"TTSGpuImage{i}", "Fixed", "Fixed")
    s, e = find_widget_span(content, f"TTSGpuImage{i}")
    widget_text = content[s:e]
    idx = widget_text.index("<property")
    sz = ('<property name="minimumSize"><size><width>61</width><height>61</height></size></property>\n'
          '<property name="maximumSize"><size><width>61</width><height>61</height></size></property>\n')
    widget_text = widget_text[:idx] + sz + widget_text[idx:]
    content = content[:s] + widget_text + content[e:]

    content = add_size_policy(content, f"TTSGpuLabel{i}", "Preferred", "Fixed")
    content = add_size_policy(content, f"TTSradioButton{i}", "Minimum", "Fixed")
    content = add_size_policy(content, f"TTSPercentLabel{i}", "Preferred", "Fixed")

for name, row, col in GRID:
    content = wrap_as_item(content, name, f'row="{row}" column="{col}"')

old_gb = '''<widget class="QGroupBox" name="TTSGpuGroupBox">
             <property name="geometry">
              <rect>
               <x>20</x>
               <y>18</y>
               <width>711</width>
               <height>211</height>
              </rect>
             </property>
             <property name="toolTip">
              <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;GPU 를 선택합니다.&lt;/p&gt;&lt;p&gt;최소 3Gb 의 VRAM 을 사용합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
             </property>
             <property name="title">
              <string>gpu 선택</string>
             </property>'''
new_gb = '''<widget class="QGroupBox" name="TTSGpuGroupBox">
             <property name="sizePolicy">
              <sizepolicy hsizetype="Expanding" vsizetype="Expanding">
               <horstretch>0</horstretch>
               <verstretch>0</verstretch>
              </sizepolicy>
             </property>
             <property name="toolTip">
              <string>&lt;html&gt;&lt;head/&gt;&lt;body&gt;&lt;p&gt;GPU 를 선택합니다.&lt;/p&gt;&lt;p&gt;최소 3Gb 의 VRAM 을 사용합니다.&lt;/p&gt;&lt;/body&gt;&lt;/html&gt;</string>
             </property>
             <property name="title">
              <string>gpu 선택</string>
             </property>
             <layout class="QGridLayout" name="ttsGpuGridLayout">'''
assert content.count(old_gb) == 1, content.count(old_gb)
content = content.replace(old_gb, new_gb)

s_gb, e_gb = find_widget_span(content, "TTSGpuGroupBox")
insert_at = content.rfind(close_widget, s_gb, e_gb)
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
gb = root.find('.//widget[@name="TTSGpuGroupBox"]')
grid = gb.find('layout')
assert grid.get('name') == 'ttsGpuGridLayout'
items = grid.findall('item')
print('ttsGpuGridLayout item count:', len(items))
assert len(items) == 20, len(items)
cells = {}
for it in items:
    w = it.find('widget')
    cells[w.get('name')] = (it.get('row'), it.get('column'))
for i in range(5):
    assert cells[f'TTSGpuImage{i}'] == ('0', str(i))
    assert cells[f'TTSGpuLabel{i}'] == ('1', str(i))
    assert cells[f'TTSradioButton{i}'] == ('2', str(i))
    assert cells[f'TTSPercentLabel{i}'] == ('3', str(i))
print("Task 4 grid structure OK")
EOF
```

Expected: `ttsGpuGridLayout item count: 20`, `Task 4 grid structure OK`.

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
print('total names:', len(names), 'no duplicates')
EOF
python3 - <<'EOF'
from PyQt5 import uic
from PyQt5.QtWidgets import QApplication, QDialog
app = QApplication([])
w = QDialog()
uic.loadUi('Ui/untitled.ui', w)
print('loadUi OK')
w.MainTab.setCurrentIndex(2)
w.show()
app.processEvents()
print('TTSGpuImage0 (natural, should be 61x61):', w.TTSGpuImage0.geometry())
w.resize(1400, 1400)
app.processEvents()
print('TTSGpuImage0 (after resize, still 61x61):', w.TTSGpuImage0.geometry())
print('TTSradioButton0 (should not stretch vertically):', w.TTSradioButton0.geometry())
w.close()
EOF
```

Expected: 예외 없음, `TTSGpuImage0`이 리사이즈 전후 항상 61×61.

- [x] **Step 5: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "$(cat <<'EOF'
refactor: convert the TTS GPU selection grid to a QGridLayout

TTSGpuGroupBox's 19 widgets (5 GPU columns x image/label/radiobutton/
percent-label rows - no VRAM-split spinbox row, unlike the LLM tab's
equivalent grid) were absolutely positioned. Applied the LLM tab's
sizing lesson from the start: images get Fixed/Fixed + explicit 61x61
min/max size, labels/percent-labels get Preferred/Fixed, radio buttons
get Minimum/Fixed - all vertical-Fixed so no row balloons.

Co-Authored-By: Claude Sonnet 5 <noreply@anthropic.com>
EOF
)"
```

---

### Task 5: `page_4` 구조 (고급 설정/샘플러) + 두 그룹박스 그리드

**Files:**
- Modify: `Ui/untitled.ui`

**`LLMOutputInGroupBox_7` 배치표** (4열 그리드 — 0행에 TopK/TopP 두 쌍, 1~3행은 라벨+넓은 스핀박스):

| row | col0 | col1 | col2 | col3 |
|---|---|---|---|---|
| 0 | TopKLabel | TopKSpinBox | TopPLabel | TopPSpinBox |
| 1 | TemperatureLabel | TemperatureSpinBox (colspan=3) | | |
| 2 | RepetitionPenaltyLabel | RepetitionPenaltySpinBox (colspan=3) | | |
| 3 | SpeedFactorLabel | SpeedFactorSpinBox (colspan=3) | | |

**`LLMOutputInGroupBox_5` 배치표** (2열 그리드, 라벨/컨트롤 — `ParallelInferWidget`/`MipMapWidget_4`는 Yes/No 라디오 쌍을 담은 native 컨테이너라 자체 레이아웃이 필요하다, TTSEnableGroup의 `CommuLogTimeGroup_2`와 동일한 문제):

| row | col0 (라벨) | col1 (컨트롤) |
|---|---|---|
| 0 | TextSplitMethodLabel | TextSplitMethodComboBox |
| 1 | BatchSizeLabel | BatchSizeSpinBox |
| 2 | ParallelInferLabel | ParallelInferWidget (Yes/No 라디오, 재배치 필요) |
| 3 | SplitBucketLabel | MipMapWidget_4 (Yes/No 라디오, 재배치 필요) |
| 4 | SeedLabel | SeedSpinBox |

- [x] **Step 1: 스크립트 작성 및 실행**

```python
import io
import sys
sys.path.insert(0, "Ui")
from _rebuild_phase4_helpers import find_widget_span, wrap_as_item, move_widget_before, add_size_policy

PATH = "Ui/untitled.ui"
with io.open(PATH, "r", encoding="utf-8", newline="") as f:
    raw = f.read()
content = raw.replace("\r\n", "\n")
close_widget = "</widget>"

# 1) "page_4": LLMOutputInGroupBox_5 + LLMOutputInGroupBox_7 (원래 y좌표 순서:
#    _5가 10, _7이 240이라 _5가 먼저) + TTSGeneralButton을 오른쪽 정렬한 행을
#    담는 QVBoxLayout(page4Layout).
old_page4 = '''<widget class="QWidget" name="page_4">
          <widget class="QGroupBox" name="LLMOutputInGroupBox_7">
           <property name="geometry">
            <rect>
             <x>20</x>
             <y>240</y>
             <width>751</width>
             <height>181</height>
            </rect>
           </property>
           <property name="title">
            <string>파라미터</string>
           </property>'''
new_page4 = '''<widget class="QWidget" name="page_4">
          <layout class="QVBoxLayout" name="page4Layout">
            <widget class="QGroupBox" name="LLMOutputInGroupBox_7">
             <property name="sizePolicy">
              <sizepolicy hsizetype="Expanding" vsizetype="Expanding">
               <horstretch>0</horstretch>
               <verstretch>0</verstretch>
              </sizepolicy>
             </property>
             <property name="title">
              <string>파라미터</string>
             </property>
             <layout class="QGridLayout" name="ttsTopSamplerGridLayout">'''
assert content.count(old_page4) == 1, content.count(old_page4)
content = content.replace(old_page4, new_page4)

# LLMOutputInGroupBox_7의 4열 그리드 (0행: TopK/TopP 두 쌍, 1~3행: 라벨+넓은 스핀박스).
for name, row, col in (
    ("TopKLabel", 0, 0), ("TopKSpinBox", 0, 1), ("TopPLabel", 0, 2), ("TopPSpinBox", 0, 3),
    ("TemperatureLabel", 1, 0),
    ("RepetitionPenaltyLabel", 2, 0),
    ("SpeedFactorLabel", 3, 0),
):
    if "Label" in name:
        content = add_size_policy(content, name, "Preferred", "Fixed")
    content = wrap_as_item(content, name, f'row="{row}" column="{col}"')
for name, row in (
    ("TemperatureSpinBox", 1), ("RepetitionPenaltySpinBox", 2), ("SpeedFactorSpinBox", 3),
):
    content = add_size_policy(content, name, "Expanding", "Fixed")
    content = wrap_as_item(content, name, f'row="{row}" column="1" colspan="3"')
content = add_size_policy(content, "TopKSpinBox", "Expanding", "Fixed")
content = add_size_policy(content, "TopPSpinBox", "Expanding", "Fixed")

s, e = find_widget_span(content, "LLMOutputInGroupBox_7")
insert_at = content.rfind(close_widget, s, e)
content = content[:insert_at] + "</layout>\n" + content[insert_at:]
# LLMOutputInGroupBox_5 아직 옮기지 않았으므로 wrap_as_item은 나중으로 미룬다:
# move_widget_before는 <widget> 태그 자체를 찾으므로, 여기서 먼저 <item>으로
# 감싸버리면 GroupBox_5가 그 <item> 안쪽(<widget> 태그 바로 앞)에 삽입되어
# 버리는 문제(빈 <item> 껍데기 + 중첩 <item>)가 생긴다.

# LLMOutputInGroupBox_5: ParallelInferWidget / MipMapWidget_4의 Yes/No 라디오를
# 먼저 재배치하고, 각각 자체 QHBoxLayout을 부여한다 (native 컨테이너 - 레이아웃
# 없이 sizePolicy만 주면 Phase 3에서 겪은 것처럼 붕괴한다).
for widget_name, yes_name, no_name in (
    ("ParallelInferWidget", "ParallelInferRadioButtonYes", "ParallelInferRadioButtonNo"),
    ("MipMapWidget_4", "SplitBucketRadioButtonYes", "SplitBucketRadioButtonNo"),
):
    content = move_widget_before(content, yes_name, no_name)
    content = add_size_policy(content, yes_name, "Minimum", "Fixed")
    content = add_size_policy(content, no_name, "Minimum", "Fixed")

old_pinf = '''<widget class="QWidget" name="ParallelInferWidget" native="true">
            <property name="geometry">
             <rect>
              <x>270</x>
              <y>100</y>
              <width>461</width>
              <height>31</height>
             </rect>
            </property>'''
new_pinf = '''<widget class="QWidget" name="ParallelInferWidget" native="true">
            <property name="sizePolicy">
             <sizepolicy hsizetype="Preferred" vsizetype="Fixed">
              <horstretch>0</horstretch>
              <verstretch>0</verstretch>
             </sizepolicy>
            </property>
            <layout class="QHBoxLayout" name="ttsParallelInferYesNoLayout">'''
assert content.count(old_pinf) == 1, content.count(old_pinf)
content = content.replace(old_pinf, new_pinf)
content = wrap_as_item(content, "ParallelInferRadioButtonYes")
content = wrap_as_item(content, "ParallelInferRadioButtonNo")
s, e = find_widget_span(content, "ParallelInferWidget")
insert_at = content.rfind(close_widget, s, e)
content = content[:insert_at] + "</layout>\n" + content[insert_at:]

old_mip = '''<widget class="QWidget" name="MipMapWidget_4" native="true">
            <property name="geometry">
             <rect>
              <x>270</x>
              <y>140</y>
              <width>461</width>
              <height>31</height>
             </rect>
            </property>'''
new_mip = '''<widget class="QWidget" name="MipMapWidget_4" native="true">
            <property name="sizePolicy">
             <sizepolicy hsizetype="Preferred" vsizetype="Fixed">
              <horstretch>0</horstretch>
              <verstretch>0</verstretch>
             </sizepolicy>
            </property>
            <layout class="QHBoxLayout" name="ttsSplitBucketYesNoLayout">'''
assert content.count(old_mip) == 1, content.count(old_mip)
content = content.replace(old_mip, new_mip)
content = wrap_as_item(content, "SplitBucketRadioButtonYes")
content = wrap_as_item(content, "SplitBucketRadioButtonNo")
s, e = find_widget_span(content, "MipMapWidget_4")
insert_at = content.rfind(close_widget, s, e)
content = content[:insert_at] + "</layout>\n" + content[insert_at:]

old_gb5 = '''<widget class="QGroupBox" name="LLMOutputInGroupBox_5">
           <property name="geometry">
            <rect>
             <x>20</x>
             <y>10</y>
             <width>751</width>
             <height>221</height>
            </rect>
           </property>
           <property name="title">
            <string>처리 방식</string>
           </property>'''
new_gb5 = '''<widget class="QGroupBox" name="LLMOutputInGroupBox_5">
           <property name="sizePolicy">
            <sizepolicy hsizetype="Expanding" vsizetype="Expanding">
             <horstretch>0</horstretch>
             <verstretch>0</verstretch>
            </sizepolicy>
           </property>
           <property name="title">
            <string>처리 방식</string>
           </property>
           <layout class="QGridLayout" name="ttsBottomSamplerGridLayout">'''
assert content.count(old_gb5) == 1, content.count(old_gb5)
content = content.replace(old_gb5, new_gb5)

for name, row in (
    ("TextSplitMethodLabel", 0), ("BatchSizeLabel", 1),
    ("ParallelInferLabel", 2), ("SplitBucketLabel", 3), ("SeedLabel", 4),
):
    content = add_size_policy(content, name, "Preferred", "Fixed")
    content = wrap_as_item(content, name, f'row="{row}" column="0"')
content = add_size_policy(content, "TextSplitMethodComboBox", "Expanding", "Fixed")
content = add_size_policy(content, "BatchSizeSpinBox", "Expanding", "Fixed")
content = add_size_policy(content, "SeedSpinBox", "Expanding", "Fixed")
content = wrap_as_item(content, "TextSplitMethodComboBox", 'row="0" column="1"')
content = wrap_as_item(content, "BatchSizeSpinBox", 'row="1" column="1"')
content = wrap_as_item(content, "ParallelInferWidget", 'row="2" column="1"')
content = wrap_as_item(content, "MipMapWidget_4", 'row="3" column="1"')
content = wrap_as_item(content, "SeedSpinBox", 'row="4" column="1"')

s, e = find_widget_span(content, "LLMOutputInGroupBox_5")
insert_at = content.rfind(close_widget, s, e)
content = content[:insert_at] + "</layout>\n" + content[insert_at:]

# LLMOutputInGroupBox_5가 LLMOutputInGroupBox_7보다 시각적으로 위(y=10 < y=240)
# 이므로 문서에서 _7보다 먼저 오도록 옮긴다. 두 위젯 모두 아직 <item>으로
# 감싸지 않은 상태에서 옮긴 뒤(각자 <widget> 태그만 존재), 최종 순서대로
# wrap_as_item을 적용한다 -- 둘 중 하나라도 먼저 <item>으로 감싸버리면
# move_widget_before가 그 <item> 안쪽에 삽입해버려 구조가 깨진다.
content = move_widget_before(content, "LLMOutputInGroupBox_5", "LLMOutputInGroupBox_7")
content = wrap_as_item(content, "LLMOutputInGroupBox_5")
content = wrap_as_item(content, "LLMOutputInGroupBox_7")

# TTSGeneralButton을 오른쪽 정렬한 행으로. 바로 앞의 형제(LLMOutputInGroupBox_7)가
# 이미 wrap_as_item으로 자체 </item>을 갖고 있으므로, 여기서 </item>을 또
# 앞에 써넣으면 중복 닫기 태그가 되어 파싱이 깨진다.
old_general = '''<widget class="QPushButton" name="TTSGeneralButton">
           <property name="geometry">'''
new_general = '''<item>
            <layout class="QHBoxLayout" name="ttsGeneralButtonRowLayout">
             <item>
              <spacer name="ttsGeneralButtonSpacer">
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
              <widget class="QPushButton" name="TTSGeneralButton">
               <property name="geometry">'''
assert content.count(old_general) == 1, content.count(old_general)
content = content.replace(old_general, new_general)

s_page4, e_page4 = find_widget_span(content, "page_4")
insert_at = content.rfind(close_widget, s_page4, e_page4)
content = (content[:insert_at] +
           "</item>\n"
           "</layout>\n"
           "</item>\n"
           "</layout>\n"
           + content[insert_at:])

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

page4 = root.find('.//widget[@name="page_4"]')
page4_layout = page4.find('layout')
top_names = [(it.find('widget').get('name') if it.find('widget') is not None else it.find('layout').get('name')) for it in page4_layout.findall('item')]
print('page4Layout items:', top_names)
assert top_names == ['LLMOutputInGroupBox_5', 'LLMOutputInGroupBox_7', 'ttsGeneralButtonRowLayout'], top_names

gb7 = root.find('.//widget[@name="LLMOutputInGroupBox_7"]')
grid7 = gb7.find('layout')
assert grid7.get('name') == 'ttsTopSamplerGridLayout'
items7 = {it.find('widget').get('name'): (it.get('row'), it.get('column'), it.get('colspan')) for it in grid7.findall('item')}
print('ttsTopSamplerGridLayout:', items7)
assert items7['TopKLabel'] == ('0', '0', None)
assert items7['TopKSpinBox'] == ('0', '1', None)
assert items7['TopPLabel'] == ('0', '2', None)
assert items7['TopPSpinBox'] == ('0', '3', None)
assert items7['TemperatureSpinBox'] == ('1', '1', '3')
assert items7['RepetitionPenaltySpinBox'] == ('2', '1', '3')
assert items7['SpeedFactorSpinBox'] == ('3', '1', '3')

gb5 = root.find('.//widget[@name="LLMOutputInGroupBox_5"]')
grid5 = gb5.find('layout')
assert grid5.get('name') == 'ttsBottomSamplerGridLayout'
items5 = {it.find('widget').get('name'): (it.get('row'), it.get('column')) for it in grid5.findall('item')}
print('ttsBottomSamplerGridLayout:', items5)
assert items5['TextSplitMethodLabel'] == ('0', '0')
assert items5['ParallelInferWidget'] == ('2', '1')
assert items5['MipMapWidget_4'] == ('3', '1')
assert items5['SeedSpinBox'] == ('4', '1')

pinf = root.find('.//widget[@name="ParallelInferWidget"]')
pinf_names = [it.find('widget').get('name') for it in pinf.find('layout').findall('item')]
print('ParallelInferWidget (Yes/No order):', pinf_names)
assert pinf_names == ['ParallelInferRadioButtonYes', 'ParallelInferRadioButtonNo'], pinf_names

mip = root.find('.//widget[@name="MipMapWidget_4"]')
mip_names = [it.find('widget').get('name') for it in mip.find('layout').findall('item')]
print('MipMapWidget_4 (Yes/No order):', mip_names)
assert mip_names == ['SplitBucketRadioButtonYes', 'SplitBucketRadioButtonNo'], mip_names

print("Task 5 structure OK")
EOF
```

Expected: 위 리스트/딕셔너리가 assert대로 정확히 일치, `Task 5 structure OK`.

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
print('total names:', len(names), 'no duplicates')
EOF
python3 - <<'EOF'
from PyQt5 import uic
from PyQt5.QtWidgets import QApplication, QDialog
app = QApplication([])
w = QDialog()
uic.loadUi('Ui/untitled.ui', w)
print('loadUi OK')
w.MainTab.setCurrentIndex(2)
w.show()
app.processEvents()
w.TTSstackedWidget.setCurrentIndex(1)  # page_4로 전환
app.processEvents()
print('ParallelInferRadioButtonYes x:', w.ParallelInferRadioButtonYes.x(), 'No x:', w.ParallelInferRadioButtonNo.x())
assert w.ParallelInferRadioButtonYes.x() < w.ParallelInferRadioButtonNo.x()
print('TopKLabel (natural, should be small height):', w.TopKLabel.geometry())
w.resize(1300, 1300)
app.processEvents()
print('TopKLabel after resize (height should stay small):', w.TopKLabel.geometry())
print('TemperatureSpinBox after resize (width should grow):', w.TemperatureSpinBox.geometry())
print('TTSGeneralButton x (should stay right-aligned):', w.TTSGeneralButton.x())
w.close()
EOF
```

Expected: 예외 없음, Yes가 No보다 왼쪽, 리사이즈 후 라벨 높이는 그대로 스핀박스 폭만 커짐, 버튼 오른쪽 정렬 유지.

- [x] **Step 5: 임시 헬퍼 파일 삭제**

```bash
rm Ui/_rebuild_phase4_helpers.py
```

- [x] **Step 6: 커밋**

```bash
git add Ui/untitled.ui
git commit -m "$(cat <<'EOF'
refactor: apply Qt layouts to the TTS tab's advanced-settings page

LLMOutputInGroupBox_7 (top-k/top-p/temperature/penalties/speed, with
an irregular first row holding two label+spinbox pairs side by side)
and LLMOutputInGroupBox_5 (text-split/batch-size/parallel-infer/
split-bucket/seed) were absolutely positioned. Converted both to
QGridLayout. ParallelInferWidget/MipMapWidget_4 (native containers
holding Yes/No radio pairs, document order reversed from visual order)
got their own layout after reordering, avoiding the LLM tab's
LLMFindGroupBox regression class of bug.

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

- [x] **Step 2: TTS 탭 전환 및 시각 확인**

"TTS" 탭을 클릭한다.
Expected: GPT/CKPT 모델 찾기 영역(GPT가 위, CKPT가 아래), GPU 선택 그리드(라디오버튼), 언어 선택, TTS 사용 여부(Yes/No)가 이전과 시각적으로 동일하게 보인다.

- [x] **Step 3: 고급 설정 페이지 전환 확인**

"고급 설정 >>" 버튼을 클릭한다.
Expected: 예외 없이 샘플러 설정 페이지(top_k/top_p/temperature 등, text_split/batch_size/parallel_infer/split_bucket/seed)로 전환된다. "<< 일반 설정" 버튼으로 복귀 확인.

- [x] **Step 4: 창 리사이즈 확인**

창을 크게 조절한다.
Expected: GPU 그리드/샘플러 영역이 넓어진다. GPU 아이콘은 정사각형 유지(찌그러지지 않음). 버튼들은 오른쪽에 붙어 있다.

- [x] **Step 5: 다른 탭 회귀 확인**

`모니터링`, `LLM`, `라이브러리` 탭으로 전환해본다.
Expected: 예외 없이 전환되고, 이번 Phase에서 건드리지 않은 탭들은 이전과 동일하게 보인다.

- [x] **Step 6: 애플리케이션 종료**

창을 닫는다.
Expected: 콘솔에 `종료 절차를 시작합니다...` 로그가 찍히고 정상 종료된다.

- [x] **Step 7: pytest 확인**

Run: `python -m pytest tests/ -q`
Expected: 기존 43개 테스트 모두 통과.

---

## Self-Review 결과

- **스펙 커버리지**: 스펙의 "작업 순서" 3번 항목(TTS 탭)을 다룬다. `tab_27` 전체(모델 찾기 GPT/CKPT, 스택위젯 2페이지, GPU 그리드, 샘플러 그리드)를 사전 조사로 정확히 파악했다.
- **objectName 보존**: `Ui/controllers.py`에서 참조되는 모든 이름을 각 Task의 objectName 검증 스텝에서 재확인한다.
- **Phase 3 실사용 버그 교훈 반영**: (1) `<item stretch=...>` 속성을 이 Phase에서 전혀 쓰지 않는다. (2) 절대좌표를 유지하는 위젯과 레이아웃으로 옮기는 위젯을 섞지 않는다 — 이번엔 `LLMFindGroupBox_5`/`_3`/`_4`와 native 라디오 컨테이너(`CommuLogTimeGroup_2`, `ParallelInferWidget`, `MipMapWidget_4`) 전부에 실제 내부 레이아웃을 부여해 LLM 탭에서 겪었던 "sizePolicy만 주고 자식은 방치" 문제를 원천 차단했다.
- **문서 순서 vs 시각 순서**: 4곳(GPT/CKPT 순서, TTS 활성화 Yes/No, ParallelInfer Yes/No, SplitBucket Yes/No)을 사전 조사로 확인했고 `move_widget_before`로 처리한다.
- **불규칙 그리드**: `LLMOutputInGroupBox_7`의 0행(2쌍 나란히)을 4열 그리드 + colspan으로 설계했다.
- **git 안전성**: 저장소 루트가 `C:/Users/USERNAME` 전체라는 점과 git timeout/lock 주의사항을 문서 상단에 명시했다.
