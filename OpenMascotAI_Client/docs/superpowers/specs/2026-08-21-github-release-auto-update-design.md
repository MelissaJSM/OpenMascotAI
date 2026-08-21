# GitHub Release 기반 클라이언트 자동 업데이트 설계

날짜: 2026-08-21 · 승인: 사용자 (Release zip · 물어보고 진행 · 클라이언트만 · A안 자기 적용)

## 배경과 목표

사용자는 "VRM·Live2D 라이브러리를 항상 최신으로 유지"를 원했다. 두 라이브러리(Cubism SDK 5-r.3,
UniVRM v0.131.2)는 빌드에 **컴파일되는 정적 의존성**이라 런타임에 따로 갱신할 수 없고, 갱신은
개발 시점의 bump → 코퍼스 스모크 테스트(`CharacterCorpusSmokeTests`, 2026-08-21 완료) → 새 빌드
배포로 이뤄진다. 이 설계는 그 마지막 고리 — **인트로 스테이지에서 GitHub Release의 최신 빌드를
확인하고, 사용자가 동의하면 내려받아 스스로 교체·재기동하는 기능** — 을 다룬다.

## 범위 (사용자 확정)

- **배포 형태**: GitHub Release(태그 `vX.Y.Z`)에 포터블 빌드 폴더 zip 첨부.
- **UX**: 새 버전 발견 시 묻는다 — [지금 업데이트] / [나중에]. 자동 적용 아님.
- **대상**: Unity 클라이언트만. 서버(Python)는 범위 밖(별도 설치·실행 주체).
- **적용 방식**: A안 — 내려받은 새 빌드의 exe가 `--apply-update` 모드로 스스로 파일을 교체한다.
  (B안 cmd 스크립트·C안 별도 Updater.exe는 기각: 콘솔 깜빡임/백신/로그 부재, 별도 빌드 파이프라인.)
- **설정창 UI 토글은 이번 범위에서 제외** — 토글 위젯은 씬 베이크 대상이라 비용이 따로 들고,
  "나중에"가 같은 버전을 다시 묻지 않아 체감상 충분. `settings.json` 필드로만 제공. 후속 가능.

## 1. 릴리스 규약 (GitHub 쪽)

| 항목 | 규약 |
|---|---|
| 태그 | `vX.Y.Z` = Unity `bundleVersion`(현재 `1.2.5`). 앱은 `Application.version`과 비교 |
| 첨부 | `OpenMascotAI-vX.Y.Z-win64.zip` (필수) · `OpenMascotAI-vX.Y.Z-win64.zip.sha256` (선택 — 있으면 검증, 없으면 zip 열림 여부만) |
| zip 내용 | 빌드 폴더 그대로. `OpenMascotAI.exe`가 zip **루트** |
| 제외 | dev 전용 폴더(`*_BackUpThisFolder_ButDontShipItWithYourGame`, `*_BurstDebugInformation_DoNotShip`, 옛 `LuciaProject*`) · 사용자 데이터(`Characters/`, `settings.json`, 캡처·로그) |
| 리포 | `owner/repo` 상수 1개(`MelissaJSM/OpenMascotAI` 가정 — 공개 시 확정). 아직 remote 없음 |
| API | `GET https://api.github.com/repos/{owner}/{repo}/releases/latest` 부팅당 1회, 비인증(시간당 60회 제한으로 충분). 프리릴리스·드래프트는 `latest`에 잡히지 않으므로 **테스트 릴리스는 프리릴리스로** |

개발 보조: `scripts/package-release.ps1` — `Builds/`에서 위 제외 규칙을 적용해 zip + `.sha256`을
만든다. 업로드는 GitHub Release 페이지에서 수동.

## 2. 인트로 흐름

단계 순서: `LoadSettings → UpdateCheck → ServerHealth → VadEnsure → Done`.
설정 뒤(토글·건너뛴 버전을 읽어야 함), 서버 앞(서버가 꺼져 있어도 업데이트는 돼야 함).

```
UpdateCheck
 ├ update.checkOnStartup == false → 통과
 ├ GitHub API(5초 타임아웃) 실패·오프라인·JSON 이상 → 조용히 통과 (실패 화면 아님)
 ├ 최신 ≤ 현재, 또는 최신 == update.skippedVersion → 통과
 └ 새 버전 → 프롬프트 "새 버전이 있습니다: v1.2.6 (현재 v1.2.5)"  [지금 업데이트] [나중에]
      ├ 나중에 → update.skippedVersion = "v1.2.6" 저장 → 통과
      │          (같은 버전은 다시 묻지 않음, 더 새 버전이 나오면 다시 물음)
      └ 지금 업데이트
          ├ 디스크 여유 확인(zip 크기 × 4 미만이면 실패 — zip·해제본·_Data 복사본·백업)
          ├ zip 다운로드 → <앱폴더>/_update/download.zip (기존 진행률·남은 시간 UI)
          ├ sha256 사이드카가 있으면 검증, 불일치 → 실패
          ├ <앱폴더>/_update/stage/ 로 압축 해제 (엔트리 경로 탈출 거부, stage/OpenMascotAI.exe 존재 확인)
          ├ stage/OpenMascotAI.exe  -batchmode -nographics --apply-update "<앱폴더>" <내 pid>  기동
          └ 앱 종료
      실패 → 기존 실패 화면 "[재시도] [그래도 시작]" (그래도 시작 = 업데이트 없이 부팅)
```

`LoadSettings` 직후(UpdateCheck 앞, `checkOnStartup`이 꺼져 있어도)에 **잔재 정리**: `_update/`가 있으면 `apply.log`를
`update-last.log`로 한 장 남기고 stage·zip을 삭제한다. stage exe가 아직 살아 있으면(쓰기 open 프로브로 잠금 확인)
부분 삭제 없이 통째로 건너뛰고 다음 부팅에 재시도.

## 3. 적용 모드 (`--apply-update`)

새 빌드의 exe가 `_update/stage/`에서 `-batchmode -nographics`로 뜬다 — 창이 전혀 뜨지 않는다.
씬이 돌기 전 가장 이른 훅 `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]`에서
`UpdateApplier`가 인자를 보고 **동기적으로** 처리한 뒤 `Environment.Exit`로 끝낸다(씬·설정 로드가
`_update/` 안에 무엇도 쓰기 전에 빠져나온다).

```
UpdateApplier.Run(stageDir, appDir, oldPid)
 0. 안전 검사: appDir 안에 OpenMascotAI.exe가 실제로 있을 때만 진행(엉뚱한 폴더 덮어쓰기 방지)
 1. oldPid 종료 대기 (최대 30초; 안 죽으면 중단·로그·Exit(1))
 2. 교체 계획(순수 함수 UpdatePlan):
      OpenMascotAI_Data/  → stage 것을 OpenMascotAI_Data.new 로 복사 (이동 불가 — stage/_Data는 적용 프로세스 자신이 열어 둔 데이터 폴더)
                           → 기존을 OpenMascotAI_Data.old 로 rename → .new 를 OpenMascotAI_Data 로 rename (스왑)
      루트 파일(GameAssembly.dll, UnityPlayer.dll, *.json, … , OpenMascotAI.exe) → 덮어쓰기, exe는 맨 마지막
      CharacterPacks/     → 파일 단위 덮어쓰기 (동봉 기본 팩 갱신; 런타임 사본 Characters/ 는 안 건드림)
      그 외 전부(Characters/, settings.json, 캡처·로그, 사용자가 둔 파일) → 불가침
 2-1. 스왑 직후 옛 _Data의 `StreamingAssets/Vad/`(런타임이 내려받은 VAD 모델 — UpdatePlan.PreservedDataDirs)를 새 _Data로 되살림(새 빌드에 없는 파일만)
 3. 성공 → OpenMascotAI_Data.old 삭제 → <appDir>/OpenMascotAI.exe 를 AppRelauncher 로 기동 → 종료코드 0 (재기동만 실패하면 2)
    실패 → 덮어쓴 파일은 _update/backup/ 에서 복원, _Data 는 rename 으로 .old 복귀(반쪽 스왑 포함) → 구 exe 기동 → 종료코드 1
    stage 에 exe 가 없음 → 손대지 않고 구 exe 기동 → 1 / 구 프로세스가 30초 안에 안 죽음 → 손대지 않음(구 앱이 살아 있다) → 1
 4. 모든 단계를 <appDir>/_update/apply.log 에 남김 (배치모드라 Unity 로그가 보이지 않으므로). 종료코드는 stage/apply-exit.log.
 5. 프로세스 종료·대기는 Win32 직접 호출(ExitProcess·OpenProcess 폴링) — IL2CPP 의 System.Diagnostics.Process/Environment.Exit 는
    프로세스를 끝내지 못해 유령 batchmode 프로세스가 남는다(2026-08-21 E2E 실측). 부트스트랩은 어떤 예외 경로에서도 finally 로 종료하며,
    appDir 을 아는 상태에서 실패하면 최후 수단으로 거기 exe 를 띄운다.
```

`_Data` 스왑이 핵심 안전장치다: 복사 도중 전원이 꺼져도 `.old`가 남아 복구 가능하고, 반쪽짜리
`_Data`로 부팅하는 일이 없다. 적용 시작 시 `_Data`가 없고 `.old`만 있으면(두 rename 사이 사망) `.old`를 먼저
제자리로 돌리고, 그 밖의 `.new`/`.old`/`backup` 잔재는 삭제한다.

## 4. 코드 배치

| 단위 | 위치 | 역할 | 의존 |
|---|---|---|---|
| `SemVer` | `Intro/Model` (순수) | `v1.2.6`/`1.2.6` 파싱·비교 | 없음 |
| `ReleaseFeed` | `Intro/Model` (순수) | GitHub latest JSON → (tag, zip URL, sha256 URL). 자산 이름 규약 `*-win64.zip` | 없음 — 엔진 비의존 어셈블리라 JsonUtility 대신 내장 `MiniJson` 스캐너(구현 시 변경) |
| `UpdatePlan` | `Intro/Model` (순수) | stage 상대경로 목록 → 스왑/덮어쓰기/불가침 분류 · zip 엔트리 경로 탈출 판정 · 디스크 여유 계산 | 없음 |
| `UpdateFlowModel` | `Intro/Model` (순수) | 단계 문구·버튼 라벨·"물어볼지" 판정(토글·skipped·비교) | SemVer |
| `UpdateChecker` | `Intro/` | API 호출·다운로드·sha256 검증·안전 압축 해제·stage 기동·잔재 정리 코루틴(UI는 콜백 주입) | FileDownloadService, UpdatePlan, UpdateFlowModel, AppRelauncher, Win32Process |
| `UpdateApplier` | `Intro/Model` (순수, 파일 IO) | 파일 스왑 · 롤백 · Run(대기·재기동 주입) — EditMode 테스트 대상 | UpdatePlan |
| `UpdateApplyBootstrap` | `Windows/` | 적용 모드 진입점(인자 파싱·apply.log·존재 폴링 대기·Process.Kill) | UpdateApplier, AppRelauncher |
| `IntroFlowController` / `IntroView` | 기존 | `UpdateCheck` 단계·잔재 정리 추가 · `ShowPrompt(msg, primaryLabel, secondaryLabel)` 1개 추가 | — |
| `AppSettings.update` | `Settings/` | `checkOnStartup=true`, `skippedVersion=""`, `feedUrlOverride=""`(개발용 — 공개 전 로컬 JSON/프리릴리스로 E2E 시험) | — |
| `FileDownloadService` | 기존 | 해시 검증 생략 옵션(expectedSha1 비움) + `ComputeSha256` — zip은 사이드카로 호출부가 검증 | — |
| `Win32Process` | `Windows/` | kernel32 P/Invoke: 현재 pid·ExitProcess·존재 폴링 대기 | — |
| `scripts/package-release.ps1` | 리포 루트 `scripts/` | zip + `.sha256` 생성 | — |

`AppSettings.update` 섹션은 기본값이 있는 필드 추가라 스키마 버전 마이그레이션이 필요 없다.

## 5. 테스트

- **EditMode(순수, `OpenMascotAI.Intro.Tests`)**: SemVer 비교(프리픽스 `v`, 자릿수 다름, 잘못된 입력),
  ReleaseFeed 자산 선택(없음/여러 개/sha 사이드카 유무/JSON 깨짐), UpdatePlan 분류(불가침 경로·`_Data`
  스왑·exe 마지막·zip 경로 탈출 거부·디스크 여유), UpdateFlowModel 판정(토글 off, skipped 같음/다름,
  동일·하위 버전, 문구).
- **EditMode(실파일, 임시 폴더)**: `UpdateApplier.ApplyFiles` — 가짜 앱 폴더 + stage로 스왑·불가침·
  롤백(복사 중 예외 주입) 검증. 프로세스 대기·재기동은 주입 가능한 델리게이트로 분리해 테스트에서 대체.
- **수동 E2E(계획서 체크리스트)**: 1.2.5 빌드 → `feedUrlOverride`로 로컬 JSON(또는 프리릴리스)을
  가리켜 실제 다운로드 → 적용 → 재기동 1회 확인. `Characters/`·`settings.json`이 보존되는지,
  `update-last.log`가 남는지 확인.

## 6. 보안·실패 처리

- HTTPS만. zip 엔트리 경로 탈출(`..`, 절대경로, 드라이브) 거부. sha256 사이드카 불일치 시 중단.
- 적용 모드는 `appDir`에 실제 `OpenMascotAI.exe`가 있을 때만 동작. 새 exe 외에는 zip에서 아무것도
  실행하지 않는다(그 exe가 곧 업데이트된 앱 자신이다).
- **체크 실패는 절대 부팅을 막지 않는다.** 막는 건 사용자가 [지금 업데이트]를 누른 뒤의 실패뿐이고,
  그때도 [그래도 시작]이 있다.
- 적용 실패 시 롤백 후 구 버전이 그대로 뜬다. `update-last.log`로 원인 추적.

## 비범위 / 후속

- 설정창 '업데이트 확인' UI 토글(기타 탭) — 씬 베이크 포함 후속.
- 서버 자동 업데이트.
- 델타/증분 업데이트(항상 전체 zip).
- 코드 서명(SmartScreen 경고는 이 설계와 무관한 배포 이슈).

## 구현 결과 (2026-08-21)

- 구현 커밋: `23e27e6`(SemVer) … `d6b55cc`(Win32 종료·VAD 보존) — 13 Task + 리뷰 반영 커밋. EditMode 전체 802/803(실패 1건은 기존과 동일한 OnnxRuntime 패키지 테스트), Intro 테스트 133개.
- 설계 대비 달라진 점(모두 본문에 반영): `ReleaseFeed`는 MiniJson 내장 스캐너(엔진 비의존); `UpdateApplier`(순수, Intro/Model) + `UpdateApplyBootstrap`(Windows/) 분리;
  stage `_Data`는 이동이 아니라 복사(적용 프로세스 자신의 데이터 폴더); 종료코드 0/1/2; 반쪽 스왑·`.old` 복구; `_Data/StreamingAssets/Vad` 보존;
  프로세스 종료·대기는 Win32(`ExitProcess`/`OpenProcess` 폴링) — IL2CPP에서 `Environment.Exit`·`Process.Kill`이 프로세스를 끝내지 못하는 것을 실측;
  디스크 여유 계수 ×4; 프롬프트 문구 "새 버전이 있습니다: vX (현재 vY)"; `package-release.ps1`은 엔트리 단위로 `/` 구분자 강제(.NET Framework `ZipFile` 결함)·8.3 경로 정규화.
- 실측(적용 모드 단독, 최종 빌드 1.2.6): `data swapped` → `preserved 1 files from old StreamingAssets/Vad` → `overwrote 72 files` → `apply ok` → `relaunch ok`,
  stage 프로세스는 수 초 안에 종료, 새 앱이 정식 경로에서 부팅하며 `_update/` 정리·`update-last.log` 생성, `Characters/`·`settings.json` 보존.
- 남은 수동 E2E(버튼 클릭 필요): 계획 Task 13 Step 3 체크리스트 — 환경은 `C:\om-e2e\app`(1.2.5, `feedUrlOverride`=`file:///C:/om-e2e/latest.json`)·`C:\om-e2e\dist`(1.2.6 zip)로 준비됨.
- 후속 권고(리뷰): zip 다운로드 중 취소/정체 타임아웃(현재 VAD 다운로드와 같은 한계), 실패 문구에 원인 요약, 설정창 '업데이트 확인' 토글.
