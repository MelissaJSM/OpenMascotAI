# 감정 카드 표시 상태 소유권 배선 — 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 스펙 `docs/superpowers/specs/2026-09-16-emotion-card-visibility-design.md` §2의 배선을 완성해, 창을 닫으면 감정 카드가 돌아오게 한다(순수 판정 `EmotionCardGate`와 테스트 9건은 이미 작업 트리에 있고 미커밋이다).

**Architecture:** `EmotialController`가 "띄워야 할 슬롯" 하나를 소유하고 매 프레임 `EmotionCardGate.Decide`로 실제 표시를 맞춘다. `PanelManager`는 말풍선 닫기(`CloseBubble`)와 대화 종료(`ResponseTextEnd`)를 분리하고, 대화 종료 때 컨트롤러의 슬롯을 비운다. 설정창 열기는 더 이상 응답을 끊지 않는다.

**Tech Stack:** Unity 6000.3.5f2, C#, EditMode(NUnit). MonoBehaviour 배선은 실빌드 수동 체크리스트(스펙 §3)로 검증한다.

**공통 명령** (Git Bash):
- `UNITY="C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe"`, `CLIENT="C:/Users/RPIO_DEV_EX/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client"`, `SCRATCH`=세션 스크래치패드.
- 컴파일+EditMode: `"$UNITY" -batchmode -projectPath "$CLIENT" -runTests -testPlatform EditMode -testResults "$SCRATCH/editmode.xml" -logFile "$SCRATCH/editmode.log"` (**`-quit` 금지**). 기준선: 실패는 `OrtUnityEnvTest.GetOrtLibPathExists`(서드파티) 1건만 허용, 로그에 `error CS` 0.
- 결과 집계: `grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' "$SCRATCH/editmode.xml" | head -1`
- 빌드: `"$UNITY" -batchmode -quit -projectPath "$CLIENT" -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir "$SCRATCH/build-emotion" -logFile "$SCRATCH/build.log"` → 로그에 `[PlayerBuild] Succeeded`.

---

### Task 1: 게이트·테스트 커밋

**Files:**
- Commit(기존 미커밋): `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/EmotionCardGate.cs`(+.meta), `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/EmotionCardGateTests.cs`(+.meta)

- [ ] **Step 1: 테스트가 스펙 §3의 9건을 담는지 확인**

Run: `grep -c "\[Test\]" OpenMascotAI_Client/Assets/Tests/EditMode/Layout/EmotionCardGateTests.cs`
Expected: `9` 이상.

- [ ] **Step 2: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/EmotionCardGate.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/EmotionCardGate.cs.meta OpenMascotAI_Client/Assets/Tests/EditMode/Layout/EmotionCardGateTests.cs OpenMascotAI_Client/Assets/Tests/EditMode/Layout/EmotionCardGateTests.cs.meta
git commit -m "feat(emotion-card): 표시 판정 EmotionCardGate(순수) + 테스트 9건"
```

---

### Task 2: EmotialController — 슬롯 소유·매 프레임 동기화

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Live2D/EmotialController.cs` (필드 43 근처, `Update()` 194, `UpdateLive2DExpression` 438-451)

- [ ] **Step 1: 필드 추가** — `_lastBalloonSlot` 선언(43행) 바로 아래에:

```csharp
        private string _balloonSlotWanted;  // 띄워야 할 슬롯(스펙 2026-09-16 표시 소유권 §2.1). null이면 띄우지 않는다
```

- [ ] **Step 2: `Update()` 첫 줄에 동기화 호출** — 기존 `private void Update()` 본문 맨 앞(`if (_moodBucket != "loading") return;` 앞)에 한 줄:

```csharp
            SyncEmotionCard();   // 카드 표시는 매 프레임 원하는 상태와 실제를 맞춘다 — 값이 같으면 비용은 activeSelf 2회 + 문자열 비교 1회
```

- [ ] **Step 3: `UpdateLive2DExpression` 꼬리(438-451행) 교체** — 아래 블록을 지우고:

```csharp
            if (string.IsNullOrEmpty(emotion) || !S.Current.character.thinkBalloon || _panelManager == null) return;
            var balloonSlot = EmotionImageSlots.SlotFor(emotion);
            bool blocked = _panelManager.Panels[(int)UISettingEnums.PanelsEnum.SettingPanel].activeSelf
                        || _panelManager.Panels[(int)UISettingEnums.PanelsEnum.LOGPanel].activeSelf;
            var think = _panelManager.Panels[(int)UISettingEnums.PanelsEnum.ThinkPanel];
            if (!blocked)
            {
                _lastBalloonSlot = balloonSlot;
                var view = BalloonView;
                if (view != null) view.Show(balloonSlot, ResolveBalloonSprite(balloonSlot));
                else { think.SetActive(true); ApplyBalloonSprite(balloonSlot); }
            }
            else ThinkBalloonView.HideOrDeactivate(think);
        }
```

이걸로 바꾼다:

```csharp
            // 카드는 여기서 띄우지 않는다 — 원하는 슬롯만 적고, 표시·숨김은 SyncEmotionCard가 매 프레임 맞춘다
            // (창 열림·설정 토글을 여기서 보면 창을 닫을 때 되돌릴 경로가 없다 — 스펙 2026-09-16 표시 소유권 §1).
            if (!string.IsNullOrEmpty(emotion)) _balloonSlotWanted = EmotionImageSlots.SlotFor(emotion);
        }

        /// <summary>대화 종료 — 카드를 내린다(실제 숨김은 같은 프레임의 SyncEmotionCard).</summary>
        public void ClearEmotionCard() => _balloonSlotWanted = null;

        /// <summary>
        /// 원하는 슬롯(_balloonSlotWanted) vs 지금 떠 있는 슬롯을 EmotionCardGate로 비교해 필요한 것만 한다.
        /// 창(설정·로그)이 열려 있거나 설정 토글이 꺼져 있으면 목표는 "없음"이다.
        /// </summary>
        void SyncEmotionCard()
        {
            if (_panelManager == null) return;
            var panels = _panelManager.Panels;
            bool blocked = panels[(int)UISettingEnums.PanelsEnum.SettingPanel].activeSelf
                        || panels[(int)UISettingEnums.PanelsEnum.LOGPanel].activeSelf;
            string shown = IsThinkPanelActive() ? _lastBalloonSlot : null;
            switch (EmotionCardGate.Decide(_balloonSlotWanted, shown, blocked, S.Current.character.thinkBalloon))
            {
                case EmotionCardAction.Show:
                    _lastBalloonSlot = _balloonSlotWanted;
                    var view = BalloonView;
                    if (view != null) view.Show(_balloonSlotWanted, ResolveBalloonSprite(_balloonSlotWanted));
                    else { panels[(int)UISettingEnums.PanelsEnum.ThinkPanel].SetActive(true); ApplyBalloonSprite(_balloonSlotWanted); }
                    break;
                case EmotionCardAction.Hide:
                    ThinkBalloonView.HideOrDeactivate(panels[(int)UISettingEnums.PanelsEnum.ThinkPanel]);
                    break;
            }
        }
```

- [ ] **Step 4: using 추가** — 파일 상단 `using OpenMascotAI.GUI;` 아래에 `using OpenMascotAI.Layout;` (EmotionCardGate·EmotionCardAction 네임스페이스). `Assembly-CSharp`는 `OpenMascotAI.Layout` asmdef를 이미 참조한다(SatelliteLayoutEngine이 쓴다).

- [ ] **Step 5: 컴파일 확인** — EditMode 명령 실행, 로그에 `error CS` 0.

Run: `grep -c "error CS" "$SCRATCH/editmode.log"` → `0`

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Live2D/EmotialController.cs
git commit -m "feat(emotion-card): EmotialController가 띄울 슬롯을 소유하고 매 프레임 게이트로 동기화"
```

---

### Task 3: PanelManager.CloseBubble 분리·FontSizeTrigger

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/PanelManager.cs:209-236`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/FontSizeTrigger.cs:48-52`

- [ ] **Step 1: `ResponseTextEnd` 교체** — 기존 메서드(209-236행, XML 주석 포함)를 아래로 바꾼다:

```csharp
        /// <summary>
        /// 말풍선만 닫고 텍스트를 비운다. 감정 카드·마이크는 건드리지 않는다
        /// (폰트 크기 견본처럼 "대화 종료가 아닌" 닫기 — 스펙 2026-09-16 표시 소유권 §2.3).
        /// </summary>
        public void CloseBubble()
        {
            var talkingPanelIndex = (int)UISettingEnums.PanelsEnum.TalikngPanel;
            if (IsValid(panels, talkingPanelIndex))
            {
                var panel = panels[talkingPanelIndex];
                if (panel != null && panel.activeSelf)
                    panel.SetActive(false);
            }

            int respIdx = (int)UISettingEnums.TextsEnum.ResponseText;
            if (_textManager != null && IsValid(_textManager.Texts, respIdx))
                _textManager.Texts[respIdx].text = string.Empty;

            _transient = false;
            ++_textGen;
        }

        /// <summary>
        /// 대화 종료 — 말풍선 닫기 + (어시스턴트 발화였으면) VAD 재개 + 감정 카드 해제.
        /// 카드는 직접 숨기지 않고 EmotialController의 "띄울 슬롯"을 비운다(실제 숨김은 같은 프레임의 폴링).
        /// </summary>
        /// <param name="isTalk">어시스턴트 발화 여부</param>
        public void ResponseTextEnd(bool isTalk)
        {
            CloseBubble();

            if (isTalk)
                GameManager.Instance.StreamingSampleMic?.ResumeListening();

            var emotial = GameManager.Instance != null ? GameManager.Instance.EmotialController : null;
            if (emotial != null) emotial.ClearEmotionCard();
            else ThinkBalloonView.HideOrDeactivate(_panelManager.panels[(int)UISettingEnums.PanelsEnum.ThinkPanel]);   // 컨트롤러 없는 씬(인트로) 폴백
        }
```

- [ ] **Step 2: FontSizeTrigger.OnPointerUp** — `_panelManager.ResponseTextEnd(false);`를 `_panelManager.CloseBubble();`로 바꾸고 XML 주석의 "대화창을 닫거나 초기화합니다"를 "견본 말풍선만 닫습니다(감정 카드는 유지)"로 고친다.

- [ ] **Step 3: using 확인** — PanelManager.cs는 이미 `OpenMascotAI.Live2D`를 쓰나? `grep -n "using OpenMascotAI.Live2D" PanelManager.cs`가 비면 `GameManager.EmotialController` 타입 접근에 필요하므로 상단에 `using OpenMascotAI.Live2D;`를 추가한다(EmotialController의 네임스페이스는 파일 상단 `namespace` 줄로 확인: `grep -n "^namespace" Live2D/EmotialController.cs`).

- [ ] **Step 4: 컴파일 확인** — EditMode 명령, `error CS` 0.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/PanelManager.cs OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/FontSizeTrigger.cs
git commit -m "feat(emotion-card): 말풍선 닫기(CloseBubble)와 대화 종료를 분리 — 견본 닫기는 카드를 건드리지 않는다"
```

---

### Task 4: 설정창 열기가 응답을 끊지 않게

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/SettingController.cs:299-302`

- [ ] **Step 1: 교체** — 

```csharp
                // 대화 및 모션 중단
                _serverClient.ForceStopResponse();
                _actionManager.StopIdleMotion();
                _emotialController.StopMotion();
```
을
```csharp
                // 모션만 멈춘다(설정창 캐릭터 미리보기). 응답은 끊지 않는다 — 로그창과 같은 동작이며,
                // 카드는 창이 열린 동안 게이트가 가리고 닫으면 돌아온다(스펙 2026-09-16 표시 소유권 §2.4).
                _actionManager.StopIdleMotion();
                _emotialController.StopMotion();
```

- [ ] **Step 2: `_serverClient`가 이 파일에서 다른 곳에 쓰이는지 확인** — `grep -n "_serverClient" SettingController*.cs`. 다른 사용처가 있으면 필드는 둔다. 이 한 곳뿐이면 필드·할당도 지운다.

- [ ] **Step 3: 컴파일 확인** — EditMode 명령, `error CS` 0.

- [ ] **Step 4: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Server/SettingController.cs
git commit -m "fix(emotion-card): 설정창 열기가 진행 중 응답을 끊지 않는다"
```

---

### Task 5: 전체 검증·문서

**Files:**
- Modify: `docs/superpowers/specs/2026-09-16-emotion-card-visibility-design.md` (상태 줄)

- [ ] **Step 1: 전체 EditMode** — 기준선(허용 실패 1건, `error CS` 0). 통과 수를 기록한다.

- [ ] **Step 2: Win64 빌드** — `[PlayerBuild] Succeeded`.

- [ ] **Step 3: 스펙 상단에 상태 기록** — 제목 아래에 `- 상태: 구현 완료(2026-09-16). 수동 실빌드 §3 7항목은 사용자 실측 대기.` 한 줄.

- [ ] **Step 4: 커밋**

```bash
git add docs/superpowers/specs/2026-09-16-emotion-card-visibility-design.md
git commit -m "docs(emotion-card): 표시 소유권 배선 완료 상태 기록"
```

- [ ] **Step 5: 사용자에게 스펙 §3 수동 7항목을 안내한다.** 특히 1(대화 중 설정창 열었다 닫기 → 카드 복귀)과 6(설정창을 열어도 응답이 이어짐).
