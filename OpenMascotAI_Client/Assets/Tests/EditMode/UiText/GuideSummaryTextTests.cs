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

        [Test]
        public void Summary_NamesTheSaveModel_LikeTheScreen()
        {
            var text = SummarySource();
            StringAssert.Contains("'" + SettingsLayoutSpec.SaveInstantlyBadge + "'", text, "'바로 저장' 표시 이름 = 씬 배지 글(SettingsLayoutSpec.SaveInstantlyBadge)");
            StringAssert.Contains("[확인]", text, "하단 버튼은 화면처럼 대괄호");
            StringAssert.Contains("[취소]", text, "하단 버튼은 화면처럼 대괄호");
            StringAssert.DoesNotContain("적용하세요", text, "서버 연결 탭도 [확인]으로 저장한다 — [서버 설정 적용]은 숨겼다");
        }
    }
}
