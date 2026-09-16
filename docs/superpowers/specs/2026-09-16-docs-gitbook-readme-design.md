# 사용설명서(깃북)·README 전면 개편 설계

- 작성일: 2026-09-16
- 대상: 저장소 전체 — `docs/manual/`(신설), 루트/서버/클라 README, `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/GuideDocument.cs`
- 배경: 프로그램이 ProjectLucia → OpenMascotAI로 전면 개편된 뒤 사용자 문서가 구세대 상태로 남아 있다. 동시에 서버·클라를 합친 **새 공개 저장소**를 만든다(옛 리포 2개는 구버전 박제용으로 보존).

## 0. 요약

사용자 문서를 **깃북 한 사이트**로 모으고, 그 원본을 새 모노레포 안에 두어 Git Sync로 발행한다. README는 사용법을 깃북에 넘기고 개발자 정보만 남긴다. 앱의 가이드 창은 깃북 대신 저장소의 마크다운을 직접 읽는다.

| 항목 | 결정 | 근거 |
|---|---|---|
| 우선순위 | **깃북 → README** | 앱 가이드 창이 원격 문서를 실시간으로 읽어 사용자에게 바로 보인다. README는 깃북의 요약·링크라 뒤가 맞다 |
| 저장소 | 모노레포 신규 `MelissaJSM/OpenMascotAI` | 클라·서버가 같은 버전 문자열을 공유하고 릴리스 피드 경로가 코드에 상수로 박혀 있다 |
| 깃북 구성 | **한 사이트, 스페이스 2개**(ko·en) + Variant 언어 전환 | 사용자가 서버·클라를 둘 다 설치해야 해서 설치 안내가 갈리면 안 된다. Git Sync는 스페이스당 폴더 하나 |
| 문서 범위 | 사용자 + **운영·튜닝** | 서버는 사용자가 직접 설정을 만지는 제품이라 모델·VRAM·API 모드 안내가 없으면 문의로 돌아온다 |
| 개발자 문서 | 깃북 제외, 저장소 `docs/`에 유지 | 코드 변경 때마다 낡는 내용이라 사용자 문서와 수명이 다르다 |
| 문서 관리 | 저장소 `docs/manual/` + 깃북 Git Sync | 문서 수정이 커밋으로 남고 코드와 같이 리뷰된다 |
| 클라 매뉴얼 형태 | **장문 단일 페이지** `client/guide.md` | 앱 가이드 창이 페이지 하나의 마크다운만 가져온다. 한 벌만 유지해 어긋남을 없앤다 |
| 언어 | 한국어·영어 동시 | UI i18n이 이미 끝나 영어 사용자를 받을 수 있다 |
| 히스토리 | 유지 + 계정명 전체 치환 | 커밋 1198개의 맥락을 보존하되 신상은 제거 |
| 이메일 | 공개 유지 | 문의 창구로 의도한 것 |

## 1. 배경(실측)

### 1-1. 앱 가이드 창은 깃북을 실시간으로 읽는다

`GuideDocument.cs`는 **원격 → 캐시 → 내장** 3단계다.

- `PageUrl = "https://melissa-industry.gitbook.io/projectlucia_client/project-lucia-hiyori-edition"`, `DocUrl = PageUrl + ".md"` (`GuideDocument.cs:50,54`)
- 원격 성공 시 `guide_cache.md`에 저장, 실패하면 캐시 → 그것도 없으면 `GuideViewer.Sections.cs`의 내장 텍스트 6절
- 즉 **지금 사용자는 구세대 ProjectLucia 문서를 보고 있다.**

`GuideMarkdown.cs`는 깃북 마크다운 전용 파서다. 헤딩·굵게·기울임·인라인 코드·링크·이미지(`<figure>` 및 `![]()`)·표를 TMP 리치 텍스트로 바꾸고, UI 폰트에 글리프가 없는 이모지는 제거한다. `ResolveUrl`이 `Uri.TryCreate(base, relative)`라 `../images/x.png` 같은 상대 경로도 절대화된다.

깃북 이미지는 마크다운 원문에 `/files/<id>` 내부 참조로 나와 그대로 받을 수 없어, 렌더된 HTML에서 서명 붙은 `~gitbook/image?...` 주소를 뽑아 **순서로 짝짓는** 폴백(`FillImages`·`guide_images.txt`)이 들어가 있다. 저장소 raw 경로로 옮기면 이 폴백이 통째로 불필요해진다.

### 1-2. 저장소 상태

- 커밋 1198개, `.git` 74MB, 추적 파일 2132개, 최대 블롭 11MB. 깃허브에 올리기에 무리 없다.
- **git remote 없음.** 새 리포는 처음부터 만든다.
- 릴리스 피드 경로가 코드 상수다 — `UpdateChecker.cs:21`(`Owner = "MelissaJSM"`), `Core/manager/update/feed.py:12`, 서버 웹 UI `index.html:56,58`. 새 리포 이름은 **`OpenMascotAI`여야 한다.**

### 1-3. 공개 전 노출 점검

| 항목 | 결과 |
|---|---|
| 윈도우 계정명 | **추적 파일 81개 + 커밋 히스토리**. 분포: 클라 plans 27 · 서버 plans 27 · 루트 plans 21 · specs 3 · 서버 devtools/dataset 3 |
| API 키 | 없음. 걸린 것은 테스트 더미(`sk-plaintext-should-not-appear`)와 데이터셋 내 검색 결과 텍스트뿐 |
| `config.json` · `.env` | 추적 대상 아님 |
| 이메일 `jsm930602@gmail.com` | 클라 README:133, 서버 `index.html:60`. 의도된 공개 연락처 — 유지 |

## 2. 산출물 구조

```
docs/manual/
  ko/
    .gitbook.yaml
    SUMMARY.md
    README.md                  깃북 홈 — 제품 소개 + 빠른 시작
    getting-started/
      install-server.md
      install-client.md
      first-run.md
    client/
      guide.md                 ★ 장문 단일 페이지(앱 가이드 창의 정본)
    server/
      monitoring.md  llm.md  api-mode.md  tts-filter-rag.md  asr.md
      library.md  character.md  memory.md  maintenance.md
    tuning/
      vram.md  low-spec.md  realtalk.md
    troubleshooting.md
    images/                    한국어 UI 스크린샷
  en/                          동일 구조 + 영어 UI 스크린샷
```

이미지를 언어별로 나누는 이유는 중복이 아니라 **UI가 i18n 되어 있어서**다. 영어 문서에는 영어 UI 그림이 들어가야 한다.

깃북 연결은 스페이스별 Git Sync 설정의 *project directory* 를 `docs/manual/ko` · `docs/manual/en` 으로 지정하고 각 폴더에 `.gitbook.yaml`을 둔다. **연결 시점에 실제 동작을 확인한다** — 한 리포의 서로 다른 하위 폴더를 두 스페이스가 각각 동기화하는 구성이 막히면, 대안은 언어별 브랜치다(§13 위험).

## 3. 깃북 목차

`SUMMARY.md` 기준 (en도 동일 구조·영문 제목):

```
시작하기
  OpenMascotAI란            README.md
  서버 설치                  getting-started/install-server.md
  클라이언트 설치             getting-started/install-client.md
  첫 실행                    getting-started/first-run.md
클라이언트 사용설명서
  전체 안내                  client/guide.md
서버 관리 패널
  모니터링                   server/monitoring.md
  LLM — 로컬 모델            server/llm.md
  LLM — API 모드             server/api-mode.md
  TTS / 필터 / RAG           server/tts-filter-rag.md
  음성 인식(ASR)             server/asr.md
  모델 관리자                 server/library.md
  캐릭터                     server/character.md
  기억                       server/memory.md
  데이터·업데이트             server/maintenance.md
튜닝
  VRAM 맞추기                tuning/vram.md
  저사양 구성                 tuning/low-spec.md
  리얼톡 설정                 tuning/realtalk.md
문제 해결                     troubleshooting.md
```

서버 목차를 관리 UI 탭(monitoring · llm · ttsfilter · asr · library · character · memory · sql · update · about)에 맞춘 것은, 사용자가 문서를 찾는 시점이 대개 "이 탭의 이 항목이 뭐지"이기 때문이다. 화면과 목차의 이름이 같으면 검색이 필요 없다. `sql`·`update`·`about`은 분량이 작아 `maintenance.md` 하나로 합친다.

## 4. 클라이언트 장문 페이지 구성

`client/guide.md` — 앱 가이드 창과 깃북이 함께 쓰는 정본. 헤딩(`##`)이 곧 깃북의 페이지 내 목차가 된다.

시작하기 · 캐릭터 조작(이동/크기/터치/교체/감정 이미지) · 시스템 트레이 메뉴 · 설정 창 · 대화와 음성 · 자비스 · 리얼톡(관찰·발화 적극성·캡처 디스플레이·검색) · 로그와 기억 · 잠금·비밀번호 · 업데이트 · 문제 해결

설정 창 탭은 **14개**다(2026-09-16 실제 화면 확인, 위에서부터): 캐릭터 · 그래픽 · 자비스 · 음성 · 사운드 · 서버 · 기타 · 잠금 · 비밀번호 · 업데이트 · 초기화 · 디버그 · 가이드 · About me.

**옛 `Live2D` 탭이 `캐릭터` 로 바뀌었는데 내장 폴백 가이드가 따라가지 못했다** — `GuideViewer.Sections.cs`가 아직 "설정 창 Live2D 카테고리", "왼쪽 카테고리 5종(Live2D · 그래픽 · 서버 · 음성 · 기타)"이라고 안내한다. §7-3에서 함께 고친다.

집필 시 제약:

- 이모지를 쓰지 않는다 — 앱 파서가 제거하므로 깃북에서만 보이는 불일치가 생긴다.
- 표는 쓸 수 있으나 열은 3개 이하로. 앱 표는 폭을 내용 길이로 배분한다.
- 이미지는 `../images/<name>.png` 상대 경로.
- 경로 예시는 실제 경로 대신 `C:\Users\<사용자>\...` 표기.

## 5. 서버 페이지 구성

각 페이지는 **화면 스크린샷 → 항목별 설명 → 권장값 → 자주 겪는 문제** 순서로 통일한다. 특히 다뤄야 할 것:

- `tts-filter-rag.md` — 탭 하나가 TTS·감정분석·웹 검색 세 구역을 담으므로 쪼개지 않는다(실측)
- `llm.md` — 모델 폴더 드롭다운(코어·mmproj·MTP 자동 배정), LoRA, GPU 슬롯 선택, CUDA/Vulkan 백엔드, `--swa-full`(기본 꺼짐인 이유 포함), 예상 VRAM 카드
- `api-mode.md` — 프로바이더(OpenAI·Anthropic·Gemini·xAI·OpenRouter·사용자 정의), 키 입력, 모델 선택, 사용량 원장과 단가, 관찰 호출 상한
- `tuning/vram.md` — 가중치 + KV 캐시 + 보조 모델(TTS 1.94GB · 감정 0.58GB · ASR 설정별) 합산 방식
- `tuning/low-spec.md` — 저사양/원래대로 버튼, API 모드 전환 판단 기준

## 6. README 3종 역할 분담

| 문서 | 남길 것 | 넘길 곳 |
|---|---|---|
| 루트 `README.md` | 소개, 모노레포 구조표, 빠른 시작, **깃북 링크**, 라이선스 | 사용법 전부 → 깃북 |
| `OpenMascotAI_Server/README.md` | 개발 환경(conda `ProjectLucia`), 테스트 실행, 프로젝트 구조, 서드파티 라이선스 | 설치·설정·운영 → 깃북 |
| `OpenMascotAI_Client/README.md` | Unity 버전, 빌드(`PlayerBuild.Win64`), asmdef 구조, 서드파티 라이선스 | 사용법·설정 → 깃북 |

기능이 바뀔 때 고칠 곳이 한 군데가 되도록, 기능 목록을 README와 깃북에 이중으로 두지 않는다.

## 7. 코드 변경

**구현 완료 (2026-09-16).** 계획: `docs/superpowers/plans/2026-09-16-guide-source-switch.md`.
EditMode 1998건 중 1997 통과(실패 1건은 서드파티 기존), Win64 빌드 성공, 서버 2479 passed, i18n 44 passed.
주소·캐시 판정은 테스트가 가능하도록 `Layout/GuideSource.cs`로 뽑았다.
**실기 확인은 리포 공개 전환 뒤** — raw 경로가 비공개 동안 404다(§13).

1. **`GuideDocument` 원격 주소 교체** — `DocUrl`을 `https://raw.githubusercontent.com/MelissaJSM/OpenMascotAI/main/docs/manual/{ko|en}/client/guide.md`로. 언어는 UI 언어 설정(`Loc`)을 따른다.
2. **깃북 이미지 폴백 삭제** — `FillImages`의 `NeedsHtmlLookup`·`PageUrl` HTML 조회·`ExtractImageUrls`·`guide_images.txt` 캐시 제거. raw 경로에서는 문서의 상대 경로가 그대로 동작한다. `GuideMarkdown.GitbookImageRx`·`ExtractImageUrls`와 대응 테스트도 함께 정리한다.
3. **내장 폴백 가이드 갱신** — `GuideViewer.Sections.cs`를 현재 기능 기준으로. 오프라인·첫 실행에서 보이는 문서다. 이 파일은 i18n 허용 목록 keep 대상이라 한국어 유지(영어 UI에서도 내장 폴백은 한국어 — 별도 과제로 남긴다).
4. **서버 웹 UI About에 깃북 링크 추가** — `Ui/web/index.html`, 문구는 `t()`로 감싸고 `i18n/en.json` 보충.
5. 언어 전환 시 캐시 파일이 섞이지 않도록 캐시 이름을 언어별로 분리(`guide_cache_ko.md` · `guide_cache_en.md`).

## 8. 스크린샷 정책

**마스킹 원칙**: 윈도우 계정명은 어떤 그림·본문에도 남기지 않는다.

- **서버**: Playwright(chromium 1243)로 촬영한다. 캡처 **직전에 DOM 텍스트의 계정명을 `사용자`/`user`로 치환**한 뒤 찍는다. 덧칠보다 자연스럽고 누락이 없다. 언어는 UI 언어 토글로 두 벌 찍는다.
- **클라이언트**: 자동 조작이 불가능하다(Unity IL2CPP 투명 오버레이, 접근성 트리 없음). 사용자가 촬영하고, 받은 그림을 한 장씩 육안 확인해 계정명이 보이면 가린다. 한국어·영어 두 벌이 필요하다.
- 본문의 경로 표기는 `C:\Users\<사용자>\...` 또는 환경변수 형태로 쓴다.
- 촬영 목록은 문서 집필과 함께 만들어 전달한다(번호·창·상태·포함 범위).

## 9. 신상 정리 절차

1. 저장소 전체를 별도 위치로 복사해 백업한다(현재 이 로컬이 커밋 1198개의 유일한 사본 — 원격 없음).
2. `git-filter-repo --replace-text`로 히스토리 전체에서 계정명 → `USERNAME` 치환. 꺾쇠 표기는 마크다운에서 태그로 먹혀 쓰지 않는다.
3. 워킹트리에 잔여가 없는지 `git grep`으로 확인(치환 대상 83개 파일 — 이 스펙·계획 문서 포함).
4. 치환으로 깨진 내용이 없는지 표본 확인(경로 문자열뿐이라 코드 영향 없음이 예상).

## 10. 작업 순서

| 단계 | 내용 | 주체 |
|---|---|---|
| 0 | 백업 → 히스토리 계정명 치환 → 잔여 확인 | 나 |
| 1 | `docs/manual/{ko,en}` 골격·`SUMMARY.md`·`.gitbook.yaml` 커밋 | 나 |
| 2 | 새 리포 **비공개** 생성·푸시 → 깃북 스페이스 2개 Git Sync 연결 | 사용자 |
| 3 | 서버 스크린샷 자동 촬영(ko/en) | 나 |
| 4 | 본문 집필 — 클라 장문 → 서버 → 시작하기·튜닝·문제 해결 | 나 |
| 5 | 클라 촬영 목록 전달 → 촬영 → 배치 | 사용자 → 나 |
| 6 | 영어판 | 나 |
| 7 | README 3종 개편 | 나 |
| 8 | 코드 변경 + 테스트 | 나 |
| 9 | 리포 공개 전환 | 사용자 |

리포는 비공개로 시작해 문서가 완성된 뒤 공개로 전환한다 — 반쯤 쓰인 설명서가 검색에 잡히는 것을 막는다.

## 11. 검증

- 문서: 깃북 미리보기에서 목차·이미지·표가 깨지지 않을 것. 내부 링크 깨짐 없음.
- 앱 가이드 창: 새 `DocUrl`로 본문·이미지·표가 정상 표시. 네트워크 차단 시 캐시, 캐시 삭제 시 내장 폴백까지 3단계 동작 확인.
- i18n 게이트: 저장소 루트에서 `python -m pytest scripts/i18n` 통과.
- 클라 EditMode 테스트 기준선 유지, `PlayerBuild.Win64` 성공.
- 서버 pytest 기준선 유지.
- 공개 전환 직전 `git grep`·`git log -p` 표본으로 계정명 0건 재확인.

## 12. 범위 밖

- 개발자 문서(아키텍처·WebSocket 프로토콜·기여 가이드)의 깃북 이전 — 저장소 `docs/`에 둔다.
- 내장 폴백 가이드의 영어화.
- 옛 리포 2개의 정리·아카이브 표시.
- 문서 사이트의 검색엔진 최적화·도메인 연결.

## 13. 열린 항목·위험

| 항목 | 상태 |
|---|---|
| 깃북 스페이스 2개 URL | 사용자가 빈 스페이스 생성 후 공유 — README·About 링크에 필요 |
| 한 리포의 두 하위 폴더를 두 스페이스가 각각 Git Sync | 2단계에서 실동작 확인. 막히면 언어별 브랜치로 대안 |
| 클라 스크린샷 두 벌 촬영 부담 | 부담이 크면 영어판을 6단계에서 분리해 뒤로 미룰 수 있다 |
| `git-filter-repo` 설치 | `uv`로 설치 가능. 0단계에서 확인 |
| raw.githubusercontent 접근 | **코드는 이미 새 주소를 본다.** 비공개 동안 404라 앱은 캐시 → 내장 폴백으로 내려간다(깨지지 않음). 공개 전환 뒤 아래를 확인한다 |

### 공개 전환 뒤 확인 (실기)

1. `curl .../docs/manual/ko/client/guide.md` 가 200
2. 가이드 창에 새 본문이 뜬다(옛 "Project Lucia - Hiyori Edition"이 아니다)
3. 그림이 전부 보인다 · 표가 깨지지 않는다
4. 설정에서 English로 바꾸면 영어 가이드가 뜬다
5. 네트워크를 끊으면 캐시본, `guide_cache_*.md`를 지우면 내장 폴백
6. `guide-window` 스크린샷 재촬영 → `docs/manual/{ko,en}/images/client/` 교체
