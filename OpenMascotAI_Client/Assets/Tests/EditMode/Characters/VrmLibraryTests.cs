using System.IO;
using System.Linq;
using NUnit.Framework;

namespace OpenMascotAI.Characters.Tests
{
    public class VrmLibraryTests
    {
        string _root, _runtime, _pack, _src;
        CharacterLibrary _lib;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "lucia-vrmlib-" + System.Guid.NewGuid().ToString("N"));
            _runtime = Path.Combine(_root, "Characters"); _pack = Path.Combine(_root, "CharacterPacks"); _src = Path.Combine(_root, "src");
            Directory.CreateDirectory(_runtime); Directory.CreateDirectory(_pack); Directory.CreateDirectory(_src);
            _lib = new CharacterLibrary(_runtime, _pack);
        }

        [TearDown]
        public void TearDown() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        static readonly string MinimalVrm0Json = "{\"asset\":{\"version\":\"2.0\"},\"extensions\":{\"VRM\":{\"meta\":{\"title\":\"Doll\"},\"blendShapeMaster\":{\"blendShapeGroups\":[{\"name\":\"Joy\",\"presetName\":\"joy\"}]}}}}";
        static void WriteVrm(string path) => File.WriteAllBytes(path, GlbBuilder.FromJson(MinimalVrm0Json));

        [Test]
        public void Scan_FolderWithVrm_IsVrmCharacter_AutoMapped()
        {
            var dir = Path.Combine(_runtime, "Doll"); Directory.CreateDirectory(dir);
            WriteVrm(Path.Combine(dir, "doll.vrm"));
            File.WriteAllText(Path.Combine(dir, "idle.vrma"), "x");
            var e = _lib.Get("Doll");
            Assert.IsNotNull(e);
            Assert.AreEqual(CharacterKind.Vrm, e.Manifest.Kind);
            Assert.AreEqual("doll.vrm", e.Manifest.vrm);
            Assert.AreEqual("happy", e.Manifest.ExpressionFor(EmotionSlots.Happy));
            CollectionAssert.AreEqual(new[] { "idle.vrma" }, e.Manifest.idleMotions);
            Assert.IsTrue(File.Exists(Path.Combine(dir, CharacterManifest.FileName)));
        }

        [Test]
        public void Scan_FolderWithBothModel3AndVrm_IsRejected()
        {
            var dir = Path.Combine(_runtime, "Both"); Directory.CreateDirectory(dir);
            WriteVrm(Path.Combine(dir, "a.vrm"));
            File.WriteAllText(Path.Combine(dir, "b.model3.json"), "{}");
            Assert.IsNull(_lib.Get("Both"));
            Assert.IsFalse(_lib.Scan().Any(x => x.Id == "Both"));
        }

        [Test]
        public void ValidateImport_Vrm_PlansVrmPlusVrmaOnly_IdFromFileStem()
        {
            var vrm = Path.Combine(_src, "My Doll.vrm"); WriteVrm(vrm);
            File.WriteAllText(Path.Combine(_src, "wave.vrma"), "x");
            File.WriteAllText(Path.Combine(_src, "note.txt"), "x");
            Assert.IsTrue(_lib.ValidateImport(vrm, out var plan, out var err), err);
            Assert.AreEqual(CharacterKind.Vrm, plan.Kind);
            Assert.AreEqual("My Doll", plan.Id);
            Assert.AreEqual(Path.Combine(_runtime, "My Doll"), plan.DestinationDir);
            CollectionAssert.AreEquivalent(new[] { "My Doll.vrm", "wave.vrma" }, plan.Files);
        }

        [Test]
        public void ValidateImport_Vrm_RejectsNonVrmContainer()
        {
            var bad = Path.Combine(_src, "bad.vrm"); File.WriteAllBytes(bad, new byte[] { 1, 2, 3, 4 });
            Assert.IsFalse(_lib.ValidateImport(bad, out _, out var err));
            StringAssert.Contains("VRM", err);
        }

        [Test]
        public void Import_Vrm_CopiesOnlyPlannedFiles_AndLoads()
        {
            var vrm = Path.Combine(_src, "Doll.vrm"); WriteVrm(vrm);
            File.WriteAllText(Path.Combine(_src, "wave.vrma"), "x");
            File.WriteAllText(Path.Combine(_src, "note.txt"), "x");
            var r = _lib.Import(vrm);
            Assert.IsTrue(r.Success, r.Error);
            var dst = Path.Combine(_runtime, "Doll");
            Assert.IsTrue(File.Exists(Path.Combine(dst, "Doll.vrm")));
            Assert.IsTrue(File.Exists(Path.Combine(dst, "wave.vrma")));
            Assert.IsFalse(File.Exists(Path.Combine(dst, "note.txt")));
            Assert.AreEqual(CharacterKind.Vrm, r.Entry.Manifest.Kind);
            Assert.AreEqual("Doll", r.Entry.Manifest.displayName);
        }

        [Test]
        public void Import_Vrm_KeepsOriginalTextureQuality()
        {
            // 가져오기 기본 Down4096(G3)은 Live2D 텍스처 전용 — VRM은 텍스처 품질 옵션 대상이 아니라 Original 고정.
            var vrm = Path.Combine(_src, "Doll.vrm"); WriteVrm(vrm);
            var r = _lib.Import(vrm);
            Assert.IsTrue(r.Success, r.Error);
            Assert.AreEqual(TextureQuality.Original, r.Entry.Manifest.TextureQuality);
        }

        [Test]
        public void ValidateImport_Live2D_StillWorks_KindLive2D()
        {
            // 기존 Live2D 경로 회귀 — model3 자기완결 검사까지는 CharacterLibraryTests가 덮는다. 여기선 Kind만.
            var dir = Path.Combine(_src, "L"); Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "l.model3.json"), "{\"FileReferences\":{\"Moc\":\"l.moc3\",\"Textures\":[]}}");
            File.WriteAllText(Path.Combine(dir, "l.moc3"), "x");
            Assert.IsTrue(_lib.ValidateImport(Path.Combine(dir, "l.model3.json"), out var plan, out var err), err);
            Assert.AreEqual(CharacterKind.Live2D, plan.Kind);
        }
    }
}
