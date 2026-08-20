# Live2D 캐릭터 교체 시스템 — 2부: 설정 UI·매핑 패널·가져오기 UX 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 스펙 `docs/superpowers/specs/2026-08-15-live2d-character-swap-design.md` §6.2(설정창 "캐릭터" 블록 + "캐릭터 매핑" 창)·§6.3(교체 UX)·§6.4(오류 팝업)를 1부에서 완성한 `CharacterHost/Library/Loader` API 위에 구현한다. 씬 구조는 에디터 베이커가 1회 굽고(에디터 씬=실제 앱 원칙), 런타임은 배선만 한다.

**Architecture:** (1) 순수 로직 `ProjectLucia.Characters.Ui.CharacterUiModel`(드롭다운 옵션·체크리스트 토글·접두사 파싱·진단 텍스트 — EditMode 테스트) (2) 로더에 재빌드 API(`RebuildExpressions/RebuildMotions/LoadMotionForPreview`) (3) 에디터 베이커 `CharacterUiBaker`가 MainScene에 ① Live2D 탭 맨 위 `CharacterCard` ② `Dimmers/CharacterAlert`(메시지 팝업) ③ `TotalCanvas/CharacterMappingPanel`(창) + 행 프리팹 2종을 굽는다 (4) 런타임 `CharacterCardController`·`CharacterMappingController`·`CharacterAlert`가 `UiRuntimeBootstrap.Install`에서 배선된다. 캐릭터 블록은 설정창 Draft 스테이징 대상이 아니라 **즉시 반영·즉시 저장**(스펙 예외).

**Tech Stack:** Unity 6000.3.5f2 uGUI + TextMeshPro, Cubism SDK 5-r.3, NUnit EditMode, `SerializedObject` 기반 에디터 베이크(`IntroSceneBaker` 관례), Win32 `GetOpenFileName`.

**작업 규칙(전 태스크 공통 — 1부와 동일)**
- 리포 루트는 홈 디렉터리. `cd C:/Users/USERNAME/Documents/GitHub/ProjectLucia` 후 상대 경로로 `git add`; `git status`는 경로 한정; commit은 5분 타임아웃 후 `git log --oneline -1`로 확인.
- 테스트: Unity 에디터를 닫고 `& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath "…\ProjectLucia" -runTests -testPlatform EditMode -testFilter "ProjectLucia.Characters.Tests|ProjectLucia.Settings.Tests" -testResults "$env:TEMP\lucia-tests.xml" -logFile "$env:TEMP\lucia-tests.log"` (**`-quit` 금지**), `Get-Process Unity`가 사라질 때까지 대기 후 XML 확인. 베이커/마이그레이터는 `-batchmode -quit -executeMethod <FQN>`로 헤드리스 실행.
- 에디터 스크립트 안(`namespace ProjectLucia.EditorTools`)에서 `Live2D.…`는 `ProjectLucia.Live2D`로 해석된다 — SDK 타입은 파일 상단 `using` 별칭으로.
- 씬 구조 변경은 오직 베이커로. `UiRuntimeBootstrap`는 생성/재부모화/스킨 적용 금지(배선만).
- Live2D 에셋·`CharacterPacks/`는 비추적. 새 프리팹(`Assets/Prefabs/UiObject/*.prefab`)·씬·코드·문서는 커밋.
- 커밋 메시지 `feat(client)/fix(client)/chore(client)/docs(client)` + `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`.

**1부에서 확정된 API(재확인용)**: `CharacterHost {Library, Current, IsLoading, SwitchTo(id, Action<bool,string>), SwitchToSync, ReloadCurrent(Action<bool,string>), event Action<LoadedCharacter> CharacterChanged}`, `CharacterLibrary {Scan(), Get(id), Import(model3Path)→ImportResult{Success,Error,Entry}, Delete(id,out err), RestoreDefault(out err), RelativeFiles(dir), DirOf(id)}`, `CharacterEntry {Id, Dir, Manifest, Warnings, DisplayName, IsDefault}`, `CharacterManifest {displayName, textureQuality/TextureQuality, expressions, idleMotions, touchMotions, partGroups, ExpressionFor, SetExpression, AllMotionFiles, Save(dir)→bool}`, `PartGroup {name, drawableIdPrefixes, motions}`, `EmotionSlots.All`, `LoadedCharacter {Id, Entry, Root, Model, Driver, Expression, ExpressionList, SlotToIndex, Motions, Diagnostics, Manifest}`, `MotionClipData.FromMotion3Json`, `EmotialController {PlayMotion(clip), StopMotion(), UpdateLive2DExpression, ClearExpression()}`, `CharacterAutoMapper.Build(info, model3Rel, files, name)`, `Model3Reader.FromFile`, `CharacterScaleController`(FlushSave는 Task 3에서 public화), `AppSettings.characters/CharacterState/CurrentCharacterState`.

---

## 파일 구조

| 경로 | 책임 |
|---|---|
| `Assets/Scripts/ProjectLucia/Characters/Ui/CharacterUiModel.cs` | 순수 UI 모델(옵션 목록·체크리스트 토글·접두사 파싱·상태/진단 텍스트) |
| `Assets/Scripts/ProjectLucia/Characters/CharacterLoader.cs` | `RebuildExpressions/RebuildMotions/LoadMotionForPreview` 추가 |
| `Assets/Scripts/ProjectLucia/Settings/AppSettings.cs` | `RemoveCharacterState(id)` |
| `Assets/Scripts/ProjectLucia/Live2D/CharacterScaleController.cs` | `FlushSave()` public |
| `Assets/Scripts/ProjectLucia/Windows/WindowsFileBrowser.cs` | `ShowDialog(title, filter, defExt="wav", initialDir=null)` |
| `Assets/Scripts/ProjectLucia/Status/UISettingEnums.cs` | `PanelsEnum.OptionPanel`→`CharacterMappingPanel = 3` |
| `Assets/Scripts/ProjectLucia/Server/SaveController.cs` | `ResetSettings` 후 `characters.currentId` 보존 |
| `Assets/Scripts/ProjectLucia/Editor/CharacterUiBaker.cs` | 씬 베이크(카드·팝업·매핑 창·행 프리팹 2종) |
| `Assets/Prefabs/UiObject/MotionRow.prefab`, `PartGroupRow.prefab` | 런타임 생성 행(베이커가 생성·저장) |
| `Assets/Scripts/ProjectLucia/GUI/CharacterUi/CharacterAlert.cs` | `Dimmers/CharacterAlert` 메시지 팝업 헬퍼 |
| `Assets/Scripts/ProjectLucia/GUI/CharacterUi/CharacterCardController.cs` | 설정창 캐릭터 블록 배선(선택·가져오기·삭제/복원·폴더·품질·상태) |
| `Assets/Scripts/ProjectLucia/GUI/CharacterUi/CharacterMappingController.cs` | 매핑 창(표정·대기/터치·파츠 그룹·진단·다시 스캔·자동 매핑) |
| `Assets/Scripts/ProjectLucia/GUI/UiRuntimeBootstrap.cs` | 배선 호출 추가(창 Attach·클릭스루·컨트롤러 설치·부팅 실패 알림) |
| `Assets/Scripts/ProjectLucia/GUI/GuideViewer.cs` | 내장 가이드 문구에 캐릭터 교체 1줄 |
| `Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs`, `CharacterLoaderRebuildTests.cs`; `Assets/Tests/EditMode/Settings/CharactersSettingsTests.cs`(추가) | 테스트 |

---

## Task 1: `CharacterUiModel` — 순수 UI 로직

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Characters/Ui/CharacterUiModel.cs`
- Test: `Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs`

- [ ] **Step 1: 실패 테스트**

```csharp
using System.Collections.Generic;
using NUnit.Framework;
using ProjectLucia.Characters.Ui;

namespace ProjectLucia.Characters.Tests
{
    public class CharacterUiModelTests
    {
        static CharacterEntry E(string id, string name = null)
            => new CharacterEntry { Id = id, Dir = id, Manifest = new CharacterManifest { displayName = name ?? id } };

        [Test]
        public void CharacterOptions_UseDisplayName_DisambiguateDuplicates_SelectCurrent()
        {
            var o = CharacterUiModel.BuildCharacterOptions(new[] { E("Lucia", "멜리사3"), E("A", "히요리"), E("A_2", "히요리") }, "A_2");
            CollectionAssert.AreEqual(new[] { "멜리사3", "히요리 (A)", "히요리 (A_2)" }, o.Labels);
            CollectionAssert.AreEqual(new[] { "Lucia", "A", "A_2" }, o.Ids);
            Assert.AreEqual(2, o.SelectedIndex);
        }

        [Test]
        public void CharacterOptions_UnknownCurrent_SelectsFirst_EmptyList_HasPlaceholder()
        {
            Assert.AreEqual(0, CharacterUiModel.BuildCharacterOptions(new[] { E("Lucia") }, "nope").SelectedIndex);
            var empty = CharacterUiModel.BuildCharacterOptions(new CharacterEntry[0], "Lucia");
            CollectionAssert.AreEqual(new[] { CharacterUiModel.NoCharacterLabel }, empty.Labels);
            Assert.AreEqual(0, empty.Ids.Count);
            Assert.AreEqual(0, empty.SelectedIndex);
        }

        [Test]
        public void TextureQuality_IndexRoundTrip()
        {
            Assert.AreEqual(4, CharacterUiModel.TextureQualityLabels.Length);
            foreach (TextureQuality q in System.Enum.GetValues(typeof(TextureQuality)))
                Assert.AreEqual(q, CharacterUiModel.TextureQualityFromIndex(CharacterUiModel.TextureQualityToIndex(q)));
            Assert.AreEqual(TextureQuality.Original, CharacterUiModel.TextureQualityFromIndex(99));
        }

        [Test]
        public void ExpressionOptions_NoneFirst_SortedOrdinal_SelectCurrent()
        {
            var files = new[] { "m.model3.json", "b.exp3.json", "a.exp3.json", "x.motion3.json" };
            var o = CharacterUiModel.BuildExpressionOptions(files, "b.exp3.json");
            CollectionAssert.AreEqual(new[] { CharacterUiModel.NoneLabel, "a.exp3.json", "b.exp3.json" }, o.Labels);
            Assert.AreEqual(2, o.SelectedIndex);
            Assert.AreEqual(0, CharacterUiModel.BuildExpressionOptions(files, "").SelectedIndex);
            Assert.AreEqual("", CharacterUiModel.ExpressionFileFromIndex(o, 0));
            Assert.AreEqual("a.exp3.json", CharacterUiModel.ExpressionFileFromIndex(o, 1));
        }

        [Test]
        public void MotionFiles_FilterAndSort()
        {
            CollectionAssert.AreEqual(new[] { "a.motion3.json", "b.motion3.json" },
                CharacterUiModel.MotionFiles(new[] { "b.motion3.json", "x.exp3.json", "a.motion3.json" }));
        }

        [Test]
        public void ToggleInList_AppendsAndRemoves_PreservingOrder()
        {
            var l = new[] { "a", "b" };
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, CharacterUiModel.ToggleInList(l, "c", true));
            CollectionAssert.AreEqual(new[] { "a", "b" }, CharacterUiModel.ToggleInList(l, "b", true));   // 중복 추가 없음
            CollectionAssert.AreEqual(new[] { "b" }, CharacterUiModel.ToggleInList(l, "a", false));
            CollectionAssert.AreEqual(new[] { "a", "b" }, CharacterUiModel.ToggleInList(l, "zzz", false));
        }

        [Test]
        public void Prefixes_ParseAndJoin()
        {
            CollectionAssert.AreEqual(new[] { "ArtMesh1", "Hair" }, CharacterUiModel.ParsePrefixes(" ArtMesh1, Hair ,, "));
            Assert.AreEqual("ArtMesh1, Hair", CharacterUiModel.JoinPrefixes(new[] { "ArtMesh1", "Hair" }));
            Assert.AreEqual(0, CharacterUiModel.ParsePrefixes(null).Length);
        }

        [Test]
        public void StatusText_LoadingWinsOverError()
        {
            Assert.AreEqual(CharacterUiModel.LoadingLabel, CharacterUiModel.StatusText(true, "err"));
            Assert.AreEqual("err", CharacterUiModel.StatusText(false, "err"));
            Assert.AreEqual("", CharacterUiModel.StatusText(false, null));
        }

        [Test]
        public void DiagnosticsText_WarningsFirst_ThenLines()
        {
            var e = new CharacterEntry { Id = "A" }; e.Warnings.Add("W1");
            var t = CharacterUiModel.BuildDiagnosticsText(e, new List<string> { "L1", "L2" });
            StringAssert.StartsWith("⚠ W1", t);
            StringAssert.Contains("L1\nL2", t);
            Assert.AreEqual(CharacterUiModel.NoDiagnosticsLabel, CharacterUiModel.BuildDiagnosticsText(null, null));
        }
    }
}
```

- [ ] **Step 2: 실행 → 실패(컴파일) 확인**

- [ ] **Step 3: 구현**

`Assets/Scripts/ProjectLucia/Characters/Ui/CharacterUiModel.cs`:
```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ProjectLucia.Characters.Ui
{
    /// <summary>설정창 캐릭터 블록·매핑 창의 순수 로직(스펙 §6.2). Unity 위젯과 무관 — EditMode 테스트 대상.</summary>
    public static class CharacterUiModel
    {
        public const string NoCharacterLabel = "(캐릭터 없음)";
        public const string NoneLabel = "없음";
        public const string LoadingLabel = "불러오는 중…";
        public const string NoDiagnosticsLabel = "(진단 없음)";
        public static readonly string[] TextureQualityLabels = { "원본", "압축(BC3)", "축소 4096", "축소 2048" };
        static readonly TextureQuality[] TextureQualityOrder = { TextureQuality.Original, TextureQuality.CompressedBC3, TextureQuality.Down4096, TextureQuality.Down2048 };

        public sealed class Options
        {
            public readonly List<string> Labels = new List<string>();
            public readonly List<string> Ids = new List<string>();   // 항목별 식별자(캐릭터 id / 파일 상대경로, "없음"은 "")
            public int SelectedIndex;
        }

        public static Options BuildCharacterOptions(IReadOnlyList<CharacterEntry> entries, string currentId)
        {
            var o = new Options();
            if (entries == null || entries.Count == 0) { o.Labels.Add(NoCharacterLabel); return o; }
            var nameCount = entries.GroupBy(e => e.DisplayName, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                o.Labels.Add(nameCount[e.DisplayName] > 1 ? $"{e.DisplayName} ({e.Id})" : e.DisplayName);
                o.Ids.Add(e.Id);
                if (string.Equals(e.Id, currentId, StringComparison.OrdinalIgnoreCase)) o.SelectedIndex = i;
            }
            return o;
        }

        public static int TextureQualityToIndex(TextureQuality q) { int i = Array.IndexOf(TextureQualityOrder, q); return i < 0 ? 0 : i; }
        public static TextureQuality TextureQualityFromIndex(int i) => i >= 0 && i < TextureQualityOrder.Length ? TextureQualityOrder[i] : TextureQuality.Original;

        public static List<string> ExpressionFiles(IEnumerable<string> folderFiles) => Filter(folderFiles, ".exp3.json");
        public static List<string> MotionFiles(IEnumerable<string> folderFiles) => Filter(folderFiles, ".motion3.json");
        static List<string> Filter(IEnumerable<string> files, string ext)
            => (files ?? Array.Empty<string>()).Select(CharacterPaths.NormalizeRelative)
                .Where(f => f.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f, StringComparer.Ordinal).ToList();

        public static Options BuildExpressionOptions(IEnumerable<string> folderFiles, string currentFile)
        {
            var o = new Options();
            o.Labels.Add(NoneLabel); o.Ids.Add("");
            foreach (var f in ExpressionFiles(folderFiles))
            {
                if (string.Equals(f, currentFile, StringComparison.OrdinalIgnoreCase)) o.SelectedIndex = o.Ids.Count;
                o.Labels.Add(f); o.Ids.Add(f);
            }
            return o;
        }

        public static string ExpressionFileFromIndex(Options o, int index) => o != null && index >= 0 && index < o.Ids.Count ? o.Ids[index] : "";

        /// <summary>체크리스트 토글 → 배열 갱신(순서 보존, 중복 없음).</summary>
        public static string[] ToggleInList(string[] list, string file, bool on)
        {
            var l = new List<string>(list ?? Array.Empty<string>());
            int idx = l.FindIndex(x => string.Equals(x, file, StringComparison.OrdinalIgnoreCase));
            if (on && idx < 0) l.Add(file);
            else if (!on && idx >= 0) l.RemoveAt(idx);
            return l.ToArray();
        }

        public static bool Contains(string[] list, string file)
            => list != null && list.Any(x => string.Equals(x, file, StringComparison.OrdinalIgnoreCase));

        public static string[] ParsePrefixes(string text)
            => string.IsNullOrWhiteSpace(text) ? Array.Empty<string>()
               : text.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
        public static string JoinPrefixes(string[] prefixes) => prefixes == null ? "" : string.Join(", ", prefixes);

        public static string StatusText(bool loading, string error) => loading ? LoadingLabel : (error ?? "");

        public static string BuildDiagnosticsText(CharacterEntry entry, IEnumerable<string> diagnostics)
        {
            var sb = new StringBuilder();
            if (entry != null) foreach (var w in entry.Warnings) sb.Append("⚠ ").Append(w).Append('\n');
            if (diagnostics != null) foreach (var d in diagnostics) sb.Append(d).Append('\n');
            var s = sb.ToString().TrimEnd('\n');
            return s.Length == 0 ? NoDiagnosticsLabel : s;
        }
    }
}
```

- [ ] **Step 4: 실행 → PASS, 커밋**
```bash
git add Assets/Scripts/ProjectLucia/Characters/Ui/CharacterUiModel.cs Assets/Tests/EditMode/Characters/CharacterUiModelTests.cs
git commit -m "feat(client): CharacterUiModel — 캐릭터 블록·매핑 창 순수 로직

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```
(새 폴더 `Characters/Ui` 및 파일의 `.meta`도 함께 add — 이하 동일.)

## Task 2: 로더 재빌드 API — 표정/모션 즉시 반영·미리보기 클립

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Characters/CharacterLoader.cs`
- Test: `Assets/Tests/EditMode/Characters/CharacterLoaderRebuildTests.cs`

- [ ] **Step 1: 실패 테스트**

```csharp
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
{
    public class CharacterLoaderRebuildTests
    {
        string _runtime; GameObject _parent; LoadedCharacter _c;

        [SetUp] public void SetUp()
        {
            LuciaPack.RequireOrIgnore();
            _runtime = Path.Combine(Path.GetTempPath(), "lucia-rebuild-" + System.Guid.NewGuid().ToString("N"));
            _parent = new GameObject("Live2D Character");
            var lib = new CharacterLibrary(_runtime, LuciaPack.PackRoot);
            Assert.IsTrue(lib.EnsureDefault(out var err), err);
            Assert.IsTrue(CharacterLoader.TryLoadSync(lib.Get(CharacterPaths.DefaultId), new LoaderContext { Parent = _parent.transform }, out _c, out err), err);
        }
        [TearDown] public void TearDown()
        {
            _c?.Dispose(); if (_parent != null) Object.DestroyImmediate(_parent);
            if (Directory.Exists(_runtime)) Directory.Delete(_runtime, true);
        }

        [Test]
        public void RebuildExpressions_ReflectsManifest_AndReleasesOldObjects()
        {
            var oldList = _c.ExpressionList;
            _c.Manifest.SetExpression(EmotionSlots.Sad, "");                       // 슬픔 비움
            _c.Manifest.SetExpression(EmotionSlots.Happy, "talk.exp3.json");      // 다른 파일로
            CharacterLoader.RebuildExpressions(_c);
            Assert.AreEqual(3, _c.ExpressionList.CubismExpressionObjects.Length);
            Assert.IsFalse(_c.SlotToIndex.ContainsKey(EmotionSlots.Sad));
            Assert.AreEqual(0, _c.SlotToIndex[EmotionSlots.Happy]);
            Assert.AreSame(_c.ExpressionList, _c.Expression.ExpressionsList);
            Assert.AreEqual(-1, _c.Expression.CurrentExpressionIndex);
            Assert.IsTrue(oldList == null);   // 파괴됨(Unity null)
        }

        [Test]
        public void RebuildMotions_ReflectsManifest()
        {
            _c.Manifest.idleMotions = new[] { "돌아가기.motion3.json" };
            _c.Manifest.touchMotions = new string[0];
            CharacterLoader.RebuildMotions(_c);
            Assert.AreEqual(1, _c.Motions.Count);
            Assert.IsTrue(_c.Motions.ContainsKey("돌아가기.motion3.json"));
        }

        [Test]
        public void LoadMotionForPreview_UsesCacheOrParsesFile()
        {
            Assert.AreSame(_c.Motions["motion1.motion3.json"], CharacterLoader.LoadMotionForPreview(_c, "motion1.motion3.json"));
            var clip = CharacterLoader.LoadMotionForPreview(_c, "해킹중.motion3.json");   // 매니페스트 미참조 파일
            Assert.IsNotNull(clip);
            Assert.IsFalse(_c.Motions.ContainsKey("해킹중.motion3.json"));                  // 캐시 오염 없음
            Assert.IsNull(CharacterLoader.LoadMotionForPreview(_c, "nope.motion3.json"));
        }
    }
}
```

- [ ] **Step 2: 실행 → 실패 확인**

- [ ] **Step 3: 구현** — `CharacterLoader`에 추가(기존 private `BuildExpressions/BuildMotions`를 재사용):

```csharp
        /// <summary>매핑 창에서 표정 슬롯 변경 시 — 모델 재로드 없이 표정 리스트만 재구성(스펙 §6.2).</summary>
        public static void RebuildExpressions(LoadedCharacter c)
        {
            if (c == null || c.Root == null || c.Expression == null) return;
            // 기존 표정 SO 파괴(Owned에서 제거)
            if (c.ExpressionList != null)
            {
                foreach (var d in c.ExpressionList.CubismExpressionObjects ?? new Live2D.Cubism.Framework.Expression.CubismExpressionData[0])
                    if (d != null) { c.Owned.Remove(d); DestroyOwned(d); }
                c.Owned.Remove(c.ExpressionList);
                DestroyOwned(c.ExpressionList);
                c.ExpressionList = null;
            }
            c.SlotToIndex.Clear();
            c.Expression.CurrentExpressionIndex = -1;
            BuildExpressions(c, c.Entry.Dir, c.Manifest);
        }

        /// <summary>대기/터치/파츠 모션 목록 변경 시 — 모션 사전만 재구성.</summary>
        public static void RebuildMotions(LoadedCharacter c)
        {
            if (c == null || c.Root == null) return;
            c.Driver?.Player.StopAll();
            c.Motions.Clear();
            BuildMotions(c, c.Entry.Dir, c.Manifest);
        }

        /// <summary>미리보기 재생용 — 캐시에 있으면 그것, 없으면 파일에서 파싱(캐시에 넣지 않음).</summary>
        public static MotionClipData LoadMotionForPreview(LoadedCharacter c, string relFile)
        {
            if (c == null || string.IsNullOrEmpty(relFile)) return null;
            if (c.Motions.TryGetValue(relFile, out var cached)) return cached;
            var path = Path.Combine(c.Entry.Dir, relFile);
            if (!File.Exists(path)) return null;
            return MotionClipData.FromMotion3Json(File.ReadAllText(path), relFile);
        }

        static void DestroyOwned(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }
```
(`BuildExpressions`는 이미 `c.SlotToIndex[slot] = objs.Count`로 채우고 `c.ExpressionList`·`c.Expression.ExpressionsList`를 세팅한다 — 그대로 재사용. `LoadedCharacter.Owned`는 `internal` — 같은 어셈블리라 접근 가능.)

- [ ] **Step 4: 실행 → PASS, 커밋**
```bash
git add Assets/Scripts/ProjectLucia/Characters/CharacterLoader.cs Assets/Tests/EditMode/Characters/CharacterLoaderRebuildTests.cs
git commit -m "feat(client): CharacterLoader 재빌드 API — 표정/모션 즉시 반영·미리보기 클립

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

## Task 3: 소규모 API 정비 — 상태 제거·FlushSave·파일 대화상자·PanelsEnum·초기화 보존

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/Settings/AppSettings.cs` (+ `Assets/Tests/EditMode/Settings/CharactersSettingsTests.cs`)
- Modify: `Assets/Scripts/ProjectLucia/Live2D/CharacterScaleController.cs`
- Modify: `Assets/Scripts/ProjectLucia/Windows/WindowsFileBrowser.cs`
- Modify: `Assets/Scripts/ProjectLucia/Status/UISettingEnums.cs`
- Modify: `Assets/Scripts/ProjectLucia/Server/SaveController.cs`

- [ ] **Step 1: 실패 테스트(설정)** — `CharactersSettingsTests.cs`에 추가:
```csharp
        [Test]
        public void RemoveCharacterState_RemovesOnlyThatId_CaseInsensitive()
        {
            var s = new AppSettings();
            s.CharacterState("A").scaleFactor = 1f; s.CharacterState("B").scaleFactor = 2f;
            Assert.IsTrue(s.RemoveCharacterState("a"));
            Assert.IsNull(s.FindCharacterState("A"));
            Assert.IsNotNull(s.FindCharacterState("B"));
            Assert.IsFalse(s.RemoveCharacterState("zzz"));
        }
```

- [ ] **Step 2: 실행 → 실패 확인**

- [ ] **Step 3: 구현**
  - `AppSettings`:
    ```csharp
        /// <summary>캐릭터 삭제 시 상태 행 정리. 있었으면 true.</summary>
        public bool RemoveCharacterState(string id)
            => !string.IsNullOrEmpty(id)
               && characters.states.RemoveAll(s => string.Equals(s.id, id, StringComparison.OrdinalIgnoreCase)) > 0;
    ```
  - `CharacterScaleController`: `void FlushSave()` → `public void FlushSave()` + 요약 주석 "캐릭터 교체 직전 호출 — 디바운스 중인 이전 캐릭터의 위치/배율을 확정".
  - `WindowsFileBrowser.ShowDialog(string title, string filter, string defExt = "wav", string initialDir = null)` — `ofn.defExt = defExt; ofn.initialDir = initialDir ?? UnityEngine.Application.dataPath;`. 기존 호출부 없음(확인됨).
  - `UISettingEnums.PanelsEnum`: `OptionPanel = 3` → `CharacterMappingPanel = 3` (주석: "구 OptionPanel 슬롯 재사용 — 2026-08-15 캐릭터 매핑 창"). `grep -rn "PanelsEnum.OptionPanel"` 결과 0건인지 확인(주석 언급만 존재).
  - `SaveController.ResetSettings()`: `ResetToDefaults()` 직후에
    ```csharp
            // 캐릭터 교체 시스템: 초기화가 currentId를 Lucia로 되돌리면 로드된 캐릭터와 어긋난다 — 현재 캐릭터를 보존
            var host = _gameManager != null ? _gameManager.CharacterHost : null;
            if (host != null && host.Current != null)
            {
                ProjectLucia.Settings.SettingsService.Current.characters.currentId = host.Current.Id;
                ProjectLucia.Settings.SettingsService.Save();
            }
    ```
    (`_gameManager` 필드가 SaveController에 있음 — 없으면 `GameManager.Instance` 사용.)

- [ ] **Step 4: 실행(Settings+Characters 필터) → PASS, 커밋**
```bash
git add Assets/Scripts/ProjectLucia/Settings/AppSettings.cs Assets/Tests/EditMode/Settings/CharactersSettingsTests.cs Assets/Scripts/ProjectLucia/Live2D/CharacterScaleController.cs Assets/Scripts/ProjectLucia/Windows/WindowsFileBrowser.cs Assets/Scripts/ProjectLucia/Status/UISettingEnums.cs Assets/Scripts/ProjectLucia/Server/SaveController.cs
git commit -m "refactor(client): 캐릭터 UI 준비 — 상태 제거 API·FlushSave 공개·파일 대화상자 확장자 인자·매핑 창 패널 슬롯·초기화 시 현재 캐릭터 보존

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

## Task 4: 에디터 베이커 `CharacterUiBaker` — 캐릭터 카드·알림 팝업·매핑 창·행 프리팹 2종

**Files:**
- Create: `Assets/Scripts/ProjectLucia/Editor/CharacterUiBaker.cs`
- Modify(베이커 실행으로): `Assets/Scenes/MainScene.unity`
- Create(베이커 실행으로): `Assets/Prefabs/UiObject/MotionRow.prefab`, `Assets/Prefabs/UiObject/PartGroupRow.prefab`

**씬 실측 좌표(탐색 결과 — 이름으로 찾되 여기 없으면 실패시킬 것):**
- 설정창: `GUI/TotalCanvas/SettingPanel` (`DraggableWindow`·`WindowChrome`·`CanvasGroup`·`WindowAnimator` 보유), 로그창 `GUI/TotalCanvas/LogPanel`(동일 세트; 크롬 자식 `ChromeShadow/ChromeBg/ChromeTitleBar(Title, Close/X, BottomLine)/ResizeGrip`, 본문 `ToolBar/ChatScroll/AllDeleteAlert/FeedbackAlert`), 팝업 부모 `GUI/TotalCanvas/Dimmers`(6개 `AlartDimmer Variant` 인스턴스, 예: `AlartDimmerReset`, 각 `Alert/Head/Text (TMP)`, `Alert/Main/Text (TMP)`, `Alert/Bottom/ok|cancel`, 씬 추가 `Alert/DialogClose`).
- Live2D 탭 내용: `SettingPanel/ContentArea/Menu/Viewport/Content` — 자식 중 이름 `Card`인 5개가 실제 행 컨테이너(각 `CardHeader`(TMP) + 행들). 첫 Card 헤더 텍스트 "사용자 설정"(자식 `UserName`(SettingInput 인스턴스), `UserGender`(DropDown 인스턴스), `UserBirth`), 두 번째 "캐릭터 사이즈 설정"(`L2dSize`), 네 번째 "캐릭터 반응 설정"(토글 `IsMouseChaser`, `IsTouchMotion` 등 — 씬 추가 `SwitchTrack/SwitchKnob` + `ToggleSwitchVisual` 포함).
- 행 규격: 각 행 rect 398×50(슬라이더/일부 토글 398×40), 라벨 `Text (TMP)` x=16, 위젯 x=-16 폭 280. Card: `Image`+`VerticalLayoutGroup`(padding 12, spacing 2, childControlHeight 0, childForceExpandWidth 1)+`ContentSizeFitter`(vertical Preferred).
- 폰트: 라벨 `Assets/Fonts/DNFBitBitv2 SDF.asset`(씬 라벨에서 빌려 씀). 스프라이트: `Assets/UI/Baked/RoundedControl.png`. 색: `UiTheme.Surface/TextPrimary/TextSecondary/Accent/Danger`.
- `PanelManager.panels[3]`(구 OptionPanel)은 None — 매핑 창을 여기에 등록.

- [ ] **Step 1: 베이커 작성**

```csharp
using System;
using System.Collections.Generic;
using System.Linq;
using ProjectLucia.GUI;
using ProjectLucia.Layout;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ProjectLucia.EditorTools
{
    /// <summary>
    /// 캐릭터 교체 UI 1회 베이크(스펙 §6.2). 멱등: 이미 구운 오브젝트가 있으면 지우고 다시 만든다.
    /// 만드는 것: ① Live2D 탭 맨 위 `CharacterCard` ② `Dimmers/CharacterAlert` ③ `TotalCanvas/CharacterMappingPanel`
    /// ④ 행 프리팹 `Assets/Prefabs/UiObject/MotionRow.prefab`, `PartGroupRow.prefab`.
    /// 런타임 배선(리스너)은 굽지 않는다 — CharacterCardController/CharacterMappingController가 담당.
    /// </summary>
    public static class CharacterUiBaker
    {
        const string ScenePath = "Assets/Scenes/MainScene.unity";
        const string ControlSpritePath = "Assets/UI/Baked/RoundedControl.png";
        const string MotionRowPrefabPath = "Assets/Prefabs/UiObject/MotionRow.prefab";
        const string PartGroupRowPrefabPath = "Assets/Prefabs/UiObject/PartGroupRow.prefab";
        const string AlertPrefabPath = "Assets/Prefabs/AlartDimmer Variant.prefab";
        const string SettingContentPrefabPath = "Assets/Prefabs/SettingContent.prefab";
        const float RowH = 50f, ButtonH = 32f;

        static Sprite s_control; static TMP_FontAsset s_font;

        [MenuItem("Tools/Lucia/Bake Character UI")]
        public static void Bake()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            s_control = AssetDatabase.LoadAssetAtPath<Sprite>(ControlSpritePath) ?? throw new Exception("스프라이트 없음: " + ControlSpritePath);

            var totalCanvas = Find("GUI/TotalCanvas");
            var settingPanel = totalCanvas.Find("SettingPanel") ?? throw new Exception("SettingPanel 없음");
            var logPanel = totalCanvas.Find("LogPanel") ?? throw new Exception("LogPanel 없음");
            var dimmers = totalCanvas.Find("Dimmers") ?? throw new Exception("Dimmers 없음");
            var live2dContent = settingPanel.Find("ContentArea/Menu/Viewport/Content") ?? throw new Exception("Live2D 탭 Content 없음");
            var pm = Object.FindFirstObjectByType<PanelManager>() ?? throw new Exception("PanelManager 없음");

            var cards = Children(live2dContent).Where(t => t.name == "Card").ToList();
            Transform CardByHeader(string header) => cards.FirstOrDefault(c => c.Find("CardHeader")?.GetComponent<TMP_Text>()?.text == header)
                                                     ?? throw new Exception("Card 없음: " + header);
            var userCard = CardByHeader("사용자 설정");
            var sizeCard = CardByHeader("캐릭터 사이즈 설정");
            var reactionCard = CardByHeader("캐릭터 반응 설정");
            var dropdownRow = userCard.Find("UserGender") ?? throw new Exception("UserGender 행 없음");
            var inputRow = userCard.Find("UserName") ?? throw new Exception("UserName 행 없음");
            var toggleRow = reactionCard.Find("IsTouchMotion") ?? throw new Exception("IsTouchMotion 행 없음");
            s_font = dropdownRow.GetComponentInChildren<TMP_Text>(true)?.font ?? throw new Exception("폰트 캡처 실패");

            // 멱등: 기존 산출물 제거
            DestroyIfExists(live2dContent, "CharacterCard");
            DestroyIfExists(dimmers, "CharacterAlert");
            DestroyIfExists(totalCanvas, "CharacterMappingPanel");

            // ① 캐릭터 카드
            var card = CloneCard(sizeCard, live2dContent, "CharacterCard", "캐릭터");
            card.SetSiblingIndex(userCard.GetSiblingIndex()); // 첫 실제 카드 앞 = 맨 위
            AddDropdownRow(card, dropdownRow, "CharacterSelect", "캐릭터", new[] { "(캐릭터 없음)" });
            var buttons = AddButtonRow(card, "CharacterButtons", ("ImportButton", "가져오기…"), ("DeleteButton", "삭제"), ("OpenFolderButton", "폴더 열기"), ("MappingButton", "매핑 편집…"));
            AddDropdownRow(card, dropdownRow, "TextureQuality", "텍스처 품질", new[] { "원본", "압축(BC3)", "축소 4096", "축소 2048" });
            var confirm = AddConfirmRow(card, "CharacterConfirm", "정말 삭제할까요? 폴더가 통째로 지워집니다.", "삭제", "취소");
            confirm.gameObject.SetActive(false);
            AddStatusRow(card, "CharacterStatus");

            // ② 알림 팝업
            var alert = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(AlertPrefabPath), dimmers);
            alert.name = "CharacterAlert";
            SetText(alert.transform, "Alert/Head/Text (TMP)", "캐릭터");
            SetText(alert.transform, "Alert/Main/Text (TMP)", "");
            var cancel = alert.transform.Find("Alert/Bottom/cancel"); if (cancel != null) cancel.gameObject.SetActive(false);
            var ok = alert.transform.Find("Alert/Bottom/ok") as RectTransform;
            if (ok != null) { ok.anchorMin = ok.anchorMax = new Vector2(0.5f, 0.5f); ok.pivot = new Vector2(0.5f, 0.5f); ok.anchoredPosition = Vector2.zero; ClearPersistentCalls(ok.GetComponent<Button>()); }
            var srcClose = dimmers.Find("AlartDimmerReset/Alert/DialogClose") ?? throw new Exception("AlartDimmerReset/Alert/DialogClose 없음");
            var close = Object.Instantiate(srcClose.gameObject, alert.transform.Find("Alert")); close.name = "DialogClose";
            ClearPersistentCalls(close.GetComponent<Button>());
            alert.SetActive(false);

            // ④ 행 프리팹(씬 임시 → 프리팹 저장 → 임시 삭제)
            BakeMotionRowPrefab(toggleRow);
            BakePartGroupRowPrefab(inputRow, toggleRow);

            // ③ 매핑 창
            var win = Object.Instantiate(logPanel.gameObject, totalCanvas);
            win.name = "CharacterMappingPanel";
            win.transform.SetSiblingIndex(logPanel.GetSiblingIndex() + 1);   // Dimmers 아래 유지
            foreach (var body in new[] { "ToolBar", "ChatScroll", "AllDeleteAlert", "FeedbackAlert" })
            { var t = win.transform.Find(body); if (t != null) Object.DestroyImmediate(t.gameObject); }
            var winRt = (RectTransform)win.transform;
            winRt.anchorMin = winRt.anchorMax = winRt.pivot = new Vector2(0.5f, 0.5f);
            winRt.sizeDelta = new Vector2(760f, 640f); winRt.anchoredPosition = Vector2.zero;
            var drag = win.GetComponent<DraggableWindow>() ?? throw new Exception("복제 창에 DraggableWindow 없음");
            drag.PrefsKeyPrefix = "Win_CharMap"; drag.MinSize = new Vector2(640f, 480f);
            var chrome = win.GetComponent<WindowChrome>() ?? throw new Exception("WindowChrome 없음");
            chrome.Title = "캐릭터 매핑";
            SetText(win.transform, "ChromeTitleBar/Title", "캐릭터 매핑");
            var closeBtn = win.transform.Find("ChromeTitleBar/Close")?.GetComponent<Button>() ?? throw new Exception("ChromeTitleBar/Close 없음");
            WireSerialized(chrome, new Dictionary<string, Object> { { "CloseButton", closeBtn } });
            var grip = win.transform.Find("ResizeGrip")?.GetComponent<WindowResizeGrip>() ?? throw new Exception("ResizeGrip 없음");
            grip.Target = winRt; grip.Window = drag; grip.MinSize = drag.MinSize;
            // 본문 스크롤(SettingContent 프리팹) — 제목줄 아래~하단 액션 행 위
            var bodyGo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SettingContentPrefabPath), win.transform);
            bodyGo.name = "Body";
            var bodyRt = (RectTransform)bodyGo.transform;
            bodyRt.anchorMin = new Vector2(0, 0); bodyRt.anchorMax = new Vector2(1, 1); bodyRt.pivot = new Vector2(0.5f, 0.5f);
            bodyRt.offsetMin = new Vector2(12f, 64f); bodyRt.offsetMax = new Vector2(-12f, -52f);
            var bodyContent = (RectTransform)bodyGo.transform.Find("Viewport/Content");
            bodyContent.anchorMin = new Vector2(0, 1); bodyContent.anchorMax = new Vector2(1, 1); bodyContent.pivot = new Vector2(0.5f, 1);
            bodyContent.sizeDelta = new Vector2(0, 0); bodyContent.anchoredPosition = Vector2.zero;
            var bodyVlg = bodyContent.GetComponent<VerticalLayoutGroup>(); if (bodyVlg != null) { bodyVlg.spacing = 8f; bodyVlg.padding = new RectOffset(0, 0, 8, 8); }
            // 인라인 확인 행(초기 숨김) — 자동 매핑 되돌리기 확인용
            var mapConfirm = AddConfirmRow(CloneCard(sizeCard, bodyContent, "ConfirmCard", "확인"), "MapConfirm", "매핑을 자동 매핑 결과로 되돌릴까요? 현재 지정이 사라집니다.", "되돌리기", "취소");
            mapConfirm.parent.gameObject.SetActive(false);
            // 섹션 카드
            var exprCard = CloneCard(sizeCard, bodyContent, "ExpressionCard", "표정 슬롯");
            AddDropdownRow(exprCard, dropdownRow, "Expr_Happy", "기쁨", new[] { "없음" });
            AddDropdownRow(exprCard, dropdownRow, "Expr_Sad", "슬픔", new[] { "없음" });
            AddDropdownRow(exprCard, dropdownRow, "Expr_Angry", "화남", new[] { "없음" });
            AddDropdownRow(exprCard, dropdownRow, "Expr_Loading", "로딩", new[] { "없음" });
            var idleCard = CloneCard(sizeCard, bodyContent, "IdleCard", "대기 모션"); AddListContainer(idleCard, "IdleList");
            var touchCard = CloneCard(sizeCard, bodyContent, "TouchCard", "터치 모션"); AddListContainer(touchCard, "TouchList");
            var groupCard = CloneCard(sizeCard, bodyContent, "GroupCard", "파츠 그룹"); AddListContainer(groupCard, "GroupList");
            AddButtonRow(groupCard, "GroupActions", ("AddGroup", "그룹 추가"));
            var diagCard = CloneCard(sizeCard, bodyContent, "DiagCard", "진단"); AddDiagnosticsText(diagCard, "DiagnosticsText");
            // 하단 액션 행(스크롤 밖)
            var actions = NewUi("Actions", win.transform);
            actions.anchorMin = new Vector2(0, 0); actions.anchorMax = new Vector2(1, 0); actions.pivot = new Vector2(0.5f, 0);
            actions.anchoredPosition = new Vector2(0, 16f); actions.sizeDelta = new Vector2(-24f, 40f);
            var hlg = actions.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f; hlg.childAlignment = TextAnchor.MiddleRight; hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;
            NewButton("RescanButton", actions, "다시 스캔", 110f);
            NewButton("AutoMapButton", actions, "자동 매핑으로 되돌리기", 170f);
            win.SetActive(false);

            // PanelManager.panels[3] 등록
            var so = new SerializedObject(pm);
            var panels = so.FindProperty("panels") ?? throw new Exception("PanelManager.panels 없음");
            if (panels.arraySize < 4) panels.arraySize = 4;
            panels.GetArrayElementAtIndex(3).objectReferenceValue = win;
            so.ApplyModifiedPropertiesWithoutUndo();

            SelfCheck(card, alert, win);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("씬 저장 실패");
            AssetDatabase.SaveAssets();
            Debug.Log("[CharacterUiBaker] 완료 — CharacterCard / CharacterAlert / CharacterMappingPanel / MotionRow.prefab / PartGroupRow.prefab");
        }

        // ── 조립 헬퍼 ───────────────────────────────────────────────────────
        static Transform Find(string path)
        {
            var root = path.Split('/')[0];
            var go = GameObject.Find(root);
            if (go == null) foreach (var r in SceneManager_Roots()) if (r.name == root) go = r;
            var t = go?.transform; if (t == null) throw new Exception("루트 없음: " + root);
            var rest = path.Substring(root.Length).TrimStart('/');
            var found = rest.Length == 0 ? t : t.Find(rest);
            return found ?? throw new Exception("경로 없음: " + path);
        }
        static IEnumerable<GameObject> SceneManager_Roots() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
        static IEnumerable<Transform> Children(Transform t) { for (int i = 0; i < t.childCount; i++) yield return t.GetChild(i); }
        static void DestroyIfExists(Transform parent, string name) { var t = parent.Find(name); if (t != null) Object.DestroyImmediate(t.gameObject); }

        static Transform CloneCard(Transform templateCard, Transform parent, string name, string header)
        {
            var go = Object.Instantiate(templateCard.gameObject, parent);
            if (PrefabUtility.IsPartOfPrefabInstance(go)) PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name;
            foreach (var c in Children(go.transform).ToList()) if (c.name != "CardHeader") Object.DestroyImmediate(c.gameObject);
            var h = go.transform.Find("CardHeader")?.GetComponent<TMP_Text>() ?? throw new Exception("CardHeader 없음: " + templateCard.name);
            h.text = header;
            return go.transform;
        }

        static RectTransform CloneRow(Transform templateRow, Transform parent, string name, string label)
        {
            var go = Object.Instantiate(templateRow.gameObject, parent);
            if (PrefabUtility.IsPartOfPrefabInstance(go)) PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name;
            var lbl = go.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>() ?? go.GetComponentInChildren<TMP_Text>(true);
            if (lbl != null) lbl.text = label;
            foreach (var ev in go.GetComponentsInChildren<Component>(true)) ClearPersistentCalls(ev);   // 씬 배선(구 매니저) 제거
            var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(398f, RowH);
            return rt;
        }

        static TMP_Dropdown AddDropdownRow(Transform card, Transform templateDropdownRow, string name, string label, string[] options)
        {
            var row = CloneRow(templateDropdownRow, card, name, label);
            var dd = row.GetComponentInChildren<TMP_Dropdown>(true) ?? throw new Exception("TMP_Dropdown 없음: " + name);
            dd.ClearOptions(); dd.AddOptions(options.ToList()); dd.SetValueWithoutNotify(0);
            return dd;
        }

        static RectTransform AddButtonRow(Transform card, string name, params (string name, string label)[] buttons)
        {
            var row = NewUi(name, card); row.sizeDelta = new Vector2(398f, ButtonH + 8f);
            var le = row.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = ButtonH + 8f;
            var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(16, 16, 4, 4); hlg.spacing = 8f; hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;
            foreach (var b in buttons) NewButton(b.name, row, b.label, Mathf.Max(72f, b.label.Length * 12f + 24f));
            return row;
        }

        static RectTransform AddConfirmRow(Transform card, string name, string message, string okLabel, string cancelLabel)
        {
            var row = AddButtonRow(card, name, ("ConfirmOk", okLabel), ("ConfirmCancel", cancelLabel));
            var txt = NewText("ConfirmText", row, message, 12f, UiTheme.Danger); txt.transform.SetAsFirstSibling();
            var le = txt.gameObject.AddComponent<LayoutElement>(); le.flexibleWidth = 1f; le.preferredHeight = ButtonH;
            txt.alignment = TextAlignmentOptions.MidlineLeft; txt.enableWordWrapping = true;
            return row;
        }

        static void AddStatusRow(Transform card, string name)
        {
            var row = NewUi(name, card); row.sizeDelta = new Vector2(398f, 24f);
            var le = row.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = 24f;
            var txt = NewText("Text", row, "", 12f, UiTheme.TextSecondary); Stretch((RectTransform)txt.transform, new Vector2(16f, 0), new Vector2(-16f, 0));
            txt.alignment = TextAlignmentOptions.MidlineLeft;
        }

        static RectTransform AddListContainer(Transform card, string name)
        {
            var list = NewUi(name, card); list.sizeDelta = new Vector2(398f, 0f);
            var vlg = list.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 2f; vlg.childControlWidth = true; vlg.childForceExpandWidth = true; vlg.childControlHeight = false; vlg.childForceExpandHeight = false;
            var csf = list.gameObject.AddComponent<ContentSizeFitter>(); csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return list;
        }

        static void AddDiagnosticsText(Transform card, string name)
        {
            var row = NewUi(name, card); row.sizeDelta = new Vector2(398f, 60f);
            var txt = row.gameObject.AddComponent<TextMeshProUGUI>();
            txt.font = s_font; txt.fontSize = 12f; txt.color = UiTheme.TextSecondary; txt.enableWordWrapping = true; txt.alignment = TextAlignmentOptions.TopLeft; txt.text = "(진단 없음)";
            var csf = row.gameObject.AddComponent<ContentSizeFitter>(); csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var le = row.gameObject.AddComponent<LayoutElement>(); le.minHeight = 40f;
        }

        // ── 행 프리팹 ───────────────────────────────────────────────────────
        static void BakeMotionRowPrefab(Transform toggleRow)
        {
            var temp = CloneRow(toggleRow, null, "MotionRow", "motion");
            temp.sizeDelta = new Vector2(398f, 40f);
            var play = NewButton("Play", temp, "▶", 28f);
            var prt = (RectTransform)play.transform; prt.anchorMin = prt.anchorMax = new Vector2(1f, 0.5f); prt.pivot = new Vector2(1f, 0.5f);
            prt.anchoredPosition = new Vector2(-92f, 0f); prt.sizeDelta = new Vector2(28f, 24f);
            Object.DestroyImmediate(play.GetComponent<LayoutElement>());
            SavePrefab(temp.gameObject, MotionRowPrefabPath);
        }

        static void BakePartGroupRowPrefab(Transform inputRow, Transform toggleRow)
        {
            var root = NewUi("PartGroupRow", null); root.sizeDelta = new Vector2(398f, 44f);
            var img = root.gameObject.AddComponent<Image>(); img.sprite = s_control; img.type = Image.Type.Sliced; img.color = UiTheme.Surface;
            var vlg = root.gameObject.AddComponent<VerticalLayoutGroup>(); vlg.padding = new RectOffset(8, 8, 6, 6); vlg.spacing = 4f;
            vlg.childControlWidth = true; vlg.childForceExpandWidth = true; vlg.childControlHeight = false; vlg.childForceExpandHeight = false;
            root.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            // 1행: 이름 / 접두사 / 버튼 3
            var line = NewUi("Line", root); line.sizeDelta = new Vector2(0, 32f);
            line.gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;
            var hlg = line.gameObject.AddComponent<HorizontalLayoutGroup>(); hlg.spacing = 6f; hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true; hlg.childControlHeight = true; hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;
            var srcInput = inputRow.Find("InputObject") ?? throw new Exception("UserName/InputObject 없음");
            var nameIf = CloneInput(srcInput, line, "Name", "그룹 이름", 110f, 0f);
            var prefIf = CloneInput(srcInput, line, "Prefixes", "드로어블 ID 접두사(쉼표 구분)", 60f, 1f);
            NewButton("Pick", line, "캐릭터에서 고르기", 118f);
            NewButton("Motions", line, "모션…", 60f);
            NewButton("Remove", line, "삭제", 48f);
            // 2행: 접힌 모션 목록(런타임에 MotionRow 채움)
            var list = AddListContainer(root, "MotionList"); list.gameObject.SetActive(false);
            SavePrefab(root.gameObject, PartGroupRowPrefabPath);
        }

        static TMP_InputField CloneInput(Transform srcInputObject, Transform parent, string name, string placeholder, float minWidth, float flexible)
        {
            var go = Object.Instantiate(srcInputObject.gameObject, parent);
            if (PrefabUtility.IsPartOfPrefabInstance(go)) PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name;
            var f = go.GetComponent<TMP_InputField>() ?? throw new Exception("TMP_InputField 없음");
            ClearPersistentCalls(f);
            f.SetTextWithoutNotify("");
            if (f.placeholder is TMP_Text ph) ph.text = placeholder;
            var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>(); le.minWidth = minWidth; le.flexibleWidth = flexible; le.preferredHeight = 28f;
            return f;
        }

        static void SavePrefab(GameObject temp, string path)
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            PrefabUtility.SaveAsPrefabAsset(temp, path, out bool ok);
            Object.DestroyImmediate(temp);
            if (!ok) throw new Exception("프리팹 저장 실패: " + path);
        }

        // ── 기본 팩토리(IntroSceneBaker 관례) ───────────────────────────────
        static RectTransform NewUi(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent != null) go.transform.SetParent(parent, false);
            go.layer = parent != null ? parent.gameObject.layer : 5;
            return (RectTransform)go.transform;
        }
        static void Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
        { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = offsetMin; rt.offsetMax = offsetMax; }
        static TMP_Text NewText(string name, Transform parent, string text, float size, Color color)
        {
            var rt = NewUi(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = s_font; t.text = text; t.fontSize = size; t.color = color; t.enableWordWrapping = false; t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }
        static Button NewButton(string name, Transform parent, string label, float width)
        {
            var rt = NewUi(name, parent); rt.sizeDelta = new Vector2(width, ButtonH);
            var img = rt.gameObject.AddComponent<Image>(); img.sprite = s_control; img.type = Image.Type.Sliced; img.color = UiTheme.Surface;
            var btn = rt.gameObject.AddComponent<Button>(); btn.targetGraphic = img;
            var colors = btn.colors; colors.highlightedColor = new Color(1, 1, 1, 0.9f); colors.pressedColor = UiTheme.AccentPressed; btn.colors = colors;
            var le = rt.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = width; le.preferredHeight = ButtonH; le.minHeight = ButtonH;
            var txt = NewText("Label", rt, label, 12f, UiTheme.TextPrimary); Stretch((RectTransform)txt.transform, Vector2.zero, Vector2.zero);
            txt.alignment = TextAlignmentOptions.Center; txt.raycastTarget = false;
            return btn;
        }
        static void SetText(Transform root, string path, string text)
        {
            var t = root.Find(path)?.GetComponent<TMP_Text>() ?? throw new Exception("텍스트 없음: " + path);
            t.text = text;
        }
        /// <summary>컴포넌트의 모든 UnityEvent 영속 리스너 제거(씬 배선 승계 방지).</summary>
        static void ClearPersistentCalls(Component c)
        {
            if (c == null) return;
            var so = new SerializedObject(c);
            var it = so.GetIterator(); bool changed = false;
            while (it.NextVisible(true))
                if (it.name == "m_PersistentCalls")
                { var calls = it.FindPropertyRelative("m_Calls"); if (calls != null && calls.arraySize > 0) { calls.arraySize = 0; changed = true; } }
            if (changed) so.ApplyModifiedPropertiesWithoutUndo();
        }
        static void WireSerialized(Component target, Dictionary<string, Object> fields)
        {
            var so = new SerializedObject(target);
            foreach (var kv in fields)
            {
                var p = so.FindProperty(kv.Key) ?? throw new Exception($"{target.GetType().Name}.{kv.Key} 없음");
                p.objectReferenceValue = kv.Value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        static void SelfCheck(Transform card, GameObject alert, GameObject win)
        {
            foreach (var n in new[] { "CardHeader", "CharacterSelect", "CharacterButtons/ImportButton", "CharacterButtons/DeleteButton", "CharacterButtons/OpenFolderButton", "CharacterButtons/MappingButton", "TextureQuality", "CharacterConfirm/ConfirmOk", "CharacterConfirm/ConfirmCancel", "CharacterConfirm/ConfirmText", "CharacterStatus" })
                if (card.Find(n) == null) throw new Exception("SelfCheck: CharacterCard/" + n + " 없음");
            foreach (var n in new[] { "Alert/Head/Text (TMP)", "Alert/Main/Text (TMP)", "Alert/Bottom/ok", "Alert/DialogClose" })
                if (alert.transform.Find(n) == null) throw new Exception("SelfCheck: CharacterAlert/" + n + " 없음");
            foreach (var n in new[] { "ChromeTitleBar/Close", "ResizeGrip", "Body/Viewport/Content/ExpressionCard/Expr_Happy", "Body/Viewport/Content/ExpressionCard/Expr_Loading", "Body/Viewport/Content/IdleCard/IdleList", "Body/Viewport/Content/TouchCard/TouchList", "Body/Viewport/Content/GroupCard/GroupList", "Body/Viewport/Content/GroupCard/GroupActions/AddGroup", "Body/Viewport/Content/DiagCard/DiagnosticsText", "Body/Viewport/Content/ConfirmCard/MapConfirm/ConfirmOk", "Actions/RescanButton", "Actions/AutoMapButton" })
                if (win.transform.Find(n) == null) throw new Exception("SelfCheck: CharacterMappingPanel/" + n + " 없음");
            if (win.GetComponent<WindowChrome>().CloseButton == null) throw new Exception("SelfCheck: WindowChrome.CloseButton 미배선");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(MotionRowPrefabPath) == null) throw new Exception("SelfCheck: MotionRow.prefab 없음");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PartGroupRowPrefabPath) == null) throw new Exception("SelfCheck: PartGroupRow.prefab 없음");
        }
    }
}
```
주의: `WindowChrome.CloseButton`이 `[SerializeField] private`이면 `WireSerialized` 키를 실제 필드명(예: `closeButton`)으로 맞춘다 — 구현 전에 `WindowChrome.cs`를 읽고 확인. `DraggableWindow.PrefsKeyPrefix/MinSize`, `WindowResizeGrip.Target/Window/MinSize`는 public 필드(탐색 결과).

- [ ] **Step 2: 헤드리스 실행 + 검증**
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -quit -projectPath "C:\Users\USERNAME\Documents\GitHub\ProjectLucia" -executeMethod ProjectLucia.EditorTools.CharacterUiBaker.Bake -logFile "$env:TEMP\lucia-bake.log"
```
확인: 로그에 `[CharacterUiBaker] 완료`, `error CS`/Exception 없음; `git diff --stat -- Assets/Scenes/MainScene.unity`(추가 수천 줄); `grep -c "CharacterMappingPanel\|CharacterCard\|CharacterAlert" Assets/Scenes/MainScene.unity` ≥ 3; `ls Assets/Prefabs/UiObject/MotionRow.prefab Assets/Prefabs/UiObject/PartGroupRow.prefab`; `PanelManager.panels` 3번 슬롯이 채워졌는지(`grep -n "panels:" -A 8 Assets/Scenes/MainScene.unity`). 실패 시 베이커 수정 후 재실행(멱등).

- [ ] **Step 3: 컴파일·테스트(Characters 필터) → PASS, 커밋**
```bash
git add Assets/Scripts/ProjectLucia/Editor/CharacterUiBaker.cs Assets/Scenes/MainScene.unity Assets/Prefabs/UiObject/MotionRow.prefab Assets/Prefabs/UiObject/PartGroupRow.prefab
git commit -m "feat(client): 캐릭터 UI 베이크 — Live2D 탭 캐릭터 카드·알림 팝업·매핑 창·행 프리팹 2종

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```
(`.meta` 포함. 프리팹은 리포 관례상 `Assets/Prefabs`가 추적되는지 `git ls-files Assets/Prefabs | head`로 확인 — 추적 중이면 add, 아니면 add 후 사용자에게 보고.)

## Task 5: 런타임 배선 ① — `CharacterAlert`·`CharacterCardController`·부트스트랩

**Files:**
- Create: `Assets/Scripts/ProjectLucia/GUI/CharacterUi/CharacterAlert.cs`
- Create: `Assets/Scripts/ProjectLucia/GUI/CharacterUi/CharacterCardController.cs`
- Modify: `Assets/Scripts/ProjectLucia/GUI/UiRuntimeBootstrap.cs` (창 Attach·클릭스루·컨트롤러 설치·부팅 실패 알림)
- Modify: `Assets/Scripts/ProjectLucia/GUI/GameManager.cs` (`CharacterCard` 프로퍼티)
- Modify: `Assets/Scripts/ProjectLucia/Server/SettingController.cs` (`OnSettings` 열기 시 `Refresh`)

- [ ] **Step 1: `CharacterAlert`**

```csharp
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectLucia.GUI.CharacterUi
{
    /// <summary>Dimmers/CharacterAlert(베이크) — 캐릭터 관련 메시지 팝업(스펙 §6.4). ✕는 WirePopupCloses가, ok는 여기서 배선.</summary>
    public static class CharacterAlert
    {
        const string Name = "CharacterAlert";
        static Transform s_dimmers;
        static bool s_wired;

        public static void Wire(Transform dimmers)
        {
            s_dimmers = dimmers;
            var popup = Popup();
            if (popup == null) { Debug.LogWarning("[CharacterAlert] Dimmers/CharacterAlert 미발견 — 베이커 미실행?"); return; }
            var ok = popup.Find("Alert/Bottom/ok")?.GetComponent<Button>();
            if (ok != null && !s_wired) { ok.onClick.AddListener(() => popup.gameObject.SetActive(false)); s_wired = true; }
        }

        public static void Show(string title, string message)
        {
            var popup = Popup();
            if (popup == null) { Debug.LogWarning($"[CharacterAlert:{title}] {message}"); return; }
            var head = popup.Find("Alert/Head/Text (TMP)")?.GetComponent<TMP_Text>();
            var main = popup.Find("Alert/Main/Text (TMP)")?.GetComponent<TMP_Text>();
            if (head != null) head.text = title;
            if (main != null) main.text = message;
            popup.gameObject.SetActive(true);
            popup.SetAsLastSibling();
        }

        static Transform Popup() => s_dimmers != null ? s_dimmers.Find(Name) : null;
    }
}
```

- [ ] **Step 2: `CharacterCardController`**

```csharp
using System.IO;
using ProjectLucia.Characters;
using ProjectLucia.Characters.Ui;
using ProjectLucia.Live2D;
using ProjectLucia.Windows;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectLucia.GUI.CharacterUi
{
    /// <summary>
    /// 설정창 Live2D 탭 "캐릭터" 카드 배선(스펙 §6.2). 선택·가져오기·삭제/기본 복원·폴더 열기·텍스처 품질·매핑 창 열기.
    /// 즉시 반영·즉시 저장 — 설정창 Draft/Apply/Cancel 대상이 아니다(스펙 예외).
    /// </summary>
    public sealed class CharacterCardController : MonoBehaviour
    {
        CharacterHost _host; CharacterScaleController _scale; Transform _card; GameObject _mappingPanel;
        TMP_Dropdown _select, _quality; Button _import, _delete, _openFolder, _mapping, _confirmOk, _confirmCancel;
        GameObject _confirmRow; TMP_Text _confirmText, _status, _deleteLabel;
        CharacterUiModel.Options _options = new CharacterUiModel.Options();
        string _lastError = "";
        bool _suppress;
        System.Action<LoadedCharacter> _onChanged;

        public void Bind(CharacterHost host, CharacterScaleController scale, Transform card, GameObject mappingPanel)
        {
            _host = host; _scale = scale; _card = card; _mappingPanel = mappingPanel;
            _select = card.Find("CharacterSelect")?.GetComponentInChildren<TMP_Dropdown>(true);
            _quality = card.Find("TextureQuality")?.GetComponentInChildren<TMP_Dropdown>(true);
            _import = Btn("CharacterButtons/ImportButton"); _delete = Btn("CharacterButtons/DeleteButton");
            _openFolder = Btn("CharacterButtons/OpenFolderButton"); _mapping = Btn("CharacterButtons/MappingButton");
            _confirmRow = card.Find("CharacterConfirm")?.gameObject;
            _confirmText = card.Find("CharacterConfirm/ConfirmText")?.GetComponent<TMP_Text>();
            _confirmOk = Btn("CharacterConfirm/ConfirmOk"); _confirmCancel = Btn("CharacterConfirm/ConfirmCancel");
            _status = card.Find("CharacterStatus")?.GetComponentInChildren<TMP_Text>(true);
            _deleteLabel = _delete != null ? _delete.GetComponentInChildren<TMP_Text>(true) : null;
            if (_select == null || _quality == null || _import == null || _delete == null || _openFolder == null || _mapping == null || _status == null)
            { Debug.LogError("[CharacterCard] 카드 위젯 결손 — 베이커(CharacterUiBaker) 미실행? 배선 중단"); enabled = false; return; }

            _select.onValueChanged.AddListener(OnSelect);
            _quality.onValueChanged.AddListener(OnQuality);
            _import.onClick.AddListener(OnImport);
            _delete.onClick.AddListener(OnDeleteOrRestore);
            _openFolder.onClick.AddListener(OnOpenFolder);
            _mapping.onClick.AddListener(OnOpenMapping);
            _confirmOk?.onClick.AddListener(OnConfirmOk);
            _confirmCancel?.onClick.AddListener(() => _confirmRow.SetActive(false));
            _onChanged = _ => Refresh();
            _host.CharacterChanged += _onChanged;
            Refresh();
        }

        Button Btn(string path) => _card.Find(path)?.GetComponent<Button>();
        void OnDestroy() { if (_host != null && _onChanged != null) _host.CharacterChanged -= _onChanged; }

        /// <summary>목록·선택·품질·버튼 상태 재동기화(설정창 열 때·교체 후 호출).</summary>
        public void Refresh()
        {
            if (_host == null || _select == null) return;
            var entries = _host.Library != null ? _host.Library.Scan() : new System.Collections.Generic.List<CharacterEntry>();
            var currentId = _host.Current != null ? _host.Current.Id : "";
            _options = CharacterUiModel.BuildCharacterOptions(entries, currentId);
            _suppress = true;
            _select.ClearOptions(); _select.AddOptions(_options.Labels); _select.SetValueWithoutNotify(_options.SelectedIndex); _select.RefreshShownValue();
            var q = _host.Current != null ? _host.Current.Manifest.TextureQuality : TextureQuality.Original;
            _quality.SetValueWithoutNotify(CharacterUiModel.TextureQualityToIndex(q)); _quality.RefreshShownValue();
            _suppress = false;
            bool isDefault = _host.Current != null && _host.Current.Entry.IsDefault;
            if (_deleteLabel != null) _deleteLabel.text = isDefault ? "기본 캐릭터 복원" : "삭제";
            if (_confirmRow != null) _confirmRow.SetActive(false);
            SetBusy(_host.IsLoading);
        }

        void SetBusy(bool busy)
        {
            foreach (var s in new Selectable[] { _select, _quality, _import, _delete, _openFolder, _mapping }) if (s != null) s.interactable = !busy;
            if (_status != null) _status.text = CharacterUiModel.StatusText(busy, _lastError);
        }

        void OnSelect(int index)
        {
            if (_suppress || index < 0 || index >= _options.Ids.Count) return;
            var id = _options.Ids[index];
            if (_host.Current != null && id == _host.Current.Id) return;
            Switch(id);
        }

        void Switch(string id)
        {
            _lastError = ""; SetBusy(true);
            if (_scale != null) _scale.FlushSave();     // 이전 캐릭터의 위치/배율 확정(디바운스 중이던 값) — Unity null 검사
            _host.SwitchTo(id, (ok, err) =>
            {
                if (!ok) { _lastError = err; CharacterAlert.Show("캐릭터 교체 실패", err); }
                Refresh();
            });
        }

        void OnQuality(int index)
        {
            if (_suppress || _host.Current == null) return;
            var q = CharacterUiModel.TextureQualityFromIndex(index);
            var m = _host.Current.Manifest;
            if (m.TextureQuality == q) return;
            m.TextureQuality = q;
            if (!m.Save(_host.Current.Entry.Dir)) { CharacterAlert.Show("저장 실패", "lucia.character.json을 저장하지 못했습니다."); return; }
            _lastError = ""; SetBusy(true);
            _host.ReloadCurrent((ok, err) => { if (!ok) { _lastError = err; CharacterAlert.Show("재로드 실패", err); } Refresh(); });
        }

        void OnImport()
        {
            var picked = WindowsFileBrowser.ShowDialog("Live2D 모델 선택", "Live2D 모델 (*.model3.json)|*.model3.json", "json");
            if (picked == null || picked.Length == 0) return;
            var r = _host.Library.Import(picked[0]);
            if (!r.Success) { _lastError = r.Error; CharacterAlert.Show("가져오기 실패", r.Error); Refresh(); return; }
            Switch(r.Entry.Id);   // 가져온 캐릭터로 곧바로 교체
        }

        void OnDeleteOrRestore()
        {
            if (_host.Current == null || _confirmRow == null) return;
            bool isDefault = _host.Current.Entry.IsDefault;
            if (_confirmText != null) _confirmText.text = isDefault
                ? "기본 캐릭터를 동봉 원본으로 되돌릴까요? 매핑 변경이 사라집니다."
                : $"'{_host.Current.Entry.DisplayName}' 캐릭터를 삭제할까요? 폴더가 통째로 지워집니다.";
            var okLabel = _confirmOk != null ? _confirmOk.GetComponentInChildren<TMP_Text>(true) : null;
            if (okLabel != null) okLabel.text = isDefault ? "복원" : "삭제";
            _confirmRow.SetActive(true);
        }

        void OnConfirmOk()
        {
            _confirmRow.SetActive(false);
            if (_host.Current == null) return;
            var cur = _host.Current.Entry;
            if (cur.IsDefault)
            {
                if (!_host.Library.RestoreDefault(out var err)) { CharacterAlert.Show("복원 실패", err); return; }
                Switch(CharacterPaths.DefaultId);
                return;
            }
            var id = cur.Id;
            // 삭제 대상이 현재 캐릭터 → 먼저 Lucia로 교체한 뒤 폴더 삭제(스펙 §6.2)
            _lastError = ""; SetBusy(true);
            if (_scale != null) _scale.FlushSave();
            _host.SwitchTo(CharacterPaths.DefaultId, (ok, err) =>
            {
                if (!ok) { _lastError = err; CharacterAlert.Show("교체 실패", err); Refresh(); return; }
                if (!_host.Library.Delete(id, out var derr)) CharacterAlert.Show("삭제 실패", derr);
                else
                {
                    ProjectLucia.Settings.SettingsService.Current.RemoveCharacterState(id);
                    ProjectLucia.Settings.SettingsService.Save();
                }
                Refresh();
            });
        }

        void OnOpenFolder()
        {
            if (_host.Current == null) return;
            var dir = _host.Current.Entry.Dir;
            if (Directory.Exists(dir)) Application.OpenURL("file:///" + dir.Replace('\\', '/'));
        }

        void OnOpenMapping()
        {
            if (_mappingPanel == null || _host.Current == null) return;
            _mappingPanel.SetActive(true);            // WindowAnimator.OnEnable → Show
            _mappingPanel.transform.SetAsLastSibling(); // Dimmers 아래로는 DraggableWindow가 다시 정리
        }
    }
}
```

- [ ] **Step 3: 부트스트랩·GameManager·SettingController 배선**
  - `GameManager.cs`: `public ProjectLucia.GUI.CharacterUi.CharacterCardController CharacterCard { get; set; }`.
  - `UiRuntimeBootstrap.Install`:
    1. 팝업/캔버스 그룹: `PreAttachCanvasGroup(panelManager, (int)UISettingEnums.PanelsEnum.CharacterMappingPanel);` (기존 두 호출 옆). `panelManager.Panels` 순회 등록은 이미 non-null 패널을 등록하므로 자동.
    2. 창: 기존 `AttachWindow` 2건 다음에
       ```csharp
            var mappingRt = AttachWindow(panelManager, (int)UISettingEnums.PanelsEnum.CharacterMappingPanel, "캐릭터 매핑",
                () => PanelGo(panelManager, (int)UISettingEnums.PanelsEnum.CharacterMappingPanel)?.SetActive(false));
            WireResizeGrip(mappingRt, clickThrough, "캐릭터 매핑");
       ```
    3. 알림: `WirePopupCloses(...)` 호출 뒤 `CharacterUi.CharacterAlert.Wire(dimmers);` (`dimmers`는 그 지점의 지역 변수 — 이름 확인).
    4. 카드 컨트롤러(설정 바인딩 설치 직후):
       ```csharp
            var charCardTr = settingRt != null ? settingRt.Find("ContentArea/Menu/Viewport/Content/CharacterCard") : null;
            if (charCardTr != null && charHost != null)
            {
                var cardCtrl = host.AddComponent<CharacterUi.CharacterCardController>();
                cardCtrl.Bind(charHost, scaleCtrl, charCardTr, mappingRt != null ? mappingRt.gameObject : null);
                gm.CharacterCard = cardCtrl;
            }
            else Debug.LogWarning("[UiBootstrap] CharacterCard 미발견 — 캐릭터 블록 배선 생략(베이커 미실행?)");
       ```
       (`settingRt`/`scaleCtrl`/`charHost`/`host`는 기존 지역 변수.)
    5. 부팅 실패 알림(Install 마지막): `if (charHost != null && charHost.Current == null) CharacterUi.CharacterAlert.Show("캐릭터", "캐릭터를 불러오지 못했습니다. 설정 > Live2D > 캐릭터에서 '기본 캐릭터 복원'을 눌러 주세요.");`
  - `SettingController.OnSettings()` 열기 분기(`TabInteractable(...)` 뒤): `GameManager.Instance?.CharacterCard?.Refresh();`.

- [ ] **Step 4: 컴파일·테스트(Characters+Settings 필터, error CS 0) → 커밋**
```bash
git add Assets/Scripts/ProjectLucia/GUI/CharacterUi/CharacterAlert.cs Assets/Scripts/ProjectLucia/GUI/CharacterUi/CharacterCardController.cs Assets/Scripts/ProjectLucia/GUI/UiRuntimeBootstrap.cs Assets/Scripts/ProjectLucia/GUI/GameManager.cs Assets/Scripts/ProjectLucia/Server/SettingController.cs
git commit -m "feat(client): 캐릭터 블록 배선 — 선택/가져오기/삭제·복원/폴더/텍스처 품질·알림 팝업·매핑 창 Attach

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

## Task 6: 런타임 배선 ② — `CharacterMappingController`(표정·모션·파츠 그룹·진단·다시 스캔·자동 매핑)

**Files:**
- Create: `Assets/Scripts/ProjectLucia/GUI/CharacterUi/CharacterMappingController.cs`
- Modify: `Assets/Scripts/ProjectLucia/GUI/UiRuntimeBootstrap.cs` (컨트롤러 설치)

- [ ] **Step 1: 컨트롤러 작성**

```csharp
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ProjectLucia.Characters;
using ProjectLucia.Characters.Ui;
using ProjectLucia.Live2D;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CubismDrawable = Live2D.Cubism.Core.CubismDrawable;   // 네임스페이스 안에서 Live2D.는 ProjectLucia.Live2D로 해석되므로 별칭 필수

namespace ProjectLucia.GUI.CharacterUi
{
    /// <summary>
    /// "캐릭터 매핑" 창(스펙 §6.2 매핑 패널). 열릴 때 현재 캐릭터의 매니페스트로 채우고, 모든 변경은
    /// 즉시 저장(lucia.character.json) + 즉시 반영(표정/모션 재빌드, 모델 재로드 없음).
    /// 가변 행(모션 체크리스트·파츠 그룹)은 프리팹(MotionRow/PartGroupRow)을 런타임 생성.
    /// </summary>
    public sealed class CharacterMappingController : MonoBehaviour
    {
        const string MotionRowPrefab = "MotionRow", PartGroupRowPrefab = "PartGroupRow";
        CharacterHost _host; EmotialController _emotial; CharacterDragController _drag; GameObject _motionRowPrefab, _groupRowPrefab;
        Transform _content; TMP_Text _diag; GameObject _confirmCard;
        readonly Dictionary<string, TMP_Dropdown> _exprDd = new Dictionary<string, TMP_Dropdown>();
        readonly Dictionary<string, CharacterUiModel.Options> _exprOpt = new Dictionary<string, CharacterUiModel.Options>();
        Transform _idleList, _touchList, _groupList;
        List<string> _files = new List<string>();
        bool _suppress; int _pickingGroup = -1; Coroutine _previewCo;

        public void Bind(CharacterHost host, EmotialController emotial, CharacterDragController drag, GameObject motionRowPrefab, GameObject groupRowPrefab)
        {
            _host = host; _emotial = emotial; _drag = drag; _motionRowPrefab = motionRowPrefab; _groupRowPrefab = groupRowPrefab;
            _content = transform.Find("Body/Viewport/Content");
            if (_content == null) { Debug.LogError("[CharacterMapping] Body/Viewport/Content 없음 — 베이커 미실행?"); enabled = false; return; }
            foreach (var slot in EmotionSlots.All)
            {
                var dd = _content.Find("ExpressionCard/Expr_" + slot)?.GetComponentInChildren<TMP_Dropdown>(true);
                if (dd == null) { Debug.LogError("[CharacterMapping] Expr_" + slot + " 없음"); continue; }
                var s = slot; dd.onValueChanged.AddListener(i => OnExpression(s, i));
                _exprDd[slot] = dd;
            }
            _idleList = _content.Find("IdleCard/IdleList"); _touchList = _content.Find("TouchCard/TouchList"); _groupList = _content.Find("GroupCard/GroupList");
            _diag = _content.Find("DiagCard/DiagnosticsText")?.GetComponent<TMP_Text>();
            _confirmCard = _content.Find("ConfirmCard")?.gameObject;
            _content.Find("GroupCard/GroupActions/AddGroup")?.GetComponent<Button>()?.onClick.AddListener(OnAddGroup);
            transform.Find("Actions/RescanButton")?.GetComponent<Button>()?.onClick.AddListener(Populate);
            transform.Find("Actions/AutoMapButton")?.GetComponent<Button>()?.onClick.AddListener(() => _confirmCard?.SetActive(true));
            _content.Find("ConfirmCard/MapConfirm/ConfirmOk")?.GetComponent<Button>()?.onClick.AddListener(OnAutoMap);
            _content.Find("ConfirmCard/MapConfirm/ConfirmCancel")?.GetComponent<Button>()?.onClick.AddListener(() => _confirmCard?.SetActive(false));
            if (_drag != null) _drag.CharacterClicked += OnCharacterClicked;
            _host.CharacterChanged += _ => { if (isActiveAndEnabled) Populate(); };
        }

        void OnEnable() { if (_host != null) Populate(); }
        void OnDisable() { _pickingGroup = -1; StopPreview(); }
        void OnDestroy() { if (_drag != null) _drag.CharacterClicked -= OnCharacterClicked; }

        LoadedCharacter C => _host != null ? _host.Current : null;
        CharacterManifest M => C?.Manifest;

        // ── 채우기 ─────────────────────────────────────────────────────────
        public void Populate()
        {
            if (C == null || M == null) return;
            _confirmCard?.SetActive(false);
            _files = CharacterLibrary.RelativeFiles(C.Entry.Dir).ToList();
            _suppress = true;
            foreach (var slot in EmotionSlots.All)
            {
                if (!_exprDd.TryGetValue(slot, out var dd)) continue;
                var opt = CharacterUiModel.BuildExpressionOptions(_files, M.ExpressionFor(slot));
                _exprOpt[slot] = opt;
                dd.ClearOptions(); dd.AddOptions(opt.Labels); dd.SetValueWithoutNotify(opt.SelectedIndex); dd.RefreshShownValue();
            }
            _suppress = false;
            FillMotionList(_idleList, M.idleMotions, (file, on) => { M.idleMotions = CharacterUiModel.ToggleInList(M.idleMotions, file, on); SaveAndRebuildMotions(); });
            FillMotionList(_touchList, M.touchMotions, (file, on) => { M.touchMotions = CharacterUiModel.ToggleInList(M.touchMotions, file, on); SaveAndRebuildMotions(); });
            FillGroups();
            if (_diag != null) _diag.text = CharacterUiModel.BuildDiagnosticsText(C.Entry, C.Diagnostics);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)_content);
        }

        void FillMotionList(Transform list, string[] selected, System.Action<string, bool> onToggle)
        {
            if (list == null) return;
            Clear(list);
            foreach (var file in CharacterUiModel.MotionFiles(_files))
            {
                var row = Instantiate(_motionRowPrefab, list); row.name = file;
                var lbl = row.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>(); if (lbl != null) lbl.text = file;
                var tg = row.GetComponent<Toggle>();
                if (tg != null) { tg.SetIsOnWithoutNotify(CharacterUiModel.Contains(selected, file)); var f = file; tg.onValueChanged.AddListener(on => { if (!_suppress) onToggle(f, on); }); }
                var play = row.transform.Find("Play")?.GetComponent<Button>();
                if (play != null) { var f = file; play.onClick.AddListener(() => PreviewMotion(f)); }
            }
        }

        void FillGroups()
        {
            if (_groupList == null) return;
            Clear(_groupList);
            for (int gi = 0; gi < M.partGroups.Length; gi++)
            {
                var g = M.partGroups[gi]; int index = gi;
                var row = Instantiate(_groupRowPrefab, _groupList); row.name = "Group_" + gi;
                var nameIf = row.transform.Find("Line/Name")?.GetComponent<TMP_InputField>();
                var prefIf = row.transform.Find("Line/Prefixes")?.GetComponent<TMP_InputField>();
                if (nameIf != null) { nameIf.SetTextWithoutNotify(g.name); nameIf.onEndEdit.AddListener(v => { g.name = v.Trim(); SaveManifest(); }); }
                if (prefIf != null) { prefIf.SetTextWithoutNotify(CharacterUiModel.JoinPrefixes(g.drawableIdPrefixes)); prefIf.onEndEdit.AddListener(v => { g.drawableIdPrefixes = CharacterUiModel.ParsePrefixes(v); SaveManifest(); }); }
                row.transform.Find("Line/Pick")?.GetComponent<Button>()?.onClick.AddListener(() => ArmPick(index));
                row.transform.Find("Line/Remove")?.GetComponent<Button>()?.onClick.AddListener(() =>
                {
                    var l = M.partGroups.ToList(); l.RemoveAt(index); M.partGroups = l.ToArray(); SaveManifest(); Populate();
                });
                var list = row.transform.Find("MotionList");
                row.transform.Find("Line/Motions")?.GetComponent<Button>()?.onClick.AddListener(() =>
                {
                    if (list == null) return;
                    bool open = !list.gameObject.activeSelf; list.gameObject.SetActive(open);
                    if (open) FillMotionList(list, g.motions, (file, on) => { g.motions = CharacterUiModel.ToggleInList(g.motions, file, on); SaveAndRebuildMotions(); });
                    LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)_content);
                });
            }
        }

        static void Clear(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject); }

        // ── 변경 반영 ───────────────────────────────────────────────────────
        void OnExpression(string slot, int index)
        {
            if (_suppress || M == null || !_exprOpt.TryGetValue(slot, out var opt)) return;
            var file = CharacterUiModel.ExpressionFileFromIndex(opt, index);
            M.SetExpression(slot, file);
            SaveManifest();
            CharacterLoader.RebuildExpressions(C);
            if (!string.IsNullOrEmpty(file) && C.SlotToIndex.TryGetValue(slot, out var idx)) StartPreviewExpression(idx);
        }

        void StartPreviewExpression(int index)
        {
            StopPreview();
            _previewCo = StartCoroutine(PreviewExpressionCo(index));
        }
        IEnumerator PreviewExpressionCo(int index)
        {
            if (C?.Expression == null) yield break;
            C.Expression.CurrentExpressionIndex = index;
            yield return new WaitForSeconds(3f);
            if (C?.Expression != null) C.Expression.CurrentExpressionIndex = -1;
            _previewCo = null;
        }
        void StopPreview() { if (_previewCo != null) { StopCoroutine(_previewCo); _previewCo = null; } }

        void PreviewMotion(string file)
        {
            var clip = CharacterLoader.LoadMotionForPreview(C, file);
            if (clip == null) { CharacterAlert.Show("모션", "모션 파일을 읽을 수 없습니다: " + file); return; }
            _emotial?.PlayMotion(clip);
        }

        void SaveManifest()
        {
            if (C == null) return;
            if (!M.Save(C.Entry.Dir)) CharacterAlert.Show("저장 실패", "lucia.character.json을 저장하지 못했습니다.");
        }
        void SaveAndRebuildMotions() { SaveManifest(); CharacterLoader.RebuildMotions(C); }

        void OnAddGroup()
        {
            if (M == null) return;
            var l = M.partGroups.ToList(); l.Add(new PartGroup { name = "그룹 " + (l.Count + 1) }); M.partGroups = l.ToArray();
            SaveManifest(); Populate();
        }

        // "캐릭터에서 고르기": 다음 캐릭터 클릭 1회를 가로채 드로어블 ID를 접두사에 추가
        void ArmPick(int groupIndex) { _pickingGroup = groupIndex; if (_diag != null) _diag.text = "캐릭터의 원하는 부위를 클릭하세요… (창을 닫으면 취소)"; }
        void OnCharacterClicked(CubismDrawable drawable)
        {
            if (_pickingGroup < 0 || M == null || drawable == null) return;
            if (_pickingGroup < M.partGroups.Length)
            {
                var g = M.partGroups[_pickingGroup];
                g.drawableIdPrefixes = CharacterUiModel.ToggleInList(g.drawableIdPrefixes, drawable.name, true);
                SaveManifest();
            }
            _pickingGroup = -1;
            Populate();
        }

        void OnAutoMap()
        {
            _confirmCard?.SetActive(false);
            if (C == null) return;
            var info = Model3Reader.FromFile(Path.Combine(C.Entry.Dir, M.model3));
            var fresh = CharacterAutoMapper.Build(info, M.model3, CharacterLibrary.RelativeFiles(C.Entry.Dir), M.displayName);
            fresh.TextureQuality = M.TextureQuality;   // 품질은 매핑이 아니므로 보존
            C.Entry.Manifest = fresh;
            SaveManifest();
            CharacterLoader.RebuildExpressions(C);
            CharacterLoader.RebuildMotions(C);
            Populate();
        }
    }
}
```
주의: `LoadedCharacter.Manifest`는 `Entry.Manifest`를 돌려주는 프로퍼티(1부)이므로 `C.Entry.Manifest = fresh`로 교체하면 `M`도 바뀐다. `EmotialController`는 매 호출 `_character.Manifest`를 읽으므로 즉시 반영된다(1부 구현 확인). 터치 시 `PlayTouch`는 `_drag.CharacterClicked` 구독으로 계속 동작 — 고르기 모드에서도 터치 모션이 같이 재생되는데, 그것은 허용(원하면 `_pickingGroup>=0`일 때 `EmotialController`에 무시 플래그를 두는 것은 후속).

- [ ] **Step 2: 프리팹 참조 직렬화 + 부트스트랩 설치**

행 프리팹은 `Assets/Prefabs/UiObject/`(Resources 아님)에 있으므로 런타임 `Resources.Load`가 불가하다. **베이커가 창 루트에 `CharacterMappingController`를 미리 붙이고 프리팹 참조를 직렬화**한다. 컨트롤러에 필드/오버로드 추가:
```csharp
        [SerializeField] GameObject motionRowPrefab; [SerializeField] GameObject groupRowPrefab;   // CharacterUiBaker가 채움
        public void Bind(CharacterHost host, EmotialController emotial, CharacterDragController drag) => Bind(host, emotial, drag, motionRowPrefab, groupRowPrefab);
```
베이커(`Bake()`의 매핑 창 절 마지막)에 추가:
```csharp
            var mapCtrl = win.GetComponent<ProjectLucia.GUI.CharacterUi.CharacterMappingController>() ?? win.AddComponent<ProjectLucia.GUI.CharacterUi.CharacterMappingController>();
            WireSerialized(mapCtrl, new Dictionary<string, Object> {
                { "motionRowPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(MotionRowPrefabPath) },
                { "groupRowPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(PartGroupRowPrefabPath) } });
```
그리고 부트스트랩:
```csharp
            if (mappingRt != null && charHost != null)
            {
                var mapCtrl = mappingRt.GetComponent<CharacterUi.CharacterMappingController>();
                var emotial = gm.EmotialController != null ? gm.EmotialController : Object.FindFirstObjectByType<EmotialController>();
                if (mapCtrl != null) mapCtrl.Bind(charHost, emotial, drag);
                else Debug.LogWarning("[UiBootstrap] CharacterMappingController 미부착 — 베이커 재실행 필요");
            }
```

- [ ] **Step 3: 베이커 재실행(헤드리스, 멱등) → 씬 diff 확인 → 컴파일·테스트 → 커밋**
```bash
git add Assets/Scripts/ProjectLucia/GUI/CharacterUi/CharacterMappingController.cs Assets/Scripts/ProjectLucia/GUI/UiRuntimeBootstrap.cs Assets/Scripts/ProjectLucia/Editor/CharacterUiBaker.cs Assets/Scenes/MainScene.unity
git commit -m "feat(client): 캐릭터 매핑 창 — 표정 슬롯·대기/터치 체크리스트·파츠 그룹(캐릭터에서 고르기)·진단·다시 스캔·자동 매핑

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

## Task 7: 마무리 — 가이드 문구·문서·전체 테스트·수동 검증

**Files:**
- Modify: `Assets/Scripts/ProjectLucia/GUI/GuideViewer.cs` (내장 가이드 `Sections`에 "캐릭터 교체" 항목 1개: "설정 > Live2D > 캐릭터에서 다른 Live2D 모델(*.model3.json)을 가져오고 교체할 수 있습니다. 표정·모션 매핑은 '매핑 편집…'에서.")
- Modify: `docs/superpowers/specs/2026-08-15-live2d-character-swap-design.md` §7.2 진행 기록에 4~5단계 완료 표시, §6.2에 구현 메모(인라인 확인 행·`CharacterAlert`·`PanelsEnum.CharacterMappingPanel`)
- Modify: `docs/superpowers/plans/2026-08-15-live2d-character-swap-ui.md` 하단 검증 기록

- [ ] **Step 1: 가이드 문구 + 문서 갱신, 전체 EditMode 스위트 실행(실패 = 기존 ORT 1건만) → 커밋**
```bash
git add Assets/Scripts/ProjectLucia/GUI/GuideViewer.cs docs/superpowers/specs/2026-08-15-live2d-character-swap-design.md docs/superpowers/plans/2026-08-15-live2d-character-swap-ui.md
git commit -m "docs(client): 캐릭터 교체 2부(UI) 완료 기록 — 가이드 문구·검증 기록

Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>"
```

- [ ] **Step 2: 수동 검증(사람) — 에디터 플레이**
  1. 설정 > Live2D 맨 위 "캐릭터" 카드: 드롭다운에 `멜리사3`, 텍스처 품질 `원본`, 삭제 버튼이 "기본 캐릭터 복원"으로 표시.
  2. 가져오기… → 타사 model3.json(Cubism 샘플 히요리 권장) 선택 → 복사·자동 매핑 후 즉시 교체, 크기가 멜리사3와 비슷한 화면 높이, 클릭 터치/대기 모션 동작. 드롭다운에 항목 추가.
  3. 드롭다운으로 멜리사3 ↔ 가져온 캐릭터 왕복: 각자의 위치·배율 기억, 로딩 중 버튼 잠금·"불러오는 중…" 표시.
  4. 텍스처 품질 `축소 2048` → 재로드 후 표시 유지(진단에 텍스처 크기 반영).
  5. 매핑 편집…: 표정 슬롯 변경 시 3초 미리보기·즉시 저장(`lucia.character.json` 확인), 대기/터치 체크 토글 → ▶ 재생, 그룹 추가 → "캐릭터에서 고르기" → 캐릭터 클릭 → 접두사에 드로어블 ID 추가, 모션… 펼침, 삭제, 다시 스캔, 자동 매핑으로 되돌리기(인라인 확인).
  6. 가져온 캐릭터 삭제(인라인 확인) → Lucia로 교체 후 폴더 삭제·목록 갱신; 기본 캐릭터 복원 → 매니페스트 원복.
  7. `Characters/Lucia`를 지우고 기동 → 자동 복사; `CharacterPacks`를 임시로 옮기고 기동 → 알림 팝업 "캐릭터를 불러오지 못했습니다…" 표시 후 UI 정상.
  8. 설정창 적용/취소가 캐릭터 선택에 영향 없음(즉시 반영 예외), 창 위치 기억(`Win_CharMap`).
  9. 실빌드 후 동일 시나리오 1회.

---

## 검증 기록

- 2026-08-15 Task 1~7 자동 구현 완료(서브에이전트 주도, 태스크별 스펙·품질 리뷰). 커밋: 32374075(1) 81b780ab+9a733010(2) f9602818(3) f96c86cc(4) 81633ec5(5) 5e7312c0+bd0f09d3(6) + 문서 커밋(7). 전체 EditMode 366 중 365 통과(실패 1 = 기존 `OrtUnityEnvTest`).
- 베이크 실측: 씬 GO 463→614(삭제 0), `panels[3]`=CharacterMappingPanel, 프리팹 `MotionRow/PartGroupRow` 추적 커밋. 플랜 대비 조정: 카드는 `SetAsFirstSibling`, `UserName/InputObject`는 씬에서 `UserNameInput`으로 개명돼 컴포넌트 탐색, 드롭다운 자식은 `Dropdown`으로 통일, `textWrappingMode` 사용, 최상위 prefab 루트일 때만 Unpack, `ConfirmCard`는 스크롤 본문 마지막.
- 리뷰 수리: 매핑 창 `SetAsLastSibling` 제거(Dimmers/LockPanel 경계 준수), 미리보기 중단 시 표정 -1 복원, 자동 매핑 시 model3 미판독 가드, `CharacterAlert/cancel` QuitGame 영속 호출 제거, `CharacterAlert` 재배선 래치, 로더 재빌드 후 표정 컨트롤러 재동기화.
- 2026-08-16 3부(마무리) 완료 — 대용량 가져오기 프리즈(비동기 복사+진행 표시)·버튼 2줄·고르기 중 터치 억제·진단 누적 해소는 `2026-08-16-live2d-character-swap-finish.md` 참조(2fcbe576~099692e0).
- **수동 검증 대기(사람)**: Task 7 Step 2의 9항목 + 리뷰 추가 항목(매핑 창 열린 채 알림 팝업이 앞에 뜨는지·잠금 화면 미가림, 폴더 열기 한글/공백 경로, 자동 매핑 확인 카드 가시성, 대용량 모델 가져오기 프리즈).
