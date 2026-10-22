// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/RowTemplateSceneTests.cs
// 런타임 줄의 견본(Settings/RowTemplateSource — 자비스 탭 카드의 RowTemplate·ToggleTemplate)이 MainScene의 그 자리에 하나씩 있고, 복제가 찾는 자식(라벨·버튼,
// 라벨·스위치)을 가졌는지 씬 파일(YAML)로 본다(C4a 검토 후속). 서버 연결 탭 상태 카드 줄·숨긴 값 알림·캐릭터 탭 안내 줄·그래픽 탭 '직접 설정' 안내·'고급 설정 보기'
// 스위치가 이 견본을 복제한다(GUI/SettingsUi/RuntimeRows) — 자비스 탭을 고치는 단계가 견본을 지우거나 옮기면 다섯 기능이 함께 사라지므로 여기서 먼저 걸린다.
// 씬의 이름 사슬은 프리팹 인스턴스 안쪽에서 끊긴다(그 안의 이름은 씬에 없다) — 견본과 그 위 ContentArea까지는 씬에 직접 있는 오브젝트다.
// EN: Guards, in MainScene's YAML, that the runtime row templates the settings helpers clone sit at RowTemplateSource's paths with
//     the children the clones look up.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace OpenMascotAI.Settings.Tests
{
    public class RowTemplateSceneTests
    {
        static readonly Regex DocHeader = new Regex(@"^--- !u!(\d+) &(-?\d+)");
        static readonly Regex NameLine = new Regex(@"^  m_Name: (.*)$");
        static readonly Regex GameObjectLine = new Regex(@"^  m_GameObject: \{fileID: (-?\d+)\}");
        static readonly Regex FatherLine = new Regex(@"^  m_Father: \{fileID: (-?\d+)\}");

        /// <summary>씬의 GameObject 이름과 트랜스폼 부모 사슬(오브젝트 id 기준).</summary>
        sealed class SceneTree
        {
            readonly Dictionary<string, string> _name = new Dictionary<string, string>();         // GameObject → 이름
            readonly Dictionary<string, string> _transformOf = new Dictionary<string, string>();  // GameObject → Transform
            readonly Dictionary<string, string> _objectOf = new Dictionary<string, string>();     // Transform → GameObject
            readonly Dictionary<string, string> _father = new Dictionary<string, string>();       // Transform → 부모 Transform

            public static SceneTree Load()
            {
                var tree = new SceneTree();
                string type = null, id = null;
                foreach (var line in File.ReadLines(Path.Combine(Application.dataPath, "Scenes", "MainScene.unity")))
                {
                    var h = DocHeader.Match(line);
                    if (h.Success) { type = h.Groups[1].Value; id = h.Groups[2].Value; continue; }
                    if (type == "1")
                    {
                        var n = NameLine.Match(line);
                        if (n.Success) tree._name[id] = n.Groups[1].Value.Trim();
                    }
                    else if (type == "4" || type == "224")   // Transform · RectTransform
                    {
                        var g = GameObjectLine.Match(line);
                        if (g.Success) { tree._objectOf[id] = g.Groups[1].Value; tree._transformOf[g.Groups[1].Value] = id; }
                        var f = FatherLine.Match(line);
                        if (f.Success) tree._father[id] = f.Groups[1].Value;
                    }
                }
                return tree;
            }

            /// <summary>그 오브젝트의 이름 경로 — 위로 이름이 씬에 있는 데까지(프리팹 인스턴스 경계에서 끊긴다).</summary>
            string PathOf(string go)
            {
                var parts = new List<string> { _name[go] };
                _transformOf.TryGetValue(go, out var t);
                while (t != null && _father.TryGetValue(t, out var up) && _objectOf.TryGetValue(up, out var parent) && _name.ContainsKey(parent))
                {
                    parts.Insert(0, _name[parent]);
                    t = up;
                }
                return string.Join("/", parts);
            }

            /// <summary>이름 경로가 path로 끝나는 오브젝트들.</summary>
            public List<string> Find(string path)
            {
                var last = path.Substring(path.LastIndexOf('/') + 1);
                return _name.Where(kv => kv.Value == last && PathOf(kv.Key).EndsWith(path)).Select(kv => kv.Key).ToList();
            }

            /// <summary>직계 자식 이름들.</summary>
            public List<string> ChildNames(string go)
            {
                var t = _transformOf[go];
                return _father.Where(kv => kv.Value == t && _objectOf.ContainsKey(kv.Key) && _name.ContainsKey(_objectOf[kv.Key]))
                              .Select(kv => _name[_objectOf[kv.Key]]).ToList();
            }
        }

        [Test]
        public void RowTemplate_SitsInTheJarvisCard_WithLabelAndButton()
        {
            var tree = SceneTree.Load();
            var found = tree.Find(RowTemplateSource.RowTemplatePath);
            Assert.That(found.Count, Is.EqualTo(1),
                RowTemplateSource.RowTemplatePath + " — 견본이 그 자리에 하나 있어야 한다(자비스 탭 카드를 바꿨다면 견본을 함께 옮기고 RowTemplateSource를 고친다)");
            Assert.That(tree.ChildNames(found[0]), Is.SupersetOf(new[] { RowTemplateSource.Label, RowTemplateSource.Button }));
        }

        [Test]
        public void ToggleTemplate_SitsInTheJarvisCard_WithLabelAndSwitch()
        {
            var tree = SceneTree.Load();
            var found = tree.Find(RowTemplateSource.ToggleTemplatePath);
            Assert.That(found.Count, Is.EqualTo(1),
                RowTemplateSource.ToggleTemplatePath + " — 견본이 그 자리에 하나 있어야 한다('고급 설정 보기' 스위치가 복제한다)");
            Assert.That(tree.ChildNames(found[0]), Is.SupersetOf(new[] { RowTemplateSource.Label, RowTemplateSource.SwitchTrack }));
        }
    }
}
