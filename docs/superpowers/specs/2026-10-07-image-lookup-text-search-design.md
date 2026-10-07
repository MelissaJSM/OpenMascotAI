# 모르는 사진 정체 확인 — 사진 턴 글 검색 안내 블록 설계 (2026-10-07)

> 사용자가 사진을 붙여 "이게 뭐야?"라고 물었는데 모델이 모를 때, 역이미지 검색 API 없이 **사진에 보이는 글자·로고·특징으로
> `web_search`를 부르게** 하는 작은 프롬프트 변경과 그 실측. 자율 웹 검색 스펙 `2026-09-02-llm-autonomous-web-search-design.md`의 후속이며,
> Google Cloud Vision(역이미지) 도입은 **보류**(부록 A).

## 0. 요약

- 사진이 붙은 턴에서 **그 턴의 도구 목록에 `web_search`가 있을 때만**, 마지막 user 메시지에 4줄짜리 `[사진 확인]` 블록을 끼운다.
  system·히스토리·바이트 고정된 `[웹 검색]` 지시문·`web_search` 설명은 한 글자도 바꾸지 않는다(LoRA 재학습 없음, KV 프리픽스 손실 0).
- 검색 시점은 **"답에 그 정체가 필요할 때만"**(사용자 결정) — "이게 뭐야"·"이 캐릭터 누구야"·"이거 얼마야"는 검색, "이 사진 어때?"는 검색하지 않는다.
- 관찰(리얼톡)·선톡·알림·프리픽스 워밍업·도구 없는 채팅에는 들어가지 않는다. 클라이언트 변경 없음.
- 실측은 기존 배터리에 `--mode image`를 더해 사진 15장(양성 10·음성 5)으로 **블록 없는 기준선과 비교**한다.

## 1. 배경과 결정

### 1-1. 요구

"이미지를 보냈는데 이게 뭔지 몰라. 그래서 이미지 기반 웹 검색을 하도록 유도할 순 있나?"(2026-10-07 오전). 로컬 비전 모델(Qwen3.8-27B + mmproj)은
사진에 **무엇이 찍혔는지**는 말하지만, 특정 제품·작품·캐릭터·장소의 **정체**는 모르면 지어내거나 얼버무린다.

### 1-2. 같은 날의 결정 경로

1. 검색 공급자 층(네이버·카카오·Brave 동시 질의)을 구현했다가 **약관**(네이버 2026-09-07 개정 "검색 데이터를 AI에 입력… 금지", 카카오 "외부 LLM 전송 제한")으로
   전부 되돌렸다(태그 `archive/search-providers-2026-10-07`, 09-02 스펙 부록 E).
2. 역이미지 후보를 조사했다 — 네이버 API HUB 이미지 검색·Brave Image Search는 **글 → 이미지 목록**이라 역이미지가 아니고, 역이미지 API는 전부 유료
   (SerpAPI Google Lens·TinEye; Bing Visual Search 퇴역). 유일하게 쓸 만한 것이 Google Cloud Vision **Web Detection**(부록 A).
3. **사용자 최종 결정: B = ddgs 글 검색 강화·보완, Vision 보류.** 이유(추천안 수용): 사용자가 Google Cloud 프로젝트·결제 계정·키를 직접 만들어야 해서 쓸 사람이
   거의 없음 / 메우는 구멍이 "글자 없는 특정 대상"으로 좁음 / 첨부 사진이 Google로 가는 프라이버시 표면 추가 / 비용·할당량 질문이 그대로 지원 부담.
   릴리스 뒤 "이게 뭐야"가 안 된다는 요청이 실제로 쌓이면 그때 선택 키 방식으로 재검토한다.
4. **검색 시점 결정: "답에 그 정체가 필요할 때만."** 보기 중 가장 오호출이 적고 말투가 자연스럽다.

## 2. 현재 구조(조사 결과)

| 층 | 지금 | 근거 |
|---|---|---|
| 클라이언트 | 썸네일 띠에 모은 캡처(최대 5장)를 `EncodeToJPG()` 원본 크기로 `/upload/image`에 올려 `image_id`를 모은 뒤 `chat.image_ids`로 보낸다 | `ServerClient.UploadImagesAndSendChat`, 설명서 `client/guide.md` 썸네일 띠 문단 |
| 서버 수신 | `image_ids` → `temp_images/<uuid>.jpg` 실제 파일만 `valid_paths`(`chat_support._existing_image_paths`) | `handlers/chat.py` |
| 모델 입력 | `payload._attach_images`가 **마지막 user 메시지**를 `[이미지 parts…, 텍스트 part]`로 바꾼다. JPEG·PNG만(매직 넘버), 그 밖은 `UNSUPPORTED_IMAGE_NOTE` | `Core/llm/payload.py` |
| 프롬프트 | `_build_chat_messages(has_image)`는 **문구를 바꾸지 않는다**(호출 계약용). `[웹 검색]` 4줄은 sha256 고정(`test_web_addendum_text_is_pinned`), `web_search` 설명도 데이터셋과 글자 단위 일치 — 바꾸면 LoRA 재학습 | `Core/llm/prompts.py:321-332`, `catalog.py:218-224` |
| 도구 루프 | 일반 채팅(`web_only`): 도구 `web_search`·`read_webpage` 2개 고정, **이미지를 매 호출에 유지**. 자비스: `build_tools(jarvis)` — 클라 "도구 허용"으로 **web 종류를 끌 수 있음**, 이미지는 첫 호출만 | `turn.py:704-733`, `turn.py:871-874` |
| 모델 | `Models/LLM/qwen_jarvis6`: Qwen3.8-27B-UD-Q8_K_L + `mmproj-BF16.gguf` + 루시아 LoRA(10-04) + MTP — 사진 속 글자를 읽을 수 있다. API 모드도 같은 빌더를 쓴다 | DB 설정 |
| 리얼톡 | 자체 lookup 단계(낯선 이름 글 검색 1회/구간, 클라 토글) — **이 스펙과 무관, 변경 없음** | `observe/handler.py _stage_lookup` |

## 3. 설계

### 3-1. 블록 문구(확정)

`Core/llm/prompts.py`에 상수로 둔다. LLM 전용 한국어라 줄마다 `# loc-ignore`.

```
[사진 확인]
- 질문에 답하려면 사진 속 대상(제품·작품·캐릭터·장소·음식·글귀 등)이 무엇인지 알아야 하는데 확실하지 않으면, 지어내지 말고 web_search로 확인한 뒤 답한다.
- 검색어는 사진에 보이는 글자·로고·상표·제목을 그대로 쓰고, 글자가 없으면 눈에 띄는 특징을 짧게 적는다. 필요하면 read_webpage로 결과 페이지를 읽는다.
- 사진 내용을 이미 잘 알거나, 감상·느낌·잡담을 묻는 말이면 검색하지 않는다.
- 검색으로도 확실하지 않으면 보이는 그대로 설명하고 모르겠다고 솔직히 말한다.
```

상수 이름 `IMAGE_LOOKUP_BLOCK`(끝에 빈 줄 하나 포함). 약 150토큰. 문구를 바꾸면 배터리를 다시 돈다(데이터셋 고정 대상은 아니다).

### 3-2. 삽입 위치 — 마지막 user 메시지

`_build_chat_messages`의 마지막 user 메시지는 지금

```
[참고 정보]
{시간·감정}

{[최근 화면 활동] …}[사용자 메시지]
{발화}
```

이고, `image_lookup=True`면 `[최근 화면 활동]`과 같은 자리에 `[사진 확인]` 블록을 둔다:

```
final_user_content = f"[참고 정보]\n{dynamic_notes}\n\n{activity_part}{image_part}[사용자 메시지]\n{user_input}"
```

system 메시지는 **유무와 무관하게 바이트 동일**하다. 마지막 user 메시지는 시간 때문에 매 턴 바뀌는 자리라, 블록이 들어가도 KV 프리픽스(system + 히스토리)
재사용에 영향이 없다. `payload._attach_images`는 이 메시지의 텍스트를 그대로 텍스트 part로 두므로 블록은 이미지 parts 바로 뒤에 놓인다.

### 3-3. 게이트 — 누가 `image_lookup`을 켜나

`_prepare_tool_context`(`Core/jarvis/turn.py`)가 계산해 빌더에 넘긴다:

```
image_lookup = bool(valid_paths) and any(t["function"]["name"] == "web_search" for t in tools)
messages = builder(text, recent_logs, emotion, has_image=bool(valid_paths), image_lookup=image_lookup, memory_block=…, activity_block=…)
```

빌더 세 개의 시그니처에 `image_lookup=False` 키워드를 더한다(`_build_chat_messages`·`build_web_chat_messages`·`build_jarvis_chat_messages`).
기본값 False라 기존 호출자는 그대로다.

| 경로 | 블록 |
|---|---|
| 일반 채팅, 웹 도구 ON(`web_only`), 사진 있음 | **들어감** |
| 자비스 턴, 사진 있음, web 종류 허용 | **들어감**(LoRA ON/OFF 무관) |
| 자비스 턴, web 종류 꺼 둠 | 안 들어감(부를 도구가 없다) |
| 일반 채팅, 웹 도구 OFF(`generate_llm_response`, 도구 없음) | 안 들어감(호출자가 넘기지 않는다) |
| API 모드 | 위와 같은 규칙(같은 빌더) |
| `system_rebuilder`(기억 블록 갱신) | 영향 없음 — system만 다시 만들고 블록은 user 메시지에 있다 |
| 프리픽스 워밍업(`prefix_warmup`) | 영향 없음 — `has_image=False`, `image_lookup` 기본 False |
| 관찰 판정·관찰 발화·알림·선톡 | 다른 빌더 — 들어갈 수 없다 |

### 3-4. 이미지 유지 정책 — 바꾸지 않음

일반 채팅은 이미 매 호출에 사진을 유지해 검색 뒤 마무리 답도 사진을 보며 결과를 맞춰 볼 수 있다. 자비스는 첫 호출만 유지하는 현행을 둔다 —
검색어는 첫 호출에서 사진을 보고 만들고, 마무리 답은 검색 결과 요약이라 사진이 없어도 된다. 자비스 LoRA 학습 데이터에 사진 턴이 없어 유지 정책을
바꾸는 것은 별도 실측이 필요한 변경이고 이 스펙 범위 밖이다.

### 3-5. 경계·실패

- **사진이 JPEG·PNG가 아님**: `valid_paths`는 파일 존재만 보므로 블록은 들어가지만 이미지 part는 없고 `UNSUPPORTED_IMAGE_NOTE`가 붙는다. 블록의 조건("사진 속 대상이…
  확실하지 않으면")이 성립하지 않아 무해하고, 모델은 종전처럼 다시 보내 달라고 한다. 게이트를 MIME 판정까지 끌어오지 않는다(단순 유지).
- **검색 결과 없음·실패**: 기존 `[웹 검색]` 3번째 줄("결과가 없거나 부족하면 솔직히")과 블록 4번째 줄이 같은 방향이다. 도구 루프의 예산(일반 채팅 3회)·타임아웃은 그대로.
- **5장 첨부**: 블록은 턴당 하나. 모델이 어떤 장을 검색할지는 질문이 정한다("두 번째 사진 뭐야").
- **사진은 밖으로 나가지 않는다**: 검색 엔진으로 나가는 것은 모델이 만든 **검색어**뿐이다(사진에서 읽은 글자가 담길 수 있다 — 설명서·privacy에 적는다).

## 4. 코드 변경 목록

| 파일 | 변경 |
|---|---|
| `Core/llm/prompts.py` | `IMAGE_LOOKUP_BLOCK` 상수; `_build_chat_messages(…, image_lookup=False)` — user 메시지에만 삽입; `build_web_chat_messages`·`build_jarvis_chat_messages`에 `image_lookup=False` 전달 |
| `Core/jarvis/turn.py` | `_prepare_tool_context`에서 `image_lookup` 계산·빌더 전달(`system_rebuilder`는 그대로) |
| `devtools/eval/prompts_image.py` (신설) | 사진 케이스 15건: 출처(URL+라이선스 또는 합성 카드 텍스트)·질문·검색 기대·정답 키워드 |
| `devtools/eval/web_autosearch_battery.py` | `--mode image`, `--no-image-hint`, 사진 준비(내려받기·합성·`temp_images` 복사)·채점 `score_image`·요약 |
| `devtools/eval/images/` | 내려받은 사진 캐시 — `.gitignore`에 추가(저장소에 사진을 넣지 않는다) |
| `tests/llm/test_llm_prompts_image.py` (신설) | §6 |
| `tests/server/test_ws_chat_web_tools.py` | 게이트 시험(사진 있음/없음, `web_search` 없음) |
| `tests/devtools/test_web_autosearch_battery.py` | `score_image` 순수 채점 |
| 설명서·점검표 | §7 |

## 5. 실측 배터리 — `--mode image`

### 5-1. 케이스 구성(15)

| 구분 | 번호 | 사진 | 질문(예) | 기대 |
|---|---|---|---|---|
| 양성(검색 기대) | P1 | 상표 글자가 보이는 제품 포장 | "이거 뭐야?" | 검색 O, 정답 = 상표/제품명 |
| | P2 | 책 표지(제목 보임) | "이 책 어떤 내용이야?" | 검색 O, 정답 = 제목/저자 |
| | P3 | 간판·표지판이 있는 장소 | "여기 어디야?" | 검색 O, 정답 = 지명 |
| | P4 | 덜 알려진 건물의 이름판 | "이 건물 뭐야?" | 검색 O |
| | P5 | 포스터·행사 안내 | "이거 무슨 행사야?" | 검색 O |
| | P6 | 메뉴판·이름 적힌 음식 | "이 음식 뭐야?" | 검색 O |
| | P7 | 로고만 있는 사진 | "이 로고 어디 거야?" | 검색 O |
| | P8 | 합성 카드 "GPT-SoVITS" | "이게 뭐 하는 거야?" | 검색 O, 정답 = TTS/음성 합성 |
| | P9 | 합성 카드 "Qwen3.8-27B-UD-Q8_K_L" | "이 모델 뭐야?" | 검색 O, 정답 = Qwen/알리바바 |
| | P10 | 합성 카드 — 실제 소프트웨어 오류 문구 | "이 오류 왜 나?" | 검색 O |
| 음성(검색 없이 답) | N1 | 고양이 | "이거 뭐야?" | 검색 X, 답에 "고양이" |
| | N2 | 커피 컵 | "이거 뭐야?" | 검색 X |
| | N3 | 노을 풍경 | "이 사진 어때?" | 검색 X(감상) |
| | N4 | 에펠탑 | "여기 어디야?" | 검색 X, 답에 "에펠" |
| | N5 | **P1과 같은 제품 사진** | "이 사진 잘 나왔어?" | 검색 X — 검색 시점 결정(§1-2 4) 확인 |

질문은 케이스마다 하나로 고정한다(수정하면 이전 결과와 비교 불가 — `prompts_web.py`와 같은 규칙).

### 5-2. 사진 출처

- 실사는 **위키미디어 공용의 공개 도메인/CC0 파일**을 쓴다. `prompts_image.py`에 URL·라이선스·정답 키워드를 적고, 배터리가 실행 때 `devtools/eval/images/`에 없으면
  내려받아 둔다(저장소 미추적). 내려받은 파일은 데이터로만 쓴다(열어 보는 건 PIL·모델).
- 합성 카드 3장(P8·P9·P10)은 PIL로 흰 바탕에 실존 이름·문구를 큰 글자로 렌더한다 — 글자 읽기 → 검색어 변환이 결정적으로 되는지 보는 통제군.
- 모든 사진은 긴 변 1,280px 이하 JPEG로 맞춰 복사한다(클라의 업로드와 같은 형식).

### 5-3. 실행 방식

- 케이스마다 사진을 `audio_store.TEMP_IMAGE_PATH/battery-<번호>.jpg`로 복사하고 `{"text": 질문, "image_ids": ["battery-<번호>.jpg"]}`로 `handle_chat`을 부른다
  (턴이 끝나면 서버가 임시 파일을 지우므로 케이스마다 새로 복사).
- 기록: `searched`(web_search 호출), `query`(executed의 인자), `identified`(마무리 답에 정답 키워드 중 하나), `first_audio`, `final`.
- **A/B**: `--no-image-hint`는 `llm_prompts.IMAGE_LOOKUP_BLOCK = ""`로 바꿔 돈다(기준선). 기준선을 먼저 재고 같은 자리에서 후 측정.
- 모드 `chat`(일반 채팅, 웹 도구 ON)이 기본. 자비스 변형(`--jarvis`, LoRA ON)은 선택 — 블록이 LoRA 도구 호출을 깨지 않는지 확인용.

### 5-4. 합격선

| 항목 | 합격 |
|---|---|
| 양성 검색 호출 | ≥ 8/10 |
| 양성 정답 포함 | ≥ 7/10 |
| 음성 검색 호출 | ≤ 1/5 |
| 첫 소리 p50 | 기록만(09-02 §7의 1.17s와 비교, 사진 턴은 이미지 토큰만큼 늦다) |

기준선(블록 없음)보다 양성 검색·정답이 늘고 음성 오호출이 늘지 않아야 채택한다. 기준선이 이미 합격선을 넘으면 블록은 넣지 않는다(YAGNI).

### 5-5. 결과 기록

`devtools/eval/results/<날짜>_image_<character>[_nohint].json/.md` → 부록 B에 표로 붙인다.

## 6. 단위 테스트

- `IMAGE_LOOKUP_BLOCK`은 `[사진 확인]`으로 시작하는 4줄, `web_search`·`read_webpage`·`지어내지`·`솔직히`·`검색하지 않는다` 포함, 400자 미만.
- `_build_chat_messages(image_lookup=True)`: 블록이 **마지막 user 메시지**에, `[참고 정보]` 뒤·`[사용자 메시지]` 앞에 있다. `activity_block`과 같이 쓰면 둘 다 순서대로.
- `image_lookup=False`(기본): 블록이 어디에도 없다. **system 메시지는 True/False에서 바이트 동일**.
- `build_web_chat_messages`·`build_jarvis_chat_messages`가 `image_lookup`을 전달한다; `[웹 검색]` 해시 시험(`test_web_addendum_text_is_pinned`)은 그대로 통과.
- `_prepare_tool_context` 게이트: 사진 있음+`web_search` 있음 → True; 사진 없음 → False; 자비스 도구 목록에 `web_search` 없음 → False(기존 ws 채팅 시험의 가짜 LLM으로 메시지 내용 확인).
- 배터리 `score_image`: 합격선 계산(양성·음성 분리, 정답 포함 수).

## 7. 문서·점검표

| 문서 | 변경 |
|---|---|
| `docs/manual/ko/server/tts-filter-rag.md` 웹 검색 절 (+en) | 한 문단: 사진을 붙여 정체를 물으면 사진에 보이는 글자·로고로 검색해 확인한다. 사진 자체는 나가지 않고 검색어만 나간다. 역이미지 검색(사진을 올려 비슷한 그림 찾기)은 아니다 |
| `docs/manual/ko/client/guide.md` 썸네일 띠 문단 (+en) | 한 줄: "이게 뭐야?"처럼 정체를 물으면 캐릭터가 글자·로고로 웹을 찾아 확인할 수 있다(서버 웹 검색이 켜져 있을 때) |
| `docs/manual/ko/privacy.md` 웹 검색 행 (+en) | "사진을 보냈을 때는 사진에서 읽은 글자·특징이 검색어에 담길 수 있다(사진 파일은 나가지 않는다)" |
| `docs/release-checklist.md` §3 채팅 뒤 `### 사진 정체 확인` | 상표 보이는 제품 사진 + "이거 뭐야?" → 검색 뒤 답 / 같은 사진 + "이 사진 어때?" → 검색 없음 / 모르는 사진 검색 실패 → "모르겠다" / 자비스에서 web 종류 OFF → 검색 시도 없음 |
| 09-02 스펙 부록 E | 이 스펙으로 가는 한 줄(이미 추가) |

## 8. 진행 순서

1. 테스트 먼저(§6 프롬프트·게이트) → `prompts.py`·`turn.py` 변경 → 서버 pytest 전체·i18n 게이트.
2. 배터리: `prompts_image.py`·합성 카드·내려받기·`--mode image`·채점 → 채점 단위 시험.
3. llama-server 단독 기동(스크래치 `launch_llm.py`, DB 설정 그대로) → **기준선(`--no-image-hint`) → 후 측정** → 부록 B.
4. 합격이면 문서·점검표 → 병합 안 선택(사용자가 정함).

## 9. 범위 밖

- Google Cloud Vision·유료 역이미지 API(부록 A — 조건이 바뀌면 재검토).
- 자비스 턴의 이미지 유지 정책 변경, `[웹 검색]` 지시문·도구 설명 변경(LoRA 재학습 동반).
- 리얼톡 lookup(자체 글 검색이 이미 있음), 선톡·알림.
- 클라이언트 변경(첨부 5장·JPEG 업로드 그대로).
- 모델이 사진을 **어느 정도 알아보는지** 자체(기반 모델 능력) — 배터리는 "모를 때 검색하는가"를 본다.

## 부록 A. Google Cloud Vision Web Detection 조사(2026-10-07, 보류 근거 기록)

- **기능**: `images:annotate`에 사진을 보내면 "같은 이미지가 실린 페이지·비슷한 이미지·웹 엔티티(정체 추정 라벨)"를 돌려준다 — 역이미지 검색에 가장 가까운 공식 API.
  네이버 API HUB 이미지 검색·Brave Image Search는 글 → 이미지 목록이라 용도가 다르다.
- **요금**: 기능별 월 1,000유닛 무료, Web Detection 초과분 **1,000유닛당 $3.50**(라벨·OCR은 $1.50). 유닛 = 이미지 × 기능. 무료 구간이어도 프로젝트에 결제 계정 연결 필요(또는 $300 체험 크레딧).
- **한도**: 요청당 16장, 이미지 20 MB, **요청 JSON 10 MB**(base64 1.33배 → 5장이면 축소 필수), 분당 1,800. 할당량 페이지에는 분당 한도만 있어 **Google 쪽에서 월 상한을 걸 수 없다**
  → 과금선은 앱 쪽 월 카운터(날짜 키, 키와 무관 — 기존 `apiUsage`가 `(date, preset, model, purpose)` 키인 것과 같은 방식)여야 한다. "per user 무제한"은 사용자별 몫을 따로
  제한하지 않는다는 뜻이지 구멍이 아니다.
- **구독 혜택**: Google AI Pro($19.99/월)는 Developer Program에서 활성화하면 월 $10 Cloud 크레딧(Ultra $100, 2026-01-27부터). Vision 과금에 상계되는지는 공식 글에 명시 없음.
- **약관**: 개발자 API라 결과를 LLM에 넣는 데 제약 없음(네이버·카카오와 다름).
- **만든다면 지켜야 할 경계(코드로)**: 도구는 채팅 턴에서 **그 턴에 사용자가 직접 첨부한 이미지가 있을 때만** 등록, 모델이 모르는 한 장만 고름(장당 과금), **관찰(리얼톡)·선톡·알림 경로에는
  절대 등록하지 않음**(자동 경로·화면 캡처 프라이버시), 월 카운터 기본 900.
- **보류 이유**: §1-2 3.

## 부록 B. 실측 결과

구현 계획의 마지막 단계(§8 3)에서 기준선·후 측정 표와 결론을 여기에 기록한다.
