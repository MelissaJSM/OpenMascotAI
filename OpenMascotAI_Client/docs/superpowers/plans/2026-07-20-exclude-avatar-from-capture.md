# 화면 캡처에서 아바타 제외 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 앱 창(Live2D 아바타 + 스니핑 오버레이)이 모든 화면 캡처 경로에서 제외되어, 순수한 바탕화면만 캡처되도록 한다.

**Architecture:** `TransparentApp.cs`의 창 초기화 시점에 `SetWindowDisplayAffinity(hWnd, WDA_EXCLUDEFROMCAPTURE)`를 한 번 호출한다. 이 플래그는 DWM 합성 단계에서 앱 창을 캡처 대상에서 제외하므로, 화면 DC 기반 BitBlt를 공유하는 네 캡처 경로(부분/전체/실시간/카톡)가 코드 변경 없이 자동으로 해결된다.

**Tech Stack:** Unity (C#), Win32 P/Invoke (user32.dll), Windows 10 2004+ (WDA_EXCLUDEFROMCAPTURE)

---

## 테스트 방식에 대한 주의

이 변경은 **자동화 단위 테스트가 불가능**하다:
- `SetWindowDisplayAffinity`는 Win32 API로, 실제 OS 창 핸들에 대해서만 의미가 있다.
- 창 설정 코드는 `#if !UNITY_EDITOR` 안에 있어 **에디터 플레이 모드에서 실행되지 않는다.**
- 따라서 검증은 **빌드 후 실제 화면 캡처 결과 육안 확인**으로만 가능하다.

이 계획은 TDD 대신 (1) 컴파일 검증 → (2) 빌드 → (3) 네 경로 수동 캡처 검증 순으로 진행한다.

---

## File Structure

**변경 파일: 단 하나.**

- Modify: `Assets/Scripts/ProjectLucia/Windows/TransparentApp.cs`
  - Win32 API 정의 영역: `SetWindowDisplayAffinity` P/Invoke 추가
  - 상수 영역: `WdaNone`, `WdaExcludeFromCapture` 추가
  - `Start()` (`#if !UNITY_EDITOR` 블록): 창 핸들 확보 직후 플래그 호출

캡처 관련 파일(`DesktopCapture.cs`, `SnippingOverlay.cs`, `DesktopObserver.cs`, `KakaoPopupWatcher.cs`)은 **건드리지 않는다.**

---

### Task 1: SetWindowDisplayAffinity P/Invoke 및 상수 추가

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Windows/TransparentApp.cs`

- [ ] **Step 1: P/Invoke 선언 추가**

`Win32 API Definitions` region 안, 기존 `ShowWindow` 선언 아래(약 47~48행 부근)에 추가:

```csharp
        // 창을 모든 화면 캡처에서 제외하기 위한 API (Win10 2004+)
        [DllImport("user32.dll")]
        public static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);
```

- [ ] **Step 2: 상수 추가**

`Constants & Fields` region 안, 기존 `SwHide` 상수 아래(약 75~76행 부근)에 추가:

```csharp
        // 창 표시 어피니티 상수 (SetWindowDisplayAffinity)
        private const uint WdaNone = 0x00000000;
        private const uint WdaExcludeFromCapture = 0x00000011;
```

- [ ] **Step 3: 컴파일 확인 (에디터로 전환)**

Unity 에디터로 포커스를 옮겨 컴파일이 통과하는지 확인한다.
Expected: 컴파일 에러 없음. (아직 호출부가 없으므로 동작 변화는 없다.)

- [ ] **Step 4: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Windows/TransparentApp.cs
git commit -m "캡처 제외: SetWindowDisplayAffinity P/Invoke 및 상수 추가"
```

---

### Task 2: Start()에서 캡처 제외 플래그 적용

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Windows/TransparentApp.cs`

- [ ] **Step 1: Start()에 플래그 호출 추가**

`#if !UNITY_EDITOR`의 `Start()` 안, `_hWnd = GetActiveWindow();`(약 113행) 바로 다음 줄에 추가:

```csharp
            // 앱 창(아바타 + 오버레이)을 모든 화면 캡처에서 제외한다.
            // 사용자에게는 정상적으로 보이지만, BitBlt/DXGI/Graphics Capture 결과에는 빠진다.
            bool captureExcluded = SetWindowDisplayAffinity(_hWnd, WdaExcludeFromCapture);
            if (SettingData.IsDebug && !captureExcluded)
                Debug.LogWarning("[TransparentApp] SetWindowDisplayAffinity 실패 — Win10 2004 미만일 수 있음");
```

- [ ] **Step 2: 컴파일 확인**

Unity 에디터에서 컴파일 통과 확인.
Expected: 컴파일 에러 없음. (`SettingData.IsDebug`는 이미 이 프로젝트 전반에서 사용 중이므로 using/참조 추가 불필요.)

- [ ] **Step 3: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Windows/TransparentApp.cs
git commit -m "캡처 제외: 시작 시 앱 창을 화면 캡처에서 제외 (WDA_EXCLUDEFROMCAPTURE)"
```

---

### Task 3: 빌드 및 네 캡처 경로 수동 검증

**Files:** (코드 변경 없음 — 검증 전용 태스크)

- [ ] **Step 1: 스탠드얼론 빌드 생성**

Unity에서 Windows 스탠드얼론 빌드를 만든다. (에디터에서는 `#if !UNITY_EDITOR`로 플래그가
적용되지 않으므로 반드시 빌드로 검증해야 한다.)

- [ ] **Step 2: 부분(영역) 캡처 검증**

앱 실행 후 Pause 키로 영역 선택 캡처를 수행한다. 아바타가 화면에 보이는 영역을 드래그해 캡처.
Expected: 저장된 캡처 이미지에 **아바타/어두운 오버레이/선택 사각형이 없고**, 아래 바탕화면만 보인다.
동시에 실제 화면에서는 아바타가 **정상적으로 계속 보인다.**

- [ ] **Step 3: 전체 캡처 검증 (Shift+Pause)**

Shift+Pause로 전체 화면 캡처.
Expected: 캡처 이미지에 아바타 없음, 바탕화면만.

- [ ] **Step 4: 실시간 캡처 검증 (DesktopObserver)**

실시간 캡처 기능이 동작하는 상태에서 아바타가 화면에 떠 있게 둔다.
Expected: `DesktopObserver`가 넘기는 캡처 프레임에 아바타가 잡히지 않는다.
(디버그 로그나 실시간 캡처 소비처에서 확인.)

- [ ] **Step 5: 카톡 팝업 캡처 검증**

카카오톡 팝업이 아바타와 겹치는 위치에 뜨도록 유도한다.
Expected: `KakaoPopupWatcher`가 뜬 팝업 캡처에 아바타가 겹쳐 찍히지 않는다.

- [ ] **Step 6: 네 경로 모두 통과 시 완료**

네 경로 모두에서 아바타가 캡처에 안 잡히고, 실제 화면에는 아바타가 계속 보이면 완료.
문제가 있으면 systematic-debugging 스킬로 원인을 좁힌다 (예: 플래그 반환값, Windows 버전,
`_hWnd`가 올바른 최상위 창인지).

---

## Self-Review

**Spec coverage:**
- 원인(화면 DC 공유 BitBlt) → Task 1~2가 근본 원인 지점(창 어피니티)에서 해결. ✅
- 네 캡처 경로 → Task 3에서 각각 검증. ✅
- Win10 2004+ 결정, 폴백 없음 → Task 2에서 실패 시 경고 로그만, 폴백 없음. ✅
- 모든 캡처 제외(OBS 포함) → WDA_EXCLUDEFROMCAPTURE 사용. ✅
- 에디터 검증 불가 → Task 3에서 빌드 검증 명시. ✅

**Placeholder scan:** 모든 코드 스텝에 실제 코드 포함, TBD/TODO 없음. ✅

**Type consistency:** `WdaExcludeFromCapture`(Task 1 정의) → Task 2에서 동일 이름 사용. `SetWindowDisplayAffinity` 시그니처 일치. `_hWnd`는 기존 필드 재사용. ✅
