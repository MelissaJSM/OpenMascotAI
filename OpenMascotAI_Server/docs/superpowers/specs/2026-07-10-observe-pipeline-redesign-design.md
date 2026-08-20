# 화면 관찰(Observe) 파이프라인 단일 호출 재설계

날짜: 2026-07-10
상태: 설계 승인됨 (구현 전)

## 배경 / 문제

현재 관찰 파이프라인(`Ui/ws_server.py`의 `handle_observe`)은 클라이언트가 주기적으로
보내는 스크린샷을 받아 2단계 LLM 호출로 처리한다:

1. **1단계 (분석)**: 과거 2장 + 현재 1장, 총 3장의 이미지를 "비전 분석 엔진" 페르소나로
   보내 변화 정도를 0~10점 JSON으로 평가시킨다.
2. **2단계 (대사)**: 점수가 임계값(6) 이상이고 쿨다운을 통과하면, 루시아 페르소나 +
   1단계 요약 텍스트 + 현재 이미지를 다시 보내 대사를 생성한다.

문제점:

1. **31B 비전 모델을 변화 감지기로 사용**: "화면이 바뀌었는가?"는 perceptual hash로
   1ms에 코드로 판정 가능한 일인데, 이미지 3장 인코딩(수천 토큰) + 30초 타임아웃짜리
   LLM 호출로 수행한다. 로컬 VLM의 다중 이미지 비교는 능력이 약한 영역이라 점수
   자체가 노이즈다.
2. **2단계 호출의 정보 중복**: 2단계가 어차피 현재 이미지를 다시 받으므로, 1단계의
   텍스트 요약은 "이미지의 손실 압축 사본"이 원본과 함께 전달되는 셈이다. 정보를
   더하지 못하고 지연시간과 GPU 시간만 2배로 쓴다. 말하는 틱 하나에 31B 생성 2회 +
   이미지 인코딩 4장.
3. **JSON 파싱 폴백이 위험**: 프롬프트로 "JSON만 출력하라"고 부탁하고, 실패 시
   정규식으로 응답에서 **아무 숫자나** 점수로 집어온다(`ws_server.py`의
   `\b([0-9]|10)\b` 폴백). summary에 "3개의 창"이 있으면 점수 3이 될 수 있다.
4. **반복 방지가 이중 휴리스틱**: 쿨다운 카운터(3틱/2틱) + `last_spoken` 문자열 1개 +
   "반복하지 마세요" 프롬프트. 쿨다운은 진짜 새 사건도 막고, 의미적 반복은 실제로
   못 막는다.

## 결정 사항 (사용자 확인 완료)

- **A안 채택**: "감지는 코드가, 판단·대사는 모델이 한 번에".
- 클라이언트 앱은 수정 불가 → 변화 감지는 서버 측에서 수행하고,
  `observe_result` 응답 계약은 기존 그대로 유지한다.
  활성 창 제목 수집은 클라이언트 수정이 가능해지는 시점의 후속 과제로 제외.
- 과거 이미지 보관을 폐기하고 과거 맥락은 전부 텍스트(롤링 관찰 메모)로 대체.
  (채팅의 롤링 요약과 동일 패턴 재활용)
- 점수/임계값/쿨다운/warm-up 휴리스틱 전부 삭제. 발화 여부는 모델이 결정하고
  코드는 하드 리밋만 담당.
- 구조화 출력은 grammar(json_schema) 강제로 보장하고 정규식 폴백을 제거.

## 설계

### 1. 전체 흐름

```
프레임 수신 (op: observe)
   │
   ├─ [Gate 0] is_processing? → 진행 중이면 폐기 (기존 유지)
   │
   ├─ [Gate 1] dHash 비교: 직전 프레임과 해밍 거리 < 임계값 → 폐기, LLM 호출 없음
   │
   ├─ [LLM 1회] 루시아 페르소나 + 롤링 관찰 메모 + 최근 발언 이력 + 현재 이미지 1장
   │            → grammar 강제 JSON: {"observation", "speak", "utterance"}
   │
   ├─ [Gate 2] 하드 리밋: 마지막 발화 후 N초 미만이면 speak 강제 False (메모는 갱신)
   │
   └─ speak=true → TTS → observe_result 전송 (클라이언트 계약 기존과 동일)
```

- dHash로 걸러진 프레임은 응답 없이 조용히 폐기한다. (현재도 `is_processing` 중에는
  무응답이므로 클라이언트는 이미 이 패턴을 감내한다.)
- 비용: 현재는 말하는 틱당 생성 2회·이미지 4장, 조용한 틱도 생성 1회·이미지 3장.
  재설계 후에는 화면이 정적이면 0회, 변화 시 생성 1회·이미지 1장.

### 2. 클라이언트 상태 구조 (`client_states`)

기존 `summary / stored_images / cooldown / last_spoken`을 다음으로 교체:

```python
{
    "memo": "",                           # 롤링 관찰 메모 (모델이 매 호출 갱신)
    "last_hash": None,                    # 직전 프레임의 64bit dHash (이미지 파일은 즉시 삭제)
    "recent_utterances": deque(maxlen=5), # 최근 발화 (assistant 턴으로 프롬프트 주입)
    "last_speak_ts": 0.0,                 # 발화 하드 리밋용
    "is_processing": False,
}
```

- 과거 이미지 2장을 파일로 보관하던 `stored_images`는 삭제. 프레임 파일은 처리
  (또는 게이트 폐기) 직후 바로 지운다 → temp_images 누적/정리 로직 단순화.
- 연결 해제 시 정리(`ConnectionManager.disconnect`)도 새 구조에 맞게 갱신.

### 3. dHash 게이트 — `Ui/frame_gate.py` (신규)

- Pillow로 9×8 그레이스케일 축소 → 인접 픽셀 밝기 비교로 64bit dHash 생성,
  해밍 거리 계산. 의존성 추가 없음(Pillow는 이미 사용 중).
- 임계값은 `config.json`의 `OBSERVE_HASH_THRESHOLD`(기본 10, 64비트 중)로 노출,
  `Core/server_config.py`의 LLM 섹션에 로드.
- 동영상 시청처럼 매 프레임 변하는 화면은 게이트를 항상 통과하지만, 그 경우 LLM
  호출 빈도는 `is_processing` 락이, 발화 빈도는 Gate 2 하드 리밋이 자연스럽게 조절한다.

### 4. 프롬프트 구조 — `_build_observe_messages` 재작성

한 번의 호출로 관찰 갱신 + 발화 판단 + 대사 생성을 모두 처리한다:

- **system**: 루시아 페르소나(`LLM_CHAT_FORMAT`) + 관찰 모드 지시
  ("유저 화면을 지켜보다가 말 걸 가치가 있을 때만 speak=true. utterance는 한국어
  한 문장. 최근 네 발언과 의미가 겹치면 말하지 마라. observation에는 다음 관찰 때
  맥락이 이어지도록 현재 상황을 갱신해 서술하라.")
- **history**: `recent_utterances`를 assistant 턴으로 주입 → 반복 방지가 프롬프트
  부탁이 아니라 모델의 자연스러운 대화 맥락이 된다.
- **user**: `[지금까지의 관찰 메모]\n{memo}\n[현재 시간]\n{now}` + 현재 이미지 1장.
- 기존 "비전 분석 엔진" 페르소나, 점수 규칙, "8~9점을 주십시오" 유도 문구는 전부 삭제.
- 2단계 actor 프롬프트(`ws_server.py`의 `actor_prompt`)도 삭제 — 페르소나 발화가
  단일 호출에 흡수된다.

### 5. 구조화 출력 (grammar 강제)

- `Core/LlamaCpp/server.py`의 `ChatRequestConfig`에 `response_format: Optional[dict]`
  필드를 추가하고 chat handler 호출에 전달.
- OBSERVE 요청 시 `response_format={"type": "json_object", "schema": ...}`로
  다음 스키마를 강제:

```json
{
  "type": "object",
  "properties": {
    "observation": {"type": "string"},
    "speak": {"type": "boolean"},
    "utterance": {"type": "string"}
  },
  "required": ["observation", "speak"]
}
```

- 출력이 문법 수준에서 JSON임이 보장되므로 방어적 파싱·정규식 폴백 전체를
  `json.loads` 한 번으로 대체. 실패 시(사실상 발생 불가) 해당 틱만 무시하고 메모 유지.
- **구현 리스크**: llama-cpp-python `MTMDChatHandler`가 `response_format`을 존중하는지
  구현 초기에 실제 호출로 검증한다. 미지원이면 같은 스키마를
  `LlamaGrammar.from_json_schema()`로 변환해 `grammar` 파라미터로 직접 전달하는
  폴백 경로를 쓴다(서버 수정 범위 동일).

### 6. 발화 결정

- 점수(0~10), `SPEECH_THRESHOLD`, 쿨다운 카운터 → 전부 삭제.
- 모델이 `speak`를 결정. 코드는 두 가지 하드 가드만 수행:
  1. `time.time() - last_speak_ts < OBSERVE_MIN_SPEAK_INTERVAL`(기본 60초,
     `config.json` 노출)이면 speak를 False로 강제 — 단 `observation`으로 메모는
     갱신하므로 맥락은 계속 쌓인다.
  2. `utterance`가 비어 있으면 speak 무효.
- 기존 warm-up 3프레임 단계 삭제 — 첫 프레임부터 메모를 만들기 시작하고,
  말할지는 모델 판단에 맡긴다.

### 7. 변경 파일 요약

- `Ui/frame_gate.py` (신규): dHash 생성/해밍 거리 유틸.
- `Ui/ws_server.py`: `handle_observe` 재작성, `client_states` 구조 교체,
  `ConnectionManager.disconnect` 정리 로직 갱신.
- `Core/llm_handler.py`: `_build_observe_messages` 재작성,
  `_execute_llm_request`에 `response_format` 전달 경로 추가.
- `Core/LlamaCpp/server.py`: `ChatRequestConfig.response_format` 추가 및 핸들러 전달.
- `Core/server_config.py` + `config.json`: `OBSERVE_HASH_THRESHOLD`(기본 10),
  `OBSERVE_MIN_SPEAK_INTERVAL`(기본 60초) 추가.
- TTS·감정 분석·오디오 URL 생성·`observe_result` 응답 포맷은 기존 코드 재사용/유지.

### 8. 에러 처리 / 엣지 케이스

- LLM 타임아웃(기존 30초 유지): 해당 틱 무시, 메모·상태 변경 없음, 프레임 파일 삭제.
- JSON 파싱 실패(grammar 강제로 사실상 발생 불가): 동일하게 틱 무시.
- `observation`이 빈 문자열이면 기존 메모 유지.
- 첫 프레임(`last_hash` 없음): 게이트 통과시켜 첫 메모를 생성한다.
- 연결 해제: 상태 제거 시 남은 프레임 파일 정리 (기존 동작 유지, 새 구조 반영).

### 9. 테스트

`tests/`에 pytest (LLM·TTS mock):

- `frame_gate`: 동일 이미지 → 거리 0, 미세 변화 → 임계값 미만, 화면 전환 →
  임계값 초과.
- `_build_observe_messages`: 메모/발언 이력이 올바른 롤(system/assistant/user)에
  들어가는지, 발언 이력이 5개로 제한되는지.
- `handle_observe` 흐름: dHash 게이트 폐기 시 LLM 미호출, speak 하드 리밋 강제,
  메모 갱신, speak=false여도 메모 갱신, 프레임 파일 정리, 타임아웃 시 상태 불변.
- `ChatRequestConfig`: `response_format` 필드 왕복.
