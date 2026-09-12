# 리얼톡 이어지는 구간 발화 — 적극적 단계에서 화면이 크게 바뀌면 한마디 (2026-09-12)

> **구현 완료 2026-09-12** (브랜치 `feature/observe-continued-speak`, 서버 2434 tests). 구현 정정: `distance`가 `None`인 재접속 첫 틱이 실제로 이 경로에 도달해 사유를 `nodist`로 분리했고(§3-1), 지침 도입부("방금 새로운 활동이 시작됐습니다")를 이어지는 활동 블록이 이름을 불러 덮는다(§3-3). 남은 것 = §7 수동 실측 7항목.

## 1. 배경과 목표

리얼톡 v2(스펙 2026-09-08 observe-pipeline-v2)는 **새 구간이 열렸을 때만** 캐릭터에게 발화를 묻는다.
같은 구간이 이어지면 `Core/server/handlers/observe.py`가 `continued`로 끊고 발화 호출 자체를 하지
않는다. 활동 전환을 알리는 용도로는 정확하지만, 한 활동이 길게 이어지는 화면에서는 캐릭터가 통째로
침묵한다.

2026-09-12 실측(사용자 보고): Apex 레전드 사격 훈련장을 약 3분간 한 바퀴 도는 동안 관찰 호출 5틱 중
`same_as_previous=false`는 13:40:24 한 번뿐이었다. 그 한 번에만 발화가 나갔고, 맵 구조와 분위기가
크게 달라진 나머지 4틱은 전부 `continued`로 끊겼다.

```
13:38:52  subject=APEX 레전드 로커  same=true   → continued (발화 호출 없음)
13:39:23  subject=APEX 레전드 로커  same=true   → continued
13:40:24  subject=사격 훈련장       same=false  → 새 구간 → 발화  ← 유일한 한마디
13:40:54  subject=사격 훈련장       same=true   → continued
13:41:15  subject=사격 훈련장       same=true   → continued
```

관찰 모델의 판정은 프롬프트 규칙 4(`llm_prompts.py:141`, "화면 일부만 달라 보이거나 확신이 낮으면
true")대로였고, 게이트도 설계대로 동작했다. **버그가 아니라 설계의 빈칸이다.**

문제는 적극성 단계를 "적극적"으로 올린 사용자에게도 이 침묵이 그대로라는 점이다. `level`은
`observe.py:397` 이후의 발화 호출 프롬프트에서만 쓰이는데, 이어지는 구간은 `observe.py:385`에서
그보다 먼저 반환된다. 즉 `quiet`·`normal`·`active` 셋은 **이어지는 구간에서 완전히 동일하게
침묵**한다. `active` 지시문은 "변화를 보면 반갑게 말을 걸되"(`llm_prompts.py:200`)라고 약속하지만,
그 문장이 모델에게 전달되는 조건 자체가 '구간 전환'이다.

**목표**: 적극적 단계에 한해, 같은 활동이 이어져도 화면이 크게 달라졌으면 캐릭터에게 물어본다.
말할지 말지는 종전대로 캐릭터가 정한다.

**성공 기준**: 실측에서 (1) 게임을 5분 이상 이어서 할 때 적극적 단계에서 두 번 이상 말이 나오고,
(2) 그 말이 "게임 하고 있네" 류의 활동 소개 반복이 아니라 화면에서 달라진 것을 짚으며,
(3) `normal`·`quiet` 단계와 새 구간 발화 경로에는 관측 가능한 변화가 없다.

### 1-1. 대체 장치가 필요한 이유

스펙 2026-09-08 observe-speak-level은 고정 쿨다운(180초)과 시간당 상한(8회)을 **일부러 삭제**했다.
근거는 "새 구간은 드물다"는 자연 상한이었다. 이 스펙은 그 자연 상한을 푸는 것이므로, 푸는 경로에만
새 바닥 간격이 필요하다. 삭제된 쿨다운을 되살리는 것이 아니다 — **새 구간 발화 경로는 종전대로
무제한**이고, 바닥 간격은 이번에 새로 생기는 경로에만 적용된다.

## 2. 확정 결정 사항

| 결정 | 선택 | 근거 |
|---|---|---|
| 적용 단계 | `active`만 | 다른 단계의 체감을 건드리지 않는다. 되돌리기도 조건 한 줄 |
| 트리거 | 화면 변화량 + 발화 간격 | 이미 계산하는 dHash 거리를 재사용한다. "분위기가 확 달라졌다"에 직결 |
| 화면 변화량 임계 | `decision.distance >= 20` (64비트 중) | 프레임 통과 임계(10)의 두 배. 실측으로 보정 |
| 간격 기준점 | 마지막으로 **물어본** 시각(`last_ask`) | 마지막으로 **말한** 시각이면 `<pass>`마다 갱신이 안 돼 매 틱 발화 LLM을 부른다 |
| 최소 간격 | 120초 | 동적 창 쿨다운(120초)과 같은 리듬. 실효 질의 간격 ~121~133초(§3-5 정정) |
| 화면 근거 | 이어지는 구간 발화에만 `[지금 화면]`(= `Segment.evidence`) | 구간 요약 두 줄이 직전 틱과 똑같아 줄 게 없으면 같은 말만 반복된다. 새 구간 경로는 불변 |
| 판독 품질 가드 | `confidence != low`이고 `evidence != unknown`일 때만 | 화면을 못 읽은 프레임은 "새로운 것"을 말할 근거가 없다. lookup의 `lowconf` 가드와 같은 취지 |
| 규칙 4(나) | 이어지는 구간 전용 system 블록으로 좁힌다 | 그대로 두면 100% `<pass>`. `_SPEAK_MEMORY_RULE`의 조건부 추가 선례를 따른다 |
| 설정 노출 | 코드 상수(`server_config.LLM`, UI·DB 미노출) | 1차는 로그로 보정한다. `STREAM_CHAT`·`NOTIFY_MAX_TOKENS` 선례. 승격은 §8 후속 |
| 클라이언트 | 변경 없음 | 패킷(`speak_level`)·설정 UI 모두 이미 있다 |

## 3. 서버

### 3-1. 게이트 예외 (`Core/server/handlers/observe.py`)

현재 `observe.py:385`:

```python
if not is_new:
    log("continued", llm_ms=llm_ms)
    await reply_noop("continued")
    return
```

여기에 예외를 둔다. 이어지는 구간이어도 아래가 **전부** 참이면 끊지 않고 발화 호출로 넘어간다.

| # | 조건 | 막혔을 때 로그 사유 |
|---|---|---|
| 1 | `level == "active"` | `continued:level` |
| 2 | `verified.confidence != LOW` | `continued:lowconf` |
| 3 | `decision.distance is not None` | `continued:nodist` |
| 4 | `decision.distance >= OBSERVE_CONTINUED_HASH_MIN` | `continued:hash` |
| 5 | `last_ask["at"] is None or now - last_ask["at"] >= OBSERVE_CONTINUED_ASK_INTERVAL_SEC` | `continued:interval` |
| 6 | `timeline.current()`가 있고 그 `evidence`가 `UNKNOWN`이 아니다 | `continued:noevidence` |

- 조건은 **위에서부터 순서대로** 보고 처음 막힌 사유 하나만 로그에 남긴다(가장 싼 것부터).
  순서는 §7의 수동 체크리스트가 특정 사유 문자열을 합격 기준으로 삼으므로 **테스트로 고정한다**
  (§6 #13·#14) — 취향이 아니라 문서화된 검증 절차의 일부다.
- 어느 사유로 막히든 클라에 보내는 `reason`은 종전대로 `"continued"`다 — 클라 프로토콜은 바뀌지
  않는다. 사유는 서버 로그에만 남는다.
- **`distance`가 `None`인 틱은 실제로 이 경로에 온다**(Task 3 리뷰에서 프로브로 확인). 연결이 끊기면
  `ConnectionManager.disconnect`가 `client_states`를 지워 게이트(`last_hash`)가 초기화되지만
  `timeline_store`는 서버 수명이라 타임라인은 남는다. 그래서 재접속 직후 첫 틱은 `distance=None`이면서
  동시에 "이어지는 구간"이 된다(실측 로그: `pass/pass dist=- proc=Code level=active … reason=continued:nodist`).
  막는 판단은 그대로지만("변화량을 모르면 말하지 않는다", 다음 틱이면 distance가 생긴다) **사유는
  `hash`와 분리한다** — §7-6의 임계값 보정 때 `dist=-`인 틱이 "임계 20 미달" 사례로 섞이면 안 된다.
- 통과하면 지역 변수 `continued_speak = True`로 두고 아래 공통 경로를 그대로 탄다.

이후 분기는 순서를 바꾸지 않는다:

- `verified.activity == UNKNOWN` (`observe.py:389`) — 이어지는 구간에도 그대로 적용된다. 이번 프레임을
  못 읽었으면 `[지금 화면]`에 쓸 근거가 없다.
- `level == "silent"` (`observe.py:394`) — `continued_speak`는 `active`일 때만 참이라 이 경로에서
  도달하지 않는다. 새 구간 경로를 위해 그대로 둔다.

### 3-2. 상태 — `last_ask` (`_get_state`)

`client_states[client_id]`에 키 하나를 더한다. `last_spoken`과 같은 모양·같은 시계(`time.monotonic()`).

```python
def _new_last_ask() -> dict:
    """마지막으로 캐릭터에게 발화를 물어본 시각(monotonic). 캐릭터가 참아도(<pass>) 갱신된다 —
    이어지는 구간 경로의 바닥 간격은 '물어본' 횟수를 기준으로 해야 참기 연타가 매 틱 LLM을 부르지 않는다."""
    return {"at": None}
```

- `_get_state`에 `if "last_ask" not in state:` 초기화를 더한다(`last_spoken`과 같은 자리·같은 방식).
- 갱신 위치는 `stats["asked"] += 1` 바로 옆(`observe.py` 발화 호출 직전) 한 곳뿐이다. **두 경로
  모두**(새 구간·이어지는 구간) 갱신한다 — 새 구간에서 방금 물어봤으면 이어지는 구간 발화도 120초는
  기다리는 것이 맞다.
- 연결 수명 상태다. `timeline`과 달리 서버 수명 저장소로 승격하지 않는다(재접속하면 초기화 = 한 번은
  바로 물어볼 수 있다).

### 3-3. 발화 프롬프트 (`Core/ai/llm_prompts.py`)

#### system — 조건부 블록

`_build_observe_speak_messages`에 `continued: bool = False`를 더하고, 참일 때만 지침 끝에 블록을
붙인다. `_SPEAK_MEMORY_RULE`과 같은 조건부 추가 방식이다. 번호를 쓰지 않고 이름 붙인 블록으로 둔다 —
기억 규칙이 이미 `5.`를 쓰고 있어 번호가 충돌하거나 비기 때문이다.

```python
_SPEAK_CONTINUED_RULE = (
    "\n[이어지는 활동]\n"
    "지금은 같은 활동이 계속 이어지는 중이고 화면만 달라졌습니다. 위 지침의 \"방금 새로운 활동이 "
    "시작됐습니다\"는 이 경우 해당하지 않습니다. [지금 활동]은 새로 시작된 활동이 아니므로 활동 "
    "자체를 다시 소개하지 않습니다(예: \"게임 하고 있네\"). 규칙 4의 (나)도 활동을 소개하는 말에만 "
    "해당합니다.\n"
    "[지금 화면]은 방금 화면에서 읽힌 글자 조각입니다. 조각을 그대로 읽지 말고, 그중 이전에 말하지 "
    "않은 새로운 것 하나를 골라 짧게 한마디 합니다. 새로운 것이 없거나 대화 기록의 최근 발언과 "
    "겹치면 <pass>를 냅니다.\n"
)
```

둘째 문장이 지침 도입부를 **이름을 불러** 덮는 것이 중요하다(Task 1 리뷰 반영). 지침 첫 줄은
"방금 새로운 활동이 시작됐습니다"인데 이어지는 구간에서는 거짓이고, 이 기능의 성공 기준 (2)(활동
소개 반복 금지)가 바로 그 문장에 걸려 있다. 지침 자체는 고치지 않는다 — 새 구간 경로가 불변이어야 한다.

system 조립 순서는 `persona` → `memory_block` → `instruction` → `_SPEAK_MEMORY_RULE` →
`_SPEAK_CONTINUED_RULE`. `continued=False`면 system은 **현재와 바이트 단위로 같다** — 새 구간 경로의
동작·KV 캐시 프리픽스가 그대로다.

`[지금 화면]` 블록을 빌더가 직접 조립하게 하자는 안은 채택하지 않았다(Task 1 리뷰) — user 메시지의
다른 블록 넷이 모두 핸들러에 있어 하나만 옮기면 조립이 두 파일로 쪼개진다. 대신 두 발화 경로 각각에서
system 블록과 `[지금 화면]`이 함께 나가는지를 테스트로 못박는다(§6 #1·스트리밍 배선 테스트).

#### user — `[지금 화면]` 블록

`observe.py`의 `speak_input`에 블록을 하나 끼운다. 이어지는 구간일 때만이다.

```
[직전 활동]
…

[지금 활동]
…

[지금 화면]          ← continued일 때만
사격 훈련장, 스파이더, 다음 레벨 800 이보

[마지막 발화]
…

[현재 시간]
…
```

값은 `timeline.current().evidence`다. `Timeline.apply`가 이어지는 구간에서 `cur.evidence = obs.evidence`로
매 틱 최신화하므로(`observe_timeline.py:133`) 방금 프레임에서 읽은 것이 들어간다. `normalize_observation`이
이미 공백을 접고 300자로 자르므로 핸들러에서 추가 가공은 하지 않는다.

`current()`가 `None`이거나 `evidence`가 `UNKNOWN`이면 블록을 넣지 않고 `continued_speak`도 포기한다
(로그 사유 `continued:noevidence`) — 줄 근거가 없는데 묻는 것은 같은 말 반복을 부른다.

### 3-4. 호출 배선

발화 호출 경로가 둘이라 양쪽에 `continued`를 흘려보낸다.

- **스트리밍**(`server_config.LLM.STREAM_CHAT == True`, 기본): `observe.py`가
  `_build_observe_speak_messages(...)`를 직접 부른다 → `continued=continued_speak` 추가.
- **단발**: `generate_llm_response(..., inputType=InputTypeValue.OBSERVE_SPEAK, ...)` 경유 →
  `generate_llm_response`에 `continued: bool = False` 키워드를 더하고 `OBSERVE_SPEAK` 분기에서만
  `_build_observe_speak_messages`로 넘긴다(`speak_level`과 같은 취급 — 다른 `inputType`에서는 쓰이지 않는다).

### 3-5. 상수·로그

`Core/runtime/server_config.py`의 `LLM` 클래스, 기존 `OBSERVE_*` 옆:

```python
# 이어지는 구간 발화(스펙 2026-09-12) — 코드 상수(UI/DB 미노출). 적극적 단계에서만 쓰인다.
OBSERVE_CONTINUED_HASH_MIN = 20          # 이 이상 벌어진 프레임만 "화면이 크게 달라졌다"로 본다
# 동적 창(게임·영상)은 OBSERVE_DYNAMIC_COOLDOWN_SEC(120)이 프레임 자체를 막으므로,
# 이 값과 겹쳐 체감 간격이 ~120초가 아니라 ~240초로 튈 수 있다(§8, 실측 후속).
OBSERVE_CONTINUED_ASK_INTERVAL_SEC = 120 # 마지막으로 '물어본' 뒤 이만큼은 다시 묻지 않는다
```

두 쿨다운이 겹치는 메커니즘: 같은 창이 3회 연속 통과하면 `dynamic=True`가 되고 그 뒤로는 **통과할
때마다** 쿨다운이 재무장되어 프레임 자체가 ~120초에 한 번만 관찰된다.

> **정정(최종 리뷰 2026-09-12).** 이 절은 원래 "쿨다운은 `gate.commit` 시각에 무장되는데 `last_ask`는
> δ(lookup + 기억 블록 조회, 최대 ~14초) 뒤에 찍히므로 체감 간격이 ~240초로 튄다"고 적었다. **틀렸다.**
> `gate.commit`도 관찰 LLM 호출이 끝난 **뒤**에 불린다(`observe.py`의 검증·타임라인 블록). 두 시각 사이에
> 남는 것은 `timeline.apply` + 로그 + (이어지는 구간이라 대개 건너뛰는) lookup + 기억 블록 조회뿐이라
> δ ≈ 0.1~0.5초다. 두 120초는 직렬로 쌓이지 않고 나란히 흘러, 쿨다운이 풀리는 순간 질의 간격도 이미
> 충족된다. 실제 게이트 클래스를 가짜 시계로 30분 돌린 결과 **정상 상태 질의 간격 121~133초**
> (캡처 주기 10초/25초, 관찰 지연 0.5·3·8초 모두). δ가 실제로 커지는 경로는 그 구간에서 아직
> `lookup_tried`가 아닌데 모델이 갑자기 검색어를 내는 1회성 경우뿐이며, 그 한 사이클만 `interval`로
> 날아가고 자기교정된다.

반대로 제목이 자주 바뀌는 창은 창 키가 매번 새로 생겨 `dynamic`이 되지 않으므로 쿨다운이 걸리지 않고
이 값만 바닥을 잡는다. **조건 5는 게임에서는 초반 3연속 통과 구간에서만 작동하고, 제목이 자주 바뀌는
창에서는 유일한 방어다.**

`_KEY_MAP`·`sql_schema`·`sql_settings`·웹 UI는 건드리지 않는다(마이그레이션 없음).

로그는 기존 틱 로그 한 줄을 그대로 쓴다. `_log_gate`의 시그니처 변경은 없다 — `reason`에 위 표의
문자열이 들어갈 뿐이다. `dist=`가 이미 찍히므로 임계값 보정에 필요한 자료는 이미 있다.

```
👀 Observe gate[c1]: pass/pass dist=27 proc=r5apex_dx12 level=active since_last=95s
   llm=2100ms speak_llm=1400ms stream=2600ms speak=spoken(1) lookup=- note=- reason=spoken
👀 Observe gate[c1]: pass/pass dist=12 proc=r5apex_dx12 level=active since_last=31s
   llm=1900ms speak_llm=- stream=- speak=- lookup=- note=- reason=continued:hash
```

## 4. 클라이언트 (Unity)

변경 없음. `ServerClient.Observe.cs:76`이 이미 `SpeakLevelModel.ToWire(speakLevel)`로
`"active"`를 실어 보내고 있고, 설정 UI(기타 탭 발화 적극성 카드)도 그대로다.

## 5. 오류 처리·경계

- **취소**: 이어지는 구간 발화도 새 구간 발화와 같은 `cancel_ev`·`bg_sessions` 경로를 탄다. 사용자
  chat이 도착하면 `superseded`로 끝난다. 별도 처리 없음.
- **`last_ask` 갱신 시점**: 발화 호출을 **시작할 때** 갱신한다. 호출이 타임아웃·오류로 끝나도
  갱신된 채로 둔다 — 실패를 즉시 재시도하면 같은 실패를 반복할 뿐이다.
- **`timeline`이 저장소에서 축출된 경우**: `_get_state`가 매 틱 저장소에서 다시 얻으므로 새 Timeline이
  된다. 그러면 첫 관찰 → 새 구간이라 이어지는 구간 경로를 타지 않는다.
- **구 클라**: `speak_level`을 안 보내면 `normal`이므로 조건 1에서 막힌다. 동작 변화 없음.
- **`STREAM_CHAT` 토글**: 두 경로 모두 배선하므로 어느 쪽이든 같은 프롬프트를 받는다.

## 6. 테스트·검증

`OpenMascotAI_Server/tests/` 아래, 기존 파일에 더한다.

**`tests/server/test_ws_observe.py`** — 게이트 예외

| # | 상황 | 기대 |
|---|---|---|
| 1 | 이어짐 + active + dist=27 + last_ask None | 발화 호출이 일어난다(`reason`이 `continued:*`가 아니다) |
| 2 | 이어짐 + normal + dist=27 | `reason=continued:level`, 발화 호출 없음 |
| 3 | 이어짐 + quiet / silent | `reason=continued:level` |
| 4 | 이어짐 + active + conf=low | `reason=continued:lowconf` |
| 5 | 이어짐 + active + dist=12 | `reason=continued:hash` |
| 5-b | 이어짐 + active + dist=20(경계) | 발화 호출이 일어난다(`<`이지 `<=`가 아니다) |
| 6 | 이어짐 + active + dist=None(재접속 첫 틱) | `reason=continued:nodist` |
| 7 | 이어짐 + active + dist=27 + last_ask 30초 전 | `reason=continued:interval` |
| 8 | 이어짐 + active + dist=27 + last_ask 130초 전 | 발화 호출이 일어난다 |
| 9 | 이어짐 + active + evidence=unknown | `reason=continued:noevidence` |
| 10 | 이어짐 + active + activity=unknown | `reason=unknown`(기존 경로 그대로) |
| 11 | 새 구간 + 임의 단계 | `last_ask`가 갱신된다 |
| 12 | 새 구간 + normal + dist=12 | 종전대로 발화 호출(새 경로 조건이 새 구간을 막지 않는다) |
| 13 | 이어짐 + 다섯 조건 전부 위반 | `reason=continued:level` — `level`이 나머지를 전부 이긴다(§7-4 기준) |
| 14 | 이어짐 + active + dist=12 + last_ask 방금 | `reason=continued:hash` — `hash`가 `interval`을 이긴다(§7-3 기준) |

**`tests/ai/test_llm_prompts_observe.py`** — 프롬프트

| # | 상황 | 기대 |
|---|---|---|
| 13 | `continued=False` | system이 현재와 문자열 동일(회귀 가드) |
| 14 | `continued=True` | system 끝에 `[이어지는 활동]` 블록이 있다 |
| 15 | `continued=True` + `memory_block` | 기억 규칙 뒤에 이어지는 활동 블록이 온다 |
| 16 | `continued=True`, level별 | 단계 문장은 종전대로 들어간다 |

**`speak_input` 조립**은 핸들러 테스트에서 `[지금 화면]` 블록의 유무·위치를 확인한다(#1·#12).

전체 회귀: 서버 `pytest`(현재 기준선 2407 passed 이상 유지). 클라이언트는 변경이 없어 EditMode
기준선 그대로.

## 7. 수동 실측 체크리스트

1. 적극성 "적극적" + 게임 5분 이상 연속 플레이 → 두 번 이상 말이 나온다.
2. 그 말이 활동 소개 반복("게임 하고 있네")이 아니라 화면에서 달라진 것을 짚는다.
3. 정적인 화면(문서를 띄워 두고 5분 방치) → 적극적 단계에서도 조용하다(`continued:hash`).
4. 적극성 "보통"으로 같은 게임 → 종전대로 조용하다(`continued:level`).
5. 활동 전환(게임 → 브라우저) → 새 구간 발화가 종전과 같이 즉시 나온다.
6. 로그의 `dist=` 분포를 보고 임계 20이 적절한지 판단한다(너무 자주 → 올리고, 전혀 안 걸리면 → 내린다).
   셀 때 `reason=continued:nodist`인 줄은 **제외한다** — 재접속으로 변화량을 모르는 틱이라 임계값과
   무관하다. 막힌 사유는 여섯 가지다: `level` / `lowconf` / `nodist` / `hash` / `interval` / `noevidence`.
7. 리얼톡 도중 사용자가 채팅을 보냄 → `superseded`로 끊기고 중복 발화가 없다.

## 8. 범위 제외·후속

**범위 제외**

- 관찰 프롬프트 규칙 4(`same_as_previous` 판정 기준)는 건드리지 않는다. 구간이 잘게 쪼개지면
  채팅의 `[최근 화면 활동]` 블록·타임라인이 지저분해진다(브레인스토밍에서 탈락한 B안).
- 발화 호출에 이미지를 붙이지 않는다. v2의 텍스트 전용 결정을 유지한다.
- `quiet`·`normal`·`silent` 단계의 동작 변경 없음.
- 클라이언트 코드·UI 변경 없음.

**후속 후보**

- 실측 뒤 두 상수를 DB·웹 UI로 승격(`sql_schema` 컬럼 + `sql_settings` + `_KEY_MAP` + 로더·덤프).
- 이어지는 구간에서도 `[지금 화면]` 대신 구간 안 변화 요약(직전 evidence와의 차이)을 주는 안 —
  프롬프트가 "새로운 것"을 스스로 고르지 못하면 검토한다.
- **실측에서 볼 지표는 `asked`가 아니라 `declined/asked` 비율이다**(최종 리뷰). 게이트·간격 설계는
  시뮬레이션으로 검증됐고(질의 ~2분마다) 실측에서도 통과할 가능성이 높다. 승부처는 캐릭터가 물음을
  받고도 `<pass>`를 내는 비율이다. `_SPEAK_CONTINUED_RULE`은 규칙 4의 (나)만 좁히고 (다)"대화 기록의
  최근 발언과 겹친다"는 그대로인 데다, 새 블록 자체가 "새로운 것이 없거나 … 겹치면 `<pass>`"로 (다)를
  오히려 강화한다. 게다가 `recent_utterances`(5개)가 같은 게임 얘기로 채워질수록 `<pass>` 확률이
  올라간다. 로그의 `👀 Observe speak[...]: asked=/declined=/spoken=`로 바로 측정된다 —
  declined 비율이 높으면 그 마지막 문장을 완화하는 것이 1순위 후속이다.
- **API(비로컬) 모드 비용**: 종전에 `continued`로 끝나던 틱이 speak LLM 호출을 한 번 더 한다.
  `ObserveApiGuard`는 관찰 호출만 세므로 speak를 직접 막지 않지만, 시간당 관찰 호출 상한이 speak에
  도달할 수 있는 틱 수를 암묵적으로 묶고 토큰은 `usage_ledger`를 타 하루 예산 가드에 잡힌다. 그래도
  API + active 사용자는 시간당 최대 ~20회의 추가 speak 호출(페르소나+기억+히스토리)을 부담한다.
- **재접속 직후 120초 바닥이 한 번 뚫린다**(최종 리뷰 Minor): `last_ask`는 연결 수명인데 타임라인은
  서버 수명이라, 재접속하면 첫 틱은 `nodist`로 막히지만 두 번째 틱에서 곧바로 질의가 나간다.
  재접속당 최대 1회라 실해는 없으나 계약상 구멍이다.
- 죽은 설정 되살리기: `OBSERVE_SPEAK_COOLDOWN_SEC`(180)·`OBSERVE_SPEAK_MAX_PER_HOUR`(8)은 DB에
  저장만 되고 어디서도 강제되지 않는다. 실측에서 너무 수다스럽다는 피드백이 오면 이 상한을 되살리는
  것이 정공법이다.
