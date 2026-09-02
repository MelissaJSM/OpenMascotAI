# 리얼톡(화면 관찰) 발화 예산·메타데이터 게이트 설계 (2026-09-02)

## 1. 배경과 목표

리얼톡(코드명 관찰, `observe`)은 클라이언트가 설정된 간격(음성 탭 슬라이더, 기본 10초; 코드 기본은 5초)마다 대상 모니터를 캡처해(기본 세로
180px JPG) 서버로 보내고, 서버가 dHash 게이트(64비트 해밍 거리 < 10이면 폐기)를
거쳐 비전 LLM(Qwen3.8-27B + mmproj, 관찰 슬롯 1, 온도 0.3, JSON 스키마 강제)을
한 번 불러 관찰 메모 갱신·발화 여부·대사를 받는 구조다(`Core/server/handlers/observe.py`).

2026-09-02 분석에서 구조는 타당하나 다음 두 가지가 확인됐다.

- **발화 빈도를 막는 장치가 모델 판단 하나뿐이다.** 서버·클라 어디에도 발화 쿨다운이나
  시간당 상한이 없다. 영상 시청·스크롤은 매 5초 dHash를 통과해 LLM이 계속 돌고,
  사용자가 자리를 비워도 캡처·업로드·해시가 이어진다.
- **활성 창 메타데이터를 쓰지 않는다.** 활성 창의 프로세스명·제목은 자비스
  `WindowQuery`에 이미 조회 코드가 있는데 관찰 프롬프트에 넣지 않는다. 180px
  이미지는 약 60 비전 토큰이라 글자 판독이 불가능하고, 프롬프트가 "프로그램 이름을
  지어내지 마라"고 막아야 하는 원인이 이 부재다.

이 스펙은 두 항목만 다룬다.

- **A. 발화 예산**: 서버가 발화 쿨다운과 시간당 상한을 강제한다. 예산이 없으면 LLM을
  부르지 않는다(사용자 결정 2026-09-02).
- **B. 메타데이터 게이트**: 클라가 프레임에 활성 창 프로세스명·제목을 붙이고 유휴 시
  전송을 멈춘다. 서버 게이트가 프로세스 변경을 강한 이벤트로, 같은 창의 연속 통과를
  동적 창(영상·게임)으로 추론해 창 단위 쿨다운을 건다. 메타데이터는 프롬프트에도 들어간다.

성공 기준: 영상 시청 1시간 동안 관찰 LLM 호출이 약 30회 이하, 발화가 8회 이하로 떨어지고,
자리를 비운 동안 캡처·업로드가 0건이며, 프로그램 전환 직후 첫 프레임은 dHash와 무관하게
LLM에 도달한다.

## 2. 확정 결정 사항

| 결정 | 선택 | 근거 |
|---|---|---|
| 예산 소진 시 통과 프레임 | LLM 호출 건너뜀 | GPU를 전혀 쓰지 않아 채팅·TTS 경합 없음. 메모 공백은 최대 쿨다운 길이 |
| 기본 예산 | 쿨다운 180초 + 시간당 8회 | 집중 작업 중 방해가 적고 창 전환이 많아도 상한이 있음 |
| 유휴 처리 | 클라가 전송 자체를 멈춤 | 서버·네트워크 비용 0. 입력이 돌아오면 자연 재개 |
| 항상 변하는 앱 판별 | 같은 창 연속 통과 횟수로 추론 | 앱 목록 관리 불필요, 모든 앱에 일반화 |
| 창 전환 강한 이벤트 | 프로세스 변경만 | 같은 프로그램 안 제목 변경(브라우저 탭·파일 전환)은 dHash에 맡겨 호출 폭증 방지 |
| 게이트 위치 | 서버 순수 모듈 | dHash를 서버로 옮긴 기존 결정과 일관, pytest로 전량 검증 |
| 설정 노출 | DB 컬럼만, 웹 UI 미노출 | 기존 `observe_hash_threshold`·`observe_temperature`와 같은 패턴 |

## 3. 서버 게이트 (`Core/server/observe_gate.py`)

### 3-1. 책임과 인터페이스

클라별 상태를 가진 순수 파이썬 클래스. I/O·asyncio·PIL 의존 없음. 시간은 생성자
`now_fn`(기본 `time.monotonic`)으로 주입한다.

```python
class GateConfig:            # server_config.LLM에서 매 틱 읽어 만든다(핫 리로드 반영)
    hash_threshold: int      # OBSERVE_HASH_THRESHOLD (기존, 기본 10)
    speak_cooldown_sec: float    # OBSERVE_SPEAK_COOLDOWN_SEC (기본 180)
    speak_max_per_hour: int      # OBSERVE_SPEAK_MAX_PER_HOUR (기본 8)
    dynamic_pass_count: int      # OBSERVE_DYNAMIC_PASS_COUNT (기본 3)
    dynamic_cooldown_sec: float  # OBSERVE_DYNAMIC_COOLDOWN_SEC (기본 120)

class Decision:              # 판정 결과 (로그·테스트용 필드 포함)
    action: str              # "pass" | "drop"
    rule: str                # "budget" | "process_change" | "dynamic_cooldown" | "hash" | "pass"
    distance: int | None     # dHash 거리(직전 해시와 비교했을 때만)
    current_hash: int | None # pass면 항상 채워진다(commit에 그대로 넘긴다). drop이면 계산했을 때만

class ObserveGate:
    def __init__(self, now_fn=time.monotonic): ...
    def decide(self, cfg, meta, hash_fn) -> Decision
    def commit(self, cfg, meta, current_hash, spoke: bool, rule: str = "pass") -> None
                             # rule = decide()가 돌려준 Decision.rule (구현 시 확정 2026-09-02)
    def budget_remaining(self, cfg) -> int      # 로그용: 이번 시간에 남은 발화 횟수
```

- `meta`는 `FrameMeta(process: str, title: str)`. 둘 다 빈 문자열이면 "메타 없음"이다.
- `hash_fn`은 인자 없이 현재 프레임의 dHash를 돌려주는 콜러블. 게이트는 필요할 때만
  부른다(PIL 디코드를 예산 폐기·쿨다운 폐기 경로에서 아끼기 위해). `hash_fn`이 예외를
  내면 게이트는 잡지 않고 그대로 전파한다(핸들러가 기존대로 경고 후 폐기).
- 통과 판정(`process_change`·첫 틱·`pass`)에서는 dHash 비교를 건너뛰었더라도 `decide`가
  `hash_fn`을 불러 `current_hash`를 채운다. 다음 틱의 비교 기준이 필요하기 때문이며,
  핸들러는 해시 계산 시점을 신경 쓰지 않는다.
- 창 키 = `f"{process.lower()}|{title}"`(프로세스 변경 규칙과 같은 대소문자 무시). 메타가 없으면 창 키를 만들지 않는다.

### 3-2. 판정 순서 (`decide`)

첫 번째로 걸리는 규칙에서 멈춘다.

1. **발화 예산 소진** → `drop/budget`. 해시를 계산하지 않는다. 조건은 둘 중 하나:
   마지막 발화 시각 + `speak_cooldown_sec` > now, 또는 최근 3600초 안 발화 수 ≥
   `speak_max_per_hour`. 발화 시각은 `deque`로 보관하고 판정 때 3600초 지난 항목을 버린다.
2. **프로세스 변경** → `pass/process_change`. 메타가 있고, 직전 커밋된 프로세스가 있고,
   둘이 다르면(대소문자 무시) 해시 없이 통과한다. 직전 커밋된 프로세스가 없으면(첫 틱,
   또는 구 클라에서 넘어옴) 이 규칙은 적용하지 않는다.
3. **동적 창 쿨다운 중** → `drop/dynamic_cooldown`. 창 키의 `cooldown_until` > now면
   해시 없이 폐기한다.
4. **dHash** → 거리 < `hash_threshold`면 `drop/hash`. 이때 그 창 키의 연속 통과 카운트를
   0으로 되돌린다(동적 창 표시 자체는 유지). 직전 커밋된 해시가 없으면 이 규칙은 통과다.
5. **통과** → `pass/pass`.

### 3-3. 확정 (`commit`)

LLM 호출이 성공해 JSON을 파싱했을 때만 핸들러가 부른다(기존 `last_hash` 확정 시점과
같다). 타임아웃·취소·JSON 실패·예산 폐기는 상태를 바꾸지 않는다.

- `last_hash`·`last_process`를 현재 값으로 확정한다. `current_hash`는 `decide`가 통과
  판정에서 항상 채운 값(§3-1)이라 `process_change` 통과 프레임도 다음 틱의 dHash 기준이 된다.
- **dHash를 실제로 통과한 프레임(`rule == "pass"`)일 때만** 창 키의 연속 통과 카운트를 1
  올린다. `process_change` 통과는 내용 변화의 증거가 아니므로 세지 않는다(리뷰 반영
  2026-09-02: 창 A·B를 번갈아 쓰기만 해도 둘 다 동적 창이 되던 결함). 카운트가
  `dynamic_pass_count` 이상이면 그 키를 **동적 창**으로 표시하고
  `cooldown_until = now + dynamic_cooldown_sec`, 카운트 0. 동적 표시는 키가 LRU에서
  밀려날 때까지 유지된다(내용이 멈추면 dHash가 어차피 폐기하므로 손실은 다음 변화의
  최대 120초 지연뿐).
- 이미 동적 창으로 표시된 키는 통과 1회마다 곧바로 다시 쿨다운이 걸린다(카운트 임계 1).
  두 시간짜리 영상이면 처음 3회(15초) 뒤로는 약 2분마다 1회만 LLM이 돌고, 메모는
  계속 이어진다. 새 영상은 제목이 바뀌어 새 키가 되므로 다시 3회부터 센다.
- 창 키 표(`streak`·`cooldown_until`·`dynamic` 플래그)는 최근 사용 50개 키로 제한한다
  (`OrderedDict`, 초과 시 가장 오래된 키 제거).
- `spoke=True`면 발화 시각 deque에 now를 넣는다.

### 3-4. 핸들러 통합 (`handlers/observe.py`)

- `client_states[client_id]["gate"]`에 `ObserveGate` 인스턴스를 둔다. 기존 `last_hash`
  키는 게이트 내부로 옮긴다. 같은 client_id의 **중복 접속**(순단·재시작 레이스)에서만
  `client_states`가 이어지고(2026-09-02 §4-5), 정상 종료는 `disconnect`가 지우므로 클라
  재시작·서버 재시작 모두 예산·동적 창 표가 초기화된다(§8 영속화 항목).
- 틱 흐름: 파일 존재 확인 → `is_processing` 게이트 0 →
  `meta = FrameMeta(data.get("process") or "", data.get("title") or "")` →
  `decision = await asyncio.to_thread(gate.decide, cfg, meta, lambda: compute_dhash(path))`
  (`decide` 전체를 스레드에서 돌려 PIL 디코드가 이벤트 루프를 막지 않게 한다. 게이트는
  단일 연결에서 직렬로 호출되므로 스레드 안전 장치는 두지 않는다) → `drop`이면 파일 삭제
  후 종료 → `pass`면 기존 LLM 경로 → 성공 시 `gate.commit(cfg, meta, decision.current_hash, spoke, rule=decision.rule)`.
- `hash_fn` 예외는 기존 dHash 실패 경로(경고 후 폐기, 상태 불변)로 처리한다.
- **폐기 틱에도 응답한다(리뷰 반영 2026-09-02).** 클라는 `observe`를 보내면
  `_isObservingBusy`를 세우고 `observe_result`가 오거나 60초 워치독이 풀릴 때까지 다음
  전송을 막는다. 서버가 폐기 틱에 침묵하면(구 dHash 폐기가 그랬다) 매 폐기마다 60초
  잠금이 걸려 실제 관찰 주기가 5초가 아니라 60초가 된다. 그래서 폐기 틱은
  `{"op":"observe_result","should_speak":false,"reason":"gated:<rule>", ...}` 한 프레임을
  보내 잠금을 즉시 푼다. 클라는 `should_speak=false`를 이미 "할 말 없음"으로 처리하므로
  클라 변경은 없다.
- `is_processing`은 `decide` **전에** 세운다(중복 연결이 같은 게이트에 `decide`를 겹쳐 돌리지
  않게). 예산·쿨다운·해시 폐기는 `bg_sessions.begin` 전에 끝나므로 채팅 양보 레지스트리와
  무관하고, 모든 이른 반환은 `finally`에서 파일 삭제·`is_processing` 해제를 거친다.
- 메타 문자열은 공백(줄바꿈 포함)을 한 칸으로 접은 뒤 자른다 — 웹 페이지가 정하는 창
  제목에 줄바꿈을 넣어 `[현재 시간]` 같은 프롬프트 블록을 위조하지 못하게 한다.
- 틱 로그는 `commit` 직후에 남긴다(`send_json` 실패에도 기록).
- **비치명 실패도 응답한다(최종 리뷰 반영).** 게이트 예외·LLM 타임아웃·JSON 파싱 실패는 상태를
  바꾸지 않되 `reason:"error:gate"|"error:timeout"|"error:json"`인 no-op 프레임을 보내 클라 잠금을
  푼다(안 보내면 타임아웃 30초 + 워치독 60초 = 90초 관찰 공백). chat 양보(`superseded`)는 기존대로.

### 3-5. 틱 로그

틱마다 `logger.info` 한 줄. 예산·임계값 튜닝의 근거가 된다.

```
👀 Observe gate[{client_id}]: {action}/{rule} dist={distance|-} proc={process|-} budget={remaining}/{max} llm={ms|-} speak={bool|-} reason={Model decision|Empty utterance|-}
```

drop 틱은 `llm`·`speak`가 `-`다. 기존 `👀 Observe[...]: speak=...` 로그는 이 줄로 대체한다.

## 4. 설정과 프로토콜

### 4-1. 설정 컬럼

`serverSettings`에 4개 컬럼을 추가한다. `sql_schema.py`(DDL·기본값), `sql_settings.py`
허용 키 목록, `server_config.DB_TO_APPLY` 매핑, 적용 함수(`int`/`float` 정규화), 스냅샷
dict까지 기존 `observe_hash_threshold`와 같은 경로를 탄다. 웹 UI에는 노출하지 않는다.

| 컬럼 | 형 | 기본값 | `server_config.LLM` 속성 |
|---|---|---|---|
| observe_speak_cooldown_sec | INTEGER | 180 | OBSERVE_SPEAK_COOLDOWN_SEC |
| observe_speak_max_per_hour | INTEGER | 8 | OBSERVE_SPEAK_MAX_PER_HOUR |
| observe_dynamic_pass_count | INTEGER | 3 | OBSERVE_DYNAMIC_PASS_COUNT |
| observe_dynamic_cooldown_sec | INTEGER | 120 | OBSERVE_DYNAMIC_COOLDOWN_SEC |

값 검증: 0 이하는 기본값으로 되돌린다(`speak_max_per_hour`가 0이면 영구 침묵이 되므로
허용하지 않는다). 리얼톡을 끄는 수단은 기존 토글이다.

### 4-2. `observe` 패킷

```json
{"op": "observe", "data": {"image_id": "…", "process": "Code", "title": "observe.py - OpenMascotAI"}}
```

- `process`·`title`은 선택 필드. 없거나 빈 문자열이면 서버는 "메타 없음"으로 보고
  프로세스 변경 규칙(§3-2 2)과 동적 창 규칙(§3-2 3, §3-3)을 건너뛰며 예산과 dHash만
  적용한다. 구 클라이언트와 호환된다.
- 제목은 클라에서 200자로 자르고, 서버도 공백·줄바꿈을 한 칸으로 접은 뒤 프로세스명 100자·제목
  200자로 다시 자른다(클라를 신뢰하지 않는 방어). 값은 로컬 서버까지만 가며 스크린샷과 같은 범위다.

### 4-3. 프롬프트

`handlers/observe.py`의 user 메시지에 `[활성 창]` 블록을 추가한다. 메타가 없으면 블록을
넣지 않는다.

```
[지금까지의 관찰 메모]
…

[활성 창]
Code — observe.py - OpenMascotAI

[현재 시간]
…
```

`llm_prompts._build_observe_messages`의 지침 1번 끝에 한 문장을 덧붙인다:
"[활성 창]이 주어지면 그것은 시스템이 확인한 사실이므로 프로그램 이름은 이를 따르고,
화면 내용은 보이는 대로만 서술하십시오." 지침의 나머지 문구와 JSON 스키마는 바꾸지 않는다.

## 5. 클라이언트 (Unity)

### 5-1. `Windows/ForegroundProbe.cs` (신설, Assembly-CSharp)

자체 P/Invoke(`GetForegroundWindow`, `GetWindowText`(201자 버퍼로 200자 절단 — 길이 조회 호출 생략),
`GetWindowThreadProcessId`, `GetLastInputInfo`, `GetTickCount64`)를 가진 정적 클래스.
`KakaoPopupWatcher`처럼 자기 DllImport를 둔다(자비스 asmdef의 `Win32`에 의존하지 않는다).

- `ScreenMeta Query()`: 활성 창의 프로세스명·제목. 프로세스명은
  `Process.GetProcessById(pid).ProcessName`(자비스 `WindowQuery.Live`와 같은 방식,
  실빌드 검증됨)으로 얻고 실패 시 빈 문자열. 제목 200자 절단. 창 전체 열거는 하지 않는다.
- `double IdleSeconds()`: `GetLastInputInfo`의 `dwTime`과 `GetTickCount64`의 차(하위 32비트 뺄셈으로
  49.7일 래핑 흡수). 호출 실패, 또는 `dwTime`이 앞서는 이상 상태(차이가 int.MaxValue 초과)는 0(유휴
  아님으로 취급해 캡처를 막지 않는다). `Query` 예외는 빈 메타를 돌려주고 원인은 1회만 Verbose 로그.
- `ScreenMeta`는 `process`·`title` 두 문자열을 가진 직렬화 가능 구조체.

### 5-2. `DesktopObserver` 변경

- 인스펙터 필드 `idleStopSeconds`(기본 300, 툴팁 "마지막 입력 후 이 시간이 지나면 캡처를
  멈춘다") 추가.
- `Update`의 전송 조건에 유휴 정지를 넣는다. 판정은 순수 정적 함수
  `ObserveSendPolicy.ShouldCapture(bool isRealTalk, bool isChatting, bool uiBusy,
  bool hasActiveAnswer, bool isProcessing, float sinceLastSend, float minInterval,
  Func<double> idleSeconds, float idleStop)`로 뺀다(`Capture/Sampling/ObserveSendPolicy.cs`, 신설 —
  EditMode 테스트가 참조할 수 있는 순수 로직 asmdef에 둔다; 유휴 초는 지연 호출로 받아 싼 조건이
  먼저 걸리면 P/Invoke를 부르지 않는다). `Update`는 `!IsRealTalk || isChatting`을 가장 먼저 봐서
  리얼톡 OFF 프레임 비용이 0이고, 제공자 델리게이트는 정적으로 캐시한다(C# 9는 메서드 그룹
  변환을 캐시하지 않아 매 프레임 할당이 생긴다 — 리뷰 2026-09-02).
  `Update`는 값을 모아 이 함수만 부른다. 유휴 정지로 멈춘 뒤 입력이 들어오면 다음
  프레임부터 자연 재개된다.
- `CaptureAndSend` 시작 시 메인 스레드에서 `ForegroundProbe.Query()`를 부르고, 워커
  완료 후 JPG와 함께 이벤트로 넘긴다. 델리게이트는
  `ScreenChangedHandler(byte[] imageBytes, ScreenMeta meta)`로 바뀐다.
- 활성 창이 마스코트 자신이어도 그대로 보낸다. 설정창·로그창·입력 중 차단은 기존
  규칙이 처리한다.

### 5-3. `ServerClient`

- `ObservePayload`에 `process`·`title` 필드 추가(`ServerStatus.cs`).
- `ProcessObserveRoutine(byte[] imageBytes, ScreenMeta meta)`가 패킷에 채운다. 구독
  람다(`ServerClient.cs`)의 시그니처를 맞춘다.
- `PerfProbe` 캡처 측정·업로드 보고는 변경 없음.

## 6. 오류 처리

| 상황 | 처리 |
|---|---|
| `ForegroundProbe.Query` 예외 | 빈 메타로 전송. 로그 1회(Verbose) |
| `IdleSeconds` 실패 | 0 반환(캡처 계속) |
| 서버: 메타 없음 | 프로세스 변경·동적 창 규칙 건너뜀, 예산·dHash만 |
| 서버: dHash 계산 실패 | 기존대로 경고 후 폐기, 상태 불변 |
| LLM 타임아웃·취소·JSON 실패 | 기존대로 상태 불변(`commit` 호출 없음) |
| 설정값 0 이하 | 기본값으로 대체 |
| 재접속 | 같은 client_id 중복 접속에서만 게이트 상태 유지, 정상 종료 후 재접속은 초기화(§8) |
| LLM 타임아웃·JSON 실패·게이트 예외 | 상태 불변 + `error:<kind>` no-op 프레임으로 클라 잠금 해제 |

## 7. 테스트·검증

### 7-1. 서버 (pytest)

`tests/server/test_observe_gate.py` (신설, `now_fn` 주입으로 시간 제어):

- 쿨다운: 발화 커밋 직후 틱은 `drop/budget`, 180초 뒤 통과. 해시 콜러블이 불리지 않음.
- 시간당 상한: 8회 발화 후 9번째 `drop/budget`, 첫 발화 3600초 경과 후 통과.
- 프로세스 변경: 직전 프로세스와 다르면 해시 없이 `pass/process_change`. 첫 틱·메타
  없음에서는 적용 안 됨. 대소문자 차이는 같은 프로세스.
- 동적 창: 같은 키 3회 통과 → 4번째 `drop/dynamic_cooldown`, 120초 뒤 1회 통과 후 다시
  쿨다운. 다른 제목은 별개 키. dHash 폐기 시 카운트 0으로 초기화(동적 플래그 유지).
- 키 표 상한 50개.
- 메타 없음: 예산과 dHash만 작동.

`tests/server/test_ws_observe.py` 추가:

- 예산 소진 상태에서 `observe` 수신 시 LLM 스텁이 호출되지 않고 파일이 삭제됨.
- 메타가 있으면 LLM에 넘어간 user 메시지에 `[활성 창]` 블록과 프로세스·제목이 포함,
  없으면 블록 자체가 없음.
- 같은 `client_id` 재접속 후 게이트 상태(예산) 유지.
- 틱 로그 형식(`caplog`).

`tests/runtime/test_server_config.py`·`tests/db/*`: 새 컬럼 4개의 기본값·정규화·스냅샷 왕복.

### 7-2. 클라이언트

- EditMode: `ObserveSendPolicy.ShouldCapture` 진리표(유휴 정지 포함, 유휴값 0은 캡처).
- PlayMode 실측(사용자, 권장 순서 — 최종 리뷰 반영): (0) 실 `lucia.db`로 서버 기동 시 컬럼 4개
  ALTER 추가 로그 확인 → 웹 설정에서 아무 값이나 한 번 저장 → 4컬럼이 기본값 그대로인지 재확인
  (UI 미노출 컬럼을 `save_command`가 `server_config` 값으로 되써야 한다). (0b) 10분 세션에서 서버
  로그 `👀 Observe gate[...]` 줄이 약 5초마다 찍히는지(60초 간격이면 잠금 결함 재발). (0c) 세션 로그에서
  `LLM 타임아웃`·`JSON 파싱 실패`·`게이트 판정 실패` 빈도(각각 error:<kind> 프레임이 뒤따라야 함).
  이어서 (5)를 먼저(다른 항목이 메타 정확성에 의존; 관리자 권한 창에서는 `proc`이 비고 제목만 남는 것이
  정상), 그다음 (1)~(4)·(6), (7)은 마지막(서버 테스트가 이미 덮는다). (1)의 재개는 입력 직후 캡처
  1회이지 폭주가 아니어야 한다. 리얼톡 ON 상태로 디버그 탭 "측정 시작" 60초를 한 번 남긴다(CLAUDE.md 규칙 5).
  (1) 리얼톡 ON 뒤 5분 무입력 시 콘솔에 캡처 로그 없음, 입력
  후 재개. (2) 프로그램 전환 직후 서버 로그에 `pass/process_change`. (3) 유튜브 재생
  시 `dynamic_cooldown` 폐기가 반복되고 2분 간격으로만 LLM. (4) 발화 뒤 3분 내 두 번째
  발화 없음. (5) 서버 로그에 `proc=`·제목이 실제 활성 창과 일치. (6) 마스코트 자신을 클릭·드래그하면 활성 창이 마스코트가 되어 `pass/process_change`가
  찍히는지, 그 빈도가 부담스러운지(§8 호출 예산 항목의 근거). (7) 구 클라(메타 없음)로
  접속해도 관찰이 동작.

## 8. 범위 제외·후속 작업

- 게이트 통과 프레임만 고해상도(720p·활성 창 크롭)로 보내는 안(분석 C). Vulkan 비전
  프리필 실측 후 별도 스펙.
- 관찰 메모를 채팅 system 프롬프트에 공유하고, 히스토리의 `System:BackgroundEvent`
  user 턴을 자연어로 바꾸는 안(분석 D).
- 관찰 메모·게이트 상태의 서버 재시작 영속화.
- 새 설정 4개의 웹 UI 노출.
- 알림(`notification`) 경로에는 예산·메타데이터를 적용하지 않는다.
- (정정 2026-09-03) 캡처 간격은 이미 음성 탭 설정(`desktop.minSendInterval`, 기본 10초)이다 — 항목 삭제. 본문의 "5초"는 코드 기본값 기준이며 실측 주기는 설정값을 따른다.
- **정상 종료 시 게이트 상태 소실**(리뷰 지적 2026-09-02): `ConnectionManager.disconnect`가
  `client_states`를 지우므로 클라 재시작은 발화 예산·동적 창 표를 초기화한다(같은 client_id의
  중복 접속만 잇는다). 영속화 항목과 함께 다룬다.
- **`budget` 규칙의 원인 분리**(리뷰 지적): 쿨다운과 시간당 상한이 같은 `drop/budget`으로
  찍혀 둘을 따로 튜닝할 근거가 약하다. 로그 축적 후 `budget_cooldown`/`budget_cap` 분리 검토.
  같은 시점에 drop 줄을 DEBUG로 내리는 것도 검토.
- **LLM 호출 자체의 예산**(리뷰 지적 2026-09-02): 예산은 발화만 세므로, 두 프로그램을 매 틱
  번갈아 쓰면 `process_change`가 매번 통과해 말은 안 하면서 비전 LLM이 5초마다 돌 수 있다.
  실사용 로그(§3-5)로 빈도를 본 뒤 `process_change` 최소 간격 또는 호출 예산을 추가한다.
- **관찰 업로드 고정 207ms**(실측 2026-09-03): 로컬 20KB HTTP 업로드가 ON/OFF 무관하게 약 207ms로 일정 —
  지연 ACK 200ms(Nagle 상호작용) 패턴이 의심된다. UnityWebRequest 업로드 핸들러·서버 수신 쪽을 함께 본다.
- **gated 프레임에 `retry_after`**(리뷰 제안): 폐기 틱 응답으로 5초 주기가 복원되어 활성 시
  시간당 약 720회 업로드(180p JPEG, 로컬)가 된다. 부담이면 서버가 쿨다운 잔여 초를 실어 클라가
  그만큼 캡처를 쉬게 한다.

## 9. 실측 (2026-09-03, 실빌드 Win64 · 디버그 탭 측정 모드 60초 · CLAUDE.md 규칙 5)

설정창을 닫고 평소처럼 사용, 캡처 간격 설정 10초, 180px.

| 항목 | 리얼톡 ON | 리얼톡 OFF | 판정 |
|---|---|---|---|
| 유휴 CPU | 0.0% | 0.0% | 차이 없음 |
| 프레임 평균 | 9.03ms | 9.01ms | 차이 없음 |
| 프레임 최대 | 85.6ms | 14.5ms | ON에서 캡처 틱(10초마다)에 1프레임 스파이크 — 기존 캡처 경로(GDI BitBlt의 DWM 동기화 추정)의 비용, 이번 변경과 무관 |
| 할당 프레임 | 439/6648 (664B/frame) | 368/6658 (1490B/frame) | 매 프레임 할당 없음(전체의 6%대). 회귀 없음 |
| 캡처 | grab 23.0 · encode 0.7(worker) · upload 207.0ms · JPG 19.6KB · alloc 0.0MB | grab 28.2 · upload 207.6 · JPG 13.7KB | 버퍼 재할당 없음(첫 캡처만 8.1MB). upload가 두 조건 모두 약 207ms로 고정 — 로컬 20KB에 비정상적으로 큼, 후속 조사(§8) |

결론: 리얼톡 ON의 추가 비용은 캡처 틱 자체뿐이고, 정책 판정·유휴 조회·메타 수집은 유휴 CPU·프레임·할당
어디에도 나타나지 않는다. 첫 측정(02:13)은 설정창을 연 채라 캡처가 차단돼 `capture:` 줄이 기동 후 첫
캡처(버퍼 첫 할당 8.1MB)였다 — 측정 시 설정창을 닫아야 한다.

남은 실측(§7-2): (0) 실 DB 컬럼 추가·웹 저장 후 유지, (0b) 서버 로그 `Observe gate` 줄이 캡처 간격(10초)마다,
(0c) error:<kind> 빈도, (5) proc 정확성, (1)~(4)·(6)·(7).
