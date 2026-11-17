using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    /// <summary>접속 토큰(보안 S2 2단계) — 입력 규칙·서버 탭 안내, 접속 실패 뒤 /health 확인 판정과 재접속 간격(S7 검토 (d)).</summary>
    public class AccessTokenTests
    {
        const string Good = "Tok_abcdefghijklmnop1234";   // 서버 테스트와 같은 모양(24자)

        [Test]
        public void Normalize_TrimsAndNullIsEmpty()
        {
            Assert.That(AccessTokenRules.Normalize("  " + Good + "\r\n"), Is.EqualTo(Good));
            Assert.That(AccessTokenRules.Normalize(null), Is.EqualTo(""));
        }

        [TestCase("Tok_abcdefghijklmnop1234", true)]
        [TestCase("abcdefghijklmnop", true)]                 // 16자 — 최소
        [TestCase("abcdefghijklmno", false)]                 // 15자
        [TestCase("A.b_c~d-0123456789", true)]               // 허용 기호 . _ ~ -
        [TestCase("abcdefghijklmnop+", false)]               // 허용 밖 문자
        [TestCase("abcdefgh ijklmnopq", false)]              // 가운데 공백
        [TestCase("  abcdefghijklmnop  ", true)]             // 앞뒤 공백은 정리 뒤 판정
        [TestCase("토큰토큰토큰토큰토큰토큰토큰토큰", false)]  // 한글
        [TestCase("", false)]
        [TestCase(null, false)]
        public void IsWellFormed_FollowsServerRule(string token, bool expected)
            => Assert.That(AccessTokenRules.IsWellFormed(token), Is.EqualTo(expected));

        [TestCase("Tok_abcdefghijklmnop1234", true)]
        [TestCase("abc def+/=", true)]                        // 형식은 틀려도 머리글에는 실을 수 있다
        [TestCase("  abcdefghijklmnop \r\n", true)]          // 앞뒤 공백·줄바꿈은 정리 뒤 판정
        [TestCase("", true)]
        [TestCase(null, true)]
        [TestCase("토큰토큰토큰토큰토큰토큰토큰토큰", false)]  // 한글
        [TestCase("abcdefghijklmnop한", false)]              // 한 글자만 섞여도
        [TestCase("abc\ndef", false)]                        // 가운데 줄바꿈
        [TestCase("abc\u007Fdef", false)]                    // DEL
        [TestCase("ａｂｃ", false)]                            // 전각 영문
        public void IsHeaderSafe_OnlyPrintableAscii(string token, bool expected)
            => Assert.That(AccessTokenRules.IsHeaderSafe(token), Is.EqualTo(expected));   // 점검 2026-11-17 K-7

        [Test]
        public void EveryWellFormedTokenIsHeaderSafe_AndNoticeSaysWhatToDo()
        {
            foreach (var t in new[] { Good, "abcdefghijklmnop", "A.b_c~d-0123456789", new string('a', 128) })
                Assert.That(AccessTokenRules.IsHeaderSafe(t), Is.True, t);
            StringAssert.Contains("접속 코드", AccessTokenRules.UnusableNotice);
            StringAssert.Contains("서버 연결", AccessTokenRules.UnusableNotice);
        }

        [Test]
        public void IsWellFormed_MaxLength128()
        {
            Assert.That(AccessTokenRules.IsWellFormed(new string('a', 128)), Is.True);
            Assert.That(AccessTokenRules.IsWellFormed(new string('a', 129)), Is.False);
        }

        [Test]
        public void Hint_DefaultWhenEmptyOrValid_FormatWhenMalformed()
        {
            Assert.That(AccessTokenRules.Hint(""), Is.EqualTo(AccessTokenRules.DefaultHint));
            Assert.That(AccessTokenRules.Hint(Good), Is.EqualTo(AccessTokenRules.DefaultHint));
            Assert.That(AccessTokenRules.Hint("short"), Is.EqualTo(AccessTokenRules.FormatHint));
            Assert.That(AccessTokenRules.HintIsWarning(""), Is.False, "비워 두는 것은 정상(같은 컴퓨터 서버)");
            Assert.That(AccessTokenRules.HintIsWarning(Good), Is.False);
            Assert.That(AccessTokenRules.HintIsWarning("short"), Is.True);
        }

        [Test]
        public void HintTexts_AreFilled_AndMentionTheRule()
        {
            Assert.That(AccessTokenRules.DefaultHint, Is.Not.Empty);
            StringAssert.Contains("16", AccessTokenRules.FormatHint);
            StringAssert.Contains("128", AccessTokenRules.FormatHint);
        }

        [Test]
        public void HintTexts_SayAccessCode_AndPointToTheDevicesScreen()
        {
            // 캐릭터 앱 C4c(스펙 2026-10-16 §3-5·§5-2): 용어 사전 '접속 코드'(옛 '접속 토큰'·'토큰'), 만드는 곳은 서버 PC 관리 패널 '기기 연결'
            Assert.That(AccessTokenRules.DefaultHint,
                Is.EqualTo("다른 컴퓨터의 서버에 붙을 때만 넣어요. 서버 PC 관리 패널 '기기 연결'에서 만든 코드를 붙여 넣으세요."));
            Assert.That(AccessTokenRules.FormatHint, Does.StartWith("접속 코드는 16~128자"));
            foreach (var text in new[] { AccessTokenRules.DefaultHint, AccessTokenRules.FormatHint })
                StringAssert.DoesNotContain("토큰", text);
        }

        // ── 접속 실패 뒤 /health 확인 ──

        [Test]
        public void Classify_ByStatus()
        {
            Assert.That(AccessProbe.Classify(401, false), Is.EqualTo(AccessVerdict.TokenRejected));
            Assert.That(AccessProbe.Classify(429, false), Is.EqualTo(AccessVerdict.RateLimited));
            Assert.That(AccessProbe.Classify(200, false), Is.EqualTo(AccessVerdict.Reachable));
            Assert.That(AccessProbe.Classify(503, false), Is.EqualTo(AccessVerdict.Reachable), "준비 중(503)도 토큰은 통과했다(토큰 검사가 가장 바깥)");
            Assert.That(AccessProbe.Classify(500, false), Is.EqualTo(AccessVerdict.Reachable));
            Assert.That(AccessProbe.Classify(0, true), Is.EqualTo(AccessVerdict.Unreachable));
            Assert.That(AccessProbe.Classify(401, true), Is.EqualTo(AccessVerdict.Unreachable), "전송 오류가 이기면 응답이 없던 것");
            Assert.That(AccessProbe.Classify(0, false), Is.EqualTo(AccessVerdict.Unreachable), "응답 코드 없음");
        }

        [Test]
        public void IsDenied_OnlyForTokenProblems()
        {
            Assert.That(AccessProbe.IsDenied(AccessVerdict.TokenRejected), Is.True);
            Assert.That(AccessProbe.IsDenied(AccessVerdict.RateLimited), Is.True);
            Assert.That(AccessProbe.IsDenied(AccessVerdict.Reachable), Is.False);
            Assert.That(AccessProbe.IsDenied(AccessVerdict.Unreachable), Is.False);
        }

        [TestCase("30", 30f)]
        [TestCase(" 7 ", 7f)]
        [TestCase("0", 0f)]
        [TestCase("-5", 0f)]
        [TestCase("abc", 0f)]
        [TestCase("", 0f)]
        [TestCase(null, 0f)]
        [TestCase("100000", 300f)]
        public void ParseRetryAfter_Table(string header, float expected)
            => Assert.That(AccessProbe.ParseRetryAfter(header), Is.EqualTo(expected).Within(1e-4f));

        [Test]
        public void NextDelay_NotDenied_KeepsBackoff()
        {
            Assert.That(AccessProbe.NextDelay(AccessVerdict.Unreachable, 4f, 0f), Is.EqualTo(4f));
            Assert.That(AccessProbe.NextDelay(AccessVerdict.Reachable, 1f, 99f), Is.EqualTo(1f), "Retry-After는 거부일 때만 본다");
        }

        [Test]
        public void NextDelay_Denied_WaitsAtLeastTheServerWindow()
        {
            // 서버는 주소별 1분 10회 실패에서 막는다 — 거부를 보면 한 창에 한두 번만 다시 시도한다(폭주 금지).
            Assert.That(AccessProbe.NextDelay(AccessVerdict.TokenRejected, 1f, 0f), Is.EqualTo(AccessProbe.DeniedRetrySec));
            Assert.That(AccessProbe.NextDelay(AccessVerdict.TokenRejected, 120f, 0f), Is.EqualTo(120f), "백오프가 더 길면 그대로");
            Assert.That(AccessProbe.NextDelay(AccessVerdict.RateLimited, 1f, 90f), Is.EqualTo(90f), "막혔으면 풀릴 때까지");
            Assert.That(AccessProbe.NextDelay(AccessVerdict.RateLimited, 1f, 10f), Is.EqualTo(AccessProbe.DeniedRetrySec));
            Assert.That(AccessProbe.NextDelay(AccessVerdict.RateLimited, 1f, 10000f), Is.EqualTo(AccessProbe.MaxRetryAfterSec), "상한");
        }

        [Test]
        public void StatusText_OnlyWhenDenied_AndNotice_HasNoPersonName()
        {
            // 용어 '접속 코드'·탭 이름 '서버 연결'(스펙 2026-10-16 character-app-ui §5-2, 캐릭터 앱 C3)
            Assert.That(AccessProbe.StatusText(AccessVerdict.TokenRejected), Is.EqualTo("접속 코드가 맞지 않아요"));
            Assert.That(AccessProbe.StatusText(AccessVerdict.RateLimited), Is.EqualTo("접속 코드가 여러 번 틀려 잠시 기다리는 중이에요"));
            Assert.That(AccessProbe.StatusText(AccessVerdict.Reachable), Is.Empty);
            Assert.That(AccessProbe.StatusText(AccessVerdict.Unreachable), Is.Empty);
            Assert.That(AccessProbe.Notice, Is.EqualTo("서버가 접속을 거절했어요. 설정 창 '서버 연결' 탭의 접속 코드를 확인해 주세요."));
            StringAssert.DoesNotContain("루시아", AccessProbe.Notice);
            StringAssert.DoesNotContain("멜리사", AccessProbe.Notice);
        }
    }
}
