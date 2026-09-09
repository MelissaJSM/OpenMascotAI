using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Characters.AutoGen;
using OpenMascotAI.Characters.Ui;

namespace OpenMascotAI.Characters.Tests
{
    public class Live2DAutoSetTests
    {
        [Test]
        public void DisplayNamesFromJson_ParsesCdi3()
        {
            const string cdi3 = @"{""Version"":3,""Parameters"":[
                {""Id"":""Param1"",""GroupId"":"""",""Name"":""머리 좌우""},
                {""Id"":""Param2"",""GroupId"":"""",""Name"":""呼吸""}]}";
            var d = Live2DAutoSet.DisplayNamesFromJson(cdi3);
            Assert.AreEqual("머리 좌우", d["Param1"]);
            Assert.AreEqual("呼吸", d["Param2"]);
        }

        [Test]
        public void DisplayNamesFromJson_GarbageOrEmpty_ReturnsEmpty()
        {
            Assert.AreEqual(0, Live2DAutoSet.DisplayNamesFromJson(null).Count);
            Assert.AreEqual(0, Live2DAutoSet.DisplayNamesFromJson("").Count);
            Assert.AreEqual(0, Live2DAutoSet.DisplayNamesFromJson("not json at all").Count);
        }

        static Live2DAutoSetResult SampleResult()
        {
            var r = new Live2DAutoSetResult();
            r.Expressions.Add((EmotionSlots.Happy, "oma_happy.exp3.json", "{}"));
            r.Expressions.Add((EmotionSlots.Sad, "oma_sad.exp3.json", "{}"));
            r.Idle.Add(("oma_idle_breath.motion3.json", "{}"));
            r.Touch.Add(("oma_touch_startle.motion3.json", "{}"));
            r.React.Add(("oma_react_happy.motion3.json", "{}"));
            return r;
        }

        [Test]
        public void Apply_KeepsAuthorExpressions_AndAppendsMotions()
        {
            // 2026-08-29 결정("일단 만들고 고민"): 표정 슬롯은 원작자 유지(파일만 만들어 후보로 노출),
            // 모션 목록은 원작자가 있어도 생성물을 덧붙인다 — 안 그러면 '프로그램 모션만'이 빈 풀이 된다.
            var m = new CharacterManifest();
            m.SetExpression(EmotionSlots.Happy, "artist/original.exp3.json");   // 원작자 자산 — 건드리면 안 된다
            m.idleMotions = new[] { "artist/idle.motion3.json" };
            var summary = Live2DAutoSet.Apply(m, SampleResult(), "");
            Assert.AreEqual("artist/original.exp3.json", m.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("oma_sad.exp3.json", m.ExpressionFor(EmotionSlots.Sad));
            CollectionAssert.AreEqual(new[] { "artist/idle.motion3.json", "oma_idle_breath.motion3.json" }, m.idleMotions);
            CollectionAssert.AreEqual(new[] { "oma_touch_startle.motion3.json" }, m.touchMotions);
            CollectionAssert.AreEqual(new[] { "oma_react_happy.motion3.json" }, m.reactMotions);
            Assert.Greater(summary.Count, 0);
        }

        [Test]
        public void Apply_AppendDoesNotDuplicate_OnRerun()
        {
            var m = new CharacterManifest();
            m.idleMotions = new[] { "artist/idle.motion3.json", "oma_idle_breath.motion3.json" };   // 이미 한 번 덧붙인 상태
            Live2DAutoSet.Apply(m, SampleResult(), "");
            CollectionAssert.AreEqual(new[] { "artist/idle.motion3.json", "oma_idle_breath.motion3.json" }, m.idleMotions);
        }

        [Test]
        public void Apply_PrefixesModel3BaseDir()
        {
            var m = new CharacterManifest();
            Live2DAutoSet.Apply(m, SampleResult(), "live2d/");
            Assert.AreEqual("live2d/oma_happy.exp3.json", m.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("live2d/oma_idle_breath.motion3.json", m.idleMotions[0]);
            Assert.AreEqual("live2d/oma_react_happy.motion3.json", m.reactMotions[0]);
        }

        [Test]
        public void HasOwnFiles_TrueOnlyWhenSomeFileIsOma()
        {
            Assert.IsFalse(Live2DAutoSet.HasOwnFiles(null));
            Assert.IsFalse(Live2DAutoSet.HasOwnFiles(new[] { "artist/idle.motion3.json", "model.model3.json" }));
            Assert.IsTrue(Live2DAutoSet.HasOwnFiles(new[] { "artist/idle.motion3.json", "live2d/oma_sad.exp3.json" }));
        }

        [Test]
        public void Unapply_ClearsOnlyOwnReferences()
        {
            var m = new CharacterManifest();
            m.SetExpression(EmotionSlots.Happy, "artist/original.exp3.json");   // 원작자 — 유지
            m.SetExpression(EmotionSlots.Sad, "live2d/oma_sad.exp3.json");       // 생성물 — 해제
            m.idleMotions = new[] { "artist/idle.motion3.json", "oma_idle_breath.motion3.json" };
            m.touchMotions = new[] { "oma_touch_startle.motion3.json" };
            m.reactMotions = new[] { "artist/react.motion3.json", "oma_react_happy.motion3.json" };
            var summary = Live2DAutoSet.Unapply(m);
            Assert.AreEqual("artist/original.exp3.json", m.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("", m.ExpressionFor(EmotionSlots.Sad));
            CollectionAssert.AreEqual(new[] { "artist/idle.motion3.json" }, m.idleMotions);
            Assert.AreEqual(0, m.touchMotions.Length);
            CollectionAssert.AreEqual(new[] { "artist/react.motion3.json" }, m.reactMotions);
            Assert.AreEqual(4, summary.Count);   // 표정 1 + 대기 1 + 터치 1 + 반응 1
        }

        [Test]
        public void DeleteOwnFiles_DeletesOnlyOmaInsideCharacterDir()
        {
            var dir = Path.Combine(Path.GetTempPath(), "oma_autoset_del_" + System.Guid.NewGuid().ToString("N"));
            var sub = Path.Combine(dir, "live2d");
            Directory.CreateDirectory(sub);
            var own = Path.Combine(sub, "oma_sad.exp3.json");
            var artist = Path.Combine(sub, "original.exp3.json");
            File.WriteAllText(own, "{}"); File.WriteAllText(artist, "{}");
            var outside = Path.Combine(Path.GetTempPath(), "oma_outside_" + System.Guid.NewGuid().ToString("N") + ".exp3.json");
            File.WriteAllText(outside, "{}");
            try
            {
                var notes = new List<string>();
                int n = Live2DAutoSet.DeleteOwnFiles(dir, new[] { "live2d/oma_sad.exp3.json", "live2d/original.exp3.json", "../" + Path.GetFileName(outside), "live2d/oma_missing.motion3.json" }, notes);
                Assert.AreEqual(1, n);
                Assert.IsFalse(File.Exists(own));
                Assert.IsTrue(File.Exists(artist));
                Assert.IsTrue(File.Exists(outside), "폴더 밖 파일은 건드리지 않는다");
                Assert.IsTrue(notes.Any(x => x.Contains("캐릭터 폴더 밖")));
            }
            finally { Directory.Delete(dir, true); File.Delete(outside); }
        }

        [Test]
        public void WriteAll_WritesValidFiles_PrunesInvalid()
        {
            var dir = Path.Combine(Path.GetTempPath(), "oma_autoset_test_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                // 유효한 표정 1 + 무효(빈 JSON) 표정 1 + 유효 모션 1 + 무효 모션 1
                var valid = Live2DCurveWriter.ExpressionJson(new List<(string, float)> { ("ParamMouthForm", 1f) });
                var seg = Live2DCurveWriter.ToSegments(new List<UnityEngine.Vector2>
                    { new UnityEngine.Vector2(0f, 0f), new UnityEngine.Vector2(1f, 5f), new UnityEngine.Vector2(2f, 0f) }, -30f, 30f);
                var validMotion = Live2DCurveWriter.MotionJson(2f, true, 1f, new List<(string, float[])> { ("ParamAngleZ", seg) });

                var r = new Live2DAutoSetResult();
                r.Expressions.Add((EmotionSlots.Happy, "oma_happy.exp3.json", valid));
                r.Expressions.Add((EmotionSlots.Sad, "oma_sad.exp3.json", "{}"));
                r.Idle.Add(("oma_idle_breath.motion3.json", validMotion));
                r.Idle.Add(("oma_idle_sway.motion3.json", "broken"));
                r.React.Add(("oma_react_happy.motion3.json", validMotion));
                r.React.Add(("oma_react_sad.motion3.json", "broken"));

                Live2DAutoSet.WriteAll(dir, r);

                Assert.IsTrue(File.Exists(Path.Combine(dir, "oma_happy.exp3.json")));
                Assert.IsTrue(File.Exists(Path.Combine(dir, "oma_idle_breath.motion3.json")));
                Assert.IsTrue(File.Exists(Path.Combine(dir, "oma_react_happy.motion3.json")));
                Assert.IsFalse(File.Exists(Path.Combine(dir, "oma_sad.exp3.json")), "무효 표정이 기록됐다");
                Assert.IsFalse(File.Exists(Path.Combine(dir, "oma_idle_sway.motion3.json")), "무효 모션이 기록됐다");
                Assert.IsFalse(File.Exists(Path.Combine(dir, "oma_react_sad.motion3.json")), "무효 반응 모션이 기록됐다");
                // 무효 항목은 결과에서도 빠져 매핑에 연결되지 않는다
                Assert.AreEqual(1, r.Expressions.Count);
                Assert.AreEqual(1, r.Idle.Count);
                Assert.AreEqual(1, r.React.Count);
                Assert.AreEqual(3, r.Notes.Count);
            }
            finally { Directory.Delete(dir, true); }
        }

        [Test]
        public void WriteAll_MalformedExpressionJson_IsPrunedNotThrown()
        {
            var dir = Path.Combine(Path.GetTempPath(), "oma_bad_exp_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var r = new Live2DAutoSetResult();
                r.Expressions.Add((EmotionSlots.Happy, "oma_happy.exp3.json", "broken"));   // 파서가 예외를 던지는 입력
                Assert.AreEqual(0, Live2DAutoSet.WriteAll(dir, r));
                Assert.AreEqual(0, r.Expressions.Count);
                Assert.AreEqual(1, r.Notes.Count);
                Assert.IsFalse(File.Exists(Path.Combine(dir, "oma_happy.exp3.json")));
            }
            finally { Directory.Delete(dir, true); }
        }

        [Test]
        public void WriteAll_RejectsNonOmaFileNames()
        {
            var dir = Path.Combine(Path.GetTempPath(), "oma_prefix_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var valid = Live2DCurveWriter.ExpressionJson(new List<(string, float)> { ("ParamMouthForm", 1f) });
                var r = new Live2DAutoSetResult();
                r.Expressions.Add((EmotionSlots.Happy, "artist_original.exp3.json", valid));   // 원작자 자산 이름
                r.Expressions.Add((EmotionSlots.Sad, "../oma_escape.exp3.json", valid));       // 폴더 탈출 시도
                Assert.AreEqual(0, Live2DAutoSet.WriteAll(dir, r));
                Assert.AreEqual(0, r.Expressions.Count);
                Assert.IsFalse(File.Exists(Path.Combine(dir, "artist_original.exp3.json")));
                Assert.AreEqual(0, Directory.GetFiles(dir).Length, "폴더에 아무것도 쓰이면 안 된다");
            }
            finally { Directory.Delete(dir, true); }
        }

        [Test]
        public void WriteAll_MissingDirectory_PrunesEverythingWithoutThrowing()
        {
            var missing = Path.Combine(Path.GetTempPath(), "oma_missing_" + System.Guid.NewGuid().ToString("N"));
            var valid = Live2DCurveWriter.ExpressionJson(new List<(string, float)> { ("ParamMouthForm", 1f) });
            var r = new Live2DAutoSetResult();
            r.Expressions.Add((EmotionSlots.Happy, "oma_happy.exp3.json", valid));
            Assert.AreEqual(0, Live2DAutoSet.WriteAll(missing, r));   // DirectoryNotFoundException ⊂ IOException
            Assert.AreEqual(0, r.Expressions.Count);
            Assert.AreEqual(1, r.Notes.Count);
        }

        [Test]
        public void Apply_NormalizesBaseDirSeparatorAndTrailingSlash()
        {
            foreach (var baseDir in new[] { "sub", "sub/", "sub\\" })
            {
                var m = new CharacterManifest();
                Live2DAutoSet.Apply(m, SampleResult(), baseDir);
                Assert.AreEqual("sub/oma_happy.exp3.json", m.ExpressionFor(EmotionSlots.Happy), "baseDir=" + baseDir);
                Assert.AreEqual("sub/oma_idle_breath.motion3.json", m.idleMotions[0], "baseDir=" + baseDir);
            }
        }

        [Test]
        public void Apply_EmptyResult_LeavesManifestUntouched()
        {
            var m = new CharacterManifest();
            var summary = Live2DAutoSet.Apply(m, new Live2DAutoSetResult(), "");
            Assert.AreEqual(0, summary.Count);
            Assert.AreEqual(0, m.idleMotions.Length);
            Assert.AreEqual(0, m.touchMotions.Length);
            Assert.IsTrue(EmotionSlots.All.All(s => string.IsNullOrEmpty(m.ExpressionFor(s))));
        }

        [Test]
        public void Apply_NotesKeptSlotsAndAppendedMotions()
        {
            var m = new CharacterManifest();
            m.SetExpression(EmotionSlots.Happy, "artist/original.exp3.json");
            m.idleMotions = new[] { "artist/idle.motion3.json" };
            var summary = Live2DAutoSet.Apply(m, SampleResult(), "");
            Assert.IsTrue(summary.Any(s => s.Contains("기존 파일 유지")), "유지된 표정 슬롯이 요약에 없다");
            Assert.IsTrue(summary.Any(s => s.Contains("추가")), "덧붙인 생성 모션이 요약에 없다");
        }

        [Test]
        public void DisplayNamesFromJson_DuplicateId_FirstWins()
        {
            const string cdi3 = @"{""Version"":3,""Parameters"":[
                {""Id"":""P"",""GroupId"":"""",""Name"":""첫번째""},
                {""Id"":""P"",""GroupId"":"""",""Name"":""두번째""}]}";
            Assert.AreEqual("첫번째", Live2DAutoSet.DisplayNamesFromJson(cdi3)["P"]);
        }

        [Test]
        public void EndToEnd_EveryWiredPathExistsOnDisk()
        {
            // 카탈로그 → 기록 → 연결 전 구간 계약: 매니페스트가 가리키는 모든 경로가 실제 파일이어야 한다.
            // 2026-08-29 2차: 9종 → 21종 확충(대기 6·터치 4·반응 2 추가)으로 13 → 25.
            // 2026-09-09: 민감 부위 단계 클립 6종(chest/lower s0·s1·s2)이 기록에 더해져 25 → 31.
            // 민감 클립은 전신 목록이 아니라 Chest/LowerBody 파츠 그룹에 연결되므로 연결(wired) 수도 25 → 31.
            // 2026-09-09(자동 파츠 그룹 §5-2): 머리 전용 터치 2종(head_pat·head_shake)이 더해져 31 → 33.
            var dir = Path.Combine(Path.GetTempPath(), "oma_e2e_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var map = Live2DParamResolver.Resolve(Live2DParamResolverTests.StandardSet(),
                    new string[0], Live2DParamResolverTests.LookOwned);
                var r = Live2DMotionCatalog.Build(map, EmotionSlots.All, needIdle: true, needTouch: true);
                Assert.AreEqual(33, Live2DAutoSet.WriteAll(dir, r), "표정 4 + 대기 11 + 터치 6 + 반응 4 + 민감 6 + 머리 전용 2가 전부 기록돼야 한다");

                var m = WithSensitiveGroups();   // Normalize를 거친 매니페스트처럼 자동 그룹 4개(머리·몸·가슴·아래)를 갖춘다
                Live2DAutoSet.Apply(m, r, "");

                var chest = m.partGroups.Single(g => g.name == Vrm.VrmBoneGroups.Chest).motions;
                var lower = m.partGroups.Single(g => g.name == Vrm.VrmBoneGroups.LowerBody).motions;
                Assert.AreEqual(3, chest.Length, "가슴 단계 클립 3종이 Chest 그룹에 연결돼야 한다");
                Assert.AreEqual(3, lower.Length, "아래 단계 클립 3종이 LowerBody 그룹에 연결돼야 한다");
                Assert.IsTrue(chest.All(f => f.Contains("_chest_") && Vrm.Motion.DefaultVrmaScan.StageOfName(f) >= 0), string.Join(", ", chest));
                Assert.IsTrue(lower.All(f => f.Contains("_lower_") && Vrm.Motion.DefaultVrmaScan.StageOfName(f) >= 0), string.Join(", ", lower));
                CollectionAssert.IsEmpty(m.idleMotions.Concat(m.touchMotions).Concat(m.reactMotions)
                    .Where(f => Vrm.Motion.DefaultVrmaScan.StageOfName(f) >= 0).ToList(), "민감 단계 클립이 전신 목록에 섞였다");

                // 부위별 배정(스펙 §5-3): 머리 = 터치 3종(happy·shy·tilt) + 머리 전용 2종, 몸 = 터치 3종(startle·dislike·tickle).
                var head = m.partGroups.Single(g => g.name == Vrm.VrmBoneGroups.Head).motions;
                var body = m.partGroups.Single(g => g.name == Vrm.VrmBoneGroups.Body).motions;
                Assert.AreEqual(5, head.Length, string.Join(", ", head));
                Assert.AreEqual(3, body.Length, string.Join(", ", body));
                Assert.AreEqual(2, head.Count(f => f.Contains("_head_")), "머리 전용 2종이 Head 그룹에 있어야 한다");
                CollectionAssert.IsEmpty(m.touchMotions.Where(Live2DAutoSet.IsHeadOnly).ToList(), "머리 전용 클립이 전신 터치 목록에 섞였다");
                Assert.AreEqual(6, m.touchMotions.Length, "전신 터치 목록은 6종 그대로(폴백)");

                var wired = EmotionSlots.All.Select(s => m.ExpressionFor(s))
                    .Concat(m.AllMotionFiles())
                    .Where(p => !string.IsNullOrEmpty(p)).ToList();
                Assert.AreEqual(33, wired.Count);
                foreach (var p in wired)
                {
                    Assert.IsTrue(p.StartsWith("oma_"), "생성물이 아닌 경로가 연결됐다: " + p);
                    Assert.IsTrue(File.Exists(Path.Combine(dir, p)), "연결된 파일이 디스크에 없다: " + p);
                }
            }
            finally { Directory.Delete(dir, true); }
        }

        [Test]
        public void EndToEnd_WiredItemsShowSelectedInMappingUiAfterSaveAndReload()
        {
            // "생성됐는데 매핑 창에서 선택이 안 되어 있다" 재현 시도 — 버튼 경로 전체를 흉내 낸다:
            // 생성 → 기록 → 연결 → 매니페스트 저장 → (재기동처럼) TryLoad+Validate → 폴더 스캔 → 드롭다운/체크리스트 모델.
            var dir = Path.Combine(Path.GetTempPath(), "oma_ui_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(dir, "runtime"));
            try
            {
                File.WriteAllText(Path.Combine(dir, "runtime", "x.model3.json"), "{}");   // Validate의 model3 존재 검사용
                var map = Live2DParamResolver.Resolve(Live2DParamResolverTests.StandardSet(), new string[0], Live2DParamResolverTests.LookOwned);
                var r = Live2DMotionCatalog.Build(map, EmotionSlots.All, needIdle: true, needTouch: true);
                Assert.AreEqual(33, Live2DAutoSet.WriteAll(Path.Combine(dir, "runtime"), r));   // 2026-09-09: 민감 6종 + 머리 전용 2종 추가

                var m = WithSensitiveGroups();   // Normalize를 거친 매니페스트처럼 자동 그룹 4개(머리·몸·가슴·아래)를 갖춘다
                m.model3 = "runtime/x.model3.json";
                Live2DAutoSet.Apply(m, r, "runtime/");
                Assert.IsTrue(m.Save(dir));

                Assert.IsTrue(CharacterManifest.TryLoad(dir, out var loaded, out var err), err);
                var v = loaded.Validate(rel => File.Exists(Path.Combine(dir, rel)));
                Assert.IsFalse(v.Fatal); Assert.AreEqual(0, v.Warnings.Count, string.Join("\n", v.Warnings));

                var files = CharacterLibrary.RelativeFiles(dir).ToList();
                foreach (var slot in EmotionSlots.All)
                {
                    var opt = CharacterUiModel.BuildExpressionOptions(files, loaded.ExpressionFor(slot));
                    Assert.Greater(opt.SelectedIndex, 0, slot + " 드롭다운이 (없음)을 가리킨다: " + loaded.ExpressionFor(slot));
                }
                var motionRows = CharacterUiModel.MotionFiles(files);
                Assert.AreEqual(29, motionRows.Count);   // 2026-09-09: 민감 단계 클립 6종(21 → 27) + 머리 전용 2종(27 → 29)
                int staged = 0, headOnly = 0;
                foreach (var row in motionRows)
                {
                    // 민감 단계 클립("_sN_" 토큰)은 전신 대기/터치/반응 목록이 아니라 Chest/LowerBody 파츠 그룹 행에서 선택돼 있어야 한다.
                    if (Vrm.Motion.DefaultVrmaScan.StageOfName(row) >= 0)
                    {
                        staged++;
                        var token = row.Contains("_chest_") ? Vrm.VrmBoneGroups.Chest : Vrm.VrmBoneGroups.LowerBody;
                        Assert.IsTrue(loaded.partGroups.Any(g => g.name == token && CharacterUiModel.Contains(g.motions, row)),
                            "민감 단계 클립이 " + token + " 그룹에서 선택되지 않았다: " + row);
                        Assert.IsFalse(CharacterUiModel.Contains(loaded.idleMotions, row) || CharacterUiModel.Contains(loaded.touchMotions, row)
                            || CharacterUiModel.Contains(loaded.reactMotions, row), "민감 단계 클립이 전신 목록에도 연결됐다: " + row);
                        continue;
                    }
                    if (Live2DAutoSet.IsHeadOnly(row))
                    {
                        // 머리 전용 클립(스펙 §5-2)은 전신 터치 목록이 아니라 Head 그룹 행에서만 선택돼 있어야 한다.
                        headOnly++;
                        Assert.IsTrue(loaded.partGroups.Any(g => g.name == Vrm.VrmBoneGroups.Head && CharacterUiModel.Contains(g.motions, row)),
                            "머리 전용 클립이 Head 그룹에서 선택되지 않았다: " + row);
                        Assert.IsFalse(CharacterUiModel.Contains(loaded.idleMotions, row) || CharacterUiModel.Contains(loaded.touchMotions, row)
                            || CharacterUiModel.Contains(loaded.reactMotions, row), "머리 전용 클립이 전신 목록에도 연결됐다: " + row);
                        continue;
                    }
                    Assert.IsTrue(CharacterUiModel.Contains(loaded.idleMotions, row) || CharacterUiModel.Contains(loaded.touchMotions, row)
                        || CharacterUiModel.Contains(loaded.reactMotions, row),
                        "체크리스트 행이 선택되지 않았다: " + row);
                }
                Assert.AreEqual(6, staged, "민감 단계 클립 6종이 폴더 스캔에 없다");
                Assert.AreEqual(2, headOnly, "머리 전용 클립 2종이 폴더 스캔에 없다");
                CollectionAssert.AreEqual(motionRows.OrderBy(x => x, System.StringComparer.Ordinal).ToList(),
                    loaded.AllMotionFiles().OrderBy(x => x, System.StringComparer.Ordinal).ToList(),
                    "매니페스트가 참조하는 모션 집합이 폴더의 생성 모션 전부와 일치해야 한다");
            }
            finally { Directory.Delete(dir, true); }
        }

        [Test]
        public void LookOwnedParameterIds_DefaultIsAutoLookSeven()
        {
            var ids = CharacterLoader.LookOwnedParameterIds(new CharacterManifest()).ToList();
            CollectionAssert.AreEquivalent(new[]
            { "ParamAngleX", "ParamAngleY", "ParamBodyAngleX", "ParamBodyAngleY", "ParamBodyAngleZ", "ParamEyeBallX", "ParamEyeBallY" }, ids);
        }

        [Test]
        public void LookOwnedParameterIds_ManifestOverrides()
        {
            var m = new CharacterManifest { hasLookParameters = true, lookParameters = new[] { new LookParameterSpec { id = "MyHead" } } };
            CollectionAssert.AreEqual(new[] { "MyHead" }, CharacterLoader.LookOwnedParameterIds(m).ToList());
        }

        [Test]
        public void MouthOwnedParameterIds_PrefersManifestThenLipSyncGroupThenDefault()
        {
            var info = new Model3Info();
            CollectionAssert.AreEqual(new[] { "ParamMouthOpenY" }, CharacterLoader.MouthOwnedParameterIds(new CharacterManifest(), info).ToList());

            info.LipSyncIds = new[] { "MyMouth" };
            CollectionAssert.AreEqual(new[] { "MyMouth" }, CharacterLoader.MouthOwnedParameterIds(new CharacterManifest(), info).ToList());

            var m = new CharacterManifest { hasMouthParameters = true, mouthParameters = new[] { "Declared" } };
            CollectionAssert.AreEqual(new[] { "Declared" }, CharacterLoader.MouthOwnedParameterIds(m, info).ToList());
        }

        [Test]
        public void LookOwnedParameterIds_NullLookParameters_DoesNotThrow()
        {
            var m = new CharacterManifest { hasLookParameters = true, lookParameters = null };
            Assert.AreEqual(0, CharacterLoader.LookOwnedParameterIds(m).Count());
        }

        [Test]
        public void HarmonicOwnedParameterIds_PrefersManifestThenDefault()
        {
            CollectionAssert.AreEqual(new[] { "ParamBreath" }, CharacterLoader.HarmonicOwnedParameterIds(new CharacterManifest()).ToList());
            var m = new CharacterManifest { hasHarmonicParameters = true, harmonicParameters = new[] { "MyBreath" } };
            CollectionAssert.AreEqual(new[] { "MyBreath" }, CharacterLoader.HarmonicOwnedParameterIds(m).ToList());
        }

        [Test]
        public void RuntimeOwnedParameterIds_UnionsBlinkAndHarmonic_NotMouth()
        {
            // 립싱크는 Additive 배선이라 생성물 위에 더해질 뿐 지우지 않는다 — 금지 목록에서 제외(2026-08-20 LiveroiD 실측:
            // LipSync 그룹에 ParamMouthForm이 들어 있어 입꼬리가 금지되고 Sad가 사라졌다). 깜빡임(Multiply)·하모닉(Override)은 유지.
            var info = new Model3Info { EyeBlinkIds = new[] { "Blink1" }, LipSyncIds = new[] { "ParamMouthOpenY", "ParamMouthForm" } };
            var ids = CharacterLoader.RuntimeOwnedParameterIds(new CharacterManifest(), info).ToList();
            CollectionAssert.AreEquivalent(new[] { "Blink1", "ParamBreath" }, ids);
        }

        [Test]
        public void Apply_RefreshesSlotsAndListsThatOnlyPointAtOwnFiles()
        {
            // 이미 oma_*로 연결된 슬롯/목록은 자기 생성물이므로 다시 누르면 갱신된다; 원작자 파일이 있으면
            // 표정 슬롯은 유지, 모션 목록은 생성물을 덧붙인다(2026-08-29 개정 — 원작자 연결은 보존).
            var m = new CharacterManifest();
            m.SetExpression(EmotionSlots.Happy, "oma_happy.exp3.json");            // 자기 생성물 → 갱신
            m.SetExpression(EmotionSlots.Sad, "artist/sad.exp3.json");              // 원작자 → 유지
            m.idleMotions = new[] { "oma_idle_breath.motion3.json" };               // 전부 자기 생성물 → 갱신
            m.touchMotions = new[] { "oma_touch_startle.motion3.json", "artist/tap.motion3.json" };   // 섞임 → 생성물 덧붙임
            var r = new Live2DAutoSetResult();
            r.Expressions.Add((EmotionSlots.Happy, "oma_happy.exp3.json", "{}"));
            r.Expressions.Add((EmotionSlots.Sad, "oma_sad.exp3.json", "{}"));
            r.Idle.Add(("oma_idle_breath.motion3.json", "{}")); r.Idle.Add(("oma_idle_sway.motion3.json", "{}"));
            r.Touch.Add(("oma_touch_happy.motion3.json", "{}"));
            var summary = Live2DAutoSet.Apply(m, r, "");
            Assert.AreEqual("oma_happy.exp3.json", m.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("artist/sad.exp3.json", m.ExpressionFor(EmotionSlots.Sad));
            CollectionAssert.AreEqual(new[] { "oma_idle_breath.motion3.json", "oma_idle_sway.motion3.json" }, m.idleMotions);
            CollectionAssert.AreEqual(new[] { "oma_touch_startle.motion3.json", "artist/tap.motion3.json", "oma_touch_happy.motion3.json" }, m.touchMotions);
            Assert.IsTrue(summary.Any(s => s.Contains("갱신")), "갱신이 요약에 없다");
            Assert.IsTrue(summary.Any(s => s.Contains("Sad") && s.Contains("기존 파일 유지")));
        }

        [Test]
        public void IsOwnFile_And_Fillable_Predicates()
        {
            Assert.IsTrue(Live2DAutoSet.IsOwnFile("oma_happy.exp3.json"));
            Assert.IsTrue(Live2DAutoSet.IsOwnFile("sub/OMA_idle.motion3.json"));
            Assert.IsFalse(Live2DAutoSet.IsOwnFile("artist/oma_x/happy.exp3.json"));   // 폴더 이름이 아니라 파일명만 본다
            Assert.IsFalse(Live2DAutoSet.IsOwnFile(""));
            Assert.IsTrue(Live2DAutoSet.IsFillableSlot("")); Assert.IsTrue(Live2DAutoSet.IsFillableSlot("oma_sad.exp3.json")); Assert.IsFalse(Live2DAutoSet.IsFillableSlot("a.exp3.json"));
            Assert.IsTrue(Live2DAutoSet.IsFillableList(null)); Assert.IsTrue(Live2DAutoSet.IsFillableList(new string[0]));
            Assert.IsTrue(Live2DAutoSet.IsFillableList(new[] { "oma_a.motion3.json" })); Assert.IsFalse(Live2DAutoSet.IsFillableList(new[] { "oma_a.motion3.json", "b.motion3.json" }));
        }

        [Test]
        public void PickReactFile_MatchesFileNameContainingReactAndMood()
        {
            // Part D — EmotialController의 2D 반응 재생 배선이 쓰는 순수 판단 로직.
            var files = new[] { "live2d/oma_react_happy.motion3.json", "live2d/oma_react_sad.motion3.json" };
            Assert.AreEqual("live2d/oma_react_happy.motion3.json", Live2DAutoSet.PickReactFile(files, "happy"));
            Assert.AreEqual("live2d/oma_react_sad.motion3.json", Live2DAutoSet.PickReactFile(files, "sad"));
        }

        [Test]
        public void PickReactFile_NoMatch_ReturnsNull()
        {
            // neutral/angry/loading처럼 대응 클립이 없는 mood는 조용히 건너뛰어야 한다(2D는 로딩 루프 개념도 없다).
            var files = new[] { "live2d/oma_react_happy.motion3.json" };
            Assert.IsNull(Live2DAutoSet.PickReactFile(files, "angry"));
            Assert.IsNull(Live2DAutoSet.PickReactFile(files, "loading"));
            Assert.IsNull(Live2DAutoSet.PickReactFile(files, "neutral"));
        }

        [Test]
        public void PickReactFile_NullOrEmptyInputs_ReturnNullWithoutThrowing()
        {
            Assert.IsNull(Live2DAutoSet.PickReactFile(null, "happy"));
            Assert.IsNull(Live2DAutoSet.PickReactFile(new[] { "oma_react_happy.motion3.json" }, ""));
            Assert.IsNull(Live2DAutoSet.PickReactFile(new[] { "oma_react_happy.motion3.json" }, null));
        }

        [Test]
        public void FilterIdleByMood_PicksMoodTaggedFiles_WhenPresent()
        {
            // Part 1(2026-08-29 2차) — EmotialController.RandomIdleMotion의 2D 경로가 목록 그대로에 적용한다.
            var files = new[]
            {
                "live2d/oma_idle_breath.motion3.json", "live2d/oma_idle_sway.motion3.json",
                "live2d/oma_idle_happy_sway.motion3.json", "live2d/oma_idle_happy_hum.motion3.json",
                "live2d/oma_idle_sad_droop.motion3.json",
            };
            CollectionAssert.AreEquivalent(
                new[] { "live2d/oma_idle_happy_sway.motion3.json", "live2d/oma_idle_happy_hum.motion3.json" },
                Live2DAutoSet.FilterIdleByMood(files, "happy"));
        }

        [Test]
        public void FilterIdleByMood_NoMoodMatch_FallsBackToNeutralCandidates()
        {
            // mood 후보가 없으면(예: angry 클립 없음) 어떤 mood 토큰도 없는 중립 클립(breath/sway 등)만 남는다.
            var files = new[]
            {
                "live2d/oma_idle_breath.motion3.json", "live2d/oma_idle_sway.motion3.json",
                "live2d/oma_idle_happy_sway.motion3.json", "live2d/oma_idle_sad_droop.motion3.json",
            };
            CollectionAssert.AreEquivalent(
                new[] { "live2d/oma_idle_breath.motion3.json", "live2d/oma_idle_sway.motion3.json" },
                Live2DAutoSet.FilterIdleByMood(files, "angry"));
        }

        [Test]
        public void FilterIdleByMood_NoMoodAndNoNeutralCandidates_FallsBackToEverything()
        {
            // 전부 다른 mood 전용 클립뿐이면(예: happy/sad만 있고 요청은 angry) 아무것도 재생 못 하는 것보다 전체를 돌려준다.
            var files = new[] { "live2d/oma_idle_happy_sway.motion3.json", "live2d/oma_idle_sad_droop.motion3.json" };
            CollectionAssert.AreEquivalent(files, Live2DAutoSet.FilterIdleByMood(files, "angry"));
        }

        [Test]
        public void FilterIdleByMood_NeutralMood_ReturnsNeutralCandidatesDirectly()
        {
            // mood="neutral"은 "idle_neutral" 파일이 없어 1단계에서 매치가 안 나고, 2단계(중립 후보)로 자연히 떨어진다.
            var files = new[] { "live2d/oma_idle_breath.motion3.json", "live2d/oma_idle_happy_sway.motion3.json" };
            CollectionAssert.AreEquivalent(new[] { "live2d/oma_idle_breath.motion3.json" },
                Live2DAutoSet.FilterIdleByMood(files, "neutral"));
        }

        [Test]
        public void FilterIdleByMood_NullOrEmptyInputs_HandledSafely()
        {
            Assert.IsNull(Live2DAutoSet.FilterIdleByMood(null, "happy"));
            var files = new[] { "oma_idle_breath.motion3.json" };
            CollectionAssert.AreEqual(files, Live2DAutoSet.FilterIdleByMood(files, null));
            CollectionAssert.AreEqual(files, Live2DAutoSet.FilterIdleByMood(files, ""));
        }

        [Test]
        public void FilterReactByMood_TakesMoodTaggedAndUnlabeled_ButNotOtherMoods()
        {
            var files = new[] { "react_happy.vrma", "react_sad.vrma", "cheer.vrma" };
            CollectionAssert.AreEqual(new[] { "react_happy.vrma", "cheer.vrma" },
                Live2DAutoSet.FilterReactByMood(files, "happy"), "다른 감정 이름이 붙은 파일만 빠진다");
        }

        [Test]
        public void FilterReactByMood_Loading_TakesOnlyLoadingLabelledFiles()
        {
            // 로딩 루프는 무한 재생이라 이름 없는 반응이 걸리면 대기 내내 그게 돈다 — 라벨 붙은 것만 받는다.
            var files = new[] { "react_happy.vrma", "react_sad.vrma", "cheer.vrma" };
            CollectionAssert.IsEmpty(Live2DAutoSet.FilterReactByMood(files, "loading"));
            var loading = new[] { "react_loading.vrma" };
            CollectionAssert.AreEqual(loading, Live2DAutoSet.FilterReactByMood(loading, "loading"));
        }

        [Test]
        public void FilterReactByMood_NullOrEmptyInputs_HandledSafely()
        {
            Assert.IsNull(Live2DAutoSet.FilterReactByMood(null, "happy"));
            var files = new[] { "cheer.vrma" };
            CollectionAssert.AreEqual(files, Live2DAutoSet.FilterReactByMood(files, null));
            CollectionAssert.AreEqual(files, Live2DAutoSet.FilterReactByMood(files, ""));
            CollectionAssert.IsEmpty(Live2DAutoSet.FilterReactByMood(new string[0], "happy"));
        }

        [Test]
        public void BlinkOwnedParameterIds_FallsBackToSdkPair()
        {
            CollectionAssert.AreEqual(new[] { "ParamEyeLOpen", "ParamEyeROpen" },
                CharacterLoader.BlinkOwnedParameterIds(new Model3Info()).ToList());
            CollectionAssert.AreEqual(new[] { "G1" },
                CharacterLoader.BlinkOwnedParameterIds(new Model3Info { EyeBlinkIds = new[] { "G1" } }).ToList());
        }

        [Test]
        public void SuggestSensitiveDrawables_MatchesCommonNames_CaseInsensitive()
        {
            // 2026-08-29 사용자 요청("자동으로 할 수 있는 건 자동으로") — 드로어블 이름 휴리스틱으로 가슴/아래 후보 제안.
            var (chest, lower) = Live2DAutoSet.SuggestSensitiveDrawables(new[]
                { "D_BUST_L", "ArtMesh_chest01", "Mune_R", "D_BODY_03", "GroinShadow", "Leg_L", null, "" });
            CollectionAssert.AreEquivalent(new[] { "D_BUST_L", "ArtMesh_chest01", "Mune_R" }, chest);
            CollectionAssert.AreEquivalent(new[] { "GroinShadow" }, lower);
            var none = Live2DAutoSet.SuggestSensitiveDrawables(new[] { "Head", "Arm_L" });
            Assert.AreEqual(0, none.chest.Length); Assert.AreEqual(0, none.lower.Length);
            var nullIn = Live2DAutoSet.SuggestSensitiveDrawables(null);
            Assert.AreEqual(0, nullIn.chest.Length); Assert.AreEqual(0, nullIn.lower.Length);
        }

        static readonly string[] StagedPool =
        {
            "oma_touch_chest_s0_flinch.motion3.json", "oma_touch_chest_s1_shrink_shake.motion3.json",
            "oma_touch_chest_s2_swat_angry.motion3.json", "artist/chest_poke.motion3.json",
        };

        [Test]
        public void PickStagedFile_PrefersRequestedStage()
        {
            Assert.AreEqual("oma_touch_chest_s1_shrink_shake.motion3.json", Live2DAutoSet.PickStagedFile(StagedPool, 1, () => 0, null));
            Assert.AreEqual("oma_touch_chest_s2_swat_angry.motion3.json", Live2DAutoSet.PickStagedFile(StagedPool, 2, () => 7, null));
        }

        [Test]
        public void PickStagedFile_FallsBackToUnstaged_ThenToWhole()
        {
            // 요청 단계가 없으면 단계 없는 파일(원작자) → 그것도 없으면 전체(3D PickSensitiveUnion은 common에서 끝나고 끄덕 폴백 — 2D만 전체 폴백).
            var noS2 = new[] { "oma_touch_chest_s0_flinch.motion3.json", "artist/chest_poke.motion3.json" };
            Assert.AreEqual("artist/chest_poke.motion3.json", Live2DAutoSet.PickStagedFile(noS2, 2, () => 0, null));
            var onlyS0 = new[] { "oma_touch_chest_s0_flinch.motion3.json" };
            Assert.AreEqual("oma_touch_chest_s0_flinch.motion3.json", Live2DAutoSet.PickStagedFile(onlyS0, 2, () => 3, null));
        }

        [Test]
        public void PickStagedFile_AvoidsExclude_WhenAlternativeExists()
        {
            var two = new[] { "oma_touch_lower_s1_a.motion3.json", "oma_touch_lower_s1_b.motion3.json" };
            for (int r = 0; r < 5; r++)
                Assert.AreEqual("oma_touch_lower_s1_b.motion3.json", Live2DAutoSet.PickStagedFile(two, 1, () => r, "oma_touch_lower_s1_a.motion3.json"));
            // 대안이 없으면 exclude라도 돌려준다(아무것도 재생 못 함 방지)
            Assert.AreEqual("oma_touch_lower_s1_a.motion3.json", Live2DAutoSet.PickStagedFile(new[] { "oma_touch_lower_s1_a.motion3.json" }, 1, () => 0, "oma_touch_lower_s1_a.motion3.json"));
        }

        [Test]
        public void PickStagedFile_UsesRandIndex_OverMultipleCandidates()
        {
            var twoS1 = new[] { "oma_touch_lower_s1_a.motion3.json", "oma_touch_lower_s1_b.motion3.json" };
            Assert.AreEqual("oma_touch_lower_s1_a.motion3.json", Live2DAutoSet.PickStagedFile(twoS1, 1, () => 4, null));   // 4%2=0
            Assert.AreEqual("oma_touch_lower_s1_b.motion3.json", Live2DAutoSet.PickStagedFile(twoS1, 1, () => 3, null));   // 3%2=1
            Assert.AreEqual("oma_touch_lower_s1_b.motion3.json", Live2DAutoSet.PickStagedFile(twoS1, 1, () => -1, null));  // 음수도 안전(((−1%2)+2)%2=1)
            Assert.AreEqual("oma_touch_lower_s1_a.motion3.json", Live2DAutoSet.PickStagedFile(twoS1, 1, null, null));      // rand null → 첫 후보
        }

        [Test]
        public void PickStagedFile_EmptyOrNull_ReturnsNull()
        {
            Assert.IsNull(Live2DAutoSet.PickStagedFile(null, 0, () => 0, null));
            Assert.IsNull(Live2DAutoSet.PickStagedFile(new string[0], 0, () => 0, null));
            Assert.IsNull(Live2DAutoSet.PickStagedFile(new string[] { null, "" }, 0, () => 0, null));
        }

        /// <summary>Normalize를 거친 2D 매니페스트처럼 자동 그룹 4개를 갖춘다(스펙 2026-09-09 자동 파츠 그룹 §4).
        /// 가슴·아래를 먼저 넣어 partGroups[0]/[1] 색인을 유지하고, 머리·몸은 EnsureAutoGroups가 뒤에 붙인다.</summary>
        static CharacterManifest WithSensitiveGroups(string[] chestMotions = null, string[] lowerMotions = null, string[] chestDrawables = null,
            string[] headMotions = null, string[] bodyMotions = null)
        {
            var m = new CharacterManifest();
            m.partGroups = new[]
            {
                new PartGroup { name = Vrm.VrmBoneGroups.Chest, bones = new[] { Vrm.VrmBoneGroups.Chest }, motions = chestMotions ?? new string[0], drawableIdPrefixes = chestDrawables ?? new string[0] },
                new PartGroup { name = Vrm.VrmBoneGroups.LowerBody, bones = new[] { Vrm.VrmBoneGroups.LowerBody }, motions = lowerMotions ?? new string[0] },
            };
            m.EnsureAutoGroups();
            if (headMotions != null) m.partGroups.First(g => g.name == Vrm.VrmBoneGroups.Head).motions = headMotions;
            if (bodyMotions != null) m.partGroups.First(g => g.name == Vrm.VrmBoneGroups.Body).motions = bodyMotions;
            return m;
        }

        static Live2DAutoSetResult SensitiveOnlyResult()
        {
            var r = new Live2DAutoSetResult();
            r.SensitiveChest.Add(("oma_touch_chest_s0_flinch.motion3.json", "{}"));
            r.SensitiveChest.Add(("oma_touch_chest_s1_shrink_shake.motion3.json", "{}"));
            r.SensitiveLower.Add(("oma_touch_lower_s0_guard.motion3.json", "{}"));
            return r;
        }

        [Test]
        public void Apply_WiresSensitiveClipsIntoChestAndLowerGroups_Only()
        {
            var m = WithSensitiveGroups();
            m.touchMotions = new[] { "artist/poke.motion3.json" };
            var summary = Live2DAutoSet.Apply(m, SensitiveOnlyResult(), "live2d/");
            CollectionAssert.AreEqual(new[] { "live2d/oma_touch_chest_s0_flinch.motion3.json", "live2d/oma_touch_chest_s1_shrink_shake.motion3.json" }, m.partGroups[0].motions);
            CollectionAssert.AreEqual(new[] { "live2d/oma_touch_lower_s0_guard.motion3.json" }, m.partGroups[1].motions);
            CollectionAssert.AreEqual(new[] { "artist/poke.motion3.json" }, m.touchMotions);   // 다른 목록은 손대지 않는다(보충 경로)
            Assert.AreEqual(0, m.idleMotions.Length); Assert.AreEqual(0, m.reactMotions.Length);
            Assert.IsTrue(summary.Any(s => s.Contains("가슴")) && summary.Any(s => s.Contains("아래")));
        }

        [Test]
        public void Apply_SensitiveGroup_KeepsAuthorMotions_AndAppends()
        {
            var m = WithSensitiveGroups(chestMotions: new[] { "artist/chest.motion3.json" });
            Live2DAutoSet.Apply(m, SensitiveOnlyResult(), "");
            CollectionAssert.AreEqual(new[] { "artist/chest.motion3.json", "oma_touch_chest_s0_flinch.motion3.json", "oma_touch_chest_s1_shrink_shake.motion3.json" }, m.partGroups[0].motions);
        }

        [Test]
        public void Apply_SensitiveGroup_MissingGroup_NotesAndContinues()
        {
            var m = new CharacterManifest();   // partGroups 비어 있음(Normalize 전)
            var summary = Live2DAutoSet.Apply(m, SensitiveOnlyResult(), "");
            Assert.IsTrue(summary.Any(s => s.Contains("그룹이 없어")));
        }

        [Test]
        public void Unapply_ClearsOwnSensitiveGroupMotions_KeepsAuthor()
        {
            var m = WithSensitiveGroups(
                chestMotions: new[] { "artist/chest.motion3.json", "oma_touch_chest_s0_flinch.motion3.json" },
                lowerMotions: new[] { "live2d/oma_touch_lower_s2_stomp_angry.motion3.json" });
            var summary = Live2DAutoSet.Unapply(m);
            CollectionAssert.AreEqual(new[] { "artist/chest.motion3.json" }, m.partGroups[0].motions);
            Assert.AreEqual(0, m.partGroups[1].motions.Length);
            Assert.IsTrue(summary.Any(s => s.Contains("파츠 그룹 반응 모션 2개")));
        }

        [Test]
        public void NeedsAutoGroupTopUp_RequiresOwnSet_AndMissingGroupClips()
        {
            // 조건(스펙 2026-09-09 자동 파츠 그룹 §5-4): Live2D ∧ (대기/터치/반응에 oma_ 있음) ∧ (자동 그룹 4개 중 항목이 하나도 없는 그룹이 있음)
            var noSet = WithSensitiveGroups(); noSet.touchMotions = new[] { "artist/poke.motion3.json" };
            Assert.IsFalse(Live2DAutoSet.NeedsAutoGroupTopUp(noSet), "자동 세트 없음(Lucia) → 보충 안 함");

            var setNoGroups = WithSensitiveGroups(); setNoGroups.touchMotions = new[] { "oma_touch_shy.motion3.json" };
            Assert.IsTrue(Live2DAutoSet.NeedsAutoGroupTopUp(setNoGroups));

            var setIdleOnly = WithSensitiveGroups(); setIdleOnly.idleMotions = new[] { "live2d/oma_idle_breath.motion3.json" };
            Assert.IsTrue(Live2DAutoSet.NeedsAutoGroupTopUp(setIdleOnly));

            var half = WithSensitiveGroups(chestMotions: new[] { "oma_touch_chest_s0_flinch.motion3.json" });
            half.reactMotions = new[] { "oma_react_happy.motion3.json" };
            Assert.IsTrue(Live2DAutoSet.NeedsAutoGroupTopUp(half), "한쪽만 있어도 보충");

            // 자동 그룹은 머리·몸까지 4개다(스펙 §4) — 넷 다 차 있어야 "보충 불필요"다.
            var done = WithSensitiveGroups(chestMotions: new[] { "oma_touch_chest_s0_flinch.motion3.json" }, lowerMotions: new[] { "oma_touch_lower_s0_guard.motion3.json" },
                headMotions: new[] { "oma_touch_head_pat.motion3.json" }, bodyMotions: new[] { "oma_touch_startle.motion3.json" });
            done.touchMotions = new[] { "oma_touch_shy.motion3.json" };
            Assert.IsFalse(Live2DAutoSet.NeedsAutoGroupTopUp(done));

            var headEmpty = WithSensitiveGroups(chestMotions: new[] { "oma_touch_chest_s0_flinch.motion3.json" }, lowerMotions: new[] { "oma_touch_lower_s0_guard.motion3.json" },
                bodyMotions: new[] { "oma_touch_startle.motion3.json" });
            headEmpty.touchMotions = new[] { "oma_touch_shy.motion3.json" };
            Assert.IsTrue(Live2DAutoSet.NeedsAutoGroupTopUp(headEmpty), "머리 그룹만 비어도 보충");

            var authorInGroups = WithSensitiveGroups(chestMotions: new[] { "artist/chest.motion3.json" }, lowerMotions: new[] { "artist/lower.motion3.json" },
                headMotions: new[] { "artist/head.motion3.json" }, bodyMotions: new[] { "artist/body.motion3.json" });
            authorInGroups.touchMotions = new[] { "oma_touch_shy.motion3.json" };
            Assert.IsFalse(Live2DAutoSet.NeedsAutoGroupTopUp(authorInGroups), "원작자 파일이 있는 그룹은 사용자가 정한 것 — 자동 보충하지 않는다(프리셋 [전부]로 추가 가능)");

            var vrm = WithSensitiveGroups(); vrm.Kind = CharacterKind.Vrm; vrm.touchMotions = new[] { "oma_touch_shy.motion3.json" };
            Assert.IsFalse(Live2DAutoSet.NeedsAutoGroupTopUp(vrm));
            Assert.IsFalse(Live2DAutoSet.NeedsAutoGroupTopUp(null));
        }

        [Test]
        public void Manifest_HasDrawablePrefixes_ReflectsUserMapping()
        {
            var m = WithSensitiveGroups(chestDrawables: new[] { "ArtMesh42" });
            Assert.IsTrue(m.HasDrawablePrefixes(Vrm.VrmBoneGroups.Chest));
            Assert.IsFalse(m.HasDrawablePrefixes(Vrm.VrmBoneGroups.LowerBody));
            Assert.IsFalse(m.HasDrawablePrefixes("NoSuchGroup"));
            Assert.IsFalse(new CharacterManifest().HasDrawablePrefixes(Vrm.VrmBoneGroups.Chest));
        }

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
                m.partGroups.First(g => g.name == Vrm.VrmBoneGroups.Head).motions);
            CollectionAssert.AreEquivalent(new[] { "oma_touch_startle.motion3.json", "oma_touch_dislike.motion3.json", "oma_touch_tickle.motion3.json" },
                m.partGroups.First(g => g.name == Vrm.VrmBoneGroups.Body).motions);
        }

    }
}
