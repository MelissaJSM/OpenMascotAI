# 대화 세션 2부(클라이언트·웹 UI·설명서) 구현 계획 (2026-10-08)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 스펙 `docs/superpowers/specs/2026-10-08-chat-sessions-design.md`의 §6 클라이언트(로그 창 왼쪽 대화 목록·세션 RPC·새 대화 문구), §7 웹(기억 탭 대화 세션 카드·내보내기 세션 드롭다운), §8 설명서, §10 클라 게이트를 구현한다. 서버(1부)는 main에 병합돼 있다(22a40a40).

**Architecture:** 순수 규칙(`Server.Protocol` asmdef: `SessionListView`·`SessionSupportProbe`·`LogLiveView` 세션 오버로드·`NewConversationRequest` created 판정·`Layout/LogDeletePrompt` 세션 모드)을 EditMode 테스트로 먼저 굳히고, 그 위에 와이어 DTO·`ServerClient.SessionRpc`(로그 RPC와 같은 `RegisterPending` 상관)·`LogController.Sessions`(패널 배선·목록·전환·새로·이름·삭제·푸시 반영·구버전 판정)·`SessionRowBuilder`(코드 생성 행)를 얹는다. 씬은 새 베이커 `LogSessionPaneBaker`(멱등·SelfCheck)가 굽고, 새 대화 확인 카드 문구는 작은 베이커 `NewConversationCardBaker`가 다시 굽는다(`ServerFeatureUiBaker`는 보관용이라 Bake 금지, Verify만). 웹은 `memory.js`에 카드를 더하고 `chat_export.js`에 드롭다운을 더하며, 문서는 ko/en 6곳을 고친다.

**Tech Stack:** Unity 6000.3.5f2(C#, TMP, uGUI, InputSystem), NUnit EditMode, 웹 ES 모듈(JS, `t()` i18n), pytest(정적 계약 테스트·i18n 게이트·설명서 검사), Python 3.13(conda `ProjectLucia`).

---

## 0. 공통 규칙

- 저장소 루트 `C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI`. 클라이언트 `OpenMascotAI_Client/`(스크립트 루트 `Assets/Scripts/OpenMascotAI/`, 네임스페이스 = 폴더), 서버 `OpenMascotAI_Server/`, 문서 `docs/manual/{ko,en}/`.
- **브랜치**: `feature/chat-sessions-client`(main 22a40a40에서). 커밋 메시지는 `feat(client): …`/`feat(web): …`/`docs(manual): …`/`docs(spec): …` 꼴 + 끝에 `Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>`. 저장소 루트의 추적 안 된 `result.json`은 커밋하지 않는다.
- **파이썬**은 반드시 `C:\Users\RPIO_DEV_EX\.conda\envs\ProjectLucia\python.exe`(시스템 python에는 pytest가 없다). 서버 pytest는 `OpenMascotAI_Server/`에서, i18n 게이트·설명서 검사는 저장소 루트에서.
- **Unity 배치**: 에디터가 프로젝트를 열고 있으면 배치 실행이 실패한다(`OpenMascotAI_Client/Temp/UnityLockfile`이 있으면 열려 있는 것 — 사용자에게 닫아 달라고 보고하고 멈춘다). 모든 Unity 실행은 아래 PowerShell 함수로(무거운 작업은 CPU를 제한한다 — PC WHEA 멈춤 이력):

```powershell
function Invoke-Unity([string[]]$UnityArgs, [int]$TimeoutMin = 40) {
  $exe = "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe"
  $proj = "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client"
  if (Test-Path "$proj\Temp\UnityLockfile") { throw "Unity 에디터가 프로젝트를 열고 있다 — 닫은 뒤 다시" }
  $p = Start-Process -FilePath $exe -ArgumentList (@("-batchmode", "-projectPath", $proj) + $UnityArgs) -PassThru
  $p.ProcessorAffinity = 0xFFF; $p.PriorityClass = "BelowNormal"
  if (-not $p.WaitForExit($TimeoutMin * 60000)) { Stop-Process -Id $p.Id -Force; throw "Unity 시간 초과" }
  return $p.ExitCode
}
```

  - 컴파일만: `Invoke-Unity @("-quit", "-logFile", "$proj\Logs\<이름>.log")` → `Select-String "error CS" Logs\<이름>.log` 0건.
  - EditMode: `Invoke-Unity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$proj\Logs\<이름>.xml", "-logFile", "$proj\Logs\<이름>.log")` (+ `"-testFilter", "<정규식>"`로 일부만). 결과는 XML의 `<test-run … total= passed= failed=`를 읽는다. **기준선: 실패 1건 `OrtUnityEnvTest.GetOrtLibPathExists`(서드파티 기존)** 외 실패 0. 전체 건수는 Task 1 Step 0에서 main 기준으로 한 번 재어 기록한다(2026-10-06 기록 3126/3127).
  - 베이커: `Invoke-Unity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.<클래스>.<Bake|Verify>", "-logFile", "$proj\Logs\<이름>.log")` → 로그에 `OK`/`VERIFY OK`, 예외 없음.
  - 빌드: `Invoke-Unity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.PlayerBuild.Win64", "-buildDir", "<스크래치>\build", "-logFile", "$proj\Logs\<이름>.log")` → 로그 끝 `Build succeeded`(IL2CPP, 3분쯤). 스크래치 경로가 길어 260자를 넘기면 `%TEMP%\omabuild`에 `mklink /J` 정션을 걸어 그 경로를 준다.
- **씬은 베이커로만 바꾼다.** 손으로 `MainScene.unity`를 고치지 않는다. **`ServerFeatureUiBaker.Bake`·`SettingsLayoutBaker.Bake`·옛 행 베이커는 돌리지 않는다**(2026-10-07 설정 탭 재정리 뒤 재실행 금지 — Verify만). 씬에 굽는 TMP 글자 크기는 `UiTheme` 토큰만(`SceneFontScaleTests` 게이트; FontCaption 13은 런타임 생성 행 전용이라 씬에는 안 쓴다).
- **i18n(클라)**: 화면에 보이는 새 한국어는 `Loc.T`/`Loc.F`로 감싸고, 상수로 두는 문구는 선언 줄에 `// loc-key`, 화면에 안 보이는 한국어(로그·오브젝트 이름)는 `// loc-ignore`. `Editor/`는 스캐너가 보지 않고, 씬에 구운 문구는 `sync`가 씬에서 키로 모은다. 명령: 저장소 루트에서 `python scripts\i18n\i18n_scan.py sync` → `missing client` → `fill client <json>` → `python -m pytest scripts/i18n -q`(44건 통과 기준).
- **i18n(웹)**: 새 문구는 `t()`로, 서버가 보내는 문구는 `tMsg(out, "error")`/`tErr(err)`. `sync` → `missing web` → `fill web <json>`. `Ui/web/i18n/en.json`·`Assets/Resources/Localization/en.json`은 도구로만 바꾼다(손 편집 금지).
- 새 파일 머리글은 저장소 관례(한국어 설명 + `EN:` 요약 줄), 공개 멤버에는 `/// <summary>`.
- 글래스·홀로그램 폴더, `OpenMascotAI_Server/data/`, `Lib/`, `Builds/`(사용자 빌드)는 건드리지 않는다. 사용자 PC를 쓰는 중일 수 있다 — 화면을 만지는 조작(Task 5 캡처) 전에는 입력 유휴 60초를 확인한다.
- 서버 계약(1부가 보장): `session_list_result{ok, current_session_id, sessions:[{id,title,created_at,updated_at,count}], error}`, `session_switch_result{ok, session_id, error}`, `session_rename_result{ok, title, error}`, `session_delete_result{ok, current_session_id, error}`(실패면 int 0·문자열 ""), `new_conversation_result{ok, boundary_log_id, session_id, created}`(실패면 0·false), `log_query_result.session_id`, `log_added.log.session_id`, `GET/POST /api/sessions`, `POST /api/sessions/{id}/switch`, `PUT /api/sessions/{id}`{title}, `DELETE /api/sessions/{id}`, `GET /api/logs/export?session=`. 모든 HTTP 응답은 `{ok, error[, error_i18n], …}`.

**스펙과 다르게 가는 것(코드 사실 때문 — Task 0이 스펙에 적는다)**

1. 창 최소 폭은 "560 → 740"이 아니라 **툴바가 밀린 만큼** 늘린다(하한 744 = 560 + 176 + 8). 씬에는 `DraggableWindow.MinSize`와 `WindowResizeGrip.MinSize`가 **둘 다** 560이라 둘 다 바꾼다. 이렇게 하면 `LogToolbarBaker.Verify`의 최소 폭 계산이 전과 똑같이 유지된다.
2. 이름 바꾸기 입력칸은 처음부터 만드는 `TMP_InputField`가 아니라 **툴바 검색 칸(`SearchField`)을 런타임에 복제**한다(스킨·캐럿·Text Area·폰트가 따라온다).
3. 트레이 확인 카드 문구 재베이크는 `ServerFeatureUiBaker`가 아니라 **새 `NewConversationCardBaker`**(본문 문구만 다시 굽는다)로 한다 — `ServerFeatureUiBaker`는 2026-10-07 설정 탭 재정리 뒤 Bake 금지(보관용). `ServerFeatureUiBaker.Verify`는 그대로 게이트다.
4. 구버전 서버 판정은 **순서 규칙만** 쓴다(`log_query_result` 뒤 2초 안에 `session_list_result` 없음). `session_list`의 10초 RPC 타임아웃은 "구버전"이 아니라 `대화 목록을 읽지 못했어요` 안내로 끝낸다(턴이 길어 둘 다 늦는 경우를 구버전으로 오판하지 않게). 늦게라도 `session_list_result`가 오면 판정을 되돌린다.
5. 실패 안내는 `ErrorCharacterAction`의 새 코드 1005(전환)·1006(이름)·1007(삭제)로(기존 1003/1004는 로그 삭제 문구라 뜻이 다르다).
6. `log.png` 재촬영은 새 진단 인자 `-logwindow`(`-settingstab`과 같은 계열)로 **스크래치에만** 찍고, 실제 대화 내용이 찍히므로 `docs/manual` 교체는 사용자 확인 뒤에 한다(Task 5).
7. §7의 DB 브라우저 `sessions` 안내는 1부 Task 8에서 이미 끝났다(웹 JS 변경 없음).

## 1. 파일 구조

| 파일 | 책임 |
|---|---|
| `Assets/Scripts/OpenMascotAI/Server/Protocol/SessionListView.cs` (신규) | `SessionEntry`(행 모델), `SessionListView`(정렬·제목·시각·캡션·푸시 반영·문구), `SessionSupportProbe`(구버전 판정) |
| `Server/Protocol/LogLiveView.cs` (수정) | `ShouldAppend(knownIds, id, sessionId, currentSessionId)` 오버로드 |
| `Server/Protocol/NewConversationRequest.cs` (수정) | `AlreadyNew`, `OutcomeFor(ok, created)`, `ParseCreated(json)`, 새 문구 |
| `Layout/LogDeletePrompt.cs` (수정) | 세션 삭제 모드(`BeginSession`·`DeleteSession`·`SessionMessage`) |
| `Server/WirePayloads.cs`·`Server/LogData.cs` (수정), `Server/SessionReply.cs` (신규) | 세션 op DTO, `LogData.session_id`, `LogQueryResult.session_id`, `NewConversationResult.session_id/created`, 콜백용 응답 모델 |
| `Server/ServerClient.SessionRpc.cs` (신규), `ServerClient.Protocol.cs`·`.Features.cs`·`.LogRpc.cs`·`LogRpcClient.cs` (수정) | `RequestSessionList/Switch/Rename/Delete`, 수신 분기, created 판정 전달, `log_query_result.session_id` |
| `Live2D/ActionManager.cs` (수정) | 오류 코드 1005~1007 문구 |
| `GUI/Log/SessionRowBuilder.cs` (신규) | `SessionRowId`(행 컴포넌트), 행 생성·현재 표시·이름 바꾸기 입력칸 |
| `GUI/Log/LogController.Sessions.cs` (신규), `LogController.cs`·`.Live.cs`·`.Deletion.cs` (수정) | 패널 배선·목록·전환·새로·이름·삭제·푸시·구버전 판정·잠금, 우클릭·Enter 폴링·열기/닫기 연동 |
| `GUI/Bootstrap/UiRuntimeBootstrap.Windows.cs`·`.DebugArgs.cs`·`UiRuntimeBootstrap.cs` (수정) | `BindSessionPane` 배선, `-logwindow` 진단 인자 |
| `Editor/LogSessionPaneBaker.cs`·`Editor/NewConversationCardBaker.cs` (신규), `Editor/LogToolbarBaker.cs` (수정) | 씬 베이크(패널·버튼·스크롤·구분선·툴바/채팅 이동·최소 폭), 카드 본문 재베이크, 공용 상수·헬퍼 공개 |
| `Assets/Tests/EditMode/Server/SessionListViewTests.cs` (신규), `LogLiveViewTests.cs`·`NewConversationRequestTests.cs`·`Tests/EditMode/Layout/LogDeletePromptTests.cs` (수정) | 순수 규칙 테스트 |
| `OpenMascotAI_Server/Ui/web/js/tabs/memory.js`·`tabs/sql/chat_export.js` (수정), `tests/manager/test_web_ui_static.py` (수정) | 대화 세션 카드, 내보내기 세션 드롭다운, 정적 계약 |
| `Assets/Resources/Localization/en.json`·`Ui/web/i18n/en.json` (도구가 수정) | 번역 표 |
| `docs/manual/{ko,en}/client/guide.md`·`server/memory.md`·`faq.md`·`privacy.md`·`server/maintenance.md` (수정) | 설명서 |
| `docs/superpowers/specs/2026-10-08-chat-sessions-design.md` (수정) | Task 0 보정 |

---

### Task 0: 브랜치·기준선·스펙 보정

**Files:**
- Modify: `docs/superpowers/specs/2026-10-08-chat-sessions-design.md`

- [ ] **Step 1: 브랜치**

```bash
cd C:/Users/RPIO_DEV_EX/Documents/GitHub/OpenMascotAI && git checkout -b feature/chat-sessions-client main && git log --oneline -1
```
Expected: `22a40a40 chore(server): 대화 세션 마무리 …`.

- [ ] **Step 2: EditMode 기준선 측정(main 상태)**

```powershell
Invoke-Unity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$proj\Logs\sessions_baseline.xml", "-logFile", "$proj\Logs\sessions_baseline.log")
Select-String -Path "$proj\Logs\sessions_baseline.xml" -Pattern '<test-run ' | Select-Object -First 1
```
Expected: `failed="1"`(OrtUnityEnvTest)만. `total`·`passed` 수를 보고에 적는다(이 계획의 "기준선").

- [ ] **Step 3: 스펙 §6-1 창 최소 폭 문장**

찾을 글:
```
- `DraggableWindow.MinSize.x`를 560 → 740으로(직렬화 값, 베이커가 쓴다).
```
바꿀 글:
```
- 창 최소 폭: 씬의 `DraggableWindow.MinSize.x`와 `WindowResizeGrip.MinSize.x`(둘 다 560)를 **툴바가 밀린 만큼** 늘린다(하한 744 = 560 + 176 + 8). 베이커가 첫 베이크 때 "밀린 폭"을 재서 더하므로 `LogToolbarBaker.Verify`의 최소 폭 계산은 전과 같다(2026-10-08 2부 계획).
```

- [ ] **Step 4: 스펙 §6-2 이름 바꾸기 입력칸**

찾을 글(줄바꿈 포함 그대로):
```
  `BeginRename(row, onDone)`이 제목 TMP 자리에 런타임 생성 `TMP_InputField`(한 줄, 40자, 서식 끔)를 올린다 — Enter(onSubmit 또는
  원시 키 폴링, 검색 칸과 같은 이유)로 확정, `onDeselect`·포커스 상실로 취소.
```
바꿀 글:
```
  `BeginRename(row, template, …)`이 툴바 검색 칸(`SearchField` — 스킨·캐럿·Text Area를 가진 `TMP_InputField`)을 런타임에 복제해 제목 TMP
  자리에 올린다(한 줄, 40자, 서식 끔, 안내 문구 비움; 처음부터 만드는 입력칸은 TMP 구조가 깨지기 쉽다) — Enter(onSubmit 또는
  원시 키 폴링, 검색 칸과 같은 이유)로 확정, `onDeselect`·포커스 상실로 취소.
```

- [ ] **Step 5: 스펙 §6-2 트레이 카드 재베이크·열 때 동작·실패 안내**

찾을 글:
```
  `ServerFeatureUiBaker`가 굽고 씬 번역기가 번역하므로, 상수를 "지금 대화는 목록에 남고 새 대화를 시작해요. 로그 창에서 언제든
  돌아올 수 있어요."로 바꾸고 베이커를 다시 돌린다.
```
바꿀 글:
```
  `ServerFeatureUiBaker`가 구웠고 씬 번역기가 번역하므로, 상수를 "지금 대화는 목록에 남고 새 대화를 시작해요. 로그 창에서 언제든
  돌아올 수 있어요."로 바꾸고 **새 `Editor/NewConversationCardBaker`**(카드 본문 문구만 다시 굽는다)를 돌린다 — `ServerFeatureUiBaker`는
  2026-10-07 설정 탭 재정리 뒤 Bake 금지(보관용)라 `Verify`만 게이트로 쓴다.
```

찾을 글:
```
  - 열 때: `LoadFromServer()`와 함께 `LoadSessions()`. 닫을 때 행 제거·상태 초기화. 재연결(`ReloadIfOpen`)도 둘 다.
```
바꿀 글:
```
  - 열 때: `LoadFromServer()`와 함께 `LoadSessions()`. 닫을 때 행 제거·상태 초기화. 재연결(`ReloadIfOpen`)도 둘 다. 검색(`Search`)은 로그만
    다시 읽는다. 실패 안내는 `ErrorCharacterAction`의 새 코드 1005(전환)·1006(이름)·1007(삭제)로(1003/1004는 로그 삭제 문구).
```

- [ ] **Step 6: 스펙 §6-3 순수 로직 목록에 추가**

찾을 글:
```
- `Server/Protocol/LogLiveView.cs`: `ShouldAppend(knownIds, id, sessionId, currentSessionId)` 오버로드 — 둘 다 0보다 크고 다르면 false.
```
바꿀 글:
```
- `Server/Protocol/LogLiveView.cs`: `ShouldAppend(knownIds, id, sessionId, currentSessionId)` 오버로드 — 둘 다 0보다 크고 다르면 false.
- `Server/Protocol/SessionListView.cs`의 `SessionSupportProbe`(순수): `Sent()`·`LogQueryArrived(now)`·`Answered()`·`IsUnsupported(now)` — §6-5의
  순서 규칙을 시각으로 판정한다. `NewConversationRequest.ParseCreated(json)`: 원문 JSON에 `"created"` 키가 있고 값이 false일 때만 false.
```

- [ ] **Step 7: 스펙 §6-5 타임아웃 문장**

찾을 글:
```
안 오면 구버전으로 본다(그때만 패널에 안내 한 줄 "이 서버는 대화 목록을 지원하지 않아요"를 보이고 `NewButton`을 숨긴다; 10초
RPC 타임아웃은 안전망).
```
바꿀 글:
```
안 오면 구버전으로 본다(그때만 패널에 안내 한 줄 "이 서버는 대화 목록을 지원하지 않아요"를 보이고 `NewButton`을 숨긴다). `session_list`의
10초 RPC 타임아웃은 "구버전"이 아니라 "대화 목록을 읽지 못했어요" 안내로 끝낸다(긴 턴 뒤에 둘 다 늦는 경우를 오판하지 않게 — 2부 계획).
늦게라도 `session_list_result`가 오면 판정을 되돌려 목록을 보인다.
```

- [ ] **Step 8: 스펙 §8 표의 log.png 행**

찾을 글:
```
| `docs/manual/ko/images/client/log.png` | 무인 캡처로 재촬영 시도(클라 실빌드 무인 캡처 요령) |
```
바꿀 글:
```
| `docs/manual/{ko,en}/images/client/log.png` | 새 진단 인자 `-logwindow`(`UiRuntimeBootstrap.DebugArgs`, `-settingstab` 계열)로 스크래치에 무인 캡처. 실제 대화 내용이 찍히므로 설명서 이미지 교체는 사용자 확인 뒤(2부 계획 Task 5) |
```

- [ ] **Step 9: 커밋**

```bash
git add docs/superpowers/specs/2026-10-08-chat-sessions-design.md
git commit -m "docs(spec): 대화 세션 §6·§8 2부 보정 — 최소 폭·검색 칸 복제·카드 베이커·타임아웃·log.png

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>"
```

---
### Task 1: 순수 규칙(Server.Protocol·Layout) + EditMode 테스트

> 실행 완료(c0745aa5 + 품질 검토 후속 ca9e456e, 필터 EditMode 50/50). 후속에서 코드가 아래 본문과 달라진 점(코드가 정본): `TimeFormats` 배열 → 단일 `const string TimeFormat = "yyyy-MM-dd HH:mm:ss"`, `LogDeletePrompt.LastAnsweredSessionId`(세션 id 전용) 신설·`LastAnsweredId`는 로그 id 전용, `LogController.Deletion.DeleteAllLogs`에 `if (action != LogDeleteAction.DeleteAll) return;` 가드, 테스트 4건 추가.

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/SessionListView.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/LogLiveView.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/Protocol/NewConversationRequest.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/LogDeletePrompt.cs`
- Create: `OpenMascotAI_Client/Assets/Tests/EditMode/Server/SessionListViewTests.cs`
- Modify: `OpenMascotAI_Client/Assets/Tests/EditMode/Server/LogLiveViewTests.cs`, `NewConversationRequestTests.cs`, `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/LogDeletePromptTests.cs`

`Server.Protocol` asmdef는 엔진 참조가 없다(`noEngineReferences`) — `UnityEngine`을 쓰지 않는다. 새 `.cs`에는 Unity가 `.meta`를 만들어 준다(첫 배치 실행 때 생성 — 커밋에 `.meta`도 넣는다).

- [ ] **Step 1: 테스트 — `SessionListViewTests.cs`(새 파일)**

```csharp
using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>로그 창 대화 목록(스펙 2026-10-08 §6-3)의 순수 규칙 — 정렬·제목·시각·캡션·푸시 반영·구버전 판정.</summary>
    public class SessionListViewTests
    {
        static readonly DateTime Now = new DateTime(2026, 10, 8, 14, 30, 0);

        static SessionEntry S(int id, string updated, string title = "", int count = 0)
            => new SessionEntry { Id = id, Title = title, CreatedAt = updated, UpdatedAt = updated, Count = count };

        static List<int> Ids(List<SessionEntry> list) => list.ConvertAll(s => s.Id);

        [Test]
        public void Sort_NewestFirst_ThenHigherId()
        {
            var sorted = SessionListView.Sort(new[] { S(1, "2026-10-08 10:00:00"), S(3, "2026-10-08 12:00:00"), S(2, "2026-10-08 12:00:00") });
            CollectionAssert.AreEqual(new[] { 3, 2, 1 }, Ids(sorted));
        }

        [Test]
        public void Sort_DropsNullEntries_AndAcceptsNullInput()
        {
            var sorted = SessionListView.Sort(new SessionEntry[] { null, S(5, null), S(6, "2026-01-01 00:00:00") });
            CollectionAssert.AreEqual(new[] { 6, 5 }, Ids(sorted));   // updated_at 없음("")은 맨 뒤
            Assert.That(SessionListView.Sort(null), Is.Empty);
        }

        [Test]
        public void DisplayTitle_FallsBackToNewChat_AndTrims()
        {
            Assert.AreEqual(SessionListView.EmptyTitle, SessionListView.DisplayTitle(""));
            Assert.AreEqual(SessionListView.EmptyTitle, SessionListView.DisplayTitle("   "));
            Assert.AreEqual(SessionListView.EmptyTitle, SessionListView.DisplayTitle(null));
            Assert.AreEqual("게임 추천", SessionListView.DisplayTitle(" 게임 추천 "));
        }

        [Test]
        public void TimeLabel_Today_ThisYear_Older_Invalid()
        {
            Assert.AreEqual("14:02", SessionListView.TimeLabel("2026-10-08 14:02:11", Now));
            Assert.AreEqual("10/7", SessionListView.TimeLabel("2026-10-07 23:59:59", Now));
            Assert.AreEqual("2025-12-31", SessionListView.TimeLabel("2025-12-31 09:00:00", Now));
            Assert.AreEqual("", SessionListView.TimeLabel("not a time", Now));
            Assert.AreEqual("", SessionListView.TimeLabel(null, Now));
        }

        [Test]
        public void Caption_JoinsTimeAndCount_CountNeverNegative()
        {
            Assert.AreEqual("14:02 · 12", SessionListView.Caption("2026-10-08 14:02:00", 12, Now));
            Assert.AreEqual("0", SessionListView.Caption("bad", -3, Now));
        }

        [Test]
        public void Touch_MovesToTop_BumpsCount_UpdatesTime()
        {
            var list = SessionListView.Sort(new[] { S(1, "2026-10-08 10:00:00", count: 4), S(2, "2026-10-08 12:00:00", count: 1) });
            Assert.IsTrue(SessionListView.Touch(list, 1, "2026-10-08 13:00:00"));
            CollectionAssert.AreEqual(new[] { 1, 2 }, Ids(list));
            Assert.AreEqual(5, list[0].Count);
            Assert.AreEqual("2026-10-08 13:00:00", list[0].UpdatedAt);
            Assert.IsTrue(SessionListView.Touch(list, 1, null), "시각이 없으면 건수만 는다");
            Assert.AreEqual(6, list[0].Count);
            Assert.AreEqual("2026-10-08 13:00:00", list[0].UpdatedAt);
        }

        [Test]
        public void Touch_UnknownId_IsFalse_AndListUntouched()
        {
            var list = SessionListView.Sort(new[] { S(1, "2026-10-08 10:00:00", count: 4) });
            Assert.IsFalse(SessionListView.Touch(list, 9, "2026-10-08 13:00:00"));
            Assert.AreEqual(4, list[0].Count);
            Assert.AreEqual(-1, SessionListView.IndexOf(list, 9));
            Assert.AreEqual(0, SessionListView.IndexOf(list, 1));
        }

        [Test]
        public void Probe_OldServer_WhenNoListAnswerWithinGrace()
        {
            // 로그 창을 열 때 log_query와 session_list를 같이 보낸다 — 로그 응답 뒤 2초 안에 목록 응답이 없으면 구버전 서버(§6-5).
            var p = new SessionSupportProbe();
            p.Sent();
            Assert.IsTrue(p.Waiting);
            p.LogQueryArrived(10f);
            Assert.IsFalse(p.IsUnsupported(10f + SessionListView.OldServerGraceSec - 0.5f));
            Assert.IsTrue(p.IsUnsupported(10f + SessionListView.OldServerGraceSec));
        }

        [Test]
        public void Probe_NewServer_AnswersBeforeGrace()
        {
            var p = new SessionSupportProbe();
            p.Sent();
            p.LogQueryArrived(10f);
            p.Answered();
            Assert.IsFalse(p.Waiting);
            Assert.IsFalse(p.IsUnsupported(100f));
        }

        [Test]
        public void Probe_LateAnswer_ClearsTheVerdict()
        {
            // 판정 뒤에라도 목록 응답이 오면(DB가 느렸던 새 서버) 되돌린다.
            var p = new SessionSupportProbe();
            p.Sent();
            p.LogQueryArrived(0f);
            Assert.IsTrue(p.IsUnsupported(5f));
            p.Answered();
            Assert.IsFalse(p.IsUnsupported(5f));
        }

        [Test]
        public void Probe_IgnoresLogQuery_WhenNothingWasSent_OrAfterReset()
        {
            var p = new SessionSupportProbe();
            p.LogQueryArrived(10f);                      // 미연결 때의 합성 응답 — session_list를 보낸 적이 없다
            Assert.IsFalse(p.IsUnsupported(999f));
            p.Sent();
            p.LogQueryArrived(10f);
            p.Reset();                                   // 창을 닫았다
            Assert.IsFalse(p.Waiting);
            Assert.IsFalse(p.IsUnsupported(999f));
        }

        [Test]
        public void Probe_OnlyFirstLogQuerySetsTheDeadline()
        {
            // 검색으로 log_query를 또 보내도 처음 받은 로그 응답 기준 2초다.
            var p = new SessionSupportProbe();
            p.Sent();
            p.LogQueryArrived(10f);
            p.LogQueryArrived(11.5f);
            Assert.IsTrue(p.IsUnsupported(12f));
        }

        [Test]
        public void Texts_AreDistinct_AndTitleLimitMatchesServer()
        {
            Assert.AreEqual(40, SessionListView.TitleMaxChars);   // 서버 session_service.TITLE_MAX_CHARS
            CollectionAssert.AllItemsAreUnique(new[] { SessionListView.EmptyTitle, SessionListView.HintUnsupported, SessionListView.HintLoadFailed });
        }
    }
}
```

- [ ] **Step 2: 테스트 추가 — `LogLiveViewTests.cs` 끝(클래스 닫는 중괄호 앞)에**

```csharp
        [Test]
        public void SessionFilter_SkipsOtherSession_WhenBothKnown()
        {
            // 보고 있는 세션과 다른 세션의 푸시(웹에서 전환한 뒤 온 선톡 등)는 붙이지 않는다(스펙 2026-10-08 §6-2).
            Assert.IsFalse(LogLiveView.ShouldAppend(new int[0], 9, sessionId: 2, currentSessionId: 1));
            Assert.IsTrue(LogLiveView.ShouldAppend(new int[0], 9, sessionId: 1, currentSessionId: 1));
        }

        [Test]
        public void SessionFilter_IsIgnored_WhenEitherSideIsUnknown()
        {
            // 구버전 서버(session_id 없음 → 0)나 세션을 아직 모르는 창(0)은 예전 규칙 그대로.
            Assert.IsTrue(LogLiveView.ShouldAppend(new int[0], 9, sessionId: 0, currentSessionId: 1));
            Assert.IsTrue(LogLiveView.ShouldAppend(new int[0], 9, sessionId: 2, currentSessionId: 0));
        }

        [Test]
        public void SessionFilter_StillDedupes_AndRejectsInvalidId()
        {
            Assert.IsFalse(LogLiveView.ShouldAppend(new[] { 9 }, 9, sessionId: 1, currentSessionId: 1));
            Assert.IsFalse(LogLiveView.ShouldAppend(new int[0], 0, sessionId: 1, currentSessionId: 1));
        }
```

- [ ] **Step 3: 테스트 갱신·추가 — `NewConversationRequestTests.cs`**

`ConfirmCopy_MatchesTheSpec`의 본문 기대값을 바꾼다:
```csharp
            Assert.That(NewConversationRequest.ConfirmBody,
                Is.EqualTo("지금 대화는 목록에 남고 새 대화를 시작해요. 로그 창에서 언제든 돌아올 수 있어요."));
```
`Notices_AreDistinct_AndHaveNoPersonName`의 배열에 한 줄을 더한다(`Delayed` 다음):
```csharp
                NewConversationRequest.Notice(NewConversationOutcome.AlreadyNew),
```
클래스 끝에 추가:
```csharp
        [Test]
        public void OutcomeFor_CreatedFalse_IsAlreadyNew()
        {
            // 빈 세션이면 서버가 새로 만들지 않는다(created=false) — "이미 새 대화예요"(스펙 §6-2).
            Assert.That(NewConversationRequest.OutcomeFor(true, created: false), Is.EqualTo(NewConversationOutcome.AlreadyNew));
            Assert.That(NewConversationRequest.OutcomeFor(true, created: true), Is.EqualTo(NewConversationOutcome.Started));
            Assert.That(NewConversationRequest.OutcomeFor(false, created: false), Is.EqualTo(NewConversationOutcome.Failed));
            StringAssert.Contains("이미", NewConversationRequest.Notice(NewConversationOutcome.AlreadyNew));
        }

        [Test]
        public void ParseCreated_KeyPresence_DrivesTheVerdict()
        {
            // JsonUtility는 없음과 false를 가르지 못한다 — 구 서버(키 없음)는 true로 본다(LogWindowMarker.ParseWindowStart와 같은 이유).
            Assert.IsTrue(NewConversationRequest.ParseCreated(null));
            Assert.IsTrue(NewConversationRequest.ParseCreated("{\"op\":\"new_conversation_result\",\"ok\":true}"));
            Assert.IsTrue(NewConversationRequest.ParseCreated("{\"ok\": true, \"created\": true, \"session_id\": 3}"));
            Assert.IsFalse(NewConversationRequest.ParseCreated("{\"ok\": true, \"created\": false, \"session_id\": 3}"));
            Assert.IsFalse(NewConversationRequest.ParseCreated("{\"ok\":true,\"created\":false}"));
            Assert.IsTrue(NewConversationRequest.ParseCreated("{\"ok\":true,\"created\":null}"), "값이 불리언이 아니면 기본(true)");
        }
```

- [ ] **Step 4: 테스트 추가 — `LogDeletePromptTests.cs` 끝에**

```csharp
        [Test]
        public void BeginSession_ThenConfirm_DeletesThatSession_Once()
        {
            // 로그 창 왼쪽 목록의 우클릭 '이 대화 삭제'(스펙 2026-10-08 §6-2) — 같은 카드의 세 번째 모드.
            var p = new LogDeletePrompt();
            Assert.IsTrue(p.BeginSession(7));
            Assert.IsTrue(p.IsSession);
            Assert.IsFalse(p.IsSingle);
            Assert.AreEqual(7, p.PendingSessionId);
            Assert.AreEqual(LogDeletePrompt.SessionMessage, p.Message);
            Assert.AreEqual(LogDeleteAction.DeleteSession, p.Answer(true));
            Assert.AreEqual(7, p.LastAnsweredId);
            Assert.IsFalse(p.IsSession);
            Assert.AreEqual(LogDeletePrompt.AllMessage, p.Message, "답한 뒤에는 전체 삭제 모드");
        }

        [Test]
        public void BeginSession_RejectsInvalidId_AndCancelResets()
        {
            var p = new LogDeletePrompt();
            Assert.IsFalse(p.BeginSession(0));
            Assert.IsFalse(p.IsSession);
            p.BeginSession(3);
            Assert.AreEqual(LogDeleteAction.None, p.Answer(false));
            Assert.IsFalse(p.IsSession);
        }

        [Test]
        public void Modes_AreExclusive()
        {
            var p = new LogDeletePrompt();
            p.BeginOne(5);
            p.BeginSession(2);
            Assert.IsFalse(p.IsSingle);
            Assert.AreEqual(0, p.PendingId);
            p.BeginAll();
            Assert.IsFalse(p.IsSession);
            Assert.AreEqual(LogDeleteAction.DeleteAll, p.Answer(true));
        }

        [Test]
        public void SessionMessage_WarnsAboutExtractedMemories()
        {
            StringAssert.Contains("추출한 기억", LogDeletePrompt.SessionMessage);
            Assert.AreNotEqual(LogDeletePrompt.OneMessage, LogDeletePrompt.SessionMessage);
        }
```

- [ ] **Step 5: 테스트가 실패(컴파일 오류)하는지 확인**

```powershell
Invoke-Unity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Server.Protocol.Tests.SessionListViewTests", "-testResults", "$proj\Logs\t1_fail.xml", "-logFile", "$proj\Logs\t1_fail.log")
Select-String -Path "$proj\Logs\t1_fail.log" -Pattern "error CS" | Select-Object -First 3
```
Expected: `SessionEntry`·`SessionSupportProbe`·`ParseCreated`·`BeginSession` 등이 없다는 `error CS` (테스트가 컴파일되지 않는다 = 실패).

- [ ] **Step 6: `Server/Protocol/SessionListView.cs`(새 파일)**

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/SessionListView.cs
// 로그 창 왼쪽 "대화 목록"(스펙 2026-10-08 chat-sessions §6-3)의 순수 규칙 — 행 모델(SessionEntry), 정렬·제목·시각·캡션·푸시 반영·문구
// (SessionListView), 구버전 서버 판정(SessionSupportProbe: log_query_result 뒤 OldServerGraceSec 안에 session_list_result가 없으면 구버전).
// GUI/Log/LogController.Sessions·SessionRowBuilder가 쓴다. Server.Protocol asmdef(엔진 참조 없음) — EditMode 테스트 대상.
// EN: Pure rules for the log window's session list — row model, sort/title/time/caption helpers, applying a log_added push,
//     the user-facing strings, and the old-server probe (no session_list_result within the grace period after log_query_result).
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Collections.Generic;
using System.Globalization;
using OpenMascotAI.Localization;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>세션 한 줄 — 서버 session_list_result.sessions[] 한 건을 엔진 의존 없이 옮긴 것(Server/WirePayloads.SessionData → 이것).</summary>
    public sealed class SessionEntry
    {
        /// <summary>세션 id(서버 sessions.id).</summary>
        public int Id;
        /// <summary>제목(비면 "새 대화"로 보인다 — DisplayTitle).</summary>
        public string Title;
        /// <summary>만든 시각("yyyy-MM-dd HH:mm:ss").</summary>
        public string CreatedAt;
        /// <summary>마지막 활동 시각(같은 형식) — 정렬 키.</summary>
        public string UpdatedAt;
        /// <summary>그 세션의 로그 행 수(관찰 행 포함).</summary>
        public int Count;
    }

    /// <summary>대화 목록의 정렬·표시 규칙과 문구.</summary>
    public static class SessionListView
    {
        /// <summary>구버전 판정 유예(초) — log_query_result를 받은 뒤 이만큼 안에 session_list_result가 없으면 구버전 서버(§6-5).</summary>
        public const float OldServerGraceSec = 2f;
        /// <summary>손 제목 상한(서버 session_service.TITLE_MAX_CHARS와 같다).</summary>
        public const int TitleMaxChars = 40;

        static readonly string[] TimeFormats = { "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm:ss.fff", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-dd HH:mm" };

        /// <summary>제목이 비었을 때(아직 아무 말도 안 한 세션) 보이는 이름.</summary>
        public static string EmptyTitle => Loc.T("새 대화");
        /// <summary>구버전 서버 안내(목록 자리에 한 줄).</summary>
        public static string HintUnsupported => Loc.T("이 서버는 대화 목록을 지원하지 않아요");
        /// <summary>목록 응답이 실패·시간 초과했을 때의 안내.</summary>
        public static string HintLoadFailed => Loc.T("대화 목록을 읽지 못했어요");

        /// <summary>표시 제목 — 비거나 공백뿐이면 EmptyTitle, 아니면 앞뒤 공백을 뗀 제목.</summary>
        public static string DisplayTitle(string title) => string.IsNullOrWhiteSpace(title) ? EmptyTitle : title.Trim();

        /// <summary>updated_at 내림차순, 같으면 id 내림차순(서버 list_sessions와 같은 순서). null 항목은 버린다. 입력이 null이면 빈 목록.</summary>
        public static List<SessionEntry> Sort(IEnumerable<SessionEntry> sessions)
        {
            var list = new List<SessionEntry>();
            if (sessions != null)
                foreach (var s in sessions)
                    if (s != null) list.Add(s);
            // 비교가 id까지 전순서라 List.Sort(불안정)여도 결과는 결정적이다.
            list.Sort((a, b) =>
            {
                int c = string.CompareOrdinal(b.UpdatedAt ?? "", a.UpdatedAt ?? "");
                return c != 0 ? c : b.Id.CompareTo(a.Id);
            });
            return list;
        }

        /// <summary>서버 시각 문자열 해석(형식 몇 가지 허용). 실패면 false.</summary>
        public static bool TryParseTime(string text, out DateTime time)
            => DateTime.TryParseExact((text ?? "").Trim(), TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

        /// <summary>보조 줄의 시각 — 오늘이면 "HH:mm", 올해면 "M/d", 그 외 "yyyy-MM-dd", 해석 실패면 "".</summary>
        public static string TimeLabel(string updatedAt, DateTime now)
        {
            if (!TryParseTime(updatedAt, out var t)) return "";
            if (t.Date == now.Date) return t.ToString("HH:mm", CultureInfo.InvariantCulture);
            if (t.Year == now.Year) return t.ToString("M/d", CultureInfo.InvariantCulture);
            return t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        /// <summary>보조 줄("14:02 · 12") — 시각이 없으면 건수만. 건수는 0 아래로 내려가지 않는다.</summary>
        public static string Caption(string updatedAt, int count, DateTime now)
        {
            string time = TimeLabel(updatedAt, now);
            string n = Math.Max(0, count).ToString(CultureInfo.InvariantCulture);
            return time.Length == 0 ? n : time + " · " + n;
        }

        /// <summary>id의 행 번호. 없으면 -1.</summary>
        public static int IndexOf(IReadOnlyList<SessionEntry> list, int id)
        {
            if (list == null) return -1;
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].Id == id) return i;
            return -1;
        }

        /// <summary>log_added 푸시 반영 — 그 세션 행을 맨 위로 올리고 건수를 1 늘리며, 시각이 있으면 마지막 활동 시각으로 쓴다. 목록에 없으면 false.</summary>
        public static bool Touch(List<SessionEntry> list, int id, string time)
        {
            int i = IndexOf(list, id);
            if (i < 0) return false;
            var s = list[i];
            s.Count = Math.Max(0, s.Count) + 1;
            if (!string.IsNullOrWhiteSpace(time)) s.UpdatedAt = time.Trim();
            list.RemoveAt(i);
            list.Insert(0, s);
            return true;
        }
    }

    /// <summary>
    /// 구버전 서버 판정(§6-5, 순수) — 로그 창을 열 때 log_query와 session_list를 같이 보내면 같은 연결 큐를 지나므로, log_query_result가
    /// 왔는데 그 뒤 OldServerGraceSec 안에 session_list_result가 없으면 구버전(op를 모르고 조용히 버린다)이다. 고정 타임아웃만으로는
    /// 긴 턴 뒤에 둘 다 늦는 새 서버를 오판한다. 판정 뒤라도 응답이 오면(Answered) 되돌린다.
    /// </summary>
    public sealed class SessionSupportProbe
    {
        const float Epsilon = 0.01f;   // WaitForSecondsRealtime이 유예만큼 기다린 직후의 부동소수 오차

        bool _sent, _answered;
        float? _deadline;

        /// <summary>session_list를 보냈고 아직 응답이 없다.</summary>
        public bool Waiting => _sent && !_answered;

        /// <summary>창을 닫았다 — 전부 잊는다.</summary>
        public void Reset() { _sent = false; _answered = false; _deadline = null; }

        /// <summary>session_list를 보냈다(열기·재연결·다시 읽기).</summary>
        public void Sent() { _sent = true; _answered = false; _deadline = null; }

        /// <summary>log_query_result가 왔다(now = realtimeSinceStartup) — 기다리는 중이면 첫 번째 것만 유예의 기준이 된다.</summary>
        public void LogQueryArrived(float now)
        {
            if (Waiting && _deadline == null) _deadline = now + SessionListView.OldServerGraceSec;
        }

        /// <summary>session_list_result가 왔다(성공·실패 무관) — 구버전이 아니다.</summary>
        public void Answered() { _answered = true; _deadline = null; }

        /// <summary>지금(now) 구버전으로 봐야 하는가 — 기다리는 중이고 유예가 지났을 때만.</summary>
        public bool IsUnsupported(float now) => Waiting && _deadline != null && now + Epsilon >= _deadline.Value;
    }
}
```

- [ ] **Step 7: `LogLiveView.cs` — 오버로드 추가(기존 `ShouldAppend` 아래)**

```csharp
        /// <summary>
        /// 세션 창(2026-10-08) — 푸시 행의 세션(sessionId)과 보고 있는 세션(currentSessionId)이 둘 다 알려져 있고(0보다 큼) 다르면 붙이지 않는다
        /// (웹에서 전환한 뒤 온 선톡 등). 어느 쪽이든 0(구버전 서버·세션을 아직 모름)이면 세션 조건 없이 기존 규칙만 본다.
        /// </summary>
        public static bool ShouldAppend(IEnumerable<int> knownIds, int newId, int sessionId, int currentSessionId)
        {
            if (sessionId > 0 && currentSessionId > 0 && sessionId != currentSessionId) return false;
            return ShouldAppend(knownIds, newId);
        }
```
머리글 주석의 역할 설명에 "(세션이 다른 푸시는 거른다)"를 덧붙인다.

- [ ] **Step 8: `NewConversationRequest.cs` 수정**

열거형에 한 값을 더한다(`Delayed` 뒤):
```csharp
        /// <summary>서버가 새로 만들지 않고 비어 있던 현재 세션을 그대로 썼다(ok=true, created=false) — "이미 새 대화예요"(스펙 2026-10-08 §6-2).</summary>
        AlreadyNew,
```
`ConfirmBody` 상수를 바꾼다:
```csharp
        /// <summary>확인 카드 본문(번역 키) — 대화 세션(2026-10-08): 지금 대화는 목록에 남고 돌아올 수 있다.</summary>
        public const string ConfirmBody = "지금 대화는 목록에 남고 새 대화를 시작해요. 로그 창에서 언제든 돌아올 수 있어요.";   // loc-key
```
`OutcomeFor(bool ok)`를 다음으로 바꾼다:
```csharp
        /// <summary>응답의 ok·created → 결과. created=false(빈 세션 재사용)는 AlreadyNew.</summary>
        public static NewConversationOutcome OutcomeFor(bool ok, bool created)
            => !ok ? NewConversationOutcome.Failed : created ? NewConversationOutcome.Started : NewConversationOutcome.AlreadyNew;

        /// <summary>응답의 ok → 결과(created를 모르면 새로 만든 것으로 본다 — 구 서버).</summary>
        public static NewConversationOutcome OutcomeFor(bool ok) => OutcomeFor(ok, true);

        const string CreatedKey = "\"created\"";

        /// <summary>
        /// new_conversation_result 원문 JSON의 최상위 created. 키가 없거나(구 서버) 값이 불리언이 아니면 true. JsonUtility는 없음과 false를 가르지
        /// 못해 원문에서 읽는다(LogWindowMarker.ParseWindowStart와 같은 이유). 본문 안의 큰따옴표는 \" 로 이스케이프돼 있어 "키" 꼴은 진짜 키에서만 나온다.
        /// </summary>
        public static bool ParseCreated(string json)
        {
            if (string.IsNullOrEmpty(json)) return true;
            int k = json.IndexOf(CreatedKey, System.StringComparison.Ordinal);
            if (k < 0) return true;
            int i = k + CreatedKey.Length;
            while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
            if (i >= json.Length || json[i] != ':') return true;
            i++;
            while (i < json.Length && char.IsWhiteSpace(json[i])) i++;
            return string.CompareOrdinal(json, i, "false", 0, 5) != 0;
        }
```
`Notice`의 `Started` 문구를 바꾸고 `AlreadyNew` 분기를 더한다:
```csharp
                case NewConversationOutcome.Started:
                    return Loc.T("새 대화를 시작했어요.");
                case NewConversationOutcome.AlreadyNew:
                    return Loc.T("이미 새 대화예요.");
```
머리글 주석에 "created 판정(ParseCreated — 빈 세션 재사용은 AlreadyNew)" 한 구절을 더한다.

- [ ] **Step 9: `Layout/LogDeletePrompt.cs` 수정**

`LogDeleteAction`에 추가:
```csharp
        /// <summary>카드를 연 대화 세션(LastAnsweredId)을 지운다 — 로그 창 왼쪽 목록의 '이 대화 삭제'(2026-10-08).</summary>
        DeleteSession,
```
클래스 본문을 다음으로 바꾼다(상수·필드·메서드 전부):
```csharp
        /// <summary>전체 삭제 문구(번역 키·씬 원문).</summary>
        public const string AllMessage = "채팅 기록을 전부 삭제할까요?\n이 대화들에서 추출한 기억도 함께 지워지며 되돌릴 수 없습니다.\n(직접 적은 기억은 남습니다)";   // loc-key
        /// <summary>한 건 삭제 문구(번역 키).</summary>
        public const string OneMessage = "이 대화를 삭제할까요?\n이 대화에서 추출한 기억도 함께 지워지며 되돌릴 수 없습니다.";   // loc-key
        /// <summary>세션 삭제 문구(번역 키) — 로그 창 왼쪽 목록의 '이 대화 삭제'(스펙 2026-10-08 §6-2).</summary>
        public const string SessionMessage = "이 대화를 목록에서 지울까요?\n이 대화와 거기서 추출한 기억이 지워지며 되돌릴 수 없습니다.";   // loc-key

        int _pendingId;          // 한 건 삭제 대상 로그 id(0 = 아님)
        int _pendingSessionId;   // 세션 삭제 대상 세션 id(0 = 아님) — 두 모드는 서로 배타다

        /// <summary>한 건 삭제 확인으로 열려 있는가.</summary>
        public bool IsSingle => _pendingId > 0;
        /// <summary>세션 삭제 확인으로 열려 있는가.</summary>
        public bool IsSession => _pendingSessionId > 0;
        /// <summary>한 건 삭제 대상 로그 id(다른 모드면 0).</summary>
        public int PendingId => _pendingId;
        /// <summary>세션 삭제 대상 세션 id(다른 모드면 0).</summary>
        public int PendingSessionId => _pendingSessionId;
        /// <summary>마지막으로 [삭제]를 받은 한 건의 로그 id 또는 세션 id — Answer가 DeleteOne/DeleteSession을 돌려준 뒤 호출부가 읽는다.</summary>
        public int LastAnsweredId { get; private set; }

        /// <summary>지금 카드에 보일 문구(현재 언어).</summary>
        public string Message => IsSession ? Loc.T(SessionMessage) : IsSingle ? Loc.T(OneMessage) : Loc.T(AllMessage);

        /// <summary>툴바 [전체 삭제]로 연다.</summary>
        public void BeginAll() { _pendingId = 0; _pendingSessionId = 0; }

        /// <summary>우클릭 '대화 삭제'로 연다. id가 유효하지 않으면(0 이하) 열지 않고 false.</summary>
        public bool BeginOne(int logId)
        {
            if (logId <= 0) return false;
            _pendingId = logId;
            _pendingSessionId = 0;
            return true;
        }

        /// <summary>목록 우클릭 '이 대화 삭제'로 연다. id가 유효하지 않으면 열지 않고 false.</summary>
        public bool BeginSession(int sessionId)
        {
            if (sessionId <= 0) return false;
            _pendingSessionId = sessionId;
            _pendingId = 0;
            return true;
        }

        /// <summary>[삭제](true)/[취소](false) 응답 — 할 일을 돌려주고 전체 모드로 돌아간다.</summary>
        public LogDeleteAction Answer(bool confirm)
        {
            int id = _pendingId, sid = _pendingSessionId;
            _pendingId = 0;
            _pendingSessionId = 0;
            if (!confirm) return LogDeleteAction.None;
            if (sid > 0) { LastAnsweredId = sid; return LogDeleteAction.DeleteSession; }
            if (id > 0) { LastAnsweredId = id; return LogDeleteAction.DeleteOne; }
            return LogDeleteAction.DeleteAll;
        }

        /// <summary>로그창이 닫힐 때 — 응답 없이 전체 모드로 돌아간다. 카드의 ✕는 카드만 끄고 이것을 부르지 않는다
        /// (남은 모드는 다음에 열 때 BeginAll/BeginOne/BeginSession이 다시 정한다).</summary>
        public void Reset() { _pendingId = 0; _pendingSessionId = 0; }
```
머리글 주석에 "세 번째 모드 = 세션 삭제(2026-10-08)" 한 구절을 더한다.

- [ ] **Step 10: 테스트 실행**

```powershell
Invoke-Unity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Server.Protocol.Tests.SessionListViewTests|OpenMascotAI.Server.Protocol.Tests.LogLiveViewTests|OpenMascotAI.Server.Protocol.Tests.NewConversationRequestTests|OpenMascotAI.Layout.Tests.LogDeletePromptTests", "-testResults", "$proj\Logs\t1.xml", "-logFile", "$proj\Logs\t1.log")
Select-String -Path "$proj\Logs\t1.xml" -Pattern '<test-run ' | Select-Object -First 1
```
Expected: `failed="0"`, total = 기존 4 파일 건수 + 신규 13 + 3 + 2 + 4. `error CS` 0.

- [ ] **Step 11: 커밋**

```bash
cd OpenMascotAI_Client && git add Assets/Scripts/OpenMascotAI/Server/Protocol/SessionListView.cs Assets/Scripts/OpenMascotAI/Server/Protocol/SessionListView.cs.meta Assets/Scripts/OpenMascotAI/Server/Protocol/LogLiveView.cs Assets/Scripts/OpenMascotAI/Server/Protocol/NewConversationRequest.cs Assets/Scripts/OpenMascotAI/Layout/LogDeletePrompt.cs Assets/Tests/EditMode/Server/SessionListViewTests.cs Assets/Tests/EditMode/Server/SessionListViewTests.cs.meta Assets/Tests/EditMode/Server/LogLiveViewTests.cs Assets/Tests/EditMode/Server/NewConversationRequestTests.cs Assets/Tests/EditMode/Layout/LogDeletePromptTests.cs
git commit -m "feat(client): 대화 목록 순수 규칙 — SessionListView·구버전 판정·세션 푸시 필터·created 판정·세션 삭제 모드 (스펙 2026-10-08 §6-3)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>"
```

---
### Task 2: 와이어 DTO·세션 RPC·수신 분기·created 판정·오류 문구

> 실행 완료(e2108ea7 + 품질 검토 후속). 후속에서 코드가 아래 본문과 달라진 점(코드가 정본): 세션 RPC 콜백의 `JsonUtility.FromJson`을 try/catch로 감쌈(파싱 예외 때도 Ok=false 콜백), `SessionListReply`/`SessionOpReply`에 `NotConnected`(미연결 합성 응답 표시) 추가, `NewConversationResult`에서 `created` 필드 제거(원문 JSON의 `ParseCreated`만 쓴다 — 구 서버의 false 함정 방지).

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Server/WirePayloads.cs`, `Server/LogData.cs`
- Create: `Assets/Scripts/OpenMascotAI/Server/SessionReply.cs`, `Server/ServerClient.SessionRpc.cs`
- Modify: `Server/ServerClient.Protocol.cs`, `Server/ServerClient.Features.cs`, `Server/ServerClient.LogRpc.cs`, `Server/LogRpcClient.cs`
- Modify: `Assets/Scripts/OpenMascotAI/Live2D/ActionManager.cs`

이 조각은 Assembly-CSharp(MonoBehaviour·JsonUtility)라 EditMode 테스트가 없다 — 배치 컴파일 0 에러가 게이트. 기존 로그 RPC(`ServerClient.LogRpc`)와 **같은** `RegisterPending`(10초 타임아웃, 끊김 시 `FlushPendingLogOps`가 일괄 실패)을 쓴다.

- [ ] **Step 1: `WirePayloads.cs` — 세션 op DTO 추가·기존 DTO 필드 추가**

`LogQueryResult` 선언을 바꾼다:
```csharp
    /// <summary>
    /// 로그 목록 조회 응답입니다. (request_id는 최상위 — logs는 LogData와 1:1)
    /// truncated: 서버가 최신 LOG_QUERY_MAX_ROWS(2000)행으로 잘라 보냈으면 true(2026-09-17 리뷰 후속).
    /// session_id: 이 목록이 속한 대화 세션(스펙 2026-10-08 §5-1 — log_query는 늘 현재 세션만 돌려준다). 구버전 서버는 키가 없어 0.
    /// </summary>
    [Serializable] public class LogQueryResult { public string op; public string request_id; public List<LogData> logs; public bool truncated; public int session_id; }
```
`NewConversationResult` 선언을 바꾼다:
```csharp
    /// <summary>new_conversation_result(서버→클라, 보고서 F3·세션 2026-10-08) — ok=false면 새 대화를 열지 못했다. session_id = 새(또는 재사용한) 세션,
    /// created = 새로 만들었는가(빈 세션이면 false — "이미 새 대화예요"). 구 서버는 두 키가 없어 0/false로 읽히므로 created는 원문 JSON에서
    /// 따로 판정한다(NewConversationRequest.ParseCreated). boundary_log_id는 로그창이 다시 조회해 받으므로 여기서는 읽지 않는다.</summary>
    [Serializable] public class NewConversationResult { public string op; public string request_id; public bool ok; public int session_id; public bool created; }
```
`LogOpResult` 뒤에 새 영역을 더한다:
```csharp
    // ========= 대화 세션 RPC(session_list / session_switch / session_rename / session_delete)용 DTO — 스펙 2026-10-08 §5-1 =========
    // 응답은 로그 op와 같은 규칙: request_id 에코, 실패면 ok=false이고 int 필드는 0·문자열 필드는 ""(JsonUtility가 null을 못 가른다), error에 사유.

    /// <summary>세션 목록 요청.</summary>
    [Serializable] public class SessionListPayload { public string request_id; }

    /// <summary>현재 세션 전환 요청 — 다음 턴부터 그 세션의 히스토리를 읽는다.</summary>
    [Serializable] public class SessionSwitchPayload { public string request_id; public int session_id; }

    /// <summary>세션 제목 변경 요청(1~40자, 정제는 서버가).</summary>
    [Serializable] public class SessionRenamePayload { public string request_id; public int session_id; public string title; }

    /// <summary>세션 삭제 요청 — 그 세션의 로그와 거기서 추출한 기억이 지워진다.</summary>
    [Serializable] public class SessionDeletePayload { public string request_id; public int session_id; }

    /// <summary>세션 한 건(session_list_result.sessions[]) — 서버 sessions 표의 열 + 로그 수.</summary>
    [Serializable] public class SessionData { public int id; public string title; public string created_at; public string updated_at; public int count; }

    /// <summary>session_list_result — current_session_id와 updated_at 내림차순 목록.</summary>
    [Serializable] public class SessionListResult { public string op; public string request_id; public bool ok; public int current_session_id; public List<SessionData> sessions; public string error; }

    /// <summary>session_switch_result(session_id)·session_rename_result(title)·session_delete_result(current_session_id) 공용 — 쓰이지 않는 필드는 0/"".</summary>
    [Serializable] public class SessionOpResult { public string op; public string request_id; public bool ok; public int session_id; public string title; public int current_session_id; public string error; }
```
머리글 주석의 WS 수신·송신 목록에 `session_*`를 더한다.

- [ ] **Step 2: `LogData.cs` — 세션 필드**

`LogData`에 `assistantTime` 뒤 추가:
```csharp
        /// <summary>이 행이 속한 대화 세션 id(스펙 2026-10-08 §5-1 — log_query_result.logs[]·log_added.log). 구버전 서버는 키가 없어 0.</summary>
        public int session_id;
```
`LogQueryReply`에 추가:
```csharp
        /// <summary>이 목록의 대화 세션 id(log_query_result.session_id). 구버전 서버·실패면 0.</summary>
        public int SessionId;
```
머리글 주석 "LogData 6필드" 표현이 있으면 "7필드"로.

- [ ] **Step 3: `Server/SessionReply.cs`(새 파일) — 콜백용 응답 모델**

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Server/SessionReply.cs
// 세션 RPC(ServerClient.SessionRpc)가 로그창에 넘기는 응답 모델 — 와이어 DTO(WirePayloads.SessionListResult/SessionOpResult)를 순수 모델
// (Server.Protocol.SessionEntry)로 옮기고, 타임아웃·끊김(TimedOut)과 서버 실패(Ok=false)를 가른다. 미연결이면 둘 다 false인 빈 응답.
// EN: Reply models handed to the log window by the session RPC partial — converted from the wire DTOs, distinguishing a
//     timeout/disconnect from a server-side failure. Main thread.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server
{
    /// <summary>session_list 응답 — Sessions는 비어 있을 수 있지만 null은 아니다.</summary>
    public sealed class SessionListReply
    {
        /// <summary>서버가 ok=true로 답했다.</summary>
        public bool Ok;
        /// <summary>응답 없이 10초가 지났거나 그사이 연결이 끊겼다(미연결 즉시 실패는 false).</summary>
        public bool TimedOut;
        /// <summary>현재 세션 id(실패면 0).</summary>
        public int CurrentSessionId;
        /// <summary>세션 목록(서버 순서 그대로 — 정렬은 SessionListView.Sort).</summary>
        public List<SessionEntry> Sessions = new List<SessionEntry>();
        /// <summary>실패 사유(서버 error, 없으면 null).</summary>
        public string Error;
    }

    /// <summary>session_switch/rename/delete 응답 — op마다 뜻 있는 필드만 채워진다(나머지 0/null).</summary>
    public sealed class SessionOpReply
    {
        /// <summary>서버가 ok=true로 답했다.</summary>
        public bool Ok;
        /// <summary>응답 없이 10초가 지났거나 그사이 연결이 끊겼다.</summary>
        public bool TimedOut;
        /// <summary>switch: 전환된 세션 id.</summary>
        public int SessionId;
        /// <summary>rename: 서버가 정제해 저장한 제목.</summary>
        public string Title;
        /// <summary>delete: 지운 뒤의 현재 세션 id(현재였으면 새 현재).</summary>
        public int CurrentSessionId;
        /// <summary>실패 사유(서버 error, 없으면 null).</summary>
        public string Error;
    }
}
```

- [ ] **Step 4: `Server/ServerClient.SessionRpc.cs`(새 파일)**

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Server/ServerClient.SessionRpc.cs
// ServerClient의 대화 세션 RPC 조각(스펙 2026-10-08 chat-sessions §5-1·§6-2) — session_list/session_switch/session_rename/session_delete를
// request_id와 함께 보내고 *_result를 로그 RPC와 같은 RegisterPending(10초 타임아웃, 끊김 시 FlushPendingLogOps 일괄 실패)으로 짝지어
// SessionListReply/SessionOpReply로 콜백한다. LogRpcClient(로그창)가 메인 스레드에서 부른다. 콜백은 메인 스레드에서 정확히 한 번.
// EN: Session RPC partial — sends the four session ops with a request_id and correlates the *_result replies through the same
//     pending table (10 s timeout) as the log RPC; converts wire DTOs into reply models for the log window.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using UnityEngine;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server
{
    /// <summary>ServerClient의 대화 세션 RPC 부분(partial).</summary>
    public partial class ServerClient
    {
        #region Session RPC (대화 세션 원격 호출)

        /// <summary>세션 목록을 요청한다(session_list). 미연결이면 빈 응답(Ok=false, TimedOut=false)을 바로 콜백한다.</summary>
        public void RequestSessionList(Action<SessionListReply> onResult)
        {
            if (!IsOpen)
            {
                DebugLog.Verbose("Server not connected. session_list ignored.");
                onResult?.Invoke(new SessionListReply());
                return;
            }
            var rid = Guid.NewGuid().ToString("N");
            RegisterPending(rid,
                json =>
                {
                    var res = JsonUtility.FromJson<SessionListResult>(json);
                    var reply = new SessionListReply
                    {
                        Ok = res != null && res.ok,
                        CurrentSessionId = res?.current_session_id ?? 0,
                        Error = res?.error,
                    };
                    if (res?.sessions != null)
                        foreach (var s in res.sessions)
                            if (s != null) reply.Sessions.Add(ToEntry(s));
                    onResult?.Invoke(reply);
                },
                onTimeout: () => onResult?.Invoke(new SessionListReply { TimedOut = true }));
            SendJson(new Packet<SessionListPayload> { op = "session_list", data = new SessionListPayload { request_id = rid } });
        }

        /// <summary>현재 세션을 바꾼다(session_switch) — 다음 턴부터 그 세션의 히스토리를 읽는다.</summary>
        public void RequestSessionSwitch(int sessionId, Action<SessionOpReply> onDone)
        {
            if (!SendSessionOp("session_switch", onDone, out var rid)) return;
            SendJson(new Packet<SessionSwitchPayload> { op = "session_switch", data = new SessionSwitchPayload { request_id = rid, session_id = sessionId } });
        }

        /// <summary>세션 제목을 바꾼다(session_rename, 1~40자 — 정제는 서버가).</summary>
        public void RequestSessionRename(int sessionId, string title, Action<SessionOpReply> onDone)
        {
            if (!SendSessionOp("session_rename", onDone, out var rid)) return;
            SendJson(new Packet<SessionRenamePayload> { op = "session_rename", data = new SessionRenamePayload { request_id = rid, session_id = sessionId, title = title ?? "" } });
        }

        /// <summary>세션을 지운다(session_delete) — 그 세션의 로그와 거기서 추출한 기억까지.</summary>
        public void RequestSessionDelete(int sessionId, Action<SessionOpReply> onDone)
        {
            if (!SendSessionOp("session_delete", onDone, out var rid)) return;
            SendJson(new Packet<SessionDeletePayload> { op = "session_delete", data = new SessionDeletePayload { request_id = rid, session_id = sessionId } });
        }

        /// <summary>세 op 공통 — 미연결이면 빈 응답을 콜백하고 false, 아니면 pending을 등록하고 request_id를 돌려준다.</summary>
        private bool SendSessionOp(string op, Action<SessionOpReply> onDone, out string rid)
        {
            rid = null;
            if (!IsOpen)
            {
                DebugLog.Verbose("Server not connected. " + op + " ignored.");
                onDone?.Invoke(new SessionOpReply());
                return false;
            }
            rid = Guid.NewGuid().ToString("N");
            RegisterPending(rid,
                json =>
                {
                    var res = JsonUtility.FromJson<SessionOpResult>(json);
                    onDone?.Invoke(new SessionOpReply
                    {
                        Ok = res != null && res.ok,
                        SessionId = res?.session_id ?? 0,
                        Title = res?.title,
                        CurrentSessionId = res?.current_session_id ?? 0,
                        Error = res?.error,
                    });
                },
                onTimeout: () => onDone?.Invoke(new SessionOpReply { TimedOut = true }));
            return true;
        }

        /// <summary>와이어 DTO → 순수 모델.</summary>
        private static SessionEntry ToEntry(SessionData d)
            => new SessionEntry { Id = d.id, Title = d.title ?? "", CreatedAt = d.created_at ?? "", UpdatedAt = d.updated_at ?? "", Count = d.count };

        #endregion
    }
}
```

- [ ] **Step 5: `ServerClient.Protocol.cs` — 수신 분기**

로그 RPC 응답 case에 네 op를 더한다:
```csharp
                // 로그·세션 RPC 응답 — request_id로 pending 콜백 매칭 (파싱·실행은 _main 큐에서)
                case "log_query_result":
                case "log_delete_result":
                case "log_delete_all_result":
                case "session_list_result":
                case "session_switch_result":
                case "session_rename_result":
                case "session_delete_result":
                    ResolvePending(json);
                    break;
```
`new_conversation_result` case를 바꾼다(created는 원문에서):
```csharp
                // 새 대화 시작 결과(F3·세션 2026-10-08) — 기다리는 요청의 request_id와 맞으면 안내·로그창 갱신(Features 조각).
                // created는 JsonUtility가 없음(구 서버)과 false를 가르지 못해 원문에서 읽는다.
                case "new_conversation_result":
                    {
                        var res = JsonUtility.FromJson<NewConversationResult>(json);
                        bool created = NewConversationRequest.ParseCreated(json);
                        _main.Enqueue(() => OnNewConversationResult(res, created));
                        break;
                    }
```
머리글 주석의 op 목록에 `session_*_result`를 더한다.

- [ ] **Step 6: `ServerClient.Features.cs` — created 전달**

`OnNewConversationResult` 서명과 본문:
```csharp
        /// <summary>new_conversation_result — 보낸 요청의 응답이면 결과를 알린다(created=false면 AlreadyNew — 빈 세션 재사용). 시간 초과를 알린 뒤 온 늦은 응답도
        /// 실제 결과로 알린다(서버는 이미 새 세션을 열었을 수 있다 — 시작됐으면 로그창도 갱신된다, K8 검토 2c). 모르는 request_id·두 번째 응답은 버린다.</summary>
        private void OnNewConversationResult(NewConversationResult res, bool created)
        {
            if (res == null || _newConv == null || !_newConv.TryAccept(res.request_id, out bool late))
            {
                DebugLog.Verbose("[NewConversation] 기다리지 않는 응답 무시 (" + (res?.request_id ?? "") + ")");
                return;
            }
            if (late) DebugLog.Verbose("[NewConversation] 시간 초과를 알린 뒤 온 응답 — 실제 결과로 다시 알림");
            CompleteNewConversation(NewConversationRequest.OutcomeFor(res.ok, created));
        }
```
`RequestNewConversation`의 docstring "응답 ok → Started" 뒤에 "(created=false면 AlreadyNew)"를 더한다. 머리글 ④ 설명도 "경계를 옮기고" → "새 세션을 열고(빈 세션이면 재사용)"로.

- [ ] **Step 7: `ServerClient.LogRpc.cs` — `session_id` 전달**

`RequestLogQuery`의 응답 조립에 한 줄:
```csharp
                    onResult?.Invoke(new LogQueryReply
                    {
                        Logs = res?.logs ?? new List<LogData>(),
                        Truncated = res?.truncated ?? false,
                        WindowStart = LogWindowMarker.ParseWindowStart(json),
                        SessionId = res?.session_id ?? 0,
                    });
```
docstring에 "응답의 session_id(현재 세션, 구버전 0)" 한 구절.

- [ ] **Step 8: `LogRpcClient.cs` — 파사드 4종(`AllDeleteLogData` 뒤)**

```csharp
        /// <summary>세션 목록을 요청한다(session_list). ServerClient가 없거나 미연결이면 빈 응답(Ok=false)이 바로 전달된다.</summary>
        public void ListSessions(Action<SessionListReply> onResult)
        {
            if (_serverClient == null) { onResult?.Invoke(new SessionListReply()); return; }
            _serverClient.RequestSessionList(onResult);
        }

        /// <summary>현재 세션 전환을 요청한다(session_switch).</summary>
        public void SwitchSession(int sessionId, Action<SessionOpReply> onDone)
        {
            if (_serverClient == null) { onDone?.Invoke(new SessionOpReply()); return; }
            _serverClient.RequestSessionSwitch(sessionId, onDone);
        }

        /// <summary>세션 제목 변경을 요청한다(session_rename).</summary>
        public void RenameSession(int sessionId, string title, Action<SessionOpReply> onDone)
        {
            if (_serverClient == null) { onDone?.Invoke(new SessionOpReply()); return; }
            _serverClient.RequestSessionRename(sessionId, title, onDone);
        }

        /// <summary>세션 삭제를 요청한다(session_delete) — 로그와 거기서 추출한 기억까지 지워진다.</summary>
        public void DeleteSession(int sessionId, Action<SessionOpReply> onDone)
        {
            if (_serverClient == null) { onDone?.Invoke(new SessionOpReply()); return; }
            _serverClient.RequestSessionDelete(sessionId, onDone);
        }
```
머리글 주석에 세션 4종을 더한다.

- [ ] **Step 9: `ActionManager.cs` — 오류 문구(1004 다음 줄)**

```csharp
            // 1005~1007(대화 세션 2026-10-08) — 로그 창 왼쪽 목록의 전환·이름·삭제 실패. 새 문구라 사람 이름을 넣지 않는다.
            { 1005, "그 대화로 옮겨 가지 못했어요. 잠시 뒤 다시 해 주세요." },   // loc-key
            { 1006, "대화 제목을 바꾸지 못했어요. 잠시 뒤 다시 해 주세요." },   // loc-key
            { 1007, "그 대화를 지우지 못했어요. 잠시 뒤 다시 해 주세요." },   // loc-key
```

- [ ] **Step 10: 배치 컴파일**

```powershell
Invoke-Unity @("-quit", "-logFile", "$proj\Logs\t2_compile.log")
Select-String -Path "$proj\Logs\t2_compile.log" -Pattern "error CS"
```
Expected: 0건. (`UiRuntimeBootstrap.Tray.cs`는 고치지 않는다 — `Notice(outcome)`가 `AlreadyNew`도 그대로 안내하고, `Started`일 때만 로그창을 다시 읽는 기존 분기가 맞다.)

- [ ] **Step 11: 커밋**

```bash
cd OpenMascotAI_Client && git add Assets/Scripts/OpenMascotAI/Server/WirePayloads.cs Assets/Scripts/OpenMascotAI/Server/LogData.cs Assets/Scripts/OpenMascotAI/Server/SessionReply.cs Assets/Scripts/OpenMascotAI/Server/SessionReply.cs.meta Assets/Scripts/OpenMascotAI/Server/ServerClient.SessionRpc.cs Assets/Scripts/OpenMascotAI/Server/ServerClient.SessionRpc.cs.meta Assets/Scripts/OpenMascotAI/Server/ServerClient.Protocol.cs Assets/Scripts/OpenMascotAI/Server/ServerClient.Features.cs Assets/Scripts/OpenMascotAI/Server/ServerClient.LogRpc.cs Assets/Scripts/OpenMascotAI/Server/LogRpcClient.cs Assets/Scripts/OpenMascotAI/Live2D/ActionManager.cs
git commit -m "feat(client): 세션 RPC(session_list/switch/rename/delete)·와이어 DTO·created 판정 전달·오류 문구 1005~1007 (스펙 2026-10-08 §5-1)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>"
```

---
### Task 3: 런타임 — 세션 행 빌더·`LogController.Sessions`·배선·`-logwindow`

> 실행 완료(8a2a9ce7 + 스펙 검토 후속). 후속에서 코드가 아래 본문과 달라진 점(코드가 정본): `LogQueryReply.TimedOut`(log_query 10초 타임아웃·끊김 합성 응답 표시)을 두고 `LoadFromServer`는 `!reply.TimedOut`일 때만 `OnLogQueryReplied()`를 부르며, `LoadSessions`의 TimedOut 분기는 프로브를 무장 해제한다(서버가 바쁜 채 연 창을 구버전으로 오판하지 않게, §6-5); 세션 삭제 뒤 로그 재조회 조건은 `reply.CurrentSessionId`가 바뀌었는가; `_paneBusy`면 새 대화 버튼은 조용히 무시; 전환·이름·삭제 콜백에 `_sessionOpSeq` 늦은 응답 가드.

**Files:**
- Create: `Assets/Scripts/OpenMascotAI/GUI/Log/SessionRowBuilder.cs`, `GUI/Log/LogController.Sessions.cs`
- Modify: `GUI/Log/LogController.cs`, `GUI/Log/LogController.Live.cs`, `GUI/Log/LogController.Deletion.cs`
- Modify: `GUI/Bootstrap/UiRuntimeBootstrap.Windows.cs`, `GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs`, `GUI/Bootstrap/UiRuntimeBootstrap.cs`

씬에 아직 `SessionPane`이 없어도(Task 4 전) 모든 코드는 null 가드로 예전처럼 동작해야 한다(배선 경고 한 줄만). 게이트는 배치 컴파일 0 에러; 동작 확인은 Task 5(빌드)와 사용자 PlayMode 점검표.

- [ ] **Step 1: `GUI/Log/SessionRowBuilder.cs`(새 파일)**

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/Log/SessionRowBuilder.cs
// 로그 창 왼쪽 대화 목록의 행(스펙 2026-10-08 chat-sessions §6-2)을 코드로 만드는 팩토리 — ChatRowBuilder와 같은 방식(프리팹 없음, 폰트만 차용).
// 행 루트 = SessionRowId(세션 id·참조) + 투명 Image(레이캐스트) + Button(클릭 = 전환) + LayoutElement(높이 44). 제목(FontSmall·TextPrimary·한 줄 말줄임)
// 과 보조 줄(FontCaption·TextSecondary, "시각 · 건수"). 현재 세션은 바탕 AccentPressed, 나머지는 투명(호버 틴트만).
// 이름 바꾸기(BeginRename)는 툴바 검색 칸(TMP_InputField)을 런타임에 복제해 제목 자리에 올린다 — 처음부터 만드는 TMP 입력칸은 구조가 깨지기 쉽다.
// LogController.Sessions가 부른다. 우클릭 레이캐스트는 GetComponentInParent<SessionRowId>로 행을 찾는다.
// EN: Code-built rows for the session list (title + "time · count" caption, current-session highlight, click = switch) and the
//     inline rename field cloned from the toolbar search input. Called by LogController.Sessions.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.Layout;
using OpenMascotAI.Server.Protocol;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OpenMascotAI.GUI.Widgets;

namespace OpenMascotAI.GUI.Log
{
    /// <summary>세션 행 식별·참조 컴포넌트(행 루트). LogController.Update의 우클릭 레이캐스트가 GetComponentInParent로 찾는다.</summary>
    public sealed class SessionRowId : MonoBehaviour
    {
        /// <summary>세션 id(서버 sessions.id).</summary>
        public int SessionId;
        /// <summary>제목 TMP(이름 바꾸는 동안 숨긴다).</summary>
        public TMP_Text Title;
        /// <summary>보조 줄 TMP("시각 · 건수").</summary>
        public TMP_Text Caption;
        /// <summary>행 바탕(현재 세션 강조·호버 틴트의 대상).</summary>
        public Image Background;
        /// <summary>행 버튼(클릭 = 전환).</summary>
        public Button Button;
    }

    /// <summary>대화 목록 행 생성·현재 표시·이름 바꾸기 입력칸.</summary>
    public static class SessionRowBuilder
    {
        /// <summary>행 높이(px).</summary>
        public const float RowHeight = 44f;
        const float PadX = 10f, PadTop = 4f, TitleHeight = 20f, CaptionHeight = 16f;
        /// <summary>이름 바꾸기 입력칸 높이(px) — 제목 줄을 덮고 캡션 위까지 조금 내려온다.</summary>
        const float RenameFieldHeight = 26f;
        static readonly Color Clear = new Color(1f, 1f, 1f, 0f);
        static readonly Color Hover = new Color(1f, 1f, 1f, 0.08f);
        static readonly Color Pressed = new Color(1f, 1f, 1f, 0.14f);

        /// <summary>행 하나를 parent(SessionScroll Content) 아래에 만든다. onClick(세션 id)은 전환.</summary>
        public static SessionRowId Build(Transform parent, SessionEntry s, bool current, TMP_FontAsset font, Action<int> onClick)
        {
            var rt = NewRect("SessionRow", parent);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = RowHeight;
            le.preferredHeight = RowHeight;

            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = UiSprites.RoundedControl;
            bg.type = Image.Type.Sliced;
            bg.raycastTarget = true;   // 우클릭 레이캐스트 히트·클릭 대상
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.ColorTint;
            int id = s.Id;
            if (onClick != null) btn.onClick.AddListener(() => onClick(id));

            var row = rt.gameObject.AddComponent<SessionRowId>();
            row.SessionId = id;
            row.Background = bg;
            row.Button = btn;
            row.Title = Line(rt, "Title", font, UiTheme.FontSmall, UiTheme.TextPrimary, PadTop, TitleHeight);
            row.Caption = Line(rt, "Caption", font, UiTheme.FontCaption, UiTheme.TextSecondary, PadTop + TitleHeight, CaptionHeight);
            Fill(row, s);
            SetCurrent(row, current);
            return row;
        }

        /// <summary>행 안 글 한 줄(위에서 top만큼 아래, 높이 height, 좌우 PadX) — 한 줄·말줄임·클릭 투과.</summary>
        static TMP_Text Line(RectTransform parent, string name, TMP_FontAsset font, float size, Color color, float top, float height)
        {
            var rt = NewRect(name, parent);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(PadX, -(top + height));
            rt.offsetMax = new Vector2(-PadX, -top);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            tmp.raycastTarget = false;
            return tmp;
        }

        /// <summary>제목·보조 줄을 세션 값으로 채운다(표시 규칙은 SessionListView).</summary>
        public static void Fill(SessionRowId row, SessionEntry s)
        {
            if (row == null || s == null) return;
            row.SessionId = s.Id;
            if (row.Title != null) row.Title.text = SessionListView.DisplayTitle(s.Title);
            if (row.Caption != null) row.Caption.text = SessionListView.Caption(s.UpdatedAt, s.Count, DateTime.Now);
        }

        /// <summary>
        /// 현재 세션 표시 — 현재면 바탕 AccentPressed(틴트 흰색), 아니면 흰 바탕에 알파 0 틴트(호버 8%·눌림 14%). 비활성(패널 잠금) 색은 평시와 같다.
        /// 틴트는 즉시 확정한다(Selectable이 기본 불투명 흰색에서 페이드하며 번쩍이는 것을 막는다 — ContextMenu와 같은 처리).
        /// </summary>
        public static void SetCurrent(SessionRowId row, bool current)
        {
            if (row == null || row.Background == null || row.Button == null) return;
            row.Background.color = current ? UiTheme.AccentPressed : Color.white;
            var c = row.Button.colors;
            c.normalColor = current ? Color.white : Clear;
            c.highlightedColor = current ? Color.white : Hover;
            c.pressedColor = current ? Color.white : Pressed;
            c.selectedColor = c.normalColor;
            c.disabledColor = c.normalColor;
            c.fadeDuration = 0.08f;
            row.Button.colors = c;
            row.Background.CrossFadeColor(c.normalColor, 0f, true, true);
        }

        /// <summary>
        /// 이름 바꾸기 시작 — template(툴바 검색 칸)을 행 아래에 복제해 제목 자리에 올리고 현재 제목을 넣어 포커스한다. 한 줄·40자·서식 끔·안내 문구 없음.
        /// 복제본의 영속 이벤트는 없고(베이커가 지웠다) 런타임 리스너는 Instantiate가 복사하지 않으므로 여기서 건 것만 남는다.
        /// Enter → onSubmit(입력 글), 포커스 상실 → onCancel. 실패(복제 불가)면 null.
        /// </summary>
        public static TMP_InputField BeginRename(SessionRowId row, TMP_InputField template, string currentTitle, Action<string> onSubmit, Action onCancel)
        {
            if (row == null || template == null) return null;
            var go = UnityEngine.Object.Instantiate(template.gameObject, row.transform);
            go.name = "RenameField";
            var field = go.GetComponent<TMP_InputField>();
            if (field == null) { UnityEngine.Object.Destroy(go); return null; }

            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(PadX - 4f, -(PadTop - 2f + RenameFieldHeight));
            rt.offsetMax = new Vector2(-(PadX - 4f), -(PadTop - 2f));

            field.onSubmit.RemoveAllListeners();
            field.onEndEdit.RemoveAllListeners();
            field.onValueChanged.RemoveAllListeners();
            field.onSelect.RemoveAllListeners();
            field.onDeselect.RemoveAllListeners();
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.characterLimit = SessionListView.TitleMaxChars;
            field.richText = false;
            field.restoreOriginalTextOnEscape = false;
            if (field.placeholder is TMP_Text ph) ph.text = "";
            field.SetTextWithoutNotify(currentTitle ?? "");
            field.onSubmit.AddListener(_ => onSubmit?.Invoke(field.text));
            field.onDeselect.AddListener(_ => onCancel?.Invoke());

            if (row.Title != null) row.Title.gameObject.SetActive(false);
            go.SetActive(true);
            field.ActivateInputField();
            return field;
        }

        /// <summary>이름 바꾸기 끝 — 입력칸을 지우고(리스너 먼저 떼서 Destroy가 onDeselect를 되부르지 않게) 제목을 다시 보인다.</summary>
        public static void EndRename(SessionRowId row, TMP_InputField field)
        {
            if (field != null)
            {
                field.onSubmit.RemoveAllListeners();
                field.onDeselect.RemoveAllListeners();
                UnityEngine.Object.Destroy(field.gameObject);
            }
            if (row != null && row.Title != null) row.Title.gameObject.SetActive(true);
        }

        /// <summary>RectTransform만 가진 빈 GameObject를 parent 아래에 만든다(worldPositionStays=false).</summary>
        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }
    }
}
```

- [ ] **Step 2: `GUI/Log/LogController.Sessions.cs`(새 파일)**

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// GUI/Log/LogController.Sessions.cs
// LogController의 대화 세션 조각(스펙 2026-10-08 chat-sessions §6-2) — 로그 창 왼쪽 패널(LogPanel/SessionPane, LogSessionPaneBaker가 굽고
// UiRuntimeBootstrap.WireLogWindow가 BindSessionPane으로 넘긴다)의 목록 읽기(LoadSessions)·행 그리기·전환(SwitchSession)·"+ 새 대화"
// (BeginNewConversationFromPane — 트레이와 같은 ServerClient.RequestNewConversation)·우클릭 메뉴(이름 바꾸기 = 검색 칸 복제 입력칸, 이 대화 삭제 =
// 기존 확인 카드의 세션 모드)·log_added 푸시 반영(행 맨 위로·건수)·구버전 서버 판정(SessionSupportProbe — log_query_result 뒤 2초 안에
// session_list_result가 없으면 안내 한 줄 + 새 대화 버튼 숨김)·요청 중 패널 잠금(CanvasGroup.interactable). 순수 규칙은 Server.Protocol.SessionListView.
// 짝 파일: LogController(열기/닫기·우클릭·Enter 폴링)·.Live(로그 응답에서 세션 id·푸시 필터)·.Deletion(확인 카드 응답).
// EN: Session partial of the log window — binds the baked left pane, lists/switches/creates/renames/deletes sessions over the session RPC,
//     mirrors log_added pushes into the list, detects an old server by reply ordering, and locks the pane while a request is in flight.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using OpenMascotAI.Diagnostics;
using OpenMascotAI.Localization;
using OpenMascotAI.Server;
using OpenMascotAI.Server.Protocol;
using OpenMascotAI.GUI.Widgets;

namespace OpenMascotAI.GUI.Log
{
    /// <summary>LogController의 대화 세션 부분(partial).</summary>
    public partial class LogController
    {
        /// <summary>왼쪽 패널 오브젝트 이름 — LogSessionPaneBaker가 굽고 WireLogWindow가 이 이름으로 찾는다.</summary>
        public const string SessionPaneName = "SessionPane";
        /// <summary>패널 위 "+ 새 대화" 버튼 이름.</summary>
        public const string SessionNewButtonName = "NewButton";
        /// <summary>패널의 목록 스크롤(ChatScroll 복제) 이름.</summary>
        public const string SessionScrollName = "SessionScroll";

        CanvasGroup _sessionPane;                 // 패널 루트(요청 중 interactable=false)
        Transform _sessionContent;                // SessionScroll/Viewport/Content — 행·안내가 붙는 곳
        GameObject _sessionNewButton;             // 구버전 서버면 숨긴다
        GameObject _sessionHint;                  // 목록 자리의 안내 한 줄(ChatRowBuilder.BuildHint)
        readonly List<SessionEntry> _sessions = new List<SessionEntry>();   // 마지막으로 받은 목록(정렬 뒤)
        int _currentSessionId;                    // 보고 있는(=서버 현재) 세션. 0 = 아직 모름(구버전·응답 전)
        bool _sessionsUnsupported;                // 구버전 서버 판정 결과
        readonly SessionSupportProbe _sessionProbe = new SessionSupportProbe();
        Coroutine _sessionProbeCo;
        int _sessionLoadSeq;                      // LoadSessions 호출 번호 — 늦은 응답 버리기(LoadFromServer의 _loadSeq와 같은 방식)
        bool _paneBusy;                           // 세션 요청 진행 중(전환·새로·이름·삭제)
        SessionRowId _renameRow;                  // 이름 바꾸는 중인 행
        TMP_InputField _renameField;              // 그 입력칸(검색 칸 복제)
        bool _renameDone;                         // 확정·취소를 한 번만(Enter의 onSubmit 뒤 onDeselect가 또 온다)
        int _renameSubmitFrame = -1;              // 원시 Enter 폴링과 onSubmit이 같은 프레임에 겹쳐도 한 번만

        /// <summary>보고 있는 세션 id(0 = 모름).</summary>
        public int CurrentSessionId => _currentSessionId;

        #region Pane Binding (패널 배선)

        /// <summary>부트스트랩이 LogPanel/SessionPane을 넘긴다(1회) — 새 대화 버튼·목록 Content를 찾고 버튼을 건다. 없으면 세션 기능 없이 예전처럼 동작.</summary>
        public void BindSessionPane(RectTransform pane)
        {
            if (pane == null) return;
            _sessionPane = pane.GetComponent<CanvasGroup>();
            if (_sessionPane == null) _sessionPane = pane.gameObject.AddComponent<CanvasGroup>();
            var btnTr = pane.Find(SessionNewButtonName);
            var btn = btnTr != null ? btnTr.GetComponent<Button>() : null;
            if (btn != null)
            {
                _sessionNewButton = btn.gameObject;
                btn.onClick.AddListener(BeginNewConversationFromPane);
            }
            else DebugLog.Verbose("[LogController] SessionPane/" + SessionNewButtonName + " 미발견 — 새 대화 버튼 배선 생략");
            var scrollTr = pane.Find(SessionScrollName);
            var scroll = scrollTr != null ? scrollTr.GetComponent<ScrollRect>() : null;
            _sessionContent = scroll != null ? scroll.content : null;
            if (_sessionContent == null) DebugLog.Verbose("[LogController] SessionPane/" + SessionScrollName + " Content 미발견 — 대화 목록 생략");
        }

        /// <summary>창을 닫을 때 — 이름 바꾸기·판정 코루틴·행·상태를 모두 비운다(다시 열면 서버에서 새로 받는다).</summary>
        private void ResetSessionPane()
        {
            CancelRename();
            StopSessionProbe();
            _sessionProbe.Reset();
            ++_sessionLoadSeq;
            ClearSessionRows();
            _sessions.Clear();
            _currentSessionId = 0;
            _sessionsUnsupported = false;
            LockPane(false);
        }

        /// <summary>요청 중 패널 잠금 — 겹친 전환·삭제를 막는다(§9 "마지막 요청이 이긴다" 대신 아예 겹치지 않게).</summary>
        private void LockPane(bool on)
        {
            _paneBusy = on;
            if (_sessionPane != null) _sessionPane.interactable = !on;
        }

        private void SetNewButtonVisible(bool on)
        {
            if (_sessionNewButton != null) _sessionNewButton.SetActive(on);
        }

        #endregion

        #region List (목록 읽기·그리기)

        /// <summary>서버에서 세션 목록을 받아 그린다(열기·재연결·새로·삭제 뒤). 미연결이면 대기 안내. 응답이 늦거나 실패하면 안내 한 줄(구버전 판정은 OnLogQueryReplied).</summary>
        private void LoadSessions()
        {
            if (_sessionContent == null) return;
            int seq = ++_sessionLoadSeq;
            CancelRename();
            StopSessionProbe();
            _sessionProbe.Reset();
            if (!IsServerConnected())
            {
                ClearSessionRows();
                ShowSessionHint(LogLiveView.HintWaitingServer);
                return;
            }
            _sessionProbe.Sent();
            _logRpc.ListSessions(reply =>
            {
                if (!_logsOpen || seq != _sessionLoadSeq) return;
                if (reply.NotConnected)
                {
                    // 보내기 직전에 끊겼다(합성 응답 — 서버 답이 아니라 구버전 판정에 쓰지 않는다). 재연결 때 ReloadIfOpen이 다시 읽는다.
                    _sessionProbe.Reset();
                    ClearSessionRows();
                    ShowSessionHint(LogLiveView.HintWaitingServer);
                    return;
                }
                if (reply.TimedOut)
                {
                    // 10초 안전망 — 구버전 판정은 순서 규칙(OnLogQueryReplied)이 했을 것이고, 여기는 목록만 못 읽은 것으로 안내한다.
                    if (!_sessionsUnsupported) { ClearSessionRows(); ShowSessionHint(SessionListView.HintLoadFailed); }
                    return;
                }
                _sessionProbe.Answered();
                StopSessionProbe();
                _sessionsUnsupported = false;      // 늦게라도 답하면 구버전이 아니다
                SetNewButtonVisible(true);
                if (!reply.Ok)
                {
                    ClearSessionRows();
                    ShowSessionHint(SessionListView.HintLoadFailed);
                    return;
                }
                _sessions.Clear();
                _sessions.AddRange(SessionListView.Sort(reply.Sessions));
                if (reply.CurrentSessionId > 0) _currentSessionId = reply.CurrentSessionId;
                RenderSessionRows();
            });
        }

        /// <summary>받아둔 목록으로 행을 다시 만든다(현재 세션 강조 포함). 이름 바꾸는 중이면 그 입력칸은 사라진다(호출부가 가린다).</summary>
        private void RenderSessionRows()
        {
            CancelRename();
            ClearSessionRows();
            if (_sessionContent == null) return;
            var font = ChatFont();
            foreach (var s in _sessions)
                SessionRowBuilder.Build(_sessionContent, s, s.Id == _currentSessionId, font, SwitchSession);
        }

        /// <summary>행·안내를 전부 지운다.</summary>
        private void ClearSessionRows()
        {
            _sessionHint = null;
            if (_sessionContent == null) return;
            foreach (Transform child in _sessionContent) Destroy(child.gameObject);
        }

        /// <summary>목록 자리에 안내 한 줄(null이면 지우기만).</summary>
        private void ShowSessionHint(string text)
        {
            if (_sessionHint != null) { Destroy(_sessionHint); _sessionHint = null; }
            if (string.IsNullOrEmpty(text) || _sessionContent == null) return;
            _sessionHint = ChatRowBuilder.BuildHint(_sessionContent, text, ChatFont());
        }

        #endregion

        #region Old Server Probe (구버전 서버 판정, §6-5)

        /// <summary>log_query_result가 왔다(LoadFromServer 응답 콜백) — session_list를 보내 놓고 기다리는 중이면 유예(2초)를 재기 시작한다.</summary>
        private void OnLogQueryReplied()
        {
            if (!_sessionProbe.Waiting) return;
            _sessionProbe.LogQueryArrived(Time.realtimeSinceStartup);
            if (_sessionProbeCo == null) _sessionProbeCo = StartCoroutine(SessionProbeRoutine());
        }

        private IEnumerator SessionProbeRoutine()
        {
            yield return new WaitForSecondsRealtime(SessionListView.OldServerGraceSec);
            _sessionProbeCo = null;
            if (_logsOpen && _sessionProbe.IsUnsupported(Time.realtimeSinceStartup)) ApplySessionsUnsupported();
        }

        private void StopSessionProbe()
        {
            if (_sessionProbeCo != null) { StopCoroutine(_sessionProbeCo); _sessionProbeCo = null; }
        }

        /// <summary>구버전 서버 — 목록 자리에 안내 한 줄, 새 대화 버튼 숨김. 로그 목록·검색·삭제·트레이 새 대화는 그대로다. 늦은 응답이 오면 LoadSessions 콜백이 되돌린다.</summary>
        private void ApplySessionsUnsupported()
        {
            _sessionsUnsupported = true;
            CancelRename();
            ClearSessionRows();
            ShowSessionHint(SessionListView.HintUnsupported);
            SetNewButtonVisible(false);
            LockPane(false);
        }

        #endregion

        #region Switch / New (전환·새 대화)

        /// <summary>행 클릭 — 현재 세션을 바꾸고(서버 포인터) 오른쪽 로그를 그 세션으로 다시 읽는다. 요청 중·같은 세션·이름 바꾸는 중이면 무시.</summary>
        public void SwitchSession(int sessionId)
        {
            if (_paneBusy || sessionId <= 0 || sessionId == _currentSessionId || _renameField != null) return;
            LockPane(true);
            _logRpc.SwitchSession(sessionId, reply =>
            {
                LockPane(false);
                if (!_logsOpen) return;
                if (!reply.Ok) { _actionManager.ErrorCharacterAction(1005, false); return; }
                _currentSessionId = reply.SessionId > 0 ? reply.SessionId : sessionId;
                RenderSessionRows();
                LoadFromServer();
            });
        }

        /// <summary>"+ 새 대화" — 확인 카드 없이 바로(트레이와 같은 ServerClient.RequestNewConversation). 결과는 말풍선 안내로, 시작됐으면 로그·목록을 다시 읽는다.
        /// created=false(빈 세션 재사용)면 "이미 새 대화예요"만.</summary>
        private void BeginNewConversationFromPane()
        {
            var server = GameManager.Instance != null ? GameManager.Instance.ServerClient : null;
            var queue = PendingNoticeRunner.Queue;
            if (server == null || !server.IsConnected)
            {
                queue.EnqueueRepeatable(NewConversationRequest.Notice(NewConversationOutcome.NotConnected));
                return;
            }
            if (server.NewConversationPending || _paneBusy)
            {
                queue.EnqueueRepeatable(NewConversationRequest.AlreadyPendingNotice);
                return;
            }
            CancelRename();
            LockPane(true);
            bool sent = server.RequestNewConversation(outcome =>
            {
                LockPane(false);   // 시간 초과 안내 뒤 늦은 결과가 한 번 더 올 수 있다 — 두 번 풀어도 무해
                queue.EnqueueRepeatable(NewConversationRequest.Notice(outcome));
                if (outcome == NewConversationOutcome.Started && _logsOpen)
                {
                    LoadFromServer();
                    LoadSessions();
                }
            });
            if (!sent)
            {
                LockPane(false);
                queue.EnqueueRepeatable(NewConversationRequest.AlreadyPendingNotice);
            }
        }

        #endregion

        #region Context Menu / Rename / Delete (우클릭·이름·삭제)

        /// <summary>세션 행 우클릭 메뉴 — 이름 바꾸기·이 대화 삭제(LogController.Update가 SessionRowId 히트 때 부른다).</summary>
        private void ShowSessionContextMenu(SessionRowId row)
        {
            if (row == null) return;
            int id = row.SessionId;
            var items = new List<(string label, System.Action run)>
            {
                (Loc.T("이름 바꾸기"), () => BeginRename(row)),
                (Loc.T("이 대화 삭제"), () => ConfirmDeleteSession(id)),
            };
            var canvasRect = _panelManager != null ? _panelManager.CanvasRect : null;
            OpenMascotAI.GUI.Widgets.ContextMenu.Show(canvasRect, Input.mousePosition, items.ToArray(), ChatFont());
        }

        /// <summary>이름 바꾸기 시작 — 툴바 검색 칸을 복제해 제목 자리에 올린다(검색 칸이 없는 구 씬이면 아무것도 안 한다).</summary>
        private void BeginRename(SessionRowId row)
        {
            if (row == null || _searchField == null || _paneBusy) return;
            CancelRename();
            int i = SessionListView.IndexOf(_sessions, row.SessionId);
            string current = i >= 0 ? (_sessions[i].Title ?? "") : "";
            _renameRow = row;
            _renameDone = false;
            _renameField = SessionRowBuilder.BeginRename(row, _searchField, current, SubmitRenameText, CancelRename);
            if (_renameField == null) _renameRow = null;
        }

        /// <summary>원시 Enter(한글 조합 중에는 onSubmit이 오지 않는다 — 검색 칸과 같은 이유) — 같은 프레임에 두 경로로 와도 한 번만.</summary>
        private void SubmitRename()
        {
            if (_renameField == null || Time.frameCount == _renameSubmitFrame) return;
            _renameSubmitFrame = Time.frameCount;
            SubmitRenameText(_renameField.text);
        }

        /// <summary>확정 — 입력칸을 거두고, 바뀐 제목(1~40자)이면 서버에 보낸다. 비었거나 같거나 너무 길면 아무것도 안 한다.</summary>
        private void SubmitRenameText(string text)
        {
            if (_renameDone) return;
            _renameDone = true;
            var row = _renameRow;
            var field = _renameField;
            _renameRow = null;
            _renameField = null;
            SessionRowBuilder.EndRename(row, field);
            if (row == null) return;
            int id = row.SessionId;
            string title = (text ?? "").Trim();
            int i = SessionListView.IndexOf(_sessions, id);
            string before = i >= 0 ? (_sessions[i].Title ?? "").Trim() : "";
            if (title.Length == 0 || title.Length > SessionListView.TitleMaxChars || title == before) return;
            LockPane(true);
            _logRpc.RenameSession(id, title, reply =>
            {
                LockPane(false);
                if (!_logsOpen) return;
                if (!reply.Ok) { _actionManager.ErrorCharacterAction(1006, false); return; }
                int j = SessionListView.IndexOf(_sessions, id);
                if (j >= 0) _sessions[j].Title = string.IsNullOrEmpty(reply.Title) ? title : reply.Title;
                RenderSessionRows();
            });
        }

        /// <summary>취소(포커스 상실·다른 곳 클릭·창 닫기·목록 다시 그리기) — 입력칸을 거두고 제목을 되돌린다. 확정 뒤에 또 오는 onDeselect는 무시된다.</summary>
        private void CancelRename()
        {
            if (_renameField == null && _renameRow == null) return;
            _renameDone = true;
            var row = _renameRow;
            var field = _renameField;
            _renameRow = null;
            _renameField = null;
            SessionRowBuilder.EndRename(row, field);
        }

        /// <summary>'이 대화 삭제' — 기존 확인 카드(AllDeleteAlert)를 세션 모드 문구로 띄운다. 답은 DeleteAllLogs(bool)이 받아 LastAnsweredSessionId로 DeleteSessionNow를 부른다.</summary>
        private void ConfirmDeleteSession(int sessionId)
        {
            if (_paneBusy || !_deletePrompt.BeginSession(sessionId)) return;
            _deleteTarget = null;
            ShowDeleteConfirm();
        }

        /// <summary>확인을 받은 세션을 지운다 — 성공하면 목록을 다시 읽고, 현재 세션을 지웠으면 응답의 새 현재 세션으로 로그도 다시 읽는다.</summary>
        private void DeleteSessionNow(int sessionId)
        {
            if (sessionId <= 0) return;
            OpenMascotAI.GUI.Widgets.ContextMenu.Close();
            LockPane(true);
            _logRpc.DeleteSession(sessionId, reply =>
            {
                LockPane(false);
                if (!_logsOpen) return;
                if (!reply.Ok) { _actionManager.ErrorCharacterAction(1007, false); return; }
                bool deletedCurrent = sessionId == _currentSessionId;
                if (reply.CurrentSessionId > 0) _currentSessionId = reply.CurrentSessionId;
                LoadSessions();
                if (deletedCurrent) LoadFromServer();
            });
        }

        #endregion

        #region Push (log_added 반영)

        /// <summary>붙인 푸시 한 건을 목록에 반영 — 그 세션 행을 맨 위로·건수+1·시각. 현재 세션 제목이 비어 있었으면(첫 말) 서버가 채운 자동 제목을 다시 읽는다.
        /// 이름 바꾸는 중이면 다시 그리지 않는다(입력칸을 지키려고 — 다음 갱신 때 반영).</summary>
        private void OnSessionLogAdded(LogData log)
        {
            if (log == null || _sessionsUnsupported || _sessionContent == null) return;
            int sid = log.session_id > 0 ? log.session_id : _currentSessionId;
            if (sid <= 0) return;
            bool touched = SessionListView.Touch(_sessions, sid, log.assistantTime);
            if (_renameField != null) return;
            if (touched) RenderSessionRows();
            int i = SessionListView.IndexOf(_sessions, _currentSessionId);
            if (i >= 0 && string.IsNullOrWhiteSpace(_sessions[i].Title)) LoadSessions();
        }

        #endregion
    }
}
```

- [ ] **Step 3: `LogController.cs` 수정**

`Update()`의 검색 Enter 폴링 바로 뒤에 추가:
```csharp
            // 이름 바꾸기 입력칸의 Enter — 검색 칸과 같은 이유로 원시 키도 본다(LogController.Sessions).
            if (_renameField != null && _renameField.isFocused && Keyboard.current != null
                && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame))
                SubmitRename();
```
우클릭 분기의 `if (results.Count > 0)` 안, `GetComponentInParent<LogID>()` 앞에 추가:
```csharp
                    // 왼쪽 대화 목록의 행이면 세션 메뉴(이름 바꾸기·이 대화 삭제) — 구버전 서버·요청 중에는 띄우지 않는다.
                    var sessionRow = results[0].gameObject.GetComponentInParent<SessionRowId>();
                    if (sessionRow != null)
                    {
                        if (!_sessionsUnsupported && !_paneBusy) ShowSessionContextMenu(sessionRow);
                        return;
                    }
```
`OnLogs()` 열기 분기의 `LoadFromServer();` 바로 뒤에 `LoadSessions();   // 왼쪽 대화 목록(LogController.Sessions) — log_query와 같은 큐를 지나므로 구버전 판정의 기준이 된다`를, 닫기 분기의 `CancelDeleteConfirm();` 바로 뒤에 `ResetSessionPane();   // 대화 목록·이름 바꾸기·판정 상태 정리`를 더한다. 머리글 주석의 짝 파일 목록에 `.Sessions(대화 목록)`를 더한다.

- [ ] **Step 4: `LogController.Live.cs` 수정**

`LoadFromServer` 응답 콜백에서 `if (!_logsOpen || seq != _loadSeq) return;` 바로 뒤에:
```csharp
                if (reply.SessionId > 0) _currentSessionId = reply.SessionId;   // 이 목록의 세션(구버전 0이면 그대로)
                OnLogQueryReplied();   // 구버전 판정 — session_list_result가 2초 안에 따라오는지(LogController.Sessions)
```
`ReloadIfOpen`을:
```csharp
        public void ReloadIfOpen()
        {
            if (!_logsOpen) return;
            LoadFromServer();
            LoadSessions();
        }
```
`AppendNow`의 첫 두 줄을:
```csharp
            if (!LogLiveView.ShouldAppend(KnownIds(), log.id, log.session_id, _currentSessionId)) return;   // 다른 세션·중복 푸시는 거른다
            OnSessionLogAdded(log);  // 왼쪽 목록 반영(맨 위로·건수·자동 제목) — 검색으로 숨는 행도 목록에는 반영한다
            if (!LogSearch.Matches(log.user, log.assistant, _query)) return;   // 검색 중이면 결과에 드는 새 대화만 붙인다(C12)
            _lastLogData.Add(log);   // '대화만 보기' 재그리기·중복 판정의 기준 목록에도 편입
```
머리글 주석에 "세션(2026-10-08): 응답의 session_id를 기억하고 다른 세션의 푸시는 거른다" 한 구절.

- [ ] **Step 5: `LogController.Deletion.cs` 수정**

`DeleteAllLogs`에서 `if (action == LogDeleteAction.DeleteOne) {…}` 블록 뒤, Task 1 후속이 넣은 `if (action != LogDeleteAction.DeleteAll) return;` 가드 **앞**에:
```csharp
            if (action == LogDeleteAction.DeleteSession)
            {
                DeleteSessionNow(_deletePrompt.LastAnsweredSessionId);   // 왼쪽 목록의 '이 대화 삭제'(LogController.Sessions)
                return;
            }
```
(그 가드의 주석 "세션 삭제 분기는 LogController.Sessions(2026-10-08)가 넣는다"는 지운다.)
전체 삭제 성공 분기(`DeleteAllprefabs(); _lastLogData?.Clear(); ShowEmptyHint(...)`) 끝에:
```csharp
                    _currentSessionId = 0;   // 서버가 세션을 전부 지우고 빈 세션 하나를 새로 만들었다 — 목록을 다시 읽는다
                    LoadSessions();
```
머리글 주석에 세션 모드 한 구절.

- [ ] **Step 6: `UiRuntimeBootstrap.Windows.cs` — `WireLogWindow` 끝에**

```csharp
            // 대화 세션 패널(2026-10-08) — LogSessionPaneBaker가 굽는다. 없으면(구 씬) 세션 기능 없이 예전 로그창으로 동작한다.
            var paneTr = logRt.Find(LogController.SessionPaneName) as RectTransform;
            if (paneTr != null) logCtrl.BindSessionPane(paneTr);
            else Debug.LogWarning("[UiBootstrap] LogPanel/" + LogController.SessionPaneName + " 미발견 (LogSessionPaneBaker 재실행 필요) — 대화 목록 배선 생략");
```
메서드 docstring의 경로 목록에 `LogPanel/SessionPane → LogController.BindSessionPane`을 더한다.

- [ ] **Step 7: `UiRuntimeBootstrap.DebugArgs.cs` — `-logwindow`**

머리글에 한 줄: `// -logwindow [-logwindowdelay <초>] [-logwindowsettle <초>]: 기동 delay초(기본 8) 뒤 로그 창을 열고 settle초(기본 4 — 서버 목록·세션 목록이 그려질 시간) 뒤 "[DebugArgs] -logwindow shown rect=x0,y0,x1,y1"을 남긴다(설명서 log.png 무인 촬영용).`
`InstallDebugSettingsTab` 아래에:
```csharp
        /// <summary>명령행에 -logwindow가 있으면 지연 뒤 로그 창을 열고 창 사각형을 로그로 남긴다. 없으면 아무것도 하지 않는다.</summary>
        static void InstallDebugLogWindow(GameManager gm, InstallContext ctx)
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-logwindow") < 0) return;
            float delay = ArgFloat(args, "-logwindowdelay", 8f), settle = ArgFloat(args, "-logwindowsettle", 4f);
            if (gm == null || gm.LogController == null || ctx.LogRt == null)
            { Debug.LogWarning("[DebugArgs] -logwindow — 로그 컨트롤러/루트 없음"); return; }
            gm.StartCoroutine(ShowLogWindow(gm.LogController, ctx.LogRt, delay, settle));
        }

        /// <summary>delay초 뒤 로그 창을 열고(이미 열려 있으면 앞으로) settle초 뒤 화면 사각형을 로그로 남긴다.</summary>
        static IEnumerator ShowLogWindow(OpenMascotAI.GUI.Log.LogController log, RectTransform logRt, float delay, float settle)
        {
            yield return new WaitForSecondsRealtime(delay);
            if (log == null) yield break;
            log.OpenOrFocus();
            yield return new WaitForSecondsRealtime(settle);
            Debug.Log($"[DebugArgs] -logwindow shown rect={ScreenRectOf(logRt)}");
        }
```
`UiRuntimeBootstrap.cs`의 `InstallDebugSettingsTab(gm, ctx);` 다음 줄에 `InstallDebugLogWindow(gm, ctx);   // -logwindow — 로그 창 스크린샷 무인 촬영용(인자 없으면 무동작)`.

- [ ] **Step 8: 배치 컴파일**

```powershell
Invoke-Unity @("-quit", "-logFile", "$proj\Logs\t3_compile.log")
Select-String -Path "$proj\Logs\t3_compile.log" -Pattern "error CS"
```
Expected: 0건. (`ContextMenu`는 `UnityEngine.ContextMenu` 특성과 이름이 겹쳐 기존 파일처럼 `OpenMascotAI.GUI.Widgets.ContextMenu`로 완전 수식했다.)

- [ ] **Step 9: 커밋**

```bash
cd OpenMascotAI_Client && git add Assets/Scripts/OpenMascotAI/GUI/Log/SessionRowBuilder.cs Assets/Scripts/OpenMascotAI/GUI/Log/SessionRowBuilder.cs.meta Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Sessions.cs Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Sessions.cs.meta Assets/Scripts/OpenMascotAI/GUI/Log/LogController.cs Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Live.cs Assets/Scripts/OpenMascotAI/GUI/Log/LogController.Deletion.cs Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.Windows.cs Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.DebugArgs.cs Assets/Scripts/OpenMascotAI/GUI/Bootstrap/UiRuntimeBootstrap.cs
git commit -m "feat(client): 로그 창 대화 목록 런타임 — 세션 행·전환·새 대화·이름·삭제·푸시 반영·구버전 판정·-logwindow (스펙 2026-10-08 §6-2)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>"
```

---
### Task 4: 씬 베이커 — `LogSessionPaneBaker`·`NewConversationCardBaker` + 베이크 실행 + i18n(client)

> 실행 완료(9e060772 + 후속). 실측: 툴바 원래 왼쪽 0 → 밀림 196px, 창 최소 폭 560 → 756(DraggableWindow·WindowResizeGrip 둘 다). 후속에서 코드가 아래 본문과 달라진 점(코드가 정본): `EnsurePane`의 형제 순서는 재베이크 때 옮기지 않는다(멱등 — 씬 바이트 동일 확인); 패널 위 = 툴바 **항목 띠**(28px)의 위(툴바 32px 가운데 정렬 보정 2px), 목록(SessionScroll) 위 = 채팅 영역 위와 같은 높이(`ButtonGap` 상수 대신 `chat.offsetMax.y - pane.offsetMax.y`), 복제한 Content VLG `spacing`은 `RowSpacing = 4`; `ServerFeatureUiBaker.Verify`는 2026-10-07 설정 탭 재정리로 ②(기타 탭 카드) 검사가 더 이상 맞지 않아 ①·③만 본다(기타 탭은 SettingsLayoutBaker·기동 자가 점검이 지킨다, 옛 검사 본문은 3fac0331). 후속 2(b26b5410): 복제 원본(AllDeleteButton)의 Danger 빨강을 물려받은 "+ 새 대화" 라벨을 `UiTheme.TextPrimary`로(SelfCheck가 색을 못 박는다), 창 최소 폭은 `firstBake` 추정 대신 `MinWindowWidth = 560 + 196 = 756` 상수로 고정(등식 검사), 버튼이 패널 위에 붙음·구분선이 간격 한가운데 검사 추가.

**Files:**
- Modify: `Assets/Scripts/OpenMascotAI/Editor/LogToolbarBaker.cs` (상수·헬퍼 공개)
- Create: `Assets/Scripts/OpenMascotAI/Editor/LogSessionPaneBaker.cs`, `Assets/Scripts/OpenMascotAI/Editor/NewConversationCardBaker.cs`
- Modify (베이커가): `Assets/Scenes/MainScene.unity`
- Modify (도구가): `Assets/Resources/Localization/en.json`

베이커는 `LogToolbarBaker`와 같은 규칙 — 멱등(있으면 제자리 정렬만), SelfCheck 실패면 예외(저장 안 함), 씬만 저장(AssetDatabase.SaveAssets 금지). 복제는 **씬 인스턴스째** `Instantiate` 뒤 언팩(스킨 공유).

- [ ] **Step 1: `LogToolbarBaker.cs` — 다른 베이커가 쓰는 상수·헬퍼 공개**

`const float EdgeInset = 12f;` → `public const float EdgeInset = 12f;`, `const float ToolBarGap = 8f;` → `public const float ToolBarGap = 8f;`, `const float FilterWidth = 172f, ItemHeight = 28f;` → `const float FilterWidth = 172f;` + `public const float ItemHeight = 28f;`(docstring 유지). `static void ClearAllPersistentCalls`·`static Transform FindInScene`·`static void MarkChanged` 세 헬퍼를 `internal static`으로. 머리글에 "LogSessionPaneBaker·NewConversationCardBaker가 상수·헬퍼를 공유한다" 한 구절.

- [ ] **Step 2: `Editor/LogSessionPaneBaker.cs`(새 파일)**

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Editor/LogSessionPaneBaker.cs
// MainScene 로그창(LogPanel)에 대화 세션 패널(스펙 2026-10-08 chat-sessions §6-1)을 굽는 에디터 베이커 — 왼쪽에 SessionPane(폭 176, 세로 스트레치:
// 위는 툴바 위·아래는 채팅 영역 아래)을 만들고 그 안에 NewButton("+ 새 대화", ToolBar/AllDeleteButton 복제)·SessionScroll(ChatScroll 복제, 행 없음)·
// Divider(1px)를 두며, ToolBar·ChatScroll의 왼쪽을 패널 오른쪽 + 간격으로 민다. 창 최소 폭(DraggableWindow·WindowResizeGrip의 MinSize.x, 둘 다)은
// 첫 베이크 때 "툴바가 밀린 만큼" 늘려(하한 744) LogToolbarBaker.Verify의 최소 폭 계산이 전과 같게 둔다. 배선은 런타임(WireLogWindow →
// LogController.BindSessionPane). 실행: 메뉴 Tools/OpenMascotAI/Bake Log Session Pane 또는 -executeMethod OpenMascotAI.EditorTools.LogSessionPaneBaker.Bake
// (저장)·Verify(저장 없이 검사). 멱등. 베이크 뒤 LogToolbarBaker.Verify도 돌려 두 베이커가 서로를 깨지 않았는지 본다.
// EN: Editor baker for the log window's session pane: left pane with the "+ New chat" button (cloned delete-all button), the session
//     scroll (cloned chat scroll, no rows) and a divider; shifts the toolbar/chat area right and widens the window minimum by the same
//     amount on the first bake. Idempotent; wired at runtime by WireLogWindow.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.GUI.Log;
using OpenMascotAI.GUI.Window;
using OpenMascotAI.Layout;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OpenMascotAI.EditorTools
{
    /// <summary>로그창 대화 세션 패널 베이크(멱등) + 저장 없는 검증.</summary>
    public static class LogSessionPaneBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string PanelPath = "GUI/TotalCanvas/LogPanel";
        /// <summary>패널 폭(px).</summary>
        public const float PaneWidth = 176f;
        /// <summary>패널과 툴바·채팅 영역 사이 간격(px).</summary>
        public const float PaneGap = 8f;
        /// <summary>패널 왼쪽 여백(px) — 툴바 안 항목 여백과 같은 값.</summary>
        const float EdgeInset = LogToolbarBaker.EdgeInset;
        /// <summary>새 대화 버튼 높이(px) — 툴바 항목 높이와 같다.</summary>
        const float ItemHeight = LogToolbarBaker.ItemHeight;
        /// <summary>버튼과 목록 사이 간격(px).</summary>
        const float ButtonGap = 8f;
        /// <summary>새 대화 버튼 라벨(씬에 구워져 번역 키가 된다 — Editor 폴더라 스캐너는 씬에서 모은다).</summary>
        public const string NewButtonLabel = "+ 새 대화";
        /// <summary>구분선 오브젝트 이름.</summary>
        public const string DividerName = "Divider";
        /// <summary>창 최소 폭 하한 — 패널을 넣기 전 값(560) + 패널 폭 + 간격.</summary>
        public const float MinWindowWidthFloor = 560f + PaneWidth + PaneGap;
        /// <summary>툴바·채팅 영역의 새 왼쪽 오프셋(px).</summary>
        static float ShiftedLeft => EdgeInset + PaneWidth + PaneGap;

        /// <summary>진입점 — 패널·버튼·스크롤·구분선 → 툴바/채팅 영역 이동 → 창 최소 폭(첫 베이크만) → SelfCheck 통과 시 씬 저장.</summary>
        [MenuItem("Tools/OpenMascotAI/Bake Log Session Pane")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var panel = LogToolbarBaker.FindInScene(scene, PanelPath) as RectTransform ?? throw new Exception(PanelPath + " 없음");
            var toolbar = panel.Find("ToolBar") as RectTransform ?? throw new Exception("LogPanel/ToolBar 없음");
            var chat = panel.Find("ChatScroll") as RectTransform ?? throw new Exception("LogPanel/ChatScroll 없음");
            var deleteButton = toolbar.Find("AllDeleteButton") as RectTransform ?? throw new Exception("ToolBar/AllDeleteButton 없음(복제 원본)");
            if (panel.GetComponent<LayoutGroup>() != null) throw new Exception("LogPanel에 LayoutGroup이 있다 — 앵커 배치 전제가 깨진다");

            bool firstBake = panel.Find(LogController.SessionPaneName) == null;
            float shift = ShiftedLeft - toolbar.offsetMin.x;   // 첫 베이크: 툴바가 밀리는 폭. 재실행: 0

            var pane = EnsurePane(panel, toolbar, chat);
            var newButton = EnsureNewButton(pane, deleteButton);
            var scroll = EnsureSessionScroll(pane, chat);
            EnsureDivider(pane);
            ShiftRight(toolbar, chat);
            if (firstBake) WidenMinSize(panel, shift);

            SelfCheck(panel, pane, toolbar, chat, newButton, scroll);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            var win = panel.GetComponent<DraggableWindow>();
            Debug.Log($"[LogSessionPaneBaker] OK — 패널 {PaneWidth}px, 툴바/채팅 왼쪽 {ShiftedLeft}px(밀림 {shift:F0}px, 첫 베이크 {firstBake}), 창 최소 폭 {win.MinSize.x:F0}px");
        }

        /// <summary>검증만(씬 저장 없음).</summary>
        [MenuItem("Tools/OpenMascotAI/Verify Log Session Pane")]
        public static void Verify()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var panel = LogToolbarBaker.FindInScene(scene, PanelPath) as RectTransform ?? throw new Exception(PanelPath + " 없음");
            var toolbar = panel.Find("ToolBar") as RectTransform ?? throw new Exception("LogPanel/ToolBar 없음");
            var chat = panel.Find("ChatScroll") as RectTransform ?? throw new Exception("LogPanel/ChatScroll 없음");
            var pane = panel.Find(LogController.SessionPaneName) as RectTransform ?? throw new Exception("LogPanel/" + LogController.SessionPaneName + " 없음");
            var newButton = pane.Find(LogController.SessionNewButtonName) as RectTransform ?? throw new Exception(LogController.SessionNewButtonName + " 없음");
            var scroll = pane.Find(LogController.SessionScrollName) as RectTransform ?? throw new Exception(LogController.SessionScrollName + " 없음");
            SelfCheck(panel, pane, toolbar, chat, newButton, scroll);
            Debug.Log("[LogSessionPaneBaker] VERIFY OK");
        }

        /// <summary>패널 루트(CanvasGroup 포함) — 왼쪽 앵커·세로 스트레치, 왼쪽 여백 EdgeInset, 폭 PaneWidth, 위는 툴바 위·아래는 채팅 영역 아래.
        /// 툴바 위 = 채팅 영역 위 여백 − 툴바 높이 − 툴바 아래 간격(LogToolbarBaker가 검증하는 관계라 피벗·앵커 가정이 필요 없다).</summary>
        static RectTransform EnsurePane(RectTransform panel, RectTransform toolbar, RectTransform chat)
        {
            var pane = panel.Find(LogController.SessionPaneName) as RectTransform;
            if (pane == null)
            {
                var go = new GameObject(LogController.SessionPaneName, typeof(RectTransform), typeof(CanvasGroup));
                pane = (RectTransform)go.transform;
                pane.SetParent(panel, false);
            }
            if (pane.GetComponent<CanvasGroup>() == null) pane.gameObject.AddComponent<CanvasGroup>();
            pane.SetSiblingIndex(chat.GetSiblingIndex());
            pane.anchorMin = new Vector2(0f, 0f);
            pane.anchorMax = new Vector2(0f, 1f);
            pane.pivot = new Vector2(0f, 1f);
            float top = chat.offsetMax.y + toolbar.sizeDelta.y + LogToolbarBaker.ToolBarGap;   // 음수(위 여백)
            pane.offsetMin = new Vector2(EdgeInset, chat.offsetMin.y);
            pane.offsetMax = new Vector2(EdgeInset + PaneWidth, top);
            LogToolbarBaker.MarkChanged(pane);
            return pane;
        }

        /// <summary>"+ 새 대화" — AllDeleteButton을 복제·언팩(외관 공유), 패널 위에 가로 스트레치·높이 ItemHeight, 라벨 교체, 영속 이벤트 제거.</summary>
        static RectTransform EnsureNewButton(RectTransform pane, RectTransform deleteButton)
        {
            var btn = pane.Find(LogController.SessionNewButtonName) as RectTransform;
            if (btn == null)
            {
                var go = UnityEngine.Object.Instantiate(deleteButton.gameObject, pane);
                go.name = LogController.SessionNewButtonName;
                if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
                    PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                btn = (RectTransform)go.transform;
            }
            btn.SetAsFirstSibling();
            btn.anchorMin = new Vector2(0f, 1f);
            btn.anchorMax = new Vector2(1f, 1f);
            btn.pivot = new Vector2(0.5f, 1f);
            btn.offsetMin = new Vector2(0f, -ItemHeight);
            btn.offsetMax = new Vector2(0f, 0f);
            LogToolbarBaker.MarkChanged(btn);
            var label = btn.GetComponentInChildren<TMP_Text>(true) ?? throw new Exception("NewButton 라벨 TMP 없음");
            label.text = NewButtonLabel;
            label.fontSize = UiTheme.FontSmall;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.alignment = TextAlignmentOptions.Center;
            LogToolbarBaker.MarkChanged(label);
            LogToolbarBaker.ClearAllPersistentCalls(btn);   // 원본의 AlertDisplay 호출이 딸려 오면 누를 때마다 전체 삭제 카드가 뜬다
            return btn;
        }

        /// <summary>목록 스크롤 — ChatScroll을 복제·언팩(ScrollRect·Viewport·Content VLG 구조 공유), 버튼 아래 간격부터 바닥까지, 세로만, 자식 행 없음,
        /// 복제본 밖(원본)을 가리키는 스크롤바 참조는 끊는다, 영속 이벤트 제거.</summary>
        static RectTransform EnsureSessionScroll(RectTransform pane, RectTransform chat)
        {
            var scroll = pane.Find(LogController.SessionScrollName) as RectTransform;
            if (scroll == null)
            {
                var go = UnityEngine.Object.Instantiate(chat.gameObject, pane);
                go.name = LogController.SessionScrollName;
                if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
                    PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                scroll = (RectTransform)go.transform;
            }
            scroll.SetSiblingIndex(1);
            scroll.anchorMin = Vector2.zero;
            scroll.anchorMax = Vector2.one;
            scroll.pivot = new Vector2(0.5f, 0.5f);
            scroll.offsetMin = Vector2.zero;
            scroll.offsetMax = new Vector2(0f, -(ItemHeight + ButtonGap));
            LogToolbarBaker.MarkChanged(scroll);
            var sr = scroll.GetComponent<ScrollRect>() ?? throw new Exception("SessionScroll에 ScrollRect 없음");
            sr.horizontal = false;
            sr.vertical = true;
            if (sr.horizontalScrollbar != null && !sr.horizontalScrollbar.transform.IsChildOf(scroll)) sr.horizontalScrollbar = null;
            if (sr.verticalScrollbar != null && !sr.verticalScrollbar.transform.IsChildOf(scroll)) sr.verticalScrollbar = null;
            LogToolbarBaker.MarkChanged(sr);
            var content = sr.content ?? throw new Exception("SessionScroll ScrollRect.content 없음");
            if (!content.IsChildOf(scroll)) throw new Exception("SessionScroll content가 복제본 밖(원본 ChatScroll)을 가리킨다");
            for (int i = content.childCount - 1; i >= 0; i--)   // 행은 런타임 전용 — 복제에 딸려 온 자식이 있으면 지운다
                UnityEngine.Object.DestroyImmediate(content.GetChild(i).gameObject);
            LogToolbarBaker.ClearAllPersistentCalls(scroll);
            return scroll;
        }

        /// <summary>패널과 툴바·채팅 영역 사이 간격 한가운데의 1px 세로선(SurfaceBorder, 클릭 투과).</summary>
        static void EnsureDivider(RectTransform pane)
        {
            var div = pane.Find(DividerName) as RectTransform;
            if (div == null)
            {
                var go = new GameObject(DividerName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                div = (RectTransform)go.transform;
                div.SetParent(pane, false);
            }
            div.SetSiblingIndex(2);
            div.anchorMin = new Vector2(1f, 0f);
            div.anchorMax = new Vector2(1f, 1f);
            div.pivot = new Vector2(0.5f, 0.5f);
            div.offsetMin = new Vector2(PaneGap * 0.5f - 0.5f, 0f);
            div.offsetMax = new Vector2(PaneGap * 0.5f + 0.5f, 0f);
            LogToolbarBaker.MarkChanged(div);
            var img = div.GetComponent<Image>();
            img.sprite = null;
            img.color = UiTheme.SurfaceBorder;
            img.raycastTarget = false;
            LogToolbarBaker.MarkChanged(img);
        }

        /// <summary>툴바·채팅 영역의 왼쪽을 패널 오른쪽 + 간격으로(멱등 — 절대값).</summary>
        static void ShiftRight(RectTransform toolbar, RectTransform chat)
        {
            if (!Mathf.Approximately(toolbar.offsetMin.x, ShiftedLeft))
            {
                toolbar.offsetMin = new Vector2(ShiftedLeft, toolbar.offsetMin.y);
                LogToolbarBaker.MarkChanged(toolbar);
            }
            if (!Mathf.Approximately(chat.offsetMin.x, ShiftedLeft))
            {
                chat.offsetMin = new Vector2(ShiftedLeft, chat.offsetMin.y);
                LogToolbarBaker.MarkChanged(chat);
            }
        }

        /// <summary>창 최소 폭을 툴바가 밀린 만큼 늘린다(하한 MinWindowWidthFloor) — DraggableWindow와 ResizeGrip 둘 다(씬에 각각 직렬화돼 있다).</summary>
        static void WidenMinSize(RectTransform panel, float shift)
        {
            var window = panel.GetComponent<DraggableWindow>() ?? throw new Exception("LogPanel에 DraggableWindow 없음");
            float x = Mathf.Max(window.MinSize.x + Mathf.Max(0f, shift), MinWindowWidthFloor);
            window.MinSize = new Vector2(x, window.MinSize.y);
            LogToolbarBaker.MarkChanged(window);
            var grip = panel.GetComponentInChildren<WindowResizeGrip>(true);
            if (grip != null)
            {
                grip.MinSize = new Vector2(x, grip.MinSize.y);
                LogToolbarBaker.MarkChanged(grip);
            }
        }

        /// <summary>
        /// 베이크 결과 검증 — 패널 앵커·여백·폭·CanvasGroup·위아래 정렬, 자식 순서(NewButton·SessionScroll·Divider), 버튼(라벨·크기·Button·FontSmall),
        /// 스크롤(세로만·content가 안쪽·행 없음·버튼 아래 간격), 구분선, 툴바·채팅 영역 왼쪽 = 패널 오른쪽 + 간격, 창 최소 폭 하한·그립 일치,
        /// 패널 안 영속 이벤트 없음·글자 크기 토큰. 실패 시 예외.
        /// </summary>
        static void SelfCheck(RectTransform panel, RectTransform pane, RectTransform toolbar, RectTransform chat, RectTransform newButton, RectTransform scroll)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }

            Must(Mathf.Approximately(pane.anchorMin.x, 0f) && Mathf.Approximately(pane.anchorMax.x, 0f), "패널이 왼쪽 앵커가 아님");
            Must(Mathf.Approximately(pane.anchorMin.y, 0f) && Mathf.Approximately(pane.anchorMax.y, 1f), "패널이 세로 스트레치가 아님");
            Must(Mathf.Approximately(pane.offsetMin.x, EdgeInset), $"패널 왼쪽 여백이 {EdgeInset}px가 아님");
            Must(Mathf.Approximately(pane.offsetMax.x - pane.offsetMin.x, PaneWidth), $"패널 폭이 {PaneWidth}px가 아님");
            Must(pane.GetComponent<CanvasGroup>() != null, "패널에 CanvasGroup이 없다(요청 중 잠금)");
            Must(Mathf.Approximately(pane.offsetMin.y, chat.offsetMin.y), "패널 아래가 채팅 영역 아래와 다름");
            Must(Mathf.Approximately(pane.offsetMax.y, chat.offsetMax.y + toolbar.sizeDelta.y + LogToolbarBaker.ToolBarGap), "패널 위가 툴바 위와 다름");

            Must(pane.childCount == 3, $"패널 자식이 {pane.childCount}개 (기대 3: NewButton·SessionScroll·Divider)");
            Must(newButton.GetSiblingIndex() == 0 && scroll.GetSiblingIndex() == 1 && pane.Find(DividerName)?.GetSiblingIndex() == 2, "패널 자식 순서");

            Must(newButton.GetComponent<Button>() != null, "NewButton에 Button이 없다");
            Must(Mathf.Approximately(newButton.anchorMin.y, 1f) && Mathf.Approximately(newButton.anchorMax.y, 1f), "NewButton이 위 앵커가 아님");
            Must(Mathf.Approximately(newButton.anchorMin.x, 0f) && Mathf.Approximately(newButton.anchorMax.x, 1f), "NewButton이 가로 스트레치가 아님");
            Must(Mathf.Approximately(newButton.offsetMax.y - newButton.offsetMin.y, ItemHeight), $"NewButton 높이가 {ItemHeight}px가 아님");
            var label = newButton.GetComponentInChildren<TMP_Text>(true);
            Must(label != null && label.text == NewButtonLabel, $"NewButton 라벨이 '{NewButtonLabel}'이 아니다");
            Must(Mathf.Approximately(label.fontSize, UiTheme.FontSmall), "NewButton 라벨 글자 크기가 FontSmall이 아님");

            var sr = scroll.GetComponent<ScrollRect>();
            Must(sr != null && sr.vertical && !sr.horizontal, "SessionScroll이 세로 전용 ScrollRect가 아님");
            Must(sr.content != null && sr.content.IsChildOf(scroll), "SessionScroll content가 안쪽이 아님");
            Must(sr.content.childCount == 0, "SessionScroll Content에 구워진 자식이 있다(행은 런타임 전용)");
            Must(sr.verticalScrollbar == null || sr.verticalScrollbar.transform.IsChildOf(scroll), "SessionScroll이 바깥 스크롤바를 가리킨다");
            Must(Mathf.Approximately(scroll.offsetMax.y, -(ItemHeight + ButtonGap)), "SessionScroll 위 여백이 버튼 높이 + 간격이 아님");
            Must(Mathf.Approximately(scroll.anchorMin.y, 0f) && Mathf.Approximately(scroll.offsetMin.y, 0f), "SessionScroll이 바닥까지 닿지 않는다");

            var div = pane.Find(DividerName)?.GetComponent<Image>();
            Must(div != null && !div.raycastTarget && ColorClose(div.color, UiTheme.SurfaceBorder), "구분선(Image·클릭 투과·SurfaceBorder)");

            Must(Mathf.Approximately(toolbar.offsetMin.x, pane.offsetMax.x + PaneGap), $"툴바 왼쪽({toolbar.offsetMin.x:F0})이 패널 오른쪽 + {PaneGap}이 아님");
            Must(Mathf.Approximately(chat.offsetMin.x, pane.offsetMax.x + PaneGap), $"채팅 영역 왼쪽({chat.offsetMin.x:F0})이 패널 오른쪽 + {PaneGap}이 아님");

            var window = panel.GetComponent<DraggableWindow>() ?? throw new Exception("LogPanel에 DraggableWindow 없음");
            Must(window.MinSize.x >= MinWindowWidthFloor, $"창 최소 폭 {window.MinSize.x:F0} < 하한 {MinWindowWidthFloor:F0}");
            var grip = panel.GetComponentInChildren<WindowResizeGrip>(true);
            Must(grip == null || Mathf.Approximately(grip.MinSize.x, window.MinSize.x), "ResizeGrip.MinSize.x가 DraggableWindow.MinSize.x와 다름");

            var allowed = new System.Collections.Generic.HashSet<float> { UiTheme.FontHeading, UiTheme.FontDialog, UiTheme.FontBody, UiTheme.FontTitle, UiTheme.FontMedium, UiTheme.FontSmall };
            foreach (var t in pane.GetComponentsInChildren<TMP_Text>(true))
                Must(allowed.Contains(t.fontSize), $"글자 크기 {t.fontSize}가 UiTheme 토큰이 아님: {t.name}");
            foreach (var c in pane.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                var it = new SerializedObject(c).GetIterator();
                while (it.NextVisible(true))
                    if (it.propertyType == SerializedPropertyType.Generic && it.propertyPath.EndsWith("m_PersistentCalls.m_Calls") && it.isArray)
                        Must(it.arraySize == 0, $"패널에 영속 이벤트가 남아 있다: {c.GetType().Name}.{it.propertyPath} — 배선은 런타임 전용");
            }
        }

        /// <summary>씬 YAML 왕복(소수 자릿수)을 견디는 색 비교.</summary>
        static bool ColorClose(Color a, Color b)
            => Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f && Mathf.Abs(a.a - b.a) < 0.01f;
    }
}
```

- [ ] **Step 3: `Editor/NewConversationCardBaker.cs`(새 파일)**

```csharp
// ──────────────────────────────────────────────────────────────────────────────
// Editor/NewConversationCardBaker.cs
// "새 대화 시작" 확인 카드(Dimmers/NewConversationAlert — ServerFeatureUiBaker가 만들었다)의 본문 문구만 NewConversationRequest.ConfirmBody로 다시 굽는다
// (대화 세션 2026-10-08: "지금 대화는 목록에 남고…"). ServerFeatureUiBaker는 2026-10-07 설정 탭 재정리 뒤 Bake 금지(보관용)라 이 작은 베이커를 둔다.
// 머리·버튼 라벨은 그대로이고 Verify가 네 문구를 모두 대조한다. 실행: 메뉴 Tools/OpenMascotAI/Bake New Conversation Card Text 또는
// -executeMethod OpenMascotAI.EditorTools.NewConversationCardBaker.Bake(저장)·Verify(저장 없이 검사). 멱등. 씬만 저장.
// EN: Re-bakes only the body text of the "start a new conversation" confirm card from NewConversationRequest.ConfirmBody
//     (ServerFeatureUiBaker is retired for Bake); Verify checks title/body/button labels.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using OpenMascotAI.GUI.Widgets;
using OpenMascotAI.Server.Protocol;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OpenMascotAI.EditorTools
{
    /// <summary>새 대화 확인 카드 본문 문구 재베이크 + 검증.</summary>
    public static class NewConversationCardBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string PopupPath = ServerFeatureUiBaker.DimmersPath + "/" + NewConversationPrompt.PopupName;

        /// <summary>본문을 상수로 맞추고 SelfCheck 뒤 씬 저장.</summary>
        [MenuItem("Tools/OpenMascotAI/Bake New Conversation Card Text")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var popup = LogToolbarBaker.FindInScene(scene, PopupPath) ?? throw new Exception(PopupPath + " 없음 — ServerFeatureUiBaker가 먼저 만들었어야 한다");
            var body = TextOf(popup, "Alert/Main/Text (TMP)") ?? throw new Exception("카드 본문 TMP 없음");
            body.text = NewConversationRequest.ConfirmBody;
            LogToolbarBaker.MarkChanged(body);
            SelfCheck(popup);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            Debug.Log("[NewConversationCardBaker] OK — 본문: " + NewConversationRequest.ConfirmBody);
        }

        /// <summary>검증만(씬 저장 없음).</summary>
        [MenuItem("Tools/OpenMascotAI/Verify New Conversation Card Text")]
        public static void Verify()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var popup = LogToolbarBaker.FindInScene(scene, PopupPath) ?? throw new Exception(PopupPath + " 없음");
            SelfCheck(popup);
            Debug.Log("[NewConversationCardBaker] VERIFY OK");
        }

        /// <summary>머리·본문·확인·취소 네 문구가 NewConversationRequest 상수와 같은지, 카드가 기본 꺼짐인지.</summary>
        static void SelfCheck(Transform popup)
        {
            void Must(bool ok, string what) { if (!ok) throw new Exception("SelfCheck 실패: " + what); }
            Must(!popup.gameObject.activeSelf, "카드는 기본 꺼짐");
            Must(TextOf(popup, "Alert/Head/Text (TMP)")?.text == NewConversationRequest.ConfirmTitle, "카드 머리 문구");
            Must(TextOf(popup, "Alert/Main/Text (TMP)")?.text == NewConversationRequest.ConfirmBody, "카드 본문 문구");
            Must(popup.Find(NewConversationPrompt.OkPath)?.GetComponentInChildren<TMP_Text>(true)?.text == NewConversationRequest.ConfirmOk, "확인 버튼 라벨");
            Must(popup.Find(NewConversationPrompt.CancelPath)?.GetComponentInChildren<TMP_Text>(true)?.text == NewConversationRequest.ConfirmCancel, "취소 버튼 라벨");
        }

        static TMP_Text TextOf(Transform root, string path) => root.Find(path)?.GetComponent<TMP_Text>();
    }
}
```

- [ ] **Step 4: 컴파일 + 베이크 실행(순서대로, 각 1분쯤)**

```powershell
Invoke-Unity @("-quit", "-logFile", "$proj\Logs\t4_compile.log");  Select-String "$proj\Logs\t4_compile.log" -Pattern "error CS"
Invoke-Unity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.LogSessionPaneBaker.Bake", "-logFile", "$proj\Logs\t4_pane_bake.log")
Select-String "$proj\Logs\t4_pane_bake.log" -Pattern "LogSessionPaneBaker|SelfCheck|Exception"
git -C $proj diff --stat Assets/Scenes/MainScene.unity
Invoke-Unity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.LogSessionPaneBaker.Bake", "-logFile", "$proj\Logs\t4_pane_bake2.log")   # 멱등 확인
git -C $proj diff --stat Assets/Scenes/MainScene.unity      # 두 번째 Bake 뒤에도 같은 변경량
Invoke-Unity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.LogToolbarBaker.Verify", "-logFile", "$proj\Logs\t4_toolbar_verify.log")
Invoke-Unity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.LogSessionPaneBaker.Verify", "-logFile", "$proj\Logs\t4_pane_verify.log")
Invoke-Unity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.NewConversationCardBaker.Bake", "-logFile", "$proj\Logs\t4_card_bake.log")
Invoke-Unity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.ServerFeatureUiBaker.Verify", "-logFile", "$proj\Logs\t4_feature_verify.log")
Invoke-Unity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.NewConversationCardBaker.Verify", "-logFile", "$proj\Logs\t4_card_verify.log")
```
Expected: 컴파일 0 에러; 첫 Bake 로그에 `[LogSessionPaneBaker] OK — … 밀림 N px, 첫 베이크 True, 창 최소 폭 ≥ 744`; 두 번째 Bake도 OK이고 씬 diff 크기가 같다(멱등); `LogToolbarBaker VERIFY OK`(툴바 자식 3·최소 폭 규칙 그대로); `LogSessionPaneBaker VERIFY OK`; 카드 Bake OK; `ServerFeatureUiBaker VERIFY OK`(본문이 새 상수와 같아 통과); 카드 VERIFY OK. 어느 단계든 `SelfCheck 실패`/`Exception`이면 멈추고 원인(실제 씬 앵커 값)을 보고한다 — 씬을 손으로 고치지 않는다. 밀림 N과 창 최소 폭 값을 보고에 적는다.

- [ ] **Step 5: i18n(client) — 씬·코드의 새 키 채우기**

```bash
cd C:/Users/RPIO_DEV_EX/Documents/GitHub/OpenMascotAI
python scripts/i18n/i18n_scan.py sync
python scripts/i18n/i18n_scan.py missing client
```
Expected: 다음 13개(다른 키가 더 보이면 같은 톤으로 영어를 짓는다). 스크래치에 `sessions-client-en.json`:
```json
{
  "+ 새 대화": "+ New chat",
  "새 대화": "New chat",
  "이 서버는 대화 목록을 지원하지 않아요": "This server does not support the conversation list",
  "대화 목록을 읽지 못했어요": "Could not load the conversation list",
  "이름 바꾸기": "Rename",
  "이 대화 삭제": "Delete this conversation",
  "이 대화를 목록에서 지울까요?\n이 대화와 거기서 추출한 기억이 지워지며 되돌릴 수 없습니다.": "Delete this conversation from the list?\nThe conversation and the memories extracted from it will be deleted. This cannot be undone.",
  "지금 대화는 목록에 남고 새 대화를 시작해요. 로그 창에서 언제든 돌아올 수 있어요.": "The current conversation stays in the list and a new one starts. You can return to it any time from the log window.",
  "새 대화를 시작했어요.": "Started a new conversation.",
  "이미 새 대화예요.": "This is already a new conversation.",
  "그 대화로 옮겨 가지 못했어요. 잠시 뒤 다시 해 주세요.": "Could not switch to that conversation. Please try again in a moment.",
  "대화 제목을 바꾸지 못했어요. 잠시 뒤 다시 해 주세요.": "Could not rename the conversation. Please try again in a moment.",
  "그 대화를 지우지 못했어요. 잠시 뒤 다시 해 주세요.": "Could not delete that conversation. Please try again in a moment."
}
```
```bash
python scripts/i18n/i18n_scan.py fill client <스크래치>/sessions-client-en.json
python scripts/i18n/i18n_scan.py missing client        # []
python scripts/i18n/i18n_scan.py violations OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/Log
python scripts/i18n/i18n_scan.py violations OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server
python -m pytest scripts/i18n -q
```
Expected: `missing client` 빈 목록, `violations` 두 경로 모두 이 작업이 더한 줄 없음(있으면 해당 줄에 `Loc.T` 감싸기 또는 `// loc-ignore`), `scripts/i18n` 44 passed(stale 키 — 옛 ConfirmBody·옛 Started 문구 — 는 `sync`가 지웠다).

- [ ] **Step 6: 씬 폰트 게이트**

```powershell
Invoke-Unity @("-runTests", "-testPlatform", "EditMode", "-testFilter", "OpenMascotAI.Layout.Tests.SceneFontScaleTests", "-testResults", "$proj\Logs\t4_font.xml", "-logFile", "$proj\Logs\t4_font.log")
Select-String "$proj\Logs\t4_font.xml" -Pattern '<test-run ' | Select-Object -First 1
```
Expected: `failed="0"`(패널의 TMP는 FontSmall뿐).

- [ ] **Step 7: 커밋**

```bash
cd OpenMascotAI_Client && git add Assets/Scripts/OpenMascotAI/Editor/LogToolbarBaker.cs Assets/Scripts/OpenMascotAI/Editor/LogSessionPaneBaker.cs Assets/Scripts/OpenMascotAI/Editor/LogSessionPaneBaker.cs.meta Assets/Scripts/OpenMascotAI/Editor/NewConversationCardBaker.cs Assets/Scripts/OpenMascotAI/Editor/NewConversationCardBaker.cs.meta Assets/Scenes/MainScene.unity Assets/Resources/Localization/en.json
git commit -m "feat(client): 로그 창 세션 패널 베이크(LogSessionPaneBaker)·새 대화 카드 문구 재베이크·번역 표 (스펙 2026-10-08 §6-1·§6-4)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>"
```

---
### Task 5: 클라 게이트 — EditMode 전체·플레이어 빌드·무인 캡처(`-logwindow`)

> 실행 결과(2026-10-08): EditMode 3235/3234/1(기준선 3209 + 26, 실패 1건은 기존 OrtUnityEnvTest), 플레이어 빌드 성공(IL2CPP, 로그 표식은 `[PlayerBuild] Succeeded errors=0` — Unity 6000.3은 `Build succeeded`를 찍지 않는다), 캡처는 서버가 꺼져 있어 건너뜀(조건 확인 스크립트 `scratchpad\task5\capture_gate.ps1`). 재시도 때 알아둘 것: 설정 키는 `server.ip`/`server.port`(문자열), 파일 색인은 `misc.fileIndexOn`이 아니라 `jarvis.fileIndexOn`, 사본에서는 `misc.dailyGreeting`도 끈다(인사 턴이 실제 기록에 들어가지 않게).

**Files:** 코드 변경 없음(검증·캡처 전용). 산출물은 스크래치 폴더에만.

- [ ] **Step 1: EditMode 전체**

```powershell
Invoke-Unity @("-runTests", "-testPlatform", "EditMode", "-testResults", "$proj\Logs\sessions_editmode.xml", "-logFile", "$proj\Logs\sessions_editmode.log")
Select-String "$proj\Logs\sessions_editmode.xml" -Pattern '<test-run ' | Select-Object -First 1
Select-String "$proj\Logs\sessions_editmode.xml" -Pattern 'result="Failed"' | Select-String -Pattern 'test-case' | Select-Object -First 5
```
Expected: 실패 1건(`OrtUnityEnvTest.GetOrtLibPathExists`, 기존)뿐이고 `total` = Task 0 기준선 + 22(Task 1에서 더한 13 + 3 + 2 + 4). 다른 실패가 있으면 고친 뒤 다시(테스트 전제가 잘못이면 테스트를, 제품 결함이면 코드를).

- [ ] **Step 2: 플레이어 빌드(스크래치)**

```powershell
$scratch = "C:\Users\RPIO_D~1\AppData\Local\Temp\claude\C--Users-RPIO-DEV-EX-Documents-GitHub-OpenMascotAI\e40e1713-b6b0-480c-b402-073f98355de8\scratchpad"
cmd /c mklink /J "$env:TEMP\omabuild" "$scratch\build"     # 경로 260자 대비(먼저 New-Item -ItemType Directory "$scratch\build")
Invoke-Unity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.PlayerBuild.Win64", "-buildDir", "$env:TEMP\omabuild", "-logFile", "$proj\Logs\sessions_build.log") -TimeoutMin 40
Select-String "$proj\Logs\sessions_build.log" -Pattern "Build succeeded|Build failed|error CS" | Select-Object -Last 3
```
Expected: `Build succeeded`. 끝나면 정션만 `cmd /c rmdir "$env:TEMP\omabuild"`(스크래치 내용은 남긴다).

- [ ] **Step 3: 무인 캡처 조건 확인**

캡처는 **실제 대화 내용**이 찍히므로 스크래치에만 저장하고 설명서 교체는 하지 않는다(사용자 확인 뒤). 아래 셋 중 하나라도 아니면 캡처를 건너뛰고 보고에 적는다:
1. 서버가 떠 있다 — 사용자 빌드 설정의 서버 주소로 `GET http://<serverHost>:3545/health`가 200(`$s = Get-Content "C:\Users\RPIO_DEV_EX\Documents\GitHub\OpenMascotAI\OpenMascotAI_Client\Builds\settings.json" | ConvertFrom-Json` 에서 호스트·포트 — 키 이름은 파일에서 읽어 확인).
2. 사용자가 PC를 쓰고 있지 않다 — `GetLastInputInfo`로 입력 유휴 60초 이상(클라 무인 캡처 요령 메모).
3. 주 모니터가 켜져 있고 해상도를 실행 때마다 다시 읽는다(좌표 하드코딩 금지).

- [ ] **Step 4: 스크래치 복사본으로 띄우고 창 사각형을 받는다**

사용자 파일을 건드리지 않게 **스크래치 빌드**(Step 2의 `$scratch\build`)를 쓴다. `Builds\settings.json`을 `$scratch\build\settings.json`으로 복사한 뒤 사본에서 `jarvis.enabled`·`misc.fileIndexOn`·`update.checkOnStartup`을 끄고(키가 없으면 그대로), `Characters`·`CharacterPacks` 폴더는 `Builds`에서 복사한다(캐릭터가 없으면 인트로에서 멈춘다 — 약 460MB).
```powershell
$log = "$scratch\capture\player.log"; New-Item -ItemType Directory -Force "$scratch\capture" | Out-Null
$p = Start-Process -FilePath "$scratch\build\OpenMascotAI.exe" -ArgumentList @("-logFile", $log, "-logwindow", "-logwindowdelay", "12", "-logwindowsettle", "6") -PassThru
# 인트로 카운트다운이 끝나고 메인에 들어가면 로그에 "사운드 탭 배선 완료"가 찍힌다. 인트로 중에 클릭하지 말 것(카운트다운이 멈춘다).
# 최대 60초 기다리며 폴링:
$rect = $null; for ($i = 0; $i -lt 60; $i++) { Start-Sleep 1; $m = Select-String $log -Pattern '-logwindow shown rect=(\d+),(\d+),(\d+),(\d+)' -ErrorAction SilentlyContinue | Select-Object -Last 1; if ($m) { $rect = $m.Matches[0].Groups[1..4].Value; break } }
```
Expected: `$rect` = x0,y0,x1,y1(화면 픽셀, 왼쪽 위 원점). 60초 안에 없으면 `$p`를 끝내고(`Stop-Process -Id $p.Id`) 로그 끝을 보고에 붙인다.

- [ ] **Step 5: 사각형만 잘라 저장**

```powershell
Add-Type -AssemblyName System.Drawing
$x0=[int]$rect[0]; $y0=[int]$rect[1]; $x1=[int]$rect[2]; $y1=[int]$rect[3]
$bmp = New-Object System.Drawing.Bitmap(($x1-$x0), ($y1-$y0))
$g = [System.Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($x0, $y0, 0, 0, $bmp.Size); $g.Dispose()
$bmp.Save("$scratch\capture\log.png", [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
Stop-Process -Id $p.Id -Force
```
그 뒤 `Read` 도구로 `$scratch\capture\log.png`를 열어 **왼쪽 목록(현재 세션 강조·"+ 새 대화")과 오른쪽 말풍선이 함께 보이는지** 확인한다. 보고에는 "패널이 보인다/안 보인다"만 적고 **대화 내용은 옮기지 않는다**. 기존 `docs/manual/ko/images/client/log.png`는 그대로 둔다(교체는 사용자 결정).

- [ ] **Step 6: 보고**

EditMode 건수(기준선 대비 +22·실패 1 기존), 빌드 결과, 캡처 수행 여부와 이유(서버 없음/사용자 사용 중/정상), 캡처 파일 경로. 커밋할 것 없음.

---
### Task 6: 웹 — 기억 탭 "대화 세션" 카드·내보내기 세션 드롭다운·정적 계약·i18n(web)

> 실행 완료(f163ab23). 코드가 아래 본문과 달라진 점(코드가 정본): 이름 버튼은 `t("이름", { ctx: "대화 이름 바꾸기" })`(맨 키 "이름"은 캐릭터 프로필 열 머리 "Name"이라 덮어쓰면 안 된다 — en은 "Rename"); `onRenameSession`은 `prompt()` 전에 `if (busy) return;`; 기존 테스트 `test_naming_is_unified`·`test_w3_memory_tab_starts_a_new_conversation_after_asking`를 새 계약(현재 대화의 경계·POST /api/sessions·created)으로 갱신; `sync`가 옛 새 대화 문구·히스토리 창 라벨 6키를 지움. tests/manager 1191 passed/1 skipped, i18n 44.

**Files:**
- Modify: `OpenMascotAI_Server/Ui/web/js/tabs/memory.js`, `OpenMascotAI_Server/Ui/web/js/tabs/sql/chat_export.js`
- Modify: `OpenMascotAI_Server/tests/manager/test_web_ui_static.py`
- Modify (도구가): `OpenMascotAI_Server/Ui/web/i18n/en.json`

웹 JS는 pytest로 실행할 수 없어 정적 계약(`test_web_ui_static.py`)과 i18n 게이트가 게이트다. 규칙: 서버/DB 문자열은 `textContent`로만(innerHTML은 `init` 템플릿과 `categoryOptions` 두 곳뿐 — 기존 테스트가 `src.count("innerHTML") == 2`를 본다), 요청은 `withBusy`, 편집 중(`editingId !== null`)이면 막는다.

- [ ] **Step 1: 정적 계약 테스트 먼저 — `test_web_ui_static.py`**

`test_memory_tab_contract`의 `for needle in (...)` 목록 끝(`"noteLoaded"):` 앞 줄)에 추가:
```python
                   '"/api/sessions"', "`/api/sessions/${", "/switch`",                 # 대화 세션 카드(스펙 2026-10-08 §7)
                   "mem-session-grid", "mem-session-refresh", "mem-session-stats", "current_session_id",
                   "prompt(", "현재 대화의 경계",
                   "mem-new-conversation", "created",                                   # 새 대화 시작은 카드로 이사, created=false 안내
```
같은 함수 끝에:
```python
    assert '"/api/memory/new-conversation"' not in src   # 별칭 대신 정식 POST /api/sessions
```
파일 끝에 새 테스트:
```python
def test_chat_export_session_dropdown_contract():
    """대화 내보내기 카드(스펙 2026-10-08 §7) — 세션 드롭다운은 GET /api/sessions로 채우고 고른 값을 session 인자로 보낸다."""
    src = _read("tabs/sql/chat_export.js")
    for needle in ('id="sql-chat-session"', '"/api/sessions"', 'query.set("session"', "textContent",
                   "시간순으로 섞여", 'addEventListener("focus"'):
        assert needle in src, f"{needle} 누락"
    assert re.search(r"innerHTML\s*=.*\$\{(s|out|err)\.", src) is None   # 서버 문자열은 HTML로 해석하지 않는다(option도 textContent)
```
실행:
```bash
cd OpenMascotAI_Server && python -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider
```
Expected: `test_memory_tab_contract`·`test_chat_export_session_dropdown_contract` 실패(누락), 나머지 통과.

- [ ] **Step 2: `memory.js` — 카드·상태·동작**

머리글 주석의 항목 목록에 다음을 더한다(기존 "[새 대화 시작]" 항목은 이 문장으로 바꾼다):
```
//   · 카드 2: "대화 세션"(스펙 2026-10-08 §7) — 표(제목·마지막 활동·건수·상태 "현재") + 행별 [전환][이름][삭제] + [새 대화 시작][목록 새로고침].
//     GET/POST /api/sessions, POST /api/sessions/{id}/switch, PUT/DELETE /api/sessions/{id}. 이름은 prompt()(현재 제목 기본값, 취소·빈 값이면 무시),
//     삭제는 confirm() 한 번("이 대화와 거기서 추출한 기억이 지워집니다"). 전환·새로·삭제 뒤 refresh()(기억 상태가 바뀐다). 편집 중이면 막는다.
//     [새 대화 시작]은 새 세션을 연다(빈 세션이면 재사용 — created=false 안내). 기억(사실·메모)은 세션과 무관하게 공통.
```
모듈 상태에 두 줄:
```js
let sessions = [];        // GET /api/sessions 응답의 sessions(updated_at 내림차순)
let currentSessionId = 0; // 현재 세션 id
```
`init`의 템플릿에서 카드 1의 `<button id="mem-new-conversation" …>` 줄을 **지우고**, 카드 1과 "기억 목록" 카드 사이에 카드를 넣는다:
```js
    <div class="card">
      <h3>${t("대화 세션")}</h3>
      <div class="row">
        <span id="mem-session-stats" class="muted"></span>
        <span class="spacer"></span>
        <button id="mem-new-conversation" title="${t("지금 대화는 목록에 남고 새 대화를 시작합니다. 기억은 그대로이고, 이전 대화로는 아래 목록에서 언제든 돌아갈 수 있습니다.")}">${t("새 대화 시작")}</button>
        <button id="mem-session-refresh">${t("목록 새로고침")}</button>
      </div>
      <div class="row"><span class="muted">
        ${t("세션은 대화 흐름 하나의 묶음입니다. 캐릭터는 현재 세션의 대화만 이어서 보고, 기억(사실 항목·메모)은 모든 세션에 공통입니다. 전환하면 클라이언트의 다음 말부터 그 세션에서 이어지며, 열려 있던 로그 창은 다시 열어야 맞습니다. 삭제는 그 세션의 대화와 거기서 추출한 기억을 지웁니다(직접 작성 항목·메모는 남습니다).")}
      </span></div>
      <div class="row"><div id="mem-session-grid" class="sqlb-grid grow"></div></div>
    </div>
```
`init`의 리스너 배선에 `document.getElementById("mem-session-refresh").addEventListener("click", onSessionRefresh);`를 더한다.

`refresh()`의 `finally` 블록을:
```js
  } finally {
    await loadNote();     // 사실 조회 성공·실패와 무관하게 메모는 따로 읽는다
    await loadSessions(); // 세션 목록도 — 전환·새로·삭제 뒤 기억 상태(노출/숨김)와 함께 바뀐다
  }
```
`memoryRangeText`의 첫 묶음을 "현재 대화의 경계"로 바꾼다(주석도):
```js
// 현황 줄의 두 경계(보고서 U15·세션 2026-10-08) — window_start_log_id: 현재 세션에서 캐릭터가 이어서 보는 범위의 시작(그다음 대화부터 —
// db.fetch_logs_after. 창 안의 대화에서 나온 사실은 "윈도우 안(숨김)"), last_fact_log_id: 사실 추출을 마친 마지막 대화. 0은 "처음부터"·"아직 없음",
// 값이 없으면(구 서버) 생략. current_session_id가 있으면 "현재 대화 #n"도 붙인다.
function memoryRangeText(out) {
  const parts = [];
  const sid = out.current_session_id;
  if (sid !== undefined && sid !== null && Number(sid) > 0) parts.push(t("현재 대화 #{0}", sid));
  const start = out.window_start_log_id;
  if (start !== undefined && start !== null) {
    parts.push(Number(start) > 0 ? t("현재 대화의 경계: {0}번 대화 다음부터", start) : t("현재 대화의 경계: 처음부터"));
  }
  const done = out.last_fact_log_id;
  if (done !== undefined && done !== null) {
    parts.push(Number(done) > 0 ? t("추출 완료: {0}번 대화까지", done) : t("추출 완료: 아직 없음"));
  }
  return parts;
}
```
`onNewConversation`을 통째로 바꾼다(정식 `POST /api/sessions`, created 안내):
```js
/**
 * [새 대화 시작](보고서 F3·세션 2026-10-08) — 확인 뒤 POST /api/sessions. 새 세션을 열어 다음 말부터 거기에 기록한다(기록·기억 그대로, 재시작 없음).
 * 현재 세션이 비어 있으면 서버가 새로 만들지 않는다(created=false → "이미 새 대화"). 결과 뒤 목록·기억을 다시 읽는다. 편집 중이면 막는다.
 */
function onNewConversation() {
  if (editingId !== null) { log(t(EDITING_WARN), "log-warning"); return; }
  return withBusy(document.getElementById("mem-new-conversation"), async () => {
    if (!confirm(t("새 대화를 시작합니다.") + "\n"
        + t("지금 대화는 목록에 남고 새 대화가 열립니다. 기억은 그대로이고, 이전 대화로는 목록에서 언제든 돌아갈 수 있습니다.") + "\n"
        + t("계속할까요?"))) return;
    try {
      const out = await api.post("/api/sessions");
      if (!out.ok) { log(t("새 대화 시작 실패: {0}", out.error ? tMsg(out, "error") : t("알 수 없는 오류")), "log-error"); return; }
      const sid = Number(out.session_id) || 0;
      log(out.created === false ? t("이미 새 대화입니다 — 현재 대화(#{0})가 비어 있어 그대로 씁니다", sid)
                                : t("새 대화 #{0}을(를) 시작했습니다 — 다음 말부터 이 대화에 기록됩니다", sid), "log-success");
      await refresh();
    } catch (err) {
      log(t("새 대화 시작 요청 실패: {0}", tErr(err)), "log-error");
    }
  });
}
```
`onRefresh` 뒤에 세션 조회·렌더·동작을 더한다:
```js
// ── 대화 세션 카드(스펙 2026-10-08 §7) ────────────────────────────────────────
/** 세션 제목 — 비어 있으면(아직 아무 말도 안 한 세션) "새 대화". 클라이언트 SessionListView.DisplayTitle과 같은 규칙. */
function sessionTitle(s) {
  const title = String(s.title || "").trim();
  return title || t("새 대화");
}

/** GET /api/sessions로 목록·현재 세션을 읽어 그린다(내부 — 호출자의 busy 안에서 돈다). */
async function loadSessions() {
  const stats = document.getElementById("mem-session-stats");
  if (!stats) return;
  try {
    const out = await api.get("/api/sessions");
    if (!out.ok) {
      stats.textContent = t("대화 목록을 읽지 못했습니다");
      log(t("대화 목록 조회 실패: {0}", out.error ? tMsg(out, "error") : t("알 수 없는 오류")), "log-error");
      return;
    }
    sessions = out.sessions || [];
    currentSessionId = Number(out.current_session_id) || 0;
    stats.textContent = t("대화 {0}개 · 현재 #{1}", sessions.length, currentSessionId);
    renderSessions();
  } catch (err) {
    stats.textContent = t("대화 목록을 읽지 못했습니다");
    log(t("대화 목록 조회 요청 실패: {0}", tErr(err)), "log-error");
  }
}

/** [목록 새로고침] — 편집 중이면 막고 loadSessions를 busy로 감싼다. */
function onSessionRefresh() {
  if (editingId !== null) { log(t(EDITING_WARN), "log-warning"); return; }
  return withBusy(document.getElementById("mem-session-refresh"), loadSessions);
}

/** 세션 표를 전부 다시 그린다(textContent) — 행별 [전환](현재면 잠김)·[이름]·[삭제]. */
function renderSessions() {
  const grid = document.getElementById("mem-session-grid");
  if (!grid) return;
  grid.textContent = "";
  const table = document.createElement("table");
  const hr = table.createTHead().insertRow();
  for (const h of ["#", t("제목"), t("마지막 활동"), t("건수"), t("상태"), t("작업")]) {
    const th = document.createElement("th");
    th.scope = "col";
    th.textContent = h;
    hr.appendChild(th);
  }
  const tbody = table.createTBody();
  if (sessions.length === 0) {
    const td = tbody.insertRow().insertCell();
    td.colSpan = 6;
    td.className = "muted";
    td.textContent = t("대화가 없습니다.");
  }
  for (const s of sessions) tbody.appendChild(sessionRow(s));
  grid.appendChild(table);
}

/** 세션 한 행(tr). */
function sessionRow(s) {
  const tr = document.createElement("tr");
  const isCurrent = Number(s.id) === currentSessionId;
  cell(tr, String(s.id));
  cell(tr, sessionTitle(s), sessionTitle(s));
  cell(tr, s.updated_at || "");
  cell(tr, String(s.count ?? 0));
  cell(tr, isCurrent ? t("현재") : "");
  const td = tr.insertCell();
  const sw = document.createElement("button");
  sw.textContent = t("전환");
  sw.setAttribute("aria-label", t("대화 #{0}(으)로 전환", s.id));
  sw.disabled = isCurrent;
  sw.addEventListener("click", () => onSwitchSession(s, sw));
  const rn = document.createElement("button");
  rn.textContent = t("이름");
  rn.setAttribute("aria-label", t("대화 #{0} 이름 바꾸기", s.id));
  rn.addEventListener("click", () => onRenameSession(s, rn));
  const del = document.createElement("button");
  del.textContent = t("삭제");
  del.className = "danger";
  del.setAttribute("aria-label", t("대화 #{0} 삭제", s.id));
  del.addEventListener("click", () => onDeleteSession(s, del));
  td.append(sw, " ", rn, " ", del);
  return tr;
}

/** [전환] — POST /api/sessions/{id}/switch. 클라이언트의 다음 말부터 그 세션(열린 로그 창은 다시 열어야 맞다). 편집 중이면 막는다. */
function onSwitchSession(s, button) {
  if (editingId !== null) { log(t(EDITING_WARN), "log-warning"); return; }
  return withBusy(button, async () => {
    try {
      const out = await api.post(`/api/sessions/${s.id}/switch`);
      if (!out.ok) { log(t("대화 전환 실패: {0}", out.error ? tMsg(out, "error") : t("알 수 없는 오류")), "log-error"); return; }
      log(t("대화 #{0}(으)로 전환했습니다 — 클라이언트의 다음 말부터 이 대화에서 이어집니다", s.id), "log-success");
      await refresh();
    } catch (err) {
      log(t("대화 전환 요청 실패: {0}", tErr(err)), "log-error");
    }
  });
}

/** [이름] — prompt()로 새 제목(현재 제목 기본값, 1~40자). 취소·빈 값이면 아무것도 안 한다. PUT /api/sessions/{id}. */
function onRenameSession(s, button) {
  if (editingId !== null) { log(t(EDITING_WARN), "log-warning"); return; }
  const next = prompt(t("새 제목(1~40자)"), sessionTitle(s));
  if (next === null) return;
  const cleaned = next.trim();
  if (!cleaned) return;
  return withBusy(button, async () => {
    try {
      const out = await api.put(`/api/sessions/${s.id}`, { title: cleaned });
      if (!out.ok) { log(t("제목 변경 실패: {0}", out.error ? tMsg(out, "error") : t("알 수 없는 오류")), "log-error"); return; }
      log(t("대화 #{0} 제목 변경: {1}", s.id, out.title ?? cleaned), "log-success");
      await loadSessions();
    } catch (err) {
      log(t("제목 변경 요청 실패: {0}", tErr(err)), "log-error");
    }
  });
}

/** [삭제] — confirm 한 번 뒤 DELETE /api/sessions/{id}. 그 세션의 대화와 거기서 추출한 기억이 지워진다. 편집 중이면 막는다. */
function onDeleteSession(s, button) {
  if (editingId !== null) { log(t(EDITING_WARN), "log-warning"); return; }
  return withBusy(button, async () => {
    if (!confirm(t("대화 #{0}을(를) 지울까요?\n{1}\n이 대화와 거기서 추출한 기억이 지워집니다. 되돌릴 수 없습니다.", s.id, sessionTitle(s)))) return;
    try {
      const out = await api.del(`/api/sessions/${s.id}`);
      if (!out.ok) { log(t("대화 삭제 실패: {0}", out.error ? tMsg(out, "error") : t("알 수 없는 오류")), "log-error"); return; }
      log(t("대화 #{0} 삭제 — 현재 대화는 #{1}", s.id, out.current_session_id ?? ""), "log-warning");
      await refresh();
    } catch (err) {
      log(t("대화 삭제 요청 실패: {0}", tErr(err)), "log-error");
    }
  });
}
```
(`cell`은 아래쪽에 이미 있는 헬퍼 — 함수 선언이라 순서는 무관하다.)

- [ ] **Step 3: `chat_export.js` — 세션 드롭다운**

import에 `import { api } from "../../api.js";`를 더한다. `cardHtml`의 형식 `<div class="field">` 바로 뒤에:
```js
        <div class="field"><label for="sql-chat-session">${t("대화")}</label><select id="sql-chat-session"><option value="">${t("전체")}</option></select></div>
```
첫 `card-note` 문장 끝에 ` ${t("대화를 고르면 그 대화만, 전체를 고르면 여러 대화가 시간순으로 섞여 나옵니다.")}`를 덧붙인다. `init`을:
```js
/** [대화 내보내기]를 배선하고 세션 드롭다운을 채운다(열 때마다 다시 읽는다 — 새 세션이 생겼을 수 있다). opts.report(message, css) — 결과 한 줄. */
export function init(opts = {}) {
  if (typeof opts.report === "function") report = opts.report;
  document.getElementById("sql-chat-export").addEventListener("click", onExport);
  const sel = document.getElementById("sql-chat-session");
  sel.addEventListener("focus", () => loadSessions());
  loadSessions();
}

/** GET /api/sessions로 드롭다운을 "전체" + 세션(최근 활동 순)으로 다시 채운다. 고른 값은 유지. 실패하면 "전체"만 남긴다(내보내기는 된다). */
async function loadSessions() {
  const sel = document.getElementById("sql-chat-session");
  if (!sel) return;
  const keep = sel.value;
  try {
    const out = await api.get("/api/sessions");
    if (!out.ok) return;
    sel.textContent = "";
    const all = document.createElement("option");
    all.value = "";
    all.textContent = t("전체");
    sel.appendChild(all);
    for (const s of out.sessions || []) {
      const opt = document.createElement("option");
      opt.value = String(s.id);
      const title = String(s.title || "").trim() || t("새 대화");
      opt.textContent = `#${s.id} ${title} · ${s.count ?? 0}`;   // 서버 문자열은 textContent로만
      sel.appendChild(opt);
    }
    if ([...sel.options].some((o) => o.value === keep)) sel.value = keep;
  } catch (_err) {
    /* 드롭다운은 "전체"만 — 내보내기 자체는 된다 */
  }
}
```
`onExport`에서 `query` 조립 뒤에 `const session = document.getElementById("sql-chat-session").value; if (session) query.set("session", session);`. 머리글 주석에 세션 드롭다운 한 줄(`session=<id>` 인자, 전체는 시간순 혼합).

- [ ] **Step 4: 정적 계약·i18n(web)**

```bash
cd OpenMascotAI_Server && python -m pytest tests/manager/test_web_ui_static.py -q -p no:cacheprovider
cd .. && python scripts/i18n/i18n_scan.py sync && python scripts/i18n/i18n_scan.py missing web
```
Expected: 정적 테스트 전부 통과; `missing web`에 이 작업의 새 `t()` 키들만(아래 표와 같아야 한다 — 이미 있는 키("상태"·"작업"·"삭제"·"대화 목록을 읽지 못했습니다" 등)는 안 보인다. 더 보이면 같은 톤으로 영어를 짓는다). 스크래치에 `sessions-web-en.json`:
```json
{
  "대화 세션": "Conversation sessions",
  "지금 대화는 목록에 남고 새 대화를 시작합니다. 기억은 그대로이고, 이전 대화로는 아래 목록에서 언제든 돌아갈 수 있습니다.": "The current conversation stays in the list and a new one starts. Memory is unchanged, and you can return to an earlier conversation any time from the list below.",
  "목록 새로고침": "Refresh list",
  "세션은 대화 흐름 하나의 묶음입니다. 캐릭터는 현재 세션의 대화만 이어서 보고, 기억(사실 항목·메모)은 모든 세션에 공통입니다. 전환하면 클라이언트의 다음 말부터 그 세션에서 이어지며, 열려 있던 로그 창은 다시 열어야 맞습니다. 삭제는 그 세션의 대화와 거기서 추출한 기억을 지웁니다(직접 작성 항목·메모는 남습니다).": "A session is one thread of conversation. The character carries on only from the current session, while memory (facts and notes) is shared by all sessions. After a switch, the client continues in that session from its next message; reopen an open log window to see it. Delete removes that session's conversation and the memories extracted from it (manual items and notes stay).",
  "현재 대화 #{0}": "Current conversation #{0}",
  "현재 대화의 경계: {0}번 대화 다음부터": "Current conversation boundary: after message #{0}",
  "현재 대화의 경계: 처음부터": "Current conversation boundary: from the start",
  "지금 대화는 목록에 남고 새 대화가 열립니다. 기억은 그대로이고, 이전 대화로는 목록에서 언제든 돌아갈 수 있습니다.": "The current conversation stays in the list and a new one opens. Memory is unchanged, and you can return to an earlier conversation any time from the list.",
  "이미 새 대화입니다 — 현재 대화(#{0})가 비어 있어 그대로 씁니다": "Already a new conversation — the current one (#{0}) is empty, so it is reused",
  "새 대화 #{0}을(를) 시작했습니다 — 다음 말부터 이 대화에 기록됩니다": "Started new conversation #{0} — the next message is recorded there",
  "새 대화": "New chat",
  "대화 목록 조회 실패: {0}": "Could not load the conversation list: {0}",
  "대화 목록 조회 요청 실패: {0}": "Conversation list request failed: {0}",
  "대화 {0}개 · 현재 #{1}": "{0} conversations · current #{1}",
  "제목": "Title",
  "마지막 활동": "Last activity",
  "건수": "Messages",
  "대화가 없습니다.": "No conversations.",
  "현재": "Current",
  "전환": "Switch",
  "대화 #{0}(으)로 전환": "Switch to conversation #{0}",
  "이름": "Rename",
  "대화 #{0} 이름 바꾸기": "Rename conversation #{0}",
  "대화 #{0} 삭제": "Delete conversation #{0}",
  "대화 전환 실패: {0}": "Could not switch conversation: {0}",
  "대화 #{0}(으)로 전환했습니다 — 클라이언트의 다음 말부터 이 대화에서 이어집니다": "Switched to conversation #{0} — the client continues here from its next message",
  "대화 전환 요청 실패: {0}": "Switch request failed: {0}",
  "새 제목(1~40자)": "New title (1 to 40 characters)",
  "제목 변경 실패: {0}": "Could not rename: {0}",
  "대화 #{0} 제목 변경: {1}": "Conversation #{0} renamed: {1}",
  "제목 변경 요청 실패: {0}": "Rename request failed: {0}",
  "대화 #{0}을(를) 지울까요?\n{1}\n이 대화와 거기서 추출한 기억이 지워집니다. 되돌릴 수 없습니다.": "Delete conversation #{0}?\n{1}\nThe conversation and the memories extracted from it will be deleted. This cannot be undone.",
  "대화 삭제 실패: {0}": "Could not delete the conversation: {0}",
  "대화 #{0} 삭제 — 현재 대화는 #{1}": "Deleted conversation #{0} — current conversation is now #{1}",
  "대화 삭제 요청 실패: {0}": "Delete request failed: {0}",
  "대화": "Conversation",
  "전체": "All",
  "대화를 고르면 그 대화만, 전체를 고르면 여러 대화가 시간순으로 섞여 나옵니다.": "Pick a conversation to export only that one; All mixes every conversation in time order."
}
```
```bash
python scripts/i18n/i18n_scan.py fill web <스크래치>/sessions-web-en.json
python scripts/i18n/i18n_scan.py missing web      # []
python scripts/i18n/i18n_scan.py violations OpenMascotAI_Server/Ui/web/js/tabs
python -m pytest scripts/i18n -q
```
Expected: `missing web` 빈 목록, `violations`에 이 작업이 더한 줄 없음, `scripts/i18n` 전부 통과(옛 키 — "새 대화 시작 실패" 안내 등 — 는 `sync`가 정리).

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Server/Ui/web/js/tabs/memory.js OpenMascotAI_Server/Ui/web/js/tabs/sql/chat_export.js OpenMascotAI_Server/tests/manager/test_web_ui_static.py OpenMascotAI_Server/Ui/web/i18n/en.json
git commit -m "feat(web): 기억 탭 대화 세션 카드·내보내기 세션 드롭다운·정적 계약·영어 표 (스펙 2026-10-08 §7)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>"
```

---
### Task 7: 설명서 ko/en 6곳

> 실행 완료(0ab99905) — 찾을 글 전부 1회 일치, 검사기 ko/en 통과, 10파일 +44/−30.

**Files:**
- Modify: `docs/manual/ko/client/guide.md`, `docs/manual/en/client/guide.md`
- Modify: `docs/manual/ko/server/memory.md`, `docs/manual/en/server/memory.md`
- Modify: `docs/manual/ko/faq.md`, `docs/manual/en/faq.md`
- Modify: `docs/manual/ko/privacy.md`, `docs/manual/en/privacy.md`
- Modify: `docs/manual/ko/server/maintenance.md`, `docs/manual/en/server/maintenance.md`

규칙: 이모지 금지, 표 열 수 유지, 링크 경로는 기존 그대로(검사기 `scripts/docs/check_manual.py`). 범위는 `1~40`처럼 `~`로 쓰지 않고 "1자에서 40자까지"처럼 말로 쓴다(GFM이 한 문단의 `~` 쌍을 취소선으로 그린다 — 아래 문구는 그렇게 쓰였다). 아래 "찾을 글"은 한 줄 전체다(Edit 도구로 정확히).

- [ ] **Step 1: `ko/client/guide.md`**

(a) 트레이 표 행:
찾을 글: `| 새 대화 시작 | 확인을 거쳐 캐릭터가 이어서 기억하는 대화를 지금부터 새로 시작합니다. 기록은 남습니다 |`
바꿀 글: `| 새 대화 시작 | 확인을 거쳐 새 대화를 엽니다. 지금 대화는 로그 창 왼쪽 목록에 남고 언제든 돌아갈 수 있습니다 |`

(b) 대화 요령 표 행:
찾을 글: `| 주제를 바꿔 새로 시작하기 | 트레이 메뉴나 캐릭터 오른쪽 클릭 메뉴의 **새 대화 시작** |`
바꿀 글: `| 주제를 바꿔 새로 시작하기 | 트레이 메뉴나 캐릭터 오른쪽 클릭 메뉴의 **새 대화 시작**, 또는 로그 창 왼쪽의 **+ 새 대화** |`

(c) "**새 대화 시작** 을 고르면 `지금까지의 대화는 기록에 남지만, …" 로 시작하는 문단 전체를 다음으로:
```
**새 대화 시작** 을 고르면 `지금 대화는 목록에 남고 새 대화를 시작해요. 로그 창에서 언제든 돌아올 수 있어요` 확인 카드가 뜹니다. 카드의 **새 대화 시작** 을 누르면 새 대화가 열리고, 다음 말부터 캐릭터는 앞 대화에 끌려가지 않고 새로 시작합니다. 지금까지의 대화는 로그 창 왼쪽 목록에 그대로 남아, 목록에서 누르면 그 대화로 돌아가 이어서 말할 수 있습니다. 대화에서 뽑힌 기억은 모든 대화에 공통이라 새 대화에서도 그대로 씁니다. 아직 아무 말도 하지 않은 새 대화에서 또 누르면 새로 만들지 않고 `이미 새 대화예요` 라고 알려 줍니다. 캐릭터가 대답하는 중에 누르면 그 대답이 끝난 뒤에 적용되고, 결과는 말풍선으로 알려 줍니다. 잠겨 있는 동안에는 누를 수 없습니다. 이 기능이 없는 이전 버전 서버에 붙어 있으면 잠시 뒤 서버가 답하지 않는다는 안내가 나옵니다. 이 기능이 있는 서버가 바빠 답이 늦어지면 늦어지고 있다는 안내가 먼저 나오고, 답이 오면 그 결과를 다시 알려 줍니다.
```

(d) "## 로그 창" 절 — `![로그 창](../images/client/log.png)` 다음 빈 줄 뒤에 새 문단:
```
왼쪽 **대화 목록** 에는 지금까지의 대화가 최근 것부터 쌓입니다. 한 줄이 대화 하나이며 제목(첫 마디의 앞부분, 바꿀 수 있음)과 마지막 활동 시각·건수가 보이고, 지금 이어지는 대화는 보라색으로 강조됩니다. 다른 줄을 누르면 그 대화로 바뀌어 오른쪽에 그 대화가 보이고, 다음 말부터 캐릭터가 그 흐름을 이어서 답합니다. 맨 위 **+ 새 대화** 는 확인 없이 바로 새 대화를 엽니다(트레이의 **새 대화 시작** 과 같은 동작). 줄을 마우스 오른쪽 버튼으로 누르면 **이름 바꾸기**(줄이 입력칸으로 바뀌고 Enter로 확정, 다른 곳을 누르면 취소, 1자에서 40자까지)와 **이 대화 삭제**(확인을 거쳐 그 대화와 거기서 추출한 기억을 지움)가 나옵니다. 리얼톡·알림 감지로 캐릭터가 먼저 건 말과 하루 첫 인사는 그때 열려 있던 대화에 기록됩니다. 대화 목록이 없는 이전 버전 서버에 붙어 있으면 목록 자리에 `이 서버는 대화 목록을 지원하지 않아요` 가 나오고 나머지는 예전처럼 동작합니다. 관리 패널의 기억 탭에서 대화를 바꾸면 열려 있던 로그 창은 모르므로 닫았다 열어야 맞습니다.
```

(e) 경계선 문단("목록 중간의 `여기부터 캐릭터가 기억하는 대화` 선은 …")을 다음으로:
```
목록 중간의 `여기부터 캐릭터가 기억하는 대화` 선은 캐릭터가 지금 대화의 흐름으로 기억하는 범위가 시작되는 곳입니다. 대화가 길어지면 서버가 오래된 부분부터 정리하므로 이 선이 아래로 내려갑니다. 선은 대화마다 따로 있어, 왼쪽 목록에서 다른 대화를 고르면 그 대화의 선이 보입니다. 선 위의 대화도 기록은 그대로 남고, 거기서 추출한 기억도 남습니다. 이 선은 서버가 경계 정보를 알려 주는 버전일 때 나옵니다.
```

(f) 전체 삭제 문단의 첫 문장:
찾을 글: `오른쪽 위 **전체 삭제** 는 확인을 거쳐 기록을 모두 비웁니다. 이 대화들에서 추출한 기억도 함께 지워지며 되돌릴 수 없습니다.`
바꿀 글: `오른쪽 위 **전체 삭제** 는 확인을 거쳐 모든 대화의 기록을 비우고, 왼쪽 목록에는 빈 대화 하나만 남깁니다. 이 대화들에서 추출한 기억도 함께 지워지며 되돌릴 수 없습니다.`

- [ ] **Step 2: `en/client/guide.md`(같은 자리)**

(a) `| New conversation | After a confirmation, starts the conversation the character carries on with afresh. The log is kept |` → `| New conversation | After a confirmation, opens a new conversation. The current one stays in the list on the left of the log window, and you can go back to it any time |`

(b) `| Change the subject and start fresh | **New conversation** in the tray menu or the character's right-click menu |` → `| Change the subject and start fresh | **New conversation** in the tray menu or the character's right-click menu, or **+ New chat** on the left of the log window |`

(c) "Choosing **New conversation** opens a card that says …" 문단 전체를:
```
Choosing **New conversation** opens a card that says `The current conversation stays in the list and a new one starts. You can return to it any time from the log window.` Press **New conversation** on the card and a new conversation opens; from the next message on, the character starts fresh instead of being pulled along by the earlier one. Everything said so far stays in the list on the left of the log window, and clicking it there takes you back to that conversation to continue it. Memories taken from any conversation are shared by all of them, so the new conversation uses them too. Pressing it again in a new conversation where nothing has been said yet does not create another one; a bubble says `This is already a new conversation.` Pressed while the character is answering, it takes effect once that answer ends, and a bubble tells you the result. It cannot be pressed while locked. If the client is connected to an older server without this feature, a notice says after a while that the server did not answer. If a server that has the feature is just busy, a notice first says the answer is late, and the result follows when it arrives.
```

(d) `![Log window](../images/client/log.png)` 다음 빈 줄 뒤에:
```
The **conversation list** on the left stacks your conversations, newest first. Each line is one conversation and shows its title (the start of the first message; you can change it), the time of the last activity and the number of messages; the conversation you are in is highlighted in purple. Click another line to switch to it: the right side shows that conversation, and from the next message on the character continues that thread. **+ New chat** at the top opens a new conversation right away, without a confirmation (the same as **New conversation** in the tray). Right-click a line for **Rename** (the line turns into a text box; Enter confirms, clicking elsewhere cancels; 1 to 40 characters) and **Delete this conversation** (after a confirmation, deletes that conversation and the memories extracted from it). Things the character says first through RealTalk or alert detection, and the first greeting of the day, are recorded in whichever conversation is open at the time. Connected to an older server without conversation lists, the list area says `This server does not support the conversation list` and everything else works as before. If you switch conversations in the control panel's Memory tab, an open log window does not know; close and reopen it.
```

(e) "The `The character remembers the chat from here` line marks …" 문단 전체를:
```
The `The character remembers the chat from here` line marks where the stretch of conversation the character currently keeps in mind begins. As a conversation grows long the server trims the oldest part, so this line moves down. Each conversation has its own line, so picking another conversation in the list on the left shows that one's line. Conversations above the line stay in the log, and the memories extracted from them stay too. The line appears when the server version reports this boundary.
```

(f) `**Delete all** at the top right empties the whole log after a confirmation.` → `**Delete all** at the top right empties every conversation after a confirmation and leaves a single empty conversation in the list on the left.`

- [ ] **Step 3: `ko/server/memory.md` — "## 새 대화 시작" 절을 "## 대화 세션"으로**

"## 새 대화 시작"부터 "## 하루 첫 인사" 직전까지를 다음으로 바꾼다:
```
## 대화 세션

대화는 **세션** 단위로 나뉩니다. 세션은 대화 흐름 하나의 묶음으로, 캐릭터는 지금 열린 세션의 대화만 이어서 보고 다른 세션의 대화는 끌고 오지 않습니다. 기억(자동으로 뽑은 항목·직접 남기는 기억)은 세션과 무관하게 공통이라, 어느 세션에서 알려 준 사실이든 모든 세션에서 씁니다.

**새 대화 시작** 은 새 세션을 엽니다. 클라이언트의 트레이·캐릭터 오른쪽 클릭 메뉴, 로그 창 왼쪽의 **+ 새 대화**, 이 탭 **대화 세션** 카드의 **새 대화 시작** 으로 할 수 있습니다. 캐릭터가 대답하는 중에 누르면 그 대답이 끝난 뒤에 적용됩니다. 지금 세션에 아직 대화가 없으면 새로 만들지 않고 그대로 씁니다.

- 이전 세션의 기록은 지워지지 않습니다. 클라이언트 로그 창 왼쪽 목록이나 이 카드의 **전환** 으로 그 세션에 돌아가 이어서 말할 수 있습니다. 다음 말부터 적용되며, 열려 있던 로그 창은 닫았다 열어야 맞습니다.
- 세션 제목은 첫 마디의 앞부분(24자)이 저절로 붙습니다. 카드의 **이름** 이나 로그 창의 오른쪽 클릭 **이름 바꾸기** 로 바꿀 수 있습니다(1자에서 40자까지).
- 앞 세션에서 뽑힌 기억은 상태가 `노출 중` 으로 바뀌어 계속 전달됩니다. 캐릭터가 알게 된 사실은 잊지 않습니다. `윈도우 안(숨김)` 은 출처 대화가 **지금 세션** 의 히스토리 창 안에 있을 때만입니다.
- 카드의 **삭제** 는 그 세션의 대화와 거기서 추출한 기억을 지웁니다. 직접 작성 항목과 메모는 남습니다. 지우기 직전에 자동 백업을 하나 만듭니다([데이터와 업데이트](maintenance.md)). 지금 세션을 지우면 가장 최근 세션이 현재가 되고, 마지막 하나를 지우면 빈 세션이 새로 생깁니다.
- 대화가 길어져 오래된 부분이 저절로 밀려날 때는 그 세션 안에서만 밀려나고, 로그 창에는 그 자리에 구분선이 그어집니다.
- 현황 줄의 `현재 대화의 경계` 는 지금 세션에서 캐릭터가 이어서 보는 범위의 시작입니다.

```

- [ ] **Step 4: `en/server/memory.md` — "## Start a new conversation" 절을**

```
## Conversation sessions

Conversations are divided into **sessions**. A session is one thread of conversation: the character carries on only from the session that is open and never drags in talk from another one. Memory (automatically extracted items and your notes) is shared across sessions, so a fact told in any session is used in all of them.

**Start a new conversation** opens a new session. You can do it from the client's tray and character right-click menus, from **+ New chat** on the left of the log window, and with **Start a new conversation** on the **Conversation sessions** card in this tab. Pressed while the character is answering, it takes effect once that answer is finished. If nothing has been said in the current session yet, no new one is made; the current one is reused.

- Earlier sessions are not deleted. Go back to one from the list on the left of the client's log window or with **Switch** on this card and continue it. The switch applies from the next message on; close and reopen an open log window to see it.
- A session's title is the start of its first message (24 characters). Change it with **Rename** on the card or **Rename** in the log window's right-click menu (1 to 40 characters).
- Memories extracted from an earlier session change to `In prompt` and keep being passed along. The character does not forget what it learned. `In window (hidden)` applies only while the source conversation is still inside the history window of the **current** session.
- **Delete** on the card removes that session's conversation and the memories extracted from it. Manual items and notes stay. An automatic backup is made right before ([Data and updates](maintenance.md)). Deleting the current session makes the most recent one current; deleting the last one creates a new empty session.
- When a long conversation's oldest part scrolls out on its own, that happens inside its own session, and the log window draws a divider there.
- `Current conversation boundary` in the status line is where the part the character carries on from starts in the current session.

```

- [ ] **Step 5: FAQ**

`ko/faq.md`: `트레이 메뉴나 캐릭터 오른쪽 클릭의 **새 대화 시작** 을 쓰세요. 대화 기록과 기억은 그대로 두고, 캐릭터가 이어서 보는 최근 대화만 비웁니다([기억](server/memory.md)).` → `트레이 메뉴나 캐릭터 오른쪽 클릭의 **새 대화 시작**, 또는 로그 창 왼쪽의 **+ 새 대화** 를 쓰세요. 지금 대화는 목록에 남고 새 대화가 열리며, 기억은 그대로입니다. 이전 대화로 돌아가려면 로그 창 왼쪽 목록에서 그 대화를 누르세요([기억](server/memory.md)).`

`en/faq.md`: `Use **New conversation** in the tray menu or the character's right-click menu. Chat history and memories stay; only the recent conversation the character carries on from is cleared ([Memory](server/memory.md)).` → `Use **New conversation** in the tray menu or the character's right-click menu, or **+ New chat** on the left of the log window. The current conversation stays in the list and a new one opens; memories stay as they are. To go back to an earlier conversation, click it in the list on the left of the log window ([Memory](server/memory.md)).`

- [ ] **Step 6: 개인정보 표**

`ko/privacy.md`:
- `| `data/lucia.db` | 대화 기록, 기억, 설정, 캐릭터 프로필, 내 목소리 등록(목소리 특징값) 전부. 백업할 파일은 이것 하나 |` → `| `data/lucia.db` | 대화 기록과 대화 세션 목록(제목·시각), 기억, 설정, 캐릭터 프로필, 내 목소리 등록(목소리 특징값) 전부. 백업할 파일은 이것 하나 |`
- `| `data/backups/` | 데이터베이스 자동 백업. 하루 한 번과 대화 전체 삭제·서버 설정 초기화 직전에 만들고 최근 7개(바꿀 수 있음)를 남김. 위 파일의 내용이 전부 들어 있음 |` → `| `data/backups/` | 데이터베이스 자동 백업. 하루 한 번과 대화 전체 삭제·대화 세션 삭제·서버 설정 초기화 직전에 만들고 최근 7개(바꿀 수 있음)를 남김. 위 파일의 내용이 전부 들어 있음 |`

`en/privacy.md`:
- `| `data/lucia.db` | Conversations, memories, all settings, character profiles and your voice enrollment (voice features). The one file to back up |` → `| `data/lucia.db` | Conversations and the list of conversation sessions (titles and times), memories, all settings, character profiles and your voice enrollment (voice features). The one file to back up |`
- `| `data/backups/` | Automatic database backups. Made once a day and right before all chat history is deleted or server settings are reset; the newest 7 (adjustable) are kept. Each holds everything in the file above |` → `| `data/backups/` | Automatic database backups. Made once a day and right before all chat history is deleted, a conversation session is deleted or server settings are reset; the newest 7 (adjustable) are kept. Each holds everything in the file above |`

- [ ] **Step 7: 데이터와 업데이트(자동 백업·내보내기)**

`ko/server/maintenance.md` 자동 백업 문단:
찾을 글: `같은 탭의 **자동 백업** 카드는 데이터베이스를 저절로 복사해 둡니다. 관리 패널을 켤 때 하루 한 번, 그리고 대화 기록을 모두 지우기 직전(이 탭의 **대화 로그 초기화**, 클라이언트 로그 창의 전체 삭제)과 **서버 설정 초기화** 직전에 서버 폴더의 `data/backups` 에 `lucia-auto-날짜-시각.db` 를 만듭니다. 지우기 직전에 만든 것은 이름 끝에 `-clear-logs`·`-reset-settings` 가 붙습니다.`
바꿀 글: `같은 탭의 **자동 백업** 카드는 데이터베이스를 저절로 복사해 둡니다. 관리 패널을 켤 때 하루 한 번, 그리고 대화 기록을 모두 지우기 직전(이 탭의 **대화 로그 초기화**, 클라이언트 로그 창의 전체 삭제), 대화 세션 하나를 지우기 직전(기억 탭 **대화 세션** 카드의 **삭제**, 클라이언트 로그 창의 **이 대화 삭제**), **서버 설정 초기화** 직전에 서버 폴더의 `data/backups` 에 `lucia-auto-날짜-시각.db` 를 만듭니다. 지우기 직전에 만든 것은 이름 끝에 `-clear-logs`·`-delete-session`·`-reset-settings` 가 붙습니다.`

"## 대화 내보내기" 절의 `**기간** 의 시작 날짜와 끝 날짜를 고르면 …` 문단 뒤에 새 문단:
```
**대화** 에서 세션 하나를 고르면 그 대화만 내보냅니다. **전체** 를 고르면 여러 대화가 시간순으로 섞여 나옵니다. JSON 형식에는 행마다 `session_id` 가 들어가 어느 대화였는지 알 수 있습니다.
```

`en/server/maintenance.md`:
찾을 글: `The **Automatic backup** card on the same tab copies the database on its own. Once a day when the control panel opens, right before all chat history is deleted (**Reset chat logs** on this tab, or deleting everything from the client's log window), and right before **Reset server settings**, it makes `lucia-auto-<date>-<time>.db` in `data/backups` in the server folder. The ones made right before a deletion end in `-clear-logs` or `-reset-settings`.`
바꿀 글: `The **Automatic backup** card on the same tab copies the database on its own. Once a day when the control panel opens, right before all chat history is deleted (**Reset chat logs** on this tab, or deleting everything from the client's log window), right before a single conversation session is deleted (**Delete** on the Memory tab's **Conversation sessions** card, or **Delete this conversation** in the client's log window), and right before **Reset server settings**, it makes `lucia-auto-<date>-<time>.db` in `data/backups` in the server folder. The ones made right before a deletion end in `-clear-logs`, `-delete-session` or `-reset-settings`.`

"## Export conversation" 절의 `Pick a start date and an end date under **Range** …` 문단 뒤에:
```
Pick one session under **Conversation** to export only that conversation. **All** mixes every conversation in time order. The JSON format carries a `session_id` on every row so you can tell which conversation it came from.
```

- [ ] **Step 8: 검사·커밋**

```bash
cd C:/Users/RPIO_DEV_EX/Documents/GitHub/OpenMascotAI
python scripts/docs/check_manual.py docs/manual/ko && python scripts/docs/check_manual.py docs/manual/en
git diff --stat docs/manual
```
Expected: 검사기 통과(목차·이미지 경로·이모지·표 열 수), 10개 파일 변경.
```bash
git add docs/manual
git commit -m "docs(manual): 대화 세션 — 로그 창 왼쪽 목록·새 대화 시작 뜻·기억 탭 세션 카드·백업 사유·내보내기 세션 (ko/en, 스펙 2026-10-08 §8)

Co-Authored-By: Claude Fable 5.1 <noreply@anthropic.com>"
```

---
### Task 8: 전 게이트·보고·점검표 인계

**Files:** 없음(검증·보고 전용). 문제가 나오면 해당 Task의 파일을 고쳐 별도 커밋.

- [ ] **Step 1: 저장소 게이트 일괄**

```bash
cd C:/Users/RPIO_DEV_EX/Documents/GitHub/OpenMascotAI
python -m pytest scripts/i18n -q -p no:cacheprovider
python scripts/i18n/i18n_scan.py missing client && python scripts/i18n/i18n_scan.py missing web
python scripts/docs/check_manual.py docs/manual/ko && python scripts/docs/check_manual.py docs/manual/en
cd OpenMascotAI_Server && python -m pytest tests/manager -q -p no:cacheprovider
```
Expected: i18n 전부 통과·missing 둘 다 `[]`·설명서 검사 통과·`tests/manager` 전부 통과(Task 6 정적 테스트 포함; 2026-10-08 기준 1190 passed + 1 skipped + 신규 1).

- [ ] **Step 2: 클라 게이트 일괄(Task 5 뒤에 바뀐 것이 있으면 다시)**

```powershell
Invoke-Unity @("-quit", "-logFile", "$proj\Logs\final_compile.log"); Select-String "$proj\Logs\final_compile.log" -Pattern "error CS"
Invoke-Unity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.LogSessionPaneBaker.Verify", "-logFile", "$proj\Logs\final_pane_verify.log")
Invoke-Unity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.LogToolbarBaker.Verify", "-logFile", "$proj\Logs\final_toolbar_verify.log")
Invoke-Unity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.NewConversationCardBaker.Verify", "-logFile", "$proj\Logs\final_card_verify.log")
Invoke-Unity @("-quit", "-executeMethod", "OpenMascotAI.EditorTools.ServerFeatureUiBaker.Verify", "-logFile", "$proj\Logs\final_feature_verify.log")
```
Expected: 0 에러, 네 Verify 모두 `VERIFY OK`(`ServerFeatureUiBaker.Verify`는 ①·③만 검사한다 — Task 4 후속). (EditMode 전체·빌드는 Task 5 결과를 그대로 쓴다 — 그 뒤 클라 코드가 바뀌었으면 둘 다 다시.)

- [ ] **Step 3: 작업 트리 확인**

```bash
cd C:/Users/RPIO_DEV_EX/Documents/GitHub/OpenMascotAI && git status --short && git log --oneline main..HEAD
```
Expected: 추적 안 된 것은 `result.json`과 `OpenMascotAI_Client/Logs/*`(.gitignore 대상인지 확인 — 아니면 커밋하지 않는다)뿐, 커밋 7개(Task 0·1·2·3·4·6·7).

- [ ] **Step 4: 최종 보고(구현 보고에 아래를 적는다)**

1. 커밋 목록·EditMode 건수(기준선 → +22)·빌드 결과·`tests/manager` 건수·i18n 44·설명서 검사.
2. `LogSessionPaneBaker` 첫 베이크 로그 값: 툴바가 밀린 폭, 창 최소 폭.
3. 캡처 결과(수행/건너뜀 이유, 스크래치 경로) — 설명서 `log.png` 교체는 **하지 않았음**을 명시.
4. 스펙과 다르게 간 것(공통 규칙의 7개)과 구현 중 새로 발견해 바꾼 것.
5. 사용자 수동 점검표(아래) — 스펙 §10 12항목 + 웹 3항목.
6. 검토에서 나왔지만 PlayMode 피드백 뒤 결정하려고 남긴 UX 후보(Task 3 품질 검토): (a) 이름 바꾸는 중 Esc가 로그 창을 닫는다(검색 칸과 같은 관례 — Esc=취소로 바꾸려면 `EscapeKeyRouter.OverlayOwnsEscape`에 `IsRenaming` 연동); (b) 우클릭 메뉴가 떠 있는 동안 푸시로 목록이 다시 그려지면 '이름 바꾸기'가 조용히 무시된다(메뉴를 닫거나 id로 다시 찾기); (c) 목록 응답 타임아웃이 이미 보이던 목록을 '읽지 못했어요'로 지운다(기존 행 유지 + 푸시 때 재조회가 더 부드럽다); (d) 복제한 이름 입력칸에 캐럿 자식이 두 개 생기면 `BeginRename`에서 `* Input Caret` 자식을 지운다.

**PlayMode 점검표(사용자)** — 서버는 1부가 병합된 main(22a40a40 이후)으로 기동.

1. 로그 창을 열면 왼쪽에 이전 기록이 든 세션 하나가 현재로 강조되고 오른쪽에 기존 대화가 전부 보인다.
2. 트레이 "새 대화 시작" → 새 문구 카드("지금 대화는 목록에 남고…") → 목록 맨 위에 "새 대화"가 현재로, 오른쪽은 "저장된 대화가 없습니다", 말풍선 "새 대화를 시작했어요."
3. 말을 걸면 제목이 첫 말(24자)로 바뀌고 건수·시각이 는다.
4. 이전 세션을 클릭하면 그 대화가 보이고, 말을 걸면 캐릭터가 그 흐름을 이어서 답한다.
5. 세션 A에서 알려 준 사실("내 고양이 이름은 모모")을 세션 B에서 물으면 답한다.
6. "+ 새 대화"를 두 번 연속 눌러도 빈 세션은 하나다(두 번째는 "이미 새 대화예요.").
7. 우클릭 "이름 바꾸기" → 줄이 입력칸으로, Enter 확정(한글 조합 중 Enter 포함), 다른 곳 클릭이면 취소.
8. 우클릭 "이 대화 삭제" → 카드("이 대화를 목록에서 지울까요?…") → 목록에서 사라지고, 현재였으면 최근 세션으로 넘어가 오른쪽도 바뀐다.
9. 툴바 "전체 삭제" → 목록이 빈 세션 하나가 된다.
10. 리얼톡 발화·알림이 현재 세션에 붙는다(로그 창 열어 둔 채 — 현재 행이 맨 위로 오고 건수가 는다).
11. 창 최소 폭·창 배율 150%에서 패널·툴바·채팅 영역이 겹치지 않는다. 창을 최소 폭까지 줄여도 검색 칸이 남는다.
12. 웹 기억 탭 세션 카드에서 전환하면 클라 다음 말부터 그 세션이다(로그 창은 다시 열어야 맞는다).
13. (웹) 기억 탭 카드: 이름(prompt)·삭제(confirm)·새 대화 시작(created=false면 "이미 새 대화입니다") 결과가 로그 줄과 목록에 반영된다.
14. (웹) DB 탭 대화 내보내기: "대화" 드롭다운에 세션이 보이고, 하나를 고르면 그 대화만, JSON 행에 `session_id`가 있다.
15. (호환) 구버전 서버(1부 이전 커밋)로 붙이면 목록 자리에 "이 서버는 대화 목록을 지원하지 않아요", "+ 새 대화" 버튼 없음, 로그·검색·삭제는 예전처럼.
16. (최종 리뷰 추가) 캐릭터가 답하는 중(긴 자비스 턴)에 다른 세션을 누르면 요청을 보내지 않고 "캐릭터가 답하는 중이에요. 끝난 뒤 다시 해 주세요." 말풍선만 나온다(이름·삭제도 같다).
17. (최종 리뷰 추가) 긴 턴 도중 로그 창을 열어 두 목록이 다 타임아웃되면, 턴이 끝나 다음 기록이 들어올 때 왼쪽 목록이 스스로 다시 읽힌다.
18. (최종 리뷰 추가) 이름 바꾸기: 메뉴가 닫힌 직후 입력칸에 커서가 있고, 한글 조합 중 Enter로도 확정되며, 다른 행을 누르면 취소되고 그 행으로 전환된다.
19. (최종 리뷰 추가) 요청 중 잠긴 패널은 보기에 달라지지 않는다(설계) — 불편하면 흐리게(CanvasGroup.alpha) 할지 결정.
20. (최종 리뷰 추가) 웹에서 전환한 뒤 로그 창을 열어 둔 채 검색만 다시 하면 오른쪽은 새 세션·왼쪽 강조도 따라온다(목록은 다시 열어야 맞는다는 설명서 문구와 비교).

---

> 최종 리뷰(브랜치 전체, 2026-10-08): 프로토콜·문구·상태 가드·베이커·i18n·문서 전부 일치. Important 1건 = 세션 op가 서버 큐 뒤에 묶여 10초 타임아웃으로 거짓 실패하던 것 → 턴 처리 중이면 보내지 않고 안내(후속 커밋). Minor로 남긴 것: 초기 로딩 중 푸시의 건수 +1(다음 목록 조회에서 자가 교정), 잠긴 패널의 시각 표시 없음(설계).

## 2. 끝난 뒤

- `superpowers:finishing-a-development-branch`로 병합 결정(지금까지 관례 = main에 ff 병합, 푸시는 사용자가 시킬 때만).
- 메모리 `chat-sessions-2026-10-08.md`·`MEMORY.md`를 "2부 완료·사용자 실측 대기"로 갱신(컨트롤러가 한다).
- 남는 사용자 결정: 설명서 `log.png` 교체(스크래치 캡처를 보고), 2부 실측 뒤 발견 사항.
