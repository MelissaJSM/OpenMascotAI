using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace OpenMascotAI.Characters.Tests
{
    /// <summary>테스트 공용: 루시아 팩(CharacterPacks/Lucia) 경로·복사. 기본 캐릭터가 히요리로 바뀐 뒤(2026-12-02)에도 루시아 모델 고유 수치
    /// (표정 수·물리 파라미터·moc3 파일 이름 등)를 보는 시험은 이 팩을 직접 연다 — 팩은 사용자 개인 빌드용으로 디스크에 남아 있다. 없으면 Ignore.</summary>
    public static class LuciaPack
    {
        /// <summary>루시아 팩 폴더 이름 = 캐릭터 id(옛 기본 캐릭터).</summary>
        public const string Id = "Lucia";
        public static string ProjectRoot => Directory.GetParent(Application.dataPath).FullName;
        public static string Dir => Path.Combine(ProjectRoot, "CharacterPacks", Id);
        public static string PackRoot => Path.Combine(ProjectRoot, "CharacterPacks");
        public static void RequireOrIgnore()
        {
            if (!File.Exists(Path.Combine(Dir, CharacterManifest.FileName)))
                Assert.Ignore("CharacterPacks/Lucia 동봉 원본이 없어 건너뜀 (Task 1 참조)");
        }

        /// <summary>루시아 팩을 runtimeRoot/Lucia로 복사한다(이미 있으면 그대로) — 원본 폴더에 매니페스트를 쓰지 않으려고 사본을 연다.</summary>
        public static void CopyTo(string runtimeRoot)
        {
            var dst = Path.Combine(runtimeRoot, Id);
            if (!Directory.Exists(dst)) CharacterLibrary.CopyDirectory(Dir, dst);
        }

        /// <summary>루시아 팩을 runtimeRoot로 복사하고 그 캐릭터 항목을 돌려준다.</summary>
        public static CharacterEntry Stage(string runtimeRoot)
        {
            CopyTo(runtimeRoot);
            var entry = new CharacterLibrary(runtimeRoot, PackRoot).Get(Id);
            Assert.IsNotNull(entry, "CharacterPacks/Lucia를 캐릭터로 읽지 못함");
            return entry;
        }
    }

    /// <summary>테스트 공용: 동봉 기본 캐릭터 팩(CharacterPacks/&lt;CharacterPaths.DefaultId&gt;) — 기본값을 따라가는 시험(호스트·코퍼스)이 쓴다.
    /// 없으면 Ignore(히요리 팩은 git 밖 — 계획 2026-12-02-hiyori-default-character Task 1이 만든다).</summary>
    public static class DefaultPack
    {
        /// <summary>두 팩은 같은 CharacterPacks 폴더 아래에 있다.</summary>
        public static string PackRoot => LuciaPack.PackRoot;
        public static string Dir => Path.Combine(LuciaPack.PackRoot, CharacterPaths.DefaultId);
        public static void RequireOrIgnore()
        {
            if (!File.Exists(Path.Combine(Dir, CharacterManifest.FileName)))
                Assert.Ignore($"CharacterPacks/{CharacterPaths.DefaultId} 동봉 원본이 없어 건너뜀");
        }
    }

    public class CharactersAssemblySmokeTests
    {
        [Test]
        public void Assembly_Compiles_AndLuciaPackExists()
        {
            LuciaPack.RequireOrIgnore();
            Assert.IsTrue(File.Exists(Path.Combine(LuciaPack.Dir, "lucia.character.json")));
        }

        [Test]
        public void DefaultPack_IsHiyori_WithKoreanDisplayName()
        {
            DefaultPack.RequireOrIgnore();
            Assert.IsTrue(CharacterManifest.TryLoad(DefaultPack.Dir, out var m, out var err), err);
            Assert.AreEqual("히요리", m.displayName, "동봉 팩 매니페스트의 표시 이름(스펙 2026-12-02 §3-0)");
            Assert.AreEqual("hiyori_free_t08.model3.json", m.model3);
            Assert.IsTrue(File.Exists(Path.Combine(DefaultPack.Dir, m.model3)));
        }
    }
}
