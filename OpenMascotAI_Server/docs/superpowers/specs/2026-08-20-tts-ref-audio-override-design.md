# TTS 감정별 참조 음성(원샷) 사용자 지정 — 설계

작성일: 2026-08-20
대상: OpenMascotAI_Server (관리 서버 · 웹 UI · tts_client)

## 1. 배경과 목표

TTS(GPT-SoVITS ONNX)는 학습 모델이 아니라 **참조 음성 한 개를 프롬프트로 주는 원샷
방식**이다. 현재 감정 5종(neutral/happy/sad/angry/surprise)의 참조 음성은
`Core/tts_client.py`의 `REF_AUDIO_MAP`에 `.wav 경로 + 그 음성의 대사(prompt_text) +
대사 언어(prompt_lang)` 세트로 **하드코딩**되어 있다.

목표: 관리 서버 웹 UI(TTS/필터/RAG 탭)에서 감정별 참조 음성을 사용자가 바꿀 수 있게
하고, 행마다 **기본값으로 되돌리는 버튼**을 둔다. 다른 사용자가 원하는 목소리로
동작하도록 범용화하는 것이 취지다.

원샷은 .wav만으로는 부족하다 — `api_v2.py`가 `prompt_lang`을 필수로 요구하고
(`check_params`), 대사(`prompt_text`)가 비면 품질이 크게 떨어진다. 그래서 UI는
**경로·대사·언어 3종**을 함께 입력받는다.

확인 수단은 **서버측 검증만** 둔다(미리듣기 버튼 없음).

## 2. 저장 방식 결정

`serverSettings`에 JSON 컬럼 1개(`tts_ref_audio TEXT DEFAULT '{}'`)를 추가한다.
`gpu_devices`가 JSON 문자열로 저장되는 선례를 따른다.

- 저장 내용은 **덮어쓴 감정만**: `{"happy": {"path": "...", "text": "...", "lang": "ja"}}`
- 없는 키 = 기본값(코드 상수). 되돌리기 = 키 삭제.
- 검토한 대안: 컬럼 15개(매핑표·저장 튜플·스냅샷 각 15줄, 감정 추가 시 재변경),
  별도 JSON 파일(설정 단일 출처=DB 원칙 위배, 설정 초기화 버튼이 못 건드림) — 둘 다 기각.

## 3. 서버 설계

### 3.1 `Core/tts_client.py`

- `REF_AUDIO_MAP` → `DEFAULT_REF_AUDIO`로 개명(내용 동일, 기본값의 진본).
  `REF_AUDIO_MAP` 이름은 하위 호환 별칭으로 남긴다.
- `EMOTION_KEYS = ("neutral", "happy", "sad", "angry", "surprise")`,
  `PROMPT_LANGS = ("ko", "ja", "en", "zh")` 공개 상수.
- 새 함수 `resolve_ref_audio(emotion_key: str) -> dict`:
  반환 `{"path": 절대경로, "text", "lang", "is_default": bool}`.
  우선순위:
  1. `server_config.TTS.REF_AUDIO_OVERRIDES[emotion_key]`가 있고 `path` 파일이 존재 → 그것
     (`is_default=False`).
  2. 아니면 같은 감정의 기본값(파일 존재 시).
  3. 그것도 없으면 neutral 기본값.
  덮어쓴 파일이 사라져 2·3으로 떨어지면 경고 로그 1줄 — (감정, 경로)당 1회만 출력(발화마다 반복 금지).
- `text_to_speech()`는 감정 키 정규화(기존 한글→영어 보정 유지) 후
  `resolve_ref_audio()` 결과만 페이로드에 넣는다. 페이로드 키 집합은 변하지 않는다.

### 3.2 설정 계층

- `server_config.TTS.REF_AUDIO_OVERRIDES: dict = {}`.
- `_apply`: `TTS_REF_AUDIO_OVERRIDES` 키를 dict 또는 JSON 문자열로 받는다. 빈 문자열·
  깨진 JSON·dict가 아닌 값은 `{}` (GPU_DEVICES와 같은 방어). 값은 감정 키 화이트리스트로
  거르고 각 항목은 `path/text/lang` 문자열만 남긴다.
- `snapshot`: `"TTS_REF_AUDIO_OVERRIDES": TTS.REF_AUDIO_OVERRIDES` (dict 그대로).
  라운드트립 계약(`_apply(snapshot())` 불변) 유지.
- `DB_TO_APPLY["tts_ref_audio"] = "TTS_REF_AUDIO_OVERRIDES"`.
- `sql_schema`: `serverSettings.tts_ref_audio TEXT DEFAULT '{}'` — 기존 `ensure_schema`의
  누락 컬럼 ALTER 자동 추가로 이관된다.
- `sql_settings.SAVE_COLUMNS`에 `"tts_ref_audio"` 추가, 값은 `json.dumps(..., ensure_ascii=False)`.
- `fetch_tts_settings`는 건드리지 않는다(메인 서버는 `server_config` 전역을 읽는다).

### 3.3 검증 — `Core/manager/config_service.validate_ref_audio(overrides) -> (errors, warnings)`

`PUT /api/config`가 `TTS_REF_AUDIO_OVERRIDES`를 받으면 `_apply` 전에 검증한다. dict 외에
DB 저장 형태(JSON 문자열)도 `_apply`와 같이 해석한다(깨진 JSON은 거부).

거부(→ 400, 본문 `{"detail": "..."}`에 어느 감정이 왜인지 한국어 메시지, DB 미저장):
- 감정 키가 화이트리스트 밖
- `lang`이 `PROMPT_LANGS` 밖
- `path`가 비었거나 파일이 없음
- 확장자가 `.wav`가 아니거나 헤더를 읽지 못함 — 길이는 `soundfile`(있으면, float/확장 포맷도 읽음)로
  재고, `soundfile` import가 실패하면(미설치 또는 libsndfile 부재 `OSError`) 표준 `wave`로 폴백.
  `wave`만 있는 환경에서는 32-bit float WAV가 거부되므로 메시지·UI 힌트에 "PCM 권장"을 적는다.

경고(저장은 함, 응답 `warnings: [str]`):
- 길이가 3초 미만 또는 10초 초과(GPT-SoVITS 권장 범위 밖)
- `text`가 비어 있음(품질 저하 안내)

`PUT` 응답: `{"ok", "restarted", "db_saved", "warnings": [...]}` — 기존 키 유지, `warnings` 추가.

### 3.4 새 API — `GET /api/tts/ref-audio/defaults`

`{"emotions": [{"key", "label", "path", "text", "lang"}, ...]}` 5개를 순서대로 반환.
`label`은 한국어(보통/기쁨/슬픔/분노/당황). UI가 "기본" 상태를 그릴 때 하드코딩하지 않기 위함.
`path`는 절대 경로. 함께 `"langs": ["ko", "ja", "en", "zh"]`(대사 언어 화이트리스트)를 돌려줘 UI 드롭다운이 서버 상수를 따른다.

## 4. 웹 UI — `Ui/web/js/tabs/ttsfilter.js`

TTS 카드 안, 언어 설정 아래에 `감정별 참조 음성` fieldset(`id="tf-ref-group"`) 추가.
이 그룹은 **TTS 모드와 무관하게 항상 활성**이다 — 저장(PUT)이 깨진 경로를 400으로 막으므로,
TTS가 꺼진 상태에서도 [기본값]으로 행을 되돌릴 수 있어야 한다(리뷰 2026-08-20; 처음 설계의
"언어 그룹과 같은 규칙으로 비활성"은 이 이유로 철회).

감정당 한 줄(순서: neutral→surprise):

```
[보통]  [파일명 (title=전체 경로)] [찾기]  [대사 입력칸]  [언어 ▾]  [기본값]   (경고 텍스트)
```

- 기본 상태: 파일명·대사·언어에 기본값이 채워지고 `.muted`, "기본" 뱃지, `기본값` 버튼 비활성.
- 사용자가 `찾기`(`pickFile({exts: [".wav"]})`)로 파일을 고르거나 대사/언어를 바꾸면 그 행이
  "사용자 지정"(`row.dataset.custom = "1"`)이 되고 `기본값` 버튼 활성.
- `기본값` 클릭 → 행을 기본 표시로 되돌림(경로 = 기본 경로, 대사·언어 = 기본값, custom 해제).
- fieldset 우상단 `전부 기본값` 버튼 1개 — 5행 전부 되돌림.
- 언어 드롭다운 항목: `ko / ja / en / zh`.
- 기본값 정보는 `init` 시 `GET /api/tts/ref-audio/defaults`로 1회 받는다(실패 시 행은
  그리되 기본값 칸은 비우고 각 행 옆에 "기본값을 불러오지 못했습니다" + System 로그).
- `collectConfig`: custom 행만 `TTS_REF_AUDIO_OVERRIDES = {key: {path, text, lang}}`로 보낸다.
  custom 행이 없으면 `{}`를 보낸다(=전부 삭제).
- `applyConfig`: `TTS_REF_AUDIO_OVERRIDES` 키가 있을 때만 반영(기존 "키 있을 때만" 규칙).
  dict에 있는 감정은 custom으로, 없는 감정은 기본으로 그린다.
- 저장 응답의 `warnings`는 모니터링 탭 System 로그(`appendLog`)와 해당 행 옆 경고 텍스트에
  표시한다. 400 거부는 System 로그(`api.js`가 `detail`을 메시지에 붙임)에 남기고, 같은
  "참조 음성[감정키]: 사유" 조각을 행 옆에도 표시한다(여러 사유는 " / "로 이어져 오므로 쪼갠다).
- `main.js`의 저장 흐름은 성공 시 `onSaved(result)`, 실패 시 `onSaved({ok:false, warnings:[],
  error})`를 탭 모듈에 전달한다.

### 부수 수정

TTS 언어 드롭다운의 `"cn"`은 ONNX 프론트엔드 `SUPPORTED_LANGUAGES`에 없어(`zh`가 맞음)
고르면 `/tts`가 400을 낸다. `LANGUAGES`를 `["auto", "ko", "ja", "zh", "en"]`로 고친다.
기존 DB에 `"cn"`이 저장되어 있으면 `setSelect`가 목록에 없는 값을 무시해 화면 기본값으로
보이고, 다음 저장 때 올바른 값으로 덮인다 — 별도 이관은 두지 않는다.

## 5. 테스트

pytest, 기존 스타일(`tests/test_tts_client.py`, `test_server_config.py`, `test_sql_*`).

- `resolve_ref_audio`: 덮어쓰기 우선 / 덮어쓴 파일 없으면 같은 감정 기본 / 기본도 없으면
  neutral / 알 수 없는 감정 → neutral.
- `text_to_speech` 페이로드: 덮어쓰기가 `ref_audio_path/prompt_text/prompt_lang`에 반영.
  기존 페이로드 키 집합 테스트 유지.
- `_apply`/`snapshot` 라운드트립; JSON 문자열·깨진 JSON·비dict·미지 감정 키·lang 누락 방어.
- 스키마 컬럼 추가, `SAVE_COLUMNS`↔`DB_TO_APPLY` 대조(기존 가드 테스트가 자동 커버),
  저장 시 JSON 문자열.
- `validate_ref_audio`: 없는 파일·비WAV·잘못된 lang·미지 감정 거부; 2초/15초·빈 대사 경고;
  정상 5초 WAV 통과. (임시 WAV는 `wave` 모듈로 생성)
- `PUT /api/config`: 거부 시 400·DB 미저장·전역 불변; 경고 시 저장 + `warnings`;
  `GET /api/tts/ref-audio/defaults` 형식.
- `LANGUAGES`에 `cn`이 없고 `zh`가 있는지(JS 정적 검사 — 기존 UI 정적 테스트가 있으면
  그 스타일, 없으면 파일 텍스트 검사).

## 6. 범위 밖

- 미리듣기/합성 테스트 버튼.
- 참조 음성 파일을 프로젝트 안으로 복사하는 기능(LLM 모델 경로처럼 절대 경로 참조).
- GptSoVits.zip 재패키징(기본 참조 음성 5개는 변하지 않는다).
