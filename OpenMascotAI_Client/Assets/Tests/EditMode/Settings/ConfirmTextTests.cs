// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/ConfirmTextTests.cs
// 새로 붙이는 확인 창 문구(Settings/ConfirmText — 스펙 2026-10-16 character-app-ui §9-2, 캐릭터 앱 C5·C6): 스펙 표의 글 그대로(제목 = 하려는 일, 본문 = 바뀌거나
// 지워지는 것과 되돌릴 수 있는지, 버튼 = 동사), 해요체, 옛 이름·기술 낱말 없음. 영어 화면에서도 갈리는지는 이 파일의 작은 번역 표로 본다(번역 표 채움과 같은 글).
// EN: Copy of the new confirmations — exactly the spec table, polite informal style, no old names or tech words; English via a tiny table.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;
using OpenMascotAI.Localization;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    public class ConfirmTextTests
    {
        [TearDown]
        public void ResetLanguage() => Loc.ResetForTests();

        [Test]
        public void Language_SaysTheRestart_AndVerbButtons()
        {
            // 일반 탭 언어 바꾸기 — [확인]을 눌렀을 때, 고친 언어가 지금과 다를 때만(스펙 §9-2). [취소]는 설정 창에 그대로 남는다
            Assert.That(ConfirmText.LanguageTitle, Is.EqualTo("언어 바꾸기"));
            Assert.That(ConfirmText.Language, Is.EqualTo("언어를 바꾸면 앱이 다시 시작돼요. 지금 저장하고 다시 시작할까요?"));
            Assert.That(ConfirmText.LanguageOk, Is.EqualTo("저장하고 다시 시작"));
            Assert.That(ConfirmText.Cancel, Is.EqualTo("취소"));
        }

        [Test]
        public void Language_English()
        {
            const string table = "{\"entries\":["
                + "{\"ko\":\"언어 바꾸기\",\"en\":\"Change language\",\"ctx\":\"\"},"
                + "{\"ko\":\"언어를 바꾸면 앱이 다시 시작돼요. 지금 저장하고 다시 시작할까요?\",\"en\":\"Changing the language restarts the app. Save and restart now?\",\"ctx\":\"\"},"
                + "{\"ko\":\"저장하고 다시 시작\",\"en\":\"Save and restart\",\"ctx\":\"\"},"
                + "{\"ko\":\"취소\",\"en\":\"Cancel\",\"ctx\":\"\"}]}";
            Assert.That(Loc.Init(Loc.English, table), Is.True);
            Assert.That(ConfirmText.LanguageTitle, Is.EqualTo("Change language"));
            Assert.That(ConfirmText.Language, Is.EqualTo("Changing the language restarts the app. Save and restart now?"));
            Assert.That(ConfirmText.LanguageOk, Is.EqualTo("Save and restart"));
            Assert.That(ConfirmText.Cancel, Is.EqualTo("Cancel"));
        }

        [Test]
        public void DeleteConfirmations_FollowTheSpecTable()
        {
            // 확인 없이 지워지던 넷(스펙 §9-2, 캐릭터 앱 C6) — 본문은 지워지는 것과 되돌릴 수 있는지, 버튼은 동사
            Assert.That(ConfirmText.SpeakerDelete, Is.EqualTo("내 목소리 등록을 지울까요? 지우면 다시 모든 목소리에 반응해요. 다시 쓰려면 문장 5개를 다시 읽어야 해요."));
            Assert.That(ConfirmText.SpeakerDeleteOk, Is.EqualTo("등록 지우기"));
            Assert.That(ConfirmText.AllowClear(3), Is.EqualTo("기억해 둔 허용 3개를 지울까요? 다음부터 그 일들도 한 번 더 물어봐요."));
            Assert.That(ConfirmText.AllowClearOk, Is.EqualTo("모두 지우기"));
            Assert.That(ConfirmText.GeneratedDelete(33), Is.EqualTo(
                "자동으로 만든 표정·모션 파일 33개를 지울까요? 연결도 풀려요. 캐릭터 원래 파일은 그대로고, [표정·모션 만들기]로 다시 만들 수 있어요(직접 고른 켜고 끄기는 처음으로 돌아가요)."));
            Assert.That(ConfirmText.GeneratedDeleteOk, Is.EqualTo("지우기"));
            Assert.That(ConfirmText.GroupDelete("가슴"), Is.EqualTo("'가슴' 부위를 지울까요? 이 부위에 연결한 터치 반응도 함께 사라져요."));
            Assert.That(ConfirmText.GroupDeleteOk, Is.EqualTo("삭제"));
        }

        [Test]
        public void DeleteConfirmations_English()
        {
            // 영어 화면에서도 같은 자리에 같은 뜻 — 번역 표 채움과 같은 글(자리표시자 {0}은 그대로 채운다, 문맥 키 '지우기|만든 표정·모션'은 "Delete")
            const string table = "{\"entries\":["
                + "{\"ko\":\"내 목소리 등록을 지울까요? 지우면 다시 모든 목소리에 반응해요. 다시 쓰려면 문장 5개를 다시 읽어야 해요.\",\"en\":\"Delete your voice enrollment? It will respond to every voice again. To use it again, you'll need to read the 5 sentences again.\",\"ctx\":\"\"},"
                + "{\"ko\":\"등록 지우기\",\"en\":\"Delete enrollment\",\"ctx\":\"\"},"
                + "{\"ko\":\"기억해 둔 허용 {0}개를 지울까요? 다음부터 그 일들도 한 번 더 물어봐요.\",\"en\":\"Clear the remembered approvals ({0})? Jarvis will ask again before doing those things.\",\"ctx\":\"\"},"
                + "{\"ko\":\"지우기\",\"en\":\"Delete\",\"ctx\":\"만든 표정·모션\"},"
                + "{\"ko\":\"지우기\",\"en\":\"Clear\",\"ctx\":\"\"},"
                + "{\"ko\":\"'{0}' 부위를 지울까요? 이 부위에 연결한 터치 반응도 함께 사라져요.\",\"en\":\"Delete the '{0}' part? The touch reactions linked to it go too.\",\"ctx\":\"\"}]}";
            Assert.That(Loc.Init(Loc.English, table), Is.True);
            Assert.That(ConfirmText.SpeakerDelete, Is.EqualTo("Delete your voice enrollment? It will respond to every voice again. To use it again, you'll need to read the 5 sentences again."));
            Assert.That(ConfirmText.SpeakerDeleteOk, Is.EqualTo("Delete enrollment"));
            Assert.That(ConfirmText.AllowClear(2), Is.EqualTo("Clear the remembered approvals (2)? Jarvis will ask again before doing those things."));
            Assert.That(ConfirmText.GeneratedDeleteOk, Is.EqualTo("Delete"), "문맥 키 — 자비스 기록 [지우기]의 Clear와 다르다");
            Assert.That(ConfirmText.GroupDelete("Chest"), Is.EqualTo("Delete the 'Chest' part? The touch reactions linked to it go too."));
        }

        [Test]
        public void AllowClearStale_WhenTheListEmptiedOrTheCountChanged()
        {
            // '다시 묻지 않기' 허용 모두 지우기 확인은 펼칠 때의 수를 말한다 — 그사이 목록이 바뀌면 접는다(C5·C6 검토 후속 I2)
            Assert.IsFalse(ConfirmText.AllowClearStale(3, 3));
            Assert.IsTrue(ConfirmText.AllowClearStale(3, 4), "새로 기억했다");
            Assert.IsTrue(ConfirmText.AllowClearStale(3, 2));
            Assert.IsTrue(ConfirmText.AllowClearStale(3, 0), "비었다");
            Assert.IsTrue(ConfirmText.AllowClearStale(0, 0), "빈 목록의 확인은 남기지 않는다");
        }

        [Test]
        public void Texts_HaveNoOldNamesTechWordsOrFormalEndings()
        {
            var texts = new[]
            {
                ConfirmText.LanguageTitle, ConfirmText.Language, ConfirmText.LanguageOk, ConfirmText.Cancel,
                ConfirmText.SpeakerDelete, ConfirmText.SpeakerDeleteOk, ConfirmText.AllowClear(1), ConfirmText.AllowClearOk,
                ConfirmText.GeneratedDelete(1), ConfirmText.GeneratedDeleteOk, ConfirmText.GroupDelete("그룹 1"), ConfirmText.GroupDeleteOk,
            };
            foreach (var t in texts)
            {
                Assert.That(t, Is.Not.Empty);
                foreach (var old in new[] { "니다", "니까", "화자", "매핑", "슬롯", "oma_", "파츠", "로그", "네/아니오" })
                    Assert.That(t, Does.Not.Contain(old), t);
            }
        }
    }
}
