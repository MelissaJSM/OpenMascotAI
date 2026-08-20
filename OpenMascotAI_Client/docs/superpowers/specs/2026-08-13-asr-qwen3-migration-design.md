# 음성인식 Qwen3-ASR 전환 + 화자 검증 제거 설계

날짜: 2026-08-13
상태: 설계 확정 대기 (사용자 리뷰 전)
대상: 유니티 클라이언트(ProjectLucia) + 파이썬 서버(Lucia_backup) 동시 수정

## 배경과 목표

현재 음성인식은 유니티 클라이언트 내장 whisper.cpp(whisper.unity 계열 P/Invoke 바인딩)로,
버퍼가 자랄 때마다 전체를 반복 재인식하는 방식이라 large급 모델이 필요해 무겁고,
CPU 빌드라 느리다. 이를 서버 측 Qwen3-ASR-0.6B(llama-server Vulkan)로 교체한다.

2026-08-13 스모크 테스트 실측 근거:
- 기존 서버 `Lib/LlamaCpp/bin/win-vulkan-b10250` 빌드로 코드 변경 없이 구동 확인
- 사용자 마이크 샘플 6건 중 5건 완벽 인식 ("녹음→노움" 1건은 1.7B도 동일하게 실패 — 모델 크기 무관, 해당 녹음 음질 문제로 추정)
- 상주 서버 기준 5초 발화 인식 0.14~0.45초, 모델 로딩 약 5초, VRAM 약 1GB
- 0.6B vs 1.7B 차이는 단어 1~2개 수준 → 0.6B 확정
- 언어 자동 감지 작동 (일본어 음성 → 일본어 전사) → 한국어 필터 필요

추가로, 화자 검증(ASV; SpeakerVerifierORT 기반 "내 목소리만 통과" 게이트)은 실사용에서
제대로 동작하지 않는 더미 기능이 되어 이번에 완전히 제거한다. Silero VAD는 유지한다
(발화 분할 + 추론 게이트 역할, 대체 불가).

## 확정된 결정 사항

| 항목 | 결정 |
|---|---|
| ASR 모델 | Qwen3-ASR-0.6B Q8_0 (ggml-org GGUF, 모델 805MB + mmproj 214MB), 기본값 |
| 모델 선택 | 서버 음성인식 탭에 0.6B/1.7B 드롭다운. 1.7B(Q8 2.2GB + mmproj 356MB)는 선택 다운로드 |
| 인스턴스 수명 | 서버 기동 시 상시 실행 (음성인식 설정이 켜져 있을 때). 설정 변경 시 재시작 |
| 언어 정책 | 한국어만 통과 — 감지 언어가 Korean이 아니면 서버가 사유 코드와 함께 거부 |
| 전송 경로 | A안: 유니티 → FastAPI `/asr` HTTP 업로드 → 서버가 내부 llama-server 호출·판정 → 텍스트 반환 |
| 화자 검증 | 완전 제거 (클라 코드·모델·등록 흐름·설정 전부). VAD는 유지 |

## 아키텍처

```
[유니티]                                   [파이썬 서버]
마이크 → Silero VAD → 발화 WAV ──POST /asr──→ 판정(설정·상태) → llama-server(ASR, Vulkan, 상시)
                                     ←──텍스트 or 거부 사유──  출력 파싱 · 한국어 필터
클라: TranscriptFilter → 웨이크워드 → Suppress → InputHandler.ProcessInput (기존 채팅 경로 무변경)
```

- 발화 WAV: 16kHz 모노 16-bit PCM, 최대 30초(기존 MaxUtteranceSeconds) ≈ 1MB
- ASR 인스턴스는 supervisor의 managed_process 패턴으로 기동·헬스체크·재시작·로그 정화 재사용
- llama-server 호출: `/v1/chat/completions`에 `input_audio`(base64 wav), temperature 0
- 출력 `language {언어}<asr_text>{텍스트}` 를 서버가 파싱. 형식 이탈·빈 텍스트는 "무음" 취급

## 서버 측 변경 (Lucia_backup)

### 설정 (server_config)
- `asr_enabled` (bool): 마스터 온오프. 꺼짐 → 인스턴스 미기동, `/asr` 요청 거부
- `asr_model` ("0.6b" | "1.7b"): 기본 "0.6b"
- `asr_gpu`: Vulkan 디바이스 선택 (TTS·필터 GPU 지정과 같은 패턴)
- `asr_port` (int): 내부 전용 포트, 기본 3983 (기존 PORTS 관례: LLAMA 3982 인접), 127.0.0.1 바인드
- 온오프·모델·GPU 변경 시 인스턴스 재시작

### 음성인식 탭 (Ui/web/js/tabs/asr.js 신설)
- 온오프 토글, 모델 드롭다운(0.6B/1.7B), GPU 드롭다운, 인스턴스 상태 표시
- 1.7B 선택 다운로드 버튼 (모델+mmproj 2파일)
- 기존 탭(ttsfilter.js 등) 구성 관례를 그대로 따른다

### 다운로드
- 필수 파일 탭 `ESSENTIAL_KEYS`에 `Asr` 행 추가: 0.6B 모델+mmproj 2파일을 `Models/Asr/`에 저장
- 일괄 다운로드에 포함. SHA 검증 등 기존 다운로드 잡 관례 준수
- 1.7B는 필수 아님 — 음성인식 탭에서 선택 다운로드

### `/asr` 엔드포인트 (FastAPI)
판정 순서와 응답 (모든 거부에 클라가 분기 가능한 사유 코드 포함):
1. `asr_enabled` 꺼짐 → 거부 (`disabled`)
2. 인스턴스 미기동/헬스 불능 → 거부 (`not_ready`)
3. llama-server 호출 (타임아웃 15초) → 실패 시 거부 (`error`)
4. 파싱 실패 또는 빈 텍스트 → 무음 응답 (`silent`, text 없음)
5. 감지 언어 ≠ Korean → 거부 (`non_korean`, 감지 언어 포함)
6. 정상 → `{ text }` 반환

상태 질의용 `GET /asr/status` (켜짐 여부 + 인스턴스 정상 여부)도 제공한다
(클라 마이크 시작 게이트용).

### 오류 처리
- 인스턴스 크래시 → 기존 supervisor 헬스체크가 재시작
- 기동 실패 → 기존 [진단] 원인/해결/근거 블록에 ASR 항목 추가

## 클라이언트 측 변경 (ProjectLucia)

### 교체
- `StreamingSampleMic.TranscribeAsync()`: `whisper.GetTextAsync()` → WAV 인코딩 후
  `POST /asr` 호출로 교체. 이후 흐름(TranscriptFilter → 웨이크워드 → Suppress →
  `InputHandler.ProcessInput`)은 무변경
- 마이크 시작 게이트: `IsExistedWhisper`/GPU 매칭 검사 → `GET /asr/status` 조회로 교체.
  거부 시 기존 에러 캐릭터 액션 패턴에 신규 코드 추가.
  (GPU 매칭 검사는 로컬 Whisper 전용이었는지 구현 시 사용처 확인 후 게이트에서 제외)

### 신설
- `WavEncoder`: float[] → 16kHz 모노 16-bit PCM WAV 바이트 (순수 C#, 단위 테스트 대상)
- ServerClient에 ASR 업로드 메서드 (기존 `/upload/image` HTTP 패턴)

### 제거 ① — Whisper 일체
- `ThirdParty/Whisper/Runtime/` whisper.cpp 바인딩 전체(WhisperManager, WhisperWrapper,
  WhisperNative*, WhisperParams 등)와 libwhisper 네이티브 DLL
- 클라 설정의 Whisper 모델 드롭다운, `AudioModelDownloader`의 Whisper 다운로드 항목
  (VAD 모델 다운로드는 유지), `SettingData.IsExistedWhisper` 등 관련 상태
- 계속 쓰는 파일(MicrophoneRecord, MainThreadDispatcher 등 유틸)은 `ThirdParty/Whisper/`
  밖(예: AudioBridge/)으로 이동 후 폴더 삭제. 씬 참조가 걸린 컴포넌트이므로
  씬 베이크 함정 기록(2026-08-11)을 참고해 이동한다

### 제거 ② — 화자 검증(ASV) 일체
- `SpeakerVerifierORT`, `SpeakerVerifierAdapter`, `SpeakerGate` 및 `VoicePipeline`의
  게이트 결선(UtteranceRejected/SpeakerScored 이벤트 포함) 제거 —
  VAD 발화 종료 시 `UtteranceReady`가 바로 발화를 방출하는 구조로 단순화
- 목소리 등록(enrollment) 흐름·UI·저장 샘플(`StreamingAssets/Vad/DetectVoice/`)과
  화자 모델 다운로드, 관련 설정(`useSpeakerVerification`, `asvDecisionSeconds` 등) 제거
- 관련 테스트는 삭제가 아니라 "게이트 없는 파이프라인" 기준으로 갱신

## TTS 자기청취(에코) 방어

캐릭터가 TTS로 말할 때 그 소리가 음성인식에 잡히는 문제에 대한 방어선.
ASV 제거로 "타인 목소리 차단" 방어가 사라지므로 아래 보강이 필수다:

1. (기존 유지) Suppress 구간: 발화 전송 직전 → 캐릭터 발화 종료(`ResponseTextEnd`)까지
   마이크 입력을 VAD 이전 단계에서 통째로 폐기. 텍스트 입력 경로에도 동일 적용됨
2. (기존 유지) Suppress 중 `Reset()`으로 프리롤 버퍼까지 초기화 — TTS 꼬리의 프리롤 유입 차단
3. (신규, 필수) Resume 쿨다운: `ResumeListening()` 후 0.4초(코드 상수) 동안 입력 무시 —
   재생 종료와 Resume의 미세한 타이밍 어긋남·잔향 대비
4. (신규, 구현 시 점검 항목) TTS 재생 경로 전수 조사: 알림·에러 캐릭터 발화 등
   채팅 흐름 밖 TTS 경로에 Suppress 누락이 있으면 보완
5. (부수 방어) 한국어 필터·웨이크워드(`IsCallNow`)는 그대로 유지됨

## 테스트

### 서버 (pytest, 기존 640+ 유지)
- 출력 파서: 정상 / 빈 텍스트 / 형식 이탈 / 비한국어
- `/asr` 판정 분기: 설정 꺼짐 · 미기동 · 비한국어 · 무음 · 정상 (llama-server는 mock)
- ASR 기동 인자 구성 (모델 경로/GPU/포트), 설정 변경 → 재시작 트리거
- 필수 다운로드 목록에 Asr 포함, 1.7B 선택 다운로드 잡

### 클라이언트 (EditMode, 기존 유지)
- `WavEncoder`: 헤더·샘플 변환·경계값
- 전사 응답 처리: mock 응답으로 필터/웨이크워드/거부 코드 분기
- `VoicePipeline`: 게이트 제거 후 기준으로 갱신 (VAD → UtteranceReady 직결), Resume 쿨다운
- 기존 StreamingVad 테스트 무변경 통과

### 수동 스모크
- 실서버 기동 → 실마이크 발화 → 채팅 전송 → TTS 응답 재생 중 미유입 확인
- 온오프 토글·모델 교체(0.6B↔1.7B)·GPU 변경 각 1회
- 필수 파일 일괄 다운로드에 ASR 포함 확인

## 비고

- 서버(Lucia_backup)는 자체 리포가 아니라 홈 디렉터리가 리포 루트 — 커밋은 상대 경로로만
- 클라이언트는 `ui-layout-rebuild` 브랜치에서 작업
- 스모크에 쓴 mtmd-cli 프롬프트는 `-p "<__media__>"` (참고용; 실서비스는 llama-server HTTP)
