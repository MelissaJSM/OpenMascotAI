using System.IO;
using System.Linq;
using NUnit.Framework;
using OpenMascotAI.Characters.Motion;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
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
            var oldClip = oldList.CubismExpressionObjects[0];
            _c.Manifest.SetExpression(EmotionSlots.Sad, "");                       // 슬픔 비움
            _c.Manifest.SetExpression(EmotionSlots.Happy, "talk.exp3.json");      // 다른 파일로
            CharacterLoader.RebuildExpressions(_c);
            Assert.AreEqual(3, _c.ExpressionList.CubismExpressionObjects.Length);
            Assert.IsFalse(_c.SlotToIndex.ContainsKey(EmotionSlots.Sad));
            Assert.AreEqual(0, _c.SlotToIndex[EmotionSlots.Happy]);
            Assert.AreSame(_c.ExpressionList, _c.Expression.ExpressionsList);
            Assert.AreEqual(-1, _c.Expression.CurrentExpressionIndex);
            Assert.IsTrue(oldList == null);   // 파괴됨(Unity null)
            Assert.IsTrue(oldClip == null);   // 개별 표정 데이터도 파괴됨(Unity null)
        }

        [Test]
        public void RebuildMotions_ReflectsManifest()
        {
            _c.Driver.Player.Play(_c.Motions["motion1.motion3.json"], MotionPriority.Force, false, 1f, 0f);
            _c.Manifest.idleMotions = new[] { "돌아가기.motion3.json" };
            _c.Manifest.touchMotions = new string[0];
            CharacterLoader.RebuildMotions(_c);
            Assert.AreEqual(1, _c.Motions.Count);
            Assert.IsTrue(_c.Motions.ContainsKey("돌아가기.motion3.json"));
            Assert.AreEqual(0, _c.Driver.Player.Queue.Count);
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

        /// <summary>
        /// 재빌드는 로드 진단(텍스처·배선)을 건드리지 않고, 자기 진단은 매번 갈아 끼운다 —
        /// 예전엔 재빌드마다 c.Diagnostics에 같은 줄이 쌓여 매핑 창 진단이 불어났다.
        /// </summary>
        [Test]
        public void Rebuild_KeepsLoadDiagnostics_AndReplacesRebuildDiagnostics()
        {
            int loadCount = _c.Diagnostics.Count;
            Assert.AreEqual(0, _c.RebuildDiagnostics.Count, "로드 직후엔 재빌드 진단이 없다");

            _c.Manifest.SetExpression(EmotionSlots.Happy, "nope.exp3.json");   // 없는 파일
            CharacterLoader.RebuildExpressions(_c);
            CharacterLoader.RebuildExpressions(_c);

            Assert.AreEqual(loadCount, _c.Diagnostics.Count, "재빌드가 로드 진단을 건드리면 안 된다");
            Assert.AreEqual(1, _c.RebuildDiagnostics.Count(d => d.Contains("nope")), "재빌드 진단은 누적되지 않고 갈린다");

            _c.Manifest.idleMotions = new[] { "없는모션.motion3.json" };
            _c.Manifest.touchMotions = new string[0];
            CharacterLoader.RebuildMotions(_c);
            CharacterLoader.RebuildMotions(_c);

            Assert.AreEqual(loadCount, _c.Diagnostics.Count);
            Assert.AreEqual(1, _c.RebuildDiagnostics.Count(d => d.Contains("없는모션")));
            Assert.AreEqual(0, _c.RebuildDiagnostics.Count(d => d.Contains("nope")), "직전 재빌드 진단은 남지 않는다");
        }

        /// <summary>
        /// 자동 매핑(OnAutoMap)은 RebuildExpressions 다음에 RebuildMotions(clearDiagnostics:false)를 부른다 —
        /// 기본값(true)이면 표정 재빌드 진단이 모션 재빌드에 지워져 매핑 창에 표정 결함이 안 보이게 된다.
        /// </summary>
        [Test]
        public void RebuildMotions_ClearDiagnosticsFalse_PreservesExpressionDiagnostics()
        {
            _c.Manifest.SetExpression(EmotionSlots.Happy, "없는표정.exp3.json");   // 없는 파일 → 표정 진단 1줄
            CharacterLoader.RebuildExpressions(_c);
            Assert.AreEqual(1, _c.RebuildDiagnostics.Count(d => d.Contains("표정")));

            _c.Manifest.idleMotions = new[] { "없는모션.motion3.json" };           // 없는 파일 → 모션 진단 1줄
            _c.Manifest.touchMotions = new string[0];
            CharacterLoader.RebuildMotions(_c, clearDiagnostics: false);

            Assert.AreEqual(1, _c.RebuildDiagnostics.Count(d => d.Contains("표정")), "clearDiagnostics:false면 직전 표정 진단이 남아야 한다");
            Assert.AreEqual(1, _c.RebuildDiagnostics.Count(d => d.Contains("모션")));

            CharacterLoader.RebuildMotions(_c);   // 기본 인자(true) — 이번엔 갈아 끼운다
            Assert.AreEqual(0, _c.RebuildDiagnostics.Count(d => d.Contains("표정")), "기본 인자는 여전히 진단을 지워야 한다");
            Assert.AreEqual(1, _c.RebuildDiagnostics.Count(d => d.Contains("모션")));
        }

        /// <summary>
        /// 손상된 exp3 하나가 표정 전체(로드 시엔 캐릭터 전체)를 무너뜨리면 안 된다 — JsonUtility는 손상 JSON에
        /// null이 아니라 예외를 던지므로 파일 단위 격리가 없으면 나머지 슬롯까지 사라진다.
        /// </summary>
        [Test]
        public void RebuildExpressions_CorruptExp3_IsolatedToItsSlot_WithDiagnostic()
        {
            File.WriteAllText(Path.Combine(_c.Entry.Dir, "broken.exp3.json"), "{ not json");
            _c.Manifest.SetExpression(EmotionSlots.Happy, "broken.exp3.json");
            CharacterLoader.RebuildExpressions(_c);

            Assert.IsFalse(_c.SlotToIndex.ContainsKey(EmotionSlots.Happy));
            Assert.IsTrue(_c.SlotToIndex.ContainsKey(EmotionSlots.Sad), "다른 슬롯은 살아 있어야 한다");
            Assert.AreEqual(3, _c.ExpressionList.CubismExpressionObjects.Length);
            Assert.AreEqual(1, _c.RebuildDiagnostics.Count(d => d.Contains("표정 파싱 실패") && d.Contains("broken")));
        }
    }
}
