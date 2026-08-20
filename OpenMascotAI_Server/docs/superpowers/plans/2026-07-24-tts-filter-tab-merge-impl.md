# TTS/필터 탭 통합 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** TTS/필터 탭 통합("TTS/필터"), 고급 설정 제거, cut5 고정, SQL 불러오기 버튼 1개 통합.

**Architecture:** cut5는 server_config 코드 상수화 + SQL 컬럼 제거(수동 DROP 문서). UI는 FilterTab 내용물을 tab_27로 이동 후 페이지 삭제, page_4/이동버튼 삭제. 통합 버튼은 두 fetch를 순차 적용.

**Tech Stack:** 기존 그대로.

**스펙:** `docs/superpowers/specs/2026-07-24-tts-filter-tab-merge-design.md`

**공통 주의:** git add 상대 경로만, exit 143 시 git log 확인, 브랜치 ui-layout-rebuild, 트레일러 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`. 베이스라인: 241 passed.

---

### Task 1: cut5 고정 — 코어/SQL 레이어

**Files:**
- Modify: `Core/server_config.py` (_apply의 TEXT_SPLIT_METHOD 줄 삭제, 클래스 주석 갱신)
- Modify: `Core/sql_schema.py` (EXPECTED_SCHEMA·INSERT_DEFAULT에서 tts_text_split_method 제거)
- Modify: `Core/sql.py` (fetch_tts_settings/save_command/insert_default에서 제거)
- Create: `docs/sql/2026-07-24-drop-tts-text-split-method.sql`
- Test: `tests/test_server_config.py`, `tests/test_sql_filter.py`, `tests/test_sql_register.py`

- [ ] **Step 1: 테스트 갱신 (실패 상태)**

`tests/test_server_config.py`:
- `test_tts_settings_fields`의 `TEXT_SPLIT_METHOD == "cut5"` assert는 유지.
- `test_tts_settings_loaded_from_config`에서 `"TEXT_SPLIT_METHOD": "cut3"` 입력 후 `== "cut3"` 검증을 **고정 검증으로 교체**:

```python
def test_tts_settings_loaded_from_config(restore_config_after):
    server_config._apply({
        "TTS_MODE": 1, "TTS_LANGUAGE": "ja", "TEXT_SPLIT_METHOD": "cut3",
    })
    assert server_config.TTS.TTS_MODE == 1
    assert server_config.TTS.TTS_LANGUAGE == "ja"
    # 음절 커팅은 cut5 코드 상수 — config 키가 있어도 무시된다
    assert server_config.TTS.TEXT_SPLIT_METHOD == "cut5"
```

`tests/test_sql_register.py`의 `test_expected_schema_covers_all_code_columns`: `required`에서 `"tts_text_split_method"` 제거, `removed` 집합에 추가.

`tests/test_sql_filter.py`의 `test_save_command_excludes_removed_columns`: removed 튜플에 `"tts_text_split_method"` 추가.

- [ ] **Step 2: 실패 확인** — `python -m pytest tests/test_server_config.py tests/test_sql_filter.py tests/test_sql_register.py -v` → 갱신분 FAIL

- [ ] **Step 3: 구현**

(a) `Core/server_config.py`:
- TTS 클래스의 `TEXT_SPLIT_METHOD` 주석을 `# 문장 분할 방식 — cut5 코드 상수 (UI/config 미노출)`로.
- `_apply()`의 `TTS.TEXT_SPLIT_METHOD = data.get("TEXT_SPLIT_METHOD", "cut5")` 줄 삭제.

(b) `Core/sql_schema.py`:
- EXPECTED_SCHEMA에서 `"tts_text_split_method"` 항목 삭제.
- `INSERT_DEFAULT_SERVER_SETTINGS_SQL`에서 `tts_text_split_method,` 컬럼 제거 및 `%s` 1개 감소 (마지막 그룹 `tts_text_split_method, tts_language, filter_use_gpu` → `tts_language, filter_use_gpu`, VALUES 마지막 그룹 `%s, %s, %s` → `%s, %s`).

(c) `Core/sql.py`:
- `fetch_tts_settings` SELECT → `SELECT tts_enable, tts_language FROM serverSettings LIMIT 1;`
- `save_command`: 컬럼 목록·UPDATE 절·values에서 tts_text_split_method 제거 (`server_config.TTS.TEXT_SPLIT_METHOD` values 항목 삭제).
- `insert_default_server_settings`: values에서 `server_config.TTS.TEXT_SPLIT_METHOD` 항목 삭제.
- 구현 후 컬럼=플레이스홀더=값 27개 일치 교차 확인.

(d) `docs/sql/2026-07-24-drop-tts-text-split-method.sql` 신규:

```sql
-- ──────────────────────────────────────────────────────────────────────────────
-- docs/sql/2026-07-24-drop-tts-text-split-method.sql
-- TTS/필터 탭 통합(2026-07-24)에서 음절 커팅이 cut5 코드 상수로 고정되어
-- tts_text_split_method 컬럼이 불필요해짐. 관리자가 직접 실행한다:
--   mysql --force -u <user> -p <database> < 2026-07-24-drop-tts-text-split-method.sql
-- 실행하지 않아도 서버 동작에는 무해하다 (코드가 더 이상 읽거나 쓰지 않음).
-- ──────────────────────────────────────────────────────────────────────────────
ALTER TABLE serverSettings DROP COLUMN tts_text_split_method;
```

- [ ] **Step 4: 통과 확인** — `python -m pytest tests/ -q` → 241 passed (config_binding이 아직 TEXT_SPLIT_METHOD 키를 저장하지만 _apply가 무시하므로 무해 — Task 2에서 제거)

- [ ] **Step 5: 커밋**

```bash
git add Core/server_config.py Core/sql_schema.py Core/sql.py docs/sql/2026-07-24-drop-tts-text-split-method.sql tests/test_server_config.py tests/test_sql_filter.py tests/test_sql_register.py
git commit -m "refactor: 음절 커팅 cut5 코드 상수화 — 설정/SQL에서 제거"
```

---

### Task 2: UI 통합 — 탭 병합 + 고급 제거 + 버튼 통합

**Files:**
- Modify: `Ui/untitled.ui`
- Modify: `Ui/nav_controller.py`
- Modify: `Ui/system_controller.py`
- Modify: `Ui/config_binding.py`
- Test: `tests/test_ui_controllers.py`

- [ ] **Step 1: untitled.ui 수정** (순서대로, 각 단계 후 uic 로드로 중간 검증 권장)

1. `tab_27`의 `<attribute name="title"><string>TTS</string></attribute>` → `TTS/필터`.
2. `page_4` 위젯 전체 삭제 (LLMOutputInGroupBox_5/TextSplitMethodLabel/TextSplitMethodComboBox/LLMOutputInGroupBox_7 잔재/TTSGeneralButton 포함 — 이전 정리로 page_4에는 처리방식 그리드와 TTSGeneralButton 행만 남아 있음).
3. `page_3`에서 `ttsAdvancedButtonRowLayout`(스페이서+TTSAdvancedButton) `<item>` 삭제.
4. `FilterTab`에서 `FilterGpuEnableGroup` 그룹박스 `<item>` 블록을 잘라내어, `tab_27`의 `ttsTabLayout`에서 TTSstackedWidget `<item>` 다음·`LoadCommandButtonTTS` `<item>` 이전 위치에 붙여넣기.
5. `FilterTab` 위젯 전체 삭제 (남은 LoadCommandButtonFilter 포함).

검증:
```powershell
python -c "import sys; from PyQt5.QtWidgets import QApplication, QTabWidget; from PyQt5 import uic; app=QApplication(sys.argv); w=uic.loadUi('Ui/untitled.ui'); assert not hasattr(w,'TTSAdvancedButton') and not hasattr(w,'TTSGeneralButton') and not hasattr(w,'TextSplitMethodComboBox') and not hasattr(w,'FilterTab') and not hasattr(w,'LoadCommandButtonFilter') and not hasattr(w,'page_4'); assert hasattr(w,'FilterGpuEnableYes') and hasattr(w,'FilterGpuEnableNo') and hasattr(w,'LoadCommandButtonTTS') and hasattr(w,'TTSModeGpuButton'); titles=[tw.tabText(i) for tw in w.findChildren(QTabWidget) for i in range(tw.count())]; assert 'TTS/필터' in titles, titles; assert 'TTS' not in titles or True; print('UI OK', [t for t in titles])"
```
Expected: `UI OK [...]` — 타이틀 목록에 'TTS/필터' 존재, 구 '필터' 탭 부재 확인.

- [ ] **Step 2: nav_controller.py**

`_connect_signals()`의 `self.w.TTSAdvancedButton.clicked.connect(...)`/`self.w.TTSGeneralButton.clicked.connect(...)` 2줄 삭제, `on_tts_advanced`/`on_tts_general` 슬롯 2개 삭제.

- [ ] **Step 3: config_binding.py**

- `_apply_llm_tts_ui`에서 `set_combo("TextSplitMethodComboBox", ...)` 줄 삭제 (주석 "활성화/언어만 — ..."로 갱신).
- `save_config` data dict에서 `"TEXT_SPLIT_METHOD": get_combo_text("TextSplitMethodComboBox"),` 삭제.
- `on_command_fetch_tts`를 다음으로 교체 (통합), `on_command_fetch_filter` 삭제:

```python
    def on_command_fetch_tts_filter(self):
        """DB에서 TTS 설정과 필터 설정을 함께 불러옵니다 (TTS/필터 통합 탭 버튼)."""
        self._fetch_and_apply(MySQLManager().fetch_tts_settings, "TTS 설정", self._apply_llm_tts_ui)
        self._fetch_and_apply(MySQLManager().fetch_filter_settings, "필터 설정", self._apply_filter_ui)
```

- [ ] **Step 4: system_controller.py**

- `_connect_buttons()`: `LoadCommandButtonTTS` 연결을 `self.cfg.on_command_fetch_tts_filter`로 변경, `LoadCommandButtonFilter` 연결 블록 삭제.
- `_update_tts_ui_state()` widgets 리스트에서 `"TTSAdvancedButton"`, `"LoadCommandButtonTTS"` 제거 → `["groupBox_60"]`만 남김 (통합 버튼은 필터 설정도 불러오므로 TTS 끄기 상태에서도 활성 유지 — 주석으로 이유 명시).

- [ ] **Step 5: 테스트 갱신**

`tests/test_ui_controllers.py`:
- `TextSplitMethodComboBox`/`on_command_fetch_filter`/`LoadCommandButtonFilter` 참조 전수 grep 후 갱신/삭제.
- 통합 fetch 테스트 추가:

```python
def test_fetch_tts_filter_applies_both(qapp, monkeypatch):
    """통합 버튼: TTS 설정과 필터 설정을 모두 fetch해 각각 반영한다."""
    calls = []

    class FakeDB:
        def fetch_tts_settings(self):
            return {"tts_enable": 2}

        def fetch_filter_settings(self):
            return {"filter_use_gpu": 1}

    monkeypatch.setattr(config_binding, "MySQLManager", lambda: FakeDB())
    fake_self = SimpleNamespace(
        _fetch_and_apply=lambda fetch, name, apply=None: calls.append((name, fetch(), apply)),
    )
    ConfigBinder.on_command_fetch_tts_filter(fake_self)

    assert [c[0] for c in calls] == ["TTS 설정", "필터 설정"]
    assert calls[0][1] == {"tts_enable": 2}
    assert calls[1][1] == {"filter_use_gpu": 1}
```

(fake_self에 `_apply_llm_tts_ui`/`_apply_filter_ui`가 필요하면 SimpleNamespace에 람다로 추가 — 실제 메서드 시그니처에 맞춰 조정.)

- [ ] **Step 6: 통과 확인**

- `python -m pytest tests/ -q` → 전부 PASS (정확한 수 보고)
- Step 1의 UI 로드 검증 재실행 → `UI OK`
- `grep -rn "TTSAdvancedButton\|TTSGeneralButton\|TextSplitMethodComboBox\|on_command_fetch_filter\|LoadCommandButtonFilter\|on_tts_advanced\|on_tts_general\|FilterTab" Ui/ Core/ tests/ --include="*.py"` → 0건 (docs 제외)

- [ ] **Step 7: 커밋**

```bash
git add Ui/untitled.ui Ui/nav_controller.py Ui/system_controller.py Ui/config_binding.py tests/test_ui_controllers.py
git commit -m "feat: TTS/필터 탭 통합 — 고급 설정 제거, SQL 불러오기 버튼 1개화"
```

---

### Task 3: 최종 검증

- [ ] `python -m pytest tests/ -q` 전체 PASS
- [ ] GUI 기동 가능 수준 정적 확인: `python -c "import ast; [ast.parse(open(f, encoding='utf-8').read()) for f in ['Ui/nav_controller.py','Ui/system_controller.py','Ui/config_binding.py']]; print('AST OK')"`
- [ ] UI 로드 검증 스크립트 최종 1회
- [ ] 수동 미결로 기록: GUI 기동 → 통합 탭 육안 확인 + SQL 불러오기 1회 + (선택) `docs/sql/2026-07-24-drop-tts-text-split-method.sql` 실행

## 자체 검토

- 스펙 2장→Task 2 Step 1, 3장→Task 1 + Task 2 Step 3, 4장→Task 2 Step 3-4, 5장→Task 2 Step 2, 7장→각 Step. 커버리지 완전.
- 순서: Task 1 후에도 config_binding이 TEXT_SPLIT_METHOD 키를 저장하지만 _apply가 무시(중간 상태 그린). nav_controller는 UI 삭제와 같은 커밋(Task 2)에서 처리 — 분리 시 GUI 기동이 깨지는 중간 상태가 생기므로 반드시 동일 커밋.
