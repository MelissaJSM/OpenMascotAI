# 캐릭터 컨셉 자동 생성 + 유저 프로필 서버 이관 — 설계

날짜: 2026-08-27
상태: 사용자 구두 승인 완료(대화), 스펙 리뷰 대기

## 1. 배경과 목표

- 사용자가 캐릭터 컨셉(페르소나 시스템 프롬프트)을 직접 쓰기 어렵다.
  특히 `{characterName}`/`{userName}` 변수를 매번 넣는 것이 큰 장벽이다.
- 피드백 기능 제거(2026-08-27)로 웹 UI 캐릭터 탭에 빈 자리가 생겼다.
- 목표:
  1. 캐릭터의 특성을 항목별 입력칸으로 받고, 로컬 LLM으로 컨셉을 **자동 생성**한다.
  2. 유저 프로필(이름·성별·생일)을 클라이언트에서 **서버로 이관**해 매 요청
     페이로드 전송을 없앤다.
  3. `{characterName}`/`{userName}` **변수 체계를 완전 폐기**한다 — 두 이름이
     서버에 있으므로 생성문에 실명을 그대로 박는다.

## 2. 결정 사항 (대화에서 확정)

| 결정 | 내용 |
|---|---|
| 생성 방식 | 로컬 LLM 전용. **서버(Supervisor) 정지 상태에서만** 임시 llama-server를 띄워 1회 생성 후 종료 |
| LoRA | 생성 시 **LoRA 미적용(순정 모델)** — 페르소나 오염 방지 |
| 유저 프로필 | 서버 serverSettings로 이관, 기존 값은 **재입력**(이관 코드 없음) |
| 클라이언트 | 사용자 정보 입력 UI(이름·성별·생년월일)와 페이로드 필드 **완전 제거** |
| 변수 | 컨셉·검색 지시어 소비부에서 `.format()` 제거 — 치환 없이 순수 텍스트 사용. 변수가 남은 구 컨셉은 재생성으로 해소 |
| 생성 결과 | 컨셉 textarea에 채우기만 하고 자동 저장하지 않음 — 사용자 검토 후 기존 저장 흐름으로 확정 |

## 3. 서버 설계

### 3.1 스키마 (Core/db/sql_schema.py)

serverSettings에 추가:

- `user_name TEXT DEFAULT ''` — 유저 이름
- `user_gender TEXT DEFAULT ''` — 유저 성별(자유 문자열, 웹 UI는 드롭다운)
- `user_birth TEXT DEFAULT ''` — 유저 생년월일(yyyy-MM-dd)
- `character_profile TEXT DEFAULT '{}'` — 캐릭터 생성 재료(JSON 객체 문자열,
  `tts_ref_audio` 선례). 키: 아래 3.2 필드.

`ensure_schema`가 기존 DB에 자동 보강(ADD COLUMN). server_config의
DB_TO_APPLY/SAVE_COLUMNS/스냅샷에 왕복 매핑 추가(기존 드리프트 가드 테스트가 강제).

### 3.2 캐릭터 생성 재료 필드 (character_profile JSON)

전부 선택 입력, 빈 값은 생성 프롬프트에서 생략:

`gender`(성별) · `birth`(생년월일) · `traits`(성격/특성 — 핵심 자유 서술) ·
`speech`(말투) · `relation`(유저와의 관계·호칭) · `job`(직업/배경) ·
`likes`(좋아하는 것) · `dislikes`(싫어하는 것) · `taboo`(금지사항) ·
`first_person`(1인칭)

캐릭터 이름은 기존 `character_name` 컬럼을 그대로 쓴다.

### 3.3 프롬프트 조립 변경 (Core/ai/llm_prompts.py 등)

- `LLM_USER_NAME`을 페이로드가 아니라 설정(`user_name`)에서 읽는다.
  chat/observe/notification 핸들러의 `LLM_USER_NAME = payload...` 갱신 제거.
- 인적 정보 블록(이름·생일·성별)은 설정값으로 조립. 빈 값이면 해당 줄 생략.
- `LLM_CHAT_FORMAT`(컨셉)·`LLM_RAG_SEARCH_FORMAT`(검색 지시어)의
  `.format(userName=…, characterName=…)` 호출 전부 제거 — 텍스트 그대로 사용.
  (부수 효과: 사용자가 `{ }`를 써도 KeyError로 터지지 않는다.)
- 구버전 클라이언트가 보내는 `user_name`/`user_birth_date`/`user_gender`
  페이로드 필드는 서버가 조용히 무시한다(호환 안전).

### 3.4 컨셉 생성 실행 (매니저)

- **게이트**: Supervisor 정지 상태에서만 생성 허용. 생성 중 시작버튼 잠금,
  구동 중 생성버튼 비활성(상호배타 — asyncio 락 + 상태 검사).
- **실행 흐름**:
  1. `POST /api/character/generate` — 웹 UI가 **현재 폼 값**(user_* ·
     캐릭터 이름 · 3.2 필드)을 요청 본문에 실어 보내고, 서버는 저장값이 아니라
     그 값으로 생성한다(미저장 편집값도 반영, 저장 여부와 무관). 빈 필드는
     저장된 설정값으로 폴백한다(`or` 폴백).
  2. llama-server를 임시 기동: 기존 `server_args` 조립 재사용, 단
     **LoRA 제외 · MTP/멀티모달 옵션 제외 · swa_full=False**. 슬롯 수는 공용
     빌더의 `-np 2`를 그대로 두고 `n_ctx=llm_total_context(4096)`으로 슬롯당
     4096을 보정한다. GPU 구성(GPU_LAYERS·GGML_VK_VISIBLE_DEVICES)은 재사용하되
     tensor_split은 쓰지 않는다. 임시 인스턴스에는 1회용 무작위
     `--api-key`(secrets.token_hex(32))를 부여하고 completion 요청이 Bearer로 동봉한다.
  3. 시스템 프롬프트: "다음 정보로 한국어 캐릭터 페르소나 시스템 프롬프트를
     작성하라. 캐릭터 이름과 유저 이름은 실명으로 쓰고, 변수/플레이스홀더를
     쓰지 마라." + 유저 메시지: 필드 정리본.
  4. **같은 임시 기동 안에서 completion 2회**(2026-08-27 B안 확정): ① 컨셉 생성
     → ② 방금 생성된 컨셉을 컨텍스트로 검색 지시어(COMMAND_SEARCH — 웹 검색
     결과를 캐릭터 말투로 대화에 활용하는 지시문)를 이어서 생성. 모델 로드는
     1회, 각 completion에 개별 타임아웃. 파싱 불필요(호출 분리).
  5. llama-server 종료(정리 보장 — finally). 결과 `{concept, search}`를 응답으로
     반환. 웹 UI가 컨셉·검색 지시어 textarea를 각각 채운다(저장 안 함).
     진행 스테이지: loading → generating → generating_search → done/error.
- **상수(구현 확정)**: temperature 0.7 · top_k 40 · top_p 0.9 · min_p 0.05 ·
  repetition 1.05, max_tokens 1024, 로드 타임아웃 300초 · 생성 타임아웃 180초.
- **진행 표시**: 기존 매니저 이벤트 버스(/ws 상태 스트림)로
  "모델 로드 중 → 생성 중 → 완료/실패" 단계 전파.
  불변식: "loading" 발행 이후의 모든 이탈(스폰 실패·취소 포함)은 터미널
  스테이지(done/error)를 남긴다. concept_gen 이벤트는 재생 버퍼에 넣지 않는다.
- **실패 처리**: 모델 미설정(LOCATION/LOCATION_MODEL 빈 값)·기동 실패·
  타임아웃(로드 대기 + 생성 시간 상한) → 에러 메시지 반환, 임시 프로세스
  종료 보장. 실패해도 Supervisor 상태는 건드리지 않는다.

### 3.5 웹 UI (Ui/web/js/tabs/character.js)

캐릭터 탭 재구성(위→아래):

1. **사용자 정보 카드** — 이름 input · 성별 드롭다운 · 생일 date input.
   안내 문구("클라이언트에서 이관됨 — 여기서 입력")는 항상 표시.
2. **캐릭터 정보 카드** — 이름(기존) + 3.2 필드 입력칸.
3. **[컨셉 생성] 버튼** — 게이트 상태에 따라 활성/비활성. 비활성 사유·진행
   상태는 툴팁 대신 버튼 옆 상태 텍스트로 표시.
4. **캐릭터 컨셉 textarea** (기존 — 생성 결과가 여기 채워지고 수동 편집 가능)
5. **검색 지시어 textarea** (기존 유지)

VARS_HINT(참조 변수 안내 문구)는 변수 폐기에 따라 삭제.

## 4. 클라이언트 정리 (OpenMascotAI_Client)

제거 대상(피드백 제거와 같은 성격의 정리):

- 기타 탭: 사용자 이름 입력(InputEnum.UserName=13 → 결번), 성별 드롭다운
  (DropDownEnum.UserGender=14 → 결번), 생년월일 년/월/일 드롭다운
  (`BirthDateField` 위젯·`BirthDateModel`·관련 베이커/부트스트랩 배선·씬 행).
- `AppSettings.profile`의 `userName`/`birthDate`/`gender` 필드 +
  LegacyMigration의 해당 항목 + SettingsBindingInstaller/SaveController 배선.
- `ChatPayload`의 `user_birth_date`/`user_gender`/`user_name`,
  Observe/Notification 페이로드의 `user_name`, 전송부.
- 로그창 사용자 행은 이름을 표시하지 않는 구조(카톡 관례)로 파악됨 —
  구현 시 실코드 확인 후 `profile.userName` 참조를 제거("사용자" 고정 등).
- 씬 수정은 피드백 제거와 동일하게 일회성 에디터 도구 + 배치 모드로 수행.

## 5. 테스트·검증

- 서버 pytest:
  - 스키마 보강·설정 왕복(user_*·character_profile) — 기존 드리프트 가드 확장
  - 프롬프트 조립: 설정 기반 인적 정보 블록, format 제거 후 `{ }` 무해성
  - 생성 라우트: llama-server를 mock — 게이트(구동 중 거부)·성공·실패·정리
- 클라이언트: 배치 컴파일 `error CS` 0 + EditMode 통과(기준선 유지) + 배치 빌드
- PlayMode/실측 수동: 웹 UI에서 실제 생성 1회(모델 로드~완료), 채팅에서
  새 컨셉·유저 정보 반영 확인 — 사용자 협조 필요

## 6. 비범위 (하지 않는 것)

- 서버 구동 중 LoRA scale 0 호출로 생성하는 경로(향후 확장 여지로만 남김)
- 코드 템플릿 기반 생성 폴백
- 기존 클라이언트 저장값의 자동 이관
- 컨셉 다국어 지원(한국어 고정)
