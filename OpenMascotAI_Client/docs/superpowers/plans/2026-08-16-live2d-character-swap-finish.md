# Live2D 캐릭터 교체 시스템 — 3부: 마무리·머지 준비 구현 계획

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 스펙 `docs/superpowers/specs/2026-08-15-live2d-character-swap-design.md` §8의 이월 10항목을 처리하고, 브랜치 `ui-layout-rebuild`를 통합 가능한 상태로 만든다(새 기능 없음).

**Architecture:** 기존 파일에 대한 국소 수정 위주. 순수 로직 변경(팽창 병렬화·진단 분리·설정 Obsolete·가져오기 분할)은 EditMode 테스트로 고정하고, UI 변경(버튼 2줄)은 베이커 재실행으로 씬에 굽는다.

**Tech Stack:** Unity 6000.3.5f2, Cubism SDK 5-r.3, NUnit EditMode, `System.Threading.Tasks`.

**작업 규칙(1·2부와 동일)** — 리포 루트는 홈 디렉터리(`cd C:/Users/USERNAME/Documents/GitHub/ProjectLucia` 후 상대 경로 `git add`, `git status`는 경로 한정, commit 5분 타임아웃 후 `git log --oneline -1` 확인). 테스트: **Unity 에디터가 열려 있으면 닫지 말고 BLOCKED 보고**. `& "C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe" -batchmode -projectPath "…\ProjectLucia" -runTests -testPlatform EditMode -testFilter "ProjectLucia.Characters.Tests|ProjectLucia.Settings.Tests" -testResults "$env:TEMP\lucia-tests.xml" -logFile "$env:TEMP\lucia-tests.log"`(**`-quit` 금지**), `Get-Process Unity`가 사라질 때까지 대기 후 XML 확인. 베이커: `-batchmode -quit -executeMethod ProjectLucia.EditorTools.CharacterUiBaker.Bake`. 커밋 메시지 `refactor(client)/fix(client)/perf(client)/docs(client)` + `Co-Authored-By: Claude Fable 5 <noreply@anthropic.com>`. 현재 기준선: Characters 103 · Settings 70(합계 173) 통과.

---

## 파일 구조

| 경로 | 변경 |
|---|---|
| `Assets/Scripts/ProjectLucia/Characters/AlphaDilation.cs` | 레벨별 색 계산 병렬화 |
| `Assets/Scripts/ProjectLucia/Characters/CharacterLoader.cs` | `LoadedCharacter.RebuildDiagnostics`, 재빌드 진단 분리 |
| `Assets/Scripts/ProjectLucia/Characters/Ui/CharacterUiModel.cs` | `BuildDiagnosticsText(entry, load, rebuild)` 오버로드 + 안내 문구 상수 |
| `Assets/Scripts/ProjectLucia/Characters/CharacterLibrary.cs` | `CopyDirectory(progress)`, `ValidateImport`, `FinishImport` 분할(`Import`는 둘을 합성) |
| `Assets/Scripts/ProjectLucia/Characters/CharacterHost.cs` | `ImportAsync`, `Adopt` 저장 생략·로그 요약 |
| `Assets/Scripts/ProjectLucia/Settings/AppSettings.cs` | v1 필드 `[Obsolete]` + pragma |
| `Assets/Scripts/ProjectLucia/Live2D/EmotialController.cs` | `SuppressTouch` |
| `Assets/Scripts/ProjectLucia/GUI/CharacterUi/CharacterMappingController.cs` | 고르기 억제 토글·진단 표시·자동 매핑 안내 |
| `Assets/Scripts/ProjectLucia/GUI/CharacterUi/CharacterCardController.cs` | 비동기 가져오기 + 진행 상태·버튼 경로 |
| `Assets/Scripts/ProjectLucia/Editor/CharacterUiBaker.cs` | 버튼 2줄 + SelfCheck |
| `Assets/Scenes/MainScene.unity`, `Assets/Prefabs/UiObject/*.prefab` | 재베이크 산출 |
| 테스트: `Assets/Tests/EditMode/Characters/{AlphaDilationTests,CharacterUiModelTests,CharacterLibraryTests,CharacterLoaderRebuildTests,CharacterHostTests}.cs`, `Assets/Tests/EditMode/Settings/CharactersSettingsTests.cs` | 추가 |
| 문서: 스펙 §7.2/§8, 1·2부 계획 검증 기록, `GuideViewer.cs`, 메모리 | 마감 |

---

## Task 1: 알파 팽창 레벨 계산 병렬화 (§8-1)

**Files:** Modify `Assets/Scripts/ProjectLucia/Characters/AlphaDilation.cs`; Test `Assets/Tests/EditMode/Characters/AlphaDilationTests.cs`

- [ ] **Step 1: 실패 테스트** — 결정성·순차 동일성·성능 힌트:
```csharp
        [Test]
        public void Dilate_ParallelMatchesSequential_OnNoisyImage()
        {
            int w = 257, h = 131;   // 홀수 크기: 청크 경계 검증
            var rnd = new System.Random(12345);
            var src = new Color32[w * h];
            for (int i = 0; i < src.Length; i++)
            {
                bool opaque = rnd.Next(100) < 30;
                src[i] = opaque ? new Color32((byte)rnd.Next(256), (byte)rnd.Next(256), (byte)rnd.Next(256), 255) : new Color32(255, 255, 255, 0);
            }
            var a = (Color32[])src.Clone(); var b = (Color32[])src.Clone();
            int na = AlphaDilation.Dilate(a, w, h, 6, parallel: false);
            int nb = AlphaDilation.Dilate(b, w, h, 6, parallel: true);
            Assert.AreEqual(na, nb);
            for (int i = 0; i < a.Length; i++)
                if (!a[i].Equals(b[i])) Assert.Fail($"pixel {i} differs: {a[i]} vs {b[i]}");
        }
```
- [ ] **Step 2: 실행 → 실패(오버로드 없음)**
- [ ] **Step 3: 구현** — `Dilate(Color32[] px, int width, int height, int maxDepth = DefaultMaxDepth, bool parallel = true)`. 레벨 (a) 단계를 병렬화:
```csharp
                // (a) 이번 레벨의 색 계산 — 프런티어 텍셀은 각자 자기 칸만 쓰고, 재료는 직전 레벨까지 확정된 Solid만
                //     읽으므로 청크 병렬화가 결과를 바꾸지 않는다(테스트로 순차와 바이트 동일 보장).
                int filledThisLevel = 0;
                var fr = frontier;   // 람다 캡처용
                if (parallel && fr.Count >= ParallelThreshold)
                {
                    int chunks = System.Environment.ProcessorCount * 4;
                    int chunkSize = (fr.Count + chunks - 1) / chunks;
                    var counts = new int[chunks];
                    Parallel.For(0, chunks, ci =>
                    {
                        int start = ci * chunkSize, end = System.Math.Min(fr.Count, start + chunkSize);
                        int local = 0;
                        for (int k = start; k < end; k++)
                        {
                            int i = fr[k]; int x = i % width, y = i / width;
                            if (TryAverage8(px, visited, width, height, x, y, out var c)) { px[i] = new Color32(c.r, c.g, c.b, px[i].a); local++; }
                        }
                        counts[ci] = local;
                    });
                    foreach (var n in counts) filledThisLevel += n;
                }
                else
                {
                    foreach (var i in fr) { int x = i % width, y = i / width; if (TryAverage8(px, visited, width, height, x, y, out var c)) { px[i] = new Color32(c.r, c.g, c.b, px[i].a); filledThisLevel++; } }
                }
                filled += filledThisLevel;
```
`const int ParallelThreshold = 4096;`. (b)(c) 단계는 순차 유지(다음 프런티어 순서 결정성).
- [ ] **Step 4: 실행 → PASS.** 커밋 `perf(client): 알파 팽창 레벨 계산 병렬화 — 순차와 바이트 동일 보장`.

## Task 2: 진단 분리 — 로드 진단 불변 + 재빌드 진단 (§8-5, §8-9)

**Files:** Modify `CharacterLoader.cs`, `Characters/Ui/CharacterUiModel.cs`, `GUI/CharacterUi/CharacterMappingController.cs`; Tests `CharacterLoaderRebuildTests.cs`, `CharacterUiModelTests.cs`

- [ ] **Step 1: 실패 테스트**
  - `CharacterUiModelTests`: 
```csharp
        [Test]
        public void DiagnosticsText_ThreeSection_WithRebuildAndFooter()
        {
            var e = new CharacterEntry { Id = "A" }; e.Warnings.Add("W1");
            var t = CharacterUiModel.BuildDiagnosticsText(e, new[] { "L1" }, new[] { "R1" });
            StringAssert.StartsWith("⚠ W1\nL1", t);
            StringAssert.Contains(CharacterUiModel.RebuildHeader + "\nR1", t);
            StringAssert.EndsWith(CharacterUiModel.DiagnosticsFooter, t);
            var noRebuild = CharacterUiModel.BuildDiagnosticsText(e, new[] { "L1" }, new string[0]);
            Assert.IsFalse(noRebuild.Contains(CharacterUiModel.RebuildHeader));
        }
```
  - `CharacterLoaderRebuildTests`: `RebuildExpressions` 두 번 호출해도 `_c.Diagnostics.Count`는 변하지 않고, `_c.RebuildDiagnostics`는 마지막 호출 내용만 담는다(누락 파일을 매니페스트에 넣어 "표정 파일 없음" 1줄이 정확히 1개인지 확인: `_c.Manifest.SetExpression(EmotionSlots.Happy, "nope.exp3.json")` → Rebuild ×2 → `RebuildDiagnostics.Count(d => d.Contains("nope")) == 1`).
- [ ] **Step 2: 실행 → 실패**
- [ ] **Step 3: 구현** — `LoadedCharacter`: `public readonly List<string> RebuildDiagnostics = new List<string>();`. `CharacterLoader.RebuildExpressions/RebuildMotions`: 시작 시 `c.RebuildDiagnostics.Clear()`; `BuildExpressions/BuildMotions`에 `List<string> diag` 인자를 추가해 로드 시엔 `c.Diagnostics`, 재빌드 시엔 `c.RebuildDiagnostics`로 기록. `CharacterUiModel`: `public const string RebuildHeader = "— 최근 재빌드 —"; public const string DiagnosticsFooter = "(텍스처·파라미터 배선 정보는 캐릭터 재로드 후 갱신됩니다)";` + `BuildDiagnosticsText(CharacterEntry entry, IEnumerable<string> loadDiags, IEnumerable<string> rebuildDiags)`(기존 2인자 오버로드는 유지 — 푸터 없이). `CharacterMappingController.Populate`: 3인자 버전 사용; `OnAutoMap` 성공 시 `_diag.text`에 "자동 매핑으로 되돌렸습니다." 한 줄을 맨 앞에 붙여 표시(다음 Populate에서 사라짐).
- [ ] **Step 4: 실행 → PASS.** 커밋 `fix(client): 재빌드 진단 분리 — 로드 진단 불변·중복 누적 해소·재로드 안내 문구`.

## Task 3: 설정 v1 필드 `[Obsolete]` + Adopt 저장 생략·로그 요약 (§8-6, §8-7, §8-8)

**Files:** Modify `Settings/AppSettings.cs`, `Characters/CharacterHost.cs`; Tests `Settings/CharactersSettingsTests.cs`(pragma), `Characters/CharacterHostTests.cs`

- [ ] **Step 1: 실패 테스트(CharacterHostTests)**
```csharp
        [Test]
        public void Initialize_DoesNotRewriteSettings_WhenCurrentIdUnchanged()
        {
            SettingsService.Current.characters.currentId = "Lucia";
            Assert.IsTrue(SettingsService.Save());
            var path = SettingsService.FilePath;
            var before = File.GetLastWriteTimeUtc(path);
            System.Threading.Thread.Sleep(30);
            _host.Initialize(new LoaderContext { Parent = _go.transform }, _runtime, LuciaPack.PackRoot);
            Assert.AreEqual(before, File.GetLastWriteTimeUtc(path), "currentId가 같으면 부팅 Adopt가 settings.json을 다시 쓰지 않는다");
        }
```
- [ ] **Step 2: 실행 → 실패**
- [ ] **Step 3: 구현**
  - `AppSettings.CharacterSettings`: 다섯 필드에 `[System.Obsolete("v1 이관 전용 — characters.states를 사용", false)]`. `UpgradeSchema`·`Normalize` 안의 접근은 `#pragma warning disable 618 … restore 618`로 감싼다. 테스트 파일(`CharactersSettingsTests`, `LegacyMigrationTests`, `SettingsServiceTests` 중 해당 필드를 읽는 곳)도 pragma. `LegacyMigration.Migrate`가 v1 필드를 쓰지 않는지 확인(1부에서 states로 옮김).
  - `CharacterHost.Adopt`: 
```csharp
            var settings = SettingsService.Current;
            if (!string.Equals(settings.characters.currentId, next.Id, StringComparison.Ordinal))
            {
                settings.characters.currentId = next.Id;
                SettingsService.Save();
            }
            LogAdopt(next);
```
    `LogAdopt`: `misc.debug`면 기존처럼 전량, 아니면 요약 1줄 — 요약은 `next.Diagnostics`에서 "시선 파라미터"/"립싱크"/"호흡 파라미터"/"BaseScale" 포함 줄을 골라 `; `로 이어붙임(없으면 "진단 없음").
- [ ] **Step 4: 실행(Characters+Settings) → PASS.** 커밋 `refactor(client): v1 설정 필드 Obsolete·부팅 저장 생략·로드 로그 요약`.

## Task 4: 가져오기 비동기 — 복사 진행·검증/마무리 분할 (§8-4)

**Files:** Modify `CharacterLibrary.cs`, `CharacterHost.cs`, `GUI/CharacterUi/CharacterCardController.cs`; Tests `CharacterLibraryTests.cs`

- [ ] **Step 1: 실패 테스트**
```csharp
        [Test]
        public void CopyDirectory_ReportsProgress()
        {
            var src = Path.Combine(_external, "P"); WriteFake(src, "p");
            var seen = new List<(int done, int total)>();
            CharacterLibrary.CopyDirectory(src, Path.Combine(_external, "P2"), (d, t) => seen.Add((d, t)));
            Assert.Greater(seen.Count, 0);
            Assert.AreEqual(seen[^1].done, seen[^1].total);
            Assert.AreEqual(Directory.GetFiles(src, "*", SearchOption.AllDirectories).Length, seen[^1].total);
        }

        [Test]
        public void ValidateImport_ThenFinishImport_EqualsImport()
        {
            var lib = Lib(); lib.EnsureDefault(out _);
            var src = Path.Combine(_external, "Hiyori"); WriteFake(src, "hiyori");
            Assert.IsTrue(lib.ValidateImport(Path.Combine(src, "hiyori.model3.json"), out var plan, out var err), err);
            Assert.AreEqual("Hiyori", plan.Id);
            CharacterLibrary.CopyDirectory(plan.SourceDir, plan.DestinationDir);
            var r = lib.FinishImport(plan);
            Assert.IsTrue(r.Success, r.Error);
            Assert.AreEqual("Hiyori", r.Entry.Id);
            Assert.AreEqual("hiyori", r.Entry.Manifest.displayName);
        }
```
- [ ] **Step 2: 실행 → 실패**
- [ ] **Step 3: 구현**
  - `CopyDirectory(string src, string dst, Action<int,int> progress = null)` — 먼저 전체 파일 수를 세고 파일마다 `progress(done, total)`.
  - `public sealed class ImportPlan { public string Model3Path, SourceDir, Id, DestinationDir; public Model3Info Info; }`
  - `public bool ValidateImport(string model3Path, out ImportPlan plan, out string error)` — 기존 `Import`의 검증부(존재·확장자·루트 안팎·파싱·moc·텍스처·자기완결·id 결정) 그대로 이동.
  - `public ImportResult FinishImport(ImportPlan plan)` — 자동 매핑·매니페스트 저장·`Load`(실패 시 dst 삭제).
  - `Import(model3Path)` = `ValidateImport` → `CopyDirectory`(try/catch → dst 삭제) → `FinishImport` (동작 불변).
  - `CharacterHost.ImportAsync(string model3Path, Action<int,int> progress, Action<ImportResult> done)`: `ValidateImport` 실패면 즉시 done; 아니면 `IsLoading = true`, `Task.Run(() => CopyDirectory(plan.SourceDir, plan.DestinationDir, (d,t) => { Volatile.Write(ref _copyDone, d); Volatile.Write(ref _copyTotal, t); }))`, 코루틴에서 매 프레임 `progress(_copyDone, _copyTotal)`(값이 바뀔 때만) 호출·`task.IsCompleted` 대기 → 예외면 dst 삭제 후 done(Fail) → 성공이면 `FinishImport` → `IsLoading=false` → done. 
  - `CharacterCardController.OnImport`: `_host.ImportAsync(picked[0], (d,t) => { _status.text = $"복사 중… {d}/{t}"; }, r => { if (!r.Success) {…알림…; Refresh(); return;} Switch(r.Entry.Id); })`; 대화상자 직후 `SetBusy(true)`.
- [ ] **Step 4: 실행 → PASS.** 커밋 `feat(client): 캐릭터 가져오기 비동기 — 검증/복사/마무리 분할·복사 진행 표시`.

## Task 5: 고르기 중 터치 억제 (§8-2)

**Files:** Modify `Live2D/EmotialController.cs`, `GUI/CharacterUi/CharacterMappingController.cs`

- [ ] **Step 1: 구현** — `EmotialController`: `public bool SuppressTouch { get; set; }`; `PlayTouch` 첫 줄 `if (SuppressTouch) return;`. `CharacterMappingController`: `ArmPick` → `_emotial.SuppressTouch = true`; `OnCharacterClicked` 처리 끝·`OnDisable`·`Populate` 진입 시(무장 해제될 때) `false`. 억제 상태는 진단 라벨 문구("… 클릭하세요")로 이미 표시된다.
- [ ] **Step 2: 컴파일 확인(테스트 실행) → 커밋** `fix(client): 캐릭터에서 고르기 중 터치 모션 억제`.

## Task 6: 설정 카드 버튼 2줄 (§8-3) — 베이커·컨트롤러·재베이크

**Files:** Modify `Editor/CharacterUiBaker.cs`, `GUI/CharacterUi/CharacterCardController.cs`; 산출 `Assets/Scenes/MainScene.unity`, 프리팹

- [ ] **Step 1: 베이커** — `AddButtonRow(card, "CharacterButtons", 14f, ("ImportButton","가져오기…"), ("DeleteButton","삭제"))` + `AddButtonRow(card, "CharacterButtons2", 14f, ("OpenFolderButton","폴더 열기"), ("MappingButton","매핑 편집…"))`; SelfCheck 경로 갱신(`CharacterButtons2/OpenFolderButton`, `CharacterButtons2/MappingButton`). 컨트롤러 `Btn("CharacterButtons2/OpenFolderButton")`, `Btn("CharacterButtons2/MappingButton")`.
- [ ] **Step 2: 헤드리스 재베이크 → `[CharacterUiBaker] 완료`, GO 수 +1(=621), panels[3]·프리팹 참조 비영, 컴파일 테스트 → 커밋** `fix(client): 설정 카드 버튼 2줄 배치 — 행 폭 초과로 눌리던 문제`.

## Task 7: 문서 마감·전체 테스트·통합 준비 (§8-10)

- [ ] **Step 1: 스펙** — §7.2 진행 기록에 3부 완료·커밋 목록; §8 표에 "완료" 표시. 1·2부 계획 "검증 기록"에 3부 커밋 참조 1줄. `GuideViewer.cs` 문구 재확인(캐릭터 교체 항목 유지). 메모리 갱신.
- [ ] **Step 2: 전체 EditMode 실행(필터 없음) → 실패는 기존 ORT 1건만.**
- [ ] **Step 3: 커밋** `docs(client): 캐릭터 교체 3부(마무리) 완료 기록`.
- [ ] **Step 4: 사용자 실빌드 스모크(잔여: 립싱크 입 벌림, 매핑 창 시각, 가져오기 대화상자 복원·진행 표시, 첫 실행 CharacterPacks 복사, 호흡)** → 결과에 따라 수리 → `superpowers:finishing-a-development-branch`로 통합 방식 결정.

---

## 검증 기록

- 2026-08-16 Task 1~7 자동 구현 완료(서브에이전트 주도, 태스크별 리뷰 + 3부 통합 리뷰). 커밋: 2fcbe576(1 팽창 병렬화) 797530e3(2 진단 분리) 6ba4da12(3 Obsolete·부팅 저장 생략·로그 요약) 53d72dd3(4 가져오기 비동기) 046e169d(5 고르기 중 터치 억제) 34207697(6 버튼 2줄 재베이크: 씬 GO 620→621, panels[3]·프리팹 참조 비영) f9fa917d(통합 리뷰 반영) 099692e0(손상 exp3 격리) + 문서 커밋(7).
- 테스트: Characters 103→112(자동 매핑 진단 보존·손상 exp3 격리 포함), Settings 70. 전체 EditMode(필터 없음) 387 중 386 통과 — 실패 1 = 기존 `OrtUnityEnvTest.GetOrtLibPathExists`(무관).
- 통합 리뷰(Task 1~6 범위) 결과: Critical 0 / Important 1(자동 매핑이 표정 재빌드 진단을 지움 → `RebuildMotions(clearDiagnostics:false)`) / Minor 8(문서 정정, 저장 실패 경고, 텍스처 요약 키·엔트리 경고 로그, 빈 트리 복사, 구독 순서 주석, `IsLoading` 코루틴 내부 세팅+`StartCoroutine` 예외, 테스트명) — 전부 반영. 리뷰가 지나가며 짚은 잠재 결함(손상 exp3 → 표정 전체/로드 실패)은 별도 커밋으로 수리.
- 미반영(정보성): `CharacterUiModel.BuildDiagnosticsText` 2-인자 오버로드는 프로덕션 호출자 없음(테스트만) — 계획이 유지를 요구해 그대로 둠.
- **수동 검증 대기(사람, 실빌드)**: ① 설정 카드 4버튼 2줄 전부 노출·동작 ② 대용량 모델 가져오기 — 창 멈춤 없이 "복사 중… n/N" → 완료 후 교체 ③ 가져오기 실패/중단 시 알림+카드 잠금 해제+반쯤 복사된 폴더 없음 ④ 8192² 텍스처 로드 시간 단축·흰 테두리 없음 ⑤ 캐릭터에서 고르기 중 클릭 → 터치 모션 안 남, 창 닫으면 다시 남 ⑥ 매핑 창 진단: 로드 진단 유지 + "— 최근 재빌드 —" 섹션 + 자동 매핑 후 표정·모션 진단 둘 다 표시 ⑦ 자동 매핑 상태 문구 ⑧ 부팅 로그: debug 꺼짐이면 `[CharacterHost:…]` 요약 1줄 ⑨ v1 settings.json 기동 → 위치·배율 복원, 드래그 후 version 2로 승격 ⑩ 잔여: 립싱크 입 벌림·호흡(Hiyori)·매핑 창 시각·가져오기 대화상자 복원·첫 실행 CharacterPacks 복사.
