# 인트로 씬 전면 재구축 — 디자인 스펙

- 날짜: 2026-08-14
- 브랜치: `ui-layout-rebuild`
- 상태: 사용자 승인 완료 (디자인 방향·상태 흐름·아키텍처·씬 재구축 방식 모두 브레인스토밍에서 확정)

## 1. 배경과 목표

현재 인트로 씬은 start/loop/end 영상 3개를 순차 재생하고 그 위에 캐릭터 스프라이트·타이틀·스프라이트 교체식 로딩 아이콘을 얹은 구조다. 문제:

- **디자인**: 메인 씬이 UiTheme 다크 토큰 기반으로 전면 재정비된 것과 완전히 따로 논다.
- **시스템**: `IntroController` 한 파일에 체크 로직이 코루틴으로 뒤엉켜 있고, 같은 서버 `/health`를 두 번 때리며(`MySQLManager.CheckServerHealth` + `IntroHealthCheck`), 단계마다 의미 없는 0.5초 고정 대기, `Update()`에서 매 프레임 `TransparentApp.SetWindows()` 호출, 문자열 `Replace` 짜깁기 등 난잡하다.
- **동작**: 체크가 실패해도 무조건 MainScene으로 진입한다. VAD 파일이 없으면 사용자가 메인 설정에서 수동 다운로드해야 한다.

목표: 디자인은 메인 씬과 같은 UiTheme 언어로 통일하고, 시스템은 역할 분리로 재작성하며, 실패 처리를 명시적으로 만든다. 정상 경로는 1~2초 내 메인 진입.

## 2. 확정된 요구사항

| 항목 | 결정 |
|---|---|
| 영상 3종 (start/loop/end) | **폐기**. 코드 기반 UI로 전환, `Assets/Videos/intro_*.webm` 파일 삭제 |
| 캐릭터 스프라이트 | 인트로에서 **제거** (A안 미니멀). `lucia_intro_*.png` 파일 자체는 보존 |
| 디자인 방향 | **A안 — 미니멀 센터**: 타이틀(PROJECT / LUCIA) + 얇은 프로그레스 바 + 상태 한 줄. UiTheme 토큰(#1C1E26 배경 · #7C5CFF 액센트) |
| 속도 | **최대한 빠르게**. 인위적 대기 전부 제거, 짧은 페이드인/아웃(≈0.3s)만 |
| 체크 단계 | ① 사용자 설정 로드 → ② 서버 헬스체크 1회 → ③ VAD 파일 확인 |
| 서버 헬스 실패 | **멈춤** + [재시도] / [그래도 시작] 버튼 |
| VAD 파일 없음/손상 | **자동 다운로드** (진행률·남은 시간 표시). 손상 판정 = 파일이 존재하되 SHA1이 기대값과 불일치 (silero_vad.onnx는 소형이라 기동 시 SHA1 검사 비용 무시 가능) |
| 다운로드 실패 | **멈춤** + [재시도] / [그래도 시작 (음성 인식 꺼짐)] |

## 3. 화면 상태 (4종)

같은 레이아웃이 상태에 따라 변한다 (목업 승인 완료):

1. **기본 로딩**: 불확정(indeterminate) 바 흐름 애니메이션 + 단계별 상태 텍스트.
2. **VAD 다운로드**: 바가 확정(determinate) 진행률로 전환, `47% · 8초 남음` 형식 메타 표시.
3. **서버 연결 실패**: 바 danger 색 전환, 에러 문구("서버에 연결할 수 없습니다. 서버가 켜져 있는지 확인해 주세요."), [재시도(primary)] [그래도 시작(ghost)].
4. **다운로드 실패**: 에러 문구("VAD 모델을 내려받지 못했습니다. 네트워크 연결을 확인해 주세요."), [재시도] [그래도 시작 (음성 인식 꺼짐)].

재시도는 실패한 단계부터 재개한다. "그래도 시작"은 메인으로 진입하며, 서버 문제는 기존처럼 메인 설정 탭에서 조치하는 흐름을 유지한다.

## 4. 시스템 구조

새 코드는 `Assets/Scripts/ProjectLucia/Intro/` (네임스페이스 `ProjectLucia.Intro`). 기존 `Assets/Scripts/Intro/IntroController.cs`(네임스페이스 `Intro`)는 삭제.

### 구성 요소

| 컴포넌트 | 종류 | 책임 |
|---|---|---|
| `IntroFlowController` | MonoBehaviour | 오케스트레이터. 체크 단계 순차 실행 코루틴 1개 소유, 실패 시 멈춰 버튼 입력 대기, 재시도 시 실패 단계부터 재개. 완료 시 페이드아웃 후 `MainScene` 로드 |
| `IntroView` | MonoBehaviour | UI 표현 전담(로직 없음). 상태 텍스트, 바 모드 전환(불확정 애니 ↔ 확정 %), 버튼 표시/숨김, 페이드인/아웃 |
| `IntroStepModel` | 순수 C# (asmdef 분리) | 단계 정의·상태 전이·실패 종류별 문구/버튼 구성 결정. EditMode 테스트 대상 |
| `FileDownloadService` | 공용 서비스 | `AudioModelDownloader`에서 다운로드 코어(리다이렉트 해석 → 다운로드 → SHA1 검증 → 5xx 재시도) 추출. 인트로 자동 다운로드와 메인 씬 수동 다운로드가 공유 |

### 실행 흐름

```
페이드인 → ① 설정 로드 (PlayerPrefs, 동기)
        → ② 서버 /health 1회 (timeout 3s) — 실패 시 상태 3 멈춤
        → ③ VAD 파일 확인 (순수 경로 체크, MicrophoneRecord 의존 제거)
             없음/손상 → FileDownloadService 자동 다운로드 — 실패 시 상태 4 멈춤
        → 완료 → 페이드아웃(0.3s) → MainScene
```

### 부수 정리

- `MySQLManager.CheckServerHealth()` 삭제 — 호출처가 인트로뿐임을 확인함.
- `SettingData.IsIntroSql` 삭제 — 인트로 밖에서 읽는 곳 없음. 헬스 결과는 `IsIntroServer`로 단일화.
- `Update()` 매 프레임 `TransparentApp.SetWindows()` → 시작 시 1회로 정리 (플랜 단계에서 안전성 실측).
- VAD 존재 확인은 `MicrophoneRecord.IsExistedVadFind()` 의존 대신 순수 경로 헬퍼로 (`SettingData.VadModelPath` 설정 동작은 보존).
- `AudioModelDownloader`는 공용 코어 위의 얇은 UI 래퍼로 리팩터링.

## 5. 씬 재구축 (에디터 1회 베이크)

메인 씬 5차 공사의 "에디터 씬 = 실제 앱" 원칙을 따른다. 에디터 메뉴 베이크 스크립트를 만들어 IntroScene에 1회 실행:

- **구식 전부 삭제**: VideoPlayer, 캐릭터 Image, `Loding` 아이콘, 구 Status 텍스트, Dropdown/Template 잔재. 직계 `Find` 금지, 전수 탐색(베이크 함정 3번 교훈 — [[lucia-scene-bake-graduation]]).
- **새 계층 생성**: `Canvas > IntroRoot(CanvasGroup) > 타이틀(PROJECT / LUCIA) · 프로그레스 바(track+fill) · 상태 텍스트 · 버튼 행(평소 비활성)`.
- **스프라이트는 `Assets/UI/Baked/` 영속 에셋 참조** (`RoundedControl.png` 등) — `Sprite.Create` 파괴 함정(1번) 원천 회피, 에디터에서도 실제 모습 보임.
- 신규 GameObject 위주 직접 직렬화 — 프리팹 Record 함정(2번) 해당 없음.
- 베이크 스크립트 self-check: 결선 null 0건, 구식 오브젝트 잔존 0건 확인 후 저장.
- TMP 폰트·색은 메인 씬과 동일 에셋·UiTheme 토큰 사용.

## 6. 삭제 목록

| 대상 | 처리 |
|---|---|
| `Assets/Scripts/Intro/IntroController.cs` | 삭제 (새 구조로 대체) |
| `Assets/Videos/intro_start·loop·end.webm` (3개) | 파일 삭제 |
| `MySQLManager.CheckServerHealth()` | 삭제 |
| `SettingData.IsIntroSql` | 삭제 |
| 로딩 아이콘 스프라이트 시퀀스 | 참조 제거. 파일은 타 사용처 확인 후 미사용이면 삭제 |
| `lucia_intro_*.png` 캐릭터 6종 | 파일 보존, 씬 참조만 제거 |

## 7. 테스트 전략

- 새 순수 로직 asmdef `ProjectLucia.Intro` + `Assets/Tests/EditMode/Intro` 테스트 어셈블리 (Layout/Audio 기존 패턴).
- **IntroStepModel**: 단계 성공/실패 → 전이·멈춤 판정, 실패 종류별 문구·버튼 구성, 재시도 재개 지점.
- **다운로드 코어 순수 함수**: SHA1 판정, URL 폴백 조립(`?download=1`), 5xx 백오프 결정, 남은 시간 계산.
- **회귀**: 기존 클라 EditMode 테스트 전체(173건) 통과 유지 — 특히 `AudioModelDownloader` 리팩터링 이후.
- 실기동 스모크(빌드에서 인트로 → 메인 진입, 실패 상태 재현)는 수동 항목.

## 8. 범위 밖

- 메인 씬 UI 변경 (이미 완료된 공사 유지)
- 서버 측 변경 일절 없음 (`/health` 계약 그대로)
- 인트로 씬 폐지·오버레이 통합 (검토 후 기각 — MainScene 기동 순서 리스크)
