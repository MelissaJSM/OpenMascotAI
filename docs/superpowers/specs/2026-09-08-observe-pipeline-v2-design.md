# 리얼톡 관찰 파이프라인 v2 — 관찰·발화 호출 분리와 구간 타임라인 (2026-09-08)

> **구현 완료 2026-09-08** (브랜치 `feature/observe-v2`, 서버 1942 tests, 클라 EditMode 1561/1562 기준선 유지, `observe_probe` 실서버 스모크 OK). 구현 중 리뷰로 바뀐 점은 각 절에 **(구현 정정)** 으로 표시했다. 남은 것 = §9-3 수동 체크리스트 6항목 실측.

## 1. 배경과 목표

리얼톡(`observe`)은 클라이언트가 전송 간격(음성 탭, 기본 10초)마다 화면을 캡처해 보내고,
서버가 게이트(발화 예산 → 프로세스 변경 → 동적 창 → dHash)를 거쳐 비전 LLM을 한 번 불러
관찰 메모 갱신·발화 여부·대사를 한 JSON으로 받는 구조다(스펙 2026-09-02 observe-gate,
`Core/server/handlers/observe.py`).

2026-09-08 분석에서 "사용자가 무엇을 하는지 잘못 짚는다"는 문제의 원인이 해상도가 아니라
판단 구조에 있음을 확인했다(부록 A 프로브).

- **캐릭터 페르소나가 관찰자다.** system 프롬프트가 페르소나 전체 뒤에 관찰 지침을 덧붙인
  형태라 서술이 대사 쪽으로 끌려간다.
- **자기 메모가 다음 판단의 앵커다.** 모델은 이전 프레임을 못 보고 자기가 쓴 500자 메모만
  본다. 한 번 잘못 짚으면 오류가 누적된다.
- **불확실을 표현할 칸이 없다.** 스키마가 observation 문자열을 매번 요구하니 모르겠어도
  지어낸다. 근거를 먼저 적게 하는 칸도 없다.
- **활성 창 메타데이터를 힌트로만 쓴다.** 시스템이 확인한 사실인데 이미지 추측이 이를
  덮어쓰는 것을 막지 않는다.
- **자비스 LoRA가 관찰 슬롯에도 걸려 있다.** 루시아 LoRA 스케일 8은 저해상도에서 확신에 찬
  창작을 하고 1080p에서도 오판했다. LoRA 0은 모르면 "판독 불가"라고 답했다(부록 A).
- **기본 해상도 Low(180)는 판독 불가 수준이다.** 720 이상이면 작은 글자까지 읽힌다.

이 스펙은 **1단계: 리얼톡 관찰 품질**만 다룬다. 타임라인의 채팅 주입(조용히 관찰하기)은
2단계, 모르는 대상 웹 검색은 3단계로 별도 스펙이다(§10).

성공 기준: 서로 다른 활동 스크린샷 10장에서 activity 정확 9장 이상, 화면에 없는 대상을
subject로 내는 창작 0장(§9-2 실측 도구). 실서버에서 활동 전환 3회가 구간 3개로 정확히 남고,
같은 활동 지속 5분 동안 새 구간·발화 호출이 0회다.

## 2. 확정 결정 사항

| 결정 | 선택 | 근거 |
|---|---|---|
| 1단계 범위 | 관찰 품질만(호출 분리·스키마·검증·서버 내부 타임라인) | 채팅 주입까지 넣으면 실측 때 판단 품질 문제와 채팅 반영 문제가 섞인다 |
| 발화 판단 주체 | 서버 규칙(새 구간) + 캐릭터 거부권(빈 문자열) | 말이 실제 변화에 묶이고, 같은 활동 중엔 발화 호출 자체가 없다 |
| 관찰 호출 페르소나 | 없음(중립 분석기) | 기록이 캐릭터 말투에 오염되지 않는다. 사용자에게 보이는 대사는 발화 호출이 캐릭터로 만든다 |
| 관찰 호출 LoRA | 요청 단위 스케일 0 | 부록 A. 자비스 턴의 `use_lora=False` 경로를 재사용 |
| 관찰 호출 빈도 | 클라 전송 간격 + 기존 dHash·동적 창 게이트 | 서버 최소 간격은 두지 않는다(같은 손잡이가 둘이 된다) |
| 발화 예산 게이트 위치 | 발화 호출 앞 | 예산이 없어도 관찰은 돌아야 타임라인이 끊기지 않는다 |
| 클라 해상도 기본값 | High(720) | 1080의 절반 토큰으로 같은 판독. 기존 Low·Medium 저장값은 한 번 High로 올린다 |
| 활성 창 크롭 | 1단계 제외 | mmproj는 해상도를 깎지 않는다. 크롭은 토큰 절약 옵션이지 판독 필수가 아니다 |
| 타임라인 수명 | 연결 수명(서버 메모리) | 기존 게이트 상태와 같은 규칙. 영속화는 범위 밖 |

## 3. 구조

관찰 파이프라인을 네 단계로 나눈다.

1. **프레임 게이트**(기존 `ObserveGate`에서 예산 규칙 제거): 프로세스 변경 → 동적 창 쿨다운
   → dHash. 통과 프레임마다 관찰 호출을 부른다.
2. **관찰 호출**(신규, 페르소나 없음, LoRA 0): 근거 우선 JSON을 뽑는다(§4).
3. **구간 타임라인**(신규, 서버 메모리): 서버가 메타데이터로 검증한 뒤 새 구간을 열거나
   현재 구간을 잇는다(§5).
4. **발화 호출**(기존 페르소나·LoRA 유지, 텍스트 전용): 새 구간이 열렸고 발화 예산이 남아
   있을 때만 부른다(§6). 뒤처리(감정·TTS·`observe_result`·BackgroundEvent)는 기존 코드.

기존 `state["memo"]`(롤링 500자 서술)는 삭제한다. 남는 클라별 상태는 `recent_utterances`
(반복 회피), `gate`(프레임 게이트), `speak_gate`(발화 게이트), `timeline`이다.

호출 수: 통과 프레임당 관찰 1회는 지금과 같다. 새 구간이면서 예산이 있을 때만 텍스트 전용
발화 1회가 추가된다(비전 프리필 없음, 1~2초).

## 4. 관찰 호출

### 4-1. 프롬프트

system은 페르소나 없이 짧은 중립 지시문이다. 요지:

- 너는 화면 분석기다. 화면에 실제로 보이는 것만 적는다.
- 먼저 읽은 텍스트·요소를 `evidence`에 인용하고, 그 근거로 판단한다.
- 모르면 `"unknown"`을 쓴다. 추측으로 프로그램 이름·작업 내용을 지어내지 않는다.
- `[활성 창]`은 시스템이 확인한 사실이다.
- `[직전 구간]`과 같은 활동이 이어지는지 `same_as_previous`로 답한다.
- **(구현 정정)** 리뷰로 보강된 문장: `[직전 구간]`이 "첫 관찰"이면 false; 활동이 바뀌었거나 분명히 다른
  대상으로 넘어갔을 때만 false, 화면 일부만 달라 보이거나 확신이 낮으면 true; `[직전 구간]`은 참고용(화면이
  우선); 글자가 뭉개지면 evidence에 "판독 불가"를 적고 `[활성 창]`으로 알 수 있는 것 외에는 unknown·low;
  창 제목에 파일명·영상 제목이 보이면 subject는 그것을 우선하고 confidence는 medium 이상; 바탕화면·잠금
  화면은 idle. enum 목록은 `OBSERVE_ACTIVITIES`·`OBSERVE_CONFIDENCES` 상수에서 join한다(단일 출처).

user 턴: `[활성 창]`(프로세스 — 제목, 기존 `_frame_meta` 정규화), `[현재 시간]`,
`[직전 구간]` 한 줄(§5-4, 없으면 "첫 관찰") + 이미지 1장. **최근 발화 히스토리는 넣지
않는다**(관찰은 대사와 무관해야 한다).

### 4-2. 호출 파라미터

- 슬롯 `SLOT_OBSERVE`(1), 온도 `OBSERVE_TEMPERATURE`(0.3), JSON 스키마 강제, 타임아웃 30초,
  `cancel` 이벤트 — 모두 기존과 같다.
- **LoRA 오버라이드**: 자비스 턴이 쓰는 `"lora": [{"id": n, "scale": 0.0}]` 경로
  (`llm_handler._lora_off_adapters` — 구 `_jarvis_lora_override`에서 개명, `_prepare_llm_payload(lora_off=True)`)를 그대로 쓴다. 재시작 없이 요청
  단위로 적용된다. 어댑터가 없으면(순정) 빈 값이다.

### 4-3. 출력 스키마 (`OBSERVE_JSON_SCHEMA` 교체)

필드 순서가 곧 생각 순서이므로 순서를 고정한다.

```
evidence          string   화면에서 실제로 읽은 텍스트·요소 1~3개
app               string   프로그램 이름, 모르면 "unknown"
activity          enum     coding | document | browsing | video | game | chat | media_edit | terminal | idle | unknown
subject           string   구체 대상(파일명·영상 제목·페이지 주제), 모르면 "unknown"
confidence        enum     high | medium | low
same_as_previous  boolean  직전 구간과 같은 활동인가
```

`required`는 여섯 필드 전부, `additionalProperties: false`. activity는 스키마 `enum`으로 막아
목록 밖 값이 나오지 않게 한다.

### 4-4. 서버 검증 (`Core/server/observe_timeline.py`의 순수 함수, LLM 없음)

- 프로세스명이 있으면 `app`을 프로세스명으로 덮어쓴다. 모델의 `app`은 로그에만 남긴다.
- 프로세스명이 직전 구간과 다르면 `same_as_previous`를 무시하고 새 구간이다.
- `confidence == "low"`면 `subject`를 `"unknown"`으로 내린다. 낮은 확신의 대상은
  타임라인에 남기지 않는다(3단계 검색이 붙을 자리, §10).
- 스키마가 강제되지만 방어적으로: activity·confidence가 enum 밖이면 `unknown`/`low`로,
  문자열 필드가 비면 `"unknown"`으로 정규화한다. 문자열 길이는 evidence 300자·app 100자·
  subject 200자로 자른다.

### 4-5. 틱 로그

기존 게이트 로그 한 줄(`👀 Observe gate[...]`)에 이어 관찰 결과 한 줄을 남긴다.

```
👀 Observe seg[<client>]: <new|cont> act=<activity> app=<model>/<verified> subj=<subject> conf=<confidence> same=<bool> llm=<ms>
```

실측에서 "왜 이렇게 판단했나"를 이 줄과 evidence(DEBUG)로 본다. **(구현 정정)** 게이트 줄의 `llm=`은
관찰 호출만이고 발화 호출은 `speak_llm=<ms|->`로 따로 찍는다.

## 5. 구간 타임라인 (`Core/server/observe_timeline.py`)

### 5-1. 자료 구조

순수 파이썬. 시간은 `now_fn`(기본 `datetime.now`)으로 주입한다.

```python
@dataclass
class Segment:
    started_at: datetime   # 구간이 열린 시각
    updated_at: datetime   # 마지막으로 같은 활동이 확인된 시각
    process: str           # 메타의 프로세스명 그대로(없으면 "", 비교용)
    app: str               # (구현 정정) 표시용 이름 — 메타가 있으면 프로세스명, 없으면 모델의 app
    title: str             # 마지막 창 제목
    activity: str
    subject: str
    evidence: str          # 마지막 관찰의 근거(디버그용)
    passes: int            # 이 구간에서 관찰 호출이 성공한 횟수

MAX_SEGMENTS = 20              # (구현 정정) 모듈 상수

class Timeline:
    def __init__(self, now_fn=datetime.now): ...
    def apply(self, obs: Observation, meta: FrameMeta) -> bool   # True면 새 구간이 열렸다
    def current(self) -> Segment | None
    def previous(self) -> Segment | None
    def previous_line(self) -> str          # 관찰 호출용 한 줄(§5-4)
    def speak_lines(self) -> Tuple[str, str]   # (구현 정정) 발화 호출용 ([직전 활동], [지금 활동]) — 없으면 "없음"
```

### 5-2. 갱신 규칙 (`apply`)

관찰 호출이 성공한 뒤에만 부른다(취소·타임아웃·JSON 실패는 기존처럼 상태를 건드리지 않음).

- **새 구간**: 구간이 하나도 없음, 또는 검증된 프로세스명이 현재 구간과 다름, 또는
  `same_as_previous == false`. 새 구간을 열면 직전 구간은 `updated_at`으로 닫힌다.
- **이어짐**: `updated_at`을 지금으로, `evidence`를 최신으로, `title`은 메타에 제목이 있을 때만 갱신
  (메타 빠진 프레임이 제목을 지우지 않게), `passes += 1`.
  `subject`가 `"unknown"`이었는데 이번에 확신 있는 값(검증 후 unknown이 아님)이 나오면
  채운다. 이미 값이 있으면 바꾸지 않는다(같은 구간 안에서 대상이 흔들리는 것을 막는다).
  **(구현 정정)** 같은 "빈 값에서 한 번만 채운다" 규칙을 `activity`(unknown → 값)와 `process`/`app`
  (메타가 늦게 온 구간: "" → 프로세스명, 표시명도 교체)에도 적용한다. 프로세스명 비교는 양쪽 `strip()` 기준.
- **상한**: 최근 20개. 넘치면 앞에서 버린다.

### 5-3. 수명

기존 게이트 상태와 같다. `client_states`에 살고, 정상 종료 시 사라지며, 같은 client_id
중복 접속에서만 이어진다. 서버 재시작 영속화는 범위 밖(§10).

### 5-4. 관찰 호출에 주는 문맥

**직전 구간 한 줄만** 준다. 여러 구간을 주면 모델이 오래된 문맥에 끌린다.

```
[직전 구간]
14:02~14:25 · code.exe · coding · observe.py
```

구간이 없으면 `[직전 구간]\n첫 관찰`. 여기서 "직전 구간"은 `current()`다(관찰 호출 시점에는
아직 이번 프레임이 반영되지 않았으므로 현재 구간이 곧 직전이다).

## 6. 발화 호출과 게이트 재배치

### 6-1. 게이트 분리 (`Core/server/observe_gate.py`)

> (2026-09-08 speak-level 스펙으로 대체 — `SpeakGate`·쿨다운·시간당 상한 삭제, 새 구간마다 캐릭터가 발화 적극성(조용히/보통/적극적)과 `[마지막 발화]`를 보고 스스로 참는다. 프레임 게이트는 그대로.)

- **프레임 게이트** `ObserveGate`: 기존에서 `budget` 규칙만 제거. 판정 순서는
  프로세스 변경 → 동적 창 쿨다운 → dHash. `commit`은 `spoke` 인자를 받지 않는다.
- **발화 게이트** `SpeakGate`(신규): 쿨다운 `OBSERVE_SPEAK_COOLDOWN_SEC`(180)·시간당 상한
  `OBSERVE_SPEAK_MAX_PER_HOUR`(8). `allow(cfg) -> bool`, `commit(cfg)`(발화가 실제로 나갔을
  때만 차감), `budget_remaining(cfg)`. 설정 컬럼·기본값은 기존 그대로.

발화 후보 조건은 **`Timeline.apply`가 True(새 구간)일 때만**이다. 첫 관찰도 새 구간이므로
후보다. 이어진 구간에서는 발화 호출을 부르지 않는다.

### 6-2. 프롬프트

system: 채팅과 같은 페르소나(`LLM_CHAT_FORMAT`) + 짧은 지침. 요지:

- 사용자의 화면 활동이 방금 바뀌었다. 옆에서 지켜보던 캐릭터로서 건넬 한마디를 한국어
  한 문장으로 쓴다.
- 할 말이 없거나 대화 기록의 최근 발언과 의미가 겹치면 `utterance`를 빈 문자열로 낸다.
- 화면 내용은 주어진 기록 밖으로 지어내지 않는다.

히스토리: `recent_utterances`를 assistant 턴으로(기존과 같음).
user 턴: `[직전 활동]`, `[지금 활동]`(각각 시각·프로그램·activity·subject 한 줄, 직전이 없으면
"없음"), `[현재 시간]`. **이미지는 붙이지 않는다.**

### 6-3. 호출 파라미터

- 슬롯 `SLOT_OBSERVE`(1), LoRA 기본값(오버라이드 없음), JSON 스키마 `{"utterance": string}`
  강제(`SPEAK_JSON_SCHEMA`), 온도는 채팅 기본값(`OBSERVE_TEMPERATURE`를 쓰지 않는다 — 0.3은
  분석용이고 대사는 다양성이 필요하다), 같은 `cancel` 이벤트.
- **(구현 정정)** 발화 호출 타임아웃 15초(별도 상수 `_SPEAK_TIMEOUT_SEC`) — 클라 관찰 워치독 60초
  안에 관찰 30초 + 발화 + TTS가 모두 들어가야 하고, 발화는 텍스트 전용 256토큰이라 짧게 잡는다.
- **(구현 정정)** 응답 토큰 상한 `OBSERVE_SPEAK_MAX_TOKENS = 256`(코드 상수, `NOTIFY_MAX_TOKENS` 옆) —
  스키마가 문자열 길이를 막지 않으므로 폭주를 서버에서 자른다. 잘리면 JSON 파싱 실패 → `error:speak`.

### 6-4. 뒤처리

기존 코드 그대로: 감정 분석 → TTS(`TTS_MODE != 0`) → `observe_result` 전송 →
`recent_utterances` 추가 → `BACKGROUND_EVENT_USER` 기록. 클라 프로토콜은 바뀌지 않는다.
`observe_result.reason` 값만 늘어난다(§6-6, §8 표).

### 6-5. 양보(chat 도착)

관찰 호출과 발화 호출은 같은 `cancel_ev`를 받는다.

- 관찰 호출 도중 취소: 기존처럼 상태 미갱신, `send_bg_superseded`.
- 관찰 호출이 끝난 뒤 `cancel_ev`가 켜져 있음: **타임라인·프레임 게이트는 갱신**하고 발화
  호출은 건너뛴다(관찰 결과는 사실이라 버릴 이유가 없고, 사용자가 이미 말을 건 상황이라
  발화는 불필요). 결과는 `send_bg_superseded`.
- 발화 호출 도중 취소 또는 끝난 뒤 취소 확인: 발화 결과 폐기, 예산 미차감, `send_bg_superseded`.

### 6-6. 핸들러 흐름 (`handlers/observe.py`)

```
프레임 게이트 decide (스레드) → drop이면 gated:<rule> no-op
bg_sessions.begin
관찰 호출 (스레드, 30s) → 실패면 error:* no-op (상태 미갱신)
검증·정규화 → 프레임 게이트 commit → is_new = timeline.apply → seg 로그
cancel_ev 켜짐 → superseded (여기서 종료)
not is_new → reason "continued" no-op
activity == unknown → reason "unknown" no-op (구현 정정: 판독 불가는 기록만, 발화 없음)
not speak_gate.allow → reason "gated:budget" no-op   (speak-level 스펙으로 삭제)
발화 호출 (스레드, 30s) → 실패면 error:speak no-op (예산 미차감)
utterance(strip) 비어 있음 → reason "declined" no-op (예산 미차감)
감정 분석 → TTS → cancel_ev 켜짐이면 superseded (구현 정정: TTS 중 chat 도착 — 예산·기록 없음)
speak_gate.commit → observe_result(should_speak=True, reason "spoken") → recent_utterances → BackgroundEvent
예기치 않은 예외 → 프레임을 아직 못 보냈으면 error:internal (구현 정정: 클라 잠금이 60초 묶이지 않게)
```

no-op은 모두 기존 `_send_gated`(should_speak=False)로 보내 클라 잠금을 푼다.

## 7. 클라이언트 (Unity)

프로토콜 변경 없음. 바뀌는 것은 해상도 기본값이다.

- `Settings/AppSettings.cs`: `desktop.realTalkPixel` 기본값 `"Low"` → `"High"`.
  `Settings/LegacyMigration.cs`의 폴백도 `"High"`.
- **기존 저장값 한 번 올리기 (구현 정정: 플래그 대신 설정 스키마 v4 승격)**: `AppSettings.CurrentVersion`
  3 → 4, `UpgradeSchema()`의 `version < 4` 블록이 `"Low"`/`"Medium"`을 `"High"`로 올리고 `version = 4`.
  이후 사용자가 다시 Low로 내리면 v4 상태라 존중된다. Ultra는 그대로. `LegacyMigration`도 같은 규칙을
  직접 적용한다(반환값 계약용, 멱등). `DesktopObserver`의 파싱 실패 폴백도 Low → High.
- 드롭다운 옵션 라벨은 저장값과 같아야 파싱되는 구조(`DropdownTextWidget` + `Enum.TryParse`)라
  건드리지 않는다. 대신 앱 내 설정 가이드("설정 창 개요")에 한 줄을 넣는다 **(구현 정정: 실제 UI 위치 =
  기타 탭 > 실시간 대화 설정 카드 > 분석 해상도)**:
  "· 기타 > 실시간 대화 설정 > 분석 해상도 — 리얼톡이 화면을 읽는 해상도입니다. Low·Medium은 글자를 읽지
  못해 판단이 부정확하니 High 이상을 권장합니다(기본 High)."
- 전송 간격 기본 10초 유지. 클라는 `observe_result`를 받기 전 다음 캡처를 보내지 않으므로
  720p 호출(약 8초)과 겹치지 않는다.

## 8. 오류 처리

원칙(기존): 실패한 틱은 상태를 바꾸지 않고 no-op 결과로 클라 잠금만 푼다.

| 상황 | 상태 | `reason` |
|---|---|---|
| 프레임 게이트 폐기 | 미갱신 | `gated:<rule>` (기존) |
| 관찰 호출 타임아웃·JSON 실패·게이트 예외 | 미갱신 | `error:timeout` / `error:json` / `error:gate` (기존) |
| 관찰 성공, 이어진 구간 | 타임라인·프레임 게이트 갱신 | `continued` |
| 관찰 성공, 새 구간, activity=unknown(판독 불가) | 타임라인·프레임 게이트 갱신, 예산 미차감 | `unknown` (구현 정정) |
| ~~관찰 성공, 새 구간, 예산 없음~~ | ~~타임라인·프레임 게이트 갱신~~ | ~~`gated:budget`~~ (2026-09-08 speak-level로 삭제 — 캐릭터 판단) |
| 관찰 성공, 발화 호출 실패 | 타임라인·프레임 게이트 갱신, 예산 미차감 | `error:speak` |
| 발화 호출 빈 문자열 | 위와 같음, 예산 미차감 | `declined` |
| 관찰 뒤·발화 중·TTS 중 chat 도착 | §6-5 (TTS 뒤 취소도 예산·기록 없음) | superseded 프레임 |
| 예기치 않은 예외(프레임 미전송) | 미확정 | `error:internal` (구현 정정) |

enum 밖 값·빈 문자열은 §4-4 정규화로 흡수한다.

## 9. 테스트·검증

### 9-1. 서버 pytest

- `tests/server/test_observe_timeline.py`(신규): 첫 구간 생성, 프로세스 변경으로 새 구간,
  `same_as_previous=false`로 새 구간, 이어짐 시 `updated_at`·`passes`·`title` 갱신, unknown
  subject 뒤늦은 채움과 기존 값 보존, 상한 20개, `previous_line`·`speak_lines` 포맷.
- 검증 함수: app 덮어쓰기, 메타 없을 때 모델 app 유지, confidence low → subject unknown,
  enum 밖 값 강등, 빈 문자열 unknown, 길이 상한.
- `tests/server/test_observe_gate.py` 갱신: 프레임 게이트에서 `budget` 규칙 제거, `SpeakGate`
  쿨다운·시간당 상한·`commit` 없이는 미차감.
- 프롬프트 빌더(`tests/ai`): 관찰 메시지에 페르소나·최근 발화가 없고 `[직전 구간]` 한 줄이 있음,
  발화 메시지에 페르소나·최근 발화·두 구간이 있고 이미지가 없음, 두 스키마의 필드 순서와 enum,
  `additionalProperties: false`.
- `tests/server/test_ws_observe.py` 확장: 새 구간이면 발화 호출이 불리고 이어짐이면 안 불림,
  예산 없으면 발화 생략하고 타임라인은 갱신, 관찰 뒤 chat 도착 시 타임라인 갱신·발화 생략·
  superseded, 발화 실패 시 예산 미차감·`error:speak`, 빈 문자열이면 `declined`, 관찰 호출
  payload에 lora 스케일 0이 실리고 발화 호출에는 없음, `state["memo"]` 부재.

### 9-2. 실측 도구 `devtools/eval/observe_probe.py`

부록 A의 프로브를 정리한 것. 현재 화면을 잡거나 스크린샷 폴더를 받아 실제 관찰 프롬프트·
스키마·LoRA 0으로 llama-server를 직접 호출하고, §4-4 검증 후 필드를 한 줄씩 출력한다.
옵션: 높이(기본 720), LoRA 유무 비교, 결과 JSON 저장(`devtools/eval/results/`).
API 키는 llama-server 프로세스 명령줄에서 읽는다. pytest 수집 대상이 아닌 수동 실행
스크립트다(구 `tests/manual_observe_schema_check.py`는 이 도구가 대체하며 삭제했다). 이미지 파트는 운영
`_attach_images`와 같이 텍스트 앞에 붙이고, 온도·포트는 `server_config`에서 읽는다. LoRA 변형 라벨은
`lora0`/`lora_default`.

성공 기준: 서로 다른 활동 스크린샷 10장에서 activity 정확 9장 이상, 창작 0장.

### 9-3. 수동 체크리스트 (실서버·실빌드 Win64)

1. 코드 편집 → 유튜브 → 다시 편집으로 전환하며 로그의 구간 열림(`seg[...]: new`) 3회, 각
   activity 정확.
2. 같은 파일 편집 지속 5분 동안 `new` 0회, 발화 호출 0회(`continued`만).
3. 전환 직후 캐릭터 발화가 두 구간을 함께 언급하는지("아까 X 하다가").
4. 예산 소진 뒤에도 관찰 로그가 계속 찍히고 타임라인이 갱신됨(`gated:budget`).
5. 관찰 중 채팅 입력 시 superseded 또는 발화 생략, 채팅 끝난 뒤 관찰 자연 재개.
6. 클라 기본값 High, 기존 Low 저장값이 한 번 올라가고 다시 내리면 유지됨.

### 9-4. 클라 EditMode

`AppSettingsTests`·`LegacyMigrationTests`의 기본값 기대치를 High로 갱신, 마이그레이션이 한 번만
적용되는 케이스 추가. 기준선 유지.

## 10. 범위 제외·후속

- **2단계**: 타임라인을 채팅 system 프롬프트 "최근 활동" 블록으로 주입(기억 블록과 같은 자리,
  KV 프리픽스 보존), 조용히 관찰하기 토글(기록 층만 ON), 대화 종료 뒤 재개 보강.
- **3단계**: 새 구간의 `subject`가 unknown이거나 confidence가 낮을 때 창 제목·evidence로
  웹 검색(기존 `web_search` 도구)을 한 번 돌려 구간에 요약을 붙이고 발화·채팅이 참고.
- 활성 창 크롭·게이트 통과 프레임만 고해상도: 토큰 절약 옵션으로 정정(판독 필수 아님).
- 타임라인·게이트 상태의 서버 재시작 영속화, 정상 종료 시 소실(observe-gate §8 항목 유지).
- 같은 구간 안의 흥미로운 순간 발화(noteworthy 플래그) — 실측에서 아쉬우면 추가.
- 드롭다운 옵션 라벨에 판독 수준 표기(저장값 구조상 씬·바인딩 개편 필요).
- `process_change` 최소 간격·호출 예산(observe-gate §8 항목 유지).
- (구현 중 발견) `tests/manager/test_supervisor.py`의 `_llm_exited_early` 테스트 2건은 실제 llama-server가
  3982에 떠 있으면 포트 열림을 "생존"으로 보고 실패한다 — `_llm_port_open`을 monkeypatch해 격리할 것.
- `gated:budget`이 쿨다운과 시간당 상한을 구분하지 않는다(같은 줄의 `budget=N/8`로 판별 가능).
- 스펙 §8 표 밖: 중복 연결의 무음 폐기·실패 갈래의 게이트 로그 부재는 기존 동작 유지.
- 판독 불가(unknown)로 열린 구간이 뒤늦게 activity가 채워져도 `continued`라 발화 기회가 없다
  (§5-2 한 번 채우기 × §6-6 unknown 가드). 실측 뒤 "채워질 때 발화 후보" 신호 검토.

## 부록 A. 비전 프로브 (2026-09-08, 실서버)

환경: Qwen3.8-27B-UD-Q8_K_L + mmproj-BF16, llama-server b10834 CUDA 13.3, 이미지 토큰 상한
플래그 없음, 루시아 LoRA `--lora-scaled ... :8.0`. 화면 2560x1440을 높이별로 축소(JPG 75),
"창 제목·가장 작은 글씨 3줄·지금 하는 일과 근거"를 물었다. LoRA는 요청 단위 `lora` 파라미터로
8(기본)과 0을 비교했다.

| 높이 | 비전 토큰 | 소요 | LoRA 8 | LoRA 0 |
|---|---|---|---|---|
| 1080 | 2140 | 10초 | 상태바 작은 글씨 정확. 활동은 "시선 추적 프로브"로 오판 | 작은 글씨 정확. 활동·근거 정확 |
| 720 | 1020 | 8초 | 작은 글씨 정확. 활동 대체로 정확 | 작은 글씨 정확. 활동·근거 정확 |
| 360 | 320 | 5~9초 | 없는 경로·프로그램명 창작 | 절반 오독, 판단은 대략 맞음 |
| 180 | 160 | 1~5초 | 가짜 test.py 코드를 확신 있게 창작 | "판독 불가" |

결론: (1) mmproj는 해상도를 내부에서 깎지 않는다. 720 이상이면 판독 가능. (2) LoRA 8은
저해상도에서 창작을 유발하고 고해상도에서도 오판한다. 관찰 호출은 LoRA 0으로 돌린다.
(3) 기본 해상도 Low(180)·Medium(360)은 판단에 쓸 수 없다.
