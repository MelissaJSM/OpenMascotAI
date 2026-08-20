using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace ProjectLucia.Characters.Tests
{
    /// <summary>테스트 공용: 동봉 원본(CharacterPacks/Lucia) 경로. 없으면 해당 테스트는 Ignore.</summary>
    public static class LuciaPack
    {
        public static string ProjectRoot => Directory.GetParent(Application.dataPath).FullName;
        public static string Dir => Path.Combine(ProjectRoot, "CharacterPacks", "Lucia");
        public static string PackRoot => Path.Combine(ProjectRoot, "CharacterPacks");
        public static void RequireOrIgnore()
        {
            if (!File.Exists(Path.Combine(Dir, "lucia.character.json")))
                Assert.Ignore("CharacterPacks/Lucia 동봉 원본이 없어 건너뜀 (Task 1 참조)");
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
    }
}
