using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

namespace OpenMascotAI.Characters.Tests
{
    public class CharacterManifestTests
    {
        [Test]
        public void Defaults_HaveFourSlots_AndNoOptionalOverrides()
        {
            var m = new CharacterManifest();
            Assert.AreEqual(CharacterManifest.CurrentSchemaVersion, m.schemaVersion);
            Assert.AreEqual(4, m.expressions.Length);
            CollectionAssert.AreEqual(EmotionSlots.All, System.Array.ConvertAll(m.expressions, e => e.slot));
            Assert.IsFalse(m.hasLookParameters);
            Assert.IsFalse(m.hasMouthParameters);
            Assert.IsFalse(m.hasHarmonicParameters);
            Assert.AreEqual(TextureQuality.Original, m.TextureQuality);
        }

        [Test]
        public void Json_RoundTrips()
        {
            var m = new CharacterManifest { displayName = "A", model3 = "a.model3.json" };
            m.SetExpression(EmotionSlots.Happy, "h.exp3.json");
            m.idleMotions = new[] { "i.motion3.json" };
            m.reactMotions = new[] { "r.motion3.json" };
            m.partGroups = new[] { new PartGroup { name = "Head", drawableIdPrefixes = new[] { "ArtMesh1" }, motions = new[] { "t.motion3.json" } } };
            m.hasLookParameters = true;
            m.lookParameters = new[] { new LookParameterSpec { id = "ParamAngleX", axis = "X", factor = 30f } };
            m.hasMouthParameters = true;
            m.mouthParameters = new[] { "ParamMouthOpenY" };
            m.hasHarmonicParameters = true;
            m.harmonicParameters = new string[0];
            var back = CharacterManifest.FromJson(m.ToJson());
            Assert.AreEqual("A", back.displayName);
            Assert.AreEqual("h.exp3.json", back.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("", back.ExpressionFor(EmotionSlots.Sad));
            CollectionAssert.AreEqual(new[] { "r.motion3.json" }, back.reactMotions);
            Assert.AreEqual("Head", back.partGroups[0].name);
            Assert.IsTrue(back.hasLookParameters);
            Assert.AreEqual(1, back.lookParameters.Length);
            Assert.AreEqual("ParamAngleX", back.lookParameters[0].id);
            Assert.IsTrue(back.hasMouthParameters);
            CollectionAssert.AreEqual(new[] { "ParamMouthOpenY" }, back.mouthParameters);
            Assert.IsTrue(back.hasHarmonicParameters);
            Assert.AreEqual(0, back.harmonicParameters.Length);
        }

        [Test]
        public void TextureQuality_ParsesUnknownAsOriginal()
        {
            var m = new CharacterManifest { textureQuality = "Down2048" };
            Assert.AreEqual(TextureQuality.Down2048, m.TextureQuality);
            m.textureQuality = "garbage";
            Assert.AreEqual(TextureQuality.Original, m.TextureQuality);
            m.textureQuality = "7"; // 정의되지 않은 숫자값 — Enum.TryParse는 통과시키지만 IsDefined가 걸러야 함
            Assert.AreEqual(TextureQuality.Original, m.TextureQuality);
        }

        [Test]
        public void TextureQuality_MissingField_ReadsAsOriginal()
        {
            // 결정 G3(P23): 새로 가져오는 캐릭터만 Down4096을 명시해 쓴다 — 필드가 없는 기존 매니페스트(손으로 쓴 것·옛 사본)는 원본 그대로.
            var m = CharacterManifest.FromJson("{\"schemaVersion\":3,\"displayName\":\"A\",\"model3\":\"a.model3.json\"}");
            Assert.AreEqual(TextureQuality.Original, m.TextureQuality);
            Assert.AreEqual(TextureQuality.Original, new CharacterManifest().TextureQuality, "기본 생성자도 원본(기존 해석 유지)");
        }

        [Test]
        public void ApplyImportDefaults_Live2DGetsDown4096_VrmStaysOriginal()
        {
            var live2d = new CharacterManifest { model3 = "a.model3.json" };
            live2d.ApplyImportDefaults();
            Assert.AreEqual(TextureQuality.Down4096, live2d.TextureQuality);
            StringAssert.Contains("\"textureQuality\":\"Down4096\"", live2d.ToJson().Replace(" ", ""),
                "명시해 저장한다 — 나중에 기본값이 바뀌어도 이미 가져온 캐릭터는 그대로");
            var vrm = new CharacterManifest { vrm = "a.vrm" };
            vrm.Kind = CharacterKind.Vrm;
            vrm.ApplyImportDefaults();
            Assert.AreEqual(TextureQuality.Original, vrm.TextureQuality, "VRM은 텍스처 품질 옵션 대상이 아니다(Original 고정)");
        }

        [Test]
        public void AllMotionFiles_UnionsIdleTouchAndGroups_Distinct()
        {
            var m = new CharacterManifest
            {
                idleMotions = new[] { "a.motion3.json", "b.motion3.json" },
                touchMotions = new[] { "b.motion3.json", "c.motion3.json" },
                partGroups = new[] { new PartGroup { motions = new[] { "c.motion3.json", "d.motion3.json" } } }
            };
            CollectionAssert.AreEquivalent(new[] { "a.motion3.json", "b.motion3.json", "c.motion3.json", "d.motion3.json" }, m.AllMotionFiles());
        }

        [Test]
        public void AllMotionFiles_IncludesReactMotions()
        {
            // 2026-08-29 — 반응 모션도 로드 목록(CharacterLoader.BuildMotions)에 들어가야 EmotialController가 재생할 수 있다.
            var m = new CharacterManifest
            {
                idleMotions = new[] { "a.motion3.json" },
                reactMotions = new[] { "a.motion3.json", "react_happy.motion3.json" },
            };
            CollectionAssert.AreEquivalent(new[] { "a.motion3.json", "react_happy.motion3.json" }, m.AllMotionFiles());
        }

        [Test]
        public void Validate_RemovesMissingReferences_ButKeepsGoing()
        {
            var m = new CharacterManifest { model3 = "m.model3.json" };
            m.SetExpression(EmotionSlots.Happy, "gone.exp3.json");
            m.SetExpression(EmotionSlots.Sad, "ok.exp3.json");
            m.idleMotions = new[] { "ok.motion3.json", "gone.motion3.json" };
            m.reactMotions = new[] { "ok.motion3.json", "gone_react.motion3.json" };
            m.partGroups = new[] { new PartGroup { name = "g", motions = new[] { "gone.motion3.json" } } };
            var exists = new HashSet<string> { "m.model3.json", "ok.exp3.json", "ok.motion3.json" };
            var r = m.Validate(f => exists.Contains(f));
            Assert.IsFalse(r.Fatal);
            Assert.AreEqual("", m.ExpressionFor(EmotionSlots.Happy));
            Assert.AreEqual("ok.exp3.json", m.ExpressionFor(EmotionSlots.Sad));
            CollectionAssert.AreEqual(new[] { "ok.motion3.json" }, m.idleMotions);
            CollectionAssert.AreEqual(new[] { "ok.motion3.json" }, m.reactMotions);
            Assert.AreEqual(0, m.partGroups[0].motions.Length);
            Assert.AreEqual(4, r.Warnings.Count);
        }

        [Test]
        public void Validate_FatalWhenModel3Missing()
        {
            var m = new CharacterManifest { model3 = "m.model3.json" };
            var r = m.Validate(f => false);
            Assert.IsTrue(r.Fatal);
        }

        [Test]
        public void SaveAndTryLoad_UsesFixedFileName()
        {
            var dir = Path.Combine(Path.GetTempPath(), "lucia-manifest-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                Assert.IsTrue(new CharacterManifest { displayName = "X" }.Save(dir));
                Assert.IsTrue(File.Exists(Path.Combine(dir, CharacterManifest.FileName)));
                Assert.IsTrue(CharacterManifest.TryLoad(dir, out var m, out var err), err);
                Assert.AreEqual("X", m.displayName);
                File.WriteAllText(Path.Combine(dir, CharacterManifest.FileName), "{ not json");
                Assert.IsFalse(CharacterManifest.TryLoad(dir, out _, out err));
                Assert.IsNotEmpty(err);
            }
            finally { Directory.Delete(dir, true); }
        }

        [Test]
        public void FromJson_InfersHasLookParameters_WhenKeyPresentWithoutFlag()
        {
            var m = CharacterManifest.FromJson("{\"lookParameters\":[{\"id\":\"ParamAngleX\",\"axis\":\"X\",\"factor\":30}]}");
            Assert.IsTrue(m.hasLookParameters);
            Assert.AreEqual(1, m.lookParameters.Length);
        }

        [Test]
        public void FromJson_ExplicitFalseFlag_WithEmptyArray_StaysFalse()
        {
            // 자동 매핑 산출물(JsonUtility 저장): has*=false + 빈 배열 → 자동 배선 유지(추론으로 뒤집히면 안 됨)
            var m = CharacterManifest.FromJson("{\"hasLookParameters\":false,\"lookParameters\":[],\"hasMouthParameters\":false,\"mouthParameters\":[],\"hasHarmonicParameters\":false,\"harmonicParameters\":[]}");
            Assert.IsFalse(m.hasLookParameters);
            Assert.IsFalse(m.hasMouthParameters);
            Assert.IsFalse(m.hasHarmonicParameters);
            // 저장→로드 왕복도 동일해야 한다
            var back = CharacterManifest.FromJson(new CharacterManifest().ToJson());
            Assert.IsFalse(back.hasLookParameters);
            Assert.IsFalse(back.hasHarmonicParameters);
        }

        [Test]
        public void FromJson_ExplicitTrueFlag_WithEmptyArray_MeansExplicitNone()
        {
            var m = CharacterManifest.FromJson("{\"hasHarmonicParameters\":true,\"harmonicParameters\":[]}");
            Assert.IsTrue(m.hasHarmonicParameters);
            Assert.AreEqual(0, m.harmonicParameters.Length);
        }

        [Test]
        public void FromJson_EmptyJson_AllHasFlagsFalse()
        {
            var m = CharacterManifest.FromJson("{}");
            Assert.IsFalse(m.hasLookParameters);
            Assert.IsFalse(m.hasMouthParameters);
            Assert.IsFalse(m.hasHarmonicParameters);
        }

        [Test]
        public void TryLoad_GarbageFile_ReportsCorruptStatus()
        {
            var dir = Path.Combine(Path.GetTempPath(), "lucia-manifest-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                File.WriteAllText(Path.Combine(dir, CharacterManifest.FileName), "{ not json");
                var ok = CharacterManifest.TryLoad(dir, out _, out var err, out var status);
                Assert.IsFalse(ok);
                Assert.AreEqual(ManifestLoadStatus.Corrupt, status);
                Assert.IsNotEmpty(err);
            }
            finally { Directory.Delete(dir, true); }
        }

        [Test]
        public void TryLoad_NonexistentDirectory_ReportsMissingStatus_AndReturnsFalse()
        {
            var dir = Path.Combine(Path.GetTempPath(), "lucia-manifest-nonexistent-" + System.Guid.NewGuid().ToString("N"));
            var ok = CharacterManifest.TryLoad(dir, out var m, out var err, out var status);
            Assert.IsFalse(ok);
            Assert.AreEqual(ManifestLoadStatus.Missing, status);
            Assert.IsNull(m);
            Assert.IsNotEmpty(err);

            // 3-인자(bool) 오버로드도 동일하게 false를 돌려줘야 한다.
            Assert.IsFalse(CharacterManifest.TryLoad(dir, out _, out _));
        }

        [Test]
        public void BundledLuciaManifest_Parses()
        {
            LuciaPack.RequireOrIgnore();
            Assert.IsTrue(CharacterManifest.TryLoad(LuciaPack.Dir, out var m, out var err), err);
            Assert.AreEqual("멜리사3.model3.json", m.model3);
            Assert.AreEqual(4, m.expressions.Length);
            Assert.IsTrue(m.hasLookParameters);
            Assert.AreEqual(10, m.lookParameters.Length);
            Assert.IsTrue(m.hasHarmonicParameters);
            Assert.AreEqual(0, m.harmonicParameters.Length);
        }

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
        public void SetEmotionImage_UnknownSlot_IsIgnored_KeepsFiveSlots()
        {
            var m = new CharacterManifest();
            m.SetEmotionImage("Bogus", "x.png");
            Assert.AreEqual(5, m.emotionImages.Length);
            Assert.AreEqual("", m.EmotionImageFor("Bogus"));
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

        [Test]
        public void EmotionImages_CopyIntoFreshManifest_PreservesAllSlots()
        {
            // 매핑 창 [자동 매핑]이 새 매니페스트로 갈아 끼울 때 감정 이미지 매핑을 옮겨 담는 계약(CharacterMappingController.OnAutoMap).
            var old = new CharacterManifest { model3 = "a.model3.json" };
            old.SetEmotionImage(EmotionImageSlots.Happy, "emotion/Happy.png");
            old.SetEmotionImage(EmotionImageSlots.Loading, "emotion/Loading.jpg");
            var fresh = new CharacterManifest { model3 = "a.model3.json" };
            foreach (var slot in EmotionImageSlots.All) fresh.SetEmotionImage(slot, old.EmotionImageFor(slot));
            CollectionAssert.AreEqual(
                System.Array.ConvertAll(old.emotionImages, e => e.file),
                System.Array.ConvertAll(fresh.emotionImages, e => e.file));
        }

        [Test]
        public void Save_RetriesThroughTransientLock()
        {
            // 2026-08-29 제보: 매핑 창에서 정책을 연달아 바꾸다 저장 1회가 백신/인덱서류의 일시 잠금에 튕겼다.
            // 읽기(ReadAllTextWithRetry)와 같은 재시도 정책이 쓰기에도 있어야 한다 — 15ms 잠금은 재시도 예산(3회·20ms) 안.
            var dir = Path.Combine(Path.GetTempPath(), "oma_save_retry_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var m = new CharacterManifest();
                Assert.IsTrue(m.Save(dir), "최초 저장");
                var path = Path.Combine(dir, CharacterManifest.FileName);
                var gate = new System.Threading.ManualResetEventSlim(false);
                var locker = new System.Threading.Thread(() =>
                {
                    using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    { gate.Set(); System.Threading.Thread.Sleep(15); }
                });
                locker.Start(); gate.Wait();
                Assert.IsTrue(m.Save(dir), "일시 잠금은 재시도로 넘겨야 한다");
                locker.Join();
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        [Test]
        public void Schema3_BuiltinDisabled_RoundTrips_AndNormalizes()
        {
            var m = new CharacterManifest { type = "Vrm", vrm = "a.vrm" };
            m.builtinDisabled = new[] { "touch\\chest\\s1_shrink_back.vrma", "idle/happy/sway.vrma", "", null };
            var back = CharacterManifest.FromJson(m.ToJson());
            Assert.AreEqual(CharacterManifest.CurrentSchemaVersion, back.schemaVersion);
            Assert.AreEqual(3, CharacterManifest.CurrentSchemaVersion);
            CollectionAssert.AreEqual(new[] { "touch/chest/s1_shrink_back.vrma", "idle/happy/sway.vrma" }, back.builtinDisabled);   // 정규화·빈 값 제거
            Assert.IsFalse(back.NeedsChecklistMigration);
        }

        [Test]
        public void NeedsChecklistMigration_WhenSchemaBelow3_OrKeyMissing()
        {
            var v2 = CharacterManifest.FromJson("{\"schemaVersion\":2,\"type\":\"Live2D\",\"model3\":\"a.model3.json\",\"motionSource\":\"author\"}");
            Assert.IsTrue(v2.NeedsChecklistMigration);
            var noKey = CharacterManifest.FromJson("{\"type\":\"Live2D\",\"model3\":\"a.model3.json\"}");   // 손으로 쓴 매니페스트
            Assert.AreEqual(1, noKey.schemaVersion);
            Assert.IsTrue(noKey.NeedsChecklistMigration);
            Assert.IsFalse(new CharacterManifest().NeedsChecklistMigration, "새 매니페스트(자동 매핑 결과)는 변환 대상이 아니다");
        }

        [Test]
        public void Manifest_MotionSource_RoundTripsAndDefaultsToAuthor()
        {
            var m = CharacterManifest.FromJson("{\"schemaVersion\":2}");
            Assert.AreEqual(MotionSourcePolicy.Author, m.MotionSource, "미지정 = Author(기존 캐릭터 호환)");
            m.MotionSource = MotionSourcePolicy.Builtin;
            var again = CharacterManifest.FromJson(UnityEngine.JsonUtility.ToJson(m));
            Assert.AreEqual(MotionSourcePolicy.Builtin, again.MotionSource);
            m.MotionSource = MotionSourcePolicy.Mixed;
            Assert.AreEqual(MotionSourcePolicy.Mixed, CharacterManifest.FromJson(UnityEngine.JsonUtility.ToJson(m)).MotionSource);
            // 알 수 없는 값은 Author로 보정
            var junk = CharacterManifest.FromJson("{\"schemaVersion\":2,\"motionSource\":\"banana\"}");
            Assert.AreEqual(MotionSourcePolicy.Author, junk.MotionSource);
        }
    }
}
