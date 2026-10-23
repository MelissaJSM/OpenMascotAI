// ──────────────────────────────────────────────────────────────────────────────
// Layout/AboutText.cs
// 설정 창 '정보' 탭의 런타임 글(순수, 스펙 2026-10-16 character-app-ui §3-8·§14-16, 캐릭터 앱 C4d) — 관리 패널 정보 탭과 같은 모양의 위쪽 세 줄:
// 이름과 버전("OpenMascotAI v1.2.3") · 소개 한 줄 · 링크 넷(사용설명서 · GitHub · 새 버전 받기 · 문의 — 개인 연락처는 '문의' 링크로만, 관리 패널과 같은 곳).
// 링크 줄은 TMP link 태그 넷을 한 글에 담는다(GUI/Widgets/TMPLinkManager가 누른 링크의 주소를 연다 — 화면 글 검사는 태그를 걷은 글을 본다).
// 사용설명서 주소는 언어별(GuideSource.SiteUrlFor). 개발자 표기·라이선스 두 줄은 씬 글자(Settings/SettingsLayoutSpec — 베이크), 접히는
// '▸ 사용한 라이브러리' 머리는 DetailToggleModel.FoldHeader + LibrariesLabel, 펼친 라이브러리 링크 줄(씬 글)의 색은 AccentLinkColor(캐릭터 앱 C9).
// 쓰는 곳: GUI/SettingsUi/AboutTabView.
// EN: Runtime copy for the About tab — title with version, one-line intro and the four links (manual, GitHub, releases, contact)
//     as TMP link tags; the developer credit and license lines are baked scene text.
// ──────────────────────────────────────────────────────────────────────────────
using System.Text.RegularExpressions;
using OpenMascotAI.Localization;
using UnityEngine;

namespace OpenMascotAI.Layout
{
    /// <summary>정보 탭 글(EditMode AboutTextTests).</summary>
    public static class AboutText
    {
        /// <summary>앱 이름(번역하지 않는다).</summary>
        public const string AppName = "OpenMascotAI";
        /// <summary>소개 한 줄 — 무엇을 하는 앱이고 서버와 어떻게 나뉘는지(공통 §3 — 캐릭터가 누구인지는 서버).</summary>
        public const string Intro = "바탕화면 위에서 캐릭터와 이야기하는 캐릭터 앱이에요. 성격·목소리·기억은 서버가 맡고, 이 앱은 서버에 접속해 캐릭터를 보여 줘요.";   // loc-key
        /// <summary>링크 이름 — 사용설명서(관리 패널 정보 탭과 같은 말).</summary>
        public const string ManualLabel = "사용설명서";   // loc-key
        /// <summary>링크 이름 — 새 버전 받기.</summary>
        public const string ReleasesLabel = "새 버전 받기";   // loc-key
        /// <summary>링크 이름 — 문의.</summary>
        public const string ContactLabel = "문의";   // loc-key
        /// <summary>접히는 줄 이름 — 사용한 라이브러리(머리 글은 DetailToggleModel.FoldHeader).</summary>
        public const string LibrariesLabel = "사용한 라이브러리";   // loc-key
        /// <summary>GitHub 저장소.</summary>
        public const string GitHubUrl = "https://github.com/MelissaJSM/OpenMascotAI";
        /// <summary>릴리스 목록(새 버전 받기).</summary>
        public const string ReleasesUrl = GitHubUrl + "/releases";
        /// <summary>'문의' 링크 — 관리 패널 정보 탭의 '문의'와 같은 곳(개인 연락처는 이 링크로만, 스펙 §14-16).</summary>
        public const string ContactUrl = "mailto:jsm930602@gmail.com";
        /// <summary>
        /// 링크 사이 — 가운뎃점 앞뒤로 두 칸(관리 패널은 링크 사이 28px). 앞뒤 네 칸이던 때는 링크 넷이 줄 전체 폭으로 벌어져 한 묶음으로 보이지 않았다
        /// (C4cd 계획 확인 — 캐릭터 앱 C9).
        /// </summary>
        public const string Gap = "  ·  ";

        /// <summary>이름과 버전 줄 — displayVersion은 표시용 버전("v1.2.3" — Intro/Model/UpdateFlowModel.Display). 비면 이름만.</summary>
        public static string Title(string displayVersion)
            => string.IsNullOrEmpty(displayVersion) ? AppName : AppName + " " + displayVersion;

        /// <summary>링크 줄 — 사용설명서(언어별 주소)·GitHub·새 버전 받기·문의. 이름은 번역한다(GitHub는 고유명사).</summary>
        public static string LinksLine(string language)
            => Link(GuideSource.SiteUrlFor(language), Loc.T(ManualLabel)) + Gap + Link(GitHubUrl, "GitHub") + Gap
               + Link(ReleasesUrl, Loc.T(ReleasesLabel)) + Gap + Link(ContactUrl, Loc.T(ContactLabel));

        /// <summary>링크 하나 — 강조색 밑줄 글(도움말 본문의 링크와 같은 색, GuideMarkdown).</summary>
        static string Link(string url, string label)
            => "<link=\"" + url + "\"><color=#" + ColorUtility.ToHtmlStringRGB(UiTheme.Accent) + "><u>" + label + "</u></color></link>";

        /// <summary>TMP 색 태그 하나(이름 색·16진 색 모두) — AccentLinkColor가 바꾼다.</summary>
        static readonly Regex ColorTag = new Regex("<color=[^>]*>");

        /// <summary>
        /// 펼친 '▸ 사용한 라이브러리' 링크 줄(씬 글 — GUI/SettingsUi/AboutTabView.LibraryRows)의 색 태그를 colorHex(강조색 — 위 링크 줄·받기 동의 링크와
        /// 같은 색)로 바꾼다. 씬 글은 TMP 이름 색 blue(순수 파랑 — 어두운 카드에서 읽기 어렵다)라 런타임에 칠한다(캐릭터 앱 C9 계획 확인 — 씬은 그대로;
        /// 한글이 없는 줄이라 번역 표·문구 게이트 밖). 색 태그가 없으면 그대로, 여러 번 불러도 같다.
        /// </summary>
        public static string AccentLinkColor(string sceneText, string colorHex)
            => string.IsNullOrEmpty(sceneText) ? sceneText : ColorTag.Replace(sceneText, "<color=#" + colorHex + ">");
    }
}
