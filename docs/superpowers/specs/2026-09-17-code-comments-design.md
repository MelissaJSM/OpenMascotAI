# 코드 주석 전면 보강 — 설계·스타일 가이드 (2026-09-17)

## 1. 목적

깃허브에 공개했을 때 처음 보는 사람이 파일을 열어 "이게 뭐지?"를 겪지 않게 한다.
서버(`OpenMascotAI_Server/Core`, `openmascotai.py`, `Ui/web`)와 클라이언트(`Assets/Scripts/OpenMascotAI`)의
모든 소스 파일에 **파일 헤더(한/영 병기)** 와 **클래스·함수 단위 설명(한국어)** 을 채운다.
코드는 한 글자도 바꾸지 않는다 — `scripts/comments/verify_comment_only.py`가 이를 증명한다.

## 2. 현황(2026-09-17)

| 영역 | 파일 | 줄 | 헤더 | 설명 빠진 선언 |
|---|---|---|---|---|
| 서버 Core (py) | 133 | 22,878 | 100% | 함수·클래스 505 / 1,221 |
| 클라 Scripts (cs) | 398 | 60,664 | 2 / 398 | 약 1,343 / 3,118 |
| 웹 UI (js/html/css) | 26 | 5,591 | 미조사 | 미조사 |

기존 주석은 "왜 이렇게 했는가"를 적은 한국어 주석이며 그대로 살린다. 내부 스펙 참조(`스펙 2026-09-02 §2-1` 꼴, 728곳)는
스펙 파일이 저장소 `docs/superpowers/specs/`(루트·서버·클라 각각)에 있으므로 유지한다.

## 3. 범위

포함: `OpenMascotAI_Server/Core/**/*.py`(tests 제외), `OpenMascotAI_Server/openmascotai.py`,
`OpenMascotAI_Server/Ui/web/**/*.{js,html,css}`, `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/**/*.cs`(Tests·ThirdParty 제외, Editor 포함).

제외: `Lib/`(서드파티 원본), 테스트, `devtools/`, `scripts/`, `ThirdParty/VAD`, `.meta` 파일.

## 4. 스타일 규칙

### 4-1. 공통 원칙
- **무엇·왜·누가 부르는가**를 쓴다. 코드를 되풀이하는 주석("i를 1 더한다", "리스트를 만든다")은 쓰지 않는다.
- 이름만 봐도 자명한 한 줄짜리 getter·trivial 생성자는 한 줄 요약이면 충분하다. 억지로 인자 목록을 붙이지 않는다.
- 이미 있는 주석은 삭제·재작성하지 않는다. 틀린 사실이 분명할 때만 고치되, 고친 곳을 보고서에 적는다.
- 스펙 참조는 그대로 두되, 참조만 있고 설명이 없는 곳은 스펙 없이도 읽히도록 한 문장을 앞에 붙인다.
  예) `# 스펙 §4` → `# 도구 대기 중 클라 타이머가 조기 발화하지 않도록 하트비트를 보낸다(스펙 §4).`
- 스레드·수명·취소 조건처럼 호출자가 지켜야 할 계약은 반드시 적는다(메인스레드 전용, 재진입 불가, ct 취소 시 예외 등).
- 문장은 한국어 평서문. 코드 식별자·프로토콜 op 이름·파일명은 원문 그대로.
- **코드 변경 금지**: 공백·import 순서·줄바꿈·문자열 리터럴도 건드리지 않는다. 주석·docstring·`///` 추가만 허용.
- 한국어 주석은 i18n 게이트가 검사하지 않는다(docstring·주석은 스캔 제외 확인됨). 그러나 주석 안에 `loc-ignore`·`loc-key` 단어를 새로 넣지 않는다(스캐너가 같은 줄의 리터럴 판정에 쓴다).

### 4-2. 파이썬 파일 헤더
기존 배너를 유지하고, 한국어 설명 아래에 `# EN:` 줄을 추가한다. 배너가 없는 파일은 같은 형식으로 신설한다.

```python
# ──────────────────────────────────────────────────────────────────────────────
# Core/jarvis/turn.py
# 자비스 모드 — 도구 왕복 루프(도구 배치 처리·클라 왕복·서버 실행 도구·비스트리밍/스트리밍 턴).
# chat.py의 handle_chat → _handle_chat_body가 _run_jarvis_chat[_streaming]을 부른다.
# EN: Jarvis-mode tool loop — batches tool calls, round-trips client-executed tools, runs server tools,
#     and drives both streaming and non-streaming turns. Entered from handlers/chat.py.
# ──────────────────────────────────────────────────────────────────────────────
```

`# EN:` 은 1~3줄. 파일의 역할·진입점·짝 파일을 담는다. 한국어 부분에 진입점(누가 부르는지)이 없으면 한국어 줄도 보강한다.

### 4-3. 파이썬 docstring
- 모든 `def`·`async def`·`class`에 docstring. 한 줄 요약 문장으로 시작.
- 인자·반환·예외는 **이름만으로 알 수 없을 때만** 아래 형식으로:
```python
def acquire_slot(self, req_id: str, timeout: float) -> bool:
    """LLM 슬롯을 하나 잡는다. 다른 요청이 쓰는 중이면 timeout까지 기다린다.

    req_id: 회계용 요청 id(취소 창과 대응). 같은 id의 재호출은 즉시 True.
    반환: 잡았으면 True. 시간 초과·취소면 False(예외 없음).
    스레드: asyncio 루프에서만 부른다.
    """
```
- 모듈 상단 상수는 이미 있는 스타일(상수 위 `#` 주석)로 뜻·단위·왜 그 값인지.
- 프라이빗 헬퍼(`_foo`)도 예외 없이 docstring.

### 4-4. C# 파일 헤더
파일 맨 위(using 앞)에 신설:
```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Jarvis/IJarvisHost.cs
// 순수 어셈블리(OpenMascotAI.Jarvis)가 Unity 세계에 기대는 기능의 인터페이스. 구현은 JarvisHost(MonoBehaviour).
// EN: Host interface that the pure Jarvis assembly uses to reach Unity (confirm UI, clipboard, capture, toasts).
//     Implemented by JarvisHost; faked in EditMode tests.
// ──────────────────────────────────────────────────────────────────────────────
```
partial 파일은 "어느 클래스의 어떤 조각인지"를 헤더에 쓴다(예: `SettingsWindow.Tabs.cs — SettingsWindow의 탭 전환 조각`).

### 4-5. C# 선언 주석
- `class`·`struct`·`interface`·`enum`·메서드·프로퍼티·public/internal 필드·`[SerializeField]` 필드에 `/// <summary>`.
- private 필드는 뜻이 이름으로 안 보일 때만 `///` 또는 줄 끝 `//`.
- Unity 콜백(`Awake`/`Start`/`Update`/`OnDestroy`)도 "이 클래스에서 무엇을 하는지" 한 줄.
- `<param>`·`<returns>`는 4-3과 같은 기준으로 필요할 때만. 스레드·메인스레드 조건은 summary 본문에.
- 인라인 줄 주석은 Win32/IL2CPP 우회·상태기계·경합 처리·좌표 계산처럼 읽어서 바로 안 보이는 블록에만.

### 4-6. 웹 UI(JS/HTML/CSS)
- JS 파일 헤더는 4-4와 같은 `//` 배너. 각 `function`·화살표 함수 상수·클래스에 `/** … */` JSDoc 한 줄 이상.
- `index.html`은 `<!-- -->`로 상단 배너 1개와 탭 구역 경계 표시.
- `style.css`는 상단 배너와 구역 경계(`/* ── 탭: LLM ── */`).

## 5. 진행 방식

1. 브랜치 `chore/code-comments`.
2. 게이트 `scripts/comments/verify_comment_only.py`(기준 `main`)를 먼저 만든다 — 통과·실패 자가 테스트 완료.
3. 패키지 단위로 서브에이전트 병렬 투입(서버 16묶음·클라 약 20묶음·웹 1묶음). 각 에이전트는 이 문서 §4를 읽고 자기 묶음만 만진다.
4. 묶음 완료마다 게이트 → 커밋(`docs(comments): <묶음>`).
5. 전체 완료 후: 서버 `pytest`(기준 2407+), 클라 배치 컴파일 `error CS` 0 + EditMode, `python -m pytest scripts/i18n`.
6. 루트 README에 "코드 읽는 법" 절 추가: 배너 형식·`# EN:`·스펙 참조 → `docs/superpowers/specs/` 규칙.

## 6. 완료 기준
- 범위 안 모든 파일에 헤더(한/영) 존재.
- 파이썬 def/class docstring 누락 0, C# 선언 `///` 누락 0(4-5 기준), JS 함수 JSDoc 누락 0.
- 게이트 3종 + verify_comment_only 통과.

## 7. 진행 상태(2026-09-17)

- 서버 Core 10묶음·웹 UI 2묶음·클라 18묶음 전부 완료, 묶음마다 `verify_comment_only` 통과 후 커밋(브랜치 `chore/code-comments`, 559파일 +9,202/−374).
- 전체 게이트: 557파일 `OK — 주석 외 변경 없음`. 서버 pytest 2498 passed·2 skipped. i18n 44 passed.
- 커버리지: 파이썬 def/class 1,234개 중 docstring 없는 5개는 한 줄 몸통(위 `#` 주석으로 대체, §4-3). C# 397파일 전부 헤더·EN 있음, 선언 `///` 누락 잔여 72건은 메서드 안 지역 함수(`Must` 등)·partial 재선언이라 대상 밖. JS 306 함수 중 JSDoc 없는 1건은 함수 내부 화살표.
- 사실 오류 정정(주석만): `emotion/onnx_device.py` 헤더의 TTS 언급, `llm/client.py` 잘못 붙은 꼬리 주석, `InstructionController` GitHub→GitBook, `ToggleManager`·`CharacterMappingController.AutoGenerate`·`WindowTools` 엇갈린 summary 3곳, `GuideDocument` 낡은 summary, `WindowResizeGrip` "처리 예정" 문구, `SnippingOverlay` 옛 경로 주석.
- 작업 중 교훈: Edit 도구가 `new_string` 끝 공백을 지우고(`= "x"`→`="x"`), CRLF 파일을 LF로 저장하며, 유니코드 이스케이프를 푼다 — 게이트가 셋 다 잡았다. 한 줄 몸통 선언은 `///`·docstring 대신 위 `#`/`//`.
- 클라 배치 컴파일 `error CS` 0·주석 경고(CS1587/1591) 0, EditMode 2026/2027(실패 1 = 서드파티 기존 `OrtUnityEnvTest.GetOrtLibPathExists`). main ff 병합 완료.
