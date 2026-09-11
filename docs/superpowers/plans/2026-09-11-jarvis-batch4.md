# 자비스 4차(탭 닫기·앱 이름 유사 매칭·별칭 주입) 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 스펙 `docs/superpowers/specs/2026-09-11-jarvis-batch4-design.md` 구현.

**Architecture:** 순수 `AppNameMatch`(로마자화·자음 뼈대·채점)를 별칭 해석·프로세스 검색·시작 메뉴 검색이 공유한다. 탭 닫기는 `BrowserTools`의 PowerShell UIA 경로 재사용. 브라우저 통째 닫기 방지는 `AppTools.Close`/`WindowTools.close_window`의 가드. 별칭 이름 주입은 루틴 이름 주입과 같은 페이로드·서버 설명 헬퍼.

**Tech Stack:** 이전 단계와 동일. 브랜치 `feature/jarvis-batch4`. 공통 명령·커밋 꼬리·`git add` 명시 파일 규칙 동일.

---

### Task 1: 서버 — `close_browser_tab` 카탈로그 + 설명 주입 일반화
**Files:** `Core/ai/jarvis_tools.py`, `tests/ai/test_web_tools.py`(96/94·계약·주입), `tests/ai/test_jarvis_tools.py`(상한)
- [ ] `_names_from(settings, key)`로 `saved_routine_names` 일반화(`routines`·`app_aliases`·`site_aliases`), `build_tools`에서 routine/launch_app/open_site 설명 끝에 `". Saved: …"`/`". Known: …"`.
- [ ] `ToolSpec("close_browser_tab", "window", "Close one browser tab whose title contains the text (not the whole browser); empty title lists open tabs", {"title": TITLE})`.
- [ ] 테스트·커밋.

### Task 2: `AppNameMatch`(순수) + 테스트
**Files:** `Jarvis/Tools/AppNameMatch.cs`(신규), `Tests/EditMode/Jarvis/AppNameMatchTests.cs`(신규)
- [ ] `Romanize(string)`, `Skeleton(string)`, `Score(query, candidate)`(0/1/2/-1), `Best(query, IEnumerable<string> candidates, out List<string> suggestions)`, `IsAutoPick(score)`.
- [ ] 테스트: 스펙 §3.1 뼈대 쌍·§7 사례.
- [ ] 커밋.

### Task 3: 별칭 표 보강 + 유사 해석 + 프로세스 검색 + 가드
**Files:** `Jarvis/Tools/AppAliases.cs`, `Jarvis/Tools/AppTools.cs`, `Jarvis/Tools/WindowTools.cs`, `Jarvis/Tools/UserAliases.cs`, tests `AppAliasesTests.cs`·`AppToolsTests.cs`(있으면 보강, 없으면 신규)
- [ ] `AppAliases`: 표 보강(§3.4), `ResolveAlias(name, out string matchedKey)`(정확 → 유사 자동 채택, 셸 호스트 제외), `ResolveTarget`가 시작 메뉴 부분 포함 실패 시 `AppTools.StartMenuCandidates()`에 대해 유사 채택.
- [ ] `AppTools`: `StartMenuNames()`(색인 이름 목록), `FindProcesses(name, out bool byTitle, out string picked)` 유사 채택, `Close`에 브라우저 가드(§2.2), `Launch` 결과 문구에 채택 사유·모호 실패.
- [ ] `WindowTools.close_window` 가드.
- [ ] `UserAliases.Names(bool apps)`(앱/사이트 구분: `WebTools.NormalizeUrl` 성공이면 사이트).
- [ ] 테스트·커밋.

### Task 4: `close_browser_tab` + 페이로드 주입
**Files:** `Jarvis/Tools/BrowserTools.cs`, `Jarvis/JarvisProtocol.cs`, `JarvisHost/JarvisHost.cs`, `Server/ServerClient.cs`, tests `BrowserToolsTests.cs`, `JarvisToolSetTests.cs`(94)
- [ ] `TabScript(hwnd, title)`·`ParseTabOutput` + 도구. 페이로드 `app_aliases`/`site_aliases`(호스트 `AliasNames`).
- [ ] 테스트·커밋.

### Task 5: 검증·스펙 §9·리뷰·병합
- [ ] 서버 전체·EditMode 전체·빌드 → 리뷰 에이전트 → 반영 → main ff.
