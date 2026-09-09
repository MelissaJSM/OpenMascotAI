using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Characters.AutoGen;
using OpenMascotAI.Characters.Motion;
using Live2D.Cubism.Framework.Json;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    public class Live2DMotionCatalogTests
    {
        static Live2DRoleMap FullMap()
            => Live2DParamResolver.Resolve(Live2DParamResolverTests.StandardSet(), new string[0], Live2DParamResolverTests.LookOwned);

        static Live2DAutoSetResult BuildAll()
            => Live2DMotionCatalog.Build(FullMap(), EmotionSlots.All, needIdle: true, needTouch: true);

        [Test]
        public void Build_FullModel_GeneratesWholeBasicSet()
        {
            // 2026-08-29 2차: 9종 → 21종 확충 — 감정별 대기 6종(Idle 5→11), 터치 4종(2→6), 반응 2종(2→4).
            var r = BuildAll();
            Assert.AreEqual(4, r.Expressions.Count);
            Assert.AreEqual(11, r.Idle.Count);
            Assert.AreEqual(6, r.Touch.Count);
            Assert.AreEqual(4, r.React.Count);
            Assert.IsTrue(r.Expressions.All(x => x.fileName.StartsWith("oma_") && x.fileName.EndsWith(".exp3.json")));
            Assert.IsTrue(r.Idle.Concat(r.Touch).Concat(r.React).All(x => x.fileName.StartsWith("oma_") && x.fileName.EndsWith(".motion3.json")));
        }

        [Test]
        public void Build_FullModel_GeneratesReactClips()
        {
            // needReact 기본값 true로 감정 전환 반응 클립 4종(2026-08-29 2차: angry/loading 추가)이 생성돼야 한다.
            var r = BuildAll();
            CollectionAssert.AreEquivalent(new[]
            { "oma_react_happy.motion3.json", "oma_react_sad.motion3.json", "oma_react_angry.motion3.json", "oma_react_loading.motion3.json" },
                r.React.Select(x => x.fileName).ToList());
        }

        [Test]
        public void Build_FullModel_GeneratesMoodIdleClips()
        {
            // 2026-08-29 2차 — 감정별 대기 6종이 "idle_"+mood 파일명 규약대로 생성돼야 FilterIdleByMood가 고를 수 있다.
            var r = BuildAll();
            var names = r.Idle.Select(x => x.fileName).ToList();
            CollectionAssert.Contains(names, "oma_idle_happy_sway.motion3.json");
            CollectionAssert.Contains(names, "oma_idle_happy_hum.motion3.json");
            CollectionAssert.Contains(names, "oma_idle_sad_droop.motion3.json");
            CollectionAssert.Contains(names, "oma_idle_sad_sigh.motion3.json");
            CollectionAssert.Contains(names, "oma_idle_angry_glance.motion3.json");
            CollectionAssert.Contains(names, "oma_idle_angry_tap.motion3.json");
        }

        [Test]
        public void Build_FullModel_GeneratesTouchClips()
        {
            // 2026-08-29 2차 — 터치 신규 4종.
            var r = BuildAll();
            var names = r.Touch.Select(x => x.fileName).ToList();
            CollectionAssert.Contains(names, "oma_touch_shy.motion3.json");
            CollectionAssert.Contains(names, "oma_touch_dislike.motion3.json");
            CollectionAssert.Contains(names, "oma_touch_tickle.motion3.json");
            CollectionAssert.Contains(names, "oma_touch_tilt.motion3.json");
        }

        [Test]
        public void Expressions_RoundtripAndUseOnlyAllowedParams()
        {
            var map = FullMap();
            foreach (var (slot, fileName, json) in BuildAll().Expressions)
            {
                var e = CubismExp3Json.LoadFrom(json);
                Assert.NotNull(e, fileName);
                Assert.Greater(e.Parameters.Length, 0, fileName);
                foreach (var p in e.Parameters)
                {
                    Assert.AreEqual("Add", p.Blend, fileName);
                    // 시선 소유·깜빡임·립싱크 파라미터는 표정에 못 들어온다(스펙 §4)
                    Assert.IsFalse(Live2DParamResolverTests.LookOwned.Contains(p.Id), $"{fileName}: 시선 소유 {p.Id}");
                    Assert.AreNotEqual("ParamEyeLOpen", p.Id, fileName);
                    Assert.AreNotEqual("ParamMouthOpenY", p.Id, fileName);
                }
            }
        }

        [Test]
        public void Motions_RoundtripThroughMotionClipData()
        {
            var r = BuildAll();
            foreach (var (fileName, json) in r.Idle.Concat(r.Touch).Concat(r.React).Concat(r.HeadTouch))
            {
                var clip = MotionClipData.FromMotion3Json(json, fileName);
                Assert.NotNull(clip, fileName);
                Assert.Greater(clip.Length, 0f, fileName);
                Assert.Greater(clip.CurveCount, 0, fileName);
                Assert.IsTrue(clip.Kinds.All(k => k == MotionCurveKind.Parameter), fileName);
            }
        }

        [Test]
        public void IdleClips_LoopWithSeamlessEnds()
        {
            foreach (var (fileName, json) in BuildAll().Idle)
            {
                var clip = MotionClipData.FromMotion3Json(json, fileName);
                Assert.IsTrue(clip.Loop, fileName);
                for (int c = 0; c < clip.CurveCount; c++)
                    Assert.AreEqual(clip.Curves[c].Evaluate(0f), clip.Curves[c].Evaluate(clip.Length), 1e-3f,
                        $"{fileName} {clip.Ids[c]}: 루프 이음매가 어긋난다");
            }
        }

        [Test]
        public void TouchClips_DoNotLoop_AndReturnToStart()
        {
            foreach (var (fileName, json) in BuildAll().Touch)
            {
                var clip = MotionClipData.FromMotion3Json(json, fileName);
                Assert.IsFalse(clip.Loop, fileName);
                for (int c = 0; c < clip.CurveCount; c++)
                    Assert.AreEqual(clip.Curves[c].Evaluate(0f), clip.Curves[c].Evaluate(clip.Length), 1e-3f,
                        $"{fileName} {clip.Ids[c]}: 시작·끝이 다르면 재생 후 자세가 튄다");
            }
        }

        [Test]
        public void ReactClips_DoNotLoop_AndReturnToStart()
        {
            // Part B — 반응 클립도 터치처럼 비루프 단발이고 시작=끝이어야 재생 후 자세가 튀지 않는다.
            foreach (var (fileName, json) in BuildAll().React)
            {
                var clip = MotionClipData.FromMotion3Json(json, fileName);
                Assert.IsFalse(clip.Loop, fileName);
                for (int c = 0; c < clip.CurveCount; c++)
                    Assert.AreEqual(clip.Curves[c].Evaluate(0f), clip.Curves[c].Evaluate(clip.Length), 1e-3f,
                        $"{fileName} {clip.Ids[c]}: 시작·끝이 다르면 재생 후 자세가 튄다");
            }
        }

        [Test]
        public void Motions_AllCurveValuesStayInParameterRange()
        {
            var map = FullMap();
            var byId = map.Roles.Values.ToDictionary(p => p.Id, p => p);
            var r = BuildAll();
            foreach (var (fileName, json) in r.Idle.Concat(r.Touch).Concat(r.React).Concat(r.HeadTouch))
            {
                var clip = MotionClipData.FromMotion3Json(json, fileName);
                for (int c = 0; c < clip.CurveCount; c++)
                {
                    var p = byId[clip.Ids[c]];   // 커브 ID는 반드시 해석된 파라미터 중 하나(아니면 여기서 KeyNotFound로 실패)
                    for (int i = 0; i <= 60; i++)
                    {
                        float v = clip.Curves[c].Evaluate(clip.Length * i / 60f);
                        Assert.That(v, Is.InRange(p.Min - 1e-3f, p.Max + 1e-3f), $"{fileName} {p.Id} t={clip.Length * i / 60f:0.00}: {v}");
                    }
                }
            }
        }

        [Test]
        public void IdleClips_KeepASurvivalChannel()
        {
            // 시선이 켜져 있어도 살아 보여야 한다 — 대기 클립마다 시선 비소유 커브가 1개 이상(스펙 §4).
            foreach (var (fileName, json) in BuildAll().Idle)
            {
                var clip = MotionClipData.FromMotion3Json(json, fileName);
                Assert.IsTrue(clip.Ids.Any(id => !Live2DParamResolverTests.LookOwned.Contains(id)),
                    fileName + ": 모든 커브가 시선 소유 — 시선이 켜지면 죽은 클립이 된다");
            }
        }

        [Test]
        public void IdleClips_SurvivalChannelHasVisibleAmplitude()
        {
            // 시선이 켜진 기본 상태에서 보이는 건 생존 채널뿐이다 — 그 채널의 진폭이 범위의 30% 미만이면 "멈춘 캐릭터"다(스펙 §4).
            // 2026-08-29: "살짝 까딱거리고 끝" 신고에 따라 하한을 0.15 → 0.3으로 상향(사용자 결정: 현행 대비 2.5배 수준 강화).
            var map = FullMap();
            var byId = map.Roles.Values.ToDictionary(p => p.Id, p => p);
            foreach (var (fileName, json) in BuildAll().Idle)
            {
                var clip = MotionClipData.FromMotion3Json(json, fileName);
                float best = 0f;
                for (int c = 0; c < clip.CurveCount; c++)
                {
                    if (Live2DParamResolverTests.LookOwned.Contains(clip.Ids[c])) continue;
                    var p = byId[clip.Ids[c]];
                    float half = Mathf.Max(p.Max - p.Default, p.Default - p.Min);
                    for (int i = 0; i <= 60; i++)
                        best = Mathf.Max(best, Mathf.Abs(clip.Curves[c].Evaluate(clip.Length * i / 60f) - p.Default) / half);
                }
                Assert.GreaterOrEqual(best, 0.3f, fileName + ": 생존 채널 진폭이 너무 작다");
            }
        }

        [Test]
        public void TouchStartle_KeepsFaceSurvivalChannels()
        {
            // 시선이 켜지면 몸 X/Z·머리 Y가 덮여 머리 Z만 남는다 — 눈썹 치켜뜸이 있어야 "움찔"로 읽힌다.
            var startle = BuildAll().Touch.First(x => x.fileName.Contains("startle"));
            var clip = MotionClipData.FromMotion3Json(startle.json, startle.fileName);
            Assert.IsTrue(clip.Ids.Contains("ParamBrowLY") && clip.Ids.Contains("ParamBrowRY"), "눈썹 생존 채널 없음");
            int i = System.Array.IndexOf(clip.Ids, "ParamBrowLY");
            Assert.Greater(clip.Curves[i].Evaluate(0.22f), 0.5f, "눈썹이 충분히 올라가지 않는다");
            Assert.AreEqual(0f, clip.Curves[i].Evaluate(clip.Length), 1e-3f, "눈썹이 제자리로 돌아오지 않는다");
        }

        [Test]
        public void Expressions_FollowCubismBrowConventions()
        {
            // 근거: 이 리포의 Hiyori 원작자 exp3(happy: BrowForm +0.67 / angry: BrowForm −1)와 공식 Mao 샘플
            // (angry: BrowAngle −1 + BrowForm −1, troubled: BrowForm +1). 눈썹 Form/Angle 부호가 뒤집히면 감정이 뒤집힌다.
            var byFile = BuildAll().Expressions.ToDictionary(x => x.fileName, x => CubismExp3Json.LoadFrom(x.json).Parameters.ToDictionary(p => p.Id, p => p.Value));
            var happy = byFile["oma_happy.exp3.json"]; var sad = byFile["oma_sad.exp3.json"]; var angry = byFile["oma_angry.exp3.json"];
            Assert.Greater(happy["ParamBrowLForm"], 0f, "Happy 눈썹 Form은 + (둥근 아치)");
            Assert.Greater(happy["ParamEyeLSmile"], 0.9f);
            Assert.Less(angry["ParamBrowLAngle"], 0f, "Angry 눈썹 Angle은 −");
            Assert.Less(angry["ParamBrowLForm"], 0f, "Angry 눈썹 Form은 −");
            Assert.Greater(sad["ParamBrowLAngle"], 0f, "Sad 눈썹 Angle은 + (곤란)");
            Assert.Less(sad["ParamMouthForm"], -0.9f);
            Assert.IsFalse(sad.TryGetValue("ParamBrowLY", out var y) && y < -0.3f, "Sad가 눈썹을 내리누르면 화난 얼굴이 된다");
        }

        [Test]
        public void Sad_SurvivesOnBrowHeightOnlyModel()
        {
            // 눈썹 각도/모양·입꼬리가 없고 눈썹 높이만 있는 간이 모델 — Sad가 통째로 빠지면 안 된다(2026-08-20 신고: "슬픔이 등록되지 않는다").
            var ps = new List<Live2DParamDescriptor>
            { Live2DParamResolverTests.P("ParamBrowLY", -1f, 1f), Live2DParamResolverTests.P("ParamBrowRY", -1f, 1f) };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            var r = Live2DMotionCatalog.Build(map, new[] { EmotionSlots.Sad }, needIdle: false, needTouch: false);
            Assert.AreEqual(1, r.Expressions.Count, string.Join(" | ", r.Notes));
            var e = CubismExp3Json.LoadFrom(r.Expressions[0].json);
            Assert.IsTrue(e.Parameters.All(p => p.Value < 0f && p.Value > -0.35f), "보조 단서는 약하게 내려야 화난 얼굴이 안 된다");
        }

        [Test]
        public void SkippedExpression_NoteExplainsWhichRolesAndWhy()
        {
            // 입꼬리가 [0..1] 기본값 0(내릴 여지 없음)이고 눈썹은 아예 없는 모델 — 진단이 "무엇이 왜" 빠졌는지 말해야 한다.
            var ps = new List<Live2DParamDescriptor> { Live2DParamResolverTests.P("ParamMouthForm", 0f, 1f, 0f) };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            var r = Live2DMotionCatalog.Build(map, new[] { EmotionSlots.Sad }, needIdle: false, needTouch: false);
            Assert.AreEqual(0, r.Expressions.Count);
            var note = r.Notes.Single(n => n.StartsWith(EmotionSlots.Sad));
            StringAssert.Contains("눈썹 각도 없음", note);
            StringAssert.Contains("입꼬리(ParamMouthForm) 기본값이 최솟값이라 내릴 여지 없음", note);
        }

        [Test]
        public void LiveroiD_LikeModel_GetsAllFourExpressions()
        {
            // LiveroiD_A-Y01 실측 구성: 눈썹 높이 L/R + 통합 눈썹 모양(困り眉) + 눈웃음 L/R + 照れ顔(볼) + 입꼬리(LipSync 그룹에 들어 있음),
            // 눈썹 각도 없음. 2026-08-20 신고: Sad가 생성되지 않았다(입꼬리 금지 + 통합 눈썹 미해석 + Sad에 눈썹 높이 없음).
            var ps = new List<Live2DParamDescriptor>
            {
                Live2DParamResolverTests.P("ParamBrowLY", -1f, 1f, name: "左眉　上下"), Live2DParamResolverTests.P("ParamBrowRY", -1f, 1f, name: "右眉　上下"),
                Live2DParamResolverTests.P("ParamBrowForm", -1f, 1f, name: "困り眉"),
                Live2DParamResolverTests.P("ParamEyeLSmile", 0f, 1f, name: "左眼　笑顔"), Live2DParamResolverTests.P("ParamEyeRSmile", 0f, 1f, name: "右眼　笑顔"),
                Live2DParamResolverTests.P("ParamBlush", 0f, 1f, name: "照れ顔"), Live2DParamResolverTests.P("ParamMouthForm", -1f, 1f, name: "口　変形"),
                Live2DParamResolverTests.P("ParamMouthOpenY", 0f, 1f, name: "口　開閉"), Live2DParamResolverTests.P("ParamAngleZ"),
            };
            var info = new Model3Info { EyeBlinkIds = new[] { "ParamEyeLOpen", "ParamEyeROpen" }, LipSyncIds = new[] { "ParamMouthOpenY", "ParamMouthForm" } };
            var banned = CharacterLoader.RuntimeOwnedParameterIds(new CharacterManifest(), info);
            var map = Live2DParamResolver.Resolve(ps, banned, Live2DParamResolverTests.LookOwned);
            var r = Live2DMotionCatalog.Build(map, EmotionSlots.All, needIdle: false, needTouch: false);
            CollectionAssert.AreEquivalent(EmotionSlots.All, r.Expressions.Select(x => x.slot).ToList(), string.Join(" | ", r.Notes));
            var sad = CubismExp3Json.LoadFrom(r.Expressions.First(x => x.slot == EmotionSlots.Sad).json).Parameters.ToDictionary(p => p.Id, p => p.Value);
            Assert.AreEqual(-1f, sad["ParamMouthForm"], 1e-4f, "입꼬리(LipSync 그룹)가 Sad에 들어와야 한다");
            Assert.Greater(sad["ParamBrowForm"], 0f, "통합 困り眉가 Sad에 +로 들어와야 한다");
            Assert.IsFalse(sad.ContainsKey("ParamMouthOpenY"), "입 여닫기는 레시피에 없다");
        }

        [Test]
        public void Build_OnlyRequestedSlots()
        {
            var r = Live2DMotionCatalog.Build(FullMap(), new[] { EmotionSlots.Sad }, needIdle: false, needTouch: true);
            Assert.AreEqual(1, r.Expressions.Count);
            Assert.AreEqual(EmotionSlots.Sad, r.Expressions[0].slot);
            Assert.AreEqual(0, r.Idle.Count);
            Assert.AreEqual(6, r.Touch.Count);   // 2026-08-29 2차: 터치 4종 추가(2 → 6)
        }

        [Test]
        public void Build_PoorModel_SkipsEmptyClipsWithNotes()
        {
            // 머리 기울임(HeadZ)만 있는 모델: 표정은 전부 건너뛰고, 모션은 HeadZ 커브가 있는 것만 생성된다.
            var ps = new List<Live2DParamDescriptor> { Live2DParamResolverTests.P("ParamAngleZ") };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            var r = Live2DMotionCatalog.Build(map, EmotionSlots.All, needIdle: true, needTouch: true);
            Assert.AreEqual(0, r.Expressions.Count);
            Assert.Greater(r.Notes.Count, 0);
            foreach (var (fileName, json) in r.Idle.Concat(r.Touch))
                Assert.Greater(MotionClipData.FromMotion3Json(json, fileName).CurveCount, 0, fileName);
        }

        [Test]
        public void Build_NothingResolved_EmptyResult()
        {
            var map = Live2DParamResolver.Resolve(new List<Live2DParamDescriptor>(), new string[0], new string[0]);
            var r = Live2DMotionCatalog.Build(map, EmotionSlots.All, needIdle: true, needTouch: true);
            Assert.IsTrue(r.IsEmpty);
            Assert.Greater(r.Notes.Count, 0);
        }

        [Test]
        public void Build_Deterministic()
        {
            var a = BuildAll(); var b = BuildAll();
            CollectionAssert.AreEqual(a.Expressions.Select(x => x.json).ToList(), b.Expressions.Select(x => x.json).ToList());
            CollectionAssert.AreEqual(a.Idle.Select(x => x.json).ToList(), b.Idle.Select(x => x.json).ToList());
            CollectionAssert.AreEqual(a.Touch.Select(x => x.json).ToList(), b.Touch.Select(x => x.json).ToList());
            CollectionAssert.AreEqual(a.React.Select(x => x.json).ToList(), b.React.Select(x => x.json).ToList());
            CollectionAssert.AreEqual(a.HeadTouch.Select(x => x.json).ToList(), b.HeadTouch.Select(x => x.json).ToList());
        }

        [Test]
        public void Expressions_SkipLookOwnedRoles_EvenNonDefaultOnes()
        {
            // manifest lookParameters는 어떤 ID든 시선 소유로 지정할 수 있다 — 입꼬리·볼이 시선 소유면 표정에서 빠져야 한다.
            var map = Live2DParamResolver.Resolve(Live2DParamResolverTests.StandardSet(),
                new string[0], new[] { "ParamMouthForm", "ParamCheek" });
            var r = Live2DMotionCatalog.Build(map, new[] { EmotionSlots.Happy }, needIdle: false, needTouch: false);
            Assert.AreEqual(1, r.Expressions.Count);
            var e = CubismExp3Json.LoadFrom(r.Expressions[0].json);
            Assert.IsFalse(e.Parameters.Any(p => p.Id == "ParamMouthForm" || p.Id == "ParamCheek"),
                "시선 소유 파라미터가 표정에 들어갔다");
        }

        [Test]
        public void Build_BreathOnlyModel_SkipsCurvelessClipsWithNotes()
        {
            // ParamBreath만 있는 모델: breath 클립만 남고 sway/look/터치 2종은 커브 0개로 건너뛴다(AddClip 스킵 경로).
            var ps = new List<Live2DParamDescriptor> { Live2DParamResolverTests.P("ParamBreath", 0f, 1f) };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            var r = Live2DMotionCatalog.Build(map, EmotionSlots.All, needIdle: true, needTouch: true);
            Assert.AreEqual(1, r.Idle.Count);
            Assert.AreEqual("oma_idle_breath.motion3.json", r.Idle[0].fileName);
            Assert.AreEqual(0, r.Touch.Count);
            Assert.IsTrue(r.Notes.Any(n => n.Contains("oma_idle_sway")), "스킵 노트 없음");
        }

        [Test]
        public void Expressions_DropZeroDeltaParams()
        {
            // Default가 Max에 붙은 파라미터(움직일 여지 0)는 델타 0이라 표정에서 빠진다.
            var ps = Live2DParamResolverTests.StandardSet()
                .Select(p => p.Id == "ParamCheek" ? Live2DParamResolverTests.P("ParamCheek", 0f, 1f, 1f) : p).ToList();
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            var r = Live2DMotionCatalog.Build(map, new[] { EmotionSlots.Happy }, needIdle: false, needTouch: false);
            var e = CubismExp3Json.LoadFrom(r.Expressions[0].json);
            Assert.IsFalse(e.Parameters.Any(p => p.Id == "ParamCheek"), "델타 0 파라미터가 남았다");
        }

        [Test]
        public void IdleClips_AllLookOwned_AreSkippedWithNotes()
        {
            // 머리 X·눈동자뿐이고 그마저 전부 시선 소유인 모델: 켜진 시선에 덮여 멈춰 보이므로 만들지 않는다.
            var ps = new List<Live2DParamDescriptor>
            { Live2DParamResolverTests.P("ParamAngleX"), Live2DParamResolverTests.P("ParamEyeBallX", -1f, 1f) };
            var map = Live2DParamResolver.Resolve(ps, new string[0], Live2DParamResolverTests.LookOwned);
            var r = Live2DMotionCatalog.Build(map, EmotionSlots.All, needIdle: true, needTouch: false);
            Assert.AreEqual(0, r.Idle.Count);
            Assert.IsTrue(r.Notes.Any(n => n.Contains("시선 소유")), "건너뛴 이유가 진단에 없다");
        }

        [Test]
        public void IdleLook_RequiresAHeadRole()
        {
            // 눈동자만 있는 모델(시선 비소유): 둘러보기는 머리 역할이 없어 생성되지 않는다(스펙 §5).
            var ps = new List<Live2DParamDescriptor> { Live2DParamResolverTests.P("ParamEyeBallX", -1f, 1f) };
            var map = Live2DParamResolver.Resolve(ps, new string[0], new string[0]);
            var r = Live2DMotionCatalog.Build(map, EmotionSlots.All, needIdle: true, needTouch: false);
            Assert.IsFalse(r.Idle.Any(x => x.fileName.Contains("look")));
            Assert.IsTrue(r.Notes.Any(n => n.Contains("머리 역할 없음")));
        }

        // ── 민감 부위 단계 클립 6종(스펙 2026-09-09 §4-1) ──

        static readonly string[] SensitiveNames =
        {
            "oma_touch_chest_s0_flinch.motion3.json", "oma_touch_chest_s1_shrink_shake.motion3.json", "oma_touch_chest_s2_swat_angry.motion3.json",
            "oma_touch_lower_s0_guard.motion3.json", "oma_touch_lower_s1_crouch_shy.motion3.json", "oma_touch_lower_s2_stomp_angry.motion3.json",
        };

        [Test]
        public void Build_FullModel_GeneratesSixSensitiveClips_WithStageTokens()
        {
            var r = BuildAll();
            CollectionAssert.AreEqual(SensitiveNames.Take(3).ToList(), r.SensitiveChest.Select(x => x.fileName).ToList());
            CollectionAssert.AreEqual(SensitiveNames.Skip(3).ToList(), r.SensitiveLower.Select(x => x.fileName).ToList());
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(i, Vrm.Motion.DefaultVrmaScan.StageOfName(r.SensitiveChest[i].fileName), r.SensitiveChest[i].fileName);
                Assert.AreEqual(i, Vrm.Motion.DefaultVrmaScan.StageOfName(r.SensitiveLower[i].fileName), r.SensitiveLower[i].fileName);
            }
            Assert.IsFalse(r.Touch.Any(x => x.fileName.Contains("_chest_") || x.fileName.Contains("_lower_")), "민감 클립은 전신 터치 풀에 들어가면 안 된다");
        }

        [Test]
        public void Build_NeedSensitiveFalse_SkipsThem_AndIsEmptyCountsThem()
        {
            var none = Live2DMotionCatalog.Build(FullMap(), EmotionSlots.All, needIdle: true, needTouch: true, needReact: true, needSensitive: false);
            Assert.AreEqual(0, none.SensitiveChest.Count); Assert.AreEqual(0, none.SensitiveLower.Count);
            // 보충 경로(스펙 §5-2): 민감만 요청 → 다른 목록은 비고 IsEmpty는 false
            var only = Live2DMotionCatalog.Build(FullMap(), new string[0], needIdle: false, needTouch: false, needReact: false, needSensitive: true);
            Assert.AreEqual(0, only.Expressions.Count + only.Idle.Count + only.Touch.Count + only.React.Count);
            Assert.AreEqual(3, only.SensitiveChest.Count); Assert.AreEqual(3, only.SensitiveLower.Count);
            Assert.IsFalse(only.IsEmpty);
        }

        static int SignChanges(MotionClipData clip, string id, Live2DParamDescriptor p)
        {
            int c = System.Array.IndexOf(clip.Ids, id);
            Assert.GreaterOrEqual(c, 0, id + " 커브 없음");
            float half = Mathf.Max(p.Max - p.Default, p.Default - p.Min);
            int changes = 0, last = 0;
            for (int i = 0; i <= 400; i++)
            {
                float v = (clip.Curves[c].Evaluate(clip.Length * i / 400f) - p.Default) / half;
                int s = v > 0.1f ? 1 : v < -0.1f ? -1 : 0;
                if (s != 0 && last != 0 && s != last) changes++;
                if (s != 0) last = s;
            }
            return changes;
        }

        [Test]
        public void SensitiveClips_Stage1And2_ShakeHead()
        {
            // "얼굴 좌우로 흔드는 것조차 없다"(사용자 신고 2026-09-09) — s1은 3회, s2는 4회 도리도리(HeadX 부호 변화 5·7회 이상).
            var map = FullMap(); var headX = map.Roles[Live2DRole.HeadX];
            var r = BuildAll();
            foreach (var list in new[] { r.SensitiveChest, r.SensitiveLower })
            {
                var s1 = MotionClipData.FromMotion3Json(list[1].json, list[1].fileName);
                var s2 = MotionClipData.FromMotion3Json(list[2].json, list[2].fileName);
                Assert.GreaterOrEqual(SignChanges(s1, headX.Id, headX), 5, list[1].fileName + ": 도리도리 부족");
                Assert.GreaterOrEqual(SignChanges(s2, headX.Id, headX), 7, list[2].fileName + ": 도리도리 부족");
            }
        }

        [Test]
        public void SensitiveClips_Stage0And1_Blush_Stage2_DoesNot()
        {
            var map = FullMap(); var cheek = map.Roles[Live2DRole.Cheek].Id;
            var r = BuildAll();
            foreach (var list in new[] { r.SensitiveChest, r.SensitiveLower })
            {
                for (int s = 0; s < 2; s++)
                {
                    var clip = MotionClipData.FromMotion3Json(list[s].json, list[s].fileName);
                    int c = System.Array.IndexOf(clip.Ids, cheek);
                    Assert.GreaterOrEqual(c, 0, list[s].fileName + ": 홍조 없음");
                    Assert.Greater(clip.Curves[c].Evaluate(0.5f), 0.8f, list[s].fileName + ": 홍조가 약하다");
                    Assert.AreEqual(0f, clip.Curves[c].Evaluate(clip.Length), 1e-3f, list[s].fileName + ": 홍조가 안 꺼진다");
                }
                var angry = MotionClipData.FromMotion3Json(list[2].json, list[2].fileName);
                Assert.IsFalse(angry.Ids.Contains(cheek), list[2].fileName + ": 화날 땐 홍조 커브가 없어야 한다");
            }
        }

        [Test]
        public void SensitiveClips_Brows_TroubledOnStage1_AngryOnStage2()
        {
            // 눈썹 부호 규약: Form +1 = 곤란, −1 = 화남(카탈로그 주석·Expressions_FollowCubismBrowConventions).
            var map = FullMap(); var form = map.Roles[Live2DRole.BrowLForm];
            var r = BuildAll();
            foreach (var list in new[] { r.SensitiveChest, r.SensitiveLower })
            {
                var s1 = MotionClipData.FromMotion3Json(list[1].json, list[1].fileName);
                var s2 = MotionClipData.FromMotion3Json(list[2].json, list[2].fileName);
                int i1 = System.Array.IndexOf(s1.Ids, form.Id), i2 = System.Array.IndexOf(s2.Ids, form.Id);
                Assert.Greater(s1.Curves[i1].Evaluate(0.8f), form.Default, list[1].fileName + ": s1 눈썹은 곤란(+)");
                Assert.Less(s2.Curves[i2].Evaluate(0.8f), form.Default, list[2].fileName + ": s2 눈썹은 화남(−)");
            }
        }

        [Test]
        public void SensitiveClips_DoNotLoop_ReturnToStart_AndHaveVisibleAmplitude()
        {
            var map = FullMap(); var byId = map.Roles.Values.ToDictionary(p => p.Id, p => p);
            var r = BuildAll();
            foreach (var (fileName, json) in r.SensitiveChest.Concat(r.SensitiveLower))
            {
                var clip = MotionClipData.FromMotion3Json(json, fileName);
                Assert.NotNull(clip, fileName);
                Assert.IsFalse(clip.Loop, fileName);
                float best = 0f;
                for (int c = 0; c < clip.CurveCount; c++)
                {
                    var p = byId[clip.Ids[c]];
                    Assert.AreEqual(p.Default, clip.Curves[c].Evaluate(clip.Length), 1e-3f, fileName + "/" + clip.Ids[c] + ": 끝에서 기본값으로 안 돌아온다");
                    float half = Mathf.Max(p.Max - p.Default, p.Default - p.Min);
                    for (int i = 0; i <= 60; i++)
                        best = Mathf.Max(best, Mathf.Abs(clip.Curves[c].Evaluate(clip.Length * i / 60f) - p.Default) / half);
                }
                Assert.GreaterOrEqual(best, 0.3f, fileName + ": 진폭이 너무 작다(계약 하한 0.3)");
            }
        }

        [Test]
        public void SensitiveClips_SurviveWithoutHeadX()
        {
            // 머리 X 역할이 없는 모델(도리도리 불가)에서도 몸·얼굴 채널로 6클립이 생성된다.
            var set = Live2DParamResolverTests.StandardSet().Where(p => p.Id != "ParamAngleX").ToList();
            var map = Live2DParamResolver.Resolve(set, new string[0], Live2DParamResolverTests.LookOwned);
            var r = Live2DMotionCatalog.Build(map, EmotionSlots.All, needIdle: false, needTouch: false, needReact: false);
            Assert.AreEqual(3, r.SensitiveChest.Count); Assert.AreEqual(3, r.SensitiveLower.Count);
        }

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
            var smileD = map.Roles[Live2DRole.EyeSmileL];
            int smile = System.Array.IndexOf(pat.Ids, smileD.Id);
            Assert.Greater(pat.Curves[smile].Evaluate(1.2f), smileD.Default + 0.5f * (smileD.Max - smileD.Default), "쓰다듬 중 눈웃음 유지");
        }

        [Test]
        public void EveryGeneratedTouchClip_IsAssignedToAPart()
        {
            // 배정표(Live2DAutoSet.TouchPartOf)와 카탈로그 파일명이 어긋나면 새 클립이 머리/몸 어디에도 못 간다 — 드리프트 가드.
            var r = BuildAll();
            foreach (var (fileName, _) in r.Touch) Assert.AreNotEqual(Live2DAutoSet.TouchPart.None, Live2DAutoSet.TouchPartOf(fileName), fileName + " 배정표 누락");
            foreach (var (fileName, _) in r.HeadTouch) Assert.AreEqual(Live2DAutoSet.TouchPart.Head, Live2DAutoSet.TouchPartOf(fileName), fileName);
        }

    }
}
