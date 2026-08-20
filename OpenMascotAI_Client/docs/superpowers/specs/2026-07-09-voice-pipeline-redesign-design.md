# 음성 파이프라인 재설계 스펙

- 날짜: 2026-07-09
- 상태: 사용자 설계 승인 완료, 구현 계획 대기
- 범위: Silero VAD + whisper.cpp + 화자 인식(ASV) 마이크 입력 경로 전체

## 1. 배경과 문제

현재 마이크 → 음성 인식 경로는 다음 파일에 로직이 분산·중첩되어 있다.

- `Assets/Scripts/ProjectLucia/ThirdParty/Whisper/Runtime/Utils/MicrophoneRecord.cs` — 마이크 캡처 + VAD 호출 + ASV 검문소 + UI 스프라이트
- `Assets/Scripts/ProjectLucia/ThirdParty/Whisper/Runtime/WhisperStream.cs` — 슬라이딩 윈도우 + VAD 게이팅 + 프롬프트 피드백
- `Assets/Scripts/ProjectLucia/ThirdParty/Whisper/StreamingSampleMic.cs` — 생명주기 + 환각 텍스트 필터 + 웨이크워드 + UI
- `useVad` 플래그를 `InputHandler`, `PanelManager`, `StreamingSampleMic` 세 곳에서 서로 켜고 끔

### 확인된 버그·결함

1. **무한 환청의 구조적 원인**: 응답 대기 중 `whisper.useVad = false`는 `MicrophoneRecord.UpdateVad()`만 멈추고 `UpdateChunks()`는 계속 돌아간다. `IsVoiceDetected`가 마지막 값(true)으로 동결된 채 청크가 Whisper로 계속 흘러가고, 여기에 `WhisperStream`의 프롬프트 피드백(자기 출력을 다음 추론의 InitialPrompt로 재주입)이 결합되어 환각이 무한 반복된다.
2. **VAD 오용**: 매 0.1초마다 최근 1.5초 전체를 상태 리셋 후 재분석(약 46회 ONNX 추론)하며, 이를 Unity 메인 스레드에서 수행. Silero의 스트리밍 상태·히스테리시스가 설계 의도대로 동작하지 않고, 발화 종료 후에도 약 1.5초간 VAD가 켜진 상태로 남는다.
3. **`_lastVadPos` 버그**: 마이크 위치 대신 버퍼 길이를 대입해 60초 루프 랩 이후 VAD 갱신 주기 계산이 깨짐 (`MicrophoneRecord.cs:312`).
4. **ASV 샘플레이트 불일치**: 마이크는 16kHz인데 참조 클립(Positive/Negative wav)은 원본 샘플레이트 그대로 임베딩을 추출해 비교 — 유사도 신뢰성 훼손의 1순위 용의자.
5. **ASV 판정 구간 부족**: 발화 첫 1초만으로 문장 전체 통과/차단.
6. **기타**: `StopRecord`에서 `_clip`을 null로 만든 뒤 null 검사하는 echo 로직, 시작 즉시 완료되는 `_streamTask`를 2초 대기, 하드코딩 환각 문구 블랙리스트, O(n²) 반복 문자 검사, 참조 임베딩 추출로 인한 초기화 프레임 멈춤.

## 2. 목표

- 대화형 턴테이킹: 마이크는 항상 실시간으로 듣고, 발화가 끝나는 즉시 전사 → 서버 전송. (문장 중간 부분 자막은 요구사항 아님 — 현재도 미사용)
- 응답 중(서버 대기 + TTS 재생) 마이크 입력 **완전 무시** (사용자 결정).
- ASV 판정 구간 **첫 1.5~2초, 발화당 1회** (사용자 결정).
- 환청의 구조적 원인 제거. 텍스트 필터는 최후 방어선으로만 유지.
- 씬(.unity) 수정 없이 코드만으로 완결.

## 3. 새 아키텍처

```
MicCapture (MonoBehaviour, 얇음)
    │  16kHz mono float 청크 (링버퍼에서 읽음, 루프 랩 처리)
    ▼
VoicePipeline (일반 C#, 상태 머신의 단일 소유자)
    ├─ StreamingVad     : Silero 스트리밍 공급 → 발화 시작/끝 이벤트
    ├─ SpeakerGate      : 발화 첫 1.5~2초 버퍼링 → 화자 판정 → 통과/차단
    └─ UtteranceBuffer  : 프리롤 + 발화 오디오 누적
    │  발화 종료 시 1회
    ▼
WhisperManager.GetTextAsync (발화 단위 단발 전사)
    ▼
VoiceInputController (MonoBehaviour) : 텍스트 필터(최후 방어선) → 웨이크워드 → InputHandler
```

**`WhisperStream`(슬라이딩 윈도우)은 마이크 경로에서 제거한다.** VAD가 발화 경계를 자르고 발화 전체를 한 번에 전사한다. 프롬프트 피드백 루프가 사라지고, 침묵이 Whisper에 들어가지 않는다.

### 3.1 상태 머신 (`VoicePipeline`)

| 상태 | 동작 |
|------|------|
| `Listening` | StreamingVad에 청크 공급. 발화 시작 감지 시 `Capturing` 전이 |
| `Capturing` | UtteranceBuffer 누적 + SpeakerGate 판정. 발화 끝(최소침묵 500ms) 감지 시 전사 실행 후 `Listening` 복귀 |
| `Suppressed` | 청크를 입구에서 폐기. VAD/ASV/Whisper 모두 미동작 |

- `InputHandler`/`PanelManager`의 `whisperManager.useVad` 직접 조작을 `pipeline.Suppress()` / `pipeline.Resume()` 호출로 교체. `useVad` 공유 플래그 폐기.
- `Suppress()` 시점: 인식 텍스트를 서버로 보내는 순간. `Resume()` 시점: TTS 재생 완료(현재 `useVad = true` 복구 지점과 동일).

### 3.2 StreamingVad

- 새 오디오를 512샘플(16kHz) 윈도우 단위로 **순서대로, 상태 유지한 채** `SileroVadOnnxModel`에 공급. 발화별/호출별 상태 리셋 없음 (`Suppress→Resume` 전이 시에만 리셋).
- 히스테리시스: threshold 0.5 진입 / threshold−0.15 이탈 (기존 상수 유지).
- 프레임 단위 카운팅: 최소발화 250ms, 최소침묵 500ms, 발화 시작 전 프리롤 0.3~0.5초를 UtteranceBuffer에 포함해 첫음절 잘림 방지.
- 추론은 백그라운드 순차 처리 큐에서 실행. 메인 스레드에서는 ONNX 추론을 하지 않는다.
- VAD 인디케이터 UI 갱신은 상태 변화 이벤트를 메인 스레드로 디스패치해 처리.

### 3.3 SpeakerGate (ASV)

- 발화 시작 후 첫 1.5~2초(설정값, 기본 1.5초) 누적 → `SpeakerVerifierORT`로 1회 판정.
  - 통과: 버퍼링된 오디오 전부 + 이후 청크를 UtteranceBuffer로 방출 (누락 없음).
  - 차단: 해당 발화 전체 폐기, 다음 발화 시작까지 무시. "침묵은 문맥 유지용 통과" 같은 예외 없음(단발 전사라 불필요).
  - 발화가 판정 구간보다 짧게 끝나면: 그때까지 모인 오디오(≥0.5초)로 즉시 판정, 0.5초 미만이면 폐기.
- Positive 참조가 0개면 기존대로 무조건 통과 (기능 스킵).
- `SpeakerVerifierORT` 수정 사항:
  - 참조 클립을 로드 시 **16kHz mono로 리샘플링**(선형 보간) 후 임베딩 추출.
  - 참조 임베딩 추출을 백그라운드 스레드로 이동 (초기화 프레임 멈춤 제거).
  - 점수식(`maxPos − 0.5×maxNeg`, neg≥pos면 0점)과 임계값 0.7은 유지하되, 디버그 모드에서 발화마다 점수 로그 출력 — 실사용 데이터로 임계값 조정 가능하게.

### 3.4 전사와 텍스트 필터

- 발화 종료 시 `WhisperManager.GetTextAsync(발화 전체 버퍼)` 1회 호출. 발화 길이 상한 30초(초과 시 그 지점에서 잘라 전사).
- InitialPrompt는 고정값만 사용(이전 출력 재주입 금지).
- 텍스트 필터(최후 방어선, `VoiceInputController`):
  - 빈 문자열 / `[...]` `(...)` 태그류 제거
  - 동일 문자·단어 반복률 검사 O(n) 구현
  - 하드코딩 문구 블랙리스트("MBC 뉴스…" 등) 제거
- 웨이크워드(IsCallNow/CallName) 로직은 현행 유지.

### 3.5 파일 구성과 호환성

새 코드: `Assets/Scripts/ProjectLucia/Audio/` (네임스페이스 `ProjectLucia.Audio`, 전부 일반 C#)

- `VoicePipeline.cs` — 상태 머신 + 오케스트레이션
- `StreamingVad.cs` — 스트리밍 VAD 게이트 (`IVadModel` 주입)
- `SpeakerGate.cs` — ASV 게이트 (`ISpeakerVerifier` 주입)
- `UtteranceBuffer.cs` — 프리롤/발화 버퍼
- `AudioResampler.cs` — 참조 클립 리샘플링

기존 MonoBehaviour는 **이름·인스펙터 필드를 유지한 채 내부를 얇게** 비운다 (씬 참조 보존):

- `MicrophoneRecord` → 마이크 캡처 + UI 참조 보관만. ASV 검문소/VAD 로직 제거.
- `StreamingSampleMic` → `VoiceInputController` 역할(생명주기, 웨이크워드, 텍스트 필터, UI). 클래스명은 유지.
- `SpeakerVerifierORT` → 리샘플링/백그라운드 로드 수정만.
- `WhisperManager` → 모델 로드/언로드 + `GetTextAsync`만 사용. `useVad` 필드 제거.
- `WhisperStream` → 마이크 경로에서 참조 제거. 다른 사용처 없음 확인 후 파일 삭제.

### 3.6 스레딩 모델

- 메인 스레드: 마이크 링버퍼 읽기(`Update`), UI 갱신, 이벤트 디스패치.
- 백그라운드 단일 순차 큐: VAD 추론, ASV 임베딩, 청크 순서 보장.
- Whisper 전사: 기존 `GetTextAsync` 비동기 경로 그대로.
- 결과 콜백은 메인 스레드 디스패처로 전달.

### 3.7 에러 처리

- 파이프라인 초기화 실패(모델 없음 등)는 기존 `ActionManager.ErrorCharacterAction` 에러 코드 체계 유지 (2000~2101).
- 백그라운드 큐 예외는 로그 후 해당 발화 폐기, 파이프라인은 `Listening`으로 복귀 (전체 중단 없음).

## 4. 검증

- **EditMode 테스트**: `IVadModel`/`ISpeakerVerifier`를 가짜 구현으로 주입, 합성 확률 시퀀스로 다음을 검증 —
  - 발화 시작/끝 분할 (최소발화/최소침묵/프리롤)
  - SpeakerGate 상태 전이 (통과 시 일괄 방출, 차단 시 폐기, 짧은 발화 처리)
  - Suppressed 상태에서 완전 무시
- **실기 체크리스트**: ① 일반 발화 인식 ② 타인 목소리 차단 ③ 응답 중 완전 무음 ④ 60초 이상 연속 사용(루프 랩) ⑤ 시작/중지/재시작 반복 ⑥ 참조 음성 없는 상태에서 ASV 스킵 동작.

## 5. 비범위 (하지 않는 것)

- 문장 중간 부분 자막(실시간 partial transcript) — 현재 미사용, 요구사항 아님.
- 바지인(응답 중 끼어들기) — "완전 무시"로 결정됨.
- ASV 점수식/임계값 재설계 — 점수 로깅만 추가하고 값은 유지.
- 씬(.unity) 파일 수정.
- `AlertModelDownloader`, 알림 감지 등 오디오 외 시스템.
