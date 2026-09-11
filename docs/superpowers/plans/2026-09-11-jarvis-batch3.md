# 자비스 3차(확인 기억하기·브라우저 URL·출력 장치) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 스펙 `docs/superpowers/specs/2026-09-11-jarvis-batch3-design.md` 구현.

**Architecture:** 서버는 카탈로그 2개. 클라는 `JarvisConfirmAllow`(순수)·디스패처 확인 생략/기억·패널 3버튼, `BrowserTools`(PowerShell UIA)·`CoreAudio` 장치 목록/기본 장치·`set_audio_output`.

**Tech Stack:** 1·2차와 동일. 공통 명령·커밋 꼬리·`git add` 규칙(명시 파일만) 동일. 브랜치 `feature/jarvis-batch3`.

---

### Task 1: 서버 카탈로그 `get_browser_url`·`set_audio_output`
**Files:** `Core/ai/jarvis_tools.py`, `tests/ai/test_web_tools.py`(95/93 + 계약), `tests/ai/test_jarvis_tools.py`(상한 재측정)
- [ ] 테스트: 개수 95/93; `get_browser_url` category web·safe·params {}; `set_audio_output` category system·safe·`device` 선택(required ()).
- [ ] 구현: web 구역 `open_site` 뒤에 `ToolSpec("get_browser_url", "web", "Get the URL and title of the page open in the active browser (then read_webpage to read it)")`; system 구역 `set_app_volume` 뒤에 `ToolSpec("set_audio_output", "system", "Switch the default speaker/headset output by (partial) device name; empty device lists outputs", {"device": _s("partial name, e.g. 헤드셋, Realtek")})`. 주석 숫자 93/91 → 95/93. 토큰 상한 실측 후 갱신.
- [ ] 커밋.

### Task 2: `JarvisConfirmAllow` + `ConfirmRequest` 필드 + 디스패처
**Files:** `Jarvis/JarvisConfirmAllow.cs`(신규), `Jarvis/IJarvisHost.cs`, `Jarvis/JarvisDispatcher.cs`, `Settings/AppSettings.cs`(`confirmRemember`), tests `JarvisConfirmAllowTests.cs`(신규), `JarvisDispatcherTests.cs`
- [ ] `JarvisConfirmAllow(file)`: `TargetOf(tool, ToolArgs)`(스펙 §2.1 표, 스크립트는 `Hash(Normalize(script))` — 공백 연속 → 1칸·trim·SHA-1 hex 앞 16자), `IsAllowed`, `Add(tool, args, group)`, `Count`, `All`, `Clear`, JSON 저장/로드, 상한 200. `static bool CanRememberGroup(group)` = group ∉ {app_exit, unknown, null}.
- [ ] `ConfirmRequest.CanRemember`·`Remember`.
- [ ] 디스패처: 생성자 `allow = null`; `HandleCore`에서 `ShouldConfirm` true일 때 `_allow?.IsAllowed` → 생략+로그; `CanRemember = settings.confirmRemember && CanRememberGroup(group)`; yes+Remember → `_allow.Add` + 로그. `StepNeedsConfirm`도 allow 반영.
- [ ] 테스트 → 커밋.

### Task 3: 패널 3버튼 + 호스트·탭
**Files:** `JarvisHost/JarvisConfirmPanel.cs`, `JarvisHost/JarvisHost.cs`, `GUI/SettingsUi/JarvisTabController.cs`
- [ ] 패널: `_remember` 버튼(ok 복제, 라벨 "네, 다시 묻지 않기", 폭 1.4배), `Show`에서 `req.CanRemember`에 따라 표시/배치(3버튼: no·yes·remember 가로 배치 / 2버튼: 기존). 클릭 → `_req.Remember = true; Answer(true)`.
- [ ] 호스트: `ConfirmAllow`(DataDir/confirm_allow.json) 보유 → 디스패처 생성자에 전달. 저장소 준비 순서 = 디스패처 생성 전(생성자 인자라 Bind에서 `_dataDir` 계산 뒤 디스패처를 만들도록 순서 조정).
- [ ] 탭: "확인 방식"에 `ToggleRow("확인 패널에 '다시 묻지 않기' 버튼 표시", confirmRemember)`; "기록"에 `Row($"기억한 허용 ({n}건)", "모두 지우기")` — n은 호스트 allow.Count(호스트 접근은 기존 `_log` 주입 방식과 같은 경로로 `JarvisConfirmAllow` 주입). 예문 2개 추가.
- [ ] 컴파일 + 자비스 테스트 → 커밋.

### Task 4: `BrowserTools.get_browser_url`
**Files:** `Jarvis/Tools/BrowserTools.cs`(신규), `Jarvis/Tools/JarvisToolSet.cs`, tests `BrowserToolsTests.cs`
- [ ] 순수 함수: `IsBrowserProcess(name)`, `NormalizeUrl(raw)`, `UiaScript(hwnd)`(PowerShell 문자열), `ParseOutput(stdout)` → 첫 줄 trim.
- [ ] 도구: 포그라운드/첫 브라우저 창 선택 → `PsRunner.Run(UiaScript, 15)` → 정규화 → 출력. 실패 코드 `not_found`.
- [ ] 테스트 → 커밋.

### Task 5: `CoreAudio` 장치 목록·기본 장치 + `set_audio_output`
**Files:** `Jarvis/Tools/Native/CoreAudio.cs`, `Jarvis/Tools/SystemTools.cs`, tests `AudioDeviceMatchTests.cs`
- [ ] CoreAudio: `IMMDeviceCollection`, `IPropertyStore`(+ `PROPVARIANT`/`PROPERTYKEY`), `IPolicyConfig`; `ListRenderDevices()`, `DefaultRenderDeviceId()`, `SetDefaultRenderDevice(id)`(3 role).
- [ ] `AudioDeviceMatch.Pick(IList<string> names, string query, out List<string> candidates)` → index 또는 -1(순수, SystemTools 내 public static class).
- [ ] 도구 `set_audio_output`: 목록/매칭/전환/undo. 실패 시 `not_supported` + 소리 설정 페이지(`ms-settings:sound`) 열기.
- [ ] 테스트 → 커밋.

### Task 6: 검증·스펙 §9·리뷰·병합
- [ ] 서버 pytest 전체, EditMode 전체, 빌드. 스펙 §9 기록. 리뷰 에이전트 → 반영 → main ff.
