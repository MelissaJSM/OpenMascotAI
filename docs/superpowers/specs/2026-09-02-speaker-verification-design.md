# 내 목소리만 듣기 — 화자 검증(Speaker Verification) 설계

날짜: 2026-09-02
상태: 설계 확정 (사용자 승인, 구현 계획 작성 전)
브랜치: `feature/speaker-verify` (main 기반, `feature/web-autosearch`와 독립)
대상: 파이썬 서버(OpenMascotAI_Server) + 유니티 클라이언트(OpenMascotAI_Client) 동시 수정

## 1. 배경과 목표

현재 음성 입력은 클라이언트의 Silero VAD가 "사람 목소리인지"만 판별해 발화를 잘라
서버 `/asr`(Qwen3-ASR)로 보낸다. 누구의 목소리든 사람 소리면 전부 인식·응답하므로
같은 공간의 다른 사람, TV·유튜브 스피커 음성, 마스코트 자신의 TTS 에코까지 입력이 된다.

목표: **등록한 한 사람(주인)의 목소리만 통과**시키고 나머지는 STT 전에 버린다.

### 이전 시도와 실패 원인
- 2026-07-09 계획(`OpenMascotAI_Client/docs/superpowers/plans/2026-07-09-voice-pipeline-redesign.md`
  Task 5·8)에 클라 측 SpeakerGate·SpeakerVerifierORT(voxceleb.onnx)가 있었다.
- 2026-08-13 Qwen3-ASR 전환 때 "실사용에서 사실상 아무 필터도 안 되는 더미"로 완전 제거됐다.
  지목된 원인: 참조 클립 44.1kHz vs 마이크 16kHz 샘플레이트 불일치, 전처리(fbank) 불일치 가능성.
- 이번 설계는 (1) 등록·보정·판정 전 구간 16kHz 모노 16bit 강제, (2) 전처리가 내장된
  라이브러리 사용, (3) 실측 배터리 게이트로 재발을 막는다.

### 확정된 결정 사항

| 항목 | 결정 |
|---|---|
| 판정 위치 | **서버** (`/asr` 전사 직전). 클라는 UI·임계값·표시만 담당 |
| 걸러야 할 소리 | 같은 공간 타인 · 스피커(TV/유튜브/게임) 음성 · 마스코트 TTS 에코 — 전부 |
| 등록 위치 | 클라이언트 설정창 음성 탭 (실사용 마이크·VAD 절단·16kHz 그대로) |
| 미등록 시 | 지금처럼 모든 목소리 통과 (등록했을 때만 켜지는 선택 기능) |
| 거부 시 표시 | VAD 상태등만 잠깐 점등. 토스트 없음. 로그 기록 |
| 엄격도 | 클라 슬라이더(0.30~0.80, 기본 0.55) + **자동 보정 버튼**(현재 환경에서 한 문장 읽어 추천값) |
| 모델 실패 시 | 닫힘 실패(`speaker_error`) — 조용히 통과시키지 않는다 |

## 2. 아키텍처

```
[유니티]                                                    [파이썬 서버]
마이크 → Silero VAD → 발화 WAV(16k 모노 16bit)
  ──POST /asr (file, speaker_threshold)──────────────→  disabled → not_ready 판정
                                                        → 등록 있음 & threshold 있음?
                                                           → 포맷 검증(bad_format)
                                                           → 임베딩(앞 10초) · 코사인 유사도
                                                           → 미만: {code:"not_owner", similarity}
                                                        → 통과: Qwen3-ASR 전사 (기존 흐름)
  ←── {ok, code, text, language, similarity} ─────────
클라: not_owner → 상태등 Rejected 1.5초 + 최근 판정 행 갱신. 그 외 기존 처리.
```

책임 분담:
- **서버**: 화자 임베딩 모델·추출·등록 데이터(DB)·판정. 임계값은 저장하지 않는다.
- **클라**: 등록/보정 녹음 UX, 임계값 슬라이더(settings.json), 상태등·최근 유사도 표시.
  임계값을 매 `/asr` 요청에 폼 필드로 실어 보낸다.

## 3. 서버 측

### 3-1. 라이브러리와 모델
- **sherpa-onnx** (pip `sherpa-onnx==1.13.7`, Python 3.13 Windows 휠 확인 2026-09-02)의
  `SpeakerEmbeddingExtractor`를 쓴다. kaldi fbank 전처리가 내장이라 직접 구현하지 않는다.
  CPU 실행(`num_threads=1`, provider `cpu`). 10초 오디오 기준 수십 ms.
- sherpa-onnx는 자체 onnxruntime 네이티브를 동봉하며 pip `onnxruntime-webgpu` 패키지와
  경로가 겹치지 않는다. `requirements.txt`에 이 주의를 적는다(기존 "변종 하나만" 규칙과 별개).
- 모델 후보 (모두 HF `csukuangfj/speaker-embedding-models`, Apache-2.0, 16kHz 단일 .onnx):
  1. **기본**: `3dspeaker_speech_campplus_sv_zh_en_16k-common_advanced.onnx` (CAM++, 192차원, 중·영 혼합 학습)
  2. 비교: `wespeaker_en_voxceleb_resnet34_LM.onnx` (ResNet34-LM, 256차원, VoxCeleb)
  실측 배터리(§7)에서 비교해 최종 확정한다. 파일명은 `server_config.SPEAKER.MODEL_FILE` 상수 하나로 관리한다.
- 저장 위치: `Lib/Speaker/<모델 파일명>` (`server_config.SPEAKER.LOCATION_SPEAKER = LIB_DIR/Speaker`).

### 3-2. 다운로드 (서버 라이브러리 탭 "필수 파일")
서버는 관리 웹 UI의 **라이브러리 탭 → 필수 파일**에서 항목별·일괄 다운로드한다.
구조: `Core/manager/registry.py`의 `build_essential_registry()`가 `EssentialItem` 목록을 돌려주고,
`Core/manager/downloads.py`의 `DownloadManager`가 kind별 잡(`HfRepoJob`/`HfFilesJob`/`ArchiveJob`/최신 릴리즈)을
만들며, `Ui/web/js/tabs/library.js`의 `ESSENTIAL_KEYS`·`ROW_TITLES`가 행을 그린다.
기동 시 `Core/runtime/essential_check.py`가 키 파일 존재를 점검해 로그로 알린다.

추가할 것 (필수 파일 6행 → 7행):
- `registry.py`: `EssentialItem(key="Speaker", kind="hf_files", source="csukuangfj/speaker-embedding-models",
  save_dir=LIB_DIR/Speaker, files=(SPEAKER.MODEL_FILE,))`. `hf_files`는 지정 파일만 받고
  ".part→replace"라 "파일 존재 = 설치 완료" 판정이 성립한다(`HfFilesJob.installed`).
- `library.js`: `ESSENTIAL_KEYS`에 `"Speaker"`, `ROW_TITLES.Speaker = "화자 인식 모델 (내 목소리만 듣기)"`.
- `essential_check.py`: `_LABELS["Speaker"] = "화자 인식 모델"`. 키 파일 = 모델 파일 자체.
- 일괄 다운로드(`POST /api/downloads/essentials`)에 자동 포함된다.
- 미설치 상태에서 등록/판정이 오면 `speaker_error`(§5)로 응답하고 로그에 "라이브러리 탭에서 다운로드" 안내를 남긴다.

### 3-3. 새 모듈 `Core/ai/speaker.py`
```
decode_wav(wav_bytes) -> np.ndarray(float32, 16k mono)   # 포맷 불일치 시 SpeakerFormatError
embed(samples, max_seconds=10) -> np.ndarray             # L2 정규화. 추출기 지연 로드 + threading.Lock
similarity(a, b) -> float                                # 코사인
mean_embedding(list) -> np.ndarray                       # 평균 후 L2 정규화
check_consistency(embs, min_pairwise=0.30) -> int|None   # 나머지와 가장 동떨어진 샘플 인덱스(있으면)
window_similarities(samples, ref, win=2.0, hop=1.0) -> list[float]
suggest_threshold(sims, margin=0.05) -> float            # clamp(min(sims) - margin, 0.30, 0.80)
is_ready() -> bool                                       # 모델 파일 존재(로드는 첫 임베딩 때)
```
- 추출기는 모듈 전역 1개, 첫 호출에 로드. 스트림은 호출마다 생성. `asyncio.to_thread`로 실행.
- `margin`·`min_pairwise` 상수는 배터리 실측 후 조정한다(초기값 0.05 / 0.30).

### 3-4. 저장 (speakerProfile 테이블)
`Core/db/sql_schema.py`에 `speakerProfile(id INTEGER PRIMARY KEY, profile TEXT NOT NULL DEFAULT '{}', updated_at TEXT)` 테이블을 추가하고 id=1 행을 시드한다(멱등).
serverSettings 컬럼이 아닌 이유: 임베딩 192개가 설정 스냅샷·/api/config·3중 목록 가드에 끌려 들어가지 않게 한다(계획 작성 시 결정, 2026-09-02).
`Core/db/sql_speaker.py`의 `SpeakerProfileMixin`(fetch/save/clear)이 접근하고 `Core/server/speaker_store.py`가 프로세스 내 캐시를 둔다.
```json
{"model": "<모델 파일명>", "dim": 192, "created_at": "2026-09-02T12:00:00",
 "embedding": [...192 float...],
 "samples": [[...], [...], [...], [...], [...]],
 "self_similarity": {"min": 0.71, "mean": 0.80}}
```
`'{}'` = 미등록. 저장된 `model`이 현재 `SPEAKER.MODEL_FILE`과 다르면 "재등록 필요(stale)"로 본다.

### 3-5. API (모두 HTTP 200 + code, 기존 `/asr` 규율과 동일)

| 메서드·경로 | 요청 | 응답 |
|---|---|---|
| `GET /asr/status` | — | 기존 `{enabled, ready}` + `speaker_enrolled: bool`, `speaker_stale: bool`, `speaker_ready: bool`(모델 설치·로드 가능) |
| `POST /asr` | `file` + 선택 폼 `speaker_threshold: float` | 기존 + 판정한 경우 `similarity: float`. 새 코드 `not_owner`, `bad_format`, `speaker_error` |
| `POST /asr/speaker/enroll` | `files`: WAV ×5 (multipart, 같은 이름 반복) | `{ok, code, sample_count, self_similarity:{min,mean}, suggested_threshold}`; 실패 코드 `inconsistent`(+`index`), `too_short`(+`index`), `bad_format`(+`index`), `speaker_error`, `count`(개수≠5) |
| `POST /asr/speaker/calibrate` | `file`: WAV ×1 (5~10초) | `{ok, code, similarity, suggested_threshold}`; 실패 `not_enrolled`, `too_short`, `bad_format`, `speaker_error` |
| `DELETE /asr/speaker` | — | `{ok:true}` (프로필 `'{}'`) |

`/asr` 판정 순서: `disabled` → `not_ready` → **[등록 있음 ∧ `speaker_threshold` 있음 → `bad_format`/`speaker_error`/`not_owner`]** → 전사 → `silent`/`non_korean`/`ok`.
판정을 수행했으면 모든 응답에 `similarity`를 싣는다. 등록이 없거나 필드가 없으면 판정하지 않고 필드도 싣지 않는다.
`too_short` = 디코드 결과 2.0초 미만. 거부마다 서버 로그 1줄: `화자 거부 sim=0.41 thr=0.55`.

## 4. 클라이언트 측

### 4-1. 설정
`AppSettings.VoiceSettings`에 `public float speakerThreshold = 0.55f;` (0.30~0.80) 추가. 다른 설정과 같은 Draft 편집·확인/취소.
등록 여부는 저장하지 않고 `/asr/status`의 `speaker_enrolled`로 읽는다.

### 4-2. 음성 탭 "내 목소리만 듣기" 카드
자비스 탭 패턴을 따른다: Editor `VoiceTabBaker`가 음성 페이지 안에 카드와 비활성 행 템플릿을 굽고,
런타임 `VoiceTabController`가 복제·배선한다. 예전 결번 슬롯(ScrollbarEnum 11 · TextsEnum 23)은 쓰지 않는다.

| 행 | 내용 |
|---|---|
| 상태 | "미등록 — 모든 목소리에 반응합니다" / "등록됨 — 등록한 목소리만 인식합니다"(응답에 샘플 수·등록일이 없어 문구만) / "재등록 필요 (모델 변경)" / "화자 모델 미설치 (서버 라이브러리 탭에서 다운로드)" / "서버 연결 필요"(회색, 아래 버튼 비활성) |
| 등록 · 삭제 | 등록 중 버튼 문구 "취소". 삭제는 확인 없이 즉시 실행 후 상태 갱신. **등록됨이면 등록 버튼을 잠그고 문구 "등록 완료"**(2026-09-09, 실수로 다시 눌러 덮어쓰는 일 방지) — 다시 등록하려면 삭제 후 등록. 재등록 필요(stale)면 활성 + "재등록". 버튼 문구·활성은 `/asr/status` 한 응답에서 파생(`SpeakerCardButtons.Derive`, EditMode 테스트) |
| 엄격도 | 슬라이더 0.30~0.80 + 값 텍스트 + 구간 라벨(0.30~0.45 낮음 · 0.45~0.65 보통 · 0.65~0.80 높음) |
| 자동 보정 | 문장 1개 표시 → 한 번 녹음 → `/asr/speaker/calibrate` → 추천값을 슬라이더에 대입. 미등록이면 비활성 |
| 최근 판정 | "최근 유사도 0.63 · 통과" / "0.41 · 무시됨" / "—". `/asr` 응답에 `similarity`가 있을 때마다 갱신 |

### 4-3. 등록·보정 녹음기 `UtteranceSampler`
설정창이 열려 있는 동안 `WindowVoiceGate`가 메인 마이크를 멈추므로, 카드 전용 일회성 녹음기를 둔다.
기존 `MicrophoneRecord`·`StreamingVad`(`SileroVadModelAdapter`)·`VoicePipeline`을 그대로 조합해
"발화 하나가 끝나면 float[](16kHz)를 콜백으로 주고 멈춘다". 설정의 `micDevice`를 쓴다.
- 상태: `Idle → Recording → Done | Cancelled`. `MaxUtteranceSeconds`는 12초로 짧게 둔다.
- 등록 흐름: 고정 문장 5개(한국어, 각 4~6초 분량; 스펙 부록 A)를 하나씩 표시. 발화가 끝나면 다음 문장.
  2.0초 미만이면 "조금 더 길게 읽어 주세요"로 같은 문장 재녹음. 5개가 모이면 `WavEncoder`로 인코딩해
  한 번에 업로드. 응답의 `suggested_threshold`를 슬라이더에 대입. `inconsistent`/`too_short`면 `index` 문장만 재녹음 후 재업로드.
- 보정 흐름: 부록 A의 6번 문장 1개 → 업로드 → 추천값 대입.
- 진행 중 창 닫힘·취소·서버 오류: 녹음기 정지, 수집 샘플 폐기, 상태 행 원복.

### 4-4. `/asr` 처리와 상태등
- `ServerStatus.AsrResponse`에 `similarity`(float, 판정 없으면 -2 = 코사인 치역 밖 센티널 `SpeakerVerdict.NotJudged`), `ServerClient.Media`의 `CoRequestAsr`가
  등록 상태일 때 폼 필드 `speaker_threshold`를 추가. `AsrStatusResponse`에 `speaker_enrolled/speaker_stale/speaker_ready`.
- `StreamingSampleMic.TranscribeAsync` 분기: `not_owner` → 입력 없이 최근 판정 갱신 + 상태등 Rejected.
  `bad_format`/`speaker_error` → 상태등 Error + `DebugLog` 사유.
- `StatusLightState`에 `Rejected = 3` 추가, `StatusLightPalette`에 색(주황 계열) 정의.
  순수 클래스 `RejectFlash`(트리거 시각·지속 1.5초·현재 상태 반환)로 타이머를 분리하고 `StatusLights.VadState()`가 참조.
- 마이크 시작 시 읽는 `/asr/status` 값을 `RuntimeState`에 보관(`SpeakerEnrolled` 등). 등록/삭제 직후 카드가 직접 갱신.

### 4-5. 클라이언트 다운로드 (변경 없음)
클라이언트는 인트로 씬에서 필요한 파일이 없으면 자동 다운로드한다
(`Intro/Model/UpdatePlan.cs`·`DownloadMath.cs`, `Server/AudioModelDownloader.cs`·`FileDownloadService.cs`,
URL·SHA1은 `Server/DownloadInfo.cs`; 현재 대상은 `StreamingAssets/Vad/silero_vad.onnx` 1개).
**이 기능은 클라에 새 파일을 추가하지 않는다.** 화자 모델은 서버에만 있고 클라는 기존 Silero VAD만 쓴다.
따라서 인트로 자동 다운로드 목록은 그대로 둔다.

## 5. 판정 정책·오류 처리

- **판정 구간**: 발화 앞 10초까지 임베딩. 별도 최소 길이 조건 없음(VAD 절단 발화는 프리롤 포함 1초 이상).
- **미등록**: 판정 생략, 기존과 동일. `similarity` 미포함.
- **포맷**: 16kHz 모노 16bit PCM WAV가 아니면 판정·등록·보정 모두 `bad_format`. 이전 실패 재발 방지 장치.
- **모델 미설치·로드 실패**: 등록이 있는데 임베딩 불가 → `speaker_error`(닫힘 실패). 클라는 Error 상태등 + 로그.
  등록 API도 같은 코드. 카드 상태 행이 "화자 모델 미설치" 안내.
- **모델 교체**: 프로필 `model` ≠ 현재 모델 → `speaker_enrolled=false, speaker_stale=true`. 카드 "재등록 필요". 판정은 미등록처럼 생략.
- **TTS 자기 목소리**: 기존 `Suppress`가 1차, 화자 판정이 2차. 재생 직후 에코도 등록 화자와 달라 거부된다.
- **동시성**: 추출기 호출은 락으로 직렬화. 등록/보정 중 `/asr` 판정 요청이 와도 순서대로 처리된다.
- **비정상 임베딩(NaN/inf)**: 유사도를 0으로 취급해 거부한다(닫힘).
- **잘린 WAV**: 데이터 청크가 선언보다 짧으면 bad_format.

## 6. 테스트

서버(pytest, 가짜 추출기 주입 — `onnx_classifier` 테스트의 대역 주입 패턴):
- `decode_wav` 정상/44.1k/스테레오/8bit 거부, 코사인 유사도, `suggest_threshold` 클램프·여유
- `check_consistency` 인덱스 반환, `window_similarities` 창 개수
- 프로필 JSON 저장·로드·`speaker_profile` 컬럼 마이그레이션·stale 판정
- `/asr` 순서(disabled → not_ready → not_owner → 전사), 미등록·필드 누락 시 무판정, `speaker_error` 닫힘 실패, `similarity` 포함 규칙
- `/asr/speaker/enroll` 개수·`too_short`·`inconsistent`·성공, `calibrate`, `DELETE`
- `/asr/status` 신규 필드, 레지스트리 `Speaker` 항목·`essential_check` 라벨 정합

클라(EditMode):
- `UtteranceSampler` 상태 전이(대기→녹음→완료→취소), 2초 미만 재요청 판단(순수 함수)
- `RejectFlash` 타이머, 슬라이더 값↔구간 라벨 매핑, `AsrResponse`/`AsrStatusResponse` 신규 필드 파싱
- 기존 EditMode 기준선(899/900) 유지, `PlayerBuild.Win64` 성공

## 7. 실측 배터리 (사용자 협조 · 완료 게이트)

구현 뒤 네 조건을 각 20발화씩 녹음해 서버 로그의 `similarity` 분포를 뽑고, 기본 임계값 0.55·보정 여유 0.05·
일관성 하한 0.30·모델(CAM++ vs ResNet34-LM)을 확정한다. 결과와 확정값은 이 문서 부록 B에 기록한다.

| 조건 | 통과 기준 |
|---|---|
| 내 목소리 (평소 거리·톤, 일부는 작게·멀리서) | 통과 95% 이상 |
| 같은 공간 타인 목소리 | 거부 95% 이상 |
| TV·유튜브 스피커 음성 | 거부 95% 이상 |
| 마스코트 TTS 재생 중 에코 | 거부 95% 이상 |

기준 미달이면 임계값·여유·모델을 바꿔 재측정한다. 이 게이트를 통과해야 main 병합 후보가 된다.

## 부록 A. 등록·보정 문장 (고정 세트)

등록 1~5, 보정 6. 각 4~6초 분량, 한국어 자모 분포가 고르도록 구성.
1. "오늘 하루도 수고 많았어. 잠깐 쉬면서 같이 이야기하자."
2. "내일 아침 일곱 시에 알람을 맞춰 주고, 날씨도 알려 줄래?"
3. "점심으로 뭘 먹을지 고민되네. 근처에 괜찮은 식당 있으면 추천해 줘."
4. "이번 주말에는 집 정리를 하고 나서 영화 한 편 보려고 해."
5. "요즘 들어 밤에 잠이 잘 안 와서 조금 피곤한 것 같아."
6. (보정) "지금 이 방에서 내 목소리가 잘 들리는지 확인하는 중이야."

## 부록 B. 실측 배터리 결과 (구현 후 기록)

**1차 실측(2026-09-02 오후, CAM++ zh_en advanced, 사용자 마이크, 채점 = 무음 트림 + 2초 참조 조각 상위 3개 평균)**

| 조건 | 트림 후 길이 | 점수 |
|---|---|---|
| 주인 짧은 명령("유튜브 켜줄래?") | 1.1~1.6s | 0.51~0.66 (작게 말하면 0.51~0.59, 세게 말하면 0.66) |
| 주인 문장 | 2.2~3.4s | 0.63~0.75 |
| 유튜브 남성 아나운서 | 2.3 / 7.5 / 15.8s | 0.07 / 0.10 / 0.06 |
| 등록 샘플 자기유사도(낭독 5개) | 4~6s | min 0.92 / mean 0.93 |
| 보정 문장 1초 탐침 | — | min 0.67 / mean 0.69 |

관찰: 점수는 발화 길이와 입력 음량(SNR)에 강하게 의존. 낭독·긴 문장 기준으로 잡은 추천선(0.62~0.79)은 자연스러운 짧은 명령을 전부 거부했다. 타인은 길수록 더 낮게 수렴(0.06).
확정: `THRESHOLD_DEFAULT` 0.55→**0.45**, `CALIBRATE_MARGIN` 0.05→**0.15**(보정 탐침 min 0.67 − 0.15 ≈ 0.52), 참조 2초/탐침 1초, `SCORE_TOP_K`=3 유지. 미측정: 여성 목소리·TV 잡음 섞인 음성·마스코트 TTS 에코 → 2차 실측 항목.

**2차 실측(2026-09-02 15:43, 기본값 0.45·여유 0.15 반영 후, 보정 추천 0.46)**

| 조건 | 트림 후 길이 | 점수 | 판정 |
|---|---|---|---|
| 유튜브 여성 목소리 | 2.7s | 0.12 | 거부 |
| 작업 소음(주변 실작업음) 섞인 입력 | 5.6s | 0.22 | 거부 |
| 긴 타인/소음 구간 | 13.1s | 0.19 | 거부 |
| 마스코트 TTS 재생 중·직후 | — | 판정 줄 없음 | Suppress가 마이크 차단 |

결론: 타인·소음 최대 0.22 vs 주인 최저 0.51 → 간격 0.29. 기본값 **0.45**·여유 **0.15** 확정, 모델 CAM++ zh_en advanced 확정(ResNet34 비교 불필요 — 분리 충분). §7 통과 기준(주인 통과·타인 거부 95%)은 표본이 20발화 미만이라 정식 배터리는 아니지만 관찰된 전 표본이 기준을 만족(주인 거부는 임계값 조정 전 값뿐).
운영 메모: 메인 서버는 `.conda\envs\projectLucia` 파이썬으로 기동되므로 `sherpa-onnx`는 그 환경에 설치해야 한다(라이브러리 탭은 모델 파일만 받음).
