// ──────────────────────────────────────────────────────────────────────────────
// Tests/EditMode/Settings/LockTextTests.cs
// 잠금 탭·잠금 화면 문구(Settings/LockText — 캐릭터 앱 C4c, 스펙 2026-10-16 character-app-ui §3-7·§5-2): 스펙 표의 해요체 글 그대로, 옛 합니다체·옛 말이 없다
// (한국어 — 번역은 문구 게이트). 오류 셋은 할 일까지 말한다(C4cd 검토 후속 M6, 캐릭터 앱 C9). 기본 비밀번호 안내는 비밀번호 값 한 곳(LockPasswordHasher.DefaultPassword)을 넣는다.
// EN: Lock tab and lock screen copy — the spec's polite-style sentences, no old formal endings; the default-password hint takes the one value.
// ──────────────────────────────────────────────────────────────────────────────
using NUnit.Framework;
using OpenMascotAI.Settings;

namespace OpenMascotAI.Settings.Tests
{
    public class LockTextTests
    {
        [Test]
        public void Texts_AreTheSpecSentences()
        {
            Assert.That(LockText.Locked, Is.EqualTo("잠겨 있어요.\n비밀번호를 넣어 주세요."));
            Assert.That(LockText.LockedAfterRestart, Is.EqualTo("잠긴 채로 다시 시작했어요.\n비밀번호를 넣어 주세요."));
            Assert.That(LockText.EmptyField, Is.EqualTo("빈 칸이 있어요. 세 칸을 모두 채워 주세요."));
            Assert.That(LockText.WrongPassword, Is.EqualTo("비밀번호가 맞지 않아요. 다시 넣어 주세요."));
            Assert.That(LockText.Mismatch, Is.EqualTo("새 비밀번호 두 칸이 서로 달라요. 같은 비밀번호를 넣어 주세요."));
            Assert.That(LockText.Changed, Is.EqualTo("비밀번호를 바꿨어요."));
            Assert.That(LockText.RecoveryNotice, Is.EqualTo("설정을 처음 상태로 되돌리면 잠금이 풀려요.\n대화 기록과 기억은 서버에 그대로 남아요."));
        }

        [Test]
        public void Texts_HaveNoFormalEndingsOrOldWords()
        {
            foreach (var text in new[] { LockText.Locked, LockText.LockedAfterRestart, LockText.EmptyField, LockText.WrongPassword, LockText.Mismatch,
                                         LockText.Changed, LockText.RecoveryNotice, LockText.DefaultPasswordHint(LockPasswordHasher.DefaultPassword) })
            {
                StringAssert.DoesNotContain("니다", text, "해요체");
                StringAssert.DoesNotContain("시스템", text);
                StringAssert.DoesNotContain("변경", text, "용어 — 바꾸기");
            }
        }

        [Test]
        public void Errors_SayWhatHappened_ThenWhatToDo()
        {
            // 공통 설계 §5-4 — 오류는 "무슨 일인지. 무엇을 하면 되는지."(C4cd 검토 후속 M6 — 전에는 무슨 일인지만 말했다)
            foreach (var error in new[] { LockText.EmptyField, LockText.WrongPassword, LockText.Mismatch })
            {
                var sentences = error.Split(new[] { ". " }, System.StringSplitOptions.None);
                Assert.That(sentences.Length, Is.EqualTo(2), "두 문장: " + error);
                StringAssert.EndsWith("주세요.", error, "할 일로 끝난다: " + error);
            }
        }

        [Test]
        public void DefaultPasswordHint_TakesTheOneValue()
        {
            Assert.That(LockText.DefaultPasswordHint(LockPasswordHasher.DefaultPassword), Is.EqualTo("비밀번호를 바꾼 적이 없다면 3545예요."));
        }
    }
}
