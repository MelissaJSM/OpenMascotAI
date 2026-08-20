# Lucia UI 4차 공사 구현 계획 — 실빌드 피드백 반영

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 실빌드 사진 피드백 10건(R1~R10, 스펙 `docs/superpowers/specs/2026-08-11-lucia-ui-phase4-feedback-design.md`) 반영 — 팝업 독립화·다크 리뉴얼, 로그 말풍선 코드 생성(카톡풍), 컨텍스트 메뉴, 위성 출렁임 제거, 상태등 가로 도킹, 설정창 다듬기, 잠금 리뉴얼, 가이드 인앱 뷰어.

**Architecture:** 1~3차 관례 그대로(런타임 개조·씬 무수정·순수 계산 Layout 어셈블리 TDD·컨트롤 재부모화로 배선 보존).

---

## 실행 환경 주의사항 (1~3차와 동일 — 요약)

- git timeout 300000·상대 경로·Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>
- Unity 배치 `Start-Process -Wait`, 테스트 전 낡은 XML 삭제, 합격 = failed 1(기지 `OrtUnityEnvTest`)만. 현재 total=112.
- 기존 파일 Read 후 수정. 신규 UI는 UiTheme/UiSprites + W2 FindReferenceFont 폰트 패턴.
- 실측 확정: Player.log에 `[WideWindow] 'AllDelete' 미발견`(이름 불일치로 잔존 버그), Dimmers 팝업 9종 = AlartDimmer Variant 계열(3차에서 풀스트레치됨), LogData 프리팹은 내부 절대 배치(3차 W4 실측).

## 파일 구조

```
Assets/Scripts/ProjectLucia/Layout/
  BoundsStabilizer.cs      데드밴드+지수 평활 (R8, TDD)
  StatusDockMath.cs        가로 모드 추가 (R9, TDD)
Assets/Scripts/ProjectLucia/GUI/
  DarkDialog.cs            팝업 다크 카드 재구성 유틸 (R1/R10)
  ContextMenu.cs           커서 위치 다크 컨텍스트 메뉴 (R3)
  ChatRowBuilder.cs        카톡풍 다크 채팅 행 코드 생성 (R5)
  GuideViewer.cs           인앱 가이드 스크롤 문서 (R2)
수정: WideWindowBuilder.cs(R4/R6), UiRebuildInstaller.cs(오케스트레이션·트레이 초기화 항목·NavFooter 제거),
      CharacterScreenBoundsProvider.cs(R8 적용), StatusDock.cs(R9), LogController.cs(R5 행 생성 교체·R3 배선),
      TrayMenuModel.cs+테스트(초기화 항목), InstructionController.cs(R2 배선 — Read 후)
Assets/Tests/EditMode/Layout/: BoundsStabilizerTests.cs, StatusDockMathTests.cs(가로 3건 추가), TrayMenuModelTests.cs(항목 갱신)
```

---

### Task F1: 로그 잔존 버그 + 설정창 다듬기 (R4+R6)

**Files:** Modify `WideWindowBuilder.cs`, `UiRebuildInstaller.cs`

- [ ] 1. **R4 잔존 자식 비활성(화이트리스트)**: BuildLog의 이름 기반 DeactivateChild("AllDelete" 등)를 화이트리스트 방식으로 교체 — LOGPanel 직계 중 {ChromeShadow, ChromeBg, ChromeTitleBar, ToolBar, ChatScroll, ResizeGrip, AllDeleteAlert, RightClickAlert, FeedbackAlert} 밖의 자식 전부 비활성 + 비활성 목록 Debug.Log(진단용). 설정창(BuildSettings)에도 동일 원리 적용 여부 검토 — 설정창은 재부모화 구조라 잔존이 없어야 정상, 검증 로그만.
- [ ] 2. **R6-1 스크롤바 침범**: SettingContent 5개의 구 Scrollbar(자식 "Scrollbar Vertical")를 재앵커 — 콘텐츠 영역 내부(top 0, bottom 0 기준 재설정)로. BuildLog 신규 스크롤바도 동일 확인.
- [ ] 3. **R6-2 행 내부 재배치**: `ReflowRow(RectTransform row)` 유틸 — 행 직계에서 라벨(TMP_Text 1번째)을 좌측 anchor(0,0.5)/x=16, 컨트롤(TMP_Dropdown/Toggle 루트/Scrollbar/TMP_InputField+버튼)을 우측 anchor(1,0.5)/우측단 x=-16 정렬. CardifyContent의 행 재부모화 직후 행마다 호출. 대상은 행 프리팹 4종 구조(DropDown/Toggle/SideBar/SettingInput — 3차 조사 표 참조)만, 통째 컨테이너(FXAA/TAA/DownLoad/Calendar/VoiceList/Status/ForceReset/ServerApply)와 라이브 헤더는 스킵(이름 목록 재사용). SideBar 행은 [라벨][슬라이더(신축)][수치] 3요소 — 슬라이더를 중간 신축(라벨 우측~수치 좌측)으로.
- [ ] 4. **R6-3 NavFooter 제거**: NavFooter 생성 블록을 트레이 폴백 조건으로 이동 — Install 말미 폴백 블록에서만 표시(기본 비활성 생성 후 폴백 시 활성, 또는 폴백 블록에서 생성 — 구조 판단). 트레이 정상 시 사이드바 하단 비움.
- [ ] 5. **R6-4 확인/취소 정렬**: DockBottomButton의 y를 바 세로 중앙(anchoredPosition.y = 0, anchor(1,0.5) pivot(1,0.5))으로 재설정.
- [ ] 6. 컴파일+테스트(total=112, failed=1 기지) → 커밋 `fix(client): 로그 잔존 화이트리스트 비활성 + 설정창 다듬기 4건`

### Task F2: 출렁임 제거 + 상태등 가로 + 이모티콘 (R8+R9+R7)

**Files:** Create `BoundsStabilizer.cs`(+테스트), Modify `StatusDockMath.cs`(+테스트 3건), `CharacterScreenBoundsProvider.cs`, `StatusDock.cs`, `UiRebuildInstaller.cs`

- [ ] 1. **R8 BoundsStabilizer (TDD)** — 순수 클래스:
```csharp
using UnityEngine;

namespace ProjectLucia.Layout
{
    /// <summary>위성 UI용 캐릭터 스크린 Rect 안정화 — idle 모션의 미세 진동을 흡수.
    /// 중심 이동 CenterDeadband px·크기 변화 SizeDeadband px 미만은 무시(이전 값 유지),
    /// 초과분은 지수 평활(SmoothFactor)로 수렴. 큰 이동(드래그)은 즉시 큰 폭으로 따라감.</summary>
    public sealed class BoundsStabilizer
    {
        public const float CenterDeadband = 4f;
        public const float SizeDeadband = 6f;
        public const float SmoothFactor = 0.35f;

        Rect _current;
        bool _has;

        public Rect Apply(Rect raw)
        {
            if (!_has) { _current = raw; _has = true; return _current; }
            var curC = _current.center; var rawC = raw.center;
            var curS = _current.size;   var rawS = raw.size;
            bool moveBig = Vector2.Distance(curC, rawC) >= CenterDeadband;
            bool sizeBig = Mathf.Abs(rawS.x - curS.x) >= SizeDeadband
                        || Mathf.Abs(rawS.y - curS.y) >= SizeDeadband;
            if (!moveBig && !sizeBig) return _current;
            var c = Vector2.Lerp(curC, rawC, SmoothFactor);
            var s = Vector2.Lerp(curS, rawS, SmoothFactor);
            _current = new Rect(c - s * 0.5f, s);
            return _current;
        }

        public void Reset() { _has = false; }
    }
}
```
테스트 4건: 최초 즉시 채택 / 데드밴드 내 진동 무시(연속 3회 미세 입력 후 동일 출력) / 큰 이동은 SmoothFactor 비율로 접근(수 회 반복 시 수렴) / Reset 후 재채택.
- [ ] 2. **R8 적용** — CharacterScreenBoundsProvider.Recalculate의 ScreenRect 산출 마지막에 `_stabilizer.Apply(...)` (Bind 시 Reset). 드래그 중 즉시 추종 확인: 데드밴드 4px는 드래그 임계값과 동일 스케일이라 드래그 시작 즉시 통과 — 스무딩 0.35로 몇 프레임 내 수렴(체감 부드러움, 지연 아님). 주석 명시.
- [ ] 3. **R9 StatusDockMath 가로 모드** — 오버로드 `SolveHorizontal(count, cell, screen, left, margin, spacing)`: y = margin(작업표시줄 위 8~12px), 우측 도킹은 x가 `screen.x - margin - cell.x`에서 왼쪽으로, 좌측 도킹은 margin에서 오른쪽으로. 테스트 3건(우측 나열 방향/좌측/0개). StatusDock.Apply가 가로 모드 사용(세로 코드는 제거 — 유일 소비자).
- [ ] 4. **R7 이모티콘 투명화** — 설치기의 ApplyPanelLight(emotion) 호출 제거 + ThinkPanel 루트 Image `enabled = false`(레이캐스트도 함께 꺼짐 — 클릭스루 등록은 rect 기준이라 등록 해제, 이모지 위 클릭은 캐릭터/데스크톱 판정에 맡김 — 등록 목록에서 emotion 제외). 이모지 자식 이미지(emotion_* 스프라이트)는 그대로.
- [ ] 5. 컴파일+테스트(total=119: BoundsStabilizer 4+StatusDock 3, failed=1 기지) → 커밋 `feat(client): 위성 바운드 안정화·상태등 가로 도킹·이모티콘 투명화`

### Task F3: 팝업 독립화 + 잠금 리뉴얼 + 트레이 초기화 (R1+R10)

**Files:** Create `DarkDialog.cs`, Modify `UiRebuildInstaller.cs`, `TrayMenuModel.cs`(+테스트), `WideWindowBuilder.cs`(필요 시)

- [ ] 1. **Dimmers 독립화** — Install에서 Dimmers 컨테이너를 SettingPanel → TotalCanvas 직계로 재부모화(풀스크린 스트레치, Dimmers 직계 팝업들은 3차에서 이미 풀스트레치). 트레이 델리게이트에서 `ensureSettings()` 제거(가이드/About/비밀번호/전원 — 팝업 단독 표시). 클릭스루: Dimmers 팝업 rect를 개별 Register(활성 시 창 전체 스트레치라 표시 중 전 화면 클릭 가능 — 모달 정합).
   주의: UiRebuildInstaller의 기존 Dimmers 경로 참조들(HideTraySupersededButtons/CompactAlertButtons — SettingPanel 기준 Find)을 재부모화 **이후** 경로로 조정하거나 재부모화 **전에** 실행되도록 순서 배치 (실코드 순서 확인 후 결정, 보고 명시).
- [ ] 2. **DarkDialog.Restyle(popupRoot, title)** — 팝업 공통 다크 재구성: 구 Alert 배경·Head 스킨 폐기(비활성/스프라이트 교체), 다크 카드(RoundedWindow+Background+그림자) + 타이틀 라벨 + ✕(WindowChrome 닫기 버튼 패턴 — Danger 호버). 기존 버튼/입력필드는 재부모화·재정렬(세로 스택 VLG, 3차 카드 패턴). Dimmers 팝업 9종 + LockPasswordChange + 로그 팝업 3종에 적용.
- [ ] 3. **R10 잠금 화면** — LockPanel: 풀스크린 검정 70% 딤 + 중앙 다크 카드(타이틀 "잠금"+안내문+입력+확인 — 기존 컨트롤 재부모화). CenterPanel 유지. 잠금 딤이 최상단(캐릭터 겹침 정리 — Canvas 내 sibling 최후단 확인).
- [ ] 4. **트레이 "설정 초기화" 항목** — TrayMenuModel에 Action 추가(비밀번호 관리 아래), 델리게이트는 기존 전원 메뉴의 Reset 경로(AlartDimmerReset 확인 팝업 표시 — Read로 확인) 재사용. 테스트 순서 갱신.
- [ ] 5. 컴파일+테스트(total 유지+트레이 테스트 갱신, failed=1 기지) → 커밋 `feat(client): 팝업 독립화·다크 다이얼로그·잠금 리뉴얼·트레이 초기화 항목`

### Task F4: 채팅 행 코드 생성 + 컨텍스트 메뉴 (R5+R3)

**Files:** Create `ChatRowBuilder.cs`, `ContextMenu.cs`, Modify `LogController.cs`

- [ ] 1. **LogController 행 생성 경로 Read** — LogData Instantiate 지점(CreatePrefabsRoutine 부근)·데이터 채움 필드·LogID 부착·프로필 스프라이트 출처 확인.
- [ ] 2. **ChatRowBuilder** — 코드 생성 행: 어시스턴트(좌측 프로필 32px+이름 12px TextSecondary+Surface 라운드 버블+시간 10px 외측), 사용자(우측 Accent 톤 버블+시간). 버블 최대 폭 = 부모 폭 70%(LayoutElement preferredWidth 동적), 텍스트 CSF 세로 확장. LogID 부착 + LogController가 쓰는 식별/삭제 인터페이스 유지. 행 루트는 VLG 소비 가능(폭 신축).
- [ ] 3. **LogController 교체** — Instantiate(LogData) → ChatRowBuilder 호출로. 삭제/전체삭제/우클릭 히트 경로 회귀 없음 확인(LogID 기준 로직 유지). 구 LogData 프리팹은 참조만 잃음(파일 삭제 안 함).
- [ ] 4. **ContextMenu** — 정적 Show(screenPos, items[]): 다크 카드(RoundedControl+Surface), 항목(호버 하이라이트, 라벨+실행), 화면 경계 클램프(WindowResizeMath.Clamp 응용 또는 자체), 바깥 클릭/ESC 닫힘(풀스크린 투명 캐처). LogController 우클릭 경로에서 구 rightClickAlert 표시 대신 ContextMenu.Show(삭제/피드백/위치 초기화 — 기존 델리게이트 재사용). 구 RightClickAlert는 잔존 비활성(피드백 입력 팝업 FeedbackAlert는 유지 — DarkDialog 적용분).
- [ ] 5. 컴파일+테스트(failed=1 기지) → 커밋 `feat(client): 카톡풍 다크 채팅 행 + 커서 컨텍스트 메뉴`

### Task F5: 가이드 인앱 뷰어 + 통합 검증 (R2)

**Files:** Create `GuideViewer.cs`, Modify `UiRebuildInstaller.cs`/`InstructionController.cs`(Read 후), 계획서 스모크 갱신

- [x] 1. **가이드 콘텐츠 확인** — InstructionController의 설명서 버튼이 여는 URL/텍스트 확인. 인앱 뷰어 콘텐츠는 정적 문자열 테이블(섹션별: 시작하기/캐릭터 조작(드래그·휠 줌·터치)/트레이 메뉴/설정 개요/문제 해결) — 기존 문서가 있으면 요약 이식, 없으면 현 기능 기준 신규 작성(한국어).
  - 확정: 설명서 버튼 = 씬 `Dimmers/InstructionDimmer/Alert/Guide`(라벨 "설명서"), 퍼시스턴트 onClick → `InstructionController.OnInstructionWebSite` (URL `https://melissa-industry.gitbook.io/projectlucia_client`). 웹 문서는 구세대 UI 기준이라 이식하지 않고 현 기능 기준 신규 작성 — 섹션 6종: 시작하기/캐릭터 조작(드래그·Ctrl+휠 줌·터치·우클릭)/시스템 트레이 메뉴/설정 창 개요(카테고리 5종)/로그 창/문제 해결(서버 연결·트레이 아이콘).
- [x] 2. **GuideViewer** — 다크 카드 560×480 중앙 + ScrollRect + TMP 본문(섹션 헤더 Accent), ✕ 닫기, 딤. 가이드 팝업의 설명서 버튼 onClick을 뷰어 표시로 교체(웹 이동 제거 — 기존 URL은 뷰어 하단 "웹 문서 열기" 보조 버튼으로 유지).
  - 구현: `GuideViewer.cs` 신규(정적 Show/Hide, 중복 Show 가드, ContextMenu 수명 모델). 배선은 InstallIndependentPopups에서 onClick 이벤트 인스턴스째 교체(T14 ButtonClickedEvent 패턴 — 씬 퍼시스턴트 리스너 분리). 웹 버튼은 openWeb 델리게이트 null이면 생략.
- [x] 3. **통합 검증** — 전체 테스트(failed=1 기지), 경로 의존 grep 잔존 0, 씬 무수정 확인.
- [x] 4. **스모크 체크리스트(사진 재현 10항목)** — 계획서에 기록: ①~⑩ = 사진 0~10 시나리오 각각 "수정 후 기대 상태" 확인 (팝업 독립+다크/가이드 인앱/컨텍스트 메뉴/로그 잔존 제거+카톡풍/설정 행 정렬+스크롤바/이모티콘 투명/출렁임 없음/상태등 가로/잠금 중앙 다크). → 아래 "4차 스모크 체크리스트" 절.
- [x] 5. 커밋 `feat(client): 가이드 인앱 뷰어 — 웹 이동 대체` + 최종 보고

#### 4차 스모크 체크리스트 (실앱 수동 확인 — 사진 0~10 재현 시나리오)

각 항목: 사진의 문제 상황을 재현하는 조작 → **수정 후 기대 상태** 확인.

- [ ] ① **팝업 독립 (R1)** — 트레이 > 비밀번호 관리(또는 가이드/설정 초기화): 설정 창 없이 다크 팝업(민무늬 딤 55% + 다크 카드 + 타이틀 + ✕)만 단독 표시, ✕는 팝업만 닫음(설정 창 영향 없음).
- [ ] ② **가이드 인앱 (R2)** — 트레이 > 가이드 > 설명서: 브라우저가 열리지 않고 인앱 뷰어(다크 카드 560×480, 섹션 6종 스크롤, 슬림 스크롤바) 표시. 하단 "웹 문서 열기"로만 브라우저 이동. ✕로 닫으면 가이드 팝업으로 복귀. 설명서 연타 시 뷰어 1개만.
- [ ] ③ **컨텍스트 메뉴 (R3)** — 로그 행 우클릭: 화면 중앙 구 팝업 대신 커서 위치 다크 메뉴(삭제/피드백/위치 초기화). 바깥 클릭/ESC/재우클릭으로 닫힘, 화면 가장자리에서 잘리지 않음.
- [ ] ④ **로그 잔존 제거 (R4)** — 로그 창: 구 UI 잔존물(구 전체 삭제 버튼 등 화이트리스트 밖 자식) 없음, 툴바+채팅 스크롤만.
- [ ] ⑤ **카톡풍 채팅 행 (R5)** — 대화 후 로그 창: 어시스턴트 = 좌측 프로필+이름+Surface 버블, 사용자 = 우측 Accent 버블, 시간은 버블 외측. 버블 폭 최대 70%.
- [ ] ⑥ **설정 행 정렬 (R6)** — 설정 창 각 카테고리: 라벨 좌/컨트롤 우 정렬, 스크롤바가 콘텐츠 영역 내부, 사이드바 하단 빈 상태(NavFooter 없음 — 트레이 정상 시), 확인/취소 하단 바 세로 중앙.
- [ ] ⑦ **이모티콘 투명 (R7)** — 이모티콘 표시 시 사각 배경 없이 이모지만 표시.
- [ ] ⑧ **출렁임 없음 (R8)** — idle 상태에서 말풍선/입력창이 미세하게 떨리지 않음. 캐릭터 드래그 시에는 즉시 부드럽게 추종.
- [ ] ⑨ **상태등 가로 (R9)** — 상태등이 화면 하단 코너에 가로 나열. 트레이 > "상태등 왼쪽에 표시" 토글로 좌/우 전환, 재시작 후 유지.
- [ ] ⑩ **잠금 리뉴얼 (R10)** — 잠금 실행: 풀스크린 검정 70% 딤 + 중앙 다크 카드(타이틀 "잠금"), 캐릭터/팝업 위 최상단. 비밀번호로만 해제, 잠금 중 트레이는 종료/재시작/도킹 외 차단.

시리즈 이월 실앱 확인 항목 (1~3차+F3/F4 미결):

- [ ] VLG 생존 팝업 4종(AlartDimmer 확인 팝업·로그 팝업 등) 시각 확인 — Head 재앵커/그림자/✕가 레이아웃에 밀리지 않는지.
- [ ] 설정 토글 스위치 몸통 클릭으로 켬·끔 동작.
- [ ] 이모지 위 클릭이 캐릭터 히트/데스크톱으로 통과(데드존 없음).
- [ ] 컨텍스트 메뉴가 첫 우클릭에 바로 표시(같은 프레임 닫힘 회귀 없음).
- [ ] 채팅 행 긴 텍스트 줄바꿈 + 로그 창 리사이즈 시 버블 폭 재계산.

## 계획 자체 검토 노트

- 스펙 R1~R10 ↔ F1~F5 전량 매핑(R1·R10=F3, R2=F5, R3·R5=F4, R4·R6=F1, R7·R8·R9=F2).
- 리스크: R5는 LogController 내부 재배선이라 회귀 면밀 리뷰 필요(우클릭/삭제/스크롤). R1 재부모화는 기존 Dimmers 경로 코드와 순서 조율 필수(F3-1 주의 명시).
- 의도적 제외: TalkingPanel(위성 말풍선) 리디자인, FXAA/TAA 내부 재배치, 폰트 교체.
