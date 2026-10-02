# 개선 점검 반영 구현 계획 (2026-09-29)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** `docs/superpowers/specs/2026-09-29-improvement-audit.md`(이하 "보고서")의 모든 항목을 R7만 빼고 구현한다.

**Architecture:** 항목을 서버(S)·웹 패널(W)·클라이언트(K)·설명서(D) 네 줄로 나누고, 줄마다 묶음 단위로 차례로 진행한다. 서로 다른 줄의 묶음은 파일이 겹치지 않으면 동시에 진행한다. 묶음마다 구현자(서브에이전트)가 TDD로 고치고 → 검토자가 명세 준수·코드 품질을 보고 → 조정자가 게이트를 돌린 뒤 커밋한다.

**Tech Stack:** 서버 Python 3.13(conda `projectLucia`) · FastAPI · pytest / 웹 패널 바닐라 JS(ES 모듈) · pywebview / 클라이언트 Unity 6000.3.5f2 · IL2CPP · C# · NUnit EditMode

**계획 형식에 대한 메모:** 항목이 150개가 넘어 모든 코드를 이 문서에 미리 적지 않는다. 묶음마다 요구사항·수용 기준·테스트 기준·주의점을 적고, 코드는 구현자가 실패 테스트부터 작성해 채운다. 항목별 근거(파일:줄)는 보고서와 비공개 부록, 조사·검증 원문(`.superpowers/audit/reports/`)에 있다.

---

## 1. 모든 묶음에 공통인 규칙

### 1.1 범위
- **R7(안내 말풍선의 "멜리사님"·"루시아")은 고치지 않는다.** 사용자가 최종 배포 때 따로 한다. `Live2D/ActionManager.cs`의 대사 문구와 `en.json`의 해당 번역을 바꾸지 않는다.
- 다시 제안하지 않기로 한 것(메모리 기준)은 건드리지 않는다: MTP 자동 해제, 채팅 파이프라인 단계 병렬화, llama.cpp 정식판 추종(나이틀리 유지), CUDA/PyTorch 복귀, transformers 재추가, 투명 창 방식 변경, 유휴 시 렌더 자동 절감, URP, venv·설치 스크립트·크로스플랫폼 자동 설치, 대규모 리팩터링, 가이드 탭 소스 전환, 영어 LLM 대화, 소개 사이트, 모션 출처 드롭다운, 2D 민감 터치 2단계 표정, 응답 중 음성으로 말 끊기, 기억·기록 "한 번에 모두 지우기".
- 사용자의 개인 설정을 깨지 않는다.
  - 번외 프로젝트 `OpenMascotAI_Glass/`, `OpenMascotAI_Hologram/`은 보지도 고치지도 않는다. 글래스 앱은 외부에서 3545·3546에 접속하므로, 서버 접속 방식 변경은 기존 DB 값과 기존 동작을 유지하는 쪽으로만 한다.
  - `OpenMascotAI_Client/Builds/`, `CharacterPacks/`, `Characters/`, `OpenMascotAI_Server/data/`, `Lib/`의 사용자 파일을 지우거나 덮지 않는다(코드가 실행 중에 하는 정상 동작은 예외).
  - 기존 `settings.json`·DB에 이미 저장된 값은 바꾸지 않는다. 기본값 변경은 새 설치에만 적용된다.

### 1.2 같은 작업 트리에서 동시에 일하는 규칙
- 여러 구현자가 한 작업 트리(`feature/audit-fixes`)를 함께 쓴다. **자기 묶음의 파일만 고친다.** 다른 파일의 변경을 되돌리거나 정리하지 않는다.
- `git stash`, `git checkout -- <path>`, `git reset`, `git clean`, 브랜치 전환, 커밋을 하지 않는다. 커밋은 조정자가 한다.
- 끝나면 고친 파일 목록(경로)을 보고에 적는다.
- 서버 테스트는 자기 묶음과 관련된 파일만 돌린다(전체 실행은 조정자가 한다). Unity 배치는 한 번에 하나만 돌 수 있으므로 클라이언트 묶음만 Unity를 실행한다.

### 1.3 코드 규칙
- 서버: `OpenMascotAI_Server/CLAUDE.md`를 따른다. 새 모듈은 주제 패키지(llm·speech·emotion·jarvis·observe·memory) 아니면 층 패키지(db·hardware·runtime·manager·LlamaCpp·server)에 둔다. 화면 문자열은 `Core/runtime/ui_text.py`의 `ui_str`·`ui_fields`·`ui_text`로, 화면에 안 보이는 한국어는 같은 줄 `# loc-ignore`.
- 웹: 새 한국어 문구는 `t()`(고정)·`tMsg()`/`tErr()`(서버 문구)로 감싸고 `Ui/web/i18n/en.json`에 번역을 넣는다.
- 클라이언트: `OpenMascotAI_Client/CLAUDE.md`를 따른다. 네임스페이스 = 폴더, asmdef 경계(순수 로직은 asmdef 쪽 + EditMode 테스트), MonoBehaviour 분할은 `partial`, 화면 문구는 `Loc.T`/`Loc.F`(상수는 `// loc-key`, 안 보이는 한국어는 `// loc-ignore`), 씬 UI는 베이커로(베이커 SelfCheck 유지), 새 OS 연동은 BCL `Process`/`Microsoft.Win32.Registry` 대신 P/Invoke.
- 주석 규칙: 새 파일은 한국어+EN 머리말, 새 선언에는 docstring(`"""…"""`, `/// <summary>`). 주변 코드의 밀도와 말투를 따른다.
- 투명 창 교훈: CanvasGroup 알파 0 프레임을 렌더하지 않는다. raycastTarget 하나로 클릭 통과가 깨질 수 있다.
- 씬 함정: 씬의 PrefabInstance 오버라이드가 프리팹 값을 이긴다. 씬 한글은 `\uXXXX`로 저장된다(검색은 `scripts/i18n` 스캐너로).

### 1.4 게이트(조정자가 커밋 전에 돌린다)
- 서버: `cd OpenMascotAI_Server && PYTHONUTF8=1 "C:/Users/RPIO_DEV_EX/.conda/envs/projectLucia/python.exe" -m pytest -q -p no:cacheprovider` → 실패 0(메인 서버를 띄운 상태가 아니어야 한다).
- i18n: 저장소 루트에서 `PYTHONUTF8=1 "C:/Users/RPIO_DEV_EX/.conda/envs/projectLucia/python.exe" -m pytest scripts/i18n -q` → 통과.
- 클라이언트(Unity 에디터가 열려 있지 않을 때):
  - EditMode: `"C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath <repo>/OpenMascotAI_Client -runTests -testPlatform EditMode -testResults <scratch>/editmode.xml -logFile <scratch>/editmode.log` → 기준선 2057/2058(실패 1건 `OrtUnityEnvTest.GetOrtLibPathExists`는 서드파티 기존 실패) + 새 테스트 전부 통과, 로그에 `error CS` 0.
  - 빌드: `Unity.exe -batchmode -quit -projectPath <repo>/OpenMascotAI_Client -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir <scratch>/build_gate -logFile <scratch>/build_gate.log` → 종료 코드 0.
- 씬을 바꾼 묶음: 해당 베이커 SelfCheck 통과 + `SceneFontScaleTests` 통과.

### 1.5 커밋 규칙
- 묶음 하나 또는 그 안의 항목 무리마다 커밋한다. 제목 끝에 항목 ID를 적는다(예: `fix(server): 자식 프로세스 UTF-8 출력 강제 (R1)`).
- 메시지 끝: `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`
- 푸시하지 않는다. main에 병합하지 않는다(사용자가 요청할 때).

## 2. 사용자 대신 정한 결정

사용자가 "제안한 것 전부"를 요청했으므로(2026-09-29) 아래는 보고서의 추천안으로 정했다. 끝에 한 번에 보고한다.

| 결정 | 내용 | 기존 결정과의 관계 |
|---|---|---|
| G1 | 새 설치의 프레임 제한 기본값 60fps. 기존 `settings.json` 값은 그대로 | 유휴 자동 절감이 아니라 기본값 변경 |
| G2 | 그래픽 프리셋: Low·Medium·VeryLow의 수직 동기를 끄고 프레임 제한을 따르게 한다. High의 MSAA는 **화면 비교에서 차이가 안 보이면** 끈다(VeryHigh·Ultra는 유지) | 2026-08 프리셋 시더 값 변경 |
| G3 | 새로 가져오는 캐릭터의 텍스처 기본값 `Down4096`. 기존 캐릭터·동봉 루시아 팩은 그대로 | 2026-08-15 "기본 원본 무압축" 변경 |
| G4 | 메인 서버 기본 바인드: **새 DB만** 127.0.0.1. 기존 DB의 0.0.0.0은 유지. 관리 패널에 "다른 기기에서 접속 허용" 토글, 선택형 접속 토큰(기본 꺼짐, 루프백은 면제) | 글래스 접속은 그대로 동작 |
| G5 | 자비스 확인의 "다시 묻지 않기"에서 전원·강제 종료를 뺀다 | 2026-09-11 3차 스펙 변경 |
| G6 | 참조 음성 미리듣기를 넣는다 | 2026-08-20 스펙이 범위 밖으로 둔 항목 |
| G7 | 자비스 새 도구(기억 관리·예약 루틴·파일 보기)는 배터리로 도구 호출률을 재고, 떨어지면 기본 꺼짐으로 두고 보고 | LoRA 계약 영향 확인 |
| G8 | 서버 릴리스 zip에서 `tests/`·`devtools/`·`docs/`·`CLAUDE.md`를 뺀다 | 업데이트 시 기존 설치본에서 삭제됨(의도) |
| G9 | 서버 진단 로그 파일은 기본 꺼짐(대화 문장이 섞일 수 있음). DB 자동 백업은 기본 켜짐(7개 보관) | |
| G10 | 서버 자동 시작·로그인 시 패널 실행은 기본 꺼짐 | |
| G11 | 하루 첫 인사는 기본 켜짐(하루 1회, 끄기 옵션) | |
| G12 | 감정 분석: 모델은 그대로 두고 라벨 매핑·신뢰도 규칙만 프로브로 비교해 개선(재학습 없음) | |
| G13 | 쓰지 않는 `keyword_model.onnx`는 지우지 않고 빌드 산출물·릴리스 zip에서만 뺀다 | |
| G14 | 인트로 문구는 새 상태("서버 준비 중")에 필요한 문장만 추가(기존 승인 문구는 유지) | "승인된 목업" 규칙의 예외 |
| G15 | 동적 폰트 아틀라스(P28)는 `Assets/Fonts`가 git 제외라 이 PC의 에셋만 바꾼다(커밋 대상 아님) | |
| G16 | D15 TTS 문장 정리는 TTS 언어 설정별로: ko·en은 가나·한자 제거, zh는 가나만, ja·auto는 이모지만 제거(auto는 한국어 답에 섞인 일본어·한자가 그대로 TTS로 감 — 사용자 확인 필요). 지우면 일본어·중국어 TTS가 소리를 잃기 때문 | 2026-10-01 S2 구현자 판단, 검토자 수용 |
| G17 | API 프리셋의 base_url은 프리셋 기본 호스트와 그 하위 호스트만 허용(예: 기본 api.openai.com → eu.api.openai.com 허용, 다른 등록 도메인 불허). 이미 저장된 값이 규칙에 걸리면 경고만 하고 저장은 진행, 새로 바꾼 값만 거부 | 2026-10-01 S3 검토 의견 반영(정확 일치는 지역 주소를 막고 기존 DB 저장을 막음) |
| G18 | G2 보완: Medium 프리셋의 MSAA도 끈다(High가 MSAA 없음이 된 뒤 Medium 2x가 더 무거워지는 역전 해소). 기존 VeryLow·Low·Medium 사용자의 저장된 프레임 제한(옛 기본 111fps)은 저장값 불변 규칙대로 두되 사용자 확인 필요. VRM 사용자는 VeryHigh 권장(설명서·안내) | 2026-10-01 K4 검토 의견 반영 |
| G19 | (S6→S11, 조정자) 자비스 뷰 시작점 고정의 청크 비율: 처음 60%(점프 직후 약 1,930 ≈ 예전 문제 수준 1,851)였으나 2026-10-02 사용자 지시("이득 있으면 당장")로 **75%로 올림**(`VIEW_CHUNK_RATIO=0.75`, 하한 약 2,416; 점프 빈도 약 2배, 점프마다 약 3k 재평가 1회). 상수 한 곳 |
| G20 | (S9, 조정자) 예약 루틴의 만료 시 실행은 클라 타이머 몫(K10 `RoutineTools.Run`, 실행 직전 확인 필요 단계 재검사), 서버는 예약 판정(서버 risk OR 클라 `needs_confirm`)·이름 치환까지 |
| G21 | (K10, 조정자) 앱이 꺼져 있던 동안 지난 알람: 토스트·통보는 그대로, 붙은 루틴은 만료 뒤 10분을 넘겼으면 실행하지 않고 안내(상수 한 곳) |
| G22 | (K10·S9, 조정자) 첨부 이미지는 서버가 매직 넘버로 jpeg·png를 판별해 MIME을 붙이고, webp는 당분간 양쪽(클라 view_file·서버)에서 제외(로컬 llama.cpp 미지원 가능) |
| G23 | (K11, 조정자) 업데이트 전 VeryLow·Low·Medium 프리셋 사용자의 저장 프레임 제한이 옛 기본값(0.3=111fps)이면 첫 기동 때 프리셋 fps(30·45·60)로 한 번 이관(표식 `graphics.frameLimitMigrated`, 바꾼 값·High 이상·Custom·새 설치 제외) |
| G24 | (S11, 조정자) 로그인 시 패널 실행은 `pythonw.exe`(있으면)로 등록해 콘솔 창 없이 기동; 패널에 콘솔이 없으면 자식 프로세스는 `CREATE_NO_WINDOW`, 메인 서버·TTS는 옆 `python.exe`로; 옛 등록은 stale → [다시 등록] |
| G25 | (S12, 조정자) 자비스 기록 복원 위생: 현재 목록 밖 도구 왕복·unsupported 실패 왕복·옛 형식 턴·도구 요청에 도구 없이 완료/약속/거절만 남은 쌍·선톡·pending/note는 자비스 뷰에서 제외(로그창·기억 추출은 그대로); 쌍 수 상한 16(넘치면 12, 시작점 고정; 토큰 예산 3,000·비율 0.75와 병행) |
| G26 | (S12, 조정자) 허위 완료 가드: 도구 요청 턴의 첫 답(80자)을 보류해 도구 없이 완료·약속·거절이면 tool_choice=required로 1회 재시도, 요청 카테고리 밖 호출은 미실행·첫 답 복원, 그래도 없으면 "(실제로 실행되지 않았어요)" 꼬리; 자비스 온도 스위치 JARVIS_TEMPERATURE 기본 None(0.4 효과 없음); 선택 필드 jarvis.supported_tools(없으면 기존) |

## 3. 묶음 목록

| 묶음 | 줄 | 항목 | 선행 |
|---|---|---|---|
| S1 | 서버 | R1, R6(서버), D13, R11(테스트), D5, D3, D14, 주석 잔재 | — |
| S2 | 서버 | D7+P6, D8, D9, P5, P9, P10, D15, P4, P8, 작은 동기 호출 | S1 |
| S3 | 서버 | 보안 1단계: 부록 S1·S3·S11·S2(1단계)·S8·S7·S10·S9 | S2 |
| S4 | 서버 | D1, D4, D11, D2, D17, D12, D10, D19/F4, D18, R3, 보안 S12, 자식 묶음 종료, DB 열기 실패, 인자 거부 진단, WebView2, 내장 GPU | S3 |
| S5 | 서버 | R4(CUDA 13.x) | S4 |
| S6 | 서버 | P1+P3, P2, P7, D16 | S5 |
| S7 | 서버 | F3·F5·F10·F22·F23·보안 S14(서버)·S2 2단계(서버) | S6 |
| S8 | 서버 | F9·F12·F16·F17·F18·F24 | S7 |
| S9 | 서버+클라 | F19·F20·F21 자비스 새 도구 + 배터리 | S8, K5 |
| W1 | 웹 | U2·U3·U4·U10·U15·U16·U18·D6·U6·U11·U12·U13 + 검증 신규 N2·N3 | — |
| W2 | 웹 | U1·U5·U7·U8·U9·U14·U19·U20, 내장 GPU 기본 해제, 릴리스 노트 링크, DB 열기 실패 카드 | W1, S4 |
| W3 | 웹 | S4·S7·S8 묶음의 화면(로그 파일·백업·접속 허용·토큰·자동 시작·내보내기·진단·프로필·미리듣기·말 속도·재시작 필요 표시) | W2, S8 |
| K1 | 클라 | R6(씬), R5, P26(빌드 산출물), R8, D35, D33, D34 | — |
| K2 | 클라 | D20, D22, D23, D24, D25, D26, D27/F6, D28 | K1 |
| K3 | 클라 | D29, D30, D31, D32, D36, D37, D21, 인트로 실패 사유, 릴리스 노트·버전 불일치 안내 | K2 |
| K4 | 클라 | P20~P25, P27, P29~P32, P26(텍스처), P28 | K3 |
| K5 | 클라 | 자비스 안전: 부록 S4·S5·S6·S13·S14(클라) + C8 + C17 + M2(mascot move_to) + M13 | K4 |
| K6 | 클라 | C1, C2, C4, C5, C6, C7, C10, C11 | K5 |
| K7 | 클라 | C3, C12(+검색), C13, C14, C16 | K6 |
| K8 | 클라 | F3·F5·F10·F22 클라 쪽, S2 2단계 토큰 입력칸 | K7, S7 |
| K9 | 클라 | F8/C9 핫키·캡처 메뉴, F13 방해 금지, F14 알림 필터·모아 읽기, F15 자비스 목록 화면 | K8 |
| K10 | 클라 | C15 창 UI 배율 | K9 |
| D1 | 설명서 | R2, R10(고지 파일), R11(LICENSE·README), M1~M15, 릴리스 점검표 | 기능 묶음 이후 최종 |

동시 진행 순서: (S1 ∥ W1 ∥ K1) → (S2 ∥ K2) → (S3 ∥ K3) → (S4 ∥ K4) → (W2 ∥ S5 ∥ K5) → (S6 ∥ K6) → (S7 ∥ K7) → (S8 ∥ K8) → (W3 ∥ S9 ∥ K9) → K10 → D1 → 최종 검증. 웹 묶음은 같은 시기의 서버 묶음과 `Core/manager/` 파일이 겹치지 않을 때만 함께 돌린다.

## 4. 묶음별 상세

항목 ID 옆 괄호는 보고서 절. "근거"의 줄 번호는 2026-09-29 기준이며 앞 묶음이 파일을 고치면 밀릴 수 있다 — 함수 이름으로 찾는다.

### S1. 서버 공개 차단·안정 — ✅ 88b23496(검토 승인, 사소 후속은 S2·W2·D1로)

- [x] **R1 자식 프로세스 UTF-8 출력**
  - `Core/manager/supervisor_launch.py`의 `_prepare_environment`가 만드는 모든 자식 환경(main·llm·tts·asr 사본 포함)에 `PYTHONUTF8=1`, `PYTHONIOENCODING=utf-8`을 넣는다(사용자가 이미 다른 값을 넣었으면 덮어쓴다).
  - 테스트: 환경 dict에 두 키가 있는지. 가능하면 `PYTHONUTF8`·`PYTHONIOENCODING`을 뺀 부모 환경에서 `subprocess`로 이모지를 `print`하는 자식을 파이프로 띄워, 준비된 환경을 쓰면 성공하는지 확인하는 테스트 1건.
- [x] **R6(서버) `/restart`를 감독자 아래에서 제대로 처리**
  - 감독자가 띄우는 main 환경에 `RUN_UNDER_SUPERVISOR=1`을 넣는다.
  - `Core/runtime/runtime_control.py`: 감독자 아래면 응답을 보낸 뒤 전용 종료 코드(상수 `RESTART_EXIT_CODE = 75`)로 프로세스를 끝낸다(`os._exit`). 감독자 밖(단독 실행)은 지금처럼 execv.
  - `Core/manager/supervisor.py`: main이 이 코드로 끝나면 비정상 종료로 기록하지 않고 전체 재시작(`restart()`와 같은 경로)을 예약한다. 의도적 정지 중이면 무시한다. 세대 토큰 규칙을 지킨다.
  - 테스트: 종료 코드 75 → 재시작 예약·오류 표시 없음, 다른 비-0 코드 → 기존 동작, `under_supervisor()`가 환경 변수를 읽음.
- [x] **D13 supervisor 테스트가 실제 포트에 기대지 않게**: `tests/manager/test_supervisor.py`의 해당 테스트(`test_llm_exited_early_returns_cause_when_it_dies`, `test_fallback_survives_watcher_of_instantly_dead_cuda_process`)가 실제 LLAMA_PORT 연결을 보지 않도록 `_llm_port_open`/`_can_connect`를 막는 픽스처를 둔다. 실제 소켓을 보는 다른 테스트는 건드리지 않는다. 확인: 메인 서버를 띄운 상태에서도 두 테스트 통과.
- [x] **R11(테스트) `Lib/` 파일을 읽는 테스트 3모듈**(`tests/speech/test_tts_gpu_pin.py`, `tests/speech/test_tts_decoder_cpu.py`, `tests/runtime/test_requirements_onnx.py`)은 해당 파일이 없으면 `pytest.skip`(모듈 수준 `skipif`).
- [x] **D5 설정 한 칸이 깨져도 서버·패널이 뜨게**
  - `Core/runtime/server_config.py`의 `_apply_*`가 숫자 변환에 실패하면 예외 대신 코드 기본값을 쓰고 경고를 남긴다(`int`/`float` 변환 헬퍼 하나로). `reload()`는 어떤 경우에도 예외를 올리지 않는다.
  - `Core/manager/db_service.py`의 `browse_update`: `serverSettings` 편집은 커밋 전에 새 값으로 적용이 되는지 검사하고(검사 실패 시 롤백 + 사유 반환), 성공 뒤에만 `reload()`.
  - 테스트: `CPU_THREADS=''`, `'abc'`, `None`에서 `reload()`가 예외 없이 기본값을 쓰는지, 셀 편집 거부가 롤백되는지.
- [x] **D3 압축 해제 뒤 이름 바꾸기 권한 오류 재시도**: `os.rename`/`os.replace`/`shutil.rmtree`를 짧은 백오프로 몇 번 재시도하는 헬퍼(`Core/runtime/fs_retry.py`)를 만들어 `Core/manager/download_jobs.py`의 압축 해제 교체와 `Core/LlamaCpp/binaries.py`의 교체에 쓴다. 테스트: 처음 두 번 `PermissionError`를 내는 가짜 함수로 재시도 성공, 계속 실패하면 마지막 예외 전파.
- [x] **D14 시간대 고정 제거**: `Core/llm/prompts.py`의 `Asia/Seoul` 고정을 시스템 현지 시각(`datetime.now().astimezone()`)으로 바꾼다. 요일·오전/오후 표기 형식은 유지. 다른 곳에 같은 고정이 있으면 함께. 테스트: 현지 시각을 흉내 낸 값으로 형식 확인.
- [x] **주석 잔재(검증 V8-E)**: `Core/runtime/essential_check.py`, `Core/manager/downloads.py`의 "api_v2.py 등은 리포에 추적" 주석을 사실(`Lib/`는 git 제외, GptSoVits zip이 공급)대로 고친다.

### S2. 서버 LLM·기억 경로 결함 — ✅ ee1a05fc(검토 승인, 사소 5 반영; D15 언어별 규칙은 G16)

- [x] **D7+P6 관찰 호출 타임아웃·상한**: `Core/observe/handler.py`의 관찰 LLM 호출(단발·스트리밍 전 단계)이 `asyncio.TimeoutError`로 끝나면 그 틱의 `cancel_ev`를 세운다. 관찰 JSON 호출에 응답 상한을 둔다(768토큰, 상수로). 테스트: 타임아웃 뒤 `cancel_ev.is_set()`.
- [x] **D8 기억 추출이 진행 중인 채팅을 막지 않게**: `Core/memory/worker.py`의 `_run`은 진행 중인(또는 큐에 대기 중인) 채팅 턴이 있으면 시작하지 않고 다시 예약한다. "진행 중" 신호는 `Core/server`에 가벼운 카운터(채팅 턴 시작·종료에서 증감)로 둔다. 테스트: 활성 턴이 있을 때 추출이 LLM을 부르지 않음.
- [x] **D9 Anthropic 캐시 쓰기 토큰**: `Core/llm/providers/anthropic_native.py`가 `cache_creation_input_tokens`를 usage에 싣고, 사용량 원장(`Core/llm/usage_ledger.py`, `apiUsage` 테이블)에 새 컬럼(`cache_write_tokens`, 스키마 보강)으로 저장, 비용 계산(`Core/manager/routes/usage.py`)은 쓰기 토큰을 입력 단가 × 1.25로 더한다. 관찰 하루 예산 가드도 같은 합계를 쓴다. 기존 테스트의 정확 일치 기대값을 갱신.
- [x] **P5 알림 프롬프트 페르소나 중복 제거**: `Core/observe/notification.py`에서 user 쪽 페르소나 앞머리를 뺀다(system에 이미 있음).
- [x] **P9 로컬 LLM 타임아웃**: `Core/llm/client.py`의 로컬 요청 타임아웃을 `(연결 10초, 읽기 600초)` 튜플로. API 모드 값은 그대로. 관련 테스트 기대값 갱신.
- [x] **P10 호출별 한 줄 로그**: 로컬 스트림의 마지막 청크 `timings`(`prompt_n`, `prompt_ms`, `cache_n`, `predicted_n`)를 읽어 `[LLM 토큰] 용도=chat|jarvis|observe|memory|… 평가 N(재사용 M) Xms 생성 K` 한 줄을 로그에 남긴다(`# loc-ignore`). 출력 필터(`Core/manager/output_pipeline.py`)에 걸리지 않게 한다. 호출 용도는 호출부가 넘긴다.
- [x] **D15 TTS 문장의 일본어·한자 제거**: `Core/server/handlers/segment_stream.py`와 단발 TTS 경로(`chat_support.py`, `notification.py`, 관찰 단발)에서 TTS로 넘기기 전 히라가나·가타카나·CJK 한자 범위를 지운다(화면 문장은 그대로). 공용 함수 하나(`Core/speech/tts_text.py`). 지우고 남은 문장이 비면 합성하지 않는다. 테스트: "작은折りたた이 우산" → "작은이 우산", 한글·영문·숫자·문장부호 보존.
- [x] **P4 API 모드 기억 추출 묶기**: API 모드에서는 추출을 새 쌍이 3개 쌓였거나 마지막 턴 뒤 90초 조용할 때 실행한다(로컬 모드는 지금대로 턴마다). 테스트: API 모드 1쌍이면 대기, 3쌍이면 실행, 타이머 경과 시 실행.
- [x] **P8 TTS 워밍업 감정 5종**: 기동 워밍업(`Core/server/app.py`)이 neutral 뒤 백그라운드에서 나머지 4종 참조 음성을 한 번씩 합성한다. 채팅이 오면 즉시 멈춘다(각 합성 사이에 활성 턴 카운터 확인). 기존 워밍업 테스트 갱신.
- [x] **이벤트 루프의 작은 동기 호출(조사 A1 #14)**: WS 리더의 `gpu_report()`와 `/hb/state`의 `API_GUARD.snapshot()`·관찰 경로의 `API_GUARD.allow()`를 `asyncio.to_thread`로. 디스패처가 세대 번호로 걸러낸 관찰·알림 op의 첨부 이미지는 그 자리에서 정리. API 모드 워밍업에서 해당 SDK를 미리 import. `tests/server/test_ws_loop.py`의 즉답 기대 유지.

### S3. 서버 보안 1단계 — ✅ a562428f(검토 2회, 심각 1·중요 1 반영 뒤 승인; 전체 스택 실기동 확인; 프리셋 호스트 규칙은 G17)

세부 근거·막는 방법은 비공개 부록 `.superpowers/audit/2026-09-29-security-findings.md`의 S1·S3·S11·S2·S8·S7·S10·S9. 이 공개 계획에는 요구사항만 적는다.
- [x] 관찰·알림 요청의 이미지 식별자 검증 헬퍼 하나로 통일(문자열·basename 일치·빈 값 거부·임시 폴더 안의 실제 파일). 임시 이미지 정리 함수는 임시 폴더 안쪽 경로만 지운다. 회귀 테스트: 폴더 밖 경로·상위 경로·절대 경로가 거부되고 파일이 남는지.
- [x] 음성 파일 서버: 폴더 목록 요청은 404, `uuid.wav` 형식만 제공, 요청별 스레드와 시간 제한, 바인드 실패 로그.
- [x] 업로드: 이미지 20MB·음성 10MB 상한(본문을 다 읽기 전에 끊기), 확장자 허용 목록.
- [x] 메인 서버 HTTP·WS: 브라우저에서 온 교차 출처 요청을 막는다(Origin 헤더가 있고 허용 목록 밖이면 쓰기 요청 403, WS 거절). Origin이 없는 요청(Unity 클라이언트·글래스 앱)은 그대로 허용. CORS 와일드카드와 자격 증명 허용을 걷는다. 관리 패널의 Origin 규칙 함수를 공용으로 재사용.
- [x] 관리 패널: 모든 메서드에 Host 허용 목록(127.0.0.1·localhost·[::1] + 자기 포트). 테스트 클라이언트의 base_url을 맞춘다.
- [x] 웹 페이지 읽기 도구: http/https만, 호스트를 풀어 루프백·사설·링크로컬·예약 주소면 기존 오류 코드(`fetch_failed`)로 거부. 리다이렉트 주소도 같은 검사(가져오기를 직접 수행해야 하면 그렇게).
- [x] API 설정: 웹에서 프리셋을 바꾸면 base_url 입력을 비운다. 사용자 정의가 아닌 프리셋에서 base_url 호스트가 프리셋 기본 호스트와 다르면 저장 거부(사유 문구). 루프백·사설 주소가 아닌 `http://`는 거부.
- [x] TTS 제어 경로: `Lib/GptSoVits/api_v2.py`는 저장소 밖이라 직접 고치지 않는다. `Core/speech/tts_launcher.py`(새 파일)가 api_v2의 앱을 불러 제어 라우트(`/control`, `/set_*`)를 떼고, 기동마다 만든 비밀값 헤더를 요구하는 미들웨어를 단 뒤 같은 인자로 띄운다. 감독자는 이 런처를 띄우고, `Core/speech/tts_client.py`는 헤더를 보낸다. ASR(llama-server)도 `--api-key`를 받고 `Core/speech/asr.py`가 헤더를 보낸다. 작업 폴더·import 순서가 원래와 같아야 한다(TTS 기동 실측 필수).

### S4. 서버 프로세스·다운로드·업데이트 — ✅ 003e09d5(S4a 프로세스 관리 + S4b 다운로드·업데이트·백업, 각각 검토 2회 승인; D10은 부트스트랩 순서·import 전 복원·복원 뒤 재기동까지)

- [x] **D1 포트만 보고 강제 종료하지 않기**: `Core/runtime/process_utils.force_free_port`는 대상 프로세스가 "우리 것"(실행 파일이 서버 폴더 아래이거나, 명령줄에 서버 폴더 경로·`Core.server.app`·`api_v2.py`·`tts_launcher`가 있음)일 때만 종료한다. 아니면 종료하지 않고 프로세스 이름을 담은 포트 충돌 진단을 남긴다. `psutil.Error` 전체를 잡는다. 정지 경로(`supervisor.py`)는 꺼진 서비스(TTS·ASR 비활성)의 포트를 정리하지 않는다. 테스트: 남의 프로세스는 안 죽임, 우리 고아는 죽임, AccessDenied에도 정지가 끝까지 감.
- [x] **D4 TTS 기동 크래시 1회 재시도**: 기동 중(준비 전) TTS가 비정상 종료하면 3초 뒤 한 번만 다시 띄운다. 두 번째도 죽으면 지금처럼 전체 정리. 준비 뒤의 크래시는 지금 동작 유지. 테스트: 첫 크래시 → 재기동 1회, 두 번째 → 전체 정리.
- [x] **D11 관리 패널 중복 실행 방지**: `openmascotai.py` 기동 때 3990~4009에서 기존 패널을 찾으면(기존 `verify_manager`류 재사용) 그 창을 앞으로 가져오거나 브라우저로 열고 새 프로세스는 끝낸다. 테스트: 기존 패널이 응답하면 새 서버를 띄우지 않음.
- [x] **D2 다운로드 취소가 설치 폴더를 지우지 않게**: `HfRepoJob`은 파일마다 `.part`에 받고 완료 시 교체한다. 취소·실패 때는 이번 실행에서 만든 `.part`만 지운다. `tests/manager/test_download_jobs.py`의 기존 계약 테스트를 새 계약으로 바꾼다.
- [x] **D17 이어받기·재시도·공간 확인**: `Core/manager/download_http.py`가 `.part`가 있으면 Range로 이어받는다(서버가 206이 아니면 처음부터). 네트워크 오류는 2회 자동 재시도(지수 백오프). 시작 전 필요 용량(알면)과 여유 공간을 비교해 부족하면 사람 말 사유로 실패. 상태 줄 오류는 예외 이름 대신 사람 말(연결 실패·시간 초과·공간 부족·권한). 일괄 다운로드는 끝에 실패 요약.
- [x] **D12 업데이트 받은 뒤의 취소**: 준비 완료(staged) 뒤에는 취소 버튼을 끄고, 단계 사이에서 취소 플래그를 확인한다.
- [x] **D10 업데이트 적용 중단 복구**: 적용기(`Core/manager/update/applier.py`, 표준 라이브러리만)가 덮어쓰기 전에 저널(`_update/journal.json`: 대상 목록·단계)을 쓰고, 끝나면 완료 표식을 남긴다. 다음 기동의 정리(`update/service.py`)는 저널이 있고 완료 표식이 없으면 백업에서 복원하고 알림을 남긴 뒤 정리한다. 완료·롤백 기록이 없으면 백업을 지우지 않는다.
- [x] **D19/F4 DB 자동 백업**: 관리 패널 기동 때 하루 1회 `data/backups/lucia-auto-YYYYMMDD-HHMMSS.db` 스냅샷(기존 `snapshot_to` 재사용), 최근 7개 보관. 되돌릴 수 없는 작업 직전(`delete_all_logs`·설정 초기화·DB 복원) 1회 추가 스냅샷 — 메인 서버 WS의 전체 삭제 경로 포함. 켜기/끄기와 보관 개수는 `data/ui_prefs.json`(기본 켜짐·7). 테스트: 회전, 삭제 직전 스냅샷.
- [x] **D18 진단 로그 파일(선택)**: 관리 패널 설정(기본 꺼짐)을 켜면 system 채널 로그를 `data/logs/server.log`에 1MB×3 회전으로 남긴다. llm 채널(대화)은 제외. 설정 값은 `ui_prefs.json`.
- [x] **R3 대화 모델·LoRA 등록부**: 리포 ID는 사용자가 업로드한 뒤 채운다(이번 범위 밖). 대신 LoRA 파일 이름을 고정하지 않고 리포 안의 `*.lora.gguf` 중 등록 이름과 가장 가까운 것을 고르게 해, About이 가리키는 리포(`lucia_gemma4_31B_qat_gguf.lora.gguf`)도 받을 수 있게 한다. 리포 ID가 빈 항목은 `available: false`로 상태에 싣는다(웹 W2 U5가 비활성 표시).
- [x] **보안 S12 받은 파일 무결성**: 고정 URL 자산(GptSoVits.zip·ffmpeg.zip)은 등록부에 sha256을 고정하고 받은 뒤 대조(값은 지금 공개 자산에서 계산해 넣는다). HF 파일은 API 메타데이터의 sha256(LFS oid)과 대조. llama.cpp는 나이틀리라 대상 아님. 고정 URL이 옛 저장소 이름(`ProjectLucia_Finetuning_Server`)을 가리키므로 로그인 없이 받아지는지 확인하고, 새 이름으로 옮겨졌으면 주소를 갱신한다(검증 V2-E).
- [x] **자식 프로세스 묶음 종료(조사 A2 #15)**: 감독자가 띄우는 자식을 Windows Job Object(`JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`)에 넣어 패널이 강제 종료돼도 고아가 남지 않게 한다(ctypes, 실패하면 경고만). main이 재시작 코드(75)가 아닌 비-0 코드로 죽으면 다른 서비스와 같은 오류 정리(llm·tts가 VRAM을 쥔 채 남지 않게).
- [x] **DB 열기 실패 알림(조사 A2 #16)**: DB 연결·설정 읽기 실패를 print만 하지 말고 관리 패널 상태(`/api/state`)에 사유를 싣는다(웹 W2가 카드로 표시, [복원] 안내). 내보내기 임시 파일(`lucia-export-*.tmp`)은 기동 때 정리.
- [x] **llama.cpp 인자 거부 진단(조사 A8 #13)**: `Core/runtime/failure_diagnosis.py`에 "invalid argument / unknown argument / unrecognized" 규칙 → "llama.cpp 빌드와 서버 버전이 맞지 않습니다 — 서버를 업데이트하거나 라이브러리 탭에서 llama.cpp를 다시 받으세요". 포트 안내에 3983 추가. 예약 포트(WinError 10013)는 "포트 예약 충돌 — `netsh interface ipv4 show excludedportrange protocol=tcp`로 확인" 규칙.
- [x] **WebView2 없는 PC(조사 A8 #15)**: `openmascotai.py`가 pywebview 렌더러가 `mshtml`로 떨어지면 네이티브 창 대신 기본 브라우저로 패널을 연다.
- [x] **내장 그래픽 표시(조사 A8 #9, 서버 쪽)**: `Core/hardware/gpu_info.py`가 Vulkan 장치 종류를 `integrated: bool`로 싣는다(웹 W2가 기본 체크를 정함).

### S5. R4 CUDA 13.x — ✅ c63c77f3(검토 2회, 중요 1건 반영 뒤 승인; 이 PC 13.3 설치본 인식 확인, 실제 13.4 다운로드·기동은 미실측)

- [x] CUDA 버전을 소수 자리까지 고정하지 않는다. `Core/LlamaCpp/backends.py`는 "12"·"13" 두 줄(major)을 두고, 릴리스 자산 목록에서 각 줄의 **가장 높은 소수 버전**(`cuda-13.*`)을 골라 받는다. 설치된 폴더(`win-cuda-13.3-bNNNN` 등)는 소수 버전과 무관하게 찾는다(기존 13.3 설치본 유지).
- [x] `Core/hardware/nvidia_driver.py`: 드라이버 판정은 major 줄(13.x 최소 드라이버 580.xx — 기존 스펙 2026-09-07의 근거를 확인해 같은 기준 유지)로.
- [x] 라이브러리 탭 제목·진단 문구·설명서(`docs/manual/*/server/library.md`)의 "13.3"을 실제 받은 버전 표시로.
- [x] 테스트: 자산 목록에 13.4만 있을 때 13.4 선택, 13.3 설치본이 있으면 그대로 사용, 12.4 줄 유지. 실제 GitHub API 응답 형태(이름 목록)로 픽스처.

### S6. 서버 성능 — ✅ 3058dfac(검토 2회+재확인, 사소 5건 반영 뒤 승인; 실측 자비스 연속 턴 3,200→약 200토큰·첫 턴 워밍업 8,583→69·회귀 24/24·감정 55/56; G19 60% 하한은 사용자 결정)

- [x] **P1 자비스 히스토리 뷰 시작점 고정**: `Core/memory/facts.py`의 뷰 축소가 매 턴 새 꼬리를 구하지 않게 한다. 모드별(도구 구성 해시별) "뷰 시작 log id"를 프로세스 메모리에 두고, 뷰가 예산을 넘을 때만 예산의 60%까지 한 번에 줄여 시작점을 옮긴다. DB 경계 전진·로그 삭제·도구 구성 변경 때 무효화. 컨텍스트 가드가 추가로 떨구면 그 결과도 시작점에 반영. 일반 채팅은 DB 예산과 뷰 예산 차이가 작으면 뷰 축소를 건너뛴다.
  - 수용 기준(실측): `.superpowers/audit/reports/kv_probe.py`로 히스토리 90쌍 상태의 자비스 연속 턴 재평가 토큰이 고정 전 약 3,200 → 대부분의 턴에서 500 이하. 결과를 커밋 메시지에 적는다.
  - 테스트: 연속 턴에서 뷰 첫 메시지가 같음, 넘칠 때만 한 번에 전진, 무효화 조건.
  - 주의: 자비스 허위 완료 회귀(2026-09-24) — `devtools/eval/history_replay_probe.py`를 다시 돌려 통과 확인.
- [x] **P3 컨텍스트 가드 과잉 삭제**: `Core/llm/context_guard.py`가 넘친 양을 휴리스틱 크기 합과 비교해 2배 가까이 떨구는 문제 — 실측 토큰(토크나이저가 있으면 실측, 없으면 휴리스틱 × 보정 비율)으로 필요한 만큼만 떨군다. 테스트: 초과 1,000에 떨구는 양이 1,000~1,300.
- [x] **P2 기동·전환 뒤 첫 턴 워밍업**: 준비 완료 뒤 백그라운드에서 실제 일반 채팅 프리픽스(system + 히스토리 + 빈 사용자 메시지 직전까지)를 `max_tokens 1`로 슬롯 0에 한 번 평가한다. 마지막 자비스 설정(클라가 보낸 jarvis 페이로드)을 `data/warm_cache.json`에 저장해 두고, 있으면 자비스 프리픽스도 데운다. 채팅이 오면 즉시 취소. 수용 기준: 기동 직후 첫 채팅의 프롬프트 평가 토큰이 워밍업 없을 때보다 크게 줄어듦(실측).
- [x] **P7 Anthropic 히스토리 캐시 중단점**: 마지막 히스토리 블록에 `cache_control`을 붙인다(직전 호출이 5분 안일 때·도구 루프 안에서). 원본 블록을 공유하지 않게 복사. 테스트: 요청 본문의 중단점 위치.
- [x] **D16 감정 판정 개선(재학습 없음)**: `.superpowers/audit/reports/emotion_probe.py`의 56문장 + 기존 v2 프로브 8문장으로 대안(라벨 매핑 `불안`의 목적지, 낮은 신뢰도의 부정 라벨을 중립으로 보내는 임계값 등)을 비교하고, 허용 범위 적중이 늘고 v2 프로브를 깨지 않는 안을 `Core/emotion/analyzer.py`에 반영한다. 비교표를 커밋 메시지에 남긴다.

### S7. 서버 기능 1 — ✅ 06f5a740(검토 2회+재확인, 중요 3·사소 7 반영 뒤 승인; K7 로그 검색 q 서버 몫 포함; 재생 중 notify 미루기는 K8)

- [x] **F3 새 대화 시작**: WS op `new_conversation`(연결별 큐에 넣어 진행 중 턴 뒤에 처리) → `update_memory_window_start(최신 log id)`. 추출 워터마크는 건드리지 않는다. 응답 op `new_conversation_result`(`boundary_log_id`). 관리 패널 기억 탭에도 같은 동작 버튼(웹은 W3). 로그 조회 응답에 현재 경계 id를 실어 클라가 구분선을 그릴 수 있게 한다(`log_query_result.window_start_log_id`, 추가 필드라 구 클라 호환). 테스트: 경계 이동, 기록·사실 유지, 다음 턴 히스토리 비어 있음, 사실 노출 집합이 넓어짐.
- [x] **F5 외부 전송 표시**: `/health`에 `llm_mode`(local|api), `api_preset`, `web_tools`(bool), `tts_enabled`(bool)을 더한다(추가 필드).
- [x] **F10 조용한 모드**: chat·observe·notification 페이로드의 `tts`(bool, 기본 true)가 false면 합성을 건너뛴다(스트리밍 방출기와 단발 경로 네 곳).
- [x] **F22 하루 첫 인사**: WS op `greeting`(클라가 그날 첫 접속 때 보냄) → 알림과 같은 발화 경로로, 기억 블록 + 오늘 날짜·요일 + "오늘 일정이 기억에 있으면 짚어 주라"는 지시로 한두 문장. 하루 1회는 서버도 확인(`memoryState`나 ui_prefs에 마지막 인사 날짜). 끄기는 클라 설정.
- [x] **F23 외부 트리거**: `POST /notify`(본문 `text`, 선택 `app`)가 연결된 클라이언트에 알림 발화를 넣는다(연결별 큐 경유, 관찰 잠금 회계와 충돌 없게 `source="notify"`). 기본은 루프백만 허용, 접속 토큰이 켜져 있으면 토큰 필수. 테스트.
- [x] **보안 S14(서버)**: `tool_request` 프레임에 `req_id`(채팅 턴의 req_id)와 턴 안 순번을 싣는다(추가 필드).
- [x] **보안 S2 2단계(서버)**: (a) 새 DB의 `MAIN_SERVER_HOST`·`AUDIO_SERVER_HOST` 기본값 127.0.0.1(스키마 기본값만 — 기존 DB 행 불변). (b) 선택형 접속 토큰 `SERVER_ACCESS_TOKEN`(기본 빈 값 = 끔): 켜져 있으면 루프백이 아닌 요청은 `Authorization: Bearer` 또는 WS 쿼리 `token=`이 맞아야 한다(상수 시간 비교, 실패 횟수 제한). 음성 파일 서버도 같은 규칙(쿼리 `token=`). (c) 관리 API에 두 설정 읽기·쓰기(웹 화면은 W3).

### S8. 서버 기능 2 — ✅ 0f306678(검토 2회+재확인, 심각 1·중요 2·소항목 반영 뒤 승인; 화면은 W3; 실 TTS·ffmpeg 미실측)

- [x] **F9 대화 내보내기**: `GET /api/logs/export?format=md|txt|json&from=&to=` — BackgroundEvent·도구 요약 줄·중단 표식은 사람 말로 바꿔 쓴다. 파일 다운로드 응답.
- [x] **F12 진단 묶음**: `GET /api/diagnostics/bundle` → zip(버전, OS, GPU 목록, llama 빌드·백엔드, 비밀 키를 뺀 설정, 필수 파일 점검 결과, 최근 [진단] 줄, 로그 끝 300줄 — 대화 문장은 가린다). 가리기 규칙 테스트.
- [x] **F16 캐릭터 프로필 1단계**: 테이블 `characterProfiles`(이름, 컨셉, 캐릭터 이름, 사용자 호칭, 참조 음성 설정, LoRA 설정, 저장 시각). API: 목록·저장(현재 설정을 이름으로)·불러오기(설정에 덮기 → 재시작 필요 표시)·삭제.
- [x] **F17 재시작이 필요 없는 설정**: 설정 키를 "관리 패널 전용"(단가·컨셉 생성 재료 등)과 "재시작 필요"로 분류하는 표를 두고, 바뀐 키가 전부 관리 전용이면 재시작하지 않는다. 응답에 `restart_required`를 싣는다(웹 확인창·버튼 부제가 이 값을 쓴다).
- [x] **F18 참조 음성 미리듣기**: `POST /api/tts/preview`(감정, 참조 파일·대사·언어, 문장) → 메인 서버가 떠 있고 TTS가 켜져 있으면 TTS 서버에 직접 합성 요청(비밀값 헤더 포함) → wav 응답. 대화 중이면 409.
- [x] **F24 TTS 말 속도**: 설정 `TTS_SPEED`(0.8~1.3, 기본 1.0). 1.0이 아니면 합성 뒤 ffmpeg `atempo`로 후처리(ffmpeg 경로는 기존 필수 파일). 실패하면 원본 사용.

### S9. 자비스 새 도구 (서버+클라) — ✅ 18ec1315 서버 몫(검토 2회+재확인, 중요 3·사소 반영 뒤 승인; 배터리 도구 호출률 유지·인자 44→41(표본 4회)·memory 기본 켬; 클라 몫(memory 토글·view_file 첨부·routine_defs needs_confirm·뺀 도구 정리)은 K10)

- [x] **F19 기억 관리 도구**: 서버 실행 도구 `remember_fact`(내용·분류)·`forget_fact`(찾을 말) — 기존 기억 서비스 호출. 모델이 쓴 사실은 `extracted` 출처로 저장해 추출기가 고칠 수 있게 한다. 새 카테고리 `memory`(클라 허용 토글 기본 켬).
- [x] **F20 예약 루틴**: 알람·리마인더 도구에 선택 인자 `routine`. 만료 시 루틴 실행. 확인이 필요한 단계가 든 루틴은 예약 거부.
- [x] **F21 파일 보기**: 이미지 파일은 기존 업로드 경로로 첨부, 문서(PDF·docx)는 서버에서 텍스트 추출(`pypdf` 추가 — 순수 파이썬, 조건부 import).
- [x] 도구 토큰 상한 테스트(`tests/jarvis/test_jarvis_tools.py`)와 히스토리 예산 가드 재조정, 쓰지 않는 도구(`clipboard_history`·`ocr_active_window`·`set_night_light`) 처리는 배터리 결과로 결정.
- [x] 배터리: `devtools/eval/web_autosearch_battery.py`(자비스 모드)와 `devtools/eval/history_replay_probe.py`를 LoRA ON으로 돌려 기존 결과(자비스 21/21, 히스토리 24/24)와 비교. 떨어지면 새 도구 카테고리를 기본 꺼짐으로.

### W1. 웹 패널 1 (작은 것들) — ✅ 33aa74aa(검토 2회, 중요 1건 반영 뒤 승인; 사소 후속은 W2·S4·D1로)

- [x] **U2** [프로그램 종료]: 서버 실행 중·다운로드 진행 중·미적용 변경 중 하나라도 있으면 그 내용을 나열한 확인창. 네이티브 창 닫기는 `window.events.closing` 핸들러로 같은 조건 확인(`confirm_close=True`는 쓰지 않는다 — 프로그램 종료 때도 확인창이 떠서 창만 남음). 종료 중(`shutdown_event`)이면 통과.
- [x] **U3** 사이드바 하단 묶음([설정 적용]·[프로그램 종료]·언어·설명서 링크)을 `position: sticky; bottom: 0`으로. 700px 높이에서 보이는지 브라우저 확인.
- [x] **U4** 모니터링 표시등: 상태 낱말(실행 중/준비 중/꺼짐/오류)과 `title`, 꺼짐은 회색·오류만 빨강, 음성인식 표시등 추가, "발신" → "클라이언트 연결"(연결됨/없음).
- [x] **U10** API 입력칸 `grow`, `[hidden]{display:none!important}`, `input[type=date]` 어두운 색 + `:root{color-scheme:dark}`, [저장] → "키 저장".
- [x] **U15** 이름 통일: 메뉴 "TTS/필터/RAG" → "음성·감정·검색", 예/네 통일(네/아니오), 로그 [삭제] → [비우기], 음성인식 상태 원문 번역, 기억 탭 "윈도우 경계 log …" → 사람 말.
- [x] **U16** `boot()` 실패 시 카드 + [다시 시도], WS 끊김 배너, 핸들러 예외 격리(try/catch), `document.hidden`이면 1초 폴링 생략(복귀 시 즉시 재확인).
- [x] **U18** 미적용 표시에 바뀐 탭 이름을 나열(탭 버튼에 점), "변경 취소" 버튼(설정을 다시 읽어 폼 복원).
- [x] **D6** [서버 설정 초기화]·DB 복원·serverSettings 셀 편집 성공 뒤 페이지를 새로 읽는다(`location.reload()` — `applyConfig`의 "목록에 없는 값은 유지" 규칙 때문에 부분 갱신은 불완전). 서버 `import_db` 성공 뒤 `server_config.reload()`. `server_config.py` 머리 주석과 일치시킨다.
- [x] **U6** 첫 API 전환: 대상이 API이고 모델 ID가 비어 있으면 저장하지 않고 화면만 바꾼 뒤 LLM 탭으로 이동해 "서비스·키·모델을 고른 뒤 [설정 적용]" 안내. 확인창 문구 테스트(`test_web_ui_static.py`) 갱신.
- [x] **U11** 업데이트: 클릭 시 확인창(버전·용량·서버가 멈추고 패널이 다시 뜸·미적용 변경 경고). 오류는 사람 말(릴리스 없음·연결 실패·검증 실패). 서버가 예외 종류를 구분해 코드로 보낸다.
- [x] **U12** 다운로드: 받은 양이 있으면 취소 확인, 실패 행 빨강 + [다시 시도], 오류 사람 말(S4 D17과 같은 코드 사용).
- [x] **U13** 컨셉 생성: 칸이 비어 있지 않으면 덮기 전 확인 + [이전 글로 되돌리기](한 번), 문구 "상단 '적용'" → 실제 위치, "클라이언트에서 이관됨" 정리.
- [x] **검증 신규 N2**: DB 복원·로그 초기화 뒤 DB 브라우저 표와 기억 탭을 다시 읽는다(복원 뒤 옛 행 기준 편집 방지).
- [x] **검증 신규 N3**: 업데이트 staged 이후 [취소] 버튼 끔(S4 D12와 짝).

### W2. 웹 패널 2 — ✅ c63c77f3(검토 2회, 중요 2건 반영 뒤 승인; W1·S2·S3·S4a·S4b 후속 포함)

- [x] **U1** 결과 알림: 사이드바 [설정 적용] 위 한 줄 알림(성공 초록·경고 노랑·실패 빨강, 실패는 닫을 때까지 유지, 누르면 모니터링 탭). 각 탭의 `log()` 래퍼에서 분기(서버 WS 로그 핸들러는 건드리지 않는다).
- [x] **U5** 라이브러리: `/api/state.downloads`에 `installed`·`size_bytes`(알면)·`available`을 싣고 행에 "설치됨" 배지·용량·"다시 받기"; 리포 ID가 빈 항목은 처음부터 비활성 + "준비 중"; ASR 1.7B는 설치 전 비활성. 설치 판정은 스레드에서.
- [x] **U7** 숫자 입력: change 때 칸 옆 사유, 적용 시 범위 밖이면 차단(기존 저장값이 범위 밖이면 경고만). 서버 PUT `/api/config`도 숫자 키가 숫자로 해석되지 않으면 400(사유)을 돌려준다(S1 D5의 기본값 대체는 마지막 방어선 — S1 검토 후속). 범위를 API 화면과 맞춤(temperature 0~2, top_p 0~1, min_p 0~1, top_k 0~200, 반복 벌점 0.5~2, presence/frequency −2~2, 컨텍스트 2048~262144, 스레드 1~코어 수). 컨텍스트에 단위 "토큰"과 자비스 하한 경고(도구 목록 + 3,000). 빈 칸 기본값을 DB 기본값과 맞춤(temperature 0.8).
- [x] **U8** 첫 실행 카드: 준비가 끝나기 전까지 모니터링 탭 위에 "시작하기"(① 필수 파일 n/7 ② 대화 모델 ③ 캐릭터 ④ 시작, 각 탭 이동 버튼). [시작]을 누를 때 같은 점검으로 빠진 것을 확인창에 나열. 점검은 GPU 재열거 없이(기동 점검 결과 재사용).
- [x] **U9** LLM 탭: 설명서(`docs/manual/ko/server/llm.md`)의 쉬운 문장을 카드 아래 한 줄로. MTP·SWA·캐시 양자화·GPU 레이어·분할·샘플링은 `<details>` "고급 설정"으로 접고, 샘플링에 [기본값으로]. id와 이벤트 위임 유지.
- [x] **U14** 접근성: 숫자·select에 `for`/`id`, 파일 선택기·DB 표·사용량 행에 tabindex + Enter/Space, 모달 Esc 닫기, 토글 글자 대비 4.5:1 이상.
- [x] **U19** [진단 정보 복사](S8 F12의 요약 텍스트 버전을 클립보드로), 로그창 [복사]·"경고·오류만"·세로 크기 조절.
- [x] **U20** 모니터링: GPU 부하 %(`gpu_load`, 없으면 "—"), 클라이언트 연결 수, 올라간 모델 이름·컨텍스트, 최근 [진단] 두 줄 고정.
- [x] **내장 그래픽 기본 해제(조사 A8 #9, 웹 쪽)**: 저장된 GPU 구성이 없는 첫 설치에서, 외장 GPU가 있으면 `integrated` 장치는 기본 체크 해제하고 "(내장)" 표시. 내장만 있으면 API 모드 안내 한 줄.
- [x] **릴리스 노트 링크(조사 A8 #14, 서버 쪽)**: 업데이트 피드가 릴리스 페이지 주소(`html_url`)를 싣고 업데이트 탭에 "변경 내용 보기" 링크.
- [x] **DB 열기 실패 카드**: S4에서 상태에 실린 사유를 모니터링 탭 위 카드로(DB 탭 복원 안내).

### W3. 웹 패널 3 (서버 기능 화면) — ✅ a1d55473(검토 2회, 중요 1·참고 6 반영 뒤 승인; F11은 ui_prefs+레지스트리 유무, 실 HKCU·재시작·미리듣기 미실측)
S4·S7·S8의 새 설정·동작에 화면을 붙인다: 진단 로그 파일 토글(D18), DB 자동 백업 켜기·보관 개수(D19), "다른 기기에서 접속 허용" 토글과 접속 토큰 만들기·복사·끄기(S2 2단계), 서버 자동 시작·로그인 시 패널 실행 토글(F11 — 관리 앱 쪽 구현 포함: 패널 기동 시 `supervisor.start()`, HKCU Run 등록은 `winreg`), 기억 탭 [새 대화 시작](F3), DB 탭 [대화 내보내기](F9), [진단 묶음 저장](F12), 캐릭터 탭 프로필 저장·불러오기(F16), [설정 적용] 부제에 재시작 필요 여부(F17), TTS 탭 [미리듣기](F18)·말 속도(F24).

### K1. 클라이언트 공개 차단·씬 — ✅ 8d221ba0(검토 승인, 사소 후속은 K3로)

- [x] **R6(씬)** `MainScene.unity`의 영속 호출 `SendRestartingToServer`를 초기화 탭 ResetButton·비밀번호 탭 PasswordApplyButton·잠금 확인 카드 ConfirmOk·ConfirmCancel에서 지운다(일회성 에디터 도구를 만들어 배치로 실행하고 씬 저장, 도구는 남겨 둔다). 의도된 "서버 재부팅" 버튼만 남기고 그 버튼에는 확인 카드(런타임 생성, 기존 확인 카드 스타일)를 붙인다. EditMode 테스트: 씬 YAML에서 `SendRestartingToServer` 영속 호출이 허용된 버튼 하나뿐인지.
- [x] **R5** `scripts/package-release.ps1`을 허용 목록 방식으로: `OpenMascotAI.exe`, `UnityPlayer.dll`, `GameAssembly.dll`, `baselib.dll`, `UnityCrashHandler64.exe`, `D3D12/`, `OpenMascotAI_Data/`(단 `Plugins/ARM64/`, `StreamingAssets/Keyword/` 제외), `CharacterPacks/`, 고지 파일(`THIRD_PARTY_NOTICES.md`, `LICENSE`). 서버 zip에서 `tests/`·`devtools/`·`docs/`·`CLAUDE.md` 제외(G8). `Intro/Model/UpdatePlan.cs` 금지 접두어에 `Jarvis/`. `Editor/PlayerBuild.cs`가 빌드 뒤 exe 옆 `version.txt`(bundleVersion)를 쓰고 `Plugins/ARM64`·`StreamingAssets/Keyword`를 산출물에서 지운다(G13). 패키징은 `version.txt`와 ProjectSettings 버전이 다르면 중단. 테스트: UpdatePlan 금지 접두어, PlayerBuild 후처리의 순수 부분.
- [x] **R8** 잠금: 잠금 확인 카드에 "비밀번호를 바꾼 적이 없다면 3545"; 잠금 화면에 [비밀번호를 잊었나요?] → 2단계 확인 → 설정 초기화(기존 초기화 경로) 후 재시작; 잠글 때 로그창·매핑 창도 닫기; 비밀번호 변경 성공 문구. 런타임 생성 UI는 기존 확인 카드·폰트 토큰 스타일로.
- [x] **D35** 비밀번호 탭 마지막 칸 Enter(`GUI/InputHandler.cs`의 Enter 판정만 끝값 포함).
- [x] **D33** 창 닫힘 콜백의 SetActive 오류: `WindowAnimator.OnDisable`에서 부르는 닫힘 콜백이 비활성화 도중 `SetActive`를 부르지 않게(다음 프레임으로 미루거나 이미 비활성화 중이면 건너뜀). "닫힘 콜백은 정확히 1회"와 "알파 0 프레임 렌더 금지" 유지. `-uianimdebug` 덤프로 확인.
- [x] **D34** 사운드 탭 출력 장치 드롭다운 높이를 행 높이에 맞춘다(`Editor/SoundTabBaker.cs` + SelfCheck + 재베이크).

### K2. 클라이언트 견고성 1 — ✅ 32018c4a(검토 2회, 막는 1건·중요 2건 반영 뒤 승인; 사소 후속은 K3로)

- [x] **D20** 메인 창 핸들: 정적 핸들이 유효하면 재사용 → `GetActiveWindow` → 자기 pid의 `UnityWndClass` 최상위 창 열거 순으로 찾고, 0이면 몇 프레임 재시도. 트레이도 같은 함수를 쓴다.
- [x] **D22** 설정 폴백 세션: `SettingsService`에 자동 저장용 `SaveAuto()`(폴백 상태면 저장 안 함)를 두고 부팅 자동 저장 호출(`ServerClient.Transport` 헬스 OK, `LockController`, `SoundOutputApplier`)을 그쪽으로. 사용자가 명시적으로 저장하면 기존 파일을 `settings.json.unreadable-<시각>.bak`으로 복사한 뒤 쓴다. EditMode 테스트.
- [x] **D23** 단일 인스턴스: 씬 로드 전(`RuntimeInitializeOnLoadMethod(BeforeSceneLoad)`)에 이름 있는 뮤텍스(`Local\OpenMascotAI.Client`). 이미 있으면 기존 창을 앞으로 가져오고 종료. 트레이 재시작·업데이트 적용으로 뜬 새 프로세스는 옛 pid 종료를 최대 10초 기다린 뒤 뮤텍스를 잡는다(명령줄 인자로 옛 pid 전달).
- [x] **D24/F1** 카톡 캡처: 바쁨·미연결이면 캡처를 저장하기 전에 버린다. 버리는 모든 분기에서 파일 삭제. 기동 때 `persistentDataPath/Captures`의 1시간 넘은 파일 정리.
- [x] **D25** 자비스 저장소(메모·타이머·루틴·확인 기억): 설정 저장과 같은 임시 파일 → 교체 헬퍼 공유. 파싱 실패 시 원본을 `.corrupt-<시각>.bak`으로 옮기고 빈 목록(확인 기억은 복원 대상 아님). 기존 "손상 파일은 빈 목록" 테스트 유지.
- [x] **D26** 끊긴 턴 정리: 끊김·대기 회계 TTL 만료 때 대기 중인 턴이 없고 재생 중이 아니면 마이크 억제만 푼다(말풍선은 닫지 않음). 관찰 잠금은 거는 순간 안전 타이머를 시작하고, 업로드 타임아웃 600초 → 30초.
- [x] **D27/F6** 마이크·리얼톡·생각 모드: 끊기기 직전 켜져 있던 상태를 기억했다가 헬스 OK 뒤 복원(ASR 준비 전이면 몇 초 간격으로 재시도, 소형 모델 판정·잠금 중이면 리얼톡 복원 안 함, 사용자가 끊긴 동안 직접 끈 것은 복원 안 함). "시작할 때 마지막 상태로 켜기" 설정(기본 꺼짐, 기타 탭).
- [x] **D28** 전역 핫키: 조건이 안 맞으면 플래그를 버리고 한 번 안내(말풍선 "서버에 연결된 뒤에 캡처할 수 있어요"). `RegisterHotKey` 실패 시 1회 안내. `DontDestroyOnLoad` 중복 가드.

### K3. 클라이언트 견고성 2 — ✅ d0e653b5(검토 승인, 중요 2건·사소 7건 반영; K1·K2 후속 포함, 사소 후속은 K4~K6로)

- [x] **D29** 입력 도구: 지정 창을 못 찾으면 실패로 보고, 입력 직전 전경 창 확인. 전원 도구는 API 반환값으로 판정(잠금 API 선언을 `bool` 반환으로).
- [x] **D30** 마이크: 녹음 중 `Microphone.IsRecording`과 위치 전진을 주기적으로 확인해 멈추면 오류 상태·안내. 마이크 시작 실패는 VAD 없음과 다른 전용 코드·문구.
- [x] **D31** 폴더 별칭: 문서·사진·음악·동영상·다운로드를 `SHGetKnownFolderPath`로. 내용 검색은 오프라인·회수(RECALL_ON_DATA_ACCESS) 속성 파일을 건너뜀. 기존 테스트는 주입식 폴더 조회로.
- [x] **D32** 자비스 `open_log`·`open_settings`는 열려 있으면 앞으로 가져오기만(토글 아님).
- [x] **D36** 인트로 다운로드: 진행률이 30초 멈추면 중단하고 실패 화면. VAD 주소를 커밋 고정 주소(`resolve/<commit>`)로, 쓰기 불가면 `persistentDataPath` 폴백. 업데이트는 sha256 사이드카가 없으면 자산 크기·digest로 검증.
- [x] **D37** 디스플레이 변경: 트레이 WndProc에서 `WM_DISPLAYCHANGE`를 받아 표시 모니터 선택을 다시 적용하고 캡처 영역 갱신(자동 복구 위치는 저장하지 않음).
- [x] **D21** 인트로 서버 확인: `/health` 503은 "서버가 준비 중이에요"로 구분해 2초 간격 최대 180초 재시도(진행 표시). 연결 실패는 지금 화면 + 30초 카운트다운 뒤 자동 "그래도 시작". 인트로 동안 카드 밖은 클릭 투과. 새 문구는 G14.
- [x] **인트로 실패 사유 구분(조사 A8 #17)**: 다운로드·업데이트 실패 문구를 사유별로(쓰기 권한·디스크 공간·네트워크). 앱 폴더에 쓸 수 없으면 기동 때 한 번 알린다.
- [x] **릴리스 노트·버전 불일치 안내(조사 A8 #14, 클라 쪽)**: 업데이트 질문 화면과 업데이트 탭에 "변경 내용 보기"(릴리스 `html_url`). `VersionCompat` 문구를 어느 쪽이 낮은지에 따라 나누고(클라가 낮으면 "클라이언트를 업데이트하세요"), 불일치 때 말풍선으로도 한 번 알림.

### K4. 클라이언트 성능 — ✅ 2c3e5593(검토 승인, 중요 1건 반영; Medium MSAA 끔은 G18; 기존 저사양 프리셋 fps·VRM 안내는 사용자 확인)

- [x] **P24** `GraphicsApplier.Apply`: `ppl.enabled = PostProcessAaMode(c) != 0`. 끌 때 TAA가 남긴 카메라 투영 설정(`ResetProjectionMatrix`, `nonJitteredProjectionMatrix`)을 되돌린다. 실측 근거는 보고서 부록 A.3.
- [x] **P20/G1** `AppSettings.graphics.frameLimit` 기본값을 60fps에 해당하는 값(`(60-30)/270`)으로. 기존 파일 값은 유지. 관련 테스트 기대값 갱신.
- [x] **P21·P22/G2** 프리셋: Low·Medium·VeryLow `vsync: 0`(에셋 + `QualitySettings.asset`의 해당 레벨 + 시더). High MSAA는 먼저 MSAA 4x/끔 캡처를 캐릭터 가장자리 확대로 비교해 차이가 없을 때만 끈다. 그래픽 탭 프레임 슬라이더 옆에 현재 fps 값. 동적 해상도 토글은 D3D11에서 효과가 없다는 안내(툴팁/부제).
- [x] **P23/G3** `CharacterManifest.textureQuality` 기본값: 새로 가져오는 캐릭터 매니페스트에 `Down4096`을 명시해 쓴다(필드가 없는 기존 매니페스트의 해석은 `Original` 그대로 — 기존 캐릭터가 바뀌지 않게). 테스트 갱신.
- [x] **P25** 파일 색인: 판정 키에 `j.enabled` 포함, 꺼져 있으면 `FileIndex.Start(null)`(정지). 마스터 토글(설정 탭·트레이) 변경 때 `ApplyFileIndexSettings()`. 스레드 우선순위는 `finally`에서 복원.
- [x] **P27** 로그창: `ChatRow`에 (텍스트·폭·폰트 크기·폰트 에셋) 키의 크기 캐시, 행 생성 배치를 시간 예산(프레임당 6ms)으로. 강제 갱신은 배치 끝에 한 번.
- [x] **P29** 가이드 이미지: 표시 높이(260) 기준으로 축소한 텍스처로 교체하고 원본 파괴, `SpriteMeshType.FullRect`, 설정창을 닫거나 문서를 다시 그릴 때 텍스처·스프라이트 파괴.
- [x] **P30** VRM 모션: 체크·프리셋 변경 재빌드는 매니페스트(폴더) 클립만 증감하고 기본 52개는 유지. 내장 체크 변경은 재로드 없이 재생 필터만.
- [x] **P31** 핫키 캡처: 버퍼 재사용, `BGRA32`로 바로 올린 뒤 알파만 채움, 긴 변 1920으로 축소해 보관·전송.
- [x] **P32** 프로젝트 설정: Frame Timing Stats 끔, 물리 `SimulationMode.Script` + 레이캐스트 직전 `Physics.SyncTransforms()`, `skinWeights` 4(VRM 관절 품질), Log 종류 스택 트레이스 None. IL2CPP Master는 빌드 시간이 늘어 릴리스 스크립트 옵션으로만.
- [x] **P26(텍스처)** 이모지 시트(`Assets/Icons/Emojis/sheet_twitter_64.png`) 밉맵 끄고 압축, 버튼 PNG 512² 24장 압축, `screen.png`·`screen_outline.png` 압축 — `.meta` 추적 여부를 먼저 확인하고, 표시 품질을 캡처로 비교.
- [x] **P28/G15** 동적 폰트 3종 아틀라스 4096 → 2048(로컬 에셋, 커밋 대상 아님).
- [x] 수용 기준: `.superpowers/audit/reports/client_measure.py`로 기본값 유휴 측정이 보고서 §4.2의 "60fps + MSAA 끔 + 텍스처 4096" 행에 가까워지는지(새 설치 기본 설정 기준).

### K5. 자비스 안전 (클라) — ✅ e3365d7c(검토 3회, 안전 중요 4건·정정 5건 반영 뒤 승인; S14 req_id·M13 tts_enabled는 서버 S7 전까지 구 서버 폴백)

세부는 비공개 부록 S4·S5·S6·S13·S14.
- [x] 인자가 붙은 앱 실행은 기본 확인(예외 허용 목록), 시작프로그램 폴더·앱 데이터 폴더 쓰기와 실행 확장자 파일 쓰기는 확인, 열기 계열은 문서·미디어 허용 목록 + 판정과 실행이 같은 정규화 경로. 서버 `Core/jarvis/risk.py`와 파리티 테스트.
- [x] 브라우저 탭 닫기: 제목 값을 환경 변수로 넘겨 스크립트에 끼우지 않는다. 기존 테스트 갱신.
- [x] 확인의 "응" 판정: 모든 낱말이 긍정(여러 단어 항목이 덮는 것 포함)일 때만 승인, 머뭇거림 낱말은 거부. 고위험 그룹(PowerShell·전원·강제 종료)은 화자 등록이 있을 때만 음성 승인(없으면 클릭·타이핑만). 표 테스트.
- [x] 읽기 → 반출 턴 표식: 같은 턴에서 읽기 계열 뒤의 반출 계열(주소 열기·네트워크)은 확인. 새 채팅·취소 때 초기화, 루틴도 같은 표식.
- [x] `tool_request`: 대기 중인 채팅 턴이 있을 때만 받고(S7의 `req_id`가 있으면 대조, 없으면 구 서버로 보고 기존 동작), 턴당 실행 수를 클라에서도 센다. 도구 신호가 대기 회계를 연장하는 횟수·시간 상한. 서버 주소가 루프백이 아니면 자비스 탭에 경고와 동의.
- [x] **C8·G5** 확인 패널: 동작을 사람 말로(전원 동작 표), 버튼 아래 "이 동작만 기억합니다", 전원·강제 종료는 기억 대상에서 제외, Esc = 아니오, 패널이 떠도 입력창을 누를 수 있게.
- [x] **C17** 입력 도구 확인 문구에 대상 창, 60자 넘는 내용은 상세 영역에 전문.
- [x] **M2** `mascot move_to`(값: 모서리·가운데 — 좌상·우상·좌하·우하·가운데) 구현. **M13** `mascot_status`에 TTS 상태(`/health.tts_enabled`, S7). 자비스 탭 라벨 "마스코트 자신 — 표정·크기·위치 바꾸기"를 실제 동작(창·모드·위치·캐릭터·종료)에 맞게 고친다(검증 V7).
- [x] 검증 신규: `tool_request`의 한마디 말풍선 표시를 자비스 허용 검사 뒤로.

### K6. 클라이언트 UI 1 — ✅ 863efb86(검토 2회, 사소 5건 반영 뒤 승인; K1·K3·K4 후속 4건 포함; 영어 값 라벨 폭은 K7 C16 ⑥으로)

- [x] **C1** 서버 `error` op의 `message`를 5~8초 말풍선으로(사람 말 + "서버 모니터링 탭의 LLM 로그를 확인하세요"). 채팅 전송 직후 "생각 중…" 말풍선(✕로 취소 = `ForceStopResponse`). 말풍선 표시를 끈 사용자는 기존 동작.
- [x] **C2** 전송 실패(미연결·설정창 열림·잠금)면 입력 글을 남기고 사유를 말풍선으로. 입력창 placeholder "메시지 입력 · Enter로 전송"(런타임 생성, 글자가 있으면 숨지 않는 규칙과 충돌 없게).
- [x] **C4** 대기 모션 간격 값 라벨에 "분", `chat.keyboardInput`을 꺼면 입력창을 숨긴다(실제 동작 구현).
- [x] **C5** 로그 삭제 확인 문구에 "이 대화에서 추출한 기억도 함께 지워지며 되돌릴 수 없습니다", 한 건 삭제도 확인.
- [x] **C6** 상태등: 서버 끊김은 Error(빨강), 첫 연결 전은 "연결 중"(깜빡임 없이 주황), 마우스를 올리면 라벨("서버: 연결 끊김" 등). 트레이 툴팁에 연결 상태.
- [x] **C7** 말풍선: 문장을 붙일 때 맨 아래로 스크롤하되 사용자가 위로 올렸으면 유지, 마우스가 말풍선 위에 있으면 닫기 보류.
- [x] **C10** 트레이·우클릭 "마스코트 보이기" → 체크 표시 토글 "마스코트 표시"(잠금 중에도 허용). `TrayMenuModelTests` 갱신.
- [x] **C11** 호출 활성화: 토글 아래 안내("켜면 '{이름}'이 들어간 말에만 반응해요"), 공백 무시·이름 일부(2자 이상 낱말) 일치 허용.

### K7. 클라이언트 UI 2 — ✅ 25fea2b6(검토 2회, 사소 4건 반영 뒤 승인; 로그 검색 서버 몫은 S7; 구분선 문구 '여기부터 캐릭터가 기억하는 대화')

- [x] **C3** 설정창: 미저장 변경이 있으면 확인 버튼 강조와 "저장 안 된 변경 있음", ✕·메뉴로 닫을 때 확인 카드. 메뉴 "설정"은 열려 있으면 앞으로 가져오기만. 즉시 적용 카드에 "즉시 적용" 배지. 서버 탭 확인 버튼 잠금 이유 표시.
- [x] **C12/F7** 로그창: 우클릭 "복사"(행 본문), 먼저 말 건 턴은 "화면을 보고 먼저 말함"·"알림을 보고 말함" 캡션, "위치·크기 초기화"를 캐릭터 우클릭 메뉴에도 추가, 툴바에 검색 칸(서버 `log_query`에 `q` 인자 — 서버 쪽 작은 변경 포함)과 결과 강조.
- [x] **C13** 전송 뒤 입력창 포커스 유지(관찰 정책은 입력창이 비어 있고 10초 넘게 입력이 없으면 "조작 중"으로 보지 않게), ↑로 직전 입력 불러오기, Esc로 맨 위 창·말풍선 닫기.
- [x] **C14** 첫 실행 1회 안내 말풍선("캐릭터를 우클릭하면 메뉴가 열려요"), 초기화 카드에 지워지는 것·남는 것 요약, 초기화 때 "다시 묻지 않기" 목록도 함께 초기화(`ResetTabBaker` 문구·SelfCheck 상수 + 재베이크).
- [x] **C16** 표기 통일: 리얼톡, 비밀번호, 감정 카드(설정 토글 이름), 마이크 기본 라벨 표시용 번역(저장 매칭 키는 원문 유지), 기타 탭 값 라벨 폭, 저장할 것이 없는 탭(가이드·About·디버그·초기화)은 하단 확인·취소 숨김.

### K8. 클라이언트 기능 1 — ✅ ded10b3d(검토 2회, 명세 2·참고 3 반영 뒤 승인; S7 검토 발 (a)~(f) 포함)

- [x] **F3** 트레이·캐릭터 우클릭 "새 대화 시작" → 확인 카드 → `new_conversation` op. 로그창은 `window_start_log_id` 위치에 `── 새 대화 ──` 구분선(자동 트리밍 경계에도 같은 선: "여기부터 캐릭터가 기억하는 대화").
- [x] **F5** 서버 탭 상태 줄 꼬리(API 모드·웹 검색 켬), 상태등 옆 작은 "외부 전송" 표시(API 모드일 때만).
- [x] **F10** 트레이 "조용한 모드"(목소리 끔) 토글 → 페이로드 `tts:false`.
- [x] **F22** 하루 첫 접속 때 `greeting` op(설정 "하루 첫 인사" 기본 켬, 기타 탭).
- [x] **S2 2단계(클라)** 서버 탭에 접속 토큰 입력칸(베이커), WS 쿼리·HTTP 헤더·음성 URL에 토큰 전달.

### K9. 클라이언트 기능 2 — ✅ f73bdee7(검토 2회, 중요 1·사소 6 반영 뒤 승인; 두 대기열은 IdleDeferral 공통 기반; 실제 핫키 등록·Pause 지정은 PlayMode 확인)

- [x] **F8/C9** 전역 핫키 설정(캡처·영역 캡처·마이크 토글·말 멈추기·입력창 열기): 설정 스키마 섹션, 키 입력받는 행(런타임 조립), 등록 실패 안내. 트레이에 "화면 캡처" 항목.
- [x] **F13** 방해 금지: 시간대(시작~끝), 활성 창 프로세스 목록(쉼표), 트레이 "30분·1시간 조용히". 리얼톡 캡처·알림 발화 모두 적용. 판정은 순수 로직(asmdef) + 테스트.
- [x] **F14** 알림 필터: 앱 허용·차단 목록, 앱별 최소 간격, 바쁠 때 큐(최대 10건) → 한가해지면 "놓친 알림 n건" 모아 한 번(카톡 이미지는 마지막 한 장).
- [x] **F15** 자비스 탭에 타이머·알람·할 일·메모·루틴 목록(런타임 행, 항목당 삭제 버튼).

### K10. 창 UI 배율 — ✅ 72608375(검토 2회, 명세 1·주의 3·사소 반영 뒤 승인; S9 클라 몫(memory 토글·view_file 첨부(png·jpg)·routine_defs needs_confirm·예약 루틴 실행(G20·G21)·뺀 도구 정리 92개) 포함; 125·150% 화면 캡처는 최종 검증)
- [x] **C15** 기타 탭 "창 배율 100/125/150%": 설정·로그·매핑 창과 컨텍스트 메뉴의 루트 스케일에만 적용. "배율 1 전제" 지점(`WindowResizeGrip`, `ContextMenu`, 저장 크기 클램프, 창 등장 애니메이션)을 전부 확인. 화면 캡처로 125·150% 확인.

### D1. 설명서·최종 — ✅ d8045ab7(검토 2회, 막는 4·사소·점검표 누락 반영 뒤 승인; 라이선스 미확인 11건·Live2D 확장형 앱 여부는 사용자 문의; 최종 검증 항목은 별도)
- [x] **R2** 설치 문서 순서: requirements.txt만 → 패널 → 라이브러리에서 GptSoVits 받기 → `pip install -r Lib/GptSoVits/requirements_onnx.txt`(C++ Build Tools 필요 안내). `install-server.md`, 서버 README, `requirements.txt` 주석, 영문판.
- [x] **R10** 루트 `THIRD_PARTY_NOTICES.md`(Live2D Cubism SDK, UniVRM, onnxruntime, TextMeshPro, 폰트, GPT-SoVITS, FFmpeg GPL v3 — 서버가 받는 자산 포함, 확인한 라이선스만). Live2D 확장형 앱 해당 여부는 사용자 문의 사항으로 문서에 명시.
- [x] **R11** 루트 `LICENSE`(하위 LICENSE와 같은 MIT 본문 확인 뒤), README의 기본 캐릭터 팩·폰트 안내 정정.
- [x] **M1~M15** 보고서 §7 각 줄 정정(한·영). 새 기능(F3·F5·F8·F10·F13·F14·F22·F23·F24, 접속 허용·토큰, 자동 백업, 진단 로그) 설명 추가. 제거·재설치 절(M14), 시작하기 보강(M15).
- [x] API 모드 최소 설치 절(조사 A8 #20): requirements.txt → 패널 → API 키 → 시작, 감정 모델만 선택.
- [x] 파이썬 버전 표기(S1 검토 중 발견): 루트 `README.md` 100행 부근 "Python 3.11~3.13"은 틀리다 — `Core/observe/handler.py`가 3.12+ 전용 문법(f-string 식 안의 백슬래시)을 쓴다. 설치 문서 전부 "3.12 이상(권장 3.13)"으로.
- [x] 릴리스 점검표 `docs/release-checklist.md`: 기능별 수동 실측 항목을 한 장으로.
- [x] 최종 검증: 서버 전체 테스트, i18n, EditMode, 빌드, 실서버 + 실빌드 종단 확인(채팅·자비스·리얼톡·새 대화·조용한 모드·핫키), 클라이언트 유휴 재측정, kv_probe 재측정. — ✅ 2026-10-02 실측: 서버 4165/3·scripts 64·EditMode 3099/3100·빌드 Success; 실서버 종단(kv_probe 자비스 연속 턴 182~254, replay 24/24, new_tools 6/6, new_conversation·greeting·tts:false·/notify·토큰·export·진단 묶음·프로필·무재시작·TTS_SPEED·미리듣기) 통과; 실빌드 스모크 통과; 유휴 CPU 20.5~20.8%(기준 22.1)·VRAM 483MB; 심각·중요 0, 사소 3(WS 거부 ERROR 줄 → db0028ad에서 수정, 루틴 저장 발화 last_n 누락 경향, 메뉴 배율 설계); 미실측: 토큰 칸 가림 표시, 실제 휠 스크롤, 인트로 캡처, TTS 음질, 다른 PC·API 모드
### S12. 자비스 히스토리 오염(글래스 보고) — ✅ (검토 2회, 중요 1 반영 뒤 승인; 2026-10-02 추가 묶음)
- [x] 재현: 거절 추종 7/9→9/9, 안경 엉뚱 도구 3/3→0/3(supported_tools), 24/24, 배터리 20/20; 반복 기록 허위 완료는 미재현(가드·정리로 예방)
- [x] 기록 복원 위생·쌍 상한(G25), 허위 완료 가드·XML 툴콜 폴백 실행·목록 밖 도구 서버 반환·빈 필수 인자 누락·supported_tools·undo_last 설명·타이머 만료 알림 문구·JARVIS_TEMPERATURE(G26), 프로브 그룹(repeat·refusal·glass·args)

### S10. 서버 코드·문서 정합 소정리 (D1이 찾은 코드 쪽 불일치) — ✅ 7adc98ab(검토 승인 + 소항목 4; 2026-10-02 추가 묶음)
- [x] API 모드 준비 판정(`readiness.required_essentials`: 감정 모델 + 켠 기능의 엔진만) · 자동 시작 동일 판정 · 기동 로그 "N/N 정상 (API 모드 기준)"
- [x] 진단 로그 안내(1MB·이전 3개), 종료 확인 문구(`.part` 이어받기), 리눅스 CUDA 문구(릴리스에 있어도 받지 않음), About 탭(분류기·transformers 제거, sherpa-onnx·pypdf·화자 모델·FFmpeg GPL v3, ddgs 여러 엔진), TTS 의존성 pip 안내(`requirements_onnx.txt`), 서버 zip 고지(THIRD_PARTY_NOTICES.md)
- [x] ddgs 지역값: 글 검색 `kr-ko`(위키백과 ko·Google 한국어), DuckDuckGo 엔진만 `kr-kr`(ddgs 9.16 비공개 엔진 캐시 의존 — 판 올리면 테스트가 잡음)

