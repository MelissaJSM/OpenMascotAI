# 리얼톡 발화 판단 — 캐릭터 판단 전환과 발화 적극성(조용히/보통/적극적) (2026-09-08)

> **구현 완료 2026-09-08** (브랜치 `feature/observe-speak-level`, 서버 1955 tests, 클라 EditMode 1570/1571 기준선 유지). 구현 정정: `[마지막 발화]`는 `경과:`/`내용:` 두 줄(발화 내용의 '분'이 앵커에 걸리지 않게, 공백 접기), 보통 모드 앵커는 '경과'가 1분 미만, 카드는 실시간 대화 설정 바로 아래(아래 형제 밀기·되밀기), asked 이후 모든 종료 경로에 카운터 로그. 남은 것 = §5 수동 실측 6항목.

## 1. 배경과 목표

리얼톡 v2(스펙 2026-09-08 observe-pipeline-v2)는 새 구간이 열렸을 때만 발화 후보로 삼고, 그 앞에
발화 예산(`SpeakGate`: 쿨다운 180초·시간당 8회)을 둔 뒤 캐릭터가 빈 문자열로 거부할 수 있게 했다.
첫 실측(2026-09-08 13:56~13:59)에서 코딩 → 유튜브 → 코딩 전환 두 번이 모두 새 구간으로 정확히
잡혔지만, 둘 다 180초 쿨다운에 눌려 캐릭터에게 물어보지도 못했다. 사용자 결정(2026-09-08):

- **고정 쿨다운과 시간당 상한을 없앤다.** "말할지"는 캐릭터가 최선의 판단으로 정한다. 물어보는
  빈도의 자연 상한은 이미 있다 — 새 구간은 클라 전송 간격(기본 10초)당 최대 한 번이고, 발화
  호출은 텍스트 전용 1~3초다.
- **발화 적극성**을 사용자가 세 단계(조용히/보통/적극적)로 고른다. 숫자가 아니라 지시문 차이다.
- **참기가 실제로 되게 한다.** LLM은 "할 말 있어?"에 대체로 있다고 답하고 시간 감각이 없다. 그러니
  마지막 발화가 몇 초 전이었고 무슨 말이었는지, 지금 단계의 기준이 무엇인지를 판단 재료로 준다.
- 이미지 전송 간격·dHash·동적 창 게이트·관찰 호출·타임라인은 그대로다. 바뀌는 것은 "새 구간이 열린
  뒤 캐릭터에게 묻는 방식"뿐이다.

성공 기준: 실측에서 (1) 활동 전환 뒤 첫 새 구간에 캐릭터가 물음을 받고, (2) 같은 세션에서 "조용히"는
"적극적"보다 발화 수가 뚜렷이 적으며, (3) 창을 30초 간격으로 오가는 10분 동안 "보통"에서 발화가
매번 나오지 않고 거부(`declined`)가 섞인다.

## 2. 확정 결정 사항

| 결정 | 선택 | 근거 |
|---|---|---|
| 발화 예산 | 쿨다운·시간당 상한 삭제(`SpeakGate` 제거) | 캐릭터 판단이 총량을 정한다. 되살리기는 설정값 하나라 쉽다 |
| 물어보는 조건 | 새 구간 + activity ≠ unknown (v2 그대로) | 관찰 빈도가 자연 상한 |
| 적극성 단계 | 조용히 / 보통 / 적극적, 숫자 없이 지시문만 (+ 말 안 함 — quiet-observe 스펙, 발화 호출 없음) | "알아서" 판단의 취지. 실측 뒤 필요하면 바닥 간격을 설정으로 되살린다 |
| 설정 위치 | 클라이언트(기타 탭, 실시간 대화 설정 옆) + 관찰 패킷에 실어 보냄 | 리얼톡 설정이 모여 있는 자리. 서버 DB·웹 UI·재시작 불필요, 즉시 반영 |
| 저장값 | `desktop.speakLevel` int 0/1/2(조용히/보통/적극적, + 3 말 안 함 — quiet-observe 스펙), 기본 1 | 인덱스 드롭다운(`DropdownWidget`) 선례(BubbleText·IconFade·Notification) |
| 전송값 | `speak_level`: `"quiet" \| "normal" \| "active"` (+ `"silent"` — quiet-observe 스펙) | 서버가 문자열로 받아 프로필을 고른다. 없으면(구 클라) `normal` |
| 판단 재료 | 마지막 발화 경과 시간·내용, 단계 지시문 | 시간 감각 부재를 메운다 |
| 로그 | 틱 로그에 `level=` `since_last=` `speak=asked/declined/spoken` | 수다 정도를 실측으로 본다 |

## 3. 서버

### 3-1. `SpeakGate` 제거와 상태

- `Core/server/observe_gate.py`에서 `SpeakGate`를 삭제한다. `GateConfig`의 `speak_cooldown_sec`·
  `speak_max_per_hour` 필드와 `from_llm`의 두 읽기도 삭제한다. DB 컬럼 `observe_speak_cooldown_sec`·
  `observe_speak_max_per_hour`와 `server_config.LLM`의 두 상수·`_KEY_MAP` 항목은 **그대로 둔다**
  (마이그레이션 없음, 미사용 — 바닥 간격을 되살릴 때 재사용). 스펙 §6 후속에 기록.
- 클라별 상태(`client_states[...]`)에서 `speak_gate`를 빼고 `last_spoken`을 둔다:
  `{"at": float(monotonic) | None, "text": str}`. 발화가 실제로 나갔을 때만 갱신한다(TTS 뒤 취소 검사 뒤).
- `recent_utterances`(최근 5개, assistant 턴 주입)는 그대로.

### 3-2. 관찰 패킷 (`_frame_meta`)

`FrameMeta`에 손대지 않고 핸들러가 별도로 읽는다: `speak_level = data.get("speak_level")` → 소문자
strip → `{"quiet","normal","active"}` 밖이면 `"normal"`. 로그와 발화 프롬프트에 쓴다.

### 3-3. 발화 호출 입력 (`llm_prompts._build_observe_speak_messages`)

시그니처를 `_build_observe_speak_messages(user_input, history_log=None, level="normal")`로 바꾼다.
system = 페르소나 + `[관찰 발화 지침]`. 지침은 v2의 4개 규칙을 유지하되 다음을 더한다.

- 규칙 앞머리에 단계 문장 하나(`_SPEAK_LEVEL_LINES[level]`), 바로 다음 줄에 "이 모드 안내는 내부
  지침이므로 말에 드러내지 않습니다.":
  - quiet: "지금은 조용한 모드입니다. 말하지 않는 것이 기본입니다. [마지막 발화]가 \"없음\"이면 첫
    한마디는 건네도 좋고, 그 뒤로는 하던 일의 결이 완전히 달라졌을 때(일하다 쉬는 쪽으로 넘어갔거나,
    오래 이어지던 일이 끝났을 때)에만 한마디 합니다. 그 밖에는 모두 참습니다."
  - normal (실측 1차 뒤 완화, 2026-09-08 16:2x — '반반이면 참기'가 세 번 연속 침묵을 만들어 삭제): "지금은 보통 모드입니다.
    활동의 종류가 바뀌었으면(예: 코딩에서 영상 시청으로) 한마디 건넵니다. 다만 [마지막 발화]의 '경과'가 1분이 안 됐으면
    (예: '경과: 40초 전') 참고, 같은 종류 안에서 대상만 바뀐 것과 이미 말한 활동으로 되돌아온 것도 참습니다."
  - active: "지금은 적극적인 모드입니다. 변화를 보면 반갑게 말을 걸되, 같은 말을 되풀이하지는
    않습니다."
- 참기 규칙을 명시(열거형): "'utterance'를 빈 문자열로 내는 것이 곧 참는 것입니다. 다음 중 하나라도
  해당하면 빈 문자열을 냅니다 — (가) [마지막 발화]가 방금이다, (나) 지금 활동에 대해 이미 말했다,
  (다) 대화 기록의 최근 발언과 의미가 겹친다. [마지막 발화]가 \"없음\"이면 아직 한 번도 말하지
  않았다는 뜻이므로 이 조건에 걸리지 않습니다."

user 턴은 `[직전 활동]`, `[지금 활동]`, `[마지막 발화]`, `[현재 시간]` 순서. `[마지막 발화]`는 두 줄
(`경과: 3분 12초 전` / `내용: 오, 코드 짜시네요!`) 또는 `"없음"`. 경과와 내용을 한 줄로 붙이지 않는
이유는 발화 내용에 들어간 '분'이 normal 단계의 '경과' 앵커에 걸리기 때문이다. 경과 시간은
`last_spoken.at`으로 계산해 핸들러가 문자열로 만들고(`_since_text(seconds)`: 60초 미만 `"N초 전"`,
그 외 `"M분 S초 전"`), 내용의 개행·연속 공백은 `_frame_meta`와 같은 이유로 한 칸으로 접는다(블록 위조 방지).

`recent_utterances`는 지금처럼 assistant 턴으로 넣는다(반복 회피 맥락). `[마지막 발화]`가 그중 마지막과
같은 문장이라도 시간 정보가 목적이므로 중복을 허용한다.

### 3-4. 핸들러 흐름 변경 (`handlers/observe.py` §6-6 대비)

```
... → is_new = timeline.apply → seg 로그
cancel_ev 켜짐 → superseded
not is_new → "continued"
activity == unknown → "unknown"
발화 호출 (level, [마지막 발화]) → 실패 error:speak / 취소 superseded
utterance 비어 있음 → "declined"
감정 → TTS → 취소 검사 → last_spoken 갱신 → observe_result(spoken) → recent_utterances → BackgroundEvent
```

`gated:budget` 갈래는 사라진다. 게이트 로그의 `budget=N/M` 자리는 `level=<quiet|normal|active>
since_last=<Ns|->`로 바꾸고, `speak=` 값은 `asked`(호출은 했으나 실패)·`declined`·`spoken`·`-`.
클라별 카운터 `speak_stats = {"asked": n, "declined": n, "spoken": n}`를 두고 seg 로그 뒤에 한 번씩
`👀 Observe speak[<client>]: asked=.. declined=.. spoken=..`를 찍는다(실측 §5용).

### 3-5. 설정 상수

없음. `OBSERVE_SPEAK_MAX_TOKENS`(256)·`_SPEAK_TIMEOUT_SEC`(15초)는 유지.

## 4. 클라이언트 (Unity)

- `Settings/AppSettings.cs` `DesktopSettings`에 `public int speakLevel = 1;` (0 조용히, 1 보통, 2 적극적).
  `Normalize()`에서 0~2로 clamp. 스키마 버전은 올리지 않는다(새 필드 기본값으로 충분).
- `UISettingEnums.DropDownEnum`에 `SpeakLevel = 18` 추가. 옵션 라벨은 씬에 "조용히", "보통", "적극적"
  (인덱스가 저장값이라 라벨은 자유).
- 씬: 기타 탭 "실시간 대화 설정" 카드 바로 아래에 새 카드 "발화 적극성"(헤더) + 행 라벨 "말 거는 정도" +
  드롭다운. `Editor/SpeakLevelRowBaker.cs`(1회·멱등)가 `TargetMonitorRowBaker`처럼 RealtimePixel 카드를
  복제해 만들고 `DropdownManager.dropdowns[18]`에 등록한다. 옵션·배선은 런타임.
- `SettingsBindingInstaller`: `AddDropdown(Pick(dd, (int)DropDownEnum.SpeakLevel, "SpeakLevel"),
  () => S.desktop.speakLevel, v => S.desktop.speakLevel = SpeakLevelModel.Clamp(v))`.
- `ServerClient.Observe.cs`: 관찰 패킷에 `speak_level = SpeakLevelModel.ToWire(S.Current.desktop.speakLevel)`
  (`0→"quiet"`, `1→"normal"`, `2→"active"`, 범위 밖 `"normal"`). `SpeakLevelModel`은 순수 정적 클래스로
  `Settings` asmdef에 두고 EditMode 테스트를 붙인다.
- 가이드("설정 창 개요")에 한 줄: "· 기타 > 발화 적극성 > 말 거는 정도 — 리얼톡에서 캐릭터가 먼저 말을
  거는 빈도입니다(조용히/보통/적극적)."

## 5. 테스트·검증

- 서버 pytest: `test_observe_gate.py`에서 `SpeakGate` 테스트 삭제·`GateConfig` 필드 테스트 갱신;
  `test_llm_prompts_observe.py`에 단계별 문장·참기 규칙·`[마지막 발화]` 블록 순서; `test_ws_observe.py`에
  `speak_level` 파싱(없음→normal, 대소문자, 잘못된 값), `[마지막 발화]` "없음"/경과 시간 문자열,
  `last_spoken`이 spoken에서만 갱신(declined·취소 시 미갱신, TTS 실패는 발화가 나가므로 갱신)·내용
  공백 접기, `gated:budget` 부재, 카운터 로그,
  같은 새 구간이 연속으로 와도(창 번갈아) 매번 발화 호출이 나감(바닥 없음).
- 클라 EditMode: `AppSettingsTests` 기본값 1·clamp, `SpeakLevelModel` 매핑 테스트, 씬 드롭다운 등록
  테스트가 있으면(`SceneFontScaleTests` 류) 18번 항목 포함.
- 수동 실측(실서버·실빌드): (1) 보통에서 코딩 → 유튜브 → 코딩 전환 시 매 전환마다 `speak=asked`가
  찍히고 일부는 `declined`; (2) 조용히로 바꾸고 같은 시나리오에서 spoken이 줄어듦; (3) 적극적에서
  늘어남; (4) 창을 30초마다 오가는 10분 동안 보통에서 발화가 매번 나오지 않음; (5) 구 클라(값 없음)는
  normal로 동작; (6) 로그의 `since_last`가 실제 경과와 맞음(발화 직전 재계산 기준).

## 6. 범위 제외·후속

- 바닥 간격(최소 발화 간격)·시간당 상한: 실측에서 수다가 과하면 `observe_speak_cooldown_sec`를
  "바닥"으로 되살린다(DB 컬럼·설정 상수는 남겨 둔다).
- 발화 프롬프트의 시간 인지 톤(첫 실측 대사 "오후도 시작이 반인데…")은 이번 지시문 손질에서 같이
  본다. 페르소나 LoRA 자체의 수다 성향은 데이터셋 문제로 분리.
- `speak_level`을 서버 웹 UI에도 노출하는 것은 범위 밖.
