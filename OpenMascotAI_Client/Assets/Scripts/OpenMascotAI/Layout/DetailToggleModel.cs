// ──────────────────────────────────────────────────────────────────────────────
// Layout/DetailToggleModel.cs
// '▸ 자세히' 접힘 줄의 순수 규칙(스펙 2026-10-16 character-app-ui §5-1, 공통 설계 §5-4) — 머리 글(펼침 표시 ▸/▾ — 글꼴에 없으면 ▶/▼ — + "자세히"), [복사] 버튼 글
// (누른 뒤 잠깐 "복사했어요"), 줄을 보일지(글이 있을 때만). 화면 부품은 GUI/Widgets/DetailToggle(EditMode는 GUI를 참조할 수 없어 판정만 여기에).
// 같은 펼침 표시를 다른 이름의 접힘 줄에도 쓴다 — 정보 탭 '▸ 사용한 라이브러리'(FoldHeader, 캐릭터 앱 C4d).
// EN: Pure rules for the "Details" fold — header text with the open/closed glyph, the Copy button label (briefly "Copied"),
//     and whether the fold shows at all. The component is GUI/Widgets/DetailToggle.
// ──────────────────────────────────────────────────────────────────────────────
using OpenMascotAI.Localization;

namespace OpenMascotAI.Layout
{
    /// <summary>'▸ 자세히' 접힘 줄 판정(순수, EditMode DetailToggleModelTests).</summary>
    public static class DetailToggleModel
    {
        /// <summary>[복사]를 누른 뒤 "복사했어요"를 보이는 시간(초).</summary>
        public const float CopiedLabelSec = 1.5f;
        /// <summary>접혀 있을 때의 표시(관리 패널 '▸ 자세히'와 같은 글자 — 번역하지 않는다).</summary>
        public const string ClosedGlyph = "▸";
        /// <summary>펼쳤을 때의 표시.</summary>
        public const string OpenGlyph = "▾";
        /// <summary>글꼴에 ▸·▾가 없을 때의 접힘 표시 — 앱 글꼴(Galmuri11)에는 작은 삼각형이 없어 빈 네모로 나온다(C3 실빌드). 같은 뜻의 큰 삼각형.</summary>
        public const string ClosedGlyphWide = "▶";
        /// <summary>글꼴에 ▸·▾가 없을 때의 펼침 표시.</summary>
        public const string OpenGlyphWide = "▼";

        /// <summary>머리 글 — "▸ 자세히"(접힘) / "▾ 자세히"(펼침), 영어 "▸ Details".</summary>
        public static string HeaderText(bool expanded) => HeaderText(expanded, true);

        /// <summary>머리 글 — 글꼴이 ▸·▾를 그릴 수 있으면(smallGlyphs) 그 글자, 아니면 ▶·▼(화면 부품이 글꼴을 보고 고른다).</summary>
        public static string HeaderText(bool expanded, bool smallGlyphs) => FoldHeader(expanded, smallGlyphs, Loc.T("자세히"));

        /// <summary>
        /// 이름이 다른 접힘 줄의 머리 글 — 펼침 표시(HeaderText와 같은 글자 규칙) + 한 칸 + label(번역은 부르는 쪽). 정보 탭 '▸ 사용한 라이브러리'(캐릭터 앱 C4d —
        /// 스펙 §3-8, 관리 패널 정보 탭의 접힌 '사용한 라이브러리와 모델'과 같은 모양).
        /// </summary>
        public static string FoldHeader(bool expanded, bool smallGlyphs, string label)
            => (smallGlyphs ? (expanded ? OpenGlyph : ClosedGlyph) : (expanded ? OpenGlyphWide : ClosedGlyphWide)) + " " + (label ?? "");

        /// <summary>[복사] 버튼 글 — 방금 복사했으면 "복사했어요".</summary>
        public static string CopyLabel(bool justCopied) => justCopied ? Loc.T("복사했어요") : Loc.T("복사");

        /// <summary>방금 복사했는가 — copiedAt(누른 시각, 음수 = 누르지 않음)에서 CopiedLabelSec이 지나지 않았다.</summary>
        public static bool JustCopied(float now, float copiedAt) => copiedAt >= 0f && now - copiedAt < CopiedLabelSec;

        /// <summary>줄을 보일지 — 펼칠 글(원문·코드·경로)이 있을 때만.</summary>
        public static bool HasDetail(string detail) => !string.IsNullOrWhiteSpace(detail);
    }
}
