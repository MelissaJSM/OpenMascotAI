using System.IO;
using System.Linq;
using NUnit.Framework;

namespace OpenMascotAI.Characters.Tests
{
    public class CharacterLibraryTests
    {
        /// <summary>동봉 기본 캐릭터 id(폴더 이름) — 기본값이 바뀌어도(2026-12-02 Lucia → hiyori) 이 시험들은 기본 캐릭터를 따라간다.</summary>
        const string D = CharacterPaths.DefaultId;
        string _root, _runtime, _packs, _external;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "lucia-lib-" + System.Guid.NewGuid().ToString("N"));
            _runtime = Path.Combine(_root, "Characters");
            _packs = Path.Combine(_root, "CharacterPacks");
            _external = Path.Combine(_root, "Downloads");
            Directory.CreateDirectory(_runtime); Directory.CreateDirectory(_packs); Directory.CreateDirectory(_external);
            // 동봉 기본 캐릭터(가짜: 파싱만 되면 된다)
            WriteFake(Path.Combine(_packs, D), "lucia");
            new CharacterManifest { displayName = "Lucia", model3 = "lucia.model3.json" }.Save(Path.Combine(_packs, D));
        }

        [TearDown]
        public void TearDown() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

        static void WriteFake(string dir, string stem)
        {
            Directory.CreateDirectory(Path.Combine(dir, "tex"));
            File.WriteAllText(Path.Combine(dir, stem + ".model3.json"),
                "{\"Version\":3,\"FileReferences\":{\"Moc\":\"" + stem + ".moc3\",\"Textures\":[\"tex/t.png\"],\"Motions\":{\"Idle\":[{\"File\":\"idle.motion3.json\"}]}},\"Groups\":[]}");
            File.WriteAllBytes(Path.Combine(dir, stem + ".moc3"), new byte[] { 1, 2, 3 });
            File.WriteAllBytes(Path.Combine(dir, "tex", "t.png"), new byte[] { 1 });
            File.WriteAllText(Path.Combine(dir, "idle.motion3.json"), "{}");
            File.WriteAllText(Path.Combine(dir, "happy.exp3.json"), "{}");
        }

        CharacterLibrary Lib() => new CharacterLibrary(_runtime, _packs);

        [Test]
        public void EnsureDefault_CopiesPack_OnceOnly()
        {
            var lib = Lib();
            Assert.IsTrue(lib.EnsureDefault(out var err), err);
            Assert.IsTrue(File.Exists(Path.Combine(_runtime, D, "lucia.model3.json")));
            File.WriteAllText(Path.Combine(_runtime, D, "marker.txt"), "x");
            Assert.IsTrue(lib.EnsureDefault(out err));
            Assert.IsTrue(File.Exists(Path.Combine(_runtime, D, "marker.txt")));   // 이미 있으면 건드리지 않음
        }

        [Test]
        public void RestoreDefault_OverwritesRuntimeCopy()
        {
            var lib = Lib(); lib.EnsureDefault(out _);
            File.WriteAllText(Path.Combine(_runtime, D, "marker.txt"), "x");
            Assert.IsTrue(lib.RestoreDefault(out var err), err);
            Assert.IsFalse(File.Exists(Path.Combine(_runtime, D, "marker.txt")));
            Assert.IsTrue(File.Exists(Path.Combine(_runtime, D, CharacterManifest.FileName)));
        }

        // 리뷰 결함: 삭제부터 하고 나서 원본이 없다고 실패하면 사용자의 런타임 사본만 날리고 복구 불가.
        // 원본 존재 확인이 삭제보다 먼저 와야 한다.
        [Test]
        public void RestoreDefault_ReturnsFalse_WhenPackMissing_AndKeepsRuntimeCopy()
        {
            var lib = Lib(); lib.EnsureDefault(out _);
            Directory.Delete(Path.Combine(_packs, D), true);
            Assert.IsFalse(lib.RestoreDefault(out var err));
            Assert.IsNotEmpty(err);
            Assert.IsTrue(Directory.Exists(Path.Combine(_runtime, D)));
        }

        [Test]
        public void Scan_ListsFolders_AutoCreatesManifestWhenMissing_SkipsJunk()
        {
            var lib = Lib(); lib.EnsureDefault(out _);
            WriteFake(Path.Combine(_runtime, "Manual"), "m");        // 매니페스트 없이 수동 배치
            WriteFake(Path.Combine(_runtime, "Aaa"), "a");           // 서수 정렬상 기본 캐릭터 폴더("Lucia"·"hiyori")보다 앞선다
            Directory.CreateDirectory(Path.Combine(_runtime, "Empty"));
            var entries = lib.Scan();
            CollectionAssert.AreEquivalent(new[] { D, "Manual", "Aaa" }, entries.Select(e => e.Id));
            Assert.AreEqual(D, entries[0].Id);   // 기본 캐릭터는 서수 정렬과 무관하게 항상 맨 앞
            var manual = entries.First(e => e.Id == "Manual");
            Assert.AreEqual("m.model3.json", manual.Manifest.model3);
            Assert.IsTrue(File.Exists(Path.Combine(_runtime, "Manual", CharacterManifest.FileName)));
            CollectionAssert.AreEqual(new[] { "idle.motion3.json" }, manual.Manifest.idleMotions);
            Assert.AreEqual("happy.exp3.json", manual.Manifest.ExpressionFor(EmotionSlots.Happy));
        }

        // 리뷰 결함: 손상된 매니페스트({ not json)는 경고와 함께 자동 매핑으로 재생성돼야 하고,
        // 재생성된 파일은 유효한 JSON이어야 한다.
        [Test]
        public void Get_CorruptManifest_ReturnsEntryWithWarning_AndRegeneratesValidJson()
        {
            var lib = Lib();
            WriteFake(Path.Combine(_runtime, "Corrupt"), "c");
            File.WriteAllText(Path.Combine(_runtime, "Corrupt", CharacterManifest.FileName), "{ not json");
            var e = lib.Get("Corrupt");
            Assert.IsNotNull(e);
            Assert.IsTrue(e.Warnings.Count > 0);
            var regenerated = File.ReadAllText(Path.Combine(_runtime, "Corrupt", CharacterManifest.FileName));
            var reparsed = CharacterManifest.FromJson(regenerated);
            Assert.IsNotNull(reparsed);
            Assert.AreEqual("c.model3.json", reparsed.model3);
        }

        [Test]
        public void Import_CopiesFolder_Automaps_AndSuffixesOnConflict()
        {
            var lib = Lib(); lib.EnsureDefault(out _);
            // 가져올 폴더 이름은 기본 캐릭터 폴더(hiyori)와 겹치지 않게 — 윈도우 폴더는 대소문자를 가리지 않아 'Hiyori'면 첫 가져오기부터 _2가 붙는다.
            var src = Path.Combine(_external, "Mao"); WriteFake(src, "mao");
            var r1 = lib.Import(Path.Combine(src, "mao.model3.json"));
            Assert.IsTrue(r1.Success, r1.Error);
            Assert.AreEqual("Mao", r1.Entry.Id);
            Assert.IsTrue(File.Exists(Path.Combine(_runtime, "Mao", "tex", "t.png")));
            Assert.AreEqual("mao", r1.Entry.Manifest.displayName);
            var r2 = lib.Import(Path.Combine(src, "mao.model3.json"));
            Assert.IsTrue(r2.Success, r2.Error);
            Assert.AreEqual("Mao_2", r2.Entry.Id);
        }

        [Test]
        public void Import_RejectsMissingMoc_AndLeavesNoResidue()
        {
            var lib = Lib();
            var src = Path.Combine(_external, "Broken"); WriteFake(src, "b");
            File.Delete(Path.Combine(src, "b.moc3"));
            var r = lib.Import(Path.Combine(src, "b.model3.json"));
            Assert.IsFalse(r.Success);
            StringAssert.Contains("moc3", r.Error);
            Assert.IsFalse(Directory.Exists(Path.Combine(_runtime, "Broken")));
        }

        [Test]
        public void Import_RejectsSourceInsideRuntimeRoot()
        {
            var lib = Lib(); lib.EnsureDefault(out _);
            var r = lib.Import(Path.Combine(_runtime, D, "lucia.model3.json"));
            Assert.IsFalse(r.Success);
            Assert.AreEqual(CharacterLibrary.AlreadyInLibraryMessage, r.Error, "캐릭터 카드가 이 이유로 할 일을 고른다(C4a 검토 후속)");
        }

        // 리뷰 결함: srcDir이 RuntimeRoot의 상위(조상) 폴더인 경우도 막아야 한다 — 반대 방향만 막으면
        // Characters/의 부모 자체에서 가져올 때 RuntimeRoot를 자기 안에 복사하려는 셈이 된다.
        [Test]
        public void Import_RejectsSourceThatIsAncestorOfRuntimeRoot()
        {
            var lib = Lib(); lib.EnsureDefault(out _);
            WriteFake(_root, "root");   // _root는 _runtime(Characters/)의 부모 폴더
            var before = Directory.GetDirectories(_runtime).Length;
            var r = lib.Import(Path.Combine(_root, "root.model3.json"));
            Assert.IsFalse(r.Success);
            Assert.AreEqual(CharacterLibrary.LibraryParentMessage, r.Error, "캐릭터 카드가 이 이유로 할 일을 고른다(C4a 검토 후속)");
            Assert.AreEqual(before, Directory.GetDirectories(_runtime).Length);
        }

        // 리뷰 결함: model3가 참조하는 moc3/텍스처가 srcDir 밖을 가리키면(예: "../t.png") 자기완결 폴더가
        // 아니므로 거부해야 한다. 파일이 실제로 존재하더라도(위 폴더에 있어도) 마찬가지.
        [Test]
        public void Import_RejectsModelThatReferencesOutsideSrcDir()
        {
            var lib = Lib();
            var src = Path.Combine(_external, "Escape");
            Directory.CreateDirectory(Path.Combine(src, "tex"));
            File.WriteAllText(Path.Combine(src, "e.model3.json"),
                "{\"Version\":3,\"FileReferences\":{\"Moc\":\"e.moc3\",\"Textures\":[\"../t.png\"],\"Motions\":{\"Idle\":[{\"File\":\"idle.motion3.json\"}]}},\"Groups\":[]}");
            File.WriteAllBytes(Path.Combine(src, "e.moc3"), new byte[] { 1, 2, 3 });
            File.WriteAllText(Path.Combine(src, "idle.motion3.json"), "{}");
            File.WriteAllBytes(Path.Combine(_external, "t.png"), new byte[] { 1 });   // srcDir 밖(한 단계 위)에 실존
            var r = lib.Import(Path.Combine(src, "e.model3.json"));
            Assert.IsFalse(r.Success);
            StringAssert.Contains("폴더 밖", r.Error);
            Assert.IsFalse(Directory.Exists(Path.Combine(_runtime, "Escape")));
        }

        // 점검 2026-11-17 K-5: Live2D 가져오기는 폴더를 통째로 복사한다 — 다른 파일이 잔뜩 든 폴더(바탕 화면에 풀어 둔 캐릭터 등)는 복사 전에 막는다.
        [Test]
        public void Import_RejectsFolderOverFileLimit_BeforeCopying()
        {
            var lib = Lib();
            lib.ImportMaxFiles = 6;   // WriteFake가 만드는 파일은 5개
            var src = Path.Combine(_external, "Crowded"); WriteFake(src, "c");
            Assert.IsTrue(lib.ValidateImport(Path.Combine(src, "c.model3.json"), out _, out var okErr), okErr);   // 상한 안쪽이면 그대로 된다
            File.WriteAllText(Path.Combine(src, "other1.txt"), "x");
            Directory.CreateDirectory(Path.Combine(src, "sub", "deep"));
            File.WriteAllText(Path.Combine(src, "sub", "deep", "other2.txt"), "x");   // 하위 폴더의 파일도 센다(7개째)
            var r = lib.Import(Path.Combine(src, "c.model3.json"));
            Assert.IsFalse(r.Success);
            Assert.AreEqual(CharacterLibrary.FolderTooLargeMessage, r.Error, "캐릭터 카드가 이 이유를 본문으로 쓴다");
            Assert.IsFalse(Directory.Exists(Path.Combine(_runtime, "Crowded")), "복사를 시작하지 않는다");
        }

        [Test]
        public void Import_RejectsFolderOverByteLimit()
        {
            var lib = Lib();
            lib.ImportMaxBytes = 1024;
            var src = Path.Combine(_external, "Heavy"); WriteFake(src, "h");
            File.WriteAllBytes(Path.Combine(src, "big.bin"), new byte[2048]);
            var r = lib.Import(Path.Combine(src, "h.model3.json"));
            Assert.IsFalse(r.Success);
            Assert.AreEqual(CharacterLibrary.FolderTooLargeMessage, r.Error);
            Assert.IsFalse(Directory.Exists(Path.Combine(_runtime, "Heavy")));
        }

        [Test]
        public void ExceedsImportLimits_CountsFilesAndBytes()
        {
            var src = Path.Combine(_external, "Count"); WriteFake(src, "n");   // 파일 5개, 몇십 바이트
            Assert.IsFalse(CharacterLibrary.ExceedsImportLimits(src, 5, 1L << 20), "꼭 맞는 수는 넘지 않은 것");
            Assert.IsTrue(CharacterLibrary.ExceedsImportLimits(src, 4, 1L << 20));
            Assert.IsTrue(CharacterLibrary.ExceedsImportLimits(src, 100, 1));
            Assert.IsFalse(CharacterLibrary.ExceedsImportLimits(Path.Combine(_external, "없는폴더"), 1, 1), "못 읽는 폴더는 여기서 막지 않는다(복사가 이유를 알린다)");
            Assert.AreEqual(5000, CharacterLibrary.DefaultImportMaxFiles);
            Assert.AreEqual(2L * 1024 * 1024 * 1024, CharacterLibrary.DefaultImportMaxBytes);
        }

        [Test]
        public void IsBroadFolder_MatchesListedFoldersAndDriveRoot_NotTheirSubfolders()
        {
            var desktop = Path.Combine(_root, "Desktop");
            var broad = new[] { desktop, "", null, Path.Combine(_root, "Documents") };
            Assert.IsTrue(CharacterLibrary.IsBroadFolder(desktop, broad));
            Assert.IsTrue(CharacterLibrary.IsBroadFolder(desktop + Path.DirectorySeparatorChar, broad), "끝 구분자는 무시");
            Assert.IsTrue(CharacterLibrary.IsBroadFolder(desktop.ToUpperInvariant(), broad), "대소문자 무시");
            Assert.IsFalse(CharacterLibrary.IsBroadFolder(Path.Combine(desktop, "Hiyori"), broad), "그 아래에 따로 만든 폴더는 된다");
            Assert.IsFalse(CharacterLibrary.IsBroadFolder(_external, broad));
            Assert.IsTrue(CharacterLibrary.IsBroadFolder(Path.GetPathRoot(Path.GetFullPath(_root)), null), "드라이브 맨 위");
            Assert.IsFalse(CharacterLibrary.IsBroadFolder("", broad));
            Assert.IsFalse(CharacterLibrary.IsBroadFolder(null, broad));
        }

        [Test]
        public void Delete_RefusesDefault_AndOutsideRoot_DeletesOthers()
        {
            var lib = Lib(); lib.EnsureDefault(out _);
            WriteFake(Path.Combine(_runtime, "Gone"), "g");
            Assert.IsFalse(lib.Delete(CharacterPaths.DefaultId, out var err)); Assert.IsNotEmpty(err);
            Assert.IsFalse(lib.Delete(D.ToUpperInvariant(), out err));   // 기본 ID 비교는 대소문자 무관
            Assert.IsFalse(lib.Delete("..", out err));
            Assert.IsTrue(lib.Delete("Gone", out err), err);
            Assert.IsFalse(Directory.Exists(Path.Combine(_runtime, "Gone")));
        }

        [Test]
        public void Get_ReturnsEntry_WithRelativeFileList()
        {
            var lib = Lib(); lib.EnsureDefault(out _);
            var e = lib.Get(D);
            Assert.IsNotNull(e);
            Assert.IsTrue(CharacterPaths.IsInside(_runtime, e.Dir));
            Assert.AreEqual(D, Path.GetFileName(e.Dir));
            CollectionAssert.Contains(CharacterLibrary.RelativeFiles(e.Dir).ToList(), "tex/t.png");
            Assert.IsNull(lib.Get("Nope"));
        }

        // 이월 결함 대응: TryLoad가 Unreadable(일시적 IO 실패)을 돌려주면 자동 매핑으로 재생성하지 않고
        // null을 반환해야 한다 — 그렇지 않으면 공유 위반 같은 일시적 실패로 사용자 매핑이 덮어써진다.
        // Windows 전용 파일 잠금(FileShare.None)으로 시뮬레이션한다.
        [Test]
        public void Get_UnreadableManifest_ReturnsNull_AndDoesNotOverwriteFile()
        {
            var lib = Lib(); lib.EnsureDefault(out _);
            var manifestPath = Path.Combine(_runtime, D, CharacterManifest.FileName);
            var original = File.ReadAllText(manifestPath);
            using (new FileStream(manifestPath, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var e = lib.Get(D);
                Assert.IsNull(e);
            }
            Assert.AreEqual(original, File.ReadAllText(manifestPath));
        }

        // 가져오기 비동기화(스펙 §8-4): 복사는 진행률을 보고하고, 검증(ValidateImport)과
        // 마무리(FinishImport)는 따로 부를 수 있어야 한다 — 그래야 복사만 워커 스레드로 뺄 수 있다.
        [Test]
        public void CopyDirectory_ReportsProgress()
        {
            var src = Path.Combine(_external, "P"); WriteFake(src, "p");
            var seen = new System.Collections.Generic.List<(int done, int total)>();
            CharacterLibrary.CopyDirectory(src, Path.Combine(_external, "P2"), (d, t) => seen.Add((d, t)));
            Assert.Greater(seen.Count, 0);
            Assert.AreEqual(seen[^1].done, seen[^1].total);
            Assert.AreEqual(Directory.GetFiles(src, "*", SearchOption.AllDirectories).Length, seen[^1].total);
        }

        [Test]
        public void ValidateImport_ThenFinishImport_ProducesEntry()
        {
            var lib = Lib(); lib.EnsureDefault(out _);
            var src = Path.Combine(_external, "Mao"); WriteFake(src, "mao");
            Assert.IsTrue(lib.ValidateImport(Path.Combine(src, "mao.model3.json"), out var plan, out var err), err);
            Assert.AreEqual("Mao", plan.Id);
            CharacterLibrary.CopyDirectory(plan.SourceDir, plan.DestinationDir);
            var r = lib.FinishImport(plan);
            Assert.IsTrue(r.Success, r.Error);
            Assert.AreEqual("Mao", r.Entry.Id);
            Assert.AreEqual("mao", r.Entry.Manifest.displayName);
        }

        [Test]
        public void FinishImport_Live2D_WritesDown4096Explicitly()
        {
            // 결정 G3(P23): 새로 가져오는 Live2D 캐릭터의 텍스처 기본은 4096 축소 — 매니페스트에 명시해 저장한다.
            var lib = Lib(); lib.EnsureDefault(out _);
            var src = Path.Combine(_external, "Mao"); WriteFake(src, "mao");
            Assert.IsTrue(lib.ValidateImport(Path.Combine(src, "mao.model3.json"), out var plan, out var err), err);
            CharacterLibrary.CopyDirectory(plan.SourceDir, plan.DestinationDir);
            var r = lib.FinishImport(plan);
            Assert.IsTrue(r.Success, r.Error);
            Assert.AreEqual(TextureQuality.Down4096, r.Entry.Manifest.TextureQuality);
            var saved = File.ReadAllText(Path.Combine(plan.DestinationDir, CharacterManifest.FileName)).Replace(" ", "");
            StringAssert.Contains("\"textureQuality\":\"Down4096\"", saved);
        }

        [Test]
        public void EnsureDefault_KeepsPackTextureQuality()
        {
            // 동봉 기본 캐릭터는 팩 매니페스트 값 그대로 — 가져오기 기본값 변경(G3)이 기존·동봉 캐릭터에 닿지 않는다.
            var lib = Lib(); lib.EnsureDefault(out _);
            Assert.AreEqual(TextureQuality.Original, lib.Get(D).Manifest.TextureQuality);
        }
    }
}
