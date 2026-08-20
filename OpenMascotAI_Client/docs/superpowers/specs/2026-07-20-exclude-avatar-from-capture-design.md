# 화면 캡처에서 아바타(Live2D) 제외 — 설계 문서

- 작성일: 2026-07-20
- 브랜치: feature/voice-pipeline-redesign (또는 별도 브랜치)
- 상태: 승인됨

## 문제

앱은 투명 배경의 전체화면 오버레이 창(`FullScreenWindow`, layered, topmost)으로 동작하며,
그 위에 Live2D 아바타를 렌더링한다. 화면을 캡처하면 아바타까지 함께 찍힌다.

원인은 캡처 코드의 버그가 아니라 캡처 방식 자체에 있다. 네 개의 캡처 경로가 모두
**화면 전체 DC**(`GetDC(IntPtr.Zero)`)에서 `BitBlt(SRCCOPY)`로 픽셀을 떠온다.
화면 DC는 DWM이 합성한 최종 모니터 출력이므로, 그 위에 떠 있는 앱 창(아바타 레이어)이
그대로 포함된다.

### 영향받는 캡처 경로

| 경로 | 진입점 | 캡처 구현 |
|------|--------|-----------|
| 부분(영역) 캡처 | `SnippingOverlay.CaptureSelectionCoroutine` | `DesktopCapture.CaptureRegion` |
| 전체 캡처 (Shift+Pause) | `SnippingOverlay.CaptureFullDisplayCoroutine` | `DesktopCapture.CaptureFullPrimaryDisplay` |
| 실시간 캡처 | `DesktopObserver` | `DesktopCapture.CaptureFullPrimaryDisplayRaw` |
| 카톡 팝업 캡처 | `KakaoPopupWatcher.CaptureAfterSettle` | `KakaoPopupWatcher.CaptureScreenRegion` (독립 BitBlt) |

앞 세 경로는 `DesktopCapture.CaptureRegionRaw`를 공유하고, 카톡 경로는 별도 BitBlt를
갖지만 **역시 화면 전체 DC**에서 떠온다. 따라서 네 경로 모두 같은 근본 원인을 공유한다.

## 결정 사항

- **최소 지원 OS: Windows 10 2004 (빌드 19041) 이상.** `WDA_EXCLUDEFROMCAPTURE`가
  이 버전부터 지원되므로 폴백이 필요 없다.
- **아바타는 모든 캡처에서 제외.** 앱 자체 캡처뿐 아니라 OBS·화면공유·원격데스크톱 등
  외부 캡처에서도 아바타가 보이지 않아도 된다. (버튜버식 방송 송출 요구 없음)

## 해법

`SetWindowDisplayAffinity(hWnd, WDA_EXCLUDEFROMCAPTURE)` 플래그를 앱 창 핸들에
**시작 시 한 번** 설정한다.

- 사용자 눈에는 창(아바타)이 **정상적으로 보인다.**
- 하지만 모든 화면 캡처 API(BitBlt / PrintWindow / DXGI / Windows.Graphics.Capture)에서는
  이 창이 **제외**되어, 캡처 결과에는 창 아래의 실제 바탕화면만 담긴다.
- 네 캡처 경로가 공유하는 **화면 DC 합성 단계에서** 아바타 레이어가 제거되므로,
  캡처 코드는 한 줄도 바꿀 필요가 없다.

### 변경 범위

**변경 파일은 `Assets/Scripts/ProjectLucia/Windows/TransparentApp.cs` 하나뿐이다.**
`DesktopCapture`, `SnippingOverlay`, `DesktopObserver`, `KakaoPopupWatcher`는 건드리지 않는다.

#### 1. P/Invoke 및 상수 추가

`TransparentApp`의 Win32 API 정의 영역에 추가:

```csharp
[DllImport("user32.dll")]
public static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);
```

상수 영역에 추가:

```csharp
private const uint WdaNone = 0x00000000;
private const uint WdaExcludeFromCapture = 0x00000011;
```

#### 2. `Start()`에서 한 번 호출

`#if !UNITY_EDITOR` 블록 안, `_hWnd = GetActiveWindow()`로 핸들을 확보한 직후:

```csharp
bool captureExcluded = SetWindowDisplayAffinity(_hWnd, WdaExcludeFromCapture);
if (SettingData.IsDebug && !captureExcluded)
    Debug.LogWarning("[TransparentApp] SetWindowDisplayAffinity 실패 — Win10 2004 미만일 수 있음");
```

## 부수 효과 (모두 바람직함)

- **스니핑 캡처 시 어두운 오버레이 패널과 선택 사각형도 캡처에서 제외된다.**
  스크린샷에 앱 UI가 섞이지 않는다. (기존 방식에서는 캡처 직전 창 숨김이 필요했던 문제가
  이 플래그로 자동 해결된다.)
- **깜빡임 없음**, 실시간 캡처(연속 프레임)도 그대로 동작한다.

## 검증

에디터에서는 창 설정이 `#if !UNITY_EDITOR`로 제외되므로 **플래그가 걸리지 않는다.**
따라서 최종 검증은 **빌드**에서만 가능하다.

빌드 후 네 경로를 모두 확인한다:

1. 부분(영역) 캡처 — 드래그 선택 후 결과에 아바타/오버레이 없음
2. 전체 캡처 (Shift+Pause) — 결과에 아바타 없음
3. 실시간 캡처 (`DesktopObserver`) — 캡처 프레임에 아바타 없음
4. 카톡 팝업 캡처 — 팝업 영역에 아바타가 겹쳐도 캡처에 안 잡힘

각 경우 사용자 화면에는 아바타가 **정상적으로 계속 보여야** 한다.

## 대안 (기각)

- **캡처 직전 창 숨김(ShowWindow SW_HIDE) 후 복원**: 눈에 보이는 깜빡임이 생기고,
  30fps 연속 실시간 캡처와 근본적으로 충돌한다. 경로마다 개별 수정이 필요해 복잡하다.
- **DXGI Desktop Duplication / Windows.Graphics.Capture로 백엔드 교체**: 이 API들도
  모니터 단위 캡처는 합성된 데스크톱(=아바타 포함)을 그대로 준다. 결국 창 제외를 위해
  `SetWindowDisplayAffinity`가 다시 필요하므로, 백엔드 교체는 불필요한 대공사다.
