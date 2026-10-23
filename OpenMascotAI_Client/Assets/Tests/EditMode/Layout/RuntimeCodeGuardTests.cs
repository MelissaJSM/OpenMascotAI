// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Layout/RuntimeCodeGuardTests.cs
// 런타임 코드(Assembly-CSharp — EditMode 테스트가 참조하지 못한다)의 꼴을 소스 글로 지킨다(캐릭터 앱 C9 — C7·C8 검토 후속):
// ① 'GetComponent…() ??' 금지(I-2 — 에디터 플레이 모드의 GetComponent는 없는 컴포넌트에 가짜 null을 돌려줘 '??'가 넘어가고, 표정·모션 창이 목록을 모두 비웠다.
//    TryGetComponent로 쓴다. 에디터 폴더의 베이커는 에디트 모드에서 돌아 이 꼴이 동작했으므로 — 구운 씬이 증거 — 보지 않는다),
// ② 풍선 도움말(GUI/Widgets/HoverHint)의 풍선 카드는 판의 레이아웃 묶음 밖이고 글은 서식 태그를 읽지 않는다(I-1 — 표정·모션 창 판의 세로 묶음에 끌려 들어갔다,
//    M-13 — 원래 파일 경로를 서식 태그를 켠 채 그렸다). 마우스를 올려야 보이는 일이라 무인 캡처가 잡지 못한다 — 사용자 실측 점검표에도 있다.
// 둘 다 주석을 뺀 코드에서 찾는다(CodeOnly) — 주석에 같은 글이 남으면 코드를 되돌려도 초록이 된다(C5·C6 검토 후속 I1 — 도움말 요약본 테스트와 같은 교훈).
// EN: Source-text guards for runtime code the EditMode tests cannot reference — no 'GetComponent…() ??' outside Editor code, and the
//     hover-hint card stays outside the panel's layout group with rich text off. Both look at the code with comments removed.
// ──────────────────────────────────────────────────────────────────────────────
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace OpenMascotAI.Layout.Tests
{
    public class RuntimeCodeGuardTests
    {
        static string ScriptsRoot => Path.Combine(Application.dataPath, "Scripts", "OpenMascotAI");

        static readonly Regex NullCoalescedGetComponent =
            new Regex(@"\b(GetComponent|GetComponentInChildren|GetComponentInParent)\s*<[^>]+>\s*\([^()]*\)\s*\?\?");

        /// <summary>
        /// C# 소스에서 주석(//·///·/* */)을 뺀 글 — 글자열·문자 리터럴은 그대로 두고(주소의 "//"는 주석이 아니다; verbatim @"…"은 ""를 따옴표로 읽는다),
        /// 줄바꿈은 남긴다(줄 번호가 그대로).
        /// </summary>
        static string CodeOnly(string src)
        {
            var sb = new StringBuilder(src.Length);
            int i = 0, n = src.Length;
            while (i < n)
            {
                char c = src[i];
                char next = i + 1 < n ? src[i + 1] : ' ';
                if (c == '/' && next == '/')
                {
                    while (i < n && src[i] != '\n') i++;   // 줄 끝까지 — 줄바꿈은 남긴다
                    continue;
                }
                if (c == '/' && next == '*')
                {
                    i += 2;
                    while (i < n && !(src[i] == '*' && i + 1 < n && src[i + 1] == '/'))
                    {
                        if (src[i] == '\n') sb.Append('\n');
                        i++;
                    }
                    i = System.Math.Min(n, i + 2);
                    continue;
                }
                if (c == '"' || c == '\'')
                {
                    bool verbatim = c == '"' && i > 0 && (src[i - 1] == '@' || (src[i - 1] == '$' && i > 1 && src[i - 2] == '@'));
                    int start = i++;
                    while (i < n)
                    {
                        if (!verbatim && src[i] == '\\') { i += 2; continue; }
                        if (src[i] == c)
                        {
                            if (verbatim && i + 1 < n && src[i + 1] == '"') { i += 2; continue; }
                            i++;
                            break;
                        }
                        if (!verbatim && src[i] == '\n') break;   // 닫히지 않은 글 — 그 줄에서 멈춘다
                        i++;
                    }
                    i = System.Math.Min(n, i);
                    sb.Append(src, start, i - start);
                    continue;
                }
                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        [Test]
        public void CodeOnly_DropsComments_KeepsStringsAndLines()
        {
            // 도우미의 약속 — 주석의 글은 빠지고(되돌린 코드를 주석이 덮지 못한다), 글자열 안의 "//"는 남고, 줄 수는 그대로
            const string src = "a = 1; // _tipText.richText = false;\n/// AddComponent<LayoutElement>().ignoreLayout = true\nb = \"https://x\"; /* c = 2;\nd */ e = '/';";
            var code = CodeOnly(src);
            StringAssert.DoesNotContain("richText", code, "줄 끝 주석(//)");
            StringAssert.DoesNotContain("ignoreLayout", code, "문서 주석(///)");
            StringAssert.DoesNotContain("c = 2", code, "묶음 주석(/* */)");
            StringAssert.Contains("b = \"https://x\";", code, "글자열 안의 // 는 주석이 아니다");
            StringAssert.Contains("e = '/';", code);
            Assert.That(code.Split('\n').Length, Is.EqualTo(src.Split('\n').Length), "줄 번호가 그대로");
        }

        [Test]
        public void RuntimeCode_HasNoGetComponentNullCoalescing()
        {
            var hits = Directory.GetFiles(ScriptsRoot, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Replace('\\', '/').Contains("/Editor/"))
                .SelectMany(f => CodeOnly(File.ReadAllText(f)).Split('\n').Select((line, i) => (file: f, no: i + 1, line)))
                .Where(x => NullCoalescedGetComponent.IsMatch(x.line))
                .Select(x => Path.GetFileName(x.file) + ":" + x.no + "  " + x.line.Trim())
                .ToList();
            Assert.That(hits, Is.Empty, "'GetComponent…() ??' 대신 TryGetComponent — 에디터 플레이 모드의 가짜 null:\n" + string.Join("\n", hits));
        }

        [Test]
        public void HoverHint_TipIsOutsideTheLayoutGroup_AndPlainText()
        {
            var code = CodeOnly(File.ReadAllText(Path.Combine(ScriptsRoot, "GUI", "Widgets", "HoverHint.cs")));   // 주석에 남은 같은 글로는 통과하지 않는다
            int at = code.IndexOf("bool EnsureTip()", System.StringComparison.Ordinal);
            Assert.That(at, Is.GreaterThanOrEqualTo(0), "HoverHint.EnsureTip — 이름을 바꿨다면 이 테스트도 함께 고친다");
            var ensure = code.Substring(at);
            StringAssert.Contains("AddComponent<LayoutElement>().ignoreLayout = true", ensure, "풍선 카드는 판의 레이아웃 묶음 밖(I-1)");
            StringAssert.Contains("_tipText.richText = false", ensure, "풍선 글은 서식 태그를 읽지 않는다(M-13)");
        }
    }
}
