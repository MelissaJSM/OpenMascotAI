// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/AboutCardSceneTests.cs
// 정보 탭 카드(MainScene ContentArea/About/Viewport/Content/Card)에 런타임 배치(GUI/SettingsUi/AboutTabView — Assembly-CSharp라 이 테스트가 이름을
// 부를 수 없어 같은 이름을 여기 적는다)가 찾는 줄이 이름 그대로 있는지 씬 파일(YAML)로 본다(C4cd 검토 후속 M1, 캐릭터 앱 C5·C6 Task 0). 쓰는 줄(배너 Profile·
// 이름과 버전 Title·라이선스 License·링크 github·개발자 표기 name·접힘 머리 Use License) 가운데 하나라도 이름이 바뀌면 배치가 통째로 생략되고, 숨겨야 하는 옛
// 연락처 줄(Contact·email)의 이름이 바뀌면 개인 주소 줄이 화면에 남는다 — 그래서 둘 다 여기서 먼저 걸린다. 소개 한 줄(ViewRow_AboutIntro)은 런타임 줄이라
// 씬에 없다. 씬을 고치지 않는 지금은 처음부터 통과한다(이미 있는 씬을 지키는 테스트).
// 읽는 법은 RowTemplateSceneTests와 같다 — 이름 사슬은 프리팹 인스턴스 안쪽에서 끊기지만 정보 카드와 그 위 ContentArea는 씬에 직접 있는 오브젝트다.
// 이 테스트의 이름 표가 AboutTabView가 실제로 찾는 이름과 같은지도 그 소스를 글로 읽어 본다 — 주석 밖 글자열만(C5·C6 검토 후속 M5, 캐릭터 앱 C9: 전에는 같은 이름을
// 두 곳에 적기만 해서 AboutTabView 쪽 이름이 바뀌어도 초록이었다; C7·C8의 요약본 테스트 Literals와 같은 생각).
// EN: Guards, in MainScene's YAML, that the About card keeps the child names AboutTabView looks up (the rows it lays out and the
//     old contact rows it must hide), and that those names are the ones AboutTabView's code actually uses.
// ──────────────────────────────────────────────────────────────────────────────
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace OpenMascotAI.Settings.Tests
{
    public class AboutCardSceneTests
    {
        /// <summary>정보 카드 경로(설정 창 루트 기준 — AboutTabView.Install이 찾는 자리).</summary>
        const string CardPath = "ContentArea/About/Viewport/Content/Card";
        /// <summary>배치가 꼭 쓰는 줄 — 하나라도 없으면 AboutTabView가 배치를 건너뛴다.</summary>
        static readonly string[] RequiredRows = { "Profile", "Title", "License", "github", "name", "Use License" };
        /// <summary>숨기는 옛 연락처 줄 — '문의' 머리와 주소 줄.</summary>
        static readonly string[] ContactRows = { "Contact", "email" };

        static readonly Regex DocHeader = new Regex(@"^--- !u!(\d+) &(-?\d+)");
        static readonly Regex NameLine = new Regex(@"^  m_Name: (.*)$");
        static readonly Regex GameObjectLine = new Regex(@"^  m_GameObject: \{fileID: (-?\d+)\}");
        static readonly Regex FatherLine = new Regex(@"^  m_Father: \{fileID: (-?\d+)\}");

        [Test]
        public void AboutCard_KeepsTheRowNamesTheAboutTabUses()
        {
            var name = new Dictionary<string, string>();          // GameObject → 이름
            var transformOf = new Dictionary<string, string>();   // GameObject → Transform
            var objectOf = new Dictionary<string, string>();      // Transform → GameObject
            var father = new Dictionary<string, string>();        // Transform → 부모 Transform
            string type = null, id = null;
            foreach (var line in File.ReadLines(Path.Combine(Application.dataPath, "Scenes", "MainScene.unity")))
            {
                var h = DocHeader.Match(line);
                if (h.Success) { type = h.Groups[1].Value; id = h.Groups[2].Value; continue; }
                if (type == "1")
                {
                    var n = NameLine.Match(line);
                    if (n.Success) name[id] = n.Groups[1].Value.Trim();
                }
                else if (type == "4" || type == "224")   // Transform · RectTransform
                {
                    var g = GameObjectLine.Match(line);
                    if (g.Success) { objectOf[id] = g.Groups[1].Value; transformOf[g.Groups[1].Value] = id; }
                    var f = FatherLine.Match(line);
                    if (f.Success) father[id] = f.Groups[1].Value;
                }
            }

            string PathOf(string go)
            {
                var parts = new List<string> { name[go] };
                transformOf.TryGetValue(go, out var t);
                while (t != null && father.TryGetValue(t, out var up) && objectOf.TryGetValue(up, out var parent) && name.ContainsKey(parent))
                {
                    parts.Insert(0, name[parent]);
                    t = up;
                }
                return string.Join("/", parts);
            }

            var cards = name.Where(kv => kv.Value == "Card" && PathOf(kv.Key).EndsWith(CardPath)).Select(kv => kv.Key).ToList();
            Assert.That(cards.Count, Is.EqualTo(1), CardPath + " — 정보 카드가 그 자리에 하나 있어야 한다(옮겼다면 AboutTabView.Install의 경로를 함께 고친다)");
            var card = transformOf[cards[0]];
            var children = father.Where(kv => kv.Value == card && objectOf.ContainsKey(kv.Key) && name.ContainsKey(objectOf[kv.Key]))
                                 .Select(kv => name[objectOf[kv.Key]]).ToList();
            Assert.That(children, Is.SupersetOf(RequiredRows), "배치가 쓰는 줄 — 이름을 바꿨다면 AboutTabView를 함께 고친다(아니면 정보 탭 배치가 생략된다)");
            Assert.That(children, Is.SupersetOf(ContactRows), "숨기는 연락처 줄 — 이름을 바꿨다면 AboutTabView.ContactRows를 함께 고친다(아니면 주소 줄이 보인다)");
        }

        [Test]
        public void AboutTabView_LooksUpTheSameNames()
        {
            // 이 테스트의 이름 표(카드 경로·쓰는 줄·숨기는 줄)가 AboutTabView 코드가 찾는 이름과 같다 — 소스의 주석 밖 글자열로 본다(C5·C6 검토 후속 M5)
            var src = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts", "OpenMascotAI", "GUI", "SettingsUi", "AboutTabView.cs"));
            var literals = CodeLiterals(src);
            Assert.That(literals, Has.Member("ContentArea/About"), "카드를 찾는 경로 앞 토막(설정 창 → 정보 페이지)");
            Assert.That(literals, Has.Member("Viewport/Content/Card"), "카드를 찾는 경로 뒤 토막(페이지 → 카드)");
            Assert.That("ContentArea/About" + "/" + "Viewport/Content/Card", Is.EqualTo(CardPath));
            foreach (var row in RequiredRows.Concat(ContactRows))
                Assert.That(literals, Has.Member(row), "AboutTabView 코드가 찾지 않는 이름 — 이 표와 AboutTabView를 함께 고친다: " + row);
        }

        [Test]
        public void CodeLiterals_SkipComments()
        {
            // 도우미의 약속 — 줄 주석(//·///)에 든 글자열은 빠지고, 글자열 안의 //는 주석이 아니다
            const string src = "a(\"x\"); // \"y\"\n/// \"z\"\nb(\"http://w\", \"v\"); // \"u\"\n";
            Assert.That(CodeLiterals(src), Is.EqualTo(new[] { "x", "http://w", "v" }));
        }

        /// <summary>
        /// C# 소스의 일반 글자열 리터럴("…")의 안쪽 글 — 줄마다 리터럴 밖의 첫 // 뒤(줄 주석 — ///도)는 건너뛴다. 이스케이프는 풀지 않는다(이름 대조용 — 찾는 이름에는
        /// 이스케이프가 없다). /* */ 주석·verbatim·보간 글자열은 다루지 않는다(AboutTabView에는 없다).
        /// </summary>
        static List<string> CodeLiterals(string src)
        {
            var literal = new Regex("\"(?:[^\"\\\\]|\\\\.)*\"");
            var found = new List<string>();
            foreach (var line in src.Replace("\r\n", "\n").Split('\n'))
            {
                int at = 0;
                while (at < line.Length)
                {
                    int quote = line.IndexOf('"', at);
                    int comment = line.IndexOf("//", at, System.StringComparison.Ordinal);
                    if (quote < 0 || (comment >= 0 && comment < quote)) break;   // 남은 줄은 주석이거나 글자열이 없다
                    var m = literal.Match(line, quote);
                    if (!m.Success || m.Index != quote) break;
                    found.Add(m.Value.Substring(1, m.Length - 2));
                    at = m.Index + m.Length;
                }
            }
            return found;
        }
    }
}
