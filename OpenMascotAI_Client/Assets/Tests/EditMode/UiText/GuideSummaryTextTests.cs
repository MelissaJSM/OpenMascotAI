// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/UiText/GuideSummaryTextTests.cs
// 도움말 탭 내장 요약본(GUI/Guide/GuideViewer.Sections.cs — Assembly-CSharp라 이 테스트가 부를 수 없어 그 소스 파일을 글로 읽는다)이 설정 창의 저장 방식을
// 화면과 같은 이름으로 말하는지 본다(C4cd 검토 후속 M2, 캐릭터 앱 C5 — 스펙 2026-10-16 character-app-ui §9-1): '바로 저장' 표시 이름은 씬 배지 글
// (Settings/SettingsLayoutSpec.SaveInstantlyBadge)과 같은 말이고(배지 이름을 바꾸면 요약본도 함께 — 여기서 걸린다), 하단 버튼은 화면처럼 대괄호([확인]·[취소] —
// 버튼만 대괄호, 탭·칸·카드·표시 이름은 작은따옴표), 서버 연결 탭도 [확인]으로 저장한다(옛 "…확인하고 적용하세요" — [서버 설정 적용]은 숨겼다).
// EN: Reads the built-in help summary source as text and pins it to the "Saves instantly" badge constant and the bracketed
//     [OK]/[Cancel] save model (no more "apply" for the server tab).
// ──────────────────────────────────────────────────────────────────────────────
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Settings;
using UnityEngine;

namespace OpenMascotAI.UiText.Tests
{
    public class GuideSummaryTextTests
    {
        static string SummarySource() =>
            File.ReadAllText(Path.Combine(Application.dataPath, "Scripts", "OpenMascotAI", "GUI", "Guide", "GuideViewer.Sections.cs"));

        /// <summary>
        /// 요약본의 본문 글 — 소스의 글자열 리터럴만(Literals). 머리 주석에 '바로 저장'·[확인]·[취소]가 있어 파일 전체를 보면 본문을 되돌려도 초록이었다(C5·C6 검토 후속 I1).
        /// </summary>
        static string SummaryText() => Literals(SummarySource());

        /// <summary>
        /// C# 소스의 글자열 리터럴을 줄바꿈으로 잇는다 — 주석(//·///·/* */)과 문자 리터럴('x')은 건너뛰고, 일반 "…"은 이스케이프(\n·\t·\"·\\)를 풀고, verbatim @"…"은 ""를
        /// 따옴표로 읽는다(보간 $"…"은 일반 글처럼). '+'로만 이어진 이웃 리터럴은 하나로 잇는다(여러 줄로 나눈 본문 — 정적 게이트 scripts/ui/check_client_copy.py의
        /// joined_literals와 같은 생각).
        /// </summary>
        static string Literals(string src)
        {
            var parts = new System.Collections.Generic.List<string>();
            int lastEnd = -1;   // 앞 리터럴의 닫는 따옴표 뒤
            int i = 0;
            while (i < src.Length)
            {
                char c = src[i];
                char next = i + 1 < src.Length ? src[i + 1] : '\0';
                if (c == '/' && next == '/')
                {
                    int nl = src.IndexOf('\n', i);
                    i = nl < 0 ? src.Length : nl;
                    continue;
                }
                if (c == '/' && next == '*')
                {
                    int end = src.IndexOf("*/", i + 2, System.StringComparison.Ordinal);
                    i = end < 0 ? src.Length : end + 2;
                    continue;
                }
                if (c == '\'')
                {
                    i += next == '\\' ? 4 : 3;   // 'x' · '\x'
                    continue;
                }
                bool verbatim = c == '@' && next == '"';
                if (c != '"' && !verbatim)
                {
                    i++;
                    continue;
                }
                int start = i;
                i += verbatim ? 2 : 1;
                var lit = new System.Text.StringBuilder();
                while (i < src.Length)
                {
                    char d = src[i];
                    if (d == '"')
                    {
                        if (verbatim && i + 1 < src.Length && src[i + 1] == '"') { lit.Append('"'); i += 2; continue; }
                        i++;
                        break;
                    }
                    if (!verbatim && d == '\\' && i + 1 < src.Length)
                    {
                        char e = src[i + 1];
                        lit.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e);
                        i += 2;
                        continue;
                    }
                    lit.Append(d);
                    i++;
                }
                bool joined = parts.Count > 0 && lastEnd >= 0 && src.Substring(lastEnd, start - lastEnd).Trim() == "+";
                if (joined) parts[parts.Count - 1] += lit.ToString();
                else parts.Add(lit.ToString());
                lastEnd = i;
            }
            return string.Join("\n", parts);
        }

        [Test]
        public void Literals_ReadOnlyTheBodyStrings()
        {
            // 도우미의 약속 — 주석의 글은 빠지고, '+'로 나눈 본문은 한 글로 이어진다(머리 주석으로는 아래 검사가 통과하지 않는다 — C5·C6 검토 후속 I1)
            const string src = @"// '바로 저장' [확인]
/// [취소]
/* [확인] 적용하세요 */
static readonly (string, string)[] S =
{
    (""제목"",
     ""앞 [확"" +
     ""인] 뒤 \""따옴표\"" \n둘째 줄""),
};
char q = '\'';
var v = @""그 """"말"""""";
";
            var text = Literals(src);
            Assert.That(text, Does.Not.Contain("바로 저장"), "주석(//)");
            Assert.That(text, Does.Not.Contain("[취소]"), "주석(///)");
            Assert.That(text, Does.Not.Contain("적용하세요"), "주석(/* */)");
            Assert.That(text, Does.Contain("앞 [확인] 뒤 \"따옴표\" \n둘째 줄"), "'+'로 나눈 본문은 하나로, 이스케이프는 푼다");
            Assert.That(text, Does.Contain("그 \"말\""), "verbatim");
            Assert.That(text.Split('\n')[0], Is.EqualTo("제목"));
        }

        [Test]
        public void Summary_NamesTheSaveModel_LikeTheScreen()
        {
            var text = SummaryText();   // 본문 글만 — 머리 주석의 '바로 저장'·[확인]·[취소]로는 통과하지 않는다(C5·C6 검토 후속 I1)
            StringAssert.Contains("'" + SettingsLayoutSpec.SaveInstantlyBadge + "'", text, "'바로 저장' 표시 이름 = 씬 배지 글(SettingsLayoutSpec.SaveInstantlyBadge)");
            StringAssert.Contains("[확인]", text, "하단 버튼은 화면처럼 대괄호");
            StringAssert.Contains("[취소]", text, "하단 버튼은 화면처럼 대괄호");
            StringAssert.DoesNotContain("적용하세요", text, "서버 연결 탭도 [확인]으로 저장한다 — [서버 설정 적용]은 숨겼다");
        }
    }
}
