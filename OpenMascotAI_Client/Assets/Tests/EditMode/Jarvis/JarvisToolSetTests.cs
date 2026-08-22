using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Jarvis.Tools;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Jarvis.Tests
{
    /// <summary>
    /// 도구 카탈로그 파리티 — 이름 중복·카테고리 오타·위험 그룹 오타는 전부 확인 우회나
    /// not_implemented로 이어진다. 도구를 더할 때 여기가 먼저 깨지도록 한 곳에 모아 검사한다.
    /// </summary>
    public class JarvisToolSetTests
    {
        /// <summary>서버 카탈로그(Core/ai/jarvis_tools.py)와 맞춰 둔 도구 개수.</summary>
        const int ExpectedToolCount = 85;

        static List<IJarvisTool> All()
        {
            var dir = Path.Combine(Path.GetTempPath(), "jarvis-set-" + System.Guid.NewGuid().ToString("N"));
            var paths = new JarvisPaths(dir, dir, _ => null);
            return new List<IJarvisTool>(JarvisToolSet.CreateAll(paths, () => null, () => null));
        }

        [Test]
        public void CreateAll_YieldsExpectedCount_WithUniqueNames()
        {
            var all = All();
            Assert.AreEqual(ExpectedToolCount, all.Count, "도구 개수가 서버 카탈로그와 달라졌어요");
            var names = new HashSet<string>();
            foreach (var t in all)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(t.Name), "이름 없는 도구");
                Assert.IsTrue(names.Add(t.Name), $"이름 중복: {t.Name}");
            }
            Assert.AreEqual(ExpectedToolCount, names.Count);
        }

        [Test]
        public void EveryTool_HasKnownCategory()
        {
            foreach (var t in All())
                CollectionAssert.Contains(JarvisCategories.All, t.Category, $"{t.Name}의 카테고리가 목록 밖: {t.Category}");
        }

        [Test]
        public void EveryTool_RiskGroup_IsKnownOrNull_AndNeverThrows()
        {
            var empty = new ToolArgs(null);
            foreach (var t in All())
            {
                string group;
                try { group = t.RiskGroup(empty); }
                catch (System.Exception e) { Assert.Fail($"{t.Name}.RiskGroup이 예외를 던짐: {e.Message}"); return; }
                if (group == null) continue;
                CollectionAssert.Contains(JarvisRiskGroups.All, group, $"{t.Name}의 위험 그룹이 목록 밖: {group}");
            }
        }
    }
}
