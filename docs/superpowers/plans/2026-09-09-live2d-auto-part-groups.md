# 2D 파츠 그룹 자동 생성 구현 플랜 (머리·몸 영역 · 부위별 터치 클립 · 머리 전용 2종)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 2D 캐릭터 로드 시 얼굴 앵커 기하로 머리·몸 자동 영역과 그룹을 만들고, 자동 생성 터치 클립을 머리/몸에 나눠 배정하며(머리 전용 2종 신규), 기존 캐릭터는 빈 그룹만 보충한다.

**Architecture:** 순수 로직(영역 사각형·분류, 그룹 보장, 배정표 `TouchPartOf`/`BelongsTo`, 카탈로그 클립, 보충 타겟, UI 후보/프리셋)은 `OpenMascotAI.Characters` asmdef + EditMode 테스트. 글루는 로더(보충 함수 교체)와 히트 서비스(4-플래그 호출) 두 곳뿐. EmotialController·매핑 컨트롤러는 변경 없음.

**Tech Stack:** Unity 6000.3.5f2, NUnit EditMode, 배치 컴파일/테스트/빌드. 작업 디렉터리 `OpenMascotAI_Client/`.

**스펙:** `docs/superpowers/specs/2026-09-09-live2d-auto-part-groups-design.md`

**검증 공통 명령**(Bash 도구, Unity 배치 동시 1개, `-runTests`엔 `-quit` 금지):
```bash
cd /c/Users/USERNAME/Documents/GitHub/OpenMascotAI/OpenMascotAI_Client
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath . -logFile build.log; grep -c "error CS" build.log
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testFilter "OpenMascotAI.Characters.Tests.<클래스>" -testResults results.xml -logFile test.log; grep -c "error CS" test.log; grep -o 'total="[0-9]*" passed="[0-9]*" failed="[0-9]*"' results.xml | head -1; grep -o '<test-case[^>]*result="Failed"[^>]*' results.xml | grep -o 'fullname="[^"]*"'
"/c/Program Files/Unity/Hub/Editor/6000.3.5f2/Editor/Unity.exe" -batchmode -quit -projectPath . -executeMethod OpenMascotAI.EditorTools.PlayerBuild.Win64 -buildDir Builds -logFile playerbuild.log; grep -c "error CS" playerbuild.log
```
기준선(2026-09-09): EditMode 1636건 중 1635 통과(서드파티 `OrtUnityEnvTest.GetOrtLibPathExists` 1건 기존). 커밋은 리포 루트에서.

**브랜치:** `git checkout -b feature/live2d-auto-part-groups` (main).

**어휘:** 자동 그룹 4개 = `VrmBoneGroups.Head`("Head")·`Body`("Body")·`Chest`·`LowerBody`. 부위 배정 `TouchPart { None, Head, Body }`. 목록 종류 `CharacterUiModel.MotionListKind`.

---

## 파일 구조

| 파일 | 변경 |
|---|---|
| `Characters/AutoGen/Live2DSensitiveRegions.cs` | `Head`/`Body` 사각형, 4-플래그 `Classify`, `Describe` |
| `Live2D/CharacterHitService.cs` | `ClassifySensitive` → `ClassifyAutoRegion`(4-플래그) |
| `Characters/CharacterManifest.cs` | `EnsureSensitiveGroups` → `EnsureAutoGroups`(2D 4개, 3D는 기존) |
| `Characters/CharacterAutoMapper.cs` | 호출부 이름 교체 |
| `Characters/AutoGen/Live2DAutoSet.cs` | `TouchPart`, `TouchPartOf`, `IsHeadOnly`, `BelongsTo`, `IsAutoGroup`, `Unapply` 4그룹, `Apply` Head/Body, `AutoGroupTopUpTargets`, `NeedsAutoGroupTopUp` |
| `Characters/AutoGen/Live2DMotionCatalog.cs` | `HeadTouch` 목록·`needHeadTouch`·클립 2종 |
| `Characters/CharacterLoader.Sensitive.cs` | `TopUpSensitiveClips` → `TopUpAutoGroupClips` |
| `Characters/CharacterLoader.cs` | 호출부 |
| `Characters/Ui/CharacterUiModel.cs` | `OwnListFor` 제거 → `BelongsTo` 사용, 전신 목록 head 전용 제외 |
| Tests: `Live2DSensitiveRegionsTests`, `Live2DAutoSetTests`, `MotionChecklistTests`, `Live2DMotionCatalogTests`, `CharacterUiModelTests`, `CharacterAutoMapperTests` | |

---

### Task 1: 머리·몸 영역 + 4-플래그 분류

**Files:** `Assets/Scripts/OpenMascotAI/Characters/AutoGen/Live2DSensitiveRegions.cs`, `Assets/Scripts/OpenMascotAI/Live2D/CharacterHitService.cs`, `Assets/Tests/EditMode/Characters/Live2DSensitiveRegionsTests.cs`

- [ ] **Step 1: 테스트 추가** (기존 픽스처 `Eyes`/`Mouth`/`FullBody` 재사용; 기존 `Classify(..., true, true)` 호출은 4-플래그로 갱신)

```csharp
        [Test]
        public void Estimate_HeadAndBody_FromFaceAnchor()
        {
            var r = Live2DSensitiveRegions.Estimate(Eyes, Mouth, FullBody);
            float d = 0.1f, H = Live2DSensitiveRegions.HeadPerEyeMouth * d, chin = 0.9f - Live2DSensitiveRegions.ChinBelowMouth * d, ey = 1.0f;
            Assert.IsTrue(r.Head.HasValue); Assert.IsTrue(r.Body.HasValue);
            Assert.AreEqual(chin, r.Head.Value.yMin, 1e-4f);
            Assert.AreEqual(Mathf.Min(ey + Live2DSensitiveRegions.HeadTopAboveEye * H, FullBody.yMax), r.Head.Value.yMax, 1e-4f);
            Assert.AreEqual(-Live2DSensitiveRegions.HeadHalfWidth * H, r.Head.Value.xMin, 1e-4f);
            Assert.AreEqual(FullBody.yMin, r.Body.Value.yMin, 1e-4f);
            Assert.AreEqual(chin, r.Body.Value.yMax, 1e-4f);
            Assert.AreEqual(FullBody.xMin, r.Body.Value.xMin, 1e-4f); Assert.AreEqual(FullBody.xMax, r.Body.Value.xMax, 1e-4f);
        }

        [Test]
        public void Classify_Order_ChestLowerHeadBody_AndFlags()
        {
            var r = Live2DSensitiveRegions.Estimate(Eyes, Mouth, FullBody);
            var chestPt = r.Chest.Value.center; var lowerPt = r.Lower.Value.center;
            var headPt = new Vector2(0f, 1.0f);   // 눈 높이 = 머리
            var bodyPt = new Vector2(0.45f, r.Chest.Value.center.y);   // 가슴 띠 높이지만 가슴 폭 밖 → 몸
            Assert.AreEqual(VrmBoneGroups.Chest, r.Classify(chestPt, true, true, true, true), "가슴 띠 안은 몸이 아니라 가슴");
            Assert.AreEqual(VrmBoneGroups.LowerBody, r.Classify(lowerPt, true, true, true, true));
            Assert.AreEqual(VrmBoneGroups.Head, r.Classify(headPt, true, true, true, true));
            Assert.AreEqual(VrmBoneGroups.Body, r.Classify(bodyPt, true, true, true, true));
            Assert.AreEqual(VrmBoneGroups.Body, r.Classify(chestPt, false, true, true, true), "가슴 비활성이면 그 점은 몸");
            Assert.IsNull(r.Classify(headPt, true, true, false, true));
            Assert.IsNull(r.Classify(bodyPt, true, true, true, false));
            Assert.IsNull(r.Classify(new Vector2(0f, 1.5f), true, true, true, true), "모델 위쪽 밖");
        }

        [Test]
        public void Describe_MentionsHeadAndBody()
        {
            var s = Live2DSensitiveRegions.Estimate(Eyes, Mouth, FullBody).Describe();
            StringAssert.Contains("머리", s); StringAssert.Contains("몸", s);
        }
```
기존 테스트의 `Classify(x, true, true)` → `Classify(x, true, true, true, true)`, `Classify(chestPt, false, true)` → `(chestPt, false, true, false, false)`(가슴 비활성이면 몸/머리도 꺼서 기존 기대 null 유지), `Classify(lowerPt, true, false)` → `(lowerPt, true, false, false, false)`. 기존 "얼굴은 어느 영역도 아님" 단언은 4-플래그에서 머리가 되므로 `Classify(new Vector2(0f,1.0f), true, true, false, false)`로 바꿔 의미 유지.

- [ ] **Step 2: 실패 확인** — 필터 `Live2DSensitiveRegionsTests` → `error CS` ≥ 1.

- [ ] **Step 3: 구현** — 상수·프로퍼티·계산·분류·설명:
```csharp
        /// <summary>머리 = 턱 ~ 눈 + HeadTopAboveEye×H(머리카락 여유), 좌우 ±HeadHalfWidth×H. 몸 = 모델 바닥 ~ 턱, 모델 폭 전체(스펙 자동 그룹 §3).</summary>
        public const float HeadTopAboveEye = 0.9f, HeadHalfWidth = 0.8f;
        public Rect? Head { get; private set; }
        public Rect? Body { get; private set; }
```
`Estimate` 안 `r.Chest = …` 앞에:
```csharp
            r.Head = Clamp(Rect.MinMaxRect(cx - HeadHalfWidth * h, chin, cx + HeadHalfWidth * h, ey + HeadTopAboveEye * h), model, h);
            if (model.yMin < chin) r.Body = Clamp(Rect.MinMaxRect(model.xMin, model.yMin, model.xMax, chin), model, h);
```
`Classify` 교체(2-플래그 오버로드 삭제):
```csharp
        /// <summary>점(모델 좌표) → "Chest"/"LowerBody"/"Head"/"Body"/null. 순서 = 가슴 → 아래 → 머리 → 몸(가슴·아래 띠는 몸 안에 겹쳐 있으므로 먼저).
        /// 사용자가 드로어블을 지정한 그룹은 호출자가 그 그룹을 비활성(false)으로 넘긴다.</summary>
        public string Classify(Vector2 p, bool chestEnabled, bool lowerEnabled, bool headEnabled, bool bodyEnabled)
        {
            if (chestEnabled && Chest.HasValue && Chest.Value.Contains(p)) return Vrm.VrmBoneGroups.Chest;
            if (lowerEnabled && Lower.HasValue && Lower.Value.Contains(p)) return Vrm.VrmBoneGroups.LowerBody;
            if (headEnabled && Head.HasValue && Head.Value.Contains(p)) return Vrm.VrmBoneGroups.Head;
            if (bodyEnabled && Body.HasValue && Body.Value.Contains(p)) return Vrm.VrmBoneGroups.Body;
            return null;
        }
```
`Describe`: `return R(Chest, "가슴") + " / " + R(Lower, "아래") + " / " + R(Head, "머리") + " / " + R(Body, "몸");`. 클래스 주석에 "민감 부위 + 머리·몸(스펙 2026-09-09 자동 파츠 그룹)" 추가.

`CharacterHitService.ClassifySensitive` → 이름 `ClassifyAutoRegion`, 호출:
```csharp
            return regions.Classify(local,
                chestEnabled: !m.HasDrawablePrefixes(VrmBoneGroups.Chest), lowerEnabled: !m.HasDrawablePrefixes(VrmBoneGroups.LowerBody),
                headEnabled: !m.HasDrawablePrefixes(VrmBoneGroups.Head), bodyEnabled: !m.HasDrawablePrefixes(VrmBoneGroups.Body));
```
`TryHitPart` 주석의 토큰 설명에 Head/Body 추가.

- [ ] **Step 4: 통과 확인** — `Live2DSensitiveRegionsTests` 통과, 배치 컴파일 0.
- [ ] **Step 5: 커밋** `feat(live2d): 자동 영역에 머리·몸 추가(얼굴 앵커 기하), 4-플래그 분류·히트 서비스 배선 (자동 파츠 그룹 §3·§4)`

---

### Task 2: `EnsureAutoGroups` — 2D 4그룹 보장

**Files:** `Characters/CharacterManifest.cs`, `Characters/CharacterAutoMapper.cs`, tests `CharacterAutoMapperTests.cs`(+ 기존 `EnsureSensitiveGroups` 호출 테스트 2곳 이름 교체)

- [ ] **Step 1: 테스트** (`CharacterAutoMapperTests`에 추가; 기존 `Build_AlwaysHasSensitiveGroups_SoGeneratedClipsCanBeWired`는 4그룹 기대로 확장)
```csharp
        [Test]
        public void EnsureAutoGroups_Live2D_AddsHeadBodyChestLower_Idempotent_KeepsExisting()
        {
            var m = new CharacterManifest { type = "Live2D", model3 = "a.model3.json" };
            m.partGroups = new[] { new PartGroup { name = "Body", drawableIdPrefixes = new[] { "HitArea" }, motions = new[] { "m7.motion3.json" } } };
            m.EnsureAutoGroups();
            CollectionAssert.AreEquivalent(new[] { "Body", "Head", "Chest", "LowerBody" }, m.partGroups.Select(g => g.name));
            var body = m.partGroups.First(g => g.name == "Body");
            CollectionAssert.AreEqual(new[] { "HitArea" }, body.drawableIdPrefixes);   // hiyori식 지정은 그대로
            CollectionAssert.AreEqual(new[] { "m7.motion3.json" }, body.motions);
            var head = m.partGroups.First(g => g.name == "Head");
            CollectionAssert.AreEqual(new[] { "Head" }, head.bones); Assert.AreEqual(0, head.drawableIdPrefixes.Length); Assert.AreEqual(0, head.motions.Length);
            int n = m.partGroups.Length; m.EnsureAutoGroups(); Assert.AreEqual(n, m.partGroups.Length);
        }

        [Test]
        public void EnsureAutoGroups_Vrm_KeepsEightGroups()
        {
            var m = new CharacterManifest { type = "Vrm", vrm = "a.vrm" };
            m.partGroups = OpenMascotAI.Characters.Vrm.VrmBoneGroups.All.Select(t => new PartGroup { name = t, bones = new[] { t }, motions = new string[0] }).ToArray();
            m.EnsureAutoGroups();
            Assert.AreEqual(8, m.partGroups.Length);
        }
```
- [ ] **Step 2: 실패 확인** — `CharacterAutoMapperTests` → `error CS` ≥ 1.
- [ ] **Step 3: 구현** — `EnsureSensitiveGroups`를 `EnsureAutoGroups`로 이름 변경(호출부 `Normalize`, `CharacterAutoMapper.Build`/`BuildVrm`, 테스트 2곳). 토큰 목록을 `Kind == CharacterKind.Vrm ? new[] { Chest, LowerBody } : new[] { Head, Body, Chest, LowerBody }`로. 주석: "2D는 머리·몸(자동 영역, 스펙 2026-09-09 자동 파츠 그룹 §4)까지 4개, 3D는 자동 매핑이 8개를 만들므로 민감 2개만 보충". 순서는 기존 그룹 뒤에 추가(기존 순서 보존).
- [ ] **Step 4: 통과** — `CharacterAutoMapperTests`·`MotionChecklistTests`·`CharacterUiModelTests` 통과(호출부 이름 교체 후).
- [ ] **Step 5: 커밋** `feat(manifest): EnsureAutoGroups — 2D는 Head·Body·Chest·LowerBody 4그룹 보장(기존 그룹 존중) (자동 파츠 그룹 §4)`

---

### Task 3: 배정표 — `TouchPart`·`TouchPartOf`·`IsHeadOnly`·`BelongsTo`·`IsAutoGroup`·보충 타겟

**Files:** `Characters/AutoGen/Live2DAutoSet.cs`, tests `MotionChecklistTests.cs`

- [ ] **Step 1: 테스트**
```csharp
        [Test]
        public void TouchPartOf_AssignsByNameTable_AndHeadPrefix()
        {
            Assert.AreEqual(Live2DAutoSet.TouchPart.Head, Live2DAutoSet.TouchPartOf("oma_touch_happy.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.TouchPart.Head, Live2DAutoSet.TouchPartOf("live2d/OMA_TOUCH_TILT.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.TouchPart.Head, Live2DAutoSet.TouchPartOf("oma_touch_shy.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.TouchPart.Head, Live2DAutoSet.TouchPartOf("oma_touch_head_pat.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.TouchPart.Body, Live2DAutoSet.TouchPartOf("oma_touch_startle.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.TouchPart.Body, Live2DAutoSet.TouchPartOf("oma_touch_tickle.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.TouchPart.Body, Live2DAutoSet.TouchPartOf("oma_touch_dislike.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.TouchPart.None, Live2DAutoSet.TouchPartOf("oma_touch_chest_s0_flinch.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.TouchPart.None, Live2DAutoSet.TouchPartOf("artist/poke.motion3.json"));
            Assert.AreEqual(Live2DAutoSet.TouchPart.None, Live2DAutoSet.TouchPartOf(null));
            Assert.IsTrue(Live2DAutoSet.IsHeadOnly("oma_touch_head_shake.motion3.json"));
            Assert.IsFalse(Live2DAutoSet.IsHeadOnly("oma_touch_happy.motion3.json"));
        }

        [Test]
        public void BelongsTo_RoutesByListKind()
        {
            var K = typeof(Ui.CharacterUiModel.MotionListKind);
            Assert.IsTrue(Live2DAutoSet.BelongsTo("oma_touch_happy.motion3.json", Ui.CharacterUiModel.MotionListKind.Touch, null));
            Assert.IsFalse(Live2DAutoSet.BelongsTo("oma_touch_head_pat.motion3.json", Ui.CharacterUiModel.MotionListKind.Touch, null), "머리 전용은 전신 목록 제외");
            Assert.IsTrue(Live2DAutoSet.BelongsTo("oma_touch_head_pat.motion3.json", Ui.CharacterUiModel.MotionListKind.Group, VrmBoneGroups.Head));
            Assert.IsTrue(Live2DAutoSet.BelongsTo("oma_touch_happy.motion3.json", Ui.CharacterUiModel.MotionListKind.Group, VrmBoneGroups.Head));
            Assert.IsFalse(Live2DAutoSet.BelongsTo("oma_touch_happy.motion3.json", Ui.CharacterUiModel.MotionListKind.Group, VrmBoneGroups.Body));
            Assert.IsTrue(Live2DAutoSet.BelongsTo("oma_touch_startle.motion3.json", Ui.CharacterUiModel.MotionListKind.Group, VrmBoneGroups.Body));
            Assert.IsTrue(Live2DAutoSet.BelongsTo("oma_touch_chest_s0_flinch.motion3.json", Ui.CharacterUiModel.MotionListKind.Group, VrmBoneGroups.Chest));
            Assert.IsFalse(Live2DAutoSet.BelongsTo("oma_touch_chest_s0_flinch.motion3.json", Ui.CharacterUiModel.MotionListKind.Touch, null));
            Assert.IsTrue(Live2DAutoSet.BelongsTo("oma_idle_breath.motion3.json", Ui.CharacterUiModel.MotionListKind.Idle, null));
            Assert.IsTrue(Live2DAutoSet.BelongsTo("oma_react_happy.motion3.json", Ui.CharacterUiModel.MotionListKind.React, null));
            Assert.IsFalse(Live2DAutoSet.BelongsTo("oma_touch_happy.motion3.json", Ui.CharacterUiModel.MotionListKind.Group, "Tail"));
            Assert.IsFalse(Live2DAutoSet.BelongsTo("artist/x.motion3.json", Ui.CharacterUiModel.MotionListKind.Touch, null));
        }

        [Test]
        public void AutoGroupTopUpTargets_FourFlags_OnlyEmptyGroups()
        {
            var m = new CharacterManifest { type = "Live2D", model3 = "a.model3.json" }; m.EnsureAutoGroups();
            m.partGroups.First(g => g.name == VrmBoneGroups.Body).motions = new[] { "artist/body.motion3.json" };
            Live2DAutoSet.AutoGroupTopUpTargets(m, out var chest, out var lower, out var head, out var body);
            Assert.IsTrue(chest); Assert.IsTrue(lower); Assert.IsTrue(head); Assert.IsFalse(body);
            m.touchMotions = new[] { "oma_touch_shy.motion3.json" };
            Assert.IsTrue(Live2DAutoSet.NeedsAutoGroupTopUp(m));
            foreach (var g in m.partGroups) if (g.motions.Length == 0) g.motions = new[] { "x.motion3.json" };
            Assert.IsFalse(Live2DAutoSet.NeedsAutoGroupTopUp(m));
        }

        [Test]
        public void Unapply_ClearsOwnFromAllFourAutoGroups()
        {
            var m = new CharacterManifest { type = "Live2D", model3 = "a.model3.json" }; m.EnsureAutoGroups();
            m.partGroups.First(g => g.name == VrmBoneGroups.Head).motions = new[] { "artist/pat.motion3.json", "oma_touch_head_pat.motion3.json", "oma_touch_happy.motion3.json" };
            m.partGroups.First(g => g.name == VrmBoneGroups.Body).motions = new[] { "oma_touch_startle.motion3.json" };
            var summary = Live2DAutoSet.Unapply(m);
            CollectionAssert.AreEqual(new[] { "artist/pat.motion3.json" }, m.partGroups.First(g => g.name == VrmBoneGroups.Head).motions);
            Assert.AreEqual(0, m.partGroups.First(g => g.name == VrmBoneGroups.Body).motions.Length);
            Assert.IsTrue(summary.Any(s => s.Contains("파츠 그룹 반응 모션 3개")));
        }
```
(`Ui.CharacterUiModel` — 테스트 네임스페이스에서 `OpenMascotAI.Characters.Ui`로 해석; 필요하면 `using OpenMascotAI.Characters.Ui;`.) 기존 `SensitiveTopUpTargets` 테스트는 `AutoGroupTopUpTargets`로 이름·시그니처 갱신, `Unapply_ClearsOwnSensitiveGroupMotions_KeepsAuthor`의 요약 문구를 "파츠 그룹 반응 모션"으로.

- [ ] **Step 2: 실패 확인** — `MotionChecklistTests` → `error CS` ≥ 1.

- [ ] **Step 3: 구현** (`Live2DAutoSet`)
```csharp
        /// <summary>터치 클립의 부위 배정(스펙 2026-09-09 자동 파츠 그룹 §5-1). 단계 토큰 파일은 민감 그룹 몫이라 None.</summary>
        public enum TouchPart { None, Head, Body }
        static readonly string OwnHeadTouchPrefix = (Live2DMotionCatalog.FilePrefix + "touch_head_").ToLowerInvariant();
        static readonly HashSet<string> HeadTouchNames = new HashSet<string>(StringComparer.Ordinal) { "oma_touch_happy", "oma_touch_tilt", "oma_touch_shy" };
        static readonly HashSet<string> BodyTouchNames = new HashSet<string>(StringComparer.Ordinal) { "oma_touch_startle", "oma_touch_tickle", "oma_touch_dislike" };

        static string BaseNameNoExt(string relPath)
        {
            var n = CharacterPaths.NormalizeRelative(relPath);
            var name = n.Substring(n.LastIndexOf('/') + 1).ToLowerInvariant();
            int dot = name.IndexOf('.'); return dot >= 0 ? name.Substring(0, dot) : name;
        }

        public static bool IsHeadOnly(string relPath)
            => IsOwnFile(relPath) && BaseNameNoExt(relPath).StartsWith(OwnHeadTouchPrefix, StringComparison.Ordinal);

        public static TouchPart TouchPartOf(string relPath)
        {
            if (OwnFileList(relPath) != OwnList.Touch) return TouchPart.None;   // 단계 토큰·비터치는 None
            var b = BaseNameNoExt(relPath);
            if (b.StartsWith(OwnHeadTouchPrefix, StringComparison.Ordinal) || HeadTouchNames.Contains(b)) return TouchPart.Head;
            return BodyTouchNames.Contains(b) ? TouchPart.Body : TouchPart.None;
        }

        /// <summary>"이 자동 생성물이 이 목록의 후보인가"(스펙 §5-1) — 전신 터치 목록은 머리 전용을 뺀 터치 6종, 그룹은 부위 배정/민감 단계.</summary>
        public static bool BelongsTo(string relPath, Ui.CharacterUiModel.MotionListKind kind, string groupName)
        {
            var own = OwnFileList(relPath);
            switch (kind)
            {
                case Ui.CharacterUiModel.MotionListKind.Idle: return own == OwnList.Idle;
                case Ui.CharacterUiModel.MotionListKind.React: return own == OwnList.React;
                case Ui.CharacterUiModel.MotionListKind.Touch: return own == OwnList.Touch && !IsHeadOnly(relPath);
                default:
                    if (groupName == Vrm.VrmBoneGroups.Chest) return own == OwnList.Chest;
                    if (groupName == Vrm.VrmBoneGroups.LowerBody) return own == OwnList.Lower;
                    if (groupName == Vrm.VrmBoneGroups.Head) return TouchPartOf(relPath) == TouchPart.Head;
                    if (groupName == Vrm.VrmBoneGroups.Body) return TouchPartOf(relPath) == TouchPart.Body;
                    return false;
            }
        }

        public static readonly string[] AutoGroupTokens = { Vrm.VrmBoneGroups.Head, Vrm.VrmBoneGroups.Body, Vrm.VrmBoneGroups.Chest, Vrm.VrmBoneGroups.LowerBody };
        static bool IsAutoGroup(PartGroup g) => g != null && Array.IndexOf(AutoGroupTokens, g.name) >= 0;
```
- `Unapply`: `IsSensitiveGroup(g)` → `IsAutoGroup(g)`, 요약 "파츠 그룹 반응 모션 N개 연결 해제". `IsSensitiveGroup` 삭제(다른 사용처 grep).
- `SensitiveTopUpTargets` → `AutoGroupTopUpTargets(m, out chest, out lower, out head, out body)`(같은 규칙 4개). `NeedsSensitiveTopUp` → `NeedsAutoGroupTopUp`(chest||lower||head||body). 호출부(`CharacterLoader.Sensitive.cs`)는 Task 5에서 — 이 태스크에서는 컴파일을 위해 이름만 맞춘다(4-out 호출로 바꾸고 head/body는 무시).

`Live2DAutoSet`이 `OpenMascotAI.Characters.Ui`(같은 asmdef)를 참조하는 것은 허용(순환 없음 — `CharacterUiModel`은 `Live2DAutoSet`을 참조하지만 같은 어셈블리).

- [ ] **Step 4: 통과** — `MotionChecklistTests`·`Live2DAutoSetTests` 통과, 컴파일 0.
- [ ] **Step 5: 커밋** `feat(live2d): 터치 클립 부위 배정표(TouchPartOf/IsHeadOnly/BelongsTo), 자동 그룹 4개 Unapply·보충 타겟 (자동 파츠 그룹 §5-1)`

---

### Task 4: 카탈로그 머리 전용 클립 2종 + `Apply` Head/Body 연결

**Files:** `Characters/AutoGen/Live2DMotionCatalog.cs`, `Characters/AutoGen/Live2DAutoSet.cs`(`Apply`, `WriteAll`), tests `Live2DMotionCatalogTests.cs`, `Live2DAutoSetTests.cs`

- [ ] **Step 1: 테스트**
```csharp
        // Live2DMotionCatalogTests
        [Test]
        public void Build_FullModel_GeneratesTwoHeadTouchClips()
        {
            var r = BuildAll();
            CollectionAssert.AreEqual(new[] { "oma_touch_head_pat.motion3.json", "oma_touch_head_shake.motion3.json" }, r.HeadTouch.Select(x => x.fileName).ToList());
            Assert.IsFalse(r.Touch.Any(x => x.fileName.Contains("_head_")));
            var none = Live2DMotionCatalog.Build(FullMap(), EmotionSlots.All, needIdle: true, needTouch: true, needReact: true, needSensitive: true, needHeadTouch: false);
            Assert.AreEqual(0, none.HeadTouch.Count);
            Assert.AreEqual(6, r.Touch.Count);   // 기존 6종 불변
        }

        [Test]
        public void HeadTouchClips_DoNotLoop_ReturnToStart_VisibleAmplitude_ShakeShakesHead()
        {
            var map = FullMap(); var byId = map.Roles.Values.ToDictionary(p => p.Id, p => p); var headX = map.Roles[Live2DRole.HeadX];
            var r = BuildAll();
            foreach (var (fileName, json) in r.HeadTouch)
            {
                var clip = MotionClipData.FromMotion3Json(json, fileName);
                Assert.IsFalse(clip.Loop, fileName);
                float best = 0f;
                for (int c = 0; c < clip.CurveCount; c++)
                {
                    var p = byId[clip.Ids[c]];
                    Assert.AreEqual(p.Default, clip.Curves[c].Evaluate(clip.Length), 1e-3f, fileName + "/" + clip.Ids[c]);
                    float half = Mathf.Max(p.Max - p.Default, p.Default - p.Min);
                    for (int i = 0; i <= 60; i++) best = Mathf.Max(best, Mathf.Abs(clip.Curves[c].Evaluate(clip.Length * i / 60f) - p.Default) / half);
                }
                Assert.GreaterOrEqual(best, 0.3f, fileName);
            }
            var shake = MotionClipData.FromMotion3Json(r.HeadTouch[1].json, r.HeadTouch[1].fileName);
            Assert.GreaterOrEqual(SignChanges(shake, headX.Id, headX), 3, "털기 도리도리 2회");
            var pat = MotionClipData.FromMotion3Json(r.HeadTouch[0].json, r.HeadTouch[0].fileName);
            int smile = System.Array.IndexOf(pat.Ids, map.Roles[Live2DRole.EyeSmileL].Id);
            Assert.Greater(pat.Curves[smile].Evaluate(1.2f), map.Roles[Live2DRole.EyeSmileL].Default + 0.5f * (map.Roles[Live2DRole.EyeSmileL].Max - map.Roles[Live2DRole.EyeSmileL].Default), "쓰다듬 중 눈웃음 유지");
        }

        // Live2DAutoSetTests
        [Test]
        public void Apply_WiresHeadAndBodyGroups_ByAssignment_AndKeepsTouchList()
        {
            var m = new CharacterManifest { type = "Live2D", model3 = "a.model3.json" }; m.EnsureAutoGroups();
            var r = new Live2DAutoSetResult();
            foreach (var n in new[] { "oma_touch_startle", "oma_touch_happy", "oma_touch_shy", "oma_touch_dislike", "oma_touch_tickle", "oma_touch_tilt" }) r.Touch.Add((n + ".motion3.json", "{}"));
            r.HeadTouch.Add(("oma_touch_head_pat.motion3.json", "{}")); r.HeadTouch.Add(("oma_touch_head_shake.motion3.json", "{}"));
            Live2DAutoSet.Apply(m, r, "");
            Assert.AreEqual(6, m.touchMotions.Length); Assert.IsFalse(m.touchMotions.Any(f => f.Contains("_head_")));
            CollectionAssert.AreEquivalent(new[] { "oma_touch_happy.motion3.json", "oma_touch_shy.motion3.json", "oma_touch_tilt.motion3.json", "oma_touch_head_pat.motion3.json", "oma_touch_head_shake.motion3.json" },
                m.partGroups.First(g => g.name == VrmBoneGroups.Head).motions);
            CollectionAssert.AreEquivalent(new[] { "oma_touch_startle.motion3.json", "oma_touch_dislike.motion3.json", "oma_touch_tickle.motion3.json" },
                m.partGroups.First(g => g.name == VrmBoneGroups.Body).motions);
        }
```
기존 `EndToEnd_*` 두 테스트의 파일 수(31 → 33), 행 수(27 → 29) 기대 갱신; 그룹 멤버십 단언에 Head 5·Body 3 추가; "전체 폴더 파일 = 목록 합집합" 불변식 유지.

- [ ] **Step 2: 실패 확인** — 두 클래스 → `error CS` ≥ 1.
- [ ] **Step 3: 카탈로그** — `Live2DAutoSetResult.HeadTouch` 목록(+`IsEmpty`), `Build(..., bool needHeadTouch = true)`, 블록:
```csharp
            if (needHeadTouch)
            {
                // 머리 전용 터치(스펙 2026-09-09 자동 파츠 그룹 §5-2) — 전신 목록엔 넣지 않고 Head 그룹에만 연결한다.
                AddClip(r.HeadTouch, r.Notes, "oma_touch_head_pat.motion3.json", 2.4f, false, 0.3f, HeadPatCurves(map));
                AddClip(r.HeadTouch, r.Notes, "oma_touch_head_shake.motion3.json", 1.6f, false, 0.3f, HeadShakeCurves(map));
            }
```
```csharp
        /// <summary>쓰다듬 — 머리를 손 쪽으로 천천히 기울여(HeadZ +0.6) 유지, 눈웃음 1.0(눈 감듯)·입꼬리 +0.8·볼 0.5, 몸 Z 살짝. 끝에 천천히 복귀.</summary>
        static List<(string id, float[] seg)> HeadPatCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (0.6f, 0.6f), (1.8f, 0.55f), (2.4f, 0f));
            Add(c, m, Live2DRole.HeadY, (0f, 0f), (0.6f, 0.2f), (1.8f, 0.2f), (2.4f, 0f));
            Add(c, m, Live2DRole.BodyZ, (0f, 0f), (0.7f, 0.2f), (1.8f, 0.2f), (2.4f, 0f));
            Add(c, m, Live2DRole.EyeSmileL, (0f, 0f), (0.5f, 1f), (1.9f, 1f), (2.4f, 0f));
            Add(c, m, Live2DRole.EyeSmileR, (0f, 0f), (0.5f, 1f), (1.9f, 1f), (2.4f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.5f, 0.8f), (1.9f, 0.8f), (2.4f, 0f));
            Add(c, m, Live2DRole.Cheek, (0f, 0f), (0.5f, 0.5f), (1.9f, 0.5f), (2.4f, 0f));
            return c;
        }

        /// <summary>털기 — 짧은 도리도리 2회(±0.5, 0.26s 주기) + 머리 Z 잔결, 눈썹 치켜뜸 → 복귀, 입꼬리 −0.3.</summary>
        static List<(string id, float[] seg)> HeadShakeCurves(Live2DRoleMap m)
        {
            var c = new List<(string, float[])>();
            Add(c, m, Live2DRole.HeadX, Shake(0.15f, 0.5f, 2, 0.26f, 1.6f, (0f, 0f), (0.15f, 0.2f)));
            Add(c, m, Live2DRole.HeadZ, (0f, 0f), (0.3f, 0.3f), (0.6f, -0.3f), (0.9f, 0.2f), (1.6f, 0f));
            Add(c, m, Live2DRole.BrowLY, (0f, 0f), (0.2f, 0.7f), (0.9f, 0.4f), (1.6f, 0f));
            Add(c, m, Live2DRole.BrowRY, (0f, 0f), (0.2f, 0.7f), (0.9f, 0.4f), (1.6f, 0f));
            Add(c, m, Live2DRole.MouthForm, (0f, 0f), (0.3f, -0.3f), (1.1f, -0.25f), (1.6f, 0f));
            return c;
        }
```
`WriteAll`에 `written += PruneAndWrite(r.HeadTouch, …)`.
- [ ] **Step 4: `Apply`** — `r.touchMotions = WireMotions(m.touchMotions, r.Touch, …)`는 그대로. 뒤에:
```csharp
            var headClips = r.Touch.Where(x => TouchPartOf(x.fileName) == TouchPart.Head).Concat(r.HeadTouch).ToList();
            var bodyClips = r.Touch.Where(x => TouchPartOf(x.fileName) == TouchPart.Body).ToList();
            WireGroup(m, Vrm.VrmBoneGroups.Head, headClips, b, "머리 반응 모션", summary);
            WireGroup(m, Vrm.VrmBoneGroups.Body, bodyClips, b, "몸 반응 모션", summary);
```
(`WireGroup`은 그룹이 없으면 요약에 남기고 넘어간다 — hiyori Body(HitArea, 원작자 모션 있음)에는 덧붙임.)
- [ ] **Step 5: 통과** — 두 클래스 + E2E 통과.
- [ ] **Step 6: 커밋** `feat(live2d): 머리 전용 터치 클립 2종(쓰다듬·털기) 생성, 만들기가 Head/Body 그룹에 배정표대로 연결 (자동 파츠 그룹 §5-2·§5-3)`

---

### Task 5: 로더 보충 — `TopUpAutoGroupClips`

**Files:** `Characters/CharacterLoader.Sensitive.cs`, `Characters/CharacterLoader.cs`, tests `MotionChecklistTests.cs`(순수 프루닝 시뮬레이션)

- [ ] **Step 1: 테스트** — 기존 `LoaderPruning_TopUpWritesOnlyTargetGroup` 확장: Head 비어 있음·Body에 원작자 → `Build(needTouch:true, needHeadTouch:true, needSensitive:true, …)` 결과에 대해 새 순수 헬퍼 `Live2DAutoSet.PruneForTopUp(result, chest, lower, head, body)`를 적용 → `Apply` → Head에 5개 연결, Body 불변, `touchMotions` 불변(빈 채로). 헬퍼 규칙: 타겟 아닌 그룹 목록 비움; `r.Touch`는 Head/Body 타겟이 하나도 없으면 비움(파일 낭비 방지), 있어도 `Apply`가 `touchMotions`에 연결하지 않도록 **`Apply(m, r, b, wireWholeBodyTouch: false)`** 옵션을 추가(기본 true).
- [ ] **Step 2: 실패 확인**.
- [ ] **Step 3: 구현** — `Apply` 시그니처에 `bool wireWholeBodyTouch = true`; false면 `m.touchMotions` 연결 생략(Head/Body 배정에는 `r.Touch` 사용). `PruneForTopUp` 추가. `CharacterLoader.TopUpSensitiveClips` → `TopUpAutoGroupClips`: 게이트 `(forceOwnSet || HasOwnSet) && AutoGroupTopUpTargets 중 하나`; `Build(map, new string[0], needIdle:false, needTouch: head||body, needReact:false, needSensitive: chest||lower, needHeadTouch: head)`; `PruneForTopUp`; `WriteAll`; `Apply(m, result, baseDir, wireWholeBodyTouch: false)`; 진단 `파츠 그룹 반응 클립 N개 보충(머리 5·몸 3·가슴 3·아래 3)` 채운 그룹만. 주석·이름 갱신(`CharacterLoader.cs` 호출부 포함).
- [ ] **Step 4: 통과** — 컴파일 0, `-testFilter "OpenMascotAI.Characters.Tests.*"` 전부 통과.
- [ ] **Step 5: 커밋** `feat(loader): 자동 그룹 보충 — 머리·몸·가슴·아래 중 빈 그룹만 개별 채움, 전신 목록은 보충하지 않음 (자동 파츠 그룹 §5-4)`

---

### Task 6: UI 모델 — `BelongsTo` 기반 후보·프리셋

**Files:** `Characters/Ui/CharacterUiModel.cs`, tests `CharacterUiModelTests.cs`

- [ ] **Step 1: 테스트** — `Folder2D`에 `oma_touch_head_pat.motion3.json` 추가 후: `ListCandidates(Touch)`에 없음; `ListCandidates(Group, "Head")`에 있음(비단계 파일 전체 + head 전용); `ApplyPreset(Program)`: Head 그룹 ← happy/tilt/shy/head_pat(폴더에 있는 것), Body ← startle/tickle/dislike, `touchMotions` ← 6종만; `ApplyPreset(All)`: Head/Body에 덧붙임, 비민감·비자동 그룹("Tail")은 불변. `OwnListFor` 참조 테스트가 있으면 `BelongsTo`로 교체.
- [ ] **Step 2: 실패 확인**.
- [ ] **Step 3: 구현** — `OwnListFor` 삭제; `Own(kind, groupName)` = `ownFiles.Where(f => Live2DAutoSet.BelongsTo(f, kind, groupName))`; `Merge`의 "비민감 그룹은 프리셋 불변" 조건을 "자동 그룹(`AutoGroupTokens`)이 아니면 불변"으로; `ListCandidates`: Touch = `all.Where(f => !Staged(f) && !Live2DAutoSet.IsHeadOnly(f))`, Group = 단계 토큰은 민감 그룹 자기 몫만(기존 규칙, `BelongsTo`로 판정), 비단계는 전부.
- [ ] **Step 4: 통과** — `CharacterUiModelTests`·전체 Characters 네임스페이스.
- [ ] **Step 5: 커밋** `feat(ui-model): 목록 후보·프리셋을 BelongsTo 배정표로 통일, 전신 터치 목록에서 머리 전용 제외 (자동 파츠 그룹 §5-5)`

---

### Task 7: 문서·전체 회귀·빌드·실측

- [ ] 민감 터치 스펙 §8 12항·모션 체크리스트 스펙 §5-2에 "머리·몸 자동 그룹" 참조 1줄씩. 자동 파츠 그룹 스펙 머리말에 구현 완료 기록.
- [ ] 전체 EditMode(기준선 + 신규), 플레이어 빌드.
- [ ] 사용자 실측(스펙 §7 7항목) → 영역 상수 보정 → `superpowers:finishing-a-development-branch`.

## 자체 검토
- 스펙 §3(Task 1), §4(Task 1·2), §5-1(Task 3), §5-2·5-3(Task 4), §5-4(Task 5), §5-5(Task 6), §7(각 태스크·Task 7).
- 타입 일관성: `Classify(p, chest, lower, head, body)` ↔ 히트 서비스; `TouchPart`/`TouchPartOf`/`IsHeadOnly`/`BelongsTo(file, MotionListKind, groupName)` ↔ Task 4 `Apply`·Task 6 `Own`/`ListCandidates`; `AutoGroupTopUpTargets(m, out chest, out lower, out head, out body)`·`NeedsAutoGroupTopUp`·`PruneForTopUp(result, chest, lower, head, body)`·`Apply(m, r, baseDir, wireWholeBodyTouch)` ↔ Task 5 로더; `Live2DAutoSetResult.HeadTouch`·`Build(..., needHeadTouch)` ↔ Task 4·5; `EnsureAutoGroups` ↔ Task 2·3·4 테스트.
