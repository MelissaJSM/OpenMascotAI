# 성능 최적화 — 핫패스 효율 리뷰와 적용 (3차 정리 3단계)

- 작성: 2026-09-17
- 상태: 구현 완료(2026-09-17) — 서버 A-1~A-7·클라 A1~A10(ProgramMonitor 제외)·누수 4건 적용, pytest 2498+·EditMode 2026/2027·씬 스캔 0·Win64 빌드·i18n 44 OK. §4 사용자 측정 대기.
- 배경: 8월 최적화(TTS 하이브리드·슬롯 고정·RAG 임계값·이미지 워밍업 / 클라 캡처·유휴·기동)와 이번 1·2단계 정리 뒤, 서버·클라이언트 핫패스를 정적 효율 리뷰(각각 opus 서브에이전트, 서버는 스크래치패드 마이크로벤치 병행)로 다시 훑었다. 결론: **틱·턴의 CPU는 이미 얇고**, 남은 것은 (1) 무한 증가·누수 버그, (2) 이벤트 루프/메인 스레드를 막는 동기 작업, (3) 프레임당 작은 할당이다. LLM·TTS 생성 지연 자체는 범위 밖.
- 제약(재제안 금지 항목 준수): MTP 자동 해제·파이프라인 스트리밍 변경·swa-full·venv, 투명 창 유휴 프레임 절감·OnDemandRendering·DirectComposition은 다루지 않는다.
- CLAUDE.md(클라) 6번 "성능 변경은 디버그 탭 측정 모드로 전후 수치를 남긴다"는 헤드리스로 수행할 수 없으므로, **적용 항목은 검토만으로 확실하고 테스트·컴파일로 검증되는 것으로 한정**하고, 전후 수치는 §4의 사용자 측정 목록으로 넘긴다.

## 1. 분류 원칙

- **A. 지금 적용**: 동작 동일(또는 버그 수정)이 검토만으로 확실하고, 기존/신규 테스트나 컴파일·씬 스캔으로 검증 가능. 위험 낮음.
- **B. 사용자 실측 필요**: 이득이 실사용 조건(GPU·LLM·실제 화면·마이크·설치 캐릭터 수)에 달려 있거나 동작이 바뀌는 것. 측정 방법과 후보 변경만 적는다.
- **C. 검토했지만 제외**: 이미 잘 돼 있거나 이득이 측정 불가한 것.

## 2. 서버 (A 적용 7건)

| # | 위치 | 문제 | 변경 | 검증 |
|---|---|---|---|---|
| A-1 | `Core/observe/guard.py` `note_call` | 로컬 모드에서 `_calls` deque가 통과 틱마다 커지고 아무도 trim하지 않음(1만 틱 = 1만 항목) | `note_call`에서 append 뒤 `_trim(now)` | `tests/observe/test_observe_guard.py` + 신규(2시간 시뮬레이션에서 유계) |
| A-2 | `Core/observe/frame_gate.py` `compute_dhash` | 720p JPEG 전체 디코드 + 921KB 회색조 버퍼 후 9×8 축소 | `img.draft("L", (72, 64))` 1줄(JPEG DCT 스케일 디코드, 다른 포맷 no-op). 실측 5.50→2.33ms(720p)·10.5→3.7ms(1080p), 해시 실질 동일(임계값 10 대비 ≤2비트 편차 가능) | `tests/observe/test_frame_gate.py` + 신규(draft 유무 해시 동일) |
| A-3 | `Core/server/handlers/logs.py` + `Core/db/sql.py` | 클라 로그창이 `limit=0`(전체)로 조회 → 5만 행이면 1.16s 쿼리 + 20.8MB 프레임, `json.dumps` 60ms가 이벤트 루프 안 | 상한 `LOG_QUERY_MAX_ROWS = 2000`(최신순). 응답 계약 불변. (클라 "더 보기" 페이징은 B) | `tests/server/test_ws_logs.py` 신규 |
| A-4 | `Core/db/sql_schema.py` | `logs(userTime)` 인덱스 없음 → 정렬 조회가 전체 스캔 + 임시 B-트리 | `idx_logs_userTime(userTime DESC, id DESC)` 멱등 생성. 실측 20.7→2.2ms(5만 행, limit 100) | `tests/db/` EXPLAIN QUERY PLAN |
| A-5 | `Core/server/app.py` `/hb/state` | 초당 1회 폴링에서 `gpu_report()`(3.4ms, Vulkan 열거+PDH)를 이벤트 루프에서 동기 호출하는데 소비자가 GPU 필드를 읽지 않음 | `?gpu=1`일 때만 싣고 `asyncio.to_thread`로 | 기존 4개 테스트 + 신규 |
| A-6 | `Core/speech/audio_store.py`·`app.py` | `temp_images/`에 TTL·기동 정리가 없어 취소·크래시 파일이 영구 잔존 | `cleanup_temp_images_dir(max_age)` 신설, lifespan 기동 정리 + 30분 스윕 | `tests/server/test_audio_cleanup.py` |
| A-7 | `Core/speech/audio_store.py` `audio_cleanup_loop` | 파일 스윕(listdir+getmtime)이 이벤트 루프에서 | `asyncio.to_thread` | 기존 |

### 서버 B (사용자 실측)
- **B-1 컨텍스트 가드 왕복**: `Core/llm/context_guard.py`가 LLM 스텝마다 `/apply-template`+`/tokenize` 2회 왕복(기본 `CHAT_WEB_TOOLS=True`라 모든 채팅). 실서버에서 두 호출을 20회 타이밍해 합이 30ms를 넘으면 "휴리스틱 추정이 한계보다 충분히 낮을 때 측정 생략" 도입(2026-09-07 오버플로 수정 재발 위험이 있어 계수는 실측 후).
- **B-2 `requests.Session`**: 로컬은 호출당 0.95ms 차이지만 API 모드(HTTPS)는 매 호출 TLS 핸드셰이크. 실키로 왕복 지연 측정. 취소 경로(`_abort_response_socket`의 fd detach)와 충돌하므로 비스트리밍/API 프로바이더에만.
- **B-3 오디오 파일 서버 단일 스레드+HTTP/1.0**: 문장마다 GET 1회·새 TCP. 문장 5~10개 응답에서 첫 소리·세그먼트 간격 측정 → `ThreadingTCPServer`.
- **B-4 ws_loop 큐 상한 없음**: 자비스 도구 왕복+리얼톡 동시 진행 중 `qsize` 로그 → `maxsize` 결정.

### 서버 C (제외, 근거)
토크나이저 미탑재라 `estimate_tokens`는 길이/2.5 폴백(캐시 불필요); `trim_window` 정상 상태 0.026ms; 턴당 DB 왕복 6.4ms(연결 수 축소는 구조 변경 대비 이득 ~5ms); `build_tools` deepcopy 0.29ms; SSE 누적은 이미 list/join; 감정 분석은 턴당 2회; 기동 경로에 대형 해싱·반복 os.walk 없음; 하트비트 1Hz는 µs 단위.

## 3. 클라이언트 (A 적용)

| # | 위치 | 문제 | 변경 | 검증 |
|---|---|---|---|---|
| A1 | `Server/Protocol/ChatTurnLedger.cs` `Expire` | `ServerClient.Update`가 매 프레임 호출 → `RemoveAll(람다)`가 클로저+델리게이트 2할당/프레임(시간당 ~25MB) | `_pending.Count == 0` 조기 반환 + 역방향 for | `ChatTurnLedgerTests` + 신규 |
| A2 | `Windows/Watchers/DesktopObserver.cs` Update | 리얼톡 ON이면 매 프레임 `Scene.name` 문자열 할당 | `Awake`에서 인트로 여부 캐시 | 컴파일 |
| A3 | `Capture/Sampling/ObserveSendPolicy.cs` | 유휴 300초 이후 `GetLastInputInfo` P/Invoke가 60Hz로 영구 | 유휴 거절 시 다음 재확인을 1초 뒤로 | `ObserveSendPolicyTests` 신규 — 사용자 복귀 뒤 캡처 재개 최대 1초 지연(5초 주기 대비 무시 가능) |
| A4 | `ThirdParty/VAD/SileroVadOnnxModel.cs` | 상태 복사가 `params int[]` 인덱서 → 원소마다 `int[3]` 할당(초당 ~8,000) + `First(람다)`×2 | `ToArray`/Span 평탄 복사, 출력 인덱스 고정 | `StreamingVadTests` |
| A5 | `AudioBridge/MainThreadDispatcher.cs` | 디스패치마다 `Task` 생성·`RunSynchronously`, 예외가 삼켜짐 | `ConcurrentQueue<Action>` + try/catch. 빈 껍데기 `OnSpeechActivityChanged` 구독 제거 | 컴파일 |
| A6 | `Server/ServerClient.Transport.cs` 수신 루프 | 메시지마다 `MemoryStream` 성장 + `ToArray` + `GetString` 3중 복사 | 단일 프레임 빠른 경로 `GetString(buf,0,count)`, 멀티 프레임만 재사용 스트림 | 컴파일 + 실측 |
| A7 | `Server/ServerClient.Media.cs` | 레거시 재생 경로의 `AudioClip`을 `Destroy`하지 않음(네이티브 누수) | 재생 종료·강제 중단에서 `Destroy` (Streaming.cs와 동일 모양) | 컴파일 |
| A8 | `Characters/CharacterHost.cs` | 부팅에서 같은 매니페스트를 두 번 읽고 파싱 | `SwitchToSyncEntry(CharacterEntry, …)` 오버로드(리뷰 M9로 `SwitchToSync(CharacterEntry, …)`에서 개명)로 재사용 | `Characters` 테스트 |
| A10 | 묶음 | `PerfProbe.Log(RenderCapture)` 측정 꺼져도 8인자 포맷; `KakaoPopupWatcher` 창마다 `StringBuilder` 2개; `OnScreenChanged +=` 익명 람다 해제 불가; `StatusDock` 프레임에 `WorkAreaProvider.Get` 2회; `ProgramMonitor` 죽은 코드(씬 오브젝트 비활성) | 가드·재사용 버퍼·명명 메서드+해제·1회 조회·**`ProgramMonitor` 삭제는 미적용** — 씬 오브젝트(`ProgramMonitoring`, MainScene)가 루트가 아니라(부모 있음) `SceneMissingScriptScan.RemoveOrphanRoot`가 못 건드린다, 수동 에디터 작업 필요(§4로 이관) | 컴파일·씬 스캔 |
| 누수 #4 | `Server/ServerClient.Transport.cs` | 접속 성공마다 `CheckHealthAndLog` 코루틴 중복 시작(서버 깜빡이면 N개 누적, 각자 `Save()`·`ReloadIfOpen()`) | 핸들 저장·기존 중지 후 시작 | 컴파일 |
| 누수 #7 | `AudioBridge/StreamingSampleMic.Capture.cs` | 어댑터 생성 `await` 중 `OnDestroy`면 ORT 세션 고아 | `UtteranceSampler`와 같은 `_destroyed` 가드 후 Dispose | 컴파일 |
| 누수 #9 | `Server/ServerClient.Streaming.cs` | 같은 seq 중복 도착 시 이전 `AudioClip` 미파괴 | 덮어쓰기 전 Destroy | 컴파일 |
| 누수 #5 | `Windows/Watchers/DesktopObserver.cs` | 리얼톡 OFF 뒤에도 `_bgrx`(4K 33MB LOH) 보유 | 정지 시 버퍼 해제 | 컴파일 |

### 클라 B (사용자 실측 — 디버그 탭 측정 모드)
- **B1 부팅 캐릭터 로드**: `CharacterLoader.cs:56`이 코루틴을 한 프레임에 통째로 드레인 → 8192² PNG 디코드(RGBA 268MB) + `GetPixels32` 268MB + 알파 디레이션 BFS(캐시 없음) + 밉 재생성 + motion3 7개 파싱이 한 프레임. startup 타임라인으로 측정 후 ① 디레이션 사이드카 캐시 ② 워커 디코드(픽셀 동일성 검증 필요) ③ 드레인 제거(EmotialController·Bootstrap의 Start 전제 때문에 위험).
- **B2 설치 캐릭터 전량 스캔**: `CharacterCardController.Bind→Refresh→Library.Scan()`이 부팅·설정창마다 모든 폴더의 매니페스트를 읽고 참조 파일마다 `File.Exists`. 설정창 열기 시점으로 미루고 `LastWriteTime` 캐시.
- **B3 캡처 전처리**: 디스플레이 지정 시 `QueryDisplayConfig` 매 5초, 보호된 전경 창이면 Toolhelp 스냅샷 전체 순회. `(pid,hwnd)` 메모이즈·표시 변경 이벤트 무효화.
- **B4** 워커 인코딩 실패 시 static 래치로 영구 메인 스레드 인코딩(N회 뒤 재시도). **B6** 클라 dHash로 무변화 화면 업로드 생략. **B7** 갤러리/첨부 업로드의 원본 해상도 `EncodeToJPG` 메인 스레드. **B8** 마이크 시작마다 ONNX 세션 재생성(설정창 열고 닫으면 2회; `UtteranceSampler` 캐시 패턴 복사). **B9** WAV 인코딩 샘플마다 `Write(short)` 메인 스레드. **B10** 발화 버퍼 샘플 단위 `Add`·LOH 배증. **B11** ASR 대기 중 `Task.Yield` 프레임당 스핀. **B12** 위성 바운즈 폴링 30Hz(15Hz 비교). **B13** 클릭스루 강제 재평가 10Hz. **B14** 연결 유지 5Hz+워치독 4Hz 영구 폴링. **B15** FileIndex 상한 100만 항목 상주 메모리.
- **로그창 전 행 로드(잠재 #1)**: 서버 상한 2,000행으로 1차 방어. 클라 "더 보기" 페이징은 동작 변경이라 사용자 결정.

### 클라 C
위성 레이아웃 dirty 판정·히트 판정 무할당·클릭스루 캐시·StatusLights 변경분만·`SyncEmotionCard`·모션 큐·링 버퍼·`Resources.Load` 캐시·Bootstrap `Instantiate` 0·GDI 핸들 해제·`WsOpParser` 이중 파싱 회피·CTS Dispose·캐시된 wait 관용구 — 전부 이미 잘 돼 있음.

## 4. 사용자에게 넘기는 측정 목록

1. 디버그 탭 측정 모드 60초 유휴(리얼톡 ON) — 3단계 전후 GC 할당/초 비교(A1·A2·A3 효과).
2. 자리 비움 5분 뒤 재측정 — A3 효과.
3. 마이크 켠 채 60초 — A4·A5 효과(GC).
4. startup/load 타임라인 — B1·B2 판단 근거.
5. capture 분해 — B3·B4·B6.
6. 서버: llama-server 기동 후 `/apply-template`·`/tokenize` 20회 타이밍(B-1), 문장 5~10개 응답의 첫 소리·간격(B-3).
7. **`ProgramMonitor` 수동 삭제(A10 미적용분)**: MainScene의 `Windows` 루트 아래 자식 `ProgramMonitoring`(비활성)을 에디터에서 열어 오브젝트와 `Assets/Scripts/OpenMascotAI/Windows/Process/ProgramMonitor.cs`를 함께 지운다 — 루트가 아니라 헤드리스 고아-루트 스캔이 못 건드리는 죽은 코드.

## 5. 검증

서버: pytest 전체(2,484 + 신규)·pyflakes 0. 클라: EditMode 기준선(2,020/2,021 + 신규)·씬 스캔 0·Win64 빌드·i18n. 병합 뒤 사용자 실측 §4.
