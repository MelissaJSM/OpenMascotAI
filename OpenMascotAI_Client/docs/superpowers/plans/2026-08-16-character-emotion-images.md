# 캐릭터별 감정 이미지(말풍선·채팅 프로필) 교체 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 스펙 `docs/superpowers/specs/2026-08-16-character-emotion-images-design.md` — 감정 말풍선과 채팅 로그 프로필에 쓰이는 얼굴 이미지 5장을 캐릭터별(`Characters/<id>/emotion/`)로 교체할 수 있게 하고, 설정 > Live2D 탭에 "감정 이미지" 카드를 추가한다.

**Architecture:** `ProjectLucia.Characters` asmdef에 슬롯 상수(`EmotionImageSlots`)·매니페스트 필드(`emotionImages`)·파일 저장(`CharacterEmotionImageStore`)·로더(`CharacterEmotionImageLoader` + `LoadedCharacter.EmotionImages`)·리졸버(`Characters/Ui/EmotionImageResolver`)를 순수 로직으로 두고 EditMode 테스트로 고정한다. 소비자(`EmotialController` 말풍선, `LogController` 채팅 행)는 리졸버 하나만 쓴다(캐릭터 이미지 → 없으면 내장 루시아 스프라이트). UI는 `CharacterUiBaker`가 씬에 굽고 `EmotionImageCardController`가 런타임 배선(즉시 반영·즉시 저장, Draft 무관).

**Tech Stack:** Unity 6000.3.5f2, Cubism SDK 5-r.3, NUnit EditMode, TextMeshPro, Win32 `GetOpenFileName`(기존 `WindowsFileBrowser`).

**작업 규칙(캐릭터 교체 1~3부와 동일)** — 브랜치 `emotion-images`(master 기준, 이미 생성·스펙 커밋됨). 리포 루트는 홈 디렉터리: `cd C:/Users/USERNAME/Documents/GitHub/ProjectLucia` 후 **파일 단위 상대 경로로만 `git add`**(디렉터리 add 금지 — 미추적 .meta 수백 개가 딸려 온다), `git status`는 경로 한정, commit은 타임아웃 5분 후 `git log --oneline -1`로 확인. 새 `.cs`는 Unity가 만든 `.meta`를 함께 add(테스트/베이커 실행 후 생성됨 — 없으면 Unity 배치 1회 실행 후). 테스트: **Unity 에디터가 열려 있으면 닫지 말고 BLOCKED 보고**. `& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath "C:\Users\USERNAME\Documents\GitHub\ProjectLucia" -runTests -testPlatform EditMode -testFilter "ProjectLucia.Characters.Tests|ProjectLucia.Settings.Tests" -testResults "$env:TEMP\lucia-tests.xml" -logFile "$env:TEMP\lucia-tests.log"`(**`-quit` 금지**), `while (Get-Process Unity -ErrorAction SilentlyContinue) { Start-Sleep 5 }` 후 XML의 `<test-run ... total= passed= failed=`를 읽는다. 특정 테스트만: `-testFilter "ProjectLucia.Characters.Tests.EmotionImageSlotsTests"`. 컴파일만: `-batchmode -nographics -quit -projectPath ... -logFile "$env:TEMP\lucia-compile.log"` 후 로그에서 `error CS` 검색. 베이커: `-batchmode -quit -executeMethod ProjectLucia.EditorTools.CharacterUiBaker.Bake -logFile "$env:TEMP\lucia-bake.log"`. 커밋 메시지 `feat(client)/fix(client)/refactor(client)/docs(client)` + 마지막 줄 `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`. **현재 기준선: Characters 103 · Settings 70(합계 173) 통과**(실패 1건 `OrtUnityEnvTest.GetOrtLibPathExists`는 필터 밖 서드파티 — 무시).

---

## 파일 구조

| 경로 | 변경 | 책임 |
|---|---|---|
| `Assets/Scripts/ProjectLucia/Characters/EmotionImageSlots.cs` | 신규 | 슬롯 상수·라벨·내장 인덱스·감정 문자열→슬롯(단일 출처) |
| `Assets/Scripts/ProjectLucia/Characters/CharacterManifest.cs` | 수정 | `EmotionImageSlot`, `emotionImages[]`, `EmotionImageFor/SetEmotionImage`, Normalize/Validate |
| `Assets/Scripts/ProjectLucia/Characters/CharacterEmotionImageStore.cs` | 신규 | `emotion/<slot>.<ext>` 복사·정리·삭제(순수 IO) |
| `Assets/Scripts/ProjectLucia/Characters/CharacterEmotionImageLoader.cs` | 신규 | 파일 → Texture2D → Sprite(+진단) |
| `Assets/Scripts/ProjectLucia/Characters/CharacterLoader.cs` | 수정 | `LoadedCharacter.EmotionImages`, 로드 시 5슬롯, `ReloadEmotionImage` |
| `Assets/Scripts/ProjectLucia/Characters/CharacterHost.cs` | 수정 | `EmotionImageChanged` 이벤트 + `NotifyEmotionImageChanged` |
| `Assets/Scripts/ProjectLucia/Characters/Ui/EmotionImageResolver.cs` | 신규 | (캐릭터, 내장, 슬롯) → Sprite |
| `Assets/Scripts/ProjectLucia/Live2D/EmotialController.cs` | 수정 | 말풍선: 리졸버·`preserveAspect`·이벤트 갱신 |
| `Assets/Scripts/ProjectLucia/GUI/LogController.cs` | 수정 | 채팅 프로필: 리졸버·`RefreshProfiles`·`AttachCharacterHost` |
| `Assets/Scripts/ProjectLucia/GUI/ChatRowBuilder.cs` | 수정 | `ChatRow.EmotionSlot` |
| `Assets/Scripts/ProjectLucia/Status/UISettingEnums.cs` | 수정 | `SpriteEnum`/`ThinkBalloonEnum` 삭제 |
| `Assets/Scripts/ProjectLucia/Editor/CharacterUiBaker.cs` | 수정 | `EmotionImageCard` 베이크 + SelfCheck |
| `Assets/Scenes/MainScene.unity`, `Assets/Prefabs/UiObject/*.prefab` | 재베이크 산출 | |
| `Assets/Scripts/ProjectLucia/GUI/CharacterUi/EmotionImageCardController.cs` | 신규 | 카드 배선 |
| `Assets/Scripts/ProjectLucia/GUI/UiRuntimeBootstrap.cs` | 수정 | 카드 컨트롤러 Bind + `LogController.AttachCharacterHost` |
| `Assets/Scripts/ProjectLucia/GUI/GuideViewer.cs` | 수정 | 가이드 한 줄 |
| 테스트(신규): `Assets/Tests/EditMode/Characters/{EmotionImageSlotsTests,CharacterEmotionImageStoreTests,CharacterEmotionImageLoaderTests,EmotionImageResolverTests}.cs`; (추가): `CharacterManifestTests.cs`, `CharacterLoaderTests.cs`, `CharacterHostTests.cs` | | |

---

## Task 1: `EmotionImageSlots` — 슬롯 상수·감정 대응(단일 출처)

**Files:** Create `Assets/Scripts/ProjectLucia/Characters/EmotionImageSlots.cs`; Test `Assets/Tests/EditMode/Characters/EmotionImageSlotsTests.cs`

- [ ] **Step 1: 실패 테스트 작성**

```csharp
using NUnit.Framework;

namespace ProjectLucia.Characters.Tests
{
    public class EmotionImageSlotsTests
    {
        [Test]
        public void All_IsFiveInBuiltInOrder()
        {
            CollectionAssert.AreEqual(new[] { "Idle", "Happy", "Sad", "Angry", "Loading" }, EmotionImageSlots.All);
            Assert.AreEqual(0, EmotionImageSlots.BuiltInIndex(EmotionImageSlots.Idle));
            Assert.AreEqual(4, EmotionImageSlots.BuiltInIndex(EmotionImageSlots.Loading));
            Assert.AreEqual(-1, EmotionImageSlots.BuiltInIndex("Nope"));
            Assert.AreEqual(-1, EmotionImageSlots.BuiltInIndex(null));
            Assert.AreEqual(-1, EmotionImageSlots.BuiltInIndex("idle"), "슬롯 이름은 대소문자 구분(정규형만)");
            Assert.IsTrue(EmotionImageSlots.IsValid("Sad"));
            Assert.IsFalse(EmotionImageSlots.IsValid(""));
        }

        [Test]
        public void Label_Korean_UnknownEchoesSlot()
        {
            Assert.AreEqual("평상", EmotionImageSlots.Label("Idle"));
            Assert.AreEqual("기쁨", EmotionImageSlots.Label("Happy"));
            Assert.AreEqual("슬픔", EmotionImageSlots.Label("Sad"));
            Assert.AreEqual("화남", EmotionImageSlots.Label("Angry"));
            Assert.AreEqual("생각중", EmotionImageSlots.Label("Loading"));
            Assert.AreEqual("X", EmotionImageSlots.Label("X"));
            Assert.AreEqual("", EmotionImageSlots.Label(null));
        }

        // 구 EmotialController.EmotionMapBalloon + LogController.EmotionProfile 통합 대응표
        [TestCase("Angry", "Angry")]
        [TestCase("angry", "Angry")]
        [TestCase(" ANGRY ", "Angry")]
        [TestCase("Fear", "Sad")]
        [TestCase("Sad", "Sad")]
        [TestCase("Happy", "Happy")]
        [TestCase("Tender", "Happy")]
        [TestCase("Loading", "Loading")]
        [TestCase("Idle", "Idle")]
        [TestCase("Neutral", "Idle")]
        [TestCase("Surprise", "Idle")]
        [TestCase("whatever", "Idle")]
        [TestCase("", "Idle")]
        [TestCase("   ", "Idle")]
        [TestCase(null, "Idle")]
        public void SlotFor_MapsEmotionStrings(string emotion, string expected)
            => Assert.AreEqual(expected, EmotionImageSlots.SlotFor(emotion));

        [Test]
        public void ChatSlotFor_FoldsLoadingIntoIdle()
        {
            Assert.AreEqual("Idle", EmotionImageSlots.ChatSlotFor("Loading"));
            Assert.AreEqual("Happy", EmotionImageSlots.ChatSlotFor("tender"));
            Assert.AreEqual("Idle", EmotionImageSlots.ChatSlotFor(null));
        }
    }
}
```

- [ ] **Step 2: 실패 확인** — `-testFilter "ProjectLucia.Characters.Tests.EmotionImageSlotsTests"` → 컴파일 오류(`EmotionImageSlots` 없음)로 스위트 실행 불가(로그에 `error CS0103`). 이것이 기대 상태.

- [ ] **Step 3: 구현**

```csharp
using System;

namespace ProjectLucia.Characters
{
    /// <summary>
    /// 캐릭터별 감정 이미지(말풍선·채팅 프로필) 슬롯 — 스펙 2026-08-16 §3.1.
    /// 표정 슬롯(EmotionSlots)과는 별개 타입: 표정에는 Idle이 없고("표정 없음"=-1) 감정 이미지에는 Idle이 있다.
    /// </summary>
    public static class EmotionImageSlots
    {
        public const string Idle = "Idle", Happy = "Happy", Sad = "Sad", Angry = "Angry", Loading = "Loading";
        /// <summary>순서 = 내장 폴백 리스트(LogController.emotionSprite, 씬 직렬화 5장) 인덱스.</summary>
        public static readonly string[] All = { Idle, Happy, Sad, Angry, Loading };
        static readonly string[] Labels = { "평상", "기쁨", "슬픔", "화남", "생각중" };

        /// <summary>내장 스프라이트 리스트 인덱스(All 순서). 정규형만 인정(대소문자 구분), 미지정 -1.</summary>
        public static int BuiltInIndex(string slot) => string.IsNullOrEmpty(slot) ? -1 : Array.IndexOf(All, slot);
        public static bool IsValid(string slot) => BuiltInIndex(slot) >= 0;
        public static string Label(string slot) { int i = BuiltInIndex(slot); return i < 0 ? (slot ?? "") : Labels[i]; }

        /// <summary>
        /// 감정 문자열 → 슬롯(대소문자·앞뒤 공백 무시). 구 EmotialController.EmotionMapBalloon과
        /// LogController.EmotionProfile(내용이 같았던 두 표)을 이것 하나로 통합.
        /// </summary>
        public static string SlotFor(string emotion)
        {
            if (string.IsNullOrWhiteSpace(emotion)) return Idle;
            switch (emotion.Trim().ToLowerInvariant())
            {
                case "angry": return Angry;
                case "fear":
                case "sad": return Sad;
                case "happy":
                case "tender": return Happy;
                case "loading": return Loading;
                default: return Idle;   // idle / neutral / surprise / 미지정
            }
        }

        /// <summary>채팅 프로필용 — 생각중(Loading)은 평상으로 접힌다(과거 로그에 "생각중" 얼굴은 어색하다).</summary>
        public static string ChatSlotFor(string emotion) { var s = SlotFor(emotion); return s == Loading ? Idle : s; }
    }
}
```

- [ ] **Step 4: 통과 확인** — 같은 필터로 실행 → `EmotionImageSlotsTests` 전부 PASS(테스트 케이스 18건).

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Characters/EmotionImageSlots.cs Assets/Scripts/ProjectLucia/Characters/EmotionImageSlots.cs.meta Assets/Tests/EditMode/Characters/EmotionImageSlotsTests.cs Assets/Tests/EditMode/Characters/EmotionImageSlotsTests.cs.meta
git commit -m "feat(client): 감정 이미지 슬롯 상수·감정 문자열 대응 단일 출처(EmotionImageSlots)"
```

---

## Task 2: 매니페스트 `emotionImages` 필드

**Files:** Modify `Assets/Scripts/ProjectLucia/Characters/CharacterManifest.cs`; Test `Assets/Tests/EditMode/Characters/CharacterManifestTests.cs`(추가)

- [ ] **Step 1: 실패 테스트 추가** — `CharacterManifestTests` 클래스 안에 추가:

```csharp
        [Test]
        public void EmotionImages_DefaultFiveEmptySlots_InOrder()
        {
            var m = new CharacterManifest();
            Assert.AreEqual(5, m.emotionImages.Length);
            CollectionAssert.AreEqual(EmotionImageSlots.All, System.Array.ConvertAll(m.emotionImages, e => e.slot));
            foreach (var e in m.emotionImages) Assert.AreEqual("", e.file);
            Assert.AreEqual("", m.EmotionImageFor(EmotionImageSlots.Happy));
            Assert.AreEqual("", m.EmotionImageFor("Nope"));
        }

        [Test]
        public void EmotionImages_SetAndRoundTrip()
        {
            var m = new CharacterManifest { model3 = "a.model3.json" };
            m.SetEmotionImage(EmotionImageSlots.Happy, "emotion/Happy.png");
            m.SetEmotionImage(EmotionImageSlots.Loading, "custom\\think.jpg");
            var back = CharacterManifest.FromJson(m.ToJson());
            Assert.AreEqual("emotion/Happy.png", back.EmotionImageFor(EmotionImageSlots.Happy));
            Assert.AreEqual("custom/think.jpg", back.EmotionImageFor(EmotionImageSlots.Loading), "구분자는 '/'로 정규화");
            Assert.AreEqual("", back.EmotionImageFor(EmotionImageSlots.Idle));
            Assert.AreEqual(5, back.emotionImages.Length);
            m.SetEmotionImage(EmotionImageSlots.Happy, null);
            Assert.AreEqual("", m.EmotionImageFor(EmotionImageSlots.Happy));
        }

        [Test]
        public void EmotionImages_OldJsonWithoutField_ReadsFiveEmptySlots()
        {
            var json = "{\"schemaVersion\":1,\"displayName\":\"Old\",\"model3\":\"a.model3.json\"}";
            var m = CharacterManifest.FromJson(json);
            Assert.AreEqual(5, m.emotionImages.Length);
            CollectionAssert.AreEqual(EmotionImageSlots.All, System.Array.ConvertAll(m.emotionImages, e => e.slot));
            foreach (var e in m.emotionImages) Assert.AreEqual("", e.file);
        }

        [Test]
        public void EmotionImages_PartialOrUnknownSlots_NormalizeToCanonicalFive()
        {
            var json = "{\"model3\":\"a.model3.json\",\"emotionImages\":[{\"slot\":\"Sad\",\"file\":\"s.png\"},{\"slot\":\"Bogus\",\"file\":\"b.png\"}]}";
            var m = CharacterManifest.FromJson(json);
            CollectionAssert.AreEqual(EmotionImageSlots.All, System.Array.ConvertAll(m.emotionImages, e => e.slot));
            Assert.AreEqual("s.png", m.EmotionImageFor(EmotionImageSlots.Sad));
            Assert.AreEqual("", m.EmotionImageFor(EmotionImageSlots.Idle));
        }

        [Test]
        public void Validate_MissingEmotionImage_ClearsSlotAndWarns()
        {
            var m = new CharacterManifest { model3 = "a.model3.json" };
            m.SetEmotionImage(EmotionImageSlots.Angry, "emotion/Angry.png");
            m.SetEmotionImage(EmotionImageSlots.Happy, "emotion/Happy.png");
            var r = m.Validate(f => f == "a.model3.json" || f == "emotion/Happy.png");
            Assert.IsFalse(r.Fatal);
            Assert.AreEqual("", m.EmotionImageFor(EmotionImageSlots.Angry));
            Assert.AreEqual("emotion/Happy.png", m.EmotionImageFor(EmotionImageSlots.Happy));
            Assert.IsTrue(r.Warnings.Exists(w => w.Contains("감정 이미지 파일 없음(Angry)")), string.Join("|", r.Warnings));
        }
```

- [ ] **Step 2: 실패 확인** — `-testFilter "ProjectLucia.Characters.Tests.CharacterManifestTests"` → 컴파일 오류(`emotionImages` 없음).

- [ ] **Step 3: 구현** — `CharacterManifest.cs`:

`ExpressionSlot` 선언 아래에 타입 추가:
```csharp
    /// <summary>감정 이미지 슬롯(스펙 2026-08-16 §3.2) — ExpressionSlot과 같은 꼴, 혼용 방지를 위해 별도 타입.</summary>
    [Serializable] public class EmotionImageSlot { public string slot = ""; public string file = ""; }
```

`partGroups` 필드 아래에 필드 추가:
```csharp
        /// <summary>감정 이미지(말풍선·채팅 프로필) 5슬롯 — 캐릭터 폴더 기준 상대 경로, 빈 값 = 내장 폴백.</summary>
        public EmotionImageSlot[] emotionImages = DefaultEmotionImageSlots();
```

`DefaultSlots()` 아래에:
```csharp
        public static EmotionImageSlot[] DefaultEmotionImageSlots()
        {
            var arr = new EmotionImageSlot[EmotionImageSlots.All.Length];
            for (int i = 0; i < arr.Length; i++) arr[i] = new EmotionImageSlot { slot = EmotionImageSlots.All[i], file = "" };
            return arr;
        }
```

`SetExpression` 아래에:
```csharp
        public string EmotionImageFor(string slot)
        {
            if (emotionImages == null) return "";
            foreach (var e in emotionImages) if (e != null && e.slot == slot) return e.file ?? "";
            return "";
        }

        /// <summary>경로는 '/' 구분자로 정규화해 저장(NormalizeRelative). null/빈 값 = 슬롯 비움.</summary>
        public void SetEmotionImage(string slot, string file)
        {
            var norm = CharacterPaths.NormalizeRelative(file);
            if (emotionImages == null) emotionImages = DefaultEmotionImageSlots();
            foreach (var e in emotionImages) if (e != null && e.slot == slot) { e.file = norm; return; }
            var list = new List<EmotionImageSlot>(emotionImages) { new EmotionImageSlot { slot = slot, file = norm } };
            emotionImages = list.ToArray();
        }
```

`Validate` — 표정 검사 루프 바로 뒤(`idleMotions = Filter(...)` 앞)에:
```csharp
            if (emotionImages != null)
                foreach (var e in emotionImages)
                    if (e != null && !string.IsNullOrEmpty(e.file) && !fileExists(e.file)) { r.Warnings.Add($"감정 이미지 파일 없음({e.slot}): {e.file}"); e.file = ""; }
```

`Normalize` 끝에(`harmonicParameters` 줄 뒤):
```csharp
            // 감정 이미지는 항상 정규 5슬롯·정규 순서로 재구성 — 알 수 없는 슬롯은 버리고, 빠진 슬롯은 빈 값으로 보충.
            var canon = DefaultEmotionImageSlots();
            if (emotionImages != null)
                foreach (var e in emotionImages)
                {
                    if (e == null) continue;
                    int i = EmotionImageSlots.BuiltInIndex(e.slot);
                    if (i >= 0) canon[i].file = CharacterPaths.NormalizeRelative(e.file);
                }
            emotionImages = canon;
```

- [ ] **Step 4: 통과 확인** — 같은 필터 → `CharacterManifestTests` 전부 PASS(기존 + 5).

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Characters/CharacterManifest.cs Assets/Tests/EditMode/Characters/CharacterManifestTests.cs
git commit -m "feat(client): 매니페스트 emotionImages 5슬롯 — 정규화·검증·왕복"
```

---

## Task 3: `CharacterEmotionImageStore` — 파일 복사/정리/삭제

**Files:** Create `Assets/Scripts/ProjectLucia/Characters/CharacterEmotionImageStore.cs`; Test `Assets/Tests/EditMode/Characters/CharacterEmotionImageStoreTests.cs`

- [ ] **Step 1: 실패 테스트 작성**

```csharp
using System.IO;
using NUnit.Framework;

namespace ProjectLucia.Characters.Tests
{
    public class CharacterEmotionImageStoreTests
    {
        string _root, _charDir, _srcDir;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "lucia-emostore-" + System.Guid.NewGuid().ToString("N"));
            _charDir = Path.Combine(_root, "Characters", "Foo");
            _srcDir = Path.Combine(_root, "src");
            Directory.CreateDirectory(_charDir); Directory.CreateDirectory(_srcDir);
        }

        [TearDown]
        public void TearDown() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        string MakeSrc(string name, byte[] bytes = null)
        {
            var p = Path.Combine(_srcDir, name);
            File.WriteAllBytes(p, bytes ?? new byte[] { 1, 2, 3 });
            return p;
        }

        [Test]
        public void Assign_CopiesIntoEmotionDir_ReturnsRelativePath()
        {
            var src = MakeSrc("face.PNG", new byte[] { 9, 8, 7 });
            Assert.IsTrue(CharacterEmotionImageStore.Assign(_charDir, EmotionImageSlots.Happy, src, out var rel, out var err), err);
            Assert.AreEqual("emotion/Happy.png", rel);
            var dst = Path.Combine(_charDir, "emotion", "Happy.png");
            Assert.IsTrue(File.Exists(dst));
            CollectionAssert.AreEqual(new byte[] { 9, 8, 7 }, File.ReadAllBytes(dst));
            Assert.IsTrue(File.Exists(src), "원본은 남는다");
        }

        [Test]
        public void Assign_ReplacesOtherExtensionOfSameSlot()
        {
            Assert.IsTrue(CharacterEmotionImageStore.Assign(_charDir, EmotionImageSlots.Sad, MakeSrc("a.png"), out _, out _));
            Assert.IsTrue(CharacterEmotionImageStore.Assign(_charDir, EmotionImageSlots.Sad, MakeSrc("b.jpg"), out var rel, out _));
            Assert.AreEqual("emotion/Sad.jpg", rel);
            Assert.IsFalse(File.Exists(Path.Combine(_charDir, "emotion", "Sad.png")), "같은 슬롯의 옛 확장자 잔재는 지운다");
            Assert.IsTrue(File.Exists(Path.Combine(_charDir, "emotion", "Sad.jpg")));
        }

        [Test]
        public void Assign_LeavesOtherSlotsAlone()
        {
            Assert.IsTrue(CharacterEmotionImageStore.Assign(_charDir, EmotionImageSlots.Idle, MakeSrc("i.png"), out _, out _));
            Assert.IsTrue(CharacterEmotionImageStore.Assign(_charDir, EmotionImageSlots.Angry, MakeSrc("a.png"), out _, out _));
            Assert.IsTrue(File.Exists(Path.Combine(_charDir, "emotion", "Idle.png")));
            Assert.IsTrue(File.Exists(Path.Combine(_charDir, "emotion", "Angry.png")));
        }

        [Test]
        public void Assign_RejectsBadExtension_MissingSource_UnknownSlot()
        {
            Assert.IsFalse(CharacterEmotionImageStore.Assign(_charDir, EmotionImageSlots.Idle, MakeSrc("x.gif"), out var rel, out var err));
            Assert.AreEqual("", rel); StringAssert.Contains("PNG/JPG", err);
            Assert.IsFalse(CharacterEmotionImageStore.Assign(_charDir, EmotionImageSlots.Idle, Path.Combine(_srcDir, "nope.png"), out _, out err));
            StringAssert.Contains("찾을 수 없습니다", err);
            Assert.IsFalse(CharacterEmotionImageStore.Assign(_charDir, "Bogus", MakeSrc("y.png"), out _, out err));
            StringAssert.Contains("슬롯", err);
            Assert.IsFalse(Directory.Exists(Path.Combine(_charDir, "emotion")), "실패 경로에서는 아무것도 만들지 않는다");
        }

        [Test]
        public void Assign_SourceIsAlreadyDestination_IsNoOpSuccess()
        {
            Assert.IsTrue(CharacterEmotionImageStore.Assign(_charDir, EmotionImageSlots.Idle, MakeSrc("i.png", new byte[] { 5 }), out var rel, out _));
            var dst = Path.Combine(_charDir, "emotion", "Idle.png");
            Assert.IsTrue(CharacterEmotionImageStore.Assign(_charDir, EmotionImageSlots.Idle, dst, out var rel2, out var err), err);
            Assert.AreEqual(rel, rel2);
            CollectionAssert.AreEqual(new byte[] { 5 }, File.ReadAllBytes(dst));
        }

        [Test]
        public void Reset_DeletesOnlyManagedFile()
        {
            Assert.IsTrue(CharacterEmotionImageStore.Assign(_charDir, EmotionImageSlots.Happy, MakeSrc("h.png"), out var rel, out _));
            Assert.IsTrue(CharacterEmotionImageStore.Reset(_charDir, EmotionImageSlots.Happy, rel));
            Assert.IsFalse(File.Exists(Path.Combine(_charDir, "emotion", "Happy.png")));
            Assert.IsFalse(CharacterEmotionImageStore.Reset(_charDir, EmotionImageSlots.Happy, rel), "이미 없으면 false");
        }

        [Test]
        public void Reset_IgnoresHandMappedOrForeignPaths()
        {
            var custom = Path.Combine(_charDir, "art", "my.png"); Directory.CreateDirectory(Path.GetDirectoryName(custom)); File.WriteAllBytes(custom, new byte[] { 1 });
            Assert.IsFalse(CharacterEmotionImageStore.Reset(_charDir, EmotionImageSlots.Happy, "art/my.png"));
            Assert.IsTrue(File.Exists(custom), "손으로 매핑한 파일은 지우지 않는다");
            var other = Path.Combine(_charDir, "emotion", "Sad.png"); Directory.CreateDirectory(Path.GetDirectoryName(other)); File.WriteAllBytes(other, new byte[] { 1 });
            Assert.IsFalse(CharacterEmotionImageStore.Reset(_charDir, EmotionImageSlots.Happy, "emotion/Sad.png"), "다른 슬롯 파일도 지우지 않는다");
            Assert.IsTrue(File.Exists(other));
            Assert.IsFalse(CharacterEmotionImageStore.Reset(_charDir, EmotionImageSlots.Happy, "../emotion/Happy.png"));
            Assert.IsFalse(CharacterEmotionImageStore.Reset(_charDir, EmotionImageSlots.Happy, ""));
            Assert.IsFalse(CharacterEmotionImageStore.Reset(_charDir, EmotionImageSlots.Happy, null));
        }

        [Test]
        public void IsAllowedExtension_CaseInsensitive()
        {
            Assert.IsTrue(CharacterEmotionImageStore.IsAllowedExtension("a.PNG"));
            Assert.IsTrue(CharacterEmotionImageStore.IsAllowedExtension("a.jpeg"));
            Assert.IsFalse(CharacterEmotionImageStore.IsAllowedExtension("a.webp"));
            Assert.IsFalse(CharacterEmotionImageStore.IsAllowedExtension(null));
        }
    }
}
```

- [ ] **Step 2: 실패 확인** — `-testFilter "ProjectLucia.Characters.Tests.CharacterEmotionImageStoreTests"` → 컴파일 오류.

- [ ] **Step 3: 구현**

```csharp
using System;
using System.IO;
using UnityEngine;

namespace ProjectLucia.Characters
{
    /// <summary>
    /// 감정 이미지 파일 저장소(스펙 2026-08-16 §3.3) — 캐릭터 폴더의 emotion/&lt;slot&gt;.&lt;ext&gt; 복사·정리·삭제.
    /// 순수 IO(Unity 오브젝트 무관). 실패는 bool + error로 돌려주고 예외를 UI로 흘리지 않는다.
    /// </summary>
    public static class CharacterEmotionImageStore
    {
        public const string DirName = "emotion";
        public static readonly string[] AllowedExtensions = { ".png", ".jpg", ".jpeg" };

        public static bool IsAllowedExtension(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            var ext = Path.GetExtension(path).ToLowerInvariant();
            return Array.IndexOf(AllowedExtensions, ext) >= 0;
        }

        /// <summary>
        /// srcPath를 characterDir/emotion/&lt;slot&gt;&lt;ext&gt;로 복사(덮어쓰기)하고 같은 슬롯의 다른 확장자 잔재를 지운다.
        /// 원본이 이미 대상 자체면 복사를 건너뛴다. relPath = "emotion/&lt;slot&gt;&lt;ext&gt;"('/' 구분자).
        /// </summary>
        public static bool Assign(string characterDir, string slot, string srcPath, out string relPath, out string error)
        {
            relPath = ""; error = "";
            if (!EmotionImageSlots.IsValid(slot)) { error = "알 수 없는 슬롯: " + slot; return false; }
            if (string.IsNullOrWhiteSpace(srcPath) || !File.Exists(srcPath)) { error = "파일을 찾을 수 없습니다: " + srcPath; return false; }
            if (!IsAllowedExtension(srcPath)) { error = "PNG/JPG 파일만 사용할 수 있습니다: " + Path.GetFileName(srcPath); return false; }

            var ext = Path.GetExtension(srcPath).ToLowerInvariant();
            var dir = Path.Combine(characterDir, DirName);
            var dst = Path.Combine(dir, slot + ext);
            bool same;
            try { same = string.Equals(Path.GetFullPath(srcPath), Path.GetFullPath(dst), StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { same = false; }
            try
            {
                Directory.CreateDirectory(dir);
                if (!same) File.Copy(srcPath, dst, true);
            }
            catch (Exception e)
            {
                error = "복사 실패: " + e.Message;
                if (!same) { try { if (File.Exists(dst)) File.Delete(dst); } catch (Exception) { /* 부분 산출물 정리 실패 무시 */ } }
                return false;
            }
            // 같은 슬롯의 다른 확장자 잔재 — 실패해도 지정 자체는 성공(경고만).
            foreach (var other in AllowedExtensions)
            {
                if (other == ext) continue;
                var stale = Path.Combine(dir, slot + other);
                try { if (File.Exists(stale)) File.Delete(stale); }
                catch (Exception e) { Debug.LogWarning($"[EmotionImageStore] 잔재 삭제 실패({stale}): {e.Message}"); }
            }
            relPath = DirName + "/" + slot + ext;
            return true;
        }

        /// <summary>
        /// 저장소가 관리하는 파일(emotion/&lt;slot&gt;.&lt;허용확장자&gt;)만 삭제한다 — 손으로 매핑한 다른 경로·다른 슬롯 파일은 건드리지 않는다.
        /// 실제로 파일을 지웠을 때만 true.
        /// </summary>
        public static bool Reset(string characterDir, string slot, string relPath)
        {
            if (string.IsNullOrEmpty(relPath) || !EmotionImageSlots.IsValid(slot)) return false;
            var norm = CharacterPaths.NormalizeRelative(relPath);
            if (!norm.StartsWith(DirName + "/" + slot + ".", StringComparison.OrdinalIgnoreCase)) return false;
            if (!IsAllowedExtension(norm)) return false;
            if (norm.IndexOf('/', DirName.Length + 1) >= 0) return false;   // emotion/ 바로 아래 파일만
            var emotionDir = Path.Combine(characterDir, DirName);
            var full = Path.Combine(characterDir, norm.Replace('/', Path.DirectorySeparatorChar));
            if (!CharacterPaths.IsInside(emotionDir, full)) return false;
            try
            {
                if (!File.Exists(full)) return false;
                File.Delete(full);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[EmotionImageStore] 삭제 실패({full}): {e.Message}");
                return false;
            }
        }
    }
}
```

- [ ] **Step 4: 통과 확인** — 같은 필터 → 8건 PASS.

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Characters/CharacterEmotionImageStore.cs Assets/Scripts/ProjectLucia/Characters/CharacterEmotionImageStore.cs.meta Assets/Tests/EditMode/Characters/CharacterEmotionImageStoreTests.cs Assets/Tests/EditMode/Characters/CharacterEmotionImageStoreTests.cs.meta
git commit -m "feat(client): 감정 이미지 파일 저장소 — emotion/<slot>.<ext> 복사·잔재 정리·관리 파일만 삭제"
```

---

## Task 4: 로더 — `CharacterEmotionImageLoader` + `LoadedCharacter.EmotionImages` + `CharacterLoader` 로드/재로드

**Files:** Create `Assets/Scripts/ProjectLucia/Characters/CharacterEmotionImageLoader.cs`; Modify `Assets/Scripts/ProjectLucia/Characters/CharacterLoader.cs`; Test `Assets/Tests/EditMode/Characters/CharacterEmotionImageLoaderTests.cs`(신규), `Assets/Tests/EditMode/Characters/CharacterLoaderTests.cs`(추가)

- [ ] **Step 1: 실패 테스트 작성** — 신규 파일:

```csharp
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
{
    public class CharacterEmotionImageLoaderTests
    {
        string _dir;

        [SetUp] public void SetUp() { _dir = Path.Combine(Path.GetTempPath(), "lucia-emoload-" + System.Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_dir); }
        [TearDown] public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        /// <summary>코드로 만든 w×h 단색 PNG(외부 픽스처 불필요).</summary>
        public static string WritePng(string path, int w, int h, Color32 color)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h]; for (int i = 0; i < px.Length; i++) px[i] = color;
            tex.SetPixels32(px); tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            return path;
        }

        [Test]
        public void TryLoad_Png_ReturnsSpriteWithSize()
        {
            var p = WritePng(Path.Combine(_dir, "a.png"), 8, 6, new Color32(255, 0, 0, 255));
            Assert.IsTrue(CharacterEmotionImageLoader.TryLoad(p, "Happy", out var tex, out var sprite, out var diag), diag);
            try
            {
                Assert.AreEqual(8, tex.width); Assert.AreEqual(6, tex.height);
                Assert.AreEqual(8f, sprite.rect.width); Assert.AreEqual(6f, sprite.rect.height);
                Assert.AreSame(tex, sprite.texture);
                Assert.AreEqual("", diag, "정상 크기면 진단 없음");
                StringAssert.Contains("Happy", tex.name);
            }
            finally { Object.DestroyImmediate(sprite); Object.DestroyImmediate(tex); }
        }

        [Test]
        public void TryLoad_CorruptBytes_Fails_NoLeak()
        {
            var p = Path.Combine(_dir, "bad.png"); File.WriteAllBytes(p, new byte[] { 1, 2, 3, 4, 5 });
            Assert.IsFalse(CharacterEmotionImageLoader.TryLoad(p, "Sad", out var tex, out var sprite, out var diag));
            Assert.IsTrue(tex == null); Assert.IsTrue(sprite == null);
            StringAssert.Contains("디코드 실패", diag); StringAssert.Contains("Sad", diag);
        }

        [Test]
        public void TryLoad_EmptyOrMissingFile_Fails()
        {
            var p = Path.Combine(_dir, "empty.png"); File.WriteAllBytes(p, new byte[0]);
            Assert.IsFalse(CharacterEmotionImageLoader.TryLoad(p, "Idle", out _, out _, out var diag));
            StringAssert.Contains("비어 있음", diag);
            Assert.IsFalse(CharacterEmotionImageLoader.TryLoad(Path.Combine(_dir, "nope.png"), "Idle", out _, out _, out diag));
            StringAssert.Contains("읽기 실패", diag);
        }
    }
}
```

`CharacterLoaderTests` 클래스에 추가(기존 `LoadLucia()` 헬퍼·`_runtime`·`_loaded` 사용):

```csharp
        [Test]
        public void Lucia_NoEmotionImages_ByDefault()
        {
            var c = LoadLucia();
            Assert.AreEqual(0, c.EmotionImages.Count, "기본 팩은 감정 이미지 없음(내장 폴백)");
        }

        [Test]
        public void EmotionImages_LoadedFromManifest_OwnedAndDisposed()
        {
            // 런타임 폴더에 Lucia를 준비한 뒤 매니페스트에 이미지 1장을 지정하고 로드한다.
            var lib = new CharacterLibrary(_runtime, LuciaPack.PackRoot);
            Assert.IsTrue(lib.EnsureDefault(out var err), err);
            var dir = Path.Combine(_runtime, "Characters", CharacterPaths.DefaultId);
            Directory.CreateDirectory(Path.Combine(dir, "emotion"));
            CharacterEmotionImageLoaderTests.WritePng(Path.Combine(dir, "emotion", "Happy.png"), 4, 4, new Color32(0, 255, 0, 255));
            Assert.IsTrue(CharacterManifest.TryLoad(dir, out var m, out err), err);
            m.SetEmotionImage(EmotionImageSlots.Happy, "emotion/Happy.png");
            m.SetEmotionImage(EmotionImageSlots.Sad, "emotion/Missing.png");      // 파일 없음 → Library.Get의 Validate가 비움
            m.SetEmotionImage(EmotionImageSlots.Angry, "../outside.png");         // 부재 파일(폴더 밖) → 마찬가지로 Validate가 비움
            Assert.IsTrue(m.Save(dir));
            var entry = lib.Get(CharacterPaths.DefaultId);
            var ctx = new LoaderContext { Parent = _parent.transform, LookCenter = _lookCenter.transform };
            Assert.IsTrue(CharacterLoader.TryLoadSync(entry, ctx, out _loaded, out var loadErr), loadErr);
            var c = _loaded;
            Assert.IsTrue(c.EmotionImages.ContainsKey(EmotionImageSlots.Happy));
            Assert.IsFalse(c.EmotionImages.ContainsKey(EmotionImageSlots.Sad));
            Assert.IsFalse(c.EmotionImages.ContainsKey(EmotionImageSlots.Angry));
            var sprite = c.EmotionImages[EmotionImageSlots.Happy];
            Assert.AreEqual(4f, sprite.rect.width);
            Assert.IsTrue(entry.Warnings.Exists(w => w.Contains("감정 이미지 파일 없음(Sad)")), string.Join("|", entry.Warnings));
            Assert.AreEqual("", entry.Manifest.EmotionImageFor(EmotionImageSlots.Sad), "Validate가 슬롯을 비운다");
            var tex = sprite.texture;
            c.Dispose(); _loaded = null;
            Assert.IsTrue(sprite == null, "Dispose 후 스프라이트 파괴");
            Assert.IsTrue(tex == null, "Dispose 후 텍스처 파괴");
            Assert.AreEqual(0, c.EmotionImages.Count);
        }

        [Test]
        public void ReloadEmotionImage_ReplacesAndRemovesSingleSlot()
        {
            var c = LoadLucia();
            var dir = c.Entry.Dir;
            Directory.CreateDirectory(Path.Combine(dir, "emotion"));
            // 1) 빈 슬롯 → 이미지 지정
            CharacterEmotionImageLoaderTests.WritePng(Path.Combine(dir, "emotion", "Idle.png"), 3, 5, new Color32(0, 0, 255, 255));
            c.Manifest.SetEmotionImage(EmotionImageSlots.Idle, "emotion/Idle.png");
            Assert.IsTrue(CharacterLoader.ReloadEmotionImage(c, EmotionImageSlots.Idle, out var diag), diag);
            var first = c.EmotionImages[EmotionImageSlots.Idle]; var firstTex = first.texture;
            Assert.AreEqual(3f, first.rect.width);
            // 2) 같은 슬롯 교체 → 옛 스프라이트/텍스처 파괴
            CharacterEmotionImageLoaderTests.WritePng(Path.Combine(dir, "emotion", "Idle.png"), 7, 7, new Color32(0, 0, 255, 255));
            Assert.IsTrue(CharacterLoader.ReloadEmotionImage(c, EmotionImageSlots.Idle, out diag), diag);
            Assert.IsTrue(first == null); Assert.IsTrue(firstTex == null);
            Assert.AreEqual(7f, c.EmotionImages[EmotionImageSlots.Idle].rect.width);
            // 3) 슬롯 비움 → 항목 제거
            var second = c.EmotionImages[EmotionImageSlots.Idle];
            c.Manifest.SetEmotionImage(EmotionImageSlots.Idle, "");
            Assert.IsTrue(CharacterLoader.ReloadEmotionImage(c, EmotionImageSlots.Idle, out diag), diag);
            Assert.IsFalse(c.EmotionImages.ContainsKey(EmotionImageSlots.Idle));
            Assert.IsTrue(second == null);
            // 4) 손상 파일 → false + 진단, 항목 없음
            File.WriteAllBytes(Path.Combine(dir, "emotion", "Idle.png"), new byte[] { 1, 2, 3 });
            c.Manifest.SetEmotionImage(EmotionImageSlots.Idle, "emotion/Idle.png");
            Assert.IsFalse(CharacterLoader.ReloadEmotionImage(c, EmotionImageSlots.Idle, out diag));
            StringAssert.Contains("디코드 실패", diag);
            Assert.IsFalse(c.EmotionImages.ContainsKey(EmotionImageSlots.Idle));
            // 5) 폴더 밖 실존 파일(경로 탈출) → 거부 + 진단, 항목 없음(Validate를 거치지 않는 재로드 경로에서만 검증 가능)
            CharacterEmotionImageLoaderTests.WritePng(Path.Combine(_runtime, "outside.png"), 2, 2, new Color32(1, 1, 1, 255));
            c.Manifest.SetEmotionImage(EmotionImageSlots.Idle, "../../outside.png");   // dir = <_runtime>/Characters/Lucia
            Assert.IsFalse(CharacterLoader.ReloadEmotionImage(c, EmotionImageSlots.Idle, out diag));
            StringAssert.Contains("캐릭터 폴더 밖", diag);
            Assert.IsFalse(c.EmotionImages.ContainsKey(EmotionImageSlots.Idle));
            // 6) 잘못된 슬롯/널
            Assert.IsFalse(CharacterLoader.ReloadEmotionImage(c, "Bogus", out _));
            Assert.IsFalse(CharacterLoader.ReloadEmotionImage(null, EmotionImageSlots.Idle, out _));
        }
```

- [ ] **Step 2: 실패 확인** — `-testFilter "ProjectLucia.Characters.Tests.CharacterEmotionImageLoaderTests|ProjectLucia.Characters.Tests.CharacterLoaderTests"` → 컴파일 오류.

- [ ] **Step 3: 구현** — 신규 `CharacterEmotionImageLoader.cs`:

```csharp
using System;
using System.IO;
using UnityEngine;

namespace ProjectLucia.Characters
{
    /// <summary>
    /// 감정 이미지 파일 → Texture2D → Sprite(스펙 2026-08-16 §3.4). 알파 팽창은 하지 않는다 —
    /// UI Image는 Cubism 셰이더가 아니라 흰 테두리 함정과 무관. TextureQuality 옵션도 적용하지 않는다(소형·UI 전용).
    /// </summary>
    public static class CharacterEmotionImageLoader
    {
        /// <summary>한 변이 이 값을 넘으면 로드는 하되 진단 경고 1줄.</summary>
        public const int WarnSize = 4096;

        public static bool TryLoad(string fullPath, string slot, out Texture2D texture, out Sprite sprite, out string diag)
        {
            texture = null; sprite = null; diag = "";
            byte[] bytes;
            try { bytes = File.ReadAllBytes(fullPath); }
            catch (Exception e) { diag = $"감정 이미지 읽기 실패({slot}): {e.Message}"; return false; }
            if (bytes == null || bytes.Length == 0) { diag = $"감정 이미지가 비어 있음({slot}): {Path.GetFileName(fullPath)}"; return false; }

            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            bool ok;
            try { ok = tex.LoadImage(bytes, true); }
            catch (Exception) { ok = false; }
            if (!ok)
            {
                LoadedCharacter.SafeDestroy(tex);
                diag = $"감정 이미지 디코드 실패({slot}): {Path.GetFileName(fullPath)}";
                return false;
            }
            tex.name = "EmotionImage_" + slot;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            sp.name = tex.name;
            texture = tex; sprite = sp;
            if (tex.width > WarnSize || tex.height > WarnSize)
                diag = $"감정 이미지가 큼({slot}): {tex.width}x{tex.height} — {WarnSize} 이하 권장";
            return true;
        }
    }
}
```

`CharacterLoader.cs` — `LoadedCharacter`에 필드·정리 추가(`Motions` 선언 아래, `Dispose` 안):
```csharp
        /// <summary>감정 이미지(말풍선·채팅 프로필) — 슬롯 이름(EmotionImageSlots) 키. 없는 슬롯 = 내장 폴백.</summary>
        public readonly Dictionary<string, Sprite> EmotionImages = new Dictionary<string, Sprite>(StringComparer.Ordinal);
```
`Dispose()`의 `Owned.Clear();` 뒤에:
```csharp
            EmotionImages.Clear();
```

`LoadSteps` — 배선 `try/catch` 블록 뒤, `done(loaded, "");` 바로 앞에:
```csharp
            // 3) 감정 이미지(말풍선·채팅 프로필) — 실패는 슬롯 단위 진단, 캐릭터 로드는 계속.
            foreach (var slot in EmotionImageSlots.All) LoadEmotionImage(loaded, dir, manifest, slot, loaded.Diagnostics);
```

`RebuildMotions` 아래에 추가:
```csharp
        /// <summary>
        /// 슬롯 1개 로드(기존 항목은 먼저 파괴·Owned에서 제거). 빈 슬롯/성공이면 true, 로드 거부·실패면 false + diag 1줄.
        /// 경로 탈출(캐릭터 폴더 밖)은 거부한다(스펙 §3.2).
        /// </summary>
        static bool LoadEmotionImage(LoadedCharacter c, string dir, CharacterManifest m, string slot, List<string> diag)
        {
            if (c.EmotionImages.TryGetValue(slot, out var old))
            {
                c.EmotionImages.Remove(slot);
                if (old != null)
                {
                    var oldTex = old.texture;
                    c.Owned.Remove(old); LoadedCharacter.SafeDestroy(old);
                    if (oldTex != null) { c.Owned.Remove(oldTex); LoadedCharacter.SafeDestroy(oldTex); }
                }
            }
            var file = m.EmotionImageFor(slot);
            if (string.IsNullOrEmpty(file)) return true;
            var full = SafeFullPath(Path.Combine(dir, file));
            if (!CharacterPaths.IsInside(dir, full)) { diag?.Add($"감정 이미지 경로가 캐릭터 폴더 밖({slot}): {file}"); return false; }
            if (!File.Exists(full)) { diag?.Add($"감정 이미지 파일 없음({slot}): {file}"); return false; }
            if (!CharacterEmotionImageLoader.TryLoad(full, slot, out var tex, out var sprite, out var d)) { diag?.Add(d); return false; }
            c.Owned.Add(tex); c.Owned.Add(sprite);
            c.EmotionImages[slot] = sprite;
            if (!string.IsNullOrEmpty(d)) diag?.Add(d);
            return true;
        }

        /// <summary>
        /// 설정 카드에서 슬롯 변경/비움 시 — 모델 재로드 없이 그 슬롯만 다시 읽는다. 진단은 c.Diagnostics에 쌓지 않고
        /// 반환값으로만 돌려준다(카드가 상태줄에 표시). 빈 슬롯은 항목 제거 후 true.
        /// </summary>
        public static bool ReloadEmotionImage(LoadedCharacter c, string slot, out string diag)
        {
            diag = "";
            if (c == null || c.Entry == null || c.Manifest == null || !EmotionImageSlots.IsValid(slot)) return false;
            var list = new List<string>();
            bool ok = LoadEmotionImage(c, c.Entry.Dir, c.Manifest, slot, list);
            diag = list.Count > 0 ? string.Join(" | ", list) : "";
            return ok;
        }
```

- [ ] **Step 4: 통과 확인** — 같은 필터 → 신규 3 + 로더 3 PASS, 기존 로더 테스트 유지. (만약 `TryLoad_CorruptBytes`가 실패하며 `LoadImage`가 손상 바이트에 true를 돌려주는 것으로 확인되면 — 이 Unity 버전이 8×8 물음표 텍스처를 만드는 경우 — `TryLoad`에서 `LoadImage` 뒤에 `tex.width == 8 && tex.height == 8 && bytes.Length < 64`를 추가로 실패로 다루지 말고, PNG/JPEG 시그니처(`89 50 4E 47` / `FF D8 FF`) 사전 검사를 `LoadImage` 앞에 넣어 거부한다. 실측 후 어느 쪽이었는지 검증 기록에 남긴다.)

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Characters/CharacterEmotionImageLoader.cs Assets/Scripts/ProjectLucia/Characters/CharacterEmotionImageLoader.cs.meta Assets/Scripts/ProjectLucia/Characters/CharacterLoader.cs Assets/Tests/EditMode/Characters/CharacterEmotionImageLoaderTests.cs Assets/Tests/EditMode/Characters/CharacterEmotionImageLoaderTests.cs.meta Assets/Tests/EditMode/Characters/CharacterLoaderTests.cs
git commit -m "feat(client): 캐릭터 로드 시 감정 이미지 5슬롯 로드 + 슬롯 단위 재로드(ReloadEmotionImage)"
```

---

## Task 5: `CharacterHost.EmotionImageChanged` 이벤트

**Files:** Modify `Assets/Scripts/ProjectLucia/Characters/CharacterHost.cs`; Test `Assets/Tests/EditMode/Characters/CharacterHostTests.cs`(추가)

- [ ] **Step 1: 실패 테스트 추가** — `CharacterHostTests` 클래스에:

```csharp
        [Test]
        public void NotifyEmotionImageChanged_RaisesPerHandler_IsolatesExceptions()
        {
            var got = new System.Collections.Generic.List<string>();
            _host.EmotionImageChanged += s => got.Add("a:" + s);
            _host.EmotionImageChanged += s => throw new InvalidOperationException("boom");
            _host.EmotionImageChanged += s => got.Add("b:" + s);
            LogAssert.Expect(LogType.Exception, new Regex("boom"));
            _host.NotifyEmotionImageChanged(EmotionImageSlots.Happy);
            CollectionAssert.AreEqual(new[] { "a:Happy", "b:Happy" }, got);
            _host.NotifyEmotionImageChanged(null);   // 널도 예외 없이 통과(핸들러가 걸러야 한다)
        }
```

- [ ] **Step 2: 실패 확인** — `-testFilter "ProjectLucia.Characters.Tests.CharacterHostTests"` → 컴파일 오류(`EmotionImageChanged` 없음).

- [ ] **Step 3: 구현** — `CharacterHost.cs`, `CharacterChanged` 이벤트 선언 아래에:

```csharp
        /// <summary>
        /// 감정 이미지 슬롯이 바뀐 뒤(파일·매니페스트·LoadedCharacter.EmotionImages 모두 갱신 완료) 발행. 인자 = 슬롯 이름.
        /// 설정 카드가 NotifyEmotionImageChanged로 쏜다. 캐릭터 교체 자체는 CharacterChanged로 충분(전 슬롯이 바뀜).
        /// </summary>
        public event Action<string> EmotionImageChanged;

        /// <summary>핸들러별 격리 발행 — RaiseCharacterChanged와 동일 규약.</summary>
        public void NotifyEmotionImageChanged(string slot)
        {
            var handlers = EmotionImageChanged;
            if (handlers == null) return;
            var list = handlers.GetInvocationList();
            for (int i = 0; i < list.Length; i++)
            {
                try { ((Action<string>)list[i])(slot); }
                catch (Exception e) { Debug.LogException(e); }
            }
        }
```

- [ ] **Step 4: 통과 확인** — 같은 필터 → PASS.

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Characters/CharacterHost.cs Assets/Tests/EditMode/Characters/CharacterHostTests.cs
git commit -m "feat(client): CharacterHost.EmotionImageChanged 슬롯 변경 이벤트(핸들러 격리)"
```

---

## Task 6: `EmotionImageResolver` — 캐릭터 이미지 → 내장 폴백

**Files:** Create `Assets/Scripts/ProjectLucia/Characters/Ui/EmotionImageResolver.cs`; Test `Assets/Tests/EditMode/Characters/EmotionImageResolverTests.cs`

- [ ] **Step 1: 실패 테스트 작성**

```csharp
using System.Collections.Generic;
using NUnit.Framework;
using ProjectLucia.Characters.Ui;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
{
    public class EmotionImageResolverTests
    {
        readonly List<Object> _trash = new List<Object>();

        Sprite MakeSprite(string name)
        {
            var tex = new Texture2D(2, 2); var sp = Sprite.Create(tex, new Rect(0, 0, 2, 2), Vector2.one * 0.5f); sp.name = name;
            _trash.Add(tex); _trash.Add(sp); return sp;
        }

        [TearDown] public void TearDown() { foreach (var o in _trash) if (o != null) Object.DestroyImmediate(o); _trash.Clear(); }

        [Test]
        public void Resolve_PrefersCharacterImage_ElseBuiltInByIndex()
        {
            var builtIn = new List<Sprite> { MakeSprite("b0"), MakeSprite("b1"), MakeSprite("b2"), MakeSprite("b3"), MakeSprite("b4") };
            var c = new LoadedCharacter();
            c.EmotionImages[EmotionImageSlots.Happy] = MakeSprite("custom-happy");
            Assert.AreEqual("custom-happy", EmotionImageResolver.Resolve(c, builtIn, EmotionImageSlots.Happy).name);
            Assert.AreEqual("b2", EmotionImageResolver.Resolve(c, builtIn, EmotionImageSlots.Sad).name);
            Assert.AreEqual("b4", EmotionImageResolver.Resolve(c, builtIn, EmotionImageSlots.Loading).name);
            Assert.AreEqual("b0", EmotionImageResolver.Resolve(null, builtIn, EmotionImageSlots.Idle).name, "캐릭터 없음 → 내장");
        }

        [Test]
        public void Resolve_DestroyedCharacterSprite_FallsBackToBuiltIn()
        {
            var builtIn = new List<Sprite> { MakeSprite("b0"), MakeSprite("b1"), MakeSprite("b2"), MakeSprite("b3"), MakeSprite("b4") };
            var c = new LoadedCharacter();
            var dead = MakeSprite("dead"); c.EmotionImages[EmotionImageSlots.Angry] = dead;
            Object.DestroyImmediate(dead);
            Assert.AreEqual("b3", EmotionImageResolver.Resolve(c, builtIn, EmotionImageSlots.Angry).name);
        }

        [Test]
        public void Resolve_NoBuiltInOrUnknownSlot_ReturnsNull()
        {
            var c = new LoadedCharacter();
            Assert.IsNull(EmotionImageResolver.Resolve(c, null, EmotionImageSlots.Idle));
            Assert.IsNull(EmotionImageResolver.Resolve(c, new List<Sprite>(), EmotionImageSlots.Idle));
            Assert.IsNull(EmotionImageResolver.Resolve(c, new List<Sprite> { MakeSprite("b0") }, EmotionImageSlots.Happy), "내장 리스트가 짧으면 null");
            Assert.IsNull(EmotionImageResolver.Resolve(c, new List<Sprite> { MakeSprite("b0") }, "Bogus"));
            Assert.IsNull(EmotionImageResolver.Resolve(c, new List<Sprite> { MakeSprite("b0") }, null));
        }
    }
}
```

- [ ] **Step 2: 실패 확인** — `-testFilter "ProjectLucia.Characters.Tests.EmotionImageResolverTests"` → 컴파일 오류.

- [ ] **Step 3: 구현**

```csharp
using System.Collections.Generic;
using UnityEngine;

namespace ProjectLucia.Characters.Ui
{
    /// <summary>
    /// 감정 이미지 결정(스펙 2026-08-16 §4.1): 현재 캐릭터의 슬롯 이미지 → 없으면 내장 리스트(LogController.emotionSprite,
    /// EmotionImageSlots.All 순서)의 같은 슬롯. 말풍선·채팅 프로필·설정 카드 썸네일이 전부 이것 하나를 쓴다.
    /// </summary>
    public static class EmotionImageResolver
    {
        public static Sprite Resolve(LoadedCharacter character, IReadOnlyList<Sprite> builtIn, string slot)
        {
            if (string.IsNullOrEmpty(slot)) return null;
            // 파괴된 스프라이트는 Unity의 == 오버로드가 null로 본다 → 폴백.
            if (character != null && character.EmotionImages.TryGetValue(slot, out var custom) && custom != null) return custom;
            int i = EmotionImageSlots.BuiltInIndex(slot);
            if (builtIn == null || i < 0 || i >= builtIn.Count) return null;
            return builtIn[i];
        }
    }
}
```

- [ ] **Step 4: 통과 확인** — 3건 PASS.

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Characters/Ui/EmotionImageResolver.cs Assets/Scripts/ProjectLucia/Characters/Ui/EmotionImageResolver.cs.meta Assets/Tests/EditMode/Characters/EmotionImageResolverTests.cs Assets/Tests/EditMode/Characters/EmotionImageResolverTests.cs.meta
git commit -m "feat(client): EmotionImageResolver — 캐릭터 감정 이미지 우선, 내장 폴백"
```

---

## Task 7: 말풍선(`EmotialController`) — 리졸버·정비율·즉시 갱신

**Files:** Modify `Assets/Scripts/ProjectLucia/Live2D/EmotialController.cs`

(Assembly-CSharp 영역이라 EditMode 테스트 없음 — 컴파일 + 스모크. 순수 로직은 Task 1·6 테스트가 덮는다.)

- [ ] **Step 1: 대응표 제거·리졸버 사용** — `using ProjectLucia.Characters.Ui;` 추가. `EmotionMapBalloon` 딕셔너리(정적 필드 전체)를 삭제. `_pendingEmotion` 선언 아래에 필드 추가:

```csharp
        private string _lastBalloonSlot;  // 마지막으로 말풍선에 띄운 슬롯 — 슬롯 이미지 변경/캐릭터 교체 시 즉시 갱신 근거
```

- [ ] **Step 2: 표시 로직 교체** — `UpdateLive2DExpression`에서 `if (string.IsNullOrEmpty(emotion) || !S.Current.character.thinkBalloon || _panelManager == null) return;` 이후 블록 전체를 다음으로 교체:

```csharp
            var balloonSlot = EmotionImageSlots.SlotFor(emotion);
            bool blocked = _panelManager.Panels[(int)UISettingEnums.PanelsEnum.SettingPanel].activeSelf
                        || _panelManager.Panels[(int)UISettingEnums.PanelsEnum.LOGPanel].activeSelf;
            var think = _panelManager.Panels[(int)UISettingEnums.PanelsEnum.ThinkPanel];
            if (!blocked)
            {
                think.SetActive(true);
                _lastBalloonSlot = balloonSlot;
                ApplyBalloonSprite(balloonSlot);
            }
            else think.SetActive(false);
```

`ClearExpression` 위에 헬퍼 추가:
```csharp
        // ── 말풍선 이미지 ────────────────────────────────────────────────
        /// <summary>현재 캐릭터의 슬롯 이미지 → 없으면 내장(LogController.EmotionSprite) — EmotionImageResolver 단일 경로.</summary>
        void ApplyBalloonSprite(string slot)
        {
            if (thinkBalloonImage == null || _logController == null) return;
            var sprite = EmotionImageResolver.Resolve(_character, _logController.EmotionSprite, slot);
            if (sprite != null) thinkBalloonImage.sprite = sprite;
        }

        bool IsThinkPanelActive()
            => _panelManager != null && _panelManager.Panels[(int)UISettingEnums.PanelsEnum.ThinkPanel].activeSelf;

        /// <summary>설정 카드에서 슬롯 이미지가 바뀜 — 그 슬롯을 표시 중이면 즉시 갈아 끼운다.</summary>
        void OnEmotionImageChanged(string slot)
        {
            if (string.IsNullOrEmpty(slot) || slot != _lastBalloonSlot) return;
            if (IsThinkPanelActive()) ApplyBalloonSprite(slot);
        }
```

- [ ] **Step 3: 구독·정비율·재바인드** — `Awake` 끝에:
```csharp
            // 씬의 ThinkCharacterImage는 preserveAspect=false(256×256) — 임의 비율의 사용자 이미지가 늘어난다.
            // 내장 루시아(614×543)도 그동안 가로로 늘어져 있었으므로 폭이 살짝 줄어 보인다(스펙 §4.2, 스모크 §8-3).
            if (thinkBalloonImage != null) thinkBalloonImage.preserveAspect = true;
```
`Start`의 `_host.CharacterChanged += Bind;` 아래에 `_host.EmotionImageChanged += OnEmotionImageChanged;`. `OnDestroy`를 다음으로 교체:
```csharp
        private void OnDestroy()
        {
            if (_host == null) return;
            _host.CharacterChanged -= Bind;
            _host.EmotionImageChanged -= OnEmotionImageChanged;
        }
```
`Bind`를 다음으로 교체(캐릭터 교체 시 표시 중인 말풍선을 새 캐릭터 얼굴로):
```csharp
        public void Bind(LoadedCharacter character)
        {
            _character = character;
            if (_pendingEmotion != null && IsReady) { var e = _pendingEmotion; _pendingEmotion = null; UpdateLive2DExpression(e); }
            if (_lastBalloonSlot != null && IsThinkPanelActive()) ApplyBalloonSprite(_lastBalloonSlot);
        }
```

- [ ] **Step 4: 컴파일 확인** — 컴파일 배치 실행, 로그에 `error CS` 0건. (`Live2DEnums.ThinkBalloonEnum` 참조가 이 파일에서 사라졌는지 `grep -n ThinkBalloonEnum Assets/Scripts/ProjectLucia/Live2D/EmotialController.cs` → 0건.)

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Live2D/EmotialController.cs
git commit -m "feat(client): 감정 말풍선을 캐릭터별 감정 이미지로 — 리졸버·정비율·슬롯 변경 즉시 갱신"
```

---

## Task 8: 채팅 프로필(`LogController`·`ChatRow`) + 죽은 enum 삭제

**Files:** Modify `Assets/Scripts/ProjectLucia/GUI/LogController.cs`, `Assets/Scripts/ProjectLucia/GUI/ChatRowBuilder.cs`, `Assets/Scripts/ProjectLucia/Status/UISettingEnums.cs`

- [ ] **Step 1: `ChatRow.EmotionSlot`** — `ChatRowBuilder.cs`의 `ChatRow` 클래스, `public bool FeedbackApplied;` 아래에:
```csharp
        /// <summary>어시스턴트 행이 쓰는 감정 이미지 슬롯(EmotionImageSlots) — 캐릭터/슬롯 이미지 변경 시 재대입 근거(사용자 행 null).</summary>
        public string EmotionSlot;
```

- [ ] **Step 2: `LogController` 리졸버·구독** — 상단 `using`에 `using ProjectLucia.Characters;`, `using ProjectLucia.Characters.Ui;` 추가. Private Fields 구역(`_chatFont` 아래)에:
```csharp
        // 캐릭터 호스트 — 채팅 프로필 이미지를 현재 캐릭터의 감정 이미지로(UiRuntimeBootstrap이 AttachCharacterHost로 주입)
        private CharacterHost _characterHost;
```
`OnDestroy` 맨 앞에 `DetachCharacterHost();` 추가. Log Panel Control 구역 앞(`#region Log Panel Control` 위)에 메서드 추가:
```csharp
        #region Character Emotion Images (캐릭터 감정 이미지)

        /// <summary>호스트 연결 — 캐릭터 교체·슬롯 이미지 변경 시 떠 있는 행의 프로필을 즉시 갱신한다.</summary>
        public void AttachCharacterHost(CharacterHost host)
        {
            DetachCharacterHost();
            _characterHost = host;
            if (_characterHost == null) return;
            _characterHost.CharacterChanged += OnCharacterChangedForProfiles;
            _characterHost.EmotionImageChanged += OnEmotionImageChangedForProfiles;
        }

        private void DetachCharacterHost()
        {
            if (_characterHost == null) return;
            _characterHost.CharacterChanged -= OnCharacterChangedForProfiles;
            _characterHost.EmotionImageChanged -= OnEmotionImageChangedForProfiles;
            _characterHost = null;
        }

        private void OnCharacterChangedForProfiles(LoadedCharacter _) => RefreshProfiles();
        private void OnEmotionImageChangedForProfiles(string _) => RefreshProfiles();

        private Sprite ResolveProfile(string slot)
            => EmotionImageResolver.Resolve(_characterHost != null ? _characterHost.Current : null, emotionSprite, slot);

        /// <summary>
        /// 떠 있는 어시스턴트 행의 프로필 스프라이트를 슬롯 기준으로 다시 대입한다(로그 창이 닫혀 있으면 행이 없어 no-op).
        /// 로그 창은 열 때마다 서버에서 다시 받아 행을 새로 만들므로, 이 메서드는 "열어 둔 채 바뀐 경우"만 담당한다.
        /// </summary>
        public void RefreshProfiles()
        {
            if (chatContainer == null) return;
            foreach (var row in chatContainer.GetComponentsInChildren<ChatRow>(true))
            {
                if (row.IsUser || row.Profile == null) continue;
                var pic = row.Profile.Find("Picture")?.GetComponent<Image>();
                if (pic == null) continue;   // 생성 시 폴백조차 없던 행 — 새로 만들지 않는다
                var sprite = ResolveProfile(string.IsNullOrEmpty(row.EmotionSlot) ? EmotionImageSlots.Idle : row.EmotionSlot);
                if (sprite != null) pic.sprite = sprite;
            }
        }

        #endregion
```
`CreateSingleLogItem`의 프로필 선택 4줄(`Sprite profile = null;` ~ `profile = emotionSprite[profIndex];`)을 다음으로 교체:
```csharp
            var slot = EmotionImageSlots.ChatSlotFor(log.emotion);
            Sprite profile = ResolveProfile(slot);
```
그 아래 `var assistantRow = ChatRowBuilder.Build(...)` 다음 줄에:
```csharp
            var chatRow = assistantRow.GetComponent<ChatRow>();
            if (chatRow != null) chatRow.EmotionSlot = slot;
```
`EmotionProfile(string emotion)` 메서드(주석 포함)를 삭제.

- [ ] **Step 3: 죽은 enum 삭제** — `UISettingEnums.cs`의 `Live2DEnums` 안 `SpriteEnum`·`ThinkBalloonEnum` 두 enum(각 `/// <summary>` 포함)을 삭제하고 남는 클래스 본문은 기존 주석만 유지:
```csharp
    public static class Live2DEnums
    {
        // 구 Live2DList(Idle=-1 … Angry=3)는 캐릭터 교체 시스템(3단계)에서 삭제 —
        // 표정 인덱스는 매니페스트 슬롯 → LoadedCharacter.SlotToIndex가 결정하고,
        // "표정 없음"은 CurrentExpressionIndex = -1로 직접 표현한다.
        // 구 SpriteEnum(채팅 프로필)·ThinkBalloonEnum(말풍선)은 감정 이미지 슬롯(EmotionImageSlots)으로 통합·삭제(2026-08-16).
    }
```
`grep -rn "SpriteEnum\|ThinkBalloonEnum" Assets/Scripts --include=*.cs` → 0건 확인.

- [ ] **Step 4: 컴파일 확인** — 배치 컴파일, `error CS` 0건.

- [ ] **Step 5: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/GUI/LogController.cs Assets/Scripts/ProjectLucia/GUI/ChatRowBuilder.cs Assets/Scripts/ProjectLucia/Status/UISettingEnums.cs
git commit -m "feat(client): 채팅 로그 프로필을 캐릭터별 감정 이미지로 — 리졸버·행 슬롯 기억·즉시 갱신, 구 enum 2종 삭제"
```

---

## Task 9: 베이커 — `EmotionImageCard` 굽기 + SelfCheck + 재베이크

**Files:** Modify `Assets/Scripts/ProjectLucia/Editor/CharacterUiBaker.cs`; 산출 `Assets/Scenes/MainScene.unity`, `Assets/Prefabs/UiObject/MotionRow.prefab`, `Assets/Prefabs/UiObject/PartGroupRow.prefab`

- [ ] **Step 1: 상수·캡처 추가** — 상수 블록(`MapRowH` 아래)에:
```csharp
        const float EmotionRowH = 56f;     // 감정 이미지 슬롯 행(썸네일 48 + 여백)
        const float ThumbSize = 48f;
        const float HintFontSize = 13f;
        const float EmotionButtonW = 84f;
```
`static Sprite s_control; static TMP_FontAsset s_font;` 옆에 `static TMP_Text s_rowLabel;`. `Bake()`에서 `s_font = ...` 줄 다음에:
```csharp
            s_rowLabel = toggleRow.Find("Text (TMP)")?.GetComponent<TMP_Text>() ?? toggleRow.GetComponentInChildren<TMP_Text>(true) ?? throw new Exception("행 라벨 캡처 실패");
```

- [ ] **Step 2: 멱등 제거·카드 조립** — `DestroyIfExists(live2dContent, "CharacterCard");` 아래에 `DestroyIfExists(live2dContent, "EmotionImageCard");`. `AddStatusRow(card, "CharacterStatus");` 다음에:
```csharp
            // ①-2 감정 이미지 카드 — 캐릭터 카드 바로 아래(스펙 2026-08-16 §5.1). 즉시 반영·즉시 저장(Draft 무관).
            var emoCard = CloneCard(sizeCard, live2dContent, "EmotionImageCard", "감정 이미지");
            emoCard.SetSiblingIndex(card.GetSiblingIndex() + 1);
            AddHintRow(emoCard, "EmotionImageHint", "말풍선과 채팅 로그 프로필에 함께 쓰입니다. PNG/JPG, 투명 배경 권장. 비어 있으면 기본 이미지.");
            foreach (var slot in ProjectLucia.Characters.EmotionImageSlots.All)
                AddEmotionImageRow(emoCard, "Slot_" + slot, ProjectLucia.Characters.EmotionImageSlots.Label(slot));
            AddStatusRow(emoCard, "EmotionImageStatus");
```

- [ ] **Step 3: 헬퍼 추가** — `AddStatusRow` 아래에:
```csharp
        /// <summary>안내 문단(줄바꿈 허용, 회색 13px).</summary>
        static void AddHintRow(Transform card, string name, string text)
        {
            var row = NewUi(name, card); row.sizeDelta = new Vector2(398f, 44f);
            var le = row.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = 44f;
            var txt = NewText("Text", row, text, HintFontSize, UiTheme.TextSecondary); Stretch((RectTransform)txt.transform, new Vector2(16f, 0), new Vector2(-16f, 0));
            txt.alignment = TextAlignmentOptions.MidlineLeft; txt.textWrappingMode = TextWrappingModes.Normal; txt.overflowMode = TextOverflowModes.Overflow;
        }

        /// <summary>
        /// 감정 이미지 슬롯 행: [Thumb(48, 둥근 Surface 프레임)/Picture(정비율)] [Label 신축] [ChangeButton] [ResetButton].
        /// 설정 행 프리팹은 라벨+위젯 2열 구조라 재사용하지 않고 새로 만든다. 라벨 글꼴은 이웃 행(IsTouchMotion) 라벨에서 복사.
        /// </summary>
        static RectTransform AddEmotionImageRow(Transform card, string name, string label)
        {
            var row = NewUi(name, card); row.sizeDelta = new Vector2(398f, EmotionRowH);
            var le = row.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = EmotionRowH;
            var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(16, 16, 4, 4); hlg.spacing = 10f; hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;

            var frame = NewUi("Thumb", row); frame.sizeDelta = new Vector2(ThumbSize, ThumbSize);
            var fimg = frame.gameObject.AddComponent<Image>(); fimg.sprite = s_control; fimg.type = Image.Type.Sliced; fimg.color = UiTheme.Surface; fimg.raycastTarget = false;
            var fle = frame.gameObject.AddComponent<LayoutElement>(); fle.preferredWidth = ThumbSize; fle.preferredHeight = ThumbSize; fle.minWidth = ThumbSize; fle.minHeight = ThumbSize;
            var pic = NewUi("Picture", frame); Stretch(pic, new Vector2(3f, 3f), new Vector2(-3f, -3f));
            var pimg = pic.gameObject.AddComponent<Image>(); pimg.preserveAspect = true; pimg.raycastTarget = false;

            var lbl = NewText("Label", row, label, s_rowLabel.fontSize, s_rowLabel.color);
            lbl.enableAutoSizing = s_rowLabel.enableAutoSizing; lbl.fontSizeMin = s_rowLabel.fontSizeMin; lbl.fontSizeMax = s_rowLabel.fontSizeMax; lbl.fontStyle = s_rowLabel.fontStyle;
            lbl.alignment = TextAlignmentOptions.MidlineLeft;
            var lle = lbl.gameObject.AddComponent<LayoutElement>(); lle.flexibleWidth = 1f; lle.preferredHeight = ThumbSize;

            NewButton("ChangeButton", row, "변경", EmotionButtonW);
            NewButton("ResetButton", row, "기본으로", EmotionButtonW);
            return row;
        }
```

- [ ] **Step 4: SelfCheck·덤프 확장** — `SelfCheck(card, alert, win, pm)` 호출을 `SelfCheck(card, emoCard, alert, win, pm)`로, 시그니처를 `static void SelfCheck(Transform card, Transform emoCard, GameObject alert, GameObject win, PanelManager pm)`로 바꾸고 첫 줄 검사 다음에 추가:
```csharp
            foreach (var slot in ProjectLucia.Characters.EmotionImageSlots.All)
                foreach (var n in new[] { "Thumb/Picture", "Label", "ChangeButton", "ResetButton" })
                    if (emoCard.Find("Slot_" + slot + "/" + n) == null) throw new Exception("SelfCheck: EmotionImageCard/Slot_" + slot + "/" + n + " 없음");
            foreach (var n in new[] { "CardHeader", "EmotionImageHint", "EmotionImageStatus" })
                if (emoCard.Find(n) == null) throw new Exception("SelfCheck: EmotionImageCard/" + n + " 없음");
            if (emoCard.GetSiblingIndex() != card.GetSiblingIndex() + 1) throw new Exception("SelfCheck: EmotionImageCard가 CharacterCard 바로 아래가 아님");
            var picChk = emoCard.Find("Slot_Idle/Thumb/Picture").GetComponent<Image>();
            if (picChk == null || !picChk.preserveAspect) throw new Exception("SelfCheck: 썸네일 Picture가 정비율(preserveAspect)이 아님");
```
`DumpHierarchy(card, alert.transform, win.transform);` → `DumpHierarchy(card, emoCard, alert.transform, win.transform);`. 완료 로그 문자열에 `EmotionImageCard` 추가.

- [ ] **Step 5: 컴파일 + 베이크 실행** — 컴파일 배치 → `error CS` 0건. 베이커 배치 실행 후 `$env:TEMP\lucia-bake.log`에서 `[CharacterUiBaker] 완료` 확인, `Exception` 0건. `git status --short -- Assets/Scenes/MainScene.unity Assets/Prefabs/UiObject` → 변경 3파일. `grep -c "EmotionImageCard\|Slot_Happy" Assets/Scenes/MainScene.unity` ≥ 2.

- [ ] **Step 6: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/Editor/CharacterUiBaker.cs Assets/Scenes/MainScene.unity Assets/Prefabs/UiObject/MotionRow.prefab Assets/Prefabs/UiObject/PartGroupRow.prefab
git commit -m "feat(client): 설정 Live2D 탭 '감정 이미지' 카드 베이크(슬롯 5행·안내·상태) + SelfCheck"
```

---

## Task 10: `EmotionImageCardController` + 부트스트랩 배선 + 가이드

**Files:** Create `Assets/Scripts/ProjectLucia/GUI/CharacterUi/EmotionImageCardController.cs`; Modify `Assets/Scripts/ProjectLucia/GUI/UiRuntimeBootstrap.cs`, `Assets/Scripts/ProjectLucia/GUI/GuideViewer.cs`, `docs/superpowers/specs/2026-08-16-character-emotion-images-design.md`(§6 한 줄)

- [ ] **Step 1: 컨트롤러 작성**

```csharp
using System.Collections.Generic;
using ProjectLucia.Characters;
using ProjectLucia.Characters.Ui;
using ProjectLucia.Windows;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectLucia.GUI.CharacterUi
{
    /// <summary>
    /// 설정창 Live2D 탭 "감정 이미지" 카드 배선(스펙 2026-08-16 §5.2). 슬롯 5행: 썸네일·[변경]·[기본으로].
    /// 즉시 반영·즉시 저장 — 설정창 Draft/Apply/Cancel 대상이 아니다(캐릭터 카드와 같은 예외). 카드는 상태를 갖지 않고
    /// 매 Refresh마다 매니페스트·로드 결과로 전체 정렬한다(씬 초기 상태 불신 원칙).
    /// </summary>
    public sealed class EmotionImageCardController : MonoBehaviour
    {
        sealed class Row { public string Slot; public Image Picture; public Button Change, Reset; }

        CharacterHost _host; LogController _log; TMP_Text _status;
        readonly List<Row> _rows = new List<Row>();
        string _lastMessage = "";
        System.Action<LoadedCharacter> _onChanged;

        public void Bind(CharacterHost host, LogController log, Transform card)
        {
            _host = host; _log = log;
            _status = card.Find("EmotionImageStatus")?.GetComponentInChildren<TMP_Text>(true);
            _rows.Clear();
            foreach (var slot in EmotionImageSlots.All)
            {
                var rowTr = card.Find("Slot_" + slot);
                var row = rowTr == null ? null : new Row
                {
                    Slot = slot,
                    Picture = rowTr.Find("Thumb/Picture")?.GetComponent<Image>(),
                    Change = rowTr.Find("ChangeButton")?.GetComponent<Button>(),
                    Reset = rowTr.Find("ResetButton")?.GetComponent<Button>(),
                };
                if (row == null || row.Picture == null || row.Change == null || row.Reset == null)
                { Debug.LogError("[EmotionImageCard] 행 위젯 결손(" + slot + ") — 베이커(CharacterUiBaker) 미실행? 배선 중단"); enabled = false; return; }
                var s = slot;   // 클로저 캡처
                row.Change.onClick.AddListener(() => OnChange(s));
                row.Reset.onClick.AddListener(() => OnReset(s));
                _rows.Add(row);
            }
            _onChanged = _ => { _lastMessage = ""; Refresh(); };
            _host.CharacterChanged += _onChanged;
            Refresh();
        }

        void OnDestroy() { if (_host != null && _onChanged != null) _host.CharacterChanged -= _onChanged; }

        /// <summary>썸네일·버튼 상태 재동기화(설정창 열 때·교체 후·변경 후).</summary>
        public void Refresh()
        {
            if (_host == null) return;
            var c = _host.Current;
            var builtIn = _log != null ? _log.EmotionSprite : null;
            bool busy = _host.IsLoading || c == null;
            foreach (var r in _rows)
            {
                var sprite = EmotionImageResolver.Resolve(c, builtIn, r.Slot);
                r.Picture.sprite = sprite; r.Picture.enabled = sprite != null;
                bool hasCustom = c != null && c.Manifest != null && !string.IsNullOrEmpty(c.Manifest.EmotionImageFor(r.Slot));
                r.Change.interactable = !busy;
                r.Reset.interactable = !busy && hasCustom;
            }
            if (_status != null) _status.text = busy ? CharacterUiModel.LoadingLabel : _lastMessage;
        }

        void OnChange(string slot)
        {
            var c = _host.Current;
            if (c == null || _host.IsLoading) return;
            // 앱 창은 HWND_TOPMOST — 소유자 없는 대화상자는 설정창 뒤에 깔린다(CharacterCardController.OnImport와 동일 처리).
            var app = GameManager.Instance != null ? GameManager.Instance.TransparentApp : null;
            var owner = app != null ? app.HWnd : System.IntPtr.Zero;
            if (app != null) app.EnableInteractionForDialog();
            string[] picked;
            try
            {
                picked = WindowsFileBrowser.ShowDialog("감정 이미지 선택 — " + EmotionImageSlots.Label(slot),
                    "이미지 (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg", "png", null, owner);
            }
            finally { if (app != null && owner != System.IntPtr.Zero) app.SetWindows(); }
            if (picked == null || picked.Length == 0) return;
            if (_host.Current != c || _host.IsLoading) return;   // 대화상자 동안 캐릭터가 바뀌었으면 무시

            // 복사 전에 디코드 검사 — 손상 이미지는 아무것도 바꾸지 않는다(스펙 §6).
            if (!CharacterEmotionImageLoader.TryLoad(picked[0], slot, out var probeTex, out var probeSprite, out var probeDiag))
            { CharacterAlert.Show("이미지 열기 실패", string.IsNullOrEmpty(probeDiag) ? "이미지를 읽을 수 없습니다." : probeDiag); return; }
            Destroy(probeSprite); Destroy(probeTex);

            var m = c.Manifest; var dir = c.Entry.Dir;
            var previous = m.EmotionImageFor(slot);
            if (!CharacterEmotionImageStore.Assign(dir, slot, picked[0], out var rel, out var err))
            { CharacterAlert.Show("이미지 선택", err); return; }
            m.SetEmotionImage(slot, rel);
            if (!m.Save(dir))
            {
                m.SetEmotionImage(slot, previous);   // 복사본은 남는다 — 다음 성공 저장 때 반영(스펙 §6)
                CharacterAlert.Show("저장 실패", "lucia.character.json을 저장하지 못했습니다.");
                return;
            }
            if (!CharacterLoader.ReloadEmotionImage(c, slot, out var diag))
                CharacterAlert.Show("이미지 적용 실패", string.IsNullOrEmpty(diag) ? "이미지를 적용하지 못했습니다." : diag);
            _lastMessage = string.IsNullOrEmpty(diag) ? EmotionImageSlots.Label(slot) + " 이미지를 바꿨습니다." : diag;
            _host.NotifyEmotionImageChanged(slot);
            Refresh();
        }

        void OnReset(string slot)
        {
            var c = _host.Current;
            if (c == null || _host.IsLoading) return;
            var m = c.Manifest; var dir = c.Entry.Dir;
            var previous = m.EmotionImageFor(slot);
            if (string.IsNullOrEmpty(previous)) return;
            m.SetEmotionImage(slot, "");
            if (!m.Save(dir))
            {
                m.SetEmotionImage(slot, previous);
                CharacterAlert.Show("저장 실패", "lucia.character.json을 저장하지 못했습니다.");
                return;
            }
            CharacterEmotionImageStore.Reset(dir, slot, previous);   // emotion/ 안의 관리 파일만 삭제
            CharacterLoader.ReloadEmotionImage(c, slot, out _);       // 항목 제거 → 내장 폴백
            _lastMessage = EmotionImageSlots.Label(slot) + " 이미지를 기본으로 되돌렸습니다.";
            _host.NotifyEmotionImageChanged(slot);
            Refresh();
        }
    }
}
```

- [ ] **Step 2: 부트스트랩 배선** — `UiRuntimeBootstrap.Install`의 16) 캐릭터 카드 블록(`else Debug.LogWarning("[UiBootstrap] CharacterCard 미발견 ...")` 다음 줄)에:
```csharp
            // ── 16-1) 감정 이미지 카드 (캐릭터 카드 바로 아래) — 즉시 반영·즉시 저장(스펙 2026-08-16 §5) ──
            var emoCardTr = settingRt != null ? settingRt.Find("ContentArea/Menu/Viewport/Content/EmotionImageCard") : null;
            if (emoCardTr != null && charHost != null)
            {
                var emoCtrl = host.AddComponent<CharacterUi.EmotionImageCardController>();
                emoCtrl.Bind(charHost, logCtrl, emoCardTr);
            }
            else Debug.LogWarning("[UiBootstrap] EmotionImageCard 미발견 — 감정 이미지 블록 배선 생략(베이커 미실행?)");
            // 채팅 프로필 즉시 갱신 — 로그 창을 열어 둔 채 캐릭터/슬롯 이미지가 바뀌는 경우.
            if (logCtrl != null && charHost != null) logCtrl.AttachCharacterHost(charHost);
```
(`logCtrl`은 같은 메서드 앞부분(9번 로그창 배선)에서 이미 선언돼 있다 — 재선언 금지.)

- [ ] **Step 3: 가이드 한 줄** — `GuideViewer.cs`의 "캐릭터 조작" 절 마지막 항목(`"'매핑 편집'에서 조정하며 즉시 저장됩니다."),`)을 다음으로 교체:
```csharp
             "'매핑 편집'에서 조정하며 즉시 저장됩니다.\n" +
             "· 감정 이미지 — 같은 카테고리의 '감정 이미지'에서 말풍선·로그 프로필에 쓰이는 얼굴 " +
             "그림(평상/기쁨/슬픔/화남/생각중)을 캐릭터별로 바꿉니다. 비어 있으면 기본 이미지입니다."),
```

- [ ] **Step 4: 스펙 §6 문구 정합** — 스펙 표의 `| 이미지 디코드 실패 | 매니페스트 되돌리고 복사본 삭제, 알림 |` 행을 `| 이미지 디코드 실패 | 복사 전에 디코드 검사 → 알림, 아무것도 안 바뀜 |`로 수정(구현이 더 안전한 순서를 택함 — 결과 동일).

- [ ] **Step 5: 컴파일 확인** — 배치 컴파일 `error CS` 0건.

- [ ] **Step 6: 커밋**

```bash
git add Assets/Scripts/ProjectLucia/GUI/CharacterUi/EmotionImageCardController.cs Assets/Scripts/ProjectLucia/GUI/CharacterUi/EmotionImageCardController.cs.meta Assets/Scripts/ProjectLucia/GUI/UiRuntimeBootstrap.cs Assets/Scripts/ProjectLucia/GUI/GuideViewer.cs docs/superpowers/specs/2026-08-16-character-emotion-images-design.md
git commit -m "feat(client): 감정 이미지 카드 배선 — 슬롯별 변경/기본으로, 로그 프로필 즉시 갱신 연결, 가이드"
```

---

## Task 11: 전체 검증·문서·메모리

**Files:** `docs/superpowers/plans/2026-08-16-character-emotion-images.md`(이 문서 하단 검증 기록), 메모리 `lucia-character-emotion-images.md` + `MEMORY.md`

- [ ] **Step 1: 전체 EditMode 실행** — 필터 `"ProjectLucia.Characters.Tests|ProjectLucia.Settings.Tests"` → 기대: Characters 103 + 신규(Slots 18·Manifest 5·Store 8·Loader 3+3·Host 1·Resolver 3 = 41) = 144, Settings 70. 실패 0. 숫자가 다르면 XML `<test-case ... result="Failed"`를 읽고 원인 수리 후 재실행(기준선 회귀 금지).
- [ ] **Step 2: 컴파일 전체(Assembly-CSharp 포함)** — 배치 컴파일 로그 `error CS` 0건, `warning CS` 중 신규 파일 관련 0건.
- [ ] **Step 3: 최종 코드 리뷰 요청** — superpowers:requesting-code-review로 Task 1~10 diff(`git diff master..HEAD`) 검토. 지적은 수리 후 `fix(client)` 커밋.
- [ ] **Step 4: 검증 기록** — 이 문서 맨 아래에 "## 검증 기록" 절 추가: Task별 커밋 SHA, 테스트 수(Characters/Settings), 베이크 후 씬 GO 수, 남은 사람 스모크(스펙 §8 7항목) 체크리스트.
- [ ] **Step 5: 메모리** — `C:\Users\USERNAME\.claude\projects\C--Users-RPIO-DEV-EX\memory\lucia-character-emotion-images.md`(type: project) 작성: 완료 커밋·테스트 수·함정(있으면)·미결 스모크, `MEMORY.md`에 한 줄 추가. `lucia-character-swap-system.md`의 "How to apply"에 감정 이미지 스펙 링크 한 줄.
- [ ] **Step 6: 커밋**

```bash
git add docs/superpowers/plans/2026-08-16-character-emotion-images.md
git commit -m "docs(client): 감정 이미지 교체 계획 검증 기록"
```

이후는 사용자 스모크(스펙 §8) → 실빌드 확인 → `master`에 FF 병합(superpowers:finishing-a-development-branch).

---

## 검증 기록 (2026-08-16, 서브에이전트 주도 실행)

브랜치 `emotion-images`(master `3c72c70f` 기준). 각 태스크는 구현 → 스펙 준수 리뷰 → 코드 품질 리뷰 → 반영의 2단 리뷰를 거쳤다.

| Task | 커밋 | 비고 |
|---|---|---|
| 1 EmotionImageSlots | `5c2bfeba` | 테스트 18 |
| 2 매니페스트 emotionImages | `a8a17111` + 리뷰 반영 `962206b6`(SetEmotionImage 미지 슬롯 무시) | 테스트 +6 |
| 3 CharacterEmotionImageStore | `c9c985ef` | 테스트 8 |
| 4 로더·재로드 | `06c21700` + 리뷰 반영 `373d85e8`(새 파일 로드 성공 후 교체, 실패 시 기존 유지) | 테스트 +6; 계획 테스트의 경로 가정 2건 정정(`lib.DirOf(id)`=`<_runtime>/Lucia`, 탈출 경로 `../outside.png`) |
| 5 Host 이벤트 | `1ac010ea` + `17051a63`(RaiseIsolated<T> 통합) | 테스트 +1(널 재발행 시 LogAssert.Expect 1회 추가) |
| 6 EmotionImageResolver | `f2e89b6f` | 테스트 3 |
| 7 말풍선 | `dd2c354f` | 컴파일 전용 |
| 8 채팅 프로필·enum 삭제 | `6abbdc60` + `f6864e7a`(미사용 using) | 컴파일 전용 |
| 9 베이커·재베이크 | `81a6c025` | 씬 GO 621→667(+46), MotionRow.prefab 무변경, PartGroupRow.prefab fileID 재생성만. **주의: 사용자 사전 변경 1줄(`FadeControllerUser.defaultDuration 0.5→0.25`)이 씬 재저장에 함께 실림** |
| 10 카드 컨트롤러·배선·가이드 | `f74940af` + `117c3c65`(Bind 2패스·재로드 실패 롤백·상태줄) | 컴파일 전용 |
| 11 최종 리뷰 반영 | `68e59b25`(자동 매핑 시 감정 이미지 매핑 보존 + 테스트·저장 실패 경로 정합·스펙 문구 9곳) | |

**테스트 실측**: 기준선은 계획의 103이 아니라 Characters 112(3부 마무리 시점 값). 최종 EditMode `ProjectLucia.Characters.Tests|ProjectLucia.Settings.Tests` = **225/225**(Characters 155 = 112 + 43, Settings 70), 실패 0. 배치 컴파일 `error CS` 0. `LoadImage`는 이 Unity 버전에서 손상 바이트에 false를 돌려줌(시그니처 사전 검사 불필요, 계획 Task 4 Step 4 대비책 미발동).

**계획 대비 이탈(전부 정당·기록)**: Task 4 테스트 경로 2건, Task 5 테스트 LogAssert 1건, Task 10 디코드 프로브를 복사 전에 수행(스펙 §6 문구 정정), 최종 리뷰에서 매핑 창 [자동 매핑]이 `emotionImages`를 초기화하던 기존 경로 수리(계획에 없던 항목).

**남은 사람 확인(스펙 §8, 7항목)**: 실앱/실빌드 스모크 미수행 — ① 감정 이미지 카드 표시·썸네일 폴백 ② 가져온 캐릭터에서 [변경] → 파일 생성·매니페스트 기록·썸네일 즉시 교체 ③ 말풍선 정비율(루시아 폭 변화 체감 확인) ④ 로그 창 열어 둔 채 변경/기본으로 → 행 프로필 즉시 갱신 ⑤ 캐릭터 교체 시 세 곳 동시 전환 ⑥ [기본으로]·손상 이미지 선택 → 알림·무변경 ⑦ 파일 대화상자 z-order. 추가: 매핑 창 [자동 매핑] 후 감정 이미지 유지 확인.

**미커밋 워킹트리(사용자 소유, 손대지 않음)**: `GUI/{FadeControllerUser,IconVisibilityController,SatelliteLayoutEngine}.cs`(페이드 0.25·아이콘 숨김 0.35·입력창 0.8 배율).
