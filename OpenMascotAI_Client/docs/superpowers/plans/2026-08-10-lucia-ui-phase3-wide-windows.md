# Lucia UI 3차 공사 구현 계획 — 와이드 창 재구축

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 설정창을 Win11 스타일 와이드(920×580, 사이드바+카드+리사이즈)로, 로그창을 와이드 툴바형(820×560)으로 런타임 개조한다. 기존 컨트롤 배선은 재부모화로 보존, 셸·장식은 전부 신규 코드 생성.

**Architecture:** 스펙 `docs/superpowers/specs/2026-08-10-lucia-ui-phase3-wide-windows-design.md` 3절. 핵심 전략 = "셸은 신규, 배선은 보존": 구조 조사(스펙 3절 근거)로 모든 매니저 배선이 오브젝트 참조임이 확정 — `SetParent`+VLG 자동 배치로 좌표 이식 없이 재구성.

**Tech Stack:** 1·2차와 동일 (Unity 6000.3.5f2, uGUI+TMP, UiTheme/UiSprites, NUnit EditMode)

---

## 실행 환경 주의사항 (1·2차와 동일 — 요약)

- 작업 디렉터리 `C:\Users\USERNAME\Documents\GitHub\ProjectLucia`, git 느림(timeout 300000, 상대 경로), 커밋 말미 Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
- Unity 배치: `Start-Process -Wait`, 테스트 전 낡은 XML 삭제, 합격 = failed 1건(기지 `OrtUnityEnvTest`)만
- 씬/프리팹 무수정 — 전부 UiRebuildInstaller 계열 런타임 처리. 기존 파일 수정 전 Read 필수.
- **구조 조사 실측 참조**: 행 재부모화 안전(오브젝트 참조 배선), SettingContent 5개(Menu/Graphic/Monitoring/Voice/Etc)는 ScrollRect+VLG+CSF 완비, 경로 의존 6줄(SettingController.cs:499 Find("Ok"), UiRebuildInstaller Subject/Dimmers 경로 5곳), 통째 이동 예외(FXAA/TAA/DownLoad 2종/CalendarController/VoiceList 2종/Status/ForceReset/ServerApply), 탭 전환 = PanelManager.TabUpdate(SetActive 토글, tabs=SettingContent 5개 참조)

## 파일 구조

```
Assets/Scripts/ProjectLucia/Layout/
  WindowResizeMath.cs        리사이즈 클램프 순수 계산
  SettingSectionMap.cs       탭별 섹션(카드) 경계 테이블 — 행 이름 시퀀스 (순수 데이터+판정)
Assets/Scripts/ProjectLucia/GUI/
  WindowResizeGrip.cs        우하단 그립 (IDragHandler)
  WideWindowBuilder.cs       설정/로그 창 셸 개조 정적 유틸 (NavRail/ContentArea/BottomBar/ToolBar/카드화)
Assets/Tests/EditMode/Layout/
  WindowResizeMathTests.cs / SettingSectionMapTests.cs
수정: UiRebuildInstaller.cs(개조 오케스트레이션+경로 6줄), DraggableWindow.cs(크기 저장 확장),
      SettingController.cs(Ok 직접 참조·tabButtons 갱신 수용), LogController.cs(Rebind 메서드),
      WindowChrome.cs(필요 시 타이틀바 stretch 확인만)
```

---

### Task W1: WindowResizeMath + WindowResizeGrip + 크기 저장 (TDD)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Layout/WindowResizeMath.cs`, `Assets/Scripts/ProjectLucia/GUI/WindowResizeGrip.cs`
- Modify: `Assets/Scripts/ProjectLucia/GUI/DraggableWindow.cs`
- Test: `Assets/Tests/EditMode/Layout/WindowResizeMathTests.cs`

- [ ] **Step 1: 실패하는 테스트**

```csharp
using NUnit.Framework;
using ProjectLucia.Layout;
using UnityEngine;

namespace ProjectLucia.Layout.Tests
{
    public class WindowResizeMathTests
    {
        static readonly Vector2 Min = new(720f, 450f);
        static readonly Vector2 Screen = new(1920f, 1080f);

        [Test]
        public void Clamp_WithinRange_Unchanged()
        {
            var r = WindowResizeMath.Clamp(new Vector2(900f, 560f), Min, Screen, margin: 40f);
            Assert.That(r, Is.EqualTo(new Vector2(900f, 560f)));
        }

        [Test]
        public void Clamp_BelowMin_SnapsToMin()
        {
            var r = WindowResizeMath.Clamp(new Vector2(100f, 100f), Min, Screen, 40f);
            Assert.That(r, Is.EqualTo(Min));
        }

        [Test]
        public void Clamp_AboveScreen_SnapsToScreenMinusMargin()
        {
            var r = WindowResizeMath.Clamp(new Vector2(5000f, 5000f), Min, Screen, 40f);
            Assert.That(r, Is.EqualTo(new Vector2(1880f, 1040f)));
        }

        [Test]
        public void Clamp_CorruptValues_FallBackToMin()
        {
            Assert.That(WindowResizeMath.Clamp(new Vector2(float.NaN, 500f), Min, Screen, 40f), Is.EqualTo(Min));
            Assert.That(WindowResizeMath.Clamp(new Vector2(-10f, 0f), Min, Screen, 40f), Is.EqualTo(Min));
        }

        [Test]
        public void SizeFromDrag_GrowsWithPointerDelta()
        {
            // 그립 드래그: 시작 크기 + (포인터 이동량 x, -y) — 우하단 그립이라 아래로 끌면 커짐
            var r = WindowResizeMath.SizeFromDrag(new Vector2(900f, 560f), new Vector2(50f, -30f));
            Assert.That(r, Is.EqualTo(new Vector2(950f, 590f)));
        }
    }
}
```

- [ ] **Step 2: 실패 확인** → **Step 3: 구현**

`WindowResizeMath.cs`:
```csharp
using UnityEngine;

namespace ProjectLucia.Layout
{
    /// <summary>창 리사이즈 크기 계산 (스크린 픽셀).</summary>
    public static class WindowResizeMath
    {
        public static Vector2 Clamp(Vector2 size, Vector2 min, Vector2 screen, float margin)
        {
            if (float.IsNaN(size.x) || float.IsNaN(size.y) || size.x <= 0f || size.y <= 0f)
                return min;
            return new Vector2(
                Mathf.Clamp(size.x, min.x, Mathf.Max(min.x, screen.x - margin)),
                Mathf.Clamp(size.y, min.y, Mathf.Max(min.y, screen.y - margin)));
        }

        /// <summary>우하단 그립 기준: 우측(+x)·아래(-y) 드래그가 확대.</summary>
        public static Vector2 SizeFromDrag(Vector2 startSize, Vector2 pointerDelta)
        {
            return new Vector2(startSize.x + pointerDelta.x, startSize.y - pointerDelta.y);
        }
    }
}
```

`WindowResizeGrip.cs`:
```csharp
using ProjectLucia.Layout;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ProjectLucia.GUI
{
    /// <summary>창 우하단 리사이즈 그립. 드래그로 sizeDelta 조절 + 저장은 DraggableWindow에 위임.</summary>
    public class WindowResizeGrip : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public RectTransform Target;          // 창 루트
        public Vector2 MinSize = new(720f, 450f);
        public DraggableWindow Window;        // 크기 저장 위임 (null 허용)
        public System.Action OnResized;       // 리사이즈 후 훅 (위치 재클램프 등)

        Vector2 _startSize;
        Vector2 _startPointer;
        bool _resizing;

        public void OnBeginDrag(PointerEventData e)
        {
            if (Target == null || e.button != PointerEventData.InputButton.Left) return;
            _resizing = true;
            _startSize = Target.sizeDelta;
            _startPointer = e.position;
        }

        public void OnDrag(PointerEventData e)
        {
            if (!_resizing) return;
            var size = WindowResizeMath.SizeFromDrag(_startSize, e.position - _startPointer);
            Target.sizeDelta = WindowResizeMath.Clamp(size, MinSize,
                new Vector2(Screen.width, Screen.height), 40f);
            OnResized?.Invoke();
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!_resizing) return;
            _resizing = false;
            Window?.SaveSize();
            OnResized?.Invoke();
        }

        /// <summary>그립 비주얼+배치를 창에 장착 (코드 생성, 우하단 24×24).</summary>
        public static WindowResizeGrip Attach(RectTransform windowRoot, Vector2 minSize,
            DraggableWindow window)
        {
            var go = new GameObject("ResizeGrip", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(windowRoot, false);
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.sizeDelta = new Vector2(24f, 24f);
            rt.anchoredPosition = new Vector2(-4f, 4f);
            var img = go.AddComponent<Image>();
            img.sprite = UiSprites.Circle;
            img.color = new Color(1f, 1f, 1f, 0.18f); // 은은한 그립 표시
            var grip = go.AddComponent<WindowResizeGrip>();
            grip.Target = windowRoot;
            grip.MinSize = minSize;
            grip.Window = window;
            return grip;
        }
    }
}
```

`DraggableWindow.cs` 확장 — Read 후: `SaveSize()`/크기 복원 추가:
- `SaveSize()`: `PlayerPrefs.SetFloat(prefix+"_W"/_H, _rt.sizeDelta)` + Save (prefix 없으면 no-op)
- `RestoreSavedPosition()` 내에서 크기 먼저 복원(`_W/_H` 존재+유효 시 `WindowResizeMath.Clamp` 경유 적용) 후 기존 위치 복원 — 크기가 위치 클램프에 영향 주므로 순서 중요. NaN 가드 기존 패턴 재사용.

- [ ] **Step 4: 테스트 통과 (total=105: +5)** → **Step 5: 커밋** `feat(client): 창 리사이즈 — 그립·클램프 수학·크기 저장`

---

### Task W2: 설정창 셸 개조 — NavRail/ContentArea/BottomBar + 재부모화

**Files:**
- Create: `Assets/Scripts/ProjectLucia/GUI/WideWindowBuilder.cs`
- Modify: `UiRebuildInstaller.cs`, `SettingController.cs`

- [ ] **Step 1: 실코드 확인** — SettingController(tabButtons 리스트 접근성, :499 Find("Ok"), OnTab* 5종), PanelManager(tabs 참조), 현재 Installer의 AttachWindow/크롬 순서. Subject의 잠금·전원 버튼 오브젝트(2차에서 Instruction 숨김·Lock 당김 처리된 상태 — 그 코드도 이번 이동과 조율).

- [ ] **Step 2: WideWindowBuilder.BuildSettings(...) 작성** — 정적 유틸, UiRebuildInstaller에서 호출. 처리 순서:
1. SettingPanel sizeDelta = (920, 580) (DraggableWindow 저장 크기가 있으면 그게 우선 — W1 복원 경로가 나중에 덮으므로 기본값만 세팅)
2. **NavRail 생성**: 좌측 고정 176px(anchor (0,0)-(0,1)), 배경 Surface 약간 어둡게(TitleBar 톤). 카테고리 버튼 5개 코드 생성(라벨: Live2D/그래픽/서버/음성/기타, 높이 40, 선택 상태 = 좌측 3px 액센트 바+밝은 배경 — 선택 갱신은 onClick에서 처리). onClick: `SettingController.OnTabLive2D()` 등 5종 + 선택 비주얼 갱신. `SettingController.tabButtons` 리스트를 새 버튼 5개로 교체(list Clear+Add — 접근 불가면 public 메서드 추가).
3. **ContentArea 생성**: NavRail 오른쪽 stretch(left=176, top=타이틀바 40, bottom=BottomBar 44).
4. **SettingContent 5개 재부모화**: `SetParent(contentArea, false)` + stretch 앵커(offset 12px 패딩) — ScrollRect/VLG 그대로. PanelManager.tabs 참조는 오브젝트 참조라 무변, TabUpdate 그대로 동작.
5. **BottomBar 생성**: 하단 44px stretch. 기존 Ok/Cancel 버튼 재부모화(우측 정렬, Ok 우측 끝), `SettingController.cs:499`의 `Find("Ok")`를 직접 참조 필드로 교체(설치기가 주입하는 public 세터 또는 [SerializeField] 유지+런타임 대입 — Read 후 판단).
6. **Subject 처리**: 잠금(Lock)·전원(Shutdown) 버튼을 NavRail 하단으로 재부모화(가로 배치, 36px). Subject 잔여 비활성. **UiRebuildInstaller의 기존 Subject 경로 코드(2차 HideTraySupersededButtons의 Instruction 숨김·Lock 당김)와 충돌하지 않게 그 코드를 이번 이동 로직으로 대체.**
7. 구 Tab 컨테이너(탭버튼 5개) 비활성.
8. 크롬 타이틀바/그림자/ChromeBg는 stretch라 자동 추종 — 확인만. `WindowResizeGrip.Attach(설정창, (720,450), win)` + OnResized에서 위치 재클램프(DraggableWindow의 클램프 로직 재사용 가능하게 public 메서드 확인).
9. 항목별 try/catch + 미발견 LogWarning (스펙 4절).

- [ ] **Step 3: Installer 오케스트레이션** — 기존 AttachWindow(설정) 직후에 `WideWindowBuilder.BuildSettings(...)` 호출, **RuntimeReskinner.ApplyWindow는 그 뒤에 재호출**(신규 요소 리스킨). 순서: 크롬 Build → BuildSettings → ApplyWindow.

- [ ] **Step 4: 컴파일+테스트(total=105) → 커밋** `feat(client): 설정창 와이드 셸 — 사이드바·콘텐츠 영역·하단 바 (재부모화)`

---

### Task W3: 콘텐츠 카드화 — 섹션 그룹핑

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Layout/SettingSectionMap.cs`
- Modify: `WideWindowBuilder.cs`
- Test: `Assets/Tests/EditMode/Layout/SettingSectionMapTests.cs`

- [ ] **Step 1: SettingSectionMap (TDD)** — 순수 판정: 자식 이름 시퀀스를 받아 섹션 경계 목록을 반환.
```csharp
using System.Collections.Generic;

namespace ProjectLucia.Layout
{
    /// <summary>설정 Content 자식 이름 시퀀스 → 카드 섹션 경계.
    /// 규칙: SubTitleTitle/SubTitle류(이름이 "Title"로 끝나거나 SubTitle 계열)가 새 섹션 시작,
    /// split류는 장식(폐기 대상), 그 외는 현재 섹션의 행. 첫 헤더 전 행들은 무헤더 섹션.</summary>
    public static class SettingSectionMap
    {
        public sealed class Section
        {
            public string HeaderName;              // 헤더 오브젝트 이름 (없으면 null)
            public readonly List<string> Rows = new();
        }

        public static bool IsHeader(string name) =>
            name != null && (name.EndsWith("Title") || name.StartsWith("SubTitle"));

        public static bool IsSplit(string name) =>
            name != null && name.StartsWith("split");

        public static List<Section> Build(IEnumerable<string> childNames)
        {
            var sections = new List<Section>();
            Section current = null;
            foreach (var name in childNames)
            {
                if (IsSplit(name)) continue;
                if (IsHeader(name))
                {
                    current = new Section { HeaderName = name };
                    sections.Add(current);
                    continue;
                }
                if (current == null)
                {
                    current = new Section();
                    sections.Add(current);
                }
                current.Rows.Add(name);
            }
            sections.RemoveAll(s => s.Rows.Count == 0);
            return sections;
        }
    }
}
```
테스트 3건: 헤더→행 그룹핑(Graphic 탭 실명 시퀀스 표본), split 무시, 무헤더 선행 행(Voice 탭 VadToggle이 첫 헤더 전 — 실측) 처리.

- [ ] **Step 2: WideWindowBuilder.CardifyContent(Transform content)** — 각 SettingContent의 Content에 대해:
1. 자식 이름 스냅샷 → `SettingSectionMap.Build`
2. 섹션마다 카드 컨테이너 생성(Image=RoundedControl, Surface 색, VLG(padding 12, spacing 2, ChildControlWidth=1/ForceExpandWidth=1/ControlHeight=0), ContentSizeFitter PreferredSize, LayoutElement 없음) → Content의 VLG 아래 순서대로
3. 헤더가 있으면: 기존 헤더 오브젝트에서 TMP 텍스트 추출 → 카드 첫 자식으로 신규 헤더 라벨(13px, TextSecondary, 높이 28) 생성. 구 헤더 오브젝트 비활성
4. 섹션 행들을 카드 안으로 `SetParent`(순서 유지). split 전부 비활성
5. 카드 간 간격은 Content VLG spacing을 8로 상향
- 통째 이동 예외 목록(FXAA/TAA/DownLoad/Calendar/VoiceList/Status/ForceReset/ServerApply)은 "행"으로 취급되어 카드 안에 통째로 들어감 — 내부는 건드리지 않음 (스펙 3-2).
- CalendarController(달력 팝업, 276px)는 카드에 넣으면 상시 공간 차지 — **UserBirth 행과 같은 카드에 두되 기존 활성 상태 로직(버튼 토글) 그대로**. 확인만.

- [ ] **Step 3: 컴파일+테스트(total=108: +3) → 커밋** `feat(client): 설정 콘텐츠 카드화 — 섹션 그룹핑·구 장식 폐기`

---

### Task W4: 로그창 개조

**Files:**
- Modify: `WideWindowBuilder.cs`(BuildLog 추가), `UiRebuildInstaller.cs`, `LogController.cs`(Rebind)

- [ ] **Step 1: LogController Read** — chatContainer/scrollRect/graphicRaycaster/eventSystem 필드 확인, `public void RebindChatView(Transform chatContainer, ScrollRect scrollRect)` 추가(나머지 2개는 무변이면 생략 — 확인). AllDelete 진입점(`AlertDisplay(true)`) 확인.

- [ ] **Step 2: WideWindowBuilder.BuildLog(...)** —
1. LOGPanel sizeDelta (820, 560)
2. ToolBar 생성(타이틀바 아래 40px stretch): "전체 삭제" 버튼(코드 생성, Danger 톤 보더) onClick→`AlertDisplay(true)`
3. ChatScroll 생성: ScrollRect+Viewport(Mask)+Content(VLG spacing 6+CSF) — 툴바 아래 stretch(패딩 12). 수직 스크롤바(코드 생성, Accent 핸들)
4. `logController.RebindChatView(newContent, newScrollRect)` — 기존 로그 행이 이미 있으면(런타임 생성분) 기존 chatContainer의 자식들을 새 Content로 이송
5. 구 LogPanel 스크롤뷰·Exit·AllDelete(Subject) 비활성
6. 팝업 3종 CenterPanel 정렬(기존 유틸)
7. LogData 행 폭: 새 Content 폭에서 기존 388 고정이면 VLG ChildControlWidth=1 + LogData 쪽 LayoutElement 확인 — 늘어나지 않으면 행 생성 후처리 없이 **Content에 좌우 패딩으로 중앙 정렬** 폴백(폭 강제는 LogData 내부 앵커 확인 후 판단, 보고 명시)
8. WindowResizeGrip.Attach(로그창, (560,400), win)

- [ ] **Step 3: Installer 배선** — AttachWindow(로그) 직후 BuildLog → ApplyWindow 재호출. 컴파일+테스트(total=108) → 커밋 `feat(client): 로그창 와이드 개조 — 툴바·신규 채팅 스크롤·리사이즈`

---

### Task W5: 통합 검증 + 마무리

- [x] **Step 1: 경로 의존 6줄 전수 재확인** — grep으로 Find("Ok")/Subject 경로 잔존 0 확인 (잔존은 주석 2건·폴백 삼항 2건뿐, 실호출 0), 2차 HideTraySupersededButtons와의 조율 결과 확인
- [x] **Step 2: 전체 테스트** total=112, failed=1(기지 `OrtUnityEnvTest`)만, `error CS` 0건 (2026-08-10 실측)
- [ ] **Step 3: 실빌드 스모크 체크리스트** (사용자와 함께)
1. 설정창: 920×580 와이드 + 사이드바 5 카테고리 전환 + 카드 그룹 표시
2. 52개 설정 행 전 컨트롤 조작·저장·복원 (특히 드롭다운 17·토글 12·슬라이더 12 표본 각 3개 이상)
3. 확인/취소 버튼 동작 (BottomBar)
4. 리사이즈: 그립 드래그, 최소 720×450 클램프, 재시작 후 크기·위치 복원
5. NavRail 하단 잠금·전원 버튼 동작 (전원 메뉴 팝업 중앙)
6. Dimmers 팝업 전종(비밀번호/가이드/About/전원) 정상 표시
7. 로그창: 와이드 리스트, 전체 삭제 툴바, 우클릭 메뉴, 리사이즈
8. Voice 탭 스크롤 + 다운로드 블록 동작
9. 달력(생년월일) 팝업 동작
10. GPU 동적 리스트 표시 (서버 연결 상태에서)
11. 로그창 휠 스크롤 체감 (감도 10 정합 확인)
12. 스위치 몸통 클릭·Ok/Cancel 라벨(110×32 축소) 잘림 여부 (W2 이월)
13. NavFooter 잠금·전원 아이콘 36px 표시 품질 (W2 이월)
14. STT 설정 카드의 GPU 이름·상태·VRAM 라이브 갱신 표시 (W3 라이브 헤더 보존 실증)
15. Whisper/VAD 다운로드 블록·달력·음성 리스트 카드 내 동작 (통째 이동 검증)
16. 트레이 경유 가이드/About/비밀번호 열기 — 딤이 창 전체를 덮고(최소 720×450 리사이즈 상태 포함) 모달 중 BottomBar/NavRail 클릭 차단
17. 기타 탭 IconFade 행: 라벨 "입력창 표시" + 2옵션 유지 (카드화 이후 정상)
18. 잠금(LockPanel) 중 NavRail 탭 잠금(Voice 예외) — LockOfPanel이 새 버튼에 적용
19. 리사이즈 직후 클릭스루 경계 추종 + 그립 드래그 중 빠른 마우스 이탈 유지
20. 해상도 축소 후 재시작(예: 1280×720) — 저장 크기 클램프 복원
21. 카드/스크롤 경계 근처 행의 드롭다운 펼침 리스트 표시
22. 설정↔로그 상호 전환(로그 열기 시 설정 자동 취소) 회귀 확인
- [ ] **Step 4: 커밋** (잔여 수정 있으면) + 최종 보고

## 계획 자체 검토 노트

- 스펙 커버리지: 요구1=W2·W3, 요구2=W1(+W2/W4 장착), 요구3=W4, 요구4=W2·W3(구 장식 비활성)·신규 요소 코드 생성, 요구5=전 태스크 런타임, 요구6=RuntimeReskinner 재호출.
- 리스크(스펙 7절): 행 내부 앵커 폭 신축 — W5 스모크에서 판정, 필요 시 행별 후처리 후속.
- 의도적 제외: Voice 탭 콘텐츠 압축(DownLoad 접기), 행 부제(Win11식 설명문) — 후속 폴리시.
