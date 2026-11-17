using NUnit.Framework;
using OpenMascotAI.Server.Protocol;

namespace OpenMascotAI.Server.Protocol.Tests
{
    public class ServerUrlsTests
    {
        [Test]
        public void Build_FromIpPort_ProducesAllEndpoints()
        {
            var u = ServerUrls.Build("127.0.0.1", "3545", "cid");
            Assert.That(u.Ws, Is.EqualTo("ws://127.0.0.1:3545/ws?client_id=cid"));
            Assert.That(u.AudioBase, Is.EqualTo("http://127.0.0.1:3546/audio/"));
            Assert.That(u.Restart, Is.EqualTo("http://127.0.0.1:3545/restart"));
            Assert.That(u.Health, Is.EqualTo("http://127.0.0.1:3545/health"));
            Assert.That(u.UploadImage, Is.EqualTo("http://127.0.0.1:3545/upload/image"));
            Assert.That(u.Asr, Is.EqualTo("http://127.0.0.1:3545/asr"));
            Assert.That(u.AsrStatus, Is.EqualTo("http://127.0.0.1:3545/asr/status"));
            Assert.That(u.SpeakerEnroll, Is.EqualTo("http://127.0.0.1:3545/asr/speaker/enroll"));
            Assert.That(u.SpeakerCalibrate, Is.EqualTo("http://127.0.0.1:3545/asr/speaker/calibrate"));
            Assert.That(u.SpeakerDelete, Is.EqualTo("http://127.0.0.1:3545/asr/speaker"));
        }

        [Test]
        public void Build_NonNumericPort_AudioBaseIsEmpty_OthersIntact()
        {
            // 원본 동작: 오디오 포트(port+1) 계산만 try/catch — 실패해도 나머지 URL은 그대로 조립된다.
            var u = ServerUrls.Build("h", "abc", "cid");
            Assert.That(u.AudioBase, Is.EqualTo(""));
            Assert.That(u.Health, Is.EqualTo("http://h:abc/health"));
            Assert.That(u.Ws, Is.EqualTo("ws://h:abc/ws?client_id=cid"));
        }

        [Test]
        public void Build_EmptyIpPort_FallsBackToLocalServer()
        {
            // 인트로 IntroFlowModel.HealthUrl과 같은 기본값 — 두 경로의 판정이 어긋나면 "인트로 OK → 메인 미연결"이 된다.
            var u = ServerUrls.Build("", "", "cid");
            Assert.That(u.Ws, Is.EqualTo("ws://localhost:3545/ws?client_id=cid"));
            Assert.That(u.AudioBase, Is.EqualTo("http://localhost:3546/audio/"));
            Assert.That(ServerUrls.Build(null, "  ", "cid").Health, Is.EqualTo("http://localhost:3545/health"));
            Assert.That(ServerUrls.Build(" 10.0.0.2 ", " 9000 ", "cid").Health, Is.EqualTo("http://10.0.0.2:9000/health"));
        }

        [Test]
        public void Build_EscapesClientId_AndTreatsNullAsEmpty()
        {
            Assert.That(ServerUrls.Build("h", "1", "a b&c").Ws, Is.EqualTo("ws://h:1/ws?client_id=a%20b%26c"));
            Assert.That(ServerUrls.Build("h", "1", null).Ws, Is.EqualTo("ws://h:1/ws?client_id="));
        }

        // 스펙 2026-10-13 §4-1 — 관리 패널 모니터링 탭 "접속:" 줄에 보일 기기 종류·컴퓨터 이름. client_id 뒤에 kind, name 순.
        [Test]
        public void Build_WithKindAndName_AppendsEscapedQuery()
        {
            Assert.That(ServerUrls.Build("h", "1", "cid", "pc", "My PC").Ws, Is.EqualTo("ws://h:1/ws?client_id=cid&kind=pc&name=My%20PC"));
            Assert.That(ServerUrls.Build("h", "1", "cid", " pc ", " DESKTOP-A&B ").Ws, Is.EqualTo("ws://h:1/ws?client_id=cid&kind=pc&name=DESKTOP-A%26B"));
            Assert.That(ServerUrls.Build("h", "1", "cid", "pc", "a+b").Ws, Is.EqualTo("ws://h:1/ws?client_id=cid&kind=pc&name=a%2Bb"));          // 서버는 unquote_plus — +는 %2B로
            Assert.That(ServerUrls.Build("h", "1", "cid", "pc", "서버 PC").Ws, Is.EqualTo("ws://h:1/ws?client_id=cid&kind=pc&name=%EC%84%9C%EB%B2%84%20PC")); // 한글은 UTF-8 퍼센트 인코딩
        }

        [Test]
        public void Build_BlankKindOrName_IsOmitted()
        {
            Assert.That(ServerUrls.Build("h", "1", "cid", null, null).Ws, Is.EqualTo("ws://h:1/ws?client_id=cid"));
            Assert.That(ServerUrls.Build("h", "1", "cid", "", "  ").Ws, Is.EqualTo("ws://h:1/ws?client_id=cid"));
            Assert.That(ServerUrls.Build("h", "1", "cid", "pc", null).Ws, Is.EqualTo("ws://h:1/ws?client_id=cid&kind=pc"));
            Assert.That(ServerUrls.Build("h", "1", "cid", null, "N").Ws, Is.EqualTo("ws://h:1/ws?client_id=cid&name=N"));
        }

        [Test]
        public void WithToken_AppendsAfterKindAndName()
        {
            Assert.That(ServerUrls.WithToken("ws://h:1/ws?client_id=c&kind=pc&name=N", "Tok_abcdefghijklmnop"),
                Is.EqualTo("ws://h:1/ws?client_id=c&kind=pc&name=N&token=Tok_abcdefghijklmnop"));
        }

        // 부록 S14 ④ — 서버 주소가 이 PC(루프백)인지 판정(다른 기기면 자비스 켤 때 동의)
        [TestCase("", true)]
        [TestCase(null, true)]
        [TestCase("localhost", true)]
        [TestCase("127.0.0.1", true)]
        [TestCase("127.5.5.5", true)]
        [TestCase(" 127.0.0.1 ", true)]
        [TestCase("::1", true)]
        [TestCase("[::1]", true)]
        [TestCase("LocalHost", true)]
        // 검토 5 — IPv4-mapped IPv6 루프백·이 PC를 뜻하는 미지정 주소
        [TestCase("::ffff:127.0.0.1", true)]
        [TestCase("[::ffff:127.0.0.1]", true)]
        [TestCase("::ffff:7f00:1", true)]
        [TestCase("0.0.0.0", true)]
        [TestCase("::", true)]
        [TestCase("::ffff:192.168.0.5", false)]
        [TestCase("192.168.0.5", false)]
        [TestCase("10.0.0.2", false)]
        [TestCase("example.com", false)]
        [TestCase("128.0.0.1", false)]
        [TestCase("127.example", false)]        // 검토(최종) 6 — "127."로 시작해도 호스트 이름이면 다른 기기
        [TestCase("127.0.0.1.example.test", false)]
        public void IsLoopbackHost_Table(string ip, bool expected)
            => Assert.That(ServerUrls.IsLoopbackHost(ip), Is.EqualTo(expected));

        // ── 접속 토큰(보안 S2 2단계) — WS·음성 파일 URL은 쿼리 token=, HTTP는 Authorization: Bearer ──

        [Test]
        public void WithToken_AppendsWithAmpersandWhenQueryExists()
            => Assert.That(ServerUrls.WithToken("ws://h:1/ws?client_id=c", "Tok_abcdefghijklmnop"),
                Is.EqualTo("ws://h:1/ws?client_id=c&token=Tok_abcdefghijklmnop"));

        [Test]
        public void WithToken_StartsQueryWhenNone()
            => Assert.That(ServerUrls.WithToken("http://h:2/x.wav", "abc"), Is.EqualTo("http://h:2/x.wav?token=abc"));

        [Test]
        public void WithToken_EmptyToken_LeavesUrlUnchanged()
        {
            Assert.That(ServerUrls.WithToken("ws://h:1/ws?client_id=c", ""), Is.EqualTo("ws://h:1/ws?client_id=c"));
            Assert.That(ServerUrls.WithToken("ws://h:1/ws?client_id=c", null), Is.EqualTo("ws://h:1/ws?client_id=c"));
            Assert.That(ServerUrls.WithToken("ws://h:1/ws?client_id=c", "   "), Is.EqualTo("ws://h:1/ws?client_id=c"), "공백뿐인 토큰은 없는 것");
            Assert.That(ServerUrls.WithToken(null, ""), Is.EqualTo(""));
        }

        [Test]
        public void WithToken_TrimsAndEscapesValue()
        {
            // 서버가 받는 토큰은 영문·숫자·. _ ~ - 뿐이지만, 붙여 넣은 다른 글자도 URL을 깨지 않게 인코딩한다(서버는 unquote_plus로 푼다).
            Assert.That(ServerUrls.WithToken("http://h/a", " a+b/c d&e "), Is.EqualTo("http://h/a?token=a%2Bb%2Fc%20d%26e"));
            Assert.That(ServerUrls.WithToken("http://h/a", "A.b_c~d-1"), Is.EqualTo("http://h/a?token=A.b_c~d-1"), "허용 문자는 그대로");
        }

        [Test]
        public void BearerHeader_FormatsOrReturnsNull()
        {
            Assert.That(ServerUrls.BearerHeader("abc"), Is.EqualTo("Bearer abc"));
            Assert.That(ServerUrls.BearerHeader("  abc \n"), Is.EqualTo("Bearer abc"), "붙여 넣을 때 딸려 온 공백·줄바꿈은 뗀다");
            Assert.That(ServerUrls.BearerHeader(""), Is.Null, "토큰이 없으면 머리글을 붙이지 않는다");
            Assert.That(ServerUrls.BearerHeader(null), Is.Null);
            Assert.That(ServerUrls.BearerHeader(" "), Is.Null);
        }

        [Test]
        public void BearerHeader_NullWhenTokenCannotGoInAHeader()
        {
            // 점검 2026-11-17 K-7 — 한글이 섞인 접속 코드를 머리글에 넘기면 요청을 만들다 실패해 시작 화면이 멈출 수 있었다: 머리글을 붙이지 않는다
            Assert.That(ServerUrls.BearerHeader("토큰토큰토큰토큰토큰토큰토큰토큰"), Is.Null);
            Assert.That(ServerUrls.BearerHeader("Tok_abcdefghijklmnop한글"), Is.Null, "일부만 한글이어도");
            Assert.That(ServerUrls.BearerHeader("abc\ndef"), Is.Null, "가운데 줄바꿈(머리글 주입)");
            Assert.That(ServerUrls.BearerHeader("abc\tdef"), Is.Null);
            Assert.That(ServerUrls.BearerHeader("abc+def/ghi"), Is.EqualTo("Bearer abc+def/ghi"), "형식이 틀려도 실을 수 있는 값은 그대로(서버가 거절한다)");
        }

        [Test]
        public void Build_KeepsUrlsTokenFree()
        {
            // 직렬화 필드(인스펙터)·로그에 남는 기본 URL 묶음에는 토큰을 넣지 않는다 — 접속 순간에만 WithToken으로 붙인다.
            var u = ServerUrls.Build("10.0.0.2", "3545", "cid");
            Assert.That(u.Ws, Does.Not.Contain("token="));
            Assert.That(u.AudioBase, Does.Not.Contain("token="));
        }
    }
}
