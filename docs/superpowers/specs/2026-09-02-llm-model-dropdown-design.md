# LLM 모델 선택 드롭다운화 + LoRA 다운로드 등록부 — 설계

작성 2026-09-02. 대상: `OpenMascotAI_Server`(관리 UI LLM 탭·라이브러리 탭·관리 API·등록부).

> 구현 완료 2026-09-02 — 계획 `docs/superpowers/plans/2026-09-02-llm-model-dropdown.md`(브랜치 `feature/llm-model-dropdown`). 리뷰에서 추가된 것: 순정=1이던 DB의 LoRA 경로 비움 이관, 모델 다운로드 취소 시 LoRA 파일 보존, 폴더명 glob 메타문자 대응, 드롭다운 경로 표기 정규화·재조회 시 선택 유지.

## 0. 요약

LLM 탭의 "폴더 찾기 → 자동 선택 → mmproj/LoRA/MTP 각각 찾기/해제" 흐름을 없애고,
`Models/LLM/` 하위 폴더를 드롭다운으로 골라 코어·mmproj·MTP를 자동 배정한다.
LoRA는 선택한 모델 폴더 안의 `*lora*.gguf`를 두 번째 드롭다운으로 고른다("(없음)" = 순정).
라이브러리 탭에 "LoRA" 하위 탭을 신설해 캐릭터(루시아·히요리) × Gemma4 5사이즈 = 10항목을
`hf_files` 방식으로 받되, 저장 위치는 해당 모델 폴더다. 파일명 규칙은
`{캐릭터}-{모델키 소문자}.lora.gguf`이며 UI 툴팁이 이 규칙을 안내한다.

사용자 결정(2026-09-02 대화):
- `Models/LLM/` 하위 폴더만 나열한다(A안). 외부 모델은 폴더를 옮기거나 정션으로 넣는다.
- LoRA 다운로드 등록부까지 이번 범위(B안). 순정 모드 라디오는 LoRA "(없음)"으로 흡수.
- LoRA HF 리포는 캐릭터당 1개, 안에 사이즈별 파일(A안). 파일명 규칙을 툴팁으로 안내한다.

## 1. 현재 구조(조사 결과)

- `Ui/web/js/tabs/llm.js` "모델 지정" 카드: 폴더·코어 파일 읽기전용 입력 + `찾기`/`자동 선택`,
  mmproj·LoRA·MTP 행마다 읽기전용 입력 + `찾기`/`해제`, 라디오 순정 모드·MTP 사용·SWA.
  `찾기`는 `filepicker.js`(`GET /api/browse`), `자동 선택`은 `POST /api/models/autoselect`.
- `Core/LlamaCpp/autoselect.resolve_model_folder(folder)`: 폴더 안 `*.gguf`를 파일명 규칙
  (mmproj → mtp → lora → 나머지 = 코어)으로 배정. 코어는 후보 정렬 첫 번째.
- 기동 검증 `Core/LlamaCpp/server_args.resolve_model_files(model_dir, mmproj_override, lora_path, stock_mode, mtp_path)`:
  mmproj는 지정값 우선·없으면 폴더 자동 탐색(필수), LoRA/MTP는 지정 시 존재 검사. 감독자
  `supervisor_launch._resolve_llm_models`가 호출. `concept_gen._spawn_llama`는 `stock_mode=True` 고정.
- 다운로드: `HfRepoJob`은 `Gemma`/`Phi4` 키를 `Models/LLM/<키>/`에 저장. `HfFilesJob`(Asr)은
  지정 파일만 받고 `installed()`(파일 전부 존재)로 설치 판정. 등록부 `build_default_registry()`의
  Gemma4 QAT 5종은 리포 ID가 전부 빈 문자열(미업로드) — 클릭 시 안내만 표시.
- 설정: `LLM.LOCATION`(폴더)·`LOCATION_MODEL`(코어 파일명)·`MMPROJ_PATH`·`LORA_PATH`·`MTP_PATH`
  (절대경로)·`MTP_ENABLED`·`STOCK_MODE`·`SWA_FULL`. DB 컬럼 `llm_location`·`llm_model_file`·
  `llm_mmproj_path`·`llm_lora_path`·`llm_mtp_path`·`llm_mtp_enabled`·`llm_stock_mode`·`llm_swa_full`.
- `STOCK_MODE` 사용처: `supervisor_launch`(LoRA 제외), `llm_handler._configured_lora_ids`(폴백),
  `sql_settings`·`sql_schema`·`server_config`.
- 현재 개발 환경의 모델은 `Models/LLM/` 밖(`…/GitHub/qwen_jarvis3`)에 있다 — 사용자가 정리해 넣기로 함.

## 2. 서버: 모델 목록 API

### 2-1. `GET /api/models/llm`

`Core/manager/routes/system.py`에 추가(`/api/models/autoselect`는 삭제). 응답:

```json
{
  "root": "C:/.../Models/LLM",
  "models": [
    {"id": "Gemma4_31b", "folder": "C:/.../Models/LLM/Gemma4_31b",
     "model_file": "gemma-4-31b-it-qat-q4_0.gguf",
     "mmproj": "C:/.../mmproj-....gguf", "mtp": null,
     "loras": [{"name": "lucia-gemma4_31b.lora.gguf", "path": "C:/.../lucia-gemma4_31b.lora.gguf"}],
     "status": "ok", "problem": ""},
    {"id": "Broken", "folder": "...", "model_file": null, "mmproj": null, "mtp": null,
     "loras": [], "status": "invalid", "problem": "코어 GGUF 없음"}
  ],
  "external": null
}
```

- 나열 대상: `server_config.DOWNLOAD_DIR/LLM` 바로 아래 디렉터리(정션 포함, 숨김·`.`시작 제외),
  이름 오름차순. 루트가 없으면 `models: []`(오류 아님).
- 폴더마다 `autoselect.resolve_model_folder`를 돌리고, `loras`는 폴더 안 `*.gguf` 중
  `_is_lora_name`이고 `_is_mtp_name`이 아닌 파일 전부(정렬). `resolve_model_folder`의 `lora`
  (첫 번째)는 이 목록의 첫 항목과 같다.
- `status`: 코어 없음 → `invalid`/"코어 GGUF 없음"; mmproj 없음 → `invalid`/"mmproj GGUF 없음";
  둘 다 있으면 `ok`. `invalid` 항목도 목록에 넣되 UI가 선택 불가로 표시한다(사용자가 왜 안
  보이는지 알 수 있어야 한다).
- `external`: 현재 `server_config.LLM.LOCATION`이 비어 있지 않고 `root` 하위가 아니면
  같은 형태의 항목 하나(`id`는 `"(외부)"` + 폴더명, `folder`는 그 경로, 나머지는 같은 규칙으로 스캔).
  하위 판정은 `os.path.normcase(os.path.realpath(...))` 접두 비교. 그 외에는 `null`.
- 순수 스캔 함수는 `Core/LlamaCpp/autoselect.py`에 `list_model_folders(root) -> list[dict]`와
  `describe_model_folder(folder) -> dict`로 두고, 라우트는 외부 항목 판정만 담당한다
  (`Core→Ui` 역방향 의존 금지 원칙 유지).

### 2-2. 저장 경로

UI가 목록 응답의 절대경로를 그대로 `PUT /api/config`로 보낸다 — `LOCATION`=folder,
`LOCATION_MODEL`=model_file, `MMPROJ_PATH`=mmproj, `MTP_PATH`=mtp 또는 "", `LORA_PATH`=선택
LoRA 경로 또는 "". `resolve_model_files`·감독자·`build_server_args`는 변경 없음.

## 3. 설정·DB

- `LLM.STOCK_MODE`·DB `llm_stock_mode` 제거. `sql_schema.REMOVED_COLUMNS["serverSettings"]`에
  `"llm_stock_mode"` 추가(기존 DB에서 DROP), `SAVE_COLUMNS`·`DB_TO_APPLY`·`_apply`·`snapshot`에서 삭제.
  `_apply`는 구버전 스냅샷의 `STOCK_MODE` 키를 무시한다(`test_filter_model_paths_are_fixed`와 같은 방식).
- 순정 = `LORA_PATH == ""`. `supervisor_launch._resolve_llm_models`는 `stock_mode=False` 고정으로
  `resolve_model_files`를 부르고 "순정모드" 로그는 `LORA_PATH`가 비었을 때 "LoRA 없이(순정) 구동"으로 바꾼다.
  `llm_handler._configured_lora_ids`는 `LORA_PATH`만 본다. `concept_gen`은 지금처럼 `stock_mode=True`
  (컨셉 생성은 항상 순정 — 기존 스펙 유지). `resolve_model_files`의 시그니처는 그대로 둔다.
- `MTP_ENABLED`는 유지. 목록에 MTP 파일이 없는 폴더를 고르면 UI가 `MTP_ENABLED=false`·`MTP_PATH=""`로 보낸다.
- 기존 사용자의 DB 값(외부 경로)은 그대로 남는다 — §2-1 `external` 항목으로 표시되고 기동은 종전과 같다.

## 4. LLM 탭 UI (`Ui/web/js/tabs/llm.js`)

"모델 지정" 카드:

```
모델   [드롭다운: Gemma4_31b ▾]   [새로고침]
       코어: gemma-4-31b-it-qat-q4_0.gguf · mmproj ✓ · MTP 없음
LoRA   [드롭다운: (없음) ▾]                        ← title 툴팁: 파일명 규칙
MTP 사용  (네)(아니오)   ← MTP 파일 없으면 비활성 + 아니오
SWA 전체 캐시  (네)(아니오)   ← 그대로
```

- 드롭다운 항목 텍스트: 폴더명, `invalid`면 `"폴더명 (코어 GGUF 없음)"`으로 `disabled`. `external`
  항목은 맨 위에 `"(외부) 폴더명"`. 목록이 비면 `"(Models/LLM 에 모델 폴더가 없습니다 — 라이브러리 탭에서 다운로드)"` 1항목·비활성.
- 요약 줄은 선택 항목의 `model_file`·`mmproj`·`mtp` 유무로 그린다(경로는 노출하지 않는다 — 폴더 안이므로).
- LoRA 드롭다운: `"(없음)"` + 선택 폴더의 `loras[].name`. 모델을 바꾸면 목록을 다시 채우고, 이전에
  저장된 `LORA_PATH`가 새 목록에 있으면 유지, 없으면 "(없음)". `title`:
  `"모델 폴더 안의 LoRA GGUF만 보입니다. 파일명 규칙: {캐릭터}-{모델키 소문자}.lora.gguf (예: lucia-gemma4_31b.lora.gguf). 라이브러리 → LoRA 탭에서 받으면 자동으로 이 폴더에 저장됩니다."`
  모델 드롭다운의 `title`: `"Models/LLM/ 바로 아래 폴더를 나열합니다. 직접 넣은 모델도 폴더째 두면 보입니다(코어 GGUF + mmproj GGUF 필수, MTP·LoRA 선택)."`
- `applyConfig(data)`: 드롭다운 값을 `data.LOCATION`으로 맞춘다(목록 로드 전에 오면 보류해 두었다가
  목록 도착 후 적용). `LORA_PATH`·`MTP_ENABLED`도 같은 방식.
- `collectConfig()`: 선택 항목에서 §2-2의 키를 조립. 선택이 없거나 `invalid`면 종전 값(마지막
  `applyConfig` 값)을 그대로 돌려준다 — 저장 버튼이 다른 탭 설정까지 막지 않게.
- 갱신: 탭 초기화 시 1회, `새로고침` 클릭, `download_progress` 이벤트의 `done=true`(어느 키든) 수신 시.
- 삭제: `찾기`·`자동 선택`·`해제` 버튼, 경로 입력 5개, `MODEL_ROWS` 상수, `applyAutoSelect`, `filepicker` import
  (참조 음성 탭은 계속 쓴다 — `filepicker.js`·`/api/browse`는 유지).

## 5. 라이브러리 탭 "LoRA" 하위 탭

- 등록부(`Core/manager/registry.py`): `LORA_CHARACTERS = (("lucia", "루시아"), ("hiyori", "히요리"))`,
  `LORA_REPOS = {"lucia": "", "hiyori": ""}`(미업로드 = 빈 문자열, 업로드 후 `MelissaJ/lucia-gemma4-lora-gguf` 형태로 채움),
  `lora_filename(character, size_key) -> f"{character}-{size_key.lower()}.lora.gguf"`(예: `lucia-gemma4_31b.lora.gguf`),
  `build_lora_items() -> list[EssentialItem]`: 캐릭터 × `_QAT_SIZE_KEYS` 순으로 10개,
  `key=f"Lora_{character}_{size_key}"`, `kind="hf_files"`, `source=LORA_REPOS[character]`,
  `save_dir=os.path.join(DOWNLOAD_DIR, "LLM", size_key)`, `files=(lora_filename(...),)`.
- `DownloadManager.__init__`: `build_lora_items()`를 `_make_hf_files_job`으로 배선(Asr17과 같은 선택 항목 —
  필수 일괄에서 제외). `HfFilesJob._run`은 `repo_id`가 비면 `HfRepoJob`처럼
  `"상태: 미업로드 (아직 다운로드할 수 없습니다)"`를 보고하고 끝낸다(현재는 빈 리포로 HfApi를 부른다 — 이 가드를 추가).
  `save_dir`이 없으면 만든다(모델보다 LoRA를 먼저 받아도 된다).
- UI(`library.js`): 하위 탭 버튼 `LoRA` 추가, `LORA_KEYS` 10개를 `rowHtml`로 그린다.
  제목 `"루시아 LoRA — Gemma4 31B"`(캐릭터 라벨 + `ROW_TITLES`의 사이즈 라벨에서 "(QAT)" 제외).
  카드 `title` 툴팁: `"저장 위치: Models/LLM/Gemma4_31b/ · 파일명: lucia-gemma4_31b.lora.gguf · 리포: (미업로드)"`.
  키·라벨·파일명은 `state.lora_items`(관리 서버 `/api/state`가 등록부에서 내려줌)로 받아 그린다 —
  JS에 규칙을 중복 기재하지 않는다.
- 다운로드 완료 시 LLM 탭 목록 자동 갱신(§4)으로 LoRA 드롭다운에 바로 나타난다.

## 6. 테스트(단위)

- `tests/ai/test_model_autoselect.py`(기존 `resolve_model_folder` 테스트 파일): `describe_model_folder` —
  정상/코어 없음/mmproj 없음/LoRA 2개 정렬; `list_model_folders` — 루트 없음 → `[]`, 파일·숨김 폴더 제외, 이름순.
- `tests/manager/test_manager_app.py`: `GET /api/models/llm` — `external` null/비null(경로 정규화 대소문자 포함),
  `/api/models/autoselect` 404.
- `tests/manager/test_registry.py`·`test_model_registrys.py`: LoRA 항목 10개·키·파일명 규칙·저장 위치,
  `hf_files`·필수 일괄에서 제외. `test_downloads.py`: 스냅샷 키 수 12 → 22, 빈 리포 미업로드 보고, `save_dir` 생성.
- `tests/runtime/test_server_config.py`·`tests/db/test_sql_register.py`·`test_sql_filter.py`: `STOCK_MODE`
  제거(`hasattr` 가드·`_BOOL_SENTINELS`·필수 컬럼 목록·`llm_stock_mode` DROP 마이그레이션).
- `tests/manager/test_supervisor.py`: LoRA 빈 값·지정 값이 그대로 `resolve_model_files`에 가고 `stock_mode=False` 고정.
- `tests/test_web_ui_static.py`: `llm-find`/`llm-auto`/`-clear` 잔재 없음, 드롭다운 `id`·툴팁 문구 존재,
  `LoRA` 하위 탭·`lora_items` 배선.

## 7. 범위 밖

- LoRA GGUF 메타데이터(아키텍처)로 모델 호환 검증 — 폴더 안에 있으면 호환으로 간주.
- 외부 경로 "사용자 지정 폴더" 예외 항목(B안) — 채택하지 않음.
- Gemma4 QAT·LoRA HF 리포 실제 업로드와 리포 ID 채우기 — 업로드 후 등록부 상수만 갱신.
- 클라이언트(Unity) 변경 없음.
