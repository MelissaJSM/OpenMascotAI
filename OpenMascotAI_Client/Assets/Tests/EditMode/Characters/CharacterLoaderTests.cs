using System.IO;
using System.Linq;
using Live2D.Cubism.Core;
using Live2D.Cubism.Framework;
using Live2D.Cubism.Framework.HarmonicMotion;
using Live2D.Cubism.Framework.LookAt;
using Live2D.Cubism.Framework.MotionFade;
using Live2D.Cubism.Framework.MouthMovement;
using Live2D.Cubism.Framework.Raycasting;
using Live2D.Cubism.Rendering;
using NUnit.Framework;
using OpenMascotAI.Characters.Motion;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    public class CharacterLoaderTests
    {
        string _runtime; GameObject _parent; GameObject _lookCenter; LoadedCharacter _loaded;

        [SetUp]
        public void SetUp()
        {
            LuciaPack.RequireOrIgnore();
            _runtime = Path.Combine(Path.GetTempPath(), "lucia-loader-" + System.Guid.NewGuid().ToString("N"));
            _parent = new GameObject("Live2D Character");
            // 구 씬의 Main Camera 대역 — localPosition (0,0,-2000): z만 있고 어떤 시선 축도 z를 쓰지 않는다.
            _lookCenter = new GameObject("LookCenter");
            _lookCenter.transform.localPosition = new Vector3(0f, 0f, -2000f);
        }

        [TearDown]
        public void TearDown()
        {
            _loaded?.Dispose();
            if (_parent != null) Object.DestroyImmediate(_parent);
            if (_lookCenter != null) Object.DestroyImmediate(_lookCenter);
            if (Directory.Exists(_runtime)) Directory.Delete(_runtime, true);
        }

        LoadedCharacter LoadLucia()
        {
            var lib = new CharacterLibrary(_runtime, LuciaPack.PackRoot);
            Assert.IsTrue(lib.EnsureDefault(out var err), err);
            var entry = lib.Get(CharacterPaths.DefaultId);
            var ctx = new LoaderContext { Parent = _parent.transform, AudioInput = null, LookTarget = null, LookCenter = _lookCenter.transform, SortingOrder = 22 };
            Assert.IsTrue(CharacterLoader.TryLoadSync(entry, ctx, out _loaded, out var loadErr), loadErr);
            return _loaded;
        }

        [Test]
        public void Lucia_LoadsWithSceneEquivalentWiring()
        {
            var c = LoadLucia();
            var root = c.Root;
            Assert.AreEqual(_parent.transform, root.transform.parent);
            Assert.AreEqual(CharacterPaths.DefaultId, root.name);
            Assert.IsNotNull(c.Model);
            Assert.Greater(c.Model.Drawables.Length, 100);
            // 렌더 설정(씬 실측)
            var render = root.GetComponent<CubismRenderController>();
            Assert.AreEqual(CubismSortingMode.BackToFrontOrder, render.SortingMode);
            Assert.AreEqual(22, render.SortingOrder);
            // Playables 경로 제거
            Assert.IsNull(root.GetComponent<CubismFadeController>());
            Assert.IsNull(root.GetComponent<Animator>());
            Assert.IsNotNull(root.GetComponent<CubismUpdateController>());
            Assert.IsNotNull(root.GetComponent<CubismParameterStore>());
            // CubismModel이 ParameterStore를 실제로 잡았는가 — Revive()가 ToModel 도중 한 번만 돌아
            // 컴포넌트가 붙기 전에 캐시를 만드는 SDK 함정. null이면 기준선 복원이 아예 없다.
            var storeField = typeof(CubismModel).GetField("_parameterStore", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(storeField, "SDK 필드명 변경?");
            Assert.IsNotNull(storeField.GetValue(c.Model), "CubismModel이 ParameterStore를 잡지 못함 → 기준선 복원 없음(눈 감김/포화 원인)");
            // 드라이버
            Assert.IsNotNull(c.Driver); Assert.IsTrue(c.Driver.IsBound); Assert.IsTrue(c.Driver.HasUpdateController);
            // 레이캐스트: 전 드로어블
            Assert.IsNotNull(root.GetComponent<CubismRaycaster>());
            Assert.AreEqual(c.Model.Drawables.Length, root.GetComponentsInChildren<CubismRaycastable>().Length);
            // 표정 4(슬롯 순서) + 인덱스 매핑
            Assert.AreEqual(4, c.ExpressionList.CubismExpressionObjects.Length);
            Assert.AreEqual(0, c.SlotToIndex[EmotionSlots.Happy]);
            Assert.AreEqual(3, c.SlotToIndex[EmotionSlots.Loading]);
            Assert.AreSame(c.ExpressionList, c.Expression.ExpressionsList);
            Assert.IsTrue(c.Expression.UseLegacyBlendCalculation);   // 씬 오버라이드와 동일
            // 모션 7종(idle 1/2/3/7 ∪ touch 1/4/5/6)
            Assert.AreEqual(7, c.Motions.Count);
            Assert.IsTrue(c.Motions.ContainsKey("motion1.motion3.json"));
            // 시선 10 / 입 1 / 호흡 0 (매니페스트 재정의)
            Assert.AreEqual(10, root.GetComponentsInChildren<CubismLookParameter>().Length);
            var look = root.GetComponent<CubismLookController>();
            Assert.AreEqual(0.15f, look.Damping, 1e-5f);
            // Center는 ctx가 준 트랜스폼(구 씬의 Main Camera 자리) — 모델 루트를 쓰면
            // SDK가 Center.localPosition(=캐릭터 배치 좌표)을 목표에서 빼 시선이 극단에 고정된다.
            Assert.AreEqual(_lookCenter.transform, look.Center);
            Assert.AreNotEqual(root.transform, look.Center);
            var mouthParams = root.GetComponentsInChildren<CubismMouthParameter>();
            Assert.AreEqual(1, mouthParams.Length);
            Assert.AreEqual("ParamMouthOpenY", mouthParams[0].name);
            Assert.IsNull(root.GetComponent<CubismAudioMouthInput>());   // ctx.AudioInput null → 미부착 + 진단
            Assert.AreEqual(0, root.GetComponentsInChildren<CubismHarmonicMotionParameter>().Length);
            // 블렌드 모드는 구 씬 실측값 — enum은 Override=0/Additive=1/Multiply=2.
            // 입이 Multiply면 기본값 0 모델에서 안 열리고, 호흡이 Additive면 절대값 누적으로 포화된다.
            Assert.AreEqual(CubismParameterBlendMode.Additive, root.GetComponent<CubismMouthController>().BlendMode);
            Assert.AreEqual(CubismParameterBlendMode.Override, root.GetComponent<CubismHarmonicMotionController>().BlendMode);
            // 시선은 Additive(2026-08-20): 0 중심 오프셋이라 모션 위에 얹힌다 — Override면 시선 ON에서 머리/몸 모션이 전부 덮인다.
            Assert.AreEqual(CubismParameterBlendMode.Additive, look.BlendMode);
            Assert.IsNotNull(root.GetComponent<CubismAutoEyeBlinkInput>());
            Assert.AreEqual(2, root.GetComponentsInChildren<CubismEyeBlinkParameter>().Length);
            // 크기 정규화(스펙 2026-08-17 §2): 기준값 = 멜리사3 실측 캔버스 높이(1.414465) 그대로 → BaseScale 1.
            // 구 씬(루트 스케일 1000·카메라 z=-2000)과 화면 픽셀 결과가 같도록 카메라가 z=-2로 함께 옮겨졌다.
            Assert.Greater(CharacterLoader.ReferenceCanvasHeightUnits, 0f);
            Assert.AreEqual(1.414465f, CharacterLoader.ReferenceCanvasHeightUnits, 1e-6f);
            Assert.AreEqual(1f, c.BaseScale, 1e-3f);
            Assert.AreEqual(1f, root.transform.localScale.x, 1e-3f);
            Assert.AreEqual(1f, root.transform.localScale.z, 1e-3f);
            Assert.AreEqual(Vector3.zero, c.PlacementOffsetLocal);   // Live2D: 루트≈중심, 배치 규칙 무변경
            var ci = c.Model.CanvasInformation;
            Assert.AreEqual(1.414465f, ci.CanvasHeight / ci.PixelsPerUnit, 1e-4f);   // 상수의 근거(멜리사3 캔버스 실측)
            // 진단: AudioInput 없음 경고 1건 이상, 치명 없음
            Assert.IsTrue(c.Diagnostics.Any(d => d == CharacterLoader.DiagNoAudioSource));
        }

        [Test]
        public void Lucia_AutoGenerate_ProducesWholeBasicSetOnRealModel()
        {
            // 실모델(멜리사3) 파라미터·범위·cdi3 이름으로 매핑 창 "자동 생성" 경로를 그대로 돌린다 —
            // "Sad가 등록되지 않는다" 신고의 재현 시도. 표정 4종이 전부 나와야 하고, 빠지면 진단 노트를 그대로 보여준다.
            var c = LoadLucia();
            var info = Model3Reader.FromFile(Path.Combine(c.Entry.Dir, c.Manifest.model3));
            var names = AutoGen.Live2DAutoSet.DisplayNamesFromJson(File.ReadAllText(Path.Combine(c.Entry.Dir, info.DisplayInfo)));
            var descs = c.Model.Parameters.Select(p => new AutoGen.Live2DParamDescriptor
            {
                Id = p.Id, Min = p.MinimumValue, Max = p.MaximumValue, Default = p.DefaultValue,
                DisplayName = names.TryGetValue(p.Id, out var n) ? n : "",
            }).ToList();
            var map = AutoGen.Live2DParamResolver.Resolve(descs, CharacterLoader.RuntimeOwnedParameterIds(c.Manifest, info), CharacterLoader.LookOwnedParameterIds(c.Manifest));
            var r = AutoGen.Live2DMotionCatalog.Build(map, EmotionSlots.All, needIdle: true, needTouch: true);
            var ranges = string.Join(", ", map.Roles.Select(kv => $"{kv.Key}={kv.Value.Id}[{kv.Value.Min}..{kv.Value.Max} d{kv.Value.Default}]"));
            var why = "notes: " + string.Join(" | ", r.Notes) + "\nroles: " + ranges;
            CollectionAssert.AreEquivalent(EmotionSlots.All, r.Expressions.Select(x => x.slot).ToList(), why);
            Assert.AreEqual(11, r.Idle.Count, why);   // 2026-08-29 2차: 감정별 대기 6종 추가(5 → 11)
            Assert.AreEqual(6, r.Touch.Count, why);   // 2026-08-29 2차: 터치 4종 추가(2 → 6)
        }

        [Test]
        public void Lucia_ModelUpdate_RestoresParameterBaseline()
        {
            var c = LoadLucia();
            var eye = c.Model.Parameters.FirstOrDefault(p => p.Id == "ParamEyeLOpen");
            Assert.IsNotNull(eye, "ParamEyeLOpen 없음 — 모델이 바뀌었나?");

            // 기준선 = 로드 시 ParameterStore가 저장해 둔 현재 값.
            float before = eye.Value;
            eye.Value = 0.25f;
            // ForceUpdateNow → OnModelUpdate → (WasJustEnabled) UpdateNow() → Update() → RestoreParameters().
            c.Model.ForceUpdateNow();
            Assert.AreEqual(before, eye.Value, 1e-4f,
                "OnModelUpdate가 기준선을 복원하지 않음 → Multiply/Additive 블렌드가 매 프레임 누적된다");
        }

        /// <summary>LoadAsync(blockingIo:false) 경로 — 코루틴을 EditMode에서 수동 MoveNext로 끝까지 돌린다(프리패치 대기 yield는 그냥 계속 돌림).
        /// 동기 경로(TryLoadSync)와 같은 결과(LoadedCharacter)가 나와야 한다 — 프리패치 윈도·IsPrefetchReady 대기 경로의 회귀 안전망.</summary>
        [Test]
        public void Lucia_LoadAsync_ManualMoveNext_LoadsLikeSync()
        {
            var lib = new CharacterLibrary(_runtime, LuciaPack.PackRoot);
            Assert.IsTrue(lib.EnsureDefault(out var err), err);
            var entry = lib.Get(CharacterPaths.DefaultId);
            var ctx = new LoaderContext { Parent = _parent.transform, AudioInput = null, LookTarget = null, LookCenter = _lookCenter.transform, SortingOrder = 22 };

            LoadedCharacter result = null; string loadErr = null; int calls = 0;
            var steps = CharacterLoader.LoadAsync(entry, ctx, (r, e) => { result = r; loadErr = e; calls++; });
            int guard = 0;
            while (steps.MoveNext()) { if (++guard > 2_000_000) Assert.Fail("LoadAsync 코루틴이 끝나지 않음"); }   // yield 값은 무시(null·커스텀 모두)

            Assert.That(calls, Is.EqualTo(1), "done 콜백은 정확히 1회");
            Assert.IsNotNull(result, loadErr);
            _loaded = result;
            Assert.AreEqual(_parent.transform, result.Root.transform.parent);
            Assert.AreEqual(CharacterPaths.DefaultId, result.Root.name);
            Assert.IsNotNull(result.Model);
            Assert.Greater(result.Model.Drawables.Length, 100);
            Assert.IsNotNull(result.Driver); Assert.IsTrue(result.Driver.IsBound);
            Assert.AreEqual(4, result.ExpressionList.CubismExpressionObjects.Length);
        }

        [Test]
        public void MissingMoc_FailsWithoutCreatingObjects()
        {
            var lib = new CharacterLibrary(_runtime, LuciaPack.PackRoot);
            lib.EnsureDefault(out _);
            File.Delete(Path.Combine(_runtime, "Lucia", "멜리사3.moc3"));
            var entry = lib.Get(CharacterPaths.DefaultId);
            var ok = CharacterLoader.TryLoadSync(entry, new LoaderContext { Parent = _parent.transform }, out _loaded, out var err);
            Assert.IsFalse(ok);
            StringAssert.Contains("moc3", err);
            Assert.AreEqual(0, _parent.transform.childCount);
        }

        [Test]
        public void CorruptMoc_FailsBeforeCreatingObjects()
        {
            var lib = new CharacterLibrary(_runtime, LuciaPack.PackRoot);
            lib.EnsureDefault(out _);
            var moc = Path.Combine(_runtime, "Lucia", "멜리사3.moc3");
            var original = File.ReadAllBytes(moc);
            var rng = new System.Random(1234);

            // (1) 헤더보다 짧은 쓰레기
            var junk = new byte[16];
            rng.NextBytes(junk);
            File.WriteAllBytes(moc, junk);
            var entry = lib.Get(CharacterPaths.DefaultId);
            var ok = CharacterLoader.TryLoadSync(entry, new LoaderContext { Parent = _parent.transform }, out _loaded, out var err);
            Assert.IsFalse(ok, "짧은 쓰레기 moc3가 통과했다");
            StringAssert.Contains("moc3", err);
            Assert.AreEqual(0, _parent.transform.childCount);

            // (2) 길이는 정상이고 헤더만 깨진 moc3 — SDK 정합성 검사(CubismMoc.HasMocConsistency)를 실제로 태운다
            var broken = (byte[])original.Clone();
            for (int i = 0; i < 32; i++) broken[i] = (byte)(original[i] ^ 0xFF);
            File.WriteAllBytes(moc, broken);
            entry = lib.Get(CharacterPaths.DefaultId);
            ok = CharacterLoader.TryLoadSync(entry, new LoaderContext { Parent = _parent.transform }, out _loaded, out var err2);
            Assert.IsFalse(ok, "헤더가 깨진 moc3가 통과했다");
            StringAssert.Contains("moc3", err2);
            Assert.AreEqual(0, _parent.transform.childCount);
        }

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
            var dir = lib.DirOf(CharacterPaths.DefaultId);   // = <_runtime>/Lucia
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
            // 4) 유효 이미지가 있는 상태에서 손상 파일로 교체 → false + 진단, 기존 스프라이트 유지(새 것 성공 후 교체)
            CharacterEmotionImageLoaderTests.WritePng(Path.Combine(dir, "emotion", "Idle.png"), 3, 5, new Color32(0, 0, 255, 255));
            c.Manifest.SetEmotionImage(EmotionImageSlots.Idle, "emotion/Idle.png");
            Assert.IsTrue(CharacterLoader.ReloadEmotionImage(c, EmotionImageSlots.Idle, out diag), diag);
            var kept = c.EmotionImages[EmotionImageSlots.Idle];
            Assert.AreEqual(3f, kept.rect.width);
            File.WriteAllBytes(Path.Combine(dir, "emotion", "Idle.png"), new byte[] { 1, 2, 3 });
            Assert.IsFalse(CharacterLoader.ReloadEmotionImage(c, EmotionImageSlots.Idle, out diag));
            StringAssert.Contains("디코드 실패", diag);
            Assert.IsTrue(kept != null, "실패 시 기존 스프라이트를 파괴하면 안 된다");
            Assert.AreSame(kept, c.EmotionImages[EmotionImageSlots.Idle]);
            Assert.AreEqual(3f, c.EmotionImages[EmotionImageSlots.Idle].rect.width);
            // 5) 폴더 밖 실존 파일(경로 탈출) → 거부 + 진단, 기존 스프라이트 유지(Validate를 거치지 않는 재로드 경로에서만 검증 가능)
            CharacterEmotionImageLoaderTests.WritePng(Path.Combine(_runtime, "outside.png"), 2, 2, new Color32(1, 1, 1, 255));
            c.Manifest.SetEmotionImage(EmotionImageSlots.Idle, "../outside.png");   // dir = <_runtime>/Lucia → 파일은 실존
            Assert.IsFalse(CharacterLoader.ReloadEmotionImage(c, EmotionImageSlots.Idle, out diag));
            StringAssert.Contains("캐릭터 폴더 밖", diag);
            Assert.IsTrue(kept != null);
            Assert.AreSame(kept, c.EmotionImages[EmotionImageSlots.Idle]);
            Assert.AreEqual(3f, c.EmotionImages[EmotionImageSlots.Idle].rect.width);
            // 빈 값으로 비움 → 항목 제거·파괴
            c.Manifest.SetEmotionImage(EmotionImageSlots.Idle, "");
            Assert.IsTrue(CharacterLoader.ReloadEmotionImage(c, EmotionImageSlots.Idle, out diag), diag);
            Assert.IsFalse(c.EmotionImages.ContainsKey(EmotionImageSlots.Idle));
            Assert.IsTrue(kept == null);
            // 6) 잘못된 슬롯/널
            Assert.IsFalse(CharacterLoader.ReloadEmotionImage(c, "Bogus", out _));
            Assert.IsFalse(CharacterLoader.ReloadEmotionImage(null, EmotionImageSlots.Idle, out _));
        }
    }
}
