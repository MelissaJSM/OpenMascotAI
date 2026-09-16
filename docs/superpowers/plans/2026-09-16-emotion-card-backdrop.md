# 감정 카드 배경 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 캐릭터 옆 감정 이미지(`ThinkPanel`)를 배경 없는 맨 이미지에서 크롬 UI 라운드 카드(캐릭터 쪽 꼬리 + 감정색 테두리)로 바꾼다.

**Architecture:** 색·기하는 순수 정적 클래스(`Layout/ThinkBalloonGeometry`, `Characters/Ui/EmotionCardPalette`)로 빼서 EditMode 테스트를 붙이고, 카드 자체는 `ThinkPanel`에 붙는 런타임 컴포넌트 `GUI/ThinkBalloonView`가 `UiSprites`의 절차 생성 스프라이트로 구성한다(씬 베이크 없음). 등장·퇴장은 기존 `WindowAnimator`를 **안쪽 `Card` 오브젝트**에 붙여 재사용한다 — `SatelliteLayoutEngine`이 `ThinkPanel.localScale`을 주기적으로 덮어쓰기 때문이다.

**Tech Stack:** Unity 6000.3.5f2(IL2CPP, Win64), C# 9, uGUI, NUnit EditMode.

**Spec:** `docs/superpowers/specs/2026-09-16-emotion-card-backdrop-design.md`

**공통 명령** (Unity 에디터가 이 프로젝트를 열고 있지 않아야 한다 — 열려 있으면 사용자에게 닫아 달라고 요청):
- `UNITY="C:/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe"`, `CLIENT="C:/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client"`, `SCRATCH`=세션 스크래치패드.
- 컴파일+EditMode: `"$UNITY" -batchmode -projectPath "$CLIENT" -runTests -testPlatform EditMode -testResults "$SCRATCH/editmode.xml" -logFile "$SCRATCH/editmode.log"` (**`-quit` 금지**). 기준선: 실패는 `OrtUnityEnvTest.GetOrtLibPathExists`(서드파티) 1건만 허용, 로그에 `error CS` 0.
- 특정 테스트만: 위 명령에 `-testFilter "<정규식>"`.
- 빌드: `"$UNITY" -batchmode -quit -projectPath "$CLIENT" -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir "$SCRATCH/emocard" -logFile "$SCRATCH/build.log"` → `[PlayerBuild] Succeeded`, 산출 `emocard/OpenMascotAI.exe`.
- 결과 확인: `python -c "import xml.etree.ElementTree as E;r=E.parse(r'$SCRATCH/editmode.xml').getroot();print(r.get('total'),r.get('passed'),r.get('failed'))"`

**스펙 대비 조정** (계획 단계에서 코드 확인 후 결정):
1. `ThinkBalloonView.Bind(engine, log, host)` → **`Engine` 공개 필드 하나만** 둔다. 스프라이트 해석(`EmotionImageResolver`)은 지금도 `EmotialController`가 하고 있어 View가 `LogController`·`CharacterHost`를 알 필요가 없다(스펙 §5의 `Bind` 서명 대체).
2. `ThinkPanel`은 씬에서 **비활성**(`m_IsActive: 0`)이라 컴포넌트를 붙여도 `Awake`가 돌지 않는다 → `EnsureBuilt()`를 **public**으로 두고 `UiRuntimeBootstrap`이 즉시 호출한다(스펙 §5의 "Awake에서 구성"을 대체).
3. `ThinkPanel` 숨김 호출부가 2곳(`EmotialController`, `PanelManager.ResponseTextEnd`)이라 null 처리를 중복하지 않도록 정적 헬퍼 `ThinkBalloonView.HideOrDeactivate(GameObject)`를 둔다.
4. `UiSprites.Triangle`은 정사각형이 아니라 **꼬리 비율(36×16 = 18×8의 2배)** 로 굽는다 — 정사각형을 18×8로 늘이면 빗변 안티에일리어싱이 뭉개진다.
5. `TailFillShift`는 상수 2.7이 아니라 `TailBase`/`TailHeight`에서 **계산**한다(치수를 바꿔도 테두리 두께가 유지되도록). 현재 값 ≈ 2.68.

---

### Task 1: `UiTheme` 감정 색 토큰

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/UiTheme.cs`
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/UiThemeTests.cs`

- [ ] **Step 1: 실패하는 테스트 추가**

`UiThemeTests.cs`의 `Durations_ArePositiveAndShort` 테스트 **뒤**(클래스 닫는 `}` 앞)에 추가:

```csharp
        [Test]
        public void EmotionColors_AreOpaqueAndDistinct()
        {
            // 감정 카드 테두리(스펙 2026-09-16 §4) — 어두운 바탕화면·밝은 바탕화면 위 모두에
            // 뜨는 카드라 반투명이면 안 되고, 감정끼리 구분도 되어야 한다.
            var all = new[]
            {
                UiTheme.EmotionIdle, UiTheme.EmotionHappy, UiTheme.EmotionSad,
                UiTheme.EmotionAngry, UiTheme.EmotionLoading,
            };
            foreach (var c in all) Assert.That(c.a, Is.EqualTo(1f).Within(0.001f), "감정색이 반투명이다");
            for (int i = 0; i < all.Length; i++)
                for (int j = i + 1; j < all.Length; j++)
                    Assert.AreNotEqual(all[i], all[j], $"감정색 {i}와 {j}가 같다 — 감정이 구분되지 않는다");
        }

        [Test]
        public void EmotionColors_ReuseExistingTokensWhereTheyMatch()
        {
            // 평상은 일반 창 테두리와 같게, 생각중은 액센트와 같게 — 새 색을 늘리지 않는다.
            Assert.AreEqual(UiTheme.SurfaceBorder, UiTheme.EmotionIdle);
            Assert.AreEqual(UiTheme.Accent, UiTheme.EmotionLoading);
        }

        [Test]
        public void EmotionColors_StandOutOnCardSurface()
        {
            // 테두리가 카드 표면(Surface)과 붙어 보이면 감정이 안 읽힌다.
            float L(UnityEngine.Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            foreach (var c in new[] { UiTheme.EmotionHappy, UiTheme.EmotionSad, UiTheme.EmotionAngry, UiTheme.EmotionLoading })
                Assert.That(L(c) - L(UiTheme.Surface), Is.GreaterThan(0.1f),
                    $"감정색({c})이 카드 표면과 휘도가 비슷해 테두리가 묻힌다");
        }
```

- [ ] **Step 2: 실패 확인**

Run: `"$UNITY" -batchmode -projectPath "$CLIENT" -runTests -testPlatform EditMode -testFilter "UiThemeTests" -testResults "$SCRATCH/t1.xml" -logFile "$SCRATCH/t1.log"`
Expected: 로그에 `error CS0117: 'UiTheme' does not contain a definition for 'EmotionIdle'` (컴파일 실패 = 아직 토큰 없음).

- [ ] **Step 3: 토큰 추가**

`UiTheme.cs`의 `TitleBar` 줄 바로 뒤에 추가:

```csharp

        // 감정 카드 테두리 — 감정별 색 강조(스펙 2026-09-16 §4). Warning·Danger와 값이 겹쳐도
        // 별도 토큰으로 둔다: 의미(주의/오류)와 용도(감정)가 달라 한쪽만 바꾸는 일이 생긴다.
        public static readonly Color EmotionIdle    = SurfaceBorder;                     // #3A3E52 평상
        public static readonly Color EmotionHappy   = new(1f,     0.706f, 0.302f, 1f);   // #FFB44D 기쁨
        public static readonly Color EmotionSad     = new(0.353f, 0.663f, 0.902f, 1f);   // #5AA9E6 슬픔
        public static readonly Color EmotionAngry   = new(1f,     0.373f, 0.341f, 1f);   // #FF5F57 화남
        public static readonly Color EmotionLoading = Accent;                            // #7C5CFF 생각중
```

주의: `EmotionIdle`/`EmotionLoading`이 `SurfaceBorder`·`Accent`를 참조하므로 **두 필드보다 아래**에 선언해야 한다(C# 정적 필드 초기화는 선언 순서대로 실행된다). 위 위치(`TitleBar` 뒤)는 이미 그 조건을 만족한다.

- [ ] **Step 4: 통과 확인**

Run: Step 2와 같은 명령
Expected: `UiThemeTests` 8건 전부 PASS, 로그에 `error CS` 0.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/UiTheme.cs \
        OpenMascotAI_Client/Assets/Tests/EditMode/Layout/UiThemeTests.cs
git commit -m "feat(emotion-card): UiTheme에 감정 카드 테두리 색 토큰 5개

Co-Authored-By: Claude Opus 5 (1M context) <noreply@anthropic.com>"
```

---

### Task 2: `ThinkBalloonGeometry` (카드·꼬리 치수와 배치)

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/ThinkBalloonGeometry.cs`
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Layout/ThinkBalloonGeometryTests.cs`

- [ ] **Step 1: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Layout/ThinkBalloonGeometryTests.cs`:

```csharp
using NUnit.Framework;
using OpenMascotAI.Layout;
using UnityEngine;

namespace OpenMascotAI.Layout.Tests
{
    /// <summary>
    /// 감정 카드 기하(스펙 2026-09-16 §3.1·§3.2). 꼬리는 항상 캐릭터를 향해야 하고,
    /// 테두리 삼각형과 채움 삼각형의 간격이 테두리 두께를 결정한다.
    /// </summary>
    public class ThinkBalloonGeometryTests
    {
        [Test]
        public void ImageArea_IsCardMinusPaddingOnBothSides()
        {
            var expected = new Vector2(ThinkBalloonGeometry.CardSize.x - ThinkBalloonGeometry.Padding * 2f,
                                       ThinkBalloonGeometry.CardSize.y - ThinkBalloonGeometry.Padding * 2f);
            Assert.AreEqual(expected, ThinkBalloonGeometry.ImageSize);
        }

        [Test]
        public void StackOnRightOfCharacter_TailPointsLeft()
        {
            // side = 스택이 캐릭터의 어느 쪽에 있는지. 오른쪽에 있으면 꼬리는 왼쪽(캐릭터 쪽)을 향한다.
            var t = ThinkBalloonGeometry.Tail(HorizontalSide.Right, border: true);
            Assert.That(t.ZRotation, Is.EqualTo(90f).Within(0.001f), "위를 향한 삼각형을 +90°(CCW) 돌리면 왼쪽");
            Assert.That(t.AnchoredPosition.x, Is.LessThan(-ThinkBalloonGeometry.CardSize.x * 0.5f),
                "꼬리가 카드 왼쪽 바깥에 있어야 한다");
        }

        [Test]
        public void StackOnLeftOfCharacter_TailPointsRight()
        {
            var t = ThinkBalloonGeometry.Tail(HorizontalSide.Left, border: true);
            Assert.That(t.ZRotation, Is.EqualTo(-90f).Within(0.001f));
            Assert.That(t.AnchoredPosition.x, Is.GreaterThan(ThinkBalloonGeometry.CardSize.x * 0.5f));
        }

        [Test]
        public void TailHeight_IsSameOnBothSides()
        {
            var r = ThinkBalloonGeometry.Tail(HorizontalSide.Right, border: true);
            var l = ThinkBalloonGeometry.Tail(HorizontalSide.Left, border: true);
            Assert.AreEqual(r.AnchoredPosition.y, l.AnchoredPosition.y, 0.001f);
            Assert.AreEqual(-ThinkBalloonGeometry.CardSize.y * 0.5f + ThinkBalloonGeometry.TailBottomOffset,
                            r.AnchoredPosition.y, 0.001f);
        }

        [Test]
        public void TailBase_SitsOnCardEdge()
        {
            // 삼각형 rect는 밑변이 카드 모서리에 닿아야 이음매가 안 생긴다 →
            // 중심은 모서리에서 높이의 절반만큼 바깥.
            var t = ThinkBalloonGeometry.Tail(HorizontalSide.Right, border: true);
            Assert.AreEqual(-(ThinkBalloonGeometry.CardSize.x * 0.5f + ThinkBalloonGeometry.TailHeight * 0.5f),
                            t.AnchoredPosition.x, 0.001f);
        }

        [Test]
        public void FillTriangle_IsShiftedTowardCardOnBothSides()
        {
            foreach (var side in new[] { HorizontalSide.Left, HorizontalSide.Right })
            {
                var border = ThinkBalloonGeometry.Tail(side, border: true);
                var fill = ThinkBalloonGeometry.Tail(side, border: false);
                Assert.That(Mathf.Abs(fill.AnchoredPosition.x), Is.LessThan(Mathf.Abs(border.AnchoredPosition.x)),
                    $"{side}: 채움 삼각형이 카드 쪽으로 들어가 있어야 한다");
                Assert.AreEqual(ThinkBalloonGeometry.TailFillShift,
                                Mathf.Abs(border.AnchoredPosition.x) - Mathf.Abs(fill.AnchoredPosition.x), 0.001f);
                Assert.AreEqual(border.ZRotation, fill.ZRotation, 0.001f);
                Assert.AreEqual(border.AnchoredPosition.y, fill.AnchoredPosition.y, 0.001f);
            }
        }

        [Test]
        public void TailFillShift_LeavesExactBorderWidthOnTheSlantedEdges()
        {
            // 삼각형을 축 방향으로 s만큼 밀면 빗변에는 s × (밑변/2)/빗변길이 만큼만 남는다.
            // 이 보정을 안 하면 꼬리 테두리가 카드 테두리보다 얇아 보인다.
            float half = ThinkBalloonGeometry.TailBase * 0.5f;
            float hyp = Mathf.Sqrt(ThinkBalloonGeometry.TailHeight * ThinkBalloonGeometry.TailHeight + half * half);
            float perpendicular = ThinkBalloonGeometry.TailFillShift * half / hyp;
            Assert.AreEqual(ThinkBalloonGeometry.TailBorderWidth, perpendicular, 0.001f);
            Assert.That(ThinkBalloonGeometry.TailFillShift, Is.GreaterThan(ThinkBalloonGeometry.TailBorderWidth));
        }

        [Test]
        public void TailHeight_MatchesSatelliteSpacing_SoTheTipReachesTheCharacter()
        {
            // 카드와 캐릭터 사이 간격은 SatelliteLayoutEngine.Spacing(8). 꼬리가 그보다 길면
            // 캐릭터를 파고들고, 짧으면 허공에 뜬다.
            Assert.AreEqual(8f, ThinkBalloonGeometry.TailHeight, 0.001f);
        }
    }
}
```

- [ ] **Step 2: 실패 확인**

Run: `"$UNITY" -batchmode -projectPath "$CLIENT" -runTests -testPlatform EditMode -testFilter "ThinkBalloonGeometryTests" -testResults "$SCRATCH/t2.xml" -logFile "$SCRATCH/t2.log"`
Expected: 로그에 `error CS0103: The name 'ThinkBalloonGeometry' does not exist`.

- [ ] **Step 3: 구현**

`Assets/Scripts/OpenMascotAI/Layout/ThinkBalloonGeometry.cs`:

```csharp
using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>
    /// 감정 카드(ThinkPanel 배경) 기하 — 스펙 2026-09-16 §3.1·§3.2. 순수 계산만 한다.
    /// ThinkPanel의 rect 크기는 카드 크기와 같고, 꼬리는 rect 밖으로 삐져나와 캐릭터 쪽 간격을 메운다
    /// (마스크가 없어 정상 렌더된다). 덕분에 카드의 정렬 모서리가 아래 대화 말풍선과 정확히 맞는다.
    /// </summary>
    public static class ThinkBalloonGeometry
    {
        /// <summary>카드 = ThinkPanel.sizeDelta.</summary>
        public static readonly Vector2 CardSize = new Vector2(168f, 152f);
        /// <summary>카드 안쪽 여백 — 감정 이미지가 놓이는 영역을 정한다.</summary>
        public const float Padding = 12f;
        /// <summary>꼬리 밑변(카드 모서리에 닿는 변).</summary>
        public const float TailBase = 18f;
        /// <summary>꼬리 높이 — SatelliteLayoutEngine.Spacing(8)과 같게 두어 끝이 캐릭터 바운즈에 닿는다.</summary>
        public const float TailHeight = 8f;
        /// <summary>카드·꼬리 공통 테두리 두께.</summary>
        public const float TailBorderWidth = 2f;
        /// <summary>카드 아래 모서리에서 꼬리 중심까지.</summary>
        public const float TailBottomOffset = 36f;
        /// <summary>그림자가 카드 밖으로 번지는 거리.</summary>
        public const float ShadowSpread = 12f;
        /// <summary>그림자를 아래로 내리는 거리.</summary>
        public const float ShadowDrop = 3f;

        public static Vector2 ImageSize => new Vector2(CardSize.x - Padding * 2f, CardSize.y - Padding * 2f);

        /// <summary>
        /// 채움 삼각형을 카드 쪽으로 미는 거리. 축 방향으로 s를 밀면 빗변에는 s × (밑변/2)/빗변길이 만큼만
        /// 남으므로, 빗변에 수직 <see cref="TailBorderWidth"/>가 남도록 역산한다(≈ 2.68).
        /// </summary>
        public static float TailFillShift
        {
            get
            {
                float half = TailBase * 0.5f;
                float hyp = Mathf.Sqrt(TailHeight * TailHeight + half * half);
                return TailBorderWidth * hyp / half;
            }
        }

        public readonly struct TailPlacement
        {
            /// <summary>카드(중심 피벗) 기준 앵커 위치.</summary>
            public readonly Vector2 AnchoredPosition;
            /// <summary>z 회전(도). 기준 삼각형은 위를 향한다 — +90°면 왼쪽, -90°면 오른쪽.</summary>
            public readonly float ZRotation;
            public TailPlacement(Vector2 anchoredPosition, float zRotation)
            {
                AnchoredPosition = anchoredPosition;
                ZRotation = zRotation;
            }
        }

        /// <summary>
        /// 꼬리 배치. <paramref name="side"/>는 위성 스택이 캐릭터의 어느 쪽에 있는지
        /// (<c>SatelliteLayoutEngine.CurrentSpeechSide</c>) — 오른쪽에 있으면 꼬리는 왼쪽을 향한다.
        /// <paramref name="border"/>가 false면 안쪽 채움 삼각형(카드 쪽으로 <see cref="TailFillShift"/> 이동).
        /// </summary>
        public static TailPlacement Tail(HorizontalSide side, bool border)
        {
            bool pointsLeft = side == HorizontalSide.Right;
            float outward = CardSize.x * 0.5f + TailHeight * 0.5f;
            float x = pointsLeft ? -outward : outward;
            if (!border) x += pointsLeft ? TailFillShift : -TailFillShift;
            float y = -CardSize.y * 0.5f + TailBottomOffset;
            return new TailPlacement(new Vector2(x, y), pointsLeft ? 90f : -90f);
        }
    }
}
```

- [ ] **Step 4: 통과 확인**

Run: Step 2와 같은 명령
Expected: `ThinkBalloonGeometryTests` 8건 PASS.

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/ThinkBalloonGeometry.cs \
        OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Layout/ThinkBalloonGeometry.cs.meta \
        OpenMascotAI_Client/Assets/Tests/EditMode/Layout/ThinkBalloonGeometryTests.cs \
        OpenMascotAI_Client/Assets/Tests/EditMode/Layout/ThinkBalloonGeometryTests.cs.meta
git commit -m "feat(emotion-card): 카드·꼬리 기하 ThinkBalloonGeometry

Co-Authored-By: Claude Opus 5 (1M context) <noreply@anthropic.com>"
```

---

### Task 3: `EmotionCardPalette` (슬롯 → 테두리 색)

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/EmotionCardPalette.cs`
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/OpenMascotAI.Characters.asmdef`
- Modify: `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/OpenMascotAI.Characters.Tests.asmdef`
- Test: `OpenMascotAI_Client/Assets/Tests/EditMode/Characters/EmotionCardPaletteTests.cs`

- [ ] **Step 1: asmdef 참조 추가**

`Assets/Scripts/OpenMascotAI/Characters/OpenMascotAI.Characters.asmdef`의 `references` 배열 마지막 항목(`"OpenMascotAI.Localization"`) 뒤에 `"OpenMascotAI.Layout"`을 추가한다(쉼표 주의). `OpenMascotAI.Layout`은 `Localization`만 참조하므로 순환이 생기지 않는다.

`Assets/Tests/EditMode/Characters/OpenMascotAI.Characters.Tests.asmdef`의 `references`에도 `"OpenMascotAI.Layout"`을 추가한다(테스트가 `UiTheme` 값을 비교한다).

- [ ] **Step 2: 실패하는 테스트 작성**

`Assets/Tests/EditMode/Characters/EmotionCardPaletteTests.cs`:

```csharp
using NUnit.Framework;
using OpenMascotAI.Characters;
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.Layout;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>
    /// 감정 카드 테두리 색(스펙 2026-09-16 §4.2). 색을 직접 들고 있지 않고 UiTheme 토큰만
    /// 가리켜야 한다 — 테마를 바꾸면 카드도 따라와야 하기 때문.
    /// </summary>
    public class EmotionCardPaletteTests
    {
        [Test]
        public void EverySlotMapsToItsThemeToken()
        {
            Assert.AreEqual(UiTheme.EmotionIdle,    EmotionCardPalette.BorderFor(EmotionImageSlots.Idle));
            Assert.AreEqual(UiTheme.EmotionHappy,   EmotionCardPalette.BorderFor(EmotionImageSlots.Happy));
            Assert.AreEqual(UiTheme.EmotionSad,     EmotionCardPalette.BorderFor(EmotionImageSlots.Sad));
            Assert.AreEqual(UiTheme.EmotionAngry,   EmotionCardPalette.BorderFor(EmotionImageSlots.Angry));
            Assert.AreEqual(UiTheme.EmotionLoading, EmotionCardPalette.BorderFor(EmotionImageSlots.Loading));
        }

        [Test]
        public void EverySlotInAllHasAColor()
        {
            // 슬롯이 늘어나면 이 테스트가 먼저 깨져야 한다(색 없는 슬롯이 조용히 Idle로 떨어지지 않게).
            foreach (var slot in EmotionImageSlots.All)
                Assert.AreNotEqual(default(UnityEngine.Color), EmotionCardPalette.BorderFor(slot), slot);
        }

        [Test]
        public void UnknownOrEmptySlotFallsBackToIdle()
        {
            Assert.AreEqual(UiTheme.EmotionIdle, EmotionCardPalette.BorderFor(null));
            Assert.AreEqual(UiTheme.EmotionIdle, EmotionCardPalette.BorderFor(""));
            Assert.AreEqual(UiTheme.EmotionIdle, EmotionCardPalette.BorderFor("Excited"));
            // 슬롯 상수는 항상 정규형으로 전달된다(EmotionImageSlots.SlotFor의 산출물) — 정확 일치만 인정.
            Assert.AreEqual(UiTheme.EmotionIdle, EmotionCardPalette.BorderFor("happy"));
        }

        [Test]
        public void SlotForEmotionStringReachesTheRightColor()
        {
            // 서버가 보내는 감정 문자열 → 슬롯 → 색까지 한 번에 확인(실제 호출 경로).
            Assert.AreEqual(UiTheme.EmotionSad,   EmotionCardPalette.BorderFor(EmotionImageSlots.SlotFor("fear")));
            Assert.AreEqual(UiTheme.EmotionHappy, EmotionCardPalette.BorderFor(EmotionImageSlots.SlotFor("tender")));
            Assert.AreEqual(UiTheme.EmotionIdle,  EmotionCardPalette.BorderFor(EmotionImageSlots.SlotFor("surprise")));
        }
    }
}
```

- [ ] **Step 3: 실패 확인**

Run: `"$UNITY" -batchmode -projectPath "$CLIENT" -runTests -testPlatform EditMode -testFilter "EmotionCardPaletteTests" -testResults "$SCRATCH/t3.xml" -logFile "$SCRATCH/t3.log"`
Expected: 로그에 `error CS0103: The name 'EmotionCardPalette' does not exist`.

- [ ] **Step 4: 구현**

`Assets/Scripts/OpenMascotAI/Characters/Ui/EmotionCardPalette.cs`:

```csharp
using OpenMascotAI.Layout;
using UnityEngine;

namespace OpenMascotAI.Characters.Ui
{
    /// <summary>
    /// 감정 카드 테두리 색(스펙 2026-09-16 §4.2). 색 값은 갖지 않고 UiTheme 토큰만 고른다 —
    /// 디자인 토큰 단일 출처 유지. 미지 슬롯은 평상(Idle)으로 떨어진다.
    /// </summary>
    public static class EmotionCardPalette
    {
        public static Color BorderFor(string slot)
        {
            switch (slot)
            {
                case EmotionImageSlots.Happy:   return UiTheme.EmotionHappy;
                case EmotionImageSlots.Sad:     return UiTheme.EmotionSad;
                case EmotionImageSlots.Angry:   return UiTheme.EmotionAngry;
                case EmotionImageSlots.Loading: return UiTheme.EmotionLoading;
                default:                        return UiTheme.EmotionIdle;   // Idle · 빈 값 · 미지 슬롯
            }
        }
    }
}
```

- [ ] **Step 5: 통과 확인**

Run: Step 3과 같은 명령
Expected: `EmotionCardPaletteTests` 4건 PASS, 로그에 `error CS` 0(asmdef 순환 경고도 없어야 한다 — `Assembly with name 'OpenMascotAI.Layout' ... cyclic` 문자열이 로그에 없는지 확인).

- [ ] **Step 6: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/EmotionCardPalette.cs \
        OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/Ui/EmotionCardPalette.cs.meta \
        OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Characters/OpenMascotAI.Characters.asmdef \
        OpenMascotAI_Client/Assets/Tests/EditMode/Characters/OpenMascotAI.Characters.Tests.asmdef \
        OpenMascotAI_Client/Assets/Tests/EditMode/Characters/EmotionCardPaletteTests.cs \
        OpenMascotAI_Client/Assets/Tests/EditMode/Characters/EmotionCardPaletteTests.cs.meta
git commit -m "feat(emotion-card): 슬롯→테두리 색 EmotionCardPalette

Co-Authored-By: Claude Opus 5 (1M context) <noreply@anthropic.com>"
```

---

### Task 4: `UiSprites.Triangle` (꼬리 스프라이트)

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UiSprites.cs`

테스트 없음 — `UiSprites`는 `Assembly-CSharp`에 있고 이를 참조하는 EditMode 테스트 어셈블리가 하나도 없다(새 테스트 어셈블리 추가는 이 변경의 범위를 넘는다). 모양은 Task 7의 수동 항목 9로 확인한다.

- [ ] **Step 1: 캐시 필드에 `_triangle` 추가**

`UiSprites.cs`의

```csharp
        static Sprite _window, _titleBar, _control, _circle, _shadow;
```

를 다음으로 바꾼다:

```csharp
        static Sprite _window, _titleBar, _control, _circle, _shadow, _triangle;
```

- [ ] **Step 2: 프로퍼티 추가**

`public static Sprite Shadow => _shadow ??= MakeShadow(32, 12);` 줄 바로 뒤에 추가:

```csharp
        /// <summary>감정 카드 꼬리 — 위를 향하는 이등변삼각형. 실제 사용 크기(18×8)의 2배로 구워
        /// 늘렸을 때 빗변 안티에일리어싱이 유지되게 한다. 색은 Image.color로 입힌다.</summary>
        public static Sprite Triangle => _triangle ??= MakeTriangle(36, 16);
```

- [ ] **Step 3: 생성 함수 추가**

`MakeCircle` 함수 바로 뒤에 추가:

```csharp
        /// <summary>위를 향하는 이등변삼각형 (밑변 = 텍스처 폭, 꼭짓점 = 상단 중앙).
        /// 두 빗변·밑변까지의 부호 거리 중 최솟값으로 1px 커버리지 안티에일리어싱 — RoundedAlpha와 같은 결.
        /// 9-slice가 아니다(삼각형은 늘려도 모양이 유지된다).</summary>
        static Sprite MakeTriangle(int w, int h)
        {
            var tex = NewTex(w, h);
            float half = w * 0.5f;
            // 왼쪽 빗변:  h·px - half·py + h·half = 0  (안쪽이 양수)
            // 오른쪽 빗변: -h·px - half·py + h·half = 0
            float inv = 1f / Mathf.Sqrt(h * (float)h + half * half);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = x + 0.5f - half, py = y + 0.5f;
                float dLeft  = ( h * px - half * py + h * half) * inv;
                float dRight = (-h * px - half * py + h * half) * inv;
                float d = Mathf.Min(Mathf.Min(dLeft, dRight), py);   // 밑변도 포함
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(d + 0.5f)));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        }
```

- [ ] **Step 4: 컴파일 확인**

Run: `"$UNITY" -batchmode -projectPath "$CLIENT" -runTests -testPlatform EditMode -testFilter "UiThemeTests" -testResults "$SCRATCH/t4.xml" -logFile "$SCRATCH/t4.log"`
Expected: 로그에 `error CS` 0 (테스트 자체는 Task 1 것이 그대로 통과).

- [ ] **Step 5: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UiSprites.cs
git commit -m "feat(emotion-card): UiSprites.Triangle (꼬리 스프라이트)

Co-Authored-By: Claude Opus 5 (1M context) <noreply@anthropic.com>"
```

---

### Task 5: `ThinkBalloonView` (카드 구성·표시·숨김)

**Files:**
- Create: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/ThinkBalloonView.cs`

테스트 없음(MonoBehaviour + uGUI 계층 — 순수 부분은 Task 2·3에서 이미 테스트됨). 동작은 Task 7의 수동 체크리스트로 확인한다.

- [ ] **Step 1: 파일 작성**

`Assets/Scripts/OpenMascotAI/GUI/ThinkBalloonView.cs`:

```csharp
using OpenMascotAI.Characters.Ui;
using OpenMascotAI.Layout;
using UnityEngine;
using UnityEngine.UI;

namespace OpenMascotAI.GUI
{
    /// <summary>
    /// 감정 카드(스펙 2026-09-16) — ThinkPanel에 붙어 배경 카드(그림자·테두리·채움·꼬리)를
    /// 런타임에 구성하고 표시/숨김·감정 적용을 담당한다.
    ///
    /// 두 가지 제약이 구조를 정한다:
    /// ① SatelliteLayoutEngine이 ThinkPanel.localScale을 주기적으로 덮어쓴다 → 팝 스케일을 쓰려면
    ///    WindowAnimator를 <b>안쪽 Card</b>에 붙여야 한다(ThinkPanel에 붙이면 무력화).
    /// ② ThinkPanel은 클릭스루 등록 대상이 아니다 → 카드의 모든 Image는 raycastTarget=false여야
    ///    한다. 하나라도 레이캐스트 대상이면 ClickThroughController의 EventSystem 폴백에 걸려
    ///    카드가 바탕화면 클릭을 삼킨다.
    /// </summary>
    public class ThinkBalloonView : MonoBehaviour
    {
        /// <summary>꼬리 방향 근거. null이면 오른쪽 스택(꼬리 왼쪽)으로 가정한다.</summary>
        public SatelliteLayoutEngine Engine;

        RectTransform _panel;
        RectTransform _card;
        WindowAnimator _anim;
        Image _border, _fill, _tailBorder, _tailFill, _image;
        bool _hasSide;
        HorizontalSide _side;

        /// <summary>카드 안 감정 이미지 — EmotialController가 씬 참조 대신 쓸 수 있게 노출.</summary>
        public Image EmotionImage { get { EnsureBuilt(); return _image; } }

        /// <summary>View가 붙어 있으면 페이드 아웃, 없으면 즉시 비활성 — 숨김 호출부 2곳 공용.</summary>
        public static void HideOrDeactivate(GameObject thinkPanel)
        {
            if (thinkPanel == null) return;
            var view = thinkPanel.GetComponent<ThinkBalloonView>();
            if (view != null) view.Hide();
            else thinkPanel.SetActive(false);
        }

        void Awake() => EnsureBuilt();

        /// <summary>
        /// 카드 계층을 만든다(멱등). ThinkPanel은 씬에서 비활성이라 컴포넌트를 붙여도 Awake가 돌지
        /// 않는다 — 설치기(UiRuntimeBootstrap)가 붙인 직후 직접 부른다.
        /// 씬 초기 상태를 믿지 않고 크기·앵커·회전·raycastTarget을 전부 코드에서 정렬한다.
        /// </summary>
        public void EnsureBuilt()
        {
            if (_card != null) return;
            _panel = (RectTransform)transform;
            _panel.sizeDelta = ThinkBalloonGeometry.CardSize;

            _card = (RectTransform)_panel.Find("Card");   // loc-ignore
            if (_card == null)
            {
                var go = new GameObject("Card", typeof(RectTransform));   // loc-ignore
                _card = (RectTransform)go.transform;
                _card.SetParent(_panel, false);
            }
            Stretch(_card, 0f, 0f);
            _card.localScale = Vector3.one;

            var shadow = MakeImage(_card, "Shadow", UiSprites.Shadow);   // loc-ignore
            Stretch((RectTransform)shadow.transform, -ThinkBalloonGeometry.ShadowSpread, ThinkBalloonGeometry.ShadowDrop);
            shadow.color = new Color(0f, 0f, 0f, 0.45f);

            _border = MakeImage(_card, "Border", UiSprites.RoundedWindow);   // loc-ignore
            Stretch((RectTransform)_border.transform, 0f, 0f);
            _border.color = UiTheme.EmotionIdle;

            _fill = MakeImage(_card, "Fill", UiSprites.RoundedWindow);   // loc-ignore
            Stretch((RectTransform)_fill.transform, ThinkBalloonGeometry.TailBorderWidth, 0f);
            _fill.color = UiTheme.Surface;

            _tailBorder = MakeImage(_card, "TailBorder", UiSprites.Triangle);   // loc-ignore
            Center((RectTransform)_tailBorder.transform, ThinkBalloonGeometry.TailBase, ThinkBalloonGeometry.TailHeight);
            _tailBorder.color = UiTheme.EmotionIdle;

            _tailFill = MakeImage(_card, "TailFill", UiSprites.Triangle);   // loc-ignore
            Center((RectTransform)_tailFill.transform, ThinkBalloonGeometry.TailBase, ThinkBalloonGeometry.TailHeight);
            _tailFill.color = UiTheme.Surface;

            _image = AdoptEmotionImage();

            // WindowAnimator는 카드 계층이 다 만들어진 뒤에 붙인다 — OnEnable(등장 재생)이
            // 반쯤 만들어진 계층에서 돌지 않게.
            _anim = _card.GetComponent<WindowAnimator>();
            if (_anim == null) _anim = _card.gameObject.AddComponent<WindowAnimator>();

            UpdateTail(force: true);
        }

        /// <summary>감정 카드를 띄운다(꺼져 있었으면 등장 재생, 이미 떠 있으면 내용만 교체).</summary>
        public void Show(string slot, Sprite sprite)
        {
            EnsureBuilt();
            Apply(slot, sprite);
            // Card를 먼저 켠다 — ThinkPanel이 꺼져 있는 동안엔 OnEnable이 안 돌고,
            // 이어서 ThinkPanel을 켤 때 비로소 한 번 돌아 등장이 정확히 1회 재생된다.
            if (!_card.gameObject.activeSelf) _card.gameObject.SetActive(true);
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            UpdateTail(force: true);
        }

        /// <summary>이미지·테두리 색만 교체 — 등장 애니메이션 없음(감정 전환·설정에서 슬롯 이미지 변경).</summary>
        public void Apply(string slot, Sprite sprite)
        {
            EnsureBuilt();
            var c = EmotionCardPalette.BorderFor(slot);
            if (_border != null) _border.color = c;
            if (_tailBorder != null) _tailBorder.color = c;
            // sprite가 null이면 직전 이미지를 유지한다(구 ApplyBalloonSprite와 같은 동작).
            if (sprite != null && _image != null) _image.sprite = sprite;
        }

        /// <summary>페이드 아웃 후 ThinkPanel을 비활성으로 — 레이아웃 엔진이 자리를 비우도록.</summary>
        public void Hide()
        {
            if (!gameObject.activeSelf) return;
            EnsureBuilt();
            if (_anim == null) { gameObject.SetActive(false); return; }
            _anim.Hide(() => { if (this != null) gameObject.SetActive(false); });
        }

        void LateUpdate() => UpdateTail(force: false);

        /// <summary>꼬리는 방향이 바뀐 프레임에만 만진다 — 위성 레이아웃의 유휴 절감 원칙과 같다.</summary>
        void UpdateTail(bool force)
        {
            var side = Engine != null ? Engine.CurrentSpeechSide : HorizontalSide.Right;
            if (!force && _hasSide && side == _side) return;
            _side = side;
            _hasSide = true;
            PlaceTail(_tailBorder, side, border: true);
            PlaceTail(_tailFill, side, border: false);
        }

        static void PlaceTail(Image img, HorizontalSide side, bool border)
        {
            if (img == null) return;
            var p = ThinkBalloonGeometry.Tail(side, border);
            var rt = (RectTransform)img.transform;
            rt.anchoredPosition = p.AnchoredPosition;
            rt.localRotation = Quaternion.Euler(0f, 0f, p.ZRotation);
        }

        /// <summary>씬의 ThinkCharacterImage를 카드 안으로 들인다 — 삭제하고 새로 만들면
        /// EmotialController.thinkBalloonImage의 씬 직렬화 참조가 끊긴다.</summary>
        Image AdoptEmotionImage()
        {
            var t = _panel.Find("ThinkCharacterImage") ?? _card.Find("ThinkCharacterImage");   // loc-ignore
            Image img;
            if (t != null)
            {
                t.SetParent(_card, false);
                img = t.GetComponent<Image>();
                if (img == null) img = t.gameObject.AddComponent<Image>();
            }
            else
            {
                Debug.LogWarning("[ThinkBalloonView] ThinkCharacterImage 없음 — 새로 만든다");   // loc-ignore
                img = MakeImage(_card, "ThinkCharacterImage", null);   // loc-ignore
            }
            var rt = (RectTransform)img.transform;
            Stretch(rt, ThinkBalloonGeometry.Padding, 0f);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.type = Image.Type.Simple;
            rt.SetAsLastSibling();   // 카드 맨 위
            return img;
        }

        static Image MakeImage(RectTransform parent, string name, Sprite sprite)
        {
            var t = parent.Find(name) as RectTransform;
            if (t == null)
            {
                var go = new GameObject(name, typeof(RectTransform));
                t = (RectTransform)go.transform;
                t.SetParent(parent, false);
            }
            var img = t.GetComponent<Image>();
            if (img == null) img = t.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            // 9-slice 스프라이트만 Sliced — 삼각형은 border가 0이라 Simple로 늘린다.
            img.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.preserveAspect = false;
            img.raycastTarget = false;   // 클릭스루 유지 — 위 클래스 주석 ② 참조
            t.localScale = Vector3.one;
            t.localRotation = Quaternion.identity;
            return img;
        }

        /// <summary>부모를 꽉 채우되 사방으로 <paramref name="inset"/>만큼 줄인다(음수면 키운다).
        /// <paramref name="yOffset"/>은 아래로 내리는 거리(그림자용).</summary>
        static void Stretch(RectTransform rt, float inset, float yOffset)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(inset, inset - yOffset);
            rt.offsetMax = new Vector2(-inset, -inset - yOffset);
        }

        static void Center(RectTransform rt, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, height);
        }
    }
}
```

- [ ] **Step 2: 컴파일 확인**

Run: `"$UNITY" -batchmode -projectPath "$CLIENT" -runTests -testPlatform EditMode -testFilter "ThinkBalloonGeometryTests" -testResults "$SCRATCH/t5.xml" -logFile "$SCRATCH/t5.log"`
Expected: 로그에 `error CS` 0.

- [ ] **Step 3: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/ThinkBalloonView.cs \
        OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/ThinkBalloonView.cs.meta
git commit -m "feat(emotion-card): ThinkBalloonView — 카드 구성·표시·숨김

Co-Authored-By: Claude Opus 5 (1M context) <noreply@anthropic.com>"
```

---

### Task 6: 배선 (설치기 · EmotialController · PanelManager)

**Files:**
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UiRuntimeBootstrap.cs` (약 84~132행)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Live2D/EmotialController.cs` (약 40~48, 413~445행)
- Modify: `OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/PanelManager.cs` (약 234행)

- [ ] **Step 1: 설치기에서 View 부착**

`UiRuntimeBootstrap.cs`에서

```csharp
            engine.Icons = new RectTransform[0];  // 액션 아이콘은 5차에서 삭제 — 트레이가 대체
```

바로 뒤에 추가:

```csharp

            // 감정 카드(스펙 2026-09-16) — ThinkPanel 아래에 배경 카드를 런타임 구성.
            // ThinkPanel은 씬에서 비활성이라 AddComponent만으로는 Awake가 돌지 않는다 → EnsureBuilt를 직접 부른다.
            if (emotion != null)
            {
                var balloon = emotion.GetComponent<ThinkBalloonView>();
                if (balloon == null) balloon = emotion.gameObject.AddComponent<ThinkBalloonView>();
                balloon.Engine = engine;
                balloon.EnsureBuilt();
            }
            else Debug.LogWarning("[UiBootstrap] ThinkPanel 없음 — 감정 카드 미구성");
```

- [ ] **Step 2: 클릭스루 주석 갱신**

같은 파일에서

```csharp
            // emotion(ThinkPanel)은 루트 Image가 꺼져 있어(T6 베이크) 레이캐스트 타겟이
            // 아니다 — 등록 불요. 이모지 위 클릭은 캐릭터 히트 판정/데스크톱 통과로 처리.
```

를 다음으로 바꾼다:

```csharp
            // emotion(ThinkPanel)은 루트 Image가 꺼져 있고(T6 베이크) 감정 카드(ThinkBalloonView)가
            // 만드는 그래픽도 전부 raycastTarget=false다 — 등록 불요. 이모지 위 클릭은 캐릭터 히트
            // 판정/데스크톱 통과로 처리. 카드에 레이캐스트 대상이 하나라도 생기면 EventSystem 폴백에
            // 걸려 카드가 바탕화면 클릭을 삼킨다.
```

- [ ] **Step 3: `EmotialController` — View 경유**

`EmotialController.cs`는 이미 `using OpenMascotAI.GUI;`를 갖고 있어 타입 이름을 그대로 쓸 수 있다.

먼저 필드를 추가한다. `private string _lastBalloonSlot;` 줄 바로 뒤:

```csharp
        private ThinkBalloonView _balloonView;   // 지연 해석 — 설치기가 Awake 뒤에 붙인다
```

`IsReady` 프로퍼티 바로 뒤에 추가:

```csharp
        /// <summary>감정 카드. 설치기(UiRuntimeBootstrap)가 EmotialController.Awake보다 늦게 붙일 수 있어 지연 해석한다.</summary>
        private ThinkBalloonView BalloonView
        {
            get
            {
                if (_balloonView != null) return _balloonView;
                if (_panelManager == null) return null;
                var go = _panelManager.Panels[(int)UISettingEnums.PanelsEnum.ThinkPanel];
                _balloonView = go != null ? go.GetComponent<ThinkBalloonView>() : null;
                return _balloonView;
            }
        }
```

- [ ] **Step 4: `EmotialController` — 표시 경로 교체**

```csharp
            var think = _panelManager.Panels[(int)UISettingEnums.PanelsEnum.ThinkPanel];
            if (!blocked)
            {
                think.SetActive(true);
                _lastBalloonSlot = balloonSlot;
                ApplyBalloonSprite(balloonSlot);
            }
            else think.SetActive(false);
```

를 다음으로 바꾼다:

```csharp
            var think = _panelManager.Panels[(int)UISettingEnums.PanelsEnum.ThinkPanel];
            if (!blocked)
            {
                _lastBalloonSlot = balloonSlot;
                var view = BalloonView;
                if (view != null) view.Show(balloonSlot, ResolveBalloonSprite(balloonSlot));
                else { think.SetActive(true); ApplyBalloonSprite(balloonSlot); }
            }
            else ThinkBalloonView.HideOrDeactivate(think);
```

- [ ] **Step 5: `EmotialController` — 스프라이트 적용 경로 교체**

```csharp
        void ApplyBalloonSprite(string slot)
        {
            if (thinkBalloonImage == null || _logController == null) return;
            var sprite = EmotionImageResolver.Resolve(_character, _logController.EmotionSprite, slot);
            if (sprite != null) thinkBalloonImage.sprite = sprite;
        }
```

를 다음으로 바꾼다:

```csharp
        /// <summary>현재 캐릭터의 슬롯 이미지 → 없으면 내장(LogController.EmotionSprite) — EmotionImageResolver 단일 경로.</summary>
        Sprite ResolveBalloonSprite(string slot)
            => _logController == null ? null : EmotionImageResolver.Resolve(_character, _logController.EmotionSprite, slot);

        /// <summary>카드 안 이미지·테두리 색 교체(등장 재생 없음). View가 없으면 씬 Image에 직접 넣는 옛 경로.</summary>
        void ApplyBalloonSprite(string slot)
        {
            var sprite = ResolveBalloonSprite(slot);
            var view = BalloonView;
            if (view != null) { view.Apply(slot, sprite); return; }
            if (thinkBalloonImage != null && sprite != null) thinkBalloonImage.sprite = sprite;
        }
```

`OnEmotionImageChanged`·`Bind`는 이미 `ApplyBalloonSprite`를 부르므로 수정 불필요하다(둘 다 등장 재생 없이 내용만 갈아 끼우는 것이 맞는 동작).

- [ ] **Step 6: `PanelManager` — 숨김 경로 교체**

`ResponseTextEnd` 마지막 줄

```csharp
            _panelManager.panels[(int)UISettingEnums.PanelsEnum.ThinkPanel].SetActive(false);
```

를 다음으로 바꾼다:

```csharp
            // 감정 카드는 페이드 아웃 후 스스로 비활성화한다(View가 없으면 즉시 비활성 — 스펙 2026-09-16 §6).
            ThinkBalloonView.HideOrDeactivate(_panelManager.panels[(int)UISettingEnums.PanelsEnum.ThinkPanel]);
```

- [ ] **Step 7: 전체 EditMode 실행**

Run: `"$UNITY" -batchmode -projectPath "$CLIENT" -runTests -testPlatform EditMode -testResults "$SCRATCH/editmode.xml" -logFile "$SCRATCH/editmode.log"`
Expected: 로그에 `error CS` 0. 실패는 `OrtUnityEnvTest.GetOrtLibPathExists` 1건만. 총계는 기준선(1870) + 신규 15건(UiTheme 3 · Geometry 8 · Palette 4) ≈ 1885.

- [ ] **Step 8: 커밋**

```bash
git add OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/UiRuntimeBootstrap.cs \
        OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/GUI/PanelManager.cs \
        OpenMascotAI_Client/Assets/Scripts/OpenMascotAI/Live2D/EmotialController.cs
git commit -m "feat(emotion-card): 감정 카드 배선 — 설치기·EmotialController·PanelManager

Co-Authored-By: Claude Opus 5 (1M context) <noreply@anthropic.com>"
```

---

### Task 7: 빌드 검증 · i18n 게이트 · 수동 실측 체크리스트

**Files:**
- Modify: `docs/superpowers/specs/2026-09-16-emotion-card-backdrop-design.md` (상태 기록)

- [ ] **Step 1: i18n 게이트**

Run:
```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI && python -m pytest scripts/i18n -q
```
Expected: 전부 통과. 이번 변경에는 화면에 보이는 새 한국어 문구가 없고, 코드 안 한국어(오브젝트 이름·경고 로그)에는 전부 `// loc-ignore`가 붙어 있다. 위반이 나오면 `python scripts/i18n/i18n_scan.py violations`로 위치를 확인해 `// loc-ignore`를 보충한다.

- [ ] **Step 2: 실빌드**

Run: `"$UNITY" -batchmode -quit -projectPath "$CLIENT" -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir "$SCRATCH/emocard" -logFile "$SCRATCH/build.log"`
Expected: 로그에 `[PlayerBuild] Succeeded`, `$SCRATCH/emocard/OpenMascotAI.exe` 존재.

- [ ] **Step 3: 스펙에 상태 기록**

스펙 파일 머리말(`- 시안:` 줄 뒤)에 다음 줄을 추가한다:

```markdown
- 구현: `docs/superpowers/plans/2026-09-16-emotion-card-backdrop.md` — Task 1~6 완료, EditMode <총계>/<통과>, Win64 빌드 OK. 수동 실측(§8) 대기.
```

`<총계>`/`<통과>`는 Task 6 Step 7의 실제 수치로 채운다.

- [ ] **Step 4: 커밋**

```bash
git add docs/superpowers/specs/2026-09-16-emotion-card-backdrop-design.md
git commit -m "docs(emotion-card): 구현 완료 상태 기록

Co-Authored-By: Claude Opus 5 (1M context) <noreply@anthropic.com>"
```

- [ ] **Step 5: 사용자에게 수동 실측 요청**

빌드된 `OpenMascotAI.exe`를 실행해 스펙 §8 "수동 실빌드" 10항목을 확인해 달라고 요청한다. 특히 다음 3가지는 자동 검증이 불가능하므로 반드시 확인이 필요하다:

1. **카드 위를 클릭하면 바탕화면이 눌린다**(클릭스루 유지) — 카드 그래픽에 `raycastTarget=true`가 하나라도 섞이면 여기서 깨진다.
2. **카드가 뜰 때 흰색 번쩍임이 없다**(투명 창 알파 0 프레임). 의심되면 `-uianimdebug` 플래그로 실행해 시작·중간·끝 프레임을 2초씩 붙잡고 확인한다.
3. **좌↔우 전환 시 꼬리가 따라 뒤집힌다** — 캐릭터를 화면 반대쪽으로 끌어 스택이 넘어가게 한다.

---

## 자체 검토 결과

**스펙 커버리지:** §3 카드 구조 → Task 5 / §3.1·3.2 치수·꼬리 → Task 2 / §3.3 Triangle → Task 4 / §4 감정 색 → Task 1·3 / §5 View API → Task 5 / §6 소비처 → Task 6 / §7 오류 처리 → Task 5의 null 가드·Task 6의 폴백 경로 / §8 테스트 → Task 2·3(EditMode)·Task 7(수동) / §10 i18n → Task 7 Step 1. 빠진 요구사항 없음.

**스펙 대비 변경 3건**(문서 상단 "스펙 대비 조정"에 기록): `Bind` 서명 축소, `EnsureBuilt` public화, `Triangle` 비율, `TailFillShift` 계산화, `HideOrDeactivate` 헬퍼 추가.

**타입 일관성:** `ThinkBalloonGeometry.Tail(HorizontalSide, bool)` → Task 5 `PlaceTail`에서 같은 서명으로 호출. `EmotionCardPalette.BorderFor(string)` → Task 5 `Apply`에서 동일. `ThinkBalloonView.EnsureBuilt()`/`Show(string, Sprite)`/`Apply(string, Sprite)`/`Hide()`/`HideOrDeactivate(GameObject)` → Task 6의 호출부와 일치. `UiSprites.Triangle` → Task 5의 `MakeImage` 인자와 일치.
