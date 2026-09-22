# 관리 웹 UI 탭별 설명서 링크 (B안)

- 작성: 2026-09-22
- 상태: 구현 완료(2026-09-22, feature/web-manual-links) — 서버 pytest 2501 passed·web 계약 43·i18n 44·playwright 스모크(ko/en 10탭) OK; 사용자 브라우저 실측 대기
- 배경: 클라이언트에는 설정창 "가이드" 탭이 있어 `docs/manual/<ko|en>/client/guide.md`를 받아 그리지만, 서버 관리 웹 UI에는 설명서로 가는 길이 About 탭의 "사용설명서" 링크(한국어 고정) 하나뿐이다. 서버 관리 패널 문서 9페이지(`docs/manual/<ko|en>/server/*.md`)는 깃북에만 있다.
- 결정(사용자, 2026-09-22): **B안 — 탭마다 "이 탭 설명서" 링크를 두고 브라우저 새 탭으로 깃북 해당 페이지를 연다.** 서버 안에서 마크다운을 직접 렌더하는 A안(클라 방식)은 채택하지 않는다 — 관리 화면은 이미 브라우저 안이라 깃북 페이지 자체가 더 잘 보이고, 렌더러·캐시·파서 제약(코드 펜스·3열·이모지)을 서버에 또 들여올 이유가 없다. 저장소가 비공개라 raw 소스도 쓸 수 없다.

## 1. 범위

- 관리 웹 UI(`OpenMascotAI_Server/Ui/web`)만. 클라이언트·깃북 문서 내용·스크린샷 스크립트는 건드리지 않는다.
- 탭 모듈(`js/tabs/*.js`) 9개는 수정하지 않는다. 링크는 탭 섹션 밖에 하나만 두고 활성 탭에 따라 href를 바꾼다.

## 2. 깃북 URL 규칙

- 사이트: `https://melissa-industry.gitbook.io/openmascotai`, 영어판은 `/en`. 클라이언트 `GuideSource.SiteUrlFor`와 같은 값.
- 페이지: 사이트 + 언어 접두 + `/` + 파일 경로(확장자 없음). 예 `…/openmascotai/server/monitoring`, `…/openmascotai/en/server/monitoring`.
- 근거(2026-09-22 실측): 파일 경로 형식 URL은 깃북이 실제 슬러그로 307 리다이렉트한다(한국어 `undefined-2/monitoring`, 영어 `en/server-control-panel/monitoring`). 한국어 그룹명이 만드는 `undefined-N` 슬러그를 코드에 적지 않아도 되고, 루트 README의 링크 형식과도 같다.
- 언어는 `i18n.js`의 `language()`(`"en"`이면 영어, 그 외 한국어). 언어 토글은 저장 후 `location.reload()`이므로 링크를 따로 갱신할 필요가 없다.

## 3. 탭 → 페이지 매핑

새 모듈 `Ui/web/js/docs.js` 한 곳에 상수로 둔다. 키는 사이드바 `data-tab` 값.

| data-tab | 페이지 | 비고 |
|---|---|---|
| monitoring | server/monitoring | |
| llm | server/llm | API 모드 페이지(`server/api-mode`)는 이 문서 첫 문단의 링크로 이어진다 |
| ttsfilter | server/tts-filter-rag | |
| asr | server/asr | |
| library | server/library | |
| character | server/character | |
| memory | server/memory | |
| sql | server/maintenance | "데이터와 업데이트" |
| update | server/maintenance | |
| about | (없음) | About 탭에는 기존 "사용설명서" 링크가 있다 — 링크를 숨긴다 |

`docs.js` 내보내기:
- `siteUrl(lang)` — 사이트 + (`en`이면 `/en`).
- `pageUrl(tab, lang)` — 매핑이 있으면 `siteUrl(lang) + "/" + page`, 없으면 `null`.
- `install()` — `#docs-link`의 href/표시를 현재 활성 탭으로 맞추고, `oma:tab-shown` 이벤트를 구독해 갱신한다. About 탭의 `#about-manual-link` href도 `siteUrl(language())`로 채운다. main.js는 부팅에서 i18n 표를 올린 직후에 부른다(설정 조회보다 먼저 — 조회가 실패해도 링크는 산다).
- `PAGES` — 테스트가 읽는 매핑 상수(모듈 최상위, `t()` 호출 없음).

## 4. 링크 위치와 모양

- **사이드바 하단 전역 컨트롤 묶음의 맨 위**(`.nav-spacer` 아래, 언어 토글 바로 위)에 `<a id="docs-link" class="docs-link" target="_blank" rel="noopener">이 탭 설명서 ↗</a>` 하나. 처음 구현은 About 버튼 바로 아래(탭 목록 끝)였으나 탭 항목처럼 보여 사용자 요청(2026-09-22)으로 언어 토글 위로 옮겼다.
- 처음 설계는 콘텐츠 우상단 고정이었으나, 각 탭 섹션이 `height:100vh; overflow-y:auto`로 스스로 스크롤하고 첫 카드 머리에 오른쪽 정렬 버튼이 있는 탭이 있어 겹친다. 사이드바는 항상 보이고 언어 토글·설정 적용과 같은 "전역 컨트롤" 자리라 여기에 둔다.
- 스타일은 `.lang-toggle`과 같은 톤(작은 글씨, `--muted`, hover 시 `--text`)의 링크. 새 폰트·아이콘 파일 없음(화살표는 문자 `↗`).
- 매핑이 없는 탭(About)에서는 `hidden` 클래스로 숨긴다.
- 새 브라우저 탭으로 연다(`target="_blank" rel="noopener"`) — About 탭 링크와 같은 방식. pywebview 창에서도 About 링크가 이미 이 방식으로 동작한다.

## 5. i18n

- 화면 문구는 "이 탭 설명서 ↗"(en `Open manual for this tab ↗`)와 `title` 속성 "현재 탭의 설명서를 새 창에서 엽니다"(en `Opens the manual page for the current tab in a new window`). index.html 텍스트 노드·title은 추출기가 키로 모으고 `localizeDom`이 치환하므로 `t()` 호출이 필요 없다.
- `docs.js`는 문구를 만들지 않는다(href만). 한국어 주석은 `// loc-ignore` 불필요(주석은 추출 대상이 아님).
- 절차: `python scripts/i18n/i18n_scan.py sync` → `fill web`으로 en 채우기 → `report` OK → `python -m pytest scripts/i18n`.

## 6. About 탭 링크 보정

- `index.html`의 "사용설명서" `<a>`에 `id="about-manual-link"`를 주고, `docs.js.install()`이 href를 `siteUrl(language())`로 덮어쓴다. 정적 href는 한국어 사이트를 그대로 두어 JS 실패 시에도 링크가 산다.

## 7. 검증

- `tests/manager/test_web_ui_static.py`에 계약 테스트 추가:
  - `docs.js`의 `PAGES` 키 집합 == index.html 사이드바 `data-tab` 집합 − {about}. (탭이 늘면 매핑을 강제한다.)
  - `PAGES` 값이 전부 `docs/manual/ko/server/<이름>.md`와 `en/server/<이름>.md`로 존재하는 파일을 가리킨다.
  - `siteUrl` 상수가 클라이언트 `GuideSource.cs`의 `SiteBase`와 같은 문자열.
  - index.html에 `id="docs-link"`·`id="about-manual-link"`, main.js가 `docs.js`를 import하고 `install()`을 부른다.
  - `test_js_modules_have_balanced_brackets` 목록에 `docs.js` 추가.
- i18n 게이트 44 + 신규 키 번역.
- 실측(사용자): 관리 서버를 띄워 브라우저에서 탭 9개의 링크가 각 깃북 페이지로 열리는지, 영어 전환 뒤 `/en` 경로인지, About 탭에서 링크가 숨는지.

## 8. 범위 밖 / 후속 후보

- 서버 안 마크다운 렌더(A안), 오프라인 캐시.
- 저장소 공개 뒤 클라이언트 가이드 탭이 살아나는 것은 별건(메모리 `guide-tab-raw-source-2026-09-22`).
