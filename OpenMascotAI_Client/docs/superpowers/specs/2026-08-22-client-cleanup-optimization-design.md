# 클라이언트 정리·최적화 설계 (2026-08-22)

## 배경

서버 2차 정리·최적화(2026-08-21, `OpenMascotAI_Server/docs/superpowers/specs/2026-08-21-server-cleanup-optimization-v2-design.md`)에 이어 사용자가 합의한 순서(서버 → 클라 코드 → 클라 에셋 → 저장소 잔여물)의 두 번째 단계. Unity 6(6000.3.5f2) 클라이언트는 C# 205파일/약 35k줄, asmdef 8개(Audio·Characters·Diagnostics·Intro·Layout·Notifications·Settings·Vrma.Authoring) + `Assembly-CSharp`(GUI·Server·Windows·Capture·Live2D·AudioBridge·Status·ThirdParty 약 100파일), EditMode 테스트 88파일. 폴더·네임스페이스는 이미 역할별이며, 최근 작업(디버그 탭·자동 업데이트·VRM·캐릭터 팩)으로 대형 파일이 몇 개 생겼고 `Status/`는 잡동사니 5개로 경계가 애매하다. 성능은 캐릭터 팩 교체·관찰 기능이 생긴 뒤 측정된 적이 없다.

## 목표·불변조건

- **목표**: (1) 죽은 코드·Missing Script 제거, (2) 폴더 경계 정돈(`Status/` 해체 등), (3) 대형 파일 분할, (4) 실측 기반 성능 3항목 — 유휴 비용, 관찰/캡처 파이프라인, 기동·캐릭터 로드.
- **단계**: Phase 1(동작 불변 정리) → Phase 2(실측 → 개선 → 재측정). Phase 2는 항목별 독립 커밋.
- **기준선**: 배치 컴파일 `error CS` 0 + EditMode 테스트 통과 수(첫 태스크에서 실측; 직전 기록 850건 중 849 통과, 실패 1건은 서드파티 `Microsoft.ML.OnnxRuntime.Unity.Tests.OrtUnityEnvTest.GetOrtLibPathExists` 기존 실패). Phase 1 전 태스크 통과 수 동일(테스트 파일 이동만 허용), Phase 2는 증가만.
- **건드리지 않는 것**: 서버 WS/HTTP 프로토콜, 설정 키·마이그레이션(`LegacyMigration`), 씬/프리팹의 직렬화된 참조(필드 이름·스크립트 GUID — 분할 시 `[FormerlySerializedAs]`로 보존), `Packages/`(UniVRM·ORT·Cubism), `CharacterPacks/`, `Builds/`, `StreamingAssets/`. 에셋(프리팹·이미지) 삭제는 다음 단계(클라 에셋 정리).
- **기준선 커밋**: 미커밋 `Assets/Scenes/MainScene.unity`(About 탭 외부 라이브러리 링크 갱신)·`README.md`(전면 개편)는 정리 시작 전 그대로 먼저 커밋.

## Phase 1-A: 삭제

- **죽은 코드 탐지**: 생성된 `.csproj`로 `dotnet build`(가능하면) + IDE0051/IDE0052(미사용 private) 분석, 공개 타입은 Grep으로 전 저장소(cs·unity·prefab·asset의 `m_Script` GUID + `.meta`) 교차 확인. Unity 특성상 씬/프리팹이 GUID로 붙잡는 MonoBehaviour·`[SerializeField]`·`SendMessage`/UnityEvent 문자열·리플렉션은 미참조여도 살아 있으므로 **"코드 참조 0 and 에셋 참조 0"일 때만 삭제**.
- **Missing Script / 깨진 참조**: 씬·프리팹을 배치 모드 에디터 스크립트로 스캔해 Missing Script 제거(커밋 `4b1bb09` 방식). `Builds/` 안 구 `LuciaProject.exe` 등은 gitignore 대상 — 보고만.
- **루트 잔여물**: `ProjectLucia*.csproj/sln`(gitignore 생성물, 재생성 안 됨)은 디스크에서 삭제(커밋 무관).
- **미사용 `using`·주석 처리된 코드 블록·`#if false`**: 분할 대상 파일 위주로 만질 때 함께 정리.

## Phase 1-B: 재배치

- `Status/` 해체: `ServerStatus.cs`→`Server/`, `DownloadInfo.cs`→`Server/`, `ActionManager.cs`→`GUI/`(실제 의존 확인 후 `Live2D/`일 수 있음), `UISettingEnums.cs`·`LogID.cs`→`Settings/`(asmdef 안 — 순수 열거형이면; UnityEngine.UI 의존이 있으면 `GUI/`). 네임스페이스도 폴더에 맞춰 변경(`OpenMascotAI.Status` 소멸). 스크립트 GUID(.meta)는 이동해도 유지되므로 씬 참조 불변.
- `AudioBridge/`(MonoBehaviour) vs `Audio/`(순수 C#, asmdef noEngine): 폴더 유지, README에 경계 명시.
- `Editor/` 베이커는 유지. 일회성 마이그레이션(`CharacterSceneMigrator`, `LegacySkinBaker`, `CharacterLoaderCompare`)은 사용 이력을 보고 삭제 후보로 1-A에 포함.
- asmdef 신설 없음. "네임스페이스 = 폴더" 규칙을 클라이언트 `CLAUDE.md`(신설)에 기록.

## Phase 1-C: 대형 파일 분할 (동작 불변·직렬화 보존)

기준: 500줄 이상이면서 책임이 2개 이상. MonoBehaviour는 씬/프리팹이 잡고 있는 컴포넌트와 `[SerializeField]` 필드를 원래 클래스에 남기고, 로직을 `partial class` 또는 순수 C# 협력자(asmdef가 있으면 그쪽으로, 테스트 추가)로 뺀다. 클래스 이름·GUID(.meta) 불변.

| 파일 | 줄 | 분할안 |
|---|---|---|
| `Server/ServerClient.cs` | 1,428 | `partial`: WS 연결/하트비트(`ServerClient.cs`), op별 수신 디스패치(`ServerClient.Ops.cs`), HTTP(health·upload·asr: `ServerClient.Http.cs`); 메시지 DTO/파서는 순수 C# `Server/Protocol/*.cs`(테스트) |
| `GUI/UiRuntimeBootstrap.cs` | 1,086 | 탭/창별 배선을 `partial`(`.Wire*.cs`) 또는 `GUI/Wiring/*Wirer.cs` 정적 클래스로 |
| `Editor/CharacterUiBaker.cs` | 894 | 카드/매핑/감정이미지 섹션별 `partial` |
| `Server/SettingController.cs` | 751 | 탭별 바인딩 `partial`(`.Live2D.cs`, `.Graphics.cs`, `.Server.cs`, `.Voice.cs`, `.Misc.cs`) |
| `Characters/CharacterLoader.cs` | 637 | Live2D/VRM 경로별 로더 헬퍼 분리(asmdef 내, 테스트 보강) |
| `GUI/LogController.cs` | 592 | 행 구성·페이징(`LogController.Rows.cs`) / RPC·피드백 |
| `GUI/LockController.cs` | 508 | 비밀번호 검증 순수 로직 → `Layout/` 또는 `Settings/`(asmdef, 테스트) |
| `Editor/Vrma/DefaultMotionCatalog.cs` | 2,433 | 분할 안 함 — 데이터 테이블 |

각 분할 독립 커밋, 전후 컴파일 0 error·테스트 수 동일·씬/프리팹 `git diff` 0(직렬화 변화 없음 확인).

## Phase 2: 성능 (실측 → 개선 → 재측정)

**측정 방법(공통)**: 수치는 릴리스 빌드(IL2CPP, `Builds/`) 기준, 에디터 PlayMode는 보조. 디버그 탭에 **측정 모드**(유휴 60초 평균 CPU %·프레임 ms·GC alloc/frame, 캡처 1회 소요 분해, 기동 단계별 타임스탬프)를 추가해 로그/클립보드로 뽑는다 — Profiler 연결보다 재현성이 좋고 사용자 PC에서도 재측정 가능. 프로세스 CPU %는 `Process.TotalProcessorTime` 델타.

### 5-1. 유휴 비용
- 조건: 캐릭터만 떠 있음(입력 없음), 관찰 꺼짐/켜짐 두 조건.
- 측정: CPU %, 프레임 시간, GC alloc/frame, 26개 `Update()` 중 실제로 매 프레임 일하는 것 목록(ProfilerMarker 1회).
- 개선 후보(실측으로 확정): 폴링형 `Update()`(트레이·알림 워처·클릭스루 히트테스트·도킹 레이아웃·아이콘 가시성·토글 비주얼)를 이벤트/타이머(0.1~0.5s)로, `Update()` 내 할당(문자열·LINQ·클로저) 제거, 비활성 UI(설정창 닫힘)의 컨트롤러 `enabled=false`, 포커스 없을 때 프레임레이트 정책(UI 정책이라 사용자 확인 후).
- 목표: 유휴 GC alloc 0/frame, CPU % 기준선 대비 의미 있는 감소(수치는 기준선 실측 후).

### 5-2. 관찰/캡처 파이프라인
- 주기 캡처 1회: GDI 캡처 → 텍스처/바이트 변환 → JPEG 인코딩 → 업로드.
- 측정: 단계별 ms와 메인스레드 점유분(프레임 스파이크), 1회당 GC alloc, 이미지 크기.
- 개선 후보: 인코딩을 메인스레드 밖으로(`EncodeNativeArrayToJPG` 또는 GDI 측 인코딩으로 완전 백그라운드), 버퍼 재사용, 해상도/품질 정책(서버 mmproj 입력 해상도 이상은 낭비), 클라 측 유사 프레임 선차단(서버 dHash 게이트와 중복이면 생략).
- 목표: 캡처 1회의 메인스레드 점유 ≤ 1프레임, 프레임 스파이크 제거.

### 5-3. 기동·캐릭터 로드
- 측정: 프로세스 시작→인트로→헬스 체크→메인 씬→캐릭터 표시 단계별 ms; Live2D/VRM 팩 로드(기본 3팩) 시간·피크 메모리; 텍스처 로더 경로.
- 개선 후보: 동기 I/O·디코딩 비동기화, 중복 로드 캐시, VRM 로드 불필요 재계산 제거, 인트로 단계 병렬화(업데이트 확인·헬스·VAD 모델 동시).
- 목표: 기준선 대비 기동·팩 로드 시간 단축(수치는 실측 후), 피크 메모리 증가 없음.

각 항목: 기준선 실측 커밋(측정 모드 코드+수치) → 개선 커밋(들) → 재측정 기록. 효과 없거나 회귀 위험이 큰 후보는 기록만 남기고 넘어간다.

## 검증·커밋 전략

- 태스크마다: 배치 컴파일(`Unity.exe -batchmode -quit -projectPath … -logFile` → `error CS` 0) + EditMode 테스트(`-runTests -testPlatform EditMode -testResults …`; 기준선 수 유지/증가) + 변경 범위에 맞는 PlayMode 수동 확인 체크리스트(태스크별 명시: 설정창 각 탭·로그창·잠금·캡처·캐릭터 교체 등).
- Phase 1 마지막: 릴리스 빌드 1회(IL2CPP 스트리핑 회귀 확인) + 빌드 스모크(서버 연결·채팅·관찰·설정 저장·재기동).
- Phase 2 마지막: 빌드 기준 전후 수치 표 → 스펙 결과 절·메모리 갱신.
- 커밋 관례 `refactor(client):` / `perf(client):` / `chore(client):` / `test(client):` / `docs(client):`, `main` 직접.

## 후속(이번 범위 밖)

클라이언트 에셋 정리(프리팹·이미지·리소스) → 저장소 전반 잔여물. 각각 별도 spec.

## 구현 결과 (2026-08-22, 커밋 d88a3a2..HEAD, 38커밋)

**테스트**: EditMode 850건 중 849 → **900건 중 899** 통과(실패 1건은 서드파티 `OrtUnityEnvTest.GetOrtLibPathExists` 기존). 배치 컴파일 error 0. 릴리스 빌드(IL2CPP, `PlayerBuild.Win64`) 2회 성공(Phase 1 말·최종) — 스모크에서 `MissingMethod/TypeLoad` 0건.

**Phase 1 (동작 불변)**: 일회성 에디터 도구 3종·미참조 타입 2종·`CaptureUseExample` 삭제, Missing Script 스캔 도구(0건) / `Status/` 해체(Server·Live2D·GUI, 네임스페이스=폴더; TMP 예제 3파일의 미사용 `using OpenMascotAI.Status` 제거) / partial 분할 7건 — `LockController`(+`Settings/LockPasswordHasher` asmdef·KAT 포함 테스트 6), `LogController`, `ServerClient`(+신규 `Server/Protocol` asmdef: `WsOpParser`·`ServerUrls` 불변 객체, 테스트 8), `SettingController`, `UiRuntimeBootstrap`, `CharacterLoader`(+`LoadedCharacter`·`Live2DOwnedParameters` 테스트 3), `CharacterUiBaker`(Editor) / 배치 빌드 진입점 `PlayerBuild.Win64` / 클라 `CLAUDE.md` 신설.
- 빌드 스모크가 잡은 결함: 신규 포터블 설치(빈 `settings.json`) 첫 실행에서 `http://:/health` URI 예외로 인트로가 멈춤 → `HealthUrl` 빈 값 폴백(localhost:3545) + 예외 가드(63093c2). `AppSettings` 기본값은 레거시 마이그레이션 가드(`Defaults_MatchLegacyGetPlayerPrefDefaults`)를 지키려 변경하지 않음.

**Phase 2 (성능)** — 측정 인프라: `Diagnostics/PerfProbe`(순수, 테스트) + 디버그 탭 **측정 모드**(설정창을 닫아도 60초 측정 지속; 유휴 CPU%·프레임·alloc/frame, `startup`·`load <id>` 단계 타임라인, `capture:` 분해 grab/convert/encode/upload/main-thread/jpeg/alloc/encode@worker|main). 개선:
- 유휴: `SatelliteLayoutEngine` dirty 플래그(입력 `LayoutInput` 동등 비교, 바운즈 폴링 0.033s, 0.5s 강제 재평가), `SettingController.Update`의 매 프레임 `DataDownLoadLock` 제거(다운로드 busy 이벤트), IME 모드 변경 시에만 대입, `MicrophoneRecord` 160샘플 블록 버퍼 재사용(+`Audio/MicRingBlocks` 순수 산술 테스트 7, 워커 풀 복사), `ClickThroughController` 마우스 정지 시 히트테스트 생략(0.1s + 창 열기/닫기 즉시 재평가). 15-6(부팅 시 그래픽 설정 복원)은 코드 추적 결과 `UiRuntimeBootstrap.Install → SettingsBindingInstaller.LoadAll → ApplyPreview`로 **이미 적용됨** — 정찰 오류, 변경 없음.
- 캡처: bgrx 직접 nearest 샘플링(`Capture/Sampling/PixelSampler` asmdef, 테스트 7), 버퍼 재사용, JPEG 인코딩 워커 이전(`EncodeArrayToJPG`, sRGB 포맷 = 구 Texture2D RGBA32와 동일 해석; 워커 미지원 시 메인 폴백 1회 경고·이후 고정), 실패 백오프·`try/finally`. 캡처당 할당 ≈25MB → JPEG 바이트만(첫 캡처만 버퍼 8.3MB), 메인 스레드 인코딩 제거(워커 지원 시).
- 기동·로드: 인트로 업데이트 확인·헬스 체크 병렬(`PrefetchSlot` 세대 토큰+Discard, 테스트 4), VAD SHA1 워커, Live2D 로더 파일 I/O 프리패치(`FilePrefetchQueue` 윈도 3, 테스트 3+LoadAsync 경로 1), `UnloadUnusedAssets` 6회→`GameManager.OnDestroy` 1회(종료 시 생략).

**편차**: 1-C `ttsfilter.js` 항목은 서버 스펙의 것이며 클라에 없음 / 15-6 변경 없음(위) / 17-2 동시 발주 윈도 3(리뷰 반영) / 측정 모드는 `DebugTabModel`이 아닌 `PerfProbe`에 포맷 함수(계획 자기모순 정리).

**실측(사용자 협조 필요)**: 수치는 릴리스 빌드 `<scratchpad>/build-after/OpenMascotAI.exe`(또는 에디터 PlayMode)에서 디버그 탭 측정 모드로 뽑는다 — (a) 유휴 60s(관찰 off/on) CPU%·frame·alloc/frame, (b) `capture:` 라인 3샘플(encode@worker 여부 포함), (c) `startup` 타임라인, (d) `load <id>` Live2D/VRM. 기준선(변경 전) 수치는 변경 전 빌드가 없어 **코드 근거 비교**로 대체한다(캡처당 할당 25MB→JPEG만, 유휴 Update 할당원 제거, 인트로 헬스 대기 시간 = 0).

**최종 전체 리뷰 반영(7510dad 이후)**: `ServerUrls.Build`도 인트로 `HealthUrl`과 같은 빈 ip/port → `localhost:3545` 폴백(신규 설치에서 "인트로 OK → 메인 씬 WS 영구 미연결" 불일치 제거, 테스트 +1); `SettingController` 다운로드 busy 구독을 `OnEnable/OnDisable` 대칭으로; 측정 모드 `OnDisable`에서 Process 핸들 Dispose; `.gitignore`에 성능 테스트 패키지 생성물 `Assets/Resources/PerformanceTestRun*.json*`.

**기록만(미착수, 스펙 허용)**: 5-1 "26개 Update 중 실제 작업 목록(ProfilerMarker)"은 산출하지 않음(대신 정찰 표·측정 모드로 대체) / 5-2 캡처 해상도·품질 정책, 클라 측 유사 프레임 선차단(서버 dHash 게이트와 중복) / 5-3 VRM 로드 재계산 제거·중복 로드 캐시. 후속 후보: `Assets/TextMesh Pro/Examples & Extras` 전체 삭제(프로젝트 using이 박혀 있던 서드파티 예제), `SettingController.cycleStatus` 죽은 직렬화 필드(씬 변경 동반) — 에셋 정리 단계.

