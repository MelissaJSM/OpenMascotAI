# 감정 카드 표시 상태 소유권 설계

- 상태: 구현 완료(2026-09-16, 리뷰 반영). 수동 실빌드 §3 9항목은 사용자 실측 대기.
- 작성일: 2026-09-16
- 대상: Unity 클라이언트 (`OpenMascotAI_Client/Assets/Scripts/OpenMascotAI`)
- 선행 스펙: `2026-09-16-emotion-card-backdrop-design.md`(감정 카드 도입)
- 발단: 사용자 실측 — "설정창·로그창을 열었다가 **말풍선이 살아 있는 상태로 바로 닫으면** 감정 이미지가 아예 안 뜬다. 말풍선이 사라진 뒤 닫으면 정상."

## 0. 요약

감정 카드가 "떠 있어야 하는가"를 **아무도 소유하지 않는다.** 표시/숨김이 여기저기 흩어진 호출의 부수효과로 정해지고, 창이 닫힐 때 되돌리는 경로가 없다.

| 항목 | 결정 |
|---|---|
| 상태 소유 | `EmotialController`가 **띄워야 할 슬롯**(`_balloonSlotWanted`)을 단일 상태로 소유 |
| 반영 시점 | 매 프레임 폴링 — 창 열림/닫힘·설정 토글이 즉시 반영된다 |
| 판정 | 순수 함수 `EmotionCardGate.Decide(wanted, shown, blocked, enabled)` → `None/Show/Hide` |
| 말풍선 닫기 | `PanelManager.CloseBubble()`(말풍선만) / `ResponseTextEnd()`(대화 종료 = 말풍선 + 카드) 로 분리 |
| 설정창 열기 | 대화를 끊지 않는다 — 로그창과 동작을 맞춘다 |
| 범위 밖 | 카드의 크기·위치·꼬리 기하(선행 스펙 그대로), 말풍선(`TalkingPanel`) 구조 |

## 1. 배경(실측)

### 1.1 `blocked`는 감정이 도착할 때만 평가된다

`EmotialController.cs:438-451`

```csharp
bool blocked = SettingPanel.activeSelf || LOGPanel.activeSelf;
if (!blocked) { _lastBalloonSlot = balloonSlot; view.Show(balloonSlot, ...); }
else ThinkBalloonView.HideOrDeactivate(think);
```

이 코드가 있는 `UpdateLive2DExpression`은 **서버 응답과 액션이 도착할 때만** 불린다(`ServerClient.Protocol/Streaming`, `ActionManager` — 전수 확인). 창이 열리거나 닫히는 순간에는 아무도 재평가하지 않는다.

`EmotialController`는 창 상태를 구독하지도 폴링하지도 않는다 — `Update()`는 VRM 로딩 루프 전용(`EmotialController.cs:194-207`)이고, 구독은 `CharacterChanged`·`EmotionImageChanged`·`MotionEnded` 3건뿐이다.

`_lastBalloonSlot`은 저장되지만 그것으로 카드를 되살리는 코드는 없다(`Bind`의 "이미 떠 있을 때 이미지만 교체"가 전부).

### 1.2 말풍선 생존 여부가 증상을 가른다

설정창 닫기 3경로가 모두 같은 조건을 쓴다(`SettingController.cs:321·387·413`):

```csharp
if (TalkingPanel.activeSelf && !_serverClient.HasActiveAnswer)
    _panelManager.ResponseTextEnd(false);   // 말미에서 카드를 숨긴다
```

- 말풍선이 떠 있을 때 닫으면 → `ResponseTextEnd`가 카드를 숨김 → **복원 경로 없음** → 안 나온다
- 말풍선이 사라진 뒤 닫으면 → 이 호출을 건너뜀 → 3초 뒤 `AnnounceTalking` 코루틴의 `UpdateLive2DExpression("Idle")`이 `blocked=false`가 된 뒤 실행 → 카드가 되살아난다

후자는 의도된 복원이 아니라 **안내 모션의 부수효과**이고, 되살아나는 것도 마지막 감정이 아니라 항상 `Idle`이다.

### 1.3 `ResponseTextEnd`가 과부하되어 있다

호출부 14곳 중 실제 "대화 종료"가 아닌 것:

| 위치 | 상황 |
|---|---|
| `ServerClient.cs:337` (`ForceStopResponse`) | 강제 중단 — **설정창 열기**가 여기로 들어온다 |
| `ServerClient.Streaming.cs:78` | 턴 **시작** 시 이전 선톡 말풍선 정리 |
| `SettingController.cs:321·387·413` | 설정창 닫기 |
| `ActionManager.cs:317` (`AnnounceTalking`) | 창 열기/닫기 안내 후속 |
| `FontSizeTrigger.cs:51` | **설정창 폰트 크기 견본 텍스트를 뗄 때** |

마지막 것은 명백한 결함이다 — 설정창에서 폰트 슬라이더를 만지기만 해도 감정 카드가 사라진다. `FontSizeTrigger`는 `OnPointerDown`에서 말풍선에 견본 문구를 띄우고 `OnPointerUp`에서 닫을 뿐인데, 닫는 수단이 `ResponseTextEnd`밖에 없어서 카드까지 딸려 간다.

### 1.4 설정창과 로그창의 비대칭

| | 설정창 | 로그창 |
|---|---|---|
| 열 때 대화 | `ForceStopResponse()` → `chat_cancel` 발신 + `ResponseTextEnd(true)` (`SettingController.cs:300`) | **끊지 않는다** |
| 열 때 카드 | 위 경로로 숨김 (확실) | `AnnounceCharacterAction(3)`에만 의존 |
| 닫을 때 | 비동기 페이드(`WindowAnimator.Hide`)라 announce 시점에 `activeSelf`가 아직 true | 동기 `SetActive(false)`라 곧바로 `blocked=false` |

로그창은 카드를 숨기는 유일한 수단이 `AnnounceCharacterAction(3)`인데, 이건 발화·대기 중이면 `SuppressAnnouncement`가 통째로 건너뛴다(`ActionManager.cs:203, 357-362`) → **발화 중 로그창을 열면 카드가 로그창 위에 남는다.**

## 2. 설계

### 2.1 상태 소유 — `EmotialController`

```csharp
string _balloonSlotWanted;   // 띄워야 할 슬롯. null이면 띄우지 않는다
string _balloonSlotShown;    // 지금 카드에 올려 둔 슬롯(표시 중일 때만 유효)
```

- `UpdateLive2DExpression` — `blocked`를 보지 않고 `_balloonSlotWanted`만 갱신한다. 표시·숨김은 하지 않는다.
- 대화 종료(`ResponseTextEnd`) — `_balloonSlotWanted = null`.
- 매 프레임 — `blocked`와 설정 토글을 읽어 원하는 상태와 실제 상태를 맞춘다.
- 시스템 안내(ActionManager의 announce/error/success 코루틴)가 표정을 Idle로 되돌릴 때는 UpdateLive2DExpression(emotion, updateCard: false)로 호출한다 — 카드 슬롯은 대화 상태만 따른다.

폴링 비용은 패널 `activeSelf` 3회(설정·로그·ThinkPanel) + 문자열 비교 1회이고, 카드가 떠 있을 때만 View의 `IsShown`을 추가로 묻는다. 값이 같으면 아무것도 하지 않는다(위성 레이아웃 엔진과 같은 원칙).

### 2.2 판정 — `Layout/EmotionCardGate` (순수)

```csharp
public enum EmotionCardAction { None, Show, Hide }

/// wanted : 띄워야 할 슬롯(null/빈 문자열 = 없음)
/// shown  : 지금 떠 있는 슬롯(null = 안 떠 있음 — 퇴장 페이드 중도 "안 떠 있음"으로 친다)
/// blocked: 설정창 또는 로그창이 열려 있다
/// enabled: 설정의 감정 말풍선 토글(S.Current.character.thinkBalloon)
public static EmotionCardAction Decide(string wanted, string shown, bool blocked, bool enabled);
```

규칙: `target = (blocked || !enabled) ? null : wanted` → `target == shown`이면 `None`, `target == null`이면 `Hide`, 아니면 `Show`.

이 한 줄짜리 규칙에서 다음이 전부 따라 나온다.

| 상황 | 결과 |
|---|---|
| 창을 연다 | `Hide` — 기존과 같다(발화 중 로그창 구멍도 메워진다) |
| 창을 닫는다 (대화 진행 중) | `Show(직전 감정)` — **결함 수정** |
| 창을 닫는다 (대화 종료 후) | `None` — `wanted`가 이미 null |
| 감정이 바뀐다 | `Show(새 슬롯)` — `shown`과 다르므로 |
| 설정에서 감정 말풍선을 끈다 | `Hide` — 즉시 반영(기존엔 다음 감정까지 남았다) |
| 퇴장 페이드 중 새 감정 | `Show` — `IsShown`이 false라 `shown`이 null |

### 2.3 말풍선 닫기 분리 — `PanelManager`

```csharp
/// 말풍선만 닫고 텍스트를 비운다. 감정 카드·마이크는 건드리지 않는다.
public void CloseBubble();

/// 대화 종료 — CloseBubble + 마이크 재개(isTalk) + 감정 카드 해제.
public void ResponseTextEnd(bool isTalk);
```

`FontSizeTrigger.OnPointerUp`은 `CloseBubble()`을 쓴다 — 견본 문구를 떼는 것은 대화 종료가 아니다.

`ResponseTextEnd`는 카드를 직접 숨기는 대신 `EmotialController.ClearEmotionCard()`로 `_balloonSlotWanted`를 비운다. 실제 숨김은 2.1의 폴링이 같은 프레임에 수행한다.

### 2.4 설정창은 대화를 끊지 않는다

`SettingController.OnSettings()`의 `_serverClient.ForceStopResponse()`(`:300`)를 제거한다. 로그창과 동작이 같아진다 — 창을 열어 두는 동안에도 응답이 계속 흐르고, 카드는 `blocked`로 가려졌다가 닫으면 돌아온다.

`StopIdleMotion()`·`StopMotion()`(모션 정지)은 그대로 둔다 — 설정창의 캐릭터 미리보기 때문이다.

**주의해서 볼 것**: 설정을 *적용*할 때의 서버 재시작·모델 교체 경로는 건드리지 않는다. 그쪽에서 진행 중 응답을 끊어야 한다면 이미 해당 경로가 담당한다(`SendRestartingToServer` 등). 이 변경은 "창을 여는 행위" 하나만 무해하게 만든다.

창이 열린 동안에도 응답 말풍선(TalkingPanel)은 그대로 흐른다 — 로그창과 같은 동작이며 의도된 것이다. 가려지는 것은 감정 카드뿐이다.

## 3. 테스트

### EditMode 신규 — `EmotionCardGateTests` (Layout 스위트)

1. `wanted=null, shown=null` → `None`
2. `wanted="happy", shown=null, blocked=false` → `Show`
3. `wanted="happy", shown="happy"` → `None` (매 프레임 재호출이 헛돌지 않는다)
4. `wanted="happy", shown="happy", blocked=true` → `Hide` (창을 연다)
5. `wanted="happy", shown=null, blocked=true` → `None` (이미 숨겨져 있다)
6. **`wanted="happy", shown=null, blocked=false` → `Show`** (창을 닫는다 — 이 스펙의 회귀 가드)
7. `wanted=null, shown="happy"` → `Hide` (대화 종료)
8. `enabled=false`면 `wanted`가 무엇이든 `Hide`/`None`
9. 빈 문자열은 null과 같게 취급

### 수동 실빌드

1. 대화 중(말풍선이 떠 있는 동안) 설정창을 열었다 **바로 닫으면** 감정 카드가 직전 감정 그대로 돌아온다.
2. 로그창으로 같은 것을 확인한다.
3. 대화가 끝난 뒤(말풍선이 사라진 뒤) 창을 열었다 닫으면 카드가 **뜨지 않는다**(예전의 `Idle` 깜빡임이 사라진다).
4. 발화 중에 로그창을 열면 카드가 **사라진다**(예전엔 로그창 위에 남았다).
5. 설정 > 폰트 크기 슬라이더를 누르고 있으면 견본 문구가 뜨고, 떼면 견본만 사라진다 — **감정 카드는 그대로 있다.**
6. 대화 도중 설정창을 열어도 **응답이 끊기지 않는다**(음성·텍스트가 계속 이어진다). 닫으면 카드가 돌아온다.
7. 설정 > 캐릭터에서 감정 말풍선 토글을 끄고 **확인**을 누르면, 대화가 진행 중이어도 창이 닫힌 뒤 카드가 다시 뜨지 않는다(창이 열린 동안은 어차피 가려져 있다). 취소로 닫으면 Current가 그대로라 카드가 다시 뜬다.
8. 설정창을 3초 이상 열었다 닫는다 — "설정 닫힘" 안내 말풍선은 뜨되 **평상 카드는 뜨지 않는다**.
9. 대화 도중 설정창을 열어 두면 응답 말풍선은 계속 갱신되고 감정 카드만 가려진다.
