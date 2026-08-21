# 서버 자체 업데이트 설계 (GitHub Release · 관리 패널)

날짜: 2026-08-21 · 승인: 사용자 (기동 시 확인 + 로그·배너 안내 + '업데이트' 탭 수동 실행, 자동 적용 없음)
선행: 클라이언트 자동 업데이트(`../../OpenMascotAI_Client/docs/superpowers/specs/2026-08-21-github-release-auto-update-design.md`, `…-update-tab-design.md`) · llama.cpp 자동 업데이트(`2026-07-31-llamacpp-auto-update-design.md`)

## 배경과 목표

서버(이 폴더, Python/FastAPI 관리 패널 + 자식 프로세스)는 클라이언트와 **다른 PC**에서 도는 경우가 많다.
클라이언트 업데이트와 같은 GitHub Release를 쓰되, **서버 PC에서 서버 프로그램 스스로** 새 버전을
확인·적용할 수 있어야 한다. 서버는 켜 두고 잊는 프로그램이므로 부팅을 막는 모달·자동 적용은 하지 않고,
기존 llama.cpp 업데이트 패턴(기동 시 1회 확인 → System 로그 경고 → 수동 다운로드)을 따르되 **놓치기 쉬운
로그 한 줄을 배너와 전용 탭으로 보완**한다.

## 범위 (사용자 확정)

- 확인: 기동 시 1회 + 탭의 [최신 버전 확인]. 주기 폴링·자동 적용·부팅 모달 없음.
- 안내: System 로그 경고 1줄 + 관리 패널 사이드바 배너(새 버전 있을 때).
- 수동 메뉴: 관리 패널 **'업데이트' 탭**(현재/최신 버전, [최신 버전 확인], [지금 업데이트], 진행 표시, 마지막 적용 결과).
- 적용: 별도 적용기 프로세스가 파일 교체(백업·롤백, 사용자 데이터 불가침) → 필요 시 pip 재설치 → 관리 패널 재기동.
- 호환성: `/health`·`/api/state`에 서버 버전 노출, 클라이언트가 major.minor 불일치를 안내(부팅 차단 없음).
- 리포: 클라이언트와 **같은 리포·같은 릴리스·같은 버전 번호**(`MelissaJSM/OpenMascotAI`, 태그 `vX.Y.Z`), 자산만 프로그램별.

## 1. 버전 · 릴리스 자산 · 파일 범위

| 항목 | 규약 |
|---|---|
| 버전 원천 | `Core/__version__.py`: `__version__ = "1.2.5"` — 클라이언트 `bundleVersion`과 같은 번호. 패키징 스크립트가 일치를 검사 |
| 서버 자산 | `OpenMascotAI-server-vX.Y.Z.zip` + `.sha256`(sha256sum 형식). 플랫폼 공통(순수 파이썬·정적 JS) |
| zip 내용 | `git ls-files OpenMascotAI_Server` 결과(Core/, Ui/, scripts/, tests/, docs/, openmascotai.py, requirements.txt, setup.bat/sh, pytest.ini, README, LICENSE, CLAUDE.md, .gitignore, .gitattributes) + **`release-manifest.json`**(`{"version","files":[{"path","sha256","size"}]}`), zip 루트 = 서버 폴더 |
| 적용 규칙 | 매니페스트의 파일만 덮어쓰기. **이전 매니페스트(`release-manifest.json`, 설치본에 남는다)에만 있던 파일은 삭제**. 첫 설치본(매니페스트 없음, git clone 상태)은 삭제 없이 덮어쓰기만 |
| 불가침 | `Lib/`, `Models/`, `data/`, `venv/`, `config*.json`, `*.migrated`, `audio_files/`, `temp_images/`, `mysqldata.sql`, `_update/` 밖의 매니페스트 외 파일 전부 — 읽지도 쓰지도 않는다 |
| API | `GET https://api.github.com/repos/MelissaJSM/OpenMascotAI/releases/latest`(기존 `Core/LlamaCpp/releases.py` 조회를 자산 정규식 파라미터화해 재사용), 비인증, urllib, UA 필수, timeout 5s |
| 피드 오버라이드 | 환경변수 `OPENMASCOTAI_UPDATE_FEED`(`file://`·`http://` 허용, 개발/E2E용). 비면 정식 URL, `https://`만 허용 |

## 2. 확인 · 안내 · '업데이트' 탭

- **기동 시 확인**: `Core/manager/startup_checks.log_server_update_check()` — llama.cpp 확인과 같은 백그라운드 스레드. 새 버전이면
  `logger.warning("[업데이트] OpenMascotAI 서버 새 버전 vX 출시 (현재 vY) — 업데이트 탭에서 적용하세요")`, 최신이면 SUCCESS 레벨, 실패면 INFO("오프라인이면 무시").
  결과는 `UpdateService.status = {current, latest, available, checked_at, error, phase(idle|downloading|staged|applying|failed), last_result{ok,line}}`에 보관 → `/api/state`의 `update` 필드(`app.state.update_service`).
- **배너**: `/api/state.update.available`이 true면 사이드바 상단에 "새 버전 vX — 업데이트 탭" 배너(클릭 → 탭 이동, ✕로 세션 중 숨김). ws `update_status` 이벤트로 갱신.
- **탭**(`index.html` 사이드바, About Me 앞 `data-tab="update"`):
  ```
  업데이트
   현재 버전   v1.2.5
   최신 버전   — / v1.2.6 사용 가능 / 최신 버전입니다 / 확인 실패: …        [최신 버전 확인]
   [지금 업데이트]  (새 버전일 때만 활성)   진행률 바 · 속도 · ETA · 상태 문구 (기존 download_progress 행 UI)
   마지막 적용: 성공/실패 — <apply.log 마지막 줄>   [로그 보기]  ← update-last.log (ETA는 표시하지 않음)
  ```
- API: `POST /api/update/check`(동기 조회, 결과 JSON), `POST /api/update/apply`(다운로드·검증·스테이징·적용기 기동·종료를 백그라운드로, 진행은 `download_progress`(key=`ServerUpdate`)와 `update_status`로), `GET /api/update/last-log`.

## 3. 적용기 (`scripts/apply_update.py`)

```
관리 패널(실행 중) — POST /api/update/apply
 1. zip → _update/<자산 이름>.zip (ArchiveJob 재사용: 진행률·취소·.part→rename — 파일명은 URL basename)
 2. .sha256 사이드카 검증 → _update/stage/ 해제(경로 탈출 거부) → 매니페스트의 파일별 sha256 전수 검증·stage 루트에 openmascotai.py 확인
 3. Supervisor.stop() — 자식(main/llm/tts/asr) 전부 정지
 4. 적용기 기동(분리 프로세스): <venv python> _update/stage/scripts/apply_update.py
      --root <서버폴더> --stage <stage> --pid <관리 pid> --python <venv python>
    Windows: CREATE_NEW_CONSOLE(+ DETACHED 아님 — 진행이 눈에 보이게) / Linux: start_new_session=True, 출력은 로그 파일
 5. 관리 패널 종료(기존 /api/shutdown 경로)

적용기(stage 안의 새 버전 스크립트 — 자기 자신은 덮어쓰지 않는다)
 a. 관리 pid 종료 대기(최대 120초, 존재 폴링 — pywebview/WebView2 정리가 늦을 수 있음). 안 죽으면 중단·로그(직접 재실행 안내)·무접촉·종료 1
 b. 안전 검사: root에 openmascotai.py·Core/ 존재, stage에 release-manifest.json 존재
 c. 백업: 바뀌거나 지워질 파일을 _update/backup/ 에 복사(상대경로 유지)
 d. 적용: 매니페스트 파일 덮어쓰기(임시 파일 → os.replace) · 이전 매니페스트에만 있던 파일 삭제 · Core/·Ui/·scripts/ 아래 __pycache__ 삭제 · 새 release-manifest.json 기록
 e. requirements.txt 해시가 이전과 다르면 `<venv python> -m pip install -r requirements.txt`(출력을 콘솔+로그) — 실패는 적용 실패
 f. 성공 → 백업 삭제 → `<venv python> openmascotai.py` 재기동(작업 폴더 = root) → 종료 0
    실패(어느 단계든) → 백업에서 전부 복원(삭제했던 파일 포함) → 구 버전 재기동 → 종료 1
 g. 모든 단계를 _update/apply.log 에 기록. 새 관리 패널이 부팅 시 update-last.log 로 옮기고 탭·System 로그에 결과 표시, _update/ 정리(stage exe 잠금 같은 문제 없음 — 파이썬)
```
- 적용기는 표준 라이브러리만 쓴다(새 requirements가 아직 설치되기 전에 돈다). 적용기 cwd는 root(새 관리 패널의 `_update/` 정리를 막지 않기 위해).
- 사이드카 sha256은 전송 무결성용이지 출처 인증이 아니다 — 피드(GitHub HTTPS)를 쥔 쪽이 zip·사이드카·매니페스트를 모두 쥔다. 출처 신뢰는 https 강제에 기댄다.
- 개발/E2E용 `file://` 피드: 확인(urllib)과 다운로드(`http_get_stream`의 file 분기) 모두 지원한다.
- pip 실패도 롤백 대상 — 새 코드만 남으면 import 에러로 서버가 안 뜬다.
- 두 번째 동시 실행 방지: `_update/apply.lock`(pid 기록). 관리 패널은 적용 중이면 `/api/update/apply` 409.

## 4. 호환성

- 서버: `/health`에 `"version": __version__` 추가(기존 필드 유지), `/api/state`에 `version`·`update` 추가.
- 클라이언트: `ServerClient.CheckHealthAndLog`가 `/health.version`을 읽어 `RuntimeState.ServerVersion`에 보관(필드 없으면 ""). 부팅은 막지 않는다. `VersionCompat.Judge(client, server)` 순수 함수: major.minor 불일치 → Mismatch(노란색, " · 서버 vX ≠ 클라 vY — 서버 PC에서 업데이트하세요" 꼬리 + Player.log 경고 1회), patch 차이 → 정보(꼬리 없음), 서버 버전 없음(구버전 서버) → Unknown(초록 유지, " · 서버 버전 확인 불가(구버전 서버)" 꼬리). 상태 라벨은 `ServerClient.SetConnectedStatus`가 단독 소유(모니터링 패킷이 덮어쓰던 기존 버그 제거). 서버는 클라이언트 버전을 따지지 않는다.

## 5. 코드 배치

| 단위 | 위치 | 역할 |
|---|---|---|
| `Core/__version__.py` | 서버 | 버전 원천 |
| `Core/manager/update/semver.py` | 서버(순수) | SemVer 파싱·비교(v 접두, 3자리, 접미사 무시) |
| `Core/manager/update/feed.py` | 서버 | latest 조회(`releases.py` 일반화 재사용) → `ReleaseInfo(tag, zip_url, sha_url, size)`; 피드 오버라이드·스킴 규칙 |
| `Core/manager/update/manifest.py` | 서버(순수) | 매니페스트 생성(패키징)·검증·적용 계획(덮어쓰기/삭제 목록, 불가침 판정) |
| `scripts/apply_update.py` | 서버(표준 라이브러리만) | 적용기(대기·백업·적용·pip·재기동·롤백·로그) — 로직은 `Core/manager/update/applier.py`에 두고 스크립트는 진입점(테스트 가능) |
| `Core/manager/update/service.py` | 서버 | 확인(`check()`)·적용 오케스트레이션(`start_apply()`: 다운로드 잡·검증·Supervisor.stop·적용기 기동·shutdown)·`update_status`·last-log |
| `Core/manager/startup_checks.py` | 기존 | `log_server_update_check()` |
| `Core/manager/app.py` | 기존 | `/api/state` 필드, `/api/update/*`, 부팅 시 `_update/` 정리 |
| `Core/server/app.py` | 기존 | `/health.version` |
| `Ui/web/index.html`, `js/tabs/update.js`, `css` | 서버 UI | 탭·배너 |
| `scripts/package-release.ps1` | 리포 루트 | 서버 zip + 매니페스트 + sha256 생성(클라 zip과 함께), 버전 일치 검사 |
| 클라이언트 `Intro/Model/VersionCompat.cs`, `IntroFlowController`, `RuntimeState`, 서버 탭 상태 줄 | 클라 | 호환성 안내 |

## 6. 테스트

- pytest: semver · feed(urlopen 가짜 응답, 자산 선택, 오버라이드/스킴) · manifest(생성·검증·계획: 덮어쓰기/삭제/불가침) · applier(임시 루트+stage: 적용·삭제·백업 복원·pip 실패 롤백(주입)·대기 실패·재기동 호출 주입) · startup check 로그(caplog) · `/api/state`·`/api/update/*`·`/health.version`(TestClient) · 정적 UI 테스트 갱신.
- Unity EditMode: `VersionCompat`, `/health` 파싱.
- 수동 E2E: 서버 폴더 복사본 2개(1.2.5/1.2.6) + `OPENMASCOTAI_UPDATE_FEED=file://…` → 탭에서 확인·적용·재기동·롤백(손상 zip) 1회씩, Windows. 리눅스는 가능하면.

## 비범위 / 후속
- 자동 적용·주기 폴링, 릴리스 노트 표시, 델타 업데이트, Lib/(GptSoVits 코드 포함)·Models 갱신(기존 라이브러리 탭 경로), 서비스/데몬 등록.

## 구현 결과 (2026-08-21)

- 커밋(main): `851ffb5`(버전 노출) → `c713445`(semver) → `bd51967`(feed) → `2161598`(manifest) → `5f50b5c`·`fe4711b`(applier + 리뷰 반영: apply.lock, 진입점 예외, pip tee/롤백 후 재pip) → `8398580`·`7a83281`(UpdateService/API/기동 확인 + 리뷰 반영: 루프 스레드 인계, phase 복귀) → `e1e58eb`(package-release.ps1 서버 zip) → `9d1148c`(클라 VersionCompat·서버 상태 줄 꼬리) → `a0a311c`(탭 ws 재연결 재조회) → `543de09`(스펙 드리프트) → `2993103`(최종 리뷰 반영: `file://` 다운로드, 적용기 대기 120초·힌트, cwd=root, last_result 갱신 순서, LOCK 재사용, 매니페스트 version↔태그 검사, stop 실패 시 failed, .gitignore).
- 메모: Task 7(`Ui/web` 탭·배너·CSS)은 동시 커밋 경합으로 `fe4711b`에 함께 들어갔다(내용은 정상, 히스토리 재작성 안 함).
- 테스트: 서버 pytest 전체 943 passed(`tests/manager/test_update_*.py` 포함), 클라 EditMode 817/818(실패 1건은 기존 `OrtUnityEnvTest.GetOrtLibPathExists`).
- E2E(Windows, 자동 스크립트): 1.2.5 복사본(`venv` junction) + `OPENMASCOTAI_UPDATE_FEED=file://…latest.json` + `package-release.ps1 -Version 1.2.6` 산출물 → `/api/update/check` available → `/api/update/apply` → 다운로드·sha256·매니페스트 검증 → Supervisor 정지 → 적용기 기동 → 구 패널 종료 → `update-last.log`에 `overwrote 232 files, deleted 0 / pip ok / apply ok / relaunch ok / exit code 0` → 새 패널 1.2.6 응답 → `_update/` 제거·`data/` 보존 → `/api/shutdown` 정상. 1차 실행에서 httpx가 `file://`를 거부해 `http_get_stream`에 `file://` 분기를 추가(`2993103`)한 뒤 통과.
- 미수행(수동 확인 남음): 손상 zip 롤백 실 E2E(단위 테스트로만 검증), Linux 경로, 브라우저 탭 폴백 UX, 클라 빌드에서 버전 꼬리 표시, 공개 리포 `Owner/Repo`·프리릴리스 동작.
