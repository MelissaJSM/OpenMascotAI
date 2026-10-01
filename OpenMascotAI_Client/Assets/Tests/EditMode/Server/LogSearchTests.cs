using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>
    /// 로그창 검색(C12) 순수 규칙 — 검색어 정리, 부분 일치(서버 LIKE와 같은 뜻으로 대소문자 무시), 빈 결과 안내, 결과 강조.
    /// 서버가 q를 모르는 구버전이어도 결과만 보이도록 클라도 같은 규칙으로 한 번 더 거른다.
    /// </summary>
    public class LogSearchTests
    {
        [Test]
        public void Normalize_TrimsAndTreatsBlankAsNoSearch()
        {
            Assert.IsNull(LogSearch.Normalize(null));
            Assert.IsNull(LogSearch.Normalize(""));
            Assert.IsNull(LogSearch.Normalize("   "));
            Assert.AreEqual("고양이", LogSearch.Normalize("  고양이 "));
            Assert.AreEqual("a b", LogSearch.Normalize(" a b "), "가운데 공백은 그대로");
        }

        [Test]
        public void Normalize_CapsLength()
        {
            var longText = new string('가', LogSearch.MaxQueryLength + 30);
            Assert.AreEqual(LogSearch.MaxQueryLength, LogSearch.Normalize(longText).Length);
        }

        [Test]
        public void Matches_PartialAndCaseInsensitive_InEitherSide()
        {
            Assert.IsTrue(LogSearch.Matches("오늘 날씨 어때?", "맑아요", "날씨"));
            Assert.IsTrue(LogSearch.Matches("hello", "Visit OpenAI.com", "openai"), "대소문자 무시");
            Assert.IsTrue(LogSearch.Matches("질문", "답에 있는 단어", "단어"), "캐릭터 답에서도 찾는다");
            Assert.IsFalse(LogSearch.Matches("고양이", "강아지", "토끼"));
            Assert.IsFalse(LogSearch.Matches(null, null, "x"));
        }

        [Test]
        public void Matches_BackgroundMarker_IsNotSearched_ButItsReplyIs()
        {
            // 서버 log_query(q)와 같은 규칙 — 먼저 말 건 턴의 user 칸은 표식(System:BackgroundEvent)이라 찾지 않는다(화면엔 캡션으로 보인다).
            Assert.IsFalse(LogSearch.Matches(ChatLogFilter.BackgroundEventUser, "모니터에 코드가 보이네요", "Background"));
            Assert.IsFalse(LogSearch.Matches(ChatLogFilter.BackgroundEventUser, "모니터에 코드가 보이네요", "system"));
            Assert.IsTrue(LogSearch.Matches(ChatLogFilter.BackgroundEventUser, "모니터에 코드가 보이네요", "코드"), "그 턴의 캐릭터 답은 찾는다");
        }

        [Test]
        public void Matches_NoQuery_ShowsEverything()
        {
            Assert.IsTrue(LogSearch.Matches("아무거나", "", null));
            Assert.IsTrue(LogSearch.Matches(null, null, null));
        }

        [Test]
        public void EmptyHint_DependsOnQueryAndConnection()
        {
            Assert.IsNull(LogSearch.EmptyHint(true, 2, "x"), "결과가 있으면 안내 없음");
            StringAssert.Contains("고양이", LogSearch.EmptyHint(true, 0, "고양이"), "어떤 말로 찾았는지 알려 준다");
            Assert.AreEqual(LogLiveView.HintWaitingServer, LogSearch.EmptyHint(false, 0, "고양이"), "끊겨 있으면 연결 대기가 먼저");
            Assert.AreEqual(LogLiveView.EmptyHint(true, 0), LogSearch.EmptyHint(true, 0, null), "검색이 아니면 기존 안내");
        }

        [Test]
        public void Highlight_MarksEveryMatch_KeepingOriginalCase()
        {
            var marked = LogSearch.Highlight("Cat and cat", "CAT", "#FFD54F55");
            Assert.AreEqual("<mark=#FFD54F55><noparse>Cat</noparse></mark><noparse> and </noparse>"
                            + "<mark=#FFD54F55><noparse>cat</noparse></mark>", marked, "빈 구간은 만들지 않는다");
        }

        [Test]
        public void Highlight_LeavesTextAloneWhenNothingToMark()
        {
            Assert.AreEqual("hello", LogSearch.Highlight("hello", null, "#FFFFFF"));
            Assert.AreEqual("hello", LogSearch.Highlight("hello", "zzz", "#FFFFFF"), "일치가 없으면 원문 그대로(서식 해석도 그대로)");
            Assert.AreEqual("", LogSearch.Highlight(null, "a", "#FFFFFF"));
        }

        [Test]
        public void TagLikeQuery_IsShownAsText_NotAsFormatting()
        {
            // "<b>"로 찾으면 그 글자가 강조돼야지 뒤 글이 굵어지면 안 된다 — 강조 구간도, 결과 없음 안내 속 검색어도 noparse 안에 든다.
            Assert.AreEqual("<noparse>a </noparse><mark=#FFF><noparse><b></noparse></mark><noparse>b</noparse>",
                            LogSearch.Highlight("a <b>b", "<b>", "#FFF"));
            StringAssert.Contains("'<noparse><b></noparse>'", LogSearch.EmptyHint(true, 0, "<b>"), "결과 없음 안내의 검색어도 글자 그대로");
        }

        [Test]
        public void Literal_ClosingNoparseInText_CannotEndTheSpan()
        {
            // noparse 안에서 TMP가 알아보는 태그는 닫는 </noparse>뿐이다 — '<' 바로 뒤에서 구간을 닫았다 다시 열면 그 '<'는 태그가 되지 못하고
            // (TMP는 태그를 읽다 '<'를 만나면 멈춘다) 남은 "/noparse>"도 '<'가 없어 글자로 남는다.
            Assert.AreEqual("<noparse>x<</noparse><noparse>/noparse><b>y</noparse>", LogSearch.Literal("x</noparse><b>y"));
            Assert.AreEqual("<noparse><</noparse><noparse>/NoParse x></noparse>", LogSearch.Literal("</NoParse x>"), "대소문자·속성 붙은 꼴도");
            Assert.AreEqual("<noparse>a<b></noparse>", LogSearch.Literal("a<b>"), "다른 태그는 noparse 안이라 그대로");
            Assert.AreEqual("", LogSearch.Literal(null));
            Assert.AreEqual("", LogSearch.Literal(""));
        }

        [Test]
        public void Highlight_TextContainingClosingNoparse_IsStillMarkedSafely()
        {
            // 예전엔 구간이 깨질까 봐 강조를 포기하고 원문을 돌려줬다 — 이제 닫는 태그를 나눠 담아 강조한다.
            Assert.AreEqual("<noparse>a <</noparse><noparse>/noparse> </noparse><mark=#FFF><noparse>b</noparse></mark>",
                            LogSearch.Highlight("a </noparse> b", "b", "#FFF"));
        }
    }
}
