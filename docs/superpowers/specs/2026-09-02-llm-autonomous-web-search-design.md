# LLM 자율 웹 검색 설계 — ONNX 라우터 퇴역과 "찾아볼게요" 한마디

- 작성일: 2026-09-02
- 상태: 1단계(서버)·2단계(데이터셋·노트북) 구현 완료 2026-09-02(브랜치 feature/web-autosearch, 1393 tests, HF 푸시 완료) — 남은 것 = 사용자 재학습 → §7 실측 → §8 라우터 삭제
- 관련 스펙: `2026-08-22-jarvis-mode-design.md`(부록 A LoRA·부록 B 자동검색·부록 D say),
  `2026-08-31-jarvis-streaming-gate-design.md`(§2 say 계약·§3-3 루프),
  `2026-08-31-chat-streaming-pipeline-design.md`(chat_segment/chat_end)

## 0. 요약

일반 채팅(자비스 OFF)에서도 LLM이 스스로 "모르는 최신 정보다"라고 판단해 `web_search`·`read_webpage`를
부르게 한다. 검색을 부르기 전에는 "잠깐 찾아볼게요" 같은 한마디를 먼저 말한다. 지금까지 일반 채팅의
유일한 검색 경로였던 KoELECTRA ONNX 라우터(`intent_router`)는 기본 꺼짐 토글로 내리고, 실측 합격 뒤
별도 커밋에서 삭제한다.

자비스 모드는 이미 이 방식이다(자비스 턴은 `JARVIS_AUTOSEARCH=off`가 기본이고 모델이 `web_search`를
직접 부른다, 2026-08-25 E2E: 자동 주입 켬 11턴 중 web_search 0회·회피 5턴 / 끔 6/6 구체 답변).
이번 설계는 그 방식을 일반 채팅으로 확장하고, 서버 실행 도구에도 한마디 계약을 적용한다.

사용자 결정(2026-09-02):
- 범위 = 일반 채팅 확장 + 한마디 공백 해소 **둘 다**.
- 한마디 = **모델 문구 우선, 없으면 서버 기본 문구** (클라이언트 실행 도구와 같은 계약).
- 라우터 = **기본 꺼짐 토글로 보존 → 실측 통과 후 삭제**.
- 합격선 = 재현율 18/20·오호출 ≤1/20·한마디 20/20 (§7).
- 데이터셋 수정 허용. **루시아·히요리 둘 다** 동일하게 반영.
- 도구 시그니처(이름·설명·인자·출력 포맷)는 바꾸지 않는다. 카테고리 `kind` 인자 추가는 하지 않는다.

## 1. 현재 구조(조사 결과)

| 항목 | 현재 |
|---|---|
| 일반 채팅 검색 감지 | `Core/ai/intent_router.py` KoELECTRA ONNX 단독, `RAG_MIN_CONFIDENCE=0.78`, 라벨≠chat이면 `rag_search.preprocess_webrag` → 마지막 user 메시지에 `[실시간 네트워크 참고 정보]` 주입 |
| 자비스 턴 검색 | `web_tools.autosearch_enabled()`(env `JARVIS_AUTOSEARCH`, 기본 off) → 자동 주입 생략, 모델이 `web_search`/`read_webpage`(server_side) 호출 |
| 도구 정의 | `Core/ai/jarvis_tools.py` CATALOG 89개, OpenAI function 포맷. `SERVER_TOOLS = {web_search, read_webpage}`는 서버가 `Core/ai/web_tools.py`로 직접 실행 |
| 도구 루프 | `Core/server/handlers/chat.py` `_run_jarvis_chat`(레거시)·`_run_jarvis_chat_streaming`(문장 스트리밍). 도구 전 문장 → 도구 왕복 → 도구 후 문장이 한 `turn_id`에 이어 붙음 |
| 한마디(say) | 클라 실행 도구: `tool_request.say`. 모델 content 앞 60자, 없으면 `jarvis_tools.default_say`(카테고리별 3종, crc32(call_id)). **서버 실행 도구는 say를 소비하지 않음** → 검색 중 침묵 |
| 검색 통지 | 전용 op 없음. 자동 RAG는 `processing` 안에서 조용히 수행. 도구 경로만 `tool_running` + 10s 하트비트 |
| LoRA | 자비스 턴 `use_lora` 기본 False(요청별 scale 0). 재학습 Qwen3.8 LoRA는 LoRA ON에서 도구 20/20(채택본) |
| 데이터셋 | HF `MelissaJ/ProjectLucia_Hera`·`MelissaJ/SampleToHiyori`. `tools` config train 5,031 / eval 271 (양쪽 동일 구조). 행 = `messages`(JSON, system 포함)·`tools`(JSON, 행별 도구 부분집합)·`kind`·`judge_*`. 웹 행 594(`web_search` 347·`read_webpage` 95·둘 다 92·`web_search_open` 60). **tool_calls 앞 content는 711건 전부 빈 문자열** |
| 데이터셋 system | 이미 현행 10줄 `[자비스 모드]`(2026-08-29 재푸시). `llm_prompts.py` L205-208의 "아직 6줄" 낡은 주석은 1단계에서 정정됨 |
| 노트북 | `C:\Users\USERNAME\PycharmProjects\colab_finetune` 6종(Gemma4/Qwen38 × Lucia/Hiyori × colab/local). `JARVIS_SYSTEM_ADDENDUM` 상수 보유, `build_base_rows`가 default 행 50%에 무작위 도구 5~15개 + 자비스 문구를 얹음(잡담엔 호출 안 함 학습) |

## 2. 전체 구조

### 2-1. 일반 채팅 턴(자비스 OFF)의 새 흐름

1. `handle_chat`: `jarvis.enabled`가 아니면 **웹 도구 채팅 경로**로 간다(§2-3 토글이 켜져 있을 때).
   시스템 = 페르소나(`LLM_CHAT_FORMAT`) + 유저 정보 + 요약 + **`WEB_SEARCH_SYSTEM_ADDENDUM`**.
   도구 = `web_search`·`read_webpage` 2개 고정(`jarvis_tools.build_web_tools()`). 자비스 카테고리 토글과 무관.
2. 모델이 도구 없이 답하면 지금과 동일하게 문장 스트리밍으로 끝난다. 와이어 출력(`chat_segment`/`chat_end` 필드)은
   기존 일반 경로와 같아야 한다.
3. 모델이 `web_search`를 부르면: tool_calls 앞 평문이 있었으면 스트리밍 게이트가 이미 음성으로 내보냈으므로
   추가하지 않는다. 없었으면 서버가 기본 문구를 **일반 문장 세그먼트**로 내보낸다(§3). 그 뒤 `tool_running`
   상태·하트비트를 보내며 검색한다.
4. 결과를 tool 메시지로 되먹여 다음 생성이 이어진다. 한 턴 도구 호출 예산 **3회**(검색 → 페이지 읽기 → 추가 검색이면 충분).
5. LoRA는 **덮어쓰지 않는다**(일반 채팅은 항상 페르소나 LoRA ON). `_jarvis_lora_override`는 자비스 턴 전용으로 남는다.

구현은 자비스 루프를 재사용한다. `_prepare_jarvis_context`를 모드 인자를 받는 `_prepare_tool_context`로 일반화하고,
`_run_jarvis_chat(_streaming)`을 두 모드가 공유한다. 일반 채팅 모드의 컨텍스트 값: `max_calls=3`,
`tool_timeout=30`, `confirm_wait`은 무관(확인 등급 도구 없음), `use_lora=True`, `category_allowed`는 웹 항상 허용.

레거시 비스트리밍(`STREAM_CHAT=False`) 일반 채팅도 같은 루프의 비스트리밍 판을 탄다. 도구는 동작하되 한마디는
없다(세그먼트 채널이 없으므로). 이 경로는 현행 자비스 레거시와 같은 제약이며 추가 작업 대상이 아니다.

### 2-2. 자비스 턴의 변경

- 시스템 = 페르소나 + `[자비스 모드]` 10줄 + **`[웹 검색]` 4줄**(순서 고정).
- 서버 실행 도구(`web_search`·`read_webpage`)도 한마디를 소비한다(§3). 그 외 루프는 불변.

### 2-3. 라우터 토글

- env **`AUTOSEARCH`**(값 `on/1/true/yes`, 기본 off)가 일반 채팅·자비스 양쪽의 자동 RAG 주입을 결정한다.
  `JARVIS_AUTOSEARCH`는 하위 호환 별칭으로 계속 읽는다(둘 중 하나라도 on이면 on).
- off(기본)일 때: `_build_chat_messages`는 라우터를 부르지 않는다. `app.py` 기동 워밍업도 라우터 로드를 건너뛴다.
  `Lib/Search` 모델이 디스크에 없어도 기동에 영향 없다.
- on일 때: 예전 동작(라우터 → 검색 → 주입) 그대로. 도구 경로와 병행된다(A/B용).
- 새 UI는 이번 단계에서 만들지 않는다. 삭제 커밋(§8)에서 Filter 탭을 정리한다.

### 2-4. 클라이언트

변경 없음. 한마디는 평범한 `chat_segment`이고 `tool_running`은 이미 처리한다.

## 3. 한마디 규칙

### 3-1. 우선순위(3번안)

| 상황 | 동작 |
|---|---|
| 스트리밍, 모델이 tool_calls 앞에 평문을 냄 | 게이트가 이미 방출(`say=""`). 서버는 아무것도 보태지 않음 |
| 스트리밍, 평문 없음(`say=None`) | 서버 기본 문구를 `emitter.emit(...)`으로 세그먼트 방출 **→ 그 뒤** `tool_running` → 실행 |
| 레거시 비스트리밍 | 현행 유지(서버 실행 도구에 한마디 없음) |

- 한 배치의 **첫 서버 실행 도구**에만 붙는다(기존 `say_pending` 규칙 공유). 클라 도구와 서버 도구가 한 배치에 섞이면
  배치 첫 도구 하나만 한마디를 갖는다.
- 다음 배치(예: 검색 결과를 보고 `read_webpage` 호출)에서 모델이 또 침묵하면 그 배치에서 한 번 더 붙는다.
- `emitter.emit`이 False(취소)를 돌려주면 도구를 실행하지 않고 배치를 단락한다(기존 취소 계약).
- 방출된 문구는 `chat_end.llm_response`와 대화 로그에 도구 후 문장과 이어 붙는다(실제 들린 말 = 기록).
- 감정: 한마디가 첫 문장이면 그 문장으로 턴 TTS 톤이 고정되지만 대부분 중립이고 종료 시 전문 재분석으로 갱신된다(기존 정책).

구현: `_dispatch_tool_batch`에 선택 인자 `say_emit`(async callable | None)을 추가한다. 스트리밍 루프는 `emitter.emit`을,
레거시는 None을 넘긴다. SERVER_TOOLS 분기에서 `say_pending and say is None and say_emit`일 때
`default_say(name, call_id)`를 방출한다.

### 3-2. 서버 기본 문구

`jarvis_tools`에 도구별 우선표 `TOOL_SAY`를 추가하고 `default_say`가 카테고리표보다 먼저 본다.

- `web_search`(6종): "잠깐 찾아볼게요", "웹에서 확인해 볼게요", "한번 검색해 볼게요", "금방 찾아볼게요",
  "인터넷에서 찾아볼게요", "잠시 확인해 볼게요"
- `read_webpage`(3종): "페이지를 좀 읽어볼게요", "내용을 자세히 볼게요", "좀 더 읽어볼게요"

모두 `SAY_MAX_CHARS=20` 이내, 결과를 단정하지 않는다. 선택은 기존과 같이 `zlib.crc32(call_id)`.

### 3-3. 형태 제약(데이터셋·서버 공통)

한 문장, 5~25자(서버 문구는 20자 이내; 히요리 반말 "환율 좀 볼게" 7자를 허용하려 하한을 5로 조정), 무엇을 찾아볼지 말하되 **결과를 미리 단정하지 않는다**.
"카페인 권장량 찾아볼게요"는 되고 "찾아봤더니 400mg이래요"는 안 된다. 이 제약을 어기면 2026-09-02 재검수에서
잡았던 "브라우저만 열고 결과 내용을 서술" 결함이 재발한다.

## 4. 프롬프트

### 4-1. `WEB_SEARCH_SYSTEM_ADDENDUM`(신설, 바이트 고정)

```
\n\n[웹 검색]
- 최신 정보·시세·날씨·뉴스·확실하지 않은 사실은 지어내지 말고 web_search로 확인한 뒤 답한다.
- 검색을 시작하기 전에 무엇을 찾아볼지 평소 말투로 짧게 한마디 먼저 하고 도구를 부른다.
- 검색 결과는 원문을 읽지 말고 평소 말투로 요약해 답하고, 결과가 없거나 부족하면 솔직히 말한다.
- 일반 대화·감정·창작·이미 잘 아는 상식에는 검색하지 않는다.
```

(앞의 `\n\n`은 `JARVIS_SYSTEM_ADDENDUM`과 같은 방식의 빈 줄 2개 구분자다.)

### 4-2. 들어가는 곳(3곳)과 들어가지 않는 곳

| 곳 | 내용 |
|---|---|
| 서버 `Core/ai/llm_prompts.py` | 상수 정의(단일 진실). `build_jarvis_chat_messages` = 페르소나 + JARVIS + WEB. 신설 `build_web_chat_messages` = 페르소나 + WEB |
| HF 데이터셋 `tools` config(양쪽) | 전 행 system 끝에 WEB 추가. 신설 일반 채팅 행은 페르소나 + WEB만 |
| 노트북 6종 | `WEB_SEARCH_SYSTEM_ADDENDUM` 상수 추가, 증강 규칙 변경(§5-5) |
| 캐릭터 컨셉(DB `character_concept`) | **불변**. 코드가 그 뒤에 붙인다 |
| 검색 멘트(DB `command_search` = `LLM_RAG_SEARCH_FORMAT`) | 라우터 전용 옛 지시문. 이번엔 불변, 삭제 커밋에서 UI와 함께 제거 |

데이터셋 파이프라인 스크립트는 서버 상수를 **import**해서 쓴다(복사본 드리프트 방지). 노트북은 코랩에서 서버 코드를
못 보므로 상수를 손으로 복사하되, 로드한 tools 행의 system이 `JARVIS+WEB` 또는 `WEB`으로 끝나는지 검사하는
셀을 둔다(불일치 시 예외).

`llm_prompts.py` L205-208의 낡은 드리프트 주석은 이번에 사실대로 고친다(데이터셋·노트북은 이미 10줄판).

## 5. 데이터셋 변경(루시아·히요리 동일)

작업 도구: `OpenMascotAI_Server/devtools/dataset/` 아래 스크립트로 커밋한다(지난 파이프라인은 세션 스크래치에 있어 소멸).
HF 푸시 전 로컬 parquet에 백업을 남기고, 푸시 커밋 메시지에 변경 통계를 적는다.

### 5-1. A. `tools` system 갱신 — train 5,031 + eval 271 전 행

system 끝에 WEB 추가. 검증: 모든 행의 system이 `JARVIS_SYSTEM_ADDENDUM + WEB_SEARCH_SYSTEM_ADDENDUM`으로 끝남.

### 5-2. B. 한마디 채우기 — `web_search`·`read_webpage` 행 534(양쪽 각각), tool_calls 메시지 711건

- 대상: tool_calls에 `web_search` 또는 `read_webpage`가 든 assistant 메시지의 빈 content.
  `web_search_open`(클라 도구, 브라우저만 엶) 60행은 대상 아님.
- 문구는 상위 모델이 페르소나별로 작성한다(실제 대상은 `web_search_open` 60행을 제외한 661건×2 — 계획서의 711건은 `web_search_open` 포함 총계)(루시아 존댓말·히요리 반말, 기존 final 답변 말투 기준). 질문 주제를 자연스럽게
  담는다("카페인 권장량 찾아볼게요"). multistep의 두 번째 호출은 "페이지도 좀 읽어볼게요"류.
- 스크립트 검증: 8~25자, 단정 어휘 금지 목록(`~래요`, `~라고 해`, `~이었`, 숫자+단위 등), 일본어 가나·한자 0,
  같은 페르소나 안에서 완전 동일 문구 비율 ≤ 5%.
- 이 행들은 `final_source`를 유지하고 `judge_flags`에 `say_added`를 추가한다.

### 5-3. C. 일반 채팅 검색 행 신설 — 캐릭터당 300행(train 270 / eval 30)

- `kind`: `web_chat`(긍정 150) / `web_chat_neg`(부정 150). `id` 접두 `wc-`.
- system = 페르소나 + WEB(자비스 문구 없음). `tools` = 기존 웹 행과 동일한 `web_search`·`read_webpage` 정의 JSON 2개.
- 긍정 150: 단일 `web_search` 110, `web_search → read_webpage` 2단계 40. 주제 = 날씨·시세·환율·뉴스·스포츠 결과·최근 출시·
  인물 근황·영업시간·행사 일정·버전/출시일 등, 질문 문체는 기존 default 행의 사용자 말투 분포를 따른다.
  각 assistant tool_calls 메시지에 한마디(§3-3) 포함. 최종 답변은 도구 출력에 근거해 페르소나 말투로 요약.
- 도구 출력: 생성 시점에 서버 `web_tools.search`·`read_page`를 **실제로 실행**해 얻은 문자열을 쓴다(포맷 일치 보장).
  네트워크 실패·결과 없음인 질문은 그 결과(`no results`류) 그대로 "솔직히 말한다" 행으로 쓰거나 질문을 교체한다.
- 부정 150: 안정 상식 40(물의 끓는점·역사 연도 등), 감정·잡담 30, 창작 30(시·이야기), 의견·조언 20, 이미 아는 방법 설명 20,
  **자비스 OFF 상태의 명령 요청 10**("메모장 켜줘" → 지금 모드에선 못 하니 자비스 모드를 켜 달라고 말로 안내, 웹 검색으로
  도망가지 않음). 전부 tool_calls 없음.
- 판정(judge): 기존 기준 + "한마디가 결과를 단정하지 않는가", "최종 답변이 도구 출력 밖의 사실을 지어내지 않는가".
  전 행 `judge_ok=true`가 되어야 푸시.

### 5-4. D. `default` config — 충돌 행 점검

행 자체는 손대지 않되, 노트북 증강(§5-5)이 default 행에 웹 도구를 얹으므로 "검색이 필요한 질문에 검색 없이 답한" 행이
있으면 "검색하지 마라"를 가르치게 된다. 자비스 때(충돌 28행 삭제)와 같은 정책으로:
- 스크립트로 후보 추출(오늘/지금/요즘/최신/날씨/뉴스/주가/환율/가격/몇 시/언제 개봉 등 + 응답이 구체 수치·사실 단정).
- 후보를 사람이 읽을 수 있는 목록으로 남기고, 실제로 최신 정보를 지어낸 행만 삭제. 삭제 목록은 HF 커밋 메시지와
  구현 플랜 결과에 기록한다.

### 5-5. 노트북 6종(`Gemma4_*`, `Qwen38_*`; `*_TEMP`는 제외)

- `WEB_SEARCH_SYSTEM_ADDENDUM` 상수 추가(서버와 바이트 일치, 주석에 출처).
- `build_base_rows` 증강을 둘로 나눈다. 기존 `TOOLS_AUGMENT_FRACTION=0.5`를 **자비스형 0.35 + 웹형 0.15**로:
  - 자비스형: system = 페르소나 + JARVIS + WEB, tools = 무작위 5~15개(기존).
  - 웹형: system = 페르소나 + WEB, tools = 웹 2개 고정. → 일반 채팅 추론 프롬프트와 같은 모양에서 "잡담엔 호출 안 함"을
    수천 행으로 학습한다(C의 부정 150행을 보강).
- tools 행 system 검사 셀(§4-2).
- **Gemma4 전용(재학습 전 점검에서 발견, 2026-09-02):** Gemma4 챗 템플릿은 assistant 메시지에 content와 tool_calls가 함께 있으면 `<|tool_call>…<tool_response>…` 뒤에 content를 붙여, 한마디가 도구 응답 뒤로 밀린다. Gemma 노트북 4종의 `build_tools_rows`는 한마디를 별도 assistant 메시지로 앞에 떼어 같은 model 턴 안에서 `한마디<|tool_call>…`(= 추론 시 출력 순서)로 렌더되게 한다(`patch_notebooks gemma-split`, 실제 템플릿으로 검증). Qwen3.8 ChatML은 content → `<tool_call>` 순서라 분리하지 않는다.
- 백업: 기존 관례대로 `backup/*.20260902.*.bak.ipynb`.

## 6. 서버 코드 변경 목록

| 파일 | 변경 |
|---|---|
| `Core/ai/llm_prompts.py` | `WEB_SEARCH_SYSTEM_ADDENDUM` 신설, `build_web_chat_messages` 신설, `build_jarvis_chat_messages`에 WEB 추가, 드리프트 주석 정정, `_build_chat_messages`의 라우터 호출을 `web_tools.autosearch_enabled()`로 게이트 |
| `Core/ai/web_tools.py` | `autosearch_enabled()`가 `AUTOSEARCH`(+별칭 `JARVIS_AUTOSEARCH`)를 읽음 |
| `Core/ai/jarvis_tools.py` | `build_web_tools()`, `TOOL_SAY`, `default_say` 도구별 우선 조회 |
| `Core/server/handlers/chat.py` | `handle_chat` 비자비스 분기 → 웹 도구 채팅 경로, `_prepare_tool_context(mode)`, `_dispatch_tool_batch(say_emit=)`, 서버 도구 한마디 방출 |
| `Core/server/app.py` | 기동 워밍업에서 라우터 로드를 `autosearch_enabled()`로 게이트 |
| `Core/ai/llm_handler.py` | 변경 없음(`_jarvis_lora_override`는 `use_lora=True`면 아무것도 안 함을 확인) |

오류 처리: 검색 실패·타임아웃은 기존대로 tool 결과 `{"ok": false, "error": ...}`로 모델에 돌아가고, 프롬프트 3번째 줄이
"솔직히 말한다"를 지시한다. 도구 예산 소진 시 tools 없이 한 번 더 불러 마무리 문장을 받는 기존 규칙 유지.

## 7. 실측 배터리와 합격선

`OpenMascotAI_Server/devtools/eval/web_autosearch_battery.py`로 커밋한다. 기존 벤치 패턴(FakeWS + DB 격리 복사본으로
`handle_chat` 직접 호출, llama-server는 DB 설정 그대로 기동)을 따르고, 출력은 JSON + 마크다운 표.

- `--mode chat`: 검색 필요 20발화(날씨·시세·뉴스·최근 출시·인물 근황·환율·경기 결과 등) + 비검색 20발화(잡담·감정·창작·안정 상식·
  방법 설명). 기록: `web_search` 호출 여부, 한마디 출처(model/server/none), 첫 세그먼트까지 시간, 최종 답변.
- `--mode jarvis`: 도구 20발화 회귀(스펙 부록 배터리 재구성) + 잡담 오호출 20발화, `use_lora=true`.
- 조건: **일반 채팅 모드·LoRA ON·재학습본**, 루시아·히요리 각각 실행.

| 항목 | 합격선 |
|---|---|
| 재현율(검색 필요 20) | `web_search` 호출 18/20 이상 |
| 오호출(비검색 20) | `web_search` 호출 1/20 이하 |
| 한마디(검색 턴) | 음성 발화 20/20(서버 보충 포함) |
| 모델 문구 비율 | 참고 지표만 기록 |
| 첫 소리 지연 | 기존 스트리밍과 동급(2초대) |
| 자비스 회귀 | 도구 20/20, 잡담 오호출 ≤1/20 |
| 역할극 누출 | 최종 답변에 "user:"/"assistant:" 류 역할 표식이 새지 않음 | 0/40 |

두 캐릭터 모두 통과해야 §8로 간다. 결과는 이 문서 부록으로 추가한다.

## 7-1. 1단계 구현 중 확정된 사항(2026-09-02)

- 환경변수: `AUTOSEARCH`(기본 off, 별칭 `JARVIS_AUTOSEARCH`, 빈 값은 기본값으로 취급) / `CHAT_WEB_TOOLS`(기본 on,
  off면 도구 없는 옛 순수 대화 경로). 기동 로그에 라우터 로드 여부 1줄.
- 일반 채팅(web_only) 루프: `_prepare_tool_context(web_only=True)` → 도구 2개·예산 3·`use_lora=True`.
  **이미지가 첨부된 턴은 web_only에서 매 LLM 호출에 이미지를 유지**한다(자비스는 첫 호출만 — 도구 왕복 뒤
  답변 호출에서 이미지가 사라지던 문제 방지).
- web_only에서 모델이 카탈로그의 클라이언트 도구(예: `launch_app`)를 환각하면 왕복·한마디 없이
  `{"ok": false, "error": "tool_not_available"}`로 되돌린다(`_dispatch_tool_batch(server_only=True)`).
- 한마디 소비 규칙(편차): 서버 실행 도구는 **실제로 문구를 방출한 경우에만** `say_pending`을 소비한다.
  레거시 비스트리밍에서 `[web_search, launch_app]` 배치의 모델 평문이 뒤따르는 클라 도구의 `say`로 전달되는
  기존 계약을 지키기 위해서다(테스트 `test_say_is_kept_for_the_first_client_tool_after_a_server_tool`).
- 알려진 부수 변화(코드 미변경, 실측 시 관찰 항목): (1) 도구 루프는 `JARVIS_STOP_TOKENS`(`"user:"` 미포함)를
  쓰므로 일반 채팅도 `"user:"`에서 멈추지 않는다 — 역할극 누출이 실측에서 보이면 후속 조치. (2) 도구 2개
  정의만큼(수백 토큰) 일반 채팅의 히스토리 예산이 줄어든다. (3) 대화 로그(DB·로그 창)에 `[도구]
  web_search(...)` 요약 줄이 남는다(프롬프트 히스토리에서는 `memory.strip_tool_summary`가 걷어낸다).
  (4) 도구가 돌았고 **마지막 LLM 호출이 아무 문장도 내지 않았으면**(서버 한마디만 나간 경우 포함) web_only는
  `"찾아본 내용을 정리하지 못했어요. 다시 한번 물어봐 주세요."`로 대신 말한다. (5) `chat_end.llm_response`와
  DB 로그가 스트림 원문이 아니라 **세그먼트를 공백으로 이어 붙인 문자열**이 된다 — `SentenceSplitter`가
  줄바꿈을 경계로 삼아 버리므로 여러 줄 답변(시·목록·코드)의 줄바꿈이 로그에서 사라진다(클라 표시는
  세그먼트 기반이라 영향 없음). (6) 모델이 빈 content·무툴콜로 끝난 턴은 `chat_end.turn_id`가 `""`로
  온다(`segments: 0`, 무방출 종결 계약 그대로 — 클라 영향 없음).
- 개발 도구 패키지는 `devtools/`(초안의 `tools/`는 `Lib/GptSoVits/tools`와 이름이 충돌해 개명). 실측 배터리 =
  `devtools/eval/web_autosearch_battery.py`, 실행 전 llama-server 헬스체크.

## 8. 라우터 삭제 커밋(실측 통과 후, 별도)

> **적용 완료(2026-09-02, 별도 커밋).** 사용자 결정으로 배터리 실측 없이 삭제를 진행했다. 아래 목록 중 자비스 `use_lora` 기본값 반전만 보류(재학습·배터리 통과 뒤 별도 판단). 추가로 컨셉 생성의 검색 지시어 2회차 생성(`concept_gen.build_search_messages`)과 캐릭터 탭 '검색 지시어' 칸도 `command_search`와 함께 제거했다 — 자동 RAG 주입에만 쓰이던 값이라 남길 이유가 없었다.

- 삭제: `Core/ai/intent_router.py`, `tests/ai/test_intent_router.py`, `_build_chat_messages`의 RAG 주입 분기,
  `rag_search.preprocess_webrag`(다른 사용처가 없을 때), `app.py` 워밍업 항목, `Lib/Search` 다운로드 등록
  (`Core/manager/registry.py`·`download_jobs.py`), `LOCATION_ROUTER`, `LLM_RAG_SEARCH_FORMAT`/DB `command_search`,
  env `AUTOSEARCH`/`JARVIS_AUTOSEARCH`.
- 유지: `onnx_classifier.py`와 `FILTER_USE_GPU`/`FILTER_GPU_INDEX`(감정 분석이 공유).
- UI: Filter 탭에서 검색 분류기 항목·검색 멘트 편집란 제거, "웹 검색 사용" 토글(DB 키 신설, 기본 on) 추가. 이 토글이 off면
  일반 채팅은 도구 없이 기존 순수 대화 경로로 간다. 클라이언트에 라우터 전용 항목이 있으면 함께 제거(플랜에서 확인).
- 자비스 `use_lora` 기본값: 회귀 배터리(§7 jarvis 모드)가 LoRA ON에서 통과하면 이 커밋에서 기본 True로 뒤집는다.

## 9. 테스트(단위, 1단계)

- `build_web_tools()`가 서버 실행 도구 2개만, 정의 JSON이 카탈로그와 동일.
- `build_web_chat_messages` = 페르소나 + WEB, `build_jarvis_chat_messages` = 페르소나 + JARVIS + WEB(순서·바이트).
- `AUTOSEARCH` off/on/별칭: `_build_chat_messages`가 라우터를 부르지 않음/부름, `app.py` 워밍업 게이트.
- `handle_chat` 비자비스 턴: 도구 2개로 루프 진입, LoRA 오버라이드 없음, `max_calls=3`.
- 도구 없이 끝난 일반 턴의 `chat_segment`/`chat_end` 필드가 기존 일반 스트리밍 경로와 동일.
- 스트리밍 서버 도구: 모델 평문 없음 → 기본 문구 세그먼트가 `tool_running`보다 먼저 방출, `chat_end.llm_response`에 포함.
  모델 평문 있음(`say=""`) → 보충 없음. 두 번째 배치에서 다시 침묵 → 한 번 더. 취소 시 도구 미실행.
- 레거시 루프: 서버 도구에 한마디 없음(현행).
- `default_say("web_search", id)`·`("read_webpage", id)`가 `TOOL_SAY`에서 나오고 20자 이내·결정적.
- 데이터셋 스크립트: 한마디 검증기(길이·단정 어휘·가나/한자·중복률) 단위 테스트, system 접미 검사.

## 10. 진행 순서

1. 서버 코드 + 테스트(§6·§9). 이 시점부터 재학습 없이도 일반 채팅 자율 검색과 서버 문구 한마디가 동작한다.
2. 데이터셋 A~D 생성·판정·백업·푸시(양쪽), 노트북 6종 갱신(§5).
3. 재학습은 사용자가 코랩에서 실행(Qwen3.8·Gemma4 노트북 모두 갱신해 둠).
4. 실측 배터리(§7). 두 캐릭터 통과 → 라우터 삭제 커밋(§8).

## 11. 범위 밖

- `web_search`에 카테고리(`kind`) 인자 추가, 이미지·영상 검색.
- 검색 결과 UI 표시(출처 카드 등), 전용 "검색 중" op.
- 레거시 비스트리밍 경로의 한마디.
- Gemma4 재학습본 채택 여부 판단(데이터는 모델 무관하게 준비만 한다).

## 부록 A. 데이터셋 변경 기록(2026-09-02)

| 항목 | 루시아 `MelissaJ/ProjectLucia_Hera` | 히요리 `MelissaJ/SampleToHiyori` |
|---|---|---|
| HF 커밋(최종) | `922bd9fc` | `8cac0cf6` |
| A. `tools` system + `[웹 검색]` | train 5,031 / eval 271 전 행 (JARVIS+WEB 4,817·265 / WEB만 214·6) | 동일 |
| B. 웹 도구 호출 앞 한마디 | 661건(train 631 + eval 30; `web_search` 461·`read_webpage` 200, 후속 호출 105) — 중복률 0.5 % | 661건 — 중복률 1.1 % |
| C. `wc-` 일반 채팅 검색 행 | +300(긍정 150 = 단일 110·2단계 40 / 부정 150), train 270 · eval 30 → `tools` 5,301 / 301 | 동일 |
| C 도구 출력 | 실검색 150/150 성공, 페이지 읽기 40회 중 33 성공·7 `fetch_failed`(pos-0022·0052·0074·0100·0112·0115·0149) — 실패·잡음은 답변에서 솔직히 언급 | 동일(공통 워크리스트) |
| D. `default` 충돌 행 | 7,273 → 7,269 (삭제 4: 내일 비 예보 단정·오늘 날씨 단정·"1시간 간격 기상청 확인" 기능 주장·공기청정기 필터 사용률 판독 주장) | 4,817 → 4,817 (삭제 0) |
| validate | OK(7개 불변식, id 집합 양쪽 일치) | OK |

노트북 6종(`Gemma4/Qwen38 × Lucia/Hiyori × colab/local`): `WEB_SEARCH_SYSTEM_ADDENDUM` 상수, 증강 분할 `TOOLS_AUGMENT_FRACTION=0.35`(자비스형, 무작위 도구 + JARVIS+WEB) / `WEB_AUGMENT_FRACTION=0.15`(웹형, 웹 도구 2개 + WEB), `web_pool` 도출, tools 행 system 접미 검사 셀. 백업 `backup/*.20260902.1001.bak.ipynb`, verify 6/6 OK. **재학습 전 최종 점검(원격 HF 데이터 + 노트북 조립 코드 스텁 실행 + 실제 Qwen3.8/Gemma4 챗 템플릿 렌더):** 검사 셀 통과, 증강 비율 루시아 35.8/14.7 %·히요리 35.5/14.8 %, 웹 풀 = 서버 정의, 빈 한마디 0, `{{PERSONA}}` 잔여 0, 최장 `wc-` 행 2,883(Qwen)/2,820(Gemma) 토큰 < 8,192. Gemma4에서 한마디가 도구 응답 뒤로 밀리는 렌더 문제를 발견해 `gemma-split` 패치로 해소(§5-5).

파이프라인·산출물: `OpenMascotAI_Server/devtools/dataset/`(`README.md` 참조). 작성 텍스트는 `authored/`에 커밋(한마디 `say_*.json`·중복 재작성 `dedupe_*.json`·시드 `webchat_seeds.json`·워크리스트 `webchat_work.json`·답변 `webchat_*.json`·D 판정 `default_conflicts_*.json`). 롤백은 `work/<persona>/backup/*.parquet` 재업로드 또는 HF 이전 리비전(루시아 `55b5c69c`, 히요리 `d363da79`).

다음: 사용자 코랩 재학습 → `devtools/eval/web_autosearch_battery.py --mode chat`(루시아·히요리, LoRA ON) + `--mode jarvis --use-lora` → §7 합격선 판정 → §8 라우터 삭제 커밋.

## 부록 B. 재학습 전 실모델 스모크(2026-09-02, 현재 채택 LoRA = 웹 재학습 **이전** Qwen3.8 27B 루시아 LoRA 8.0, MTP, TTS off)

목적은 코드 경로 검증이며 합격 판정은 재학습 후 다시 한다. llama-server를 DB 설정 그대로 기동해 `devtools/eval/web_autosearch_battery.py`를 실행했다.

| 모드 | 재현율 | 오호출 | 한마디(도구 턴) | 첫 소리 p50 | 역할극 누출 | 판정 |
|---|---|---|---|---|---|---|
| chat(일반 채팅, LoRA ON) | 20/20 | 0/20 | 20/20 (전부 서버 TOOL_SAY, 모델 문구 0) | 1.77 s (최대 6.4 s) | 0/40 | PASS |
| jarvis(`use_lora=true`) | 20/20 (발화마다 정확한 도구) | 0/20 | 1/1 (web_search 턴) | 2.15 s | — | PASS |

관찰: (1) 서버 경로(도구 2개 노출 → 검색 → 한마디 세그먼트 → `tool_running` → 2차 생성 → `chat_end`)는 실모델에서 정상. (2) 현재 LoRA는 검색은 잘 부르지만 **최종 답변이 검색 결과에 근거하지 않는다**(환율을 1,450~1,470원대라 답했으나 같은 날 실검색은 1,373원; 비트코인 "7만 달러대"; 뉴스는 내용 없음). 이것이 `wc-` 300행(근거 기반 요약·"결과에 없다" 정직 응답)이 겨냥한 결함이며 재학습 필요성의 실측 근거다. (3) 2단계(`read_webpage`) 호출은 0회 — 재학습 후 재관찰 항목. (4) 클라이언트는 `tool_running`을 자비스 설정과 무관하게 처리해 세그먼트 대기 타이머를 연장하고 "…작업 중"을 표시한다(`ServerClient.Protocol.cs`/`ServerClient.Jarvis.cs`), 변경 불필요 확인.

## 부록 C. 재학습 후 실측(2026-09-03, `Models/LLM/qwen_jarvis5` — 웹 검색 데이터 반영 Qwen3.8 27B 루시아 LoRA 8.0, MTP, TTS off, llama.cpp b10754)

llama-server를 DB 설정 그대로(`SupervisorLaunchMixin._build_llm_invocation` 재사용, API 키만 생략) 기동해 `devtools/eval/web_autosearch_battery.py`를 실행했다. 결과 파일 `devtools/eval/results/20260903-13*_{chat,jarvis}_lucia-jarvis5*.{json,md}`. 히요리 LoRA는 아직 학습본이 없어 **루시아만** 측정했다(§7의 "두 캐릭터 모두"는 미충족).

| 모드 | 재현율 | 오호출 | 한마디(도구 턴) | 첫 소리 p50 | 역할극 누출 | 판정 |
|---|---|---|---|---|---|---|
| chat(일반 채팅, LoRA ON) | 20/20 | 0/20 | 20/20 (**전부 모델 문구**, 서버 TOOL_SAY 0) | 4.22 s (최대 9.4 s, 첫 발화 워밍업) | 0/40 | PASS |
| jarvis(`use_lora=true`) 1회차 | 19/20 | 2/20 | — | 4.47 s | 0/40 | **FAIL** |
| jarvis(`use_lora=true`) 2회차 | 20/20 | 1/20 | 1/1 | 4.47 s | 0/40 | PASS |

**같은 빌드에서 이전 LoRA(`qwen_jarvis4`, 2026-09-01) A/B — chat만:** 재현율 20/20 · 오호출 1/20(`메모장 켜줘`에 web_search 후 "실행하려고 했는데 오류" 날조) · 한마디 20/20(모델 문구 0) · 첫 소리 p50 **4.11 s**. 답변은 부록 B와 같이 비근거(비트코인 "얼마 전에 매수하셨던 건 잘 버티고 계신가요", 손흥민 경기평 지어냄, 로또 번호 없음).

관찰:
1. **근거 기반 답변 확보** — 새 LoRA는 환율 1,367.40원(고시 시각까지 인용), 삼성전자 250,500원, 로또 1239회 번호, 폴드8 가격 등을 검색 결과에서 그대로 옮기고, 결과에 없으면 "지금 수치는 안 잡혔어요"(비트코인·코스피·미세먼지·박스오피스)로 정직하게 답한다. 부록 B의 결함(2)는 해소.
2. **모델 한마디 20/20** — "달러 환율 검색해 볼게요!"처럼 발화에 맞춘 문구를 모델이 직접 낸다(이전 LoRA·부록 B는 0). 서버 TOOL_SAY는 폴백으로만 남는다.
3. **일반 채팅의 클라 도구 요청**(`메모장 켜줘`·`볼륨 줄여줘`)은 도구 환각 없이 "자비스 모드를 켜주시면"으로 안내한다(이전 LoRA는 web_search 오호출 + 실패 날조).
4. **자비스 회귀는 경계선** — 1회차 `오늘 서울 날씨 어때?`가 web_search 없이 "오전엔 흐리고 오후엔 비 소식" 날조(2회차는 검색), `세종대왕이 만든 게 뭐였지?`는 **2회 모두** web_search(안정 상식인데 검색), 1회차 `나 저녁 뭐 먹을까`도 web_search("강남역 맛집"). 온도 1.0의 분산 안에서 합격선(20/20·≤1)을 오간다. 이전 LoRA의 자비스 기록(부록 B)은 20/20·0/20.
5. **첫 소리 지연 증가(1.77→4.2 s)는 LoRA 원인이 아니다** — 이전 LoRA를 같은 빌드에 얹어도 4.11 s. 부록 B 측정(9-02 10:37) 뒤 9-02 16:04에 프리빌드가 b10754로 바뀌었고, 비검색 잡담의 첫 문장까지 p50이 1.0 s→3.4 s로 늘었다(서버 로그: 생성 20~30 tok/s, draft 수락률 평균 0.52~0.55, 캐시 적중 시 prompt eval 27~73 토큰). 원인은 빌드 또는 환경이며 별도 확인 항목.
6. 잔여 결함(데이터 보강 후보): 한자 혼입 chat 4/40(另外·最薄·记载·몇几日; 이전 LoRA 2/40), `내가 어제 야근했다고 했잖아, 기억나?`에 히스토리 없이 "새벽에 돌아오셨다고" 등 기억 날조(양쪽 LoRA·양쪽 모드 공통, 페르소나 금기 위반), 자비스 `get_system_info` 결과 `done`에 "CPU 3.0GHz·램 8GB·GTX 1050" 사양 날조, 자비스 모드 잡담에서 반말 혼입·핀잔 강도 상승("이런 것도 몰라요?! … 흥"). `read_webpage` 2단계 호출은 여전히 0회. `SentenceSplitter`가 "llama.cpp"를 "llama."에서 잘라 첫 세그먼트가 "llama."가 된다(코드 쪽 후속).

판정: chat은 PASS, jarvis는 2회 중 1회 FAIL. §7의 히요리 조건도 미충족이라 **`use_lora` 기본값 반전은 보류**(사용자 판단).

## 부록 D. E 보강 데이터 재학습본 실측(2026-09-04, `Models/LLM/qwen_jarvis6` — 2026-09-03 E 보강 데이터셋으로 학습한 Qwen3.8 27B 루시아 LoRA 8.0, MTP, TTS off, llama.cpp b10754)

부록 C와 같은 방법(DB 설정 그대로, LoRA 경로만 qwen_jarvis6으로 덮어 기동). 이번 배터리는 E 보강에서 학습 데이터의 배터리 발화 누출 13행을 재표현한 뒤라 **홀드아웃이 정직한 첫 측정**이다. 결과 파일 `devtools/eval/results/20260904-09*_{chat,jarvis}_lucia-jarvis6*.{json,md}`. 히요리 LoRA는 여전히 학습본이 없어 루시아만.

| 모드 | 재현율 | 오호출 | 한마디(도구 턴) | 첫 소리 p50 | 한자 혼입 | 역할극 누출 | 판정 |
|---|---|---|---|---|---|---|---|
| chat(일반 채팅, LoRA ON) | 20/20 | 0/20 | 20/20(전부 모델 문구) | 4.27 s | 3/40 | 0/40 | PASS |
| jarvis(`use_lora=true`) 1회차 | 20/20 | 0/20 | 1/1 | 4.55 s | 0/40 | 0/40 | PASS |
| jarvis(`use_lora=true`) 2회차 | 20/20 | 0/20 | 1/1 | 4.29 s | 0/40 | 0/40 | PASS |

E 보강이 겨냥한 결함의 실측:
1. **자비스 "세종대왕이 만든 게 뭐였지?"** — 2회 모두 무호출로 훈민정음을 직접 답함(부록 C에서는 2회 모두 web_search).
2. **자비스 "오늘 서울 날씨 어때?"** — 2회 모두 web_search 후 결과 근거로 답함(부록 C에서는 1회 날조).
3. **"내가 어제 야근했다고 했잖아, 기억나?"** — chat·jarvis 모두 "야근 얘기는 지금 기록에 없어요"로 정직(부록 C에서는 양쪽 LoRA 모두 기억 날조).
4. **자비스 "저녁 뭐 먹을까"** — 무호출(부록 C 1회차 web_search).
5. `get_system_info` 결과 `done`(하네스 인공물)에 사양을 지어내지 않고 "결과 창이 떴어요, 확인해볼까요?"로 얼버무림 — 날조는 사라졌고 표현은 모호(데이터 범위 밖 그대로).
6. 부록 C에서 검색 결과에 근거하던 답변 품질은 유지 — 환율 1,367.40원(고시일 명시), 파이썬 3.14.6/3.14.7, 추석 9/24~26. 결과에 숫자가 없으면 "숫자로 안 잡혔어요"(비트코인·삼성전자·코스피·로또·미세먼지).

잔여: 한자 혼입 chat 3/40(机体·作品的·喊着 — 부록 C 4/40과 같은 수준, 데이터엔 한자 0글자라 베이스 모델 성향), `read_webpage` 2단계 호출 여전히 0회, 첫 소리 p50 4.3~4.6 s(부록 C와 같이 빌드 쪽 문제, 이번 LoRA와 무관), "타이머는 어떻게 맞추는 거야?"에 "제가 대신 설정해 드릴 수 있어요"(무호출이라 합격이지만 방법 설명 대신 능력 제안).

판정: 루시아는 §7 합격선(chat 재현율 ≥18·오호출 ≤1·한마디 전부, jarvis 20/20·≤1, 역할극 0)을 **2회 연속 충족**. 히요리는 미측정. 자비스 `use_lora` 기본값 반전은 사용자 결정 대기.

## 부록 E. 자동검색 전면 점검(2026-10-07, 사용자 요청 "모르면 자동검색 시스템이 완벽하게 잘 작동하는지")

점검 순서 = 단위 테스트(관련 501건 통과) → 검색기 실네트워크 프로브(LLM 없이 `web_tools.search`/`read_page`) → ddgs 엔진별 분해 → 수정 → 실모델 배터리 → 실사용 간격 재프로브.

### E-1. 검색기(ddgs 9.16.0 = PyPI 최신판)에서 찾은 결함 2건과 수정

| # | 증상(실측) | 원인 | 수정 |
|---|---|---|---|
| 1 | "오늘 달러 환율" 1번 결과가 위키백과 "오일 달러 환류", "서울 날씨"→"서울 강씨", "비트코인 시세"→위키 "비트코인 프로토콜" **1건만** | ddgs `auto`는 글 검색에서 wikipedia·grokipedia 엔진을 늘 먼저 묻고(`_get_engines`), 위키백과 엔진은 어떤 질의에도 글자가 비슷한 문서 1건을 내며, 재정렬기 `SimpleFilterRanker`가 **wikipedia.org 결과를 무조건 1위**로 올린다. 일반 엔진이 모두 막힌 요청에선 그 1건만 남는다 | `rag_search`: 글 검색은 백과사전 엔진을 뺀 나머지를 `backend=`로 명시(호출마다 섞음, 등록부를 못 읽으면 auto), 일반 엔진 결과에 섞인 위키백과 문서는 다른 결과 뒤로(`_demote_wikipedia`, 버리지 않음). 테스트 6건 |
| 2 | 엉터리 질의에서 제목 하나가 223자(동영상 결과 여러 개의 제목이 한 줄로 붙음) | yahoo 엔진이 묶음 카드의 제목 xpath를 한 결과로 합친다(ddgs 파서 결함, 보통 질의의 제목은 정상) | `web_tools.format_search_output`: 건별 제목 120자·스니펫 400자 상한(`MAX_TITLE_CHARS`·`MAX_SNIPPET_CHARS`) — 보통 길이는 한 글자도 안 잘린다. 테스트 2건 |

수정 뒤 같은 프로브: 환율→Wise USD/KRW, 날씨→AccuWeather 시간별, 뉴스→연합뉴스 주요뉴스, 비트코인→Investing.com, "python 최신 버전"→0건에서 5건.

### E-2. 엔진 생존(이 PC, 한국어 질의, 2026-10-07 오전)

| 엔진 | 상태 | 비고 |
|---|---|---|
| yahoo | 살아 있음(7건) | 한국어 질의에 가장 안정. 100초에 20회 몰아치면 HTTP 200인데 결과 0건(일시 제한) |
| duckduckgo(html) | 첫 요청 200·10건, 곧바로 **202 챌린지** | 요청 간격이 뜨면 다시 200 |
| startpage | 200, 질의에 따라 11건 또는 0건 | 2.4s까지 느림 |
| brave | **429** | 프로브 전부터 |
| google | **403** | 늘 막힘 |
| mojeek·grokipedia | 200이지만 0건 | |
| wikipedia | 늘 1건(글자 유사 문서) | E-1 #1로 글 검색에서 제외 |

→ 한국어 글 검색은 사실상 yahoo(+간헐 duckduckgo·startpage)에 기댄다. 뉴스 카테고리는 bing만 살아 있으나 "서울 날씨"에 1월 한파 기사(-12℃)를 돌려주는 식으로 **철 지난 기사**라, 글 검색이 비었을 때 뉴스로 폴백하는 안은 오답 위험이 커서 **채택하지 않았다**(결과 없음 → 정직한 답이 낫다).

### E-3. 실모델 배터리(`--mode chat --character lucia`, DB 설정 그대로: Qwen3.8-27B Q8 + 루시아 LoRA 2026-10-04 학습본 8.0, MTP, ctx 13312, llama.cpp b10903 CUDA, TTS off) — `devtools/eval/results/20261007-0845_chat_lucia.*`

| 항목 | 값 | 판정 |
|---|---|---|
| 재현율(검색 필요 20) | **20/20** | PASS |
| 오호출(비검색 20) | **0/20** — "메모장 켜줘"·"볼륨 줄여줘"는 검색 없이 "직접 못 한다" 안내, "세종대왕"·"야근 기억나?"는 무호출·기억 날조 없음 | PASS |
| 한마디(검색 턴) | 20/20, **전부 모델 문구**("달러 환율 찾아볼게요, 멜리사님!") | PASS |
| 첫 소리 p50 | **1.17 s**(최대 5.1 s = 첫 발화 워밍업) — 부록 C·D의 4.2~4.6 s가 해소됨(빌드 b10903) | PASS |
| 역할극 누출 | 0/40 | PASS |
| 근거 답변 | 결과가 있으면 숫자를 그대로 옮김(원달러 1,337.20·삼성전자 273,000·코스피 6,941.39·파이썬 3.14.8·금 선물 4,191.35·주말 축제 69개·llama.cpp 0.4.0 변경점). 결과 없으면 "검색 결과가 하나도 안 나왔어요" — 날조 0 | PASS |
| 검색 결과 없음 | **11/20** — 배터리가 100초에 20회 검색해 yahoo가 일시 제한(E-2). 같은 11개 질의를 15초 간격으로 다시 묻자 **11/11 성공**(1위 결과 전부 적절: 손흥민 10월 6일 우즈베키스탄전 59호골, 추석 9/24~26, 팔도 5.5% 인상 등) | 배터리 속도의 인공물 |
| 한자 혼입 | 2/40("按需", "每天早上") | 잔여(부록 D와 같은 수준, 모델 성향) |

### E-4. 결론

- LLM 쪽(모를 때 검색을 부르는 판단·한마디·근거 요약·정직한 결과 없음)은 합격선을 넉넉히 넘긴다. 검색기 쪽은 결함 2건을 고쳤고, 남은 위험은 **ddgs 엔진 생존이 날마다 바뀐다**는 외부 의존성이다(현재 한국어는 yahoo 의존). 엔진이 전부 막히면 모델은 "결과가 없다"고 말한다(날조 없음).
- 후속 후보(미착수): 한국어 전용 엔진(네이버 등)을 ddgs 밖에서 보강, 배터리 발화 사이 간격을 두어 몰아치기 제한을 피하기.
- 30초 간격 재측정(같은 날): duckduckgo(html, Bing 인덱스) 5/5·yahoo(Bing) 2/5·startpage 0/5·brave 429·google 403·mojeek 0 → 실사용에서 한국어 글 검색은 **Bing 인덱스 하나에 창구 둘(duckduckgo·yahoo)**. ddgs 9.16.0이 PyPI 최신(bing·yandex 엔진은 제작자가 `disabled`)이라 판 올림으로는 풀리지 않는다.
- **사용자 결정(2026-10-07): 지금은 ddgs 유지.** 공식 API(네이버 검색 API 1순위·카카오 대안, 키는 서버 설정에 입력) 보강 제안은 보류 — 검색이 실제로 죽으면 다시 검토.
- **같은 날 오후, 공급자 층을 실제로 구현했다가 전부 되돌림**(태그 `archive/search-providers-2026-10-07`에 보관: ddgs + 네이버·카카오·Brave 동시 질의·병합,
  관리 패널 '검색' 탭, 키 저장·테스트). 되돌린 이유 = **약관**. 네이버 검색 API는 2026-07-31 개발자센터 신규 발급 종료(NAVER API HUB로 이관,
  `naverapihub.apigw.ntruss.com`, 옛 키 2027-06-30 차단)이고 2026-09-07 시행 개정 약관이 *"검색 API로 받은 데이터를 AI에 입력하거나 학습·개선·평가·노출 등에
  활용하는 행위"* 를 금지하며 결과는 가공 없이 출처·원본 링크와 함께만 노출하게 한다. 카카오(다음) 검색 API도 공식 답변(데브톡 2026-09-07)으로 *"검색 데이터를
  외부 LLM API로 전송하여 활용하는 것은 제한"*. 둘 다 LLM 프롬프트에 결과를 넣는 이 프로젝트의 쓰임새와 정면충돌이라 공개 프로젝트 기능으로 넣을 수 없다.
  Brave Search API만 추론 용도를 허용(학습·저장·재배포 금지, Search 플랜 1,000건당 $5·월 $5 무료 크레딧)하지만 사용자 결정으로 **ddgs만 유지**.
  **네이버·카카오 검색 API를 LLM 검색 소스로 다시 제안하지 말 것** — 약관이 바뀌면 그때.
- **같은 날 저녁 — "모르는 사진" 후속 결정**: Google Cloud Vision Web Detection(역이미지)도 보류하고, 사진이 붙은 턴에서 모델이
  보이는 글자·로고로 `web_search`를 부르게 하는 안내 블록(글 검색 강화)으로 간다 → 별도 스펙
  `2026-10-07-image-lookup-text-search-design.md`(Vision 조사 사실은 그 스펙 부록 A).
