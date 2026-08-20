# 캐릭터 우클릭 컨텍스트 메뉴 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 데스크톱 마스코트 위에서 우클릭하면 트레이 아이콘과 동일한 메뉴가 커서 위치에 뜬다.

**Architecture:** 항목 정의는 기존 `TrayMenuModel` 하나만 쓴다. 순수 로직(항목 변환·열기 판정)은 테스트 가능한 `ProjectLucia.Layout` 어셈블리에 두고, 렌더링은 기존 인게임 다크 메뉴 `ContextMenu`를 확장해 재사용한다. 입력 감지는 `CharacterDragController` 옆의 얇은 신규 컨트롤러가 맡되 *언제* 열지만 판단하고 *무엇을* 그릴지는 설치기가 주입한 콜백이 정한다.

**Tech Stack:** Unity 6000.3.5f2, C#, TextMeshPro, NUnit(EditMode), Legacy Input(투명 윈도우 호환)

**스펙:** `docs/superpowers/specs/2026-08-19-character-context-menu-design.md`

---

## 시작 전 알아둘 것

**git 커밋 불가 상태.** `OpenMascotte`는 아직 `git init`이 안 됐고, 상위 git 루트가 홈 디렉터리
(`C:/Users/USERNAME`)로 잡혀 무관한 프로젝트의 리포다. 각 태스크의 커밋 단계는
`git init` 전까지 **건너뛴다**. 대신 각 태스크 끝에서 컴파일과 테스트를 통과시킨 뒤 다음으로 넘어간다.

**테스트 실행 방법.** 이 프로젝트는 Unity EditMode 테스트를 배치 모드로 돌린다:

```bash
"C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -nographics \
  -projectPath "C:/Users/USERNAME/Documents/GitHub/OpenMascotte/ProjectLucia" \
  -runTests -testPlatform EditMode -testFilter "ProjectLucia.Layout.Tests" \
  -testResults "Logs/test-results.xml" -logFile "Logs/test.log"
```

**`-quit`를 넣지 마라.** Task 1 실측: 컴파일이 성공하면 Unity가 테스트 러너보다 먼저 종료해
로그에 `Batchmode quit successfully invoked`만 남고 `test-results.xml`이 생성되지 않는다.
`-runTests`가 완료 시 스스로 종료하므로 `-quit`는 불필요하고 해롭다.
컴파일이 실패할 때는 어차피 즉시 중단되므로 이 함정은 **통과할 때만** 드러난다.

결과는 `Logs/test-results.xml` 루트 요소의 `failed="0"`으로 확인한다. 한 번 실행에 2분 안팎 걸린다.
`Logs/`는 `.gitignore`에 있어 산출물이 리포를 더럽히지 않는다.

**테스트 명명 관례.** `Assets/Tests/EditMode/Layout/`의 기존 파일 14개가 예외 없이
**영어 PascalCase** 메서드명(`Build_MatchesSpecOrderAndKinds` 등)을 쓴다.
이 프로젝트는 "주석·Assert 메시지는 한국어, 식별자는 영어"다. 새 테스트도 그대로 따른다.

**파일 구조**

| 파일 | 책임 |
|---|---|
| `Assets/Scripts/ProjectLucia/Layout/ContextMenuModel.cs` (신규) | 중립 메뉴 항목 표현 + 트레이 항목 변환 |
| `Assets/Scripts/ProjectLucia/Layout/CharacterMenuGate.cs` (신규) | 우클릭으로 메뉴를 열지 판정하는 순수 함수 |
| `Assets/Scripts/ProjectLucia/GUI/ContextMenu.cs` (수정) | 구분선·체크 표시 렌더링 추가 |
| `Assets/Scripts/ProjectLucia/Live2D/CharacterContextMenuController.cs` (신규) | 우클릭 입력 감지 → 콜백 호출 |
| `Assets/Scripts/ProjectLucia/GUI/UiRuntimeBootstrap.cs` (수정) | `TrayMenuActions` 공유 + 컨트롤러 설치·배선 |
| `Assets/Tests/EditMode/Layout/ContextMenuModelTests.cs` (신규) | 변환·지연 평가 테스트 |
| `Assets/Tests/EditMode/Layout/CharacterMenuGateTests.cs` (신규) | 열기 판정 진리표 테스트 |

---

## Task 1: 중립 메뉴 항목 + 트레이 변환

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Layout/ContextMenuModel.cs`
- Test: `Assets/Tests/EditMode/Layout/ContextMenuModelTests.cs`

`ContextMenu`가 트레이 개념(`TrayMenuItem`)에 묶이면 채팅 로그 용도와 엉킨다. 중립 표현을 하나 두고
변환을 별도 함수로 분리한다. 변환은 순수 함수라 Unity 없이 테스트된다.

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Layout/ContextMenuModelTests.cs`:

```csharp
using System.Collections.Generic;
using NUnit.Framework;

namespace ProjectLucia.Layout.Tests
{
    public class ContextMenuModelTests
    {
        static TrayMenuItem Action(string label, System.Action run) => new TrayMenuItem
        {
            Kind = TrayItemKind.Action, CommandId = 1, Label = label, Execute = run,
        };

        static TrayMenuItem Toggle(string label, System.Func<bool> chk) => new TrayMenuItem
        {
            Kind = TrayItemKind.Toggle, CommandId = 2, Label = label,
            Execute = () => { }, IsChecked = chk,
        };

        static TrayMenuItem Separator() => new TrayMenuItem { Kind = TrayItemKind.Separator };

        [Test]
        public void Separator_HasNoLabel()
        {
            var result = ContextMenuModel.FromTray(new List<TrayMenuItem> { Separator() });

            Assert.AreEqual(1, result.Length);
            Assert.IsTrue(result[0].IsSeparator);
            Assert.IsNull(result[0].Label);
        }

        [Test]
        public void Action_HasNoCheckColumn()
        {
            var result = ContextMenuModel.FromTray(new List<TrayMenuItem> { Action("설정", () => { }) });

            Assert.AreEqual("설정", result[0].Label);
            Assert.IsNull(result[0].Checked, "액션 항목에 체크 열이 생기면 라벨 정렬이 어긋난다");
            Assert.IsNotNull(result[0].Run);
        }

        [Test]
        public void Toggle_CopiesCurrentStateToChecked()
        {
            var result = ContextMenuModel.FromTray(new List<TrayMenuItem>
            {
                Toggle("마이크", () => true),
                Toggle("리얼톡", () => false),
            });

            Assert.AreEqual(true, result[0].Checked);
            Assert.AreEqual(false, result[1].Checked);
        }

        [Test]
        public void Checked_IsEvaluatedAtConversionTime()
        {
            // 목록을 캐시하면 체크 표시가 첫 값으로 굳는다 — 메뉴를 열 때마다 다시 만들어야 한다.
            bool on = false;
            var items = new List<TrayMenuItem> { Toggle("마이크", () => on) };

            Assert.AreEqual(false, ContextMenuModel.FromTray(items)[0].Checked);

            on = true;

            Assert.AreEqual(true, ContextMenuModel.FromTray(items)[0].Checked);
        }

        [Test]
        public void ItemWithoutExecute_HasNullRun()
        {
            var result = ContextMenuModel.FromTray(new List<TrayMenuItem> { Action("불가", null) });

            Assert.IsNull(result[0].Run);
            Assert.IsFalse(result[0].IsSeparator, "라벨이 있으면 구분선이 아니다");
        }

        [Test]
        public void NullInput_ReturnsEmptyArray()
        {
            Assert.AreEqual(0, ContextMenuModel.FromTray(null).Length);
        }
    }
}
```

- [ ] **Step 2: 테스트를 돌려 실패 확인**

위 "테스트 실행 방법"의 명령을 `-testFilter "ProjectLucia.Layout.Tests.ContextMenuModelTests"`로 실행.

Expected: 컴파일 실패 — `ContextMenuModel` 형식을 찾을 수 없음 (`error CS0103` 또는 `CS0246`).

- [ ] **Step 3: 최소 구현 작성**

`Assets/Scripts/ProjectLucia/Layout/ContextMenuModel.cs`:

```csharp
using System;
using System.Collections.Generic;

namespace ProjectLucia.Layout
{
    /// <summary>
    /// 컨텍스트 메뉴 한 줄. 호출처(트레이·채팅 로그)와 무관한 중립 표현이다.
    /// Label이 null이면 구분선, Run이 null이면 비활성(회색), Checked가 null이면 체크 열이 없다.
    /// </summary>
    public readonly struct ContextMenuItem
    {
        public readonly string Label;
        public readonly Action Run;
        public readonly bool? Checked;

        public ContextMenuItem(string label, Action run, bool? isChecked = null)
        {
            Label = label;
            Run = run;
            Checked = isChecked;
        }

        public bool IsSeparator => Label == null;

        public static ContextMenuItem Separator => new ContextMenuItem(null, null);
    }

    /// <summary>트레이 메뉴 항목 → 컨텍스트 메뉴 항목 변환.</summary>
    public static class ContextMenuModel
    {
        /// <summary>
        /// 토글의 체크 상태는 <b>이 호출 시점에</b> 평가한다. 결과를 캐시하지 말고
        /// 메뉴를 열 때마다 다시 만들어야 체크 표시가 현재 상태를 따른다.
        /// </summary>
        public static ContextMenuItem[] FromTray(IReadOnlyList<TrayMenuItem> items)
        {
            if (items == null) return Array.Empty<ContextMenuItem>();

            var result = new ContextMenuItem[items.Count];
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (it.Kind == TrayItemKind.Separator)
                {
                    result[i] = ContextMenuItem.Separator;
                    continue;
                }

                bool? isChecked = it.Kind == TrayItemKind.Toggle && it.IsChecked != null
                    ? it.IsChecked()
                    : (bool?)null;
                result[i] = new ContextMenuItem(it.Label, it.Execute, isChecked);
            }
            return result;
        }
    }
}
```

- [ ] **Step 4: 테스트를 돌려 통과 확인**

Expected: `ContextMenuModelTests` 6건 전부 통과, `failed="0"`.

- [ ] **Step 5: 커밋** — `git init` 전까지 건너뛴다.

---

## Task 2: 열기 판정 게이트

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Layout/CharacterMenuGate.cs`
- Test: `Assets/Tests/EditMode/Layout/CharacterMenuGateTests.cs`

우클릭을 받을지 말지는 조건이 네 개 겹친다. Unity 입력에 묶어두면 검증이 수동 스모크뿐이라
순수 함수로 떼어낸다.

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Layout/CharacterMenuGateTests.cs`:

```csharp
using NUnit.Framework;

namespace ProjectLucia.Layout.Tests
{
    public class CharacterMenuGateTests
    {
        [Test]
        public void OnCharacterWithNoBlockers_Opens()
        {
            Assert.IsTrue(CharacterMenuGate.ShouldOpen(
                overUi: false, onCharacter: true, pressing: false, menuOpen: false));
        }

        [Test]
        public void OverUi_DoesNotOpen()
        {
            // 설정창·팝업 위 우클릭이 캐릭터 메뉴를 띄우면 안 된다.
            Assert.IsFalse(CharacterMenuGate.ShouldOpen(
                overUi: true, onCharacter: true, pressing: false, menuOpen: false));
        }

        [Test]
        public void OffCharacter_DoesNotOpen()
        {
            // 실루엣 밖이면 바탕화면 우클릭이 그대로 통과해야 한다.
            Assert.IsFalse(CharacterMenuGate.ShouldOpen(
                overUi: false, onCharacter: false, pressing: false, menuOpen: false));
        }

        [Test]
        public void WhilePressing_DoesNotOpen()
        {
            Assert.IsFalse(CharacterMenuGate.ShouldOpen(
                overUi: false, onCharacter: true, pressing: true, menuOpen: false));
        }

        [Test]
        public void WhenMenuAlreadyOpen_DoesNotOpen()
        {
            // 닫는 것은 메뉴 자신의 몫이다. 여기서 또 열면 실행 순서에 따라 결과가 달라진다.
            Assert.IsFalse(CharacterMenuGate.ShouldOpen(
                overUi: false, onCharacter: true, pressing: false, menuOpen: true));
        }

        [Test]
        public void ExactlyOneCombinationOpens()
        {
            int opened = 0;
            for (int mask = 0; mask < 16; mask++)
            {
                bool overUi = (mask & 1) != 0;
                bool onCharacter = (mask & 2) != 0;
                bool pressing = (mask & 4) != 0;
                bool menuOpen = (mask & 8) != 0;
                if (CharacterMenuGate.ShouldOpen(overUi, onCharacter, pressing, menuOpen)) opened++;
            }
            Assert.AreEqual(1, opened, "16개 조합 중 열리는 것은 (UI밖·캐릭터위·안누름·안열림) 하나뿐이어야 한다");
        }
    }
}
```

- [ ] **Step 2: 테스트를 돌려 실패 확인**

`-testFilter "ProjectLucia.Layout.Tests.CharacterMenuGateTests"`로 실행.

Expected: 컴파일 실패 — `CharacterMenuGate` 형식을 찾을 수 없음.

- [ ] **Step 3: 최소 구현 작성**

`Assets/Scripts/ProjectLucia/Layout/CharacterMenuGate.cs`:

```csharp
namespace ProjectLucia.Layout
{
    /// <summary>
    /// 캐릭터 우클릭으로 컨텍스트 메뉴를 열지 판정. Unity 입력에서 분리해 테스트한다.
    /// </summary>
    public static class CharacterMenuGate
    {
        /// <param name="overUi">커서가 앱 UI 위 — 설정창·팝업 위에서는 열지 않는다.</param>
        /// <param name="onCharacter">커서가 캐릭터 실루엣 위 — 투명 여백은 바탕화면 몫이다.</param>
        /// <param name="pressing">좌클릭으로 캐릭터를 누르는/끄는 중.</param>
        /// <param name="menuOpen">이미 메뉴가 떠 있음 — 닫는 것은 메뉴 자신의 몫이라 여기서 열지 않는다.</param>
        public static bool ShouldOpen(bool overUi, bool onCharacter, bool pressing, bool menuOpen)
            => !overUi && onCharacter && !pressing && !menuOpen;
    }
}
```

- [ ] **Step 4: 테스트를 돌려 통과 확인**

Expected: `CharacterMenuGateTests` 6건 전부 통과, `failed="0"`.

- [ ] **Step 5: 커밋** — `git init` 전까지 건너뛴다.

---

## Task 3: `ContextMenu`에 구분선·체크 표시 추가

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/GUI/ContextMenu.cs`

Unity UI 오브젝트 생성이라 단위 테스트 대상이 아니다. 컴파일 통과 + 기존 채팅 로그 메뉴 무회귀 +
수동 스모크로 검증한다.

**체크 표시는 폰트 글리프가 아니라 스프라이트(`UiSprites.Circle`)로 그린다.** 폰트에 없는 글자는
두부(□)가 되는데 — 같은 날 `▶`(U+25B6)가 TMP 기본 폰트에 없어 베이크가 멈춘 전례가 있다 —
체크 표시에 그 위험을 감수할 이유가 없다.

- [ ] **Step 1: 상수와 `using` 추가**

`ContextMenu.cs` 최상단 `using` 목록에 이미 `using ProjectLucia.Layout;`가 있다. 그대로 둔다.

클래스 상수 블록(`const float Pad = 6f;` 아래)에 추가:

```csharp
        const float SeparatorHeight = 9f;
        /// <summary>체크 열을 쓰는 메뉴의 라벨 왼쪽 여백. 체크 없는 메뉴는 기존 10f 유지.</summary>
        const float LabelIndentWithCheck = 26f;
        const float LabelIndentPlain = 10f;
```

- [ ] **Step 2: 기존 튜플 오버로드를 변환 래퍼로 바꾸고 신규 오버로드 추가**

기존 `public static void Show(RectTransform canvasRoot, Vector2 screenPos, (string label, System.Action run)[] items, TMP_FontAsset font)`의 **시그니처 줄과 본문 전체**를 아래로 교체한다.
(본문은 새 오버로드로 옮겨진다 — 아래 Step 3에서 항목 순회 부분만 바뀐다.)

```csharp
        /// <summary>기존 호출부(채팅 로그) 호환 오버로드 — 구분선·체크가 없는 단순 목록.</summary>
        public static void Show(RectTransform canvasRoot, Vector2 screenPos,
            (string label, System.Action run)[] items, TMP_FontAsset font)
        {
            ContextMenuItem[] converted = null;
            if (items != null)
            {
                converted = new ContextMenuItem[items.Length];
                for (int i = 0; i < items.Length; i++)
                    converted[i] = new ContextMenuItem(items[i].label, items[i].run);
            }
            Show(canvasRoot, screenPos, converted, font);
        }

        /// <summary>커서 위치에 메뉴 표시. run이 null인 항목은 비활성(회색) 표시.
        /// canvasRoot = TotalCanvas RectTransform(PanelManager.CanvasRect) — 임시
        /// 레이어의 부모이자 클램프 기준. 재호출 시 기존 메뉴는 먼저 닫는다.</summary>
        public static void Show(RectTransform canvasRoot, Vector2 screenPos,
            ContextMenuItem[] items, TMP_FontAsset font)
        {
```

- [ ] **Step 3: 카드 높이 계산과 항목 순회를 구분선 대응으로 교체**

새 오버로드 본문에서 카드 높이를 구하는 줄

```csharp
            float cardH = Pad * 2f + ItemHeight * items.Length;
```

을 아래로 교체:

```csharp
            // 구분선은 항목보다 얇다 — 개수 × 고정높이로는 카드가 뜬다.
            float cardH = Pad * 2f;
            bool hasCheckColumn = false;
            for (int i = 0; i < items.Length; i++)
            {
                cardH += items[i].IsSeparator ? SeparatorHeight : ItemHeight;
                if (items[i].Checked != null) hasCheckColumn = true;
            }
```

그리고 본문 맨 끝의 항목 순회

```csharp
            for (int i = 0; i < items.Length; i++)
                BuildItem(card, i, items[i].label, items[i].run, font);
```

를 아래로 교체:

```csharp
            // 누적 오프셋 — 항목과 구분선의 높이가 달라 인덱스 × 고정높이를 쓸 수 없다.
            float offsetY = Pad;
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i].IsSeparator) BuildSeparator(card, i, offsetY);
                else BuildItem(card, i, items[i], offsetY, hasCheckColumn, font);
                offsetY += items[i].IsSeparator ? SeparatorHeight : ItemHeight;
            }
```

- [ ] **Step 4: `BuildItem` 교체 + `BuildSeparator` 추가**

기존 `static void BuildItem(RectTransform card, int index, string label, System.Action run, TMP_FontAsset font)` **메서드 전체**를 아래 두 메서드로 교체한다:

```csharp
        static void BuildItem(RectTransform card, int index, ContextMenuItem item,
            float offsetY, bool hasCheckColumn, TMP_FontAsset font)
        {
            var itemRt = NewRect("Item_" + index, card);
            itemRt.anchorMin = new Vector2(0f, 1f);
            itemRt.anchorMax = new Vector2(1f, 1f);
            itemRt.pivot = new Vector2(0.5f, 1f);
            itemRt.anchoredPosition = new Vector2(0f, -offsetY);
            itemRt.sizeDelta = new Vector2(-Pad * 2f, ItemHeight);

            bool enabled = item.Run != null;
            if (enabled)
            {
                var bg = itemRt.gameObject.AddComponent<Image>();
                bg.sprite = UiSprites.RoundedControl;
                bg.type = Image.Type.Sliced;
                bg.color = Color.white; // 평시 투명은 normalColor 틴트가 담당
                var btn = itemRt.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                var colors = btn.colors;
                colors.normalColor = new Color(1f, 1f, 1f, 0f);
                colors.highlightedColor = new Color(1f, 1f, 1f, 0.08f); // 호버 하이라이트
                colors.pressedColor = new Color(1f, 1f, 1f, 0.14f);
                colors.fadeDuration = 0.08f;
                btn.colors = colors;
                var run = item.Run;
                btn.onClick.AddListener(() =>
                {
                    Close();
                    run(); // Close 뒤 실행 — 델리게이트는 레이어와 독립
                });
            }

            // 켜진 토글 표시. 폰트 글리프(✓)는 폰트에 없으면 두부가 되므로 스프라이트로 그린다.
            if (item.Checked == true)
            {
                var dot = NewRect("Check", itemRt);
                dot.anchorMin = new Vector2(0f, 0.5f);
                dot.anchorMax = new Vector2(0f, 0.5f);
                dot.pivot = new Vector2(0.5f, 0.5f);
                dot.sizeDelta = new Vector2(8f, 8f);
                dot.anchoredPosition = new Vector2(LabelIndentPlain + 4f, 0f);
                var dotImg = dot.gameObject.AddComponent<Image>();
                dotImg.sprite = UiSprites.Circle;
                dotImg.color = UiTheme.Accent;
                dotImg.raycastTarget = false;
            }

            var labelRt = NewRect("Label", itemRt);
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            // 체크 열이 있는 메뉴는 라벨을 밀어 꺼진 토글과 켜진 토글의 글자 시작점을 맞춘다.
            labelRt.offsetMin = new Vector2(hasCheckColumn ? LabelIndentWithCheck : LabelIndentPlain, 0f);
            labelRt.offsetMax = new Vector2(-LabelIndentPlain, 0f);
            var text = labelRt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.text = item.Label ?? "";
            text.fontSize = 13f;
            text.color = enabled ? UiTheme.TextPrimary : UiTheme.TextSecondary;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
        }

        /// <summary>항목 그룹 사이의 가는 선. 클릭 대상이 아니다.</summary>
        static void BuildSeparator(RectTransform card, int index, float offsetY)
        {
            var rt = NewRect("Sep_" + index, card);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -(offsetY + SeparatorHeight * 0.5f));
            rt.sizeDelta = new Vector2(-Pad * 2f - 16f, 1f);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = UiTheme.SurfaceBorder;
            img.raycastTarget = false;
        }
```

- [ ] **Step 5: 컴파일 확인**

Run:

```bash
"C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -nographics \
  -projectPath "C:/Users/USERNAME/Documents/GitHub/OpenMascotte/ProjectLucia" \
  -logFile "Logs/compile.log"
```

Expected: 로그에 `error CS`가 없음. 특히 `LogController.cs:174`의 기존 튜플 호출이
새 래퍼로 그대로 컴파일되어야 한다 (호출부 무수정).

- [ ] **Step 6: 커밋** — `git init` 전까지 건너뛴다.

---

## Task 4: 우클릭 감지 컨트롤러

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Live2D/CharacterContextMenuController.cs`

`CharacterDragController` 옆에 둔다 — 같은 입력 패턴(Legacy Input, 투명 윈도우 호환)과
같은 UI 가드를 쓴다. 폴더명은 레거시지만 히트 서비스가 2D/3D 공용이라 이 컨트롤러도 공용이다.

**`using ProjectLucia.GUI;`를 열지 마라.** `UnityEngine`에 `ContextMenu` 어트리뷰트 클래스가 있어
`ContextMenu` 이름이 모호해진다(CS0104, Task 4에서 실측). 이 폴더의 형제 파일들
(`CharacterDragController.cs:20`, `CharacterScaleController.cs:22`)은 `using`을 열지 않고
`GUI.ClickThroughController`처럼 **`GUI.` 접두**로 참조한다. 그 관례를 따른다 —
파일 네임스페이스가 `ProjectLucia.Live2D`라 `GUI`는 `ProjectLucia.GUI`로 해석된다.
`ShouldOpen` 호출은 불리언 4개라 **named argument 필수**(위치가 뒤바뀌어도 컴파일러가 못 잡는다).

- [ ] **Step 1: 컨트롤러 작성**

```csharp
using ProjectLucia.Layout;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ProjectLucia.Live2D
{
    /// <summary>
    /// 캐릭터 우클릭 → 컨텍스트 메뉴. <b>언제</b> 열지만 판단하고 <b>무엇을</b> 그릴지는
    /// 설치기가 주입한 <see cref="ShowMenu"/>가 정한다 — 메뉴 내용(트레이 항목)을 몰라야
    /// 항목이 바뀌어도 이 파일은 그대로다.
    /// 좌클릭(드래그·터치 모션)은 <see cref="CharacterDragController"/>가 맡는다.
    /// </summary>
    public class CharacterContextMenuController : MonoBehaviour
    {
        public CharacterHitService HitService;
        public GUI.ClickThroughController ClickThrough;   // null 허용 — EventSystem 폴백으로 판정
        public CharacterDragController Drag;          // null 허용 — 누름 판정만 잃는다

        /// <summary>커서 스크린 좌표를 받아 메뉴를 띄운다. 설치기가 트레이 항목으로 채운다.</summary>
        public System.Action<Vector2> ShowMenu;

        void Start()
        {
            // 조용한 no-op은 "우클릭이 왜 안 되지"로 이어지고 원인 추적이 어렵다.
            if (HitService == null || ShowMenu == null)
            {
                Debug.LogError("[CharacterContextMenu] 필수 배선 누락"
                               + $" (HitService={HitService != null}, ShowMenu={ShowMenu != null})"
                               + " — 캐릭터 우클릭 메뉴 비활성");
                enabled = false;
            }
        }

        void Update()
        {
            // Legacy Input 사용 — 투명 윈도우 호환 (CharacterDragController와 동일)
            if (!Input.GetMouseButtonDown(1)) return;

            Vector2 mouse = Input.mousePosition;
            bool overUi = (ClickThrough != null && ClickThrough.IsPointerOverUi)
                || (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject());
            bool onCharacter = HitService.IsPointOnCharacter(mouse);
            bool pressing = Drag != null && Drag.IsPressing;

            if (!CharacterMenuGate.ShouldOpen(
                    overUi: overUi, onCharacter: onCharacter,
                    pressing: pressing, menuOpen: GUI.ContextMenu.IsOpen)) return;

            ShowMenu(mouse);
        }
    }
}
```

- [ ] **Step 2: 컴파일 확인**

Task 3 Step 5와 같은 명령으로 실행.

Expected: `error CS` 없음.

- [ ] **Step 3: 커밋** — `git init` 전까지 건너뛴다.

---

## Task 5: 설치기 배선 — 트레이 액션 공유

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/GUI/UiRuntimeBootstrap.cs` (호출부 ~L353, `InstallTray` ~L852·~L920)

`InstallTray`가 `TrayMenuActions`를 내부에서 만들고 버린다. 이걸 밖으로 내보내
트레이와 캐릭터 메뉴가 **같은 인스턴스 하나**를 공유하게 한다. 그래야 잠금 가드(`unlocked()`)와
토글 상태 소스가 자동으로 따라온다 — 캐릭터 우클릭이 잠금 우회 통로가 되지 않는다.

- [ ] **Step 1: `InstallTray` 시그니처에 out 파라미터 추가**

`static TrayIconService InstallTray(GameManager gm, GameObject host, SettingController settingCtrl, LogController logCtrl, GameObject lockPanelGo)` 를 아래로 교체:

```csharp
        static TrayIconService InstallTray(GameManager gm, GameObject host,
            SettingController settingCtrl, LogController logCtrl, GameObject lockPanelGo,
            out TrayMenuActions actionsOut)
```

- [ ] **Step 2: 메서드 끝에서 액션을 내보내기**

`InstallTray` 본문 끝의

```csharp
            var tray = host.AddComponent<TrayIconService>();
            tray.Install(TrayMenuModel.Build(actions), "Lucia",
                app != null ? app.HWnd : System.IntPtr.Zero);
            return tray;
```

을 아래로 교체:

```csharp
            // 캐릭터 우클릭 메뉴가 같은 액션 묶음을 쓴다 — 잠금 가드와 토글 상태 소스를 공유한다.
            actionsOut = actions;

            var tray = host.AddComponent<TrayIconService>();
            tray.Install(TrayMenuModel.Build(actions), "Lucia",
                app != null ? app.HWnd : System.IntPtr.Zero);
            return tray;
```

- [ ] **Step 3: 호출부 수정 + 컨트롤러 설치**

L353의

```csharp
            var tray = InstallTray(gm, host, settingCtrl, logCtrl, lockPanelGo);
```

을 아래로 교체:

```csharp
            var tray = InstallTray(gm, host, settingCtrl, logCtrl, lockPanelGo, out var trayActions);
```

그리고 같은 블록의

```csharp
            if (tray != null && tray.Installed && app != null) app.EnableToolWindow();
```

바로 다음 줄에 아래를 삽입:

```csharp
            // 캐릭터 우클릭 → 트레이와 동일한 메뉴. 항목은 열 때마다 새로 만들어야
            // 토글 체크 표시가 현재 상태를 따른다(캐시하면 첫 값으로 굳는다).
            var charMenuFont = FindFontIn(canvasRect);
            var charMenu = host.AddComponent<CharacterContextMenuController>();
            charMenu.HitService = hit;
            charMenu.ClickThrough = clickThrough;
            charMenu.Drag = drag;
            charMenu.ShowMenu = screenPos => ContextMenu.Show(
                canvasRect, screenPos,
                ContextMenuModel.FromTray(TrayMenuModel.Build(trayActions)),
                charMenuFont);
```

- [ ] **Step 4: 컴파일 확인**

Task 3 Step 5와 같은 명령으로 실행.

Expected: `error CS` 없음.

- `hit`·`clickThrough`·`drag`·`canvasRect`는 모두 같은 `Install(GameManager gm)` 메서드(L51~L420)
  안의 지역 변수라 스코프에 있다.
- 이름을 한정 없이 쓴 이유: 이 파일에는 이미 `using ProjectLucia.Layout;`과
  `using ProjectLucia.Live2D;`가 있다.

- [ ] **Step 5: 커밋** — `git init` 전까지 건너뛴다.

---

## Task 6: 전체 검증

**Files:** 없음 (검증만)

- [ ] **Step 1: EditMode 테스트 전체 실행**

```bash
"C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -nographics \
  -projectPath "C:/Users/USERNAME/Documents/GitHub/OpenMascotte/ProjectLucia" \
  -runTests -testPlatform EditMode \
  -testResults "Logs/all-tests.xml" -logFile "Logs/all-tests.log"
```

Expected: 신규 12건(Task 1의 6건 + Task 2의 6건)이 기존 테스트에 더해져 통과.
`ProjectLucia.*` 테스트는 전부 통과해야 한다.

**단, 전체 스위트의 `failed`는 0이 아니라 1이 정상이다.**
`Microsoft.ML.OnnxRuntime.Unity.Tests.OrtUnityEnvTest.GetOrtLibPathExists`(서드파티 패키지
`Packages/com.github.asus4.onnxruntime.unity/Tests/`)가 네이티브 ONNX `.dll`의 디스크 존재를
검사하는데, 에디터 환경엔 그 파일이 없어 실패한다. 이 작업 이전부터 실패하던 환경 이슈이며
C# UI 변경과 인과 관계가 없다. 이 1건 외에 실패가 있으면 회귀다.

어셈블리를 좁혀 보려면 `-testFilter "ProjectLucia.Layout.Tests"`를 쓴다 — 이 경우 133건 전부 통과해야 한다.

- [ ] **Step 2: 수동 스모크 — 사용자에게 확인 요청**

아래 항목을 실앱에서 확인해 달라고 요청한다. 자동 검증 불가 항목이므로 임의로 통과 처리하지 않는다.

1. 2D 캐릭터 우클릭 → 항목 13개 + 구분선 3개
2. 3D(VRM) 캐릭터 우클릭 → 동일
3. 투명 여백 우클릭 → 메뉴 안 뜨고 바탕화면 메뉴가 뜸
4. 토글 4개(마이크·리얼톡·생각 모드·상태등)의 체크 점이 현재 상태와 일치 / 클릭 시 반영
5. 캐릭터를 드래그하는 중 우클릭 → 무시
6. 메뉴가 열린 상태에서 우클릭 → 닫힘
7. 설정창 위에서 우클릭 → 안 뜸
8. 잠금 중 — '설정'을 눌러도 안 열리고 '종료'는 동작
9. 화면 가장자리에서 우클릭 → 메뉴가 화면 밖으로 잘리지 않음
10. 채팅 로그 행 우클릭 → 기존 메뉴가 그대로 동작 (무회귀)

- [ ] **Step 3: 커밋** — `git init` 전까지 건너뛴다.

---

## 완료 조건

- EditMode 테스트: `ProjectLucia.*` 전부 통과, 신규 12건 포함
  (전체 스위트의 유일한 실패는 서드파티 ONNX 네이티브 경로 검사 1건 — 기존 환경 이슈)
- 컴파일 오류 0
- 위 수동 스모크 10항목 사용자 확인
